# SPDX-License-Identifier: MIT
"""Do the clips move as in our film? same.py <folder of the clips>: the tip-over and the pull-out of film and clips side by side, joint by joint, and how far apart fingertips, nose and tail tip are, seen from the trunk."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, film, show
from flight import FPS

W = sys.argv[1]; c = show.dragon(); r = c.rig; n = len(r.names); a, b = film.ways(); S = film.scores(a, b); a.p[:, 1] += 0
fA, MA = film.play(a, S[0], 5., 20.)[:2]; print('the film stands in its beat, at second 11.2:', round(float(np.interp(11.2 + film.PRE, fA.t, fA.p) % 1), 3), '; at 3.3:', round(float(np.interp(3.3 + film.PRE, fA.t, fA.p) % 1), 3)); MB = film.play(b, S[1], 14.5, 20.)[1]; part = dict(wings=[i for i, k in enumerate(r.names) if 'wing' in k], neck=[i for i, k in enumerate(r.names) if 'neck' in k or k == 'head'], tail=[i for i, k in enumerate(r.names) if 'tail' in k], legs=[i for i, k in enumerate(r.names) if any(v in k for v in ('thigh', 'lower_leg', 'hind_foot', 'toe'))])
def ends(Q, X):
    x, y, z, w = np.moveaxis(Q, -1, 0); R = np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*Q.shape[:2], 3, 3); L = np.zeros((*Q.shape[:2], 4, 4)); L[..., :3, :3], L[..., :3, 3], L[..., 3, 3] = R, X, 1
    for i in range(1, n): L[:, i] = L[:, r.parent[i]] @ L[:, i]
    p = L[..., :3, 3]; q = np.linalg.inv(L[:, r.i('spine_002')]); return {k: np.einsum('tab,tb->ta', q[:, :3, :3], p[:, r.i(k)]) + q[:, :3, 3] for k in ('wing_finger1_4_L', 'wing_finger1_4_R', 'head', r.names[part['tail'][-1]])}
for k, M, off, at in (('dive_in_left', MA, 5., 5.35), ('dive_in_right', MB, 14.5, 14.85), ('pull_out_fire', MA, 5., 11.2)):
    z = np.load(f'{W}/{k}.npz'); m = min(int(round(float(z['next']) * FPS)), len(M) - 1 - int(round((at - off) * FPS))); i = int(round((at - off) * FPS)); Q, X = clips.local(M[i:i + m]); q, x = z['Q'][:m].astype(float), z['X'][:m].astype(float); d = np.degrees(2 * np.arccos(np.clip(np.abs((Q * q).sum(-1)), 0, 1))); e, f = ends(Q, X), ends(q, x)
    print('\n' + k, 'against the film from second', at, '|', ' |\n   '.join(f'{p}: {d[:, j].mean():.1f} degrees a joint on average, at most {d[:, j].max():.1f} ({r.names[j[int(d[:, j].max(0).argmax())]]} at {d[:, j].max(1).argmax() / FPS:.2f} s)' for p, j in part.items()), '\n   metres apart:', ', '.join(f'{p} {np.linalg.norm(e[p] - f[p], axis=1).mean():.2f} on average, {np.linalg.norm(e[p] - f[p], axis=1).max():.2f} at most' for p in e))
