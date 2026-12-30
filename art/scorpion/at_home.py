# SPDX-License-Identifier: MIT
"""The scorpion at home. It sleeps and gets up as it always did (lie, get_up); `bed_down` is its lie_down with a softer end. What it does at the trough and at the water is new. It eats and drinks as scorpions do: one claw after the other
dips in, takes something and holds it before the small jaws, which work on it. On the ground it lets its front down and laps with the jaws themselves.

  python3 art/scorpion/at_home.py [BARE.glb]        writes models/mounts/scorpion/scorpion-care-clips.glb and scorpion-care.footfalls.json"""
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import body as B, home, make, standing  # noqa: E402
from kit.gait import FPS, TAU  # noqa: E402
from kit.space import at, bump, smooth  # noqa: E402
from scorpion import clips as C  # noqa: E402

ROOT = HERE.parents[1]
_q = importlib.util.spec_from_file_location("croc_tame", HERE.parent / "croc/tame.py")
_m = importlib.util.module_from_spec(_q)
_q.loader.exec_module(_m)
joined = _m.joined
TIP = dict(l=(.406, 1.417, 3.368), r=(-.414, 1.419, 3.373))    # the tips of its claws at rest
JAWS = (.09, .80, 1.85)                                        # and of its jaws
TROUGH = 2.8                                                   # metres ahead: the trough's middle
BOW = dict(y=.08, pitch=6.0, head=-6.0)                         # it rises over the trough: its claws are half a metre thick
DIP, OVER = dict(up=-50, out=0, fold=0, lift=60), dict(up=-22, out=2, fold=8, lift=52)          # into the trough and over it, clear of its rim
FEED = (.07, 1.08, 2.24, 8)                                    # where a claw's tip is before the jaws, and how many degrees down it points
LOW = dict(y=-.30, head=-9.0)


class House:
    def __init__(self, rig, was):
        self.rig, self.was = rig, was
        b = rig.Trunk()
        standing.alive(rig, 8.0)(0.0, b)
        self.stand = {f: float(getattr(b, f)) for f in b.FIELDS if abs(getattr(b, f)) > 1e-6 and f != "breath"}
        self.feet = rig.animal["stand"]["feet"]
        self.bow = self.with_(BOW)
        self.at = {n: {s: self.arm(s, p) if isinstance(p, dict) else self.claw(s, p) for s in "lr"} for n, p in dict(over=OVER, dip=DIP, feed=FEED).items()}
        pitch = min(np.arange(-26, 0, .25), key=lambda p: abs(self.jaws(self.with_(LOW | {"pitch": p}))[1] - .03))
        self.low = self.with_(LOW | {"pitch": float(pitch)}) | {k: v for s in "lr" for k, v in self.arm(s, dict(up=10, out=20 + 4 * (s == "l"), fold=16, lift=2)).items()}
        self.ahead = dict(drink=TROUGH, eat_trough=TROUGH, drink_low=float(self.jaws(self.low)[2]))

    def with_(self, more):
        return {k: v for k, v in self.stand.items() if not k.startswith(("arm", "finger"))} | {k: self.stand.get(k, 0) + v for k, v in more.items()}

    @staticmethod
    def arm(s, way):
        return {k: v[0][1] for k, v in C.arm(s, {n: [(0, v)] for n, v in way.items()}).items()}

    def jaws(self, body):
        return at(B.pose_trunk(self.rig, self.rig.Trunk(**body))[0]["head"], JAWS)

    def claw(self, s, to):
        """The arm that brings its claw's tip there, as little out of its way as it can be."""
        side, names, lim = 1 if s == "l" else -1, ("up", "out", "fold", "lift"), np.array([55, 60, 75, 45.0])
        to, down = np.array(to[:3], float) * [side, 1, 1], math.sin(math.radians(to[3]))

        def miss(x):
            q = self.bow | self.arm(s, dict(zip(names, x)))
            M = B.pose_trunk(self.rig, self.rig.Trunk(**q))[0][f"claw_3_{s.upper()}"]
            return np.r_[(at(M, TIP[s]) - to) * 20, (M[1, 2] + down) * 6, x / lim * .5]
        x, damp = np.zeros(4), 1e-2
        e = miss(x)
        for _ in range(100):
            J = np.array([(miss(x + h) - e) / .05 for h in np.eye(4) * .05]).T
            y = x - np.linalg.solve(J.T @ J + damp * np.trace(J.T @ J) / 4 * np.eye(4), J.T @ e)
            g = miss(y)
            x, e, damp = (y, g, max(damp / 4, 1e-8)) if g @ g < e @ e else (x, e, damp * 5)
        assert np.abs(e[:3]).max() < .8, (s, to, e[:3] / 20)
        return self.arm(s, dict(zip(names, map(float, x))))

    def heads(self, name, part):
        eats, low = name == "eat_trough", name == "drink_low"
        T = {"": 10.0 if eats else 9.0, "_in": 2.0, "_out": 2.0}[part]
        there = self.low if low else self.bow | self.at["over"]["l"] | self.at["over"]["r"]

        def live(t, b, much):
            b.breath += 1.2 * math.sin(TAU * t / (T / 2 if not part else T))
            b.tail_yaw += (4 * math.sin(TAU * t / T) if not part else 0)
            if part:
                return
            b.rump_yaw += 3 * math.sin(TAU * t / T)
            b.head_yaw -= 2.5 * math.sin(TAU * t / T)
            b.tail_curl += 7 * bump(t, .62 * T, .64 * T, .645 * T, .67 * T) - 4 * bump(t, .65 * T, .67 * T, .675 * T, .72 * T)
            if low:
                b.pitch += .8 * math.sin(TAU * t / 1.5)
                b.finger_l += 9 * bump(t, 3.0, 3.3, 3.4, 3.8)
                b.finger_r += 9 * bump(t, 6.2, 6.5, 6.6, 7.0)
                return
            k = T / 10
            for s, a in (("l", 0.0), ("r", 5.0)):
                u = t / k - a
                dips, feeds = bump(u, .2, .95, 1.35, 2.0), bump(u, 1.8, 2.75, 3.9, 4.85)
                for q, w in (("dip", dips), ("feed", feeds)):
                    for f, v in self.at[q][s].items():
                        setattr(b, f, getattr(b, f) + (v - self.at["over"][s].get(f, 0)) * w)
                up = f"arm_{s}"                                                             # over the rim in a bow, not through it
                setattr(b, up, getattr(b, up) + 22 * bump(u, 1.75, 2.15, 2.3, 2.85) + 22 * bump(u, 3.85, 4.35, 4.5, 4.9))
                f = f"finger_{s}"
                setattr(b, f, getattr(b, f) + (17 if eats else 10) * bump(u, .3, .8, 1.0, 1.25) + 2.5 * feeds * math.sin(TAU * u / .5))
                b.head += 3.0 * feeds
                b.yaw += (2.0 if s == "l" else -2.0) * dips
        c = home.bows(self.rig, name, part, there, self.stand, self.feet, T, live, dict(l1=.10, r1=-.05), moments=[dict(kind="exhale", at=round(T * .8, 2), strength=.25)], step=.09)
        if part:
            loop = self.heads(name, "").frames[0]
            c = joined(self.rig, c, *((self.was, loop) if part == "_in" else (loop, self.was)), over=1.0)
        if not part:
            quick = C.chews(T, int(T * 1.8), 1.5)
            if not low:
                k = T / 10
                busy = lambda t: max(bump(t / k - a, 2.4, 2.8, 4.2, 4.7) for a in (0.0, 5.0))
                calm, way = C.chews(T, 4, .35), quick
                quick = lambda t: tuple(p + (q - p) * busy(t) for p, q in zip(calm(t), way(t)))
            C.jaws(self.rig, c.frames, quick)
        else:
            C.jaws(self.rig, c.frames, C.chews(T, 3, .4))
        return c

    def lies_down(self, over=.55):
        """lie_down as it is, but over its last half second the claws settle into the first picture of `lie`: there they were 11 cm (left) and 6 cm (right) off, and jumped."""
        from kit.follow import blend_moves
        c, to = C.lie_down(self.rig), C.lie(self.rig).frames[0]
        last = len(c.frames) - 1
        for i, f in enumerate(c.frames):
            if w := smooth(i / FPS, last / FPS - over, last / FPS):
                f.update({j: blend_moves(M, to[j], w) for j, M in f.items()})
        return c

    def clips(self):
        return dict(bed_down=self.lies_down) | {n + p: (lambda n=n, p=p: self.heads(n, p)) for n in self.ahead for p in ("_in", "", "_out")}


def one(a):
    name, was = a
    c = House(make.rig_of("scorpion"), was).clips()[name]()
    c.name, c.gait, c.lies = name, None, None
    return c


def build(model=None, names=None, jobs=5):
    from concurrent.futures import ProcessPoolExecutor
    rig = make.rig_of("scorpion")
    was = C.idle(rig).frames[0]
    h = House(rig, was)
    names = names or list(h.clips())
    with ProcessPoolExecutor(jobs) as ex:
        return rig, h, dict(zip(names, ex.map(one, [(n, was) for n in names])))


if __name__ == "__main__":
    rig, h, built = build()
    print("the trough's middle, and the water at its feet, ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write("scorpion", rig, built, ROOT / "models/mounts/scorpion/scorpion-care-clips.glb", "art/scorpion/at_home.py")
