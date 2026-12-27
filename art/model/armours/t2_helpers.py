"""Shapes the copper armour is made of, and weights the shared scripts don't have."""
import math

import numpy as np

import build as b_
import forge as f
import tack
from forge import R, curve, lerp, spline, ss

X, Y, Z = np.eye(3)
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


# ------------------------------------------------------------------------------------------------ weights
def right(skin):
    """The same weights for a piece that is only on the horse's right."""
    def w(K, V):
        perm = np.array([K.ix[b_.swap(n)] for n in K.names]); return skin(K, V * [-1, 1, 1])[:, perm]
    return w


def both(skin, soft=.05):
    """For one piece that lies over both sides: each point asks its own side."""
    def w(K, V):
        a, b, m = skin(K, V), right(skin)(K, V), ss(-soft, soft, V[:, 0])[:, None]; return a * m + b * (1 - m)
    return w


def joint(**j):
    return lambda K, V: K.one(V, **j)


class Each:
    """Many small stiff things in one part: each moves as one, with the weights `skin` gives at its own middle."""

    def __init__(self, skin):
        self.skin, self.C, self.n = skin, [], []

    def add(self, p, c, had):
        self.C.append(c); self.n.append(p.n - had)

    def __call__(self, K, V):
        return np.repeat(self.skin(K, np.array(self.C)), self.n, 0)


# ------------------------------------------------------------------------------------------------ places on the horse
def neck_surf(T, i, lim, off, n=45, m=33):
    """The neck as one surface: u from place i[0] to i[1] (0 the withers, 60 the poll), v from the crest down to lim(place) degrees."""
    ax, tan, up = tack.neck_axis(T); q = np.linspace(i[0], i[1], n); g = lambda A: np.stack([np.interp(q, np.arange(60), A[:, k]) for k in range(3)], 1); C, U, t = g(ax), g(up), g(tan); a = np.radians(lim(q))[:, None] * np.linspace(0, 1, m)[None]
    O = np.repeat(C[:, None], m, 1); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * U[:, None]; return f.Surf(f.raysurf(T, O, D, off, 5, hold=.002, reach=.6), out=lambda p: p - O), t


def chest_surf(T, s1, low, off, n=45, m=33):
    """Chest and shoulders as one surface: u along the side from the middle of the chest, v from the neck's foot down to low(s) metres under the widest line."""
    s = np.linspace(0, s1, n); t = np.linspace(0, 1, m); top = np.minimum(tack.TOP(s), 72.); lo = low(s); L = np.radians(top) * .42; x = L[:, None] - (L + lo)[:, None] * t[None]; e = np.where(x > 0, np.degrees(x / .42), x)
    P = tack.shell(T, s, e, off, smooth=5, hold=.002, flare=.0); return f.Surf(P, out=lambda q: q - np.array([0, tack.CF, 1.6])), s


def drape(T, y, e, lean, off, smooth=10, hold=.006, hang=0.):
    """Cloth thrown over the back. y (n,), e (n, m): 0 to 180 = degrees over the back from the right side to the left; under 0 and over 180 it hangs, 1 cm for each. lean: metres that the rows go back on their way down (one number, or one for each row)."""
    n, m = e.shape; a = np.radians(np.clip(e, 0, 180)); down = np.maximum(e - 180, 0) / 100 + np.maximum(-e, 0) / 100; O = np.zeros((n, m, 3)); O[..., 1] = y[:, None] + np.reshape(lean, (-1, 1)) * (1 - np.sin(a)); O[..., 2] = tack.ZC
    D = np.stack([-np.cos(a), 0 * a, np.sin(a)], -1); r = f.fillnan(np.array([[T.far(O[i, j], D[i, j], 1.2) for j in range(m)] for i in range(n)])); q = f.blur(r, smooth)
    for _ in range(3):
        q = f.blur(np.maximum(q, r + hold), 3)
    P = O + D * (q + off + hang * np.clip(down / .5, 0, 1.4))[..., None]; P[..., 2] -= down; return P


# ------------------------------------------------------------------------------------------------ things
def arc(P):
    return np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]


def swept(p, path, up, prof, scale, island, **opts):
    """Like Part.sweep, but the piece has its own drawing: u along it in metres, v around it."""
    tan = unit(np.gradient(path, axis=0)); up = np.broadcast_to(np.asarray(up, float), path.shape); up = unit(up - tan * (up * tan).sum(1, keepdims=True)); side = np.cross(tan, up); s = np.broadcast_to(np.asarray(scale, float), (len(path),))
    P = path[:, None] + (side[:, None] * prof[None, :, :1] + up[:, None] * prof[None, :, 1:]) * s[:, None, None]; c = arc(prof) * s.mean(); L = arc(path); uv = np.stack(np.meshgrid(L, c, indexing='ij'), -1); mid = prof[:, 1].min() + np.ptp(prof[:, 1]) * .4
    p.grid(P, island, flip=path + up * (mid * s)[:, None], uv=uv, size=(L[-1], c[-1]), **opts); return P


def turned(p, c, axis, prof, seg, island, ref=(0, 0, 1), flat=False, warp=None, squash=1., fine=1., **opts):
    """Turned shape as a grid that can be dented: prof = (radius, height) from the rim to the middle. flat: drawn as seen from above; otherwise unrolled. fine: how large it is drawn in the picture."""
    seg = max(5, R(seg)); axis = unit(np.asarray(axis, float)); r = np.asarray(ref if abs(axis @ unit(np.asarray(ref, float))) < .98 else (1, 0, 0), float); r = unit(r - axis * (r @ axis)); s = np.cross(axis, r); a = np.linspace(0, 2 * math.pi, seg + 1); q = np.asarray(prof, float); rad, h = q[:, 0], q[:, 1]
    x, y = np.cos(a)[:, None] * rad, np.sin(a)[:, None] * rad * squash; z = np.repeat(h[None], seg + 1, 0); x, y, z = warp(x, y, z) if warp else (x, y, z); P = np.asarray(c, float) + x[..., None] * r + y[..., None] * s + z[..., None] * axis
    m = rad.max() * 1.02; l = np.r_[0, np.cumsum(np.hypot(np.diff(rad), np.diff(h)))]; uv = np.stack([x + m, y + m], -1) if flat else np.stack(np.meshgrid(a * rad.max(), l, indexing='ij'), -1)
    n = np.cross(P[1:, :-1] - P[:-1, :-1], P[:-1, 1:] - P[:-1, :-1]); o = (P[1:, 1:] + P[:-1, :-1]) / 2 - (np.asarray(c, float) + axis * (h.mean() - .5 * np.ptp(h) - rad.max() * (.6 if flat else 0))); p.grid(P, island, flip=bool((n * o).sum() < 0), uv=uv * fine, size=(2 * m * fine, 2 * m * fine) if flat else (a[-1] * rad.max() * fine, l[-1] * fine), **opts); return P


def coil(p, c, n, lay, r, turns=1.8, high=.62, uoff=0., hand=1):
    """A curl of the fleece: copper wire wound into a snail that stands out in the middle. c its foot, n outwards, lay the way the fleece falls."""
    k = f.LOD[0]; n = unit(n); e1 = unit(lay - n * (lay @ n)); e2 = np.cross(n, e1)
    if k < .40:
        seg = 5 if k > .2 else 4; a = np.linspace(0, 2 * math.pi, seg + 1)[:-1]; V = [c + (e1 * math.cos(q) + e2 * math.sin(q)) * r * 1.02 for q in a] + [c + n * r * high * 1.1]; p.island('wire', 1., .06, band=True); p.add(V, [(i, (i + 1) % seg, seg) for i in range(seg)], [[(uoff + .03 * i, .012), (uoff + .03 * i + .03, .012), (uoff + .03 * i, .030)] for i in range(seg)], 'wire'); return
    m = max(8, int(round(turns * (11.5 if k > .8 else 6.5)))); u = np.linspace(0, 1, m + 1); a = (u * turns * 2 * math.pi + .6) * hand; rad = r * (.80 - .74 * u ** .92); h = r * (.06 + high * u ** 1.15); o = np.cos(a)[:, None] * e1 + np.sin(a)[:, None] * e2; path = c + o * rad[:, None] + n * h[:, None]
    w = r * .245 * (1 - .42 * u); q = np.array([(-1, -.25), (-.55, .62), (.55, .62), (1, -.25)]) if k > .8 else np.array([(-1, -.2), (0, .75), (1, -.2)]); p.sweep(path, q * .030, 'wire', up=n * .8 + o * .62, scale=w / .030, uoff=uoff)


def lock(p, top, length, r, turns, uoff=0., lean=(0, 0, 0), start=0.):
    """A ringlet: wire wound like a spring, hanging."""
    k = f.LOD[0]; m = max(5, int(round(turns * (8 if k > .8 else 5 if k > .4 else 2)))); u = np.linspace(0, 1, m + 1); C = np.asarray(top, float) - Z * (length * u)[:, None] + np.asarray(lean, float) * (u ** 1.5)[:, None]; rad = r * (.75 + .5 * np.sin(math.pi * np.clip(u * .9 + .1, 0, 1)) - .55 * u ** 3)
    if k < .40:
        p.tube(C[[0, len(C) // 2, -1]], r * 1.1, 3, 'wire', scale=[.9, 1.1, .2]); return
    a = start + u * turns * 2 * math.pi; o = np.cos(a)[:, None] * X + np.sin(a)[:, None] * Y; w = length / turns * .47; p.sweep(C + o * rad[:, None], np.array([(-1, -.2), (0, .55), (1, -.2)]) * .030, 'wire', up=o, scale=np.full(m + 1, w / .030) * (1 - .35 * u ** 4), uoff=uoff)


def cloth_strip(p, C, side, width, island, n=5, fold=.0, waves=1.5, phase=0., size=None, **opts):
    """A strip of cloth along the line C: `side` across it, folds that run down it."""
    t = np.linspace(-.5, .5, R(n, 2) + 1); L = arc(C); w = np.broadcast_to(np.asarray(width, float), (len(C),)); tan = unit(np.gradient(C, axis=0)); side = np.broadcast_to(np.asarray(side, float), C.shape); out = unit(np.cross(tan, side)); u = L / L[-1]
    P = C[:, None] + side[:, None] * (w[:, None] * t[None])[..., None] + out[:, None] * (fold * w[:, None] * np.sin(2 * math.pi * waves * t[None] + phase + 2.2 * u[:, None]) * (.5 + .5 * u[:, None]))[..., None]; uv = np.stack([np.repeat(L[:, None], len(t), 1), (t[None] + .5) * w[:, None] + (w.max() - w[:, None]) / 2], -1); p.grid(P, island, uv=uv, size=(L[-1], w.max()), **opts); return P


def arrow(shaft, tip, back, r=.0065, feathers=True):
    """What is left of an arrow: tip in the metal, back in the air."""
    tip, back = np.asarray(tip, float), np.asarray(back, float); shaft.tube(np.stack([tip, lerp(tip, back, .5), back]), r, 5, 'wood')
    if feathers:
        d = unit(back - tip); a = unit(np.cross(d, Z)); b = np.cross(d, a)
        for k in range(3):
            q = a * math.cos(k * 2.09) + b * math.sin(k * 2.09); G = np.array([[back - d * .13, back - d * .13 + q * .004], [back - d * .10, back - d * .115 + q * .028], [back - d * .02, back - d * .035 + q * .030], [back - d * .012, back - d * .012 + q * .004]]); shaft.grid(G, 'fletch', size=(.12, .03))
