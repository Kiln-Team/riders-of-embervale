#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The strips of fur in as few parts as they fit into. Each part of a model is drawn by itself, and one has room for 65,535 corners: pelt.py cuts the fur by region, here it is put together again, strip by strip.

  python3 art/leopard/strips.py FILE.glb...            rewrites them: the same corners and triangles, only the parts fur_1, fur_2 ... are fewer and full"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.dont_write_bytecode = True
from kit import glb  # noqa: E402

ROOM = 65535


def ends(n, F):
    """For each of n corners the number of its strip. A strip's corners lie one behind the other, so one that no triangle reaches past is the last of its strip."""
    joined = np.zeros(n + 1, int)
    np.add.at(joined, F.min(1), 1), np.add.at(joined, F.max(1), -1)
    return np.r_[0, np.cumsum(np.cumsum(joined)[:n - 1] == 0)]


def pack(parts):
    """[(corners' numbers {name: array}, triangles)] -> the same as few and full ones. Corners no triangle uses go."""
    out, have, tris, n = [], [], [], 0

    def full():
        nonlocal have, tris, n
        if n:
            out.append(({k: np.concatenate([h[k] for h in have]) for k in have[0]}, np.concatenate(tris)))
        have, tris, n = [], [], 0
    for a, F in parts:
        used, back = np.unique(F, return_inverse=True)
        a, F = {k: v[used] for k, v in a.items()}, back.reshape(-1, 3)
        if not len(F):
            continue
        strip = ends(len(used), F)
        first = np.r_[np.flatnonzero(np.r_[True, np.diff(strip) > 0]), len(used)]             # where each strip begins, and the end
        F = F[np.argsort(F.min(1), kind="stable")]
        at, i = F.min(1), 0
        while i < len(used):
            j = int(first[np.searchsorted(first, i + ROOM - n, "right") - 1])                 # as many whole strips as still fit
            if j <= i:
                full()
                continue
            lo, hi = np.searchsorted(at, [i, j])
            have.append({k: v[i:j] for k, v in a.items()}), tris.append(F[lo:hi] - i + n)
            n, i = n + j - i, j
    full()
    return out


def rewrite(path):
    doc, blob = glb.read(path)
    old = [(doc["materials"][p["material"]]["name"], {k: glb.numbers(doc, blob, i) for k, i in p["attributes"].items()}, glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)) for p in doc["meshes"][0]["primitives"]]
    form = {k: {q: doc["accessors"][i][q] for q in ("type", "normalized") if q in doc["accessors"][i]} for p in doc["meshes"][0]["primitives"] for k, i in p["attributes"].items()}
    mats = {m["name"]: m for m in doc["materials"]}
    skin = glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"])
    new, fur = [], pack([(a, F) for name, a, F in old if name.startswith("fur_")])
    for name, a, F in old:
        if not name.startswith("fur_"):
            new.append((name, mats[name], a, F))
        elif fur:
            new += [(f"fur_{i + 1}", {**mats[name], "name": f"fur_{i + 1}"}, *q) for i, q in enumerate(fur)]
            fur = []
    doc["bufferViews"], doc["accessors"], doc["materials"], blob = [], [], [m for _, m, _, _ in new], bytearray()

    def put(x, target, **more):
        blob.extend(b"\0" * (-len(blob) % 4))
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, **({"target": target} if target else {})})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), **more})
        blob.extend(x.tobytes())
        return len(doc["accessors"]) - 1
    doc["skins"][0]["inverseBindMatrices"] = put(skin, None, type="MAT4")
    doc["meshes"][0]["primitives"] = [{"mode": 4, "material": i, "attributes": {k: put(v, 34962, **form[k], **(dict(min=v.min(0).tolist(), max=v.max(0).tolist()) if k == "POSITION" else {})) for k, v in a.items()},
                                       "indices": put(F.astype("<u2").reshape(-1, 1), 34963, type="SCALAR")} for i, (_, _, a, F) in enumerate(new)]

    def shape(parts):                                                                        # every triangle of the fur with all its numbers, in one order
        rows = [np.concatenate([v.reshape(len(v), -1).view("u1").reshape(len(v), -1) for _, v in sorted(a.items())], 1)[F].reshape(len(F), -1) for a, F in parts]
        return sorted(r.tobytes() for q in rows for r in q)
    before, after = ([(a, F) for name, a, F in parts if name.startswith("fur_")] for parts in (old, [(n, a, F) for n, _, a, F in new]))
    assert sum(len(F) for _, F in before) == sum(len(F) for _, F in after) and shape(before) == shape(after), path
    glb.write(path, doc, bytes(blob))
    print(Path(path).name, "parts", len(old), "->", len(new), "| fur", [len(a["POSITION"]) for a, _ in after], flush=True)


if __name__ == "__main__":
    for f in sys.argv[1:]:
        rewrite(f)
