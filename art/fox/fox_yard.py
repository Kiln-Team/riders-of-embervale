# SPDX-License-Identifier: MIT
"""The fox by day in the yard: it greets, small and wagging; asks another one to play and pounces on what isn't there; scratches itself behind the ear with a hind foot; stretches.

  python3 art/fox/fox_yard.py [BARE.glb]        writes models/mounts/fox/fox-yard-clips.glb and fox-yard.footfalls.json"""
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
_q = importlib.util.spec_from_file_location("fox_home", HERE / "at_home.py")
A = importlib.util.module_from_spec(_q)
_q.loader.exec_module(A)
from kit import clips, home, make, yards  # noqa: E402
from kit.clip import flick  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from kit.yards import FORE, HIND, TAU, B, aims, at, mixed, through  # noqa: E402

ROOT = HERE.parents[1]
NOSE, CHEEK = (-.05, 1.58, 2.10), (-.20, 1.72, 1.66)
MEETS = 2.24


class Fox(yards.Yard):
    def play_bow(self, T=3.6):
        """Down goes the forehand with a slap of both paws, the rump stays up and the brush goes; a look to one side and the other, one more slap: come on! Up again."""
        st, H, z = self.st, self.h.stood, self.h.feet
        h, s, k = H["hip"], H["shoulder"], H["head"]
        up = self.at(hip=h - .05, shoulder=s + .10, loin=3, chest=2, head=k + .08, look=4, z=-.08)
        bow = self.at(hip=h + .03, shoulder=.86, loin=-7, chest=9, head=1.42, look=12, z=-.22)
        bounce = self.at(hip=h + .02, shoulder=1.0, loin=-5, chest=7, head=1.56, look=10, z=-.20)
        table = through((0, st), (.14, self.at(hip=h - .04, shoulder=s - .08, loin=3, chest=0, head=k - .08, look=0, z=-.03)), (.34, up), (.62, bow), (.80, mixed(bow, bounce, .25)), (1.35, bow), (1.62, bounce), (1.86, bow), (2.50, bow), (2.95, mixed(bow, st, .62)), (3.30, st), (T, st),
                        tail=[(0, st["tail"]), (.6, 26), (2.4, 24), (3.2, st["tail"]), (T, st["tail"])], jaw=[(0, 0), (.5, 0), (.75, 11), (2.3, 9), (2.7, 0), (T, 0)])
        feet = self.feet()
        self.step(feet, "lf", .20, .56, z["lf"] + .58, .06, .20, 24)
        self.step(feet, "rf", .24, .62, z["rf"] + .70, -.06, .22, 24)
        self.step(feet, "lf", 1.46, 1.78, z["lf"] + .64, .08, .15, 24)
        self.step(feet, "rf", 1.50, 1.85, z["rf"] + .66, -.05, .16, 24)
        self.step(feet, "rf", 2.48, 2.82, z["rf"], 0, .10)
        self.step(feet, "lf", 2.76, 3.10, z["lf"], 0, .10)

        def live(t, b):
            w = bump(t, .45, .75, 2.4, 2.9)
            a = TAU * 2.6 * t
            b.tail_yaw += 30 * w * math.sin(a)
            b.tail_curl_yaw += 26 * w * math.sin(a - .9)
            b.loin_yaw += 6 * w * math.sin(a - .2)
            b.loin_roll += 3 * w * math.sin(a - .5)
            look = bump(t, .75, .95, 1.35, 1.5) - bump(t, 1.90, 2.08, 2.40, 2.6)
            b.head_roll += 13 * look
            b.head_yaw += 7 * look
            b.neck_yaw += 5 * look
            b.breath += 1.0 * math.sin(TAU * t / .62)
            self.ears(b, -14 * w, -14 * w, 5 * w, 5 * w)
        return self.clip("play_bow", T, table, feet, live, soft=.03, steps=[("lf", .56, .5), ("rf", .62, .5), ("lf", 1.78, .4), ("rf", 1.85, .4), ("rf", 2.82, .2), ("lf", 3.10, .2)], moments=[dict(kind="exhale", at=.62, strength=.4), dict(kind="exhale", at=1.86, strength=.4)])

    def play_pounce(self, T=4.4):
        """It hears something in the grass, gathers itself, goes up with all four and comes down on it with both fore paws, nose between them; looks what it has got; steps back."""
        st, H, z = self.st, self.h.stood, self.h.feet
        h, s, k = H["hip"], H["shoulder"], H["head"]
        hear = self.at(hip=h, shoulder=s, loin=2, chest=0, head=k + .02, look=-10, z=.0)
        low = self.at(hip=h - .36, shoulder=s - .22, loin=22, chest=-4, head=k - .26, look=-10, z=-.12)
        off, down, back = .98, 1.56, 2.72                                                         # seconds: off the ground, on the fore paws, begins to step back
        go = .52
        lift = self.at(hip=h + .02, shoulder=s + .22, loin=0, chest=3, head=k + .30, look=-6, z=.10)
        top = self.at(hip=h, shoulder=s, loin=26, chest=-16, head=k - .10, look=-34, z=.32)
        top["y"] += .50
        hit = self.at(hip=h + .34, shoulder=s - .34, loin=16, chest=-14, head=1.05, look=-46, z=go + .02)
        pins = self.at(hip=h - .12, shoulder=s - .46, loin=22, chest=-8, head=.99, look=-40, z=go - .02)
        peers = pins | dict(head_roll=16, head_yaw=9)
        table = through((0, st), (.34, hear | dict(head_roll=9)), (.72, low), (.88, low | dict(y=low["y"] - .03)), (off, mixed(low, lift, .8)), (off + .10, mixed(lift, top, .40)), ((off + down) / 2 + .03, top), (down, hit), (down + .22, pins), (2.12, peers), (2.46, pins | dict(head_roll=-10, head_yaw=-7)),
                        (back, pins), (3.35, mixed(pins, st, .62)), (3.95, st), (T, st),
                        tail=[(0, st["tail"]), (.45, 14), (.72, 52), (.95, 48), (1.25, 10), (1.6, 46), (2.0, 50), (2.8, 30), (3.8, st["tail"]), (T, st["tail"])])
        feet = self.feet()
        for i, q in enumerate(FORE):
            a, b, o = off - .10 + .03 * i, down + .015 * i, z[q]
            feet[q] |= {"z": [(0, o), (a, o), (a + .22, .42), (b, go + .36)], "y": [(0, 0), (a, 0), (a + .20, .62), (a + .38, .72), (b - .10, .30), (b, 0)], "pitch": [(0, 0), (a, 0), (a + .16, 62), (a + .36, 58), (b - .08, 14), (b, 0)], "x": [(0, 0), (a, 0), (b, -.05 * self.rig.legs[q].side)]}
        for i, q in enumerate(HIND):
            a, b, o = off + .06 + .025 * i, down + .16 + .06 * i, z[q]
            feet[q] |= {"z": [(0, o), (.40 + .16 * i, o), (.58 + .16 * i, .24 - .06 * i), (a, .24 - .06 * i), (a + .22, .02), (b, go + .16 - .12 * i)], "y": [(0, 0), (.40 + .16 * i, 0), (.49 + .16 * i, .05), (.58 + .16 * i, 0), (a, 0), (a + .20, .42), (a + .36, .60), (b - .12, .30), (b, 0)],
                        "pitch": [(0, 0), (a - .10, 0), (a, 24), (a + .20, 52), (a + .40, 30), (b, 0)], "x": [(0, 0)]}
        for q, a in (("rh", back), ("lf", back + .14), ("lh", back + .36), ("rf", back + .48)):
            self.step(feet, q, a, a + .34, z[q], 0, .09)

        def live(t, b):
            w = bump(t, .60, .70, .84, .94)                                                       # the rump treads before it goes
            b.loin_yaw += 5 * w * math.sin(TAU * 5 * t)
            b.tail_yaw += 14 * w * math.sin(TAU * 5 * t - .8) + 16 * bump(t, 1.7, 2.0, 2.5, 2.9) * math.sin(TAU * 1.9 * t)
            b.breath += .7 * math.sin(TAU * t / 1.9)
            q = bump(t, 1.78, 1.95, 2.55, 2.75)                                                   # sniffs at it
            b.head += 1.6 * q * math.sin(TAU * t / .24)
            keen = bump(t, .06, .2, .9, 1.1) + bump(t, 1.7, 1.9, 2.5, 3.2)
            self.ears(b, -14 * keen, -14 * keen)
        return self.clip("play_pounce", T, table, feet, live, soft=.02, steps=[("lh", .58, .2), ("rh", .74, .2), ("lf", down, .6), ("rf", down + .015, .6), ("lh", down + .16, .4), ("rh", down + .22, .4), *((q, back + a + .34, .2) for q, a in (("rh", 0), ("lf", .14), ("lh", .36), ("rf", .48)))],
                         moments=[dict(kind="takeoff", at=off, strength=.6), dict(kind="landing", at=down, strength=.5), dict(kind="exhale", at=1.9, strength=.4)])

    def scratch(self, T=5.6):
        """Sits down on its left hip and scratches itself behind the right ear, quick and with its whole body, its head laid into the foot; then up again."""
        st, H, z = self.st, self.h.stood, self.h.feet
        sits = self.at(hip=.66, shoulder=1.24, loin=34, chest=-9, head=1.70, look=-4, z=.02) | dict(loin_yaw=-8, loin_roll=-12, roll=-3)
        half = self.at(hip=1.10, shoulder=1.34, loin=24, chest=-4, head=1.86, look=-4, z=.02)
        on, off = 1.42, 3.42
        SIT = dict(lh=[[.45, -.02, .9], [.12, -.52, -.85], [.15, -.05, 1], [.12, 0, 1]], rh=[[-.45, -.02, .9], [-.10, -.52, -.85], [-.15, -.05, 1], [-.12, 0, 1]])
        lean = sits | dict(neck=sits["neck"] - 30, neck_yaw=-46, head_yaw=-8, neck_roll=18, head_roll=30, head=sits["head"] - 6, chest_yaw=-18, chest_roll=-10, chest=-14, loin_yaw=-18)
        fr = B.pose_trunk(self.rig, self.rig.Trunk(**lean))[1]
        leg = self.rig.legs["rh"]
        S, ear = at(fr[leg.carries], leg.S), at(fr["head"], np.array([-.21, 1.93, 1.44]))
        print("   hip", S.round(2), "ear", ear.round(2), "apart", round(float(np.linalg.norm(ear - S)), 2))
        way = [[-.45, .25, .85], [-.40, .15, .90], [.10, .95, .15], [.25, .85, .45]]
        UPW, DN = (aims(self.rig, "rh", S, way, ear + d) for d in ([-.02, .02, .03], [-.05, -.11, -.05]))
        table = through((0, st), (.45, mixed(st, half, .85)), (.95, sits), (1.15, mixed(sits, lean, .2)), (on + .06, lean), (off, lean), (off + .42, sits), (4.05, sits), (4.55, half), (4.98, st), (T, st))
        beat = 5.2
        rows = [(0, SIT["rh"]), (1.02, SIT["rh"]), (on, UPW)]
        n = int((off - on) * beat)
        for i in range(n):
            if .45 < (i + .5) / n < .55:                                                          # stops a moment, and goes on
                continue
            rows += [(on + (i + .5) / beat, DN), (on + (i + 1) / beat, UPW)]
        rows += [(off + .06, UPW), (off + .50, SIT["rh"])]
        c = Curve_([(0, 0), (.42, 0), (.95, 1), (4.05, 1), (4.62, 0), (T, 0)])
        limbs = {"lh": (c, [(0, SIT["lh"])]), "rh": (c, rows)}
        feet = self.feet()
        self.step(feet, "lf", .30, .60, z["lf"] - .06, -.02, .05)
        self.step(feet, "rf", .55, .85, z["rf"] + .02, .02, .05)
        self.step(feet, "lf", 4.30, 4.60, z["lf"], 0, .05)
        self.step(feet, "rf", 4.55, 4.85, z["rf"], 0, .05)
        for q in HIND:                                                                            # they come in under it as it goes down
            feet[q]["z"] += [(.12, z[q]), (.62, z[q] + .55), (4.2, z[q] + .55), (4.75, z[q])]
            feet[q]["y"] = [(0, 0), (.12, 0), (.35, .05), (.62, 0), (4.2, 0), (4.48, .05), (4.75, 0)]

        def live(t, b):
            w = bump(t, on, on + .12, off - .1, off + .05) * (1 - .8 * bump(t, 2.30, 2.36, 2.46, 2.54))
            a = TAU * beat * (t - on)
            b.head_roll += 2.4 * w * math.sin(a)
            b.neck += 1.6 * w * math.sin(a + .6)
            b.chest_roll += 1.3 * w * math.sin(a + .9)
            b.loin_yaw += 1.0 * w * math.sin(a + 1.2)
            b.breath += .8 * math.sin(TAU * t / 1.8)
            self.ears(b, 6 * w, 30 * w, 0, 0)
            b.jaw += 7 * bump(t, 1.6, 1.9, 3.1, 3.4)
        tail = self.h.tails((.1, "stand"), (1.5, "rest"), (3.45, "rest"), (5.0, "stand"))
        return self.clip("scratch", T, table, feet, live, deep=-.14, limbs=limbs, soft=.03, tail=(tail[0], lambda t: [y + .12 for y in tail[1](t)]), much=lambda t: bump(t, .1, .7, 4.75, 5.4), hangs=lambda t: max(1 - smooth(t, .05, .6), smooth(t, 4.8, T - .05)), steps=[("lf", .60, .15), ("rf", .85, .15), ("lf", 4.60, .15), ("rf", 4.85, .15)], moments=[dict(kind="exhale", at=1.0, strength=.4), dict(kind="exhale", at=3.7, strength=.5)])

    def clips(self):
        return dict(greet=lambda: self.greet(rubs=.55, low=.12, wag=26), play_bow=self.play_bow, play_pounce=self.play_pounce, scratch=self.scratch, stretch=lambda: self.stretch(deep=.625, out=.60, hind=.95, lifts=.44, tail=14))


from kit.act import Curve as Curve_  # noqa: E402


def yard(model):
    rig = make.rig_of("fox")
    h = A.house(rig, home.skins(model, rig), clips.of(rig)["idle"]().frames[0])
    h.stood, h.puts = A.F.C.L.stood(rig), lambda row: A.solve(rig, row)
    return rig, Fox(h, model, NOSE, CHEEK, MEETS, 30, 10, .14)


def one(a):
    c = yard(a[0])[1].clips()[a[1]]()
    c.name, c.gait = a[1], None
    return c


NAMES = "greet", "play_bow", "play_pounce", "scratch", "stretch"

if __name__ == "__main__":
    to = ROOT / "models/mounts/fox"
    model = sys.argv[1] if len(sys.argv) > 1 else str(to / "fox_bare.glb")
    home.write("fox", make.rig_of("fox"), yards.build(one, NAMES, model, "fox"), to / "fox-yard-clips.glb", "art/fox/fox_yard.py")
