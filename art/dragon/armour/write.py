# SPDX-License-Identifier: MIT
"""The dragon's armor into the game's files: python3 -B -m armour.write HER.npz MODELS OUT [NETS] [LEVELS] (from art/dragon, with art/ on the path). OUT/models/mounts/dragon/armour/night{,_b}{,_lod1,_lod2,_lod3}.glb: the dark and the copper dragon as they are, with the armor on.

Her own parts keep their names, points and joints; only the spikes that stand in the seat or in the moon go. Her skin gets its night by other pictures (sky.py), not by other points."""
import sys
from pathlib import Path

import numpy as np

from kit import glb

from . import night, night_atlas, shapes

LEVELS = "", "_lod1", "_lod2", "_lod3"
MOST = 80000, 30000, 9000, 2000


def four(W):
    j = np.argsort(-W, 1)[:, :4]
    w = np.take_along_axis(W, j, 1)
    w = np.where(w < .004, 0, w)
    w = np.round(w / w.sum(1, keepdims=True) * 65535).astype(int)
    w[np.arange(len(w)), w.argmax(1)] += 65535 - w.sum(1)
    return j.astype("|u1"), w.astype("<u2")


def clean(P, N, UV, W, F):
    """Triangles that are only a line go; a corner without a direction takes that of its own face."""
    P = P.astype("f4").astype(float)
    c = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    size = np.linalg.norm(c, axis=1)
    side = np.max([np.linalg.norm(P[F[:, a]] - P[F[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 0)
    keep = size > np.maximum(1e-9, 1e-4 * side ** 2)
    F, c = F[keep], c[keep]
    for i in np.flatnonzero(np.linalg.norm(N, axis=1) < .5):
        t = np.flatnonzero((F == i).any(1))
        N[i] = shapes.unit(c[t].sum(0)) if len(t) else [0, 1, 0]
        if np.linalg.norm(N[i]) < .5:
            N[i] = shapes.unit(c[t[0]])
    used, back = np.unique(F, return_inverse=True)
    return P[used], shapes.unit(N[used]), UV[used], W[used], back.reshape(-1, 3)


def armor(flesh, level):
    b = night.build(shapes.Build(flesh, level), flesh)
    P, N, UV, W, F, n, count = [], [], [], [], [], 0, {}
    for mat, pieces in b.got.items():
        for p, f, uv, nn, isl, w, tag in pieces:
            if level == 3 and (isl in night.FAR or f"{tag}.{isl}" in night.FAR):
                continue
            count[f"{tag}.{isl}"] = count.get(f"{tag}.{isl}", 0) + len(f)
            P.append(p), N.append(nn), UV.append(night_atlas.lay(mat, isl, uv)), W.append(w), F.append(np.asarray(f) + n)
            n += len(p)
    print("LEVEL", level, sum(count.values()), dict(sorted(count.items(), key=lambda q: -q[1])), flush=True)
    return clean(*(np.vstack(q) for q in (P, N, UV, W, F)))


def pieces(n, F):
    """Which piece each point belongs to: the lowest number of all it hangs together with"""
    l = np.arange(n)
    while True:
        a, k = l[F].min(1), l.copy()
        np.minimum.at(k, F.ravel(), np.repeat(a, 3))
        k = k[k]
        if (k == l).all():
            return l
        l = k


def same(P):
    """Points of one place are one point: the seams of the picture don't cut a spike in two"""
    return np.unique(np.round(P * 5000).astype(int), axis=0, return_inverse=True)[1].reshape(-1)


def write(net, flesh, models, out, level):
    doc, blob = glb.read(Path(models) / f"{net}{LEVELS[level]}.glb")
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    old = [(doc["materials"][p["material"]]["name"], {k: glb.numbers(doc, blob, i) for k, i in p["attributes"].items()}, {k: bool(doc["accessors"][i].get("normalized")) for k, i in p["attributes"].items()}, glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)) for p in doc["meshes"][0]["primitives"]]
    skin = glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"]).astype("<f4").copy()
    title = doc["meshes"][0]["name"]
    [doc.pop(k, None) for k in ("images", "textures", "samplers")]
    doc["bufferViews"], doc["accessors"], doc["materials"], blob, said = [], [], [], b"", {}
    mesh = {"name": title, "primitives": []}

    def put(x, target=None, **more):
        nonlocal blob
        x = np.ascontiguousarray(x)
        blob += b"\0" * (-len(blob) % 4)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, **({"target": target} if target else {})})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": {1: "SCALAR", 2: "VEC2", 3: "VEC3", 4: "VEC4", 16: "MAT4"}[x.shape[1]], **more})
        blob += x.tobytes()
        return len(doc["accessors"]) - 1

    def part(name, a, norm, F):
        n = len(a["POSITION"])
        assert n <= 65535, (name, n)
        doc["materials"].append({"name": name, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1], "metallicFactor": 0, "roughnessFactor": .7}})
        P = a["POSITION"]
        mesh["primitives"].append({"mode": 4, "material": len(doc["materials"]) - 1, "attributes": {k: put(x, 34962, **({"min": P.min(0).tolist(), "max": P.max(0).tolist()} if k == "POSITION" else {}), **({"normalized": True} if norm.get(k) else {})) for k, x in a.items()}, "indices": put(F.astype("<u2").reshape(-1, 1), 34963)})
        said[name] = len(F)

    doc["skins"][0]["inverseBindMatrices"] = put(skin)
    for name, a, norm, F in old:
        if name.endswith("horn"):
            lead = np.array(names)[a["JOINTS_0"][np.arange(len(a["JOINTS_0"])), a["WEIGHTS_0"].argmax(1)]]
            P = a["POSITION"].astype(float)
            one = same(P)
            l = pieces(one.max() + 1, one[F])[one]
            gone = np.zeros(len(P), bool)
            for c in np.unique(l):
                q = np.flatnonzero(l == c)
                r = q[P[q, 2].argmax()]
                gone[q] = night.loses("horn", P[r], lead[r])
            F = F[~gone[F].any(1)]
            used, back = np.unique(F, return_inverse=True)
            a, F = {k: x[used] for k, x in a.items()}, back.reshape(-1, 3)
        part(name, a, norm, F)
    P, N, UV, W, F = armor(flesh, level)
    j, w = four(W)
    slot = np.array([names.index(q) for q in flesh.joints])
    part("armour", {"POSITION": P.astype("<f4"), "NORMAL": N.astype("<f4"), "TEXCOORD_0": UV.astype("<f4"), "JOINTS_0": slot[j].astype("|u1"), "WEIGHTS_0": w}, {"WEIGHTS_0": True}, F)
    if said["armour"] > MOST[level]:
        print("TOO MANY", level, said["armour"], flush=True)
    doc["meshes"] = [mesh]
    f = Path(out) / f"models/mounts/dragon/armour/night{net[6:]}{LEVELS[level]}.glb"
    f.parent.mkdir(parents=True, exist_ok=True)
    glb.write(f, doc, blob)
    print(f.name, said, "all", sum(said.values()), "corners", len(P), round(f.stat().st_size / 1e6, 2), "MB", flush=True)


if __name__ == "__main__":
    her, models, out = sys.argv[1:4]
    f = shapes.Flesh(her)
    for net in (sys.argv[4].split(",") if len(sys.argv) > 4 else ("dragon", "dragon_b")):
        for level in (map(int, sys.argv[5].split(",")) if len(sys.argv) > 5 else range(4)):
            write(net, f, models, out, level)
