# SPDX-License-Identifier: MIT
"""The bogback for the film, sculpted: joints and measures of the accepted outline (out/mounts/kit/water.py), everything on them new. body("head"): neck and head only, for looking; body("all"): the whole animal."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.environ.get("MOUNTS_KIT", "out/mounts/kit")
sys.path[:0] = [HERE, KIT, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "kit", "film")]
import water  # noqa: E402
import reptile  # noqa: E402
from beast import Clay, V  # noqa: E402
import head as H_  # noqa: E402

NECK = ["neck_001", "neck_002", "neck_003", "neck_004"]


def rig():
    q = dict(reptile.Q["bogback"])
    q["more"] = water.turtle_more
    r = reptile.quad(q)
    C, s, out, up, al = H_.eye(r)
    for n in ("eye", "lid_up", "lid_low", "lid_up_half", "lid_low_half"):          # the eye sits further forward and higher than in the old head
        for side, f in (("L", 1), ("R", -1)):
            i = r.i(f"{n}_{side}")
            r.head[i], r.tip[i] = C * (f, 1, 1), (C + out * s) * (f, 1, 1)
    return r, q


def neck(c):
    r = c.rig
    P = np.array([r.at("spine_006") + V(0, -.16, .10)] + [r.at(n) for n in NECK] + [r.at("head"), r.at("head") + V(0, -.02, .12)])
    P[1:-2, 1] -= .015
    c.tube(P, [(0, .30, .25, .27), (.25, .285, .235, .26), (.55, .272, .222, .255), (.80, .268, .205, .270), (1, .262, .17, .255)], on=["spine_006"] + NECK + ["head"], k=.05, n=44, label=2)
    ln = lambda t: np.array([np.interp(t, np.linspace(0, 1, len(P)), P[:, k]) for k in range(3)])  # noqa: E731
    on = ["spine_006"] + NECK + ["head"]
    c.add([ln(t) + V(0, -.23, 0) for t in np.linspace(.15, 1, 7)], [.07, .10, .11, .11, .10, .09, .06], [.06] * 7, [.05, .07, .08, .085, .08, .07, .05], on=on, k=.09, n=24, label=2)          # loose skin under the throat
    g = np.random.default_rng(11)
    side = lambda t, a, f=1.: ln(t) + V(np.sin(a) * .285 * f, np.cos(a) * (.225 if np.cos(a) > 0 else .29) * f, 0)  # noqa: E731
    for i, t in enumerate(np.linspace(.16, .93, 19)):                            # folds round the neck: they start and end anywhere, sag forward below, some split
        t += g.uniform(-.012, .012)
        a0, a1 = sorted(g.uniform(0, np.pi, 2))
        a0, a1 = (0 if a0 < .5 else a0), (np.pi if i % 3 == 0 else min(a1, 2.5) if a1 - a0 > .9 else a0 + 1.3)
        A_ = np.linspace(a0, a1, 12)
        k = g.uniform(.03, .06)
        w = np.sin(np.linspace(.12, np.pi - .12, 12)) ** .5
        w = np.where((A_ < .3) | (A_ > np.pi - .3), 1., w) * np.where(A_ > 2.4, .7, 1.)
        c.crease([side(t + k * np.sin(a * 1.3 + i) + .03 * (1 - np.cos(a)) / 2, a) for a in A_], g.uniform(.026, .044) * w, g.uniform(.012, .022), on=on, n=36, e=w)
    for a, d in ((1.9, .012), (2.35, .012)):                       # and long ones under the jaw
        c.crease([side(t, a + .1 * np.sin(6 * t)) for t in np.linspace(.35, 1.0, 8)], .034, d, on=on, n=30)


def body(name):
    r, q = rig()
    c = Clay(r)
    c.q = q
    c.axis = lambda p: V(0, .8, p[2])
    neck(c)
    c.HEAD = H_.head(c, horns=not name.endswith("bare"))
    return c


BOX = dict(head=((-.02, .55, 1.05), (.55, 1.65, 2.75)))
