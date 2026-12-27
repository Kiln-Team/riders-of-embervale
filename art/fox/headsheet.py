# SPDX-License-Identifier: MIT
"""The head alone, in grey, with its hair: headsheet.py WORK BUILD [view ...]. Writes WORK/head.npz, WORK/gape.npz and WORK/shots.json for draw.py. Views: side front three eye mouth rider."""
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import coat
import head as H2
import shapes
import skins

work, name = sys.argv[1], sys.argv[2]
want = sys.argv[3:] or ['side', 'front', 'three', 'eye', 'mouth', 'rider']
CELL, HAIR = float(os.environ.get('CELL', .0036)), int(os.environ.get('HAIR', 1200000))
c = shapes.body(name)
r, L = c.rig, c.L
mid, half = c.H(0, -.14, .30), np.array([.66, .80, .96]) * L
jaw_i = r.i('jaw')


def skin(tag, M):
    P, F, D = skins.forge(c, work, tag, M, CELL, mid - half, mid + half)
    return skins.relieve(c, P, F, D, None if tag == 'head' else M), F, D


M0, MG = r.pose(), shapes.gape(c)
P, F, D = skin('head', M0)
skins.mouthline(c, P, F, D)
q = coat.strands(c, P, F, D, HAIR)


def scene(tag, M, P_, F_, D_):
    X, rad = coat.lie(q, None if M is None else M[jaw_i])
    C = skins.colours(c, P_, F_, D_, M)
    z = {'foxskin.P': P_.astype('f4'), 'foxskin.F': F_.astype('i4'), 'foxskin.C': C.astype('f4'), 'hair.X': X, 'hair.r': rad}
    for k, (Pk, Fk) in c.stiff(M0 if M is None else M).items():
        Fk = Fk[np.all(Pk[Fk, 1] > mid[1] - half[1], axis=1)]          # not the paws
        if len(Fk):
            z[f'{k}.P'], z[f'{k}.F'] = Pk.astype('f4'), Fk.astype('i4')
    np.savez(f'{work}/{tag}.npz', **z)
    print(tag, len(P_), 'corners of skin,', len(X), 'strands')


scene('head', None, P, F, D)
if 'mouth' in want:
    Pg, Fg, Dg = skin('gape', MG)
    scene('gape', MG, Pg, Fg, Dg)

seat = r.seat
eye = np.array([0, seat[1] + .92, seat[2] + .10])
e = c.ear
tip = e['surf'](np.array([1.0]), 0.)[0][0]
print(f'MEASURE head {L:.2f} m long; snout {(H2.NOSE[2] - H2.EYE[2]) * H2.SNOUT / (.5 + (H2.NOSE[2] - .5) * H2.SNOUT):.2f} of it; rider eye {eye[1]:.2f} m, ear tips {tip[1]:.2f} m, {2 * tip[0]:.2f} m apart; joints {len(r.names)}')

shots = []


def shot(n, scene_, look, eye_, width, size, **kw):
    shots.append(dict(name=n, scene=scene_, look=[float(v) for v in look], eye=[float(v) for v in np.asarray(look) + np.asarray(eye_)], width=float(width), size=list(size), horse=None, **kw))


s = L / .82
ex, ey, ez = H2.EYE
if 'side' in want:
    shot('head-side', 'head', c.H(0, .19, .42), (30, 0, 0), 1.85 * s, (1400, 1150))
if 'front' in want:
    shot('head-front', 'head', c.H(0, .25, .42), (0, 2.6, 30), 1.70 * s, (1200, 1150))
if 'three' in want:
    shot('head-three', 'head', c.H(0, .22, .44), (2.4, .45, 3.2), 1.80 * s, (1400, 1150))
if 'eye' in want:
    shot('eye', 'head', c.H(ex, ey - .005, ez), (1.5, .22, 2.3), .29 * s, (1200, 900))
if 'mouth' in want:
    shot('mouth', 'gape', c.H(0, -.14, .66), (2.4, .35, 2.6), .86 * s, (1200, 900))
if 'rider' in want:
    shot('rider', 'head', (0, eye[1] - .42, eye[2] + 2.4), (0, .42, -2.4), 3.0, (1280, 800))
if 'eyeside' in want:
    shot('eye-side', 'head', c.H(ex, ey, ez), (30, 0, 0), .30 * s, (1000, 750))
if 'mask' in want:          # the outline from the side, to be measured
    shot('mask-side', 'head', c.H(0, .19, .42), (30, 0, 0), 1.85 * s, (1400, 1150), mask=True, hide=['ground'])
if 'bare' in want:          # the skin without its hair, for judging the form
    shot('bare-three', 'head', c.H(0, .10, .48), (2.4, .45, 3.2), 1.55 * s, (1400, 1150), hide=['hair'])
    shot('bare-side', 'head', c.H(0, .12, .42), (30, 0, 0), 1.75 * s, (1400, 1150), hide=['hair'])
json.dump(shots, open(f'{work}/shots.json', 'w'))
json.dump(dict(o=r.head[r.i('head')].tolist(), hy=c.hy.tolist(), hz=c.hz.tolist(), L=float(L)), open(f'{work}/frame.json', 'w'))          # for laying a photograph over the side view
