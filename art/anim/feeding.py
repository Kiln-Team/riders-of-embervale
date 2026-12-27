# SPDX-License-Identifier: MIT
"""A wild horse eats out of somebody's open hand: one meal, 4.5 s. The horse stands; the player takes one small step ahead and back.

  eat_hand   the horse: ears forward, it stretches its neck, stops a hand's breadth away and smells, takes the food with its lips, and chews with the head coming up
  feed       the player: an open hand held out to the front and to the right, palm up; the arm gives a little under the lips, and goes down again

The player stands AWAY metres before the middle of the horse and faces it. HAND is where the horse's lips go, in its own space; they are brought to that point by the neck itself (`stretched`),
so another height of the hand is one number here. PALM is where the player holds the food, from their own place: well out to the right, beside the shoulder, or whoever looks from behind them, as
the game's camera does, sees nothing of it but a back. For the two to meet, the horse looks a little past the player, by ASIDE degrees: its middle stays straight before them.
Both begin and end as they stand."""
import math

import numpy as np

import follow
import rig as R
from act import Act
from rig import bump, smooth

TAU = 2 * math.pi
T = 4.5
PALM = (.500, 1.300, .660)                                    # the middle of the open hand, from where the player stands: to the right, up, ahead
HAND = np.array([.075, 1.322, 2.52])                          # the lips on it, in the horse's space (x to its left); other animals reach for the same place (art/leopard/tame.py)
AWAY = PALM[2] + math.sqrt(HAND[0] ** 2 + HAND[2] ** 2 - PALM[0] ** 2)                                                    # 3.131: "comes_to" in mounts/*.json
ASIDE = math.degrees(math.asin(PALM[0] / math.hypot(HAND[0], HAND[2])) - math.atan2(HAND[0], HAND[2]))                    # 9.7: so far beside the player it looks, to its own left: past their right shoulder
SMELLS, TAKES, LAST, UP = .85, 1.25, 3.05, 4.05               # seconds: the muzzle waits, the lips are on the hand, they leave it, the head is up
BITES = (1.45, 1.95, 2.50, 2.95)
NAMES = ("eat_hand",)


def lips(rig):
    """The point between the lips, at rest: the foremost and lowest of what the skull and the jaw carry."""
    if not hasattr(rig, "lips"):
        nose, chin = (rig.p["nose_L"] + rig.p["nose_R"]) / 2, rig.p["jaw_001"]
        rig.lips = np.array([0.0, nose[1] * .35 + chin[1] * .65 - .130, max(nose[2], chin[2]) - .055])
    return rig.lips


def stretched(rig, b, point, rounds=12):
    """What neck and head have to do beyond `b` so that the lips are at `point` (up and ahead; the side is the neck's turn)."""
    x = np.zeros(3)
    tip = lips(rig)

    def miss(x):
        c = R.Trunk(**{k: getattr(b, k) for k in R.Trunk.FIELDS})
        c.neck += x[0]
        c.head += x[1]
        c.neck_yaw += x[2]
        _, fr = R.pose_trunk(rig, c)
        return R.at(fr["head"], tip) - point
    for _ in range(rounds):
        e = miss(x)
        J = np.column_stack([(miss(x + d) - e) / .05 for d in np.eye(3) * .05])
        x = x - np.clip(np.linalg.lstsq(J, e, rcond=None)[0], -12, 12)
    return x, float(np.linalg.norm(miss(x)))


def eats(rig, cl):
    down = lambda t: .80 * smooth(t, .12, SMELLS) + .20 * smooth(t, SMELLS + .12, TAKES)      # it waits a hand's breadth off, and smells first
    away = lambda t: 1 - smooth(t, LAST, UP)
    low = lambda t: down(t) * away(t)
    keys = dict(neck=[(0, -2), (.16, 1.5), (SMELLS, -46), (TAKES, -54), (LAST, -54), (UP, -1), (T, -2)], head=[(0, 0), (.16, -2), (SMELLS, 25), (TAKES, 28), (LAST, 28), (UP, -2), (T, 0)],
                crest=[(0, 0), (SMELLS, -23), (LAST, -27), (UP, 1), (T, 0)], chest=[(0, 0), (SMELLS, -14), (LAST, -17), (UP - .1, 0), (T, 0)], pitch=[(0, 0), (SMELLS, -2.6), (LAST, -3.2), (UP - .1, 0), (T, 0)],
                z=[(0, 0), (TAKES, .110), (LAST, .120), (UP, .002), (T, 0)], y=[(0, 0), (TAKES, -.026), (LAST, -.030), (UP, 0), (T, 0)], x=[(0, .010), (2.0, -.006), (T, .010)], loin_roll=[(0, .4), (2.2, -1.2), (T, .4)])
    b = R.Trunk(**{k: v[3][1] if k in ("neck", "head") else v[2][1] for k, v in keys.items() if k not in ("x", "loin_roll")})
    b.y += cl.STAND
    fix, off = stretched(rig, b, HAND)
    eats.off, eats.fix = off, fix

    def live(t, b):
        b.y += cl.STAND
        w = low(t)
        b.neck += fix[0] * w
        b.head += fix[1] * w
        b.neck_yaw += fix[2] * w
        cl.breathe(b, math.sin(TAU * t / 2.25), 1.0)
        smell = bump(t, .55, .72, 1.05, 1.22)                                  # short breaths at the hand
        b.breath += 1.4 * smell * math.sin(TAU * t / .27)
        b.head += .7 * smell * math.sin(TAU * t / .27 - .6)
        on = bump(t, TAKES - .08, TAKES + .08, LAST - .05, LAST + .15)
        b.jaw += 2.6 * on * max(0.0, math.sin(TAU * t / .24)) + .8 * on           # the lips feel for it, quick and small
        b.head_yaw += 1.5 * on * math.sin(TAU * t / 1.02)
        for a in BITES:                                                       # and take it with a little push, down into the hand
            q = bump(t, a - .10, a, a + .05, a + .24)
            b.head -= 1.5 * q
            b.jaw += 3.0 * bump(t, a - .16, a - .06, a - .02, a + .08)
        chew = bump(t, LAST + .15, LAST + .45, T - .30, T - .03)
        b.jaw += 5.0 * chew * max(0.0, math.sin(TAU * t / .46))
        b.head_roll += 1.4 * chew * math.sin(TAU * t / .92)
        b.neck += 1.1 * chew * math.sin(TAU * t / .46)
        keen = bump(t, .02, .22, 2.9, 3.5)                                    # ears on the hand; while it chews they go their own ways
        cl.ears(b, t, T, 95, -13 * keen, 8 - 13 * keen, ((3.45, "l"), (3.95, "r")))
    a = Act(rig, T, keys, cl.stand(), live)
    return cl.act_clip(rig, "eat_hand", a, False, follow.Style(tail=0, swish=lambda t: 11 * cl.flick(t, 2.0, 1.0) - 12 * cl.flick(t, 2.45, 1.1)),
                       moments=[dict(kind="exhale", at=.80, strength=.5), *[dict(kind="graze_pull", at=round(q, 3), strength=.3) for q in (1.45, 2.50)], dict(kind="exhale", at=3.90, strength=.4)])


def build(rig, want, cl):
    return {"eat_hand": eats(rig, cl)} if "eat_hand" in want else {}


# ------------------------------------------------------------------------------------------------------------------------------------- the player
def offers(st, stride):
    """Written for somebody who stands AWAY metres before the horse and looks at it: the clip only holds how the body stands over its own place.
    A small step with the right foot, half sideways; the body keeps to the left and the arm goes out to the front and to the right: so the hand is clear of the shoulder from behind too."""
    from rider import Score, alive, along, smooth_all, turn, wander
    t = st.t
    n = st.n
    sc = Score(st)
    here = lambda x, y, z: np.array([-x, y, AWAY - z])                         # from the player's own place (right, up, ahead) to the horse's
    way = lambda *keys: along(t, *[(k[0], *here(*k[1:])) for k in keys])
    sc.place = (np.repeat(here(0, 0, 0)[None], n, 0), np.full(n, 180.0))
    give = sum(bump_all(t, a - .10, a, a + .06, a + .30) for a in BITES)       # each time the lips push into the hand
    waits = bump_all(t, .72, .98, 1.12, 1.42)                                  # the muzzle comes: they keep still, and draw back a hair
    out = along(t, (0, 0), (.10, 0), (.74, 1.04), (1.0, 1), (3.30, 1), (4.12, 0), (9, 0))
    lean = along(t, (0, 0), (.16, -.06), (.80, 1), (1.05, .93), (1.40, 1), (3.10, 1.04), (3.40, .96), (4.20, 0), (9, 0))
    still = smooth_all(t, .7, 1.2) * (1 - smooth_all(t, 3.0, 3.5))
    sway = wander(T, 4)(t) * still
    # the weight: onto the left foot first, for the right one goes ahead; then between the two, off to the left of the hand, and back again
    sc.pelvis = way((0, 0, .985, 0), (.16, -.034, .977, .006), (.60, -.054, .962, .115), (.92, -.064, .956, .177), (1.60, -.058, .960, .166), (2.25, -.036, .954, .184), (3.15, -.060, .960, .170), (3.62, -.056, .963, .100), (3.90, -.030, .976, .020), (4.26, -.002, .985, 0), (T, 0, .985, 0), (9, 0, .985, 0))
    sc.pelvis += np.outer(sway, (.011, .002, .008)) + np.outer(waits, (0, -.002, .012)) + np.outer(give, (0, -.004, .004))
    sc.pp, sc.py, sc.pr = 5.0 * lean, 180 - 16.0 * out, np.zeros(n)
    sc.cp, sc.cy, sc.cr = 2 + 11 * lean - 2.2 * waits + 1.5 * give, 180 - 26 * out + 1.8 * sway - 1.8 * give, 2.0 * out
    look = along(t, (0, 0), (.30, .9), (1.3, 1.1), (3.05, 1.05), (3.9, -.30), (4.4, 0), (9, 0))      # at the lips, then up after the head
    side = along(t, (0, 0), (.08, 0), (.42, 1), (3.2, 1), (3.75, .75), (4.40, 0), (9, 0))
    sc.hp, sc.hy, sc.hr = -2 + 13 * look, 180 + 17.0 * side, 4.0 * side
    alive(sc, T, 1, 1.0, .8, 7)
    b = np.sin(TAU * (t - .75) / 1.9) * still                                   # the breath of somebody who keeps still
    sc.arch += 2.0 * b
    sc.shrug += 2.6 * b - 3.5 * give
    sc.cp -= 1.1 * b
    step, back = smooth_all(t, .10, .58), smooth_all(t, 3.44, 3.94)
    air = lambda a, c: np.sin(np.pi * np.clip((t - a) / (c - a), 0, 1))
    for s in (-1, 1):
        sc.toe[s] = np.repeat(here(s * .15, .035, .085 + (.03 if s < 0 else -.02))[None], n, 0)
        sc.free[s] = np.ones(n)
        sc.bare[s] = np.array([s * .50, .25, 1.0])
        sc.tip[s] = np.full(n, -2.0)
        sc.own[s] = np.ones(n)
        sc.on[s] = np.ones(n)
        sc.footing[s] = (180 - (22.0 * (step - back) if s < 0 else 0 * t), np.ones(n))    # the one that stays turns out on its ball
    sc.toe[1] += np.outer(step - back, here(.200, 0, .465) - here(.15, 0, .065))
    sc.toe[1][:, 1] += .050 * air(.10, .58) + .045 * air(3.44, 3.94)
    sc.tip[1] += -15 * air(.04, .42) + 7 * air(.40, .70) - 13 * air(3.38, 3.78)
    sc.tip[-1] += -9 * (smooth_all(t, .40, .85) - smooth_all(t, 3.40, 3.85))    # the heel behind comes off the ground a little
    sc.elbow = {-1: along(t, (0, -.45, .05, -1.0), (.70, -.60, .05, -1.0), (3.4, -.60, .05, -1.0), (4.2, -.45, .05, -1.0), (9, -.45, .05, -1.0)),
                1: along(t, (0, .45, .05, -1.0), (.10, .45, .05, -1.0), (.60, .45, -1.0, -.15), (3.40, .45, -1.0, -.15), (4.10, .45, .05, -1.0), (9, .45, .05, -1.0))}      # it comes in under the arm
    sc.hand[-1] = way((0, -.325, 1.000, .05), (.30, -.335, 1.000, .03), (.80, -.430, 1.020, -.075), (2.0, -.420, 1.012, -.060), (3.25, -.430, 1.018, -.070), (3.75, -.355, .995, .02), (4.25, -.325, 1.000, .05), (9, -.325, 1.000, .05))
    sc.hand[-1] += np.outer(sway, (.006, .004, -.008))                          # the other arm goes back a little, for balance
    wrist = np.array(PALM) - (.044, .015, .114)                                 # the hand points 25 degrees to the right
    sc.hand[1] = way((0, .325, 1.000, .05), (.06, .327, 1.000, .048), (.36, .400, 1.120, .270), (.72, *(wrist + (.004, .012, .006))), (.86, *wrist), (3.32, *wrist), (3.70, .400, 1.120, .300), (4.20, .325, 1.000, .05), (9, .325, 1.000, .05))
    on = bump_all(t, TAKES - .1, TAKES + .1, LAST, LAST + .25)
    sc.hand[1][:, 1] -= .013 * give + .006 * on
    sc.hand[1][:, 2] += .010 * give + .004 * waits
    sc.palm = {1: smooth_all(t, .12, .60) * (1 - smooth_all(t, 3.38, 3.95)), -1: np.zeros(n)}
    sc.wrist = {1: (25.0 + 17.5 + 16.0) * out, -1: np.zeros(n)}
    sc.fist = .28 - .20 * np.clip(out, 0, 1)
    sc.supple, sc.give = .06, 0.0                                              # the horse is not under this one
    return sc


def bump_all(t, a, b, c, d):
    return np.array([bump(v, a, b, c, d) for v in t])


CLIPS = dict(feed=((("idle", 1),), offers, False))
