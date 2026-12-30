# SPDX-License-Identifier: MIT
"""The horse at home: it lies down, rests, sleeps and gets up, dozes on its feet, drinks and eats out of a trough. Nobody sits on it.

  bed_down       5.6 s   smells the straw, brings the hind legs under it, goes down on its knees and lets the croup sink to the right
  bed_rest       loop    lies on its breast, awake: breath, ears, looks about, the end of the tail
  bed_drop       3.4 s   the head sinks in two nods until the muzzle lies in the straw
  bed_sleep      loop    slow breath, an ear or a lip twitches
  bed_wake       2.0 s   the head comes up again
  bed_flat_in    3.2 s   from asleep on its breast over onto its right side; bed_flat (loop), bed_flat_out (back onto its breast)
  bed_up         4.0 s   one foreleg out, then the other, the forehand up, a push of the hind legs, a shake of the neck
  bed_up_quick   2.5 s   the same for a horse that is called
  nap_in, nap, nap_out   dozes on three legs, the right hind one rests on its toe
  drink_in, drink, drink_out                at the trough (WATER high, AWAY from its middle); drink_low_*: from the ground
  eat_trough_in, eat_trough, eat_trough_out the same trough with feed in it

All that lies begins and ends in one of three poses: awake (AWAKE), asleep on its breast (ASLEEP), flat (FLAT); all else as it stands (idle). So they follow each other without a jump, the tail too (`joined`).

  python3 art/anim/resting.py HORSE.glb OUT.glb [names]     HORSE.glb: models/warhorse.glb without the armours' joints (armour_joints.py --off on a copy).
                                                            Then art/anim/armour_joints.py OUT.glb: puts those in and makes the file small."""
import math
import sys
from pathlib import Path

import numpy as np

if __name__ == "__main__":
    sys.path[:0] = [str(Path(__file__).resolve().parents[1])]
import feeding
import follow
import rig as R
from act import Act, Curve
from follow import Style
from kit import body as B
from kit.clip import drift, flick
from kit.space import at as place_at, mat, quat, slerp
from rig import bump, smooth

TAU = 2 * math.pi
WATER, AWAY, RIM = .665, 1.86, .75                            # the trough (art/stable/pieces.py): water, how far its middle is ahead of the horse's, rim
FEED = .66
AWAKE = dict(y=-1.105, x=0.0, z=0.0, pitch=-1.5, roll=7.0, loin_roll=16.0, loin=6.0, neck=-3.0, crest=6.0, head=-3.0, neck_yaw=-6.0)
ASLEEP = dict(AWAKE, y=-1.109, neck=-56.8, crest=-22.0, head=21.2, neck_yaw=16.4, chest=-12.0)          # the lips at (.35, .15, 2.0): feeding.stretched
FLAT = dict(y=-1.265, x=-.42, z=.03, roll=86.0, loin=4.0, neck=-20.0, crest=-2.0, neck_yaw=-17.0, head=8.0, head_yaw=-5.0)
LEGS = dict(lf=(.27, .13, .70), rf=(-.24, .11, .66), lh=(.62, .150, -.10), rh=(.06, .145, -.12))           # where the fetlocks lie, in the world: the forelegs folded under the breast, both hind ones out to the left
FOLD = dict(lf=dict(r=1.12, curl=38.0), rf=dict(r=1.12, curl=38.0), lh=dict(curl=8.0), rh=dict(curl=8.0))
OUT = dict(lf=(.62, .34, 1.02), rf=(.60, .15, 1.30), lh=(.66, .38, -.55), rh=(.62, .16, -.20))              # and when it lies flat: all to its left, the upper ones off the ground
LOOSE = dict(lf=dict(r=.8, curl=22.0), rf=dict(r=.5, curl=16.0), lh=dict(curl=14.0), rh=dict(curl=10.0))


class Lying(Act):
    """An act whose free legs are told where in the world the fetlock is (ways: {leg: [(second, x, y, z), ...]}), not where it hangs from the trunk: what lies on the ground stays there while the body moves."""

    def __init__(self, rig, seconds, trunk, ways, feet=None, extra=None, soft=.05):
        super().__init__(rig, seconds, trunk, feet, extra, soft)
        self.ways = {k: [Curve([(q[0], q[i]) for q in keys], .03) for i in (1, 2, 3)] for k, keys in ways.items()}

    def pose(self, t):
        rig, b = self.rig, self.body(t)
        out, fr = B.pose_trunk(rig, b)
        info = {}
        for k, leg in rig.legs.items():
            h = self.channel(k, t)
            S, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            if k in self.ways and h["free"] > 0:
                p = np.array([c(t) for c in self.ways[k]])
                h["fx"], h["fy"], h["fz"] = place_at(np.linalg.inv(fr[leg.carries]), p) - leg.F
            info[k] = leg.keyed(out, fr[leg.carries], S, n, h)
        B.settle(rig, out, b.breath)
        return out, fr, info


def fixed(T, pose):
    return {k: [(0, v), (T, v)] for k, v in pose.items()}


def between(T, a, b, **own):
    """Trunk keys from pose a to pose b; `own`: the keys in between for a field (its ends come from the poses)."""
    out = {}
    for k in {*a, *b, *own}:
        out[k] = [(0, a.get(k, 0.0)), *own.get(k, ()), (T, b.get(k, 0.0))]
    return out


def lying(T, fold=FOLD):
    return {k: {"free": [(0, 1), (T, 1)], **{n: [(0, v), (T, v)] for n, v in fold[k].items()}} for k in LEGS}


def still(T, legs=LEGS):
    return {k: [(0, *p), (T, *p)] for k, p in legs.items()}


def home(f):
    """A wandering that is nought where the clip begins, so that every clip begins in the same pose."""
    z = f(0.0)
    return lambda t: f(t) - z


TAIL = ("tail_002", "tail_003", "tail_004", "tail_005")


def eased(c, rig, n=6):
    """Hair that meets the ground stops in one picture: its joints are smoothed over a tenth of a second (not its ends)."""
    k = np.hanning(2 * n + 3)[1:-1]
    for j in TAIL:
        P = np.array([place_at(f[j], rig.p[j]) for f in c.frames])
        Q = np.array([quat(f[j][:3, :3]) for f in c.frames])
        for i in range(1, len(Q)):
            if Q[i] @ Q[i - 1] < 0:
                Q[i] = -Q[i]
        N = len(P)
        for i, f in enumerate(c.frames):
            m = min(n, i, N - 1 - i)
            if m:
                w = k[n - m:n + m + 1]
                q, p = w @ Q[i - m:i + m + 1], w @ P[i - m:i + m + 1] / w.sum()
                M = np.eye(4)
                M[:3, :3] = mat(q / np.linalg.norm(q))
                M[:3, 3] = p - M[:3, :3] @ rig.p[j]
                f[j] = M
    return c


def joined(c, first=None, last=None, over=.7):
    """The hair of the tail comes to rest a little differently each time: the last (first) `over` seconds bring it to where the next (previous) clip has it."""
    n = len(c.frames)
    for goal, i0 in ((first, 0), (last, n - 1)):
        if goal is None:
            continue
        for i, f in enumerate(c.frames):
            w = 1 - smooth(abs(i - i0) / 60 / over)
            if w <= 0:
                continue
            for j in TAIL:
                M = np.eye(4)
                M[:3, :3] = mat(slerp(quat(f[j][:3, :3]), quat(goal[j][:3, :3]), w))
                p = f["tail_001"]                             # where the joint is, not its move, goes over from one to the other
                M[:3, 3] = (1 - w) * place_at(f[j], TAILS[j]) + w * place_at(goal[j], TAILS[j]) - M[:3, :3] @ TAILS[j]
                f[j] = M
    return c


TAILS = {}
TIP, HALF = np.array([0.0, .45, -1.15]), np.array([0.0, .80, -1.16])          # the end of the hair and half-way to it, at rest


HANGS = dict(stirrup_l=((.62, 1.38, .41), (.25, 1.38, .41)), stirrup_r=((-.62, 1.38, .41), (-.25, 1.38, .41)),      # what hangs from the saddle: its lowest corners, at rest
             skirt_fl=((.55, .90, .62), (.55, .92, 1.15)), skirt_fr=((-.55, .90, .62), (-.55, .92, 1.15)), skirt_rl=((.55, 1.0, -1.05), (.50, 1.0, -.5)), skirt_rr=((-.55, 1.0, -1.05), (-.50, 1.0, -.5)))


def spread(c, rig, floor=.05, most=85.0):
    """Cloth and stirrups of a horse that lies: each is turned outwards from the horse's side until its lowest corner is off the ground, so it lies on the straw instead of going into it."""
    turn = {}
    for i, f in enumerate(c.frames):
        for j, corners in HANGS.items():
            side = 1 if j.endswith("l") else -1
            def lowest(a):
                M = f[j] @ R.about(rig.p[j], R.Rz(side * a))
                return min(place_at(M, np.array(q))[1] for q in corners)
            steps = range(-36 if j.startswith("stirrup") else 0, int(most) + 1, 3)          # the stirrup it lies on goes in under it
            tries = [q for q in steps if lowest(q) >= floor]
            a = float(min(tries, key=abs) if tries else max(steps, key=lowest))
            if tries and a:
                lo, hi = a - math.copysign(3, a), a
                for _ in range(6):
                    mid = (lo + hi) / 2
                    lo, hi = (lo, mid) if lowest(mid) >= floor else (mid, hi)
                a = hi
            turn.setdefault(j, []).append(a)
    k = np.hanning(15)[1:-1]
    k /= k.sum()
    for j, a in turn.items():
        a = np.array(a)
        if not a.any():
            continue
        n = len(k) // 2
        p = np.r_[a[-1 - n:-1], a, a[1:1 + n]] if c.loop else np.pad(a, n, mode="edge")
        a = np.convolve(p, k, "valid")
        side = 1 if j.endswith("l") else -1
        for f, q in zip(c.frames, a):
            f[j] = f[j] @ R.about(rig.p[j], R.Rz(side * q))
    return c


SOFT = .10


def laid(c, thick=.135):
    """The simulation lays the middle of the hair on the ground; the hair is as thick as this below it."""
    for f in c.frames:
        low = thick - min(place_at(f["tail_005"], q)[1] for q in (TIP, HALF))
        low = 0.0 if low <= -SOFT else low if low >= SOFT else (low + SOFT) ** 2 / (4 * SOFT)          # it meets the ground softly
        for j, w in (("tail_005", 1.0), ("tail_004", .5), ("tail_003", .15)):
            M = np.eye(4)
            M[1, 3] = low * w
            f[j] = M @ f[j]
    return c


def eased(c, rig, n=6):
    """Hair that meets the ground stops in one picture: its joints are smoothed over a tenth of a second (not its ends)."""
    k = np.hanning(2 * n + 3)[1:-1]
    for j in TAIL:
        P = np.array([place_at(f[j], rig.p[j]) for f in c.frames])
        Q = np.array([quat(f[j][:3, :3]) for f in c.frames])
        for i in range(1, len(Q)):
            if Q[i] @ Q[i - 1] < 0:
                Q[i] = -Q[i]
        N = len(P)
        for i, f in enumerate(c.frames):
            m = min(n, i, N - 1 - i)
            if m:
                w = k[n - m:n + m + 1]
                q, p = w @ Q[i - m:i + m + 1], w @ P[i - m:i + m + 1] / w.sum()
                M = np.eye(4)
                M[:3, :3] = mat(q / np.linalg.norm(q))
                M[:3, 3] = p - M[:3, :3] @ rig.p[j]
                f[j] = M
    return c


def joined(c, first=None, last=None, over=.7):
    """The hair of the tail comes to rest a little differently each time: the last (first) `over` seconds bring it to where the next (previous) clip has it."""
    n = len(c.frames)
    for goal, i0 in ((first, 0), (last, n - 1)):
        if goal is None:
            continue
        for i, f in enumerate(c.frames):
            w = 1 - smooth(abs(i - i0) / 60 / over)
            if w <= 0:
                continue
            for j in TAIL:
                M = np.eye(4)
                M[:3, :3] = mat(slerp(quat(f[j][:3, :3]), quat(goal[j][:3, :3]), w))
                p = f["tail_001"]                             # where the joint is, not its move, goes over from one to the other
                M[:3, 3] = (1 - w) * place_at(f[j], TAILS[j]) + w * place_at(goal[j], TAILS[j]) - M[:3, :3] @ TAILS[j]
                f[j] = M
    return c



# ------------------------------------------------------------------------------------------------------------------------------------- lying
def rest(rig, cl):
    T = 10.0
    w, v = home(drift(T, 71, 1.0, (1, 2, 3))), home(drift(T, 72, 1.0, (1, 2)))

    def live(t, b):
        cl.breathe(b, math.sin(TAU * t / 5), .9)
        b.neck += 1.4 * w(t)
        b.head_roll += .8 * v(t)
        cl.ears(b, t, T, 73, 0, 9, ((1.6, "l"), (4.9, "r"), (7.7, "l"), (7.95, "l")))
        chew = bump(t, 7.2, 7.6, 8.8, 9.3)
        b.jaw += 2.6 * chew * max(0.0, math.sin(TAU * t / .62))
    look = dict(neck_yaw=[(1.2, -6), (2.3, 24), (3.9, 27), (5.2, -24), (6.6, -27), (8.1, -6)], head_yaw=[(1.1, 0), (2.1, 11), (3.8, 9), (4.9, -12), (6.5, -9), (7.9, 0)],
                neck=[(1.2, -3), (2.4, 5), (3.9, 4), (5.3, 3), (6.6, 1), (8.0, -8), (9.0, -7)], head=[(1.2, -3), (2.4, -7), (5.3, -6), (6.6, -4), (8.0, 1), (9.0, 0)],
                neck_roll=[(1.2, 0), (2.4, -4), (3.9, -4), (5.3, 4), (6.6, 4), (8.0, 0)], chest_yaw=[(1.2, 0), (2.5, 3), (3.9, 3), (5.4, -3), (6.6, -3), (8.0, 0)])
    a = Lying(rig, T, between(T, AWAKE, AWAKE, **look), still(T), lying(T), live)
    return cl.act_clip(rig, "bed_rest", a, True, Style(tail=0, swish=lambda t: 11 * flick(t, 4.2, 1.2) - 9 * flick(t, 5.0, 1.3)),
                       moments=[dict(kind="exhale", at=1.8, strength=.25), dict(kind="snort", at=6.9, strength=.3)])


def sleep(rig, cl):
    T = 12.0
    w = home(drift(T, 81, 1.0, (1, 2)))

    def live(t, b):
        cl.breathe(b, math.sin(TAU * t / 6), 1.15)
        b.neck -= .63 * math.sin(TAU * t / 6)                  # the muzzle lies still while the ribs go up and down
        b.head += .52 * math.sin(TAU * t / 6)
        b.neck_yaw += .4 * w(t)
        b.ear_l += 13
        b.ear_r += 13
        b.ear_l_yaw += 24 + 22 * flick(t, 3.4, .24) + 14 * flick(t, 3.75, .22)
        b.ear_r_yaw += 27 + 24 * flick(t, 8.9, .26)
        b.jaw += 1.2 + 1.8 * flick(t, 7.1, .30) + 1.2 * flick(t, 7.5, .30)
        b.head += .9 * flick(t, 7.15, .35)
    a = Lying(rig, T, fixed(T, ASLEEP), still(T), lying(T), live)
    # a dream runs through the left hind leg
    a.feet["lh"]["curl"] = Curve([(0, 8), (8.3, 8), (8.42, 17), (8.55, 9), (8.68, 15), (8.95, 8), (T, 8)])
    return cl.act_clip(rig, "bed_sleep", a, True, Style(tail=0), moments=[dict(kind="exhale", at=2.0, strength=.3), dict(kind="exhale", at=8.0, strength=.3)])


def asleep_ears(b, w):
    b.ear_l += 13 * w
    b.ear_r += 13 * w
    b.ear_l_yaw += 24 * w
    b.ear_r_yaw += 27 * w
    b.jaw += 1.2 * w


def awake_ears(b, cl, w):
    """How the ears stand at the first instant of a clip that is awake."""
    c = R.Trunk()
    cl.ears(c, 0.0, 10.0, 73, 0, 9)
    for k in ("ear_l", "ear_r", "ear_l_yaw", "ear_r_yaw"):
        setattr(b, k, getattr(b, k) + w * getattr(c, k))


def drop(rig, cl):
    T = 3.6
    A, Z = AWAKE, ASLEEP
    k = lambda f, *s: [(t, A.get(f, 0) + (Z.get(f, 0) - A.get(f, 0)) * q) for t, q in s]
    way = ((.30, 0), (1.25, .40), (1.50, .30), (2.0, .34), (3.15, 1.02))      # it nods, catches itself, and lets go
    own = {f: k(f, *way) for f in ("neck", "crest", "head", "chest", "neck_roll", "head_roll")}
    own["neck_yaw"] = k("neck_yaw", (.4, 0), (2.0, .3), (3.1, 1))

    def live(t, b):
        cl.breathe(b, math.sin(TAU * t / T), .9)
        s = smooth(t, .3, 2.9)
        awake_ears(b, cl, 1 - s)
        asleep_ears(b, s)
        c = bump(t, 1.22, 1.38, 1.5, 1.9)
        b.ear_l_yaw -= 14 * c
        b.ear_r_yaw -= 14 * c
    a = Lying(rig, T, between(T, A, Z, **own), still(T), lying(T), live)
    return cl.act_clip(rig, "bed_drop", a, False, Style(tail=0), moments=[dict(kind="exhale", at=2.6, strength=.5)])


def wake(rig, cl):
    T = 2.2
    A, Z = ASLEEP, AWAKE
    k = lambda f, *s: [(t, A.get(f, 0) + (Z.get(f, 0) - A.get(f, 0)) * q) for t, q in s]
    own = {f: k(f, (.25, 0), (1.15, 1.06), (1.6, 1.0)) for f in ("neck", "crest", "chest", "neck_roll", "head_roll")}
    own["head"] = k("head", (.15, 0), (.55, .15), (1.2, 1.2), (1.7, 1))
    own["neck_yaw"] = k("neck_yaw", (.3, 0), (1.3, 1.3), (1.9, 1))

    def live(t, b):
        s = smooth(t, .05, .45)
        asleep_ears(b, 1 - s)
        awake_ears(b, cl, s)
        cl.breathe(b, math.sin(TAU * t / T), 1.0)
    a = Lying(rig, T, between(T, A, Z, **own), still(T), lying(T), live)
    return cl.act_clip(rig, "bed_wake", a, False, Style(tail=0), moments=[dict(kind="snort", at=1.05, strength=.4)])


# ------------------------------------------------------------------------------------------------------------------------------------- flat on its side
def flat_keys(T, back=False):
    s = ((.45, .02), (1.05, .30), (1.55, .80), (1.85, 1.03), (2.1, .985)) if not back else ((.25, .0), (.60, .10), (1.25, .75), (1.65, 1.04), (2.0, 1.0))
    A, Z = (FLAT, ASLEEP_UP) if back else (ASLEEP, FLAT)
    k = lambda f: [(t, A.get(f, 0) + (Z.get(f, 0) - A.get(f, 0)) * q) for t, q in s]
    return A, Z, {f: k(f) for f in {*A, *Z}}


ASLEEP_UP = AWAKE


def flat_in(rig, cl):
    T = 3.4
    A, Z, own = flat_keys(T)
    own["neck"] = [(.35, -54), (1.0, -26), (1.6, -14), (2.0, -16), (2.5, -20)]        # the head comes off the straw first, and is the last to lie down
    own["head"] = [(.35, 19), (1.0, 4), (1.6, 0), (2.2, 6), (2.5, 8)]
    own["neck_yaw"] = [(.4, 16.4), (1.0, 21), (1.6, 22), (2.05, -10), (2.3, -18), (2.6, -17)]
    own["head_yaw"] = [(1.0, 0), (1.6, 7), (2.05, -4), (2.6, -5)]

    def live(t, b):
        asleep_ears(b, 1)
        cl.breathe(b, math.sin(TAU * t / T), .9)
    ways = {k: [(0, *LEGS[k]), (.55, *LEGS[k]), (1.25, *((np.array(LEGS[k]) + OUT[k]) / 2 + (0, .16 if k[0] == "l" else .05, 0))), (2.05 if k[0] == "r" else 2.25, *OUT[k]), (T, *OUT[k])] for k in LEGS}
    feet = {k: {"free": [(0, 1), (T, 1)], **{n: [(0, FOLD[k].get(n, 0)), (.6, FOLD[k].get(n, 0)), (2.2, LOOSE[k].get(n, 0)), (T, LOOSE[k].get(n, 0))] for n in FOLD[k]}} for k in LEGS}
    a = Lying(rig, T, between(T, A, Z, **own), ways, feet, live)
    return cl.act_clip(rig, "bed_flat_in", a, False, Style(tail=0), moments=[dict(kind="bodyfall", at=1.80, strength=.35), dict(kind="headfall", at=2.25, strength=.25), dict(kind="exhale", at=2.7, strength=.6)])


def flat(rig, cl):
    T = 12.0

    def live(t, b):
        s = math.sin(TAU * t / 6)
        b.chest += .35 * s
        b.neck -= .3 * s
        b.breath = 1.2 * s
        asleep_ears(b, 1)
        b.ear_l_yaw += 24 * flick(t, 4.1, .25) + 15 * flick(t, 9.6, .24)
        b.jaw += 1.5 * flick(t, 6.6, .3)
    a = Lying(rig, T, fixed(T, FLAT), still(T, OUT), lying(T, LOOSE), live)
    q = OUT["lf"]                                              # it runs in its dream: small, the forelegs, then a hind one
    a.ways["lf"] = [Curve([(0, q[i]), (7.4, q[i]), (7.62, q[i] + d), (7.85, q[i] - d * .4), (8.1, q[i] + d * .7), (8.5, q[i]), (T, q[i])], .03) for i, d in enumerate((.01, .03, -.07))]
    q = OUT["lh"]
    a.ways["lh"] = [Curve([(0, q[i]), (7.7, q[i]), (7.95, q[i] + d), (8.2, q[i]), (8.4, q[i] + d * .5), (8.8, q[i]), (T, q[i])], .03) for i, d in enumerate((0, .02, .06))]
    return cl.act_clip(rig, "bed_flat", a, True, Style(tail=0), moments=[dict(kind="exhale", at=2.0, strength=.4), dict(kind="exhale", at=8.0, strength=.4)])


def flat_out(rig, cl):
    T = 2.8
    A, Z, own = flat_keys(T, True)
    own["neck_yaw"] = [(.25, -14), (.75, 22), (1.5, 6), (2.1, -6)]
    own["neck"] = [(.3, -12), (.8, -2), (1.5, -10), (2.2, -16)]

    def live(t, b):
        s = smooth(t, .1, .7)
        asleep_ears(b, 1 - s)
        awake_ears(b, cl, s)
        cl.breathe(b, math.sin(TAU * t / T), .9)
    ways = {k: [(0, *OUT[k]), (.35, *OUT[k]), (1.05, *((np.array(LEGS[k]) + OUT[k]) / 2 + (0, .14 if k[0] == "l" else .05, 0))), (1.75, *LEGS[k]), (T, *LEGS[k])] for k in LEGS}
    feet = {k: {"free": [(0, 1), (T, 1)], **{n: [(0, LOOSE[k].get(n, 0)), (.4, LOOSE[k].get(n, 0)), (1.7, FOLD[k].get(n, 0)), (T, FOLD[k].get(n, 0))] for n in FOLD[k]}} for k in LEGS}
    a = Lying(rig, T, between(T, A, Z, **own), ways, feet, live)
    return cl.act_clip(rig, "bed_flat_out", a, False, Style(tail=0), moments=[dict(kind="grunt", at=.35, strength=.3), dict(kind="jingle", at=1.5, strength=.4), dict(kind="snort", at=2.0, strength=.4)])


# ------------------------------------------------------------------------------------------------------------------------------------- down and up
def down(rig, cl):
    T = 5.6
    U = dict(y=cl.STAND, neck=-2)
    own = dict(y=[(.5, -.05), (1.9, -.10), (2.35, -.30), (2.78, -.60), (3.05, -.64), (3.55, -.92), (3.92, -1.140), (4.12, -1.090), (4.35, -1.105)],
               z=[(1.6, .02), (2.2, -.06), (2.8, .0), (3.4, .02), (4.0, 0)], x=[(2.8, 0), (3.5, .03), (4.0, 0)],
               pitch=[(1.7, -1.5), (2.35, -7), (2.80, -17.5), (3.05, -18), (3.55, -9), (3.95, -.5), (4.3, -1.5)],
               roll=[(2.8, 0), (3.5, 3), (3.95, 8.5), (4.4, 7)], loin_roll=[(2.8, 0), (3.5, 8), (3.95, 19), (4.4, 16)], loin=[(1.0, 2), (1.9, 7), (2.8, 9), (3.6, 13), (4.2, 6)],
               neck=[(.2, 1), (1.15, -112), (1.75, -108), (2.35, -58), (2.85, -20), (3.5, 0), (4.05, -17), (4.7, 0)], crest=[(1.15, -36), (1.75, -34), (2.8, -4), (4.4, 6)],
               head=[(1.15, 48), (1.75, 46), (2.8, 6), (3.5, -8), (4.1, 4), (4.8, -4)], chest=[(1.15, -17), (1.75, -17), (2.7, 0)], neck_yaw=[(1.1, 9), (1.7, -10), (2.4, 0), (3.5, 5), (4.5, -6)])

    def live(t, b):
        cl.breathe(b, math.sin(TAU * t / 2.8), .8)
        cl.ears(b, t, T, 73, 9 * bump(t, 2.0, 2.4, 3.7, 4.4), 9 * smooth(t, 0, .6), ((1.4, "r"),))
        smell = bump(t, 1.0, 1.2, 1.7, 1.9)
        b.breath += 1.2 * smell * math.sin(TAU * t / .30)
        b.jaw += 1.5 * bump(t, 3.9, 4.0, 4.3, 4.8)
    P = cl.R_PASTERN

    def fore(k, d):
        z = cl.HOME[k]["z"]
        x, y, q = LEGS[k]
        s = 1 if k == "lf" else -1
        return ({"z": [(0, z)], "pitch": [(1.95 + d, 0), (2.35 + d, 38)], "load": [(0, P(k)), (1.7 + d, P(k) + 4), (2.3 + d, P(k) + 22)], "free": [(1.95 + d, 0), (2.42 + d, 1), (T, 1)], "r": [(1.75 + d, 0), (2.2 + d, .9), (2.6, 1.12), (T, 1.12)],
                 "curl": [(1.95, 0), (2.5 + d, 55), (3.4, 46), (4.2, 38), (T, 38)], "blade": [(1.8, 0), (2.7, -5), (4.0, 0)]},
                [(0, s * .225, .25, .83 + z), (1.95 + d, s * .225, .26, .82 + z), (2.22 + d, s * .23, .34, .77 + z * .6), (2.45 + d, s * .235, .30, .72 + z * .3), (2.88, x, .15, q - .02), (3.6, x, .12, q), (4.0, x, y, q), (T, x, y, q)])

    def hind(k, a, dz, d):
        z = cl.HOME[k]["z"]
        x, y, q = LEGS[k]
        s = 1 if k == "lh" else -1
        ch = {**cl.step(k, a, a + .5, dz, high=.06), "free": [(3.05 + d, 0), (3.62 + d, 1), (T, 1)], "curl": [(3.0, 0), (3.6, 16), (4.2, 8), (T, 8)]}
        ch["load"] = [*ch["load"], (2.6, P(k) + 8), (3.05, P(k) + 26)]
        return ch, [(0, s * .253, .30, -1.08 + z + dz), (3.05 + d, s * .253, .26, -1.05 + z + dz), (3.50 + d, x * .7 + s * .253 * .3, .20, q * .6 + (-1.05 + z + dz) * .4), (3.95 + d * .6, x, y, q), (T, x, y, q)]
    rows = dict(lf=fore("lf", .10), rf=fore("rf", 0), rh=hind("rh", .75, .34, .06), lh=hind("lh", 1.30, .46, 0))
    a = Lying(rig, T, between(T, U, AWAKE, **own), {k: v[1] for k, v in rows.items()}, cl.stand(**{k: v[0] for k, v in rows.items()}), live)
    return cl.act_clip(rig, "bed_down", a, False, Style(tail=0, swish=lambda t: 8 * flick(t, .8, 1.0)), steps=[("rh", 1.25, .25), ("lh", 1.80, .25)],
                       moments=[dict(kind="exhale", at=1.5, strength=.4), dict(kind="knees", at=2.75, strength=.35), dict(kind="bodyfall", at=3.93, strength=.4), dict(kind="jingle", at=3.95, strength=.6), dict(kind="exhale", at=4.45, strength=.8)])


def up(rig, cl, name="bed_up", T=4.0, k=1.0):
    """k: how much of the time each part takes; what comes after LAST is only the horse's own shake."""
    U = dict(y=cl.STAND, neck=-2)
    t_ = lambda rows: [(q[0] * k, *q[1:]) for q in rows]
    own = {f: t_(v) for f, v in dict(
        y=[(.35, -1.105), (.75, -1.02), (1.05, -.89), (1.25, -.82), (1.62, -.67), (1.90, -.50), (2.28, .005), (2.52, -.05), (2.9, cl.STAND)], z=[(.5, -.04), (1.25, -.08), (1.62, -.02), (1.9, .06), (2.3, .02), (2.8, 0)],
        pitch=[(.35, -1.5), (.8, 5), (1.25, 17), (1.62, 21), (1.90, 13), (2.28, -4), (2.6, .5), (2.9, 0)], roll=[(.4, 7), (1.25, 4), (1.7, 0)], loin_roll=[(.4, 16), (1.25, 9), (1.8, 0)], loin=[(.6, 7), (1.3, 15), (1.7, 14), (2.25, 2), (2.8, 0)],
        neck=[(.35, -8), (.85, 10), (1.35, 13), (1.66, -10), (1.95, -22), (2.30, 3), (2.7, -5), (3.0, -2)], crest=[(.5, 4), (1.3, 4), (2.3, 0)], head=[(.35, 2), (.9, -8), (1.35, -8), (1.8, 8), (2.35, -3), (2.8, 0)],
        neck_yaw=[(.4, -6), (1.2, 0)]).items()}
    LAST = 2.9 * k

    def live(t, b):
        s = smooth(t, 0, .35)
        awake_ears(b, cl, 1 - s)
        cl.ears(b, t, T, 2, -6 * s * (1 - smooth(t, T - .5, T)), 8 * s)
        cl.breathe(b, math.sin(TAU * t / T * 2), .9)
        if T - LAST > .8:                                      # the shake
            w = bump(t, LAST - .05, LAST + .2, T - .55, T - .1)
            q = math.sin(TAU * (t - LAST) / .235)
            b.neck_roll += 7 * w * q
            b.head_roll += 6 * w * math.sin(TAU * (t - LAST) / .235 - .7)
            b.neck -= 9 * w
            b.ear_l_yaw += 20 * w * q
            b.ear_r_yaw -= 20 * w * q
    P = cl.R_PASTERN

    def fore(l, a, dz, back):
        """The hoof is set out ahead of the breast at the time a, carries the forehand up, and steps home at `back`."""
        x, y, q = LEGS[l]
        z = cl.HOME[l]["z"]
        s = 1 if l == "lf" else -1
        ch = {"free": [(a - .22, 1), (a, 0), (a + .05, -.4)], "r": [(0, 1.12), (a - .45, 1.12), (a - .12, .55), (a + .1, .25), (1.75, 0)], "curl": [(0, 38), (a - .5, 44), (a - .1, 14), (a, 0)], "blade": [(0, 0), (a - .4, 0), (a, 13), (1.8, 5), (2.4, 0)],
              "z": [(0, z + dz), (back, z + dz), (back + .28, z)], "y": [(back, 0), (back + .12, .07), (back + .28, 0)], "pitch": [(back - .08, 0), (back + .07, 28), (back + .26, 0)],
              "load": [(0, P(l)), (a, P(l) - 6), (a + .2, P(l) + 8), (1.7, P(l) + 16), (2.2, P(l) + 3), (back, P(l) - 6), (back + .28, P(l)), (back + .36, P(l) + 6), (back + .55, P(l))]}
        way = [(0, x, y, q), (a - .62, x, y, q), (a - .36, x * .9 + s * .02, .30, q + .16), (a - .12, s * .23, .34, 1.02 + dz * .8), (a + .02, s * .225, .26, .83 + z + dz), (9, s * .225, .26, .83 + z + dz)]
        return {n: t_(v) for n, v in ch.items()}, t_(way)

    def hind(l, a, dz, back):
        x, y, q = LEGS[l]
        z = cl.HOME[l]["z"]
        s = 1 if l == "lh" else -1
        ch = {"free": [(a - .4, 1), (a, 0)], "curl": [(0, 8), (a - .3, 14), (a, 0)], "z": [(0, z + dz), (back, z + dz), (back + .28, z)], "y": [(back, 0), (back + .12, .06), (back + .28, 0)], "pitch": [(back - .08, 0), (back + .07, 28), (back + .26, 0)],
              "load": [(0, P(l)), (a, P(l) + 14), (1.75, P(l) + 26), (2.2, P(l) + 2), (back, P(l) - 6), (back + .28, P(l)), (back + .36, P(l) + 6), (back + .55, P(l))]}
        way = [(0, x, y, q), (a - .75, x, y, q), (a - .62, x * .85 + s * .038, .24, q - .12), (a - .30, x * .5 + s * .253 * .5, .30, (q + -1.08 + z + dz) / 2), (a, s * .253, .27, -1.07 + z + dz), (9, s * .253, .27, -1.06 + z + dz)]
        return {n: t_(v) for n, v in ch.items()}, t_(way)
    rows = dict(lf=fore("lf", .86, .30, 2.44), rf=fore("rf", 1.14, .20, 2.68), lh=hind("lh", 1.42, .50, 2.30), rh=hind("rh", 1.32, .56, 2.56))
    a = Lying(rig, T, between(T, AWAKE, U, **own), {l: v[1] for l, v in rows.items()}, cl.stand(**{l: v[0] for l, v in rows.items()}), live, soft=.04)
    return cl.act_clip(rig, name, a, False, Style(tail=0, swish=lambda t: 9 * flick(t, 2.3 * k, .8)),
                       steps=[(l, round(q * k, 3), s) for l, q, s in (("lf", .86, .4), ("rf", 1.14, .4), ("rh", 1.32, .3), ("lh", 1.42, .3), ("lh", 2.58, .3), ("lf", 2.72, .3), ("rh", 2.84, .3), ("rf", 2.96, .3))],
                       moments=[dict(kind="grunt", at=round(.45 * k, 3), strength=.35), dict(kind="exhale", at=round(1.8 * k, 3), strength=.8), dict(kind="jingle", at=round(2.3 * k, 3), strength=.8), *([dict(kind="snort", at=3.4, strength=.6)] if k == 1 else [])])


# ------------------------------------------------------------------------------------------------------------------------------------- on its feet
DOZE = dict(neck=-40.0, crest=-11.0, head=15.0, chest=-3.0, x=.030, loin_roll=5.0, loin=1.5, roll=-.6)


def hip_at_rest(cl, T, a=None, b=None):
    """The right hind leg rests on its toe; a: from when; b: till when."""
    p, z = cl.R_PASTERN("rh"), cl.HOME["rh"]["z"]
    if a is None and b is None:
        return dict(z=[(0, z + .16)], pitch=[(0, 34)], load=[(0, p - 20)])
    if b is None:
        return dict(z=[(0, z), (a, z), (a + .5, z + .16)], y=[(a, 0), (a + .2, .05), (a + .5, 0)], pitch=[(a - .1, 0), (a + .15, 30), (a + .55, 34)], load=[(0, p), (a - .05, p), (a + .45, p - 20)])
    return dict(z=[(0, z + .16), (b, z + .16), (b + .5, z)], y=[(b, 0), (b + .25, .06), (b + .5, 0)], pitch=[(0, 34), (b, 34), (b + .25, 30), (b + .5, 0)], load=[(0, p - 20), (b, p - 20), (b + .47, p - 8), (b + .6, p + 6), (b + .85, p)])


def doze_ears(b, w):
    b.ear_l += 7 * w
    b.ear_r += 9 * w
    b.ear_l_yaw += 26 * w
    b.ear_r_yaw += 20 * w
    b.jaw += 1.4 * w                                          # the lip hangs


def naps(rig, cl, name):
    U = dict(neck=-2, x=.002, loin_roll=.5, roll=-.03)
    if name == "nap":
        T = 12.0
        w = home(drift(T, 91, 1.0, (1, 2, 3)))

        def live(t, b):
            b.y += cl.STAND
            cl.breathe(b, math.sin(TAU * t / 6), 1.0)
            b.x += .006 * w(t)
            b.neck_yaw += 1.6 * w(t + 3) - 1.6 * w(3)
            doze_ears(b, 1)
            b.ear_l_yaw -= 24 * flick(t, 3.0, .3)
            b.ear_r_yaw -= 22 * flick(t, 9.7, .3)
            b.jaw += 1.2 * flick(t, 5.4, .35)
        sink = dict(neck=[(1.5, -40), (5.6, -49), (6.1, -37), (7.0, -39), (10.5, -41)], head=[(1.5, 15), (5.6, 19), (6.1, 12), (7.0, 15)])      # the head gets heavy, and it catches itself
        a = Act(rig, T, between(T, DOZE, DOZE, **sink), cl.stand(rh=hip_at_rest(cl, T)), live)
        return cl.act_clip(rig, name, a, True, Style(tail=0, swish=lambda t: 10 * flick(t, 8.0, 1.1) - 8 * flick(t, 8.6, 1.2)), moments=[dict(kind="exhale", at=2.0, strength=.3), dict(kind="exhale", at=8.0, strength=.3)])
    into = name == "nap_in"
    T = 2.6 if into else 2.0

    def live(t, b):
        b.y += cl.STAND
        s = smooth(t, .3, T - .2) if into else 1 - smooth(t, .1, .7)
        doze_ears(b, s)
        cl.breathe(b, math.sin(TAU * t / T), .9)
        cl.ears(b, 0, 8.0, 2, 0, 8 * (1 - s))
    keys = between(T, U, DOZE, loin_roll=[(.35, -1.0), (1.0, 5)], x=[(.4, .03)]) if into else between(T, DOZE, U, neck=[(.15, -41), (.95, 3), (1.4, -1)], head=[(.15, 15), (.9, -3), (1.4, 0)], loin_roll=[(.35, 5.5), (1.0, 0)])
    a = Act(rig, T, keys, cl.stand(rh=hip_at_rest(cl, T, .55) if into else hip_at_rest(cl, T, None, .55)), live)
    return cl.act_clip(rig, name, a, False, Style(tail=0), steps=[("rh", 1.05, .2)], moments=[dict(kind="exhale", at=T * .6, strength=.4)])


REACH = dict(trough=dict(neck=-92, head=36, crest=-30, chest=-16, pitch=-3.2, y=-.045, z=.10, loin=1.5), ground=dict(neck=-137, head=60, crest=-45, chest=-24, pitch=-8.5, y=-.18, z=.05, loin=3))


def solved(rig, cl, body, point):
    """The body with its neck and head brought to where the lips are at `point`."""
    fix, off = feeding.stretched(rig, R.Trunk(**{k: v + (cl.STAND if k == "y" else 0) for k, v in body.items()}), np.array(point, float))
    assert off < .01, f"the lips are {off:.3f} m off {point}"
    return dict(body, neck=body["neck"] + fix[0], head=body["head"] + fix[1], neck_yaw=body.get("neck_yaw", 0) + fix[2])


def swallow(t, T, n):
    """n gulps in T seconds: the neck gives a little at each, the ears go with it. As a real horse drinks: through lips that hardly open."""
    return max(0.0, math.sin(TAU * n * t / T)) ** 2


def heads(rig, cl, name, point, body, kind, part):
    """In, loop or out for a head that goes to `point`; kind: drink or eat; ahead: whether a foreleg goes ahead for it."""
    ground = point[1] < .3
    D = solved(rig, cl, body, point)
    U = dict(neck=-2, x=.002, loin_roll=.5, roll=-.03)
    zs = {k: cl.HOME[k]["z"] for k in ("lf", "rf")}
    LEFT, RIGHT = zs["lf"] + .42, zs["rf"] - .29                                        # how it stands apart for the ground (idle_graze)

    def feet(T):
        if not ground:
            return cl.stand()
        if part == "loop":
            return cl.stand(lf={"z": [(0, LEFT)], "blade": [(0, 9)]}, rf={"z": [(0, RIGHT)], "blade": [(0, -8)]})
        if part == "in":
            return cl.stand(lf={**cl.step("lf", .60, 1.20, .42), "blade": [(.60, 0), (1.20, 9)]}, rf={**cl.step("rf", .15, .62, -.29, high=.07), "blade": [(.15, 0), (.62, -8)]})
        return cl.stand(lf={**cl.step("lf", .75, 1.30, -.42, z=LEFT), "blade": [(.75, 9), (1.30, 0)]}, rf={**cl.step("rf", 1.35, 1.80, .29, z=RIGHT, high=.07), "blade": [(1.35, -8), (1.80, 0)]})
    if part == "loop":
        T = 9.0 if kind == "drink" else 10.0
        n = 11
        w = home(drift(T, 61, 1.0, (1, 2)))

        def live(t, b):
            b.y += cl.STAND
            cl.breathe(b, math.sin(TAU * t / (T / 2)), .35)
            if kind == "drink":
                s = 1 - bump(t, 6.3, 6.6, 7.9, 8.3)              # between two draughts the lips come off the water and drip
                g = swallow(t, T, n) * s
                b.ear_l += 11 * g
                b.ear_r += 11 * g
                b.jaw += 1.5 * g + 2.2 * bump(t, 6.7, 6.9, 7.0, 7.3) + 1.6 * bump(t, 7.3, 7.45, 7.5, 7.8)
                b.crest += .8 * g
                b.neck += 4.5 * (1 - s)
                b.head -= 1.0 * (1 - s)
                cl.ears(b, t, T, 62, 0, 12)
            else:
                up = bump(t, 6.1, 6.7, 8.5, 9.2)                 # it grubs about, takes, and chews with the head a hand's breadth over the feed
                b.neck += 9 * up
                b.head -= 1.5 * up
                b.head_yaw += 3.0 * (1 - up) * math.sin(TAU * t / 2.5)
                b.neck_yaw += 2.2 * w(t)
                b.jaw += 5.0 * max(0.0, math.sin(TAU * t / .625)) * (.55 + .45 * up)
                b.head_roll += 1.2 * up * math.sin(TAU * t / 1.25)
                cl.ears(b, t, T, 63, 0, 12, ((2.4, "l"), (7.4, "r")))
        moments = [dict(kind="graze_pull", at=q, strength=.35) for q in (1.2, 3.1, 4.9)] if kind == "eat" else [dict(kind="exhale", at=7.0, strength=.4)]
        a = Act(rig, T, fixed(T, D), feet(T), live)
        return cl.act_clip(rig, name, a, True, Style(tail=0, swish=lambda t: 12 * flick(t, 4.0, 1.0) - 13 * flick(t, 4.5, 1.1)), moments=moments)
    into = part == "in"
    T = (2.4 if into else 2.6) if ground else (1.9 if into else 2.1)
    first = R.Trunk()
    cl.ears(first, 0, 9.0 if kind == "drink" else 10.0, 62 if kind == "drink" else 63, 0, 12)

    def live(t, b):
        b.y += cl.STAND
        s = smooth(t, .1, T - .3) if into else 1 - smooth(t, .2, T - .2)
        cl.breathe(b, math.sin(TAU * t / T), .7)
        other = R.Trunk()
        cl.ears(other, 0, 8.0, 2, 0, 8)
        for k in ("ear_l", "ear_r", "ear_l_yaw", "ear_r_yaw"):
            setattr(b, k, getattr(b, k) + s * getattr(first, k) + (1 - s) * getattr(other, k))
        b.ear_l_yaw -= 9 * bump(t, .1, .4, T * .5, T * .8)
        b.ear_r_yaw -= 9 * bump(t, .1, .4, T * .5, T * .8)
        if not into:
            b.jaw += 3.5 * bump(t, .5, .8, 1.5, 1.9) * max(0.0, math.sin(TAU * t / .5))
    p = lambda f, q: U.get(f, 0) + (D.get(f, 0) - U.get(f, 0)) * q
    if into:                                                   # the head first drops, then the nose comes forward to the water, waits a hair above it, and touches
        own = {f: [(.18, p(f, -.03)), (T - .62, p(f, .955)), (T - .30, p(f, .965))] for f in {*U, *D}}
        own["head"] = [(.18, 0), (T * .45, p("head", .25)), (T - .55, p("head", .93))]
    else:
        own = {f: [(.15, p(f, 1.0)), (T - .45, p(f, -.05))] for f in {*U, *D}}
    a = Act(rig, T, between(T, U, D, **own) if into else between(T, D, U, **own), feet(T), live)
    steps = [("rf", .62, .25), ("lf", 1.2, .3)] if into and ground else [("lf", 1.30, .3), ("rf", 1.80, .25)] if ground else ()
    return cl.act_clip(rig, name, a, False, Style(tail=0), steps=steps, moments=[dict(kind="exhale", at=round(T * .7, 3), strength=.35)])


SPOTS = dict(drink=((0, WATER + .042, AWAY), REACH["trough"], "drink"), drink_low=((0, .062, 1.28), REACH["ground"], "drink"), eat_trough=((0, FEED + .06, AWAY), REACH["trough"], "eat"))
MAKERS = dict(bed_rest=rest, bed_sleep=sleep, bed_drop=drop, bed_wake=wake, bed_flat_in=flat_in, bed_flat=flat, bed_flat_out=flat_out, bed_down=down, bed_up=up,
              bed_up_quick=lambda rig, cl: up(rig, cl, "bed_up_quick", 2.45, .80), **{n: (lambda rig, cl, n=n: naps(rig, cl, n)) for n in ("nap_in", "nap", "nap_out")},
              **{n + s: (lambda rig, cl, n=n, s=s, q=q: heads(rig, cl, n + s, *q, s[1:] or "loop")) for n, q in SPOTS.items() for s in ("_in", "", "_out")})
NAMES = tuple(MAKERS)
# the tail lies on the ground: with what clip each begins and ends
ENDS = dict(bed_down=(None, "bed_rest"), bed_drop=("bed_rest", "bed_sleep"), bed_wake=("bed_sleep", "bed_rest"), bed_flat_in=("bed_sleep", "bed_flat"), bed_flat_out=("bed_flat", "bed_rest"), bed_up=("bed_rest", None), bed_up_quick=("bed_rest", None))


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
    want = [*names, *(e for n in names for e in ENDS.get(n, ()) if e and e not in names)]
    want = list(dict.fromkeys(want))
    with ProcessPoolExecutor(workers) as ex:
        built = dict(zip(want, ex.map(one, [(path, n) for n in want])))
    rig = R.Rig(path)
    TAILS.update({j: rig.p[j] for j in TAIL})
    for n, c in built.items():
        if n.startswith("bed_"):
            eased(c, rig)
            spread(c, rig)
        laid(c)
    for n in names:
        a, b = ENDS.get(n, (None, None))
        if a or b:
            joined(built[n], built[a].frames[0] if a else None, built[b].frames[0] if b else None)
    return {n: built[n] for n in names}


COMMENT = ("Made by art/anim/resting.py. Seconds from the start of each clip; pos: where, in the game's axes from the entity's origin (x to the horse's right, y up, z forward), metres. "
           "strength 0 to 1. lf rf lh rh: near fore, off fore, near hind, off hind.")


def main():
    import json
    from kit.writer import check, footfalls, write
    model, out = sys.argv[1:3]
    rig, built = R.Rig(model), build(model, tuple(sys.argv[3].split(",")) if len(sys.argv) > 3 else NAMES)
    write(model, out, built, rig, "art/anim/resting.py")
    check(out, built, rig)
    Path(out).with_name("warhorse-care.footfalls.json").write_text(json.dumps(footfalls(built, rig, COMMENT), indent=1) + "\n", encoding="utf-8")
    print(len(built), "clips,", round(Path(out).stat().st_size / 1e6, 1), "MB")


if __name__ == "__main__":
    main()
