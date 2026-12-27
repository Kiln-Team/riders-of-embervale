# SPDX-License-Identifier: MIT
"""Where her feet and wrists are in the world while a clip on the ground plays: feet.py <folder> <clip> [every n-th picture in the list]. For a clip that has a way (landing, walking) the mod's movement is in it.
Prints how high body, hips, balls of the feet and wrists are, and for each time one of them stands how far it slides and how deep it goes."""
import sys
import numpy as np
import standing as S
from crash import rests

BONES = {'ball L': ('toe2_1_L', 0), 'ball R': ('toe2_1_R', 0), 'wrist L': ('wing_hand_L', 0), 'wrist R': ('wing_hand_R', 0), 'hips': ('thigh_L', 0), 'breast': ('neck_001', 0), 'head': ('head', 0), 'tail end': ('tail_016', 0), 'seat': ('neck_005', 0)}


def world(W, n):
    """-> seconds, {name: places in the world}, the pivot's place, the nose. A loop that walks is laid behind itself."""
    z = np.load(f'{W}/{n}.npz'); k = int(round(float(z['next']) * S.FPS)); t = np.arange(k + 1) / S.FPS; P, N = S.carried(n, t); on = S.roams(n, t); out = {b: [] for b in BONES}
    for i in range(k + 1):
        _, p = rests(z, i); R = S.nose_up(N[i]); p = (p - S.PIVOT) @ R.T + S.PIVOT + (0, P[i, 0], P[i, 1]); p = p @ S.to_left(on[i, 2]).T + (on[i, 0], 0, on[i, 1])
        for b, (j, _) in BONES.items(): out[b].append(p[S.r.i(j)])
    return t, {b: np.array(v) for b, v in out.items()}, P, N


def stands(t, Y, low, still=.012):
    """The stretches in which something is on the ground: first and last picture."""
    on = Y < low + still; e = np.flatnonzero(np.diff(np.r_[0, on.astype(int), 0])); return [(a, b - 1) for a, b in zip(e[::2], e[1::2]) if b - a > 6]


if __name__ == '__main__':
    W, n = sys.argv[1:3]; every = int((sys.argv[3:] or [12])[0]); t, X, P, N = world(W, n); print('second  way up  ahead  nose | ' + ' '.join(f'{b:>14}' for b in X))
    for i in range(0, len(t), every): print(f'{t[i]:6.2f} {P[i, 0]:7.2f} {P[i, 1]:6.2f} {N[i]:5.1f} | ' + ' '.join(f'{v[i, 1]:6.2f} {v[i, 2]:7.2f}' for v in X.values()))
    for b in ('ball L', 'ball R', 'wrist L', 'wrist R'):
        v = X[b]; vy = np.gradient(v[:, 1], t); low = np.percentile(v[:, 1], 8)
        for a, e in stands(t, v[:, 1], low): q = v[a:e + 1]; print(f'{b} stands {t[a]:.2f} to {t[e]:.2f} s, slides {np.linalg.norm((q[-1] - q[0])[[0, 2]]) * 100:.1f} cm (farthest from its middle {np.abs(q[2:-2] - np.median(q, 0)).max() * 100:.1f} cm), came down with {-vy[max(a - 3, 0):a + 1].min():.1f} m/s')
