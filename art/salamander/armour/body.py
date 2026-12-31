# SPDX-License-Identifier: MIT
"""The salamander as something to put armor on: its skin out of the game's own file, as places round the trunk, the head and the legs. The shapes (scales, blades, swords, cloth, hide) are the crocodile's (art/croc/armour/shapes.py)."""
import io
import math
from pathlib import Path

import numpy as np

from croc.armour.shapes import Flesh, Long, Tube, curve
from kit import glb

ROOT = Path(__file__).resolve().parents[3]
FILE = ROOT / "packs/heights" / "models/mounts/salamander/salamander.glb"
LIMBS = ("shoulder", "arm", "foot", "toe", "hip", "thigh", "leg", "sole", "pad", "eye", "lid", "seat", "root", "jaw", "elbow", "knee", "rib", "cloth", "throat")
PARTS = ("hide", "head")
SADDLE = (-.50, .74)                                                                        # from here to there the back belongs to saddle and blanket
STRAP = (1.02, 1.30)                                                                        # and here the breast strap runs round the neck


def flesh():
    doc, blob = glb.read(FILE)
    got = {"joints": np.array([doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]),
           "rest": np.linalg.inv(glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float))}
    for p in doc["meshes"][0]["primitives"]:
        k, a = doc["materials"][p["material"]]["name"], p["attributes"]
        got |= {f"{k}.P": glb.numbers(doc, blob, a["POSITION"]), f"{k}.F": glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int), f"{k}.J": glb.numbers(doc, blob, a["JOINTS_0"]), f"{k}.W": glb.numbers(doc, blob, a["WEIGHTS_0"], True)}
    f = io.BytesIO()
    np.savez(f, **got)
    f.seek(0)
    return Flesh(f, PARTS, LIMBS)


class Lay:
    """The surfaces an armor lies on: the trunk from the tail to the nose, and each piece of a leg."""

    def __init__(s, f):
        s.f, at = f, f.at
        s.trunk = Long(f.of(*f.trunk), -4.04, 2.44, nz=200, q=.90, soft=2)
        s.limb = {}
        for k, e in (("L", 1), ("R", -1)):
            for n, b, out, lo, hi in (("upper_arm", "forearm", [0, 1, 0], .05, .42), ("forearm", "forefoot", [e, 0, .35], .02, .44), ("thigh", "lower_leg", [0, 1, 0], .10, .52), ("lower_leg", "hind_foot", [e, 0, .35], .02, .50)):
                s.limb[n, k] = Tube(f.of(f"{n}_{k}"), at[f"{n}_{k}"], at[f"{b}_{k}"], out, [0, 0, 1], nh=10, nphi=24, lo=lo, hi=hi)
