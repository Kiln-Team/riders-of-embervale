# SPDX-License-Identifier: MIT
"""Where fire leaves her mouth and which way it goes: mouth.py <folder of clips> <clip> [every n-th picture] [from second] [to second].
Fire comes out of the joint `mouth_fire` (a child of `head`, deep in the open mouth) and goes along its x axis. Prints for each moment: that joint in her own axes (metres right, up, ahead of root), the way (degrees to the right, degrees up), where that line meets level ground, how far the jaws are open, and how far the way is off the middle between the two jaws, for that is where one expects it to come out."""
import sys
import numpy as np
import standing as S
from crash import rests

r, Z = S.r, S.Z; H, J, F = (r.i(k) for k in ('head', 'jaw', 'mouth_fire')); TIPS = S.A((0, 5.50, 9.50)), S.A((0, 5.10, 9.20)); HINGE = r.head[J] * Z      # the ends of palate and lower jaw, measured in the mesh at rest
unit = lambda v: v / np.linalg.norm(v)
COLUMNS = ['second', 'right', 'up', 'ahead', 'wayRight', 'wayUp']


def mouth(D, p):
    """D, p: rests(). -> the joint's place, the fire's way, how far open (degrees), the middle between the jaws"""
    at = lambda X, j: (X - r.head[j] * Z) @ D[j].T + p[j]; h = at(HINGE, H); a, b = unit(at(TIPS[0], H) - h), unit(at(TIPS[1], J) - h); return p[F], unit(D[F] @ (r.tip[F] - r.head[F])), S.deg(np.arccos(np.clip(a @ b, -1, 1))), unit(a + b)


def shown(W, n, t):
    q = np.load(f'{W}/{n}.npz'); t = np.asarray(t, float); Pw, N = S.carried(n, t); out = []
    for i, s in enumerate(t):
        D, p = rests(q, min(int(round(s * S.FPS)), len(q['Q']) - 1)); m, d, o, g = mouth(D, p); Rn = S.nose_up(N[i]); m = (m - S.PIVOT) @ Rn.T + S.PIVOT + (0, Pw[i, 0], Pw[i, 1]); d, g = Rn @ d, Rn @ g; e = m + d * (m[1] / -d[1]) if d[1] < -.01 else np.full(3, np.nan)
        out.append((s, -m[0], m[1], m[2], S.deg(np.arctan2(-d[0], d[2])), S.deg(np.arcsin(d[1])), o, np.hypot(e[0], e[2]), S.deg(np.arctan2(-e[0], e[2])), S.deg(np.arccos(np.clip(d @ g, -1, 1)))))
    return np.array(out)


if __name__ == '__main__':
    W, n = sys.argv[1:3]; k = float(np.load(f'{W}/{n}.npz')['next']); every, a, b = [float(x) for x in sys.argv[3:]] + [6, 0, k][len(sys.argv) - 3:]; t = np.arange(0, k + .001, every / S.FPS); print('second | fire begins right, up, ahead | way right, up | open | meets the ground: metres from root, degrees right | off the middle of the jaws')
    for v in shown(W, n, t[(t > a - .001) & (t < b + .001)]): print(f'{v[0]:5.2f} | {v[1]:6.2f} {v[2]:5.2f} {v[3]:5.2f} | {v[4]:6.1f} {v[5]:6.1f} | {v[6]:4.0f} | {v[7]:6.1f} {v[8]:6.1f} | {v[9]:4.1f}')
