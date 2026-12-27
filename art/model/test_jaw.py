#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""python3 art/model/test_jaw.py: the step that lets the skin of the lower jaw go with the jaw (jaw.py)."""
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import jaw  # noqa: E402

MODELS = Path(__file__).resolve().parents[2] / "models"
NAMES = ["root", *jaw.SKULL, *jaw.JAW, "neck_004", "neck_003"]
CHIN, CHEEK, THROAT = (.03, 2.08, jaw.NOSE - .20), (.05, 2.45, jaw.NOSE - .35), (.04, 2.2, jaw.NOSE - .65)


def one(place, joints, skin=True):
    """What becomes of one point that hangs on `joints` (name: weight)."""
    J, W = np.zeros((1, 4), np.uint8), np.zeros((1, 4))
    for k, (n, w) in enumerate(joints.items()):
        J[0, k], W[0, k] = NAMES.index(n), w
    j, w, _ = jaw.mend(np.array([place]), J, W, NAMES, skin)
    out = {}
    for a, b in zip(j[0], w[0]):
        if b > 0:
            out[NAMES[a]] = out.get(NAMES[a], 0) + round(float(b), 4)
    return out


class Jaw(unittest.TestCase):
    def test_the_chin_goes_with_the_jaw_and_the_cheek_stays(self):
        self.assertEqual(one(CHIN, {"skull": .4, "jaw_001": .6}), {"jaw_001": 1})
        for place in (CHEEK, THROAT):
            self.assertEqual(one(place, {"skull": .8, "jaw_001": .2}), {"skull": .8, "jaw_001": .2})

    def test_the_upper_lip_stays_where_it_was(self):
        for place in ((.01, 2.075, jaw.NOSE - .04), (.03, 2.095, jaw.NOSE - .07), (.05, 2.12, jaw.NOSE - .11), (.06, 2.15, jaw.NOSE - .14)):
            self.assertEqual(one(place, {"skull": .5, "nose_L": .35, "jaw_001": .15}), {"skull": .5, "nose_L": .35, "jaw_001": .15})

    def test_what_the_neck_holds_it_keeps(self):
        self.assertEqual(one(CHIN, {"skull_L": .3, "neck_004": .7}), {"jaw_001": .3, "neck_004": .7})

    def test_with_four_joints_taken_none_of_the_neck_is_lost(self):
        got = one(CHIN, {"skull_L": .3, "head": .1, "neck_004": .4, "neck_003": .2})
        self.assertAlmostEqual(got["jaw_001"], .4, 3)
        self.assertEqual((got["neck_004"], got["neck_003"]), (.4, .2))

    def test_a_strap_on_the_skin_goes_along_a_rein_the_bit_and_a_plate_do_not(self):
        self.assertEqual(one(CHIN, {"skull_L": .5, "jaw_001": .5}, skin=False), {"jaw_001": 1})
        for hangs in ({"jaw_001": .5, "head": .5}, {"jaw_001": 1}, {"skull": 1}, {"head": .6, "neck_003": .4}):
            self.assertEqual(one(CHIN, hangs, skin=False), hangs)

    def test_only_joints_and_weights_change_and_twice_is_once(self):
        for name in ("wild_lod3.glb", "tack_lod3.glb", "warhorse_lod3.glb", "pegasus_lod3.glb"):
            with self.subTest(name), tempfile.TemporaryDirectory() as folder:
                copy = Path(shutil.copy(MODELS / name, folder))
                doc, old = jaw.glb.read(copy)
                jaw.level(copy)
                once = copy.read_bytes()
                self.assertEqual(jaw.level(copy), 0)
                self.assertEqual(copy.read_bytes(), once)
                after, new = jaw.glb.read(copy)
                self.assertEqual(after, doc)
                may = np.zeros(len(old), bool)
                for part in (p for m in doc["meshes"] for p in m["primitives"]):
                    for k in ("JOINTS_0", "WEIGHTS_0"):
                        a = doc["accessors"][part["attributes"][k]]
                        at = doc["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)
                        may[at:at + jaw.view(doc, old, part["attributes"][k]).nbytes] = True
                    self.assertTrue((jaw.view(doc, new, part["attributes"]["WEIGHTS_0"]).sum(1, dtype=np.int64) == 65535).all())
                self.assertFalse((np.frombuffer(old, np.uint8) != np.frombuffer(new, np.uint8))[~may].any())


if __name__ == "__main__":
    unittest.main()
