# SPDX-License-Identifier: MIT
"""Her clips: clips.py <folder> [name ...] makes them, each a performance of flight.py: a loop is a score that stays the same, a link a score that leads from one loop into another. Then clips.py <folder> write <where/dragon-> [set+set]: dragon-clips.glb and dragon-flight.json.
A link begins with the first picture of the loop it leaves and ends with the first picture of the loop it leads to, in place and in speed; it runs on for AFTER seconds as that loop does, so that a late change shows nothing. `root` never moves. turn: right is positive."""
import json, os, struct, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build, ride, seat, show
from flight import Flight, HZ, FPS, sm
from rig import A
from show import SLOW, HARD, PIVOT

TUCK, CLOSE = 1.9, 22.                                                                    # wings shut and laid along the body, as in the film
P, AFTER, STEP, SETTLE = 7.8, .5, 2, 3                                                     # seconds of a long loop; a file holds every second picture (30 a second): her fastest joint turns 0.1 degrees away from the straight line between two of them
BANK = 44.; side = lambda x: 1.15 * np.tanh(BANK * x / 50.); heavy = lambda x: 1 / np.cos(np.radians(BANK * x))
turned = lambda x: dict(turn=side(x), bank=BANK * x, g=heavy(x))
air = lambda y, level: {-1: 'sink', 0: level, 1: 'rise'}[y]
# loop: (seconds, what stays the same, places on turn, places on climb)
LOOPS = dict(
    glide=(P, lambda x, y: dict(turned(x), hold=air(y, 'glide'), speed=26. + 4 * (y < 0) - 2 * (y > 0)), (-1, 0, 1), (-1, 0, 1)),
    beat=(P, lambda x, y: dict(turned(x), rate=SLOW, force=1. + .12 * y, hold=air(y, 'glide')), (-1, 0, 1), (-1, 0, 1)),
    launch=(P, lambda x, y: dict(turned(x), rate=HARD, force=1.28, hold='climb', legs='climb', speed=30.), (-1, 0, 1), (0,)),
    dive=(P / 2, lambda x, y: dict(turn=side(x) * .5, tuck=1., g=.5, speed=52., hold='dive', legs='tuck'), (-1, 0, 1), (0,)),
    dive_fire=(P / 3, lambda x, y: dict(turn=side(x) * .5, tuck=1., g=.5, speed=54., hold='aim', legs='tuck', jaw=36., throat=.65, heat=14.), (-1, 0, 1), (0,)),
    # the long steep dive, the wings shut along her body; the same way through the air as the short one
    plunge=(P / 2, lambda x, y: dict(turn=side(x) * .5, tuck=TUCK, close=CLOSE, buffet=1., g=.5, speed=55., hold='dive', legs='tuck'), (-1, 0, 1), (0,)),
    plunge_fire=(P / 3, lambda x, y: dict(turn=side(x) * .5, tuck=TUCK, close=CLOSE, buffet=1., g=.5, speed=55., hold='aim', legs='tuck', jaw=36., throat=.65, heat=14.), (-1, 0, 1), (0,)),
    look_down=(P, lambda x, y: dict(hold='aside' if x else 'down', gaze=lambda t: 44 * x + (26 - 10 * abs(x)) * np.sin(2 * np.pi * t / P) + (7 - 3 * abs(x)) * np.sin(4 * np.pi * t / P + 1.), jaw=3.), (-1, 0, 1), (0,)),      # only neck and head of it are used, as a layer over the circling; what the turn itself does to the neck is in the circling already. In a lean straight down her breast is out of the circle, so there she looks over the inner wing
    # a layer too: over her left shoulder at the rider, with the left eye; only the neck before the seat turns, so nobody is carried along
    look_back=(P, lambda x, y: dict(hold='over', gaze=lambda t: -113 + 2.2 * np.sin(2 * np.pi * t / P), gaze_by=(0, 0, 0, 0, 6, 7, 9, 12, 16, 19, 22, 22), jaw=3.), (0,), (0,)),
    hover=(P, lambda x, y: dict(turn=side(x) * .6, rate=HARD, force=1.34, hold='hover', legs='hang', speed=8., look=0.), (-1, 0, 1), (0,)),                       # the mod holds her 40 degrees nose up
    hover_fire=(P, lambda x, y: dict(gaze=46. * x, rate=HARD, force=1.34, hold='hover', legs='hang', speed=8., look=-14., jaw=36., throat=.65, heat=14.), (-1, 0, 1), (0,)),
    fall=(P / 3, lambda x, y: dict(tuck=.42, lift=26., hold='limp', legs='limp', speed=46., g=.25, jaw=17., quiet=4.5, steady=0., lids=.75, broken=.40), (0,), (0,)),
    fire=(P / 3, lambda x, y: dict(turned(x * .5), speed=28., hold='rake', legs='trail', jaw=36., throat=.65, heat=14.), (-1, 0, 1), (0,)))
name = lambda s, x, y: s + {-1: '_sink', 0: '', 1: '_rise'}[y] + {-1: '_left', 0: '', 1: '_right'}[x]
# link: from, to, seconds or ('beats', n): over when so many beats have begun since; what changes when: ((second, part of the way) ...), or a list of its own
LINKS = dict(
    beat_in=('glide', 'beat', ('beats', 2), dict(rate=((0., 0), (.35, 1)), force=((0., 0), (1.0, 1)))),
    beat_out=('beat', 'glide', 4.6, dict(rate=((2.70, 0), (3.30, 1)), force=((1.60, 0), (3.0, 1)))),                                                         # as in the film: a last whole stroke down, and coming up out of it she lets the wings stand
    harder=('beat', 'launch', ('beats', 2), {}),
    easier=('launch', 'beat', ('beats', 2), {}),
    dive_fire_in=('dive', 'dive_fire', 1.1, dict(jaw=[(.10, 2), (.35, 11), (.62, 11), (.92, 36)], throat=[(0., 0), (.62, 1.), (1.1, .65)], heat=[(.2, 0), (.62, 5), (.95, 14)])),
    dive_fire_out=('dive_fire', 'dive', 1.0, dict(jaw=[(0., 36), (.12, 35), (.8, 2)], heat=[(0., 14), (1.0, 0)], throat=[(0., .65), (.7, 0)])),
    plunge_fire_in=('plunge', 'plunge_fire', 1.1, dict(jaw=[(.10, 2), (.35, 11), (.62, 11), (.92, 36)], throat=[(0., 0), (.62, 1.), (1.1, .65)], heat=[(.2, 0), (.62, 5), (.95, 14)])),
    plunge_fire_out=('plunge_fire', 'plunge', 1.0, dict(jaw=[(0., 36), (.12, 35), (.8, 2)], heat=[(0., 14), (1.0, 0)], throat=[(0., .65), (.7, 0)])),
    fire_in=('glide', 'fire', 1.7, dict(jaw=[(.15, 2), (.45, 11), (.78, 11), (1.1, 36)], throat=[(0., 0), (.78, 1.), (1.3, .65)], heat=[(.3, 0), (.78, 5), (1.12, 14)])),
    # she draws breath with the whole neck, the wings lift with it; then breast and head go forward into the roar, and the head sweeps slowly over the land
    roar_air=('glide', 'glide', 5.2, dict(hold=[(0, 'glide'), (1.10, 'draw', 1.10), (1.80, 'roar', .62), (5.0, 'glide', 1.7)], jaw=[(.2, 2), (1.0, 9), (1.45, 9), (2.0, 44), *((2.0 + .115 * i, 43 - 6 * abs(i - 7) / 7 + (1.7 if i % 2 else -1.7)) for i in range(1, 16)), (4.7, 2)], throat=[(.1, 0), (1.3, 1.), (2.1, .45), (3.6, .3), (4.3, 0)], lift=[(.2, 0), (1.15, 10), (1.95, -6), (3.3, -2), (4.3, 0)], splay=[(1.2, 0), (1.9, 5), (3.4, 4), (4.4, 0)], twist=[(.3, 0), (1.2, -.12), (3.0, -.05), (4.2, 0)], heat=[(.4, 0), (1.7, 4.), (3.8, 0)], gaze=[(1.6, 0), (2.4, -13), (3.7, 13), (4.8, 0)])),
    # the blow: head and breast are thrown aside, the wing on the inner side gives way; she drops, throws both wings open and catches herself with one hard beat
    hit_air=('glide', 'glide', 4.2, lambda x: (lambda k: dict(beat=.80, hold=[(0, 'glide'), (.26, 'struck', .26), (2.7, 'glide', 1.8)], jaw=[(0., 2), (.18, 29), (.6, 20), (1.6, 2)], lift=[(0., 0), (.22, -17), (.85, 9), (1.7, 0)], tuck=[(0., 0), (.30, .28), (1.2, 0)], broken=[(0., 0), (.36, .55 * k), (1.45, 0)], gaze=[(.1, 0), (.6, -20 * k), (1.7, 0)], blow=[(0., 0), (.20, 62 * k), (1.10, -7 * k), (1.8, 0)], twist=[(0., 0), (.2, .14), (.9, -.08), (1.8, 0)], lids=[(0., 0), (.12, 1), (.5, .6), (1.1, 0)], rate=[(.75, 0), (1.15, HARD), (2.75, HARD), (3.35, 0)], force=[(.75, 0), (1.5, 1.22), (2.5, 1.22), (3.7, 0)]))(x or 1)),
    hover_in=('glide', 'hover', ('beats', 2), dict(rate=((0., 0), (.4, 1)), force=((0., 0), (1.0, 1)))),
    hover_out=('hover', 'launch', ('beats', 2), {}),
    hover_fire_in=('hover', 'hover_fire', ('beats', 1), dict(jaw=[(.35, 2), (.7, 11), (1.1, 11), (1.5, 36)], throat=[(.2, 0), (1.1, 1.), (1.7, .65)], heat=[(.5, 0), (1.1, 5), (1.55, 14)])),
    hover_fire_out=('hover_fire', 'hover', ('beats', 1), dict(jaw=[(0., 36), (.15, 35), (1.1, 2)], heat=[(0., 14), (1.2, 0)], throat=[(0., .65), (.9, 0)])),
    # killed: a last gasp, she rears, then one wing folds, the strength goes out of neck and tail, and the air from below takes them
    fall_in=('glide', 'fall', 2.8, dict(hold=[(0, 'glide'), (.42, 'struck', .42), (2.5, 'limp', 1.8)], legs=[(0, 'trail'), (2.4, 'limp', 1.9)], jaw=[(0., 2), (.22, 36), (1.0, 27), (2.4, 17)], broken=[(.05, 0), (.60, .62), (2.5, .40)], tuck=[(.2, 0), (1.1, .16), (2.5, .42)], lift=[(0., 0), (.32, -13), (1.1, 8), (2.5, 26)], gaze=[(.1, 0), (.6, -14), (1.7, 0)], blow=[(0., 0), (.22, 74), (1.25, -7), (2.1, 0)], lids=[(.3, 0), (2.0, .75)], g=[(.3, 1), (1.3, .25)], quiet=[(.7, 1), (2.5, 4.5)], steady=[(.3, .8), (1.5, 0)], speed=[(.4, 26), (2.6, 46)])),
    fire_out=('fire', 'glide', 1.7, dict(jaw=[(0., 36), (.15, 35), (.95, 2)], heat=[(0., 14), (1.1, 0)], throat=[(0., .65), (.8, 0)])))



def whole(end, K, n):
    """A rate of beats over time, [(second, beats a second), ...]: the values that are None get the one speed at which n beats are done at `end`, so that a loop can begin there."""
    from flight import keys
    u = np.arange(int(end * HZ) + 1) / HZ; f = lambda x: [(s, x if v is None else v) for s, v in K]; I = lambda x: np.trapezoid(keys(u, f(x)), u); lo, hi = 0., 3.
    for _ in range(40): m = (lo + hi) / 2; lo, hi = (m, hi) if I(m) < n else (lo, m)
    return f(lo)


# ---- the ride: what she does to get rid of somebody on her neck. Each begins with a sign of .7 s that one can read from behind; how she leans is in LEAN
def roll(k):
    """Once round over the side k (1 right). Sign: she leans the other way, the wing of that side drops and draws in, the neck turns there."""
    return dict(rate=whole(4.3, [(0, SLOW), (.22, .04), (2.75, .04), (3.25, None), (3.9, None), (4.3, SLOW)], 1), force=[(0, 1.), (.35, .30), (2.6, .30), (3.35, 1.34), (4.3, 1.)], bank=[(s, v * k) for s, v in TURN], broken=[(0., 0), (.22, .95 * k), (.72, .80 * k), (1.35, .25 * k), (2.6, .10 * k), (3.3, 0)], lead=1, tuck=[(.7, 0), (1.6, .50), (2.45, .50), (3.25, 0)], turn=[(0., 0), (.22, 1.3 * k), (.8, 1.1 * k), (1.6, .45 * k), (3.3, 0)], gaze=[(0., 0), (.10, 62 * k), (.30, 62 * k), (.55, 36 * k), (.9, 32 * k), (1.8, 12 * k), (3.4, 0)], lift=[(.1, 0), (.55, 5), (1.5, 0)], g=[(.5, 1.), (1.05, 1.8), (2.05, .15), (2.8, .5), (3.6, 1.9), (4.25, 1.)], hold=[(0, 'glide'), (1.5, 'fast', .9), (3.9, 'glide', 1.3)], legs=[(0, 'trail'), (1.7, 'tuck', 1.1), (4.1, 'trail', 1.5)], jaw=[(.1, 2), (.6, 9), (3.0, 7), (4.0, 2)])


TURN = [(0, 0), (.55, -7), (3.62, 360)]                                                     # over the roll's side, degrees: until .55 the sign, the other way
LINKS.update(
    roll_right=('beat', 'beat', 4.3, roll(1)), roll_left=('beat', 'beat', 4.3, roll(-1)),
    # stands on her tail in the air: neck folded, shoulders up; then wings, feet and breast against the air, a heavy push to hang on, one more to get going
    stop=('beat', 'launch', 4.9, dict(rate=whole(4.9, [(0, SLOW), (.25, .04), (1.45, .04), (2.0, None), (4.2, None), (4.9, HARD)], 2), force=[(0, 1.), (.3, .35), (1.4, .35), (2.1, 1.42), (4.9, 1.28)], hold=[(0, 'glide'), (.45, 'draw', .44), (1.75, 'hover', 1.0), (4.8, 'climb', 1.7)], sweep=[(.05, 0), (.45, -9), (.7, -9), (1.35, 27), (2.0, 16), (3.0, 0)], lift=[(0., 0), (.38, 14), (1.3, 15), (2.2, 0)], twist=[(.5, 0), (1.3, -.24), (2.3, 0)], splay=[(.6, 0), (1.3, 7), (2.4, 0)], legs=[(0, 'trail'), (1.45, 'reach', .85), (3.0, 'hang', 1.3), (4.8, 'climb', 1.6)], g=[(.6, 1.), (1.35, 3.6), (2.2, 1.1), (3.0, .85), (4.6, 1.)], speed=[(.6, 26), (2.0, 9), (3.0, 10), (4.9, 30)], jaw=[(.1, 2), (.6, 9), (1.2, 18), (2.6, 2)])),
    # gathers like a cat: wings high and still, head low; then two hard pushes with the neck stretched flat
    surge=('beat', 'beat', 4.3, dict(rate=whole(4.3, [(0, SLOW), (.2, .03), (.64, .03), (1.0, None), (3.0, None), (4.3, SLOW)], 2), force=[(0, 1.), (.55, 1.16), (1.1, 1.36), (2.9, 1.36), (4.2, 1.)], hold=[(0, 'glide'), (.45, 'crouch', .44), (.70, 'crouch', .1), (1.35, 'dive', .65), (4.2, 'glide', 1.6)], sweep=[(.1, 0), (.6, 6), (1.2, -13), (2.9, -13), (4.0, 0)], lift=[(0., 0), (.40, 13), (.66, 13), (1.05, 0)], legs=[(0, 'trail'), (1.3, 'tuck', .9), (4.1, 'trail', 1.6)], speed=[(.6, 26), (2.6, 38), (4.3, 27)], g=[(.5, 1.), (1.2, 1.5), (2.8, 1.2), (4.0, 1.)], jaw=[(.1, 2), (.6, 8), (2.0, 5), (3.6, 2)])),
    # she has felt somebody: the head jerks up, a short roar, and on into the beat
    roar_short=('glide', 'beat', 2.6, dict(beat=1 - .5 * SLOW, rate=[(1.6, 0), (2.6, SLOW)], force=[(1.5, 0), (2.6, 1.)], hold=[(0, 'glide'), (.34, 'draw', .34), (.95, 'roar', .5), (2.6, 'glide', 1.3)], jaw=[(0., 2), (.30, 8), (.45, 8), (.88, 44), *((.88 + .115 * i, 43 - 5 * abs(i - 4) / 4 + (1.7 if i % 2 else -1.7)) for i in range(1, 8)), (2.3, 2)], throat=[(0., 0), (.45, 1.), (.95, .45), (1.7, .3), (2.2, 0)], lift=[(0., 0), (.40, 9), (.95, -5), (1.9, 0)], splay=[(.5, 0), (.95, 5), (1.8, 0)], twist=[(0., 0), (.4, -.12), (1.7, 0)], heat=[(0., 0), (.8, 4.), (2.0, 0)], gaze=[(.8, 0), (1.35, 11), (2.2, 0)])),
    # steeply up with three pushes, then nothing moves: wings wide open, weightless; then the nose comes over
    rise=('beat', 'glide', 5.7, dict(rate=whole(5.7, [(0, SLOW), (.5, None), (2.7, None), (3.35, 0)], 2), force=[(0, 1.), (.6, 1.42), (2.7, 1.42), (3.5, 0)], hold=[(0, 'glide'), (1.0, 'climb', 1.0), (3.3, 'fast', 1.2), (5.6, 'glide', 1.6)], legs=[(0, 'trail'), (1.1, 'climb', 1.1), (3.6, 'trail', 1.4)], g=[(.1, 1.), (.9, 1.9), (2.6, 1.3), (3.4, .12), (4.2, .10), (5.5, 1.)], quiet=[(2.4, 1.), (3.2, .22), (4.2, .22), (5.4, 1.)], speed=[(0, 26), (1.2, 28), (4.0, 16), (5.7, 25)])))
ACTS = dict(roll_right=.55, roll_left=.55, stop=.70, surge=.66, roar_short=.85, rise=.50)                              # the second at which one sees the movement itself begin, the sign is over
PLAIN = ('roll_right', 'roll_left', 'wing_left', 'wing_right', 'turn_left', 'turn_right', 'step_left', 'step_right', 'stagger_left', 'stagger_right')                                                        # their names say which way, but they come out of straight flight


BLEND = dict(turn_right_in=.4, turn_left_in=.4, step_right=.4, step_left=.4, sweep_fire=.4, sweep_fire_back=.4, leap_off=.4, leap_air=.2, leap_land=.2, lunge=.4, finish=.2, stagger_left=.2, stagger_right=.2, roar_ground=.45, land=.25, land_beat=.25, walk=.25, walk_in=.4, walk_out=.2, lie=.4, waits=.8, die_dazed=.3, dead_ground=.25, crash=.15, dead=.25, crash_low=.15, dead_low=.25, stand=.45, dazed_in=.25, dazed=.4, dazed_out=.3, bite=.4, eat=.3, listen=.2, ground_fire=.35, wing_left=.4, wing_right=.4, tail=.4, strike=.35, strike_land=.1, drop=.35, snap=.35, take_off=.35, rise_up=0., roll_right=.2, roll_left=.2, stop=.2, surge=.2, roar_short=.2, rise=.35, plunge_in=.5, plunge_fire_in=.5, plunge_fire_out=.5, plunge_out=.5, plunge_out_fire=.5, glide=.5, beat_in=.5, beat_out=.9, harder=.9, easier=.9, dive_in=.5, dive_fire_in=.5, dive_fire_out=.5, pull_out=.5, pull_out_fire=.5, fire_in=.5, hover_in=.5, hover_out=.9, hover_fire_in=.9, hover_fire_out=.9, roar_air=.5, hit_air=.14, fall_in=.16)                          # seconds a state fades in, along the engine's SmoothStep: Linear has a corner at both ends. All others FADE. Out of a beating loop .9: the beat fits, but neck and tail sway in 7.8 s and stand elsewhere than at the loop's start. Long ones where a loop without a beat is left at any moment. On the ground .35 and more where the clip begins with a sign: she may be looking anywhere when it starts, and a short fade throws her head over by a metre
FADE = .3
FALL = np.radians(60.)                                                                     # how steep she falls


# How the whole body leans with a move, on top of whatever the mod orders at that moment: nose up, over to the inner side (right where she flies straight on), metres up; (second, value), at rest at every key
LEAN = dict(roll_right=([(0, 0), (.62, 3), (2.1, -4), (3.4, 5), (4.3, 0)], TURN, [(0, 0), (.7, .8), (2.4, -3.5), (4.3, -2.)]), roll_left=([(0, 0), (.62, 3), (2.1, -4), (3.4, 5), (4.3, 0)], TURN, [(0, 0), (.7, .8), (2.4, -3.5), (4.3, -2.)]),
            stop=([(0, 0), (.65, 5), (1.8, 34), (2.7, 31), (4.6, 0)], [(0, 0)], [(0, 0), (2.0, 4.), (3.1, 1.5), (4.9, 2.5)]), surge=([(0, 0), (.64, -6), (1.4, 2), (3.0, 2), (4.2, 0)], [(0, 0)], [(0, 0), (.7, -1.), (2.4, 1.), (4.3, 0)]),
            roar_short=([(0, 0), (.4, 8), (1.0, -3), (2.5, 0)], [(0, 0)], [(0, 0), (.6, .8), (2.4, 0)]), rise=([(0, 0), (1.9, 52), (3.3, 52), (5.6, 0)], [(0, 0)], [(0, 0)]),
            roar_air=([(0, 0), (1.1, 7), (1.9, -6), (3.3, -3), (4.8, 0)], [(0, 0)], [(0, 0), (1.3, 1.5), (2.6, -1.), (4.8, 0)]),
            hit_air=([(0, 0), (.38, -10), (1.5, 2), (2.7, 8), (4.1, 0)], [(0, 0), (.55, 19), (1.7, 9), (2.9, -4), (4.1, 0)], [(0, 0), (1.7, -7.5), (3.4, -5), (4.2, -4.5)]))
SPIN, NOSE, ROLL, LAST = 38., -50., 34., 47.                                               # the death fall: how fast she turns about the plumb line, degrees a second to the right; how she lies in the air; the fastest she gets, m/s


def dropped(seconds, v0=26., rows=.1):
    """Her way after the blow that kills her, from level flight straight on: the lift goes out of the wings in about a second, then she falls, turning about the plumb line, over the wing that folded. Columns as WAY; it can be worked out for any length, the fall itself goes on the same way."""
    from flight import keys
    n = int(round(seconds * HZ)) + 1; t = np.arange(n) / HZ; lift = keys(t, [(.25, 1.), (1.25, .10)]); spin = keys(t, [(.4, 0), (2.4, SPIN)]); nose = keys(t, [(0, 3), (.55, 17), (2.9, NOSE)]); roll = keys(t, [(.2, 0), (1.55, 72), (3.0, ROLL)]); d = 1 / HZ; p = np.zeros((n, 3)); v = A((0, 0, v0)); V = np.zeros((n, 3)); V[0] = v; h = 0.; H = np.zeros(n)
    for i in range(1, n): q = np.linalg.norm(v); v = v + d * (A((0, 9.81 * (lift[i] - 1), 0)) - 9.81 * (1 - lift[i]) / LAST ** 2 * q * v); w = np.radians(spin[i]) * d; v = A((v[0] * np.cos(w * .35) - v[2] * np.sin(w * .35), v[1], v[2] * np.cos(w * .35) + v[0] * np.sin(w * .35))); h += w; H[i] = h; V[i] = v; p[i] = p[i-1] + d * v
    q = np.linalg.norm(V, axis=1); T = np.c_[t, nose, roll, q, np.degrees(np.arcsin(V[:, 1] / q)), spin, lift, p[:, 1], p[:, 2], -p[:, 0]]; return T[::int(round(rows * HZ))], np.degrees(H)


def tip(x):
    """Tipping over out of a circle (x: -1 left, 1 right) into the fall: she looks first, gathers once with the wings, lets the inner one go and falls out of the turn. T: the moment she goes."""
    from film import Way
    T = .55; q = FALL / 1.75; w = Way([(T - .5, 26), (T + 1.3, 22.5), (T + 3.2, 33), (T + 5, 46)], [(T, 0), (T + .7, -q), (T + 1.8, -q), (T + 2.5, 0)], [(T - .3, x * 9.81 * np.tan(np.radians(BANK)) / 26), (T + .6, .70 * x), (T + 1.7, .64 * x), (T + 4.0, 0)], [(T - .3, 4), (T + 1.6, 1)], 8.); end = 4.9
    return ('glide', x), ('dive', 0), end, w, lambda t: 1 - .75 * sm((t - T - .5) / 1.2), dict(tuck=[(T + .65, 0), (T + 2.4, 1.12), (end + .3, 1.)], lift=[(T - .5, 0), (T + .3, 9), (T + 1.6, 0)], hold=[(0, 'glide'), (T + .4, 'down', .95), (T + 2.8, 'dive', 1.9)], legs=[(0, 'trail'), (T + 2.3, 'tuck', 1.8)])


PULL = .155                                                                                # where in a beat the wings stand while she pulls out: just past the top, so the first hard stroke goes straight down, as in the film


def pull(fire):
    """Out of the fall: the wings are thrown open against the air, breast first, head and tail are dragged down by their weight; then two hard beats carry her up."""
    from film import Way
    w = Way([(0, 52), (1.8, 53), (4.8, 40), (8.8, 29)], [(-14, 0), (-13, -.4), (-13 + FALL / .4 - 1, -.4), (-12 + FALL / .4 - 1, 0), (.15, 0), (.8, .60), (2.7, .60), (4.0, 0)], 0., [(-9, 1), (.1, 1), (1.2, 15), (3.2, 12), (4.8, 8)], 9.)
    s = dict(tuck=[(.10, 1.), (1.5, 0.)], lift=[(.35, 0), (1.35, 12), (3.0, 6), (3.8, 0)], twist=[(.25, 0), (1.25, -.16), (3.05, 0)], rate=[(2.95, 0), (3.4, HARD)], force=[(2.85, 0), (3.8, 1.30), (5.4, 1.28)], hold=[(0, 'aim' if fire else 'dive'), (2.05, 'brace', 1.5), (5.0, 'climb', 2.2)], legs=[(0, 'tuck'), (2.0, 'hang', 1.6), (5.2, 'climb', 2.2)], beat=PULL)
    if fire: s.update(jaw=[(2.25, 36), (3.05, 4), (3.6, 2)], heat=[(2.25, 14), (3.5, 0)], throat=[(2.15, .65), (2.95, 0)])
    return ('dive_fire' if fire else 'dive', 0), ('launch', 0), ('beats', 2), w, lambda t: 0 * t + 1, s


def plunge_in():
    """As tip, but then she shuts the wings wholly and lays them along her body."""
    a, b, end, w, soft, k = tip(1); T = .55; k.update(tuck=[(T + .65, 0), (T + 2.2, 1.12), (end - .55, TUCK)], close=[(T + 1.7, 0), (end - .55, CLOSE)], buffet=[(T + 1.6, 0), (T + 3.0, .4), (end + .1, 1.)]); return a, ('plunge', 0), end, w, soft, k


def plunge_out(fire):
    """As pull, but out of shut wings: the air tears them open, the fingers first, then the arms, and they are full when she weighs most."""
    a, b, end, w, soft, k = pull(fire); k.update(tuck=[(.35, TUCK), (1.15, 0.)], close=[(.30, CLOSE), (.85, 0.)], ahead=[(0., .20), (1.6, .20), (2.4, 0.)], buffet=[(.10, 1.), (.42, 1.35), (1.25, 0)]); return ('plunge_fire' if fire else 'plunge', 0), b, end, w, soft, k


WAYS = dict(plunge_in_right=plunge_in, plunge_out=lambda: plunge_out(False), plunge_out_fire=lambda: plunge_out(True), dive_in_left=lambda: tip(-1), dive_in_right=lambda: tip(1), pull_out=lambda: pull(False), pull_out_fire=lambda: pull(True))


def along(n):
    """A link that has a way of its own through the air: how she leans and what she weighs come from it. -> joints, seconds, the loops at both ends, the way as a table"""
    a, b, end, w, soft, s = WAYS[n](); lead = P * SETTLE; (Ta, fa, _, _), (Tb, fb, _, _) = LOOPS[a[0]], LOOPS[b[0]]; bank = lambda t: np.degrees(w.at(w.bank, t - lead)); S = dict(fa(a[1], 0)); S.update({k: [(lead + x[0], *x[1:]) for x in v] if isinstance(v, list) else v for k, v in s.items()}); S.update({k: [(0., s[k][0][1]), *S[k][1:]] for k in ('hold', 'legs')})
    if isinstance(end, tuple): u = np.arange(0, 12, 1 / HZ); from flight import keys; r = keys(u, s['rate']); end = float(np.interp(end[1], s['beat'] + np.r_[0, np.cumsum((r[1:] + r[:-1]) / 2)] / HZ, u)); S['at'] = (lead, s['beat'])
    end = round(end * FPS / STEP) * STEP / FPS; S.update(bank=bank, turn=lambda t: 1.15 * np.tanh(bank(t) / 50.) * soft(t - lead), g=lambda t: 1 + 4.2 * np.tanh((w.at(w.g, t - lead) - 1) / 4.2), speed=lambda t: w.at(w.V, t - lead)); f = Flight(show.dragon(), lead + end + .1, S, clock=((lead, 0., 1.6, Ta), (lead + end, 0., 1.6, Tb)), period=P); T = np.arange(0, end + .001, .1); i = np.round((T + 16.) * HZ).astype(int); R = w.R[i]
    d = w.p[i] - w.p[i[0]]; h = w.heading[i[0]]; return f.frames(lead, lead + end), end, (name(*a, 0), name(*b, 0)), np.c_[T, np.degrees(np.arcsin(R[:, 1, 2])), np.degrees(np.unwrap(np.arctan2(R[:, 1, 0], R[:, 1, 1]))), w.V[i], np.degrees(w.climb[i]), np.degrees(np.gradient(w.heading, 1 / HZ)[i]), w.g[i], d[:, 1], d[:, 2] * np.cos(h) - d[:, 0] * np.sin(h), -d[:, 0] * np.cos(h) - d[:, 2] * np.sin(h)]


def loop(s, x, y):
    """(joints rest -> posed, one picture more than the loop is long)"""
    T, f, _, _ = LOOPS[s]; return Flight(show.dragon(), T * (SETTLE * 2 + 1) if T < P else T * (SETTLE + 1), f(x, y), period=T).frames(T * (SETTLE * 2 if T < P else SETTLE), None)


def link(n, x):
    """A performance that leaves one loop and arrives in another."""
    from flight import NAMES
    a, b, end, own = LINKS[n]; own = own(x) if callable(own) else own; (Ta, fa, _, _), (Tb, fb, _, _) = LOOPS[a], LOOPS[b]; qa, qb = fa(x, 0), fb(x, 0); lead = P * SETTLE; g = lambda q, k: q.get(k, NAMES[k]); beats = end[1] if isinstance(end, tuple) else 0; S = {}; ra, rb = g(qa, 'rate'), g(qb, 'rate')
    if beats:                                                                             # when is the beat done: the rate over time gives it
        k = own.get('rate', ((0., 0), (1.3, 1))); u = np.arange(0, 12, 1 / HZ); from flight import keys; r = keys(u, [(s, ra + (rb - ra) * f) for s, f in k]); start = 0. if ra else .80; done = start + np.r_[0, np.cumsum((r[1:] + r[:-1]) / 2)] / HZ; end = float(np.interp(beats, done, u)); S['at'] = (lead, start)
    elif ra or 'beat' in own: S['at'] = (lead, own.get('beat', 0.))
    end = round(end * FPS / STEP) * STEP / FPS; mid = {k: ((.05, 0), (min(end - .1, 1.5), 1)) for k in NAMES}
    for k in NAMES:
        va, vb = g(qa, k), g(qb, k); w = own.get(k, mid[k])
        if va == vb and k not in own: S[k] = va; continue
        S[k] = [(lead + s, v) for s, v in (w if isinstance(w, list) else [(s, va + (vb - va) * f) for s, f in w])]
    for k, d in (('hold', 'glide'), ('legs', 'trail')): p, q = qa.get(k, d), qb.get(k, d); S[k] = [(0., own[k][0][1]), *((lead + v[0], *v[1:]) for v in own[k][1:])] if k in own else p if p == q else [(0., p), (lead + end - .15, q, min(2., end - .2))]
    f = Flight(show.dragon(), lead + end + .1, S, clock=((lead, 0., 1.6, Ta), (lead + end, 0., min(1.6, end), Tb)), period=P); return f.frames(lead, lead + end), end


def local(M):
    """Turns (x y z w) and places of every joint under its parent, as build.moves works them out, all pictures at once."""
    c = show.dragon(); r = c.rig; G = r.rest().copy(); G[:, :3, 3] *= c.size; M = M.copy(); M[..., :3, 3] *= c.size; W = np.einsum('tjab,jbc->tjac', M, G); p = np.maximum(r.parent, 0); Wp = W[:, p].copy(); Wp[:, 0] = np.eye(4); Rt = np.swapaxes(Wp[..., :3, :3], -1, -2); R = Rt @ W[..., :3, :3]; X = np.einsum('tjab,tjb->tja', Rt, W[..., :3, 3] - Wp[..., :3, 3]); z = np.zeros(R.shape[:2]); a = lambda i, j: R[..., i, j]
    K = np.stack([a(0, 0) - a(1, 1) - a(2, 2), z, z, z, a(0, 1) + a(1, 0), a(1, 1) - a(0, 0) - a(2, 2), z, z, a(0, 2) + a(2, 0), a(1, 2) + a(2, 1), a(2, 2) - a(0, 0) - a(1, 1), z, a(2, 1) - a(1, 2), a(0, 2) - a(2, 0), a(1, 0) - a(0, 1), a(0, 0) + a(1, 1) + a(2, 2)], -1).reshape(*R.shape[:2], 4, 4) / 3; Q = np.linalg.eigh(K)[1][..., 3]
    Q[0] *= np.where(Q[0, :, 3:] < 0, -1, 1); s = np.sign((Q[1:] * Q[:-1]).sum(-1, keepdims=True)); Q[1:] *= np.cumprod(np.where(s == 0, 1, s), axis=0); return Q, X


def slerp(p, q, w):
    d = (p * q).sum(-1, keepdims=True); q = np.where(d < 0, -q, q); d = np.clip(np.abs(d), 0, 1); o = np.arccos(d); s = np.sin(o); f = s > 1e-5; a = np.where(f, np.sin((1 - w) * o) / np.where(f, s, 1), 1 - w); b = np.where(f, np.sin(w * o) / np.where(f, s, 1), w); r = p * a + q * b; return r / np.linalg.norm(r, axis=-1, keepdims=True)


SEAT = dict(joint='neck_005', at=(*np.round(seat.AT, 4).tolist(), 0.), pitch=seat.FIRST[2], origin=(*np.round(seat.PLACE, 4).tolist(), 0.))      # the rider's hips on the skin, in that joint's own axes (x ahead along it, y up), and how much further up they look than the joint does; `origin`: where the player's own place is, .502 m of the game under it. Metres of the model, as everywhere in the table: times seat.HER they are the game's
STIFF, KEPT = ('neck_005', 'neck_006', 'neck_007'), (6.3e-05, 0.0045068, -0.0348485, 0.9993825)            # the turn of neck_006 against neck_005 that never changes


def still(Q):
    """The rider sits on neck_005 (its skin is under the seat) and holds on to spines that hang on neck_006. So she never bends between the two: half of that bend goes to the joint before, half to the one behind, and from
    neck_007 on everything stays where it was, within 1.4 cm in the hardest movement. Straight as in the glide's first picture as it was first made; doing it twice changes nothing."""
    from numpy import cross
    mul = lambda a, b: np.concatenate([a[..., 3:] * b[..., :3] + b[..., 3:] * a[..., :3] + cross(a[..., :3], b[..., :3]), a[..., 3:] * b[..., 3:] - (a[..., :3] * b[..., :3]).sum(-1, keepdims=True)], -1); inv = lambda q: q * (-1, -1, -1, 1)
    i, j, k = (names().index(n) for n in STIFF); Q = np.array(Q, float); q5, q6, q7 = Q[:, i].copy(), Q[:, j].copy(), Q[:, k].copy(); c = np.broadcast_to(A(KEPT), q6.shape); d = mul(q6, inv(c)); h = slerp(np.broadcast_to(A((0, 0, 0, 1.)), d.shape), d, np.full((len(d), 1), .5)); Q[:, i] = mul(q5, h); Q[:, j] = c; Q[:, k] = mul(mul(inv(c), inv(h)), mul(q6, q7)); return Q


def make(W, want):
    t0 = time.time(); os.makedirs(W, exist_ok=True); every = [(name(s, x, y), s, x, y) for s, (_, _, xs, ys) in LOOPS.items() for y in ys for x in xs]; W_ = lambda b, x: name(b, x if x in LOOPS[b][2] else 0, 0)
    for n, s, x, y in every:
        if want and n not in want and s + '*' not in want: continue
        M = loop(s, x, y)
        if s == 'look_back':                                                               # the eyes go to the rider: the left one back and a little up, the right one as far forward
            r = show.dragon().rig
            for k, a in (('eye_L', 15), ('eye_R', 15)): from rig import to_left, nose_up; i = r.i(k); T_ = np.eye(4); T_[:3, :3] = to_left(a) @ nose_up(7); C = np.eye(4); C[:3, 3] = r.head[i]; M[:, i] = M[:, i] @ C @ T_ @ np.linalg.inv(C)
        Q, X = local(M); seam = max(np.degrees(2 * np.arccos(np.clip(np.abs((Q[0] * Q[-1]).sum(1)), 0, 1))).max(), 0); u = np.abs(np.diff(X, 2, axis=0)).max((0, 2)) + 1e-4; v = (np.abs((X[1] - X[0]) - (X[-1] - X[-2])).max(1) / u).max(); Q[-1], X[-1] = Q[0] * np.sign((Q[0] * Q[-1]).sum(1, keepdims=True)), X[0]; np.savez(f'{W}/{n}.npz', Q=still(Q).astype('f4'), X=X.astype('f4'), next=np.array(LOOPS[s][0]), loop=np.array(1)); print('LOOP', n, len(Q) - 1, 'pictures, seam', round(float(seam), 4), 'degrees; its change of speed there', round(float(v), 2), 'of the greatest within the loop', round(time.time() - t0), 's', flush=True)
    for n in [*LINKS, *WAYS]:
        for x in [v for v in (-1, 0, 1) if v in LOOPS[LINKS[n][0]][2] and (v in LOOPS[LINKS[n][1]][2] or not v)] if n in LINKS and n not in PLAIN else (0,):
            m, way = name(n, x, 0), None
            if want and m not in want and n not in want: continue
            if n in LINKS: M, end = link(n, x); ab = [W_(k, x) for k in LINKS[n][:2]]
            else: M, end, ab, way = along(n)
            Q, X = local(M); z = np.load(f'{W}/{ab[1]}.npz'); L = len(z['Q']) - 1; k = len(Q) - 1; i = np.arange(k + 1 + int(AFTER * FPS)); j = (i - k) % L; Qb, Xb = z['Q'][j].astype(float), z['X'][j].astype(float); Q, X = (np.concatenate([v, np.repeat(v[-1:], len(i) - k - 1, 0)]) for v in (Q, X))
            u = min(1.2, end * .6); w = sm((i / FPS - end + u) / u)[:, None, None]; off = np.degrees(2 * np.arccos(np.clip(np.abs((Q[k] * Qb[k]).sum(1)), 0, 1))); r = show.dragon().rig; Q, X = slerp(Q, Qb, w), X * (1 - w) + Xb * w; za = np.load(f'{W}/{ab[0]}.npz'); on = np.degrees(2 * np.arccos(np.clip(np.abs((Q[0] * za['Q'][0]).sum(1)), 0, 1)))
            np.savez(f'{W}/{m}.npz', Q=still(Q).astype('f4'), X=X.astype('f4'), next=np.array(end), loop=np.array(0), **({} if way is None else {'way': way})); print('LINK', m, round(end, 3), 's; begins', round(float(on.max()), 3), 'degrees off', r.names[int(on.argmax())], '; led home', round(float(off.max()), 2), 'degrees at', r.names[int(off.argmax())], round(time.time() - t0), 's', flush=True)


RIDDEN = [f'spike_{i}' for i in range(1, 6)]                                              # the spikes that stand where the rider sits


HORN = ('spike_3', 'neck_004', (.794 + .82, .907 - 1.08), 10.)                              # the one that stays: whose it is, from where it is measured, where the end of its bone comes to (metres along that joint and up from it; the longest spine goes on for 1.24 m), how far it leans back to the rider (degrees)


def horn():
    """The spike in front of the rider's lap doesn't go away: it is set upright and drawn in to its last .4 m, so that two hands find something to hold. -> its move from rest"""
    from rig import unit
    c = show.dragon(); r = c.rig; i, j = r.i(HORN[0]), r.i(HORN[1]); G = r.rest(); F = G[j][:3, :3]; at = G[j][:3, 3] + F @ A((*HORN[2], 0.)) / c.size; o, tip = r.head[i], r.tip[i]; a = unit(tip - o); b = F @ A((-np.sin(np.radians(HORN[3])), np.cos(np.radians(HORN[3])), 0.)); b = unit(b); v = np.cross(a, b); k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); T = np.eye(4); T[:3, :3] = np.eye(3) + k + k @ k / (1 + a @ b); T[:3, 3] = at - T[:3, :3] @ tip; return T


FLATTER = dict(spike_4=(55., .75), spike_5=(65., .45))                                     # the two before the rider lie flatter: where she stands, walks or comes down her neck falls away ahead of the seat, and they would stand up into breast and face (degrees back, metres into her; riderfit.py)


def ridden(depth=.75, back=30., seconds=1.):
    """A still picture for a layer: the spikes of the mane that stand in the rider's lap are drawn into her neck, one of them stands as a horn to hold. Only these five are its own: the other joints of the layer have to be laid as in the glide's first picture (write, follow), or the game turns them to where she was built."""
    from rig import turn, unit
    c = show.dragon(); r = c.rig; M = np.repeat(np.eye(4)[None], len(r.names), 0)
    for n in RIDDEN:
        i = r.i(n); p = r.parent[i]; o = r.head[i]
        if n == HORN[0]: M[i] = horn(); continue
        up = np.cross(unit(r.tip[p] - r.head[p]), (1., 0, 0)); up = unit(up if up[1] > 0 else -up); lean, deep = FLATTER.get(n, (back, depth)); R = turn((1, 0, 0), -lean); M[i, :3, :3] = R; M[i, :3, 3] = o - R @ o - up * deep / c.size
    return local(np.repeat(M[None], int(seconds * FPS) + 1, 0))


SLIP = [f'spine_00{i}' for i in range(3, 6)] + [f'neck_{i:03d}' for i in range(1, 13)] + ['head']
HERS = SLIP + ['eye_L', 'eye_R']                                                       # the other joints of the layer `ridden`
def names(): return show.dragon().rig.names


def laid(Q, X, joints, q, x):
    """These joints as in the first picture of the other clip."""
    J = [names().index(n) for n in joints]; Q, X = np.array(Q), np.array(X); Q[:, J] = q[0][J]; X[:, J] = x[0][J]; return Q, X


def slip(seconds=.9):
    """For a layer that adds: the rider pressed wrong. One jerk from the shoulders up through the neck, up and to her right, strongest at .15 s, the head last; it swings back once and is gone at the end. The first and the last picture are the glide's first."""
    from rig import nose_up, to_left
    r = show.dragon().rig; z = np.load(os.path.join(W_OF[0], 'glide.npz')); Q0, X0 = z['Q'][0].astype(float), z['X'][0].astype(float); n = int(round(seconds * FPS)) + 1; t = np.arange(n) / FPS; Q, X = np.repeat(Q0[None], n, 0), np.repeat(X0[None], n, 0)
    from play import matrices, G
    M = matrices(Q0[None], X0[None])[0] @ G; end = 1 - sm((t - .5) / (seconds - .5))
    for k, nm in enumerate(SLIP):
        u = np.maximum(t - .010 * k, 0); a = sm(u / .10) * np.exp(-np.maximum(u - .10, 0) / .17) * np.cos(2 * np.pi * np.maximum(u - .10, 0) / .62) * end; w = (1.6, 2.2, 2.8)[k] if k < 3 else 2.6 if k < 7 else 1.6 if k < 12 else -1.8 if k < 15 else -7.5; i = r.i(nm); Rp = M[r.parent[i], :3, :3]; Rp = Rp / np.linalg.norm(Rp, axis=0)
        D = np.stack([Rp.T @ to_left(-.55 * w * v) @ nose_up(w * v) @ Rp for v in a]); q = np.empty((n, 4)); tr = np.trace(D, axis1=1, axis2=2); c = np.sqrt(np.maximum(1 + tr, 1e-9)) / 2; q[:, 3] = c; q[:, 0], q[:, 1], q[:, 2] = (D[:, 2, 1] - D[:, 1, 2]) / (4 * c), (D[:, 0, 2] - D[:, 2, 0]) / (4 * c), (D[:, 1, 0] - D[:, 0, 1]) / (4 * c)
        b = Q0[i]; Q[:, i] = np.concatenate([q[:, 3:] * b[:3] + b[3] * q[:, :3] + np.cross(q[:, :3], b[:3]), q[:, 3:] * b[3] - (q[:, :3] @ b[:3])[:, None]], 1)
    return Q, X


FOLLOW = dict(neck_007=4., neck_008=6., neck_009=8., neck_010=9., neck_011=10., neck_012=10., head=11.)      # degrees each joint turns when she looks where her rider looks: only what is ahead of the seat, the end of the neck more than its middle
FOLLOWS = dict(follow_left=(3, -1), follow_right=(5, 1))                                    # their places on the number `ridden`; 4 between them is `ridden` itself


def follow(side):
    """A still picture for the same layer: she turns neck and head to where her rider looks, about each joint's own upright axis, so that it is a bend to the side whatever shape the neck has under it; the eyes are there first."""
    from rig import to_left
    r = show.dragon().rig; g = np.load(os.path.join(W_OF[0], 'glide.npz')); Q, X = laid(*ridden(), SLIP, g['Q'], g['X']); Q0 = still(g['Q'][:1])[0].astype(float); mul = lambda a, b: np.concatenate([a[3:] * b[:3] + b[3:] * a[:3] + np.cross(a[:3], b[:3]), [a[3] * b[3] - a[:3] @ b[:3]]])
    for j in (*FOLLOW, 'eye_L', 'eye_R'):
        i = r.i(j); h = np.radians(FOLLOW.get(j, 14.)) / 2 * -side
        if j in FOLLOW: d = A((0, np.sin(h), 0, np.cos(h)))
        else: R = r.rest()[i][:3, :3]; a = R.T @ A((0, 1., 0)); d = np.r_[a / np.linalg.norm(a) * np.sin(h), np.cos(h)]
        Q[:, i] = mul(Q0[i], d)
        X[:, i] = g['X'][0][i]
    return Q, X


SLIPS = (.06, .12, .19, .30, .46, .68)                                                       # the slip as still pictures at these seconds: in the game a number runs through them, so it begins when the mod says so
FROM_LAUNCH = ('roll_right', 'roll_left', 'stop', 'surge', 'rise')                                  # these may also begin out of `launch`, where she hangs steeper and beats wider: a second state of the same clip that takes .5 s to come in
BACK = [f'neck_{i:03d}' for i in range(5, 13)] + ['head', 'eye_L', 'eye_R']                 # what turns when she looks back: only what is in front of the seat
W_OF = ['']                                                                                 # the folder the clips are in


WAY = ['second', 'noseUp', 'rollRight', 'speed', 'climb', 'turnRateRight', 'g', 'height', 'ahead', 'right', 'speedRight']              # degrees, m/s, degrees a second, metres from where the clip began. The last one, the speed to her right, only the two crashes have: there she slides another way than she looks
CRASHES = ('crash', 'crash_low')                                                            # they have a clip and a way for each slope of the ground
# what goes out together; look_ahead is one still picture, the glide's first: what the look down is measured against
SETS = dict(fight=('sweep_fire', 'sweep_fire_back', 'leap_off', 'leap_air', 'leap_land', 'lunge', 'finish', 'stagger_left', 'stagger_right', 'roar_ground'), dead=('crash', 'dead', 'crash_low', 'dead_low', 'die_dazed', 'dead_ground'), ground=('stand', 'dazed_in', 'dazed', 'dazed_out', 'bite', 'eat', 'listen', 'ground_fire', 'wing_left', 'wing_right', 'tail', 'strike', 'strike_land', 'drop', 'snap', 'take_off', 'rise_up'), keep=('land', 'land_beat', 'lie_in', 'lie', 'lie_out', 'waits', 'walk_in', 'walk', 'walk_out', 'turn_left_in', 'turn_left', 'turn_left_out', 'turn_right_in', 'turn_right', 'turn_right_out', 'step_left', 'step_right'), ride=('roll_right', 'roll_left', 'stop', 'surge', 'roar_short', 'rise', 'look_back', 'slip', 'follow'), third=('plunge', 'plunge_fire', 'plunge_in_right', 'plunge_fire_in', 'plunge_fire_out', 'plunge_out', 'plunge_out_fire'), second=('roar_air', 'hit_air', 'hover_in', 'hover', 'hover_out', 'hover_fire_in', 'hover_fire', 'hover_fire_out', 'fire_in', 'fire', 'fire_out', 'fall_in', 'fall'), first=('glide', 'beat', 'launch', 'dive', 'dive_fire', 'beat_in', 'beat_out', 'harder', 'easier', 'dive_in_right', 'dive_fire_in', 'dive_fire_out', 'pull_out', 'pull_out_fire', 'look_down', 'look_ahead', 'ridden'))
SETS['fly'] = (*ride.LOOPS, *(n + low for n in ride.LINKS for low in (('', '_low') if n in ride.BOTTOM else ('',))))      # under a rider's hand: ride.py writes them, into a file of their own
FILES = {'dragon-': 'first+second+third+ride+dead', 'dragon-ground-': 'ground+keep+fight'}       # two files, for git takes no file over 50 MB: hers in the air and hers on the ground. One table for both
LEAVE = dict(beat=2.6, launch=1.95, hover=1.95, hover_fire=1.95, walk=2.1, turn_left=2.1, turn_right=2.1)                             # a beating loop is left where a beat ends: every so many seconds
FLAME = dict(sweep_fire=(1.92, 4.56), sweep_fire_back=(1.92, 4.56), ground_fire=(1.6, 3.18), plunge_fire_in=(.82, None), plunge_fire=(0, None), plunge_fire_out=(0, .2), plunge_out_fire=(0, 2.35), dive_fire_in=(.82, None), dive_fire=(0, None), dive_fire_out=(0, .2), pull_out_fire=(0, 2.35), fire_in=(1.0, None), fire=(0, None), fire_out=(0, .22), hover_fire_in=(1.4, None), hover_fire=(0, None), hover_fire_out=(0, .25))         # from when to when fire leaves the mouth, as in the film; None: to its end
SPITS = dict(spit=(.5, .9), spit_up=(.6, 1.8), spit_air=(.5, 1.0))                                                      # from when to when what she throws may leave her mouth: there the table says where it is


def bare(n):
    """glide_sink_left -> glide, -1, -1"""
    if n.startswith('ride_'): return ride.place(n)
    if n in PLAIN: return n, 0, 0
    x = -1 if n.endswith('_left') else 1 if n.endswith('_right') else 0; n = n.removesuffix('_left').removesuffix('_right'); y = -1 if n.endswith('_sink') else 1 if n.endswith('_rise') else 0; return n.removesuffix('_sink').removesuffix('_rise'), x, y


def pushes(Q, X, i):
    """Where a wing beat pushes hardest: the seconds at which the hand (joint i) goes down fastest against the trunk."""
    r = show.dragon().rig; way = []; j = i
    while j > 0 and r.names[j] != 'pelvis': way.append(j); j = r.parent[j]
    p = np.zeros((len(Q), 3))
    for j in way: q = Q[:, j]; t = 2 * np.cross(q[:, :3], p); p = p + q[:, 3:] * t + np.cross(q[:, :3], t) + X[:, j]
    v = -np.gradient(p[:, 1], 1 / FPS); v = np.convolve(np.pad(v, 6, 'edge'), np.ones(13) / 13, 'valid'); return [k for k in range(1, len(v) - 1) if v[k] > 4 and v[k] >= v[k-1] and v[k] > v[k+1] and v[k] == v[max(0, k - 50):k + 51].max()]


def keys_of(v, turns, tol):
    """The pictures a joint needs: every 16th, 8th, 4th or 2nd, if the straight line between them stays within tol of all the others (radians or metres), else all. It keeps the file under the 50 MB git takes; what is played is the same (the skin of the wings, thirty metres wide, to two millimetres)."""
    n = len(v)
    for step in (16, 8, 4, 2):
        k = np.unique(np.r_[np.arange(0, n, step), n - 1]); i = np.arange(n); a = np.clip(np.searchsorted(k, i, 'right') - 1, 0, len(k) - 2); w = ((i - k[a]) / (k[a + 1] - k[a]))[:, None]; p, q = v[k[a]], v[k[a + 1]]
        off = 2 * np.arccos(np.clip(np.abs((slerp(p, q, w) * v).sum(1)), 0, 1)).max() if turns else np.linalg.norm(p * (1 - w) + q * w - v, axis=1).max()
        if off < tol: return k
    return np.arange(n)


def write(W, path, which='first'):
    """The clips of a set in one file, the skeleton and how it moves, no mesh; and beside it the table for graph, recipe and mod."""
    import standing as ground; c = show.dragon(); r = c.rig; n = len(r.names); G = r.rest().copy(); G[:, :3, 3] *= c.size; buf, views, acc = bytearray(), [], []; want = [b for s in which.split('+') for b in SETS[s]]; hand = r.i('wing_hand_L')
    known = {}                                                                              # one stretch of the file for each clip, and what is there already isn't stored again: 6 MB less, the same movement
    def put(x, ty, box=False, short=False):
        x = np.ascontiguousarray(np.round(np.clip(x, -1, 1) * 32767) if short else x, '<i2' if short else 'f4'); b = x.tobytes()
        if (b, ty, short) in known: return known[b, ty, short]
        v = views[-1]; o = len(buf) - v['byteOffset']; buf.extend(b); v['byteLength'] = o + len(b); a = dict(bufferView=len(views) - 1, **({'byteOffset': o} if o else {}), componentType=5122 if short else 5126, count=x.shape[0], type=ty, **({'normalized': True} if short else {})); a.update(dict(min=x.min(0).tolist(), max=x.max(0).tolist()) if box else {}); acc.append(a); known[b, ty, short] = len(acc) - 1; return len(acc) - 1
    later = []
    def part(): views.append(dict(buffer=0, byteOffset=len(buf), byteLength=0))
    part()
    nodes = []
    for i in range(n): p = r.parent[i]; L = G[i] if p < 0 else np.linalg.inv(G[p]) @ G[i]; k = [j for j in range(n) if r.parent[j] == i]; nodes.append(dict(name=r.names[i], translation=[float(x) for x in L[:3, 3]], rotation=[float(x) for x in build.quat(L[:3, :3])], **({'children': k} if k else {})))
    ib = put(np.linalg.inv(G).transpose(0, 2, 1).reshape(n, 16), 'MAT4'); anims, times = [], {}; table = dict(seat={k: list(v) if isinstance(v, tuple) else v for k, v in SEAT.items()}, comment='Made by art/dragon/clips.py. turn: -1 left, 1 right. climb: -1 sinking, 1 rising. Seconds, metres, degrees; x right, y up, z ahead. The clips are level and root stands still: the mod orders the lean and turns her about `pivot`, metres from root.', pivot=[0, float(PIVOT[1]), float(PIVOT[2])], bankAtTurn1=BANK, wayColumns=WAY, walkedColumns=ground.WALKED, addedColumns=['second', 'noseUp', 'rollInwards', 'height'], jetColumns=['second', 'right', 'up', 'ahead', 'wayRight', 'wayUp'], states={}, links={}, layer={}, push={}, flame={}, moments={})
    between = {'crash': ('fall', 'dead'), 'crash_low': ('fall_in', 'dead_low'), 'die_dazed': ('dazed', 'dead_ground'), **ground.LINKS_OF, **{k: v[:2] for k, v in LINKS.items()}, **{k: v[:2] for k, v in ride.LINKS.items()}, **{k + '_low': (v[0], ride.LINKS[k][1]) for k, v in ride.BOTTOM.items()}}
    W_OF[0] = W; have = sorted(x[:-4] for x in os.listdir(W) if x.endswith('.npz')) + ['look_ahead', 'ridden', *(f'slip_{i + 1}' for i in range(len(SLIPS))), *FOLLOWS]; have = [f for f in have if f in want or bare(f)[0] in want or f.startswith('slip_') and 'slip' in want or f in FOLLOWS and 'follow' in want] + (list(ride.SWINGS) if 'fly' in which.split('+') else []); assert {b for b in want} <= {f for f in have} | {bare(f)[0] for f in have} | {'slip', 'follow'}, 'a clip is missing'
    for f in have:
        part(); z = np.load(f'{W}/{"glide" if f in ("look_ahead", "ridden", *FOLLOWS, *ride.SWINGS) or f.startswith("slip_") else f}.npz'); Q, X = follow(FOLLOWS[f][1]) if f in FOLLOWS else laid(*ridden(), HERS, z['Q'], z['X']) if f == 'ridden' else tuple(np.repeat(v[round(SLIPS[int(f[5:]) - 1] * FPS)][None], FPS + 1, 0) for v in slip()) if f.startswith('slip_') else (z['Q'], z['X'])
        if f.startswith('slip_') : Q, X = laid(Q, X, RIDDEN, *ridden())                      # the slip is seen with the rider on her: its spikes are the ridden ones
        if f == 'look_back': g = np.load(f'{W}/glide.npz'); Q, X = laid(Q, X, [x for x in names() if x not in BACK], g['Q'], g['X'])      # and what is behind the seat stays as it is while she looks back
        Q, X = (np.repeat(v[:1], len(v), 0) for v in (Q, X)) if f == 'look_ahead' or f in ride.SWINGS else (Q, X)
        if f in ride.SWINGS: Q = ride.swung(Q, ride.SWINGS[f][1])
        Q = still(Q).astype('f4'); lo = bool(z['loop']); b, x, y = (f, 0, 0) if f in WAYS else bare(f)
        if b in ('beat', 'launch', 'beat_in', 'beat_out', 'harder', 'easier', 'pull_out', 'pull_out_fire', 'plunge_out', 'plunge_out_fire', 'hit_air', 'hover', 'hover_in', 'hover_out', 'hover_fire', 'hover_fire_in', 'hover_fire_out', 'roll_right', 'roll_left', 'stop', 'surge', 'rise', 'rise_up', 'roar_short', 'land', 'land_beat', 'ride_beat', 'ride_drive', 'ride_hover', 'ride_flap', 'ride_surge', 'ride_brake', 'ride_tip', *(k + '_low' for k in ride.BOTTOM)): table['push'][f] = [round(k / FPS, 3) for k in pushes(Q, X, hand) if (b != 'hit_air' or k > FPS) and k < ground.TOUCH.get(b, 99) * FPS]
        m = len(Q); sa, ch = [], []; whole = RIDDEN + HERS if f == 'ridden' or f in FOLLOWS or f.startswith('slip_') else ()      # a picture of that layer has a channel for every joint of the layer, also for one that is as she was built (layers.py)
        for i in range(n):
            for v, ty, w, rest, tol in ((Q[:, i], 'VEC4', 'rotation', nodes[i]['rotation'], 2e-5), (X[:, i], 'VEC3', 'translation', nodes[i]['translation'], 1e-4)):
                if not (w == 'rotation' and r.names[i] in whole) and np.ptp(v, axis=0).max() < tol and np.abs(v[0] - A(rest)).max() < tol: continue
                v = v.astype(float); v = v / np.linalg.norm(v, axis=1, keepdims=True) if w == 'rotation' else v; skin = r.names[i].startswith('wing_skin'); less = b in SETS['keep'] and r.names[i].startswith(('wing_skin', 'wing_finger')); k = keys_of(v, w == 'rotation', ((1.2e-3 if skin else 4e-4) if w == 'rotation' else 2e-3 if skin else 5e-4) * (2.5 if less else 1)); t = (m, len(k)); times[t] = times[t] if t in times else put(k[:, None] / FPS, 'SCALAR', True)
                sa.append(dict(input=times[t], output=put(v[k], ty, short=w == 'rotation'), interpolation='LINEAR')); ch.append(dict(sampler=len(sa) - 1, target=dict(node=i, path=w)))
        assert not any(q['target']['node'] == 0 for q in ch), f + ': root moves'; anims.append(dict(name=f, samplers=sa, channels=ch)); sec = round((m - 1) / FPS, 4)
        if b in ground.MOMENTS: table['moments'][f] = {k: v for k, v in ground.MOMENTS[b].items()}
        if b in ('walk', 'walk_in', 'walk_out') or b[:5] in ('turn_', 'step_') and (b in ground.STATES or 'steps' in ground.LINKS[b][3]): table['moments'][f] = ground.footfalls(f)
        if 'moments' in z.files: table['moments'][f] = json.loads(str(z['moments']))
        if b in FLAME: table['flame'][f] = [FLAME[b][0], FLAME[b][1] or (sec if lo else round(float(z['next']), 4))]
        if f == 'ridden': table['layer'][f] = dict(seconds=sec, joints=RIDDEN + HERS, clips={f: dict(ridden=1)}); continue
        if f.startswith('slip_'): table['layer']['ridden']['clips'][f] = dict(ridden=round(1 + SLIPS[int(f[5:]) - 1], 2)); continue
        if f in FOLLOWS: later.append((f, FOLLOWS[f][0])); continue
        if f in ride.SWINGS: table['layer'][f] = dict(seconds=sec, joints=list(ride.SWING), clips={f: dict(look=ride.SWINGS[f][0])}); continue
        if f == 'look_back': table['layer'][f] = dict(seconds=sec, joints=BACK, clips={f: dict(look=-1)}); continue
        if b.startswith('look_'): table['layer'].setdefault(b, dict(seconds=sec, clips={}))['clips'][f] = dict(turn=x); continue
        e = table['states' if lo else 'links'].setdefault(b, dict(seconds=sec, blendIn=ride.fades(b) if b.startswith('ride_') else BLEND.get(b, BLEND.get(b.removesuffix('_left').removesuffix('_right'), FADE)), blendCurve='SmoothStep', clips={})); e['clips'][f] = dict(turn=x, climb=y) if lo or b in CRASHES else dict(turn=x)
        if lo and b in LEAVE: e['leaveEvery'] = LEAVE[b]
        if not lo: a_, b_ = between[b] if b in between else [q[0] for q in WAYS[b]()[:2]]; e.update({'from': a_, 'to': b_}, goOverAt=round(float(z['next']), 4))
        if b in FLAME and b in ground.LINKS: import mouth; u = np.round(np.arange(np.ceil(FLAME[b][0] * 10) / 10, FLAME[b][1] + .001, .1), 1); e['jet'] = np.round(mouth.shown(W, f, np.r_[FLAME[b][0], u, FLAME[b][1]])[:, :6], 2).tolist()
        if b in SPITS: import mouth; e['jet'] = np.round(mouth.shown(W, f, np.arange(SPITS[b][0], SPITS[b][1] + .001, .05))[:, :6], 2).tolist()      # what she throws leaves her jaws where they are in that clip at that moment, and the way they point
        if b in ground.LEAPS: e['leap'] = ground.LEAPS[b](); table['leapColumns'] = ['second', 'share of the way', 'metres up']
        if (on := ground.ways(f)) is not None:
            if lo: e.setdefault('walks', {})[f] = on
            elif f in ground.TOUCH: e['way'], e['beginsAbove'], e['beginsBehind'], e['stands'] = on[0], *on[1], ground.TOUCH[f]
            else: e['walked'] = on
        if 'way' in z.files:
            w = np.round(z['way'], 2); w = np.c_[w, np.zeros((len(w), len(WAY) - w.shape[1]))].tolist()
            if b in CRASHES: e.setdefault('ways', {})[f] = w; e['begins'] = np.round(z['begins'], 2).tolist(); table['moments'][f] = {k: [float(v)] for k, v in z['says']}
            if f == b or b not in CRASHES: e['way'] = w
        if b in LEAN: from flight import keys; u = np.arange(0, float(z['next']) + .001, .1); e['added'] = np.round(np.c_[u, *(keys(u, k) for k in LEAN[b])], 2).tolist()
        if b in ACTS: from flight import keys, NAMES; u = np.arange(0, float(z['next']) + .001, .1); k = LINKS[b][3].get('speed', NAMES['speed']); e['acts'] = ACTS[b]; e.update(dict(hard=b + '_hard') if b in FROM_LAUNCH else {}); e['speed'] = np.round(np.c_[u, (keys(u, k) if isinstance(k, list) else np.full(len(u), k)) / NAMES['speed']], 3).tolist()
        if b == 'fall_in': w = np.round(dropped(float(z['next']))[0], 2); e['way'] = np.c_[w, np.zeros((len(w), len(WAY) - w.shape[1]))].tolist()
        if b == 'fall': e.update(noseUp=NOSE, rollRight=ROLL, turnRateRight=SPIN, fastest=LAST)
    for f, at in later: table['layer']['ridden']['clips'][f] = dict(ridden=at)
    d = dict(asset=dict(version='2.0', generator='art/dragon'), scene=0, scenes=[dict(nodes=[0])], nodes=nodes, skins=[dict(joints=list(range(n)), skeleton=0, inverseBindMatrices=ib)], animations=anims, accessors=acc, bufferViews=views, buffers=[dict(byteLength=len(buf))]); j = json.dumps(d, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    open(path + 'clips.glb', 'wb').write(struct.pack('<4sII', b'glTF', 2, 12 + 8 + len(j) + 8 + len(buf)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(buf), b'BIN\0') + bytes(buf)); print('FILE', len(anims), 'clips', round(sum(acc[a['samplers'][0]['input']]['max'][0] for a in anims)), 'seconds', round(os.path.getsize(path + 'clips.glb') / 1e6, 1), 'MB'); return table


def tell(table, path):
    t = json.dumps(table, indent=1); import re; t = re.sub(r'\[\s+([^\[\]{}]*?)\s+\]', lambda q: '[' + ' '.join(q[1].split()) + ']', t); t = re.sub(r'\{\s+("(?:turn|climb|second)": [^{}]*?)\s+\}', lambda q: '{' + ' '.join(q[1].split()) + '}', t); open(path, 'w').write(t + '\n')


def both(W, folder):
    """The two files and the one table for them."""
    T = None
    for start, sets in FILES.items():
        t = write(W, f'{folder}/{start}', sets); files = {f'models/{start}clips.glb': sorted(x for part in ('states', 'links', 'layer') for e in t[part].values() for x in e['clips'])}
        if T is None: T = dict(t, files=files)
        else: T['files'].update(files); [T[k].update(t[k]) for k in ('states', 'links', 'push', 'flame', 'moments')]
    old = f'{folder}/dragon-flight.json'; old = json.load(open(old)) if os.path.exists(old) else {}; f = f'models/{ride.FILE}clips.glb'
    if f in old.get('files', {}): T['files'][f] = old['files'][f]; T['ride'] = old['ride']; [T[k].update({n: v for n, v in old[k].items() if n.startswith('ride_')}) for k in ride.PARTS]      # a rider's clips stay as ride.py wrote them
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted(T[k].items()))
    tell(T, f'{folder}/dragon-flight.json')


if __name__ == '__main__':
    if sys.argv[2:3] == ['write']: both(sys.argv[1], sys.argv[3])
    else: make(sys.argv[1], sys.argv[2:])
