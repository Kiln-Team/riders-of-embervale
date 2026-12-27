# SPDX-License-Identifier: MIT
"""plates.py: hard plates as geometry: tubes and open shields with a thick rolled edge, keels, rows of beads, grains, dents and chips, each fixed to its joint; and the soft folded skin between them.

A shape is a net of rows (u, along the axis) and columns (the angle round it). First the plain surface, then everything that stands out of it, in metres along its normal. All of one side (x > 0);
the other side is built again with its own grain and mirrored, so that no two sides are the same."""
import numpy as np

D = np.pi / 180
COARSE = 1.32
ALONG = 1.45          # keels run along a plate: along it the net can be coarser than round it
FAR = [1.]          # what stands farther from the camera is built coarser
A = lambda *v: np.array(v, float)  # noqa: E731


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def ease(x, a, b):
    k = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


def bell(d, r):
    return np.exp(-(np.asarray(d, float) / r) ** 2)


def tab(u, rows):
    """A table (place, values ...) as smooth curves that never swing past their points."""
    R = np.array(rows, float)
    x, Y, u = R[:, 0], R[:, 1:], np.clip(np.asarray(u, float), R[0, 0], R[-1, 0])
    h, d = np.diff(x), np.diff(Y, axis=0) / np.diff(x)[:, None]
    m = np.zeros_like(Y)
    m[0], m[-1] = d[0], d[-1]
    if len(x) > 2:
        w1, w2 = (2 * h[1:] + h[:-1])[:, None], (h[1:] + 2 * h[:-1])[:, None]
        ok = d[:-1] * d[1:] > 0
        with np.errstate(divide='ignore', invalid='ignore'):
            m[1:-1] = np.where(ok, (w1 + w2) / (w1 / d[:-1] + w2 / d[1:]), 0)
    i = np.clip(np.searchsorted(x, u, 'right') - 1, 0, len(x) - 2)
    t = ((u - x[i]) / h[i])[..., None]
    H = h[i][..., None]
    return (2 * t ** 3 - 3 * t ** 2 + 1) * Y[i] + (t ** 3 - 2 * t ** 2 + t) * H * m[i] + (-2 * t ** 3 + 3 * t ** 2) * Y[i + 1] + (t ** 3 - t ** 2) * H * m[i + 1]


def way(pts, n=400):
    """A smooth line through the points, evenly walked: u (0..1) -> place."""
    P = np.array(pts, float)
    if len(P) == 2:
        P = np.stack([P[0], P[0] * .67 + P[1] * .33, P[0] * .33 + P[1] * .67, P[1]])
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    t = np.linspace(0, len(P) - 1 - 1e-9, n)
    i, f = t.astype(int), (t % 1)[:, None]
    a, b, c, d = Q[i], Q[i + 1], Q[i + 2], Q[i + 3]
    X = .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X, axis=0), axis=1))]
    f = lambda u: np.stack([np.interp(np.asarray(u, float) * s[-1], s, X[:, k]) for k in range(3)], -1)  # noqa: E731
    f.long = float(s[-1])
    return f


def _hash(i, seed):
    x = (i[..., 0] * 73856093 ^ i[..., 1] * 19349663 ^ i[..., 2] * 83492791 ^ (seed * 2654435761 & 0x7fffffff)) & 0xffffffff
    x = ((x ^ (x >> 15)) * 2246822519) & 0xffffffff
    x = ((x ^ (x >> 13)) * 3266489917) & 0xffffffff
    return ((x ^ (x >> 16)) & 0xffffff) / 0xffffff


def noise(P, scale, seed=0, octaves=1):
    """Even noise in space, -1..1."""
    out, amp, tot = 0, 1., 0
    for o in range(octaves):
        X = np.asarray(P, float) * scale * 2 ** o + 17.3 * o
        i = np.floor(X).astype(np.int64)
        f = X - i
        f = f * f * (3 - 2 * f)
        v = 0
        for a in (0, 1):
            for b in (0, 1):
                for c in (0, 1):
                    w = (f[..., 0] if a else 1 - f[..., 0]) * (f[..., 1] if b else 1 - f[..., 1]) * (f[..., 2] if c else 1 - f[..., 2])
                    v = v + w * _hash(i + np.array([a, b, c]), seed + o)
        out, tot, amp = out + amp * (2 * v - 1), tot + amp, amp * .5
    return out / tot


def spread(a, b, n, *more):
    """n places from a to b, closer together round the places in more: (place, width, how much closer)."""
    x = np.linspace(a, b, 2001)
    w = np.ones_like(x)
    for p, r, k in more:
        w += k * bell(x - p, r)
    s = np.r_[0, np.cumsum((w[1:] + w[:-1]) / 2)]
    return np.interp(np.linspace(0, s[-1], n), s, x)


class Herself:
    """All the pieces."""

    def __init__(self, names):
        self.names, self.parts, self.side, self.piece = list(names), {}, 1, 0

    def on(self, joint, n):
        """joint: a name, or a list of (name, weights of every corner)."""
        W = np.zeros((n, len(self.names)))
        for j, w in ([(joint, 1.)] if isinstance(joint, str) else joint):
            if self.side < 0 and j.endswith('_L'):
                j = j[:-1] + 'R'
            W[:, self.names.index(j)] += w
        return W

    def put(self, kind, P, F, joint, **about):
        """about: what the paint wants to know of every corner: keel, rim, soft, long, tone ..."""
        P, F = np.asarray(P, float), np.asarray(F, int)
        W = self.on(joint, len(P))
        if self.side < 0:
            P, F = P * (-1, 1, 1), F[:, ::-1]
        self.piece += 1
        import sys
        f_ = sys._getframe(1)
        f_ = f_ if f_.f_code.co_name not in ('give', 'horn', 'ball') else f_.f_back
        self.cost = getattr(self, 'cost', {})
        k_ = (kind, f_.f_code.co_name if f_.f_code.co_name not in ('bristle', 'folds') else f_.f_back.f_code.co_name)
        self.cost[k_] = self.cost.get(k_, 0) + len(F)
        self.cost['domes'] = self.cost.get('domes', 0) + int(np.sum(np.asarray(about.get('dot', 0)) == 1.) * 9)
        about = {k: np.broadcast_to(np.asarray(v, float), len(P)) for k, v in about.items()}
        about['tone'] = np.full(len(P), (self.piece * .6180340) % 1)
        self.parts.setdefault(kind, []).append((P, F, W, about))

    def write(self, out, rig, colours, extra):
        z = dict(names=np.array(self.names), **{k: rig[k] for k in ('head', 'tip', 'parent', 'seat')}, **extra)
        said = {}
        for kind, L in self.parts.items():
            at = np.cumsum([0] + [len(p) for p, *_ in L])
            W = np.vstack([w for _, _, w, _ in L])
            J = np.argsort(-W, axis=1)[:, :4]
            w = np.take_along_axis(W, J, 1)
            z[kind + '.P'] = np.vstack([p for p, *_ in L]).astype('f4')
            z[kind + '.F'] = np.vstack([f + a for (_, f, *_), a in zip(L, at)]).astype('i4')
            z[kind + '.J'], z[kind + '.W'] = J.astype('i2'), (w / w.sum(1, keepdims=True)).astype('f4')
            z[kind + '.colour'] = np.array(colours[kind], float)
            for k in sorted({k for *_, a in L for k in a}):
                z[f'{kind}.{k}'] = np.concatenate([a.get(k, np.zeros(len(p))) for p, _, _, a in L]).astype('f4')
            said[kind] = len(z[kind + '.F'])
        np.savez_compressed(out, **z)
        return said


# ------------------------------------------------------------------------------------------------------------------- nets
def net(n, m, closed):
    i, j = np.meshgrid(np.arange(n - 1), np.arange(m if closed else m - 1), indexing='ij')
    k = (j + 1) % m
    q = np.stack([i * m + j, i * m + k, (i + 1) * m + k, (i + 1) * m + j], -1).reshape(-1, 4)
    return np.vstack([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])


def normals(P, closed):
    du = np.gradient(P, axis=0)
    if closed:
        dv = (np.roll(P, -1, 1) - np.roll(P, 1, 1))
    else:
        dv = np.gradient(P, axis=1)
    return unit(np.cross(dv, du))


class Plate:
    """One plate on the way of being made. axis: points of its middle line; up: what side is up; size: rows (u, half width, up, down, squareness)."""

    def __init__(self, axis, up, size, cell=.012, arc=None, ends=(0., 0.), close=(), near=(), seed=0, shape=None, most=(400, 400), show=False, fine=False):
        self.show, self.fine = show, fine if fine == 'hand' else fine and FAR[0] <= 1.05          # fine: seen close, rounder grains
        self.rng, self.seed, self.closed = np.random.default_rng(seed), seed, arc is None
        cell, cell2 = (cell * COARSE * FAR[0] * ALONG, cell * COARSE * FAR[0]) if np.isscalar(cell) else (cell[0] * COARSE * FAR[0], cell[1] * COARSE * FAR[0])          # along, and round it
        self.dots = []          # beads and grains are small domes of their own: sharp at any distance, and the plate under them can be coarse
        self.axis = way(axis)
        L = self.long = self.axis.long
        n = int(np.clip(L * (1 + .12 * len(near)) / cell, 6, most[0]))
        self.u = spread(0, 1, n, *[(p, r / L, k) for p, r, k in near])
        s = tab(np.linspace(0, 1, 30), size)
        round_ = np.pi * (s[:, 0] + (s[:, 1] + s[:, 2]) / 2).max() * ((1 if self.closed else (arc[1] - arc[0]) / 360))
        m = int(np.clip(round_ * (1 + .03 * len(close)) / cell2, 8, most[1]))
        r = (s[:, 0].max() + s[:, 1].max()) / 2
        a = (0, 360) if self.closed else arc
        self.th = spread(a[0], a[1], m + 1 if self.closed else m, *[(p + k, 1.6 * cell2 / r / D, 1.4) for p in close for k in ((-360, 0, 360) if self.closed else (0,))])
        if self.closed:
            self.th = self.th[:-1]
        U, T = np.meshgrid(self.u, self.th, indexing='ij')
        self.U, self.T = U, T
        if shape is not None:          # the ends need not be straight: u (and the angle) as a function of both
            U, T = shape(U, T)
        self.up, self.size = A(*up) if np.ndim(up) == 1 else up, size
        self.P = self.at(U, T)
        self.N = normals(self.P, self.closed)
        self.h = np.zeros(U.shape)
        self.grain, self.big = (.032, .024), None          # the fine grain: how long, how wide its hills are (metres); big: where the coarser ones stand
        self.keel_, self.rim_, self.scar_ = np.zeros(U.shape), np.zeros(U.shape), np.zeros(U.shape)

    def frame(self, u):
        e = 1e-3
        u = np.clip(np.asarray(u, float), 0, 1)
        T = unit(self.axis(np.clip(np.asarray(u, float) + e, 0, 1)) - self.axis(np.clip(np.asarray(u, float) - e, 0, 1)))
        up = self.up if self.up.ndim == 1 else np.stack([np.interp(u, np.linspace(0, 1, len(self.up)), self.up[:, k]) for k in range(3)], -1)
        U = unit(up - T * (T @ up if up.ndim == 1 else (T * up).sum(-1))[..., None])
        return T, np.cross(U, T), U

    def at(self, u, th):
        """The plain surface."""
        u, th = np.broadcast_arrays(np.asarray(u, float), np.asarray(th, float))
        T, S, U = self.frame(u)
        C = self.axis(u) + T * (np.minimum(u, 0) + np.maximum(u - 1, 0))[..., None] * self.long
        q = tab(u, self.size)
        a, b, e = q[..., 0], np.where(np.sin(th * D) >= 0, q[..., 1], q[..., 2]), q[..., 3]
        c, s = np.cos(th * D), np.sin(th * D)
        r = (np.abs(c / a) ** e + np.abs(s / b) ** e) ** (-1 / e)
        x, y = r * c, r * s
        if q.shape[-1] > 4:          # a blade: it runs out into an edge above and below
            x = x * (1 - q[..., 4] * np.clip(np.abs(y / b), 0, 1) ** 1.7)
        return C + S * x[..., None] + U * y[..., None]

    # -- what stands out
    def ridge(self, th, u0, u1, high, wide, bead=None, fade=.06, grow=0., jag=.25, worn=0., flat=0., stretch=1., lost=0.):
        """A keel along the plate at the angle th (a number or a pair, front and rear). bead: (radius, height, step in metres). grow: how much higher at its end."""
        a, b = (th, th) if np.isscalar(th) else th
        line = lambda u: self.at(u, a + (b - a) * np.clip((u - u0) / (u1 - u0), 0, 1))  # noqa: E731
        K = line(self.U[:, 0])
        d = np.linalg.norm(self.P - K[:, None], axis=2)
        on = ease(self.U, u0 - fade, u0 + fade) * (1 - ease(self.U, u1 - fade * .5, u1 + fade * .5)) * (1 + grow * ease(self.U, u0, u1))
        k = np.minimum(bell(d, wide) * (1 + .6 * worn), 1) * on          # worn: its crest is rubbed flat
        self.h += high * k
        self.keel_ = np.maximum(self.keel_, k)
        if bead:
            r, hb, step = bead
            x = np.linspace(u0, u1, 300)
            L = line(x)
            s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]
            n = max(1, int(s[-1] / step))
            c = (np.arange(n) + .5 + self.rng.uniform(-jag, jag, n)) / n * s[-1]
            uc = np.interp(c, s, x)
            old = np.clip(.95 + 1.1 * noise(np.stack([c * 7, 0 * c + th if np.isscalar(th) else 0 * c + a, 0 * c + self.seed], -1), 1., self.seed), .12, 1.25)
            X = np.stack([np.interp(c, s, L[:, k]) for k in range(3)], 1)
            r_, h_ = r * self.rng.uniform(.75, 1.2, n) * (.7 + .3 * old), hb * old * self.rng.uniform(.7, 1.2, n) * (1 + grow * (uc - u0) / (u1 - u0))
            ok = self.rng.random(n) >= lost
            self.beads(X[ok], r_[ok], h_[ok], .35, flat, stretch)

    def beads(self, X, r, h, lean=.35, flat=0., stretch=1.):
        """Domes at places near the surface; lean: how far their tips point to the plate's end."""
        n = len(X)
        self.dots.append((np.asarray(X, float), np.broadcast_to(r, n), np.broadcast_to(h, n), np.full(n, lean), np.broadcast_to(flat, n), np.broadcast_to(stretch, n)))

    def grains(self, many, r, h, where=None, apart=1.45, few=2.2, size=None, stretch=1., flat=0., free=0.):
        """many: a square metre; r, h: from, to. where: (u, angle) -> how many of them stay and how high, 0..1."""
        e = np.linalg.norm(np.cross(np.gradient(self.P, axis=0), np.gradient(self.P, axis=1)), axis=2)
        n = int(e.sum() * many)
        if not n:
            return
        k = self.rng.choice(e.size, n, p=(e / e.sum()).ravel())
        i, j = np.unravel_index(k, e.shape)
        X = self.P[i, j] + self.rng.normal(0, .004, (n, 3))
        w = np.ones(n) if where is None else where(self.U[i, j], self.T[i, j])
        w = w * (1 - free * self.keel_[i, j])          # free: none on the keels
        keep = self.rng.random(n) < w
        i, j, X, w = i[keep], j[keep], X[keep], w[keep]
        f = self.rng.random(len(X)) ** few          # many small ones, few large
        if size is not None:          # and larger in one place than in another
            f = np.clip(f * .55 + .6 * size(self.U[i, j], self.T[i, j]) - .15, 0, 1)
        o_ = np.argsort(-f)
        X, w, f = X[o_], w[o_], f[o_]
        q = (r[0] + (r[1] - r[0]) * f) * apart
        ok = np.ones(len(X), bool)
        for a in range(1, len(X)):          # the larger was there first
            ok[a] = not np.any(ok[:a] & (((X[:a] - X[a]) ** 2).sum(1) < (q[:a] + q[a]) ** 2))
        X, w, f = X[ok], w[ok], f[ok]
        self.beads(X, r[0] + (r[1] - r[0]) * f, (h[0] + (h[1] - h[0]) * f) * (.55 + .45 * w), .25, flat, stretch)

    def domes(self):
        """All beads as one small net: (places, triangles, how high on its dome 0..1, on which corner of the plate)."""
        if not self.dots:
            return None
        X, r, h, lean, flat, stretch = (np.concatenate(q) for q in zip(*self.dots))
        G = self.P.reshape(-1, 3)
        near = np.empty(len(X), int)
        for k in range(0, len(X), 128):
            near[k:k + 128] = ((X[k:k + 128, None] - G[None]) ** 2).sum(2).argmin(1)
        keep = (self.scar_.ravel()[near] < .35) & (h > .0015)
        X, r, h, lean, near, flat, stretch = X[keep], r[keep], h[keep], lean[keep], near[keep], flat[keep], stretch[keep]
        top = self.top()
        N = normals(top, self.closed).reshape(-1, 3)[near]
        N = unit(N + self.N.reshape(-1, 3)[near])
        T = unit(np.gradient(self.P, axis=0).reshape(-1, 3)[near])
        T = unit(T - N * (T * N).sum(1, keepdims=True))
        S = np.cross(N, T)
        off = X - G[near]
        B = top.reshape(-1, 3)[near] + off - N * (off * N).sum(1, keepdims=True)
        P, F, H, W, at = [], [], [], [], 0
        gn, gm = self.U.shape
        X0, N0 = top.reshape(-1, 3), normals(top, self.closed).reshape(-1, 3)

        def foot(V, i, sink):
            """Lays the foot of every grain on the finished surface: flat it would stand off where the plate bends away, and one would look under it."""
            row, col = np.divmod(near[i], gm)
            a, b = np.meshgrid(np.arange(-2, 3), np.arange(-2, 3), indexing='ij')
            cj = col[:, None] + b.ravel()
            q = np.clip(row[:, None] + a.ravel(), 0, gn - 1) * gm + (cj % gm if self.closed else np.clip(cj, 0, gm - 1))
            j = np.take_along_axis(q[:, None], ((V[:, :, None] - X0[q][:, None]) ** 2).sum(3).argmin(2)[..., None], 2)[..., 0]
            return V - N0[j] * (((V - X0[j]) * N0[j]).sum(2) + sink[:, None])[..., None]
        sizes = ((5, r < .0068, 1), (7, (r >= .0068) & (r < .0110), 1), (8, (r >= .0110) & (r < .0155), 1), (10, r >= .0155, 1)) if self.fine == 'hand' else ((6, r < .0095, 1), (8, (r >= .0095) & (r < .015), 1), (10, r >= .015, 1)) if self.fine else ((4, r < .0085, 0), (5, (r >= .0085) & (r < .0125), 0), (6, (r >= .0125) & (r < .018), 1), (8, r >= .018, 1))
        for sides, pick, mid in sizes:
            i = np.flatnonzero(pick)
            if not len(i):
                continue
            a = np.arange(sides) / sides * 2 * np.pi + self.rng.uniform(0, 6, len(i))[:, None]
            ring = T[i][:, None] * (np.cos(a) * stretch[i][:, None])[..., None] + S[i][:, None] * np.sin(a)[..., None]
            e = lambda q, z: B[i][:, None] + ring * (r[i] * q)[:, None, None] + N[i][:, None] * (h[i] * z)[:, None, None] + T[i][:, None] * (h[i] * np.maximum(z, 0) * lean[i])[:, None, None]  # noqa: E731,B023
            V = np.concatenate([foot(e(1.30 if mid else 1.24, 0.), i, (.0034 if self.fine == 'hand' else .0022) + .10 * r[i]), *([e(.74 + .06 * flat[i], .52 + .40 * flat[i])] if mid else []), (B[i] + N[i] * h[i][:, None] * (1. if mid else 1.12) + T[i] * (h[i] * lean[i])[:, None])[:, None]], 1)
            k = np.arange(sides)
            k1 = (k + 1) % sides
            f = np.vstack([np.stack([k, k1, sides + k1], 1), np.stack([k, sides + k1, sides + k], 1), np.stack([sides + k, sides + k1, np.full(sides, 2 * sides)], 1)]) if mid else np.stack([k, k1, np.full(sides, sides)], 1)
            m = (1 + mid) * sides + 1
            P.append(V.reshape(-1, 3)), F.append((f[None] + (np.arange(len(i)) * m)[:, None, None]).reshape(-1, 3) + at)
            H.append(np.tile(np.r_[np.zeros(sides), np.full(sides * mid, .6), 1.], len(i))), W.append(np.repeat(near[i], m))
            at += V.shape[0] * m
        P, F = np.vstack(P), np.vstack(F)
        n = np.cross(P[F[0, 1]] - P[F[0, 0]], P[F[0, 2]] - P[F[0, 0]])
        if n @ N[np.flatnonzero(next(p for _, p, _ in sizes if p.any()))[0]] < 0:
            F = F[:, ::-1]
        return P, F, np.concatenate(H), np.concatenate(W)

    def collar(self, end, wide, high, groove=.0, arc=None, row=None):
        """A raised band along an end (0 or 1), a groove behind it, and a row of beads (radius, height, step) on it."""
        d = self.away(end)
        k = ease(d, -.2 * wide, .15 * wide) * (1 - ease(d, .8 * wide, 1.35 * wide))
        w = 1. if arc is None else ease(self.T, arc[0] - 8, arc[0] + 8) * (1 - ease(self.T, arc[1] - 8, arc[1] + 8))
        self.h += (high * k - groove * bell(d - 1.75 * wide, .42 * wide)) * w
        self.rim_ = np.maximum(self.rim_, k * w)
        if row:
            r, hb, step = row
            i = np.abs(d.mean(1) - wide * .62).argmin()
            L = self.P[i] if arc is None else self.P[i][(self.th > arc[0]) & (self.th < arc[1])]
            if self.closed and arc is None:
                L = np.vstack([L, L[:1]])
            s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]
            n = max(3, int(s[-1] / step))
            c = (np.arange(n) + .5 + self.rng.uniform(-.2, .2, n)) / n * s[-1]
            self.beads(np.stack([np.interp(c, s, L[:, k]) for k in range(3)], 1), r * self.rng.uniform(.8, 1.15, n), hb * self.rng.uniform(.75, 1.2, n))

    def away(self, end):
        """Metres from an end, along the surface."""
        s = np.concatenate([np.zeros((1, self.P.shape[1])), np.cumsum(np.linalg.norm(np.diff(self.P, axis=0), axis=2), 0)])
        return s if end == 0 else s[-1] - s

    def edge(self):
        """Metres from the nearest edge of an open plate, round all four sides."""
        s = np.concatenate([np.zeros((self.P.shape[0], 1)), np.cumsum(np.linalg.norm(np.diff(self.P, axis=1), axis=2), 1)], 1)
        d = np.minimum(self.away(0), self.away(1))
        return d if self.closed else np.minimum(d, np.minimum(s, s[:, -1:] - s))

    def line(self, pts, high, wide, seed=None):
        """A furrow (high < 0) or a rib along places given as (u, angle)."""
        q = np.array(pts, float)
        t = np.linspace(0, 1, 160)
        k = tab(t, np.c_[np.linspace(0, 1, len(q)), q])
        X = self.at(k[:, 0], k[:, 1])
        d = np.full(self.U.shape, 9.)
        w = np.minimum(t, 1 - t)
        f = np.zeros(self.U.shape)
        for part in range(0, 160, 20):
            e = np.linalg.norm(self.P[:, :, None] - X[part:part + 20], axis=3)
            i = e.argmin(2)
            m = np.take_along_axis(e, i[..., None], 2)[..., 0]
            f = np.where(m < d, w[part + i], f)
            d = np.minimum(d, m)
        k = bell(d, wide) * ease(f, 0, .12)
        self.h += high * k
        return k

    def hollow(self, angles, deep, u0=.12, u1=.9):
        """The faces between neighbouring keels sink in."""
        a = np.sort(np.array(angles, float))
        t = (self.T - a[0]) % 360 + a[0] if self.closed else self.T
        b = np.r_[a, a[0] + 360] if self.closed else a
        i = np.clip(np.searchsorted(b, t, 'right') - 1, 0, len(b) - 2)
        f = np.clip((t - b[i]) / (b[i + 1] - b[i]), 0, 1)
        self.h -= deep * np.sin(np.pi * f) ** 2 * ease(self.U, u0 - .1, u0 + .12) * (1 - ease(self.U, u1 - .08, u1 + .08))

    def rough(self, amp, scale, octaves=2, seed=1):
        self.h += amp * noise(self.P, scale, self.seed * 7 + seed, octaves)

    def dent(self, u, th, r, deep):
        d = np.linalg.norm(self.P - self.at(u, th), axis=2) * (1 + .25 * noise(self.P, 9., self.seed + 5))
        k = np.maximum(1 - (d / r) ** 2, 0)
        self.h -= deep * k ** 1.5
        self.h += deep * .25 * bell(d - 1.05 * r, r * .16)
        self.scar_ = np.maximum(self.scar_, k)

    # -- finished
    def top(self):
        return self.P + self.N * self.h[..., None]

    def spot(self, u, th):
        """A place on the finished surface, and its normal."""
        i = np.abs(self.u - u).argmin()
        t = (self.th - th + 180) % 360 - 180 if self.closed else self.th - th
        j = np.abs(t).argmin()
        return self.top()[i, j], self.N[i, j], unit(self.top()[min(i + 1, len(self.u) - 1), j] - self.top()[max(i - 1, 0), j])

    def give(self, c, joint, thick=(.022, .022), deep=(.05, .05), cap=(False, False), kind='clay', **about):
        """Into the animal: the surface, its rolled edges and a hand's breadth of the inside. thick, deep: at both ends (a tube) or all round (an open plate). cap: that end is closed."""
        X, (n, m) = self.top(), self.U.shape
        P, F = [X.reshape(-1, 3)], [net(n, m, self.closed)]
        said = {'keel': [self.keel_.ravel()], 'rim': [self.rim_.ravel()], 'scar': [self.scar_.ravel()], 'long': [self.U.ravel()], 'under': [np.zeros(n * m)]}
        T_, S_, U_ = self.frame(self.u)
        lo, wi = self.grain
        k_ = .74 + .52 * ease(noise(np.c_[self.u * self.long * 5, 0 * self.u, 0 * self.u + self.seed], 1., self.seed + 3), -.5, .5)          # larger here, smaller there
        go = np.cumsum(np.r_[0, np.diff(self.u)] * self.long / (lo * k_))
        off = X - self.axis(self.u)[:, None]
        G = np.stack([np.broadcast_to(go[:, None], (n, m)), (off * S_[:, None]).sum(2) / (wi * k_)[:, None], (off * U_[:, None]).sum(2) / (wi * k_)[:, None]], -1) + self.rng.uniform(3, 60, 3)
        big = np.clip(.42 + 1.1 * noise(self.P, 5.5, self.seed + 9, 2), .06, 1) if self.big is None else self.big
        said |= {f'grain{k}': [G[..., k].ravel()] for k in range(3)} | {'big': [(big * (1 - .5 * self.keel_)).ravel()]}
        N = normals(X, self.closed)
        loops = [(np.arange(m), 0), ((n - 1) * m + np.arange(m), 1)] if self.closed else [(np.r_[np.arange(m), np.arange(1, n) * m + m - 1, (n - 1) * m + np.arange(m - 2, -1, -1), np.arange(n - 2, 0, -1) * m], 0)]
        count = n * m
        for loop, end in loops:
            L, NN = P[0][loop], N.reshape(-1, 3)[loop]
            t, dp = thick[end], deep[end]
            if self.closed and cap[end]:
                P.append(L.mean(0)[None]), [said[k].append(np.zeros(1) if k != 'long' else np.full(1, float(end))) for k in said]
                k = np.arange(m)
                f = np.stack([loop[k], loop[(k + 1) % m], np.full(m, count)], 1)
                F.append(f[:, ::-1] if end == 0 else f)
                count += 1
                continue
            NN, Q = self.N.reshape(-1, 3)[loop], self.P.reshape(-1, 3)[loop]          # the plain surface leads, not the beads on it
            G = unit(np.roll(Q, -1, 0) - np.roll(Q, 1, 0))
            for _ in range(4):
                G = unit(G + .7 * (np.roll(G, 1, 0) + np.roll(G, -1, 0)))
            out = np.cross(NN, G)
            if self.closed:
                T = self.frame(float(end))[0] * (1 if end else -1)
                out = out * np.sign((out * T).sum(1).mean())
            else:
                out = out * np.sign(((Q - self.P.reshape(-1, 3).mean(0)) * out)[:m].sum(1).mean())
            out = unit(out)
            prev, M = loop, len(loop)
            rings = [(np.sin(a) * t / 2, (1 - np.cos(a)) * t / 2) for a in np.linspace(0, np.pi, 4 if t < .016 else 5)[1:]] + [(-dp, t * 1.25 )]
            if self.closed and end == 0 and not self.show:
                rings = [(0., t * .5), (-dp, t)]
            sgn = self.closed and end == 1          # an open plate's loop runs the other way round
            for ix, (o, d) in enumerate(rings):
                if ix < len(rings) - 1:
                    P.append(L + out * o - NN * d)
                else:          # the last ring lies under the finished surface itself, a hand's breadth in: so it can never come through a sunken face
                    i_, j_ = np.divmod(loop, m)
                    a0, a1 = self.away(0).mean(1), self.away(1).mean(1)
                    k0, k1_ = int(np.searchsorted(a0, dp)), n - 1 - int((a1 > dp).sum())
                    i_ = np.clip(i_, min(k0, n // 2), max(n - 1 - max(k1_, 1), n // 2))
                    if not self.closed:
                        q_ = np.r_[0, np.cumsum(np.linalg.norm(np.diff(self.P[n // 2], axis=0), axis=1))]
                        kj = int(np.searchsorted(q_, dp))
                        j_ = np.clip(j_, kj, m - 1 - kj)
                    P.append(X[i_, j_] - N[i_, j_] * d)
                now = count + np.arange(M)
                k, k1 = np.arange(M), (np.arange(M) + 1) % M
                a, b, c_, d_ = prev[k], prev[k1], now[k1], now[k]
                f = np.vstack([np.stack([a, b, c_], 1), np.stack([a, c_, d_], 1)])
                F.append(f if sgn else f[:, ::-1])
                for kk in said:
                    v = {'rim': 1. if ix < len(rings) - 2 else 0., 'under': 0. if ix < len(rings) - 2 else 1.}.get(kk)
                    said[kk].append(np.full(M, v) if v is not None else said[kk][0][loop])
                prev, count = now, count + M
        said['open'] = [np.full(n * m, 1. if kind == 'clay' else 0.), np.zeros(count - n * m)]          # the plate's own outer face: only there loose sand can lie, not on its rolled rims, its inside, its grains
        said['dot'], said['own'] = [np.zeros(count)], [np.full(count, .5)]
        dome = self.domes()
        if dome:
            X, f, H, w = dome
            P.append(X), F.append(f + count), said['dot'].append(H)
            said['open'].append(np.zeros(len(X)))
            q = np.r_[0, np.cumsum(H == 1.)[:-1]]
            said['own'].append(np.random.default_rng(self.seed + 5).random(q.max() + 1)[q])          # every grain is worn in its own way
            for k in said:
                if k not in ('dot', 'open', 'own'):
                    said[k].append(said[k][0][w])
            extra = lambda v: np.r_[v, np.asarray(v)[w]] if np.ndim(v) else v  # noqa: E731
            about = {k: extra(v) for k, v in about.items()}
            joint = joint if isinstance(joint, str) else [(j, extra(v)) for j, v in joint]
        c.put(kind, np.vstack(P), np.vstack(F), joint, **({k: np.concatenate(v) for k, v in said.items()} | about))
        return self


# ------------------------------------------------------------------------------------------------------------------- small things
def horn(c, pts, rows, joint, kind='claw', sides=9, rings=12, up=(0, 1, 0), flat=1., **about):
    """A thorn, a claw, a tooth: points of its middle line, rows (u, radius)."""
    if FAR[0] > 1.1 and sides > 5:
        sides, rings = max(5, round(sides / FAR[0] ** .8)), max(5, round(rings / FAR[0] ** .8))
    w = way(pts, 120)
    u = np.linspace(0, 1, rings) ** .9
    X, r = w(u), tab(u, rows)[:, 0]
    T = unit(np.gradient(X, axis=0))
    up = A(*up)
    if np.abs(T @ up).max() > .8:
        up = np.eye(3)[np.abs(T).max(0).argmin()]
    S = unit(np.cross(up, T))
    U = np.cross(T, S)
    a = np.arange(sides) / sides * 2 * np.pi
    P = X[:, None] + S[:, None] * (np.cos(a)[None, :, None] * r[:, None, None] * flat) + U[:, None] * (np.sin(a)[None, :, None] * r[:, None, None])
    P = np.vstack([P.reshape(-1, 3), X[-1:] + T[-1:] * r[-1]])
    F = net(rings, sides, True)[:, ::-1]
    k = np.arange(sides)
    F = np.vstack([F, np.stack([(rings - 1) * sides + k, (rings - 1) * sides + (k + 1) % sides, np.full(sides, len(P) - 1)], 1)])
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    if (n * (P[F].mean(1) - X.mean(0))).sum() < 0:
        F = F[:, ::-1]
    c.put(kind, P, F, joint, long=np.r_[np.repeat(u, sides), 1.], **about)


def ball(c, at, r, joint, kind='eye', n=14, m=20, axis=(0, 1, 0), squash=1., **about):
    a, b = np.meshgrid(np.linspace(0, np.pi, n), np.arange(m) / m * 2 * np.pi, indexing='ij')
    z = unit(A(*axis))
    x = unit(np.cross(z, A(.3, .2, .9)))
    y = np.cross(z, x)
    V = (z * (np.cos(a) * squash)[..., None] + (x * np.cos(b)[..., None] + y * np.sin(b)[..., None]) * np.sin(a)[..., None])
    c.put(kind, A(*at) + V.reshape(-1, 3) * r, net(n, m, True), joint, long=(a / np.pi).ravel(), **about)


def bristle(c, at, N, T, long, joint, r=.0026, lean=.7, sag=.3):
    """A stiff hair: stands out of the horn and leans along T."""
    d, q = unit(N + T * lean), (T * .5 - N * .6) * sag
    horn(c, [at - d * .004, *(at + (d * k + q * k * k) * long for k in (.25, .5, .75, 1.))], [(0, r), (.5, r * .75), (1, r * .15)], joint, 'snag', 3, (5 if FAR[0] < 1.1 else 4) if long > .08 else 4)          # bends evenly over its whole length


def folds(c, axis, up, size, a, b, cell=.018, waves=4, deep=.012, kind='shell', turn=(.25, .75), seed=0, cap=(False, False)):
    """The soft skin of a joint: a sleeve with rings of folds that hangs on both neighbours."""
    p = Plate(axis, up, size, (cell * .8, cell * 1.35), seed=seed)
    w = np.sin(p.U * waves * 2 * np.pi + 1.3 * noise(p.P, 7., seed + 3))
    p.h += deep * (np.abs(w) ** .7 * np.sign(w)) * ease(p.U, 0, .1) * (1 - ease(p.U, .9, 1)) + .3 * deep * noise(p.P, 40., seed)
    k = ease(p.U, *turn).ravel()
    for e, q in enumerate(cap):
        k = np.r_[k, np.full(1 if q else (2 if e == 0 else 4) * p.U.shape[1], float(e))]
    p.give(c, [(a, 1 - k), (b, k)], (.004, .004), (.01, .01), cap, kind, soft=1.)
    return p


def ring(c, at, axis, R, r, joint, kind='clay', n=26, m=9, seed=0, **about):
    """A rim round something: a thick, slightly uneven ring."""
    z = unit(A(*axis))
    x = unit(np.cross(z, A(.3, .2, .9)))
    y = np.cross(z, x)
    a, b = np.meshgrid(np.arange(n) / n * 2 * np.pi, np.arange(m) / m * 2 * np.pi, indexing='ij')
    e = x * np.cos(a)[..., None] + y * np.sin(a)[..., None]
    q = r * (1 + .22 * np.sin(3 * a + seed) + .12 * np.sin(7 * a + 2 * seed))
    V = A(*at) + e * (R + q * np.cos(b))[..., None] + z * (q * np.sin(b))[..., None]
    f = net(n + 1, m, True)
    f = np.where(f >= n * m, f - n * m, f)
    P = V.reshape(-1, 3)
    k = np.cross(P[f[0, 1]] - P[f[0, 0]], P[f[0, 2]] - P[f[0, 0]]) @ (e[0, 0] * np.cos(b[0, 0]) + z * np.sin(b[0, 0]))
    c.put(kind, P, f if k > 0 else f[:, ::-1], joint, **about)
