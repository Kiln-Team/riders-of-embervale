# SPDX-License-Identifier: MIT
"""Spellbound Barding on the gryphon. The arch-mage plucked it for his quills, and ever since, his book writes it back. Where the old blue armor is broken, its pages fold themselves into feathers; every barb is a line of writing. What is
not finished yet hangs over it in light, and on the wings the missing flight feathers are drawn from tip to root. Nobody told the book where the eagle ends: it writes feathers onto the lion as well, first whole ones, then light, at last
only a sketch, and there one of the mage's pens stands on its nib and is just drawing the next. Another it keeps where a scribe keeps it: behind its ear. At its breast hangs the inkwell.

Everything is stiff and goes with the joints under it. Nothing here moves by itself."""
import math

import numpy as np

from croc.armour.l2 import Move, Plate, crystal, lost, piece, sign, spin, thread  # noqa: F401
from croc.armour.shapes import X, Y, Z, curve, lerp, spline, ss, unit

from .body import Lay
from .l2_break import cells
from .l2_sheet import DRAFTS, HALVES, LIGHTS, PAGES, SOFT  # noqa: F401
from .t1 import NECK

COVERS = ("brow", "croup", "haunch", "shoulder", "arm", "fore", "wrist", "page")
HIND = ("pelvis", "spine_001", "spine_002", "spine_003", "spine_004", "belly", "tail_001", "tail_002", "thigh_L", "thigh_R", "pelvis_hip_L", "pelvis_hip_R", "breech_L", "breech_R")
FORE = NECK + ("shoulder_L", "shoulder_R", "upper_arm_L", "upper_arm_R", "bib", "hackle_L", "hackle_R")


# ------------------------------------------------------------------------------------------------ what is left of the crystal
NAPE, NOSE = 1.075, 1.662
EDGE = curve([1.075, 1.14, 1.20, 1.28, 1.36, 1.43, 1.49, 1.54, 1.59, 1.63, 1.662], [14, 20, 25, 27, 30, 38, 48, 52, 44, 28, 10])      # between the tufts, out over the brows, to a point on the beak's root


def brow(L, u, v):
    """The mask: u from its left edge (0) over the ridge to the right (1), v from the nape (0) to the beak (1). It lies close."""
    z, t = NAPE + (NOSE - NAPE) * np.asarray(v, float), 1 - 2 * np.asarray(u, float)
    phi = np.abs(t) * EDGE(z)
    ridge = .012 * np.exp(-((z - 1.52) / .07) ** 2) * np.exp(-((phi - .78 * EDGE(z)) / 8) ** 2) * ss(NOSE, 1.60, z)
    return L.head.at(z, np.sign(t) * phi, .008 + ridge + .010 * np.exp(-(phi / 8) ** 2) * ss(NAPE, 1.2, z) * ss(NOSE, 1.6, z))


def shield(v):
    """How broad a plate is on its way down: broad shoulders, a point below."""
    return np.maximum(np.sqrt(np.clip(1 - (np.maximum(np.asarray(v, float) - .36, 0) / .66) ** 2, 0, 1)), .10)


def surfaces(L):
    """name, side, plate, how much air, the joints it takes its weights from, how far its pieces have come apart"""
    lin, out = np.linspace, []
    v = lin(0, 1, 25)
    out.append(("croup", 1, Plate("croup", [[L.trunk.at(-.42 - .56 * q + .13 * (1 - np.sqrt(1 - .98 * u * u)) * q, u * (62 if q < .4 else 62 - 20 * ((q - .4) / .6) ** 2), 0) for q in v] for u in lin(1, -1, 33)], Y), .040, HIND, .05))
    for s in (1, -1):
        k = "L" if s > 0 else "R"
        t = L.limb["thigh", k]
        out.append(("haunch", s, Plate("haunch", [t.at(lerp(-.09, .38, v), 6 + 66 * shield(v) * g, 0) for g in lin(1, -1, 19)], X * s, s, flat=.25), .048, [f"thigh_{k}"], .03))
        T = L.neck
        out.append(("shoulder", s, Plate("shoulder", [T.at(lerp(.600, .175, v), s * (88 + 27 * shield(v) * g), 0) for g in lin(-1, 1, 19)], X * s, s, flat=.25), .042, FORE, .03))
        t = L.limb["forearm", k]
        out.append(("wrist", s, Plate("wrist", [t.at(lerp(.370, .550, v), 74 * shield(v) * g, 0) for g in lin(-1, 1, 19)], Z, s, flat=.1), .020, [f"forearm_{k}"], .03))
    return out


def wing_plate(L, name, x0, x1, back):
    """A guard on the arm of the left wing: u outwards along it, v from under its leading edge round it and back; behind it runs to a point at both ends."""
    T, w, u = L.wing, np.linspace(0, 1, 13), np.linspace(0, 1, 25)
    x = lerp(x0, x1, u)
    deep = back * (.30 + .70 * np.sin(math.pi * np.clip(u, 0, 1) ** .85) ** .8)
    s = lerp(-.055, deep[:, None], w[None])
    z = T.edge(x)[:, None] - np.maximum(s, .012)
    y = np.array([[T.top(a, b, .035) or np.nan for b in q] for a, q in zip(x, z)])
    for q in y:
        g = np.isfinite(q)
        q[:] = np.interp(np.arange(len(q)), np.flatnonzero(g), q[g])
    for _ in range(3):
        p = np.pad(y, 1, mode="edge")
        y = np.maximum((p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:] + 4 * y) / 8, y - .006)
    k = np.clip(-(s - .012) / .067, 0, 1)
    y, z = y - .070 * np.sin(k * math.pi / 2) ** 1.4, z + .022 * np.sin(k * 2.4)
    return Plate(name, np.stack([np.broadcast_to(x[:, None], y.shape), y, z], -1), Y, 1, flat=.08)


def put(b, name, pl, air, weights, apart, seed, r, thick=.013, tilt=4.5):
    """All pieces of one plate, each where it hangs now; what is lost is drawn in light; signs grip across a crack or two."""
    if b.lod == 3:
        nu, nv = {"croup": (4, 2), "fore": (2, 1)}.get(name, (2, 1))
        A, B = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij")
        P = pl.S.at(A, B, air)
        b.grid(P, name, weights(P.reshape(-1, 3)), np.stack([A, B], -1), tag=name, up=pl.S.n(A, B))
        return
    moves, mid = {}, pl.at(np.array([pl.w, pl.h]) / 2)
    for k, (P, E) in enumerate(pl.C):
        m = cells.middle(P)
        c, n = pl.at(m), pl.n(m)
        push = (c - mid) * apart
        moves[k] = mv = Move(c, n, air + r.uniform(-.006, .014), tilt, r, push - n * (push @ n))
        j = weights(c[None])[0]
        lost(b, pl, k, j, mv) if k in pl.lost else piece(b, pl, k, j, mv, thick=thick, seed=seed)
    for i, (q, along, across, pair) in enumerate(cells.held(name)):
        c, n = pl.at(q), pl.n(q)
        c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
        sign(b, seed * 3 + i * 5, c + n * .009, pl.at(q + across * .02) - pl.at(q - across * .02), n, .085 if name == "croup" else .058, weights(pl.at(q)[None])[0], .0046)


def crystals(b, L):
    r, f = np.random.default_rng(11), L.f
    for i, (name, s, pl, air, names, apart) in enumerate(surfaces(L)):
        put(b, name, pl, air, lambda P, n=names: f.skin(P, n), apart, 7 + i, r)
    for name, x0, x1, main in (("arm", .46, 1.06, "wing_arm"), ("fore", 1.12, 2.08, "wing_forearm")):
        pl = wing_plate(L, name, x0, x1, .215)
        for s, e in ((1, "L"), (-1, "R")):
            q = pl if s > 0 else mirror(pl)
            w = b.w(f"{main}_{e}")
            put(b, name, q, .018, lambda P, w=w: np.tile(w, (len(P), 1)), .02, 20 + (s < 0), np.random.default_rng(5), thick=.010, tilt=3.)
    u, v = np.meshgrid(np.linspace(0, 1, 41), np.linspace(0, 1, 49), indexing="ij")
    pl, j = Plate("brow", brow(L, u, v), Y, flat=.06), b.w("head")
    if b.lod == 3:
        A, B = np.meshgrid(np.linspace(0, 1, 5), np.linspace(0, 1, 6), indexing="ij")
        b.grid(brow(L, A, B) + Y * .012, "brow", j, np.stack([A, B], -1), tag="brow", up=np.tile(Y, (30, 1)))
        return
    moves = {}
    for k, (P, E) in enumerate(pl.C):
        m = cells.middle(P)
        c, n = pl.at(m), pl.n(m)
        back = ss(.45, .05, m[1] / pl.h)                                                    # towards the nape the pieces come loose, one after the other
        moves[k] = mv = Move(c, n, (.006 if k not in pl.lost else .026) + .022 * back + r.uniform(0, .004), .8 + 1.8 * back, r)
        lost(b, pl, k, j, mv) if k in pl.lost else piece(b, pl, k, j, mv, thick=.010, bevel=.0030, seed=5)
    for i, (q, along, across, pair) in enumerate(cells.held("brow")):
        c, n = pl.at(q), pl.n(q)
        sign(b, 2 + i * 4, (moves[pair[0]](c) + moves[pair[1]](c)) / 2 + n * .006, pl.at(q + across * .02) - pl.at(q - across * .02), n, .050, j, .0034)
    for s in (1, -1):                                                                        # what broke off trails back over the brow and beside the nape
        for i, (z0, p0, z1, p1, long, w) in enumerate(((1.40, 47, 1.24, 78, .15, .030), (1.335, 44, 1.17, 86, .13, .026), (1.09, 30, .98, 33, .15, .034), (1.05, 46, .93, 52, .13, .030))[:4 if b.lod < 2 else 2]):
            if s > 0 and z0 > 1.2:                                                           # there the pen is
                continue
            p, q = L.head.at(z0, s * p0, .020), L.head.at(max(z1, 1.0), s * p1, .026) + [0, 0, min(z1 - 1.0, 0)]
            crystal(b, p, q - p, np.cross(q - p, L.head.on(z0, s * p0)[1]), long, w, j, tag="wake")


def mirror(pl):
    """The same plate on the right wing."""
    q = Plate.__new__(Plate)
    q.__dict__.update(pl.__dict__)
    q.S = type(pl.S)(pl.S.P * [-1, 1, 1], None, Y)
    q.side = -1
    return q


# ------------------------------------------------------------------------------------------------ the feathers it writes
def card(b, c, n, t, w, l, isl, weights, lift=.004, tip=.012, keel=.008, roll=0., bow=0., tag="page", cut=1.):
    """One feather: c its root, n outwards, t towards its tip. Folded along its middle. cut: only so much of it, from the root."""
    n = unit(n)
    t = unit(np.asarray(t, float) - n * (np.asarray(t, float) @ n))
    q = np.cross(t, n)
    a = math.radians(roll)
    q, t = q * math.cos(a) + t * math.sin(a), t * math.cos(a) - q * math.sin(a)
    v = np.linspace(0, cut, (5, 3, 2, 2)[b.lod] + (1 if l > .5 and b.lod < 2 else 0))
    u = np.array([-1., 0, 1.]) if b.lod < 2 else np.array([-1., 1.])
    U, V = np.meshgrid(u, v, indexing="ij")
    d = lift + tip * V ** 1.4 + keel * (1 - np.abs(U)) - bow * (U * w / 2) ** 2 / 2
    P = np.asarray(c, float) + q * (U * w / 2)[..., None] + t * (V * l)[..., None] + n * d[..., None]
    b.grid(P, isl, weights(P.reshape(-1, 3)) if callable(weights) else weights, np.stack([(U + 1) / 2, V], -1), soft=True, tag=tag, up=np.tile(n, (P.shape[0] * P.shape[1], 1)))


def kind(b, x, r):
    """How far the book has come with a feather: 0 a whole page ... 1 a bare sketch."""
    if x < .34:
        return PAGES[int(r.integers(5))], "page"
    if x < .54:
        return HALVES[int(r.integers(4))], "page"
    if x < .86:
        return LIGHTS[int(r.integers(4))], "light"
    return DRAFTS[int(r.integers(2))], "light"


def breast(b, L, r):
    """A scholar's ruff: pages down to the strap, under it the last ones are only light."""
    T, f = L.neck, L.f
    W = lambda P: f.skin(P, FORE)
    big = b.big ** .45
    for i, h in enumerate(np.arange(1.215, .28, -.072 * big)):
        low = h < .72
        half = np.interp(h, [.28, .45, .62, .75, .95, 1.10, 1.22], [18, 32, 44, 62, 72, 60, 30])
        g = math.degrees(.080 * big * (1. if not low else 1.70) / float(np.linalg.norm(T.at(h, 0, 0) - T.at(h, 4, 0))) * 4 * math.pi / 180)
        for q in range(-int(half / g) - 2, int(half / g) + 3):
            a = (q + .5 * (i % 2) + r.normal(0, .07)) * g
            out = abs(a) / half + r.normal(0, .06)                                           # past 1 it is still the gryphon's own
            if out > 1.08 or (.36 < h < .60 and abs(a) < 14) or (low and r.random() < .34) or (h > 1.05 and r.random() < .30):
                continue
            x = r.normal(.10, .08) + .55 * ss(.70, 1.05, out) if not low else .64 + .9 * (.60 - h) + r.normal(0, .08)
            isl, tag = kind(b, x, r)
            k = r.uniform(.84, 1.16) * (1 - .12 * ss(.95, 1.2, h))
            c, o, up, side = T.on(h + r.normal(0, .010), a)
            card(b, c, o, -up, .128 * big * k ** .6, .300 * big ** .7 * k, isl, W, lift=.010 + .004 * (i % 2) + (.012 if low else 0), tip=(.030 if not low else .016) * r.uniform(.7, 1.3), keel=.013, roll=r.normal(0, 5) - .06 * a, tag=tag)


def lion(b, L, r):
    """And on over the lion, from the saddle to the root of the tail and down its flanks; there, by and by, the book has less to say."""
    T, f = L.trunk, L.f
    W = lambda P: f.skin(P, HIND)
    big = b.big ** .45
    for i, z in enumerate(np.arange(-.36, -1.34, -.088 * big)):
        s = (-z - .36) / .97
        g = math.degrees(.098 * lerp(.88, 1.36, ss(.25, .7, s)) * big / float(np.linalg.norm(T.at(z, 4, 0) - T.at(z, 0, 0)))) * 4 * math.pi / 180
        for q in range(-9, 10):
            a = (q + .5 * (i % 2) + r.normal(0, .06)) * g
            if abs(a) > np.interp(s, [0, .3, .7, 1], [66, 90, 100, 66]):
                continue
            x = .66 * s + .40 * ss(35, 95, abs(a)) + r.normal(0, .06)
            if x > .55 and r.random() < .14:
                continue
            c, o, back, _ = T.on(z, a)
            isl, tag = kind(b, x, r)
            k = r.uniform(.86, 1.14)
            card(b, c, o, -Z - Y * .25 * ss(20, 80, abs(a)), .128 * big * k ** .6, .280 * big ** .7 * k, isl, W, lift=.010 + .003 * (i % 2) + (.010 if tag == "light" else 0), tip=(.024 if abs(a) > 55 or not -.95 < z < -.40 else .010) * r.uniform(.7, 1.3), keel=.011, roll=r.normal(0, 5), tag=tag)
    for s, k in ((1, "L"), (-1, "R")):                                                       # on the thighs it has only just begun
        T = L.limb["thigh", k]
        for h, p in ((.36, 40), (.40, -30), (.44, 6), (.50, 44)):
            c, o, down, _ = T.on(h, p + 4 * s)
            card(b, c, o, down - Z * .35, .115 * big, .245 * big ** .7, DRAFTS[int(p > 0)] if h > .38 else LIGHTS[1], lambda P, n=k: f.skin(P, [f"thigh_{n}", f"lower_leg_{n}"]), lift=.018, tip=.010, roll=r.normal(0, 6), tag="light")
    T = L.tail                                                                                # a few along the tail, smaller and smaller
    names = [j for j in f.joints if j.startswith("tail")]
    for i, z in enumerate(np.arange(-1.36, -2.15, -.13 * big)):
        for q in ((-1, 1) if i % 2 else (0,)):
            c, o, *_ = T.on(z, q * 42)
            d = unit(T.at(z - .06, q * 42, 0) - T.at(z + .06, q * 42, 0))
            card(b, c, o, d, .085 * big * (1 - .05 * i), .19 * big ** .7 * (1 - .05 * i), kind(b, .60 + .05 * i, r)[0], lambda P: f.skin(P, names), lift=.016, tip=.014, tag="light")


def wings(b, L, r):
    """A row of pages behind the crystal of the arm; and of its flight feathers some are only written."""
    T, f = L.wing, L.f
    big = b.big ** .45
    for x0, x1 in ((.47, 1.05), (1.13, 1.86)):
        for row, (back, l, w0) in enumerate(((.120, .300, .124), (.225, .320, .130))):
            n = int(round((x1 - x0) / (w0 * .72 * big)))
            for i in range(n + 1):
                x = x0 + (x1 - x0) * (i + .5 * (row == 0) + r.normal(0, .06)) / (n + .5)
                z = float(T.edge(x)) - back
                y = T.top(x, z, .05)
                if y is None:
                    continue
                y2 = T.top(x + .05, z - l * .8, .06) or y
                m = r.uniform(.86, 1.14)
                isl, tag = kind(b, (.14 if row == 0 else .44) + .26 * (x - .5) / 1.6 + r.normal(0, .09), r)
                roll = r.normal(0, 4)
                for s, e in ((1, "L"), (-1, "R")):
                    t = np.array([s * (.10 + .18 * (x - .5)), (y2 - y) / (l * .8), -1])
                    n_ = unit(np.cross(np.cross(t, Y), t))
                    card(b, [s * x, y + .010 + .007 * (row == 0), z], n_ if n_[1] > 0 else -n_, t, w0 * big * m ** .6, l * big ** .5 * m * (1 - .34 * ss(1.55, 1.85, x)), isl, lambda P: T.skin(P, "arm"), lift=.002, tip=.016, keel=.010, roll=s * roll, tag=tag)
    for k, (j, isl) in enumerate((("secondary3", "long0"), ("secondary1", "long1"), ("primary03", "long0"), ("primary06", "long1"), ("primary09", "long0"))):
        q = f.parts["feather"]
        for e, s in (("L", 1), ("R", -1)):
            own = np.array([a.startswith(f"wing_{j}") and a.endswith(e) for a in f.joints])
            P = q["P"][(own[q["J"].astype(int)] * q["W"]).sum(1) > .6].astype(float)
            m = P.mean(0)
            u = np.linalg.svd(P - m, full_matrices=False)[2][0]
            u = u if u[2] < 0 or (abs(u[2]) < .3 and u[0] * s > 0) else -u
            h = (P - m) @ u
            a, z = m + u * lerp(np.percentile(h, 1), h.max(), .16), m + u * h.max()                # not from the wrist: there the rider's back is near when it is folded
            l = float(np.linalg.norm(z - a)) + .05
            n = np.linalg.svd(P - m, full_matrices=False)[2][2]
            n = n if n[1] > 0 else -n
            W = lambda C: f.parts and near(f, q, own, C)
            card(b, a + n * .010, n, u, .150, l, isl, W, lift=.014, tip=.0, keel=.004, tag="light")


def near(f, q, own, C):
    """The weights of the flight feather a card lies over."""
    m = (own[q["J"].astype(int)] * q["W"]).sum(1) > .6
    P, J, W = q["P"][m], q["J"][m].astype(int), q["W"][m]
    out = np.zeros((len(C), len(f.joints)))
    for i, c in enumerate(np.asarray(C, float)):
        k = ((P - c) ** 2).sum(1).argmin()
        np.add.at(out[i], J[k], W[k])
    return out / out.sum(1, keepdims=True)


# ------------------------------------------------------------------------------------------------ the mage's things
def quill(b, nib, d, n, joint, long=.36, tag="pen"):
    """A pen: nib its point, d along it, n which way its flat side looks."""
    d, k = unit(d), long / .42
    n = unit(n - d * (n @ d))
    card(b, nib, n, d, .080 * k, long, "pen", joint, lift=0., tip=.020, keel=.004, tag=tag)
    if b.lod < 3:
        q = np.linspace(0, .62, b.R(6, 2) + 1)[:, None]
        b.limb(np.asarray(nib, float) + d * q * long + n * (.004 + .020 * q ** 1.4), lambda t: np.interp(t, [0, .10, .16, 1], [.0008, .0050, .0056, .0030]) * k, "horn", joint, 6, up=n, tag=tag)


def pens(b, L):
    j = b.w("head")
    p, q = L.head.at(1.435, 85, .044), L.head.at(1.06, 74, .122)                                  # behind its left ear, where a scribe keeps it
    quill(b, p, q - p, L.head.on(1.2, 84)[1], j, .46)
    T = L.trunk                                                                               # and one that writes: it stands on its nib over the croup and is just drawing the next feather
    c, o, *_ = T.on(-1.115, 13)
    w = L.f.like(c, HIND)
    quill(b, c + o * .022, unit(o * .72 + Z * .62 + X * .30), unit(-Z * .7 + o * .6), w, .30)
    if b.lod < 2:
        a = np.linspace(0, 1, 7)
        P = np.array([T.at(-1.115 - .115 * t, 13 - 30 * t + 10 * math.sin(3 * t), .022) for t in a])
        n = np.array([T.on(-1.115 - .115 * t, 13 - 30 * t)[1] for t in a])
        s = np.cross(n, unit(np.gradient(P, axis=0))) * .017
        b.grid(np.stack([P - s, P + s], 1), "words", w, np.stack(np.meshgrid(a * .45, [0, 1], indexing="ij"), -1), soft=True, tag="light", up=n.repeat(2, 0))


def inkwell(b, L):
    """It hangs from the ring of the breast strap, and its ink is light."""
    T = L.neck
    c, o, up, side = T.on(.600, 0)
    j = L.f.like(c, NECK)
    down, top = unit(-up * .9 - Y * .4), c + o * .050
    m = b.R(12, 5) if b.lod < 3 else 5
    prof = lambda t: np.interp(t, [0, .10, .20, .34, .88, 1], [.024, .024, .020, .046, .052, .040])
    a = top + down * .050
    b.limb(a + down * np.linspace(0, .105, b.R(8, 3) + 1)[:, None], prof, "glass", j, m, up=o, tag="inkwell")
    if b.lod < 3:
        for t, r in ((.0, .029), (.022, .025)):
            g = np.linspace(0, 2 * math.pi, b.R(12, 6) + 1)
            b.limb(a + down * t + (side * np.cos(g)[:, None] + o * np.sin(g)[:, None]) * r, lambda q: 0 * q + .0050, "silver", j, 5, tag="inkwell")
        g = np.linspace(0, 2 * math.pi, b.R(10, 5) + 1)                                       # the little chain it hangs on
        for i in range(3 if b.lod < 2 else 1):
            q, x = top + down * (-.004 + .018 * i), side if i % 2 else o
            b.limb(q + (x * np.cos(g)[:, None] * .008 + down * np.sin(g)[:, None] * .013), lambda t: 0 * t + .0030, "silver", j, 4, tag="inkwell")
        crystal(b, a + down * .110, down, side, .032, .020, j, "silver", thick=.9, back=.5, tag="inkwell")


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(4)
    crystals(b, L)
    breast(b, L, r)
    lion(b, L, r)
    wings(b, L, r)
    pens(b, L)
    inkwell(b, L)
    return L
