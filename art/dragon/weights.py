# SPDX-License-Identifier: MIT
"""Which joints move every corner of the net: weights.py <folder> first|last. First: hard weights and how far they shall blend (forge warm spreads them); last: the small helpers (lids, throat, breath) and the four strongest."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt
from net import Net
from rig import A
W, step = sys.argv[1:3]; c = sculpt.dragon(); r, q, Z = c.rig, c.q, c.size; Q = np.load(f'{W}/parts.npz'); src, right = Q['src'], Q['right']
if step == 'first':
    P, F, N, lab = (np.load(f'{W}/{k}.npy') for k in ('n.P', 'n.F', 'n.N', 'lab')); net = Net(P / Z, F, N, r, lab / Z, q); H = net.bones(); H = H[src]; H[right] = c.right(H[right]); np.save(f'{W}/w0.npy', H.astype('f4')); np.save(f'{W}/reach.npy', (net.reach()[src] * Z).astype('f4')); sys.exit()
H = np.load(f'{W}/w1.npy').astype(float); U = np.load(f'{W}/w.P.npy') / Z; L = Q['loc'][src]; part = Q['part'][src]; B = np.abs(U) * (1, 0, 0) + U * (0, 1, 1); g = lambda d, rad: np.exp(-(d / rad) ** 2); dist = lambda n: np.linalg.norm(B - np.abs(r.at(n)) * (1, 0, 0) - r.at(n) * (0, 1, 1), axis=1); sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def give(name, w):
    global H
    for nm, m in ((name, ~right), (name[:-1] + 'R', right)) if name.endswith('_L') else ((name, np.ones(len(U), bool)),): k = np.where(m & (w > .004))[0]; H[k] *= (1 - w[k])[:, None]; H[k, r.i(nm)] += w[k]
E, o, f, u, er = c.eye; e = (L - E) / er; d = np.linalg.norm(e, axis=1); du = e @ u; ring = sm(2.0, 1.25, d) * (part >= 8); give('eyelid_upper_L', ring * sm(.02, .35, du) * .92); give('eyelid_lower_L', ring * sm(.0, -.35, du) * .80); give('lip_corner_L', .6 * g(np.linalg.norm(L - A((.27, -.10, .39)), axis=1), .11))
under = sm(.1, -.5, np.load(f'{W}/w.N.npy')[:, 1]) * np.isin(part, (1, 2, 8, 9)); give('throat_1', .60 * g(dist('throat_1') - .1, .36) * under); give('throat_2', .60 * g(dist('throat_2') - .1, .38) * under); give('throat_3', .60 * g(dist('throat_3') - .1, .40) * under)
b = np.isin(part, (1, 6)); T = A(q['trunk'], float); w = np.interp(U[:, 2], T[:, 0], T[:, 3]); a = r.at('ribs_L'); give('ribs_L', .60 * b * g(U[:, 2] - a[2], .85) * g(U[:, 1] - a[1], .75) * sm(.35, .8, B[:, 0] / w) * (B[:, 0] < w * 1.25)); a = r.at('belly'); give('belly', .55 * b * g(U[:, 2] - a[2], .75) * sm(a[1] + .2, a[1] - .5, U[:, 1]) * (B[:, 0] < w * 1.1))
k = np.argpartition(-H, 4, axis=1)[:, :4]; w = np.take_along_axis(H, k, 1); lost = 1 - w.sum(1) / H.sum(1); w /= w.sum(1, keepdims=True); np.save(f'{W}/w.joints.npy', k.astype('i4')); np.save(f'{W}/w.weights.npy', w.astype('f4')); print('WEIGHTS', len(k), 'corners', len(np.unique(k[w > .01])), 'joints used, dropped at most %.3f, on the mean %.4f' % (lost.max(), lost.mean()))
