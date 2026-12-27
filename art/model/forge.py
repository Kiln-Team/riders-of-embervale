"""Geometry helpers for the War Horse tack: smooth surfaces taken off the body by rays, plates, straps, tubes, UV islands.

Space: Blender's (X = the horse's left, -Y forward, Z up), metres, at the final 1.27 scale. Only the left half is modelled for
symmetric parts; `mirror=True` makes the right half with the same UVs.
"""
import json
import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

LOD = [1.0]            # resolution factor of the level being built


def R(n, lo=1):
    """A segment count at the current level of detail."""
    return max(lo, int(round(n * LOD[0])))


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def curve(xs, ys):
    """A smooth 1D function through points (monotone-ish cubic Hermite)."""
    xs = np.asarray(xs, float); ys = np.asarray(ys, float)
    d = np.gradient(ys, xs, axis=0)

    def f(x):
        x = np.clip(np.asarray(x, float), xs[0], xs[-1])
        k = np.clip(np.searchsorted(xs, x, side='right') - 1, 0, len(xs) - 2)
        h = xs[k + 1] - xs[k]; t = (x - xs[k]) / h
        if ys.ndim > 1:
            h = h[..., None]; t = t[..., None]
        return ((2 * t ** 3 - 3 * t ** 2 + 1) * ys[k] + (t ** 3 - 2 * t ** 2 + t) * h * d[k]
                + (-2 * t ** 3 + 3 * t ** 2) * ys[k + 1] + (t ** 3 - t ** 2) * h * d[k + 1])
    return f


# ------------------------------------------------------------------------------------------------ rays and surfaces
class Target:
    """Something to cast rays at: triangles as a BVH."""

    def __init__(self, V, F):
        self.V, self.F = V, F; self.t = BVHTree.FromPolygons([Vector(v) for v in V], [tuple(f) for f in F])

    @staticmethod
    def of(ob):
        me = ob.data
        return Target([v.co[:] for v in me.vertices], [p.vertices[:] for p in me.polygons])

    def far(self, o, d, reach=1.5):
        """Distance from o along d to the outermost hit (cast back from outside)."""
        o = Vector(o); d = Vector(d).normalized()
        hit = self.t.ray_cast(o + d * reach, -d, reach)
        return reach - hit[3] if hit[0] is not None else float('nan')

    def first(self, o, d, reach=1.5):
        """Distance from inside to the first skin."""
        hit = self.t.ray_cast(Vector(o), Vector(d).normalized(), reach)
        return hit[3] if hit[0] is not None else float('nan')

    def nearest(self, p):
        return self.t.find_nearest(Vector(p))


def fillnan(A):
    """Fill nan cells of a 2D array from their neighbours."""
    A = A.copy()
    for _ in range(400):
        m = np.isnan(A)
        if not m.any():
            break
        P = np.pad(A, 1, mode='edge')
        S = np.stack([P[:-2, 1:-1], P[2:, 1:-1], P[1:-1, :-2], P[1:-1, 2:]])
        c = (~np.isnan(S)).sum(0); s = np.nansum(S, 0)
        A = np.where(m & (c > 0), s / np.maximum(c, 1), A)
    return A


def blur(A, it, wrap_u=False):
    A = np.asarray(A, float)
    for _ in range(it):
        P = np.pad(A, [(1, 1), (1, 1)] + [(0, 0)] * (A.ndim - 2), mode='edge')
        A = (P[:-2, 1:-1] + P[2:, 1:-1] + P[1:-1, :-2] + P[1:-1, 2:]) / 8 + A / 2
    return A


class Surf:
    """A surface as a dense grid of points; `at(u, v)` interpolates, u and v in 0..1."""

    def __init__(self, P, out=None):
        self.P = np.asarray(P, float)
        self._n = None
        self.sign = 1.0
        if out is not None:
            n = self.normals(); c = np.asarray(out, float) if not callable(out) else out(self.P)
            if ((n * c).sum(-1)).mean() < 0:
                self.sign = -1.0; self._n = -self._n

    def normals(self):
        if self._n is None:
            du = np.gradient(self.P, axis=0); dv = np.gradient(self.P, axis=1)
            n = np.cross(du, dv); l = np.linalg.norm(n, axis=-1, keepdims=True)
            n = n / np.maximum(l, 1e-12)
            bad = l[..., 0] < 1e-9
            if bad.any():
                for k in range(3):
                    c = n[..., k].copy(); c[bad] = np.nan; n[..., k] = fillnan(c)
            self._n = n * self.sign
        return self._n

    def _s(self, A, u, v):
        nu, nv = A.shape[:2]
        x = np.clip(np.asarray(u, float), 0, 1) * (nu - 1); y = np.clip(np.asarray(v, float), 0, 1) * (nv - 1)
        i = np.minimum(x.astype(int), nu - 2); j = np.minimum(y.astype(int), nv - 2)
        a = (x - i)[..., None]; b = (y - j)[..., None]
        return A[i, j] * (1 - a) * (1 - b) + A[i + 1, j] * a * (1 - b) + A[i, j + 1] * (1 - a) * b + A[i + 1, j + 1] * a * b

    def at(self, u, v, d=0.0):
        p = self._s(self.P, u, v)
        d = np.asarray(d, float)
        if d.ndim or d != 0:
            p = p + self.normal(u, v) * (d[..., None] if d.ndim else d)
        return p

    def normal(self, u, v):
        n = self._s(self.normals(), u, v)
        return n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-12)

    def moved(self, f, smooth=0):
        """Displaced along its normal by f(U, V)."""
        nu, nv = self.P.shape[:2]
        U, W = np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv), indexing='ij')
        d = f(U, W) if callable(f) else np.full(U.shape, float(f))
        if smooth:
            d = blur(d, smooth)
        s = Surf(self.P + self.normals() * d[..., None]); s.sign = self.sign
        return s


def raysurf(target, O, D, offset=0.0, smooth=12, reach=1.5, hold=0.0, rounds=3, convex=False):
    """A smooth surface outside `target`: rays from O[u,v] along D[u,v]; distances are blurred, then kept at least `hold` outside the body."""
    nu, nv = O.shape[:2]
    r = np.empty((nu, nv))
    for i in range(nu):
        for j in range(nv):
            r[i, j] = target.far(O[i, j], D[i, j], reach)
    r = fillnan(r)
    if convex:                                       # bridge the hollows along axis 0 (mirrored at its start): armour is hammered out, it does not sag in
        for j in range(nv):
            a = np.arctan2(D[:, j, 0], -D[:, j, 1]); x = r[:, j] * np.sin(a); y = r[:, j] * np.cos(a)
            px = np.concatenate([-x[:0:-1], x]); py = np.concatenate([y[:0:-1], y]); h = []
            for k in range(len(px)):
                while len(h) > 1 and (px[h[-1]] - px[h[-2]]) * (py[k] - py[h[-2]]) - (py[h[-1]] - py[h[-2]]) * (px[k] - px[h[-2]]) >= 0:
                    h.pop()
                h.append(k)
            for i in range(nu):
                k = i + nu - 1
                q = np.searchsorted(h, k)
                if q < len(h) and h[q] != k and q > 0:
                    a0, a1 = h[q - 1], h[q]; d = np.array([math.sin(a[i]), math.cos(a[i])]); e = np.array([px[a1] - px[a0], py[a1] - py[a0]])
                    den = d[0] * e[1] - d[1] * e[0]
                    if abs(den) > 1e-9:
                        r[i, j] = max(r[i, j], (px[a0] * e[1] - py[a0] * e[0]) / den)
    s = blur(r, smooth)
    for _ in range(rounds):
        s = blur(np.maximum(s, r + hold), max(2, smooth // 4))
    s = np.maximum(s, r + hold * 0.5)
    s = blur(s, 2)
    D = D / np.linalg.norm(D, axis=-1, keepdims=True)
    return O + D * (s + offset)[..., None]


# ------------------------------------------------------------------------------------------------ parts
PARTS = []             # every part built, in order
ISLANDS = {}           # (atlas, island) -> [width m, height m, opts]
ATLAS = {'WH_Steel': 'metal', 'WH_Brass': 'metal', 'WH_Leather': 'leather', 'WH_Cloth': 'cloth', 'AR_Main': 'armour', 'AR_Soft': 'soft', 'AR_Fine': 'fine'}          # AR_: the armours of armour.py, one picture for everything solid and one for what has holes


class Part:
    """One piece of the kit. UVs are kept in metres inside a named island; the packer places the islands."""

    def __init__(self, name, mat, skin, mirror=False, detail=0):
        self.name, self.mat, self.skin, self.mirror, self.detail = name, mat, skin, mirror, detail
        self.V, self.F, self.T, self.I = [], [], [], []   # points, faces, per-corner uv (m), per-face island name
        self.n = 0
        self.sharp = 38.0
        PARTS.append(self)

    def island(self, name, w, h, **opts):
        key = (ATLAS[self.mat], name)
        old = ISLANDS.get(key)
        if old is None or w * h > old[0] * old[1]:
            ISLANDS[key] = [float(w), float(h), opts]
        return name

    def add(self, V, F, T, island):
        V = np.asarray(V, float).reshape(-1, 3)
        if not np.isfinite(V).all():
            raise ValueError(f'{self.name}: {int((~np.isfinite(V)).any(1).sum())} of {len(V)} points are not finite')
        self.V.append(V)
        for f, t in zip(F, T):
            self.F.append(tuple(int(i) + self.n for i in f)); self.T.append([tuple(map(float, x)) for x in t]); self.I.append(island)
        self.n += len(V)

    # -- grids
    def grid(self, P, island, flip=False, uv=None, size=None, closed_u=False, **opts):
        """Quads over P[nu, nv]. UVs follow arc length: v along axis 0 of the island's width, axis 1 its height."""
        P = np.asarray(P, float); nu, nv = P.shape[:2]
        if not isinstance(flip, bool):                      # flip = a centre per row: faces look away from it
            C = np.asarray(flip, float)[:, None]; C = (C[1:] + C[:-1]) / 2
            q = np.cross(P[1:, :-1] - P[:-1, :-1], P[:-1, 1:] - P[:-1, :-1]); m = (P[1:, 1:] + P[1:, :-1] + P[:-1, 1:] + P[:-1, :-1]) / 4
            flip = bool((q * (m - C)).sum() < 0)
        if uv is None:
            su = np.linalg.norm(np.diff(P, axis=0), axis=-1); sv = np.linalg.norm(np.diff(P, axis=1), axis=-1)
            cu = np.concatenate([[0], np.cumsum(su.mean(1))]); cv = np.concatenate([[0], np.cumsum(sv.mean(0))])
            w, h = size or (cu[-1], cv[-1])
            cu = cu / max(cu[-1], 1e-9) * w; cv = cv / max(cv[-1], 1e-9) * h
            uv = np.stack(np.meshgrid(cu, cv, indexing='ij'), -1)
        else:
            w, h = size or (uv[..., 0].max(), uv[..., 1].max())
        self.island(island, w, h, **opts)
        idx = np.arange(nu * nv).reshape(nu, nv)
        F, T = [], []
        for i in range(nu - 1):
            for j in range(nv - 1):
                f = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                if flip:
                    f = f[::-1]
                q = [idx[a] for a in f]; t = [uv[a] for a in f]
                # collapsed edges (poles) become triangles
                keep = [k for k in range(4) if np.linalg.norm(P[f[k]] - P[f[(k + 1) % 4]]) > 1e-6]
                if len(keep) < 3:
                    continue
                F.append([q[k] for k in keep]); T.append([t[k] for k in keep])
        self.add(P.reshape(-1, 3), F, T, island)

    def plate(self, S, nu, nv, island, thick=0.005, lip=0.018, u=None, v=None, edges='uUvV', orient=None, **opts):
        """A plate from a Surf: outer face, a rim of real thickness and an inward lip, so it never looks like paper."""
        U = np.linspace(0, 1, nu + 1) if u is None else np.asarray(u); W = np.linspace(0, 1, nv + 1) if v is None else np.asarray(v)
        UU, VV = np.meshgrid(U, W, indexing='ij')
        P = S.at(UU, VV); N = S.normal(UU, VV)
        flip = self._flip(P, N)
        self.grid(P, island, flip=flip, **opts)
        w, h, _ = ISLANDS[(ATLAS[self.mat], island)]
        # rim + lip, along the chosen edges
        for e in (edges if LOD[0] > .15 else ''):
            if e == 'u':
                line, n, inn, f2 = P[0], N[0], P[min(1, nu)] - P[0], not flip
            elif e == 'U':
                line, n, inn, f2 = P[-1], N[-1], P[-2] - P[-1], flip
            elif e == 'v':
                line, n, inn, f2 = P[:, 0], N[:, 0], P[:, 1] - P[:, 0], flip
            else:
                line, n, inn, f2 = P[:, -1], N[:, -1], P[:, -2] - P[:, -1], not flip
            inn = inn / np.maximum(np.linalg.norm(inn, axis=-1, keepdims=True), 1e-9)
            a = line; b = line - n * thick; c = b + inn * lip - n * thick * 0.3
            G = np.stack([a, b, c], 1)
            L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=-1))])
            uv = np.zeros(G.shape[:2] + (2,)); uv[..., 0] = L[:, None]; uv[..., 1] = np.array([0.004, 0.004 + thick, 0.004 + thick + lip])
            self.grid(G, 'rim', flip=not f2, uv=uv, size=(1.0, 0.04), band=True)
        return P, N

    @staticmethod
    def _flip(P, N):
        i, j = P.shape[0] // 2, P.shape[1] // 2
        i = min(i, P.shape[0] - 2); j = min(j, P.shape[1] - 2)
        n = np.cross(P[i + 1, j] - P[i, j], P[i, j + 1] - P[i, j])
        return float(n @ N[i, j]) < 0

    # -- sweeps
    def sweep(self, path, prof, island, up=None, closed=False, caps=False, scale=None, twist=None, vsize=None, uoff=0.0, band=True):
        """Sweep a profile (k, 2: sideways, outwards) along a path; `up` is the outward normal at each point. UV: u along, v across."""
        path = np.asarray(path, float); n = len(path); prof = np.asarray(prof, float); k = len(prof)
        if closed:
            tan = np.roll(path, -1, 0) - np.roll(path, 1, 0)
        else:
            tan = np.gradient(path, axis=0)
        tan /= np.maximum(np.linalg.norm(tan, axis=1, keepdims=True), 1e-12)
        if up is None:
            up = np.zeros_like(path); a = np.array([0, 0, 1.0]) if abs(tan[0][2]) < 0.9 else np.array([1.0, 0, 0])
            for i in range(n):
                a = a - tan[i] * (a @ tan[i]); a /= np.linalg.norm(a) + 1e-12; up[i] = a
        up = np.broadcast_to(np.asarray(up, float), path.shape)
        up = up - tan * (up * tan).sum(1, keepdims=True); up = up / np.maximum(np.linalg.norm(up, axis=1, keepdims=True), 1e-9)
        side = np.cross(tan, up)
        s = np.ones(n) if scale is None else np.asarray(scale, float)
        P = path[:, None] + (side[:, None] * prof[None, :, :1] + up[:, None] * prof[None, :, 1:]) * s[:, None, None]
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
        c = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(prof, axis=0), axis=1))])
        if closed:
            P = np.concatenate([P, P[:1]]); L = np.append(L, L[-1] + np.linalg.norm(path[0] - path[-1]))
        uv = np.stack(np.meshgrid(L + uoff, c, indexing='ij'), -1)
        if closed:
            up = np.concatenate([up, up[:1]]); path = np.concatenate([path, path[:1]]); s = np.append(s, s[0])
        low, high = prof[:, 1].min(), prof[:, 1].max()
        self.grid(P, island, flip=path + up * ((low + (high - low) * .4) * s)[:, None], uv=uv, size=(1.0, vsize or c[-1]), band=band)
        if caps and not closed:
            for q, d in ((P[0], P[0].mean(0) - P[1].mean(0)), (P[-1], P[-1].mean(0) - P[-2].mean(0))):
                f = list(range(k)); nrm = np.zeros(3)
                for a in range(1, k - 1):
                    nrm += np.cross(q[a] - q[0], q[a + 1] - q[0])
                if nrm @ d < 0:
                    f = f[::-1]
                self.add(q, [f], [[(0.01 + prof[a][0], 0.002 + min(c[-1] * 0.9, abs(prof[a][1]))) for a in f]], island)
        return P

    def strap(self, path, up, width, thick, island='strap', uoff=0.0, caps=True, width_fn=None, vsize=None):
        """A flat leather strap with rounded edges lying on a surface."""
        w, t = width / 2, thick
        prof = [(-w, 0.0), (-w, t * .65), (-w * .86, t), (w * .86, t), (w, t * .65), (w, 0.0)]
        if LOD[0] < 0.45:
            prof = [(-w, 0.0), (-w * .9, t), (w * .9, t), (w, 0.0)]
        return self.sweep(path, prof, island, up=up, caps=caps, uoff=uoff, vsize=vsize, scale=width_fn)

    def tube(self, path, r, sides=6, island='rod', closed=False, up=None, caps=False, scale=None, arc=None):
        sides = max(3, R(sides, 3))
        a0, a1 = arc or (0, 2 * math.pi)
        m = sides + 1
        a = np.linspace(a0, a1, m)
        prof = np.stack([np.cos(a) * r, np.sin(a) * r], 1)
        return self.sweep(path, prof, island, up=up, closed=closed, caps=False, scale=scale)

    def lathe(self, c, axis, prof, seg=10, island='boss', ref=(0, 0, 1), square=False, uvscale=None):
        """Turned shape: prof = [(radius, height)...] from rim to tip around `axis` at c. UV: a disc."""
        seg = max(4, R(seg, 4)); c = np.asarray(c, float); a = np.asarray(axis, float); a /= np.linalg.norm(a)
        r = np.asarray(ref, float); r = r - a * (r @ a)
        if np.linalg.norm(r) < 1e-4:
            r = np.array([1.0, 0, 0]) - a * a[0]
        r /= np.linalg.norm(r); s = np.cross(a, r)
        V, F, T = [], [], []
        L = np.concatenate([[0], np.cumsum([math.hypot(prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1]) for i in range(len(prof) - 1)])])
        rad = uvscale or L[-1]
        ph = math.pi / seg if square else 0
        for i, (q, h) in enumerate(prof):
            t = (L[-1] - L[i]) / L[-1] * rad
            for k in range(seg):
                g = 2 * math.pi * k / seg + ph
                V.append(c + a * h + (r * math.cos(g) + s * math.sin(g)) * q); T.append((rad + t * math.cos(g), rad + t * math.sin(g)))
        Fs, Ts = [], []
        for i in range(len(prof) - 1):
            for k in range(seg):
                q = [i * seg + k, i * seg + (k + 1) % seg, (i + 1) * seg + (k + 1) % seg, (i + 1) * seg + k]
                if prof[i + 1][0] < 1e-6:
                    q = q[:3]
                Fs.append(q); Ts.append([T[z] for z in q])
        self.island(island, 2 * rad, 2 * rad, disc=True)
        # merge the tip ring
        self.add(V, Fs, Ts, island)

    def rivet(self, p, n, r=0.006, h=None, seg=6, island='rivet'):
        if LOD[0] < 0.45:
            return
        h = h or r * 0.62
        self.lathe(np.asarray(p) - np.asarray(n) * 0.001, n, [(r, 0), (r * .82, h * .72), (0, h)], seg=seg, island=island)


def path_on(S, us, vs, d=0.0):
    us = np.asarray(us, float); vs = np.asarray(vs, float)
    return S.at(us, vs, d), S.normal(us, vs)


def resample(P, n, closed=False):
    P = np.asarray(P, float)
    if closed:
        P = np.concatenate([P, P[:1]])
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
    t = np.linspace(0, L[-1], n + (1 if closed else 0))
    Q = np.stack([np.interp(t, L, P[:, k]) for k in range(P.shape[1])], 1)
    return Q[:-1] if closed else Q


def spline(P, n):
    """Catmull-Rom through points, n samples, even by arc length."""
    P = np.asarray(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); out = []
    for k in range(len(P) - 1):
        t = np.linspace(0, 1, 24, endpoint=False)[:, None]; p0, p1, p2, p3 = Q[k:k + 4]
        out.append(.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return resample(np.vstack(out + [P[-1:]]), n)


# ------------------------------------------------------------------------------------------------ packing
def pack(mat, px, density, pad=6, bands=True):
    """Shelf-pack a material's islands into a px-wide square. -> {island: (x, y, w, h) in px}, y from the top. Bands span the width and repeat in u."""
    items = {k[1]: v for k, v in ISLANDS.items() if k[0] == mat}
    rect, y = {}, pad
    for n, (w, h, o) in sorted(items.items(), key=lambda x: -x[1][1]):
        if o.get('band'):
            H = int(math.ceil(h * density)); rect[n] = (0, y, px, H); y += H + pad * 2
    rest = sorted([(n, int(math.ceil(w * density)), int(math.ceil(h * density))) for n, (w, h, o) in items.items() if not o.get('band')], key=lambda t: -t[2])
    sky = [(0, y, px)]     # skyline: x, y, width
    for n, w, h in rest:
        best = None
        for rot in (False, True):
            a, b = (h, w) if rot else (w, h)
            a += pad * 2; b += pad * 2
            for i in range(len(sky)):
                x = sky[i][0]
                if x + a > px:
                    continue
                top, left, j = 0, a, i
                while left > 0:
                    top = max(top, sky[j][1]); left -= sky[j][2] - (0); j += 1
                    if j >= len(sky):
                        break
                if left > 0:
                    continue
                if top + b <= px and (best is None or (top + b, top) < best[0]):
                    best = ((top + b, top), x, top, a, b, rot)
        if best is None:
            raise RuntimeError(f"{mat}: {n} {w}x{h} does not fit {px} at {density} px/m")
        _, x, top, a, b, rot = best
        rect[n] = (x + pad, top + pad, a - pad * 2, b - pad * 2) + ((1,) if rot else ())
        new = []
        for sx, sy, sw in sky:
            e = sx + sw
            if e <= x or sx >= x + a:
                new.append((sx, sy, sw)); continue
            if sx < x:
                new.append((sx, sy, x - sx))
            if e > x + a:
                new.append((x + a, sy, e - x - a))
        new.append((x, top + b, a)); sky = sorted(new)
    used = max(s[1] for s in sky)
    return rect, used


def place(rect, px, density, t, island):
    """Island metres -> texture uv (glTF: origin top-left; returned for Blender, v up)."""
    r = rect[island]
    if r[2] == px and len(r) == 4 and ISLAND_BAND.get(island):
        return t[0] * density / px, 1 - (r[1] + t[1] * density) / px
    if len(r) == 5:
        return (r[0] + t[1] * density) / px, 1 - (r[1] + t[0] * density) / px
    return (r[0] + t[0] * density) / px, 1 - (r[1] + t[1] * density) / px


ISLAND_BAND = {}
