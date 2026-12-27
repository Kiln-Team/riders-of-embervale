#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The places where one looked into the crocodile, closed: python3 art/croc/close_skin.py (from the repository's root).

Found by looking at every picture of all clips from 23 sides (out/mounts/armour/croc/NOTES.md). Two kinds:
  holes  The end of the tail was open (a slit 9 cm high, right before the rider's camera), every claw was open at its root, and on the head a few single triangles were missing. Each gets a cover: its corners lie exactly on
         the rim and go with the same joints, its picture is that of the skin beside it, mirrored at the edge.
  folds  Where a leg swings far, the skin at hip and shoulder turns inside out for a hand's breadth, and one saw its back. These faces (folds.json) get a second side: the same corners once more, the other way round, so that there
         is skin whichever way it lies. "turned" ones get their own light, away from the body.
Nothing that was there moves: every old corner and triangle stays where it was, number for number; the new ones stand at the end. It works on the models in full quality (art/full) and rounds them for the package as
art/tools/round_looks.py does. A model that is closed already is left alone."""
import json
import struct
import sys
from collections import defaultdict
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art/tools")]
FULL, OUT = ROOT / "art/full/models/mounts/croc", ROOT / "models/mounts/croc"
FOLDS = Path(__file__).with_name("folds.json")
SMALL = 6.                                                                                    # cm2: a triangle that is missing on the head
KIND, WIDE = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}, {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def pieces(n, edges):
    """The number of the piece each corner belongs to."""
    top = np.arange(n)
    while True:
        a, b = top[edges[:, 0]], top[edges[:, 1]]
        low = np.minimum(a, b)
        new = top.copy()
        np.minimum.at(new, a, low)
        np.minimum.at(new, b, low)
        new = new[new]
        if (new == top).all():
            return top
        top = new


def rings(P, F):
    """Where skin is missing: edges that are walked more often one way than the other, as closed rings of corners that lie on one place (the direction is that of the missing faces); and the size of the piece each is on."""
    place = np.unique(np.round(P / 2e-5).astype("i8"), axis=0, return_inverse=True)[1].ravel()
    G = place[F]
    G = G[(G[:, 0] != G[:, 1]) & (G[:, 1] != G[:, 2]) & (G[:, 0] != G[:, 2])]
    D = np.vstack([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]])
    U, which = np.unique(np.sort(D, 1), axis=0, return_inverse=True)
    more = np.bincount(which.ravel(), np.where(D[:, 0] < D[:, 1], 1, -1)).astype(int)
    top = pieces(place.max() + 1, U)
    size = np.bincount(top[G[:, 0]], minlength=place.max() + 1)
    after = defaultdict(list)
    for i in np.flatnonzero(more):
        a, b = U[i][::-1] if more[i] > 0 else U[i]
        after[int(a)] += [int(b)] * abs(int(more[i]))
    out = []
    while after:
        path = [next(iter(after))]
        at = {path[0]: 0}
        while path:
            c = path[-1]
            if not after.get(c):
                after.pop(c, None)
                at.pop(path.pop(), None)
                continue
            b = after[c].pop()
            if b in at:
                out.append(path[at[b]:])
                for x in path[at[b] + 1:]:
                    at.pop(x)
                path = path[:at[b] + 1]
            else:
                at[b] = len(path)
                path.append(b)
    return place, [(r, int(size[top[r[0]]])) for r in out if len(r) > 2]


def cover(Q):
    """The triangles over a ring of places that take the least skin, and how much (m2)."""
    n = len(Q)
    cost, cut = np.zeros((n, n)), np.zeros((n, n), int)
    for d in range(2, n):
        for i in range(n - d):
            j = i + d
            cost[i, j], cut[i, j] = min((cost[i, k] + cost[k, j] + np.linalg.norm(np.cross(Q[k] - Q[i], Q[j] - Q[i])) / 2 + 1e-7 * np.linalg.norm(Q[i] - Q[j]), k) for k in range(i + 1, j))
    out, todo = [], [(0, n - 1)]
    while todo:
        i, j = todo.pop()
        if j - i > 1:
            out.append((i, cut[i, j], j))
            todo += [(i, cut[i, j]), (cut[i, j], j)]
    return cost[0, n - 1], np.array(out)


def beside(P, F, UV, same, R):
    """The picture for the corners R of a cover: that of the biggest triangle at its rim, mirrored at their common edge."""
    best = (0,)
    for i in range(len(R)):
        j = (i + 1) % len(R)
        for t in np.flatnonzero(np.isin(F, same[i]).any(1) & np.isin(F, same[j]).any(1)):
            size = np.linalg.norm(np.cross(P[F[t, 1]] - P[F[t, 0]], P[F[t, 2]] - P[F[t, 0]]))
            best = max(best, (np.linalg.norm(R[j] - R[i]) * min(size, 1e-3), int(t), i, j))
    _, t, i, j = best
    a, e = R[i], unit(R[j] - R[i])
    third = P[F[t]].mean(0) - a
    up = unit(third - e * (third @ e))
    X = np.column_stack([(P[F[t]] - a) @ e, (P[F[t]] - a) @ up, np.ones(3)])
    M = np.linalg.solve(X, UV[F[t]].astype(float))
    off = R - a - ((R - a) @ e)[:, None] * e
    return np.column_stack([(R - a) @ e, np.linalg.norm(off, axis=1), np.ones(len(R))]) @ M


def apart(q, start, count, same):
    """How differently the corners of a ring go with the joints: 0 = all alike, 1 = one goes with the upper jaw only, another with the lower."""
    w = np.zeros((len(same), 256))
    for i, s in enumerate(same):
        m = next(m for m in q if start[m] <= s[0] < start[m] + count[m])
        np.add.at(w[i], q[m]["JOINTS_0"][s[0] - start[m]].astype(int), q[m]["WEIGHTS_0"][s[0] - start[m]].astype(float))
    w /= w.sum(1, keepdims=True)
    return abs(w[:, None] - w[None]).sum(2).max() / 2


def close(data, level):
    """The bytes of a model -> the bytes with everything closed, or None if it is."""
    size, = struct.unpack_from("<I", data, 12)
    doc, blob = json.loads(data[20:20 + size]), data[28 + size:]

    def numbers(i):
        a, n = doc["accessors"][i], WIDE[doc["accessors"][i]["type"]]
        return np.frombuffer(blob, KIND[a["componentType"]], a["count"] * n, doc["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(-1, n)
    part = {doc["materials"][p["material"]]["name"]: {**p["attributes"], "F": p["indices"]} for p in doc["meshes"][0]["primitives"]}
    q = {m: {k: numbers(i) for k, i in at.items()} for m, at in part.items() if m in ("hide", "head")}
    folds = json.loads(FOLDS.read_text())[level]
    if len(q["hide"]["F"]) // 3 != folds["faces"]:
        return None
    new, faces = {m: defaultdict(list) for m in q}, {m: [] for m in q}
    count = {m: len(q[m]["POSITION"]) for m in q}
    # ---- holes, on both parts together: the skin runs on from one to the other
    names, old = list(q), dict(count)
    P = np.vstack([q[m]["POSITION"] for m in names]).astype(float)
    start = dict(zip(names, np.cumsum([0] + [count[m] for m in names])))
    F = np.vstack([q[m]["F"].reshape(-1, 3).astype(int) + start[m] for m in names])
    UV = np.vstack([q[m]["TEXCOORD_0"] for m in names])
    place, all_ = rings(P, F)
    done = defaultdict(lambda: [0, 0.])
    body = max(s for _, s in all_)
    for ring, piece in all_:
        same = [np.flatnonzero(place == r) for r in ring]
        R = P[[s[0] for s in same]]
        claw, tail = piece < 90 and R[:, 1].max() < .2, piece == body and R[:, 2].max() < -4.2
        if len(ring) > 24 or not (claw or tail or level == "" and piece == body):
            continue
        area, T = cover(R)
        if not (claw or tail) and (not .2 < area * 1e4 < SMALL or apart(q, start, old, same) > .25):
            continue
        N = np.cross(R[T[:, 1]] - R[T[:, 0]], R[T[:, 2]] - R[T[:, 0]])
        n = np.zeros_like(R)
        for k in range(3):
            np.add.at(n, T[:, k], N)
        inside = lambda m, s: (s >= start[m]) & (s < start[m] + old[m])
        m = next(m for m in reversed(names) if all(inside(m, s).any() for s in same))          # the part whose picture it takes: one that has all its corners
        mine = [int(s[inside(m, s)][0] - start[m]) for s in same]
        own = inside(m, F).all(1)
        for k in ("POSITION", "JOINTS_0", "WEIGHTS_0"):
            new[m][k].append(q[m][k][mine])
        new[m]["NORMAL"].append(unit(n))
        new[m]["TEXCOORD_0"].append(beside(P, F[own], UV, same, R))
        faces[m].append(T + count[m])
        count[m] += len(R)
        what = "claws" if claw else "tail" if tail else "head"
        done[what][0] += 1
        done[what][1] += area * 1e4
    # ---- folds
    H = q["hide"]["F"].reshape(-1, 3).astype(int)
    faces["hide"].append(H[folds["same"]][:, ::-1])
    v, r = np.unique(H[folds["turned"]], return_inverse=True)
    if len(v):
        for k in ("POSITION", "JOINTS_0", "WEIGHTS_0", "TEXCOORD_0"):
            new["hide"][k].append(q["hide"][k][v])
        new["hide"]["NORMAL"].append(-q["hide"]["NORMAL"][v].astype(float))
        faces["hide"].append(r.reshape(-1, 3)[:, ::-1] + count["hide"])
        count["hide"] += len(v)
    print(f"  croc{level}: closed " + ", ".join(f"{n} at the {w} ({a:.0f} cm2)" for w, (n, a) in done.items()) + f"; second sides for {len(folds['same']) + len(folds['turned'])} triangles; {sum(len(x) for f in faces.values() for x in f)} new triangles, {sum(count[m] - len(q[m]['POSITION']) for m in q)} new corners")
    grown = {}
    for m in q:
        for k, x in new[m].items():
            t = q[m][k].dtype
            grown[part[m][k]] = np.vstack([q[m][k]] + [y.astype(t) for y in x])
        f = np.concatenate([q[m]["F"].ravel()] + [x.ravel() for x in faces[m]])
        assert f.max() < 65535
        grown[part[m]["F"]] = f.astype(q[m]["F"].dtype)
    out = b""
    views = {doc["accessors"][i]["bufferView"]: x for i, x in grown.items()}
    assert len(views) == len(grown)
    for i, v in enumerate(doc["bufferViews"]):
        x = views[i].tobytes() if i in views else blob[v["byteOffset"]:v["byteOffset"] + v["byteLength"]]
        out += b"\0" * (-len(out) % 4)
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out += x
    for i, x in grown.items():
        a = doc["accessors"][i]
        a["count"] = len(x) if a["type"] != "SCALAR" else x.size
        if "min" in a:
            a["min"], a["max"] = x.min(0, keepdims=x.ndim == 1).tolist(), x.max(0, keepdims=x.ndim == 1).tolist()
    out += b"\0" * (-len(out) % 4)
    doc["buffers"] = [{"byteLength": len(out)}]
    text = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    text += b" " * (-len(text) % 4)
    return struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(out), len(text), 0x4E4F534A) + text + struct.pack("<I4s", len(out), b"BIN\0") + out


if __name__ == "__main__":
    from round_looks import model
    full, out = (Path(x) for x in sys.argv[1:3]) if len(sys.argv) > 2 else (FULL, OUT)     # another place to try it
    for level in ("", "_lod1", "_lod2", "_lod3"):
        f = full / f"croc{level}.glb"
        data = close(f.read_bytes(), level)
        if data is None:
            print(f"  {f.name}: closed already")
            continue
        f.write_bytes(data)
        (out / f.name).write_bytes(model(data))
        print(f"  {f.name}: {f.stat().st_size} bytes")
