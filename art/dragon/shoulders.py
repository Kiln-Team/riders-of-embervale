# SPDX-License-Identifier: MIT
"""How even the skin runs from the back over the shoulder onto the arm in the trial's poses: BODY=.. shoulders.py <net> <scene>: the sharpest bends between neighbouring triangles there, at rest and posed."""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show; from rig import A
r = show.dragon().rig; z, S = np.load(sys.argv[1]), np.load(sys.argv[2])['a.B']; P, J, W, F = z['dragon_body.P'].astype(float), z['dragon_body.J'], z['dragon_body.W'], z['dragon_body.F']; W = W / W.sum(1, keepdims=True); _, i = np.unique(P.round(5), axis=0, return_inverse=True); f = i.ravel()[F]; e = np.sort(np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), axis=1); t = np.tile(np.arange(len(f)), 3); o = np.lexsort((e[:, 1], e[:, 0])); e, t = e[o], t[o]; m = (e[1:] == e[:-1]).all(1); a, b = t[1:][m], t[:-1][m]; near = np.linalg.norm(P[F].mean(1) * (1, 1, 1) - A(r.at('wing_arm_L')) * 1.16 - (.2, .1, 0), axis=1) < 1.3
for n, Q in (('at rest', P), *((k, (lambda M: np.einsum('nab,nb->na', M[:, :, :3], P) + M[:, :, 3])(np.einsum('nk,nkab->nab', W, S[v][J]))) for v, k in ((0, 'first pose'), (1, 'second pose'), (3, 'last pose')))):
    N = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12); d = np.degrees(np.arccos(np.clip((N[a] * N[b]).sum(1), -1, 1)))[near[a]]; print(n, 'bends over 45 degrees:', int((d > 45).sum()), 'over 90:', int((d > 90).sum()), 'of', len(d))
