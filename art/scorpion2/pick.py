# SPDX-License-Identifier: MIT
"""pick.py: which piece is at a place of a picture? python3 pick.py <npz> <view> <w> <h> x,y [x,y ...]   (the same views as look.py)"""
import sys
import numpy as np
from look import VIEWS, gather, poses
q, z = np.load(sys.argv[1], allow_pickle=True), poses()
v, w, h, i = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), 165
names = [str(n) for n in z['names']]
P, F, *_ = gather(q, z['B'][i].astype(float))
R = np.concatenate([q[k[:-2] + '.P'] for k in q.files if k.endswith('.J')])
J = np.concatenate([q[k[:-2] + '.J'][np.arange(len(q[k]) ), q[k[:-2] + '.W'].argmax(1)] for k in q.files if k.endswith('.J')])
K = np.concatenate([[k[:-2]] * len(q[k]) for k in q.files if k.endswith('.J')])
U_, D_, L_ = (np.concatenate([q[k[:-2] + n_] if k[:-2] + n_ in q.files else np.zeros(len(q[k])) for k in q.files if k.endswith('.J')]) for n_ in ('.under', '.dot', '.long'))
tone = np.concatenate([q[k[:-2] + '.tone'] for k in q.files if k.endswith('.J')])
if '@' in v:
    j, r = v.split(':'); j, f = j.split('@'); k = names.index(j); r = [float(x) for x in r.split(',')]
    p = q['head'][k] * (1 - float(f)) + q['tip'][k] * float(f); at = z['B'][i, k, :, :3] @ p + z['B'][i, k, :, 3]; eye, deg = at + np.array(r[:3]), r[3]
elif v == 'film':
    eye, at, deg = z['eye'][i], z['to'][i], float(z['deg'])
else:
    r = VIEWS[v] if v in VIEWS else [float(x) for x in v.split(',')]; eye, at, deg = np.array(r[:3]), np.array(r[3:6]), r[6]
u_ = lambda a: a / np.linalg.norm(a)  # noqa: E731
d = u_(at - eye); r = u_(np.cross(d, (0, 1, 0))); u = np.cross(r, d); t = np.tan(np.radians(deg / 2))
A, E1, E2 = P[F[:, 0]], P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]
for s in sys.argv[5:]:
    x, y = map(float, s.split(','))
    D = u_(d + r * ((x + .5) / w * 2 - 1) * t + u * (1 - (y + .5) / h * 2) * t * h / w)
    p = np.cross(D, E2); det = (E1 * p).sum(1); det = np.where(np.abs(det) < 1e-14, 1e-14, det); S = eye - A; a = (S * p).sum(1) / det; c = np.cross(S, E1); b = c @ D / det; T = (E2 * c).sum(1) / det
    ok = np.flatnonzero((a >= 0) & (b >= 0) & (a + b <= 1) & (T > 0))
    for k in ok[np.argsort(T[ok])][:3]:
        c0 = F[k, 0]; m = np.flatnonzero((K == K[c0]) & (np.abs(tone - tone[c0]) < 1e-6))
        print(s, K[c0], names[J[c0]], 'depth', T[k].round(3), 'at rest', *(f'{R[e].round(3)} under {U_[e]:.0f} dot {D_[e]:.1f} long {L_[e]:.2f};' for e in F[k]), 'piece', len(m), 'corners, from', R[m].min(0).round(2), 'to', R[m].max(0).round(2))
