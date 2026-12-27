# SPDX-License-Identifier: MIT
"""The grey sculpt of one build, for the sheet: grey.py WORK BUILD [view ...]. Writes WORK/<view>.npz and WORK/shots.json for draw.py. Views: full head gape paw leg tail."""
import json
import os
import subprocess
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import locks
import shapes
from beast import seat_move

work, name = sys.argv[1], sys.argv[2]
want = sys.argv[3:] or ['full', 'head', 'gape', 'paw', 'leg', 'tail']
REF = os.environ.get('REF', 'out/mounts/ref')
c = shapes.body(name)
r, L = c.rig, c.L
M0 = r.pose()


def skin(tag, M, cell, box=None):
    c.write(f'{work}/{tag}.txt', M)
    more = [] if box is None else [f'{v:.4f}' for v in np.r_[box[0], box[1]]]
    subprocess.run([os.environ['FORGE'], 'skin', f'{work}/{tag}.txt', f'{work}/{tag}', f'{cell}', '0', *more], check=True, stdout=subprocess.DEVNULL)
    P, F = np.load(f'{work}/{tag}.P.npy'), np.load(f'{work}/{tag}.F.npy')
    for x in ('P', 'F', 'N'):
        os.remove(f'{work}/{tag}.{x}.npy')
    return P, F


if c.q.get('locks'):
    count = locks.dress(c, *skin('sow', M0, .012))
    print('locks', sum(count.values()), count)

q = c.q
p_, u_ = np.array(q['fore'][3], float), np.array(q['fore'][4], float)
foot = (p_ + u_) / 2 + np.array([0, .04, 0])
hock, hip = np.array(q['hind'][2], float), np.array(q['hind'][0], float)
leg_mid = np.array([hock[0], 0, (hip[2] + hock[2]) / 2 + .05])
tail = np.array([(0, y, z) for y, z in q['tail']], float)
mid = c.H(0, -.16, .25)
half = np.array([.70, .84, 1.05]) * L
BOXES = dict(full=(.0075, None), head=(.0040, (mid - half, mid + half)), gape=(.0040, (mid - half, mid + half)),
             paw=(.0034, (foot - [.19, .13, .21], foot + [.19, .22, .21])),
             leg=(.0045, (np.array([-.02, -.02, hock[2] - .60]), np.array([.55, hip[1] + .10, hip[2] + .85]))),
             tail=(.0065, (np.array([-.34, tail[:, 1].min() - .42, tail[:, 2].min() - .42]), np.array([.34, tail[:, 1].max() + .30, tail[0, 2] + .16]))))
for view in want:
    cell, box = BOXES[view]
    M = shapes.gape(c) if view == 'gape' else M0
    P, F = skin(view, M, cell, box)
    z = {'skin.P': P, 'skin.F': F}
    for k, (Pk, Fk) in c.stiff(M).items():
        if view in ('paw', 'leg'):                                                  # not the other side's paw, floating behind
            Fk = Fk[np.all(Pk[Fk, 0] > 0, axis=1)]
        z[f'{k}.P'], z[f'{k}.F'] = Pk.astype('f4'), Fk.astype('i4')
    if view == 'full':
        T = seat_move(c, M)
        for k in ('saddle', 'rider'):
            Pk = np.load(f'{REF}/{k}.P.npy')
            z[f'{k}.P'], z[f'{k}.F'] = (Pk @ T[:3, :3].T + T[:3, 3]).astype('f4'), np.load(f'{REF}/{k}.F.npy')
    np.savez_compressed(f'{work}/{view}.npz', **z)
    print(view, len(P), 'corners of skin,', sum(len(v) for k, v in z.items() if k.endswith('.F')), 'triangles or quads in all')

# the rider and the ears
seat = r.seat
eye = np.array([0, seat[1] + .92, seat[2] + .10])
ears = max(float(c.moved(c.hang(np.array([p]), 'ear_L'), M0, np.array([p]))[0][0, 1]) for p in [c.H(*q['ear']['tip'])])
print(f'MEASURE seat {seat[1]:.2f} m, shoulder {r.top(r.at("upper_arm_L")[2]):.2f} m, rider eye {eye[1]:.2f} m, ear tips {ears:.2f} m and {2 * c.H(*q["ear"]["tip"])[0]:.2f} m apart, joints {len(r.names)}')

shots = []


def shot(n, scene, look, eye_, width, size, hide=(), **kw):
    shots.append(dict(name=n, scene=scene, look=[float(v) for v in look], eye=[float(v) for v in np.asarray(look) + np.asarray(eye_)], width=float(width), size=list(size), horse=None, hide=list(hide), **kw))


s = L / .82
if 'full' in want:
    shot('full-side', 'full', (0, 1.62, -.42), (30, 1.6, 0), 6.6, (1920, 1240))
    shot('full-front', 'full', (0, 1.66, 0), (0, 1.6, 30), 3.0, (1100, 1240))
    shot('full-three', 'full', (0, 1.55, -.30), (11, 3.6, 14), 5.0, (1600, 1240))
    shot('full-behind', 'full', (0, 1.70, -.55), (-8, 5.0, -17), 4.4, (1600, 1240))
    shot('rider-view', 'full', (0, eye[1] - .42, eye[2] + 2.4), (0, .42, -2.4), 4.2, (1280, 800), hide=['rider'])
if 'head' in want:
    shot('head-side', 'head', c.H(0, .12, .42), (30, 0, 0), 1.75 * s, (1400, 1150))
    shot('head-front', 'head', c.H(0, .16, .42), (0, 2.6, 30), 1.45 * s, (1200, 1150))
    shot('head-three', 'head', c.H(0, .10, .48), (2.4, .45, 3.2), 1.55 * s, (1400, 1150))
    shot('eye', 'head', c.H(.12, .055, .54), (1.4, .30, 2.2), .27 * s, (1000, 750))
    if os.environ.get('DIAG'):
        shot('eye-side', 'head', c.H(.12, .055, .54), (30, 0, 0), .30 * s, (1000, 750))
        shot('root', 'head', c.H(.12, .17, .24), (30, 3.0, 9.0), .62 * s, (1000, 750))
if 'gape' in want:
    shot('mouth', 'gape', c.H(0, -.19, .60), (2.4, .35, 2.6), .92 * s, (1200, 900))
if 'paw' in want:
    shot('paw', 'paw', foot, (1.2, 2.0, 2.2), .50, (1100, 850))
if 'leg' in want:
    shot('leg', 'leg', (hock[0], .72, leg_mid[2] - .02), (30, 1.0, 0), 1.45, (1000, 1200), hide=['rider', 'saddle'])
if 'tail' in want:
    shot('tail', 'tail', (0, float(tail[:, 1].mean()) - .02, float(tail[:, 2].mean()) - .02), (30, 2.0, 0), 2.55, (1400, 1000))
json.dump(shots, open(f'{work}/shots.json', 'w'))
