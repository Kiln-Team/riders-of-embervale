# SPDX-License-Identifier: MIT
"""Chained: chained.py <folder of the clips> [name ...] makes them (it wants stand.npz and hover.npz there), by the means of standing.py and trapped.py.
Two iron chains have torn her out of the sky. She lies on her left side, the left wing spread under her, the right one drawn down over her back by the chain across it, and heaves: slow, with everything she weighs, and the iron holds.
Metres of her model, a metre of the game is 1.33 of them. `root` stays where it is; she comes to lie with her head towards whoever shot her.
chained.py <folder> strip <clip> <view> <out.jpg> <columns> <second,second,...>; film <clip+clip...> <view> <out.mp4>; export <to>: <to>chain-clips.glb"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
import blows as B_
import stalk as K_
from standing import A, HZ, FPS, TAILS, LINKS, STATES, MOMENTS, sm, wander, breaths, cyc
N_ = S.N_; G_ = .75
K_.CROWD = [(-3.4, 11.8), (3.6, 12.6), (-9.5, 3.)]; K_.scene.__defaults__ = (K_.CROWD, 0.)
K_.HERE.update(top=((.1, 30., 2.), (0, 0, 1.5), 50.), right=((-20., 3.4, 6.), (0, 1.6, 2.), 60.), left=((20., 3.4, 6.), (0, 1.6, 2.), 60.), face=((2.6, 2.3, 21.), (0, 1.5, 2.), 56.), behind=((-9., 6., -17.), (0, 1.4, 1.), 56.))

N_['bound'] = [4, -3, -8, -9, -6, -3, -1, 0, 0, 0, -1, -2]                               # out of the breast that lies low, down to the ground and along it
N_['strains'] = [6, 18, 26, 26, 18, 8, -2, -10, -14, -14, -12, -10]                           # what of it the chain across it lets up
TAILS['bound'] = [-20, -34, -37, -28, -12, 0, 5, 6, 4, 2, 0, 0, 0, 0, 0, 0]


def pull(t, at, builds=.50, holds=.20, falls=.48):
    """One heave: it builds slowly, stands trembling where the iron ends it (that is `at`), and is slammed back. 0 to 1."""
    g = np.clip((t - at + builds) / builds, 0, 1); return np.where(t < at + holds, g ** 1.6 * (3 - 2 * g ** 1.6) * g ** .3, 1 - np.clip((t - at - holds) / falls, 0, 1) ** 1.8)


HEAVES = (.9, 2.2)
def bound(u, P=3.0):
    """She lies on her side and heaves twice: first the neck and the shoulder, then the hips and the wing. Each time everything stops at once where the chains go tight."""
    v = np.mod(u, P); a, b = pull(v, HEAVES[0]), pull(v, HEAVES[1], .46, .20, .46); h = a + b; o = 0 * u; br = breaths(u, P, 2, skew=.1) * (1 - .8 * h); t_ = (a > .93) | (b > .93); w = lambda s, k=(5, 8, 11): wander(u, P, s, k); q = h * w(3); sags = cyc(u, P, (.95, 0), (1.62, 1), (2.05, 0))          # as it falls back the neck comes down late and heavy: so much it is held up, or it goes through the ground
    return dict(sunk=1.0, high=2.19 + .05 * br + .30 * a + .20 * b + .012 * q, roll=-62 + 1.2 * br + 13 * a + 8 * b + .5 * q, pitch=-8. + .5 * br + 7 * a - 1.5 * b, yaw=2 * a - 3 * b, side=.3 + .10 * a - .12 * b, ahead=.55 + .10 * a - .10 * b, curl=5 + 5 * a - 7 * b, hunch=3 * h,
                neck=A(N_['bound']) + np.outer(a + .45 * b, A(N_['strains']) - N_['bound']) + np.outer(sags, [2, 7, 9, 7, 3, 0, -3, -5, -6, -5, -4, -3]), mouth=np.stack([.6 - .7 * a + .5 * b, .62 + .03 * br + 1.45 * a + .70 * b + .45 * sags, 8.7 - .75 * a - .30 * b], 1), look=np.stack([-4 + 14 * a + 7 * b + .8 * q, -4 - 10 * a + 9 * b, -58 + 34 * a + 18 * b + 1.2 * q], 1),
                jaw=9 + 3 * br + 26 * a + 15 * b, throat=.2 + .5 * h, lids=.25 * (1 - h), breath=1.6 * br - 1.2 * h, tail=TAILS['bound'], sway=1.2 + 2.2 * a - 3.0 * b,
                on_l=0., on_r=0., tuck=.70 - .08 * h, raise_l=38 - 11 * a - 7 * b, back_l=16 - 6 * a, raise_r=-82 + 22 * a + 34 * b + 1.5 * q, back_r=10 + 8 * a - 4 * b, twist=.05, splay=3., wind=.3,
                foot_l=np.stack([-2.3 - .2 * b, -2.3 - .25 * b, .05 + o], 1), foot_r=np.stack([-2.5 - .45 * b, -.9 - .5 * b + .3 * a, 1.0 + .30 * a - .35 * b], 1))


STATES['chained_lies'] = (bound, 3.0); MOMENTS['chained_lies'] = dict(heaves=list(HEAVES)); S.PRE['chained_lies'] = 2
MINE = ('chained_lies',)


def export(W, to): S.clips.SETS['chain'] = MINE; return S.clips.write(W, to, 'chain')


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if a[:1] == ['strip']: K_.strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: K_.film(W, *a[1:])
    elif a[:1] == ['check']: [(print(n), B_.checks(W, n)) for n in a[1:]]
    elif a[:1] == ['export']: export(W, a[1])
    else: S.make(W, a or MINE)
