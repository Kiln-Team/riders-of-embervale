#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Hangs a kit mount's leg chains directly in its models and clip files for Kiln's native foot solver ("feet"):

  python3 art/kit/leg_order.py leopard fox [...] [--check]
  python3 art/kit/leg_order.py --pack packs/example dusk [--check]
  python3 art/kit/leg_order.py leopard models/mounts/leopard/leopard-yard-clips.glb [...]

When explicit .glb file path(s) are given after one animal key (without --check), already-converted files are refused (exit non-zero, untouched).

Kiln's "feet" refuses to auto-hang legs on a skeleton that already has parented chains (like `tail_002..tail_012`).
So here, for each animal described in mounts/<key>.json:
  - the leg chains from skeleton.legs (each main joint on the one above it, plus extra joints in the same group
    such as leopard's f_toe_out/in and r_toe_out/in on their main leg joint) are hung directly on each other
    in every model, bare model, armour model, LOD, and clip .glb under models/mounts/<key>/;
  - every leg bone carrier is verified (and turned if ever needed, updating inverseBindMatrices) so its glTF -X
    axis points to the next joint in the chain (game +X after X mirror);
  - all other joints (tails, soles under root, torso, head, cloth/fur) stay untouched.

Idempotent: running twice changes nothing."""
import argparse
import json
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art" / "anim"))
import glb  # noqa: E402
import rig as R  # noqa: E402
import smaller as S  # noqa: E402

REST = {"translation": np.array([0.0, 0.0, 0.0]), "rotation": np.array([0.0, 0.0, 0.0, 1.0])}


def compact_clips(path):
    """Compact clip .glb like art/anim/smaller.py, while preserving the duration of all-constant reference clips (e.g. scorpion's 2-frame `guard_held`)."""
    doc, blob = glb.read(path)
    out, views, accessors, seen, moved = bytearray(), [], [], {}, {}

    def put(x, kind, **more):
        key = (x.tobytes(), x.dtype.str, kind, tuple(sorted(more)))
        if key not in seen:
            out.extend(b"\0" * (-len(out) % 4))
            views.append({"buffer": 0, "byteOffset": len(out), "byteLength": x.nbytes})
            out.extend(x.tobytes())
            accessors.append({"bufferView": len(views) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
            seen[key] = len(accessors) - 1
        return seen[key]

    def move(i):
        if i not in moved:
            a = doc["accessors"][i]
            moved[i] = put(glb.numbers(doc, blob, i), a["type"], **{k: a[k] for k in ("min", "max", "normalized") if k in a})
        return moved[i]

    for s in doc.get("skins", []):
        s["inverseBindMatrices"] = move(s["inverseBindMatrices"])
    for clip in doc["animations"]:
        samplers, channels, had, longest = [], [], {}, 0
        longest_t = None
        for s in clip["samplers"]:
            ts = glb.numbers(doc, blob, s["input"])
            if longest_t is None or len(ts) > len(longest_t):
                longest_t = ts
        end = len(longest_t)
        for c in clip["channels"]:
            s, to = clip["samplers"][c["sampler"]], c["target"]
            t, was, what = glb.numbers(doc, blob, s["input"]), glb.numbers(doc, blob, s["output"]), to["path"]
            x, more = was, {}
            if what == "rotation":
                if x.dtype.str != "<i2":
                    x = np.round(np.clip(x / np.linalg.norm(x, axis=1, keepdims=True), -1, 1) * 32767).astype("<i2")
                more["normalized"] = True
            elif what == "translation":
                x = (np.round(x.astype(np.float64) * S.STEPS) / S.STEPS).astype("<f4")
            if (x == x[0]).all():
                rest = np.array(doc["nodes"][to["node"]].get(what, S.REST[what]), np.float64)
                if (was == rest.astype(np.float32)).all() or ((x[0] / 32767 == rest) if more else (x[0] == rest.astype(np.float32))).all():
                    continue
                t, x = t[:1], x[:1]
            longest = max(longest, len(t))
            pair = put(t, "SCALAR", min=[float(t[0, 0])], max=[float(t[-1, 0])]), put(x, "VEC4" if more else "VEC3", **more)
            if pair not in had:
                had[pair] = len(samplers)
                samplers.append({"input": pair[0], "output": pair[1]})
            channels.append({"sampler": had[pair], "target": to})
        if longest < end:
            # All-constant pose clip (e.g. reference frame for an additive layer): keep one full-length constant channel on root to preserve clip duration.
            root_idx = next(i for i, n in enumerate(doc["nodes"]) if n.get("name") == "root")
            t_full = longest_t.astype("<f4")
            x_full = np.repeat(np.array([doc["nodes"][root_idx].get("translation", [0.0, 0.0, 0.0])], dtype="<f4"), end, axis=0)
            pair = put(t_full, "SCALAR", min=[float(t_full[0, 0])], max=[float(t_full[-1, 0])]), put(x_full, "VEC3")
            if pair not in had:
                had[pair] = len(samplers)
                samplers.append({"input": pair[0], "output": pair[1]})
            channels.append({"sampler": had[pair], "target": {"node": root_idx, "path": "translation"}})
        clip["samplers"], clip["channels"] = samplers, channels
    doc["accessors"], doc["bufferViews"] = accessors, views
    doc["asset"].get("extras", {}).pop("armourJoints", None)
    if not doc["asset"].get("extras", True):
        del doc["asset"]["extras"]
    glb.write(path, doc, bytes(out))


def flip_side(name):
    if name.endswith("_L"):
        return name[:-2] + "_R"
    if name.endswith("_R"):
        return name[:-2] + "_L"
    raise ValueError(f"cannot mirror joint name {name!r}")


def mount_legs(key, pack=None):
    """In a pack we order the legs before generating mounts/<key>.json."""
    home = pack / "mounts/drafts" if pack else ROOT / "mounts"
    doc = json.loads((home / f"{key}.json").read_text(encoding="utf-8"))
    raw = doc["skeleton"]["legs"]
    by_key = {l["key"]: l for l in raw}
    leg_chains, along, soles = [], {}, []
    for leg in raw:
        if "like" in leg:
            src = by_key[leg["like"]]
            groups = [[flip_side(j) for j in grp] for grp in src["joints"]]
            sole = flip_side(src["sole"])
        else:
            groups = leg["joints"]
            sole = leg["sole"]
        leg_chains.append(tuple(grp[0] for grp in groups))
        for grp in groups:
            for extra in grp[1:]:
                along[extra] = grp[0]
        soles.append(sole)
    return leg_chains, along, soles


def hangs_on(leg_chains, along):
    up = {b: a for leg in leg_chains for a, b in zip(leg, leg[1:])}
    up.update(along)
    return up


def aimed_pairs(leg_chains):
    return [(leg[i], leg[i + 1]) for leg in leg_chains for i in range(len(leg) - 1)]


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
    if np.linalg.norm(z) < 0.2:
        z = M[:3, 1] - (M[:3, 1] @ x) * x
    z /= np.linalg.norm(z)
    out = M.copy()
    out[:3, :3] = np.column_stack([x, np.cross(z, x), z])
    return out


def trs(M):
    s = np.linalg.norm(M[:3, :3], axis=0)
    q = R.quat(M[:3, :3] / s)
    out = {"translation": [float(v) for v in M[:3, 3]], "rotation": [float(v) for v in q]}
    return out if np.abs(s - 1).max() < 1e-5 else dict(out, scale=[float(v) for v in s])


def compute_worlds(nodes):
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    cache = {}

    def world(i):
        if i not in cache:
            M = node_local(nodes[i])
            cache[i] = world(parent[i]) @ M if i in parent else M
        return cache[i]

    return parent, {i: world(i) for i in range(len(nodes))}


def already_ordered(doc, leg_chains, along, soles):
    nodes = doc["nodes"]
    by = {n["name"]: i for i, n in enumerate(nodes) if "name" in n}
    root_idx = by["root"]
    parent, worlds = compute_worlds(nodes)
    for sole in soles:
        if sole not in by or parent.get(by[sole]) != root_idx:
            raise ValueError(f"sole {sole} missing or not under root")
    for child, par in hangs_on(leg_chains, along).items():
        if parent.get(by[child]) != by[par]:
            return False
    for a, b in aimed_pairs(leg_chains):
        Ma, Mb = worlds[by[a]], worlds[by[b]]
        d = Ma[:3, :3].T @ (Mb[:3, 3] - Ma[:3, 3])
        if not (d[0] < -0.02 and np.hypot(d[1], d[2]) < 1e-4):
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


def convert_file(path, leg_chains, along, soles, check_only=False):
    doc, blob = glb.read(path)
    if already_ordered(doc, leg_chains, along, soles):
        return False
    if check_only:
        return True

    nodes, blob = doc["nodes"], bytearray(blob)
    parent_old, worlds_old = compute_worlds(nodes)
    by = {n["name"]: i for i, n in enumerate(nodes) if "name" in n}
    root_idx = by["root"]
    up = hangs_on(leg_chains, along)

    # 1. Check / compute any rest bone axis turns Q[ia] (usually empty for kit mounts, already -X).
    worlds_new = {i: M.copy() for i, M in worlds_old.items()}
    Q = {}
    for a, b in aimed_pairs(leg_chains):
        ia, ib = by[a], by[b]
        M_new = aimed(worlds_old[ia], worlds_old[ib][:3, 3])
        if np.abs(M_new - worlds_old[ia]).max() > 1e-7:
            worlds_new[ia] = M_new
            Q[ia] = worlds_old[ia][:3, :3].T @ M_new[:3, :3]

    # 2. Update skin inverseBindMatrices only if any bone axis turned.
    if Q and doc.get("skins"):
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

    # 3. Build new parent map (ONLY leg children and `along` extras reparented).
    parent_new = dict(parent_old)
    for child, par in up.items():
        ci, pi = by[child], by[par]
        old_p = parent_old.get(ci)
        if old_p is not None and ci in nodes[old_p].get("children", []):
            nodes[old_p]["children"].remove(ci)
        nodes[pi].setdefault("children", []).append(ci)
        parent_new[ci] = pi

    # 4. Update rest local TRS for every affected node (reparented or turned).
    affected = {by[c] for c in up} | set(Q)
    for i in affected:
        pi = parent_new.get(i)
        M_loc = np.linalg.inv(worlds_new[pi]) @ worlds_new[i] if pi is not None else worlds_new[i]
        for k in ("translation", "rotation", "scale", "matrix"):
            nodes[i].pop(k, None)
        nodes[i].update(trs(M_loc))

    # Sanity check: rest world matrices match worlds_new, and all leg bones point along -X.
    _, check_w = compute_worlds(nodes)
    for i in range(len(nodes)):
        assert np.abs(check_w[i] - worlds_new[i]).max() < 1e-5, (path.name, nodes[i].get("name"))
    for a, b in aimed_pairs(leg_chains):
        ia, ib = by[a], by[b]
        d = check_w[ia][:3, :3].T @ (check_w[ib][:3, 3] - check_w[ia][:3, 3])
        assert d[0] < -0.02 and np.hypot(d[1], d[2]) < 1e-4, (path.name, a, b, d)

    # 5. Convert clip channels for affected nodes ONLY.
    anims = doc.get("animations", [])
    if anims:
        orig_blob = bytes(blob)
        orig_rest = {i: (np.array(worlds_old[i][:3, 3], float), worlds_old[i][:3, :3].copy()) for i in range(len(nodes))}

        def read_acc(ai):
            return glb.numbers(doc, orig_blob, ai)

        def add_acc(arr, kind):
            blob.extend(b"\0" * (-len(blob) % 4))
            bv_idx = len(doc["bufferViews"])
            doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": arr.nbytes})
            blob.extend(arr.tobytes())
            ai = len(doc["accessors"])
            doc["accessors"].append({"bufferView": bv_idx, "componentType": glb.CODES[arr.dtype.str], "count": len(arr), "type": kind})
            return ai

        for clip in anims:
            # Find the longest time grid in this clip.
            longest_acc, T_grid = None, None
            for s in clip["samplers"]:
                ts = read_acc(s["input"]).reshape(-1)
                if T_grid is None or len(ts) > len(T_grid):
                    T_grid = ts.astype(np.float64)
                    longest_acc = s["input"]

            old_ch = {}
            keep_channels = []
            for ch in clip["channels"]:
                ni = ch["target"]["node"]
                p = ch["target"]["path"]
                if ni in affected or any(parent_new.get(a) == ni for a in affected):
                    old_ch[(ni, p)] = ch["sampler"]
                if ni not in affected:
                    keep_channels.append(ch)

            def eval_old_under_root(ni):
                assert parent_old.get(ni) == root_idx, f"{path.name} {clip['name']}: {nodes[ni]['name']} parent was not root"
                if (ni, "translation") in old_ch:
                    s = clip["samplers"][old_ch[(ni, "translation")]]
                    t_arr = sample_track(read_acc(s["input"]).reshape(-1).astype(np.float64), read_acc(s["output"]).astype(np.float64), T_grid, False)
                else:
                    t_arr = np.repeat(orig_rest[ni][0][None, :], len(T_grid), axis=0)
                if (ni, "rotation") in old_ch:
                    s = clip["samplers"][old_ch[(ni, "rotation")]]
                    raw_q = read_acc(s["output"])
                    q_f = raw_q.astype(np.float64) / 32767.0 if raw_q.dtype == np.int16 else raw_q.astype(np.float64)
                    q_arr = sample_track(read_acc(s["input"]).reshape(-1).astype(np.float64), q_f, T_grid, True)
                    R_arr = q_to_mat_batch(q_arr)
                else:
                    R_arr = np.repeat(orig_rest[ni][1][None, :, :], len(T_grid), axis=0)
                return t_arr, R_arr

            in_root_new = {}
            need = affected | {parent_new[x] for x in affected if parent_new[x] != root_idx}
            for ni in need:
                t_arr, R_arr = eval_old_under_root(ni)
                if ni in Q:
                    R_arr = R_arr @ Q[ni]
                in_root_new[ni] = (t_arr, R_arr)

            for ni in sorted(affected):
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
                for fi in (0, len(T_grid) // 2):
                    if pi != root_idx:
                        t_p, R_p = in_root_new[pi]
                        t_rec = t_p[fi] + R_p[fi] @ t_loc[fi]
                        R_rec = R_p[fi] @ qmat(q_loc[fi])
                        assert np.abs(t_rec - t_c[fi]).max() < 1e-5, (path.name, clip["name"], nodes[ni]["name"])
                        assert np.abs(R_rec - R_c[fi]).max() < 1e-5, (path.name, clip["name"], nodes[ni]["name"])

                t_acc = add_acc(t_loc.astype("<f4"), "VEC3")
                q_acc = add_acc(q_loc.astype("<f4"), "VEC4")
                s_t = len(clip["samplers"])
                clip["samplers"].append({"input": longest_acc, "output": t_acc, "interpolation": "LINEAR"})
                s_q = len(clip["samplers"])
                clip["samplers"].append({"input": longest_acc, "output": q_acc, "interpolation": "LINEAR"})
                keep_channels.append({"sampler": s_t, "target": {"node": ni, "path": "translation"}})
                keep_channels.append({"sampler": s_q, "target": {"node": ni, "path": "rotation"}})

            clip["channels"] = keep_channels

        doc["buffers"][0]["byteLength"] = len(blob)

    glb.write(path, doc, bytes(blob))
    if anims:
        compact_clips(path)
    return True


def files_for(key, pack=None):
    base = (pack or ROOT) / "models" / "mounts" / key
    out = []
    # A nest or other static prop beside an animal has no leg chains.
    recipe = (pack or ROOT) / "assets/cook.json"
    props = set()
    if recipe.is_file():
        for step in json.loads(recipe.read_text(encoding="utf-8"))["steps"]:
            if step.get("op") == "model" and not step.get("skeleton") and step.get("gltf"):
                props.update((recipe.parent / path).resolve() for path in (step["gltf"], *step.get("lods", [])))
    for p in sorted(base.rglob("*.glb")):
        if p.name.endswith("-rider.glb") or "den" in p.relative_to(base).parts or p.resolve() in props:
            continue
        out.append(p)
    return out


def label(p):
    try:
        return str(p.resolve().relative_to(ROOT))
    except ValueError:
        return str(p)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--pack", type=Path, help="read the pack's draft and order its finished models and clips")
    ap.add_argument("items", nargs="+", help="animal key(s), or one animal key followed by explicit .glb path(s)")
    args = ap.parse_args()
    paths = [Path(x) for x in args.items if x.endswith(".glb") or "/" in x or "\\" in x]
    animals = [x for x in args.items if x not in {str(p) for p in paths}]
    if not animals:
        sys.exit("give at least one animal key (e.g. leopard)")
    if paths and len(animals) != 1:
        sys.exit("when passing explicit .glb paths, give exactly one animal key first")
    total_changed, total_files = 0, 0
    for key in animals:
        leg_chains, along, soles = mount_legs(key, args.pack)
        files = paths if paths else files_for(key, args.pack)
        if args.pack and not files:
            sys.exit(f"{key}: no models or clips in {args.pack}")
        changed = 0
        for p in files:
            if not p.exists():
                sys.exit(f"missing file: {p}")
            if convert_file(p, leg_chains, along, soles, check_only=args.check):
                changed += 1
                print(f"{'NEEDS ORDER' if args.check else 'updated'}: {label(p)}")
            elif paths and not args.check:
                sys.exit(f"refused (already converted): {label(p)}")
        print(f"{key} leg_order: {changed} of {len(files)} files {'need update' if args.check else 'updated'}")
        total_changed += changed
        total_files += len(files)
    if args.check and total_changed:
        sys.exit(f"{total_changed} of {total_files} files need art/kit/leg_order.py")


if __name__ == "__main__":
    main()
