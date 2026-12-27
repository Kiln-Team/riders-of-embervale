# SPDX-License-Identifier: MIT
"""The crocodile's film shape: the accepted clay (out/mounts/kit/water.py, `log`), its head worked out for the shot in which its eye fills the picture. Read by kit/film/fine.py: `shape.log`."""
import os
import sys

import numpy as np

OUT = os.environ.get("MOUNTS_KIT", "out/mounts/kit")
sys.path[:0] = [OUT, os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "kit", "film")]
import water  # noqa: E402
from beast import V  # noqa: E402
from laid import Skin, unit  # noqa: E402

SIZES = "base .015 .070 .5 .3"
NEAR = [((.150, .98, 2.27), .20, .28, .0052), ((.07, .90, 2.82), .10, .20, .0085)]          # the eye, the nostril; put right in body()
FAR = [((0, .3, 0), 1.6, .3, .030), ((0, .2, -3.), 2.0, .3, .040)]


def body(name):
    c = water.body("log")
    r = c.rig
    C, s, y, z = water.place(r, c.q, "log")
    o = V(1, 0, 0)
    old = Skin(f"{OUT}/film/log.npz")
    i = r.i("head")
    L = np.linalg.norm(r.tip[i] - r.head[i])
    H = lambda a, b, d: r.head[i] + (o * a + y * b + z * d) * L  # noqa: E731
    NEAR[0], NEAR[1] = (tuple(C + y * .01), .15, .34, .0052), (tuple(H(.075, .05, .94)), .06, .22, .0085)
    g = np.random.default_rng(4)
    on = dict(on="head")
    only = [i]
    # the socket: skin comes up all round the ball and holds it (its fine folds are the paint's: cut into the clay here they tore the net)
    round_ = lambda R, a, x=0.: C + s * R * (np.cos(np.radians(a)) * z + np.sin(np.radians(a)) * y) + o * s * x  # noqa: E731
    A_ = np.linspace(-205, 25, 26)          # from behind it, under it, to its front corner
    c.add([round_(1.13, a, .10 + .22 * np.sin(np.radians(max(-a, 0)))) for a in A_], .30 * s, on="head", k=.022, up=(1, 0, 0), label=3)
    # the brow: hard single scales in a row over the lid, the largest in the middle, each a little keeled; a second, lower row behind them
    for row, (R, n, x, big) in enumerate(((1.24, 7, .02, .27), (1.36, 6, -.42, .24))):
        for k, u in enumerate(np.linspace(0, 1, n)):
            a = 156 - 122 * u + 8 * row
            w = s * big * (.62 + .38 * np.sin(np.pi * u)) * g.uniform(.92, 1.08)
            d = np.cos(np.radians(a)) * z + np.sin(np.radians(a)) * y
            q = C + s * (R - .20) * d + o * s * x
            e = -np.sin(np.radians(a)) * z + np.cos(np.radians(a)) * y          # along the arc
            c.add([q - o * w * .75, q + d * w * .22, q + o * w * .85 + d * w * .10], [w * .55, w * .92, w * .60], [w * .42, w * .72, w * .30], on="head", k=.009, up=tuple(d), n=7, label=3)
    # a ridge from the eye's front corner to the nostril, in humps that get smaller; one from behind the eye to the neck
    for ends, n, w in (((H(.185, .11, .56), H(.145, .06, .70), H(.105, .035, .84)), 9, (.026, .014)), ((H(.235, .085, .22), H(.24, .07, .12), H(.235, .05, .03)), 5, (.026, .032))):
        P = old.line(ends, .012, out=y + .5 * o, only=only)
        c.swell(P, .034, .006, **on)
        for u in np.linspace(0, 1, n):
            p = P[int(u * (len(P) - 1))]
            c.swell([p + g.normal(0, .003, 3)], (w[0] + (w[1] - w[0]) * u) * g.uniform(.9, 1.12), .0125 * g.uniform(.7, 1.2), **on)
    # the plate between the eyes: a shallow trough with cross folds, humps along its rim
    c.swell(old.line([H(0, .16, .60), H(0, .16, .46), H(0, .16, .30)], .02, out=y, only=only), .055, -.012, **on)
    for d in (.57, .52, .47, .41, .35):
        c.crease(old.line([H(0, .16, d), H(.05, .16, d - .012), H(.095, .17, d + .006)], .012, out=y, only=only), .010, .0050, **on)
    # skull and snout: bone close under the skin, broken into plates by seams
    for P in ([H(.03, .14, .27), H(.10, .13, .24), H(.17, .11, .19), H(.25, .06, .16)], [H(.02, .12, .13), H(.10, .12, .11), H(.20, .08, .07)], [H(.09, .13, .26), H(.085, .12, .12), H(.08, .11, .02)],
              [H(.0, .08, .70), H(.05, .07, .68), H(.11, .05, .65)], [H(.0, .055, .79), H(.045, .05, .775), H(.09, .04, .76)], [H(.055, .08, .62), H(.050, .06, .74), H(.042, .045, .85)], [H(.16, .04, .66), H(.22, .0, .58), H(.29, -.02, .50)], [H(.13, .03, .76), H(.19, -.01, .70), H(.25, -.03, .64)]):
        c.crease(old.line([p + g.normal(0, .006, 3) for p in P], .014, out=y + .2 * o, only=only), .014, .0105, **on)
    for k in range(70):          # uneven all over
        a, d = g.uniform(0, .33), g.uniform(.04, .92)
        p = old.lay([H(a, .10, d)], y + .4 * o, only)[0]
        if np.linalg.norm(p - C) > s * 2.0:
            w = g.uniform(.014, .034)
            c.swell([p], w, g.uniform(.16, .38) * w, **on)
    # the nostril: a thick lip round it
    N = H(.075, .075, .945)
    ring = [N + L * .030 * (np.cos(t) * z + np.sin(t) * o) for t in np.linspace(0, 2 * np.pi, 15)]
    c.swell(old.line(ring, .010, out=y, only=only), .013, .0065, **on)
    return c
