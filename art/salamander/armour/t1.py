# SPDX-License-Identifier: MIT
"""Patched Hide Barding on the salamander: the beast swallowed it whole, all but the tail. It didn't stop walking, burnt itself a door at the other end, and now wears the beast back to front.

The beast's face looks to the rear and the salamander's tail hangs out of its mouth as the tongue; its skin lies over the hips and under the saddle to the shoulders, with a hole burnt through wherever the salamander glows; before the
neck it ends in black curled flaps, and the beast's own stub of a tail is tied up there like a tuft. Its face, fangs and tusks are the horse's (art/croc/armour/beast.py); here the face is drawn over the root of the tail and bends with it."""
import math

import numpy as np

from croc.armour import beast
from croc.armour.beast import BACK, CAP, DARK, EYE, FL, FT, FW, FY, LONG, MID, SOFT, bone, cross, horn, wound  # noqa: F401
from croc.armour.shapes import X, Y, Z, Skin, curve, lerp, spline, ss, unit
from croc.armour.t1 import shaft, sleeve

from .body import Lay
from .pelt import Pelt, Under

G = beast.G
NAPE, NOSE = -1.10, -2.10                                                                   # where its face begins and where its nose is
HIGH = curve([0, .10, .28, .42, .52, .68, .86, 1], [.045, .070, .135, .100, .085, .100, .155, .170])      # how high its skull stands over the back of the salamander: low, the rider's camera looks over it all day
WIDE = curve([0, .15, .30, .42, .60, .80, .92, 1], [.040, .055, .090, .060, .005, -.050, -.055, -.080])    # and how far out at the sides
LIP = curve([0, .35, .50, .62, .76, .88, 1], [.12, .02, -.04, .00, .10, .17, .18])                   # its lip, metres over the middle of the tail
TRIM = curve([0, .12, .30, .45, 1], [.42, .46, .70, 1., 1.])                                # over the hips the cheeks are short: there the legs begin


class Along:
    """How the middle of the trunk goes with the joints, by z alone: what is wide and stiff hangs on this, so it turns as one piece and still bends with the tail."""

    def __init__(s, L):
        s.z = np.linspace(-4., 1.5, 111)
        W = L.f.skin(L.trunk.at(s.z, 0 * s.z), L.f.trunk)
        k = np.array([1, 4, 6, 4, 1]) / 16
        s.W = np.stack([np.convolve(np.pad(W[:, j], 2, mode="edge"), k, "valid") for j in range(W.shape[1])], 1)

    def __call__(s, z):
        q = np.clip((np.asarray(z, float).ravel() - s.z[0]) / (s.z[1] - s.z[0]), 0, len(s.z) - 1.001)
        i, f = q.astype(int), (q % 1)[:, None]
        w = s.W[i] * (1 - f) + s.W[i + 1] * f
        return w / w.sum(1, keepdims=True)


def bends(b, L, build):
    """What `build` makes goes with the tail, each place by its own z."""
    n = {k: len(v) for k, v in b.got.items()}
    out = build()
    for k, v in b.got.items():
        for i in range(n[k], len(v)):
            q = v[i]
            v[i] = (*q[:5], L.along(q[0][:, 2]), q[6])
    return out


# ------------------------------------------------------------------------------------------------ the beast's face
def drawn(L):
    """The horse's beast, drawn over the root of the tail: a net of places, from the nape to the nose and round the lip into the mouth."""
    T, F = L.trunk, beast.face()
    c = np.linspace(-1, 1, 81)
    th, bb = np.radians(c * 126), np.abs(c * 126)
    s = np.linspace(0, 1, BACK)
    P = F[:BACK].copy()
    base = np.zeros_like(P)                                                                 # the same without folds: they become a little calmer than the horse's
    w, tz, lz = FW(s), FT(s), FL(s)
    zc, sn, cs = lz + .050, np.sin(th), np.cos(th)
    base[..., 0] = w[:, None] * np.sign(sn) * np.abs(sn) ** .82
    base[..., 1] = FY(s)[:, None]
    base[..., 2] = zc[:, None] + np.where(cs > 0, (tz - zc)[:, None] * np.abs(cs) ** .86, -.055 * np.abs(cs) ** .86)
    P = base + (P - base) * .72

    def put(q, s_):
        z = NAPE + (NOSE - NAPE) * (-1.750 - q[..., 1]) / .535
        t = (q[..., 2] - FL(s_)) / (FT(s_) - FL(s_))
        m = T.mid(z)
        y = m + LIP(s_) + t * (T.r(z, 0) + HIGH(s_) - LIP(s_))
        y = y + .034 * G(q[..., 0] / FW(s_), 0, .42) * G(s_, .97, .07)                       # its nose stands up from the snout
        x = q[..., 0] / FW(s_) * (T.r(z, 90) + WIDE(s_))
        phi, r = np.degrees(np.arctan2(x, y - m)), np.hypot(x, y - m)
        near = T.r(z, phi) + .030
        k = np.clip(.5 + .5 * (r - near) / .03, 0, 1)
        r = near * (1 - k) + r * k + .03 * k * (1 - k)                                      # never nearer than three centimetres to the skin
        return z, phi, r
    z, phi, r = put(P, s[:, None])
    rows = [T.mid(z)[..., None] * Y + z[..., None] * Z + r[..., None] * (np.sin(np.radians(phi))[..., None] * X + np.cos(np.radians(phi))[..., None] * Y)]
    z0, p0, r0 = z[-1], phi[-1], r[-1]
    ri = T.r(NOSE, p0) + .016
    for j in range(1, CAP + 1):                                                             # its nose and lip: from the outer edge inwards to the tongue, then back into the mouth
        k = max(0., math.cos(j / CAP * math.pi / 2)) ** .8
        u, f = (1 - k * k) ** .3125, min(1., (1 - k) / .58)
        out = .058 * math.sin(u * math.pi / 2) ** .6 * (1 - .45 * f ** 3) + .030 * G(bb, 0, 40) * ss(0, .3, u) * ss(0, .5, k) - .095 * G(k, .74, .085) * G(bb, 27, 7.5) + .042 * (G(k, .74, .17) * G(bb, 27, 15)) + .030 * G(k, .74, .2) * G(bb, 0, 6) + .018 * G(k, .66, .15) * G(bb, 76, 9) - .020 * ss(88, 120, bb) * ss(0, .6, k)
        z_ = z0 - out + .40 * max(0., .40 - k)
        r_ = r0 + (ri - r0) * f
        rows.append((T.mid(z_)[:, None] * Y + z_[:, None] * Z + r_[:, None] * (np.sin(np.radians(p0))[:, None] * X + np.cos(np.radians(p0))[:, None] * Y))[None])
    return np.concatenate(rows)


FANG = [(-.005, .030, .03), (.045, -.050, -.02), (.085, -.170, -.050), (.100, -.310, -.060), (.080, -.450, -.030)]


def head(b, L, r):
    F, T = drawn(L), L.trunk
    S = Skin(F, L.along(F[..., 2]).reshape(F.shape[0], F.shape[1], -1), np.stack([0 * F[:, 40, 0], T.mid(F[:, 40, 2]), F[:, 40, 2] + .0], 1))
    cut = lambda u: TRIM(np.clip(u * (BACK + CAP - 1) / (BACK - 1), 0, 1))
    along = lambda q: np.asarray(q, float) * (BACK - 1) / (BACK + CAP - 1)
    on = lambda q, deg, d=0.: S.at(along(q), (np.asarray(deg, float) / 126 + 1) / 2, d)
    L.on = on
    nr = lambda q, deg: S.n(along(q), (np.asarray(deg, float) / 126 + 1) / 2)
    u = np.r_[np.linspace(0, along(1.), b.R(40, 6) + 1), np.linspace(along(1.), 1, b.R(13, 3) + 1)[1:]]
    v = np.linspace(0, 1, b.R(40, 7) + 1)
    U, V = np.meshgrid(u, v, indexing="ij")
    V = .5 + (V - .5) * cut(U)
    b.grid(S.at(U, V, (0, .004, .010, .018)[b.lod] + 0 * U), "face", S.w(U, V), np.stack([U, V], -1), tag="skull", up=S.n(U, V))
    # fangs either side of the tongue, the teeth behind them, and a row of short ones that hold it from above
    for sx in (1, -1):
        c = on(.955, sx * 104)
        f = c + np.array(FANG) * [sx, 1, 1]
        horn(b, f if sx > 0 else np.vstack([f[:-1], lerp(f[-2], f[-1], .45)[None]]), .066, "tail_001", "fang", 16, 11, tag="teeth")
        if b.lod < 3:
            q = np.radians(np.linspace(0, 360, 13))
            t = unit(f[1] - f[0])
            wound(b, f[0] + t * .030, t, .058, 1, .012, "tail_001", .016, "cord", "teeth", sides=5)      # the gum it stands in
        for i in range(6 if b.lod < 3 else 0):
            e = .86 - i * .075
            p, long = on(e, sx * 118), (.080, .066, .088, .060, .074, .052)[i] * (1.12 if (i + (sx > 0)) % 2 else .88)
            phi = math.degrees(math.atan2(p[0], p[1] - T.mid(p[2])))
            way = [T.at(p[2] + dz, phi + sx * k * math.degrees(long / .47), .030 + h) for k, h, dz in ((-.25, .006, 0), (.5, .012, -.006), (1., .000, .008))]
            horn(b, way, .034, "tail_001", "tooth", 5, 6, tag="teeth")
        for i in range(4 if b.lod < 2 else 0):                                              # somebody sewed its eyes shut
            e, h, t = .352 + i * .047, (8, 11, 12, 9)[i], (-.010, .006, -.004, .012)[i]
            cross(b, on(e - t, sx * (EYE(e) - h)), on(e + t, sx * (EYE(e) + h)), nr(e, sx * EYE(e)), .0105, "tail_001", .018)
    for i, phi in enumerate(np.linspace(-56, 56, 10) if b.lod < 3 else ()):
        long = (.060, .085, .055, .075)[i % 4] * (1.15 if abs(phi) > 40 else 1)
        horn(b, [T.at(NOSE - .034, phi, .010), T.at(NOSE - .064, phi + 2, .036), T.at(NOSE - .045 - long, phi + 4, .012)], .030, "tail_001", "tooth", 5, 6, tag="teeth")
    ears(b, L, r, on, nr)
    # short hair on brow and cheeks, long over the eyes, and a ruff that hides where the face ends
    deg = lambda v_: np.abs(v_ * 252 - 126)
    a_ = lambda u_: u_ * (BACK + CAP - 1) / (BACK - 1)
    grows = lambda u_, v_: (lambda a: (ss(.30, .22, a) + .8 * ss(.50, .40, a) * ss(84, 100, deg(v_)) + .34 * ss(.48, .40, a) * ss(34, 22, deg(v_))) * (1 - np.clip(1.6 * G(a, .425, .060) * G(deg(v_), 62, 21), 0, 1)))(a_(u_)) * (deg(v_) < 126 * cut(u_))
    beast.hairy(b, S, 360, r, lambda u_, v_: lerp(.055, .15, ss(.30, .06, u_)), .070, -1, lambda u_, v_: (v_ - .5) * 1.8, .16, (DARK, MID), grows, (0, .55, .05, .95), droop=.35, tag="face fur")
    for sx in (1, -1):
        n = 46
        a = r.uniform(24, 84, n)
        e = .285 - .0015 * (a - 28) + r.uniform(-.035, .015, n)
        b.fur(on(e, sx * a), nr(e, sx * a), unit(nr(e, sx * a) * .30 + Z * .95 + X * sx * .45), r.uniform(.08, .13, n), .062, MID, "tail_001", seed=8 + sx, droop=.4, tag="face fur")
        n = 74                                                                              # the cheek's lower edge
        e = np.sort(r.uniform(0, .47, n))
        a = 126 * TRIM(e) * r.uniform(.90, 1.0, n)
        N = nr(e, sx * a)
        b.fur(on(e, sx * a), N, unit(N * .18 + Z * r.uniform(.5, 1.1, n)[:, None] - Y * .7 + X * sx * .1), r.uniform(.13, .21, n), .100, DARK + MID[:2], "tail_001", seed=14 + sx, droop=.5, tag="ruff")
    for k, (s0, n, long, lean, st) in enumerate(((.10, 96, .19, .42, DARK), (.045, 100, .24, .28, MID), (.0, 96, .26, .20, DARK), (.0, 40, .30, .30, LONG))):
        a = r.uniform(-1, 1, n)
        e = np.clip(s0 + r.uniform(-.02, .05, n), 0, 1)
        a = a * 126 * TRIM(e)
        N = nr(e, a)
        b.fur(on(e, a), N, unit(N * lean + Z + r.normal(0, .12, (n, 3))), long * r.uniform(.72, 1.18, n), .112, st, "tail_001", seed=20 + k, droop=.45, tag="ruff")


def ears(b, L, r, on, nr):
    """The left one whole, of the right one only the lower half is left. They lie back, as a dog's do when it has done something."""
    for sx in (1, -1):
        root, out = on(.135, sx * 50), unit(nr(.12, sx * 48) * .55 + X * sx * .55 + Z * .75)
        flat = unit(np.cross(out, -Z * .55 + X * sx * .85 + Y * .3))
        deep = np.cross(flat, out)
        deep = deep * np.sign(deep @ (Y + X * sx * .6 - Z * .4))
        e, x = np.linspace(0, 1, b.R(9, 3) + 1), np.linspace(-1, 1, b.R(6, 2) + 1)
        long, wide = (.33, curve([0, .25, .55, .8, 1], [.075, .120, .108, .060, .004])) if sx > 0 else (.20, curve([0, .4, .8, 1], [.075, .120, .106, .078]))
        end = 1 + (0 * x if sx > 0 else .16 * np.sin(x * 7 + .6) - .10 * x)
        place = lambda i, q, z_=1., d=0.: root - out * .03 + out * np.asarray(long * i * z_)[..., None] + flat * np.asarray(wide(i) * q)[..., None] - deep * np.asarray(.050 * (1 - q * q) * np.sin(math.pi * np.clip(i * .8 + .15, 0, 1)) + .05 * i ** 2 * (sx > 0) + d)[..., None]
        P = np.stack([place(e, q, z_) for q, z_ in zip(x, end)], 1)
        b.grid(P, "ear", "tail_001", np.stack(np.meshgrid(e, (x + 1) / 2, indexing="ij"), -1), tag="ear", up=np.broadcast_to(deep, P.shape))
        n = 44
        i, q = r.uniform(.05, .92, n), np.where(r.random(n) < .5, -1, 1) * r.uniform(.55, 1., n)
        R = place(i, q, 1., .010)
        b.fur(R, np.broadcast_to(-deep, R.shape), unit(out * .9 + flat * q[:, None] * .55 - deep * .2), r.uniform(.06, .11, n), .055, DARK + MID[:2], "tail_001", seed=5, droop=.05, tag="ear")


JAW = ((-1.52, 97, .050), (-1.62, 107, .040), (-1.78, 113, .040), (-1.95, 113, .042), (-2.10, 108, .050), (-2.20, 101, .060))      # z, how far round, how far off the skin
TUSK = [(0, 0, 0), (.045, -.010, -.085), (.105, .060, -.150), (.135, .200, -.165), (.115, .350, -.125), (.070, .455, -.070)]


def jaw(b, L, r):
    """Its lower jaw broke in two when the salamander went down. The halves hang either side of the tongue, the tusks still up."""
    T = L.trunk
    high, wide = curve([0, .10, .30, .60, .85, 1], [.040, .070, .078, .058, .056, .046]), curve([0, .15, .4, .7, 1], [.026, .028, .032, .036, .036])
    for sx in (1, -1):
        P = spline(np.array([T.at(z, sx * p, d) for z, p, d in JAW]), 61)
        H, h = bone(b, P, high, wide, "tail_001", out=X * sx)
        p = P[8]
        horn(b, [p - H[8] * .02, p + H[8] * .080 + Z * .020, p + H[8] * .115 + Z * .070, p + H[8] * .105 + Z * .125], .040, "tail_001", "jaw", 6, 7, .55, tag="jaw", squash=.55)
        for i, v in enumerate((.42, .51, .60, .69, .78) if b.lod < 3 else ()):
            k = int(v * 60)
            q, l = P[k] + H[k] * (h[k] - .010), (.075, .060, .080, .058, .052)[i]
            horn(b, [q, q + H[k] * l * .55 + X * sx * .010, q + H[k] * l + X * sx * .006 + Z * .010], .030, "tail_001", "tooth", 5, 6, tag="jaw")
        c = P[54] + H[54] * .012
        q = spline(c + np.array(TUSK if sx > 0 else TUSK[:4]) * [sx, 1, 1], 41)
        horn(b, q, .064, "tail_001", "tusk" if sx > 0 else "stump", 22, 12, .62 if sx > 0 else .34, .30 if sx < 0 else .05, tag="tusk", raw=True)
        if b.lod < 3:
            wound(b, q[4], q[6] - q[2], .062, 3, .052, "tail_001", .0125)
            for v in (.18, .60):
                k = int(v * 60)
                wound(b, P[k], P[k + 1] - P[k - 1], float(wide(v)) + .002, 3, .046, "tail_001", .0115, other=float(high(v)) + .002)
    if b.lod < 3:                                                                           # one rope over the snout holds both
        for e, d in ((.655, 0.), (.690, .004)):
            q = np.linspace(-122, 122, 35)
            z = float(L.on(e, 0)[2])
            low = [np.array([T.at(z, sx * p, .092) for p in (116, 106, 96)]) for sx in (-1, 1)]
            R = np.vstack([low[0], L.on(e + .012 * np.sin(np.radians(q * 3)), q, .016 + d), low[1][::-1]])
            b.rope(spline(R, 61), .0140, "tail_001", sides=5, tag="rope", least=10)


# ------------------------------------------------------------------------------------------------ the skin
def strewn(p, n, r, z0, z1, wide):
    """n places on a pelt, evenly, only where hair grows"""
    z, a = np.empty(0), np.empty(0)
    while len(z) < n:
        x, y = r.uniform(z0, z1, 3 * n), r.uniform(-wide, wide, 3 * n)
        k = (p.inside(x, y) > .012) & (r.random(3 * n) < p.furry(x, y))
        z, a = np.r_[z, x[k]], np.r_[a, y[k]]
    return z[:n], a[:n]


def hair(b, L, p, n, r, long, wide, strips, lean=.26, side=.55, stop=9., droop=.35, tag="hide", at=None, least=.045):
    """Hair on a pelt: it lies from the beast's head to its rump, so towards the salamander's nose, and never over a hole."""
    z, a = strewn(p, n, r, p.Z1, p.Z0, p.WIDE) if at is None else at
    n = len(z)
    s = np.sign(a) * ss(.02, .45, np.abs(a)) * side + r.normal(0, .16, n)
    l = (long(z, a) if callable(long) else long) * r.uniform(.75, 1.2, n)
    dz, da = 1 / np.hypot(1, s), s / np.hypot(1, s)
    for f in (.95, .60):                                                                    # step back from the holes, the bare patches and the saddle
        for _ in range(3):
            x, y = z + dz * l * f, a + da * l * f
            i, e, _ = p.patch(x, y)
            bare = (np.array([q[2] != "fur" for q in p.seeds])[i]) & (e > .022)
            free = p.free(x, y) < .010
            l = np.where(free | bare | (x > stop), l * .72, l)
    k = l > least
    z, a, dz, da, l = (q[k] for q in (z, a, dz, da, l))
    P, e = p.at(z, a, .016), .02
    A, B = unit(p.at(z + e, a) - p.at(z - e, a)), unit(p.at(z, a + e) - p.at(z, a - e))
    N = np.cross(A, B)
    N = unit(N) * np.sign(((P - np.stack([0 * z, L.trunk.mid(z), z], 1)) * N).sum(1, keepdims=True))
    dark = r.random(len(z)) < lerp(.55, .22, ss(.05, .55, np.abs(a)))
    W = L.f.skin(P)
    for on, st in ((dark, strips[0]), (~dark, strips[1])):
        b.fur(P[on], N[on], unit(A * dz[:, None] + B * da[:, None] + N * lean)[on], l[on], wide, st, W[on], seg=2, droop=droop, twist=.5, seed=int(r.integers(1 << 30)), tag=tag)


def pelt(b, L, r):
    for name, n, stop in (("pelt0", 760, -.45), ("pelt1", 560, 9.)):
        p, q = Pelt(L.trunk, L.f, name), Under(L.trunk, L.f, name)
        L.pelts[name] = p
        z, a, F = p.net(b, L, name, (.026, .040, .065, .14)[b.lod], "hide")
        if b.lod < 2:                                                                       # burnt edges curl
            p.bead(b, L, z, a, F, "rim", (.0080, .011)[b.lod], (.034, .07), "rim", lambda z_, a_: p.low(z_, a_) < .02, per=1.6)
        if b.lod < 3:                                                                       # the quilt below the torn edge
            fold = lambda x: 1 - np.abs(np.asarray(x) % 2 - 1)
            uv, q.uv = q.uv, lambda z_, a_: np.stack([fold((z_ + 3) / .90), fold((a_ + 3) / .80)], -1)
            q.net(b, L, "quilt", (.036, .055, .09)[b.lod], "quilt")
        hair(b, L, p, n, r, lambda z_, a_: lerp(.12, .19, ss(.10, .55, np.abs(a_))) * ss(-.02, .10, p.free(z_, a_) - .0) ** .5 + .02, .108, (DARK, MID), stop=stop)
        for e in (1, -1):                                                                   # the fringe along the torn edge
            m = 96 if name == "pelt0" else 58
            z = np.sort(r.uniform(p.Z1 + .02, min(p.Z0 - .04, 1.13), m))
            a = e * (p.hem(z) - r.uniform(-.005, .035, m))
            k = p.inside(z, a) > -.03
            hair(b, L, p, m, r, r.uniform(.11, .20, k.sum()), .098, (DARK + LONG, MID[:2] + LONG), .10, 1.5, stop, .75, "fringe", (z[k], a[k]))
        if b.lod < 2:                                                                       # the seams between its hides
            done = 0
            for c, d, i, j in p.seams(.052):
                t = c + np.array([d[1], -d[0]]) * .014 * (-1) ** done
                if (p.seeds[i][2] == "fur") and (p.seeds[j][2] == "fur") or p.inside(*c) < .045:
                    continue
                g, h = c - d * .030 - (t - c), c + d * .030 + (t - c)
                P = p.at(np.array([g[0], h[0]]), np.array([g[1], h[1]]), .020)
                cross(b, P[0], P[1], L.trunk.on(c[0], float(p.round_(*c)))[1], .0072, L.f.like(P[0]), .014)
                done += 1


def door(b, L, r):
    """Where it burnt its way out: the edge stands off the neck in black curled flaps, longest at the sides."""
    p = L.pelts["pelt1"]
    a = -.60
    i = 0
    while a < .60:
        w = r.uniform(.13, .20)
        c, long = a + w / 2, r.uniform(.20, .31) * (1. if abs(a) > .2 else .80)
        z0 = float(p.edge(c)) - .030
        if float(p.free(np.array([z0]), np.array([c]))[0]) > .01:
            e = np.linspace(0, 1, b.R(9, 2) + 1)
            x = np.linspace(-1, 1, b.R(5, 1) + 1)
            o, n = p.at(np.array([z0, z0 + .03]), np.array([c, c]), .022), L.trunk.on(z0, float(p.round_(z0, c)))[1]
            t = unit(o[1] - o[0])
            s = unit(np.cross(n, t))
            s = s * np.sign(s @ (p.at(np.array(z0), np.array(c + .02)) - p.at(np.array(z0), np.array(c - .02))))
            turn = math.radians(r.uniform(62, 128)) * e ** .85
            line = o[0] + np.vstack([np.zeros(3), np.cumsum((t * np.cos(turn)[:, None] + n * np.sin(turn)[:, None])[1:], 0)]) * long / (len(e) - 1)
            half = w * .62 * np.interp(e, [0, .35, .75, 1], [1., .95, .62, .12]) * (1 + .14 * np.sin(e * 11 + i))
            lean = r.uniform(-.35, .35)
            nn = -t * np.sin(turn)[:, None] + n * np.cos(turn)[:, None]
            P = line[:, None] + s * (half[:, None] * x + lean * w * e[:, None] ** 2)[..., None] - nn[:, None] * (.020 * (x ** 2) * e[:, None])[..., None]
            b.grid(P, "flap", L.f.like(o[0]), np.stack(np.meshgrid(e, .5 + x / 2 * (.7 + .3 * (i % 2)), indexing="ij"), -1), tag="flap", up=np.broadcast_to(nn[:, None], P.shape))
        a, i = a + w * r.uniform(.72, 1.0), i + 1
    # behind them the beast's rump: long hair that stands off the neck like a collar
    m = 300
    a = r.uniform(-.62, .62, m)
    z = p.edge(a) - r.uniform(.05, .16, m)
    k = p.inside(z, a) > .02
    hair(b, L, p, m, r, r.uniform(.13, .20, k.sum()), .110, (DARK, LONG), .62, .5, 9., .25, "collar", (z[k], a[k]))


def tuft(b, L, r):
    """What was the beast's tail: a stub, tied up on the nape with red cord."""
    c, o, ahead, side = L.trunk.on(1.045, 4)
    j = L.f.like(c)
    P = spline([c - o * .03 - ahead * .02, c + o * .055 + ahead * .01, c + o * .125 + ahead * .055, c + o * .165 + ahead * .115], b.R(8, 3) + 1)
    b.limb(P, lambda t: np.interp(t, [0, .3, .8, 1], [.062, .046, .034, .010]), "hide", j, 8, tag="tuft")
    n = 74
    t = r.uniform(.25, 1., n)
    q = r.uniform(0, 2 * math.pi, n)
    i = np.minimum((t * (len(P) - 1)).astype(int), len(P) - 1)
    d = unit(np.gradient(P, axis=0))[i]
    s = unit(np.cross(d, X + .2 * Y))
    w = np.cross(d, s)
    m = s * np.cos(q)[:, None] + w * np.sin(q)[:, None]
    b.fur(P[i] + m * .026, m, unit(d + m * r.uniform(.25, .62, n)[:, None]), r.uniform(.13, .23, n), .085, DARK + LONG, j, seed=33, droop=.45, tag="tuft")
    if b.lod < 3:
        wound(b, P[len(P) // 3], P[len(P) // 3 + 1] - P[len(P) // 3 - 1], .047, 4, .046, j, .0100, "cord", "tuft")


# ------------------------------------------------------------------------------------------------ paws, ropes, what is still in it
def paws(b, L, r):
    """Its paws hang empty on shoulders and hips, the claws still on, and they point the wrong way too."""
    for (n, k), T in L.limb.items():
        j = f"{n}_{k}"
        if n in ("upper_arm", "thigh"):
            front = n == "upper_arm"
            h0, h1, p0, p1 = (.04, .27, -62, 62) if front else (.15, .45, -66, 66)
            S = sleeve(L, T, h0, h1, p0, p1)
            S.lay(b, "hide", 6, 12, .014, tag="paw", least=(2, 3))
            beast.hairy(b, S, 80 if front else 104, r, .13, .100, 1, 0, .20, (DARK, MID), droop=.35, tag="paw")
            m = 26
            u, v = r.uniform(.0, .10, m), (np.arange(m) + r.random(m)) / m
            b.fur(S.at(u, v, -.004), S.n(u, v), S.flow(u, v, 1, 0, .26), r.uniform(.11, .17, m), .108, DARK + MID[:1], S.w(u, v), seed=88, droop=.4, tag="paw")
            for i in range(4):
                p = (-42, -15, 13, 40)[i]
                long = (.145, .175, .175, .14)[i] * (1 if front else 1.15)
                c, o, up, side = T.on(h1 - .035 - .015 * (i in (0, 3)), p)
                horn(b, [c - up * .05 + o * .012, c + o * .050 + up * .02, c + o * .062 + up * long * .60, c + o * .020 + up * long], .033 if front else .037, j, "claw", 7, 6, .75, tag="claw", squash=.72)
                m = 6
                a = r.uniform(-1, 1, m)
                b.fur(c - up * .05 + o * .034 + side * (a * .034)[:, None], np.broadcast_to(o, (m, 3)), unit(up + o * .22 + side * (a * .5)[:, None]), r.uniform(.07, .11, m), .054, DARK, j, seed=int(80 + i), droop=.1, tag="paw")
        elif b.lod < 3:                                                                     # rope round forearm and shin, a rag of hide in it
            q = np.linspace(0, 360 * 4, 45)
            lo, hi = (.13, .29) if n == "forearm" else (.13, .31)
            b.rope(T.at(np.interp(q, [0, 1440], [lo, hi]), q, (.008, .016, .020)[b.lod]), .0135, j, sides=4, tag="wrap", least=28)
            m = 24
            h, p = r.uniform(lo, hi, m), r.uniform(-100, 100, m)
            P = T.at(h, p, .006)
            b.fur(P, unit(P - T.a - T.t * h[:, None]), np.broadcast_to(T.t, P.shape) + r.normal(0, .15, (m, 3)), r.uniform(.08, .12, m), .072, MID[:2] + DARK[:1], j, seed=90, droop=.3, tag="wrap")


def hunters(b, L):
    """A spear that did not help, and an arrow."""
    for z, phi, d, long, rr, arrow in ((.90, -47, (-.62, .70, .30), .62, .0170, False), (-.80, 63, (.62, .60, -.35), .36, .0080, True)):
        c, o, *_ = L.trunk.on(z, phi)
        shaft(b, c, unit(d), long, rr, L.f.like(c), arrow)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(12)
    L.along, L.pelts = Along(L), {}
    pelt(b, L, r)
    door(b, L, r)
    tuft(b, L, r)
    bends(b, L, lambda: head(b, L, r))
    bends(b, L, lambda: jaw(b, L, r))
    paws(b, L, r)
    hunters(b, L)
    return L
