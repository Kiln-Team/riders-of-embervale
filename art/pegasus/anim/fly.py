# SPDX-License-Identifier: MIT
"""The flying pegasus: every clip of a state comes from one function of the phase, of `turn` (-1 left, 1 right) and of `climb` (-1 dive, 1 climb), so steep corners are made, not guessed.
In place: the game moves the body. Seconds, metres, degrees; 60 frames a second. The horse's own rig (horse/art/anim) poses trunk, neck and legs and lets tail, mane, cloth and stirrups follow; wing.py poses the wings.

Bank and climb of the whole animal sit in the joint `root` alone (TILT = "root"): half way between two clips the animal then turns as one piece. "joints" writes the same pose with a still root; LEVEL = True leaves the tilt out, for a body that the mod tilts itself."""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]; sys.dont_write_bytecode = True
import horsekit
sys.path.insert(1, os.path.join(horsekit.HORSE, 'art', 'anim'))
import follow
import rig as R
import stroke
import wing

FPS, TAU, TILT, LEVEL = 60, 2 * math.pi, 'root', False
D = dict
mix = lambda a, b, w: a + (b - a) * w


def blend(a, b, w):
    """Between two sets of controls."""
    return {k: mix(a.get(k, 0.), b.get(k, 0.), w) for k in {*a, *b}}


def add(a, **kw):
    for k, v in kw.items():
        a[k] = a.get(k, 0.) + v
    return a


def under(v, limit, soft=2.):
    """v, but never above limit, without a corner."""
    return limit - soft * math.log1p(math.exp((limit - v) / soft))


def wander(seconds, seed, tones=(1, 2, 3)):
    """Slow wandering between -1 and 1 that repeats exactly."""
    g = np.random.default_rng(seed); a = g.uniform(.5, 1, len(tones)) / np.sqrt(np.array(tones)); f = g.uniform(0, TAU, len(tones)); a = a / a.sum(); return lambda t: float(sum(a[i] * math.sin(TAU * k * t / seconds + f[i]) for i, k in enumerate(tones)))


# ------------------------------------------------------------------------------------------------------------------------- the legs in the air
# fetlock from where it stands, in the frame of breast or croup (fy up, fz forward); r: the knee bends more than the elbow; curl: the fetlock folds; blade: the shoulder forward
HANG = D(
    cruise=D(lf=D(fy=.70, fz=.40, r=1.8, curl=50, blade=11), rf=D(fy=.78, fz=.27, r=1.9, curl=58, blade=7), lh=D(fy=.36, fz=-.66, curl=30), rh=D(fy=.44, fz=-.46, curl=42)),
    climb=D(lf=D(fy=.76, fz=.44, r=1.8, curl=54, blade=14), rf=D(fy=.80, fz=.24, r=1.9, curl=62, blade=8), lh=D(fy=.22, fz=-.56, curl=28), rh=D(fy=.34, fz=-.36, curl=40)),
    dive=D(lf=D(fy=.84, fz=.20, r=1.95, curl=70, blade=4), rf=D(fy=.86, fz=.12, r=1.95, curl=74, blade=2), lh=D(fy=.52, fz=-.74, curl=40), rh=D(fy=.58, fz=-.62, curl=48)),
    hover=D(lf=D(fy=.80, fz=.36, r=1.9, curl=60, blade=12), rf=D(fy=.66, fz=.24, r=1.8, curl=46, blade=6), lh=D(fy=.20, fz=-.40, curl=30), rh=D(fy=.34, fz=-.22, curl=44)),
    sink=D(lf=D(fy=.56, fz=.40, r=1.5, curl=34, blade=10), rf=D(fy=.48, fz=.28, r=1.4, curl=28, blade=6), lh=D(fy=.14, fz=-.34, curl=18), rh=D(fy=.20, fz=-.22, curl=24)),
    brake=D(lf=D(fy=.70, fz=.58, r=1.5, curl=34, blade=16), rf=D(fy=.62, fz=.46, r=1.4, curl=28, blade=12), lh=D(fy=.26, fz=-.02, curl=14), rh=D(fy=.32, fz=.10, curl=20)),
    stoop=D(lf=D(fy=.90, fz=.13, r=2.0, curl=80, blade=0), rf=D(fy=.92, fz=.06, r=2.0, curl=84, blade=-2), lh=D(fy=.60, fz=-.92, curl=62), rh=D(fy=.64, fz=-.84, curl=68)))


def hang(rig, out, fr, leg, h):
    """A leg that touches nothing: the fetlock goes with breast or croup, the rest bends for it (horse/art/anim/act.py, a free hoof)."""
    S, n = R.swing_blade(rig, out, fr, leg, h.get('blade', 0.)); F = R.at(fr['chest'] if leg.fore else fr['pelvis'], leg.F + np.array([h.get('fx', 0.), h['fy'], h['fz']])); v = F - S; L = np.linalg.norm(v)
    if L > leg.reach * .995:
        F = S + v * (leg.reach * .995 / L)
    pts, basis, ang, _, _ = leg.solve(S, F, n, r=h.get('r', 0.)); side, fwd, up = basis; a = ang[2] + leg.fetlock - h.get('curl', 0.); M = np.column_stack([side, up, fwd]) @ R.Rx(leg.pastern - a + h.get('tuck', 0.)); d = R.direction(a) * leg.low
    leg.place(out, pts, basis, F + fwd * d[0] + up * d[1] - side * leg.out, M)


PITCH = {1: 18., -1: 36.}                                          # degrees the nose goes up at climb 1 and down at climb -1, the same in every state. The mod turns an even pitch into the number with these two.
BANK = D(glide=44., flap=34., flap_hard=28., hover=9., brake=24., stoop=44.)  # degrees of roll at turn 1


# ------------------------------------------------------------------------------------------------------------------------- the looks
class Look:
    """One instant: trunk (horse/art/anim/rig.py, Trunk), tilt of the whole animal, both wings, legs, how the tail is carried, wind on the hair in m/s, and the rider's own lean."""

    def __init__(self, legs='cruise'):
        self.b, self.tilt, self.L, self.R, self.legs, self.tail, self.swish, self.wind = R.Trunk(), D(pitch=0., yaw=0., roll=0., lift=0.), {}, {}, {k: dict(v) for k, v in HANG[legs].items()}, 30., 0., 11.
        self.steady = None                                         # the trunk without its bobbing: the head stays where this one carries it


def lean(q, turn, roll, eyes=.42):
    """Into a turn as one piece: the animal rolls, the spine bends along the arc, the head looks round it and stays nearer to level than the back."""
    s = -turn; b = q.b; q.tilt['roll'] += roll * turn
    b.chest_yaw += 3.2 * s; b.loin_yaw -= 4.2 * s; b.neck_yaw += 15 * s; b.head_yaw += 10 * s; b.neck_roll -= roll * eyes * .5 * turn; b.head_roll -= roll * eyes * .5 * turn; q.swish -= 9 * s
    for k, leg in q.legs.items():                                 # the legs are heavy: they swing a little to the outside
        leg['fx'] = leg.get('fx', 0.) + (.05 if k[1] == 'h' else .03) * -s


def legs_to(q, to, w):
    for k in q.legs:
        q.legs[k] = blend(q.legs[k], HANG[to][k], w)


def glide(t, T, turn, climb):
    """Wings spread and still, but never frozen: the air lifts now one tip, now the other, the hand corrects, the tips quiver."""
    q = Look(); w1, w2, w3 = wander(T, 11, (1, 2)), wander(T, 12, (1, 2, 3)), wander(T, 13, (3, 5, 7)); up, down, a = max(climb, 0.), max(-climb, 0.), abs(turn); b = q.b
    W = D(stroke.STILL)
    W = blend(W, D(W, raise_=10., sweep=-7., twist=7., fan=1.10, bend=18., trail=6., thumb=9., fore_up=3.), up)
    W = blend(W, D(fold=.44, raise_=4., sweep=8., fan=.45, fan_back=10., bend=6., fore_up=12., twist=6., trail=0.), down)
    calm = 1 - .55 * down; add(W, raise_=1.5 * w1(t) * calm, bend=2.6 * w2(t) * calm, hand_up=1.4 * w1(t - .12), trail=1.6 * w2(t - .1) * calm, fan=.015 * w3(t))
    q.L, q.R = dict(W), dict(W); s = 1.7 * w2(t + .7) * calm; add(q.L, raise_=s, twist=1.5 * w1(t + 1.1)); add(q.R, raise_=-s, twist=-1.5 * w1(t + 1.1)); add(q.L, bend=1.3 * w3(t)); add(q.R, bend=1.3 * w3(t + .37))
    lean(q, turn, BANK['glide'])
    if a:                                                          # the wing on the inside lower, further back and flatter, the outer one higher and pressed harder
        i, o = (q.L, q.R) if turn < 0 else (q.R, q.L); k = a * (1 - .5 * down); add(i, raise_=-6 * k, sweep=5 * k, twist=-5 * k, fan=-.03 * k, bend=2 * k); add(o, raise_=6 * k, sweep=-4 * k, twist=6 * k, fan=.04 * k, bend=6 * k, trail=3 * k); add(q.L, thumb=5 * k); add(q.R, thumb=5 * k)
    q.tilt['pitch'] += 2 + PITCH[1] * up - PITCH[-1] * down; q.tilt['roll'] += 1.1 * w1(t - .2) * calm; q.tilt['pitch'] += .5 * w2(t - .3)
    b.y += .012 * w2(t); b.loin += 2 + 1.2 * w1(t + .4); b.chest += 1.
    b.neck += -8 + .8 * w2(t + .3) + 6 * up - 13 * down; b.crest += 5 - 2 * down; b.head += 4 - 3 * up + 21 * down + .8 * w1(t + .8); b.neck_yaw += 1.6 * w2(t + 1.7); b.head_yaw += 2.2 * w2(t + 1.55)
    legs_to(q, 'climb', up); legs_to(q, 'dive', down)
    for j, (k, leg) in enumerate(q.legs.items()):                  # they tread the air, slowly
        x = wander(T, 20 + j, (1, 2)); m = 1 - .6 * down; leg['fz'] += .035 * m * x(t); leg['fy'] += .022 * m * x(t + .5); leg['curl'] += 5 * m * x(t + .3)
    q.tail, q.wind = 30 + 8 * down - 6 * up, 13 + 5 * down - 3 * up; q.swish += 4 * w1(t + .6); return q


def flap(t, T, turn, climb, beats=2, strong=0.):
    """Strokes that carry: the wings press, the body rises, the head stays. The second beat is a little shallower than the first, or it would tick like a machine."""
    q = Look(); n = t / T * beats; p = n % 1; up, down, a = max(climb, 0.), max(-climb, 0.), abs(turn); b = q.b; slow = math.cos(TAU * t / T - 1.9); w1, w2 = wander(T, 31, (1, 2)), wander(T, 32, (1, 2))
    power = 1 + .16 * up - .42 * down + .14 * strong; power *= 1 + .035 * slow
    q.L, q.R = stroke.wing(p, power, 1 + .10 * turn, stroke.FLOW), stroke.wing(p, power, 1 - .10 * turn, stroke.FLOW)      # in a turn the outer wing beats deeper
    for W in (q.L, q.R):
        add(W, sweep=-5 * up + 5 * down, twist=5 * up - 1 * down, raise_=1.5 * up + 6 * down, fan=.05 * up - .03 * down, thumb=4 * up)
    lean(q, turn, mix(BANK['flap'], BANK['flap_hard'], strong))
    if a:
        i, o = (q.L, q.R) if turn < 0 else (q.R, q.L); add(i, raise_=-5 * a, sweep=4 * a, twist=-4 * a); add(o, raise_=4 * a, sweep=-3 * a, twist=4 * a, bend=3 * a)
    h = stroke.HEAVE(p); nod = stroke.NOD(p); q.tilt['pitch'] += 5 + PITCH[1] * up - PITCH[-1] * down - 1.5 * strong; bob = mix(.060, .048, strong) * power; q.steady = D(y=.25, late=.30 * bob * stroke.HEAVE(p - .14))      # the body hangs in the wings: up as they press, down as they float up; the head follows it late
    b.y += bob * h; b.z += .020 * power * stroke.HEAVE(p + .25); b.pitch += 1.5 * power * nod; b.chest += 1 + 1.2 * power * stroke.HEAVE(p + .33); b.loin += 3 - 2.6 * power * stroke.HEAVE(p + .20)
    b.sink += 0.; b.neck += -7 + 7 * up - 5 * down - 4 * strong; b.crest += 6; b.head += 3 - 5 * up + 7 * down; b.neck_yaw += 1.2 * w1(t); b.head_yaw += 1.6 * w1(t - .1)
    legs_to(q, 'climb', up); legs_to(q, 'dive', mix(.55 * down, .75, .5 * strong))
    for j, (k, leg) in enumerate(q.legs.items()):                  # too heavy to go up and down with the trunk, and late
        fore = k[1] == 'f'; late = .10 + .035 * j; leg['fy'] -= (.020 if fore else .034) * power * stroke.HEAVE(p - late); leg['fz'] += (.030 if fore else .045) * power * stroke.HEAVE(p - late - .22); leg['curl'] += 5 * power * stroke.HEAVE(p - late - .1)
        if fore:
            leg['blade'] += 2.5 * power * stroke.HEAVE(p - .3)
    q.tail, q.wind = 28 - 5 * up + 4 * down + 4.5 * power * stroke.HEAVE(p - .30), 11 - 3 * up + 3 * strong; q.swish += 3 * w2(t); return q


def hover(t, T, turn, climb, beats=2):
    """Standing in the air: nose high, so that the wings beat forward and down, deep and quick; on the way up they close at the wrist and slip through. turn: round on the spot. climb: straight up, straight down."""
    q = Look('hover'); p = t / T * beats % 1; up, down, a = max(climb, 0.), max(-climb, 0.), abs(turn); b = q.b; w1, w2 = wander(T, 41, (1, 2)), wander(T, 42, (1,)); power = (1.12 + .16 * up - .34 * down) * (1 + .03 * math.cos(TAU * t / T - 1.9))
    q.L, q.R = stroke.wing(p, power, 1.02 + .12 * turn), stroke.wing(p, power, 1.02 - .12 * turn); swing, rise = stroke.HEAVE(p), stroke.HEAVE(p + .25)
    for W, s in ((q.L, 1), (q.R, -1)):                            # forward at the bottom, back at the top; round on the spot the outer wing pushes ahead and the inner one back
        add(W, sweep=-5 + 7 * power * stroke.HEAVE(p - .32) - 5 * turn * s, raise_=4 + 9 * down, twist=6 + 3 * turn * s, fan=.06 + .06 * down, thumb=6 + 8 * down, fold=.05 * max(swing, 0.) ** 2 * power, wrist=5 * max(swing, 0.))
    for W in (q.L, q.R):                                          # further back than 7 the wing's root would brush the rider's coat
        W['wrist'] = max(W['wrist'], 0.); W['sweep'] = under(W['sweep'], 7. - 3 * up - 5 * a)
    lean(q, turn, BANK['hover'], .2); b.chest_yaw -= 4 * turn; b.loin_yaw += 5 * turn; b.neck_yaw -= 7 * turn; b.head_yaw -= 5 * turn
    q.tilt['pitch'] += 21 + 5 * up - 3 * down; q.steady = D(y=.35); b.y += .072 * power * swing; b.z += .020 * power * rise; b.pitch += 1.5 * power * stroke.NOD(p); b.chest += 1.4 * power * stroke.HEAVE(p + .33); b.loin += 5 - 2.4 * power * stroke.HEAVE(p + .20)
    b.neck += -1 + 3 * up - 6 * down; b.crest += 9; b.head += -13 - 4 * up - 6 * down; b.neck_yaw += 1.5 * w1(t); b.head_yaw += 2.2 * w1(t - .1); legs_to(q, 'climb', .7 * up); legs_to(q, 'sink', down)
    for j, (k, leg) in enumerate(q.legs.items()):                  # they paddle against the beat
        fore = k[1] == 'f'; late = .12 + .05 * j; leg['fy'] -= (.035 if fore else .050) * power * stroke.HEAVE(p - late); leg['fz'] += (.045 if fore else .060) * power * stroke.HEAVE(p - late - .22) + (.05 if k[0] == 'l' else -.05) * math.sin(TAU * t / T + (0 if fore else 2.4)); leg['curl'] += 8 * power * stroke.HEAVE(p - late - .1)
    q.tail, q.wind = 16 + 4 * up - 4 * down, 5 - 1.5 * up + 2 * down; q.swish += 4 * w2(t); return q


def brake(t, T, turn, climb, beats=2):
    """Wings thrown up and forward like two sails, thumb open, the tail down, all four legs ahead; short strokes against the wind, and the air shakes the feathers."""
    q = Look('brake'); p = t / T * beats % 1; b = q.b; w1, w2, w3 = wander(T, 51, (1, 2)), wander(T, 52, (1, 2, 3)), wander(T, 53, (5, 7, 8)); k = .40 * (1 + .06 * math.cos(TAU * t / T)); beat = stroke.wing(p, k)
    W = D(raise_=33., sweep=-15., twist=24., fore_up=5., hand_up=6., hand_twist=0., wrist=0., fan=1.16, bend=18., trail=12., thumb=26., fold=0., slat=2.)
    for c, v in beat.items():
        W[c] = W.get(c, 0.) + (v - stroke.STILL[c]) * (.55 if c in ('fold', 'wrist', 'slat', 'fan') else 1.)
    q.L, q.R = dict(W), dict(W)
    for V, s in ((q.L, 1), (q.R, -1)):
        add(V, bend=2.2 * w3(t + .1 * s), trail=3.0 * w3(t + .23 + .1 * s), hand_twist=1.6 * w3(t + .41 * s), raise_=1.5 * s * w2(t) + 5 * turn * s, sweep=-4 * turn * s, twist=5 * turn * s); V['slat'] = max(V['slat'], 0.); V['fold'] = max(V['fold'], 0.); V['wrist'] = max(V['wrist'], 0.)
    lean(q, turn, BANK['brake']); q.tilt['pitch'] += 25; q.steady = D(y=.4); b.y += .030 * stroke.HEAVE(p); b.pitch += 1.4 * stroke.NOD(p); b.loin += 9 - 1.6 * stroke.HEAVE(p + .2); b.chest += 2
    b.neck += 7 + 1.2 * w2(t); b.crest += 12; b.head += -21 + 1.5 * w1(t); b.neck_yaw += 1.4 * w1(t)
    for j, (n, leg) in enumerate(q.legs.items()):
        x = wander(T, 60 + j, (1, 2)); leg['fz'] += .04 * x(t); leg['fy'] += .03 * x(t + .3) - .025 * stroke.HEAVE(p - .15 - .05 * j); leg['curl'] += 5 * x(t + .15)
    q.tail, q.wind = 14, 9; q.swish += 5 * w2(t + .2); return q


def stoop(t, T, turn, climb):
    """The fast dive: wings half closed and swept back like a falcon's, nose, neck and back one line, the legs drawn up and trailing. Nothing beats here; the wind does it all, and the feathers buzz in it. climb -1: as steep and as closed as it gets; 0: shallow, or nearly out of it."""
    q = Look('stoop'); w1, w2, gust, buzz = wander(T, 71, (1, 2)), wander(T, 72, (1, 2, 3)), wander(T, 73, (4, 5, 7)), wander(T, 74, (17, 20, 23)); deep, a = max(-climb, 0.), abs(turn); b = q.b
    W = D(stroke.STILL, fold=.58 + .18 * deep, raise_=20. + 7. * deep, sweep=4., twist=5., fore_up=11., hand_up=2. + 4. * deep, wrist=3. + 3. * deep, fan=.32 - .12 * deep, fan_back=10., bend=8., trail=1., thumb=0.)
    q.L, q.R = dict(W), dict(W)
    for V, s in ((q.L, 1), (q.R, -1)):                             # each wing gives a little in its own time: the whole arm slowly, the hand in gusts, the feathers all the while
        u = .31 * s; add(V, raise_=1.1 * w1(t + u) + .5 * gust(t + u), sweep=.7 * w2(t + u), fold=.008 * gust(t - .06 + u), bend=1.4 * gust(t - .04 + u) + 1.1 * buzz(t + u), trail=1.6 * buzz(t + .11 + u) + 1.0 * gust(t + .2 + u), fan=.012 * gust(t + .4 + u), hand_twist=.6 * buzz(t + .23 + u))
    lean(q, turn, BANK['stoop'], .3)
    if a:                                                          # steering at this speed takes little: the inner wing shuts a little more, the outer one opens
        i, o = (q.L, q.R) if turn < 0 else (q.R, q.L); add(i, fold=.05 * a, raise_=-3 * a, sweep=2 * a); add(o, fold=-.07 * a, raise_=3 * a, sweep=-2 * a, bend=3 * a, twist=3 * a)
    q.tilt['pitch'] += 2 - PITCH[-1] * deep; b.y += .006 * w2(t) + .0025 * gust(t); b.pitch += .35 * gust(t - .1); b.loin += -2 + .8 * w1(t + .4); b.chest += 2.
    b.neck += -19 - 5 * deep + .5 * gust(t + .3) + .8 * w2(t + .3); b.crest += -1.; b.head += 22 + 6 * deep + .7 * gust(t + .22); b.neck_yaw += 1. * w2(t + 1.3); b.head_yaw += 1.3 * w2(t + 1.2)
    for j, (k, leg) in enumerate(q.legs.items()):                  # held tight, shaken a little
        x = wander(T, 80 + j, (1, 2, 5)); leg['fz'] += .016 * x(t); leg['fy'] += .012 * x(t + .5); leg['curl'] += 3 * x(t + .3)
    q.tail, q.wind = 42. + 4 * deep, 24. + 6 * deep; q.swish += 2.5 * w1(t + .6); return q


# state -> (function, seconds of the loop, places on `turn`, places on `climb`); beats of the wings in a loop
STATES = D(glide=(glide, 4.0, (-1, 0, 1), (-1, 0, 1)), flap=(flap, 2.1, (-1, 0, 1), (-1, 0, 1)), flap_hard=(lambda *a: flap(*a, strong=1.), 1.7, (-1, 0, 1), (-1, 0, 1)), hover=(hover, 1.1, (-1, 0, 1), (-1, 0, 1)), brake=(brake, 1.2, (-1, 0, 1), (0,)), stoop=(stoop, 2.4, (-1, 0, 1), (-1, 0)))
BEATS = D(flap=2, flap_hard=2, hover=2, brake=2)
SIDE, HIGH = {-1: '_left', 0: '', 1: '_right'}, {-1: '_dive', 0: '', 1: '_climb'}


def names(state):
    """{(turn, climb): clip}"""
    _, _, X, Y = STATES[state]; high = {-1: '_sink', 0: '', 1: '_rise'} if state == 'hover' else HIGH; return {(x, y): f'{state}{high[y]}{SIDE[x]}' for x in X for y in Y}


CLIPS = {n: (s, x, y) for s in STATES for (x, y), n in names(s).items()}


# ------------------------------------------------------------------------------------------------------------------------- from looks to joints
class Clip:
    def __init__(self, name, frames, tilts, looks):
        self.name, self.frames, self.tilts, self.looks, self.loop, self.seconds = name, frames, tilts, looks, True, (len(frames) - 1) / FPS


def steady_head(rig, b, calm):
    """The head keeps still while the trunk bobs: neck and head turn until it stands where the trunk without the bobbing would carry it, but for a share `y`; `late`: metres it goes up of itself, after the trunk."""
    c = R.Trunk(**{k: getattr(b, k) for k in R.Trunk.FIELDS}); c.y, c.z, c.pitch, c.chest = calm['at']; at = lambda x: R.pose_trunk(rig, x)[1]['head']; want, now = at(c), at(b); goal = R.at(want, rig.p['skull'])[1] * (1 - calm['y']) + R.at(now, rig.p['skull'])[1] * calm['y']
    for _ in range(4):
        M = at(b); e = goal + calm.get('late', 0.) - R.at(M, rig.p['skull'])[1]; k = b.neck; b.neck = k + 1.; g = R.at(at(b), rig.p['skull'])[1] - R.at(M, rig.p['skull'])[1]; b.neck = k + float(np.clip(e / g, -8, 8))
    f = at(b)[:3, 2]; w = want[:3, 2]; b.head += math.degrees(math.atan2(w[1], math.hypot(w[0], w[2])) - math.atan2(f[1], math.hypot(f[0], f[2])))


def tilt_of(q):
    """The turn of the whole animal about its middle, which sinks a little as it leans: `root` keeps its height. The game blends places in straight lines; a height that is right at both sides
    of a turn would make a V in between, and the animal would jolt whenever the turn passes through zero."""
    a = q.tilt; M = R.about(R.PIVOT, R.euler(a['pitch'], a['yaw'], a['roll'])); M[1, 3] = a['lift']; return M


def shapes(rig, looks, loop):
    """What the joints do in a row of looks, FPS a second, hair and tack too; the tilt is left out."""
    n = len(looks) - 1; frames = []; mean = [np.mean([getattr(q.b, k) for q in looks[:-1]]) for k in ('y', 'z', 'pitch', 'chest')]
    for q in looks:
        if q.steady:
            steady_head(rig, q.b, D(q.steady, at=mean))
        out, fr = R.pose_trunk(rig, q.b)
        for k, leg in rig.legs.items():
            hang(rig, out, fr, leg, q.legs[k])
        R.flesh(rig, out, fr, q.b.breath); out.update(wing.pose(q.L, q.R, body=out['spine_006'])); frames.append(out)
    at = lambda f: (lambda t: getattr(looks[min(int(round(t * FPS)), n)], f)); follow.run(rig, frames, loop, follow.Style(tail=at('tail'), swish=at('swish'), wind=at('wind')), FPS); return frames


def build(rig, name):
    state, turn, climb = CLIPS[name]; make, T, _, _ = STATES[state]; n = round(T * FPS); looks = [make(i % n / FPS, T, float(turn), float(climb)) for i in range(n + 1)]; frames = shapes(rig, looks, True)
    tilts = [np.eye(4) if LEVEL else tilt_of(q) for q in looks]; frames = [{j: M @ X for j, X in f.items()} for f, M in zip(frames, tilts)]
    if TILT != 'root':
        for f in frames:
            f['root'] = np.eye(4)
    return Clip(name, frames, tilts, looks)


def rig():
    return R.Rig(os.path.join(horsekit.MODELS, 'pegasus.glb'))


KEEP = os.path.join(os.environ.get('PEGASUS_WORK', os.path.abspath(os.path.join(horsekit.ROOT, '..', 'out', 'pegasus', 'work'))), 'clips')


def key(clip):
    """Changes when anything this clip is made of changes; work on one state leaves the clips of the others as they are."""
    import hashlib
    state = CLIPS[clip][0]; mine = 'flap' if state == 'flap_hard' else state; blocks = open(__file__, encoding='utf-8').read().split('\n\n\n'); own = next(b for b in blocks if b.startswith(f'def {mine}('))
    common = [b for b in blocks if not any(b.startswith(f'def {f}(') for f in ('glide', 'flap', 'hover', 'brake', 'stoop'))]; lines = [x for b in common for x in b.split('\n') if not x.startswith(('STATES =', 'BEATS =', 'BANK =', 'HANG =', '    cruise=', '    climb=', '    dive=', '    hover=', '    sink=', '    brake=', '    stoop='))]
    h = hashlib.sha256(repr((own, lines, STATES[state][1:], BEATS.get(state), BANK[state], {k: v for k, v in HANG.items() if f"'{k}'" in own or k == 'cruise'})).encode()); a = os.path.join(horsekit.HORSE, 'art', 'anim')
    for p in (os.path.join(HERE, 'stroke.py'), os.path.join(HERE, '..', 'wing.py'), os.path.join(a, 'rig.py'), os.path.join(a, 'follow.py')):
        h.update(open(p, 'rb').read())
    return h.hexdigest()[:12]


def _make(n):
    f = os.path.join(KEEP, f'{n}.npz'); k = key(n)
    if os.path.exists(f) and str(np.load(f)['key']) == k:
        return n
    r = rig(); c = build(r, n); os.makedirs(KEEP, exist_ok=True); np.savez(f + f'.{os.getpid()}.part.npz', key=k, names=r.names, M=np.array([[g[j] for j in r.names] for g in c.frames]), tilt=np.array(c.tilts), look=np.array([[q.tilt['pitch'], q.tilt['roll'], q.b.y, q.b.z] for q in c.looks])); os.replace(f + f'.{os.getpid()}.part.npz', f); return n


def each(do, items, jobs=None):
    """do(item) for all items, in JOBS processes; with one job right here, so that a script without a main guard can call it too."""
    jobs = min(len(items), jobs or int(os.environ.get('JOBS', 1)))
    if jobs < 2:
        return [do(x) for x in items]
    from multiprocessing import Pool
    with Pool(jobs) as p:
        return p.map(do, items, chunksize=1)


def ready(names, jobs=None):
    """Builds what is missing or old and keeps it in the scratch folder: {clip: (joint names, moves [frame, joint, 4, 4] from the bind pose, tilt [frame, 4, 4])}"""
    old = [n for n in names if not os.path.exists(os.path.join(KEEP, f'{n}.npz')) or str(np.load(os.path.join(KEEP, f'{n}.npz'))['key']) != key(n)]
    each(_make, old, jobs)
    out = {}
    for n in names:
        z = np.load(os.path.join(KEEP, f'{n}.npz')); out[n] = ([str(x) for x in z['names']], z['M'], z['tilt'])
    return out


if __name__ == '__main__':
    import time
    t = time.time(); print(len(ready(sys.argv[1:] or list(CLIPS))), 'clips', round(time.time() - t, 1), 's')
