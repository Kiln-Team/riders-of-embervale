# SPDX-License-Identifier: MIT
"""Rough skins of the wings for shaping: a fan from the wrist between two lines, hanging when there is more skin than room."""
import numpy as np
from rig import A, unit, curve


def lines(c, q, M, side):
    r = c.rig; X = A((1 if side == 'L' else -1, 1, 1.)); mv = lambda n, p: (M[r.i(n)] @ np.r_[p, 1])[:3]; T = A(q['trunk'], float); out = []
    for k in range(4): out.append(curve([mv('wing_hand_' + side, r.at('wing_hand_' + side))] + [mv(f'wing_finger{k+1}_{j}_{side}', r.at(f'wing_finger{k+1}_{j}_{side}')) for j in (1, 2, 3, 4)] + [mv(f'wing_finger{k+1}_4_{side}', r.tip[r.i(f'wing_finger{k+1}_4_{side}')])], 30))
    fl = [mv(n, A((np.interp(z, T[:, 0], T[:, 3]) * .93, np.interp(z, T[:, 0], T[:, 1]) * .60 + np.interp(z, T[:, 0], T[:, 2]) * .40, z)) * X) for n, z in (('spine_003', .35), ('spine_002', -.45), ('spine_001', -1.2), ('pelvis', -1.95))]
    arm = curve(np.vstack([mv('wing_hand_' + side, r.at('wing_hand_' + side)), mv('wing_forearm_' + side, r.at('wing_forearm_' + side)), mv('wing_arm_' + side, r.at('wing_arm_' + side)) * .4 + fl[0] * .6, fl[1], fl[2], fl[3]]), 30)
    lead = curve(np.vstack([mv('wing_hand_' + side, r.at('wing_hand_' + side)), mv('wing_forearm_' + side, r.at('wing_forearm_' + side)), mv('wing_arm_' + side, r.at('wing_arm_' + side) + (0, .05, .1))]), 30); neck = curve(np.vstack([mv('wing_hand_' + side, r.at('wing_hand_' + side) + (.05 * X[0], 0, .06)), mv('spine_005', A((np.interp(1.9, T[:, 0], T[:, 3]) * .8, np.interp(1.9, T[:, 0], T[:, 1]) - .45, 1.95)) * X)]), 30)
    return out, arm, lead, neck


def rough(c, q, M):
    P, F = [], []; R = np.tile(np.eye(4), (len(c.rig.names), 1, 1))
    for side in 'LR':
        now, rest = lines(c, q, M, side), lines(c, q, R, side)
        def fan(a, b, a0, b0, sc, end=1.):
            u, v = np.linspace(.02, 1, 26), np.linspace(0, 1, 13); e = 1 - sc * (4 * v * (1 - v)) ** .8; g = np.zeros((26, 13, 3)); w = np.linalg.norm(a0 - b0, axis=1)
            for j in range(13): t = u * e[j] * 29; ia = lambda C: np.stack([np.interp(t, np.arange(30), C[:, k]) for k in range(3)], 1); pa, pb = ia(a), ia(b); g[:, j] = pa * (1 - v[j]) + pb * v[j]; wr = np.interp(t, np.arange(30), w); wn = np.linalg.norm(pa - pb, axis=1); g[:, j, 1] -= np.minimum(.45, .33 * np.sqrt(np.maximum(0, wr ** 2 - wn ** 2))) * 4 * v[j] * (1 - v[j]) + .035 * wn * 4 * v[j] * (1 - v[j]) * u
            o = sum(len(p) for p in P); P.append(g.reshape(-1, 3)); F.append(A([(o + i * 13 + j, o + i * 13 + j + 1, o + i * 13 + j + 14) for i in range(25) for j in range(12)] + [(o + i * 13 + j, o + i * 13 + j + 14, o + i * 13 + j + 13) for i in range(25) for j in range(12)]))
        for k in range(3): fan(now[0][k], now[0][k + 1], rest[0][k], rest[0][k + 1], q['scallop'])
        fan(now[0][3], now[1], rest[0][3], rest[1], q['scallop'] * .8)
        near = np.interp(np.linalg.norm(now[3][0] - now[3][-1]) / np.linalg.norm(rest[3][0] - rest[3][-1]), (.72, 1.), (.08, 1)); fan(now[2], now[2] + (now[3] - now[2]) * near, rest[2], rest[3], .10)                      # the skin before the arm is elastic: folded, it lies close to it
    return np.vstack(P), np.vstack(F)


def vane(c, q, M, nu=22, nv=8):
    """The rudder of skin at the end of the tail: flat, wider than long, three spines a side."""
    r = c.rig; T = A([r.at(f'tail_{i:03d}') for i in range(1, 17)] + [r.tip[r.i('tail_016')]]); at = lambda t: A([np.interp(t * 16, np.arange(17), T[:, k]) for k in range(3)]); P, F = [], []; names = [f'tail_{i:03d}' for i in range(1, 17)]
    for x in (1, -1):
        o = sum(len(p) for p in P); g = []
        for i in range(nu):
            s = i / (nu - 1); w = q['vane'] * .62 * np.interp(s, (0, .12, .40, .66, .86, 1), (0, .30, .92, 1, .62, .10)) * (1 - .16 * abs(np.sin(s * np.pi * 3.0)) ** 2)
            for j in range(nv): v = j / (nv - 1); g.append(at(.80 + .20 * s - .02 * v) + (x * w * v, -.05 * v * v, -.30 * v * s))
        P.append(A(g)); F.append(A([(o + i * nv + j, o + i * nv + j + 1, o + i * nv + j + nv + 1) for i in range(nu - 1) for j in range(nv - 1)] + [(o + i * nv + j, o + i * nv + j + nv + 1, o + i * nv + j + nv) for i in range(nu - 1) for j in range(nv - 1)]))
    P, F = np.vstack(P), np.vstack(F); return c.moved(c.hang(P, names), M, P)[0], F
