"""Shapes for the Hushblade (l3.py): blades, cards, cloth hung on the body, small turned things; and black shapes to judge an outline by (black).
blade, pack and Bits come from the armours of tiers 6 and 7 (t7_helpers.py, t6_helpers.py)."""
import math

import numpy as np

import forge as f
import tack
from forge import R, curve, lerp, ss

X, Y, Z = np.eye(3)
unit = lambda a: np.asarray(a, float) / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)
at_level = lambda *v: v[0] if f.LOD[0] > .9 else v[1] if f.LOD[0] > .45 else v[2] if f.LOD[0] > .2 else v[3]          # one value for each of the four levels
FAR = lambda: f.LOD[0] < .15          # the coarsest level: the whole horse is some forty pixels high, so it gets simple shapes of its own instead of the fine ones thinned out
MID = lambda: f.LOD[0] < .4          # the two coarse ones: the horse is ninety pixels high or less, a link of the chain smaller than a pixel
seg_ = lambda n, lo, far: far if FAR() else R(n, lo)          # how many segments: as R, and `far` at the coarsest level
segs = lambda *v: int(round(at_level(*v)))          # the number for each of the four levels
LEAF = curve([0, .10, .35, .60, .82, .95, 1], [.45, .62, .95, 1.0, .66, .22, 0])
KNIFE = curve([0, .06, .14, .20, .45, .72, .90, 1], [.42, .42, .55, .86, 1.0, .82, .42, 0])          # a throwing knife cut like a feather
TATTER = curve([0, .25, .55, .80, .94, 1], [.92, 1.0, .92, .62, .24, 0])


def many(n, lo=1, keep=(1., .80, .55, .25)):
    """How many of n pieces a level keeps."""
    return max(lo, int(round(n * at_level(*keep))))


class Piece(f.Part):
    """forge.Part whose turned shapes may say what they are made of, like its grids and plates."""

    def lathe(s, *a, kind=None, **k):
        super().lathe(*a, **k)


class Bits(Piece):
    """A part of many small pieces, each with weights of its own: set `w`, a function (K, points) -> weights, then add pieces."""

    def __init__(s, name, mat, w=None, mirror=False, **say):
        s.jobs = []; s.w = w; super().__init__(name, mat, s._skin, mirror=mirror); [setattr(s, k, v) for k, v in say.items()]

    def add(s, V, F, T, island):
        s.jobs.append((len(np.asarray(V).reshape(-1, 3)), s.w)); super().add(V, F, T, island)

    def _skin(s, K, V):
        out, a = [], 0
        for n, w in s.jobs:
            out.append(w(K, V[a:a + n])); a += n
        return np.concatenate(out)


def skin_mantle(K, V):
    """tack.skin_cloth, but behind and low the cloth goes with the hind leg beneath it: the hock swings 22 cm out through a mantle that only follows the thigh (measured, sketch/hock.py). For the left half; everything that lies on the mantle takes the same weights."""
    x, y, z = np.asarray(V, float).T; k = (.70 * ss(.62, 1.0, y) * ss(1.35, .85, z) * ss(.05, .18, x))[:, None]; return tack.skin_cloth(K, V) * (1 - k) + K.one(V, lower_leg_L=1.) * k


def on(**j):
    return lambda K, V: K.one(V, **j)


def blade(p, C, S, w, island, shape=LEAF, ridge=.35, belly=0., n=12, skew=0., back=True, kind='blade', cols=5, **opts):
    """A solid blade: C (k, 3) its middle line, S sideways, w its greatest half width. A ridge on both faces, sharp edges; both faces share one drawing."""
    k = R(n, 3); t = np.linspace(0, 1, k + 1); q = np.linspace(0, 1, len(C)); C = np.stack([np.interp(t, q, np.asarray(C)[:, i]) for i in range(3)], 1); S = np.stack([np.interp(t, q, np.broadcast_to(S, (len(q), 3))[:, i]) for i in range(3)], 1)
    T = unit(np.gradient(C, axis=0)); S = unit(S - T * (S * T).sum(1, keepdims=True)); N = np.cross(T, S); W = np.asarray(w * shape(t)); v = np.linspace(-1, 1, cols) if f.LOD[0] > .4 else np.array([-1, 0, 1.]); h = 1 - np.abs(v); x = v + skew * h
    for s in (1, -1) if back else (1,):
        P = C[:, None] + S[:, None] * (x[None, :, None] * W[:, None, None]) + N[:, None] * ((s * ridge * h[None] * .5 - belly * (v[None] ** 2)) * W[:, None])[..., None]; p.grid(P, island, flip=C - N * (s * 1.), kind=kind, **opts)
    return C, T, S, N, W


def sheet(p, P, isl, out, keep=None, uv=None, size=None, **opts):
    """Quads over the points P[n, m] whose faces look along `out` (one direction or a grid of them); keep[n-1, m-1]: which faces are there. UVs by arc length along the middle, in metres."""
    P = np.asarray(P, float); n, m = P.shape[:2]; O = np.broadcast_to(np.asarray(out, float), P.shape); q = np.cross(P[1:, :-1] - P[:-1, :-1], P[:-1, 1:] - P[:-1, :-1]); flip = bool((q * O[:-1, :-1]).sum() < 0)
    if uv is None:
        a, b = [np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=x), axis=-1).mean(1 - x))] for x in (0, 1)]; uv = np.stack(np.meshgrid(a, b, indexing='ij'), -1); size = size or (a[-1], b[-1])
    p.island(isl, *(size or (uv[..., 0].max(), uv[..., 1].max())), **opts); I = np.arange(n * m).reshape(n, m); F, T = [], []
    for i in range(n - 1):
        for j in range(m - 1):
            if keep is None or keep[i, j]:
                g = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; g = g[::-1] if flip else g; F.append([I[a] for a in g]); T.append([uv[a] for a in g])
    p.add(P.reshape(-1, 3), F, T, isl)


def torus(p, c, n, r, t, isl, seg=16, sides=6, ref=None, squash=1.):
    n = unit(n); a = unit(np.cross(n, ref if ref is not None else (Z if abs(n[2]) < .8 else X))); b = np.cross(n, a); w = np.linspace(0, 2 * math.pi, max(5, R(seg, 5)), endpoint=False); p.tube(np.asarray(c, float) + a * (np.cos(w) * r)[:, None] + b * (np.sin(w) * r * squash)[:, None], t, sides=sides, island=isl, closed=True, up=np.asarray(n))


def chain(p, path, link, r, isl='link', every=1.42):
    """Links along a line, every second one turned."""
    path = np.asarray(path, float); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; n = max(2, int(L[-1] / (link * every))); s = (np.arange(n) + .5) / n * L[-1]; c = np.stack([np.interp(s, L, path[:, k]) for k in range(3)], 1); T = unit(np.gradient(c, axis=0)); a = np.linspace(0, 2 * math.pi, max(4, R(8, 4)), endpoint=False)
    if f.LOD[0] < .4:
        p.tube(f.resample(path, 4), r * 1.3, sides=3, island=isl); return
    for i in range(n):
        u = unit(np.cross(T[i], Z if abs(T[i][2]) < .8 else Y)); v = np.cross(T[i], u); u = u if i % 2 else unit(u * .35 + v); p.tube(c[i] + T[i] * (np.cos(a) * link)[:, None] + u * (np.sin(a) * link * .62)[:, None], r, sides=4, island=isl, closed=True)


def sag(a, b, d, n=24):
    """A cord from a to b that hangs through by d metres."""
    t = np.linspace(0, 1, n)[:, None]; return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t - Z * (4 * d * t * (1 - t))


class Hang:
    """The body's outside as something to hang cloth on, all round from the breast (s = 0) to the tail (s = 2.34), tack.frame's way.
    at(s, h): h >= 0 metres below the widest line, h < 0: up to the neck or spine, -1 is the top."""
    UP, DN, LOW, S1 = 15, 28, 1.10, 2.34

    def __init__(s, T, off, flare=.03, waves=0., hold=.010, smooth=6, lift=None):
        q = np.linspace(0, s.S1, 119); top = np.where(q < tack.NF + .16, tack.TOP(q), 90.); a = np.linspace(1, 0, s.UP); b = np.linspace(0, 1, s.DN)[1:]; E = np.concatenate([top[:, None] * a[None], np.repeat(-s.LOW * b[None], len(q), 0)], 1); P = tack.shell(T, q, E, off, smooth=smooth, hold=hold, flare=flare); y, phi = tack.frame(q); H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)
        if waves:
            k = np.clip(-E / .9, 0, 1) ** 1.2; w = .60 * np.sin(q * 2 * math.pi / .24 + 1.3 * np.sin(3.1 * q)) + .40 * np.sin(q * 2 * math.pi / .131 + .6); P = P + H[:, None] * (k * (w * waves)[:, None])[..., None]
        if lift is not None:
            P = P + H[:, None] * lift(q[:, None], E)[..., None]
        s.S = f.Surf(P, out=lambda g: g - np.stack([0 * g[..., 0], np.clip(g[..., 1], tack.CF, tack.CR), 0 * g[..., 2] + tack.ZC], -1))

    def uv(s, q, h):
        h = np.asarray(h, float); j = np.where(h >= 0, s.UP - 1 + h / s.LOW * (s.DN - 1), (s.UP - 1) * (1 + h)); return np.clip(np.asarray(q, float) / s.S1, 0, 1), np.clip(j / (s.UP + s.DN - 2), 0, 1)

    def at(s, q, h, d=0.):
        return s.S.at(*s.uv(q, h)) + s.S.normal(*s.uv(q, h)) * (np.asarray(d, float)[..., None] if np.ndim(d) else d)

    def out(s, q, h):
        return s.S.normal(*s.uv(q, h))


_fits = {}          # the last arrangement that fitted, for each picture


def pack(mat, px, density, pad=6, bands=True):
    """forge.pack in several orders, long pieces laid along each other: slender pieces fit better this way, and a size that fits stays one that fits."""
    items = {k[1]: v for k, v in f.ISLANDS.items() if k[0] == mat}; size = lambda v: int(math.ceil(v * density)); y0, bandr = pad, {}
    for n, (w, h, o) in sorted(items.items(), key=lambda x: -x[1][1]):
        if o.get('band'):
            bandr[n] = (0, y0, px, size(h)); y0 += size(h) + pad * 2
    P = [(n, size(w), size(h)) for n, (w, h, o) in items.items() if not o.get('band')]; best = None
    for order in (lambda t: (-max(t[1:]), -min(t[1:])), lambda t: (-min(t[1:]), -max(t[1:])), lambda t: -t[1] * t[2]):
        for lying in (True, False):
            rect, sky, top = dict(bandr), [(0, y0, px)], y0
            for n, w, h in sorted(P, key=order):
                got = None
                for rot in ((w < h) == lying, (w < h) != lying):
                    a, b = ((h, w) if rot else (w, h)); a += pad * 2; b += pad * 2
                    for i in range(len(sky)):
                        x = sky[i][0]
                        if x + a > px:
                            break
                        t, left, j = 0, a, i
                        while left > 0 and j < len(sky):
                            t = max(t, sky[j][1]); left -= sky[j][2]; j += 1
                        if left <= 0 and t + b <= px and (got is None or (t + b, x) < got[0]):
                            got = ((t + b, x), x, t, a, b, rot)
                if got is None:
                    rect = None; break
                _, x, t, a, b, rot = got; rect[n] = (x + pad, t + pad, a - pad * 2, b - pad * 2) + ((1,) if rot else ()); new = []
                for sx, sy, sw in sky:
                    e = sx + sw
                    if e <= x or sx >= x + a:
                        new.append((sx, sy, sw)); continue
                    if sx < x:
                        new.append((sx, sy, x - sx))
                    if e > x + a:
                        new.append((x + a, sy, e - x - a))
                sky = sorted(new + [(x, t + b, a)]); top = max(top, t + b)
            if rect is not None and (best is None or top < best[1]):
                best = (rect, top)
    if best is None:          # the kit asks once more a hair smaller than what fitted, and now and then exactly that leaves no room: then the larger places serve
        d, old, names = _fits.get(mat, (0, None, None))
        if old and names == sorted(items) and density <= d < density * 1.02:
            return old
        raise RuntimeError(f'{mat} does not fit {px} at {density} px/m')
    _fits[mat] = density, best, sorted(items); return best
