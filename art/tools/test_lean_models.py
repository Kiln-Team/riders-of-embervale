#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""python3 art/tools/test_lean_models.py      (needs numpy and a C compiler, as lean_models.py does)"""
import json
import os
import shutil
import struct
import unittest

try:
    import numpy as np
    import lean_models as L
    HAS = shutil.which(os.environ.get("CC", "cc"))
except ImportError:
    HAS = None


def sheet(n, left, bent=1 / 512):
    """A bent sheet of n x n squares as careless programs write it: three points of its own for each triangle, and the triangles in no order."""
    x, y = np.meshgrid(np.arange(n), np.arange(n))
    a = np.stack([x, y], -1).reshape(-1, 2)
    corners = np.concatenate([a[:, None] + [(0, 0), (1, 0), (0, 1)], a[:, None] + [(1, 0), (1, 1), (0, 1)]])
    corners = corners[np.random.default_rng(4).permutation(len(corners))].reshape(-1, 2)
    P = np.concatenate([corners * [1, 1], np.zeros((len(corners), 1))], 1).astype("<f4") - [n if left else 0, 0, 0]
    P[:, 2] = (P[:, :2] ** 2).sum(1) * bent
    return P.astype("<f4"), np.tile(np.array([0, 0, 1], "<f4"), (len(P), 1)), (np.abs(P[:, :2]) / 64).astype("<f4"), np.arange(len(P), dtype="<u2")


def glb(parts):
    doc = {"asset": {"version": "2.0", "extras": {"dragonSize": 1}}, "materials": [{"name": "fur_1"}], "meshes": [{"primitives": []}], "accessors": [], "bufferViews": []}
    data = b""
    for arrays in parts:
        at = []
        for a in arrays:
            doc["bufferViews"].append({"buffer": 0, "byteOffset": len(data), "byteLength": a.nbytes})
            doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": 5126 if a.dtype.kind == "f" else 5123, "count": len(a), "type": f"VEC{a.shape[1]}" if a.ndim > 1 else "SCALAR"})
            at.append(len(doc["accessors"]) - 1)
            data += a.tobytes() + b"\0" * (-a.nbytes % 4)
        doc["meshes"][0]["primitives"].append({"attributes": dict(zip(("POSITION", "NORMAL", "TEXCOORD_0"), at)), "indices": at[3], "material": 0})
    doc["buffers"] = [{"byteLength": len(data)}]
    text = json.dumps(doc).encode()
    text += b" " * (-len(text) % 4)
    return struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(data), len(text), 0x4E4F534A) + text + struct.pack("<II", len(data), 0x4E4942) + data


def triangles(raw):
    """Every triangle with all numbers of its corners and the tangents the cook will give them, sorted."""
    size, = struct.unpack_from("<I", raw, 12)
    doc, rest, out, points = json.loads(raw[20:20 + size]), raw[28 + size:], [], 0
    for p in doc["meshes"][0]["primitives"]:
        def read(i, kind, wide):
            a, v = doc["accessors"][i], doc["bufferViews"][doc["accessors"][i]["bufferView"]]
            return np.frombuffer(rest, kind, a["count"] * wide, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, wide)
        P, N, UV = (read(p["attributes"][k], "<f4", w) for k, w in (("POSITION", 3), ("NORMAL", 3), ("TEXCOORD_0", 2)))
        T = read(p["indices"], "<u2", 1).reshape(-1, 3).astype("i8")
        out.append(np.concatenate([P, N, UV, L.tangents(P, N, UV, T)], 1)[T].reshape(len(T), -1))
        points += len(P)
    return sorted(map(tuple, np.concatenate(out).tolist())), len(doc["meshes"][0]["primitives"]), points, doc


def corners(raw):
    """Where the corners of the first part's triangles lie, in the order they are drawn."""
    size, = struct.unpack_from("<I", raw, 12)
    doc = json.loads(raw[20:20 + size])
    part = doc["meshes"][0]["primitives"][0]

    def read(i, kind, wide):
        a = doc["accessors"][i]
        return np.frombuffer(raw, kind, a["count"] * wide, 28 + size + doc["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(-1, wide)
    return read(part["attributes"]["POSITION"], "<f4", 3)[read(part["indices"], "<u2", 1).ravel()].tolist()


@unittest.skipUnless(HAS, "numpy or a C compiler is missing")
class Lean(unittest.TestCase):
    def setUp(self):
        self.old = glb([sheet(60, False), sheet(60, True)])           # two parts of one paint that meet in a line
        self.new, self.told = L.file(self.old)

    def test_the_triangles_are_the_same_and_the_points_are_there_once(self):
        (was, parts, points, _), (now, parts_, points_, doc) = triangles(self.old), triangles(self.new)
        self.assertEqual(was, now)
        self.assertEqual((parts, points, parts_), (2, 2 * 60 * 60 * 6, 1))
        self.assertLessEqual(points_, 2 * 61 * 61)
        self.assertEqual({"dragonSize": 1}, doc["asset"]["extras"])   # art/dragon/size.py's stay alone

    def test_the_card_has_less_to_do(self):
        _, (_, _, before), (_, _, after), _ = self.told[0]
        self.assertLess(after, before / 3)

    def test_a_file_that_is_done_stays_as_it_is(self):
        self.assertEqual((self.new, []), L.file(self.new))

    def test_triangles_on_each_other_keep_their_order(self):
        P = np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0]] * 3 + [[0, 1, 0], [1, 0, 0], [0, 0, 0]], "f4").reshape(-1, 3, 3)
        self.assertEqual([0, 3, 1, 2], L.ties(P, np.arange(4), np.array([2, 3, 0, 1])).tolist())

    def test_what_lies_in_one_plane_keeps_its_order(self):
        old = glb([sheet(20, False, 0)])
        new, ((_, (_, points, _), (_, fewer, _), _),) = L.file(old)
        self.assertEqual(corners(old), corners(new))
        self.assertLess(fewer, points / 4)


if __name__ == "__main__":
    unittest.main()
