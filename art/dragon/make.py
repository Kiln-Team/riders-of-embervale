# SPDX-License-Identifier: MIT
"""The dragon at rest for the net: make.py <folder>; writes clay.txt, tongue.txt, sizes.txt (how fine the net is where), the stiff parts and rig.npz, in metres."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt, skull
from rig import A, curve

W = sys.argv[1]; os.makedirs(W, exist_ok=True); c = sculpt.dragon(); q, r, Z = c.q, c.rig, c.size; c.write(f'{W}/clay.txt'); c.tongue.size = Z; c.tongue.write(f'{W}/tongue.txt'); s = q['head_l'] / 1.9 * Z
for k, (P, F) in c.stiff().items(): np.save(f'{W}/{k}.P.npy', P.astype('f4')); np.save(f'{W}/{k}.F.npy', F.astype('i4'))
S = [os.environ.get('SIZES') or 'base .014 .115 .42 .30']; K = float(os.environ.get('COARSE') or 1); at = lambda p, rad, fade, size, w='at': S.append(f'{w} ' + ' '.join('%.4f' % v for v in A(p, float).ravel()) + f' {rad:.4f} {fade:.4f} {size * K:.4f}'); HP = lambda p, F=c.G: F(A(p, float))[0] * Z
E, o, f, u, er = c.eye; at(HP(E + o * er), er * 1.1 * s, .16, .0085); at(HP((.13, .12, 1.70)), .06, .10, .011)
for p in curve(A(skull.LIP)[:, [1, 2, 0]], 26): at(HP(p), .05, .16, .019)
for p in curve(A(skull.LOW)[:, [1, 2, 0]], 26): at(HP(p, c.D), .05, .16, .019)
for z in (.2, .6, 1., 1.4, 1.7): at(HP((.05, -.02, z)), .15, .10, .055, 'atleast'); at(HP((.05, -.21, z), c.D), .12, .10, .055, 'atleast')
if K > 1:
    for i, Q in enumerate(r.fing):
        for j, p in enumerate(curve(Q, 60)): at(p * Z, .10, .12, (.062 - .030 * j / 59) / K, 'atleast')
    for t in np.linspace(.05, .78, 12): at(A([np.interp(t * 12, np.arange(13), c.NC[:, k]) for k in range(3)]) * Z, .55, .30, .056 / K, 'atleast')
open(f'{W}/sizes.txt', 'w').write('\n'.join(S) + '\n'); h = r.h0 * Z; np.savez(f'{W}/rig.npz', names=r.names, parent=r.parent, head=A(r.head) * Z, tip=A(r.tip) * Z, up=r.up); print('STROKES', len(c.s), 'JOINTS', len(r.names), 'HEAD', h.round(3))
