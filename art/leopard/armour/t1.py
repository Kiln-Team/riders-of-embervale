# SPDX-License-Identifier: MIT
"""Patched Hide (t1) on the leopard. The beast that hunted her leapt on her back, the way one kills a deer, and never got off again: its forelegs still hold her, the paws tied together over her breast, its hind legs hang down
hers, its upper jaw sits on her brow, its tusks stand beside her cheeks. When she arches, the hair on its back stands on end: the roots sit on the hide, the tips go with what lies further ahead, so they rise as her back bends."""
import math

import numpy as np

from .beast import DARK, LONG, MID, PALE, SOFT, Beast, Patch, Way, cross, hairy, horn, wound  # noqa: F401
from .cover import Cover
from .shapes import X, Y, Z, Hide, curve, lerp, spline, ss, unit

HALF = curve([-1.36, -1.20, -1.00, -.75, -.50, -.25], [15, 32, 49, 53, 47, 38])               # the hide on her croup, degrees to either side
AHEAD = curve([-1.35, -1.1, -.8, -.5, -.25], [.22, .32, .32, .24, .16])                                 # how far ahead the hackles take their turn
rag = lambda s, x: 4.5 * np.sin(9.1 * x + s) + 3.0 * np.sin(23.7 * x + 2.3 * s) + 1.6 * np.sin(51 * x + s)


def sheet(S, hs, half, d, skin, na=25, seed=1.):
    """A hide over the surface S: u along hs, v from her right to her left."""
    e = np.linspace(-1, 1, na)
    H = np.repeat(hs[:, None], na, 1)
    A = np.where(e[None] < 0, (half(hs) + rag(seed, hs))[:, None], (half(hs) + rag(seed + 2.6, hs))[:, None]) * e[None]
    P = S.at(H, A, d)
    W = np.array([[skin.w(q) for q in row] for row in P])
    return Hide(P, W, S.mid(hs)), H, A


def croup(b, B, skin, r):
    hs = np.linspace(-.250, -1.335, 30)
    hide, _, _ = sheet(B.trunk, hs, HALF, .012, skin)
    hide.lay(b, "hide", 22, 16, 0., tag="croup", least=(6, 6))
    bare = [Patch(hide, (.40, .815), (.150, .125), 1, "brand", 8), Patch(hide, (.30, .20), (.105, .095), 5, "quiltpatch", 20), Patch(hide, (.66, .23), (.110, .095), 2, "dark", -12)]
    for p in bare:
        p.lay(b, .015)
        p.sewn(b, step=.062)
    hairy(b, hide, 440, r, lambda u, v: lerp(.120, .165, np.abs(v * 2 - 1)), .078, 1, lambda u, v: (v - .5) * 1.5, .20, (DARK, MID), None, (0, .97, .06, .94), bare, seg=1, droop=.10, tag="fur")
    n = 150                                                                                  # its edge: long hair that hangs down over her haunches
    v = np.where(np.arange(n) % 2, r.uniform(.955, 1., n), r.uniform(0, .045, n))
    u = r.uniform(.03, .99, n)
    w = hide.w(u, v)
    b.fur(hide.at(u, v), hide.n(u, v), hide.flow(u, v, .75, np.sign(v - .5) * 1.0, .10), r.uniform(.14, .22, n), .085, MID + LONG, w, droop=.55, seed=31, tag="fringe")
    n = 44                                                                                   # and where it runs out on the tail
    u, v = r.uniform(.93, 1., n), r.uniform(.05, .95, n)
    b.fur(hide.at(u, v), hide.n(u, v), hide.flow(u, v, 1., (v - .5) * 1.2, .12), r.uniform(.13, .20, n), .070, MID + DARK, hide.w(u, v), droop=.3, seed=32, tag="fringe")
    # the hackles
    n = 200
    h = -.275 - 1.04 * (np.arange(n) + r.random(n)) / n
    a = r.normal(0, 5.5, n)
    on = [B.trunk.on(x, y) for x, y in zip(h, a)]
    P, N, T = np.array([q[0] + q[1] * .012 for q in on]), np.array([q[1] for q in on]), np.array([q[2] for q in on])
    L = curve([-1.33, -1.05, -.75, -.45, -.25], [.17, .33, .40, .32, .18])(h) * r.uniform(.78, 1.15, n)
    lo = np.array([skin.w(p) for p in P])
    hi = np.array([skin.w(B.trunk.at(x + AHEAD(x), 0)) for x in h])
    b.fur(P, N, unit(-T + N * .62 + X * (a / 40)[:, None] + r.normal(0, .07, (n, 3))), L, .100, LONG + DARK[:2] + MID[:1], lo, hi, seg=3, droop=.05, seed=33, tag="hackle")
    # the spear that didn't stop it: broken off
    c, nn, t, q = B.trunk.on(-.63, -25)
    W = skin.w(B.trunk.at(-.63 + .10, 0))
    d = unit(-t * .72 + nn * .74 - q * .18)
    b.limb(c + d * np.linspace(-.03, .36, b.R(6, 2) + 1)[:, None], lambda k: .0125 - .002 * k, "wood", W, 7, up=X, tag="spear")
    for e in (.014, -.010):
        horn(b, np.array([c + d * .355 + q * e, c + d * .385 + q * e * 1.2, c + d * (.43 + e) + q * e * .7]), .009, W, "wood", 4, 5, tag="spear")
    if b.lod < 2:
        wound(b, c + d * .27, d, .0125, 3, .032, W, .0045, "cord", "spear", sides=3)
    for e, l, wd in ((.4, .20, .070), (-.5, .15, .055)):
        b.rag(c + d * .27 + q * e * .01, -t * .8 - Y * .5, q, l, wd, ("rag0", "rag1")[e < 0], W, skin.w(c), .5, .02, "rag")


def nape(b, B, skin, r):
    """From the saddle to her head: short and flat where the rider lies, a mane further ahead."""
    hs = np.linspace(1.00, .555, 12)
    low, _, _ = sheet(B.trunk, hs, curve([.58, .75, 1.0], [27, 25, 27]), curve([.555, .60, .75, 1.0], [.012, .021, .020, .010])(hs)[:, None], skin, 13, 4.)
    low.lay(b, "hide", 8, 8, 0., lambda U, V: np.stack([U * .4, .2 + V * .5], -1), tag="nape", least=(2, 4))
    hairy(b, low, 86, r, .085, .070, 1, lambda u, v: (v - .5) * .8, .09, (DARK, MID), None, (0, .97, .04, .96), seg=1, droop=.05, tag="nape fur")
    hs = np.linspace(.62, .03, 18)
    up, _, _ = sheet(B.neck, hs, curve([0, .15, .35, .62], [30, 33, 40, 34]), .010, skin, 17, 7.)
    up.lay(b, "hide", 12, 10, 0., lambda U, V: np.stack([U * .6, .1 + V * .7], -1), tag="nape", least=(4, 5))
    far = lambda u: ss(.55, .25, u)                                                          # 1 near her head
    hairy(b, up, 195, r, lambda u, v: lerp(.085, .135, far(u)), .074, 1, lambda u, v: (v - .5) * 1.4, .16, (DARK, MID), None, (0, .98, .05, .95), seg=1, droop=.1, tag="nape fur")
    n = 64
    v = np.where(np.arange(n) % 2, r.uniform(.94, 1., n), r.uniform(0, .06, n))
    u = r.uniform(.0, .80, n)
    b.fur(up.at(u, v), up.n(u, v), up.flow(u, v, .8, np.sign(v - .5) * 1.0, .10), r.uniform(.11, .17, n), .075, MID + LONG, up.w(u, v), droop=.5, seed=41, tag="nape fur")
    n = 90
    u, v = r.uniform(.02, .60, n), .5 + r.normal(0, .07, n)
    N = up.n(u, v)
    b.fur(up.at(u, v), N, unit(up.flow(u, v, 1., (v - .5) * 1.5, .50) + r.normal(0, .06, (n, 3))), lerp(.10, .185, far(u)) * r.uniform(.8, 1.15, n), .070, LONG + DARK[:2], up.w(u, v), seg=3, droop=.10, seed=42, tag="mane")


def leg(b, S, skin, way, r_, seed, r, tag, bib=None, turn=1):
    """One of the beast's legs, a flat sleeve of hide along a way on her: rows (h, a, d) on the surfaces S. -> its end: place, ahead, outwards, shares."""
    P = spline(np.array([s.at(h, a, d) for s, h, a, d in way]), 16)
    N = spline(np.array([s.on(h, a)[1] for s, h, a, d in way]), 16)
    t = np.linspace(0, 1, len(P))
    T = unit(np.gradient(P, axis=0))
    N = unit(N - T * (N * T).sum(1, keepdims=True))
    Q = np.cross(T, N)
    W = np.array([skin.w(p - n * .03) for p, n in zip(P, N)])
    if bib is not None:
        k = ss(.55, 1., t)[:, None] * bib
        W = W * (1 - k) + b.w("fur_bib") * k
    g = np.linspace(0, 2 * math.pi, 17)
    R = r_(t)[:, None, None]
    ring = P[:, None] + (np.cos(g)[None, :, None] * Q[:, None] * 1.22 + np.sin(g)[None, :, None] * N[:, None] * .80) * R
    hide = Hide(ring, np.repeat(W[:, None], 17, 1), P)
    hide.lay(b, "hide", 11, 10, 0., lambda U, V: np.stack([.1 + V * .36, .05 + U * .85], -1), tag=tag, least=(3, 4))      # the painted hair runs down the leg
    top = lambda u, v: ss(-.45, .0, np.sin(v * 2 * math.pi))
    hairy(b, hide, 135, r, lambda u, v: lerp(.135, .085, u), .054, 1, 0., .17, (DARK + LONG[:1], MID + LONG), top, (0, .97, 0, 1), seg=1, droop=.06, tag=tag, tone=lambda u, v: .30 + .5 * ss(.6, 1., u))
    n = 20                                                                                   # feathers down its lower edge
    u = r.uniform(.05, .85, n)
    v = np.full(n, 0. if turn > 0 else .5) + r.uniform(-.04, .04, n)
    b.fur(hide.at(u, v % 1), hide.n(u, v % 1), unit(T[np.minimum((u * 15).astype(int), 15)] * .7 - Y * .6 + N[np.minimum((u * 15).astype(int), 15)] * .15), r.uniform(.08, .13, n), .060, MID, hide.w(u, v % 1), droop=.4, seed=seed, tag=tag)
    return P[-1], T[-1], N[-1], W[-1], Q[-1]


def paw(b, o, f, n, W, size, r, tag, seed):
    """A paw as broad as a hand: four toes and the claws it still has out."""
    f = unit(f)
    n = unit(n - f * (n @ f))
    q = np.cross(f, n)
    for i, x in enumerate((-1.5, -.5, .5, 1.5)):
        c = o + q * x * .030 * size
        d = unit(f + q * x * .12)
        l = (.050, .066, .066, .050)[i] * size
        P = np.array([c - f * .050 * size - n * .008 * size, c - f * .030 * size, c + d * l * .40 + n * .012 * size, c + d * l, c + d * (l + .020 * size) - n * .012 * size])
        b.limb(P if b.lod < 2 else P[1::2] if b.lod < 3 else P[[1, 3]], (lambda k: size * np.interp(k, [0, .25, .5, .75, 1], [.010, .025, .026, .021, .007])) if b.lod < 2 else lambda k: size * lerp(.024, .018, k), "hide", W, 6, up=n, tag=tag, uv=lambda a, g: np.stack([.1 + .2 * i + g * .18, .3 + a * .16], -1))
        e = c + d * (l + .004 * size)
        horn(b, np.array([e + n * .008 * size, e + d * .034 * size + n * .014 * size, e + d * .062 * size - n * .006 * size, e + d * .070 * size - n * .036 * size]), .0135 * size, W, "fang", 4, 5, tag=tag)
    m = 34                                                                                   # light on its toes, dark between them
    x, y = r.integers(-2, 2, m) + .5 + r.uniform(-.30, .30, m), r.uniform(-.95, .60, m)
    b.fur(o + q * (x * .028 * size)[:, None] + f * (y * .055 * size)[:, None] + n * .033 * size, np.repeat(n[None], m, 0), unit(f * .9 + n * .10 + q * (x * .12)[:, None]), r.uniform(.042, .062, m) * size, .048 * size, MID + DARK[2:], W, seg=1, droop=.22, seed=seed, tag=tag)


def ways(B, s):
    """Where its legs lie on her, (surface, h, a, d): over her shoulder to the breast, over her haunch to the thigh. s: 1 her left, -1 her right, that one on top."""
    up = s < 0
    fore = [(B.trunk, .60, s * 43, .020), (B.trunk, .80, s * 57, .026), (B.trunk, .96, s * 82, .036), (B.neck, .22, s * 112, .038), (B.neck, .335, s * 146, .040 + .026 * up), (B.neck, .39, s * 172, .046 + .052 * up), (B.neck, .39, s * 187, .048 + .056 * up)]
    hind = [(B.trunk, -.84, s * 47, .010), (B.trunk, -.96, s * 64, .030), (B.trunk, -1.045, s * 84, .040), (B.trunk, -1.045, s * 103, .046), (B.trunk, -.985, s * 117, .050)]
    return fore, hind


FORE, HIND = (lambda t: np.interp(t, [0, .14, .40, .78, 1], [.074, .096, .070, .048, .052])), (lambda t: np.interp(t, [0, .25, .55, .82, 1], [.070, .094, .068, .046, .052]))


def legs(b, B, skin, r):
    ends = []
    for s in (1, -1):
        fore, hind = ways(B, s)
        o, f, n, W, q = leg(b, None, skin, fore, FORE, 50 + s, r, "foreleg", .45)
        paw(b, o + f * .030, unit(f - Y * .16), n, W, 1.55, r, "paw", 60 + s)
        ends.append((o, f, n, W))
        o, f, n, W, q = leg(b, None, skin, hind, HIND, 55 + s, r, "hindleg", turn=-1)
        paw(b, o + f * .025, unit(f - Y * .35 + n * .15), n, W, 1.55, r, "paw", 65 + s)
    (o1, f1, n1, W1), (o2, f2, n2, W2) = ends
    c = (o1 - f1 * .045 + o2 - f2 * .045) / 2                                                # where the wrists cross: tied there, round both
    W = (W1 + W2) / 2
    n = unit(n1 + n2)
    x = unit(X - n * n[0])
    q = np.cross(n, x)
    g = np.linspace(0, 2 * math.pi * 3.5, 40)
    b.rope(c + n * (np.cos(g) * .082)[:, None] + q * (np.sin(g) * .092)[:, None] + x * ((g / g[-1] - .5) * .075)[:, None], .0105, W, "rope", 4, tag="lash", least=14)
    k = c + n * .100
    for s in (1, -1):                                                                        # the ends of the rope
        b.rope(spline(np.array([k, k + X * s * .035 + n * .012 - Y * .020, k + X * s * .060 - Y * .055 + n * .004]), 8), .008, W, "rope", 5, tag="lash")
    toy(b, k, W)


def toy(b, k, W):
    """What they hung on it for her: a mouse of red wood, as long as a finger, on a string. It has been bitten."""
    e = k + X * -.030 - Y * .020 + Z * .016
    b.rope(np.linspace(k, e, 4), .0026, W, "cord", 4, tag="toy")
    f = unit(np.array([.15, -1, .10]))
    b.limb(e + f * np.linspace(0, .092, b.R(9, 3) + 1)[:, None], lambda t: .027 * np.interp(t, [0, .10, .35, .65, .88, 1], [.25, .70, 1., .80, .38, .10]), "toy", W, 10, up=Z, tag="toy")
    if b.lod < 2:
        for s in (1, -1):
            c = e + f * .063 + X * s * .019 + Z * .012
            b.limb(np.array([c - Z * .002 + X * s * 0, c + Z * .004 + X * s * .003]), lambda t: 0 * t + .013, "toy", W, 8, up=f, tag="toy")
        b.rope(spline(np.array([e, e - f * .022 + X * .026, e + X * .044 + f * .02, e + X * .038 + f * .070]), 8), .0028, W, "cord", 4, tag="toy")


def tail(b, B, skin, r):
    """Its own short tail lies on the root of hers; then only fur, and three cords with the teeth its own lower jaw no longer needs."""
    n = 80
    h = r.uniform(.0, .50, n)
    a = r.uniform(-62, 62, n) * lerp(1, .55, h / .5)
    on = [B.tail.on(x, y) for x, y in zip(h, a)]
    P, N, T = (np.array([q[i] for q in on]) for i in range(3))
    b.fur(P - N * .003, N, unit(T + N * .22 + r.normal(0, .07, (n, 3))), lerp(.17, .24, h / .5) * r.uniform(.8, 1.1, n), .070, DARK + LONG + MID[:1], np.array([skin.w(p) for p in P]), droop=.12, seed=71, tag="stump")
    for j, h in enumerate((.93, 1.33, 1.75)):
        m = (11, 10, 9)[j] if b.lod < 2 else 5
        g = np.linspace(0, 360, b.R(14, 6) + 1)
        for dh, rr in ((0, .0085), (.022, .0085)) if b.lod < 3 else ((0, .012),):
            P = B.tail.at(h + dh, g, .014)
            b.rope(P, rr, np.array([skin.w(p) for p in P]), "rope", 4, tag="cuff", least=6, close=True)
        for i in range(m):
            x = 360 * i / m + 13 * j
            l = (.105, .080, .120, .070, .095)[i % 5] * (1 - .12 * j)
            c, n, a, _ = B.tail.on(h + .020, x)
            horn(b, np.array([c + n * .014, c + a * l * .5 + n * (.014 + l * .30), c + a * l + n * (.014 + l * .34)]), .0150, skin.w(B.tail.at(h, x)), "fang" if b.lod else "tooth", 4, 5, tag="teeth on the tail")


def hood(b, B, skin, r):
    """Its upper jaw on her brow like a cap pulled down: it ends above her eyes; the great fangs run down behind them."""
    way = Way((0, 1.888, 1.435), (0, -.33, 1), 0)
    at = lambda *q: [B.head.at(h, a, d) for h, a, d in q]
    beast = Beast("head", way, (.52, .32, .88), .50)
    back = b.w({"neck_004": .7, "head": .3})
    beast.head(b, r, at((.325, 12, -.004), (.345, 27, .026), (.375, 46, .040), (.385, 68, .036), (.372, 90, .020)), .0185, ((.02, 46, .15, .22, DARK + LONG, back), (.10, 34, .11, .35, MID, back)), .150, .095)


def tusks(b, B, skin):
    """Its tusks stand beside her cheeks: on the left the whole one with a notch for every time it came, on the right the one that broke. A cord round her throat holds them."""
    W = b.w({"head": .75, "neck_004": .25})
    left = np.array([(.150, 1.400, 1.53), (.238, 1.385, 1.60), (.312, 1.450, 1.64), (.338, 1.580, 1.63), (.326, 1.715, 1.575)])
    horn(b, left, .032, W, "tusk", 16, 12, .72, tag="tusk")
    k = left * [-1, 1, 1]
    P = spline(k, 20)[:14]
    horn(b, P, .032, W, "stump", 11, 12, .45, .50, tag="tusk")
    for s in (1, -1):
        c = spline(left * [s, 1, 1], 20)
        if b.lod < 3:
            wound(b, c[3], c[4] - c[2], .035, 2.6, .038, W, .0078, "rope", "lash")
    a = np.linspace(118, 242, b.R(18, 5) + 1)
    P = B.neck.at(.60 + .0 * a, a, .012)
    b.rope(P, .010, np.array([skin.w(p) for p in P]), "rope", 4, tag="lash", least=5)


COVER = []                                                                                 # presses her own fur down


def build(b, B, skin):
    r = np.random.default_rng(3)
    croup(b, B, skin, r), nape(b, B, skin, r), legs(b, B, skin, r), tail(b, B, skin, r), hood(b, B, skin, r), tusks(b, B, skin)
    COVER[:] = [Cover(b, skin, ("croup", "nape", "foreleg", "hindleg", "paw", "skull", "jaw", "patch", "toy"), ("cuff", "lash"), ("croup", "nape"), .04)]


def trims(name, a, F):
    return COVER[0].trims(name, a, F)
