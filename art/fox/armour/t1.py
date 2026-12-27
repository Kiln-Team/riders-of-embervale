# SPDX-License-Identifier: MIT
"""Patched Hide (t1) on the fox. The beast swallowed it whole. It bit its way out at the back, and it has worn the beast ever since, back to front: out of the hole behind looks the fox, over its rump gapes the head, and the
brush is the tongue. The beast's hind legs hang down its breast, the forelegs down its haunches, the short tail has flopped over on its neck. The jaws ride on the root of the tail: when it lifts the brush the mouth lifts with it."""
import math

import numpy as np

from .beast import DARK, LONG, MID, PALE, SOFT, Beast, Patch, Way, bone, cross, hairy, horn, wound  # noqa: F401
from .shapes import X, Y, Z, Hide, curve, lerp, spline, ss, unit
from .t1_sheet import HEN_HIGH, HEN_LOW, HEN_UP

rag = lambda s, x: 4.5 * np.sin(9.1 * x + s) + 3.0 * np.sin(23.7 * x + 2.3 * s) + 1.6 * np.sin(51 * x + s)

# ---------------------------------------------------------------------------------------- the hole it came out of
FRONT = curve([0, 30, 60, 90, 120, 150, 180], [.585, .585, .60, .640, .700, .735, .745])     # how far ahead the hole's rim is, round the fox (metres along B.front), and how far back the hide reaches
BACK = curve([0, 30, 60, 90, 120, 150, 180], [.17, .165, .150, .170, .290, .400, .440])
BITES = ((-168, 21, .075), (-118, 17, .060), (-72, 14, .040), (74, 15, .045), (112, 19, .070), (152, 16, .055))      # where it bit, degrees: middle, half as wide, how deep


def bitten(a):
    """How much of the rim is gone: one round bite beside the other, a ragged corner between them."""
    q = 0 * a + .012 * np.sin(a * .21) + .008 * np.sin(a * .53 + 1)
    for c, w, d in BITES:
        q = np.maximum(q, d * np.sqrt(np.clip(1 - ((a - c) / w) ** 2, 0, 1)))
    return q


def loose(h, a, v):
    """How far the hide stands off: close under the rider's hands and knees, in slack folds below."""
    s, a = np.sign(a) + (a == 0), np.abs(a)
    side = ss(42, 95, a)
    return .006 + .006 * ss(35, 60, a) + side * (.022 + .026 * (.5 + .5 * np.sin(a * .14 + 1.1 * np.sin(h * 9) + s * .8))) * (1 - .35 * v) + .030 * ss(.55, 1, v) * ss(40, 100, a)


def coat(b, B, skin, r):
    """The hide round its shoulders, with the hole it bit."""
    n, m = 121, 15
    A, v = np.linspace(-180, 180, n), np.linspace(0, 1, m)                                    # v: 0 at the lower rim, 1 at the hole
    AA, V = np.meshgrid(A, v, indexing="ij")
    lo, hi = BACK(np.abs(AA)) + .010 * np.sin(np.radians(AA) * 7) + .006 * np.sin(np.radians(AA) * 17), FRONT(np.abs(AA)) - bitten(AA)
    H = lerp(lo, hi, V)
    P = B.front.at(H, AA, loose(H, AA, V))
    W = np.array([[skin.w(B.front.at(h, a)) for h, a in zip(p, q)] for p, q in zip(H, AA)])
    top = skin.w(B.front.at(.40, 0))                                                          # it hangs from the back, so its lower rim doesn't slide with the shoulder blade as far as the blade goes
    k = (.30 * ss(30, 80, np.abs(AA)) * ss(150, 110, np.abs(AA)) * (1 - V))[..., None]
    C = Hide(P, W * (1 - k) + top * k, B.front.mid(H[:, m // 2]))
    C.lay(b, "hide", 80, 8, 0., lambda U, V_: np.stack([np.abs(U * 2 - 1) * .96 + .02, .04 + V_ * .90], -1), tag="coat", least=(16, 2))
    e = np.linspace(0, 1, b.R(120, 20) + 1)                                                   # the raw edge of the hole, turned out: its inside is bare skin
    q, o = C.at(e, 1. + 0 * e, .002), C.n(e, 1. + 0 * e)
    out = C.flow(e, 1. - 0 * e, 0., 1., 0.)
    b.grid(np.stack([q - o * .012, q + out * .016 + o * .008, q + out * .006 + o * .024, q - out * .026 + o * .010], 1), "palate", np.repeat(C.w(e, 1. + 0 * e), 4, 0), np.stack(np.meshgrid(e * 6 % 1, np.linspace(.35, .65, 4), indexing="ij"), -1), tag="rim", up=np.repeat(o[:, None], 4, 1))
    if b.lod < 2:                                                                             # what they took in again afterwards: crossed stitches where a bite went too deep
        for c, w, d in (BITES[1], BITES[4], BITES[0]):
            for x in np.linspace(-.55, .55, 4 if b.lod == 0 else 2):
                u = ((c + w * x) + 180) / 360
                w_ = np.repeat(C.w(np.array([u]), np.array([.9])), 4, 0)
                cross(b, C.at(u - .006, .80, .012), C.at(u + .006, .965, .020), C.n(u, .9), .0062, w_, .014)
                cross(b, C.at(u + .006, .80, .012), C.at(u - .006, .965, .020), C.n(u, .9), .0062, w_, .018)
    bare = [Patch(C, (.335, .47), (.135, .115), 5, "quiltpatch", 15), Patch(C, (.70, .40), (.120, .100), 2, "dark", -10)]
    for p in bare:
        p.lay(b, .013)
        p.sewn(b, step=.062)
    # its hair runs from its nose to its tail, so on the fox it runs the wrong way: towards the fox's head, and stands up for it
    far = lambda u, v_: ss(.10, .30, np.abs(u * 2 - 1))                                       # 0 on the back where the rider lies, 1 at the sides
    hairy(b, C, 900, r, lambda u, v_: lerp(.075, .150, far(u, v_)), .080, lambda u, v_: np.sign(u - .5) * .75 * far(u, v_), .55, .20, (DARK, MID), None, (0, 1, .03, .93), bare, seg=1, droop=.10, tag="fur")
    n = 150                                                                                  # long hair hangs from the lower rim
    u = (np.arange(n) + r.random(n)) / n
    f, v_ = far(u, u), r.uniform(0, .07, n)
    b.fur(C.at(u, v_), C.n(u, v_), unit(C.flow(u, v_, np.sign(u - .5) * .6, -.7, .10) - Y[None] * .3), lerp(.07, .17, f) * r.uniform(.8, 1.2, n), .080, MID + LONG, C.w(u, v_), droop=.5, seed=31, tag="fringe")
    n = 130                                                                                  # and round the hole a mane that stands on end
    u = (np.arange(n) + r.random(n)) / n
    f, v_ = far(u, u), r.uniform(.84, .97, n)
    b.fur(C.at(u, v_), C.n(u, v_), C.flow(u, v_, 0., .8, .55), lerp(.055, .150, f) * r.uniform(.75, 1.2, n), .085, DARK + LONG, C.w(u, v_), seg=2, droop=.12, seed=32, tag="mane")
    return C


# ---------------------------------------------------------------------------------------- its back on the fox's back
HALF = curve([-1.00, -.90, -.75, -.55, -.37], [50, 56, 58, 54, 44])


def croup(b, B, skin, r):
    hs = np.linspace(-.372, -.980, 22)
    e = np.linspace(-1, 1, 25)
    H = np.repeat(hs[:, None], 25, 1)
    A = np.where(e[None] < 0, (HALF(hs) + rag(1., hs))[:, None], (HALF(hs) + rag(3.6, hs))[:, None]) * e[None]
    P = B.trunk.at(H, A, .010 + .016 * ss(.6, 1, np.abs(e))[None])
    C = Hide(P, np.array([[skin.w(q) for q in row] for row in P]), B.trunk.mid(hs))
    C.lay(b, "hide", 16, 16, 0., tag="croup", least=(4, 6))
    bare = [Patch(C, (.42, .80), (.145, .125), 1, "brand", 8), Patch(C, (.34, .24), (.110, .095), 5, "quiltpatch", 20)]
    for p in bare:
        p.lay(b, .014)
        p.sewn(b, step=.062)
    hairy(b, C, 470, r, lambda u, v: lerp(.100, .150, np.abs(v * 2 - 1)), .078, -.25, lambda u, v: (v - .5) * 1.8, .26, (DARK, MID), None, (0, .97, .05, .95), bare, seg=1, droop=.10, tag="fur")
    n = 120
    v = np.where(np.arange(n) % 2, r.uniform(.955, 1., n), r.uniform(0, .045, n))
    u = r.uniform(.03, .99, n)
    b.fur(C.at(u, v), C.n(u, v), C.flow(u, v, .2, np.sign(v - .5) * 1.0, .10), r.uniform(.12, .20, n), .085, MID + LONG, C.w(u, v), droop=.55, seed=41, tag="fringe")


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
    hairy(b, hide, 230, r, lambda u, v: lerp(.135, .085, u), .054, 1, 0., .17, (DARK + LONG[:1], MID + LONG), top, (0, .97, 0, 1), seg=1, droop=.06, tag=tag, tone=lambda u, v: .30 + .5 * ss(.6, 1., u))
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
    m = 46                                                                                   # and the leg's hair runs on over the wrist, round to its edges
    x, y = r.uniform(-105, 105, m), r.uniform(-2.0, -.55, m)
    k = np.cos(np.radians(x))[:, None] * n * .70 + np.sin(np.radians(x))[:, None] * q * 1.5
    b.fur(o + f * (y * .055 * size)[:, None] + k * .040 * size, unit(k), unit(f * .95 + k * .16), r.uniform(.055, .080, m) * size, .050 * size, DARK + MID, W, seg=1, droop=.18, seed=seed + 7, tag=tag)


REAR = lambda t: np.interp(t, [0, .16, .45, .80, 1], [.070, .104, .074, .046, .050])
FORE = lambda t: np.interp(t, [0, .18, .50, .80, 1], [.070, .096, .068, .045, .050])


def legs(b, B, skin, r):
    """Empty and flat, with the claws still on: its hind legs over the fox's shoulders and down before them, its forelegs down over the haunches."""
    F, T = B.front, B.trunk
    for s in (1, -1):
        w = 5 if s > 0 else 0                                                                 # not quite alike
        o, f, n, W, q = leg(b, None, skin, [(F, .40, s * 56, .030), (F, .475, s * 80, .056), (F, .510, s * (104 + w), .070), (F, .500, s * (125 + w), .078), (F, .470, s * (143 + w), .080)], REAR, 50 + s, r, "hindleg")
        paw(b, o + f * .030, unit(f * .8 - Y * .7), n, W, 1.70, r, "paw", 60 + s)
        o, f, n, W, q = leg(b, None, skin, [(T, -.56, s * 44, .012), (T, -.575, s * 64, .034), (T, -.60, s * 84, .046), (T, -.655, s * (104 - w), .050), (T, -.70, s * (119 - w), .050)], FORE, 55 + s, r, "foreleg", turn=-1)
        paw(b, o + f * .025, unit(f - Y * .35 + n * .10), n, W, 1.55, r, "paw", 65 + s)


# ---------------------------------------------------------------------------------------- the mouth
JAW = {"tail_001": .62, "tail_002": .38}                                                      # what it rides on: the root of the brush
NAPE, RISE = np.array([0, 1.915, -.815]), 10.                                                 # where its nape lies, and how far the head is thrown back, degrees
SIDE = np.array([(.385, 1.640, -.830), (.415, 1.500, -.985), (.435, 1.395, -1.160), (.455, 1.345, -1.340), (.455, 1.350, -1.500)])      # the left half of its lower jaw


def mouth(b, B, skin, r):
    W = b.w(JAW)
    a = math.radians(RISE)
    way = Way(NAPE, (0, math.sin(a), -math.cos(a)), 0)
    beast = Beast(JAW, way, (1.50, .92, 1.30), 1.25)
    on = lambda *q: [way(x, y, z) for x, y, z in q]                                          # across, up, ahead: from its nape
    back = skin.w(B.trunk.at(-.70, 0))
    S = beast.head(b, r, on((.225, .040, .545), (.262, -.045, .585), (.290, -.150, .600), (.292, -.250, .570), (.270, -.325, .515)), .036,
                   ((.02, 70, .20, .55, DARK + LONG, back), (.10, 46, .16, .60, MID, back)), .400, .240)
    for s in (1, -1):
        m = np.array([s, 1, 1.])
        P = spline(SIDE * m, 24)
        bone(b, P, lambda t: np.interp(t, [0, .12, .5, .9, 1], [.030, .062, .046, .040, .022]), lambda t: np.interp(t, [0, .5, 1], [.018, .024, .020]), W, "jaw", X * s, 22, 10)
        for i, u in enumerate((.40, .52, .64, .76) if b.lod < 3 else ()):                     # its teeth, pointing up
            c = P[int(u * 23)]
            horn(b, np.array([c + Y * .022, c + Y * .065 + X * s * .010, c + Y * (.095 + .018 * (i % 2)) + X * s * .008 + Z * .012]), .021, W, "tooth", 3, 5, tag="teeth")
        t0 = P[21]                                                                            # the tusks: the left one whole, of the right one only the stump
        T = [t0 - Y * .010, t0 + np.array([s * .065, .030, -.035]), t0 + np.array([s * .125, .130, -.045]), t0 + np.array([s * .130, .260, -.010]), t0 + np.array([s * .085, .385, .035])]
        if s > 0:
            horn(b, np.array(T), .040, W, "tusk", 16, 12, .72, tag="tusk")
        else:
            horn(b, spline(np.array(T), 20)[:11], .040, W, "stump", 9, 12, .45, .50, tag="tusk")
        if b.lod < 3:
            wound(b, P[20], P[22] - P[19], .046, 2.6, .045, W, .0085, "rope", "lash")
        # where its cheek was, between the jaws
        n = 9
        up = np.array([S.at(np.interp(q, [0, 1], [.02, .43]) * 70 / 84, (s * 121 / 126 + 1) / 2, -.006) for q in np.linspace(0, 1, n)])
        lo = np.array([P[int(q * 14)] + Y * .035 for q in np.linspace(0, 1, n)])
        k = np.linspace(0, 1, 6)[None, :, None]
        sag = np.sin(np.linspace(0, 1, 6) * math.pi)[None, :, None]
        G_ = up[:, None] * (1 - k) + lo[:, None] * k + X * s * .030 * sag + Z * (.10 * sag * np.linspace(0, 1, n)[:, None, None] ** 2)
        K = Hide(G_, np.tile(W, (n, 6, 1)), X * s)
        m_ = 110                                                                             # gone but for the hair along both jaws: nothing between them that could close over the brush
        u, v = r.uniform(.02, .90, m_), np.where(np.arange(m_) % 2, r.uniform(.0, .10, m_), r.uniform(.90, 1., m_))
        u = np.where(v > .5, u * .62, u)
        b.fur(K.at(u, v, .004), K.n(u, v), unit(K.flow(u, v, -.7, .9, .14)), np.where(v > .5, .085, .125) * r.uniform(.75, 1.15, m_), .070, MID + DARK, W, seg=1, droop=.2, seed=71 + s, tag="cheek fur")
    c = (spline(SIDE, 24)[22] * [0, 1, 1])                                                    # what holds the two halves under the brush: a rope with slack in it
    e = spline(SIDE, 24)[22]
    b.rope(spline(np.array([e, [.33, 1.12, c[2] + .02], [0, .985, c[2] + .05], [-.33, 1.12, c[2] + .02], e * [-1, 1, 1]]), 26), .0125, W, "rope", 5, tag="lash", least=7)
    hen(b, S.at(.80 * 70 / 84, (-112 / 126 + 1) / 2, .004), W)


def hen(b, k, W, long=.265, thick=.030):
    """The surprise: what the beast had stolen the fox has stolen back. A child's toy, a painted hen cut from a board, on two red wheels, by its string from the beast's lip."""
    f = unit(np.array([-.22, -.10, -.97]))                                                   # the way it looks
    s = unit(np.cross(Y, f))
    y = np.cross(f, s)
    e = k - X * .050 - Y * .040
    o = e - y * .52 * long - f * .46 * long                                                  # (0, 0) of its outline
    put = lambda q, h, d: o + np.asarray(q)[..., None] * long * f + np.asarray(h)[..., None] * long * y + np.asarray(d)[..., None] * s
    b.rope(spline(np.array([k + Y * .01, k - Y * .020 + X * .006, e, e - y * .02]), 6), .0050, W, "cord", 4, tag="hen")
    x = np.unique(np.r_[[q for q, _ in HEN_UP], [q for q, _ in HEN_LOW]]) if b.lod < 2 else np.array([0, .12, .32, .55, .69, .75, .86, 1.])
    hi, lo = np.interp(x, *np.array(HEN_UP).T), np.interp(x, *np.array(HEN_LOW).T)
    uv = lambda q, h: np.stack([q, 1 - h / HEN_HIGH], -1)
    v = np.linspace(0, 1, 3 if b.lod < 1 else 2)
    Q, H = np.repeat(x[:, None], len(v), 1), lerp(lo[:, None], hi[:, None], v[None])
    puff = .006 * np.sin(v * math.pi)[None] * np.ones_like(Q)
    for c in (1, -1):
        b.grid(put(Q, H, c * (thick / 2 + puff)), "hen", W, uv(Q, H), s * c, tag="hen")
    for h, d in ((hi, 1), (lo, -1)):                                                         # the edge of the board
        q = np.repeat(x[:, None], 2, 1)
        g = np.repeat(h[:, None], 2, 1)
        b.grid(put(q, g, np.array([[-.5, .5]]) * thick * np.ones_like(q)), "hen", W, uv(q, g - d * .03), y * d, tag="hen")
    for q in (.30, .60) if b.lod < 3 else ():                                                 # its wheels and their axles
        c = put(q, .085, 0)
        for d in (1, -1):
            m = c + s * d * (thick / 2 + .012)
            b.limb(np.array([m - s * d * .008, m - s * d * .007, m + s * d * .007, m + s * d * .0085]), lambda t: np.array([.003, .034, .034, .003])[np.round(np.asarray(t) * 3).astype(int)], "toy", W, 14, up=y, tag="hen")
            horn(b, np.array([m, m + s * d * .016]), .0065, W, "cord", 1, 5, .3, .7, tag="hen")


# ---------------------------------------------------------------------------------------- its short tail
def stump(b, B, skin, r):
    """It has flopped over to one side, on the fox's own neck."""
    P = spline(np.array([B.front.at(h, a, d) for h, a, d in ((.545, 3, .020), (.640, 10, .055), (.735, 24, .055), (.790, 40, .040), (.800, 54, .030))]), 12)
    N = spline(np.array([B.front.on(h, a)[1] for h, a in ((.545, 3), (.640, 10), (.735, 24), (.790, 40), (.800, 54))]), 12)
    W = np.array([skin.w(p - n * .03) for p, n in zip(P, N)])
    b.limb(P if b.lod < 2 else P[::3], lambda t: np.interp(t, [0, .3, .8, 1], [.040, .036, .026, .012]), "hide", np.repeat(W if b.lod < 2 else W[::3], max(3, b.R(9, 3)) + 1, 0), 9, tag="stump", uv=lambda a, g: np.stack([.1 + g * .2, .3 + a * .3], -1))
    n = 84
    u = np.concatenate([r.uniform(0, .75, n - 34), r.uniform(.72, 1., 34)])
    i = np.clip((u * 11).astype(int), 0, 11)
    T = unit(np.gradient(P, axis=0))
    g = r.uniform(-1.25, 1.25, n)
    q = np.cross(T[i], N[i])
    o = N[i] * np.cos(g)[:, None] + q * np.sin(g)[:, None]
    b.fur(P[i] + T[i] * ((u * 11 - i) * .03)[:, None] + o * .022, o, unit(T[i] + o * .30), lerp(.085, .170, u ** 2) * r.uniform(.8, 1.2, n), .070, DARK + LONG, W[i], seg=2, droop=.15, seed=81, tag="stump")


def build(b, B, skin):
    r = np.random.default_rng(3)
    coat(b, B, skin, r), croup(b, B, skin, r), legs(b, B, skin, r), mouth(b, B, skin, r), stump(b, B, skin, r)


def covers(B):
    """What of it lies over the fur: surface, whether a place on it is covered, and how high the hide's outside is there."""
    def shoulder(h, a):
        lo, hi = BACK(np.abs(a)), FRONT(np.abs(a)) - bitten(a)
        v = (h - lo) / (hi - lo)
        return (v > .02) & (v < .97), loose(h, a, np.clip(v, 0, 1))

    def back(h, a):
        return (h < -.375) & (h > -.98) & (np.abs(a) / HALF(h) < .96), .014 + 0 * h

    def root(h, a):
        return (h < .16) & (np.abs(a) < 70), .03 + 0 * h
    return (B.front, shoulder), (B.trunk, back), (B.tail, root)


def trims(name, a, F, B):
    from .t4 import cut
    return cut(name, a, F, covers(B), "hide")
