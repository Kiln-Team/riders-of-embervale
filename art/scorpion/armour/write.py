# SPDX-License-Identifier: MIT
"""One armor into the game's files: python3 -B -m scorpion.armour.write KEY FLESH.npz OUT (from art/). OUT/models/mounts/scorpion/armour/KEY{,_lod1,_lod2,_lod3}.glb: the scorpion as it is, with the armor on.

The animal's own parts keep their names, points and pictures; only what the armor covers (LOSES in the armor's file) goes: hair that would come through the steel, skin nobody sees."""
import importlib
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kit import glb  # noqa: E402

from . import shapes  # noqa: E402
from .sheets import place  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
LEVELS = "", "_lod1", "_lod2", "_lod3"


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
    bad = np.flatnonzero(np.linalg.norm(N, axis=1) < .5)
    for i in bad:
        t = np.flatnonzero((F == i).any(1))
        N[i] = shapes.unit(c[t].sum(0)) if len(t) else [0, 1, 0]
        if np.linalg.norm(N[i]) < .5:
            N[i] = shapes.unit(c[t[0]])
    used, back = np.unique(F, return_inverse=True)
    return P[used], shapes.unit(N[used]), UV[used], W[used], back.reshape(-1, 3)


def armor(key, flesh, level):
    """{material: (P, N, UV, W, F, tags)}"""
    m, paint = importlib.import_module(f"scorpion.armour.{key}"), importlib.import_module(f"scorpion.armour.{key}_paint")
    b = shapes.Build(flesh.joints, level)
    m.build(b, flesh)
    soft = m.SOFT
    out = {}
    for name, pieces in b.got.items():
        if not pieces:
            continue
        P, N, UV, W, F, T, n = [], [], [], [], [], [], 0
        for p, f, uv, nn, isl, w, tag in pieces:
            P.append(p), N.append(nn), UV.append(place(soft if name == "armour_soft" else paint.ATLAS, isl, uv)), W.append(w), F.append(f + n), T.extend([tag] * len(f))
            n += len(p)
        out[name] = [np.vstack(q) for q in (P, N, UV, W, F)] + [np.array(T)]
    return out, m


def hidden(P, N, A, reach=.15, cell=.10):
    """Points of the skin from which every way out, up to 75 degrees aslant, ends on the armor within 15 cm: nobody sees them, however the animal turns. A = the armor's triangles (n, 3, 3)."""
    ways = [(0, 0)] + [(a, k * 60 + a) for a in (40, 75) for k in range(6)]
    side = shapes.unit(np.cross(N, np.where(np.abs(N[:, 1:2]) < .8, [[0, 1., 0]], [[1., 0, 0]])))
    up = np.cross(N, side)
    D = np.stack([N * np.cos(np.radians(a)) + (side * np.cos(np.radians(k)) + up * np.sin(np.radians(k))) * np.sin(np.radians(a)) for a, k in ways], 1)
    lo, hi = A.min(1), A.max(1)
    on, at = np.zeros(len(P), bool), np.floor(P / cell).astype(int)
    order = np.lexsort(at.T)
    cuts = np.flatnonzero(np.r_[True, (np.diff(at[order], axis=0) != 0).any(1)])
    for i in np.split(order, cuts[1:]):
        q = A[((lo < P[i].max(0) + reach) & (hi > P[i].min(0) - reach)).all(1)]
        if not len(q):
            continue
        a, e1, e2 = q[:, 0], q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]
        live, o = np.arange(len(i)), P[i] + N[i] * .0005
        for w in range(len(ways)):                                                          # most points fall out at the first ways
            d = D[i[live], w]
            h = np.cross(d[:, None], e2[None])
            det = (h * e1[None]).sum(-1)
            det = np.where(np.abs(det) < 1e-12, np.inf, det)
            s = o[live][:, None] - a[None]
            u = (s * h).sum(-1) / det
            g = np.cross(s, e1[None])
            v = (d[:, None] * g).sum(-1) / det
            t = (e2[None] * g).sum(-1) / det
            live = live[((u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0) & (t < reach)).any(1)]
            if not len(live):
                break
        on[i[live]] = True
    return on


def write(key, flesh, out, level):
    doc, blob = glb.read(ROOT / f"models/mounts/scorpion/scorpion{LEVELS[level]}.glb")
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    new, m = armor(key, flesh, level)
    old = {doc["materials"][p["material"]]["name"]: ({k: glb.numbers(doc, blob, i) for k, i in p["attributes"].items()}, glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)) for p in doc["meshes"][0]["primitives"]}
    skin = glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"]).astype("<f4").copy()
    doc["bufferViews"], doc["accessors"], doc["materials"], blob, said = [], [], [], b"", {}
    mesh = {"name": "Scorpion", "primitives": []}

    def put(x, kind, target=None, **more):
        nonlocal blob
        blob += b"\0" * (-len(blob) % 4)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, **({"target": target} if target else {})})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
        blob += x.tobytes()
        return len(doc["accessors"]) - 1

    def part(name, P, N, UV, J, W, F):
        assert len(P) <= 65535, (name, len(P))
        doc["materials"].append({"name": name, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1], "metallicFactor": 0, "roughnessFactor": .7}})
        P = P.astype("<f4")
        mesh["primitives"].append({"mode": 4, "material": len(doc["materials"]) - 1, "attributes": {"POSITION": put(P, "VEC3", 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(N.astype("<f4"), "VEC3", 34962),
            "TEXCOORD_0": put(UV.astype("<f4"), "VEC2", 34962), "JOINTS_0": put(J, "VEC4", 34962), "WEIGHTS_0": put(W, "VEC4", 34962, normalized=True)}, "indices": put(F.astype("<u2").reshape(-1, 1), "SCALAR", 34963)})
        said[name] = len(F)
    doc["skins"][0]["inverseBindMatrices"] = put(skin, "MAT4")
    for name, (a, F) in old.items():
        lead = np.array(names)[a["JOINTS_0"][np.arange(len(a["JOINTS_0"])), a["WEIGHTS_0"].argmax(1)]]
        gone = m.loses(name, a, lead, level) if hasattr(m, "loses") else np.zeros(len(lead), bool)
        if hasattr(m, "HIDES") and name in ("body", "limbs") and level < 3:
            p, n, uv, w, f, tag = new["armour"]
            see = hidden(a["POSITION"].astype(float), shapes.unit(a["NORMAL"].astype(float)), p[f[np.isin(tag, m.HIDES)]])
            print(level, name, "hidden", see.sum(), "of", len(see), "gone before", gone.sum(), "both", (see & gone).sum())
            gone = gone | see
        F = F[~gone[F].all(1)]
        if hasattr(m, "sinks") and name in ("body", "limbs"):
            a["POSITION"] = m.sinks(a["POSITION"], lead).astype("<f4")
        used, back = np.unique(F, return_inverse=True)
        part(name, a["POSITION"][used], a["NORMAL"][used], a["TEXCOORD_0"][used], a["JOINTS_0"][used], a["WEIGHTS_0"][used], back.reshape(-1, 3))
    slot = np.array([names.index(j) for j in flesh.joints])
    for name, (P, N, UV, W, F, T) in new.items():
        P, N, UV, W, F = clean(P, N, UV, W, F)
        j, w = four(W)
        part(name, P, N, UV, slot[j].astype("|u1"), w, F)
    doc["meshes"] = [mesh]
    f = Path(out) / f"models/mounts/scorpion/armour/{key}{LEVELS[level]}.glb"
    f.parent.mkdir(parents=True, exist_ok=True)
    glb.write(f, doc, blob)
    print(f.name, said, "armor", sum(v for k, v in said.items() if k.startswith("armour")), "all", sum(said.values()), round(f.stat().st_size / 1e6, 2), "MB", flush=True)
    return f.stat().st_size


if __name__ == "__main__":
    key, npz, out = sys.argv[1:4]
    f = shapes.Flesh(npz)
    total = sum(write(key, f, out, k) for k in (map(int, sys.argv[4].split(",")) if len(sys.argv) > 4 else range(4)))
    print("MODELS", round(total / 1e6, 2), "MB together")
