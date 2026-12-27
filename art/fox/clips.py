# SPDX-License-Identifier: MIT
"""What the fox does its own way: the mousing leap. It hears something under the grass or the snow, freezes and gathers, springs up in a high bow and comes down on nose and fore paws, with the hind legs still in the air. And how it dies: onto its side, as a light animal does.

Told as the leopard's great leap is (art/leopard/clips.py, whose way of writing it down is used here): how high hips, shoulders and head are, and how the legs hang in the air.
The rider sits through all of it: the trunk dives by no more than DIVE degrees, the rest of the dive is the chest, the neck and the head."""
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

LEOPARD = Path(__file__).resolve().parents[1] / "leopard"
if str(LEOPARD) not in sys.path:
    sys.path.insert(0, str(LEOPARD))
_s = importlib.util.spec_from_file_location("leopard_leap", LEOPARD / "clips.py")
L = importlib.util.module_from_spec(_s)
_s.loader.exec_module(L)
from kit import gait as gaits, ride, standing, stepping  # noqa: E402
from kit.act import Act  # noqa: E402
from kit.clip import act_clip, drift  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import at, bump, smooth  # noqa: E402

FORE, HIND = ("lf", "rf"), ("lh", "rh")
UNDER = .34                       # metres the hind paws come in under the body as it gathers
DIVE = 27                         # degrees the trunk is nose down as it comes down
# The back is a bow from the push to the ground. Hips against chest, degrees, + rounded, off photographs of real pounces: leaving the ground 0 to 10, rising 40 to 50, at the top 75 to 80, diving 50 and
# less, touching 20 to 30. The trunk, and with it the saddle, is the top of the bow: loins and chest bend down from it on both sides.
TOP = dict(pitch=-14, loin=39, chest=-34, neck=-14, head=-6, tail=-2, tail_curl=2)              # .5 s after the push: over the top
DOWN = dict(pitch=-DIVE, loin=18, chest=-24, neck=-13, head=-3, tail=34, tail_curl=6)           # as it comes down on its fore paws, TOUCHES seconds after the push of a full leap; a short one meets the ground on the way there
OVER, TOUCHES = .5, 1.26
HANG_FORE, HANG_HIND = dict(angle=(48, 42), long=(.93, .90), curl=10), dict(angle=(-20, -30), long=(.70, .75), curl=38)
# The small leaps tip over the top in the same way, only less: the jump on the spot, and by the description's "leap" the hop out of the gallop.
DIP = dict(pitch=-20, loin=15, chest=-17, neck=10, head=5, tail=18, tail_curl=6)                 # as they come down
DIP_FORE, DIP_HIND = dict(angle=(46, 40), long=(.87, .84), curl=12), dict(angle=(8, -3), long=(.66, .70), curl=34)


def gather(rig, T=.95):
    """Stock still but for the ears, then down on the hocks: one hind paw after the other steps in, the eyes stay on one spot in the grass ahead; a last tread of the hips, and it holds its breath."""
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    L.step(feet, "rh", .08, .26, home["rh"], home["rh"] + UNDER - .06)
    L.step(feet, "lh", .20, .40, home["lh"], home["lh"] + UNDER + .04)
    low = dict(hip=1.17, shoulder=1.24, loin=19, chest=-3, head=1.70, look=-17, z=-.13)
    rows = [(0, L.stood(rig)), (.10, dict(z=-.02, look=-4)), (.46, low), (.70, dict(hip=1.14, shoulder=1.22, head=1.69)), (T, {})]
    table = L.trunk(rig, rows, {"tail": [(0, 2), (.45, 22), (T, 24)], "tail_curl": [(0, 0), (.45, -8), (T, -8)], "ear_l": [(0, 0), (.12, 14), (T, 16)], "ear_r": [(0, 0), (.16, 12), (T, 16)],
                                "head_roll": [(0, 0), (.14, 9), (.40, 9), (.62, -4), (T, 0)]})          # it turns its head a little to hear where the thing is

    def treads(t, b):
        w = smooth(t, .42, .52) * (1 - smooth(t, .76, .90))
        a = TAU * (t - .42) / .40
        b.loin_yaw += 2.6 * w * math.sin(a)
        b.loin_roll += 2.2 * w * math.sin(a - .9)
        b.tail_yaw += 7 * w * math.sin(a - 1.4)
    return act_clip(rig, "leap_gather", Act(rig, T, table, feet, treads), False, Style(), steps=[("rh", .26, .25), ("lh", .40, .25)], moments=[dict(kind="exhale", at=.3, strength=.3)])


def hangs(rig, down=DOWN, fore=HANG_FORE, hind=HANG_HIND):
    """The trunk's height at which the fore paws just touch the ground as it comes down."""
    return -L.lowest(rig, Act(rig, 1, {k: [(0, v)] for k, v in down.items()}, L._hung(rig, fore, hind)), 0, FORE)


def on_its_way(late, u):
    """What a dict of settings is, u of the way from TOP to DOWN."""
    return {k: TOP[k] * (1 - u) + DOWN[k] * u for k in late}


def springing(rig, T=OVER):
    """Straight up more than ahead: both hind legs push as one and the back is long for that one moment; then the front half goes over while the hips still rise, the fore paws hang together from the breast, and at the top nose, back and hips lie on
    one curve. From there it is on its way down: the keys go on beyond the clip, `fly` has the rest of them, so nothing stops in between. (charge.py lets it begin in the middle of a run.)"""
    y, half = hangs(rig), on_its_way(DOWN, .62)
    feet = {k: {"free": [(0, 1)]} for k in rig.legs}
    L.flown([rig.legs[k] for k in FORE], feet, [(0, dict(angle=(12, 6), long=(.80, .82), curl=26)), (.10, dict(angle=(24, 16), long=(.60, .62), curl=78)), (.26, dict(angle=(44, 36), long=(.56, .58), curl=88)), (.42, dict(angle=(54, 46), long=(.64, .62), curl=72)),
                                                (.58, dict(angle=(54, 47), long=(.78, .76), curl=40)), (.84, dict(angle=(50, 44), long=(.91, .88), curl=14)), (TOUCHES, HANG_FORE)])
    L.flown([rig.legs[k] for k in HIND], feet, [(0, dict(angle=(-4, 0), long=(.70, .69), curl=0)), (.09, dict(angle=(-40, -36), long=(.985, .98), curl=22)), (.22, dict(angle=(-54, -48), long=(.97, .96), curl=50)), (.38, dict(angle=(-50, -53), long=(.88, .90), curl=52)),
                                                (.56, dict(angle=(-38, -46), long=(.79, .83), curl=48)), (.84, dict(angle=(-25, -36), long=(.72, .77), curl=42)), (TOUCHES, HANG_HIND)])
    way = lambda f, *rise: [*rise, (T, TOP[f]), (.84, half[f]), (TOUCHES, DOWN[f])]  # noqa: E731
    table = dict(y=[(0, -.10), (.09, .20), (.24, .24), (T, .26), (.84, y), (TOUCHES, y)], pitch=way("pitch", (0, 11), (.09, 44), (.18, 38), (.30, 20)), loin=way("loin", (0, 17), (.09, -5), (.17, 5), (.30, 29)), chest=way("chest", (0, -2), (.09, 1), (.18, -7), (.31, -25)),
                 neck=way("neck", (0, -8), (.10, -8), (.26, -13)), head=way("head", (0, -10), (.10, -12), (.26, -16)), tail=way("tail", (0, 24), (.10, 6), (.26, -20)), tail_curl=way("tail_curl", (0, -8), (.3, -4)),
                 ear_l=[(0, 14), (.12, -8), (T, 6)], ear_r=[(0, 14), (.12, -8), (T, 6)])
    return Act(rig, T, table, feet, soft=.02)


def spring(rig):
    return act_clip(rig, "leap_spring", springing(rig), False, Style(), moments=[dict(kind="takeoff", at=.02, strength=.8), dict(kind="exhale", at=.08, strength=.6)], wind=5)


LONG = .78                        # seconds of `fly` in which even a full leap is down again; in a longer fall it rounds its back once more from here on, and goes round


def fly(rig, T=1.2):
    """Over the top and down: the bow opens slowly, the fore paws reach for the ground, the hind legs come under, the tail stands above. It goes on where `springing` stops."""
    way, feet = springing(rig), {k: {} for k in rig.legs}
    ways = {k: (drift(T, 60 + i, 2.4, (1, 2)), drift(T, 70 + i, .014, (1, 2))) for i, k in enumerate(rig.legs)}

    def of(what, t):
        """what(seconds since the push) as this clip goes through it: down, and from LONG on back to where it began, the last of it at the pace it went through there."""
        a, w = what(OVER + min(t, LONG)), smooth(t, LONG, T - .02)
        return a if w <= 0 else {k: a[k] * (1 - w) + v * w for k, v in what(OVER - min(T - t, .05)).items()}
    for i in range(round(T * 60) + 1):
        t = i / 60
        for k, leg in rig.legs.items():
            for f, v in of(lambda s: {f: c(s) for f, c in way.feet[k].items()}, t).items():
                feet[k].setdefault(f, []).append((t, v + leg.reach * (math.radians(ways[k][0](t)) * .8 if f == "fz" else ways[k][1](t) if f == "fy" else 0)))

    def air(t, b):
        s, c = math.sin(TAU * t / T), math.cos(TAU * t / T)
        standing.add(b, of(lambda s: vars(way.body(s)), t))
        standing.add(b, dict(loin_yaw=1.2 * s, tail=3 * (c - 1), tail_yaw=9 * s, tail_curl=4 * (c - 1), ear_l=2 * s, ear_r=-2 * s))
    return act_clip(rig, "leap_fly", Act(rig, T, {}, feet, air), True, Style(), wind=6)


def land(rig, T=.8, hard=False):
    """Fore paws and nose strike the same spot, the hips are still up and the back is still round: it opens from the front to the back as they come down; they come down close behind, and with the nose in the grass it pushes itself up again, whatever it caught between its teeth.
    hard: out of a high fall. It goes down until elbows and hocks nearly touch the grass, stays there a moment, shakes the ears and heaves itself up."""
    if hard:
        T = 1.25
    w = lambda t: t if t <= .16 else .16 + (t - .16) * (T - .16) / .64          # noqa: E731  the blow itself is as fast, everything after it takes longer
    home = rig.animal["stand"]["feet"]
    y, stands = hangs(rig), L.stood(rig)
    b = rig.Trunk(**DOWN, y=y)
    h, s, k, look, _ = L.shape.places(rig, b)
    first = dict(hip=h[1], shoulder=s[1], loin=DOWN["loin"], chest=DOWN["chest"], head=k[1], look=look, z=0.0)
    rows = [(0, first), (.07, dict(hip=h[1] - .05, shoulder=s[1] - .13, loin=22, chest=-25, head=k[1] - .20, look=look - 4, z=.05)), (.16, dict(hip=1.62 - .10 * hard, shoulder=1.02 - .10 * hard, loin=25, chest=-21, head=max(k[1] - .32, .98), look=-52, z=.08)),
            (w(.29), dict(hip=1.36 - .20 * hard, shoulder=1.00 - .11 * hard, loin=26 + 2 * hard, chest=-11, head=1.02 - .05 * hard, look=-46, z=.05)), (w(.44), dict(hip=1.27 - .13 * hard, shoulder=1.13 - .15 * hard, loin=18 + 4 * hard, chest=-4, head=1.34 - .17 * hard, look=-26, z=.01)), (T - .10, stands | dict(hip=stands["hip"] - .015, head=stands["head"] - .02)), (T, stands)]
    feet = {k: {} for k in rig.legs}
    P = Act(rig, 1, {a: [(0, v)] for a, v in DOWN.items()} | {"y": [(0, y)]}, L._hung(rig, HANG_FORE, HANG_HIND)).pose(0)[0]
    for i, k in enumerate(FORE):
        leg, on = rig.legs[k], .03 * i
        z = float(at(P[leg.parts[-1][0]], leg.T)[2] - leg.T[2])
        a, e = w(.40 + .11 * i), w(.40 + .11 * i) + .16
        feet[k] = {"free": [(0, 1), (on, 0)] if i else [(0, 0)], "load": [(0, 0), (on + .09, 1.4), (w(.36), .9), (w(.7), 0)], "z": [(0, z), (a, z), (e, home[k])], "y": [(0, 0), (a, 0), ((a + e) / 2, .06), (e, 0)],
                   "pitch": [(0, 7), (.05 + on, 0), (a, 0), (a + .05, 18), (e, 0)]}
        if i:
            L.flown([leg], feet, [(0, dict(angle=HANG_FORE["angle"][1], long=HANG_FORE["long"][1], curl=6)), (.03, dict(angle=HANG_FORE["angle"][1] - 3, long=.90, curl=0))])
    for i, k in enumerate(HIND):
        leg, on = rig.legs[k], .27 - .045 * i
        z = home[k] + .40 - .10 * i
        a, e = w(.50 + .10 * i), w(.50 + .10 * i) + .16
        feet[k] = {"free": [(0, 1), (on - .05, .5), (on, 0)], "z": [(0, z), (a, z), (e, home[k])], "y": [(0, .12), (on, 0), (a, 0), ((a + e) / 2, .06), (e, 0)], "pitch": [(0, 30), (on, 16), (on + .09, 3), (on + .14, 0), (a, 0), (a + .05, 18), (e, 0)],
                   "load": [(on, 0), (on + .09, 1.1), (w(.55), .5), (w(.75), 0)]}
        L.flown([leg], feet, [(0, dict(angle=HANG_HIND["angle"][i], long=HANG_HIND["long"][i], curl=40)), (on, dict(angle=8, long=.72, curl=10))])
    table = L.trunk(rig, rows, {"tail": [(0, DOWN["tail"]), (.12, 30), (w(.34), 24), (T, 2)], "tail_curl": [(0, 6), (w(.2), -8), (T, 0)], "jaw": [(0, 0), (.05, 11), (.15, 13), (.24, 0)], "ear_l": [(0, 6), (.08, -12), (w(.45), 4), (T, 0)], "ear_r": [(0, 6), (.08, -12), (w(.45), 4), (T, 0)]})
    steps = [("lf", 0.0, .8), ("rf", .03, .8), ("rh", .225, .6), ("lh", .27, .6), ("lf", w(.40) + .16, .2), ("rf", w(.51) + .16, .2), ("lh", w(.50) + .16, .2), ("rh", w(.60) + .16, .2)]
    return act_clip(rig, "leap_land_hard" if hard else "leap_land", Act(rig, T, table, feet, soft=.015, clear=True), False, Style(), steps=steps, moments=[dict(kind="landing", at=0.0, strength=.95 if hard else .55), dict(kind="exhale", at=.14, strength=1.0 if hard else .7)])


def jump(rig, T=.7):
    """The pounce in small, on the spot. The game has jumped already as it starts: nose up and off the hind legs, level and round over the top (.35 s), then the rump over the shoulders, the hind legs tucked and swung through, the brush behind and high."""
    y, low, feet = hangs(rig, DIP, DIP_FORE, DIP_HIND), -.06 * standing.long(rig), standing.home(rig)
    for i, k in enumerate(FORE):
        feet[k] |= {"free": [(0, 0), (.09, 1), (T, 1)], "pitch": [(0, 0), (.05, 20)]}
        L.flown([rig.legs[k]], feet, [(0, dict(angle=(4, 0)[i], long=.90, curl=16)), (.10, dict(angle=(18, 8)[i], long=.68, curl=64)), (.24, dict(angle=(40, 32)[i], long=.58, curl=86)), (.40, dict(angle=(50, 42)[i], long=.68, curl=66)), (.54, dict(angle=(48, 41)[i], long=.84, curl=30)),
                                      (T, {a: v[i] if isinstance(v, tuple) else v for a, v in DIP_FORE.items()})])
    for i, k in enumerate(HIND):
        feet[k] |= {"free": [(0, 0), (.05, 0), (.14, 1), (T, 1)], "pitch": [(0, 0), (.02, 0), (.10, 26)]}
        L.flown([rig.legs[k]], feet, [(0, dict(angle=(-6, 0)[i], long=.86, curl=8)), (.12, dict(angle=(-40, -36)[i], long=.975, curl=26)), (.23, dict(angle=(-52, -48)[i], long=.90, curl=48)), (.36, dict(angle=(-46, -50)[i], long=.68, curl=58)), (.52, dict(angle=(-16, -27)[i], long=.60, curl=50)),
                                      (T, {a: v[i] if isinstance(v, tuple) else v for a, v in DIP_HIND.items()})])
    way = lambda f, *rows: [*rows, (T, DIP[f])]  # noqa: E731
    table = dict(y=[(0, low), (.10, .04), (.24, .13), (.38, .14), (T, y)], pitch=way("pitch", (0, 4), (.11, 22), (.21, 18), (.35, 1), (.50, -14)), loin=way("loin", (0, 6), (.10, -3), (.20, 12), (.34, 34), (.50, 28)), chest=way("chest", (0, 0), (.10, 0), (.20, -9), (.34, -27), (.50, -25)),
                 neck=way("neck", (0, -3), (.12, -3), (.32, -5), (.52, 1)), head=way("head", (0, 0), (.12, -7), (.34, -3), (.52, 3)), tail=way("tail", (0, 0), (.12, 8), (.26, 10), (.40, 40), (.56, 42)), tail_curl=way("tail_curl", (0, 0), (.3, -4)), ear_l=[(0, 0), (.12, -8), (T, 4)], ear_r=[(0, 0), (.12, -8), (T, 4)])
    return act_clip(rig, "jump", Act(rig, T, table, feet, soft=.02), False, Style(), moments=[dict(kind="takeoff", at=.04, strength=1.0), dict(kind="exhale", at=.12, strength=.8)], wind=5)


def fall(rig, T=1.2):
    """On and on down, as the jump leaves off."""
    y, feet = hangs(rig, DIP, DIP_FORE, DIP_HIND), {k: {"free": [(0, 1)]} for k in rig.legs}
    ways = {k: (drift(T, 80 + i, 3.0, (1, 2)), drift(T, 90 + i, .018, (1, 2))) for i, k in enumerate(rig.legs)}
    for k in rig.legs:
        q, n = (DIP_FORE, FORE.index(k)) if k in FORE else (DIP_HIND, HIND.index(k))
        L.flown([rig.legs[k]], feet, [(t, dict(angle=q["angle"][n] + ways[k][0](t) - ways[k][0](0), long=q["long"][n] + (ways[k][1](t) - ways[k][1](0)) * .8, curl=q["curl"])) for t in np.linspace(0, T, 13)])

    def air(t, b):
        s, c = math.sin(TAU * t / T), math.cos(TAU * t / T)
        standing.add(b, DIP | {"y": y})
        standing.add(b, dict(pitch=1.0 * s, loin=1.6 * (1 - c), loin_yaw=1.2 * s, neck=-1.2 * s, tail=3 * (c - 1), tail_yaw=8 * s, tail_curl=4 * (c - 1), ear_l=4 + 2 * s, ear_r=4 - 2 * s))
    return act_clip(rig, "fall", Act(rig, T, {}, feet, air), True, Style(), wind=5)


def alights(rig, T=.75):
    """After a jump, or a fall that wasn't high: the fore paws first, the shoulders give, the back opens from the front to the rear as the hind paws come down under it, the brush is the last to arrive."""
    y, st, home = hangs(rig, DIP, DIP_FORE, DIP_HIND), L.stood(rig), rig.animal["stand"]["feet"]
    h, s, k, look, _ = L.shape.places(rig, rig.Trunk(**DIP, y=y))
    first, hip, sh, head = dict(hip=h[1], shoulder=s[1], loin=DIP["loin"], chest=DIP["chest"], head=k[1], look=look, z=0.0), st["hip"], st["shoulder"], st["head"]
    rows = [(0, first), (.06, dict(hip=h[1] - .03, shoulder=s[1] - .08, loin=18, chest=-18, head=k[1] - .09, look=look + 1, z=.02)), (.16, dict(hip=hip + .08, shoulder=sh - .22, loin=23, chest=-13, head=head - .34, look=-17, z=.03)),
            (.27, dict(hip=hip - .13, shoulder=sh - .15, loin=21, chest=-8, head=head - .24, look=-12, z=.01)), (.42, dict(hip=hip - .10, shoulder=sh - .02, loin=12, chest=-3, head=head - .05, look=-6, z=-.01)), (T - .10, st | dict(hip=hip - .012)), (T, st)]
    feet, steps = {}, []
    for i, k in enumerate(FORE + HIND):
        fore, on = k in FORE, (.05, .08, .19, .22)[i]
        q, n = (DIP_FORE, i) if fore else (DIP_HIND, i - 2)
        steps.append((k, on, 1.0 if fore else .8))
        feet[k] = {"free": [(0, 1), (on - .04, .6), (on, 0)], "z": [(0, home[k])], "y": [(0, .04 if fore else .10), (on, 0)], "pitch": [(0, 12 if fore else 26), (on, 5 if fore else 12), (on + .07, 0)], "load": [(on, 0), (on + .09, 1.2 if fore else 1.0), (.42, .5), (.68, 0)]}
        L.flown([rig.legs[k]], feet, [(0, {a: v[n] if isinstance(v, tuple) else v for a, v in q.items()}), (on, dict(angle=q["angle"][n] - 8, long=.90, curl=2) if fore else dict(angle=2, long=.76, curl=8))])
    table = L.trunk(rig, rows, {"tail": [(0, 5), (.13, 21), (.32, 17), (.52, 3), (T, 2)], "tail_curl": [(0, DIP["tail_curl"]), (.2, -6), (.45, 4), (T, 0)], "ear_l": [(0, 4), (.10, -10), (.45, 4), (T, 0)], "ear_r": [(0, 4), (.10, -10), (.45, 4), (T, 0)]})
    return act_clip(rig, "land", Act(rig, T, table, feet, soft=.015, clear=True), False, Style(), steps=steps, moments=[dict(kind="landing", at=.05, strength=1.0), dict(kind="exhale", at=.13, strength=.9)])


def death(rig, T=2.8):
    """Its legs fold, it tips over onto its right side; the head comes down last and lies on its cheek, the legs go slack, one more breath."""
    roll = [(0, 0), (.28, 3), (.54, 15), (.90, 84), (1.05, 79), (1.22, 84), (T, 84)]
    y = [(0, 0), (.12, .02), (.42, -.44), (.58, -.62), (.76, -.95), (.90, -1.17), (1.04, -1.12), (1.20, -1.19), (T, -1.19)]
    feet = {}
    # what each leg does: when it lets go of the ground, then its angle, length and how far it falls inwards (metres), first folded under it, then slack
    slack = {"lf": (.40, (34, 26), (.66, .84), (0, -.08)), "rf": (.46, (20, 40), (.60, .88), (0, -.16)), "lh": (.36, (-4, -20), (.64, .82), (0, -.14)), "rh": (.42, (10, -6), (.62, .90), (0, -.12))}
    home = rig.animal["stand"]["feet"]
    for k, (off, angle, long, fx) in slack.items():
        leg = rig.legs[k]
        feet[k] = {"z": [(0, home[k])], "free": [(0, 0), (off, 0), (off + .26, 1), (T, 1)], "slack": [(0, 1)]}
        under = k[0] == "r"                                             # the side it falls on: these fold away under it, or they would go through the ground
        fold = dict(angle=angle[0] + (24 if k[1] == "f" else 12), long=.44 if under else .56, x=-.24 if under else 0, curl=50)
        ends = lambda w, d, a=angle, l=long, f=fx: dict(angle=a[0] + (a[1] - a[0]) * w + d, long=l[0] + (l[1] - l[0]) * w, x=f[0] + (f[1] - f[0]) * w, curl=18 + 14 * w)          # noqa: E731
        L.flown([leg], feet, [(0, fold), (.72, fold), (.98, ends(.55, 6)), (1.35, ends(.92, -3)), (1.75, ends(1, 0)), (T, ends(1, 0))])
    table = dict(roll=roll, y=y, x=[(0, 0), (.4, .02), (.95, -.14), (T, -.14)], pitch=[(0, 0), (.13, 3), (.42, -5), (.70, -2), (1.0, 0), (T, 0)], loin=[(0, 0), (.13, -3), (.5, 13), (1.1, 6), (1.8, 9), (T, 9)], loin_yaw=[(0, 0), (.6, -4), (1.3, 3), (T, 3)],
                 chest=[(0, 0), (.5, -4), (1.2, -3), (T, -3)], chest_roll=[(0, 0), (.6, -4), (1.25, -9), (T, -9)], neck=[(0, 0), (.12, 14), (.48, -2), (1.0, -8), (1.5, -13), (T, -13)], neck_yaw=[(0, 0), (.14, 8), (.6, 13), (.92, 14), (1.24, 5), (1.36, 7), (1.5, 6), (T, 6)],
                 neck_roll=[(0, 0), (.6, -8), (1.24, -16), (T, -16)], head=[(0, 0), (.12, 14), (.5, 2), (1.3, -6), (T, -6)], head_yaw=[(0, 0), (.6, 7), (1.24, 5), (T, 5)], head_roll=[(0, 0), (.14, 8), (.6, -8), (1.26, -20), (T, -20)],
                 jaw=[(0, 0), (.1, 13), (.5, 4), (1.25, 9), (1.5, 5), (T, 5)], tail=[(0, 0), (.15, 22), (.6, 26), (1.2, 4), (T, 2)], tail_yaw=[(0, 0), (.5, -8), (1.0, -10), (1.45, 7), (T, 7)], tail_curl=[(0, 0), (.8, 14), (1.6, 6), (T, 6)],
                 ear_l=[(0, 0), (.1, 34), (.9, 26), (1.5, 14), (T, 14)], ear_r=[(0, 0), (.1, 34), (.9, 40), (T, 44)])
    stands = rig.animal["stand"]["body"]

    def last(t, b):
        standing.add(b, stands, 1 - smooth(t, 0, .5))
        standing.add(b, standing.BREATH, 1.2 * math.sin(TAU * (t - 1.8)) * standing.bump(t, 1.8, 2.0, 2.3, 2.7))
    return act_clip(rig, "death", Act(rig, T, table, feet, last, soft=.03), False, Style(),
                    moments=[dict(kind="grunt", at=.05, strength=.8), dict(kind="bodyfall", at=.90, strength=.8), dict(kind="headfall", at=1.24, strength=.4), dict(kind="exhale", at=2.2, strength=.7)])


class Halt(stepping.Pull):
    """The tail knows nothing of the brakes: it comes on past the body, over the back and to one side, swings through to the other and hangs still a moment after the feet do."""
    WHIP = (("tail_yaw", 27, 0), ("tail_curl_yaw", 70, .05), ("tail", 22, .02), ("tail_curl", 42, .07))          # degrees, seconds late; the springs swallow about half of it

    def trunk(self, t):
        b, S = super().trunk(t), self.S
        for k, x, late in self.WHIP:
            u, back = t - late, .55 if k.endswith("_yaw") else .25
            setattr(b, k, getattr(b, k) + x * self.hard * (bump(u, S - .44, S - .13, S - .11, S + .12) - back * bump(u, S - .04, S + .14, S + .15, S + .34)))
        return b


def beside(file):
    """Another script of the fox: hunt.py (nose on the ground, digging) and charge.py (the great leap out of the run). They build on this file: so they are asked only when somebody wants the clips."""
    q = importlib.util.spec_from_file_location(f"fox_{file}", Path(__file__).with_name(f"{file}.py"))
    m = importlib.util.module_from_spec(q)
    q.loader.exec_module(m)
    return m


def made(rig):
    """What the code has to know of the clips besides, for made.json."""
    return beside("charge").made(rig)


def clips(rig):
    halts = {n: lambda n=n, k=k: ride.stop_clip(rig, n, Halt(rig, gaits.gait(rig, k))) for n, k in (("stop", "gallop"), ("stop_short", "canter"))}
    return halts | {"jump": lambda: jump(rig), "fall": lambda: fall(rig), "land": lambda: alights(rig), "leap_gather": lambda: gather(rig), "leap_spring": lambda: spring(rig), "leap_fly": lambda: fly(rig), "leap_land": lambda: land(rig), "leap_land_hard": lambda: land(rig, hard=True), "death": lambda: death(rig)} | beside("hunt").clips(rig) | beside("charge").clips(rig)
