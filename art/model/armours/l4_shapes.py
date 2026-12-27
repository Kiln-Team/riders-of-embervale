"""What Shroudgrown is made of: petrified roots, blades of rib, shelf fungus, lantern caps, sheets of fog and lace, and the plates of a knight."""
import math

import numpy as np

import forge as f
from forge import R, curve, lerp, ss

X, Y, Z = np.eye(3)
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
at_level = lambda *v: v[0] if f.LOD[0] > .9 else v[1] if f.LOD[0] > .45 else v[2] if f.LOD[0] > .2 else v[3]          # one value for each of the four levels
rad = np.radians


def many(n, lo=1, keep=(1., .75, .45, .18)):
    """How many of n small pieces a level keeps."""
    return max(lo, int(round(n * at_level(*keep))))


class Bits(f.Part):
    """A part of many pieces, each with weights of its own: set `w`, a function (K, points) -> weights, then add."""

    def __init__(s, name, mat, mirror=False, w=None, **say):
        s.jobs = []; s.w = w; super().__init__(name, mat, s._skin, mirror=mirror); [setattr(s, k, v) for k, v in say.items()]

    def add(s, V, F, T, island):
        s.jobs.append((len(np.asarray(V).reshape(-1, 3)), s.w)); super().add(V, F, T, island)

    def _skin(s, K, V):
        out, a = [], 0
        for n, w in s.jobs:
            out.append(w(K, V[a:a + n])); a += n
        return np.concatenate(out)


def stiff(**j):
    return lambda K, V: K.one(V, **j)


def as_at(skin, P):
    """The whole piece hangs as `skin` hangs at the place P."""
    return lambda K, V: np.repeat(skin(K, np.asarray(P, float).reshape(1, 3)), len(V), 0)


def frames(P, up=None):
    """Tangent, side and up along a path; `up` is a wish, else it is carried along without twisting."""
    P = np.asarray(P, float); t = unit(np.gradient(P, axis=0)); n = len(P)
    if up is None:
        a = Z if abs(t[0][2]) < .9 else X; U = np.zeros_like(P)
        for i in range(n):
            a = unit(a - t[i] * (a @ t[i])); U[i] = a
    else:
        U = np.broadcast_to(np.asarray(up, float), P.shape); U = unit(U - t * (U * t).sum(1, keepdims=True))
    return t, np.cross(t, U), U


# ------------------------------------------------------------------------------------------------ grown
BARK = dict(bark=.26, twig=.10, stem=.10, wrap=.16)          # bands of the picture, round the root: metres


def root(p, pts, r, isl='bark', sides=10, step=.035, knob=.14, lobes=3, twist=1.2, seed=0, up=None, smooth=True, ends=True):
    """A petrified root through `pts`, its thickness through `r`: not round, but a few cords grown into one, with knots. UV: a band, once round it."""
    P0 = np.asarray(pts, float); L0 = np.linalg.norm(np.diff(P0, axis=0), axis=1).sum(); n = max(3, R(L0 / step, 2) + 1) if f.LOD[0] > .2 else max(3, min(5, len(P0)))
    P = f.spline(P0, n) if smooth and len(P0) > 2 else f.resample(P0, n); t = np.linspace(0, 1, n); rr = curve(np.linspace(0, 1, len(r)), r)(t) if len(r) > 2 else np.interp(t, np.linspace(0, 1, len(r)), r); rr = np.maximum(rr, .0015)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; g = np.random.default_rng(seed); ph = g.uniform(0, 6.28, 4); _, S, U = frames(P, up); m = max(3, R(sides, 3)); a = np.linspace(0, 2 * np.pi, m + 1)
    k = knob * (f.LOD[0] > .2); swell = 1 + k * (.6 * np.sin(L * 21 + ph[0]) + .4 * np.sin(L * 47 + ph[1])); cord = 1 + k * np.sin(lobes * a[None] + twist * 2 * np.pi * L[:, None] + ph[2]) * .9 + .5 * k * np.sin((lobes + 2) * a[None] - 9 * L[:, None] + ph[3])
    q = (rr * swell)[:, None] * cord; G = P[:, None] + S[:, None] * (np.cos(a) * q)[..., None] + U[:, None] * (np.sin(a) * q)[..., None]
    if ends and f.LOD[0] > .2:                             # rounded off at both ends
        cap_ = lambda q: np.broadcast_to(q, (1, m + 1, 3)); G = np.concatenate([cap_(P[0] - unit(P[1] - P[0]) * rr[0] * .5), G, cap_(P[-1] + unit(P[-1] - P[-2]) * rr[-1] * .8)]); L = np.r_[L[0] - rr[0] * .5, L, L[-1] + rr[-1]]; P = np.concatenate([P[:1], P, P[-1:]])
    H = BARK[isl]; uv = np.stack(np.meshgrid(L + g.uniform(0, 2), a / (2 * np.pi) * H, indexing='ij'), -1); p.grid(G, isl, flip=P, uv=uv, size=(1., H), band=True); return P


RIBS = np.array([(-1, 0), (-.87, .50), (-.52, .87), (-.16, .99), (0, 1.03), (.16, .99), (.52, .87), (.87, .50), (1, 0), (.66, -.58), (0, -.82), (-.66, -.58), (-1, 0)]); RIBS1 = RIBS[[0, 2, 4, 6, 8, 10, 12]]; RIBS2 = RIBS[[0, 4, 8, 0]]


def blade(p, P, up, w, th, isl, kind='rib', n=None, curl=0.):
    """A rib: a bar nearly round, a little flatter towards the body (`up` is outside), w wide and th thick along the path. Unique in the picture."""
    P = np.asarray(P, float); up = np.asarray(up, float); m = n or max(4, R(34, 4)); Q = f.resample(np.concatenate([P, np.broadcast_to(up, P.shape)], 1), m); P, up = Q[:, :3], Q[:, 3:]; t = np.linspace(0, 1, m); _, S, U = frames(P, up); prof = at_level(RIBS, RIBS1, RIBS2, RIBS2); w = w(t) if callable(w) else w * np.ones(m); th = th(t) if callable(th) else th * np.ones(m); a = curl * t
    S, U = S * np.cos(a)[:, None] + U * np.sin(a)[:, None], U * np.cos(a)[:, None] - S * np.sin(a)[:, None]; G = P[:, None] + S[:, None] * (prof[None, :, 0] * w[:, None] / 2)[..., None] + U[:, None] * (prof[None, :, 1] * th[:, None])[..., None]
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; c = np.r_[0, np.cumsum(np.linalg.norm(np.diff(RIBS * [w.max() / 2, th.max()], axis=0), axis=1))]; H = c[-1]; c = c if prof is RIBS else c[[0, 2, 4, 6, 8, 10, 12]] if prof is RIBS1 else c[[0, 4, 8, 12]]
    p.grid(G, isl, flip=P, uv=np.stack(np.meshgrid(L, c, indexing='ij'), -1), size=(L[-1], H), kind=kind); return P, S, U


SHELF = (.42, .17); GILL = (.42, .15)


def shelf(p, c, out, up, w, d, isl='shelfA', seed=0, dome=.20, lip=.07, wave=.07, span=100, gills=True):
    """A bracket fungus: half a disc that grows out of c towards `out`, w wide, d deep, its top to `up`; rings on it, gills beneath."""
    g = np.random.default_rng(seed); ph = g.uniform(0, 6.28, 3); out = unit(out); up = unit(np.asarray(up, float) - out * (np.asarray(up, float) @ out)); side = np.cross(out, up); na, nq = max(3, R(18, 3)), at_level(6, 3, 2, 1); a = rad(np.linspace(-span, span, na + 1)); q = np.linspace(0, 1, nq + 1) ** .8
    rim = 1 + (wave * np.sin(3 * a + ph[0]) + wave * .6 * np.sin(7 * a + ph[1])) * (f.LOD[0] > .2); A, Q = np.meshgrid(a, q, indexing='ij'); k = Q * rim[:, None]; x, y = np.sin(A) * k * w / 2, np.cos(A) * k * d; low = wave * d * .5 * np.sin(5 * A + ph[2]) * Q ** 3
    top = dome * d * (1 - Q ** 2.2) + low; base = np.asarray(c, float); Pt = lambda x, y, z: base + side * x[..., None] + out * y[..., None] + up * z[..., None]; T = Pt(x, y, top + .012 * d * np.sin(Q * 26) * Q * (f.LOD[0] > .9)); uv = np.stack([(A / rad(2 * span) + .5) * SHELF[0], Q * SHELF[1]], -1)
    N = np.broadcast_to(up, T.shape); p.grid(T, isl, flip=p._flip(T[:, 1:] if nq > 1 else T, N[:, 1:] if nq > 1 else N), uv=uv, size=SHELF, kind='shelf', fixed=True)
    if gills and f.LOD[0] > .2:
        qb = np.linspace(1, 0, at_level(4, 2, 1, 1) + 1); A, Q = np.meshgrid(a, qb, indexing='ij'); k = Q * rim[:, None]; low = wave * d * .5 * np.sin(5 * A + ph[2]) * Q ** 3; B = Pt(np.sin(A) * k * w / 2 * .985, np.cos(A) * k * d * .985, low - lip * d * np.sin(np.pi * np.clip(1.15 - Q, 0, 1)) ** .6 - .16 * d * (1 - Q)); B[:, 0] = T[:, -1]
        uv = np.stack([(A / rad(2 * span) + .5) * GILL[0], Q * GILL[1]], -1); p.grid(B, 'gill', flip=p._flip(B, -N[:, :B.shape[1]] if N.shape[1] >= B.shape[1] else np.broadcast_to(-up, B.shape)), uv=uv, size=GILL, kind='gill', fixed=True)


def cap(p, path, r, h, isl='cap', stem=.012, tilt=None, seg=16, bell=1.):
    """A lantern cap: a thin stem along `path` and a bell at its end, open below, light on the inside."""
    P = f.spline(path, max(4, R(14, 4))); root(p, path, [stem * 1.5, stem, stem * .85], 'stem', sides=6, step=.04, knob=.05, seed=int(r * 1e5) % 97); axis = unit(P[-1] - P[-2]) if tilt is None else unit(tilt); c = P[-1]
    pr = at_level([(1.0, -.62), (1.04, -.50), (.92, -.22), (.74, .06), (.50, .30), (.24, .44), (0, .48)], [(1.02, -.6), (.88, -.12), (.5, .3), (0, .48)], [(1.02, -.6), (.7, .1), (0, .48)], [(1.02, -.6), (0, .48)]); p.lathe(c, axis, [(q * r * (1 if bell == 1 else 1 + (bell - 1) * (1 - z)), z * h) for q, z in pr], seg=seg, island=isl, uvscale=.12)
    if f.LOD[0] > .2:
        pr = at_level([(.99, -.60), (.80, -.36), (.52, -.16), (.16, -.08), (0, -.06)], [(.99, -.6), (.6, -.2), (0, -.06)], [(.99, -.6), (0, -.2)], 0); n = len(p.F); p.lathe(c, axis, [(q * r, z * h) for q, z in pr], seg=seg, island='glowgill', uvscale=.12); p.F[n:] = [q[::-1] for q in p.F[n:]]; p.T[n:] = [q[::-1] for q in p.T[n:]]


FOG = (.24, .72)


def card(p, isl, C, out, width, cup=.10, size=FOG, turn=0., v0=0., v1=1., flip=False):
    """A strip along the line C with its face to `out`; the drawing `isl` runs from its root (v 0) to its end."""
    C = np.asarray(C, float); n = len(C); t = np.linspace(0, 1, n); tan, S, N = frames(C, np.broadcast_to(np.asarray(out, float), C.shape)); a = turn * t; S, N = S * np.cos(a)[:, None] + N * np.sin(a)[:, None], N * np.cos(a)[:, None] - S * np.sin(a)[:, None]; w = (width(t) if callable(width) else width * np.ones(n)) / 2; cols = np.array([-1., 0, 1]) if f.LOD[0] > .45 else np.array([-1., 1])
    G = C[:, None] + S[:, None] * (w[:, None] * cols)[..., None] - N[:, None] * (np.abs(cols) * cup * w[:, None])[..., None]; c = -cols if flip else cols; uv = np.stack([np.broadcast_to(size[0] / 2 * (1 + c * .98), G.shape[:2]), np.repeat((size[1] * lerp(v0, v1, t))[:, None], len(cols), 1)], -1); p.grid(G, isl, uv=uv, size=size, kind=isl.rstrip('0123456789'), fixed=True)


# ------------------------------------------------------------------------------------------------ the knight's
def loft(p, C, S, U, rs, ru, isl, a=(0, 360), n=24, kind='steel', flip=None, shape=None, **o):
    """A plate round the line C: at each point an ellipse with half axes rs (to the side S) and ru (up U), from angle a0 to a1 (0 = up, 90 = side). shape(i, angle) -> factor."""
    C = np.asarray(C, float); m = len(C); th = rad(np.linspace(*a, max(4, R(n, 4)) + 1)); S, U = [np.broadcast_to(np.asarray(q, float), C.shape) for q in (S, U)]; rs, ru = [np.broadcast_to(np.asarray(q, float), m) for q in (rs, ru)]; k = np.ones((m, len(th))) if shape is None else shape(np.linspace(0, 1, m)[:, None], th[None])
    G = C[:, None] + (S[:, None] * np.sin(th)[None, :, None] * rs[:, None, None] + U[:, None] * np.cos(th)[None, :, None] * ru[:, None, None]) * k[..., None]; p.grid(G, isl, flip=C if flip is None else flip, kind=kind, **o); return G


def lip(p, line, up, r=.005, isl='brass', closed=False, sides=5):
    """A thin round edge along a line."""
    if f.LOD[0] < .3:
        return
    p.tube(line if closed else f.resample(line, max(3, R(len(line), 3))), r, sides=sides, island=isl, closed=closed)


def disc(p, c, n, r, h, isl, seg=16):
    p.lathe(c, n, [(r, 0), (r * .92, h * .5), (r * .55, h * .9), (0, h)], seg=seg, island=isl)
