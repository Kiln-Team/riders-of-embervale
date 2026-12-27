# SPDX-License-Identifier: MIT
"""Patched Hide Barding on the scorpion: the beast that hunted it bit into the claw and never let go. Now its head is the scorpion's left fist, its jaws still snap when the claw does, and its ribs are tied round the tail.

The beast is the horse's (art/model/armours/t1.py): the same face, sewn-up eyes and tusks, only larger; and what killed it is the needle: the hole between its eyes is as wide as that."""
import json
import math
from pathlib import Path

import numpy as np

from .shapes import X, Y, Z, Skin, Tube, curve, lerp, spline, ss, unit
from .t4 import MASK, NECK, Lay

SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t1.atlas.json").read_text(encoding="utf-8"))["soft"]      # fur and rags are the horse's own picture
DARK, MID, PALE, LONG = ("fd0", "fd1", "fd2"), ("fm0", "fm1", "fm2", "fm3"), ("fp0", "fp1"), ("fl0", "fl1")
G = lambda x, c, w: np.exp(-.5 * ((x - c) / w) ** 2)
UP, LOW = "claw_finger_L", "claw_3_L"                                                        # the upper jaw goes with the finger that moves, the lower jaw with the claw


# ------------------------------------------------------------------------------------------------ the beast's face, point for point the horse's one: x to its left, y backwards, z up
FW = curve([0, .12, .28, .42, .58, .80, 1], [.160, .208, .226, .180, .148, .162, .138])
FT = curve([0, .12, .25, .38, .50, .65, .85, 1], [2.690, 2.782, 2.840, 2.776, 2.714, 2.712, 2.744, 2.716])
FL = curve([0, .15, .35, .55, .72, .85, 1], [2.478, 2.522, 2.536, 2.500, 2.526, 2.590, 2.566])
EYE = lambda s: 60 + 46 * (s - .42) + 700 * (s - .42) ** 2
SNARL = lambda s: 56 + (.97 - s) * 140
FY = lambda s: lerp(-1.750, -2.285, np.asarray(s, float))
BACK, CAP = 71, 14
HOLE = .335, 5., .034                                                                        # where the needle went in: along the face, degrees from its middle, half its width


def face():
    s, c = np.linspace(0, 1, BACK), np.linspace(-1, 1, 81)
    th = np.radians(c * 126)
    w, tz, lz = FW(s), FT(s), FL(s)
    zc = lz + .050
    P, sn, cs = np.zeros((BACK, 81, 3)), np.sin(th), np.cos(th)
    P[..., 0] = w[:, None] * np.sign(sn) * np.abs(sn) ** .82
    P[..., 1] = FY(s)[:, None]
    P[..., 2] = zc[:, None] + np.where(cs > 0, (tz - zc)[:, None] * np.abs(cs) ** .86, -.055 * np.abs(cs) ** .86)
    N = Skin(P, "root", np.stack([0 * s, FY(s), zc], 1)).N
    a, b = s[:, None], np.abs(np.degrees(th))[None]
    brow, wr = .305 - .0015 * (b - 28), a * 13 - b / 70
    d = (.062 * G(a, brow, .040) * ss(8, 24, b) * ss(100, 78, b) - .016 * G(b, 0, 10) * G(a, .27, .16) - .056 * G(a, .42, .062) * G(b, 60, 22) + .052 * G(a, .42, .042) * G(b, 60, 12) - .011 * G(b, EYE(a), 2.6) * ss(.33, .35, a) * ss(.51, .49, a)
         + .034 * G(a, .31, .10) * G(b, 100, 15) + .0150 * (1 - np.abs(np.sin(wr * np.pi)) * 2) * ss(.49, .56, a) * ss(.88, .77, a) * ss(10, 30, b) * ss(104, 84, b) + .024 * G(a, .84, .055) * G(b, 88, 18) + .018 * G(b, 0, 13) * ss(.45, .6, a)
         + (.020 * G(b, SNARL(a), 7) - .012 * G(b, SNARL(a) + 15, 6)) * ss(.62, .72, a) * ss(1.0, .92, a) + .022 * G(a, .97, .06) * G(b, 52, 18) - .012 * G(b, 24, 9) * ss(.90, 1., a))
    P = P + N * d[..., None]
    cap, bb = [], np.abs(np.degrees(th))
    for j in range(1, CAP + 1):
        k = max(0., math.cos(j / CAP * math.pi / 2)) ** .8
        u, k = (1 - k * k) ** .3125, 0. if j == CAP else k
        q, m = P[-1].copy(), lz[-1] + .084
        q[:, 0] *= k
        q[:, 2] = m + (q[:, 2] - m) * k
        q[:, 1] -= .040 * math.sin(u * math.pi / 2) ** .6 + .014 * G(bb, 0, 40) * ss(0, .3, u) * ss(0, .5, k) - .050 * G(k, .62, .12) * G(bb, 54, 14) + .014 * G(k, .66, .12) * G(bb, 27, 9) + .010 * G(k, .60, .15) * G(bb, 82, 10) - .026 * ss(88, 120, bb) * ss(0, .6, k)
        cap.append(q)
    return np.concatenate([P, np.stack(cap)])


class Way:
    """A place and three directions: ahead, up (rolled outwards by so many degrees) and to its left."""

    def __init__(s, o, ahead, roll):
        s.O, s.F = np.array(o, float), unit(ahead)
        u = unit(Y - s.F * s.F[1])
        l, c, q = np.cross(u, s.F), math.cos(math.radians(roll)), math.sin(math.radians(roll))
        s.U = u * c + l * q
        s.S = np.cross(s.U, s.F)

    def __call__(s, side, up, ahead):
        side, up, ahead = np.broadcast_arrays(*(np.asarray(q, float) for q in (side, up, ahead)))
        return s.O + side[..., None] * s.S + up[..., None] * s.U + ahead[..., None] * s.F


HEAD, JAW = Way((.755, 1.815, 2.66), (-.33, .15, .94), 12), Way((.70, 1.05, 2.66), (-.30, .045, .95), 12)
KX, KA, KU = 1.62, 1.85, 1.62                                                               # how much larger than the horse's: across, along, up


def up_there(q):
    """The horse's beast -> on the claw."""
    q = np.asarray(q, float)
    return HEAD(q[..., 0] * KX, (q[..., 2] - 2.50) * KU, (-q[..., 1] - 1.75) * KA)


def horn(b, pts, r, joint, isl, n=14, sides=10, power=.8, tip=.05, tag="horn", raw=False, u=(0, 1), squash=1., root=1.):
    """A tusk, tooth or claw along points: thick at the foot, thin at the tip."""
    P = np.asarray(pts, float) if raw else spline(np.asarray(pts, float), b.R(n, 2) + 1)
    if raw:
        P = P[np.unique(np.round(np.linspace(0, len(P) - 1, b.R(n, 2) + 1)).astype(int))]
    a = np.linspace(0, 1, len(P))
    T = unit(np.gradient(P, axis=0))
    q = np.array([.21, .35, .91])
    U = unit(q - T * (T @ q)[:, None])
    S, m = np.cross(T, U), max(3, b.R(sides, 3)) + 1
    g = np.linspace(0, 2 * math.pi, m)
    R = r * np.maximum((1 - a) ** power, tip * (a < 1)) * (root + (1 - root) * ss(-.04, .10, a))
    Q = P[:, None] + (S[:, None] * np.cos(g)[None, :, None] * squash + U[:, None] * np.sin(g)[None, :, None]) * R[:, None, None]
    b.grid(Q, isl, joint, np.stack(np.meshgrid(u[0] + (u[1] - u[0]) * a, np.linspace(0, 1, m), indexing="ij"), -1), P, tag=tag)


def cross(b, a, c, n, r, joint, high=.012, tag="stitch"):
    """One stitch from a to c over a hide with the normal n."""
    n = unit(n)
    b.rope(np.array([a - n * .006, lerp(a, c, .28) + n * high, lerp(a, c, .72) + n * high, c - n * .006]), r, joint, "cord", 3, 150., tag, 2)


# ------------------------------------------------------------------------------------------------ patches
def edge(seed):
    r = np.random.default_rng(seed)
    a, p = r.uniform(.03, .09, 4), r.uniform(0, 6.28, 4)
    return lambda t: 1 + sum(a[k] * np.sin((k + 2) * t + p[k]) for k in range(4)) + .10 * np.abs(np.cos(2 * t + .3)) - .05


class Patch:
    """A piece of other hide sewn onto a sheet: c its middle (u, v), half its length and height in metres, how it is cut."""

    def __init__(s, skin, c, half, seed, isl, turn=0.):
        s.skin, s.c, s.half, s.cut, s.isl, s.turn, s.m = skin, c, half, edge(seed), isl, math.radians(turn), skin.metres(*c)

    def uv(s, x, y):
        q, p = math.cos(s.turn), math.sin(s.turn)
        return s.c[0] + (x * q - y * p) / s.m[0], s.c[1] + (x * p + y * q) / s.m[1]

    def far(s, u, v):
        """How far out a place lies: under 1 on the patch."""
        a, c = (u - s.c[0]) * s.m[0], (v - s.c[1]) * s.m[1]
        q, p = math.cos(s.turn), math.sin(s.turn)
        x, y = (a * q + c * p) / s.half[0], (-a * p + c * q) / s.half[1]
        return np.hypot(x, y) / s.cut(np.arctan2(y, x))

    def lay(s, b, d=.018, tag="patch"):
        from .t1_paint import PATCH
        cx, cy, rx, ry, *_ = PATCH[s.isl]
        w, h = b_size(s.isl)
        t, e = np.linspace(0, 2 * math.pi, b.R(20, 7) + 1), np.linspace(0, 1, b.R(3, 1) + 1)
        T, E = np.meshgrid(t, e, indexing="ij")
        x, y = np.cos(T) * E * s.cut(T), np.sin(T) * E * s.cut(T)
        U, V = s.uv(x * s.half[0], y * s.half[1])
        P = s.skin.at(U, V, d + (0, .004, .012, .020)[b.lod] - .010 * E ** 6)
        b.grid(P, s.isl, s.skin.w(U, V), np.stack([(cx + x * rx) / w, (cy + y * ry) / h], -1), tag=tag, up=s.skin.n(U, V))

    def sewn(s, b, r=.0085, gap=.040, step=.075):
        """Crossed stitches round it."""
        if b.lod > 1:
            return
        n = max(8, int(2 * math.pi * math.sqrt(s.half[0] * s.half[1]) / (step * (1, 1.7)[b.lod])))
        t = np.linspace(0, 2 * math.pi, n, endpoint=False)
        f = lambda t_, e: s.uv(np.cos(t_) * (s.half[0] * s.cut(t_) + e), np.sin(t_) * (s.half[1] * s.cut(t_) + e))
        for i in range(n):
            t0, t1 = t[i], t[i] + 2 * math.pi / n * .8
            for a, c, h in ((t0, t1, .014), (t1, t0, .022)):
                p, q = f(a, -gap), f(c, gap)
                w = s.skin.w(np.array([(p[0] + q[0]) / 2]), np.array([(p[1] + q[1]) / 2]))
                cross(b, s.skin.at(*p, .014)[()], s.skin.at(*q, .010)[()], s.skin.n(*p), r, np.repeat(w, 4, 0) if isinstance(w, np.ndarray) else w, h)


def b_size(isl):
    from .t1_paint import ATLAS
    return ATLAS["size"][isl][:2]


def hairy(b, skin, n, r, long, wide, du, dv, up, strips, where=None, box=(0, 1, 0, 1), bare=(), seg=2, droop=.25, twist=.5, tag="fur", tone=None):
    """Fur on a sheet; none on its bare patches, short where the tips would lie over them. long(u, v); strips: the two shades."""
    keep = lambda u, v: (1 if where is None else where(u, v)) * np.prod([ss(1.02, 1.16, p.far(u, v)) for p in bare], axis=0)
    u, v = skin.strew(n, r, keep, box)
    P, N, D = skin.at(u, v), skin.n(u, v), skin.flow(u, v, du(u, v) if callable(du) else du, dv(u, v) if callable(dv) else dv, up)
    L = (long(u, v) if callable(long) else long) * r.uniform(.75, 1.2, n)
    for p in bare:                                                                          # step back from a patch: no tip over it
        for f in (.5, 1.):
            q = P + D * (L * f)[:, None]
            m = skin.metres(*p.c)
            a, c = unit(skin._s(skin.P, p.c[0] + .02, p.c[1]) - skin._s(skin.P, p.c[0] - .02, p.c[1])), unit(skin._s(skin.P, p.c[0], p.c[1] + .02) - skin._s(skin.P, p.c[0], p.c[1] - .02))
            o = q - skin.at(*p.c)
            L = L * np.where(p.far(p.c[0] + o @ a / m[0], p.c[1] + o @ c / m[1]) < 1.0, .62, 1)
    w = skin.w(u, v)
    dark = r.random(n) < (.45 if tone is None else tone(u, v))
    for on, st in ((dark, strips[0]), (~dark, strips[1])):
        b.fur(P[on], N[on], D[on], L[on], wide, st, w[on] if isinstance(w, np.ndarray) else w, seg=seg, droop=droop, twist=twist, seed=int(r.integers(1 << 30)), tag=tag)


# ------------------------------------------------------------------------------------------------ the head on the claw
def head(b, L, r):
    F = face()
    S = Skin(up_there(F), UP, up_there(np.stack([0 * F[:, 0, 0], F[:, 40, 1] * .97 - .03 * 2., 0 * F[:, 0, 0] + 2.6], 1)))
    along = lambda s: np.asarray(s, float) * (BACK - 1) / (BACK + CAP - 1)
    on = lambda s, deg, d=0.: S.at(along(s), (np.asarray(deg, float) / 126 + 1) / 2, d)
    nr = lambda s, deg: S.n(along(s), (np.asarray(deg, float) / 126 + 1) / 2)
    S.lay(b, "face", 36, 26, 0., tag="skull", least=(9, 8))
    # the roof of its mouth, and the lip between that and the skin
    s, x = np.linspace(.02, 1., b.R(14, 5) + 1), np.linspace(-1, 1, b.R(8, 3) + 1)
    roof = lambda s_, x_: up_there(np.stack([FW(s_) * .86 * x_, FY(s_) + 0 * x_, FL(s_) - .004 + .070 * (1 - np.abs(x_) ** 2.4) * ss(1.02, .9, s_) + .004 * np.sin(s_ * 60) * (1 - x_ ** 2)], -1))
    A, B = np.meshgrid(s, x, indexing="ij")
    b.grid(roof(A.ravel(), B.ravel()).reshape(A.shape + (3,)), "palate", UP, None, tag="skull", up=np.broadcast_to(-HEAD.U, A.shape + (3,)))
    x = np.linspace(-1, 1, 2 * b.R(6, 2) + 1)
    e = (BACK - 1 + CAP * (1 - np.abs(x))) / (BACK + CAP - 1)
    A, B, q = S.at(e, np.where(x > 0, 1., 0.)), roof(0 * x + 1., x), np.linspace(0, 1, b.R(3, 1) + 1)
    P = A[:, None] * (1 - q)[None, :, None] + B[:, None] * q[None, :, None] + (HEAD.F * .035 - HEAD.U * .012) * (np.sin(np.pi * q)[None, :] * (1 - x ** 4)[:, None])[..., None]
    b.grid(P, "face", UP, np.stack([np.broadcast_to(.955 + .03 * q[None], P.shape[:2]), np.broadcast_to((.80 + .06 * np.abs(x))[:, None], P.shape[:2])], -1), tag="skull", up=np.broadcast_to(HEAD.F - HEAD.U * .5, P.shape))
    if b.lod < 3:
        for e, q in ((1., 1.), (0., -1.)):
            b.grid(np.stack([S.at(along(s), e), roof(s, 0 * s + q)], 1), "palate", UP, np.stack([np.stack([s, 0 * s + .02], 1), np.stack([s, 0 * s + .16], 1)], 1), tag="skull", up=np.broadcast_to(-HEAD.U + HEAD.S * q * .3, (len(s), 2, 3)))
    # its nape is closed with hide
    c = S.at(0., np.linspace(0, 1, b.R(20, 6) + 1))
    m = c.mean(0) - HEAD.F * .10
    b.grid(np.stack([lerp(c, m, q) - HEAD.F * .06 * math.sin(q * 1.5) for q in (0, .5, 1)], 1), "hide", UP, None, tag="skull", up=np.broadcast_to(-HEAD.F, (len(c), 3, 3)))
    # both great fangs, the teeth behind them, the small ones in front
    for sx in (1, -1):
        z0, y0, x0, k = 2.615, float(FY(.845)), sx * .130, 1. if sx > 0 else .86
        horn(b, up_there([(x0, y0, z0), (x0 + sx * .034, y0 - .036, z0 - .10 * k), (x0 + sx * .042, y0 - .028, z0 - .22 * k), (x0 + sx * .022, y0 + .022, z0 - .345 * k)]), .062, UP, "fang", 14, 10, tag="teeth")
        for i in range(6 if b.lod < 3 else 0):
            u = .70 - i * .088
            a, t = float(FW(u)) * .88, (.098, .078, .102, .070, .088, .060)[i] * (1.1 if (i + (sx > 0)) % 2 else .86)
            horn(b, up_there([(sx * a, FY(u), FL(u) + .020), (sx * a * 1.06, FY(u) - .006, FL(u) - t * .5), (sx * a * 1.03, FY(u) + .010, FL(u) - t)]), .040, UP, "tooth", 4, 6, tag="teeth")
        # somebody sewed its eyes shut
        for i in range(4 if b.lod < 2 else 0):
            u, w, t = .352 + i * .047, (8, 11, 12, 9)[i], (-.010, .006, -.004, .012)[i]
            cross(b, on(u - t, sx * (EYE(u) - w)), on(u + t, sx * (EYE(u) + w)), nr(u, sx * EYE(u)), .0105, UP, .020)
    for i, x_ in enumerate((-.078, -.028, .026, .076) if b.lod < 3 else ()):
        horn(b, up_there([(x_, -2.268, 2.60), (x_ * 1.06, -2.296, 2.540), (x_ * 1.06, -2.284, 2.478 + .016 * (i % 2))]), .031, UP, "tooth", 5, 7, tag="teeth")
    # the hole the needle left: the skin stands up round it
    h0, h1, hr = HOLE
    c, n = on(h0, h1), nr(h0, h1)
    t = unit(np.cross(n, HEAD.S))
    q = np.cross(n, t)
    a = np.linspace(0, 2 * math.pi, b.R(20, 6) + 1)
    ring = lambda rr, up: c + (t * np.cos(a)[:, None] * 1.12 + q * np.sin(a)[:, None]) * (rr * (1 + .13 * np.sin(a * 5 + 1) + .07 * np.sin(a * 3)))[:, None] + n * np.asarray(up)[:, None]
    k = hr * KX
    if b.lod < 3:
        P = np.stack([ring(k * 2.0, 0 * a - .004), ring(k * 1.35, .017 + .008 * np.sin(a * 7)), ring(k * .98, .020 + .010 * np.sin(a * 7)), ring(k * .80, 0 * a + .003), ring(0 * k + .001, 0 * a + .002)], 1)
        b.grid(P, "hole", UP, np.stack([np.stack([.5 + .5 * np.cos(a) * e, .5 + .5 * np.sin(a) * e], 1) for e in (.98, .72, .52, .36, 0.)], 1), tag="hole", up=np.broadcast_to(n, P.shape))
    # ears: the left one whole, of the right one only the lower half is left
    for sx in (1, -1):
        root, out = on(.115, sx * 58), unit(nr(.10, sx * 52) * .8 + HEAD.U * .55 + HEAD.S * sx * .35 - HEAD.F * .50)
        flat = unit(np.cross(out, HEAD.F * .75 + HEAD.S * sx * .65))                          # it opens ahead and to the side
        deep = np.cross(flat, out)
        deep = deep * np.sign(deep @ (HEAD.F + HEAD.S * sx))
        e, x_ = np.linspace(0, 1, b.R(9, 3) + 1), np.linspace(-1, 1, b.R(6, 2) + 1)
        long, w = (.37, curve([0, .25, .55, .8, 1], [.085, .135, .120, .066, .004])) if sx > 0 else (.225, curve([0, .4, .8, 1], [.085, .135, .118, .085]))
        end = 1 + (0 * x_ if sx > 0 else .16 * np.sin(x_ * 7 + .6) - .10 * x_)
        P = np.stack([root - out * .03 + out * (long * e * z_)[:, None] + flat * (w(e) * q_)[:, None] - deep * (.055 * (1 - q_ * q_) * np.sin(math.pi * np.clip(e * .8 + .15, 0, 1)) - .10 * e ** 2 * (sx > 0))[:, None] for q_, z_ in zip(x_, end)], 1)
        b.grid(P, "ear", UP, np.stack(np.meshgrid(e, (x_ + 1) / 2, indexing="ij"), -1), tag="ear", up=np.broadcast_to(deep, P.shape))
        if b.lod < 3:
            b.grid(P - deep * .007, "hide", UP, np.stack(np.meshgrid(.1 + .3 * e, .2 + .2 * (x_ + 1) / 2, indexing="ij"), -1), tag="ear", up=np.broadcast_to(-deep, P.shape))
        n = 60
        i, q_ = r.uniform(.05, .92, n), r.uniform(-1, 1, n)
        R_ = root - out * .03 + out * (long * i)[:, None] + flat * (w(i) * q_)[:, None] - deep * (.055 * (1 - q_ * q_) * np.sin(math.pi * np.clip(i * .8 + .15, 0, 1)) - .10 * i ** 2 * (sx > 0) + .010)[:, None]
        b.fur(R_, np.broadcast_to(-deep, R_.shape), unit(out * .9 + flat * q_[:, None] * .55 - deep * .2), r.uniform(.07, .13, n), .066, DARK + MID[:2], UP, seed=5, droop=.05, tag="ear")
    # short fur on the brow and the cheeks, long over the eyes, and a wild ruff that falls back over the claw
    deg = lambda v: np.abs(v * 252 - 126)
    grows = lambda u, v: (lambda a: (ss(.30, .22, a) + .8 * ss(.50, .40, a) * ss(84, 100, deg(v)) + .34 * ss(.48, .40, a) * ss(34, 22, deg(v))) * (1 - np.clip(1.6 * G(a, .425, .060) * G(deg(v), 62, 21), 0, 1)) * ss(.075, .115, np.hypot((a - h0) * 1.0, (v * 252 - 126 - h1) / 126 * .42)))(u * (BACK + CAP - 1) / (BACK - 1))
    hairy(b, S, 400, r, lambda u, v: lerp(.062, .21, ss(.30, .06, u)), .080, -1, lambda u, v: (v - .5) * 1.8, .24, (DARK, MID), grows, (0, .55, .05, .95), tag="face fur")
    for sx in (1, -1):
        n = 44
        a = r.uniform(24, 86, n)
        u = .285 - .0015 * (a - 28) + r.uniform(-.035, .015, n)
        b.fur(on(u, sx * a), nr(u, sx * a), unit(nr(u, sx * a) * .8 - HEAD.F * .55 + HEAD.S * sx * .5), r.uniform(.09, .17, n), .062, MID, UP, seed=8 + sx, droop=.3, tag="face fur")
    for k_, (s0, n, long, lean, st) in enumerate(((.10, 80, .30, .75, DARK), (.045, 82, .38, .55, MID), (.0, 90, .46, .36, DARK), (.0, 44, .50, .62, LONG))):
        a = r.uniform(-126, 126, n)
        u = np.clip(s0 + r.uniform(-.02, .05, n), 0, 1)
        N = nr(u, a)
        b.fur(on(u, a), N, unit(N * lean - HEAD.F * 1. + r.normal(0, .12, (n, 3))), long * r.uniform(.72, 1.18, n) * lerp(1., .72, ss(70, 126, np.abs(a))), .125, st, UP, {UP: .45, LOW: .55}, seg=3, droop=.62, seed=20 + k_, tag="ruff")
    # and under its nape the skin still holds on to the claw, torn: nobody looks through between the two
    T, e, q = L.palm["L"], np.linspace(0, 1, b.R(10, 4) + 1), np.linspace(0, 1, b.R(3, 2) + 1)
    A, B = lerp(S.at(.02, 0.), S.at(.02, 1.), e[:, None]) + HEAD.U * (.05 + .16 * np.sin(np.pi * e))[:, None], T.at(.15, lerp(122., -4., e), .004)
    P = A[:, None] * (1 - q)[None, :, None] + B[:, None] * q[None, :, None] - HEAD.F * (.07 * np.sin(np.pi * q))[None, :, None]
    b.grid(P, "hide", np.tile(b.w(UP)[None] * (1 - q)[:, None] + b.w(LOW)[None] * q[:, None], (len(e), 1)), np.stack(np.meshgrid(q, e, indexing="ij"), -1).swapaxes(0, 1), tag="ruff", up=np.broadcast_to(-HEAD.F, P.shape))
    n = 50
    e = r.uniform(0, 1, n)
    P = lerp(on(.03, -122.), on(.03, 122.), e[:, None]) - HEAD.F * .04 - HEAD.U * (.00 + .03 * np.sin(np.pi * e))[:, None]
    b.fur(P, np.broadcast_to(-HEAD.F, (n, 3)), unit(-HEAD.U * 1. - HEAD.F * r.uniform(.15, .8, n)[:, None] + HEAD.S * ((e - .5) * .5)[:, None]), r.uniform(.24, .38, n), .125, DARK + MID[:1], UP, {UP: .35, LOW: .65}, seg=2, droop=.3, seed=31, tag="ruff")
    return S


def taut(rows, d):
    """A rope drawn tight round what lies inside: the points (n, 2) of a cut -> the way round it, d further out."""
    Q = np.unique(np.round(rows, 4), axis=0)
    def half(P):
        h = []
        for p in P:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (p[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (p[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(p)
        return h[:-1]
    H = np.array(half(Q) + half(Q[::-1]))
    H = np.vstack([H, H[:1]])
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(H, axis=0), axis=1))]
    x = np.linspace(0, l[-1], 121)
    H = np.stack([np.interp(x, l, H[:, k]) for k in (0, 1)], 1)[:-1]
    for _ in range(6):                                                                      # a rope doesn't bend like a wire
        H = (np.roll(H, 1, 0) + 2 * H + np.roll(H, -1, 0)) / 4
    o = np.roll(H, -1, 0) - np.roll(H, 1, 0)
    o = np.stack([o[:, 1], -o[:, 0]], 1) / np.linalg.norm(o, axis=1, keepdims=True)
    o = o * np.sign((o * (H - H.mean(0))).sum())
    H = H + o * d
    return np.vstack([H, H[:1]])


MANDIBLE = [(0, .0, 1.0), (.135, .0, .975), (.250, .005, .860), (.320, .010, .660), (.372, .015, .420), (.415, .035, .210), (.442, .130, .040), (.450, .300, -.050), (.440, .470, -.090)]      # across, up, ahead: half of the jawbone from the chin to its hinge
TUSK = [(.228, .02, .900), (.320, .035, 1.035), (.430, .130, 1.140), (.500, .340, 1.180), (.505, .610, 1.120), (.455, .840, 1.000), (.420, .930, .930)]


def jaw(b, L, r):
    pts = spline([(-x, u, a) for x, u, a in MANDIBLE[:0:-1]] + MANDIBLE, 121) * [1, 1, .97]
    C = JAW(*pts.T)
    t = np.linspace(-1, 1, 121)
    T = unit(np.gradient(C, axis=0))
    out = pts * [1, 0, 1] - [0, 0, .30]
    O = unit(JAW(out[:, 0], 0 * t, out[:, 2]) - JAW.O)
    O = unit(O - T * (O * T).sum(1, keepdims=True))
    H = np.cross(T, O)
    e = np.abs(t)
    high = np.interp(e, [0, .10, .28, .52, .66, .78, .93, 1.], [.074, .066, .064, .078, .104, .098, .070, .040]) + .004 * np.sin(t * 43)
    wide = np.interp(e, [0, .15, .30, .60, .80, 1.], [.064, .050, .042, .040, .036, .040])
    k = np.unique(np.round(np.linspace(0, 120, b.R(34, 14) + 1)).astype(int))
    g = np.linspace(0, 2 * math.pi, b.R(10, 4) + 1)
    c, s = np.cos(g), np.sin(g)
    V = C[k][:, None] + H[k][:, None] * (high[k][:, None] * np.sign(s) * np.abs(s) ** .8)[..., None] + O[k][:, None] * (wide[k][:, None] * np.sign(c) * np.abs(c) ** .8)[..., None]
    for q in (0, -1):
        V[q] = C[k][q] + (V[q] - C[k][q]) * .2
    b.grid(V, "jaw", LOW, None, C[k], tag="jaw")
    top = H * np.sign((H * JAW.U).sum(1, keepdims=True) + 1e-9)
    for sx in (1, -1):
        P = JAW(*(np.array(TUSK) * [sx, 1, .97]).T)
        q = spline(P, 61)
        horn(b, q, .088, LOW, "tusk" if sx > 0 else "stump", 18, 10, .62, tag="tusk", raw=True, root=.45)
        if sx < 0 and b.lod < 3:                                                            # this one cracked: held together with a clamp of scrap iron
            for u0, u1 in ((20, 25), (28, 31)):
                m = np.array([u0, u0 + .01, (u0 + u1) / 2, u1 - .01, u1])
                c_ = np.stack([np.interp(m, np.arange(61), q[:, d]) for d in range(3)], 1)
                rr = .088 * (1 - m / 60) ** .62 + np.array([-.004, .011, .012, .011, -.004])
                b.limb(c_, lambda a_: np.interp(a_, np.linspace(0, 1, 5), rr), "iron", LOW, 10, up=Z, tag="clamp")
        tn = unit(q[2] - q[0])
        a = unit(np.cross(tn, Y))
        c_ = np.cross(tn, a)
        m = np.linspace(0, 5 * math.pi, 18)
        if b.lod < 2:                                                                       # wound round where the tusk comes out of the bone
            b.rope(q[4] + (a * np.cos(m)[:, None] + c_ * np.sin(m)[:, None]) * .096 + tn * ((m / m[-1] - .5) * .066)[:, None], .0150, LOW, sides=4, tag="lash", least=8)
        for i, v in enumerate((.30, .38, .46, .54, .62) if b.lod < 3 else ()):              # the grinders
            j = int(60 + v * 60) if sx > 0 else int(60 - v * 60)
            h = (.115, .092, .120, .098, .080)[i]
            p = C[j] + top[j] * (high[j] - .012)
            horn(b, [p, p + top[j] * h * .55 + O[j] * .008, p + top[j] * h - JAW.F * .016], .044, LOW, "tooth", 4, 6, tag="jaw")
    for i, v in enumerate((-.115, -.038, .042, .112) if b.lod < 3 else ()):
        j = int(60 + v * 60)
        p = C[j] + top[j] * (high[j] - .012)
        horn(b, [p, p + top[j] * .045 + O[j] * .014, p + top[j] * (.112, .086, .096, .118)[i] + O[j] * .006], .038, LOW, "tooth", 5, 7, tag="jaw")
    # what holds it: ropes round jaw and wrist, and a sling the lower finger lies in
    if b.lod < 3:
        q = np.vstack([L.f.of("claw_3_L"), V.reshape(-1, 3)]) - JAW.O
        q = np.stack([q @ JAW.S, q @ JAW.U, q @ JAW.F], 1)
        for a_, slant in ((.005, .03), (.055, -.02), (.150, .02)):
            H_ = taut(q[np.abs(q[:, 2] - a_) < .045][:, :2], .024)[::10]
            b.rope(JAW(H_[:, 0], H_[:, 1], a_ + slant * np.sin(np.arctan2(H_[:, 1] - .3, H_[:, 0]) * 2)), .0200, LOW, sides=4, tag="rope", least=9, close=True)
        F = L.finger["L"][1][1]
        for a_, v in ((.50, .47), (.68, .37), (.84, .26)):
            i, j = int(60 + v * 60), int(60 - v * 60)
            mid = JAW(0., .0, a_)
            h = float((mid - F.a) @ F.t)
            low = F.at(np.clip(h, 0, .48), np.linspace(-46, 46, 5), .022)
            low = low if low[0] @ JAW.S > low[-1] @ JAW.S else low[::-1]
            b.rope(spline(np.vstack([C[i] + top[i] * high[i], low, C[j] + top[j] * high[j]]), 11), .0145, LOW, sides=4, tag="rope", least=5)
            for k_ in (i, j) if b.lod < 2 else ():
                q = np.linspace(0, 4 * math.pi, 15)
                b.rope(C[k_] + (top[k_] * np.cos(q)[:, None] * (high[k_] + .012) + O[k_] * np.sin(q)[:, None] * (wide[k_] + .012)) + T[k_] * ((q / q[-1] - .5) * .034)[:, None], .0125, LOW, sides=4, tag="lash", least=6)
    return C


def toy(b, c, string, joint):
    """A hand long, carved from one piece of red wood: a scorpion, of course."""
    b.rope(np.array([string, lerp(string, c, .5) + [.004, 0, .003], c + [0, .012, 0]]), .0070, joint, "cord", 4, 150., "toy")
    M = np.stack([unit([.25, .10, -1]), unit([.35, -1, 0]), unit([1, .3, .25])])               # along it (head down), out of its back, across
    M[0], M[2] = unit([.10, -1., .12]), unit([.35, .08, 1.])
    M[1] = np.cross(M[0], M[2])
    q = lambda *v: c + 1.9 * (v[0] * M[0] + v[1] * M[1] + v[2] * M[2])
    def wood(pts, r, n=5, sides=6, tag="toy"):
        P = spline([q(*v) for v in pts], b.R(n, 2) + 1)
        rr = np.interp(np.linspace(0, 1, len(P)), np.linspace(0, 1, len(r)), r)
        b.limb(P, lambda a: rr * 1.9, "toy", joint, sides, tag=tag)
    wood([(-.012, 0, 0), (0, 0, 0), (.045, .004, 0), (.075, 0, 0), (.088, 0, 0)], (.004, .017, .021, .015, .004), 8, 8)
    wood([(.005, .004, 0), (-.030, .012, 0), (-.050, .040, 0), (-.034, .066, 0), (-.006, .068, 0), (.006, .054, 0)], (.011, .010, .010, .009, .010, .002), 10)
    for s in (1, -1):
        wood([(.070, 0, s * .010), (.086, 0, s * .034), (.112, .002, s * .036)], (.007, .006, .010), 4)
        wood([(.110, .002, s * .036), (.126, .002, s * .042), (.144, .002, s * .034)], (.012, .012, .002), 3)
        for i in range(4):
            wood([(.012 + .017 * i, 0, s * .014), (.010 + .019 * i, .012, s * .040), (.006 + .022 * i, -.016, s * .056)], (.0050, .0045, .0030), 3, 5)


# ------------------------------------------------------------------------------------------------ claws and arms
def sleeve(T, j, h0, h1, phi0, phi1, W=None):
    """A sheet on a round piece of the animal: u along it, v round it."""
    h, p = np.linspace(h0, h1, 25), np.linspace(phi0, phi1, 61)
    H, P = np.meshgrid(h, p, indexing="ij")
    if phi1 - phi0 == 360:
        LAID.setdefault("round", []).append((j, T, h0, h1))
    return Skin(T.at(H, P), j if W is None else np.repeat(W(h)[:, None], 61, 1), T.a + T.t * h[:, None])


def claws(b, L, r):
    # left: under the ruff the beast's own neck hide, pulled over the claw like a mitten
    T = L.palm["L"]
    S = sleeve(T, LOW, -.02, .43, -180, 180)
    S.lay(b, "hide", 8, 26, .012, tag="hide", least=(2, 7))
    hairy(b, S, 215, r, .27, .152, -1, 0, .30, (DARK, MID), box=(.05, .97, 0, 1), droop=.35, tag="hide")
    n = 56                                                                                  # its hem: turned over, the fur falls ahead over the scorpion's shell
    v = r.random(n)
    b.fur(S.at(0 * v + .97, v, .012), S.n(0 * v + .97, v), S.flow(0 * v + .95, v, 1, 0, .45), r.uniform(.08, .15, n), .100, DARK + MID[:2], LOW, seed=41, droop=.15, tag="hide")
    T = L.palm["R"]
    S = sleeve(T, "claw_3_R", -.02, .45, -180, 180)
    dark = Patch(S, (.55, .56), (.150, .165), 6, "quiltpatch", 12)
    S.lay(b, "hide", 8, 26, .012, tag="hide", least=(2, 7))
    dark.lay(b)
    dark.sewn(b, step=.115)
    hairy(b, S, 210, r, lambda u, v: .22 * ss(1.05, .7, u) + .07, .150, 1, 0, .30, (DARK, MID), bare=(dark,), droop=.30, seg=2, tag="hide")
    # right: the paw it struck with; its claws lie over the scorpion's own knuckles
    for i, (p, long, h) in enumerate(((-78, .26, .37), (-44, .32, .40), (-8, .34, .41), (28, .33, .40), (64, .28, .38))):
        c, o, up, side = T.on(h, p)
        horn(b, [c - up * .10 + o * .005, c + o * .075 + up * .02, c + o * .095 + up * long * .55, c + o * .020 + up * long], .066, "claw_3_R", "claw", 9, 8, .75, tag="paw", squash=.72)
        n = 9
        a = r.uniform(-1, 1, n)
        b.fur(c - up * .06 + o * .055 + side * (a * .05)[:, None], np.broadcast_to(o, (n, 3)), unit(up * 1. + o * .25 + side * (a * .5)[:, None]), r.uniform(.10, .16, n), .070, DARK, "claw_3_R", seed=60 + i, droop=.1, tag="paw")
    if b.lod < 2:
        q = np.linspace(0, 360, 21)
        for h, d in ((.045, .040), (.085, .046), (.125, .040)):
            b.rope(T.at(h + .012 * np.sin(np.radians(q * 2)), q, d), .0185, "claw_3_R", sides=4, tag="rope", least=12, close=True)
    for k, s in (("L", 1), ("R", -1)):
        j, T = L.arm[k][1]
        S = sleeve(T, j, .03, T.L - .02, -180, 180)
        if k == "L":
            S.lay(b, "hide", 6, 20, .010, tag="arm", least=(2, 6))
            hairy(b, S, 140, r, .21, .122, -1, 0, .30, (DARK, MID), droop=.35, tag="arm")
        else:                                                                               # the right arm got the quilt
            S.lay(b, "quilt", 8, 22, .016, lambda u, v: np.stack([np.abs(v * 2 - 1) * .8, u * .42], -1), "arm", least=(2, 6))
            n = 44
            v = np.linspace(0, 1, n)
            b.fur(S.at(0 * v + .96, v, .012), S.n(0 * v + .96, v), S.flow(0 * v + .9, v, 1, 0, .4), r.uniform(.08, .14, n), .085, PALE + MID[:1], j, seed=71, tag="arm")
        if b.lod < 2:
            q = np.linspace(0, 360, 19)
            for h in ((.07, .32) if k == "R" else (.09, .30)):
                b.rope(T.at(h + .010 * np.sin(np.radians(q * 2 + 60)), q, .030), .0165, j, sides=4, tag="rope", least=10, close=True)
        j, T = L.arm[k][0]
        S = sleeve(T, j, .30, T.L - .03, -95, 95)
        n = 60 if k == "L" else 34
        hairy(b, S, n, r, .17, .105, 1, 0, .35, (DARK, MID), droop=.35, tag="arm")


# ------------------------------------------------------------------------------------------------ the tail: quilt, and the beast's ribs tied round it
class Tail:
    """The tail from the rump to the bulb as one sheet: s along it in metres, phi round it (0 on its back), and the shares of the joints there."""

    def __init__(s, b, L):
        s.L, s.b = L, b
        s.start = np.r_[0, np.cumsum([T.L for _, T in L.neck])]
        s.k, s.f = [], []
        for k in range(6):
            for f in (-.02, .20, .40, .60, .80) + ((1.02,) if k == 5 else ()):
                s.k.append(k), s.f.append(f)
        s.s = np.array([s.start[k] + f * L.neck[k][1].L for k, f in zip(s.k, s.f)])
        s.W = np.array([s.share(k, f) for k, f in zip(s.k, s.f)])

    def share(s, k, f):
        mine = float(np.interp(f, [-.02, .22, .5, .8, 1.02], [.5, .92, 1., .95, .5]))
        o = (NECK[k - 1] if k else "pelvis") if f < .5 else (NECK[k + 1] if k < 5 else "sting")
        return s.b.w({NECK[k]: mine, o: 1 - mine})

    def place(s, k, f):
        return s.start[k] + f * s.L.neck[k][1].L

    def _i(s, x):
        x = np.clip(np.asarray(x, float), s.s[0], s.s[-1])
        i = np.clip(np.searchsorted(s.s, x, side="right") - 1, 0, len(s.s) - 2)
        return i, (x - s.s[i]) / (s.s[i + 1] - s.s[i])

    def at(s, x, phi, d=0.):
        x, phi, d = np.broadcast_arrays(*(np.asarray(q, float) for q in (x, phi, d)))
        i, t = s._i(x)
        out = np.zeros(x.shape + (3,))
        for n in range(len(s.s)):
            T, h = s.L.neck[s.k[n]][1], s.f[n] * s.L.neck[s.k[n]][1].L
            P = T.at(h, phi, d)
            out += P * np.where(i == n, 1 - t, np.where(i == n - 1, t, 0))[..., None]
        return out

    def w(s, x):
        i, t = s._i(np.asarray(x, float).ravel())
        return s.W[i] * (1 - t)[:, None] + s.W[i + 1] * t[:, None]

    def skin(s, x0, x1, p0, p1, d=0., n=61, m=61):
        x, p = np.linspace(x0, x1, n), np.linspace(p0, p1, m)
        P = s.at(x[:, None], p[None], d)
        mid = s.at(x[:, None], np.linspace(-180, 180, 25)[None]).mean(1)
        return Skin(P, np.repeat(s.w(x)[:, None], m, 1), mid)


#        joint, share of it, how far it stands off, how far it opens, where it ends (degrees), shut (1) or open (0), how far it slopes, radius
RIBS = ((1, .16, .050, .36, 112, .00, .20, .046), (1, .66, .050, .37, 122, .10, .20, .048), (2, .10, .050, .33, 132, .25, .18, .047), (3, .06, .048, .24, 143, .55, .16, .045),
        (3, .56, .046, .18, 148, .8, .15, .041), (4, .06, .044, .14, 150, .9, .13, .038), (4, .48, .042, .10, 152, 1., .12, .035), (4, .90, .040, .08, 153, 1., .10, .032), (5, .36, .038, .06, 154, 1., .09, .029))


def tail(b, L, r):
    A = Tail(b, L)
    # the quilt, charred cloth in diamonds, from the rump up to the bulb; from the fifth piece on it is hide
    hi = end = A.s[-1]
    S = A.skin(A.s[0], hi, -180, 180)
    rows = np.array([(q - A.s[0]) / (hi - A.s[0]) for q in (np.sort(np.r_[A.s, (A.s[1:] + A.s[:-1]) / 2]) if b.lod == 0 else A.s if b.lod == 1 else A.s[::2] if b.lod == 2 else A.s[::3]) if q < hi - .02] + [1.])
    S.lay(b, "quilt", rows, 18, .012, lambda u, v: np.stack([np.abs(v * 2 - 1), np.abs(((u * (hi - A.s[0]) / 1.05) + 1) % 2 - 1)], -1), "quilt", least=(6, 6))
    # the beast's mane: from the middle of the tail up over the bulb's root, black, and standing
    M = A.skin(A.place(3, .62), end, -44, 44)
    n = 300
    u, v = M.strew(n, r)
    x = u
    b.fur(M.at(u, v, .015), np.broadcast_to(X, (n, 3)) * np.sign(v - .5)[:, None] + M.n(u, v) * .5, unit(M.n(u, v) * 1. - M.flow(u, v, 1, 0, 0) * r.uniform(.25, .85, n)[:, None] + r.normal(0, .12, (n, 3))),
          (.17 + .27 * np.sin(np.pi * np.clip(x * .80 + .14, 0, 1)) ** .8) * r.uniform(.70, 1.15, n), .118, LONG + DARK[:1], M.w(u, v), seg=3, droop=.10, twist=.9, taper=.35, seed=80, tag="mane")
    # its ribs, in pairs, each tied on; the largest at the root stand open like the wreck of a ship
    heads = []
    for i, (k, f, off, more, last, shut, slope, rad) in enumerate(RIBS):
        j, T = L.neck[k]
        s0 = A.place(k, f)
        for sd in (1, -1):
            broken = (i, sd) in ((1, 1), (5, -1))
            a = np.linspace(0, 1, (b.R(11, 4) if b.lod < 3 else 3) + 1) * (.52 if broken else 1)
            phi = 15 + (last - 15) * a
            d = off + more * ((1 - shut) * a ** 1.25 + shut * np.sin(np.pi * np.clip(a * .92, 0, 1)))
            P = T.at(f * T.L - slope * a ** 1.3, sd * phi, d)
            w = r.uniform(.94, 1.08)
            R_ = lambda q: rad * w * np.interp(q * (.52 if broken else 1), [0, .04, .10, .5, .8, .97, 1.], [.75, 1.25, .92, 1.05, .82, .62, .30])
            b.limb(P, R_, f"rib{(i + (sd > 0)) % 2}", j, 6 if i > 3 else 7, squash=.62, up=T.t, tag="rib")
            if broken and b.lod < 2:                                                        # snapped off: splinters
                tn, e = unit(P[-1] - P[-2]), P[-1]
                for q in range(5):
                    o = unit(np.cross(tn, [.3, .8, .1])) * math.cos(q * 1.05) * .6 + unit(np.cross(tn, np.cross(tn, [.3, .8, .1]))) * math.sin(q * 1.05)
                    horn(b, [e - tn * .03 + o * rad * .55, e + tn * (.035 + .030 * (q % 3)) + o * rad * .45], .016, j, "tooth", 2, 4, tag="rib")
            if b.lod < 2:                                                                   # tied down twice on each side
                for e, turns in ((.12, 2.5), (.45, 2)) if i < 4 and not broken and b.lod == 0 else ((.12, 2.5),):
                    n = np.interp(e, a, np.arange(len(a)))
                    c = np.array([np.interp(n, np.arange(len(a)), P[:, q]) for q in range(3)])
                    q = min(int(n), len(a) - 2)
                    tn = unit(P[q + 1] - P[q])
                    o = unit(np.cross(tn, T.t))
                    m = np.linspace(0, 2 * math.pi * turns, int(5.7 * turns) + 1)
                    b.rope(c + (T.t * np.cos(m)[:, None] * rad * 1.22 + o * np.sin(m)[:, None] * rad * .90) + tn * ((m / m[-1] - .5) * .020 * turns)[:, None], .0110, j, sides=4, tag="lash", least=6)
        heads.append(s0)
        if b.lod < 2 or b.lod == 2 and i % 2 == 0:                                          # the rope they hang on goes right round
            q = np.linspace(0, 360, 18)
            for e in ((-.012, .014) if b.lod < 2 and i < 3 else (0.,)):
                x = s0 + e + .010 * np.sin(np.radians(q * 3 + 40 * i)) - .035
                b.rope(A.at(x, q, .030), .0170, A.w(x), sides=4, tag="rope", least=9, close=True)
    # the brand of whoever hunts here, burnt into a pale hide, sewn over the back of the tail: the one thing the rider's friends see from behind
    B = A.skin(A.place(2, .12), A.place(3, .02), -100, 100)
    brand = Patch(B, (.52, .5), (.205, .235), 1, "brand", 0)
    brand.lay(b, .024)
    brand.sewn(b, .0105, .044, .108)
    # laced up like a corset over the rest
    if b.lod < 3:
        for i, (x0, x1) in enumerate(zip(heads, heads[1:])):
            if i == 2 or i > 5:
                continue
            for sd in (1, -1):
                q = np.linspace(0, 1, 7)
                x, p = lerp(x0, x1, q), sd * 24 * (1 - 2 * q)
                b.rope(A.at(x, p, .050 + .022 * np.sin(q * np.pi) + (.018 if sd > 0 else 0)), .0150, A.w(x), sides=4, tag="lace", least=3)
    # round the bulb's root a string of teeth, one for each that came too near
    j, T = L.neck[5]
    if b.lod < 3:
        q = np.linspace(0, 360, 21)
        for e in (.95, 1.03):
            x = A.place(5, e)
            b.rope(A.at(0 * q + x, q, .040), .0180, A.w(0 * q + x), sides=4, tag="rope", least=10, close=True)
        for i, p in enumerate(np.arange(-150, 151, 30.)):
            if abs(p) < 20:
                continue
            c = T.at(T.L * 1.0, p, .050)
            o = T.way(p)
            long = (.17, .12, .20, .14)[i % 4]
            horn(b, [c - T.t * .03, c + T.t * long * .45 + o * .045, c + T.t * long + o * .030], .034, "sting", "tooth", 4, 6, tag="string", squash=.8)
    # rattles of small bones under the lowest ribs
    for (i, sd, e), n in (((0, 1, .93), 4), ((2, -1, .95), 3)):
        k, f, off, more, last, shut, slope, rad = RIBS[i]
        j, T = L.neck[k]
        c = T.at(f * T.L - slope * e ** 1.3, sd * (15 + (last - 15) * e), off + more * ((1 - shut) * e ** 1.25 + shut * math.sin(math.pi * e * .92)))
        rattle(b, c, j, n, r)
    return A


def bone(b, a, c, r, joint, tag="rattle"):
    """A small long bone with knobs at both ends."""
    a, c = np.asarray(a, float), np.asarray(c, float)
    t = np.linspace(0, 1, b.R(6, 2) + 1)
    b.limb(a + (c - a) * t[:, None], lambda q: r * (.72 + .55 * np.abs(2 * q - 1) ** 3 - .75 * (np.abs(2 * q - 1) > .99)), "bit", joint, 6, up=Z, tag=tag)


def rattle(b, c, joint, n, r, size=1.):
    if b.lod > 2:
        return
    m = np.linspace(0, 4 * math.pi, 15)
    if b.lod < 2:
        b.rope(c + (X * np.cos(m)[:, None] + Z * np.sin(m)[:, None]) * .034 + Y * ((m / m[-1] - .5) * .03)[:, None], .0085, joint, "cord", 4, 150., "rattle", 8)
    for i in range(n):
        o = np.array([math.cos(i * 2.2), 0, math.sin(i * 2.2)]) * .030
        long = (.21, .27, .17, .23)[i % 4] * size
        a = c + o + [0, -.01, 0]
        bone(b, a, a + [o[0] * 1.3, -long, o[2] * 1.3], (.0165, .019, .0145, .017)[i % 4], joint)


# ------------------------------------------------------------------------------------------------ back, head, legs
def back(b, L, r):
    names = ["pelvis", "spine_001", "spine_002", "tail_001"]
    z, q = np.linspace(-.64, -1.52, 31), np.linspace(-1, 1, 41)
    half = np.interp(z, [-1.52, -1.35, -1.2, -.9, -.75, -.6], [.27, .35, .41, .46, .54, .60])
    P = L.back.at(half[:, None] * q[None], z[:, None])
    W = L.f.skin(P[::2, ::4], names).reshape(16, 11, -1)
    S = Skin(P, W, Y)
    S.W = _finer(W, 31, 41)
    dark, raw = Patch(S, (.46, .27), (.150, .130), 2, "dark", 20), Patch(S, (.64, .74), (.125, .115), 5, "quiltpatch", -30)
    S.lay(b, "hide", 14, 14, .020, tag="hide", least=(3, 4))
    for p in (dark, raw):
        p.lay(b, .028)
        p.sewn(b, step=.115)
    hairy(b, S, 480, r, lambda u, v: .175 + .08 * ss(.1, .5, u), .132, .9, lambda u, v: (v - .5) * 2.2, .34, (DARK, MID), box=(.03, 1, 0, 1), bare=(dark, raw), droop=.25, tag="hide")
    for row, (n, long, st) in enumerate(((95, .30, DARK), (95, .24, PALE + MID[:2]))):       # its hem, long over the hips, the pale under-wool showing
        e = np.sort(r.uniform(0, 1, n))
        u, v = np.where(e < .42, e / .42, np.where(e > .58, (1 - e) / .42, 1.)), np.where(e < .42, 0., np.where(e > .58, 1., (e - .42) / .16))
        out = np.where(v < .1, -1, np.where(v > .9, 1, 0))
        b.fur(S.at(u, v, .012 - .008 * row), S.n(u, v), S.flow(u, v, .55 + 0 * u, out, .22), long * r.uniform(.75, 1.2, n), .125, st, S.w(u, v), droop=1.1, seed=90 + row, tag="hide")
    # what is still stuck in it: a spear with a rag, three arrows
    for i, (x, z_, d, long, rr) in enumerate(((.28, -1.05, (.40, 1, -.30), 1.02, .0205), (-.24, -.86, (-.55, 1, -.10), .42, .0120), (-.33, -1.12, (-.62, .9, -.5), .36, .0120))):
        c, o, *_ = L.back.on(x, z_)
        shaft(b, c, unit(d), long, rr, L.spine(x, z_), i > 0, r)
    # ahead of the saddle a roll of fur, low enough for the reins
    z, q = np.linspace(.43, .62, 9), np.linspace(-1, 1, 41)
    P = L.back.at(.43 * q[None] + 0 * z[:, None], z[:, None])
    F = Skin(P, _finer(L.f.skin(P[::4, ::4], ["spine_001", "spine_002", "spine_003", "spine_004", "spine_005"]).reshape(3, 11, -1), 9, 41), Y)
    hairy(b, F, 90, r, .16, .110, 1, lambda u, v: (v - .5) * 1.6, .42, (DARK, MID), droop=.3, tag="hide")
    return S


def _finer(W, n, m):
    i, j = np.linspace(0, W.shape[0] - 1, n), np.linspace(0, W.shape[1] - 1, m)
    a, c = np.minimum(i.astype(int), W.shape[0] - 2), np.minimum(j.astype(int), W.shape[1] - 2)
    u, v = (i - a)[:, None, None], (j - c)[None, :, None]
    return W[a][:, c] * (1 - u) * (1 - v) + W[a + 1][:, c] * u * (1 - v) + W[a][:, c + 1] * (1 - u) * v + W[a + 1][:, c + 1] * u * v


def shaft(b, c, d, long, rr, joint, arrow, r):
    if arrow and b.lod > 1:
        return
    a = np.linspace(-.05, long, b.R(7, 1) + 1)[:, None]
    b.limb(c + d * a - Y * .02 * (a / long) ** 2, lambda q: 0 * q + rr, "wood", joint, 7, up=np.cross(d, X), tag="shaft")
    e = c + d * long - Y * .02
    p = unit(np.cross(d, Y))
    q = np.cross(d, p)
    if arrow:
        m = np.repeat(np.array([p * math.cos(x) + q * math.sin(x) for x in (.4, 2.5, 4.6)]), 2, 0)
        b.fur(np.repeat((e - d * .02)[None], 6, 0) - d * np.tile([0, .045], 3)[:, None], np.cross(m, d), unit(-d + m * .45), .13, .060, PALE, joint, seed=95, droop=0, twist=.1, tag="shaft")
        return
    if b.lod < 2:
        for i in range(5):                                                                  # splintered where it broke
            w = p * math.cos(i * 1.3) + q * math.sin(i * 1.3)
            b.blade(e + d * np.linspace(-.02, .07 + .03 * (i % 3), 3)[:, None] + w * np.array([.011, .012, .003])[:, None], np.cross(d, w), .015, .008, "wood", joint, tag="shaft")
        m = np.linspace(0, 8 * math.pi, 25)
        b.rope(c + d * long * .82 + (p * np.cos(m)[:, None] + q * np.sin(m)[:, None]) * (rr + .006) + d * ((m / m[-1] - .5) * .05)[:, None], .0080, joint, "cord", 3, 150., "shaft", 12)
    if b.lod < 2:                                                                           # and a little red scorpion somebody carved
        o = c + d * long * .45
        m = np.linspace(0, 4 * math.pi, 13)
        b.rope(o + (p * np.cos(m)[:, None] + q * np.sin(m)[:, None]) * (rr + .006) + d * ((m / m[-1] - .5) * .024)[:, None], .0070, joint, "cord", 3, 150., "toy", 8)
        toy(b, o - X * .010 + Z * .034 - Y * .115, o + Z * .030, joint)
    b.rag(c + d * long * .82 - Y * .01, [.10, -1, -.35], d, .40, .20, "rag0", joint, None, 0., .045, "rag", 3, 7)
    b.rag(c + d * long * .80 - Y * .01, [.02, -1, -.10], d + X * .4, .27, .13, "rag1", joint, None, 0., .040, "rag", 2, 6)


def mask(b, L, r):
    """The scorpion's own head: two flaps of rawhide, cut close round the eyes and laced together over the middle; two small tusks laid back beside them, teeth along the brim."""
    names = ["spine_001", "spine_002", "spine_003", "spine_004", "spine_005", "spine_006", "head"]
    z = np.interp(np.linspace(0, 1, b.R(17, 4) + 1), np.linspace(0, 1, len(MASK)), MASK[:, 0])
    v = np.linspace(0, 1, b.R(5, 2) + 1)
    inner = lambda q: curve(MASK[:, 0], MASK[:, 1])(q) - .06 * ss(.60, .50, q)
    for s in (1, -1):
        xi, xo = inner(z), curve(MASK[:, 0], MASK[:, 2])(z)
        u = (z - z[0]) / (z[-1] - z[0])
        U, V = np.meshgrid(u, v, indexing="ij")
        x = xi[:, None] * (1 - v) + xo[:, None] * v
        P = L.back.at(s * x, np.repeat(z[:, None], len(v), 1), .012 + .012 * np.sin(math.pi * np.clip(V, 0, 1)) ** .5 + .006 * np.sin(U * 17 + s) * np.sin(V * 9))
        b.grid(P, "flap" if s > 0 else "flap2", L.f.skin(P, names), np.stack([U, V], -1), Y, tag="mask")
        if b.lod < 3:
            for Q in (np.stack([P[:, 0], L.back.at(P[:, 0, 0], P[:, 0, 2], -.004)], 1), np.stack([P[:, -1], L.back.at(P[:, -1, 0], P[:, -1, 2], -.004)], 1), np.stack([P[-1], L.back.at(P[-1, :, 0], P[-1, :, 2], -.004)], 1)):
                b.grid(Q, "rim", L.f.skin(Q, names), None, P[len(z) // 2, len(v) // 2], tag="mask")
        c, o, *_ = L.back.on(s * .335, 1.06)
        horn(b, [c - o * .03, c + o * .085 + X * s * .030 + Z * .025, c + o * .19 + X * s * .065 - Z * .03, c + o * .275 + X * s * .060 - Z * .14], .046, L.spine(s * .335, 1.06), "fang", 9, 8, .7, tag="brow")
        if b.lod < 2:
            m = np.linspace(0, 6 * math.pi, 22)
            b.rope(c + o * .010 + (X * np.cos(m)[:, None] + Z * np.sin(m)[:, None]) * .054 + o * ((m / m[-1]) * .036)[:, None], .0110, L.spine(s * .335, 1.06), sides=4, tag="lash", least=8)
    if b.lod < 2:
        for i, z0 in enumerate((.60, .68, .76, .84)):                                       # laced over the middle of the head
            for s in (1, -1):
                q = np.linspace(-1, 1, 7)
                x = s * q * (float(inner(z0)) + .045)
                p = L.back.at(x, z0 + .036 * q, .022 + .012 * (1 - q * q) + (.010 if s > 0 else 0))
                b.rope(p, .0095, L.f.skin(p, names), "cord", 4, 150., "mask", 3)
    if b.lod < 3:
        for i, x in enumerate((-.20, -.145, -.09, .09, .145, .20)):
            c, o, *_ = L.back.on(x, 1.39)
            horn(b, [c + o * .012 - Z * .03, c + o * .030 + Z * .035, c + o * .004 + Z * (.085, .105, .09)[i % 3]], .021, "head", "tooth", 5, 6, tag="brim")


def legs(b, L, r):
    """Rags, hide and rope, whatever there was: no two legs the same. Boots of long fur hang from the knees of four of them, the others are wound with rope."""
    if b.lod == 3:
        return
    for n in range(1, 5):
        for k, s in (("L", 1), ("R", -1)):
            j = f"leg{n}_1_{k}"
            a, c = L.f.at[j], L.f.at[f"leg{n}_2_{k}"]
            T = Tube(L.f.of(j), a, c, [0, 1, 0], [0, 0, 1], nh=10, nphi=24, lo=.05, hi=np.linalg.norm(c - a) + .05)
            q = np.linspace(0, 360, 11)
            boot = (n, k) in ((1, "L"), (2, "R"), (4, "L"), (4, "R"))
            S = sleeve(T, j, T.L * .55, T.L * .92, -180, 180)
            S.lay(b, "hide" if boot else "quilt", 3, 10, .014, None if boot else (lambda u, v: np.stack([np.abs(v * 2 - 1) * .5, .1 + u * .3], -1)), tag="leg", least=(1, 5))
            if boot:
                hairy(b, S, 26, r, .17, .115, -1, 0, .32, (DARK, MID), droop=.35, tag="leg")
            for h in () if b.lod == 2 else (.60, .88) if boot else (.88,):
                b.rope(T.at(T.L * h + .010 * np.sin(np.radians(2 * q)), q, .026), .0135, j, sides=4, tag="leg", least=8, close=True)
            if n in (1, 4) and b.lod < 2:                                                   # a knuckle bone over the knee
                c_, o, up, side = T.on(T.L * .90, 10)
                bone(b, c_ + o * .050 - side * .12, c_ + o * .050 + side * .12, .030, j, "knee")
            j = f"leg{n}_2_{k}"
            a, c = L.f.at[j], L.f.at[f"leg{n}_3_{k}"]
            T = Tube(L.f.of(j), a, c, [s, 0, 0], [0, 0, 1], nh=10, nphi=24, lo=.05, hi=np.linalg.norm(c - a))
            if boot:
                S = sleeve(T, j, .09, .50, -180, 180)
                S.lay(b, "hide", 3, 10, .010, tag="boot", least=(2, 5))
                hairy(b, S, 64, r, lambda u, v: .20 + .06 * u, .125, 1, 0, .26, (DARK, MID), box=(0, .86, 0, 1), droop=.2, tag="boot")
                m = 16
                v = r.random(m)
                b.fur(S.at(0 * v + .97, v, .01), S.n(0 * v + .97, v), S.flow(0 * v + .95, v, 1, 0, .3), r.uniform(.13, .22, m), .115, PALE, j, seed=100 + n, droop=.2, tag="boot")
                if b.lod < 2:
                    b.rope(T.at(.115 + .010 * np.sin(np.radians(2 * q)), q, .030), .0150, j, sides=4, tag="boot", least=8, close=True)
            elif b.lod < 2:
                p = np.linspace(0, 360 * 3, 19)
                b.rope(T.at(np.interp(p, [0, 1080], [.14, .36]), p, .008), .0200, j, "rope", 4, tag="leg", least=10)


# ------------------------------------------------------------------------------------------------ what goes from the animal
LAID = {}


def under(P, lead):
    """The skin that lies inside the quilt of the tail, or inside a sleeve on a claw, an arm or a leg, 4 cm away from its hems."""
    T = LAID["L"].neck[0][1]
    on = np.isin(lead, NECK[1:6]) | (lead == "tail_001") & ((P - T.a) @ T.t > .10)
    for j, T, h0, h1 in LAID["round"]:
        d = P - T.a
        h = d @ T.t
        x, y = d @ T.o, d @ T.s
        on |= (lead == j) & (h > h0 + .04) & (h < h1 - .04) & (np.hypot(x, y) < T.r(np.clip(h, T.lo, T.hi), np.degrees(np.arctan2(y, x))) + .004)
    return on


def loses(name, a, lead, level):
    on = np.isin(lead, NECK[:6] + ["claw_3_L", "claw_3_R", "claw_2_L", "claw_2_R", "pelvis", "spine_001"]) & (a["TEXCOORD_0"][:, 1] < .5)
    return on if name == "hair" else under(a["POSITION"].astype(float), lead) if name in ("body", "limbs") else np.zeros(len(lead), bool)


def sinks(P, lead):
    """The warts under hide and quilt are pressed flat, all round the claws and the second arms; what nobody covers stays as it is."""
    L = LAID["L"]
    P = L.sunk(P, lead)
    for j, T, h0, h1 in [(f"claw_3_{k}", L.palm[k], -.02, (.42 if k == "L" else .44)) for k in "LR"] + [(L.arm[k][1][0], L.arm[k][1][1], .04, L.arm[k][1][1].L - .03) for k in "LR"]:
        m = np.flatnonzero(lead == j)
        d = P[m] - T.a
        h, x, y = d @ T.t, d @ T.o, d @ T.s
        q, phi = np.hypot(x, y), np.degrees(np.arctan2(y, x))
        most = T.r(np.clip(h, T.lo, T.hi), phi) - .002
        on = (h > h0) & (h < h1) & (q > most) & (q < most + .07)
        P[m[on]] -= T.way(phi[on]) * (q - most)[on, None]
    return P


HIDES = "hide", "quilt", "arm", "leg", "boot", "mask", "patch"                              # sheets that lie on the skin: what they hide from every side goes (write.py)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(7)
    LAID["L"], LAID["round"], b.bend, b.point, b.share = L, [], 1, True, (.90, .47, .23, .055)
    tail(b, L, r)
    head(b, L, r)
    jaw(b, L, r)
    claws(b, L, r)
    back(b, L, r)
    mask(b, L, r)
    legs(b, L, r)
    return L
