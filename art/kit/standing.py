# SPDX-License-Identifier: MIT
"""What every animal does standing, out of what its body has: it breathes, looks about, flinches, jumps off the spot, comes down, dies. First versions for any body: a field the animal hasn't got
(a neck, ears, arms) is left out, and lengths are shares of its legs. An animal's own script can put a better one in the place of any of them (clips.py).

The description, "stand": `body`, `feet` (stepping.py), and `belly`: how high its underside is, metres: so far it sinks when it dies."""
import math

import numpy as np

from .act import Act
from .clip import Clip, act_clip, drift
from .follow import Style, run
from .gait import TAU
from .space import bump, smooth, unit

BREATH = dict(y=.0035, pitch=.16, chest=.40, neck=.55, head=-.45, breath=1.0)                       # a deep breath in: metres, degrees
WANDERS = dict(neck_yaw=3.6, head_yaw=2.6, head_roll=1.2, neck=1.3, tail_yaw=9.0, tail=2.5, tail_curl=8.0, arm_l=2.5, arm_r=2.5, arm_l_yaw=2.0, arm_r_yaw=2.0)
# where a leg's end hangs in the air, in shares of the leg's length from where it stands: (up, forward, outward), its inner joints bent by so many times their own bend more, the foot down by degrees
AIR = {"front": (.46, .24, 0, .15, 38), "back": (.30, -.04, 0, .15, 30), "round": (.34, 0, -.12, .10, 10)}


def home(rig):
    """The feet as it stands: nobody stands square."""
    feet = rig.animal["stand"]["feet"]
    return {k: {"z": [(0, feet.get(k, 0.0))]} for k in rig.legs}


def add(b, more, k=1.0):
    for f, x in more.items():
        if f in b.FIELDS:
            setattr(b, f, getattr(b, f) + x * k)


def wanders(rig, T, seed, where, much=1.0, k=(1, 2, 3)):
    """{field: f(t)}: what of the body wanders on its own while it stands or goes. The description's "wanders", {"stand": {...}, "gait": {...}}: field -> how far, degrees, in a way of its own, or a list of
    waves [how much, when, times], all three for the whole clip: so each arm feels about for itself. Without it: WANDERS."""
    own = rig.animal.get("wanders", {}).get(where)
    waves = lambda q: lambda t: sum(a * math.cos(TAU * n * (t / T - at)) for a, at, n in q)
    table = {f: x * much for f, x in WANDERS.items()} if own is None else own
    return {f: waves(x) if isinstance(x, list) else drift(T, seed + i, x, k) for i, (f, x) in enumerate(table.items())}


def alive(rig, T, breath=4.0, deep=1.0, seed=1, much=1.0):
    """extra(t, b) for an act: how it stands, its breath and what wanders. much: a number, or a function of the time."""
    ways = wanders(rig, T, seed, "stand")
    body = rig.animal["stand"]["body"]

    def f(t, b):
        add(b, body)
        add(b, BREATH, deep * math.sin(TAU * t / breath))
        add(b, {k: w(t) for k, w in ways.items()}, much(t) if callable(much) else much)
    return f


def keys(rig, table):
    """Curves for the fields this body has."""
    return {k: v for k, v in table.items() if k in rig.Trunk.FIELDS}


def long(rig):
    return sum(leg.reach for leg in rig.legs.values()) / len(rig.legs)


def idle(rig, loose=run, T=8.0):
    return act_clip(rig, "idle", Act(rig, T, {}, home(rig), alive(rig, T)), True, Style(), moments=[dict(kind="exhale", at=1.2, strength=.25), dict(kind="exhale", at=5.2, strength=.25)], loose=loose)


def idle_winded(rig, loose=run, T=4.0):
    return act_clip(rig, "idle_winded", Act(rig, T, keys(rig, dict(neck=[(0, -10), (T, -10)], head=[(0, 6), (T, 6)], tail=[(0, -4), (T, -4)])), home(rig), alive(rig, T, .8, 2.4, 6, .5)), True, Style(),
                    moments=[dict(kind="exhale", at=round(.2 + .8 * i, 3), strength=.7) for i in range(5)], loose=loose)


def alert(rig, loose=run, T=6.0):
    up = dict(neck=[(0, 9), (2.5, 11), (T, 9)], head=[(0, -5), (T, -5)], tail=[(0, 6), (3, 9), (T, 6)], arm_l=[(0, 9), (3, 12), (T, 9)], arm_r=[(0, 10), (2.4, 13), (T, 10)], y=[(0, .010), (T, .010)])
    return act_clip(rig, "alert", Act(rig, T, keys(rig, up), home(rig), alive(rig, T, 2.0, 1.1, 11, 1.2)), True, Style(), moments=[dict(kind="exhale", at=1.0, strength=.5), dict(kind="exhale", at=4.6, strength=.4)], loose=loose)


def idle_look(rig, loose=run, T=6.4):
    """Left, then right. A body without a neck turns as a whole a little."""
    way = [(0, 0), (1.35, 1), (2.45, 1.05), (3.5, -.9), (4.6, -1), (5.8, 0)]
    much = dict(neck_yaw=34, head_yaw=18, chest_yaw=5, tail_yaw=-10) if "neck" in rig.Trunk.FIELDS else dict(head_yaw=14, yaw=5, tail_yaw=-12, arm_l_yaw=6, arm_r_yaw=6)
    table = {k: [(t, x * w) for t, w in way] for k, x in much.items()} | dict(neck=[(0, 0), (.7, 9), (4.7, 7), (6.0, 0)], head=[(0, 0), (.8, -4), (4.5, -3), (5.8, 0)])
    return act_clip(rig, "idle_look", Act(rig, T, keys(rig, table), home(rig), alive(rig, T, 3.2, 1.0, 22, lambda t: .4)), False, Style(), moments=[dict(kind="exhale", at=4.95, strength=.45)], loose=loose)


def hit(rig, loose=run, T=.8):
    """Struck on its near side."""
    table = dict(neck=[(0, 0), (.10, 12), (.42, -4), (.75, 0)], head=[(0, 0), (.08, 12), (.24, -4), (.5, 0)], neck_yaw=[(0, 0), (.12, -14), (.35, -6), (.75, 0)], head_roll=[(0, 0), (.12, 8), (.35, -3), (.7, 0)], jaw=[(0, 0), (.1, 10), (.4, 0)],
                 x=[(0, 0), (.13, -.06), (.38, -.035), (.75, 0)], roll=[(0, 0), (.12, 3.2), (.3, -.8), (.7, 0)], y=[(0, 0), (.12, -.05), (.32, 0), (.5, -.012), (.75, 0)], pitch=[(0, 0), (.12, 2.0), (.32, -1), (.7, 0)],
                 loin=[(0, 0), (.12, 5), (.5, 0)], tail=[(0, 0), (.14, 12), (.45, -4), (.75, 0)], arm_l=[(0, 0), (.1, 16), (.5, 4), (.78, 0)], arm_r=[(0, 0), (.12, 12), (.5, 3), (.78, 0)])
    return act_clip(rig, "hit", Act(rig, T, keys(rig, table), home(rig), alive(rig, 8.0, much=lambda t: 0), soft=.02), False, Style(), moments=[dict(kind="grunt", at=.04, strength=.8)], loose=loose)


def hangs(rig, leg):
    """How this leg hangs in the air: metres and degrees for the channels of an act."""
    y, z, x, r, curl = AIR["round" if leg.round else "front" if leg.fore else "back"]
    return dict(fy=y * leg.reach, fz=z * leg.reach, fx=x * leg.reach * leg.side, r=r, curl=curl)


def jump(rig, loose=run, T=.7):
    """Starts as the body rises: the game has made the jump already. The front legs come up at once, the others push off behind."""
    n, feet = max(rig.rows.values()) - min(rig.rows.values()), home(rig)
    for k, leg in rig.legs.items():
        h, d = hangs(rig, leg), .16 * (max(rig.rows.values()) - rig.rows[leg.row]) / n                # the further back, the later it leaves
        feet[k] |= {"free": [(d, 0), (d + .10, 1), (T, 1)], "fy": [(d, .02), (d + .16, h["fy"] * .5), (.45, h["fy"]), (T, h["fy"])], "fz": [(d, -.25 * leg.reach * d / .16), (d + .13, -.35 * leg.reach * d / .16), (.45, h["fz"]), (T, h["fz"])],
                    "fx": [(d, 0), (.4, h["fx"]), (T, h["fx"])], "r": [(d, 0), (.4, h["r"] * 1.5), (T, h["r"])], "curl": [(d, 10), (d + .15, h["curl"] * 1.2), (T, h["curl"])], "pitch": [(0, 0), (d + .02, 24)]}
    L = long(rig)
    table = dict(y=[(0, -.06 * L), (.10, .02), (.24, .04), (T, .02)], pitch=[(0, 4), (.12, 11), (.30, 9), (T, 3)], loin=[(0, 6), (.15, -7), (.4, 3), (T, 3)], neck=[(0, -3), (.13, 6), (.32, -8), (T, -5)], head=[(0, 0), (.13, -4), (.32, 5), (T, 2)],
                 tail=[(0, 0), (.2, -10), (.5, 8), (T, 6)], arm_l=[(0, 0), (.25, 8), (T, 4)], arm_r=[(0, 0), (.25, 8), (T, 4)])
    return act_clip(rig, "jump", Act(rig, T, keys(rig, table), feet, soft=.03), False, Style(), moments=[dict(kind="takeoff", at=.04, strength=1.0), dict(kind="exhale", at=.12, strength=.8)], wind=5, loose=loose)


def fall(rig, loose=run, T=1.2):
    feet = home(rig)
    for i, (k, leg) in enumerate(rig.legs.items()):
        h, f = hangs(rig, leg), 1 if i % 2 else -1
        feet[k] |= {"free": [(0, 1), (T, 1)], "fy": [(0, h["fy"]), (T / 2, h["fy"] - .04 * f * leg.reach), (T, h["fy"])], "fz": [(0, h["fz"]), (T / 2, h["fz"] + .07 * f * leg.reach), (T, h["fz"])], "fx": [(0, h["fx"])], "r": [(0, h["r"])], "curl": [(0, h["curl"])]}

    def air(t, b):
        s = math.sin(TAU * t / T)
        add(b, dict(y=.02, pitch=3 + 1.0 * s, loin=3 + 1.5 * s, neck=-5 - 1.6 * s, head=2 + 1.2 * s, tail=6 + 2 * s, arm_l=4 + 2 * s, arm_r=4 - 2 * s))
    return act_clip(rig, "fall", Act(rig, T, {}, feet, air), True, Style(), wind=5, loose=loose)


def land(rig, loose=run, T=.75):
    """The front legs first, then the ones behind; the body sinks and pushes up again."""
    n, feet, steps, L = max(rig.rows.values()) - min(rig.rows.values()), home(rig), [], long(rig)
    for i, (k, leg) in enumerate(rig.legs.items()):
        h, on = hangs(rig, leg), .05 + .14 * (max(rig.rows.values()) - rig.rows[leg.row]) / n + .03 * (i % 2)
        steps.append((k, on, 1.0 if leg.fore else .8))
        feet[k] |= {"free": [(0, 1), (on, 0), (on + .04, -.4)], "fy": [(0, h["fy"] * .55), (on, .04)], "fz": [(0, h["fz"]), (on, .06 * leg.reach)], "fx": [(0, h["fx"]), (on, 0)], "r": [(0, h["r"]), (on, 0)], "curl": [(0, h["curl"] * .7), (on, 0)]}
    table = dict(y=[(0, .02), (.06, -.03 * L), (.17, -.16 * L), (.30, -.13 * L), (.55, -.02), (.70, 0)], pitch=[(0, 3), (.05, 0), (.15, -5), (.27, -2), (.45, 1), (.68, 0)], loin=[(0, 3), (.16, 10), (.30, 8), (.6, 0)], neck=[(0, -5), (.07, 5), (.20, -13), (.42, -1), (.7, 0)],
                 head=[(0, 2), (.07, -4), (.22, 7), (.6, 0)], tail=[(0, 6), (.2, -8), (.45, 5), (.72, 0)], arm_l=[(0, 4), (.2, -8), (.45, 3), (.72, 0)], arm_r=[(0, 4), (.22, -8), (.47, 3), (.72, 0)])
    stands = rig.animal["stand"]["body"]
    return act_clip(rig, "land", Act(rig, T, keys(rig, table), feet, lambda t, b: add(b, stands, smooth(t, .05, .65)), soft=.025, clear=True), False, Style(), steps=steps,
                    moments=[dict(kind="landing", at=.05, strength=1.0), dict(kind="exhale", at=.13, strength=.9)], loose=loose)


def death(rig, loose=run, T=3.0):
    """Its legs give way and it goes down where it stands, onto its belly, the front end first; the head and the tail sink last."""
    low = rig.animal["stand"]["belly"] - .02
    table = dict(y=[(0, 0), (.14, .02), (.45, -.35 * low), (.80, -.80 * low), (1.05, -low), (1.18, -.95 * low), (1.32, -low), (T, -low)], pitch=[(0, 0), (.13, 2), (.45, -5), (.80, -4), (1.1, 0), (T, 0)], roll=[(0, 0), (.5, 2), (1.1, -2), (1.4, -4), (T, -4)],
                 loin=[(0, 0), (.6, 8), (1.2, 4), (T, 2)], neck=[(0, 0), (.12, 14), (.5, -4), (1.1, 2), (1.55, -26), (1.7, -24), (1.9, -26), (T, -26)], head=[(0, 0), (.12, 12), (.6, 0), (1.55, 14), (T, 16)], neck_yaw=[(0, 0), (.5, -6), (1.55, 9), (T, 9)],
                 jaw=[(0, 0), (.2, 10), (.8, 3), (1.6, 7), (T, 7)], tail=[(0, 0), (.2, 14), (.9, 4), (1.7, -12), (T, -14)], tail_yaw=[(0, 0), (.8, 10), (1.8, 22), (T, 22)], tail_curl=[(0, 0), (1.2, 10), (2.2, 40), (T, 40)], arm_l=[(0, 0), (.2, 18), (1.2, -10), (1.6, -14), (T, -14)],
                 arm_r=[(0, 0), (.25, 14), (1.3, -10), (1.7, -14), (T, -14)])
    stands = rig.animal["stand"]["body"]

    def last(t, b):
        add(b, stands, 1 - smooth(t, 0, .5))
        add(b, BREATH, 1.3 * math.sin(TAU * (t - 1.9)) * bump(t, 1.9, 2.1, 2.4, 2.8))
    return act_clip(rig, "death", Act(rig, T, keys(rig, table), home(rig), last, soft=.03), False, Style(),
                    moments=[dict(kind="grunt", at=.05, strength=.9), dict(kind="bodyfall", at=1.05, strength=1.0), dict(kind="headfall", at=1.55, strength=.5), dict(kind="exhale", at=2.3, strength=.8)], loose=loose)


def held(rig, name):
    """A pose of a chain that the graph lays over any movement, as a clip of two pictures: the description's "poses", {name: {chain: [[up, side], ...]}}: where each of its joints points, degrees up
    from level and round to the animal's right, straight back being 0. Everything else is as at rest; "still" is all of it at rest, what the graph takes the difference from. The joints of
    such a chain hang on each other ("hang")."""
    move = {j: np.eye(4) for j in rig.names}
    for chain, ways in rig.animal.get("poses", {}).get(name, {}).items():
        J = [b["at"] for b in rig.animal["skeleton"]["chains"][chain]["bends"]]
        P = [rig.p[j] for j in J]
        P.append(P[-1] + unit(P[-1] - P[-2]) * np.linalg.norm(P[-1] - P[-2]))
        R, at = np.eye(3), P[0]
        for j, a, b, (up, side) in zip(J, P, P[1:], ways):
            u, w = math.radians(up), math.radians(side)
            was, to = R @ unit(b - a), np.array([-math.sin(w) * math.cos(u), math.sin(u), -math.cos(w) * math.cos(u)])
            axis, c = np.cross(was, to), float(was @ to)
            K = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
            R = (np.eye(3) + K + K @ K / (1 + c)) @ R                                # the shortest way there from how the joint before it is turned
            move[j] = np.eye(4)
            move[j][:3, :3], move[j][:3, 3] = R, at - R @ a
            at = at + R @ (b - a)
    return Clip(name, [move, move], True, [{}, {}])
