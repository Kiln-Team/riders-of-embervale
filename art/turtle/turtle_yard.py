# SPDX-License-Identifier: MIT
"""The turtle by day in the yard: it greets another one with a long neck and a nod, beak beside beak, and basks with its neck out along the ground and its eyes half shut.

  python3 art/turtle/turtle_yard.py [BARE.glb]        writes models/mounts/turtle/turtle-yard-clips.glb and turtle-yard.footfalls.json"""
import functools
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import home, make, standing, yards  # noqa: E402
from kit.act import Curve  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from kit.yards import brings, mixed, through  # noqa: E402

_q = importlib.util.spec_from_file_location("turtle_at_home", HERE / "at_home.py")
A = importlib.util.module_from_spec(_q)
_q.loader.exec_module(A)
ROOT = HERE.parents[1]
LOW = 1.02                                                      # metres: where the low ones touch, crocodile and turtle
NOSE = (-.13, 1.02, 2.43)                                       # the right side of its beak
MEETS, BESIDE = 2.78, .02                                       # metres ahead of its place and to its left: where they touch
OUT = [0.0, .02, .16]                                           # metres its neck comes out of the shell
BASK = A.REST | dict(neck=-9.0, head=8.0, tail=5.0, neck_yaw=7.0, head_yaw=5.0, head_roll=-3.0)


class Yard:
    def __init__(self, h):
        self.h, self.rig = h, h.rig

    # -- with another one
    def greet(self, T=7.6):
        """The neck comes out, long and high; it nods, slowly, twice; then a step, and its beak goes beside the other's and stays there a breath."""
        h, rig, st = self.h, self.rig, self.h.stand
        long = Curve([(0, 0), (.3, 0), (1.5, 1), (5.4, 1), (7.0, 0), (T, 0)], .05)
        spot, tip = [BESIDE, LOW, MEETS], [a + b for a, b in zip(NOSE, OUT)]
        tall = st | dict(neck=33.0, head=-20.0, pitch=-2.0, y=st.get("y", 0) + .03)
        bows = st | dict(neck=14.0, head=-31.0, pitch=.8)
        base = st | dict(neck=2.0, head=3.0)
        put = lambda dx=0.0, dy=0.0, dz=0.0, **more: brings(rig, base | more, tip, [spot[0] + dx, spot[1] + dy, spot[2] + dz])
        near = put(.12, .02, -.12, head_yaw=2.0)
        touch = put(head_yaw=-4.0, head_roll=-3.0)
        rubs = put(0, .05, .05, head_yaw=-8.0, head_roll=-9.0, head=7.0)
        table = through((0, st), (.30, mixed(st, tall, .06)), (1.35, tall), (1.95, bows), (2.50, mixed(bows, tall, .80)), (3.00, mixed(bows, tall, .18)), (3.75, near), (4.20, touch), (4.80, rubs), (5.25, touch), (5.75, mixed(touch, st, .35)), (6.95, st), (T, st))
        feet = {k: {"z": [(0, v)]} for k, v in h.feet.items()}
        steps = []
        for k, a, b, go in (("lf", 2.55, 3.15, .20), ("rh", 3.00, 3.55, .12), ("lf", 5.45, 6.05, 0), ("rh", 5.95, 6.50, 0)):
            yards.Yard.step(feet, k, a, b, h.feet[k] + go, high=.10, tip=12)
            steps.append((k, b, .35))

        def live(t, b):
            b.breath += 1.0 * math.sin(TAU * t / 3.8)
            b.roll += 1.3 * bump(t, 2.4, 2.75, 3.0, 3.4) + 1.2 * bump(t, 5.3, 5.7, 5.9, 6.3)
            b.pitch += .5 * math.sin(TAU * t / 3.8)
            b.tail_yaw += 9 * bump(t, .8, 1.6, 5.4, 6.8) * math.sin(TAU * t / 1.9)
            b.jaw += 4 * bump(t, 2.0, 2.2, 2.3, 2.6) + 3 * bump(t, 4.3, 4.5, 4.7, 5.0)
            lid = max(bump(t, 1.55, 1.9, 2.0, 2.4), bump(t, 4.25, 4.65, 5.0, 5.5))
            A.LIDS.shut(b, lid, lid)
        a = A.Tucks(rig, T, table, feet, live, {}, h.skin, None, [(long, OUT, h.slid)], {}, None, None, soft=.06, clear=True)
        c = act_clip(rig, "greet", a, False, Style(), steps=steps, moments=[dict(kind="exhale", at=1.2, strength=.4), dict(kind="exhale", at=4.3, strength=.5)])
        return A.joined(rig, c, h.was, h.was, .8)

    # -- in the sun
    def lies(self, name, T, table, out, live, lids, loop, moments, first=None, last=None):
        """home.act with the neck coming out instead of going in."""
        h, rig = self.h, self.rig

        def moves(t, b):
            s = math.sin(TAU * t / (6.0 if loop else T))
            b.breath += 1.2 * s
            b.y += .005 * s
            b.turns = {j: d * .5 for j, d in A.C.ROUND.items()}
            live(t, b)
            A.LIDS.shut(b, *lids(t))
        limbs = {k: (A.ON, A._Between(A.limp(rig, k), A.limp(rig, k, True), A.NO)) for k in rig.legs}
        a = A.Tucks(rig, T, table, {k: {"z": [(0, v)]} for k, v in h.feet.items()}, moves, limbs, h.skin, None, [(out, OUT, h.slid)], {k: (A.ON, A.SINKS[q.row]) for k, q in rig.legs.items()}, None, None, soft=.05, clear=True)
        return A.joined(rig, act_clip(rig, name, a, loop, Style(), moments=moments), first, last, .9)

    @functools.cache
    def bask(self, T=12.0):
        turn = Curve([(0, 0), (3.0, 0), (5.2, 1), (8.4, 1), (10.8, 0), (T, 0)], .1)

        def live(t, b):
            w = turn(t)
            b.neck_yaw -= 11 * w
            b.head_yaw -= 8 * w
            b.head_roll += 5 * w
            b.neck += 4 * bump(t, 3.0, 4.2, 4.6, 5.8) + 4 * bump(t, 8.2, 9.4, 9.8, 11.0)
        lids = lambda t: (max(.68, .95 * smooth(t, 6.2, 7.0) * (1 - smooth(t, 8.0, 8.8)), bump(t, 1.4, 1.65, 1.75, 2.2)), max(.62, bump(t, 1.4, 1.65, 1.75, 2.2)))
        return self.lies("bask", T, {k: [(0, v)] for k, v in BASK.items()}, lambda t: 1.0, live, lids, True, [dict(kind="exhale", at=4.2, strength=.3), dict(kind="exhale", at=10.2, strength=.3)])

    def opens(self, T=3.2, back=False):
        """From lying awake (bed_rest) into the sun's pose, or back."""
        a, b = (BASK, A.REST) if back else (A.REST, BASK)
        r, s = self.h.rest().frames[0], self.bask().frames[0]
        way = lambda t: 1 - smooth(t, .3, T - .3) if back else smooth(t, .3, T - .3)
        table = {k: [(0, a.get(k, 0)), (.2, a.get(k, 0)), (T - .3, b.get(k, 0)), (T, b.get(k, 0))] for k in {*a, *b}}
        live = lambda t, q: setattr(q, "neck", q.neck + 5 * bump(t, .3, 1.3, 1.6, T - .3))
        return self.lies("bask_out" if back else "bask_in", T, table, way, live, lambda t: (.68 * way(t), .62 * way(t)), False, [dict(kind="exhale", at=1.6, strength=.4)], *((s, r) if back else (r, s)))

    def clips(self):
        return dict(greet=self.greet, bask_in=self.opens, bask=self.bask, bask_out=lambda: self.opens(2.8, True))


def one(a):
    model, name = a
    rig = make.rig_of("turtle")
    c = Yard(A.House(rig, standing.idle(rig).frames[0], home.skins(model, rig))).clips()[name]()
    c.name, c.gait = name, None
    return c


NAMES = "greet", "bask_in", "bask", "bask_out"

if __name__ == "__main__":
    to = ROOT / "models/mounts/turtle"
    model = sys.argv[1] if len(sys.argv) > 1 else str(to / "turtle_bare.glb")
    home.write("turtle", make.rig_of("turtle"), yards.build(one, NAMES, model, "turtle"), to / "turtle-yard-clips.glb", "art/turtle/turtle_yard.py")
