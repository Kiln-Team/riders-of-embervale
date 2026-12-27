# SPDX-License-Identifier: MIT
"""Her body on hind legs of another shape, light enough for paint.py's clay pictures (not the model the game gets).
legbody.py <the modeller's <v>-net.npz> <base.npz: today's finest body as tables> <today's lod1.npz> <out lod1.npz> [size of a cell, metres]
Head and wings stay as they are; of skin and horn the modeller's kept faces with their new shares; the new legs with one point a cell; the claws whole."""
import sys
import numpy as np


def four(J, W, own, n, joints):
    """Shares of many points gathered in n heaps, the four heaviest of each."""
    X = np.zeros((n, joints), 'f4')
    for k in range(J.shape[1]): np.add.at(X, (own, J[:, k]), W[:, k])
    j = np.argsort(-X, 1)[:, :4]; w = np.take_along_axis(X, j, 1); return j, w / np.maximum(w.sum(1, keepdims=True), 1e-9)


def light(P, F, J, W, cell, joints):
    """One point a cell; the open rim, where the new skin meets the old, keeps every point."""
    e = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1).astype(np.int64); key = e[:, 0] * len(P) + e[:, 1]; u, c = np.unique(key, return_counts=True); u = u[c == 1]; rim = np.zeros(len(P), bool); rim[np.r_[u // len(P), u % len(P)]] = True
    g = np.floor((P - P.min(0)) / cell).astype(np.int64); m = g.max(0) + 1; k = (g[:, 0] * m[1] + g[:, 1]) * m[2] + g[:, 2]; k[rim] = m.prod() + np.flatnonzero(rim); _, own = np.unique(k, return_inverse=True); own = own.ravel(); n = own.max() + 1
    many = np.bincount(own, minlength=n); Q = np.stack([np.bincount(own, P[:, a], n) for a in range(3)], 1) / many[:, None]; f = own[F]; f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; _, i = np.unique(np.sort(f, 1), axis=0, return_index=True); return Q, f[np.sort(i)], *four(J, W, own, n, joints)


def join(parts):
    n = 0; out = [[], [], [], []]
    for P, F, J, W in parts: [a.append(v) for a, v in zip(out, (P, F + n, J, W))]; n += len(P)
    return dict(zip('PFJW', map(np.concatenate, out)))


def main(net, base, low, out, cell=.03):
    z, b, l = np.load(net), np.load(base), dict(np.load(low)); N = len(z['head']); part = lambda n: (z[n + '.P'].astype(float), z[n + '.F'].astype(int), z[n + '.J'].astype(int), z[n + '.W'].astype(float)); own = lambda n: (b[n + '.P'].astype(float), b[n + '.F'].astype(int)[z[n[7:] + '.keep']])
    for n in ('dragon_body', 'dragon_horn'): was, now = np.ptp(l[n + '.P'], 0), np.ptp(b[n + '.P'], 0); assert np.allclose(was, now, atol=.15), (n, was, now)      # both in the same metres
    skin = join([(*own('dragon_body'), z['body.J'].astype(int), z['body.W'].astype(float)), *(light(*part('leg_' + s), float(cell), N) for s in 'LR')]); horn = join([(*own('dragon_horn'), b['dragon_horn.J'].astype(int), b['dragon_horn.W'].astype(float)), part('claw_L'), part('claw_R')])
    for n, q in (('dragon_body', skin), ('dragon_horn', horn)):
        for k in [k for k in l if k.startswith(n + '.')]: del l[k]
        l.update({f'{n}.{k}': v.astype('i4' if k in 'FJ' else 'f4') for k, v in q.items()}); print(n, len(q['P']), 'points', len(q['F']), 'triangles; lowest', q['P'][:, 1].min().round(3))
    np.savez(out, **l)


if __name__ == '__main__': main(*sys.argv[1:])
