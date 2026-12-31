# SPDX-License-Identifier: MIT
"""The salamander's coats, worked out in numbers for every pixel of its two pictures: where on the animal the pixel lies says what is there.

  python3 art/salamander/paint.py <work of kit/model/build.py> <out> [--coat ember] [--size 1.0]

  out: <group>_albedo.png, _normal.png (green up), _orm.png, _glow.png for `head` and `hide`, as wide as model.py's GROUPS times --size (ship.py makes them smaller).

A moist amphibian: the back near black with a violet tinge, fine wet grains; the belly and the lower jaw tan; amber spots in two uneven rows from behind the eyes to the tip of the tail; low on its sides the
skin is torn open in places and glows. The glow picture holds the cracks and, weaker, the spots: the game drives it from almost dark to white-hot."""
import argparse
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.interpolate import make_interp_spline
from scipy.ndimage import distance_transform_edt, map_coordinates
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE)]
import coats  # noqa: E402
import model  # noqa: E402
import shape  # noqa: E402

T0 = time.time()
say = lambda *x: print(f"{time.time() - T0:5.1f} s", *x, flush=True)


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def linear(c):
    c = np.asarray(c, "f4") / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype("f4")


def mix(a, b, k):
    return a + (b - a) * np.asarray(k, "f4")[..., None]


# ------------------------------------------------------------------------------------------------ noise
RNG = np.random.default_rng(7)
LATTICE = RNG.random((8, 48, 48, 48)).astype("f4") * 2 - 1


def noise(P, scale, i=0, way=(1, 1, 1)):
    """Soft, about -1..1; scale: bumps a metre."""
    X = (P * np.asarray(way, "f4") * scale + 17.3 * (i + 1)).T
    f = np.floor(X)
    t = X - f
    X = f + t * t * (3 - 2 * t)
    return map_coordinates(LATTICE[i % 8], X, order=1, mode="grid-wrap") * 1.55


def cloud(P, scale, i=0, octaves=4, way=(1, 1, 1)):
    return sum(noise(P, scale * 2.03 ** k, i + k, way) * .5 ** k for k in range(octaves)) / 1.55


class Cells:
    """Points strewn round the skin, `size` apart: for any place the nearest two."""

    def __init__(self, skin, size, seed, way=(1, 1, 1), loose=.85):
        self.way = np.asarray(way, "f4")
        Q = skin * self.way
        g = np.unique(np.floor(Q / size).astype(np.int32), axis=0)
        g = np.unique((g[:, None] + np.stack(np.meshgrid(*[(-1, 0, 1)] * 3), -1).reshape(-1, 3)).reshape(-1, 3), axis=0)
        r = np.random.default_rng(seed)
        self.C = ((g + .5 + (r.random(g.shape) - .5) * loose) * size).astype("f4")
        self.of = r.random(len(self.C)).astype("f4")
        self.tree = cKDTree(self.C)

    @classmethod
    def kept(cls, name, way):
        """The big plates' middles, kept in plates.npz: a finer net of the skin must not lay other cracks."""
        me, q = cls.__new__(cls), np.load(HERE / "plates.npz")
        me.way, me.C, me.of = np.asarray(way, "f4"), q[name + ".C"], q[name + ".of"]
        me.tree = cKDTree(me.C)
        return me

    def __call__(self, P):
        """-> how far the middle of its cell is, how far the cell's edge, a number of the cell's own"""
        d, i = self.tree.query(P * self.way, k=2, workers=8)
        far = np.linalg.norm(self.C[i[:, 0]] - self.C[i[:, 1]], axis=1)
        return d[:, 0].astype("f4"), ((d[:, 1] ** 2 - d[:, 0] ** 2) / (2 * np.maximum(far, 1e-6))).astype("f4"), self.of[i[:, 0]]


# ------------------------------------------------------------------------------------------------ the picture
class Picture:
    """What lies where: for every pixel of a group the place on the animal, how the skin faces, which way the picture runs there."""

    def __init__(self, low, group, n):
        self.n = n
        parts = {"head": ("head", "eye", "lid", "rim"), "hide": ("skin",)}[group]
        far = np.zeros((n, n), "i4") - 1
        bary = np.zeros((n, n, 3), "f4")
        P, N, F, U, A, kind, off = [], [], [], [], [], [], 0
        for k, name in enumerate(parts):
            X = low[name + ".P"].astype("f4")
            F.append(low[name + ".F"] + off), P.append(X), N.append(low[name + ".N"].astype("f4")), U.append(low[name + ".uv"]), kind.append(np.full(len(low[name + ".F"]), k))
            off += len(X)
        P, N, F, U, kind = np.concatenate(P), np.concatenate(N), np.concatenate(F), np.concatenate(U).astype(float) * n - .5, np.concatenate(kind)
        for f, u in enumerate(U):
            lo, hi = np.maximum(np.floor(u.min(0)).astype(int), 0), np.minimum(np.ceil(u.max(0)).astype(int) + 1, n)
            det = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
            if abs(det) < 1e-9 or (hi <= lo).any():
                continue
            x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
            b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (y - u[0, 1])) / det
            c = ((u[1, 0] - u[0, 0]) * (y - u[0, 1]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / det
            m = (b >= -.02) & (c >= -.02) & (b + c <= 1.02)
            far[y[m], x[m]] = f
            bary[y[m], x[m]] = np.stack([1 - b - c, b, c], -1)[m]
        self.at = far >= 0
        f, w = far[self.at], bary[self.at]
        self.P = np.einsum("nk,nka->na", w, P[F[f]]).astype("f4")
        v = np.einsum("nk,nka->na", w, N[F[f]])
        self.N = (v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-9)).astype("f4")
        self.kind = kind[f]
        # metres each pixel to the right and up goes on the animal
        E, D = np.stack([P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]], 2), np.stack([U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]], 2)
        det = D[:, 0, 0] * D[:, 1, 1] - D[:, 0, 1] * D[:, 1, 0]
        det = np.where(np.abs(det) < 1e-9, 1e-9, det)
        inv = np.stack([np.stack([D[:, 1, 1], -D[:, 0, 1]], 1), np.stack([-D[:, 1, 0], D[:, 0, 0]], 1)], 1) / det[:, None, None]
        J = np.einsum("nab,nbc->nac", E, inv)
        self.right, self.up = J[f, :, 0].astype("f4"), J[f, :, 1].astype("f4")

    def whole(self, x, fill=0.):
        """Back on the picture; what lies beside every leaf takes the nearest place on one."""
        x = np.asarray(x, "f4")
        out = np.full((self.n, self.n) + x.shape[1:], fill, "f4")
        out[self.at] = x
        if not hasattr(self, "near"):
            self.near = distance_transform_edt(~self.at, return_distances=False, return_indices=True)
        return out[self.near[0], self.near[1]]

    def leans(self, h):
        """How the surface turns by a relief h (metres): the x and y a normal map wants."""
        H = self.whole(h)
        gu, gv = np.zeros_like(H), np.zeros_like(H)
        gu[:, 1:-1], gv[1:-1] = (H[:, 2:] - H[:, :-2]) / 2, (H[2:] - H[:-2]) / 2
        gu, gv = gu[self.at], gv[self.at]
        E, F, G = (self.right ** 2).sum(1), (self.right * self.up).sum(1), (self.up ** 2).sum(1)
        det = np.maximum(E * G - F * F, 1e-16)
        a, b = (gu * G - gv * F) / det, (gv * E - gu * F) / det
        g = self.right * a[:, None] + self.up * b[:, None]
        T = self.right - self.N * (self.right * self.N).sum(1, keepdims=True)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        B = np.cross(self.N, T)
        B *= np.sign((B * self.up).sum(1, keepdims=True))
        return -np.stack([(g * T).sum(1), (g * B).sum(1)], 1)


def around(P):
    """Degrees up from straight out, on a trunk as round as its hull: 90 the back's middle, -90 the belly's."""
    H = model.HULL
    y, w, u, d = (np.interp(-P[:, 2], -H[:, 0], H[:, k]) for k in range(1, 5))
    h = P[:, 1] - y
    return np.degrees(np.arctan2(h / np.where(h > 0, u, d), np.abs(P[:, 0]) / w)).astype("f4")


def on_hull(z, a, side):
    """The place on the hull at z, a degrees up."""
    H = np.vstack([[(1.90, .790, .455, .245, .20), (1.68, .790, .472, .260, .25)], model.HULL])
    y, w, u, d = (np.interp(-z, -H[:, 0], H[:, k]) for k in range(1, 5))
    s = np.sin(np.radians(a))
    return np.array([side * w * np.cos(np.radians(a)), y + (u if s > 0 else d) * s, z], "f4")


# ------------------------------------------------------------------------------------------------ what lies on the skin
def spots(P, coat):
    """How far inside a spot a place is, metres (negative: outside)."""
    r, C, R = np.random.default_rng(coat.SEED), [], []
    for side in (1, -1):
        for z, a, size in coat.spots(r, side):
            c, big = on_hull(z, a, side), abs(size)                                                     # below 0: the dice roll for it, but it isn't there
            for k in range(1 + r.integers(2, 5)):
                off = r.normal(0, .74, 3) * big * (k > 0) * [.7, .45, 1.25]
                R.append(size * (1 if k == 0 else r.uniform(.45, .8))), C.append(c + off if size > 0 else c + 99)
    C, R = np.array(C, "f4"), np.array(R, "f4")
    warp = np.stack([noise(P, 13., i) * .017 + noise(P, 42., i + 3) * .0065 for i in range(3)], 1)
    d, i = cKDTree(C).query(P + warp, k=5, workers=8)
    return (R[i] - d).max(1).astype("f4")


def embers(P, a, coat):
    """Low on each side the skin glows between dark plates: broad strokes of changing width where strewn cells meet, few of them open. -> how far inside the glow a place is (1 the middle of a stroke, 0 its edge,
    below 0 the plate), half the stroke's width there (metres), how much of the torn band there is (0 to 1), and how warm the skin is below it (0 to 1)"""
    H = np.asarray(coat.NET, "f4")
    mid, high, much = (np.interp(-P[:, 2], -H[:, 0], H[:, k]) for k in (1, 2, 3))
    q = (a - mid + 7 * noise(P, 3.1, 3) + 4 * noise(P, 8., 4)) / high
    M = (much * np.exp(-q ** 2)).astype("f4")
    warp = np.stack([noise(P, 4.2, i) * .040 + cloud(P, 10., i + 1, 3) * .024 for i in range(3)], 1).astype("f4")
    _, e1, _ = Cells.kept(coat.NAME + ".0", (1, .62, 1.10))(P + warp)                                    # made once with Cells(skin, coat.PLATES[0], coat.SEED + 5) and [1], + 6
    _, e2, _ = Cells.kept(coat.NAME + ".1", (1, .66, 1.05))(P + warp * .8)
    n1, n2 = noise(P, 4.4, 5) + .45 * noise(P, 11., 7), noise(P, 5.2, 6) + .45 * noise(P, 13., 1)
    low = 1 + 1.1 * ramp(-q, .05, 1.05)                                                                   # towards the belly the plates stand further apart
    w1 = .0170 * ramp(M, .16, .70) * (.30 + .85 * ramp(n1, -.80, .85)) * low                           # wide here, narrow there, but one net
    w2 = .0110 * ramp(M, .25, .80) * ramp(n2, -.05, .90) * low * coat.FINE
    ends = 1 - coat.TAPER * ramp(np.abs(q), .45, 1.35)                                                 # away from the net's middle the branches grow thin
    w1, w2 = [np.where(w < .0036, 0, w) for w in (w1 * ends, w2 * ends)]                                             # no hair-fine ends: a stroke ends blunt
    rag = 1 + .30 * noise(P, 46., 2) + .18 * noise(P, 110., 3)                                         # its edge is ragged
    in1, in2 = 1 - e1 * rag / np.maximum(w1, 1e-4), 1 - e2 * rag / np.maximum(w2, 1e-4)
    k = in1 > in2
    warm = much * np.exp(-((q + .95) / .62) ** 2)
    return np.clip(np.where(k, in1, in2), -9, 1).astype("f4"), np.where(k, w1, w2).astype("f4"), M, warm.astype("f4"), q.astype("f4")


def scars(P, N, coat):
    """Old cuts, long healed: how far a place is from the nearest one's middle line, in half widths, and how much of it is left there, 0 to 1. Each is thickest in its middle, runs out to nothing and leaves off here and
    there."""
    d, left = np.full(len(P), 9., "f4"), np.zeros(len(P), "f4")
    crooked = np.stack([noise(P, 24., k) for k in range(3)], 1) * .0045
    rag = 1 + .30 * noise(P, 75., 5) + .20 * noise(P, 160., 6)
    for n, (side, wide, line, gaps) in enumerate(coat.SCARS):
        u, r = np.linspace(0, 1, 80), np.random.default_rng(100 * coat.SEED + n)
        Q = make_interp_spline(np.linspace(0, 1, len(line)), np.array([on_hull(z, a, side) for z, a in line]), 2)(u).astype("f4")
        whole = np.sin(np.pi * u) ** .75
        for at, half in gaps:
            whole = whole * (1 - np.exp(-((u - at) / half) ** 4))
        W = wide * (.22 + .78 * whole) * (1 + .32 * np.interp(u, np.linspace(0, 1, 9), r.uniform(-1, 1, 9)))
        d_, i = cKDTree(Q).query(P + crooked, workers=8)
        near_ = np.flatnonzero(d_ < .20)                                                                 # the line runs on the plain body: hips and folds stand above it, so only the way along the skin counts
        off = (P + crooked)[near_, None] - Q[None]
        off = off - (off * N[near_, None]).sum(2, keepdims=True) * N[near_, None]
        off = np.linalg.norm(off, axis=2)
        d_[near_], i[near_] = off.min(1), off.argmin(1)
        d_ = d_ / W[i] * rag
        k = d_ < d
        d, left = np.where(k, d_, d), np.where(k, ramp(whole[i], .10, .55), left)
    return d.astype("f4"), left.astype("f4")


def eye(P, coat):
    """The golden ball: -> colour, relief 0, roughness, glow"""
    o, y, z = shape.eye_frame()
    s = np.where(P[:, 0] > 0, 1, -1)
    q = (P * np.stack([s, 1 + 0 * s, 1 + 0 * s], 1) - shape.EYE) / shape.BALL
    look = coat.LOOK[0] * o + coat.LOOK[1] * y + coat.LOOK[2] * z
    look /= np.linalg.norm(look)
    up = np.array([0, 1.0, 0]) - look * look[1]
    up /= np.linalg.norm(up)
    out = np.cross(up, look)
    a, b, c = q @ look, q @ up, q @ out
    r = np.degrees(np.arccos(np.clip(a / np.maximum(np.linalg.norm(q, axis=1), 1e-9), -1, 1)))
    w = np.arctan2(b, c)
    ray = np.stack([np.cos(w) * 3, np.sin(w) * 3, r / 60], 1).astype("f4")
    fibre = .5 + .5 * np.clip(cloud(ray, 5.5, 2, 4, (1, 1, .35)), -1, 1)
    slit = np.degrees(np.hypot(c / .155, b / .60))                                                    # an upright lens
    iris = mix(mix(coat.EYE[0][None], coat.EYE[1][None], ramp(r, 14, 40)), coat.EYE[2][None], ramp(r, 38, 56) * .85)
    iris = iris * (.55 + .85 * fibre[:, None]) * (.80 + .35 * ramp(b, -.6, .7))[:, None]
    iris = mix(iris, coat.EYE[0][None] * 1.15, .6 * np.exp(-((slit - 68) / 8) ** 2))
    iris = iris * (1 - .62 * ramp(b + .10 * c * c, .22, .60))[:, None]                                 # the upper lid's shade lies on it
    col = mix(iris, np.array([[.004, .003, .003]]), 1 - ramp(slit, 53, 60))
    col = mix(col, linear((26, 18, 16))[None], ramp(r, 58, 66))
    return col, np.full(len(P), .06, "f4"), iris * (ramp(slit, 55, 66) * (1 - ramp(r, 50, 60)))[:, None] * .35


def skinned(p, low, coat, bend, wide, attr):
    """Everything but the eyes: -> albedo, relief, roughness, glow, occlusion's share"""
    P, N = p.P, p.N
    skin = np.concatenate([low[k + ".P"] for k in ("skin", "head", "lid")]).astype("f4")
    leg, foot, pad = attr
    head = p.kind if p.kind.any() else np.zeros(len(P), int)
    a = around(P)
    z, y = P[:, 2], P[:, 1]
    big, mid, small = cloud(P, 2.6, 0, 4), cloud(P, 9., 2, 4), cloud(P, 38., 4, 3)
    lid, rim = head == 2, head == 3

    # how much of the back's or the belly's colour: 1 the back, -1 the belly
    trunk = np.sin(np.radians(a + 9)) + .14
    lips = (y - model.lips(z)).astype("f4")
    face = ramp(z, 1.22, 1.62)
    jaw = np.clip((lips + .010) / np.where(lips > -.010, .03, .050), -1, 1) * .9 - .12 * ramp(-lips, 0, .06)
    back = np.where(z > 1.70, jaw, trunk * (1 - face) + face * np.clip((lips + .06 * (1 - face)) / .12, -1, 1))
    legs = .30 + .60 * N[:, 1] + .42 * N[:, 0] * np.sign(P[:, 0]) - .15 * ramp(y, .30, .10)
    back = back * (1 - leg) + legs * leg
    back = np.where(lid | rim, .9, back)
    streak = noise(P + np.stack([noise(P, 6., 3) * .02] * 3, 1), 15., 5, (1, .22, 1)) * (1 - leg) * (1 - face)
    c = coat
    into, w, M, warm, q = embers(P, a, c)
    above = embers(P + np.array([0, .0075, 0], "f4"), a, c)[0]                                              # what lies just over it: the upper plate's edge hangs over the glow
    off = (1 - ramp(leg, .70, 1.0)) * (1 - ramp(z, 1.42, 1.58)) * (~(lid | rim))
    w, M, warm = w * off, M * off, warm * off
    under = leg * ramp(-legs, -.25, .40) * ramp(y, .16, .34)                                              # the inner and lower side of a leg is warm too
    warm = np.maximum(warm, .85 * under) * c.WARM
    D = back + .20 * big + .10 * mid + .10 * streak
    brush = noise(P + np.stack([noise(P, 6., 3) * .02] * 3, 1), 26., 3, (1, .30, 1)) + .6 * noise(P, 48., 5, (1, .4, 1))
    D = D + ramp(M, .10, .55) * ramp(q, -1.15, -.45) * np.clip(.50 - D, 0, .75) + .26 * brush * ramp(M + warm, .05, .4)         # the plates reach down over the glow, torn at their lower edge

    T = np.repeat(c.BELLY[None], len(P), 0)
    T = mix(T, c.FLANK[None], ramp(D, -.80, -.30))
    T = mix(T, c.RUST[None], ramp(D, -.36, -.04) * .95)
    chin = face * ramp(z, 1.40, 1.70)                                                                    # the lower jaw: brown at the lip and in the cheek, tan below
    fall = np.clip(-lips / (.135 + .05 * mid), 0, 1) - .30 * ramp(z, 1.95, 1.55) + .10 * streak
    J = mix(np.repeat(c.LIPS[0][None], len(P), 0), c.LIPS[1][None], ramp(fall, .02, .42))
    J = mix(J, c.BELLY[None] * .92, ramp(fall, .36, .95))
    T = mix(T, J, chin)
    T = mix(T, c.BACK[None], ramp(D, -.10, .24))
    T = mix(T, c.HIGH[None], ramp(D + .35 * N[:, 1], .50, 1.35) * (.55 + .35 * np.clip(mid, -.5, 1)) * (1 - .5 * leg))
    T = T * (1 + .20 * big + .16 * mid + .10 * small)[:, None]
    dark = ramp(D, -.05, .3)
    T = np.where(lid[:, None], mix(T, c.HIGH[None], .22), T)
    T = np.where(rim[:, None], c.RIM[None] * (1 + .2 * mid)[:, None], T)
    # freckles: the back's colour in the belly's, near where they meet
    d, _, own = Cells(skin, .050, 11)(P + np.stack([noise(P, 30., i) for i in range(3)], 1) * .008)
    fre = ramp(.024 * own - d + .004, 0, .006) * (own > .45) * ramp(D, -.95, -.35) * (1 - dark)
    T = mix(T, c.RUST[None] * .8, fre * .55)

    # hands: brown fingers, pale pink pads
    reach = foot * ramp(y, .30, .10)
    T = mix(T, c.HAND[None] * (1 + .22 * mid + .12 * small)[:, None], reach * (.35 + .60 * ramp(y, .14, .07)))
    cushion = np.clip(ramp(pad + .10 * mid, .42, 1.0) * (.55 + .45 * ramp(-N[:, 1], -.95, .1)) + reach * ramp(-N[:, 1], .2, .7) * .8, 0, 1)
    T = mix(T, mix(np.repeat(c.PAD[None], len(P), 0), c.PAD[None] * [1.10, .92, .88], ramp(mid + .5 * small, -.6, .8)), cushion)

    # inside the mouth
    gullet = model.gullet(P, N) | model.back(P, N)
    inm = (model.mouth(P, N) > 0) | gullet
    deep, within = ramp(z, 2.15, 1.70), model.inside(P)
    floor_, x = inm & (lips < 0) & (N[:, 1] > 0), P[:, 0]
    flesh = ramp(within, .018, .056) * (np.abs(lips) < .085) * ramp(-np.where(lips > 0, 1, -1) * N[:, 1], -.30, .10) * ramp(z, 1.60, 1.66)          # the lip's skin turns into it over a few centimetres
    flesh = np.where(inm, np.maximum(flesh, ramp(within, .034, .056)), flesh * (1 - leg) * (1 - model.cheek(P, N)))
    tongue = floor_ * ramp(np.interp(-z, [-2.24, -2.17, -2.05, -1.90, -1.76], [0, .072, .125, .130, .085]) - np.abs(x) + .008 * mid, -.004, .016)
    roof = inm & (lips > -.02) & (N[:, 1] < 0)
    bow = z + 1.1 * x ** 2 + .006 * noise(P, 14., 3)                                                      # the palate's folds: bows across it, flatter towards the lips
    ridge = (.5 + .5 * np.cos(2 * np.pi * bow / .042)) ** 2 * roof * ramp(within, .05, .10) * ramp(z, 1.78, 1.90) * (1 - ramp(np.abs(x), .20, .34))
    meat = mix(np.repeat(c.MOUTH[0][None], len(P), 0), c.MOUTH[1][None], np.clip(.18 + .82 * deep + .10 * mid, 0, 1))
    meat = mix(meat, c.MOUTH[1][None] * 1.3, .30 * ramp(small + .6 * mid, .1, .9) * (1 - tongue))                # blotched, as wet skin over blood is
    meat = meat * (1 + .30 * (ridge - .3) * roof)[:, None]
    meat = mix(meat, c.PAD[None] * [.98, .66, .64] * (1 + .10 * mid + .10 * small)[:, None] * (1 - .55 * ramp(z, 2.05, 1.76))[:, None], .85 * tongue)          # a pale, broad tongue
    meat = meat * (1 - .45 * np.exp(-((tongue - .35) / .25) ** 2) * floor_)[:, None]                      # in the shade beside it
    T = mix(T, meat * (1 - .80 * ramp(z, 1.90, 1.76))[:, None], np.where(gullet, 1, flesh))
    lipline = np.exp(-(lips / .022) ** 2) * ramp(z, 1.62, 1.70) * (1 - flesh) * (~inm) * (np.abs(model.inside(P)) < .05) * (1 - leg)
    T = mix(T, c.LIP[None], .60 * lipline)
    T = mix(T, c.LIPS[0][None], .55 * np.exp(-np.maximum(lips, 0) / .030) * (lips > -.004) * ramp(z, 1.60, 1.72) * (1 - flesh) * (~inm) * (1 - leg) * (np.abs(model.inside(P)) < .10))
    nose = np.exp(-(np.linalg.norm(P * [1, 1, 1] - np.where(P[:, :1] > 0, 1, -1) * [.146, 0, 0] - [0, .889, 2.405], axis=1) / .023) ** 4)
    T = mix(T, c.BACK[None] * .10, nose)

    if c.CLOUDS:
        many, lo, hi, black = c.CLOUDS
        T = mix(T, c.CHAR[None] * 1.3, ramp(cloud(P + np.stack([noise(P, 9., i) for i in range(3)], 1) * .03, many, 1, 5) + .22 * brush - .20 * N[:, 1], lo, hi) * black * dark * (~inm) * (1 - rim))

    # spots
    s = spots(P, c) - .02 * leg - .5 * (inm | lid | rim)
    s = np.where(back < -.25, -1, s)
    cut_, left_ = scars(P, N, c)                                                                         # an old cut draws a spot's edge in
    s = s - .020 * left_ * np.exp(-(cut_ / 1.5) ** 2)
    g1, e1, own1 = Cells(skin, .0125, 12)(P)
    bead = np.clip(1 - (g1 / .0078) ** 2, 0, 1) * (.55 + .6 * own1)                                       # grains, coarser than the skin's: they make the spot's edge
    s = s + .0075 * (bead - .42) + .0035 * small
    on, rand = ramp(s, -.0025, .0040), ramp(s, -.026, -.003) * (1 - ramp(s, -.003, .003))
    brushed = noise(P, 30., 2, (1.4, 1.4, .30))
    core = np.clip(ramp(s, .002, .046) * .90 + .20 * (own1 - .5) + .18 * brushed, 0, 1)
    T = mix(T, T * .50, rand * .70)
    amber = mix(np.repeat(c.SPOT[1][None], len(P), 0), c.SPOT[0][None], core) * (.86 + .24 * bead)[:, None]
    T = mix(T, amber, on)

    # where it is torn open
    lit = np.where((w > .002) & ~inm, np.clip(into + 1.2 * (on * ramp(s, .0, .01)) * -1, -9, 1), -9)
    crust = ramp(noise(P + np.stack([noise(P, 55., i) for i in range(3)], 1) * .006, 21., 6, (1, 1.5, .8)), .36, .50) * ramp(w, .009, .015) * ramp(lit, .12, .40)          # cooled flakes swim in the broad ones
    lip = ramp(lit, -.05, .25) * ramp(-above, -.25, .35) * ramp(w, .004, .010)                            # in the shade of the plate above
    fire = ramp(lit, -.10, .16) * (1 - .80 * crust) * (1 - .55 * lip)                                                                           # the glowing skin itself
    hot = ramp(lit, .20, .80) * ramp(w, .003, .012) * (.90 + .45 * noise(P, 34., 4)) * (1 - crust)                      # yellow only in the middle of a broad one
    hot = np.clip(hot, 0, 1)
    halo = ramp(lit, -1.45, .10) ** 1.9 * ramp(w, .003, .009)                                              # deep red that sinks into the plate beside it
    if c.SOOT:
        wide_, black = c.SOOT
        T = mix(T, c.CHAR[None], np.exp(-(np.maximum(1 - lit, 0) * w / (wide_ * (1 + .55 * mid + .25 * small))) ** 2) * ramp(w, .003, .010) * black * (lit > -8.5))
    T = mix(T, c.CHAR[None], np.clip(ramp(M, .20, .7) * ramp(D, -.10, .25), 0, 1) * c.CHARRED)
    T = mix(T, c.MELT[None] * (1 + .25 * brush)[:, None], np.clip(warm * 1.15, 0, 1) * (1 - ramp(D, -.20, .22)) * .62)
    T = mix(T, c.SCORCH[None], np.clip(halo * .85, 0, 1))
    edge = np.exp(-((lit + .34) / .20) ** 2) * ramp(w, .004, .010)                                       # the plates' broken edge: burnt black, a pale line where it broke
    T = mix(T, c.CHAR[None] * .7, .70 * edge)
    T = mix(T, mix(np.repeat(c.CRACK[1][None], len(P), 0), c.CRACK[0][None], hot), fire)
    T = mix(T, c.CHAR[None] * .55, np.clip(.75 * crust * (lit > 0) + .55 * lip * (1 - hot), 0, 1))
    haze = warm * (1 - ramp(D, -.25, .20)) * (.65 + .35 * np.clip(brush, -1, 1))

    # relief, metres
    wetskin = ramp(D, -.3, .3) * (1 - .8 * ramp(pad, .2, .7)) * (~inm)
    d1, e_, o1 = Cells(skin, .0125, 21)(P)
    d2, _, o2 = Cells(skin, .030, 22)(P)
    grain = np.clip(1 - (d1 / .0075) ** 2, 0, 1) * (.35 + .9 * o1)
    d4, _, o4 = Cells(skin, .0185, 24)(P + np.stack([noise(P, 40., i) for i in range(3)], 1) * .004)      # pebbles one still sees from ten metres
    pebble = np.clip(1 - (d4 / (.0068 + .0044 * o4)) ** 2, 0, 1) ** .8 * (.45 + .75 * o4)
    lump = np.clip(1 - (d2 / .017) ** 2, 0, 1) ** 1.3 * ramp(o2, .35, .9)
    patch = .35 + .85 * ramp(mid + .6 * big, -.5, .5)
    calm_ = face * ramp(z, 2.05, 2.35)
    calm = 1 - .60 * face * ramp(z, 1.9, 2.3)                                                       # the muzzle is smooth
    h = grain * .00125 * patch * (.28 + .72 * wetskin) * calm + lump * .0021 * wetskin * calm * patch
    fold = 1 - np.abs(noise(P + np.stack([noise(P, 5., 3) * .03] * 3, 1), 7.5, 1, (1, 1.2, 5.2)))           # fine wrinkles across the body
    fold2 = 1 - np.abs(noise(P + np.stack([noise(P, 7., 4) * .02] * 3, 1), 11., 2, (1.3, 5.0, 1.3)))        # and round the legs
    joint = np.exp(-((y - .235) / .07) ** 2) + .8 * np.exp(-((y - .66) / .10) ** 2)
    over = wetskin * ramp(D + .5 * N[:, 1], .10, .80) * (1 - .55 * calm_) * (1 - on * .6) * (1 - .5 * foot)
    h += .0034 * pebble * over
    h += -.0024 * np.clip(fold - .72, 0, 1) / .28 * (1 - leg) * (.25 + .75 * ramp(np.abs(a + 15), 70, 20)) * (1 - face) - .0026 * np.clip(fold2 - .66, 0, 1) / .34 * leg * (.25 + joint)
    h += .0021 * ramp(s, -.006, .006) + .0011 * np.exp(-((s - .007) / .007) ** 2) + .0011 * ramp(s, -.014, .002) * bead
    h += .0042 * np.exp(-((lit + .34) / .26) ** 2) * ramp(w, .003, .010) - .0100 * ramp(lit, -.12, .30) * ramp(w, .003, .015) + .0030 * crust   # the plates' edges stand up, the glow lies lower
    bent = P + np.stack([noise(P, 22., i + 2) for i in range(3)], 1) * .006
    _, c1, k1 = Cells(skin, .0290, 26, (1, 1.25, .80), .95)(bent)                                         # and creases that part it into small fields, crisp and uneven
    _, c2, k2 = Cells(skin, .0165, 27, (1, .80, 1.2), .95)(bent)
    bare = (1 - .75 * calm_) * (~(inm | lid | rim)) * (1 - on * .7) * (1 - ramp(pad, .2, .6))
    where = np.clip(.40 + .75 * ramp(mid, -.5, .5) + .35 * leg, 0, 1.2) * bare
    crease = np.clip(np.exp(-(c1 / .0021) ** 2) * (.45 + .75 * k1) + .55 * np.exp(-(c2 / .0017) ** 2) * ramp(k2, .35, .8), 0, 1.2) * where
    crease = crease * (.12 + .88 * wetskin)                                                              # the pale skin is thin and smooth: no dried mud
    h -= .00170 * crease
    pores, _, o5 = Cells(skin, .0095, 25)(P)
    h -= .00055 * np.clip(1 - (pores / .0030) ** 2, 0, 1) * (o5 > .3) * chin * (~inm)
    h += .0006 * cloud(P, 60., 1, 3) * (1 - .5 * inm) * (1 - .8 * ramp(pad, .3, .9))
    d3, _, _ = Cells(skin, .006, 23)(P) if (pad > .3).any() else (0 * z, 0, 0)
    papilla, _, o6 = Cells(skin, .0085, 31)(P)
    h = np.where(inm, .0022 * ridge + .0009 * np.clip(1 - (papilla / .0042) ** 2, 0, 1) * (.4 + .8 * o6) * tongue - .0030 * np.exp(-(x / .006) ** 2) * tongue + .0016 * tongue, h)
    h += np.where(pad > .3, .00022 * np.clip(1 - (d3 / .004) ** 2, 0, 1), 0)

    old = np.exp(-cut_ ** 2.4) * left_ * (~(inm | lid | rim)) * (1 - fire)
    h = h * (1 - .85 * old) - .0030 * old + .0036 * np.exp(-((cut_ - 1.45) / .42) ** 2) * left_ * bare * (.55 + .45 * noise(P, 40., 8))          # smooth in the middle, a low welt along both sides
    socket = np.linalg.norm(P - np.where(P[:, :1] > 0, 1, -1) * [shape.EYE[0], 0, 0] - [0, *shape.EYE[1:]], axis=1) / shape.BALL
    pit = np.clip(.5 - wide, 0, .5) * 2 * ramp(socket, 1.2, 1.5)                                                              # the clay's own hollows and backs
    crest = np.clip(wide - .5, 0, .5) * 2
    T = T * (1 - .28 * crease * (1 - .8 * pit) * (1 - fire))[:, None]
    T = T * (1 - (.30 + .34 * wetskin) * pit * (1 - fire) + .26 * crest)[:, None] * (.86 + .20 * grain * wetskin + .14 * (1 - wetskin))[:, None]

    wet = np.clip(ramp(cloud(P, 3.1, 6, 4) + .22 * D + .25 * np.clip(N[:, 1], -1, 1), -.10, .42) + .5 * pit, 0, 1)          # wet places with a shore, dry ones between; water stays in the folds
    dry = (1 - wet) * wetskin * (~inm)
    T = T * (1 + .20 * dry - .16 * wet * wetskin * (1 - fire))[:, None]
    rough = .60 - .31 * wet * wetskin - .05 * grain * wetskin - .13 * pebble * over + .06 * small
    rough = rough + .05 * (1 - wetskin) + .07 * on
    rough = np.where(inm, np.where(gullet, .60, .24 + .25 * ramp(z, 1.90, 1.76)), rough)
    rough = rough + (np.where(inm, rough, .26) - rough) * flesh
    rough = np.where(rim, .22, rough)
    rough = rough + .16 * halo + .16 * fire
    rough = rough + (.27 + .05 * mid - rough) * .85 * cushion
    rough = np.clip(rough, .18, .92)
    T = mix(T, c.BACK[None] * 1.5 + .10 * c.SPOT[1][None], .80 * old * on)                                 # no spot grows back in it
    T = mix(T, T * 1.6 + .125 * c.PAD[None], .85 * old)                                                 # healed, hardly paler than the skin
    rough = np.where(old > .02, rough + (.38 - rough) * old * .7, rough)
    fleck = ramp((o4 * 7.3) % 1, .84, .93) * ramp(pebble, .55, 1.05) * over * ramp(N[:, 1], .05, .60)                    # a wet pebble here and there catches the light
    T = T * (1 + .42 * pebble * over)[:, None]
    T = mix(T, c.FLECK[None], fleck * .32 * wet)
    T = mix(T, c.RUST[None] * 1.15, .55 * pit * np.exp(-(np.linalg.norm(np.c_[np.abs(P[:, 0]), P[:, 1:]] - [.455, .850, 1.60], axis=1) / .085) ** 2))          # the smile ends in a warm crease
    glow = c.glow(hot, fire, halo, on * core * (~inm), haze * (~inm))
    ember = (inm | gullet) * ramp(z, 1.90, 1.765) * ramp(within, .045, .16) * (.55 + .45 * ramp(noise(P, 16., 12), -.3, .5))          # far down the throat it smoulders
    glow = glow + ember[:, None] * linear((168, 40, 6)) * .55
    return np.clip(T, .002, .92), h.astype("f4"), rough.astype("f4"), glow


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("work", type=Path), ap.add_argument("out", type=Path), ap.add_argument("--coat", default="ember"), ap.add_argument("--size", type=float, default=1.0), ap.add_argument("--only", default="head,hide")
    o = ap.parse_args()
    o.out.mkdir(parents=True, exist_ok=True)
    low = np.load(o.work / "low.npz")
    coat = coats.COATS[o.coat]
    clay = np.load(o.work / "film.npz")
    tree = cKDTree(clay["clay.P"])
    for g in o.only.split(","):
        n = round(model.GROUPS[g] * o.size)
        p = Picture(low, g, n)
        say(g, n, f"filled {p.at.mean():.2f}")

        def baked(what):
            x = np.load(o.work / f"{g}.{what}.npy").astype("f4")
            hit = x[..., 3] > .5
            if what == "normal":
                hit &= x[..., 2] > .2
            i, j = distance_transform_edt(~hit, return_distances=False, return_indices=True)
            x = x[i, j, :3]
            k = len(x) // n
            if k > 1:
                x = x.reshape(n, k, n, k, 3).mean((1, 3))
            return x[p.at]
        bends, base, ao = baked("colour"), baked("normal") * 2 - 1, baked("ao")[:, 0]
        d, i = tree.query(p.P, k=3, workers=8)
        w = 1 / (d + 1e-4)
        w = (w / w.sum(1, keepdims=True)).astype("f4")
        attr = [(clay["clay." + k][i] * w).sum(1) for k in ("leg", "foot", "pad")]
        T, h, rough, glow = skinned(p, low, coat, bends[:, 0], bends[:, 1], attr)
        say(g, "painted")
        if g == "head":
            m = p.kind == 1
            T[m], rough[m], glow[m] = eye(p.P[m], coat)
            h[m] = 0
            ao[m] = .35 + .65 * ao[m]
            m = p.kind > 1                                       # the lids lie in the socket's shade, and would drown in it
            ao[m] = .55 + .45 * ao[m]
        near = np.linalg.norm(p.P * [1, 1, 1] - np.where(p.P[:, :1] > 0, 1, -1) * [shape.EYE[0], 0, 0] - [0, *shape.EYE[1:]], axis=1) / shape.BALL
        if g == "head":
            ao = np.where(p.kind != 1, np.maximum(ao, .62 * (1 - ramp(near, 1.25, 1.6))), ao)
        base = np.where((model.gullet(p.P, p.N) | model.back(p.P, p.N))[:, None], [[0, 0, 1.]], base)                          # folded in there: no light shall play on it
        n2 = base[:, :2] + p.leans(h) * base[:, 2:3]
        if g == "head":                                                                          # along the lower lip a pixel is drawn out over a centimetre: no relief there, it made black dashes
            drawn = np.sqrt(np.maximum((p.right ** 2).sum(1), (p.up ** 2).sum(1)))
            n2 = n2 * (1 - ramp(drawn / np.median(drawn), 2.5, 5) * (p.P[:, 2] > 1.60) * (np.abs(p.P[:, 1] - model.lips(p.P[:, 2])) < .09) * (p.kind == 0))[:, None]
        n3 = np.c_[n2, np.maximum(base[:, 2], .2)]
        n3 /= np.linalg.norm(n3, axis=1, keepdims=True)
        srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-6) ** (1 / 2.4) - .055)
        save = lambda x, what: Image.fromarray((np.clip(p.whole(x)[::-1], 0, 1) * 255 + .5).astype("u1")).save(o.out / f"{g}_{what}.png", compress_level=3)
        save(srgb(T), "albedo"), save(n3 * .5 + .5, "normal"), save(np.stack([.22 + .78 * ao, rough, 0 * ao], 1), "orm"), save(srgb(glow), "glow")
        say(g, "saved; albedo", (srgb(T).mean(0) * 255).round(), "glow", glow.mean(0).round(4))


if __name__ == "__main__":
    main()
