# SPDX-License-Identifier: MIT
"""Patched Hide Barding on the crocodile: a drowned beast drifts down the river, shaggy, its fangs in the air; then the crocodile that lies under its hide opens the second mouth.

The beast is the horse's and the scorpion's, only larger and wider in the snout. Its upper jaw sits on the crocodile's head and goes up with it when the crocodile opens its own; its lower jaw is tied to the neck in two halves, the
tusks rising out of the water on either side; its pelt lies from the nape to the middle of the tail, its paws on shoulders and hips."""
import math

import numpy as np

from .beast import DARK, LONG, MID, PALE, SOFT, Beast, Patch, Skin, Way, bone, cross, hairy, horn, wound  # noqa: F401
from .shapes import X, Y, Z, curve, lerp, spline, ss, unit
from .t4 import LIMBS, PARTS, Lay  # noqa: F401

SADDLE = (-.02, .97)                                                                        # from here to there the back belongs to the saddle
TWO = (DARK, MID)
HALF = curve([-3.70, -3.2, -2.75, -2.2, -1.7, -1.2, -.6, 0, .7, 1.2, 1.55], [92, 104, 96, 90, 78, 66, 68, 70, 94, 106, 96])       # how far round the pelt goes, in degrees from the ridge
QUILT = curve([-2.05, -1.7, -1.2, -.85, -.6, 0, .9, 1.3], [98, 96, 88, 104, 112, 114, 108, 104])


def noise1(seed, n=64):
    v = np.random.default_rng(seed).uniform(-1, 1, n)
    return lambda x: np.interp(np.asarray(x, float) % (n - 1), np.arange(n), v)


def sheet(L, z0, z1, half, d, seed, jag=.10, n=61, m=61, ends=(0, 0)):
    """A sheet over the back: u from z0 to z1, v from the right edge over the ridge to the left one; its edges are torn. ends: how far they swing, in metres."""
    T, q = L.trunk, [noise1(seed + i) for i in range(4)]
    u, v = np.linspace(0, 1, n), np.linspace(-1, 1, m)
    U, V = np.meshgrid(u, v, indexing="ij")
    swing = ends[0] * q[2](V * 5 + 20) * (1 - U) ** 3 + ends[1] * q[3](V * 5 + 20) * U ** 3
    zz = z0 + (z1 - z0) * U + swing
    h = half(zz) * (1 + jag * np.where(V < 0, q[0](zz * 9 + 30), q[1](zz * 9 + 30)))
    P = T.at(zz, V * h, d)
    return Sheet(P, L, np.stack([0 * u, T.mid(zz[:, m // 2]), zz[:, m // 2]], 1))


class Sheet(Skin):
    """A sheet that goes with the skin under it."""

    def __init__(s, P, L, out):
        a, b = P[::4, ::4], P.shape
        w = L.f.skin(a).reshape(a.shape[0], a.shape[1], -1)
        i, j = np.linspace(0, a.shape[0] - 1, b[0]), np.linspace(0, a.shape[1] - 1, b[1])
        x, y = np.minimum(i.astype(int), a.shape[0] - 2), np.minimum(j.astype(int), a.shape[1] - 2)
        f, g = (i - x)[:, None, None], (j - y)[None, :, None]
        g0, g1 = w[x][:, y] * (1 - g) + w[x][:, y + 1] * g, w[x + 1][:, y] * (1 - g) + w[x + 1][:, y + 1] * g
        super().__init__(P, g0 * (1 - f) + g1 * f, out)


# ------------------------------------------------------------------------------------------------ the pelt
def pelt(b, L, r):
    fold = lambda x: 1 - np.abs(np.asarray(x) % 2 - 1)                                      # there and back again: no seam
    # the quilt under it, charred cloth in diamonds, torn along the hem
    for z0, z1, nu, k in ((SADDLE[0] + .06, -1.80, 26, 2.), (SADDLE[1] - .13, 1.30, 8, .55)):
        S = sheet(L, z0, z1, QUILT, (.012, .014, .024, .034)[b.lod], 40 + nu, .055)              # few points lie inside a round flank: further off then
        S.lay(b, "quilt", nu, 24, .0, lambda u, v: np.stack([fold(u * k), fold(v * 2 + .001) * .98], -1), "quilt", least=(7 if nu > 9 else 2, 8))
        for e in (0., 1.):                                                                  # threads and rags along the hem
            n = 70 if nu > 9 else 14
            u = r.uniform(.02, .98, n)
            v = 0 * u + abs(e - .012)
            w = S.w(u, v)
            b.fur(S.at(u, v, .004), S.n(u, v), S.flow(u, v, r.uniform(-.3, .3, n), 2 * e - 1, .1), r.uniform(.06, .13, n), .085, ("rag0", "rag1"), w, seed=41 + int(e), droop=.5, tag="hem")
    # the back
    S = sheet(L, SADDLE[0] + .04, -3.30, HALF, (.030, .030, .038, .050)[b.lod], 3, .10, 81, 61, (0, .10))
    at = lambda z, phi: ((SADDLE[0] + .04 - z) / 3.34, .5 + phi / float(HALF(z)) / 2)
    brand, dark, quilt = Patch(S, at(-.62, 54), (.235, .205), 1, "brand"), Patch(S, at(-.66, -50), (.215, .175), 2, "dark", 14), Patch(S, at(-1.72, 52), (.165, .145), 5, "quiltpatch", -10)
    S.lay(b, "hide", 30, 20, 0., tag="hide", least=(9, 6))
    for p in (brand, dark, quilt):
        p.lay(b)
        p.sewn(b, .0070, .034, .066)
    down = lambda u, v: np.sign(v - .5) * ss(.02, .30, np.abs(v - .5)) * 1.1
    hairy(b, S, 1230, r, lambda u, v: lerp(.19, .27, ss(.25, .48, np.abs(v - .5))), .112, 1, down, .34, TWO, bare=(brand, dark, quilt), droop=.40, seg=2, tag="hide", tone=lambda u, v: lerp(.75, .30, ss(.05, .45, np.abs(v - .5))))
    for e in (0., 1.):                                                                      # the fringe: longer, and it hangs, wet
        n = 178
        u = np.sort(r.uniform(.0, .985, n))
        v = np.abs(e - r.uniform(.0, .035, n))
        b.fur(S.at(u, v), S.n(u, v), S.flow(u, v, .55, 2 * e - 1, .16), r.uniform(.18, .34, n), .105, DARK + LONG, S.w(u, v), seed=50 + int(e), droop=.8, seg=2, tag="fringe")
    # the nape, between the saddle and the skull
    S = sheet(L, SADDLE[1] - .20, 1.52, HALF, .026, 9, .08, 41, 61)
    S.lay(b, "hide", 10, 20, 0., tag="hide", least=(2, 6))
    hairy(b, S, 470, r, lambda u, v: lerp(.15, .25, ss(.25, .48, np.abs(v - .5))), .122, -1, down, .32, TWO, droop=.40, seg=2, tag="hide", tone=lambda u, v: lerp(.75, .30, ss(.05, .45, np.abs(v - .5))))
    for e in (0., 1.):
        n = 46
        u, v = np.sort(r.uniform(.16, .98, n)), np.abs(e - r.uniform(.0, .035, n))
        b.fur(S.at(u, v), S.n(u, v), S.flow(u, v, -.45, 2 * e - 1, .16), r.uniform(.15, .27, n), .105, DARK + LONG, S.w(u, v), seed=54 + int(e), droop=.8, seg=2, tag="fringe")


MANE = curve([-2.7, -2.2, -1.6, -1.0, -.55, -.25, -.12], [.20, .30, .40, .50, .50, .40, .28])


def mane(b, L, r):
    """Its hackles stand up behind the rider: what one sees over the water. In front of the rider they stay low."""
    T, n = L.trunk, 175
    for k, lean in enumerate((-.34, -.12, .12, .34)):
        z = -.14 - 2.45 * (np.arange(n) + r.random(n)) / n
        P = T.at(z, np.degrees(lean * .24 / T.r(z, 0)), .02)
        d = unit(Y * 1.0 - Z * r.uniform(.45, 1.15, n)[:, None] + X * (lean * 1.1 + r.normal(0, .10, n))[:, None])
        b.fur(P, np.broadcast_to(X * np.sign(lean) + Y * .5, P.shape), d, MANE(z) * r.uniform(.68, 1.15, n), .125, (LONG + DARK) if k in (1, 2) else MID, L.f.skin(P), seg=2, droop=.28, twist=1.1, seed=60 + k, taper=.35, tag="mane")


def brush(b, L, r):
    """Its own tail lies on the crocodile's and leaves the last metre free."""
    T = L.trunk
    z0, z1 = -2.55, -3.62
    n = 460
    z, phi = z0 + (z1 - z0) * r.random(n) ** .85, r.uniform(-1, 1, n)
    half = np.interp(z, [-3.62, -3.3, -2.8, -2.55], [60, 104, 112, 96])
    P = T.at(z, phi * half, .02)
    c = np.stack([0 * z, T.mid(z), z], 1)
    o = unit(P - c)
    d = unit(-Z + o * r.uniform(.30, .80, n)[:, None] + Y * .10)
    b.fur(P, o, d, np.interp(z, [-3.62, -3.2, -2.55], [.42, .38, .26]) * r.uniform(.75, 1.15, n), .120, DARK + MID[:2] + LONG, L.f.skin(P), seg=2, droop=.35, twist=.7, seed=70, tag="brush")
    if b.lod < 3:                                                                           # tied down where it is thickest
        q = np.linspace(-180, 180, 49)
        for z_, d_ in ((-2.70, .050), (-2.745, .060)):
            R = T.at(z_ + .015 * np.sin(np.radians(2 * q)), q, d_)
            b.rope(R, .0170, L.f.skin(R), sides=5, tag="rope", least=10, close=True)


# ------------------------------------------------------------------------------------------------ the head
HEAD = Way((0, 1.095, 1.30), (0, .10, 1), 0)
FANG = [(.250, 1.355, 2.020), (.315, 1.275, 2.065), (.415, 1.165, 2.115), (.466, 1.010, 2.140), (.468, .850, 2.115), (.425, .700, 2.060)]


def head(b, L, r):
    B = Beast("head", HEAD, (1.95, 1.42, 1.72))
    tip = {"head": .35, "neck_004": .35, "neck_003": .30}
    B.head(b, r, FANG, .074, ((.10, 105, .26, .70, DARK, tip), (.045, 110, .33, .50, MID, tip), (.0, 120, .38, .32, DARK, tip), (.0, 56, .42, .55, LONG, tip)))
    return B


# ------------------------------------------------------------------------------------------------ the lower jaw, in two halves, and its tusks
SIDE = [(.455, 1.115, 1.165), (.500, 1.015, 1.165), (.530, .885, 1.195), (.538, .785, 1.290), (.532, .732, 1.420), (.516, .712, 1.550), (.490, .718, 1.665)]
TUSK = [(.512, .738, 1.605), (.608, .735, 1.705), (.700, .835, 1.780), (.735, 1.015, 1.795), (.705, 1.210, 1.745), (.650, 1.340, 1.675)]


def jaw(b, L, r):
    T, j = L.trunk, {"neck_003": .5, "neck_004": .5}
    high = curve([0, .10, .25, .42, .60, .85, 1], [.044, .056, .090, .084, .068, .060, .044])
    wide = curve([0, .15, .4, .7, 1], [.030, .032, .036, .040, .040])
    for sx in (1, -1):
        P = spline(np.array(SIDE) * [sx, 1, 1], 61)
        H, h = bone(b, P, high, wide, j, out=X * sx)
        p = P[9]
        horn(b, [p - H[9] * .02 - Z * .0, p + H[9] * .085 + Y * .030, p + H[9] * .125 + Y * .085, p + H[9] * .120 + Y * .150], .046, j, "jaw", 6, 7, .55, tag="jaw", squash=.55)      # behind the grinders it rises once more
        for i, v in enumerate((.46, .555, .65, .74, .82) if b.lod < 3 else ()):              # the grinders
            k = int(v * 60)
            p, l = P[k] + H[k] * (h[k] - .010), (.100, .082, .104, .078, .070)[i]
            horn(b, [p, p + H[k] * l * .55 + X * sx * .010, p + H[k] * l + X * sx * .004 - Z * .010], .036, j, "tooth", 5, 6, tag="jaw")
        q = spline(np.array(TUSK if sx > 0 else TUSK[:4]) * [sx, 1, 1], 61)
        if sx < 0:                                                                          # broken off, and mended with a blade of scrap iron
            t = unit(q[-1] - q[-3])
            g = np.linspace(0, 1, len(q))
            k = np.unique(np.round(np.linspace(0, 60, b.R(18, 3) + 1)).astype(int))
            u = unit(np.gradient(q, axis=0))
            A = unit(np.cross(u, Z + .1 * Y))
            E = np.cross(u, A)
            w = np.linspace(0, 2 * math.pi, b.R(12, 4) + 1)
            R = (.070 * (1 - .42 * g))[k]
            V = q[k][:, None] + (A[k][:, None] * np.cos(w)[None, :, None] + E[k][:, None] * np.sin(w)[None, :, None]) * R[:, None, None]
            V[-1] += t * (.016 * np.sin(w * 3 + 1) + .010 * np.sin(w * 5))[:, None]
            b.grid(np.concatenate([V, np.repeat((q[-1] - t * .02)[None, None], len(w), 1)]), "stump", j, None, np.vstack([q[k], q[-1:]]), tag="tusk")
            a = np.linspace(0, 1, b.R(9, 2) + 1)[:, None]
            o = unit(np.cross(t, Z))
            o = o * np.sign(o @ (X * sx))
            f = q[-9] + o * .042
            b.blade(f + t * (.40 * a - .02) - X * sx * .055 * a ** 2 - Z * .05 * a ** 2, Z, .090, .018, "iron", j, lambda x: np.maximum(1 - x ** 2.6, .02) * (.80 + .35 * np.sin(np.pi * np.clip(x * 1.2, 0, 1))), "blade")
            if b.lod < 3:
                for e in (.020, .075):
                    wound(b, f - o * .022 + t * e, t, .046, 3, .034, j, .0105)
        else:
            horn(b, q, .074, j, "tusk", 26, 13, .62, tag="tusk", raw=True)
        if b.lod < 3:                                                                       # wound round where the tusk comes out of the bone
            wound(b, q[5], q[7] - q[3], .072, 3, .060, j, .0140)
            for v in (.20, .60):
                k = int(v * 60)
                wound(b, P[k], P[k + 1] - P[k - 1], float(wide(v)) + .002, 3, .050, j, .0130, other=float(high(v)) + .002)
    if b.lod < 3:                                                                           # what holds it: ropes over the nape and under the throat
        for z, y, d in ((1.245, 86, .046), (1.285, 88, .040), (1.560, 100, .030)):
            for a0, a1 in ((-y, y), (y, 360 - y)):
                q = np.linspace(a0, a1, 25)
                R = T.at(z + .015 * np.sin(np.radians(q * 3)), q, d if a0 < 0 else .020)
                b.rope(R, .0165, L.f.skin(R, ["neck_002", "neck_003", "neck_004"]), sides=4, tag="rope", least=6)
    if b.lod < 2:
        toy(b, spline(np.array(TUSK), 61)[41], j)


def toy(b, k, j):
    """A hand long, carved from one piece of red wood: a crocodile, of course. It hangs by its tail."""
    wound(b, k, Y - X * .15 - Z * .25, .046, 3, .030, j, .0070, "cord", "toy", sides=4)
    c = k + [.085, -.100, .010]
    b.rope(np.array([k + X * .050, k + [.076, -.045, .005], c]), .0060, j, "cord", 4, 150., "toy")
    M = np.stack([unit([.10, -1., .06]), unit([1., .10, .20]), np.zeros(3)])                 # along it (head down), out of its back, across
    M[2] = unit(np.cross(M[0], M[1]))
    M[1] = np.cross(M[2], M[0])
    q = lambda *v: c + 1.2 * (v[0] * M[0] + v[1] * M[1] + v[2] * M[2])

    def wood(pts, rr, n=6, sides=6, flat=1.):
        P = spline([q(*v) for v in pts], b.R(n, 2) + 1)
        w = np.interp(np.linspace(0, 1, len(P)), np.linspace(0, 1, len(rr)), rr) * 1.2
        b.limb(P, lambda a: w, "toy", j, sides, squash=flat, up=M[1], tag="toy")
    wood([(-.004, 0, 0), (.040, 0, 0), (.090, 0, 0), (.150, 0, 0), (.190, 0, 0)], (.004, .010, .022, .026, .016), 10, 8, .7)
    for o in (1, -1):                                                                       # its mouth stands open
        wood([(.182, .003 * o, 0), (.215, .012 * o, 0), (.258, .026 * o, 0)], (.015, .012, .005), 4, 6, .6)
        for a in (.105, .165):
            wood([(a, -.004, o * .018), (a + .012, -.008, o * .040), (a + .030, -.014, o * .044)], (.009, .007, .003), 3, 5)
    for i in range(6):
        a = .050 + .022 * i
        wood([(a, .012, 0), (a - .006, .030, 0)], (.008, .001), 2, 4)


# ------------------------------------------------------------------------------------------------ paws, ropes, what is still in it
def sleeve(L, T, h0, h1, p0, p1):
    h, p = np.linspace(h0, h1, 25), np.linspace(p0, p1, 41)
    H, Q = np.meshgrid(h, p, indexing="ij")
    return Sheet(T.at(H, Q), L, T.a + T.t * h[:, None])                                     # it goes with the skin under it: a stiff one lets the shoulder through


def paws(b, L, r):
    """Empty gloves on shoulders and hips, the claws still on. On the shoulder it stays clear of the rider's foot, behind the arm."""
    for (n, k), T in L.limb.items():
        j = f"{n}_{k}"
        if n in ("upper_arm", "thigh"):
            front = n == "upper_arm"
            h0, h1, p0, p1 = (.0, .30, 12, 122) if front else (.10, .46, -92, 92)
            S = sleeve(L, T, h0, h1, p0, p1)
            S.lay(b, "hide", 6, 12, .012, tag="paw", least=(2, 3))
            hairy(b, S, 88 if front else 130, r, .16, .112, 1, 0, .26, TWO, droop=.35, tag="paw")
            m = 30 if front else 34                                                         # thick where it begins: no cut edge of leather
            u, v = r.uniform(.0, .10, m), (np.arange(m) + r.random(m)) / m
            b.fur(S.at(u, v, -.006), S.n(u, v), S.flow(u, v, 1, 0, .34), r.uniform(.13, .21, m), .118, DARK + MID[:1], S.w(u, v), seed=88, droop=.4, tag="paw")
            for i in range(4 if front else 5):
                p = (30, 56, 82, 108)[i] if front else (-60, -30, 0, 30, 60)[i]
                long = ((.17, .20, .20, .16) if front else (.21, .26, .28, .26, .21))[i]
                c, o, up, side = T.on(h1 - .04 - .02 * (i in (0, 4)), p)
                horn(b, [c - up * .06 + o * .010, c + o * .062 + up * .02, c + o * .074 + up * long * .60, c + o * .012 + up * long], .038 if front else .044, j, "claw", 7, 6, .75, tag="claw", squash=.72)
                m = 6
                a = r.uniform(-1, 1, m)
                b.fur(c - up * .05 + o * .040 + side * (a * .040)[:, None], np.broadcast_to(o, (m, 3)), unit(up + o * .25 + side * (a * .5)[:, None]), r.uniform(.08, .13, m), .060, DARK, j, seed=int(80 + i), droop=.1, tag="paw")
        elif b.lod < 3:                                                                     # rope round forearm and shin, a rag of hide in it
            q = np.linspace(0, 360 * 4, 45)
            lo, hi = (.17, .36) if n == "forearm" else (.19, .42)
            b.rope(T.at(np.interp(q, [0, 1440], [lo, hi]), q, .008), .0155, j, sides=4, tag="wrap", least=16)
            m = 26
            h, p = r.uniform(lo, hi, m), r.uniform(-120, 120, m)
            P = T.at(h, p, .006)
            b.fur(P, unit(P - T.a - T.t * h[:, None]), np.broadcast_to(T.t, P.shape) + r.normal(0, .15, (m, 3)), r.uniform(.09, .15, m), .080, MID[:2] + DARK[:1], j, seed=90, droop=.3, tag="wrap")


def shaft(b, c, d, long, rr, joint, arrow):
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
        wound(b, c + d * long * .82, d, rr, 4, .05, joint, .0080, "cord", "shaft", sides=4)
    b.rag(c + d * long * .82 - Y * .01, [.10, -1, -.35], d, .40, .20, "rag0", joint, None, 0., .045, "rag", 3, 7)
    b.rag(c + d * long * .80 - Y * .01, [.02, -1, -.10], d + X * .4, .27, .13, "rag1", joint, None, 0., .040, "rag", 2, 6)


def hunters(b, L):
    """A spear that did not help, and two arrows."""
    for z, phi, d, long, rr, arrow in ((-1.28, -36, (-.34, .72, -.52), 1.05, .0185, False), (-1.05, 40, (.52, .60, -.45), .46, .0085, True), (-2.02, -44, (-.60, .62, -.30), .40, .0085, True)):
        c, o, *_ = L.trunk.on(z, phi)
        shaft(b, c, unit(d), long, rr, L.f.like(c), arrow)


# ------------------------------------------------------------------------------------------------ what the armor does to the animal itself
def loses(name, P, F, level, L):
    """The driftwood on its hips and the twigs on its neck give way; one stump at the neck stays."""
    return (P[:, 2] < 0) | (P[:, 2] > 1.10) | ((P[:, 0] > -.15) & (P[:, 2] > 0)) if name == "wood" else np.zeros(len(P), bool)


def flat(L, name, P, lead):
    """Its own scutes would come through the pelt: under it the skin is pressed down to the smooth back."""
    if name not in PARTS:
        return P
    T, z = L.trunk, P[:, 2]
    phi = np.degrees(np.arctan2(P[:, 0], P[:, 1] - T.mid(z)))
    on = np.isin(lead, L.f.trunk) & ((z < SADDLE[0]) & (z > -3.45) | (z > SADDLE[1]) & (z < 1.60)) & (np.abs(phi) < np.where((z > -1.78) & (z < 1.30), np.maximum(QUILT(z), HALF(np.clip(z, -3.3, 1.5))), HALF(np.clip(z, -3.3, 1.5))) * .97)
    r = np.hypot(P[:, 0], P[:, 1] - T.mid(z))
    want = np.where(on, np.minimum(r, T.r(z, phi)), r)
    k = (want / np.maximum(r, 1e-9))[:, None]
    return np.where((want < r)[:, None], np.column_stack([P[:, 0] * k[:, 0], T.mid(z) + (P[:, 1] - T.mid(z)) * k[:, 0], z]), P)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(11)
    pelt(b, L, r)
    mane(b, L, r)
    brush(b, L, r)
    head(b, L, r)
    jaw(b, L, r)
    paws(b, L, r)
    hunters(b, L)
    return L
