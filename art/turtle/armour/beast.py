# SPDX-License-Identifier: MIT
"""The beast of the hide armor: its face, jaw, tusks, claws, the patches and the fur. It is the horse's beast (art/model/armours/t1.py), rebuilt here as it was for the scorpion (art/scorpion/armour/t1.py) and the crocodile (art/croc/armour/beast.py), only as wide as a door."""
import json
import math
from pathlib import Path

import numpy as np

from .shapes import X, Y, Z, Skin, curve, lerp, spline, ss, unit

SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t1.atlas.json").read_text(encoding="utf-8"))["soft"]      # fur and rags are the horse's own picture
DARK, MID, PALE, LONG = ("fd0", "fd1", "fd2"), ("fm0", "fm1", "fm2", "fm3"), ("fp0", "fp1"), ("fl0", "fl1")
G = lambda x, c, w: np.exp(-.5 * ((x - c) / w) ** 2)

# ------------------------------------------------------------------------------------------------ the beast's face, point for point the horse's one: x to its left, y backwards, z up
FW = curve([0, .12, .28, .42, .58, .80, 1], [.160, .208, .226, .192, .170, .180, .150])
FT = curve([0, .12, .25, .38, .50, .65, .85, 1], [2.690, 2.782, 2.840, 2.776, 2.714, 2.712, 2.744, 2.716])
FL = curve([0, .15, .35, .55, .72, .85, 1], [2.478, 2.522, 2.536, 2.500, 2.526, 2.590, 2.566])
EYE = lambda s: 60 + 46 * (s - .42) + 700 * (s - .42) ** 2
SNARL = lambda s: 56 + (.97 - s) * 140
FY = lambda s: lerp(-1.750, -2.285, np.asarray(s, float))
BACK, CAP = 71, 14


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


def horn(b, pts, r, joint, isl, n=14, sides=10, power=.8, tip=.05, tag="horn", raw=False, u=(0, 1), squash=1.):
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
    R = r * np.maximum((1 - a) ** power, tip * (a < 1))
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
        from .t1_sheet import PATCH
        cx, cy, rx, ry, *_ = PATCH[s.isl]
        w, h = b_size(s.isl)
        t, e = np.linspace(0, 2 * math.pi, b.R(26, 7) + 1), np.linspace(0, 1, b.R(4, 1) + 1)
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
    from .t1_sheet import ATLAS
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


# ------------------------------------------------------------------------------------------------ its head, its bones
class Beast:
    """Its upper jaw on a joint: way: where its nape is and which way it looks; k: how much larger than the horse's (across, up, along)."""

    def __init__(s, joint, way, k):
        s.j, s.way, s.k = joint, way, k

    def put(s, q):
        q = np.asarray(q, float)
        return s.way(q[..., 0] * s.k[0], (q[..., 2] - 2.50) * s.k[1], (-q[..., 1] - 1.75) * s.k[2])

    def head(s, b, r, fangs, thick, ruff, ear=.37, broken=.225, spread=.45, big=1., trim=None):
        """fangs: the left one's points (x, y, z on the animal); thick: how thick at the foot. ruff: ((where along the face, how many, how long, how far it stands up, strips), ...) with a row of shares for the hair's tips.
        spread: how far the ears stand out to the side; big: how much wider they are; trim: shortens the ruff where something else wants the room (a share for each root)."""
        w, F = s.way, face()
        S = Skin(s.put(F), s.j, s.put(np.stack([0 * F[:, 0, 0], F[:, 40, 1] * .97 - .06, 0 * F[:, 0, 0] + 2.6], 1)))
        along = lambda q: np.asarray(q, float) * (BACK - 1) / (BACK + CAP - 1)
        on = lambda q, deg, d=0.: S.at(along(q), (np.asarray(deg, float) / 126 + 1) / 2, d)
        nr = lambda q, deg: S.n(along(q), (np.asarray(deg, float) / 126 + 1) / 2)
        s.on, s.nr = on, nr
        S.lay(b, "face", 42, 36, 0., tag="skull", least=(8, 7))
        # the roof of its mouth, and the lip between that and the skin
        q, x = np.linspace(.02, 1., b.R(18, 5) + 1), np.linspace(-1, 1, b.R(10, 3) + 1)
        roof = lambda q_, x_: s.put(np.stack([FW(q_) * .86 * x_, FY(q_) + 0 * x_, FL(q_) - .004 + .070 * (1 - np.abs(x_) ** 2.4) * ss(1.02, .9, q_) + .004 * np.sin(q_ * 60) * (1 - x_ ** 2)], -1))
        A, B = np.meshgrid(q, x, indexing="ij")
        P = np.concatenate([roof(A.ravel(), B.ravel()).reshape(A.shape + (3,)), np.repeat(S.at(1., .5)[None, None] - w.F * .02, len(x), 1)])
        b.grid(P, "palate", s.j, None, tag="skull", up=np.broadcast_to(-w.U, P.shape))
        if b.lod < 3:
            for e, o in ((1., 1.), (0., -1.)):
                b.grid(np.stack([S.at(along(q), e), roof(q, 0 * q + o)], 1), "palate", s.j, np.stack([np.stack([q, 0 * q + .02], 1), np.stack([q, 0 * q + .16], 1)], 1), tag="skull", up=np.broadcast_to(-w.U + w.S * o * .3, (len(q), 2, 3)))
        for sx in (1, -1):                                                                  # both great fangs, the teeth behind them
            f = np.array(fangs, float) * [sx, 1, 1]
            horn(b, f if sx > 0 else np.vstack([f[:-1], lerp(f[-2], f[-1], .55)[None]]), thick, s.j, "fang", 18, 12, tag="teeth")
            for i in range(6 if b.lod < 3 else 0):
                u = .70 - i * .088
                a, t = float(FW(u)) * .90, (.088, .070, .092, .064, .080, .056)[i] * (1.1 if (i + (sx > 0)) % 2 else .86)
                horn(b, s.put([(sx * a, FY(u), FL(u) + .020), (sx * a * 1.09, FY(u) - .006, FL(u) - t * .5), (sx * a * 1.11, FY(u) + .010, FL(u) - t)]), .040, s.j, "tooth", 5, 6, tag="teeth")
            for i in range(4 if b.lod < 2 else 0):                                          # somebody sewed its eyes shut
                u, h, t = .352 + i * .047, (8, 11, 12, 9)[i], (-.010, .006, -.004, .012)[i]
                cross(b, on(u - t, sx * (EYE(u) - h)), on(u + t, sx * (EYE(u) + h)), nr(u, sx * EYE(u)), .0105, s.j, .020)
        rim = np.vstack([F[BACK - 1:, 0], F[BACK - 1:-1, -1][::-1]])                         # the gum its front teeth stand in: it hangs from the lower rim of the nose and goes back into the roof
        k = np.unique(np.round(np.linspace(0, len(rim) - 1, b.R(16, 4) + 1)).astype(int))
        x, c = rim[k], np.linspace(-1, 1, len(rim))[k]
        low = 2.548 - .006 * np.cos(c * 14) + .020 * np.abs(c) ** 3
        q = ((1., .0, 0., .000), (1.02, .55, 1., -.004), (1., 1., 0., .010), (.90, 1., .010, .055), (.72, .4, 0., .120))
        P = s.put(np.stack([np.stack([x[:, 0] * f, x[:, 1] + y_, lerp(x[:, 2], low, g_) + (h_ if h_ < 1 else 0)], 1) for f, g_, h_, y_ in (q if b.lod < 2 else (q[0], q[2], q[4]))], 1))
        b.grid(P, "palate", s.j, np.stack(np.meshgrid(.30 + .012 * c, np.linspace(.35, .65, P.shape[1]), indexing="ij"), -1), tag="skull", up=np.broadcast_to(w.F - w.U * .6, P.shape))
        o = np.argsort(rim[:, 0])
        for i, x_ in enumerate((-.092, -.032, .028, .086) if b.lod < 3 else ()):
            y_ = float(np.interp(x_, rim[o, 0], rim[o, 1]))
            horn(b, s.put([(x_, y_ + .020, 2.585), (x_ * 1.03, y_ - .004, 2.530), (x_ * 1.02, y_ + .012, 2.468 + .016 * (i % 2))]), .036, s.j, "tooth", 5, 7, tag="teeth")
        for sx in (1, -1):                                                                  # ears: the left one whole, of the right one only the lower half is left
            root, out = on(.115, sx * 58), unit(nr(.10, sx * 52) * .8 + w.U * .55 + w.S * sx * spread - w.F * .50)
            flat = unit(np.cross(out, w.F * .75 + w.S * sx * .65))                          # it opens ahead and to the side
            deep = np.cross(flat, out)
            deep = deep * np.sign(deep @ (w.F + w.S * sx))
            e, x_ = np.linspace(0, 1, b.R(9, 3) + 1), np.linspace(-1, 1, b.R(6, 2) + 1)
            long, wide = (ear, curve([0, .25, .55, .8, 1], [.085, .135, .120, .066, .004])) if sx > 0 else (broken, curve([0, .4, .8, 1], [.085, .135, .118, .085]))
            end = 1 + (0 * x_ if sx > 0 else .16 * np.sin(x_ * 7 + .6) - .10 * x_)
            place = lambda i, q_, z_=1., d=0.: root - out * .03 + out * np.asarray(long * i * z_)[..., None] + flat * np.asarray(wide(i) * big * q_)[..., None] - deep * np.asarray(.055 * (1 - q_ * q_) * np.sin(math.pi * np.clip(i * .8 + .15, 0, 1)) - .10 * i ** 2 * (sx > 0) + d)[..., None]
            P = np.stack([place(e, q_, z_) for q_, z_ in zip(x_, end)], 1)
            b.grid(P, "ear", s.j, np.stack(np.meshgrid(e, (x_ + 1) / 2, indexing="ij"), -1), tag="ear", up=np.broadcast_to(deep, P.shape))
            n = 46
            i, q_ = r.uniform(.05, .92, n), np.where(r.random(n) < .5, -1, 1) * r.uniform(.55, 1., n)
            R_ = place(i, q_, 1., .010)
            b.fur(R_, np.broadcast_to(-deep, R_.shape), unit(out * .9 + flat * q_[:, None] * .55 - deep * .2), r.uniform(.07, .13, n), .055, DARK + MID[:2], s.j, seed=5, droop=.05, seg=1, tag="ear")
        deg = lambda v: np.abs(v * 252 - 126)                                               # short fur on the brow and the cheeks, long over the eyes, and a wild ruff that falls back
        grows = lambda u, v: (lambda a: (ss(.30, .22, a) + .8 * ss(.50, .40, a) * ss(84, 100, deg(v)) + .34 * ss(.48, .40, a) * ss(34, 22, deg(v))) * (1 - np.clip(1.6 * G(a, .425, .060) * G(deg(v), 62, 21), 0, 1)))(u * (BACK + CAP - 1) / (BACK - 1))
        hairy(b, S, 390, r, lambda u, v: lerp(.060, .20, ss(.30, .06, u)) * (trim(S.at(u, v)) if trim else 1), .066, -1, lambda u, v: (v - .5) * 1.8, .24, (DARK, MID), grows, (0, .55, .05, .95), seg=1, tag="face fur")
        for sx in (1, -1):
            n = 50
            a = r.uniform(24, 86, n)
            u = .285 - .0015 * (a - 28) + r.uniform(-.035, .015, n)
            b.fur(on(u, sx * a), nr(u, sx * a), unit(nr(u, sx * a) * .55 - w.F * .85 + w.S * sx * .5), r.uniform(.09, .16, n), .062, MID, s.j, seed=8 + sx, droop=.3, seg=1, tag="face fur")
        for k_, (s0, n, long, lean, st, tip) in enumerate(ruff):
            a = r.uniform(-126, 126, n)
            u = np.clip(s0 + r.uniform(-.02, .05, n), 0, 1)
            N = nr(u, a)
            R_ = on(u, a)
            b.fur(R_, N, unit(N * lean - w.F * 1. + r.normal(0, .12, (n, 3))), long * r.uniform(.72, 1.18, n) * lerp(1., .72, ss(70, 126, np.abs(a))) * (trim(R_) if trim else 1), .115, st, s.j, tip, seg=2, droop=.55, seed=20 + k_, tag="ruff")
        return S


def bone(b, P, high, wide, joint, isl="jaw", out=X, n=30, sides=12, tag="jaw"):
    """A flat bone along points: high across, wide outwards."""
    P = np.asarray(P, float)
    k = np.unique(np.round(np.linspace(0, len(P) - 1, b.R(n, 4) + 1)).astype(int))
    a = np.linspace(0, 1, len(P))
    T = unit(np.gradient(P, axis=0))
    O = unit(np.asarray(out, float) - T * (T @ np.asarray(out, float))[:, None])
    H = np.cross(T, O)
    H = H * np.sign(H[int(len(H) * .7), 1])                                                 # up along its length, and no turning over where it rises
    g = np.linspace(0, 2 * math.pi, b.R(sides, 4) + 1)
    c, s_ = np.cos(g), np.sin(g)
    h, w = high(a), wide(a)
    V = P[k][:, None] + H[k][:, None] * (h[k][:, None] * np.sign(s_) * np.abs(s_) ** .8)[..., None] + O[k][:, None] * (w[k][:, None] * np.sign(c) * np.abs(c) ** .8)[..., None]
    caps = []
    for q, d in ((0, -1), (-1, 1)):                                                         # both ends are round
        for f, g_ in ((.62, .62), (.0, .80)) if b.lod < 2 else ((.0, .6),):
            caps.append(P[k][q] + (V[q] - P[k][q]) * f + T[k][q] * d * g_ * (h[k][q] + w[k][q]) / 2)
    m = len(caps) // 2
    b.grid(np.stack([*caps[:m][::-1], *V, *caps[m:]]), isl, joint, None, np.vstack([np.repeat(P[k][:1], m, 0), P[k], np.repeat(P[k][-1:], m, 0)]), tag=tag)
    return H, h


def wound(b, c, t, r, turns, long, joint, thick=.0125, isl="rope", tag="lash", other=None, sides=4):
    """Rope wound round something: c its middle, t along it, r how thick that is (other: across, if it is flat)."""
    t = unit(np.asarray(t, float))
    a = unit(np.cross(t, Y + .01 * X))
    e = np.cross(t, a)
    q = np.linspace(0, 2 * math.pi * turns, int(9 * turns) + 1)
    b.rope(np.asarray(c, float) + a * (np.cos(q) * (r + thick * .6))[:, None] + e * (np.sin(q) * ((other or r) + thick * .6))[:, None] + t * ((q / q[-1] - .5) * long)[:, None], thick, joint, isl, sides, tag=tag, least=int(4 * turns))
