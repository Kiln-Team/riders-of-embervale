# SPDX-License-Identifier: MIT
"""Her teeth, breast and hands against the real queen: onqueen.py <work folder> <queen-body.npz> [nearer]. How far the teeth are from the queen's skin while she bites (minus: in the flesh), how deep her own body stands in the queen. Reads the game's queen from the film's folder and keeps nothing of her."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show, queen
W, body = sys.argv[1:3]; near = float(sys.argv[3]) if len(sys.argv) > 3 else 2.5; r = show.dragon().rig; Z = 1.16; z = np.load(f'{W}/raw.npz'); T, B = z['t'], z['B']; Q = queen.Queen(f'{W}/queen.npz'); q = np.load(body); P0, F = q['P'], q['F']
l = np.load(os.environ.get('LOW', 'out/dragon/kit/final/low') + '/lod2.npz'); ks = [k for k in ('body', 'head', 'wing') if f'dragon_{k}.P' in l.files]; P, J, V = [np.concatenate([l[f'dragon_{k}.{x}'] for k in ks]) for x in 'PJW']; V = V / V.sum(1, keepdims=True); own = np.array(r.names)[J[np.arange(len(P)), V.argmax(1)]]; P1 = np.c_[P, np.ones(len(P))]
group = {'head and jaw': np.isin(own, ['head', 'jaw', 'lip_corner_L', 'lip_corner_R']), 'neck': np.char.startswith(own, 'neck'), 'breast': np.char.startswith(own, 'spine') | np.char.startswith(own, 'ribs'), 'arms': np.char.startswith(own, 'wing_arm') | np.char.startswith(own, 'wing_forearm'), 'hands': np.char.startswith(own, 'wing_hand') | np.char.startswith(own, 'wing_thumb')}
def inside(X, S):
    """metres to the skin of the queen, minus inside (by the solid angle)"""
    A_, B_, C_ = S[F[:, 0]], S[F[:, 1]], S[F[:, 2]]; w = np.empty(len(X)); d = np.empty(len(X))
    for i in range(0, len(X), 64):
        x = X[i:i + 64, None]; a, b, c = A_ - x, B_ - x, C_ - x; na, nb, nc = [np.linalg.norm(v, axis=2) for v in (a, b, c)]; w[i:i + 64] = 2 * np.arctan2((a * np.cross(b, c)).sum(2), na * nb * nc + (a * b).sum(2) * nc + (b * c).sum(2) * na + (c * a).sum(2) * nb).sum(1) / (4 * np.pi); d[i:i + 64] = np.linalg.norm(S[None] - x, axis=2).min(1)
    return np.where(abs(w) > .5, -d, d)
jaw = [r.i('head'), r.i('jaw')]
for t in [float(x) for x in os.environ.get('AT', '9.1 9.6 10.6 11.1 11.22 11.45 11.7 12.0 12.5 12.7 13.3 13.62 13.82 14.12 15.0 15.58 15.74 15.9 16.6 17.48 17.62 17.72 17.88 18.05 19.3 20.1 20.6').split()]:
    i = int(abs(T - t).argmin()); S = Q.press(P0, T[i]) + (0, 0, near * (T[i] >= float(os.environ.get('CUT', 13.3)) - 1e-6)); m = np.array([B[i, jaw[0], :, :3] @ (r.tip[jaw[0]] * Z) + B[i, jaw[0], :, 3], B[i, jaw[1], :, :3] @ (r.tip[jaw[1]] * Z) + B[i, jaw[1], :, 3]]).astype(float); o = inside(m, S); lo, hi = S.min(0) - .2, S.max(0) + .2; out = []
    for k, g in group.items():
        X = np.einsum('vk,vkab,vb->va', V[g], B[i][J[g]], P1[g]); X = X[((X > lo) & (X < hi)).all(1)]
        if len(X): d = inside(X, S); out.append(f'{k} {max(-d.min(), 0):.2f}') if d.min() < -.05 else None
    print(f'{T[i]:6.2f} snout {o[0]:5.2f} chin {o[1]:5.2f} m; in her: ' + ', '.join(out), flush=True)
