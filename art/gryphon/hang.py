# SPDX-License-Identifier: MIT
"""What the gryphon's four feet and its tail do in the air on top of its flight clips, which stay as they are:

  python3 art/gryphon/hang.py            writes gryphon-hang-clips.glb and gryphon-hang.made.json (their seconds, and the layers that show them) beside gryphon-clips.glb in packs/heights; then
  python3 art/kit/game.py --pack packs/heights gryphon

Two kinds of clips, and both only turn joints, so no hip, shoulder or tail root ever leaves the body. The graph adds them (out = clip * still^-1 * this), measured from `hang_still`.
  hang_*    poses for the two late numbers of the mod (src/HindLegs.cs): how everything hangs in a turn, in a climb, in a dive. They lie over all states and are always on, so that a change of look never tears the tail out of its swing.
            Four layers share them, each a little later than the one before it: two feet, the other two and the tail's middle, then the rest of the tail in two pieces, its end last.
  stirs_*   what goes on within one look: each wing beat runs as a wave through legs and tail, and each foot has a slow way of its own. A loop is several loops of its look long, so that nothing comes round with every beat; under a
            link one that is as long as the link takes everything over from the one look into the other, foot after foot, the tail from its root to its end.
Degrees. A turn is + when what hangs on the joint goes back and up (about the body's x), `side` + to its left, a tail's `up` and `side` alike, `grip` + when the talons close."""
import copy
import json
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [p for p in (str(HERE), str(HERE.parent)) if p not in sys.path]
import flown  # noqa: E402
import shape  # noqa: E402
from flown import FPS, back, times, unit  # noqa: E402
from kit import glb, make  # noqa: E402

FILE, KEYS = "gryphon-hang-clips", 30                                          # keys a second
FAR = 1.25                                                                     # how far the late numbers go past the body's own (hind_legs.far)
CHAIN = dict(lf=("upper_arm_L", "forearm_L", "forefoot_L", "f_toe_L"), rf=("upper_arm_R", "forearm_R", "forefoot_R", "f_toe_R"), lh=("thigh_L", "lower_leg_L", "hind_foot_L", "r_toe_L"), rh=("thigh_R", "lower_leg_R", "hind_foot_R", "r_toe_R"))
PARTS = ("swing", "mid", "low", "toe")                                         # the turns of these four; `side` is the first one's too
TAIL = [f"tail_{i:03d}" for i in range(1, 13)]
TALONS = {k: [f"talon_{n}_{i}_{s}" for n, *_ in shape.TALONS for i in (1, 2, 3)] for k, s in (("lf", "L"), ("rf", "R"))}
PADS = {k: [f"r_toe_out_{s}", f"r_toe_in_{s}"] for k, s in (("lh", "L"), ("rh", "R"))}
JOINTS = [j for k, c in CHAIN.items() for j in (*c, *TALONS.get(k, ()), *PADS.get(k, ()))] + TAIL
SHUTS = dict(front=(1.0, 1.25, .8), back=(1.1, 1.0, .7))                       # how much of `grip` each joint of a toe takes
TAU, D = 2 * math.pi, dict
smooth = lambda t, a, b: (lambda u: u * u * (3 - 2 * u))(np.clip((np.asarray(t, float) - a) / (b - a), 0, 1))
bump = lambda t, a, top, b: smooth(t, a, top) * (1 - smooth(t, top, b))

# ------------------------------------------------------------------------------------------------------------------------- the answers: at 1 on either number
LEAN = D(                                                                      # to its right: everything swings to the outside, the inside foot is drawn up and shut, the outside one hangs and opens
    out=D(fore=D(side=21, swing=-13, mid=7, low=-16, grip=-22), hind=D(side=1, swing=-12, mid=-6, low=-8, toe=-8)),
    into=D(fore=D(side=9, swing=10, mid=-27, low=32, grip=26), hind=D(side=1, swing=1, mid=14, low=-6, toe=10)))
TURNS = (5.0, 5.5, 5.5, 5.0, 2.5, -1.0, -4.0, -6.5, -8.5, -9.5, -10.0, -10.0)  # the tail steers against it with its root, and its brush comes after, the other way
RISES = D(lf=D(swing=-13, mid=9, low=-8, grip=-20), rf=D(swing=-7, mid=13, low=-4, grip=-12), lh=D(swing=-24, mid=-8, low=-9, toe=-10), rh=D(swing=-15, mid=-15, low=-4, toe=-4))
RISES_TAIL = (-5.5, -5.0, -4.0, -2.5, -1.0, .5, 2.0, 3.0, 4.0, 4.5, 4.5, 4.0)
DIVES = D(lf=D(swing=12, mid=-17, low=16, grip=26), rf=D(swing=9, mid=-21, low=20, grip=30), lh=D(swing=27, mid=-20, low=24, toe=6), rh=D(swing=22, mid=-13, low=20, toe=10))
STRAIGHT, POINTS = .9, 5.0                                                     # in a dive: how much of the tail's bends goes, and how many degrees up it points then


def hangs(turn, climb):
    """The turns of every part for these two numbers."""
    x = {k: {} for k in (*CHAIN, "tail")}

    def give(k, q, w):
        for c, v in q.items():
            x[k][c] = x[k].get(c, 0.0) + v * w
    if turn:
        s, w = (1 if turn > 0 else -1), abs(turn)
        for k in CHAIN:
            out = (k[0] == "l") == (turn > 0)
            q = dict(LEAN["out" if out else "into"]["fore" if k[1] == "f" else "hind"])
            q["side"] *= s
            give(k, q, w)
        give("tail", D(side=np.array(TURNS) * s), w)
    if climb:
        for k, q in (RISES if climb > 0 else DIVES).items():
            give(k, q, abs(climb))
        give("tail", D(up=np.array(RISES_TAIL)) if climb > 0 else D(straight=STRAIGHT), abs(climb))
    return x


# ------------------------------------------------------------------------------------------------------------------------- the stirring: loops
# rounds: loops of the look in one of these; beat: metres a second squared of the trunk that count as one; of: how it is held against the clip, `goes` with each beat, `drifts` by itself (seconds of its two slow ways)
KEEP = D(lf=0.0, rf=.19, lh=.06, rh=.30)                                       # seconds each foot is later than the first
SIZE = D(lf=1.0, rf=.8, lh=1.0, rh=.78)
NONE = D(fore={}, hind={}, up=np.zeros(12), side=np.zeros(12), straight=0.0)
grows = lambda a, b, p=1.0: a + (b - a) * (np.arange(12) / 11) ** p
LOOKS = D(
    glide=D(rounds=4, beat=0, late=.10, drifts=D(fore=D(swing=13, side=7, mid=19, low=15, grip=26), hind=D(swing=15, side=12, mid=16, low=16, toe=18)), slow=(4.6, 2.9), sway=grows(1.2, 4.4), nod=grows(.5, 2.2), pace=(5.33, 3.2), step=.17),
    soar=D(rounds=2, beat=0, late=.12, drifts=D(fore=D(swing=13, side=7, mid=19, low=15, grip=26), hind=D(swing=15, side=12, mid=16, low=16, toe=18)), slow=(5.0, 3.4), sway=grows(1.3, 4.8), nod=grows(.6, 2.4), pace=(6.0, 4.0), step=.18),
    flap=D(rounds=4, beat=3.2, late=.10, goes=D(fore=D(swing=-9, mid=-8, low=-11, grip=-18), hind=D(swing=-9, mid=-11, low=13, toe=15)), drifts=D(fore=D(swing=6, side=4, mid=8, low=7, grip=12), hind=D(swing=6, side=6, mid=7, low=6, toe=7)), slow=(4.2, 2.8),
           wave=grows(1.2, 4.6), sway=grows(1.1, 4.2), nod=grows(0, 0), pace=(4.2, 2.8), step=.075),
    flap_hard=D(rounds=4, beat=4.5, late=.08, of=D(fore=D(swing=22, mid=-44, low=50, grip=26), hind=D(swing=19, mid=-13, low=20, toe=8)), straight=.35, goes=D(fore=D(swing=-7, mid=-8, low=-10, grip=-15), hind=D(swing=-8, mid=-8, low=12, toe=15)),
                drifts=D(fore=D(swing=4, side=3, mid=6, low=4, grip=8), hind=D(swing=4, side=5, mid=5, low=5, toe=6)), slow=(3.4, 2.27), wave=grows(1.4, 4.4), sway=grows(1.0, 3.6), nod=grows(0, 0), pace=(3.4, 2.27), step=.062),
    hover=D(rounds=8, beat=15, late=.07, of=D(fore=D(swing=-11, mid=4, low=-10, grip=-26), hind=D(swing=7, side=3)), up=grows(3.4, .8), goes=D(fore=D(swing=-2, mid=3, low=-3, grip=-5), hind=D(swing=-2, mid=-2.5, low=3, toe=4)), paddles=D(lh=2.93, rh=4.4),
            drifts=D(fore=D(swing=5, side=4, mid=8, low=7, grip=11), hind=D(swing=3, side=15, mid=0, low=0, toe=8)), slow=(4.4, 2.93), wave=grows(.5, 1.7), sway=grows(4.6, 7.8), nod=grows(1.0, 2.8), pace=(4.4, 2.93), step=.12),
    brake=D(rounds=4, beat=5, late=.07, of=D(fore=D(swing=-12, mid=2, low=-8, grip=-16), hind=D(swing=9, side=3, mid=-3, low=-4, toe=-8)), up=grows(.6, 2.6), goes=D(fore=D(swing=-3, mid=5, low=-6, grip=-9), hind=D(swing=-4, mid=-6, low=7, toe=9)),
            drifts=D(fore=D(swing=4, side=5, mid=6, low=6, grip=9), hind=D(swing=5, side=13, mid=7, low=6, toe=8)), slow=(2.4, 1.6), wave=grows(.8, 2.6), sway=grows(4.4, 7.0), nod=grows(0, 0), pace=(2.4, 1.6), step=.085),
    stoop=D(rounds=4, beat=0, late=.05, drifts=D(fore=D(swing=2, side=1.5, mid=3, low=3, grip=5), hind=D(swing=2.5, side=3, mid=3.5, low=5, toe=7)), slow=(3.2, 1.37), sway=grows(.3, 2.0), nod=grows(.3, 1.8), pace=(1.92, .96), step=.05))


def slow(L, seeds, seconds, right=False):
    """An even way that comes round after L seconds: two turns, as near as may be to these two times, never larger than 1. The right side comes about a quarter later, now more and now less: a pair is never in step and never one against the other."""
    a, b = (max(1, round(L / s)) for s in seconds)
    b += b == a
    p, q, u = np.random.default_rng(seeds).uniform(0, TAU, 3)
    late = lambda t: (1.5 + .45 * np.sin(TAU * t / L + q)) * right
    return lambda t: .62 * np.sin(TAU * a * t / L + p + late(t)) + .38 * np.sin(TAU * b * t / L + q + late(t)) * (1 + .5 * np.sin(TAU * t / L + u)) / 1.5


def drive(f, clip, loop):
    """What the beats of a clip do to its trunk: how hard it is thrown up, as a limb takes it that hangs softly on it, 1 at the most; seconds -> that."""
    W = f.stands(*f.clip(clip))
    y = (W[:, f.i["pelvis"], 1, 3] + W[:, f.i["spine_003"], 1, 3]) / 2
    n = len(y) - 1
    y = np.concatenate([y[:n]] * 4 + [y[:1]]) if loop else np.pad(y, 60, mode="edge")
    k = np.exp(-.5 * (np.arange(-24, 25) / 4) ** 2)
    a = np.gradient(np.gradient(np.convolve(np.pad(y, 24, mode="edge"), k / k.sum(), "valid")))
    a = sprung(a, *LIMB, 0.0)
    a = a[2 * n:3 * n + 1] if loop else a[60:-60]
    a = a / np.abs(a).max()
    at = np.arange(n + 1) / FPS
    return (lambda t: np.interp(np.mod(t, n / FPS), at, a)) if loop else (lambda t: np.interp(t, at, a, 0, 0))


def feet(k):
    return "fore" if k[1] == "f" else "hind"


LATER = D(swing=0.0, side=.02, mid=.09, low=.17, toe=.26, grip=.22)            # seconds a part comes after its hip or shoulder


def held(look, k, c):
    return LOOKS[look].get("of", NONE)[feet(k)].get(c, 0.0) * (1 if k in ("lf", "lh") else .86)


def loop(f, look, seconds):
    """{part: {turn: over time}} of a look's own long loop, and its times."""
    q = LOOKS[look]
    L = seconds * q["rounds"]
    t = np.arange(round(L * KEYS) + 1) / KEYS
    b = drive(f, D(soar="soar_left").get(look, look), True) if q["beat"] else lambda t: np.zeros(np.shape(t))
    x = {}
    for n, k in enumerate(CHAIN):
        x[k] = {}
        for m, c in enumerate(("swing", "side", "mid", "low", "toe", "grip")):
            v = np.full(len(t), float(held(look, k, c)))
            u = t - KEEP[k] - q["late"] - LATER[c]
            v += q.get("goes", NONE)[feet(k)].get(c, 0.0) * SIZE[k] * b(u)
            v += q["drifts"][feet(k)].get(c, 0.0) * slow(L, (n // 2, m // 2, 7), q["slow"], k[0] == "r")(u - .5 * LATER[c])
            x[k][c] = v
        if k in q.get("paddles", {}):                                            # each paw treads by itself, slowly, and rests in between
            a = max(1, round(L / q["paddles"][k]))
            rests = .62 + .38 * np.sin(TAU * t / L + (1.0 if k == "lh" else 3.6))
            for c, v, o in (("swing", 11, 0), ("mid", 15, 1.25), ("low", 12, 2.3), ("toe", 13, 3.0)):
                x[k][c] = x[k][c] + v * SIZE[k] * rests * np.sin(TAU * a * t / L - o + (0 if k == "lh" else 2.2))
    late = q["step"] * np.arange(12)
    one, two = slow(L, (21,), q["pace"]), slow(L, (22,), q["pace"][::-1])
    x["tail"] = D(side=np.stack([a * one(t - d) for a, d in zip(q["sway"], late)], 1),
                  up=np.stack([o + a * two(t - d) - w * b(t - q["late"] - d) for o, a, w, d in zip(q.get("up", np.zeros(12)), q["nod"], q.get("wave", np.zeros(12)), late)], 1), straight=np.full(len(t), q.get("straight", 0.0)))
    if look in ("glide", "soar"):                                                 # now and then something of its own: it stretches the toes of one foot, and later of the other; the brush flicks
        for k, at in (("lf", .20), ("rf", .66)):
            s = bump(np.mod(t - at * L, L), 0, .55, 1.7)
            for c, v in (("grip", -34), ("mid", 11), ("low", -13), ("swing", -8)):
                x[k][c] = x[k][c] + v * s
        for k, at in (("rh", .42), ("lh", .90)):
            s = bump(np.mod(t - at * L, L), 0, .6, 1.9)
            for c, v in (("swing", 10), ("mid", -10), ("low", 15), ("toe", 12)):
                x[k][c] = x[k][c] + v * s
        for at, s in ((.31, 1), (.78, -1)):
            for j in range(4, 12):
                u = np.mod(t - at * L - .07 * (j - 4), L)
                x["tail"]["side"][:, j] += s * (j - 3) * .95 * (bump(u, 0, .22, .5) - bump(u, .3, .62, 1.1))
    for part in x.values():
        for v in part.values():
            v[-1] = v[0]
    return x, t


# ------------------------------------------------------------------------------------------------------------------------- the stirring: links
SPRING = D(swing=(6.5, .42), side=(6.0, .40), mid=(7.5, .45), low=(8.5, .45), toe=(9.5, .5), grip=(10.0, .6))      # how each part goes over: stiffness, damping
TAIL_SPRING = (8.0, .42)
LIMB = (9.0, .6)                                                               # how softly a limb takes the beats
# from, into: looks; at: seconds when the feet begin to go over; does: (part, turn, degrees, begins, most, over): what the moment itself does to them; whip: the same for a wave that runs down the tail
LINKS = D(
    harder=D(a="flap", b="flap_hard", at=.42, beat=4.2, does=[("hind", "swing", -8, .0, .42, .95), ("hind", "mid", 10, .05, .46, 1.0), ("hind", "low", -6, .1, .5, 1.05), ("fore", "swing", -8, .0, .4, .9), ("hind", "swing", 5, .6, 1.05, 1.8), ("hind", "low", 7, .7, 1.15, 1.9)],
             whip=[("up", -3.4, 0, .22, .5), ("up", 4.4, .4, .7, 1.15)]),
    easier=D(a="flap_hard", b="flap", at=.30, beat=4.0, does=[("hind", "swing", -5, .4, .9, 1.5)], whip=[("up", -1.4, .3, .6, 1.0)]),
    surge_up=D(a="flap", b="flap", at=0, beat=6.5, does=[("hind", "swing", -14, .06, .5, 1.0), ("hind", "mid", -9, .1, .55, 1.05), ("fore", "swing", -13, .16, .5, .95), ("fore", "mid", 13, .2, .55, 1.0), ("fore", "grip", -22, .22, .6, 1.05), ("hind", "swing", 7, .66, 1.08, 1.6), ("hind", "low", 9, .72, 1.14, 1.6)],
               whip=[("up", -4.6, .1, .34, .62), ("up", 5.0, .45, .74, 1.1)]),
    hover_off=D(a="hover", b="flap", at=.45, beat=13, does=[("hind", "swing", -10, .1, .5, .95), ("hind", "mid", 11, .12, .55, 1.0), ("hind", "swing", 14, .75, 1.2, 1.9), ("hind", "low", 12, .85, 1.3, 2.0)], whip=[("up", -2.6, .1, .45, .85), ("up", 3.2, .7, 1.1, 1.6)]),
    rein_in=D(a="glide", b="brake", at=.28, beat=5, does=[("fore", "swing", -11, .4, .85, 1.45), ("fore", "grip", -16, .45, .9, 1.5), ("hind", "swing", -12, .5, .98, 1.6), ("hind", "side", 0, 0, 1, 2)], whip=[("up", -4.2, .12, .5, .95), ("up", 2.6, .7, 1.1, 1.55)]),
    tuck=D(a="glide", b="stoop", at=.1, beat=0, does=[("fore", "mid", -10, .12, .5, 1.1), ("fore", "grip", 16, .12, .5, 1.2), ("hind", "mid", 13, .1, .42, .9), ("hind", "swing", 10, .5, .9, 1.5), ("hind", "low", 12, .55, .98, 1.6)], whip=[("up", 3.4, .05, .36, .75), ("up", -1.7, .5, .8, 1.2)]),
    unfurl=D(a="stoop", b="glide", at=.35, beat=0, does=[("hind", "swing", -13, .25, 1.05, 1.98), ("hind", "mid", -7, .35, 1.15, 1.98), ("fore", "swing", -9, .25, .95, 1.9), ("fore", "mid", 8, .3, 1.0, 1.95), ("fore", "grip", -14, .4, 1.1, 1.98)], whip=[("up", -3.8, .15, .62, 1.1), ("up", 2.6, .8, 1.2, 1.7)]),
    hit_air=D(a="flap", b="flap", at=0, beat=5, does=[("hind", "swing", -16, 0, .14, .5), ("hind", "mid", 15, 0, .16, .55), ("fore", "swing", -13, 0, .12, .45), ("fore", "grip", -26, 0, .12, .6), ("hind", "swing", 10, .35, .62, 1.1)], whip=[("up", 5.0, 0, .13, .32), ("up", -4.2, .24, .45, .8), ("side", 3.4, .1, .3, .7)]),
    roll_left=D(a="glide", b="glide", at=0, beat=0, does=[("hind", "out", 17, .08, .45, 1.05), ("fore", "out", 11, .08, .42, 1.0), ("hind", "mid", 9, .1, .45, 1.05), ("fore", "grip", 18, .05, .35, 1.0)], whip=[("side", -4.4, .05, .34, .72), ("side", 4.0, .45, .78, 1.2)]),
    roll_right=D(a="glide", b="glide", at=0, beat=0, does=[("hind", "out", 17, .08, .45, 1.05), ("fore", "out", 11, .08, .42, 1.0), ("hind", "mid", 9, .1, .45, 1.05), ("fore", "grip", 18, .05, .35, 1.0)], whip=[("side", 4.4, .05, .34, .72), ("side", -4.0, .45, .78, 1.2)]))
TWICE = D(surge_again="surge_up", hit_air_again="hit_air")


def sprung(goal, w, z, first):
    """A weight on a spring goes after `goal`, 60 steps a second; it begins where it is at `first`, at rest."""
    x, v, h, out = float(first), 0.0, 1 / FPS / 4, np.empty(len(goal))
    for i, g in enumerate(goal):
        out[i] = x
        for _ in range(4):
            v = (v + h * w * w * (g - x)) / (1 + 2 * z * w * h + w * w * h * h)
            x += h * v
    return out


def link(f, name, seconds, over_at):
    """What goes over from the one look into the other, over the clip of that link; `over_at`: seconds when the game lets the next look begin, while this one fades."""
    q = LINKS[name]
    fine = np.arange(round(seconds * FPS) + 1) / FPS
    b = drive(f, name, False) if q["beat"] else lambda t: np.zeros(np.shape(t))
    A, B = LOOKS[q["a"]], LOOKS[q["b"]]
    # what the next look's own loop will do from its beginning on comes in before, so that nothing jolts where the one becomes the other
    y, at = loop(f, q["b"], (len(f.clip(q["b"])[0]) - 1) / FPS)
    comes = smooth(fine, .35 * over_at, over_at)
    then = lambda v: np.interp(np.mod(fine - over_at, at[-1]), at, v)
    none, x = np.zeros(12), {}
    for k in CHAIN:
        x[k] = {}
        for c in ("swing", "side", "mid", "low", "toe", "grip"):
            d = KEEP[k] * 1.1 + .5 * LATER[c]
            goal = held(q["a"], k, c) + (held(q["b"], k, c) - held(q["a"], k, c)) * smooth(fine - d, q["at"], q["at"] + .5)
            for who, what, deg, start, top, end in q["does"]:
                if who == feet(k) and (what == c or what == "out" and c == "side"):
                    goal = goal + deg * (SIZE[k] if what != "out" else (1 if k[0] == "l" else -1)) * bump(fine - d, start, top, end)
            beats = A.get("goes", B.get("goes", NONE))[feet(k)].get(c, 0.0) * SIZE[k] * b(fine - KEEP[k] - LATER[c] - .04)
            x[k][c] = sprung(goal, *SPRING[c], goal[0]) + beats * (1 - comes) + comes * (then(y[k][c]) - held(q["b"], k, c))
    of = [e.get("up", none) for e in (A, B)]
    wave = A.get("wave", B.get("wave", none))
    up, side = [], []
    for j in range(12):
        d = (.062 + .012 * (q["beat"] == 0)) * j
        for what, to in (("up", up), ("side", side)):
            goal = np.zeros(len(fine)) + (of[0][j] + (of[1][j] - of[0][j]) * smooth(fine - d, q["at"], q["at"] + .5) if what == "up" else 0)
            for who, deg, start, top, end in q["whip"]:
                if who == what:
                    goal = goal + deg * (.55 + .75 * j / 11) * bump(fine - d, start, top, end)
            v = sprung(goal, *TAIL_SPRING, goal[0])
            if what == "up":
                v = v - wave[j] * b(fine - .04 - d) * (1 - comes) - comes * of[1][j]
            to.append(v + comes * then(y["tail"][what][:, j]))
    s = [e.get("straight", 0.0) for e in (A, B)]
    x["tail"] = D(up=np.stack(up, 1), side=np.stack(side, 1), straight=sprung(s[0] + (s[1] - s[0]) * smooth(fine, q["at"], q["at"] + .55), 6, .7, s[0]))
    pick = round(FPS / KEYS)
    return {k: {c: v[::pick] for c, v in q.items()} for k, q in x.items()}, fine[::pick]


# ------------------------------------------------------------------------------------------------------------------------- onto the joints
def about(axis, deg):
    """The turn of so many degrees (one each, or one for each picture) about a joint's own axis."""
    a = np.radians(np.asarray(deg, float))[..., None] / 2
    return np.concatenate([np.sin(a) * axis, np.cos(a)], -1)


class Body:
    """The axes about which each joint turns, in the joint itself. Hinges stay hinges however the leg hangs, so they are taken once, from the level glide."""

    def __init__(self, files, model):
        self.f = files
        T, Q = files.clip("glide")
        W = files.stands(T, Q)
        self.still = unit(Q[0])
        doc, blob = glb.read(model)
        skin = doc["skins"][0]
        rest = {doc["nodes"][j]["name"]: np.linalg.inv(m) for j, m in zip(skin["joints"], glb.numbers(doc, blob, skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1))}
        R = lambda j: W[0, files.i[j], :3, :3]
        P = lambda j: W[0, files.i[j], :3, 3]
        own = lambda j, a: R(j).T @ (np.asarray(a, float) / np.linalg.norm(a))
        X = np.array([1.0, 0, 0])
        self.turn, self.side, self.toes = {}, {}, {}
        for k, c in CHAIN.items():
            for j in c:
                self.turn[j] = own(j, X)
            self.side[c[0]] = own(c[0], np.cross(P(c[-1]) - P(c[0]), X))
        for i, j in enumerate(TAIL):
            d = P(TAIL[min(i + 1, 11)]) - P(TAIL[min(i, 10)])
            self.turn[j], self.side[j] = own(j, X), own(j, np.cross(d, X))
        for k, joints in TALONS.items():
            s, palm = (1 if k[0] == "l" else -1), CHAIN[k][-1]
            M = R(palm) @ rest[palm][:3, :3].T
            for (n, deg, *_), three in zip(shape.TALONS, zip(*[iter(joints)] * 3)):
                a = math.radians(deg)
                axis = M @ np.cross([0, 1.0, 0], [math.sin(a) * s, 0, math.cos(a)])
                for j, share in zip(three, SHUTS["back" if n == "back" else "front"]):
                    self.toes[j] = (own(j, axis), share)
        for k, joints in PADS.items():
            for j in joints:
                self.toes[j] = (own(j, X), .55 if "out" in j else .35)
        # the bends of the tail between its joints that a dive takes out, as degrees up for each joint: from its glide downhill
        Wd = files.stands(*files.clip("glide_dive"))[0]
        p = np.array([Wd[files.i[j], :3, 3] for j in TAIL])
        d = np.diff(p, axis=0)
        el = np.degrees(np.arctan2(d[:, 1], -d[:, 2]))
        el = np.r_[el, el[-1]]
        want = POINTS - el
        self.straight = np.diff(np.r_[0, want])

    def pose(self, x, n):
        """Turns of all JOINTS for n pictures: what is added to a clip."""
        out = {}
        for k, c in CHAIN.items():
            q = x[k]
            for j, part in zip(c, PARTS):
                r = about(self.turn[j], np.broadcast_to(q.get(part, 0.0), (n,)))
                if part == "swing":
                    r = times(r, about(self.side[j], np.broadcast_to(q.get("side", 0.0), (n,))))
                out[j] = r
            for j in TALONS.get(k, ()):
                axis, share = self.toes[j]
                out[j] = about(axis, np.broadcast_to(q.get("grip", 0.0), (n,)) * share)
            for j in PADS.get(k, ()):
                axis, share = self.toes[j]
                out[j] = about(axis, np.broadcast_to(q.get("toe", 0.0), (n,)) * share)
        q = x["tail"]
        full = lambda v: np.broadcast_to(np.asarray(v, float), (n, 12))
        up = full(q.get("up", 0.0)) + np.broadcast_to(np.asarray(q.get("straight", 0.0), float), (n,))[:, None] * self.straight
        side = full(q.get("side", 0.0))
        for i, j in enumerate(TAIL):
            out[j] = times(about(self.turn[j], up[:, i]), about(self.side[j], side[:, i]))
        return np.stack([out[j] for j in JOINTS], 1)


# ------------------------------------------------------------------------------------------------------------------------- the file and the graph
HALF, YET = .5, .34                                                            # at half a climb or dive this much of it shows: from the one into the other the tail turns round, and it does that softly
RISING = {-1: "_dive", -HALF: "_dips", 0: "", HALF: "_lifts", 1: "_climb"}
CORNERS = {(x, y): "hang" + {-1: "_left", 0: "", 1: "_right"}[x] + RISING[y] + ("" if x or y else "_still") for x in (-1, 0, 1) for y in RISING}
# who comes when: seconds that each of these is behind the late numbers (the game's own smoothing)
WAITS = (("hang", .09, [*CHAIN["lf"], *TALONS["lf"], *CHAIN["rh"], *PADS["rh"], *TAIL[:3]]), ("hang_later", .17, [*CHAIN["rf"], *TALONS["rf"], *CHAIN["lh"], *PADS["lh"], *TAIL[3:6]]), ("hang_tail", .25, TAIL[6:9]), ("hang_brush", .38, TAIL[9:]))


def made(files, model, roles):
    """{clip: (seconds of its keys, turns to add for each of JOINTS)}, and which loops"""
    body, out = Body(files, model), {}
    for (x, y), name in CORNERS.items():
        out[name] = (np.array([0.0, 1.0]), np.repeat(body.pose(hangs(x * FAR, math.copysign(YET, y) if abs(y) == HALF else y * FAR), 1), 2, 0), True)
    length = lambda n: (len(files.clip(n)[0]) - 1) / FPS
    for look in LOOKS:
        x, t = loop(files, look, length(D(soar="soar_left").get(look, look)))
        out["stirs_" + look] = (t, body.pose(x, len(t)), True)
    for name in LINKS:
        x, t = link(files, name, length(name), roles[name]["go_over_at"])
        out["stirs_" + name] = (t, body.pose(x, len(t)), False)
    return body, out


def write(files, body, clips, path):
    """A file of clips with the skeleton and only the joints that are turned here."""
    doc = {"asset": {"version": "2.0", "generator": "art/gryphon/hang.py"}, "scene": 0, "scenes": [{"nodes": [i for i, u in enumerate(files.up) if u < 0]}], "nodes": copy.deepcopy(files.nodes)}
    src, blob, _ = next(iter(files.at.values()))
    buf, views, acc = bytearray(), [], []

    def put(x, code, kind, **more):
        raw = x.tobytes()
        views.append(D(buffer=0, byteOffset=len(buf), byteLength=len(raw)))
        acc.append(D(bufferView=len(views) - 1, componentType=code, count=len(x), type=kind, **more))
        buf.extend(raw)
        buf.extend(b"\0" * (-len(buf) % 4))
        return len(acc) - 1
    skin = copy.deepcopy(src["skins"][0])
    skin["inverseBindMatrices"] = put(np.array(glb.numbers(src, blob, skin["inverseBindMatrices"]), "<f4"), 5126, "MAT4")
    doc["skins"], doc["animations"] = [skin], []
    still = np.stack([body.still[files.i[j]] for j in JOINTS])
    for name, (t, add, _) in clips.items():
        q = times(np.broadcast_to(still, add.shape), add)
        s = np.sign((q[1:] * q[:-1]).sum(-1, keepdims=True))
        q[1:] *= np.cumprod(np.where(s == 0, 1, s), 0)
        T = t.astype("<f4")
        when = put(T, 5126, "SCALAR", min=[float(T[0])], max=[float(T[-1])])
        ends = put(T[[0, -1]], 5126, "SCALAR", min=[float(T[0])], max=[float(T[-1])])
        a = D(name=name, samplers=[], channels=[])
        for k, j in enumerate(JOINTS):
            flat = np.ptp(q[:, k], axis=0).max() < 1e-6
            v = q[[0, -1], k] if flat else q[:, k]
            a["samplers"].append(D(input=ends if flat else when, output=put(np.round(np.clip(v, -1, 1) * 32767).astype("<i2"), 5122, "VEC4", normalized=True), interpolation="LINEAR"))
            a["channels"].append(D(sampler=len(a["samplers"]) - 1, target=D(node=files.i[j], path="rotation")))
        doc["animations"].append(a)
    doc["bufferViews"], doc["accessors"] = views, acc
    path.parent.mkdir(parents=True, exist_ok=True)
    glb.write(path, doc, bytes(buf))


def layers():
    """The layers as in blocks/animations.json."""
    by = lambda n, wait, row: {"blend": {"input": n, "circular": False, "smoothing": wait, "clips": row}}
    add = D(mode="additive", reference="hang_still")
    row = lambda x, wait: by("legs_climb", wait, {f"{y if abs(y) == HALF else y * FAR:g}": CORNERS[x, y] for y in RISING})
    out = [D(name="stirs", **add, bones=list(JOINTS), states={**{n: D(clip="stirs_" + n, loop=True, blendCurve="SmoothStep") for n in LOOKS}, **{n: D(clip="stirs_" + TWICE.get(n, n), loop=False, blendCurve="SmoothStep") for n in (*LINKS, *TWICE)}})]
    return out + [D(name=n, **add, bones=list(bones), loop=True, **by("legs_turn", wait, {f"{x * FAR:g}": row(x, wait) for x in (-1, 0, 1)})) for n, wait, bones in WAITS]


def main():
    pack = flown.PACK
    folder = pack / "models" / "mounts" / "gryphon"
    files = flown.Files(folder / "gryphon-clips.glb")
    body, clips = made(files, folder / "gryphon.glb", json.loads((pack / "mounts" / "gryphon.json").read_text())["parts"]["flies"]["looks"]["roles"])
    write(files, body, clips, folder / f"{FILE}.glb")
    made_ = D(comment="Made by art/gryphon/hang.py: change it there and run it again.", key="gryphon", seconds={n: round(float(t[-1]), 4) for n, (t, *_) in sorted(clips.items())}, layers=layers())
    (folder / "gryphon-hang.made.json").write_text(make.written(made_) + "\n", encoding="utf-8")
    print(f"{len(clips)} clips, {(folder / f'{FILE}.glb').stat().st_size / 1e6:.2f} MB")


if __name__ == "__main__":
    main()
