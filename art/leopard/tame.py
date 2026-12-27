# SPDX-License-Identifier: MIT
"""The wild snow leopard, who hunts the player and then lets herself be tamed: she lies in wait, treads before she leaps, whirls round after a miss, sits and looks, eats out of a hand.

Told as in clips.py. New here: the tail laid on the ground bone by bone (`lies`), the eyelids (`shut`), and feet that stand still while her place turns under her (`stands_on`)."""
import copy
import importlib.util
import math
from pathlib import Path

import numpy as np

import shape
from kit import follow, gait
from kit.act import Act, Curve
from kit.clip import act_clip, drift, flick, gait_clip
from kit.follow import Style, arc
from kit.gait import FPS, TAU
from kit.space import D, Rx, Ry, about, at, bump, smooth, unit

_q = importlib.util.spec_from_file_location("leopard_moves", Path(__file__).with_name("clips.py"))          # by its place: other animals have a clips.py too
C = importlib.util.module_from_spec(_q)
_q.loader.exec_module(C)

FORE, HIND = C.FORE, C.HIND
TAIL = [f"tail_{i:03d}" for i in range(1, 13)]
LIDS = (("lid_up", 48), ("lid_up_half", 24), ("lid_low", -15), ("lid_low_half", -7.5))         # degrees each lid turns until the eye is shut
BALL = .0045                                                                                     # metres the ball draws back behind them
ROLLS = 16, 10                                                                                   # degrees it turns inwards and down as they shut: at the outer corner a gap stays, and yellow shone through it


# ------------------------------------------------------------------------------------------------------------------- tail and lids
def lies(rig, frames, heads, high, much=lambda t: 1.0, fall=2.2):
    """The tail on the ground. heads(t): which way each bone points, degrees round from straight back, + to her left; high(t): how high the end of each bone lies, metres; from the rump it comes down there in a soft bow, over `fall` times the height (or the skin folds where it bends). much(t): 0 leaves it as it swings by itself."""
    rest = np.array([rig.p[j] for j in TAIL] + [np.array(rig.animal["loose"]["tail"]["tip"], float) * [-1, 1, 1]])
    way = np.diff(rest, axis=0)
    long = np.linalg.norm(way, axis=1)
    run = np.cumsum(long)
    for i, f in enumerate(frames):
        t = i / FPS
        w = much(t)
        if w <= 0:
            continue
        a, up, R, p = heads(t), high(t), f["pelvis"][:3, :3], at(f["pelvis"], rest[0])
        drop = p[1] - up[0]
        u = np.clip(run / max(.8, fall * drop), 0, 1)
        up = np.array(up) + drop * (2 * u ** 3 - 3 * u ** 2 + 1) - .30 * max(.8, fall * drop) * (u ** 3 - 2 * u ** 2 + u)
        moves = {}
        for n, j in enumerate(TAIL):
            y = float(np.clip((up[n] - p[1]) / long[n], -.97, .97))
            flat = math.sqrt(1 - y * y)
            to = np.array([math.sin(a[n] * D) * flat, y, -math.cos(a[n] * D) * flat])
            if w < 1:
                to = unit(to * w + f[j][:3, :3] @ way[n] / long[n] * (1 - w))
            R = arc(R @ way[n] / long[n], to) @ R
            M = np.eye(4)
            M[:3, :3], M[:3, 3] = R, p - R @ rest[n]
            moves[j] = M
            p = p + to * long[n]
        f.update(moves)
    return frames


def shut(rig, frames, much):
    """The eyelids: much(t) from 0, open as in the model, to 1. The ball draws back a little meanwhile, as a cat's does: the lids are flat between their corners, and it would stand through them."""
    for i, f in enumerate(frames):
        w = much(i / FPS)
        for s in "LR":
            back = np.eye(4)
            back[:3, 3] = unit(np.array([(1 if s == "L" else -1) * .45, 0, 1.0])) * -BALL * smooth(w, 0, .5)
            r = smooth(w, .6, 1)
            f[f"eye_{s}"] = f.get(f"eye_{s}", f["head"]) @ back @ about(rig.p[f"eye_{s}"], Ry((-1 if s == "L" else 1) * ROLLS[0] * r) @ Rx(ROLLS[1] * r))
            for j, a in LIDS:
                f[f"{j}_{s}"] = f["head"] @ about(rig.p[f"eye_{s}"], Rx(a * w))
    return frames


def after(tail=None, lids=None, toes=None):
    """What an act_clip takes as `loose`: hair and tail swing first, then the tail is laid and the lids are moved."""
    def loose(rig, frames, loop, style, fps, wind):
        if toes:
            c = Curve(toes, .02)
            for i, f in enumerate(frames):
                for k in FORE:
                    rig.legs[k].spread(f, c(i / fps))
        follow.run(rig, frames, loop, style, fps, wind)
        if tail:
            lies(rig, frames, *tail)
        if lids:
            shut(rig, frames, lids)
        return frames
    return loose


# ------------------------------------------------------------------------------------------------------------------- lying in wait
LOW = dict(hip=.58, shoulder=.385, loin=22, chest=-5, head=.74, look=5, z=-.10)
PAWS = dict(lf=(.03, .18), rf=(.05, .04), lh=(.13, .36), rh=(.13, .46))                          # where each paw stands as she lies: how far out, and how far ahead of where it is at rest
BLADES = .075                                                                                    # metres the shoulder blades come up out of the back
BACK = (6, 10, 12, 8, 0, -10, -18, -22, -18, -6, 10, 22)                                        # the tail behind her
FLAT = (.19, .185, .18, .18, .175, .17, .165, .16, .15, .14, .13, .12)                             # how high it lies there


def in_wait(rig):
    feet = {k: {"x": [(0, x * rig.legs[k].side)], "z": [(0, z)]} for k, (x, z) in PAWS.items()}
    for k in FORE:
        feet[k]["lift"] = [(0, BLADES)]
    return feet


def tip(t, beats, base=BACK, high=FLAT):
    """The end of a lying tail flicks: beats ((when, how much, to which side), ...)."""
    a, y = list(base), list(high)
    for at_, much, side in beats:
        for n in range(6, 12):
            u = (n - 5) / 6
            a[n] += 46 * side * much * u * math.sin(math.pi * min(max((t - at_ - .03 * (n - 6)) / .52, 0), 1)) ** 2
            y[n] += .22 * much * u ** 1.5 * flick(t, at_ + .04 * (n - 6), .50)
    return a, y


def waits(rig, T=4.0):
    """Flat on the ground, ready, the shoulder blades above the back, the eyes on what she wants. Nothing moves but the breath, an ear, and the end of the tail."""
    beats = ((.45, 1.0, 1), (1.15, .7, -1), (2.10, 1.1, 1), (2.75, .8, -1))
    side = drift(T, 5, 1.0, (1, 2))

    def still(t, b):
        s = math.sin(TAU * t / 2.0)
        b.y += .004 * s
        b.breath += .9 * s
        b.head_yaw += .8 * side(t)
        b.head += .5 * side(t + 1)
        b.ear_l_yaw += -10 + 30 * bump(t, 1.30, 1.42, 1.95, 2.15)
        b.ear_r_yaw += -10 + 26 * bump(t, 2.85, 2.97, 3.40, 3.60)
    a = Act(rig, T, C.trunk(rig, [(0, LOW)]), in_wait(rig), still)
    return act_clip(rig, "crouch", a, True, Style(), moments=[dict(kind="exhale", at=.75, strength=.2), dict(kind="exhale", at=2.75, strength=.2)],
                    loose=after(tail=(lambda t: tip(t, beats)[0], lambda t: tip(t, beats)[1])))


TREAD, STILL, OFF = 1.20, 1.55, 1.70                                                             # seconds: until when she treads, until when she lies dead still, when she is off the ground


def wiggles(rig, T=OFF):
    """The sign that she comes. The rump rises, the hind paws tread, left, right, left, and the hips sway over them, more and more; then she is dead still; then the front end comes up and she is off: the last picture is the first one of `pounce_spring`."""
    feet, one = in_wait(rig), .20
    for i in range(5):
        k, s, big = ("rh", "lh")[i % 2], .16 + i * one, .6 + .12 * i
        z = PAWS[k][1] - (.02 if i < 3 else 0) * (i + 1) / 3
        q = feet[k]
        q["y"] = q.get("y", [(0, 0)]) + [(s, 0), (s + .09, .075 * big), (s + .19, 0)]
        q["pitch"] = q.get("pitch", [(0, 0)]) + [(s, 0), (s + .07, 26 * big), (s + .20, 0)]
        q["z"] = q["z"] + [(s, q["z"][-1][1]), (s + .19, z)]
    up = T - STILL
    for k in FORE:
        feet[k] |= {"free": [(0, 0), (STILL + .01, 0), (T - .01, 1), (T, 1)], "lift": [(0, BLADES), (STILL, BLADES + .02), (T, 0)], "pitch": [(0, 0), (STILL, 0), (STILL + up * .5, 30), (T, 30)], "y": [(0, 0), (STILL, 0), (T, .15)],
                    "load": [(0, 0), (.4, .4), (TREAD, 1.0), (STILL, 1.4), (T, 0)]}
    for k in HIND:
        z = feet[k]["z"][-1][1]
        feet[k]["z"] += [(TREAD + .02, z), (T, z)] if feet[k]["z"][-1][0] < TREAD else []
        feet[k] |= {"free": [(0, 0), (T - .05, 0), (T - .01, 1), (T, 1)], "load": [(0, 0), (TREAD, .6), (STILL, 1.4), (T, 0)]}
        feet[k].setdefault("pitch", [(0, 0)])
        feet[k]["pitch"] += [(STILL + .02, 0), (T, 14)]
    C.flown([rig.legs[k] for k in FORE], feet, [(0, dict(angle=(22, 8), long=(.62, .68), x=0.0, curl=44))])
    C.flown([rig.legs[k] for k in HIND], feet, [(0, dict(angle=(-22, -12), long=(.56, .54), curl=0))])
    high = dict(hip=.92, shoulder=.37, loin=20, chest=0, head=.76, look=2, z=-.06)
    rows = [(0, LOW), (.22, high), (TREAD - .10, high | dict(hip=.95)), (TREAD + .12, dict(hip=.78, shoulder=.345, loin=30, chest=-5, head=.72, look=3, z=-.19)), (STILL, {}), (STILL + up * .55, dict(hip=.86, shoulder=.72, loin=30, chest=-4, head=1.08, look=6, z=-.06)),
            (T, dict(hip=.96, shoulder=1.12, loin=24, chest=-3, head=1.44, look=4, z=.02))]
    table = C.trunk(rig, rows, {"tail": [(0, 20), (.3, 20), (STILL, 34), (T, 50)], "tail_curl": [(0, 0), (STILL, 0), (T, -14)], "ear_l_yaw": [(0, -10), (T, 0)], "ear_r_yaw": [(0, -10), (T, 0)]})

    def sways(t, b):
        w = smooth(t, .12, .75) * (1 - smooth(t, TREAD - .16, TREAD + .06))
        a = math.pi * (t - .16 - .10) / one                                                      # over the paw that stands, while the other one is up
        b.x += .105 * w * math.cos(a)
        b.loin_yaw += 15.0 * w * math.cos(a - .5)
        b.loin_roll += 11.0 * w * math.cos(a + .2)
        b.yaw -= 3.2 * w * math.cos(a - .3)
        b.chest_yaw += 3.2 * w * math.cos(a - .3)                                               # the head doesn't know of it
        b.breath += .8 * math.sin(TAU * t / 1.1) * (1 - smooth(t, TREAD, TREAD + .1))
    lay = lambda t: 1 - smooth(t, STILL - .02, T - .02)
    swing = lambda t: smooth(t, .1, .7) * (1 - smooth(t, TREAD - .1, TREAD + .15))
    heads = lambda t: [a + 34 * swing(t) * (n / 11) * math.sin(TAU * t / .80 - n * .28) for n, a in enumerate(BACK)]
    highs = lambda t: [y + (.20 * bump(t, .05, .3, TREAD, TREAD + .25) + .05) * .9 ** n for n, y in enumerate(FLAT)]
    return act_clip(rig, "crouch_wiggle", Act(rig, T, table, feet, sways, soft=.02, clear=True), False, Style(), steps=[(("rh", "lh")[i % 2], round(.35 + i * one, 3), .25) for i in range(5)],
                    moments=[dict(kind="exhale", at=TREAD, strength=.3)], loose=after(tail=(heads, highs, lay)))


# ------------------------------------------------------------------------------------------------------------------- round again
TURNS = (.10, .72, -.70)                                                                         # she turns from when until when, seconds, and about which point, metres ahead of her place


def turned(t, side=1):
    """Where her place is and how far it is round: (metres to the left, metres ahead, degrees to the left), from where the whirl began. The code moves her this way, then no paw that stands slides."""
    a = 180 * smooth(t, *TURNS[:2])
    return side * -TURNS[2] * math.sin(a * D), TURNS[2] * (1 - math.cos(a * D)), side * a


def stands_on(rig, feet, key, way, spans, T, high):
    """A foot over ground its place turns and goes over. spans: [(down, up, when her place is right for where it stands), ...]: it stands where it would at that time."""
    leg, home = rig.legs[key], rig.animal["stand"]["feet"][key]
    here = [leg.T[0], leg.T[2] + home]

    def world(tc):
        x, z, a = way(tc)
        c, s = math.cos(a * D), math.sin(a * D)
        return np.array([x + here[0] * c + here[1] * s, z - here[0] * s + here[1] * c, a])
    def inside(w, t):
        """A place of the world as the animal has it at t: its x and z, and how it is turned."""
        x, z, a = way(t)
        c, s, q = math.cos(a * D), math.sin(a * D), w[:2] - [x, z]
        return np.array([q[0] * c - q[1] * s, q[0] * s + q[1] * c, w[2] - a])
    rows = {n: [] for n in ("x", "y", "z", "yaw", "pitch")}
    for i in range(round(T * FPS) + 1):
        t = i / FPS
        on = next((q for q in spans if q[0] - 1e-9 <= t <= q[1] + 1e-9), None)
        y = p = 0.0
        if on:
            q = inside(world(on[2]), t)
        else:
            a, b = max(q for q in spans if q[1] < t), min(q for q in spans if q[0] > t)
            u = (t - a[1]) / (b[0] - a[1])
            old, new, k = inside(world(a[2]), t), inside(world(b[2]), t), smooth(u, 0, 1)
            w = bump(u, 0, .4, .6, 1)                                                            # it goes with the body in the air, and with the ground as it leaves and lands
            q = (old + (new - old) * k) * (1 - w) + (inside(world(a[2]), a[1]) * (1 - k) + inside(world(b[2]), b[0]) * k) * w
            y, p = high * math.sin(math.pi * u) ** 1.2, 34 * bump(u, 0, .28, .32, .85) - 8 * bump(u, .7, .92, .93, 1)
        for n, v in (("x", q[0] - leg.T[0]), ("z", q[1] - leg.T[2]), ("yaw", q[2]), ("pitch", p), ("y", y + max(0.0, -math.sin(p * D)) * abs(leg.H[2] - leg.T[2]))):
            rows[n].append((t, float(v)))
    feet[key] |= rows


def whirls(rig, side, T=1.10):
    """Thrown round to face what she missed: the head goes first, then the forehand comes off the ground and swings over the hind paws, the back bent into the turn and the rump dragged after it, the tail thrown the other way. She comes down low, looking."""
    name = "whirl_left" if side > 0 else "whirl_right"
    way, end = lambda t: turned(t, side), C.stood(rig)
    near, far = ("l", "r") if side > 0 else ("r", "l")                                           # the side she turns to, and the other
    feet, steps = {k: {} for k in rig.legs}, []
    for k, high, spans in ((near + "f", .20, [(0, .10, 0), (.36, .52, .45), (.70, T, T)]), (far + "f", .26, [(0, .15, 0), (.45, .60, .54), (.80, T, T)]),
                           (far + "h", .13, [(0, .24, 0), (.42, .62, .50), (.84, T, T)]), (near + "h", .10, [(0, .36, .10), (.55, T, T)])):
        stands_on(rig, feet, k, way, spans, T, high)
        steps += [(k, q[0], .7 if i == 0 else .4) for i, q in enumerate(spans[1:])]
        if k in FORE:                                                                            # in the air it hangs from the shoulder that carries it round
            a, b = spans[0][1], spans[1][0]
            feet[k]["free"] = [(0, 0), (a, 0), (a + .4 * (b - a), .85), (b - .35 * (b - a), .85), (b, 0), (T, 0)]
            C.flown([rig.legs[k]], feet, [(0, dict(angle=24, long=.70, x=.03, curl=46)), (a, dict(angle=14, long=.70, x=.03, curl=46)), (b, dict(angle=34, long=.84, x=.03, curl=10))])
        feet[k]["load"] = [(0, 0)] + [p for q in spans[1:] for p in ((q[0], 0), (q[0] + .08, 1.6), (min(q[1], q[0] + .3), .2))]
    h, s, k = end["hip"], end["shoulder"], end["head"]
    rows = [(0, end), (.12, dict(hip=h - .18, shoulder=s - .10, loin=26, chest=-5, head=k - .10, look=2, z=-.10)), (.25, dict(hip=h - .26, shoulder=s + .05, loin=36, chest=-3, head=k + .10, look=-2, z=-.12)), (.42, dict(hip=h - .20, shoulder=s - .14, loin=36, chest=-6, head=k - .08, z=-.04)),
            (.60, dict(hip=h - .20, shoulder=s - .24, loin=30, head=k - .20, look=0, z=0)), (.80, dict(hip=h - .14, shoulder=s - .20, loin=22, head=k - .22, look=0)), (T, end)]
    turns = dict(head_yaw=[(0, 0), (.10, 26), (.24, 34), (.45, 24), (.66, 6), (.85, 0), (T, 0)], neck_yaw=[(0, 0), (.13, 30), (.27, 40), (.46, 28), (.68, 6), (.88, -2), (T, 0)], chest_yaw=[(0, 0), (.16, 13), (.30, 20), (.50, 13), (.72, -3), (T, 0)],
                 loin_yaw=[(0, 0), (.14, -10), (.32, -30), (.52, -22), (.74, 8), (.92, 2), (T, 0)], roll=[(0, 0), (.14, -4), (.30, -11), (.50, -7), (.74, 3), (T, 0)], loin_roll=[(0, 0), (.3, 6), (.6, 2), (T, 0)], head_roll=[(0, 0), (.24, 10), (.5, 4), (.75, 0), (T, 0)],
                 tail_yaw=[(0, 0), (.12, -12), (.30, -52), (.56, -30), (.78, 36), (.95, 14), (T, 0)])
    table = C.trunk(rig, rows, {k: [(t, v * side) for t, v in q] for k, q in turns.items()} | {"tail": [(0, 0), (.25, 34), (.55, 44), (.85, 20), (T, 0)], "tail_curl": [(0, 0), (.3, 26), (.7, 10), (T, 0)], "ear_l": [(0, 0), (.2, 16), (.7, 6), (T, 0)], "ear_r": [(0, 0), (.2, 16), (.7, 6), (T, 0)]})
    return act_clip(rig, name, Act(rig, T, table, feet, soft=.02, clear=True), False, Style(), steps=steps, moments=[dict(kind="snow", at=.15, strength=.8), dict(kind="exhale", at=.36, strength=.7)], loose=after(toes=[(0, 0), (.30, 1.6), (.62, 1.6), (.9, 0)]))


# ------------------------------------------------------------------------------------------------------------------- sitting and looking
UPRIGHT = dict(hip=.47, shoulder=1.255, loin=68, chest=-4, head=1.89, look=0)
ROUND = (30, 62, 94, 122, 145, 163, 177, 188, 199, 212, 228, 246)                               # the tail round her left side to the fore paws; its end lies beside them and has room to flick
DOWN = FLAT
HANGS = (0, 0, 0, 0, 0, 1, 3, 6, 9, 11, 13, 17), (.21, .21, .21, .21, .21, .21, .21, .21, .23, .30, .45, .62)          # the tail as `idle` begins: the rump comes up fast at the end, and its tip would still be curled a metre too high


def seated(rig):
    """(the row of the trunk, the feet) as she sits: the fore legs straight under the shoulders and close together, the hind paws either side of them, the rump on the ground."""
    b = rig.Trunk(**{f: v[0] for f, v in shape.solve(rig, {"at": [0], **{q: [v] for q, v in UPRIGHT.items()}}).items()})
    hip, sh = shape.places(rig, b)[:2]
    z = rig.legs["lf"].F[2] + .02 - sh[2]
    under = float(hip[2] + z) + .48 - rig.legs["lh"].F[2]
    feet = {"lf": {"x": [(0, -.05)], "z": [(0, 0)]}, "rf": {"x": [(0, .05)], "z": [(0, -.05)]}, "lh": {"x": [(0, .13)], "z": [(0, under)], "yaw": [(0, 14)]}, "rh": {"x": [(0, -.13)], "z": [(0, under - .05)], "yaw": [(0, -14)]}}
    return UPRIGHT | dict(z=z), feet


def blinks(t, at_, d=1.5):
    """A slow blink: a cat's way to say that all is well."""
    return bump(t, at_, at_ + d * .34, at_ + d * .54, at_ + d)


def sits(rig, T=6.0):
    """Sits with the tail round her paws and looks at you; her eyes close slowly, and open."""
    row, feet = seated(rig)
    beats, way = ((.9, .40, -1), (4.6, .50, -1)), drift(T, 8, 1.0, (1, 2))

    def calm(t, b):
        s = math.sin(TAU * t / 3.0)
        b.breath += .9 * s
        b.chest += .5 * s
        b.y += .003 * s
        b.head_yaw += 1.6 * way(t)
        b.head_roll += 1.5 * way(t + 1.7) + 4 * blinks(t, 2.2, 2.4)
        b.head -= 3 * blinks(t, 2.2, 2.0)
        b.ear_l_yaw += 24 * bump(t, .5, .65, 1.2, 1.4) + 6 * blinks(t, 2.2, 2.0)
        b.ear_r_yaw += 26 * bump(t, 4.1, 4.25, 4.7, 4.95) + 6 * blinks(t, 2.2, 2.0)
    return act_clip(rig, "sit_watch", Act(rig, T, C.trunk(rig, [(0, row)]), feet, calm), True, Style(), moments=[dict(kind="exhale", at=1.5, strength=.25), dict(kind="exhale", at=4.5, strength=.25)],
                    loose=after(tail=(lambda t: tip(t, beats, ROUND, DOWN)[0], lambda t: tip(t, beats, ROUND, DOWN)[1]), lids=lambda t: blinks(t, 2.2)))


def moves_over(feet, key, spans, end):
    """One foot's small steps from where it stands to `end` = {x, z, yaw}: spans ((up, down, how far along it is then, how high), ...). It turns and goes sideways only while it is up."""
    q = feet[key]
    start = {n: q.get(n, [(0, 0)])[-1][1] for n in end}
    old = 0.0
    for a, b, u, high in spans:
        C.step(feet, key, a, b, start["z"] + (end["z"] - start["z"]) * old, start["z"] + (end["z"] - start["z"]) * u, high, 0)
        for n in end:
            if n != "z":
                q.setdefault(n, [(0, start[n])])
                q[n] += [(a, start[n] + (end[n] - start[n]) * old), (b, start[n] + (end[n] - start[n]) * u)]
        old = u


def sits_down(rig, T=1.9):
    """Out of standing: the hind paws walk in under her, left, right, left, the rump goes down between them and settles, and the tail comes round to the paws. The last picture is the first one of `sit_watch`."""
    row, sat = seated(rig)
    home, stands = rig.animal["stand"]["feet"], C.stood(rig)
    feet, goal = {k: {"z": [(0, home[k])]} for k in rig.legs}, {k: {n: v[0][1] for n, v in q.items()} for k, q in sat.items()}
    for k, spans in (("lh", ((.14, .42, .55, .08), (.72, .98, 1, .06))), ("rh", ((.40, .74, 1, .09),)), ("rf", ((.24, .46, 1, .05),)), ("lf", ((.92, 1.14, 1, .05),))):
        moves_over(feet, k, spans, goal[k])
    h, z = stands["hip"], row["z"]
    rows = [(0, stands), (.20, dict(hip=h - .03, z=.10 * z)), (.62, dict(hip=.92, shoulder=1.15, loin=36, chest=-5, head=1.68, look=-5, z=.55 * z)), (1.14, row | dict(hip=row["hip"] - .008, shoulder=row["shoulder"] - .03, head=row["head"] - .06, look=-3)), (1.45, row), (T, row)]
    table = C.trunk(rig, rows, {"ear_l_yaw": [(0, 0), (.5, 14), (1.3, 0), (T, 0)], "ear_r_yaw": [(0, 0), (.6, 14), (1.4, 0), (T, 0)]})
    k = lambda t, n: smooth(t, .50 + .025 * n, 1.45 + .025 * n)  # noqa: E731
    heads = lambda t: [a + (b - a) * k(t, n) for n, (a, b) in enumerate(zip(HANGS[0], ROUND))]
    highs = lambda t: [a + (b - a) * smooth(t, .30, 1.10) for a, b in zip(HANGS[1], DOWN)]
    return act_clip(rig, "sit_down", Act(rig, T, table, feet, soft=.03, clear=True), False, Style(), steps=[("lh", .42, .2), ("rf", .46, .15), ("rh", .74, .2), ("lh", .98, .15), ("lf", 1.14, .15)], moments=[dict(kind="exhale", at=1.15, strength=.4)],
                    loose=after(tail=(heads, highs, lambda t: smooth(t, .12, .55))))


def sits_up(rig, T=1.6):
    """Out of sitting: she leans forward over the fore paws, the rump comes up, the hind paws go back one after the other, and the tail swings out behind her. It ends as `idle` begins."""
    row, sat = seated(rig)
    home, stands = rig.animal["stand"]["feet"], C.stood(rig)
    feet = {k: {n: list(v) for n, v in q.items()} for k, q in sat.items()}
    for k, spans in (("rh", ((.34, .66, 1, .09),)), ("lh", ((.58, .90, 1, .09),)), ("lf", ((.84, 1.04, 1, .05),)), ("rf", ((1.02, 1.22, 1, .05),))):
        moves_over(feet, k, spans, {n: 0.0 for n in sat[k]} | {"z": home[k]})
    z = row["z"]
    rows = [(0, row), (.24, dict(hip=row["hip"] + .07, shoulder=row["shoulder"] - .10, loin=48, head=row["head"] - .16, look=-4, z=z + .10)), (.58, dict(hip=.92, shoulder=1.10, loin=32, chest=-4, head=1.62, look=-3, z=.75 * z)), (.98, stands | dict(hip=stands["hip"] - .02, z=.12 * z)), (1.25, stands), (T, stands)]
    table = C.trunk(rig, rows, {"ear_l_yaw": [(0, 0), (.3, 10), (1.0, 0), (T, 0)], "ear_r_yaw": [(0, 0), (.4, 10), (1.1, 0), (T, 0)]})
    k = lambda t, n: smooth(t, .10 + .022 * (11 - n), .95 + .022 * (11 - n))  # noqa: E731
    heads = lambda t: [b + (a - b) * k(t, n) for n, (a, b) in enumerate(zip(HANGS[0], ROUND))]
    highs = lambda t: [b + (a - b) * smooth(t, .35, 1.30) for a, b in zip(HANGS[1], DOWN)]
    return act_clip(rig, "sit_up", Act(rig, T, table, feet, soft=.03, clear=True), False, Style(), steps=[("rh", .66, .25), ("lh", .90, .25), ("lf", 1.04, .15), ("rf", 1.22, .15)], moments=[dict(kind="exhale", at=.30, strength=.3)], loose=after(tail=(heads, highs)))


# ------------------------------------------------------------------------------------------------------------------- out of the hand
HAND = np.array([.075, 1.322, 2.52])                                                             # where the meat lies: the horse's place for it (art/anim/feeding.py), so the player's `feed` fits
LIPS = np.array([0.0, 1.345, 2.045])                                                             # between the lips in front, at rest
SMELLS, TAKES, HAS, SITS = .95, 1.25, 2.05, 3.70                                                 # seconds: she waits a hand's breadth away, has her teeth in it, has got it off, sits again


def reaches(rig, row, point, tip=LIPS, more=None, rounds=40):
    """The row and the turns of neck and head with which `tip` of her head is at `point`: how far she leans out, how high she holds her head, how far she turns it. more: {field: degrees} on top."""
    x = np.array([row.get("z", 0.0), row["head"], 0.0])

    def where(x):
        q = {f: v[0] for f, v in shape.solve(rig, {"at": [0], **{k: [v] for k, v in (row | dict(head=x[1])).items() if k != "z"}}).items()}
        b = rig.Trunk(**q, z=x[0])
        for f, v in ((more or {}) | dict(neck_yaw=x[2] * 6, head_yaw=x[2] * 4)).items():
            setattr(b, f, getattr(b, f) + v)
        return at(shape.body.pose_trunk(rig, b)[1]["head"], tip) - point
    for _ in range(rounds):
        e = where(x)
        J = np.column_stack([(where(x + d) - e) / 1e-3 for d in np.eye(3) * 1e-3])
        x = x - np.clip(np.linalg.solve(J.T @ J + 1e-5 * np.eye(3), J.T @ e), -.06, .06)
    assert np.abs(where(x)).max() < 2e-3, where(x)
    return row | dict(z=float(x[0]), head=float(x[1])), float(x[2] * 6), float(x[2] * 4)


def eats(rig, T=4.8):
    """Sits before you, leans out over one paw, as long as she can be, the hind end ready to go; smells; takes the meat with her side teeth, pulls twice until she has it, draws back with it, and chews with her head aside. Sits, licks her lips, and shuts her eyes at you."""
    row, feet = seated(rig)
    out = dict(hip=.86, shoulder=.98, loin=22, chest=2, head=1.58, look=0, z=.50)
    near, ny, hy = reaches(rig, out, HAND + [.02, .03, -.13])
    bites = dict(head_roll=20)
    side = np.array([.055, 1.36, 1.985])                                                         # between the teeth of her left side
    on, ny2, hy2 = reaches(rig, near, HAND, side, bites)
    for k, a, b, far in (("lf", .20, 2.62, .34), ("rf", .52, 2.32, .24)):
        z = feet[k]["z"][0][1]
        feet[k]["z"] += [(a, z), (a + .36, z + far), (b, z + far), (b + .40, z)]
        feet[k] |= {"y": [(0, 0), (a, 0), (a + .18, .10), (a + .36, 0), (b, 0), (b + .2, .08), (b + .40, 0)], "pitch": [(0, 0), (a, 0), (a + .11, 28), (a + .36, 0), (b, 0), (b + .12, 24), (b + .40, 0)],
                    "load": [(0, 0), (a + .36, 0), (a + .50, 1.0), (b - .1, .8), (b, 0)]}
    for h in HIND:
        s = (.10, 0) if h == "lh" else (.16, .05)
        feet[h]["pitch"] = [(0, 0), (.30 + s[1], 0), (.80, 16), (2.70, 16), (3.30 + s[1], 0)]
    back = row | dict(head=row["head"] - .16, look=-12)
    rows = [(0, row), (.14, row | dict(head=row["head"] - .06, z=row["z"] - .02)), (.40, dict(hip=.66, shoulder=1.08, loin=38, chest=-2, head=1.55, look=-3, z=(row["z"] + near["z"]) / 2)), (SMELLS - .08, near), (SMELLS + .08, near), (TAKES, on), (HAS - .05, on),
            (HAS + .24, out | dict(z=near["z"] - .16, head=near["head"] - .08, look=-4)), (2.75, dict(hip=.70, shoulder=1.06, loin=38, chest=-3, head=1.50, look=-4, z=(row["z"] + near["z"]) / 2)), (3.35, back), (SITS, back), (4.25, row), (T, row)]
    t_ = lambda a, b: [(0, 0), (.30, 0), (SMELLS - .08, a), (SMELLS + .08, a), (TAKES, b), (HAS - .05, b), (HAS + .30, -.9 * b - 10), (3.2, -16), (SITS, -11), (4.25, 0), (T, 0)]
    table = C.trunk(rig, rows, {"neck_yaw": t_(ny, ny2), "head_yaw": t_(hy, hy2), "head_roll": [(0, 0), (SMELLS + .06, 0), (TAKES, 20), (HAS, 20), (HAS + .35, -13), (3.2, -15), (SITS, -8), (4.25, 0), (T, 0)],
                                "ear_l": [(0, 0), (.5, 8), (1.1, 14), (2.0, 20), (2.5, 4), (3.0, 0), (T, 0)], "ear_r": [(0, 0), (.5, 8), (1.1, 14), (2.0, 20), (2.5, 4), (3.0, 0), (T, 0)],
                                "jaw": [(0, 0), (SMELLS + .06, 0), (TAKES - .08, 19), (TAKES + .04, 6), (HAS, 6), (HAS + .2, 9), (2.45, 2), (T, 0)], "tail": [(0, 40), (T, 40)]})
    pulls = (1.45, 1.93)                                                                          # the player's hand gives way in these moments (`feed`)

    def alive(t, b):
        b.breath += .8 * math.sin(TAU * t / 2.4)
        smell = bump(t, .62, .78, 1.05, 1.16)
        b.breath += 1.4 * smell * math.sin(TAU * t / .27)
        b.head += .8 * smell * math.sin(TAU * t / .27 - .6)
        for s in pulls:
            q = bump(t, s - .10, s, s + .04, s + .20)
            b.neck += 2.6 * q
            b.head_roll += 6 * q
            b.head_yaw -= 3 * q
        chew = bump(t, HAS + .30, HAS + .45, SITS - .20, SITS)
        b.jaw += 9 * chew * max(0.0, math.sin(TAU * t / .40))
        b.head_roll += 2.4 * chew * math.sin(TAU * t / .40 - .5)
        b.head += 1.2 * chew * math.sin(TAU * t / .40)
        for s in (3.80, 4.08):                                                                   # licks her lips
            b.jaw += 6 * bump(t, s, s + .08, s + .12, s + .22)
            b.head += 1.6 * bump(t, s, s + .10, s + .13, s + .26)
    heads = lambda t: [a + 7 * math.sin(TAU * t / 1.6 - n * .3) * (n / 11) * bump(t, .3, .9, 2.4, 3.0) for n, a in enumerate(ROUND)]
    shuts = lambda t: .35 * bump(t, TAKES - .1, TAKES + .1, HAS, HAS + .3) + .55 * bump(t, HAS + .4, HAS + .7, 3.3, 3.6) + blinks(t, 3.95, .80) * (1 if t < T else 0)
    return act_clip(rig, "eat_hand", Act(rig, T, table, feet, alive, soft=.03, clear=True), False, Style(), steps=[("lf", .56, .2), ("rf", .88, .2), ("rf", 2.72, .2), ("lf", 3.02, .2)],
                    moments=[dict(kind="sniff", at=.62, strength=.4), dict(kind="exhale", at=.90, strength=.4), dict(kind="bite", at=TAKES, strength=.5), *[dict(kind="graze_pull", at=p, strength=.4) for p in pulls],
                             *[dict(kind="chew", at=round(2.35 + .40 * i, 2), strength=.3) for i in range(4)], dict(kind="chuff", at=3.70, strength=.5), dict(kind="exhale", at=3.70, strength=.4), dict(kind="purr", at=3.80, strength=.5)], loose=after(tail=(heads, lambda t: DOWN), lids=shuts))


# ------------------------------------------------------------------------------------------------------------------- creeping up
CREEPS = dict(hip=[.95, [.010, .08, 2]], shoulder=[.72, [.012, .36, 2]], loin=[20, [3, .05, 2]], chest=[-3, [2, .30, 2]], head=[.93], look=[3],
              also=dict(loin_yaw=[[-13, .03]], loin_roll=[[10, .31]], chest_yaw=[[9, .17]], chest_roll=[[-5, .45]], x=[[.030, .33]], tail=[14, [2, .3, 2]], tail_curl=[-4, [14, .30]], tail_yaw=[[16, .35]]))


TRAILS = (.32, .32, .32, .32, .32, .32, .32, .315, .315, .33, .36, .41)                       # the tail behind her, low and long


def creeps(rig, v=.9, frames=96, strides=2):
    """The walk of a cat that must not be seen: the chest just above the snow, the rump a little higher, the head low and level, as if it hung on a string; the shoulder blades go up and down by turns above the back, every paw reaches far and is put down slowly."""
    r = copy.copy(rig)
    r.animal = copy.deepcopy(rig.animal)                                                         # the accepted walk stays as it is
    q = r.animal["gaits"]["walk"]
    q |= dict(frames=frames, speed=v, duty=.72, lands={"lh": 0, "lf": .21, "rh": .5, "rf": .71}, body=shape.carried(rig, CREEPS))
    q["fore"] = q["fore"] | dict(H=[.13, .19, .13], hike=.115, droop=.06, over=.07)
    q["hind"] = q["hind"] | dict(H=[.11, .15, .10])
    g = gait.gait(r, "walk")

    def intent(t, ph, b, T):
        b.ear_l_yaw += -12 + 24 * bump(t, 1.30, 1.45, 1.80, 2.00)
        b.ear_r_yaw += -12
        b.breath += .8 * math.sin(TAU * t / (T / 2))
    long = lambda t: ([5 * math.sin(TAU * t / 3.2 - n * .35) + n * 1.6 * math.sin(TAU * t / 1.6 - n * .2) + 30 * (n > 7) * flick(t, 2.3 + .04 * n, .5) for n in range(12)], [y + .10 * (n > 8) * flick(t, 2.3 + .04 * n, .5) for n, y in enumerate(TRAILS)])
    return gait_clip(rig, "stalk", g, strides, Style(), intent, loose=after(tail=(lambda t: long(t)[0], lambda t: long(t)[1], lambda t: 1.0, 3.3)))


# ------------------------------------------------------------------------------------------------------------------- keep off


def hisses(rig, T=1.8):
    """Shrinks back on her haunches, ears flat, the mouth wide open; then one blow of the paw, quick as a whip, at the air between you; then she stands again and looks."""
    home, end = rig.animal["stand"]["feet"], C.stood(rig)
    feet = {q: {"z": [(0, home[q])]} for q in rig.legs}
    k = "rf"
    feet[k] |= {"free": [(0, 0), (.50, 0), (.66, 1), (1.12, 1), (1.24, 0), (T, 0)], "load": [(0, 0), (1.24, .1), (1.34, 1.0), (T, 0)], "blade": [(0, 0), (.66, -6), (.90, 16), (1.10, 4), (1.3, 0), (T, 0)], "pitch": [(0, 0), (.50, 0), (.62, 30), (1.12, 20), (1.24, 0), (T, 0)],
                "y": [(0, 0), (.50, 0), (.64, .12), (1.12, .10), (1.24, 0), (T, 0)]}
    C.flown([rig.legs[k]], feet, [(0, dict(angle=20, long=.62, x=0.0, curl=40)), (.50, dict(angle=20, long=.62, x=0.0, curl=40)), (.74, dict(angle=58, long=.58, x=.10, curl=70)), (.88, dict(angle=74, long=.97, x=.06, curl=4)),
                                    (.98, dict(angle=46, long=.98, x=-.22, curl=26)), (1.10, dict(angle=16, long=.84, x=-.08, curl=36)), (1.24, dict(angle=10, long=.80, x=0.0, curl=0))])
    h, s, e = end["hip"], end["shoulder"], end["head"]
    back = dict(hip=h - .30, shoulder=s - .26, loin=50, chest=-12, head=e - .20, look=9, z=-.34)
    rows = [(0, end), (.24, back), (.60, back | dict(z=-.36)), (.76, back | dict(shoulder=s - .08, head=e - .02, look=4, z=-.36)), (.90, dict(hip=h - .22, shoulder=s - .10, loin=30, chest=-4, head=e - .02, look=-4, z=-.04)), (1.02, dict(shoulder=s - .20, head=e - .16, z=-.06)),
            (1.24, back | dict(shoulder=s - .12, z=-.18)), (T, end)]
    table = C.trunk(rig, rows, {"jaw": [(0, 0), (.14, 4), (.30, 42), (.62, 39), (.80, 26), (.92, 42), (1.06, 26), (1.30, 6), (1.5, 0), (T, 0)], "ear_l": [(0, 0), (.16, 66), (1.25, 66), (1.6, 0), (T, 0)], "ear_r": [(0, 0), (.16, 66), (1.25, 66), (1.65, 0), (T, 0)],
                                "head_roll": [(0, 0), (.26, 7), (.70, 9), (.92, -8), (1.2, 2), (T, 0)], "x": [(0, 0), (.4, 0), (.62, .07), (1.1, .07), (1.35, 0), (T, 0)], "roll": [(0, 0), (.62, 3), (.90, -4), (1.3, 0), (T, 0)], "chest_yaw": [(0, 0), (.72, -9), (.94, 12), (1.25, 0), (T, 0)],
                                "neck_yaw": [(0, 0), (.72, 8), (.94, -10), (1.25, 0), (T, 0)], "tail": [(0, 0), (.3, 22), (1.0, 24), (1.45, 0), (T, 0)], "tail_yaw": [(0, 0), (.22, 34), (.48, -40), (.76, 48), (1.02, -26), (1.26, 6), (1.45, 0), (T, 0)], "tail_curl": [(0, 0), (.4, -26), (1.0, -22), (1.45, 0), (T, 0)]})
    narrow = lambda t: .52 * bump(t, .12, .26, 1.15, 1.45)
    return act_clip(rig, "hiss", Act(rig, T, table, feet, soft=.02, clear=True), False, Style(), steps=[("rf", 1.24, .5)], moments=[dict(kind="hiss", at=.20, strength=1.0), dict(kind="swing", at=.88, strength=.6), dict(kind="hiss", at=.90, strength=.8), dict(kind="exhale", at=1.35, strength=.4)],
                    loose=after(tail=(lambda t: HANGS[0], lambda t: HANGS[1], lambda t: smooth(t, 1.10, 1.68)), lids=narrow, toes=[(0, 0), (.6, 0), (.80, 2.4), (1.05, 2.4), (1.24, 0)]))


WAYS = {"whirl_left": lambda t: turned(t, 1), "whirl_right": lambda t: turned(t, -1)}


def clips(rig):
    return {"crouch": lambda: waits(rig), "crouch_wiggle": lambda: wiggles(rig), "whirl_left": lambda: whirls(rig, 1), "whirl_right": lambda: whirls(rig, -1), "sit_watch": lambda: sits(rig), "sit_down": lambda: sits_down(rig), "sit_up": lambda: sits_up(rig), "eat_hand": lambda: eats(rig),
            "stalk": lambda: creeps(rig), "hiss": lambda: hisses(rig)}
