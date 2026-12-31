# SPDX-License-Identifier: MIT
"""How it dies: the forelegs give way, the wings still reach for hold, the breast goes down and it rolls over onto its left side; the neck sinks last and lays the cheek on the ground. The left wing lies
spread on the ground behind its back, the right one falls over its flank."""
import json

import numpy as np

import up
from kit import act, body, follow
from kit.clip import Clip
from kit.gait import FPS
from kit.space import bump, smooth as S
from pegasus import ground, gwing
import talons
from up import SHUT, hold, home, wings

D, T = dict, 3.4
FALLS, HEAD = 1.16, 1.72                                                    # the trunk is down; the head is down
END = D(roll=-86., loin_roll=-2.5, pitch=5., loin=8., chest=-10., chest_yaw=12., neck=-48., head=14., neck_yaw=26., head_yaw=-25., head_roll=21.)


class Death(up.Crash):
    """A crash that comes from standing: the trunk and the head rest on what of them is lowest."""

    def __init__(self, rig, trunk, foot, extra, rows):
        super().__init__(rig, trunk, foot, extra, lambda t: 0., rows)
        self.seconds = T
        self.skull = {j: np.array(P) for j, P in json.loads(up.UNDER.read_text())["head"].items()}

    def body(self, t):
        if t not in self.kept:
            b = super().body(t)
            for _ in range(6):                                              # the head is turned up out of the ground, whichever way that is for a neck that lies on its side
                out = body.pose_trunk(self.rig, b)[0]
                more = .008 * float(np.log1p(np.exp(min((.004 - self.lowest(out, self.skull)) / .008, 500.))))
                up_, side = out["neck_001"][1, 1], out["neck_001"][1, 0]
                b.neck, b.neck_yaw = b.neck + 50. * more * up_, b.neck_yaw + 50. * more * side
            self.kept[t] = b
        return super().body(t)

    def channel(self, k, t):
        """What lifts a leg out of the ground lifts it in the world, however the trunk lies."""
        more, self.more = self.more, None
        h = super().channel(k, t)
        self.more = more
        if more:
            for f, w in zip(("fx", "fy", "fz"), body.pose_trunk(self.rig, self.body(t))[0][{"f": "spine_006", "h": "pelvis"}[k[1]]][1, :3]):
                h[f] += more[k] * w
        return h


def hung(leg, angle, long, x=0., curl=0.):
    """A leg in the air: its angle from straight down, + ahead, and its length, 1 being all of it."""
    F = leg.S + long * leg.reach * np.array([0, -np.cos(np.radians(angle)), np.sin(np.radians(angle))]) - leg.F
    return D(fx=x * leg.side, fy=float(F[1]), fz=float(F[2]), curl=curl)


def folds(rig, k, on, off, *rows):
    """A leg that gives way where it stands, `on` to `off`, and then hangs and lies as the rows have it: (time, `hung`)."""
    c = D(z=[(0, home(rig, k))], free=[(on, 0), (off, 1)], load=[(0, 0), (.2, .5), (on, 1.4), (off, 0)])
    for t, h in rows:
        for f, v in hung(rig.legs[k], **h).items():
            c.setdefault(f, []).append((t, v))
    return c


def death(rig):
    st, e = rig.animal["stand"]["body"], END
    k = lambda f, *keys: [(0, st.get(f, 0.)), *keys, (T, e.get(f, 0.))]
    trunk = D(y=[(0, st["y"]), (.12, .0), (.42, -.24), (.70, -.50), (.92, -.80), (1.10, -1.4), (T, -1.4)], x=[(0, 0), (.5, .02), (1.22, -.22), (T, -.24)], z=[(0, 0), (.5, .03), (1.2, .08), (T, .08)],
              pitch=k("pitch", (.12, 3), (.46, -8), (.80, -6), (FALLS, 3), (1.4, 5)), roll=k("roll", (.12, 2), (.46, 3), (.76, -12), (1.0, -46), (FALLS + .04, -88), (1.32, -82), (1.46, -86.5), (1.6, -86)),
              loin=k("loin", (.12, 2), (.60, 15), (1.1, 17), (1.4, 7)), loin_roll=k("loin_roll", (.6, 4), (1.0, 12), (1.3, -8), (1.5, -1)), loin_yaw=[(0, 0), (.8, 5), (1.3, -6), (T, -3)],
              chest=k("chest", (.14, 4), (.55, -6), (1.2, -6), (1.5, -10)), chest_yaw=k("chest_yaw", (.6, -4), (1.2, 4), (1.6, 12)), neck=k("neck", (.14, 16), (.45, 0), (.80, 10), (1.10, 6), (1.36, -20), (HEAD, -46)),
              head=k("head", (.12, 14), (.5, -6), (.9, 8), (1.2, -4), (1.5, 12)), neck_yaw=k("neck_yaw", (.45, -10), (.80, -16), (1.12, -34), (1.30, -30), (HEAD - .06, 30), (HEAD + .08, 17), (HEAD + .20, 27)),
              head_yaw=k("head_yaw", (.5, -10), (1.0, -12), (1.3, -26), (HEAD, -18), (HEAD + .1, -28)), head_roll=k("head_roll", (.5, 4), (1.0, 12), (1.3, 26), (HEAD, 20)),
              jaw=[(0, 0), (.16, 16), (.7, 5), (1.2, 12), (HEAD, 9), (HEAD + .12, 5), (2.2, 9), (T, 8)], tail=[(0, st["tail"]), (.2, 16), (.9, 6), (1.5, -4), (T, -6)], tail_curl=[(0, st["tail_curl"]), (.5, -24), (1.3, 20), (2.0, 44), (T, 44)], tail_yaw=[(0, 0), (.5, 12), (1.0, -14), (1.45, 10), (1.8, 4), (T, 5)])

    def extra(t, b):
        up.ears(b, t, 26 * S(t, .1, .5))
        b.breath += 1.4 * np.sin(2 * np.pi * (t - 1.95)) * bump(t, 1.95, 2.15, 2.5, 2.95)

    fore, hind = D(angle=20, long=.46, curl=40), D(angle=6, long=.46, curl=20)
    foot = D(lf=folds(rig, "lf", .80, 1.12, (0, fore), (1.0, fore), (1.36, D(angle=44, long=.80, curl=44, x=-.06)), (T, D(angle=40, long=.80, curl=46, x=-.06))),
             rf=folds(rig, "rf", .84, 1.16, (0, fore), (1.02, fore), (1.42, D(angle=18, long=.76, curl=40, x=-.30)), (T, D(angle=20, long=.76, curl=46, x=-.30))),
             lh=folds(rig, "lh", .88, 1.20, (0, hind), (1.04, hind), (1.42, D(angle=-20, long=.84, curl=30, x=-.06)), (T, D(angle=-24, long=.84, curl=34, x=-.06))),
             rh=folds(rig, "rh", .92, 1.24, (0, hind), (1.06, hind), (1.48, D(angle=2, long=.78, curl=26, x=-.30)), (T, D(angle=-2, long=.78, curl=32, x=-.30))))
    left = {0: SHUT, .20: wings(fold=.62, raise_=14., sweep=-5., thumb=6.), .56: wings(fold=.22, raise_=34., sweep=-8., twist=4., bend=6., thumb=10.), .84: wings(fold=.14, raise_=52., sweep=-6., bend=4.), 1.06: wings(fold=.14, raise_=78., bend=4.),
            1.22: wings(fold=.18, raise_=88., bend=2.), 1.46: wings(fold=.22, raise_=82., bend=0.), T: wings(fold=.24, raise_=82., bend=0.)}
    right = {0: SHUT, .24: wings(fold=.70, raise_=11., sweep=-4., thumb=6.), .60: wings(fold=.44, raise_=26., sweep=-6., bend=6., thumb=8.), 1.0: wings(fold=.40, raise_=30., bend=6.), 1.36: wings(fold=.50, raise_=4., bend=8.), 1.66: wings(fold=.60, raise_=-66., sweep=4., bend=4., hand_up=-6.),
             1.84: wings(fold=.63, raise_=-59., sweep=5., bend=-4., hand_up=-8.), 2.1: wings(fold=.64, raise_=-63., sweep=6., bend=-4., hand_up=-8.), T: wings(fold=.64, raise_=-63., sweep=6., bend=-4., hand_up=-8.)}
    grip = lambda on: hold([(0, D(stand=1)), (on, D(stand=1)), (on + .3, D(loose=.8, stand=.2)), (HEAD, D(loose=1)), (T, D(loose=.7, fist=.3))])
    c = Death(rig, trunk, foot, extra, (left, right)).clip("death", 0.0, D(lf=grip(.80), rf=grip(.84)))
    c.moments = [D(kind="grunt", at=.05, strength=.9), D(kind="bodyfall", at=FALLS, strength=1.0), D(kind="headfall", at=HEAD, strength=.5), D(kind="exhale", at=2.3, strength=.8)]
    return c
