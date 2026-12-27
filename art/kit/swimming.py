# SPDX-License-Identifier: MIT
"""How an animal swims. No foot finds the ground, so a leg is a stroke and nothing else: a long pull back with the leg stretched, then folded and brought forward close to the body.
A horse's legs go in diagonal pairs, like a slow trot; the hind legs drive, the forelegs hold the forehand up. Head and neck stay out, the nose level, the croup hangs a little lower.

The description, "water": `floats`, metres of water in which it begins to swim, and in which the game then holds it (`minSwimWaterDepth` in the creature's block); `sinks`, how much lower than
standing the body hangs in it; `speed` in m/s and `rate`, degrees a second in the sharpest turn; `bend` and `level` as on land (turning.py). `catches`: when each leg catches the water. For each
row one stroke of a leg from that moment: where the leg's end is against where it stands at rest, in the frame of what carries it (fz forward, fy up, metres); r: how much more the knee bends
than the elbow; curl: how far the foot folds; blade: the shoulder blade forward. `turn`: what a stroke is in a turn. swim, tread: `seconds` a stroke, `big`, how large the strokes are, `body`,
what the trunk does; what tread doesn't say is as it swims. wade: `deep`, metres of water, and what that adds to a walk."""
import math

import numpy as np

from . import body as B
from .gait import TAU, add_waves
from .space import Spline, at as place_at
from .turning import at, bend_along, lean_in


def head_up(rig, b, ph):
    """What wading adds to a walk: the animal carries its head out of the water, and nods less, against the nod of the walk."""
    add_waves(b, ph, rig.animal["water"]["wade"]["body"])


class Swim:
    """Stands in for a gait (gait.py). way: "swim" or "tread" of the description. side: 1 the sharpest turn to the left, -1 to the right."""

    def __init__(self, rig, way, side=0):
        self.water = w = rig.animal["water"]
        self.rig, self.T, self.v, self.vx, self.turn = rig, w[way]["seconds"], w["speed"] if way == "swim" else 0.0, 0.0, side * w["rate"]
        self.big, self.side = w[way]["big"], side
        self.body = {**w["swim"]["body"], **w[way]["body"]}
        self.wind = 0.0                                       # nothing blows here; the water is the tail's own (follow.py)
        self.feet = {}                                        # and nobody hears a foot
        self.keys = {}
        for row in rig.rows:
            k = w[row]
            mid = {c: float(np.mean(v)) for c, v in k.items() if c != "at"}
            low = dict(mid, fy=min(k["fy"]) + .12, fz=mid["fz"])          # a smaller stroke stays under the animal, with the leg as long as before
            self.keys[row] = {c: Spline(k["at"], [low[c] + (x - low[c]) * self.big for x in v], period=1.0) for c, v in k.items() if c != "at"}

    def leg(self, k, ph):
        """The channels of one leg at `ph` of the stroke."""
        leg = self.rig.legs[k]
        u = (ph - self.water["catches"][k]) % 1.0
        h = {c: f(u) for c, f in self.keys[leg.row].items()}
        h["fx"] = 0.0
        if self.side:
            t = self.water["turn"]
            inside = (leg.side > 0) == (self.side > 0)
            m = t[leg.row]["middle"]                          # the inside legs pull short, the outside ones long and round the outside: that turns it
            h["fz"] = m + (h["fz"] - m) * (t["inside"] if inside else t["outside"])
            h["fx"] = self.side * t[leg.row]["aside"] - (0 if inside else self.side * t["wide"] * math.sin(TAU * u))
        return h

    def trunk(self, ph):
        w, turns = self.water, self.rig.animal["turns"]
        b = self.rig.Trunk(y=-w["sinks"])
        add_waves(b, ph, self.body, self.big)                  # twice a stroke: each pair of legs drives once; the neck gives against the trunk, so that the head goes on nearly level
        b.breath = math.sin(TAU * ph)
        if self.side:                                          # it leans about the place the game holds, as on land: the rider's own place does the same (src/HorseLean.cs)
            lean_in(b, w["level"], self.rig.pivot[1] + b.y, at(turns["lean"], w["speed"]), at(turns["sink"], w["speed"]), self.side)
            bend_along(b, w["bend"], self.side)
        return b

    def pose(self, ph, b=None):
        rig = self.rig
        b = b or self.trunk(ph)
        out, fr = B.pose_trunk(rig, b)
        info = {}
        for k, leg in rig.legs.items():
            h = self.leg(k, ph)
            S, n = B.swing_blade(rig, out, fr, leg, h.get("blade", 0.0))
            info[k] = leg.free(out, S, place_at(fr[leg.carries], leg.F + np.array([h["fx"], h["fy"], h["fz"]])), n, h["curl"], max(h.get("r", 0.0), 0.0))
        B.settle(rig, out, b.breath)
        return out, fr, info
