# SPDX-License-Identifier: MIT
"""What the armors of crocodile and turtle are built with: the animal's flesh to lay things on, and stiff shapes (scales, blades, limbs, swords, cloth), each fixed to the joints it sits on. numpy only. The shapes are those of art/scorpion/armour.

Axes as in the model: x to the animal's left, y up, z ahead, metres, everything where it is at rest."""
import math

import numpy as np

X, Y, Z = np.eye(3)


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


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
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    Q = curve(l, P)(np.linspace(0, l[-1], 200))
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]
    x = np.linspace(0, l[-1], n)
    return np.stack([np.interp(x, l, Q[:, k]) for k in range(3)], 1)


def frame(n, t):
    n = unit(n)
    t = np.asarray(t, float)
    t = unit(t - n * (t @ n))
    return n, t, np.cross(n, t)


class Flesh:
    """The animal at rest (rest.npz: the model's parts and joints), as places on its skin."""

    def __init__(s, path, parts, limbs):
        q = np.load(path)
        s.q, s.joints = q, [str(j) for j in q["joints"]]
        s.at = {j: q["rest"][i][:3, 3] for i, j in enumerate(s.joints)}
        rng, P, J, N, V, W = np.random.default_rng(5), [], [], [], [], []
        for k in parts:
            p, f, j, w = (q[f"{k}.{a}"] for a in "PFJW")
            p, w = p.astype(float), w.astype(float)
            c = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
            n = rng.poisson(np.linalg.norm(c, axis=1) / 2 * 14000)
            t = np.repeat(np.arange(len(f)), n)
            a, b = rng.random((2, len(t)))
            a, b = np.where(a + b > 1, 1 - a, a), np.where(a + b > 1, 1 - b, b)
            P.append(p[f[t, 0]] * (1 - a - b)[:, None] + p[f[t, 1]] * a[:, None] + p[f[t, 2]] * b[:, None])
            J.append(j[np.arange(len(j)), w.argmax(1)][f[t, 0]])
            N.append(unit(c[t]))
            d = np.zeros((len(p), len(s.joints)), "f4")
            np.put_along_axis(d, j.astype(int), w.astype("f4"), 1) if (np.sort(j, 1)[:, 1:] != np.sort(j, 1)[:, :-1]).all() else np.add.at(d, (np.arange(len(p))[:, None], j.astype(int)), w)
            V.append(p)
            W.append(d)
        s.P, s.J, s.N, s.V, s.W = np.vstack(P), np.concatenate(J).astype(int), np.vstack(N), np.vstack(V), np.vstack(W)
        s.lead = s.W.argmax(1)
        s.trunk = [j for j in s.joints if not any(x in j for x in limbs)]

    def of(s, *names):
        return s.P[np.isin(s.J, [s.joints.index(n) for n in names])]

    def like(s, c, names=None):
        """How the skin nearest to c goes with the joints (a row of weights)."""
        m = np.flatnonzero(np.isin(s.lead, [s.joints.index(n) for n in names or s.trunk]))
        w = s.W[m[np.argmin(((s.V[m] - np.asarray(c, float)) ** 2).sum(1))]].astype(float)
        return w / w.sum()

    def skin(s, C, names=None):
        """The same for many places at once: a row for each."""
        m = np.flatnonzero(np.isin(s.lead, [s.joints.index(n) for n in names or s.trunk]))
        V, C = s.V[m].astype("f4"), np.asarray(C, float).reshape(-1, 3).astype("f4")
        i = np.concatenate([((V ** 2).sum(1)[None] - 2 * C[a:a + 400] @ V.T).argmin(1) for a in range(0, len(C), 400)])
        w = s.W[m[i]].astype(float)
        return w / w.sum(1, keepdims=True)


class Long:
    """The trunk from tail to nose as a surface: z along it, phi round it (degrees from the ridge, positive to its left)."""

    def __init__(s, P, z0, z1, nz=160, nphi=72, q=.86, soft=2):
        s.z0, s.z1, s.nz, s.np = z0, z1, nz, nphi
        i = np.floor((P[:, 2] - z0) / (z1 - z0) * nz).astype(int)
        ok = (i >= 0) & (i < nz)
        P, i = P[ok], i[ok]
        lo, hi = np.full(nz, np.nan), np.full(nz, np.nan)
        for a in range(nz):
            y = P[i == a, 1]
            if len(y):
                lo[a], hi[a] = np.percentile(y, 1), np.percentile(y, 97)
        g = np.flatnonzero(~np.isnan(lo))
        c = np.interp(np.arange(nz), g, (lo[g] + hi[g]) / 2)
        for _ in range(12):
            c = np.convolve(np.pad(c, 1, mode="edge"), [.25, .5, .25], "valid")
        s.c = c
        x, y = P[:, 1] - c[i], P[:, 0]
        j = np.floor((np.degrees(np.arctan2(y, x)) % 360) / 360 * nphi).astype(int) % nphi
        r, R = np.hypot(x, y), np.full((nz, nphi), np.nan)
        k = i * nphi + j
        o = np.lexsort((r, k))
        k, r = k[o], r[o]
        first = np.flatnonzero(np.r_[True, k[1:] != k[:-1]])
        n = np.diff(np.r_[first, len(k)])
        R.flat[k[first]] = r[first + np.minimum((n * q).astype(int), n - 1)]
        for a in range(nz):
            g = np.flatnonzero(~np.isnan(R[a]))
            if len(g):
                R[a] = np.interp(np.arange(nphi), np.r_[g - nphi, g, g + nphi], np.tile(R[a][g], 3))
        g = np.flatnonzero(~np.isnan(R[:, 0]))
        for a in range(nphi):
            R[:, a] = np.interp(np.arange(nz), g, R[g, a])
        R = (R + R[:, ::-1]) / 2
        for _ in range(soft):
            R = (np.roll(R, 1, 1) + 2 * R + np.roll(R, -1, 1)) / 4
            q_ = np.pad(R, ((1, 1), (0, 0)), mode="edge")
            R = (q_[:-2] + 2 * R + q_[2:]) / 4
        s.R = R

    def mid(s, z):
        return np.interp((np.asarray(z, float) - s.z0) / (s.z1 - s.z0) * s.nz - .5, np.arange(s.nz), s.c)

    def r(s, z, phi):
        a = np.clip((np.asarray(z, float) - s.z0) / (s.z1 - s.z0) * s.nz - .5, 0, s.nz - 1.001)
        b = (np.asarray(phi, float) % 360) / 360 * s.np - .5
        i, j = np.floor(a).astype(int), np.floor(b).astype(int)
        u, v = a - i, b - j
        j, j1 = j % s.np, (j + 1) % s.np
        return (s.R[i, j] * (1 - v) + s.R[i, j1] * v) * (1 - u) + (s.R[i + 1, j] * (1 - v) + s.R[i + 1, j1] * v) * u

    def at(s, z, phi, d=0.):
        z, phi, d = np.broadcast_arrays(np.asarray(z, float), np.asarray(phi, float), np.asarray(d, float))
        a, r = np.radians(phi), s.r(z, phi) + d
        return np.stack([np.sin(a) * r, s.mid(z) + np.cos(a) * r, z], -1)

    def on(s, z, phi, e=.05):
        """place, outwards, ahead, round (to larger phi)"""
        a, b = s.at(z + e, phi) - s.at(z - e, phi), s.at(z, phi + 7) - s.at(z, phi - 7)
        n = unit(np.cross(a, b))
        w = np.array([math.sin(math.radians(phi)), math.cos(math.radians(phi)), 0])
        n = n if n @ w > 0 else -n
        n = unit(n + .5 * w)
        return s.at(z, phi), n, unit(a), unit(b)


class Tube:
    """The flesh round a line from a to b, as a surface: h along it (metres from a), phi round it (degrees from `out`, positive towards `side`)."""

    def __init__(s, P, a, b, out, side=X, nh=16, nphi=48, q=.80, soft=2, lo=None, hi=None):
        s.a, s.t, s.L = np.asarray(a, float), unit(np.asarray(b, float) - a), np.linalg.norm(np.asarray(b, float) - a)
        s.o = unit(np.asarray(out, float) - s.t * (np.asarray(out, float) @ s.t))
        s.s = np.cross(s.t, s.o)
        s.s = s.s if s.s @ np.asarray(side, float) >= 0 else -s.s
        d = P - s.a
        h = d @ s.t
        x, y = d @ s.o, d @ s.s
        s.lo, s.hi = -.0 if lo is None else lo, s.L if hi is None else hi
        i = np.floor((h - s.lo) / (s.hi - s.lo) * nh).astype(int)
        j = np.floor((np.degrees(np.arctan2(y, x)) % 360) / 360 * nphi).astype(int) % nphi
        r = np.hypot(x, y)
        R = np.full((nh, nphi), np.nan)
        ok = (i >= 0) & (i < nh)
        o = np.lexsort((r[ok], (i * nphi + j)[ok]))
        k = (i * nphi + j)[ok][o]
        first = np.flatnonzero(np.r_[True, k[1:] != k[:-1]])
        n = np.diff(np.r_[first, len(k)])
        R.flat[k[first]] = r[ok][o][first + np.minimum((n * q).astype(int), n - 1)]
        for a_ in range(nh):                                                          # what is hidden: from beside it, then from the next ring
            m = np.isnan(R[a_])
            if m.all():
                continue
            g = np.flatnonzero(~m)
            R[a_] = np.interp(np.arange(nphi), np.r_[g - nphi, g, g + nphi], np.tile(R[a_][g], 3))
        g = np.flatnonzero(~np.isnan(R[:, 0]))
        for c in range(nphi):
            R[:, c] = np.interp(np.arange(nh), g, R[g, c])
        for _ in range(soft):
            R = (np.roll(R, 1, 1) + 2 * R + np.roll(R, -1, 1)) / 4
            q_ = np.pad(R, ((1, 1), (0, 0)), mode="edge")
            R = (q_[:-2] + 2 * R + q_[2:]) / 4
        s.R = R

    def r(s, h, phi):
        nh, np_ = s.R.shape
        a = np.clip((np.asarray(h, float) - s.lo) / (s.hi - s.lo) * nh - .5, 0, nh - 1.001)
        b = (np.asarray(phi, float) % 360) / 360 * np_ - .5
        i, j = np.floor(a).astype(int), np.floor(b).astype(int)
        u, v = a - i, b - j
        j, j1 = j % np_, (j + 1) % np_
        i1 = np.minimum(i + 1, nh - 1)
        return (s.R[i, j] * (1 - v) + s.R[i, j1] * v) * (1 - u) + (s.R[i1, j] * (1 - v) + s.R[i1, j1] * v) * u

    def way(s, phi):
        phi = np.radians(np.asarray(phi, float))
        return np.cos(phi)[..., None] * s.o + np.sin(phi)[..., None] * s.s

    def at(s, h, phi, d=0.):
        h, phi = np.broadcast_arrays(np.asarray(h, float), np.asarray(phi, float))
        return s.a + h[..., None] * s.t + s.way(phi) * (s.r(h, phi) + d)[..., None]

    def on(s, h, phi):
        """place, outwards, along +h, along +phi"""
        e = .04
        a, b = s.at(h + e, phi) - s.at(h - e, phi), s.at(h, phi + 7) - s.at(h, phi - 7)
        n = unit(np.cross(a, b))
        w = s.way(phi)
        n = n if n @ w > 0 else -n
        n = unit(n + .8 * w)
        return s.at(h, phi), n, unit(a), unit(b)


class Roof:
    """What lies on the animal seen from above: its height over (x, z)."""

    def __init__(s, P, x=(-.80, .80), z=(-1.6, 1.6), step=.02, soft=6, q=.93, drop=1.4):
        s.x0, s.z0, s.step = x[0], z[0], step
        nx, nz = int(round((x[1] - x[0]) / step)) + 1, int(round((z[1] - z[0]) / step)) + 1
        i, j = np.round((P[:, 0] - x[0]) / step).astype(int), np.round((P[:, 2] - z[0]) / step).astype(int)
        ok = (i >= 0) & (i < nx) & (j >= 0) & (j < nz) & (P[:, 1] > .8)
        k, y = (i * nz + j)[ok], P[ok, 1]
        o = np.lexsort((y, k))
        k, y = k[o], y[o]
        last = np.flatnonzero(np.r_[k[1:] != k[:-1], True])
        H = np.full((nx, nz), np.nan)
        H.flat[k[last]] = y[last]
        mid = nx // 2
        for c in range(nz):
            g = np.flatnonzero(~np.isnan(H[:, c]))
            if not len(g):
                continue
            H[:, c] = np.interp(np.arange(nx), g, H[g, c])
            out = np.maximum(g[0] - np.arange(nx), np.arange(nx) - g[-1])
            H[:, c] -= np.maximum(out, 0) * step * drop
        g = np.flatnonzero(~np.isnan(H[mid]))
        for a in range(nx):
            H[a] = np.interp(np.arange(nz), g, H[a, g])
        H = (H + H[::-1]) / 2
        top = H.copy()
        for _ in range(soft):
            p = np.pad(top, 1, mode="edge")
            top = np.maximum((p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:] + 4 * p[1:-1, 1:-1]) / 8, H * .5 + top * .5)
        s.H = top

    def y(s, x, z):
        a = np.clip((np.asarray(x, float) - s.x0) / s.step, 0, s.H.shape[0] - 1.001)
        b = np.clip((np.asarray(z, float) - s.z0) / s.step, 0, s.H.shape[1] - 1.001)
        i, j = a.astype(int), b.astype(int)
        u, v = a - i, b - j
        return (s.H[i, j] * (1 - u) + s.H[i + 1, j] * u) * (1 - v) + (s.H[i, j + 1] * (1 - u) + s.H[i + 1, j + 1] * u) * v

    def at(s, x, z, d=0.):
        x, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(z, float))
        return np.stack([x, s.y(x, z) + d, z], -1)

    def on(s, x, z):
        e = .045
        a, b = s.at(x + e, z) - s.at(x - e, z), s.at(x, z + e) - s.at(x, z - e)
        n = unit(np.cross(b, a))
        return s.at(x, z), n, unit(a), unit(b)


# how fine each level is: pieces along a shape, and how large the scales grow (fewer of them)
FINE, WIDE_ = (1., .55, .34, .12), (1., 1.12, 1.55, 2.3)


class Build:
    """The pieces of one armor at one level."""

    def __init__(s, joints, lod=0):
        s.joints, s.lod, s.k, s.big = list(joints), lod, FINE[lod], WIDE_[lod]
        s.got = {"armour": [], "armour_soft": []}
        s.used = {}

    def R(s, n, least=1):
        return max(least, int(round(n * s.k)))

    def w(s, joint):
        """One row of weights: 'tail_003', or {'tail_003': .7, 'pelvis': .3}."""
        if isinstance(joint, np.ndarray):
            return joint
        w = np.zeros(len(s.joints))
        for j, x in ({joint: 1.} if isinstance(joint, str) else joint).items():
            w[s.joints.index(j)] += x
        return w / w.sum()

    def add(s, P, F, uv, N, isl, joint, soft=False, tag=None):
        W = np.tile(joint, (len(P), 1)) if isinstance(joint, np.ndarray) and joint.ndim == 1 else joint if isinstance(joint, np.ndarray) else np.tile(s.w(joint), (len(P), 1))
        s.got["armour_soft" if soft else "armour"].append((np.asarray(P, float), np.asarray(F, int), np.asarray(uv, float), np.asarray(N, float), isl, W, tag or isl))

    def grid(s, P, isl, joint, uv=None, out=None, hard=False, soft=False, tag=None, both=False, up=None):
        """A net of points (n, m, 3). uv: 0 to 1 in the island, or none: n along its width, m along its height. out: which way is outside: a place inside it for each row, or one way for all.
        joint: a name, shares, or a function of the points. hard: edges between its columns stay sharp."""
        P = np.asarray(P, float)
        n, m = P.shape[:2]
        if uv is None:
            uv = np.stack(np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m), indexing="ij"), -1)
        if hard and m > 2:
            for j in range(m - 1):
                s.grid(P[:, j:j + 2], isl, joint, uv[:, j:j + 2], out, False, soft, tag)
            return
        i = np.arange(n * m).reshape(n, m)
        a, b, c, d = i[:-1, :-1].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel(), i[:-1, 1:].ravel()
        F, Q = np.vstack([np.column_stack([a, b, c]), np.column_stack([a, c, d])]), P.reshape(-1, 3)
        c = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]])
        if out is not None:
            o = np.asarray(out, float)
            way = np.broadcast_to(o, Q.shape)[F].mean(1) if o.ndim == 1 else (Q - np.repeat(o, m, 0))[F].mean(1)
            if (c * way).sum() < 0:
                F, c = F[:, ::-1], -c
        if up is not None and (c * np.asarray(up, float).reshape(-1, 3)[F].mean(1)).sum() < 0:
            F, c = F[:, ::-1], -c
        keep = np.linalg.norm(c, axis=1) > 1e-10
        F, c = F[keep], c[keep]
        N = np.zeros_like(Q)
        for k in range(3):
            np.add.at(N, F[:, k], c)
        l = np.linalg.norm(N, axis=1)
        same = np.linalg.norm(P[:, 0] - P[:, -1], axis=1).max() < 1e-6                      # round and closed: no seam in the light
        if same:
            q = N.reshape(n, m, 3)
            q[:, 0] = q[:, -1] = q[:, 0] + q[:, -1]
            N = q.reshape(-1, 3)
        for k in range(n):                                                                  # a point: all its corners look the same way
            for e in (0, -1):
                pass
        N = np.where(l[:, None] > 1e-10, N, unit(c.sum(0)))
        W = joint(Q, s) if callable(joint) else joint
        s.add(Q, F, uv.reshape(-1, 2), unit(N), isl, W, soft, tag)

    # ---------------------------------------------------------------------------------------- stiff things
    def scale(s, c, n, t, w, l, isl, joint, lift=.006, tip=.020, keel=.012, bow=0., roll=0., tag="scale", leaf=None):
        """A pointed scale: c the middle of its root, n outwards, t towards its tip; tip = how far the point stands off; bow = how round it lies across (1 / radius)."""
        n, t, q = frame(n, t)
        if roll:
            a = math.radians(roll)
            q, t = q * math.cos(a) + t * math.sin(a), t * math.cos(a) - q * math.sin(a)
        c = np.asarray(c, float)
        wide = leaf or LEAF
        if s.lod == 3:
            m = c + t * l * .36 + n * (lift + tip * .25 - bow * w * w / 8)
            P = np.array([[c + n * (lift + keel * .4), m - q * w / 2], [m + q * w / 2, c + t * l + n * (lift + tip)]])
            s.grid(P, isl, joint, np.array([[[.5, .22], [0, .36]], [[1, .36], [.5, 1]]]), n, tag=tag)
            return
        v = (np.array([0, .30, .58, .82, 1]), np.array([0, .36, .72, 1]), np.array([0, .45, 1]))[s.lod]
        u = np.array([-1, -.80, 0, .80, 1]) if s.lod == 0 and w > .11 else np.array([-1, 0, 1.])
        U, V = np.meshgrid(u, v, indexing="ij")
        half = wide(V) * w / 2
        h = lift + tip * V ** 1.3 + keel * (1 - np.abs(U)) * (.35 + .65 * np.sin(math.pi * np.clip(V, 0, 1) ** .8)) - bow * (U * half) ** 2 / 2
        P = c + q * (U * half)[..., None] + t * (V * l)[..., None] + n * h[..., None]
        s.grid(P, isl, joint, np.stack([U * wide(V) * .5 + .5, V], -1), n, tag=tag)

    def blade(s, path, flat, w, thick, isl, joint, taper=None, tag="blade"):
        """A blade with a ridge on both sides along a path; flat = which way it is broad."""
        path = np.asarray(path, float)
        n = len(path)
        a = np.linspace(0, 1, n)
        T = unit(np.gradient(path, axis=0))
        F = np.broadcast_to(np.asarray(flat, float), path.shape)
        F = unit(F - T * (F * T).sum(1, keepdims=True))
        B = np.cross(T, F)
        q = np.maximum(taper(a) if taper else 1 - a ** 2.2, 1e-4)
        e, b = F * (w / 2 * q)[:, None], B * (thick / 2 * np.minimum(1, q * 1.4))[:, None]
        if s.lod == 3:
            s.grid(np.stack([path + e, path - e], 1), isl, joint, tag=tag)
            return
        s.grid(np.stack([path + e, path + b, path - e, path - b, path + e], 1), isl, joint, None, path, True, tag=tag)

    def limb(s, path, r, isl, joint, sides=8, squash=1., up=None, ring=0., tag="limb", turn=None):
        """A round thing; r = its radius along it, a function of 0 to 1."""
        path = np.asarray(path, float)
        n = len(path)
        a = np.linspace(0, 1, n)
        T = unit(np.gradient(path, axis=0))
        u = np.asarray(Y if up is None else up, float)
        U = unit(u - T * (T @ u)[:, None])
        S = np.cross(T, U)
        q = np.maximum(r(a), 1e-4)
        if ring:
            q = q * (1 + ring * np.where(np.arange(n) % 2, 1, -1) * ss(1, .7, a))
        m = max(3, s.R(sides, 3)) + 1
        g = np.linspace(0, 2 * math.pi, m)
        P = path[:, None] + (S[:, None] * np.cos(g)[None, :, None] * squash + U[:, None] * np.sin(g)[None, :, None]) * q[:, None, None]
        s.grid(P, isl, joint, None, path, tag=tag)

    def path(s, points, n, least=1):
        return spline(points, s.R(n, least) + 1)

    def sword(s, c, out, broad, joint, blade=.30, w=.060, guard=.24, grip=.17, kind="brown", pommel="ball", bend=0., droop=0., isl="sword", root=-.06, point=0., tag="sword"):
        """A knight's sword stuck in at c: out = towards the pommel, broad = the way its guard goes; point = how much of its other end comes out again behind."""
        d = unit(out)
        g = np.asarray(broad, float)
        g = unit(g - d * (g @ d))
        h = np.cross(d, g)
        c = np.asarray(c, float)
        q = c + d * blade
        s.blade(c + d * np.linspace(root, blade, s.R(3) + 1)[:, None], g, w, .016, isl, joint, lambda a: .88 + .12 * a, tag)
        if point:
            s.blade(c + d * np.linspace(root, root - point, s.R(4) + 1)[:, None], g, w * .9, .016, isl, joint, lambda a: 1 - a ** 3, tag)
        s.hilt(q, d, g, h, joint, guard, grip, kind, pommel, bend, droop, tag)
        return q, d, g, h

    def hilt(s, q, d, g, h, joint, guard=.24, grip=.17, kind="brown", pommel="ball", bend=0., droop=0., tag="hilt"):
        if s.lod == 3:
            s.blade(np.array([q - g * guard / 2, q + g * guard / 2]), d, .040, .01, "guard", joint, lambda a: 1 + 0 * a, tag)
            s.blade(np.array([q, q + d * (grip + .04)]), g, .046, .01, "grip_" + kind, joint, lambda a: 1 + 0 * a, tag)
            return
        a = np.r_[-1.02, np.linspace(-1, 1, s.R(8, 2) + 1), 1.02]                           # closed at both ends
        G = q + g * (a * guard / 2)[:, None] + d * (bend * a ** 2 + droop * a)[:, None]
        w = np.where(np.abs(a) > 1, .001, .011 + .010 * np.abs(a) ** 3 + .008 * np.exp(-(a / .20) ** 2))
        s.limb(G, lambda t: w, "guard", joint, 6, up=d, tag=tag)
        s.limb(q + d * np.linspace(.004, grip, s.R(5, 2) + 1)[:, None], lambda t: .017 + .0045 * np.sin(math.pi * t), "grip_" + kind, joint, 7, up=g, tag=tag)
        e = q + d * (grip + .022)
        if pommel == "ball":
            s.limb(e + d * np.linspace(-.032, .032, s.R(6, 4))[:, None], lambda t: .034 * np.sqrt(np.maximum(1 - (2 * t - 1) ** 2, 0)), "pommel", joint, 8, up=g, tag=tag)
        elif pommel == "spike":
            s.limb(e + d * np.linspace(-.025, .080, s.R(5, 3))[:, None], lambda t: np.interp(t, [0, .25, .5, 1], [.015, .030, .018, 0]), "pommel", joint, 6, up=g, tag=tag)
        elif pommel == "disc":
            a = np.linspace(0, 2 * math.pi, s.R(14, 5) + 1)
            r, y = np.array([0, .036, .045, .036, 0]), np.array([.019, .016, 0, -.016, -.019])
            P = e + d * .015 + (g * np.cos(a)[:, None, None] + d * np.sin(a)[:, None, None]) * r[None, :, None] + h * y[None, :, None]
            s.grid(P, "pommel", joint, None, np.repeat((e + d * .015)[None], len(a), 0), tag=tag)

    def knot(s, q, d, g, at, joint, down, bend=0., isl="grip_teal", tag="strip"):
        """Cloth tied round a sword's guard: three turns, the knot in front of them. q, d, g: as `sword` gives them; at: how far out on the guard; bend: how far the guard is bent there. Gives back where the loose end begins (inside the knot)."""
        p = np.asarray(q, float) + g * at + d * bend
        x = np.linspace(0, 1, s.R(12, 2) + 1)
        x, w = np.r_[-.03, x, 1.03], np.r_[.008, .0235 + .0065 * np.abs(np.sin(3 * np.pi * np.clip(x, .04, .96))), .008]
        s.limb(p + g * (.068 * (x - .5))[:, None], lambda t: w, isl, joint, 9, up=d, tag=tag)
        if s.lod < 3:
            o = unit(np.cross(g, unit(down)))
            for e in ((1, -1) if s.lod < 2 else (1,)):
                c = p + o * e * .026 + unit(down) * .012
                s.limb(c + unit(g * .6 + d * e) * np.linspace(-.021, .021, s.R(6, 3) + 1)[:, None], lambda t: .0165 * np.sqrt(np.maximum(1 - (2 * t - 1) ** 2, .02)), isl, joint, 7, up=o, tag=tag)
        return p + unit(down) * .004

    def torn(s, c, n, joint, count=5, out=.030, w=.055, l=.075, turn=0., isl=lambda k: f"scale{5 + k % 3}"):
        """The steel where something went through: torn open in points that are bent outwards."""
        if s.lod > 1:
            return
        n, t, q = frame(n, (.3, .4, -.8))
        for k in range(count):
            a = turn + 2 * math.pi * k / count
            e = t * math.cos(a) + q * math.sin(a)
            m = (1., .72, .88)[k % 3]
            s.scale(np.asarray(c, float) + e * out + n * .010, n * .8 - e * .6, e * .8 + n * .6, w * m, l * m, isl(k), joint, lift=0., tip=.004, keel=.004, tag="torn")

    def gem(s, c, n, t, r, joint, long=1.45, isl="gem"):
        """A blue stone, cut to a point, in gilt claws."""
        n, t, q = frame(n, t)
        c = np.asarray(c, float)
        m = s.R(6, 4) + 1
        a = np.linspace(0, 2 * math.pi, m)
        O = np.stack([t * long * math.cos(k) + q * math.sin(k) for k in a])
        s.grid(np.stack([c + O * r * k + n * h * r / .040 for k, h in ((1.0, .004), (.72, .022), (.0, .027))], 1), isl, joint, None, np.repeat((c - n * .05)[None], m, 0), hard=False, tag="gem")
        if s.lod < 2:
            s.limb(c + O * r * 1.10 + n * .006, lambda k: 0 * k + r * .20, "gilt", joint, 5, up=n, tag="gilt")

    # ---------------------------------------------------------------------------------------- cloth
    def web(s, a, b, isl, joint, cut=.2, sag=.03, nu=6, nv=10, tag="web", jag=None):
        """Cloth between two ribs a and b (n, 3): its free edge is drawn in between them by `cut`, and it bellies by `sag`. jag: how the edge is torn, a share of its length for each point."""
        n = len(a)
        S, v = np.linspace(0, 1, s.R(nu, 2) + 1), np.linspace(0, 1, s.R(nv, 3) + 1)
        P = np.zeros((len(S), len(v), 3))
        g = lambda A, x: np.stack([np.interp(x, np.arange(n), A[:, k]) for k in range(3)], 1)
        for i, q in enumerate(S):
            x = v * min(1, 1 - cut * math.sin(math.pi * q) ** .8 + (jag[i % len(jag)] if jag is not None and 0 < i < len(S) - 1 else 0)) * (n - 1)
            A, B = g(a, x), g(b, x)
            m = unit(np.cross(B - A, np.gradient(A, axis=0)))
            P[i] = A * (1 - q) + B * q + m * (sag * math.sin(math.pi * q) * np.sin(math.pi * .75 * v))[:, None]
        s.grid(P, isl, joint, soft=True, tag=tag)

    def rag(s, c, down, wide, length, w, isl, joint, low=None, much=.8, curl=.045, tag="rag", nu=3, nv=8):
        """A strip of cloak from c; `joint` holds it, `low` swings its end."""
        d, q = unit(down), unit(wide)
        a = np.linspace(0, 1, s.R(nv, 3) + 1)[:, None]
        o = np.cross(d, q)
        line = np.asarray(c, float) + d * length * a + o * curl * np.sin(a * 5) * a
        P = np.stack([line + q * w * x * (.35 + .65 * ss(0, .35, a)) + o * .014 * math.cos(x * 5) for x in np.linspace(-.5, .5, s.R(nu, 1) + 1)], 0)
        k = np.tile(much * ss(.05, .8, a), (len(P), 1, 1)).reshape(-1, 1)
        W = s.w(joint)[None] * (1 - k) + (s.w(low)[None] if low else s.w(joint)[None]) * k
        s.grid(P, isl, W, soft=True, tag=tag)

    # ---------------------------------------------------------------------------------------- hide, fur, rope
    def rows(s, joint, n):
        """Weights for n points: a name, shares, or one row for each point."""
        return joint if isinstance(joint, np.ndarray) and joint.ndim == 2 else np.tile(s.w(joint), (n, 1))

    def rope(s, path, r, joint, isl="rope", sides=5, pitch=117., tag="rope", least=2, close=False):
        """A rope along these points, with as many of them as the level needs; joint: a name, shares, or a row for each point. pitch: how long one round of its picture is, in radii."""
        P = np.asarray(path, float)
        W = s.rows(joint, len(P))
        k = np.unique(np.round(np.linspace(0, len(P) - 1, s.R(len(P) - 1, least) + 1)).astype(int))
        l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))][k] / (r * pitch)
        P, W = P[k], W[k]
        T = unit(np.gradient(P, axis=0))
        if close:
            T[0] = T[-1] = unit(T[0] + T[-1])
        u = np.array([.31, .87, .38])
        U = unit(u - T * (T @ u)[:, None])
        S, m = np.cross(T, U), max(3, s.R(sides, 3)) + 1
        g = np.linspace(0, 2 * math.pi, m)
        Q = P[:, None] + (S[:, None] * np.cos(g)[None, :, None] + U[:, None] * np.sin(g)[None, :, None]) * r
        s.grid(Q, isl, np.repeat(W, m, 0), np.stack(np.meshgrid(l, np.linspace(0, 1, m), indexing="ij"), -1), P, tag=tag)

    def fur(s, P, N, D, L, W, strips, w0, w1=None, seg=2, droop=.25, twist=.5, seed=1, lift=.02, taper=.45, up=1.5, tag="fur"):
        """Tufts of hair (as the horse's, t1_helpers.fur): roots P on a hide with the normals N, directions D, lengths L, widths W; strips: the pictures; w0 at the root, w1 at the tip. They take their light from the hide, not from their own flat cards."""
        n, r = len(P), np.random.default_rng(seed)
        if not n:
            return
        w0 = s.rows(w0, n)
        w1 = w0 if w1 is None else s.rows(w1, n)
        L, W = (np.broadcast_to(np.asarray(q, float), n) * f for q, f in ((L, (1, 1.02, 1.08, 1.25)[s.lod]), (W, (1, 1.42, 1.85, 3.1)[s.lod])))
        pick, turn, a = r.integers(0, len(strips), n), r.random(n) < .5, r.uniform(-twist, twist, n)[:, None]
        if s.lod:
            k = np.sort(r.permutation(n)[:max(3, int(n * (1, .44, .23, .050)[s.lod]))])
            P, N, D, L, W, w0, w1, pick, turn, a = (np.asarray(q)[k] for q in (P, N, D, L, W, w0, w1, pick, turn, a))
        n, seg = len(P), (seg, min(seg, 2), 1, 1)[s.lod]
        N, d = unit(N), unit(D)
        side = unit(np.cross(d, N))
        side = side * np.cos(a) + N * np.sin(a)
        pts = [np.asarray(P, float)]
        for _ in range(seg):
            d = unit(d - Y * droop / seg)
            d = unit(d - N * np.minimum((d * N).sum(1, keepdims=True) - lift, 0))
            pts.append(pts[-1] + d * (L / seg)[:, None])
        C, t = np.stack(pts, 1), np.linspace(0, 1, seg + 1)
        w = W[:, None] * (.78 + .5 * np.sin(np.pi * np.clip(t * .85 + .08, 0, 1))[None]) * (1 - (1 - taper) * t[None] ** 2) / 1.2
        V = np.stack([C - side[:, None] * w[..., None] / 2, C + side[:, None] * w[..., None] / 2], 2)
        nr = unit(np.stack([N * up - side * .5, N * up + side * .5], 1))[:, None] * np.ones((1, seg + 1, 1, 1))
        k = ss(.15, .9, t)[None, :, None, None]
        we = w0[:, None, None] * (1 - k) + w1[:, None, None] * k + np.zeros((1, 1, 2, 1))
        u = np.where(turn[:, None, None], np.array([1., 0])[None, None], np.array([0., 1])[None, None]) * np.ones((1, seg + 1, 1))
        uv = np.stack([u, np.broadcast_to(t[None, :, None], u.shape)], -1)
        q = np.arange(seg)[:, None] * 2 + np.array([[0, 1, 3, 0, 3, 2]])
        for i, name in enumerate(strips):
            m = np.flatnonzero(pick == i)
            if len(m):
                F = (np.arange(len(m))[:, None, None] * 2 * (seg + 1) + q[None]).reshape(-1, 3)
                s.add(V[m].reshape(-1, 3), F, uv[m].reshape(-1, 2), nr[m].reshape(-1, 3), name, we[m].reshape(-1, we.shape[-1]), True, tag)


LEAF = curve([0, .28, .55, .80, 1], [.80, 1.0, .90, .50, 0.])                                # as the horse's scales (t4_lib.WIDE)
NARROW = curve([0, .28, .55, .80, 1], [.30, .80, .95, .55, 0.])


class Skin:
    """A sheet as a close net of points with their weights: a place, its way out and its joints for u and v from 0 to 1."""

    def __init__(s, P, W, out):
        s.P, s.W = np.asarray(P, float), W
        a, b = np.gradient(s.P, axis=0), np.gradient(s.P, axis=1)
        n = np.cross(a, b)
        l = np.linalg.norm(n, axis=-1)
        n = np.where((l > 1e-12)[..., None], n, 0)
        o = np.asarray(out, float)
        o = np.broadcast_to(o, s.P.shape) if o.ndim == 1 else s.P - o[:, None]                    # one way for all, or a place inside it for each row
        s.N = unit(n) * np.sign((n * o).sum() + 1e-30)

    def _s(s, A, u, v):
        n, m = A.shape[:2]
        x, y = np.clip(np.asarray(u, float), 0, 1) * (n - 1), np.clip(np.asarray(v, float), 0, 1) * (m - 1)
        i, j = np.minimum(x.astype(int), n - 2), np.minimum(y.astype(int), m - 2)
        a, b = (x - i)[..., None], (y - j)[..., None]
        return A[i, j] * (1 - a) * (1 - b) + A[i + 1, j] * a * (1 - b) + A[i, j + 1] * (1 - a) * b + A[i + 1, j + 1] * a * b

    def n(s, u, v):
        return unit(s._s(s.N, u, v))

    def at(s, u, v, d=0.):
        u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
        return s._s(s.P, u, v) + s.n(u, v) * np.asarray(d, float)[..., None]

    def w(s, u, v):
        u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
        if not isinstance(s.W, np.ndarray):
            return s.W
        q = s._s(s.W, u, v)
        return q.reshape(-1, q.shape[-1])

    def metres(s, u, v):
        """How long one whole of u and of v is there."""
        e = .02
        return tuple(float(np.linalg.norm(s._s(s.P, *b) - s._s(s.P, *a))) / l for a, b, l in (((max(u - e, 0), v), (min(u + e, 1), v), min(u + e, 1) - max(u - e, 0)), ((u, max(v - e, 0)), (u, min(v + e, 1)), min(v + e, 1) - max(v - e, 0))))

    def lay(s, b, isl, nu, nv, d=.01, uv=None, tag=None, least=(3, 3)):
        """The sheet itself; nu: how many rows, or where they lie."""
        u, v = np.linspace(0, 1, b.R(nu, least[0]) + 1) if np.isscalar(nu) else np.asarray(nu), np.linspace(0, 1, b.R(nv, least[1]) + 1)
        U, V = np.meshgrid(u, v, indexing="ij")
        d = d + (0, .003, .010, .018)[b.lod]
        b.grid(s.at(U, V, d + 0 * U), isl, s.w(U, V), uv(U, V) if uv else np.stack([U, V], -1), tag=tag, up=s.n(U, V))

    def strew(s, n, r, where=None, box=(0, 1, 0, 1), g=48):
        """n places, evenly by area; where(u, v) from 0 to 1 thins them out."""
        u, v = np.meshgrid(np.linspace(box[0], box[1], g + 1), np.linspace(box[2], box[3], g + 1), indexing="ij")
        P = s._s(s.P, u, v)
        a = np.linalg.norm(np.cross(P[1:, :-1] - P[:-1, :-1], P[:-1, 1:] - P[:-1, :-1]), axis=-1)
        if where is not None:
            a = a * np.clip(where((u[1:, 1:] + u[:-1, :-1]) / 2, (v[1:, 1:] + v[:-1, :-1]) / 2), 0, 1)
        c = np.cumsum(a.ravel())
        i, j = np.unravel_index(np.minimum(np.searchsorted(c, (np.arange(n) + r.random(n)) / n * c[-1]), len(c) - 1), a.shape)
        return box[0] + (i + r.random(n)) / g * (box[1] - box[0]), box[2] + (j + r.random(n)) / g * (box[3] - box[2])

    def flow(s, u, v, du, dv, up):
        """Directions on it: du along u, dv along v, up off it."""
        e = .01
        a, b = unit(s._s(s.P, np.minimum(u + e, 1), v) - s._s(s.P, np.maximum(u - e, 0), v)), unit(s._s(s.P, u, np.minimum(v + e, 1)) - s._s(s.P, u, np.maximum(v - e, 0)))
        f = lambda q: (np.asarray(q, float) + 0 * u)[..., None]
        return unit(a * f(du) + b * f(dv) + s.n(u, v) * f(up))


LEAF = curve([0, .28, .55, .80, 1], [.80, 1.0, .90, .50, 0.])                                # as the horse's scales (t4_lib.WIDE)
NARROW = curve([0, .28, .55, .80, 1], [.30, .80, .95, .55, 0.])
