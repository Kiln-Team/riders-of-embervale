# SPDX-License-Identifier: MIT
"""net.py: a closed skin along guide lines, made finer where it is looked at; noise, seeds and cells on it."""
import os, subprocess, tempfile
import numpy as np

HERE, OUT = os.path.dirname(os.path.abspath(__file__)), 'out/mounts/croc2'


def A(*x):
    return np.array(x, float)


def ease(x, a, b):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(x, w):
    return np.exp(-(np.asarray(x, float) / w) ** 2)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def noise(P, size, seed=0, octaves=1):
    """Soft noise, about -1..1; `size` metres from hill to hill."""
    out, amp, all_ = np.zeros(len(P)), 1., 0.
    for o in range(octaves):
        r = np.random.default_rng(seed * 31 + o)
        T = r.uniform(-1, 1, 32768)
        X = np.asarray(P, float) / size * 2. ** o + r.uniform(0, 50, 3) + 500
        i = np.floor(X).astype(np.int64)
        f = X - i
        f = f * f * f * (f * (f * 6 - 15) + 10)
        v = 0.
        for k in range(8):
            c = [i[:, j] + (k >> j & 1) for j in range(3)]
            w = np.prod([f[:, j] if k >> j & 1 else 1 - f[:, j] for j in range(3)], 0)
            v = v + w * T[(c[0] * 7919 + c[1] * 104729 + c[2] * 1299709) & 32767]
        out, all_, amp = out + amp * v, all_ + amp, amp * .5
    return out / all_ * 1.5


def pchip(x, Y, q):
    """Smooth through the points without going past them."""
    x, Y = np.asarray(x, float), np.asarray(Y, float)
    h = np.diff(x); d = np.diff(Y, axis=0) / h[:, None]
    m = np.zeros_like(Y)
    w1, w2 = (2 * h[1:] + h[:-1])[:, None], (h[1:] + 2 * h[:-1])[:, None]
    with np.errstate(divide='ignore', invalid='ignore'):
        k = np.where(d[:-1] * d[1:] > 0, (w1 + w2) / (w1 / d[:-1] + w2 / d[1:]), 0.)
    m[1:-1], m[0], m[-1] = k, d[0], d[-1]
    i = np.clip(np.searchsorted(x, q, 'right') - 1, 0, len(h) - 1)
    t = ((q - x[i]) / h[i])[:, None]; H = h[i][:, None]
    return (1 + 2 * t) * (1 - t) ** 2 * Y[i] + t * (1 - t) ** 2 * H * m[i] + t * t * (3 - 2 * t) * Y[i + 1] + t * t * (t - 1) * H * m[i + 1]


class Tube:
    """Stations u, each with seven points of one half: top, upper edge, upper side, lip, jaw, lower edge, bottom. v: 0 top .. 1 bottom; + left (x > 0), - right."""

    def __init__(self, u, G, Z):
        self.u, self.G, self.Z = np.asarray(u, float), np.asarray(G, float), np.asarray(Z, float)          # G: stations, 7, 2; Z: where a station lies

    def __call__(self, u, v):
        n = len(u)
        g = pchip(self.u, self.G.reshape(len(self.u), -1), u).reshape(n, 7, 2)
        z = pchip(self.u, self.Z[:, None], u)[:, 0]
        s, a = np.sign(v) + (v == 0), np.abs(v) * 6
        m = np.zeros_like(g)
        m[:, 1:-1] = (g[:, 2:] - g[:, :-2]) / 2
        m[:, 0, 0], m[:, -1, 0] = g[:, 1, 0], -g[:, 5, 0]          # over the top and the bottom it runs level
        i = np.clip(a.astype(int), 0, 5); t = (a - i)[:, None]; r = np.arange(n)
        X = (1 + 2 * t) * (1 - t) ** 2 * g[r, i] + t * (1 - t) ** 2 * m[r, i] + t * t * (3 - 2 * t) * g[r, i + 1] + t * t * (t - 1) * m[r, i + 1]
        return np.stack([X[:, 0] * s, X[:, 1], z], 1)


def refine(at, U, V, F, size, rounds=5):
    """Splits every edge that is longer than what its place asks for."""
    for _ in range(rounds):
        P = at(U, V)
        E = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1)
        K, back = np.unique(E[:, 0].astype(np.int64) * len(U) + E[:, 1], return_inverse=True)
        a, b = K // len(U), K % len(U)
        mid = at((U[a] + U[b]) / 2, (V[a] + V[b]) / 2)
        cut = np.linalg.norm(P[a] - P[b], axis=1) > 1.45 * size((U[a] + U[b]) / 2, (V[a] + V[b]) / 2, mid)
        if not cut.any():
            break
        new = np.full(len(K), -1); new[cut] = len(U) + np.arange(cut.sum())
        U, V = np.concatenate([U, ((U[a] + U[b]) / 2)[cut]]), np.concatenate([V, ((V[a] + V[b]) / 2)[cut]])
        M = new[back].reshape(3, -1).T
        k = (M >= 0).sum(1); out = [F[k == 0]]
        f, m = F[k == 3], M[k == 3]
        out += [np.stack(x, 1) for x in ((f[:, 0], m[:, 0], m[:, 2]), (f[:, 1], m[:, 1], m[:, 0]), (f[:, 2], m[:, 2], m[:, 1]), (m[:, 0], m[:, 1], m[:, 2]))]
        for j in range(3):          # turned so that the cut edge (or the whole one) is the first
            r = [j, (j + 1) % 3, (j + 2) % 3]
            q = (k == 1) & (M[:, j] >= 0); f, m = F[q][:, r], M[q][:, r]
            out += [np.stack([f[:, 0], m[:, 0], f[:, 2]], 1), np.stack([m[:, 0], f[:, 1], f[:, 2]], 1)]
            q = (k == 2) & (M[:, j] < 0); f, m = F[q][:, r], M[q][:, r]
            out += [np.stack([f[:, 0], f[:, 1], m[:, 1]], 1), np.stack([f[:, 0], m[:, 1], m[:, 2]], 1), np.stack([m[:, 2], m[:, 1], f[:, 2]], 1)]
        F = np.concatenate(out)
    return U, V, F


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1))


def edges(F):
    return np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)


def calm(X, E, rounds, k=.5):
    m = np.maximum(np.bincount(E.ravel(), minlength=len(X)), 1)
    X = X.astype(float)
    for _ in range(rounds):
        s = np.stack([np.bincount(E[:, 0], X[E[:, 1], j], len(X)) + np.bincount(E[:, 1], X[E[:, 0], j], len(X)) for j in range(X.shape[1])], 1) if X.ndim > 1 else np.bincount(E[:, 0], X[E[:, 1]], len(X)) + np.bincount(E[:, 1], X[E[:, 0]], len(X))
        X = (1 - k) * X + k * s / (m[:, None] if X.ndim > 1 else m)
    return X


def _near(*a, **x):
    exe = f'{OUT}/work/near'
    if not os.path.exists(exe) or os.path.getmtime(exe) < os.path.getmtime(f'{HERE}/near.cpp'):
        subprocess.run(['g++', '-O3', '-march=native', '-ffast-math', '-std=c++17', '-o', exe, f'{HERE}/near.cpp'], check=True)
    with tempfile.TemporaryDirectory(dir=f'{OUT}/work') as d:
        for k, v in x.items():
            np.ascontiguousarray(v).astype('<f4').tofile(f'{d}/{k}')
        subprocess.run([exe, a[0], d, *map(str, a[1:])], check=True)
        return np.fromfile(f'{d}/I', '<i4'), (np.fromfile(f'{d}/D', '<f4') if a[0] == 'three' else None)


def seeds(P, R, seed=0):
    """Places on the surface, everywhere about R apart (0: none). Returns their corners."""
    o = np.random.default_rng(seed).permutation(len(P))
    return o[_near('seed', P=P[o], R=np.asarray(R)[o])[0]]


class Cells:
    """Every corner's own seed, the next one, and how far it is to the border between them."""

    def __init__(self, P, S, reach):
        i, d = _near('three', 3 * reach / 2, P=P, S=S)
        i, d = i.reshape(-1, 3), d.reshape(-1, 3).astype(float)
        self.on = i[:, 1] >= 0
        a, b, c = (np.maximum(i[:, k], 0) for k in range(3))
        edge = lambda x, k: np.where(i[:, k] >= 0, (d[:, k] ** 2 - d[:, 0] ** 2) / (2 * np.maximum(np.linalg.norm(S[x] - S[a], axis=1), 1e-9)), reach)  # noqa: E731
        e1, e2 = edge(b, 1), edge(c, 2)
        w = .12 * reach
        self.edge = np.clip(np.minimum(e1, e2) - w * .25 * np.clip(1 - np.abs(e1 - e2) / w, 0, 1) ** 2, 0, None)          # corners a little rounded
        self.id, self.d, self.off = a, d[:, 0], P - S[a]
