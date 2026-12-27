# SPDX-License-Identifier: MIT
"""Rough shapes to hit, one capsule a piece, measured on the finished net at rest: hits.py <folder with lod0.npz>. Prints a table: the joint it hangs on, its middle in that joint's own axes (metres), radius, and half the length of its straight part along the joint's x axis (the round ends come on top)."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt
from shape import NECK, TAIL
from rig import A, unit
c = sculpt.dragon(); r, Z = c.rig, c.size; z = np.load(f'{sys.argv[1]}/lod0.npz'); P, J, W = (np.concatenate([z[f'dragon_{k}.{a}'] for k in ('head', 'body')]) for a in ('P', 'J', 'W')); own = J[np.arange(len(J)), W.argmax(1)].astype(int); G = r.rest(); G = G.copy(); G[:, :3, 3] *= Z
# name, joints it covers, joint it hangs on, further joints whose skin counts
L = [('head', ['head'], 'head', ['jaw', 'throat_1'])] + [(f'neck {k + 1}', NECK[3 * k:3 * k + 3], NECK[3 * k + 1], []) for k in range(4)] + [('breast', ['spine_003', 'spine_004', 'spine_005'], 'spine_004', ['ribs_L', 'ribs_R']), ('belly and rump', ['pelvis', 'spine_001', 'spine_002'], 'spine_001', ['belly'])] + [(f'tail {k + 1}', TAIL[4 * k:4 * k + 4], TAIL[4 * k + 1], []) for k in range(4)] + [(f'{n}, {s}', [f'{j}_{s[0].upper()}'], f'{j}_{s[0].upper()}', []) for j, n in (('wing_arm', 'upper arm'), ('wing_forearm', 'forearm'), ('thigh', 'thigh'), ('lower_leg', 'shin')) for s in ('left', 'right')]
print('| piece | joint | middle x, y, z | radius | half length |\n|---|---|---|---|---|')
for name, js, on, more in L:
    a, b = r.head[r.i(js[0])] * Z, r.tip[r.i(js[-1])] * Z; X = G[r.i(on)]; d = X[:3, 0]; q = P[np.isin(own, [r.i(j) for j in js + more])]; s = q @ d; lo, hi = np.percentile(s, (1.5, 98.5)); m = q[(s > lo) & (s < hi)]; o = (m - np.outer(m @ d, d)).mean(0); rad = np.percentile(np.linalg.norm(m - np.outer(m @ d, d) - o, axis=1), 62)
    if name != 'head': lo, hi = max(lo, min(a @ d, b @ d) - .3 * rad), min(hi, max(a @ d, b @ d) + .3 * rad)
    mid = o + d * (lo + hi) / 2; loc = X[:3, :3].T @ (mid - X[:3, 3]); print(f'| {name} | `{on}` | {loc[0]:.2f}, {loc[1]:.2f}, {loc[2]:.2f} | {rad:.2f} | {max(0., (hi - lo) / 2 - rad * .5):.2f} |')
S = [r.at(n) * Z for n in ('seat', 'wing_arm_L', 'mouth_fire')]; print('MEASURES seat', S[0].round(2), 'shoulder', S[1].round(2), 'mouth_fire', S[2].round(2), 'joints', len(r.names))
