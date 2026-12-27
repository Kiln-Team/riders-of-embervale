# SPDX-License-Identifier: MIT
"""Her outline from the side in level flight and standing, as numbers: BODY=.. profile.py <net.npz> <trial scene.npz>. And whether the skin has torn: points that lay on each other and no longer do."""
import sys
import numpy as np
z, S = np.load(sys.argv[1]), np.load(sys.argv[2])['a.B']; w0 = np.load('out/dragon/kit/low/' + sys.argv[1].split('/')[-1]); B_, H = 'dragon_body', 'dragon_head'; v = lambda z, k: np.concatenate([z[B_ + k], z[H + k]]); P, J, W, P0 = v(z, '.P'), v(z, '.J'), v(z, '.W'), v(w0, '.P').astype(float); W = W / W.sum(1, keepdims=True)
u, i = np.unique(P0.round(4), axis=0, return_inverse=True); i = i.ravel()
for n, name in ((4, 'flight'), (2, 'stands')):
    M = np.einsum('nk,nkab->nab', W, S[n][J]); Q = np.einsum('nab,nb->na', M[:, :, :3], P) + M[:, :, 3]; lo, hi = np.full((len(u), 3), 9e9), np.full((len(u), 3), -9e9); np.minimum.at(lo, i, Q); np.maximum.at(hi, i, Q); t = np.linalg.norm(hi - lo, axis=1); print(name, 'torn by more than 1 cm:', int((t > .01).sum()), 'places, worst', t.max().round(3), 'm at rest place', u[t.argmax()].round(2)); Q[:, 1] -= 14 if n == 4 else 0; m = np.abs(Q[:, 0]) < .35; print(name, *[f'{a:.1f}:{Q[m & (abs(Q[:, 2] - a) < .12), 1].min():.2f}/{Q[m & (abs(Q[:, 2] - a) < .12), 1].max():.2f}' for a in np.arange(8, -3, -.4) if (m & (abs(Q[:, 2] - a) < .12)).any()])
