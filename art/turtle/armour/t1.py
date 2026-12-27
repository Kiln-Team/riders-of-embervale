# SPDX-License-Identifier: MIT
"""Patched Hide Barding on the turtle: the beast's mouth is the door of the house. The turtle looks out between its fangs, and when it is frightened it goes back into the mouth to sleep; the roof is thatched with the hide, the poles cross over it.

The beast is the horse's, the scorpion's and the crocodile's, only as wide as a door. Its mouth hangs on the joint `collar`: that one stays where it is when the head goes in, and turns a little with the neck when the turtle looks round, so
the fangs always leave the neck its room. All that lies on the roof belongs to the one stiff shell."""
import math

import numpy as np

from .beast import DARK, LONG, MID, PALE, SOFT, Beast, Patch, Way, bone, cross, hairy, horn, wound  # noqa: F401
from .shapes import X, Y, Z, Skin, curve, lerp, spline, ss, unit
from .t4 import LIMBS, PARTS, Lay  # noqa: F401

TWO = (DARK, MID)
SIDE = 39                                                                                   # from here round the back to the same place on the other side the roof is thatched; ahead of it is the door
TOP = curve([39, 50, 72, 84, 96, 110, 180], [26, 27, 31, 40, 55, 63, 65])                   # so high the thatch goes: in front it stays under the saddle, on the roof moss and ferns look out


def noise1(seed, n=64):
    v = np.random.default_rng(seed).uniform(-1, 1, n)
    return lambda x: np.interp(np.asarray(x, float) % (n - 1), np.arange(n), v)


# ------------------------------------------------------------------------------------------------ the thatch
#          from  to (round the house)  top  hem (height)  over the shell; seed; how many tufts, how many in the fringe
HIDES = ((45, 118, 99, -5, .030, 1, 226, 76), (109, 190, 34, -6, .040, 2, 168, 84), (183, 252, 34, -6, .032, 3, 206, 74), (244, 315, 99, -5, .042, 4, 226, 76),
         (76, 146, 99, 22, .060, 5, 185, 70), (139, 214, 56, 21, .070, 6, 185, 72), (236, 277, 99, 22, .062, 7, 120, 44),
         (97, 172, 99, 44, .088, 8, 112, 58), (165, 262, 99, 43, .096, 9, 135, 72))


def sheet(H, a0, a1, e0, e1, d, seed, n=41, m=49):
    """One hide on the roof: u down the roof, v round the house; its hem and its sides are torn."""
    q = [noise1(seed * 7 + i) for i in range(4)]
    U, V = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m), indexing="ij")
    A = a0 + (a1 - a0) * V + 2.2 * (q[0](U * 9 + 3) * (1 - V) ** 4 + q[1](U * 9 + 3) * V ** 4)
    hi = np.minimum(e0, TOP(np.abs((A + 180) % 360 - 180)))
    lo = (np.maximum(e1, H.rim(A) - 8) if e1 < 5 else e1) + 2.6 * q[2](V * (a1 - a0) / 6 + 9)
    E = hi + (lo - hi) * U
    return Skin(H.at(A, E, d + .012 * ss(.6, 1, U)), "shell", np.repeat(H.C[None], n, 0)), (lambda a, e: ((np.interp(e, [e1, min(e0, float(TOP(abs((a + 180) % 360 - 180))))], [1, 0])), (a - a0) / (a1 - a0)))


def thatch(b, L, r):
    H = L.house
    up = (.0, .002, .008, .016)[b.lod]
    for k, (a0, a1, e0, e1, d, seed, n, m) in enumerate(HIDES):
        S, place = sheet(H, a0, a1, e0, e1, d + up, seed)
        nv = max(6, int((a1 - a0) / 7))
        S.lay(b, "hide", 5, nv, 0., lambda u, v: np.stack([u * .55 + .1 * (k % 4), v * .9 + .05], -1), tag="hide", least=(3, 5))
        bare = {4: [Patch(S, place(91, 33), (.205, .185), 1, "brand", -90)], 6: [Patch(S, place(256, 36), (.205, .165), 2, "dark", 14)], 1: [Patch(S, place(157, 12), (.165, .145), 5, "quiltpatch", -10)]}.get(k, [])
        for p in bare:
            p.lay(b)
            p.sewn(b, .0070, .034, .066)
        hem = lambda u, v: ss(.35, .95, u)

        def where(u, v):                                                                    # few under the next course, many where none lies over it
            a, e = (a0 + (a1 - a0) * v + 180) % 360 - 180, (1 - u) * 40
            over = ((np.abs(a) > 84) & ((a > -122) | (a < -148))) if e1 < 5 else ((a > 100) | (a < -100)) if e1 < 40 else 0 * a > 1
            return np.where(over, .30 + .70 * ss(.05, .40, u), 1.)
        hairy(b, S, n, r, lambda u, v: lerp(.24, .34, hem(u, v)), .150, 1, lambda u, v: .25 * np.sin(v * 9 + k), .20, TWO, where, bare=bare, droop=.55, seg=2, twist=.45, tag="thatch", tone=lambda u, v: lerp(.80, .22, hem(u, v)))
        for row, (lo, long) in enumerate(((.90, .30), (.985, .25))[b.lod > 2:]):                         # its hem: long bundles, cut off by nobody
            c = m // 2
            u, v = np.clip(lo + r.uniform(-.04, .012, c), 0, 1), (np.arange(c) + r.random(c)) / c
            b.fur(S.at(u, v, .006), S.n(u, v), S.flow(u, v, 1, .22 * np.sin(v * 11 + k), .10), long * r.uniform(.8, 1.35, c), .150, (MID + LONG[:1]) if (row + k) % 3 else (DARK + LONG), "shell", seed=300 + 10 * k + row, droop=.75, seg=2, twist=.35, tag="fringe")
        c = int(m * .62)                                                                    # its upper edge, where no other hide covers it
        v = (np.arange(c) + r.random(c)) / c
        u = r.uniform(.0, .035, c)
        v = v[where(u, v) > .9]
        u = u[:len(v)]
        b.fur(S.at(u, v, .010) - S.flow(u, v, 1, 0, 0) * .035, S.n(u, v), S.flow(u, v, 1, .3 * np.sin(v * 13 + k), .16), r.uniform(.17, .27, len(v)), .140, DARK + MID[:2], "shell", seed=350 + k, droop=.35, seg=2, twist=.5, tag="crest")
        for v, s in ((.0, -1), (1., 1)) if b.lod < 3 else ():                                                     # its sides, ragged over the next one
            c = 9 if e1 < 5 else 7
            u, door = (np.arange(c) + r.random(c)) / c, (k, s) in ((0, -1), (3, 1))         # at the door they hang straight down: the stone rim is thick there
            b.fur(S.at(u, 0 * u + v), S.n(u, 0 * u + v), S.flow(u, 0 * u + v, 1, s * (.0 if door else .8), .15), r.uniform(.16, .26, c), .130, DARK + MID, "shell", seed=400 + 10 * k + s, droop=.4, seg=2, tag="fringe")


def seams(b, L):
    """Where two hides meet somebody has sewn them together, badly."""
    if b.lod > 1:
        return
    H = L.house
    for a, e0, e1, d in ((113.5, 21, 6, .058), (247, 21, 6, .058), (168.5, 60, 47, .112), (142, 41, 26, .086)):
        for i, e in enumerate(np.arange(e0, e1, -3.4 * (1, 1.8)[b.lod])):
            for s in (1, -1):
                p, q = H.at(a - 3.0 * s, e + 1.4, d), H.at(a + 3.0 * s, e - 1.4, d)
                cross(b, p, q, H.on(a, e)[1], .0085, "shell", .020 + .010 * (s > 0), "seam")


def quilt(b, L, r):
    """The charred quilt under it hangs out from under the hem."""
    H = L.house
    q = noise1(77)
    fold = lambda x: 1 - np.abs(np.asarray(x) % 2 - 1)
    for k, (a0, a1) in enumerate(((40, 137), (133, 229), (225, 320))):
        U, V = np.meshgrid(np.linspace(0, 1, 13), np.linspace(0, 1, 61), indexing="ij")
        A = a0 + (a1 - a0) * V
        low = H.rim(A) - 13 + 2.2 * q(A / 4)
        up = (14, 14, H.rim(A) + 1, H.rim(A) - 1)[b.lod]                                     # with few points it would come through the hide: then only its hem is there
        S = Skin(H.at(A, up + (low - up) * U, .014 + .018 * U ** 2), "shell", np.repeat(H.C[None], 13, 0))
        S.lay(b, "quilt", 3 if b.lod < 2 else 1, 15, 0., lambda u, v: np.stack([fold(u * .5 + .1), fold(v * 2.3 + .001) * .98], -1), "quilt", least=(1, 7))
        n = 26
        v = (np.arange(n) + r.random(n)) / n
        u = 0 * v + .985
        b.fur(S.at(u, v, .004), S.n(u, v), S.flow(u, v, 1, r.uniform(-.3, .3, n), .05), r.uniform(.07, .15, n), .095, ("rag0", "rag1"), "shell", seed=90 + k, droop=.6, seg=1, tag="hem")


# ------------------------------------------------------------------------------------------------ the hut's poles, crossed over the smoke hole
KNOT = np.array([-.03, 2.27, -.80])                                                         # there they cross


def poles(b, L, r):
    H = L.house
    top = []
    for k, (a, e, far, rr) in enumerate(((84, 56, .40, .030), (-79, 57, .33, .027), (146, 50, .44, .032), (-139, 48, .30, .028))):
        foot = H.at(a, e, .02)
        d = unit(KNOT - foot)
        side = unit(np.cross(d, Y)) * (.034, -.034, .036, -.030)[k] + Y * (.0, .03, .055, .085)[k]
        end = KNOT + side + d * far
        P = spline(np.array([foot - d * .10, foot + d * .02, lerp(foot, KNOT + side, .55) + Y * .02 * (-1) ** k, KNOT + side, end]), b.R(12, 2) + 1)
        P = np.vstack([P[:1] - d * .002, P, P[-1:] + d * .002])                             # sawn off, not a pipe: both ends closed
        shut = lambda q: np.where((q < 1e-6) | (q > 1 - 1e-6), .001, 1.)
        if k == 1:                                                                          # one of them is a rib of the beast
            b.limb(P, lambda q: (.036 - .020 * q ** 2) * shut(q), "jaw", "shell", 7, tag="pole")
        else:
            b.limb(P, lambda q: rr * (1 - .28 * q + .05 * np.sin(q * 23 + k)) * shut(q), "wood", "shell", 7, tag="pole")
        top.append((end, d))
        if b.lod < 2:                                                                       # tied down where it stands
            wound(b, foot + d * .10, d, rr + .004, 3, .055, "shell", .0125, tag="lash")
    e, d = top[2]                                                                           # one was a spear once
    t = np.linspace(0, 1, b.R(8, 2) + 1)[:, None]
    b.blade(e + d * (.36 * t - .05), unit(np.cross(d, X)), .088, .018, "iron", "shell", lambda x: np.where(x < .28, .35 + .65 * np.sin(np.pi / 2 * np.clip(x / .28, 0, 1)), 1.02 * (1 - (np.maximum(x - .28, 0) / .72) ** 1.7)), "blade")
    if b.lod < 3:
        wound(b, e - d * .03, d, .025, 4, .055, "shell", .0095, tag="lash")
        b.limb(KNOT + Y * .055 + np.array([[-.062, -.02, 0], [0, 0, 0], [.062, .02, 0]]) if b.lod else KNOT + Y * .055 + np.linspace(-.066, .066, 7)[:, None] * unit([1, .3, .2]), lambda q: .066 * np.sqrt(np.maximum(1 - (2 * q - 1) ** 2, .02)), "rope", "shell", 8, tag="lash")
        for q, (t_, w) in enumerate(((unit([1, .25, .2]), .075), (unit([-.3, .35, 1]), .080))):       # and the knot that holds them all
            wound(b, KNOT + Y * (.045 + .02 * q), t_, w, 4, .085, "shell", .0165, tag="lash", other=w * .80)
    e, d = top[0]
    c = e - d * .06
    b.rag(c - Y * .01, [.25, -1, -.45], unit(np.cross(d, Y)), .42, .20, "rag0", "shell", None, 0., .045, "rag", 3, 7)
    b.rag(c - Y * .01 - d * .03, [.05, -1, -.15], unit(np.cross(d, Y)) + Z * .4, .27, .13, "rag1", "shell", None, 0., .040, "rag", 2, 6)
    if b.lod < 2:
        wound(b, c, d, .026, 3, .040, "shell", .0085, "cord", "lash")


# ------------------------------------------------------------------------------------------------ the door: its upper jaw
HEAD = Way((0, 1.425, 1.585), (0, math.tan(math.radians(22)), 1), 0)
FANG = [(.350, 1.790, 1.930), (.465, 1.668, 1.995), (.660, 1.565, 2.030), (.825, 1.415, 2.015), (.890, 1.225, 1.950), (.860, 1.055, 1.870)]


def door(b, L, r):
    B = Beast("collar", HEAD, (2.42, 1.16, 1.16))
    feet = lambda P: 1 - .74 * ss(.10, .19, np.abs(P[..., 0])) * ss(.62, .50, np.abs(P[..., 0])) * ss(1.42, 1.48, P[..., 1]) * ss(1.86, 1.74, P[..., 2])        # the rider's feet stand right behind it
    B.head(b, r, FANG, .070, ((.10, 95, .24, .75, DARK, None), (.045, 100, .28, .55, MID, None), (.0, 100, .30, .30, DARK, None), (.0, 54, .34, .55, LONG, None)), ear=.52, broken=.30, spread=1.15, big=1.35, trim=feet)
    # what hangs between it and the house: the nape, laid over the rim and under the rider's feet
    H = L.house
    v = np.linspace(-1, 1, 41)
    a = v * 36
    rows = [H.at(a, 36 - 3 * np.abs(v), .020), H.at(a, 28 - 2 * np.abs(v), .034), H.at(a, H.rim(a) + 3.5, .055) + Z[None] * .02, B.on(0 * v, v * 118, -.022) - HEAD.F * .035, B.on(0 * v + .035, v * 118, -.022)]
    P = np.stack(rows)
    u = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[:, 20], axis=0), axis=1))]
    q = np.linspace(0, u[-1], 25)
    P = np.stack([np.stack([np.interp(q, u, P[:, i, c]) for c in range(3)], -1) for i in range(41)], 1)
    for _ in range(3):
        P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4
    k = ss(.45, .95, q / q[-1])[:, None, None]
    W = np.broadcast_to(b.w("shell") * (1 - k) + b.w("collar") * k, (25, 41, len(b.w("shell"))))
    S = Skin(P, np.array(W), np.stack([0 * q, P[:, 20, 1] - .6, P[:, 20, 2] - .25], 1))
    S.lay(b, "hide", 7, 14, 0., tag="hide", least=(2, 5))
    inside = Skin(P - S.N * .016, np.array(W), np.stack([0 * q, P[:, 20, 1] - .6, P[:, 20, 2] - .25], 1))      # from below one looks into its throat
    if b.lod < 3:
        U, V = np.meshgrid(np.linspace(.42, 1, b.R(5, 2) + 1), np.linspace(.17, .83, b.R(12, 5) + 1), indexing="ij")
        b.grid(inside.at(U, V), "palate", inside.w(U, V), np.stack([.05 + .5 * (U - .42), V], -1), tag="skull", up=-inside.n(U, V))
    clear = lambda u_, v_: (lambda C: 1 - ss(.05, .11, np.abs(C[..., 0])) * ss(.70, .62, np.abs(C[..., 0])))(S.at(u_, v_))
    hairy(b, S, 150, r, .17, .120, -.25, lambda u_, v_: (v_ - .5) * 2.6, .14, TWO, clear, droop=.4, seg=2, tag="thatch", tone=lambda u_, v_: 0 * u_ + .6)
    for s in (0., 1.):
        n = 22
        u_ = (np.arange(n) + r.random(n)) / n
        b.fur(S.at(u_, 0 * u_ + s), S.n(u_, 0 * u_ + s), S.flow(u_, 0 * u_ + s, .1, 2 * s - 1, .10), r.uniform(.18, .30, n), .125, DARK + LONG, S.w(u_, 0 * u_ + s), seed=510 + int(s), droop=.8, seg=2, tag="fringe")
    return B


# ------------------------------------------------------------------------------------------------ its lower jaw, broken in two, left and right of the door
HALF = [(.700, 1.475, 1.300), (.770, 1.360, 1.320), (.845, 1.225, 1.400), (.900, 1.150, 1.530), (.935, 1.125, 1.670), (.955, 1.125, 1.790)]
TUSK = [(.945, 1.130, 1.730), (1.050, 1.125, 1.840), (1.120, 1.220, 1.925), (1.135, 1.400, 1.950), (1.085, 1.590, 1.920), (1.010, 1.735, 1.850)]


def jaw(b, L, r):
    j = "collar"
    high = curve([0, .10, .25, .42, .60, .85, 1], [.044, .056, .088, .084, .070, .062, .046])
    wide = curve([0, .15, .4, .7, 1], [.030, .032, .038, .042, .042])
    for sx in (1, -1):
        P = spline(np.array(HALF) * [sx, 1, 1], 61)
        H, h = bone(b, P, high, wide, j, out=X * sx + Y * .2)
        p = P[9]
        horn(b, [p - H[9] * .02, p + H[9] * .085 + Y * .030, p + H[9] * .125 + Y * .085, p + H[9] * .120 + Y * .150], .046, j, "jaw", 6, 7, .55, tag="jaw", squash=.55)
        for i, v in enumerate((.44, .54, .64, .73, .81) if b.lod < 3 else ()):
            k = int(v * 60)
            p, l = P[k] + H[k] * (h[k] - .010), (.105, .086, .108, .080, .072)[i]
            horn(b, [p, p + H[k] * l * .55 + X * sx * .010, p + H[k] * l + X * sx * .004 - Z * .010], .037, j, "tooth", 5, 6, tag="jaw")
        q = spline(np.array(TUSK if sx > 0 else TUSK[:4]) * [sx, 1, 1], 61)
        if sx < 0:                                                                          # broken off, and mended with a blade of scrap iron
            t = unit(q[-1] - q[-3])
            g = np.linspace(0, 1, len(q))
            k = np.unique(np.round(np.linspace(0, 60, b.R(18, 3) + 1)).astype(int))
            u = unit(np.gradient(q, axis=0))
            A = unit(np.cross(u, Z + .1 * Y))
            E = np.cross(u, A)
            w = np.linspace(0, 2 * math.pi, b.R(12, 4) + 1)
            R = (.074 * (1 - .42 * g))[k]
            V = q[k][:, None] + (A[k][:, None] * np.cos(w)[None, :, None] + E[k][:, None] * np.sin(w)[None, :, None]) * R[:, None, None]
            V[-1] += t * (.016 * np.sin(w * 3 + 1) + .010 * np.sin(w * 5))[:, None]
            b.grid(np.concatenate([V, np.repeat((q[-1] - t * .02)[None, None], len(w), 1)]), "stump", j, None, np.vstack([q[k], q[-1:]]), tag="tusk")
            a = np.linspace(0, 1, b.R(9, 2) + 1)[:, None]
            o = unit(np.cross(t, Z))
            o = o * np.sign(o @ (X * sx))
            f = q[-9] + o * .044
            b.blade(f + t * (.42 * a - .02) - X * sx * .055 * a ** 2 - Z * .05 * a ** 2, Z, .094, .018, "iron", j, lambda x: np.maximum(1 - x ** 2.6, .02) * (.80 + .35 * np.sin(np.pi * np.clip(x * 1.2, 0, 1))), "blade")
            if b.lod < 3:
                for e in (.020, .075):
                    wound(b, f - o * .022 + t * e, t, .048, 3, .034, j, .0105)
        else:
            horn(b, q, .078, j, "tusk", 26, 13, .62, tag="tusk", raw=True)
        if b.lod < 3:
            wound(b, q[5], q[7] - q[3], .076, 3, .060, j, .0140)
            for v in (.20, .60):
                k = int(v * 60)
                wound(b, P[k], P[k + 1] - P[k - 1], float(wide(v)) + .002, 3, .050, j, .0130, other=float(high(v)) + .002)
            for k, a, e in ((8, 47, 30), (26, 50, 14)):                                      # ropes from the jaw to the house: they hold it, one half at each side
                c = P[k]
                f = L.house.at(a * sx, e, .03)
                g = np.linspace(0, 1, 13)[:, None]
                R = lerp(f, c, g) - Y * .035 * np.sin(np.pi * g)
                w = b.w("shell") * (1 - g) + b.w(j) * g
                b.rope(R, .0165, w, sides=5, tag="rope", least=4)
    if b.lod < 2:
        toy(b, spline(np.array(TUSK), 61)[41], j)


def toy(b, k, j):
    """A hand long, carved from one piece of red wood: a turtle, of course, with its head out. It hangs by one of its feet."""
    wound(b, k, Y - X * .15 - Z * .25, .050, 3, .030, j, .0070, "cord", "toy", sides=4)
    c = k + [.095, -.105, .010]
    b.rope(np.array([k + X * .054, k + [.084, -.050, .005], c]), .0060, j, "cord", 4, 150., "toy")
    M = np.stack([unit([.12, -1., .10]), unit([1., .12, .30]), np.zeros(3)])                 # along it (head down), out of its back, across
    M[2] = unit(np.cross(M[0], M[1]))
    M[1] = np.cross(M[2], M[0])
    q = lambda *v: c + 1.3 * ((v[0] + .010) * M[0] + v[1] * M[1] + (v[2] - .030) * M[2])

    def wood(pts, rr, n=6, sides=6, flat=1., up=1):
        P = spline([q(*v) for v in pts], b.R(n, 2) + 1)
        w = np.interp(np.linspace(0, 1, len(P)), np.linspace(0, 1, len(rr)), rr) * 1.3
        b.limb(P, lambda a: w, "toy", j, sides, squash=flat, up=M[up], tag="toy")
    wood([(.030, .006, 0), (.060, .014, 0), (.095, .016, 0), (.130, .012, 0), (.155, .004, 0)], (.012, .040, .052, .042, .012), 8, 9, .56, 2)
    wood([(.145, .002, 0), (.175, .008, 0), (.205, .008, 0), (.222, .004, 0)], (.014, .013, .020, .006), 5, 6, .8)
    for o in (1, -1):
        for a, l in ((.055, -.020), (.130, .024)):
            wood([(a, -.004, o * .030), (a + l * .5, -.008, o * .062), (a + l, -.012, o * .082)], (.013, .012, .005), 3, 5, .6)
    wood([(.030, .0, 0), (.004, -.002, .006)], (.008, .002), 2, 4)


# ------------------------------------------------------------------------------------------------ paws, bones on strings, legs, tail
def paws(b, L, r):
    """Its empty paws hang over the edge of the roof, claws down."""
    H = L.house
    for i, (a, e0, e1, half, long) in enumerate(((63, 25, 1, 8.5, .18), (-63, 25, 1, 8.5, .18), (128, 24, -2, 9., .21), (-124, 24, -2, 9., .21))):
        U, V = np.meshgrid(np.linspace(0, 1, 17), np.linspace(-1, 1, 25), indexing="ij")
        w = half * (.72 + .42 * ss(.35, .9, U))
        S = Skin(H.at(a + V * w, e0 + (e1 - e0) * U, .092 + .050 * np.sqrt(np.maximum(1 - V ** 2, 0)) * (.6 + .5 * ss(.4, .85, U))), "shell", np.repeat(H.C[None], 17, 0))
        S.lay(b, "hide", 5, 7, 0., tag="paw", least=(2, 3))
        hairy(b, S, 58, r, .15, .100, 1, 0, .22, TWO, seg=1, droop=.35, tag="paw", tone=lambda u, v: 0 * u + .55)
        v = (np.arange(16) + r.random(16)) / 16                                              # where it begins
        u = r.uniform(.0, .06, 16)
        b.fur(S.at(u, v, .004) - S.flow(u, v, 1, 0, 0) * .03, S.n(u, v), S.flow(u, v, 1, (v - .5) * .8, .20), r.uniform(.13, .19, 16), .110, DARK + MID[:2], "shell", seed=590 + i, droop=.35, seg=1, tag="paw")
        for k in range(4) if b.lod < 3 else (1, 2):
            v = .14 + .24 * k
            c, o, up = S.at(.90, v), S.n(.90, v), S.flow(np.array([.90]), np.array([v]), 1, 0, 0)[0]
            l = long * (.86, 1.05, 1.05, .86)[k]
            horn(b, [c - up * .06 - o * .010, c + o * .036 + up * .02, c + o * .046 + up * l * .60, c - o * .006 + up * l], .037, "shell", "claw", 7, 6, .75, tag="claw", squash=.72)
            if b.lod > 2:
                continue
            f = r.uniform(-1, 1, 5)
            s = np.cross(o, up)
            b.fur(c - up * .05 + o * .022 + s * (f * .036)[:, None], np.broadcast_to(o, (5, 3)), unit(up + o * .22 + s * (f * .5)[:, None]), r.uniform(.08, .12, 5), .062, DARK, "shell", seed=600 + 10 * i + k, droop=.1, seg=1, tag="paw")


def chimes(b, L):
    """Bones on strings under the eaves: when it walks, they clatter."""
    if b.lod > 2:
        return
    H = L.house
    for a, n in ((86, 3), (107, 2), (152, 3), (-90, 2), (-104, 3), (-150, 3)):
        c = H.at(a, H.rim(a) - 3, .085)
        o, t = H.on(a, 10)[1], H.on(a, 10)[3]
        l = .10 + .085 * n
        b.limb(np.array([c + Y * .10 - o * .02, c, c - Y * l]), lambda q: .0060 + 0 * q, "cord", "shell", 4, tag="chime")
        for i in range(n):
            e = c - Y * (.095 + .085 * i)
            w = .070 - .008 * i + .010 * ((i + int(abs(a))) % 2)
            d = unit(t + Y * (.18, -.14, .10)[i] + o * .10)
            b.limb(np.array([e - d * w, e - d * w * .72, e, e + d * w * .72, e + d * w]) if b.lod < 1 else np.array([e - d * w, e + d * w]), (lambda q: .0095 + .0125 * ss(.28, .5, np.abs(q - .5))) if b.lod < 1 else (lambda q: 0 * q + .017), "jaw", "shell", 6, tag="chime")


def legs(b, L, r):
    for (n, k), T in L.limb.items():
        if n not in ("forearm", "lower_leg") or b.lod > 2:
            continue
        j = f"{n}_{k}"
        q = np.linspace(0, 360 * 4, 45)
        lo, hi = (.10, .27) if n == "forearm" else (.08, .25)
        b.rope(T.at(np.interp(q, [0, 1440], [lo, hi]), q, .008), .0150, j, sides=4, tag="wrap", least=16)
        m = 30
        h, p = r.uniform(lo - .02, hi, m), r.uniform(-130, 130, m)
        P = T.at(h, p, .006)
        b.fur(P, unit(P - T.a - T.t * h[:, None]), np.broadcast_to(T.t, P.shape) + r.normal(0, .15, (m, 3)), r.uniform(.09, .15, m), .085, MID[:2] + DARK[:1], j, seed=90, droop=.3, seg=1, tag="wrap")


def tail(b, L, r):
    """The beast's tail lies on its own and leaves the end free."""
    T, z0, z1 = L.trunk, -1.72, -3.00
    n = 400
    z, phi = z0 + (z1 - z0) * r.random(n) ** .9, r.uniform(-1, 1, n)
    P = T.at(z, phi * np.interp(z, [z1, -2.7, -2.1, z0], [70, 116, 122, 104]), .012)
    c = np.stack([0 * z, T.mid(z), z], 1)
    o = unit(P - c)
    b.fur(P, o, unit(-Z + o * r.uniform(.22, .55, n)[:, None]), np.interp(z, [z1, -2.5, z0], [.36, .30, .22]) * r.uniform(.75, 1.15, n) * (1 - .55 * ss(85, 115, np.abs(np.degrees(np.arctan2(P[:, 0], P[:, 1] - T.mid(z)))))), .120, DARK + MID[:2] + LONG, L.f.skin(P), seg=2, droop=.35, twist=.6, seed=70, tag="brush")
    if b.lod < 3:
        q = np.linspace(-180, 180, 41)
        for z_, d_ in ((-2.28, .050), (-2.325, .058)):
            R = T.at(z_ + .012 * np.sin(np.radians(2 * q)), q, d_)
            b.rope(R, .0165, L.f.skin(R), sides=5, tag="rope", least=10, close=True)


def arrows(b, L):
    """It wasn't afraid of these."""
    if b.lod > 1:
        return
    H = L.house
    for a, e, d, long in ((-137, 33, (-.62, .62, -.40), .42), (-128, 38, (-.80, .52, -.20), .36), (72, 12, (.72, .52, .10), .38)):
        c, d = H.at(a, e, .03), unit(d)
        P = c + d * np.linspace(-.05, long, 5)[:, None]
        b.limb(P, lambda q: 0 * q + .0088, "wood", "shell", 6, up=np.cross(d, X), tag="shaft")
        e_, p = P[-1], unit(np.cross(d, Y))
        q = np.cross(d, p)
        m = np.repeat(np.array([p * math.cos(x) + q * math.sin(x) for x in (.4, 2.5, 4.6)]), 2, 0)
        b.fur(np.repeat((e_ - d * .02)[None], 6, 0) - d * np.tile([0, .045], 3)[:, None], np.cross(m, d), unit(-d + m * .45), .13, .060, PALE, "shell", seed=95, droop=0, twist=.1, tag="shaft")


# ------------------------------------------------------------------------------------------------ what the armor does to the animal itself
def under(L, P, more=0.):
    """Is a place on the shell under the thatch? (more: so many degrees inside its edge)"""
    a, e, r = L.house.where(P)
    b = np.abs(a)
    on = (b > SIDE + more) & (e < TOP(b) - more) & (e > L.house.rim(a) - 4 + 1.4 * more)
    gap = (a > -146 - more) & (a < -124 + more) & (e > 27 - more) & (e < 50 + more)           # here a hide is missing: moss and ferns look out
    return on & ~gap, a, e, r


def loses(name, P, F, level, L):
    """The ferns under the thatch, leaf by leaf (tall ones grow through it), and of the shell what nobody sees any more."""
    if name == "shell":
        on, a, e, r = under(L, P, 5.)
        return on & (r > L.house.r(a, e) - .16)
    if name != "fern":
        return np.zeros(len(P), bool)
    on, a, e, r = under(L, P)
    low = on & (r < L.house.r(a, e) + .05)
    n, top = len(P), np.arange(len(P))
    for _ in range(40):
        m, new = top[F].min(1), top.copy()
        for k in range(3):
            np.minimum.at(new, F[:, k], m)
        if (new == top).all():
            break
        top = new
    high = np.zeros(n)
    np.maximum.at(high, top, r - L.house.r(a, e))
    share = np.bincount(top, low, n) / np.maximum(np.bincount(top, minlength=n), 1)
    return (share[top] > .30) & (high[top] < .30)


def flat(L, name, P, lead):
    """The shell's own tongues are pressed down under the thatch, so that nothing comes through."""
    if name != "shell":
        return P
    on, a, e, r = under(L, P, -2.)
    R = L.house.r(a, e)
    k = np.where((lead == "shell") & on & (r > R - .012), (R - .012) / np.maximum(r, 1e-9), 1.)[:, None]
    return L.house.C + (P - L.house.C) * k


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(11)
    quilt(b, L, r)
    thatch(b, L, r)
    seams(b, L)
    poles(b, L, r)
    door(b, L, r)
    jaw(b, L, r)
    paws(b, L, r)
    chimes(b, L)
    legs(b, L, r)
    tail(b, L, r)
    arrows(b, L)
    return L
