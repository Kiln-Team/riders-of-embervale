#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The joints of the armours (art/model/armour_float.py: rings that turn, slabs that float, a bell that hangs) for the game: puts them into skeletons and clips.

  python3 art/anim/armour_joints.py models/warhorse.glb models/warhorse_lod?.glb models/warhorse-clips.glb ...     in place; a file that has them gets them anew
  python3 art/anim/armour_joints.py --check OLD.glb NEW.glb                                                        is everything that was there before still the same, number for number?
  python3 art/anim/armour_joints.py --off models/...glb                                                            takes them out again
  KILN_CANDIDATE_ROOT=<Kiln checkout> python3 art/anim/armour_joints.py --cooked OLD/assets/cooked assets/cooked   after the cook: does every old joint do in every clip what it did before?

Run it after write_clips.py (horse and pegasus) and leg_order.py, before the cook. It only ever adds behind the end: the old file's numbers are the beginning of the new file's, and every old joint, clip and
channel keeps its place and its index. So nothing that horse, rider, reins and feet do can change by it. The new joints hang on `root` like all of the horse's (art/model/leg_order.py).
A file of clips gets smaller at the end (art/anim/smaller.py), and from then on can't lose the joints again: whoever wants it otherwise writes the clips anew, which takes a minute.
**Whoever writes skeletons or clips anew** (write_clips.py, the pegasus's make.py, write_clips.py and hind.py) starts from the horse without them: --off on every file it reads, and this script after it.
Clips that only have tracks for some joints (models/pegasus-hind-clips.glb, a layer over the others) get the joints but no tracks for them: what the layer doesn't name it doesn't move."""
import json
import multiprocessing
import os
import struct
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "model"))
import armour_float as A  # noqa: E402
import smaller  # noqa: E402

LISTS = "nodes", "accessors", "bufferViews"
TYPES = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def load(path):
    b = Path(path).read_bytes()
    n = struct.unpack("<I", b[12:16])[0]
    J = json.loads(b[20:20 + n])
    return J, b[28 + n:28 + n + J["buffers"][0]["byteLength"]]


def save(path, J, B):
    B = bytes(B) + b"\0" * (-len(B) % 4)
    J["buffers"][0]["byteLength"] = len(B)
    j = json.dumps(J, separators=(",", ":"), ensure_ascii=False).encode()
    j += b" " * (-len(j) % 4)
    new = Path(str(path) + ".new")
    new.write_bytes(struct.pack("<III", 0x46546C67, 2, 28 + len(j) + len(B)) + struct.pack("<II", len(j), 0x4E4F534A) + j + struct.pack("<II", len(B), 0x004E4942) + B)
    os.replace(new, path)


def acc(J, B, i):
    a = J["accessors"][i]
    v = J["bufferViews"][a["bufferView"]]
    d, k = np.dtype(TYPES[a["componentType"]]), WIDE[a["type"]]
    assert v.get("byteStride", d.itemsize * k) == d.itemsize * k, "interleaved"
    return np.frombuffer(B, d, a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)


def names(J):
    return [J["nodes"][n]["name"] for n in J["skins"][0]["joints"]]


def size(J, B):
    return [len(J[k]) for k in LISTS] + [len(B)]


def off(J, B):
    """As it was before: what this script added stands behind the end of everything. A model that was built on a skeleton with these joints keeps them: its pieces hang on them."""
    old = J["asset"].get("extras", {}).pop("armourJoints", None)
    if "extras" in J["asset"] and not J["asset"]["extras"]:
        del J["asset"]["extras"]
    if not old or old["end"] != size(J, B):          # no note, or one that came along from the file whose skeleton this one was written with
        assert not J.get("animations") or not set(A.JOINTS) & set(names(J)), "clips written with a skeleton that had the armours' joints: take them out of it first (--off), write the clips, then run this"
        return J, B
    for k in LISTS:
        del J[k][old[k]:]
    root = J["nodes"][J["skins"][0]["joints"][old["root"]]]
    root["children"] = [c for c in root["children"] if c < old["nodes"]]
    J["skins"][0]["joints"] = J["skins"][0]["joints"][:old["joints"]]
    J["skins"][0]["inverseBindMatrices"] = old["bind"]
    for a, n in zip(J.get("animations", []), old["clips"]):
        del a["channels"][n:], a["samplers"][n:]
    return J, B[:old["bytes"]]


def small(J):
    """Has art/anim/smaller.py been over it?"""
    return bool(J.get("animations")) and any(a["componentType"] == 5122 for a in J["accessors"])


def quats(R):
    """x y z w for many turns, from one to the next on the same side."""
    q = np.stack([A.quat(r) for r in R])
    for i in range(1, len(q)):
        if q[i] @ q[i - 1] < 0:
            q[i] = -q[i]
    return q


def turns(q):
    """Matrices for many quaternions."""
    x, y, z, w = (q / np.linalg.norm(q, axis=1, keepdims=True)).T
    return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], 1).reshape(-1, 3, 3)


def whole(J, a):
    """Does this clip move the whole horse? Else it is a layer's, with tracks for a few joints."""
    chest = next(n for n in J["skins"][0]["joints"] if J["nodes"][n]["name"] == "spine_006")
    return any(c["target"]["node"] == chest for c in a["channels"])


def many(f, jobs):
    """f(*job) for every job, on four processors if there are many (KIT_WORKERS says how many)."""
    workers = int(os.environ.get("KIT_WORKERS", 4))
    if len(jobs) < 8 or workers < 2:
        return [f(*j) for j in jobs]
    with multiprocessing.Pool(workers) as pool:
        return pool.starmap(f, jobs, chunksize=1)


def on(J, B, only=None):
    B = bytearray(B)
    sk, was = J["skins"][0], names(J)
    if was[-len(A.JOINTS):] == list(A.JOINTS):
        return J, B
    J.setdefault("animations", [])
    at = {n: i for i, n in enumerate(was)}
    root = sk["joints"][at["root"]]
    note = {k: len(J[k]) for k in LISTS} | dict(root=at["root"], joints=len(was), bind=sk["inverseBindMatrices"], bytes=len(B), clips=[len(a["channels"]) for a in J["animations"]])
    assert all(len(a["samplers"]) == len(a["channels"]) for a in J["animations"]), "samplers shared between channels"
    bind = acc(J, B, sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
    need = sorted({p for p, _, _, _ in A.JOINTS.values()} | {h for _, _, k, h in A.JOINTS.values() if k == "between"} | {*A.NEED})
    parent = {c: i for i, n in enumerate(J["nodes"]) for c in n.get("children", [])}
    loose = [n for n in need if parent.get(sk["joints"][at[n]]) != root]
    assert not J["animations"] or not loose, f"these joints don't hang on root: {loose}; run art/model/leg_order.py first"
    over = np.linalg.inv(bind[at["root"]])           # where root stands in the model

    def add(a, kind):
        B.extend(b"\0" * (-len(B) % 4))
        J["bufferViews"].append(dict(buffer=0, byteOffset=len(B), byteLength=a.size * 4))
        J["accessors"].append(dict(bufferView=len(J["bufferViews"]) - 1, componentType=5126, count=len(a), type=kind))
        B.extend(a.astype("<f4").tobytes())
        return len(J["accessors"]) - 1
    rows, node = [*bind], {}
    for n, (_, p, _, _) in A.JOINTS.items():
        G = np.eye(4)
        G[:3, 3] = p
        L = bind[at["root"]] @ G
        node[n] = len(J["nodes"])
        J["nodes"].append(dict(name=n, translation=[float(x) for x in L[:3, 3].astype("f4")], rotation=[float(x) for x in A.quat(L[:3, :3]).astype("f4")]))
        J["nodes"][root].setdefault("children", []).append(node[n])
        sk["joints"].append(node[n])
        rows.append(np.linalg.inv(G))
    sk["inverseBindMatrices"] = add(np.stack(rows).transpose(0, 2, 1).reshape(-1, 16), "MAT4")
    todo = []
    for a in J["animations"]:
        if only and a["name"] not in only:
            continue
        ch = {(c["target"]["node"], c["target"]["path"]): a["samplers"][c["sampler"]] for c in a["channels"]}
        if not whole(J, a):
            assert not {sk["joints"][at[n]] for n in need} & {k for k, _ in ch}, f"{a['name']} moves some of the joints that the armours' hang on, but not the chest"
            continue
        time = ch[sk["joints"][at["spine_006"]], "translation"]["input"]
        t = acc(J, B, time)[:, 0].astype(float)
        M = np.zeros((len(t), len(need), 4, 4))
        for i, n in enumerate(need):
            k = sk["joints"][at[n]]
            x, q = ch[k, "translation"], ch[k, "rotation"]
            assert x["input"] == q["input"] == time and x["interpolation"] == q["interpolation"] == "LINEAR", f"{a['name']}: {n} has times of its own"
            L = np.tile(np.eye(4), (len(t), 1, 1))
            L[:, :3, :3], L[:, :3, 3] = turns(acc(J, B, q["output"]).astype(float)), acc(J, B, x["output"])
            M[:, i] = over @ L @ bind[at[n]]
        todo.append((a, time, t, (need, M, t[-1] - t[0], None, a["name"])))
    for (a, time, t, _), (got, W) in zip(todo, many(A.moves, [x[3] for x in todo])):
        for n, G in zip(got[len(need):], W[:, len(need):].transpose(1, 0, 2, 3)):
            G = G.astype(float)
            p = np.array(A.JOINTS[n][1], float)
            place = bind[at["root"]] @ np.concatenate([G[:, :3, :3] @ p + G[:, :3, 3], np.ones((len(t), 1))], 1).T
            for path, v, kind in (("translation", place.T[:, :3], "VEC3"), ("rotation", quats(bind[at["root"]][:3, :3] @ G[:, :3, :3]), "VEC4")):
                a["samplers"].append(dict(input=time, interpolation="LINEAR", output=add(v, kind)))
                a["channels"].append(dict(sampler=len(a["samplers"]) - 1, target=dict(node=node[n], path=path)))
    if not J["animations"]:
        del J["animations"]
    J["asset"].setdefault("extras", {})["armourJoints"] = note | dict(end=size(J, B))
    return J, B


def check(old, new):
    """Every number of the old file, and every name, place and index, is in the new one where it was. And the new joints behave."""
    (a, A_), (b, B_) = load(old), load(new)
    a, A_ = off(a, A_)
    was, now = names(a), names(b)
    say = [f"{len(was)} joints and {len(now) - len(was)} new ones"]
    assert B_[:len(A_)] == A_, "the old numbers changed"
    assert now == was + list(A.JOINTS), "joints changed or in another order"
    assert len(now) <= 255, "the game counts joints with a byte"
    c, _ = off(json.loads(json.dumps(b)), B_)
    c["buffers"], a["buffers"] = None, None
    assert c == a, "without the new joints the file isn't the old one"
    fast, jump = [], []
    for x, y in zip(a.get("animations", []), b.get("animations", [])):
        assert x["name"] == y["name"] and y["channels"][:len(x["channels"])] == x["channels"]
        extra = y["channels"][len(x["channels"]):]
        assert len(extra) == (2 * len(A.JOINTS) if whole(a, x) else 0), f"{x['name']}: {len(extra)} new tracks"
        for h in extra:
            s = y["samplers"][h["sampler"]]
            v, t, n = acc(b, B_, s["output"]).astype(float), acc(b, B_, s["input"])[:, 0], b["nodes"][h["target"]["node"]]["name"]
            assert np.isfinite(v).all(), f"{x['name']}: {n}"
            if h["target"]["path"] == "rotation":
                assert np.abs(np.linalg.norm(v, axis=1) - 1).max() < 1e-5 and ((v[1:] * v[:-1]).sum(1) > 0).all(), f"{x['name']}: {n} turns the long way round"
                w = np.degrees(2 * np.arccos(np.clip((v[1:] * v[:-1]).sum(1), -1, 1))) / np.maximum(np.diff(t), 1e-6)
                fast.append((round(float(w.max())), n, x["name"]))
            else:
                w = np.linalg.norm(np.diff(v, axis=0), axis=1) / np.maximum(np.diff(t), 1e-6)
                jump.append((round(float(w.max()), 1), n, x["name"]))
    if a.get("animations") and not fast:
        say += [f"{len(b['animations'])} clips of a layer, without tracks for them"]
    if fast:
        say += [f"{len(b['animations'])} clips", f"fastest turns (degrees a second) {sorted(fast, reverse=True)[:4]}", f"fastest places (metres a second) {sorted(jump, reverse=True)[:3]}"]
    return ", ".join(say) + f"; {len(A_) / 1e6:.1f} -> {len(B_) / 1e6:.1f} MB; the old numbers are unchanged"


def one_clip(old, new, joints, pose):
    """A cooked clip, before and after: (grown by so many bytes, the scales of its places, [(metres, degrees, frame, joint)] with the worst of every old joint that isn't the same number for number)."""
    from kfc import anim
    raw = [Path(p).read_bytes() for p in (old, new)]
    a, b = map(anim.parse, raw)
    f, n = Path(old).name, a.joint_count
    assert (a.frame_count, a.fps, a.flags) == (b.frame_count, b.fps, b.flags) and b.joint_count == n + len(A.JOINTS), f"{f}: another length, loop or number of joints"
    assert [(s.start, s.end) for s in a.segments] == [(s.start, s.end) for s in b.segments], f"{f}: cut otherwise"

    def first(c, *channels):
        return [[[t for t in ch.animated if t.joint < n], [t for t in ch.constant if t[0] < n], [j for j in ch.default if j < n]] for s in c.segments for ch in (getattr(s, k) for k in channels)]
    turns = first(a, "orientation") == first(b, "orientation")
    scales = (a.position_factor, a.position_tangent, a.scale_factor), (b.position_factor, b.position_tangent, b.scale_factor)
    if turns and scales[0] == scales[1] and first(a, "position", "scale") == first(b, "position", "scale"):
        return len(raw[1]) - len(raw[0]), scales, turns, []
    worst = [(0., 0., 0, 0)] * n
    for i in range(a.frame_count + 1):
        (q_, x_, s_), (r_, y_, z_) = anim.sample_frame(a, i, pose), anim.sample_frame(b, i, pose)
        for j in range(n):
            q, r = q_[j], r_[j]
            o = 0. if turns else 2 * np.degrees(np.arccos(min(1., abs(np.dot(q, r)) / np.linalg.norm(q) / np.linalg.norm(r))))
            assert max(abs(x - y) for x, y in zip(s_[j], z_[j])) < 1e-4, f"{f}: {joints[j]} has another size"
            worst[j] = max(worst[j], (sum((x - y) ** 2 for x, y in zip(x_[j], y_[j])) ** .5, float(o), i, j))
    return len(raw[1]) - len(raw[0]), scales, turns, [(*w[:3], joints[w[3]]) for w in worst]


def cooked(old, new):
    """The clips as the game gets them, every frame of them. Joint by joint the same numbers; where the cook rounds otherwise (one scale for all places in a clip), the same movement to a fifth of a millimetre and a twentieth of a degree."""
    sys.path.insert(0, str(Path(os.environ["KILN_CANDIDATE_ROOT"]) / "tools" / "kfc"))
    old, new = Path(old), Path(new)
    files = sorted(f.name for f in old.glob("clip_*.bin") if not f.name.endswith((".events.bin", ".notify.bin")))
    order = {b: [[j["name"] for j in json.loads((d / f"{b}.skeleton.json").read_text())["joints"]] for d in (old, new)] for b in ("warhorse", "pegasus")}
    pose = {b: [[tuple(j[k]) for j in json.loads((new / f"{b}.skeleton.json").read_text())["joints"]] for k in ("rotation", "translation", "scale")] for b in order}
    for b, (was, now) in order.items():
        assert now == was + list(A.JOINTS), f"{b}: the cooked skeleton has other joints or another order"
    gone = [f for f in files if not (new / f).exists()]
    assert not gone, f"{len(gone)} clips are gone: {gone[:4]}"
    body = [f[5:].split(".")[0] for f in files]
    done = many(one_clip, [(old / f, new / f, order[b][0], pose[b]) for f, b in zip(files, body)])
    same = [f for f, d in zip(files, done) if not d[3]]
    print(f"{len(files)} cooked clips: {len(same)} with the very same numbers for every old joint, {len(files) - len(same)} rounded otherwise; the turns are the very same in {sum(d[2] for d in done)}; {sum(d[0] for d in done) / 1e6:.1f} MB more")
    near = sorted(((*w, f) for f, d in zip(files, done) for w in d[3]), reverse=True)
    if near:
        print(f"worst place: {near[0][0] * 1000:.3f} mm, {near[0][3]} at frame {near[0][2]} of {near[0][4]}; worst turn: {max(w[1] for w in near):.4f} degrees")
        for f, d in zip(files, done):
            if d[3]:
                print(f"  {f}: {max(d[3])[0] * 1000:.3f} mm; a step of the places {d[1][0][0] * 1000:.4f} -> {d[1][1][0] * 1000:.4f} mm, of their speeds {d[1][0][1] * 1e6:.3f} -> {d[1][1][1] * 1e6:.3f}")
    far = [q for q in near if q[0] > 2e-4 or q[1] > .05]
    assert not far, f"{len(far)} joints moved, worst {far[0]}"


def main(a):
    if a[:1] == ["--cooked"]:
        return cooked(a[1], a[2])
    if a[:1] == ["--check"]:
        return print(f"{a[2]}: {check(a[1], a[2])}")
    out = a[:1] == ["--off"]
    for path in a[out:]:
        J, B = load(path)
        if small(J):
            if out or names(J)[-len(A.JOINTS):] != list(A.JOINTS):
                sys.exit(f"{path} is packed small already (art/anim/smaller.py), so joints can't be put in or taken out any more: write the clips anew, then run this.")
            print(path, "has the armours' joints and is packed small: nothing to do")
            continue
        J, B = off(J, B)
        save(path, *((J, B) if out else on(J, B)))
        if not out and J.get("animations") and not J.get("meshes"):
            smaller.smaller(path)
        print(path, "without" if out else "with", "the armours' joints:", len(names(load(path)[0])), "joints")


if __name__ == "__main__":
    main(sys.argv[1:])
