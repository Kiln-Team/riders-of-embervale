# SPDX-License-Identifier: MIT
"""The salamander by day in the yard: it greets another low one snout to snout, tilts its head at it and strokes its cheek along there; and it takes the sun, flat as a leaf, its toes spread and its eyes half shut.

  nice -n 19 python3 art/salamander/yard.py [--only a,b] [--out DIR]     writes salamander-yard-clips.glb and salamander-yard.footfalls.json

Names and lengths as the crocodile's (croc_yard.py), so the two can lie in the sun together."""
import argparse
import functools
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import home, yards  # noqa: E402
from kit.act import Act  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from kit.yards import brings, mixed, through  # noqa: E402
from salamander import at_home as A, clips as own  # noqa: E402

LOW = 1.02                                                      # metres: where the low ones touch (croc_yard.py)
NOSE, CHEEK = (-.24, .80, 2.37), (-.43, .79, 2.00)              # points of its skin: the right side of its snout in front, and further back
MEETS, BESIDE = 2.78, .02                                       # metres ahead of its place and to its left: where they touch
STEP = dict(rf=.24, lf=.18, lh=.18)                             # metres each foot goes ahead as it greets

SPREAD = {"lf": (.22, .20, 26), "rf": (.10, .24, 34), "lh": (-.10, .20, 20), "rh": (-.26, .16, 40)}          # everything out to the sun
FLAT = {"lf": -52, "rf": -48, "lh": -56, "rh": -54}
SUN = dict(y=-.328, chest=2.0, loin=-1.0, neck=1.0, head=7.0, tail=4.0, tail_yaw=-34.0, loin_yaw=-5.0, chest_yaw=4.0, neck_yaw=-4.0, head_yaw=-5.0)


class Yard:
    def __init__(self, h):
        self.h, self.rig = h, h.rig

    # -- with another one
    def greet(self, T=7.0):
        """It comes up a step, stretches its neck and touches; tilts its head to the one side and the other, as it looks at whoever it doesn't know; then strokes its cheek along the other's twice, and goes back."""
        h, rig, st = self.h, self.rig, self.h.stand
        lifted = home.lips(rig, dict(hip=.80, shoulder=.98, loin=1, chest=5, look=-2), A.MOUTH, LOW)[0]
        spot, by = [BESIDE, LOW, MEETS], ("z", "neck", "neck_yaw")
        put = lambda tip, dx=0.0, dy=0.0, dz=0.0, **more: brings(rig, lifted | more, tip, [spot[0] + dx, spot[1] + dy, spot[2] + dz], by)
        mid = [a + (b - a) * .6 for a, b in zip(NOSE, CHEEK)]
        near = put(NOSE, .16, -.02, -.16, head_yaw=2.0)
        touch = put(NOSE, head_yaw=-3.0, head_roll=-2.0)
        tilt = put(NOSE, .15, .02, -.13, head_yaw=2.0, head_roll=13.0)
        other = put(NOSE, .15, .03, -.12, head_yaw=-1.0, head_roll=-12.0)
        stroke = put(mid, .0, .02, head_yaw=-10.0, head_roll=-8.0, chest_yaw=-3.0)
        back = put(NOSE, .02, -.01, head_yaw=-5.0, head_roll=3.0)
        again = put(mid, .0, .05, head_yaw=-11.0, head_roll=-11.0, chest_yaw=-4.0)
        off = put(NOSE, .18, -.02, -.28, head_yaw=-1.0)
        table = through((0, st), (.30, mixed(st, near, .10)), (1.25, near), (1.60, touch), (1.85, touch), (2.25, tilt), (2.55, tilt), (2.95, other), (3.20, other), (3.65, touch), (4.15, stroke), (4.55, back), (5.05, again), (5.70, off), (6.55, mixed(off, st, .97)), (T, st))
        feet, steps = {k: {"z": [(0, v)]} for k, v in h.feet.items()}, []
        for k, a, b, go in (("rf", .35, .70, STEP["rf"]), ("lh", .62, .98, STEP["lh"]), ("lf", .92, 1.28, STEP["lf"]), ("lf", 5.25, 5.62, 0), ("lh", 5.52, 5.88, 0), ("rf", 5.84, 6.20, 0)):
            yards.Yard.step(feet, k, a, b, h.feet[k] + go, high=.09, tip=14)
            steps.append((k, b, .2))

        def live(t, b):
            b.turns = dict(b.turns)
            b.breath += 1.0 * math.sin(TAU * t / 3.5)
            w = bump(t, .3, 1.0, 5.2, 6.5)
            for i in range(1, 17):                                                         # slow waves run down its tail
                b.turns[f"tail_{i:03d}"] = b.turns.get(f"tail_{i:03d}", 0.0) + 2.8 * w * math.sin(TAU * (t / 2.0 - i / 14))
            creep = bump(t, .3, .6, 1.0, 1.4) + bump(t, 5.2, 5.5, 5.9, 6.3)
            b.loin_yaw += 4.5 * creep * math.sin(TAU * t / 1.1)
            b.chest_yaw -= 3.5 * creep * math.sin(TAU * t / 1.1)
            own.LIDS.shut(b, *((max(A.gulp(t, (.55, 2.62)), .9 * bump(t, 3.85, 4.1, 5.0, 5.4)),) * 2))              # it shuts its eyes while it strokes
        made = lambda: act_clip(rig, "greet", Act(rig, T, table, feet, live, soft=.05, clear=True), False, Style(), steps=steps,
                                moments=[dict(kind="exhale", at=1.7, strength=.35), dict(kind="grunt", at=2.9, strength=.15), dict(kind="exhale", at=4.2, strength=.35)])
        return A.meets(rig, A.joined(rig, own.over_all(rig, "greet", made), h.was, h.was, .8), h.was, h.was, .2)

    # -- in the sun
    @functools.cache
    def bask(self, T=12.0):
        def live(t, b):
            b.breath += 1.1 * math.sin(TAU * 3 * t / T)
            b.y += .006 * math.sin(TAU * 3 * t / T)
            b.neck += 3.0 * bump(t, 6.6, 7.6, 9.4, 10.6)                                   # it holds its throat to the sun as well
            b.head += 4.0 * bump(t, 6.6, 7.6, 9.4, 10.6)
            b.head_yaw += 2.5 * math.sin(TAU * t / T)
            b.turns = {f"tail_{i:03d}": 2.6 * math.exp(-.5 * ((t - 3.6 - .10 * (i - 9)) / .45) ** 2) - 2.2 * math.exp(-.5 * ((t - 4.8 - .10 * (i - 9)) / .5) ** 2) for i in range(9, 17)}
        lids = lambda t: tuple(max(half, A.gulp(t, (2.6,)), .95 * smooth(t, 7.2, 7.9) * (1 - smooth(t, 9.6, 10.2))) for half in (.46, .38))
        return self.h.lies("bask", T, [(0, SUN), (T, SUN)], own.lies(SPREAD), {k: [(0, v)] for k, v in FLAT.items()}, True, extra=live, lids=lids, moments=[dict(kind="exhale", at=3.0, strength=.3), dict(kind="exhale", at=9.0, strength=.3)])

    def opens(self, T=3.0, back=False):
        """From lying awake (bed_rest) into the sun, leg by leg, or back."""
        a, b = (SUN, A.AWAKE) if back else (A.AWAKE, SUN)
        fa, fb, ea, eb = (SPREAD, A.HANDS, FLAT, A.BENT) if back else (A.HANDS, SPREAD, A.BENT, FLAT)
        r, s = self.h.rest().frames[0], self.bask().frames[0]
        q = T / 3.0
        when = {k: (x * q, y * q) for k, (x, y) in {"rf": (.30, .72), "lh": (.80, 1.20), "lf": (1.25, 1.68), "rh": (1.72, 2.12)}.items()}
        half = (lambda t: 1 - smooth(t, .2, .8)) if back else (lambda t: smooth(t, 1.6, 2.7))
        up = {"y": a["y"] + .035}
        poses = [(0, a), (.25 * q, {**a, **up}), (1.3 * q, mixed(a, b, .5, y=-.285)), (2.2 * q, mixed(a, b, .95, y=-.300)), (2.65 * q, b), (T, b)]
        return self.h.lies("bask_out" if back else "bask_in", T, poses, own.goes(fa, fb, when), {k: [(0, ea[k]), (.3 * q, ea[k]), (2.3 * q, eb[k]), (T, eb[k])] for k in ea}, first=s if back else r, last=r if back else s,
                           lids=lambda t: tuple(max(v * half(t), A.gulp(t, (1.0 * q,))) for v in (.46, .38)), table=dict(roll=[(0, 0), (.5 * q, 1.6), (1.0 * q, -1.4), (1.5 * q, 1.4), (1.95 * q, -1.2), (2.5 * q, 0), (T, 0)]),
                           moments=[dict(kind="exhale", at=.5 if back else 2.4, strength=.45)])

    def clips(self):
        return dict(greet=self.greet, bask_in=self.opens, bask=self.bask, bask_out=lambda: self.opens(2.4, True))


def one(name):
    c = Yard(A.house()).clips()[name]()
    c.name, c.gait = name, None
    return c


NAMES = "greet", "bask_in", "bask", "bask_out"

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--only")
    ap.add_argument("--out", type=Path, default=A.ROOT / "packs/heights" / "models/mounts" / A.KEY)
    a = ap.parse_args()
    home.write(A.KEY, A.house().rig, A.built(one, a.only.split(",") if a.only else NAMES, 4), a.out / f"{A.KEY}-yard-clips.glb", "art/salamander/yard.py")
