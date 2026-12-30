# SPDX-License-Identifier: MIT
"""The crocodile by day in the yard: it greets another one with its snout, slowly, and basks with its mouth open, as they do.

  python3 art/croc/croc_yard.py [BARE.glb]        writes models/mounts/croc/croc-yard-clips.glb and croc-yard.footfalls.json"""
import functools
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import home, make, standing, yards  # noqa: E402
from kit.act import Act  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from kit.yards import brings, mixed, through  # noqa: E402

_q = importlib.util.spec_from_file_location("croc_at_home", HERE / "at_home.py")
A = importlib.util.module_from_spec(_q)
_q.loader.exec_module(A)
ROOT = HERE.parents[1]
LOW = 1.02                                                      # metres: where the low ones touch, crocodile and turtle
NOSE, CHEEK = (-.18, .79, 3.16), (-.25, .81, 2.62)              # points of its skin: the right side of its snout in front, and further back
MEETS, BESIDE = 3.42, .02                                       # metres ahead of its place and to its left: where they touch
AHEAD = dict(rf=.20, lf=.14, lh=.14)                             # metres each foot goes ahead as it greets
WIDE = 25.0                                                     # degrees its mouth is open in the sun
BASK = A.REST | dict(neck=-18.5, head=18.5, tail_yaw=22.0, loin_yaw=5.0, neck_yaw=3.0, head_yaw=2.0)


class Yard:
    def __init__(self, h):
        self.h, self.rig = h, h.rig

    # -- with another one
    def greet(self, T=7.0):
        """Creeps up a step, lifts its head, lays the side of its snout to the other's, pushes twice, slowly, and draws it back along there."""
        h, rig, st = self.h, self.rig, self.h.stand
        lifted = home.lips(rig, dict(hip=.80, shoulder=.99, loin=1, chest=3, look=-3), A.MOUTH, LOW)[0]
        spot = [BESIDE, LOW, MEETS]
        by = ("z", "neck", "neck_yaw")
        put = lambda tip, dx=0.0, dy=0.0, dz=0.0, **more: brings(rig, lifted | more, tip, [spot[0] + dx, spot[1] + dy, spot[2] + dz], by)
        mid = [a + (b - a) * .35 for a, b in zip(NOSE, CHEEK)]
        near = put(NOSE, .16, -.02, -.12, head_yaw=2.0)
        touch = put(NOSE, head_yaw=-4.0, head_roll=-2.0)
        push = put(mid, .0, .02, head_yaw=-9.0, head_roll=-7.0, chest_yaw=-2.0)
        back = put(NOSE, .02, -.01, head_yaw=-5.0, head_roll=2.0)
        again = put(mid, .0, .04, head_yaw=-10.0, head_roll=-9.0, chest_yaw=-3.0)
        off = put(NOSE, .16, -.02, -.26, head_yaw=-1.0)                                    # back first, then to the middle again
        table = through((0, st), (.35, mixed(st, near, .10)), (1.55, near), (2.25, touch), (3.05, push), (3.75, back), (4.60, again), (5.45, off), (6.45, mixed(off, st, .97)), (T, st))
        feet = {k: {"z": [(0, v)]} for k, v in h.feet.items()}
        steps = []
        for k, a, b, go in (("rf", .45, .95, AHEAD["rf"]), ("lh", .85, 1.35, AHEAD["lh"]), ("lf", 1.20, 1.70, AHEAD["lf"]), ("lf", 5.00, 5.50, 0), ("lh", 5.35, 5.85, 0), ("rf", 5.75, 6.25, 0)):
            yards.Yard.step(feet, k, a, b, h.feet[k] + go, high=.085, tip=16)
            steps.append((k, b, .2))

        def live(t, b):
            b.breath += 1.2 * math.sin(TAU * t / 3.5)
            w = bump(t, .3, 1.0, 5.2, 6.5)
            for i in range(17):                                                           # one slow wave runs down the tail
                b.turns[f"tail_{i:03d}"] = 2.4 * w * math.sin(TAU * (t / 2.6 - i / 15))
            creep = bump(t, .4, .8, 1.4, 1.9) + bump(t, 5.0, 5.4, 5.9, 6.4)
            b.loin_yaw += 3.0 * creep * math.sin(TAU * t / 1.4)
            b.chest_yaw -= 2.2 * creep * math.sin(TAU * t / 1.4)
            b.jaw += 3.5 * bump(t, 3.2, 3.5, 3.8, 4.2)
            A.LIDS.shut(b, *((max(bump(t, .5, .6, .66, .9), .85 * bump(t, 2.7, 3.0, 3.3, 3.6), bump(t, 4.2, 4.5, 4.9, 5.3)),) * 2))
        live_ = lambda t, b: (setattr(b, "turns", dict(b.turns)), live(t, b))
        a = Act(rig, T, table, feet, live_, soft=.06, clear=True)
        c = act_clip(rig, "greet", a, False, Style(), steps=steps, moments=[dict(kind="exhale", at=2.1, strength=.35), dict(kind="grunt", at=3.5, strength=.2), dict(kind="exhale", at=4.9, strength=.35)])
        return A.joined(rig, c, h.was, h.was, .8)

    # -- in the sun
    @functools.cache
    def bask(self, T=12.0):
        def live(t, b):
            A.gape(b, WIDE + 1.6 * math.sin(TAU * t / 6.0 - .8) + 2.0 * bump(t, 7.2, 8.0, 8.4, 9.6))
            b.head_yaw += 2.0 * math.sin(TAU * t / T)
            b.turns = {f"tail_{i:03d}": 2.6 * math.exp(-.5 * ((t - 4.2 - .10 * (i - 9)) / .45) ** 2) - 2.2 * math.exp(-.5 * ((t - 5.4 - .10 * (i - 9)) / .5) ** 2) for i in range(9, 17)}
        lids = lambda t: (max(.50, bump(t, 2.6, 2.75, 2.85, 3.2), .95 * smooth(t, 8.6, 9.2) * (1 - smooth(t, 10.6, 11.2))), max(.42, bump(t, 2.6, 2.75, 2.85, 3.2)))
        return self.h.act("bask", T, {k: [(0, v)] for k, v in BASK.items()}, self.h.lies("rest"), live, lids, True, [dict(kind="exhale", at=3.6, strength=.3), dict(kind="exhale", at=9.4, strength=.3)])

    def opens(self, T=3.0, back=False):
        """From lying awake (bed_rest) into the sun's pose, or back."""
        a, b = (BASK, A.REST) if back else (A.REST, BASK)
        r, s = self.h.rest().frames[0], self.bask().frames[0]
        wide = (lambda t: WIDE * (1 - smooth(t, .3, 1.5)) + 3 * bump(t, .1, .35, .45, .9)) if back else (lambda t: WIDE * smooth(t, .5, 2.5))
        half = (lambda t: 1 - smooth(t, .3, 1.0)) if back else (lambda t: smooth(t, 1.4, 2.6))
        live = lambda t, q: A.gape(q, wide(t))
        lids = lambda t: tuple(max(v * half(t), bump(t, 1.0, 1.12, 1.2, 1.5)) for v in (.50, .42))
        return self.h.goes("bask_out" if back else "bask_in", T, a, b, {"*": [(0, 0), (.2, 0), (T - .3, 1), (T, 1)]}, self.h.lies("rest"), live, lids, [dict(kind="exhale", at=.6 if back else 2.0, strength=.45)], *((s, r) if back else (r, s)))

    def clips(self):
        return dict(greet=self.greet, bask_in=self.opens, bask=self.bask, bask_out=lambda: self.opens(2.4, True))


def one(a):
    model, name = a
    rig = make.rig_of("croc")
    c = Yard(A.House(rig, home.skins(model, rig), standing.idle(rig).frames[0])).clips()[name]()
    c.name, c.gait = name, None
    return c


NAMES = "greet", "bask_in", "bask", "bask_out"

if __name__ == "__main__":
    to = ROOT / "models/mounts/croc"
    model = sys.argv[1] if len(sys.argv) > 1 else str(to / "croc_bare.glb")
    home.write("croc", make.rig_of("croc"), yards.build(one, NAMES, model, "croc"), to / "croc-yard-clips.glb", "art/croc/croc_yard.py")
