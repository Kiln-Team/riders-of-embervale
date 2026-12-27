# SPDX-License-Identifier: MIT
"""Spellbound (l2) on the fox. The arch-mage counted its tails and found eight missing. So he drew them, in light: they spring from a broken clasp at the root of the brush, eight sockets for eight tails, and swing a moment after
the real one. The dark crystal it wears was smashed long ago; a spell holds the splinters where they were, and every time the fox arches its back the plates open and threads of light pull them together again. Before its breast hangs
the star every fox of that kind guards.

The plates and how they break are the horse's (art/model/armours/l2_cells.py), the splinters are built as the leopard's (art/leopard/armour/l2.py). No new joint, no changed clip."""
import math

import numpy as np

from . import l2_break
from .l2_break import cells
from .l2_sheet import KITE, SOFT, VEILS, WHOLE, WISPS
from .shapes import Hide, X, Y, Z, curve, lerp, spline, ss, unit


# ------------------------------------------------------------------------------------------------ a plate and its splinters
class Plate:
    """A surface with its size in metres and its cracks; where(u, v) -> h, a, lift on the shell."""

    def __init__(s, name, shell, where, out):
        s.name, (s.w, s.h), s.where = name, cells.SIZE[name], where
        U, V = np.meshgrid(np.linspace(0, 1, 41), np.linspace(0, 1, 41), indexing="ij")
        h, a, d = where(U, V)
        s.S = Hide(shell.at(h, a, d), None, out)
        s.C, s.cracks = cells.fracture(name)
        s.lost, s.china = cells.special(name, s.C)

    def at(s, q, d=0.):
        q = np.asarray(q, float)
        return s.S.at(q[..., 0] / s.w, q[..., 1] / s.h, d + 0 * q[..., 0])

    def n(s, q):
        q = np.asarray(q, float)
        return s.S.n(q[..., 0] / s.w, q[..., 1] / s.h)

    def spot(s, k):
        """h and a of the middle of piece k"""
        m = cells.middle(s.C[k][0])
        return tuple(float(x) for x in s.where(np.array(m[0] / s.w), np.array(m[1] / s.h))[:2])


def emit(b, V, F, uv, isl, W, tag):
    V, F = np.asarray(V, float), np.asarray(F, int)
    c = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    keep = np.linalg.norm(c, axis=1) > 1e-10
    F, c, N = F[keep], c[keep], np.zeros_like(V)
    for k in range(3):
        np.add.at(N, F[:, k], c)
    b.add(V, F, uv, unit(N), isl, np.tile(W, (len(V), 1)) if W.ndim == 1 else W, False, tag)


def sides(b, lo, hi, s0, z0, z1, on, isl, W, tag, turn):
    """Facets between two loops of points: every one takes the light for itself, as broken glass does."""
    j = np.roll(np.arange(len(lo)), -1)[on]
    V = np.stack([lo[on], lo[j], hi[j], hi[on]], 1).reshape(-1, 3)
    a, z = s0[:-1][on] / WHOLE, s0[1:][on] / WHOLE
    uv = np.stack([np.stack([a, z, z, a], 1), np.broadcast_to([z1, z1, z0, z0], (len(a), 4))], -1).reshape(-1, 2)
    i = np.arange(len(a))[:, None] * 4
    F = np.vstack([i + [0, 1, 2], i + [0, 2, 3]])
    emit(b, V, F if turn > 0 else F[:, ::-1], uv, isl, W, tag)


def splinter(b, pl, k, W, thick=.014, bevel=.0035, flat=.18, tag="splinter"):
    """Piece k of the plate: a slab with a bevelled face, chipped sides that glow, and a back."""
    P, E = pl.C[k][0], np.array(pl.C[k][1], bool)
    g, m, size = cells.gap(pl.name), cells.middle(P), math.sqrt(cells.area(P))
    A, B = cells.inset(P, E, g), cells.inset(P, E, g + bevel, bevel)
    if A is None or B is None:
        return
    r, step = np.random.default_rng(len(pl.name) * 1000 + k), (.018, .070, 9., 9.)[b.lod]
    q = [(i, j / n) for i in range(len(P)) for n in [max(1, round(float(np.linalg.norm(P[(i + 1) % len(P)] - P[i])) / step))] for j in range(n)]
    ix, t = np.array([i for i, _ in q]), np.array([x for _, x in q])[:, None]
    A, B = (Q[ix] * (1 - t) + np.roll(Q, -1, 0)[ix] * t for Q in (A, B))
    n = len(q)
    if b.lod == 0:                                                                          # the break is chipped: shallow shells of different depth along it
        chip = np.abs(np.convolve(r.normal(0, 1, n + 2), [.3, .4, .3], "valid")) * .0060 * ~E[ix] * (t[:, 0] > 0)
        B = B + unit(m - B) * chip[:, None]
    c, nr = pl.at(m), pl.n(m)
    level = lambda Q: Q - nr * (((Q - c) @ nr) * flat)[:, None]                              # cut, not hammered: each a little flatter than the plate was, so each mirrors the sky in its own way
    rings = ([1., .80, .60, .40, .20] if pl.name == "brow" and b.lod == 0 else [1., .5]) if b.lod == 0 or b.lod == 1 and size > .11 else [1.]
    UV = [m + (B - m) * x for x in rings] + [m[None]]
    top = [level(pl.at(u)) for u in UV]
    turn = 1 if np.cross(top[0] - c, np.roll(top[0], -1, 0) - c).sum(0) @ nr > 0 else -1
    i, j = np.arange(n), np.roll(np.arange(n), -1)
    F = [np.column_stack(q) + n * z for z in range(len(rings) - 1) for q in ((i, j, j + n), (i, j + n, i + n))] + [np.column_stack([i, j, 0 * i + n]) + n * (len(rings) - 1) * np.array([1, 1, 1])]
    F[-1][:, 2] = n * len(rings)
    F = np.vstack(F)
    emit(b, np.vstack(top), F if turn > 0 else F[:, ::-1], np.vstack(UV) / [pl.w, pl.h], pl.name, W, tag)
    if b.lod == 3:
        return
    rim = level(pl.at(A)) - nr * bevel if b.lod < 2 else top[0]
    if b.lod < 2:
        V, F = np.vstack([rim, top[0]]), np.vstack([np.column_stack([i, j, j + n]), np.column_stack([i, j + n, i + n])])
        emit(b, V, F if turn > 0 else F[:, ::-1], np.vstack([A, B]) / [pl.w, pl.h], pl.name, W, tag)
    low = rim + (c - rim) * (.010 / max(size, .03)) - nr * (thick + np.abs(r.normal(0, .0025, (n, 1))) * (b.lod == 0))
    s0 = np.r_[0, np.cumsum(np.linalg.norm(np.roll(rim, -1, 0) - rim, axis=1))] + r.random()
    own = E[ix]
    if b.lod == 0:                                                                          # and it isn't one flat cut: a step runs along the middle of it
        same = (own == own[i - 1])[:, None]
        half = (rim + low) / 2 + (unit(rim - c) * r.normal(0, .0016, (n, 1)) + nr * r.normal(0, .0022, (n, 1))) * same - unit(rim - c) * .0012
        for lo, hi, z0, z1 in ((half, rim, .05, .45), (low, half, .45, .93)):
            if (~own).any():
                sides(b, lo, hi, s0, z0, z1, ~own, "break", W, tag, turn)
    elif (~own).any():
        sides(b, low, rim, s0, .05, .93, ~own, "break", W, tag, turn)
    if own.any():
        sides(b, low, rim, s0, .12, .88, own, "edge", W, tag, turn)
    if b.lod < 2:
        w = A - m
        w = .5 + w * (.48 / np.abs(w).max())
        F = np.column_stack([j, i, 0 * i + n])
        emit(b, np.vstack([low, low.mean(0)]), F if turn > 0 else F[:, ::-1], np.vstack([w, [[.5, .5]]]), "inside", W, tag)


def rail(b, pl, k, W, r=.0042):
    """The silver bead along the plate's own edge, broken where the plate is broken."""
    P, E = pl.C[k]
    a = cells.inset(P, E, cells.gap(pl.name) + .002, .004)
    if a is None or b.lod > 1:
        return
    c, nr = pl.at(cells.middle(P)), pl.n(cells.middle(P))
    for i in range(len(P)):
        q, z = a[i], a[(i + 1) % len(P)]
        l = float(np.linalg.norm(z - q))
        if E[i] and l > .012:
            G = pl.at(q + (z - q) * np.linspace(0, 1, max(1, b.R(l / .04)) + 1)[:, None])
            G = G - nr * (((G - c) @ nr) * .18)[:, None]
            b.limb(G, lambda t: 0 * t + r, "trim", W, 5, up=nr, uv=lambda t, v, l=l: np.stack([t * l / WHOLE, v], -1), tag="rail")


# ------------------------------------------------------------------------------------------------ light
def sign(b, k, c, across, n, size, W, r=.0042, tag="sign"):
    """Sign k standing on n, its upright along `across`: over a crack it holds both sides."""
    if b.lod > 2:
        return
    n = unit(n)
    up = unit(across - n * (across @ n))
    side = np.cross(up, n)
    for q in cells.SIGNS[k % 12]:
        if b.lod and len(q) > 5:
            q = q[[0, len(q) // 2, -1]] if b.lod == 2 or len(q) % 4 != 1 else q[::4 if len(q) > 9 else 2]
        b.limb(c + (side * q[:, :1] + up * q[:, 1:]) * size, lambda t: 0 * t + r * size / .06, "rune", W, 4, .85, up=n, tag=tag)


def flame(b, pl, k, W, seed):
    """A lost piece: a small flame in light where it was, as the arch-mage remembers it."""
    if b.lod > 2:
        return
    P = pl.C[k][0]
    m, r = cells.middle(P), min(.42 * math.sqrt(cells.area(P)), .085)
    t = np.linspace(0, 1, b.R(12, 4) + 1)
    for s, big in ((1, 1.), (-1, 1.), (1, .45)):
        x = s * big * r * .62 * np.sin(np.pi * t ** .8) * (1 - .25 * t) + .22 * r * np.sin(3 * t + .4) * t
        y = r * big * (.85 - 1.9 * t) + (0 if big == 1 else .25 * r)
        w = .0052 * big ** .5 * (1 - np.abs(2 * t - 1) ** 3) + .0007
        Q = np.stack([np.stack([m[0] + x + q * w, m[1] + y], -1) for q in (-1, 0, 1)], 1)
        b.grid(pl.at(Q, np.broadcast_to([.006, .0086, .006], Q.shape[:2])), "spot", W, np.full((*Q.shape[:2], 2), .5), pl.n(m), tag="drawn")



def threads(b, pl, W, each=.055, r=.0017):
    """From splinter to splinter across every crack: threads of light, one end on each side. In the whole armor they lie hidden in the crack; the further it breaks open the longer they are drawn."""
    if b.lod > 1:
        return
    r_, seen = np.random.default_rng(len(pl.name)), 0
    for i, (P, E) in enumerate(pl.C):
        c = cells.middle(P)
        for e in range(len(P)):
            a, z = P[e], P[(e + 1) % len(P)]
            l = float(np.linalg.norm(z - a))
            if E[e] or l < .03 or i not in W:
                continue
            d = (z - a) / l
            o = np.array([-d[1], d[0]])
            o = o if o @ (a - c) > 0 else -o
            for x in np.arange(each / 2 * r_.uniform(.6, 1.2), l - .012, each * (1 if b.lod == 0 else 2)):
                q = a + d * x
                j = cells.at(pl.C, q + o * .010, sure=True)
                if j is None or j <= i or j not in W:
                    continue
                x2 = np.clip(x + r_.choice([-1, 1]) * r_.uniform(.008, .026), .008, l - .008)
                if cells.at(pl.C, a + d * x2 + o * .010, sure=True) != j:
                    x2 = x
                A, B = pl.at(q - o * .005, -.0075), pl.at(a + d * x2 + o * .005, -.0075)
                n, t = pl.n(q), unit(B - A)
                s = unit(np.cross(n, t))
                g = np.linspace(0, 2 * math.pi, 4)
                O = (np.cos(g)[:, None] * s + np.sin(g)[:, None] * np.cross(t, s)) * r * (1 if b.lod == 0 else 1.5)
                b.grid(np.stack([A + O, B + O]), "light", np.repeat([W[i], W[j]], 4, 0), np.full((2, 4, 2), .5), np.stack([A, B]), tag="thread")
                seen += 1
    return seen


def held(b, pl, W, size, seed=0):
    """The few places where a sign grips across a crack."""
    for k, (m, d, q, (i, j)) in enumerate(cells.held(pl.name)):
        if i in W and j in W:
            c, n = pl.at(m), pl.n(m)
            sign(b, l2_break.GRIP[(k + seed) % 7], c + n * .011, pl.at(m + q * .02) - pl.at(m - q * .02), n, size, (W[i] + W[j]) / 2)


def broken(b, pl, weigh, size=.060, seed=0, thick=.014, rails=True, strands=True):
    """A whole plate, broken. weigh(k, h, a) -> the joints piece k hangs on."""
    W, b.part = {}, " " + pl.name
    for k in range(len(pl.C)):
        w, b.part = b.w(weigh(k, *pl.spot(k))), f" {pl.name}.{k}"
        if k in pl.lost:
            flame(b, pl, k, w, seed + k)
            continue
        W[k] = w
        splinter(b, pl, k, w, .009 if k == pl.china else thick)
        if rails and k != pl.china:
            rail(b, pl, k, w)
    b.part = " " + pl.name
    held(b, pl, W, size, seed)
    if strands:
        threads(b, pl, W)
    b.part = ""


# ------------------------------------------------------------------------------------------------ the plates on it
LEAF = curve([0, .10, .30, .55, .78, .93, 1], [.34, .62, .94, 1., .74, .30, .05])
WIDE = curve([-1.14, -1.00, -.80, -.58, -.40], [34, 46, 54, 55, 47])                         # how far down the croup's plate reaches, degrees
LIFT = .040                                                                                 # how high the plates stand over the cushion of its fur


def leaf(U, V, top, end, half, R):
    """A leaf from `top` to `end` (h, a), `half` as wide as that in metres; R: how thick she is there. -> h, a"""
    k = math.degrees(1 / R)
    d = np.array([end[0] - top[0], (end[1] - top[1]) / k])
    q = np.array([-d[1], d[0]]) / np.linalg.norm(d)
    x = (2 * U - 1) * half * LEAF(V)
    return top[0] + d[0] * V + q[0] * x, top[1] + (d[1] * V + q[1] * x) * k


def kite(b, c, A, B, w, h, thick, W, tag="kite"):
    """A flat cut stone, its point along B."""
    Q = np.array([c + A * (x - .5) * w + B * (y - .20) * h for x, y in KITE])
    if b.lod == 3:
        return
    n, m = unit(np.cross(A, B)), Q[[0, 2]].mean(0)
    for s in (1, -1):
        F = np.array([(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)])
        V = np.vstack([Q, m + n * s * thick / 2])
        f = np.cross(V[1] - V[0], V[4] - V[0]) @ n * s > 0
        for t in F:                                                                         # cut: each facet by itself
            b.add(V[t if f else t[::-1]], [[0, 1, 2]], np.vstack([KITE, [[.5, .20]]])[t if f else t[::-1]], np.tile(unit(np.cross(V[t[1]] - V[t[0]], V[t[2]] - V[t[0]]) * (1 if f else -1)), (3, 1)), "kite", np.tile(b.w(W), (3, 1)), False, tag)


def plates(b, B, skin):
    def croup(U, V):
        h, x = lerp(-.395, -1.115, V), 2 * U - 1
        return h + .035 * np.abs(x) ** 2.5 * (1 - 2 * V), x * WIDE(h), LIFT + .014 * np.abs(x) ** 3
    broken(b, Plate("croup", B.trunk, croup, Y), lambda k, h, a: skin.w(B.trunk.at(h, a)), .058, 0)
    for s, n in ((1, "L"), (-1, "R")):
        def blade(U, V):                                                                     # a leaf down its shoulder, behind the ruff
            h, a = leaf(U, V, (.485, 47), (.300, 112), .150, .40)
            return h, s * a, LIFT + .010 * V
        broken(b, Plate("blade" + n, B.front, blade, X * s + Y * .5), lambda k, h, a: skin.w(B.front.at(h, a), 40, .12), .048, 5 + s)

        def haunch(U, V):                                                                    # and one down its thigh
            h, a = leaf(U, V, (-.955, 66), (-.735, 116), .112, .40)
            return h, s * a, LIFT + .012
        broken(b, Plate("haunch" + n, B.trunk, haunch, X * s + Y * .3), lambda k, h, a: skin.w(B.trunk.at(h, a)), .046, 9 + s)


BROW = curve([0, .16, .40, .62, .85, 1], [7, 14, 20, 15.5, 7, 1.5])                          # half as wide as this, degrees


def brow(b, B, skin):
    """No mask: a flame of three pieces on its forehead, between the ears. Its face stays its own."""
    def place(U, V):
        x, h = 2 * U - 1, lerp(.300, .590, V)
        return h, x * BROW(V), .020 + .010 * np.exp(-(x / .16) ** 2)
    broken(b, Plate("brow", B.head, place, Y), lambda k, h, a: "head", .030, 3, .008, strands=False)


def star(b, B, skin):
    """The star it guards: a ball of light in a broken silver ring, on a chain that sinks into the ruff."""
    W = b.w({"fur_bib": .55, "neck_001": .25, "spine_006": .20}) if "fur_bib" in b.joints else skin.w(B.front.at(.62, 180), 40, .15)
    c, n, t, q = B.front.on(.640, 180)
    c, r = c + n * .105, .058
    k = np.linspace(0, math.pi, b.R(12, 4) + 1)
    up = unit(Y - n * (Y @ n))
    b.limb(c + up * (r * np.cos(k))[:, None], lambda x: r * np.sin(x * math.pi) + .0004, "star", W, 16, up=n, tag="star")
    side = np.cross(up, n)
    for a0, a1, R in ((-62, 58, .094), (80, 156, .094), (172, 262, .094)) if b.lod < 3 else ((-150, 150, .094),):       # three pieces are left of the ring
        g = np.radians(np.linspace(a0, a1, b.R((a1 - a0) / 9, 2) + 1))
        b.limb(c + (side * np.cos(g)[:, None] + up * np.sin(g)[:, None]) * R, lambda x: 0 * x + .0068, "trim", W, 7, up=n, uv=lambda x, v, l=math.radians(a1 - a0) * R: np.stack([x * l / WHOLE, v], -1), tag="star ring")
    for g in (69, 164, 280, 0, -180 + 40):
        o = side * math.cos(math.radians(g)) + up * math.sin(math.radians(g))
        kite(b, c + o * .106, np.cross(o, n), o, .022, .050, .010, W, tag="star ring")
    for s in (1, -1):                                                                         # the chain
        a = np.linspace(176, 14, b.R(26, 5) + 1)
        line = B.front.at(curve([14, 60, 110, 150, 176], [.585, .60, .650, .690, .690])(a), a * s, curve([14, 60, 110, 150, 176], [.020, .035, .050, .070, .095])(a))
        w = np.array([skin.w(p, 40, .12) for p in line])
        m = ss(120, 176, a)[:, None]
        b.rope(line, .0062, w * (1 - m) + W * m, "trim", 5, WHOLE / .0062, tag="chain", least=5)


# ------------------------------------------------------------------------------------------------ the clasp and the eight tails
ROOT = .300                                                                                 # where round the brush the clasp lies: metres from its beginning
#        degrees round the brush, how far out, how long, how far it swings after the brush (metres nearer to the tip), its own wave
TAILS = ((-29, .60, 1.62, .34, .0), (29, .62, 1.72, .46, 2.1), (-55, .74, 1.78, .52, 4.0), (55, .72, 1.68, .30, 1.2), (-80, .84, 1.70, .28, 2.9), (80, .86, 1.80, .50, 5.1), (-98, .74, 1.72, .36, .8), (98, .72, 1.64, .30, 3.6))
FULL = curve([0, .10, .28, .50, .70, .86, .95, 1], [.024, .062, .112, .152, .170, .135, .070, .004])      # half as wide as this: a fox's brush


def course(B, k, a, out, long, wave):
    """The middle of one of the tails: it leaves the clasp, spreads from the brush and goes its own way beside it; its tip curls away. k: 0 to 1"""
    h = ROOT + k * long
    M = B.tail.mid(np.minimum(h, 1.98)) + np.maximum(h - 1.98, 0)[:, None] * unit(B.tail.mid(1.98) - B.tail.mid(1.80))
    r0 = float(np.linalg.norm(B.tail.at(ROOT, a, .055) - B.tail.mid(ROOT)))
    q = a + 7 * np.sin(k * 5.2 + wave) * k + math.copysign(10, a) * k ** 2 * (abs(a) < 90)
    R = r0 + (out - r0) * (1 - (1 - k) ** 1.9) + .050 * np.sin(k * 6.0 + wave) * k + .10 * k ** 4
    up = Y * (.20 * k ** 3 * ss(40, 100, abs(a)) + .035 * np.sin(k * 7 + wave) * k)[:, None]
    return M + B.tail.way(np.minimum(h, 1.98), q) * R[:, None] + up, h


def clasp(b, B, skin):
    """What is left of it: the upper two thirds of a ring, in tiles, with a silver socket for every tail and stones like claws that hold the light."""
    A = sorted(t[0] for t in TAILS)
    W0 = lambda a: skin.w(B.tail.at(ROOT, a), 40, .10)
    spans = [(A[i] + 3.2, A[i + 1] - 3.2, 0.) for i in range(3)] + [(A[3] + 3.2, -1.6, 0.), (1.6, A[4] - 3.2, 0.)] + [(A[i] + 3.2, A[i + 1] - 3.2, 0.) for i in range(4, 7)] + [(A[7] + 5, A[7] + 26, .022), (A[7] + 36, A[7] + 52, .045)]
    for i, (a0, a1, off) in enumerate(spans):                                                  # the last two have come loose and drift below
        if b.lod > 2 and off:
            continue
        a, h = np.linspace(a0, a1, b.R(5, 1) + 1), np.array([ROOT - .046, ROOT + .046]) + off * .8
        H, Q = np.meshgrid(h, a, indexing="xy")
        P, D = B.tail.at(H, Q, .040 + off), B.tail.at(H, Q, .026 + off)
        w, n = W0((a0 + a1) / 2), B.tail.way(ROOT, (a0 + a1) / 2)
        u = np.linspace(.08 * (i % 3), .08 * (i % 3) + .80, len(a))
        uv = np.stack([np.repeat(u[:, None], 2, 1), np.broadcast_to([0., 1.], (len(a), 2))], -1)
        b.grid(P, "tile_clasp", w, uv, n, tag="clasp")
        if b.lod < 3:
            b.grid(D, "inside", w, uv, -n, tag="clasp")
            l = np.linspace(0, .15, len(a))
            for j, o in ((0, -1), (1, 1)):
                b.grid(np.stack([P[:, j], D[:, j]], 1), "edge", w, np.stack([np.stack([l + .1 * i, 0 * l + v], -1) for v in (.2, .8)], 1), (B.tail.mid(ROOT + .1) - B.tail.mid(ROOT)) * o, tag="clasp")
            for j, o in ((0, -1), (-1, 1)):
                b.grid(np.stack([P[j], D[j]], 1), "break", w, np.array([[(.07 * i, .1), (.07 * i, .7)], [(.07 * i + .055, .1), (.07 * i + .055, .7)]]), (P[-1] - P[0]).mean(0) * o, tag="clasp")
    for a, out, long, lag, wave in TAILS:                                                      # the sockets look where their tails go
        P, _ = course(B, np.array([0, .035, .07]), a, out, long, wave)
        d, w, n = unit(P[2] - P[0]), W0(a), B.tail.way(ROOT, a)
        c = P[0]
        b.limb(c + d * np.array([[-.060], [-.030], [.020], [.034], [.042]]), lambda k: np.interp(k, [0, .25, .5, .75, 1], [.041, .035, .027, .034, .029]), "edge", w, 10, up=n, uv=lambda k, v: np.stack([v * .12, .1 + .8 * k], -1), tag="socket")
        s = np.cross(d, n)
        for g in (30, 150, 270) if b.lod < 2 else ():
            o = n * math.sin(math.radians(g)) + s * math.cos(math.radians(g))
            kite(b, c + d * .034 + o * .034, np.cross(o, d), unit(d + o * .28), .026, .070, .010, w, tag="socket")


def tails(b, B, skin):
    """Eight tails of light, grown like the real one: a faint glowing body and round it, from the clasp to the tip, long loose hairs of light that lean back, so a tail is round and soft from every side, also from behind, where the
    rider's eyes are. Every place hangs on the joints of a place nearer to the brush's tip: so the wave that runs down the brush reaches it later."""
    r = np.random.default_rng(8)
    n = (22, 13, 7, 4)[b.lod]
    k = np.linspace(0, 1, n + 1) ** .92
    for i, (a, out, long, lag, wave) in enumerate(TAILS):
        P, h = course(B, k, a, out, long, wave)
        at = np.minimum(h + lag * np.sin(np.pi * np.minimum(k, .999) ** .8) ** 1.2, 1.97)
        W = np.array([skin.w(B.tail.at(x, a if j == 0 else 0), 40, .10) for j, x in enumerate(at)])
        T = unit(np.gradient(P, axis=0))
        N = unit(B.tail.way(np.minimum(h, 1.98), 0 * h + a))
        N = unit(N - T * (N * T).sum(1, keepdims=True))
        Q = np.cross(T, N)
        w = FULL(k) * (1 + .06 * math.sin(3 * i))
        v = np.linspace(0, 1, (9, 7, 5, 4)[b.lod])                                           # its body: the picture runs round it there and back, so there is no seam
        g = v * 2 * math.pi + i
        o = Q[:, None] * np.cos(g)[None, :, None] + N[:, None] * np.sin(g)[None, :, None]
        u = np.stack([np.repeat(k[:, None], len(v), 1), np.broadcast_to(.16 + .68 * np.abs(1 - 2 * v), (len(k), len(v)))], -1)
        b.grid(P[:, None] + o * (w * .74)[:, None, None], VEILS[i % 2], np.repeat(W, len(v), 0), u, None, soft=True, tag="veil", up=o)
        m, tip = 136, 36
        q = np.concatenate([(np.arange(m - tip) + r.uniform(0, 1, m - tip)) / (m - tip) * .80 + .03, r.uniform(.70, .95, tip)])
        x = np.minimum((q ** (1 / .92) * n).astype(int), n - 1)
        g = np.arange(m) * 2.39996 + r.uniform(-.3, .3, m)
        o = Q[x] * np.cos(g)[:, None] + N[x] * np.sin(g)[:, None]
        c = np.stack([np.interp(q, k, P[:, e]) for e in range(3)], 1)
        f = FULL(q)
        lean = np.interp(q, [0, .25, .55, .8, .95], [.05, .16, .38, .24, .08])                # they stand off most where the tail is fullest, and close to its tip
        long = (.17 + .85 * f) * r.uniform(.75, 1.25, m)
        for part, strips in ((q < .60, WISPS[:3]), (q >= .60, WISPS[3:])):                    # violet where it begins, white towards the tip
            j = np.flatnonzero(part)
            b.fur((c + o * (f * .58)[:, None])[j], o[j], unit(T[x] + o * lean[:, None])[j], long[j], .078, strips, W[x][j], W[np.minimum(x + 2, n)][j], seg=2, droop=-.05, twist=.9, lift=0., up=1., seed=30 + i, tag="wisps")


# ------------------------------------------------------------------------------------------------ what the fur makes room for
def inside(name, back):
    """Whether a place (h, a) lies under a plate that isn't a plain field of h and a."""
    top, end, half, R = back
    k = math.degrees(1 / R)
    d = np.array([end[0] - top[0], (end[1] - top[1]) / k])
    l = np.linalg.norm(d)

    def f(h, a):
        p, q = h - top[0], (np.abs(a) - top[1]) / k
        v = (p * d[0] + q * d[1]) / l ** 2
        x = (-p * d[1] + q * d[0]) / l
        return (v > .01) & (v < .97) & (np.abs(x) < half * LEAF(np.clip(v, 0, 1)) * .95), LIFT + .006 + 0 * h
    return f


def covers(B):
    def croup(h, a):
        x = a / WIDE(np.clip(h, -1.14, -.40))
        return (h < -.40) & (h > -1.11) & (np.abs(x) < .97), LIFT + .010 + .014 * np.abs(np.clip(x, -1, 1)) ** 3

    def ring(h, a):
        return (np.abs(h - ROOT) < .052) & (np.abs(a) < 108), .034 + 0 * h

    def sign(h, a):
        v = (h - .300) / .290
        return (v > .02) & (v < .98) & (np.abs(a) < BROW(np.clip(v, 0, 1)) * .95), .012 + 0 * h
    return (B.trunk, croup), (B.front, inside("blade", ((.485, 47), (.300, 112), .150, .40))), (B.trunk, inside("haunch", ((-.955, 66), (-.735, 116), .112, .40))), (B.tail, ring), (B.head, sign)


def trims(name, a, F, B):
    from .t4 import cut
    return cut(name, a, F, covers(B), "plates")


def build(b, B, skin):
    plates(b, B, skin), brow(b, B, skin), star(b, B, skin), clasp(b, B, skin), tails(b, B, skin)
