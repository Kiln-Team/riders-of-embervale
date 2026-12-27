# SPDX-License-Identifier: MIT
"""build.py WORK CELL a.stand [b.run ...]: each as WORK/<name>.npz with everything a picture needs: fox (skin and stiff parts), saddle and rider on its seat,
posed as asked. One core: nice -n 19, JOBS=1. WORK holds the sculpting tool `forge` (art/kit/film/tool/main.cpp)."""
import os
import subprocess
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import shapes
from beast import seat_move

REF = os.environ.get('REF', 'out/mounts/ref')
work, cell = sys.argv[1], sys.argv[2]
os.environ.setdefault('JOBS', '1')                              # one core unless the caller (on the Mac) says more
for one in sys.argv[3:]:
    name, pose = one.split('.')
    c = shapes.body(name); r = c.rig
    M = r.pose() if pose == 'stand' else shapes.run(c, name)
    c.write(f'{work}/{one}.txt', M)
    subprocess.run([os.environ.get('FORGE', f'{work}/forge'), 'skin', f'{work}/{one}.txt', f'{work}/{one}', cell, '0'], check=True, stdout=subprocess.DEVNULL)
    z = {'skin.P': np.load(f'{work}/{one}.P.npy'), 'skin.F': np.load(f'{work}/{one}.F.npy')}
    for k, (P, F) in c.stiff(M).items():
        z[f'{k}.P'], z[f'{k}.F'] = P.astype('f4'), F.astype('i4')
    T = seat_move(c, M)
    for k in ('saddle', 'rider'):
        P = np.load(f'{REF}/{k}.P.npy')
        z[f'{k}.P'], z[f'{k}.F'] = (P @ T[:3, :3].T + T[:3, 3]).astype('f4'), np.load(f'{REF}/{k}.F.npy')
    z['seat'] = r.seat; z['joints'] = np.array(len(r.names))
    np.savez_compressed(f'{work}/{one}.npz', **z)
    if pose == 'stand':                                                            # the rider: nothing of the fox at body and head, and a free view ahead
        fox = np.vstack([z[k] for k in z if k.endswith('.P') and k not in ('rider.P', 'saddle.P')])
        R = z['rider.P']; up = R[R[:, 1] > r.seat[1] + .35]
        near = min(float(np.linalg.norm(fox - p, axis=1).min()) for p in up[::4])
        eye = np.array([0, r.seat[1] + .92, r.seat[2] + .10])
        ahead = fox[(np.abs(fox[:, 0]) < .25) & (fox[:, 2] > eye[2] + .35)]
        see = float(np.degrees(np.arctan2(ahead[:, 1] - eye[1], ahead[:, 2] - eye[2])).max())
        print(f'MEASURE {name}: nearest to the rider\'s body and head {near * 100:.0f} cm; highest thing straight ahead {see:.0f} degrees (below 0 is free); seat {r.seat[1]:.2f} m, shoulder {r.top(r.at("upper_arm_L")[2]):.2f} m')
    for x in ('P', 'F', 'N'):
        os.remove(f'{work}/{one}.{x}.npy')
    P = z['skin.P']
    print(one, len(P), 'corners', len(r.names), 'joints; nose to tail', round(float(np.ptp(P[:, 2])), 2), 'm, highest', round(float(P[:, 1].max()), 2), 'lowest', round(float(P[:, 1].min()), 3), 'widest', round(float(np.ptp(P[:, 0])), 2))
