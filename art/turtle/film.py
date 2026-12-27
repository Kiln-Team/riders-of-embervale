# SPDX-License-Identifier: MIT
"""The turtle's shot in the promo film, 2.5 s, the ground at height 0: a rock on the shore, sunk into the mud. It lifts, slowly, the front first, heavy; at last the head slides out of the shell, turns to us, and the eye
shuts and opens once.

  python3 art/turtle/film.py <clay.npz> <out.npz>"""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(Path(__file__).resolve().parent))
import bogback  # noqa: E402
import head  # noqa: E402
from kit import body  # noqa: E402,F401
from kit.act import Curve  # noqa: E402
from kit.film import shot  # noqa: E402
from kit.film.shot import onto, put, two_bones  # noqa: E402
from kit.space import Rx, Ry, Rz, about, at, smooth  # noqa: E402

DEEP = .64                                                        # so far it lies in the mud: the shell's edge is a hand above it
IN = 1.36                                                         # so far the head goes back into the shell
SHUT = dict(up=-10.0, low=38.0)                                   # a turtle's lower lid goes up; degrees about the eye's own line towards the beak. The beak is shut and stays so
PUSH = .035                                                       # at the end the head comes on a hand's breadth, as if it smelled us
NECK = [f"neck_{i:03d}" for i in range(1, 5)]
Y = Curve([(-.35, -DEEP), (.24, -DEEP), (.60, -.53), (1.10, -.29), (1.55, -.085), (1.86, -.004), (2.06, -.012), (2.5, -.008)], .06)
PITCH = Curve([(-.35, 0), (.24, 0), (.62, 4.2), (1.05, 4.8), (1.55, 1.2), (1.90, -.5), (2.2, 0), (2.5, .1)], .06)   # + front up
ROLL = Curve([(-.35, 0), (.26, 0), (.55, 1.6), (.95, -1.5), (1.40, .7), (1.8, 0), (2.5, 0)], .06)
OUT = Curve([(-.35, 0), (1.42, 0), (1.62, .24), (1.86, .80), (2.06, .985), (2.22, 1.0), (2.5, 1.0)], .03)
TURN = Curve([(-.35, 0), (1.78, 0), (2.10, 17), (2.26, 16), (2.5, 16)], .03)                          # to its right, to us
LIFT = Curve([(-.35, -4), (1.70, -4), (2.08, 7), (2.28, 5.5), (2.5, 5.8)], .03)


def lids(t):
    """1 shut, 0 open: they are shut when the head comes, open as it turns, and then once more, slowly."""
    first = 1 - smooth(t, 1.92, 2.10)
    blink = smooth(t, 2.20, 2.31) * (1 - smooth(t, 2.34, 2.47))
    return max(first, blink)


def about_eye(side, degrees):
    """Turns a lid about the line through the eye that points towards the beak; + lifts. side: 1 left, -1 right."""
    r = bogback.rig()[0] if not hasattr(about_eye, "axis") else None
    if r is not None:
        about_eye.axis = head.eye(r)[4]
    x, y, z = about_eye.axis
    a = math.radians(degrees)
    K = np.array([(0, -z, y), (z, 0, -x), (-y, x, 0)])
    R = np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * K @ K
    M = np.diag((side, 1., 1.))
    out = np.eye(4)
    out[:3, :3] = M @ R @ M
    return out if np.shape(Rx(0)) == (4, 4) else out[:3, :3]


def main():
    clay, to = sys.argv[1:3]
    a = shot.Puppet(clay)
    p, frames, short = a.p, [], 0.0
    pivot = np.array([0, .7, -.2])
    for x in shot.seconds():
        out_, turn, lift, shut = OUT(x), TURN(x), LIFT(x), lids(x)
        breath = .006 * math.sin(2 * math.pi * (x - 1.9) / 2.6) * smooth(x, 1.7, 2.1)
        whole = about(pivot, Rx(-PITCH(x)) @ Rz(ROLL(x)), (0, Y(x) + breath, 0))
        turns, shifts = {}, {}
        back = IN * (1 - out_)
        for i, n in enumerate(NECK):                              # the skin folds up like a sleeve: each joint goes back further than the one before
            shifts[n] = (0, 0, -back * (.10, .20, .26, .24)[i])
            turns[n] = Ry(-turn * .16) @ Rx(-lift * (.5, .3, 0, -.2)[i])
        push = PUSH * smooth(x, 2.08, 2.34)
        shifts["head"] = (0, -.10 * back / IN - .3 * push, -back * .20 + push)
        turns["head"] = Ry(-turn * .36) @ Rx(-lift * .35 + 6 * (1 - out_))
        for i in range(1, 13):
            turns[f"tail_{i:03d}"] = Rx(-1.6 * (1 - smooth(x, .5, 1.8))) @ Ry(5.5 * (1 - smooth(x, .6, 2.0)))
        for s, k in (("L", 1), ("R", -1)):
            for n, share in (("", 1), ("half_", .5)):
                turns[f"lid_up_{n}{s}"], turns[f"lid_low_{n}{s}"] = (about_eye(k, share * SHUT[w] * shut) for w in ("up", "low"))
            turns[f"eye_{s}"] = Ry(-k * 14 * smooth(x, 2.05, 2.15))
        shifts["collar"] = (0, -.02 * (1 - out_), -.20 * (1 - out_) + .03 * math.sin(math.pi * min(max((x - 1.5) / .55, 0), 1)))      # the folds are drawn in, and the head pushes them out a little
        out = a.pose(turns, shifts, whole)
        up = (Y(x) + DEEP) / DEEP
        fold = 1 - smooth(x, .34, 1.30)
        for s, k in (("L", 1), ("R", -1)):
            for names, far, pole in ((("upper_arm", "forearm", "forefoot", "f_toe"), (-.40, -.03, .36), (.9, -.05, .35)), (("thigh", "lower_leg", "hind_foot", "r_toe"), (.16, 0, -.06), (.9, .5, .7))):
                S, E, W, F = (p[f"{n}_{s}"] for n in names)
                fore = names[0] == "upper_arm"
                w = fold if fore else 1 - up                      # the forelegs lie before the opening like a bar before a door and go out to where they stand; the hind ones draw in
                foot = np.array([k * far[0] * w, far[1] * w + (.10 * math.sin(math.pi * w) ** 2 if fore else 0), far[2] * w])
                on = out[f"shoulder_{s}" if fore else f"pelvis_hip_{s}"]
                s0, R = at(on, S), on[:3, :3]
                e1, w1 = two_bones(s0, s0 + (E - S), s0 + (W - S), W + foot, np.array(pole) * [k, 1, 1])
                out[f"{names[0]}_{s}"] = put(S, onto(R @ (E - S), e1 - s0) @ R, s0)
                out[f"{names[1]}_{s}"] = put(E, onto(R @ (W - E), w1 - e1) @ R, e1)
                out[f"{names[2]}_{s}"] = out[f"{names[3]}_{s}"] = put(W, np.asarray(Ry(-k * 42 * w if fore else 0))[:3, :3], w1)
                short = max(short, float(np.linalg.norm(w1 - W - foot)))
        frames.append(out)
    t = shot.seconds()
    u = np.array([smooth(x, 0, 2.4) for x in t])[:, None]
    w = 45 * math.pi / 180
    film = shot.camera(np.c_[0 * u - math.sin(w) * 6.6, .62 + .25 * u, 0 * u + math.cos(w) * 6.6 + .55], np.c_[0 * u, .62 + .40 * u, 0 * u + .55], 36)
    names, B, head = shot.write(to, clay, frames, film, shot.camera((-8, 1.5, .2), (0, .8, .2), 34))
    print(len(B), "pictures; feet off their place by", round(short, 3), "m; most sudden", shot.jumps(names, B, head))
    q = np.load(to)
    for x in (0, .5, .8, 1.1, 1.4, 1.6, 1.8, 2.0, 2.4):
        part, tops = shot.above(q, shot.BEFORE + round(x * 60))
        print(f"{x:5.2f} s", tops[:3], [y for y in tops if y[1] in ("head", "eye_R", "forearm_R", "upper_arm_R")])


if __name__ == "__main__":
    main()
