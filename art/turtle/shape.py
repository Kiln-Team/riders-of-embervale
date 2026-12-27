# SPDX-License-Identifier: MIT
"""The turtle's film shape: the accepted clay (out/mounts/kit/water.py, `turtle`) with its horns set into the head, each in a ring of skin, a harder brow and beak, and a shell that passes for a rock. Read by
kit/film/fine.py: `shape.turtle`."""
import os
import sys

import numpy as np

OUT = os.environ.get("MOUNTS_KIT", "out/mounts/kit")
sys.path[:0] = [OUT, os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "kit", "film")]
import water  # noqa: E402
from beast import V  # noqa: E402
from laid import Skin, unit  # noqa: E402

SIZES = "base .014 .060 .5 .3"
NEAR = [((.2, 1.2, 1.9), .20, .35, .0085)]
FAR = [((0, .4, -2.6), 1.2, .3, .040), ((0, .4, -.4), .75, .2, .045)]


def body(name):
    c = water.body("turtle")
    r = c.rig
    C, s, y, z = water.place(r, c.q, "bogback")
    o, i = V(1, 0, 0), r.i("head")
    L = np.linalg.norm(r.tip[i] - r.head[i])
    H = lambda a, b, d: r.head[i] + (o * a + y * b + z * d) * L  # noqa: E731
    old = Skin(f"{OUT}/film/turtle.npz")
    g = np.random.default_rng(6)
    NEAR[0] = (tuple(H(.12, .05, .45)), .42 * L, .30, .0085)
    # the horns: rooted deep in the head, out of a thick ring of skin with a second, flatter one behind it
    c.parts = [q for q in c.parts if not q["name"].startswith("h0.")]
    for a, b, d in ((.22, .10, .08), (.27, -.02, .06), (.10, .20, .10)):
        A_, B_, E_ = H(a, b, d + .06), H(a * 1.25, b * 1.4 + .02, d - .12), H(a * 1.4, b * 1.6, d - .30)
        d0 = unit(A_ - B_)
        c.horn(f"h{a}", [A_ + d0 * .16 * L - o * .03 * L, A_ + d0 * .02 * L, B_, E_], [(0, .070 * L), (.30, .070 * L), (.62, .046 * L), (1, .004)], "head", 22, 14, kind="horn")
        # where it comes out of the skin that is there
        u = np.linspace(-.12, .20, 40)[:, None]
        line = A_ - d0 * L * u
        k = np.array([np.linalg.norm(old.P - p, axis=1).min() for p in line])
        inside = np.array([((p - old.P[(e := np.linalg.norm(old.P - p, axis=1).argmin())]) @ old.N[e]) for p in line])
        out = line[np.flatnonzero(inside > -.02 * L)[0]] if (inside > -.02 * L).any() else line[k.argmin()]
        n = unit(B_ - A_)
        side = unit(np.cross(n, y))
        up = np.cross(side, n)
        for m, (back, R, t) in enumerate(((.006, .074, .019), (-.026, .084, .022))):
            ring = [out + n * back * L + (side * np.cos(w) + up * np.sin(w)) * R * L for w in np.linspace(0, 2 * np.pi, 19)]
            c.add(ring, t * L, on="head", k=.012, up=tuple(n), label=3)
        c.add([out - n * .10 * L, out - n * .01 * L], [.095 * L, .072 * L], on="head", k=.045, n=5, label=3)
    # over the eye a hard ledge, from it a low keel to the beak; the beak's edge
    P = old.line([H(.255, .115, .43), H(.262, .150, .50), H(.250, .150, .57), H(.215, .125, .66)], .012, out=y + .6 * o, only=[i])
    t = np.linspace(0, 1, len(P))
    c.add(P, (.010 + .020 * np.sin(np.pi * t)) * L * 1.3, on="head", k=.018, label=3)
    for a in (.05, .13):
        P = old.line([H(a, .24, .20), H(a, .22, .45), H(a * .8, .15, .70), H(a * .5, .08, .86)], .014, out=y, only=[i])
        c.swell(P, .024, .008, on="head")
    # the skin holds the eye
    ring = [C + s * 1.16 * (np.cos(w) * z + np.sin(w) * y) + o * s * .12 for w in np.linspace(0, 2 * np.pi, 25)]
    c.add(ring, .20 * s, on="head", k=.014, up=(1, 0, 0), label=3)
    # the seams of the shell only half as deep: they went right through it
    j = r.i("shell")
    for q in c.s:
        if q["op"] == "C" and q["W"][:, j].min() > .5:
            q["amp"] *= .45
    # plates on the crown
    for k_ in range(26):
        p = old.lay([H(g.uniform(0, .24), .2, g.uniform(.10, .62))], y + .5 * o, [i])[0]
        if np.linalg.norm(p - C) > 2 * s:
            w = g.uniform(.022, .042)
            c.swell([p], w, .24 * w, on="head")
    return c
