#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The hole in the front rim of the turtle's shell, closed: python3 art/turtle/close_rim.py (from the repository's root).

Beside the notch in the middle of the rim a few stones didn't meet: a gap of 5 by 5 cm with a splinter to either side. One looked through it into the dark whenever the head was drawn in. Here it gets a small
face of its own in all four models: its corners lie exactly on the stones round it, its picture is that of the stones above it, mirrored at their lower edge, and it goes with the shell like everything there.
Everything else in the files stays as it is, number for number. It works on the models in full quality (art/full) and rounds them for the package as art/tools/round_looks.py does. A model that is closed already is left alone."""
import json
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art/tools")]
FULL, OUT = ROOT / "art/full/models/mounts/turtle", ROOT / "models/mounts/turtle"
NEAR = [(-.194, 1.231, 1.498), (-.154, 1.242, 1.505), (-.145, 1.282, 1.549), (-.118, 1.276, 1.521), (-.098, 1.279, 1.513), (-.110, 1.272, 1.506), (-.096, 1.263, 1.472), (-.093, 1.251, 1.460)], [(-.093, 1.251, 1.460), (-.086, 1.250, 1.445), (-.075, 1.211, 1.355)]
FAR = [(-.198, 1.222, 1.502), (-.154, 1.242, 1.505), (-.141, 1.280, 1.555), (-.112, 1.280, 1.513), (-.092, 1.250, 1.461)], [(-.092, 1.250, 1.461), (-.085, 1.247, 1.445), (-.065, 1.183, 1.303)]
RINGS = {"": NEAR, "_lod1": NEAR, "_lod2": FAR}                                               # the corners round the gap, one ring for each face; far_shell.py makes the farthest shell anew from the closed one
EYE = np.array([0, 1.2, 4.])                                                                  # from here one saw it


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def ears(P):
    """A ring of corners, seen from ahead, as triangles that all look there."""
    q = EYE[2] - P[:, 2]
    S = EYE[:2] + (P[:, :2] - EYE[:2]) / q[:, None]
    turn = lambda a, b, c: (S[b, 0] - S[a, 0]) * (S[c, 1] - S[a, 1]) - (S[b, 1] - S[a, 1]) * (S[c, 0] - S[a, 0])
    ring = list(range(len(P)))
    if sum(S[i, 0] * S[j, 1] - S[j, 0] * S[i, 1] for i, j in zip(ring, ring[1:] + ring[:1])) < 0:
        ring.reverse()
    out = []
    while len(ring) > 3:
        best = None
        for k in range(len(ring)):
            a, b, c = ring[k - 1], ring[k], ring[(k + 1) % len(ring)]
            if turn(a, b, c) <= 0 or any(min(turn(a, b, d), turn(b, c, d), turn(c, a, d)) > 0 for d in ring if d not in (a, b, c)):
                continue
            size = max(np.linalg.norm(P[x] - P[y]) for x, y in ((a, b), (b, c), (c, a)))
            best = min(best or (9e9, 0, 0), (size, k, (a, b, c)))
        out.append(best[2])
        ring.pop(best[1])
    return np.array(out + [tuple(ring)])


def close(data, level):
    """The bytes of a model -> the bytes with the gap closed, or None if it is closed."""
    size, = struct.unpack_from("<I", data, 12)
    doc, blob = json.loads(data[20:20 + size]), data[28 + size:]
    part = next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "shell")
    at = {**part["attributes"], "F": part["indices"]}
    kind, wide = {5121: "u1", 5123: "<u2", 5126: "<f4"}, {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}

    def numbers(i):
        a, n = doc["accessors"][i], wide[doc["accessors"][i]["type"]]
        return np.frombuffer(blob, kind[a["componentType"]], a["count"] * n, doc["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(-1, n)
    q = {k: numbers(i) for k, i in at.items()}
    P, F = q["POSITION"].astype(float), q["F"].reshape(-1, 3).astype(int)
    new, faces, n = {k: [] for k in part["attributes"]}, [], len(P)
    for ring in RINGS[level]:
        at_ = [int(np.linalg.norm(P - r, axis=1).argmin()) for r in ring]
        assert max(np.linalg.norm(P[i] - r) for i, r in zip(at_, ring)) < .004, level
        R = P[at_]
        T = ears(R)
        c = np.sort((np.round(P[F].mean(1), 4) @ [1, 1e3, 1e6]).round(3))                       # closed already?
        m = (np.round(R[T].mean(1), 4) @ [1, 1e3, 1e6]).round(3)
        if np.isin(m, c).all():
            return None
        N = np.cross(R[T[:, 1]] - R[T[:, 0]], R[T[:, 2]] - R[T[:, 0]])
        near = np.zeros_like(R)
        for k in range(3):
            np.add.at(near, T[:, k], N)
        # the stones above it: their triangles at the ring's sides, and how their picture lies in space
        same = [np.flatnonzero(np.linalg.norm(P - r, axis=1) < 2e-5) for r in R]
        best = None
        for i in range(len(R)):
            j = (i + 1) % len(R)
            for t in np.flatnonzero(np.isin(F, same[i]).any(1) & np.isin(F, same[j]).any(1)):
                area = np.linalg.norm(np.cross(P[F[t, 1]] - P[F[t, 0]], P[F[t, 2]] - P[F[t, 0]]))
                v = np.linalg.norm(R[j] - R[i]) * min(area, 1e-3) * (1 + (P[F[t], 1].mean() > R[:, 1].mean()))
                best = max(best or (0,), (v, int(t), i, j))
        _, t, i, j = best
        a, e = R[i], unit(R[j] - R[i])
        third = P[F[t]].mean(0) - a
        up = unit(third - e * (third @ e))                                                    # in that stone, away from the gap
        down = R - a - (R - a) @ e[:, None] * e
        flat = np.linalg.norm(down, axis=1)
        q2 = np.column_stack([(R - a) @ e, flat])                                             # each corner: along the edge, and how far from it, folded over into the stone
        X = np.column_stack([(P[F[t]] - a) @ e, (P[F[t]] - a) @ up, np.ones(3)])
        M = np.linalg.solve(X, q["TEXCOORD_0"][F[t]].astype(float))
        uv = np.column_stack([q2, np.ones(len(q2))]) @ M
        new["POSITION"].append(q["POSITION"][at_])
        new["NORMAL"].append(unit(near).astype("<f4"))
        new["TEXCOORD_0"].append(uv.astype("<f4"))
        for k in ("JOINTS_0", "WEIGHTS_0"):
            new[k].append(q[k][at_])
        faces.append(T + n)
        n += len(R)
        say = np.linalg.norm(uv.max(0) - uv.min(0)) / max(np.ptp(q2, 0).max(), 1e-9), np.linalg.norm(np.ptp(q["TEXCOORD_0"][F[t]], 0)) / np.linalg.norm(np.ptp(X[:, :2], 0))
        print(f"  turtle{level or ''}: a face of {len(T)} triangles, {np.linalg.norm(N, axis=1).sum() / 2 * 1e4:.1f} cm2, picture from stone {t} (scale {say[0]:.3f} beside {say[1]:.3f}), uv {np.round(uv.min(0), 3)} to {np.round(uv.max(0), 3)}")
    grown = {at[k]: np.vstack([q[k]] + v).astype(q[k].dtype) for k, v in new.items()}
    grown[at["F"]] = np.concatenate([q["F"].ravel(), np.vstack(faces).ravel()]).astype(q["F"].dtype)
    out = b""
    for i, v in enumerate(doc["bufferViews"]):
        x = grown[i].tobytes() if i in grown else blob[v["byteOffset"]:v["byteOffset"] + v["byteLength"]]
        out += b"\0" * (-len(out) % 4)
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out += x
    for i, x in grown.items():
        a = doc["accessors"][i]
        assert a["bufferView"] == i
        a["count"] = len(x)
        if "min" in a:
            a["min"], a["max"] = x.min(0).tolist(), x.max(0).tolist()
    out += b"\0" * (-len(out) % 4)
    doc["buffers"] = [{"byteLength": len(out)}]
    text = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    text += b" " * (-len(text) % 4)
    return struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(out), len(text), 0x4E4F534A) + text + struct.pack("<I4s", len(out), b"BIN\0") + out


if __name__ == "__main__":
    from round_looks import model
    for level in RINGS:
        f = FULL / f"turtle{level}.glb"
        data = close(f.read_bytes(), level)
        if data is None:
            print(f"  {f.name}: closed already")
            continue
        f.write_bytes(data)
        (OUT / f.name).write_bytes(model(data))
        print(f"  {f.name}: {f.stat().st_size} bytes")
