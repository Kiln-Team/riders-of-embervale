# SPDX-License-Identifier: MIT
"""One armor into the game's files: python3 -B -m gryphon.armour.write KEY OUT [levels] (from art/). OUT/models/mounts/gryphon/armour/KEY{,_lod1,_lod2,_lod3}.glb: the animal as it is, with the armor on.

The animal's own parts keep their names and pictures; its feathers are laid flat under what covers them (cover.py). The colours of the feathers stand in the model, so the storm gryphon has its own: KEY-storm{,_lod1..3}.glb."""
import importlib
import sys
from pathlib import Path

import numpy as np

from croc.armour import shapes
from croc.armour.sheets import place
from croc.armour.write import LEVELS, clean, four
from kit import glb

from . import body
from .cover import Cover

MOST = 45000, 18000, 7000, 1500
COATS = "", "-storm"


def armor(key, flesh, level):
    """{material: (P, N, UV, W, F, tags)}, the armor's module, its surfaces, the pieces"""
    m, sheet = importlib.import_module(f"gryphon.armour.{key}"), importlib.import_module(f"gryphon.armour.{key}_sheet")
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
    return out, m, lay, b


def write(key, flesh, out, level, coat=""):
    doc, blob = glb.read(body.ROOT / "packs/heights" / f"models/mounts/gryphon/gryphon{coat}{LEVELS[level]}.glb")
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    new, m, lay, b = armor(key, flesh, level)
    old = [(doc["materials"][p["material"]], {k: glb.numbers(doc, blob, i) for k, i in p["attributes"].items()}, glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)) for p in doc["meshes"][0]["primitives"]]
    skin = glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"]).astype("<f4").copy()
    doc["bufferViews"], doc["accessors"], doc["materials"], blob, said = [], [], [], b"", {}
    mesh = {"name": doc["meshes"][0].get("name", "Gryphon"), "primitives": []}

    def put(x, kind, target=None, **more):
        nonlocal blob
        blob += b"\0" * (-len(blob) % 4)
        x = np.ascontiguousarray(x)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, **({"target": target} if target else {})})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
        blob += x.tobytes()
        return len(doc["accessors"]) - 1

    def part(material, a, F):
        """a: {attribute: rows}; what the animal's own part has beside the usual (its feathers' own colours) goes along"""
        assert len(a["POSITION"]) <= 65535, (material["name"], len(a["POSITION"]))
        doc["materials"].append(material)
        P = a["POSITION"].astype("<f4")
        kinds = {"NORMAL": "VEC3", "TEXCOORD_0": "VEC2", "JOINTS_0": "VEC4", "WEIGHTS_0": "VEC4", "TANGENT": "VEC4", "COLOR_0": "VEC4"}
        at = {"POSITION": put(P, "VEC3", 34962, min=P.min(0).tolist(), max=P.max(0).tolist())}
        for k, v in a.items():
            if k != "POSITION":
                at[k] = put(v, kinds[k] if v.shape[1] != 3 else "VEC3", 34962, **({"normalized": True} if v.dtype.kind == "u" and k != "JOINTS_0" else {}))
        mesh["primitives"].append({"mode": 4, "material": len(doc["materials"]) - 1, "attributes": at, "indices": put(F.astype("<u2").reshape(-1, 1), "SCALAR", 34963)})
        said[material["name"]] = len(F)
    doc["skins"][0]["inverseBindMatrices"] = put(skin, "MAT4")
    cover = Cover(b, lay, m.COVERS, closed=getattr(m, "CLOSED", ()))
    for material, a, F in old:
        F = cover.trims(material["name"], a, F)
        used, back = np.unique(F, return_inverse=True)
        part(material, {k: v[used] for k, v in a.items()}, back.reshape(-1, 3))
    slot = np.array([names.index(j) for j in flesh.joints])
    count = {}
    for name, (P, N, UV, W, F, T) in new.items():
        for t, c in zip(*np.unique(T, return_counts=True)):
            count[str(t)] = count.get(str(t), 0) + int(c)
        P, N, UV, W, F = clean(P, N, UV, W, F)
        j, w = four(W)
        part({"name": name, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1], "metallicFactor": 0, "roughnessFactor": .7}},
             {"POSITION": P, "NORMAL": N.astype("<f4"), "TEXCOORD_0": UV.astype("<f4"), "JOINTS_0": slot[j].astype("|u1"), "WEIGHTS_0": w}, F)
    doc["meshes"] = [mesh]
    f = Path(out) / f"models/mounts/gryphon/armour/{key}{coat}{LEVELS[level]}.glb"
    f.parent.mkdir(parents=True, exist_ok=True)
    glb.write(f, doc, blob)
    print(f.name, "armor", sum(v for k, v in said.items() if k.startswith("armour")), "of at most", MOST[level], "all", sum(said.values()), round(f.stat().st_size / 1e6, 2), "MB", count if level == 0 else "", flush=True)
    return f.stat().st_size


if __name__ == "__main__":
    key, out, *which = sys.argv[1:]
    f = body.flesh()
    total = sum(write(key, f, out, k, c) for c in COATS for k in (map(int, which[0].split(",")) if which else range(4)))
    print("MODELS", round(total / 1e6, 2), "MB together")
