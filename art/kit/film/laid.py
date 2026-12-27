# SPDX-License-Identifier: MIT
"""Lines and beads laid ON a shape that was sculpted once: a stroke that is only about right is brought down to the skin there."""
import numpy as np


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


class Skin:
    def __init__(self, path):
        q = np.load(path)
        P, F = q["clay.P"].astype(float), q["clay.F"]
        n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        self.N = unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1))
        self.P, self.G = P, q["clay.J"][np.arange(len(P)), q["clay.W"].argmax(1)]

    def lay(self, line, out=None, only=None):
        """out: roughly outwards; the skin there has to face that way. only: joints it may lie on."""
        L = np.atleast_2d(np.array(line, float)).copy()
        O = None if out is None else np.broadcast_to(np.array(out, float), L.shape)
        ok = np.ones(len(self.P), bool) if only is None else np.isin(self.G, only)
        for i, p in enumerate(L):
            k = np.flatnonzero(ok & (np.abs(self.P - p).max(1) < .22))
            if not len(k):
                continue
            d = np.linalg.norm(self.P[k] - p, axis=1)
            if O is not None:
                d = d + .25 * np.clip(.35 - self.N[k] @ unit(O[i]), 0, 2)
            j = k[np.argsort(d)[:4]]
            n = unit(self.N[j].sum(0))
            L[i] = p - n * ((p - self.P[j].mean(0)) @ n)
        return L

    def line(self, pts, step=.012, **kw):
        """A way through a few places, close-meshed and on the skin."""
        P = np.array(pts, float)
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
        m = max(3, int(s[-1] / step))
        u = np.linspace(0, len(P) - 1, m)
        i = np.minimum(u.astype(int), len(P) - 2)
        f = (u - i)[:, None]
        Q = np.concatenate([2 * P[:1] - P[1:2], P, 2 * P[-1:] - P[-2:-1]])
        a, b, c, d = Q[i], Q[i + 1], Q[i + 2], Q[i + 3]
        return self.lay(.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3), **kw)
