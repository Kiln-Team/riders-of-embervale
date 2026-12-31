# SPDX-License-Identifier: MIT
"""The gryphon's tack, after its picture: a deep brown leather saddle with a high pommel and cantle in the hollow before the wings, a red blanket with a golden border and a fringe, two girths, the front one broad with a brass
buckle, and a strap round the breast that meets in a brass ring and runs on between the legs. No bridle: it is asked, not steered.

It is laid on the skin and what grows there: `pressed` lays the feathers under it flat and takes away those that nobody sees any more. `parts(level, order)` -> {leather, cloth, metal, fringe}; `python3 tack.py pictures`"""
import sys
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))
import game  # noqa: E402  first: other animals have one too
import gwing  # noqa: E402
import paint  # noqa: E402
from paint import lin, ramp, unit  # noqa: E402

MID = 1.30                                                              # the middle of the trunk, where the rays start
SEAT, FOOT = np.array([0, 1.70, .201]), np.array([.47, 1.10, .24])        # as the description has them (seat.dip, foot)
FRONT, BACK = .480, .020                                                 # the blanket, metres along the body
RING = np.array([0, 1.44, 1.33])
FINE = (1, .7, .45, .3)
_kept = {}


class Hull:
    """The skin's outer surface, asked by rays from the trunk's middle."""

    def __init__(self, P, F):
        near = (P[F][:, :, 2].min(1) > -.55) & (P[F][:, :, 2].max(1) < 1.0) & (P[F][:, :, 1].min(1) > .80)
        self.T = P[F[near]]

    def reach(self, a, z):
        a, z = np.broadcast_arrays(np.asarray(a, float), np.asarray(z, float))
        out = np.full(a.size, np.nan)
        for i, (w, zz) in enumerate(zip(a.ravel(), z.ravel())):
            T = self.T[(self.T[:, :, 2].min(1) <= zz) & (self.T[:, :, 2].max(1) >= zz)]
            A, B, C = T[:, 0], T[:, 1], T[:, 2]
            d, o = np.array([np.sin(w), np.cos(w), 0]), np.array([0, MID, zz])
            e1, e2 = B - A, C - A
            h = np.cross(d, e2)
            det = (e1 * h).sum(1)
            inv = 1 / np.where(abs(det) > 1e-12, det, np.inf)
            s = o - A
            u = (s * h).sum(1) * inv
            q = np.cross(s, e1)
            v, t = (q @ d) * inv, (e2 * q).sum(1) * inv
            t = t[(u > -1e-4) & (v > -1e-4) & (u + v < 1.0002) & (t > 0) & (t < .60)]
            if len(t):
                out[i] = t.max()
        return np.where(np.isnan(out), np.nanmedian(out), out).reshape(a.shape)

    @staticmethod
    def put(r, a, z):
        r, a, z = np.broadcast_arrays(r, a, z)
        return np.stack([np.sin(a) * r, MID + np.cos(a) * r, z], -1)


def even(A, times=2):
    """Cloth and leather don't follow every dent."""
    for _ in range(times):
        for ax in (0, 1):
            B = np.concatenate([np.take(A, [0], ax), A, np.take(A, [-1], ax)], ax)
            n = B.shape[ax]
            A = (np.take(B, range(0, n - 2), ax) + 2 * np.take(B, range(1, n - 1), ax) + np.take(B, range(2, n), ax)) / 4
    return A


def grid(V, box, skirt=None):
    """[n, m, 3] places -> P, UV, F. skirt: where the edge goes down to, so that the sheet has a thickness."""
    n, m = V.shape[:2]
    u, v = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m), indexing="ij")
    if skirt is not None:
        W = np.pad(skirt, ((1, 1), (1, 1), (0, 0)), mode="edge")
        W[1:-1, 1:-1] = V
        V, u, v = W, np.pad(u, 1, mode="edge"), np.pad(v, 1, mode="edge")
        n, m = n + 2, m + 2
    i = (np.arange(n - 1)[:, None] * m + np.arange(m - 1)).ravel()
    F = np.concatenate([np.stack([i, i + 1, i + m], 1), np.stack([i + 1, i + m + 1, i + m], 1)])
    x0, y0, x1, y1 = box
    return V.reshape(-1, 3), np.stack([x0 + (x1 - x0) * u, y0 + (y1 - y0) * v], -1).reshape(-1, 2), F


def outward(P, F):
    c = np.stack([0 * P[:, 2], 0 * P[:, 2] + MID, P[:, 2]], 1)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return F if (n * (P - c)[F].mean(1)).sum() > 0 else F[:, ::-1]


def tube(C, r, box, sides=8, flat=1.0, across=None, closed=False):
    """A round (or flat) bar along the line C."""
    C = np.asarray(C, float)
    T = unit(np.gradient(C, axis=0)) if not closed else unit(np.roll(C[:-1], -1, 0) - np.roll(C[:-1], 1, 0))[np.r_[0:len(C) - 1, 0]]
    A = np.tile(np.array(across if across is not None else (0, 0, 1.)), (len(C), 1)) if np.ndim(across) < 2 else np.asarray(across)
    A = unit(A - T * (A * T).sum(1, keepdims=True))
    B = np.cross(T, A)
    w = np.linspace(0, 2 * np.pi, sides + 1)
    V = C[:, None] + (A[:, None] * np.cos(w)[None, :, None] + B[:, None] * np.sin(w)[None, :, None] * flat) * np.broadcast_to(np.asarray(r, float), (len(C),))[:, None, None]
    P, UV, F = grid(V, box)
    c = V.mean(1).repeat(sides + 1, 0)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return P, UV, F if ((P[F].mean(1) - c[F[:, 0]]) * n).sum() > 0 else F[:, ::-1]


def strap(C, N, wide, thick, box, puff=.25):
    """A flat strap along C that lies with its underside at C; N: which way it looks."""
    T = unit(np.gradient(C, axis=0))
    N = unit(N - T * (N * T).sum(1, keepdims=True))
    B = np.cross(N, T)
    x = np.array([-1, -.72, 0, .72, 1.])
    top = C[:, None] + B[:, None] * (x * wide)[None, :, None] + N[:, None] * (thick * np.array([.55, .95, 1 + puff, .95, .55]))[None, :, None]
    P, UV, F = grid(top, box, C[:, None] + B[:, None] * (x * wide)[None, :, None] - N[:, None] * .012)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    k = cKDTree(C).query(P[F].mean(1))[1]
    return P, UV, F if (n * N[k]).sum() > 0 else F[:, ::-1]


def knob(p, n, r, high, box, sides=6):
    """A rivet."""
    n = unit(np.asarray(n, float))
    a = unit(np.cross(n, [.3, .5, .8]))
    b = np.cross(n, a)
    w = np.arange(sides) / sides * 2 * np.pi
    ring = p + (a * np.cos(w)[:, None] + b * np.sin(w)[:, None]) * r
    P = np.vstack([ring - n * .004, p + n * high])
    F = np.array([(i, (i + 1) % sides, sides) for i in range(sides)])
    x0, y0, x1, y1 = box
    return P, np.vstack([np.c_[(x0 + x1) / 2 + (x1 - x0) * .4 * np.cos(w), (y0 + y1) / 2 + (y1 - y0) * .4 * np.sin(w)], [[(x0 + x1) / 2, (y0 + y1) / 2]]]), F


def bezier(P, n):
    """A soft line through places."""
    P = np.asarray(P, float)
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    from scipy.interpolate import CubicSpline
    return CubicSpline(t, P, axis=0)(np.linspace(0, t[-1], n))


def edge_back(d):
    """Where the blanket ends behind, for degrees from straight up: in front of the wing's root, and farther back below it."""
    return BACK + .045 * ramp(abs(d), 12, 30) * (1 - ramp(abs(d), 62, 86)) - .075 * ramp(abs(d), 70, 95)


# where on the leather's picture: the seat, the flap, the skirt, plain hide, broad strap, narrow strap
SEATBOX, FLAPBOX, SKIRTBOX, HIDE, BROAD, NARROW = (.01, .01, .49, .49), (.51, .01, .99, .49), (.01, .51, .49, .74), (.52, .52, .98, .60), (.01, .765, .99, .835), (.01, .845, .99, .895)
BRASS = (.10, .10, .60, .60)


def laid(level):
    """All of it at rest -> {leather, cloth, metal, fringe}: P, UV, F, held (how much of a corner sits on the seat; the rest on the skin under it)."""
    if level in _kept:
        return _kept[level]
    f = game.Fine()
    hull, tree = Hull(f.P, f.F), f.t
    k = lambda n, lo=2: max(lo, int(round(n * FINE[level])))  # noqa: E731
    out = {n: [] for n in ("leather", "cloth", "metal", "fringe")}

    def add(to, what, held, body=True):
        P, UV, F = what
        out[to].append(dict(P=P, UV=UV, F=F, held=np.broadcast_to(np.asarray(held, float), (len(P),)).copy()))
    WIDE = 102
    # ---- the blanket
    n, m = k(34) + 1, k(12) + 1
    d = np.linspace(-WIDE, WIDE, n)[:, None] * np.ones(m)
    v = np.linspace(0, 1, m)[None] * np.ones((n, 1))
    lo, hi = edge_back(d), FRONT - .050 * ramp(abs(d), 60, WIDE)
    a, z = np.radians(d), lo + (hi - lo) * v
    r = even(hull.reach(a, z), 3)
    off = .024 + .004 * np.sin(z * 31 + d * .06) * ramp(abs(d), 40, 80)
    top = Hull.put(r + off, a, z)
    P, UV, F = grid(top, (.0, .0, 1., 1.), Hull.put(r + .004, a, z))
    rim = UV.reshape(n + 2, m + 2, 2)[:, :2]                                   # under the cantle its bright binding was all one saw of it, a pale sickle: there it ends in its dark border
    rim[..., 1] = np.where(abs(np.pad(d, 1, mode="edge")[:, :2]) < 34, .045, rim[..., 1])
    add("cloth", (P, UV, outward(P, F)), np.pad((.75 * (1 - ramp(abs(d), 30, 70))), 1, mode="edge").ravel())
    # its fringe: along the lower edge, and a hand's breadth up in front and behind
    if level < 2:
        def tassels(line, down, count):
            C = bezier(line, count * 2 + 1)
            for i in range(count):
                p, q = C[2 * i], C[2 * i + 2]
                e = np.array([p + (p - q) * .15, q + (q - p) * .15])
                X = np.concatenate([e, e + down * .030, e + down * .064 + unit(q - p) * .004])
                uv = np.array([(0, 0), (1, 0), (0, .5), (1, .5), (0, 1), (1, 1.)])
                I = np.array([(0, 2, 1), (1, 2, 3), (2, 4, 3), (3, 4, 5)])
                g = np.cross(X[I[:, 1]] - X[I[:, 0]], X[I[:, 2]] - X[I[:, 0]]).sum(0)
                out_ = unit(np.array([p[0], p[1] - MID, 0]))
                out["fringe"].append(dict(P=X, UV=uv, F=I if g @ out_ > 0 else I[:, ::-1], held=np.zeros(6), N=np.tile(out_, (6, 1))))
        for s in (0, -1):
            low = top[s] + unit(top[s] - np.array([0, MID, 0]) - top[s] * [0, 0, 1]) * .002
            tassels(low, np.array([0, -1., 0]) * 1.0 + np.array([.10 if s else -.10, 0, 0]), k(15, 6))
    # ---- the saddle: seat with pommel and cantle
    n, m = k(20) + 1, k(18) + 1
    u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, m), indexing="ij")
    d = u * (50 - 6 * v)
    a = np.radians(d)
    zc, half = .222, .198
    z = zc + v * (half - .030 * np.abs(u) ** 2.4)
    r = even(hull.reach(a, z), 5)
    back = float(hull.reach(0., SEAT[2])) + MID
    thick = max(SEAT[1] - back, .034)
    say = 1 - np.abs(u) ** 2.2
    rise = np.where(v > 0, .118 * np.clip((v - .15) / .85, 0, 1) ** 1.9 * say ** 1.7, .110 * np.clip((-v - .15) / .85, 0, 1) ** 1.8 * say ** .7)
    off = .036 + (thick - .036) * (1 - np.abs(u) ** 1.5) + rise + .007 * np.sqrt(np.clip(1 - u * u, 0, 1))
    top = Hull.put(r + off, a, z)
    P, UV, F = grid(top, SEATBOX, Hull.put(r + .022, a, z))
    add("leather", (P, UV, outward(P, F)), 1.)
    for e, rad in ((-1, .017), (0, .015)):                                # a roll along the edge of pommel (-1) and cantle (0)
        C = top[:, e] + np.array([0, .002, .004 if e else -.004])
        w = np.clip(1 - np.abs(np.linspace(-1, 1, n)) ** 6, .35, 1)
        add("leather", tube(C, rad * w, (.53, .53, .97, .59), 8 if level == 0 else 5), 1.)
    if level < 2:                                                         # rivets below the two rolls, and one big knob on the pommel
        for e, ins in ((-2, 1), (1, 1)):
            for i in range(1, n - 1, 2 if level == 0 else 4):
                p = top[i, e]
                q = np.cross(top[i + 1, e] - top[i - 1, e], top[i, min(e + 1, m - 1) if e > 0 else e + 1] - top[i, e - 1])
                q = q if q @ (p - np.array([0, MID, p[2]])) > 0 else -q
                add("metal", knob(p, q, .0085, .006, BRASS), 1.)
    for s in (1, -1):
        # ---- the skirt under the leg, and the flap over it
        for lo, hi, zz, h0, h1, lift, box in ((34, 92, .235, .175, .135, .033, FLAPBOX), (30, 66, .220, .185, .115, .045, SKIRTBOX)):
            n, m = k(12) + 1, k(10) + 1
            u, v = np.meshgrid(np.linspace(0, 1, n), np.linspace(-1, 1, m), indexing="ij")
            wave = (1 - .30 * ramp(np.abs(v), .55, 1.) * u ** 2)                 # rounded below
            a = s * np.radians(lo + (hi - lo) * u * wave)
            z = zz + v * (h0 + (h1 - h0) * u ** 1.5) + .02 * u
            r = even(hull.reach(a, z), 4)
            P, UV, F = grid(Hull.put(r + lift + .004 * np.sin(np.pi * u) * (1 - v * v), a, z), box, Hull.put(r + lift - .016, a, z))
            add("leather", (P, UV, outward(P, F)), np.pad(1 - .70 * ramp(u, .2, 1.), 1, mode="edge").ravel())
        # ---- the strap down to the stirrup, and the stirrup
        p0, p1 = (Hull.put(hull.reach(s * np.radians(g), zz) + o, s * np.radians(g), zz) for g, zz, o in ((60, .22, .052), (88, .235, .058)))
        p2 = np.array([s * (FOOT[0] - .015), FOOT[1] + .155, FOOT[2]])
        C = bezier([p0, p1, p2], k(9) + 1)
        n_ = np.stack([C[:, 0], (C[:, 1] - MID) * .3, 0 * C[:, 0]], 1)
        add("leather", strap(C, n_, .021, .006, NARROW), 1.)
        w = np.linspace(-.5 * np.pi, 1.5 * np.pi, (k(22) // 2) * 2 + 1)
        c = np.array([s * FOOT[0], FOOT[1] + .060, FOOT[2]])
        ring = np.stack([c[0] + .074 * np.cos(w) * (1 - .25 * np.clip(np.sin(w), 0, 1)), c[1] + np.where(np.sin(w) < 0, -.064 * np.abs(np.sin(w)) ** .35, .100 * np.sin(w)), np.full(len(w), c[2])], 1)
        add("metal", tube(ring, np.where(np.sin(w) < -.5, .020, .0095), BRASS, 6 if level == 0 else 4, .6, (0, 0, 1), closed=True), 1.)
    # ---- two girths, the broad one with a buckle on each side
    for z0, half, box, up in ((.275, .046, BROAD, 1), (.060, .026, NARROW, 0)):
        n = k(30) + 1
        a = np.radians(np.linspace(80, 280, n))
        r = even(np.repeat(hull.reach(a, z0)[:, None], 3, 1), 3)[:, 1]
        C = Hull.put(r + .010, a, z0)
        C[:, 1] -= .004
        N = np.stack([np.sin(a), np.cos(a), 0 * a], 1)
        add("leather", strap(C, N, half, .011, box), 0.)
        if level < 3:
            for s in (1, -1):
                g = s * np.radians(112)
                o = Hull.put(hull.reach(g, z0) + .026, g, z0)
                N1, T1 = np.array([np.sin(g), np.cos(g), 0]), np.array([np.cos(g) * s, -np.sin(g) * s, 0])
                hw, hl = half * 1.28, half * (.95 if up else 1.2)
                q = [(1, 1), (1, -1), (-1, -1), (-1, 1), (1, 1)]
                corner = np.array([o + np.array([0, 0, 1.]) * hw * x + T1 * hl * y for x, y in q])
                L = np.concatenate([corner[i] + (corner[i + 1] - corner[i]) * np.linspace(.08, .92, 3)[:, None] for i in range(4)] + [corner[:1] * .92 + corner[1:2] * .08])
                add("metal", tube(L, .0085 if up else .006, BRASS, 6 if level == 0 else 4, .8, N1, closed=True), 0.)
                add("metal", tube(np.linspace(o - T1 * hl, o + T1 * hl * 1.05, 3) + N1 * .006, .0055, BRASS, 5 if level == 0 else 3, 1, N1), 0.)
                if level == 0:
                    for j in range(3):
                        g2 = s * np.radians(124 + 6 * j)
                        add("metal", knob(Hull.put(hull.reach(g2, z0) + .022, g2, z0), [np.sin(g2), np.cos(g2), 0], .006, .004, BRASS), 0.)
    # ---- the breast strap: from the saddle round the shoulders into a ring, and from there between the legs to the girth
    def on_skin(C, off, n):
        C = bezier(C, n)
        for _ in range(3):
            j = tree.query(C, k=12)[1]
            N = unit(f.N[j].mean(1))
            h = ((f.P[j] - C[:, None]) * N[:, None]).sum(2).mean(1)
            C = C + N * h[:, None]
            C[1:-1] = .25 * C[:-2] + .5 * C[1:-1] + .25 * C[2:]
        N = np.stack([np.convolve(np.pad(N[:, i], 2, mode="edge"), np.ones(5) / 5, "valid") for i in range(3)], 1)
        return C + unit(N) * np.asarray(off).reshape(-1, 1), unit(N)
    n = k(26) + 1
    for s in (1, -1):
        way = np.array([(.262, 1.640, .42), (.345, 1.600, .60), (.360, 1.545, .80), (.310, 1.490, 1.00), (.200, 1.455, 1.19), (.030, 1.440, 1.330)]) * [s, 1, 1]
        t = np.linspace(0, 1, n)
        C, N = on_skin(way, .034 + .012 * ramp(t, .0, .2) * (1 - ramp(t, .85, 1.)), n)
        add("leather", strap(C, N, .024, .009, NARROW), np.repeat(np.pad(np.clip(1 - 5 * t, 0, 1), 1, mode="edge"), 7))
        if level < 2:
            for q in (.30, .52, .74) if level == 0 else ():
                i = int(q * (n - 1))
                add("metal", knob(C[i] + N[i] * .010, N[i], .0085, .006, BRASS), 0.)
            i = 2
            T1 = unit(C[i + 1] - C[i - 1])
            B1 = np.cross(N[i], T1)
            w = np.linspace(0, 2 * np.pi, 13 if level == 0 else 7)
            add("metal", tube(C[i] + N[i] * .012 + (T1 * np.cos(w)[:, None] * .026 + B1 * np.sin(w)[:, None] * .036), .0065, BRASS, 6 if level == 0 else 4, 1, N[i], closed=True), 1.)
    C, N = on_skin([(0, 1.400, 1.335), (0, 1.250, 1.270), (0, 1.070, 1.080), (0, .930, .800), (0, .885, .500), (0, .890, .290)], .030, k(18) + 1)
    add("leather", strap(C, N, .022, .009, NARROW), 0.)
    i = tree.query(RING, k=30)[1]
    N = unit(f.N[i].mean(0))
    c = f.P[i].mean(0) * [0, 1, 1] + N * .046
    up = unit(np.array([0, 1., 0]) - N * N[1])
    w = np.linspace(0, 2 * np.pi, k(20, 6) + 1)
    add("metal", tube(c + (up * np.cos(w)[:, None] + np.cross(up, N) * np.sin(w)[:, None]) * .054, .0095, BRASS, 8 if level == 0 else 5, 1, N, closed=True), 0.)
    done = {}
    for name, L in out.items():
        if not L:
            continue
        o = np.cumsum([0] + [len(q["P"]) for q in L])
        q = {a: np.concatenate([p[a] for p in L]) for a in ("P", "UV", "held")} | {"F": np.concatenate([p["F"] + b for p, b in zip(L, o)])}
        P, F = q["P"], q["F"]
        if name != "fringe":
            F = F[np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) > 1e-9]
            g = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
            key = np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].ravel()
            q["F"], q["N"] = F, unit(np.stack([np.bincount(key[F].ravel(), np.repeat(g[:, i], 3), key.max() + 1) for i in range(3)], 1)[key])
        else:
            q["N"] = np.concatenate([p["N"] for p in L])
        done[name] = q
    _kept[level] = done
    return done


STAYS = ("root", "pelvis", "spine")                                        # straps go with the trunk; of the front legs' and the neck's moves they take only a little


def hung(P, held, order, f, W):
    """Which joints the tack goes with."""
    d, j = f.t.query(P, k=8)
    w = 1 / (d + .01)
    D = (W[j] * (w / w.sum(1, keepdims=True))[..., None]).sum(1)
    D = D * np.array([1. if n.startswith(STAYS) else .35 if n.startswith(("shoulder", "bib")) else .10 if n.startswith(("upper_arm", "neck", "hackle")) else 0. if not n.startswith("belly") else .5 for n in order])
    D = D / np.maximum(D.sum(1, keepdims=True), 1e-6)
    D = D * (1 - held)[:, None]
    D[:, order.index("seat")] += held
    return D


def parts(level, order):
    f = game.Fine()
    W = game.weighed(f.J, f.w, f.names, order)
    return {n: dict(P=q["P"], N=q["N"], UV=q["UV"], F=q["F"], D=hung(q["P"], q["held"], order, f, W)) for n, q in laid(level).items()}


def pressed(plume, corners, tack=None, across=3):
    """The feathers under the tack: laid flat, and those that lie wholly under it left out. plume: P, F and the rest a corner; corners: how many corners a feather has (they follow one another, `across` to a row)."""
    tack = tack or laid(0)
    f = game.Fine()
    X, H = [], []
    for name in ("cloth", "leather"):
        q = tack[name]
        T = q["P"][q["F"]]
        g = np.array([(a, b, 5 - a - b) for a in range(6) for b in range(6 - a)]) / 5
        S = np.einsum("gk,tkd->gtd", g, T).reshape(-1, 3)
        d, j = f.t.query(S)
        X.append(f.P[j]), H.append(((S - f.P[j]) * f.N[j]).sum(1))
    X, H = np.concatenate(X), np.concatenate(H)
    ok = (H > -.01) & (H < np.where(X[:, 2] < .36, .20, .075))                # the seat bridges the hollow of the back; the pommel stands over the neck, but does not lie on it
    t, H = cKDTree(X[ok]), H[ok]
    P = plume["P"].copy()
    d, j = f.t.query(P)
    h = ((P - f.P[j]) * f.N[j]).sum(1)
    far, i = t.query(f.P[j], k=16)
    low = np.where(far < .034, H[i], 9).min(1) - .012                        # the lowest of the tack over this place
    under = low < 1
    n = len(P) // corners
    push = np.where(under, np.minimum(np.maximum(low, .009) - h, 0), 0)
    row = push[:n * corners].reshape(n, -1, across).min(2)                                # a feather gives way as a whole row, and what follows goes with it, or it crumples
    for k in range(1, row.shape[1]):
        row[:, k] = np.minimum(row[:, k], .75 * row[:, k - 1])
    for k in range(row.shape[1] - 2, 0, -1):
        row[:, k] = np.minimum(row[:, k], .45 * row[:, k + 1])
    here = P[:n * corners, 1] < 2.2                                                  # the face's small ones have fewer corners and nothing lies on them
    push[:n * corners] = np.where(here, np.repeat(row.ravel(), across), push[:n * corners])
    P = P + f.N[j] * np.maximum(push, .001 - h * (push < 0) - 9 * (push >= 0))[:, None]
    u = under[:n * corners].reshape(n, corners)
    gone = (u.mean(1) > .45) & (u[:, :corners // 2].mean(1) > .5)                    # one that is rooted outside and only slips under stays
    keep = np.ones(len(P), bool)
    keep[:n * corners] = ~np.repeat(gone, corners)
    to = np.cumsum(keep) - 1
    F = plume["F"][keep[plume["F"]].all(1)]
    return {k: (P if k == "P" else v)[keep] for k, v in plume.items() if k != "F"} | {"F": to[F]}


def off_seat(wing, order):
    """The wing's feathers without those that come through the seat when it is folded."""
    q = parts(0, order)["leather"]
    T = q["P"][q["F"]]
    T = T[(T[:, :, 2].min(1) > .02) & (T[:, :, 2].max(1) < .36) & (T[:, :, 1].min(1) > 1.5)]
    shut = gwing.pose(**gwing.perked(dict(fold=1., raise_=2.)))
    M = np.array([shut.get(k, np.eye(4)) for k in order])
    F, n = wing["F"], len(wing["P"])
    X = np.einsum("nab,nb->na", np.einsum("nj,jab->nab", wing["D"], M)[:, :3], np.c_[wing["P"], np.ones(n)])
    X = np.concatenate([X, X[F].mean(1)])                                           # its corners and the middles of its triangles
    a, b, c = T[:, 0], T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]
    A = b[:, 0] * c[:, 2] - c[:, 0] * b[:, 2]
    bad = np.zeros(len(X), bool)
    for i in np.flatnonzero(((X > T.reshape(-1, 3).min(0) + [0, 0, .08]) & (X < T.reshape(-1, 3).max(0) + .04)).all(1)):
        d = X[i] - a
        with np.errstate(all="ignore"):
            u, v = (d[:, 0] * c[:, 2] - c[:, 0] * d[:, 2]) / A, (b[:, 0] * d[:, 2] - d[:, 0] * b[:, 2]) / A
        y = (a[:, 1] + u * b[:, 1] + v * c[:, 1] - X[i, 1])[(u >= 0) & (v >= 0) & (u + v <= 1)]
        bad[i] = len(y) > 0 and y.max() < .006
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    card = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[F[:, 0], F[:, 0]], np.r_[F[:, 1], F[:, 2]])), (n, n)), False)[1]
    out = np.unique(np.r_[card[np.flatnonzero(bad[:n])], card[F[bad[n:], 0]]])
    keep = ~np.isin(card, out)
    to = np.cumsum(keep) - 1
    return {k: v[keep] for k, v in wing.items() if k != "F"} | {"F": to[F[keep[F[:, 0]]]]}, len(out)


# ------------------------------------------------------------------------------------------------------------------------- paint
def spots(n, cell, rng):
    a = rng.normal(size=(max(2, n // cell),) * 2)
    y = np.arange(n) / n * len(a)
    i = y.astype(int)
    f = y - i
    f = f * f * (3 - 2 * f)
    g = lambda p, q: a[(i + p) % len(a)][:, (i + q) % len(a)]  # noqa: E731
    return (g(0, 0) * (1 - f)[:, None] + g(1, 0) * f[:, None]) * (1 - f) + (g(0, 1) * (1 - f)[:, None] + g(1, 1) * f[:, None]) * f


def bump(H, k):
    gy, gx = np.gradient(H)
    return unit(np.stack([-gx * k, gy * k, np.ones_like(H)], -1)) * .5 + .5


def pictures(size=2048):
    coat = paint.COATS[game.COAT]
    rng = np.random.default_rng(12)
    y, x = np.mgrid[:size, :size] / size + .5 / size
    half = lambda a: a.reshape(size // 2, 2, size // 2, 2, -1).mean((1, 3))  # noqa: E731
    lay = lambda C, m, col: C * (1 - m[..., None]) + col * m[..., None]  # noqa: E731
    soft = lambda e, a, b, s=.0015: ramp(e, a - s, a + s) * (1 - ramp(e, b - s, b + s))  # noqa: E731
    # ---- the blanket. x across the back from one lower edge to the other (1.24 m), y along it from behind to the front (.46 m)
    X, Y = x * 1.24, y * .46
    th = 2 * np.pi / .0052
    weave = .5 + .25 * np.sin(X * th) * np.sign(np.sin(Y * th / 2)) + .25 * np.sin(Y * th)
    red, deep, gold, dark = (lin(k) for k in coat["cloth"])
    e = np.minimum(np.minimum(X, 1.24 - X), np.minimum(Y, .46 - Y))
    n1, n2 = spots(size, 300, rng), spots(size, 40, rng)
    C = np.ones((size, size, 1)) * red * (1 + .10 * n1 + .06 * n2)[..., None]
    C = lay(C, soft(e, 0, .010), gold)
    C = lay(C, soft(e, .014, .066), deep)
    C = lay(C, soft(e, .066, .074), gold)
    side = np.where(np.minimum(X, 1.24 - X) < np.minimum(Y, .46 - Y), Y, X)
    q = np.abs((side / .046) % 1 - .5) * 2                                  # a feather's barbs run round the border
    zig = soft(e - .026 - .022 * q, -.0035, .0035)
    C = lay(C, zig * soft(e, .015, .065), gold)
    dots = soft(np.hypot((side / .046 + .5) % 1 - .5, (e - .029) / .046), -1, .085, .02)
    C = lay(C, dots * soft(e, .015, .065), gold)
    # a spread wing on each side, woven in gold: seven feathers out of one point
    fig = np.zeros((size, size))
    for cx in (.30, .94):
        s = 1 if cx < .6 else -1
        px, py = (X - cx) * s, Y - .245
        for i, (g, ln) in enumerate(zip(np.radians([-62, -42, -22, 0, 22, 42, 62]), (.052, .066, .078, .084, .078, .066, .052))):
            a, b = -(px * np.cos(g)) + py * np.sin(g), px * np.sin(g) + py * np.cos(g)
            t = np.clip((a - .014) / ln, 0, 1)
            w = .0088 * np.sin(np.pi * t ** .7) ** .8
            fig = np.maximum(fig, ramp(w - abs(b), -.0008, .0012) * (a > .014) * (a < .014 + ln) * (1 - .8 * ramp(.0016 - abs(b), 0, .0010)))
        fig = np.maximum(fig, soft(np.hypot(px, py), -1, .009, .001))
    C = lay(C, fig * ramp(e, .08, .085), gold)
    worn = np.clip(.5 * n2 + .7 * spots(size, 90, rng) - .75, 0, 1)
    C = C * (.70 + .45 * weave)[..., None] * (1 - .25 * worn)[..., None] + dark * .25 * worn[..., None]
    rib = zig + dots + fig + soft(e, 0, .010) + soft(e, .066, .074)
    H = weave * 1.0 + 1.2 * np.clip(rib, 0, 1) + .25 * spots(size, 5, rng)
    game.save("cloth_albedo.png", half(np.clip(C, 0, 1)), True)
    game.save("cloth_normal.png", unit(half(bump(H, .55)) * 2 - 1) * .5 + .5)
    game.save("cloth_orm.png", half(np.stack([.78 + .22 * weave, .92 - .14 * np.clip(rib, 0, 1), np.zeros_like(x)], -1)))
    # ---- leather
    grain = .5 * spots(size, 7, rng) + .4 * spots(size, 14, rng) + .3 * spots(size, 4, rng)
    hide, light, thread = (lin(k) for k in coat["leather"])
    C = hide * (1 + .12 * grain + .20 * spots(size, 160, rng) + .10 * spots(size, 50, rng))[..., None]
    H, rough = .45 * grain, .50 + .05 * grain
    crack = np.clip(np.abs(spots(size, 22, rng) + .5 * spots(size, 11, rng)) * -9 + .45, 0, 1)
    C, H = C * (1 - .28 * crack)[..., None], H - .5 * crack
    for box, big in ((SEATBOX, 1), (FLAPBOX, 1), (SKIRTBOX, 1), (HIDE, 0), (BROAD, 0), (NARROW, 0)):
        x0, y0, x1, y1 = box
        m = (x >= x0 - .008) & (x < x1 + .008) & (y >= y0 - .004) & (y < y1 + .004)
        d = np.minimum(np.minimum(x - x0, x1 - x) if big else 9, np.minimum(y - y0, y1 - y))
        rim = 1 - ramp(d, .002, .020 if big else .010)
        C = np.where(m[..., None], C + (light - C) * (.55 * rim)[..., None], C)
        if box == HIDE:
            continue
        for at in ((.020, .031) if big else (.0115,)):
            run = np.where(np.minimum(x - x0, x1 - x) < np.minimum(y - y0, y1 - y), y, x) if big else x
            groove = np.exp(-((d - at) / .0022) ** 2) * m
            st = m * ramp(.0016 - np.abs(d - at), -.0004, .0006) * (((run * 110) % 1) < .62)
            C = lay(C * (1 - .40 * groove)[..., None], st, thread)
            H = H - 1.5 * groove + 2.0 * st
    # tooling on the flap: the same seven feathers, pressed in
    fig = np.zeros((size, size))
    x0, y0, x1, y1 = FLAPBOX
    px, py = ((x - x0) / (x1 - x0) - .60) * .40, ((y - y0) / (y1 - y0) - .5) * .33
    for g, ln in zip(np.radians([-62, -42, -22, 0, 22, 42, 62]), (.055, .070, .082, .088, .082, .070, .055)):
        a, b = -(px * np.cos(g)) + py * np.sin(g), px * np.sin(g) + py * np.cos(g)
        t = np.clip((a - .014) / ln, 0, 1)
        w = .0092 * np.sin(np.pi * t ** .7) ** .8
        rim = np.exp(-((np.abs(b) - w) / .0011) ** 2) * (a > .012) * (a < .014 + ln)
        fig = np.maximum(fig, np.maximum(rim, .6 * np.exp(-(b / .0009) ** 2) * (t > 0) * (t < .95)))
    m = (x > x0) & (x < x1) & (y > y0) & (y < y1)
    fig = fig * m
    C, H = C * (1 - .45 * fig)[..., None], H - 1.8 * fig
    seat = (x < .5) & (y < .5)
    shine = np.exp(-(((x - .25) / .11) ** 2 + ((y - .22) / .10) ** 2)) * seat
    C, rough = C * (1 - .25 * shine)[..., None], rough - .14 * shine - .05 * ramp(grain, .3, 1.)
    game.save("leather_albedo.png", half(np.clip(C, 0, 1)), True)
    game.save("leather_normal.png", unit(half(bump(H, .50)) * 2 - 1) * .5 + .5)
    game.save("leather_orm.png", half(np.stack([1 - .25 * crack, np.clip(rough, .25, 1), np.zeros_like(x)], -1)))
    if game.COAT != game.FIRST:                                         # the same fittings in another metal
        from PIL import Image
        m = np.asarray(Image.open(game.TEX / "metal_albedo.png").convert("RGB")) / 255.
        m = np.where(m <= .04045, m / 12.92, ((m + .055) / 1.055) ** 2.4).mean(-1, keepdims=True)
        game.save("metal_albedo.png", np.clip(m / m.mean() * lin(coat["metal"]) * .8, 0, 1), True)
    print("TACK painted")


if __name__ == "__main__":
    if "pictures" in sys.argv:
        pictures()
    else:
        for i in range(4):
            print(i, {k: (len(q["P"]), len(q["F"])) for k, q in laid(i).items()})
