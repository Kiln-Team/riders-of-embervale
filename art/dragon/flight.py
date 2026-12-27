# SPDX-License-Identifier: MIT
"""How the dragon moves in the air. Not poses mixed into each other: a score of commands over time (how hard she beats, how far the wings are drawn in, where the neck wants to go, how many g she pulls), and a body that carries them out.

What is commanded reaches the shoulder first and the fingertips last. Everything the air or her own weight does is worked out, 240 times a second: the speed of the hand through the air loads the wing, the load bends every finger joint and
fills the skin between them, each through a spring of its own; the same load lifts the body, the neck gives way so that the head stays quiet, and the wave runs out through the tail. So a move out of one way of flying into another has
overlap by itself, and a loop is a score that never changes, listened to until it repeats.

`root` stands still (Kiln wants it so); heave and nod of the body are in `pelvis`. The lean of the whole animal, nose and bank, isn't in here: the mod orders it, and the film turns her by it. Rig units (1.16 of them are a metre and sixteen)."""
import os
import numpy as np
from rig import A, nose_up, to_left, lean_left, turn, unit
from stances import ang, blink, frame, turned, S, UP, phase
from shape import NECK, TAIL, SPINE

HZ, FPS, G = 240, 60, 9.81
rad = np.radians
sm = lambda x: (lambda t: t * t * t * (t * (6 * t - 15) + 10))(np.clip(x, 0, 1))          # no corner in speed or push at either end


def through(x, a, b, c):
    """a at 0, b at 1, c at 2, and a round way between them: a table read in straight pieces has a corner at 1, and a corner is seen."""
    return a + x * (2 * b - 1.5 * a - .5 * c) + x * x * (.5 * a - b + .5 * c)


drawn = lambda tk: 1.12 * (1 - np.exp(-2.2 * np.maximum(tk, 0)))                          # 0 with open wings, about 1 with drawn-in ones, no corner
top = lambda x, m: x / (1 + (np.abs(x) / m) ** 4) ** .25                                  # x, but never more than m, reached softly


def keys(t, k):
    """A command over time: a number, or [(second, value), ...] with rest at every key; a third value stretches how early (< .5) or late the way lies."""
    if callable(k): return k(t)
    if np.isscalar(k): return np.full(len(t), float(k))
    k = sorted(k, key=lambda x: x[0]); v = np.full(len(t), float(k[0][1]))
    for a, b in zip(k, k[1:]): f = (t - a[0]) / max(1e-9, b[0] - a[0]); f = np.clip(f, 0, 1) ** (np.log(.5) / np.log(b[2]) if len(b) > 2 else 1.); m = t >= a[0]; v[m] = (a[1] + (b[1] - a[1]) * sm(f))[m]
    return v


def late(x, seconds):
    """The same, later; seconds may differ along the last axis."""
    n = len(x); i = np.arange(n); return np.interp(np.clip(i - seconds * HZ, 0, n - 1), i, x)


def spring(x, w, z=.7, start=None):
    """Follows x like a weight on a spring: w its own speed (rad/s), z how it is damped. x: (time, ...); w and z may be one for each column, or w one for each moment."""
    x = A(x, float); y = np.empty_like(x); p = x[0].copy() if start is None else A(start, float) * np.ones_like(x[0]); v = np.zeros_like(p); d = 1 / HZ; w = A(w, float); each = w if w.shape == (len(x),) and x.ndim == 1 else None
    for i in range(len(x)):
        if each is not None: w = each[i]
        v = (v + d * w * w * (x[i] - p)) / (1 + 2 * d * z * w + d * d * w * w); p = p + d * v; y[i] = p
    return y


def wander(t, P, seed, tones=(1, 2, 3)):
    """Slow wandering between -1 and 1 that repeats after P seconds."""
    g = np.random.default_rng(seed); a = g.uniform(.5, 1, len(tones)) / np.sqrt(A(tones, float)); f = g.uniform(0, 2 * np.pi, len(tones)); a = a / a.sum(); return sum(x * np.sin(2 * np.pi * k * t / P + y) for x, k, y in zip(a, tones, f))


# ---- ways of holding neck, head, tail and legs: degrees in the body's own frame, nose up
HOLD = dict(
    glide=dict(neck=[8, 11, 12, 10, 6, 2, -2, -4, -5, -5, -4, -3], head=-5, tail=[-4, -4, -3, -2, -1, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0]),
    fast=dict(neck=[3, 4, 3, 1, -1, -3, -4, -4, -4, -3, -3, -2], head=-3, tail=[-3, -2, -1, 0, 0, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0]),
    climb=dict(neck=[14, 18, 20, 18, 13, 7, 1, -4, -7, -8, -7, -6], head=-9, tail=[-9, -10, -10, -9, -7, -5, -3, -2, -1, 0, 0, 0, 0, 0, 0, 0]),
    sink=dict(neck=[10, 14, 16, 16, 14, 11, 8, 6, 6, 7, 8, 9], head=11, tail=[2, 3, 4, 4, 3, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
    rise=dict(neck=[11, 15, 17, 15, 10, 5, 0, -4, -6, -7, -6, -5], head=-7, tail=[-7, -7, -7, -6, -4, -2, -1, 0, 0, 1, 1, 0, 0, 0, 0, 0]),
    rake=dict(neck=[14, 18, 18, 12, 2, -8, -17, -24, -29, -32, -34, -35], head=-35, tail=[-3, -3, -2, -1, 0, 1, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0]),                    # fire down at the ground from level flight
    hover=dict(neck=[16, 20, 18, 9, -4, -18, -29, -36, -40, -41, -40, -39], head=-41, tail=[-12, -13, -12, -9, -5, -1, 3, 6, 8, 8, 7, 5, 3, 2, 1, 0]),                # the mod holds her 40 degrees nose up: the head looks level
    struck=dict(neck=[2, -4, -10, -12, -6, 6, 20, 32, 38, 36, 28, 18], head=22, tail=[-16, -19, -19, -16, -11, -6, -1, 3, 6, 7, 6, 4, 2, 1, 0, 0]),
    limp=dict(neck=[16, 26, 34, 38, 37, 32, 24, 14, 4, -6, -14, -20], head=-34, tail=[14, 17, 18, 17, 14, 11, 8, 5, 3, 1, 0, -1, -1, 0, 0, 0]),                      # dead: the air from below carries neck and tail
    down=dict(neck=[10, 12, 10, 4, -5, -15, -25, -33, -38, -41, -42, -42], head=-45, tail=[-4, -4, -3, -2, -1, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0]),                 # looking for prey: the neck hangs over
    aside=dict(neck=[9, 11, 10, 6, 0, -6, -12, -17, -21, -24, -25, -25], head=-28, tail=[-4, -4, -3, -2, -1, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0]),                  # down over the inner wing, into the circle she flies
    dive=dict(neck=[4, 5, 4, 2, 0, -2, -3, -3, -2, -1, 0, 1], head=1, tail=[0, 1, 2, 2, 1, 0, 0, -1, -1, -1, 0, 0, 0, 0, 0, 0]),
    aim=dict(neck=[9, 13, 14, 12, 8, 4, 1, -1, -2, -2, -2, -1], head=0, tail=[2, 3, 4, 4, 3, 1, 0, -1, -1, -1, 0, 0, 0, 0, 0, 0]),                                # fire in the dive: the throat a little raised, so that breast and wings stay out of it
    brace=dict(neck=[-10, -8, -2, 6, 12, 15, 14, 11, 8, 6, 4, 3], head=2, tail=[-14, -17, -17, -15, -12, -9, -6, -4, -3, -2, -2, -2, -1, -1, 0, 0]),               # the pull-out: breast first, head and tail are dragged down by their weight
    roar=dict(neck=[14, 18, 21, 24, 27, 29, 30, 29, 27, 24, 21, 19], head=20, tail=[-8, -9, -9, -7, -4, -1, 2, 4, 5, 5, 4, 3, 1, 0, -1, -1]),
    crouch=dict(neck=[34, 40, 32, 10, -16, -36, -44, -38, -26, -14, -6, -2], head=-1, tail=[-5, -5, -4, -2, 0, 2, 3, 3, 2, 1, 0, 0, 0, 0, 0, 0]),                 # gathers for a leap ahead: neck folded, head low
    over=dict(neck=[8, 11, 12, 10, 16, 21, 27, 33, 38, 40, 39, 34], head=12, tail=[-4, -4, -3, -2, -1, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0]),                      # looks back at who sits on her neck, with one eye: the free part of the neck rises and turns evenly to the skull (worked out from where the rider's face is)
    draw=dict(neck=[36, 50, 58, 56, 44, 24, 2, -16, -24, -22, -14, -6], head=2, tail=[-6, -7, -7, -5, -3, -1, 1, 2, 3, 3, 2, 1, 0, 0, 0, 0]))                  # drawing breath: the neck folds back like a spring, and shoots out of it up and forward into the roar
# thigh, shin, foot: degrees forward from straight down; splay outwards; toes curled in
LEGS = dict(limp=(-62, -30, -70, 20, 6), trail=(-54, -84, -72, 14, 16), tuck=(-68, -92, -84, 9, 34), climb=(-40, -74, -60, 15, 12), hang=(-22, -58, -34, 14, 10), reach=(52, 14, 58, 17, -22), grab=(34, -22, 30, 13, 46), carry=(-18, -62, -20, 12, 52))
OPEN = [[-19.3 - 0, -23.7, -29.2, -36.8], [-34.7, -39.5, -45.2, -52.9], [-57.1, -62, -67.9, -75.8], [-87.6, -92.6, -98.5, -106.4]]                               # the glide's fingers against the forearm
HALF = [[-108, -112, -117, -123], [-119, -123, -128, -133], [-132, -136, -140, -144], [-147, -150, -153, -156]]                                                 # drawn in for the dive: the shape of an M
SHUT = [[-138, -142, -147, -152], [-144, -148, -152, -156], [-151, -154, -157, -160], [-158, -160, -162, -164]]
#              arm: up, back, front edge down; forearm: up, back, front edge down; hand
BESIDE = (0., 0., 0., 0.) if os.environ.get('BODY') == 'first' else (-10., -17., -2., -4.)                     # degrees: a broader breast than the first body's. Only wings shut all the way (tuck past 1) need it: upper arm a little down and out, so that arm and forearm lie beside her flank and not in it
WING = dict(open=(11, 20, .06, 6, -19, .03, 0), half=(10, 41, .08, -1, -46, .04, -8), shut=(13, 57, .12, -4, -60, .07, -12))
NAMES = dict(rate=0., force=0., tuck=0., lift=0., turn=0., bank=0., g=1., speed=26., jaw=2., heat=0., lids=0., throat=0., look=0., gaze=0., twist=0., splay=0., quiet=1., steady=.8, broken=0., sweep=0., close=0., ahead=0., blow=0., buffet=0., fore_up=0., fore_on=0., tilt=0., swing=0., hang=0., drag=0.)      # hang, drag: her body is thrown about and legs and tail come after it: degrees the legs are left ahead of her, degrees the tail is left low, more to its end; fore_up, fore_on: the forearm alone, up and ahead, degrees; tilt: the front edge of the whole wing down, as a slope; swing: how much of the air a wing feels that goes round flat over the ground (a blow with it); buffet: how hard the air shakes shut wings and the tail, 1 as at 55 m/s in the film's ending; blow: degrees the whole neck is thrown to the left, running up it like a whip; close: the shut wing laid along her body, upper arm back and forearm forward, degrees; ahead: the fingers open this many seconds before the arms (the air tears them out); turn, bank and gaze: right is positive, broken: how far one wing gives way and is folded by the air, right positive, left negative; sweep: arms brought forward, degrees; the rest: beats a second, 1 = a full beat, 0 open 1 drawn in 2 shut, degrees, g, m/s


def mixed(t, k, table):
    """A way of holding something over time: a name, or [(second, name), ...], each reached at its second, setting out `lead` seconds before (default 1)."""
    if isinstance(k, str): return np.tile(A(table[k], float), (len(t), 1))
    v = np.tile(A(table[k[0][1]], float), (len(t), 1)); was = A(table[k[0][1]], float)
    for x in k[1:]: s, n, lead = (*x, 1.)[:3]; to = A(table[n], float) if isinstance(n, str) else A(n, float); w = sm((t - s + lead) / lead)[:, None]; v = v + (to - was) * w; was = to
    return v


class Flight:
    """One performance: score -> everything that moves, 240 times a second; `frames` -> joints."""

    def __init__(s, c, seconds, score, clock=((0., 0.),), period=7.8):
        """clock: when which loop's wandering begins, (second, seconds into it, how long the change to it takes, its period) each; between two of them the one gives way to the other. score['at'] = (second, beats): the beat stands there at that moment."""
        s.c, s.r, s.q = c, c.rig, c.q; t = s.t = np.arange(int(round(seconds * HZ)) + 1) / HZ; K = {**NAMES, **{k: v for k, v in score.items() if k in NAMES}}; C = {k: keys(t, v) for k, v in K.items()}; s.C = C; sp = lambda x, w, z=.7: spring(x, w, z)
        def clocked(f):
            """The same for each clock, one giving way to the next."""
            v = None
            for x in clock: a, b, lead, per = (*x, *(0., 1.6, period)[len(x) - 1:]); q = f(t - a + b, per); v = q if v is None else v + (q - v) * sm((t - a + lead) / lead)
            return v
        def wa(seed, tones=(1, 2, 3)): return clocked(lambda u, per: wander(u, per, seed, tones if max(tones) < 10 else tuple(max(1, round(k * per / 7.8)) for k in tones))) * C['quiet']      # the skin's rippling keeps its pace in a short loop
        # ---- the beat: p counts beats, 0 the top; the bottom at .58
        p0 = score.get('beat', 0.); p = p0 + np.r_[0, np.cumsum((C['rate'][1:] + C['rate'][:-1]) / 2)] / HZ; p = p - np.interp(score['at'][0], t, p) + score['at'][1] if 'at' in score else p; f = phase(p % 1) + 2 * np.pi * np.floor(p); F = C['force']; s.p = p; co, si = (lambda l=0.: np.cos(f - rad(l))), (lambda l=0.: np.sin(f - rad(l)))
        s.up = up = np.maximum(0, -si(-6)) ** 1.6 * F; push = np.maximum(0, si(6)) ** 1.3 * F; g = C['g']; spd = C['speed'] / 26.; tn = -C['turn']           # outside, right is positive, as the mod counts; in here left is
        rolling = 1.3 * np.tanh(sp(np.gradient(-C['bank'], 1 / HZ), 6.) / 78.)                             # she banks by her wings: the one that goes up lifts, before the body has turned
        def wing(side):                                                                   # side 1 left, -1 right; turn > 0 and bank > 0 are to the left: the left wing is the inner one
            tk = C['tuck'] + np.maximum(0, -C['broken'] * side); dr = drawn(tk); arm = lambda j, l: late(through(tk, *[WING[k][j] for k in ('open', 'half', 'shut')]), l); a = -tn * side; w1, w2 = wa(11 + side, (1, 2)), wa(21 + side, (1, 2, 3)); o = 1 - .75 * dr; lift = C['lift']; ro = -rolling * side
            deep = F * (1 + .10 * a)                                                       # in a turn the outer wing beats deeper
            q = dict(ea=arm(0, .0) + lift + deep * 35 * co() + o * (7 * a + 1.5 * w1) + 15 * ro, wa=arm(1, .0) - C['sweep'] + C['close'] - 5 * F + deep * 8 * co() + 15 * up - 3 * a * o,
                     ta=arm(2, .0) + .16 * push - .10 * up - .10 * a * o - .20 * ro + C['twist'] * .5, ef=arm(3, .10) + late(lift, .12) * 1.1 + deep * 33 * co(24) - 13 * up + o * (5 * late(a, .15) + 1.8 * late(w1, .14)) + 13 * late(ro, .12),
                     wf=arm(4, .08) - .5 * late(C['sweep'], .1) - late(C['close'], .04) + 1 * F + deep * 5 * co(20) - 24 * up + 3 * late(a, .1) * o, tf=arm(5, .10) + .15 * push - .12 * up - .08 * late(a, .12) * o - .16 * late(ro, .1) + C['twist'], hand=arm(6, .15) - .3 * C['close'])
            by = sm(np.clip((tk - 1.) / .55, 0, 1)); q['ea'] = q['ea'] + BESIDE[0] * by; q['wa'] = q['wa'] + BESIDE[1] * by; q['ef'] = q['ef'] + BESIDE[2] * late(by, .06); q['wf'] = q['wf'] + BESIDE[3] * late(by, .06)
            q['ef'], q['wf'], q['ta'], q['tf'] = q['ef'] + C['fore_up'], q['wf'] - C['fore_on'], q['ta'] + C['tilt'], q['tf'] + C['tilt']
            for k in q: q[k] = sp(q[k], 14., .9)                                           # muscle and weight: nothing starts or stops at once
            cl = A((1., .80, .60, .42)) * (31 * late(up, .05)[:, None]); W = np.empty((len(t), 4, 4)); tab = A([OPEN, HALF, SHUT], float); tkf = np.interp(t + C['ahead'], t, tk) if np.any(C['ahead']) else tk; flat = np.interp(t + C['ahead'], t, C['close']) / 23.
            for k in range(4):
                for j in range(4): W[:, k, j] = late(through(tkf, *tab[:, k, j]) + flat * (-165. - 2.7 * k - tab[2, k, j]), .16 + .05 * j + .035 * (3 - k)) - cl[:, k] * (1 + .10 * j) - C['splay'] * (3 - k) * -1.2 + o * 1.1 * w2 * (1.5 - k) * .5
            q['want'] = sp(W.reshape(len(t), 16), 11., .85).reshape(-1, 4, 4)
            # ---- the air: how fast the hand goes down through it, and what she weighs
            e1, e2 = rad(q['ea']), rad(q['ef']); wide = .15 + .85 / (1 + np.exp((-q['want'][:, :, 1] - 75) / 14)); h = 2.4 * np.sin(e1)[:, None] + (3.55 + A((8.5, 7.5, 5., 2.6)) * wide) * np.sin(e2)[:, None]; v = -np.gradient(h, 1 / HZ, axis=0); acc = np.gradient(v, 1 / HZ, axis=0); L = v / 15. * (.75 + .25 * top(spd, 1.6))[:, None]
            if np.any(C['swing']):                                                         # a wing that goes round flat: its fingers stay behind, and tilted it takes the air like a sail
                om = spring(np.gradient(q['wf'], 1 / HZ), 40., 1.) * C['swing']; q['want'] = q['want'] - om[:, None, None] * (A((.016, .018, .020, .022))[:, None] + A((0., .010, .022, .036)))[None]; L = L + (rad(om) * np.sin(np.arctan(q['tf'])))[:, None] * (4. + A((8.5, 7.5, 5., 2.6))) / 15. * .22
            q['L'] = L
            still = (g * (1 - .55 * dr) + .30 * a)[:, None]; B = np.empty((len(t), 4, 4)); own = A((1., 1., .92, .75)); shape = A((.6, 1., 1.2, 1.4))
            for j in range(4):
                b = 2.4 * still + 8.6 * L + .11 * acc; b = np.where(b > 0, 15 * np.tanh(b / 15), 8.5 * np.tanh(b / 8.5)) + .5 * wa(31 + side + 3 * j, (2, 3, 5))[:, None] * o[:, None]; B[:, :, j] = spring(b * own * shape[j] * (1 - .72 * C['swing'])[:, None], A((11., 8.6, 7., 5.8))[j], A((.75, .65, .60, .56))[j])
            q['bend'] = B; load = .30 * still + L; q['load'] = load
            # ---- the skin fills: first at the wrist, last at the free edge
            pn = np.stack([load[:, 0] * .5 + load[:, 1] * .5, load[:, 1] * .5 + load[:, 2] * .5, load[:, 2] * .5 + load[:, 3] * .5, load[:, 3]], 1); size = A((.125, .125, .120, .080)); q['fill'] = {}
            for n, u in enumerate((.28, .52, .75, .96)):
                rip = (.007 * np.minimum(spd, 2.4) ** 1.5 * u ** 3)[:, None] * np.stack([wa(41 + 4 * n + k + (side > 0) * 20, (11, 17, 23, 29)) for k in range(4)], 1); q['fill'][u] = spring(.010 + size * np.tanh(pn * 1.15), 12. - 5. * u, .62) + rip * .8
            q['press'] = sp(np.clip(.5 + load.mean(1), 0, 1.4), 8.); return q
        s.W = {1: wing(1), -1: wing(-1)}; L = (s.W[1]['L'][:, 0] + s.W[-1]['L'][:, 0]) / 2; thrust = sp(L, 9., .8); s.thrust = thrust
        # ---- the body hangs in its wings: pushed up on the way down, falling on the way up; slow drift is the mod's, not hers
        n = len(t); y = np.zeros(n); z = np.zeros(n); vy = vz = 0.; mean = spring(thrust, .8, 1.); lo, d = .85, 1 / HZ
        for i in range(1, n): ay = 3.0 * (thrust[i] - mean[i]) - 2 * .75 * lo * vy - lo * lo * y[i-1]; vy += d * ay; y[i] = y[i-1] + d * vy; az = 1.1 * (thrust[i] - mean[i]) - 2 * .8 * lo * vz - lo * lo * z[i-1]; vz += d * az; z[i] = z[i-1] + d * vz
        s.y, s.z = y, z; dy = np.gradient(y, 1 / HZ); s.nod = sp(3.4 * (thrust - mean), 5., .6) + .5 * wa(3) ; s.sway = .10 * wa(4, (1, 2)); s.rock = 1.1 * wa(5, (1, 2)) 
        breath = clocked(lambda u, per: np.sin(2 * np.pi * max(1, round(per / 3.9)) * u / per)); s.breath = np.maximum(-1, breath) * .5 + .5; s.arch = sp(1.5 * thrust, 4., .6)
        # ---- neck: the base goes with the body, the head stays where it was; both are heavy
        hold = lambda k: {n: v[k] for n, v in HOLD.items()}; N = mixed(t, score.get('hold', 'glide'), hold('neck')); H = mixed(t, score.get('hold', 'glide'), {n: [v] for n, v in hold('head').items()})[:, 0]; i12 = np.arange(12); lead = score.get('lead', -1)      # lead 1: the head goes first (looking), -1: the breast first
        sag = -(g - 1)[:, None] * np.interp(i12, (0, 3, 7, 11), (1.6, 2.6, 2.2, 1.2))      # under many g the neck's middle is dragged down
        give = np.degrees(-C['steady'] * y / 5.2)[:, None] * np.interp(i12, (0, 2, 5, 8, 11), (1.5, 1.5, 1.1, .5, 0)); Y = np.empty((n, 12)); X = np.empty((n, 12)); tx = tn * 1.55 + .55 * wa(6, (1, 2)) ; look_by = A(score.get('gaze_by', np.ones(12)), float); look_by = look_by / look_by.sum()
        for i in i12: dl = .030 * (i if lead < 0 else 11 - i); Y[:, i] = spring(late(N[:, i] + sag[:, i], dl), 6.5 - .15 * i, .8) + give[:, i] + .55 * late(s.nod, .04 * i) * (1 - i / 11.) + .7 * wa(7, (1, 2)) * i / 11.; X[:, i] = spring(late(tx - C['gaze'] * look_by[i], dl), 5.5, .8)
        if np.any(C['blow']): w = np.interp(i12, (0, 3, 7, 11), (.4, .8, 1.2, 1.5)) / 12.3; hit = np.stack([late(C['blow'], .022 * i) * w[i] for i in i12], 1); X += hit; Y -= .45 * np.abs(hit) * np.interp(i12, (0, 5, 8, 11), (1., .6, -.6, -1.4))
        s.neck, s.neck_yaw = Y, X; s.head = spring(H + .9 * wa(8, (1, 2, 3)) + C['look'], 5., .8); s.head_roll = spring(tn * 16 + 1.2 * wa(9, (1, 2)), 4., .8)
        # ---- tail: every joint follows the one before it, a little later
        T = mixed(t, score.get('hold', 'glide'), hold('tail')); th = np.empty((n, 16)); ty = np.empty((n, 16)); base = T[:, 0] - 2.6 * dy - .9 * (g - 1) + 1.0 * wa(12, (1, 2)); was, wy = base, -2.2 * tn + 1.6 * wa(13, (1, 2)) - 5 * rolling; stiff = 9.5 + 2.5 * np.clip(spd - 1, 0, 1.5)
        for i in range(16): x = was + (T[:, i] - T[:, i-1] if i else 0) - (.35 * (g - 1) * (i < 8)); th[:, i] = spring(x, stiff, .70); ty[:, i] = spring(wy, stiff, .70); was = th[:, i] + .022 * (th[:, i] - T[:, i]); wy = ty[:, i] * 1.035 - 1.0 * tn
        s.tail, s.tail_yaw = th + np.stack([late(C['drag'], .012 * i) * (.35 + .065 * i) for i in range(16)], 1) if np.any(C['drag']) else th, ty
        # ---- legs hang and swing
        J = mixed(t, score.get('legs', 'trail'), LEGS); s.legs = {}
        for side in (1, -1): k = 21 + side; e = 3.4 + .25 * side; q = J.copy(); q[:, 0] += 3.2 * wa(k) - 5.5 * late(thrust, .10 + .03 * side) - 3.5 * (g - 1); q[:, 1] += 3.6 * wa(k + 3) - 7 * late(thrust, .22 + .03 * side) - 2.0 * (g - 1); q[:, 2] += 4.5 * wa(k + 6) - 8 * late(thrust, .32 + .03 * side); q[:, 3] += -tn * side * 3; q[:, 4] += 4 * wa(k + 9); q[:, :3] += np.stack([late(C['hang'], w_) * h_ for w_, h_ in ((0., 1.), (.07, 1.25), (.12, 1.))], 1); s.legs[side] = np.stack([spring(q[:, j], (6.5, 5.6, 5.0, 5., 6.)[j], (.60, .52, .50, .8, .7)[j]) for j in range(5)], 1)
        # ---- shut wings in a fast fall: the air makes fingers and skin tremble, six to nine times a second, from the shoulder out to the tips and down the tail; left and right don't agree. Breast, neck and head stay dead calm
        if np.any(C['buffet']):
            own = lambda seed, tones: clocked(lambda u, per: wander(u, per, seed, tuple(max(1, round(k * per / 7.8)) for k in tones))); hard = C['buffet'] * (.84 + .16 * own(501, (2, 3))); shake = lambda seed: hard * own(seed, (47, 56, 63, 70)); fine, up_, steer = shake(77), shake(78), C['buffet'] * own(91, (6, 9, 13))
            for side in (1, -1):
                q = s.W[side]; whole = shake(100 + 31 * side); q['ea'] = q['ea'] + .28 * whole; q['ef'] = q['ef'] + .42 * late(whole, .025)
                for k in range(4): each = .5 * whole + .7 * shake(210 + 7 * k + 40 * side); q['bend'][:, k] += np.stack([(.46 + .19 * j) * late(each, .045 + .020 * j) for j in range(4)], 1)
                for u in q['fill']: q['fill'][u] = q['fill'][u] + .030 * u * np.stack([late(shake(340 + 5 * k + 40 * side), .05 + .05 * u) for k in range(4)], 1)
            for i in range(16): s.tail_yaw[:, i] += (.7 + .20 * i) * late(steer, .028 * i) + .11 * i * late(fine, .018 * i); s.tail[:, i] += .07 * i * late(up_, .018 * i)
        s.jaw = spring(C['jaw'] + .8 * s.breath * (C['jaw'] < 12), 11., .75); s.heat = C['heat']; s.skin = Skin(c)

    def pose(s, i):
        r, q = s.r, s.q; t, aims = {}, {}; I = i; t['pelvis'] = lean_left(s.rock[I] * .5) @ nose_up(2 + s.nod[I]); a = s.arch[I] * .35; t.update({n: nose_up(a * k) for n, k in zip(SPINE, (-.6, -.2, .3, .6, .6))}); P = 2 + s.nod[I] + a * .7
        y = np.cumsum(s.neck_yaw[I]); rl = s.head_roll[I]; aims.update({k: to_left(w) @ lean_left(-rl * (j / 11.) ** 1.5 * .55) @ nose_up(b - e) for j, (k, w, b, e) in enumerate(zip(NECK, y, s.neck[I], q['neck_up']))}); aims['head'] = to_left(y[-1] + s.neck_yaw[I, -1] * 1.5) @ lean_left(-rl) @ nose_up(s.head[I] - q['pitch'])
        aims.update({k: to_left(w) @ nose_up(e - b) for k, w, b, e in zip(TAIL, s.tail_yaw[I], s.tail[I], q['tail_up'])}); jw = s.jaw[I]; t['jaw'] = nose_up(q['jaw'] - jw); up = np.tanh(jw / 2.2) * (1 - 1.6 * sm(jw / 44.)); t.update(tongue_1=nose_up(8 * up), tongue_2=nose_up(-5 * up), tongue_3=nose_up(-3 * up))
        if s.C['lids'][I] > .001: t.update(blink(r, s.C['lids'][I]))
        for side, x in ((1, 'L'), (-1, 'R')):
            Z = np.diag((side, 1, 1.)); th, sh, ft, sp, cu = s.legs[side][I]; d = lambda a, o: Z @ A((np.sin(rad(o)), -np.cos(rad(a)) * np.cos(rad(o)), np.sin(rad(a)) * np.cos(rad(o)))); aims['thigh_' + x], aims['lower_leg_' + x], aims['hind_foot_' + x] = d(th, sp), d(sh, sp * .25), d(ft, sp * .1)
            for k in (1, 2, 3, 4):
                for j in (1, 2, 3): t[f'toe{k}_{j}_{x}'] = nose_up((-cu if k < 4 else cu * .8) * (.8 + .25 * j) * .6)
            w = {k: v[I] for k, v in s.W[side].items() if k not in ('fill',)}
            def bone(n, e, b, tl): e, b = rad(e), rad(b); return Z @ turned(r.dir(n), A((np.cos(e) * np.cos(b), np.sin(e), -np.cos(e) * np.sin(b))), A((-np.sin(e), np.cos(e), tl))) @ Z
            aims['wing_arm_' + x] = bone('wing_arm_L', w['ea'], w['wa'], w['ta']); aims['wing_forearm_' + x] = bone('wing_forearm_L', w['ef'], w['wf'], w['tf']); fa = ang(r.dir('wing_forearm_L')); hand = w['hand']; t['wing_hand_' + x] = Z @ to_left(-hand) @ Z
            for k in range(4):
                was = hand
                for j in range(4): n = f'wing_finger{k+1}_{j+1}_L'; dr = r.dir(n); gg = fa + w['want'][k, j] - ang(dr); t[n[:-1] + x] = Z @ to_left(-(gg - was)) @ turn(unit(np.cross(dr, UP)), w['bend'][k, j]) @ Z; was = gg
        b = s.breath[I]; mv = {'pelvis': (s.sway[I], s.y[I], s.z[I]), 'ribs_L': (.045 * b, 0, 0), 'ribs_R': (-.045 * b, 0, 0), 'belly': (0, -.03 * b, 0)}; k = s.C['throat'][I]; mv.update(throat_1=(0, -.05 * k, 0), throat_2=(0, -.13 * k, 0), throat_3=(0, -.12 * late_at(s.C['throat'], I, .12), 0))
        return r.pose(t, aims, moves=mv)

    def frames(s, a=0., b=None, fps=FPS):
        """Joints from second a to b: (pictures, joints, 4, 4), rest -> posed."""
        b = s.t[-1] if b is None else b; I = np.round((a + np.arange(int(round((b - a) * fps)) + 1) / fps) * HZ).astype(int); M = np.stack([s.pose(i) for i in I]); return s.skin.follow(M, {k: {u: v[I] for u, v in s.W[k]['fill'].items()} for k in (1, -1)}, {k: s.W[k]['press'][I] for k in (1, -1)})


def late_at(x, i, seconds): return x[max(0, i - int(seconds * HZ))]


class Skin:
    """wing.follow for a whole performance at once: where the joints of the wings' skin go. The air blows loose skin up, and only where no air presses does it hang."""

    def __init__(s, c):
        import wing; from bones import SKINS, edge_cut; s.c, s.wing, r = c, wing, c.rig; E, EW = r.edges, wing.edge_weights(c); s.S = []; s.front = {}
        for side in (1, -1):
            for k, u, v, n in SKINS:
                j = r.i(n[:-1] + ('L' if side > 0 else 'R'))
                if k == 4: s.front[j] = (u, 'L' if side > 0 else 'R'); continue
                t = np.atleast_1d(u * edge_cut(k, v, c.q['scallop']) * 79); a, b = wing.at80(E[k][0], t), wing.at80(E[k][1], t); wa, wb = wing.at80(EW[k][0], t), wing.at80(EW[k][1], t)
                if side < 0: a, b, wa, wb = a * (-1, 1, 1), b * (-1, 1, 1), c.right(wa), c.right(wb)
                s.S.append((j, side, k, u, v, a[0], b[0], wa[0], wb[0]))
        W = wing.edge_weights(c)[4][1]; s.free = {'L': W, 'R': c.right(W)}

    def follow(s, M, fill, press):
        r = s.c.rig; M = M.copy(); bend = lambda W, P: (lambda Q: (Q[:, :3, :3] @ P + Q[:, :3, 3], Q[:, :3, :3]))(np.einsum('j,tjab->tab', W, M)); un = lambda x: x / np.maximum(np.linalg.norm(x, axis=-1, keepdims=True), 1e-9)
        for j, side, k, u, v, a0, b0, wa, wb in s.S:
            (a, Ra), (b, Rb) = bend(wa, a0), bend(wb, b0); w0, w = np.linalg.norm(a0 - b0), np.linalg.norm(a - b, axis=1); up = un(Ra[:, :, 1] * (1 - v) + Rb[:, :, 1] * v + 1e-6); U, _, H = np.linalg.svd(Ra * (1 - v) + Rb * v); dt = np.sign(np.linalg.det(U @ H)); U[:, :, 2] *= dt[:, None]; D = U @ H; lo = (w0 * 1.02) ** 2 - w ** 2; loose = np.sqrt(.5 * (lo + np.sqrt(lo ** 2 + (.22 * w0) ** 4))); hang = .34 * np.tanh(.30 * loose / .34); pr = .5 + .5 * np.tanh(2.2 * (press[side] - .5))
            p = a * (1 - v) + b * v + up * (fill[side][u][:, k] * w)[:, None] + up * (hang * pr * .55)[:, None] - un(A((0, 1, 0)) + up * 1.6 * (1 - np.abs(up[:, 1:2]))) * (hang * (1 - pr))[:, None]; M[:, j, :3, :3] = D; M[:, j, :3, 3] = p - D @ r.head[j]
        for j, (u, x) in s.front.items():
            for i in range(len(M)): M[i, j] = s.edge(M[i], u, x)
        return M

    def edge(s, M, u, side):
        """wing.front with its weights at hand."""
        r = s.c.rig; X = A((1 if side == 'L' else -1, 1, 1.)); free = r.edges[4][1]; W = s.free[side]; j = r.i('wing_forearm_' + side); b2 = s.wing.bend; p0 = s.wing.at80(free, np.atleast_1d(u * 79.))[0] * X; a0, b0, e0 = free[0] * X, free[-1] * X, r.head[j]; a, b = b2(W[:1], M, free[:1] * X)[0], b2(W[-1:], M, free[-1:] * X)[0]; e = M[j, :3, :3] @ e0 + M[j, :3, 3]
        def fr(a, b, e, n): x = unit(b - a); m = np.cross(x, unit(e - a)); h = np.tanh((np.linalg.norm(m) / .13) ** 2); m = unit(m) * h + n * (1 - h); m = unit(m - x * (m @ x)); return np.stack([x, m, np.cross(x, m)], 1)
        n = np.cross(unit(b0 - a0), unit(e0 - a0)); F0 = fr(a0, b0, e0, unit(n)); F1 = fr(a, b, e, M[j, :3, :3] @ unit(n)); l = F0.T @ (p0 - a0); l[0] *= np.linalg.norm(b - a) / np.linalg.norm(b0 - a0); D = F1 @ F0.T; R = np.eye(4); R[:3, :3] = D; R[:3, 3] = a + F1 @ l - D @ p0; return R
