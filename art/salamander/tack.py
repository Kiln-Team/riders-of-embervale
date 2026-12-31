# SPDX-License-Identifier: MIT
"""The salamander's saddle: a low wide leather seat with a raised back, on a stitched flap; a loop of bound leather in front to hold on to (nothing goes to its mouth); a rust-red felt with a rolled edge; a red woven
blanket with gold stripes that hangs out behind the leg and ends in a fringe; a girth behind the arms with a double brass buckle, a second one further back; a strap round the neck before the arms with a round
brass ring, tied to the felt; leather stirrups. Made with the horse's own tools (art/model/forge.py), painted by paint_tack.py.

  blender -b --factory-startup --python-exit-code 1 --python art/salamander/tack.py -- <film.npz> <clay.npz> <work>          (art/kit/model/tack.py: what it writes; the space it is built in)"""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit.model import tack as t  # noqa: E402
import forge as f  # noqa: E402
from forge import R, Part, Surf, curve, lerp, resample, spline, ss  # noqa: E402
from kit.model.tack import L, cord, over, tube  # noqa: E402

t.begin("salamander", middle=.765, along=(-.80, 1.55), joint="seat", on=lambda q: q["clay.leg"] < .30)
ZC, foot, hand = t.ZC, t.foot, t.hand
unit = lambda x: x / np.maximum(np.linalg.norm(x, axis=-1, keepdims=True), 1e-9)
away = lambda x: np.stack([x[..., 0], 0 * x[..., 0], x[..., 2] - ZC], -1)


class Pile:
    """What already lies on the animal: rays end at the outermost of it."""

    def __init__(self, *layers):
        self.layers = layers

    def far(self, o, d, reach=1.5):
        r = [x.far(o, d, reach) for x in self.layers]
        return float(np.nanmax(r)) if not np.isnan(r).all() else float("nan")


def solid(S):
    """A layer as something rays can hit."""
    a, b = S.P.shape[:2]
    i = np.arange(a * b).reshape(a, b)
    return f.Target(S.P.reshape(-1, 3).tolist(), np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 4).tolist())


def sheet(under, front, back, top, low, off, smooth, hold, n=41, m=33):
    """A layer from the angle `top` down to low(along); front(down), back(down): its ends."""
    a, k = np.linspace(0, 1, n), np.linspace(0, 1, m)
    e = np.radians(lerp(top, low(a)[:, None], k[None]))
    O = np.zeros((n, m, 3))
    O[..., 1], O[..., 2] = lerp(front(k)[None], back(k)[None], a[:, None]), ZC
    D = np.stack([np.cos(e), 0 * e, np.sin(e)], -1)
    return Surf(f.raysurf(under, O, D, off, smooth, hold=hold), out=away)


def plate(p, S, nu, nv, island, rim="rim", **o):
    """Part.plate with an edge of its own stuff."""
    grid = Part.grid
    Part.grid = lambda self, G, isl, *a, **k: grid(self, G, rim if isl == "rim" else isl, *a, **k)
    try:
        return p.plate(S, nu, nv, island, **o)
    finally:
        Part.grid = grid


thin = lambda U, V, w=.06: np.clip(1 - np.minimum.reduce([U, 1 - U, 1 - V]) / w, 0, 1) ** 2          # towards three edges


# ------------------------------------------------------------------------------------------------ the pieces
def felt(T):
    S = sheet(T, curve([0, .4, .75, 1], [-.575, -.555, -.500, -.455]), curve([0, .4, 1], [.47, .47, .43]), 90, curve([0, .12, .5, 1], [28, 17, 13, 17]), .026, 10, .014)
    p = Part("felt", L, "near", mirror=True)
    M = S.moved(lambda U, V: -.012 * thin(U, V, .05))
    plate(p, M, R(20, 6), R(13, 4), "felt", rim="feltrim", thick=.018, lip=.012, edges="uUV", kind="felt")
    k = np.linspace(0, 1, 40)                                                                      # its front edge is rolled over
    for u, r in ((0., .025), (1., .019)):
        ro = resample(np.concatenate([M.at(0 * k + u, k) + M.normal(0 * k + u, k) * r * .15, M.normal(0 * k + u, k)], 1), R(20, 7))
        ro[0, 0] = ro[0, 3] = 0
        ro[1, 2] = ro[0, 2] - .3 * (ro[0, 2] - ro[1, 2])
        a = np.linspace(-.8, math.pi + .8, 8 if f.LOD[0] > .8 else 5)
        Part("feltroll", L, "near", mirror=True).sweep(ro[:, :3], np.stack([np.cos(a), np.sin(a)], 1) * r, "feltroll", up=unit(ro[:, 3:]), scale=1 + .10 * np.sin(np.linspace(0, 23, len(ro))))
    return S


HEM = curve([0, .5, 1], [-7, -5, -9])


def cloth(under):
    """It comes out from under the flap and hangs: below the widest place of the trunk straight down."""
    S = sheet(under, curve([0, .3, 1], [-.075, -.085, -.125]), curve([0, .3, 1], [.405, .415, .455]), 66, HEM, .014, 8, .008, 41, 41)
    P = S.P.copy()
    for j in range(1, P.shape[1]):
        P[:, j, 0] = np.maximum(P[:, j, 0], P[:, j - 1, 0] - .10 * np.maximum(P[:, j - 1, 2] - P[:, j, 2], 0) * (P[:, j, 2] < ZC + .10))
    k, a = np.linspace(0, 1, 41)[None], np.linspace(0, 1, 41)[:, None]
    P[..., 0] += .010 * np.sin(a * 15 + 1.1) * ss(.45, 1, k) + .012 * ss(.6, 1, k)                 # it falls in soft waves
    S = Surf(f.blur(P, 2), out=away)
    p = Part("cloth", L, "near", mirror=True)
    plate(p, S, R(18, 6), R(16, 5), "cloth", rim="clothrim", thick=.008, lip=.010, edges="uUV", kind="cloth")
    n, r = R(38, 11), np.random.default_rng(4)
    q = Part("fringe", L, "near", mirror=True)
    for i in range(n):
        u0, u1, long = i / n, (i + 1.35) / n, r.uniform(.050, .094)
        a = np.linspace(u0, min(u1, 1), 3)
        H, N = S.at(a, 0 * a + 1), S.normal(a, 0 * a + 1)
        c, lean = H.mean(0), r.uniform(-.020, .020)
        rows = []
        for g in np.linspace(0, 1, 4):
            w = H + (c - H) * (.55 * ss(0, .35, g) - .25 * np.sin(np.pi * g) + .20 * ss(.75, 1, g))
            w = w - N * .004 + N * [[.0], [.006], [.0]] * (1 - g) + [r.uniform(-.005, .005) * g + .004 * g, lean * g ** 1.5, -long * g]
            rows.append(w)
        G = np.stack(rows, 1)
        v = np.linspace(0, 1, 4) * .07
        uv = np.stack(np.meshgrid(np.linspace(0, .034, 3) + .041 * (i % 24), v, indexing="ij"), -1)
        q.grid(G, "fringe", flip=bool(np.cross(G[1, 0] - G[0, 0], G[0, 1] - G[0, 0]) @ N[1] < 0), uv=uv, size=(1.0, .072), band=True)
    return S


def flap(under):
    S = sheet(under, curve([0, .3, .7, 1], [-.500, -.490, -.420, -.330]), curve([0, .3, .7, 1], [.330, .325, .275, .190]), 90, curve([0, .15, .45, .80, 1], [37, 31, 27, 27, 32]), .012, 12, .006)
    p = Part("flap", L, "seat", mirror=True)
    plate(p, S.moved(lambda U, V: -.004 * thin(U, V, .05)), R(18, 6), R(12, 4), "flap", thick=.009, lip=.012, edges="uUV", kind="flap")
    k = np.linspace(0, 1, 50)
    cord(S.at(k, 0 * k + 1), S.normal(k, 0 * k + 1), 20)
    return S


seat_z = curve([-.47, -.41, -.34, -.25, -.15, -.04, .05, .13, .20, .255], [1.316, 1.300, 1.268, 1.246, 1.240, 1.243, 1.262, 1.305, 1.365, 1.405])
half = curve([-.47, -.38, -.20, .02, .255], [.125, .140, .185, .215, .205])
Y0, Y1 = -.465, .250


def seat(S):
    """Wide where one sits, narrower in front, its back a high round shell."""
    ny, ne = 49, 41
    yy, k_ = np.linspace(Y0, Y1, ny), np.linspace(0, 1, ne)
    low = curve([0, .15, .40, .65, .85, 1], [60, 53, 47, 45, 48, 56])(np.linspace(0, 1, ny))
    P = np.zeros((ny, ne, 3))
    for i, y in enumerate(yy):
        k = np.linspace(0, 2.0, 130)
        x = k * half(y)
        z = seat_z(y) - (.095 + .05 * ss(.08, .22, y)) * k ** 2.1 + .010 * np.exp(-((y + .10) / .16) ** 2) * ss(.25, .8, k) - .05 * np.maximum(k - 1.2, 0) ** 2
        an, rr = np.degrees(np.arctan2(z - ZC, x)), np.hypot(x, z - ZC)
        o = np.argsort(an)
        E = lerp(90., low[i], k_)
        rs = np.interp(E, an[o], rr[o])
        d = np.stack([np.cos(np.radians(E)), 0 * E, np.sin(np.radians(E))], -1)
        rf = np.empty(ne)                                                                          # what lies under it, along the same rays
        for j in range(ne):
            r = np.linspace(.30, .80, 21)
            h = np.array([over(S, y, max(d[j, 0] * v, 0)) for v in r])
            up = ZC + d[j, 2] * r - h
            rf[j] = np.interp(0, up, r) if (np.diff(up) > 0).all() else r[np.abs(up).argmin()]
        rf = f.blur(rf[:, None], 3)[:, 0] + .011
        w = .020
        P[i] = np.array([0, y, ZC]) + d * ((rs + rf + np.sqrt((rs - rf) ** 2 + w * w)) / 2)[:, None]
    P = lerp(P, f.blur(P, 4), .8)
    P[:, 0, 0] = 0
    Q = Surf(P, out=(0, 0, 1))
    p = Part("seat", L, "seat", mirror=True)
    plate(p, Q, R(19, 6), R(13, 4), "seat", thick=.012, lip=.012, edges="uUV", kind="seat")
    B = np.linspace(0, 1, 60)
    cord(Q.at(B, 0 * B + 1), Q.normal(B, 0 * B + 1), 22)
    for name, u, s, lean, r in (("front", 0., -1, .026, .023), ("back", 1., 1, .070, .024)):      # closed down to the flap, with a thick roll along the edge
        k = np.linspace(0, 1, 33)
        A, N = Q.at(0 * k + u, k), Q.normal(0 * k + u, k)
        g = np.linspace(0, 1, 9)
        G = np.empty((33, 9, 3))
        for i in range(33):
            z = min(over(S, A[i, 1], A[i, 0]) + .004, A[i, 2] - .002)
            ends = 1 - k[i] ** 3
            G[i, :, 0], G[i, :, 2] = A[i, 0] * (1 + .06 * g * ends), A[i, 2] - .006 + (z - A[i, 2] + .006) * g
            G[i, :, 1] = A[i, 1] + s * (lean * g ** .8 + .018 * np.sin(np.pi * g)) * ends
        b = Part(name, L, "seat", mirror=True)
        b.plate(Surf(G, out=(0, s, .1)), R(13, 4), R(4, 1), name, thick=.004, lip=.004, edges="", kind="wrap")
        ro = resample(np.concatenate([A + N * (r * .25) + [0, s * .008, 0], N], 1), R(19, 6))
        ro[0, 0] = ro[0, 3] = 0
        ro[1, 2] = ro[0, 2] - .3 * (ro[0, 2] - ro[1, 2])
        a = np.linspace(-.9, math.pi + .9, 9 if f.LOD[0] > .8 else 6 if f.LOD[0] > .4 else 4)
        Part(name + "_roll", L, "seat", mirror=True).sweep(ro[:, :3], np.stack([np.cos(a) * r, np.sin(a) * r], 1), "rolled", up=unit(ro[:, 3:]), scale=lerp(1.0, .55, np.linspace(0, 1, len(ro)) ** 2))
    return Q


def loop(Q):
    """What the hands hold: a loop of bound leather out of the seat's front, leaning ahead; its sides go through the fists."""
    x, y, z = hand + [-.053, -.073, -.028]                                                      # `hand` is the wrist: this is the middle of what the closed fist holds (art/dragon/riding.py: FIST), and there
    half_ = [[.108, -.425, 1.262], [.130, -.487, 1.288], [.141, -.560, 1.314], [x + .029, y + .011, z - .042], [x, y, z], [x - .027, y + .004, z + .040], [x - .061, y + .003, z + .062], [0, y + .003, z + .067]]          # it runs as the fist lies: up and in
    tube("grip", half_, [.027, .025, .0215, .0190, .0185, .0185, .0195, .0200], "roll", 17, 9)
    for p, n in (((.112, -.452, 1.276), (.15, -.35, .93)),):                                     # a cuff where it leaves the seat
        a = np.linspace(-.3, 2 * math.pi - .3, R(11, 5))
        d = unit(np.array([.10, -.9, .36]))
        s = unit(np.cross(d, [1, 0, 0]))
        c = np.cross(s, d)
        C = np.array(p) + (np.cos(a)[:, None] * c + np.sin(a)[:, None] * s) * .028
        Part("cuff", L, "seat", mirror=True).strap(C, unit(C - p), .034, .005, "strap", caps=False)


def ring(name, c, n, up, w, h, r, square=.0, skin="near", sides=7, m=22):
    """A brass ring round c in the plane across n: w wide across `up`, h high along it."""
    a = np.linspace(0, 2 * math.pi, R(m, 8), endpoint=False)
    n, up = unit(np.array(n, float)), np.array(up, float)
    up = unit(up - n * (up @ n))
    s = np.cross(up, n)
    q = 2 / (2 + 6 * square)
    P = np.array(c) + (np.sign(np.cos(a)) * np.abs(np.cos(a)) ** q * w / 2)[:, None] * s + (np.sign(np.sin(a)) * np.abs(np.sin(a)) ** q * h / 2)[:, None] * up
    b = np.linspace(0, 2 * math.pi, max(4, R(sides, 4)) + 1)
    Part(name, L, skin, mirror=True).sweep(P, np.stack([np.cos(b), np.sin(b)], 1) * r, "brass", up=np.broadcast_to(n, P.shape), closed=True)


def round_(under, y, th, lift=0., smooth=8, hold=.004):
    """A strap's way round the trunk: y (a number or one for each angle), degrees. Tight: it bridges hollows a little."""
    y = np.broadcast_to(np.asarray(y, float), th.shape)
    d = np.stack([np.cos(np.radians(th)), 0 * th, np.sin(np.radians(th))], 1)
    r = np.array([under.far((0, b, ZC), e) for b, e in zip(y, d)])
    bad = np.isnan(r)
    r[bad] = np.interp(np.flatnonzero(bad), np.flatnonzero(~bad), r[~bad])
    r = f.blur(np.maximum(f.blur(r[:, None], smooth)[:, 0], r)[:, None], 3)[:, 0] + hold + lift
    P = np.stack([d[:, 0] * r, y, ZC + d[:, 2] * r], 1)
    P[np.abs(np.abs(th) - 90) < 1e-6, 0] = 0
    return P, unit(away(P))


def girths(T, felt_):
    both = Pile(T, felt_)
    th = np.linspace(34, -90, 73)
    for k, (y, w) in enumerate(((-.425, .102), (.255, .080))):
        P, _ = round_(both, y, th)
        x = resample(P, R(24, 8))
        Part(f"girth{k}", L, "near", mirror=True).strap(x, unit(away(x)), w, .0065, "strapw", caps=False)
        if k:
            continue
        at = lambda a: (np.array([np.interp(-a, -th, P[:, i]) for i in range(3)]))
        for a in (6.5, -1.5):                                                                      # the double buckle
            c, n = at(a), unit(away(at(a)))
            v = unit(at(a + 2) - at(a - 2))
            ring("buckle", c + n * .012, n, v, .148, .056, .0072, .55)
        c, n, v = at(2.5), unit(away(at(2.5))), unit(at(4.5) - at(.5))
        if f.LOD[0] > .3:
            Part("tongue", L, "near", mirror=True).tube(np.stack([c - v * .050 + n * .013, c + n * .017, c + v * .062 + n * .015]), .0042, 5, "brass")
        for a, w2 in ((-9.5, .110), (13.0, .110)):                                                 # and the loops that keep its ends down
            c, n, v = at(a), unit(away(at(a))), unit(at(a + 2) - at(a - 2))
            s = np.cross(n, v)
            Q = np.array([c - s * w2 / 2 - n * .002, c - s * w2 / 2 + n * .010, c + n * .0135, c + s * w2 / 2 + n * .009, c + s * w2 / 2 - n * .002])
            Part("keeper", L, "near", mirror=True).strap(Q, np.array([-s, unit(n - s), n, unit(n + s), s]), .022, .004, "strap", caps=False)


def lies_on(T, X, wide=.030):
    """The skin's own normal under each point of a strap's way, taken over the strap's width: so it lies flat and not on an edge."""
    e, r = np.degrees(np.arctan2(X[:, 2] - ZC, X[:, 0])), np.hypot(X[:, 0], X[:, 2] - ZC)
    d = np.degrees(wide / r)

    def at(e, y):
        D = np.stack([np.cos(np.radians(e)), 0 * e, np.sin(np.radians(e))], 1)
        r = np.array([T.far((0, b, ZC), q) for b, q in zip(y, D)], float)
        ok = np.isfinite(r)                                                                      # a ray can slip through between two faces
        return np.stack([0 * y, y, 0 * y + ZC], 1) + D * np.interp(np.arange(len(r)), np.flatnonzero(ok), r[ok])[:, None]
    n = np.cross(at(e + d, X[:, 1]) - at(e - d, X[:, 1]), at(e, X[:, 1] + wide) - at(e, X[:, 1] - wide))
    n = unit(n * np.sign((n * away(X)).sum(1))[:, None])
    return unit(f.blur(n, 3))


def collar(T, felt_):
    """Round the neck before the arms, with a round ring on each side; two straps tie it to the felt."""
    th = np.linspace(90, -90, 91)
    y = -(1.075 + .135 * np.cos(np.radians(th)) ** 1.4)
    P, _ = round_(T, y, th, smooth=6)
    x = resample(P, R(34, 11))
    x[0, 0] = x[-1, 0] = 0
    x[0, 1], x[-1, 1] = x[1, 1], x[-2, 1]                                                        # straight across the middle: both halves meet edge to edge
    N = lies_on(T, x)
    N[[0, -1], 0] = 0
    x = x + unit(N) * .005                                                                       # over the folds of the neck, not through them
    x[[0, -1], 0] = 0
    Part("collar", L, "near", mirror=True).strap(x, unit(N), .100, .0075, "strapw", caps=False)
    at = lambda a: np.array([np.interp(-a, -th, P[:, i]) for i in range(3)])
    a = -4.
    c, n, v = at(a), unit(away(at(a))), unit(at(a + 3) - at(a - 3))
    ring("ring", c + n * .015, n, v, .150, .150, .0105, 0., m=26)
    for a2 in (8.0, -16.0):                                                                        # the strap's ends, folded round the ring
        c, n, v = at(a2), unit(away(at(a2))), unit(at(a2 + 2) - at(a2 - 2))
        q = np.linspace(-1, 1, 7)
        F = np.array([c + v * .036 * k + n * (.006 + .012 * (1 - k * k) ** .5 * (1 if (k > 0) == (a2 < 0) else .6)) for k in q])
        Part("fold", L, "near", mirror=True).strap(F, np.broadcast_to(n, F.shape), .094, .006, "strap", caps=False)
    B = Pile(T, felt_)                                                                             # back to the felt, from under the neck's strap
    k = np.linspace(0, 1, 25)
    el, yy = lerp(51.5, 67., k), lerp(-1.145, -.535, k)
    d = np.stack([np.cos(np.radians(el)), 0 * el, np.sin(np.radians(el))], 1)
    r = np.array([B.far((0, b, ZC), e) for b, e in zip(yy, d)], float)
    ok = np.isfinite(r)
    if not ok.all():
        print("TIE", (~ok).sum(), "of", len(r), "rays slipped through")
        r = np.interp(np.arange(len(r)), np.flatnonzero(ok), r[ok])
    r = f.blur(np.maximum(f.blur(r[:, None], 5)[:, 0], r)[:, None], 3)[:, 0] + .006
    X = np.array([0, 0, ZC]) + np.stack([0 * yy, yy, 0 * yy], 1) + d * r[:, None]
    near = lambda X: (lambda q: (x[q.argmin(1)], N[q.argmin(1)], q.min(1)))(np.linalg.norm(X[:, None] - x[None], axis=2))
    c, n, far = near(X)
    X = X - lies_on(T, X) * (.012 * (1 - ss(.050, .082, far)))[:, None]                       # its end goes in under the neck's strap
    X = resample(X, R(30, 7))
    _, n, far = near(X)
    w = ss(.05, .16, far)[:, None]
    Part("tie", L, "near", mirror=True).strap(X, unit(lies_on(T, X) * w + n * (1 - w)), .066, .007, "strap", caps=False)


def stirrup(under):
    """A strap from under the flap, and a ring of thick leather the foot stands in."""
    x, y, z = foot
    c = np.array([x + .012, y, z])
    B = np.array([[0, .150], [.048, .118], [.072, .060], [.074, .010], [.058, -.024], [0, -.030], [-.058, -.024], [-.074, .010], [-.072, .060], [-.048, .118]])
    Q = np.vstack([B, B[:1]])
    m = resample(spline(np.stack([Q[:, 0], 0 * Q[:, 0], Q[:, 1]], 1), 90), R(20, 8) + 1)[:-1]
    mid = np.array([0, 0, .055])
    Part("stirrup", L, "seat", mirror=True).sweep(m + c, np.array([(-.027, 0), (-.027, .006), (-.022, .010), (.022, .010), (.027, .006), (.027, 0), (-.027, 0)]), "strapw", up=unit((m - mid) * [1, 0, .8]), closed=True)
    th = np.linspace(40, 9, 25)
    W, n = round_(under, y, th, lift=.004, smooth=4)
    W = W[W[:, 2] > z + .20]
    W = np.vstack([W, [[(W[-1, 0] + c[0]) / 2 + .006, y, z + .178], [c[0], y, z + .152]]])
    W = resample(spline(W[::3] if len(W) % 3 == 1 else np.vstack([W[::3], W[-1:]]), 40), R(12, 5))
    d = np.gradient(W, axis=0)
    u = unit(np.stack([-d[:, 2], 0 * d[:, 0], d[:, 0]], 1))
    u = u * np.sign((u * [1, 0, .3]).sum(1))[:, None]
    Part("leather", L, "seat", mirror=True).strap(W, u, .064, .0065, "strap", caps=False)
    ring("eye", c + [0, 0, .158], (0, -1, 0), (0, 0, 1), .080, .040, .0060, .4, skin="seat", m=12, sides=5)


def rivets(Q, Fl):
    for S, us, v in ((Fl, (.07, .93), .90), (Q, (.10, .90), .93)):
        for u in us:
            Part("rivet", L, "seat", mirror=True).rivet(S.at(u, v), S.normal(u, v), .0095, .006, 7, "boss")


def parts():
    F = felt(t.T)
    on = Pile(t.T, solid(F))
    C = cloth(on)
    G = flap(Pile(t.T, solid(F), solid(C)))
    Q = seat(G)
    loop(Q), girths(t.T, solid(F)), collar(t.T, solid(F)), stirrup(Pile(t.T, solid(F), solid(C))), rivets(Q, G)


t.run(parts)


def hang():
    """The blanket's lower half swings on a joint of its own."""
    import json
    A = json.loads((t.work / "tack.json").read_text())["leather"]
    px = A["px"]
    for name, _ in t.LODS:
        q = dict(np.load(t.work / f"tack_{name}.npz"))
        uv, P = q["leather.uv"] * [1, -1] * px + [0, px], q["leather.P"]
        on = np.zeros(len(uv), bool)
        for isl in ("cloth", "fringe", "clothrim"):
            x, y, w, h = A["rect"][isl][:4]
            on |= (uv[:, 0] > x - 2) & (uv[:, 0] < x + w + 2) & ((uv[:, 1] > y - 2) & (uv[:, 1] < y + h + 2) if isl != "clothrim" else (uv[:, 1] > y - 1) & (uv[:, 1] < y + h + 1))
        k = (on * (1 - ss(.72, .95, P[:, 1])) * .92).astype("f4")
        for side, m in (("L", P[:, 0] > 0), ("R", P[:, 0] < 0)):
            j = t.names.index("cloth_" + side)
            i = np.flatnonzero(m & (k > .01))
            J, W = q["leather.J"][i], q["leather.W"][i] * (1 - k[i])[:, None]
            s = W.argmin(1)                                                                       # the weakest of the four gives way
            a = np.arange(len(i))
            W[a, s], J[a, s] = 0, 0
            W = W / np.maximum(W.sum(1, keepdims=True), 1e-9) * (1 - k[i])[:, None]
            W[a, s], J[a, s] = k[i], j
            q["leather.J"][i], q["leather.W"][i] = J, W
        np.savez(t.work / f"tack_{name}.npz", **q)
        print("HANG", name, int((k > .01).sum()))


hang()
