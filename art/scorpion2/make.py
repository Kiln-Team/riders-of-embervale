# SPDX-License-Identifier: MIT
"""make.py: builds the scorpion anew, plate by plate, on the joints and with the movement of the accepted clip.

  python3 make.py <out/mounts/film/scorpion-old.npz> <out.npz> [trunk,arms,legs]"""
import os
import sys
import time

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import plates  # noqa: E402

COLOURS = dict(clay=(.27, .26, .245), eye=(.03, .025, .02), shell=(.40, .34, .27), claw=(.10, .09, .085), snag=(.30, .24, .18))


def bends(P, F, rounds):
    """How the surface bends at every corner (1/m, + stands out), near and over a hand's breadth."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = plates.unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1))
    e = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    d = P[e[:, 1]] - P[e[:, 0]]
    k = np.einsum('ij,ij->i', N[e[:, 1]] - N[e[:, 0]], d) / np.maximum((d ** 2).sum(1), 1e-10)
    m = np.maximum(np.bincount(e.ravel(), minlength=len(P)), 1)
    b = (np.bincount(e[:, 0], k, len(P)) + np.bincount(e[:, 1], k, len(P))) / m
    out = []
    for i in range(max(rounds) + 1):
        if i in rounds:
            out.append(b.astype('f4'))
        b = .5 * b + .5 * (np.bincount(e[:, 0], b[e[:, 1]], len(b)) + np.bincount(e[:, 1], b[e[:, 0]], len(b))) / m
    return N.astype('f4'), *out


def nooks(P, N, F, r):
    """How deep every corner lies among what is round it within about r metres: + in a furrow, under a rim, between grains; - on a ridge or a grain's top. In parts of r."""
    a = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) / 6 + 1e-12
    w = np.bincount(F.ravel(), np.repeat(a, 3), len(P)) + 1e-12
    h = r * .75
    c = np.floor(P / h).astype(np.int64) + 4096
    key = lambda q: (q[:, 0] << 26) | (q[:, 1] << 13) | q[:, 2]  # noqa: E731
    k, i = np.unique(key(c), return_inverse=True)
    m = np.bincount(i, w)
    X = np.stack([np.bincount(i, w * P[:, j]) for j in range(3)], 1) / m[:, None]
    s, d = np.zeros(len(P)), np.zeros(len(P))
    for x in (-1, 0, 1):
        for y in (-1, 0, 1):
            for z in (-1, 0, 1):
                q = key(c + (x, y, z))
                j = np.minimum(np.searchsorted(k, q), len(k) - 1)
                e = X[j] - P
                g = np.where(k[j] == q, m[j] * np.exp(-(e ** 2).sum(1) / r ** 2), 0.)
                s += g
                d += g * (e * N).sum(1)
    return (d / np.maximum(s, 1e-12) / r).astype('f4')


def main():
    old, out, *what = sys.argv[1:]
    what = what[0].split(',') if what else ['trunk', 'arms', 'legs']
    t = time.time()
    q = np.load(old, allow_pickle=True)
    names = [str(n) for n in q['names']]
    head, tip = ({n: q[k][i].astype(float) for i, n in enumerate(names)} for k in ('head', 'tip'))
    c = plates.Herself(names)
    if 'trunk' in what:
        import trunk
        trunk.shield(c)
        plates.FAR[0] = 1.12          # the film never looks down on the back
        trunk.back(c), trunk.under(c)
        plates.FAR[0] = 1.
        trunk.mouth(c)
        plates.FAR[0] = 1.25
        trunk.tail(c, head, tip)
        plates.FAR[0] = 1.
        for s in (1, -1):
            c.side = s
            trunk.jaws(c, (1 - s) // 2)
        c.side = 1
    if 'arms' in what:
        import arms
        for s in (1, -1):
            c.side = s
            plates.FAR[0] = 1. if s > 0 else 1.25
            arms.arm(c, head, tip, s)
        plates.FAR[0] = 1.
        c.side = 1
    if 'legs' in what:
        import legs
        for s in (1, -1):
            c.side = s
            for i in (1, 2, 3, 4):
                plates.FAR[0] = (1.0 if i < 3 else 1.2) if s > 0 else 1.5
                legs.leg(c, head, tip, i, s)
        plates.FAR[0] = 1.
        c.side = 1
    keep = {k: q[k] for k in ('bones', 'fps', 'before', 'side', 'eyes', 'way', 'stones.P', 'stones.F')}
    said = c.write(out, {k: q[k] for k in ('head', 'tip', 'parent', 'seat')}, COLOURS, keep)
    z = dict(np.load(out))
    for k in said:
        z[k + '.N'], z[k + '.bend'], z[k + '.wide'] = bends(z[k + '.P'].astype(float), z[k + '.F'].astype(int), (1, 14))
        assert np.isfinite(z[k + '.P']).all(), k
    n_ = [len(z[k + '.P']) for k in said]          # what lies in a furrow is a matter of all parts together
    P, N = (np.concatenate([z[k + q].astype(float) for k in said]) for q in ('.P', '.N'))
    F = np.concatenate([z[k + '.F'].astype(int) + o for k, o in zip(said, np.cumsum([0] + n_[:-1]))])
    for q, r in (('.nook', .016), ('.pit', .050)):
        for k, v in zip(said, np.split(nooks(P, N, F, r), np.cumsum(n_)[:-1])):
            z[k + q] = v
    np.savez_compressed(out, **z)
    print({str(k): v for k, v in sorted(c.cost.items(), key=lambda q: -q[1])[:16]})
    print(said, sum(said.values()), 'triangles', round(time.time() - t, 1), 's')


if __name__ == '__main__':
    main()
