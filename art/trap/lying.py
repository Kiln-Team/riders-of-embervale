# SPDX-License-Identifier: MIT
"""lying.py <work folder> nobody | net: the net on the ground, with nobody under it. nobody: writes a body for drape.py that is far away, so that the net comes down on level ground; net: weaves it along the ropes drape.py left there (lies-flat.npz)
and writes it as levels.py reads the hanging one: flat/trap.npz, flat/places.npz and flat/net-1..3.npz."""
import os
import sys
import numpy as np
from shapes import Model, rope
import trap

work, what = sys.argv[1:3]
if what == 'nobody': np.savez(work + '/nobody.npz', V=np.array([[0, -90, 0], [1, -90, 0], [0, -90, 1]], np.float32), F=np.array([[0, 1, 2]], np.int32)); sys.exit()
os.makedirs(work + '/flat', exist_ok=True); d = np.load(work + '/lies-flat.npz'); D, X, H = d['down'], d['across'], np.maximum(d['head'], [-99, trap.ROPE, -99]); T = trap.Trap(); T.woven(D, X, True); rope(T.m, 'net.head', H, trap.ROPE, 'rope', True, fray=(True, True)); T.m.save(work + '/flat/trap.npz')
np.savez(work + '/flat/places.npz', knot=np.zeros(3), down=D, across=X); at = np.linspace(-1, 1, len(H)); head = lambda t: np.stack([np.interp(t, at, H[:, k]) for k in range(3)], 1)
for k in (1, 2, 3): n = trap.light(D, X, head, k); [p.update(name=f'level{k}' + p['name'][3:]) for p in n.parts]; n.save(f'{work}/flat/net-{k}.npz')
V = np.concatenate([p['V'] for p in T.m.parts]); print('the net on the ground:', T.m.count(), 'triangles, from', V.min(0).round(2), 'to', V.max(0).round(2))
