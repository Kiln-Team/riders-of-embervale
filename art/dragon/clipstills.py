# SPDX-License-Identifier: MIT
"""Stills out of the finished clips on the finished model, level as they are in the file: clipstills.py <folder of clips> <scene.npz> <clip:second:view> ... view: side, quarter, below, above, front, near (close to her flank). For paint.sh."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from play import matrices

VIEW = dict(side=(26, 15, 1.5, 0, 14.2, .5, 52, 0), quarter=(19, 19, 22, 0, 14, 0, 58, 0), below=(9, 1.5, 12, 0, 14.5, -1, 74, 0), above=(6, 31, 10, 0, 14, -1, 66, 0), front=(0, 15, 36, 0, 14.5, 0, 62, 0), near=(9, 15.5, 6.5, .8, 14., .3, 52, 0), under=(5, 5.5, 7.5, .5, 14, 0, 62, 0), behind=(9, 20., -12.5, 0, 14, 1., 58, 0), beside=(11, 13.2, -1.5, .8, 13.9, -1.5, 56, 0))

if __name__ == '__main__':
    B, C = [], []
    for w in sys.argv[3:]: n, s, v = w.split(':'); z = np.load(f'{sys.argv[1]}/{n}.npz'); i = min(int(round(float(s) * 60)), len(z['Q']) - 1); m = matrices(z['Q'][i:i + 1].astype(float), z['X'][i:i + 1].astype(float))[0, :, :3]; m[:, 1, 3] += 10.; B.append(m); C.append(VIEW[v])
    np.savez(sys.argv[2], **{'a.B': np.stack(B), 'a.level': np.ones(len(B), int), 'a.heat': np.zeros(len(B)), 'cam': np.array(C, 'f4'), 'sun': np.array((.55, .62, .55)), 'level.floor': np.array(0.)}); print('SCENE', len(B), 'stills')
