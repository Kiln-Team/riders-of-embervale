# SPDX-License-Identifier: MIT
"""Spellbound (l2) on the leopard. An armor that was smashed long ago, and an arch-mage's book that refuses to believe it: every time she stretches in the gallop or in the leap it is whole again for one heartbeat, and every
time she arches it bursts apart over her back. Threads of light run from splinter to splinter and pull them together again. What is lost the book has drawn from memory, in light, and all it remembered were her spots.

How it closes: the plates are laid out over her at her longest (l2_long.npz: the stretch of the running leap; the gallop's is the same within two degrees from joint to joint), broken there, and each splinter goes back to rest
with the joints it is fixed to. So in that one pose they lie edge to edge, whatever their joints; and they are fixed a little further ahead or behind than they lie, so everywhere else each goes its own way.
No new joint, no changed clip."""
import contextlib
import copy
import math
from pathlib import Path

import numpy as np

from .body import LEGS, MID, Body
from . import l2_break
from .l2_break import cells
from .l2_sheet import BREAK, EDGE, KITE, PAGE, WHOLE
from .shapes import Hide, Shell, X, Y, Z, curve, lerp, ss, unit

SOFT = None
HERE = Path(__file__).resolve().parent


class Long:
    """The animal at her longest, her chest where it is at rest: her skin as surfaces, and the way back."""

    def __init__(s, skin):
        q = np.load(HERE / "l2_long.npz")
        names = [str(j) for j in q["joints"]]
        S = q["pose"][[names.index(j) for j in skin.joints]].astype(float)
        S = np.concatenate([S, np.tile([[[0, 0, 0, 1.]]], (len(S), 1, 1))], 1)
        s.S = (np.linalg.inv(S[skin.joints.index("spine_003")]) @ S)[:, :3]
        k = s.skin = copy.copy(skin)
        k.P = s.to(skin.P, skin.W)
        w = np.zeros((len(skin.hair), len(skin.joints)))
        np.add.at(w, (np.arange(len(w))[:, None], skin.q["hair.J"].astype(int)), skin.q["hair.W"])
        k.hair = s.to(skin.hair, w / w.sum(1, keepdims=True))
        z = np.linspace(-1.40, 1.10, 26)
        P = np.column_stack([0 * z, 0 * z + MID, z])
        P = s.to(P, np.array([skin.w((0, 1.60, x), 60, .12) for x in z]))
        for _ in range(3):
            P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4
        P[:, 0] = 0
        s.trunk = Shell(k.part((*LEGS, "tail", "head", "jaw", "ear", "eye", "lid")), np.column_stack([z, P]), -1.36, 1.06, 61, 72, 3, k.hair)              # h is still the place at rest
        P = np.array([(0, 1.44, .86), (0, 1.53, 1.12), (0, 1.62, 1.36), (0, 1.67, 1.52)])
        l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
        P = s.to(P, np.array([skin.w(p + Y * .25, 40, .10) for p in P])) * [0, 1, 1]
        s.neck = Shell(k.part((*LEGS, "tail", "ear", "eye", "lid")), np.column_stack([l, P]), 0, .68, 30, 72, 3, k.hair)

    def mat(s, W):
        return np.tensordot(W, s.S, 1)

    def to(s, P, W):
        M = s.mat(W)
        return np.einsum("nab,nb->na", M[:, :, :3], P) + M[:, :, 3]

    def back(s, P, N, W):
        M = s.mat(W)
        return np.linalg.solve(M[:, :, :3], (P - M[:, :, 3])[..., None])[..., 0], unit(np.einsum("nba,nb->na", M[:, :, :3], N))


@contextlib.contextmanager
def longest(b, L):
    """What is built in here stands on the stretched cat; it is taken back to rest with the joints it hangs on."""
    add = b.add

    def back(P, F, uv, N, isl, joint, soft=False, tag=None):
        W = joint if isinstance(joint, np.ndarray) and joint.ndim == 2 else np.tile(b.w(joint), (len(P), 1))
        P, N = L.back(np.asarray(P, float), np.asarray(N, float), W)
        add(P, F, uv, N, isl, W, soft, tag)
    b.add = back
    try:
        yield
    finally:
        del b.add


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


def drawn(b, pl, k, W, seed):
    """A lost piece: one of her spots in light, a broken ring of brush strokes round nothing, as the book remembers it."""
    if b.lod > 2:
        return
    P = pl.C[k][0]
    m, g = cells.middle(P), np.random.default_rng(seed)
    r = min(.42 * math.sqrt(cells.area(P)), .085)
    n = int(g.integers(4, 6))
    a0, long = g.uniform(0, 6.28), g.uniform(1.0, 1.3)
    out = pl.n(m)
    for i in range(n):
        a, half, R = a0 + i * 2 * math.pi / n + g.normal(0, .10), math.pi / n * g.uniform(.50, .82), r * g.uniform(.90, 1.08)
        t = np.linspace(-1, 1, b.R(9, 2) + 1)
        th, w = a + half * t, .0050 * g.uniform(.75, 1.25) * (1 - np.abs(t) ** 2.4) ** .7 + .0006
        Q = np.stack([np.stack([m[0] + np.cos(th) * (R * (1 + .06 * np.sin(3 * th)) + x * w), m[1] + long * np.sin(th) * (R * (1 + .06 * np.sin(3 * th)) + x * w)], -1) for x in ((-1, 0, 1) if b.lod < 2 else (-1, 1))], 1)
        b.grid(pl.at(Q, np.broadcast_to([.006, .0086, .006] if b.lod < 2 else [.006, .006], Q.shape[:2])), "spot", W, np.full((*Q.shape[:2], 2), .5), out, tag="drawn")
    if b.lod == 0:                                                                          # the few dark hairs in its middle
        for _ in range(3):
            q, d = m + g.normal(0, .22, 2) * r, unit(g.normal(0, 1, 2) * [.4, 1])
            t = np.linspace(-1, 1, 4)[:, None]
            Q = np.stack([q + d * t * .010 + np.array([-d[1], d[0]]) * x * .0018 * (1 - t ** 2) for x in (-1, 1)], 1)
            b.grid(pl.at(Q, .006), "spot", W, np.full((*Q.shape[:2], 2), .5), out, tag="drawn")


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


def broken(b, L, pl, weigh, size=.060, seed=0, thick=.014, rails=True, strands=True):
    """A whole plate, broken. weigh(k, h, a) -> the joints piece k hangs on."""
    W, b.part = {}, " " + pl.name
    for k in range(len(pl.C)):
        w, b.part = b.w(weigh(k, *pl.spot(k))), f" {pl.name}.{k}"
        if k in pl.lost:
            drawn(b, pl, k, w, seed + k)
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


# ------------------------------------------------------------------------------------------------ the plates on her
LEAF = curve([0, .10, .30, .55, .78, .93, 1], [.34, .62, .94, 1., .74, .30, .05])


def leaf(U, V, top, end, half, R):
    """A leaf from `top` to `end` (h, a), `half` as wide as that in metres; R: how thick she is there. -> h, a"""
    k = math.degrees(1 / R)
    d = np.array([end[0] - top[0], (end[1] - top[1]) / k])
    q = np.array([-d[1], d[0]]) / np.linalg.norm(d)
    x = (2 * U - 1) * half * LEAF(V)
    return top[0] + d[0] * V + q[0] * x, top[1] + (d[1] * V + q[1] * x) * k


def plates(b, B, L, skin):
    r = np.random.default_rng(6)
    fur = lambda S, h, a: np.minimum(S.fur(h, a), .030)
    half = curve([-1.33, -1.20, -1.02, -.78, -.52, -.30], [7, 14, 22, 32, 37, 32])

    def back(U, V):
        h, x = lerp(-.305, -1.325, V), 2 * U - 1
        a = x * half(h)
        return h, a, fur(L.trunk, h, a) + .038 + .012 * np.abs(x) ** 3
    # each piece hangs where it lies: her back is shortest when she stretches and the plate is whole there, so in every other pose it opens by itself.
    # Those over her croup hang a little further ahead, each by its own share: when the croup drops away under them they stay in the air
    float_ = r.uniform(.04, .30, 64)
    broken(b, L, Plate("back", L.trunk, back, Y), lambda k, h, a: skin.w(B.trunk.at(h + max(0, -.72 - h) * float_[k], a)), .066, 0)

    def nape(U, V):
        h, x = lerp(.640, .215, V), 2 * U - 1
        a = x * lerp(8, 25, V ** .8)                                                         # it grows from a point behind her ears
        return h, a, np.minimum(fur(L.neck, h, a), .014) + lerp(.032, .026, ss(.10, .60, V))
    broken(b, L, Plate("nape", L.neck, nape, Y), lambda k, h, a: skin.w(B.neck.at(h, a)), .046, 6, .010)
    for s, n in ((1, "L"), (-1, "R")):
        def blade(U, V):                                                                     # a leaf along her shoulder blade, its point where the shoulder is
            h, a = leaf(U, V, (.715, 50), (1.000, 90), .140, .42)
            return h, s * a, fur(L.trunk, h, s * a) + .036
        broken(b, L, Plate("blade" + n, L.trunk, blade, X * s + Y * .7), lambda k, h, a: (lambda q: q * b.w(f"shoulder_{n}") + (1 - q) * skin.w(B.trunk.at(np.clip(h, .55, 1.0), a)))(np.clip(.55 + 1.6 * (h - .81), .22, .88)), .050, 5 + s)

        def haunch(U, V):                                                                    # and one that runs down her thigh
            h, a = leaf(U, V, (-1.050, 58), (-.800, 105), .115, .40)
            return h, s * a, fur(L.trunk, h, s * a) + .052
        broken(b, L, Plate("haunch" + n, L.trunk, haunch, X * s + Y * .3), lambda k, h, a: skin.w(B.trunk.at(h, a)), .050, 9 + s)


BROW = curve([.03, .11, .20, .280, .350, .405, .445, .475, .510, .560], [10, 15, 22, 32, 47, 60, 58, 40, 17, 4])   # half as wide as this, degrees


def mask(b, B, skin):
    """Close and small, two centimetres off her brow: from the nape between the ears, out along the brows to the temples, a point between the eyes. Eyes, ears, nose and whiskers stay free. It is on one joint, so it never closes: a finger of light."""
    def brow(U, V):
        x, h = 2 * U - 1, .035 + .525 * V
        return h - .035 * np.abs(x) ** 2 * ss(.28, .40, h) * ss(.53, .46, h), x * BROW(h), .017 + .008 * np.exp(-(x / .12) ** 2)
    pl = Plate("brow", B.head, brow, Y)
    broken(b, None, pl, lambda k, h, a: "head", .036, 3, .007, strands=False)


# ------------------------------------------------------------------------------------------------ broken rings
def ring(b, c, ax, up, r0, r1, tiles, weigh, isl, thick=.012, kites=True, seg=7, tag="ring", loose={}):
    """Of the twelve tiles only these are left (0 is above, they go round to her left); between them, outside, cut stones point away. loose: tiles that have drifted off: how far out, ahead, and round (degrees)."""
    ax = unit(ax)
    up = unit(up - ax * (up @ ax))
    side = np.cross(up, ax)
    if side @ X < 0:
        side = -side
    for k in tiles:
        dr, dx, dw = loose.get(k, (0, 0, 0))
        go = lambda w, r, x=0.: c + (np.cos(w + math.radians(dw))[..., None] * up + np.sin(w + math.radians(dw))[..., None] * side) * (np.asarray(r, float) + dr)[..., None] + ax * (x + dx)
        W, m, g = b.w(weigh(k)), b.R(seg, 1) + 1, math.radians(1.7)
        w = np.linspace((k - .5) * math.pi / 6 + g, (k + .5) * math.pi / 6 - g, m)
        u, R0, R1, mid = np.linspace(0, 1, m), np.full(m, r0), np.full(m, r1), go(np.full(m, k * math.pi / 6), np.full(m, (r0 + r1) / 2))
        for x in (1, -1):
            b.grid(np.stack([go(w, R0, x * thick / 2), go(w, R1, x * thick / 2)], 1), isl, W, np.stack([np.stack([u if x < 0 else 1 - u, 0 * u + v], -1) for v in (1, 0)], 1), ax * x, tag=tag)
        if b.lod < 3:
            l = (r0 + r1) / 2 * (w[-1] - w[0]) / WHOLE
            for R, o in ((R0, -1), (R1, 1)):
                Q = np.stack([go(w, R + o * .0015, x * thick / 2) for x in (-1.15, 1.15)], 1)
                b.grid(Q, "edge", W, np.stack([np.stack([u * l + k * .13, 0 * u + v], -1) for v in (.2, .8)], 1), (go(w, R + o) - go(w, R)).mean(0), tag=tag)
            for e, o in ((0, -1), (-1, 1)):
                Q = np.array([[go(w[e], r, x * thick / 2) for x in (-1, 1)] for r in (r0, r1)])
                b.grid(Q, "break", W, np.array([[(k * .11, .1), (k * .11, .7)], [(k * .11 + .03, .1), (k * .11 + .03, .7)]]), (go(w[e] + o * .1, r0) - go(w[e], r0)), tag=tag)
        if kites:
            for y in (-.5, .5):
                if (y > 0 or k - 1 not in tiles) and (kites is True or (k + (y > 0)) % 2 == 0):
                    a = np.array((k + y) * math.pi / 6)
                    o = go(a, 1.) - go(a, 0.)
                    kite(b, go(a, r1 + .010), unit(np.cross(ax, o)), o, (r1 - r0) * .62, (r1 - r0) * 1.30, .013, W)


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


def rings(b, B, L, skin):
    """A broken ring round her shoulders: two crescents, open above where the rider's arms are and below where she breathes; and three round her tail, with only their upper tiles left, so that nothing drags."""
    r = np.random.default_rng(11)
    h = .22
    c, up, ax = L.neck.mid(np.array(h)), L.neck.way(np.array(h), np.array(0.)), L.neck.mid(np.array(h + .05)) - L.neck.mid(np.array(h - .05))
    hang = {k: skin.w(B.neck.at(h + r.uniform(-.09, .16) * .3, k * 30), 40, .10) for k in range(12)}      # each on its own patch of skin; wide enough that the ruff and the shoulder plates pass under it (work/ringfit.py)
    b.part = " neck"
    with longest(b, L):
        ring(b, c - up * .085, ax - up * .06, up, .545, .597, (2, 3, 4, 8, 9, 10), lambda k: hang[k], "tile_neck", .013, loose={8: (.045, .05, 7)})
    for i, (h, r0, tiles) in enumerate(((.34, .152, (-3, -2, -1, 0, 1, 2, 3)), (.74, .156, (-3, -2, -1, 1, 2)), (1.14, .166, (-1, 0, 1, 2)))):
        c, up, ax = B.tail.mid(np.array(h)), B.tail.way(np.array(h), np.array(0.)), B.tail.mid(np.array(h + .05)) - B.tail.mid(np.array(h - .05))
        hang = {k: skin.w(B.tail.at(h + r.uniform(-.05, .09), 0)) for k in tiles}
        b.part = f" tail{i}"
        ring(b, c, unit(ax) + up * (.10, -.06, .08)[i], up, r0, r0 + .046, tiles, lambda k: hang[k], "tile_tail", .010, kites="few", seg=3)
    b.part = ""


def ferrule(b, B, skin):
    """Her tail is the book's brush: dipped in the arch-mage's ink, and just before the black tip sits a brush's silver ferrule, five of its eight staves left."""
    h0, h1 = 2.27, 2.38
    for k in (-2, -1, 0, 1, 2):
        w = np.degrees(np.linspace((k - .5) * math.pi / 4 + .035, (k + .5) * math.pi / 4 - .035, b.R(5, 1) + 1))
        W = skin.w(B.tail.at(2.32 + .02 * k, 0))
        P = np.stack([B.tail.mid(np.full(len(w), h)) + B.tail.way(np.full(len(w), h), w) * R for h, R in ((h0, .180), (h1, .186))], 1)
        n = np.stack([B.tail.way(np.full(len(w), h), w) for h in (h0, h1)], 1)
        u = np.linspace(0, 1, len(w))
        uv = np.stack([np.stack([u, 0 * u + v], -1) for v in (1, 0)], 1)
        b.grid(P, "ferrule", W, uv, n.reshape(-1, 3).mean(0), tag="ferrule")
        if b.lod < 2:
            b.grid(P - n * .008, "inside", W, uv, -n.reshape(-1, 3).mean(0), tag="ferrule")
            for e in (0, -1):
                b.grid(np.stack([P[e], P[e] - n[e] * .008], 1), "break", W, np.array([[(.1, .1), (.1, .6)], [(.17, .1), (.17, .6)]]), (P[e] - P[len(w) // 2]).mean(0), tag="ferrule")
            for y, o in ((0, -1), (1, 1)):
                b.limb(P[:, y] - n[:, y] * .004, lambda t: 0 * t + .0070, "trim", W, 5, up=n[len(w) // 2, y], uv=lambda t, v: np.stack([t * .14 / WHOLE, v], -1), tag="ferrule")


# ------------------------------------------------------------------------------------------------ the book
def book(b, B, skin):
    """The open book over her loin, tilted to the sky and to whoever follows; a leaf is just turning. Three pages have come loose and hang in the air over her croup."""
    O = B.trunk.at(np.array(-.58), np.array(0.)) + Y * .165
    W = skin.w(B.trunk.at(np.array(-.44), np.array(0.)))
    n = unit(Y * 1.0 - Z * .85 + X * .10)
    a = unit(Z - n * (Z @ n) + X * .06)
    a = unit(a - n * (a @ n))
    r = unit(np.cross(a, n))
    r = r if r @ X < 0 else -r                                                               # the right page is on the right hand of whoever reads from behind
    (w, h), m = PAGE, b.R(8, 2) + 1
    s = np.linspace(0, 1, m)
    curl = lambda t: .030 * np.sin(np.pi * np.clip(t * .93 + .03, 0, 1)) ** .55 * (1 - .55 * t) + .006
    E = np.array([.5, -.5]) * h                                                            # head and foot of the page
    for x, isl in ((1, "page_r"), (-1, "page_l")):
        C = O + r * x * (w * s)[:, None] + n * curl(s)[:, None]
        u = s if x > 0 else 1 - s
        b.grid(C[:, None] + a * E[None, :, None], isl, W, np.stack([np.stack([u, 0 * u + v], -1) for v in (0, 1)], 1), n, tag="book")
        if b.lod < 2:                                                                       # the cut sides of the pages
            low = O + r * x * (w * s)[:, None] - n * .004
            for e in E:
                b.grid(np.stack([C + a * e, low + a * e], 1), "pages", W, np.stack([np.stack([s * w / WHOLE, 0 * s + v], -1) for v in (0, 1)], 1), a * np.sign(e), tag="book")
            b.grid(np.array([[C[-1] + a * e, low[-1] + a * e] for e in E]), "pages", W, np.array([[(0, 0), (0, 1)], [(h / WHOLE, 0), (h / WHOLE, 1)]]), r * x, tag="book")
        K = np.array([[O + r * x * q + a * e - n * .005 for e in (h / 2 + .012, -h / 2 - .012)] for q in (.003, w + .012)])
        for z, o in ((0, 1), (-.009, -1)) if b.lod < 3 else ((-.004, -1),):
            b.grid(K + n * z, "cover", W, np.array([[(0, 0), (0, 1)], [(1, 0), (1, 1)]]), n * o, tag="book")
        if b.lod < 2:
            Q = np.array([K[0, 0], K[1, 0], K[1, 1], K[0, 1]]) - n * .0045
            for i in range(3):
                b.limb(Q[[i, i + 1]], lambda t: 0 * t + .0060, "trim", W, 5, up=n, uv=lambda t, v: np.stack([t * .2 / WHOLE, v], -1), tag="book")
            for y in (0, 1):                                                                 # silver corners
                c, p, q = K[1, y] - n * .0045, r * x * .034, a * (1 if y else -1) * .034
                for z in (.0075, -.0075):
                    b.add(np.array([c + r * x * .004 - q * .1, c + p * -1, c + q]) + n * z, [[0, 1, 2]], np.array([(0, 0), (1, 0), (0, 1.)]), np.tile(n * np.sign(z), (3, 1)), "corner", np.tile(W, (3, 1)), False, "book")
    if b.lod < 3:
        b.limb(O + a * np.linspace(-h / 2 - .012, h / 2 + .012, 3)[:, None] - n * .010, lambda t: 0 * t + .014, "trim", W, 6, up=n, uv=lambda t, v: np.stack([t * h / WHOLE, v], -1), tag="book")
        t = np.linspace(0, 1, b.R(9, 3) + 1)                                                  # the leaf that is just turning stands almost upright
        g = np.radians(62 + 44 * t ** 1.2)
        C = O + np.cumsum(np.vstack([[0 * r + n * .036], (r * np.cos(g)[1:, None] + n * np.sin(g)[1:, None]) * w * .96 / (len(t) - 1)]), 0)
        for z, isl in ((1, "page_r"), (-1, "page_r")):
            u = t if z < 0 else 1 - t
            k = unit(np.cross(np.gradient(C, axis=0), a))
            k = k * np.sign((k @ r).sum()) * z
            b.grid(C[:, None] + a * E[None, :, None] * .985 + k[:, None] * .001, isl, W, np.stack([np.stack([1 - u, 0 * u + v], -1) for v in (0, 1)], 1), k.mean(0), tag="book")
    for i, (h_, a_, d, turn, tip, j) in enumerate(((-.78, -24, .155, 25, .5, -.60), (-.98, 13, .195, -40, -.35, -.72), (-1.22, -8, .235, 80, .3, -1.0))):
        c, k, t, q = B.trunk.on(h_, a_)
        k = unit(k + t * tip + q * .3)
        e1 = unit(t * math.cos(math.radians(turn)) + q * math.sin(math.radians(turn)))
        e1 = unit(e1 - k * (e1 @ k))
        sheet(b, c + Y * d, k, e1, np.cross(k, e1), f"sheet{i % 2}", skin.w(B.trunk.at(np.array(j), np.array(0.))), i)


def sheet(b, c, n, a, r, isl, W, seed, w=.105, h=.145):
    """A loose page, torn where it was bound."""
    m = b.R(6, 1) + 1
    u, v = np.meshgrid(np.linspace(0, 1, m), np.linspace(0, 1, b.R(5, 1) + 1), indexing="ij")
    g = np.random.default_rng(seed)
    torn = np.zeros_like(u)
    torn[0] = g.uniform(.0, .10, u.shape[1]) if b.lod < 2 else 0
    U = u + torn
    P = c + r * ((U - .5) * w)[..., None] - a * ((v - .5) * h)[..., None] + n * (.030 * np.sin(2.6 * U + 1.5 * v + seed) + .012 * np.sin(5 * v + 2 * seed))[..., None]
    b.grid(P, isl, W, np.stack([U, v], -1), n, tag="sheet")
    b.grid(P - n * .0012, isl, W, np.stack([U, v], -1), -n, tag="sheet")


TOPS = []                                                                                 # the faces of the splinters at rest: a point every centimetre and which way is up there


def faces(b):
    out = []
    for P, F, uv, N, isl, W, tag in b.got["armour"]:
        if tag.startswith("splinter") and isl not in ("break", "edge", "inside"):
            A, B_, C = (P[F[:, k]] for k in range(3))
            n = max(2, int(max(np.linalg.norm(A - B_, axis=1).max(), np.linalg.norm(A - C, axis=1).max()) / .010))
            u, v = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, n + 1))
            u, v = u[u + v <= 1.0001], v[u + v <= 1.0001]
            Q = A[:, None] + (B_ - A)[:, None] * u[:, None] + (C - A)[:, None] * v[:, None]
            out.append(np.concatenate([Q, np.broadcast_to(unit(np.cross(B_ - A, C - A))[:, None], Q.shape)], 2).reshape(-1, 6))
    Q = np.vstack(out)
    return Q[np.unique(np.round(Q[:, :3] / .007).astype(int), axis=0, return_index=True)[1]]


def trims(name, a, F):
    """Hair that would come through a plate ends under it; what lies in the open keeps its tips. Every strip's corners run from its root to its tip, two and two."""
    if not name.startswith("fur_"):
        return F
    P, Q = a["POSITION"].astype(float), TOPS[0]
    pokes = np.zeros(len(P), bool)
    k = np.flatnonzero(((P > Q[:, :3].min(0) - .06) & (P < Q[:, :3].max(0) + .06)).all(1))
    cell = lambda X: (np.floor(X / .10).astype(int) + 500) @ [1, 1000, 1000000]
    home = {}
    for i, c in enumerate(cell(Q[:, :3])):
        home.setdefault(int(c), []).append(i)
    where, near = cell(P[k]), [x + 1000 * y + 1000000 * z for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1)]
    for c in np.unique(where):
        q = [i for d in near for i in home.get(int(c + d), ())]
        if q:
            i = k[where == c]
            v = P[i][:, None] - Q[q][None, :, :3]
            up = (v * Q[q][None, :, 3:]).sum(2)
            pokes[i] = ((up > -.010) & (up < .085) & ((v ** 2).sum(2) - up ** 2 < .009 ** 2)).any(1)
    lo, hi = F.min(1), F.max(1)
    joined = np.zeros(len(P) + 1, int)
    np.add.at(joined, lo, 1), np.add.at(joined, hi, -1)
    strip = np.r_[0, np.cumsum(np.cumsum(joined)[:-2] == 0)]                                # a corner no triangle reaches past is the last of its strip
    first = np.full(strip[-1] + 1, len(P))
    np.minimum.at(first, strip[pokes], np.flatnonzero(pokes))
    keep = hi < first[strip[lo]]
    print("hair under the plates:", name, int((~keep).sum()), "triangles of", len(F), "from", int((first < len(P)).sum()), "strips", flush=True)
    return F[keep]


def build(b, B, skin):
    L = Long(skin)
    with longest(b, L):
        plates(b, B, L, skin)
    mask(b, B, skin)
    TOPS[:] = [faces(b)]
    rings(b, B, L, skin), ferrule(b, B, skin), book(b, B, skin)
