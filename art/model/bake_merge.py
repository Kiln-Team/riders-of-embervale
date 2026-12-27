"""The shadows of pieces that only the pegasus wears come from the pegasus's bake: python3 bake_merge.py <atlas.json> <bake dir> <bake dir of the pegasus>. Changes the first one."""
import json
import os
import sys

import numpy as np

atlas, out, peg = json.load(open(sys.argv[1])), sys.argv[2], sys.argv[3]
for a, v in atlas.items():
    if not v.get('wings'):
        continue
    for tag in ('ao', 'pos', 'nrm'):
        q = f'{peg}/{a}_{tag}.npy'; p = f'{out}/{a}_{tag}.npy'
        if not os.path.exists(q):
            continue
        Q = np.load(q); P = np.load(p) if os.path.exists(p) else np.zeros_like(Q); s = len(Q) / v['px']
        for n in v['wings']:
            x, y, w, h = v['rect'][n][:4]; k = (slice(max(0, int((y - 4) * s)), int(np.ceil((y + h + 4) * s))), slice(max(0, int((x - 4) * s)), int(np.ceil((x + w + 4) * s)))); P[k] = Q[k]
        np.save(p, P)
    print('PARTS of the pegasus in', a, len(v['wings']))
