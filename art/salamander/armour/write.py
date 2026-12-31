# SPDX-License-Identifier: MIT
"""One armor into the game's files: python3 -B -m salamander.armour.write KEY OUT [levels] (from art/). OUT/models/mounts/salamander/armour/KEY{,_lod1,_lod2,_lod3}.glb: the animal as it is, with the armor on.

The animal's own parts keep their names, points and pictures, so both coats wear the same file; what the armor hides for good (`loses` in the armor's file) goes."""
import importlib
import sys
from pathlib import Path

import numpy as np

from croc.armour import shapes
from croc.armour.sheets import place
from croc.armour.write import LEVELS, clean, four
from kit import glb

from . import body


def armor(key, flesh, level):
    """{material: (P, N, UV, W, F, tags)}"""
    m, sheet = importlib.import_module(f"salamander.armour.{key}"), importlib.import_module(f"salamander.armour.{key}_sheet")
    b = shapes.Build(flesh.joints, level)
    lay = m.build(b, flesh)
    out = {}
    for name, pieces in b.got.items():
        P, N, UV, W, F, T, n = [], [], [], [], [], [], 0
        for p, f, uv, nn, isl, w, tag in pieces:
            P.append(p), N.append(nn), UV.append(place(m.SOFT if name == "armour_soft" else sheet.ATLAS, isl, uv)), W.append(w), F.append(f + n), T.extend([tag] * len(f))
            n += len(p)
        if P:
            out[name] = [np.vstack(q) for q in (P, N, UV, W, F)] + [np.array(T)]
    return out, m, lay


def write(key, flesh, out, level):
    doc, blob = glb.read(body.ROOT / "packs/heights" / f"models/mounts/salamander/salamander{LEVELS[level]}.glb")
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    new, m, lay = armor(key, flesh, level)
    old = [(doc["materials"][p["material"]], {k: glb.numbers(doc, blob, i) for k, i in p["attributes"].items()}, glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)) for p in doc["meshes"][0]["primitives"]]
    skin = glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"]).astype("<f4").copy()
    doc["bufferViews"], doc["accessors"], doc["materials"], blob, said = [], [], [], b"", {}
    mesh = {"name": doc["meshes"][0].get("name", "Salamander"), "primitives": []}

    def put(x, kind, target=None, **more):
        nonlocal blob
        blob += b"\0" * (-len(blob) % 4)
        x = np.ascontiguousarray(x)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, **({"target": target} if target else {})})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
        blob += x.tobytes()
        return len(doc["accessors"]) - 1

    def part(material, P, N, UV, J, W, F):
        assert len(P) <= 65535, (material["name"], len(P))
        doc["materials"].append(material)
        P = P.astype("<f4")
        mesh["primitives"].append({"mode": 4, "material": len(doc["materials"]) - 1, "attributes": {"POSITION": put(P, "VEC3", 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(N.astype("<f4"), "VEC3", 34962),
            "TEXCOORD_0": put(UV.astype("<f4"), "VEC2", 34962), "JOINTS_0": put(J, "VEC4", 34962), "WEIGHTS_0": put(W, "VEC4", 34962, normalized=True)}, "indices": put(F.astype("<u2").reshape(-1, 1), "SCALAR", 34963)})
        said[material["name"]] = len(F)
    doc["skins"][0]["inverseBindMatrices"] = put(skin, "MAT4")
    for material, a, F in old:
        gone = m.loses(material["name"], a["POSITION"].astype(float), F, level, lay) if hasattr(m, "loses") else np.zeros(len(a["POSITION"]), bool)
        F = F[~gone[F].all(1)]
        used, back = np.unique(F, return_inverse=True)
        part(material, *(a[k][used] for k in ("POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0")), back.reshape(-1, 3))
    slot = np.array([names.index(j) for j in flesh.joints])
    count = {}
    for name, (P, N, UV, W, F, T) in new.items():
        for t, c in zip(*np.unique(T, return_counts=True)):
            count[str(t)] = count.get(str(t), 0) + int(c)
        P, N, UV, W, F = clean(P, N, UV, W, F)
        j, w = four(W)
        part({"name": name, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1], "metallicFactor": 0, "roughnessFactor": .7}}, P, N, UV, slot[j].astype("|u1"), w, F)
    doc["meshes"] = [mesh]
    f = Path(out) / f"models/mounts/salamander/armour/{key}{LEVELS[level]}.glb"
    f.parent.mkdir(parents=True, exist_ok=True)
    glb.write(f, doc, blob)
    print(f.name, "armor", sum(v for k, v in said.items() if k.startswith("armour")), "of at most", (45000, 18000, 7000, 1500)[level], "all", sum(said.values()), round(f.stat().st_size / 1e6, 2), "MB", count if level == 0 else "", flush=True)
    return f.stat().st_size


if __name__ == "__main__":
    key, out, *which = sys.argv[1:]
    f = body.flesh()
    total = sum(write(key, f, out, k) for k in (map(int, which[0].split(",")) if which else range(4)))
    print("MODELS", round(total / 1e6, 2), "MB together")
