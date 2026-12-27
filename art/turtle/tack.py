# SPDX-License-Identifier: MIT
"""The turtle's saddle: a captain's seat on the shell, low in front, with a high quilted back to lean on; a quilted blanket under it; a forked branch of driftwood in front, bound with thong where the hands
hold it (nothing goes to the turtle's mouth); a thick branch across the shell in front of the blanket, tied to it, for the feet; two straps over the shell and round under its edge; a rolled blanket behind the back. Made with the horse's own tools
(art/model/forge.py), painted with its leather (paint_leather.py).

  blender -b --factory-startup --python-exit-code 1 --python art/turtle/tack.py -- <film.npz> <clay.npz> <work>          (art/kit/model/tack.py: what it writes; the space it is built in)"""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit.model import tack as t  # noqa: E402
import forge as f  # noqa: E402
from forge import R, Part, Surf, curve, lerp, raysurf, resample, ss  # noqa: E402
from kit.model.tack import L, cord, over, tube  # noqa: E402

t.begin("turtle", middle=.90, along=(-.7, 1.7), joint="shell", on=lambda q: q["clay.plate"] >= 0)
ZC, foot, hand = t.ZC, t.foot, t.hand
WHOLE = f.Target(*(x.tolist() for x in t.trunk(np.load(t.clay))))                                  # shell and belly in one: what the straps go round

# ------------------------------------------------------------------------------------------------ the pieces
FRONT, BACK = curve([0, .35, .7, 1], [-1.19, -1.17, -1.08, -.98]), curve([0, .35, .7, 1], [-.10, -.10, -.14, -.22])      # the blanket's ends, from the back's middle down to its hem
seat_z = curve([-.95, -.92, -.87, -.80, -.72, -.60, -.50, -.41, -.33], [1.806, 1.802, 1.796, 1.790, 1.790, 1.812, 1.866, 1.955, 2.035])
half = curve([-.95, -.84, -.66, -.33], [.180, .195, .215, .205])
Y0, Y1 = -.945, -.345


def pad(T):
    n, m = R(18, 5), R(12, 3)
    a, el = np.linspace(0, 1, 37), np.linspace(90, 38, 29)
    k = np.linspace(0, 1, 29)
    O = np.zeros((37, 29, 3))
    O[..., 1], O[..., 2] = lerp(FRONT(k)[None], BACK(k)[None], a[:, None]), ZC
    e = np.radians(el)
    D = np.zeros_like(O)
    D[..., 0], D[..., 2] = np.cos(e), np.sin(e)
    away = lambda x: np.stack([x[..., 0], 0 * x[..., 0], x[..., 2] - ZC], -1)
    S = Surf(raysurf(T, O, D, .040, 14, hold=.022), out=away)
    p = Part("pad", L, "seat", mirror=True)
    W = lambda U, V: -.016 * np.clip(1 - np.minimum.reduce([U, 1 - U, 1 - V]) / .07, 0, 1) ** 2
    p.plate(S.moved(W), n, m, "pad", thick=.020, lip=.016, edges="uUV", kind="pad")
    return S


def seat(S):
    ny, ne = 45, 41
    yy, k_ = np.linspace(Y0, Y1, ny), np.linspace(0, 1, ne)
    low = curve([0, .15, .40, .65, .85, 1], [66, 59, 54, 55, 60, 68])(np.linspace(0, 1, ny))      # the skirt's lower edge, degrees over the shell's middle
    P = np.zeros((ny, ne, 3))
    for i, y in enumerate(yy):
        k = np.linspace(0, 2.1, 130)
        x = k * half(y)
        z = seat_z(y) - .085 * k ** 2.2 - .06 * np.maximum(k - 1.25, 0) ** 2
        an, rr = np.degrees(np.arctan2(z - ZC, x)), np.hypot(x, z - ZC)
        o = np.argsort(an)
        E = lerp(90., low[i], k_)
        rs = np.interp(E, an[o], rr[o])
        d = np.stack([np.cos(np.radians(E)), 0 * E, np.sin(np.radians(E))], -1)
        rf = np.empty(ne)                                                                          # the blanket under it, along the same rays
        for j in range(ne):
            r = np.linspace(.35, 1.25, 31)
            h = np.array([over(S, y, max(d[j, 0] * v, 0)) for v in r])
            up = ZC + d[j, 2] * r - h
            rf[j] = np.interp(0, up, r) if (np.diff(up) > 0).all() else r[np.abs(up).argmin()]
        rf = f.blur(rf[:, None], 3)[:, 0] + .012
        w = .020
        P[i] = np.array([0, y, ZC]) + d * ((rs + rf + np.sqrt((rs - rf) ** 2 + w * w)) / 2)[:, None]
    P = lerp(P, f.blur(P, 4), .8)
    P[:, 0, 0] = 0                                                                                 # both halves meet in the middle
    Q = Surf(P, out=(0, 0, 1))
    p = Part("seat", L, "seat", mirror=True)
    p.plate(Q, R(17, 5), R(13, 4), "seat", thick=.012, lip=.012, edges="uUV", kind="seat")
    B = np.linspace(0, 1, 60)
    cord(Q.at(B, 0 * B + 1), Q.normal(B, 0 * B + 1), 22)
    for name, u, s, lean, r in (("front", 0., -1, .030, .026), ("back", 1., 1, .070, .036)):      # closed down to the blanket, stuffed, with a thick roll along the edge
        k = np.linspace(0, 1, 33)
        A, N = Q.at(0 * k + u, k), Q.normal(0 * k + u, k)
        g = np.linspace(0, 1, 9)
        G = np.empty((33, 9, 3))
        for i in range(33):
            z = min(over(S, A[i, 1], A[i, 0]) + .004, A[i, 2] - .002)
            ends = 1 - k[i] ** 3
            G[i, :, 0], G[i, :, 2] = A[i, 0] * (1 + .06 * g * ends), A[i, 2] - .006 + (z - A[i, 2] + .006) * g
            G[i, :, 1] = A[i, 1] + s * (lean * g ** .8 + .016 * np.sin(np.pi * g)) * ends
        b = Part(name, L, "seat", mirror=True)
        b.plate(Surf(G, out=(0, s, .1)), R(13, 4), R(4, 1), name, thick=.004, lip=.004, edges="", kind="wrap")
        ro = resample(np.concatenate([A + N * (r * .25) + [0, s * .008, 0], N], 1), R(19, 6))
        ro[0, 0] = ro[0, 3] = 0
        ro[1, 2] = ro[0, 2] - .3 * (ro[0, 2] - ro[1, 2])
        uq = ro[:, 3:] / np.linalg.norm(ro[:, 3:], axis=1, keepdims=True)
        a = np.linspace(-.9, math.pi + .9, 9 if f.LOD[0] > .8 else 6 if f.LOD[0] > .4 else 4)
        Part(name + "_roll", L, "seat", mirror=True).sweep(ro[:, :3], np.stack([np.cos(a) * r, np.sin(a) * r], 1), "roll", up=uq, scale=lerp(1.0, .55, np.linspace(0, 1, len(ro)) ** 2))
    return Q


def fork(S):
    """A branch the sea has worn: out of the seat's front it rises ahead and parts in two; each arm goes through a fist, bound there, and ends bare."""
    x, y, z = hand + [-.030, -.070, -.018]                                                      # `hand` is the wrist: there the fist closes
    z0 = over(S, -.985, 0)
    tube("stem", [[.004, -.960, z0 - .05], [.006, -.985, z0 + .10], [.010, y + .020, z - .23], [.026, y + .008, z - .155]], [.040, .034, .031, .027], "bone", 9, 9)
    tube("grip", [[.018, y + .012, z - .180], [.052, y + .010, z - .115], [x - .012, y + .006, z - .055], [x, y, z], [x + .006, y - .010, z + .062]], [.028, .024, .0205, .0195, .0215], "roll", 11, 9)
    tube("arm", [[x + .004, y - .006, z + .046], [x + .012, y - .020, z + .105], [x + .034, y - .026, z + .158], [x + .040, y - .040, z + .205]], [.0200, .0180, .0135, .0040], "bone", 9, 8)
    tube("twig", [[x + .018, y - .022, z + .118], [x - .010, y - .040, z + .160], [x - .016, y - .062, z + .188]], [.0110, .0085, .0025], "bone", 5, 6)


def bar(S):
    """A branch as thick as an arm lies across the shell in front of the blanket: against it the feet stand, bound with thong there, and four thongs tie it to the blanket."""
    x, y, z = foot
    c = z - .062                                                                                   # its middle; what is bound round it is 0.046 thick
    tube("bar", [[0, y - .004, c + .002], [.16, y + .004, c + .004], [.34, y, c], [.50, y + .006, c - .006], [.60, y + .024, c - .012], [.68, y + .052, c + .014], [.715, y + .066, c + .040]], [.041, .042, .041, .038, .034, .025, .008], "bone", 15, 9)
    tube("tread", [[x - .095, y + .003, c + .001], [x, y, c], [x + .095, y + .003, c - .003]], [.045, .0465, .045], "roll", 6, 10)
    for v in (.165, .505):
        a = np.radians(np.linspace(62, 238, R(11, 5)))                                             # 0: behind, 90: on top, 180: in front
        n = np.stack([0 * a, np.cos(a), np.sin(a)], 1)
        P = np.array([v, y, c - .003]) + n * .046
        back = [[v, w, over(S, w, v) + .006] for w in (y + .20, y + .13)]
        P = np.concatenate([back, P])
        n = np.concatenate([[[0, 0, 1.]] * 2, n])
        Part("tie", L, "seat", mirror=True).strap(P, n, .036, .005, "strap", caps=False)


def hull(P):
    """The way a tight strap takes round these points: only where it bulges outward does it touch."""
    P = P[np.argsort(-np.arctan2(P[:, 1] - ZC, P[:, 0]))]
    out = []
    for p in P:
        while len(out) > 1 and np.cross(out[-1] - out[-2], p - out[-2]) >= 0:
            out.pop()
        out.append(p)
    return np.array(out)


def girths(T, S):
    for k, y in enumerate((-.30, -.62)):
        th = np.radians(np.linspace(43, -90, 134))
        r = np.array([np.nanmax([X.far((0, y, ZC), np.array([math.cos(a), 0, math.sin(a)])) or 0 for X in ((T, WHOLE) if a > -.3 else (WHOLE,))]) for a in th])
        bad = r > 1.32                                                                             # a leg that stands beside it
        r[bad] = np.interp(np.flatnonzero(bad), np.flatnonzero(~bad), r[~bad]) if (~bad).any() else 1.
        r += .012 + .030 * ss(math.radians(34), math.radians(46), th)                              # over the blanket's hem, then on the shell
        H = hull(np.stack([np.cos(th) * r, ZC + np.sin(th) * r], 1))
        P = resample(np.stack([H[:, 0], 0 * H[:, 0] + y, H[:, 1]], 1), R(26, 9))
        P[-1, 0] = 0
        d = np.gradient(P, axis=0)
        u = np.stack([-d[:, 2], 0 * d[:, 0], d[:, 0]], 1)
        u *= np.sign((u * (P - [0, y, ZC])).sum(1))[:, None]
        Part(f"girth{k}", L, "seat", mirror=True).strap(P, u / np.linalg.norm(u, axis=1, keepdims=True), .062, .007, "strapw", caps=False)


def blanket(S):
    """Rolled up behind the back, two straps round it."""
    y, r = -.215, .066
    x = np.linspace(0, .36, 12)
    z = np.array([over(S, y, v) for v in x])
    z = np.full(12, z.max()) - .025 * (x / .36) ** 2 + r * .90
    X = resample(np.stack([x, 0 * x + y, z], 1), R(8, 3))
    a = np.linspace(0, 2 * math.pi, max(5, R(12, 5)) + 1)
    p = Part("blanket", L, "seat", mirror=True)
    p.grid(X[:, None] + np.stack([0 * a, np.sin(a) * r, np.cos(a) * r], 1)[None], "blanket", flip=X, kind="pad")
    p.lathe(X[-1], (1, 0, 0), [(r, 0), (r * .9, .007), (r * .45, .001), (0, .005)], 12, "end")
    for v in (.15, .27):
        c = np.array([v, y, float(np.interp(v, x, z))])
        b = np.linspace(-.9, 2 * math.pi - 1.5, 15)
        n = np.stack([0 * b, np.cos(b), np.sin(b)], 1)
        Part("belt", L, "seat", mirror=True).strap(resample(c + n * (r + .001), R(13, 5)), resample(n, R(13, 5)), .030, .005, "strap", caps=False)


def parts():
    S = pad(t.T)
    Q = seat(S)
    fork(S), bar(S), girths(t.T, S), blanket(S)
    return Q


t.run(parts)
