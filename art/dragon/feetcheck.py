# SPDX-License-Identifier: MIT
"""Her hind legs against everything near them, over a clip: feetcheck.py <folder of the clips> <clip> [clip ...]. Metres of her model; on her own net (lod1): how near shins, feet and toes come to the tail, to the other leg, to the wings; how far the skin round hip, thigh and knee is stretched or pressed against how she was built, and how many of its triangles are turned over against their neighbours."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pchip, chargefilm as F, standing as S                                                 # noqa: F401
from rig import A

r = S.r; Z = S.Z; z = np.load(f'{S.LOW}/lod1.npz'); parts = sorted({k.split('.')[0] for k in z.files if '.' in k}); at = np.cumsum([0] + [len(z[k + '.P']) for k in parts]); cat = lambda e: np.concatenate([z[k + e] for k in parts])
P, J, WE = cat('.P').astype(float), cat('.J').astype(int), cat('.W').astype(float); WE /= np.maximum(WE.sum(1, keepdims=True), 1e-9); FA = np.concatenate([z[k + '.F'].astype(int) + o for k, o in zip(parts, at)]); names = np.array(r.names); own = names[J[np.arange(len(J)), WE.argmax(1)]]
on = lambda *p: np.array([n.startswith(p) for n in own]); side = lambda x: np.array([n.endswith('_' + x) for n in own]); LOWER = 'lower_leg', 'hind_foot', 'toe'
leg = {x: np.flatnonzero(on(*LOWER) & side(x)) for x in 'LR'}; feet = {x: np.flatnonzero(on('hind_foot', 'toe') & side(x)) for x in 'LR'}; tail = [i for i, n in enumerate(names) if n.startswith('tail')]; wing = np.flatnonzero(on('wing_finger', 'wing_hand', 'wing_skin', 'wing_forearm'))[::6]
share = lambda *p: np.where(np.isin(J, [i for i, n in enumerate(names) if n.startswith(p)]), WE, 0).sum(1)
near = (share('thigh', 'lower_leg') > .03) & (share('wing') < .2); H = FA[near[FA].any(1)]                    # the skin round hip, thigh and knee
_, one = np.unique(np.round(P, 4), axis=0, return_inverse=True); E = {}; one = one.ravel()
for t, f in enumerate(H):
    for a, b in ((0, 1), (1, 2), (2, 0)): E.setdefault(tuple(sorted((one[f[a]], one[f[b]]))), []).append(t)
PAIR = A([v for v in E.values() if len(v) == 2], int); edges = A([k for k in E]); first = np.full(one.max() + 1, -1); first[one] = np.arange(len(one)); EA, EB = first[edges[:, 0]], first[edges[:, 1]]; L0 = np.linalg.norm(P[EA] - P[EB], axis=1); long_ = L0 > .02


def normal(X): n = np.cross(X[H[:, 1]] - X[H[:, 0]], X[H[:, 2]] - X[H[:, 0]]); return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


rest_n = normal(P); rest_c = (rest_n[PAIR[:, 0]] * rest_n[PAIR[:, 1]]).sum(1)
def seg(X, a, b): d = b - a; t = np.clip(((X - a) @ d) / (d @ d), 0, 1); return np.linalg.norm(X - a - t[:, None] * d, axis=1)
flesh = {}
for i in tail: v = P[(own == names[i])]; flesh[i] = np.percentile(seg(v, r.head[i] * Z, r.tip[i] * Z), 60) if len(v) else .1      # its flesh, not its spikes


def pose(Q, X):
    L = np.tile(np.eye(4), (len(Q), 1, 1)); L[:, :3, :3], L[:, :3, 3] = F.qR(Q.astype(float)), X; M = np.zeros_like(L)
    for i, p in enumerate(r.parent): M[i] = L[i] if p < 0 else M[p] @ L[i]
    M[:, :3, :3] = M[:, :3, :3] @ F.REST.transpose(0, 2, 1); M[:, :3, 3] -= np.einsum('jab,jb->ja', M[:, :3, :3], A(r.head) * Z); return M


def main(W, *clips):
    for c in clips:
        q = np.load(f'{W}/{c}.npz'); got = []
        other = c.removesuffix('_feet') if c.endswith('_feet') else c + '_feet'; other = np.load(f'{W}/{other}.npz')['Q'] if os.path.exists(f'{W}/{other}.npz') else None      # of the two versions only the pictures in which they differ
        for n in [n for n in range(0, len(q['Q']), 3) if other is None or not np.array_equal(q['Q'][n], other[n])]:
            M = pose(q['Q'][n], q['X'][n]); V = np.einsum('vk,vkab,vb->va', WE, M[J][:, :, :3, :3], P) + np.einsum('vk,vka->va', WE, M[J][:, :, :3, 3]); a = [M[i, :3, :3] @ (A(p) * Z) + M[i, :3, 3] for i in tail for p in (r.head[i], r.tip[i])]
            t = min((float(seg(V[leg[x]], a[2 * k], a[2 * k + 1]).min() - flesh[i]), names[i] + ' ' + x) for x in 'LR' for k, i in enumerate(tail)); f_ = min((float(seg(V[feet[x]], a[2 * k], a[2 * k + 1]).min() - flesh[i]), names[i] + ' ' + x) for x in 'LR' for k, i in enumerate(tail)); l = np.linalg.norm(V[leg['L'][::4]][:, None] - V[leg['R'][::4]][None], axis=2).min(); w = np.linalg.norm(V[np.r_[leg['L'][::4], leg['R'][::4]]][:, None] - V[wing][None], axis=2).min()
            N = normal(V); c1 = (N[PAIR[:, 0]] * N[PAIR[:, 1]]).sum(1); over = int(((c1 < -.3) & (rest_c > .3)).sum()); k = np.linalg.norm(V[EA] - V[EB], axis=1)[long_] / L0[long_]; got.append((n / 60, t[0], t[1], l, w, over, np.percentile(k, 99.9), np.percentile(k, .1), f_[0], f_[1]))
        s = lambda i, f=min: (lambda g: f'{g[i]:.2f} at {g[0]:.2f}')(f(got, key=lambda g: g[i])); print(f"{c}: from the tail's flesh {s(1)} ({min(got, key=lambda g: g[1])[2]}), her feet alone {s(8)} ({min(got, key=lambda g: g[8])[9]}); from the other leg {s(3)}; from the wings {s(4)}; skin: folded over {s(5, max)}, stretched {s(6, max)}, pressed {s(7)} (of {len(PAIR)} edges)", flush=True)


if __name__ == '__main__': main(*sys.argv[1:])
