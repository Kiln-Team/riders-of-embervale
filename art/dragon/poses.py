# SPDX-License-Identifier: MIT
"""Poses, written as angles in the world and places for feet and wrists."""
import numpy as np
from rig import A, nose_up, to_left, lean_left, turn, reach, unit, mirror, curve
from shape import NECK, TAIL, SPINE

at = lambda r, M, n, p=None: (M[r.i(n)] @ np.r_[r.at(n) if p is None else p, 1])[:3]


def line(names, rest, want, before=0., sign=1):
    """Turns that give a row of joints the wanted angles in the world."""
    out, was = {}, before
    for n, a, b in zip(names, rest, want): d = (b - a) - was; out[n] = nose_up(sign * d); was += d
    return out, was


def build(r, q, pitch=0., pelvis=(0, 0, 0), neck=None, head=None, tail=None, jaw=None, feet=None, wrists=None, elbow=(.45, .25, -1), wing=None, fold=None, yaw=None, tail_yaw=None, legs=None, spread=None, toe=0.):
    t = {'pelvis': nose_up(pitch)}; aims = {}
    if neck is not None:
        n, was = line(NECK, q['neck_up'], neck, pitch); t.update(n); t['head'] = nose_up((neck[-1] if head is None else head) - q['pitch'] - was)
        if yaw is not None: t.update({k: to_left(y) @ t[k] for k, y in zip(NECK, np.broadcast_to(yaw, 12))})
    if tail is not None:
        n, _ = line(TAIL, q['tail_up'], tail, -pitch, -1); t.update(n)
        if tail_yaw is not None: t.update({k: to_left(y) @ t[k] for k, y in zip(TAIL, np.broadcast_to(tail_yaw, 16))})
    if jaw is not None: t['jaw'] = nose_up(q['jaw'] - jaw)
    M = r.pose(t, move=pelvis)
    for side in ('L', 'R'):
        X = A((1 if side == 'L' else -1, 1, 1.))
        if feet is not None:
            a, b, c = q['leg']; f = A(feet if np.ndim(feet) == 1 else feet[side == 'R'], float) * X; ball = f + r.tip[r.i('hind_foot_' + side)]; ank = ball + (r.at('hind_foot_' + side) - r.tip[r.i('hind_foot_' + side)]); u, v, _ = reach(at(r, M, 'thigh_' + side), ank, a, b, A((.25, .1, 1.)) * X); aims.update({'thigh_' + side: u, 'lower_leg_' + side: v, 'hind_foot_' + side: ball - ank})
            for k in range(4):
                for j in (1, 2, 3): aims[f'toe{k+1}_{j}_{side}'] = r.dir(f'toe{k+1}_{j}_{side}')
        if legs is not None:
            for n, d in legs.items(): aims[n + '_' + side] = A(d, float) * X
        if wrists is not None: w = A(wrists if np.ndim(wrists) == 1 else wrists[side == 'R'], float) * X; u, v, _ = reach(at(r, M, 'wing_arm_' + side), w, *q['arm'], A(elbow, float) * X); aims.update({'wing_arm_' + side: u, 'wing_forearm_' + side: v})
        if wing is not None: aims.update({n + '_' + side: A(d, float) * X for n, d in wing.items()})
        if fold is not None:
            for k in range(4):
                for j in range(4): aims[f'wing_finger{k+1}_{j+1}_{side}'] = unit(A(fold[j], float) + A((.02 * (1 - k), .055 * (1.5 - k), .02 * k))) * X
            aims['wing_hand_' + side] = A((.30, .55, .30)) * X
        if spread is not None:
            for k in range(4):
                for j in range(4): n = f'wing_finger{k+1}_{j+1}_{side}'; aims[n] = turn((0, 0, 1), spread[j] * X[0]) @ r.dir(n)
    return r.pose(t, aims, move=pelvis)


FOLD = [(.07, .86, -.50), (.02, .50, -.87), (.0, .14, -.99), (-.04, -.14, -.98)]
S_NECK = [30, 48, 62, 70, 72, 68, 58, 44, 28, 12, -2, -10]
def stand(r, q): sh = r.at("wing_arm_L"); return build(r, q, 5, pelvis=(0, .34, 0), neck=S_NECK if q['neck'] > 4.5 else [22, 34, 44, 48, 48, 42, 32, 20, 8, -4, -12, -18], head=-14, tail=[-20, -19, -17, -14, -10, -6, -2, 2, 5, 7, 8, 8, 6, 4, 2, 0], jaw=3, feet=((0, 0, .42), (0, 0, -.12)), wrists=((sh[0] + .68, .20, sh[2] + .75), (sh[0] + .68, .20, sh[2] + .15)), fold=FOLD)
def bow(r, q): sh = r.at('wing_arm_L'); n = q['neck'] / 4.9; return build(r, q, -9, pelvis=(0, .22, 0), neck=A([4, -2, -14, -28, -38, -42, -38, -28, -14, 0, 8, 10]) * min(1.05, (1.2 / n) if n > 1 else 1), head=2, tail=[-14, -12, -9, -5, -1, 3, 6, 8, 9, 8, 6, 3, 0, -3, -4, -4], jaw=11, feet=(0, 0, .30), wrists=(sh[0] + .80, .20, sh[2] + .80), fold=FOLD)
def fly(r, q): return build(r, q, 3, neck=A(q['neck_up']) * .5 + 2, head=-4, tail=[-4] * 16, jaw=4, legs=dict(thigh=(.30, -.50, -.40), lower_leg=(.02, -.22, -1), hind_foot=(.02, -.10, -1), **{f'toe{k}_{j}': (.02 * (k - 2), -.30 - .1 * j, -1) for k in (1, 2, 3) for j in (1, 2, 3)}, **{f'toe4_{j}': (0, -.6, -1) for j in (1, 2, 3)}), wing=dict(wing_arm=(.88, .26, -.36), wing_forearm=(.93, .10, .32), wing_hand=(.95, 0, .05)), spread=(4, 1, 7, 14))
