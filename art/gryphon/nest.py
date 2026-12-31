# SPDX-License-Identifier: MIT
"""The gryphon at its nest, wild and being tamed (src/Wild/Nest): it lies in the hollow, throws its wings over it when somebody comes near, folds them when they back off, eats what they laid down, and lets its left
shoulder down for them. One goes on where the other ends:

  nest_rest > nest_shield_in > nest_shield (round) > nest_fold > eat_meat (round) ... idle > dip_in > dip (round) > dip_out > nest_rest

The poses it lies in and the front legs that keep their place are at_home.py's."""
import functools
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

import closed
import talons
from kit import home, make
from kit.act import Curve
from kit.space import bump, smooth
from pegasus import ground

if "gryphon_at_home" not in sys.modules:                           # by its place: the pegasus has an at_home.py on the way too
    q = importlib.util.spec_from_file_location("gryphon_at_home", Path(__file__).resolve().parent / "at_home.py")
    sys.modules["gryphon_at_home"] = importlib.util.module_from_spec(q)
    q.loader.exec_module(sys.modules["gryphon_at_home"])
at_home = sys.modules["gryphon_at_home"]

D = dict
MODEL = at_home.ROOT / "packs/heights" / "models/mounts/gryphon/gryphon_bare_lod1.glb"
MEAT = 1.80                                                        # metres ahead of the origin lies what it eats, `HIGH` metres high
HIGH = .11
GUARD = D(hip=.55, shoulder=1.00, loin=8, chest=6, look=0), D(loin_roll=9, loin_yaw=3, neck=-66, head=41)
EAT = D(hip=1.16, shoulder=.80, loin=16, chest=2, look=-50)
DIP = D(hip=1.12, shoulder=.70, loin=17, chest=-1, head=1.66, look=-6), D(roll=-11, loin_roll=6, chest_roll=-8, chest_yaw=5)
PLANTED = D(lf=(.13, .32), rf=(.10, .22))                          # where the front feet stand while it shields: out, ahead of their rest
AT_MEAT = D(lf=(.04, .42), rf=(-.17, .86), lh=(.02, .32), rh=(.02, .20))          # and while it eats: the right talons hold it down
AT_DIP = D(rf=(.05, .30), lh=(.06, .10), rh=(.10, .16))
KNEELS = [[.34, -.84, -.42], [.02, -.16, 1], [.05, -.30, .95], [.08, -.34, .94]]          # the left front leg on its elbow, the hand ahead

BALANCE, LAID, CLOSED = at_home.BALANCE, at_home.LAID, at_home.CLOSED
MANTLE = D(fold=.07, raise_=27., sweep=-28., twist=38., fore_up=-28., bend=-22., hand_up=-42., fan=1.12, thumb=13.)          # over the nest, like a tent
pair = at_home.pair
WINGS = D(
    nest_rest=pair((0, LAID), (10., LAID)),
    nest_shield_in=pair((0, LAID), (.16, D(fold=.90, raise_=8.)), (.50, D(MANTLE, fold=.24, raise_=48., sweep=-14., twist=20., fore_up=4., bend=4., hand_up=2.)), (.90, D(MANTLE, raise_=22., bend=-10., hand_up=-46.)), (1.25, MANTLE)),
    nest_shield=pair((0, MANTLE), (1.15, D(MANTLE, raise_=30., hand_up=-36.)), (1.75, D(MANTLE, raise_=23., hand_up=-46.)), (3.0, D(MANTLE, raise_=29.)), (4.0, MANTLE)),
    nest_fold=pair((0, MANTLE), (.10, MANTLE), (.55, D(BALANCE, fold=.52, raise_=26., bend=6.)), (1.05, D(BALANCE, fold=.86, raise_=12.)), (1.6, CLOSED), (2.0, CLOSED)),
    dip_in=pair((0, CLOSED), (.7, (D(fold=.93, raise_=7., sweep=4.), D(BALANCE, fold=.86, raise_=12.))), (1.6, (D(fold=1., raise_=-2., sweep=5.), D(fold=.95, raise_=5.)))),
    dip=pair((0, (D(fold=1., raise_=-2., sweep=5.), D(fold=.95, raise_=5.))), (6., (D(fold=1., raise_=-2., sweep=5.), D(fold=.95, raise_=5.)))),
    dip_out=pair((0, (D(fold=1., raise_=-2., sweep=5.), D(fold=.95, raise_=5.))), (.9, D(BALANCE, fold=.90, raise_=8.)), (2.2, LAID), (2.6, LAID)))
SHAKES = D(nest_shield=(1.35, 2.45, 5.5, D(raise_=3.5, twist=6., hand_up=6., trail=3.5, bend=3.)))
at_home.GO |= D(nest_shield_in=D(rf=(.06, .52), lf=(.16, .66)), dip_in=D(lf=(.55, 1.30)), dip_out=D(rf=(.70, 1.45), lf=(1.45, 2.20)))
at_home.HIND |= D(nest_fold=D(rh=(.30, 1.05), lh=(.45, 1.25)), dip_out=D(rh=(.95, 1.75), lh=(1.15, 2.0)))
at_home.FROM |= D(nest_rest="rest rest", nest_shield_in="rest rest", dip_in="dip dip", dip="dip dip", dip_out="dip rest")


class Nest(at_home.House):
    def rests(self, T=10.0):
        """As at home, only that it has something to look after: twice the bill goes down to the rim and sets a twig right."""
        look = [(0, 0), (.5, 0), (.9, 30), (2.3, 34), (2.62, -14), (3.7, -20), (4.3, -10), (7.6, -13), (8.1, 6), (T, 0)]
        table = self.between((0, self.rest)) | {f: [(t, self.rest.get(f, 0) + v * .55) for t, v in look] for f in ("neck_yaw", "head_yaw")}

        def live(t, b):
            self.alive(b, t, 1.0, 5.0)
            down = bump(t, 4.0, 4.7, 7.1, 7.9)
            b.neck -= 47 * down
            b.head -= 10 * down
            b.chest -= 5 * down
            for at, s in ((4.95, 1), (5.75, -1), (6.4, 1)):                                                     # takes hold, pushes it in
                b.jaw += 9 * bump(t, at - .22, at - .08, at - .02, at + .12)
                b.head_roll += 9 * s * bump(t, at, at + .16, at + .24, at + .5)
                b.neck -= 4 * bump(t, at, at + .14, at + .22, at + .45)
            b.ear_l_yaw += 20 * bump(t, .3, .45, 1.6, 2.1)
            b.ear_r_yaw += 22 * bump(t, 2.5, 2.7, 3.4, 3.9)
            b.ear_l += 18 * bump(t, 8.3, 8.38, 8.4, 8.6)
        lids = lambda t: max(bump(t, a, a + .10, a + .13, a + .30) for a in (.62, 2.42, 5.4, 7.7, 9.1))
        return self.act("nest_rest", T, table, live, self.lying("rest"), self.tip("rest", T), lids, True, moments=[D(kind="exhale", at=2.6, strength=.25), *(D(kind="click", at=t, strength=.4) for t in (4.95, 5.75, 6.4)), D(kind="exhale", at=8.0, strength=.25)])

    def threat(self, b, t, T, much=lambda t: 1.0):
        """Somebody came near: head low and pushed at them, bill open, a hiss; the whole front sways."""
        w = 2 * math.pi / T
        m = much(t)
        self.alive(b, t, 1.2 * m, T / 2)
        b.neck_yaw += 7 * m * math.sin(w * t)
        b.head_yaw -= 4 * m * math.sin(w * t - .3)
        b.chest_yaw += 2.5 * m * math.sin(w * t + .2)
        b.x += .02 * m * math.sin(w * t)

    def lashes(self, round_, much=lambda t: 1.0):
        """The tail on the ground, its last third swept from side to side; `round_` says how many times it has gone round."""
        heads, highs = self.tail["rest"]
        return lambda t: [h + much(t) * (n / 11) ** 1.5 * 26 * (math.sin(2 * math.pi * round_(t) - .16 * n) - math.sin(-.16 * n)) for n, h in enumerate(heads)], lambda t: highs

    def shields_in(self, T=1.25):
        g = self.guard
        up = {k: self.rest.get(k, 0) + (g.get(k, 0) - self.rest.get(k, 0)) * 1.06 for k in {*g, *self.rest}}
        table = self.between((0, self.rest), (.06, self.rest), (.62, {**up, "neck": g["neck"] + 13, "head": g["head"] - 6}), (1.0, {**g, "neck": g["neck"] - 4}), (T, g))
        go = at_home.GO["nest_shield_in"]
        feet = {k: {"x": [(0, PLANTED[k][0] * self.rig.legs[k].side)], "z": [(0, PLANTED[k][1])]} for k in go}
        limbs = self.lying("rest") | {k: (Curve([(0, 1), (a, 1), (b, 0), (T, 0)]), [(0, self.ways["rest"][k])]) for k, (a, b) in go.items()}

        def live(t, b):
            self.threat(b, 0, 4.0, lambda _: smooth(t, .4, T))
            b.jaw += 27 * smooth(t, .30, .62)
            b.ear_l += 18 * smooth(t, .04, .3)
            b.ear_r += 18 * smooth(t, .08, .34)
        return self.act("nest_shield_in", T, table, live, limbs, self.lashes(lambda t: 1.3 * t, lambda t: bump(t, .1, .4, .7, 1.2)), None, feet=feet, steps=[("rf", .52, .5), ("lf", .66, .5)], moments=[D(kind="open", at=.28, strength=1.0), D(kind="exhale", at=.55, strength=.9)])

    def shields(self, T=4.0):
        feet = {k: {"x": [(0, PLANTED[k][0] * self.rig.legs[k].side)], "z": [(0, PLANTED[k][1])]} for k in ("lf", "rf")}
        limbs = {k: v for k, v in self.lying("rest").items() if k in ("lh", "rh")}

        def live(t, b):
            self.threat(b, t, T)
            lunge = bump(t, 1.30, 1.62, 1.95, 2.6)                                                                # once it makes itself longer still
            b.neck -= 9 * lunge
            b.head += 7 * lunge
            b.z += .035 * lunge
            b.jaw += 27 - 15 * bump(t, .35, .75, 1.0, 1.4) + 9 * lunge - 15 * bump(t, 2.7, 3.1, 3.3, 3.75)
            b.ear_l += 18
            b.ear_r += 18
        return self.act("nest_shield", T, self.between((0, self.guard)), live, limbs, self.lashes(lambda t: 2 * t / T), None, True, feet=feet, moments=[D(kind="exhale", at=1.4, strength=.9), D(kind="exhale", at=3.4, strength=.5)])

    def folds(self, T=2.0):
        """They have backed off and there is meat: the wings come in, it gets up and goes down to it, the right talons on it."""
        g, eat = self.guard, self.eat
        high = {k: g.get(k, 0) + (eat.get(k, 0) - g.get(k, 0)) * .55 for k in {*g, *eat}} | {"neck": g["neck"] + 10, "head": g["head"] - 14}
        table = self.between((0, g), (.10, g), (.85, high), (1.62, {**eat, "neck": eat["neck"] + 5}), (T, eat))
        z = lambda k, *q: [(t, v) for t, v in q]
        side = {k: self.rig.legs[k].side for k in self.rig.legs}
        feet = {}
        for k, (a, b) in D(rf=(.95, 1.42), lf=(.55, .92)).items():
            m = a + .16 * (b - a)                                                                                 # first up, then ahead
            feet[k] = {"x": [(0, PLANTED[k][0] * side[k]), (m, PLANTED[k][0] * side[k]), (b, AT_MEAT[k][0] * side[k])], "z": [(0, PLANTED[k][1]), (m, PLANTED[k][1]), (b, AT_MEAT[k][1])],
                       "y": [(0, 0), (a, 0), (a + .36 * (b - a), .085), (b, .035 if k == "rf" else 0)], "pitch": [(0, 0), (a, 0), (a + (b - a) * .4, -8), (b, 0)]}
        go = at_home.HIND["nest_fold"]
        for k in go:
            feet[k] = {"x": [(0, AT_MEAT[k][0] * side[k])], "z": [(0, AT_MEAT[k][1])]}
        limbs = {k: (Curve([(0, 1), (a, 1), (b, 0), (T, 0)]), [(0, self.ways["rest"][k])]) for k, (a, b) in go.items()}

        def live(t, b):
            self.threat(b, 0, 4.0, lambda _: 1 - smooth(t, .05, .9))
            self.alive(b, t, .7 * smooth(t, .5, 1.5), T)
            b.jaw += 27 * (1 - smooth(t, .08, .55))
            b.ear_l += 18 * (1 - smooth(t, .3, 1.0))
            b.ear_r += 18 * (1 - smooth(t, .4, 1.1))
            b.head_roll += 9 * bump(t, .55, .85, 1.05, 1.4)                                                       # it tilts its head at the meat
        tail = (*self.tails((.2, "rest"), (T - .1, "stand")), lambda t: 1 - smooth(t, .7, T - .1))
        return self.act("nest_fold", T, table, live, limbs, tail, None, feet=feet, steps=[("lf", .92, .3), ("rh", 1.05, .25), ("lh", 1.25, .25), ("rf", 1.42, .35)], hangs=(lambda t: smooth(t, .7, T - .05),), moments=[D(kind="close", at=.42, strength=.8), D(kind="exhale", at=.7, strength=.4)])

    def eats(self, T=5.0):
        """The right talons hold it down, the bill tears upward, and it goes back into the throat."""
        side = {k: self.rig.legs[k].side for k in self.rig.legs}
        feet = {k: {"x": [(0, x * side[k])], "z": [(0, z)], **({"y": [(0, .035)]} if k == "rf" else {})} for k, (x, z) in AT_MEAT.items()}

        def live(t, b):
            self.alive(b, t, .7, T / 2)
            for at, s in ((.12, 1), (.98, -1), (1.86, 1)):
                grip, pull = bump(t, at, at + .13, at + .18, at + .30), bump(t, at + .26, at + .56, at + .62, at + .88)
                b.jaw += 15 * grip
                b.neck += 15 * pull
                b.head += 10 * pull
                b.y += .02 * pull
                b.pitch += 2 * pull
                b.head_roll += s * 12 * pull
                b.neck_yaw += s * 5 * pull
            at_home.swallows(b, t, 2.70, 4.95, .74, 6)
            b.ear_l_yaw += 20 * bump(t, 1.0, 1.2, 1.7, 2.0)
            b.ear_r_yaw += 20 * bump(t, 3.0, 3.2, 3.8, 4.2)
        swings = lambda t, n: 2.6 * math.sin(2 * math.pi * t / T - .25 * n) - 2.6 * math.sin(-.25 * n)
        return self.act("eat_meat", T, self.between((0, self.eat)), live, {}, None, None, True, feet=feet, moments=[*(D(kind=k, at=round(t + d, 2), strength=.8) for t in (.12, .98, 1.86) for k, d in (("bite", .24), ("graze_pull", .34))), *(D(kind="chew", at=t, strength=.5) for t in (3.72, 4.14)), D(kind="exhale", at=4.6, strength=.3)], hangs=(lambda t: 1.0, swings))

    # -- the shoulder
    def feet_dip(self, spans, T, back=False):
        out = {}
        for k, (a, b) in spans.items():
            x, z = AT_DIP[k]
            p, q = (0.0, self.feet[k]), (x * self.rig.legs[k].side, z)
            m = a + .16 * (b - a)                                                                                 # first up, then over
            out[k] = {"x": [(0, p[0]), (m, p[0]), (b, q[0])], "z": [(0, p[1]), (m, p[1]), (b, q[1])], "y": [(0, 0), (a, 0), (a + .42 * (b - a), .075), (b, 0)], "pitch": [(0, 0), (a, 0), (a + (b - a) * .3, 20), (b, 0)]}
        return out

    def lowers(self, T=1.6):
        st, dip = self.stand, self.dip
        glance = {**{k: st.get(k, 0) + (dip.get(k, 0) - st.get(k, 0)) * .3 for k in {*st, *dip}}, "neck_yaw": 30, "head_yaw": 20}
        table = self.between((0, st), (.08, st), (.55, glance), (1.32, {**dip, "y": dip.get("y", 0) - .012}), (T, dip))
        a, b = at_home.GO["dip_in"]["lf"]
        limbs = {"lf": (Curve([(0, 0), (a, 0), (b, 1), (T, 1)]), [(0, self.ways["dip"]["lf"])])}
        feet = {"lf": {"z": [(0, self.feet["lf"])]}} | self.feet_dip(D(rf=(.22, .56), lh=(.62, .92), rh=(.95, 1.25)), T)

        def live(t, q):
            self.alive(q, t, .8, T)
            q.jaw += 4 * bump(t, .5, .7, .8, 1.0)
        return self.act("dip_in", T, table, live, limbs, None, None, feet=feet, steps=[("rf", .56, .25), ("lh", .92, .2), ("rh", 1.25, .2)], hangs=(lambda t: 1.0,), moments=[D(kind="exhale", at=1.1, strength=.5)])

    def dips(self, T=6.0):
        """It holds still for them: looks round at them over its left shoulder, once ahead, and once it nudges the air towards its own back: up with you."""
        limbs = {"lf": (lambda t: 1.0, [(0, self.ways["dip"]["lf"])])}
        feet = {k: {"x": [(0, x * self.rig.legs[k].side)], "z": [(0, z)]} for k, (x, z) in AT_DIP.items()}

        def live(t, b):
            self.alive(b, t, 1.0, T / 2)
            ahead, nod = bump(t, 2.6, 2.85, 3.7, 4.0), bump(t, 4.6, 4.95, 5.05, 5.6)
            b.neck_yaw -= 36 * ahead - 8 * nod
            b.head_yaw -= 34 * ahead - 9 * nod
            b.neck += 5 * ahead + 5 * nod
            b.head += 7 * nod
            b.head_roll += 7 * bump(t, .9, 1.1, 1.9, 2.15)
            b.jaw += 4 * bump(t, 4.8, 4.95, 5.0, 5.2)
            b.ear_l_yaw += 18 * bump(t, .4, .6, 1.4, 1.8)
            b.ear_r_yaw += 18 * bump(t, 2.8, 3.0, 3.5, 3.9)
        lids = lambda t: max(bump(t, a, a + .10, a + .13, a + .30) for a in (.95, 2.62, 3.72, 5.1))
        swings = lambda t, n: 3.0 * math.sin(2 * math.pi * t / T * 2 - .25 * n) - 3.0 * math.sin(-.25 * n)
        return self.act("dip", T, self.between((0, self.dip)), live, limbs, None, lids, True, feet=feet, moments=[D(kind="exhale", at=1.2, strength=.3), D(kind="exhale", at=4.2, strength=.3)], hangs=(lambda t: 1.0, swings))

    def gives_up(self, T=2.6):
        """Nobody came: it lets itself down the rest of the way and lies at its nest again."""
        rest, dip = self.rest, self.dip
        near = {k: dip.get(k, 0) + (rest.get(k, 0) - dip.get(k, 0)) * .7 for k in {*dip, *rest}} | {"neck_yaw": 0, "head_yaw": 0}
        table = self.between((0, dip), (.10, dip), (1.35, near), (T - .4, {**rest, "y": rest.get("y", 0) - .006}), (T, rest))
        go, go_ = D(rf=at_home.GO["dip_out"]["rf"], **at_home.HIND["dip_out"]), at_home.GO["dip_out"]["lf"]
        limbs = {"lf": (lambda t: 1.0, [(0, self.ways["dip"]["lf"]), (go_[0], self.ways["dip"]["lf"]), (go_[1], self.ways["rest"]["lf"])])} | {k: (Curve([(0, 0), (a, 0), (b, 1), (T, 1)]), [(0, self.ways["rest"][k])]) for k, (a, b) in go.items()}
        feet = {k: {"x": [(0, x * self.rig.legs[k].side)], "z": [(0, z)]} for k, (x, z) in AT_DIP.items()}
        tail = (*self.tails((.4, "stand"), (T - .1, "rest")), lambda t: smooth(t, .3, 1.3))
        return self.act("dip_out", T, table, lambda t, b: self.alive(b, t, .8, T), limbs, tail, None, feet=feet, hangs=(lambda t: 1 - smooth(t, .1, 1.1),), moments=[D(kind="exhale", at=.4, strength=.5), D(kind="bodyfall", at=1.5, strength=.25)])

    def clips(self):
        return D(nest_rest=self.rests, nest_shield_in=self.shields_in, nest_shield=self.shields, nest_fold=self.folds, eat_meat=self.eats, dip_in=self.lowers, dip=self.dips, dip_out=self.gives_up)


NAMES = ("nest_rest", "nest_shield_in", "nest_shield", "nest_fold", "eat_meat", "dip_in", "dip", "dip_out")


@functools.lru_cache
def nest(rig):
    h = at_home.house(rig, str(MODEL))
    s = lambda q: {k: v[0][1] for k, v in at_home.cat().C.trunk(rig, [(0, q)]).items()}
    n = Nest.__new__(Nest)
    n.__dict__.update(h.__dict__)
    n.ways = {**h.ways, "dip": D(h.ways["rest"], lf=KNEELS)}
    n.guard = s(D(GUARD[0], head=2.0)) | GUARD[1]
    eat, ahead = home.lips(rig, EAT, at_home.MOUTH, HIGH)
    n.eat = {**eat, "z": eat.get("z", 0) + MEAT - ahead, **{k: h.stand[k] for k in ("tail_yaw", "tail", "tail_curl")}}
    n.dip = s(DIP[0]) | DIP[1] | D(neck_yaw=34, head_yaw=30) | {k: h.stand[k] for k in ("tail_yaw", "tail", "tail_curl")}
    n.poses = D(rest=h.rest, sleep=h.sleep, dip=n.dip)
    ground.OPEN.update(WINGS)
    ground.SHAKE.update(SHAKES)
    return n


def one(name, rig):
    clip = nest(rig).clips()[name]()
    clip.name, clip.gait = name, None
    S = smooth
    lies = D(nest_rest=(1, 1), nest_shield_in=(lambda t: 1 - S(t, .16, .60), lambda t: 1 - S(t, .06, .46)), dip_in=(lambda t: S(t, .6, 1.3), 0), dip=(1, 0), dip_out=(1, lambda t: S(t, .75, 1.45))).get(name)
    if lies:                                                                                                     # talons of a foot that lies are half shut
        clip.grip = {k: (lambda t, w=w: {"stand": 1, "loose": .5 * (w(t) if callable(w) else w)}) for k, w in zip(("lf", "rf"), lies)}
    holds = D(nest_fold=lambda t: .45 * S(t, 1.30, 1.62), eat_meat=lambda t: .45 + .25 * max(bump(t, a + .2, a + .5, a + .62, a + .9) for a in (.12, .98, 1.86))).get(name)
    if holds:                                                                                                    # the right talons shut on the meat
        clip.grip = D(rf=lambda t: {"stand": 1 - min(holds(t), .45), "fist": holds(t)}, lf=lambda t: {"stand": 1})
    return talons.over(rig, closed.over(rig, clip))


# ------------------------------------------------------------------------------------------------------------------------- it misses the ledge
MISSES, PHASE = 2.6, 1.2                                           # seconds; where in its beat the hard flapping comes in, so that the wings go on from the hover's


def circle_back(rig):
    """Out of the hovering before a ledge: the talons go up and out and shut on nothing. It throws itself back off the rock, beats hard, up and away, its eyes on the ledge, and is flying again."""
    import air
    import strike
    from pegasus import fly, swoop
    S, T = smooth, MISSES
    hard, away = (lambda t: S(t, .26, .85)), (lambda t: S(t, 1.75, T))

    def make(t):
        q = swoop.over(air.settled(rig, "hover", t, 0, 0), air.settled(rig, "flap_hard", t + PHASE, 0, 1), *[hard(t)] * 9)
        q = swoop.over(q, air.settled(rig, "flap", t - T, 0, 0), *[away(t)] * 9)
        grabs, back, looks = bump(t, .0, .20, .28, .52), bump(t, .24, .52, .66, 1.25), bump(t, .55, .95, 1.45, 2.2)
        b = q.b
        b.pitch += 5 * grabs + 11 * back
        b.z += .10 * grabs - .16 * back
        b.y += -.05 * grabs + .06 * back
        b.loin += 9 * grabs - 6 * back
        b.chest += -7 * grabs + 5 * back
        b.neck += -15 * grabs + 10 * back - 9 * looks
        b.head += -8 * grabs - 14 * back - 12 * looks
        b.neck_yaw += 8 * looks
        b.head_yaw += 13 * looks
        b.jaw += 7 * grabs + 21 * bump(t, .60, .74, 1.02, 1.30)                                                # and it says what it thinks of it
        b.ear_l += 20 * bump(t, .1, .3, .9, 1.5)
        b.ear_r += 20 * bump(t, .14, .34, .9, 1.5)
        for V, g in ((q.L, 0.0), (q.R, .02)):
            fly.add(V, sweep=-12 * bump(t, .22 + g, .42 + g, .56 + g, .95 + g), twist=11 * bump(t, .22 + g, .44 + g, .6 + g, 1.0 + g), fan=.07 * back, thumb=9 * back)
        for k in q.legs:
            n = D(lf=0., rf=.09, lh=.05, rh=.11)[k]
            if k[1] == "f":
                h = fly.blend(q.legs[k], strike.THROWN[k], S(t, -.02 + n, .20 + n))
                q.legs[k] = fly.blend(fly.blend(h, strike.TORN[k], S(t, .34 + n, .62 + n)), q.legs[k], S(t, .95 + n, 1.7 + n))
            else:
                q.legs[k] = fly.blend(q.legs[k], strike.THROWN[k], bump(t, .02 + n, .26 + n, .36 + n, .95 + n))
        q.tail += -16 * grabs + 14 * back
        q.swish += 9 * bump(t, .35, .7, .9, 1.5)
        q.steady = None
        return q
    frames, seen = air.played(rig, make, T)
    a, b, c = (air.order(rig, *k) for k in (("hover", 0, 0), ("flap_hard", 0, 1), ("flap", 0, 0)))
    orders = [[(x + (y - x) * hard(i / 60)) * (1 - away(i / 60)) + z * away(i / 60) for x, y, z in zip(a, b, c)] for i in range(len(seen))]
    snap = lambda n, o: strike.hold([(-1, D(open=o, loose=1 - o)), (0, D(open=o, loose=1 - o)), (.11 + n, D(open=1.15)), (.24 + n, D(open=1.15)), (.31 + n, D(fist=1.0)), (.62 + n, D(fist=.9)), (1.1, D(loose=.7, fist=.3)), (9, D(loose=1.0))])
    return talons.over(rig, air.clip("circle_back", air.rocked(frames, seen, orders), False, D(lf=snap(0.0, .35), rf=snap(.09, .2975))), None)


MAKES = {n: functools.partial(one, n) for n in NAMES} | D(circle_back=circle_back)
