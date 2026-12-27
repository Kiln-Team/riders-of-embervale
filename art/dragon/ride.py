# SPDX-License-Identifier: MIT
"""Her clips for a rider's hand: ride.py <folder of clips> [name ...] makes them, beside the wild one's (clips.py), with the same body (flight.py).

A wild dragon plans ahead, a rider changes their mind in a quarter of a second. So every beat begins and ends where the wings are level and on their way up (RISES), which is where the glide holds them: no clip has to lead from
the glide into a beat, and every answer begins with the wings going up at once. An answer is written from the glide's (or the dive's, the hover's) first picture into the first picture of the loop it leads to; where she really is
when the rider asks, a short fade covers, and a longer one (`_low`) while her wings are at the bottom of a beat.

turn: 1 is a lean of 60 degrees to the right. climb: degrees of her way / 40, from 1 down to -2; while she stands in the air, metres a second up / 6. `root` never moves. The clips are level: nose and bank are the mod's."""
import os, sys, time
from fnmatch import fnmatch
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import flight, show
from flight import HZ, FPS, sm, keys, phase
from rig import A, lean_left, to_left

RISES = .80                                                                                # where in a beat (0 the top, .58 the bottom) the wings are level on their way up
EASY, STRONG, RACE = 2.6, 2.1, 1.75                                                        # seconds of a beat
QUICK = dict(ride_race=.25)                                                                # how much quicker than the middle one the way down is in it, and slower the way up: at full speed the push is what one sees
LEAN = 60.                                                                                 # degrees at turn 1
AFTER = .5

flight.HOLD.update(                                                                        # neck, head, tail: degrees in the body's own frame, nose up
    gather=dict(neck=[17, 24, 26, 21, 10, -4, -16, -22, -21, -15, -9, -5], head=-3, tail=[-7, -8, -8, -6, -4, -2, 0, 2, 3, 3, 2, 1, 0, 0, 0, 0]),      # drawn in, before she throws herself ahead: the neck folds a little, the head keeps looking
    arrow=dict(neck=[0, 0, 0, -1, -1, -1, -1, 0, 0, 0, 1, 1], head=1, tail=[-1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),                          # one line from the nose to the end of the tail
    peer=dict(neck=[6, 7, 5, 0, -7, -14, -19, -22, -23, -22, -20, -18], head=-16, tail=[0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0]),                  # looks down over the edge she is about to go over
    catch=dict(neck=[-6, -5, -1, 5, 9, 11, 10, 8, 5, 3, 2, 1], head=1, tail=[-10, -13, -13, -11, -8, -6, -4, -3, -2, -1, -1, -1, 0, 0, 0, 0]))             # the wings hold her, breast first; neck and tail are heavy
flight.LEGS.update(fold=(-70, -95, -88, 7, 36), stream=(-66, -92, -84, 8, 30), rest=(-63, -90, -81, 9, 32), lower=(-46, -78, -60, 12, 28))      # folded against the body with the toes closed; streaming behind; in the glide; let down a little. A rider sees them from behind all the time: they lie close, and what moves them is only the push and the weight
TOES = 1.0                                                                                    # how much of the spread between the toes goes when they are curled in as in `rest`


class Shut:
    """The rig, only that curled toes also draw together: flight.py curls them, but spread as they stand, and from behind a foot in the air looks like an open hand."""
    def __init__(s, r, f):
        s.r, s.f, s.at = r, f, 0; o = lambda n: np.degrees(np.arctan2(*r.dir(n)[[0, 2]])); s.off = {f'toe{k}_1_{x}': o(f'toe{k}_1_{x}') - o(f'toe2_1_{x}') for k in (1, 3) for x in 'LR'}
    def __getattr__(s, k): return getattr(s.r, k)
    def pose(s, t, aims, **k):
        for side, x in ((1, 'L'), (-1, 'R')):
            w = TOES * float(sm((s.f.legs[side][s.at][4] - 12) / 16.))
            for n in (f'toe1_1_{x}', f'toe3_1_{x}'): a = np.radians(-s.off[n] * w); c, u = np.cos(a), np.sin(a); t[n] = t[n] @ A([[c, 0, u], [0, 1, 0], [-u, 0, c]])
        b = float(s.f.b[s.at])
        if abs(b) > 1e-6:
            for n in flight.SPINE[1:5]: t[n] = to_left(-2.6 * b) @ lean_left(-2.0 * b) @ t[n]
            t['pelvis'] = lean_left(5. * b) @ t['pelvis']; W = to_left(-10. * b) @ lean_left(-3. * b)
            for n in FRONT: aims[n] = (to_left(-10. * b) @ lean_left(-3. * b * NEAR[n]) if n in NEAR else W) @ aims[n]
        return s.r.pose(t, aims, **k)


BREAK, BEATS, GAZE = .52, .30, 6.                                                                      # at turn 1: how far the inner wing gives way, and how many degrees the head looks further into it than the neck bends
OUT = A((5, 9, 12, 13, 13, 12, 10, 8, 5, 2, -1, -4, -7, -10, -12, -14.))                    # degrees the tail lies to the outer side at turn 1, joint by joint: its root is swung out against the turn, its end trails after her way
SPINE_ = flight.SPINE; NEAR = {n: max(0., 1 - i / 5.) for i, n in enumerate([*flight.NECK, 'head'])}; FRONT = [*flight.NECK, 'head', 'wing_arm_L', 'wing_arm_R', 'wing_forearm_L', 'wing_forearm_R']


class Flight(flight.Flight):
    """What a turn is under a rider's hand: seen from right behind she must not look like a board that is tipped. The breast turns and leans into it before the hips, the inner wing gives way at the elbow and hangs, the outer one reaches out, up and ahead, the tail lies in an S.
    And in straight flight she is never still: the wings feel their way, a slow wave runs down the tail, the neck goes with it."""

    def __init__(s, c, seconds, score, clock=((0., 0.),), period=7.8):
        super().__init__(c, seconds, score, clock, period); C, t = s.C, s.t; b = s.b = flight.spring(C['turn'] / 1.15, 11., .9); o = 1 - .75 * flight.drawn(np.clip(C['tuck'], 0, None)); late = flight.late
        def own(seed, tones):
            v = None
            for x in clock: a, z, lead, per = (*x, *(0., 1.6, period)[len(x) - 1:]); q = flight.wander(t - a + z, per, seed, tones); v = q if v is None else v + (q - v) * sm((t - a + lead) / lead)
            return v * C['quiet']
        calm = np.clip(1 - C['force'], 0, 1) * o; room = 1 - .7 * np.clip(C['force'], 0, 1) - .3 * np.clip((C['force'] - 1.3) / .3, 0, 1); both = own(71, (1, 2)); tilt = own(72, (1, 2, 3))
        for side in (1, -1):
            a = b * side * o; out, inn = np.maximum(a, 0), np.maximum(-a, 0); q = s.W[side]; e = 3.8 * both + 3.9 * side * tilt
            q['ea'] = q['ea'] + 1 * out - 1 * inn + calm * e; q['ef'] = q['ef'] + late((7 * out - 16 * inn) * room, .07) + late(calm * 1.5 * e, .16); q['wa'] = q['wa'] + (5 * inn - 8 * out) * room; q['wf'] = q['wf'] - 4 * late(out, .07); q['ta'] = q['ta'] - .05 * calm * side * tilt
            q['want'] = q['want'] + late(out, .12)[:, None, None] * A((7, 5, 3, 0.))[None, :, None] + late(calm * e, .24)[:, None, None] * A((.9, .5, .1, -.3))[None, :, None]
            q['bend'] = q['bend'] + (late(4.5 * out - 1.5 * inn, .16) + late(calm * .8 * e, .3))[:, None, None] * A((.7, 1., 1.1, 1.1))[None, None, :]
        inside = [2.53]
        for _ in range(15): inside.append(inside[-1] * 1.035 + 1.15)
        i = np.arange(16); S, U = own(73, (1, 2)), own(74, (1, 2)); wave = np.stack([late(S, .10 * k) for k in i], 1); lift = np.stack([late(U, .10 * k) for k in i], 1); w = np.interp(i, (0, 5, 15), (.3, 1., 1.9)); air = (.45 + .55 * np.clip(1 - C['force'], 0, 1))[:, None]
        s.tail_yaw = s.tail_yaw - np.stack([late(b, .05 + .022 * k) for k in i], 1) * (OUT + A(inside)) + 4.2 * wave * w * air; s.tail = s.tail + 2.6 * lift * w * air
        s.neck_yaw = s.neck_yaw + (.42 * late(own(75, (1, 2)), .1) * air[:, 0])[:, None]; s.neck = s.neck + (1.0 * own(76, (1, 2)) * air[:, 0])[:, None] * np.sin(np.pi * np.arange(12) / 11.)[None]
        for side in (1, -1): s.legs[side][:, 3] += 5 * np.maximum(b * side, 0) - 3 * np.maximum(-b * side, 0)

    def pose(s, i):
        if not isinstance(s.r, Shut): s.r = Shut(s.r, s)
        s.r.at = i; return super().pose(i)


over = lambda x: 1.0 * x                                                                   # what `turn` 1 is for the body's own steering
load = lambda x: 1 + .95 * x * x                                                           # what she weighs in such a turn: not the full 2 g of 60 degrees, or the wings look overloaded all the time
def leaning(x, k=1.): return dict(turn=1.15 * x * k, bank=LEAN * x * k, g=load(x * k), broken=BREAK * x * k, gaze=GAZE * x * k)


# ---- loops: (seconds, what stays the same at turn x and climb y, places on turn, places on climb, seconds of a beat)
LOOPS = dict(
    ride_glide=(5.2, lambda x, y: dict(leaning(x), hold={-1: 'sink', 0: 'glide', 1: 'rise'}[y], speed=27. + 5 * (y < 0), tuck=.20 * (y < 0), legs='rest' if y >= 0 else 'fold'), (-1, 0, 1), (-1, 0, 1), 0),
    ride_beat=(2 * EASY, lambda x, y: dict(leaning(x), broken=BEATS * x, force=1.02 + .14 * y, hold={-1: 'sink', 0: 'glide', 1: 'rise'}[y], legs='rest', speed=28.), (-1, 0, 1), (-1, 0, 1), EASY),
    ride_drive=(2 * STRONG, lambda x, y: dict(leaning(x), broken=BEATS * x, force=1.30 + .12 * (y > 0) - .12 * (y < 0), hold={-1: 'arrow', 0: 'fast', 1: 'climb'}[y], legs={-1: 'fold', 0: 'stream', 1: 'rest'}[y], speed=36. - 6 * (y > 0)), (-1, 0, 1), (-1, 0, 1), STRONG),
    ride_race=(2 * RACE, lambda x, y: dict(leaning(x), broken=BEATS * x, force=1.36 + .10 * (y > 0) - .10 * (y < 0), hold={-1: 'arrow', 0: 'arrow', 1: 'climb'}[y], legs={-1: 'fold', 0: 'stream', 1: 'rest'}[y], speed=48. - 8 * (y > 0)), (-1, 0, 1), (-1, 0, 1), RACE),      # with Sprint held, at 56 m/s: `ride_drive` looks lazy there after the stroke that threw her ahead
    ride_dive=(3.9, lambda x, y: dict(leaning(x, .6), g=.7 + .5 * abs(x), broken=.10 * x, tuck=1.12 if y < -1 else .78, buffet=.30 if y < -1 else .12, hold='dive', legs='fold', speed=50.), (-1, 0, 1), (-2, -1), 0),
    ride_plunge=(3.9, lambda x, y: dict(leaning(x, .5), g=.5, broken=0., tuck=1.9, close=22., buffet=1., hold='dive', legs='fold', speed=55.), (-1, 0, 1), (-2,), 0),
    ride_hover=(2 * STRONG, lambda x, y: dict(turn=.6 * x, broken=.12 * x, gaze=16. * x, force=1.32 + .20 * y, hold='hover', legs='hang', speed=8.), (-1, 0, 1), (-1, 0, 1), STRONG))
ENDS = {-2: '_steep', -1: '_sink', 0: '', 1: '_rise'}                                      # how the places on climb are called; a loop with one place, and the dive at 40 degrees down, are called by the plain name
def name(s, x, y): return s + ('' if LOOPS[s][3] == (y,) or s == 'ride_dive' and y == -1 else ENDS[y]) + {-1: '_left', 0: '', 1: '_right'}[x]
FIRST = dict(ride_glide=0, ride_beat=0, ride_drive=0, ride_race=0, ride_dive=-1, ride_plunge=-2, ride_hover=0)            # the place on climb an answer comes from and leads to


# ---- answers
def stroke(*k):
    """Where the wings are in their beat over time, through (second, part of a beat): no corner, never backwards. A third value is how fast it goes there, beats a second. -> (p, its rate), both functions of the time"""
    t, p = A([x[0] for x in k], float), A([x[1] for x in k], float); d = np.diff(p) / np.diff(t); s = np.zeros(len(k)); h = np.diff(t)
    for i in range(1, len(k) - 1): a, b = 2 * h[i] + h[i-1], h[i] + 2 * h[i-1]; s[i] = 0 if d[i-1] * d[i] <= 0 else (a + b) / (a / d[i-1] + b / d[i])
    for i, x in enumerate(k): s[i] = x[2] if len(x) > 2 else s[i]
    def f(u):
        i = np.clip(np.searchsorted(t, u, 'right') - 1, 0, len(t) - 2); q = np.clip((u - t[i]) / h[i], 0, 1); a, b, c, e = p[i], p[i+1], s[i] * h[i], s[i+1] * h[i]; v = a + q * c + q * q * (3 * (b - a) - 2 * c - e) + q ** 3 * (2 * (a - b) + c + e); return v + np.maximum(0, u - t[-1]) * s[-1] + np.minimum(0, u - t[0]) * s[0]
    f.keys = k; return f


RATE = 1 / STRONG
ROUND = (.0, 1.44)                                                                         # the roll itself, seconds
def turned(t): u = np.clip((np.asarray(t, float) - ROUND[0]) / (ROUND[1] - ROUND[0]), 0, 1); u = u ** .86; return 360 * sm(u)      # goes sooner than it comes to rest


def flap(x): return dict(beat=stroke((0, RISES, .35), (.32, 1.0), (1.02, 1.56), (1.60, 1 + RISES), (2.2, 1 + RISES + .02, 0)), force=[(0, 0), (.28, 1.26), (1.25, 1.34), (2.1, 0)], broken=[(0, BREAK * x), (.30, .8 * BEATS * x), (1.10, BEATS * x), (2.1, BREAK * x)], g=[(.3, load(x)), (.72, load(x) + .8), (1.5, load(x))], splay=[(.3, 0), (.7, 4), (1.3, 0)])


def surge(x):
    """Both wings far back and high, one mighty stroke that ends ahead of her, the body one line."""
    return dict(beat=stroke((0, RISES, .35), (.38, 1.0), (.47, 1.03), (.98, 1.56), (1.60, 1 + RISES, RATE)), force=[(0, 0), (.32, 1.42), (.66, 1.74), (1.08, 1.68), (1.60, 1.30)], broken=[(0, BREAK * x), (.26, 0), (.85, 0), (1.55, BEATS * x)], turn=[(0, 1.15 * x), (.34, .55 * x), (.80, .6 * x), (1.55, 1.15 * x)], sweep=[(0, 0), (.38, -19), (.52, -18), (.98, 19), (1.56, 0)], twist=[(.28, 0), (.64, .13), (1.1, 0)], splay=[(.36, 0), (.72, 7), (1.2, 0)],
                hold=[(0, 'glide'), (.36, 'gather', .36), (.90, 'arrow', .50), (1.60, 'fast', .6)], legs=[(0, 'rest'), (1.5, 'stream', 1.4)], g=[(.28, load(x)), (.72, load(x) + 1.3), (1.4, load(x))], speed=[(.3, 27), (1.3, 38), (1.6, 36)], jaw=[(.1, 2), (.4, 7), (1.2, 2)])


def tuck(x):
    """Looks over the edge, gathers once, and lets herself fall over that side: its wing first."""
    return dict(tuck=[(.08, 0), (.80, .80), (1.1, .78)], lift=[(0, 0), (.22, 9), (.62, 0)], broken=[(0, BREAK * x), (.34, .66 * x), (1.0, .10 * x)], gaze=[(0, 13. * x), (.30, 26. * x), (1.05, 7.8 * x)], lead=1, hold=[(0, 'glide'), (.46, 'peer', .46), (1.1, 'dive', .68)], legs=[(0, 'rest'), (1.1, 'fold', 1.05)], buffet=[(.5, 0), (1.1, .12)], speed=[(.2, 27), (1.1, 50)], g=[(0, load(x)), (.5, .45), (1.1, .7 + .5 * abs(x))])


def unfold(x):
    """The wings go open, the air takes hold of them and bends them, breast first; then it lets go slowly."""
    a = .7 + .5 * abs(x); return dict(tuck=[(0, .78), (.46, 0)], ahead=[(0, .08), (.5, .08), (.9, 0)], lift=[(.06, 0), (.58, 13), (1.45, 0)], twist=[(.05, 0), (.52, -.15), (1.35, 0)], splay=[(.1, 0), (.55, 6), (1.3, 0)], broken=[(0, .10 * x), (.4, .02 * x), (1.5, BREAK * x)], buffet=[(0, .12), (.3, .35), (.8, 0)], g=[(.08, a), (.62, 3.9), (.82, 3.8), (1.5, load(x))], hold=[(0, 'dive'), (.70, 'catch', .62), (1.5, 'glide', .75)], legs=[(0, 'fold'), (1.5, 'rest', 1.3)], speed=[(.2, 50), (1.5, 27)])


def burst(x):
    """As unfold, out of shut wings: the air tears the fingers open before the arms."""
    return dict(tuck=[(.05, 1.9), (.66, 0)], close=[(0, 22.), (.40, 0)], ahead=[(0, .17), (.8, .17), (1.3, 0)], lift=[(.20, 0), (.80, 14), (1.75, 0)], twist=[(.15, 0), (.72, -.17), (1.6, 0)], splay=[(.3, 0), (.76, 7), (1.6, 0)], buffet=[(0, 1.), (.25, 1.35), (.95, 0)], g=[(.15, .5), (.82, 4.3), (1.02, 4.2), (1.8, load(x))], hold=[(0, 'dive'), (.90, 'catch', .75), (1.8, 'glide', .85)], legs=[(0, 'fold'), (1.8, 'rest', 1.5)], speed=[(.3, 55), (1.8, 27)])


def brake(x):
    """Wings ahead and flat against the air, the breast comes up, the legs sink down by themselves; one heavy push to hang on."""
    return dict(beat=stroke((0, RISES, .30), (.40, .99), (.66, 1.04), (1.34, 1.56), (2.0, 1 + RISES, RATE)), force=[(0, 0), (.36, .95), (.80, 1.05), (1.15, 1.55), (2.0, 1.32)], sweep=[(0, 0), (.46, 23), (.72, 21), (1.4, 6), (2.0, 0)], twist=[(.05, 0), (.46, -.27), (.75, -.22), (1.3, 0)], splay=[(.1, 0), (.5, 8), (1.4, 0)], lift=[(.0, 0), (.45, 6), (1.1, 0)],
                hold=[(0, 'glide'), (.50, 'gather', .48), (1.7, 'hover', 1.15)], legs=[(0, 'rest'), (1.9, 'hang', 1.6)], g=[(.1, load(x)), (.55, 2.9), (.85, 2.6), (1.7, 1.)], speed=[(.2, 27), (1.3, 9), (2., 8)], jaw=[(.1, 2), (.55, 8), (1.4, 2)])


def tip(x):
    """The nose falls, the wings go back and high, and the first stroke throws her ahead."""
    return dict(beat=stroke((0, RISES, RATE), (.44, 1.0), (.54, 1.03), (1.08, 1.56), (1.65, 1 + RISES, RATE)), force=[(0, 1.32), (.45, 1.40), (.80, 1.58), (1.65, 1.30)], sweep=[(0, 0), (.46, -17), (.60, -15), (1.08, 13), (1.6, 0)], twist=[(.3, 0), (.74, .13), (1.25, 0)], hold=[(0, 'hover'), (.62, 'gather', .60), (1.15, 'arrow', .55), (1.65, 'fast', .5)], legs=[(0, 'hang'), (1.65, 'stream', 1.5)], g=[(.1, 1.), (.45, .8), (.85, 1.9), (1.6, load(x))], speed=[(.3, 8), (1.6, 34)])


def whip(x):
    """A hard turn begins, over the side x: the head goes there first, the inner wing drops and draws in, the outer one is thrown up and reaches, the tail swings against it. Shown as it is, not mixed by `turn`: that number follows her lean, and all this comes before she leans."""
    return dict(turn=[(0, 0), (.36, 1.40 * x), (1.0, 1.15 * x)], bank=[(0, 0), (.52, LEAN * x), (1.0, LEAN * x)], broken=[(0, 0), (.26, .74 * x), (.98, BREAK * x)], gaze=[(0, 0), (.40, GAZE * x), (.98, GAZE * x)], g=[(.10, 1.), (.50, 2.6), (1.0, load(x))], lead=1, legs='rest', twist=[(.05, 0), (.36, -.07), (.95, 0)], lift=[(0, 0), (.24, 6), (.8, 0)], splay=[(.1, 0), (.4, 4), (1., 0)])


def roll(k):
    """Once round over the side k (1 right). The wing of that side drops and shuts first, the other one throws her over; both lie close while she is round, and catch her as they open."""
    return dict(bank=lambda t: k * turned(t), broken=[(0, 0), (.14, .95 * k), (.50, .15 * k), (1.0, 0)], tuck=[(.0, 0), (.36, 1.55), (.80, 1.55), (1.30, 0)], ahead=[(.6, 0), (.86, .14), (1.26, .14), (1.55, 0)], gaze=[(0, 0), (.16, 36. * k), (.70, 14. * k), (1.3, 0)], turn=[(0, 0), (.16, 1.3 * k), (.55, .3 * k), (1.1, 0)], lift=[(0, 0), (.15, 8), (.45, 0), (1.05, 0), (1.32, 8), (1.6, 0)], twist=[(.9, 0), (1.28, -.11), (1.6, 0)],
                g=[(0, 1.), (.28, 1.8), (.72, .3), (.98, .5), (1.34, 2.3), (1.6, 1.4)], lead=1, hold=[(0, 'glide'), (.60, 'arrow', .60), (1.6, 'glide', .75)], legs=[(0, 'rest'), (.80, 'fold', .80), (1.6, 'rest', .8)], speed=[(0, 27), (.5, 34), (1.6, 28)], jaw=[(.1, 2), (.4, 7), (1.2, 2)])


def bump(x):
    """She has struck ground or rock and flies on: the blow runs up her neck like a whip, throws the wings up and one of them back; a short hard stroke catches her."""
    return dict(beat=stroke((0, RISES, .35), (.25, 1.0), (.74, 1.52), (1.1, 1 + RISES, 0)), force=[(0, 0), (.24, .62), (.60, .95), (1.08, 0)], blow=[(0, 0), (.12, 17), (.36, -13), (.62, 6), (.95, 0)], lift=[(0, 0), (.13, 13), (.52, 0)], broken=[(0, BREAK * x), (.14, .72 + .1 * x), (.56, BEATS * x), (1.08, BREAK * x)], buffet=[(0, 0), (.10, 1.25), (.62, 0)], splay=[(.02, 0), (.14, 9), (.75, 0)], twist=[(0, 0), (.13, -.12), (.6, 0)],
                g=[(0, load(x)), (.12, 3.6), (.32, .4), (.60, load(x) + 1.1), (1.05, load(x))], jaw=[(.02, 2), (.15, 15), (.7, 2)], lids=[(0, 0), (.08, 1), (.30, 1), (.55, 0)], hold=[(0, 'glide'), (.17, 'catch', .16), (.45, 'gather', .26), (1.06, 'glide', .55)], legs='rest', speed=[(.05, 27), (.35, 21), (1.1, 26)])


# answer: (from, to, over at, what changes at turn x, which turns)
ALL = (-1, 0, 1)
LINKS = dict(
    ride_flap=('ride_glide', 'ride_glide', 2.2, flap, ALL), ride_surge=('ride_glide', 'ride_drive', 1.60, surge, ALL), ride_tuck=('ride_glide', 'ride_dive', 1.1, tuck, ALL),
    ride_fold=('ride_dive', 'ride_plunge', .9, lambda x: dict(tuck=[(0, .78), (.72, 1.9)], close=[(.15, 0), (.72, 22.)], buffet=[(0, .12), (.9, 1.)], hold='dive', legs='fold'), ALL),
    ride_unfold=('ride_dive', 'ride_glide', 1.5, unfold, ALL), ride_burst=('ride_plunge', 'ride_glide', 1.8, burst, ALL), ride_brake=('ride_glide', 'ride_hover', 2.0, brake, ALL), ride_bump=('ride_glide', 'ride_glide', 1.1, bump, ALL), ride_tip=('ride_hover', 'ride_drive', 1.65, tip, ALL),
    ride_whip_right=('ride_glide', 'ride_glide', 1.0, lambda x: whip(1), (0,)), ride_whip_left=('ride_glide', 'ride_glide', 1.0, lambda x: whip(-1), (0,)), ride_roll_right=('ride_glide', 'ride_glide', 1.6, lambda x: roll(1), (0,)), ride_roll_left=('ride_glide', 'ride_glide', 1.6, lambda x: roll(-1), (0,)))
GOES = dict(ride_whip_right=1, ride_whip_left=-1)                                         # they lead from the straight glide into this turn
BOTTOM = dict(ride_flap=('ride_beat', .28), ride_surge=('ride_drive', .28), ride_brake=('ride_beat', .26), ride_tip=('ride_hover', .26))      # answers that have a version of their own (`_low`) for wings that are at the bottom of a beat: the loop it is cut out of, and how much later everything in it comes
DOWN = .58
DOWNS = (.49, RISES)                                                                     # the part of a beat in which `_low` is the right version (rideblend.py measures it)


def lead_of(T): return T * int(np.ceil(21. / T))


def stroked(s, u):
    """Where in its beat a loop is `u` beats after it began (0 the top, .58 the bottom); it begins at RISES"""
    e, m = QUICK.get(s, 0.), .487; return RISES + u + e / (2 * np.pi) * (np.sin(2 * np.pi * (u - m)) + np.sin(2 * np.pi * m))


def loop(s, x, y):
    """-> joints rest -> posed, one picture more than the loop is long"""
    T, f, _, _, b = LOOPS[s]; a = lead_of(T); k = f(x, y); k.update(dict(rate=1 / b, at=(a, RISES)) if b else {})
    if s in QUICK: k.update(rate=lambda t: np.gradient(stroked(s, (t - a) / b), t), sweep=lambda t: -7. * np.cos(2 * np.pi * stroked(s, (t - a) / b)))      # and the wings reach back at the top, ahead at the bottom
    return Flight(show.dragon(), a + T + .1, k, period=T).frames(a, a + T)


# Her wings held still while the key to fly on is down: two strokes, then three or four seconds of this, again and again. So it is seen more than anything else she does, and it always begins at its first picture. Two more of it to take in turn with `ride_glide`: she looks
# down at the land on one side, then ahead again before the four seconds are over; a gust comes under one wing, she gives way to it and puts it right with the other. Seconds from the beginning; its first picture is that of `ride_glide` to half a degree, so all that leads into it and out of it leads into these too
SOARS = dict(
    ride_soar_left=dict(gaze=[(.45, 0), (1.35, -30), (2.05, -34), (3.05, 3), (3.7, 0)], look=[(.5, 0), (1.35, -11), (2.0, -9), (2.9, 1), (3.6, 0)], bank=[(.25, 0), (.75, -5), (1.35, 0), (2.1, 6), (2.8, 0), (3.3, -3), (4.1, 0)], broken=[(.9, 0), (1.35, .13), (2.0, 0), (2.6, 0), (3.0, -.07), (3.6, 0)], g=[(.7, 1), (1.05, 1.20), (1.55, .90), (2.2, 1.04), (3.0, 1)], lift=[(.7, 0), (1.15, 3.2), (1.9, -1.5), (2.8, 1.2), (3.8, 0)], twist=[(1.0, 0), (1.35, .05), (1.8, -.02), (2.4, 0)], splay=[(.8, 0), (1.2, 3), (1.9, -1), (2.7, 0)]),
    ride_soar_right=dict(gaze=[(.75, 0), (1.55, 24), (2.35, 27), (3.3, -4), (4.0, 0)], look=[(.7, 0), (1.5, -5), (2.2, -13), (3.1, 2), (3.8, 0)], bank=[(.4, 0), (1.0, 6), (1.7, -2), (2.4, -6), (3.2, 0)], broken=[(.5, 0), (.95, -.10), (1.6, 0), (2.0, 0), (2.45, .12), (3.1, 0)], g=[(.3, 1), (.7, .90), (1.3, 1.12), (1.9, 1), (2.2, 1.0), (2.55, 1.16), (3.0, .95), (3.7, 1)], lift=[(.3, 0), (.8, -2), (1.4, 2.4), (2.1, 0), (2.6, 2.8), (3.6, 0)], twist=[(2.1, 0), (2.45, .05), (3.0, 0)], splay=[(2.0, 0), (2.5, 3), (3.2, 0)]))


def soars(m):
    T, f, _, _, _ = LOOPS['ride_glide']; a = lead_of(T); k = f(0, 0); k.update({n: [(a + l + t, v) for l in (-2 * T, -T, 0) for t, v in x] for n, x in SOARS[m].items()}); return Flight(show.dragon(), a + T + .1, k, period=T).frames(a, a + T)


def later(own, d):
    """The same answer for wings that are at the bottom of a beat: they rise all the way first, everything else waits for them."""
    o = {}
    for k, v in own.items(): o[k] = [(t[0] + d * (i > 0 or t[0] > 0), *t[1:]) for i, t in enumerate(v)] if isinstance(v, list) else v
    return o


def link(n, x, low=False):
    a, b, end, own, _ = LINKS[n]; own = own(x)
    if low: a, d = BOTTOM[n]; own = later(own, d); end += d; k = own['beat'].keys; own['beat'] = stroke((0, DOWN, 1 / LOOPS[a][4]), *((t[0] + d, *t[1:]) for t in k[1:]))
    (Ta, fa, _, ya, ba), (Tb, fb, _, yb, bb) = LOOPS[a], LOOPS[b]; xb = GOES.get(n, x); qa, qb = fa(x, FIRST[a]), fb(xb, FIRST[b]);
    if low: own.update({k: [(0, qa.get(k, own[k][0][1])), *own[k][1:]] for k in ('force', 'hold', 'legs') if isinstance(own.get(k), list)})      # it begins in the middle of that loop
    lead = lead_of(Ta); S = {}; g = lambda q, k: q.get(k, flight.NAMES[k])
    if 'beat' in own:
        p = own.pop('beat'); u = np.arange(int((lead + end + 1.) * HZ)) / HZ; r = np.gradient(p(u - lead), 1 / HZ); r = np.where(u < lead, 1 / ba if ba else 0., r); S['rate'] = lambda t, r=r, u=u: np.interp(t, u, r); S['at'] = (lead, DOWN if low else RISES)
    elif bb or ba: raise SystemExit(n + ': no beat given')
    for k in flight.NAMES:
        if k == 'rate': continue
        va, vb = g(qa, k), g(qb, k); w = own.get(k)
        if w is None: S[k] = va if va == vb else [(lead + .05, va), (lead + min(end - .1, 1.2), vb)]
        elif callable(w): S[k] = lambda t, w=w: w(t - lead)
        elif isinstance(w, list): S[k] = [(lead + v[0], *v[1:]) for v in w]
        else: S[k] = w
    for k, d in (('hold', 'glide'), ('legs', 'rest')):
        v = own.get(k); p, q = qa.get(k, d), qb.get(k, d)
        S[k] = v if isinstance(v, str) else [(0., v[0][1]), *((lead + s[0], *s[1:]) for s in v[1:])] if v else p if p == q else [(0., p), (lead + end - .05, q, end - .1)]
    if 'lead' in own: S['lead'] = own['lead']
    return Flight(show.dragon(), lead + end + .1, S, clock=((lead, 0., 1.6, Ta), (lead + end, 0., min(1.2, end), Tb)), period=Ta).frames(lead, lead + end), end


# ---- the layers' own numbers: what goes at another time than the wings
SWING = dict(zip(flight.TAIL, (4.4, 4.64, 4.71, 4.6, 4.51, 4.43, 4.27, 4.12, 3.98, 3.85, 3.72, 3.71, 3.71, 3.81, 3.93, 4.05)))      # degrees each joint of the tail turns when the number `look` is 1 off its middle (4)
AGAINST = dict(zip(flight.TAIL, (-.84, -.89, -.92, -.93, -.94, -.95, -.96, -.97, -.98, -1., -1.02, -1.07, -1.12, -1.19, -1.27, -1.35)))      # and to the outer side when `turn` is 1. That number is the quicker one: the end of the tail first goes a little against the way it will take, `look` carries it over, and so the swing runs down the tail instead of throwing all of it out at once. In a steady turn the two together are what they have always been
SWINGS = dict(ride_tail_left_left=(3, -1), ride_tail_left_right=(3, 1), ride_tail_right_left=(5, -1), ride_tail_right_right=(5, 1))      # the four corners of the layer: the tail to that side, she turning to this one -> look, turn


def swing(look, turn):
    """What the layer `tail` adds at these two numbers (one or many), about each joint's own upright axis. -> joint: quaternions that come after the joint's own"""
    r = show.dragon().rig; o = {}
    for n, d in SWING.items():
        a = r.rest()[r.i(n)][:3, :3].T @ A((0, 1., 0)); h = np.radians(d * (np.asarray(look, float) - 4) - AGAINST[n] * np.asarray(turn, float)) / 2; o[r.i(n)] = np.concatenate([np.sin(h)[..., None] * (a / np.linalg.norm(a)), np.cos(h)[..., None]], -1)
    return o


def swung(Q, look, turn):
    """The same picture with the tail as the layer has it there."""
    import limp; Q = np.array(Q, float)
    for j, q in swing(look, turn).items(): Q[:, j] = limp.qm(Q[:, j], q)
    return Q


def shape(a): return np.sign(a) * np.minimum(1, np.abs(a) / LEAN) ** .6                    # how far a turn shows: a gentle one already does


TURNS, HEADS, TAILS = (7.0, 1.), (5.6, .9), (3.0, .5)                                       # springs: their own speed (rad/s) and how they are damped


NUMBERS = dict(comment='A = the lean the rider asks for, B = the lean she has, degrees, right positive, both within bankAtTurn1; shape(a) = sign(a) * (|a| / bankAtTurn1) ^ power. Each number = middle + sign * a spring (speed in radians a second, damping) that runs after `asked` * shape(A) + `ahead` * (A - B) / bankAtTurn1 + `has` * shape(B) + `rolls` * (degrees a second B changes by) / 100, never further than `most` from the middle. Once a picture, on every screen.', power=.6,
               turn=dict(middle=0, sign=1, speed=TURNS[0], damping=TURNS[1], asked=1, most=1), ridden=dict(middle=4, sign=1, speed=HEADS[0], damping=HEADS[1], asked=.30, ahead=.75, most=.9), look=dict(middle=4, sign=-1, speed=TAILS[0], damping=TAILS[1], has=.45, rolls=.4, most=.9))


def numbers(asked, lean, seconds):
    """What the mod gives the graph while she is ridden in the air, from the lean the rider asks for and the lean she has (degrees, right positive), `seconds` from one value to the next. -> turn, ridden, look"""
    asked, lean = np.clip(asked, -LEAN, LEAN), np.clip(lean, -LEAN, LEAN); d = seconds
    def spring(x, k):
        w, z = k; y = np.empty(len(x)); p, v = x[0], 0.
        for i, a in enumerate(x): v = (v + d * w * w * (a - p)) / (1 + 2 * d * z * w + d * d * w * w); p += d * v; y[i] = p
        return y
    turn = spring(shape(asked), TURNS); rolls = np.gradient(lean, d) / 100.
    return turn, 4 + np.clip(spring(.30 * shape(asked) + .75 * (asked - lean) / LEAN, HEADS), -.9, .9), 4 - np.clip(spring(.45 * shape(lean) + .4 * rolls, TAILS), -.9, .9)


def parts(m):
    """a clip's name -> (answer, turn, whether it is the version from the bottom of a beat)"""
    if m in LINKS or m in SOARS: return m, 0, False
    n, x = (m[:m.rindex('_')], {'left': -1, 'right': 1}[m[m.rindex('_') + 1:]]) if m.endswith(('_left', '_right')) else (m, 0); return n.removesuffix('_low'), x, n.endswith('_low')


def one(W, m):
    """A clip by its name, written as clips.py writes its own."""
    import clips
    t0 = time.time(); M = None
    if m in SOARS: T, M = LOOPS['ride_glide'][0], soars(m)
    else:
        for s, (T, _, xs, ys, _) in LOOPS.items():
            if at := next(((x, y) for x in xs for y in ys if name(s, x, y) == m), None): M = loop(s, *at); break
    if M is not None:
        Q, X = clips.local(M); seam = np.degrees(2 * np.arccos(np.clip(np.abs((Q[0] * Q[-1]).sum(1)), 0, 1))).max(); Q[-1], X[-1] = Q[0] * np.sign((Q[0] * Q[-1]).sum(1, keepdims=True)), X[0]
        np.savez(f'{W}/{m}.npz', Q=clips.still(Q).astype('f4'), X=X.astype('f4'), next=np.array(T), loop=np.array(1)); return f'LOOP {m} {len(Q) - 1} pictures, seam {seam:.3f} degrees, {time.time() - t0:.0f} s'
    n, x, low = parts(m); a, b, _, _, _ = LINKS[n]; a = BOTTOM[n][0] if low else a; M, end = link(n, x, low); Q, X = clips.local(M); z = np.load(f'{W}/{name(b, GOES.get(n, x), FIRST[b])}.npz'); L = len(z['Q']) - 1; k = len(Q) - 1; i = np.arange(k + 1 + int(AFTER * FPS)); j = (i - k) % L; Qb, Xb = z['Q'][j].astype(float), z['X'][j].astype(float); Q = clips.still(Q); Q, X = (np.concatenate([v, np.repeat(v[-1:], len(i) - k - 1, 0)]) for v in (Q, X))
    u = min(.8, end * .5); w = sm((i / FPS - end + u) / u)[:, None, None]; r = show.dragon().rig; off = np.degrees(2 * np.arccos(np.clip(np.abs((Q[k] * Qb[k]).sum(1)), 0, 1))); Q, X = clips.slerp(Q, Qb, w), X * (1 - w) + Xb * w; za = np.load(f'{W}/{name(a, x, FIRST[a])}.npz'); f = int(round((DOWN - RISES) % 1 * LOOPS[a][4] * FPS)) if low else 0; on = np.degrees(2 * np.arccos(np.clip(np.abs((Q[0] * za['Q'][f]).sum(1)), 0, 1)))
    np.savez(f'{W}/{m}.npz', Q=clips.still(Q).astype('f4'), X=X.astype('f4'), next=np.array(end), loop=np.array(0)); return f'LINK {m} {end} s; begins {on.max():.2f} degrees off at {r.names[int(on.argmax())]}; led home {off.max():.1f} at {r.names[int(off.argmax())]}, {time.time() - t0:.0f} s'


# how long each takes to come in, along SmoothStep. An answer has up to four names: its own out of the glide (or the dive, the hover) in a moment; `_high` the same clip out of a beat or another answer, longer, or the wings are thrown; `_low` out of the bottom of a beat; `_again` the same clip as `_high`, for the next one while one is shown
FADES = dict(ride_glide=.45, ride_soar_left=.45, ride_soar_right=.45, ride_beat=.40, ride_drive=.35, ride_race=.35, ride_dive=.40, ride_plunge=.45, ride_hover=.40, ride_fold=.30, ride_unfold=.30, ride_burst=.30); ANSWERS, LOW, AGAIN = .20, .30, .40; SOFT = dict(ride_tuck=.30, ride_bump=.08, ride_take_off=.16, ride_rise_up=.15)          # an answer that begins gently takes longer to come in, or the wings are thrown there
HIGH = dict(ride_flap=.42, ride_surge=.42, ride_tuck=.55, ride_whip_right=.45, ride_whip_left=.45, ride_brake=.45, ride_bump=.22, ride_roll_right=.50, ride_roll_left=.50, ride_tip=.45, ride_unfold=.42, ride_burst=.42)
TWICE = ('ride_flap', 'ride_surge', 'ride_bump', 'ride_roll_right', 'ride_roll_left')                    # may follow themselves
LEAVE = dict(ride_bump=.5, ride_flap=1.60, ride_surge=1.30, ride_tuck=.40, ride_fold=.40, ride_unfold=1.0, ride_burst=1.3, ride_brake=1.2, ride_tip=1.2, ride_whip_right=.6, ride_whip_left=.6, ride_roll_right=1.40, ride_roll_left=1.40)       # the second from which anything may follow
LOOPFROM = dict(ride_flap=1.60, ride_bump=1.1)                                                              # an answer with a beat goes over into a loop only when its wings are where every loop begins: at its end, or here
PRESS = dict(ride_bump=(.30, .74), ride_flap=(.34, 1.02), ride_surge=(.44, 1.02), ride_brake=(.25, 1.30), ride_tip=(.52, 1.10), ride_unfold=(.30, 1.05), ride_burst=(.45, 1.35))      # when the wings really press
# what an answer adds to the mod's own lean: nose up, over to the right, metres up; (second, value), at rest at every key
ADDS = dict(ride_bump=([(0, 0), (.16, 8), (.44, -5), (1.1, 0)], [(0, 0), (.14, 6), (.42, -4), (1.1, 0)], [(0, 0), (.20, .55), (.6, .10), (1.1, 0)]), ride_flap=([(0, 0), (.30, -2), (.85, 3), (2.0, 0)], [(0, 0)], [(0, 0)]), ride_surge=([(0, 0), (.36, 5), (.80, -4), (1.6, 0)], [(0, 0)], [(0, 0), (.36, -.25), (.85, .45), (1.6, 0)]), ride_brake=([(0, 0), (.80, 43), (2.0, 40)], [(0, 0)], [(0, 0)]), ride_tip=([(0, 40), (.60, -6), (1.6, 0)], [(0, 0)], [(0, 0)]), ride_roll_right=([(0, 0), (.45, 4), (1.0, -3), (1.6, 0)], turned, [(0, 0), (.4, .5), (1.0, -1.), (1.6, 0)]), ride_roll_left=([(0, 0), (.45, 4), (1.0, -3), (1.6, 0)], lambda t: -turned(t), [(0, 0), (.4, .5), (1.0, -1.), (1.6, 0)]))
HANGS = 40.                                                                                # degrees nose up in the hover, the mod's


def fades(m): return LOW if m.endswith('_low') else FADES.get(m, SOFT.get(m, ANSWERS))
def loop_from(n): return LOOPFROM.get(n, LINKS[n][2] if n in BOTTOM else LEAVE[n])


def lows(m):
    """[[from, to], ...]: the seconds of a clip in which her wings are at the bottom, and the next answer has to be the `_low` one"""
    if m in LOOPS: T = LOOPS[m][4]; u = np.arange(0, 1.0001, .001); at = float(np.interp(1 + DOWNS[0], stroked(m, u), u)); return [[round(k * T + at * T, 2), round(min(LOOPS[m][0], (k + 1) * T), 2)] for k in range(int(round(LOOPS[m][0] / T)))] if T else []
    n, x, low = parts(m); own = LINKS[n][3](0)
    if 'beat' not in own: return []
    p = own['beat']; d = 0
    if low: d = BOTTOM[n][1]; k = p.keys; p = stroke((0, DOWN, 1 / LOOPS[BOTTOM[n][0]][4]), *((t[0] + d, *t[1:]) for t in k[1:]))
    t = np.arange(0, LINKS[n][2] + d, .01); v = p(t); on = t[(v > 1 + DOWNS[0]) & (v < 1 + DOWNS[1])]; return [[round(float(on[0]), 2), round(float(on[-1]), 2)]] if len(on) else []


def adds(n, t):
    """nose up, roll right, metres up of an answer at its second t"""
    k = ADDS.get(n); t = np.atleast_1d(np.asarray(t, float)); return np.zeros((len(t), 3)) if k is None else np.stack([keys(t, k[0]), k[1](t) if callable(k[1]) else keys(t, k[1]), keys(t, k[2])], 1)


def every(): return [name(s, x, y) for s, (_, _, xs, ys, _) in LOOPS.items() for y in ys for x in xs] + [*SOARS], [n + l + {-1: '_left', 0: '', 1: '_right'}[x] for n, v in LINKS.items() for l in (('', '_low') if n in BOTTOM else ('',)) for x in v[4]]


PERFORMED = ('ride_take_off', 'ride_rise_up')                                              # her take-off with a rider, from the ground into these loops: standing.py makes it (`ride_up`)


# ---- the table and the file for the game
def place(m):
    """a clip's name -> (state, its place on turn, on climb), for clips.py's table"""
    if m in SOARS: return m, 0, 0
    for n, (_, _, xs, ys, _) in LOOPS.items():
        for x in xs:
            for y in ys:
                if name(n, x, y) == m: return n, x, y if len(ys) > 1 else 0
    n, x, low = parts(m); return n + '_low' * low, x, 0


ON = {f'ride_{l}': {f'ride_{l}_on': .45} for l in ('glide', 'beat', 'drive', 'race', 'hover', 'dive')}      # the same loop once more, for after a rider's fire: it goes on at the place of the beat where burn_<loop> (aim.py) was


def says(m, e):
    """What the mod has to know about a state besides its clips; e: its entry in the table"""
    r_ = lambda v: [round(float(x), 2) for x in v]
    if m in SOARS: e['round'] = 'ride_glide'; return                                        # its other places on turn and climb are the glide's
    if low := lows(m): e['low'] = low
    if m in LOOPS: e.update(dict(leaveEvery=LOOPS[m][4]) if LOOPS[m][4] else {}); e.update(dict(on=ON[m]) if m in ON else {}); return
    n, _, low = parts(m); d = BOTTOM[n][1] if low else 0.; e['leaveFrom'], e['loopFrom'] = round(LEAVE[n] + d, 2), round(loop_from(n) + d, 2)
    if n in PRESS: e['press'] = r_(v + d for v in PRESS[n])
    if not low: e['also'] = {**({n + '_high': HIGH[n]} if n in HIGH else {}), **({n + '_again': AGAIN} if n in TWICE else {})}
    if n in ADDS: u = np.arange(0, LINKS[n][2] + d + .001, .05); e['added'] = np.round(np.c_[u, adds(n, np.maximum(0, u - d))], 2).tolist()


FILE = 'dragon-ride-'; PARTS = ('states', 'links', 'layer', 'push', 'flame', 'moments')
def write(W, folder):
    """Her clips for a rider as a file of their own, and what they say into the one table; the other files and their entries stay as they are."""
    import json, clips; T = json.load(open(f'{folder}/dragon-flight.json')); t = clips.write(W, f'{folder}/{FILE}', 'fly'); [says(n, e) for k in ('states', 'links') for n, e in t[k].items() if e and n not in PERFORMED]; f = f'models/{FILE}clips.glb'
    for k in PARTS: T[k] = dict(sorted({**{n: v for n, v in T[k].items() if not n.startswith('ride_')}, **t[k]}.items()))
    T['files'][f] = sorted(x for k in ('states', 'links', 'layer') for e in t[k].values() for x in e['clips']); T['ride'] = dict(bankAtTurn1=LEAN, wayAtClimb1=40., riseAtClimb1=6., hangs=HANGS, numbers=NUMBERS); clips.tell(T, f'{folder}/dragon-flight.json')


def tails(folder):
    """The pictures of the layer `tail` and her springs alone, put into a written file and its table: every other clip stays bit by bit."""
    import json, struct, clips; path = f'{folder}/{FILE}clips.glb'; b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; d, blob = json.loads(b[20:20 + n]), bytearray(b[28 + n:]); acc, views, nodes = d['accessors'], d['bufferViews'], d['nodes']; rig = show.dragon().rig
    was = {a['name']: a for a in d['animations'] if a['name'].startswith('ride_tail_')}; assert {'ride_tail_left', 'ride_tail_right'} <= set(was), 'they are in already'
    def held(a):                                                                             # a still picture: the turn of every joint that isn't as it was built
        o = {}
        for c in a['channels']:
            if c['target']['path'] != 'rotation': continue
            k = acc[a['samplers'][c['sampler']]['output']]; v = views[k['bufferView']]; at = v.get('byteOffset', 0) + k.get('byteOffset', 0); o[nodes[c['target']['node']]['name']] = np.frombuffer(bytes(blob[at:at + 8]), '<i2') / 32767
        return o
    l, r = held(was['ride_tail_left']), held(was['ride_tail_right']); level = {j: (l[j] + r[j]) / np.linalg.norm(l[j] + r[j]) for j in SWING}      # they lay the same way off to both sides, so between them is the tail as it was
    import limp; new = []
    for m, (look, turn) in SWINGS.items():
        a = json.loads(json.dumps(was['ride_tail_left'])); a['name'] = m; q = swing(look, turn)
        for c in a['channels']:
            j = nodes[c['target']['node']]['name']
            if c['target']['path'] != 'rotation' or j not in SWING: continue
            u = a['samplers'][c['sampler']]; k = dict(acc[u['output']]); v = np.repeat(limp.qm(level[j][None], q[rig.i(j)][None]), k['count'], 0); x = np.ascontiguousarray(np.round(v / np.linalg.norm(v, axis=1, keepdims=True) * 32767), '<i2').tobytes()
            blob.extend(b'\0' * (-len(blob) % 4)); views.append(dict(buffer=0, byteOffset=len(blob), byteLength=len(x))); blob.extend(x); k.update(bufferView=len(views) - 1); k.pop('byteOffset', None); acc.append(k); u['output'] = len(acc) - 1
        new.append(a)
    d['animations'] = sorted([a for a in d['animations'] if a['name'] not in was] + new, key=lambda a: a['name']); blob.extend(b'\0' * (-len(blob) % 4)); d['buffers'][0]['byteLength'] = len(blob); j = json.dumps(d, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    open(path, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(blob)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob))
    t = f'{folder}/dragon-flight.json'; T = json.load(open(t)); e = T['layer']['ride_tail_left']; T['layer'] = {k: v for k, v in T['layer'].items() if not k.startswith('ride_tail_')} | {m: dict(e, joints=list(SWING), clips={m: dict(look=x, turn=y)}) for m, (x, y) in SWINGS.items()}
    f = f'models/{FILE}clips.glb'; T['files'][f] = sorted([x for x in T['files'][f] if not x.startswith('ride_tail_')] + list(SWINGS)); T['ride']['numbers'] = NUMBERS; clips.tell(T, t); print('TAIL', len(new), 'pictures, the file has', len(d['animations']), 'clips')


def add(W, folder, which):
    """The clips of a set of clips.py, put into a written file and its table (or in the place of those that are called so): every other clip stays bit by bit."""
    import json, struct, clips, tempfile; path = f'{folder}/{FILE}clips.glb'; home = tempfile.mkdtemp() + '/'; t = clips.write(W, home, which)
    def read(p): b = open(p, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), bytearray(b[28 + n:])
    (d, blob), (e, more) = read(path), read(home + 'clips.glb'); assert [n['name'] for n in d['nodes']] == [n['name'] for n in e['nodes']]; new = {a['name'] for a in e['animations']}; used = sorted({s[k] for a in e['animations'] for s in a['samplers'] for k in ('input', 'output')}); at, size = {}, {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4}
    for i in used:
        a = dict(e['accessors'][i]); v = e['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.pop('byteOffset', 0); n = a['count'] * size[a['type']] * {5122: 2, 5126: 4}[a['componentType']]; blob.extend(b'\0' * (-len(blob) % 4)); d['bufferViews'].append(dict(buffer=0, byteOffset=len(blob), byteLength=n)); blob.extend(more[o:o + n]); a['bufferView'] = len(d['bufferViews']) - 1; d['accessors'].append(a); at[i] = len(d['accessors']) - 1
    for a in e['animations']:
        for s in a['samplers']: s.update(input=at[s['input']], output=at[s['output']])
    d['animations'] = sorted([a for a in d['animations'] if a['name'] not in new] + e['animations'], key=lambda a: a['name']); blob.extend(b'\0' * (-len(blob) % 4)); d['buffers'][0]['byteLength'] = len(blob); j = json.dumps(d, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    open(path, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(blob)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob))
    [says(n, x) for k in ('states', 'links') for n, x in t[k].items() if x and n not in PERFORMED]; q = f'{folder}/dragon-flight.json'; T = json.load(open(q))
    for k in PARTS:
        if k != 'layer': T[k] = dict(sorted({**T[k], **t[k]}.items()))
    f = f'models/{FILE}clips.glb'; T['files'][f] = sorted(new | set(T['files'][f])); clips.tell(T, q); print('ADDED', sorted(new), 'the file has', len(d['animations']), 'clips')


if __name__ == '__main__' and sys.argv[2:3] == ['add']: add(sys.argv[1], sys.argv[3], sys.argv[4]); raise SystemExit
if __name__ == '__main__' and sys.argv[1:2] == ['tails']: tails(sys.argv[2]); raise SystemExit
if __name__ == '__main__' and sys.argv[2:3] == ['write']: write(sys.argv[1], sys.argv[3]); raise SystemExit
if __name__ == '__main__':
    W, want = sys.argv[1], sys.argv[2:]; from multiprocessing import get_context; os.makedirs(W, exist_ok=True); show.dragon(); jobs = int(os.environ.get('JOBS', 3))
    pick = lambda L: [n for n in L if not want or any(fnmatch(n, w) for w in want)]
    with get_context('fork').Pool(jobs) as p:
        for L in every():
            for s in p.starmap(one, [(W, n) for n in pick(L)], chunksize=1): print(s, flush=True)
