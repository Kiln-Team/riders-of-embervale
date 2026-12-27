# SPDX-License-Identifier: MIT
"""The fox at work with its rider on its back: it takes up a scent (`scent`), follows it nose down (`scent_walk`), digs (`dig`) and pulls out what lies there (`dig_find`). The mousing leap is in clips.py.

Told as in tame.py. All of them begin and end with the hind paws where they stand, so that they go over into standing, into each other and out of `leap_land` without a paw sliding; `scent_walk` is the walk itself, stride for
stride, with another trunk over it, so the two blend at any moment. clips.py puts these among the fox's clips."""
import importlib.util
import math
from pathlib import Path

import numpy as np

_q = importlib.util.spec_from_file_location("fox_tame", Path(__file__).with_name("tame.py"))            # by its place, as there
T_ = importlib.util.module_from_spec(_q)
_q.loader.exec_module(T_)
L, FORE, HIND, MOUTH = T_.L, T_.FORE, T_.HIND, T_.MOUTH
from kit import body as B, clips as kit_clips, gait as gaits, standing  # noqa: E402
from kit.act import Act, Curve  # noqa: E402
from kit.clip import act_clip, flick, gait_clip  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import FPS, TAU  # noqa: E402
from kit.space import D, at, bump, smooth  # noqa: E402


def sounds(rig, clip, places):
    """Where each of its moments is heard: at a foot, or at the mouth."""
    for m in clip.moments:
        f = clip.frames[min(round(m["at"] * FPS), len(clip.frames) - 1)]
        k = places.get(m["kind"], "mouth")
        k = m.pop("foot", None) if k == "foot" else k
        m["pos"] = at(f["head"], MOUTH) if k == "mouth" else at(f[rig.legs[k].parts[-1][0]], rig.legs[k].T) * [1, 0, 1]
    return clip


# ------------------------------------------------------------------------------------------------------------------- a scent
SNIFFS, POINTS = (.46, .64, .82, 1.02, 1.20, 1.38), 1.90                                         # seconds
TRAIL = np.array([0.0, .20, 2.34])                                                               # where its mouth goes over the ground


def scent(rig, T=2.9):
    """The nose goes down and over the ground, to its left, to its right, sniffing; there! It holds still over the spot, then the head comes up, ears ahead, a fore paw in the air, the brush straight out behind: that way."""
    end, home = L.stood(rig), rig.animal["stand"]["feet"]
    h, s, k = end["hip"], end["shoulder"], end["head"]
    feet = {q: {"z": [(0, home[q])]} for q in rig.legs}
    T_.step(feet, "lf", .10, .34, home["lf"], home["lf"] + .26, .08)
    T_.step(feet, "lf", 2.52, 2.76, home["lf"] + .26, home["lf"], .07)
    up, down = 1.74, 2.44
    feet["rf"] |= {"free": [(0, 0), (up, 0), (up + .12, 1), (down - .06, 1), (down, 0), (T, 0)]}
    L.flown([rig.legs["rf"]], feet, [(0, dict(angle=4, long=.92, curl=0)), (up, dict(angle=6, long=.90, curl=10)), (up + .20, dict(angle=27, long=.67, curl=66)), (2.24, dict(angle=24, long=.70, curl=60)), (down, dict(angle=8, long=.92, curl=0))])
    low = T_.reaches(rig, dict(hip=h - .06, shoulder=s - .36, loin=9, chest=-8, head=1.02, look=-34, z=.30), TRAIL)
    points = end | dict(shoulder=s + .03, chest=2, head=k + .10, look=5, z=.09)
    rows = [(0, end), (.24, dict(hip=h - .02, shoulder=s - .16, head=k - .42, look=-16, z=.06)), (.46, low), (1.44, low | dict(z=low["z"] + .06)), (1.68, low | dict(z=low["z"] + .06, head=low["head"] - .03)), (POINTS + .04, points), (2.02, points | dict(head=k + .08)), (2.36, points | dict(head=k + .08)), (T, end)]
    table = T_.trunk(rig, rows, {"ear_l": [(0, 0), (.3, 10), (1.4, 10), (1.60, -10), (2.4, -10), (T, 0)], "ear_r": [(0, 0), (.3, 10), (1.4, 10), (1.66, -10), (2.4, -10), (T, 0)],
                                   "tail": [(0, 0), (.5, -6), (1.6, -4), (POINTS + .06, 16), (2.4, 14), (T, 0)], "tail_curl": [(0, 0), (1.6, 0), (POINTS + .1, -16), (2.4, -14), (T, 0)]})
    side = Curve([(0, 0), (.38, 0), (.74, 25), (1.18, -27), (1.44, -11), (1.70, -11), (POINTS, 0), (T, 0)])       # where the nose points, degrees to its left

    def alive(t, b):
        w = bump(t, .30, .46, 1.40, 1.56)
        b.head += 2.4 * w * math.sin(TAU * 5.6 * t)
        b.neck += 1.2 * w * math.sin(TAU * 5.6 * t + 1.2)
        b.breath += .7 * w * math.sin(TAU * 5.6 * t) + .6 * bump(t, 1.9, 2.0, 2.3, 2.6) * math.sin(TAU * 1.6 * t)
        a = side(t)
        b.chest_yaw += .30 * a                                                                   # the forehand goes with the nose, the rump against it, a moment later
        b.loin_yaw -= .34 * side(t - .10)
        b.chest_roll -= .14 * a
        b.loin_roll += .20 * side(t - .10)
        b.roll += .10 * a
        b.head_roll += .35 * a * w
        b.tail_yaw += w * 13 * math.sin(TAU * 1.5 * t)
        b.tail_curl_yaw += w * 22 * math.sin(TAU * 1.5 * t - 1.0)
    c = act_clip(rig, "scent", Act(rig, T, table, feet, alive, soft=.025, clear=True), False, Style(), steps=[("lf", .34, .25), ("rf", down, .3), ("lf", 2.76, .25)], moments=[dict(kind="sniff", at=t, strength=.4) for t in SNIFFS] + [dict(kind="points", at=POINTS, strength=.5)],
                 loose=T_.after(None, lambda t, a: (side(t) - a) * bump(t, .20, .46, 2.30, 2.70)))
    return sounds(rig, c, {})


def scent_walk(rig):
    """The walk with the nose on the trail: forehand low, neck stretched out, the nose a hand above the ground, however the body goes up and down, swinging from side to side as it reads; ears up, tail out."""
    g, start = gaits.speeds(rig, "walk")["walk"], gaits.starts(rig, "walk")
    last = np.array([-35.0, 5.0])
    swing = lambda t, T: 21 * math.sin(TAU * 2 * t / T) + 7 * math.sin(TAU * 3 * t / T + .8)  # noqa: E731

    far = []

    def nose(b, height, look):
        """Neck and head with which the mouth is so high and looks so steep."""
        nonlocal last
        x = last

        def miss(x):
            b.neck, b.head = x
            M = B.pose_trunk(rig, b)[1]["head"]
            return np.array([at(M, MOUTH)[1] - height, (math.asin(np.clip(M[1, 2], -1, 1)) / D - look) / 60])
        for _ in range(12):
            e = miss(x)
            if np.abs(e).max() < 1e-5:
                break
            J = np.column_stack([(miss(x + d) - e) / 1e-3 for d in np.eye(2) * 1e-3])
            x = x - np.clip(np.linalg.solve(J.T @ J + 1e-7 * np.eye(2), J.T @ e), -12, 12)
        if np.abs(miss(x)).max() > .01:
            print("   scent_walk: not reached", height, look, miss(x).round(3), x.round(1))
        last = x
        b.neck, b.head = x
        far.append(x)

    def extra(t, ph, b, T):
        b.neck_yaw *= .25
        b.head_yaw *= .25
        b.pitch -= 11.0                                                                          # the shoulders come down, the hips stay
        b.y -= .15
        b.loin -= 1
        b.chest += -7
        b.loin_yaw *= 1.15
        a = swing(t, T)
        b.chest_yaw += .22 * a
        b.head_roll += .25 * a
        b.ear_l += -4 + 9 * flick(t, 1.1, .24)
        b.ear_r += -4 + 9 * flick(t, 2.5, .24)
        b.tail += 7
        b.tail_curl -= 9
        s = bump(t % (T / 2), .10, .25, .95, 1.15)                                               # sniffs, and between them it lets the air out
        nose(b, .33 + .010 * s * math.sin(TAU * 18 * t / T), -27 + 2.0 * s * math.sin(TAU * 18 * t / T + .9))
    c = gait_clip(rig, "scent_walk", g, kit_clips.STRIDES, Style(), extra, start=start, loose=T_.after(None, lambda t, a: swing(t, 3.2) - .85 * a))
    print("scent_walk: neck and head from", np.min(far, 0).round(1), "to", np.max(far, 0).round(1))
    c.moments = [dict(kind="sniff", at=t, strength=.3) for t in (.30, .55, .80, 1.90, 2.15, 2.40)]
    return sounds(rig, c, {})


# ------------------------------------------------------------------------------------------------------------------- it digs
HOLE = np.array([0.0, 0.0, 1.62])                                                                # where it digs: metres ahead of its middle
LOOKS_IN, STANDS_AT = dict(hip=1.52, shoulder=.90, loin=6, chest=-4, head=1.05, look=-52, z=-.10), dict(lf=(-.05, .16), rf=(.05, .10))
STROKES = dict(lf=(.24, .76, 1.28), rf=(.50, 1.02, 1.54))                                        # when each paw strikes
RAKES, REACHES, ENDS = .17, .46, -.24                                                            # seconds it rakes; from where to where, metres ahead of where it stands at rest


def over_hole(rig, height, ahead=.06, look=LOOKS_IN["look"]):
    return T_.reaches(rig, LOOKS_IN | dict(look=look), HOLE + [0, height, ahead])


def dig(rig, T=2.4):
    """Rump up, elbows low: one paw after the other strikes ahead of the hole and rakes the earth out behind it, the shoulders rolling with them; then the nose goes in: still there? The tail wags all the while. It begins and ends with both paws on the ground."""
    home = rig.animal["stand"]["feet"]
    feet = {q: {"z": [(0, home[q])]} for q in HIND}
    for q in FORE:
        x, z = STANDS_AT[q]
        z += home[q]
        Z, Y, P, W = [(0, z)], [(0, 0)], [(0, 0)], [(0, .4)]
        for i, on in enumerate(STROKES[q]):
            if not i:
                Z += [(on - .19, z)]
                Y += [(on - .19, 0)]
                P += [(on - .19, 0)]
                W += [(on - .19, .2)]
            Z += [(on - .06, home[q] + REACHES + .04), (on, home[q] + REACHES), (on + RAKES, home[q] + ENDS), (on + RAKES + .08, home[q] + ENDS - .10)]
            Y += [(on - .09, .30), (on, .004), (on + RAKES, .004), (on + RAKES + .09, .20)]
            P += [(on - .09, 34), (on, 14), (on + RAKES * .6, 22), (on + RAKES + .07, 78)]
            W += [(on - .02, 0), (on + .05, 1.4), (on + RAKES, .2)]
        off = STROKES[q][-1] + RAKES
        Z += [(off + .30, z), (T, z)]
        Y += [(off + .30, 0), (T, 0)]
        P += [(off + .30, 0), (T, 0)]
        W += [(off + .30, 0), (off + .40, .4), (T, .4)]
        feet[q] = {"x": [(0, x)], "z": Z, "y": Y, "pitch": P, "load": W}
    high, low = over_hole(rig, .34, .44, -27), over_hole(rig, .16)                              # while the paws work the neck lies almost level: with a steep nose it had to fold up behind the ears
    table = T_.trunk(rig, [(0, low), (.20, high), (1.66, high), (2.02, low), (T, low)], {"ear_l": [(0, -8), (.2, 20), (1.7, 20), (1.95, -8), (T, -8)], "ear_r": [(0, -8), (.2, 20), (1.7, 20), (2.0, -8), (T, -8)]})
    C = STROKES["lf"][1] - STROKES["lf"][0]

    def works(t, b):
        w = bump(t, .06, .26, 1.62, 1.90)
        a = TAU * (t - STROKES["lf"][0]) / C                                                      # 0 as the left paw strikes, half a round later the right one
        side, both = math.cos(a - .9), math.cos(2 * a - 1.0)
        b.roll += 4.5 * w * side                                                                  # down on the side that rakes
        b.chest_roll += 5 * w * math.cos(a - .7)
        b.chest_yaw += 9 * w * math.cos(a - .2)
        b.loin_yaw += -12 * w * math.cos(a - .7)
        b.loin_roll += -8 * w * math.cos(a - 1.2)
        b.y -= .022 * w * both
        b.z -= .035 * w * both
        b.pitch += 1.6 * w * both
        b.head += 4 * w * math.cos(2 * a - 1.9)
        n = bump(t, 1.92, 2.02, 2.22, 2.36)                                                       # the nose in the hole
        b.head += 2.6 * n * math.sin(TAU * 6 * t)
        b.breath += .8 * n * math.sin(TAU * 6 * t)
        q = TAU * 6 * t / T
        b.tail += 26
        b.tail_curl -= 12
        b.tail_yaw += 19 * math.sin(q)
        b.tail_curl_yaw += 30 * math.sin(q - 1.0)
        b.loin_yaw += 3.5 * math.sin(q + .5)
    moments = sorted([dict(kind="dig", at=on, strength=.7, foot=q) for q in FORE for on in STROKES[q]] + [dict(kind="sniff", at=t, strength=.4) for t in (1.98, 2.15)], key=lambda m: m["at"])
    c = act_clip(rig, "dig", Act(rig, T, table, feet, works, soft=.02), True, Style(), steps=[], moments=moments, loose=T_.after(None, lambda t, a: -.80 * a))
    return sounds(rig, c, {"dig": "foot"})


GRIPS, OUT, SHAKES, ASKS = .30, 1.06, (1.46, 2.02), (2.62, 3.50)                                 # seconds: teeth on it; it comes loose; it shakes it; it looks round to its rider from when until when


def dig_find(rig, T=4.0):
    """Out of `dig`: the head goes into the hole, teeth on it, two tugs with the whole back, the rump low; it comes loose and the forehand flies up with it. A shake as with a mouse; then, very proud, it looks round over its right shoulder at whoever sits there: well? And stands."""
    end, home = L.stood(rig), rig.animal["stand"]["feet"]
    h, s, k = end["hip"], end["shoulder"], end["head"]
    feet = {q: {"z": [(0, home[q])]} for q in HIND}
    for q, (a, b) in dict(lf=(OUT + .02, OUT + .27), rf=(OUT + .08, OUT + .35)).items():
        x, z = STANDS_AT[q]
        feet[q] = {"x": [(0, x), (a, x), (b, 0)], "z": [(0, home[q] + z), (a, home[q] + z), (b, home[q])], "y": [(0, 0), (a, 0), ((a + b) / 2, .16), (b, 0)], "pitch": [(0, 0), (a, 0), (a + .08, 24), (b, 0)], "load": [(0, .4), (GRIPS, .9), (a, 0), (b, 0), (b + .07, 1.1), (b + .4, 0)]}
    first, bite = over_hole(rig, .16), over_hole(rig, .055)
    tug = lambda deep, back: bite | dict(hip=h - deep, shoulder=.99 + .02 * back, loin=8 + 40 * deep, chest=-6, z=bite["z"] - .10 * back, head=bite["head"] + .07 * back, look=-46)  # noqa: E731
    proud = end | dict(head=k + .18, shoulder=s + .03, look=4, chest=3)
    rows = [(0, first), (.12, first | dict(head=first["head"] + .07)), (GRIPS - .03, bite), (GRIPS + .05, bite), (.52, tug(.20, 1.0)), (.64, tug(.12, .55)), (.92, tug(.30, 1.7)), (OUT, tug(.32, 2.0)), (OUT + .18, dict(hip=h - .12, shoulder=s + .12, loin=10, chest=-2, head=k + .16, look=14, z=-.16)),
            (OUT + .36, end | dict(hip=h - .05, shoulder=s - .10, head=k - .06, z=-.05)), (SHAKES[1], end | dict(shoulder=s - .04, head=k - .02)), (ASKS[0] - .28, proud), (ASKS[1], proud | dict(head=k + .16)), (T, end)]
    table = T_.trunk(rig, rows, {"jaw": [(0, 0), (.10, 0), (GRIPS - .08, 22), (GRIPS, 5), (ASKS[1], 5), (T, 0)], "ear_l": [(0, -8), (GRIPS, 24), (OUT, 28), (OUT + .3, -6), (ASKS[0] - .22, -4), (ASKS[0] + .10, 48), (ASKS[1] + .10, 48), (ASKS[1] + .42, -4), (T, 0)],
                                "ear_r": [(0, -8), (GRIPS, 24), (OUT, 28), (OUT + .34, -6), (ASKS[0] - .30, -4), (ASKS[0], 52), (ASKS[1] + .14, 52), (ASKS[1] + .46, -4), (T, 0)],          # laid back under the hand that strokes it: upright the right one stood in its rider's face
                                "tail": [(0, 26), (.5, 14), (OUT, 10), (OUT + .24, 34), (2.2, 22), (ASKS[1], 20), (T, 2)], "tail_curl": [(0, -12), (OUT, -4), (OUT + .3, -16), (ASKS[1], -14), (T, 0)]})
    round_ = Curve([(0, 0), (ASKS[0] - .36, 0), (ASKS[0], 1), (ASKS[1], 1), (ASKS[1] + .40, 0), (T, 0)])

    def alive(t, b):
        g, c = bump(t, GRIPS, GRIPS + .10, .92, OUT), math.sin(TAU * 3.4 * (t - GRIPS))           # it worries it from side to side as it pulls
        b.chest_yaw += -9 * g * c
        b.loin_yaw += 17 * g * math.sin(TAU * 3.4 * (t - GRIPS) - .5)
        b.loin_roll += -8 * g * c
        b.roll += 3 * g * c
        b.head_roll += 10 * g * math.sin(TAU * 3.4 * (t - GRIPS) + .6)
        w = bump(t, SHAKES[0], SHAKES[0] + .10, SHAKES[1] - .20, SHAKES[1])                       # the shake: the head hard, the shoulders a little, the rump the other way
        a = TAU * 4.8 * (t - SHAKES[0])
        for f, x, late in (("head_roll", 24, 0), ("neck_roll", 12, .5), ("chest_roll", 5, 1.0), ("chest_yaw", 9, 1.0), ("loin_yaw", 9, 2.2), ("loin_roll", 6, 2.0)):
            setattr(b, f, getattr(b, f) + w * x * math.sin(a - late))
        b.ear_l_yaw += 22 * w * math.sin(a - .9)
        b.ear_r_yaw -= 22 * w * math.sin(a - .9)
        r = round_(t)
        b.chest_yaw -= 17 * r
        b.loin_yaw += 9 * r
        b.chest_roll += 3 * r
        b.loin_roll -= 4 * r
        b.head_roll -= (17 + 5 * bump(t, 2.8, 2.92, 3.10, 3.24)) * r                               # and aside: well? With its right side up the ear is out of the rider's face; laid back further than 52 degrees it showed a gap at its root
        v = smooth(t, OUT + .2, OUT + .5) * (1 - smooth(t, 3.4, 3.9)) + .9 * (1 - smooth(t, .1, .4))
        q = TAU * 2.5 * t
        b.tail_yaw += 19 * v * math.sin(q)
        b.tail_curl_yaw += 30 * v * math.sin(q - 1.0)
        b.loin_yaw += 4 * v * math.sin(q + .5)

    def neck(t, a):
        w, x = bump(t, SHAKES[0], SHAKES[0] + .10, SHAKES[1] - .20, SHAKES[1]), TAU * 4.8 * (t - SHAKES[0])
        return -.85 * a * (1 - smooth(t, OUT, OUT + .3)) * (1 - .3 * bump(t, GRIPS, .5, .9, OUT)) + 20 * w * math.sin(x + .4) - 106 * round_(t)
    c = act_clip(rig, "dig_find", Act(rig, T, table, feet, alive, soft=.02, clear=True), False, Style(), steps=[("lf", OUT + .27, .4), ("rf", OUT + .35, .4)],
                 moments=[dict(kind="tug", at=GRIPS + .12, strength=.6), dict(kind="tug", at=.80, strength=.7), dict(kind="free", at=OUT, strength=.7), dict(kind="shake", at=SHAKES[0], strength=.5), dict(kind="chuckle", at=ASKS[0], strength=.5)], loose=T_.after(None, neck))
    return sounds(rig, c, {})


def clips(rig):
    return {"scent": lambda: scent(rig), "scent_walk": lambda: scent_walk(rig), "dig": lambda: dig(rig), "dig_find": lambda: dig_find(rig)}
