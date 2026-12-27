# SPDX-License-Identifier: MIT
"""The net laid flat and made ready for the bake: flat.py <folder> charts | ready.
charts: cuts the half net into pieces and slits them (charts.npy, slits.npy, cuts.json) for `forge flat`, which lays them flat, and pack.py. ready: after those and `forge raise`: the corners' places on the pictures for both sides, raised places, directions, tangents, and the corners as they go into the file (one per place on the picture)."""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt
from net import Net
from seams import slits
W, step = sys.argv[1:3]
HEAD, BODY = 0, 1
SHARE = tuple(range(6, 24))                             # the limbs' and the mouth's left and right sides use one place on the picture together
CUTS = {2: (None, .84, HEAD), 4: (None, 2.1, HEAD), 5: (None, 1.8, HEAD), 6: (None, 1.2, HEAD), 7: (None, 1.2, HEAD), 1: ((0, -1, 0), 1., BODY), 3: (None, .85, BODY), 8: ((0, -1, 0), 1., BODY), 9: ((0, -1, 0), 1.25, BODY), 10: ((-1, 0, -.3), 1.1, BODY), 11: ((0, -1, 0), 1.6, BODY), **{k: ((0, -1, 0), 1.6, BODY) for k in (12, 13, 14, 15)}, **{k: ((0, -1, 0), .80, BODY) for k in range(16, 24)}}
if step == 'charts':
    c = sculpt.dragon(); P, F, N, lab = (np.load(f'{W}/{k}.npy') for k in ('n.P', 'n.F', 'n.N', 'lab')); net = Net(P / c.size, F, N, c.rig, lab / c.size, c.q); net.bones(); fc = net.charts()
    for k in 'PFN': np.save(f'{W}/{k}.npy', np.load(f'{W}/n.{k}.npy'))
    np.save(f'{W}/charts.npy', fc.astype('i4')); np.save(f'{W}/slits.npy', slits(P.astype(float), F.astype(int), N.astype(float), fc, {k: v[0] for k, v in CUTS.items()})); json.dump({str(k): dict(cut=v[0], density=v[1], sheet=v[2], share=k in SHARE) for k, v in CUTS.items()}, open(f'{W}/cuts.json', 'w')); print('CHARTS', {int(k): int((fc == k).sum()) for k in np.unique(fc)}); sys.exit()
uv = np.load(f'{W}/uv.npy'); sheet = np.load(f'{W}/sheet.npy'); P, F, N = (np.load(f'{W}/w.{k}.npy').astype(float) for k in 'PFN'); F = F.astype(int); up = np.load(f'{W}/up.npy'); UV = np.concatenate([uv[0], uv[1][:, ::-1]]).astype(float); SH = np.tile(sheet, 2); R = P + N * (up * .92)[:, None]; m = len(F)
rows = lambda X: X / np.maximum(np.linalg.norm(X, axis=1, keepdims=True), 1e-12)
fn = np.cross(R[F[:, 1]] - R[F[:, 0]], R[F[:, 2]] - R[F[:, 0]]); LN = np.stack([sum(np.bincount(F[:, k], fn[:, j], len(P)) for k in range(3)) for j in range(3)], 1); LN = rows(LN)
e1, e2 = R[F[:, 1]] - R[F[:, 0]], R[F[:, 2]] - R[F[:, 0]]; d1, d2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]; det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; sg = np.where(det < 0, -1., 1.); T = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * sg[:, None]
key = np.c_[F.ravel(), np.repeat(SH, 3), np.round(UV.reshape(-1, 2) * 65536).astype(int), np.repeat(sg > 0, 3)]; _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); TV = np.stack([np.bincount(inv, np.repeat(rows(T)[:, j], 3), len(first)) for j in range(3)], 1); vid = F.ravel()[first]; n = LN[vid]; TV -= n * np.einsum('ij,ij->i', TV, n)[:, None]; bad = np.linalg.norm(TV, axis=1) < 1e-6; TV[bad] = np.cross(n[bad], (.3, .5, .8)); TV = rows(TV); s = np.repeat(sg, 3)[first]; T4 = np.c_[TV, s]
sv = lambda k, x, t='f4': np.save(f'{W}/{k}.npy', np.ascontiguousarray(x, t)); sv('b.uv', UV.reshape(m, 6)); sv('b.sheet', SH, 'i4'); fc = np.load(f'{W}/charts.npy'); BK = SH.copy(); BK[len(fc):][np.isin(fc, SHARE)] = 9; sv('b.bake', BK, 'i4'); sv('b.T', T4[inv].reshape(m, 12)); sv('b.LN', LN); sv('b.P', R); np.savez(f'{W}/file.npz', P=R[vid].astype('f4'), N=n.astype('f4'), T=T4.astype('f4'), uv=UV.reshape(-1, 2)[first].astype('f4'), vid=vid.astype('i4'), F=inv.reshape(m, 3).astype('i4'), sheet=SH.astype('i4')); H = len(fc); ar = np.linalg.norm(fn[:H], axis=1); dn = np.sqrt(np.abs(det[:H]) / np.maximum(ar, 1e-12)) * 4096; [print('CHART', k, 'triangles', int((fc == k).sum()), 'area %.1f' % (ar[fc == k].sum() / 2), 'pixels per metre at 4096: %.0f (%.0f to %.0f)' % tuple(np.percentile(dn[fc == k], (50, 5, 95))), 'turned over', int(min((det[:H][fc == k] < 0).sum(), (det[:H][fc == k] > 0).sum())), 'flat', int((np.abs(det[:H][fc == k]) < 1e-12).sum())) for k in np.unique(fc)]; print('READY', len(P), 'corners,', len(first), 'in the file,', m, 'triangles, turned over', int((det < 0).sum()), 'flat ones', int((np.abs(det) < 1e-12).sum()), 'raised by', up.min().round(4), up.max().round(4))
