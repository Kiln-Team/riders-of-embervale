"""Shapes for Emberflight (t7.py): blades like flames, fans of them, and how they get simpler far off."""
import math

import numpy as np

import forge as f
from forge import R, curve, lerp, ss

X, Y, Z = np.eye(3)


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


# half width along a blade: a quill, a belly, a long hollow taper, a needle
FLAME = curve([0, .08, .30, .52, .72, .87, .95, 1], [.34, .46, .86, 1.0, .74, .34, .13, 0])
LEAF = curve([0, .10, .35, .60, .82, .95, 1], [.45, .62, .95, 1.0, .66, .22, 0])


def far():
    """The last level, from 60 m on: a pixel is wider than a hand, only the outline and the colours count."""
    return f.LOD[0] < .15


def blade(p, C, S, w, island, shape=FLAME, ridge=.35, belly=.0, n=16, hollow=0., skew=.0, back=True, twin=True, few=3, kind='feather', **opts):
    """A solid blade: C (k, 3) its middle line, S (k, 3) sideways, w its greatest half width. A ridge on both faces, sharp edges. skew: the ridge lies nearer to one edge. twin: both faces share one drawing.
    back: True both faces, False only the one along N, -1 only the other (what lies on something needs no second one). Far off it is one flat sheet of `few` steps, bent if it is broad."""
    k = few if far() else R(n, 4); t = np.linspace(0, 1, k + 1); q = np.linspace(0, 1, len(C)); C = np.stack([np.interp(t, q, C[:, i]) for i in range(3)], 1); S = np.stack([np.interp(t, q, np.broadcast_to(S, (len(q), 3))[:, i]) for i in range(3)], 1)
    T = unit(np.gradient(C, axis=0)); S = unit(S - T * (S * T).sum(1, keepdims=True)); N = np.cross(T, S); wide = float(np.max(w)); W = np.asarray(w * shape(t))
    v = np.array([-1, -.5, 0, .5, 1]) if f.LOD[0] > .8 or (f.LOD[0] > .4 and wide > .018) else np.array([-1., 1]) if far() and wide < .065 else np.array([-1, 0, 1.]); h = (1 - np.abs(v)) ** (1 + hollow); x = v + skew * (1 - np.abs(v))
    for s in (-1,) if back == -1 else (1, -1) if back and not far() else (1,):
        P = C[:, None] + S[:, None] * (x[None, :, None] * W[:, None, None]) + N[:, None] * ((s * ridge * h[None] * .5 - belly * (v[None] ** 2)) * W[:, None])[..., None]
        p.grid(P, island + ('' if s > 0 or twin else '_b'), flip=C - N * (s * 1.0), kind=kind, **opts)
    return C, T, S, N, W


def laid(p, C, N, w, island, lift=None, **kw):
    """A blade that lies on something: C its middle line on the surface, N the surface's normals; lift(t): how far it comes off, in metres."""
    t = np.linspace(0, 1, len(C)); N = unit(N); C = C + N * (np.zeros(len(C)) if lift is None else lift(t))[:, None]; T = unit(np.gradient(C, axis=0)); S = unit(np.cross(N, T)); return blade(p, C, S, w, island, **kw)


def shell(p, isl, S, on, b0, b1, sectors, radius, r0, off, ridge=.020, cut=.30, lift=.045, twist=0., m=11, flat=None, **kw):
    """A plate pleated like a shell, laid on the surface S round a point: `on(a, b)` -> u, v of S, a metres along and b metres up from the point. Its rays run from the angle b0 to b1 (degrees), each a pleat that ends in a flame's tip. flat(degrees): how much of its height a ray keeps, where something needs the room."""
    k = 6 if f.LOD[0] > .8 else 4 if f.LOD[0] > .4 else 2; nb = int(round(sectors * k)); q = np.linspace(0, sectors, nb + 1); s = np.abs(2 * (q % 1) - 1); be = np.radians(lerp(b0, b1, q / sectors)); mm = R(m, 3); t = np.linspace(0, 1, mm + 1); Rm = np.array([float(radius(math.degrees(x))) for x in be]) * (1 - cut * s ** .75)
    rho = r0 + (Rm[:, None] - r0) * t[None]; g = be[:, None] - twist * (rho - r0); u, v = on(rho * np.cos(g), rho * np.sin(g)); u, v = np.clip(u, 0, 1), np.clip(v, .01, 1); h = off + ridge * ((1 - s) ** .8)[:, None] * ss(0, .45, t)[None] * (.4 + .6 * t[None]) + lift * ss(.55, 1, t)[None] ** 1.5 * (.35 + .65 * (1 - s))[:, None]; h = h if flat is None else .022 + (h - .022) * np.array([float(flat(math.degrees(x))) for x in be])[:, None]; P = S.at(u, v) + S.normal(u, v) * h[..., None]
    p.plate(f.Surf(P, out=S.normal(u, v)), nb, mm, isl, thick=.005, lip=.010, edges='V' if f.LOD[0] > .4 else '', sectors=float(sectors), **kw)


def turned(p, c, n, prof, seg, island, few=None, **kw):
    """A lathe; far off only the rings `few` of it, six-sided, with the same picture."""
    if far():
        full = sum(math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(prof, prof[1:])); p.lathe(c, n, [prof[i] for i in few], int(6.4 / f.LOD[0]), island, uvscale=full, **kw)
    else:
        p.lathe(c, n, prof, seg, island, **kw)


def rosette(p, c, n, r, stone, petals=10, ref=(0, 0, 1)):
    """A turned gold boss with a ring of small flames and an ember in its middle."""
    if far() and r < .06:
        return
    c = np.asarray(c, float); n = unit(np.asarray(n, float)); turned(p, c, n, [(r, -.012), (r * 1.02, .004), (r * .95, .013), (r * .84, .010), (r * .74, .006), (r * .62, .016), (r * .52, .018), (r * .46, .006)], 26, 'rosette', (0, 3, 7), ref=ref)
    turned(stone, c, n, [(r * .50, .004), (r * .47, .4 * r), (r * .30, .60 * r), (0, .66 * r)], 12, 'ember', (0, 3), ref=ref)
    a = unit(np.cross(n, [0, 0, 1.]) if abs(n[2]) < .9 else np.cross(n, X)); b = np.cross(n, a)
    for k in range(petals if f.LOD[0] > .4 else 0):
        g = 2 * math.pi * k / petals; d = a * math.cos(g) + b * math.sin(g); t = np.linspace(0, 1, 9)[:, None]; blade(p, c + n * .012 + d * (r * .60 + r * .62 * t) + n * (.020 * np.sin(math.pi * t)), np.cross(n, d), r * .17, 'petal', shape=LEAF, n=5, ridge=.6, back=False)


def chain(p, path, link, r, flip=0.):
    """Links along a line, every second one turned."""
    if f.LOD[0] < .4:
        return
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; n = max(2, int(L[-1] / (link * 1.42))); s = (np.arange(n) + .5) / n * L[-1]; c = np.stack([np.interp(s, L, path[:, k]) for k in range(3)], 1); T = unit(np.gradient(c, axis=0)); a = np.linspace(0, 2 * math.pi, R(8, 5), endpoint=False)
    for i in range(n):
        u = unit(np.cross(T[i], [0, 0, 1.] if abs(T[i][2]) < .8 else [0, 1., 0])); v = np.cross(T[i], u); u = u if i % 2 else unit(u * .35 + v); p.tube(c[i] + T[i] * (np.cos(a) * link)[:, None] + u * (np.sin(a) * link * .62)[:, None], r, sides=4, island='link', closed=True)


FITS = {}


def pack(mat, px, density, pad=6, bands=True):
    """forge.pack in several orders, long pieces laid along each other: many slender blades fit better this way, and a size that fits stays one that fits."""
    items = {k[1]: v for k, v in f.ISLANDS.items() if k[0] == mat}; size = lambda v: int(math.ceil(v * density)); y0, bandr = pad, {}
    for n, (w, h, o) in sorted(items.items(), key=lambda x: -x[1][1]):
        if o.get('band'):
            bandr[n] = (0, y0, px, size(h)); y0 += size(h) + pad * 2
    P = [(n, size(w), size(h)) for n, (w, h, o) in items.items() if not o.get('band')]; best = None
    for order in (lambda t: (-max(t[1:]), -min(t[1:])), lambda t: (-min(t[1:]), -max(t[1:])), lambda t: -t[1] * t[2]):
        for lying in (True, False):                       # long side along x, or upright
            rect, sky, top = dict(bandr), [(0, y0, px)], y0
            for n, w, h in sorted(P, key=order):
                got = None
                for rot in ((w < h) == lying, (w < h) != lying):
                    a, b = ((h, w) if rot else (w, h)); a += pad * 2; b += pad * 2
                    for i in range(len(sky)):
                        x = sky[i][0]
                        if x + a > px:
                            break
                        t, left, j, waste = 0, a, i, 0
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
    key = (mat, px, tuple(sorted((n, round(w, 6), round(h, 6)) for n, (w, h, o) in items.items()))); d0, old = FITS.get(key, (0., None))
    if best is None and old and density <= d0:             # where all of it fitted a little larger, it fits smaller too, in the same places
        best = ({n: (r[0], r[1]) + ((px, size(items[n][1])) if n in bandr else (size(items[n][1]), size(items[n][0]), 1) if len(r) == 5 else (size(items[n][0]), size(items[n][1]))) for n, r in old[0].items()}, old[1])
    if best is None:
        raise RuntimeError(f'{mat} does not fit {px} at {density} px/m')
    if density > d0:
        FITS[key] = (density, best)
    return best
