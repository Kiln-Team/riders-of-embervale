# SPDX-License-Identifier: MIT
"""Torn down and torn free: torn.py <folder of the clips> [name ...] makes them (it wants stand.npz and hover.npz there), by the means of standing.py, trapped.py and chained.py. Each for both sides: `_left` when the first chain pulls at her left and she lies on her left side.
Two chains hold her in the air (`chained_between`). They draw tight, and she is torn out of it, onto her side: the trunk goes first, wings, neck and tail are left behind and the air bends them up (`chained_down`, 1.1 s, as long as the fall takes from any height). She strikes with all her weight, the wing that stood up in the wind topples after her, she ploughs twelve metres over the ground, everything loose trailing, comes to rest and sinks into `chained_lies` (`chained_crash`). One performance, cut in two.
Metres of her model, a metre of the game is 1.33 of them. The mod moves her root and keeps it upright; leaning and rolling are in here.
torn.py <folder> write <models> puts them into models/dragon-chain-clips.glb and the table, torn.py listed <mod> their lines into the cook's list. torn.py <folder> strip <clip> <view> <out.jpg> <columns> <second,second,...>; film <clip+clip...> <view> <out.mp4>"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
import chained as C_
import sides, tugged
from standing import A, HZ, TAILS, LINKS, STATES, MOMENTS, sm, wander
N_, K_ = S.N_, C_.K_; G_ = .75
SIDES = 'left', 'right'
sides.lying()

# ---------------------------------------------------------------------------------------------- the V, held by two chains: tugged.py's `chained_between`. The mod plays it for 0.6 s and lets her fall; so the fall begins in the middle of that loop, out of `vee_...`, which is the same loop from there on
VEE, HIGH = 1.2, 10.9                                                                      # she hangs 10.5 m of the game up (ChainNumbers.HangsHigh), which is this much for `root`
for s_ in SIDES:
    STATES[f'vee_{s_}'] = (lambda u, P=VEE, f=STATES[f'chained_between_{s_}'][0]: f(np.mod(np.asarray(u, float) + .6, P), P)), VEE; S.PRE[f'vee_{s_}'] = S.PRE[f'chained_between_{s_}']
    for k_ in 'chained_between_', 'vee_': S.GROUNDS[k_ + s_] = lambda x, z: 0 * x - HIGH    # the ground as far down as it is there: the tips of her wings reach it at the bottom of a stroke

# ---------------------------------------------------------------------------------------------- down, and over the ground
FALLS, SLIDES, CRASH = 1.1, 1.9, 2.8; FAR = 12 / G_; STRIKES = FALLS; END = FALLS + CRASH
TAILS['streams'] = [8, 16, 24, 30, 34, 36, 37, 36, 35, 33, 31, 29, 27, 25, 23, 21]        # the trunk is torn away downwards, the tail is left behind
N_['streams'] = [24, 34, 38, 34, 22, 8, -4, -12, -16, -16, -14, -12]


def torn(T):
    """How the mod moves her: HuntWay.Chains' curve, 1.1 s from any height, 13 m/s down and 13.9 ahead as she strikes; then the furrow, metres = 12 x (1 - (1 - t / 1.9)^2.2)."""
    t = np.clip(T, 0, FALLS); P = S.hermite(t, FALLS, (HIGH, -1.5), (0., 0.), (0., 0.), (-13 / G_, FAR * 2.2 / SLIDES)); g = np.clip((T - FALLS) / SLIDES, 0, 1); P[:, 1] += FAR * (1 - (1 - g) ** 2.2); return P, 0 * T


def rubs(T): g = np.clip((T - STRIKES) / SLIDES, 0, 1); return np.where(T > STRIKES, (1 - g) ** 1.2, 0.) * sm((T - STRIKES) / .12)      # how fast she still goes, 1 to 0
def rides(k, seed, tones=(9, 14, 23)): return lambda T: rubs(T) * k * wander(T, END, seed, tones)                                       # the ground throws her about, the faster the harder
def goes(*row):
    """What is said in metres of the world goes where the mod carries her. row: which of (0, up, ahead) each of its numbers takes."""
    return lambda T: (lambda P: np.stack([{'0': 0 * T, 'u': P[:, 0], 'a': P[:, 1]}[k] for k in row[0]], 1))(torn(T)[0])


HUMPS = ((.86, 1.), (1.17, .75), (1.46, .5))                                                 # seconds after the strike at which the ground throws her up once more, and how hard: less each time, as she slows down
def humps(late=0., up=.07, down=.20, turns=False):
    """Up fast, down again; `late`: what hangs on the trunk follows it. turns: to one side, then to the other."""
    return lambda T: sum((h * (-1) ** (n * turns) * (lambda x: sm(x / up) * (1 - sm((x - up) / down)))(T - STRIKES - t - late) for n, (t, h) in enumerate(HUMPS)), 0 * T)
def thrown(side):
    """What the ground does to her while she slides: a rough ride, the faster the harder, and three humps that go through her from the trunk to the head, the upper wing and the tail. Written for her left side; mirrored for the right one."""
    m = 1 if side == 'left' else -1; upper = 'r' if side == 'left' else 'l'; two = lambda a, b: lambda T: a(T) + b(T); by = lambda k, f: lambda T: k * f(T)
    return dict(mouth=lambda T: goes('0ua')(T) + np.stack([m * (rides(.16, 75)(T) + .30 * humps(.10, turns=True)(T)), .14 * rubs(T) * (1 + wander(T, END, 76, (9, 14, 23))) + .95 * humps(.07, .08, .17)(T), rides(.10, 77)(T) - .35 * humps(.05)(T)], 1),
        look=lambda T: np.stack([rides(3., 78)(T) + 15 * humps(.06, .07, .15)(T) - 7 * humps(.22, .06, .14)(T), m * (rides(3., 79)(T) + 6 * humps(.10, turns=True)(T)), m * (rides(4., 80)(T) + 9 * humps(.08)(T))], 1), jaw=lambda T: 15 * humps(.09, .07, .16)(T),
        foot_l=goes('0au'), foot_r=goes('0au'), high=two(rides(.16, 71), by(.30, humps())), roll=lambda T: m * (rides(4., 72)(T) + 9 * humps(.02)(T)), pitch=two(rides(2.4, 73), by(4., humps(.03, turns=True))), yaw=lambda T: m * (rides(1.8, 74, (5, 9, 14))(T) + 4 * humps(.04, .10, .24, True)(T)),
        sway=lambda T: m * 2.6 * humps(.12, .10, .26, True)(T), **{'raise_' + upper: by(20., humps(.05, .10, .20)), 'back_' + upper: by(-7., humps(.08, .10, .22))})


X = STRIKES
def falling(side):
    K = dict(
        carried=torn, firm=1, led=.20, loose=[(0, 'A'), (.12, 'A'), (.40, 0), (END, 0)], **{k: [(0, 'A'), (.05, 'A'), (.25, 0), (END, 0)] for k in ('gaze', 'blow', 'lash', 'buffet', 'sweep')},      # what the two chains did to her in the V dies away; it doesn't go on without them
        muscle=dict(high=19., roll=12., pitch=14.),
        air=[(0, 'A'), (.05, 'A'), (X - .30, 1), (X, 0), (END, 0)], follow=[(0, 'A'), (.05, 'A'), (X, 0), (END, 0)], g=[(0, 'A'), (.05, 'A'), (.25, 2.2), (X, 2.4), (X + .3, 1), (X + 2.55, 'B'), (END, 'B')], speed=[(0, 'A'), (.05, 'A'), (.5, 20), (X, 26), (X + .5, 6), (X + 2.55, 'B'), (END, 'B')], wind=[(0, 'A'), (.05, 'A'), (X, 1.25), (X + .7, .5), (X + 2.55, 'B'), (END, 'B')],
        # the trunk: torn out from under everything else, over onto her left side; it strikes, gives, is thrown up a little, and rides over the ground until it lies
        high=[(0, 'A'), (.05, 'A'), (.10, 4.3), (.30, 3.9), (.75, 3.0), (X, 2.30), (X + .09, 2.02), (X + .20, 2.22), (X + .35, 2.72), (X + .57, 2.12), (X + .80, 2.24), (X + 1.4, 2.20), (X + 2.0, 2.24), (X + 2.55, 'B'), (END, 'B')], sunk=[(0, 0), (.4, .2), (X, 1.), (END, 1.)],
        roll=[(0, 'A'), (.05, 'A'), (.10, -17), (.35, -38), (.70, -60), (X, -76), (X + .14, -80), (X + .42, -55), (X + .75, -66), (X + 1.2, -60), (X + 1.9, -63), (X + 2.55, 'B'), (END, 'B')], pitch=[(0, 'A'), (.05, 'A'), (.16, -7), (.45, -2), (X - .1, 6), (X + .14, -9), (X + .40, -3), (X + .8, -9), (X + 2.55, 'B'), (END, 'B')], yaw=[(0, 'A'), (.05, 'A'), (.5, -3), (X, 0), (X + .5, 9), (X + 1.1, -4), (X + 1.8, 1), (X + 2.55, 'B'), (END, 'B')],
        side=[(0, 'A'), (.05, 'A'), (X, .1), (X + 2.55, 'B'), (END, 'B')], ahead=[(0, 'A'), (.05, 'A'), (X, .2), (X + .3, .7), (X + 1., .55), (X + 2.55, 'B'), (END, 'B')], curl=[(0, 'A'), (.05, 'A'), (.3, -6), (X, -9), (X + .20, 13), (X + .7, 2), (X + 1.9, 6), (X + 2.55, 'B'), (END, 'B')], hunch=[(0, 'A'), (.05, 'A'), (.25, 7), (X, 3), (X + .16, 10), (X + .7, 2), (X + 2.55, 'B'), (END, 'B')],
        # both wings stand up in the wind; the lower one is smashed flat under her side, the upper one stands a moment longer and topples over her onto the ground
        rate=[(0, 'A'), (.08, 'A'), (.22, 0), (END, 0)], force=[(0, 'A'), (.05, 'A'), (.15, 1.15), (.9, .35), (X + .1, 0), (END, 0)], tuck=[(0, 'A'), (.05, 'A'), (.3, .12), (X, .30), (X + .5, .55), (X + 1.2, .70), (X + 2.55, 'B'), (END, 'B')],
        raise_l=[(0, 'A'), (.05, 'A'), (.20, 14), (.55, 38), (X, 60), (X + .10, 56), (X + .24, 34), (X + .5, 40), (X + 1.9, 36), (X + 2.55, 'B'), (END, 'B')], raise_r=[(0, 'A'), (.05, 'A'), (.20, 12), (.55, 16), (X, 12), (X + .16, 10), (X + .34, -10), (X + .52, -46), (X + .68, -84), (X + .82, -74), (X + .98, -84), (X + 2.55, 'B'), (END, 'B')],
        back_l=[(0, 'A'), (.05, 'A'), (.4, 14), (X, 22), (X + .4, 44), (X + 1.3, 40), (X + 2.2, 18), (X + 2.55, 'B'), (END, 'B')], back_r=[(0, 'A'), (.05, 'A'), (.4, 10), (X, 14), (X + .5, 30), (X + 1.3, 34), (X + 2.2, 12), (X + 2.55, 'B'), (END, 'B')], twist=[(0, 'A'), (.05, 'A'), (.4, -.12), (X, -.10), (X + .5, .05), (X + 2.55, 'B'), (END, 'B')], splay=[(0, 'A'), (.05, 'A'), (.5, 5), (X + .4, 4), (X + 2.55, 'B'), (END, 'B')],
        on_l=0., on_r=0.,
        # the hind legs hang after her, then fall to the ground one on the other
        hold=[(.45, 'limp', .45)], legs=[(.45, 'limp', .45)], hang=[(0, 0), (.25, 18), (X - .1, 10), (X + .15, -16), (X + .5, 0), (END, 0)], gf=[(0, 0), (.45, 0), (X - .12, 1), (END, 1)], gn=[(0, 0), (.02, 0), (.34, 1), (END, 1)], gt=[(0, 0), (.02, 0), (.40, 1), (END, 1)],
        foot_l=['way', (0, -2.2, -3.6, .6), (X - .3, -2.4, -3.8, 1.1), (X, -2.5, -3.7, 1.0), (X + .10, -2.5, -3.6, .75), (X + .24, -2.4, -3.5, .10), (X + 1.0, -2.35, -3.4, .05), (X + 2.2, -2.3, -2.3, .05), (END, -2.3, -2.3, .05)], foot_r=['way', (0, -3.0, -2.6, 1.8), (X - .3, -3.1, -2.6, 2.5), (X, -3.2, -2.5, 2.4), (X + .10, -3.2, -2.5, 2.1), (X + .36, -2.9, -2.5, .60), (X + .55, -2.8, -2.4, .95), (X + 1.0, -2.7, -2.2, .70), (X + 2.2, -2.5, -.9, 1.0), (END, -2.5, -.9, 1.0)],
        # the head comes last: up over her while she falls, then down like a hammer; it is dragged along, chin on the ground, and stretches out as she stops
        neck=[(0, N_['up']), (.4, N_['streams']), (X - .05, N_['streams']), (X + .22, N_['bound']), (X + 2.55, 'B'), (END, 'B')], mouth=[(0, 0, 7.6, 7.6), (.25, -.3, 7.9, 7.7), (.7, -.7, 7.2, 7.6), (X - .02, -.9, 5.9, 7.8), (X + .10, -.4, 3.2, 8.5), (X + .20, .5, .38, 8.9), (X + .34, .8, 1.25, 8.6), (X + .52, 1.0, .62, 8.4), (X + 1.0, 1.35, .60, 8.0), (X + 1.6, 1.1, .60, 8.2), (X + 2.2, .7, .64, 8.65), (X + 2.55, 'B'), (END, 'B')],
        look=[(0, 14, 0, 0), (.3, 26, 6, -4), (.8, 22, 8, -14), (X, 8, 4, -24), (X + .20, -10, -6, -44), (X + .36, 2, -12, -46), (X + .6, -4, -14, -56), (X + 1.6, -4, -10, -60), (X + 2.55, 'B'), (END, 'B')], bend=[(0, 'B'), (END, 'B')], jaw=[(0, 'A'), (.05, 'A'), (.18, 38), (.8, 30), (X, 40), (X + .19, 30), (X + .26, 5), (X + .50, 24), (X + 1.2, 14), (X + 2.55, 'B'), (END, 'B')], throat=[(0, 'A'), (.2, .7), (X, .5), (X + .3, 0), (X + 2.55, 'B'), (END, 'B')],
        lids=[(0, 0), (X + .08, 0), (X + .18, 1), (X + 1.5, .85), (X + 2.2, .5), (X + 2.55, 'B'), (END, 'B')], breath=[(0, 0), (X, 1.6), (X + .16, -2.4), (X + .9, -1.2), (X + 1.7, 2.4), (X + 2.4, -.5), (X + 2.55, 'B'), (END, 'B')],
        tail=[(0, TAILS['high']), (.45, TAILS['streams']), (X, TAILS['streams']), (X + .34, TAILS['bound']), (X + 2.55, 'B'), (END, 'B')], sway=[(0, 0), (.5, -2.4), (X + .1, -2.0), (X + .6, 4.4), (X + 1.4, 2.4), (X + 2.55, 'B'), (END, 'B')], stamps=[(X, 0, 1.5), (X + .69, -1, .8)])
    K = K if side == 'left' else S.other(('', '', END, K))[3]; K['plus'] = thrown(side); return K


def stilled(f):
    """`chained_lies` as she sinks into it: in the last second of the loop she is still falling back from a heave, and that must not be seen before the loop has begun."""
    def g(u, P=3.0): q = {k: (np.asarray(v, float) if not isinstance(v, str) else v) for k, v in f(u, P).items()}; first = {k: (np.asarray(v, float) if not isinstance(v, str) else v) for k, v in f(0 * u, P).items()}; w = np.asarray(u) > P / 2; return {k: v if isinstance(v, str) or not v.ndim or len(v) != len(u) else np.where(w.reshape(-1, *[1] * (v.ndim - 1)), first[k], v) for k, v in q.items()}
    return g


for s_ in SIDES:
    STATES[f'bound_still_{s_}'] = (stilled(STATES[f'chained_lies_{s_}'][0]), 3.0)
    LINKS[f'torn_{s_}'] = (f'vee_{s_}', f'bound_still_{s_}', END, falling(s_))
    S.CUT[f'torn_{s_}'] = ((f'chained_down_{s_}', 0., FALLS, f'chained_between_{s_}', f'chained_crash_{s_}'), (f'chained_crash_{s_}', FALLS, END, f'chained_down_{s_}', f'chained_lies_{s_}'))
    MOMENTS[f'chained_crash_{s_}'] = dict(strikes=[0.], headStrikes=[.20], wingStrikes=[.70], settles=[SLIDES])


# ---------------------------------------------------------------------------------------------- and free, by herself: out of `chained_lies` to `stand`. One heave, the hind legs come under her and the iron stops her with a jerk; a second one off her side onto her breast, stopped again, higher up; there she stands against it and trembles until it gives: the chain across her neck first, then the one across her wing
FREES, HEAVE, BACK, AGAIN, TEARS, ROARS = 3.2, .70, 1.06, 1.60, (2.20, 2.45), 2.40
def strains(how, seed, tones=(17, 26, 33)):
    """What trembles while she stands against the iron: a little at the first heave, hard before it gives."""
    return lambda T: how * wander(T, FREES, seed, tones) * (.5 * sm((T - .62) / .08) * (1 - sm((T - .86) / .1)) + sm((T - 1.56) / .4) * (1 - sm((T - TEARS[0]) / .06)))


def freed(side):
    """Written for her lying on her left side; for the other one with left and right changed over. She ends in `stand`, which is the same for both: so where hands and feet come to stand is taken from there."""
    n_, s_ = N_['bound'], N_['strains']; half = [(a + b) / 2 for a, b in zip(n_, s_)]; at = lambda k: (lambda v: (v[0], v[1]) if side == 'left' else (-v[0], v[1]))(S.BASE[k if side == 'left' else sides.over(k)]); (lx, lz), (ux, uz), (dx, dz), (hx, hz) = (at(k) for k in ('foot_l', 'foot_r', 'hand_l', 'hand_r')); E = (3.04, 'B'), (FREES, 'B'); a = (0, 'A')
    K = dict(
        firm=1, led=.30, muscle=dict(high=15., roll=11.),
        sunk=[a, (.30, 1.), (HEAVE, .7), (BACK, .85), (1.40, .5), (AGAIN, .3), (2.10, .2), (2.34, 0), (FREES, 0)], high=[a, (.24, 1.92), (HEAVE, 2.48), (.84, 2.44), (BACK, 2.04), (1.16, 2.06), (1.42, 2.50), (AGAIN, 2.82), (1.75, 2.62), (2.02, 2.98), (2.20, 3.02), (2.33, 3.16), (2.44, 3.04), (2.74, 3.56), (2.98, 3.14), *E],
        roll=[a, (.24, -64), (HEAVE, -41), (.84, -43), (BACK, -54), (1.16, -53), (1.40, -39), (AGAIN, -26), (1.75, -31), (2.02, -21), (2.18, -16), (2.34, -4), (2.50, 3), (2.74, -2), *E], pitch=[a, (.24, -6), (HEAVE, 4), (.84, 2), (BACK, -5), (1.20, -4), (AGAIN, 3), (1.76, -3), (2.16, -1), (2.34, 3), (2.52, 12), (2.80, 14), (3.0, 3), *E],
        yaw=[a, (HEAVE, 4), (BACK, -1), (AGAIN, 3), (2.16, 3), (2.44, -4), (2.80, 3), *E], side=[a, (.24, .30), (HEAVE, .40), (BACK, .28), (1.45, .12), (AGAIN, 0), (1.76, .06), (2.2, -.10), (2.40, .05), *E], ahead=[a, (.24, .50), (HEAVE, .72), (BACK, .48), (AGAIN, .85), (1.76, .55), (2.16, .70), (2.44, .15), (2.84, .15), *E],
        curl=[a, (.24, 6), (HEAVE, 11), (BACK, 3), (AGAIN, 2), (2.2, 0), *E], hunch=[a, (.24, 0), (HEAVE, 5), (BACK, 0), (AGAIN, 7), (2.16, 10), (2.44, -3), (2.9, 0), *E],
        # her head: pulled up against the iron, thrown down with her, pressed up again and held there; as it tears it flies up, and she roars
        neck=[a, (.24, n_), (HEAVE, s_), (.86, s_), (BACK + .06, half), (1.18, half), (1.50, s_), (AGAIN, s_), (1.84, N_['low']), (2.18, N_['low']), (2.46, N_['up']), (2.86, N_['up']), *E], bend=[a, (.8, 'A'), (1.7, [0.] * 12), *E],
        mouth=[a, (.24, .65, .42, 8.70), (HEAVE - .04, -.15, 2.25, 7.85), (.86, -.08, 2.05, 7.98), (BACK + .06, .50, .80, 8.50), (1.17, .48, .84, 8.48), (1.38, .28, 1.65, 8.22), (AGAIN - .04, .10, 2.65, 7.95), (1.76, .16, 1.85, 8.20), (2.17, .10, 2.15, 8.05), (2.40, -.2, 6.20, 7.05), (2.60, .45, 6.55, 6.90), (2.80, -.3, 6.0, 7.05), (2.98, 0, 3.5, 7.7), *E],
        look=[a, (.24, -5, -4, -59), (HEAVE - .04, 14, -14, -28), (.86, 10, -10, -32), (BACK + .10, -8, -2, -56), (1.16, -5, -3, -54), (1.36, 2, 2, -32), (AGAIN - .04, 8, 6, -10), (1.76, -9, 3, -6), (2.17, -7, -3, -4), (2.40, 32, 10, 8), (2.62, 36, -11, -10), (2.82, 28, 6, 5), (2.98, -4, 0, 0), *E],
        jaw=[a, (.36, 6), (HEAVE, 34), (.86, 26), (BACK + .04, 8), (1.30, 13), (AGAIN, 30), (1.78, 9), (2.17, 11), (2.32, 28), (2.44, 44), (2.84, 41), (2.98, 10), *E], throat=[a, (.3, .2), (HEAVE, .6), (BACK, .1), (AGAIN, .6), (2.1, .2), (2.42, .85), (2.86, .5), (2.98, 0), *E],
        lids=[a, (.30, .8), (.50, .9), (HEAVE, .4), (BACK, .95), (1.30, .5), (AGAIN, .7), (2.14, .9), (2.32, 0), (2.9, 0), *E], breath=[a, (.26, 3.), (HEAVE, -.6), (BACK, .3), (1.30, 3.4), (AGAIN, -.4), (1.80, .6), (2.20, 4.2), (2.80, -2.), *E],
        tail=[a, (1.24, TAILS['bound']), (1.80, TAILS['down']), (2.20, TAILS['down']), (2.50, TAILS['prop']), (2.90, TAILS['high']), *E], sway=[a, (.24, 1.), (HEAVE, 3.4), (BACK + .08, .8), (AGAIN, -2.4), (2.16, -1.), (2.46, 4.), (2.86, -2.6), *E],
        # the upper hind foot stands first and carries the first heave; the lower one slips through under her once her hips are up
        foot_r=['way', (0, -2.50, -.90, 1.0), (.18, -2.50, -.90, 1.0), (.36, -2.25, -1.25, .95), (.52, ux - .32, uz + .27, .5), (.67, ux, uz, 0.), (.79, ux, uz, -1.), (FREES, ux, uz, -1.)], foot_l=['way', (0, -2.30, -2.30, .05), (HEAVE, -2.35, -2.40, .05), (1.24, -2.30, -2.30, .05), (1.70, -2.25, -2.10, .05), (1.84, -1.8, -1.50, .12), (1.97, -.8, -1.05, .16), (2.08, .35, -1.0, .14), (2.17, lx - .17, lz + .07, .08), (2.25, lx, lz, 0.), (2.36, lx, lz, -1.), (FREES, lx, lz, -1.)],
        hand_r=['way', (0, -7.30, 1.20, 0.), (1.02, -7.30, 1.20, 0.), (1.17, -6.7, 2.4, .50), (1.32, -5.4, 3.45, .70), (1.43, hx - .2, hz + .10, .45), (1.52, hx, hz, 0.), (1.64, hx, hz, -1.), (FREES, hx, hz, -1.)], hand_l=['way', (0, 7.30, 3.40, 0.), (1.80, 7.20, 3.45, 0.), (1.98, 6.6, 3.8, .50), (2.16, dx + .55, dz - .10, .80), (2.25, dx + .11, dz, .45), (2.34, dx, dz, 0.), (2.46, dx, dz, -1.), (FREES, dx, dz, -1.)],
        on_r=[(0, 0), (.96, 0), (1.44, 1), (FREES, 1)], on_l=[(0, 0), (1.78, 0), (2.26, 1), (FREES, 1)],
        raise_r=[a, (.24, -83), (HEAVE, -60), (.84, -63), (BACK, -75), (1.16, -74), (1.40, -58), (AGAIN, -30), (1.80, 0), *E], raise_l=[a, (.24, 40), (HEAVE, 18), (.84, 20), (BACK, 31), (1.16, 30), (1.40, 16), (AGAIN, 4), (1.76, 10), (2.10, -5), (2.30, -4), (2.42, 0), *E],
        back_r=[a, (HEAVE, 18), (BACK, 9), (AGAIN, 0), *E], back_l=[a, (HEAVE, 10), (BACK, 16), (2.0, 0), *E], tuck=[a, (.24, .70), (HEAVE, .62), (BACK, .72), (1.30, .70), (2.24, 1.5), *E], twist=[a, (1.2, .05), (1.8, 0), *E], splay=[a, (1.2, 3), (2., 0), *E], elbow_l=[a, (1.6, .8, 1.6, -.5), (2.3, 'B'), *E], elbow_r=[a, (1.2, .8, 1.7, -.5), (2., 'B'), *E],
        # what stood against the iron flies up: the neck, and the fingers of the wing that the chain lay across
        fan_r=[a, (2.42, 3, 1.15), (2.62, 38, 1.70), (2.84, 22, 1.42), (2.96, 7, 1.2), *E], fan_l=[a, (2.24, 3, 1.15), (2.44, 20, 1.40), (2.80, 11, 1.26), *E], wind=[a, (1.6, .8), *E],
        stamps=[(.67, -1, .4), (BACK, 0, .8), (1.52, -1, .8), (2.25, 0, .4), (2.34, 1, 1.)], plus=dict(mouth=lambda T: np.stack([strains(h, n)(T) for h, n in ((.05, 81), (.04, 82), (.03, 83))], 1), look=lambda T: np.stack([strains(h, n)(T) for h, n in ((1.4, 84), (1.2, 85), (1.8, 86))], 1), high=strains(.025, 87), roll=strains(.8, 88)))
    return K if side == 'left' else S.other(('', '', FREES, K))[3]


for s_ in SIDES:
    LINKS[f'chained_free_{s_}'] = (f'chained_lies_{s_}', 'stand', FREES, freed(s_)); one, two = ('right', 'left') if s_ == 'left' else ('left', 'right')      # the upper side comes first
    MOMENTS[f'chained_free_{s_}'] = {'heaves': [HEAVE, AGAIN], 'thrownBack': [BACK], 'breastSinks': [BACK], one + 'FootStrikes': [.67], two + 'FootStrikes': [2.25], one + 'HandStrikes': [1.52], two + 'HandStrikes': [2.34], 'tears': list(TEARS), 'screams': [[ROARS, 2.90]], 'canLeave': [3.0]}


# ---------------------------------------------------------------------------------------------- into the mod: one file for everything of hers on the chains that lies on the ground or falls to it, chained.py's loop with it
FILE = 'models/dragon-chain-clips.glb'
MINE = tuple(f'chained_{k}_{s}' for k in ('lies', 'down', 'crash', 'free') for s in SIDES)
FADES = {f'chained_{k}_{s}': v for k, v in dict(lies=.20, down=.12, crash=.04, free=.12).items() for s in SIDES}
for s_ in SIDES: MOMENTS[f'chained_lies_{s_}'] = dict(MOMENTS['chained_lies'])


def write(W, models):
    """My file, and my rows in the one table; everything else in it stays as it is."""
    import json
    c = S.clips; path = f'{models}/dragon-flight.json'; T = json.load(open(path)); c.SETS['chain'] = MINE; c.PLAIN = (*c.PLAIN, *MINE); c.BLEND = {**c.BLEND, **FADES}
    for s in SIDES: S.LINKS_OF.update({f'chained_down_{s}': (n if (n := f'chained_between_{s}') in T['states'] else 'hover', f'chained_crash_{s}'), f'chained_crash_{s}': (f'chained_down_{s}', f'chained_lies_{s}'), f'chained_free_{s}': (f'chained_lies_{s}', 'stand')})
    t = c.write(W, f'{models}/dragon-chain-', 'chain'); was = T['files'].get(FILE, ())
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in (*MINE, *was)}, **t[k]}.items()))
    for s in SIDES: T['links'][f'rage_charge_bound_{s}']['from'] = f'chained_lies_{s}'
    f = {k: v for k, v in T['files'].items() if k != FILE}; feel = 'models/dragon-feel-clips.glb'; T['files'] = {**{k: v for k, v in f.items() if k != feel}, FILE: sorted(MINE), feel: f[feel]}; c.tell(T, path); print('written:', ', '.join(MINE))


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if W == 'listed': import charge; charge.listed(a[0], FILE, MINE, ()); sys.exit()
    if a[:1] == ['write']: write(W, a[1]); sys.exit()
    if a[:1] == ['whole']:
        import json
        side, view, out = a[1:4]; row = [(f'chained_between_{side}', .6), (f'chained_down_{side}', FALLS), (f'chained_crash_{side}', CRASH), (f'chained_lies_{side}', 1.5), (f'chained_free_{side}', FREES)][:int(a[4]) if a[4:] else 5]; Q, X_, t0 = [], [], -.6
        for n, much in row: z = np.load(f'{W}/{n}.npz'); k = round(much * S.FPS); x = z['X'][:k].astype(float); x[:, 0] += np.c_[np.zeros(k), torn(t0 + np.arange(k) / S.FPS)[0]] / S.Z; Q.append(z['Q'][:k]); X_.append(x); t0 += much
        Q, X_ = np.concatenate(Q), np.concatenate(X_); np.savez(f'{W}/whole_{side}_{view}.npz', Q=Q, X=X_, next=np.array(len(Q) / S.FPS), loop=np.array(0)); K_.HERE.update(aside=((-38., 5., 13.), (0, 6.4, 7.5), 62.), player=((-3.5, 2.3, 44.), (0, 5.2, 2.), 50.), other=((38., 5., 13.), (0, 6.4, 7.5), 62.)); K_.CROWD = [(-4.5, 34.), (5., 36.), (-13., 12.)]; K_.film.__globals__['CROWD'] = K_.CROWD; K_.film(W, f'whole_{side}_{view}', view, out, '960 540')
    elif a[:1] == ['strip']: K_.strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: K_.film(W, *a[1:])
    else:
        for s_ in SIDES:
            if f'torn_{s_}' in a: z = np.load(f'{W}/chained_lies_{s_}.npz'); np.savez(f'{W}/bound_still_{s_}.npz', **z)      # standing.py leads her home into this file: the loop itself
        S.make(W, a)
