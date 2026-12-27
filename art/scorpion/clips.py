# SPDX-License-Identifier: MIT
"""What only the scorpion does: how it stands, and how it strikes with its claws and stabs over its own back.

A blow is thrown by the body: the trunk coils away from where it will hit, drives forward over its legs, and the arm or the tail comes after it and arrives last. The front pair of legs steps into it.
Seconds of the hits: HITS."""
import functools
import math
from types import SimpleNamespace

import numpy as np

from kit import clips as kit_clips, follow, gait as gaits, turning
from kit.act import Act
from kit.clip import Clip, act_clip, gait_clip as kit_gait_clip
from kit.follow import Style
from kit.standing import alive, held, home, keys
from kit.space import Ry, bump, mix, smooth, unit

from scorpion import tail

HITS = {"claw_left": .50, "claw_right": .50, "claws": .50, "sting": .74, "sting_miss": .74, "sting_free": .50, "stab_left": .70, "stab_right": .70, "claws_run": .44, "sting_run": .62, "claws_walk": .44, "sting_walk": .62, "sting_strike": .30, "sting_strike_miss": .30}
TIGHT = {"arm_l": dict(stiff=58, end=34, damp=.62, most=26, feels=.35), "arm_r": dict(stiff=58, end=34, damp=.62, most=26, feels=.35), "tail": dict(stiff=30, end=17, damp=.55, feels=.55), "rump": dict(stiff=34, end=30)}
STAB_RUN = 97                                                                        # the trunk stays level in the run, so the tail goes over further
STABS = TIGHT | {"tail": dict(stiff=70, end=52, damp=.85, feels=.15, most=40)}


def tight(springs):
    """Muscle that is drawn hard gives less: the springs of arms and tail for the length of a blow."""
    def loose(rig, frames, loop, style, fps=60, speed=0.0):
        was = rig.animal["loose"]
        rig.animal["loose"] = {k: v | springs.get(k, {}) for k, v in was.items()}
        try:
            return follow.run(rig, frames, loop, style, fps, speed)
        finally:
            rig.animal["loose"] = was
    return loose


def step(feet, leg, out, back, far, high=.17):
    """This foot goes `far` ahead between out[0] and out[1] and comes back between back[0] and back[1]; -> when it lands, for the footfalls"""
    z = feet[leg]["z"][0][1]
    m, n = sum(out) / 2, sum(back) / 2
    feet[leg] = {"z": [(0, z), (out[0], z), (out[1], z + far), (back[0], z + far), (back[1], z)], "y": [(0, 0), (out[0], 0), (m, high), (out[1], 0), (back[0], 0), (n, high * .8), (back[1], 0)],
                 "load": [(0, 1), (out[0] + .01, 0), (out[1] - .01, 0), (out[1] + .02, 1), (back[0], 1), (back[0] + .02, 0), (back[1] - .01, 0), (back[1] + .02, 1)]}
    return [(leg, out[1], 1.0), (leg, back[1], .55)]


def rests(rig, calm):
    """How it stands and breathes, faded out while it strikes: calm(t) from 0 to 1."""
    return alive(rig, 8.0, 4.0, 1.0, 1, calm)


def arm(s, table):
    """The channels of one arm: `out` turns it away from the body's middle, `fold` bends elbow and wrist in, `up`, `open`."""
    k, names = 1 if s == "l" else -1, dict(up=f"arm_{s}", out=f"arm_{s}_yaw", fold=f"arm_{s}_fold_yaw", lift=f"arm_{s}_lift", open=f"finger_{s}", roll=f"arm_{s}_roll")
    return {names[n]: [(t, v * (k if n in ("out", "fold", "roll") else 1)) for t, v in q] for n, q in table.items()}


def claw(rig, side, name, T=1.15):
    """One claw. It swings from its own side across the front and snaps shut; the other one covers, and the tail swings against it."""
    k, hit = 1 if side == "l" else -1, HITS[name]
    other, feet, on = "r" if side == "l" else "l", home(rig), []
    on += step(feet, f"{side}1", (.33, .49), (.80, 1.00), .42)
    trunk = dict(z=[(0, 0), (.27, -.20), (.33, -.20), (hit, .40), (.60, .43), (T - .05, 0)], y=[(0, 0), (.27, -.07), (.36, -.06), (hit, .015), (.62, -.02), (T - .10, 0)],
                 yaw=[(0, 0), (.29, 11 * k), (.34, 11 * k), (hit + .02, -13 * k), (.61, -15 * k), (T - .06, 0)], pitch=[(0, 0), (.27, 4.5), (.35, 4), (hit, -3.5), (.60, -3.5), (T - .08, 0)],
                 roll=[(0, 0), (.27, -3 * k), (.36, -3 * k), (hit, 4 * k), (.62, 4 * k), (T - .08, 0)], head_yaw=[(0, 0), (.25, -6 * k), (hit, 8 * k), (.62, 8 * k), (T - .1, 0)],
                 rump_yaw=[(0, 0), (.30, 6 * k), (.40, 5 * k), (hit + .08, -8 * k), (T - .05, 0)], tail=[(0, 0), (.28, -16), (.40, -14), (hit + .06, 0), (.68, -1), (T, 0)],
                 tail_yaw=[(0, 0), (.30, -14 * k), (.40, -12 * k), (hit + .12, 20 * k), (T, 0)], tail_curl=[(0, 0), (.3, -18), (.60, 4), (T, 0)])
    trunk |= arm(side, dict(out=[(0, 0), (.27, 25), (.35, 27), (hit + .01, -17), (.61, -22), (.86, -6), (T, 0)], up=[(0, 0), (.24, 24), (.36, 23), (hit, -6), (.62, -8), (T - .05, 0)],
                            fold=[(0, 0), (.25, 12), (.36, 13), (hit, -14), (.60, -12), (.84, 10), (T, 0)], open=[(0, 7), (.24, 36), (hit - .035, 38), (hit + .015, -4), (.66, -4), (.95, 10), (T, 7)]))
    trunk |= arm(other, dict(out=[(0, 0), (.28, -2), (hit, 3), (.64, 3), (T, 0)], up=[(0, 0), (.30, 8), (hit, 16), (.66, 14), (T, 0)], fold=[(0, 0), (.30, 4), (hit, 6), (.66, 6), (T, 0)], open=[(0, 8), (.4, 20), (.7, 16), (T, 8)]))
    return act_clip(rig, name, Act(rig, T, keys(rig, trunk), feet, rests(rig, lambda t: 1 - bump(t, 0, .2, T - .3, T)), soft=.018, clear=True), False, Style(), steps=on,
                    moments=[dict(kind="exhale", at=.30, strength=.6), dict(kind="blow", at=hit, strength=1.0)], loose=tight(TIGHT))


def claws(rig, T=1.25):
    """Both at once, from wide open to shut in the middle; the left one is a blink ahead."""
    hit, feet, on = HITS["claws"], home(rig), []
    on += step(feet, "l1", (.33, .48), (.86, 1.06), .42)
    on += step(feet, "r1", (.36, .52), (.92, 1.12), .42)
    trunk = dict(z=[(0, 0), (.27, -.22), (.34, -.22), (hit, .46), (.62, .48), (T - .06, 0)], y=[(0, 0), (.27, .02), (.35, .03), (hit, -.05), (.63, -.05), (T - .1, 0)],
                 pitch=[(0, 0), (.27, 8), (.35, 8), (hit, -5), (.62, -5), (T - .08, 0)], head=[(0, 0), (.27, 5), (hit, -6), (.62, -6), (T - .1, 0)], yaw=[(0, 0), (.30, 3), (hit, -2.5), (.64, -2), (T - .1, 0)],
                 tail=[(0, 0), (.29, -18), (.40, -16), (hit + .06, 0), (.70, -1), (T, 0)], tail_curl=[(0, 0), (.3, -24), (.62, 4), (T, 0)], rump=[(0, 0), (.3, -4), (hit, 6), (T, 0)])
    for s, d in (("l", 0), ("r", .025)):
        trunk |= arm(s, dict(out=[(0, 0), (.27 + d, 26), (.35 + d, 28), (hit + d, -8), (.63, -9), (.92, -2), (T, 0)], up=[(0, 0), (.24, 23), (.36, 22), (hit, -5 + 3 * (d > 0)), (.63, -6 + 3 * (d > 0)), (T - .05, 0)],
                             fold=[(0, 0), (.26, 12), (.36, 13), (hit + d, -12), (.62, -11), (.90, 10), (T, 0)], open=[(0, 7), (.25, 38), (hit - .035 + d, 40), (hit + .015 + d, -4), (.70, -4), (1.02, 10), (T, 7)]))
    return act_clip(rig, "claws", Act(rig, T, keys(rig, trunk), feet, rests(rig, lambda t: 1 - bump(t, 0, .2, T - .3, T)), soft=.018, clear=True), False, Style(), steps=on,
                    moments=[dict(kind="exhale", at=.30, strength=.7), dict(kind="blow", at=hit, strength=1.0)], loose=tight(TIGHT))


def longer(rig, frames, much):
    """The skin between the tail's rings gives as it stabs: every ring goes `much` (a share, of the time) further from the tail's root than the one before it."""
    J = [b[0] for c in rig.chains if c.name == "tail" for b in c.bends]
    for i, f in enumerate(frames):
        if k := much(i / 60):
            root = f[J[0]][:3, :3] @ rig.p[J[0]] + f[J[0]][:3, 3]
            for j in J[1:]:
                f[j] = f[j].copy()
                f[j][:3, 3] += k * (f[j][:3, :3] @ rig.p[j] + f[j][:3, 3] - root)


# ------------------------------------------------------------------------------------------------------------- the sting with a warning, as the wild one strikes
READY, CUT = .75, .44                                                                # how long the tail stands over it before it strikes; the second of `sting` and `sting_miss` from which on the blow is as there
WAITS = .35                                                                       # how much longer it stands and trembles so, in `sting_ready` only: whoever is in front has to see it, decide and step aside, on a slow line too
SIGN = SimpleNamespace(at=(.03, 3.55, -.80), points=(-.03, -.50, .86), aside=.13, trembles=.31)  # where the needle stands and points: high over the back, at whoever is in front; .74 s before the hit it begins to tremble


def drawn():
    """How it stands when it has drawn back."""
    much = dict(z=-.27, y=-.09, pitch=7, head=6, rump=-8, tail_stab=-24, tail_curl=10)
    for s in "lr":
        much |= {f: q[0][1] for f, q in arm(s, dict(out=[(0, 24)], up=[(0, 9)], fold=[(0, 14)], open=[(0, 34)])).items()}
    return much


def warned(trunk, feet, on):
    """A blow's channels, its own short coiling taken out and a long one put in: `READY` seconds, the same for both blows, so nobody can tell by it which one is coming. -> (trunk, feet, landings)"""
    much, D = drawn(), READY - CUT
    table = {}
    for f in set(trunk) | set(much):
        q, v = trunk.get(f, [(0, 0)]), much.get(f, 0)
        table[f] = [(0, q[0][1]), (.46, q[0][1] + .9 * (v - q[0][1])), (READY, v), (READY + .03, v)] + [(t + D, x) for t, x in q if t > .53]
    return table, {leg: {n: [(t + D if t > 0 else t, x) for t, x in q] for n, q in ch.items()} for leg, ch in feet.items()}, [(leg, t + D, k) for leg, t, k in on]


def over_it(rig, drawn_back):
    """The tail's bends high over the back of the picture `drawn_back`: up, and leaning to either side as far as it trembles."""
    def pose(aside):
        f = [dict(drawn_back)]
        tail.aims(rig, f, lambda t, f: (np.array(SIGN.at) + [aside, 0, 0], unit(np.array(SIGN.points)), None), tries=400)
        return tail.bends(rig, f[0])
    return pose(0), (pose(-SIGN.aside), pose(SIGN.aside))


def stands_over(rig, frames):
    """The tail goes up over the back in one slow pull, its root first, stands there and trembles harder and harder; from READY on it lets go."""
    up, sides = over_it(rig, frames[round(READY * 60)])
    tail.goes(rig, frames, up, lambda t, n: smooth(t, .008 * n, .44 + .012 * n) * (1 - smooth(t, READY + .005 * n, READY + .13 + .005 * n)))
    for i, f in enumerate(frames):                                                    # it trembles from side to side: whoever stands in front sees that
        t = i / 60
        if k := smooth(t, SIGN.trembles, READY - .15) * (1 - smooth(t, READY, READY + .06)) * math.sin(2 * math.pi * 10 * (t - SIGN.trembles)):
            tail.goes(rig, [f], sides[k > 0], lambda t, n, k=abs(k): k)


def cut(c, name, a, b=None):
    """A piece of a clip, from picture a to picture b, both in it."""
    b = len(c.frames) - 1 if b is None else b
    those = lambda q: [dict(e, at=round(e["at"] - a / 60, 4)) for e in q if a <= e["at"] * 60 < b + (b == len(c.frames) - 1)]
    out = Clip(name, c.frames[a:b + 1], False, c.info[a:b + 1], c.speed, None, those(c.steps), those(c.moments))
    if hasattr(c, "off"):
        out.off = c.off
    return out


def sting_ready(rig):
    """The warning by itself: drawn back within READY seconds as in the blow, then it stands so for WAITS more and trembles, tail and claws, and takes one breath. Its last picture is the one of READY to
    the number, so both blows go on from it."""
    c, w = cut(sting(rig, warns=True), "sting_ready", 0, round(READY * 60)), 2 * math.pi / WAITS
    last = c.frames[-1]

    def holds(t, b):
        k = math.sin(w * t / 2) ** 2                                                  # nothing at both ends
        b.y -= .016 * k
        b.pitch += 1.1 * k
        b.head += 1.6 * k
        for s, d in (("l", 0), ("r", 2.1)):
            setattr(b, f"arm_{s}", getattr(b, f"arm_{s}", 0) + .9 * k * math.sin(4 * w * t + d) - 1.2 * k)
            setattr(b, f"finger_{s}", getattr(b, f"finger_{s}", 0) + 4 * k * math.sin(3 * w * t + d) + 3 * k)
    more = act_clip(rig, "sting_ready", Act(rig, WAITS, keys(rig, {f: [(0, v), (WAITS, v)] for f, v in drawn().items()}), home(rig), holds, soft=.018, clear=True), False, Style(), loose=tight(STABS))
    up, sides = over_it(rig, more.frames[0])
    before = 2 * math.pi * 10 * (READY - SIGN.trembles)
    for i, f in enumerate(more.frames):                                               # four times to and fro, and then it is where it was
        k = math.sin(before + 4 * w * i / 60)
        tail.goes(rig, [f], up, lambda t, n: 1)
        tail.goes(rig, [f], sides[k > 0], lambda t, n, k=abs(k): k)
    off = {j: last[j] @ np.linalg.inv(m) for j, m in more.frames[0].items()}
    far = max(float(np.linalg.norm((off[j] @ [*rig.p[j], 1])[:3] - rig.p[j])) for j in off if j in rig.p)
    assert far < .12, f"sting_ready: the second half begins {far:.3f} m off"          # claws and tail still swing after the draw-back: up to 10 cm, and that much they stay off
    c.frames += [{j: off[j] @ m for j, m in f.items()} for f in more.frames[1:-1]] + [dict(last)]
    c.info += more.info[1:]
    return c


def goes_on(c, last, pictures=8):
    """This clip begins in exactly the picture `last`, and what it was off that fades out."""
    first = c.frames[0]
    off = {j: last[j] @ np.linalg.inv(first[j]) for j in first}
    for i in range(pictures):
        k = 1 - smooth(i / pictures, 0, 1)
        c.frames[i] = dict(last) if not i else {j: mix(m, off[j] @ m, k, (0, 1.2, 0)) for j, m in c.frames[i].items()}
    return c


def sting(rig, T=1.65, warns=False):
    """The claws go apart, the tail draws back and stands trembling, then the whole animal drives forward and nose down and the sting goes in between the claws, ahead of its head. It stays in while
    the bulb empties twice, comes out with a pull, and the tail rises last."""
    hit, feet, on = HITS["sting"], home(rig), []
    for leg, d, far in (("l1", 0, .62), ("r1", .03, .62), ("l2", .05, .40), ("r2", .07, .40)):
        on += step(feet, leg, (.48 + d, .63 + d), (1.16 + d * 2, 1.36 + d * 2), far, .19)
    trunk = dict(z=[(0, 0), (.36, -.24), (.50, -.27), (hit - .02, .70), (.82, .74), (.96, .72), (T - .06, 0)], y=[(0, 0), (.36, -.08), (.50, -.09), (hit, -.03), (.96, -.04), (T - .12, 0)],
                 pitch=[(0, 0), (.36, 6), (.50, 7), (hit, -15), (.96, -15), (1.14, -4), (T - .08, 0)], head=[(0, 0), (.4, 6), (hit, -5), (.96, -5), (T - .1, 0)],
                 rump=[(0, 0), (.36, -7), (.50, -8), (hit - .04, 0), (.96, 0), (T - .1, 0)],
                 tail_stab=[(0, 0), (.32, -24), (.44, -30), (hit - .14, 100), (.98, 100), (1.05, 92), (1.26, 8), (1.40, -5), (T, 0)],
                 tail_curl=[(0, 0), (.32, 26), (.44, 32), (hit - .14, 0), (.80, 0), (.84, 7), (.88, 0), (.92, 6), (.96, 0), (1.07, -58), (1.16, -50), (1.40, 8), (T, 0)])
    for s, d in (("l", 0), ("r", .02)):
        trunk |= arm(s, dict(out=[(0, 0), (.36 + d, 20), (.52, 22), (hit + d, 28), (.96, 28), (T - .1, 0)], up=[(0, 0), (.36 + d, 15), (.52, 15), (hit, 17), (.96, 17), (T - .06, 0)],
                             fold=[(0, 0), (.36, 14), (.52, 16), (hit, 4), (.96, 6), (T, 0)], open=[(0, 7), (.30, 30), (.60, 34), (.96, 26), (1.3, 10), (T, 7)]))
    D = 0
    if warns:
        D, (trunk, feet, on) = READY - CUT, warned(trunk, feet, on)
        T, hit = T + D, hit + D
    calm = rests(rig, lambda t: 1 - bump(t, 0, .25, T - .35, T))

    def trembles(t, b):
        calm(t, b)
        if not warns:
            b.tail_curl += 2.2 * math.sin(2 * math.pi * 11 * t) * bump(t, .28, .36, .42, .46)
        b.pitch -= .8 * math.sin(2 * math.pi * 8 * (t - hit)) * math.exp(-9 * max(t - hit, 0)) * smooth(t, hit, hit + .02)
    c = act_clip(rig, "sting", Act(rig, T, keys(rig, trunk), feet, trembles, soft=.018, clear=True), False, Style(), steps=sorted(on, key=lambda q: q[1]),
                 moments=[dict(kind="exhale", at=.34, strength=.7), dict(kind="blow", at=hit, strength=1.0), dict(kind="exhale", at=1.02 + D, strength=.6)], loose=tight(STABS))
    if warns:
        stands_over(rig, c.frames)
    longer(rig, c.frames, lambda t: (.05 if warns else .12) * bump(t, .47 + D, hit - .03, .98 + D, 1.24 + D))
    return c


def jaws(rig, frames, way):
    """The two small claws in front of its mouth, each on its own. way(t): how far each is open, degrees, and pushed out, metres: (left, left, right, right)."""
    for i, f in enumerate(frames):
        q = way(i / 60)
        for j, k, a, z in (("jaw_L", 1, q[0], q[1]), ("jaw_R", -1, q[2], q[3])):
            move, p = np.eye(4), rig.p[j]
            move[:3, :3] = Ry(k * a)
            move[:3, 3] = p - move[:3, :3] @ p + [0, 0, z]
            f[j] = f["head"] @ move


def chews(T, n, much=1.0, seed=0.0):
    """A way for the jaws: n times round in T seconds, one after the other, never both the same."""
    w = 2 * math.pi / T

    def way(t):
        a, b = math.sin(w * n * t + seed), math.sin(w * n * t + seed + 2.6)
        c = .6 + .4 * math.sin(w * t + 1.0)
        return 7 * much * c * (1 + a), .022 * much * c * b, 7 * much * c * (1 + b), .022 * much * c * a
    return way


def idle(rig, T=8.0):
    """It never stands still: the front turns one way and the rear the other, a foot is set anew, a claw snaps twice, the sting twitches, the jaws work."""
    feet, on = home(rig), []
    for leg, out, back, far in (("l2", (1.85, 2.12), (6.35, 6.62), .11), ("r3", (3.45, 3.72), (7.15, 7.42), -.12), ("r1", (4.75, 4.96), (5.12, 5.34), .09)):
        on += [(k, t, w * .35) for k, t, w in step(feet, leg, out, back, far, .10)]
    table = dict(yaw=[(0, 0), (1.5, 0), (2.4, 3.4), (4.1, 3.1), (5.1, -2.8), (6.7, -2.5), (7.7, 0), (T, 0)], head_yaw=[(0, 0), (1.2, 0), (1.9, 4.5), (3.9, 4), (4.6, -4.5), (6.4, -3.5), (7.4, 0), (T, 0)],
                 rump_yaw=[(0, 0), (1.9, 0), (2.9, -6.5), (4.5, -5.5), (5.6, 5.5), (7.0, 4.5), (T, 0)], x=[(0, 0), (1.4, 0), (2.5, .022), (4.3, .018), (5.3, -.022), (6.9, -.018), (7.8, 0), (T, 0)],
                 roll=[(0, 0), (1.5, 0), (2.5, -.9), (4.3, -.8), (5.3, .9), (6.9, .8), (T, 0)], pitch=[(0, 0), (3.0, .9), (5.6, -.7), (T, 0)],
                 tail_curl=[(0, 0), (5.52, 0), (5.70, -15), (5.82, 7), (5.95, -3), (6.2, 0), (T, 0)], tail_roll=[(0, 0), (3.2, 7), (6.6, -6), (T, 0)])
    table |= arm("l", dict(open=[(0, 0), (2.55, 0), (2.86, 17), (2.98, -7), (3.12, 13), (3.24, -7), (3.7, 0), (T, 0)], up=[(0, 0), (2.4, 0), (2.9, 7), (3.4, 5), (4.2, 0), (T, 0)], out=[(0, 0), (2.4, 0), (3.0, 6), (4.4, 0), (T, 0)]))
    table |= arm("r", dict(open=[(0, 0), (5.6, 0), (6.3, 20), (6.75, 16), (6.9, -5), (7.4, 0), (T, 0)], up=[(0, 0), (4.4, 0), (5.2, 8), (6.6, 5), (7.6, 0), (T, 0)], out=[(0, 0), (4.6, 0), (5.4, 9), (7.0, 3), (T, 0)]))
    c = act_clip(rig, "idle", Act(rig, T, keys(rig, table), feet, alive(rig, T), soft=.03), True, Style(), steps=sorted(on, key=lambda q: q[1]), moments=[dict(kind="exhale", at=1.2, strength=.25), dict(kind="exhale", at=5.2, strength=.25)])
    jaws(rig, c.frames, chews(T, 9, .8))
    return c


def alert(rig, T=6.0):
    """It makes itself big: the front up, both claws wide and open and never at the same height, the tail drawn back out of the rider's way with the sting shivering, the body weaving."""
    weave = lambda k, *q: [(T * i / (len(q) - 1), v * k) for i, v in enumerate(q)]
    table = dict(pitch=weave(1, 5.0, 6.0, 4.6, 5.8, 5.0), y=weave(1, .03, .045, .03, .04, .03), z=weave(1, -.05, -.10, -.04, -.09, -.05), yaw=weave(1, 0, 3.6, 0, -3.6, 0), head_yaw=weave(1, 3, 3, -3, -3, 3), head=weave(1, 3, 4, 3, 5, 3),
                 rump_yaw=weave(1, 4, -5, -4, 5, 4), rump=weave(1, -4, -6, -3, -6, -4), tail=weave(1, -12, -15, -11, -15, -12), tail_curl=weave(1, 6, 12, 4, 12, 6), tail_yaw=weave(1, -6, -10, 6, 10, -6))
    table |= arm("l", dict(up=weave(1, 17, 25, 16, 21, 17), out=weave(1, 17, 23, 18, 14, 17), fold=weave(1, 10, 4, 12, 8, 10), open=weave(1, 24, 32, 20, 33, 12, 30, 24)))
    table |= arm("r", dict(up=weave(1, 22, 17, 24, 17, 22), out=weave(1, 15, 18, 24, 19, 15), fold=weave(1, 6, 12, 5, 11, 6), open=weave(1, 30, 12, 32, 22, 34, 24, 30)))
    feet, on = home(rig), []
    for leg, out, back, far in (("l1", (1.0, 1.2), (1.34, 1.54), .12), ("r1", (3.9, 4.1), (4.24, 4.44), .12)):
        on += [(k, t, w * .5) for k, t, w in step(feet, leg, out, back, far, .13)]
    calm = alive(rig, T, 2.0, 1.1, 11, .5)

    def shivers(t, b):
        calm(t, b)
        b.tail_curl += 2.0 * math.sin(2 * math.pi * 11 * t) * (bump(t, .7, .85, 1.5, 1.75) + bump(t, 3.4, 3.55, 4.5, 4.8))
    c = act_clip(rig, "alert", Act(rig, T, keys(rig, table), feet, shivers, soft=.02), True, Style(), steps=sorted(on, key=lambda q: q[1]), moments=[dict(kind="exhale", at=1.0, strength=.5), dict(kind="exhale", at=4.6, strength=.4)])
    jaws(rig, c.frames, chews(T, 14, 1.4))
    return c


# behind its claws: the trunk low and braced, both arms up and folded in before the head, one claw over the other, shut; the tail far back and out of the way
GUARD = dict(y=-.13, z=-.10, pitch=4.0, head=-6.0, rump=-5.0, tail=-13.0, tail_curl=-10.0)
SHIELD = {"l": dict(up=13, out=-42, fold=30, lift=-8, open=-6), "r": dict(up=-11, out=-23, fold=-10.5, lift=-11, open=-6)}      # a wall before the head, one over the other: 17 cm of air between them, the lower one's tip above the head's underside, the upper one under the line from the game's camera to a man 10 m ahead (look/src/shield2.py)
WIDE = {"l1": .10, "r1": .13, "l4": -.10, "r4": -.08}                                 # its outer feet stand further apart


def shield(way, opens=0.0):
    """The channels of GUARD and SHIELD, times a way: [(second, share), ...] for the body, and the same for each arm (key, seconds later). opens: so many seconds the claws go aside before they go up or down."""
    late = lambda d: [(max(t + d * (0 < i < len(way) - 1), 0), k) for i, (t, k) in enumerate(way)]
    table = {f: [(t, v * k) for t, k in way] for f, v in GUARD.items()}
    for s, d in (("l", 0), ("r", .03)):
        table |= arm(s, {f: [(t, v * k) for t, k in late(d + opens * (f in ("up", "lift")))] for f, v in SHIELD[s].items()})
    return table


def wide(rig, k=1.0):
    feet = home(rig)
    for leg, z in WIDE.items():
        feet[leg] = {"z": [(0, feet[leg]["z"][0][1] + z * k)]}
    return feet


CLEANS = (1.00, 1.80, 2.60, 3.40)                                                     # seconds at which a stroke begins
STROKE = dict(up=(46.9, 44.9, 32.3), out=(-31.1, -24.3, -11.8), fold=(41.9, 34.9, 35.4), lift=(1.8, 15.6, 11.9), roll=(19.6, 18.3, 29.7))      # the left claw's finger ends on the right one: at its wrist, half way, at its fingers (tools/cleans2.py)
CLEANED = dict(up=-4, out=-23.1, fold=22.8, lift=35.3, roll=11)


def idle_look(rig, T=6.4):
    """It cleans a claw: holds it out before its head and draws the ends of the other one along it four times, from the wrist to the tip, and the jaws work behind them. Then both snap once, and the sting twitches.
    The saddle hardly moves: whoever sits there goes on sitting as in `idle`."""
    ends = CLEANS[-1] + .80
    way = [(0, 0), (.66, 1.04), (.90, 1), (ends, 1), (ends + .75, -.04), (ends + 1.1, 0), (T, 0)]
    table = {f: [(t, v * k) for t, k in way] for f, v in dict(y=-.010, pitch=.6, head=4.0, rump=-2.0, tail=-4.0).items()} | arm("r", {f: [(t, v * k) for t, k in way] for f, v in CLEANED.items()})
    left = {}
    for f, (a, b, c) in STROKE.items():
        off = 9 if f == "up" else 0                                                    # lifted off on its way back
        q = [(0, 0), (.62, a + off)]
        for t in CLEANS:
            q += [(t, a), (t + .24, b), (t + .47, c), (t + .63, (a + c) / 2 + off)]
        left[f] = q + [(ends + .16, a + off), (ends + .92, -.04 * a), (ends + 1.25, 0), (T, 0)]
    table |= arm("l", left)
    table |= dict(yaw=[(0, 0), (.9, .8), (2.4, .4), (4.2, -.6), (5.4, 0), (T, 0)], rump_yaw=[(0, 0), (1.2, -3.4), (3.0, 2.2), (4.6, 3.0), (5.9, 0), (T, 0)],
                  tail_yaw=[(0, 0), (1.4, 5), (3.4, -4), (5.4, 0), (T, 0)], tail_curl=[(0, 0), (5.02, 0), (5.20, -15), (5.32, 8), (5.46, -9), (5.58, 4), (5.85, 0), (T, 0)])
    calm = alive(rig, T, 3.2, 1.0, 22, lambda t: .4 * (1 - bump(t, .3, .9, ends, ends + .7)))

    def works(t, b):
        calm(t, b)
        out = sum(bump(t, a, a + .47, a + .50, a + .80) for a in CLEANS)
        b.head_yaw += 3.5 * out
        b.finger_r += 16 * bump(t, 1.6, 2.2, 3.9, 4.3)
        for f, at in (("finger_l", 5.02), ("finger_r", 5.20)):
            setattr(b, f, getattr(b, f) + 24 * bump(t, at, at + .14, at + .17, at + .24))
    c = act_clip(rig, "idle_look", Act(rig, T, keys(rig, table), home(rig), works, soft=.018), False, Style(), moments=[dict(kind="exhale", at=.5, strength=.3), dict(kind="exhale", at=4.95, strength=.45)], loose=tight(TIGHT | {k: dict(stiff=95, end=80, damp=.9, most=26, feels=.12) for k in ("arm_l", "arm_r")}))
    busy = chews(T, 11, 1.5)
    jaws(rig, c.frames, lambda t: [v * bump(t, .3, .9, 4.1, 5.2) for v in busy(t)])
    return c


def guard_up(rig, T=.40):
    """The claws go up before anything else; the outer feet take a wider stand and the trunk sinks behind them."""
    feet, on = home(rig), []
    for (leg, far), d in zip(WIDE.items(), (.02, .06, .10, .05)):
        z = feet[leg]["z"][0][1]
        feet[leg] = {"z": [(d, z), (d + .18, z + far)], "y": [(d, 0), (d + .09, .10), (d + .18, 0)], "load": [(d, 1), (d + .01, 0), (d + .17, 0), (d + .19, 1)]}
        on.append((leg, d + .18, .8))
    return act_clip(rig, "guard_up", Act(rig, T, keys(rig, shield([(0, 0), (.20, 1.10), (.30, 1.02), (T, 1)])), feet, rests(rig, lambda t: 1 - smooth(t, 0, .2)), soft=.018, clear=True), False, Style(), steps=sorted(on, key=lambda q: q[1]),
                    moments=[dict(kind="exhale", at=.10, strength=.5)], loose=tight(TIGHT))


def guard(rig, T=3.2):
    """It holds: weight goes from side to side, the claws shift against each other, the jaws work behind them."""
    w = lambda n, a, b=0.0: [(T * i / 16, a * math.sin(2 * math.pi * (n * i / 16 + b))) for i in range(17)]
    table = shield([(0, 1), (T, 1)])
    more = dict(yaw=w(1, 1.6), rump_yaw=w(1, -2.6, .1), x=w(1, .014, .05), tail_curl=w(2, 4, .3), tail_yaw=w(1, 5, .4)) | {f"arm_{s}": w(2, 2.2, b) for s, b in (("l", .1), ("r", .45))} | {f"arm_{s}_yaw": w(1, 1.2, b) for s, b in (("l", .2), ("r", .3))}
    for f, q in more.items():
        base = table.get(f, [(0, 0)])[0][1]
        table[f] = [(t, base + v) for t, v in q]
    c = act_clip(rig, "guard", Act(rig, T, keys(rig, table), wide(rig), alive(rig, T, T / 2, 1.2, 3, .15)), True, Style(), moments=[dict(kind="exhale", at=.8, strength=.3)], loose=tight(TIGHT))
    jaws(rig, c.frames, chews(T, 6, 1.0))
    return c


def guard_hit(rig, T=.60):
    """A blow on the claws: they give, the trunk is pushed back over its legs, and both come up again."""
    table = shield([(0, 1), (T, 1)])
    back = [(0, 0), (.09, 1), (.20, .55), (.38, -.10), (T, 0)]
    for f, v in (("z", -.20), ("y", -.05), ("pitch", 5), ("head", 4), ("tail", 8), ("tail_curl", 22), ("rump", -4), ("arm_l", -9), ("arm_r", -7), ("arm_l_yaw", 5), ("arm_r_yaw", -5), ("yaw", 2)):
        base = table.get(f, [(0, 0)])[0][1]
        table[f] = [(t, base + v * k) for t, k in back]
    return act_clip(rig, "guard_hit", Act(rig, T, keys(rig, table), wide(rig), soft=.014, clear=True), False, Style(), moments=[dict(kind="grunt", at=.06, strength=.6)], loose=tight(TIGHT))


def guard_down(rig, T=.55):
    feet, on = wide(rig), []
    for (leg, far), d in zip(WIDE.items(), (.10, .16, .05, .12)):
        z = feet[leg]["z"][0][1]
        feet[leg] = {"z": [(d, z), (d + .20, z - far)], "y": [(d, 0), (d + .10, .08), (d + .20, 0)], "load": [(d, 1), (d + .01, 0), (d + .19, 0), (d + .21, 1)]}
        on.append((leg, d + .20, .6))
    return act_clip(rig, "guard_down", Act(rig, T, keys(rig, shield([(0, 1), (.02, 1), (.34, -.03), (T, 0)], .08)), feet, rests(rig, lambda t: smooth(t, .2, T)), soft=.02, clear=True), False, Style(), steps=sorted(on, key=lambda q: q[1]), loose=tight(TIGHT))


# the blow that misses: where the tip goes into the ground, how it points there, and the tail beside the saddle, not over it (joints of the tail, counted from its root): so there is room to jump on
STUCK = dict(at=(-1.21, -.24, 1.70), points=(.07, -.95, .50), beside={3: ((-.82, 1.90, -.56), .6), 4: ((-1.03, 2.09, .07), 1.0), 5: ((-1.06, 1.71, .31), .8)}, longer=.11)     # looked for with tools/deep.py: clear of shell, saddle, arm and legs
HELD = dict(z=.46, y=-.065, pitch=-1.2, yaw=.8, rump=-6.2, rump_yaw=-3.7, roll=2.7, x=.022)                       # and the body behind it
FLAIL = {"l": dict(up=16, out=22, fold=4, open=26), "r": dict(up=12, out=-24, fold=5, open=24)}


def there(k):
    """The channels of HELD and FLAIL, that much of them."""
    table = {f: v * k for f, v in HELD.items()}
    for s in "lr":
        table |= {f: q[0][1] for f, q in arm(s, {f: [(0, v * k)] for f, v in FLAIL[s].items()}).items()}
    return table


HEAVE = dict(z=-.30, y=.05, pitch=7, rump=-7, head=5, roll=1.5, arm_l=9, arm_r=7)
BRACED = {"l1": .40, "r1": .05, "l2": .30, "r2": .40}                                  # the front feet stand further ahead: it will have to pull


def stands(rig):
    feet = home(rig)
    for leg, z in BRACED.items():
        feet[leg] = {"z": [(0, feet[leg]["z"][0][1] + z)]}
    return feet


def stuck_at(k=1.0, wag=0.0, deep=0.0):
    d = unit(np.array(STUCK["points"]) + [wag, 0, wag * .6])
    return np.array(STUCK["at"]) + deep * d, d, {i: (np.array(p), w * k) for i, (p, w) in STUCK["beside"].items()}


@functools.lru_cache(None)
def stuck_pose(rig):
    """How the tail stands from the rump to the needle in the ground, the body at HELD."""
    table = {f: [(0, v), (.1, v)] for f, v in (there(1) | dict(tail_stab=78, tail_aim_yaw=10)).items()}
    f = act_clip(rig, "stuck", Act(rig, .1, keys(rig, table), stands(rig), lambda t, b: None), False, Style(), loose=tight(STABS)).frames[-1:]
    longer(rig, f, lambda t: STUCK["longer"])
    tail.aims(rig, f, lambda t, f: stuck_at(), tries=200)
    return tail.bends(rig, f[0])


def sting_miss(rig, T=1.45, warns=False):
    """The sting as in `sting`, but at something that is gone when it arrives: it goes past the shoulder on the right into the ground, to half the needle, and stays there."""
    hit, feet, on, end = HITS["sting_miss"], home(rig), [], there(1)
    for (leg, far), d in zip(BRACED.items(), (0, .03, .05, .07)):
        z = feet[leg]["z"][0][1]
        a, b = .48 + d, .63 + d
        feet[leg] = {"z": [(a, z), (b, z + far)], "y": [(a, 0), ((a + b) / 2, .17), (b, 0)], "load": [(a, 1), (a + .01, 0), (b - .01, 0), (b + .02, 1)]}
        on.append((leg, b, 1.0))
    trunk = dict(z=[(0, 0), (.36, -.24), (.50, -.27), (hit, .66), (.92, .63), (1.16, .46)], y=[(0, 0), (.36, -.08), (.50, -.09), (hit, -.14), (.90, -.15), (1.12, -.08)], x=[(0, 0), (.45, .04)],
                 pitch=[(0, 0), (.36, 6), (.50, 7), (hit, -7), (.90, -7), (1.14, 0)], head=[(0, 0), (.4, 6), (hit, -6), (.95, -5), (1.2, 2)], yaw=[(0, 0), (.40, 5), (hit, -4), (1.0, -3)], roll=[(0, 0), (.45, -3), (hit, 4), (1.05, 3.5)],
                 rump=[(0, 0), (.36, -7), (.50, -8), (hit - .04, 0), (.96, 0)], rump_yaw=[(0, 0), (.44, 5), (hit, -4)],
                 tail_stab=[(0, 0), (.32, -24), (.44, -30), (hit - .10, 78), (T, 78)], tail_curl=[(0, 0), (.32, 26), (.44, 32), (hit - .14, 0), (T, 0)], tail_aim_yaw=[(0, 0), (.40, -6), (hit, 14)])
    for s, d in (("l", 0), ("r", .02)):
        trunk |= arm(s, dict(out=[(0, 0), (.36 + d, 20), (.52, 22), (hit + d, 30 if s == "l" else -20), (1.0, 26 if s == "l" else -23)], up=[(0, 0), (.36 + d, 15), (.52, 15), (hit, 17 if s == "l" else 13), (.96, 17 if s == "l" else 13)],
                             fold=[(0, 0), (.36, 14), (.52, 16), (hit, 4), (.96, 2)], open=[(0, 7), (.30, 30), (.60, 34), (.96, 12), (1.12, 32)]))
    trunk = {f: q + [(T, end.get(f, q[-1][1] if f in ("tail_stab", "tail_curl", "tail_aim_yaw") else 0))] if q[-1][0] < T else q for f, q in trunk.items()}
    D = 0
    if warns:
        D, (trunk, feet, on) = READY - CUT, warned(trunk, feet, on)
        T, hit = T + D, hit + D
    calm = rests(rig, lambda t: 1 - smooth(t, 0, .25))

    def trembles(t, b):
        calm(t, b)
        if not warns:
            b.tail_curl += 2.2 * math.sin(2 * math.pi * 11 * t) * bump(t, .28, .36, .42, .46)
        k = math.exp(-7 * max(t - hit, 0)) * smooth(t, hit, hit + .02)
        b.pitch -= 1.1 * math.sin(2 * math.pi * 7 * (t - hit)) * k
        b.roll += 1.6 * math.sin(2 * math.pi * 6 * (t - hit)) * k
    c = act_clip(rig, "sting_miss", Act(rig, T, keys(rig, trunk), feet, trembles, soft=.018, clear=True), False, Style(), steps=sorted(on, key=lambda q: q[1]),
                 moments=[dict(kind="exhale", at=.34, strength=.7), dict(kind="blow", at=hit, strength=1.0), dict(kind="grunt", at=1.12 + D, strength=.6)], loose=tight(STABS))
    if warns:
        stands_over(rig, c.frames)
    tail.goes(rig, c.frames, stuck_pose(rig), lambda t, n: min(max((t - .48 - D - .012 * n) / (hit - .48 - D - .012 * n), 0), 1) ** 1.8)

    def way(t, f):
        late = max(t - hit, 0)
        return stuck_at(.1, wag=.10 * math.sin(2 * math.pi * 7 * late) * math.exp(-8 * late)) if t > hit - .08 else None
    c.off = tail.aims(rig, c.frames, way, share=lambda t: smooth(t, hit - .08, hit))
    return c


def sting_stuck(rig, T=3.2):
    """Stuck. Three heaves, each with the whole body against the tail; the needle only turns in its hole. Between them it hangs there and snaps at whoever comes near."""
    pulls = (.35, 1.30, 2.25)
    heave = [(0, 0)] + [q for a, k in zip(pulls, (.85, 1.0, .9)) for q in ((a, 0), (a + .20, k), (a + .42, k * .92), (a + .66, 0))] + [(T, 0)]
    base = there(1) | dict(tail_stab=78, tail_curl=0, tail_aim_yaw=14)
    more = HEAVE
    w = lambda n, a, b=0.0: [(T * i / 24, a * math.sin(2 * math.pi * (n * i / 24 + b))) for i in range(25)]
    table = {f: [(t, base.get(f, 0) + more.get(f, 0) * k) for t, k in heave] for f in set(base) | set(more)}

    def works(t, b):
        for f, n, a, q in (("yaw", 1, 2.6, .1), ("roll", 2, 1.2, .3), ("x", 1, .03, .15), ("head_yaw", 2, 5, .4), ("arm_l_yaw", 3, 6, 0), ("arm_r_yaw", 2, 5, .3), ("arm_l", 2, 5, .55), ("arm_r", 3, 4, .2), ("finger_l", 4, 13, .1), ("finger_r", 5, 12, .6)):
            setattr(b, f, getattr(b, f) + a * math.sin(2 * math.pi * (n * t / T + q)))
        for a in pulls:
            b.pitch += .5 * math.sin(2 * math.pi * 10 * t) * bump(t, a + .14, a + .22, a + .38, a + .48)
    c = act_clip(rig, "sting_stuck", Act(rig, T, keys(rig, table), stands(rig), works, soft=.02, clear=True), True, Style(), moments=[dict(kind="grunt", at=a + .12, strength=.7) for a in pulls], loose=tight(STABS))
    tail.goes(rig, c.frames, stuck_pose(rig), lambda t, n: 1)
    pull = lambda t: sum(k * bump(t, a, a + .20, a + .42, a + .66) for a, k in zip(pulls, (.85, 1.0, .9)))
    c.off = tail.aims(rig, c.frames, lambda t, f: stuck_at(.1, .10 * math.sin(2 * math.pi * 3 * t / T) + .10 * pull(t) * math.sin(2 * math.pi * 5 * t), -.05 * pull(t)))
    jaws(rig, c.frames, chews(T, 8, 1.4))
    return c


def sting_hold(rig, T=2.0):
    """Stuck, and somebody takes hold of its shell: it throws itself back against the tail as in a heave and strains there, claws up and wide. So the back stands still, and over its own feet, for as long as they climb;
    then it falls forward into `sting_stuck` with them on it."""
    base = there(1) | dict(tail_stab=78, tail_curl=0, tail_aim_yaw=14)
    more = dict(z=-.36, y=.05, pitch=2, rump=-5, head=6, arm_l=11, arm_r=9, finger_l=9, finger_r=9)

    def strains(t, b):
        b.breath = math.sin(2 * math.pi * 2 * t / T)
        for f, n, a, q in (("arm_l", 18, .7, 0), ("arm_r", 20, .7, .3), ("roll", 16, .15, .2), ("yaw", 14, .15, 0), ("arm_l", 1, 1.5, .1), ("arm_r", 1, 1.5, .5), ("head", 19, .4, .1), ("finger_l", 2, 3, .1), ("finger_r", 2, 3, .6)):
            setattr(b, f, getattr(b, f) + a * math.sin(2 * math.pi * (n * t / T + q)))
    c = act_clip(rig, "sting_hold", Act(rig, T, keys(rig, {f: [(0, v), (T, v)] for f, v in ((f, base.get(f, 0) + more.get(f, 0)) for f in {**base, **more})}), stands(rig), strains, soft=.02, clear=True), True, Style(),
                 moments=[dict(kind="grunt", at=.05, strength=.6)], loose=tight(STABS))
    tail.goes(rig, c.frames, stuck_pose(rig), lambda t, n: 1)
    c.off = tail.aims(rig, c.frames, lambda t, f: stuck_at(.1, .015 * math.sin(2 * math.pi * 18 * t / T), -.05))
    jaws(rig, c.frames, chews(T, 6, 1.0))
    return c


def sting_free(rig, T=1.35):
    """One more heave, the longest, and out it comes: the body falls back over its own legs, the tail flies up and swings out."""
    out, base = HITS["sting_free"], there(1) | dict(tail_stab=78, tail_curl=0, tail_aim_yaw=14)
    more = dict(z=(-.34, -.46, -.10), y=(.06, -.16, -.04), pitch=(9, 13, -3), rump=(-9, -12, 2), head=(6, 10, -3), roll=(2, 5, -2), arm_l=(10, 26, 4), arm_r=(8, 24, 4), finger_l=(8, 24, 6), finger_r=(8, 24, 6))
    table = {}
    for f in set(base) | set(more):
        b, (h, back, over) = base.get(f, 0), more.get(f, (0, 0, 0))
        if f.startswith("tail"):
            table[f] = [(0, b), (out, b), (out + .20, 0), (T, 0)]
        else:
            table[f] = [(0, b), (.24, b + h), (out, b + h * 1.05), (out + .20, back), (out + .28, back * .95), (T - .28, over), (T, 0)]
    table["tail_curl"] = [(0, 0), (out, 0), (out + .14, -40), (out + .28, -26), (out + .50, 12), (T, 0)]
    table["tail"] = [(0, 0), (out, 0), (out + .20, -14), (out + .34, -12), (T - .20, 3), (T, 0)]
    feet, on = stands(rig), []
    for (leg, far), d in zip(BRACED.items(), (.02, .10, .20, .28)):
        z = feet[leg]["z"][0][1]
        a, b = out + d, out + d + .16
        feet[leg] = {"z": [(a, z), (b, z - far)], "y": [(a, 0), ((a + b) / 2, .16), (b, 0)], "load": [(a, 1), (a + .01, 0), (b - .01, 0), (b + .02, 1)]}
        on.append((leg, b, .9))
    c = act_clip(rig, "sting_free", Act(rig, T, keys(rig, table), feet, rests(rig, lambda t: smooth(t, T - .35, T)), soft=.018, clear=True), False, Style(), steps=sorted(on, key=lambda q: q[1]),
                 moments=[dict(kind="grunt", at=.12, strength=1.0), dict(kind="exhale", at=out + .10, strength=.7)], loose=tight(STABS))

    tail.goes(rig, c.frames, stuck_pose(rig), lambda t, n: 1 - smooth(t, out - .01 + .022 * n, out + .17 + .026 * n))         # its root lifts first, the needle comes last

    def way(t, f):                                                                    # out along the way it went in
        return stuck_at(.1, .12 * math.sin(2 * math.pi * 6 * t) * smooth(t, .1, .2), -.07 * smooth(t, .05, .3) - .75 * smooth(t, out - .03, out + .12)) if t < out + .16 else None
    c.off = tail.aims(rig, c.frames, way, share=lambda t: 1 - smooth(t, out, out + .16))
    return c


def stab(rig, side, T=1.40):
    """Over its own back at the one who sits there. The tail leans out to the side it will come from and stands there shivering, long enough to be read; then it stabs down on that side.
    The body crouches and hardly moves, so whatever the rider does in time fits on it."""
    k, hit, name = 1 if side == "l" else -1, HITS["stab_left"], "stab_left" if side == "l" else "stab_right"
    trunk = dict(y=[(0, 0), (.40, -.05), (hit, -.07), (hit + .16, -.06), (T - .1, 0)], pitch=[(0, 0), (.40, 1.5), (hit, -1), (hit + .2, -1), (T - .1, 0)], rump=[(0, 0), (.36, 5), (.54, 5), (hit, -13), (hit + .20, -12), (T - .1, 0)],
                 rump_yaw=[(0, 0), (.34, -6 * k), (.54, -7 * k), (hit, 3 * k), (hit + .2, 3 * k), (T, 0)], head=[(0, 0), (.4, 7), (hit, 9), (hit + .25, 7), (T, 0)], head_yaw=[(0, 0), (.4, 7 * k), (hit + .2, 7 * k), (T, 0)])
    for s, d in (("l", 0), ("r", .03)):
        trunk |= arm(s, dict(out=[(0, 0), (.34 + d, 16), (.56, 18), (hit + d, 26), (hit + .24, 24), (T, 0)], up=[(0, 0), (.34 + d, 14), (.56, 15), (hit, 20), (hit + .24, 18), (T, 0)], open=[(0, 7), (.3, 26), (hit, 32), (hit + .06, 6), (hit + .3, 20), (T, 7)]))
    calm = rests(rig, lambda t: 1 - bump(t, 0, .25, T - .3, T))
    c = act_clip(rig, name, Act(rig, T, keys(rig, trunk), home(rig), calm, soft=.02, clear=True), False, Style(), moments=[dict(kind="exhale", at=.12, strength=.7), dict(kind="blow", at=hit, strength=1.0)], loose=tight(STABS))

    def pose(t, at, points):
        f = [dict(c.frames[round(t * 60)])]
        off.append(tail.aims(rig, f, lambda t, f: (np.array(at) * [k, 1, 1], unit(np.array(points) * [k, 1, 1]), None), tries=400))
        return tail.bends(rig, f[0])
    off = []
    cocked, struck = pose(.46, (1.10, 3.42, -1.0), (-.25, -.62, .74)), pose(hit, STAB, (-.04, -.93, .36))
    shiver = lambda t, n: .045 * bump(t, .22, .32, .50, .56) * math.sin(2 * math.pi * 11 * t - .5 * n)
    shakes = lambda t, n: .05 * math.sin(2 * math.pi * 9 * (t - hit) - .4 * n) * math.exp(-9 * max(t - hit, 0)) * (t > hit)
    tail.goes(rig, c.frames, cocked, lambda t, n: smooth(t, .008 * n, .32 + .012 * n) * (1 - smooth(t, hit + .20 + .01 * n, T - .08 + .01 * n)) + shiver(t, n))
    tail.goes(rig, c.frames, struck, lambda t, n: min(max((t - .53 - .008 * n) / (hit - .53 - .008 * n), 0), 1) ** 1.9 * (1 - smooth(t, hit + .13 + .008 * (6 - n), hit + .40 + .008 * (6 - n))) + shakes(t, n))
    c.off = max(off)
    return c


def stay(rig, T=1.0):
    """It stands as it does while it stabs, for the clips in which only the rider moves."""
    q = lambda v: [(0, v), (T, v)]
    return act_clip(rig, "stay", Act(rig, T, keys(rig, dict(y=q(-.055), pitch=q(.5), head=q(7))), home(rig), lambda t, b: None), False, Style())


STAB = (.20, 1.70, .20)                                                              # where the tip ends, on its left: through whoever sits upright there without a saddle, as on a wild one


DEAD = [[14, 4], [-5, 14], [-1, 26], [-9, 40], [-9, 54], [-8, 66], [0, 80]]      # where the tail lies: degrees up from level and round to its right, joint by joint (kit/standing.py held())


def lying(rig, ways, roll=-12):
    """A picture of the tail on the ground, its rings pointing where `ways` says; it rolls on its side, further with every ring, so the sting doesn't stand up."""
    J, _ = tail.joints(rig)
    lies = held(SimpleNamespace(animal={"skeleton": rig.animal["skeleton"], "poses": {"dead": {"tail": ways}}}, names=rig.names, p=rig.p), "dead").frames[0]
    for n, (j, k) in enumerate(zip(J, J[1:] + J[-1:])):
        x, y, z = unit(rig.p[k] - rig.p[j]) if k != j else unit(rig.p[j] - rig.p[J[-2]])
        a, K, turn = math.radians(roll * n), np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]), np.eye(4)
        turn[:3, :3] += math.sin(a) * K + (1 - math.cos(a)) * K @ K
        turn[:3, 3] = rig.p[j] - turn[:3, :3] @ rig.p[j]
        lies[j] = lies[j] @ turn
    return lies


def falls(rig, frames, ways, start, lasts, lag):
    """The tail has no strength left: joint by joint, the root first, it drops from what it does to where it lies, and jumps once where it strikes the ground."""
    J, on = tail.joints(rig)
    lies = lying(rig, ways)
    for i, f in enumerate(frames):
        was, want, now = f[on], np.eye(4), f[on]
        for n, j in enumerate(J):
            u = max((i / 60 - start - lag * n) / lasts, 0.0)
            k = u ** 2.2 if u < 1 else 1 - .055 * abs(math.sin(math.pi * min((u - 1) / .42, 1.0))) - .015 * abs(math.sin(math.pi * min(max((u - 1.42) / .25, 0.0), 1.0)))
            a, b = np.linalg.inv(was) @ f[j], np.linalg.inv(want) @ lies[j]
            was, want = f[j], lies[j]
            f[j] = now = now @ mix(a, b, k, rig.p[j])


def death(rig, T=3.0):
    """It rears once, then the legs slide out from under it, the shell strikes the ground front end first, the claws after it, and the tail comes down sideways last and lies there."""
    low, feet = rig.animal["stand"]["belly"] - .02, home(rig)
    for n, (k, leg) in enumerate(rig.legs.items()):
        d, z, far = .05 * ((n * 3) % 5), feet[k]["z"][0][1], (.26, .17, .31, .22, .15, .29, .20, .25)[n]
        feet[k] = {"x": [(.22 + d, 0), (1.0 + d, far * leg.side)], "z": [(.22 + d, z), (1.05 + d, z + (.10, -.06, .04, -.12, .07, -.03, -.10, .05)[n])]}
    table = dict(y=[(0, 0), (.15, .05), (.45, -.32 * low), (.78, -.82 * low), (.98, -low), (1.10, -.94 * low), (1.24, -low), (T, -low)], pitch=[(0, 0), (.15, 7), (.50, -5), (.80, -5), (1.05, 0), (T, 0)],
                 roll=[(0, 0), (.5, 3), (1.0, -2), (1.3, -5), (T, -5)], yaw=[(0, 0), (.6, 3), (1.2, 7), (T, 7)], head=[(0, 0), (.14, 8), (.9, -5), (1.3, -7), (T, -7)], head_yaw=[(0, 0), (1.3, 6), (T, 6)],
                 rump=[(0, 0), (.2, 9), (.9, -3), (1.2, 0), (T, 0)], rump_yaw=[(0, 0), (1.3, 7), (T, 7)], tail=[(0, 0), (.16, -13), (.5, 0), (T, 0)], tail_curl=[(0, 0), (.16, -20), (.6, 12), (T, 12)], tail_yaw=[(0, 0), (.6, 14), (T, 14)])
    table |= arm("l", dict(up=[(0, 0), (.16, 22), (.75, 4), (1.16, -13), (T, -13)], out=[(0, 0), (.2, 10), (1.2, 20), (T, 20)], fold=[(0, 0), (1.2, -10), (T, -10)], open=[(0, 7), (.18, 34), (1.2, 12), (2.2, 19), (T, 19)]))
    table |= arm("r", dict(up=[(0, 0), (.19, 18), (.80, 6), (1.24, -13), (T, -13)], out=[(0, 0), (.2, 14), (1.25, 4), (T, 4)], fold=[(0, 0), (1.25, 16), (T, 16)], open=[(0, 7), (.2, 30), (1.3, 4), (T, 6)]))
    c = act_clip(rig, "death", Act(rig, T, keys(rig, table), feet, rests(rig, lambda t: 1 - smooth(t, 0, .4)), soft=.03, clear=True), False, Style(),
                 moments=[dict(kind="grunt", at=.06, strength=.9), dict(kind="bodyfall", at=.98, strength=1.0), dict(kind="headfall", at=1.24, strength=.5), dict(kind="bodyfall", at=1.62, strength=.6), dict(kind="exhale", at=2.1, strength=.7)])
    falls(rig, c.frames, DEAD, .42, .80, .065)
    c.lies = lambda t: smooth(t, .25, .98)                                            # the lift ("stand") is for its feet: what lies on the ground is down there
    return c


# ------------------------------------------------------------------------------------------------------------- resting
COILED = [[16, 5], [-4, 22], [-7, 45], [-6, 70], [-4, 96], [0, 122], [8, 146]]         # the tail beside it on its right, as DEAD
LIES = dict(y=-.55, head=-5)                                                         # the trunk on the ground, and the claws before the head
FOLDED = {"l": dict(up=-22, out=-6, fold=22, open=2), "r": dict(up=-22, out=-12, fold=30, open=2)}
DRAWN = {"1": (.18, .08), "2": (.12, .02), "3": (.12, -.02), "4": (.18, -.06)}              # how much further out and ahead each row of feet stands while it lies
FIRST = ("l1", "r2", "l3", "r4")                                                     # they step in two lots, as in the walk


def sets(rig, when, out):
    """The feet go out to where they stand while it lies (out), or back home: two lots, each foot one step. -> feet, footfalls"""
    feet, on = home(rig), []
    for n, k in enumerate(rig.legs):
        a = when[k not in FIRST] + .035 * (n // 2)
        (x, dz), z, side, b = DRAWN[k[1]], feet[k]["z"][0][1], rig.legs[k].side, a + .22
        go = lambda v: [(0, 0 if out else v), (a, 0 if out else v), (b, v if out else 0)]
        feet[k] = {"x": go(x * side), "z": [(t, z + v) for t, v in go(dz)], "y": [(0, 0), (a, 0), ((a + b) / 2, .11), (b, 0)], "load": [(0, 1), (a + .01, 0), (b - .01, 0), (b + .02, 1)]}
        on.append((k, b, .4))
    return feet, sorted(on, key=lambda q: q[1])


def curled(rig):
    """The tail's bends while it lies, on a trunk that lies level."""
    f = lying(rig, COILED)
    return tail.bends(rig, {j: f.get(j, np.eye(4)) for j in rig.names})


def folds(way):
    """Both arms from hanging before it (0) to folded on the ground (1); way: [(second, share), ...]."""
    return {f: q for s in "lr" for f, q in arm(s, {n: [(t + .06 * (s == "r"), v * k) for t, k in way] for n, v in FOLDED[s].items()}).items()}


def lie_down(rig, T=3.2):
    """The feet go further out, the rear sinks first, then the front; it shuffles itself into the ground, folds the claws before its head, and the tail comes down behind and curls round beside it."""
    y, feet, on = LIES["y"], *sets(rig, (.40, .70), True)
    table = dict(y=[(0, 0), (.30, .03), (.65, -.10), (1.32, y - .01), (1.48, y + .02), (1.68, y), (T, y)], pitch=[(0, 0), (.30, -1.5), (.95, 4.5), (1.38, -.6), (1.6, 0), (T, 0)], roll=[(0, 0), (.8, 1.6), (1.3, -1), (1.7, 0), (T, 0)],
                 yaw=[(0, 0), (1.36, 0), (1.52, 3), (1.72, -3), (1.90, 1.6), (2.08, 0), (T, 0)], rump_yaw=[(0, 0), (1.40, 0), (1.58, -5), (1.78, 5), (1.96, -2), (2.14, 0), (T, 0)],
                 head=[(0, 0), (.3, 5), (1.5, -3), (2.1, LIES["head"]), (T, LIES["head"])])
    c = act_clip(rig, "lie_down", Act(rig, T, keys(rig, table | folds([(0, 0), (.35, -.5), (1.1, .2), (1.9, 1.04), (2.15, 1), (T, 1)])), feet, rests(rig, lambda t: 1 - .65 * smooth(t, .3, 1.5)), soft=.03, clear=True), False, Style(), steps=on,
                 moments=[dict(kind="exhale", at=.35, strength=.4), dict(kind="bodyfall", at=1.32, strength=.35), dict(kind="exhale", at=1.75, strength=.6)])
    tail.goes(rig, c.frames, curled(rig), lambda t, n: smooth(t, .45 + .10 * n, 1.95 + .15 * n))
    c.lies = lambda t: smooth(t, .30, 1.32)
    return c


def lie(rig, T=10.0):
    """It rests on its belly: long breaths, the jaws work slowly, one claw opens and shuts once, the sting twitches in its sleep."""
    feet, _ = sets(rig, (0, 0), True)
    feet = {k: {"x": [(0, q["x"][-1][1])], "z": [(0, q["z"][-1][1])]} for k, q in feet.items()}
    table = dict(y=[(0, LIES["y"]), (T, LIES["y"])], head=[(0, LIES["head"]), (3.0, LIES["head"] + 1.5), (6, LIES["head"] - .5), (T, LIES["head"])], head_yaw=[(0, 0), (2.4, 2.5), (5.2, 2), (7.4, -1.5), (T, 0)])
    table |= folds([(0, 1), (T, 1)])
    f, v = "finger_l", FOLDED["l"]["open"]
    table[f] = [(0, v), (3.1, v), (3.7, v + 15), (4.1, v + 13), (4.3, v - 4), (4.8, v), (T, v)]
    c = act_clip(rig, "lie", Act(rig, T, keys(rig, table), feet, alive(rig, T, 5.0, 1.4, 7, .35), soft=.05), True, Style(), moments=[dict(kind="exhale", at=1.6, strength=.3), dict(kind="exhale", at=6.6, strength=.3)])
    tail.goes(rig, c.frames, curled(rig), lambda t, n: 1 - .012 * max(n - 2, 0) * (bump(t, 6.3, 6.42, 6.5, 6.75) + .6 * bump(t, 6.8, 6.9, 6.95, 7.3)))
    jaws(rig, c.frames, chews(T, 4, .5))
    c.lies = lambda t: 1.0
    return c


def get_up(rig, T=2.2):
    """The tail lifts first and the front with it, then the rear; the feet come back under it, and it shakes the ground off its shell."""
    y, feet, on = LIES["y"], *sets(rig, (.72, .98), False)
    shake = lambda k, at: [(0, 0), (at, 0), (at + .10, k), (at + .22, -k), (at + .34, .6 * k), (at + .48, 0), (T, 0)]
    table = dict(y=[(0, y), (.22, y - .01), (.55, y + .16), (1.05, .035), (1.25, -.01), (1.45, 0), (T, 0)], pitch=[(0, 0), (.22, 0), (.58, 5), (.90, 2.5), (1.15, -1.5), (1.4, 0), (T, 0)], roll=shake(2.6, 1.22), yaw=shake(-1.6, 1.25), rump_yaw=shake(5, 1.29),
                 head=[(0, LIES["head"]), (.4, 5), (1.0, 3), (1.5, 0), (T, 0)])
    c = act_clip(rig, "get_up", Act(rig, T, keys(rig, table | folds([(0, 1), (.12, 1), (.55, -.35), (.95, -.5), (1.5, 0), (T, 0)])), feet, rests(rig, lambda t: .35 + .65 * smooth(t, .8, T)), soft=.03, clear=True), False, Style(), steps=on,
                 moments=[dict(kind="grunt", at=.25, strength=.4), dict(kind="exhale", at=1.30, strength=.5)])
    tail.goes(rig, c.frames, curled(rig), lambda t, n: 1 - smooth(t, .06 + .06 * n, .92 + .10 * n))
    c.lies = lambda t: 1 - smooth(t, .22, 1.05)
    return c


# ------------------------------------------------------------------------------------------------------------- blows over a gait
def held_in(rig, gait):
    """What the body holds all through a gait: its settings without the parts that swing."""
    q = rig.animal["gaits"][gait]
    return {"y": -q["drop"]} | {k: c for k, w in q["body"].items() if (c := sum(v for v in w if not isinstance(v, list)))}


GAITS = (("run", "gallop"), ("walk", "walk"))


def ends_as_it_began(rig, c, T):
    """The springs are still under way when it ends: the last of it is taken out."""
    for i, f in enumerate(c.frames):
        if k := smooth(i / 60, T - .22, T - .02):
            c.frames[i] = {j: mix(f[j], c.frames[0][j], k, rig.p[j]) if j in rig.p else f[j] for j in f}
    return c


def over(rig, gait, name, T, table, moments, springs):
    """A blow that the graph adds to a gait: arms, head, trunk and tail of it, never the legs, which go on running. It begins and ends in what the body holds in that gait; `run_held` is that pose,
    what the graph takes the difference from. So one clip does for every speed, turn and hill of the gait. The trunk moves by centimetres only: the legs' first joints don't come along."""
    base = held_in(rig, gait)
    table = {k: [(t, v + base.get(k, 0)) for t, v in table.get(k, [(0, 0), (T, 0)])] for k in {**base, **table}}
    c = act_clip(rig, name, Act(rig, T, keys(rig, table), home(rig), soft=.014), False, Style(), moments=moments, loose=tight(springs))
    return ends_as_it_began(rig, c, T)


def claws_over(rig, gait, name, T=1.10):
    """Both claws, thrown out of a gait: quicker than standing, closing higher and further ahead, clear of the front feet."""
    hit = HITS[name] - .04                                                    # the arms' springs come after the keys
    trunk = dict(z=[(0, 0), (.22, -.05), (.28, -.05), (hit, .09), (.54, .09), (T - .10, 0)], y=[(0, 0), (.22, .02), (.28, .02), (hit, -.02), (.54, -.02), (T - .12, 0)],
                 pitch=[(0, 0), (.22, 3), (.28, 3), (hit, -3), (.54, -3), (T - .12, 0)], head=[(0, 0), (.22, 9), (.28, 9), (hit, -9), (.54, -9), (T - .12, 0)],
                 tail=[(0, 0), (.24, -8), (.32, -7), (hit + .06, 9), (.62, 7), (T - .06, 0)], tail_curl=[(0, 0), (.25, -14), (.54, 6), (T - .06, 0)])
    for s, d in (("l", 0), ("r", .025)):
        trunk |= arm(s, dict(out=[(0, 0), (.22 + d, 11), (.28 + d, 12), (hit + d, -18), (.54, -19), (.80, -4), (T - .04, 0)], up=[(0, 0), (.20, 26), (.29, 25), (hit, -4 + 3 * (d > 0)), (.54, -5 + 3 * (d > 0)), (T - .08, 0)],
                             fold=[(0, 0), (.21, 12), (.29, 13), (hit + d, -10), (.54, -9), (.80, 9), (T - .04, 0)], open=[(0, 0), (.20, 34), (hit - .035 + d, 36), (hit + .015 + d, -8), (.62, -8), (.90, 4), (T - .04, 0)]))
    return over(rig, gait, name, T, trunk, [dict(kind="exhale", at=.24, strength=.7), dict(kind="blow", at=HITS[name], strength=1.0)], TIGHT)


def sting_over(rig, gait, name, T=1.45):
    """The tail comes up from far behind and stabs over rider and head in one long whip, and is out again at once: whoever is hit goes by at a run."""
    hit, was = HITS[name] - .04, held_in(rig, gait)
    back, curl = was["tail"], was.get("tail_curl", 0)                                # where that gait carries its tail; from there it goes back, and over to where it stabs
    far = min(back - 6, -24)
    trunk = dict(z=[(0, 0), (.26, -.05), (.36, -.06), (hit, .10), (.70, .10), (T - .16, 0)], y=[(0, 0), (.26, .02), (.36, .02), (hit, -.03), (.70, -.03), (T - .16, 0)],
                 pitch=[(0, 0), (.26, 3), (.36, 3.5), (hit, -5), (.70, -5), (.94, -1), (T - .16, 0)], head=[(0, 0), (.30, 7), (.40, 7), (hit, -9), (.70, -9), (T - .16, 0)],
                 tail=[(0, 0), (.24, far - back), (.34, far - back), (hit - .11, -back), (.72, -back), (.96, -.4 * back), (T - .08, 0)],
                 tail_stab=[(0, 0), (.24, -16), (.34, -20), (hit - .11, STAB_RUN), (.70, STAB_RUN), (.78, 90), (1.02, 6), (1.18, -4), (T - .06, 0)],
                 tail_curl=[(0, 0), (.24, 28 - curl), (.34, 30 - curl), (hit - .11, -curl), (.64, -curl), (.67, 6 - curl), (.70, -curl), (.82, -48 - curl), (.92, -40 - curl), (1.18, 6), (T - .06, 0)])
    for s, d in (("l", 0), ("r", .02)):
        trunk |= arm(s, dict(out=[(0, 0), (.28 + d, 4), (.42, 4), (hit + d, 5), (.72, 5), (T - .12, 0)], up=[(0, 0), (.28 + d, 13), (.42, 13), (hit, 15), (.72, 15), (T - .12, 0)],
                             fold=[(0, 0), (.28, 12), (.42, 14), (hit, 3), (.72, 5), (T - .06, 0)], open=[(0, 0), (.26, 22), (.46, 27), (.72, 20), (1.05, 4), (T - .06, 0)]))
    c = over(rig, gait, name, T, trunk, [dict(kind="exhale", at=.28, strength=.7), dict(kind="blow", at=HITS[name], strength=1.0)], STABS)
    longer(rig, c.frames, lambda t: .12 * bump(t, .36, hit - .02, .72, .94))
    return c


def covered(rig, gait):
    """Where arms and head are behind the guard in that gait: {field: degrees}. Standing, the front is raised; in a gait it isn't, so the arms make up for it, and for the run's nodding."""
    at = {f: q[0][1] for s in "lr" for f, q in arm(s, {n: [(0, v)] for n, v in SHIELD[s].items()}).items()}
    lean = GUARD["pitch"] - held_in(rig, gait).get("pitch", 0) + (3 if gait == "gallop" else 0)
    return at | {f: at[f] + lean for f in ("arm_l", "arm_r")} | {"head": GUARD["head"]}


def guard_over(rig, gait, name, side=0):
    """Key held and it goes on running: the gait itself, but the claws stand up before the head. As long as the gait's own clip and in step with it, so that arms and head of this one take the place
    of the gait's and still hang on a trunk that moves. The graph's fade between the two, both in step, is the way up into the guard and down again. The legs and the tail of this clip nobody sees."""
    g, was, strides = gaits.gait(rig, gait), held_in(rig, gait), kit_clips.STRIDES
    if side:
        g = turning.round_a_turn(g, gait, side)
    plain, at, T = g.body, covered(rig, gait), g.T * strides
    calm = kit_clips.alive(rig, 100 * (list(rig.animal["gaits"]).index(gait) + 1))

    def body(ph, b):
        plain(ph, b)
        for f, v in at.items():
            setattr(b, f, v + (.5 if f.startswith("arm") else 1) * (getattr(b, f, 0) - was.get(f, 0)))

    def wanders(t, ph, b, T):
        keep = {f: getattr(b, f) for f in at}
        calm(t, ph, b, T)
        w = 2 * math.pi * t / T
        for f, v in keep.items():
            setattr(b, f, v)
        for f, v in dict(arm_l=1.8 * math.sin(w + .6), arm_r=1.8 * math.sin(w + 2.8), finger_l=3 * math.sin(2 * w), finger_r=3 * math.sin(2 * w + 2)).items():
            setattr(b, f, getattr(b, f) + v)
    g.body = body
    c = kit_gait_clip(rig, name, g, strides, Style(), wanders, start=gaits.starts(rig, gait), loose=tight(TIGHT))
    jaws(rig, c.frames, chews(T, 4, 1.0))
    return c


def guard_hit_over(rig, T=.60):
    """Something strikes the claws while it runs or walks: they give, the front dips back, and they are up again. Added to the guard; begins and ends as `guard_held`."""
    base = held_in(rig, "gallop") | covered(rig, "gallop")
    table, back = {k: [(0, v), (T, v)] for k, v in base.items()}, [(0, 0), (.09, 1), (.20, .55), (.38, -.10), (T - .08, 0)]
    for f, v in (("z", -.08), ("y", -.03), ("pitch", 3), ("head", 4), ("arm_l", -7), ("arm_r", -5), ("arm_l_yaw", 4), ("arm_r_yaw", -4), ("yaw", 1.5)):
        table[f] = [(t, base.get(f, 0) + v * k) for t, k in back]
    c = act_clip(rig, "guard_hit_run", Act(rig, T, keys(rig, table), home(rig), soft=.014), False, Style(), moments=[dict(kind="grunt", at=.06, strength=.6)], loose=tight(TIGHT))
    return ends_as_it_began(rig, c, T)


def guards_over(rig):
    out = {f"guard_{g}{w}": (lambda k=k, g=g, w=w, s=s: guard_over(rig, k, f"guard_{g}{w}", s)) for g, k in GAITS for w, s in (("", 0), ("_left", 1), ("_right", -1))}
    return out | {"guard_hit_run": lambda: guard_hit_over(rig), "guard_held": lambda: Clip("guard_held", [guard_hit_over(rig).frames[0]] * 2, True, [{}, {}])}


def held_pose(rig, gait, name, blow):
    """How the blows over that gait begin and end."""
    first = claws_over(rig, gait, blow).frames[0]
    return Clip(name, [first, first], True, [{}, {}])


def clips(rig):
    return {"guard_up": lambda: guard_up(rig), "guard": lambda: guard(rig), "guard_hit": lambda: guard_hit(rig), "guard_down": lambda: guard_down(rig), "death": lambda: death(rig),
            "sting_ready": lambda: sting_ready(rig), "sting_strike": lambda: cut(sting(rig, warns=True), "sting_strike", round(READY * 60)),
            "sting_strike_miss": lambda: goes_on(cut(sting_miss(rig, warns=True), "sting_strike_miss", round(READY * 60)), sting(rig, warns=True).frames[round(READY * 60)]),
            "sting_miss": lambda: sting_miss(rig), "sting_stuck": lambda: sting_stuck(rig), "sting_hold": lambda: sting_hold(rig), "sting_free": lambda: sting_free(rig), "stab_left": lambda: stab(rig, "l"), "stab_right": lambda: stab(rig, "r"), "stay": lambda: stay(rig),
            "lie_down": lambda: lie_down(rig), "lie": lambda: lie(rig), "get_up": lambda: get_up(rig),
            **{f"{b}_{g}": (lambda make=make, b=b, g=g, k=k: make(rig, k, f"{b}_{g}")) for b, make in (("claws", claws_over), ("sting", sting_over)) for g, k in GAITS},
            **{f"{g}_held": (lambda g=g, k=k: held_pose(rig, k, f"{g}_held", f"claws_{g}")) for g, k in GAITS}, **guards_over(rig),
            "idle": lambda: idle(rig), "idle_look": lambda: idle_look(rig), "alert": lambda: alert(rig), "claw_left": lambda: claw(rig, "l", "claw_left"), "claw_right": lambda: claw(rig, "r", "claw_right"), "claws": lambda: claws(rig), "sting": lambda: sting(rig)}
