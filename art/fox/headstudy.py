# SPDX-License-Identifier: MIT
"""The head alone, finely meshed, for looking close: headstudy.py WORK BUILD CELL -> WORK/head.stand.npz, WORK/head.gape.npz and WORK/shots.json for draw.py."""
import json
import os
import subprocess
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import shapes

work, name, cell = sys.argv[1], sys.argv[2], sys.argv[3]
c = shapes.body(name); r = c.rig
for pose, M in (('stand', r.pose()), ('gape', shapes.gape(c))):
    c.write(f'{work}/{pose}.txt', M)
    mid = c.H(0, 0, .52); half = np.array([.34, .46, .62]) * c.L
    box = [f'{v:.4f}' for v in np.r_[mid - half, mid + half]]
    subprocess.run([os.environ['FORGE'], 'skin', f'{work}/{pose}.txt', f'{work}/{pose}', cell, '0', *box], check=True, stdout=subprocess.DEVNULL)
    z = {'skin.P': np.load(f'{work}/{pose}.P.npy'), 'skin.F': np.load(f'{work}/{pose}.F.npy')}
    for k, (P, F) in c.stiff(M).items():
        z[f'{k}.P'], z[f'{k}.F'] = P.astype('f4'), F.astype('i4')
    np.savez_compressed(f'{work}/head.{pose}.npz', **z)
    print(pose, len(z['skin.P']), 'corners in the head box')
L = c.L
q = shapes.Q[name]; p_, u_ = np.array(q['fore'][3], float), np.array(q['fore'][4], float); foot = (p_ + u_) / 2 + np.array([0, .03, 0])
c.write(f'{work}/paw.txt', r.pose())
subprocess.run([os.environ['FORGE'], 'skin', f'{work}/paw.txt', f'{work}/paw', '.0040', '0', *[f'{v:.4f}' for v in np.r_[foot - [.17, .12, .19], foot + [.17, .17, .19]]]], check=True, stdout=subprocess.DEVNULL)
z = {'skin.P': np.load(f'{work}/paw.P.npy'), 'skin.F': np.load(f'{work}/paw.F.npy')}
for k, (P, F) in c.stiff(r.pose()).items():
    z[f'{k}.P'], z[f'{k}.F'] = P.astype('f4'), F.astype('i4')
np.savez_compressed(f'{work}/head.paw.npz', **z)
shots = []
for n, scene, eye, look, width, size in (
        ('head-side', 'stand', (30, 0, 0), (0, -.02, -.04), 1.25, (1100, 820)),
        ('head-front', 'stand', (0, 2.2, 30), (0, -.03, 0), 1.00, (800, 820)),
        ('head-three', 'stand', (2.4, .5, 3.4), (0, -.03, -.02), 1.20, (1000, 820)),
        ('eye', 'stand', (1.4, .35, 2.2), (.095, .0, .02), .26, (900, 640)),
        ('nose', 'stand', (.7, .25, 2.6), (0, -.075, .27), .34, (900, 640)),
        ('gape-side', 'gape', (30, 0, 0), (0, -.14, .08), 1.00, (1100, 820)),
        ('gape-three', 'gape', (2.2, .2, 3.0), (0, -.14, .10), .90, (1100, 820))):
    shots.append(dict(name=n, scene=f'head.{scene}', at='head', eye=eye, look=look, width=width * L / .82, size=size, horse=None))
for n, eye, width in (('paw-three', (1.5, 1.3, 2.4), .50), ('paw-side', (30, 1.5, 0), .50), ('paw-front', (0, 3.0, 30), .46), ('paw-under', (.4, -2.2, 1.6), .46)):
    shots.append(dict(name=n, scene='head.paw', eye=list(foot + np.array(eye, float)), look=list(foot), width=width, size=[900, 700], horse=None, hide=['ground'] if n == 'paw-under' else []))
json.dump(shots, open(f'{work}/shots.json', 'w'))
