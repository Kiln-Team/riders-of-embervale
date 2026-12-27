# SPDX-License-Identifier: MIT
"""Small glTF binary helpers: read a .glb, and write one that keeps only the armature and its clips."""
import json
import struct
from pathlib import Path

import numpy as np


CODES = {"|u1": 5121, "<i2": 5122, "<u2": 5123, "<u4": 5125, "<f4": 5126}
KINDS = {code: np.dtype(kind) for kind, code in CODES.items()}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def read(path):
    b = Path(path).read_bytes()
    magic, _, _ = struct.unpack_from("<4sII", b, 0)
    if magic != b"glTF":
        raise ValueError(f"{path} is no .glb")
    n, _ = struct.unpack_from("<I4s", b, 12)
    doc = json.loads(b[20:20 + n])
    at = 20 + n
    m, _ = struct.unpack_from("<I4s", b, at)
    return doc, b[at + 8:at + 8 + m]


def numbers(doc, blob, i, real=False):
    """An accessor of a file of clips, row by row. `real`: whole numbers that stand for -1 to 1 (art/anim/smaller.py) as what they stand for."""
    a = doc["accessors"][i]
    v, kind, n = doc["bufferViews"][a["bufferView"]], KINDS[a["componentType"]], WIDE[a["type"]]
    assert v.get("byteStride", kind.itemsize * n) == kind.itemsize * n
    x = np.frombuffer(blob, kind, a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, n)
    return x / np.iinfo(kind).max if real and a.get("normalized") else x


def write(path, doc, blob):
    blob += b"\0" * (-len(blob) % 4)
    doc["buffers"] = [{"byteLength": len(blob)}]
    j = json.dumps(doc, separators=(",", ":"), sort_keys=True).encode()
    j += b" " * (-len(j) % 4)
    out = struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(j) + 8 + len(blob))
    out += struct.pack("<I4s", len(j), b"JSON") + j + struct.pack("<I4s", len(blob), b"BIN\0") + blob
    Path(path).write_bytes(out)


def armature_doc(src, clips=False):
    """The nodes and skins of `src` (and its animations if asked), without its meshes, materials and images: (document, buffer)."""
    doc, blob = read(src)
    out = {k: v for k, v in doc.items() if k in ("asset", "scene", "scenes", "nodes", "skins") + (("animations",) if clips else ())}
    keep, views, accessors = b"", [], []
    moved = {}

    def take(i):
        nonlocal keep
        if i in moved:
            return moved[i]
        a = dict(doc["accessors"][i])
        v = doc["bufferViews"][a["bufferView"]]
        size = WIDE[a["type"]] * KINDS[a["componentType"]].itemsize
        stride = v.get("byteStride", size)
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        data = b"".join(blob[start + k * stride:start + k * stride + size] for k in range(a["count"]))
        keep += b"\0" * (-len(keep) % 4)
        views.append({"buffer": 0, "byteOffset": len(keep), "byteLength": len(data)})
        keep += data
        a.pop("byteOffset", None)
        a["bufferView"] = len(views) - 1
        accessors.append(a)
        moved[i] = len(accessors) - 1
        return moved[i]

    for s in out.get("skins", []):
        s["inverseBindMatrices"] = take(s["inverseBindMatrices"])
    for an in out.get("animations", []):
        for s in an["samplers"]:
            s["input"], s["output"] = take(s["input"]), take(s["output"])
    gone = {i for i, n in enumerate(out["nodes"]) if "mesh" in n}
    for i, n in enumerate(out["nodes"]):
        n.pop("mesh", None)
        if i in gone:
            n.pop("skin", None)
    out["accessors"], out["bufferViews"] = accessors, views
    return out, keep


def armature_only(src, dst):
    write(dst, *armature_doc(src, True))


if __name__ == "__main__":
    import sys
    armature_only(sys.argv[1], sys.argv[2])
