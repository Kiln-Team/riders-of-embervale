# SPDX-License-Identifier: MIT
"""Broken crystal, signs of light, silver studs and loose pages: what the Spellbound Barding is made of on every animal (the same as in the crocodile's l2.py)."""
import math

import numpy as np

from .l2_break import REAL, cells
from .l2_sheet import WHOLE  # WHOLE = metres of a band once round
from .shapes import Skin, X, Y, Z, unit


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


def stud(b, c, n, r, joint):
    """A round silver boss."""
    n = unit(n)
    t = unit(np.cross(n, [.3, .5, .8]))
    q = np.cross(n, t)
    a = np.linspace(0, 2 * math.pi, 9)
    P = np.stack([c + (t * np.cos(a)[:, None] + q * np.sin(a)[:, None]) * r * k + n * r * h for k, h in ((1, 0), (.78, .42), (.001, .62))], 1)
    b.grid(P, "silver", joint, None, n, tag="corner")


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
