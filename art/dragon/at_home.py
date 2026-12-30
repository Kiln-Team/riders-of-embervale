# SPDX-License-Identifier: MIT
"""At home on her roost: she lies down, rolls herself up, rests, sleeps, drinks and eats. Additions only: every clip she had stays as it is.
LEGSHAPE=<legs> LOW=<folder of lod1.npz> onlegs.py <folder of the clips, with `stand`> at_home.py <name ...>: makes them, as standing.py does.
Then modelrest.py <folder> models/dragon.glb <out> <name ...> (the same movement, counted from the model's own rest), and onlegs.py <out> at_home.py write models: dragon-care-clips.glb and its table dragon-care.json."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import neckway as N
import standing as S
from standing import breaths, cyc, wander
from rig import A

REST, SLEEP, DRINK, EAT = 13., 12., 9., 10.
TROUGH, LOW = 6.75, 6.55                                                                     # metres ahead of her where the middle of a trough is, its long side pointing at her (her snout is too thick for it across), and where she drinks from the ground
BOW, ROUND = [2, 5, 9, 12, 14, 14, 13, 11, 8, 5, 2, 0], [0, 4, 10, 16, 20, 20, 16, 10, 4, 0, -2, -2]                             # the neck's own bow to her left, on top of the way to where the head lies
UPRIGHT, FLAT = [10, 12, 14, 14, 14, 14, 12, 8, 4, 0, -4, -6], [-2, -8, -14, -17, -15, -9, -4, 0, 4, 6, 4, 2]
N_ = S.NECKS
HALF = [(a + b) / 2 for a, b in zip(UPRIGHT, FLAT)]


def rolled(**K):
    """Rolled up to her left: belly on the ground, the tail laid round her until its end lies under her wing, the neck bowed round to the same side, the wings let down like tents, the hands far enough out that the elbows stay round and the skin of the armpit clear of the neck."""
    return {**dict(high=2.44, pitch=-1.5, roll=1.6, yaw=1., side=.05, ahead=.60, curl=16., neck=FLAT, bend=BOW, mouth=(5.0, .17, 4.6), look=(-3, 112, 8), jaw=1.5, tail=S.TAILS['rest'], sway=-10., fling=-29.,
                   hand_l=(5.8, 3.4, 0.), hand_r=(-5.6, 3.6, 0.), elbow_l=(1.2, 1., -.5), elbow_r=(1.2, 1., -.5), fan_l=(-13., .7), fan_r=(-15., .7), wind=.25), **K}


def fans(b, l=0., r=0.): return dict(fan_l=np.stack([-13. + 1.3 * b + l, .7 + 0 * b], 1), fan_r=np.stack([-15. + 1.3 * b + r, .7 + 0 * b], 1))


def bed_rest(u, P=REST):
    """Rolled up and awake: she looks somewhere, holds it with only her breath in her, and moves on with a small quick turn of the head; the neck comes after it (LOOKS). The end of the tail stirs."""
    k = lambda *K, soft=.10: cyc(u, P, *K, soft=soft); b = breaths(u, P, 4, skew=.12); stir = k((0, 0), (5.9, 0), (6.5, 1), (7.1, -.7), (7.8, .4), (8.6, 0), soft=.07); gives = k((1.1, 0), (1.5, 1), (2.6, .55), (4.3, .5), (4.7, -.5), (5.9, -.45), (7.0, -.4), (7.4, -1), (9.0, -.8), (10.2, .3), (11.3, 0), soft=.12)
    return rolled(**fans(b, .5 * gives, -.5 * gives), neck=UPRIGHT, bend=ROUND, high=2.46 + .05 * b - .015 * np.abs(gives), pitch=-1.5 + .5 * b, breath=1.3 * b, roll=1.6 - .55 * gives, mouth=(5.2, 3.1, 4.9), look=(1, 82, 0), jaw=1.8 + 1.2 * b, throat=.12 + .16 * b,
                  lids=k((0, .12), (1.25, .12), (1.36, 1), (1.46, 1), (1.75, .10), (3.6, .16), (4.5, .16), (4.62, 1), (4.74, 1), (5.0, .12), (7.1, .2), (7.3, .8), (7.6, .34), (8.3, .42), (8.42, 1), (8.6, 1), (8.9, .3), (9.6, .2), (9.75, 1), (9.87, 1), (10.2, .12), (12.2, .3), (12.7, .12), soft=.02), sway=-10. + .55 * stir, lash=9. * stir)


def bed_sleep(u, P=SLEEP):
    """Asleep, the chin on the ground beside her hand: two long breaths, and with each the fire glows up in her throat. Once something runs through her: the end of the tail, a finger of the wing, the jaw."""
    k = lambda *K, soft=.05: cyc(u, P, *K, soft=soft); b = breaths(u, P, 2, skew=.10); t = k((0, 0), (7.9, 0), (8.05, 1), (8.22, -.6), (8.4, .7), (8.6, -.2), (8.85, 0), soft=.02)
    return rolled(**fans(1.6 * b, 1.6 * t, 0.), high=2.42 + .07 * b, pitch=-1.6 + .8 * b, breath=1.8 * b, lids=1., throat=.10 + .75 * b ** 1.4, jaw=1.2 + 1.1 * b + 1.2 * np.abs(t), mouth=np.stack([5.0 + 0 * u, .17 + .035 * b, 4.6 + 0 * u], 1), look=np.stack([-3 + .8 * b + .7 * t, 112 + .8 * t, 8 + 0 * u], 1), lash=7. * t)


def jaws_from(skull, look):
    """Where the mouth is when the skull's joint is there and looks so: the other way round than standing.py asks."""
    e, l = np.radians(look[:, 0] + 6), np.radians(look[:, 1]); M = S.MOUTH; my, mz = M[1] * np.cos(e) + M[2] * np.sin(e), M[2] * np.cos(e) - M[1] * np.sin(e); return skull + np.stack([mz * np.sin(l), my, mz * np.cos(l)], 1)


def dips(u, P, y, z, up, steep=-64, down=((0., 2.9), (6.15, 8.5)), sips=.62):
    """Mouth into the water, some long draughts, then the neck opens and carries the back of her head up while the snout still hangs; the chin tips up last, and it runs down her throat. The nose goes first on the way back and she slows down over the water. up: where the back of the
    skull is then, metres up and ahead."""
    k = lambda *K, soft=.06: cyc(u, P, *K, soft=soft); b = breaths(u, P, 3); (a0, a1), (b0, b1) = down; drinks = np.maximum(k((a0 - .1, 0), (a0 + .3, 1), (a1 - .3, 1), (a1, 0), (b0, 0), (b0 + .4, 1), (b1 - .3, 1), (b1, 0), soft=.03), 0); n = round(P / sips); s = .5 - .5 * np.cos(2 * np.pi * n * u / P)
    rise = lambda first=0., soft=.10: k((a0 + .15, 0), (a1 - .1 - first, 0), (a1 + 1.05 - first, 1), (b0 - 1.60 - first, 1), (b0 - .55 - first, .24), (b0 + .15 - first, 0), (b1 - .2, 0), soft=soft); lift, tip = rise(), k((a0, 0), (a1 + .45, 0), (a1 + 1.45, 1), (b0 - 1.80, 1), (b0 - .35, 0), (b1, 0), soft=.12); w = np.clip(rise(.08), 0, 1)[:, None]
    N = A(N_['over']) + (A(N_['stand']) - A(N_['over'])) * w; swallow = k((a1 + 1.0, 0), (a1 + 1.25, 1), (a1 + 1.55, 0), (b1, 0), (b1 + .2, .5), (P, 0), soft=.03)
    look = np.stack([steep + (-14 - steep) * tip + 1.2 * s * drinks, 6 * wander(u, P, 11, (1, 2)) * lift, 3. * wander(u, P, 12, (1,))], 1); low = np.stack([.03 * wander(u, P, 9, (1, 2)), y + .03 * s * drinks, z + .05 * wander(u, P, 10, (1, 2))], 1)
    there = lambda q: q - jaws_from(0 * q, np.stack([steep + 0 * u, 0 * u, 0 * u], 1)); skull = there(low); skull = skull + (np.stack([.15 * wander(u, P, 9, (1, 2)), up[0] + .02 * b, up[1] + 0 * u], 1) - skull) * lift[:, None]
    return dict(high=2.80 + .22 * lift + .02 * b, pitch=-5 + 7 * lift + .5 * b, roll=.8 * wander(u, P, 7, (1, 2)), yaw=0., side=.03 * wander(u, P, 8, (1, 2)), ahead=.62 - .10 * lift, breath=.8 * b, neck=N, mouth=jaws_from(skull, look), look=look, jaw=2.5 + 7. * s * drinks + 3. * swallow, throat=.25 * swallow, tongue=0.,
                lids=k((0, .30), (a1 - .2, .34), (a1 + .5, .08), (a1 + 1.2, .08), (a1 + 1.3, 1), (a1 + 1.42, 1), (a1 + 1.7, .1), (b0 + .5, .30), (b1 - .2, .34), soft=.02), tail=A(S.TAILS['rest']), sway=1.1 * wander(u, P, 13, (1, 2)), fan_l=np.stack([2 + 1.6 * b, 1.15 + 0 * u], 1), fan_r=np.stack([2 + 1.6 * b, 1.15 + 0 * u], 1), wind=.6)


def drink(u, P=DRINK): return dips(u, P, .84, TROUGH, (3.75, 5.62), -58)
def drink_low(u, P=DRINK): return dips(u, P, .22, LOW, (3.35, 5.62))


def eat_trough(u, P=EAT):
    """From the feed trough: a grab into it, the head comes up with the piece, two tosses throw it back into the jaws, she swallows and licks the lips; once she only noses about in it."""
    k = lambda *K, soft=.05: cyc(u, P, *K, soft=soft); b = breaths(u, P, 3); z = TROUGH; N = lambda *K: k(*((t, *N_[n]) for t, n in K), soft=.07)
    return dict(high=k((.3, 2.82), (.8, 2.80), (1.7, 2.96), (3.0, 2.98), (4.2, 2.82), (5.6, 2.80), (6.5, 2.96), (8.0, 2.98), (9.3, 2.84)) + .02 * b, pitch=k((.3, -4), (.8, -5), (1.8, 1), (3.1, 1), (4.2, -4), (5.6, -5), (6.6, 1), (8.1, 1), (9.3, -3)) + .4 * b, roll=k((.8, 1.2), (3.0, -.8), (5.6, -1.4), (8.0, .8)), yaw=0., ahead=k((.5, .64), (1.9, .50), (3.2, .50), (4.6, .64), (5.7, .64), (6.8, .50), (8.2, .50)), breath=.9 * b,
                neck=N((.25, 'over'), (.95, 'over'), (1.9, 'stand'), (3.2, 'stand'), (4.2, 'over'), (5.75, 'over'), (6.7, 'stand'), (8.3, 'stand'), (9.5, 'over')),
                mouth=k((.25, .03, .90, z), (.75, .04, .82, z + .10), (1.12, .03, 1.15, z), (1.75, .06, 2.35, 6.9), (2.05, .02, 2.52, 7.0), (2.35, 0., 2.34, 6.95), (2.65, -.02, 2.58, 7.05), (3.3, -.05, 2.30, 6.95), (4.25, -.04, .92, z - .15), (4.75, .03, .86, z + .22), (5.2, -.03, .90, z - .25), (5.6, -.04, .82, z - .05), (5.97, -.03, 1.15, z), (6.55, -.05, 2.30, 6.9), (6.85, 0., 2.55, 7.0), (7.2, 0., 2.36, 6.95), (8.2, .05, 2.25, 6.95), (9.35, .02, .95, z)),
                look=k((.25, -58, 0, 0), (.75, -62, 1, 2), (1.12, -56, 1, 2), (1.75, 2, 0, 3), (2.05, 20, 0, 0), (2.35, 5, 0, 0), (2.65, 22, 0, 0), (3.3, 0, -4, 0), (4.25, -56, -1, 0), (4.75, -58, 1, 3), (5.2, -58, -1, -3), (5.6, -62, -1, -2), (5.97, -56, -1, -2), (6.55, 0, 0, -2), (6.85, 20, 0, 0), (7.2, 6, 0, 0), (8.2, -4, 5, 0), (9.35, -55, 1, 0)),
                jaw=k((.02, 14), (.30, 16), (.75, 6), (1.6, 7), (1.95, 9), (2.10, 23), (2.32, 7), (2.55, 9), (2.70, 24), (2.92, 5), (3.12, 13), (3.32, 4), (4.3, 4), (4.7, 9), (5.0, 5), (5.28, 14), (5.60, 7), (6.5, 7), (6.72, 9), (6.88, 25), (7.12, 6), (7.35, 15), (7.6, 4), (7.8, 11), (8.0, 3), (9.4, 4), soft=.018), throat=k((2.8, 0), (3.2, .9), (3.6, 0), (7.2, 0), (7.6, .9), (8.0, 0)),
                lids=k((.1, .25), (1.0, .25), (1.7, .05), (2.9, .1), (3.1, 1), (3.22, 1), (3.5, .1), (5.0, .3), (6.0, .1), (7.4, .1), (7.55, 1), (7.68, 1), (8.0, .1), soft=.02), sway=1.3 * wander(u, P, 15, (1, 2)), fan_l=np.stack([2 + 1.6 * b, 1.15 + 0 * u], 1), fan_r=np.stack([2 + 1.6 * b, 1.15 + 0 * u], 1), wind=.6)


S.STATES.update(bed_rest=(bed_rest, REST), bed_sleep=(bed_sleep, SLEEP), drink=(drink, DRINK), drink_low=(drink_low, DRINK), eat_trough=(eat_trough, EAT))
sys.modules['onlegs'].LYING.update(('bed_rest', 'bed_sleep'))

def up(f, end):
    """She gets up: head and tail unroll, one hand after the other is set wide again, breast first, then the hips. f: how much quicker everything goes."""
    t = lambda *K: [(k[0] * f, *k[1:]) for k in K]; e = end / f
    return dict(high=t((0, 'A'), (1.5, 'A'), (2.5, 2.50), (3.75, 3.12), (4.3, 3.15), (e - .1, 'B')), pitch=t((0, 'A'), (1.5, 'A'), (2.4, -1.), (3.3, 5.), (4.2, -.6), (e - .1, 'B')), roll=t((0, 'A'), (1.6, 'A'), (2.6, -2.), (3.6, 1.6), (e - .1, 'B')), side=t((0, 'A'), (2.0, 'A'), (2.8, .14), (3.7, -.12), (e - .1, 'B')), ahead=t((0, 'A'), (1.8, 'A'), (2.7, .86), (3.9, .60), (e - .1, 'B')), curl=t((0, 'A'), (.4, 'A'), (2.8, 'B')),
                neck=t((0, 'A'), (.2, 'A'), (2.4, N_['stand']), (4.3, 'B')), bend=t((0, 'A'), (.2, 'A'), (2.4, [0.] * 12), (e, 'B')), mouth=t((0, 'A'), (.15, 'A'), (1.1, 4.2, 3.3, 6.7), (2.1, 1.6, 3.0, 7.9), (3.1, .4, 2.9, 8.1), (4.4, 'B')), look=t((0, 'A'), (.15, 'A'), (1.1, 4, 54, -2), (2.1, 2, 16, 0), (3.1, -8, 2, 0), (4.4, 'B')), jaw=t((0, 'A'), (1.6, 3), (2.3, 8), (3.2, 3), (4.4, 'B')), throat=t((0, 'A'), (1.4, 0), (e, 'B')), lids=t((0, 'A'), (.5, .05), (e, 'B')), breath=t((0, 'A'), (1.6, 1.8), (2.9, .2), (4.3, 'B')),
                tail=t((0, 'A'), (2.0, 'A'), (3.4, S.TAILS['down']), (e - .1, 'B')), sway=t((0, 'A'), (.3, 'A'), (2.9, .8), (e - .1, 'B')), fling=t((0, 'A'), (.3, 'A'), (2.7, 'B')), hand_r=[(.55 * f, 1.2 * f, 'B', .40)], hand_l=[(1.6 * f, 2.35 * f, 'B', .50)], foot_l=[(.15 * f, 2.85 * f, 1.95, -1.48, 0.), (3.04 * f, 3.76 * f, 'B', 0.56)], elbow_l=t((0, 'A'), (1.9, 'A'), (3.6, 'B')), elbow_r=t((0, 'A'), (1.9, 'A'), (3.6, 'B')), fan_r=t((0, 'A'), (.3, 'A'), (1.2, -4, .9), (2.9, 7, 1.25), (4.4, 'B')), fan_l=t((0, 'A'), (.6, -10, .75), (1.7, -4, .9), (2.8, 7, 1.25), (4.3, 'B')))


bows = lambda end: dict(high=[(0, 'A'), (.4, 3.1), (end, 'B')], mouth=[(0, 'A'), (.5, .15, 2.7, 7.9), (end, 'B')], look=[(0, 'A'), (.5, -26, 0, 0), (end - .1, 'B')])      # head and breast go down to the trough
rises_ = lambda end: dict(high=[(0, 'A'), (1.4, 3.1), (end, 'B')], mouth=[(0, 'A'), (.35, 'A'), (1.4, .1, 2.6, 7.6), (end, 'B')], look=[(0, 'A'), (.3, 'A'), (1.4, -22, 0, 0), (end, 'B')], jaw=[(0, 'A'), (.8, 7), (1.1, 3), (1.4, 9), (1.7, 3), (end, 'B')])
S.LINKS.update(
    # she looks where she will lie, hips first, the breast after them; then the tail comes round her along the ground, one hand after the other is drawn in, and the neck follows
    bed_down=('stand', 'bed_rest', 7.5, dict(high=[(0, 'A'), (.45, 3.10), (1.35, 2.80), (2.10, 2.42), (2.50, 2.53), (3.1, 2.44), (3.7, 2.51), (4.6, 2.44), (5.9, 2.49), (6.9, 'B')], pitch=[(0, 'A'), (.45, .5), (1.25, 5.5), (2.12, -2.6), (2.55, -.9), (3.4, 'B')], roll=[(0, 'A'), (.6, -1.8), (1.4, 2.6), (2.15, .6), (3.1, -1.4), (4.2, 2.8), (5.3, .9), (6.4, 'B')], side=[(0, 'A'), (.6, -.14), (1.4, .16), (2.4, 'B')], ahead=[(0, 'A'), (1.2, .28), (2.12, .70), (2.9, 'B')], curl=[(0, 'A'), (1.6, 'A'), (4.4, 'B')],
        neck=[(0, 'A'), (.9, N_['watch']), (2.2, N_['stand']), (3.2, N_['stand']), (5.3, 'B')], bend=[(0, 'A'), (2.6, 'A'), (5.2, 'B')], mouth=[(0, 'A'), (.75, 1.6, 2.1, 7.9), (1.5, 2.0, 2.4, 7.7), (2.3, 1.2, 2.7, 8.2), (3.3, 2.0, 3.0, 7.8), (4.3, 4.1, 3.1, 6.6), (5.5, 'B')], look=[(0, 'A'), (.75, -34, 16, 4), (1.45, -22, 20, 3), (2.2, 2, 6, 0), (3.3, 2, 16, 0), (4.3, 0, 52, -2), (5.5, 'B')], jaw=[(0, 'A'), (2.0, 3), (2.5, 9), (3.4, 2), (7.5, 'B')], throat=[(0, 'A'), (2.0, 0), (2.45, .4), (3.4, .05), (7.5, 'B')], lids=[(0, 'A'), (.6, .1), (2.1, .1), (2.35, .75), (2.9, .5), (3.4, .1), (7.5, 'B')], breath=[(0, 'A'), (1.5, 1.6), (2.2, -.3), (3.0, .2), (7.5, 'B')],
        tail=[(0, 'A'), (1.2, S.TAILS['down']), (2.4, 'B')], sway=[(0, 'A'), (1.0, .6), (2.0, 0), (5.2, 'B')], fling=[(0, 'A'), (1.9, 'A'), (4.7, 'B')], hand_r=[(2.9, 3.6, 'B', .30)], hand_l=[(4.35, 5.25, 'B', .85)], foot_l=[(0.74, 1.46, 1.95, -1.48, 0.56), (2.66, 7.3, 'B', 0.)], elbow_l=[(0, 'A'), (.5, 'A'), (2.2, 'B')], elbow_r=[(0, 'A'), (.5, 'A'), (2.2, 'B')], fan_l=[(0, 'A'), (.5, 'A'), (1.5, 6, 1.25), (2.8, 0, 1.2), (4.4, -3, 1.), (5.8, 'B')], fan_r=[(0, 'A'), (.6, 'A'), (1.6, 6, 1.25), (2.9, 0, 1.2), (5.0, 'B')])),
    # a long breath, the lids get heavy, the head sinks, catches itself once and is laid down beside her hand
    bed_drop=('bed_rest', 'bed_sleep', 5.5, dict(high=[(0, 'A'), (.7, 2.52), (1.7, 2.44), (2.2, 2.46), (3.3, 2.40), (5.5, 'B')], roll=[(0, 'A'), (1.6, 'A'), (2.5, 3.), (3.4, .8), (5.5, 'B')], neck=[(0, 'A'), (.7, 'A'), (3.2, 'B')], mouth=[(0, 'A'), (.5, 'A'), (1.35, 5.3, 2.25, 4.85), (1.7, 5.28, 2.36, 4.85), (3.0, 5.05, .36, 4.66), (3.6, 'B')], look=[(0, 'A'), (.5, 'A'), (1.25, -8, 96, 0), (1.6, -2, 95, 1), (2.9, -6, 109, 6), (3.5, 'B')], lids=[(0, 'A'), (.6, .55), (1.2, .92), (1.55, .45), (2.3, .7), (3.6, 1), (5.5, 'B')], breath=[(0, 'A'), (.7, 2.2), (2.2, -.2), (5.5, 'B')], throat=[(0, 'A'), (.7, .1), (1.7, .55), (2.6, .1), (5.5, 'B')], jaw=[(0, 'A'), (1.3, 6), (2.6, 3), (5.5, 'B')])),
    # one eye first, then the head comes up, the jaws open wide in a yawn, and the glow comes with it
    bed_wake=('bed_sleep', 'bed_rest', 4.4, dict(high=[(0, 'A'), (.35, 2.41), (1.1, 2.50), (1.9, 2.53), (2.8, 2.45), (4.4, 'B')], roll=[(0, 'A'), (.3, 'A'), (1.0, -.4), (2.2, 2.2), (4.4, 'B')], neck=[(0, 'A'), (.4, 'A'), (2.0, 'B')], mouth=[(0, 'A'), (.45, 'A'), (1.3, 5.2, 1.8, 4.75), (2.0, 5.2, 3.35, 4.8), (2.6, 5.2, 3.3, 4.8), (3.4, 'B')], look=[(0, 'A'), (.45, 'A'), (1.3, 2, 100, 3), (1.9, 20, 88, 0), (2.5, 14, 84, 0), (3.4, 'B')], lids=[(0, 'A'), (.25, 'A'), (.55, .55), (.9, .7), (1.3, .2), (1.85, .85), (2.4, .8), (2.75, .05), (3.6, 'B')], jaw=[(0, 'A'), (1.2, 3), (1.85, 34), (2.3, 36), (2.7, 4), (3.6, 'B')], throat=[(0, 'A'), (.5, .1), (1.5, .2), (2.1, .8), (2.8, .1), (4.4, 'B')], breath=[(0, 'A'), (1.9, 2.2), (2.8, .1), (4.4, 'B')], tongue=[(0, 0.), (4.4, 0.)])),
    bed_up=('bed_rest', 'stand', 5.4, up(1., 5.4)), bed_up_quick=('bed_rest', 'stand', 3.4, up(.63, 3.4)),
    drink_in=('stand', 'drink', 2.6, bows(2.6)), drink_out=('drink', 'stand', 2.8, rises_(2.8)), eat_trough_in=('stand', 'eat_trough', 2.6, bows(2.6)), eat_trough_out=('eat_trough', 'stand', 2.8, rises_(2.8)), drink_low_in=('stand', 'drink_low', 2.8, bows(2.8)), drink_low_out=('drink_low', 'stand', 3., rises_(3.)))

# ---- how her neck goes from one shape into another (neckway.py). A row: second, and where the mouth and the look are then: neck, bend, mouth, look
HOME = UPRIGHT, ROUND, (5.2, 3.1, 4.9), (1, 82, 0)                                          # over the end of her tail
AHEAD, SIDE, TAIL_ = (UPRIGHT, ROUND, (4.3, 3.45, 6.1), (6, 42, -3)), (UPRIGHT, ROUND, (5.6, 3.2, 4.0), (3, 106, 2)), (UPRIGHT, ROUND, (5.45, 2.35, 4.4), (-24, 97, 5))
LOOKS = (0., HOME), (1.3, HOME), (2.3, AHEAD), (4.4, AHEAD), (6.1, SIDE), (7.4, SIDE), (8.4, TAIL_), (10.0, TAIL_), (11.2, HOME)
none = [0.] * 12
HOOK = list(np.linspace(-24, 34, 12))                                                    # the root of the neck still points ahead and the head is round already: how it folds up, and how it unrolls when the root goes first
WAYS = dict(
    # she looks at the bed; the breast sinks and the head stays up behind it; then she lifts it, reaches out to her left with the neck long, and folds it joint by joint until the head arrives over the wing
    bed_down=('head', .09, -.04, .9, [(0., 'A'), (.75, (N_['watch'], none, (1.6, 2.1, 7.9), (-34, 18, 4))), (1.5, (N_['watch'], none, (1.9, 2.3, 7.7), (-26, 24, 3))), (2.35, (N_['stand'], none, (.7, 3.1, 8.1), (4, 4, 0))), (3.1, (N_['stand'], none, (.9, 3.0, 8.1), (-2, 14, 0))), (4.0, (N_['stand'], HOOK, (3.0, 3.8, 7.5), (4, 62, -4))), (4.9, (UPRIGHT, HOOK, (4.9, 3.55, 6.1), (-2, 88, -3))), (5.9, 'B')]),
    # two nods, then down: the throat touches first, then the jaw, and the neck behind it lets go, one part after the other
    bed_drop=('head', .08, 0., .8, [(0., 'A'), (.35, 'A'), (1.15, (UPRIGHT, ROUND, (5.25, 2.45, 4.85), (-12, 92, 1))), (1.55, (UPRIGHT, ROUND, (5.25, 2.75, 4.85), (-1, 90, 0))), (2.45, (HALF, BOW, (5.55, 1.75, 5.35), (-9, 92, 3))), (3.25, (HALF, BOW, (5.2, .65, 4.95), (6, 102, 4))), (3.75, (HALF, BOW, (5.05, .30, 4.7), (7, 108, 6))), (4.5, 'B')]),
    # the root heaves first, the head hangs behind it and swings up last, a little too far: there she yawns
    bed_wake=('root', .06, .60, .95, [(0., 'A'), (.35, 'A'), (1.1, (HALF, BOW, (5.4, 1.5, 4.1), (-20, 104, 5))), (1.9, (UPRIGHT, ROUND, (5.25, 3.4, 4.5), (14, 92, 1))), (2.6, (UPRIGHT, ROUND, (5.15, 3.4, 4.75), (12, 85, 0))), (3.4, 'B')]))
def rising(f): return ('root', .09 * f, 1.0 * f, 1. / f ** .5, [(t * f if isinstance(k, tuple) else t * f, k) for t, k in [(0., 'A'), (.1, 'A'), (1.0, (UPRIGHT, HOOK, (4.4, 2.8, 6.4), (-16, 74, 5))), (1.9, (N_['stand'], HOOK, (2.0, 2.6, 7.6), (-14, 40, 5))), (2.8, (N_['stand'], none, (-.4, 3.3, 8.0), (2, -5, -1))), (3.8, 'B')]])
WAYS.update(bed_up=rising(1.), bed_up_quick=rising(.63))


def looks():
    r = N.root_of('bed_rest'); return N.loop('bed_rest', [(t, N.shape(r, *k)) for t, k in LOOKS], N.lags(.075, 'head', -.06), lambda t: breaths(t, REST, 4, skew=.12), 1.)


LAID = dict(bed_drop=lambda X, root, T, a, b: N.lies(X, root, np.where((T < 5.5)[:, None], b[int(np.argmin(np.abs(T - 5.5)))], b), S.sm((T - 3.2) / .95)), bed_wake=lambda X, root, T, a, b: N.lies(X, root, a[int(np.argmin(np.abs(T)))] * np.ones((len(T), 1)), S.sm(T / .1) * (1 - S.sm((T - .5) / .75))))       # while the head is on the ground


def way(name):
    first, each, head, soft, K = WAYS[name]; A_, B_ = S.LINKS[name][:2]

    def go(T, end, root, V, NA, NY, look):
        if 'bed_rest' not in N.LOOPS: looks()
        here = np.c_[NA, NY, look]; side = lambda k, t: N.of_loop(k, t) if k in N.LOOPS else here; at = lambda t: root[int(np.argmin(np.abs(T - t)))]
        a, b = side(A_, T), side(B_, T - end); X = N.goes(T, end, a, b, [(t, k if isinstance(k, str) else N.shape(at(t), *k)) for t, k in K], N.lags(each, first, head), soft); return N.told(LAID[name](X, root, T, a, b) if name in LAID else X, root)
    return go


def rests_(T, end, root, V, NA, NY, look): 'bed_rest' in N.LOOPS or looks(); return N.told(N.of_loop('bed_rest', T), root)


def swallows(name, times, size, over=1.1):
    """Drinking and eating: the draught runs down the neck as a wave, and what the head does out of the water starts in the root."""
    P = S.STATES[name][1]

    def go(T, end, root, V, NA, NY, look):
        t = T % P; own = S.sm(t / .5) * S.sm((P - t) / .5); hold = 1 - S.sm((V['mouth'][:, 1] - V['mouth'][:, 1].min() - .1) / over); return N.whips(NA, NY, look, root, .035, hold, N.wave(T, P, times, .07, size), own)
    return go


def bowed(first, each=.05):
    """Down to the trough: the head first and the neck after it. Up again: the root first."""
    def go(T, end, root, V, NA, NY, look): own = S.sm(T / .5) * S.sm((end - T) / .7); return N.whips(NA, NY, look, root, each, 0 * T, 0., own, first)
    return go


S.OWN.update({n: way(n) for n in WAYS}, bed_rest=rests_, drink=swallows('drink', (.9, 1.9, 4.2, 6.9, 7.8), 5., 3.2), drink_low=swallows('drink_low', (.9, 1.9, 4.2, 6.9, 7.8), 5., 3.2), eat_trough=swallows('eat_trough', (3.1, 7.5), 6.5), **{f'{n}_{w}': bowed(f) for n in ('drink', 'drink_low', 'eat_trough') for w, f in (('in', 'head'), ('out', 'root'))})

CLIPS = 'bed_down', 'bed_rest', 'bed_drop', 'bed_sleep', 'bed_wake', 'bed_up', 'bed_up_quick', 'drink_in', 'drink', 'drink_out', 'drink_low_in', 'drink_low', 'drink_low_out', 'eat_trough_in', 'eat_trough', 'eat_trough_out'
S.MOMENTS.update(bed_down=dict(breastSinks=[2.12], rightHandStrikes=[3.6], leftHandStrikes=[5.25]), bed_up=dict(rightHandStrikes=[1.2], leftHandStrikes=[2.35], heavesUp=[2.6]), bed_up_quick=dict(rightHandStrikes=[.76], leftHandStrikes=[1.48], heavesUp=[1.64]), bed_wake=dict(yawns=[[1.6, 2.6]]), bed_drop=dict(breathesOut=[.9], headTouches=[3.85]), bed_rest=dict(breathesOut=[1.8, 5.0, 8.3, 11.5]), bed_sleep=dict(breathesOut=[3.2, 9.2], twitches=[8.0]),
                 drink=dict(drinks=[[.2, 2.7], [6.4, 8.3]], swallows=[4.15, 8.7]), drink_low=dict(drinks=[[.2, 2.7], [6.4, 8.3]], swallows=[4.15, 8.7]), eat_trough=dict(bites=[.75, 5.6], swallows=[3.2, 7.6]))
GLOWS = 'bed_down', 'bed_rest', 'bed_drop', 'bed_sleep', 'bed_wake', 'bed_up', 'bed_up_quick'


def glow(n):
    """How bright the fire in her throat glows, 0 to 1, a row for every fifth of a second: it breathes with her."""
    if n in S.STATES: T = np.arange(0, S.STATES[n][1] + .001, .2); v = np.asarray(S.STATES[n][0](T)['throat'], float)
    else: T_, V, *_ = S.plan(n, 1., .5); T = np.arange(0, S.LINKS[n][2] + .001, .2); v = np.interp(T, T_, V['throat'][:, 0])
    return np.round(np.c_[T, np.clip(v, 0, 1)], 2).tolist()


def write(W, models):
    import json, clips
    clips.SETS['care'] = CLIPS; S.LINKS_OF.update({n: S.LINKS[n][:2] for n in CLIPS if n in S.LINKS}); clips.BLEND = {**clips.BLEND, **{n: .4 for n in CLIPS}}; t = clips.write(W, f'{models}/dragon-care-', 'care')
    T = dict(comment='Made by art/dragon/at_home.py, in the shape of dragon-flight.json. glow: second, how bright her throat glows (0 to 1). trough: metres ahead of root where its middle is, its long side pointing at her.', files={'models/dragon-care-clips.glb': list(CLIPS)}, trough=TROUGH, water=LOW, **{k: t[k] for k in ('states', 'links', 'moments')}, glow={n: glow(n) for n in GLOWS}); clips.tell(T, f'{models}/dragon-care.json')


if __name__ == '__main__': write(sys.argv[1], sys.argv[3]) if sys.argv[2:3] == ['write'] else S.make(sys.argv[1], sys.argv[2:])
