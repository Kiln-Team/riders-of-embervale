# SPDX-License-Identifier: MIT
"""Spellbound Barding on the salamander: it ran through the arch-mage's library. The splinters of the crystal armor hang over its bright spots like stars, and lines of light join them into constellations; a long star chart, charred along
its edges, wound itself round the tail; and beside the roll a stump of the mage's candle stands in its wax. It has gone out: only the wick still glows, so nothing has to follow gravity on a wall.

Crystal, signs, rings and pages are built as on the crocodile (art/croc/armour/l2.py). Everything is stiff and goes with the joints under it, only the scroll bends with the tail."""
import math

import numpy as np

from croc.armour import l2 as croc
from croc.armour.l2 import Move, Plate, cells, crystal, lost, loose, piece, ring, sign, spin
from croc.armour.shapes import X, Y, Z, curve, lerp, spline, ss, unit

from . import l2_break  # noqa: F401  (adds this animal's plates to the cracks)
from .body import Lay
from .l2_sheet import SOFT, WHOLE  # noqa: F401
from .stars import Sky
from .t1 import Along, bends
from .t4 import NECK, drip


# ------------------------------------------------------------------------------------------------ the stars
HOVER = .085


def star(b, c, n, up, R, joint, big):
    """A cut stone with four long points and four short ones, every face flat: it mirrors the sky eight times."""
    n = unit(n)
    u = unit(up - n * (np.asarray(up) @ n))
    v = np.cross(n, u)
    k = 16 if big and b.lod == 0 else 8 if b.lod < 3 else 4
    a = np.arange(k) * 2 * math.pi / k
    r = R * (np.array([1., .30, .58, .30] * 4) if k == 16 else np.array([1., .32] * 4) if k == 8 else np.ones(4) * [1, .6, 1, .6])
    P = c + (u * np.cos(a)[:, None] + v * np.sin(a)[:, None]) * r[:, None]
    q = np.stack([.5 + r / R * np.cos(a) * .46, .5 + r / R * np.sin(a) * .46], 1)
    for s, h in ((1, .26), (-1, .20)):
        if b.lod > 1 and s < 0:
            continue
        tip = c + n * s * h * R
        for i in range(k):
            j = (i + 1) % k
            T = np.array([P[i], P[j], tip])
            m = np.cross(T[1] - T[0], T[2] - T[0])
            F = [[0, 1, 2]] if m @ n * s > 0 else [[0, 2, 1]]
            b.add(T, F, np.array([q[i], q[j], [.5, .5]]), np.repeat(unit(m * np.sign(m @ n * s))[None], 3, 0), "star", joint, tag="star")


def beam(b, P, r, W, tag="light"):
    b.limb(P, lambda a: 0 * a + r * (1, 1.25, 2.2, 3)[b.lod], "light", W, 3, up=[.3, .8, .5], tag=tag)


def sky(b, L):
    s, T, f = L.sky, L.trunk, L.f
    r = np.random.default_rng(4)
    for i, (z, a, size) in enumerate(s.stars):
        if b.lod == 3 and size < .075:
            continue
        c = s.at(np.array([z]), np.array([a]), HOVER + r.uniform(-.008, .012))[0]
        n = T.on(z, float(s.round_(z, a)))[1]
        R, big = float(np.clip(size * 1.10, .060, .118)), size > .088
        j = f.like(c)
        star(b, c, n + r.normal(0, .10, 3), -Z + X * r.uniform(-.6, .6), R * (1, 1, 1.1, 1.3)[b.lod], j, big)
        if big and b.lod < 2:                                                                # the large ones carry a ring, as in the mage's charts
            u = unit(np.cross(n, X + .2 * Z))
            v = np.cross(n, u)
            e = np.linspace(0, 2 * math.pi, b.R(26, 10) + 1)
            beam(b, c + (u * np.cos(e)[:, None] + v * np.sin(e)[:, None]) * R * 1.28 - n * .010, .0030, j)
            for k in range(8 if b.lod == 0 else 0):
                d = u * math.cos(k * math.pi / 4 + .39) + v * math.sin(k * math.pi / 4 + .39)
                beam(b, np.array([c + d * R * 1.28 - n * .010, c + d * R * 1.44 - n * .010]), .0026, j)
    if b.lod == 3:
        return
    for i, j in s.lines:
        p, q = np.array(s.stars[i][:2]), np.array(s.stars[j][:2])
        d = np.hypot(*(q - p))
        g = [np.clip(x[2] * 1.10, .06, .118) * (1.45 if x[2] > .088 else .75) / d for x in (s.stars[i], s.stars[j])]
        if g[0] + g[1] > .85:
            continue
        t = np.linspace(g[0], 1 - g[1], b.R(max(3, int(d / .055)), 2) + 1)
        w = p + (q - p) * t[:, None]
        P = s.at(w[:, 0], w[:, 1], HOVER - .004)
        threads(b, P, f.skin(P))


def threads(b, P, W):
    """A line of light whose places each go with their own skin."""
    r = .0042 * (1, 1.3, 2.4, 3)[b.lod]
    t = unit(np.gradient(P, axis=0))
    u = unit(np.cross(t, [.3, .8, .5]))
    v = np.cross(t, u)
    a = np.linspace(0, 2 * math.pi, 4)
    Q = P[:, None] + (u[:, None] * np.cos(a)[None, :, None] + v[:, None] * np.sin(a)[None, :, None]) * r
    b.grid(Q, "light", np.repeat(W, 4, 0), np.stack(np.meshgrid(np.linspace(0, .1, len(P)), np.linspace(0, 1, 4), indexing="ij"), -1), P, tag="light")


# ------------------------------------------------------------------------------------------------ the scroll
#        how far along it, z, round the tail (degrees, on and on), how far off the skin
WAY = [(-1.47, 18, .070), (-1.52, 70, .040), (-1.62, 130, .016), (-1.74, 185, .012), (-1.86, 235, .016), (-1.99, 300, .044), (-2.13, 360, .056), (-2.27, 420, .044), (-2.42, 485, .016), (-2.55, 540, .012), (-2.68, 595, .016), (-2.82, 660, .040), (-2.97, 720, .054),
       (-3.10, 775, .046), (-3.22, 815, .060), (-3.36, 846, .100), (-3.52, 872, .165)]
SHEET = .235                                                                                # how wide it is


def scroll(b, L):
    T = L.trunk
    way = spline(np.column_stack([np.array(WAY)[:, 0], np.array(WAY)[:, 1] / 100, np.array(WAY)[:, 2]]), 400)
    z, phi, d = way[:, 0], way[:, 1] * 100, way[:, 2]
    o = lambda z_, p_: np.stack([np.sin(np.radians(p_)), np.cos(np.radians(p_)), 0 * z_], -1)
    C = T.at(z, phi) + o(z, phi) * d[:, None]
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
    D = unit(np.gradient(C, axis=0))
    r = np.random.default_rng(6)
    n, m = b.R(120, 26), b.R(8, 2)
    t = np.linspace(0, l[-1], n + 1)
    at = lambda A: np.stack([np.interp(t, l, A[:, k]) for k in range(A.shape[1])], 1)
    c, dd, q = at(C), unit(at(D)), at(np.column_stack([z, phi, d]))
    N = unit(o(q[:, 0], q[:, 1]) - dd * (o(q[:, 0], q[:, 1]) * dd).sum(1, keepdims=True))
    B = np.cross(N, dd)
    x = np.linspace(-1, 1, m + 1)
    g = np.linspace(0, l[-1] * 9, 900)
    w0, w1 = (np.interp(t * 9 * 3, np.arange(400), r.uniform(-1, 1, 400)) for _ in range(2))
    bite = lambda w: .5 * SHEET * (1 + .035 * w - .20 * np.maximum(w - .55, 0))              # what the fire took from its edges
    half = np.where(x[None] < 0, bite(w0)[:, None], bite(w1)[:, None])
    P = c[:, None] + B[:, None] * (x[None] * half)[..., None]
    rel = np.sqrt(P[..., 0] ** 2 + (P[..., 1] - T.mid(P[..., 2])) ** 2)                     # the sheet follows the tail's round in its width too
    phi_ = np.degrees(np.arctan2(P[..., 0], P[..., 1] - T.mid(P[..., 2])))
    curl = .012 * np.abs(x[None]) ** 3 * ss(.012, .04, q[:, 2])[:, None]
    want = T.r(P[..., 2], phi_) + q[:, 2:3] + curl
    free = ss(l[-1] - .42, l[-1] - .05, t)[:, None]
    rel_ = want * (1 - free) + np.maximum(rel, want) * free
    P = np.stack([np.sin(np.radians(phi_)) * rel_, T.mid(P[..., 2]) + np.cos(np.radians(phi_)) * rel_, P[..., 2]], -1)
    e = ss(l[-1] - .16, l[-1], t)                                                            # its end curls up
    P = P + (N * (.030 * e ** 2)[:, None] - dd * (.020 * e ** 2)[:, None])[:, None]
    up = np.repeat(N[:, None], m + 1, 1)
    b.grid(P, "scroll", L.along(P[..., 2]), np.stack([np.repeat((t / (WHOLE * .92))[:, None], m + 1, 1), np.repeat((x[None] + 1) / 2, n + 1, 0)], -1), tag="scroll", up=up)
    if b.lod < 2:                                                                            # the back of the sheet where one sees it: at its free end
        k = np.flatnonzero(t > l[-1] - .55)
        b.grid(P[k] - N[k][:, None] * .003, "scroll", L.along(P[k][..., 2]), np.stack([np.repeat((t[k] / WHOLE + .37)[:, None], m + 1, 1), np.repeat((x[None] + 1) / 2, len(k), 0) * .02 + .10], -1), tag="scroll", up=-up[k])
    # the roll it came from, silver knobs at its ends
    j = L.along(np.array([WAY[0][0]]))[0]
    c0, a = c[0] + N[0] * .034 - dd[0] * .012, B[0]
    s = np.linspace(-1, 1, 3)
    R = .046
    e = np.linspace(0, 2 * math.pi, b.R(14, 5) + 1)
    u, v = N[0], dd[0]
    ring_ = lambda k, rr: c0 + a * k + (u * np.cos(e)[:, None] + v * np.sin(e)[:, None]) * rr
    b.grid(np.stack([ring_(k * SHEET * .5, R) for k in s]), "scroll", j, np.stack(np.meshgrid(s / 2 + .5, e / (2 * math.pi) * .12 + .3, indexing="ij"), -1)[..., ::-1], np.stack([c0 + a * k for k in s * SHEET * .5]), tag="roll")
    if b.lod < 3:
        for k in (-1, 1):
            b.grid(np.stack([ring_(k * SHEET * .5, R * f) for f in (1., .60, .28)]), "roll", j, np.stack(np.meshgrid(np.array([0, .5, 1.]), e / (2 * math.pi) * .2, indexing="ij"), -1)[..., ::-1], a * k, tag="roll")
            b.limb(np.stack([c0 + a * k * SHEET * .5 * f for f in (.98, 1.16, 1.22, 1.34, 1.42)]), lambda t_: np.interp(t_, [0, .4, .55, .8, 1], [.014, .014, .025, .025, .008]), "silver", j, b.R(9, 4), tag="roll")
    # the seal, on a ribbon that hangs from the roll
    if b.lod < 3:
        i = int(np.argmin(np.abs(t - .34)))
        W = L.along(c[i][2:3])[0]
        k = np.linspace(0, 2 * math.pi, b.R(16, 7) + 1)
        n_, u_, v_ = N[i], dd[i], B[i]
        f = lambda rr, h: c[i] + v_ * .02 + n_ * h + (u_ * np.cos(k)[:, None] + v_ * np.sin(k)[:, None]) * rr * (1 + .07 * np.sin(3 * k + 1) + .04 * np.sin(5 * k))[:, None]
        Q = np.stack([f(.060, .004), f(.058, .016), f(.046, .018), f(.040, .013), f(.0005, .013)])
        uv = np.stack([np.stack([.5 + .48 * rr * np.cos(k), .5 + .48 * rr * np.sin(k)], 1) for rr in (1, .97, .78, .67, .0)])
        b.grid(Q, "seal", W, uv, n_, tag="seal")
        for q_ in (-1, 1):
            p = c[i] + v_ * .02 + n_ * .006 + u_ * .03
            e_ = np.linspace(0, 1, b.R(5, 2) + 1)[:, None]
            line = p + (u_ * .20 + v_ * q_ * .07) * e_ + n_ * .012 * np.sin(e_ * 5)
            side = unit(np.cross(n_, u_ + v_ * q_ * .3)) * .019
            b.grid(np.stack([line - side, line + side], 1), "ribbon", W, np.stack(np.meshgrid(np.linspace(0, .5, len(line)), [0, 1], indexing="ij"), -1)[..., ::-1], tag="ribbon", up=np.broadcast_to(n_, (len(line) * 2, 3)))


# ------------------------------------------------------------------------------------------------ the candle
CANDLE = (-1.19, -4.)                                                                        # beside the roll of the chart, z and degrees round the back


def candle(b, L):
    """A stump of the mage's candle on its croup, in its own wax. Low: the rider's way ahead stays free."""
    T = L.trunk
    c, n, *_ = T.on(*CANDLE)
    n, j = unit(n), L.f.like(c)
    e = np.linspace(0, 2 * math.pi, b.R(22, 6) + 1)
    d = unit(n - X * .05 - Z * .06)                                                          # it leans a little
    k, H, R = c - n * .004, .098, .039
    turn = lambda rows, lay: b.grid(np.stack([k + d * h + (X * np.cos(e)[:, None] + np.cross(d, X) * np.sin(e)[:, None]) * (r_ * (1 + .04 * np.sin(3 * e + 9 * h) + .03 * np.sin(5 * e + 1)))[:, None] for r_, h in rows]), "wax", j,
                                    np.stack([np.stack([e / (2 * math.pi), 0 * e + v_], 1) for v_ in lay]), np.stack([k + d * h for r_, h in rows]) - d * .001, tag="candle")
    if b.lod < 2:
        turn(((R * 1.35, 0), (R * 1.10, .018), (R, .045), (R * .98, .078), (R * 1.04, H - .006), (R * .97, H), (R * .76, H - .005), (R * .50, H - .018), (.0005, H - .020)), (.02, .10, .22, .36, .42, .46, .50, .56, .62))
    else:
        turn(((R * 1.1, 0), (R, H), (.0005, H - .008)), (.02, .46, .62))
    if b.lod < 3:
        w = k + d * (H - .022)
        b.limb(spline([w, w + d * .018, w + d * .030 + X * .005 + Z * .004, w + d * .037 + X * .013 + Z * .008], b.R(6, 2) + 1), lambda t: np.interp(t, [0, .8, 1], [.0040, .0044, .0024]), "wick", j, 5, tag="wick")
        for a, long, w_ in ((.5, .060, .021), (1.9, .078, .024), (3.2, .050, .019), (4.3, .072, .023), (5.5, .056, .020)):      # what ran down it
            q = X * math.cos(a) + np.cross(d, X) * math.sin(a)
            h = np.linspace(0, 1, b.R(8, 3) + 1)
            P = k + d * (H - .002 - long * h)[:, None] + q * (R + .003 * h)[:, None]
            b.limb(P, lambda t: w_ * .42 * np.interp(t, [0, .3, .78, .92, 1], [.7, .60, .85, 1., .25]), "wax", j, 6, up=q, tag="candle")
    if b.lod < 2:                                                                            # and on over the skin
        pool(b, L)


def pool(b, L):
    """The puddle of wax it stands in, with a round rim."""
    T, n = L.trunk, b.R(34, 9)
    a = np.linspace(0, 2 * math.pi, n + 1)
    f = .100 * (1 + .12 * np.sin(2 * a + 1) + .13 * np.sin(5 * a + 2) + .06 * np.sin(8 * a))
    rows, K = [], (1., .985, .94, .84, .60, .25)
    for k, h in zip(K, (-.008, .004, .010, .014, .016, .017)):
        z = CANDLE[0] + k * f * np.cos(a)
        rows.append(T.at(z, CANDLE[1] + np.degrees(np.arctan2(k * f * np.sin(a) * 1.05, T.r(z, 0))), h))
    P = np.stack(rows)
    b.grid(P, "wax", L.f.skin(P.reshape(-1, 3)), np.stack([np.stack([.5 + .3 * k * np.cos(a), .5 + .3 * k * np.sin(a)], 1) for k in K]), Y, tag="wax")


# ------------------------------------------------------------------------------------------------ what is left of the plates
EDGE = curve([1.50, 1.60, 1.70, 1.80, 1.90, 2.00, 2.10, 2.20, 2.30], [34, 52, 58, 48, 42, 46, 56, 48, 24])


def surfaces(b, L):
    """name, side, plate, how much air, the joints it takes its weights from"""
    T, lin, out = L.trunk, np.linspace, []
    z = lin(1.34, .84, 17)
    wide = np.interp(z, [.84, 1.0, 1.15, 1.34], [58, 58, 52, 40])
    out.append(("neck", 1, Plate("neck", [[T.at(q, -w * u, 0) for q, w in zip(z, wide)] for u in lin(-1, 1, 37)], Y), .070, None))
    for s in (1, -1):
        k = "L" if s > 0 else "R"
        t = L.limb["thigh", k]
        out.append(("hip", s, Plate("hip", [t.at(q, lin(-64, 20, 13), 0) for q in lin(.17, .42, 11)], Y, s), .058, [f"thigh_{k}"]))
        t = L.limb["upper_arm", k]
        out.append(("upper", s, Plate("upper", [t.at(q, lin(-34, 46, 13), 0) for q in lin(.09, .31, 11)], Y, s), .052, [f"upper_arm_{k}"]))
        for n, h, p in (("forearm", lin(.05, .29, 11), lin(-10, 80, 15)), ("lower_leg", lin(.06, .31, 11), lin(-58, 38, 15))):
            t = L.limb[n, k]
            out.append(("under", s, Plate("under", [t.at(q, p, 0) for q in h], X * s, s), .024 if n == "forearm" else .034, [f"{n}_{k}"]))
    return out


def brow(L, u, v):
    """The mask: u from its right edge (0) over the ridge to the left (1), v from the nape (0) to the nose (1)."""
    z, t = 1.50 + .80 * np.asarray(v, float), np.asarray(u, float) * 2 - 1
    phi = np.abs(t) * EDGE(z)
    return L.trunk.at(z, np.sign(t) * phi, .012 + .012 * np.exp(-((z - 1.92) / .14) ** 2) * np.exp(-((phi - 34) / 9) ** 2))


def plates(b, L):
    r = np.random.default_rng(11)
    f = L.f
    sky_ = L.sky
    for name, s, pl, air, names in surfaces(b, L):
        if b.lod == 3:
            nu, nv = {"neck": (6, 2)}.get(name, (2, 1))
            A, B = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij")
            P = pl.S.at(A, B, air + (0 if name == "neck" else .045))                       # so coarse that it would sink into a round leg
            b.grid(P, name, f.skin(P.reshape(-1, 3), names), np.stack([A, B], -1), tag=name, up=pl.S.n(A, B))
            continue
        gone = set()
        if name == "neck":                                                                   # where the salamander glows the crystal didn't hold: only its outline is left, in light
            for k, (P, E) in enumerate(pl.C):
                m = cells.middle(P)
                q = np.vstack([m, (P + m) / 2, P * .8 + m * .2])
                w = pl.at(q)
                phi = np.degrees(np.arctan2(w[:, 0], w[:, 1] - L.trunk.mid(w[:, 2])))
                a = np.array([np.sign(p) * np.interp(abs(p), sky_.phi, sky_.arc[int(np.argmin(np.abs(sky_.zz - z_)))]) for p, z_ in zip(phi, w[:, 2])])
                if (sky_.free(w[:, 2], a) < .0).mean() > .30:
                    gone.add(k)
        moves = {}
        mid = pl.at(np.array([pl.w, pl.h]) * [.5, .5])
        for k, (P, E) in enumerate(pl.C):
            m = cells.middle(P)
            c, n = pl.at(m), pl.n(m)
            push = (c - mid) * .035
            moves[k] = mv = Move(c, n, air + r.uniform(-.006, .020), 5., r, push - n * (push @ n))
            j = f.like(c, names)
            lost(b, pl, k, j, mv, .0030) if k in gone else piece(b, pl, k, j, mv, seed=len(name) * 7 + (s < 0))
        for i, (q, along, across, pair) in enumerate(cells.held(name)):
            if pair[0] in gone or pair[1] in gone:
                continue
            c, n = pl.at(q), pl.n(q)
            c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
            sign(b, len(name) * 3 + i * 5 + (s < 0), c + n * .010, pl.at(q + across * .02) - pl.at(q - across * .02), n, .100 if name == "neck" else .075, f.like(pl.at(q), names))
    u, v = np.meshgrid(np.linspace(0, 1, 41), np.linspace(0, 1, 49), indexing="ij")
    pl = Plate("brow", brow(L, u, v), Y, flat=.06)
    j = b.w("head")
    if b.lod == 3:
        A, B = np.meshgrid(np.linspace(0, 1, 5), np.linspace(0, 1, 6), indexing="ij")
        b.grid(brow(L, A, B) + Y * .012, "brow", j, np.stack([A, B], -1), tag="brow", up=np.tile(Y, (30, 1)))
        return
    moves = {}
    for k, (P, E) in enumerate(pl.C):
        m = cells.middle(P)
        c, n = pl.at(m), pl.n(m)
        moves[k] = mv = Move(c, n, .006 + .020 * ss(.45, .05, m[1] / pl.h) + r.uniform(0, .004), 1.2, r)
        piece(b, pl, k, j, mv, thick=.011, bevel=.0032, seed=5)
    for i, (q, along, across, pair) in enumerate(cells.held("brow")):
        c, n = pl.at(q), pl.n(q)
        c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
        sign(b, 2 + i * 4, c + n * .006, pl.at(q + across * .02) - pl.at(q - across * .02), n, .066, j, .0040)


def gills(b, L):
    """The gills of its youth, grown again out of crystal: three feathers on each side of the neck, a silver stem and splinters that stand off it by themselves."""
    T, f = L.trunk, L.f
    for s in (1, -1):
        for i, (z, phi, long) in enumerate(((1.50, 44, .27), (1.52, 68, .33), (1.50, 93, .26))):
            c, n, *_ = T.on(z, s * phi)
            j = b.w("head")
            round_ = unit(np.cross(n, -Z))
            n = unit(n + round_ * s * (-.30, 0, .22)[i])                              # spread like a hand
            t = np.linspace(0, 1, 25)
            a = np.radians(4 + 52 * t ** .8)
            way = np.r_[0, np.cumsum((t[1] - t[0]) * np.ones(24))]
            step = n * np.cos(a)[:, None] - Z * np.sin(a)[:, None]
            P = c - n * .012 + np.cumsum(step, 0) * long / 25
            D = unit(np.gradient(P, axis=0))
            at = lambda A, k: np.array([np.interp(k, way, A[:, q]) for q in range(3)])
            if b.lod == 3:
                crystal(b, at(P, .30), at(D, .5), round_, long * .75, .11, j, "gill", tag="gill")
                continue
            b.limb(P[::(3, 6, 12)[b.lod]], lambda q: (1, 1.2, 1.8)[b.lod] * np.interp(q, [0, .1, 1], [.0115, .0085, .0034]), "silver", j, (6, 4, 3)[b.lod], up=round_, tag="gill")
            m = (7, 4, 2)[b.lod]
            for k in range(m):
                q = .14 + .74 * k / (m - 1)
                o, d = at(P, q), unit(at(D, q))
                r = long * .40 * math.sin(math.pi * (.30 + .58 * q)) * (1, 1.05, 1.25)[b.lod]
                for e in (-1, 1):
                    g = unit(d * .62 + round_ * e * .78)
                    crystal(b, o + g * (.016 + r * .16), g, np.cross(g, np.cross(d, round_)), r, .026 * (1, 1.5, 2.6)[b.lod] * (.75 + .5 * math.sin(math.pi * q)), j, "gill", thick=.55, back=.16, tag="gill")
            crystal(b, at(P, 1.) + at(D, 1.) * .012, at(D, 1.), round_, long * .30, .028 * (1, 1.3, 2.2)[b.lod], j, "gill", back=.10, tag="gill")


def stuck(b, L):
    """Pages that stuck to its wet skin."""
    if b.lod == 3:
        return
    sky_ = L.sky
    for i, (z, a, h, turn, k) in enumerate(((-.80, -.66, .27, 24, 1), (-1.02, .22, .25, -32, 2), (.98, -.02, .22, 16, 0), (-2.36, .52, .22, 40, 3))):
        w = h * .70
        n = b.R(6, 2)
        u, v = np.meshgrid(np.linspace(-1, 1, n + 1), np.linspace(-1, 1, n + 1), indexing="ij")
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        x, y = u * w / 2, v * h / 2
        lift = .007 + .055 * ss(.9, 2.0, u * (-1) ** i + v) + .004 * np.sin(u * 5 + i) * np.cos(v * 4)
        P = sky_.at(z + x * s + y * c, a + x * c - y * s, lift + (0, .003, .008, 0)[b.lod])
        b.grid(P, f"sheet{k}", L.f.skin(P), np.stack([(u + 1) / 2, (1 - v) / 2], -1), soft=True, tag="page", up=np.broadcast_to(Y, P.shape) if abs(a) < .4 else np.broadcast_to(X * np.sign(a) + Y * .3, P.shape))


def build(b, flesh):
    L = Lay(flesh)
    L.along, L.sky = Along(L), Sky(L.trunk, flesh)
    sky(b, L)
    scroll(b, L)
    plates(b, L)
    gills(b, L)
    candle(b, L)
    stuck(b, L)
    ring(b, L, 1.24, .82, .650, 14, 82, 6, .080, flesh.like([0, 1.1, 1.24], NECK), "tile_a")
    return L
