# SPDX-License-Identifier: MIT
"""The Stolen Night on her own skin: python3 sky.py HER.npz PICTURES BEASTS.npz OUT. Paints her wings (one picture each for the dark and the copper dragon) and the back, arms and tail of her body, and the light of the bright stars.
Everything is a function of the place on her at rest (metres: x her left, y up, z ahead), so the sky runs on over every seam from wing tip to wing tip. Her own veins, scales, torn edges and holes stay."""
import json
import os
import sys
from multiprocessing import get_context

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
FINAL = os.environ.get("FINAL") == "1"                                                      # smallest files, slow
V = lambda *a: np.array(a, "f4")
sm = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))
ss = lambda a, b, x: sm((x - a) / (b - a))
lin = lambda a: np.where(a <= .04045, a / 12.92, ((np.maximum(a, 0) + .055) / 1.055) ** 2.4).astype("f4")
srgb = lambda a: np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-9) ** (1 / 2.4) - .055).astype("f4")
GOLD = V(.78, .50, .17)

# who stands where: middle (x, z), how wide, turned (degrees, up = towards her head), which way it looks (1 = to her left)
FIGURES = dict(pegasus=(6.35, -1.45, 3.5, 6, 1), fox=(11.75, -2.55, 2.9, -24, 1), turtle=(15.7, -2.35, 2.6, -14, 1), croc=(17.6, .62, 4.4, -2, 1),
               horse=(-6.1, -1.85, 4.4, -8, -1), scorpion=(-11.0, -3.75, 2.3, 12, -1), leopard=(-14.9, -2.05, 3.2, 30, -1), dragon=(-17.6, .50, 2.9, 2, -1))
HEART = "dragon", 4                                                                          # the star that is missing: its fifth, between the wings


# ------------------------------------------------------------------------------------------------ pictures
def lay(A, uv, F, n):
    """What the points know (A) for every place of an n by n picture; and where there is any"""
    out, on = np.zeros((n, n, A.shape[1]), "f4"), np.zeros((n, n), bool)
    T = uv[F].astype("f8")
    T -= np.floor(T.mean(1, keepdims=True))
    T *= n
    _, u = np.unique(np.round(T.reshape(len(T), 6), 2), axis=0, return_index=True)            # what is seen from both sides lies there twice
    for t, f in zip(T[u], F[u]):
        A0, B, C = t
        e = (B[0] - A0[0]) * (C[1] - A0[1]) - (B[1] - A0[1]) * (C[0] - A0[0])
        x0, y0 = np.maximum(np.floor(t.min(0) - .5), 0).astype(int)
        x1, y1 = np.minimum(np.ceil(t.max(0) + .5), n).astype(int)
        if x1 <= x0 or y1 <= y0 or abs(e) < 1e-9:
            continue
        X, Y = np.arange(x0, x1) + .5 - A0[0], (np.arange(y0, y1) + .5 - A0[1])[:, None]
        a, b = (X * (C[1] - A0[1]) - Y * (C[0] - A0[0])) / e, ((B[0] - A0[0]) * Y - (B[1] - A0[1]) * X) / e
        k = (a >= -1e-4) & (b >= -1e-4) & (a + b <= 1.0001)
        if k.any():
            a, b = a[k].astype("f4")[:, None], b[k].astype("f4")[:, None]
            out[y0:y1, x0:x1][k] = A[f[0]] * (1 - a - b) + A[f[1]] * a + A[f[2]] * b
            on[y0:y1, x0:x1][k] = True
    return out, on


def soft(a, k):
    a = a.astype("f4")
    for ax in (0, 1):
        for _ in range(2):
            c = np.cumsum(np.pad(a, [(k + 1, k) if q == ax else (0, 0) for q in range(a.ndim)], "edge"), ax, dtype="f8")
            m = c.shape[ax]
            a = ((np.take(c, range(2 * k + 1, m), ax) - np.take(c, range(0, m - 2 * k - 1), ax)) / (2 * k + 1)).astype("f4")
    return a


def fill(c, on):
    """Colours run on past the edge of every piece, softer the farther away: no seams from afar, and empty places pack to nothing"""
    n, w = c.shape[0], on.astype("f4")
    if n <= 4:
        return np.where(on[..., None], c, (c * w[..., None]).sum((0, 1)) / max(w.sum(), 1))
    q = lambda x: x.reshape(n // 2, 2, n // 2, 2, -1).sum((1, 3))
    s = q(w)
    small = fill((q(c * w[..., None]) / np.maximum(s, 1)).astype("f4"), s[..., 0] > 0)
    return np.where(on[..., None], c, small.repeat(2, 0).repeat(2, 1))


def picture(path, n):
    i = Image.open(path)
    i = i if i.size[0] == n else i.resize((n, n), Image.BOX)
    return np.asarray(i, "f4") / 255


def larger(a):
    return np.stack([np.asarray(Image.fromarray(a[..., k].astype("f4")).resize((a.shape[1] * 2, a.shape[0] * 2), Image.BILINEAR)) for k in range(a.shape[2])], -1)


def save(path, a):
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(path, optimize=True) if FINAL else Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(path, compress_level=3)
    print("WROTE", os.path.basename(path), a.shape, round(os.path.getsize(path) / 1e6, 2), "MB", flush=True)


# ------------------------------------------------------------------------------------------------ the sky
TABLE = np.random.default_rng(1224).random((64, 64, 64), "f4")


def grain(P, f, seed):
    q = P * V(f, f, f) + V(seed * 7.31 % 64, seed * 3.17 % 64, seed * 11.93 % 64) + 640
    i = np.floor(q).astype("i4")
    t = q - i
    t = t * t * (3 - 2 * t)
    i &= 63
    j = (i + 1) & 63
    r = 0
    for a, wa in ((i[:, 0], 1 - t[:, 0]), (j[:, 0], t[:, 0])):
        for b, wb in ((i[:, 1], 1 - t[:, 1]), (j[:, 1], t[:, 1])):
            r = r + wa * wb * (TABLE[a, b, i[:, 2]] * (1 - t[:, 2]) + TABLE[a, b, j[:, 2]] * t[:, 2])
    return r


def clouds(P, f, many=5, seed=0, keep=.5):
    """0 to 1, mostly about .5"""
    r, w, s = 0, 1, 0
    for k in range(many):
        r, s, w, f = r + w * grain(P, f, seed + k * 1.7), s + w, w * keep, f * 2.03
    return r / s


def heaven(P):
    """Colour of the sky at places on her, how much of the Milky Way there is, and how thick the stars stand"""
    x, z = P[:, 0], P[:, 2]
    ax = np.abs(x)
    Q = P * V(1, .5, 1)
    pull = lambda q, f, k, far: q + np.stack([(clouds(q, f, 3, k) - .5) * far, 0 * x, (clouds(q, f, 3, k + 9) - .5) * far], -1).astype("f4")
    A = pull(Q, .40, 61, 1.9)                                                                 # everything in it is drawn out in wisps
    B = pull(A, 1.5, 71, .55)
    big, bend, lump, fine = clouds(Q, .23, 4, 3), clouds(Q, .34, 4, 11), clouds(B, .85, 6, 23, .58), clouds(B, 3.3, 4, 37, .6)
    deep = np.clip(.5 + 3.0 * (big * .7 + clouds(A, .7, 4, 29) * .3 - .5), 0, 1)[:, None]
    c = V(.0022, .0056, .027) * (1 - deep) + V(.0044, .0150, .072) * deep
    out = ss(10, 24, ax)[:, None]
    c = c * (1 - .18 * out) + V(.0012, .0004, .0055) * out
    c *= 1 + .30 * ss(8, 1, ax)[:, None]
    # the Milky Way: over her shoulders, out under the arms, and along the fingers
    mid = np.interp(ax, [0, 3, 6, 9, 12, 16, 20, 25], [-.9, -1.15, -1.5, -1.45, -1.15, -.55, .35, 1.1]) + 2.4 * (bend - .5)
    wide = np.interp(ax, [0, 5, 12, 18, 25], [1.0, 1.15, .90, .66, .40])
    d = (z - mid) / wide
    band, core = np.exp(-d * d * .95), np.exp(-(d / .42) ** 2)
    arm = np.exp(-((z - np.interp(ax, [8, 11, 14, 17], [-1.6, -2.7, -3.9, -5.0]) - 1.2 * (bend - .5)) / .50) ** 2) * ss(8, 11, ax) * ss(18, 13, ax)
    way = np.clip(band + .5 * arm, 0, 1)
    knots = np.clip(.5 + 3.4 * (lump - .5) + 1.3 * (fine - .5), 0, 1.4)
    glow = way * (.22 + .62 * knots) + core * (.10 + .42 * knots ** 1.5) * ss(20, 9, ax)
    # dark dust: one long rift through its middle, and threads that leave it
    thread = lambda f, k, w: np.exp(-((clouds(B, f, 5, k, .55) - .5) / w) ** 2)
    rift = np.exp(-((d + .12 - 3.4 * (clouds(A, .45, 5, 51, .55) - .5)) / .17) ** 2) * ss(.8, 2.5, ax) * ss(19, 13, ax)
    dust = np.clip(.95 * rift + (.75 * thread(.55, 57, .022) + .55 * thread(1.15, 67, .018)) * way * ss(1.6, .2, np.abs(d)), 0, 1)
    dust *= .55 + .45 * np.clip(.5 + 3 * (fine - .5), 0, 1)
    glow = glow * (1 - .84 * dust)
    warm = (np.exp(-((ax - 4.4) / 5.5) ** 2) * np.clip(core * .8 + .35 * knots - .1, 0, 1))[:, None]
    c = c * (1 - .55 * (dust * way)[:, None]) + glow[:, None] ** 1.35 * (V(.078, .118, .235) * (1 - warm) + V(.260, .202, .176) * warm)
    for a, b, q, col in ((4.4, -2.9, .42, V(.060, .012, .030)), (9.4, -.9, .34, V(.012, .040, .062)), (-7.9, -1.1, .46, V(.055, .014, .040)), (-4.1, -3.0, .30, V(.010, .045, .055)), (14.2, -1.3, .30, V(.050, .012, .030)), (-13.4, -.7, .34, V(.050, .016, .034)), (.35, -3.6, .3, V(.03, .008, .02))):
        g = np.exp(-(((x - a) ** 2 + (z - b) ** 2) / q ** 2) * np.clip(2.2 - 2.4 * lump, .5, 2))
        c = c + (g * np.clip(.2 + 1.2 * knots, 0, 1.3) * .8)[:, None] * col                   # clouds that glow, small, for who comes close
    many = (.09 + 1.7 * np.clip(glow, 0, 1.3) ** 1.2 + 1.0 * np.clip(4 * (clouds(Q, .55, 3, 77) - .60), 0, 1)) * (1 - .80 * dust)
    return c.astype("f4"), glow.astype("f4"), many.astype("f4")


TINT = np.array([(.72, .84, 1.), (.86, .92, 1.), (1., .98, .94), (1., .87, .66), (1., .68, .40)], "f4")


PER = 221.                                                                                   # sizes of stars are counted in 221sts of a metre: the painter's points on a wing of 4096


class Lights:
    """Stars, drawn straight into the picture, but round on her: `paint` is what one sees by day, `shine` the light of the bright ones"""

    def __init__(s, M, on, rng):
        n = len(on)
        s.n, s.M, s.on, s.rng, s.paint, s.shine = n, M, on, rng, np.zeros((n, n, 3), "f4"), np.zeros((n // 2, n // 2, 3), "f4")

    def lies(s, x, y):
        """What one step right and one step down in the picture is on her, in 221sts of a metre (3, 2)"""
        n, i, j = s.n, int(np.clip(x, 2, s.n - 3)), int(np.clip(y, 2, s.n - 3))
        r = []
        for a, b in ((0, 1), (1, 0)):
            p, q = (j + a, i + b), (j - a, i - b)
            p, q = p if s.on[p] else (j, i), q if s.on[q] else (j, i)
            r.append((s.M[p][:3] - s.M[q][:3]) * PER / max(abs(p[0] - q[0]) + abs(p[1] - q[1]), 1))
        J = np.stack(r, 1).astype("f8")
        if not s.on[j, i] or min(np.linalg.norm(J, axis=0)) < 1e-3 or max(np.linalg.norm(J, axis=0)) > 60:
            J = np.eye(3)[:, [0, 2]] * 4096 / n * 1.
        return J

    def dot(s, A, x, y, reach, J=None):
        """The piece of A round x, y, and for its places how far they lie away on her: to her left, ahead, and altogether"""
        J, k = s.lies(x, y) if J is None else J, s.n / len(A)
        w, h = (int(np.ceil(reach / max(np.linalg.norm(J[:, i]), .2) / k)) + 1 for i in (0, 1))
        x, y, n = x / k, y / k, len(A)
        x0, y0, x1, y1 = max(int(x) - w, 0), max(int(y) - h, 0), min(int(x) + w + 1, n), min(int(y) + h + 1, n)
        X, Y = (np.arange(x0, x1) + .5 - x) * k, ((np.arange(y0, y1) + .5 - y) * k)[:, None]
        O = X[..., None] * J[:, 0] + Y[..., None] * J[:, 1]
        return A[y0:y1, x0:x1], O[..., 0], O[..., 2], np.sqrt((O * O).sum(-1)), float(np.sqrt(np.linalg.norm(np.cross(J[:, 0], J[:, 1])))) * k

    def star(s, x, y, r, tint, power=1., halo=0., shine=0.):
        J = s.lies(x, y)
        A, _, _, d, one = s.dot(s.paint, x, y, r * (7 if halo else 2.2) + 1, J)
        if not A.size:
            return
        p, q = power * min(1., (r / (.8 * one)) ** 2), max(r, .8 * one)                          # smaller than a point of the picture: fainter instead
        white = .4 * np.clip(1.2 - d / q, 0, 1)[..., None]
        A += (np.clip(1.35 - d / q * .75, 0, 1) ** 1.4 * p + halo * np.exp(-(d / (q * 2.6)) ** 1.1))[..., None] * (tint * (1 - white) + white)
        if shine:
            A, _, _, d, one = s.dot(s.shine, x, y, r * 6 + 2, J)
            q = max(r, .8 * one)
            A += (shine * min(1., (r / (.8 * one)) ** 2) * (np.clip(1.4 - d / q, 0, 1) ** 1.4 + .07 * np.exp(-(d / (q * 2.)) ** 1.)))[..., None] * tint

    def scatter(s, many, on, count, least, most=26., far=1.):
        """Many faint ones, few bright ones; `many` says how thick they stand"""
        n, m = s.n, many.shape[0]
        count = int(count)
        p = np.cumsum((many * on).ravel(), dtype="f8")
        i = np.searchsorted(p, s.rng.random(count) * p[-1])
        y, x = np.divmod(np.minimum(i, m * m - 1), m)
        k = n // m
        x, y = (x + s.rng.random(count)) * k, (y + s.rng.random(count)) * k
        f = np.minimum(least * s.rng.random(count) ** (-1 / 1.18), most)
        t = s.rng.choice(5, count, p=(.30, .30, .22, .13, .05))
        small = f < .55
        X, Y = x[small] - .5, y[small] - .5                                                   # the dust: single points
        i0, j0 = np.floor(X).astype(int), np.floor(Y).astype(int)
        for a in (0, 1):
            for b in (0, 1):
                w = np.abs(1 - a - (X - i0)) * np.abs(1 - b - (Y - j0))
                u, v = i0 + a, j0 + b
                g = (u >= 0) & (v >= 0) & (u < n) & (v < n)
                np.add.at(s.paint, (v[g], u[g]), (w * (.10 + 1.0 * f[small]))[g][:, None] * TINT[t[small]][g])
        for a, b, q, c in zip(x[~small], y[~small], f[~small], t[~small]):
            s.star(a, b, far * 1.15 * q ** .46, TINT[c], min(1., .42 * q ** .5 + .12), .035 if q > 8 else 0, max(0., min(1., (q - 5) / 16)) * .8)
        return (f > 5).sum()


def between(P, a, b):
    """How far places are from the line a to b, and how far along it"""
    d = b - a
    L = float(np.linalg.norm(d))
    t = ((P - a) @ d) / L
    return np.hypot(t - np.clip(t, 0, L), (P - a) @ V(-d[1], d[0]) / L), t, L


def constellation(name, P2, beasts, x):
    """Gold lines, the drawing behind them, and the stars' places, for places P2 (x, z) of the picture"""
    cx, cz, k, turned, way = FIGURES[name]
    s, c = np.sin(np.radians(turned)), np.cos(np.radians(turned))
    draw, box, star, line = (beasts[f"{name}.{q}"] for q in ("draw", "box", "star", "line"))
    put = lambda q: np.stack([cx + k * (q[..., 0] * way * c - q[..., 1] * s), cz + k * (q[..., 0] * way * s + q[..., 1] * c)], -1).astype("f4")
    q = (P2 - V(cx, cz)) / k
    u, v = (q[:, 0] * c + q[:, 1] * s) * way, -q[:, 0] * s + q[:, 1] * c
    h, w = draw.shape[:2]
    X, Y = np.clip((u / box[0] + .5) * w - .5, 0, w - 1.01), np.clip((.5 - v / box[1]) * h - .5, 0, h - 1.01)
    i, j = X.astype(int), Y.astype(int)
    a, b = (X - i)[:, None], (Y - j)[:, None]
    D = draw.astype("f4") / 255
    m = (D[j, i] * (1 - a) + D[j, i + 1] * a) * (1 - b) + (D[j + 1, i] * (1 - a) + D[j + 1, i + 1] * a) * b
    m = m * ((np.abs(u) < box[0] / 2) & (np.abs(v) < box[1] / 2))[:, None]
    S, gold = put(star), np.zeros(len(P2), "f4")
    for n, (e, g) in enumerate(line):
        d, t, L = between(P2, S[e], S[g])
        gap = min(.13, L * .28)
        one = ss(.0150, .0085, d) * ss(gap - .012, gap + .012, t) * ss(L - gap + .012, L - gap - .012, t)
        if name == HEART[0] and (HEART[1] in (e, g) or n > 8):
            one = one * ss(.0, .25, np.sin(t * 2 * np.pi / .115))                              # not finished: only dotted in
        gold = np.maximum(gold, one)
    return S, gold, m[:, 0], m[:, 1]


def gilt(L, x, y, r, long, turned):
    """A star of a constellation: a warm light with eight fine points of gold leaf"""
    A, X, Y, d, one = L.dot(L.paint, x, y, long)
    c, s = np.cos(turned), np.sin(turned)
    u, v = np.abs(X * c + Y * s), np.abs(Y * c - X * s)
    ray = lambda a, b, k: np.clip(1 - a / (long * k), 0, 1) ** 1.3 * np.clip(1.4 - b / np.maximum(r * .55 * np.clip(1 - a / (long * k), .12, 1), .6 * one), 0, 1)
    p, q = np.abs(u + v) * .7071, np.abs(u - v) * .7071
    g = np.maximum(np.maximum(ray(u, v, 1), ray(v, u, 1)), .8 * np.maximum(ray(p, q, .58), ray(q, p, .58))).clip(0, 1)
    A[...] = A * (1 - g[..., None]) + g[..., None] * V(.95, .72, .36)
    L.star(x, y, r, V(1., .93, .78), 1., .05, 1.)


# ------------------------------------------------------------------------------------------------ her wings
def wings(her, src, beasts, out, n):
    rng, h = np.random.default_rng(2224), n // 2
    P, uv, F = (her[f"dragon.wing.{q}"] for q in ("P", "uv", "F"))
    names, spots = [str(q) for q in her["names"]], {}
    M, on = lay(P, uv, F, n)
    m, mon = M[1::2, 1::2], on[1::2, 1::2]
    q = np.zeros((h, h, 5), "f4")
    a, b, c = heaven(m[mon])
    q[mon] = np.c_[a, b, c]
    print("WING", round(on.mean() * 100, 1), "% of the picture, sky from", a.min(0), "to", a.max(0), flush=True)
    L = Lights(M, on, rng)
    print("bright", L.scatter(q[..., 4], mon, 110000 * (n / 4096) ** 1.2, .040), L.scatter(q[..., 4] ** .5, mon, 5200, .25), flush=True)
    at = np.full((h, h), -1)
    at[mon] = np.arange(mon.sum())
    XZ, place = m[mon][:, (0, 2)], np.argwhere(mon)
    find = lambda p: (lambda i: (place[i][1] * 2 + 1.5, place[i][0] * 2 + 1.5, float(np.hypot(*(XZ[i] - p)))))(int(((XZ - V(*p)) ** 2).sum(1).argmin()))
    for x, z, r, t in ((3.2, -.55, 5.6, 0), (4.35, -3.3, 4.6, 3), (9.05, -3.6, 5.4, 1), (10.2, .15, 6.6, 0), (13.9, -.1, 5.0, 4), (14.4, -4.0, 4.6, 1), (19.6, -1.0, 5.6, 1), (21.9, 1.0, 5.0, 3), (-3.0, -.7, 5.0, 3), (-3.9, -3.2, 5.8, 0), (-8.7, -.2, 4.8, 1), (-9.6, -4.0, 5.4, 4), (-13.0, -.3, 6.8, 1), (-13.6, -4.1, 4.8, 0), (-19.4, -1.1, 5.0, 3), (-22.3, 1.1, 5.6, 0)):
        X, Y, d = find((x, z))
        if d < .1:
            L.star(X, Y, r, TINT[t], 1., .10, 1.)
    for x, z, many, wide, t in ((8.7, -2.6, 34, .20, 0), (13.0, -1.9, 26, .15, 3), (-8.9, -2.2, 40, .24, 1), (-5.2, -.35, 24, .14, 0), (3.6, -1.9, 30, .22, 3)):      # little flocks of stars
        X, Y, d = find((x, z))
        for a, b, r in zip(*rng.normal(0, wide, (2, many)), np.exp(rng.normal(.60, .35, many))):
            e, f, g = find((x + a, z + b))
            if g > .03:
                continue
            L.star(e, f, float(min(r, 3.6)), TINT[t], .9, .04 if r > 2.4 else 0, .5 if r > 2.4 else 0)
    gold, lines = np.zeros((n, n), "f4"), np.zeros((n, n, 2), "f4")
    flat = np.flatnonzero(on)
    P2 = M.reshape(-1, 3)[flat][:, (0, 2)]
    worn = .55 + .45 * ss(.36, .52, clouds(M.reshape(-1, 3)[flat], 6., 3, 5))
    for name, (cx, cz, k, *_) in FIGURES.items():
        near = np.abs(P2 - V(cx, cz)).max(1) < k * .75
        S, g, d, i = constellation(name, P2[near], beasts, None)
        f = flat[near]
        gold.reshape(-1)[f] = np.maximum(gold.reshape(-1)[f], g * worn[near])
        lines.reshape(-1, 2)[f] = np.maximum(lines.reshape(-1, 2)[f], np.c_[d, i])
        lost = 0
        for j, p in enumerate(S):
            X, Y, d = find(p)
            if d > .06:
                lost += 1
                continue
            if (name, j) == HEART:                                                          # the empty place
                A, _, _, r, o = L.dot(L.paint, X, Y, 30)
                A += (np.clip(1.6 - np.abs(r - 22) / max(1.6, o), 0, 1) * .9)[..., None] * GOLD
                continue
            r = (6.4, 4.6, 5.4, 4.2, 5.0)[(j * 7 + len(name)) % 5] * (.8 + .06 * k)
            gilt(L, X, Y, r, r * 5.2, .2 * j)
        near = [int(((P[:, (0, 2)] - p) ** 2).sum(1).argmin()) for p in S]                  # for effects: where each star is at rest, and which joints carry it
        spots[name] = dict(stars=[dict(at=[round(float(q), 3) for q in (p[0], P[i, 1], p[1])], joints={names[int(j)]: round(float(w), 3) for j, w in zip(her["dragon.wing.J"][i], her["dragon.wing.W"][i]) if w > .02}, **({"missing": True} if (name, k) == HEART else {})) for k, (p, i) in enumerate(zip(S, near))], lines=beasts[f"{name}.line"].tolist())
        print(name, "stars off the skin:", lost, "of", len(S), flush=True)
    with open(f"{out}/night_stars.json", "w") as f:
        json.dump(dict(about="The constellations on her wings: metres of the model at rest (the game shows her at 75 %), x to her left, y up, z ahead", **spots), f, separators=(",", ":"))
    base, band = larger(q[..., :3]), larger(q[..., 3:4])[..., 0]
    base += lines[..., 1:] * V(.004, .009, .022) + lines[..., :1] * V(.050, .078, .150)
    light = L.paint
    glow = L.shine + .030 * np.clip(q[..., 3:4], 0, 1) ** 1.5 * V(.60, .78, 1.) + .12 * soft(gold, 1)[1::2, 1::2, None] * GOLD
    save(f"{out}/wing_stars.png", srgb(glow * mon[..., None]))
    for t in ("", "2"):
        own = picture(f"{src}/wing_albedo{t}.png", n)
        c, hole = lin(own[..., :3]), own[..., 3]
        lum = fill((c @ V(.3, .55, .15))[..., None], hole > .5)[..., 0]
        e = n / 4096
        wide = soft(lum, int(60 * e))
        usual = float(np.median(wide[on]))
        fine, broad = np.clip(lum / (soft(lum, max(2, int(9 * e))) + 1e-4), .25, 1.7), np.clip(soft(lum, max(2, int(9 * e))) / usual, .22, 1.35)
        rim = ss(1.45, 2.4, soft(lum, max(1, int(3 * e))) / usual)[..., None]
        k = fine ** 1.15 * broad ** .62
        a = base * k[..., None]
        a = a * (1 - .42 * rim) + .42 * rim * lum[..., None] * V(.42, .56, .92)                # the torn edges stay pale
        a = a * (1 - .05) + c * .05
        g = (gold * np.clip(fine, .5, 1.2))[..., None]
        a = a * (1 - g) + g * GOLD * (.55 + .45 * np.clip(broad, 0, 1))[..., None]
        s = np.clip(light * np.clip(.45 + .55 * fine, .4, 1.1)[..., None], 0, 1)
        a = a * (1 - s.max(-1, keepdims=True)) + s * .92
        a = fill(a, on)
        save(f"{out}/wing_night{t}.png", np.concatenate([srgb(a), hole[..., None]], -1))
        if not t:
            plan(f"{out}/plan.jpg", M[on], srgb(a)[on], hole[on])
    orm = picture(f"{src}/wing_orm.png", min(n, 1024))                                          # a night sky doesn't shine like wet skin: her own roughness, lifted
    save(f"{out}/wing_rough.png", np.stack([orm[..., 0], orm[..., 1] * .35 + .58, orm[..., 2]], -1))


def plan(path, P, c, hole, px=78):
    """The painted wings from above, for a first look"""
    w, h = int(51 * px), int(8.5 * px)
    x, y = ((25.5 - P[:, 0]) * px).astype(int).clip(0, w - 1), ((2.4 - P[:, 2]) * px).astype(int).clip(0, h - 1)
    k = hole > .5
    i, s = (y * w + x)[k], np.zeros((h * w, 3))
    n = np.bincount(i, minlength=h * w)
    for q in range(3):
        s[:, q] = np.bincount(i, c[k][:, q], h * w)
    im = np.where(n[:, None] > 0, s / np.maximum(n, 1)[:, None], .55).reshape(h, w, 3)
    im = np.concatenate([im[:, :w // 2], im[:, w // 2:]], 0)
    Image.fromarray((im * 255).astype("u1")).save(path, quality=92)


# ------------------------------------------------------------------------------------------------ her back, her arms, her tail
def body(her, src, out, part="body", n=2048):
    """part: her body, or the head's picture, which begins between her shoulders"""
    rng, names = np.random.default_rng(77 if part == "body" else 78), [str(q) for q in her["names"]]
    P, N, uv, F, J, W = (her[f"dragon.{part}.{q}"] for q in ("P", "N", "uv", "F", "J", "W"))
    W = W / W.sum(1, keepdims=True)
    share = lambda *a: (W * np.isin(J, [i for i, q in enumerate(names) if q.startswith(a)])).sum(1)
    arm, hand, leg = share("wing"), share("wing_hand", "wing_finger", "wing_skin1", "wing_skin2", "wing_skin3"), share("thigh", "lower_leg", "hind", "toe", "r_toe")
    line = [f"tail_{i:03d}" for i in range(16, 0, -1)] + ["pelvis"] + [f"spine_{i:03d}" for i in range(1, 6)] + [f"neck_{i:03d}" for i in range(1, 13)]
    rest = {q: her["rest"][i][:3, 3] for i, q in enumerate(names)}
    lz, ly = np.array([rest[q][2] for q in line]), np.array([rest[q][1] for q in line])
    o = np.argsort(lz)
    y = P[:, 1] - np.interp(P[:, 2], lz[o], ly[o])
    r = np.maximum(np.hypot(P[:, 0], y), .05)
    up = y / r
    M, on = lay(np.c_[P, N, up, arm, hand, leg].astype("f4"), uv, F, n)
    A = M[on]
    p, ny, up, arm, hand, leg = A[:, :3], A[:, 4], A[:, 6], A[:, 7], A[:, 8], A[:, 9]
    c, band, many = heaven(p)
    wob = (clouds(p, 1.3, 4, 91) - .5) * 1.1 + (clouds(p, 9., 2, 95) - .5) * .7
    trunk = ss(-.42, .34, up + .55 * wob)
    limb = np.maximum(ss(-1.05, -.35, ny + .45 * wob), ss(3.4, 5.6, np.abs(p[:, 0]) + 1.2 * wob))      # an arm turns to sky as it leaves her body
    k = trunk * (1 - ss(.25, .7, arm)) + limb * ss(.25, .7, arm)
    k = np.maximum(k, ss(.3, .8, hand))                                                     # her fingers all round: from below they are the ribs of the sky
    k *= 1 - ss(.15, .75, leg + .25 * wob)
    k *= 1 - ss(3.0, 4.7, p[:, 2] + .7 * wob) * (1 - ss(.3, .7, arm))                          # it ends at the hoops on her neck
    print(part.upper(), round(on.mean() * 100, 1), "% of the picture, night on", round(float((k > .5).mean() * 100), 1), "% of her", flush=True)
    S, D = np.zeros((n, n, 5), "f4"), np.zeros((n, n), "f4")
    S[on] = np.c_[c, band, k]
    D[on] = many * ss(.5, 1, k) * (.35 + .65 * ss(-.2, .5, ny))
    L = Lights(M, on, rng)
    print("bright", L.scatter(D, on, 14000 if part == "body" else 2600, .045, 10.), L.scatter(D ** .5, on, 700 if part == "body" else 60, .28, 14., .85), flush=True)
    # a gold thread along every finger, from star cap to star cap, above and below
    g = np.zeros(len(p), "f4")
    for s in "LR":
        for f in range(1, 5):
            Q = [rest[f"wing_finger{f}_{i}_{s}"] for i in range(1, 5)]
            Q.append(Q[3] + (Q[3] - Q[2]) * .75)
            for i, (a, b) in enumerate(zip(Q, Q[1:])):
                d, t, l = between(p[:, (0, 2)], V(a[0], a[2]), V(b[0], b[2]))
                g = np.maximum(g, ss(.0125, .0065, d) * ss(.10, .16, t) * ss(l + .001, l - .05, t) * (hand > .5) * (np.abs(ny) > .45) * (1 if i < 3 else ss(l, l * .3, t)))
    G = np.zeros((n, n), "f4")
    G[on] = g * (.6 + .4 * ss(.36, .52, clouds(p, 6., 3, 5)))
    if part == "body":
        glow = L.shine + .06 * G[1::2, 1::2, None] * GOLD
        save(f"{out}/body_stars.png", srgb(glow * on[1::2, 1::2, None]))
    for t in ("", "2"):
        own = lin(picture(f"{src}/{part}_albedo{t}.png", n)[..., :3])
        lum = fill((own @ V(.3, .55, .15))[..., None], on)[..., 0]
        fine, broad = np.clip(lum / (soft(lum, 14) + 1e-4), .2, 2.2), np.clip(soft(lum, 14) / .05, .55, 1.3)
        a = S[..., :3] * (fine ** 1.25 * broad ** .4 * .95)[..., None] + (ss(1.25, 2., fine) * .026)[..., None] * V(.45, .7, 1.)
        m = np.clip(S[..., 4:] + .35 * (S[..., 4:] * (1 - S[..., 4:]) * 4) * (1 - fine[..., None]), 0, 1) * .97
        a = own * (1 - m) + a * m
        a = a * (1 - G[..., None]) + G[..., None] * GOLD * .9
        s = np.clip(L.paint * np.clip(.3 + .7 * fine, .3, 1.1)[..., None], 0, 1)
        a = a * (1 - s.max(-1, keepdims=True)) + s * .9
        save(f"{out}/{part}_night{t}.png", srgb(fill(a, on)))


def one(job):
    what, her, src, beasts, out = job
    her = np.load(her)
    wings(her, src, np.load(beasts), out, int(os.environ.get("WINGS", 4096))) if what == "wings" else body(her, src, out, what)


if __name__ == "__main__":
    her, src, beasts, out = sys.argv[1:5]
    os.makedirs(out, exist_ok=True)
    jobs = [get_context("fork").Process(target=one, args=((w, her, src, beasts, out),)) for w in (sys.argv[5:] or ("wings", "body", "head"))]
    [j.start() for j in jobs]
    [j.join() for j in jobs]
    sys.exit(max(j.exitcode != 0 for j in jobs))
