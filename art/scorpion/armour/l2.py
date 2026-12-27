# SPDX-License-Identifier: MIT
"""Spellbound Barding on the scorpion: the armor was smashed long ago, and the scorpion's tail is the quill the arch-mage's book writes it back with. Splinters hang along it like the vane of a feather, the needle is the nib, and what is lost it has drawn in light.

Glass, silver, signs, cracks and the book are the horse's (art/model/armours/l2*.py); only the plates are cut for this animal. Nothing here touches the shell: every piece stands 3 to 10 cm off it and hangs on the nearest joint."""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "model/armours"))
import l2_cells as cells  # noqa: E402

from .shapes import X, Y, Z, Skin, Tube, curve, lerp, spline, ss, unit  # noqa: E402
from .t1 import Tail  # noqa: E402
from .t4 import HUB, MASK, NECK, Lay  # noqa: E402

SOFT = None                                                                                  # one material does it all: the pages are torn in shape, not in a picture
#            seed, square metres of a piece, where the blow fell, how much smaller there, how far that reaches; then the plate's size in metres (the same in the picture)
MINE = {"croup2": ((23, .040, (.70, .45), .45, .30), (.80, .46)), "palmL": ((17, .046, None, 1, 1), (1.24, .40)), "palmR": ((29, .046, (.45, .50), .45, .30), (1.24, .40)),
        "tailA": ((5, .058, None, 1, 1), (.80, .42)), "tailB": ((8, .058, None, 1, 1), (.80, .42)), "maskL": ((31, .03, None, 1, 1), (1.00, .32)), "maskR": ((31, .03, None, 1, 1), (1.00, .32))}
for _n, (_p, _s) in MINE.items():
    cells.PLATES[_n], cells.SIZE[_n] = _p, _s
cells.LOST.update(croup2=[(.24, .28)], palmL=[(.62, .30)], palmR=[(.15, .6)], tailA=[(.80, .30)], tailB=[(.22, .62)], maskL=[(.93, .75)])
cells.HOLD.update(croup2=(4, .30), palmL=(3, .28), palmR=(3, .28), tailA=(1, 1), tailB=(1, 1), maskL=(1, 1), maskR=(1, 1))
cells.GAPS.update(croup2=.0085, palmL=.0095, palmR=.0095, tailA=.0085, tailB=.0085, maskL=.0065, maskR=.0065)
cells.FREE.update(croup2=((.5, .5), .12))
cells.SHINE.update(maskL=.42, maskR=.42)
cells.CHINA = ("palmR", (.34, .50))                                                          # and here, too, the breakfast plate fits one gap to a hair
_wake = [((1, .46), (0, .30)), ((.66, .41), (.30, 1)), ((.40, .37), (.04, 1)), ((.55, .39), (.22, 0)), ((.82, .43), (.60, 1))]
cells.CUTS.update(maskL=_wake, maskR=[((1, .40), (0, .36)), ((.72, .39), (.36, 1)), ((.48, .38), (.10, 1)), ((.62, .385), (.30, 0)), ((.86, .395), (.70, 0))])
DENSITY = 750.                                                                               # px to a metre of the picture
WHOLE = 2048 / DENSITY                                                                       # metres once round a band in it
#            corners across and along, the way they lie in the picture; which sides are whole
CUT = {"stone0": ([(-.50, -.35), (.50, -.35), (.56, .35), (.10, 1.35), (-.30, .95), (-.56, .25)], (0, 1, 2, 5)), "stone1": ([(-.55, -.35), (0, -.70), (.55, -.35), (.48, .45), (.02, 1.10), (-.46, .55)], (0, 1, 2, 5)),
       "kite": ([(-.22, .30), (0, -.12), (.22, .30), (0, 1.20)], (0, 1, 2, 3)), "drop": ([(-.24, 0), (0, -.26), (.24, 0), (.17, .80), (0, 1.45), (-.17, .80)], ()), "corner": ([(-.36, .36), (.36, .36), (.36, -.36)], (0, 1, 2))}

BREAK, EDGE = .030, .024


# ------------------------------------------------------------------------------------------------ pieces of glass
def spin(axis, deg):
    x, y, z = unit(axis)
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    k = 1 - c
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])


def slab(b, isl, A, B, mid, NA, NB, n, uA, uB, um, own, thick, joint, tag, back=True, seed=0.):
    """A cut piece: its rim A, the inner edge of the bevel B, its middle; own: which of its sides (from corner i to i + 1) is an edge in silver and not a break. Its light: the face mirrors the sky, the bevel catches it, the break glows."""
    k = len(A)
    for_ = lambda m: np.repeat(joint, m, 0) if isinstance(joint, np.ndarray) else joint         # one piece hangs on its joints as a whole
    j = np.roll(np.arange(k), -1)
    i = np.arange(k)
    turn = np.cross(B - mid, np.roll(B, -1, 0) - mid).sum(0) @ n < 0
    way = lambda F: F[:, ::-1] if turn else F
    b.add(np.vstack([B, mid[None]]), way(np.column_stack([i, j, 0 * i + k])), np.vstack([uB, um[None]]), np.vstack([NB, unit(n)[None]]), isl, for_(k + 1), tag=tag)
    if b.lod == 3:
        return
    out = unit((A + A[j]) / 2 - mid)
    if b.lod < 2:
        q = unit(NA + unit(A - mid) * .9)
        b.add(np.vstack([A, B]), way(np.vstack([np.column_stack([i, j, k + j]), np.column_stack([i, k + j, k + i])])), np.vstack([uA, uB]), np.vstack([q, unit(q + NB)]), isl, for_(2 * k), tag=tag)
    low = A - n * thick
    d = np.linalg.norm(A[j] - A, axis=1)
    u = (np.r_[0, np.cumsum(d)] / WHOLE + seed) % 1
    u = np.where(np.r_[u[1:], 1] < u, 1, 1) * u                                              # a band runs round the picture; a side that would cross its end starts again
    for o, name, h0, h1, H in ((False, "break", .0015, min(BREAK - .001, .0015 + thick), BREAK), (True, "edge", .003, .021, EDGE)):
        on = np.flatnonzero(np.asarray(own, bool) == o)
        if not len(on):
            continue
        a, c = A[on], A[j[on]]
        P = np.stack([a, c, low[j[on]], low[on]], 1).reshape(-1, 3)
        u0 = np.minimum(u[on], 1 - d[on] / WHOLE - 1e-4)
        uv = np.stack([np.stack([u0, 0 * u0 + h0 / H], 1), np.stack([u0 + d[on] / WHOLE, 0 * u0 + h0 / H], 1), np.stack([u0 + d[on] / WHOLE, 0 * u0 + h1 / H], 1), np.stack([u0, 0 * u0 + h1 / H], 1)], 1).reshape(-1, 2)
        F = np.arange(len(on))[:, None] * 4 + np.array([[0, 1, 2, 0, 2, 3]])
        F = F.reshape(-1, 3)
        q = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        m = np.repeat(out[on], 2, 0)
        F = np.where(((q * m).sum(1) < 0)[:, None], F[:, ::-1], F)
        b.add(P, F, uv, np.repeat(unit(out[on] + n * .15), 4, 0), name, for_(4 * len(on)), tag=tag)
    if back and b.lod < 2:
        q = um * 0 + .5
        w = (uA - um)
        w = q + w * .48 / max(np.abs(w).max(), 1e-6)
        b.add(np.vstack([low, (mid - n * thick)[None]]), way(np.column_stack([i, j, 0 * i + k]))[:, ::-1], np.vstack([w, q[None]]), np.tile(-unit(n), (k + 1, 1)), "inside", for_(k + 1), tag=tag)


class Plate:
    """One of the armor's plates over a sheet (Skin): where its pieces lie, and where they hover now."""

    def __init__(s, b, name, S, lift, wide=.030, tilt=5., flat=.40, tag=None, seed=1, thick=.015, joint=None):
        s.b, s.name, s.S, s.lift, s.wide, s.tilt, s.flat, s.tag, s.thick, s.joint = b, name, S, lift, wide, tilt, flat, tag or name, thick, joint
        s.size = np.array(cells.SIZE[name])
        s.C, s.cracks = cells.fracture(name)
        s.lost, s.china = cells.special(name, s.C)
        s.r = np.random.default_rng(seed)
        s.moves = [s._move(k) for k in range(len(s.C))]

    def _move(s, k):
        m = cells.middle(s.C[k][0])
        c, n = s.at(m[None])[0], s.n(m[None])[0]
        a = s.r.uniform(0, 2 * math.pi)
        t = unit(np.cross(n, [math.cos(a), .3, math.sin(a)]))
        o = s.at((s.size / 2)[None])[0] - c
        o = -(o - n * (o @ n))
        far = np.linalg.norm(o) / max(np.linalg.norm(s.size) / 2, 1e-6)
        return c, n, spin(t, s.r.uniform(-1, 1) * s.tilt), n * (s.lift + s.r.uniform(0, 1) * s.wide * (.35 + .65 * min(far, 1))) + unit(o) * .022 * min(far, 1)

    def at(s, q):
        q = np.asarray(q, float) / s.size
        return s.S.at(q[:, 0], q[:, 1], 0 * q[:, 0])

    def n(s, q):
        q = np.asarray(q, float) / s.size
        return s.S.n(q[:, 0], q[:, 1])

    def w(s, k):
        if s.joint is not None:
            return s.joint
        q = cells.middle(s.C[k][0]) / s.size
        return s.S.w(np.array([q[0]]), np.array([q[1]])).reshape(1, -1)

    def go(s, k, q):
        """Points of the whole plate (metres on it) -> where piece k carries them now."""
        c, n, turn, shift = s.moves[k]
        P = s.at(q)
        return c + (P - n * (((P - c) @ n) * s.flat)[:, None] - c) @ turn.T + shift

    def piece(s, k):
        b = s.b
        P, E = s.C[k]
        g, bev = cells.gap(s.name), .0042
        a, e = cells.inset(P, E, g), cells.inset(P, E, g + bev, bev)
        if a is None or e is None or b.lod == 3 and cells.area(P) < .014:
            return
        step = (.055, .11, 9., 9.)[b.lod]
        N = [max(1, int(round(np.linalg.norm(P[(i + 1) % len(P)] - P[i]) / step))) for i in range(len(P))]
        ix = np.repeat(np.arange(len(P)), N)
        t = np.concatenate([np.arange(q) / q for q in N])[:, None]
        line = lambda Q: Q[ix] * (1 - t) + np.roll(Q, -1, 0)[ix] * t
        A, B, m = line(a), line(e), cells.middle(P)
        if b.lod == 0:                                                                      # the break is chipped
            chip = s.r.uniform(0, 1, len(A)) ** 2 * .012 * ~np.array(E, bool)[ix] * (t[:, 0] > 0)
            B = B + unit(m - B) * chip[:, None]
        n, turn = s.moves[k][1], s.moves[k][2]
        nm = turn @ n
        look = lambda q: unit(s.n(q) @ turn.T * (1 - s.flat) + nm * s.flat)
        W = s.w(k)
        slab(b, s.name, s.go(k, A), s.go(k, B), s.go(k, m[None])[0], look(A), look(B), nm, A / s.size, B / s.size, m / s.size, np.array(E, bool)[ix], s.thick, W, s.tag, seed=float(s.r.random()))
        if b.lod < 2:                                                                       # the silver bead along the plate's own edge
            r_ = cells.inset(P, E, g + .001, .004)
            for i in range(len(P)):
                q, z = r_[i], r_[(i + 1) % len(P)]
                l = np.linalg.norm(z - q)
                if E[i] and l > .03:
                    wire(b, s.go(k, q + (z - q) * np.linspace(0, 1, max(1, int(round(l / (.09 if b.lod == 0 else .2)))) + 1)[:, None]), .0068, W, "trim", 4, s.tag)

    def gone(s, k):
        """A lost piece: its edge, dashed in light."""
        b = s.b
        if b.lod > 1:
            return
        P, E = s.C[k]
        a = cells.inset(P, E, cells.gap(s.name) + .008, .006)
        if a is None:
            return
        for i in range(len(a)):
            q, z = a[i], a[(i + 1) % len(a)]
            n = max(1, int(round(np.linalg.norm(z - q) / .070)))
            for j in range(n):
                f = (j + np.array([0. if j == 0 else .17, 1. if j == n - 1 else .83])) / n
                wire(b, s.go(k, q + (z - q) * f[:, None]), .0042, s.w(k), "light", 3, "lost")

    def build(s, skip=()):
        for k in range(len(s.C)):
            if k in skip:
                continue
            s.gone(k) if k in s.lost else s.piece(k)
        if s.b.lod < 2:
            for i, (m, d, q, pair) in enumerate(cells.held(s.name)):                        # the signs that hold it, each standing across a crack like a staple
                k = pair[0]
                c = (s.go(pair[0], m[None])[0] + s.go(pair[1], m[None])[0]) / 2
                n = s.moves[k][1]
                up = s.go(k, (m + q * .01)[None])[0] - s.go(k, (m - q * .01)[None])[0]
                sign(s.b, i * 5 + s.r.integers(12), c + n * .014, up, n, .105, s.w(k))
        return s


def wire(b, path, r, joint, isl="trim", sides=4, tag="wire", least=1, close=False):
    path = np.asarray(path, float)
    W = np.repeat(joint, len(path), 0) if isinstance(joint, np.ndarray) and len(joint) == 1 else joint
    b.rope(path, r, W, isl, sides, WHOLE / r, tag, least, close)


def sign(b, k, c, across, n, size, joint, w=.0075, isl="rune", tag="sign"):
    """Sign k as a flat band of light in the air, facing n, upright along `across`."""
    n = unit(n)
    up = unit(across - n * (across @ n))
    side = np.cross(up, n)
    for s in cells.SIGNS[int(k) % 12]:
        q = s if b.lod == 0 or len(s) < 6 else s[::2]
        P = c + (side * q[:, :1] + up * q[:, 1:]) * size
        d = unit(np.gradient(P, axis=0))
        o = unit(np.cross(n, d)) * w / 2
        l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))] / WHOLE
        b.grid(np.stack([P - o, P + o], 1), isl, np.tile(joint, (2 * len(P), 1)) if isinstance(joint, np.ndarray) else joint, np.stack([np.stack([l, 0 * l + .2], 1), np.stack([l, 0 * l + .8], 1)], 1), n, tag=tag)


def stone(b, c, n, t, line, isl, joint, thick=.022, tag="stone"):
    """A small cut stone in the plane across n, t = the way it points; line = its outline (across, along) in metres from c, corner after corner."""
    n = unit(n)
    t = unit(t - n * (t @ n))
    q = np.cross(t, n)
    L = np.asarray(line, float)
    m = L.mean(0)
    B = m + (L - m) * .62
    q_ = np.asarray(CUT[isl][0], float)                                                       # each corner has its own place in the picture, however long this stone is
    q_ = (q_ - q_.min(0)) / np.ptp(q_, 0)
    um, own = q_.mean(0), np.isin(np.arange(len(L)), CUT[isl][1])
    at = lambda p, h: np.asarray(c, float) + q * p[:, :1] + t * p[:, 1:] + n * h
    slab(b, isl, at(L, thick * .2), at(B, thick * .7), at(m[None], thick * .7)[0], np.tile(n, (len(L), 1)), np.tile(n, (len(L), 1)), n, q_, um + (q_ - um) * .62, um, own, thick * .6, joint, tag, back=b.lod == 0)


# ------------------------------------------------------------------------------------------------ the quill
def splinter(b, path, wide, flat, thick, joint, isl, broken, tag="barb"):
    """A long thin piece of glass with a ridge on both sides; wide: how broad at each point; broken: whether its first and last end is a break."""
    n = len(path)
    T = unit(np.gradient(path, axis=0))
    F = unit(flat - T * (T @ flat)[:, None])
    N = np.cross(T, F)
    e, h = F * (wide / 2)[:, None], N * (thick / 2 * np.minimum(1, wide / wide.max() * 1.3))[:, None]
    a = np.linspace(0, 1, n)
    for s in ((1, -1) if b.lod < 3 else (1,)):
        for u, v0 in ((1, 0.), (-1, 1.)) if b.lod < 2 else ((0, 0.),):
            if u:
                b.grid(np.stack([path + e * u, path + h * s], 1), isl, joint, np.stack([np.stack([a, 0 * a + v0], 1), np.stack([a, 0 * a + .5], 1)], 1), N[n // 2] * s, tag=tag)
            elif s > 0:
                b.grid(np.stack([path + e, path - e], 1), isl, joint, np.stack([np.stack([a, 0 * a], 1), np.stack([a, 0 * a + 1], 1)], 1), N[n // 2], tag=tag)
    if b.lod < 2:
        for i, on in ((0, broken[0]), (-1, broken[1])):
            if on:
                P = np.array([path[i] + e[i], path[i] + h[i], path[i] - e[i], path[i] - h[i]])
                d = T[i] * (1 if i else -1)
                F4 = np.array([[0, 1, 2], [0, 2, 3]])
                if np.cross(P[1] - P[0], P[2] - P[0]) @ d < 0:
                    F4 = F4[:, ::-1]
                b.add(P, F4, np.array([[.1, .1], [.1 + .01, .06], [.13, .1], [.11, .5]]), np.tile(unit(d), (4, 1)), "break", joint, tag=tag)


BARBS = 21


def quill(b, L, r):
    """The tail: pale horn at the rump, dipped in ink towards the nib; broken plates down its back, and the vane on both sides, long beside the haunches and gone where the hand would hold it."""
    A = Tail(b, L)
    s0, s1 = A.s[0], A.s[-1]
    x = np.linspace(s0, s1, 49)
    phi = np.linspace(-180, 180, 49)
    P = A.at(x[:, None], phi[None])
    mid = P[:, :-1].mean(1)
    rad = np.linalg.norm(P - mid[:, None], axis=2)
    k = np.ones(9) / 9
    m = np.convolve(np.pad(rad[:, :-1].mean(1), 4, mode="edge"), k, "valid")
    u = (x - s0) / (s1 - s0)
    m = m * lerp(1.02, .80, ss(.05, .30, u)) * lerp(1, .93, ss(.45, .75, u))
    m = np.where(u > .88, np.interp(.88, u, m) * lerp(1, 1.10, ss(.90, 1., u)), m)           # the bulb sits in its end like a nib in a holder
    m = np.maximum(m, 1.05 * rad[:, :-1].mean(1) * (u < .04))
    D = unit(P - mid[:, None])
    fold = 1 - .10 * np.exp(-((np.abs(phi) - 180) / 9) ** 2)                               # the groove a quill has along its under side
    Q = mid[:, None] + D * (m[:, None] * fold[None])[..., None]
    S = Skin(Q, np.repeat(A.w(x)[:, None], 49, 1), mid)
    rows = np.array([(q - s0) / (s1 - s0) for q in (np.sort(np.r_[A.s, (A.s[1:] + A.s[:-1]) / 2]) if b.lod == 0 else A.s if b.lod == 1 else A.s[::2] if b.lod == 2 else A.s[::3]) if q < s1 - .02] + [1.])
    S.lay(b, "quill", rows, 20, 0., lambda u, v: np.stack([u, np.abs(v * 2 - 1)], -1), "quill", least=(5, 6))
    for u0, u1, up in ((.0, .034, .034), (.962, 1., .024)):                                  # silver where it comes out of the rump and where the nib begins
        x_ = np.linspace(u0, u1, 6)
        n_ = b.R(28, 7)
        f_ = np.linspace(0, 1, n_ + 1)
        U_, V_ = np.meshgrid(x_[[0, 1, 4, 5]] if b.lod < 2 else x_[[0, 5]], f_, indexing="ij")
        b.grid(S.at(U_, V_, (np.array([-.005, up, up, .004]) if b.lod < 2 else np.array([up, up]))[:, None] + 0 * V_), "trim", S.w(U_, V_), np.stack([V_ * .999, (U_ - u0) / (u1 - u0)], -1), tag="collar")
        if b.lod < 2:
            for z in (u0 + .15 * (u1 - u0), u1 - .15 * (u1 - u0)):
                wire(b, S.at(0 * f_ + z, f_, up + .004), .013, S.w(0 * f_ + z, f_), "trim", 5, "collar", 8, True)
    # broken plates down its back, one for each joint
    for i in range(5):
        j, T = L.neck[i]
        h, p = np.linspace(.10 if i else .30, .92, 13) * T.L, np.linspace(64, -64, 25) * (1. - .05 * i)
        B = np.stack([np.stack([_skin_at(S, (A.place(i, q / T.L) - s0) / (s1 - s0), (a + 180) / 360) for a in p]) for q in h])
        B = np.swapaxes(B[::-1], 0, 1)
        Plate(b, "tailA" if i % 2 == 0 else "tailB", Skin(B, np.tile(b.w(j), (25, 13, 1)), np.broadcast_to(T.a + T.t * T.L / 2, (25, 3))), .040, .030, 6., .35, "tail", 11 + i, .014, j).build()
    # the vane: two rows that stand back in a V, so it is a feather from the side as well as from behind
    lost = {(1, 5), (-1, 10), (1, 13)}
    for sd in (1, -1):
        clump = r.uniform(-1, 1, 12)
        for i in range(BARBS):
            if b.lod == 3 and i % 2:
                continue
            f = i / (BARBS - 1)
            s = lerp(A.place(0, .62), A.place(4, .50), f ** .94)
            u_ = (s - s0) / (s1 - s0)
            j = b.joints[int(np.argmax(A.w(np.array([s]))[0]))]
            c = _skin_at(S, u_, .5 + sd * 78 / 360)
            top, low = _skin_at(S, u_, .5), _skin_at(S, u_, 0.)
            t = unit(_skin_at(S, min(u_ + .03, 1), .5) - _skin_at(S, u_ - .03, .5))
            o = unit(c - (top + low) / 2)
            o = unit(o - t * (o @ t))
            back = unit((top - low) - t * ((top - low) @ t))
            v = math.radians(float(curve([0, .25, .6, 1], [44, 40, 30, 16])(f)))
            o = unit(o * math.cos(v) + back * math.sin(v))
            g = clump[i // 4] * 6 + (i % 4 - 1.5) * -2.6                                      # as in every feather: a few hold together, then there is a gap
            long = float(curve([0, .10, .28, .48, .70, .86, 1.], [.34, .56, .98, .90, .52, .28, .15])(f)) * (1 + .07 * clump[(i * 5) % 12]) * (1.0 if sd > 0 else .94)
            a0 = math.radians(float(curve([0, .12, .3, 1], [2, 14, 32, 50])(f)) + g)
            q = np.linspace(0, 1, 9)
            a = a0 + math.radians(30) * q ** 1.4
            d = np.cos(a)[:, None] * o - np.sin(a)[:, None] * t
            line = c + o * .055 + np.vstack([[0, 0, 0], np.cumsum((d[1:] + d[:-1]) / 2, 0)]) * long / 8
            at = lambda z: np.stack([np.interp(z, q, line[:, e]) for e in range(3)], 1)
            w = curve([0, .10, .5, .85, 1], [.040, .074, .070, .034, .002])
            if (sd, i) in lost:                                                             # drawn in light where it stood
                if b.lod < 2:
                    for z in np.arange(0, .96, .12):
                        wire(b, at(np.array([z, z + .08])), .0048, j, "light", 3, "lost")
                continue
            cut = [0, *(np.sort(r.uniform(.24, .76, 2)) if long > .5 else [r.uniform(.35, .65)] if long > .2 else []), 1]
            if len(cut) == 4 and cut[2] - cut[1] < .2:
                cut = [0, (cut[1] + cut[2]) / 2, 1]
            if b.lod > 1:
                cut = [0, 1]
            away = r.uniform(.01, .07) if b.lod < 2 else 0                                   # the last piece has drifted off the furthest
            for n_, (z0, z1) in enumerate(zip(cut, cut[1:])):
                e = .014 / long
                z = np.linspace(z0 + (e if z0 else 0), z1 - (e if z1 < 1 else 0), {0: 4, 1: 3, 2: 3, 3: 2}[b.lod] if z1 - z0 > .3 or b.lod else 3)
                p_ = at(z) + d[4] * away * n_ / max(len(cut) - 2, 1) + np.cross(t, o) * (r.uniform(-.02, .02) if z0 else 0)
                splinter(b, p_, w(z) * (1.7 if b.lod == 3 else 1) * lerp(.62, 1.1, min(long / .8, 1)), t, .017, j, "barbt" if z1 == 1 else "barbm", (z0 > 0, z1 < 1))
    nib(b, L, r, S.at(np.ones(29), np.linspace(0, 1, 29), .012), S.w(np.ones(1), np.zeros(1)))
    j, T = L.neck[5]                                                                         # and the ring that guides it, as the horse has them round neck and rump
    ring(b, T.at(T.L * .30, np.arange(0, 360, 15.), 0.).mean(0), T.t, .345, .405, j)
    return A, S


def _skin_at(S, u, v):
    return S.at(np.array([float(np.clip(u, 0, 1))]), np.array([float(v)]), np.zeros(1))[0]


def nib(b, L, r, end, w_end):
    """The nib: silver, slit down the middle, with the round hole every pen has; it lies over the bulb's back and ends where the needle begins."""
    f = L.f
    a, e = f.at["sting"], np.array([0, 3.20, -.50])
    T = Tube(f.of("sting"), a, e, (a + e) / 2 - HUB, lo=-.04, hi=np.linalg.norm(e - a) + .02)
    q = np.linspace(-180, 180, 73)                                                           # from the holder's rim down to the bulb: nothing of the shell shows between them
    low = T.at(T.L * .10, q, .016 + (0, .003, .022, .036)[b.lod])
    k = np.unique(np.r_[np.arange(0, 28, (1, 2, 4, 7)[b.lod]), 28])
    rim = end[k]
    foot = low[np.argmin(np.linalg.norm(rim[:, None] - low[None], axis=2), 1)]
    P = np.stack([rim, rim * .45 + foot * .55 + unit(foot - (T.a + T.t * T.L * .1)) * .012, foot], 0)
    W = np.concatenate([np.repeat(w_end, len(k), 0), np.repeat(b.w("sting")[None], 2 * len(k), 0)])
    b.grid(P, "nib", W, np.stack([np.repeat(np.array([[0.], [.02], [.05]]), len(k), 1), np.repeat(k[None] / 28., 3, 0)], -1), T.a + T.t * T.L * .05, tag="nib")
    h = np.linspace(0, 1, b.R(12, 3) + 1)
    half = curve([0, .15, .45, .75, 1.], [128, 126, 106, 66, 24])
    top = T.L * .98
    for sd in (1, -1):
        v = np.linspace(0, 1, b.R(6, 2) + 1)
        P = T.at((.02 + h[:, None] * (top - .02)), sd * (2.6 + v[None] * (half(h)[:, None] - 2.6)), .020 + (0, .003, .022, .036)[b.lod] + .010 * np.sin(np.pi * v)[None] ** .5 + .012 * ss(.2, 0, h)[:, None])
        b.grid(P, "nib", "sting", np.stack(np.meshgrid(h, .5 + sd * v * .5 * 1., indexing="ij"), -1) * [1, 1], T.a + T.t * (h * top)[:, None], tag="nib")
        if b.lod < 2:
            wire(b, P[:, -1], .0085, "sting", "trim", 4, "nib", 3)
            wire(b, P[:, 0], .0050, "sting", "light", 3, "nib", 3)


# ------------------------------------------------------------------------------------------------ claws
def ring(b, c, axis, r0, r1, joint, seed=0):
    """Twelve like tiles in silver frames with a gap of light between them, and between the tiles, outside, a cut stone that points away: the horse's ring, here round an arm."""
    ax = unit(axis)
    e1 = unit(np.cross(ax, Y))
    e2 = np.cross(ax, e1)
    go = lambda w, rad, s=0.: c + (e1 * np.cos(w)[..., None] + e2 * np.sin(w)[..., None]) * np.asarray(rad, float)[..., None] + ax * s
    mid, thick = (r0 + r1) / 2, .014
    gap, n = .014 / mid, (3, 2, 1, 1)[b.lod]
    for k in range(12):
        w = np.linspace(k * math.pi / 6 + gap, (k + 1) * math.pi / 6 - gap, n + 1)
        u = np.linspace(.03, .97, n + 1)
        for s in (1, -1) if b.lod < 2 else (1,):
            b.grid(np.stack([go(w, np.full(n + 1, q), s * thick / 2) for q in (r0, r1)], 1), "tile", joint, np.stack([np.stack([u if s > 0 else 1 - u, 0 * u + v], 1) for v in (1, 0)], 1), ax * s, tag="ring")
        if b.lod < 2:
            for q in (r0, r1):
                wire(b, go(w, np.full(n + 1, q)), .0085, joint, "trim", 4 if b.lod == 0 else 3, "ring", n)
        if b.lod < 3:
            a = np.array(k * math.pi / 6)
            out = unit(go(a, 1.) - c)
            z = 1. if k % 3 else 1.6
            stone(b, go(a, r1 + .018), ax, out, [(-.022, .03), (0, -.012), (.022, .03), (0, .10 * z)], "kite", joint, .018, tag="ring")


def claws(b, L, r):
    for k, sd in (("L", 1), ("R", -1)):
        T, j = L.palm[k], f"claw_3_{k}"
        h, p = np.linspace(.42, .02, 21), np.linspace(-100, 100, 61)
        P = np.swapaxes(T.at(h[:, None], p[None]), 0, 1)
        pl = Plate(b, f"palm{k}", Skin(P, np.tile(b.w(j), (61, 21, 1)), np.broadcast_to(T.a + T.t * .22, (61, 3))), .040, .045, 6., .45, "palm", 31 + sd, .017, j).build()
        # along the finger that moves, stones like the scales of a spine, each a little off the shell
        F = L.finger[k][0][1]
        for i, (q, w) in enumerate(((.10, .120), (.27, .108), (.43, .090), (.57, .068))):
            c, o, up, _ = F.on(F.L * q, 0)
            stone(b, c + o * (.030 + .006 * i), unit(o + up * -.32), up, [(-w * .50, -w * .35), (w * .50, -w * .35), (w * .56, w * .35), (w * .10, w * 1.35), (-w * .30, w * .95), (-w * .56, w * .25)], "stone0" if i % 2 else "stone1", f"claw_finger_{k}", .024, "finger")
        # drops hang in the air under the lower rim
        if b.lod < 3:
            for i, z in enumerate((.07, .155, .24, .325, .40)):
                c, o, up, _ = T.on(z, -118)
                l = (.12, .16, .19, .15, .11)[i]
                stone(b, c + o * .055, unit([o[0], 0, .15]), [0, -1, 0], [(-.024, 0), (0, -.026), (.024, 0), (.017, l * .55), (0, l), (-.017, l * .55)], "drop", j, .020, tag="drop")
        # the ring round the arm, and two stones on the piece behind it
        j2, A = L.arm[k][1]
        ring(b, A.at(A.L * .46, np.arange(0, 360, 15.), 0.).mean(0), unit(A.t + np.array([0, .16, 0])), .325, .395, j2)
        j1, A = L.arm[k][0]
        for q, w in ((.50, .13), (.78, .12)):
            c, o, up, _ = A.on(A.L * q, 8)
            stone(b, c + o * .045, o, up, [(-w * .55, -w * .4), (0, -w * .75), (w * .55, -w * .4), (w * .5, w * .4), (0, w * .95), (-w * .5, w * .4)], "stone0", j1, .024, "arm")


# ------------------------------------------------------------------------------------------------ head, back, legs
def mask(b, L):
    """Close to the head, burst like a quill: one long crack from the brim to the back on each side, the others run away from it like a wake. The eyes, great and small, look out free."""
    names = ["spine_001", "spine_002", "spine_003", "spine_004", "spine_005", "spine_006", "head"]
    z = np.interp(np.linspace(0, 1, 41), np.linspace(0, 1, len(MASK)), MASK[:, 0])
    v = np.linspace(0, 1, 13)
    xi, xo = curve(MASK[:, 0], MASK[:, 1])(z), curve(MASK[:, 0], MASK[:, 2])(z)
    xo = np.maximum(xo - .035 * ss(1.25, 1.1, z), xi + .05)                                   # the legs come close there
    for s in (1, -1):
        x = xi[:, None] * (1 - v) + xo[:, None] * v
        P = L.back.at(s * x, np.repeat(z[:, None], 13, 1), 0.)
        W = L.f.skin(P[::4, ::4], names).reshape(11, 4, -1)
        i, j = np.linspace(0, 10, 41), np.linspace(0, 3, 13)
        a, c = np.minimum(i.astype(int), 9), np.minimum(j.astype(int), 2)
        f, g = (i - a)[:, None, None], (j - c)[None, :, None]
        W = W[a][:, c] * (1 - f) * (1 - g) + W[a + 1][:, c] * f * (1 - g) + W[a][:, c + 1] * (1 - f) * g + W[a + 1][:, c + 1] * f * g
        Plate(b, "maskL" if s > 0 else "maskR", Skin(P, W, Y), .024, .010, 2., .12, "mask", 51 + s, .012).build()
    for i, z0 in enumerate((1.36, 1.20, 1.04, .84, .66, .50)):                              # and a spine of thin stones between the eyes that leads back to the rider
        w = (.036, .046, .040, .070, .080, .074)[i]
        c, o, _, up = L.back.on(0., z0)
        stone(b, c + o * (.030 + .004 * i), unit(o + Z * .22), -Z, [(-w * .55, -.02), (0, -.05), (w * .55, -.02), (w * .50, .07), (0, .15), (-w * .50, .07)], "stone1" if i % 2 else "stone0", L.spine(0., z0), .018, "crest")


def back(b, L):
    names = ["pelvis", "spine_001", "spine_002", "tail_001"]
    x, z = np.linspace(-1, 1, 41), np.linspace(-1.11, -.66, 25)
    half = np.interp(z, [-1.11, -.66], [.40, .38])
    P = L.back.at(x[:, None] * half[None], np.repeat(z[None], 41, 0))
    P = np.swapaxes(np.swapaxes(P, 0, 1), 0, 1)
    W = np.tile(b.w("pelvis"), (41, 25, 1))
    Plate(b, "croup2", Skin(P, W, Y), .035, .022, 4., .25, "croup", 71, .017, "pelvis").build()


def legs(b, L, r):
    """Over each knee a cut stone, and two splinters before the shin."""
    if b.lod == 3:
        return
    for n in range(1, 5):
        for k, s in (("L", 1), ("R", -1)):
            for part, qs in ((1, ((.62, .15, 0),)), (2, ((.16, .12, 0), (.36, .095, 14)))):
                j = f"leg{n}_{part}_{k}"
                a, c = L.f.at[j], L.f.at[f"leg{n}_{part + 1}_{k}"]
                T = Tube(L.f.of(j), a, c, [0, 1, 0] if part == 1 else [s, 0, .25], [0, 0, 1], nh=10, nphi=24, lo=.05, hi=np.linalg.norm(c - a))
                for i, (q, w, p) in enumerate(qs):
                    if b.lod == 2 and i:
                        continue
                    c_, o, up, _ = T.on(T.L * q, p)
                    l = 1.25 if part == 2 else .9
                    stone(b, c_ + o * .040, o, up, [(-w * .50, -w * .35), (0, -w * .70), (w * .50, -w * .35), (w * .42, w * .5 * l), (w * .05, w * 1.2 * l), (-w * .38, w * .7 * l)], "stone0" if (n + i) % 2 else "stone1", j, .022, "leg")


# ------------------------------------------------------------------------------------------------ the book
BOOK = np.array([.77, 2.28, -1.02])


def book(b, O, n, along, joint, k=1.30):
    """The arch-mage's book, open towards whoever rides behind: two heavy pages, a leaf just turning, silver at its corners."""
    n = unit(n)
    a = unit(along - n * (along @ n))
    r = np.cross(a, n)
    r = r if r @ X < 0 else -r                                                               # its right page on the right of whoever reads it (looking ahead, the animal's right is -x)
    w, h = .235 * k, .345 * k
    m = b.R(7, 2)
    s = np.linspace(0, 1, m + 1)
    L = np.array([.5, -.5]) * h
    rise = lambda s: k * (.034 * np.sin(np.pi * np.clip(s * .93 + .03, 0, 1)) ** .55 * (1 - .55 * s) + .006)
    for sd, isl in ((1, "page_r"), (-1, "page_l")):
        C = O + r * sd * (w * s)[:, None] + n * rise(s)[:, None]
        u = s if sd > 0 else 1 - s
        b.grid(C[:, None] + a * L[None, :, None], isl, joint, np.stack([np.stack([u, 0 * u + v], 1) for v in (0, 1)], 1), n, tag="book")
        if b.lod < 2:
            low = O + r * sd * (w * s)[:, None] - n * .005
            for v in (0, 1):
                b.grid(np.stack([C + a * L[v], low + a * L[v]], 1), "pages", joint, np.stack([np.stack([s * w / WHOLE, 0 * s + q], 1) for q in (.05, .95)], 1), a * (1 - 2 * v), tag="book")
            b.grid(np.stack([np.stack([C[-1] + a * z, low[-1] + a * z]) for z in L]), "pages", joint, np.array([[[0, .05], [0, .95]], [[h / WHOLE, .05], [h / WHOLE, .95]]]), r * sd, tag="book")
        x0, x1, y1 = .004, w + .018, h / 2 + .018
        Q = np.array([[O + r * sd * x + a * y - n * .007 for y in (y1, -y1)] for x in (x0, x1)])
        U = np.array([[[x, y] for y in (0, 1)] for x in ((0, 1) if sd > 0 else (1, 0))], float)
        b.grid(Q - n * .010, "cover", joint, U, -n, tag="book")
        if b.lod < 2:
            b.grid(Q, "cover", joint, U, n, tag="book")
            wire(b, [Q[0, 0], Q[1, 0], Q[1, 1], Q[0, 1]], .0095, joint, "trim", 4, "book", 3)
            for y in (1, -1):
                c = Q[1, 0 if y > 0 else 1]
                stone(b, c - r * sd * .026 - a * y * .026 - n * .010, n, r * sd, [(-.036 * y, .036), (.036 * y, .036), (.036 * y, -.036)][::1 if y * sd > 0 else -1], "corner", joint, .026, tag="book")
    wire(b, O + a * np.linspace(-.52, .52, 4)[:, None] * h - n * .014, .021, joint, "trim", 6, "book", 1)
    t = np.linspace(0, 1, b.R(8, 3) + 1)                                                     # one leaf on its way over
    g = np.radians(98 + 46 * t ** 1.2)
    d = np.stack([np.cos(g), np.sin(g)], 1)
    xy = np.cumsum(np.vstack([[0, .045 * k], d[1:] * w * .97 / len(d[1:])]), 0)
    C = O + r * xy[:, :1] + n * xy[:, 1:]
    b.grid(C[:, None] + a * L[None, :, None] * .985, "page_l", joint, np.stack([np.stack([1 - t, 0 * t + v], 1) for v in (0, 1)], 1), -r, tag="book")
    # a line of signs rises off the open pages: what it reads out
    if b.lod < 2:
        for i in range(5):
            f = i / 4
            sign(b, i * 5 + 1, O + n * (.13 + .20 * f) * k + a * (.05 + .30 * f) * k + r * (-.17 + .10 * f + .04 * math.sin(i * 2.1)) * k, a, n, .070 - .006 * i, joint, .0060, tag="book")


def pages(b, L, r):
    """Loose leaves on their way from the book up to the nib, in a bow beside the tail; each hangs on the piece of the tail it passes."""
    way = spline([BOOK + [.02, .36, -.20], [.92, 2.82, -1.54], [.86, 3.18, -1.82], [.64, 3.58, -1.76], [.52, 3.80, -1.34]], 41)
    for i, f in enumerate((.04, .27, .48, .68, .88)):
        c = way[int(f * 40)]
        t = unit(way[min(int(f * 40) + 2, 40)] - way[max(int(f * 40) - 2, 0)])
        j = ("pelvis", "pelvis", "tail_004", "tail_005", "tail_005")[i]
        if b.lod == 3 and i % 2:
            continue
        o = unit(np.cross(t, X) + X * (.5, -.3, .8, .2, -.5)[i])
        q = np.cross(t, o)
        k = (1.15, 1.05, 1.0, .9, .85)[i]
        nu, nv = b.R(5, 2), b.R(3, 1)
        U, V = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij")
        jag = np.where(U == 0, r.uniform(-.010, .012, U.shape) * (b.lod < 2), 0)
        P = c + t * (((U - .5) * .28 + jag) * k)[..., None] + q * ((V - .5) * .20 * k)[..., None] + o * ((.030 * np.sin(U * 5 + i) + .022 * np.cos(V * 4 + i * 2) * U) * k)[..., None]
        b.grid(P, f"sheet{i % 3}", j, np.stack([V, U], -1), o, tag="page")


def stands_on(b, L):
    """What the book stands on: a line of signs that rises out of the plate behind the saddle."""
    if b.lod > 1:
        return
    way = spline([[.24, 1.50, -.90], [.40, 1.62, -.94], [.57, 1.86, -.99], [.70, 2.10, -1.02]], 9)
    for i in range(6):
        c = way[int(round(i * 1.5))]
        sign(b, i * 7 + 3, c, way[min(int(round(i * 1.5)) + 1, 8)] - way[max(int(round(i * 1.5)) - 1, 0)], [-.35, .2, -.9], .085 + .006 * i, "pelvis", .0070, tag="line")


def ink(b, L):
    """His ink: a small bottle in a silver holder on the back, on the side where the book isn't, and what is in it shines."""
    if b.lod > 1:
        return
    c, o, *_ = L.back.on(-.27, -.80)
    c = c + o * .085
    t = np.linspace(0, 1, 9)
    rr = np.array([.030, .046, .050, .050, .044, .026, .020, .021, .026])
    b.limb(c + o * (t * .125)[:, None], lambda a: np.interp(a, t, rr), "inkglass", "pelvis", 8, up=Z, tag="ink")
    g = np.linspace(0, 2 * math.pi, 13)
    ringed = lambda h, q: c + o * h + (X * np.cos(g)[:, None] + np.cross(o, X) * np.sin(g)[:, None]) * q
    for h, q in ((.004, .038), (.070, .050), (.126, .027)):
        wire(b, ringed(h, q), .0055, "pelvis", "trim", 4, "ink", 6, True)
    b.grid(np.stack([ringed(.120, .024), np.repeat((c + o * .112)[None], 13, 0)], 1), "rune", "pelvis", np.stack(np.meshgrid(g / 80, [.4, .6], indexing="ij"), -1), o, tag="ink")


# ------------------------------------------------------------------------------------------------ what goes from the animal
LAID = {}


def under(P, lead):
    T = LAID["L"].neck[0][1]
    return np.isin(lead, NECK[1:6]) | (lead == "tail_001") & ((P - T.a) @ T.t > .20)


def loses(name, a, lead, level):
    """The skin inside the quill, and the bristles that would stand through the glass."""
    if name == "hair":
        return np.isin(lead, NECK[:6] + ["claw_3_L", "claw_3_R", "pelvis"]) & (a["TEXCOORD_0"][:, 1] < .5)
    return under(a["POSITION"].astype(float), lead) if name in ("body", "limbs") else np.zeros(len(lead), bool)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(9)
    LAID["L"] = L
    quill(b, L, r)
    claws(b, L, r)
    mask(b, L)
    back(b, L)
    legs(b, L, r)
    book(b, BOOK, [-.12, .66, -.75], [0, .75, .66], "pelvis")
    pages(b, L, r)
    stands_on(b, L)
    ink(b, L)
    return L
