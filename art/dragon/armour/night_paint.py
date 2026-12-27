# SPDX-License-Identifier: MIT
"""The pictures of the Stolen Night's metal, stone, enamel and leather: python3 -m armour.night_paint BEASTS.npz OUT. Everything is drawn here, in metres of the piece; nothing is photographed.
Old gold, worked by hand and long worn; the moon and her nights in pale stone; blue enamel with the stars let in; sky iron. For who comes close: degrees that can be read, the animals as signs on the ring, the stargazers' names scratched into the moon's back."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from .night_atlas import ATLAS, PX, SIZE, TWICE

V = lambda *a: np.array(a, "f4")
TAU = 2 * np.pi


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def hexed(h):
    c = np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype("f4")


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)


def blur(A, s):
    fy, fx = np.fft.fftfreq(A.shape[0])[:, None], np.fft.rfftfreq(A.shape[1])[None]
    return np.fft.irfft2(np.fft.rfft2(A) * np.exp(-2 * (np.pi * s) ** 2 * (fx * fx + fy * fy)), s=A.shape).astype("f4")


def noise(n, size, seed, way=(1, 1)):
    """Even noise with spots of about so many points, mean 0, deviation 1; it runs on over the picture's edges"""
    r = np.random.default_rng(seed).standard_normal((n, n)).astype("f4")
    fy, fx = np.fft.fftfreq(n)[:, None] * way[0], np.fft.rfftfreq(n)[None] * way[1]
    q = np.fft.irfft2(np.fft.rfft2(r) * np.exp(-2 * (np.pi * size / 3.2) ** 2 * (fx * fx + fy * fy)), s=(n, n))
    return ((q - q.mean()) / q.std()).astype("f4")


def cloudy(n, size, seed, many=5, keep=.55):
    r = sum(keep ** k * noise(n, max(1.2, size / 2 ** k), seed + 17 * k) for k in range(many))
    return r / r.std()


# ------------------------------------------------------------------------------------------------ drawing
LETTERS = dict(A="0,0 2,6 4,0|1,2 3,2", B="0,0 0,6 3,6 4,5 3,3 0,3 3,3 4,1 3,0 0,0", C="4,5 2,6 0,4 0,2 2,0 4,1", D="0,0 0,6 2,6 4,4 4,2 2,0 0,0", E="4,6 0,6 0,0 4,0|0,3 3,3", F="4,6 0,6 0,0|0,3 3,3", G="4,5 2,6 0,4 0,2 2,0 4,1 4,3 2,3",
               H="0,0 0,6|4,0 4,6|0,3 4,3", I="2,0 2,6", K="0,0 0,6|4,6 0,3 4,0", L="0,6 0,0 4,0", M="0,0 0,6 2,3 4,6 4,0", N="0,0 0,6 4,0 4,6", O="2,0 0,2 0,4 2,6 4,4 4,2 2,0", P="0,0 0,6 3,6 4,5 3,3 0,3", R="0,0 0,6 3,6 4,5 3,3 0,3 4,0",
               S="4,5 2,6 0,5 1,3 3,3 4,1 2,0 0,1", T="0,6 4,6|2,6 2,0", U="0,6 0,1 2,0 4,1 4,6", V="0,6 2,0 4,6", W="0,6 1,0 2,4 3,0 4,6", Y="0,6 2,3 4,6|2,3 2,0", Z="0,6 4,6 0,0 4,0")
LETTERS.update({"0": "2,0 0,2 0,4 2,6 4,4 4,2 2,0", "1": "1,5 2,6 2,0", "2": "0,5 2,6 4,5 4,4 0,0 4,0", "3": "0,6 4,6 2,3 4,2 2,0 0,1", "4": "3,0 3,6 0,2 4,2", "5": "4,6 0,6 0,3 3,3 4,2 3,0 0,0", "6": "4,6 1,4 0,2 2,0 4,2 2,3 0,2", "7": "0,6 4,6 1,0",
                "8": "2,3 0,4 2,6 4,4 2,3 0,1 2,0 4,1 2,3", "9": "4,4 2,3 0,4 2,6 4,4 3,0"})


class Pen:
    """Lines in metres on a piece w by h; see() -> how much of each point they cover"""

    def __init__(s, w, h, per):
        s.w, s.h, s.k = w, h, per * 3
        s.im = Image.new("L", (max(2, round(w * s.k)), max(2, round(h * s.k))))
        s.d = ImageDraw.Draw(s.im)

    def line(s, p, t, tone=255):
        q = [(float(x) * s.k, float(y) * s.k) for x, y in p]
        s.d.line(q, tone, max(1, round(t * s.k)), "curve")

    def ring(s, c, r, t=None, tone=255, a=(0, 360)):
        x, y, r = c[0] * s.k, c[1] * s.k, r * s.k
        s.d.ellipse([x - r, y - r, x + r, y + r], fill=tone) if t is None else s.d.arc([x - r, y - r, x + r, y + r], *a, tone, max(1, round(t * s.k)))

    def star(s, c, r, points=8, inner=.34, turned=0., tone=255):
        a = np.arange(points * 2) / points * np.pi + turned
        q = np.where(np.arange(points * 2) % 2 == 0, np.where((np.arange(points * 2) // 2) % 2 == 0, 1., .62 if points == 8 else 1.), inner * (.62 if points == 8 else 1)) * r
        s.d.polygon([((c[0] + b * np.sin(x)) * s.k, (c[1] - b * np.cos(x)) * s.k) for x, b in zip(a, q)], fill=tone)

    def say(s, text, at, high, t, rng=None, lean=0., tone=255):
        x, u = at[0], high / 6
        for ch in text:
            if ch in LETTERS:
                j = (lambda: rng.normal(0, .28, 2)) if rng else (lambda: np.zeros(2))
                for part in LETTERS[ch].split("|"):
                    p = [np.array([float(v) for v in q.split(",")]) + j() for q in part.split()]
                    s.line([(x + a * u * .86 + b * u * lean, at[1] - b * u) for a, b in p], t, tone)
            x += u * (5.0 if ch in LETTERS and ch not in "I1" else 3.6)
        return x

    def beast(s, B, n, at, wide, way=1):
        """One of the animals as an engraver's sign"""
        d = B[f"{n}.draw"]
        k = max(2, round(wide * B[f"{n}.box"][0] * s.k)), max(2, round(wide * B[f"{n}.box"][1] * s.k))
        i = Image.fromarray(np.maximum(d[..., 0], (d[..., 1] * .42).astype("u1"))).resize(k, Image.BOX)
        i = i if way > 0 else i.transpose(Image.FLIP_LEFT_RIGHT)
        s.im.paste(255, (round(at[0] * s.k - k[0] / 2), round(at[1] * s.k - k[1] / 2)), i)

    def see(s, shape, soft=0.):
        a = np.asarray(s.im.resize((shape[1], shape[0]), Image.BOX), "f4") / 255
        if soft:
            a = blur(np.pad(a, 16, "edge"), soft * s.k / 3)[16:-16, 16:-16]
        return a


GOLD, BRIGHT, BRASS, DIRT = hexed("#a8834a"), hexed("#dcc08a"), hexed("#66491f"), hexed("#1f160e")
STONE, SEA, CHALK = hexed("#c9c4b6"), hexed("#7f8288"), hexed("#ece8dc")
SILVER, TARNISH = hexed("#c4c6c4"), hexed("#4b4a49")
NIGHT, DUSK = V(.0026, .0062, .028), V(.0065, .0200, .085)


class Sheet:
    def __init__(s, beasts):
        n = PX
        s.B, s.c, s.r, s.m, s.H, s.g = beasts, np.zeros((n, n, 3), "f4") + GOLD * .5, np.full((n, n), .6, "f4"), np.zeros((n, n), "f4"), np.zeros((n, n), "f4"), np.zeros((n, n, 3), "f4")
        s.n1, s.n2, s.n3, s.n4 = noise(n, 2.2, 1), noise(n, 8, 2), noise(n, 30, 3), cloudy(n, 120, 4)
        s.wisp = cloudy(n, 60, 40, 6, .62)
        im = Image.new("L", (n * 2, n * 2))                                                     # what a few hundred years of ropes, claws and sand leave
        d, rng = ImageDraw.Draw(im), np.random.default_rng(9)
        for _ in range(5200):
            x, y, a, l = rng.random() * 2 * n, rng.random() * 2 * n, rng.normal(.25, .5) + (np.pi / 2 if rng.random() < .2 else 0), rng.exponential(46) + 6
            for q in (0, 2 * n):
                d.line([x - q, y, x - q + l * np.cos(a), y + l * np.sin(a)], int(rng.uniform(60, 255)), 1 if rng.random() < .93 else 3)
        s.scr = np.asarray(im.resize((n, n), Image.BOX), "f4") / 255

    def at(s, name):
        """-> piece: its places in metres (U along, W across), noises, a pen"""
        x, y, w, h, *t = ATLAS["rect"][name]
        w_, h_, z = SIZE[name]
        band = ATLAS["size"][name][2].get("band")
        p = type("Piece", (), {})()
        p.name, p.turned, p.box, p.w, p.h, p.z = name, bool(t), (x, y, w, h), w_ if not band else PX / ATLAS["density"] / z, h_, z
        if name in TWICE:
            pass
        a, b = (h, w) if t else (w, h)
        p.per = a / p.w
        p.shape = (b, a)
        p.U, p.W = np.meshgrid((np.arange(a) + .5) / a * p.w, (np.arange(b) + .5) / b * p.h)
        p.u, p.v = p.U / p.w, p.W / p.h
        cut = lambda q: q[y:y + h, x:x + w].T if t else q[y:y + h, x:x + w]
        p.n1, p.n2, p.n3, p.n4, p.scr, p.wisp = map(cut, (s.n1, s.n2, s.n3, s.n4, s.scr, s.wisp))
        p.pen = lambda: Pen(p.w, p.h, p.per)
        return p

    def put(s, p, c, r, m, H=0., g=0.):
        x, y, w, h = p.box
        one = np.ones(p.shape, "f4")
        band = ATLAS["size"][p.name][2].get("band")
        for A, q in ((s.c, np.broadcast_to(c, (*p.shape, 3))), (s.r, r * one), (s.m, m * one), (s.H, H * one * p.z), (s.g, np.broadcast_to(np.asarray(g, "f4"), (*p.shape, 3)) if np.ndim(g) else np.zeros((*p.shape, 3), "f4"))):
            q = np.swapaxes(q, 0, 1) if p.turned else q
            e = 5
            q = np.pad(q, [(e, e), (0, 0) if band else (e, e)] + [(0, 0)] * (q.ndim - 2), "edge")
            x0, y0 = 0 if band else x - e, y - e
            a, b = max(0, -y0), max(0, -x0)
            A[y0 + a:y0 + q.shape[0], x0 + b:x0 + q.shape[1]] = q[a:PX - y0, b:PX - x0]


# ------------------------------------------------------------------------------------------------ what it is made of
def cut(p, m, deep=.0022):
    """An engraved line: its depth and the dirt in it"""
    return -deep * m


def gold(p, engraved=None, edges=(), dull=1., raised=None):
    """Old gold: brown where no cloth has been for years, bright where hands and wind go, thin scratches, small dents. edges: where across it an edge runs (0 to 1)"""
    age = ss(-.9, 1.4, .8 * p.n4 + .5 * p.n3 + .25 * p.n2)
    c = lerp(GOLD, BRASS, (.80 * age * dull)[..., None])
    c = lerp(c, DIRT, (.42 * ss(.2, 2.0, p.n3 + .5 * p.n2 + .4 * p.n4))[..., None])
    r = .37 + .20 * age + .04 * p.n1
    H = .0007 * p.n3 + .00025 * p.n2
    c = lerp(c, BRIGHT, (.42 * p.scr)[..., None])
    r, H = r - .05 * p.scr, H - .0005 * p.scr
    for v in edges:
        w = np.exp(-((p.v - v) * p.h / .0075) ** 2) * ss(-1.1, .8, p.n2 + .6 * p.n3)
        c, r = lerp(c, BRIGHT, (.85 * w)[..., None]), r - .10 * w
    if engraved is not None:
        near = blur(np.pad(engraved, 12, "edge"), 2.2)[12:-12, 12:-12]
        c = lerp(c, DIRT, (.92 * engraved + .34 * near * (1 - engraved)).clip(0, 1)[..., None])
        r, H = lerp(r, .75, engraved), H - .0024 * engraved
    if raised is not None:
        c, H = lerp(c, BRIGHT, (.35 * raised)[..., None]), H + .004 * raised
    return c, r.clip(.22, .9), 1 - .0 * age - (.8 * engraved if engraved is not None else 0), H


def rivets(p, places, rad=.017):
    """Domed heads, dirt round them: (shape, dirt)"""
    H, d = np.zeros(p.shape, "f4"), np.zeros(p.shape, "f4")
    for x, y in places:
        q = np.hypot(p.U - x, p.W - y)
        H = np.maximum(H, np.sqrt(np.clip(1 - (q / rad) ** 2, 0, 1)))
        d = np.maximum(d, np.exp(-((q - rad * 1.12) / (rad * .28)) ** 2))
    return H, d


def riveted(p, M, places, rad=.017):
    c, r, m, H = M
    dome, dirt = rivets(p, places, rad)
    on = dome > .02
    c = lerp(c, DIRT, (.85 * dirt * ~on)[..., None])
    c = np.where(on[..., None], lerp(GOLD * .9, BRIGHT, (.75 * ss(.45, 1, dome))[..., None]), c)
    return c, np.where(on, .34, r), np.where(on, 1, m), H + dome * rad * .55


def stone(p, craters=40, seed=3, bright=1.):
    """The moon herself: pale stone, her grey seas, craters with bright rims, rays from the youngest"""
    sea = ss(-.05, 1.0, p.n4 * 1.0 + p.wisp * .35 - .15)
    c = lerp(lerp(STONE, CHALK, ss(-.4, 1.6, p.n3 * .6 + p.wisp * .5)[..., None]), SEA, (.80 * sea)[..., None]) * bright
    H, rng = .0016 * p.wisp - .004 * sea + .0004 * p.n2, np.random.default_rng(seed)
    for k in range(craters):
        x, y, q = rng.random() * p.w, rng.random() * p.h, min(.062, .0085 * rng.random() ** -.60)
        d = np.hypot(p.U - x, p.W - y) / q
        rim, floor = np.exp(-((d - 1) / .16) ** 2), ss(1.02, .78, d)
        H += q * (.13 * rim - .15 * floor)
        c = lerp(c, c * .70, (.6 * floor)[..., None])
        c = lerp(c, CHALK, (.38 * rim)[..., None])
        if k % 13 == 0:
            a = np.arctan2(p.W - y, p.U - x)
            ray = np.clip(np.sin(a * 11 + 2 * np.sin(a * 5 + k)), 0, 1) ** 3 * ss(6.5, 1.1, d) * ss(.9, 1.2, d)
            c = lerp(c, CHALK, (.55 * ray)[..., None])
    c = c * (1 + .05 * p.n1)[..., None]
    return c, .62 + .05 * p.n2.clip(-2, 2), 0. * p.u, H


def enamel(p, seed, many=2.2, way=None):
    """Glass over silver, as deep as her wings: clouds of stars in it, a crack here and there"""
    rng = np.random.default_rng(seed)
    f = np.clip(.5 + .30 * p.wisp + .22 * p.n4, 0, 1)
    c = lerp(NIGHT, DUSK, f[..., None])
    if way is not None:
        c = c + (way * np.clip(.35 + .35 * p.wisp, 0, 1.3))[..., None] * V(.055, .070, .125)
    g = np.zeros((*p.shape, 3), "f4")
    dens = .25 + (way if way is not None else 0) * 1.4
    n = int(many * 1000 * p.w * p.h)
    for _ in range(n):
        i, j = rng.integers(p.shape[0]), rng.integers(p.shape[1])
        d = dens if np.ndim(dens) == 0 else dens[i, j]
        if rng.random() > d:
            continue
        s = .10 * rng.random() ** (-1 / 1.2)
        k = min(1, s)
        c[i, j] = np.maximum(c[i, j], V(.8, .88, 1.) * k)
        if s > .8:
            y0, y1, x0, x1 = max(i - 4, 0), i + 5, max(j - 4, 0), j + 5
            Y, X = np.mgrid[y0:min(y1, p.shape[0]), x0:min(x1, p.shape[1])]
            a = np.clip(1.5 - np.hypot(Y - i, X - j) / min(.7 * s ** .5, 2.4), 0, 1)[..., None]
            c[y0:y1, x0:x1] = c[y0:y1, x0:x1] * (1 - a) + a * V(1., .95, .84)
            g[y0:y1, x0:x1] += a * V(1., .95, .84) * .5
    crack = np.exp(-((p.n3 + .15 * p.n2) / .030) ** 2) * ss(.6, 1.5, p.n4)
    c = lerp(c, NIGHT * .3, (.6 * crack)[..., None])
    return c, .16 + .05 * ss(0, 2, p.n3) + .3 * crack, 0. * p.u, .0006 * p.n4 - .0008 * crack, g


def let_in(M, m, g=None, shine=0.):
    """Gold wire between the glass"""
    c, r, me, H = M[:4]
    c = lerp(c, lerp(GOLD, BRIGHT, .35), m[..., None])
    return (c, lerp(r, .30, m), lerp(me, 1., m), H + .0012 * m) + ((M[4] * (1 - m[..., None]) + shine * m[..., None] * BRIGHT,) if len(M) > 4 else ())


def ticks(pen, x0, x1, n, y0, way, sizes=((1, .018, .0030), (5, .030, .0040), (10, .044, .0055)), first=0):
    """Degrees: a short line for each, longer ones for five and ten"""
    for k in range(n + 1):
        l, t = next((l, t) for e, l, t in reversed(sizes) if (k + first) % e == 0)
        x = x0 + (x1 - x0) * k / n
        pen.line([(x, y0), (x, y0 + way * l)], t)


# ------------------------------------------------------------------------------------------------ the pieces
NAMES = "ODRIN", "MAVE", "TESSEL", "BRANNOCH", "YUNE", "COLM", "ILSE", "HARROW", "SEREN", "WIDO", "KESTREL", "ANSGAR", "LIOBA", "TAMSIN", "OSRIC", "NELL", "PETRA", "RUFUS"
SIGNS = "horse", "pegasus", "fox", "leopard", "turtle", "croc", "scorpion", "dragon"


def paint_rings(S):
    p = S.at("ring")
    n, lo, hi = p.pen(), .235 * p.h, .765 * p.h
    mid0, mid1 = .395 * p.h, .605 * p.h                                                       # between them the silver ring of degrees lies on it
    for y, t in ((lo + .006, .0032), (hi - .006, .0032), (mid0 - .006, .0024), (mid1 + .006, .0024)):
        n.line([(0, y), (p.w, y)], t)
    rng = np.random.default_rng(3)
    for k in range(16):
        x = (k + .5) / 16 * p.w
        n.beast(S.B, SIGNS[k % 8], (x, (lo + mid0) / 2), .062, 1)
        n.say(str(k % 12 * 30), (x - .030, (hi + mid1) / 2 + .013), .026, .0042)
        for f in np.linspace(.18, .82, 9):
            n.ring((x - p.w / 32 + f * p.w / 16, (hi + mid1) / 2), .0022) if abs(f - .5) > .22 else None
    where = [((k / 16 % 1) * p.w, y) for k in range(17) for y in ((lo + mid0) / 2, (hi + mid1) / 2)]
    S.put(p, *riveted(p, gold(p, n.see(p.shape), (.135, .222, .778, .865)), where, .0135))
    for name, step in (("degrees", 1), ("hoop2", 1)):
        p = S.at(name)
        n = p.pen()
        ticks(n, 0, p.w, 180, .28 * p.h, 1, ((1, .16 * p.h, .0030), (5, .24 * p.h, .0036), (10, .36 * p.h, .0050)))
        n.line([(0, .74 * p.h), (p.w, .74 * p.h)], .0026)
        e = n.see(p.shape)
        c = lerp(SILVER, TARNISH, (.75 * ss(-.5, 1.6, p.n4 + .5 * p.n3))[..., None])
        w = sum(np.exp(-((p.v - q) * p.h / .006) ** 2) for q in (.24, .78)) * ss(-1, .8, p.n2)
        c = lerp(lerp(c, SILVER * 1.15, (.5 * w)[..., None]), DIRT * .7, (.92 * e)[..., None])
        S.put(p, c, .36 + .10 * ss(-.5, 1.6, p.n4) + .3 * e, 1 - .8 * e, .0006 * p.n3 - .002 * e - .0004 * p.scr)
    p = S.at("hoop")                                                                          # the sun's way: a wave of rays and the signs
    n = p.pen()
    for y in (.27, .73):
        n.line([(0, y * p.h), (p.w, y * p.h)], .0026)
    for k in range(48):
        x = (k + .5) / 48 * p.w
        n.star((x, .5 * p.h), .026, 8, .30) if k % 3 == 0 else n.ring((x, .5 * p.h), .0075, .0026)
        for a in (-1, 1):
            n.line([(x - .040, .5 * p.h + a * .030), (x, .5 * p.h + a * .036), (x + .040, .5 * p.h + a * .030)], .0024)
    S.put(p, *gold(p, n.see(p.shape), (.12, .23, .77, .88)))
    p = S.at("cord")                                                                          # a rope of gold wire
    a = (p.U / .045 + p.v * 1.6) % 1
    strand = np.sin(np.pi * a) ** .7
    c, r, m, H = gold(p)
    S.put(p, lerp(c, DIRT, (.85 * ss(.45, .05, strand))[..., None]) * (.75 + .35 * strand)[..., None], r + .15 * ss(.4, .1, strand), 1., H + .006 * strand)


def paint_moon(S):
    p = S.at("moon")
    c, r, m, H = stone(p, 46, 3)
    S.put(p, c, r, m, H, c * V(.65, .82, 1.) * .070)
    p = S.at("moon_back")                                                                     # and on her other side: who measured her, before she was gone
    c, r, m, H = stone(p, 40, 8, .97)
    n, rng = p.pen(), np.random.default_rng(12)
    x, row = 1.02, 0
    for k, w in enumerate(NAMES):
        high = rng.uniform(.024, .034)
        if x > 2.35:
            x, row = 1.05 + .06 * row, row + 1
        y = .125 + .048 * row + rng.normal(0, .004)
        x = n.say(w, (x, y), high, rng.uniform(.0022, .0036), rng, rng.normal(.05, .10)) + rng.uniform(.03, .07)
    for k in range(29):                                                                       # the nights they counted; one is missing
        a = 2.44 + (k // 5) * .060 + (k % 5) * .0085
        n.line([(a, .15), (a + .003, .178)], .0024) if k % 5 != 4 else n.line([(a - .040, .172), (a, .154)], .0024)
    e = n.see(p.shape)
    S.put(p, lerp(c, SEA * .30, (.80 * e)[..., None]), r, m, H - .0020 * e, c * V(.65, .82, 1.) * .070 * (1 - e)[..., None])
    p = S.at("wane")
    c, r, m, H = stone(p, 34, 21, 1.03)
    S.put(p, c, r, m, H, c * V(.65, .82, 1.) * .070)
    p = S.at("rim_stone")
    S.put(p, STONE * .92 * (1 + .10 * p.n3)[..., None], .55, 0., .0006 * p.n3, STONE * V(.65, .82, 1.) * .05)
    p = S.at("pointer")                                                                       # she points, in the same stone as the moon, on a silver back
    c = lerp(SILVER, TARNISH, (.6 * ss(-.6, 1.6, p.n4 + .4 * p.n3))[..., None])
    n = p.pen()
    n.line([(.05, .5 * p.h), (p.w - .05, .5 * p.h)], .0030)
    for f in np.linspace(.30, .92, 16):
        n.line([(f * p.w, .38 * p.h), (f * p.w, .62 * p.h)], .0024)
    e = n.see(p.shape)
    S.put(p, lerp(c, DIRT * .7, (.9 * e)[..., None]), .34 + .3 * e, 1 - .8 * e, .0005 * p.n3 - .002 * e - .0004 * p.scr)


def paint_breast(S):
    p = S.at("breast0")
    o = p.w / 2, p.h / 2
    d = p.U - o[0]
    y = p.W - o[1]
    path = .14 * np.sin(d * 1.4)
    way = np.exp(-((y - path) / (.23 * np.clip(1.15 - np.abs(d) / 2.45, .1, 1))) ** 2)
    M = enamel(p, 5, 5., way)
    n = p.pen()
    for q, t in ((.30, .0085), (.33, .004), (.56, .006), (.84, .006), (1.18, .006), (1.58, .0055), (2.0, .005)):      # her circles, round the pearl in the middle
        n.ring(o, q, t)
    for k in range(72):
        a = k / 72 * TAU
        q = .33 + (.038 if k % 6 else .070)
        n.line([(o[0] + .33 * np.cos(a), o[1] + .33 * np.sin(a)), (o[0] + q * np.cos(a), o[1] + q * np.sin(a))], .0042)
    for q, a, r in ((.56, 208, .038), (.56, 20, .025), (.84, 160, .052), (.84, -14, .034), (1.18, 172, .032), (1.18, 9, .044), (1.58, 184, .024), (1.58, -5, .030)):
        n.ring((o[0] + q * np.cos(np.radians(a)), o[1] + q * np.sin(np.radians(a))), r)
    for x, yy, r in ((-.80, .27, .088), (.62, -.40, .098), (-.47, -.42, .062), (.47, .44, .068), (-1.35, -.03, .040), (1.38, .07, .036), (-1.12, -.22, .042), (1.12, .26, .042)):
        n.star((o[0] + x, o[1] + yy), r)
    M = let_in(M, n.see(p.shape), shine=.10)
    S.put(p, *M)
    for name, seed in (("breast1", 1), ("breast2", 2)):
        p = S.at(name)
        n = p.pen()
        o = p.w / 2, p.h / 2
        for k in range(1, 9):
            n.ring((o[0], o[1] + p.h * 2.2), p.h * (1.82 + .115 * k), .0034 if k % 3 else .0060)
        for k in range(-14, 15):
            a = k * .062
            q = lambda t: (o[0] + np.sin(a) * p.h * t, o[1] + p.h * 2.2 - np.cos(a) * p.h * t)
            n.line([q(2.28), q(2.40)], .0036 if k % 2 else .006)
        n.star((o[0], o[1] - p.h * .02), p.h * .16)
        for s in (-1, 1):
            n.star((o[0] + s * p.w * .16, o[1] + p.h * .03), p.h * .10)
            n.star((o[0] + s * p.w * .28, o[1] + p.h * .08), p.h * .065)
        S.put(p, *riveted(p, gold(p, n.see(p.shape), (.03, .97), .5), [(o[0] + s * p.w * f, o[1]) for s in (-1, 1) for f in (.09, .22, .34)], .014))


def paint_wrist(S):
    p = S.at("arc")
    n = p.pen()
    deg = lambda k: (k + 29) / 58 * p.w
    for y, t in ((.16, .003), (.40, .003), (.80, .0045)):
        n.line([(0, y * p.h), (p.w, y * p.h)], t)
    for k in range(-28, 29):
        l = .30 if k % 10 == 0 else .22 if k % 5 == 0 else .14
        n.line([(deg(k), .80 * p.h), (deg(k), (.80 - l) * p.h)], .0022 if k % 5 else .0034)
    for k in (-20, -10, 0, 10, 20):
        n.say(str(k % 360), (deg(k) - .022, .355 * p.h), .034, .0040)
    S.put(p, *riveted(p, gold(p, n.see(p.shape), (.02, .98), .6), [(deg(k), .90 * p.h) for k in (-25, -15, -5, 5, 15, 25)], .011))
    p = S.at("arc_back")
    S.put(p, *gold(p, None, (), 1.3))
    p = S.at("sky")                                                                           # the chart in it: hours down, height across, a comet, and the fox among her stars
    y = p.v - (.35 + .35 * p.u)
    M = enamel(p, 31, 14., np.exp(-(y / .13) ** 2))
    n = p.pen()
    for f in (.10, .25, .45, .70, .94):
        n.line([(0, f * p.h), (p.w, f * p.h)], .0030)
    for k in range(1, 6):
        n.line([(k / 6 * p.w, .10 * p.h), (k / 6 * p.w, .94 * p.h)], .0022)
    B = S.B
    q = B["scorpion.star"]
    P = np.c_[.5 * p.w + q[:, 0] * .40, .66 * p.h - q[:, 1] * .40]
    for a, b in B["scorpion.line"]:
        n.line([P[a], P[b]], .0030)
    for i, a in enumerate(P):
        n.star(a, .014 if i % 3 else .021, 8)
    n.star((.24 * p.w, .20 * p.h), .030)
    for k in range(5):
        n.line([(.24 * p.w, .20 * p.h), ((.52 + .05 * k) * p.w, (.13 + .025 * k) * p.h)], .0020)
    S.put(p, *let_in(M, n.see(p.shape), shine=.08))


def paint_seat(S):
    p = S.at("pad")                                                                           # u across her neck, v along it? the grid runs z first: U = along her, W = across
    grain = ss(-.2, 1.2, np.abs(p.n2))
    c = lerp(V(.0060, .0100, .0270), V(.0150, .0240, .0560), ss(-1.2, 1.6, p.n4 + .4 * p.n3)[..., None]) * (.80 + .30 * grain)[..., None]
    rub = ss(.33, .0, np.abs(p.v - .5)) * ss(.15, .45, p.u) * ss(1., .7, p.u)
    c = lerp(c, V(.040, .036, .040), (.45 * rub * ss(-.8, 1.2, p.n3))[..., None])                 # where they kneel it has gone grey
    n, q = p.pen(), p.pen()
    B = S.B["dragon.star"]
    P = np.c_[.55 * p.w + B[:, 1] * 1.02, .5 * p.h + B[:, 0] * 1.02]                               # the dragon again, sewn in silver thread, and here too the last star is missing
    for a, b in S.B["dragon.line"]:
        if 4 not in (a, b):
            for f in np.arange(.06, .94, .045 / max(np.linalg.norm(P[a] - P[b]), .06)):
                n.line([lerp(P[a], P[b], f), lerp(P[a], P[b], min(.97, f + .026 / max(np.linalg.norm(P[a] - P[b]), .06)))], .0060)
    for i, a in enumerate(P):
        n.star(a, .028, 8) if i != 4 else n.ring(a, .026, .0045)
    for f in (.055, .945):
        for t in np.arange(.02, p.w, .034):
            q.line([(t, f * p.h), (t + .021, f * p.h)], .0055)
    t = np.maximum(n.see(p.shape), q.see(p.shape))
    c = lerp(c, SILVER * .72, (.92 * t)[..., None])
    S.put(p, c, .66 - .14 * rub + .1 * t, .35 * t, .0011 * p.n2 + .0008 * p.n3 + .0030 * t)
    p = S.at("strap")
    c = lerp(V(.0060, .0095, .0240), V(.0170, .0230, .0480), ss(-1., 1.6, p.n4 + .4 * p.n3)[..., None])
    n = p.pen()
    for f in (.30, .70):
        for t in np.arange(.01, p.w, .030):
            n.line([(t, f * p.h), (t + .018, f * p.h)], .0045)
    t = n.see(p.shape)
    S.put(p, lerp(c, SILVER * .65, (.9 * t)[..., None]), .66, .3 * t, .0010 * p.n2 + .0025 * t)
    p = S.at("frame")                                                                         # an instrument maker's band: degrees, a rail, a vine of stars
    n = p.pen()
    for y in (.30, .60):
        n.line([(0, y * p.h), (p.w, y * p.h)], .0030)
    ticks(n, .02, p.w - .02, 120, .30 * p.h, 1, ((1, .012, .0024), (5, .020, .0030), (10, .030, .0040)))
    for k in range(26):
        x = (k + .5) / 26 * p.w
        n.star((x, .515 * p.h), .0105 if k % 2 else .0165, 8)
    S.put(p, *riveted(p, gold(p, n.see(p.shape), (.10, .20, .68, .76)), [(f * p.w, .45 * p.h) for f in (.035, .24, .47, .66)], .0125))


def paint_small(S):
    for name, edges in (("arm", ()), ("claw", ()), ("boss", (.30, .62)), ("bud", (.35, .60)), ("cuff", (.17, .80)), ("rim", (.5,)), ("star", ())):
        p = S.at(name)
        c, r, m, H = gold(p, None, edges, .8 if name != "star" else .45)
        if name == "star":
            c, r = lerp(c, BRIGHT, (.40 + .35 * ss(.75, 0, p.v))[..., None]), r - .06
        if name == "cuff":
            a = np.abs(np.sin(p.U / .028 * np.pi)) * ss(.24, .30, p.v) * ss(.76, .70, p.v)
            c, H = lerp(c, DIRT, (.55 * (1 - a) * ss(.24, .30, p.v) * ss(.76, .70, p.v))[..., None]), H + .003 * a
        S.put(p, c, r, m, H)
    p = S.at("ray")                                                                           # the comet's trail: silver drawn out over her tail spines, burnt blue where the star came down
    c = lerp(SILVER * .85, TARNISH, (.75 * ss(-.7, 1.4, p.n4 + .4 * p.n3))[..., None])
    c = lerp(c, V(.035, .060, .170), (.85 * ss(.70, .10, p.u + .08 * p.n3))[..., None])
    groove = np.abs(np.sin(p.v * TAU * 3)) ** .5
    c = lerp(c, DIRT * .8, (.7 * ss(.45, .05, groove))[..., None])
    S.put(p, c, .44 + .2 * ss(.45, .05, groove) + .05 * p.n3, .9, .0020 * groove - .0004 * p.scr + .0005 * p.n3, (ss(.78, 1., p.u) * .16)[..., None] * V(.65, .82, 1.))
    # the wanderers
    for name in ("world", "red", "sun", "pale"):
        p = S.at(name)
        lat = np.abs(p.v - .5) * 2
        if name == "world":
            land = ss(.05, .35, p.wisp * .8 + p.n4 * .5)
            c = lerp(V(.008, .055, .070), V(.060, .115, .045), land[..., None])
            c = lerp(c, V(.5, .55, .55), (.8 * ss(.72, .9, lat + .06 * p.n3) + .55 * ss(.7, 1.5, p.n3 * .7 + p.n2 * .4))[..., None].clip(0, 1))
            M = c, .22 + .35 * land, 0. * p.u, .003 * land + .0004 * p.n2
            n = p.pen()
            for f in (.0, .25, .5, .75, 1.):
                n.line([(f * p.w, 0), (f * p.w, p.h)], .0050)
            n.line([(0, .5 * p.h), (p.w, .5 * p.h)], .0065)
            S.put(p, *let_in(M, n.see(p.shape)))
        elif name == "red":
            c = lerp(V(.230, .062, .026), V(.085, .028, .018), ss(-.3, 1.2, p.n4 + .4 * p.wisp)[..., None])
            c = lerp(c, V(.62, .56, .50), ss(.86, .94, lat + .05 * p.n3)[..., None])
            S.put(p, c, .50 + .05 * p.n2, 0., .0014 * p.wisp + .0004 * p.n2)
        elif name == "sun":
            f = np.clip(.5 + .35 * p.wisp, 0, 1)
            c = lerp(V(.42, .13, .015), V(.95, .56, .14), f[..., None])
            S.put(p, c, .18, 0., .0006 * p.n3, c * .42)
        else:
            c, r, m, H = stone(p, 60, 33, 1.05)
            S.put(p, c, r - .15, m, H, c * V(.65, .82, 1.) * .10)
    p = S.at("sky_iron")                                                                      # iron from the sky: cut open and etched it shows bands that no smith can make
    age = ss(.0, 1.1, p.n4 + .3 * p.n3)
    b = np.zeros(p.shape, "f4")
    for k, a in enumerate((12, 74, 131)):
        q = p.U * np.cos(np.radians(a)) + p.W * np.sin(np.radians(a))
        w = np.sin(q * 190 + 2.4 * np.sin(q * 41 + k) + .5 * p.n3)
        b = np.maximum(b, ss(.55, .80, w) * (.55 + .45 * np.sin(q * 23 + 2 * k)) * ss(-.4, .5, np.sin(p.U * (9 + k) + 3 * k) + np.sin(p.W * 11 + k) + .5 * p.n4))
    c = lerp(lerp(V(.075, .072, .070), V(.30, .29, .27), b[..., None]), V(.020, .016, .014), (.75 * age)[..., None])
    glowing = ss(.965, .995, np.abs(np.sin(p.n4 * 2.2))) * ss(.3, 1., p.n3)
    S.put(p, c, .34 + .35 * age, 1 - .5 * age, .0009 * b - .0030 * age + .0012 * p.n2 * age, (glowing * .5)[..., None] * V(.45, .70, 1.))


def main(beasts, out):
    S = Sheet(np.load(beasts))
    [f(S) for f in (paint_rings, paint_moon, paint_breast, paint_wrist, paint_seat, paint_small)]
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    save = lambda a, n, k=PX: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).resize((k, k), Image.BOX).save(out / n, optimize=True)
    deep = blur(S.H, 5) - S.H
    o = np.clip(1 - 90 * np.maximum(deep, 0), .35, 1) * np.clip(1 - 45 * np.maximum(blur(S.H, 14) - S.H, 0), .5, 1)
    save(srgb(S.c), "night_albedo.png")
    gy, gx = (np.roll(S.H, -1, 0) - np.roll(S.H, 1, 0)) * .5 * ATLAS["density"], (np.roll(S.H, -1, 1) - np.roll(S.H, 1, 1)) * .5 * ATLAS["density"]
    n = np.stack([-gx, gy, np.ones_like(gx)], -1)
    save(n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5, "night_normal.png")
    save(np.stack([o, S.r, S.m], -1), "night_orm.png", PX // 2)
    save(srgb(S.g), "night_glow.png", PX // 2)
    print("PAINTED", f"{ATLAS['used'] * 100:.0f} % of the picture used", {f.name: round(f.stat().st_size / 1e6, 2) for f in sorted(out.glob("night_*.png"))}, flush=True)


if __name__ == "__main__":
    main(*sys.argv[1:3])
