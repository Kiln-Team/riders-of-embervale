# SPDX-License-Identifier: MIT
"""Steel Barding on the turtle: the knights found the dragon asleep and drove their swords into it as into a stone, and none came out again. Moss and ferns still grow on the roof, the eaves are tiled with steel, two of their cloaks lie
over the back like folded wings, and in a lost helmet a fern is growing. The shell is one stiff thing: whatever stands on it never moves against its neighbor."""
import json
import math
from pathlib import Path

import numpy as np

from .shapes import X, Y, Z, Flesh, Long, Tube, curve, spline, ss, unit

LIMBS = ("shoulder", "arm", "foot", "toe", "hip", "thigh", "leg", "sole", "eye", "lid", "seat", "root", "jaw", "shell", "collar")
PARTS = ("head", "shell", "skin")
SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture
FRONT = 37                                                                                  # so far to both sides of the middle the front of the house stays open: there the head goes in


class House:
    """The shell as seen from its middle: a = round it (degrees, 0 ahead, positive to its left), e = upwards (90 is the top of the roof)."""
    C, S = np.array([0, .85, -.30]), np.array([1.2, 1.05, 1.87])

    def __init__(s, P, na=120, ne=50, q=.62, soft=2):
        s.na, s.ne, s.lo, s.hi = na, ne, -6., 90.
        a, e, r = s.where(P)
        i, j = np.floor((a % 360) / 360 * na).astype(int) % na, np.floor((e - s.lo) / (s.hi - s.lo) * ne).astype(int)
        ok = (j >= 0) & (j < ne) & (r > .78)
        R, k = np.full((na, ne), np.nan), (i * ne + j)[ok]
        o = np.lexsort((r[ok], k))
        k, r = k[o], r[ok][o]
        first = np.flatnonzero(np.r_[True, k[1:] != k[:-1]])
        n = np.diff(np.r_[first, len(k)])
        first, n = first[n > 3], n[n > 3]
        R.flat[k[first]] = r[first + np.minimum((n * q).astype(int), n - 1)]
        s.low = np.zeros(na)
        for a in range(na):                                                                  # below the rim it goes straight down, open places take what is beside them
            g = np.flatnonzero(~np.isnan(R[a]))
            s.low[a] = s.lo + (g[0] + .5) * (s.hi - s.lo) / ne
            R[a] = np.interp(np.arange(ne), g, R[a, g])
        for _ in range(soft):
            R = (np.roll(R, 1, 0) + 2 * R + np.roll(R, -1, 0)) / 4
            p = np.pad(R, ((0, 0), (1, 1)), mode="edge")
            R = (p[:, :-2] + 2 * R + p[:, 2:]) / 4
        for _ in range(3):
            s.low = (np.roll(s.low, 1) + 2 * s.low + np.roll(s.low, -1)) / 4
        s.R = R

    def where(s, P):
        d = (np.asarray(P, float) - s.C) / s.S
        r = np.linalg.norm(d, axis=-1)
        return np.degrees(np.arctan2(d[..., 0], d[..., 2])), np.degrees(np.arcsin(np.clip(d[..., 1] / np.maximum(r, 1e-9), -1, 1))), r

    def r(s, a, e):
        u, v = (np.asarray(a, float) % 360) / 360 * s.na - .5, np.clip((np.asarray(e, float) - s.lo) / (s.hi - s.lo) * s.ne - .5, 0, s.ne - 1.001)
        i, j = np.floor(u).astype(int), np.floor(v).astype(int)
        u, v = u - i, v - j
        i, i1 = i % s.na, (i + 1) % s.na
        return (s.R[i, j] * (1 - v) + s.R[i, j + 1] * v) * (1 - u) + (s.R[i1, j] * (1 - v) + s.R[i1, j + 1] * v) * u

    def rim(s, a):
        """how low the rim hangs there, as an angle"""
        u = (np.asarray(a, float) % 360) / 360 * s.na - .5
        i = np.floor(u).astype(int)
        return s.low[i % s.na] * (1 - u + i) + s.low[(i + 1) % s.na] * (u - i)

    def at(s, a, e, d=0.):
        a, e, d = np.broadcast_arrays(np.asarray(a, float), np.asarray(e, float), np.asarray(d, float))
        x, y = np.radians(a), np.radians(e)
        w = np.stack([np.sin(x) * np.cos(y), np.sin(y), np.cos(x) * np.cos(y)], -1)
        return s.C + s.S * w * s.r(a, e)[..., None] + unit(w / s.S) * d[..., None]

    def on(s, a, e):
        """place, outwards, down to the rim, round it (to larger a)"""
        h, k = s.at(a, e - 3) - s.at(a, e + 3), s.at(a + 4, e) - s.at(a - 4, e)
        n = unit(np.cross(h, k))
        w = s.at(a, e, 1) - s.at(a, e)
        n = n if n @ w > 0 else -n
        return s.at(a, e), unit(n + .6 * w), unit(h), unit(k)


class Lay:
    def __init__(s, f):
        s.f, at = f, f.at
        s.house = House(f.of("shell"))
        P = f.P[(f.J != f.joints.index("shell"))]
        s.trunk = Long(P[np.isin(f.J[f.J != f.joints.index("shell")], [f.joints.index(j) for j in f.trunk])], -3.92, 2.60, q=.55, soft=2)
        s.limb = {}
        for k, e in (("L", 1), ("R", -1)):
            for n, b, lo, hi in (("upper_arm", "forearm", .05, .36), ("forearm", "forefoot", .02, .44), ("thigh", "lower_leg", .10, .42), ("lower_leg", "hind_foot", .02, .40)):
                s.limb[n, k] = Tube(f.of(f"{n}_{k}"), at[f"{n}_{k}"], at[f"{b}_{k}"], [e, 0, .4], [0, 0, 1], nh=8, nphi=24, lo=lo, hi=hi)


def pick(r, heat):
    """Which of the eight scale pictures: 0 to 2 plain steel, 3 to 5 straw-gold and blue at the tip, 6 and 7 blue far up (as on the horse)."""
    return f"scale{int(np.clip(round(heat * 6.4 + r.uniform(-1.4, 1.4)), 0, 7))}"


# ------------------------------------------------------------------------------------------------ the eaves
SEAM = 25                                                                                   # so high the tiles begin


def eaves(b, L, r):
    """The rim, tiled: every tile a broad tongue with a keel and a gilt edge, as the shell has them itself. Over them two rows of scales."""
    H, n = L.house, 22 if b.lod < 3 else 12
    step = (360 - 2 * FRONT) / n
    for i in range(n):
        a0 = FRONT + (i + .5) * step
        x, v = np.linspace(-1, 1, 2 * b.R(6, 1) + 1), np.linspace(0, 1, b.R(5, 1) + 1)
        U, V = np.meshgrid(x, v, indexing="ij")
        A = a0 + U * step * .57
        low = H.rim(A) - 5 + 7.5 * np.abs(U) ** 1.7
        E = SEAM + 3 + (low - SEAM - 3) * V
        lift = .020 + .045 * V ** 1.6 + .030 * np.exp(-(U / .16) ** 2) * (.3 + .7 * V) + .010 * (i % 2) - .018 * ss(.9, 1, np.abs(U))
        P = H.at(A, E, lift)
        b.grid(P, f"scute{(0, 1, 2, 1)[i % 4]}", "shell", np.stack([np.abs(U), V], -1), np.repeat(H.C[None], len(x), 0) - Y * .3, tag="tile")
        if b.lod < 2:
            b.limb(P[:, -1], lambda t: 0 * t + .0105, "gilt", "shell", 5, tag="edge")
    big = .185 * b.big
    for k, e in enumerate((SEAM + 13.5, SEAM + 5.5)):
        a = np.linspace(FRONT, 360 - FRONT, 400)
        way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(H.at(a, e), axis=0), axis=1))]
        n = int(way[-1] / (big * .84))
        for i in range(n):
            q = float(np.interp((i + .25 + .5 * (k % 2)) / n * way[-1], way, a))
            c, o, down, _ = H.on(q, e)
            b.scale(c + o * .014, o, down, big, big * 1.42, pick(r, (.35, .62)[k]), "shell", bow=1.2, tip=.034, keel=.014, roll=r.uniform(-3, 3), tag="scale")


# ------------------------------------------------------------------------------------------------ two cloaks, thrown over it like folded wings
WINGS = {1: ((101, 53), ((123, 13), (138, 5), (152, 6), (163, 17))), -1: ((-111, 47), ((-124, 19), (-139, 8), (-151, 12)))}


def over(e):
    """How high the cloth lies: over the tiles and the scales a little higher."""
    return .036 + .050 * ss(44, 30, e)


def fold(L, s, t, v):
    """A place on the wing: t from its first rib (0) to its last (n - 1), v from the shoulder (0) to the tip (1)."""
    (a0, e0), tips = WINGS[s]
    k = np.arange(len(tips))
    a1, e1 = (np.interp(t, k, [p[i] for p in tips]) for i in (0, 1))
    w = v ** .92
    e = e0 + (e1 - e0) * w + 4 * np.sin(math.pi * v)
    return a0 + (a1 - a0) * w, e


def wings(b, L):
    H = L.house
    for s, (hub, tips) in WINGS.items():
        n = len(tips)
        for i in range(n):                                                                   # the fingers: long thin blades that lie on the shell
            v = np.linspace(0, 1.10, b.R(12, 3) + 1)
            a, e = fold(L, s, float(i), v)
            P = H.at(a, e, over(e) + .024 + .012 * np.sin(math.pi * np.clip(v, 0, 1)))
            P[-1] += Y * .03
            out = unit(H.at(a, e, 1) - H.at(a, e))
            b.blade(P, np.cross(unit(np.gradient(P, axis=0)), out), .046, .034, "rib", "shell", lambda t: .55 + .45 * ss(0, .15, t) - ss(.80, 1, t), tag="rib")
        for i in range(n - 1):
            u, v = np.linspace(0, 1, b.R(8, 2) + 1), np.linspace(.02, 1, b.R(12, 3) + 1)
            U, V = np.meshgrid(u, v, indexing="ij")
            V_ = V * (1 - .17 * np.sin(math.pi * U) ** .8)
            a, e = fold(L, s, i + U, V_)
            P = H.at(a, e, over(e) + .010 + (.030 * np.sin(math.pi * U) ** 2 + .014 * np.cos(U * 4 * math.pi) * np.sin(math.pi * U)) * ss(0, .5, V))
            b.grid(P, f"wing{(i + (s < 0) * 2) % 4}", "shell", np.stack([U, V], -1), None, soft=True, tag="sail")
        c, o, down, side = H.on(*hub)                                                         # the shoulder: a knob with a claw, the cloth is tied round it
        b.limb(c + o * np.linspace(.01, .13, b.R(5, 2) + 1)[:, None], lambda t: .058 * np.sqrt(np.maximum(1 - (1.7 * t - .7) ** 2, 0)), "pommel", "shell", 9, up=down, tag="knob")
        t = np.linspace(0, 1, b.R(6, 2) + 1)[:, None]
        b.blade(c + o * .06 + (o * .85 + Z * .5 - down * .2) * .25 * t - Z * .10 * t ** 2, side, .062, .036, "thorn", "shell", lambda t: 1 - t ** 1.6, "thorn")


# ------------------------------------------------------------------------------------------------ the swords in the stone
#        round  up   how far it looks out: (to the side, up, ahead) and how much of the blade is to be seen, then its grip and pommel
SWORDS = ((168, 72, (.16, 1, -.30), .52, "brown", "ball"), (149, 69, (.42, 1, -.08), .44, "black", "disc"), (-128, 59, (-.20, 1, -.20), .62, "teal", "ball"), (-160, 69, (-.30, 1, -.45), .42, "brown", "disc"), (121, 63, (.80, 1, -.10), .56, "teal", "ball"),
          (163, 43, (.35, .62, -1), .50, "black", "ball"), (-164, 34, (-.10, .55, -1), .26, "brown", "disc"), (-146, 50, (.35, 1, -.75), .30, "black", "ball"), (-133, 38, (-1, .80, -.35), .46, "brown", "ball"), (133, 41, (1, .75, -.50), .30, "brown", "spike"),
          (176, 24, (.25, .45, -1), .40, "teal", "disc"), (-97, 36, (-1, .85, -.12), .30, "black", "spike"), (96, 68, (.35, 1, -.45), .26, "black", "disc"), (-146, 27, (-.55, .28, -1), .62, "teal", "ball"))


GRAVE = 2                                                                                   # on this one hangs a helmet


def swords(b, L, r):
    H, got = L.house, []
    for k, (a, e, out, h, grip, pommel) in enumerate(SWORDS):
        c, n, down, side = H.on(a, e)
        low = e < SEAM + 16
        c = c + n * (.03 if low else 0)
        if low:
            b.torn(c + n * .02, n, "shell", turn=k * .7)
        q, d, g, w = b.sword(c, unit(out), side * math.cos(k * 1.9) + down * math.sin(k * 1.9), "shell", blade=h, w=.078, guard=.27 + .05 * (h > .45), grip=.18, kind=grip, pommel=pommel, bend=(0, .03, -.02)[k % 3], droop=.012 * r.uniform(-1, 1), root=-.10)
        got.append((c, q, d, g))
    for k, l, isl in ((2, .44, "rag0"), (4, .38, "rag1"), (13, .30, "rag0")):                # what the wind has left of other cloaks
        c, q, d, g = got[k]
        half, down = (.27 + .05 * (SWORDS[k][3] > .45)) / 2, unit(-Z * .7 - Y)
        p = b.knot(q, d, g, .10, "shell", down, (0, .03, -.02)[k % 3] * (.10 / half) ** 2)
        b.rag(p, down, Y * .5 + X * .6 - Z * .2, l, .12, isl, "shell", tag="strip")
    return got


# ------------------------------------------------------------------------------------------------ a lost helmet, and the fern in it
def helms(L):
    """Two of them: one lies on its head at the back of the roof, full of earth, and the fern grows out of it; the other hangs on the pommel of the tallest sword, as on a soldier's grave. (the middle of the brim, upwards through its top, ahead through its face, how big)"""
    c, o, down, side = L.house.on(177, 50)
    up = -unit(Y + o * .45 + side * .18)
    a = unit(o + down * .4 + side * .35)
    out = [(c + o * .05 - up * .20, up, a - up * (a @ up), .37)]
    a, e, lean, h, *_ = SWORDS[GRAVE]
    c, o, *_ = L.house.on(a, e)
    d = unit(lean)
    f = unit(np.array([-.55, -.1, -1]))
    out.append((c + d * (h + .055), unit(d + X * .10), f - d * (f @ d), .33))
    return [(c, unit(u), unit(f), np.cross(unit(u), unit(f)), k) for c, u, f, k in out]


def helmet(b, c, up, fr, si, big):
    h = np.array([0, .10, .27, .42, .54, .60, .70, .80, .88, .95, 1.]) if b.lod < 1 else np.array([0, .27, .54, .60, .80, 1.]) if b.lod < 2 else np.array([0, .54, .80, 1.])
    a = [9, 30, 48, 62, 80, 100, 120, 140, 160, 180] if b.lod < 1 else [9, 62, 100, 140, 180] if b.lod < 2 else [60, 120, 180]
    a = np.radians([-q for q in a[::-1]] + a)
    wide = curve([0, .10, .30, .55, .75, .90, .97, 1.], [.50, .46, .44, .43, .37, .23, .11, .0])
    nose = lambda t: .05 * np.maximum(np.cos(t), 0) ** 6
    A, V = np.meshgrid(a, h, indexing="ij")
    g = lambda t, v: c + up * (np.asarray(v) * 1.02)[..., None] * big + (fr * (np.cos(t) * (wide(v) * 1.14 + nose(t) * ss(1, .6, v)))[..., None] + si * (np.sin(t) * wide(v))[..., None]) * big
    P, mid = g(A, V), c + up * big * .5
    n, m = P.shape[:2]
    for inside, isl in ((0, "helm"), (1, "back"))[:2 if b.lod < 2 else 1]:
        b.grid(P if not inside else mid + (P - mid) * .95, isl, "shell", np.stack([A / math.pi * .5 + .5, V], -1), np.repeat(mid[None], n, 0) if not inside else None, tag="helm")
        if b.lod < 2:                                                                        # the T of its face stands open
            q = list(b.got["armour"][-1])
            F = q[1]
            i, j = (F // m).min(1), (F % m).min(1)
            t = np.degrees(np.abs(a[i] + a[np.minimum(i + 1, n - 1)]) / 2)
            q[1] = F[~((t < 5) & (h[j] < .58) | (t < 62) & (h[j] > .53) & (h[j] < .58))]
            if inside and (np.cross(P[1, 0] - P[0, 0], P[0, 1] - P[0, 0]) @ (P[0, 0] - mid)) > 0:
                q[3] = -q[3]
            b.got["armour"][-1] = tuple(q)
    if b.lod < 2:                                                                            # its edges, in gold: the T of the face, the brim and the ridge over the top
        k9, k30, k62 = np.radians([9, 30, 62])
        T = g(*np.array([(k9, 0), (k9, .27), (k9, .54), (k30, .54), (k62, .54), (k62, .60), (k30, .60), (0, .60), (-k30, .60), (-k62, .60), (-k62, .54), (-k30, .54), (-k9, .54), (-k9, .27), (-k9, 0)]).T)
        E = g(np.linspace(k9, 2 * math.pi - k9, b.R(18, 6)), np.zeros(b.R(18, 6)))
        K = np.vstack([g(np.zeros(6), np.linspace(.60, .995, 6)), g(np.full(7, math.pi), np.linspace(.96, .06, 7))])
        for line, w in ((T, .0085), (E, .0100), (K, .0120)):
            b.limb(line + unit(line - mid) * .004, lambda t: 0 * t + w, "gilt", "shell", 5, tag="edge")


GROWS = np.array([-.52, 1.74, -.72]), np.array([-.02, 2.12, -.24])                          # the ferns that are repeated in the helmet


def more(L, name, P, N, UV, J, W, F, level):
    """A second bunch of its own ferns grows in the helmet."""
    if name != "fern" or level > 1:
        return P, N, UV, J, W, F
    a, b = GROWS
    ok = ((P > a) & (P < b)).all(1)
    f = F[ok[F].all(1)]
    f = f if level else f.reshape(-1, 3)
    used, back = np.unique(f, return_inverse=True)
    c, up, fr, si, big = helms(L)[0]
    root = np.array([(a[0] + b[0]) / 2, a[1], (a[2] + b[2]) / 2])
    o = unit(Y - up * .4)                                                                    # they grow towards the light
    x = unit(np.cross(o, [.3, .1, 1]))
    M = np.stack([x, o, np.cross(x, o)], 1) * .80
    Q = (P[used] - root) @ M.T + c + up * big * .22
    n = unit(N[used] @ M.T)
    return np.vstack([P, Q]), np.vstack([N, n]), np.vstack([UV, UV[used]]), np.vstack([J, J[used]]), np.vstack([W, W[used]]), np.vstack([F, back.reshape(-1, 3) + len(P)])


# ------------------------------------------------------------------------------------------------ the mask: close, small, and the eyes, the beak and the cheeks stay as they are
NAPE, NOSE = 1.64, 2.49
EDGE = curve([1.64, 1.72, 1.82, 1.92, 2.02, 2.10, 2.17, 2.24, 2.32, 2.38, 2.43, 2.49], [14, 36, 56, 63, 60, 50, 43, 41, 41, 43, 38, 14])
BROW = curve([1.64, 1.72, 1.82, 1.95, 2.10, 2.22, 2.32, 2.40, 2.49], [7, 18, 27, 34, 36, 35, 32, 25, 6])


def brow_line(u):
    """Where the brow runs in the mask's picture: u from the nape to the nose -> share of the way from the middle to the edge."""
    z = NAPE + (NOSE - NAPE) * np.asarray(u)
    return BROW(z) / EDGE(z)


def face(L, z, t, d=0.):
    """A place on the mask: t from -1 (its right edge) over the middle to 1."""
    z, t = np.broadcast_arrays(np.asarray(z, float), np.asarray(t, float))
    phi = np.abs(t) * EDGE(z)
    q = phi - BROW(z)
    line = np.where(q < 0, np.exp(q / 8), np.exp(-q / 3.0))
    high = .012 + .022 * np.exp(-((z - 2.20) / .13) ** 2)
    keel = .013 * np.clip(1 - phi / 9, 0, 1) ** 1.1 * ss(1.72, 1.95, z) * ss(NOSE, 2.40, z)
    return L.trunk.at(z, np.sign(t) * phi, .010 + line * high * ss(NAPE, 1.80, z) * ss(NOSE, 2.40, z) + keel + d)


def mask(b, L):
    j, n = b.w("head"), b.R(18, 3)
    z = np.linspace(NAPE, NOSE, b.R(42, 6) + 1)
    x = np.linspace(0, 1, n + 1)
    ZZ, XX = np.meshgrid(z, np.r_[-x[:0:-1], x], indexing="ij")
    if b.lod < 3:                                                                            # one row of corners runs exactly along the brow, so its edge stays sharp
        k, m, s0 = np.abs(np.arange(-n, n + 1))[None], int(round(n * .62)), brow_line((ZZ - NAPE) / (NOSE - NAPE))
        XX = np.sign(XX) * np.where(k <= m, k / m * s0, s0 + (1 - s0) * np.maximum(k - m, 0) / (n - m))
    b.grid(face(L, ZZ, XX), "mask", j, np.stack([(ZZ - NAPE) / (NOSE - NAPE), np.abs(XX)], -1), Y, tag="mask")
    for s in (1, -1):
        if b.lod < 3:
            A = face(L, z, s * 1.)
            b.grid(np.stack([A, face(L, z, s * 1.02, -.022)], 1), "mask", j, np.stack([np.stack([(z - NAPE) / (NOSE - NAPE)] * 2, 1), np.tile([.985, 1.], (len(z), 1))], -1), [s, 0, 0], tag="mask")
            b.limb(A, lambda a: 0 * a + .0065, "gilt", j, 5, tag="edge")


def neck(b, L, r):
    T = L.trunk
    for i, z in enumerate(np.arange(1.66, 1.24, -.105 * b.big)):
        w = .125 * b.big
        n = int(56 / math.degrees(w * .82 / float(T.r(z, 45))))
        for q in range(-n - 1, n + 1):
            c, o, ahead, _ = T.on(z, (q + .5 * (i % 2) + .5) * 56 / n)
            b.scale(c + o * .008, o, -ahead, w, w * 1.6, pick(r, .7), L.f.like(c), bow=3., tip=.014, keel=.010, roll=r.uniform(-3, 3), tag="neck")


def tail(b, L, r):
    T, z, i = L.trunk, -1.50, 0
    while z > -3.66:
        w = float(np.interp(z, [-3.66, -3.0, -2.0, -1.5], [.050, .080, .135, .155])) * b.big
        turn = np.linspace(0, 170, 60)
        way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(T.at(z, turn), axis=0), axis=1))]
        half = 104
        n = int(np.interp(half, turn, way) / (w * .82))
        for q in range(-n - 1, n + 2):
            far = (q + .5 * (i % 2)) * w * .82
            phi = math.copysign(float(np.interp(abs(far), way, turn)), far)
            if abs(phi) > half:
                continue
            c, o, ahead, _ = T.on(z, phi)
            b.scale(c + o * .008, o, -ahead, w, w * 1.62, pick(r, .95 - .7 * abs(phi) / half), L.f.like(c), bow=.7 / float(T.r(z, 45)), tip=.10 * w, keel=.012, roll=r.uniform(-3, 3), tag="tail")
        z, i = z - w * .74, i + 1
    for z in np.arange(-2.30, -3.60, -.17 * b.big ** .5):                                     # small blades along its ridge, laid far back
        c, *_ = T.on(z, 0)
        h, a = float(np.interp(z, [-3.6, -2.3], [.07, .12])), np.linspace(0, 1, b.R(5, 1) + 1)[:, None]
        b.blade(c - Y * .02 + Y * (h + .02) * a - Z * h * 1.4 * a ** 1.4, Z, .10 * b.big ** .5, .022, "crest", L.f.like(c), lambda a: 1 - a ** 1.7, "crest")


def lame(b, T, h, long, wide, isl, joint, lift=.016, point=.35):
    """A plate bent round a limb: h where it begins, long down the limb, drawn out to a point in the middle, its edge rolled over a gold wire."""
    u, v = np.linspace(-1, 1, 2 * b.R(6, 2) + 1), np.linspace(0, 1, b.R(4, 1) + 1)
    P = np.array([[T.at(h + long * y * (1 - point * abs(x) ** 1.3), wide * x, lift + .018 * y ** 1.3 + .018 * math.exp(-(x / .13) ** 2) * (.3 + .7 * y) - .012 * ss(.9, 1, abs(x))) for y in v] for x in u])
    b.grid(P, isl, joint, np.stack(np.meshgrid(np.abs(u), v, indexing="ij"), -1), T.o, tag="lame")
    if b.lod < 2:
        b.limb(P[:, -1], lambda t: 0 * t + .0075, "gilt", joint, 5, tag="edge")


def legs(b, L, r):
    for (n, k), T in L.limb.items():
        j = b.w(f"{n}_{k}")
        if n in ("upper_arm", "thigh"):
            for i, h in enumerate((.20, .10)):
                lame(b, T, h, .17, 58, f"scute{1 + i % 2}", j, .012 + .010 * i)
            continue
        for i, h in enumerate((.10, .19, .28) if b.lod < 3 else (.12,)):
            for q in ((-1, 0, 1) if b.lod < 2 else (0,)):
                w = .125 * (1 if q else 1.12) * (1 if b.lod < 2 else 1.6)
                c, o, up, _ = T.on(h - .02 * abs(q), q * math.degrees(w * .72 / float(T.r(h, 0))))
                b.scale(c + o * (.010 + .008 * (q == 0)), o, up, w, w * 1.35, pick(r, .30 + .25 * i + .15 * (q == 0)), j, bow=6., tip=.018, keel=.012, roll=r.uniform(-3, 3) + 6 * q, tag="leg")
        if b.lod < 3:
            lame(b, T, .155, -.155, 56, "scute0", j, .018, .50)


# ------------------------------------------------------------------------------------------------ what the armor does to the animal itself
def loses(name, P, F, level, L):
    """Ferns under the cloaks and where the helmet lies: leaf by leaf (they are small pieces of their own)."""
    if name != "fern":
        return np.zeros(len(P), bool)
    a, e, r = L.house.where(P)
    gone = np.zeros(len(P), bool)
    for s, (hub, tips) in WINGS.items():
        x, y = np.array([hub[0], *[p[0] for p in tips]]) * s, np.array([hub[1], *[p[1] for p in tips]])
        lo, hi = np.interp(e, [y.min(), hub[1]], [x[1:].min(), x[0]]), np.interp(e, [y.min(), hub[1]], [x[1:].max(), x[0]])
        gone |= (a * s > lo - 2) & (a * s < hi + 2) & (e < hub[1] + 3) & (e > y.min() - 4) & (r < L.house.r(a, e) + .11)
    c, up, fr, si, big = helms(L)[0]
    d = P - (c + up * big * .5)
    gone |= (np.abs(d @ up) < big * .70) & (np.hypot(d @ fr, d @ si) < big * .62)
    n = len(P)
    top = np.arange(n)                                                                       # each leaf goes as a whole
    for _ in range(40):
        m = top[F].min(1)
        new = top.copy()
        for k in range(3):
            np.minimum.at(new, F[:, k], m)
        if (new == top).all():
            break
        top = new
    return np.isin(top, np.unique(top[gone]))


def flat(L, name, P, lead):
    """The shell's own tongues and the skin are pressed down a little under the steel, so that nothing comes through."""
    if name == "shell":
        a, e, r = L.house.where(P)
        R = L.house.r(a, e)
        m = (lead == "shell") & (np.abs(a) > FRONT + 1) & (e < SEAM + 14) & (r > R - .10)
        k = np.where(m & (r > R - .010), (R - .010) / np.maximum(r, 1e-9), 1.)[:, None]
        return L.house.C + (P - L.house.C) * k
    if name not in PARTS:
        return P
    T, z = L.trunk, P[:, 2]
    phi, r = np.degrees(np.arctan2(P[:, 0], P[:, 1] - T.mid(z))), np.hypot(P[:, 0], P[:, 1] - T.mid(z))
    face_ = (lead == "head") & (z > NAPE) & (z < NOSE) & (np.abs(phi) < EDGE(z) - 1.5)
    tail_ = np.char.startswith(lead.astype(str), "tail") & (z < -1.6) & (z > -3.7) & (np.abs(phi) < 100)
    want = np.where(face_ | tail_, np.minimum(r, T.r(z, phi) - np.where(face_, .004, 0)), r)
    k = (want / np.maximum(r, 1e-9))[:, None]
    return np.where((want < r)[:, None], np.column_stack([P[:, 0] * k[:, 0], T.mid(z) + (P[:, 1] - T.mid(z)) * k[:, 0], z]), P)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(4)
    eaves(b, L, r)
    wings(b, L)
    swords(b, L, r)
    for h in helms(L):
        helmet(b, *h)
    neck(b, L, r)
    tail(b, L, r)
    mask(b, L)
    legs(b, L, r)
    return L
