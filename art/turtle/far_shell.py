#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The shell of the turtle's farthest model (from 60 m), made again: python3 art/turtle/far_shell.py (from the repository's root).

When that model was thinned, the whole right flank of its shell got lost, and from the right one looked into the hollow animal. Here the shell of the next nearer model is thinned to the same number of triangles, one edge at a time, always the
one whose loss changes the shape least; a corner is only ever moved onto its neighbor, together with its place in the picture, so nothing is smeared across the picture's seams. Everything else in the model stays as it is. It works on the models
in full quality (art/full) and rounds them for the package as art/tools/round_looks.py does. A model that has its right flank is left alone."""
import heapq
import json
import struct
import sys
from collections import defaultdict
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art/tools")]
FULL, OUT = ROOT / "art/full/models/mounts/turtle", ROOT / "models/mounts/turtle"
WANT, JUMP = 1240, .05                                                                        # triangles; how far apart two places in the picture may lie (of its width) to be one from 60 m away
KIND, WIDE = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}, {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read(data):
    size, = struct.unpack_from("<I", data, 12)
    doc, blob = json.loads(data[20:20 + size]), data[28 + size:]

    def numbers(i):
        a, n = doc["accessors"][i], WIDE[doc["accessors"][i]["type"]]
        return np.frombuffer(blob, KIND[a["componentType"]], a["count"] * n, doc["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(-1, n)
    part = next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "shell")
    return doc, blob, part, {**{k: numbers(i) for k, i in part["attributes"].items()}, "F": numbers(part["indices"]).reshape(-1, 3).astype(int)}


def thin(P, F, UV, want):
    """The faces F over the corners P (some stand on one place: a seam of the picture runs there) -> as many as are wanted, of the same corners"""
    _, first, same = np.unique(np.column_stack([np.round(P / 2e-5), np.round(UV * 8192)]).astype("i8"), axis=0, return_index=True, return_inverse=True)
    F = first[same.ravel()][F]                                                                # corners that differ only in their light are one
    place = np.unique(np.round(P / 2e-5).astype("i8"), axis=0, return_inverse=True)[1].ravel()
    X = np.zeros((place.max() + 1, 3))
    X[place] = P
    G = place[F]
    F = F[(G[:, 0] != G[:, 1]) & (G[:, 1] != G[:, 2]) & (G[:, 0] != G[:, 2])]
    face = [list(map(int, f)) for f in F]
    at = [set() for _ in X]                                                                   # the faces round each place
    Q = np.zeros((len(X), 4, 4))
    for i, f in enumerate(face):
        p = [place[c] for c in f]
        n = np.cross(X[p[1]] - X[p[0]], X[p[2]] - X[p[0]])
        a = np.linalg.norm(n)
        q = np.append(n / max(a, 1e-12), 0)
        q[3] = -q[:3] @ X[p[0]]
        for c in p:
            at[c].add(i)
            Q[c] += np.outer(q, q) * a
    edges = defaultdict(list)
    for i, f in enumerate(face):
        for k in range(3):
            edges[tuple(sorted((place[f[k]], place[f[(k + 1) % 3]])))].append(i)
    for (a, b), who in edges.items():                                                        # an open edge holds its line
        if len(who) == 1:
            p = [X[place[c]] for c in face[who[0]]]
            m = np.cross(np.cross(p[1] - p[0], p[2] - p[0]), X[b] - X[a])
            m /= max(np.linalg.norm(m), 1e-12)
            q = np.append(m, -m @ X[a])
            for c in (a, b):
                Q[c] += np.outer(q, q) * 3 * ((X[b] - X[a]) @ (X[b] - X[a]))
    age, left, heap = np.zeros(len(X), int), len(face), []
    around = lambda a: {int(place[c]) for i in at[a] for c in face[i]} - {a}

    def offer(a, b):
        v = np.append(X[b], 1)
        heapq.heappush(heap, (float(v @ (Q[a] + Q[b]) @ v) + 1e-7 * float((X[a] - X[b]) @ (X[a] - X[b])), a, b, int(age[a]), int(age[b])))
    for a, b in edges:
        offer(int(a), int(b))
        offer(int(b), int(a))
    while left > want and heap:
        _, a, b, i, j = heapq.heappop(heap)
        if age[a] != i or age[b] != j or not at[a]:
            continue
        gone = at[a] & at[b]
        if len(around(a) & around(b)) != len(gone):                                          # it would fold onto itself
            continue
        to = {}
        for t in gone:                                                                       # which corner at b goes with which corner at a: on the same side of a seam
            c = {int(place[v]): v for v in face[t]}
            to.setdefault(c[a], c[b])
        stay, good = at[a] - gone, True
        there = {v for t in at[b] for v in face[t] if place[v] == b}
        for t in stay:
            v = next(v for v in face[t] if place[v] == a)
            if v not in to:                                                                  # across a seam only where the picture runs on nearby
                to[v] = min(there, key=lambda c: np.hypot(*(UV[c] - UV[v])))
                if np.hypot(*(UV[to[v]] - UV[v])) > JUMP:
                    del to[v]
            old, new = [X[place[c]] for c in face[t]], [X[b] if c == v else X[place[c]] for c in face[t]]
            n0, n1 = np.cross(old[1] - old[0], old[2] - old[0]), np.cross(new[1] - new[0], new[2] - new[0])
            if v not in to or n0 @ n1 < .25 * np.linalg.norm(n0) * np.linalg.norm(n1) or np.linalg.norm(n1) < 1e-7:
                good = False
                break
        if not good:
            continue
        for t in stay:
            face[t] = [to.get(c, c) for c in face[t]]
            at[b].add(t)
        for t in gone:
            for c in face[t]:
                at[place[c]].discard(t)
            face[t] = None
        left -= len(gone)
        at[a] = set()
        Q[b] += Q[a]
        age[a] += 1
        age[b] += 1
        for c in around(b):
            offer(b, c)
            offer(c, b)
    return np.array([f for f in face if f])


def flank(q):
    """How much of its right side the shell has, m2"""
    T = q["POSITION"].astype(float)[q["F"]]
    c = T.mean(1)
    return np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1)[(c[:, 1] < 1.35) & (np.abs(c[:, 2] + .3) < .9) & (c[:, 0] < -.6)].sum() / 2


def mend(far, near):
    doc, blob, part, q = read(far)
    if flank(q) > .5:
        return None
    n = read(near)[3]
    P = n["POSITION"].astype(float)
    F = thin(P, n["F"], n["TEXCOORD_0"].astype(float), WANT)
    keep, F = np.unique(F, return_inverse=True)
    F = F.reshape(-1, 3)
    N = np.zeros((len(keep), 3))                                                              # its light: that of the shape it has now, soft over the seams
    T = P[keep][F]
    for k in range(3):
        np.add.at(N, F[:, k], np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]))
    place = np.unique(np.round(P[keep] / 2e-5).astype("i8"), axis=0, return_inverse=True)[1].ravel()
    S = np.zeros((place.max() + 1, 3))
    np.add.at(S, place, N)
    N = S[place] / np.maximum(np.linalg.norm(S[place], axis=1, keepdims=True), 1e-12)
    N = N * .6 + n["NORMAL"][keep] * .4
    new = {k: n[k][keep] for k in part["attributes"]}
    new["NORMAL"] = (N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)).astype("<f4")
    grown = {i: new[k].astype(KIND[doc["accessors"][i]["componentType"]]) for k, i in part["attributes"].items()}
    grown[part["indices"]] = F.ravel().astype(KIND[doc["accessors"][part["indices"]]["componentType"]])
    print(f"  the shell: {len(q['F'])} triangles, right flank {flank(q):.2f} m2 -> {len(F)} triangles, right flank {flank({'POSITION': P[keep], 'F': F}):.2f} m2 (nearer model {flank(n):.2f})")
    out, views = b"", {doc["accessors"][i]["bufferView"]: x for i, x in grown.items()}
    for i, v in enumerate(doc["bufferViews"]):
        x = views[i].tobytes() if i in views else blob[v["byteOffset"]:v["byteOffset"] + v["byteLength"]]
        out += b"\0" * (-len(out) % 4)
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out += x
    for i, x in grown.items():
        a = doc["accessors"][i]
        a["count"] = len(x)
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
    f = full / "turtle_lod3.glb"
    data = mend(f.read_bytes(), (full / "turtle_lod2.glb").read_bytes())
    if data is None:
        print(f"  {f.name}: has its right flank")
    else:
        f.write_bytes(data)
        (out / f.name).write_bytes(model(data))
        print(f"  {f.name}: {f.stat().st_size} bytes")
