# SPDX-License-Identifier: MIT
"""The stoop at a mark and the two blows on the ground.

strike_in, strike (round), strike_hit, strike_out go through the air as src/Strike/StrikePass.cs plays them: folded while the key is held, the talons open and hit HITS seconds after it is let go, then up and away. The mod leans the
animal along its way, the clips are level. talons, beak: standing, mounted or not; the mark is ahead."""
import copy

import numpy as np

import air
import closed
import talons
from kit import act, follow
from kit.clip import act_clip
from kit.space import bump, smooth as S
from pegasus import fly, ground, swoop
from up import SHUT, after, feet, hold, home, step, wings

FPS, D, mix = 60, dict, fly.mix
FOLDS, ROUND, HIT, AWAY, HITS = .6, 1.2, .7, 1.2, .12
FLAP = swoop.FLAP

# ------------------------------------------------------------------------------------------------------------------------- out of the air
COCKED = D(lf=D(fy=.60, fz=.40, r=.12, curl=6, blade=9), rf=D(fy=.68, fz=.26, r=.20, curl=14, blade=6))
THROWN = D(lf=D(fy=.42, fz=.94, r=0., curl=-26, blade=17), rf=D(fy=.52, fz=.82, r=0., curl=-20, blade=14), lh=D(fy=.34, fz=.20, curl=16), rh=D(fy=.44, fz=.04, curl=26))
HOLDS_IT = D(lf=D(fy=.33, fz=.70, r=.05, curl=16, blade=9), rf=D(fy=.44, fz=.60, r=.05, curl=20, blade=7))          # the talons round the mark, the animal already going on over it
TORN = D(lf=D(fy=.38, fz=.30, r=.12, curl=52, blade=-9), rf=D(fy=.48, fz=.20, r=.16, curl=56, blade=-8))
DRAGS = D(fy=.30, fz=.24, r=.14, curl=30, blade=-8)          # the left talons have it and haul it through under the breast,
FLINGS = D(fy=.13, fz=.86, r=.0, curl=-4, blade=19)           # and the whole foreleg drives out and down with it
GRABS, LETS_GO = .18, .60                                     # seconds in the pass: the grip is shut; the toes spread, at the end of the throw
CARRY = D(lf=D(fy=.46, fz=.34, r=.1, curl=30, blade=9), rf=D(fy=.55, fz=.20, r=.2, curl=40, blade=6))


def dive(rig, t):
    """The fast dive with a mark: a little wider than the plain one, the head low and still on it, the talons drawn up ready under the breast."""
    q = air.settled(rig, "stoop", (t * 2) % fly.STATES["stoop"][1], 0.0, -.5)
    w = [fly.wander(ROUND, 140 + j, (1, 2)) for j in range(4)]
    for j, k in enumerate(("lf", "rf")):
        h = D(COCKED[k])
        h["fy"] += .012 * w[j](t)
        h["fz"] += .018 * w[j](t + .4)
        q.legs[k] = h
    q.b.neck += -4 + .7 * w[2](t)
    q.b.head += -5 - .6 * w[2](t)
    q.b.chest += 1.5
    q.b.jaw += 2
    for V, s in ((q.L, 1), (q.R, -1)):                                                       # it steers with its wrists
        fly.add(V, fold=-.05 + .018 * s * w[3](t), raise_=1.8 * s * w[3](t + .1), wrist=2.5 * w[2](t + .2 * s))
    q.tilt = {k: 0.0 for k in q.tilt}
    return q


def level(rig, state, t):
    q = air.settled(rig, state, t % fly.STATES[state][1], 0.0, 0.0)
    q.tilt = {k: 0.0 for k in q.tilt}
    return q


def folds(rig):
    """It sees the mark: one breath of lift, the wings snap shut, the head goes down on it and stays."""
    def make(t):
        q = swoop.tuck(t * 1.62, 0.0, 0.0, lambda u: level(rig, "glide", u), lambda u: dive(rig, t - FOLDS), .97)
        look = bump(t, .02, .16, .22, .44)
        q.b.neck += -7 * look
        q.b.head += -9 * look
        q.b.jaw += 9 * bump(t, .10, .22, .30, .50)
        q.tilt = {k: 0.0 for k in q.tilt}
        return q
    frames, _ = air.played(rig, make, FOLDS)
    return talons.over(rig, air.clip("strike_in", frames, False, D(lf=lambda t: D(open=.35 * S(t, .1, .5), loose=1 - .5 * S(t, .1, .5)), rf=lambda t: D(open=.3 * S(t, .15, .55), loose=1 - .5 * S(t, .15, .55)))), None)


READY = D(lf=lambda t: D(open=.35, loose=.5), rf=lambda t: D(open=.3, loose=.5))


def stoops(rig):
    looks = [dive(rig, i / FPS) for i in range(round(ROUND * FPS))]
    looks.append(looks[0])
    frames = air.shapes(rig, looks, True)
    frames[-1] = dict(frames[0])
    return talons.over(rig, air.clip("strike", frames, True, READY), None)


#         second after the reins let go -> where in a beat the wings are (stroke.py: .275 on top, .735 below, 1 level and on their way up)
BEATS = ((-1., -.55), (0., .06), (.25, .275), (.42, .50), (.60, .735), (.88, 1.), (1.10, 1.275), (1.28, 1.50), (1.50, 1.735), (HIT + AWAY, 2.), (3., 2.95))


def pass_(rig, t):
    """The whole of it from the moment the wings open: talons first, the blow, the wings tear it up out of the dive, the second beat carries it off."""
    A = dive(rig, t)
    q = copy.deepcopy(level(rig, "flap_hard", (swoop.track(BEATS, t) - 1) * fly.STATES["flap_hard"][1] / fly.BEATS["flap_hard"]))
    opens, much = S(t, -.02, .19), 1 + .34 * S(t, .0, .2) * (1 - S(t, 1.45, 1.85))
    still = fly.stroke.STILL
    late = lambda w: S(t, w, w + .19)
    for W, V, g in ((q.L, A.L, 0.0), (q.R, A.R, .018)):
        w = S(t, -.02 + g, .19 + g)
        for k in ("raise_", "fore_up", "bend", "trail", "twist", "sweep"):
            W[k] = still.get(k, 0.) + (W[k] - still.get(k, 0.)) * much
        fly.add(W, twist=13 * bump(t, .04, .16, .24, .46), sweep=-4 * bump(t, .04, .18, .28, .52), fan=.10 * bump(t, .05, .2, .5, .8), thumb=12 * bump(t, .05, .18, .30, .6))
        for k in {*W, *V}:
            W[k] = mix(V.get(k, 0.), W.get(k, 0.), late(g + .05) if k in ("fan", "fan_back", "bend", "wrist") else w)
    b = q.b
    for f in b.FIELDS:
        setattr(b, f, mix(getattr(A.b, f), getattr(b, f), S(t, .02, .50) if f in ("neck", "head", "crest") else opens))
    rear, jolt, haul = bump(t, -.04, .10, .13, .30), bump(t, .10, .19, .23, .52), bump(t, .24, .48, .60, 1.0)
    b.pitch += 13 * rear - 9 * jolt + 5 * haul
    b.y += .05 * rear - .15 * jolt + .05 * haul
    b.z += -.07 * rear + .05 * jolt
    b.loin += 21 * rear + 7 * jolt - 7 * haul
    b.chest += 6 * rear - 10 * jolt + 3 * haul
    b.neck += 10 * rear - 6 * jolt - 5 * haul
    b.head += -16 * rear - 12 * jolt + 6 * haul
    fling = bump(t, .36, LETS_GO - .04, LETS_GO + .02, .90)                                   # the breast goes down after the hand that throws
    b.pitch += -7 * fling
    b.chest += -9 * fling
    b.neck += 7 * fling
    b.roll += 5 * bump(t, .22, .36, .42, .60) - 6 * fling
    b.chest_yaw += 5 * bump(t, .22, .36, .42, .60) - 7 * fling
    b.jaw += 15 * bump(t, .02, .13, .30, .62)
    b.roll += 4.5 * jolt
    b.chest_yaw += -3.0 * jolt
    b.head_yaw += 9 * bump(t, .30, .55, .80, 1.25)                                          # looks after what it struck
    b.neck_yaw += 7 * bump(t, .28, .52, .80, 1.3)
    b.head += -9 * bump(t, .30, .55, .80, 1.25)
    for f in ("ear_l", "ear_r"):
        setattr(b, f, getattr(b, f) + 18 * bump(t, -.05, .1, .4, .9))
    for k in q.legs:
        n = dict(lf=0., rf=.030, lh=.01, rh=.04)[k]
        throw = S(t, -.05 + n, HITS - .015 + n)
        if k[1] == "f":
            # thrown out open; the palm turns down onto the mark as it gets there and shuts; the mark holds the feet back while the breast goes on over them, until they tear loose
            h = fly.blend(fly.blend(A.legs[k], THROWN[k], S(t, -.05 + n, HITS - .035 + n)), HOLDS_IT[k], S(t, HITS - .055 + n, HITS + .03 + n))
            if k == "lf":                                                                    # one hand has it: through under the breast, then out and down with it, and only then open
                h = fly.blend(fly.blend(h, DRAGS, S(t, HITS + .03, .36)), FLINGS, S(t, .37, LETS_GO - .01))
                h = fly.blend(h, CARRY[k], S(t, LETS_GO + .09, 1.08))
            else:                                                                            # the other one has struck, and folds away out of the picture
                h = fly.blend(fly.blend(h, TORN[k], S(t, HITS + .01 + n, HITS + .17 + n)), CARRY[k], S(t, HITS + .15 + n, .56 + n))
            q.legs[k] = fly.blend(h, q.legs[k], S(t, 1.05 + n, 1.75 + n))
        else:
            q.legs[k] = fly.blend(fly.blend(A.legs[k], THROWN[k], throw), q.legs[k], S(t, .24 + n, .95 + n))
    q.tail = mix(A.tail, q.tail, S(t, .1, .8)) - 20 * bump(t, -.02, .16, .24, .60) + 8 * bump(t, .35, .6, .7, 1.1)
    q.swish += 7 * bump(t, .1, .35, .5, .9)
    q.steady = None
    return q


def grips(first):
    """The left talons shut on it and stay shut until it is thrown; the right ones strike, close on nothing and hang."""
    left = hold([(-1, D(open=.35, loose=.5)), (0, D(open=1.)), (HITS - .03, D(open=1.)), (HITS + .02, D(fist=.45, stand=.55)), (GRABS, D(fist=.62, stand=.45)), (LETS_GO - .05, D(fist=.62, stand=.45)), (LETS_GO + .03, D(open=1.25)), (LETS_GO + .22, D(open=1.15)), (1.15, D(loose=.8, fist=.15)), (1.9, D(loose=.75, fist=.25))])
    right = hold([(-1, D(open=.35, loose=.5)), (.03, D(open=1.)), (HITS, D(open=1.)), (HITS + .05, D(stand=.8, fist=.2)), (.34, D(loose=.9)), (.80, D(loose=1.)), (1.9, D(loose=.75, fist=.25))])
    return D(lf=lambda t: left(t + first), rf=lambda t: right(t + first))


def hits(rig):
    frames, _ = air.played(rig, lambda t: pass_(rig, t), HIT)
    return talons.over(rig, air.clip("strike_hit", frames, False, grips(0.0)), None)


def away(rig):
    frames, _ = air.played(rig, lambda t: pass_(rig, t + HIT), AWAY)
    return talons.over(rig, air.clip("strike_out", frames, False, grips(HIT)), None)


# ------------------------------------------------------------------------------------------------------------------------- on the ground
closed.OWN.update(
    talons={0: SHUT, .16: wings(fold=.64, raise_=18., sweep=-8., thumb=5.), .32: wings(fold=.14, raise_=46., sweep=-16., twist=8., fan=1.06, thumb=12.), .44: wings(fold=.10, raise_=12., sweep=-20., twist=2., bend=14., fan=1.06), .58: wings(fold=.24, raise_=-6., sweep=-10., bend=9.),
            .80: wings(fold=.62, raise_=11., sweep=-4., wrist=5.), 1.06: SHUT, 9: SHUT},
    beak={0: SHUT, .18: wings(fold=.84, raise_=9., sweep=-3.), .36: wings(fold=.55, raise_=21., sweep=-9., thumb=7., bend=5.), .58: wings(fold=.70, raise_=9., sweep=-4.), .90: SHUT, 9: SHUT})
ground.OPEN.update(closed.OWN)


def standing(rig):
    return {k: rig.animal["stand"]["body"].get(k, 0.0) for k in ("y", "loin", "chest", "neck", "head", "tail", "tail_curl")}


def rest(rig, end, **rows):
    st = standing(rig)
    fill = lambda k, v: st.get(k, 0.0) if v is None else v
    return {k: [(t, fill(k, v)) for t, v in r] for k, r in rows.items()} | {k: [(0, v)] for k, v in st.items() if k not in rows and not (k == "y" and "hy" in rows)}


def rakes(rig):
    """Up on the hind legs, wings wide, and both sets of talons down on what stands before it, the left a moment before the right, dragging it in."""
    st, z = standing(rig), {k: home(rig, k) for k in rig.legs}
    trunk = rest(rig, 1.2, pitch=[(0, 0), (.10, -3), (.29, 31), (.40, 17), (.52, -4), (.74, -2), (1.0, 0)], hy=[(0, st["y"]), (.10, -.12), (.28, -.08), (.42, -.14), (.56, -.15), (.9, st["y"])], hz=[(0, 0), (.10, -.10), (.30, .03), (.44, .14), (.60, .10), (1.05, 0)],
                 loin=[(0, None), (.10, 14), (.28, 3), (.46, 12), (.9, None)], chest=[(0, None), (.12, -5), (.28, 7), (.44, -10), (.9, None)], neck=[(0, None), (.12, -14), (.28, 4), (.42, -20), (.56, -24), (.96, None)],
                 head=[(0, None), (.12, 6), (.28, -22), (.42, -6), (.58, 4), (1.0, None)], tail=[(0, None), (.14, 14), (.34, -12), (.60, 8), (1.1, None)], tail_curl=[(0, None), (.2, -34), (.5, 10), (1.1, None)])

    def claw(k, a, on, fy, fz, reach, b, c):
        s = step(rig, k, b, c, z[k] + reach, z[k], .06)
        return after(D(z=[(0, z[k])], pitch=[(a - .06, 0), (a, 24), (a + .08, 0)], load=[(0, 0), (a - .05, .9), (a, -.35), (on, -.35), (on + .08, 1.1), (b - .1, .4)], free=[(0, 0), (a, 0), (a + .07, 1), (on - .05, 1), (on, 0)], fy=[(a, .15), (.27, fy), (.36, fy - .04), (on, .10)],
                       fz=[(a, .06), (.24, fz - .16), (.36, fz), (on, reach * .7)], curl=[(a, 0), (.22, 40), (.34, -24), (on, 0)], r=[(a, 0), (.22, .45), (.35, 0), (on, 0), (on + .12, .3), (b, 0)], blade=[(0, 0), (.24, 4), (.36, 17), (on + .1, 5), (b, 0)]), D(s, z=[(b, z[k] + reach), (c, z[k])]))
    foot = feet(rig, lf=claw("lf", .10, .48, .92, .62, .42, .66, .86), rf=claw("rf", .12, .52, .80, .54, .30, .82, 1.02), lh=D(load=[(0, 0), (.12, .9), (.30, 1.4), (.5, .3)]), rh=D(load=[(0, 0), (.14, .9), (.31, 1.4), (.5, .3)]))

    def extra(t, b):
        b.jaw += 16 * bump(t, .16, .30, .50, .80)
        b.roll += -3 * bump(t, .30, .42, .50, .8)
        b.chest_yaw += 4 * bump(t, .30, .40, .46, .7) - 3 * bump(t, .42, .52, .58, .8)
        b.ear_l += 24 * bump(t, .02, .14, .60, 1.0)
        b.ear_r += 24 * bump(t, .04, .16, .60, 1.0)
        b.tail_yaw += 12 * bump(t, .1, .3, .4, .6) - 9 * bump(t, .45, .65, .75, 1.1)
    c = act_clip(rig, "talons", act.Act(rig, 1.2, trunk, foot, extra, soft=.02, clear=True), False, follow.Style())
    grip = lambda on, b, d: hold([(0, D(stand=1)), (.08, D(stand=1)), (.18, D(loose=.6, fist=.4)), (.30, D(open=1)), (.39 + d, D(open=1)), (on, D(fist=.4, stand=.7)), (on + .1, D(stand=1)), (b - .04, D(stand=1)), (b + .06, D(loose=1)), (b + .14, D(open=1)), (b + .24, D(stand=1)), (9, D(stand=1))])
    c.grip = D(lf=grip(.48, .66, 0.0), rf=grip(.52, .82, .02))
    return c


def pecks(rig):
    """The head drawn back between the shoulders like a heron's, thrown out with the weight of the breast behind it, shut on what it hits, and torn back with a twist."""
    trunk = rest(rig, 1.0, y=[(0, None), (.16, -.07), (.36, -.10), (.56, -.06), (.9, None)], z=[(0, 0), (.17, -.13), (.36, .20), (.50, .13), (.9, 0)], pitch=[(0, 0), (.17, 5), (.36, -6), (.52, -1), (.85, 0)], loin=[(0, None), (.17, 12), (.36, -2), (.8, None)],
                 chest=[(0, None), (.17, 5), (.36, -10), (.52, -5), (.85, None)], neck=[(0, None), (.18, 17), (.27, 2), (.36, -52), (.44, -47), (.60, -8), (.9, None)], head=[(0, None), (.18, -26), (.29, -10), (.36, 21), (.45, 12), (.62, -12), (.9, None)],
                 tail=[(0, None), (.18, 10), (.38, -14), (.95, None)], tail_curl=[(0, None), (.2, -30), (.42, 4), (.95, None)])
    foot = feet(rig, lf=D(load=[(0, 0), (.17, -.1), (.36, 1.2), (.7, 0)], blade=[(0, 0), (.17, 5), (.36, -7), (.8, 0)]), rf=D(load=[(0, 0), (.17, -.1), (.36, 1.2), (.7, 0)], blade=[(0, 0), (.17, 5), (.36, -7), (.8, 0)]))

    def extra(t, b):
        b.jaw += 30 * bump(t, .18, .31, .335, .385) + 5 * bump(t, .55, .68, .74, .95)
        b.head_roll += 26 * bump(t, .38, .48, .53, .78)
        b.neck_yaw += -9 * bump(t, .38, .50, .56, .85)
        b.head_yaw += -7 * bump(t, .38, .50, .56, .85)
        b.ear_l += 26 * bump(t, .05, .2, .5, .85)
        b.ear_r += 26 * bump(t, .05, .2, .5, .85)
        b.tail_yaw += 10 * bump(t, .1, .32, .42, .8)
    c = act_clip(rig, "beak", act.Act(rig, 1.0, trunk, foot, extra, soft=.012, clear=True), False, follow.Style())
    c.grip = {k: (lambda t: D(stand=1, fist=.25 * bump(t, .1, .3, .5, .8))) for k in ("lf", "rf")}
    return c


FLIES = D(strike_in=folds, strike=stoops, strike_hit=hits, strike_out=away)
STANDS = D(talons=rakes, beak=pecks)
