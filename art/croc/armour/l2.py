# SPDX-License-Identifier: MIT
"""Spellbound Barding on the crocodile: its backbone is the spine of the book. The great book lies open behind the saddle, its two covers raised, single leaves standing apart between them and one just turning; the loose pages run on along the
tail as a crest and fly out behind it. What is left of the crystal armor hangs round the animal in the air, a hand's breadth off the skin, held across the cracks by signs of light. A close mask; a ring round the neck, open below, so that
nothing goes into the ground when it lies low; and the arch-mage's reading glasses, which nobody dared to take away from it.

Everything is stiff and goes with the joints under it. Nothing here moves by itself."""
import math

import numpy as np

from .l2_break import REAL, cells
from .l2_sheet import SOFT, WHOLE  # noqa: F401  (the writer asks for SOFT here; WHOLE = metres of a band once round)
from .shapes import Skin, X, Y, Z, curve, lerp, spline, ss, unit
from .t4 import EDGE, LIMBS, NAPE, NOSE, PARTS, Lay  # noqa: F401



def spin(axis, deg):
    x, y, z = unit(axis)
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    k = 1 - c
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])


# ------------------------------------------------------------------------------------------------ a broken plate in the air
class Plate:
    """A surface (a net of points n x m, out = a place inside it for each row, or one way for all) with its cracks. Places on it are given in the painter's metres."""

    def __init__(s, name, P, out, side=1, flat=.45):
        s.name, s.side, s.flat = name, side, flat
        s.S = Skin(np.asarray(P, float), None, out)
        s.w, s.h = cells.SIZE[name]
        s.C, s.cracks = cells.fracture(name)
        s.lost, s.china = cells.special(name, s.C)
        s.k = REAL[name]

    def at(s, q, d=0.):
        q = np.asarray(q, float)
        return s.S.at(q[..., 0] / s.w, q[..., 1] / s.h, d)

    def n(s, q):
        q = np.asarray(q, float)
        return s.S.n(q[..., 0] / s.w, q[..., 1] / s.h)


class Move:
    """From its place in the whole plate to where a piece hovers now."""

    def __init__(s, c, n, air, tilt, r, push=0.):
        s.c, s.turn, s.go = c, spin(unit(r.normal(0, 1, 3)), r.uniform(-1, 1) * tilt), n * air + push

    def __call__(s, P):
        return s.c + (np.asarray(P, float) - s.c) @ s.turn.T + s.go


def piece(b, pl, k, joint, mv, thick=.015, bevel=.0040, seed=0, tag=None):
    """Piece k as a slab: a bevelled face, broken sides, a back."""
    P, E = pl.C[k]
    K, g, tag = pl.k, cells.gap(pl.name), tag or pl.name
    A, B = cells.inset(P, E, g), cells.inset(P, E, g + bevel * K, bevel * K)
    if A is None or B is None:
        return
    r, m, size = np.random.default_rng(seed * 1000 + k), cells.middle(P), math.sqrt(cells.area(P)) / K
    step = (.040 if pl.flat > .3 else .032, .10 if pl.flat > .3 else .075, .5 if pl.flat > .3 else .14, 9.)[b.lod]
    c, nr, n = pl.at(m), pl.n(m), len(P)
    level = lambda q: q - nr * (((q - c) @ nr) * pl.flat)[:, None]                          # cut, not hammered: each piece is a little flatter than the plate was and mirrors the sky in its own way
    top, sides = [], []
    for i in range(n):
        j = (i + 1) % n
        t = np.linspace(0, 1, max(1, int(round(np.linalg.norm(P[j] - P[i]) / K / step))) + 1)[:, None]
        a, q = A[i] + (A[j] - A[i]) * t, B[i] + (B[j] - B[i]) * t
        if b.lod == 0 and not E[i] and len(t) > 2:                                           # the break is chipped
            chip = np.abs(r.normal(0, 1, len(t))) * .0075 * K
            chip[[0, -1]] = 0
            q = q + (m - q) / np.maximum(np.linalg.norm(m - q, axis=1, keepdims=True), 1e-9) * chip[:, None]
        top.append(q[:-1])
        sides.append((a, q))
    Q = np.vstack(top)
    Q = np.vstack([Q, Q[:1]])
    wide = size * (1.5 if pl.flat < .3 else 1)
    rings = np.array([1., .52, 0.]) if b.lod < 2 and wide < .30 else np.linspace(1, 0, (7, 5, 3)[b.lod]) if pl.flat < .3 else np.array([1., .5, 0.])[[0, 2] if b.lod == 2 else [0, 1, 2]]
    U = m + (Q - m)[None] * rings[:, None, None]
    F = np.array([mv(level(pl.at(u))) for u in U])
    up = mv.turn @ nr
    b.grid(F, pl.name, joint, U / [pl.w, pl.h], up, tag=tag)
    if b.lod > 1:
        return
    far = r.random()
    low_all = []
    for i, (a, q) in enumerate(sides):                                                      # bevel, then the side: silver where it is the plate's own edge, a break where not
        rim = level(pl.at(a)) - nr * bevel
        o = unit(mv.turn @ (rim.mean(0) - c - nr * ((rim.mean(0) - c) @ nr)))
        if b.lod == 0:
            b.grid(np.stack([mv(rim), mv(level(pl.at(q)))], 1), pl.name, joint, np.stack([a, q], 1) / [pl.w, pl.h], up + o, tag=tag)
        else:
            rim = level(pl.at(q))
        l = far + np.r_[0, np.cumsum(np.linalg.norm(np.diff(rim, axis=0), axis=1))] / WHOLE
        far = l[-1]
        low = level(pl.at(m + (a - m) * (1 - .010 / max(size, .03)))) - nr * thick
        name, v0, v1 = ("edge", .1, .9) if E[i] else ("break", .04, .56)
        if b.lod == 0 and not E[i] and len(a) > 2:                                           # it is not one flat cut: a step runs along the middle of it
            w = np.ones(len(a))
            w[[0, -1]] = 0
            half = (rim + low) / 2 + ((rim - c) * r.normal(0, .014, (len(a), 1)) + nr * r.normal(0, .0025, (len(a), 1))) * w[:, None]
            vm = (v0 + v1) / 2
            b.grid(np.stack([mv(rim), mv(half)], 1), name, joint, np.stack([np.stack([l, 0 * l + v0], 1), np.stack([l, 0 * l + vm], 1)], 1), o, tag=tag)
            b.grid(np.stack([mv(half), mv(low)], 1), name, joint, np.stack([np.stack([l, 0 * l + vm], 1), np.stack([l, 0 * l + v1], 1)], 1), o, tag=tag)
        else:
            b.grid(np.stack([mv(rim), mv(low)], 1), name, joint, np.stack([np.stack([l, 0 * l + v0], 1), np.stack([l, 0 * l + v1], 1)], 1), o, tag=tag)
        low_all.append(low[:-1])
    if b.lod == 0:
        L = np.vstack(low_all)
        L = np.vstack([L, L[:1]])
        w = (L - c) @ np.stack([unit(np.cross(nr, Y + .1 * Z)), unit(np.cross(nr, np.cross(nr, Y + .1 * Z)))], 1)
        w = .5 + w * (.48 / np.abs(w).max())
        b.grid(mv(np.stack([L, np.repeat(L.mean(0)[None], len(L), 0)]).reshape(-1, 3)).reshape(2, len(L), 3), "inside", joint, np.stack([w, 0 * w + .5]), -up, tag=tag)


def lost(b, pl, k, joint, mv, r=.0024):
    """A piece that is gone: only its edge, dashed in light where it was."""
    if b.lod > 1:
        return
    P, E = pl.C[k]
    a = cells.inset(P, E, cells.gap(pl.name) + .007, .004)
    if a is None:
        return
    for i in range(len(a)):
        q, z = a[i], a[(i + 1) % len(a)]
        n = max(1, int(round(np.linalg.norm(z - q) / .050)))
        for j in range(n):
            t = (j + np.array([0. if j == 0 else .16, 1. if j == n - 1 else .84])) / n
            thread(b, mv(pl.at(q + (z - q) * t[:, None])), r, joint)


def thread(b, P, r, joint, isl="light", sides=3):
    if b.lod < 2:
        b.limb(P, lambda a: 0 * a + r, isl, joint, sides, up=[.3, .8, .5], tag="light")


def sign(b, k, c, across, n, size, joint, r=.0052, isl="rune"):
    """Sign k standing up from the direction n, its upright along `across`: over a crack it grips both sides."""
    if b.lod > 1:
        return
    n = unit(n)
    up = unit(across - n * (np.asarray(across, float) @ n))
    side = np.cross(up, n)
    for q in cells.SIGNS[k % 12]:
        q = q if b.lod == 0 or len(q) < 6 else q[np.unique(np.linspace(0, len(q) - 1, 5).astype(int))]
        P = np.asarray(c, float) + (side * q[:, :1] + up * q[:, 1:]) * size
        d = unit(np.gradient(P, axis=0))
        w = np.cross(n, d) * r
        l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))] / WHOLE
        uv = lambda *v: np.stack([np.stack([l, 0 * l + x], 1) for x in v], 1)
        if b.lod:
            b.grid(np.stack([P - w, P + w], 1), isl, joint, uv(.2, .8), n, tag="sign")
        else:
            b.grid(np.stack([P - w, P + n * r * 1.2, P + w], 1), isl, joint, uv(.1, .5, .9), n, tag="sign")


def crystal(b, c, d, flat, long, w, joint, isl="quill", thick=.45, back=.22, tag="crystal"):
    """A long cut stone: from a short point behind c to a long one along d; flat = which way it is broad."""
    c, d = np.asarray(c, float), unit(d)
    f = np.asarray(flat, float)
    f = unit(f - d * (f @ d))
    h = np.cross(d, f)
    if b.lod == 3:
        b.grid(np.array([[c - d * long * back, c + f * w / 2], [c - f * w / 2, c + d * long]]), isl, joint, np.array([[[.5, 0], [1, .25]], [[0, .25], [.5, 1]]]), h, tag=tag)
        return
    ring = lambda q, k: np.array([q + f * w / 2 * k, q + h * w * thick / 2 * k, q - f * w / 2 * k, q - h * w * thick / 2 * k, q + f * w / 2 * k])
    P = np.stack([ring(c - d * long * back, .02), ring(c, 1.), ring(c + d * long * .30, .86), ring(c + d * long, .02)] if b.lod == 0 else [ring(c - d * long * back, .02), ring(c + d * long * .08, 1.), ring(c + d * long, .02)], 1)
    v = np.array([0, .20, .42, 1.] if b.lod == 0 else [0, .25, 1.])
    u = np.array([1, .5, 0, .5, 1.])
    for i in range(4):                                                                       # every face its own light
        b.grid(P[i:i + 2], isl, joint, np.stack(np.meshgrid(u[i:i + 2], v, indexing="ij"), -1), P[i:i + 2].mean((0, 1)) - (c + d * long * .2), tag=tag)


# ------------------------------------------------------------------------------------------------ the plates on this animal
def surfaces(b, L):
    """name, side, plate, how much air, the joints it takes its weights from"""
    T = L.trunk
    lin, out = np.linspace, []
    a = np.radians
    axis = lambda z: np.stack([0 * z, T.mid(z), z], -1)
    # where there is room: measured over the skin in all 90 clips (the hips and what lies beside the shoulders belong to the legs)
    U = lin(-1, 1, 41)                                                                       # over the neck: from its left to its right, seen from the saddle; v from ahead to behind
    z = lin(1.63, 1.05, 19)
    wide = np.interp(z, [1.05, 1.16, 1.22, 1.32, 1.63], [47, 54, 63, 82, 84])
    out.append(("nape", 1, Plate("nape", [[T.at(q, -w * u, 0) for q, w in zip(z, wide)] for u in U], Y), .062, None))
    for s in (1, -1):
        z = lin(-.07, -.74, 25)                                                              # it rises towards the hip
        out.append(("flank", s, Plate("flank", [T.at(q, s * lin(33, np.interp(-q, [.07, .42, .56, .74], [87, 88, 72, 55]), 11), 0) for q in z], axis(z), s), .070, None))
        z = lin(-1.70, -2.78, 31)                                                            # on the root of the tail deep, above the hind feet only a band
        out.append(("tail", s, Plate("tail", [T.at(q, s * lin(np.interp(q, [-2.7, -1.5], [20, 30]), np.interp(-q, [1.70, 2.16, 2.36, 2.55, 2.78], [100, 106, 74, 58, 60]), 13), 0) for q in z], axis(z), s), .050, None))
        z = lin(-2.88, -3.92, 31)
        out.append(("tip", s, Plate("tip", [T.at(q, s * lin(24, np.interp(-q, [2.88, 3.06, 3.9], [80, 132, 140]), 11), 0) for q in z], axis(z), s), .042, None))
        k = "L" if s > 0 else "R"
        t = L.limb["thigh", k]
        h = lin(.10, .28, 11)                                                                # where the hip leaves the most room in the gallop
        out.append(("thigh", s, Plate("thigh", [t.at(q, lin(-80, -18, 13), 0) for q in h], Y, s), .086, [f"thigh_{k}"]))
        t = L.limb["upper_arm", k]
        h = lin(.10, .35, 11)
        out.append(("arm", s, Plate("arm", [t.at(q, lin(88, 22, 13), 0) for q in h], Y * .6 + Z * .8, s), .062, [f"upper_arm_{k}"]))
        for n, h, p in (("forearm", lin(.05, .31, 11), lin(-50, 62, 15)), ("lower_leg", lin(.06, .40, 11), lin(-82, 24, 15))):
            t = L.limb[n, k]
            out.append(("shin", s, Plate("shin", [t.at(q, p, 0) for q in h], X * s, s), .038, [f"{n}_{k}"]))
    return out


def face(L, u, v):
    """The mask: u from its right edge (0) over the ridge to the left (1), v from the nape (0) to the nose (1). It lies close, with a low brow over the eyes."""
    z, t = NAPE + (NOSE - NAPE) * np.asarray(v, float), np.asarray(u, float) * 2 - 1
    phi = np.abs(t) * EDGE(z)
    brow = .018 * np.exp(-((z - 2.27) / .16) ** 2) * np.exp(-((phi - 36) / 9) ** 2)
    keel = .010 * np.exp(-(phi / 9) ** 2) * ss(1.8, 2.2, z) * ss(NOSE, 3.0, z)
    return L.trunk.at(z, np.sign(t) * phi, .012 + brow + keel)


def plates(b, L):
    r = np.random.default_rng(11)
    f = L.f
    for name, s, pl, air, names in surfaces(b, L):
        flesh = np.linspace(0, 1, 7)
        if b.lod == 3:                                                                       # from far away: the whole plate in one
            S = Skin(pl.S.P, None, pl.S.P.mean((0, 1)) - pl.S.N.mean((0, 1)))
            S.N = pl.S.N
            nu, nv = {"nape": (6, 2), "flank": (2, 1), "tail": (3, 2), "tip": (3, 1)}.get(name, (2, 1))
            A, B = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij")
            P = S.at(A, B, air)
            b.grid(P, name, f.skin(P.reshape(-1, 3), names), np.stack([A, B], -1), tag=name, up=S.n(A, B))
            continue
        moves = {}
        for k, (P, E) in enumerate(pl.C):
            m = cells.middle(P)
            c, n = pl.at(m), pl.n(m)
            mid = pl.at(np.array([pl.w, pl.h]) * [.5, .5])
            push = (c - mid) * (.05 if len(pl.C) > 5 else .03)
            moves[k] = mv = Move(c, n, air + r.uniform(-.008, .024), 5.5 if name != "tip" else 4., r, push - n * (push @ n))
            j = f.like(c, names)
            if k in pl.lost:
                lost(b, pl, k, j, mv)
            else:
                piece(b, pl, k, j, mv, seed=len(name) * 7 + (s < 0))
        for i, (q, along, across, pair) in enumerate(cells.held(name)):                      # a sign grips across a crack
            c, n = pl.at(q), pl.n(q)
            c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
            w = pl.at(q + across * .02) - pl.at(q - across * .02)
            sign(b, len(name) * 3 + i * 5 + (s < 0), c + n * .010, w, n, .105 if name in ("nape", "flank", "tail") else .075, f.like(pl.at(q), names))
    # the mask
    u, v = np.meshgrid(np.linspace(0, 1, 49), np.linspace(0, 1, 61), indexing="ij")
    pl = Plate("face", face(L, u, v), Y, flat=.06)
    j = b.w("head")
    if b.lod == 3:
        A, B = np.meshgrid(np.linspace(0, 1, 5), np.linspace(0, 1, 7), indexing="ij")
        b.grid(face(L, A, B) + Y * .012, "face", j, np.stack([A, B], -1), tag="face", up=np.tile(Y, (35, 1)))
        return
    moves = {}
    for k, (P, E) in enumerate(pl.C):
        m = cells.middle(P)
        c, n = pl.at(m), pl.n(m)
        back = ss(.55, .05, m[1] / pl.h)                                                    # towards the nape the pieces come loose, one after the other
        moves[k] = mv = Move(c, n, (.006 if k not in pl.lost else .034) + .034 * back + r.uniform(0, .004), .8 + 1.8 * back, r)
        lost(b, pl, k, j, mv) if k in pl.lost else piece(b, pl, k, j, mv, thick=.011, bevel=.0032, seed=5)
    for i, (q, along, across, pair) in enumerate(cells.held("face")):
        c, n = pl.at(q), pl.n(q)
        c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
        sign(b, 2 + i * 4, c + n * .006, pl.at(q + across * .02) - pl.at(q - across * .02), n, .066, j, .0040)


def splinters(b, L):
    """What broke off: the wake behind the mask, in two rows down the neck, and crumbs that hang where the blow fell."""
    T, f, r = L.trunk, L.f, np.random.default_rng(4)
    for s in (1, -1):
        for i in range(6):
            z = 2.04 - i * .082 + .02 * (s < 0)
            phi = (52, 60, 46, 66, 52, 60)[i]
            p, q = T.at(z, s * phi, .046 + .008 * i), T.at(z - .22 - .012 * i, s * (phi + 2), .080 + .014 * i)
            _, n, *_ = T.on(z, s * phi)
            crystal(b, p, q - p, np.cross(q - p, n), (.17, .20, .25, .22, .27, .24)[i], (.034, .038, .044, .040, .046, .042)[i], f.like((p + q) / 2) if i > 2 else b.w("head"), tag="wake")
    if b.lod > 1:
        return
    for z, phi, d, k in ((1.30, -60, .16, .06), (1.40, -72, .14, .045), (1.18, -50, .19, .05), (1.48, -48, .15, .038), (-.82, 38, .12, .05), (-.90, 31, .14, .038), (-.82, -40, .13, .055), (-.92, -30, .12, .040), (-2.05, 52, .13, .05), (-2.16, 66, .15, .038),
                         (-2.05, -52, .13, .042), (-2.18, -70, .15, .052), (-3.50, 80, .11, .038), (-3.52, -76, .11, .034), (-2.83, 40, .10, .042), (-2.84, -46, .10, .040)):
        c = T.at(z, phi, d)
        crystal(b, c, r.normal(0, 1, 3), r.normal(0, 1, 3), k, k * .55, f.like(T.at(z, phi)), thick=.6, back=.6, tag="crumb")


# ------------------------------------------------------------------------------------------------ the rings
def ring(b, L, z, y, R, lean, span, n, high, joint, isl, word=0, gone=()):
    """Tiles on a round that is open below; lean: how far its top leans back (degrees)."""
    A = spin(X, -lean)
    c = np.array([0, y, z])
    pitch = 2 * span / n
    for i in range(n):
        a0, a1 = np.radians(-span + pitch * (i + .045)), np.radians(-span + pitch * (i + .955))
        a = np.linspace(a0, a1, (4, 3, 2, 2)[b.lod])
        o = np.sin(a)[:, None] * X + np.cos(a)[:, None] * Y
        t = 11                                                                               # its face turned a little back, to the one who rides behind it
        out, wide = o * math.cos(math.radians(t)) - Z * math.sin(math.radians(t)), Z * math.cos(math.radians(t)) + o * math.sin(math.radians(t))
        go = lambda P: c + P @ A.T
        top = [go(o * R + wide * high * k) for k in (-.5, .5)]
        low = [go(o * R - out * .014 + wide * high * k * .94) for k in (-.5, .5)]
        u = np.linspace(0, 1, len(a))
        if i in gone:
            if b.lod < 2:
                for q in (top[0], top[1], np.stack([top[0][0], top[1][0]]), np.stack([top[0][-1], top[1][-1]])):
                    P = spline(q, 7) if len(q) > 2 else q[0] + (q[1] - q[0]) * np.linspace(0, 1, 3)[:, None]
                    for k in range(0, len(P) - 1, 2):
                        thread(b, P[k:k + 2], .0022, joint)
            continue
        uv = lambda v0, v1: np.stack([np.stack([1 - u, 0 * u + v0], 1), np.stack([1 - u, 0 * u + v1], 1)], 1)
        b.grid(np.stack(top, 1), isl, joint, uv(1, 0), (out @ A.T)[len(a) // 2], tag="ring")
        if b.lod < 3:
            b.grid(np.stack(low, 1), isl, joint, uv(1, 0), -(out @ A.T)[len(a) // 2], tag="ring")
        if b.lod < 2:
            for k in (0, 1):
                b.grid(np.stack([top[k], low[k]], 1), "silver", joint, uv(.3, .5), (wide @ A.T)[0] * (k * 2 - 1), tag="ring")
            for k in (0, -1):
                b.grid(np.array([[top[0][k], top[1][k]], [low[0][k], low[1][k]]]), "silver", joint, None, go(o[k:][:1] * R)[0] - go(o[len(a) // 2][None] * R)[0], tag="ring")
        if i < n - 1 and b.lod < 3:                                                          # between two tiles a small stone, point outwards
            m = math.radians(-span + pitch * (i + 1))
            d = (np.sin(m) * X + np.cos(m) * Y)
            crystal(b, go((d * (R + .004))[None])[0], d @ A.T, Z @ A.T, high * 1.05, high * .42, joint, thick=.7, back=.55, tag="ring")


# ------------------------------------------------------------------------------------------------ the great book
HALF, WIDE, ROOT = .52, .70, .055                                                           # half its height along the back, how wide a cover is, half the breadth of its spine
TILT = {1: 17., -1: 9.}                                                                     # how far each cover is raised over the level
THICK = {1: .070, -1: .052}                                                                 # the pages lying on each cover


def book(b, L):
    f = L.f
    j = f.like([0, 1.25, -1.0])
    M = spin(Y, 9.) @ spin(Z, -5.) @ spin(X, -10.)                                           # it lies a little crooked and falls with the back
    c = np.array([.0, float(np.interp(-.95, [-1.2, -.8], [1.245, 1.300])) + .095, -.98])
    go = lambda P: c + np.asarray(P, float) @ M.T
    r = np.random.default_rng(21)
    zs = lambda n, k=1.: np.linspace(HALF * k, -HALF * k, b.R(n, 1) + 1)                     # from the head of the page to its foot: ahead is up
    out = lambda v: M @ np.asarray(v, float)

    def sheet(cross, z, isl, uv, way, tag, weights=j):
        """cross(z) -> points (n, 2) of its cross-section, x to the left, y up"""
        P = np.array([[(x, y, q) for x, y in cross(q)] for q in z])
        n = P.shape[1]
        b.grid(go(P.reshape(-1, 3)).reshape(P.shape), isl, weights, uv(len(z), n), out(way) if way is not None else None, tag=tag)
    down = lambda u0, u1: lambda n, m: np.stack([np.tile(np.linspace(u0, u1, m), (n, 1)), np.tile(np.linspace(0, 1, n)[:, None], (1, m))], -1)

    # ---- its spine, with five raised bands of silver
    a = np.radians(np.linspace(-72, 72, b.R(7, 2) + 1))
    under = lambda d: [(math.sin(q) * (ROOT + .006 + d), .036 - math.cos(q) * (.050 + d)) for q in a]
    sheet(lambda z: under(0), zs(1), "spine", down(0, 1), [0, -1, 0], "book")
    if b.lod < 3:
        sheet(lambda z: under(-.012), zs(1), "inside", down(0, 1), [0, 1, 0], "book")
    if b.lod < 2:
        for q in np.linspace(-.80, .80, 5):
            P = np.array([(x, y, q * HALF) for x, y in under(.004)])
            b.limb(go(P), lambda t: 0 * t + .0125, "silver", j, 6, up=out(Z), tag="book")
    # ---- the two covers, raised, with corners of silver
    for s in (1, -1):
        e = math.radians(TILT[s])
        warp = lambda q, z: .020 * (q / WIDE) ** 2 * (1 + .5 * z / HALF * s)
        d, n = np.array([s * math.cos(e), math.sin(e)]), np.array([-s * math.sin(e), math.cos(e)])
        root = np.array([s * ROOT, .030])
        at = lambda q, h, z: root + d * q + n * (h + warp(q, z))
        k = np.linspace(0, 1, b.R(5, 1) + 1)
        sheet(lambda z: [at(q * WIDE, -.024, z) for q in k], zs(4, 1.035), "cover", down(0, 1), [n[0] * -1, -n[1], 0], "cover")
        sheet(lambda z: [at(q * WIDE, 0, z) for q in k], zs(4, 1.035), "inside", down(.05, .95), [n[0], n[1], 0], "cover")
        if b.lod < 3:                                                                        # its edges
            z = zs(4, 1.035)
            b.grid(go([[(*at(WIDE, h, q), q) for h in (-.024, 0)] for q in z]), "silver", j, None, out([d[0], d[1], 0]), tag="cover")
            for q, o in ((z[0], 1), (z[-1], -1)):
                b.grid(go([[(*at(x * WIDE, h, q), q) for h in (-.024, 0)] for x in k]), "silver", j, None, out([0, 0, o]), tag="cover")
        if b.lod < 3:
            for o in (1, -1):                                                                # a corner: silver over both sides, cut slantwise
                g, l = lambda x, y, h: go([(*at(WIDE + .006 - x, h, o * (HALF * 1.035 + .006 - y)), o * (HALF * 1.035 + .006 - y))])[0], .150
                for h, w in ((-.030, -1), (.006, 1)):
                    b.grid(np.array([[g(0, 0, h), g(0, l, h)], [g(l, 0, h), g(l * .42, l * .42, h)]]), "silver", j, None, w * out([n[0], n[1], 0]), tag="corner")
                b.grid(np.array([[g(0, 0, h), g(0, l, h)] for h in (-.030, .006)]), "silver", j, None, out([d[0], d[1], 0]), tag="corner")
                b.grid(np.array([[g(0, 0, h), g(l, 0, h)] for h in (-.030, .006)]), "silver", j, None, out([0, 0, o]), tag="corner")
                if b.lod == 0:
                    q = g(.052, .052, -.030)
                    b.gem_(q, -out([n[0], n[1], 0]), .024, j) if hasattr(b, "gem_") else stud(b, q, -out([n[0], n[1], 0]), .024, j)
            if b.lod == 0:
                stud(b, go([(*at(WIDE * .5, -.026, 0), 0)])[0], -out([n[0], n[1], 0]), .034, j)
        # ---- the pages that lie on it: they rise out of the fold and slope to their edge
        T = THICK[s]
        prof = lambda q: T * (.55 + .45 * ss(0, .16, q)) * (1 - .16 * ss(.35, .66, q)) + .010 * np.sin(q * 9) * ss(0, .2, q)
        k = np.linspace(0, .655, b.R(9, 2) + 1)
        lift = lambda q, z: .040 * ss(.42, .66, q) * ss(.2, 1., (z if s > 0 else -z) / HALF)  # one corner has come up
        page = lambda z: [at(q, prof(q) + lift(q, z), z) for q in k]
        name = "page_l" if s > 0 else "page_r"
        u = (1 - k / .655) if s > 0 else k / .655
        z = zs(6, .965)
        P = np.array([[(*p, q) for p in page(q)] for q in z])
        b.grid(go(P.reshape(-1, 3)).reshape(P.shape), name, j, np.stack([np.tile(u, (len(z), 1)), np.tile(np.linspace(0, 1, len(z))[:, None], (1, len(k)))], -1), out([n[0], n[1], 0]), tag="pages")
        if b.lod < 3:
            low = np.array([[(*at(min(q + .012, .667), 0, x), x) for q in k] for x in z])
            l = np.linspace(0, .5, len(z))
            b.grid(go(np.stack([P[:, -1], low[:, -1]], 1).reshape(-1, 3)).reshape(-1, 2, 3), "pages", j, np.stack([np.stack([l, 0 * l], 1), np.stack([l, 0 * l + 1], 1)], 1), out([d[0], d[1], 0]), tag="pages")
            l = np.linspace(0, .32, len(k))
            for q, o in ((0, 1), (-1, -1)):
                b.grid(go(np.stack([P[q], low[q]], 1).reshape(-1, 3)).reshape(-1, 2, 3), "pages", j, np.stack([np.stack([l, 0 * l], 1), np.stack([l, 0 * l + 1], 1)], 1), out([0, 0, o]), tag="pages")
    # ---- a line of light down in the fold
    if b.lod < 3:
        P = go([(.012, .072, z) for z in np.linspace(HALF * .96, -HALF * .96, b.R(6, 1) + 1)])
        b.limb(P, lambda t: 0 * t + .011, "light", j, 4, up=out(Y), tag="light")
    # ---- the single leaves: each at its own angle (degrees from upright, positive to the left), bent by its own weight, no two of one length
    #        at the fold, at its edge, how much more at its head than at its foot, how long, torn, corner that hangs
    LEAF = ((56, 68, 9, .61, 0, 0, .012), (46, 53, -20, .640, .05, 1, -.030), (35, 41, 24, .60, .19, 0, .020), (26, 30, -19, .655, 0, 0, .055), (15, 16, 26, .56, .07, 1, -.050), (5, 10, -20, .640, .03, 0, .030), (-4, -92, 50, .67, 0, 0, .0),
            (-14, -21, -26, .650, .04, 0, -.055), (-27, -33, 20, .575, .23, 0, .030), (-40, -50, -16, .64, 0, 1, .0), (-55, -69, 8, .61, .05, 0, -.012))
    pick = {0: range(11), 1: range(11), 2: (0, 2, 3, 5, 6, 8, 9), 3: (1, 3, 6, 9)}[b.lod]
    for i in pick:
        a0, a1, twist, long, torn, corner, dz = LEAF[i]
        turning = abs(a1) > 80
        ns, z = np.linspace(0, 1, b.R(12 if turning else 7, 2) + 1), zs(10 if torn else 7, .95)
        rag = np.interp(z, np.linspace(-HALF, HALF, 15), r.uniform(0, 1, 15)) * ss(.0, .5, (z / HALF + 1) / 2 if i % 2 else (1 - z / HALF) / 2) if torn else 0 * z
        if torn and b.lod == 0:
            rag = rag * (.75 + .5 * (np.arange(len(z)) % 2))
        P, uv = np.zeros((len(z), len(ns), 3)), np.zeros((len(z), len(ns), 2))
        for m, q in enumerate(z):
            t = (q / HALF + 1) / 2                                                           # 1 at its head (ahead), 0 at its foot
            full = long * (1 - torn * 1.6 * float(rag[m]))
            s = np.linspace(0, 1, 25)
            ease = s ** 1.15 if not turning else ss(.12, .92, s)
            ang = np.radians(a0 + (a1 + twist * (t - .5) * 2 - a0) * ease + (-46 * np.sign(a1 or 1) * -1) * corner * ss(.62, 1., s) * ss(.55, 1., t if i % 2 else 1 - t))
            step = full / 24
            x, y = np.r_[0, np.cumsum(np.sin((ang[1:] + ang[:-1]) / 2) * step)], np.r_[0, np.cumsum(np.cos((ang[1:] + ang[:-1]) / 2) * step)]
            wave = .008 * np.sin(q * 11 + i * 2) * s
            P[m] = np.stack([.0016 * (5 - i) * 2 + np.interp(ns, s, x + wave), .058 + np.interp(ns, s, y), q + dz * ns], 1)
            uv[m] = np.stack([ns * full / .66, 0 * ns + (1 - t) * .95 + .025], 1)
        N = np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0)) if len(z) > 1 else None
        N = unit(N)
        N = N * np.sign((N[..., 0]).mean() or 1)                                             # towards the left
        left, right = ("leaf_a", "leaf_b") if i % 2 else ("leaf_b", "leaf_a")
        if turning:
            left, right = "page_l", "leaf_a"
        A, B = P + N * .0014, P - N * .0014
        flip = uv.copy()
        flip[..., 0] = 1 - flip[..., 0]
        g = lambda Q: go(Q.reshape(-1, 3)).reshape(Q.shape)
        b.grid(g(A), left, j, flip, tag="leaf", up=(N @ M.T).reshape(-1, 3))
        b.grid(g(B), right, j, uv, tag="leaf", up=(-N @ M.T).reshape(-1, 3))
        if torn > .1 and b.lod == 0:                                                         # where it was torn off it still smoulders
            thread(b, g(P[:, -1:])[:, 0], .0030, j)
    # ---- the ribbon: out of the fold, over the foot of the pages, down beside the tail; a silver weight at its end
    if b.lod < 3:
        p = go([(.02, .115, -.30), (.035, .112, -.44), (.055, .070, -.545), (.085, -.030, -.590)])
        p = np.vstack([p, [[.175, 1.07, -1.66], [.235, .95, -1.70], [.262, .86, -1.715]]])
        P = spline(p, b.R(14, 4) + 1)
        k = ss(-1.52, -1.74, P[:, 2])[:, None]
        W = j[None] * (1 - k) + f.like([.1, .95, -1.70])[None] * k
        o = unit(np.array([[.35, 1, -.5]] * len(P)) + k * np.array([.9, -.8, -.2]))
        w = unit(np.cross(np.gradient(P, axis=0), o)) * .021
        b.grid(np.stack([P - w, P + w], 1), "ribbon", np.repeat(W, 2, 0), np.stack(np.meshgrid(np.linspace(0, 1, len(P)), [0, 1], indexing="ij"), -1)[..., ::-1], tag="ribbon", up=np.repeat(o, 2, 0))
        crystal(b, P[-1] - Y * .02, -Y, unit([.2, 0, 1]), .085, .046, W[-1], "silver", thick=.9, back=.5, tag="ribbon")


def stud(b, c, n, r, joint):
    """A round silver boss."""
    n = unit(n)
    t = unit(np.cross(n, [.3, .5, .8]))
    q = np.cross(n, t)
    a = np.linspace(0, 2 * math.pi, 9)
    P = np.stack([c + (t * np.cos(a)[:, None] + q * np.sin(a)[:, None]) * r * k + n * r * h for k, h in ((1, 0), (.78, .42), (.001, .62))], 1)
    b.grid(P, "silver", joint, None, n, tag="corner")


# ------------------------------------------------------------------------------------------------ loose pages, glasses
TOP = lambda z: np.interp(z, [-4.35, -4.1, -3.8, -3.4, -3.0, -2.6, -2.2, -1.8, -1.5], [.74, .82, .93, 1.00, 1.045, 1.065, 1.075, 1.10, 1.13])      # the points of its own comb


def crest(b, L):
    """The pages stand on along the tail, smaller and smaller, each at its own angle, and the last ones fly out behind it."""
    r = np.random.default_rng(8)
    z, i, row = -1.74, 0, []
    while z > -4.28:
        big = (1., .74, 1.12, .84, .96, .66, 1.08)[i % 7]
        high = float(np.interp(z, [-4.3, -3.4, -2.4, -1.7], [.185, .28, .37, .44])) * big
        row.append((z, high, i))
        z -= high * .70 * (.62, .80, .70, .56, .84)[i % 5]
        i += 1
    row = [q for q in row if abs(q[0] + 3.10) > .070]                                        # room for the ring round the tail
    if b.lod == 3:
        row = row[::2]
    for z, h, i in row:                                                                      # near the book they still stand in order; towards the tip the wind has them
        s, wild = (-1) ** i, ss(-1.7, -4.1, z)
        loose(b, [r.uniform(-.03, .03), TOP(z) - .022 + r.uniform(0, .05) * (.4 + wild), z], h, s * r.uniform(8, 34) + r.normal(0, 16) * wild, s * r.uniform(3, 15) + r.normal(0, 9) * wild, 6 + 34 * wild + r.uniform(-7, 7), r.uniform(.25, .9) * s, i, L.f.like([0, float(TOP(z)) - .1, z]))
    for i, (x, y, z, h, turn, lean, back, curl) in enumerate(((.13, 1.80, -1.44, .30, 28, 26, 34, .9), (-.13, 1.66, -1.62, .34, -46, -22, 52, -.8), (.10, 1.44, -1.80, .32, 18, 14, 30, .7))):      # out of the book they come: the wind pulls them from its upper corner down to the tail
        if b.lod < 3 or i == 1:
            loose(b, [x, y, z], h, turn, lean, back, curl, i, L.f.like([0, 1.1, max(z, -1.7)]))
    tail = L.f.like([0, .55, -4.25])
    for i, (x, y, z, h, turn, lean, back, curl) in enumerate(((.05, .80, -4.44, .185, 35, 16, 30, .8), (-.10, .70, -4.60, .165, -50, -24, 48, -.9), (.09, .92, -4.74, .150, 65, 30, 60, 1.), (-.03, .62, -4.90, .130, -20, -40, 66, -.9), (.07, .80, -5.04, .110, 80, 10, 80, 1.))):
        loose(b, [x, y, z], h * (1.2 if b.lod == 3 else 1), turn, lean, back, curl, i + 1, tail)


def loose(b, foot, h, turn, lean, back, curl, k, joint):
    """One page h high, standing on its foot: turned about the upright, leaning to the side and back, curled at its top."""
    w = h * .70
    M = spin(Y, turn) @ spin(Z, -lean) @ spin(X, -back)
    n, m = (4, 5) if b.lod == 0 else (2, 3) if b.lod == 1 else (1, 2) if b.lod == 2 else (1, 1)
    u, v = np.meshgrid(np.linspace(-1, 1, n + 1), np.linspace(0, 1, m + 1), indexing="ij")
    bend = curl * h * (.16 * v ** 2 + .10 * u * v * v) + .05 * h * (u * u - .4) * np.sign(curl)
    P = np.stack([bend, v * h * (1 - .05 * abs(curl) * v), -u * w / 2], -1)
    P = np.asarray(foot, float) + P @ M.T
    b.grid(P, f"sheet{k % 4}", joint, np.stack([(u + 1) / 2, 1 - v], -1), M @ X, soft=True, tag="page")


def glasses(b, L):
    """The arch-mage's reading glasses, low on the snout. The left one has burst; its splinters are still in it."""
    if b.lod == 3:
        return
    j, z0, R = b.w("head"), 2.745, .073
    lean = spin(X, -24.)
    C = {s: np.array([s * .096, 1.022, z0]) for s in (1, -1)}
    a = np.linspace(0, 2 * math.pi, b.R(18, 6) + 1)
    for s, c in C.items():
        c = c + Y * (.007 if s > 0 else 0)
        P = c + (np.cos(a)[:, None] * X + np.sin(a)[:, None] * Y) @ lean.T * R
        b.limb(P, lambda t: 0 * t + .0062, "silver", j, 5, up=lean @ Z, tag="glasses")
        side = c + lean @ (X * s * R)
        b.limb(spline([side, side + [s * .014, .006, -.030], [s * .206, 1.062, 2.56], [s * .214, 1.050, 2.44], [s * .216, 1.022, 2.415]], b.R(12, 3) + 1), lambda t: 0 * t + .0050, "silver", j, 4, tag="glasses")
        for h in (.0,):                                                                      # the foot it stands on, against the skin
            q = c + lean @ (X * -s * R * .80 - Y * R * .55)
            b.limb(spline([q, q + [-s * .012, -.012, -.012], q + [-s * .010, -.034, -.016]], 4), lambda t: .0042 + .004 * t, "silver", j, 4, tag="glasses")
    p, q = (C[1] + lean @ (np.array([-.94, .34, 0]) * R) + Y * .007), C[-1] + lean @ (np.array([.94, .34, 0]) * R)
    b.limb(spline([p, (p + q) / 2 + Y * .016 + Z * .006, q], b.R(6, 2) + 1), lambda t: 0 * t + .0066, "silver", j, 5, tag="glasses")
    if b.lod == 0:
        c = C[1] + Y * .007
        for k, (w0, w1, d) in enumerate(((100, 172, .30), (180, 232, .42), (240, 300, .24), (8, 62, .46))):      # what is left of the lens
            g = np.radians(np.linspace(w0, w1, 5))
            rim = c + (np.cos(g)[:, None] * X + np.sin(g)[:, None] * Y) @ lean.T * (R - .003)
            m = math.radians((w0 + w1) / 2 + 14 * (-1) ** k)
            tip = c + lean @ (X * math.cos(m) + Y * math.sin(m)) * R * d
            G = np.stack([rim, np.repeat(tip[None], 5, 0)], 1)
            for o in (1, -1):
                b.grid(G + lean @ Z * .0012 * o, "inside", j, np.stack([np.stack([np.linspace(.2, .8, 5), 0 * g + .1], 1), np.stack([0 * g + .5, 0 * g + .6], 1)], 1), lean @ Z * o, tag="glasses")
            thread(b, np.array([rim[0], tip, rim[-1]]), .0018, j)


def loses(name, P, F, level, L):
    """The driftwood on its hips and the twigs on its neck give way, as under the steel; one stump at the neck stays."""
    return (P[:, 2] < 0) | (P[:, 2] > 1.10) | ((P[:, 0] > -.15) & (P[:, 2] > 0)) if name == "wood" else np.zeros(len(P), bool)


def flat(L, name, P, lead):
    """Only under the mask, which lies close, is the skin pressed down to its smooth shape; everywhere else its own scutes stay as they are, the crystal hangs above them."""
    if name not in PARTS:
        return P
    T, z = L.trunk, P[:, 2]
    phi = np.degrees(np.arctan2(P[:, 0], P[:, 1] - T.mid(z)))
    on = (lead == "head") & (z > NAPE) & (z < NOSE) & (np.abs(phi) < EDGE(z) - 1.5)
    r = np.hypot(P[:, 0], P[:, 1] - T.mid(z))
    want = np.where(on, np.minimum(r, T.r(z, phi) - .004), r)
    k = (want / np.maximum(r, 1e-9))[:, None]
    return np.where((want < r)[:, None], np.column_stack([P[:, 0] * k[:, 0], T.mid(z) + (P[:, 1] - T.mid(z)) * k[:, 0], z]), P)


def build(b, flesh):
    L = Lay(flesh)
    plates(b, L)
    splinters(b, L)
    book(b, L)
    crest(b, L)
    glasses(b, L)
    ring(b, L, 1.42, .83, .660, 10, 93, 6, .080, flesh.like([0, 1.1, 1.42]), "tile_a")
    ring(b, L, -3.10, .66, .450, 6, 98, 5, .066, flesh.like([0, .95, -3.10]), "tile_b", gone=(1,))
    # the page that got stuck on a tooth
    if b.lod < 3:
        loose(b, [.262, .655, 2.80], .165, 82, 4, -6, .5, 3, b.w("head"))
    return L
