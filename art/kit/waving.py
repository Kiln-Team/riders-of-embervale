# SPDX-License-Identifier: MIT
"""Animals that swim with their body (a crocodile) or with legs that are laid somewhere in the water (a turtle's oars), and not by paddling like a horse (swimming.py).

A wave runs down the back into the tail: ahead of the hips next to nothing moves, the end of the tail swings widest. The wave runs backwards a little faster than the animal goes forward; what is
left over pushes it. Every joint is turned so that the links lie on the wave, link by link, so nothing gets longer or shorter.

The description, "water", "ways": {clip: way}, besides what swimming.py says of `floats` and `sinks`. A way:
  seconds   one beat of the tail, or one stroke; `speed` m/s; `rate` degrees a second in the sharpest turn, with `lean`, `sink` and `bend` as on land (turning.py): then there is a _left and a _right
  high      metres the body lies higher than it floats at rest
  body      waves of the trunk, as in a gait
  wave      `through`: the chains it runs through, from the front; `long`: metres from crest to crest; `still`, `tip`: metres it swings to each side in front and at the end; `grows`: 1 evenly, 2 late;
            `begins`: how far ahead (z) it starts; `steady`: {chain: how much of the trunk's yaw it takes back}
  legs      for each row the name of a hold, or a stroke: {"at": [phase, ...], "holds": [name, ...]}; `catches`: when each leg begins its own; `sway`: degrees a laid leg gives to the water, late
"holds": {name: {row: [direction of each bone, and last of the foot from heel to toe]}}, in the frame of what carries the leg: x outward, y up, z forward, and as a fourth number how far the bone is
twisted about itself, degrees."""
import math

import numpy as np

from . import body as B
from .gait import TAU, add_waves
from .space import D, Ry, Spline
from .turning import bend_along, lean_in


class Wave:
    def __init__(self, rig, q):
        self.q, self.pivot = q, rig.pivot
        by = {c.name: c for c in rig.chains}
        self.joints = [b[0] for name in q["through"] for b in by[name].bends]
        tip = np.array(rig.animal["loose"][q["through"][-1]]["tip"], float)
        self.z = np.array([rig.p[j][2] for j in self.joints] + [tip[2]])
        self.front = max(rig.rows.values())

    def aside(self, z, ph):
        """How far to the left the back is at z."""
        q = self.q
        s = max((q["begins"] - z) / (q["begins"] - self.z[-1]), 0.0)
        return (q["still"] + (q["tip"] - q["still"]) * s ** q["grows"]) * math.cos(TAU * (ph + (z - self.z[-1]) / q["long"]))

    def on(self, b, ph):
        """Adds the wave to the body's settings."""
        a, c = self.aside(self.front, ph), self.aside(self.z[0], ph)
        yaw = math.atan2(a - c, self.front - self.z[0]) / D            # the trunk is stiff and lies on the wave from its hips' end to its shoulders
        b.yaw += yaw
        b.x += c + (a - c) * (self.pivot[2] - self.z[0]) / (self.front - self.z[0])
        X = [self.aside(z, ph) for z in self.z]
        turns, before = {}, yaw
        for j, x0, x1, z0, z1 in zip(self.joints, X, X[1:], self.z, self.z[1:]):
            now = -math.asin(max(min((x1 - x0) / (z0 - z1), .97), -.97)) / D
            turns[j], before = now - before, now
        b.turns = turns
        for chain, share in self.q.get("steady", {}).items():
            setattr(b, chain + "_yaw", getattr(b, chain + "_yaw") - share * yaw)


class Follows:
    """A tail that snakes over the ground after a walking body: each of its points goes to the side the root was on a moment ago, later and wider towards the end. A gait's "follows":
      chain   which; `late`: how much later its end is, of a stride; `wide`: how many times as far as the root it swings there; `grows`: 1 evenly, 2 late
    The gait's body then says nothing of that chain's yaw but what lies on top, and it doesn't hang on springs."""

    def __init__(self, g, n=120):
        self.q, rig = g.follows, g.rig
        self.chain = self.q["chain"]
        c = next(c for c in rig.chains if c.name == self.chain)
        self.joints = [b[0] for b in c.bends]
        P = np.array([rig.p[j] for j in self.joints] + [np.array(rig.animal["loose"][self.chain]["tip"], float)])
        self.l = np.linalg.norm(np.diff(P, axis=0), axis=1)
        s = np.concatenate([[0], np.cumsum(self.l)]) / self.l.sum()
        self.late, self.wide = self.q["late"] * s, 1 + (self.q["wide"] - 1) * s ** self.q.get("grows", 1)
        self.ph = np.arange(n) / n
        M = np.array([B.pose_trunk(rig, g.trunk(ph))[1][c.on] for ph in self.ph])
        x = M[:, 0, :3] @ P[0] + M[:, 0, 3]
        yaw = np.degrees(np.arctan2(M[:, 0, 2], M[:, 2, 2]))
        self.x, self.yaw = x - x.mean(), yaw - yaw.mean()

    def on(self, b, ph):
        x = np.interp(ph - self.late, self.ph, self.x, period=1.0) * self.wide
        turns, before = dict(b.turns), float(np.interp(ph, self.ph, self.yaw, period=1.0))
        for j, d, l in zip(self.joints, np.diff(x), self.l):
            now = -math.asin(max(min(d / l, .97), -.97)) / D
            turns[j], before = turns.get(j, 0.0) + now - before, now
        b.turns = turns


def held(rows):
    """The directions of a hold, each of length 1, with its twist behind it."""
    return np.array([[*(np.array(r[:3], float) / np.linalg.norm(r[:3])), r[3] if len(r) > 3 else 0.0] for r in rows])


class Waver:
    """Stands in for a gait (gait.py). side: 1 the sharpest turn to the left, -1 to the right."""

    def __init__(self, rig, way, side=0):
        self.water = w = rig.animal["water"]
        self.q = q = w["ways"][way]
        self.rig, self.side, self.T = rig, side, q["seconds"]
        self.v, self.vx, self.turn, self.wind, self.feet = q.get("speed", 0.0), 0.0, side * q.get("rate", 0.0), 0.0, {}
        self.wave = Wave(rig, q["wave"]) if "wave" in q else None
        self.legs = {}
        for row, s in q["legs"].items():
            if isinstance(s, str):
                self.legs[row] = (lambda u, d=held(w["holds"][s][row]): d)
            else:
                H = np.array([held(w["holds"][n][row]) for n in s["holds"]])
                f = [[Spline(s["at"], H[:, i, k], period=1.0) for k in range(4)] for i in range(H.shape[1])]
                self.legs[row] = (lambda u, f=f: np.array([[c(u) for c in d] for d in f]))

    def trunk(self, ph):
        w, q = self.water, self.q
        b = self.rig.Trunk(y=q.get("high", 0.0) - w["sinks"])
        add_waves(b, ph, q["body"])
        if self.wave:
            self.wave.on(b, ph)
        if self.side:
            lean_in(b, w["level"], self.rig.pivot[1] + b.y, q["lean"], q["sink"], self.side)
            bend_along(b, q["bend"], self.side)
        return b

    def directions(self, leg, ph):
        """Where each bone of the leg points at `ph`, and its foot, against what carries it."""
        d = self.legs[leg.row]((ph - self.q.get("catches", {}).get(leg.key, 0.0)) % 1.0) * [leg.side, 1, 1, 1]
        s = self.q.get("sway", {}).get(leg.row)
        if s:
            d = np.array([[*Ry(s * (i + 1) / len(d) * math.sin(TAU * (ph - .12 * i))) @ x[:3], x[3]] for i, x in enumerate(d)])
        return d

    def pose(self, ph, b=None):
        rig = self.rig
        b = b or self.trunk(ph)
        out, fr = B.pose_trunk(rig, b)
        info = {}
        for k, leg in rig.legs.items():
            S, _ = B.swing_blade(rig, out, fr, leg, 0.0)
            info[k] = leg.aimed(out, S, fr[leg.carries], self.directions(leg, ph))
        B.settle(rig, out, b.breath)
        return out, fr, info


def clips(rig, lazy):
    """{name: maker}; lazy(name, make, seed, held) makes the maker: held are the chains the wave moves itself."""
    out = {}
    for i, (way, q) in enumerate(rig.animal["water"].get("ways", {}).items()):
        held = tuple(q["wave"]["through"]) if "wave" in q else ()
        for end, side in (("", 0), ("_left", 1), ("_right", -1)) if "rate" in q else (("", 0),):
            out[way + end] = lazy(way + end, lambda way=way, side=side: Waver(rig, way, side), 1000 + 100 * i, held)
    return out
