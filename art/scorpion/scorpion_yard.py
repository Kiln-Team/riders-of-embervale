# SPDX-License-Identifier: MIT
"""The scorpion by day in the yard: it greets from a distance, claws up, open, and clicks them, one, the other, one; and it cleans a claw at its mouth.

  python3 art/scorpion/scorpion_yard.py [BARE.glb]        writes models/mounts/scorpion/scorpion-yard-clips.glb and scorpion-yard.footfalls.json"""
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import home, make, yards  # noqa: E402
from kit.act import Act  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.follow import Style, blend_moves  # noqa: E402
from kit.gait import FPS, TAU  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from kit.yards import mixed, through  # noqa: E402

_q = importlib.util.spec_from_file_location("scorpion_at_home", HERE / "at_home.py")
A = importlib.util.module_from_spec(_q)
_q.loader.exec_module(A)
C = A.C
ROOT = HERE.parents[1]
CLICKS = dict(l=(1.45, 2.95, 3.25), r=(2.15, 3.70))             # seconds at which each claw shuts
STROKES = (1.45, 2.35, 3.25, 4.15)                              # seconds at which it draws the claw through its jaws anew


def snaps(t, times, wide):
    """Degrees a claw is open: it opens slowly, shuts at once and springs back a little."""
    out = 0.0
    for a in times:
        out = max(out, wide * bump(t, a - .55, a - .12, a - .07, a)) if t < a else out - 5 * bump(t, a, a + .03, a + .05, a + .16) + 6 * bump(t, a + .08, a + .18, a + .22, a + .42)
    return out


class Yard:
    def __init__(self, h):
        self.h, self.rig = h, h.rig

    def made(self, name, T, table, feet, live, steps, moments, way):
        a = Act(self.rig, T, table, feet, live, soft=.05, clear=True)
        c = A.joined(self.rig, act_clip(self.rig, name, a, False, Style(), steps=steps, moments=moments), self.h.was, self.h.was, .8)
        C.jaws(self.rig, c.frames, way)
        for i, f in enumerate(c.frames):                                                  # and all of it from the first picture of idle and into it
            t = i / FPS
            if w := max(1 - smooth(t, 0, .45), smooth(t, T - .55, T)):
                f.update({j: blend_moves(M, self.h.was[j], w) for j, M in f.items()})
        return c

    def feet(self, *walk):
        feet, steps = {k: {"z": [(0, v)]} for k, v in self.h.feet.items()}, []
        for k, a, b, go in walk:
            yards.Yard.step(feet, k, a, b, self.h.feet[k] + go, high=.11, tip=0)
            steps.append((k, b, .15))
        return feet, sorted(steps, key=lambda q: q[1])

    # -- with another one
    def greet(self, T=5.6):
        """Its front rises, the claws go up and apart, never as high as one another; they click, and the tail sways behind them the other way than the body."""
        h, st = self.h, self.h.stand
        up = h.with_(dict(y=.05, pitch=-4.0, head=-2.0, rump=3.0)) | h.arm("l", dict(up=34, out=20, fold=-4, lift=10)) | h.arm("r", dict(up=18, out=14, fold=2, lift=5))
        turn = h.with_(dict(y=.06, pitch=-5.0, head=-1.0, rump=4.0)) | h.arm("l", dict(up=17, out=13, fold=3, lift=4)) | h.arm("r", dict(up=36, out=22, fold=-5, lift=11))
        table = through((0, st), (.25, mixed(st, up, -.05)), (.95, up), (1.55, mixed(up, turn, .2)), (2.05, turn), (2.50, mixed(turn, up, .3)), (3.05, up), (3.60, mixed(up, turn, .75)), (3.95, mixed(up, turn, .6)), (4.95, mixed(turn, st, .98)), (T, st))
        feet, steps = self.feet(("l1", .30, .60, .14), ("r2", .55, .85, .10), ("r1", 1.75, 2.02, .13), ("l1", 3.95, 4.25, 0), ("r2", 4.20, 4.50, 0), ("r1", 4.45, 4.75, 0))

        def live(t, b):
            w = bump(t, .4, 1.1, 3.9, 5.0)
            s = math.sin(TAU * (t - .5) / 2.3)
            b.breath += 1.1 * math.sin(TAU * t / 2.8)
            b.tail_yaw += 11 * w * s
            b.tail_roll += 7 * w * math.sin(TAU * (t - .75) / 2.3)
            b.tail_curl += 6 * w * math.sin(TAU * (t - .3) / 1.15)
            b.rump_yaw -= 3.5 * w * s
            b.yaw += 2.0 * w * s
            b.finger_l += snaps(t, CLICKS["l"], 34)
            b.finger_r += snaps(t, CLICKS["r"], 37)
            for side, times in CLICKS.items():                                              # the arm gives a little as the claw shuts
                k = f"arm_{side}"
                setattr(b, k, getattr(b, k) - 2.2 * sum(bump(t, a - .02, a + .05, a + .07, a + .30) for a in times))
        busy, calm = C.chews(T, 10, 1.3), C.chews(T, 3, .4)
        way = lambda t: tuple(p + (q - p) * bump(t, .4, 1.0, 3.8, 4.8) for p, q in zip(calm(t), busy(t)))
        return self.made("greet", T, table, feet, live, steps, [dict(kind="hit", at=a, strength=.2) for a in sorted(CLICKS["l"] + CLICKS["r"])], way)

    # -- by itself
    def clean(self, T=7.2):
        """The right claw comes in beside the jaws and goes along them four times, from its tip to its root and across; they work on it. Then it opens and shuts it once in the air."""
        h, st = self.h, self.h.stand
        body = h.bow | h.arm("l", dict(up=-5, out=9, fold=4, lift=-2))
        feed = h.at["feed"]["r"]                                                          # where it holds what it eats
        draws = lambda *q: body | {k: feed.get(k, 0) + v for k, v in {**dict.fromkeys(feed, 0), **h.arm("r", dict(zip(("fold", "out", "up", "lift"), q)))}.items()}
        claw = [draws(-11, 9, -8, 4), draws(-11, 12, 12, -8), draws(-19, -5, 12, 6), draws(-19, -5, 2, -8)]                # past the jaws, without a place where one is in the other
        off = draws(-26, 10, 4, 0)
        shows = body | h.arm("r", dict(up=12, out=9, fold=4, lift=8))
        keys = [(0, st), (.20, st), (.85, mixed(st, off, .80)), (1.15, off)]
        for i, a in enumerate(STROKES):
            p, q = (claw[0], claw[1]) if i % 2 == 0 else (claw[2], claw[3])
            keys += [(a, p), (a + .56, q)] + [(a + .74, off)] * (i < 3)
        keys += [(5.10, mixed(claw[3], shows, .45)), (5.55, shows), (5.95, shows), (6.75, mixed(shows, st, .98)), (T, st)]
        feet, steps = self.feet(("l3", 1.9, 2.2, -.09), ("r4", 3.7, 4.0, .08), ("l3", 5.3, 5.6, 0), ("r4", 6.0, 6.3, 0))

        def live(t, b):
            w = bump(t, .6, 1.3, 4.8, 5.6)
            b.breath += 1.1 * math.sin(TAU * t / 3.6)
            b.tail_yaw += 5 * bump(t, .5, 1.5, 5.5, 6.8) * math.sin(TAU * t / 3.1)
            b.tail_curl += 6 * bump(t, 2.7, 2.8, 2.84, 3.0) - 4 * bump(t, 2.9, 3.0, 3.04, 3.3)
            b.rump_yaw += 2.5 * w * math.sin(TAU * t / 3.6)
            b.head += .7 * w * math.sin(TAU * t / .45)
            b.head_yaw += 1.0 * w * math.sin(TAU * t / 1.8)
            b.finger_r += 7 * w + 2 * w * math.sin(TAU * t / .9) + snaps(t, (5.90,), 22)
            b.finger_l += 8 * bump(t, 2.2, 2.9, 3.1, 3.5)
        busy, calm = C.chews(T, 15, 1.6), C.chews(T, 3, .4)
        way = lambda t: tuple(p + (q - p) * bump(t, 1.0, 1.4, 4.6, 5.2) for p, q in zip(calm(t), busy(t)))
        return self.made("clean", T, through(*keys), feet, live, steps, [dict(kind="exhale", at=1.6, strength=.25), dict(kind="hit", at=5.90, strength=.2)], way)

    def clips(self):
        return dict(greet=self.greet, clean=self.clean)


def one(a):
    rig = make.rig_of("scorpion")
    c = Yard(A.House(rig, C.idle(rig).frames[0])).clips()[a[1]]()
    c.name, c.gait, c.lies = a[1], None, None
    return c


NAMES = "greet", "clean"

if __name__ == "__main__":
    to = ROOT / "models/mounts/scorpion"
    model = sys.argv[1] if len(sys.argv) > 1 else str(to / "scorpion_bare.glb")
    home.write("scorpion", make.rig_of("scorpion"), yards.build(one, NAMES, model, "scorpion"), to / "scorpion-yard-clips.glb", "art/scorpion/scorpion_yard.py")
