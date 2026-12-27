# SPDX-License-Identifier: MIT
"""Single pictures out of several scenes of the same performance as one scene: stills.py <new scene.npz> <scene.npz:first second:second,second,...> ... For looking at key poses before the whole is drawn."""
import sys
import numpy as np
O = {}
for w in sys.argv[2:]:
    f, a, s = w.split(':'); z = np.load(f); i = [int(round((float(x) - float(a)) * 60)) for x in s.split(',')]
    for k in ('a.B', 'a.level', 'a.heat', 'cam', 'mine.P'): O.setdefault(k, []).append(z[k][i])
np.savez(sys.argv[1], **{k: np.concatenate(v) for k, v in O.items()}, **{k: z[k] for k in ('sun', 'level.floor', 'mine.F')}); print('SCENE', len(np.concatenate(O['cam'])), 'stills')
