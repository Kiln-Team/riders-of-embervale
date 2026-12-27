# SPDX-License-Identifier: MIT
"""glitch.py <work folder> [how many]: the bones whose tips stray furthest from the smooth way through their neighbour pictures (centimetres), by second."""
import sys, numpy as np, show
c = show.dragon(); r, Z = c.rig, c.size; d = np.load(sys.argv[1] + '/raw.npz'); B, t = d['B'].astype(float), d['t']; N = int(sys.argv[2]) if len(sys.argv) > 2 else 24
P = np.einsum('tjab,jb->tja', B[..., :3], r.tip) + B[..., 3]
E = P[2:-2] - (-P[:-4] + 4 * P[1:-3] + 4 * P[3:-1] - P[4:]) / 6; e = np.linalg.norm(E, axis=2) * 100                       # what a third order curve through the four neighbours says
seen = []; F = e.copy()
while len(seen) < N:
    i, j = np.unravel_index(F.argmax(), F.shape); seen.append((round(float(t[i + 2]), 2), r.names[j], round(float(F[i, j]), 1))); F[max(0, i - 4):i + 5] = 0
print('usual', np.round(np.percentile(e, (50, 90, 99, 99.9)), 2), 'cm'); print(*(f'{a:6.2f} {b:20s} {v}' for a, b, v in sorted(seen)), sep='\n')
