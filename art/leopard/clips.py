# SPDX-License-Identifier: MIT
"""What the snow leopard does its own way: it never stands still; the long stretch and the kneading of a cat; the great leap (it gathers while the key is held, springs, flies, comes down softly or hard).

Its body is told as one sees it in a film: how high hips and shoulders are, how round the back is, where the head is and where it looks (shape.py works out the settings). In the air, where nothing
is near the ground to measure from, the trunk's own pitch and height stand there instead. A leg in the air is told by its angle from straight down, + ahead, and by how long it is, of its full length."""
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import shape  # noqa: E402
from kit import follow, standing  # noqa: E402
from kit.act import Act, Curve  # noqa: E402
from kit.clip import act_clip, drift, flick  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import D, at, bump, smooth  # noqa: E402

FORE, HIND = ("lf", "rf"), ("lh", "rh")


def trunk(rig, rows, more=None):
    """rows: [(time, {hip, shoulder, head: metres; loin, chest, look: degrees; z: metres ahead}), ...]; what a row leaves out is as in the row before. -> {field: [(time, value), ...]}"""
    now, keys = {}, {}
    for t, row in rows:
        now = now | row
        got = shape.solve(rig, {"at": [0], **{k: [now[k]] for k in ("hip", "shoulder", "loin", "chest", "head", "look")}})
        for k, v in got.items():
            keys.setdefault(k, []).append((t, v[0]))
        keys.setdefault("z", []).append((t, now.get("z", 0.0)))
    return keys | (more or {})


def stood(rig):
    """How it stands, as such a row: what the description's "stand" gives."""
    b = rig.Trunk()
    standing.add(b, rig.animal["stand"]["body"])
    h, s, k, look, _ = shape.places(rig, b)
    return dict(hip=h[1], shoulder=s[1], loin=b.loin, chest=b.chest, head=k[1], look=look, z=0.0)


def hung(leg, angle, long, x=0.0, r=0.0, curl=0.0):
    """The channels of a leg in the air: its angle from straight down, + ahead, and its length, 1 being all of it."""
    F = leg.S + long * leg.reach * np.array([0, -math.cos(angle * D), math.sin(angle * D)]) - leg.F
    return dict(fx=x * leg.side, fy=F[1], fz=F[2], r=r, curl=curl)


def flown(legs, feet, rows):
    """Adds to `feet` how these legs hang, through time. rows: [(time, dict for `hung`), ...]"""
    for i, leg in enumerate(legs):
        for t, how in rows:
            for k, v in hung(leg, **{a: x[i] if isinstance(x, tuple) else x for a, x in how.items()}).items():
                feet[leg.key].setdefault(k, []).append((t, v))


def step(feet, k, t0, t1, z0, z1, high=.07, toes=-6):
    """A small step of a foot that otherwise stands: z from z0 to z1 between the two times. toes: how it is turned just before it lands; 0 keeps the heel out of the ground."""
    q = feet[k]
    mid = (t0 + t1) / 2
    q.setdefault("z", [(0, z0)])
    q["z"] += [(t0, z0), (t1, z1)]
    q.setdefault("y", [(0, 0)])
    q["y"] += [(t0, 0), (mid, high), (t1, 0)]
    q.setdefault("pitch", [(0, 0)])
    q["pitch"] += [(t0, 0), (t0 + (t1 - t0) * .3, 22), (t1 - (t1 - t0) * .15, toes), (t1 + .04, 0)]


def lowest(rig, a, t, legs):
    """How high the lowest of these paws is, metres."""
    out = a.pose(t)[0]
    return min(float(at(out[rig.legs[k].parts[-1][0]], p)[1]) for k in legs for p in (rig.legs[k].T, rig.legs[k].H))


# ------------------------------------------------------------------------------------------------------------------- standing
def stands(rig, T=9.0):
    """Never still: the weight goes from paw to paw, the head finds something, follows it, loses it; an ear goes there before it; the tip of the tail has a mind of its own."""
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    step(feet, "lf", 4.25, 4.75, home["lf"], home["lf"] + .16, .10)
    step(feet, "rh", 2.05, 2.50, home["rh"], home["rh"] - .13, .07)
    step(feet, "lf", 8.05, 8.45, home["lf"] + .16, home["lf"], .07)
    step(feet, "rh", 7.10, 7.50, home["rh"] - .13, home["rh"], .06)
    for k in ("lf", "rh"):                                               # the weight goes off a paw before it leaves, and comes onto it after
        feet[k]["load"] = [(0, 0), (T, 0)]
    side = [(0, .012), (1.5, .012), (1.95, .062), (3.0, .058), (4.15, -.058), (5.0, -.048), (6.9, .050), (7.45, .045), (8.0, -.040), (8.5, -.030), (T, .012)]
    look = [(0, 0), (.80, 0), (1.10, 19), (1.60, 23), (2.70, 25), (2.95, 14), (3.15, 15), (3.90, 14), (5.20, 12), (5.50, -17), (5.90, -25), (7.0, -28), (7.35, -10), (8.2, -4), (T, 0)]
    late = lambda q, d, k: [(0, q[0][1] * k), *((min(t + d, T - .05), v * k) for t, v in q[1:-1]), (T, q[-1][1] * k)]  # noqa: E731
    table = dict(x=side, roll=[(t, v * 26) for t, v in side], loin_roll=late(side, .10, 105), loin_yaw=late(side, .16, -120), chest_roll=late(side, .05, -52), chest_yaw=late(side, .12, 85),
                 head_yaw=late(look, 0, .95), neck_yaw=late(look, .10, .95), neck=[(0, 0), (.8, 0), (1.3, 9), (2.7, 7), (3.4, -9), (4.6, -11), (5.3, -4), (5.9, 11), (7.0, 9), (8.2, 0), (T, 0)],
                 head=[(0, 0), (.8, 0), (1.25, -6), (2.7, -4), (3.4, 5), (4.6, 7), (5.3, 3), (5.9, -7), (7.0, -5), (8.2, 0), (T, 0)], head_roll=[(0, 0), (1.5, -4), (2.6, -9), (3.1, 0), (5.7, 3), (6.8, 6), (7.5, 0), (T, 0)],
                 ear_l_yaw=[(0, 0), (.55, 0), (.75, 30), (1.4, 8), (3.2, 34), (4.0, 30), (4.4, 0), (T, 0)], ear_r_yaw=[(0, 0), (4.7, 0), (4.95, 34), (5.7, 6), (7.3, 28), (8.0, 4), (T, 0)], ear_l=[(0, 0), (3.1, 0), (3.3, 14), (4.0, 10), (4.4, 0), (T, 0)],
                 y=[(0, 0), (1.95, -.020), (3.2, 0), (4.1, -.026), (5.2, .004), (7.0, -.018), (8.4, -.004), (T, 0)], loin=[(0, 0), (2.0, 5), (3.4, 0), (4.2, 4), (6.0, -2), (7.2, 5), (T, 0)])
    breath = standing.alive(rig, T, 4.0, 1.0, 1, .35)
    beats = ((.35, .9), (1.55, 1.0), (2.25, .7), (3.65, 1.0), (5.35, .8), (6.05, 1.0), (7.75, .8))

    def more(t, b):
        breath(t, b)
        b.tail_yaw += 17 * math.sin(TAU * t / T * 2 + .6) + 5 * math.sin(TAU * t / T * 5)
        b.tail += 3 * math.sin(TAU * t / T * 2 - 1)
        for at_, much in beats:                                          # the tip flicks
            b.tail_curl += 44 * much * flick(t, at_, .42)
            b.tail_yaw += 9 * much * math.sin(TAU * (t - at_) / .42) * bump(t, at_, at_ + .1, at_ + .3, at_ + .42)
        b.ear_l += 24 * flick(t, 6.4)
        b.ear_r += 26 * flick(t, 2.4) + 18 * flick(t, 2.75)
    return act_clip(rig, "idle", Act(rig, T, table, feet, more), True, Style(), steps=[("rh", 2.50, .15), ("lf", 4.75, .2), ("rh", 7.50, .15), ("lf", 8.45, .15)], moments=[dict(kind="exhale", at=1.2, strength=.25), dict(kind="exhale", at=5.7, strength=.25)])


def stretches(rig, T=4.6):
    """The long stretch: both fore paws far out, the chest down between them, the rump high, the tail over it; a yawn at the bottom of it; then it pulls itself together again."""
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    out = {"lf": home["lf"] + .66, "rf": home["rf"] + .70}
    step(feet, "lf", .12, .46, home["lf"], out["lf"], .09)
    step(feet, "rf", .42, .78, home["rf"], out["rf"], .09)
    step(feet, "lf", 3.30, 3.66, out["lf"], home["lf"], .10)
    step(feet, "rf", 3.62, 4.02, out["rf"], home["rf"], .10)
    for k in FORE:
        feet[k]["load"] = [(0, 0), (.9, .3), (1.3, 1.9), (1.7, 1.2), (2.1, 2.0), (2.9, 1.8), (3.2, .3), (T, 0)]
    at_ = stood(rig)
    rows = [(0, at_), (.30, dict(shoulder=1.05, hip=1.38, z=-.06)), (.80, dict(shoulder=.80, hip=1.44, loin=-6, chest=8, head=1.10, look=2, z=-.20)), (1.35, dict(shoulder=.56, hip=1.50, loin=-15, chest=15, head=.92, look=10, z=-.30)),
            (2.10, dict(shoulder=.53, hip=1.52, loin=-18, chest=17, head=1.02, look=26, z=-.33)), (2.80, dict(shoulder=.55, hip=1.50, head=1.00, look=20)), (3.25, dict(shoulder=.74, hip=1.42, loin=4, chest=2, head=1.05, look=2, z=-.20)),
            (3.75, dict(shoulder=.98, hip=1.34, loin=24, chest=-8, head=1.26, look=-4, z=-.05)), (4.15, at_ | dict(loin=16)), (T, at_)]
    table = trunk(rig, rows, {"tail": [(0, 0), (.7, -22), (1.5, -62), (2.7, -58), (3.4, -20), (4.1, 0), (T, 0)], "tail_curl": [(0, 0), (1.4, 26), (2.2, 44), (2.8, 40), (3.6, 0), (T, 0)],
                              "jaw": [(0, 0), (1.55, 0), (2.05, 27), (2.45, 31), (2.75, 22), (3.0, 0), (T, 0)], "ear_l": [(0, 0), (1.6, 0), (2.1, 34), (2.7, 30), (3.1, 0), (T, 0)], "ear_r": [(0, 0), (1.6, 0), (2.15, 34), (2.7, 30), (3.15, 0), (T, 0)],
                              "head_roll": [(0, 0), (1.7, 0), (2.4, 7), (3.0, 0), (T, 0)]})

    def strain(t, b):
        w = bump(t, 1.2, 1.6, 2.6, 2.95)
        b.x += .010 * w * math.sin(TAU * 7 * t) * .35
        b.loin_yaw += 6 * bump(t, 1.0, 1.7, 2.2, 2.9) * math.sin(TAU * (t - 1.2) / 1.7)
        b.tail_yaw += 14 * math.sin(TAU * t / 2.3) * bump(t, .2, 1.0, 3.6, 4.4)
        b.breath += .8 * math.sin(TAU * t / 2.3)
    return act_clip(rig, "idle_stretch", Act(rig, T, table, feet, strain), False, Style(), steps=[("lf", .46, .3), ("rf", .78, .3), ("lf", 3.66, .3), ("rf", 4.02, .3)], moments=[dict(kind="exhale", at=2.35, strength=.8)],
                    loose=tame().after(lids=lambda t: bump(t, 1.72, 2.12, 2.66, 3.02)))                      # a yawning cat squeezes its eyes shut


def kneads(rig, T=4.8):
    """Treads the ground with its fore paws, left, right, left, as a cat does that is well pleased: the claws take hold, the shoulders pump, the head sinks between them."""
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    even = -.16
    step(feet, "rf", .10, .42, home["rf"], even, .06)
    beat, n = .46, 7
    for i in range(n):
        k, t0 = FORE[i % 2], .52 + i * beat
        z = home["lf"] if k == "lf" else even
        q = feet[k]
        q["y"] = q.get("y", [(0, 0)]) + [(t0, 0), (t0 + .17, .085), (t0 + .36, 0)]
        q["pitch"] = q.get("pitch", [(0, 0)]) + [(t0, 0), (t0 + .12, 26), (t0 + .30, 4), (t0 + .38, 0)]
        q["lift"] = q.get("lift", [(0, 0)]) + [(t0 - .04, .05), (t0 + .17, -.05), (t0 + .48, .10)]
        q["load"] = q.get("load", [(0, 0)]) + [(t0, 0), (t0 + .20, -.4), (t0 + .44, 2.0), (t0 + .66, 1.0)]
        q["z"] = q["z"] + [(t0, z)]
    end = .52 + n * beat + .12
    for k in FORE:
        feet[k]["lift"] += [(end + .3, 0), (T, 0)]
        feet[k]["load"] += [(end + .3, 0), (T, 0)]
    step(feet, "rf", end + .15, end + .50, even, home["rf"], .06)
    at_ = stood(rig)
    table = trunk(rig, [(0, at_), (.55, dict(shoulder=at_["shoulder"] - .07, hip=at_["hip"] + .01, head=at_["head"] - .24, look=-10, chest=-6, loin=at_["loin"] + 6)), (end - .1, {}), (end + .6, at_), (T, at_)],
                  {"tail": [(0, 0), (.8, -30), (end, -34), (T, 0)], "tail_curl": [(0, 0), (.8, 22), (end, 26), (T, 0)], "ear_l_yaw": [(0, 0), (.8, 22), (end, 18), (T, 0)], "ear_r_yaw": [(0, 0), (.8, 22), (end, 18), (T, 0)]})

    def pumps(t, b):
        w = smooth(t, .4, .8) * (1 - smooth(t, end - .1, end + .3))
        a = math.pi * (t - .52 - .17) / beat
        b.x -= .030 * w * math.cos(a)
        b.chest_roll += 6.0 * w * math.cos(a)
        b.chest_yaw -= 4.0 * w * math.cos(a - .5)
        b.loin_yaw += 5.0 * w * math.cos(a - .9)
        b.neck_yaw += 5.0 * w * math.cos(a - .2)
        b.head_roll -= 6.0 * w * math.cos(a - .5)
        b.tail_yaw += 13 * w * math.sin(TAU * t / 1.9)
        b.tail_curl += 22 * w * max(0.0, math.sin(TAU * t / 1.1)) ** 3
        b.breath += .8 * math.sin(TAU * t / 1.6)
    return act_clip(rig, "idle_knead", Act(rig, T, table, feet, pumps), False, Style(), steps=[(FORE[i % 2], round(.52 + i * beat + .36, 3), .2) for i in range(n)], moments=[dict(kind="exhale", at=1.4, strength=.4), dict(kind="exhale", at=3.0, strength=.4)])


# ------------------------------------------------------------------------------------------------------------------- the great leap
SITS = dict(hip=.62, shoulder=1.12, loin=52, chest=-8, head=1.56, look=-6)
FACE = dict(chin=(.03, 1.26, 1.97), lick=(.03, 1.33, 1.99), ear=(.21, 1.86, 1.62), brow=(.18, 1.74, 1.89), nose=(.12, 1.44, 2.06), off=(.20, 1.24, 1.92))          # where the paw's joint goes on the head at rest, on the side of that paw


def to_face(rig, act, feet, k, rows, T):
    """The paw k goes with the head: rows [(time, one of FACE), ...]. act: the clip's trunk, which carries the head."""
    leg = rig.legs[k]
    way = [Curve([(t, FACE[n][c] * (leg.side if c == 0 else 1)) for t, n in rows], .05) for c in range(3)]
    for i in range(round(T * 60) + 1):
        t = i / 60
        _, fr = shape.body.pose_trunk(rig, act.body(t))
        M = fr[leg.carries]
        p = M[:3, :3].T @ (at(fr["head"], np.array([c(t) for c in way])) - M[:3, 3]) - leg.F
        for c, v in zip(("fx", "fy", "fz"), p):
            feet[k].setdefault(c, []).append((t, float(v)))


def washes(rig, T=8.0):
    """Sits down on its haunches, lifts a paw to its mouth and licks it, wipes it over ear and eye three times, the head going into the paw, looks up, and stands again."""
    home, k = rig.animal["stand"]["feet"], "rf"
    stands = stood(rig)
    b = rig.Trunk(**{f: v[0] for f, v in shape.solve(rig, {"at": [0], **{q: [v] for q, v in SITS.items()}}).items()})
    under = float(shape.places(rig, b)[0][2]) + .20 - rig.legs["lh"].F[2]                       # the hind paws beside the haunches, ahead of the hips
    feet = {q: {"z": [(0, home[q])]} for q in rig.legs}
    step(feet, "lh", .12, .42, home["lh"], under * .55, .08, 0)
    step(feet, "rh", .34, .68, home["rh"], under - .04, .08, 0)
    step(feet, "lh", .66, .94, under * .55, under + .04, .06, 0)
    step(feet, "lh", T - 1.52, T - 1.20, under + .04, home["lh"], .08, 0)
    step(feet, "rh", T - 1.10, T - .76, under - .04, home["rh"], .08, 0)
    up, down = 1.25, T - 2.45
    wipes = [2.95 + .78 * i for i in range(3)]
    table = trunk(rig, [(0, stands), (.20, dict(hip=stands["hip"] - .02, z=.02)), (.60, dict(hip=.94, shoulder=1.05, loin=34, chest=-6, head=1.50)), (1.05, SITS), (1.30, dict(head=1.54, look=-10)), (1.70, dict(head=1.36, look=-40, chest=-10)),
                        (2.75, {}), (3.0, dict(head=1.42, look=-34)), (down - .05, {}), (down + .35, dict(head=1.60, look=2, chest=-8)), (T - 1.75, dict(head=1.58)), (T - 1.15, dict(hip=.98, shoulder=1.02, loin=34, chest=-6, head=1.50, look=-6)), (T - .45, stands), (T, stands)],
                  {"x": [(0, 0), (1.0, 0), (up + .1, .055), (down + .2, .055), (down + .7, 0), (T, 0)], "roll": [(0, 0), (1.0, 0), (up + .1, 2), (down + .2, 2), (down + .7, 0), (T, 0)],
                   "tail": [(0, 0), (.35, 34), (.70, 64), (1.0, 44), (1.5, 18), (T - 1.85, 20), (T - 1.45, 70), (T - 1.0, 74), (T - .55, 30), (T - .12, 0), (T, 0)], "tail_yaw": [(0, 0), (.6, 10), (1.5, 34), (T - 1.7, 34), (T - .6, 0), (T, 0)], "tail_curl": [(0, 0), (.7, -14), (1.5, 10), (T - 1.85, 10), (T - 1.4, -20), (T - .6, 0), (T, 0)]})

    def busy(t, b):
        licks = bump(t, 1.70, 1.85, 2.70, 2.85)
        a = TAU * (t - 1.75) / .36
        b.head += licks * 5.0 * math.sin(a)
        b.neck += licks * 2.5 * math.sin(a - .5)
        b.jaw += licks * 9 * max(0.0, math.sin(a + .6))
        w = bump(t, 2.80, 3.15, down - .30, down + .10)
        for s in wipes:                                                  # into the paw as it comes over, out of it as it goes back
            q = bump(t, s, s + .24, s + .40, s + .74)
            b.head_roll += 11 * q
            b.head -= 9 * q
            b.head_yaw += 7 * q
            b.ear_r += 34 * bump(t, s + .10, s + .22, s + .34, s + .50)
        b.head_yaw += -13 * w
        b.neck_yaw += -9 * (w + .5 * licks)
        b.head_roll += 6 * w
        b.jaw += 4 * w
        b.breath += .8 * math.sin(TAU * t / 2.1)
        b.tail_curl += 30 * flick(t, 2.2, .5) + 34 * flick(t, 4.6, .5)
    act = Act(rig, T, table, feet, busy, clear=True)
    rows = [(0, "chin"), (up + .35, "chin"), (1.75, "lick"), (2.78, "lick")]
    for s in wipes:
        rows += [(s + .22, "ear"), (s + .40, "brow"), (s + .56, "nose"), (s + .68, "off")]
    to_face(rig, act, feet, k, [*rows, (down + .05, "chin"), (T, "chin")], T)
    feet[k] |= {"free": [(0, 0), (up, 0), (up + .42, 1), (down, 1), (down + .42, 0), (T, 0)], "curl": [(0, 0), (up, 0), (up + .4, 58), (2.8, 62), (3.1, 34), (down - .2, 34), (down + .4, 0), (T, 0)],
                "load": [(0, 0), (up, 0), (T, 0)], "pitch": [(0, 0), (up, 0), (up + .2, 24), (down + .15, 24), (down + .40, 0), (T, 0)]}
    return act_clip(rig, "idle_wash", Act(rig, T, table, feet, busy, clear=True), False, Style(), steps=[("lh", .42, .2), ("rh", .68, .2), ("lh", .94, .15), ("rf", down + .42, .25), ("lh", T - 1.20, .2), ("rh", T - .76, .2)],
                    moments=[dict(kind="exhale", at=1.05, strength=.4), dict(kind="exhale", at=down + .5, strength=.5)])


def watches(rig, T=6.0):
    """Something moves out there. The head goes down and forward, the ears after it, one fore paw stays off the ground, and the whole cat is still, but for the tip of the tail; the eyes go along with it. Then it isn't worth it."""
    home = rig.animal["stand"]["feet"]
    feet = {q: {"z": [(0, home[q])]} for q in rig.legs}
    feet["rf"] |= {"z": [(0, home["rf"]), (.70, home["rf"]), (1.10, home["rf"] + .10), (4.35, home["rf"] + .10), (4.75, home["rf"])], "y": [(0, 0), (.70, 0), (1.10, .15), (1.4, .13), (4.35, .13), (4.75, 0)],
                   "pitch": [(0, 0), (.70, 0), (1.10, 46), (4.35, 44), (4.70, 0)]}
    stands = stood(rig)
    low = dict(hip=stands["hip"] - .05, shoulder=stands["shoulder"] - .09, head=stands["head"] - .20, look=-2, loin=stands["loin"] + 5, chest=-5, z=.07)
    way = [(0, 0), (.22, 0), (.50, 14), (1.6, 15), (4.0, -9), (4.5, -10), (5.2, 0), (T, 0)]
    table = trunk(rig, [(0, stands), (.25, dict(head=stands["head"] + .03)), (.62, dict(head=stands["head"] + .02, z=.01)), (1.15, low), (4.35, low | dict(z=.09)), (5.15, stands), (T, stands)],
                  {"head_yaw": way, "neck_yaw": [(t, v * .9) for t, v in way], "chest_yaw": [(t, v * .2) for t, v in way], "x": [(0, 0), (.55, 0), (1.0, .05), (4.3, .05), (4.9, 0), (T, 0)],
                   "tail": [(0, 0), (1.0, -12), (4.4, -12), (5.3, 0), (T, 0)], "ear_l_yaw": [(0, 0), (.12, -14), (4.3, -14), (4.55, 26), (5.0, 0), (T, 0)], "ear_r_yaw": [(0, 0), (.17, -14), (4.4, -14), (4.7, 26), (5.1, 0), (T, 0)]})
    beats = ((1.10, 1.0, 1), (1.52, .7, -1), (2.05, 1.1, 1), (2.36, .9, -1), (2.95, .7, 1), (3.30, 1.1, -1), (3.62, 1.0, 1), (4.15, .8, -1))

    def tip(t, b):
        for at_, much, side in beats:
            b.tail_curl += 40 * much * flick(t, at_, .34)
            b.tail_yaw += 15 * side * much * flick(t, at_, .40)
        b.breath += .35 * math.sin(TAU * t / 1.5)
    return act_clip(rig, "idle_watch", Act(rig, T, table, feet, tip), False, Style(), steps=[("rf", 4.75, .2)], moments=[dict(kind="exhale", at=4.6, strength=.6)])


UNDER = .42                       # metres the hind paws come in under the body as it gathers
CROUCH = dict(hip=.82, shoulder=.76, loin=38, chest=-4, head=1.22, look=20, z=-.12)
DOWN = 14                         # degrees nose down as it comes down


def gathers(rig, T=4.0):
    """Down on its hocks: the hind paws come in under the body one after the other, the front end sinks, the eyes go up to where it wants. Then the hips weave and the paws tread, as a cat's do before it leaps."""
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    step(feet, "rh", .06, .24, home["rh"], home["rh"] + UNDER - .08)
    step(feet, "lh", .16, .36, home["lh"], home["lh"] + UNDER + .06)
    for k, s in (("lh", .66), ("rh", 1.02)):                         # the heels come up in turn as the weight goes from one hind leg to the other
        while s + .3 < T:
            feet[k]["pitch"] += [(s, 0), (s + .14, 11), (s + .30, 0)]
            s += .72
    table = trunk(rig, [(0, stood(rig)), (.10, dict(z=-.02)), (.42, CROUCH), (.60, dict(hip=.80, shoulder=.74)), (T, {})], {"tail": [(0, 4), (.42, 58), (T, 58)], "tail_curl": [(0, 0), (.42, -16), (T, -16)]})

    def weave(t, b):
        w = smooth(t, .55, 1.0) * (1 - smooth(t, T - .7, T - .05))           # it comes to rest: the game holds the last picture for as long as the key is held
        a = TAU * (t - .55) / .72
        b.loin_yaw += 3.6 * w * math.sin(a)
        b.loin_roll += 3.2 * w * math.sin(a - .9)
        b.x += .018 * w * math.sin(a + .3)
        b.y -= .010 * w * (1 - math.cos(2 * a)) / 2
        b.chest_yaw -= 1.2 * w * math.sin(a - .4)
        b.head_yaw -= 1.0 * w * math.sin(a - .4)
        b.tail_yaw += 9 * w * math.sin(TAU * (t - .55) / 1.1 - 1) + 5 * smooth(t, .1, .5)
        b.tail_curl += 26 * w * max(0.0, math.sin(TAU * (t - .3) / .9)) ** 3
        b.breath += math.sin(TAU * t / 1.3)
    return act_clip(rig, "leap_gather", Act(rig, T, table, feet, weave), False, Style(), steps=[("rh", .24, .3), ("lh", .36, .3)], moments=[dict(kind="exhale", at=.3, strength=.4)])


def in_the_air(rig):
    """How everything hangs on the way down, for the end of the spring, the flight and the first picture of a landing."""
    return dict(pitch=-DOWN, loin=9, chest=-2, neck=13, head=-7, tail=30), dict(angle=(44, 39), long=(.93, .90), curl=6), dict(angle=(-30, -38), long=(.74, .78), curl=26)


def hangs(rig):
    """The trunk's height at which the fore paws just touch what the body stands on, as it comes down."""
    down, fore, hind = in_the_air(rig)
    return -lowest(rig, Act(rig, 1, {k: [(0, v)] for k, v in down.items()}, _hung(rig, fore, hind)), 0, FORE)


def springs(rig, T=.75, name="leap_spring", high=1.0):
    """Off the ground: both hind legs push as one until the whole cat is one line, the fore paws folded under the chest; then they reach out, the back bends over the top and the hind legs come after. The body leaves the ground in the first picture. high: how steep it goes."""
    down, fore, hind = in_the_air(rig)
    y = hangs(rig)
    feet = {k: {"free": [(0, 1)]} for k in rig.legs}
    up = 46 * high
    flown([rig.legs[k] for k in FORE], feet, [(0, dict(angle=(14, 4), long=(.70, .74), curl=34)), (.09, dict(angle=(8, 0), long=(.58, .60), curl=72)), (.22, dict(angle=(16, 8), long=(.57, .58), curl=74)),
                                              (.42, dict(angle=(52, 44), long=(.78, .72), curl=34)), (.60, dict(angle=(62, 57), long=(.95, .91), curl=10)), (T, fore)])
    flown([rig.legs[k] for k in HIND], feet, [(0, dict(angle=(-28, -22), long=(.74, .72), curl=0)), (.07, dict(angle=(-60, -56), long=.985, curl=18)), (.20, dict(angle=(-64, -58), long=(.975, .97), curl=44)),
                                              (.42, dict(angle=(-56, -48), long=(.90, .86), curl=52)), (.60, dict(angle=(-40, -44), long=(.78, .80), curl=38)), (T, hind)])
    table = dict(y=[(0, .02), (.07, .34), (.20, .30), (.45, .12), (T, y)], pitch=[(0, up * .62), (.07, up), (.18, up * .96), (.40, up * .42), (.60, -4), (T, down["pitch"])],
                 loin=[(0, 12), (.08, -20), (.20, -25), (.42, -8), (.60, 8), (T, down["loin"])], chest=[(0, 0), (.08, 7), (.22, 9), (.45, 3), (T, down["chest"])],
                 neck=[(0, 0), (.09, -16), (.24, -14), (.45, 0), (T, down["neck"])], head=[(0, 2), (.10, -12), (.26, -10), (.48, -4), (T, down["head"])],
                 tail=[(0, 58), (.10, 22), (.24, 4), (.44, 26), (T, down["tail"] + 6)], tail_curl=[(0, -16), (.3, 6), (T, 14)])
    return act_clip(rig, name, Act(rig, T, table, feet, soft=.02), False, Style(), moments=[dict(kind="takeoff", at=.02, strength=1.0), dict(kind="exhale", at=.08, strength=.9)], wind=8)


def flies(rig, T=1.2, name="leap_fly"):
    """On the way down, for as long as it takes: fore paws ahead and down, hind legs behind, the tail up and round, which keeps it straight."""
    down, fore, hind = in_the_air(rig)
    y, feet = hangs(rig), {k: {"free": [(0, 1)]} for k in rig.legs}
    ways = {k: (drift(T, 40 + i, 4.0, (1, 2)), drift(T, 50 + i, .025, (1, 2))) for i, k in enumerate(rig.legs)}
    for i, k in enumerate(rig.legs):
        q = fore if k in FORE else hind
        n = (FORE if k in FORE else HIND).index(k)
        flown([rig.legs[k]], feet, [(t, dict(angle=q["angle"][n] + ways[k][0](t), long=q["long"][n] + ways[k][1](t) * .8, curl=q["curl"])) for t in np.linspace(0, T, 13)])

    def air(t, b):
        s, c = math.sin(TAU * t / T), math.cos(TAU * t / T)
        standing.add(b, down)
        standing.add(b, dict(y=y, pitch=1.2 * s, loin=2.2 * c, loin_yaw=1.6 * s, neck=-1.4 * s, head=1.0 * s, tail=5 * c, tail_yaw=13 * s, tail_curl=14 + 10 * c, roll=1.0 * c, chest_yaw=-.8 * s))
    return act_clip(rig, name, Act(rig, T, {}, feet, air), True, Style(), wind=9)


def lands(rig, T=1.15, name="leap_land", deep=1.0, rests=0.0):
    """Down on the fore paws, one just after the other: elbows and shoulders give and the chest goes down between them; the back rounds and the hind paws come in close behind; then the whole cat takes the rest of it, softly, and rises.
    deep: how much it gives; rests: seconds it stays down."""
    home = rig.animal["stand"]["feet"]
    down, fore, hind = in_the_air(rig)
    y, stands = hangs(rig), stood(rig)
    b = rig.Trunk(**down, y=y)
    h, s, k, look, _ = shape.places(rig, b)
    first = dict(hip=h[1], shoulder=s[1], loin=down["loin"], chest=down["chest"], head=k[1], look=look, z=0.0)
    low = lambda a, z: z - (z - a) * deep
    w = rests
    rows = [(0, first), (.06, dict(hip=low(1.40, 1.45), shoulder=low(.92, 1.05), loin=18, chest=0, head=low(1.20, 1.35), look=-6, z=.03)),
            (.15, dict(hip=low(1.20, 1.36), shoulder=low(.70, .98), loin=44, chest=-5, head=low(.98, 1.25), look=-2, z=.07)), (.25, dict(hip=low(.92, 1.25), shoulder=low(.63, .97), loin=50, chest=-8, head=low(.96, 1.24), look=4, z=.06)),
            (.38, dict(hip=low(.80, 1.18), shoulder=low(.72, 1.02), loin=42, chest=-7, head=low(1.08, 1.32), look=6, z=.02))]
    if w:
        rows.append((.38 + w, dict(hip=low(.82, 1.18), shoulder=low(.70, 1.02), look=2)))
    rows += [(.62 + w, dict(hip=low(1.02, 1.28), shoulder=low(.90, 1.10), loin=30, head=low(1.32, 1.48), look=4, z=-.01)), (T - .12, stands | dict(hip=stands["hip"] - .015)), (T, stands)]
    feet = {k: {} for k in rig.legs}
    for i, k in enumerate(FORE):
        on = .0 + .035 * i
        feet[k] |= {"free": [(0, 0 if i == 0 else 1), (on, 0)] if i else [(0, 0)], "load": [(0, 0), (on + .10, 1.5), (.40 + w, 1.0), (.8 + w, 0)]}
    # where the fore paws touch: under where they hang
    P = Act(rig, 1, {a: [(0, v)] for a, v in down.items()} | {"y": [(0, y)]}, _hung(rig, fore, hind)).pose(0)[0]
    for i, k in enumerate(FORE):
        leg = rig.legs[k]
        toe = at(P[leg.parts[-1][0]], leg.T)
        z = float(toe[2] - leg.T[2])
        feet[k]["z"] = [(0, z), (.44 + w + .08 * i, z), (.62 + w + .08 * i, home[k])]
        feet[k]["y"] = [(0, 0), (.44 + w + .08 * i, 0), (.53 + w + .08 * i, .06), (.62 + w + .08 * i, 0)]
        feet[k]["pitch"] = [(0, 6 if i == 0 else 8), (.05 + .035 * i, 0), (.44 + w + .08 * i, 0), (.49 + w + .08 * i, 18), (.62 + w + .08 * i, 0)]
        if i:
            flown([leg], feet, [(0, dict(angle=fore["angle"][1], long=fore["long"][1], curl=6)), (.035, dict(angle=fore["angle"][1] - 4, long=.9, curl=0))])
    for i, k in enumerate(HIND):
        leg, on = rig.legs[k], .19 - .035 * i
        z = home[k] + (.62 - .10 * i) * (.6 + .4 * deep)
        feet[k] |= {"free": [(0, 1), (on - .05, .55), (on, 0)], "z": [(0, z), (.66 + w + .12 * i, z), (.88 + w + .12 * i, home[k])], "y": [(0, .10), (on, 0), (.66 + w + .12 * i, 0), (.77 + w + .12 * i, .07), (.88 + w + .12 * i, 0)],
                    "pitch": [(0, 30), (on, 14), (on + .10, 4), (.30, 0), (.66 + w + .12 * i, 0), (.72 + w + .12 * i, 20), (.88 + w + .12 * i, 0)], "load": [(on, 0), (on + .1, 1.3), (.5 + w, .8), (.8 + w, 0)]}
        flown([leg], feet, [(0, dict(angle=hind["angle"][i], long=hind["long"][i], curl=26)), (on, dict(angle=14, long=.66, curl=8))])
    table = trunk(rig, rows, {"tail": [(0, down["tail"]), (.12, 44), (.30, 40), (.60 + w, 14), (T, 4)], "tail_curl": [(0, 14), (.3, 20), (T, 0)], "jaw": [(0, 0), (.10, 5), (.4, 0)]})
    steps = [("lf", 0.0, 1.0), ("rf", .035, 1.0), ("rh", .155, .7), ("lh", .19, .7), ("lf", .62 + w, .2), ("rf", .70 + w, .2), ("lh", .88 + w, .2), ("rh", 1.0 + w, .2)]
    return act_clip(rig, name, Act(rig, T, table, feet, soft=.02, clear=True), False, Style(), steps=[q for q in steps if q[1] < T], moments=[dict(kind="landing", at=0.0, strength=.45 + .4 * deep * (1 if w else .5)), dict(kind="exhale", at=.12, strength=.6 + .3 * bool(w))])


# ---- the pounce
# How it hangs at the moment its paws strike, over the ground its place is on. The end of the spring, the flight, and the first picture of both landings.
STRIKE = dict(hip=1.12, shoulder=1.32, loin=0, chest=5, head=1.76, look=-18, z=0.0)
REACH = dict(angle=(70, 65), long=(1.09, 1.07), x=(.08, .11), curl=-4)
TRAIL = dict(angle=(-55, -65), long=(.67, .74), curl=46)
FAST = 7.0                        # metres a second its place goes as the paws strike


def braked(t, stops, since=0.0):
    """Metres its place has gone at t, from FAST to a stand between `since` and `stops`, evenly."""
    u = min(max(t - since, 0.0), stops - since)
    return FAST * (min(t, since) + u - u * u / 2 / (stops - since))


# What both endings begin with, whether the prey falls or stands: the code finds out as the blow falls, or a few pictures later.
BLOW = [(0, STRIKE), (.08, dict(hip=1.06, shoulder=1.31, loin=10, chest=2, head=1.76, look=-24, z=.01))]
BRACED = dict(rh=(.12, .42), lh=(.16, .36))              # when each hind paw comes down after the blow, and how far ahead of where it stands at rest


def claws(rig, keys):
    """The toes of the fore paws spread, also where a paw hangs in the air. keys: [(time, how far), ...]"""
    c = Curve(keys, .02)

    def loose(rig, frames, loop, style, fps, wind):
        for i, f in enumerate(frames):
            for k in FORE:
                rig.legs[k].spread(f, c(i / fps))
        return follow.run(rig, frames, loop, style, fps, wind)
    return loose


def treads(rig, feet, k, goes, spans, T, high=.10, first=None):
    """A foot over ground its place goes over: spans [(down, up, where in the world, from where it stands at rest), ...]; in between it swings. first: where it comes from, (z, y)."""
    zs, ys, ps, n = [], [], [], round(T * 60)
    for i in range(n + 1):
        t = i / 60
        on = next((q for q in spans if q[0] - 1e-9 <= t <= q[1] + 1e-9), None)
        if on:
            z, y, p = on[2] - goes(t), 0.0, 0.0
        else:
            a = max((q for q in spans if q[1] < t), default=None)
            b = min(q for q in spans if q[0] > t)
            t0, z0 = (a[1], a[2] - goes(a[1])) if a else (0.0, first[0])
            u = (t - t0) / (b[0] - t0)
            z = z0 + (b[2] - goes(b[0]) - z0) * smooth(u, 0, 1)
            y = high * math.sin(math.pi * u) ** 1.2 if a else first[1] * (1 - smooth(u, 0, 1))
            p = 34 * bump(u, 0, .28, .30, .85) - 8 * bump(u, .7, .92, .93, 1) if a else 20 * (1 - u)
        y += max(0.0, -math.sin(p * D)) * abs(rig.legs[k].H[2] - rig.legs[k].T[2])          # toes up: the heel is the lowest
        zs.append((t, z))
        ys.append((t, y))
        ps.append((t, p))
    feet[k] |= {"z": zs, "y": ys, "pitch": ps}


def pounces(rig, T=.40, name="pounce_spring"):
    """Off the ground, flat and fast: the hind legs push until the cat is one line, the fore paws come up cocked beside the chin; then both are thrown at what it wants, wide, toes apart. The eyes never leave it.
    The body leaves the ground in the first picture."""
    feet = {k: {"free": [(0, 1)]} for k in rig.legs}
    flown([rig.legs[k] for k in FORE], feet, [(0, dict(angle=(22, 8), long=(.62, .68), x=0.0, curl=44)), (.07, dict(angle=(38, 26), long=(.53, .55), x=(.03, .05), curl=84)), (.17, dict(angle=(60, 48), long=(.56, .54), x=(.10, .13), curl=70)),
                                              (.29, dict(angle=(72, 63), long=(.84, .78), x=(.14, .17), curl=14)), (T, REACH)])
    flown([rig.legs[k] for k in HIND], feet, [(0, dict(angle=(-22, -12), long=(.56, .54), curl=0)), (.045, dict(angle=(-48, -41), long=(.84, .82), curl=6)), (.085, dict(angle=(-61, -56), long=.985, curl=22)), (.18, dict(angle=(-68, -62), long=(.975, .97), curl=44)),
                                              (.30, dict(angle=(-62, -66), long=(.86, .90), curl=50)), (T, TRAIL)])
    for k in FORE:
        feet[k]["blade"] = [(0, 0), (.10, -8), (.26, 14), (T, 16)]
    table = trunk(rig, [(0, dict(hip=.96, shoulder=1.12, loin=24, chest=-3, head=1.44, look=4, z=.02)), (.07, dict(hip=1.12, shoulder=1.44, loin=-14, chest=8, head=1.74, look=-1, z=.10)),
                        (.18, dict(hip=1.17, shoulder=1.45, loin=-22, chest=10, head=1.76, look=-5, z=.08)), (.29, dict(hip=1.15, shoulder=1.38, loin=-12, chest=8, head=1.71, look=-8, z=.03)), (T, STRIKE)],
                  {"tail": [(0, 50), (.10, 20), (.22, 8), (T, 26)], "tail_curl": [(0, -14), (.2, 4), (T, 18)], "jaw": [(0, 0), (.22, 0), (T, 14)], "ear_l": [(0, 0), (.2, 0), (T, 20)], "ear_r": [(0, 0), (.2, 0), (T, 20)]})
    return act_clip(rig, name, Act(rig, T, table, feet, soft=.02, clear=True), False, Style(), moments=[dict(kind="takeoff", at=.02, strength=.9), dict(kind="exhale", at=.06, strength=1.0)], wind=9, loose=claws(rig, [(0, 0), (.18, 0), (.30, 2.2), (T, 2.2)]))


def hunts(rig, T=.8, name="pounce_fly"):
    """In the air with both paws out, for as long as it takes; only the tail works, to keep it straight."""
    feet = {k: {"free": [(0, 1)], "blade": [(0, 16 if k in FORE else 0)]} for k in rig.legs}
    for i, k in enumerate(rig.legs):
        q, a, b = REACH if k in FORE else TRAIL, drift(T, 60 + i, 2.5, (1, 2)), drift(T, 70 + i, .015, (1, 2))
        n = (FORE if k in FORE else HIND).index(k)
        one = {c: v[n] if isinstance(v, tuple) else v for c, v in q.items()}
        flown([rig.legs[k]], feet, [(t, one | dict(angle=one["angle"] + a(t), long=one["long"] - abs(b(t)))) for t in np.linspace(0, T, 9)])

    def air(t, b):
        s, c = math.sin(TAU * t / T), math.cos(TAU * t / T)
        standing.add(b, dict(tail=26 + 4 * s, tail_yaw=15 * s, tail_curl=18 + 9 * s, loin_yaw=1.4 * s, chest_yaw=-.8 * s, roll=.9 * s, jaw=14, ear_l=20, ear_r=20))
    return act_clip(rig, name, Act(rig, T, trunk(rig, [(0, STRIKE)]), feet, air), True, Style(), wind=10, loose=claws(rig, [(0, 2.2)]))


def struck(rig):
    """Where each fore paw is, and how it is turned, in the picture in which it strikes: {leg: (x, y, z off its place at rest, pitch)}"""
    a = Act(rig, 1, trunk(rig, [(0, STRIKE)]), _hung(rig, REACH, TRAIL))
    for k in FORE:
        a.feet[k]["blade"] = Curve([(0, 16)])
    P, out = a.pose(0)[0], {}
    for k in FORE:
        leg = rig.legs[k]
        M = P[leg.parts[-1][0]]
        out[k] = (*(at(M, leg.T) - leg.T), math.degrees(math.atan2(M[2, 1], M[2, 2])))
    return out


STAYS = .30                       # seconds in which its place comes to a stand, as the prey takes the blow


def takes_hold(rig, feet, was):
    """The first .08 s of both endings, for the paws: thrown at it, they stick."""
    for k in FORE:
        x, y, z, p = was[k]
        s = rig.legs[k].side
        feet[k] = {"free": [(0, 1), (.03, 0)], "x": [(0, x), (.05, x - s * .02), (.08, x - s * .03)], "y": [(0, y), (.05, y - .02), (.08, y - .05)], "z": [(0, z), (.05, z - .02), (.08, z - .04)],
                   "pitch": [(0, p), (.05, p - 10), (.08, p - 6)], "load": [(0, 2.2), (.05, 2.6), (.08, 2.6)], "blade": [(0, 16), (.08, 13)], "lift": [(0, 0), (.08, 0)]}
    flown([rig.legs[k] for k in FORE], feet, [(0, REACH)])
    for k in HIND:
        n, on = HIND.index(k), BRACED[k][0]
        feet[k] |= {"free": [(0, 1), (on - .04, .6), (on, 0)]}
        flown([rig.legs[k]], feet, [(0, {c: v[n] if isinstance(v, tuple) else v for c, v in TRAIL.items()}), (on, dict(angle=16, long=.62, curl=8))])


def more(feet, k, **keys):
    """Goes on with these channels of a foot."""
    for c, v in keys.items():
        feet[k][c] = feet[k].get(c, []) + v


def strikes(rig, T=1.85, name="pounce_hit"):
    """It falls. Both paws strike and take hold, a foot and more apart; the whole cat comes on behind them, the hind paws land close under it and brace; its weight bears down what it holds. Mouth to it, it stays a moment, the haunches high, treading once.
    Then it lets go, one paw after the other, and stands. From LETS_GO on it may walk or run off instead."""
    home, goes = rig.animal["stand"]["feet"], lambda t: braked(t, STAYS)
    end, stands, was = goes(T), stood(rig), struck(rig)
    feet = {k: {} for k in rig.legs}
    takes_hold(rig, feet, was)
    for i, k in enumerate(FORE):
        x, y, z, p = was[k]
        s, off = rig.legs[k].side, 1.04 + .16 * i
        mid, low = (y + .36) / 2, .33 + .03 * i
        more(feet, k, x=[(.26, s * (-.05 - .03 * i)), (off, s * (-.05 - .03 * i)), (off + .26, 0)], y=[(.17, mid + .06), (.31, low - .03), (.42, low + .02), (off, low), (off + .10, low + .10), (off + .27, 0)],
             z=[(.17, z - .16), (.31, z - .33), (.42, z - .35), (off, z - .35), (off + .27, home[k])], pitch=[(.17, p * .3), (.31, 14), (off, 12), (off + .10, 30), (off + .27, 0)],
             load=[(.30, 2.0), (off, 1.8), (off + .12, 0)], blade=[(.32, -4), (off, 0), (T, 0)], lift=[(.34, .06), (off, .05), (off + .25, 0)])
    for i, k in enumerate(("rh", "lh")):
        (on, z), back = BRACED[k], 1.18 + .24 * i
        spans = [(on, .70 if i else back, goes(on) + home[k] + z)] + ([(.90, back, goes(on) + home[k] + z + .08)] if i else []) + [(back + .24, T, end + home[k])]
        treads(rig, feet, k, goes, spans, T, .06, first=(0, .1))
        more(feet, k, load=[(on, 0), (on + .10, 1.4), (.6, .9), (1.1, 0)])
    rows = BLOW + [(.17, dict(hip=1.00, shoulder=1.14, loin=28, chest=-4, head=1.38, look=-20, z=.14)), (.29, dict(hip=1.02, shoulder=.90, loin=36, chest=-9, head=1.02, look=-26, z=.20)), (.40, dict(hip=1.08, shoulder=.82, loin=30, chest=-8, head=.95, look=-24, z=.22)),
                   (.62, dict(hip=1.12, shoulder=.88, loin=24, chest=-6, head=1.02, look=-18)), (.98, dict(hip=1.12, shoulder=.90, loin=24, head=1.10, look=-10, z=.20)),
                   (1.22, dict(hip=1.08, shoulder=1.04, loin=30, chest=-4, head=1.38, look=-4, z=.08)), (1.56, stands | dict(hip=stands["hip"] - .02)), (T, stands)]
    table = trunk(rig, rows, {"tail": [(0, 26), (.12, 44), (.30, 52), (.60, 30), (1.0, 26), (T, 4)], "tail_curl": [(0, 18), (.3, 26), (1.0, 12), (T, 0)], "jaw": [(0, 14), (.08, 14), (.20, 30), (.34, 30), (.42, 8), (1.0, 8), (1.1, 16), (1.4, 0), (T, 0)],
                              "ear_l": [(0, 20), (.08, 28), (.2, 36), (.9, 30), (1.3, 0), (T, 0)], "ear_r": [(0, 20), (.08, 28), (.2, 36), (.95, 30), (1.35, 0), (T, 0)],
                              "head_roll": [(0, 0), (.14, 0), (.36, 17), (.9, 14), (1.22, 0), (T, 0)], "neck_yaw": [(0, 0), (.14, 0), (.36, 9), (.9, 8), (1.22, 0), (T, 0)]})

    def works(t, b):
        w = bump(t, .34, .52, .85, 1.05)
        a = TAU * (t - .40) / .52
        b.chest_roll += 5.0 * w * math.sin(a)
        b.chest_yaw += 3.0 * w * math.sin(a - .4)
        b.loin_yaw -= 5.0 * w * math.sin(a - .9)
        b.x += .020 * w * math.sin(a - .3)
        b.tail_yaw += 24 * bump(t, .1, .3, 1.0, 1.5) * math.sin(TAU * (t - .1) / .62)
        b.breath += .8 * w * math.sin(a / 1.2)
    return act_clip(rig, name, Act(rig, T, table, feet, works, soft=.02, clear=True), False, Style(), steps=[("rh", .12, .8), ("lh", .16, .8), ("lh", .90, .2), ("lf", 1.31, .3), ("rh", 1.42, .2), ("rf", 1.47, .3), ("lh", 1.66, .2)],
                    moments=[dict(kind="hit", at=0.0, strength=1.0), dict(kind="grunt", at=.05, strength=.9), dict(kind="exhale", at=1.1, strength=.6)])


LETS_GO = 1.15                    # seconds of the hit from which walking off may break it off
BACK = (.29, .56, .32)            # from when until when its place goes back as it pushes itself off, and how many metres


def thrown_back(t):
    return -BACK[2] * smooth(t, *BACK[:2])


def rakes(rig, T=1.10, name="pounce_rake"):
    """It stands. The same blow; but what it has struck doesn't give way: the cat stands up against it on its hind legs, both paws pull down its front, once and short, the head up and out of its way; then it pushes itself off, comes down on all fours in front of it and is ready again."""
    home, goes, was, stands = rig.animal["stand"]["feet"], thrown_back, struck(rig), stood(rig)
    end = goes(T)
    feet = {k: {} for k in rig.legs}
    takes_hold(rig, feet, was)
    for i, k in enumerate(FORE):
        x, y, z, p = was[k]
        s, late, on = rig.legs[k].side, .02 * i, .56 + .045 * i
        more(feet, k, x=[(.20, s * -.04), (.36, s * -.02), (on, 0)], y=[(.13, y - .07), (.24 + late, y - .36), (.31 + late, y - .46), (.37 + late, y - .42), (on, 0)], z=[(.13, z - .04), (.31 + late, z - .05), (.37 + late, z - .05), (.45 + late, z - .30), (on, home[k])],
             pitch=[(.13, p * .5), (.24 + late, 4), (.31 + late, 10), (.37 + late, -34), (.47, 16), (on, 0)], load=[(.13, 2.8), (.31, 2.4), (.44, 0), (on, .1), (on + .08, 1.3), (T, 0)], blade=[(.20, 6), (.31, -4), (.40, 8), (on, 6), (.9, 0)], lift=[(on, 0), (on + .10, .05), (.9, 0)])
    for i, k in enumerate(("rh", "lh")):
        (on, z), back = BRACED[k], .58 + .11 * i
        treads(rig, feet, k, goes, [(on, back, goes(on) + home[k] + z), (back + .17, T, end + home[k])], T, .06, first=(0, .1))
        more(feet, k, load=[(on, 0), (on + .10, 1.6), (.5, 1.0), (back, 0)])
    rows = BLOW + [(.17, dict(hip=1.02, shoulder=1.36, loin=16, chest=3, head=1.90, look=-24, z=.02)), (.29, dict(hip=.97, shoulder=1.29, loin=20, chest=1, head=1.84, look=-26, z=.055)), (.39, dict(hip=.98, shoulder=1.30, loin=16, chest=2, head=1.88, look=-20, z=.05)),
                   (.50, dict(hip=1.03, shoulder=1.18, loin=18, head=1.74, look=-10, z=.05)), (.62, dict(hip=1.10, shoulder=.94, loin=24, chest=-6, head=1.46, look=-4, z=.03)), (.76, dict(hip=1.13, shoulder=.96, loin=18, head=1.44, look=-4, z=0)), (.95, stands), (T, stands)]
    table = trunk(rig, rows, {"tail": [(0, 26), (.12, 44), (.34, 40), (.60, 20), (T, 4)], "tail_curl": [(0, 18), (.3, 26), (T, 0)], "tail_yaw": [(0, 0), (.15, 0), (.36, 22), (.62, -18), (.86, 6), (T, 0)], "jaw": [(0, 14), (.08, 14), (.2, 30), (.40, 30), (.6, 12), (.9, 0), (T, 0)],
                              "ear_l": [(0, 20), (.08, 28), (.2, 36), (.6, 34), (.95, 0), (T, 0)], "ear_r": [(0, 20), (.08, 28), (.2, 36), (.65, 34), (1.0, 0), (T, 0)]})
    return act_clip(rig, name, Act(rig, T, table, feet, soft=.02, clear=True), False, Style(), steps=[("rh", .12, .8), ("lh", .16, .8), ("lf", .56, .7), ("rf", .605, .7), ("rh", .75, .3), ("lh", .86, .3)],
                    moments=[dict(kind="hit", at=0.0, strength=.8), dict(kind="grunt", at=.05, strength=.9), dict(kind="landing", at=.57, strength=.4), dict(kind="exhale", at=.62, strength=.6)])


RUNS_OUT = (.17, .80)             # seconds from which, and until when, its place comes to a stand after a miss


def misses(rig, T=1.30, name="pounce_miss"):
    """There is nothing there: the paws clap together on air and go straight on down to the ground; it folds up over them, the hind paws come down ahead of where they stood, and one short bound brings it to a stand. The head comes up first and looks for what it missed."""
    home, goes = rig.animal["stand"]["feet"], lambda t: braked(t, RUNS_OUT[1], RUNS_OUT[0])
    end = goes(T)
    stands = stood(rig)
    was = struck(rig)
    feet = {k: {} for k in rig.legs}
    spans = {"lf": [(.17, .31, goes(.17) + .40), (.53, T, end + home["lf"])], "rf": [(.21, .36, goes(.21) + .34), (.62, T, end + home["rf"])],
             "rh": [(.33, .60, goes(.33) + .50), (.80, T, end + home["rh"])], "lh": [(.38, .72, goes(.38) + .42), (.93, T, end + home["lh"])]}
    for k in rig.legs:
        on, i = spans[k][0][0], (FORE if k in FORE else HIND).index(k)
        fore = k in FORE
        treads(rig, feet, k, goes, spans[k], T, .13 if fore else .09, first=(was[k][2], was[k][1]) if fore else (0, .1))
        air = {c: v[i] if isinstance(v, tuple) else v for c, v in (REACH if fore else TRAIL).items()}
        feet[k] |= {"free": [(0, 1), (on - .05, .6), (on, 0)], "load": [(0, 0), (on, .2), (on + .09, 1.6), (spans[k][0][1], .4), (.9, 0)]}
        if fore:
            flown([rig.legs[k]], feet, [(0, air), (.07, dict(angle=62, long=.86, x=-.10, curl=10)), (on, dict(angle=30, long=.93, x=0.0, curl=4))])
            feet[k]["blade"] = [(0, 16), (.17, 14), (.32, -10), (.50, 12), (.7, 0), (T, 0)]
        else:
            flown([rig.legs[k]], feet, [(0, air), (.14, dict(angle=-52, long=.68, curl=46)), (on, dict(angle=22, long=.60, curl=10))])
    rows = [(0, STRIKE), (.08, dict(hip=1.20, shoulder=1.20, loin=4, chest=4, head=1.50, look=-14)), (.17, dict(hip=1.28, shoulder=1.02, loin=14, chest=0, head=1.28, look=-16, z=.03)), (.27, dict(hip=1.18, shoulder=.78, loin=46, chest=-8, head=1.06, look=-8, z=.06)),
            (.38, dict(hip=.96, shoulder=.80, loin=54, chest=-9, head=1.10, look=0, z=.04)), (.52, dict(hip=.94, shoulder=.98, loin=34, chest=-4, head=1.34, look=3, z=0)), (.68, dict(hip=1.08, shoulder=1.02, loin=22, chest=-3, head=1.42, look=2)),
            (.92, stands | dict(hip=stands["hip"] - .03, shoulder=stands["shoulder"] - .02, head=stands["head"] + .03)), (T, stands)]
    table = trunk(rig, rows, {"tail": [(0, 26), (.16, 50), (.34, 40), (.6, 18), (T, 4)], "tail_curl": [(0, 18), (.3, 24), (T, 0)], "jaw": [(0, 14), (.09, 4), (.3, 0), (T, 0)], "ear_l": [(0, 20), (.3, 10), (.6, 0), (T, 0)], "ear_r": [(0, 20), (.3, 10), (.6, 0), (T, 0)],
                              "head_yaw": [(0, 0), (.45, 0), (.72, 15), (.95, 13), (T, 0)], "neck_yaw": [(0, 0), (.45, 0), (.76, 12), (.95, 10), (T, 0)], "tail_yaw": [(0, 0), (.3, -16), (.62, 20), (.95, -9), (T, 0)]})
    return act_clip(rig, name, Act(rig, T, table, feet, soft=.02, clear=True), False, Style(), steps=[(k, q[0], .9 if j == 0 else .35) for k, w in spans.items() for j, q in enumerate(w)], moments=[dict(kind="landing", at=.17, strength=.7), dict(kind="exhale", at=.26, strength=.7)],
                    loose=claws(rig, [(0, 2.2), (.10, 2.2), (.17, 0)]))


# How far ahead of the blow the animal's place is at a time of these clips, metres. Before it: FAST. With these ways no foot that stands slides.
WAYS = {"pounce_hit": lambda t: braked(t, STAYS), "pounce_rake": thrown_back, "pounce_miss": lambda t: braked(t, RUNS_OUT[1], RUNS_OUT[0])}
# ---- end of the pounce


def dies(rig, T=3.2):
    """The forelegs give way, the hind end follows and the whole cat rolls onto its left side; the head and the tail come down last. It lies there with its legs out."""
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k])], "free": [(.84 + .03 * i, 0), (1.24 + .02 * i, 1)]} for i, k in enumerate(("lf", "rf", "lh", "rh"))}
    for legs, a, b in ((FORE, dict(angle=(20, 14), long=(.46, .50), curl=40), dict(angle=(38, 22), long=(.84, .80), curl=46)), (HIND, dict(angle=(6, 12), long=(.46, .50), curl=20), dict(angle=(-24, -4), long=(.86, .80), curl=30))):
        up = dict(x=(-.10, -.24))                                                  # the right one lies over the left one, its paw on the ground
        flown([rig.legs[k] for k in legs], feet, [(0, a | dict(x=(-.10, 0.0))), (1.0, a | dict(x=(-.10, 0.0))), (1.40, b | up), (1.52, b | dict(x=(-.10, -.20))), (1.66, b | up), (T, b | up)])
    table = dict(y=[(0, 0), (.13, .02), (.45, -.22), (.75, -.50), (1.02, -.62), (1.13, -.78), (1.25, -.97), (1.34, -.955), (1.48, -.98), (T, -.98)], x=[(0, 0), (.5, .02), (1.22, -.22), (T, -.24)],
                 roll=[(0, 0), (.13, 2), (.5, -5), (.78, -16), (1.02, -48), (1.24, -86), (1.36, -81), (1.50, -85), (T, -85)], pitch=[(0, 0), (.13, 3), (.5, -7), (.85, -5), (1.24, 0), (T, 0)],
                 loin=[(0, 0), (.6, 14), (1.2, 20), (1.7, 8), (T, 7)], chest=[(0, 0), (.6, -4), (1.5, 0), (T, 0)], loin_yaw=[(0, 0), (.9, -6), (1.4, 3), (T, 3)],
                 neck=[(0, 0), (.12, 16), (.5, -4), (1.0, 6), (1.5, -4), (T, -6)], head=[(0, 0), (.12, 12), (.6, 0), (1.5, -8), (T, -6)],
                 neck_yaw=[(0, 0), (.5, -8), (1.05, -24), (1.30, -16), (1.54, 12), (1.66, 7), (1.80, 11), (T, 11)], head_yaw=[(0, 0), (1.05, -10), (1.54, 10), (1.66, 5), (1.80, 9), (T, 9)],
                 jaw=[(0, 0), (.2, 14), (.8, 4), (1.6, 9), (T, 9)], tail=[(0, 0), (.2, 14), (.9, 4), (1.7, -4), (T, -6)], tail_yaw=[(0, 0), (.8, 14), (1.25, 10), (1.75, -9), (1.9, -5), (2.1, -8), (T, -8)], tail_curl=[(0, 0), (1.2, 20), (2.4, 44), (T, 44)])
    stands = rig.animal["stand"]["body"]

    def last(t, b):
        standing.add(b, stands, 1 - smooth(t, 0, .6))
        b.breath += 1.3 * math.sin(TAU * (t - 1.9)) * bump(t, 1.9, 2.1, 2.4, 2.8)
    return act_clip(rig, "death", Act(rig, T, table, feet, last, soft=.03), False, Style(),
                    moments=[dict(kind="grunt", at=.05, strength=.9), dict(kind="bodyfall", at=1.22, strength=1.0), dict(kind="headfall", at=1.54, strength=.5), dict(kind="exhale", at=2.3, strength=.8)])


def _hung(rig, fore, hind):
    q = {k: {"free": [(0, 1)]} for k in rig.legs}
    flown([rig.legs[k] for k in FORE], q, [(0, fore)])
    flown([rig.legs[k] for k in HIND], q, [(0, hind)])
    return q


def tame():
    """tame.py, the clips of the wild one."""
    q = importlib.util.spec_from_file_location("leopard_tame", Path(__file__).with_name("tame.py"))
    m = importlib.util.module_from_spec(q)
    q.loader.exec_module(m)
    return m


def throws():
    """throws.py, how the wild one throws her rider in the run."""
    q = importlib.util.spec_from_file_location("leopard_throws", Path(__file__).with_name("throws.py"))
    m = importlib.util.module_from_spec(q)
    q.loader.exec_module(m)
    return m


def clips(rig):
    return tame().clips(rig) | throws().clips(rig) | {"idle": lambda: stands(rig), "death": lambda: dies(rig), "idle_stretch": lambda: stretches(rig), "idle_knead": lambda: kneads(rig), "idle_wash": lambda: washes(rig), "idle_watch": lambda: watches(rig), "leap_gather": lambda: gathers(rig), "leap_spring": lambda: springs(rig), "leap_fly": lambda: flies(rig), "leap_land": lambda: lands(rig), "leap_land_hard": lambda: lands(rig, 1.7, "leap_land_hard", 1.12, .30),
            "pounce_spring": lambda: pounces(rig), "pounce_fly": lambda: hunts(rig), "pounce_hit": lambda: strikes(rig), "pounce_rake": lambda: rakes(rig), "pounce_miss": lambda: misses(rig)}
