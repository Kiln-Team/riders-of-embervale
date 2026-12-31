# SPDX-License-Identifier: MIT
"""What the salamander has of its own: everything on a wall, its powers, its blows, and how it settles on a stone.

After films of fire salamanders and tree frogs on glass and of geckos on walls (Autumn and others, 2006, of how those hold on): the feet stand wide, the belly nearly drags, diagonal pairs move together, the
trunk swings from side to side between them and the tail lies along the wall and steadies. A pad is pressed on, holds, and is peeled off from its tip (toes.py).

A wall clip is made as if the rock were the ground: y = 0 is its face. The way of the entity in climb_in and climb_over is INTO and OVER; the code moves it along the same tables."""
import functools
import importlib.util
import math
from pathlib import Path

import numpy as np

from kit import body as B, clips as kit_clips, gait as gaits, lids, standing
from kit.act import Act, Curve
from kit.clip import Clip, act_clip, gait_clip
from kit.follow import Style, arc, run
from kit.gait import FPS, TAU, Gait
from kit.lids import Lids
from kit.limb import shortest, spin
from kit.space import Rx, Ry, Spline, about, bump, mat, quat, slerp, smooth
from kit.standing import add, alive, home, keys

_spec = importlib.util.spec_from_file_location("salamander_toes", Path(__file__).with_name("toes.py"))
toes = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(toes)
above = toes.above
_spec = importlib.util.spec_from_file_location("salamander_drag", Path(__file__).with_name("drag.py"))
drag = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(drag)
_spec = importlib.util.spec_from_file_location("salamander_hangs", Path(__file__).with_name("hangs.py"))
hangs_ = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(hangs_)

LIDS = Lids([-.57, -.06, .82], up=-43, low=35, sinks=.012, pace=(.08, .06, .20))         # and the ball goes in: that is how an amphibian blinks
WINKS = {"idle": ((2.40, 1), (6.30, 1)), "idle_look": ((.50, 1), (3.0, 1), (5.20, 1)), "idle_winded": ((2.30, 1),), "tread": ((2.00, 1), (7.70, 1)), "low": ((5.30, 1), (12.1, 1)), "climb_idle": ((1.10, 1), (4.05, 1)),
          "swim": ((3.30, 1),), "swim_left": ((3.30, 1),), "swim_right": ((3.30, 1),), "cool_rest": ((1.6, 1), (4.5, 1)), "cool_watch": ((2.6, 1),), "walk": ((1.9, 1),), "climb": ((1.5, 1),), "bite": ((.36, 1),), "hit": ((.08, 1),), "land": ((.10, 1),),
          "climb_in_air": ((.30, 1),), "updraft": ((1.2, .7),)}
CALLS = {"idle_look": 1.6, "cool_rest": 3.4}                                               # the second at which one hears it chirp (art/sound/salamander.py): two low notes, for each the throat swells
CLUNG = dict(y=-.205, neck=-12.0, head=12.0, tail=3.6, loin=-1.5)                            # how it hangs on a wall
GRIP = {"lf": (.10, .13), "rf": (-.12, .17), "lh": (-.12, .17), "rh": (.10, .13)}       # where its feet are there: ahead, outward, metres from where they stand


TAIL = [f"tail_{i:03d}" for i in range(1, 17)]
UNDER = [.394, .377, .363, .361, .346, .333, .332, .306, .282, .286, .277, .265, .237, .199, .167, .122, .058]       # metres from each of its joints, and from its tip, down to its skin
# How far the graph can bend each part of it on rock, over whatever it does there (src/Crawl/CrawlBends.cs): degrees, and the joints that share them with how much each has. Over zero the nose goes up and the
# tail down, and to its right. They are laid over other clips, as a difference to `still`. No joint is in two of them: nobody has measured which of two turns of one joint the game does first.
BENDS = {"neck": (50, {f"neck_{i:03d}": .25 for i in range(1, 5)}), "chest": (45, {"spine_005": .5, "spine_006": .5}), "loins": (45, {"spine_002": .5, "spine_001": .5}),
         **{f"tail_{k + 1}": (55, {j: .5 for j in TAIL[4 * k + 1:4 * k + 4:2]}) for k in range(4)}, "tail_side": (85, {j: share / 2 for k, share in enumerate((.5, .3, .2)) for j in TAIL[4 * k:4 * k + 4:2]})}
OFF_GROUND = ("swim", "tread", "low", "climb", "trail", "still", "fall", "jump", "leap", "cool", "death")                   # what is no ground at y = 0, or where it lies as it is meant to


def hangs(up, q):
    """Up and down of a tail in a fast gait, link by link, degrees of a loop's pictures: what its root does reaches the end late and weaker, and the end hangs lower. q, from the gait's "follows": `calm`: how much of it is
    gone at the tip; `drags`: how much later it is there, of the loop; `sinks`: degrees the tip's links point further down."""
    n, mean, out = len(up), up.mean(0), np.empty_like(up)
    for k in range(up.shape[1]):
        s = ((k + 1) / up.shape[1]) ** q.get("from", 1.0)
        late = np.interp(np.arange(n) - q["drags"] * n * s, np.arange(n), up[:, k], period=n)
        out[:, k] = mean[k] - q["sinks"] * s + (1 - q["calm"] * s) * (late - mean[k])
    return out


def tail_lies(rig, clip, waves=0.0, low=None):
    """The tail is laid over the ground, joint after joint, where a pose would press it in. waves: in a gait it rises and sinks besides, twice a stride, so many degrees at its tip and later and later towards it:
    its own weight on the way. low: how it hangs in a fast one (hangs)."""
    end = np.array(rig.animal["loose"]["tail"]["tip"], float)
    n = len(clip.frames) - (1 if clip.loop else 0)
    places = [np.array([f[j][:3, :3] @ rig.p[j] + f[j][:3, 3] for j in TAIL] + [f[TAIL[-1]][:3, :3] @ end + f[TAIL[-1]][:3, 3]]) for f in clip.frames[:n]]
    if low:
        d = np.diff(places, axis=1)
        rise = np.radians(hangs(np.degrees(np.arctan2(d[..., 1], np.hypot(d[..., 0], d[..., 2]))), low))
    for i in range(n):
        f, P = clip.frames[i], places[i]
        q, new = TAU * 2 * i / FPS / clip.stride if waves else 0.0, P[0]
        for k, j in enumerate(TAIL):
            d = P[k + 1] - P[k]
            long, flat = np.linalg.norm(d), max(math.hypot(d[0], d[2]), 1e-6)
            up = (rise[i, k] if low else math.atan2(d[1], flat)) + math.radians(waves * ((k + 1) / 16) ** 1.4 * math.cos(q - .30 * k))
            y = new[1] + long * math.sin(up)
            y = float(above(y, UNDER[k + 1] + .004, .012))
            up = math.asin(max(min((y - new[1]) / long, .95), -.95))
            to = np.array([d[0] / flat * math.cos(up), math.sin(up), d[2] / flat * math.cos(up)])
            M = np.eye(4)
            M[:3, :3] = arc(d / long, to) @ f[j][:3, :3]
            M[:3, 3] = new - M[:3, :3] @ rig.p[j]
            f[j], new = M, new + long * to
    if clip.loop:
        for j in TAIL:
            clip.frames[-1][j] = clip.frames[0][j]
    return clip


def over_all(rig, name, make):
    if name.startswith(("tail_", "bend_", "climb_back")):       # laid over other clips, as a difference to `still`: nothing but the tail, or a bend; and a clip that is finished already
        return make()
    c = lids.blinking(rig, make, LIDS, WINKS[name]) if name in WINKS else make()
    if name not in ("trail", "still"):                          # `trail` is taken as a difference to `still`: there the toes stay as they are
        taps = getattr(c, "taps", {})
        c = toes.lie(rig, toes.soft_knees(rig, c), getattr(c, "flat", None), taps, rock=name.startswith("climb") and name != "climb_off")
    if not name.startswith(OFF_GROUND) and name not in rig.animal.get("poses", {}):                 # a held pose is a difference, laid over other clips
        q = getattr(c.gait, "follows", None) or {}
        c = tail_lies(rig, c, 5.0 if q else 0.0, q.get("low"))
    c.floors = c.flat = None
    if name.startswith(("updraft", "shield", "trail", "still")):
        return c
    c = toes.pump(rig, c)
    for i, f in enumerate(c.frames if name in CALLS else ()):
        t = i / FPS - CALLS[name]
        f["throat"] = f["throat"] @ about(rig.p["throat"], Rx(11 * bump(t, -.06, .06, .16, .32) + 8 * bump(t, .30, .42, .52, .74)))
    return c


def steps(ways, high=.10, pitch=12):
    """[(from, until, z, x)] -> the channels of a foot that goes there: up, over, and down flat."""
    at = ways[0][2:]
    z, x, y, p = [(0, at[0])], [(0, at[1])], [(0, 0)], [(0, 0)]
    for a, b, nz, nx in ways[1:]:
        m, far = (a + b) / 2, math.hypot(nz - at[0], nx - at[1])
        z += [(a, at[0]), (b, nz)]
        x += [(a, at[1]), (b, nx)]
        y += [(a, 0), (m, high * .5 + high * .8 * min(far, 1)), (b, 0)]
        p += [(a, 0), (a + .3 * (b - a), pitch), (b, 0)]
        at = (nz, nx)
    return {"z": z, "x": x, "y": y, "pitch": p}


def lying(rig, much, seed):
    """extra(t, b): a breath and what wanders, without how it stands."""
    live, stands = alive(rig, 6.0, 3.0, 1.0, seed, much), rig.animal["stand"]["body"]

    def f(t, b):
        live(t, b)
        add(b, stands, -1)
    return f


# ------------------------------------------------------------------------------------------------------------------- on the ground
def looks(way):
    """[(until, degrees)] -> f(t): it looks somewhere, holds still there and looks elsewhere, as an amphibian does: quick on its way, long at rest. Each entry: from when, by when, where to."""
    def f(t):
        x = 0.0
        for a, b, to in way:
            x += (to - x) * smooth(t, a, b)
        return x
    return f


def looks_about(way, head=.42, chest=.16):
    """extra(t, b): the eyes go there first, then the head, the neck brings the rest, the shoulders come last and the hips go against them."""
    f = looks(way)

    def on(t, b):
        eyes, h, n, c = f(t + .16), f(t + .06), f(t - .10), f(t - .26)
        b.eye_l_yaw += .30 * (eyes - n)
        b.eye_r_yaw += .30 * (eyes - n)
        b.head_yaw += head * h
        b.neck_yaw += (1 - head - chest) * n
        b.chest_yaw += chest * c
        b.loin_yaw -= .6 * chest * c
        b.head_roll -= .16 * (h - .5 * c)                                    # it tips its head as it goes round
    return on


def tip(t, T, big, seed=0.0):
    """{joint: degrees}: the end of the tail curls to one side and lets go again, from its middle out to its tip; the same after T."""
    q = TAU * t / T
    return {f"tail_{i:03d}": big * ((i - 5) / 11) ** 1.2 * (math.sin(q - .16 * i + seed) + .55 * math.sin(2 * q - .30 * i + 1.3 + seed)) for i in range(6, 17)}


def idle(rig, T=8.0):
    """It breathes, twice; looks to its left, forward, a little to its right; leans from one hip onto the other; the tip of its tail curls; a front foot lifts its toes and presses them on again."""
    live, about_ = alive(rig, T, much=.35), looks_about([(.55, .95, 15), (2.42, 2.80, 4), (3.75, 4.20, -13), (6.28, 6.75, 0)])

    def f(t, b):
        live(t, b)
        about_(t, b)
        q, deep = TAU * t / T, math.sin(TAU * t / 4.0)
        b.breath += .7 * deep
        b.chest += .8 * deep
        b.loin -= .5 * math.sin(TAU * t / 4.0 - .5)
        b.neck += .7 * math.sin(TAU * t / 4.0 - .7) + 3.0 * bump(t, .5, 1.1, 2.3, 3.1)
        b.head -= .5 * deep - 2.0 * bump(t, .5, 1.1, 2.3, 3.1)
        b.loin_roll += 2.6 * math.tanh(1.8 * math.sin(q - .9))                # the weight goes over, and stays there a while
        b.loin_yaw += 2.2 * math.tanh(1.8 * math.sin(q - 1.1))
        b.chest_roll -= 1.5 * math.tanh(1.8 * math.sin(q - 1.4))
        b.tail_yaw += 9.0 * math.sin(q + .6)
        b.turns = tip(t, T, 6.5)
    c = act_clip(rig, "idle", Act(rig, T, {}, home(rig), f), True, Style(), moments=[dict(kind="exhale", at=1.2, strength=.25), dict(kind="exhale", at=5.2, strength=.25)])
    c.taps = {"rf": [(3.05, 3.70, 1.0)], "lh": [(5.55, 6.15, .8)]}
    return c


def idle_look(rig, T=6.4):
    """Somebody is there: its eyes and head go round to its left and it chirps, then it looks far to its right, the shoulders after the head and the hips against them, and it comes back."""
    live = alive(rig, T, 3.2, 1.0, 22, .3)
    about_ = looks_about([(.12, .62, 40), (.95, 1.18, 56), (2.55, 3.30, -34), (3.62, 3.86, -52), (5.05, 5.75, 0)], .36, .22)

    def f(t, b):
        live(t, b)
        about_(t, b)
        up = bump(t, .10, .75, 4.9, 6.0)
        b.neck += 9.5 * up + 3.0 * bump(t, 1.45, 1.62, 2.2, 2.6)
        b.head -= 3.5 * up - 4.0 * bump(t, 1.45, 1.62, 2.2, 2.6)
        b.chest += 3.0 * up
        b.chest_roll += 3.2 * (bump(t, .5, 1.2, 2.5, 3.2) - bump(t, 3.0, 3.8, 5.0, 5.9))
        b.breath += .6 * math.sin(TAU * t / 3.2)
        b.tail_yaw += -13 * bump(t, .3, 1.3, 2.6, 3.4) + 11 * bump(t, 2.9, 4.1, 5.0, 6.2)
        b.turns = {j: x * bump(t, 0, .8, 5.4, T) for j, x in tip(t, T, 8.0, 1.0).items()}
    c = act_clip(rig, "idle_look", Act(rig, T, {}, home(rig), f), False, Style(), moments=[dict(kind="exhale", at=4.95, strength=.45)])
    c.taps = {"lf": [(2.62, 3.20, 1.0)]}
    return c


def land(rig, T=.75):
    """Front feet first. It is heavy and hangs low between its legs: elbows and knees fold, the belly goes down nearly to the ground, the head dives after it and comes up last, the tail slaps down behind."""
    c = standing.land(rig, T=T)                                                                      # its feet, and when they land, stay
    feet = {k: {} for k in rig.legs}
    for i, (k, leg) in enumerate(rig.legs.items()):
        h, on = standing.hangs(rig, leg), next(q["at"] for q in c.steps if q["foot"] == k)
        feet[k] = {**home(rig)[k], "free": [(0, 1), (on, 0), (on + .04, -.4)], "fy": [(0, h["fy"] * .55), (on, .04)], "fz": [(0, h["fz"]), (on, .06 * leg.reach)], "fx": [(0, h["fx"]), (on, 0)], "r": [(0, h["r"]), (on, 0)], "curl": [(0, h["curl"] * .7), (on, 0)]}
    table = dict(y=[(0, .02), (.06, -.035), (.19, -.200), (.30, -.165), (.52, -.030), (.64, .006), (T, 0)], pitch=[(0, 3), (.05, 0), (.15, -5), (.27, -2), (.45, 1), (.68, 0)], roll=[(0, 0), (.10, -1.6), (.26, 1.4), (.5, 0), (T, 0)],
                 chest=[(0, 5), (.08, 2), (.18, -5), (.30, -2), (.48, 3.5), (.66, 0), (T, 0)], loin=[(0, 3), (.12, 2), (.23, 14), (.36, 9), (.56, -2.5), (.70, 0), (T, 0)], loin_roll=[(0, 0), (.16, 3.5), (.32, -3), (.55, 0), (T, 0)],
                 neck=[(0, -4), (.07, 9), (.15, 7), (.27, -8), (.37, -4), (.54, 5), (T, 0)], head=[(0, 2), (.07, -4), (.18, 6), (.29, 10), (.46, -4), (.62, 1), (T, 0)], head_roll=[(0, 0), (.24, 4), (.42, -2), (.6, 0), (T, 0)],
                 jaw=[(0, 0), (.14, 0), (.22, 5), (.36, 0), (T, 0)], throat=[(0, 0), (.16, 0), (.27, 12), (.42, 3), (.58, 5), (T, 0)], tail=[(0, 17), (.12, 13), (.29, -15), (.44, 7), (.60, -2), (T, 0)],
                 breath=[(0, .8), (.14, .3), (.27, -1.4), (.5, .5), (T, 0)])
    stands = rig.animal["stand"]["body"]
    d = act_clip(rig, "land", Act(rig, T, keys(rig, table), feet, lambda t, b: add(b, stands, smooth(t, .05, .65)), soft=.022, clear=True), False, Style(), moments=c.moments)
    d.steps = c.steps
    return d


# ------------------------------------------------------------------------------------------------------------------- on the wall
def climb(rig, name):
    g = gaits.gait(rig, name)
    return gait_clip(rig, name, g, 4, Style(), kit_clips.alive(rig, 1200))


def climb_round(rig, name, side, spot=False):
    """The climb while it goes round on the wall: the body bends into the turn, the feet stay where they hold. spot: it stays where it is, and goes round with small quick steps."""
    import copy
    pace = rig.animal["paces"]["climb"]
    g, rate = gaits.gait(rig, "climb"), pace["spot"]["rate"] if spot else pace["turns"]
    straight, sway, feet = g.body, .55 if spot else 1.0, {}
    bends = dict(chest_yaw=9, loin_yaw=-6, neck_yaw=21, head_yaw=15, head_roll=-4, tail_yaw=26) if spot else dict(chest_yaw=11, loin_yaw=-12, neck_yaw=20, head_yaw=14, head_roll=-4, tail_yaw=19)     # the head goes first

    def body(ph, b):
        straight(ph, b)
        for k in ("x", "roll", "loin_yaw", "chest_yaw", "loin_roll", "chest_roll", "neck_yaw", "head_yaw", "neck_roll", "head_roll"):
            setattr(b, k, getattr(b, k) * sway)
        for k, x in bends.items():
            setattr(b, k, getattr(b, k) + side * x)
    for k, f in g.feet.items():
        f = copy.copy(f)
        inside = (rig.legs[k].side > 0) == (side > 0)
        if spot:
            f.lead = f.bias
            f.dx += rig.legs[k].side * (.09 if inside and not rig.legs[k].fore else .0)                  # the inner hind foot stays out from under the body
        else:
            f.lead = f.bias + (-.03 if inside else .035 if rig.legs[k].fore else -.09)          # the outer legs have the longer way: the hind one lands less far ahead
            f.dx += rig.legs[k].side * (-.05 if inside else -.14 if rig.legs[k].fore else -.15)
        feet[k] = f
    return gait_clip(rig, name, Gait(rig, pace["spot"]["frames"] / FPS if spot else g.T, 0.0 if spot else g.v, feet, body=body, drop=g.drop, turn=side * rate, like=g), 4, Style(), kit_clips.alive(rig, 1200))


def grip(k, *more):
    """The channels of a foot that holds, and steps: (from, until, ahead, outward)."""
    return steps([(0, 0, *GRIP[k]), *more], .09, 8)


def aside(rig, feet):
    """Outward is to the left for a left foot."""
    for k, ch in feet.items():
        if "x" in ch:
            ch["x"] = [(t, v * rig.legs[k].side) for t, v in ch["x"]]
    return feet


def climb_back(rig, name="climb_back", speed=1.3):
    """Backward over rock: the climb the other way round, as fast as it goes backward on the ground. A foot lands where it was lifted."""
    c = over_all(rig, "climb", lambda: climb(rig, "climb"))
    g, last = c.gait, len(c.frames) - 1
    n = round(c.seconds * g.v / speed * FPS)
    n -= n % 4                                                                                         # four strides, each of whole pictures

    def picture(i):
        at = last * (1 - i / n)
        a, w = c.frames[int(at)], at % 1
        return {j: M if w < 1e-6 else mixed(M, c.frames[int(at) + 1][j], w) for j, M in a.items()}

    def mixed(A, B, w):
        M = A + (B - A) * w                                                                            # a sixtieth of a second apart: a turn between them is next to nothing
        M[:3, :3] = mat(quat(M[:3, :3]))
        return M
    T = n / FPS
    lands = [dict(q, at=round((1 - (q["at"] / c.seconds + g.feet[q["foot"]].duty / 4) % 1) % 1 * T, 4)) for q in c.steps]
    return Clip(name, [picture(i) for i in range(n + 1)], True, [{}] * (n + 1), (0, -speed, 0), T / 4, sorted(lands, key=lambda q: q["at"]), gait=g)


def bend(rig, part, way):
    """One of BENDS all the way, down (-1) or up (1), to the left or to the right: each joint turns about where it is, and takes along what hangs on it."""
    most, joints = BENDS[part]
    f = {j: np.eye(4) for j in rig.names}
    for j, share in joints.items():
        turn = (Ry if part.endswith("side") else lambda a: Rx(-a))(way * most * share)
        # As one joint after the other turns, each about axes that went with the one before it.
        M = f[j] @ about(rig.p[j], turn)
        for k in hangs_.behind(j):
            f[k] = M
    return Clip(f"bend_{part}", [f, f], True, [{}, {}])


def climb_idle(rig, name="climb_idle", T=6.0):
    """It clings and breathes, looks up the wall and aside; a front foot feels for a better hold and comes back, later a hind one."""
    feet = aside(rig, {"lf": grip("lf", (1.35, 1.80, .22, .05), (4.55, 4.95, *GRIP["lf"])), "rf": grip("rf"), "lh": grip("lh"), "rh": grip("rh", (3.05, 3.45, .02, .04), (5.25, 5.60, *GRIP["rh"]))})
    table = dict(neck_yaw=[(0, 0), (.9, 3), (1.5, 15), (2.5, 13), (3.6, -13), (4.6, -10), (T, 0)], head_yaw=[(0, 0), (1.35, 11), (2.4, 8), (3.4, -12), (4.5, -6), (T, 0)], neck=[(0, 0), (1.4, 4), (2.6, -2), (4.0, 5), (T, 0)],
                 chest_yaw=[(0, -3), (1.6, 3), (3.4, -2), (T, -3)], loin_yaw=[(0, 4), (1.7, -1), (3.3, 4), (T, 4)], x=[(0, 0), (1.55, -.025), (3.2, .02), (T, 0)], roll=[(0, 0), (1.5, -1.6), (3.2, 1.2), (T, 0)],
                 tail_yaw=[(0, -8), (1.8, 6), (3.6, -4), (T, -8)])

    def cling(t, b, live=lying(rig, .5, 81)):
        live(t, b)
        add(b, CLUNG)
    return act_clip(rig, name, Act(rig, T, keys(rig, table), feet, cling, soft=.04), True, Style(), moments=[dict(kind="exhale", at=1.2, strength=.2), dict(kind="exhale", at=4.2, strength=.2)])


def climb_slip(rig, name="climb_slip", T=1.2):
    """Tired: the pads let go and drag, all at once; it catches itself, one front foot slaps on higher up, then the other. The entity goes down evenly (SLIPS), the clip makes the jerk."""
    down = SLIPS * T
    way = Curve([(0, 0), (.06, -.02), (.30, -.92), (.38, -1.03), (.50, -1), (T, -1)], .015)
    slides = lambda t: way(t) * down + SLIPS * t
    n = 48
    ts = [i * T / n for i in range(n + 1)]
    feet = {}
    for k, (hop, z0, up) in {"lf": ((.42, .62), .14, .12), "rf": ((.70, .90), -.04, .12), "lh": ((.88, 1.04), -.10, .06), "rh": ((.56, .72), .06, .06)}.items():
        a, b = hop
        feet[k] = {"z": [(t, z0 + slides(t) + up * (smooth(t, .05, .36) - smooth(t, a, b))) for t in ts],               # the pads drag less far than the body falls; then the foot is set again
                   "x": [(q, (GRIP[k][1] + d) * rig.legs[k].side) for q, d in ((0, 0), (.2, .03), (.5, .02), (T, 0))], "y": [(0, 0), (a, 0), ((a + b) / 2, .07), (b, 0), (T, 0)],
                   "pitch": [(0, 0), (.16, 5), (.34, 0), (a, 0), (a + .06, 10), (b, 0), (T, 0)]}
    table = dict(z=[(t, slides(t)) for t in ts], y=[(0, 0), (.10, .035), (.30, -.02), (.42, -.045), (.75, -.01), (T, 0)], pitch=[(0, 0), (.12, 3.5), (.34, -2.5), (.6, .5), (T, 0)], roll=[(0, 0), (.18, -4), (.42, 3), (.8, -1), (T, 0)],
                 chest_yaw=[(0, 0), (.2, -8), (.50, 9), (.80, -7), (T, 0)], loin_yaw=[(0, 0), (.22, 10), (.50, -9), (.82, 6), (T, 0)], neck=[(0, 0), (.12, 9), (.36, -2), (.7, 3), (T, 0)], head=[(0, 0), (.12, 6), (.36, -4), (T, 0)],
                 neck_yaw=[(0, 0), (.22, 8), (.52, -9), (.84, 6), (T, 0)], jaw=[(0, 0), (.14, 9), (.34, 3), (.6, 0), (T, 0)], tail_yaw=[(0, 0), (.22, 26), (.52, -20), (.86, 9), (T, 0)], tail=[(0, 0), (.2, -9), (.5, 4), (T, 0)])
    return act_clip(rig, name, Act(rig, T, keys(rig, table), feet, lambda t, b: add(b, CLUNG), soft=.012), True, Style(), speed=(0, -SLIPS, 0), moments=[dict(kind="grunt", at=.10, strength=.5), dict(kind="scrape", at=.08, strength=.8)],
                    steps=[("lf", .62, .7), ("rf", .90, .6), ("rh", .72, .5), ("lh", 1.04, .5)])


SLIPS = .25                                                    # metres a second


class Way:
    """The way of the entity round a corner of the rock: rows (seconds, metres along the first face from the corner (- before it), metres off that face, pitch) in the plane of the walk. at(t) -> its 4x4 in the
    corner's own frame: z towards the wall, y up, x to the left."""

    def __init__(self, rows, place):
        t = [r[0] for r in rows]
        self.curves, self.place = [Spline(t, [r[i] for r in rows], *(((rows[1][i] - rows[0][i]) / (t[1] - t[0]), (rows[-1][i] - rows[-2][i]) / (t[-1] - t[-2])))) for i in (1, 2, 3)], place

    def at(self, t):
        a, b, pitch = (c(t) for c in self.curves)
        M = np.eye(4)
        M[:3, :3], M[:3, 3] = Rx(-pitch), self.place(a, b)
        return M


INTO = [(0, 2.62, 0, 0), (.2, 1.84, .08, 13), (.4, 1.10, .38, 33), (.6, .55, .84, 56), (.8, .17, 1.28, 77), (1.0, 0, 1.62, 90)]                       # seconds, metres before the wall, metres up, pitch
OVER = [(0, -1.00, 0, 90), (.2, -.68, 0, 90), (.45, -.34, 0, 78), (.7, -.07, .22, 43), (.95, 0, .66, 11), (1.15, 0, 1.04, 1), (1.3, 0, 1.32, 0)]      # seconds, metres over the lip, metres in from the edge, pitch
GROUND, WALL = np.eye(4), np.eye(4)
WALL[:3, :3] = Rx(-90)                                         # y off the rock, z up along it


class Corner(Act):
    """An act whose feet stand on two faces of the rock while the body goes round the corner between them. plants: {leg: [(from, until, face, along, outward)]}: when the foot holds, on which face, and where on it, metres
    from the corner; between two of them it swings. faces: {name: (its frame: y off the rock, z the way its foot points)}."""

    def __init__(self, rig, seconds, trunk, way, plants, faces, high=.16, **kw):
        super().__init__(rig, seconds, trunk, None, **kw)
        self.way, self.plants, self.faces, self.high = way, plants, faces, high
        self.ways = {}

    def spot(self, leg, face, along, out):
        """Where the foot's end F is, and how the foot is turned, in the corner's frame."""
        M = self.faces[face]
        T = M[:3, :3] @ np.array([leg.T[0] + out * leg.side, 0, along]) + M[:3, 3]
        return T + M[:3, :3] @ (leg.F - leg.T), M[:3, :3], M[:3, 1]

    def flat(self, t, k):
        """The plane the foot stands on at t, in the entity's own space: (its normal, how far it is off the origin); None in the air."""
        rows = self.plants[k]
        r = rows[max((j for j, r in enumerate(rows) if t >= r[0] - 1e-9), default=0)]
        M = np.linalg.inv(self.way.at(t)) @ self.faces[r[2]]
        n = M[:3, 1]
        return n, float(n @ M[:3, 3])

    def carried(self, k, i, t, rate=240, soft=5.5):
        """Where the foot of leg k is at t, in the corner's frame, on its way between its places i and i + 1: the way as `pose` means it, with everything quicker than `soft` a second taken out, so that it leaves its place,
        goes in one arc and comes to rest, however the shoulder travels meanwhile."""
        if (k, i) not in self.ways:
            a, z = self.plants[k][i][1], self.plants[k][i + 1][0]
            n = max(int(round((z - a) * rate)), 8)
            X = np.array([self.pose(a + (z - a) * min(max(j / n, 1e-6), 1 - 1e-6), raw=True)[2][k] for j in range(n + 1)])
            X[0], X[-1] = (self.spot(self.rig.legs[k], *self.plants[k][j][2:])[0] for j in (i, i + 1))
            m = 6                                                                                    # it rests before and after
            Y = np.concatenate([np.repeat(X[:1], m, 0), X, np.repeat(X[-1:], m, 0)])
            D = np.diff(np.eye(len(Y)), 2, axis=0)
            hold = np.r_[np.full(m + 1, 1e6), np.ones(n - 1), np.full(m + 1, 1e6)]
            self.ways[k, i] = a, z, np.linalg.solve(np.diag(hold) + (n / (z - a) / (TAU * soft)) ** 4 * D.T @ D, hold[:, None] * Y)[m:-m]
        a, z, X = self.ways[k, i]
        s = np.linspace(a, z, len(X))
        return np.array([np.interp(t, s, X[:, c]) for c in range(3)])

    def pose(self, t, raw=False):
        """raw: only where the feet are meant to be, in the corner's frame."""
        rig, b = self.rig, self.body(t)
        out, fr = B.pose_trunk(rig, b)
        back, info = np.linalg.inv(self.way.at(t)), {}
        for k, leg in rig.legs.items():
            S, n = B.swing_blade(rig, out, fr, leg, 0.0, 0.0)
            rows = self.plants[k]
            i = max((j for j, r in enumerate(rows) if t >= r[0] - 1e-9), default=0)
            F, M, up = self.spot(leg, *rows[i][2:])
            down = t <= rows[i][1] + 1e-9 or i + 1 == len(rows)
            curl = 0.0
            if not down:
                u = (t - rows[i][1]) / (rows[i + 1][0] - rows[i][1])
                F1, M1, up1 = self.spot(leg, *rows[i + 1][2:])
                w = smooth(u) * .5 + u * .5 if 0 < u < 1 else u
                if leg.fore and rows[i][2] == "ground" and rows[i + 1][2] == "wall":                              # it is up early and opens before the rock, then claps on
                    u = u + .9 * u * (1 - u) ** 1.5
                w = smooth(u, 0, 1) * .6 + (3 * u * u - 2 * u ** 3) * .4
                rise = (self.high + (.24 if rows[i][2] == "wall" and rows[i + 1][2] == "ground" else 0)) * math.sin(math.pi * u) ** 1.1          # round the lip, not through it
                F = F * (1 - w) + F1 * w + (up * (1 - w) + up1 * w) * rise
                M = mat(slerp(quat(M), quat(M1), smooth(u, .15, .9)))
                curl = 22 * bump(u, 0, .3, .5, .95)
            if not down and not raw:                                                       # its way through the air as a whole, rounded
                F = self.carried(k, i, t)
            F, M = back[:3, :3] @ F + back[:3, 3], back[:3, :3] @ M @ Rx(curl)
            v = F - S
            far = np.linalg.norm(v)
            if raw:                                                                        # a long way through the air: the leg is carried half folded at the shoulder, not stretched out after its foot
                if not down:
                    w = smooth(far / leg.reach, .80, 1.15) * bump(u, 0, .30, .65, 1)
                    v = v * (1 - w) + ((leg.F - leg.S) * .84 + [0, .10, .26 if leg.fore else 0]) * w
                info[k] = self.way.at(t)[:3, :3] @ (S + v) + self.way.at(t)[:3, 3]
                continue
            if far > leg.reach * .985:
                F = S + v * (leg.reach * .985 / far)
            pts, R, ang, d, s = leg.solve(S, F, n)
            leg.place(out, pts, R, F, M)
            info[k] = dict(down=down, stretch=far / leg.reach, ang=ang, bend=s)
        if raw:
            return out, fr, info
        B.settle(rig, out, b.breath)
        return out, fr, info


def tail_on(rig, clip, way, solid, most=26.0, hangs=None):
    """The tail stays outside the rock on both sides of the corner, and bends round it softly: no link turns more than `most` degrees against the one before it. solid(points, how thick) -> the push that brings each
    out of the rock. hangs(second): how much of its own weight it follows, 0 to 1, the tip most: then it hangs from the hips, and they draw it over the edge."""
    c = next(c for c in rig.chains if c.name == "tail")
    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
    J = [b[0] for b in c.bends]
    P = np.array([rig.p[j] for j in J] + [np.array(rig.animal["loose"]["tail"]["tip"], float)])
    wide = np.interp(P[:, 2], [-4.03, -3.6, -2.9, -2.15, -1.5, -1.2], [.03, .15, .26, .31, .345, .37])
    long = np.linalg.norm(np.diff(P, axis=0), axis=1)
    E = np.array([way.at(i / FPS) for i in range(len(clip.frames))])
    M = np.array([[e @ f[j] for j in J] for e, f in zip(E, clip.frames)])                        # each link's own place as it was meant
    d = np.einsum("fkij,kj->fki", M[:, :, :3, :3], np.diff(P, axis=0))
    was, before = d, np.einsum("fij,j->fi", M[:, 0, :3, :3], P[0]) + M[:, 0, :3, 3] - d[:, 0]                # before: a link in front of the first, the hips
    if hangs:
        w = np.array([hangs(i / FPS) for i in range(len(d))])[:, None, None] * (np.arange(1, len(J) + 1) / len(J))[None, :, None] ** .6
        d = unit(d * (1 - w) + np.array([0, -1.0, 0]) * long[None, :, None] * w) * long[None, :, None]
    Q = np.concatenate([(np.einsum("fij,j->fi", M[:, 0, :3, :3], P[0]) + M[:, 0, :3, 3])[:, None]] * (len(J) + 1), 1)
    Q[:, 1:] += np.cumsum(d, 1)
    if solid is floor:                                           # what would go under the ground is laid out along it first
        for k in range(len(J)):
            v = d[:, k].copy()
            y = np.clip(np.maximum(v[:, 1], wide[k + 1] - Q[:, k, 1]), -long[k], long[k])
            flat_ = v * [1, 0, 1]
            Q[:, k + 1] = Q[:, k] + unit(flat_) * np.sqrt(long[k] ** 2 - y ** 2)[:, None] + y[:, None] * [0, 1, 0]
    most = np.radians(np.r_[44, 40, 34, [most] * (len(J) - 2)])                                  # its thick root gives more in one place than the rest would
    chord = 2 * np.cos(most / 2)
    if solid is inner:
        Q[:, 1:] = Q[:, :1] + np.cumsum(let_go(rig, clip, d, Q[:, 0], long), 1)
    for _ in range(0 if solid is inner else 160):
        Q[:, 1:] += solid(Q[:, 1:], wide[1:])
        for k in range(1, len(J) + 1):                                                           # two links that fold too much push the outer end on
            a = before if k == 1 else Q[:, k - 2]
            v, far = Q[:, k] - a, .5 * chord[k - 1] * (long[max(k - 2, 0)] + long[k - 1])
            short_ = np.maximum(far - np.linalg.norm(v, axis=1, keepdims=True), 0)
            Q[:, k] += unit(v) * short_ * .8
            if k > 2:
                Q[:, k - 2] -= unit(v) * short_ * .2
        for k in range(len(J)):
            Q[:, k + 1] = Q[:, k] + unit(Q[:, k + 1] - Q[:, k]) * long[k]
    for i, f in enumerate(clip.frames):
        back = np.linalg.inv(E[i])
        for k, j in enumerate(J):
            N = np.eye(4)
            N[:3, :3] = shortest(was[i, k] / long[k], (Q[i, k + 1] - Q[i, k]) / long[k]) @ M[i, k, :3, :3]
            N[:3, 3] = Q[i, k] - N[:3, :3] @ P[k]
            f[j] = back @ N
    return clip


def inner(p, wide):
    """In a corner between ground and wall its own weight lays it out (let_go)."""


@functools.lru_cache(maxsize=2)
def hanging(rig):
    """Its tail on a wall when nothing pulls at it, in the plane of the climb: (the chain, the way each of its links points in the climb, degrees up from straight back; its root, metres ahead of the entity and off the
    rock, and straight back at its hips; the pictures of the climb and of the fast one)."""
    J, P = links(rig)
    both = [climb(rig, name).frames[:-1] for name in UPWARD]
    X = [np.array([spots(rig, f) for f in frames]) for frames in both]
    ups = np.mean([np.arctan2(np.diff(x[..., 1]), -np.diff(x[..., 2])).mean(0) for x in X], 0)
    root = np.mean([x[:, 0].mean(0) for x in X], 0)
    back = np.mean([-f["pelvis"][:3, 2] for frames in both for f in frames], 0)
    hips = math.atan2(back[1], -back[2])
    return drag.Tail(np.linalg.norm(np.diff(P, axis=0), axis=1), UNDER, -np.diff(np.r_[hips, ups])), np.degrees(ups), (root[2], root[1], hips), both


def links(rig):
    J = [b[0] for b in next(c for c in rig.chains if c.name == "tail").bends]
    return J, np.array([rig.p[j] for j in J] + [np.array(rig.animal["loose"]["tail"]["tip"], float)])


def let_go(rig, clip, d, root, long):
    """The links of the tail in climb_in, in the corner's frame: from how it is carried in the stride before, let go within a quarter of a second: it falls to the ground, drags after the hips and bends where they pull it up
    the wall. d: the links as meant [picture, link, 3], for the way they point aside: on the ground that runs out."""
    chain = hanging(rig)[0]
    way = lambda v: np.unwrap(np.mod(np.arctan2(v[..., 1], v[..., 2]), TAU), axis=0)
    E = [Way(INTO, lambda a, b: (0, b, -a)).at(i / FPS)[:3, :3] for i in range(len(d))]
    hips = way(np.array([-(e @ f["pelvis"][:3, :3])[:, 2] for e, f in zip(E, clip.frames)]))
    q = chain.runs((len(d) - 1) / FPS, drag.path(np.c_[root[:, 2], root[:, 1], hips], FPS), way(d)[0], weight=lambda t: (0, -smooth(t, 0, .22)))
    x = np.c_[root[:, 0], root[:, :1] + np.cumsum(d[:, :, 0], 1)] * fades(rig, np.interp(np.arange(len(d)) / FPS, [0, .30, 1], [4.2, LOW, LOW]))
    aside_ = np.arcsin(np.clip(np.diff(x) / long, -.6, .6))
    return np.stack([np.sin(aside_), np.cos(aside_) * np.sin(q), np.cos(aside_) * np.cos(q)], -1) * long[None, :, None]


def lags(rig, clip, way, weight=None, ends=.18, follows=None, lay=None):
    """The tail in a clip through the air: it means to do what the clip does, but it is long and heavy, and the hips have to pull it along: the root goes first, the tip last. way(second): the entity in the world, z towards
    the rock at 0, y up from the ground; weight(second): how much of its weight it feels. follows: it holds itself instead, and each link comes round to where it means to be so many times a second, the first and the last one. lay: the clip with its tail on the ground, for one that begins there. Over the last `ends` seconds it comes to where the clip has it."""
    J, P = links(rig)
    chain, n = hanging(rig)[0], len(clip.frames)
    E = np.array([way(i / FPS) for i in range(n)])
    X = np.array([(e[:3, :3] @ spots(rig, f).T).T + e[:3, 3] for e, f in zip(E, clip.frames)])
    d = np.diff(X, axis=1)
    angle = lambda v: np.unwrap(np.unwrap(np.mod(np.arctan2(v[..., 1], v[..., 2]), TAU), axis=0), axis=-1)
    meant, hips = angle(d), angle(np.array([-(e[:3, :3] @ f["pelvis"][:3, 2]) for e, f in zip(E, clip.frames)]))
    hips = hips + TAU * np.round((meant[0, 0] - hips[0]) / TAU)
    if lay:
        flat = angle(np.diff([(e[:3, :3] @ spots(rig, f).T).T for e, f in zip(E, lay.frames)], axis=1))
        flat = flat + TAU * np.round((meant[0, 0] - flat[0, 0]) / TAU)
        meant = flat + (meant - flat) * np.array([smooth(i / FPS, *LETS_GO) for i in range(n)])[:, None]
    bends, ts = np.diff(np.c_[hips, meant], axis=1), np.arange(n) / FPS
    if follows:
        q = drag.follows(meant, FPS, TAU * np.linspace(*follows, len(J)))
    else:
        rest = lambda t: np.array([np.interp(t, ts, b) for b in bends.T])
        q = chain.runs(ts[-1], drag.path(np.c_[X[:, 0, 2], X[:, 0, 1], hips], FPS, rests=lay is not None), meant[0], weight=lambda t: (0, -weight(t)), rest=rest)
    w = np.array([smooth(t, ts[-1] - ends, ts[-1]) for t in ts])[:, None]
    q = q + (meant - q) * w
    aside_ = np.arcsin(np.clip(d[..., 0] / chain.long, -.6, .6))
    to = np.stack([np.sin(aside_), np.cos(aside_) * np.sin(q), np.cos(aside_) * np.cos(q)], -1)
    for i, f in enumerate(clip.frames):
        back, at = E[i, :3, :3].T, X[i, 0]
        for k, j in enumerate(J):
            R = back @ shortest(d[i, k] / np.linalg.norm(d[i, k]), to[i, k]) @ E[i, :3, :3] @ f[j][:3, :3]
            f[j] = np.eye(4)
            f[j][:3, :3], f[j][:3, 3] = R, back @ (at - E[i, :3, 3]) - R @ P[k]
            at = at + to[i, k] * chain.long[k]
    return clip


LOW = INTO[-1][2]                                                # metres its place is from the ground, along the rock, as climb_in ends


def fades(rig, far):
    """What is left of the sway of the climb, metres to a side, at each joint of the tail and its tip, with its place so many metres from the ground: what hangs swings, less and less down to where it lies, and what lies is
    only dragged a little to and fro."""
    _, P = links(rig)
    far = np.atleast_1d(np.asarray(far, float))[:, None]
    s = np.clip((P[0, 2] - P[None, :, 2]) / np.maximum(far + P[0, 2], .3), 0, 1)
    return 1 - .74 * np.clip((4.2 - far) / .8, 0, 1) * s * s * (3 - 2 * s)                     # near its tip there is too little left lying to hold it


# The row of poses that the graph lays over all it does on a wall, by the number `lands`: metres that its place is from the ground, measured along the rock straight back -> which of them. 1: all of its tail lies on the
# ground; 0: it hangs free. `slope`: the same for a rock that leans back, degrees by LEANS. drag.py puts them into its description.
AT, FREE = (1.62, 1.85, 2.10, 2.40, 2.72, 3.05, 3.40, 3.70, 3.95, 4.20, 4.55), 5.30
CALMS = (1.62, 2.45, 3.30)                                      # and where the sway of the climb runs out in what still lies
TIPS = 1.0, 1.26                                                # metres more to the ground while its body tips (climb_over, climb_in_air), for its tail hangs from its hips then: by how level its back is, by how far its head is from straight up
HEAVY = .8, -.3                                                # down the rock, and against it: it is wet, and it holds itself
LEANS = {"": 0.0, "_half": 20.0, "_lean": 40.0}
UPWARD = {"climb": 1.8, "climb_fast": 3.0}                      # metres a second


def which(far):
    return round((FREE - far) / (FREE - AT[0]), 3)


def up_a_rock(rig, lean, speed, seconds, down=False):
    """From the first step into the wall on, the tail in the plane of the climb: [picture, link], degrees it points up from straight back; and its place then, metres from the ground along the rock.
    down: it has come down the rock head first instead: rock and ground change places, and its weight pulls the tail down the rock while that still holds on to it a little."""
    chain, ups, (ahead, off, hips), _ = hanging(rig)
    a, long = math.radians(lean), INTO[0][1]
    way, clip = Way(INTO, lambda a, b: (0, b, -a)), into(rig)
    J, P = links(rig)
    rows, n = [], len(clip.frames) - 1
    for i, f in enumerate(clip.frames):
        t = i / FPS
        z, y, pitch = (c(t) for c in way.curves)
        x = -long + (long + LOW * math.sin(a)) * (1 - z / long)                                      # as the code moves it (WallClimb.Join): the same shares of another way
        y, pitch = y * math.cos(a), math.radians(pitch) * (1 - lean / 90)
        root, back = f[J[0]][:3, :3] @ P[0] + f[J[0]][:3, 3], -f["pelvis"][:3, 2]
        rows.append((x + root[2] * math.cos(pitch) - root[1] * math.sin(pitch), y + root[2] * math.sin(pitch) + root[1] * math.cos(pitch), math.pi + pitch - math.atan2(back[1], -back[2]), pitch))
    rows = np.array(rows)
    q = np.unwrap(np.mod([math.atan2(v[1], v[2]) for v in np.diff(spots(rig, clip.frames[0]), axis=0)], TAU))
    out = chain.runs(n / FPS + seconds, drag.path(rows[:, :3], FPS, (speed * math.sin(a), speed * math.cos(a), 0)), q, lean=a, weight=lambda t: (HEAVY[0] * smooth(t, .7, 1.1), HEAVY[1]) if down else (0, -smooth(t, 0, .22)))
    pitch = np.r_[rows[:, 3], np.full(len(out) - n - 1, rows[-1, 3])]
    return np.degrees(pitch[:, None] + math.pi - out), LOW + speed * np.maximum(np.arange(len(out)) / FPS - n / FPS, 0)


def spots(rig, f):
    """Where the joints of its tail, and the tip, are in a picture."""
    J, P = links(rig)
    return np.array([f[j][:3, :3] @ P[k] + f[j][:3, 3] for k, j in enumerate(J)] + [f[J[-1]][:3, :3] @ P[-1] + f[J[-1]][:3, 3]])


@functools.lru_cache(maxsize=2)
def into(rig):
    return climb_in(rig, falls=False)


@functools.lru_cache(maxsize=4)
def posed(rig, lean, down=False):
    """The row of poses in the plane of the climb: [AT, link], degrees up from straight back. Between the two speeds there is little to choose, so it is the mean of both."""
    both = []
    for v in UPWARD.values():
        up, far = up_a_rock(rig, lean, v, (FREE - LOW) / v, down)
        k = np.searchsorted(far, LOW + 1e-6)                                                       # from the last picture that is still at the start on
        both.append(np.stack([np.interp(AT, far[k - 1:], up[k - 1:, i]) for i in range(up.shape[1])], 1))
    return np.mean(both, 0)


def poses(rig):
    """{name: the numbers of its description}: how each link points, degrees up from level, as standing.held reads it."""
    _, P = links(rig)
    d = np.diff(P, axis=0)
    d[-1] = d[-2]
    rest = np.degrees(np.arctan2(d[:, 1], -d[:, 2]))
    rows = {"tail_along" + (f"_{n}" if n else "") + end: row for end, lean in LEANS.items() for n, row in enumerate(posed(rig, lean))}
    rows |= {"tail_down" + (f"_{n}" if n else ""): row for n, row in enumerate(posed(rig, 0.0, True))}
    return {n: {"tail": [[round(float(x), 1), 0] for x in row - hanging(rig)[1] + rest]} for n, row in rows.items()}


def chained(rig, turns):
    """A picture in which each joint of the tail is turned (3x3) and hangs on the one before it."""
    J, P = links(rig)
    f, at = {j: np.eye(4) for j in rig.names}, P[0]
    for k, (j, R) in enumerate(zip(J, turns)):
        f[j] = np.eye(4)
        f[j][:3, :3], f[j][:3, 3] = R, at - R @ P[k]
        at = at + R @ (P[k + 1] - P[k])
    return f


def calmed(rig, clip, far):
    """What the tail does otherwise than in that climb where it lies on the ground, on top of its pose there: the sway runs out in it. As long as the climb, and in step with it. far: how far its place is from the ground
    (CALMS); none: nothing."""
    frames = hanging(rig)[3][list(UPWARD).index(clip)]
    if far is None:
        return Clip("tail_calm", [chained(rig, [np.eye(3)] * len(TAIL))] * (len(frames) + 1), True, [{}] * (len(frames) + 1))
    J, P = links(rig)
    d, long = np.diff(P, axis=0), np.linalg.norm(np.diff(P, axis=0), axis=1)
    ups = hanging(rig)[1]
    pose = np.array([np.interp(far, AT, c) for c in posed(rig, 0.0).T]) - ups                          # against the climb, all in all
    left = fades(rig, far)[0]
    still = np.clip((1 - (left[1:] + left[:-1]) / 2) / .74, 0, 1)
    X = np.array([spots(rig, f) for f in frames])
    want, out = X[:, :, 0] * left, []
    for f, x, sway in zip(frames, want, np.degrees(np.arctan2(np.diff(X[..., 1]), -np.diff(X[..., 2]))) - ups):
        before, got, turns, all_ = f["pelvis"][:3, :3], f["pelvis"][:3, :3], [], np.eye(3)
        for k, j in enumerate(J):
            own_, before = before.T @ f[j][:3, :3], f[j][:3, :3]
            F = got @ own_ @ Rx(pose[k] - (pose[k - 1] if k else 0))
            a, u = math.asin(max(min((x[k + 1] - x[k]) / long[k], .6), -.6)), math.radians(ups[k] + pose[k] + sway[k] * (1 - still[k]))
            to = np.array([math.sin(a), math.cos(a) * math.sin(u), -math.cos(a) * math.cos(u)])
            got = shortest(F @ d[k] / long[k], to) @ F
            all_ = all_ @ F.T @ got
            turns.append(all_)
        out.append(chained(rig, turns))
    return Clip("tail_calm", [*out, out[0]], True, [{}] * (len(out) + 1))


def leaning_in(rig, lean):
    """What the tail has to do otherwise while it goes into a rock that leans back, as long as climb_in."""
    n = len(into(rig).frames)
    more = up_a_rock(rig, lean, 1.8, 0)[0][:n] - up_a_rock(rig, 0.0, 1.8, 0)[0][:n] if lean else np.zeros((n, len(UNDER) - 1))
    return Clip("tail_in", [chained(rig, [Rx(x) for x in row]) for row in more], False, [{}] * n)


def outer(p, wide):
    """Round the lip of a wall: over the top or in front of the face, whichever is nearer."""
    a, b = np.maximum(wide - p[..., 1], 0), np.maximum(p[..., 2] + wide, 0)
    out = np.zeros_like(p)
    out[..., 1], out[..., 2] = np.where(a < b, a, 0), np.where(a < b, 0, -b)
    return out


def cornered(rig, name, T, table, way, plants, solid, moments, lands, hangs=None, falls=True):
    a = Corner(rig, T, keys(rig, table), way, plants, {"ground": GROUND, "wall": WALL}, soft=.03)
    c = act_clip(rig, name, a, False, Style(), moments=moments)
    c.steps = [dict(foot=k, at=t, strength=s, pos=(np.linalg.inv(way.at(t)) @ np.r_[a.spot(rig.legs[k], *next(r for r in plants[k] if abs(r[0] - t) < 1e-6)[2:])[0], 1])[:3]) for k, t, s in lands]
    c = tail_on(rig, c, way, solid, hangs=hangs) if falls else c
    c.flat = lambda i, k: a.flat(i / FPS, k)
    return c


def climb_in(rig, name="climb_in", T=1.0, falls=True):
    """From the ground into the wall in one reach: the head goes up first, a front foot slaps on high, the chest follows and the back bends into the corner; the hind feet run after it and step over."""
    n = 1.62
    plants = {"lf": [(0, .05, "ground", -1.40, -.05), (.37, .64, "wall", 1.80, .08), (.90, 2, "wall", n + 1.00, .09)], "rf": [(0, .02, "ground", -1.70, -.05), (.50, .80, "wall", 2.08, .08), (1.0, 2, "wall", n + 1.48, .09)],
              "lh": [(0, .06, "ground", -3.25, -.05), (.24, .44, "ground", -2.20, 0), (.60, .78, "ground", -1.25, 0), (1.0, 2, "wall", n - .42, .09)], "rh": [(0, .28, "ground", -3.16, -.05), (.47, .68, "ground", -1.60, 0), (.90, 2, "wall", n - .92, .09)]}
    table = dict(y=[(0, -.02), (.12, -.065), (.29, .035), (.41, 0), (.52, -.04), (.64, -.01), (.82, -.13), (T, -.195)], chest=[(0, 0), (.09, 3), (.22, 18), (.40, 16), (.56, 11), (.70, 12), (T, 0)], loin=[(0, 0), (.13, 7), (.28, -5), (.50, -22), (.76, -18), (T, -1.5)],
                 chest_roll=[(0, 0), (.20, 7), (.40, -7), (.56, 7), (.74, -4), (T, 1)], neck=[(0, 6), (.07, 21), (.17, 33), (.27, 34), (.44, 29), (.62, 8), (.8, -6), (T, -12)],
                 head=[(0, 2), (.06, 13), (.16, 10), (.5, 3), (.8, 9), (T, 12)], chest_yaw=[(0, 6), (.20, 9), (.44, -13), (.66, 10), (.86, -10), (T, 13)], loin_yaw=[(0, -8), (.24, -13), (.44, 11), (.68, -12), (.88, 10), (T, -14)],
                 neck_yaw=[(0, -4), (.2, -6), (.46, 9), (.68, -7), (.88, 7), (T, -9)], x=[(0, 0), (.22, -.03), (.45, .04), (.68, -.03), (.88, .03), (T, -.04)], z=[(0, 0), (.13, -.07), (.30, .05), (.46, .13), (.56, .13), (.70, .17), (.86, .15), (T, .05)], tail=[(0, 3), (.3, -14), (.6, -26), (.85, -14), (T, 2)],
                 tail_yaw=[(0, 0), (.3, 14), (.55, -16), (.8, 12), (T, -4)])
    return cornered(rig, name, T, table, Way(INTO, lambda a, b: (0, b, -a)), plants, inner, [dict(kind="slap", at=.37, strength=1.0), dict(kind="slap", at=.50, strength=.9), dict(kind="exhale", at=.2, strength=.6)],
                    [("lf", .37, 1.0), ("rf", .50, .9), ("lh", .24, .5), ("lh", .60, .5), ("rh", .47, .5), ("rh", .90, .7)], falls=falls)


def climb_over(rig, name="climb_over", T=1.3):
    """Over the lip: one front foot takes the top, then the other, which stays there until the chest is over the edge and the back bends round the edge; the hind feet push off the face and are set down on top; the tail slides after."""
    e = 1.32
    plants = {"lf": [(0, .24, "wall", -.08, .09), (.51, .79, "ground", .42, .03), (.99, 1.06, "ground", 1.62, .03), (1.21, 2, "ground", e + 1.12, 0)], "rf": [(0, .08, "wall", -.34, .09), (.34, .59, "ground", .235, .01), (.79, 1.04, "ground", 1.16, .03), (1.28, 2, "ground", e + 1.00, 0)],
              "lh": [(0, .22, "wall", -1.42, .09), (.46, .84, "wall", -.42, .05), (1.05, 2, "ground", e - 1.01, 0)], "rh": [(0, .30, "wall", -2.02, .09), (.54, .70, "wall", -.88, .05), (1.0, 2, "ground", e - .86, 0)]}
    table = dict(y=[(0, -.195), (.35, -.19), (.52, -.15), (.68, -.09), (.84, -.085), (1.02, -.04), (1.16, -.02), (T, -.02)], pitch=[(0, 0), (.20, -4), (.45, -6), (.70, 5), (.94, 12), (1.13, 7), (T, 0)],
                 chest_roll=[(0, 3), (.24, -5), (.44, 8), (.62, -8), (.84, 3), (1.02, -2), (T, 0)], roll=[(0, 1), (.24, -2), (.45, 3), (.64, -3), (.88, 2), (1.08, -1), (T, 0)], chest=[(0, 0), (.25, 3), (.46, -15), (.62, -38), (.80, -47), (.98, -31), (1.14, -9), (T, 0)], loin=[(0, -1.5), (.4, 4), (.70, 19), (.95, 15), (1.18, 2), (T, 0)],
                 neck=[(0, -12), (.12, -3), (.24, 9), (.50, -6), (.80, 21), (1.0, 14), (T, 0)], head=[(0, 12), (.25, 8), (.55, -9), (.9, -4), (T, 0)], chest_yaw=[(0, 12), (.22, -12), (.46, 8), (.72, 9), (.95, -7), (1.15, -4), (T, 0)],
                 loin_yaw=[(0, -13), (.24, 12), (.50, -12), (.74, 9), (.98, -9), (1.16, 4), (T, 0)], neck_yaw=[(0, -8), (.24, 8), (.48, -8), (.70, 8), (.96, -6), (T, 0)], x=[(0, -.03), (.24, .04), (.48, -.03), (.72, .03), (1.0, -.02), (T, 0)],
                 tail=[(0, 2), (.4, 2), (.75, 6), (1.0, 12), (T, 8)], tail_yaw=[(0, 6), (.3, -10), (.6, 12), (.95, -10), (T, 0)])
    return cornered(rig, name, T, table, Way(OVER, lambda a, b: (0, a, b)), plants, outer, [dict(kind="slap", at=.34, strength=.9), dict(kind="slap", at=.51, strength=.9), dict(kind="grunt", at=.45, strength=.4)],
                    [("rf", .34, .9), ("lf", .51, .9), ("rf", .79, .7), ("lf", .99, .6), ("lf", 1.21, .5), ("rf", 1.28, .5), ("lh", .46, .6), ("rh", .54, .6), ("rh", 1.0, .7), ("lh", 1.05, .7)], hangs=lambda t: .92 * smooth(t, .10, .50) - .47 * smooth(t, 1.0, T))


def spread_out(rig, much=1.0):
    """How the legs hang while it flies at a wall or off it: wide apart, the front ones ahead, the soles towards the rock."""
    out = {}
    for k, leg in rig.legs.items():
        out[k] = dict(fx=.10 * leg.side * much, fy=.24 * much, fz=(.26 if leg.fore else -.16) * much, curl=-6)
    return out


def climb_in_air(rig, name="climb_in_air", T=.70):
    """It flies at the wall with its legs spread and its toes open, hits it with all four, front feet first, gives with its whole body and hangs there; the tail claps on after it."""
    feet, on = {}, {"lf": .29, "rf": .31, "lh": .36, "rh": .38}
    for k, h in spread_out(rig).items():
        z, x = GRIP[k]
        a, s = on[k], rig.legs[k].side
        feet[k] = {"free": [(0, 1), (a - .06, 1), (a, 0), (T, 0)], "fx": [(0, h["fx"] * .5), (a - .12, h["fx"]), (T, h["fx"])], "fy": [(0, h["fy"] * .6), (.14, h["fy"]), (a, .10), (T, .10)], "fz": [(0, h["fz"] * .3), (.16, h["fz"]), (T, h["fz"])],
                   "curl": [(0, 16), (.16, h["curl"]), (T, 0)], "z": [(0, z), (T, z)], "x": [(0, x * s), (T, x * s)]}
    table = dict(y=[(0, .05), (.18, .20), (.29, -.04), (.38, -.265), (.50, -.18), (T, -.205)], pitch=[(0, 0), (.16, 7), (.29, 4), (.38, -2), (.5, .6), (T, 0)], chest=[(0, 0), (.18, 10), (.36, -5), (.5, 1.5), (T, 0)], loin=[(0, 0), (.18, -8), (.38, 7), (.52, -3), (T, -1.5)],
                 neck=[(0, 0), (.16, 15), (.36, -7), (.5, -8), (T, -12)], head=[(0, 0), (.16, 5), (.36, 6), (.5, 14), (T, 12)], tail=[(0, 0), (.16, 12), (.34, 23), (.46, 12), (.58, 5), (T, 2)], tail_yaw=[(0, 0), (.3, 12), (.5, -10), (T, -8)], jaw=[(0, 0), (.14, 5), (.32, 0), (T, 0)])
    c = act_clip(rig, name, Act(rig, T, keys(rig, table), feet, soft=.015, clear=True), False, Style(), moments=[dict(kind="slap", at=.30, strength=1.0), dict(kind="slap", at=.37, strength=.9), dict(kind="exhale", at=.34, strength=.7)],
                    steps=[(k, a, 1.0 if rig.legs[k].fore else .8) for k, a in on.items()])
    ease = lambda x: smooth(x, 0, 1)

    def way(t):                                                                               # as the code moves it (parts.clings, "air_in"), high over the ground
        M = np.eye(4)
        M[:3, :3], M[:3, 3] = Rx(-90 * ease(t / .28)), (0, 20, -1.2 * (1 - ease(t / .30)))
        return M
    return lags(rig, c, way, follows=(7.0, 1.25), ends=.25)


def jump(rig):
    """The body is thrown up, and the tail is drawn after it: the hips take its root along, the tip lies on the ground a moment longer and leaves last."""
    def way(t):
        M = np.eye(4)
        M[1, 3] = max(LEAVES * t - 4.905 * t * t, 0)
        M[2, 3] = -50
        return M
    return lags(rig, standing.jump(rig), way, lambda t: .8 * (1 - smooth(t, .25, .55)), .42, lay=tail_lies(rig, standing.jump(rig)))


LEAVES = 5.0                                                    # metres a second upwards
LETS_GO = .10, .35                                              # seconds in which its tail stops meaning to lie on the ground


def climb_off(rig, name="climb_off", T=1.0):
    """It draws in against the rock, shoves off with all four, and comes round in the air with its tail, legs out for the landing."""
    feet = {}
    for k, h in spread_out(rig).items():
        z, x = GRIP[k]
        leg, s = rig.legs[k], rig.legs[k].side
        a = .13 if leg.fore else .17
        end = standing.hangs(rig, leg)
        feet[k] = {"free": [(0, 0), (a, 0), (a + .07, 1), (T, 1)], "z": [(0, z), (T, z)], "x": [(0, x * s), (T, x * s)], "pitch": [(0, 0), (.08, 0), (a + .03, 26), (T, 26)],
                   "fx": [(a, .02 * s), (.40, .14 * s), (.75, .05 * s), (T, end["fx"])], "fy": [(a, -.26), (.36, .10), (.70, .30), (T, end["fy"])], "fz": [(a, z), (.36, -.12 if leg.fore else -.22), (.72, .20 if leg.fore else .04), (T, end["fz"])],
                   "r": [(0, 0), (.5, .1), (T, end["r"])], "curl": [(a, 24), (.42, 22), (.8, -4), (T, end["curl"])]}
    table = dict(y=[(0, -.205), (.09, -.262), (.19, .13), (.35, .10), (T, .02)], pitch=[(0, 0), (.09, -1), (.2, 6), (.45, 2), (T, 3)], chest=[(0, 0), (.09, -4), (.22, 14), (.55, -6), (T, 0)], loin=[(0, -1.5), (.09, 5), (.24, -12), (.55, 8), (T, 3)],
                 neck=[(0, -12), (.09, -13), (.24, 16), (.55, -12), (T, -5)], head=[(0, 12), (.09, 11), (.3, 6), (.6, -6), (T, 2)], tail=[(0, 2), (.09, 23), (.30, -34), (.55, 18), (.8, 9), (T, 6)], tail_yaw=[(0, -8), (.3, 24), (.6, -14), (T, 0)], chest_yaw=[(0, 0), (.3, 7), (.6, -5), (T, 0)],
                 loin_yaw=[(0, 0), (.32, -9), (.62, 6), (T, 0)], jaw=[(0, 0), (.2, 6), (.5, 0), (T, 0)])
    return act_clip(rig, name, Act(rig, T, keys(rig, table), feet, soft=.02), False, Style(), wind=4, moments=[dict(kind="takeoff", at=.16, strength=1.0), dict(kind="exhale", at=.18, strength=.7)])


# ------------------------------------------------------------------------------------------------------------------- its powers and its blows
def standing_act(rig, name, T, table, feet=None, loop=False, seed=91, calm=None, moments=(), steps_=(), extra=None, soft=.03, style=None):
    live = alive(rig, max(T, 4.0) if not loop else T, T / max(1, round(T / 2.6)), .6, seed, calm or (lambda t: .3 * (1 - smooth(t, 0, .15) + smooth(t, T - .3, T))))

    def lives(t, b):
        live(t, b)
        if extra:
            extra(t, b)
    f = home(rig)
    for k, ch in (feet or {}).items():
        f[k] = {**f[k], **ch}
    return act_clip(rig, name, Act(rig, T, keys(rig, table), f, lives, soft=soft, clear=True), loop, style or Style(), moments=list(moments), steps=steps_)


def trail(rig, name="trail", T=1.0):
    """Laid over any gait as the difference to `still`: low, the throat blown up, the tail held high with its fire; twice a round it presses."""
    p = lambda a, m, n=2: [(T * i / 24, m + a * math.cos(TAU * n * i / 24)) for i in range(25)]
    table = dict(y=p(.007, -.035), chest=p(.5, 1.5), neck=p(-.6, -5), head=p(.4, 5), tail=p(1.4, 13), throat=p(1.6, 7))
    return act_clip(rig, name, Act(rig, T, keys(rig, table), None, soft=.0), True, Style(held=("tail",)))


ARCH = dict(y=-.165, pitch=-1.0, chest=-6.0, loin=7.0, neck=-9.0, head=4.0, chest_yaw=22.0, loin_yaw=-28.0, neck_yaw=36.0, head_yaw=20.0, tail=4.0, throat=3.0)          # low on bent elbows, the ribs bent, the head laid in to its left and the tail round on that side up to it: a ring


ROUND = {f"tail_{i:03d}": -(19.5 if i < 8 else 5.5) for i in range(1, 17)}                      # its thick root bends most; the rest runs forward along its flank to the head


def shield(rig, name, T, much, loop=False, moments=(), unwinds=False):
    """unwinds: out of the ring the hands press the head up first, the chest settles, and the tail lets go from the hips outward, its tip last."""
    c = Curve(much, .02)
    late_ = Curve([(t + (.05 if 0 < t < T else 0), v) for t, v in much], .02)

    def arch(t, b):
        w, v = c(t), late_(t)
        if unwinds:
            first, then = 1 - smooth(t, 0, .27), 1 - smooth(t, .07, .43)
            for k, x in ARCH.items():
                setattr(b, k, getattr(b, k) + x * (first if k.startswith(("neck", "head")) else then))
            b.neck += 7 * bump(t, .02, .18, .24, .46)
            b.chest += 5 * bump(t, .03, .20, .26, .48)
            b.turns = {n: q * (1 - smooth(t, .05 + .0135 * i, .33 + .0135 * i)) for i, (n, q) in enumerate(ROUND.items())}
            b.tail += 13 * bump(t, .03, .22, .28, .5)
            return
        for k, x in ARCH.items():
            setattr(b, k, getattr(b, k) + x * (v if k.startswith(("tail", "neck", "head")) else w))
        b.turns = {n: q * v for n, q in ROUND.items()}
        b.tail += 44 * max(v * (1 - v), 0)                       # over the ground on its way round
        if loop:                                               # it holds its breath and trembles
            q = math.sin(TAU * 11 * t / T * 2) * .25
            b.loin_yaw += q
            b.tail_yaw += 5 * math.sin(TAU * t / T) + 2 * q
            b.y += .006 * math.sin(TAU * t / T)
            b.throat += 3 * math.sin(TAU * 4 * t / T)
    return standing_act(rig, name, T, {}, loop=loop, extra=arch, moments=moments, calm=lambda t: .15, style=Style(held=("tail",)))


VENT = dict(y=-.225, pitch=2.0, chest=5.0, loin=-3.0, neck=7.0, head=9.0, tail=-3.0)                         # flat on the warm air, the head up


def updraft(rig, name, T, much, loop=False, moments=()):
    c = Curve(much, .02)
    wide = {"lf": (.05, .10), "rf": (.05, .10), "lh": (-.04, .08), "rh": (-.04, .08)}

    def flat(t, b):
        w = c(t)
        add(b, VENT, w)
        if loop:                                               # the throat pumps, the flanks work, the whole animal lifts a little in the hot air
            q = TAU * t / T
            b.throat += 7 + 7 * math.cos(5 * q)
            b.breath += .9 * math.sin(5 * q)
            b.y += .010 * math.sin(5 * q - .8)
            b.neck += 2.0 * math.sin(q)
            b.head += 1.2 * math.sin(5 * q)
            b.tail += 4 * math.sin(q + 1)
            b.tail_yaw += 10 * math.sin(q)
            b.neck_yaw += 5 * math.sin(q + 2)
        else:
            b.throat += 14 * w
    stand = rig.animal["stand"]["feet"]
    feet = {}
    for k, (z, x) in wide.items():
        a = {"lf": .06, "rh": .12, "rf": .22, "lh": .28}[k]
        s = rig.legs[k].side
        go = (a, a + .22)
        if loop:
            feet[k] = {"z": [(0, stand[k] + z)], "x": [(0, x * s)]}
        elif much[0][1] < much[-1][1]:
            feet[k] = aside(rig, {k: steps([(0, 0, stand[k], 0), (*go, stand[k] + z, x)], .07, 8)})[k]
        else:
            feet[k] = aside(rig, {k: steps([(0, 0, stand[k] + z, x), (*go, stand[k], 0)], .07, 8)})[k]
    return standing_act(rig, name, T, {}, feet, loop=loop, extra=flat, moments=moments, calm=lambda t: .25)


def bite(rig, name="bite", T=.90):
    """Down and back, the mouth wide, and forward out of the hind legs: the jaws clap shut at .40; a shake, and home."""
    s = rig.animal["stand"]["feet"]
    feet = {"rf": steps([(0, 0, s["rf"], 0), (.16, .36, s["rf"] + .42, 0), (.56, .78, s["rf"], 0)], .12)}
    table = dict(z=[(0, 0), (.18, -.16), (.38, .36), (.48, .38), (T, 0)], y=[(0, 0), (.17, -.10), (.38, -.04), (.5, -.07), (T, 0)], pitch=[(0, 0), (.17, .3), (.38, -1.5), (T, 0)], chest=[(0, 0), (.17, 8), (.38, -5), (.55, 1), (T, 0)], loin=[(0, 0), (.18, 5), (.38, -5), (T, 0)],
                 neck=[(0, 0), (.18, 17), (.36, -4), (.44, -7), (.60, 6), (T, 0)], head=[(0, 0), (.18, 13), (.34, 10), (.41, -7), (.58, 2), (T, 0)], jaw=[(0, 0), (.20, 20), (.33, 34), (.40, 0), (.45, 2), (.52, 0), (T, 0)],
                 neck_yaw=[(0, 0), (.40, 0), (.50, 9), (.60, -8), (.72, 3), (T, 0)], head_roll=[(0, 0), (.40, 0), (.50, -9), (.60, 8), (.74, 0), (T, 0)], tail=[(0, 0), (.12, 9), (.20, 9), (.42, 9), (.65, 1), (T, 0)], tail_yaw=[(0, 0), (.2, 10), (.45, -12), (T, 0)])
    return standing_act(rig, name, T, table, feet, moments=[dict(kind="grunt", at=.20, strength=.6), dict(kind="hit", at=.40, strength=1.0)], steps_=[("rf", .36, .8)], soft=.015)


def tail(rig, name="tail", T=1.10):
    """It sets its right hind foot in under itself while it winds up to its right, the left one holds; then the hips throw the thick part of the tail round from right to left, low: that hits at .42. The tip whips through
    after it, and comes back later and softly."""
    s = rig.animal["stand"]["feet"]
    feet = aside(rig, {"rh": steps([(0, 0, s["rh"], 0), (.03, .17, s["rh"] - .10, -.36), (.86, 1.02, s["rh"], 0)], .09), "lh": steps([(0, 0, s["lh"], 0)], .09)})
    way = lambda a, b, c_, d: [(0, 0), (.18, a), (.23, a * .97), (.44, b), (.56, b * .94), (.84, c_), (T, d)]
    table = dict(loin_yaw=way(12, -23, -6, 0), yaw=way(6, -13, -4, 0), chest_yaw=way(-7, 12, 3, 0), neck_yaw=way(-8, 17, 6, 0), head_yaw=way(-4, 10, 3, 0), y=[(0, 0), (.21, -.07), (.40, -.04), (.60, -.06), (.85, -.01), (T, 0)], roll=way(-3, 5, 1, 0),
                 loin_roll=way(5, -8, -1, 0), x=[(0, 0), (.20, -.04), (.44, .06), (.7, .04), (T, 0)], tail=[(0, 0), (.20, 1), (.40, 7), (.62, 5), (.85, 2), (T, 0)], jaw=[(0, 0), (.3, 7), (.5, 0), (T, 0)])
    names = [f"tail_{i:03d}" for i in range(1, 17)]
    share = np.linspace(1.6, .6, 16) / np.linspace(1.6, .6, 16).sum()
    # the hips lead, then the root, each link later: the whip is drawn here, no spring makes it
    lash = [Curve([(0, 0), (.18 + .08 * f, 78 + 30 * f), (.25 + .10 * f, 78 + 30 * f), (.50 + .17 * f, -118 + 20 * f), (.62 + .19 * f, -100 + 32 * f), (.90 + .10 * f, -20 + 12 * f), (T, 0)], .012) for f in np.linspace(0, 1, 16)]

    def whips(t, b):
        b.turns = {n: float(q * c(t)) * 1.0 for n, q, c in zip(names, share, lash)}
    c = act_clip(rig, name, Act(rig, T, keys(rig, table), home(rig) | {k: {**home(rig)[k], **f} for k, f in feet.items()}, lambda t, b: (add(b, rig.animal["stand"]["body"]), whips(t, b)), soft=.015, clear=True), False, Style(held=("tail",)),
                 moments=[dict(kind="grunt", at=.22, strength=.6), dict(kind="whoosh", at=.34, strength=.9), dict(kind="hit", at=.42, strength=1.0)], steps=[("rh", .17, .6), ("rh", 1.02, .4)])
    return c


# ------------------------------------------------------------------------------------------------------------------- on the cooled stone
# where the feet lie, {leg: (metres ahead of its place in the stand, metres out, degrees turned out)}: belly down, elbows bent out, one hand slack beside it and one hind leg left behind; up on both arms; stretched out ahead
CURLED = {"lf": (.10, .02, 0), "rf": (-.66, .16, 110), "lh": (.16, .06, 0), "rh": (-.40, .10, 25)}
PROPPED = {**CURLED, "rf": (.12, .02, 0)}
STRETCHED = {**CURLED, "lf": (.44, -.10, -10), "rf": (.38, -.10, -10)}
SUNK = {"lf": -58, "rf": -14, "lh": -52, "rh": -46}                  # degrees its elbows and knees sink outward as it rests
UP = {"lf": -12, "rf": -12, "lh": -52, "rh": -46}
REST = dict(y=-.318, chest=-3.0, neck=-13.0, head=11.0, tail=4.0, tail_yaw=-84.0, loin_yaw=-15.0, chest_yaw=11.0, neck_yaw=14.0, head_yaw=6.0)                  # curled to its left, the chin on the stone
WATCH = dict(y=-.250, chest=19.0, loin=-4.0, neck=17.0, head=-13.0, tail=4.0, tail_yaw=-46.0, loin_yaw=-9.0, chest_yaw=6.0)                                       # the chest up on its arms, the head high and level
FLAT = dict(y=-.322, roll=5.0, chest=-3.0, neck=-14.0, head=12.0, tail=4.0, tail_yaw=-8.0, loin_yaw=-2.0)                                                         # long and straight, its left shoulder a little lower


class Still:
    """The way of an entity that stays where it is (tail_on)."""

    def at(self, t):
        return np.eye(4)


def floor(p, wide):
    out = np.zeros_like(p)
    out[..., 1] = np.maximum(wide - p[..., 1], 0)
    return out


def on_stone(rig, name, T, poses, feet, folds, loop=False, table=None, extra=None, moments=()):
    """poses: [(second, {field: value})], how it lies then. feet: {leg: [(from, until, (ahead, out, turned))]}: the first where it lies as the clip begins, every other a step there. folds: {leg: [(t, degrees its elbow has sunk outward)]}."""
    fields = sorted({k for _, q in poses for k in q})
    way = {k: [(t, q.get(k, 0.0)) for t, q in poses] for k in fields}
    for k, v in (table or {}).items():
        way[k] = v
    live, stand, f, lands = lying(rig, .35, 97), rig.animal["stand"]["feet"], home(rig), []
    for k, rows in feet.items():
        side = rig.legs[k].side
        f[k] = {**f[k], **aside(rig, {k: steps([(a, b, stand[k] + q[0], q[1]) for a, b, q in rows], .08, 8)})[k]}
        turned = [(0, rows[0][2][2])]
        for a, b, q in rows[1:]:
            turned += [(a, turned[-1][1]), (b, q[2])]
            lands.append((k, b, .4))
        f[k]["yaw"] = [(t, x * side) for t, x in turned]

    def lives(t, b):
        live(t, b)
        if extra:
            extra(t, b)
    c = act_clip(rig, name, Folds(rig, T, keys(rig, way), f, lives, soft=.03, clear=True, folds=folds), loop, Style(held=("tail",)), moments=list(moments), steps=lands)
    return tail_on(rig, c, Still(), floor)


class Folds(Act):
    """An act in which elbows and knees sink outward while the soles stay flat: the leg turns about the line from its root to its foot. folds: {leg: [(t, degrees)]}."""

    def __init__(self, *a, folds=(), **kw):
        super().__init__(*a, **kw)
        self.folds = {k: Curve(v, .03) for k, v in dict(folds).items()}

    def pose(self, t):
        rig, b = self.rig, self.body(t)
        out, fr = B.pose_trunk(rig, b)
        info = {}
        for k, leg in rig.legs.items():
            h = self.channel(k, t)
            S, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            info[k] = leg.keyed(out, fr[leg.carries], S, n, h, self.heel, self.clear)
            if k in self.folds:
                foot = out[leg.parts[-1][0]]
                F = foot[:3, :3] @ leg.F + foot[:3, 3]
                pts, R, *_ = leg.solve(S, F, n, [h["r"] * x for x in leg.bends])
                Q = spin((F - S) / np.linalg.norm(F - S), self.folds[k](t) * leg.side * (1 if leg.fore else -1))
                leg.place(out, [S + Q @ (p - S) for p in pts], [Q @ M for M in R], F, foot[:3, :3])
        B.settle(rig, out, b.breath)
        return out, fr, info


def lies(where):
    return {k: [(0, 0, q)] for k, q in where.items()}


def goes(a, b, when):
    """From where the feet lie to where they lie then; when: {leg: (from, until)} of those that step."""
    return {k: [(0, 0, a[k])] + ([(*when[k], b[k])] if k in when else []) for k in a}


def cool_in(rig, name="cool_in", T=1.60):
    stands = rig.animal["stand"]["body"]
    mid = {**{k: .35 * v for k, v in REST.items()}, "neck": -4.0, "y": -.11}
    return on_stone(rig, name, T, [(0, stands), (.55, mid), (1.15, {**REST, "y": -.330}), (T, REST)], goes({k: (0, 0, 0) for k in CURLED}, CURLED, {"lf": (.08, .32), "rh": (.22, .50), "lh": (.52, .76), "rf": (.70, 1.02)}), {k: [(0, 0), (.45, 0), (1.15, v), (T, v)] for k, v in SUNK.items()},
                    table=dict(roll=[(0, 0), (.45, 3), (.85, -2.5), (1.2, .6), (T, 0)], loin_roll=[(0, 0), (.55, -4), (.95, 3), (T, 0)]), moments=[dict(kind="bodyfall", at=1.15, strength=.5), dict(kind="hiss", at=.30, strength=.5), dict(kind="exhale", at=1.3, strength=.6)])


def cool_rest(rig, name="cool_rest", T=6.0):
    def rests(t, b):                                           # long breaths; the tip of the tail once; it swallows
        b.breath += 1.3 * math.sin(TAU * 2 * t / T)
        b.chest += .5 * math.sin(TAU * 2 * t / T - .4)
        b.throat += 7.0 * bump(t, 4.85, 5.05, 5.12, 5.4)
        b.y += .005 * math.sin(TAU * 2 * t / T)
        tip = 5.0 * math.exp(-.5 * ((t - 3.7) / .28) ** 2) - 3.0 * math.exp(-.5 * ((t - 4.5) / .33) ** 2)
        b.turns = {f"tail_{i:03d}": tip for i in range(10, 17)}
        b.head_yaw += 4.0 * math.exp(-.5 * ((t - 2.2) / .5) ** 2)
    return on_stone(rig, name, T, [(0, REST), (T, REST)], lies(CURLED), {k: [(0, v)] for k, v in SUNK.items()}, loop=True, extra=rests, moments=[dict(kind="exhale", at=2.1, strength=.3), dict(kind="exhale", at=5.1, strength=.3)])


def cool_watch(rig, name="cool_watch", T=5.0):
    """Up on its arms, its head at whoever comes near: it tilts it to the one side, then to the other."""
    def looks(t, b):
        q = TAU * t / T
        b.head_roll += 11 * math.tanh(2 * math.sin(q))
        b.head_yaw += 7 * math.sin(q + .5)
        b.neck_yaw += 6 * math.sin(q)
        b.neck += 1.6 * math.sin(2 * q)
        b.breath += .8 * math.sin(2 * q)
    return on_stone(rig, name, T, [(0, WATCH), (T, WATCH)], lies(PROPPED), {k: [(0, v)] for k, v in UP.items()}, loop=True, extra=looks, moments=[dict(kind="exhale", at=2.4, strength=.3)])


def cool_flare(rig, name="cool_flare", T=1.30):
    """Too much or too soon: it rears its head, hisses with its mouth open, its back swells, and it settles again."""
    up = {**WATCH, "neck": 25.0, "chest": 23.0, "head": -4.0, "y": -.215}
    return on_stone(rig, name, T, [(0, WATCH), (.22, up), (.80, {**up, "neck": 21.0}), (T, REST)], goes(PROPPED, CURLED, {"rf": (.86, 1.16)}), {k: [(0, UP[k]), (.80, UP[k]), (1.22, v), (T, v)] for k, v in SUNK.items()},
                    table=dict(jaw=[(0, 0), (.24, 27), (.70, 22), (.95, 0), (T, 0)], throat=[(0, 0), (.24, 9), (.8, 5), (T, 0)], z=[(0, 0), (.20, -.05), (.34, .06), (.8, .03), (T, 0)]),
                    extra=lambda t, b: setattr(b, "head_yaw", b.head_yaw + 2.2 * math.sin(TAU * 7 * t) * bump(t, .2, .3, .7, .9)), moments=[dict(kind="hiss", at=.25, strength=1.0)])


def cool_low(rig, name="cool_low", T=1.20):
    """Quiet: it slides its arms out ahead, lets its air out and lies down long and flat, chin on the stone, for somebody to climb on."""
    return on_stone(rig, name, T, [(0, WATCH), (.50, {**WATCH, "chest": 6.0, "neck": 2.0, "head": -2.0, "y": -.290, "tail_yaw": -26.0}), (.95, FLAT), (T, FLAT)], goes(PROPPED, STRETCHED, {"rf": (.10, .42), "lf": (.34, .68)}), {k: [(0, UP[k]), (.40, UP[k]), (.95, v), (T, v)] for k, v in {**SUNK, "lf": -38, "rf": -38}.items()},
                    table=dict(breath=[(0, 0), (.3, .8), (1.0, -.9), (T, -.8)]), moments=[dict(kind="exhale", at=.35, strength=.8)])


def death(rig, name="death", T=3.0):
    """Its head comes up once, then the front legs give way outward, the hind legs after them; it lies long on its belly, a little to one side, and the head and the tail sink last."""
    stands, down = rig.animal["stand"]["body"], dict(FLAT, y=-.330, roll=8.0, neck=-15.0, head=13.0, neck_yaw=10.0, head_yaw=5.0, tail_yaw=-26.0, loin_yaw=-7.0, jaw=6.0)
    fall = {**stands, "y": -.20, "chest": -9.0, "neck": 6.0, "head": -4.0, "roll": -3.0, "tail": 9.0, "jaw": 9.0}
    lands = {"lf": (.24, -.04, 10), "rf": (-.10, .20, 70), "lh": (.02, .10, 20), "rh": (-.24, .12, 35)}
    return on_stone(rig, name, T, [(0, stands), (.22, {**stands, "y": .02, "chest": 5.0, "neck": 13.0, "head": 8.0, "jaw": 11.0, "tail": 8.0}), (.62, fall), (1.02, {**down, "y": -.338, "neck": 1.0, "head": 2.0, "tail": 10.0}), (1.50, {**down, "neck": -14.0}), (1.95, down), (T, down)],
                    goes({k: (0, 0, 0) for k in CURLED}, lands, {"rf": (.34, .66), "lf": (.50, .84), "rh": (.66, .98), "lh": (.80, 1.08)}), {k: [(0, 0), (.30, 0), (1.05, v), (T, v)] for k, v in {"lf": -44, "rf": -30, "lh": -54, "rh": -50}.items()},
                    table=dict(breath=[(0, 0), (.2, .9), (1.0, -.2), (1.7, .5), (2.5, -.9), (T, -1.0)]), moments=[dict(kind="grunt", at=.05, strength=.9), dict(kind="bodyfall", at=1.02, strength=1.0), dict(kind="headfall", at=1.50, strength=.5), dict(kind="exhale", at=2.3, strength=.8)])


def clips(rig):
    own = {n: (lambda n=n: climb(rig, n)) for n in ("climb", "climb_fast", "scurry")}
    own |= {f"climb_{w}": (lambda w=w, s=s: climb_round(rig, f"climb_{w}", s)) for w, s in kit_clips.SIDES}
    own |= {f"climb_turn_{w}": (lambda w=w, s=s: climb_round(rig, f"climb_turn_{w}", s, True)) for w, s in kit_clips.SIDES}
    own |= {n: (lambda f=f: f(rig)) for n, f in {"climb_idle": climb_idle, "climb_slip": climb_slip, "climb_in": climb_in, "climb_over": climb_over, "climb_in_air": climb_in_air, "climb_off": climb_off, "trail": trail, "bite": bite, "tail": tail,
                                                        "cool_in": cool_in, "cool_rest": cool_rest, "cool_watch": cool_watch, "cool_flare": cool_flare, "cool_low": cool_low, "death": death}.items()}
    hiss = [dict(kind="hiss", at=.30, strength=.8)]
    own |= {"shield_in": lambda: shield(rig, "shield_in", .5, [(0, 0), (.34, 1.06), (.5, 1)], moments=hiss), "shield": lambda: shield(rig, "shield", 2.0, [(0, 1), (2, 1)], True), "shield_out": lambda: shield(rig, "shield_out", .5, [(0, 1), (.42, -.03), (.5, 0)], unwinds=True),
            "updraft_in": lambda: updraft(rig, "updraft_in", .7, [(0, 0), (.5, 1.04), (.7, 1)], moments=hiss), "updraft": lambda: updraft(rig, "updraft", 2.4, [(0, 1), (2.4, 1)], True), "updraft_out": lambda: updraft(rig, "updraft_out", .7, [(0, 1), (.55, -.02), (.7, 0)])}
    own |= {"idle": lambda: idle(rig), "idle_look": lambda: idle_look(rig), "land": lambda: land(rig), "jump": lambda: jump(rig)}
    own["still"] = lambda: standing.held(rig, "still")
    own["climb_back"] = lambda: climb_back(rig)
    own |= {f"bend_{part}_{to}": (lambda part=part, way=way: bend(rig, part, way)) for part in BENDS for way, to in ((-1, "left" if part.endswith("side") else "down"), (1, "right" if part.endswith("side") else "up"))}
    own |= {f"tail_calm{w}_{i}": (lambda n=n, far=far: calmed(rig, n, far)) for n, w in (("climb", ""), ("climb_fast", "_fast")) for i, far in enumerate((None, *CALMS))}
    own |= {f"tail_in{end}": (lambda lean=lean: leaning_in(rig, lean)) for end, lean in LEANS.items()}
    return own
