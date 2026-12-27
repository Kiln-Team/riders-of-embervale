# SPDX-License-Identifier: MIT
"""What the rider sees past neck and mane: saddle.py <folder with lod0.npz> <pose> ...   For eyes at several heights above the seat (along her back's own up): how high above the horizon skin, mane and head reach straight ahead (degrees, below 0 the horizon is free), and how wide they cover the horizon. Then, joint by joint of the neck for eyes at 1.6 m, the top of the skin and of its spines."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mesh as M, sculpt, stances, wing
from poses import at
from rig import A
c = sculpt.dragon(); r, q, Z = c.rig, c.q, c.size; neck = [r.i(f'neck_{i:03d}') for i in range(1, 13)]; spike = {r.i(f'spike_{i}'): r.parent[r.i(f'spike_{i}')] for i in range(1, 7)}; head = r.i('head')
for b in ('', 'b'):
    z = np.load(f'{sys.argv[1]}/lod0{b}.npz')
    for pose in sys.argv[2:]:
        T = wing.follow(c, q, getattr(stances, pose)(r, q), **stances.wind(pose)); B = T[:, :3].copy(); B[:, :, 3] *= Z; P, J, kind = [], [], []
        for k in ('head', 'body', 'horn'): m = {a: z[f'dragon_{k}.{a}'] for a in ('P', 'N', 'uv', 'J', 'W', 'F')}; p, _ = M.bent(m, B); P.append(p); J.append(m['J'][np.arange(len(p)), m['W'].argmax(1)].astype(int)); kind.append(np.full(len(p), k == 'horn'))
        P, J, horn = np.vstack(P), np.concatenate(J), np.concatenate(kind); J = A([spike.get(j, j) for j in J]).astype(int); s = at(r, T, 'seat') * Z; up, fw = T[r.i('seat')][:3, :3] @ (0, 1, 0), T[r.i('seat')][:3, :3] @ (0, 0, 1.); fw = A((fw[0], 0, fw[2])) / np.hypot(fw[0], fw[2]); side = np.cross((0, 1., 0), fw); onneck, onhead = np.isin(J, neck), ~np.isin(J, neck) & (P @ fw > (at(r, T, 'head') * Z) @ fw - .6) & (np.abs((P - s) @ side) < 1.6)
        def look(h): d = P - (s + up * h); f = d @ fw; return f, np.degrees(np.arctan2(d @ side, np.maximum(f, .05))), np.degrees(np.arctan2(d[:, 1], np.maximum(np.hypot(f, d @ side), .05)))
        print(f'SADDLE {"B" if b else "A"} {pose}: eyes above the seat | skin of the neck | mane | head and its horns | horizon covered')
        for h in (1.2, 1.6, 2.0, 2.4, 2.8, 3.2, 3.6, 4.0):
            f, az, el = look(h); ok = (f > .4) & (np.abs(az) < 4); t = lambda m: '%6.1f' % el[ok & m].max() if (ok & m).any() else '   -  '; w = (f > .4) & (el > 0) & (onneck | onhead); print(f'  {h:.1f} m | {t(onneck & ~horn)} | {t(onneck & horn)} | {t(onhead)} | ' + (f'{az[w].min():.0f} to {az[w].max():.0f} degrees' if w.any() else 'nothing'))
        if not b: f, az, el = look(1.6); print('  by joint (skin / spines):', ', '.join(f'{r.names[j][-3:]} {el[(J == j) & ~horn & (f > .4) & (np.abs(az) < 8)].max(initial=-90):.0f}/{el[(J == j) & horn & (f > .4) & (np.abs(az) < 8)].max(initial=-90):.0f}' for j in neck))
