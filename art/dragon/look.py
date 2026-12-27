# SPDX-License-Identifier: MIT
"""The pieces of the half net in colours, from the side, from above and from the front: look.py <folder> <picture>. And of every piece: triangles, size, rims, holes."""
import os, sys
import numpy as np
import OpenImageIO as oiio
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
W, out = sys.argv[1:3]; P, F, fc = np.load(f'{W}/P.npy').astype(float), np.load(f'{W}/F.npy').astype(int), np.load(f'{W}/charts.npy'); T = P[F]; ar = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) / 2; ce = T.mean(1); rng = np.random.default_rng(3); col = rng.uniform(.15, 1, (64, 3)); col[:20] = [(.2, .2, .2), (.75, .55, .35), (.35, .6, .85), (.5, .8, .4), (.9, .35, .3), (.95, .8, .3), (.8, .3, .7), (.4, .3, .8), (.3, .8, .75), (.9, .6, .7), (.6, .45, .2), (.55, .65, .55)] + [tuple(c) for c in col[12:20]]
print('NET', len(P), 'corners', len(F), 'triangles', 'area %.1f' % ar.sum())
for k in np.unique(fc):
    m = fc == k; f = F[m]; e = np.sort(np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1); u, c = np.unique(e, axis=0, return_counts=True); r = u[c == 1]; up = {}
    def top(x):
        while up.setdefault(x, x) != x: up[x] = up[up[x]]; x = up[x]
        return x
    for a, b in r: up[top(int(a))] = top(int(b))
    lp = {}
    for a, b in r: lp.setdefault(top(int(a)), []).append(np.linalg.norm(P[a] - P[b]))
    x = len(np.unique(f)) - len(u) + len(f); print('PIECE', k, 'triangles', len(f), 'area %.1f' % ar[m].sum(), 'edge %.3f' % np.sqrt(ar[m].mean() * 2.3), 'euler', x, 'thrice', int((c > 2).sum()), 'rims', sorted((round(float(sum(v)), 2) for v in lp.values()), reverse=True)[:8], 'box', T[m].min((0, 1)).round(2), T[m].max((0, 1)).round(2))
def view(a, b, d, w=1500, lo=None, hi=None):
    n = 24; r1, r2 = rng.uniform(0, 1, (2, len(F), n)); f = r1 + r2 > 1; r1[f], r2[f] = 1 - r1[f], 1 - r2[f]; q = (T[:, None, 0] + r1[..., None] * (T[:, None, 1] - T[:, None, 0]) + r2[..., None] * (T[:, None, 2] - T[:, None, 0])).reshape(-1, 3); c = np.repeat(fc, n); nn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-12; sh = np.repeat(.45 + .55 * np.abs(nn @ np.array([.4, .75, .5])), n); L = lo if lo is not None else q.min(0); H = hi if hi is not None else q.max(0); s = (w - 20) / (H[a] - L[a]); h = int((H[b] - L[b]) * s) + 20; x = ((q[:, a] - L[a]) * s + 10).astype(int); y = (h - 10 - (q[:, b] - L[b]) * s).astype(int); ok = (x >= 0) & (x < w) & (y >= 0) & (y < h); o = np.argsort(q[ok, abs(d)] * (1 if d >= 0 else -1), kind='stable'); I = np.ones((h, w, 3)) * .08; I[y[ok][o], x[ok][o]] = (col[c] * sh[:, None])[ok][o]; return I
A = view(2, 1, 0); hd = fc == 4; lo, hi = T[hd].min((0, 1)) - 3, T[hd].max((0, 1)) + .4; B = view(2, 1, 0, 1500, lo, hi);
D = view(0, 2, 1, 1500); im = np.vstack([A, B, D]); im = (np.clip(im, 0, 1) * 255).astype('uint8'); o = oiio.ImageOutput.create(out); o.open(out, oiio.ImageSpec(im.shape[1], im.shape[0], 3, 'uint8')); o.write_image(np.ascontiguousarray(im)); o.close()
k = fc == 2; q = np.linspace(T[k][:, :, 2].min(), T[k][:, :, 2].max(), 14)
for a, b in zip(q[:-1], q[1:]): z = k & (ce[:, 2] >= a) & (ce[:, 2] < b); c = ce[z]; print('NECK z %.2f..%.2f' % (a, b), 'triangles', int(z.sum()), 'area %.2f' % ar[z].sum(), 'x %.2f..%.2f y %.2f..%.2f' % (c[:, 0].min(), c[:, 0].max(), c[:, 1].min(), c[:, 1].max()) if z.any() else '')
