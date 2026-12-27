# SPDX-License-Identifier: MIT
"""The whole fox in grey with its hair: whole.py WORK BUILD [view ...]. One animal for every picture: the skin coarse on the body, fine on head and paws, one coat over all of it.
Writes WORK/whole.npz (and WORK/ridden.npz: saddle pad, rider, the hair under them pressed flat) and WORK/shots.json for draw.py.
Views: side front34 back34 paw tail legs ridden front rider bare. PER: hairs a square metre where the density is 1."""
import json
import os
import sys
from concurrent.futures import ThreadPoolExecutor

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import bodycoat
import coat
import head as H2
import shapes
import skins
from beast import seat_move
from head import ramp

work, name = sys.argv[1], sys.argv[2]
want = sys.argv[3:] or ['side', 'front34', 'back34', 'paw', 'tail', 'ridden']
PER, BODY_CELL, FINE = int(os.environ.get('PER', 200000)), float(os.environ.get('BODY', .0070)), float(os.environ.get('CELL', .0038))
REF = os.environ.get('REF')
c = shapes.body(name)
c.splits = shapes.SPLITS
r, L = c.rig, c.L
M0 = r.pose()


# ---- the skin in pieces: a box round the head and one round each left paw are fine, the rest coarse
def box_head():
    mid, half = c.H(0, -.02, .50), np.array([.40, .46, .62]) * L
    return mid - half, mid + half


def box_foot(f):
    o = f['o'] + f['u'] * .055
    return o - (.145, .02, .22), o + (.145, .17, .20)


boxes = [box_head()] + [box_foot(f) for f in c.feet]
flip = lambda b: (b[0] * (-1, 1, 1) * (1, 1, 1), b[1] * (-1, 1, 1))          # noqa: E731


def inside(Q, b, by=0.):
    lo, hi = np.minimum(*b) + by, np.maximum(*b) - by
    return np.all((Q > lo) & (Q < hi), axis=1)


jobs = [('body', BODY_CELL, None), ('flow', .014, None)] + [('head', FINE, boxes[0])] + [(f'foot{i}', .0032, b) for i, b in enumerate(boxes[1:])]
with ThreadPoolExecutor(4) as pool:
    got = dict(zip([j[0] for j in jobs], pool.map(lambda j: skins.forge(c, work, j[0], M0, j[1], *(j[2] or (None, None)), labels=j[0] == 'head'), jobs)))
pieces = []
bodycoat.flow(c, *got['flow'][:2])
P, F, D = got['body']
mid = P[F].mean(1)
keep = np.ones(len(F), bool)
for i, b in enumerate(boxes):
    keep &= ~inside(mid, b, .016)
    if i:
        keep &= ~inside(mid, flip(b), .016)
pieces.append((P, F[keep], D))
P, F, D = got['head']
pieces.append((skins.relieve(c, P, F, D), F[inside(P[F].mean(1), boxes[0], .0148)], D))
for i, b in enumerate(boxes[1:]):
    P, F, D = got[f'foot{i}']
    F = F[inside(P[F].mean(1), b, .0148)]
    pieces += [(P, F, D), (P * (-1, 1, 1), F[:, ::-1], D)]
o, PP, FF, DD = 0, [], [], []
for P, F, D in pieces:
    used, G = np.unique(F, return_inverse=True)
    PP.append(P[used]), FF.append(G.reshape(-1, 3) + o), DD.append(D[used])
    o += len(used)
P, F, D = np.concatenate(PP), np.concatenate(FF), np.concatenate(DD)
print('skin', len(P), 'corners', len(F), 'triangles')
skins.mouthline(c, *pieces[1])
q = coat.strands(c, P, F, D, dict(per=PER), places=bodycoat.fields) if PER else None
C = skins.colours(c, P, F, D).astype('f4')
w_ = ramp(.62 - P[:, 1], 0, .25)[:, None]
C = (C * (1 - w_) + np.array([.42, .405, .375]) * w_).astype('f4')          # under the legs' short hair the skin shows through: as light as the hair
COATS = os.environ.get('COAT', '').split()          # painted coats (paint.py): one file of colours each beside whole.npz
seat = r.seat


def pad():
    """A fitted pad saddle, only for size: the body's own skin lifted off, thicker at the seat's two ends, and a girth."""
    p, f, _ = pieces[0]
    n, _ = coat.normals(p, f)
    x, y, z = p.T
    dz = z - seat[2]
    edge = np.minimum.reduce([ramp(.34 - np.abs(dz + .02), 0, .02), ramp(y - 1.40 - .06 * np.clip(np.abs(dz) / .34, 0, 1) ** 4, 0, .02)])
    top = ramp(y, 1.58, 1.72)
    seat_ = np.minimum.reduce([ramp(.30 - np.abs(dz + .02), 0, .05), ramp(y - 1.52, 0, .05)])
    h = .040 + seat_ * (.022 + .105 * top * np.exp(-((dz + .27) / .055) ** 2) + .085 * top * np.exp(-((dz - .23) / .045) ** 2))
    girth = ramp(.045 - np.abs(dz - .13), 0, .008) * (y < 1.46)
    h = np.where(edge > 0, h * edge - .02 * (1 - edge), np.where(girth > 0, .050 * girth - .01, -1))
    ok = np.all(h[f] > -.03, axis=1)
    used, g = np.unique(f[ok], return_inverse=True)
    return (p + n * h[:, None])[used], g.reshape(-1, 3)


def scene(tag, ridden=False):
    z = {'foxskin.P': P.astype('f4'), 'foxskin.F': F.astype('i4'), 'foxskin.C': C}
    if q is not None:
        t = q
        if ridden:
            R = q['root']
            under = ramp(.40 - np.abs(R[:, 2] - seat[2] + .02), 0, .06) * ramp(R[:, 1], 1.32, 1.40)
            under = np.maximum(under, ramp(.07 - np.abs(R[:, 2] - seat[2] - .13), 0, .03) * (R[:, 1] < 1.45) * (R[:, 1] > .95))
            t = dict(q, long=q['long'] * (1 - .72 * under), lift=q['lift'] * (1 - .92 * under))
        z['hair.X'], z['hair.r'] = coat.lie(t)
    for k, (Pk, Fk) in c.stiff(M0).items():
        z[f'{k}.P'], z[f'{k}.F'] = Pk.astype('f4'), Fk.astype('i4')
    if ridden:
        T = seat_move(c, M0)
        R = np.load(f'{REF}/rider.P.npy') @ T[:3, :3].T + T[:3, 3] + (0, .050, 0)
        R[:, 0] -= np.sign(R[:, 0]) * .085 * ramp(1.78 - R[:, 1], 0, .35)          # the rider sits as on our broad horse: legs drawn in for this narrower back
        z['rider.P'], z['rider.F'] = R.astype('f4'), np.load(f'{REF}/rider.F.npy')
        a, b = pad()
        z['saddle.P'], z['saddle.F'] = a.astype('f4'), b.astype('i4')
    np.savez(f'{work}/{tag}.npz', **z)
    return z


z = scene('whole')
if COATS:
    import paint
    skin_n = coat.normals(P, F)[0]
    ear_P = c.stiff(M0)['earbowl'][0]
    for k in COATS:
        np.savez(f'{work}/whole.{k}.npz', **{'hair.C': paint.strand_colours(c, q, z['hair.X'], k), 'foxskin.C': skins.colours(c, P, F, D, base=paint.skin_colours(c, P, skin_n, k)).astype('f4'), 'earbowl.C': paint.ear_skin(c, ear_P, k).astype('f4'), 'iris': np.array(paint.COATS[k]['iris'], 'f4')})
        print('PAINT', k, 'done')
if q is not None:
    X = z['hair.X']
    tail = X[X[:, 0, 2] < -1.30]
    zz_ = np.arange(-1.0, 1.01, .1)
    print('MEASURE back line with hair, from the croup to the withers:', ' '.join(f'{np.percentile(X[(np.abs(X[:, 0, 2] - z_) < .05) & (np.abs(X[:, 0, 0]) < .12)][:, :, 1], 99):.2f}' for z_ in zz_))
    print(f"MEASURE with hair: height at the shoulder {np.percentile(X[np.abs(X[:, 0, 2] - .7) < .08][:, :, 1], 99.8):.2f} m, nose to tail tip {2.21 - X[:, :, 2].min():.2f} m, tail {tail[:, :, 0].max() - tail[:, :, 0].min():.2f} m wide, lowest {np.percentile(tail[:, :, 1], .1):.2f} m, "
          f"belly {np.percentile(X[(np.abs(X[:, 0, 2] + .25) < .1) & (X[:, 0, 1] > 1.2)][:, :, 1], .2):.2f} m; {len(X)} strands")
print(f"MEASURE skin: seat {seat[1]:.2f} m, shoulder {r.top(.74):.2f} m, elbow {c.q['fore'][1][1]} knee {c.q['hind'][1][1]} hock {c.q['hind'][2][1]} wrist {c.q['fore'][2][1]}, joints {len(r.names)}")
if any(w in want for w in ('ridden', 'rider')):
    scene('ridden', True)
elif 'pad' in want:
    pass

shots = []


def shot(n, look, eye, width, size, scene_='whole', **kw):
    shots.append(dict(name=n, scene=scene_, look=[float(v) for v in look], eye=[float(v) for v in np.asarray(look, float) + np.asarray(eye, float)], width=float(width), size=list(size), horse=None, **kw))


f = c.feet[0]
paw = f['o'] + f['u'] * .06 + (0, .075, 0)
VIEWS = dict(side=((0, 1.27, -.38), (30, 1.2, 0), 6.0, (1920, 1080)), front34=((0, 1.26, .10), (9.5, 2.2, 12.5), 4.7, (1600, 1200)), back34=((0, 1.22, -.62), (10.5, 3.4, -11.0), 4.9, (1600, 1200)),
             front=((0, 1.35, 0), (0, 1.4, 30), 3.0, (1000, 1100)), paw=(paw, (1.35, .80, 2.1), .60, (1400, 1050)), hindpaw=(c.feet[1]['o'] + (0, .16, 0), (2.2, .55, .9), .80, (1400, 1050)),
             pawtop=(paw, (.5, 1.5, 1.6), .50, (1400, 1050)), tail=((0, 1.24, -1.98), (24, 4.5, -5), 2.75, (1600, 1050)), legs=((0, .72, -.12), (26, 1.0, 9), 2.75, (1600, 1100)), hock=((.19, .52, -.80), (20, 1.0, 5), 1.15, (900, 1100)))
for v in want:
    if v in VIEWS:
        shot(v, *VIEWS[v])
    s_ = L / .82          # the head, from the places of headsheet.py; far: as big as on a screen of 1080 lines, 6.5 m away
    if v == 'headside':
        shot(v, c.H(0, .19, .42), (30, 0, 0), 1.85 * s_, (1400, 1150))
    if v == 'headfront':
        shot(v, c.H(0, .25, .42), (0, 2.6, 30), 1.70 * s_, (1200, 1150))
    if v == 'headthree':
        shot(v, c.H(0, .22, .44), (2.4, .45, 3.2), 1.80 * s_, (1400, 1150))
    if v == 'face':          # large, for the sheet
        shot(v, c.H(.02, .235, .40), (2.4, .45, 3.2), 2.30 * s_, (2400, 1500))
    for place in ('snow', 'dusk'):          # on a snowfield under a blue sky, and after sunset
        if v == place:
            shot(place, (0, 1.12, -.25), (9.5, .9, 9.5), 6.4, (1920, 1080), place=place)
        if v == place + 'face':
            shot(place + 'face', c.H(.02, .20, .36), (2.4, .35, 3.2), 2.30 * s_, (1920, 1080), place=place)
    if v == 'far':
        shot(v, (0, 1.25, -.30), (4.2, 1.9, -6.0), 6.2, (900, 560))
    for v_, d_ in (('m4', 4.), ('m10', 10.)):          # what a player sees from 4 and from 10 metres away: a guess at the game's camera, 90 degrees across 1920 lines
        if v in (v_, v_ + 'horse'):
            e_ = np.array([.80, 0, .60]) * d_ + (0, .55, 0)
            shot(v, (0, 1.20, -.45), e_, 7.0, (int(1920 * 7.0 / (2 * d_)), int(1920 * 3.6 / (2 * d_))), **(dict(only='horse') if v != v_ else {}))
            if v != v_:
                shots[-1]['horse'] = [0, 0, 0]
    if v == 'ridden':
        shot('ridden', (0, 1.42, -.30), (26, 3.5, 11), 5.9, (1920, 1150), 'ridden')
    if v == 'beside':          # with our horse, ahead of it: legs and feet at one scale
        shot('beside', (0, 1.25, 1.9), (30, 1.2, 0), 10.2, (2600, 1000), hide=['horserider'])
        shots[-1]['horse'] = [0, 0, 4.6]
    if v == 'riderfront':
        shot('riderfront', (0, 1.55, 0), (5, 2.0, 22), 3.4, (1100, 1100), 'ridden')
    if v == 'bare':
        for k in ('side', 'front34', 'legs'):
            shot('bare-' + k, *VIEWS[k], hide=['hair'])
    if v == 'barepaw':
        shot('bare-paw', *VIEWS['paw'], hide=['hair'])
        shot('bare-pawtop', *VIEWS['pawtop'], hide=['hair'])
if COATS:          # every view in every coat
    shots = [dict(t, name=f"{k}-{t['name']}", coat=k) for k in COATS for t in shots]
json.dump(shots, open(f'{work}/shots.json', 'w'))
