#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Puts the pegasus's leg joints in order for Kiln's foot solver ("feet" in blocks/pegasus.animations.json):

  python3 art/pegasus/leg_order.py                    # all pegasus models, armours, LODs and clip files
  python3 art/pegasus/leg_order.py --check            # verify without writing

Unlike the horse, the pegasus keeps its wings and seat in parent-child chains so wing beats blend in angular space.
Kiln's "feet" leaves a skeleton alone whose legs hang on each other already (anicook/feet.py), so here:
  - the 4 leg chains (upper_arm -> forearm -> forefoot -> f_toe -> f_hoof, thigh -> lower_leg -> hind_foot -> r_toe -> r_hoof,
    plus their *_001 twist joints) hang on each other directly in every model and clip .glb;
  - the 12 leg bone carriers have their glTF -X axis aimed along the bone to the next joint (game +X after X mirror),
    with each mesh's inverseBindMatrices updated so every skinned vertex stays in the exact same place;
  - f_sole_L, f_sole_R, r_sole_L, r_sole_R are added under `root` at the hooves' rest and animated places, so HorseSprings
    can measure how far the foot solver moved each hoof without disturbing the wing tips in Generic02..05.

Idempotent: running twice changes nothing."""
import argparse
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art" / "anim"))
import glb  # noqa: E402
import rig as R  # noqa: E402
import smaller as S  # noqa: E402

LEGS = [tuple(part[0] for part in leg["joints"]) for leg in R.HORSE["skeleton"]["legs"]]
# 12 joints whose bone goes to the next joint in the IK chain (effector is leg[3] = f_toe/r_toe; hoof hangs on toe).
AIMED_PAIRS = [(leg[i], leg[i + 1]) for leg in LEGS for i in range(3)]
SOLES = dict(R.SOLES)  # hoof -> sole
REST = {"translation": np.array([0.0, 0.0, 0.0]), "rotation": np.array([0.0, 0.0, 0.0, 1.0])}


def hangs_on(names):
    """Leg joint -> its parent leg joint (wings, seat, soles and everything else keep their existing parent)."""
    up = {b: a for leg in LEGS for a, b in zip(leg, leg[1:])}
    up.update({f"{j}_001": j for leg in LEGS for j in leg if f"{j}_001" in names})
    return up


def qmat(q):
    q = np.asarray(q, float)
    q = q / np.linalg.norm(q)
    return R.mat(q)


def node_local(n):
    M = np.eye(4)
    M[:3, :3] = qmat(n.get("rotation", [0, 0, 0, 1])) * np.array(n.get("scale", [1, 1, 1]), float)
    M[:3, 3] = n.get("translation", [0, 0, 0])
    return M


def aimed(M, to):
    """Joint world matrix M with its glTF -X axis pointing at `to` (so game +X points at `to` after X mirror)."""
    x = np.asarray(M[:3, 3] - to, float)
    x /= np.linalg.norm(x)
    if x @ M[:3, 0] > 1 - 1e-9:
        return M
    z = M[:3, 2] - (M[:3, 2] @ x) * x
    assert np.linalg.norm(z) > 0.5, f"bone lies along z axis: {x}"
    z /= np.linalg.norm(z)
    out = M.copy()
    out[:3, :3] = np.column_stack([x, np.cross(z, x), z])
    return out


def trs(M):
    s = np.linalg.norm(M[:3, :3], axis=0)
    q = R.quat(M[:3, :3] / s)
    out = {"translation": [float(v) for v in M[:3, 3]], "rotation": [float(v) for v in q]}
    return out if np.abs(s - 1).max() < 1e-5 else dict(out, scale=[float(v) for v in s])


def grow_skin(doc, blob, skin, like_idx, new_node_idx):
    """Append one joint to skin["joints"] and copy `like_idx`'s inverseBindMatrix."""
    a = doc["accessors"][skin["inverseBindMatrices"]]
    v = doc["bufferViews"][a["bufferView"]]
    from_, wide = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", 64)
    src = skin["joints"].index(like_idx)
    all_ = b"".join(bytes(blob[from_ + i * wide:from_ + i * wide + 64]) for i in [*range(a["count"]), src])
    if v["byteLength"] == a["count"] * 64 and v.get("byteOffset", 0) + v["byteLength"] == len(blob):
        del blob[v.get("byteOffset", 0):]
    else:
        blob.extend(b"\0" * (-len(blob) % 4))
        doc["bufferViews"].append({"buffer": 0})
        a["bufferView"] = len(doc["bufferViews"]) - 1
        v = doc["bufferViews"][-1]
    v.update(byteOffset=len(blob), byteLength=len(all_))
    v.pop("byteStride", None)
    a.update(byteOffset=0, count=a["count"] + 1)
    blob.extend(all_)
    doc["buffers"][0]["byteLength"] = len(blob)
    skin["joints"].append(new_node_idx)


def compute_worlds(nodes):
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    cache = {}

    def world(i):
        if i not in cache:
            M = node_local(nodes[i])
            cache[i] = world(parent[i]) @ M if i in parent else M
        return cache[i]

    return parent, {i: world(i) for i in range(len(nodes))}


def already_ordered(doc):
    nodes = doc["nodes"]
    by = {n["name"]: i for i, n in enumerate(nodes) if "name" in n}
    if any(sole not in by for sole in SOLES.values()):
        return False
    parent, worlds = compute_worlds(nodes)
    up = hangs_on(by)
    for child, par in up.items():
        if parent.get(by[child]) != by[par]:
            return False
    for a, b in AIMED_PAIRS:
        Ma, Mb = worlds[by[a]], worlds[by[b]]
        d = Ma[:3, :3].T @ (Mb[:3, 3] - Ma[:3, 3])
        if not (d[0] < -0.05 and np.hypot(d[1], d[2]) < 1e-4):
            return False
    return True


def slerp_batch(q0, q1, u):
    dot = np.sum(q0 * q1, axis=-1, keepdims=True)
    q1 = np.where(dot < 0, -q1, q1)
    dot = np.clip(np.abs(dot), 0.0, 1.0)
    near = dot > 0.9995
    theta = np.arccos(np.where(near, 0.0, dot))
    s = np.where(near, 1.0, np.sin(theta))
    w0 = np.where(near, 1.0 - u, np.sin((1.0 - u) * theta) / s)
    w1 = np.where(near, u, np.sin(u * theta) / s)
    out = w0 * q0 + w1 * q1
    return out / np.linalg.norm(out, axis=-1, keepdims=True)


def sample_track(times_src, vals_src, times_dst, is_quat):
    if len(times_src) == 1:
        return np.repeat(vals_src[:1], len(times_dst), axis=0)
    if len(times_src) == len(times_dst) and np.allclose(times_src, times_dst, atol=1e-7):
        return vals_src.copy()
    idx = np.searchsorted(times_src, times_dst, side="right") - 1
    i0 = np.clip(idx, 0, len(times_src) - 2)
    i1 = i0 + 1
    dt = times_src[i1] - times_src[i0]
    u = np.where(dt > 1e-9, (times_dst - times_src[i0]) / np.where(dt > 1e-9, dt, 1.0), 0.0)
    u = np.clip(u, 0.0, 1.0)[:, None]
    if is_quat:
        return slerp_batch(vals_src[i0], vals_src[i1], u)
    return (1.0 - u) * vals_src[i0] + u * vals_src[i1]


def q_to_mat_batch(qs):
    qs = qs / np.linalg.norm(qs, axis=-1, keepdims=True)
    x, y, z, w = qs[:, 0], qs[:, 1], qs[:, 2], qs[:, 3]
    out = np.empty((len(qs), 3, 3), float)
    out[:, 0, 0] = 1 - 2 * (y * y + z * z)
    out[:, 0, 1] = 2 * (x * y - z * w)
    out[:, 0, 2] = 2 * (x * z + y * w)
    out[:, 1, 0] = 2 * (x * y + z * w)
    out[:, 1, 1] = 1 - 2 * (x * x + z * z)
    out[:, 1, 2] = 2 * (y * z - x * w)
    out[:, 2, 0] = 2 * (x * z - y * w)
    out[:, 2, 1] = 2 * (y * z + x * w)
    out[:, 2, 2] = 1 - 2 * (x * x + y * y)
    return out


def mat_to_q_batch(Rs):
    out = np.empty((len(Rs), 4), float)
    for i, M in enumerate(Rs):
        q = R.quat(M)
        if i > 0 and np.dot(q, out[i - 1]) < 0:
            q = -q
        out[i] = q
    return out


def convert_file(path, check_only=False):
    doc, blob = glb.read(path)
    if already_ordered(doc):
        return False
    if check_only:
        return True

    nodes, blob = doc["nodes"], bytearray(blob)
    parent_old, worlds_old = compute_worlds(nodes)
    by = {n["name"]: i for i, n in enumerate(nodes) if "name" in n}
    root_idx = by["root"]
    up = hangs_on(by)

    # 1. Compute new world matrices & right-multiplied rest axis rotations Q[name] for the 12 leg bones.
    worlds_new = {i: M.copy() for i, M in worlds_old.items()}
    Q = {}  # node_idx -> 3x3 right-multiplied rotation (W_new = W_old @ Q4)
    for a, b in AIMED_PAIRS:
        ia, ib = by[a], by[b]
        M_new = aimed(worlds_old[ia], worlds_old[ib][:3, 3])
        worlds_new[ia] = M_new
        Q[ia] = worlds_old[ia][:3, :3].T @ M_new[:3, :3]

    # 2. Update skin inverseBindMatrices for the 12 turned joints BEFORE adding soles.
    if doc.get("skins"):
        assert len(doc["skins"]) == 1, path
        skin = doc["skins"][0]
        a = doc["accessors"][skin["inverseBindMatrices"]]
        v = doc["bufferViews"][a["bufferView"]]
        base, wide = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", 64)
        for ia in Q:
            si = skin["joints"].index(ia)
            k = base + si * wide
            ibm_old = np.array(struct.unpack_from("<16f", blob, k), float).reshape(4, 4).T
            ibm_new = np.linalg.inv(worlds_new[ia]) @ worlds_old[ia] @ ibm_old
            assert np.abs(worlds_new[ia] @ ibm_new - worlds_old[ia] @ ibm_old).max() < 1e-5
            struct.pack_into("<16f", blob, k, *ibm_new.T.ravel())

    # 3. Add sole joints under `root` (bound at their hoof's rest world pose).
    for hoof, sole in SOLES.items():
        if sole not in by:
            nodes.append({"name": sole})
            si = len(nodes) - 1
            by[sole] = si
            worlds_old[si] = worlds_old[by[hoof]].copy()
            worlds_new[si] = worlds_new[by[hoof]].copy()
            nodes[root_idx].setdefault("children", []).append(si)
            if doc.get("skins"):
                grow_skin(doc, blob, doc["skins"][0], by[hoof], si)

    # 4. Build new parent map (ONLY leg joints reparented; everything else stays on its original parent).
    parent_new = dict(parent_old)
    for sole in SOLES.values():
        parent_new[by[sole]] = root_idx
    for child, par in up.items():
        ci, pi = by[child], by[par]
        old_p = parent_old.get(ci)
        if old_p is not None and ci in nodes[old_p].get("children", []):
            nodes[old_p]["children"].remove(ci)
        nodes[pi].setdefault("children", []).append(ci)
        parent_new[ci] = pi

    # 5. Update rest TRS for every turned, reparented, or newly added node.
    touched = set(Q.keys()) | {by[c] for c in up} | {by[s] for s in SOLES.values()}
    for ni in touched:
        pi = parent_new[ni]
        L_new = np.linalg.inv(worlds_new[pi]) @ worlds_new[ni]
        nodes[ni].pop("matrix", None)
        nodes[ni].pop("scale", None)
        nodes[ni].update(trs(L_new))

    # 6. If this file holds animations, rewrite ONLY the affected leg channels & add sole tracks.
    anims = doc.get("animations")
    if anims:
        W_root = worlds_old[root_idx]
        W_root_inv = np.linalg.inv(W_root)
        affected_names = set(up.keys()) | {leg[0] for leg in LEGS}
        affected_idxs = {by[n] for n in affected_names}
        # Re-read old rest local TRS for fallback (from worlds_old & parent_old).
        old_rest_t = {}
        old_rest_q = {}
        for ni in affected_idxs | {by[h] for h in SOLES}:
            pi = parent_old.get(ni)
            L_old = (np.linalg.inv(worlds_old[pi]) @ worlds_old[ni]) if pi is not None else worlds_old[ni]
            old_rest_t[ni] = L_old[:3, 3]
            old_rest_q[ni] = R.quat(L_old[:3, :3])

        # Helper to append a new float32/int16 accessor into blob
        def add_acc(arr, kind, **more):
            blob.extend(b"\0" * (-len(blob) % 4))
            doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": arr.nbytes})
            blob.extend(arr.tobytes())
            doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[arr.dtype.str], "count": len(arr), "type": kind, **more})
            return len(doc["accessors"]) - 1

        # Build chain depths so parents are always processed before children (none needed since we reconstruct from old root-space!).
        # Note: in the OLD file, EVERY joint in affected_idxs had parent_old[ni] == root_idx!
        for ni in affected_idxs:
            assert parent_old[ni] == root_idx, f"{path}: expected {nodes[ni]['name']} on root before conversion"

        is_hind_only = path.name == "pegasus-hind-clips.glb"

        for clip in anims:
            # Map (node_idx, path) -> (times_1d, values_2d)
            old_ch = {}
            old_time_acc = {}
            keep_channels = []
            animated_nodes = set()
            for c in clip["channels"]:
                ni, p = c["target"]["node"], c["target"]["path"]
                if ni in affected_idxs:
                    s = clip["samplers"][c["sampler"]]
                    ts = glb.numbers(doc, blob, s["input"]).reshape(-1).astype(np.float64)
                    vs = glb.numbers(doc, blob, s["output"]).astype(np.float64)
                    if doc["accessors"][s["output"]].get("normalized") and doc["accessors"][s["output"]]["componentType"] == 5122:
                        vs = np.maximum(vs / 32767.0, -1.0)
                    old_ch[(ni, p)] = (ts, vs)
                    old_time_acc[(ni, p)] = s["input"]
                    animated_nodes.add(ni)
                else:
                    keep_channels.append(c)

            # Determine which legs are animated in this clip.
            # For each leg joint whose parent OR self is animated, we need its new local track.
            need_nodes = set()
            for ni in affected_idxs:
                pi = parent_new[ni]
                if ni in animated_nodes or (pi in affected_idxs and pi in animated_nodes):
                    need_nodes.add(ni)

            if not need_nodes:
                clip["channels"] = keep_channels
                continue

            # Reconstruct old world matrices under root (W_old = W_root @ L_old) on a shared time grid per node.
            # Find the longest time grid among animated leg channels in this clip (all frames).
            longest_ts = None
            longest_acc = None
            for (ni, p), (ts, _) in old_ch.items():
                if longest_ts is None or len(ts) > len(longest_ts):
                    longest_ts = ts
                    longest_acc = old_time_acc[(ni, p)]
            assert longest_ts is not None, f"{path}: {clip['name']} has no leg channels"
            T_grid = longest_ts

            def eval_old_under_root(ni):
                t_pair = old_ch.get((ni, "translation"))
                q_pair = old_ch.get((ni, "rotation"))
                t_arr = sample_track(t_pair[0], t_pair[1], T_grid, False) if t_pair else np.repeat(old_rest_t[ni][None], len(T_grid), axis=0)
                q_arr = sample_track(q_pair[0], q_pair[1], T_grid, True) if q_pair else np.repeat(old_rest_q[ni][None], len(T_grid), axis=0)
                R_arr = q_to_mat_batch(q_arr)
                return t_arr, R_arr

            # Cache W_new_under_root (i.e. inv(W_root) @ W_new_t) for every needed leg node and its new parent!
            # Since parent_old[ni] == root_idx, L_old_under_root(ni) IS inv(W_root) @ W_old_t(ni)!
            # And W_new_t(ni) = W_old_t(ni) @ Q4[ni], so L_new_under_root(ni) = L_old_under_root(ni) @ Q4[ni]!
            in_root_new = {}
            old_hoof_under_root = {}
            for ni in need_nodes | {parent_new[x] for x in need_nodes if parent_new[x] != root_idx}:
                t_arr, R_arr = eval_old_under_root(ni)
                if ni in {by[h] for h in SOLES}:
                    old_hoof_under_root[ni] = (t_arr, R_arr)
                if ni in Q:
                    R_arr = R_arr @ Q[ni]
                in_root_new[ni] = (t_arr, R_arr)

            # Build new channels for need_nodes
            for ni in sorted(need_nodes):
                pi = parent_new[ni]
                t_c, R_c = in_root_new[ni]
                if pi == root_idx:
                    t_loc, R_loc = t_c, R_c
                else:
                    t_p, R_p = in_root_new[pi]
                    R_pT = np.transpose(R_p, (0, 2, 1))
                    t_loc = np.einsum("nij,nj->ni", R_pT, t_c - t_p)
                    R_loc = R_pT @ R_c
                q_loc = mat_to_q_batch(R_loc)
                # Verification on frames 0 and mid: FK matches old world @ Q!
                for fi in (0, len(T_grid) // 2):
                    if pi != root_idx:
                        t_p, R_p = in_root_new[pi]
                        t_rec = t_p[fi] + R_p[fi] @ t_loc[fi]
                        R_rec = R_p[fi] @ qmat(q_loc[fi])
                        assert np.abs(t_rec - t_c[fi]).max() < 1e-5, (clip["name"], nodes[ni]["name"])
                        assert np.abs(R_rec - R_c[fi]).max() < 1e-5, (clip["name"], nodes[ni]["name"])

                t_acc = add_acc(t_loc.astype("<f4"), "VEC3")
                q_acc = add_acc(q_loc.astype("<f4"), "VEC4")
                s_t = len(clip["samplers"])
                clip["samplers"].append({"input": longest_acc, "output": t_acc, "interpolation": "LINEAR"})
                s_q = len(clip["samplers"])
                clip["samplers"].append({"input": longest_acc, "output": q_acc, "interpolation": "LINEAR"})
                keep_channels.append({"sampler": s_t, "target": {"node": ni, "path": "translation"}})
                keep_channels.append({"sampler": s_q, "target": {"node": ni, "path": "rotation"}})

            # Add sole channels (copying exact old under-root pose of each animated hoof) in full-body clip files
            if not is_hind_only:
                for hoof, sole in SOLES.items():
                    hi, si = by[hoof], by[sole]
                    if hi in old_hoof_under_root:
                        t_h, R_h = old_hoof_under_root[hi]
                        q_h = mat_to_q_batch(R_h)
                        t_acc = add_acc(t_h.astype("<f4"), "VEC3")
                        q_acc = add_acc(q_h.astype("<f4"), "VEC4")
                        s_t = len(clip["samplers"])
                        clip["samplers"].append({"input": longest_acc, "output": t_acc, "interpolation": "LINEAR"})
                        s_q = len(clip["samplers"])
                        clip["samplers"].append({"input": longest_acc, "output": q_acc, "interpolation": "LINEAR"})
                        keep_channels.append({"sampler": s_t, "target": {"node": si, "path": "translation"}})
                        keep_channels.append({"sampler": s_q, "target": {"node": si, "path": "rotation"}})

            clip["channels"] = keep_channels

        doc["buffers"][0]["byteLength"] = len(blob)

    glb.write(path, doc, bytes(blob))
    if anims:
        sys.path.insert(0, str(ROOT / "art" / "kit"))
        import leg_order as kit_leg_order
        kit_leg_order.compact_clips(path)
    return True


def all_pegasus_files():
    models = sorted((ROOT / "models").glob("pegasus*.glb")) + sorted((ROOT / "models").glob("wild_pegasus*.glb"))
    armours = sorted((ROOT / "models" / "armour").glob("*_pegasus*.glb"))
    return [p for p in (*models, *armours) if p.exists()]


def label(p):
    try:
        return str(p.resolve().relative_to(ROOT))
    except ValueError:
        return str(p)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("files", nargs="*", type=Path)
    args = ap.parse_args()
    explicit = bool(args.files)
    files = args.files or all_pegasus_files()
    changed = 0
    for p in files:
        if not p.exists():
            sys.exit(f"missing file: {p}")
        did = convert_file(p, check_only=args.check)
        if did:
            changed += 1
            print(f"{'NEEDS ORDER' if args.check else 'updated'}: {label(p)}")
        elif explicit and not args.check:
            sys.exit(f"refused (already converted): {label(p)}")
    if args.check and changed:
        sys.exit(f"{changed} of {len(files)} pegasus .glb files need leg_order.py")
    print(f"pegasus leg_order: {changed} of {len(files)} files {'need update' if args.check else 'updated'}")


if __name__ == "__main__":
    main()
