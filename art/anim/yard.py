# SPDX-License-Identifier: MIT
"""The horse by day in the yard, with others and by itself. Nobody sits on it.

  greet       4.4 s   nose to nose with another one that plays the same clip: it stretches out, smells a hand's breadth away, touches, blows, takes the head back
  groom_in    2.2 s   side by side with another one, facing the other way: the neck goes over to its withers; groom (loop) nibbles there; groom_out takes it back
  play        3.6 s   tosses its head, hops with the forehand, then with the croup
  shake       2.8 s   shakes itself from the ears to the tail
  roll        10.6 s  smells the ground, goes down, rolls over its right side onto its back, rubs it, comes back and gets up

NOSE is where the lips are as two greet; NIBBLES where they are on the other one's withers. Both are written so that the same clip fits on both sides: the other one stands turned by 180 degrees.
Every clip begins and ends as the horse stands (idle), the grooming loop in itself.

  python3 art/anim/yard.py HORSE.glb OUT.glb [names]     as art/anim/resting.py, then armour_joints.py and eyes_shut.py"""
import math
import sys
from pathlib import Path

import numpy as np

if __name__ == "__main__":
    sys.path[:0] = [str(Path(__file__).resolve().parents[1])]
import resting as S
import rig as R
from act import Act, Curve
from follow import Style
from kit import body as B
from kit.clip import drift, flick
from kit.space import at as place_at
from rig import bump, smooth

TAU = 2 * math.pi
U = dict(neck=-2, x=.002, loin_roll=.5, roll=-.03)                 # how it stands (idle)
NOSE = (.095, 1.66, 2.46)
NIBBLES = (.86, 2.10, 1.86)
TOUCH = (1.75, 2.95)                                              # seconds: the noses are together


def through(T, *poses, **own):
    """Trunk keys through whole poses at their seconds; `own`: the keys of a field that goes its own way."""
    names = {k for _, p in poses for k in p}
    return {**{k: [(t, p.get(k, 0.0)) for t, p in poses] for k in names}, **own}


def mixed(a, b, q):
    return {k: a.get(k, 0.0) + (b.get(k, 0.0) - a.get(k, 0.0)) * q for k in {*a, *b}}


def stood(cl, b, t, seed, keen, flicks=(), T=8.0):
    """Ears and height of a horse on its feet: at both ends as idle has them; keen: how much they point ahead."""
    b.y += cl.STAND
    o = R.Trunk()
    cl.ears(o, 0, 8.0, 2, 0, 8)
    for k in ("ear_l", "ear_r", "ear_l_yaw", "ear_r_yaw"):
        setattr(b, k, getattr(b, k) + getattr(o, k))
    w = [S.home(drift(T, seed + i, 1.0, (2, 3, 5))) for i in (0, 1)]
    b.ear_l += -13 * keen + 1.2 * w[0](t)
    b.ear_r += -13 * keen + 1.2 * w[1](t)
    b.ear_l_yaw += -13 * keen + 4 * w[0](t)
    b.ear_r_yaw += -13 * keen + 4 * w[1](t)
    for at, s in flicks:
        q = flick(t, at)
        setattr(b, f"ear_{s}_yaw", getattr(b, f"ear_{s}_yaw") + 36 * q)
        setattr(b, f"ear_{s}", getattr(b, f"ear_{s}") + 11 * q)


# ------------------------------------------------------------------------------------------------------------------------------------- with another one
def greet(rig, cl):
    T, (a, z) = 4.4, TOUCH
    body = dict(neck=-28, head=20, crest=-10, chest=-7, pitch=-2.0, y=-.018, z=.12, x=-.006, loin=1.0)
    D = S.solved(rig, cl, body, NOSE)
    near = S.solved(rig, cl, dict(body, z=.085, crest=-4), np.array(NOSE) - (0, -.035, .13))
    proud = dict(neck=5, crest=11, head=-9, z=.015, x=.004, loin_roll=.8)              # first it makes itself tall
    keys = through(T, (0, U), (.42, proud), (1.12, near), (1.40, near), (a, D), (2.35, mixed(D, near, .10)), (z, D), (3.35, mixed(D, proud, .62)), (3.85, mixed(U, proud, .22)), (T, U))

    def live(t, b):
        keen = bump(t, .05, .35, 3.0, 3.9)
        stood(cl, b, t, 201, keen, ((2.62, "r"), (3.62, "l")))
        cl.breathe(b, math.sin(TAU * t / 2.2), .8)
        smell = bump(t, .95, 1.15, 2.75, 2.95)
        b.breath += 1.5 * smell * math.sin(TAU * t / .29)
        b.head += .8 * smell * math.sin(TAU * t / .29 - .6)
        on = bump(t, a - .05, a + .2, z - .15, z)                  # the muzzles feel each other
        b.head_yaw += 2.6 * on * math.sin(TAU * (t - a) / 1.2)
        b.neck_yaw -= 1.6 * on * math.sin(TAU * (t - a) / 1.2 - .5)
        b.head_roll += 3.0 * on * math.sin(TAU * (t - a) / 1.2 + .7)
        b.jaw += 2.2 * on * max(0.0, math.sin(TAU * t / .40))
        blow = bump(t, z + .02, z + .10, z + .16, z + .5)          # it blows and takes the head back
        b.head -= 5 * blow
        b.jaw += 1.5 * blow
    feet = cl.stand(rh={"pitch": [(1.0, 0), (1.5, 7), (2.9, 7), (3.4, 0)], "z": [(0, cl.HOME["rh"]["z"])]})
    act = Act(rig, T, keys, feet, live)
    return cl.act_clip(rig, "greet", act, False, Style(tail=lambda t: 10 * bump(t, .1, .6, 3.0, 4.0), swish=lambda t: 9 * flick(t, 2.0, 1.0) - 10 * flick(t, 2.45, 1.1)),
                       moments=[dict(kind="exhale", at=1.15, strength=.4), dict(kind="exhale", at=2.0, strength=.35), dict(kind="snort", at=round(z + .06, 3), strength=.45)])


BENT = dict(neck=-6, head=32, crest=4, chest=-3, chest_yaw=7, neck_yaw=48, neck_roll=-4, head_yaw=8, head_roll=-14, x=.045, z=.03, y=-.012, roll=-1.0, loin_roll=2.0, loin=.8)


def groomed(rig, cl, d=(0, 0, 0), **more):
    return S.solved(rig, cl, {**BENT, **{k: BENT.get(k, 0) + v for k, v in more.items()}}, np.array(NIBBLES) + d)


def nibble(b, t, w):
    """The teeth go over the skin: quick and small, in bursts."""
    b.jaw += w * (2.4 + 2.6 * math.sin(TAU * t / .30))
    b.head += w * 1.1 * math.sin(TAU * t / .30 + .9)
    b.neck += w * .35 * math.sin(TAU * t / .60)


def groom_feet(cl, T, part):
    """One hind leg rests while it grooms."""
    return cl.stand(rh=S.hip_at_rest(cl, T, 1.45)) if part == "in" else cl.stand(rh=S.hip_at_rest(cl, T, None, .35)) if part == "out" else cl.stand(rh=S.hip_at_rest(cl, T))


def dreamy(b, w):
    """What it likes: the ears hang to the sides."""
    b.ear_l += 9 * w
    b.ear_r += 6 * w
    b.ear_l_yaw += 20 * w
    b.ear_r_yaw += 15 * w


REST = dict(loin_roll=5.0, loin=1.5)


def groom(rig, cl):
    T = 8.0
    p = [groomed(rig, cl, d, **REST) for d in ((0, 0, 0), (-.01, 0, .075), (.015, -.004, .02), (0, 0, -.06), (-.01, .035, -.02))]
    keys = through(T, (0, p[0]), (1.1, p[1]), (1.9, p[2]), (3.0, p[3]), (3.9, p[3]), (4.5, p[4]), (5.3, p[4]), (5.9, p[1]), (7.1, p[2]), (T, p[0]))

    def live(t, b):
        stood(cl, b, t, 211, 0, ((2.6, "l"), (4.9, "r"), (5.1, "r")))
        dreamy(b, 1)
        cl.breathe(b, math.sin(TAU * t / 4), .8)
        rest = bump(t, 3.9, 4.25, 5.3, 5.75)                       # it stops, chews, breathes out, and goes on
        nibble(b, t, (1 - rest) * (.55 + .45 * math.sin(TAU * t / 1.6) ** 2))
        b.jaw += 3.0 * rest * max(0.0, math.sin(TAU * t / .5))
        b.head_roll += 2.5 * (1 - rest) * math.sin(TAU * t / 2.0)
    act = Act(rig, T, keys, groom_feet(cl, T, "loop"), live)
    return cl.act_clip(rig, "groom", act, True, Style(tail=0, swish=lambda t: 11 * flick(t, 3.4, 1.0) - 12 * flick(t, 3.9, 1.1)),
                       moments=[dict(kind="graze_pull", at=q, strength=.15) for q in (.7, 2.3, 6.4)] + [dict(kind="exhale", at=4.6, strength=.4)])


def groom_in(rig, cl):
    T = 2.2
    D = groomed(rig, cl, **REST)
    over = groomed(rig, cl, (-.06, .13, .03), neck_yaw=-2)             # over the back first, then down onto it
    keys = through(T, (0, U), (.30, mixed(U, dict(U, neck=6, head=-4, neck_yaw=9, head_yaw=7), 1)), (1.35, over), (1.85, D), (T, D))
    keys["loin_roll"], keys["loin"] = [(0, .5), (1.4, -1.0), (2.05, 5.0), (T, 5.0)], [(0, 0), (1.4, .6), (2.05, 1.5), (T, 1.5)]

    def live(t, b):
        s = smooth(t, 1.2, T)
        stood(cl, b, t, 221, .9 * bump(t, .05, .3, .9, 1.5))
        dreamy(b, s)
        cl.breathe(b, math.sin(TAU * t / T), .8)
        nibble(b, t, .55 * smooth(t, 1.75, T))
        b.jaw += .0
    act = Act(rig, T, keys, groom_feet(cl, T, "in"), live)
    return cl.act_clip(rig, "groom_in", act, False, Style(tail=0), steps=[("rh", 1.95, .2)], moments=[dict(kind="exhale", at=1.3, strength=.35)])


def groom_out(rig, cl):
    T = 2.0
    D = groomed(rig, cl, **REST)
    off = groomed(rig, cl, (-.08, .14, .04), neck_yaw=-2)
    keys = through(T, (0, D), (.45, off), (1.35, dict(U, neck=5, head=-3, neck_yaw=-3)), (T, U))
    keys["loin_roll"], keys["loin"] = [(0, 5.0), (.35, 5.2), (.95, -.6), (T, .5)], [(0, 1.5), (.35, 1.5), (.95, .3), (T, 0)]

    def live(t, b):
        stood(cl, b, t, 231, .7 * bump(t, .5, .9, 1.3, 1.9))
        dreamy(b, 1 - smooth(t, .1, .8))
        cl.breathe(b, math.sin(TAU * t / T), .8)
        nibble(b, t, .55 * (1 - smooth(t, 0, .25)))
        b.jaw += 3.0 * bump(t, .7, .9, 1.4, 1.8) * max(0.0, math.sin(TAU * t / .5))
    act = Act(rig, T, keys, groom_feet(cl, T, "out"), live)
    return cl.act_clip(rig, "groom_out", act, False, Style(tail=0), steps=[("rh", .85, .2)], moments=[dict(kind="snort", at=1.0, strength=.3)])


# ------------------------------------------------------------------------------------------------------------------------------------- by itself
def play(rig, cl):
    T = 3.6
    keys = dict(
        pitch=[(0, 0), (.42, -2.6), (.62, 1.0), (.96, 15.5), (1.16, 10.5), (1.36, -2.0), (1.66, -10.5), (1.90, -8.5), (2.14, .8), (2.40, -.6), (2.8, 0), (T, 0)],
        y=[(0, 0), (.42, -.075), (.62, -.02), (.96, .175), (1.16, .115), (1.36, -.035), (1.66, .115), (1.90, .085), (2.14, -.055), (2.45, .008), (2.8, 0), (T, 0)],
        z=[(0, 0), (.42, -.05), (.96, -.02), (1.36, .05), (1.7, .04), (2.14, .0), (2.8, 0), (T, 0)], x=[(0, .002), (.42, -.02), (1.0, .03), (1.6, .035), (2.2, -.02), (2.8, .002), (T, .002)],
        yaw=[(0, 0), (.42, -2), (1.0, 5), (1.45, 6), (1.8, -3), (2.2, -4), (2.9, 0), (T, 0)], roll=[(0, -.03), (.9, -4), (1.4, 0), (1.75, 5), (2.15, 0), (T, -.03)],
        loin=[(0, 0), (.42, 7), (.9, 5), (1.36, 2), (1.68, -6), (2.0, 4), (2.4, 0), (T, 0)], loin_yaw=[(0, 0), (1.35, 0), (1.72, 9), (2.1, 1), (2.5, 0), (T, 0)], loin_roll=[(0, .5), (1.36, 0), (1.72, 9), (2.12, -1), (T, .5)],
        neck=[(0, -2), (.24, 5), (.46, -13), (.80, 11), (1.04, 4), (1.30, -30), (1.52, -34), (1.92, 9), (2.16, 1), (2.42, 10), (2.72, -8), (2.98, 4), (3.3, -3), (T, -2)],
        crest=[(0, 0), (.46, 14), (.8, 4), (1.3, 6), (1.9, 6), (2.7, 6), (T, 0)], head=[(0, 0), (.26, -9), (.48, 11), (.76, -12), (1.05, 3), (1.34, 10), (1.66, 4), (1.95, -13), (2.2, 8), (2.46, -12), (2.74, 8), (3.02, -4), (T, 0)],
        neck_yaw=[(0, 0), (.42, -8), (.9, 16), (1.36, 20), (1.85, -17), (2.2, -14), (2.55, 9), (2.95, -4), (T, 0)], head_yaw=[(0, 0), (.36, -9), (.8, 13), (1.28, 8), (1.75, -14), (2.15, 5), (2.5, 9), (2.9, -4), (T, 0)],
        neck_roll=[(0, 0), (.9, -7), (1.36, -5), (1.9, 8), (2.4, -6), (2.9, 2), (T, 0)], head_roll=[(0, 0), (.8, -10), (1.3, 7), (1.85, 13), (2.2, -11), (2.6, 9), (3.0, -4), (T, 0)], chest=[(0, 0), (.46, -5), (.9, 3), (1.4, -7), (1.9, 1), (T, 0)])
    P = cl.R_PASTERN

    def hop(k, off, on, up, ahead, curl, r, bend=0.0):
        z, m = cl.HOME[k]["z"], (off + on) / 2
        return dict(z=[(0, z)], pitch=[(off - .13, 0), (off, 30), (on - .05, 0)], load=[(0, P(k)), (.18, P(k)), (off - .14, P(k) + 9), (off, P(k) - 16), (on - .03, P(k) - 10), (on + .09, P(k) + 17), (on + .34, P(k) + 2), (on + .6, P(k))],
                    free=[(off - .02, 0), (off + .16, 1), (on - .14, 1), (on, 0)], fy=[(off, 0), (m - .04, up), (on - .03, .02)], fz=[(off, z), (m, z + ahead), (on, z)], fx=[(off, 0), (m, bend), (on, 0)], curl=[(off, 0), (m - .04, curl), (on - .04, 0)], r=[(off, 0), (m - .05, r), (on - .02, 0)])
    feet = cl.stand(lf=hop("lf", .60, 1.31, .30, .10, 52, 1.7), rf=hop("rf", .66, 1.39, .24, .17, 40, 1.5), lh=hop("lh", 1.40, 2.08, .17, -.20, 34, 0), rh=hop("rh", 1.46, 2.17, .22, -.10, 30, 0, .02))

    def live(t, b):
        pin = bump(t, 1.15, 1.35, 1.8, 2.1)
        stood(cl, b, t, 241, .9 * bump(t, .05, .25, 1.0, 1.25) + .8 * bump(t, 2.1, 2.3, 2.8, 3.4), ((2.95, "l"),))
        b.ear_l += 26 * pin
        b.ear_r += 24 * pin
        cl.breathe(b, math.sin(TAU * t / .9), .9)
        b.jaw += 1.8 * bump(t, 1.9, 2.0, 2.3, 2.5)
    act = Act(rig, T, keys, feet, live, soft=.035, clear=True)
    return cl.act_clip(rig, "play", act, False, Style(tail=lambda t: 46 * bump(t, .25, .75, 2.3, 3.3), swish=lambda t: 16 * bump(t, .5, .9, 2.2, 3.0) * math.sin(TAU * t / 1.3)),
                       steps=[("lf", 1.31, .55), ("rf", 1.39, .6), ("lh", 2.08, .55), ("rh", 2.17, .6)],
                       moments=[dict(kind="snort", at=.70, strength=.7), dict(kind="exhale", at=1.35, strength=.6), dict(kind="snort", at=2.3, strength=.5)])


def shakes(b, t, a, z, k=1.0):
    """From the ears over the neck and the back to the croup: each part a little later, and a little slower to stop."""
    f = TAU / .232
    w = lambda late, d=.22: k * bump(t, a + late, a + late + d, z + late - .55, z + late)
    b.head_roll += 15 * w(0) * math.sin(f * t)
    b.neck_roll += 13 * w(.05) * math.sin(f * t - .9)
    b.head_yaw += 5 * w(0) * math.sin(f * t + 1.2)
    b.neck_yaw += 3 * w(.05) * math.sin(f * t - .2)
    b.ear_l_yaw += 34 * w(0) * math.sin(f * t + .4)
    b.ear_r_yaw -= 34 * w(0) * math.sin(f * t + .4)
    b.ear_l += 14 * w(0) * math.sin(f * t - .6)
    b.ear_r -= 14 * w(0) * math.sin(f * t - .6)
    b.jaw += w(0) * (1.6 + 1.2 * math.sin(2 * f * t))
    b.chest_roll += 3.2 * w(.16) * math.sin(f * t - 1.9)
    b.roll += 2.5 * w(.22, .28) * math.sin(f * t - 2.6)
    b.x += .012 * w(.22, .28) * math.sin(f * t - 2.2)
    b.loin_roll += 5.5 * w(.38, .3) * math.sin(f * t - 3.7)
    b.loin_yaw += 1.6 * w(.38, .3) * math.sin(f * t - 3.2)


def shake(rig, cl):
    T = 2.8
    low = dict(neck=-21, head=9, crest=-6, chest=-5, y=-.03, z=.05, pitch=-1.2, loin=2, x=0, loin_roll=0)
    keys = through(T, (0, U), (.18, dict(U, neck=1)), (.55, low), (1.75, dict(low, neck=-17)), (2.35, dict(U, neck=3, head=-3)), (T, U))

    def live(t, b):
        stood(cl, b, t, 251, .4 * bump(t, 2.0, 2.2, 2.4, 2.75))
        cl.breathe(b, math.sin(TAU * t / T * 2), .9)
        shakes(b, t, .34, 1.98)
    act = Act(rig, T, keys, cl.stand(), live)
    return cl.act_clip(rig, "shake", act, False, Style(tail=8, swish=lambda t: 13 * bump(t, .8, 1.2, 1.9, 2.4) * math.sin(TAU * t / .464 - 1.2)),
                       moments=[dict(kind="jingle", at=.6, strength=.5), dict(kind="snort", at=2.1, strength=.6)])


# --- the roll. Three movements that run into one another: down (of bed_down), over onto the back and back again, up (bed_up_quick)
DOWN = ((0, .15), (.9, 1.55), (1.45, 2.15), (3.10, 4.02), (4.0, 5.6))          # seconds here -> seconds of bed_down
OVER, BACK, UP = 3.0, 4.75, 7.22                                          # when it goes over, how long until it lies on its breast again, when it gets up
SIDE = dict(y=-1.265, x=-.42, z=.03, roll=88.0, loin=4.0, neck=-16.0, crest=0.0, neck_yaw=-4.0, head=4.0, head_yaw=0.0, loin_roll=0.0)
ONBACK = dict(y=-1.44, x=-.88, z=.05, roll=178.0, loin=11.0, loin_roll=2.0, chest=-15.0, neck=-46.0, crest=-26.0, head=-2.0, neck_yaw=0.0)
HELD = dict(lf=(.03, .50, .16), rf=(-.03, .44, .10), lh=(.10, .30, .24), rh=(-.10, .36, .18))                                # on its back: how far the fetlocks are drawn up to the body
FOLDED = dict(lf=dict(r=1.2, curl=62.0), rf=dict(r=1.1, curl=52.0), lh=dict(curl=20.0), rh=dict(curl=26.0))


LOW = .19                                                                 # how high over the ground a fetlock stays


class Rolls:
    """The sum of the three acts: each adds what it moves away from lying on the breast."""

    def __init__(self, rig, cl):
        self.rig, self.seconds = rig, UP + 2.45
        keep = {}
        take = lambda *a, **k: keep.setdefault("act", a[2]) and None
        shell = type("Cl", (), {k: staticmethod(getattr(cl, k)) for k in ("breathe", "ears", "stand", "step", "R_PASTERN")} | dict(HOME=cl.HOME, STAND=cl.STAND, act_clip=staticmethod(take)))
        S.down(rig, shell)
        self.down = keep.pop("act")
        S.up(rig, shell, "bed_up_quick", 2.45, .80)
        self.up = keep.pop("act")
        self.warp = Curve(DOWN)
        k = lambda f, rows: [(0, 0.0), *((t, v) for t, v in rows), (BACK, 0.0)]
        A = S.AWAKE
        row = lambda f, *own: k(f, [(t, (p if isinstance(p, (int, float)) else p.get(f, 0.0) - A.get(f, 0.0))) for t, p in own])
        way = [(.80, SIDE), (1.42, ONBACK), (3.05, ONBACK), (3.80, SIDE)]
        self.over = {f: Curve(row(f, *way), .05) for f in {*A, *SIDE, *ONBACK} - {"roll", "neck", "head", "neck_yaw", "x"}}
        self.over["x"] = Curve([(0, 0), (.80, -.42), (1.45, -.90), (1.95, -.80), (2.45, -.93), (3.0, -.84), (3.85, -.40), (BACK, 0)], .06)
        self.over["roll"] = Curve([(0, 0), (.22, -5), (.78, 81), (1.02, 118), (1.42, 180), (1.80, 158), (2.24, 187), (2.70, 162), (3.02, 170), (3.40, 128), (3.80, 78), (4.30, 6), (4.52, -3), (BACK, 0)], .05)
        self.over["neck"] = Curve([(0, 0), (.30, 9), (.80, -14), (1.42, -53), (1.85, -46), (2.28, -55), (2.72, -47), (3.05, -49), (3.75, -20), (4.15, 12), (BACK, 0)], .05)
        self.over["head"] = Curve([(0, 0), (.80, 8), (1.42, -10), (1.85, -20), (2.28, -4), (2.72, -18), (3.05, -10), (3.8, 6), (BACK, 0)], .05)
        self.over["neck_yaw"] = Curve([(0, 0), (.30, 14), (.80, 12), (1.36, 15), (1.85, 13), (2.28, -11), (2.72, 12), (3.05, 6), (3.6, 20), (4.1, 14), (BACK, 0)], .05)
        self.over["loin_yaw"] = Curve([(0, 0), (1.42, 0), (1.90, -9), (2.34, 9), (2.80, -7), (3.2, 0), (BACK, 0)], .05)
        self.over["chest_yaw"] = Curve([(0, 0), (1.42, 0), (1.85, 6), (2.28, -6), (2.72, 5), (3.1, 0), (BACK, 0)], .05)
        self.high = Curve([(0, 0), (.25, 0), (1.05, 1), (3.35, 1), (4.05, 0), (BACK, 0)])          # 0: the legs lie where they lie on the breast; 1: drawn up to the body
        lag = dict(lf=0, rf=1.9, lh=3.3, rh=4.6)
        self.kick = lambda l, t: (.075 * math.sin(TAU * t / .92 + lag[l]), .085 * math.sin(TAU * t / .92 + lag[l] + 1.1))

    def times(self, t):
        return self.warp(t), min(max(t - OVER, 0.0), BACK), max(t - UP, 0.0)

    def pose(self, t):
        rig = self.rig
        a, m, u = self.times(t)
        b, c = self.down.body(a), self.up.body(u)
        lie = R.Trunk(**{k: v for k, v in S.AWAKE.items()})
        ear = ("ear_l", "ear_r", "ear_l_yaw", "ear_r_yaw")
        rest = self.up.body(0.0)
        for k in R.Trunk.FIELDS:
            base = getattr(lie, k) if k not in (*ear, "breath", "jaw") else getattr(rest, k)
            v = getattr(b, k) if u <= 0 else getattr(b, k) + getattr(c, k) - getattr(rest, k)
            if k in self.over:
                v += self.over[k](m)
            setattr(b, k, v)
        w = bump(m, .4, 1.1, 3.2, 4.1)
        flat = 18 * w * (1 - bump(m, .85, 1.1, 1.55, 1.9))                      # as it comes over onto its poll: pinned back they would go into the ground
        b.ear_l += flat
        b.ear_r += flat
        b.jaw += 2.5 * w * max(0.0, math.sin(TAU * t / .7))
        out, fr = B.pose_trunk(rig, b)
        info, high, back = {}, self.high(m), np.linalg.inv(fr["trunk"])
        who = self.down if u <= 0 else self.up
        for l, leg in rig.legs.items():
            h = who.channel(l, a if u <= 0 else u)
            reach = .07 * (bump(u, .34, .44, .54, .68) if l == "lf" else bump(u, .56, .68, .80, .90) if l == "rf" else 0.0)          # a forehoof that goes ahead to push it up is clear of the ground on its way
            h["y"] += reach
            St, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            if h["free"] > 0:
                p = np.array([q(a if u <= 0 else u) for q in who.ways[l]])
                if high > 0:
                    dy, dz = self.kick(l, t)
                    q = place_at(fr[leg.carries], leg.F + np.array(HELD[l]) + np.array([0, dy, dz]) * high)
                    p = p * (1 - high) + q * high
                    p[1] += smooth(high, 0, .4) * (LOW + .5 * (p[1] - LOW + math.hypot(p[1] - LOW, .06)) - p[1])         # not into the ground as it comes round
                    p[1] += .26 * high * (1 - high) * 4 * (1 if l[0] == "l" else .3)
                    for name, v in FOLDED[l].items():
                        h[name] = h[name] * (1 - high) + (v + (9 * math.sin(TAU * t / .92 + dict(lf=1, rf=3, lh=0, rh=2)[l]) if name == "curl" else 0)) * high
                p[1] += reach
                h["fx"], h["fy"], h["fz"] = place_at(np.linalg.inv(fr[leg.carries]), p) - leg.F
            if h["free"] < 1:
                info[l] = leg.keyed(out, fr[leg.carries], St, n, h)
                continue
            own = {}                                              # a leg in the air is solved as if the horse stood: the solver takes the world's up for the body's, and on its back it would bend the knees the wrong way
            info[l] = leg.keyed(own, back @ fr[leg.carries], place_at(back, St), back[:3, :3] @ n, h)
            out.update({j: fr["trunk"] @ M for j, M in own.items()})
        B.settle(rig, out, b.breath)
        return out, fr, info

    def channel(self, l, t):
        a, m, u = self.times(t)
        return self.down.channel(l, a) if u <= 0 else self.up.channel(l, u)


def roll(rig, cl):
    a = Rolls(rig, cl)
    up = [("lf", .688, .4), ("rf", .912, .4), ("rh", 1.056, .3), ("lh", 1.136, .3), ("lh", 2.064, .3), ("lf", 2.176, .3), ("rh", 2.272, .3), ("rf", 2.368, .3)]
    return cl.act_clip(rig, "roll", a, False, Style(tail=0), steps=[(k, round(UP + t, 3), s) for k, t, s in up],
                       moments=[dict(kind="exhale", at=.8, strength=.5), dict(kind="knees", at=1.95, strength=.35), dict(kind="bodyfall", at=3.02, strength=.4), dict(kind="grunt", at=OVER + 1.0, strength=.35), dict(kind="bodyfall", at=OVER + 1.4, strength=.3),
                                dict(kind="grunt", at=OVER + 2.3, strength=.3), dict(kind="bodyfall", at=OVER + 3.85, strength=.25), dict(kind="grunt", at=round(UP + .36, 3), strength=.35), dict(kind="exhale", at=round(UP + 1.44, 3), strength=.8)])


MAKERS = dict(greet=greet, groom_in=groom_in, groom=groom, groom_out=groom_out, play=play, shake=shake, roll=roll)
NAMES = tuple(MAKERS)


def one(a):
    import clips as cl
    path, name = a
    rig = R.Rig(path)
    for k, leg in rig.legs.items():
        cl._P[k] = leg.pastern
    c = MAKERS[name](rig, cl)
    c.gait = None
    return c


def build(path, names=NAMES, workers=6):
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(workers) as ex:
        built = dict(zip(names, ex.map(one, [(path, n) for n in names])))
    rig = R.Rig(path)
    S.TAILS.update({j: rig.p[j] for j in S.TAIL})
    for n, c in built.items():
        if n == "roll":
            S.eased(c, rig)
            S.spread(c, rig)
        S.laid(c)
    return built


COMMENT = S.COMMENT.replace("art/anim/resting.py", "art/anim/yard.py")


def main():
    import json
    from kit.writer import check, footfalls, write
    model, out = sys.argv[1:3]
    rig, built = R.Rig(model), build(model, tuple(sys.argv[3].split(",")) if len(sys.argv) > 3 else NAMES)
    write(model, out, built, rig, "art/anim/yard.py")
    check(out, built, rig)
    Path(out).with_name("warhorse-yard.footfalls.json").write_text(json.dumps(footfalls(built, rig, COMMENT), indent=1) + "\n", encoding="utf-8")
    print(len(built), "clips,", round(Path(out).stat().st_size / 1e6, 1), "MB")


if __name__ == "__main__":
    main()
