# SPDX-License-Identifier: MIT
"""lips.py: does the inside of a plate come through its own outside anywhere? Looks at every inner corner from outside. python3 lips.py <npz>"""
import sys
import numpy as np
q = np.load(sys.argv[1]); P, F, U, N = q['clay.P'].astype(float), q['clay.F'], q['clay.under'], q['clay.N'].astype(float)
S = [(q[f'clay.{k}'] * 1e5).round().astype(np.int64) for k in ('tone',)]
bad = 0
for t in np.unique(S[0]):
    m = np.flatnonzero(S[0] == t); i = m[U[m] > .5]; o = m[(U[m] < .5) & (q['clay.dot'][m] == 0)]
    if not len(i) or not len(o):
        continue
    for a in range(0, len(i), 256):
        d = ((P[i[a:a + 256], None] - P[o][None]) ** 2).sum(2); k = d.argmin(1); v = ((P[i[a:a + 256]] - P[o[k]]) * N[o[k]]).sum(1); b = v > .001
        if b.any():
            j = i[a:a + 256][b]; bad += b.sum(); print(f'piece {t}: {b.sum()} corners up to {v.max() * 1000:.0f} mm at', P[j[0]].round(2))
print(bad, 'inner corners outside')
