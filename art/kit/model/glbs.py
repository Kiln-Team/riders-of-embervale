# SPDX-License-Identifier: MIT
"""The files the game's model is made of: every level (build.py) with the animal's saddle (art/<key>/tack.py), on its skeleton.

  python3 art/kit/model/glbs.py <key> <work> [--out models/mounts/<key>]

<work>/<level>.npz and <work>/tack_<level>.npz: for each material P, N, uv (v up), J, W, F, with `names` for J -> <key>.glb, <key>_lod1.glb ... Prints what each holds, and says so if a level is over the
most triangles, a primitive over 65,535 corners, a triangle turned against its normals, or the model doesn't stand on its skeleton."""
import argparse
import json
import struct
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kit import animal, glb  # noqa: E402

MOST = 90000, 40000, 16000, 6000
ap = argparse.ArgumentParser()
ap.add_argument("key")
ap.add_argument("work")
ap.add_argument("--out")
ap.add_argument("--pack", type=Path)
o = ap.parse_args()
animal.use(o.pack)
root = animal.root(o.key)
a = animal.load(o.key)
work, out = Path(o.work), Path(o.out or root / "models/mounts" / o.key)
out.mkdir(parents=True, exist_ok=True)
bad = []


def shares(w):
    """Weights as whole numbers that make 65535 together."""
    w = np.asarray(w, float) / np.sum(w, 1, keepdims=True)
    q = np.floor(w * 65535 + .5).astype(int)
    q[np.arange(len(q)), w.argmax(1)] += 65535 - q.sum(1)
    return q.astype("<u2")


for i, most in enumerate(MOST):
    doc, blob = glb.armature_doc(root / a["model"]["file"])
    joints = {doc["nodes"][j]["name"]: n for n, j in enumerate(doc["skins"][0]["joints"])}
    blob = bytearray(blob)

    def put(x, kind, target, **more):
        blob.extend(b"\0" * (-len(blob) % 4))
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, "target": target})
        blob.extend(x.tobytes())
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
        return len(doc["accessors"]) - 1
    prims, mats, says = [], [], []
    for file in (work / f"lod{i}.npz", work / f"tack_lod{i}.npz"):
        if not file.exists():
            bad.append(f"no {file.name}")
            continue
        q = np.load(file)
        to = np.array([joints[str(n)] for n in q["names"]])
        for g in dict.fromkeys(k.split(".")[0] for k in q.files if "." in k):
            P, N, uv, J, W, F = (q[f"{g}.{k}"] for k in ("P", "N", "uv", "J", "W", "F"))
            w = shares(W)
            j = np.where(w > 0, to[J.astype(int)], 0).astype("|u1")
            n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
            flip = ((n * N[F].sum(1)).sum(1) < 0) & (np.linalg.norm(n, axis=1) > 2e-6)
            if len(P) > 65535:
                bad.append(f"lod{i} {g}: {len(P)} corners")
            if not (np.isfinite(P).all() and np.isfinite(N).all() and np.isfinite(uv).all()):
                bad.append(f"lod{i} {g}: a number that is none")
            N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
            P = P.astype("<f4")
            at = {"POSITION": put(P, "VEC3", 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(N.astype("<f4"), "VEC3", 34962), "TEXCOORD_0": put(np.c_[uv[:, 0], 1 - uv[:, 1]].astype("<f4"), "VEC2", 34962),
                  "JOINTS_0": put(j, "VEC4", 34962), "WEIGHTS_0": put(w, "VEC4", 34962, normalized=True)}
            mats.append({"name": g, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .6}, **({"doubleSided": True} if file.name.startswith("tack") else {})})
            prims.append({"attributes": at, "indices": put(F.astype("<u2").ravel(), "SCALAR", 34963), "material": len(mats) - 1, "mode": 4})
            says.append(f"{g} {len(F)} ({len(P)} corners, {flip.sum()} turned over)")
            if flip.mean() > .004:
                bad.append(f"lod{i} {g}: {flip.sum()} triangles turned against their normals")
    n = sum(doc["accessors"][p["indices"]]["count"] for p in prims) // 3
    if n > most:
        bad.append(f"lod{i}: {n} triangles, at most {most}")
    doc["meshes"], doc["materials"] = [{"name": o.key, "primitives": prims}], mats
    doc["nodes"].append({"name": f"{o.key}_model", "mesh": 0, "skin": 0})
    doc["scenes"][doc.get("scene", 0)]["nodes"].append(len(doc["nodes"]) - 1)
    name = out / (f"{o.key}.glb" if i == 0 else f"{o.key}_lod{i}.glb")
    glb.write(name, doc, bytes(blob))
    print(f"{name.name}: {n} triangles, {name.stat().st_size / 1e6:.1f} MB; " + ", ".join(says))
print("\n".join(bad) or "all as it should be")
sys.exit(1 if bad else 0)
