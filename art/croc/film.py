# SPDX-License-Identifier: MIT
"""The croc's shot in the promo film, 2.5 s, water at height 0: two shut eyes and two nostrils on still water like stones. The eyes open; then the long back comes up behind the head, which does not move,
stump after stump, as a trunk rises that was held down. Then it lies there.

  python3 art/croc/film.py <clay.npz> <out.npz>"""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import body  # noqa: E402,F401
from kit.act import Curve  # noqa: E402
from kit.film import shot  # noqa: E402
from kit.space import Rx, Ry, Rz, smooth  # noqa: E402

WATER = .985                                                      # so high on the standing animal the water comes when it floats
SUNK = 19.5                                                       # degrees the body hangs down behind the head while it hides
NOSE = 4.0, 8.5                                                   # degrees the head is lifted: first only the eyes are out, at last the nostrils too
SHUT = dict(up=-58.0, low=18.0)                                   # how far the lids turn from open to shut
OPENS = dict(L=.185, R=.15)


def lids(t, s):
    """How shut each lid is: 1 shut, 0 open. The lower one goes first; both go a little too far, then it looks out of narrower eyes."""
    a = OPENS[s]
    up, low = 1 - smooth(t, a + .03, a + .20), 1 - smooth(t, a, a + .15)
    wide = -.10 * smooth(t, a + .10, a + .24) + .24 * smooth(t, a + .30, a + .85)
    return up + wide * (1 - up), low + .6 * wide * (1 - low)


def round_about(z, degrees):
    """A turn about the line z."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    K = np.array([[0, -z[2], z[1]], [z[2], 0, -z[0]], [-z[1], z[0], 0]])
    return np.eye(3) + s * K + (1 - c) * K @ K


def main():
    clay, to = sys.argv[1:3]
    a = shot.Puppet(clay)
    long = (a.tip["head"] - a.p["head"]) / np.linalg.norm(a.tip["head"] - a.p["head"])      # the lids' own line: the eye's corners stay where they are
    neck, spine = [f"neck_{i:03d}" for i in range(1, 5)], [f"spine_{i:03d}" for i in range(1, 7)]
    tail = [f"tail_{i:03d}" for i in range(1, 17)]
    t = shot.seconds()
    # the body is pulled up behind the head by its own air: a push, late, a little too far, and back
    want = np.array([smooth(x, -.16, 1.50) for x in t])
    rise = shot.spring(want, 11.0, .62)
    bob = np.array([.010 * math.sin(2 * math.pi * (x - 1.2) / 2.4) * smooth(x, 1.2, 1.9) for x in t])
    look = Curve([(-.35, 0), (.62, 0), (.74, 1), (2.5, 1)], .02)
    frames = []
    for i, x in enumerate(t):
        th = SUNK * (1 - rise[i])
        turns = {"root": Rx(-th)}
        for n, share in zip(neck, (.02, .08, .20, .32)):          # bent close behind the head, so that the neck is under water too
            turns[n] = Rx(share * th)
        left = 0.0
        for k, n in enumerate(spine):                             # the back bends a little: the shoulders come first, the hips after them
            bend = -1.2 * math.sin(math.pi * min(max((x - .36 - .05 * (5 - k)) / .9, 0), 1)) ** 2
            left += bend
            turns[n] = Rx(bend) @ Ry(.8 * math.sin(2 * math.pi * x / 3.4 - .5 * (6 - k)))
        turns["head"] = Rx(.38 * th - left - NOSE[0] - (NOSE[1] - NOSE[0]) * smooth(x, .55, 1.5))      # the head stays where it is, whatever the body does
        for k, n in enumerate(tail):                              # an oar that has all the time in the world
            turns[n] = Ry((1.2 + .28 * k) * math.sin(2 * math.pi * x / 3.4 - .42 * k - 1.0)) @ Rx((.9 if k < 6 else -.4) * (1 - rise[i]) * -2)
        for s, k in (("L", 1), ("R", -1)):
            up, low = lids(x, s)
            # the lids turn about the line between the eye's corners, the head's long axis; + takes the upper one down over the eye
            for n, share in (("", 1), ("half_", .5)):
                turns[f"lid_up_{n}{s}"], turns[f"lid_low_{n}{s}"] = round_about(long, k * share * SHUT["up"] * up), round_about(long, k * share * SHUT["low"] * low)
            turns[f"eye_{s}"] = Ry(-k * 24 * look(x)) @ Rz(-k * 5 * look(x))
        # while it is shut the ball lies a little deeper, so that nothing shines between the lids
        deep = {f"eye_{s}": (-k * .008 * min(lids(x, s)[0], 1), -.004 * min(lids(x, s)[0], 1), 0) for s, k in (("L", 1), ("R", -1))}
        out = a.pose(turns, deep)
        at_ = out["head"][:3, :3] @ a.p["head"] + out["head"][:3, 3]
        goal = a.p["head"] + np.array([0, -WATER + bob[i] - .012 * (1 - rise[i]), .05 * smooth(x, .4, 1.9)])
        G = np.eye(4)
        G[:3, 3] = goal - at_
        frames.append({n: G @ M for n, M in out.items()})
    w = 35 * math.pi / 180
    u = np.array([smooth(x, -.6, 3.2) for x in t])[:, None]
    d = 3.25 - .35 * u
    film = shot.camera(np.c_[-math.sin(w) * d - .25, 0 * u + .16, 2.35 + math.cos(w) * d], np.c_[0 * u - .25, 0 * u + .24, 0 * u + 2.2], 31)
    names, B, head = shot.write(to, clay, frames, film, shot.camera((-8.5, 1.3, .2), (0, .15, .2), 36))
    print(len(B), "pictures; most sudden", shot.jumps(names, B, head))
    q = np.load(to)
    for x in (-.35, 0, .15, .3, .5, .7, .9, 1.1, 1.3, 1.5, 1.7, 2.0, 2.4):
        part, tops = shot.above(q, shot.BEFORE + round(x * 60))
        print(f"{x:5.2f} s  {100 * part:4.1f} % over the water:", tops[:9])


if __name__ == "__main__":
    main()
