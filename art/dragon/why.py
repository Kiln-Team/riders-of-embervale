# SPDX-License-Identifier: MIT
"""Where a jerk comes from: why.py <second> [second ...]: for each second, which of dragon A's wing angles has the sharpest corner within a tenth of a second (change of push at 240 a second, times the usual around it)."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import film
a, b = film.ways(); S = film.scores(a, b); f = film.play(a, S[0], 0, .1)[0]
f = film.Flight.__new__(film.Flight); q = None
import flight
got = {}
old = flight.Flight.frames; flight.Flight.frames = lambda s, a=0., b=None, fps=60: (got.setdefault('f', s), np.zeros((9999, 1, 4, 4)))[1]
film.play(a, S[0]); f = got['f']; k = np.ones(121) / 121
for side in (1, -1):
    W = f.W[side]; L = {n: W[n] for n in ('ea', 'wa', 'ta', 'ef', 'wf', 'tf', 'hand', 'press')}
    for n in range(4): L.update({f'want{n+1}{j+1}': W['want'][:, n, j] for j in (0, 3)}); L.update({f'bend{n+1}{j+1}': W['bend'][:, n, j] for j in (0, 3)}); L[f'L{n+1}'] = W['L'][:, n] * 10
    for n, x in f.C.items(): L['C.' + n] = x
    R = {}
    for n, x in L.items(): j = np.abs(np.diff(x, 3)) * 240 ** 2; R[n] = (j, j / (np.convolve(np.pad(j, 60, 'edge'), k, 'valid') + 1e-3))
    for s in map(float, sys.argv[1:]):
        i = int((s + film.PRE) * 240); o = sorted(((r[1][i-24:i+24].max(), r[0][i-24:i+24].max(), (r[0][i-24:i+24].argmax() + i - 24) / 240 - film.PRE, n) for n, r in R.items()), reverse=True)[:9]; print('left' if side > 0 else 'right', s, '; '.join(f'{n} x{m:.0f} {v:.0f} at {t:.2f}' for m, v, t, n in o))
