# SPDX-License-Identifier: MIT
"""Only for comparing: our snow leopard's head in the same grey, with its own strands, from the same three sides. lepgrey.py WORK leopard.npz"""
import json
import os
import sys

sys.dont_write_bytecode = True
here = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [here, os.path.join(here, '..', 'kit'), os.path.join(here, '..', 'kit', 'film')]
import numpy as np

import fur

work, src = sys.argv[1:3]
q = np.load(src)
names = [str(x) for x in q['names']]
i = names.index('head')
o, tip = q['head'][i].astype(float), q['tip'][i].astype(float)
L = float(np.linalg.norm(tip - o))
hz = (tip - o) / L
hy = np.cross(hz, (1., 0, 0))
at = lambda x, y, z: o + (np.array([1., 0, 0]) * x + hy * y + hz * z) * L          # noqa: E731
root = q['fur.root']
near = np.flatnonzero(np.linalg.norm(root - at(0, 0, .4), axis=1) < L * 1.35)
f = fur.Fur(q, only=near)
B = np.tile(np.eye(4)[:3], (len(names), 1, 1))
X, _ = f.at(B)
z = {'hair.X': X, 'hair.r': f.widths().astype('f4')}
for part, as_ in (('clay', 'skin'), ('lid', 'lid'), ('rim', 'liner'), ('iris', 'leoiris'), ('pupil', 'pupil'), ('nostril', 'nose'), ('eye', 'eye')):
    z[as_ + '.P'], z[as_ + '.F'] = q[part + '.P'].astype('f4'), q[part + '.F'].astype('i4')
np.savez(f'{work}/lep.npz', **z)
print('leopard head', round(L, 2), 'm, strands', len(near))
shots = []


def shot(n, look, eye_, width, size):
    shots.append(dict(name=n, scene='lep', look=[float(v) for v in look], eye=[float(v) for v in np.asarray(look) + np.asarray(eye_)], width=float(width), size=list(size), horse=None))


E = q['eye.P'].astype(float)
E = E[E[:, 0] > 0].mean(0)
s = L / .72
shot('lep-side', at(0, .04, .42), (30, 0, 0), 1.45 * s, (1400, 1150))
shot('lep-front', at(0, .06, .42), (0, 2.6, 30), 1.30 * s, (1200, 1150))
shot('lep-three', at(0, .02, .48), (2.4, .45, 3.2), 1.35 * s, (1400, 1150))
shot('lep-eye', E, (1.5, .22, 2.3), .29, (1200, 900))
json.dump(shots, open(f'{work}/shots.json', 'w'))
