# SPDX-License-Identifier: MIT
"""What the crocodile has of its own: the death roll and lying low.

After films of alligators at a piece of meat and what is measured of them (Fish and others, 2007): the legs are pressed to the body first; the head is bent out of line by about 50 degrees, the tail by
about 100, and stays so; the turn begins at the head, the neck follows, then the trunk. In the water the whole animal goes round, three times. On land, with somebody on its back, it can't: there it
grips, braces its legs and wrenches with neck and tail, the trunk tips under the rider and never goes over.

Three endings each: it throws (roll), its teeth slip off somebody who stands like a tree (roll_slip), it bites into nothing (roll_miss). All three are the same until SPLIT, so the code can go over
from one into the other at that moment, or decide before."""
import functools
import importlib.util
import math
from pathlib import Path

import numpy as np

from kit.act import Act, Curve
from kit.clip import act_clip
from kit.drawn import Drawn, lift
from kit.follow import Style
from kit.gait import FPS, TAU
from kit.space import Rz, smooth
from kit.standing import alive, home, keys

_spec = importlib.util.spec_from_file_location("croc_tame", Path(__file__).with_name("tame.py"))
tame = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(tame)
LIDS = tame.LIDS
BLINKS = {"idle": ((2.20, 1), (6.05, 1), (6.42, .7)), "idle_look": ((.50, 1), (2.75, 1), (5.10, 1)), "idle_winded": ((2.30, 1),), "tread": ((2.00, 1), (7.70, 1), (8.10, .7)), "low": ((5.30, 1), (12.1, 1)),
          "low_swim": ((6.40, 1),), "swim": ((3.30, 1),), "swim_left": ((3.30, 1),), "swim_right": ((3.30, 1),), "lie": ((4.60, 1),)}          # seconds, and how far

BITE = .30                                                     # the jaws shut: the hit
SPLIT = {"roll_miss": .30, "roll_slip": 1.10, "roll_water_miss": .30, "roll_water_slip": 1.10}
GRIP = 13                                                      # degrees the jaws stand open round what they hold


def late(keys_, by, much=1.0):
    """The same curve later and as many times as big; it still begins and ends where it did."""
    last = keys_[-1][0]
    return [(t if t in (0, last) else min(t + by, last - .01 * (len(keys_) - i)), v * much) for i, (t, v) in enumerate(keys_)]


def steps(ways):
    """[(from, until, z, x)] -> the channels of a foot that goes there: up, over, and down flat."""
    at = ways[0][2:]
    z, x, y, p = [(0, at[0])], [(0, at[1])], [(0, 0)], [(0, 0)]
    for a, b, nz, nx in ways[1:]:
        m, far = (a + b) / 2, math.hypot(nz - at[0], nx - at[1])
        z += [(a, at[0]), (b, nz)]
        x += [(a, at[1]), (b, nx)]
        y += [(a, 0), (m, .05 + .16 * far), (b, 0)]
        p += [(a, 0), (a + .3 * (b - a), 22), (b, 0)]
        at = (nz, nx)
    return {"z": z, "x": x, "y": y, "pitch": p}


# ------------------------------------------------------------------------------------------------------------------- on land: it wrenches
def wrench(end, T):
    """The curve of the pull, 1 to the left and -1 to the right: a jerk, a moment of strain, the next jerk to the other side."""
    w = [(0, 0), (BITE, 0), (.52, 1), (.64, .93), (.92, -1), (1.04, -.93)]
    return w + {"": [(1.32, 1.05), (1.42, 1.0), (1.66, -1.15), (1.86, -.55), (T, 0)], "_slip": [(1.10, -.90), (1.24, .25), (1.45, -.08), (T, 0)]}[end]


def roll(rig, name="roll"):
    end = name.removeprefix("roll")
    if end == "_miss":
        return miss(rig, name)
    T = {"": 2.35, "_slip": 2.45}[end]
    w = wrench(end, T)
    strain = lambda t: math.sin(TAU * 11 * t) * sum(math.exp(-.5 * ((t - m) / .05) ** 2) for m in (.60, 1.0, *((1.38,) if not end else ())))
    head = lambda *more: [(0, 0), (.12, -9), (.25, 6), (BITE, 0), (.50, -4), *more, (T, 0)]
    table = dict(
        z=[(0, 0), (.11, -.09), (.28, .34), (.40, .30), (.60, .16), (.70, .17), (.98, .03), (1.08, .04)] + ([(1.38, -.10), (1.50, -.08), (1.72, .05), (T, 0)] if not end else [(1.26, -.24), (1.50, -.20), (T, 0)]),
        y=[(0, 0), (.12, -.10), (.26, -.05), (.50, -.13), (1.40 if not end else 1.05, -.13), (1.70, -.05), (T, 0)],
        pitch=[(0, 0), (.12, 2.5), (.28, -3), (.55, 1.5), (1.05, 2.0)] + ([(1.40, 2.0), (1.70, -1.5), (T, 0)] if not end else [(1.22, 5.0), (1.55, -1.0), (T, 0)]),
        roll=late(w, .10, -31), yaw=late(w, .06, 5), x=late(w, .10, .05),
        neck_yaw=late(w, .03, 27), neck_roll=late(w, .02, -26), head_yaw=late(w, 0, 13), head_roll=late(w, 0, -34),
        chest_yaw=late(w, .07, 9), chest_roll=late(w, .07, -6), loin_yaw=late(w, .16, 9), loin_roll=late(w, .16, 9),
        tail_yaw=late(w, .18, 62),
        neck=head((1.0, -6), *([(1.45, -4), (1.68, 13), (1.95, 3)] if not end else [(1.12, -6), (1.27, 16), (1.60, 12), (2.05, 9)])),
        head=[(0, 0), (.12, 12), (.24, 10), (BITE, 0), (T - .7, 0), (T, 0)],
        tail=[(0, 0), (.14, -6), (.30, 10), (.6, 5), (1.4, 5), (1.75, 9), (T, 0)],
        jaw=[(0, 0), (.10, 10), (.22, 37), (BITE, GRIP), (.40, GRIP - 1)] + ([(1.50, GRIP - 1), (1.62, 34), (1.78, 22), (2.05, 0), (T, 0)] if not end else
                                                                             [(1.07, GRIP - 1), (1.13, 0), (1.40, 2), (1.62, 27), (2.05, 24), (2.25, 0), (T, 0)]))
    live = alive(rig, 4.0, 4.0, .4, 61, lambda t: .3 * (1 - smooth(t, 0, .1) + smooth(t, T - .4, T)))
    shakes = Curve([(0, 0), (1.22, 0), (1.36, 1), (1.62, .4), (1.85, 0), (T, 0)]) if end else None

    def lives(t, b):
        live(t, b)
        s = strain(t)
        b.head_roll += 3.2 * s
        b.neck_yaw += 1.2 * s
        b.roll += .8 * s
        b.tail_yaw += 2 * s
        lift(rig, b, ("head", "jaw"), .05, ("neck", "neck_yaw", "head"))
        if shakes:                                             # it shakes the empty jaws
            q = shakes(t)
            b.head_yaw += 13 * q * math.sin(TAU * 5.2 * (t - 1.22))
            b.head_roll += 16 * q * math.sin(TAU * 5.2 * (t - 1.20))
            b.neck_yaw += 7 * q * math.sin(TAU * 5.2 * (t - 1.25))
    stand = rig.animal["stand"]["feet"]
    s = lambda k, *ways: steps([(0, 0, stand[k], 0), *ways, (*{"lf": (1.84, 2.10), "rf": (2.00, 2.24), "lh": (1.94, 2.20), "rh": (1.80, 2.04)}[k], stand[k], 0)])
    feet = {"lf": s("lf", (.12, .29, .36, .04), (.66, .84, .22, -.03)), "rf": s("rf", (.14, .31, .30, -.04), (1.06, 1.24, .12, .03)),
            "lh": s("lh", (.68, .86, -.12, .08)), "rh": s("rh", (.36, .52, .12, -.10), (1.08, 1.28, -.02, -.10))}
    marks = [dict(kind="takeoff", at=.14, strength=.6), dict(kind="hit", at=BITE, strength=1.0), dict(kind="grunt", at=.50, strength=.9), dict(kind="blow", at=.90, strength=.7)]
    marks += [dict(kind="grunt", at=1.28, strength=1.0), dict(kind="exhale", at=1.70, strength=1.0)] if not end else [dict(kind="hit", at=1.13, strength=.8), dict(kind="exhale", at=1.62, strength=1.0)]
    return act_clip(rig, name, Act(rig, T, keys(rig, table), feet, lives, soft=.025, clear=True, tied=True), False, Style(), moments=marks)


def miss(rig, name="roll_miss", T=1.15):
    """The jaws clap on nothing; it goes a little too far, sweeps once with the chin and draws back."""
    table = dict(z=[(0, 0), (.11, -.09), (.28, .34), (.42, .38), (.75, .16), (T, 0)], y=[(0, 0), (.12, -.10), (.26, -.05), (.44, -.12), (.8, -.04), (T, 0)], pitch=[(0, 0), (.12, 2.5), (.28, -3), (.42, -4), (.8, .5), (T, 0)],
                 neck=[(0, 0), (.12, -9), (.25, 6), (BITE, 0), (.44, -9), (.75, 2), (T, 0)], head=[(0, 0), (.12, 12), (.24, 10), (BITE, 0), (.46, 3), (T, 0)], jaw=[(0, 0), (.10, 10), (.22, 37), (BITE, 0), (.38, 3), (.48, 0), (T, 0)],
                 neck_yaw=[(0, 0), (BITE, 0), (.48, 13), (.74, -8), (T, 0)], head_yaw=[(0, 0), (BITE, 0), (.44, 9), (.70, -7), (T, 0)], head_roll=[(0, 0), (BITE, 0), (.46, -8), (.72, 5), (T, 0)],
                 tail=[(0, 0), (.14, -6), (.30, 10), (.6, 2), (T, 0)], tail_yaw=[(0, 0), (.30, 0), (.55, 16), (.85, -6), (T, 0)], loin=[(0, 0), (.13, 4), (.30, -5), (.7, 0), (T, 0)])
    stand = rig.animal["stand"]["feet"]
    feet = {k: steps([(0, 0, stand[k], 0), *w]) for k, w in {"lf": [(.12, .29, .36, .04), (.78, .98, stand["lf"], 0)], "rf": [(.14, .31, .30, -.04), (.62, .82, stand["rf"], 0)]}.items()} | {k: {"z": [(0, stand[k])]} for k in ("lh", "rh")}
    return act_clip(rig, name, Act(rig, T, keys(rig, table), feet, alive(rig, 4.0, 4.0, .4, 61, lambda t: .3 * (1 - smooth(t, 0, .1) + smooth(t, T - .3, T))), soft=.025, clear=True), False, Style(),
                    moments=[dict(kind="takeoff", at=.14, strength=.6), dict(kind="hit", at=BITE, strength=.9), dict(kind="exhale", at=.5, strength=.6)])


# ------------------------------------------------------------------------------------------------------------------- in the water: it rolls
TURNS, STARTS, FULL, SLOWS, STOPS = 3, .34, .72, 2.95, 3.55     # how often it goes round, and the seconds between which it gets there
AXIS = [0, .62]                                                # metres: across and up, the line it goes round


def turned(t, end=""):
    """Degrees it has gone round. When its teeth slip it finishes the turn it is in, no more, and is the right way up again; until then it is exactly as quick."""
    n = TURNS if not end else 1
    middle = (STARTS + FULL) / 2 + ((SLOWS + STOPS) / 2 - (STARTS + FULL) / 2) * n / TURNS
    full, slows, stops = (FULL, SLOWS, STOPS) if not end else (FULL, SPLIT["roll_water_slip"] + .02, 2 * middle - SPLIT["roll_water_slip"] - .02)
    i = lambda a, b, t: 0.0 if t <= a else (t - b) + (b - a) / 2 if t >= b else (b - a) * ((lambda s: s ** 3 - s ** 4 / 2)((t - a) / (b - a)))          # the way at a speed that rises smoothly from 0 at a to 1 at b
    way = lambda t: i(STARTS, full, t) - i(slows, stops, t)
    return 360.0 * n * way(t) / way(stops)


def spin(t, end=""):
    """The move of that: about AXIS."""
    M, c = np.eye(4), np.array([*AXIS, 0.0])
    M[:3, :3] = Rz(turned(t, end))
    M[:3, 3] = c - M[:3, :3] @ c
    return M


def roll_water(rig, name="roll_water"):
    end = name.removeprefix("roll_water")
    T = {"": 4.0, "_slip": 2.4, "_miss": 1.15}[end]
    w = rig.animal["water"]
    done = {"": 3.40, "_slip": 1.10, "_miss": BITE}[end]        # the jaws are empty
    rest = (STOPS - .15, T - .1) if not end else (1.65, T - .1)
    if end == "_miss":
        bent = [(0, 0), (T, 0)]
        legs = [(0, 0), (.20, .55), (.45, .5), (T, 0)]
    else:
        bent = [(0, 0), (.26, 0), (.56, 1), (rest[0] - .25, 1), (rest[1] - .15, 0), (T, 0)]
        legs = [(0, 0), (.16, .5), (.42, 1), (rest[0], 1), (rest[1], 0), (T, 0)]
    lead = [(0, 0), (.30, 0), (.50, 44), (.95, 14), (rest[0] - .45, 12), (rest[0] + .05, -20), (rest[1], 0), (T, 0)] if end != "_miss" else [(0, 0), (BITE, 0), (.46, 10), (.72, -6), (T, 0)]
    if end == "_slip":
        lead = [(0, 0), (.30, 0), (.50, 44), (.95, 14), (1.10, 13), (1.60, -16), (2.05, 0), (T, 0)]
    table = dict(
        z=[(0, 0), (.11, -.12), (.28, .42), (.60, .30)] + {"": [(1.10, .23), (rest[0], -.10), (T, 0)], "_slip": [(1.10, .23), (1.65, .02), (T, 0)], "_miss": [(T, 0)]}[end],
        y=[(0, 0), (.12, -.05), (.30, 0), (.70, -.24 if end != "_miss" else -.02), (rest[0] - .2 if end != "_miss" else .8, -.24 if end != "_miss" else 0), (T, 0)],
        pitch=[(0, 0), (.12, 3), (.28, -2), (.6, 0), (T, 0)],
        neck_yaw=late(bent, 0, 26), head_yaw=late(bent, 0, 16), chest_yaw=late(bent, .05, 8), loin_yaw=late(bent, .06, -10), tail_yaw=late(bent, .09, -88),
        head_roll=[(t, -.55 * v) for t, v in lead], neck_roll=[(t, -.45 * v) for t, v in late(lead, .03)],
        neck=[(0, 0), (.12, -7), (.25, 5), (.5, -2), (T, 0)], head=[(0, 0), (.12, 12), (.24, 9), (BITE, 0), (T, 0)], tail=[(0, 8), (.5, 4), (T, 8)],
        jaw=[(0, 0), (.10, 10), (.22, 37), (BITE, GRIP if end != "_miss" else 0)] + {"": [(3.30, GRIP - 1), (3.44, 32), (3.62, 16), (3.85, 0), (T, 0)], "_slip": [(1.06, GRIP - 1), (1.12, 0), (T, 0)], "_miss": [(.38, 3), (.48, 0), (T, 0)]}[end])
    table["neck_roll"][-1] = (T, 0)
    c = Curve(legs, .02)
    a = Drawn(rig, T, keys(rig, table), None, None, {k: (c, w["holds"]["laid"][q.row], w["holds"]["hung"][q.row]) for k, q in rig.legs.items()}, floor=False, soft=.025)
    if end != "_miss":
        pose = a.pose

        def rolled(t):
            out, fr, info = pose(t)
            M = spin(t, end)
            return {j: M @ m for j, m in out.items()}, fr, info
        a.pose = rolled
    marks = [dict(kind="takeoff", at=.14, strength=.6), dict(kind="hit", at=BITE, strength=1.0)] + ([dict(kind="grunt", at=.55, strength=.8)] if end != "_miss" else []) + ([dict(kind="hit", at=done + .02, strength=.8)] if end == "_slip" else [])
    marks += [dict(kind="exhale", at=T - .35, strength=1.0)]
    # the tail is bent by the clip, and a spring that trails behind the turn would only wind it up
    c = act_clip(rig, name, a, False, Style(water=w["floats"], held=("tail",) if end != "_miss" else ()), moments=marks)
    if end != "_miss":
        c.spun = [spin(i / FPS, end) for i in range(len(c.frames))]                          # the rider is posed on the animal as if it didn't turn, and then goes round with it (rider.py)
    return c


# ------------------------------------------------------------------------------------------------------------------- lying low
LIE = {"fore": [[.72, -.60, .50], [.94, -.34, .26], [.50, -.34, .84], [.40, -.03, .92, -68]], "hind": [[.90, -.24, .42], [.70, -.46, -.62], [.62, -.30, .78], [.50, -.03, .86, -72]]}          # the last number lays the foot on its sole
SINK = -.265                                                   # metres, until its belly lies in the mud
CREEP = dict(seconds=1.5, speed=.75)


def low(rig, name, T, down, loop=False, extra=None, more=None, calm=lambda t: 0.0, moments=()):
    """down: keys of 0 standing to 1 on its belly. The head last, its chin on the ground, the eyes up."""
    d = Curve(down, .03)
    table = {"y": [(t, v * SINK) for t, v in down], "chest": [(t, v * -3.3) for t, v in down], "neck": late(down, .05, -24) if not loop else [(0, -24), (T, -24)], "head": late(down, .07, 22) if not loop else [(0, 22), (T, 22)], "tail": [(t, v * -3) for t, v in down]} | (more or {})
    drawn = {k: (d, LIE[q.row]) for k, q in rig.legs.items()}
    live = alive(rig, max(T, 4.0), T / 2 if loop else 4.0, .35, 71, calm)

    def lives(t, b):
        live(t, b)
        if extra:
            extra(t, b)
    return act_clip(rig, name, Drawn(rig, T, keys(rig, table), home(rig), lives, drawn, soft=.02), loop, Style(), moments=list(moments))


def lie_in(rig, name="lie_in", T=.70):
    return low(rig, name, T, [(0, 0), (.42, 1.03), (.55, .97), (T, 1)], more=dict(roll=[(0, 0), (.25, 2.0), (.45, -.8), (T, 0)], pitch=[(0, 0), (.22, -2.2), (.45, .4), (T, 0)]), calm=lambda t: .3 * (1 - smooth(t, 0, .2)), moments=[dict(kind="bodyfall", at=.42, strength=.4), dict(kind="exhale", at=.5, strength=.5)])


def lie(rig, name="lie", T=6.0):
    """It lies like a log: only the flanks go, and once the tip of the tail."""
    def still(t, b):
        tip = 2.2 * math.exp(-.5 * ((t - 3.6) / .30) ** 2) - 1.5 * math.exp(-.5 * ((t - 4.4) / .35) ** 2)
        b.turns = {f"tail_{i:03d}": tip for i in range(10, 17)}
        b.head_yaw += 3.0 * math.exp(-.5 * ((t - 2.2) / .5) ** 2)
    return low(rig, name, T, [(0, 1), (T, 1)], True, still)


def lie_out(rig, name="lie_out", T=.70):
    return low(rig, name, T, [(0, 1), (.10, 1.02), (.52, -.03), (T, 0)], more=dict(pitch=[(0, 0), (.25, 2.0), (.5, -.4), (T, 0)], roll=[(0, 0), (.28, -1.4), (T, 0)]), calm=lambda t: .3 * smooth(t, .5, T), moments=[dict(kind="grunt", at=.1, strength=.2)])


def lie_walk(rig, name="lie_walk"):
    """Creeping on its belly: the trunk snakes and slides, the legs, bent out to the sides, push one after the other as in a walk; the chin stays a hand above the ground and level."""
    T, v = CREEP["seconds"], CREEP["speed"]
    step = v * T                                               # metres in one round
    duty = .68
    begins = {"lh": 0.0, "rf": .04, "rh": .5, "lf": .54}
    feet = {}
    for k, q in rig.legs.items():
        s = q.side
        half, z, y, x, p = step * duty / 2, [], [], [], []
        for i in range(-24, 73):
            u = (i / 48 - begins[k]) % 1.0
            on = u < duty
            g = u / duty if on else (u - duty) / (1 - duty)
            z.append((i / 48 * T, half - 2 * half * g if on else -half + 2 * half * smooth(g)))
            y.append((i / 48 * T, 0.0 if on else .07 * math.sin(math.pi * g) ** 1.3))
            x.append((i / 48 * T, s * (.20 if on else .20 + .10 * math.sin(math.pi * g))))
            p.append((i / 48 * T, (18 * max(0, (g - .75) / .25)) if on else 18 * (1 - smooth(g, 0, .5))))
        feet[k] = dict(z=z, y=y, x=x, pitch=p)
    wave = lambda a, by, n=1: [(T * i / 24, a * math.sin(TAU * (n * i / 24 + by))) for i in range(-12, 37)]
    table = dict(y=[(t, SINK + .045 + x) for t, x in wave(.008, .1, 2)], chest_yaw=wave(9, .27), loin_yaw=wave(-10, .27), yaw=wave(2.5, .27), neck_yaw=wave(-7, .30), head_yaw=wave(-4, .30), roll=wave(2.4, .05), x=wave(.03, .30),
                 chest=[(0, -4)], neck=[(0, -20)], head=[(0, 18)], tail=[(0, -2)])

    def snakes(t, b):                                          # the swing of the hips runs down the tail
        b.turns = {f"tail_{i:03d}": (2.0 + .22 * i) * math.sin(TAU * (t / T + .52 - .035 * i)) for i in range(1, 17)}
    a = Act(rig, T, keys(rig, table), feet, snakes, soft=.0, clear=True)
    return act_clip(rig, name, a, True, Style(), speed=(0, v, 0), moments=[dict(kind="exhale", at=.9, strength=.2)])


def clips(rig):
    still = functools.cache(lambda n: lie(rig).frames[0] if n == "lie" else tame.begins(rig, n))
    own = {n: (lambda n=n, f=f: f(rig, n)) for n, f in {"roll": roll, "roll_slip": roll, "roll_miss": roll, "roll_water": roll_water, "roll_water_slip": roll_water, "roll_water_miss": roll_water,
                                                         "lie": lie, "lie_walk": lie_walk}.items()}
    own["lie_in"] = lambda: tame.joined(rig, lie_in(rig), still("idle"), still("lie"), .25)
    own["lie_out"] = lambda: tame.joined(rig, lie_out(rig), still("lie"), still("idle"), .25)
    return tame.clips(rig) | own
