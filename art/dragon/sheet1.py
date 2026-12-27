# SPDX-License-Identifier: MIT
"""Four ideas for the dragon as black shapes and in plain clay: python sheet1.py <work> <ref> <out>   writes the clay files and the list for `forge look`."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import heads, shape, poses, membrane
from rig import Rig, A
from clayfile import Clay

work, ref, out = sys.argv[-3:]; names = os.environ.get('LOOKS', 'plunger,bull,heron,viper').split(','); cell = os.environ.get('CELL', '.016'); jobs, list_ = [], []; COL = dict(horn=(.30, .27, .22), claw=(.10, .09, .085), tooth=(.72, .66, .52), eye=(.55, .30, .05)); os.makedirs(f'{work}/s1', exist_ok=True)


def person():
    r = Rig(); r.add('root', None, (0, 0, 0), (0, 0, 1)); c = Clay(r); a = lambda P, R, k=.05, **w: c.add(P, R, k=k, n=0, **w)
    a([(0, .98, 0), (0, 1.18, 0), (0, 1.42, 0)], [.15, .13, .155]); a([(0, 1.45, 0), (0, 1.60, .01)], [.08, .06]); a([(0, 1.66, .02), (0, 1.72, .02)], [.075, .09], .02); a([(.10, .95, 0), (.12, .50, .01), (.12, .09, -.01)], [.10, .065, .045]); a([(.12, .05, -.02), (.13, .035, .14)], [.05, .04]); a([(.19, 1.42, 0), (.27, 1.13, -.02), (.29, .86, .06)], [.065, .05, .038]); a([(.29, .84, .06), (.29, .74, .08)], [.04, .03]); return c


person().write(f'{work}/s1/man.txt'); jobs.append(('man', '.012', 1)); np.save
def shift(name, src, d): P = np.load(f'{ref}/{src}.P.npy') + A(d, 'f4'); np.save(f'{work}/s1/{name}.P.npy', P.astype('f4')); np.save(f'{work}/s1/{name}.F.npy', np.load(f'{ref}/{src}.F.npy').astype('i4'))
for n in names:
    q = shape.measure(n); c = shape.body(q); r = c.rig; X = {}
    for pn in ('stand', 'fly', 'bow'):
        M = getattr(poses, pn)(r, q); k = f'{n}_{pn}'; c.write(f'{work}/s1/{k}.txt', M); jobs.append((k, cell if pn != 'bow' else '.012', 0)); P, F = membrane.rough(c, q, M)
        if q.get('vane'): p2, f2 = membrane.vane(c, q, M); F = np.vstack([F, f2 + len(P)]); P = np.vstack([P, p2])
        np.save(f'{work}/s1/{k}_m.P.npy', P.astype('f4')); np.save(f'{work}/s1/{k}_m.F.npy', F.astype('i4')); L = [f'mesh {work}/s1/{k}.P.npy {work}/s1/{k}.F.npy .36 .34 .31 0', f'mesh {work}/s1/{k}_m.P.npy {work}/s1/{k}_m.F.npy .34 .25 .20 1']
        for kd, (P, F) in c.stiff(M).items(): np.save(f'{work}/s1/{k}_{kd}.P.npy', P.astype('f4')); np.save(f'{work}/s1/{k}_{kd}.F.npy', F.astype('i4')); L.append(f'mesh {work}/s1/{k}_{kd}.P.npy {work}/s1/{k}_{kd}.F.npy %g %g %g 0' % COL[kd])
        hd = poses.at(r, M, 'head'); X[pn] = (L, hd, M)
        if pn == 'stand': low = min(poses.at(r, M, f'toe2_3_{s}', r.tip[r.i(f'toe2_3_{s}')])[1] for s in 'LR'); print('POSE', n, 'head', hd.round(2), 'shoulder', poses.at(r, M, 'wing_arm_L').round(2), 'toe', round(low, 2), 'joints', len(r.names))
    list_ += ['scene'] + X['stand'][0]; hd = X['stand'][1]; shift(f'{n}_horse', 'horse', (3.6, 0, hd[2] - 2.6)); shift(f'{n}_rider', 'rider', (3.6, 0, hd[2] - 2.6)); list_ += [f'mesh {work}/s1/{n}_horse.P.npy {work}/s1/{n}_horse.F.npy .28 .20 .14 0', f'mesh {work}/s1/{n}_rider.P.npy {work}/s1/{n}_rider.F.npy .20 .24 .30 0']
    list_ += [f'cam {out}/{n}_side.npy 900 600 46 3.6 -1.4 0 3.6 -1.4 25.5 black 0', f'cam {out}/{n}_clay.npy 900 600 15.5 2.4 19.5 1.0 3.1 0.2 37 clay 24']
    list_ += ['scene'] + X['fly'][0] + [f'cam {out}/{n}_fly.npy 900 600 6 -34 15 0 3.4 -1.6 40 black 0']
    list_ += ['scene'] + X['bow'][0]; hd = X['bow'][1]; f = poses.at(r, X['bow'][2], 'head', r.tip[r.i('head')]); man = f + (.95, 0, -.75); list_ += [f'xform man {man[0]:.3f} 0 {man[2]:.3f}']; np.save(f'{work}/s1/{n}_man.npy', man.astype('f4')); list_[-1] = f'mesh {work}/s1/{n}_man.P.npy {work}/s1/man.F.npy .20 .24 .30 0'; m = A((.25, 1.25, (hd[2] + f[2]) / 2 - .1)); list_ += [f'cam {out}/{n}_head.npy 1200 800 {m[0]+6.4:.3f} {m[1]+.55:.3f} {m[2]+5.2:.3f} {m[0]:.3f} {m[1]:.3f} {m[2]:.3f} 36 clay 32']
open(f'{work}/s1/look.txt', 'w').write('\n'.join(list_) + '\n'); open(f'{work}/s1/jobs.txt', 'w').write('\n'.join(' '.join(map(str, j)) for j in jobs) + '\n')
open(f'{work}/s1/men.txt', 'w').write('\n'.join(names) + '\n')
