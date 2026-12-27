# SPDX-License-Identifier: MIT
"""How steeply her neck goes up under the rider, in the clips in which it changes while they sit there: degrees the seat looks up, 20 values a second -> slopes.json, by which riding.py keeps the rider upright.
  python3 slopes.py [folder with the clips of her take-off with a rider]"""
import json, sys
from pathlib import Path
import numpy as np
import climbshow as c
HERE = Path(__file__).resolve().parent; MIXED = .15; UP = sys.argv[1] if len(sys.argv) > 1 else str(c.W_ / 'out/dragon/ride-clips/side/clips-up'); OWN = c.HERS; out = {}
for name, parts in dict(lie_in=[(OWN, 'lie_in')], lie_out=[(OWN, 'lie_out')], dazed_out=[(OWN, 'dazed_out')], land=[(OWN, 'land')], land_beat=[(OWN, 'land_beat')], take_off=[(UP, 'ride_take_off'), (UP, 'ride_rise_up')]).items():
    a = None
    for folder, n in parts:
        c.HERS = folder; q = np.load(f'{folder}/{n}.npz'); _, S = c.her(n, len(q['Q']) / c.FPS); up = np.degrees(np.arcsin(S[:, 1, 2]))
        if a is None: a, ends = up, round(float(q['next']) * c.FPS); continue
        # The next one begins where the graph goes over into it, long before the first is at its end, and the two are mixed for MIXED seconds.
        k = round(MIXED * c.FPS); w = np.arange(k) / k; w = w * w * (3 - 2 * w); a = np.concatenate([a[:ends], a[ends:ends + k] * (1 - w) + up[:k] * w, up[k:]])
    t = np.arange(0, (len(a) - 1) / c.FPS + 1e-6, .05); out[name] = [round(float(v), 1) for v in np.interp(t * c.FPS, np.arange(len(a)), a)]; print(name, round(len(a) / c.FPS, 2), 's', min(out[name]), max(out[name]))
(HERE / 'slopes.json').write_text(json.dumps(out, separators=(',', ':')) + '\n')
