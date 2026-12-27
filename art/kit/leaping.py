# SPDX-License-Identifier: MIT
"""Over something at speed, for any legs that solve like limb.py. A leap is the moment of the gallop in which nothing stands, drawn out: it begins as the last hind leg leaves and ends as the first front leg
lands, the feet tuck up on the way, and so it fits the gallop before it and the stride after it without a seam.

The description, "leap": `gait`: the gait it is made of; `seconds`; `tucks`: how high the feet come up on top of that, in shares of the leg's length; `body`: {field: how much}, with its sign as the
animal goes up: it turns round as it comes down, unless `comes` says how it is then; `falls`: {field: how much} the front end gives as it lands."""
import math

import numpy as np

from . import body as B, follow
from .clip import Clip
from .gait import FPS, gait
from .limb import spin
from .space import bump, mat, quat, slerp, smooth

DEFAULT = dict(gait="gallop", seconds=.80, tucks=.22, body=dict(pitch=9, loin=-7, chest=3, neck=5, head=-5, tail=-10, y=.03), falls=dict(y=-.09, pitch=-1.5, neck=-7, head=5, tail=6))


LANDS = .85                                                       # how far it tips the other way as it comes down, against how it went up
COMES = 1.5                                                       # seconds of what came before, after which a tail no longer knows where it began
CAUGHT = .45                                                      # seconds after which the fall is caught and it runs level again


def numbers(rig):
    return DEFAULT | rig.animal.get("leap", {})


def air(rig, g):
    """(as the last leg behind leaves, as the first in front lands) in the stride of a gait; without a flight the two are one."""
    front = max(rig.rows.values())
    up = [f.on for k, f in g.feet.items() if rig.rows[rig.legs[k].row] == front]
    lands = min(up)
    left = max((f.on + f.duty for k, f in g.feet.items() if rig.rows[rig.legs[k].row] != front and f.on + f.duty <= lands + 1e-9), default=lands)
    return left, lands


def down(q):
    """How the body is as it comes down."""
    return {f: -LANDS * x for f, x in q["body"].items()} | q.get("comes", {})


def add(b, more, k):
    for f, x in more.items():
        if f in b.FIELDS:
            setattr(b, f, getattr(b, f) + x * k)


class Leap:
    def __init__(self, rig, g, q):
        self.rig, self.g, self.q, self.T = rig, g, q, q["seconds"]
        self.a, self.b = air(rig, g)
        self.wind = g.wind

    def phase(self, t):
        s = min(max(t / self.T, 0), 1)
        return self.a + (self.b - self.a) * (3 * s * s - 2 * s ** 3)

    def trunk(self, t):
        s = min(max(t / self.T, 0), 1)
        b = self.g.trunk(self.phase(t))
        add(b, self.q["body"], smooth(s, 0, .30) * (1 - smooth(s, .24, .66)))
        add(b, down(self.q), smooth(s, .40, .92))
        return b

    def pose(self, t, b=None):
        rig, g, ph = self.rig, self.g, self.phase(t)
        s = min(max(t / self.T, 0), 1)
        b = b or self.trunk(t)
        out, fr = B.pose_trunk(rig, b)
        info, front = {}, max(rig.rows.values())
        for k, leg in rig.legs.items():
            q = g.steps[k]
            S, n = B.swing_blade(rig, out, fr, leg, q.blade(ph), q.hike(ph))
            pts, R, F, foot, inf = q.at(ph, S, n)
            fore = rig.rows[leg.row] == front
            w = bump(s, 0, .30, .42, .92) if fore else bump(s, .06, .48, .66, 1.0)                    # the front legs tuck first, the ones behind as they come over
            # as the body tips the legs go with it, all but at the two ends
            tip = b.pitch - g.trunk(ph).pitch
            lift = self.q["tucks"] * leg.reach * w
            F = F + np.array([0, lift - .10 * w * math.radians(abs(tip)) * leg.reach, 0])
            pts, R, ang, d, bend = leg.solve(S, F, n)
            pts_foot = mat(slerp(quat(foot), quat(R[-1] @ spin(leg.axis, 24 if not leg.round else 6)), w))
            leg.place(out, pts, R, pts[-1], pts_foot)
            if "load" in inf:
                leg.spread(out, inf["load"])
            info[k] = dict(inf, down=False, stretch=d, ang=ang, bend=bend, **leg.names(ang))
        B.settle(rig, out, b.breath)
        return out, fr, info


def running(g, until, seconds):
    """The poses of a gait up to the moment `until` of its stride: what an animal comes from has set its tail going."""
    return [g.pose((until - i / FPS / g.T) % 1.0)[0] for i in range(round(seconds * FPS), 0, -1)]


def follows(rig, before, frames, loose, wind, after=()):
    """Moves all that is loose, as it is after `before` and ahead of `after`."""
    whole = before + frames + list(after)
    loose(rig, whole, False, follow.Style(), FPS, wind)
    return whole[len(before):len(before) + len(frames)]


def landing(rig, g, n):
    """The poses of a gait after a leap, from its first front foot down."""
    q, (_, start) = numbers(rig), air(rig, g)
    out = []
    for i in range(n):
        ph = (start + i / FPS / g.T) % 1.0
        b = g.trunk(ph)
        comes_down(b, q, i / FPS)
        out.append(g.pose(ph, b))
    return out


def leap(rig, loose=follow.run):
    q = numbers(rig)
    p = Leap(rig, gait(rig, q["gait"]), q)
    made = [p.pose(i / FPS) for i in range(round(p.T * FPS) + 1)]
    frames = follows(rig, running(p.g, p.a, COMES), [f[0] for f in made], loose, p.wind, [f[0] for f in landing(rig, p.g, round(CAUGHT * FPS))[1:]])
    c = Clip("leap", frames, False, [f[2] for f in made], moments=[dict(kind="takeoff", at=.02, strength=1.0), dict(kind="exhale", at=.10, strength=.8)])
    c.leap = p
    return c


def comes_down(b, q, t):
    """What the landing adds to the gait's own body: it is still tipped forward, and the front end takes the fall."""
    add(b, down(q), 1 - smooth(t, 0, .34))
    add(b, q["falls"], bump(t, 0, .12, .15, .46))


def land_run(rig, name, g, loose=follow.run):
    """What comes after a leap: the gait `g` from the moment in which its first front leg lands, whole strides of it."""
    q, (_, start) = numbers(rig), air(rig, g)
    strides = math.ceil(CAUGHT / g.T) + 1                                                     # until it runs level again, and one more to go over into the gait from
    n = round(g.T * FPS) * strides
    made = landing(rig, g, n + 1)
    p = Leap(rig, gait(rig, q["gait"]), q)
    before = running(p.g, p.a, COMES - p.T) + [p.pose(i / FPS)[0] for i in range(round(p.T * FPS))]
    frames = follows(rig, before, [f[0] for f in made], loose, g.v)
    steps = sorted((dict(foot=k, at=round(((f.on - start) % 1.0 + i) * g.T, 4), strength=1.0 if rig.legs[k].fore else .8, pos=g.ground(k, 0.0)) for k, f in g.feet.items() for i in range(strides)), key=lambda s: s["at"])
    c = Clip(name, frames, False, [f[2] for f in made], (0, g.v, g.turn), g.T, steps, [dict(kind="landing", at=0.0, strength=1.0), dict(kind="exhale", at=.12, strength=.9)], gait=g)
    c.start = start
    return c
