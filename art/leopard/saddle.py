# SPDX-License-Identifier: MIT
"""The leopard's tack: for a rider who lies along its neck. A blanket of dark wool with a woven border, a low leather saddle that is flat in front and has a roll behind, two girths, a breast strap
and short stirrups far back, where the feet cling (the description's "seat": "cling").

  python3 art/leopard/saddle.py paint        models/textures/leopard/cloth_*.png, leather_*.png, metal_*.png

parts() is what game.py puts into the model. Everything lies on the lifted skin (lift.npz) in the barrel's own measure: z ahead, and degrees from the top of the back round to the belly."""
import json
import math
import os
import sys
from pathlib import Path

import numpy as np
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art")]
import detail  # noqa: E402

OUT = Path(os.environ.get("LEOPARD_OUT", "out/mounts/leopard"))
MID = 1.22                                               # how high the barrel's middle lies
PAD, SKIRT = (-.25, .56), (-.13, .45)                    # from, to, metres ahead
GIRTHS, BAND = (.05, .24), .052
HANGS = -.105                                            # how far ahead the stirrups' straps come out from under the skirt
FINE = (1.0, .5, .28, .14)                               # how finely the four levels are cut
unit = detail.unit


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Barrel:
    """The lifted skin of the trunk as a height over its middle: (z, degrees) -> metres."""
    Z, A = np.linspace(-.6, 1.0, 81), np.linspace(-180, 180, 121)

    def __init__(self):
        q, c = np.load(OUT / "game/lift.npz"), np.load(OUT / "game/coat.npz", allow_pickle=True)
        names = [str(n) for n in c["names"]]
        leg = [i for i, n in enumerate(names) if n.startswith(("forearm", "forefoot", "f_toe", "lower_leg", "hind_foot", "r_toe"))]
        limb = [i for i, n in enumerate(names) if n.startswith(("upper_arm", "thigh"))]
        w = sum(np.isin(c["clay.J"][:, k], leg) * c["clay.W"][:, k] + .6 * np.isin(c["clay.J"][:, k], limb) * c["clay.W"][:, k] for k in range(4))
        Q = q["Q"]
        k = (w < .45) & (Q[:, 2] > -.75) & (Q[:, 2] < 1.15)
        self.Q, self.N = Q[k], None
        a, r = np.degrees(np.arctan2(Q[k, 0], Q[k, 1] - MID)), np.hypot(Q[k, 0], Q[k, 1] - MID)
        X = np.c_[Q[k, 2] / .03, a / 5]
        X, r = np.vstack([X, X + [0, 72], X - [0, 72]]), np.tile(r, 3)
        z, g = np.meshgrid(self.Z, self.A, indexing="ij")
        d, j = cKDTree(X).query(np.c_[z.ravel() / .03, g.ravel() / 5], k=24)
        s = np.exp(-(d / 1.2) ** 2) + 1e-9
        m = (r[j] * s).sum(1) / s.sum(1)
        v = np.sqrt(((r[j] - m[:, None]) ** 2 * s).sum(1) / s.sum(1))
        self.r = gaussian_filter((m + .6 * v).reshape(z.shape), (1.2, 1.0), mode=("nearest", "wrap"))

    def high(self, z, a):
        x = np.clip((np.asarray(z, float) - self.Z[0]) / (self.Z[1] - self.Z[0]), 0, len(self.Z) - 1.001)
        y = np.clip((np.asarray(a, float) - self.A[0]) / (self.A[1] - self.A[0]), 0, len(self.A) - 1.001)
        i, j = x.astype(int), y.astype(int)
        u, v, r = x - i, y - j, self.r
        return (r[i, j] * (1 - v) + r[i, j + 1] * v) * (1 - u) + (r[i + 1, j] * (1 - v) + r[i + 1, j + 1] * v) * u

    def at(self, z, a, off=0.0):
        R, w = self.high(z, a) + off, np.radians(a)
        return np.stack([np.sin(w) * R, MID + np.cos(w) * R, np.broadcast_to(z, np.shape(R))], -1)


def pad_ends(z):
    """How far down the blanket hangs on each side, degrees: a long point behind, cut back for the shoulder."""
    u = (z - PAD[0]) / (PAD[1] - PAD[0])
    return np.interp(u, (0, .10, .30, .52, .72, .90, 1), (63, 74, 84, 82, 72, 58, 47))


def skirt_ends(z):
    u = (z - SKIRT[0]) / (SKIRT[1] - SKIRT[0])
    return np.interp(u, (0, .10, .28, .50, .72, .90, 1), (39, 55, 68, 69, 60, 46, 35))


def corner(u, r):
    """Round corners for a sheet: how much shorter it is at its two ends."""
    d = np.minimum(u, 1 - u)
    return np.where(d < r, 1 - np.sqrt(np.clip(1 - (1 - d / r) ** 2, 0, 1)), 0)


class Mesh:
    def __init__(self):
        self.P, self.U, self.F, self.held, self.n = [], [], [], [], 0

    def add(self, P, U, F, held=None):
        """held: how firmly it sits on the seat instead of the skin under it, 0 to 1 a corner (None: by its place)."""
        P = np.asarray(P, float).reshape(-1, 3)
        self.P.append(P), self.U.append(np.asarray(U, float).reshape(-1, 2)), self.F.append(np.asarray(F, int).reshape(-1, 3) + self.n)
        self.held.append(np.full(len(P), np.nan) if held is None else np.broadcast_to(np.asarray(held, float), len(P)).copy())
        self.n += len(P)

    def grid(self, P, U, out, held=None, closed=False):
        """P [n, m, 3]; out: which way it looks, [3] or [n, m, 3]."""
        n, m = P.shape[:2]
        i = np.arange(n * m).reshape(n, m)
        a, b, c, d = i[:-1, :-1].ravel(), i[1:, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel()
        F = np.r_[np.c_[a, b, c], np.c_[b, d, c]]
        X = P.reshape(-1, 3)
        k = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])
        if (k * np.broadcast_to(out, P.shape).reshape(-1, 3)[F].mean(1)).sum() < 0:
            F = F[:, ::-1]
        self.add(X, U, F, held)

    def done(self):
        return tuple(np.concatenate(x) for x in (self.P, self.U, self.F, self.held))


def sheet(B, ends, span, off, n, m, edge, r=.10):
    """A sheet over the back, its edge folded in. off(z, a, down) -> metres over the skin. -> places, the picture's measure, which way it looks"""
    u, v = np.linspace(0, 1, n), np.linspace(-1, 1, m)
    z = span[0] + (span[1] - span[0]) * u
    half = ends(z) * (1 - .10 * corner(u, r))
    Z, A = np.repeat(z[:, None], m, 1), half[:, None] * v[None]
    P = B.at(Z, A, off(Z, A, np.abs(v)[None]))
    out = P - np.array([0, MID, 0]) - np.stack([0 * Z, 0 * Z, Z], -1)
    U = np.stack([np.repeat(u[:, None], m, 1), np.repeat((v[None] + 1) / 2, n, 0)], -1)
    # the fold: a rim all round, going in to the skin
    rim = np.concatenate([P[0], P[1:, -1], P[-1, -2::-1], P[-2::-1, 0]])
    ru = np.concatenate([U[0], U[1:, -1], U[-1, -2::-1], U[-2::-1, 0]])
    ro = unit(np.concatenate([out[0], out[1:, -1], out[-1, -2::-1], out[-2::-1, 0]]))
    mid = P.reshape(-1, 3).mean(0)
    away = rim - mid
    away -= ro * (away * ro).sum(1, keepdims=True)
    return P, U, out, (np.stack([rim, rim - ro * edge], 1), np.stack([ru, .985 * ru + .0075], 1), unit(away)[:, None])


def strap(M, X, N, wide, thick, v, held=None, u=(0, 1)):
    """A flat strap along X [n, 3], N: up from what it lies on. v: (from, to) of its row in the picture."""
    X, N = np.asarray(X, float), unit(np.asarray(N, float))
    t = unit(np.gradient(X, axis=0))
    s = unit(np.cross(N, t))
    P = np.stack([X - s * wide / 2 - N * thick * .6, X - s * wide / 2 + N * thick * .5, X + N * thick, X + s * wide / 2 + N * thick * .5, X + s * wide / 2 - N * thick * .6], 1)
    x = np.linspace(*u, len(X))
    U = np.stack([np.repeat(x[:, None], 5, 1), np.repeat(np.interp((0, .07, .5, .93, 1), (0, 1), v)[None], len(X), 0)], -1)
    M.grid(P, U, N[:, None], held)


def rope(M, X, r, sides, v, held=None, flat=1.0):
    P, F, along = detail.tube(X, np.broadcast_to(r, len(X)), sides, flat)
    M.add(P, np.stack([along, v[0] + (v[1] - v[0]) * np.tile(np.arange(sides) / sides, len(X))], 1), F, held)


def smooth(X, k):
    for _ in range(k):
        X[1:-1] = (X[:-2] + 2 * X[1:-1] + X[2:]) / 4
    return X


def along(pts, n):
    """n places evenly along a soft line through pts."""
    pts = np.array(pts, float)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    X = np.stack([np.interp(np.linspace(0, L[-1], 97), L, pts[:, k]) for k in range(3)], 1)
    X = smooth(X, 90)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X, axis=0), axis=1))]
    return np.stack([np.interp(np.linspace(0, L[-1], n), L, X[:, k]) for k in range(3)], 1)


CLOTH, SEAT, BANDS, CORD = (0, 1), (0, .70), (.73, .84), (.87, .98)          # rows of the pictures


def saddle_high(z, a, down):
    """The leather over the skin: flat in front, a roll behind the rider, blocks before and under the knees."""
    k = np.abs(a)
    roll = .062 * np.exp(-((z + .070) / .042) ** 2) * (1 - ramp(k, 30, 56))
    front = .016 * np.exp(-((z - .40) / .045) ** 2) * (1 - ramp(k, 20, 44))
    knee = .030 * np.exp(-((z - .235 + .0016 * (k - 45)) / .036) ** 2) * ramp(k, 34, 46) * (1 - ramp(k, 56, 66))
    calf = .022 * np.exp(-((z + .045 + .0012 * (k - 50)) / .032) ** 2) * ramp(k, 44, 52) * (1 - ramp(k, 58, 66))
    return .040 + roll + front + knee + calf - .010 * ramp(down, .90, 1)


def covered(P, B=None):
    """True where hair would stand through the tack: P are roots on the skin."""
    a, z = np.abs(np.degrees(np.arctan2(P[:, 0], P[:, 1] - MID))), P[:, 2]
    trunk = np.hypot(P[:, 0], P[:, 1] - MID) > .16
    pad = (z > PAD[0] + .035) & (z < PAD[1] - .015) & (a < pad_ends(z) - 3)
    girth = np.any([np.abs(z - g) < BAND * .42 for g in GIRTHS], 0) & (a > 60)
    way, _ = breast(None, 60)
    strap_ = cKDTree(way).query(P)[0] < .046                               # hair from above would cut the strap to pieces
    return trunk & (pad | girth) & (P[:, 1] > .7) | strap_


def pressed(X):
    """How much of its length a strand X [n, k, 3] keeps: one that would hang over the breast strap ends above it."""
    way, _ = breast(None, 90)
    t = cKDTree(way)
    s = np.linspace(0, 1, 13)
    k = X.shape[1] - 1
    i = np.minimum((s * k).astype(int), k - 1)
    f = (s * k - i)[None, :, None]
    d, _ = t.query(X[:, i] * (1 - f) + X[:, i + 1] * f)
    near = d < .034
    return np.where(near.any(1), np.maximum(s[near.argmax(1)] - .04, .3), 1.0)


def breast(B, n):
    """The breast strap's way over the chest, left to right."""
    way = along([(.300, 1.375, .50), (.325, 1.30, .72), (.275, 1.225, .98), (.150, 1.180, 1.13), (0, 1.165, 1.175), (-.150, 1.180, 1.13), (-.275, 1.225, .98), (-.325, 1.30, .72), (-.300, 1.375, .50)], n)
    q = np.load(OUT / "game/lift.npz")["Q"]
    keep = (q[:, 2] > .3) & (q[:, 1] > .95) & (q[:, 1] < 1.6)
    q = q[keep]
    t = cKDTree(q)
    for _ in range(3):
        d, j = t.query(way, k=30)
        X = q[j].mean(1)
        out = unit(X - np.array([0, 1.30, .55]))
        reach = ((q[j] - X[:, None]) * out[:, None]).sum(-1).max(1)
        way = smooth(X + out * (reach[:, None] * .7 + .010 + .020 * np.clip(1.3 - np.abs(X[:, :1]) / .25, 0, 1)), 2)   # in the ruff it lies on the hair, not in it
    return way, unit(way - np.array([0, 1.30, .55]))


def parts(level, order):
    from game import Weights
    B, w8, f = Barrel(), Weights(order), FINE[level]
    foot = np.array(json.loads((ROOT / "mounts/drafts/leopard.json").read_text())["seat"]["cling"]["foot"])
    R = lambda n, least: max(int(round(n * f)), least)  # noqa: E731
    cloth, leather, metal = Mesh(), Mesh(), Mesh()
    # the blanket, quilted under the seat
    quilt = lambda z, a, down: .017 + .004 * np.abs(np.sin(z * 42) * np.sin(np.radians(a) * 13)) ** .5 * (f > .4) + .004 * np.exp(-((down - .955) / .03) ** 2) - .006 * ramp(down, .97, 1)  # noqa: E731
    P, U, out, rim = sheet(B, pad_ends, PAD, quilt, R(44, 7), R(47, 9), .020)
    cloth.grid(P, U, out), cloth.grid(*rim)
    # the saddle
    P, U, out, rim = sheet(B, skirt_ends, SKIRT, saddle_high, R(44, 8), R(51, 11), .022)
    leather.grid(P, U * [1, SEAT[1]], out), leather.grid(rim[0], rim[1] * [1, SEAT[1]], rim[2])
    if level < 2:                                          # a cord round its edge
        edge = rim[0][:, 0] - rim[2][:, 0] * .003
        rope(leather, np.vstack([edge, edge[:1]]), .0055, 5 if level == 0 else 3, CORD)
    # girths, from under the skirt right round the belly
    for g in GIRTHS:
        if level == 3:
            break
        top = float(skirt_ends(np.array(g))) - 10
        a = np.linspace(top, 360 - top, R(44, 9))
        a = np.where(a > 180, a - 360, a)
        X = B.at(np.full(len(a), g), a, .011 + .020 * ramp(-np.abs(a), -float(pad_ends(np.array(g))) - 8, -float(pad_ends(np.array(g))) + 4))
        strap(leather, X, X - [0, MID, g], BAND, .007, BANDS)
        if level < 2:
            for s in (1, -1):                              # a buckle on each side
                b = float(pad_ends(np.array(g))) + 7
                c = B.at(np.array(g), np.array(s * b), .026)
                n = unit(c - [0, MID, g])
                t = unit(B.at(np.array(g), np.array(s * (b + 2.0)), .026) - c)
                ring(metal, c, n, t, .034, .025, .0042, level)
    if level < 3:                                          # the breast strap and its rings
        way, n = breast(B, R(46, 13))
        strap(leather, way, n, .042, .006, BANDS)
        for i in (0, len(way) - 1):
            top = B.at(np.array(.43), np.array(math.copysign(47, way[i][0])), .034)
            strap(leather, along([way[i], (way[i] + top) / 2 + n[i] * .012, top], R(8, 3)), np.repeat(n[i][None], R(8, 3), 0), .036, .006, BANDS, u=(0, .3))
        if level < 2:
            c = len(way) // 2
            for i in (0, c, len(way) - 1):
                t = unit(way[min(i + 1, len(way) - 1)] - way[max(i - 1, 0)])
                ring(metal, way[i] + n[i] * .010, n[i], t, .030, .030, .0055, level)
            dome(metal, way[c] + n[c] * .010, n[c], .024, .012, level)
    # stirrups: they hang from under the skirt's back corner, nearly straight down to where the feet hold on: without a rider they must look as if they hung by themselves
    for s in (1, -1):
        if level == 3:
            break
        tread = foot * [s, 1, 1] + [0, -.026, 0]
        up, back = min(60., float(skirt_ends(np.array(HANGS))) - 4), HANGS - tread[2]
        lies = [B.at(np.array(HANGS - back * u), np.array(s * (up + (76 - up) * u)), .036) for u in (0, .33, .66)]      # round the barrel, on the blanket
        eye = tread + unit(lies[-1] - tread) * .118 + [s * .004, 0, 0]
        X = along([*lies, eye], R(12, 4))
        n = unit(np.cross(np.gradient(X, axis=0), [0, 0, 1.0]) * -s)
        n = n * np.sign((n * [s, 0, 0]).sum(1, keepdims=True))
        strap(leather, X, n, .030, .007, BANDS, held=np.linspace(.35, 1, len(X)).repeat(5), u=(0, .5))
        d = unit(tread - eye)                              # down the iron
        w = unit(np.cross(d, unit(np.cross(d, [1.0, 0, 0]))))
        w = w * np.sign(w[0])
        h = float(np.linalg.norm(tread - eye))
        bow = np.array([(-.052, 1.0), (-.056, .80), (-.050, .50), (-.034, .22), (-.014, .05), (0, 0), (.014, .05), (.034, .22), (.050, .50), (.056, .80), (.052, 1.0)])
        Y = np.array([eye + w * x + d * h * y for x, y in bow])
        if level:
            Y = Y[[0, 2, 5, 8, 10]]
        rope(metal, Y, .0062, 6 if level == 0 else 3, (.1, .4), held=1)
        fw = unit(np.cross(w, d))
        gx, gy = np.meshgrid(np.linspace(-.056, .056, 5 if level == 0 else 2), np.linspace(-.026, .026, 3 if level == 0 else 2), indexing="ij")
        T = tread + d * .002 + gx[..., None] * w + (gy * (1 - .3 * (gx / .056) ** 2))[..., None] * fw
        for e, look in ((0, -d), (.007, d)):
            metal.grid(T + d * e, np.stack([gx, gy], -1) * 3 + .5, look, held=1)
    if level == 0:                                         # studs along the saddle's edge
        for z in np.linspace(SKIRT[0] + .05, SKIRT[1] - .05, 11):
            for s in (1, -1):
                a = float(skirt_ends(np.array(z))) - 5.0
                p = B.at(np.array(z), np.array(s * a), float(saddle_high(np.array(z), np.array(a), np.array(.93))) + .001)
                dome(metal, p, unit(p - [0, MID, z]), .0072, .0050, 2)
    out = {}
    for name, m in (("leather", leather), ("cloth", cloth), ("metal", metal)):
        if m.n == 0:
            continue
        P, U, F, held = m.done()
        D = w8.near(P, 24)
        # over the middle of the seat it goes with the rider's seat, towards its edges with the skin
        k = .85 * (1 - ramp(np.abs(P[:, 2] - .10), .06, .30)) * ramp(P[:, 1], 1.42, 1.56)
        k = np.where(np.isnan(held), k, held)
        D = D * (1 - k)[:, None]
        D[:, order.index("seat")] += k
        N = normals(P, F)
        out[name] = dict(P=P, N=N, UV=np.clip(U, 0, 1), F=F, D=D)
    return out


def normals(P, F):
    """Over corners that share a place, as long as they look nearly the same way: folds stay sharp."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1)
    return unit(N)


def ring(M, c, n, t, long, wide, r, level):
    """An oval ring lying on n, long along t."""
    s = np.cross(n, t)
    w = np.linspace(0, 2 * np.pi, 13 if level == 0 else 7)
    rope(M, c + np.cos(w)[:, None] * t * long + np.sin(w)[:, None] * s * wide, r, 5 if level == 0 else 3, (.1, .4))


def dome(M, c, n, r, high, level):
    a = unit(np.cross(n, [0.31, .2, .93]))
    b = np.cross(n, a)
    k = (10, 7, 5)[min(level, 2)]
    w = np.arange(k) / k * 2 * np.pi
    P = np.vstack([c + r * (np.cos(w)[:, None] * a + np.sin(w)[:, None] * b), c + .72 * r * (np.cos(w)[:, None] * a + np.sin(w)[:, None] * b) + n * high * .7, [c + n * high]])
    F = [q for i in range(k) for q in ((i, (i + 1) % k, k + i), (k + i, (i + 1) % k, k + (i + 1) % k), (k + i, k + (i + 1) % k, 2 * k))]
    M.add(P, np.full((len(P), 2), .25) + (P - c) @ np.stack([a, b], 1) * 4, F)


# ------------------------------------------------------------------------------------------------------------------------- pictures
def noise(shape, scale, seed):
    r = np.random.default_rng(seed)
    x = gaussian_filter(r.normal(size=shape), scale, mode="wrap")
    return x / x.std()


def bumps(H, strong):
    """A normal picture out of heights in pixels."""
    gy, gx = np.gradient(H * strong)
    return unit(np.stack([-gx, gy, np.ones_like(H)], -1)) * .5 + .5


def paint():
    from game import save, srgb
    n = 1024
    y, x = (np.mgrid[:n, :n] + .5) / n
    long, across = PAD[1] - PAD[0], .86                    # metres the cloth's picture covers
    # ------------------------------------------------ wool: twill, a border woven in bone and bronze yellow
    e = np.minimum(np.minimum(x, 1 - x) * long, np.minimum(y, 1 - y) * across)          # metres from the edge
    run = np.where(np.minimum(x, 1 - x) * long < np.minimum(y, 1 - y) * across, y * across, x * long)
    px = np.arange(n)
    twill = ((px[None] + px[:, None]) % 6 < 3) * 1.0
    thread = .5 + .5 * np.sin(2 * np.pi * (px[None] - px[:, None]) / 6)
    C = np.array([.030, .046, .072]) * (1 + .22 * noise((n, n), 1.2, 1) * .5 + .16 * noise((n, n), 26, 2))[..., None]
    C = C * (.78 + .34 * twill)[..., None]
    bone, bronze, dark = np.array([.46, .41, .32]), np.array([.30, .17, .055]), np.array([.018, .022, .032])

    def lay(C, m, colour):
        return C * (1 - m[..., None]) + colour * (.80 + .30 * twill)[..., None] * m[..., None]
    soft = .0008
    band = lambda a, b: ramp(e, a - soft, a + soft) * (1 - ramp(e, b - soft, b + soft))  # noqa: E731
    C = lay(C, 1 - ramp(e, .011, .0125), dark * .9)                                      # bound edge
    C = lay(lay(lay(C, band(.020, .025), bronze), band(.074, .079), bronze), band(.029, .070), dark)
    p = .052
    u, v = (run / p) % 1 - .5, (e - .0495) / p                                           # one figure of the border: a rosette of the cat's own coat between two teeth
    r, w = np.hypot(u, v) * 2, np.arctan2(v, u)
    ros = ((r < .62) & (r > .36) & (np.sin(3 * w + .6) > -.55)) | (r < .15)
    teeth = np.abs(np.abs(u) - .5) * 1.3 + np.abs(v) * .9 < .20
    C = lay(C, gaussian_filter((ros & (np.abs(v) < .37)).astype(float), .7), bone)
    C = lay(C, gaussian_filter((teeth & (np.abs(v) < .37)).astype(float), .7), bronze)
    ax = np.abs(y - .5) * across
    C = C * (1 - .22 * np.exp(-((ax - .30) / .06) ** 2) * (x > .25) * (x < .8))[..., None]                   # worn where the legs lie
    save("cloth_albedo.png", srgb(C))
    H = thread * .9 + .35 * noise((n, n), 1.0, 3) + 1.4 * gaussian_filter((ros | teeth).astype(float), 1.2) * band(.029, .070) + 2.2 * (1 - ramp(e, .010, .0125))
    save("cloth_normal.png", bumps(H, .55))
    save("cloth_orm.png", np.stack([np.clip(.80 + .2 * thread - .3 * np.exp(-((e - .0125) / .0015) ** 2), 0, 1), np.full((n, n), .90), np.zeros((n, n))], -1))
    # ------------------------------------------------ leather: the saddle (top), straps, cord
    grain = noise((n, n), 1.3, 5) * .55 + noise((n, n), 3.0, 6) * .45
    cells = np.abs(noise((n, n), 2.2, 7))
    crease = np.exp(-(cells / .16) ** 2)
    L = np.array([.105, .043, .018]) * (1 + .10 * grain + .20 * noise((n, n), 40, 8) * .6 - .28 * crease)[..., None]
    H = .5 * grain - 1.1 * crease
    O_ = 1 - .35 * crease
    rough = .56 + .07 * grain + .06 * noise((n, n), 30, 9)
    lo, hi = SEAT
    v = y / hi
    top = y < hi + .012
    d = np.minimum(np.minimum(x, 1 - x) * (SKIRT[1] - SKIRT[0]), np.minimum(v, 1 - v) * .74)
    dark = 1 - ramp(d, .002, .020)
    seat = np.exp(-((v - .5) / .20) ** 2) * ramp(x, .24, .36) * (1 - ramp(x, .72, .9))
    L = np.where(top[..., None], L * (1 - .55 * dark + .55 * seat)[..., None], L)
    rough = np.where(top, rough - .14 * seat, rough)

    def stitched(L, H, O_, dist, run, on, step=.0085, px_m=1700):
        """A sewn line where dist is 0: a groove, and thread in it."""
        g = np.exp(-(dist / .0022) ** 2) * on
        s = (np.abs(((run / step) % 1) - .5) < .33) * (np.abs(dist) < .0011) * on
        s = gaussian_filter(s.astype(float), .6)
        return L * (1 - .45 * g)[..., None] * (1 - s)[..., None] + np.array([.40, .33, .22]) * s[..., None], H - 2.2 * g + 3.0 * s, O_ * (1 - .4 * g)
    runs = np.where(np.minimum(x, 1 - x) * .58 < np.minimum(v, 1 - v) * .74, v * .74, x * .58)
    L, H, O_ = stitched(L, H, O_, d - .013, runs, top)
    L, H, O_ = stitched(L, H, O_, d - .018, runs + .004, top)
    for at in (.22, .78):                                  # the seat's own panel is sewn on
        L, H, O_ = stitched(L, H, O_, (v - at) * .74, x * .58, top & (x > .03) & (x < .97))
    L, H, O_ = stitched(L, H, O_, (x - .22) * .58, v * .74, top & (v > .22) & (v < .78))
    a, b = BANDS
    s = (y - a) / (b - a)
    on = (s > -.06) & (s < 1.06)
    k = np.minimum(s, 1 - s) * BAND
    L = np.where(on[..., None], L * (.92 - .5 * (1 - ramp(k, .001, .006)))[..., None], L)
    L, H, O_ = stitched(L, H, O_, k - .0075, x * 1.3, on, .0075)
    on = y > .855
    tw = .5 + .5 * np.sin(2 * np.pi * (x * 90 + (y - .87) / .11 * 2))
    L = np.where(on[..., None], L * (.45 + .6 * tw)[..., None], L)
    H = np.where(on, H + 3 * tw, H)
    save("leather_albedo.png", srgb(L))
    save("leather_normal.png", bumps(H, .50))
    save("leather_orm.png", np.stack([np.clip(O_, 0, 1), np.clip(rough, .25, .95), np.zeros((n, n))], -1))
    # ------------------------------------------------ bronze, old and handled
    n = 512
    g = gaussian_filter(np.random.default_rng(12).normal(size=(n, n)), (.6, 7), mode="wrap")
    g /= g.std()
    old = ramp(noise((n, n), 9, 13), .2, 1.6)
    M = np.array([.56, .37, .17]) * (1 + .06 * g)[..., None] * (1 - .55 * old)[..., None] + np.array([.03, .05, .035]) * old[..., None]
    pits = np.exp(-(np.abs(noise((n, n), 2.0, 14)) / .08) ** 2) * ramp(noise((n, n), 14, 15), .3, 1.2)
    save("metal_albedo.png", srgb(M * (1 - .35 * pits)[..., None]))
    save("metal_normal.png", bumps(.25 * g - 1.5 * pits, .5))
    save("metal_orm.png", np.stack([1 - .5 * pits, np.clip(.34 + .05 * g + .30 * old + .2 * pits, .15, .95), 1 - .55 * old], -1))
    print("painted")


if __name__ == "__main__":
    paint()
