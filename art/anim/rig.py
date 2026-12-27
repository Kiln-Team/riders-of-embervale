# SPDX-License-Identifier: MIT
"""The war horse as a body to pose: the kit (art/kit) with the horse's description, mounts/horse.json. The scripts beside this one ask here for everything.

Everything is in glTF model space, metres: +X the horse's left, +Y up, +Z forward. Angles in degrees.
  Rx(+) nose down, Ry(+) turns left, Rz(+) lifts the left side."""
import numpy as np

import glb  # noqa: F401  it finds the kit
from kit import animal, body
from kit.body import blend, pose_trunk, settle, swing_blade  # noqa: F401
from kit.space import I4, D, Rx, Ry, Rz, Spline, about, at, bump, direction, euler, mat, mix, quat, slerp, smooth, unit  # noqa: F401

HORSE = animal.load("horse")
LEGS = {leg["key"]: leg for leg in HORSE["skeleton"]["legs"]}
HOOF = {k: leg["joints"][-1][0] for k, leg in LEGS.items()}
# A hoof -> the joint that stays where the clip has that hoof when the ground moves the leg (art/model/leg_order.py). It moves nothing one could see.
SOLES = {HOOF[k]: leg["sole"] for k, leg in LEGS.items()}
PIVOT = np.array(HORSE["skeleton"]["pivot"], float)
Trunk = body.trunk_of(HORSE)


class Rig(body.Rig):
    def __init__(self, path):
        super().__init__(path, HORSE)


def standing(rig, b, hoof=None):
    """A pose with all four hooves where they stand at rest; `hoof` moves some: {key: dict(dx, dy, dz, pitch, yaw, alpha)}."""
    out, fr = pose_trunk(rig, b)
    for k, leg in rig.legs.items():
        h = (hoof or {}).get(k, {})
        R = Ry(h.get("yaw", 0.0)) @ Rx(h.get("pitch", 0.0))
        T = leg.T + np.array([h.get("dx", 0.0), h.get("dy", 0.0), h.get("dz", 0.0)])
        C = T + R @ (leg.C - leg.T)
        S, n = swing_blade(rig, out, fr, leg, h.get("blade", 0.0))
        a = h.get("alpha", leg.pastern)
        F = leg.fetlock_of(C, a)
        pts, basis, _, _, _ = leg.solve(S, F, n, r=h.get("r", 0.0))
        leg.place(out, pts, basis, C, R)
    settle(rig, out)
    return out, fr
