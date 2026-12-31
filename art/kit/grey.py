# SPDX-License-Identifier: MIT
"""A grey model of an animal in work: its clay, made light, on its skeleton. Good for the first try in the game, before there is a sculpted and painted one.

  python3 art/kit/grey.py scorpion <clay.npz> <out.glb> [--cell 0.03]

--cell: corners nearer to each other than this many metres become one; .03 leaves an eighth of the clay. No paint, so the texture places are all zero."""
import argparse
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, glb  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def light(P, F, J, W, cell):
    """Corners of one cell of space, and of about the same joint, become one."""
    key = np.column_stack([np.floor(P / cell).astype(int), J[np.arange(len(J)), W.argmax(1)]])
    _, to = np.unique(key, axis=0, return_inverse=True)
    to = to.ravel()
    n = to.max() + 1
    many = np.bincount(to, minlength=n)
    Q = np.stack([np.bincount(to, P[:, i], n) / many for i in range(3)], 1)
    whole = np.zeros((n, J.max() + 1), np.float32)
    for k in range(4):
        np.add.at(whole, (to, J[:, k]), W[:, k])
    j = np.argsort(-whole, 1)[:, :4]
    w = np.take_along_axis(whole, j, 1)
    F = to[F]
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    return Q, F, j, w / w.sum(1, keepdims=True)


def normals(P, F):
    c = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([sum(np.bincount(F[:, i], c[:, a], len(P)) for i in range(3)) for a in range(3)], 1)
    long = np.linalg.norm(N, axis=1)
    return np.where(long[:, None] > 1e-12, N / np.maximum(long, 1e-12)[:, None], (0, 1, 0))


def shares(W):
    """Weights as 16-bit numbers that add up to exactly one."""
    w = np.round(W * 65535).astype(int)
    w[np.arange(len(w)), w.argmax(1)] += 65535 - w.sum(1)
    return w.astype("<u2")


def model(skeleton, clay, out, cell):
    doc, blob = glb.read(skeleton)
    q = np.load(clay)
    names = [str(n) for n in q["names"]]
    has = {doc["nodes"][j]["name"]: i for i, j in enumerate(doc["skins"][0]["joints"])}
    slot = np.array([has[n] for n in names])
    meshes = {"name": "Grey", "primitives": []}
    doc["materials"], total = [], 0

    def put(x, kind, target, **more):
        nonlocal blob
        blob += b"\0" * (-len(blob) % 4)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, "target": target})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
        blob += x.tobytes()
        return len(doc["accessors"]) - 1

    for k in [f[:-2] for f in q.files if f.endswith(".J")]:
        P, F, J, W = light(q[k + ".P"].astype(float), q[k + ".F"].astype(int), slot[q[k + ".J"].astype(int)], q[k + ".W"].astype(float), cell)
        N = normals(P, F)
        if np.einsum("ij,ij->", N, P - P.mean(0)) < 0:
            F, N = F[:, ::-1], -N
        P = P.astype("<f4")
        doc["materials"].append({"name": f"Grey_{k}", "pbrMetallicRoughness": {"baseColorFactor": [*(float(c) for c in q[k + ".colour"]), 1], "metallicFactor": 0, "roughnessFactor": .8}})
        meshes["primitives"].append({"mode": 4, "material": len(doc["materials"]) - 1, "attributes": {
            "POSITION": put(P, "VEC3", 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(N.astype("<f4"), "VEC3", 34962), "TEXCOORD_0": put(np.zeros((len(P), 2), "<f4"), "VEC2", 34962),
            "JOINTS_0": put(J.astype("|u1"), "VEC4", 34962), "WEIGHTS_0": put(shares(W), "VEC4", 34962, normalized=True)}, "indices": put(F.astype("<u4").reshape(-1, 1), "SCALAR", 34963)})
        total += len(F)
    doc["meshes"] = [meshes]
    doc["nodes"].append({"name": "Grey", "mesh": 0, "skin": 0})
    doc["scenes"][0]["nodes"].append(len(doc["nodes"]) - 1)
    glb.write(out, doc, blob)
    return total


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("animal")
    ap.add_argument("clay")
    ap.add_argument("out")
    ap.add_argument("--cell", type=float, default=.03)
    ap.add_argument("--pack", type=Path)
    a = ap.parse_args()
    animal.use(a.pack)
    print(a.out, model(animal.root(a.animal) / animal.load(a.animal)["model"]["file"], a.clay, a.out, a.cell), "triangles")


if __name__ == "__main__":
    main()
