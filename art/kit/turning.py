# SPDX-License-Identifier: MIT
"""How a gait goes round a turn. The whole animal leans in, rider and all; its spine bends along the arc, and the head looks where it goes. Every foot stands still on the ground while the
body goes round, so the inside legs step shorter and the outside legs further, and they come across in front. Each clip is for the sharpest turn the animal can make at its speed; the graph
blends between that and going straight by how sharp the turn is (its input "turn").

The description, "turns", by speed: `rate`, the sharpest turn, degrees each second; `lean`, how far it leans in that turn, degrees; `sink`, how much lower the body goes so that the outer legs
reach, metres; `level`, how much of the lean a chain takes back, so that the eyes stay nearer to level than the back; `slow`, of the sharpest turn: the smaller steps of one that turns slowly on
the spot. A gait's "bend": `yaw`, how much of the arc each chain takes, degrees at the sharpest turn (what points backwards goes the other way); `cross`, how far the outside legs come in,
metres; `long`, how much longer they stay on the ground; `high`, how much higher they come up; `ahead`, how much further ahead they step, metres (.025 without a word); `aside`, {row of legs: metres}: how far the feet go to the inside with a body that bends that far;
`wide`, {row: metres}: how much wider apart the legs go than straight ahead; `round`: the body swings over its feet, so in the air a leg comes back from one side to the other; by this share of the way
it goes to the side first or last, whichever leads it round the leg that stands;
`outer`, `inner`: {row:
how much further out the outside or the inside leg of that row swings, metres, at a quarter, half and three quarters of the swing}: so that the legs pass each other, gathered under a body that leans."""
import copy
import math

import numpy as np

from .gait import Gait
from .space import D, Rz


def at(table, v):
    return float(np.interp(v, [x for x, _ in table], [y for _, y in table]))


def bend_along(b, yaw, side):
    for chain, degrees in yaw.items():
        setattr(b, chain + "_yaw", getattr(b, chain + "_yaw") + side * degrees)


def lean_in(b, turns, high, lean, sink, side):
    """The whole body leans about the ground it stands on. high: how high above it the middle of the back is."""
    b.x += side * high * math.sin(lean * D)
    b.y -= high * (1 - math.cos(lean * D)) + sink
    b.roll -= side * lean
    for chain, share in turns.items():
        setattr(b, chain + "_roll", getattr(b, chain + "_roll") + side * lean * share)


def round_a_turn(g, gait, side):
    """The gait `g` in the sharpest turn its speed allows; side 1 turns left, -1 right."""
    turns, arc = g.rig.animal["turns"], g.rig.animal["gaits"][gait]["bend"]
    lean, rate, sink = (at(turns[k], abs(g.v)) for k in ("lean", "rate", "sink"))
    straight = g.body

    def body(ph, b):
        if straight:
            straight(ph, b)
        lean_in(b, turns["level"], g.rig.pivot[1] + b.y, lean, sink, side)
        bend_along(b, arc["yaw"], side)
    feet = {}
    for k, f in g.feet.items():
        f = copy.copy(f)
        f.lead = f.bias
        inside = (g.rig.legs[k].side > 0) == (side > 0)
        more = -1 if inside else 1
        f.duty *= 1 + more * arc["long"]
        f.H = tuple(h * (1 + more * arc["high"] * w) for h, w in zip(f.H, (.6, 1, .8)))
        f.dx += side * (.012 if inside else arc["cross"])
        f.lead += more * arc.get("ahead", .025)
        leg = g.rig.legs[k]
        f.dx += side * arc.get("aside", {}).get(leg.row, 0.0) + leg.outward * arc.get("wide", {}).get(leg.row, 0.0)
        if arc.get("round"):
            back = side * rate * D * leg.T[2] * f.duty * g.T                        # how far to the side it comes back in the air
            first = 1 if (leg.T[2] > 0) == inside else -1
            f.swing_dx = tuple(x + first * arc["round"] * w * back for x, w in zip(f.swing_dx if isinstance(f.swing_dx, tuple) else (.75 * f.swing_dx, f.swing_dx, .75 * f.swing_dx), (.75, 1, .75)))
        row = arc.get("rows", {}).get(g.rig.legs[k].row)                          # {row: [[ahead, outward] on the inside, [ahead, outward] on the outside]}: where many legs would cross
        if row:
            f.lead += row[0 if inside else 1][0]
            f.dx += g.rig.legs[k].side * row[0 if inside else 1][1]
        aside = arc.get("inner" if inside else "outer", {}).get(g.rig.legs[k].row)
        if aside:
            q = f.swing_dx if isinstance(f.swing_dx, tuple) else (.75 * f.swing_dx, f.swing_dx, .75 * f.swing_dx)
            f.swing_dx = tuple(x + g.rig.legs[k].outward * w for x, w in zip(q, aside))
        feet[k] = f
    return Gait(g.rig, g.T, g.v, feet, body=body, drop=g.drop, vx=g.vx, turn=side * rate, like=g, tilt=side * lean)


S4 = np.diag([-1.0, 1.0, 1.0, 1.0])


def other(k):
    """The leg of the other side."""
    return ("r" if k[0] == "l" else "l") + k[1:]


def mirror(rig, out):
    """The same pose seen in a mirror."""
    return {rig.flip(j): S4 @ M @ S4 for j, M in out.items()}


def lean_over(clip, side, degrees):
    """A clip in the air as one that goes round a turn has it: the animal leans as a whole."""
    M = np.eye(4)
    M[:3, :3] = Rz(-side * degrees)
    clip.frames = [{j: M @ X for j, X in f.items()} for f in clip.frames]
    return clip


class Mirrored:
    """A gait as its own reflection: the canter on the other lead."""

    def __init__(self, g):
        self.g, self.rig, self.T, self.v, self.vx, self.turn, self.wind = g, g.rig, g.T, g.v, -g.vx, -g.turn, g.wind
        self.feet = {other(k): f for k, f in g.feet.items()}

    def trunk(self, ph):
        return self._flip(self.g.trunk(ph))

    @staticmethod
    def _flip(b):
        for k in b.SIDEWAYS:
            setattr(b, k, -getattr(b, k))
        for a in b.FIELDS:                                    # an ear or an arm on the left becomes the one on the right
            if a.endswith("_l") or "_l_" in a:
                o = a[:-2] + "_r" if a.endswith("_l") else a.replace("_l_", "_r_")
                x, y = getattr(b, a), getattr(b, o)
                setattr(b, a, y)
                setattr(b, o, x)
        return b

    def ground(self, k, u):
        return self.g.ground(other(k), u) * np.array([-1.0, 1, 1])

    def pose(self, ph, b=None):
        out, fr, info = self.g.pose(ph, self._flip(b) if b else None)
        return mirror(self.rig, out), {k: S4 @ M @ S4 for k, M in fr.items()}, {other(k): v for k, v in info.items()}
