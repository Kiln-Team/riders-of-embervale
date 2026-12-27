# SPDX-License-Identifier: MIT
"""What the dragon's armors are built with: her flesh to lay things on, and shapes of metal, leather and stone, each fixed to the joints it sits on. numpy only, so the same code runs in the checks, in the writer and in the drawing program.

Axes as in the model: x to her left, y up, z ahead, metres of the model (the game shows her at 75 %), everything where it is at rest."""
import math

import numpy as np

X, Y, Z = np.eye(3)
TAU = 2 * math.pi
TRUNK = "tail_", "pelvis", "spine_", "neck_", "throat", "head", "breast", "chest", "belly", "ribs"


def V(*a):
    return np.array(a, float)


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bump(x, c, w):
    return np.exp(-((np.asarray(x, float) - c) / w) ** 2)


def curve(xs, ys):
    """A smooth line through these points."""
    xs, ys = np.asarray(xs, float), np.asarray(ys, float)
    d = np.gradient(ys, xs, axis=0)

    def g(x):
        x = np.clip(x, xs[0], xs[-1])
        k = np.clip(np.searchsorted(xs, x, side="right") - 1, 0, len(xs) - 2)
        h = xs[k + 1] - xs[k]
        t = (x - xs[k]) / h
        if ys.ndim > 1:
            t, h = np.asarray(t)[..., None], np.asarray(h)[..., None]
        return (2 * t ** 3 - 3 * t ** 2 + 1) * ys[k] + (t ** 3 - 2 * t ** 2 + t) * h * d[k] + (3 * t ** 2 - 2 * t ** 3) * ys[k + 1] + (t ** 3 - t ** 2) * h * d[k + 1]
    return g


def spline(points, n):
    """n places along a smooth line through the points, evenly spaced."""
    P = np.asarray(points, float)
    k = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    Q = curve(k, P)(np.linspace(0, k[-1], 240))
    k = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]
    x = np.linspace(0, k[-1], n)
    return np.stack([np.interp(x, k, Q[:, i]) for i in range(3)], 1)


def turn(v, axis, a):
    """v turned by a radians round the axis"""
    k = unit(axis)
    v = np.asarray(v, float)
    return v * math.cos(a) + np.cross(k, v) * math.sin(a) + k * (v @ k)[..., None] * (1 - math.cos(a))


class Flesh:
    """Both dragons at rest (work/her/her.npz: their parts, their joints), so that one armor fits the dark and the copper one."""

    def __init__(s, path, nets=("dragon", "dragon_b")):
        q = np.load(path)
        s.joints = [str(j) for j in q["names"]]
        s.at = {j: q["rest"][i][:3, 3].astype(float) for i, j in enumerate(s.joints)}
        s.ax = {j: q["rest"][i][:3, :3].astype(float) for i, j in enumerate(s.joints)}
        rng, S, L, P, W = np.random.default_rng(5), [], [], [], []
        for net in nets:
            for k in ("body", "head"):
                p, f, j, w = (q[f"{net}.{k}.{a}"] for a in "PFJW")
                p, f, w = p.astype(float), f.astype(int), w / w.sum(1, keepdims=True)
                lead = j[np.arange(len(j)), w.argmax(1)].astype(int)
                area = np.linalg.norm(np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]), axis=1) / 2
                t = np.repeat(np.arange(len(f)), rng.poisson(area * 1500))
                a, b = rng.random((2, len(t)))
                a, b = np.where(a + b > 1, 1 - a, a), np.where(a + b > 1, 1 - b, b)
                S += [p, p[f[t, 0]] * (1 - a - b)[:, None] + p[f[t, 1]] * a[:, None] + p[f[t, 2]] * b[:, None]]
                L += [lead, lead[f[t, 0]]]
                if net == nets[0]:
                    D = np.zeros((len(p), len(s.joints)), "f4")
                    np.add.at(D, (np.arange(len(p))[:, None], j.astype(int)), w)
                    P.append(p), W.append(D)
        s.S, s.L = np.vstack(S), np.concatenate(L)
        s.H = q[f"{nets[0]}.horn.P"].astype(float)                                              # her spikes and horns: points and joints
        s.HL = q[f"{nets[0]}.horn.J"][np.arange(len(s.H)), q[f"{nets[0]}.horn.W"].argmax(1)].astype(int)
        s.P, s.W = np.vstack(P), np.vstack(W)
        s.mine = np.array([n.startswith(TRUNK) for n in s.joints])
        s.lead = s.W.argmax(1)
        line = [f"tail_{i:03d}" for i in range(16, 0, -1)] + ["pelvis"] + [f"spine_{i:03d}" for i in range(1, 6)] + [f"neck_{i:03d}" for i in range(1, 13)] + ["head"]
        a = np.array([s.at[n] for n in line])
        s.lz = np.r_[-14., a[:, 2], 9.6]
        s.ly = np.convolve(np.pad(np.r_[2.86, a[:, 1], 5.75], 2, "edge"), np.ones(5) / 5, "valid")
        s.round = Round(s)

    def w(s, joint):
        """One row of weights: 'tail_003', or {'tail_003': .7, 'pelvis': .3}."""
        w = np.zeros(len(s.joints))
        for j, x in ({joint: 1.} if isinstance(joint, str) else joint).items():
            w[s.joints.index(j)] += x
        return w / w.sum()

    def nearest(s, z, stem):
        """The joint of the neck or the tail nearest to this z."""
        return min((n for n in s.joints if n.startswith(stem)), key=lambda n: abs(s.at[n][2] - z))

    def skin(s, P, k=16, only=TRUNK, soft=0.):
        """The weights of her skin round each of these points; soft: how far they are drawn together to one for all (0 to 1)."""
        P = np.asarray(P, float).reshape(-1, 3)
        m = np.flatnonzero(((s.P > P.min(0) - .8) & (s.P < P.max(0) + .8)).all(1) & np.array([n.startswith(only) for n in s.joints])[s.lead])
        Q = s.P[m].astype("f4")
        out = np.zeros((len(P), len(s.joints)))
        for a in range(0, len(P), 400):
            p = P[a:a + 400].astype("f4")
            d = (p ** 2).sum(1)[:, None] + (Q ** 2).sum(1)[None] - 2 * p @ Q.T
            i = np.argpartition(d, k, 1)[:, :k]
            f = 1 / (np.maximum(np.take_along_axis(d, i, 1), 0) + .01)
            out[a:a + 400] = np.einsum("nk,nkj->nj", f / f.sum(1, keepdims=True), s.W[m[i]])
        return out * (1 - soft) + out.mean(0) * soft if soft else out

    def girth(s, c, d, up, half=.08, rmax=1.2, q=.97, n=24, soft=1, only=None):
        """How thick she is round a line through c along d: a function of the angle (radians from `up` towards d x up)."""
        d = unit(d)
        u = unit(np.asarray(up, float) - d * (np.asarray(up, float) @ d))
        v = np.cross(d, u)
        m = ((s.S > c - rmax - half) & (s.S < c + rmax + half)).all(1)
        if only:
            m &= np.array([j.startswith(only) for j in s.joints])[s.L]
        p = s.S[m] - c
        p = p[np.abs(p @ d) < half]
        x, y = p @ u, p @ v
        r = np.hypot(x, y)
        ok = r < rmax
        i, r = (np.arctan2(y, x)[ok] / TAU * n).round().astype(int) % n, r[ok]
        R = np.array([np.quantile(r[i == k], q) if (i == k).any() else np.nan for k in range(n)])
        g = np.flatnonzero(~np.isnan(R))
        R = np.interp(np.arange(n), np.r_[g - n, g, g + n], np.tile(R[g], 3))
        for _ in range(soft):
            R = np.maximum(R, (np.roll(R, 1) + 2 * R + np.roll(R, -1)) / 4)
        return (lambda a: np.interp(np.asarray(a) % TAU, np.arange(n + 1) / n * TAU, np.r_[R, R[0]])), u, v


class Round:
    """Her trunk from the tail to the head as a surface: z along her, a the angle from straight up towards her left."""

    def __init__(s, f, dz=.08, na=72, q=.96):
        m = f.mine[f.L]
        P = f.S[m]
        s.f, s.z0, s.dz, s.na = f, -13.2, dz, na
        nz = int((7.2 - s.z0) / dz)
        i = np.floor((P[:, 2] - s.z0) / dz).astype(int)
        y = P[:, 1] - np.interp(P[:, 2], f.lz, f.ly)
        j = np.round(np.arctan2(P[:, 0], y) / TAU * na).astype(int) % na
        r = np.hypot(P[:, 0], y)
        ok = (i >= 0) & (i < nz)
        k, r = (i * na + j)[ok], r[ok]
        o = np.lexsort((r, k))
        k, r = k[o], r[o]
        a = np.flatnonzero(np.r_[True, k[1:] != k[:-1]])
        n = np.diff(np.r_[a, len(k)])
        R = np.full(nz * na, np.nan)
        R[k[a]] = r[a + np.minimum((n * q).astype(int), n - 1)]
        R = R.reshape(nz, na)
        for c in range(na):
            g = np.flatnonzero(~np.isnan(R[:, c]))
            R[:, c] = np.interp(np.arange(nz), g, R[g, c])
        for _ in range(3):
            R = (np.roll(R, 1, 1) + 2 * R + np.roll(R, -1, 1)) / 4
            p = np.pad(R, ((1, 1), (0, 0)), mode="edge")
            R = (p[:-2] + 2 * R + p[2:]) / 4
        s.R = R

    def r(s, z, a):
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        u = np.clip((z - s.z0) / s.dz - .5, 0, len(s.R) - 1.001)
        v = (a % TAU) / TAU * s.na
        i, j = u.astype(int), np.floor(v).astype(int)
        u, v = u - i, v - j
        j, k = j % s.na, (j + 1) % s.na
        return (s.R[i, j] * (1 - v) + s.R[i, k] * v) * (1 - u) + (s.R[i + 1, j] * (1 - v) + s.R[i + 1, k] * v) * u

    def _p(s, z, a):
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        r = s.r(z, a)
        return np.stack([r * np.sin(a), np.interp(z, s.f.lz, s.f.ly) + r * np.cos(a), z], -1)

    def out(s, z, a):
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        n = unit(np.cross(s._p(z + .14, a) - s._p(z - .14, a), s._p(z, a + .08) - s._p(z, a - .08)))
        w = np.stack([np.sin(a), np.cos(a), 0 * a], -1)
        return np.where((n * w).sum(-1, keepdims=True) < 0, -n, n)

    def on(s, z, a, off=0.):
        return s._p(z, a) + s.out(z, a) * np.asarray(off, float)[..., None]

    def top(s, x, z, off=0.):
        """The place on her back at x to the side, seen from above."""
        x, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(z, float))
        a = np.zeros(x.shape)
        for _ in range(12):
            a = np.arcsin(np.clip(x / np.maximum(s.r(z, a), 1e-3), -.999, .999)) * .6 + a * .4
        return s.on(z, a, off)


# how fine each level is
FINE = 1.45, .75, .36, .12


class Build:
    """The pieces of one armor at one level: {material: [(P, F, uv, N, island, W, tag)]}."""

    def __init__(s, flesh, lod=0):
        s.f, s.lod, s.k, s.got = flesh, lod, FINE[lod], {}

    def R(s, n, least=1):
        return max(least, int(round(n * s.k)))

    def grid(s, P, mat, isl, joint, uv=None, out=None, hard=False, tag=None, up=None):
        """A net of points (n, m, 3). uv: 0 to 1 in the island, n along its width, m along its height. out: a place inside it for each row, or one way for all; up: the way out at each point. joint: a name, shares, or rows of weights for the points. hard: edges between its columns stay sharp."""
        P = np.asarray(P, float)
        n, m = P.shape[:2]
        joint = joint[0] if isinstance(joint, np.ndarray) and joint.ndim > 1 and len(joint) == 1 else joint
        W = joint if isinstance(joint, np.ndarray) and joint.ndim > 1 else np.tile(joint if isinstance(joint, np.ndarray) else s.f.w(joint), (n * m, 1))
        if len(W) == n and n * m != n:
            W = np.repeat(W, m, 0)
        assert len(W) == n * m, (isl, W.shape, P.shape)
        if uv is None:
            uv = np.stack(np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m), indexing="ij"), -1)
        if hard and m > 2:
            q = W.reshape(n, m, -1)
            for j in range(m - 1):
                s.grid(P[:, j:j + 2], mat, isl, q[:, j:j + 2].reshape(2 * n, -1), uv[:, j:j + 2], out, False, tag, None if up is None else up[:, j:j + 2])
            return
        i = np.arange(n * m).reshape(n, m)
        a, b, c, d = i[:-1, :-1].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel(), i[:-1, 1:].ravel()
        F, Q = np.vstack([np.column_stack([a, b, c]), np.column_stack([a, c, d])]), P.reshape(-1, 3)
        c = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]])
        if up is not None:
            way = np.broadcast_to(up, P.shape).reshape(-1, 3)[F].mean(1)
        elif out is not None:
            o = np.asarray(out, float)
            way = np.broadcast_to(o, Q.shape)[F].mean(1) if o.ndim == 1 else (Q - np.repeat(o, m, 0))[F].mean(1)
        else:
            way = c
        if (c * way).sum() < 0:
            F, c = F[:, ::-1], -c
        keep = np.linalg.norm(c, axis=1) > 1e-10
        F, c = F[keep], c[keep]
        N = np.zeros_like(Q)
        for k in range(3):
            np.add.at(N, F[:, k], c)
        q = N.reshape(n, m, 3)
        if n > 2 and np.linalg.norm(P[0] - P[-1], axis=1).max() < 1e-6:                      # round and closed: no seam in the light
            q[0] = q[-1] = q[0] + q[-1]
        if m > 2 and np.linalg.norm(P[:, 0] - P[:, -1], axis=1).max() < 1e-6:
            q[:, 0] = q[:, -1] = q[:, 0] + q[:, -1]
        l = np.linalg.norm(N, axis=1)
        N = np.where(l[:, None] > 1e-10, N, unit(c.sum(0)))
        s.got.setdefault(mat, []).append((Q, F, uv.reshape(-1, 2), unit(N), isl, W, tag or isl))

    # ------------------------------------------------------------------------------------------------ round things
    def limb(s, path, r, mat, isl, joint, sides=8, flat=1., up=Y, close=False, tag=None):
        """A round thing along a path; r: its radius along it (a number, a list or a function of 0 to 1); flat: its height against its width."""
        path = np.asarray(path, float)
        n = len(path)
        T = unit(np.roll(path[:-1], -1, 0) - np.roll(path[:-1], 1, 0)) if close else unit(np.gradient(path, axis=0))
        T = np.vstack([T, T[:1]]) if close else T
        u = np.broadcast_to(np.asarray(up, float), T.shape)
        U = unit(u - T * (T * u).sum(1, keepdims=True))
        S = np.cross(T, U)
        q = np.maximum(np.broadcast_to(r(np.linspace(0, 1, n)) if callable(r) else np.asarray(r, float), (n,)), 1e-4)
        g = np.linspace(0, TAU, max(3, s.R(sides, 3)) + 1)
        P = path[:, None] + (S[:, None] * np.cos(g)[None, :, None] + U[:, None] * np.sin(g)[None, :, None] * flat) * q[:, None, None]
        s.grid(P, mat, isl, joint, None, path, tag=tag)

    def lathe(s, prof, at, axis, mat, isl, joint, n=20, ahead=None, hard=False, tag=None, part=TAU):
        """A turned thing: prof = [(radius, height along the axis)], from the bottom to the top."""
        y = unit(axis)
        h = np.asarray(ahead if ahead is not None else (Z if abs(y[2]) < .9 else X), float)
        x = unit(h - y * (h @ y))
        z = np.cross(y, x)
        q = np.asarray(prof, float)
        a = np.linspace(0, part, max(4, s.R(n, 4)) + 1)
        P = np.asarray(at, float) + (x * np.cos(a)[:, None, None] + z * np.sin(a)[:, None, None]) * q[None, :, :1] + y * q[None, :, 1:]
        m = np.asarray(at, float) + y * q[:, 1].mean()
        s.grid(P, mat, isl, joint, None, np.tile(m, (len(a), 1)), hard, tag)

    def ball(s, at, r, mat, isl, joint, n=14, axis=Y, tag=None):
        a = np.linspace(-math.pi / 2, math.pi / 2, max(4, s.R(n * .6, 4)))
        s.lathe(np.stack([np.cos(a) * r, np.sin(a) * r], 1), at, axis, mat, isl, joint, n, tag=tag)

    # ------------------------------------------------------------------------------------------------ flat things
    def band(s, path, out, wide, thick, mat, isl, joint, edge=.22, close=False, under=False, tag=None):
        """A strap along a path that lies with its broad side towards `out`, its edges beveled. The path of a closed one ends where it begins."""
        path = np.asarray(path, float)
        n = len(path)
        T = unit(np.roll(path[:-1], -1, 0) - np.roll(path[:-1], 1, 0)) if close else unit(np.gradient(path, axis=0))
        T = np.vstack([T, T[:1]]) if close else T
        o = unit(np.broadcast_to(np.asarray(out, float), path.shape))
        x = unit(np.cross(T, o))
        w, h = np.broadcast_to(np.asarray(wide, float), (n,)) / 2, np.broadcast_to(np.asarray(thick, float), (n,))
        c = [(-1, -.35), (-1, .55), (-1 + edge, 1), (1 - edge, 1), (1, .55), (1, -.35)] + ([(-1, -.35)] if under else [])
        if s.lod == 3:
            c = [(-1, .4), (1, .4)] + ([(-1, .39)] if under else [])
        P = np.stack([path + x * (a * w)[:, None] + o * (b * h)[:, None] for a, b in c], 1)
        k = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=1), axis=2).mean(0))]
        uv = np.stack(np.meshgrid(np.linspace(0, 1, n), k / k[-1], indexing="ij"), -1)
        W = np.repeat(joint, len(c), 0) if isinstance(joint, np.ndarray) and joint.ndim > 1 else joint
        s.grid(P, mat, isl, W, uv, path - o * .02, True, tag, None if not len(c) == 2 else np.repeat(o[:, None], 2, 1))

    def plate(s, P, N, t, mat, isl, joint, back=None, edge=.35, tag=None):
        """A plate of metal: P its middle surface (n along, m across), N the way it faces, t its thickness (a number or one for each row): thick in the middle, `edge` of that at its rim. back: the island of its other side; none: it lies on something."""
        P, N = np.asarray(P, float), np.broadcast_to(np.asarray(N, float), np.shape(P))
        n, m = P.shape[:2]
        v = np.linspace(-1, 1, m)
        t = np.broadcast_to(np.asarray(t, float), (n,))[:, None] / 2
        if s.lod == 3:
            s.grid(P + N * t[..., None], mat, isl, joint, up=N, tag=tag)
            if back:
                s.grid(P, mat, back, joint, up=-N, tag=tag)
            return
        h = (t * (edge + (1 - edge) * (1 - np.abs(v) ** 3)))[..., None]
        A, B = P + N * h, P - N * h
        W = joint.reshape(n, m, -1) if isinstance(joint, np.ndarray) and joint.ndim > 1 and len(joint) == n * m else None
        g = lambda i, j: joint if W is None else W[i, j].reshape(-1, W.shape[-1])
        s.grid(A, mat, isl, joint, up=N, tag=tag)
        if back:
            s.grid(B, mat, back, joint, up=-N, tag=tag)
        a = slice(None)
        for i, j, away in ((a, 0, P[:, 0] - P[:, 1]), (a, -1, P[:, -1] - P[:, -2]), (0, a, P[0] - P[1]), (-1, a, P[-1] - P[-2])):
            q = np.stack([A[i, j], B[i, j]], 1)
            if np.linalg.norm(np.diff(A[i, j], axis=0), axis=1).sum() < 1e-3:
                continue
            w = joint if W is None else np.repeat(W[i, j], 2, 0)
            s.grid(q, mat, "rim", w, up=np.repeat(away[:, None], 2, 1), tag=tag)

    def star(s, at, n, ahead, r, mat, isl, joint, rays=4, inner=.30, high=.25, tag=None, slim=1.):
        """A star with a ridge on every ray, flat on the skin; slim: how long its rays to the sides are."""
        n = unit(n)
        x = np.asarray(ahead, float)
        x = unit(x - n * (x @ n))
        y = np.cross(n, x)
        a = np.arange(2 * rays + 1) / (2 * rays) * TAU
        q = np.where(np.arange(2 * rays + 1) % 2 == 0, 1., inner) * r
        O = np.asarray(at, float) + (x * np.cos(a)[:, None] + y * np.sin(a)[:, None] * slim) * q[:, None]
        c = np.asarray(at, float) + n * r * high
        P = np.stack([O - n * r * .05, O + n * r * .02, np.tile(c, (len(a), 1))], 1) if s.lod < 2 else np.stack([O, np.tile(c, (len(a), 1))], 1)
        for k in range(len(a) - 1):                                                         # every facet for itself: cut, not molten
            s.grid(P[k:k + 2], mat, isl, joint, up=np.broadcast_to(n, P[k:k + 2].shape), tag=tag)
