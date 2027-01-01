#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The same triangles for less work of the graphics card: nothing here changes what is seen.

  python3 art/tools/lean_models.py --look FILE...     what it would do, writes nothing
  python3 art/tools/lean_models.py FILE...            in place; a file that is already done stays as it is

round_looks.py calls it as its last step, so models/ is done and art/full keeps the order and the points the file was made with. By hand only for what no round_looks.py goes over:
the net on the dragon (models/sized/dragon*_net*.glb, art/trap/carried.py). The rest of models/sized is made of files that are done (art/dragon/size.py).

What it does, to each paint of a mesh:
  points      that are the same in every number (place, normal, tangent, picture, colour, joints, weights) are kept once. A file without tangents gets them in the cook, summed over the triangles of a point:
              there two points are the same only when their tangents come out the same as well, as far as the game stores them.
  parts       a paint in several parts, because a part has room for 65,535 points, gets as few as it needs now: each is a draw call.
  order       of the triangles: the card works out a point once for the triangles that stand close together (lean_models.c). Then the points in the order they are first asked for.
A cut between two parts goes where no point is on both sides, and where the sum of a point's tangents hangs on the order, its triangles keep theirs.
Every triangle keeps its first corner and its side. Triangles that lie exactly on each other, facing the same way, stay in their old order among themselves: the first one drawn is the one seen.
For the same reason a part that lies mostly in one plane (the net on the ground, far away: strips over strips) keeps its order altogether.
A mesh whose paint is blended would need its order; the mod has none (blocks/*.materials.json: opaque, metal, cloth, cutout, dithered)."""
import ctypes
import hashlib
import json
import os
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
MARK, ROOM = "lean", 65_534          # as many points as a part may have (ModelFilesTests; the game's numbers end at 65,535)
GROUP = 32, 40                       # points and triangles a card takes at once (about what the makers' cards do)
_native = None


def native():
    """lean_models.c, compiled once for each version of it."""
    global _native
    if _native is None:
        source = HERE / "lean_models.c"
        made = Path(tempfile.gettempdir()) / f"lean_models-{os.getuid() if hasattr(os, 'getuid') else 0}-{hashlib.sha256(source.read_bytes()).hexdigest()[:16]}.so"
        if not made.exists():
            new = made.with_suffix(f".{os.getpid()}")
            subprocess.run([os.environ.get("CC", "cc"), "-O2", "-ffp-contract=off", "-shared", "-fPIC", "-o", new, source, "-lm"], check=True)
            os.replace(new, made)
        _native = ctypes.CDLL(str(made))
        _native.lean_groups.restype = ctypes.c_int64
        _native.lean_groups.argtypes = [ctypes.c_void_p, ctypes.c_int64, ctypes.c_int64, ctypes.c_int, ctypes.c_int]
        _native.lean_order.argtypes = [ctypes.c_void_p, ctypes.c_int64, ctypes.c_int64, ctypes.c_int, ctypes.c_float, ctypes.c_float, ctypes.c_float, ctypes.c_void_p]
    return _native


def worked_out(index, points):
    """Points the card works out for these triangles."""
    index = np.ascontiguousarray(index, "u4").ravel()
    return native().lean_groups(index.ctypes.data, len(index), points, *GROUP)


def order(index, points):
    """The triangles' numbers in the best of a few orders, the one they have among them."""
    index = np.ascontiguousarray(index, "u4")
    best, least = np.arange(len(index), dtype="u4"), worked_out(index, points)
    for cache, decay, last, boost in ((16, 1.5, .75, 2.), (24, 1.5, .75, 2.), (32, 1.5, .75, 2.), (16, 1., .85, 3.), (32, 1., .85, 3.)):
        out = np.empty(len(index), "u4")
        native().lean_order(index.ctypes.data, index.size, points, cache, decay, last, boost, out.ctypes.data)
        now = worked_out(index[out], points)
        if now < least:
            best, least = out, now
    return best


def rows(*columns):
    """Each row of all the columns as one value to compare."""
    flat = np.concatenate([np.ascontiguousarray(c).view("u1").reshape(len(c), -1) for c in columns], 1)
    return np.ascontiguousarray(flat).view(f"V{flat.shape[1]}").ravel()


def tangents(P, N, UV, T):
    """What Kiln's cook makes of a mesh without tangents (tools/modelcook/cook/geometry.py), as the game stores them: ten bits a number and the side."""
    P, N, UV = P.astype("f8"), N.astype("f8"), UV.astype("f8")
    a, b, c = T.T
    e1, e2, d1, d2 = P[b] - P[a], P[c] - P[a], UV[b] - UV[a], UV[c] - UV[a]
    r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    ok = np.abs(r) >= 1e-20
    r = np.where(ok, 1 / np.where(ok, r, 1), 0)[:, None]
    s, t = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * r, (e2 * d1[:, :1] - e1 * d2[:, :1]) * r
    tan, bit = np.zeros_like(P), np.zeros_like(P)
    np.add.at(tan, T.ravel(), np.repeat(s, 3, 0))
    np.add.at(bit, T.ravel(), np.repeat(t, 3, 0))
    x = tan - N * (N * tan).sum(1, keepdims=True)
    none = (x * x).sum(1) < 1e-20
    x[none] = np.cross(N[none], np.where(np.abs(N[none][:, 2:]) < .9, (0., 0., 1.), (1., 0., 0.)))
    x /= np.maximum(np.sqrt((x * x).sum(1, keepdims=True)), 1e-12)
    side = (np.cross(N, x) * bit).sum(1) < 0
    return np.concatenate([np.round(x * 511).astype("i2"), side[:, None].astype("i2")], 1)


def ties(P, before, after):
    """Triangles on exactly the same three places, facing the same way: puts them into their places in `after` in the order they had in `before` (numbers of triangles, `P` their corners' places)."""
    _, place = np.unique(rows(P.reshape(-1, 3)), return_inverse=True)
    place = place.reshape(-1, 3)
    turn = place.argmin(1)
    same = np.take_along_axis(place, (turn[:, None] + np.arange(3)) % 3, 1)     # the same side: the same way round
    _, kind, many = np.unique(same, axis=0, return_inverse=True, return_counts=True)
    kind = kind.ravel()
    twice = many[kind[after]] > 1
    spots = np.flatnonzero(twice)
    if len(spots):
        k = kind[after[spots]]
        after = after.copy()
        by_spot, by_age = np.lexsort((spots, k)), np.lexsort((before[after[spots]], k))
        after[spots[by_spot]] = after[spots][by_age]
    return after


def flat(P):
    """Whether more than half of the triangles (`P` their corners' places) lie in one plane, where they may overlap."""
    P = P.astype("f8")
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    size = np.linalg.norm(n, axis=1)
    n, some = n[size > 1e-12] / size[size > 1e-12, None], P[size > 1e-12, 0]
    if not len(n):
        return False
    n *= np.sign(n[np.arange(len(n)), np.abs(n).argmax(1)])[:, None]
    planes = np.concatenate([np.round(n, 3), np.round((n * some).sum(1), 4)[:, None]], 1) + 0.
    return np.unique(planes, axis=0, return_counts=True)[1].max() * 2 > len(P)


def together(T, some):
    """These triangles in their old order, each heap that hangs together in the places it has."""
    some, home = np.asarray(some), {}

    def top(v):
        while home.setdefault(v, v) != v:
            home[v] = home[home[v]]
            v = home[v]
        return v
    for a, b, c in T[some].tolist():
        home[top(b)] = top(a)
        home[top(c)] = top(a)
    heap = np.array([top(v) for v in T[some][:, 0].tolist()])
    out, places, old = some.copy(), np.lexsort((np.arange(len(some)), heap)), np.lexsort((some, heap))
    out[places] = some[old]
    return out


def split(T, points):
    """As few parts as hold these triangles, in this order: [(its points in the order they are first asked for, its triangles)]. Cut where no point is on both sides, if there is such a place."""
    cut = [0]
    if points > ROOM:
        last = np.zeros(points, "i8")
        last[T.ravel()] = np.repeat(np.arange(len(T)), 3)
        free = np.flatnonzero(np.maximum.accumulate(last[T].max(1)) == np.arange(len(T))) + 1      # after these many triangles every point so far is done with
        while True:
            seen, end = set(), len(T)
            for t in range(cut[-1], len(T)):
                seen.update(T[t].tolist())
                if len(seen) > ROOM:
                    end = t
                    break
            if end == len(T):
                break
            whole = free[(free > cut[-1]) & (free <= end)]
            cut.append(int(whole[-1]) if len(whole) else end)
    made = []
    for a, b in zip(cut, [*cut[1:], len(T)]):
        own, at, corner = np.unique(T[a:b], return_index=True, return_inverse=True)
        by_use = np.argsort(at)
        rank = np.empty(len(own), "i8")
        rank[by_use] = np.arange(len(own))
        made.append((own[by_use], rank[corner.ravel()].reshape(-1, 3)))
    return made


def lean(doc, rest):
    """doc, the buffer -> doc, the buffer, [(paint, parts, points, worked out) before and after]."""
    def read(i):
        a, v = doc["accessors"][i], doc["bufferViews"][doc["accessors"][i]["bufferView"]]
        d, wide = np.dtype(TYPES[a["componentType"]]), WIDE[a["type"]]
        assert "sparse" not in a and v.get("byteStride", d.itemsize * wide) == d.itemsize * wide, "interleaved or sparse"
        return np.frombuffer(rest, d, a["count"] * wide, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, wide)

    told, new, gone = [], {}, set()          # new: accessor -> its rows now
    used = [i for m in doc["meshes"] for p in m["primitives"] for i in (*p["attributes"].values(), p["indices"])]
    for mesh in doc["meshes"]:
        paints = {}
        for p in mesh["primitives"]:
            assert p.get("mode", 4) == 4 and not p.get("targets")
            paints.setdefault((p.get("material"), tuple((k, doc["accessors"][i]["componentType"], doc["accessors"][i]["type"], doc["accessors"][i].get("normalized", False)) for k, i in p["attributes"].items())), []).append(p)
        kept = []
        for (paint, _), parts in paints.items():
            names = list(parts[0]["attributes"])
            assert all(used.count(i) == 1 for p in parts for i in (*p["attributes"].values(), p["indices"])), "an accessor two parts share"
            columns = [[read(p["attributes"][k]) for k in names] for p in parts]
            sizes = [len(c[0]) for c in columns]
            index = [read(p["indices"]).reshape(-1, 3).astype("i8") for p in parts]
            keys = []
            for c, t in zip(columns, index):
                have = dict(zip(names, c))
                keys.append(rows(*(x + 0 if x.dtype.kind == "f" else x for x in c), *([] if "TANGENT" in have else [tangents(have["POSITION"], have["NORMAL"], have["TEXCOORD_0"], t)])))
            start = np.cumsum([0, *sizes])
            T = np.concatenate([t + s for t, s in zip(index, start)])
            whole = [np.concatenate([c[i] for c in columns]) for i in range(len(names))]
            _, first, to = np.unique(np.concatenate(keys), return_index=True, return_inverse=True)
            to = first[to.ravel()][T]                    # each corner's point, by the first that is the same
            asked, to = np.unique(to, return_inverse=True)
            to = to.reshape(-1, 3)
            P = whole[names.index("POSITION")][asked]
            best = np.arange(len(to)) if flat(P[to]) else ties(P[to], np.arange(len(to)), order(to, len(asked)))
            summed = None if "TANGENT" in names else np.concatenate([tangents(*(c[names.index(k)] for k in ("POSITION", "NORMAL", "TEXCOORD_0")), t)[t] for c, t in zip(columns, index)])
            for again in range(9):
                made = split(to[best], len(asked))
                if summed is None:
                    break
                # Where left and right meet, a point's tangents cancel out, and the order of the sum decides what is left: there the triangles go back into their old order among themselves.
                now = np.concatenate([tangents(*(whole[names.index(k)][asked[v]] for k in ("POSITION", "NORMAL", "TEXCOORD_0")), t)[t] for v, t in made])
                other = to[best][(now != summed[best]).any(2)]
                if not len(other):
                    break
                assert again < 8, f"{len(set(other.tolist()))} points whose tangents would come out differently"
                of_other = np.isin(to[best], other).any(1)
                best[of_other] = together(to, best[of_other])
            made = [(asked[v], t) for v, t in made]
            before = sum(worked_out(t, n) for t, n in zip(index, sizes))
            after = sum(worked_out(t, len(v)) for v, t in made)
            assert len(made) <= len(parts)
            told.append((paint, (len(parts), sum(sizes), before), (len(made), sum(len(v) for v, _ in made), after), len(T)))
            for p, (v, t) in zip(parts, made):
                for k, i in p["attributes"].items():
                    new[i] = whole[names.index(k)][v]
                new[p["indices"]] = t.reshape(-1, 1).astype(TYPES[doc["accessors"][p["indices"]]["componentType"]])
            for p in parts[len(made):]:
                gone |= {*p["attributes"].values(), p["indices"]}
            kept += [id(p) for p in parts[:len(made)]]
        mesh["primitives"] = [p for p in mesh["primitives"] if id(p) in kept]

    same = not gone and all(len(v) == doc["accessors"][i]["count"] for i, v in new.items())
    if same:                                             # every number stays where it is, only the rows change places
        out = bytearray(rest)
        for i, v in new.items():
            a = doc["accessors"][i]
            at = doc["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)
            out[at:at + v.nbytes] = v.tobytes()
        return doc, bytes(out), told
    # Fewer points: what is left closes up. A view that several accessors share keeps its place among the others and every one of them its own bytes.
    views, count = {}, {}
    for i, a in enumerate(doc["accessors"]):
        if i not in gone and "bufferView" in a:
            views.setdefault(a["bufferView"], []).append(i)
    for v, view in enumerate(doc["bufferViews"]):
        if v not in views and any(a.get("bufferView") == v for a in doc["accessors"]):
            count[v] = None                              # only parts that are gone
    out, order_, number = bytearray(), [], {}
    for v, view in enumerate(doc["bufferViews"]):
        if v in count:
            continue
        out += b"\0" * (-len(out) % 4)
        begin, old = len(out), rest[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]
        if any(i in new for i in views.get(v, ())):
            for i in views[v]:
                a = doc["accessors"][i]
                out += b"\0" * (-(len(out) - begin) % 4)
                data = new[i] if i in new else read(i)
                at = len(out) - begin
                out += data.tobytes()
                a.pop("byteOffset", None)
                if at:
                    a["byteOffset"] = at
                a["count"] = len(data) * (1 if a["type"] != "SCALAR" else data.shape[1])
        else:
            out += old
        view["byteOffset"], view["byteLength"] = begin, len(out) - begin
        number[v] = len(order_)
        order_.append(view)
    doc["bufferViews"] = order_
    stays = [i for i in range(len(doc["accessors"])) if i not in gone]
    as_now = {i: n for n, i in enumerate(stays)}
    doc["accessors"] = [doc["accessors"][i] for i in stays]
    for a in doc["accessors"]:
        if "bufferView" in a:
            a["bufferView"] = number[a["bufferView"]]
    for m in doc["meshes"]:
        for p in m["primitives"]:
            p["attributes"], p["indices"] = {k: as_now[i] for k, i in p["attributes"].items()}, as_now[p["indices"]]
    for s in doc.get("skins", []):
        if "inverseBindMatrices" in s:
            s["inverseBindMatrices"] = as_now[s["inverseBindMatrices"]]
    for a in doc.get("animations", []):
        for s in a["samplers"]:
            s["input"], s["output"] = as_now[s["input"]], as_now[s["output"]]
    for picture in doc.get("images", []):
        if "bufferView" in picture:
            picture["bufferView"] = number[picture["bufferView"]]
    doc["asset"].get("extras", {}).pop("armourJoints", None)          # where they begin in the numbers (art/anim/armour_joints.py): no longer true
    return doc, bytes(out), told


def file(data):
    """The bytes of a .glb -> the bytes it has afterwards, and what was won. One that is done comes back as it is."""
    size, = struct.unpack_from("<I", data, 12)
    doc = json.loads(data[20:20 + size])
    if not doc.get("meshes") or (doc.get("extras") or {}).get(MARK):
        return data, []
    doc, rest, told = lean(doc, data[28 + size:28 + size + doc["buffers"][0]["byteLength"]])
    rest += b"\0" * (-len(rest) % 4)
    for m in doc["meshes"]:
        for p in m["primitives"]:
            a = doc["accessors"][p["attributes"]["POSITION"]]
            at = doc["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)
            v = np.frombuffer(rest, "<f4", a["count"] * 3, at).reshape(-1, 3)
            a["min"], a["max"] = v.min(0).tolist(), v.max(0).tolist()
    doc["buffers"][0]["byteLength"] = len(rest)
    doc.setdefault("extras", {})[MARK] = True             # beside "asset", whose own are art/dragon/size.py's
    text = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    text += b" " * (-len(text) % 4)
    paints = [m.get("name", "") for m in doc.get("materials", [])]
    return struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(rest), len(text), 0x4E4F534A) + text + struct.pack("<II", len(rest), 0x4E4942) + rest, [(paints[p] if p is not None else "", *more) for p, *more in told]


def main():
    look, names = "--look" in sys.argv, [Path(a) for a in sys.argv[1:] if not a.startswith("--")]
    if not names:
        sys.exit(__doc__)
    for path in names:
        old = path.read_bytes()
        new, told = file(old)
        if not told:
            print(f"{path}: done before")
            continue
        (parts, points, work), (parts_, points_, work_) = (np.array([t[k] for t in told]).sum(0) for k in (1, 2))
        print(f"{path}: {sum(t[3] for t in told)} triangles, parts {parts} -> {parts_}, points {points} -> {points_}, worked out {work} -> {work_}, {len(old) / 1e6:.2f} -> {len(new) / 1e6:.2f} MB")
        if not look:
            path.with_suffix(".new").write_bytes(new)
            os.replace(path.with_suffix(".new"), path)


if __name__ == "__main__":
    main()
