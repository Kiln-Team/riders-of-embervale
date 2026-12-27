# SPDX-License-Identifier: MIT
"""Looks at the ending with her skin on, by numbers: skins.py <work folder> [from] [to]. How deep breast, belly, neck, hind claws, thumbs, tail and wings are in the ground or in the queen, where the elbows are against the back, what a standing hand does."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show

W = sys.argv[1]; a, b = [float(x) for x in sys.argv[2:4]] + [9.0, 21.6][len(sys.argv[2:4]):]; LOW = os.environ.get('LOW', 'out/dragon/kit/final/low'); r = show.dragon().rig; Z = 1.16; z = np.load(f'{W}/raw.npz'); m = (z['t'] >= a - 1e-6) & (z['t'] <= b + 1e-6); m &= np.arange(len(m)) % 3 == 0; B, T = z['B'][m].astype(float), z['t'][m]; l = np.load(f'{LOW}/lod2.npz')
P, J, V = [np.concatenate([l[f'dragon_{k}.{x}'] for k in ('body', 'head', 'wing', 'horn')]) for x in 'PJW']; part = np.repeat(np.arange(4), [len(l[f'dragon_{k}.P']) for k in ('body', 'head', 'wing', 'horn')]); V = V / V.sum(1, keepdims=True); own = np.array(r.names)[J[np.arange(len(P)), V.argmax(1)]]; P1 = np.c_[P, np.ones(len(P))]
has = lambda *w: np.array([o.startswith(w) for o in own]); groups = dict(breast=(part == 0) & has('spine', 'ribs', 'belly', 'pelvis', 'neck'), neck=(part == 1) & has('neck', 'throat'), head=has('head', 'jaw', 'lip', 'tongue'), hind_claws=has('toe', 'hind_foot'), thighs=has('thigh', 'lower_leg'), hands=has('wing_thumb', 'wing_hand'), arms=(part == 0) & has('wing_arm', 'wing_forearm'), wing=(part == 2), tail=has('tail', 'vane'))
low = {k: [] for k in groups}; where = {k: [] for k in groups}; tip = lambda i, n: B[i, r.i(n), :, :3] @ (r.tip[r.i(n)] * Z) + B[i, r.i(n), :, 3]; E = []
for i in range(len(T)):
    X = np.einsum('vk,vkab,vb->va', V, B[i][J], P1)
    for k, g in groups.items(): q = np.where(g)[0]; j = q[X[q, 1].argmin()]; low[k].append(X[j, 1]); where[k].append((own[j], X[j].round(1).tolist()))
    s = X[(part == 0) & has('spine_003', 'spine_004', 'spine_005')]; E.append([tip(i, 'wing_arm_L')[1] - s[:, 1].max(), tip(i, 'wing_arm_R')[1] - s[:, 1].max(), tip(i, 'wing_arm_L')[1], tip(i, 'wing_arm_R')[1]])
E = np.array(E)
for k in groups: x = np.array(low[k]); o = x.argsort()[:1]; print(f'{k:11s} lowest {x.min():6.2f} at {T[x.argmin()]:.2f}', where[k][int(x.argmin())], '; every second:', ' '.join(f'{x[(T >= s) & (T < s + 1)].min():.1f}' for s in np.arange(np.floor(a), b, 1) if ((T >= s) & (T < s + 1)).any()))
print('elbows over the back, left :', ' '.join(f'{t:.1f}:{e:.1f}' for t, e in zip(T[::10], E[::10, 0]))); print('elbows over the back, right:', ' '.join(f'{t:.1f}:{e:.1f}' for t, e in zip(T[::10], E[::10, 1])))
t = z['t']; F = z['B'].astype(float)
for x in 'LR':
    q = np.einsum('tab,b->ta', F[:, r.i('wing_forearm_' + x), :, :3], r.tip[r.i('wing_forearm_' + x)] * Z) + F[:, r.i('wing_forearm_' + x), :, 3]; v = np.linalg.norm(np.diff(q, axis=0), axis=1) * 60; st = (v < .6) & (t[1:] > 9.8); e = np.flatnonzero(np.diff(np.r_[0, st, 0])); print('hand', x, 'stands', [(round(float(t[i + 1]), 2), round(float(t[j]), 2), q[i + 1].round(2).tolist(), 'drifts', round(float(np.linalg.norm(np.ptp(q[i + 1:j + 1], 0))), 2)) for i, j in zip(e[::2], e[1::2]) if j - i > 12])
