# SPDX-License-Identifier: MIT
"""The gryphon by day in the yard, eagle and lion at once: it greets bill to cheek and nibbles there, draws its flight feathers through its bill, stretches like a cat with the wings over its back and then like a
bird, a wing and the leg under it out behind; and it pounces on nothing, throws its wings over it, and looks where it went.

  python3 art/gryphon/yard.py [OUT.glb] [clip ...]        writes models/mounts/gryphon/gryphon-yard-clips.glb and gryphon-yard.footfalls.json

Every clip begins and ends as `idle` does and stays in its place. The body is told as in at_home.py, the wings as in art/pegasus/anim/ground.py, with rows of their own, WINGS."""
import functools
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:] = [str(HERE), str(HERE.parent)] + [p for p in sys.path if p not in (str(HERE), str(HERE.parent))]
import closed  # noqa: E402
import nest  # noqa: E402
import talons  # noqa: E402
from kit import home, make, yards  # noqa: E402
from kit.body import pose_trunk  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import at, bump, smooth  # noqa: E402
from kit.yards import brings, mixed, through  # noqa: E402
from pegasus import ground, gwing  # noqa: E402

at_home, D, pair = nest.at_home, dict, nest.pair
CLOSED, BALANCE, MANTLE = nest.CLOSED, nest.BALANCE, nest.MANTLE
TIP = np.array([0.0, 2.300, 1.690])                                # the end of the bill, and
CHEEK = np.array([-.155, 2.32, 1.36])                              # a point of its right cheek, at rest
MEETS, BESIDE = 1.88, .06                                          # metres ahead of its place and to its left: where it touches another one, yards.MEETS high
TALON = 2.3                                                        # House.act lifts a front foot so many times higher than told

COMBED = D(fold=.86, raise_=4., sweep=-12.)                                                           # the left wing let go a little and brought ahead, where the bill reaches it
DRAWN = D(fold=.80, raise_=7., sweep=-19., twist=5., fan=1.03)
FLUFFED = D(fold=.62, raise_=17., sweep=-6., twist=6., fan=1.04, bend=6., thumb=6.)
OVER = D(fold=.03, raise_=62., sweep=-6., twist=8., fore_up=8., hand_up=8., fan=1.10, bend=-4., thumb=10.)          # over the back, as high as they go
BEHIND = D(fold=.10, raise_=-7., sweep=32., twist=-6., fore_up=-7., hand_up=-4., fan=1.16, bend=-4., thumb=4.)    # down and back, along the stretched leg
WINGS = D(
    greet=pair((0, CLOSED), (.30, D(BALANCE, fold=.80, raise_=13.)), (.62, D(BALANCE, fold=.58, raise_=20., sweep=-10.)), (1.25, D(BALANCE, fold=.88, raise_=6.)), (1.9, CLOSED), (4.8, CLOSED)),
    preen=pair((0, CLOSED), (.35, CLOSED), (1.25, (COMBED, D(fold=.93, raise_=4.))), (3.05, (COMBED, D(fold=.95, raise_=3.))), (3.9, (DRAWN, D(fold=.93, raise_=4.))), (4.35, (COMBED, D(fold=.93, raise_=4.))), (5.25, (DRAWN, D(fold=.93, raise_=4.))),
               (6.15, FLUFFED), (7.05, FLUFFED), (7.55, D(FLUFFED, fold=.86, raise_=6.)), (8.1, CLOSED), (8.4, CLOSED)),
    stretch=pair((0, CLOSED), (.35, D(fold=.86, raise_=8.)), (1.35, D(OVER, fold=.10, raise_=54.)), (1.75, OVER), (2.25, OVER), (2.95, D(BALANCE, fold=.62, raise_=22.)), (3.55, D(BALANCE, fold=.80, raise_=10.)),
                 (4.35, (D(BEHIND, fold=.16), D(fold=.95, raise_=2.))), (5.05, (BEHIND, D(fold=.95, raise_=2.))), (5.75, (D(fold=.62, raise_=3., sweep=10.), D(fold=.95, raise_=2.))), (6.6, CLOSED), (7.4, CLOSED)),
    play_pounce=pair((0, CLOSED), (.55, D(fold=.92, raise_=5., sweep=-3.)), (1.10, D(BALANCE, fold=.80, raise_=16.)), (1.36, D(OVER, fold=.10, raise_=52., sweep=-12.)), (1.66, D(MANTLE, fold=.10, raise_=4., fore_up=-10., bend=6.)),
                     (2.05, MANTLE), (3.0, D(MANTLE, raise_=31., hand_up=-36.)), (3.55, D(BALANCE, fold=.45, raise_=22.)), (4.3, D(BALANCE, fold=.86, raise_=9.)), (5.0, CLOSED), (5.6, CLOSED)))
SHAKES = D(preen=(6.05, 7.25, 4.6, D(raise_=6., twist=8., hand_up=6., trail=4., bend=4.)), stretch=(1.55, 2.45, 7.0, D(raise_=1.3, twist=2.0, hand_up=2.0)))


def bills(rig, trunk, to, way, up=(0, 1, 0), roll=.5, close=True):
    """`trunk` with chest, neck and head turned until the end of the bill is at `to` and points along `way`, the crown towards `up` as far as it goes."""
    names = ("chest_yaw", "neck", "neck_yaw", "neck_roll", "head", "head_yaw", "head_roll")
    base = np.array([trunk.get(n, 0.0) for n in names])
    stiff = np.array([.20, .006, .006, .012, .010, .008, .014])
    unit = lambda v: np.asarray(v, float) / np.linalg.norm(v)
    to, way, up = np.asarray(to, float), unit(way), unit(up)

    def miss(v):
        M = pose_trunk(rig, rig.Trunk(**{**trunk, **dict(zip(names, v))}))[0]["head"]
        return np.r_[(at(M, TIP) - to) * 8, (M[:3, 2] - way) * .8, (M[:3, 1] - up) * roll, (v - base) * stiff * .25]
    v, damp = base.copy(), 1e-2
    e = miss(v)
    for _ in range(160):
        J = np.array([(miss(v + d) - e) / 1e-3 for d in np.eye(len(v)) * 1e-3]).T
        new = v - np.linalg.solve(J.T @ J + damp * np.diag(np.diag(J.T @ J) + 1e-9), J.T @ e)
        g = miss(new)
        v, e, damp = (new, g, max(damp / 3, 1e-6)) if g @ g < e @ e else (v, e, damp * 4)
        if damp > 1e8:
            break
    far = float(np.linalg.norm(e[:3]) / 8)
    if far > .03 and close:
        print("   bills: off by", round(far, 3), "to", to.round(2))
    return {**trunk, **{n: float(x) for n, x in zip(names, v)}}


class Yard(nest.Nest):
    # -- helpers
    def at(self, **row):
        """A pose of the trunk by its heights, with the tail as it stands."""
        z = row.pop("z", 0.0)
        return {**self.solve(self.stood | row), "z": z} | {k: v for k, v in self.stand.items() if k.startswith("tail")}

    def stands(self):
        return {k: {"z": [(0, self.feet[k])]} for k in self.rig.legs}

    @staticmethod
    def step(feet, k, a, b, z=None, x=None, high=.07, tip=20):
        """A small step to z and x, metres from where the foot is at rest: first up, then over, then down."""
        q, d = feet[k], b - a
        for n, v in (("z", z), ("x", x)):
            was = q.setdefault(n, [(0, 0.0)])[-1][1]
            q[n] += [(a, was), (a + .28 * d, was), (b - .16 * d, was if v is None else v), (b, was if v is None else v)]
        high = high * 2.6 / TALON if k[1] == "f" else high
        q.setdefault("y", [(0, 0)]).extend([(a, 0), (a + .32 * d, high), (a + .66 * d, high * .85), (b, 0)])
        q.setdefault("pitch", [(0, 0)]).extend([(a, 0), (a + .32 * d, tip), (b, 0)])

    def clip(self, name, T, table, feet, live, lids=None, steps=(), moments=(), tail=None):
        swings = tail or (lambda t: max(1 - smooth(t, 0, .3), smooth(t, T - .7, T - .05)))
        return self.act(name, T, table, live, {}, None, lids, feet=feet, steps=steps, moments=moments, hangs=(swings,))

    # -- with another one
    def greet(self, T=4.8):
        """It bows with its wings half open, steps up, lays the bill along the other one's cheek and nibbles there as if it were a feather out of place. The touch is when the cats' and the foxes' is, from 1.5 s to 3.3 s."""
        st, H, rig = self.stand, self.stood, self.rig
        spot = np.array([BESIDE, yards.MEETS, MEETS])
        proud = self.at(hip=H["hip"], shoulder=H["shoulder"] + .02, loin=4, chest=2, head=H["head"] + .10, look=8)
        bow = self.at(hip=H["hip"] - .02, shoulder=H["shoulder"] - .16, loin=5, chest=-3, head=1.62, look=-48, z=-.06)
        base = self.at(hip=H["hip"] - .04, shoulder=H["shoulder"] - .20, loin=4, chest=1, head=1.72, look=-14, z=.10)
        near = bills(rig, base, spot + [.06, .06, -.20], (-.10, -.25, 1), roll=.3)
        touch = bills(rig, base, spot + [.03, .03, -.05], (-.16, -.30, 1), roll=.3)
        along = bills(rig, base, spot + [-.02, .11, .08], (-.50, -.20, 1), (.12, 1, .1), roll=.6)
        lower = bills(rig, base, spot + [-.01, .01, .05], (-.46, -.34, 1), (.05, 1, .1), roll=.6)
        back = bills(rig, base, spot + [.02, .16, .00], (-.44, -.14, 1), (.16, 1, 0), roll=.6)
        table = through((0, st), (.28, proud), (.66, bow), (.86, bow), (1.22, near), (1.55, touch), (2.05, along), (2.50, lower), (2.95, back), (3.30, along), (3.80, mixed(along, st, .5)), (4.40, mixed(along, st, .97)), (T, st))
        feet, z = self.stands(), self.feet
        self.step(feet, "lf", .80, 1.18, z["lf"] + .26)
        self.step(feet, "rh", 1.02, 1.36, z["rh"] + .12, high=.05)
        self.step(feet, "lf", 3.52, 3.88, z["lf"])
        self.step(feet, "rh", 3.86, 4.18, z["rh"], high=.05)

        def live(t, b):
            self.alive(b, t, .8, 2.4)
            nib = bump(t, 1.85, 2.0, 3.1, 3.3)
            b.jaw += nib * 4.5 * (1 + math.sin(TAU * 5.2 * t)) + 9 * bump(t, .60, .70, .78, .95)
            b.head += 1.2 * nib * math.sin(TAU * 5.2 * t + 1)
            b.ear_l += 16 * bump(t, .1, .3, 1.1, 1.6) - 8 * bump(t, 1.8, 2.2, 3.1, 3.6)
            b.ear_r += 16 * bump(t, .1, .3, 1.1, 1.6) - 8 * bump(t, 1.8, 2.2, 3.1, 3.6)
            b.ear_l_yaw += 14 * bump(t, 1.7, 2.1, 3.2, 3.8)
            b.tail_yaw += 9 * bump(t, .5, 1.1, 3.4, 4.3) * math.sin(TAU * t / 1.7)
            b.tail += 14 * bump(t, .4, 1.1, 3.3, 4.3)
            b.tail_curl += 14 * bump(t, .5, 1.1, 3.4, 4.3) * math.sin(TAU * t / 1.2)
        lids = lambda t: max(.9 * bump(t, 1.72, 2.02, 3.0, 3.4), bump(t, .60, .72, .78, .95))
        return self.clip("greet", T, table, feet, live, lids, steps=[("lf", 1.18, .3), ("rh", 1.36, .2), ("lf", 3.88, .3), ("rh", 4.18, .2)],
                         moments=[D(kind="open", at=.42, strength=.35), D(kind="click", at=.68, strength=.5), D(kind="exhale", at=1.4, strength=.3), D(kind="preen", at=1.95, strength=.4), D(kind="preen", at=2.65, strength=.4)])

    # -- by itself
    def combed(self, t, feather, u, off=.065):
        """A place on the left wing as it is at second t: on `feather`, u from its root (0) to its bend (1) and beyond, `off` metres above its upper side; the way the feather runs, and the way up from it."""
        rows = WINGS["preen"][0]
        c = D(raise_=0., sweep=0., fore_up=0., trail=0., bend=0.) | ground.smooth(rows, t)
        P = gwing.pose(gwing.perked(c), gwing.perked(D(CLOSED)), body=self.bodies(t)["spine_003"])
        a, b = (at(P[f"wing_{j}_L"], self.rig.p[f"wing_{j}_L"]) for j in (feather, feather + "_tip"))
        n = P[f"wing_{feather}_L"][:3, :3] @ gwing.J[{"secondary1": "C1", "primary05": "P5", "primary06": "P6"}[feather]][1][:, 1]
        return a + (b - a) * u + n * off, (b - a) / np.linalg.norm(b - a), n

    def preen(self, T=8.4):
        """The left wing comes ahead; the bill nibbles along its hand, takes one long feather near its root and draws it through to where the neck ends, and then the next. Then it shakes itself from the bill to the tail, wings and all."""
        st, H, rig = self.stand, self.stood, self.rig
        base = self.at(hip=H["hip"] - .01, shoulder=H["shoulder"] - .05, loin=5, chest=2, head=2.02, look=-20, z=-.02) | D(roll=-2.0, loin_yaw=5, chest_yaw=13, neck_yaw=66, head_yaw=34)
        curve = through((0, st), (.35, st), (1.25, base), (5.35, base), (6.15, st), (T, st))
        from kit.act import Curve
        run = {f: Curve(v, .05) for f, v in curve.items()}
        self.bodies = functools.lru_cache(None)(lambda t: pose_trunk(rig, rig.Trunk(**{f: float(c(t)) for f, c in run.items()}))[0])
        path = [(1.25, .02, 0), (1.60, .40, 0), (1.95, .15, 0), (2.30, .55, 0), (2.62, .10, 0), (3.05, .12, 0), (3.50, .45, .3), (3.90, .78, 1), (4.10, .30, 0), (4.35, .22, 0), (4.80, .55, .3), (5.20, .85, 1)]
        rows = []
        for t, u, low in path:
            p, way, n = self.combed(t, "secondary1", u)
            rows.append((t, bills(rig, base, p, way * (.55 + .15 * low) - n * .85, (.4, .8, .3), roll=.35)))             # the head is over the wing, the bill goes down into it, sloping the way the feather runs
        lifts = lambda p, **m: {**p, **{k: p.get(k, 0) + v for k, v in m.items()}}
        rows[8:8] = [(4.0, lifts(rows[7][1], neck=9, head=6))]
        table = through((0, st), (.35, st), (.85, mixed(st, base, .62)), *rows, (5.62, mixed(rows[-1][1], st, .45)), (6.10, self.at(hip=H["hip"], shoulder=H["shoulder"] - .03, loin=5, chest=0, head=H["head"] - .06, look=-10)),
                        (7.10, self.at(hip=H["hip"], shoulder=H["shoulder"] - .02, loin=5, chest=0, head=H["head"] - .02, look=-6)), (7.75, st), (T, st))
        feet = self.stands()

        def live(t, b):
            self.alive(b, t, .8, 2.8)
            nib = bump(t, 1.20, 1.35, 2.85, 3.05) + .5 * bump(t, 4.05, 4.15, 4.35, 4.45)
            b.jaw += nib * 4.5 * (1 + math.sin(TAU * 5.6 * t)) + 3.5 * (bump(t, 3.0, 3.1, 3.85, 3.95) + bump(t, 4.35, 4.45, 5.15, 5.3))
            b.head += 1.3 * nib * math.sin(TAU * 5.6 * t + 1)
            b.head_roll += 3 * bump(t, 3.1, 3.4, 3.6, 3.9) - 3 * bump(t, 4.5, 4.8, 5.0, 5.2)
            shake = bump(t, 6.02, 6.30, 6.80, 7.35)
            s = lambda late: math.sin(TAU * 4.6 * (t - 6.0 - late))
            b.head_roll += 25 * shake * s(0)
            b.neck_roll += 10 * shake * s(.03)
            b.chest_roll += 5.5 * shake * s(.07)
            b.loin_roll += 5.0 * bump(t, 6.15, 6.45, 6.95, 7.5) * s(.11)
            b.tail_yaw += 10 * bump(t, 6.3, 6.6, 7.1, 7.7) * s(.18)
            b.breath += 3.0 * bump(t, 5.7, 6.1, 6.9, 7.5)
            b.jaw += 5 * shake
            b.ear_l += 16 * shake + 10 * nib
            b.ear_r += 16 * shake
        lids = lambda t: max(.55 * bump(t, 1.2, 1.5, 5.1, 5.5), bump(t, 2.4, 2.5, 2.53, 2.7), bump(t, 4.0, 4.1, 4.13, 4.3), .95 * bump(t, 6.0, 6.2, 6.9, 7.3))
        return self.clip("preen", T, table, feet, live, lids, moments=[D(kind="open", at=.75, strength=.3), *(D(kind="preen", at=t, strength=s) for t, s in ((1.35, .4), (2.1, .4), (3.1, .7), (4.4, .7))), D(kind="shake", at=6.1, strength=.8), D(kind="close", at=7.6, strength=.4), D(kind="exhale", at=7.7, strength=.4)])

    def stretch(self, T=7.4):
        """The cat first: the talons far out, the breast down between them, and over it both wings as high as they go, with a yawn. Then the bird: it stands on three legs, and the left hind leg goes out behind with the left wing over it."""
        st, H, z = self.stand, self.stood, self.feet
        h, s, k = H["hip"], H["shoulder"], H["head"]
        down = self.at(hip=h + .06, shoulder=s * .60, loin=-7, chest=9, head=1.52, look=8, z=-.24)
        lowest = self.at(hip=h + .08, shoulder=s * .57, loin=-11, chest=12, head=1.62, look=26, z=-.28)
        over = self.at(hip=h - .03, shoulder=s - .02, loin=-4, chest=2, head=k - .04, look=2, z=.13) | D(roll=-3.5, x=-.05)
        reach = self.at(hip=h - .08, shoulder=s - .06, loin=-9, chest=3, head=k - .16, look=6, z=.19) | D(roll=-5.0, x=-.07, neck_yaw=14, head_yaw=10)
        table = through((0, st), (.35, mixed(st, down, .20)), (1.20, down), (1.70, lowest), (2.25, lowest), (2.95, mixed(down, over, .62)), (3.50, over), (4.40, reach), (5.05, reach | D(neck_yaw=20, head_yaw=14)), (5.85, mixed(over, st, .45)), (6.65, st), (T, st))
        feet = self.stands()
        self.step(feet, "lf", .14, .54, z["lf"] + .52, .03, high=.09)
        self.step(feet, "rf", .46, .88, z["rf"] + .66, -.03, high=.09)
        self.step(feet, "rf", 2.40, 2.80, z["rf"] + .10, 0, high=.09)
        self.step(feet, "lf", 2.72, 3.14, z["lf"] + .12, 0, high=.09)
        a, o = 3.55, z["lh"]                                                                                    # off the ground, long behind it, a shiver, and down where it stood
        feet["lh"] |= {"z": [(0, o), (a, o), (a + .62, -.82), (a + 1.10, -1.02), (a + 1.50, -.99), (a + 2.05, o)], "y": [(0, 0), (a, 0), (a + .22, .13), (a + .65, .30), (a + 1.10, .36), (a + 1.50, .32), (a + 1.82, .11), (a + 2.05, 0)],
                       "pitch": [(0, 0), (a, 0), (a + .22, 36), (a + .65, 78), (a + 1.10, 88), (a + 1.50, 84), (a + 2.05, 0)]}
        self.step(feet, "lf", 5.70, 6.04, z["lf"], high=.06)
        self.step(feet, "rf", 6.04, 6.38, z["rf"], high=.06)

        def live(t, b):
            w, v = bump(t, 1.35, 1.7, 2.2, 2.6), bump(t, 4.3, 4.6, 5.0, 5.3)
            self.alive(b, t, .8, 2.6)
            b.x += .003 * w * math.sin(TAU * 7 * t)
            b.loin_yaw += 1.0 * v * math.sin(TAU * 7 * t)
            b.jaw += 27 * bump(t, 1.40, 1.85, 2.15, 2.55)
            b.head_roll += 6 * bump(t, 1.6, 2.0, 2.2, 2.7)
            b.ear_l += 22 * w + 10 * v
            b.ear_r += 22 * w
            b.tail += 26 * bump(t, .5, 1.5, 2.3, 3.2) - 6 * v
            b.tail_curl += 24 * bump(t, .6, 1.6, 2.3, 3.2)
            b.tail_yaw += 8 * math.sin(TAU * t / 2.1) * bump(t, .3, 1.0, 5.6, 6.5)
        lids = lambda t: max(bump(t, 1.52, 1.90, 2.20, 2.60), .7 * bump(t, 4.2, 4.6, 5.0, 5.4))
        return self.clip("stretch", T, table, feet, live, lids, steps=[("lf", .54, .4), ("rf", .88, .4), ("rf", 2.80, .35), ("lf", 3.14, .35), ("lh", 5.60, .25), ("lf", 6.04, .25), ("rf", 6.38, .25)],
                         moments=[D(kind="open", at=.95, strength=.6), D(kind="exhale", at=2.1, strength=.8), D(kind="close", at=2.75, strength=.5), D(kind="open", at=4.0, strength=.35), D(kind="exhale", at=5.0, strength=.4), D(kind="close", at=5.8, strength=.4)])

    def play_pounce(self, T=5.6):
        """Something moved in the grass, or so it says: it goes low, treads with its hind paws, springs, and comes down with both talons shut on it, wings over its catch like an eagle's. It looks about, proud; looks under one hand; there is nothing."""
        st, H, z = self.stand, self.stood, self.feet
        h, s, k = H["hip"], H["shoulder"], H["head"]
        hear = self.at(hip=h, shoulder=s, loin=4, chest=0, head=k + .03, look=-14)
        low = self.at(hip=h - .27, shoulder=s - .30, loin=17, chest=-3, head=1.72, look=-20, z=-.14)
        off, down, back = 1.18, 1.72, 4.05
        go = .46
        lift = self.at(hip=h - .02, shoulder=s + .24, loin=1, chest=3, head=k + .20, look=-16, z=.04)
        top = self.at(hip=h + .02, shoulder=s + .30, loin=9, chest=-5, head=k + .14, look=-42, z=.22)
        hit = self.at(hip=h + .02, shoulder=s - .36, loin=14, chest=-8, head=1.60, look=-52, z=.34)
        pins = self.at(hip=h - .08, shoulder=s - .30, loin=15, chest=-5, head=1.66, look=-40, z=.30)
        proud = self.at(hip=h - .06, shoulder=s - .20, loin=11, chest=1, head=2.02, look=4, z=.28)
        peers = self.at(hip=h - .06, shoulder=s - .26, loin=14, chest=-4, head=1.62, look=-52, z=.24)
        table = through((0, st), (.32, hear | D(head_roll=10, head_yaw=-5)), (.72, low), (1.02, low | D(y=low["y"] - .03)), (off, mixed(low, lift, .75)), (off + .22, top), (down, hit), (down + .20, pins), (2.30, proud | D(neck_yaw=24, head_yaw=22)), (2.52, proud | D(neck_yaw=25, head_yaw=23)),
                        (2.86, proud | D(neck_yaw=-22, head_yaw=-24)), (3.05, proud | D(neck_yaw=-22, head_yaw=-24)), (3.45, peers | D(head_roll=-24, neck_yaw=-6)), (3.72, peers | D(head_roll=-24, neck_yaw=-6)), (3.95, peers | D(head_roll=22, neck_yaw=-10)), (4.22, peers | D(head_roll=22, neck_yaw=-10)),
                        (4.75, mixed(peers, st, .62)), (5.20, st), (T, st))
        feet = self.stands()
        for i, q in enumerate(("lf", "rf")):
            a, b, o, side = off - .14 + .05 * i, down + .03 * i, z[q], self.rig.legs[q].side
            feet[q] |= {"z": [(0, o), (a, o), (a + .24, .34), (b, go + .10 * i)], "y": [(0, 0), (a, 0), (a + .20, .60 / TALON), (a + .36, .66 / TALON), (b - .10, .28 / TALON), (b, 0)], "pitch": [(0, 0), (a, 0), (a + .18, 40), (a + .36, 24), (b - .08, 6), (b, 0)],
                        "x": [(0, 0), (a, 0), (b, -.06 * side)]}
        up = 3.18                                                                                               # the right hand comes up and opens: nothing in it
        feet["rf"]["z"] += [(up + .14, go + .10), (up + .28, go + .18), (3.86, go + .16), (4.18, z["rf"] + .10)]
        feet["rf"]["y"] += [(up, 0), (up + .13, .30 / TALON), (up + .28, .40 / TALON), (3.95, .42 / TALON), (4.14, .30 / TALON), (4.32, 0)]
        feet["rf"]["pitch"] += [(up + .08, 0), (up + .30, -34), (3.95, -30), (4.28, 0)]
        feet["rf"]["x"] += [(up + .14, .06), (up + .28, .10), (3.86, .10), (4.18, 0)]
        for a, q, dz in ((.62, "lh", .05), (.76, "rh", .05), (.90, "lh", .11), (1.03, "rh", .10)):               # it treads
            self.step(feet, q, a, a + .14, z[q] + dz, high=.035, tip=12)
        for i, q in enumerate(("rh", "lh")):
            self.step(feet, q, 4.40 + .30 * i, 4.72 + .30 * i, z[q], high=.06)
        self.step(feet, "lf", 4.30, 4.68, z["lf"], 0, .09)
        self.step(feet, "rf", 4.82, 5.12, z["rf"], 0, .07)

        def live(t, b):
            self.alive(b, t, .8, 2.0)
            tread = bump(t, .55, .70, 1.0, 1.15)
            b.loin_yaw += 5.0 * tread * math.sin(TAU * t / .28)
            b.loin_roll += 3.0 * tread * math.sin(TAU * t / .28 + .6)
            b.ear_l += 14 * bump(t, .55, .8, 1.6, 2.0) - 10 * bump(t, .06, .2, .4, .6)
            b.ear_r += 14 * bump(t, .55, .8, 1.6, 2.0) - 10 * bump(t, .10, .24, .4, .6)
            b.jaw += 14 * bump(t, 1.25, 1.4, 1.65, 1.8) + 12 * bump(t, 2.26, 2.36, 2.46, 2.6) + 12 * bump(t, 2.84, 2.92, 2.98, 3.1)
            b.tail += 16 * bump(t, .3, .8, 1.1, 1.5) + 30 * bump(t, 1.6, 1.9, 2.9, 3.6)
            b.tail_yaw += 16 * bump(t, .4, .7, 1.05, 1.3) * math.sin(TAU * t / .62) + 10 * bump(t, 1.9, 2.2, 3.4, 4.2) * math.sin(TAU * t / 1.1)
        lids = lambda t: max(.35 * bump(t, .5, .75, 1.1, 1.2), *(bump(t, a, a + .09, a + .12, a + .28) for a in (1.70, 3.50, 3.98, 4.3)))
        return self.clip("play_pounce", T, table, feet, live, lids, steps=[("lf", down, 1.0), ("rf", down + .03, 1.0), ("rf", 4.32, .3), ("lf", 4.68, .3), ("rh", 4.72, .2), ("lh", 5.02, .2), ("rf", 5.12, .25)],
                         moments=[D(kind="open", at=1.24, strength=.8), D(kind="bite", at=1.76, strength=.6), D(kind="call", at=2.36, strength=.5), D(kind="call", at=2.92, strength=.5), D(kind="exhale", at=3.75, strength=.4), D(kind="close", at=4.2, strength=.5)])

    def clips(self):
        return D(greet=self.greet, preen=self.preen, stretch=self.stretch, play_pounce=self.play_pounce)


NAMES = "greet", "preen", "stretch", "play_pounce"


@functools.lru_cache
def yard(rig):
    n = nest.nest(rig)
    y = Yard.__new__(Yard)
    y.__dict__.update(n.__dict__)
    y.stood = at_home.cat().C.stood(rig)
    ground.OPEN.update(WINGS)
    ground.SHAKE.update(SHAKES)
    return y


def one(name, rig):
    clip = yard(rig).clips()[name]()
    clip.name, clip.gait = name, None
    if name == "play_pounce":                                       # shut on nothing; the right hand opens and shows it
        def grip(late, shows):
            def f(t):
                near, shut = bump(t, 1.28 + late, 1.44 + late, 1.70 + late, 1.76 + late), smooth(t, 1.70 + late, 1.80 + late) * (1 - smooth(t, *((3.30, 3.62) if shows else (4.20, 4.42))))
                bare = bump(t, 3.34, 3.64, 4.00, 4.22) if shows else 0.0
                return {"stand": max(1 - near - .16 * shut - bare, 0.0), "open": near + 1.0 * bare, "fist": .16 * shut}
            return f
        clip.grip = D(lf=grip(0.0, False), rf=grip(.03, True))
    return talons.over(rig, closed.over(rig, clip))


def made(name):
    return one(name, make.rig_of("gryphon", pack=make.ROOT / "packs/heights"))


MAKES = {n: functools.partial(one, n) for n in NAMES}

if __name__ == "__main__":
    from concurrent.futures import ProcessPoolExecutor
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else at_home.ROOT / "packs/heights" / "models/mounts/gryphon/gryphon-yard-clips.glb"
    names = sys.argv[2:] or NAMES
    with ProcessPoolExecutor(4) as ex:
        home.write("gryphon", make.rig_of("gryphon", pack=make.ROOT / "packs/heights"), dict(zip(names, ex.map(made, names))), out, "art/gryphon/yard.py")
