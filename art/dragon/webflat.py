# SPDX-License-Identifier: MIT
"""Lays the skins of wings and tail flat on one picture: webflat.py <folder>. Every panel is a fan that opens towards its free edge; it becomes a trapeze with one upright side, its brother from the other
wing turned round fills the rest of a rectangle, and the rectangles are cut out of the square like panes. (forge web allows for the slight stretching this costs.)"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wing
W = sys.argv[1]; P, F, T = np.load(f'{W}/web.P.npy').astype(float), np.load(f'{W}/web.F.npy'), np.load(f'{W}/web.att.npy').astype(float); pan, side = T[:, 2].round().astype(int), T[:, 3] > .5; GAP = .0013; SH = {}
for k in range(9):                                                                       # how long and how wide each panel is
    i = np.where((pan == k) & ~side)[0]; nu, nv = wing.GRID[k] if k < 5 else wing.VANE; G = P[i].reshape(nu, nv, 3); st = np.linalg.norm(np.diff(G, axis=0), axis=2).mean(1); y = np.r_[0, np.cumsum(st)]; L = y[-1]; y = y / L; w = np.linalg.norm(np.diff(G, axis=1), axis=2).sum(1); b, a = np.polyfit(y, w, 1, w=np.maximum(w, .2) ** .5); m = max(w.max(), .1); a, b = max(a, .10 * m), max(a + b, .10 * m); SH[k] = (nu, nv, y, L, a, b)
box = {k: (SH[k][4] + SH[k][5], SH[k][3]) for k in range(5)}; box['v'] = (sum(SH[k][4] + SH[k][5] for k in range(5, 9)), max(SH[k][3] for k in range(5, 9))); keys = list(box); area = {k: w * h * (1.25 if k == 'v' else 1.) for k, (w, h) in box.items()}; rng = np.random.default_rng(5); best = None


def cut(ks, x, y, w, h, out):
    if len(ks) == 1: out[ks[0]] = (x, y, w, h); return
    n = rng.integers(1, len(ks)); s = sum(area[k] for k in ks[:n]) / sum(area[k] for k in ks)
    if rng.random() < .5: cut(ks[:n], x, y, w * s, h, out); cut(ks[n:], x + w * s, y, w * (1 - s), h, out)
    else: cut(ks[:n], x, y, w, h * s, out); cut(ks[n:], x, y + h * s, w, h * (1 - s), out)


for _ in range(60000):
    o = {}; cut([keys[i] for i in rng.permutation(len(keys))], 0., 0., 1., 1., o); c = {k: [abs(np.log(z * box[k][1] / box[k][0])) for z in (o[k][2] / o[k][3], o[k][3] / o[k][2])] for k in keys}; e = max(min(v) for v in c.values()) + .2 * np.mean([min(v) for v in c.values()])
    if best is None or e < best[0]: best = (e, o, {k: v[1] < v[0] for k, v in c.items()})
_, o, turned = best; uv = np.zeros((len(P), 2)); print('PANES stretched at most %.2f' % np.exp(max(abs(np.log((o[k][3] / o[k][2] if turned[k] else o[k][2] / o[k][3]) * box[k][1] / box[k][0])) for k in keys)), {k: tuple(round(float(x), 2) for x in v) for k, v in o.items()})
for k in range(9):
    nu, nv, y, L, a, b = SH[k]; r = o[k if k < 5 else 'v']; w, h = (r[3], r[2]) if turned[k if k < 5 else 'v'] else (r[2], r[3]); x0, w1 = 0., w
    if k >= 5: tot = [SH[j][4] + SH[j][5] for j in range(5, 9)]; x0, w1 = w * sum(tot[:k - 5]) / sum(tot), w * tot[k - 5] / sum(tot)
    for s in (False, True):
        i = np.where((pan == k) & (side == s))[0]; v = np.tile(np.linspace(0, 1, nv), nu); Y = np.repeat(y, nv); lw = (a + (b - a) * Y) / (a + b) * w1; X = GAP + v * (lw - 2 * GAP); Q = np.c_[X, GAP + Y * (h - 2 * GAP)]; t = F[np.isin(F[:, 0], i)]
        if s: Q = (w1, h) - Q
        q = np.zeros((len(P), 2)); q[i] = Q; d = (q[t[:, 1]] - q[t[:, 0]])[:, 0] * (q[t[:, 2]] - q[t[:, 0]])[:, 1] - (q[t[:, 1]] - q[t[:, 0]])[:, 1] * (q[t[:, 2]] - q[t[:, 0]])[:, 0]
        if d.sum() < 0: X = GAP + (1 - v) * (lw - 2 * GAP); Q = np.c_[X, Q[:, 1] if not s else h - Q[:, 1]]; Q = (w1, h) - Q if s else Q
        Q = Q + (x0, 0); uv[i] = np.c_[r[0] + r[2] - Q[:, 1], r[1] + Q[:, 0]] if turned[k if k < 5 else 'v'] else Q + (r[0], r[1])
t = uv[F]; a = ((t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1]) - (t[:, 1, 1] - t[:, 0, 1]) * (t[:, 2, 0] - t[:, 0, 0])) / 2; s = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) / 2
np.save(f'{W}/web.vuv.npy', uv.astype('f4')); np.save(f'{W}/web.uv.npy', np.ascontiguousarray(t.reshape(-1, 6), 'f4')); d = 4096 * np.sqrt(np.abs(a) / s); print('WEBFLAT used %.2f, pixels per metre at 4096: %.0f (%.0f to %.0f), turned over %d' % (np.abs(a).sum(), 4096 * np.sqrt(np.abs(a).sum() / s.sum()), *np.percentile(d, (5, 95)), (a <= 0).sum()), 'range', uv.min(0).round(3), uv.max(0).round(3))
