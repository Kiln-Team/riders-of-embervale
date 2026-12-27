# SPDX-License-Identifier: MIT
"""The great leap out of the run. Three things, and all of them keep the stride she is in:

  gather_walk, ...    she sinks, the back rounds, the head goes down and forward and holds still, while the legs run on in their own stride. "gather_" before the name of every clip a gait has, with its speeds, turns and slopes: as many
                      pictures, the same first one and the same footfalls. So a graph can go over from one into the other at any moment, and the paws stay where they are. (One crouch laid over every gait would be fewer clips, but the
                      knees can't follow the stride then: a bone of the leg is 16 cm too long or too short at worst; one for each gait, over its other speeds, turns and slopes, still up to 12.)
  leap_spring_run*    she leaves the ground out of that stride: nothing slides, for a paw on the ground stays there until it lifts, and only the legs in the air are quicker than they were. Each begins in another moment of the stride,
  leap_spring_trot*   already loaded, and ends as `leap_spring` does, in the first picture of `leap_fly`.
  leap_land_run*      out of `leap_fly` down onto one fore paw, the nose dives, and she runs on: the strides of `land_run`, of the same length, and into the gait at the same moment.

  python3 art/fox/charge.py          says in numbers how clean the low gaits and the leaps are, and when in which gait each leap begins"""
import functools
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

_q = importlib.util.spec_from_file_location("fox_moves", Path(__file__).with_name("clips.py"))          # by its place: other animals have a clips.py too
C = importlib.util.module_from_spec(_q)
_q.loader.exec_module(C)
L = C.L
from kit import body as B, clips as kit_clips, follow, gait as gaits, hills, leaping, turning  # noqa: E402
from kit.act import Act  # noqa: E402
from kit.clip import Clip, act_clip, gait_clip  # noqa: E402
from kit.gait import FPS  # noqa: E402
from kit.limb import CLOSED  # noqa: E402
from kit.space import at, bump, mat, quat, slerp, smooth, unit  # noqa: E402

GAITS = "walk", "trot", "canter", "gallop"

# ------------------------------------------------------------------------------------------------------------------- loaded, and running on
# how much of the gait's own swing stays, and what comes on top: metres, degrees. The faster, the less deep: at the gallop the legs reach far as it is
KEEPS = dict(chest=.80, loin=.85, neck=.45, neck_yaw=.5, head_yaw=.5, tail_yaw=.6, tail_curl_yaw=.6, tail=.5)
LOW = {"walk": dict(y=-.170, pitch=-3.0, loin=9, chest=-4, neck=-20, tail=8, tail_curl=-10, ear_l=13, ear_r=13), "trot": dict(y=-.140, pitch=-3.0, loin=8, chest=-4, neck=-19, tail=9, tail_curl=-8, ear_l=9, ear_r=9),
       "canter": dict(y=-.130, pitch=-2.5, loin=7, chest=-4, neck=-17, tail=13, tail_curl=-4, ear_l=6, ear_r=6), "gallop": dict(y=-.110, pitch=-2.0, loin=6, chest=-3, neck=-14, tail=12, tail_curl=-4, ear_l=3, ear_r=3)}
AIM = -4.0                                                                                       # degrees the nose points lower than in the gait: at the place where she wants to come down
CALM = .35                                                                                       # and of its nodding so much stays: the eyes are on it


def lowers(b, name, w=1.0):
    """Sinks a trunk that runs in this gait. w: how much of it."""
    nose = b.pitch + b.chest + b.neck + b.head                                                   # where the nose points, all in all
    was = dict(vars(b))
    for f, x in KEEPS.items():
        setattr(b, f, getattr(b, f) * x)
    for f, x in LOW[name].items():
        setattr(b, f, getattr(b, f) + x)
    b.head = nose * CALM + AIM - (b.pitch + b.chest + b.neck)
    if w < 1:
        for f in b.FIELDS:
            setattr(b, f, was[f] * (1 - w) + getattr(b, f) * w)
    return b


def mixes(b, s, w):
    """The settings b on their way to s."""
    for f in b.FIELDS:
        setattr(b, f, getattr(b, f) * (1 - w) + getattr(s, f) * w)
    return b


def runs(rig, name, w=1.0, g=None, called=None):
    """The clip of a gait, sunk by w. g: another speed of it, a turn, a slope."""
    over = kit_clips.alive(rig, 100 * (list(rig.animal["gaits"]).index(name) + 1))

    def extra(t, ph, b, T):
        over(t, ph, b, T)
        if w:
            lowers(b, name, w)
    return gait_clip(rig, called or f"gather_{name}", g or gaits.gait(rig, name), kit_clips.STRIDES, follow.Style(), extra, start=gaits.starts(rig, name))


# ------------------------------------------------------------------------------------------------------------------- off the ground, out of the stride
# at: the moment of the stride it begins in, 0: as the right hind paw lands (trot: left fore and right hind). leaves: the picture in which she leaves the ground. legs: a leg that has to come sooner: [(picture, its own moment in the
# stride), ...], from the last one on as fast as the ground goes by. back: the leg whose time the back keeps. lifts: the picture from which a leg goes over into the leap; a hind leg does as she leaves, if nothing is said.
PUSHED = .09                      # seconds into `springing` at which the hind legs are straight: out of the run they are that as they leave the ground, she doesn't gather once more in the air
OFF = {
    # both hind paws push, as in every stride of a gallop: this time all the way
    "leap_spring_run": dict(gait="gallop", at=.15, leaves=4, lifts=dict(lf=0, rf=0, rh=1)),
    # the fore paws are on the ground and throw the front end up, the hind paws are pulled in under it and push
    "leap_spring_run_2": dict(gait="gallop", at=.55, leaves=12, legs=dict(rh=[(0, .55), (7, 1.0)], lh=[(0, .55), (9, 1.1)]), back="rh", lifts=dict(rf=4, lf=8)),
    # all four in the air, gathered under her: the hind paws come down and push
    "leap_spring_run_3": dict(gait="gallop", at=.90, leaves=9, lifts=dict(lf=1, rf=1)),
    # a trot: the hind paw in the air comes down beside the other one
    "leap_spring_trot": dict(gait="trot", at=.05, leaves=10, legs=dict(lh=[(0, .05), (6, .5)]), lifts=dict(rf=1, lf=7)),
    "leap_spring_trot_2": dict(gait="trot", at=.55, leaves=10, legs=dict(rh=[(0, .55), (6, 1.0)]), lifts=dict(lf=1, rf=7)),
}


def on_trunk(rig, act, times, b):
    """The pose of an act on this trunk instead of its own; times: the moment of the act each leg is in. -> (pose, facts, the frames of the trunk)"""
    out, fr = B.pose_trunk(rig, b)
    info = {}
    for k, leg in rig.legs.items():
        h = act.channel(k, times[k])
        S, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
        info[k] = leg.keyed(out, fr[leg.carries], S, n, h, act.heel, act.clear)
    return out, info, fr


def bent(leg, f):
    """How far each inner joint of a leg is turned against its rest, degrees."""
    out = []
    for a, b in zip(leg.parts[:-1], leg.parts[1:-1]):
        M = f[a[0]][:3, :3].T @ f[b[0]][:3, :3]
        out.append(math.degrees(math.atan2(np.array([M[2, 1] - M[1, 2], M[0, 2] - M[2, 0], M[1, 0] - M[0, 1]]) @ leg.axis / 2, (np.trace(M) - 1) / 2)))
    return out


def legs_to(rig, out, fr, k, F, foot, bends, load, ground=True):
    """Puts the leg k with its end at F, the paw turned by `foot`, its joints bent about like `bends`: as much more or less as it takes to get there. It doesn't go into the ground, if there is one."""
    leg = rig.legs[k]
    S, n, c = at(out[leg.shoulder or leg.parts[0][0]], leg.S), fr[leg.carries][:3, :3] @ np.array([1.0, 0, 0]), np.array(leg.shares, float)
    folded = min(max(float(np.array(bends) @ c / (c @ c)), leg.straight), leg.tight)              # what of it is the leg's own way of folding, and what every joint does besides
    bends = np.array(bends) - folded * c
    for _ in range(5):
        v = F - S
        far = float(np.linalg.norm(v))
        if far > leg.reach * .985:
            F = S + v * (leg.reach * .985 / far)
        pts, R, ang, d, s = leg.solve(S, F, n, bends)
        low = pts[-1][1] + min((foot @ (q - leg.F))[1] for q in (leg.T, leg.H))
        if low > -1e-4 or not ground:
            break
        F = F - np.array([0, low, 0])
    leg.place(out, pts, R, pts[-1], foot)
    leg.spread(out, load)
    return dict(down=False, stretch=d, ang=ang, bend=s, load=load)


def as_in(rig, out, fr, info, k, other, facts, u, ground=True):
    """The leg k of `out`, u of the way to how another picture on the same trunk has it: its end swings about the hip, and the joints between follow."""
    leg = rig.legs[k]
    if u <= 0:
        return
    if u >= 1:
        for j in dict.fromkeys([j for p in leg.parts for j in p] + [t[0] for t in leg.toes] + ([leg.shoulder] if leg.shoulder else [])):
            out[j] = other[j]
        info[k] = facts[k]
        return
    a, b, first, end = out, other, leg.parts[0][0], leg.parts[-1][0]
    Sa, Sb, Fa, Fb = at(a[first], leg.S), at(b[first], leg.S), at(a[end], leg.F), at(b[end], leg.F)
    foot, bends = mat(slerp(quat(a[end][:3, :3]), quat(b[end][:3, :3]), u)), [x * (1 - u) + y * u for x, y in zip(bent(leg, a), bent(leg, b))]
    if leg.shoulder:
        out[leg.shoulder] = follow.blend_moves(a[leg.shoulder], b[leg.shoulder], u)
    va, vb = Fa - Sa, Fb - Sb
    la, lb = np.linalg.norm(va), np.linalg.norm(vb)
    way = unit(va / la * (1 - u) + vb / lb * u) * (la * (1 - u) + lb * u)
    S = at(out[leg.shoulder or first], leg.S)
    info[k] = legs_to(rig, out, fr, k, S + way, foot, bends, info[k].get("load", CLOSED) * (1 - u) + facts[k].get("load", CLOSED) * u, ground)


def moment(keys, t, T):
    """The moment of the stride a leg is in, t seconds into the clip."""
    keys = [(p / FPS, x) for p, x in keys]
    return float(np.interp(t, *zip(*keys))) if t < keys[-1][0] else keys[-1][1] + (t - keys[-1][0]) / T


def own_moments(rig, q):
    return {k: q.get("legs", {}).get(k, [(0, q["at"])]) for k in rig.legs}


def leaps_off(rig, name):
    q, act = OFF[name], C.springing(rig)
    low, leaves, own = q["gait"], q["leaves"] / FPS, own_moments(rig, q)
    g = gaits.gait(rig, low)
    frames, info = [], []
    for i in range(q["leaves"] + round(act.seconds * FPS) + 1):
        t = i / FPS
        after, ph = max(t - leaves, 0.0), {k: moment(own[k], t, g.T) for k in rig.legs}
        b = lowers(g.trunk((ph[q["back"]] if "back" in q else q["at"] + t / g.T) % 1.0), low)
        mixes(b, act.body(after), smooth(t, max(leaves - .10, 0), leaves + .03))
        out, got, fr = on_trunk(rig, act, {k: after if leg.fore else max(after, PUSHED) for k, leg in rig.legs.items()}, b)
        for k, leg in rig.legs.items():                                                          # until it lifts each leg is that of the gait, on this same back
            a, e = (q["lifts"][k], min(q["lifts"][k] + (8 if leg.fore else 6), q["leaves"] + 3)) if k in q["lifts"] else (q["leaves"], q["leaves"] + 5)
            u = 1 - smooth(t, a / FPS, e / FPS)
            if u > 0:
                pose, _, facts = g.pose(ph[k] % 1.0, b)
                as_in(rig, out, fr, got, k, pose, facts, u, t < leaves)
        B.settle(rig, out, b.breath)
        frames.append(out)
        info.append(got)
    before = [g.pose(p, lowers(g.trunk(p), low))[0] for p in ((q["at"] - i / FPS / g.T) % 1.0 for i in range(round(leaping.COMES * FPS), 0, -1))]          # so the tail comes along out of the run
    frames = leaping.follows(rig, before, frames, follow.run, g.wind)
    steps = []
    for k, f in g.feet.items():                                                                  # the paws that still come down before she is off
        for i in range(1, q["leaves"]):
            a, c = moment(own[k], (i - 1) / FPS, g.T), moment(own[k], i / FPS, g.T)
            if math.floor(a - f.on + 1e-6) < math.floor(c - f.on + 1e-6) and i <= q["lifts"].get(k, 99):
                steps.append(dict(foot=k, at=round(i / FPS, 4), strength=.8, pos=g.ground(k, 0.0)))
    return Clip(name, frames, False, info, steps=sorted(steps, key=lambda s: s["at"]), moments=[dict(kind="takeoff", at=round(leaves, 4), strength=1.0), dict(kind="exhale", at=round(leaves + .06, 4), strength=.7)])


# ------------------------------------------------------------------------------------------------------------------- down again, and on
LANDS = {"leap_land_run": ("canter", ""), "leap_land_run_slow": ("canter", "_slow"), "leap_land_run_fast": ("gallop", "")}          # as `land_run`, `land_run_slow` and `land_run_fast`
SECOND, REACHES, LATEST = .05, .12, .62                                                           # seconds until the second fore paw is down, metres it reaches further ahead than it hangs, and of its stance so much may be over by then
FALLS = dict(y=-.15, pitch=-2, loin=7, neck=-10, tail=6)                                         # the front end takes the fall


def lands_on(rig, name):
    """She comes down nose first, as `leap_fly` has her: one fore paw takes it, then the other, the jaws snap at what is under them; the hind legs swing through beneath her, and she is in her stride before they land."""
    of, way = LANDS[name]
    g = gaits.speeds(rig, of)[rig.animal["gaits"][of]["clip"] + way]
    _, start = leaping.air(rig, g)
    strides = math.ceil(leaping.CAUGHT / g.T) + 1
    hang = Act(rig, 1.0, {k: [(0, v)] for k, v in C.DOWN.items()} | {"y": [(0, C.hangs(rig))]}, L._hung(rig, C.HANG_FORE, C.HANG_HIND))
    falls = on_trunk(rig, hang, dict.fromkeys(rig.legs, 0), hang.body(0))[0]
    own, touches = {}, {}
    for n, (lands, k) in enumerate(sorted((((f.on - start) % 1.0) * g.T, k) for k, f in g.feet.items() if rig.legs[k].fore)):          # a fore paw comes down where it hangs and not as far ahead as in the run: so it stands a shorter time,
        f, on = g.feet[k], n * SECOND                                                             # lifts sooner and has longer for its next step
        z, ahead = at(falls[rig.legs[k].parts[-1][0]], rig.legs[k].T)[2] + n * REACHES, g.ground(k, 0.0)[2]
        u = min(max((ahead - z) / (g.v * f.duty * g.T), 0.0), LATEST)
        own[k], touches[k] = [(on - .1, f.on + u * f.duty - .1 / g.T), (on, f.on + u * f.duty), (on + (1 - u) * f.duty * g.T, f.on + f.duty), (lands + g.T, f.on + 1.0)], on
    frames, info = [], []
    for i in range(round(g.T * FPS) * strides + 1):
        t = i / FPS
        ph = (start + t / g.T) % 1.0
        b = mixes(g.trunk(ph), hang.body(0), 1 - smooth(t, .02, .36))
        leaping.add(b, FALLS, bump(t, 0, .11, .15, .48))
        b.jaw += 15 * bump(t, .0, .05, .08, .16)
        out, _, got = g.pose(ph, b)
        other, facts, fr = on_trunk(rig, hang, dict.fromkeys(rig.legs, 0), b)
        for k, f in g.feet.items():
            leg = rig.legs[k]
            if k not in own:                                                                      # a hind leg is that of the run before its paw is on the ground
                as_in(rig, out, fr, got, k, other, facts, 1 - smooth(t, 0, min(((f.on - start) % 1.0) * g.T - .02, .28)))
                continue
            if t < own[k][-1][0]:
                m = float(np.interp(t, *zip(*own[k]))) % 1.0
                pose, _, its = g.pose(m, b)
                as_in(rig, out, fr, got, k, pose, its, 1)
            if not touches[k]:                                                                    # it is on the ground from the first picture on: the place is right, only the joints and the paw come over
                u, end = 1 - smooth(t, 0, .06), leg.parts[-1][0]
                if u > 0:
                    foot, was = mat(slerp(quat(out[end][:3, :3]), quat(other[end][:3, :3]), u)), got[k]
                    got[k] = legs_to(rig, out, fr, k, at(out[end], leg.T) + foot @ (leg.F - leg.T), foot, [x * (1 - u) + y * u for x, y in zip(bent(leg, out), bent(leg, other))], was.get("load", CLOSED)) | {"down": was["down"]}
            else:
                as_in(rig, out, fr, got, k, other, facts, 1 - smooth(t, 0, touches[k]))
        frames.append(out)
        info.append(got)
    before = [dict(on_trunk(rig, hang, dict.fromkeys(rig.legs, 0), hang.body(0))[0]) for _ in range(round(leaping.COMES * FPS))]
    frames = leaping.follows(rig, before, frames, follow.run, g.wind)
    steps = sorted((dict(foot=k, at=round(touches[k] if k in touches and not i else ((f.on - start) % 1.0 + i) * g.T, 4), strength=1.0 if rig.legs[k].fore else .8, pos=g.ground(k, 0.0)) for k, f in g.feet.items() for i in range(strides)), key=lambda s: s["at"])
    c = Clip(name, frames, False, info, (0, g.v, g.turn), g.T, steps, [dict(kind="landing", at=0.0, strength=.8), dict(kind="exhale", at=.12, strength=.8)], gait=g)
    c.start = start
    return c


# ------------------------------------------------------------------------------------------------------------------- down again, and to a stand
STOPS = .10, .80                                                                                 # seconds she keeps her pace, and until she stands, evenly slower between the two
PACES = {"leap_land_stop_slow": 4.0, "leap_land_stop_fast": 8.5}                                 # metres a second she comes down with


def goes(t, pace):
    """Metres her place has gone t seconds after the first paw is down."""
    u = min(max(t - STOPS[0], 0.0), STOPS[1] - STOPS[0])
    return pace * (min(t, STOPS[0]) + u - u * u / 2 / (STOPS[1] - STOPS[0]))


def treads(leg, way, spans, T, high, first):
    """A foot over ground the body goes over: spans [(down, up, where in the world, from where it stands at rest), ...], in between it swings. first: where it comes from, (z, y)."""
    out = {"z": [], "y": [], "pitch": []}
    for i in range(round(T * FPS) + 1):
        t = i / FPS
        on = next((q for q in spans if q[0] - 1e-9 <= t <= q[1] + 1e-9), None)
        if on:
            z, y, p = on[2] - way(t), 0.0, 0.0
        else:
            a, b = max((q for q in spans if q[1] < t), default=None), min(q for q in spans if q[0] > t)
            t0, z0 = (a[1], a[2] - way(a[1])) if a else (0.0, first[0])
            u = (t - t0) / (b[0] - t0)
            z = z0 + (b[2] - way(b[0]) - z0) * smooth(u, 0, 1)
            y = high * math.sin(math.pi * u) ** 1.2 if a else first[1] * (1 - smooth(u, 0, 1))
            p = 34 * bump(u, 0, .28, .30, .85) - 8 * bump(u, .7, .92, .93, 1) if a else 20 * (1 - u)
        for k, x in (("z", z), ("y", y + max(0.0, -math.sin(math.radians(p))) * abs(leg.H[2] - leg.T[2])), ("pitch", p)):          # toes up: the heel is the lowest
            out[k].append((t, x))
    return out


def brakes(rig, name, T=1.3):
    """Nose first, and now she wants to stand: one fore paw and the other, the hind paws come through beneath her and brace, a short hop with stiff forelegs, and she sits back on her haunches as the last of the pace goes; the tail
    knows nothing of it and comes on over the back. Every paw that is down stays where it is while she goes on over it. Both clips have the same times, so that mixed by pace no paw slides either."""
    pace, home, k = PACES[name], rig.animal["stand"]["feet"], PACES[name] / max(PACES.values())
    way, stands, y = functools.partial(goes, pace=pace), L.stood(rig), C.hangs(rig)
    end = way(T)
    P = Act(rig, 1, {a: [(0, v)] for a, v in C.DOWN.items()} | {"y": [(0, y)]}, L._hung(rig, C.HANG_FORE, C.HANG_HIND)).pose(0)[0]
    hung = {q: at(P[leg.parts[-1][0]], leg.T) - leg.T for q, leg in rig.legs.items()}
    lead = lambda q, t, ahead: way(t) + home[q] + ahead  # noqa: E731
    spans = {"lf": [(0.0, .06, float(hung["lf"][2])), (.30, .50, lead("lf", .30, .16 + .30 * k)), (.64, T, end + home["lf"])],
             "rf": [(.03, .09, way(.03) + float(hung["rf"][2]) + .06 * k), (.35, .56, lead("rf", .35, .12 + .28 * k)), (.72, T, end + home["rf"])],
             "rh": [(.17, .34, lead("rh", .17, .22 + .32 * k)), (.50, T, end + home["rh"])], "lh": [(.205, .37, lead("lh", .205, .18 + .30 * k)), (.57, T, end + home["lh"])]}
    feet = {}
    for q, leg in rig.legs.items():
        on, i = spans[q][0][0], (C.FORE if leg.fore else C.HIND).index(q)
        feet[q] = treads(leg, way, spans[q], T, .06 + (.09 if leg.fore else .06) * k, (float(hung[q][2]), max(float(hung[q][1]), 0.0)) if leg.fore else (0, .1))
        feet[q] |= {"free": [(0, 0)] if on == 0 else [(0, 1), (on, 0)] if leg.fore else [(0, 1), (on - .05, .5), (on, 0)],
                    "load": [(0, .2 if on == 0 else 0), (on + .06, 1.4), (spans[q][0][1] + .02, .2), (spans[q][1][0], .2), (spans[q][1][0] + .07, 1.0), (T - .15, 0)]}
        if leg.fore and on:
            L.flown([leg], feet, [(0, dict(angle=C.HANG_FORE["angle"][i], long=C.HANG_FORE["long"][i], curl=6)), (on, dict(angle=C.HANG_FORE["angle"][i] - 3, long=.90, curl=0))])
        elif not leg.fore:
            L.flown([leg], feet, [(0, dict(angle=C.HANG_HIND["angle"][i], long=C.HANG_HIND["long"][i], curl=40)), (.09, dict(angle=-16, long=.66, curl=40)), (on, dict(angle=20, long=.70, curl=8))])
    h, sh, head, look, _ = L.shape.places(rig, rig.Trunk(**C.DOWN, y=y))
    first = dict(hip=h[1], shoulder=sh[1], loin=C.DOWN["loin"], chest=C.DOWN["chest"], head=head[1], look=look, z=0.0)
    rows = [(0, first), (.06, dict(hip=h[1] - .05, shoulder=sh[1] - .10, loin=21, chest=-23, head=head[1] - .14, look=look + 2, z=.04)), (.14, dict(hip=1.50, shoulder=1.10, loin=23, chest=-16, head=1.24, look=-28, z=.05)),
            (.24, dict(hip=1.28, shoulder=1.20, loin=27, chest=-8, head=1.44, look=-14, z=.01)), (.34, dict(hip=1.30, shoulder=1.31, loin=14, chest=-2, head=1.68, look=-7, z=-.02)), (.44, dict(hip=1.36, shoulder=1.20, loin=11, chest=-3, head=1.62, look=-5, z=-.03)),
            (.58, dict(hip=1.22, shoulder=1.24, loin=24, chest=-4, head=1.66, look=-2, z=-.06)), (.74, dict(hip=1.17, shoulder=1.34, loin=24, chest=-2, head=1.82, look=2, z=-.07)), (.96, stands | dict(hip=1.42, loin=6, z=-.02)), (T - .10, stands | dict(hip=stands["hip"] - .01)), (T, stands)]
    table = L.trunk(rig, rows, {"tail": [(0, C.DOWN["tail"]), (.12, 32), (.34, 34), (.58, 46), (.80, 30), (1.05, 8), (T, 2)], "tail_curl": [(0, 6), (.2, -6), (.6, 16), (T, 0)], "tail_yaw": [(0, 0), (.30, -9), (.56, 14), (.84, -10), (1.08, 4), (T, 0)],
                                "jaw": [(0, 0), (.04, 11), (.12, 12), (.22, 0)], "ear_l": [(0, 6), (.08, -12), (.5, 4), (T, 0)], "ear_r": [(0, 6), (.08, -12), (.5, 4), (T, 0)]})
    steps = sorted(((q, w[0], (1.0, .5 + .3 * k, .3)[j] * (1 if rig.legs[q].fore else .8)) for q, x in spans.items() for j, w in enumerate(x)), key=lambda z: z[1])
    c = act_clip(rig, name, Act(rig, T, table, feet, soft=.015, clear=True), False, follow.Style(), steps=steps, moments=[dict(kind="landing", at=0.0, strength=.8), dict(kind="exhale", at=.14, strength=.8)])
    c.way = way
    return c


def kinds(rig, n):
    """{clip: how the gait is made that it shows}: every clip of the gait `n`, as the kit has them (kit/clips.py)."""
    q, out = rig.animal["gaits"][n], {}
    speeds = functools.cache(functools.partial(gaits.speeds, rig, n))
    of = lambda c: speeds()[c]  # noqa: E731
    for c in [q["clip"], *(f"{q['clip']}_{w}" for w in q.get("also", {}))]:
        out[c] = functools.partial(of, c)
    for w in q.get("turns_at", [""]):
        c = f"{q['clip']}_{w}" if w else q["clip"]
        out |= {f"{c}_{side}": lambda c=c, s=s: turning.round_a_turn(of(c), n, s) for side, s in kit_clips.SIDES}
        out |= {f"{c}_{way}": lambda c=c, way=way: hills.on_a_hill(of(c), n, way) for way in hills.WAYS if way in rig.animal.get("hills", {})}
    return out


def clips(rig):
    out = {f"gather_{c}": lambda n=n, c=c, make=make: runs(rig, n, 1, make(), f"gather_{c}") for n in GAITS for c, make in kinds(rig, n).items()}
    return out | {n: functools.partial(leaps_off, rig, n) for n in OFF} | {n: functools.partial(lands_on, rig, n) for n in LANDS} | {n: functools.partial(brakes, rig, n) for n in PACES}


# ------------------------------------------------------------------------------------------------------------------- numbers for the code, and for me
def ends(rig):
    return [leg.parts[i][0] for leg in rig.legs.values() for i in (1, len(leg.parts) - 1)]


def places(rig, f):
    return np.array([(f[j] @ rig.rest[j])[:3, 3] for j in ends(rig)])


MEET = {("walk", "trot"): ("", "_slow"), ("walk", "canter"): ("", "_slow"), ("walk", "gallop"): ("", "_slow"), ("trot", "canter"): ("_fast", "_slow"), ("trot", "gallop"): ("_fast", "_slow"), ("canter", "gallop"): ("_fast", "_slow")}
GAINS = .9                                                                                       # a shift that brings the legs no nearer than this, of how far they are off without one, isn't worth having


def pairs(rig, n=192):
    """{(slower gait, faster): (shift, metres knees and paws are off with it on average over the stride, metres without, metres at the worst shift)}: the faster one goes on so much further through its stride than the slower one was,
    shares of a stride, both counted from the first picture of their clips. At the speeds at which the two meet."""
    P, out = {}, {}
    for (a, c), ways in MEET.items():
        for q in zip((a, c), ways):
            if q not in P:
                g, s = gaits.speeds(rig, q[0])[rig.animal["gaits"][q[0]]["clip"] + q[1]], gaits.starts(rig, q[0])
                P[q] = np.array([places(rig, g.pose((s + i / n) % 1.0)[0]) for i in range(n)])
        far = [float(np.linalg.norm(P[a, ways[0]] - np.roll(P[c, ways[1]], -k, 0), axis=2).mean()) for k in range(n)]
        k = int(np.argmin(far))
        k = k if far[k] < GAINS * far[0] else 0
        out[a, c] = round(k / n, 4), round(far[k], 3), round(far[0], 3), round(max(far), 3)
    return out


def shifts(rig):
    """{new gait: {old gait: share of the CLIP}}, as Kiln's "sync" takes it: a clip is STRIDES strides long. Both ways; 0: share for share is as good."""
    out = {g: {} for g in GAITS}
    for (a, c), (x, *_) in pairs(rig).items():
        out[c][a], out[a][c] = round(x / kit_clips.STRIDES, 4), round((-x % 1.0) / kit_clips.STRIDES, 4)
    return out


OUT_OF = {"gallop": ("gallop", "canter"), "trot": ("trot", "walk")}                               # a leap told out of the first fits the second as well


def begins(rig):
    """{leap: {gait: [the moment at which it begins, as a share of that gait's stride counted from the first picture of its clip, metres knees and paws are off then on average]}}"""
    out = {}
    for n, q in OFF.items():
        want, out[n] = places(rig, leaps_off(rig, n).frames[0]), {}
        for of in OUT_OF[q["gait"]]:
            g, s = gaits.gait(rig, of), gaits.starts(rig, of)
            e, p = min((float(np.linalg.norm(places(rig, g.pose(p, lowers(g.trunk(p), of))[0]) - want, axis=1).mean()), p) for p in ([q["at"]] if of == q["gait"] else np.arange(0, 1, .02)))
            out[n][of] = [round(float((p - s) % 1.0), 4), round(e, 3)]
    return out


def made(rig):
    """For made.json: {"springs": {leap: {"begins": {gait: share of its stride, counted from the first picture of its clip}, "takeoff": seconds until she is off the ground}}, "stops": how her place has to go under leap_land_stop_*: seconds she keeps her pace and until she stands, evenly slower between the two, and the pace each clip is made for,
    "shifts": see there}"""
    return {"springs": {n: {"begins": {g: x for g, (x, _) in q.items()}, "takeoff": round(OFF[n]["leaves"] / FPS, 4)} for n, q in begins(rig).items()}, "stops": {"keeps": STOPS[0], "stands": STOPS[1], "paces": PACES}, "shifts": shifts(rig)}


def bones(rig, f, h=None):
    """How far the longest or shortest bone of a leg is off its own length, metres; h: half way to this other picture, as a game mixes two: the places of the joints."""
    worst, place = 0.0, lambda f, j: (f[j] @ rig.rest[j])[:3, 3]
    for leg in rig.legs.values():
        J = [p[0] for p in leg.parts]
        P = [place(f, j) if h is None else (place(f, j) + place(h, j)) / 2 for j in J]
        worst = max(worst, *(abs(np.linalg.norm(b - a) - np.linalg.norm(leg.rest[i + 1] - leg.rest[i])) for i, (a, b) in enumerate(zip(P, P[1:]))))
    return worst


def toes(rig, f):
    return {k: (f[leg.parts[-1][0]] @ np.append(leg.T, 1))[:3] for k, leg in rig.legs.items()}


def tells(rig, c, v, until=None):
    """Sliding, sinking, stretching and jumping of a clip, over its first pictures."""
    slides, last, low = (0.0,), {}, (0.0,)
    for i, f in enumerate(c.frames[:until]):
        for k, p in toes(rig, f).items():
            low = min(low, (float(p[1]), k, i))
            if c.info[i].get(k, {}).get("down"):
                if k in last and last[k][0] == i - 1:
                    slides = max(slides, (float(np.hypot(p[0] - last[k][1][0], p[2] - last[k][1][2] + (c.way(i / FPS) - c.way((i - 1) / FPS) if hasattr(c, "way") else v / FPS))), k, i))
                last[k] = i, p
    fast = sorted(((float(np.linalg.norm((b[j] @ rig.rest[j])[:3, 3] - (a[j] @ rig.rest[j])[:3, 3])), j, i) for i, (a, b) in enumerate(zip(c.frames, c.frames[1:])) for j in a), reverse=True)[:1]
    P = np.array([places(rig, f) for f in c.frames])
    A = np.linalg.norm(np.diff(P, 2, axis=0), axis=2)
    i, j = np.unravel_index(A.argmax(), A.shape)
    print(f"== {c.name}: {(len(c.frames) - 1) / FPS:.3f} s, slides {1000 * slides[0]:.1f} mm a picture {slides[1:]}, sinks {-1000 * low[0]:.1f} mm {low[1:]}, longest leg {max(q['stretch'] for i in c.info for q in i.values() if 'stretch' in q):.3f}, "
          f"bones off {100 * max(bones(rig, f) for f in c.frames):.1f} cm, fastest {fast}, hardest jerk {A.max():.3f} m at {ends(rig)[j]} picture {i + 1}, steps {[(s['foot'], s['at']) for s in c.steps]}")


def main():
    from kit import make
    np.set_printoptions(suppress=True)
    rig = make.rig_of("fox")
    want = sys.argv[1:] or ["low", "leaps", "phases"]
    if "low" in want:
        for n in GAITS:
            for c, make_it in kinds(rig, n).items():
                g = make_it()
                a, b = runs(rig, n, 0, g), runs(rig, n, 1, g)
                off = max(float(np.linalg.norm(x[k] - y[k])) for f, h, i in zip(a.frames, b.frames, a.info) for x, y in [(toes(rig, f), toes(rig, h))] for k in x if i[k]["down"])
                half = max(bones(rig, f, h) for f, h in zip(a.frames[::4], b.frames[::4]))
                print(f"== gather_{c}: paws on the ground {1000 * off:.1f} mm from where the gait has them, deepest {1000 * min(float(p[1]) for f in b.frames for p in toes(rig, f).values()):.1f} mm, longest leg {max(q['stretch'] for i in b.info for q in i.values()):.3f}, "
                      f"bones {100 * max(bones(rig, f) for f in b.frames):.1f} cm off, {100 * half:.1f} half way; tail's lowest joint {min(float((f[j] @ rig.rest[j])[1, 3]) for f in b.frames for j in f if j.startswith('tail')):.2f} m (the gait's {min(float((f[j] @ rig.rest[j])[1, 3]) for f in a.frames for j in f if j.startswith('tail')):.2f}); as many pictures: {len(a.frames) == len(b.frames)}, the same steps: {[(x['foot'], x['at']) for x in a.steps] == [(x['foot'], x['at']) for x in b.steps]}")
    if "leaps" in want:
        for n, f in clips(rig).items():
            if n in OFF:
                tells(rig, f(), gaits.gait(rig, OFF[n]["gait"]).v, OFF[n]["leaves"])
            elif n in LANDS or n in PACES:
                c = f()
                tells(rig, c, c.speed[1])
        a, b = C.spring(rig), C.fly(rig)
        tells(rig, a, 0, 1)
        tells(rig, C.land(rig), 0, None)
        for n in ("canter", "gallop"):
            tells(rig, runs(rig, n, 0), gaits.gait(rig, n).v, 32)
        tells(rig, leaping.land_run(rig, "land_run", gaits.gait(rig, "canter")), gaits.gait(rig, "canter").v, None)
        for n in OFF:
            c = leaps_off(rig, n)
            print(n, "last picture against leap_fly's first and leap_spring's last:", *(round(max(float(np.linalg.norm((c.frames[-1][j] @ rig.rest[j])[:3, 3] - (o[j] @ rig.rest[j])[:3, 3])) for j in o if not j.startswith("tail")), 3) for o in (b.frames[0], a.frames[-1])))
        for n in LANDS:
            c = lands_on(rig, n)
            print(n, "first picture against leap_fly's first:", round(max(float(np.linalg.norm((c.frames[0][j] @ rig.rest[j])[:3, 3] - (b.frames[0][j] @ rig.rest[j])[:3, 3])) for j in c.frames[0] if not j.startswith("tail")), 3), "goes on in the gait at phase", c.start)
    if "phases" in want:
        print("STARTS, phase of the stride in each gait's first picture:", {n: round(gaits.starts(rig, n), 4) for n in GAITS})
        for (a, c), (x, with_it, without, worst) in pairs(rig).items():
            print(f"{a} to {c}: {x} of a stride further on, legs {100 * with_it:.0f} cm off, {100 * without:.0f} without a shift, {100 * worst:.0f} at the worst")
        print("SHIFTS", shifts(rig))
        print("BEGINS", begins(rig))


if __name__ == "__main__":
    main()
