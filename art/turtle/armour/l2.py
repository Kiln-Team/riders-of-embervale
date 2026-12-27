# SPDX-License-Identifier: MIT
"""Spellbound Barding on the turtle: the arch-mage's tower fell on it long ago. The great book has lain down over the shell, face down, as the new roof: its spine is the ridge, its two covers are the slopes, under the eaves hang the edges
of the pages, and out of the gable a ribbon. What is left of the tower stands round the house in pieces, in the air, where it belongs: its wall with the battlements, two courses of its winding stair, and in the gable the reading lamp still
burns. A close mask with quills for eyebrows, which goes into the shell with the head.

The shell is one stiff thing: whatever stands over it never moves against its neighbor. Nothing here moves by itself."""
import math

import numpy as np

from .crystal import Move, Plate, crystal, loose, lost, piece, sign, spin, stud, thread
from .l2_break import COLS, PIECES, ROWS, STONE, cells
from .l2_sheet import SOFT, WHOLE  # noqa: F401  (the writer asks for SOFT here)
from .shapes import Roof, Skin, X, Y, Z, spline, ss, unit
from .t4 import EDGE, LIMBS, NAPE, NOSE, PARTS, Lay  # noqa: F401

# ------------------------------------------------------------------------------------------------ the roof: a book, face down
HALF, WIDE, ROOT = .70, 1.10, .082                                                          # half its height along the ridge, how wide a cover is, half the breadth of its spine
SLOPE = {1: 34., -1: 31.}                                                                   # how steep each cover falls
THICK = {1: .092, -1: .074}                                                                 # the pages under each cover
BOARD = .030
LIE = spin(Y, 4.) @ spin(Z, -1.5) @ spin(X, -4.5)                                           # it lies a little crooked and falls with the back
RIDGE = np.array([.0, 2.262, -1.03])
go = lambda P: RIDGE + np.asarray(P, float) @ LIE.T
out = lambda v: LIE @ np.asarray(v, float)
back = lambda P: (np.asarray(P, float) - RIDGE) @ LIE


def slope(s):
    e = math.radians(SLOPE[s])
    d, n = np.array([s * math.cos(e), -math.sin(e)]), np.array([s * math.sin(e), math.cos(e)])
    root = np.array([s * ROOT, -.010])
    return d, n, lambda q, h: root + d * q + n * (h + .060 * max(q / WIDE, 0) ** 2.4)       # a very old cover: its edge has bent up a little, like the eaves of a house


def two(b, P, uv, j, left, right, tag="leaf"):
    """One sheet of paper with a picture on both sides. P: from the head to the foot of the page, from the fold to its edge."""
    N = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0)))
    N = N * np.sign(N[..., 1].mean() or 1)
    flip = uv.copy()
    flip[..., 0] = 1 - flip[..., 0]
    b.grid(P + N * .0014, left, j, uv, tag=tag, up=N.reshape(-1, 3))
    b.grid(P - N * .0014, right, j, flip, tag=tag, up=-N.reshape(-1, 3))


def hang(roof, start, long, ang, off, z, n=30):
    """The cross-section of one leaf at the height z: from `start` it runs on in the direction ang(share of its length) (degrees from straight down, to the left) until it lies on the shell, and then along it."""
    p, step, P = np.array(start, float), long / n, [np.array(start, float)]

    def floor(x):
        w = go([x, 0, z])
        return (float(roof.y(w[0], w[2])) + off - RIDGE[1] - LIE[1, 0] * x - LIE[1, 2] * z) / LIE[1, 1]
    for i in range(n):
        a = math.radians(ang((i + .5) / n))
        q = p + step * np.array([math.sin(a), -math.cos(a)])
        for _ in range(3):
            f = floor(q[0])
            if q[1] < f:
                dy = np.clip(f - p[1], -step * .95, step * .95)
                q = np.array([p[0] + math.copysign(math.sqrt(step ** 2 - dy ** 2), math.sin(a) or 1), p[1] + dy])
        p = q
        P.append(p)
    P = np.array(P)
    for _ in range(4):
        P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4
    return P


#        side, at the spine and at its edge (degrees from straight down), how much more at its head than at its foot, how long, torn, corner that hangs, how high over the shell it comes to lie
FAN = ((1, 9, 26, 8, .74, .0, 0, .030), (1, 22, 44, -9, .88, .06, 1, .052), (1, 34, 54, 7, .98, .0, 0, .075), (1, 45, 58, -5, 1.04, .10, 0, .100),
       (-1, 6, 30, -8, .78, .04, 1, .034), (-1, 19, 42, 9, .86, .0, 0, .056), (-1, 32, 52, -7, 1.00, .08, 0, .080), (-1, 46, 60, 6, 1.03, .0, 1, .104))
#         side, how far it has slipped out over the edge, its turn (degrees), along the ridge, how deep in the block, how far it bends down, torn
SLIP = ((1, .06, 5, .36, .30, 120, .0), (1, .17, -7, .08, .55, 110, .10), (1, .23, 3, .08, .80, 120, .16),
        (-1, .08, 5, .18, .25, 55, .08), (-1, .15, 6, .36, .72, 100, .0), (-1, .17, 3, .28, .88, 120, .0))   # as long as they can be without going through the wall, a corner of the book or each other


def book(b, L):
    j = b.w("shell")
    roof = Roof(L.f.of("shell"), x=(-1.24, 1.24), z=(-2.20, .60))
    r = np.random.default_rng(21)
    zs = lambda n, k=1.: np.linspace(HALF * k, -HALF * k, b.R(n, 1) + 1)                     # from the head of the page to its foot: ahead is up
    down = lambda u0, u1: lambda n, m: np.stack([np.tile(np.linspace(u0, u1, m), (n, 1)), np.tile(np.linspace(0, 1, n)[:, None], (1, m))], -1)

    def sheet(cross, z, isl, uv, way, tag):
        P = np.array([[(x, y, q) for x, y in cross(q)] for q in z])
        b.grid(go(P.reshape(-1, 3)).reshape(P.shape), isl, j, uv(*P.shape[:2]), out(way) if way is not None else None, tag=tag)

    # ---- the ridge: its spine, with five raised bands of silver; at both ends the striped band that holds the pages
    a = np.radians(np.linspace(-84, 84, b.R(9, 2) + 1))
    over = lambda d: [(math.sin(q) * (ROOT + .010 + d), -.022 + math.cos(q) * (.062 + d)) for q in a]
    sheet(lambda z: over(0), zs(1, 1.03), "spine", down(0, 1), [0, 1, 0], "book")
    if b.lod < 3:
        sheet(lambda z: over(-.012), zs(1, 1.03), "inside", down(0, 1), [0, -1, 0], "book")
        for q in (1, -1):
            A = np.array([(x, y, q * HALF * 1.03) for x, y in over(0)])
            B = np.array([(x * .5, y - .075, q * HALF * 1.005) for x, y in over(-.03)])
            b.grid(go(np.stack([A, B], 1).reshape(-1, 3)).reshape(len(A), 2, 3), "ribbon", j, np.stack([np.stack([0 * a + .2, 0 * a + .8], 1), np.stack([np.linspace(0, .5, len(a))] * 2, 1)], -1), out([0, 0, q]), tag="book")
    if b.lod < 2:
        for q in np.linspace(-.80, .80, 5):
            P = np.array([(x, y, q * HALF) for x, y in over(.004)])
            b.limb(go(P), lambda t: 0 * t + .0155, "silver", j, 6, up=out(Z), tag="book")
        for q in (1, -1):
            P = np.array([(x, y, q * HALF * 1.03) for x, y in over(.001)])
            b.limb(go(P), lambda t: 0 * t + .0085, "silver", j, 5, up=out(Z), tag="book")
    # ---- the two covers
    for s in (1, -1):
        d, n, at = slope(s)
        k = np.linspace(0, 1, b.R(8, 1) + 1)
        up = [n[0], n[1], 0]
        z = zs(4, 1.035)
        sheet(lambda _: [at(q * WIDE, BOARD, ) for q in k], z, "cover", down(0, 1), up, "cover")
        sheet(lambda _: [at(q * WIDE, 0) for q in k], z, "inside", down(.05, .95), [-n[0], -n[1], 0], "cover")
        if b.lod < 3:                                                                        # its edges
            b.grid(go([[(*at(WIDE, h), q) for h in (0, BOARD)] for q in z]), "silver", j, None, out([d[0], d[1], 0]), tag="cover")
            for q, o in ((z[0], 1), (z[-1], -1)):
                b.grid(go([[(*at(x * WIDE, h), q) for h in (0, BOARD)] for x in k]), "silver", j, None, out([0, 0, o]), tag="cover")
        if b.lod < 3:
            for o in (1, -1):                                                                # a corner: silver over both sides, cut slantwise
                g, l = lambda x, y, h: go([(*at(WIDE + .009 - x, h), o * (HALF * 1.035 + .009 - y))])[0], .235
                for h, w in ((BOARD + .008, 1), (-.008, -1)):
                    b.grid(np.array([[g(0, 0, h), g(0, l, h)], [g(l, 0, h), g(l * .40, l * .40, h)]]), "silver", j, None, w * out(up), tag="corner")
                b.grid(np.array([[g(0, 0, h), g(0, l, h)] for h in (-.008, BOARD + .008)]), "silver", j, None, out([d[0], d[1], 0]), tag="corner")
                b.grid(np.array([[g(0, 0, h), g(l, 0, h)] for h in (-.008, BOARD + .008)]), "silver", j, None, out([0, 0, o]), tag="corner")
                if b.lod < 2:
                    for x, y, R in ((.075, .075, .036), (.052, .185, .016), (.185, .052, .016)):
                        b.lod == 0 and stud(b, g(x, y, BOARD + .008), out(up), R, j)
                    P = [g(0, l, BOARD + .010), g(l * .40, l * .40, BOARD + .010), g(l, 0, BOARD + .010)]
                    b.limb(np.array(P), lambda t: 0 * t + .0060, "silver", j, 4, up=out(up), tag="corner")
            for q in (.50, -.50):                                                            # the clasps it was shut with hang over the eaves, open
                w = .040
                A = [(*at(WIDE - .17, BOARD + .006), 0), (*at(WIDE - .05, BOARD + .006), 0), (*(at(WIDE, BOARD) + d * .010 + n * .002), 0), (*(at(WIDE, 0) + d * .020 + np.array([0, -.035])), 0), (*(at(WIDE, 0) + d * .016 + np.array([-s * .004, -.115])), 0)]
                A = spline(np.array(A, float), b.R(9, 3) + 1)
                P = np.stack([A + [0, 0, q * HALF + w], A + [0, 0, q * HALF - w]], 1)
                o = out([d[0], d[1] + .6, 0])
                b.grid(go(P.reshape(-1, 3)).reshape(P.shape), "spine", j, np.stack([np.stack([0 * A[:, 0] + .1, 0 * A[:, 0] + .9], 1), np.stack([np.linspace(.3, .55, len(A))] * 2, 1)], -1), None, tag="clasp", up=np.tile(o, (2 * len(A), 1)))
                if b.lod < 2:
                    for e in (0, 1):
                        b.limb(go(P[:, e]), lambda t: 0 * t + .0055, "silver", j, 4, tag="clasp")
                    c = go(A[-1:] + [0, 0, q * HALF])[0]
                    b.limb(np.array([c + LIE @ [0, 0, w * 1.25], c - LIE @ [0, 0, w * 1.25]]), lambda t: 0 * t + .0115, "silver", j, 6, tag="clasp")
                    if b.lod == 0:
                        stud(b, go([(*at(WIDE - .125, BOARD + .006), q * HALF)])[0], out(up), .026, j)
            if b.lod == 0:
                stud(b, go([(*at(WIDE * .5, BOARD), 0)])[0], out(up), .050, j)
        # ---- the pages under it: a block, thin at the spine, with their edges on three sides
        T = THICK[s]
        prof = lambda q: T * (.30 + .70 * ss(0, .30, q)) + .006 * np.sin(q * 11 + s)
        k = np.linspace(.0, WIDE * .955, b.R(9, 2) + 1)
        z = zs(5, .962)
        P = np.array([[(*at(q, -prof(q)), x) for q in k] for x in z])
        G = lambda Q: go(Q.reshape(-1, 3)).reshape(Q.shape)
        name = "page_l" if s > 0 else "page_r"
        b.grid(G(P), name, j, np.stack([np.tile(k / k[-1] if s < 0 else 1 - k / k[-1], (len(z), 1)), np.tile(np.linspace(0, 1, len(z))[:, None], (1, len(k)))], -1), out([-n[0], -n[1], 0]), tag="pages")
        top = np.array([[(*at(q, -.001), x) for q in k] for x in z])
        l = np.linspace(0, .62, len(z))
        b.grid(G(np.stack([top[:, -1], P[:, -1]], 1)), "pages", j, np.stack([np.stack([l, 0 * l], 1), np.stack([l, 0 * l + 1], 1)], 1), out([d[0], d[1], 0]), tag="pages")
        l = np.linspace(0, .50, len(k))
        for q, o in ((0, 1), (-1, -1)):
            b.grid(G(np.stack([top[q], P[q]], 1)), "pages", j, np.stack([np.stack([l, 0 * l], 1), np.stack([l, 0 * l + 1], 1)], 1), out([0, 0, o]), tag="pages")
    # ---- a line of light up in the fold
    if b.lod < 3:
        b.limb(go([(0, -.058, z) for z in np.linspace(HALF * .97, -HALF * .97, b.R(4, 1) + 1)]), lambda t: 0 * t + .012, "light", j, 4, up=out(Y), tag="light")
    # ---- the leaves in the middle hang down from the spine and lie on the shell, one over the other
    ragged = lambda z, i, torn: np.interp(z, np.linspace(-HALF, HALF, 17), r.uniform(0, 1, 17)) * ss(.0, .5, (z / HALF + 1) / 2 if i % 2 else (1 - z / HALF) / 2) * torn * 1.6 if torn else 0 * z
    for i, (s, a0, a1, twist, long, torn, corner, off) in enumerate(FAN):
        if b.lod == 2 and i in (1, 4, 6) or b.lod == 3 and i not in (2, 7):
            continue
        z, m = zs(9, .945), b.R(10, 3) + 1
        rag, P, uv = ragged(z, i, torn), np.zeros((len(z), m, 3)), np.zeros((len(z), m, 2))
        for q, x in enumerate(z):
            t = (x / HALF + 1) / 2
            full = long * (1 - float(rag[q]))
            bend = corner * 26 * ss(.55, 1., t if i % 2 else 1 - t)
            C = hang(roof, [s * (.004 + .009 * (i % 4)), -.050], full, lambda e: s * (a0 + (a1 + twist * (2 * t - 1) - a0) * e ** 1.1 - bend * ss(.7, 1, e)), off, x)
            e = np.linspace(0, 1, len(C))
            f = np.linspace(0, 1, m)
            P[q] = np.stack([np.interp(f, e, C[:, 0]), np.interp(f, e, C[:, 1]), 0 * f + x + .025 * (-1) ** i * f], 1)
            uv[q] = np.stack([f * full / 1.05, 0 * f + (1 - t) * .95 + .025], 1)
        two(b, G(P), uv, j, *(("leaf_a", "leaf_b") if i % 2 else ("leaf_b", "leaf_a")))
        if torn > .07 and b.lod == 0:
            thread(b, G(P[:, -1:])[:, 0], .0032, j)
    # ---- others have slipped out of the block and hang over the eaves
    for i, (s, far, turn, dz, deep, bend, torn) in enumerate(SLIP):
        if b.lod == 3 and i not in (0, 4):
            continue
        d, n, at = slope(s)
        z, m, q0 = zs(10, .93), b.R(9, 3) + 1, .74
        rag, P, uv = ragged(z, i, torn), np.zeros((len(z), m, 3)), np.zeros((len(z), m, 2))
        for q, x in enumerate(z):
            end = far + math.tan(math.radians(turn)) * x + .020 * math.sin(x * 9 + i) - float(rag[q]) * .9
            full = WIDE - q0 + max(end, .02)
            lie = 90 - SLOPE[s]
            edge = (WIDE * .97 - q0) / full
            corner = 24 * ss(.45, 1., x / HALF * (-1) ** i)
            C = hang(roof, at(q0, -.004 - THICK[s] * deep), full, lambda e: s * (lie + 5 * (1 - ss(0, edge, e)) - (bend + corner) * ss(edge - .02, 1.1, e) * min(1, end / .16)), .035 + .018 * i, x)
            e, f = np.linspace(0, 1, len(C)), np.r_[np.linspace(0, edge, max(2, m // 3)), np.linspace(edge, 1, m - max(2, m // 3) + 1)[1:]]
            P[q] = np.stack([np.interp(f, e, C[:, 0]), np.interp(f, e, C[:, 1]), 0 * f + x + dz], 1)
            uv[q] = np.stack([.60 + .37 * f, 0 * f + (1 - (x / HALF + 1) / 2) * .95 + .025], 1)
        two(b, G(P), uv, j, *(("page_r", "leaf_a") if i in (1, 5) else ("leaf_b", "page_l")), tag=f"slip{i}")
        if torn > .07 and b.lod == 0:
            thread(b, G(P[:, -1:])[:, 0], .0030, j)
    # ---- the ribbon hangs out of the gable, over the stair; a silver weight at its end
    if b.lod < 3:
        P = spline(np.vstack([go([(.045, -.075, -.50), (.075, -.130, -.70)]), [(.150, 1.92, -1.90), (.245, 1.66, -1.975), (.300, 1.42, -2.09), (.420, 1.24, -2.20), (.455, 1.10, -2.235)]]), b.R(18, 5) + 1)
        o = unit(np.stack([np.interp(np.linspace(0, 1, len(P)), [0, .3, .6, 1], v) for v in ([0, .2, .5, .3], [1, .3, .1, .2], [-.2, -1, -1, -1])], 1))
        w = unit(np.cross(np.gradient(P, axis=0), o)) * .030
        b.grid(np.stack([P - w, P + w], 1), "ribbon", j, np.stack(np.meshgrid(np.linspace(0, 1, len(P)), [0, 1], indexing="ij"), -1)[..., ::-1], tag="ribbon", up=np.repeat(o, 2, 0))
        crystal(b, P[-1] - Y * .025, -Y, unit([1, 0, .3]), .105, .060, j, "silver", thick=.9, back=.5, tag="ribbon")


# ------------------------------------------------------------------------------------------------ the lamp in the gable
def vane(b, L):
    """On the end of the ridge the tower's weathervane still stands: its arrow is a quill, its tail the moon."""
    j = b.w("shell")
    foot, up = go([(0, .048, -HALF * .80)])[0], unit(out(Y) * .8 + Y * .2)
    if b.lod > 2:
        return
    top = foot + up * .36
    b.limb(np.array([foot, foot + up * .20, top]), lambda t: .0115 - .0045 * t, "silver", j, 6 if b.lod == 0 else 4, tag="vane")
    way = unit(np.array([-.62, .0, -.78]))                                                   # it points where the pages fly
    way = unit(way - up * (way @ up))
    side, c = np.cross(up, way), foot + up * .285
    b.limb(np.array([c - way * .125, c + way * .10]), lambda t: 0 * t + .0068, "silver", j, 5 if b.lod == 0 else 4, tag="vane")
    crystal(b, c + way * .070, way, up, .235, .092, j, thick=.16, back=.20, tag="vane")
    a = np.radians(np.linspace(-118, 118, b.R(16, 5) + 1))                                   # the moon, open backwards
    m = c - way * .190
    P = np.array([[m + (way * math.cos(q) + up * math.sin(q)) * .078, m + (way * math.cos(q) + up * math.sin(q)) * .078 * (.54 + .44 * abs(q / a[-1]) ** 2.2)] for q in a])
    for s in (1, -1):
        b.grid(P + side * s * .006, "silver", j, None, side * s, tag="vane")
    for e in (0, 1):
        b.grid(np.stack([P[:, e] + side * .006, P[:, e] - side * .006], 1), "silver", j, None, None, tag="vane", up=np.repeat((P[:, e] - m) * (1 if e == 0 else -1), 2, 0))
    if b.lod < 2:
        for q in (0, 1):                                                                     # a ball on its top and one where it stands on the ridge
            stud(b, (top, foot)[q], up, (.016, .026)[q], j)


def lamp(b, L):
    j = b.w("shell")
    c = go([(-.012, -.055, -HALF * 1.03 - .050)])[0]
    h, R, n = .135, .050, 6 if b.lod < 2 else 4
    top = c - Y * .110
    if b.lod < 3:
        b.limb(spline([go([(-.004, -.030, -HALF * .98)])[0], c + Y * .028, c, c - Y * .055], b.R(8, 2) + 1), lambda t: 0 * t + .0065, "silver", j, 5, tag="lamp")
    a = np.linspace(0, 2 * math.pi, n + 1) + .3
    ring = lambda k, y: top + np.stack([np.sin(a) * R * k, 0 * a + y, np.cos(a) * R * k], 1)
    b.grid(np.stack([ring(.86, -.030), ring(.70, -.030 - h)], 1), "pane", j, np.stack([np.stack([np.arange(n + 1) % 2 * 1.] * 2, 1), np.tile([.30, .95], (n + 1, 1))], -1), np.repeat((top - Y * .1)[None], n + 1, 0), tag="lamp")
    if b.lod < 3:
        for k0, y0, k1, y1 in ((.12, .030, .62, -.006), (.62, -.006, 1.16, -.030), (1.16, -.030, .86, -.036), (.70, -.030 - h, .90, -.040 - h), (.90, -.040 - h, .50, -.052 - h), (.50, -.052 - h, .02, -.066 - h)):
            b.grid(np.stack([ring(k0, y0), ring(k1, y1)], 1), "silver", j, None, np.repeat((top - Y * (.03 if y0 > -.1 else .10))[None], n + 1, 0), tag="lamp")
    if b.lod == 0:
        for p, q in zip(ring(.90, -.030)[:-1], ring(.74, -.030 - h)[:-1]):
            b.limb(np.array([p, q]), lambda t: 0 * t + .0048, "silver", j, 4, tag="lamp")


# ------------------------------------------------------------------------------------------------ the wall of the tower, in the air
DEEP = .070                                                                                 # how thick it is


class Round:
    """The way round the house along its rim, seen from above, drawn a little smoother than the shell is."""

    def __init__(s, H):
        s.a = np.arange(-180, 180, 2.)
        P = H.at(s.a, H.rim(s.a))[:, [0, 2]]
        for _ in range(14):
            P = (np.roll(P, 1, 0) + 2 * P + np.roll(P, -1, 0)) / 4
        T = unit(np.roll(P, -1, 0) - np.roll(P, 1, 0))
        s.P, s.N = P, np.stack([-T[:, 1], T[:, 0]], 1)
        s.N *= np.sign((s.N * (P - P.mean(0))).sum(1).mean())
        for _ in range(6):
            s.N = unit(np.roll(s.N, 1, 0) + 2 * s.N + np.roll(s.N, -1, 0))

    def piece(s, a, off):
        """-> place(u, y, d): u metres to the right of the direction a (as seen from outside), y high, d farther out than `off`"""
        Q = s.P + s.N * off
        i = int(round((a + 180) / 2)) % 180
        k = (np.arange(-40, 41) + i) % 180
        Q, N = Q[k], s.N[k]
        l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]
        l -= l[40]

        def place(u, y, d):
            u, y, d = np.broadcast_arrays(np.asarray(u, float), np.asarray(y, float), np.asarray(d, float))
            n = np.stack([np.interp(u, l, N[:, 0]), np.interp(u, l, N[:, 1])], -1)
            q = np.stack([np.interp(u, l, Q[:, 0]), np.interp(u, l, Q[:, 1])], -1) + n * d[..., None]
            return np.stack([q[..., 0], y, q[..., 1]], -1)
        return place


def stone(b, at, mv, u0, u1, y0, y1, isl, uv, open_, j, r, push=0., tag="stone"):
    """One hewn stone: a bevelled face, and only those sides that nothing stands against. open_: left, right, top, foot -> picture of that side, or None"""
    d, e, g = DEEP + push, .0085, .0007
    f = lambda u, y, q: mv(at(u, y, q))
    box = lambda k: np.array([[u0 + k, y0 + k], [u1 - k, y0 + k], [u1 - k, y1 - k], [u0 + k, y1 - k]])
    A, B = box(g if b.lod == 0 else 0), box(e)
    U0, V0, U1, V1 = uv
    pic = lambda Q: np.stack([U0 + (Q[..., 0] - u0) / (u1 - u0) * (U1 - U0), V1 + (Q[..., 1] - y0) / (y1 - y0) * (V0 - V1)], -1)
    c = f((u0 + u1) / 2, (y0 + y1) / 2, 0.)
    o = unit(f((u0 + u1) / 2, (y0 + y1) / 2, 1.) - c)
    quad = lambda Q, q: np.array([[f(*Q[0], q), f(*Q[3], q)], [f(*Q[1], q), f(*Q[2], q)]])
    puv = lambda Q: pic(np.array([[Q[0], Q[3]], [Q[1], Q[2]]]))
    if b.lod:
        b.grid(quad(A, d), isl, j, puv(A), o, tag=tag)
    else:
        w = r.normal(0, .0022, 4)                                                            # hewn by hand: no two faces lie quite alike
        G = quad(B, d) + o * w.reshape(2, 2, 1)
        b.grid(G, isl, j, puv(B), o, tag=tag)
        R, S = np.array([f(*q, d - .0075) for q in A]), np.array([G[0, 0], G[1, 0], G[1, 1], G[0, 1]])
        for i in range(4):
            k = (i + 1) % 4
            m = unit((R[i] + R[k]) / 2 - f(*A.mean(0), d - .0075)) + o
            b.grid(np.array([[R[i], S[i]], [R[k], S[k]]]), isl, j, pic(np.array([[A[i], B[i]], [A[k], B[k]]])), m, tag=tag)
    if b.lod > 1:
        return
    front = d - (.0075 if b.lod == 0 else 0)
    way = {"left": (3, 0), "right": (1, 2), "top": (2, 3), "foot": (0, 1)}
    for name, (i, k) in way.items():
        p = open_.get(name)
        if p is None:
            continue
        P = np.array([[f(*A[i], front), f(*A[i], 0.)], [f(*A[k], front), f(*A[k], 0.)]])
        s0 = r.random()
        l = np.linalg.norm(A[k] - A[i]) / WHOLE
        q = np.array([[[s0, .06], [s0, .60]], [[s0 + l, .06], [s0 + l, .60]]]) if p in ("break", "edge") else np.full((2, 2, 2), .86)
        b.grid(P, p, j, q, P.mean((0, 1)) - f(*A.mean(0), front / 2), tag=tag)
    b.grid(quad(A, 0.), "inside", j, None, -o, tag=tag)


def wall(b, L):
    path, j = Round(L.house), b.w("shell")
    sw, sh = STONE
    for i, (a, y0, off, col, rows, window) in enumerate(PIECES):
        r = np.random.default_rng(60 + i)
        at, n = path.piece(a, off), len(rows)
        wide = max(len(q) + .5 * (k % 2) for k, q in enumerate(rows)) * sw
        mid = at(0., y0 + n * sh / 2, DEEP / 2)
        o = unit(at(0., 0., 1.) - at(0., 0., 0.))
        t = unit(at(.1, 0., 0.) - at(-.1, 0., 0.))
        M = spin(t, (5., 3.5)[i % 2] * (1 if (spin(t, 5.) @ Y) @ o > 0 else -1)) @ spin(o, (-3.5, 4., -5., 3., 5., -4., 3.5, -3.)[i])      # its top leans out a little, and no piece stands quite straight
        still = lambda P: mid + (np.asarray(P, float) - mid) @ M.T
        have = {(k, p): c for k, q in enumerate(rows) for p, c in enumerate(q) if c in "#c"}
        X0 = lambda k, p: -wide / 2 + (p + .5 * (k % 2)) * sw

        def beside(k, x0, x1):
            """how much of the stretch from x0 to x1 in the course k is standing"""
            return sum(max(0, min(x1, X0(k, p) + sw) - max(x0, X0(k, p))) for (c, p) in have if c == k) / (x1 - x0)
        for k, q in enumerate(rows):
            top = y0 + (n - k) * sh
            if b.lod > 1:                                                                    # from far away: one piece for all the stones that stand side by side
                p = 0
                while p < len(q):
                    e = p
                    while e < len(q) and q[e] == "#":
                        e += 1
                    if e > p:
                        x0, x1 = X0(k, p), X0(k, e - 1) + sw
                        stone(b, at, still, x0, x1, top - sh, top, "wall", ((col + p + .5 * (k % 2)) / COLS, k / ROWS, (col + e + .5 * (k % 2)) / COLS, (k + 1) / ROWS), {}, j, r, tag="stone")
                    p = max(e, p + 1)
                continue
            for p, c in enumerate(q):
                x0, x1 = X0(k, p), X0(k, p) + sw
                u = (col + p + .5 * (k % 2)) / COLS
                uv = (u, k / ROWS, u + 1 / COLS, (k + 1) / ROWS)
                if c in "#c":
                    own = k == 0
                    side = lambda z0, z1: None if beside(k, z0, z1) > .5 else "edge" if own else "break"
                    o_ = dict(left=side(x0 - .02, x0 - .001), right=side(x1 + .001, x1 + .02), top="edge" if k == 0 or beside(k - 1, x0, x1) < .75 else None, foot=None if k < n - 1 and beside(k + 1, x0, x1) > .75 else "break")
                    if c == "c":
                        stone(b, at, still, x0 + .004, x1 - .004, top - sh, top + .010, "china", (0, 0, 1, 1), {z: "china" for z in o_}, j, r, push=-.020, tag="china")
                        continue
                    stone(b, at, still, x0, x1, top - sh, top, "wall", uv, o_, j, r, push=r.uniform(-.004, .004) if b.lod == 0 else 0)
                    bare = [(max(x0, z0), min(x1, z1)) for z0, z1 in ([(x0, x1)] if k == 0 else [(x0, x0 + sw / 2), (x0 + sw / 2, x1)]) if k == 0 or k == 1 and beside(0, z0 + .001, z1 - .001) < .1]
                    for z0, z1 in ([(x0, x1)] if len(bare) == 2 else bare):                   # its own upper edge is laid with silver
                        f = lambda x, y, d: still(at(x, top + y, d))
                        lip, h = .010, .017
                        A = np.array([f(z0 - .006, 0, DEEP + lip), f(z1 + .006, 0, DEEP + lip), f(z1 + .006, 0, -.008), f(z0 - .006, 0, -.008)])
                        B = A + (M @ Y) * h
                        b.grid(np.array([[B[0], B[3]], [B[1], B[2]]]), "silver", j, None, M @ Y, tag="coping")
                        for e in range(4):
                            z = (e + 1) % 4
                            s0, l = r.random(), np.linalg.norm(A[z] - A[e]) / WHOLE
                            b.grid(np.array([[A[e], B[e]], [A[z], B[z]]]), "edge", j, np.array([[[s0, .95], [s0, .05]], [[s0 + l, .95], [s0 + l, .05]]]), (A[e] + A[z]) / 2 - A.mean(0), tag="coping")
                elif c == "/":                                                               # one that drifts away
                    m = still(at((x0 + x1) / 2, top - sh / 2, DEEP / 2))
                    s = -1 if p < len(q) / 2 else 1
                    W, step = spin(unit(r.normal(0, 1, 3)), r.uniform(12, 20)), t * s * r.uniform(.045, .070) - Y * r.uniform(.010, .035) + o * r.uniform(.020, .045)
                    mv = lambda P: m + step + (still(P) - m) @ W.T
                    stone(b, at, mv, x0 + .004, x1 - .004, top - sh + .004, top - .004, "wall", uv, dict(left="break", right="break", top="break", foot="break"), j, r)
                elif c == "o":                                                               # one that is lost: only its edge, dashed in light
                    Q = np.array([(x0 + .008, top - sh + .008), (x1 - .008, top - sh + .008), (x1 - .008, top - .008), (x0 + .008, top - .008)])
                    for e in range(4):
                        z0, z1 = Q[e], Q[(e + 1) % 4]
                        m = max(2, int(round(np.linalg.norm(z1 - z0) / .042)))
                        for h in range(m):
                            v = (h + np.array([.0 if h == 0 else .18, 1. if h == m - 1 else .82])) / m
                            G = z0 + (z1 - z0) * v[:, None]
                            thread(b, still(at(G[:, 0], G[:, 1], DEEP)), .0030, j)
        # ---- a window, and in it there is light
        if window is not None:
            k, p = window
            c, y, w, h = -wide / 2 + (p + .5) * sw, y0 + (n - k - 1) * sh + .012, .062, .118
            f = lambda x, z, d: still(at(c + x, y + z, DEEP + d))
            x = np.linspace(-1, 1, b.R(10, 2) + 1)
            arch = h + w * np.sqrt(np.clip(1 - x ** 2, 0, 1)) * 1.15
            tall = h + w * 1.15
            P = np.stack([f(x * w, 0 * x, .005), f(x * w, arch, .005)], 1)
            b.grid(P, "pane", j, np.stack([np.stack([(x + 1) / 2] * 2, 1), np.stack([0 * x + 1, 1 - arch / tall], 1)], -1), M @ o, tag="window")
            if b.lod < 3:
                z = np.radians(np.linspace(0, 180, b.R(9, 2) + 1))
                F = np.vstack([[(w + .007, -.004)], np.stack([np.cos(z) * (w + .007), h + np.sin(z) * (w * 1.15 + .007)], 1), [(-w - .007, -.004)]])
                b.limb(f(F[:, 0], F[:, 1], .006), lambda v: 0 * v + .0125, "silver", j, 6 if b.lod == 0 else 4, up=M @ o, tag="window")
                b.limb(f(np.array([-w - .030, w + .030]), np.array([-.012, -.012]), .014), lambda v: 0 * v + .0155, "silver", j, 6 if b.lod == 0 else 4, up=M @ o, tag="window")
            if b.lod == 0:
                b.limb(f(np.array([0, 0.]), np.array([0, tall]), .006), lambda v: 0 * v + .0055, "silver", j, 4, up=M @ o, tag="window")
        # ---- a sign grips where it would fall apart, and crumbs hang under its foot
        if b.lod < 2:
            e = (1 if i % 2 else -1) * wide * .28
            sign(b, i * 5 + 1, still(at(e, y0 + sh * (n - 3 if n > 3 else 1), DEEP + .012)), t, M @ o, .095, j)      # over a joint under the band of writing
            for h in range(4 if b.lod == 0 else 2):
                k = r.uniform(.030, .058)
                crystal(b, still(at(r.uniform(-.5, .5) * wide, y0 - r.uniform(.0, .055), r.uniform(-.01, DEEP + .03) + (.05 if abs(a) < 60 else 0))), r.normal(0, 1, 3), r.normal(0, 1, 3), k, k * .55, j, thick=.6, back=.6, tag="crumb")


# ------------------------------------------------------------------------------------------------ what is left of its winding stair
def stair(b, L):
    j, r = b.w("shell"), np.random.default_rng(12)
    axis, n = np.array([.0, 0, -2.215]), 7
    for i in range(n):
        q = math.radians(212 - 34 * i)
        d, w = np.array([math.sin(q), 0, math.cos(q)]), np.array([math.cos(q), 0, -math.sin(q)])
        y, r0, r1 = 1.035 + .087 * i, .105, .43 - .012 * (i % 3)
        M = spin(unit(r.normal(0, 1, 3)), r.uniform(-4, 4))
        c = axis + d * (r0 + r1) / 2 + Y * y
        go_ = lambda P: c + (np.asarray(P, float) - c) @ M.T
        A = np.array([axis + d * r0 - w * .040, axis + d * r0 + w * .040, axis + d * r1 + w * .118, axis + d * (r1 + .012), axis + d * r1 - w * .118]) + Y * y
        if b.lod > 1:
            A = A[[0, 1, 2, 4]]
        h = .044
        T, B = go_(A), go_(A - Y * h)
        uvs = np.array([[(p - axis - d * r0) @ d / (r1 - r0), .5 + (p - axis) @ w / .25] for p in A])
        m = len(A)
        ring = np.r_[np.arange(m), 0]
        b.grid(np.stack([T[ring], np.repeat(T.mean(0)[None], m + 1, 0)], 1), "step", j, np.stack([uvs[ring], np.repeat(uvs.mean(0)[None], m + 1, 0)], 1), M @ Y, tag="stair")
        if b.lod == 3:
            continue
        b.grid(np.stack([B[ring], np.repeat(B.mean(0)[None], m + 1, 0)], 1), "inside", j, None, -M @ Y, tag="stair")
        for e in range(m):
            z = (e + 1) % m
            l, s0 = np.linalg.norm(A[e] - A[z]), r.random()
            name, u0, u1, v = ("break", s0, s0 + l / WHOLE, (.06, .60)) if e == 0 else ("step", .04 + .3 * s0, .04 + .3 * s0 + l * 1.3, (.74, .97))      # where it broke out of the tower, it shines; its sides are hewn stone
            b.grid(np.array([[T[e], B[e]], [T[z], B[z]]]), name, j, np.array([[[u0, v[0]], [u0, v[1]]], [[u1, v[0]], [u1, v[1]]]]), (T[e] + T[z]) / 2 - T.mean(0), tag="stair")
        if b.lod < 2:                                                                        # its worn edges are bound with silver
            for e in range(1, m):
                z = (e + 1) % m
                if e in (2, 3):
                    b.limb(np.array([T[e], T[z]]), lambda t: 0 * t + .0075, "silver", j, 4, tag="stair")
            if i in (1, 4):
                sign(b, i + 3, go_([(A[0] + A[1]) / 2 - d * .040 - Y * .02])[0], Y, d, .080, j, .0045)
        if b.lod == 0:
            crystal(b, axis + d * (r0 - .04) + Y * (y - .05), r.normal(0, 1, 3), r.normal(0, 1, 3), .036, .020, j, thick=.6, back=.6, tag="crumb")


# ------------------------------------------------------------------------------------------------ mask, tail, legs
def face(L, u, v):
    """The mask: u from its right edge (0) over the ridge to the left (1), v from the nape (0) to the nose (1). It lies close, with a low brow over the eyes, and leaves the face what it is."""
    z, t = NAPE + (NOSE - NAPE) * np.asarray(v, float), np.asarray(u, float) * 2 - 1
    phi = np.abs(t) * EDGE(z)
    brow = .015 * np.exp(-((z - 2.18) / .12) ** 2) * np.exp(-((phi - 36) / 8) ** 2)
    keel = .009 * np.exp(-(phi / 9) ** 2) * ss(1.72, 1.95, z) * ss(NOSE, 2.36, z)
    return L.trunk.at(z, np.sign(t) * phi, .010 + brow + keel)


def surfaces(b, L):
    """name, side, plate, how much air, the joints it takes its weights from"""
    T, lin, a = L.trunk, np.linspace, []
    axis = lambda z: np.stack([0 * z, T.mid(z), z], -1)
    for name, z, p0, p1, air in (("tail", lin(-2.13, -3.00, 27), 72, 66, .034), ("tip", lin(-3.07, -3.70, 23), 78, 70, .030)):
        a.append((name, 1, Plate(name, [T.at(q, lin(p, -p, 21), 0) for q, p in zip(z, lin(p0, p1, len(z)))], axis(z)), air, None))
    for s, k in ((1, "L"), (-1, "R")):
        for n, h, p in (("forearm", lin(.07, .31, 11), lin(-46, 60, 15)), ("lower_leg", lin(.07, .31, 11), lin(-58, 62, 15))):
            t = L.limb[n, k]
            a.append(("shin", s, Plate("shin", [t.at(q, p, 0) for q in h], X * s, s), .030, [f"{n}_{k}"]))
    return a


def plates(b, L):
    r, f = np.random.default_rng(11), L.f
    for name, s, pl, air, names in surfaces(b, L):
        if b.lod == 3:                                                                       # from far away: the whole plate in one
            S = Skin(pl.S.P, None, pl.S.P.mean((0, 1)) - pl.S.N.mean((0, 1)))
            S.N = pl.S.N
            A, B = np.meshgrid(np.linspace(0, 1, {"tail": 4, "tip": 3}.get(name, 1) + 1), np.linspace(0, 1, 3), indexing="ij")
            P = S.at(A, B, air)
            b.grid(P, name, f.skin(P.reshape(-1, 3), names), np.stack([A, B], -1), tag=name, up=S.n(A, B))
            continue
        moves = {}
        for k, (P, E) in enumerate(pl.C):
            m = cells.middle(P)
            c, n = pl.at(m), pl.n(m)
            push = (c - pl.at(np.array([pl.w, pl.h]) * .5)) * .03
            moves[k] = mv = Move(c, n, air + r.uniform(-.006, .010), 3.5, r, push - n * (push @ n))
            j = f.like(c, names)
            lost(b, pl, k, j, mv) if k in pl.lost else piece(b, pl, k, j, mv, thick=.013, seed=len(name) * 7 + (s < 0))
        for i, (q, along, across, pair) in enumerate(cells.held(name)):                      # a sign grips across a crack
            c, n = pl.at(q), pl.n(q)
            c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
            sign(b, len(name) * 3 + i * 5 + (s < 0), c + n * .008, pl.at(q + across * .02) - pl.at(q - across * .02), n, .100 if name == "tail" else .072, f.like(pl.at(q), names))
    u, v = np.meshgrid(np.linspace(0, 1, 49), np.linspace(0, 1, 61), indexing="ij")
    pl, j = Plate("face", face(L, u, v), Y, flat=.06), b.w("head")
    if b.lod == 3:
        A, B = np.meshgrid(np.linspace(0, 1, 5), np.linspace(0, 1, 6), indexing="ij")
        b.grid(face(L, A, B) + Y * .010, "face", j, np.stack([A, B], -1), tag="face", up=np.tile(Y, (30, 1)))
        return
    moves = {}
    for k, (P, E) in enumerate(pl.C):
        m = cells.middle(P)
        c, n = pl.at(m), pl.n(m)
        loosely = ss(.55, .05, m[1] / pl.h)                                                  # towards the nape the pieces come loose, but no more than has room under the shell's rim
        moves[k] = mv = Move(c, n, (.005 if k not in pl.lost else .016) + .012 * loosely + r.uniform(0, .003), .8 + 1.2 * loosely, r)
        lost(b, pl, k, j, mv) if k in pl.lost else piece(b, pl, k, j, mv, thick=.010, bevel=.0032, seed=5)
    for i, (q, along, across, pair) in enumerate(cells.held("face")):
        c, n = pl.at(q), pl.n(q)
        c = (moves[pair[0]](c) + moves[pair[1]](c)) / 2
        sign(b, 2 + i * 4, c + n * .005, pl.at(q + across * .02) - pl.at(q - across * .02), n, .062, j, .0038)


def brows(b, L):
    """Quills over the eyes, laid back along the temples like an old man's eyebrows: thin and close, for they go into the shell with the head."""
    T, j = L.trunk, b.w("head")
    for s in (1, -1):
        for i, (z, phi, long, up) in enumerate(((2.135, 47, .235, 5), (2.075, 54, .265, 2), (2.015, 60, .240, -1), (1.950, 64, .190, -3))):
            if b.lod == 3 and i != 1:
                continue
            p, q = T.at(z, s * phi, .016 + .004 * (3 - i)), T.at(z - long, s * (phi - up), .020 + .003 * (3 - i))
            _, n, *_ = T.on(z - long * .4, s * phi)
            crystal(b, p, q - p, np.cross(q - p, n), float(np.linalg.norm(q - p)), .036 if b.lod < 3 else .06, j, thick=.30, back=.16, tag="brow")


def flying(b, L):
    """Loose pages: out of the gable, round the stair and away over the tail."""
    j = b.w("shell")
    for i, (x, y, z, h, turn, lean, back_, curl) in enumerate(((-.30, 1.62, -1.96, .27, 38, 22, 24, .8), (.34, 1.74, -2.06, .24, -52, -26, 40, -.9), (-.44, 1.36, -2.34, .25, 66, -14, 34, .9), (.10, 1.80, -2.36, .22, 20, 34, 58, -.8),
                                                               (-.12, 1.50, -2.66, .21, -34, -30, 48, .9), (.30, 1.42, -2.82, .185, 58, 24, 66, -1.), (-.20, 1.26, -3.06, .165, 80, -36, 60, .9), (.08, 1.18, -3.32, .145, -64, 30, 72, -1.), (-.05, 1.02, -3.60, .120, 34, 20, 80, 1.))):
        if b.lod < 3 or i % 2 == 0:
            loose(b, [x, y, z], h * (1.15 if b.lod == 3 else 1), turn, lean, back_, curl, i, j)


# ------------------------------------------------------------------------------------------------ what the armor does to the animal itself
def under(P):
    """Does a place lie between the covers and the shell? -> how far it is inside, metres"""
    q = back(P)
    s = np.where(q[:, 0] >= 0, 1, -1)
    e = np.radians(np.where(s > 0, SLOPE[1], SLOPE[-1]))
    dx, dy = np.abs(q[:, 0]) - ROOT, q[:, 1] + .010
    along, high = dx * np.cos(e) - dy * np.sin(e), dx * np.sin(e) + dy * np.cos(e)
    return (along < WIDE + .02) & (np.abs(q[:, 2]) < HALF * 1.04) & (high > -.13)


def loses(name, P, F, level, L):
    """The ferns that stood where the book lies now, leaf by leaf; those before the front gable and round the eaves stay."""
    if name != "fern":
        return np.zeros(len(P), bool)
    hit, n, top = under(P), len(P), np.arange(len(P))
    for _ in range(40):
        m, new = top[F].min(1), top.copy()
        for k in range(3):
            np.minimum.at(new, F[:, k], m)
        if (new == top).all():
            break
        top = new
    return np.isin(top, np.unique(top[hit]))


def flat(L, name, P, lead):
    """Only under the mask, which lies close, is the skin pressed down to its smooth shape."""
    if name not in PARTS or name == "shell":
        return P
    T, z = L.trunk, P[:, 2]
    phi, r = np.degrees(np.arctan2(P[:, 0], P[:, 1] - T.mid(z))), np.hypot(P[:, 0], P[:, 1] - T.mid(z))
    on = (lead == "head") & (z > NAPE) & (z < NOSE) & (np.abs(phi) < EDGE(z) - 1.5)
    want = np.where(on, np.minimum(r, T.r(z, phi) - .004), r)
    k = (want / np.maximum(r, 1e-9))[:, None]
    return np.where((want < r)[:, None], np.column_stack([P[:, 0] * k[:, 0], T.mid(z) + (P[:, 1] - T.mid(z)) * k[:, 0], z]), P)


def build(b, flesh):
    L = Lay(flesh)
    book(b, L)
    vane(b, L)
    lamp(b, L)
    wall(b, L)
    stair(b, L)
    plates(b, L)
    brows(b, L)
    flying(b, L)
    return L
