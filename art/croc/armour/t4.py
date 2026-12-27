# SPDX-License-Identifier: MIT
"""Steel Barding on the crocodile: the knights hunted the dragon as far as the river, and all that came up again are their swords. They stand in its back, their cloaks between them are its sail, and when it swims a row of hilts comes
over the water. Between the two rows broad plates with a double keel, as a crocodile has them; a close mask with one long brow; and one of the knights never let go."""
import json
import math
from pathlib import Path

import numpy as np

from .shapes import NARROW, X, Y, Z, Flesh, Long, Tube, curve, lerp, spline, ss, unit

LIMBS = ("shoulder", "arm", "foot", "toe", "hip", "thigh", "leg", "sole", "eye", "lid", "seat", "root", "jaw")
PARTS = ("hide", "head")
SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture
SADDLE = (-.05, .96)                                                                        # from here to there the back belongs to the saddle


class Lay:
    """The surfaces the steel lies on."""

    def __init__(s, f):
        s.f, at = f, f.at
        P = f.of(*f.trunk)
        s.trunk = T = Long(P, -4.42, 3.34, q=.5, soft=3)                                     # the skin without its scutes: they are pressed flat under the steel (flat)
        top = np.array([np.percentile(P[(P[:, 2] >= a) & (P[:, 2] < a + .04), 1], 99.5) for a in np.arange(-4.40, -1.36, .04)])       # the ridge of the tail: the line under its own comb
        low = np.array([top[max(0, i - 3):i + 4].min() for i in range(len(top))])
        for _ in range(3):
            low = np.convolve(np.pad(low, 1, mode="edge"), [.25, .5, .25], "valid")
        s.ridge = lambda z: np.interp(z, np.arange(-4.38, -1.35, .04)[:len(low)], low, right=9.)
        z, a = T.z0 + (np.arange(T.nz) + .5) * (T.z1 - T.z0) / T.nz, (np.arange(T.np) + .5) * 2 * math.pi / T.np
        T.R = np.minimum(T.R, np.where(np.cos(a) > .3, (s.ridge(z) - .012 - T.c)[:, None] / np.maximum(np.cos(a), .3), 9.))
        s.limb = {}
        for k, e in (("L", 1), ("R", -1)):
            for n, b, out, lo, hi in (("upper_arm", "forearm", [0, 1, 0], .05, .42), ("forearm", "forefoot", [e, 0, .35], .02, .52), ("thigh", "lower_leg", [0, 1, 0], .12, .56), ("lower_leg", "hind_foot", [e, 0, .35], .02, .56)):
                s.limb[n, k] = Tube(f.of(f"{n}_{k}"), at[f"{n}_{k}"], at[f"{b}_{k}"], out, [0, 0, 1], nh=10, nphi=24, lo=lo, hi=hi)


HALF = curve([-4.4, -4.0, -2.0, -1.5, -1.2, -.15, 1.0, 1.35, 1.6, 1.72], [140, 140, 128, 88, 70, 84, 76, 92, 84, 78])        # how far round the scales go, in degrees from the ridge


def pick(r, heat):
    """Which of the eight scale pictures: 0 to 2 plain steel, 3 to 5 straw-gold and blue at the tip, 6 and 7 blue far up (as on the horse)."""
    return f"scale{int(np.clip(round(heat * 6.4 + r.uniform(-1.4, 1.4)), 0, 7))}"


# ------------------------------------------------------------------------------------------------ the sail of swords
ROW = curve([-3.30, -2.6, -1.95, -1.55, -1.15, -.75, -.35], [0, 0, .01, .15, .27, .33, .34])  # how far from the middle each row stands
HIGH = curve([-3.30, -2.9, -2.4, -1.95, -1.55, -1.15, -.75, -.35], [.32, .44, .62, .80, .92, .97, .87, .56])
LEAN = curve([-3.30, -1.95, -1.55, -1.15, -.35], [0, 2, 14, 24, 30])
SWORDS = {1: [(-.44, "brown", "ball"), (-.77, "teal", "disc"), (-1.13, "black", "spike"), (-1.53, "brown", "disc")], -1: [(-.38, "black", "disc"), (-.81, "brown", "spike"), (-1.20, "teal", "ball"), (-1.57, "black", "ball")],
          0: [(-1.99, "teal", "spike"), (-2.37, "brown", "ball"), (-2.73, "black", "disc"), (-3.07, "brown", "spike")]}


def sail(b, L, r):
    T, rows = L.trunk, {}
    for s, row in SWORDS.items():
        for k, (z, grip, pommel) in enumerate(row):
            x, h, more = (s or 0) * float(ROW(z)), float(HIGH(z)) * r.uniform(.95, 1.05), r.uniform(-1, 1, 3)
            c, n, *_ = T.on(z, math.degrees(math.atan2(x, float(T.r(z, 0)))))
            a, back = math.radians(float(LEAN(z)) * (s or 0) + 4 * more[0]), math.radians(30 + 4 * more[1])
            out, j = unit([math.sin(a), math.cos(a) * math.cos(back), -math.sin(back)]), L.f.like(c)
            b.torn(c + n * .012, n, j, turn=more[2] * 3)
            grown = .75 + .25 * h
            q, d, g, w = b.sword(c, out, Z + Y * .4 + X * .25 * more[2], j, blade=h - .20, w=.072, guard=.28 * grown, grip=.17, kind=grip, pommel=pommel, bend=(0, .03, -.02)[k % 3], droop=.012 * more[0], root=-.10)
            rows.setdefault(s, []).append((c, q, d, g, j, z))
    for s in (1, -1):
        for i, (p, q) in enumerate(zip(rows[s], rows[s][1:] + rows[0][:1])):
            cloak(b, p, q, f"wing{(i + (s < 0) * 2) % 4}", s, .060)
    for i, (p, q) in enumerate(zip(rows[0], rows[0][1:])):
        cloak(b, p, q, f"wing{(i + 1) % 4}", (-1) ** i, .045)
    return rows


def cloak(b, p, q, isl, s, belly):
    """A knight's cloak between two swords, tied under the guards. It has slack: between the blades it hangs through, and it bellies to one side."""
    n = b.R(10, 2) + 1
    u, v = np.linspace(0, 1, b.R(8, 2) + 1), np.linspace(0, 1, n)
    line = lambda o: o[0] - o[2] * .03 + (o[1] - o[2] * .045 - o[0] + o[2] * .03) * v[:, None]
    A, B = line(p), line(q)
    side = unit(np.cross(B[0] - A[0], p[2] + q[2])) * s
    P, W = np.zeros((len(u), n, 3)), np.zeros((len(u), n, len(b.joints)))
    for a, x in enumerate(u):
        C, e = A * (1 - x) + B * x, math.sin(math.pi * x)
        P[a] = C + (C[0] - C) * (.30 * e ** .8 * v)[:, None] + side * (belly * e * np.sin(math.pi * (.15 + .75 * v)) + .014 * np.sin(v * 7 + x * 9) * e)[:, None]
        W[a] = b.w(p[4]) * (1 - x) + b.w(q[4]) * x
    b.grid(P, isl, W.reshape(-1, len(b.joints)), soft=True, tag="sail")


def strips(b, L, rows):
    """What the wind has left of other cloaks: a strip here and there from a guard."""
    for s, k, long, isl in ((1, 2, .46, "rag0"), (-1, 1, .40, "rag1"), (0, 1, .42, "rag0"), (0, 3, .36, "rag1")):
        c, q, d, g, j, z = rows[s][k]
        low = f"tail_{int(np.clip(round((-1.35 - z) / .19) + 3, 2, 12)):03d}"
        half, down = .14 * (.75 + .25 * float(HIGH(z))), unit(-Z - Y * .75 + X * .12 * (s or 1))
        p = b.knot(q, d, g, half * .55, j, down, (0, .03, -.02)[k % 3] * .55 ** 2)
        b.rag(p, down, Y * .6 + X * .5 - Z * .3, long, .12, isl, j, low if s == 0 else None, .6, tag="strip")


# ------------------------------------------------------------------------------------------------ one of them never let go
def glove(b, q, d, g, j):
    """An empty steel glove closed round a grip, its cuff hanging down, what is left of the sleeve still in it."""
    if b.lod > 2:
        return
    side = np.cross(d, g)
    a0 = unit(side + g * .35)                                                                # the back of the hand looks this way
    e = np.cross(d, a0)
    for i in range(4):                                                                       # the fingers, one over the other round the grip
        m = q + d * (.030 + .036 * i)
        w = np.radians(np.linspace(-40, 215 - 6 * i, b.R(9, 4) + 1))
        P = m + (a0 * np.cos(w)[:, None] + e * np.sin(w)[:, None]) * .031 - d * (.006 * np.linspace(0, 1, len(w)))[:, None]
        b.limb(P, lambda t: .0205 - .005 * t + .0022 * np.cos(t * 6 * math.pi), "glove", j, 6, up=d, tag="glove")
    w = np.radians(np.linspace(-30, -170, b.R(6, 3) + 1))
    b.limb(q + d * .112 + (a0 * np.cos(w)[:, None] + e * np.sin(w)[:, None]) * .038 - d * (.03 * np.linspace(0, 1, len(w)))[:, None], lambda t: .017 - .004 * t, "glove", j, 6, up=d, tag="glove")
    hand = q + d * .080 + a0 * .036 - e * .012
    down = unit(a0 * .75 - e * .30 - Y * 1.0)
    b.limb(np.array([hand - down * .030, hand, hand + down * .035, hand + down * .075]), lambda t: np.interp(t, [0, .3, .75, 1], [.026, .048, .046, .036]), "glove", j, 8, squash=.62, up=a0, tag="glove")
    c = np.array([hand + down * (.060 + .175 * t) for t in np.linspace(0, 1, b.R(5, 2) + 1)])
    b.limb(c, lambda t: .037 + .040 * t ** 1.4, "cuff", j, 10, up=a0, tag="glove")
    b.limb(np.array([c[-1] - down * .008, c[-1] + down * .008]), lambda t: 0 * t + .080, "gilt", j, 10, up=a0, tag="glove")
    for i, (w, l) in enumerate(((-.9, .15), (.5, .21), (1.9, .12))):
        o = unit(a0 * math.cos(w) + np.cross(down, a0) * math.sin(w))
        b.rag(c[-1] + o * .055 - down * .05, down + o * .12, np.cross(down, o), l + .05, .10, f"rag{i % 2}", j, curl=.015, tag="glove")


def through(b, L):
    """One went right through the tail."""
    T, z = L.trunk, -2.56
    c, o, *_ = T.on(z, 70)
    e, u, *_ = T.on(z - .05, -104)
    d, j = unit(e - c), L.f.like([0, .6, z])
    b.torn(c + o * .012, o, j)
    b.torn(e + u * .012, u, j, turn=1.)
    b.sword(c, -d, Z + Y * .5, j, blade=.23, w=.066, guard=.24, grip=.17, kind="black", pommel="disc", bend=.03, root=-.08)
    b.blade(e - d * .06 + d * .40 * np.linspace(0, 1, b.R(5) + 1)[:, None], Z + Y * .5, .064, .016, "sword", j, lambda a: 1 - a ** 3, "sword")


# ------------------------------------------------------------------------------------------------ plates and scales
def plates(b, L):
    """Broad plates down the middle, each over the next, with the double keel of a crocodile."""
    T = L.trunk
    step = .185 * b.big
    rows = [(z, .85 * min(float(ROW(z - .08)) - .02, .33)) for z in np.arange(SADDLE[0] + .02, -1.78, -step)] + [(z, float(np.interp(z, [1.0, 1.4, 1.75], [.30, .22, .15]))) for z in np.arange(1.70, SADDLE[1] + .10, -step * .82)]
    for i, (z, wide) in enumerate(rows):
        if wide < .05:
            continue
        x, v = np.linspace(-1, 1, 2 * b.R(8, 2) + 1), np.linspace(0, 1, b.R(4, 1) + 1)
        P = np.zeros((len(x), len(v), 3))
        for a, q in enumerate(x):
            zz = z - step * 1.34 * v * (1 - .22 * abs(q) ** 2.2) + .02
            phi = np.degrees(np.arctan2(q * wide, T.r(zz, 0)))
            keel = .040 * np.exp(-((abs(q) - .52) / .13) ** 2) + .010 * math.exp(-(q / .10) ** 2)
            P[a] = T.at(zz, phi, .018 + .030 * v ** 1.2 + keel * (.25 + .75 * v ** .8) - .020 * ss(.93, 1, abs(q)))
        j = L.f.like(T.at(z - step * .5, 0))
        b.grid(P, f"scute{(0, 1, 2, 1, 2)[i % 5] if i else 0}", j, np.stack(np.meshgrid(np.abs(x), v, indexing="ij"), -1), Y, tag="plate")
        if b.lod < 2:                                                                        # its rolled edge
            b.limb(P[:, -1] - Y * .002, lambda t: 0 * t + .0085, "gilt", j, 5, tag="edge")


def scales(b, L, r):
    T, big = L.trunk, .150 * b.big
    size = lambda z: float(np.interp(z, [-4.24, -3.0, -1.6, 1.0, 1.7], [.42, .72, 1, 1, .74]))
    rows, z = [], SADDLE[1] + .03                                                             # from the saddle forward: the last ones lie on its cloth
    while z < 1.73:
        rows, z = [z] + rows, z + big * size(z) * .74
    z = SADDLE[0] + .075                                                                     # and from it back: the first ones begin under its cloth
    while z > -4.24:
        rows, z = rows + [z], z - big * size(z) * .74
    for i, z in enumerate(rows):
        small, half = size(z), float(HALF(z))
        R = float(T.r(z, 45))
        turn = np.linspace(0, 179, 90)                                                       # evenly spaced along the skin, not by the angle: the tail is a blade, high and thin
        way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(T.at(z, turn), axis=0), axis=1))]
        step = big * small * .82
        inner = math.degrees(math.atan2(max(0, float(np.interp(z, [-1.80, -1.4, -.05, 1.0, 1.4, 1.75], [-.2, .16, .27, .25, .17, .10]))), R)) if z > -1.75 else 0
        n = int(np.interp(half, turn, way) / step)
        for q in range(-n - 1, n + 2):
            far, more = (q + .5 * (i % 2)) * step, r.uniform(-1, 1, 2)
            phi = math.copysign(float(np.interp(abs(far), way, turn)), far)
            if not inner <= abs(phi) <= half:
                continue
            c, o, ahead, side = T.on(z, phi)
            heat, k = .98 - .80 * min(1, abs(phi) / half), 1 - .10 * abs(phi) / 100
            b.scale(c + o * (.012 + (.012 * ss(1.35, 1.0, z) if z > 0 else 0)), o, -ahead, big * small * k, big * small * 1.62 * k, pick(r, heat), L.f.like(c), bow=1 / R * .7, tip=.024 * small, keel=.012, roll=3 * more[0], tag="scale")


def crest(b, L):
    for i, z in enumerate(np.arange(-3.32, -4.30, -.15 * b.big ** .5)):
        c, *_ = L.trunk.on(z, 0)
        a, h = np.linspace(0, 1, b.R(7, 2) + 1)[:, None], .31 - .12 * (-3.32 - z)
        b.blade(c - Y * .05 + Y * (h + .05) * a - Z * h * .95 * a ** 1.5, Z, .155 * b.big ** .5, .030, "crest", L.f.like(c), lambda a: (1 - a ** 1.7) * (.82 + .18 * np.sin(math.pi * np.clip(a * 1.6, 0, 1))), "crest")


# ------------------------------------------------------------------------------------------------ the mask
NAPE, NOSE = 1.66, 3.20
EDGE = curve([1.66, 1.74, 1.85, 1.98, 2.10, 2.20, 2.28, 2.36, 2.44, 2.54, 2.68, 2.84, 3.00, 3.10, 3.20], [12, 30, 50, 66, 70, 58, 44, 44, 58, 74, 82, 84, 80, 56, 14])   # how far round the head the steel goes: it leaves the eye, the teeth and the nostrils free
BROW = curve([1.66, 1.74, 1.85, 2.0, 2.15, 2.30, 2.45, 2.65, 2.85, 3.0, 3.20], [7, 17, 28, 37, 40, 39, 36, 33, 30, 25, 8])                                             # the one long line, from the nostril over the eye to the nape


def brow_line(u):
    """Where the brow runs in the mask's picture: u from the nape to the nose -> share of the way from the middle to the edge."""
    z = NAPE + (NOSE - NAPE) * np.asarray(u)
    return BROW(z) / EDGE(z)


def face(L, z, t, d=0.):
    """A place on the mask: t from -1 (its right edge) over the middle to 1. Smooth from the ridge up to the brow, then it falls off sharply: a dragon looks out from under it."""
    z, t = np.broadcast_arrays(np.asarray(z, float), np.asarray(t, float))
    phi = np.abs(t) * EDGE(z)
    q = phi - BROW(z)
    line = np.where(q < 0, np.exp(q / 9), np.exp(-q / 2.6))
    high = .020 + .044 * np.exp(-((z - 2.26) / .19) ** 2)
    keel = .022 * np.clip(1 - phi / 8, 0, 1) ** 1.1 * ss(1.80, 2.15, z) * ss(NOSE, 3.02, z) * (1 + .35 * np.cos((z - 2.2) * 2 * math.pi / .105) * ss(2.35, 2.5, z))
    lip = .010 * ss(.86, 1., np.abs(t)) * ss(2.42, 2.6, z) * ss(3.16, 3.0, z)
    cheek = .012 * np.exp(-((z - 2.06) / .10) ** 2) * np.exp(-((phi - 58) / 9) ** 2)
    return L.trunk.at(z, np.sign(t) * phi, .012 + line * high * ss(NAPE, 1.92, z) * ss(NOSE, 2.98, z) + keel + lip + cheek + d)


def mask(b, L):
    j = b.w("head")
    n = b.R(24, 3)
    z = np.linspace(NAPE, NOSE, b.R(60, 7) + 1)
    x = np.linspace(0, 1, n + 1)
    x = np.r_[-x[:0:-1], x]
    ZZ, XX = np.meshgrid(z, x, indexing="ij")
    if b.lod < 3:                                                                            # one row of corners runs exactly along the brow, so its edge stays sharp
        k = np.abs(XX)
        m, s0 = int(round(n * .56)), brow_line((ZZ - NAPE) / (NOSE - NAPE))
        i = np.abs(np.arange(-n, n + 1))[None]
        XX = np.sign(XX) * np.where(i <= m, i / m * s0, s0 + (1 - s0) * np.maximum(i - m, 0) / (n - m)) + 0 * k
    b.grid(face(L, ZZ, XX), "mask", j, np.stack([(ZZ - NAPE) / (NOSE - NAPE), np.abs(XX)], -1), Y, tag="mask")
    for s in (1, -1):
        if b.lod < 3:                                                                        # its thickness: the edge turned down to the skin, a gold wire on it
            A = face(L, z, s * 1.)
            b.grid(np.stack([A, face(L, z, s * 1.02, -.026)], 1), "mask", j, np.stack([np.stack([(z - NAPE) / (NOSE - NAPE)] * 2, 1), np.tile([.985, 1.], (len(z), 1))], -1), [s, 0, 0], tag="mask")
            b.limb(A, lambda a: 0 * a + .0070, "gilt", j, 5, tag="edge")
        if b.lod < 2:                                                                        # short teeth along its lip, between the animal's own
            for k, c in enumerate(np.linspace(2.60, 3.02, 9)):
                p, q = face(L, c, s * .985), face(L, c, s * 1.02, -.020)
                long, a = (.052, .030, .042)[k % 3], np.linspace(0, 1, b.R(4, 1) + 1)[:, None]
                d = unit(np.array([s * .10, -1, .0]))
                b.blade(p - d * .010 + d * long * a + X * s * .004 - Z * long * .30 * a ** 2, Z, .026, .016, "tooth", j, tag="tooth")
        # the brow runs out behind the head into a horn that lies along the neck
        g = lambda c, d: face(L, c, s * float(brow_line((c - NAPE) / (NOSE - NAPE))), d)
        p = [g(2.34, -.020), g(2.16, -.004), g(1.98, .012), g(1.82, .026)] + [L.trunk.at(c, s * f, d) for c, f, d in ((1.64, 42, .070), (1.50, 45, .085), (1.36, 48, .092), (1.24, 50, .115))]
        P = spline(p, b.R(24, 5) + 1)
        W = np.array([b.w("head") * (1 - k) + L.f.like(q) * k for q, k in zip(P, ss(1.72, 1.25, P[:, 2]))])
        a = np.linspace(0, 1, len(P))
        T, q = unit(np.gradient(P, axis=0)), (np.interp(a, [0, .12, .30, .55, 1], [.02, .040, .050, .036, .0]))[:, None]
        F = unit(np.cross(T, Y) * s + Y * .35)
        F = unit(F - T * (F * T).sum(1, keepdims=True))
        B = np.cross(T, F)
        B = B * np.sign(B[:, 1:2])
        if b.lod == 3:
            G = np.stack([P + F * q, P - F * q], 1)
        else:
            G = np.stack([P + F * q, P + (F * .45 + B * .62) * q, P + B * q * .78 - F * q * .15, P - F * q * .8 + B * q * .1, P - B * q * .4, P + F * q], 1)
        b.grid(G, "horn", np.repeat(W, G.shape[1], 0), None, P if b.lod < 3 else Y, tag="horn")
        fins(b, L, s)


def fins(b, L, s):
    """Folded fins behind the cheek, along the neck: what the dragon spreads when it is angry. They bend with the neck."""
    n, T = 13, L.trunk
    ribs = []
    for k in range(4):
        f0, f1, z1 = 58 + 11 * k, 60 + 13 * k, 1.20 + .075 * k
        ribs.append(spline([T.at(1.82, s * f0, .004), T.at((1.82 + z1) / 2, s * (f0 + f1) / 2, .060), T.at(z1, s * f1, .055 + .012 * (k % 2))], n))
    W = [np.array([L.f.like(q) for q in p]) for p in ribs]
    if b.lod < 2:
        b.limb(spline([p[0] + (p[1] - p[0]) * .1 for p in ribs], b.R(9, 3) + 1), lambda a: .011 + 0 * a, "gilt", W[1][0], 5, tag="edge")
    i = np.linspace(0, n - 1, b.R(8, 2) + 1).astype(int)
    for p, w in zip(ribs, W):
        bent(b, p[i], w[i], np.cross(p[-1] - p[0], X))
    for p, q, w, x in zip(ribs, ribs[1:], W, W[1:]):
        u = np.linspace(0, 1, b.R(4, 1) + 1)
        cut = lambda P, a: np.stack([np.interp(np.linspace(0, (n - 1) * (1 - .22 * math.sin(math.pi * a) ** .8), len(i)), np.arange(n), P[:, c]) for c in range(P.shape[1])], 1)
        P = np.array([cut(p, a) * (1 - a) + cut(q, a) * a + [s * -.012 * math.sin(math.pi * a), 0, 0] for a in u])
        V = np.array([cut(w, a) * (1 - a) + cut(x, a) * a for a in u])
        b.grid(P, "fin", (V / V.sum(-1, keepdims=True)).reshape(-1, V.shape[-1]), soft=True, tag="fin")


def bent(b, P, W, flat, w=.026):
    """A rib that bends with what is under it."""
    a = np.linspace(0, 1, len(P))
    T = unit(np.gradient(P, axis=0))
    F = np.broadcast_to(np.asarray(flat, float), P.shape)
    F = unit(F - T * (F * T).sum(1, keepdims=True))
    B, q = np.cross(T, F), np.maximum(1 - a ** 2.5, 1e-3)[:, None]
    G = np.stack([P + F * w / 2 * q, P + B * w * .35 * q, P - F * w / 2 * q, P - B * w * .35 * q, P + F * w / 2 * q], 1)
    b.grid(G, "rib", np.repeat(W, 5, 0), None, P, tag="rib")


# ------------------------------------------------------------------------------------------------ the legs
def lame(b, T, h, long, wide, isl, joint, lift=.016, point=.35, back=1., tag="lame"):
    """A plate bent round a limb: h where it begins, long down the limb, drawn out to a point in the middle, its edge rolled over a gold wire. back: how far it goes round behind, a share of `wide` (the rider's foot is there)."""
    u, v = np.linspace(-1, 1, 2 * b.R(7, 2) + 1), np.linspace(0, 1, b.R(4, 1) + 1)
    P = np.array([[T.at(h + long * y * (1 - point * abs(x) ** 1.3), wide * x * (back if x < 0 else 1), lift + .022 * y ** 1.3 + .022 * math.exp(-(x / .13) ** 2) * (.3 + .7 * y) - .014 * ss(.9, 1, abs(x))) for y in v] for x in u])
    b.grid(P, isl, joint, np.stack(np.meshgrid(np.abs(u), v, indexing="ij"), -1), T.o, tag=tag)
    if b.lod < 2:
        b.limb(P[:, -1], lambda t: 0 * t + .0080, "gilt", joint, 5, tag="edge" if tag == "lame" else tag)


def legs(b, L, r):
    for (n, k), T in L.limb.items():
        j, upper = b.w(f"{n}_{k}"), n in ("upper_arm", "thigh")
        if upper:                                                                            # shoulder and hip: three bent plates, the uppermost lies over the next
            for i, h in enumerate((.15, .085, .02) if n == "upper_arm" else (.38, .25, .11)):            # (on the shoulder they end early: the rider's toes are near the elbow)
                lame(b, T, h, .15 if n == "upper_arm" else .20, (62, 70, 74)[i], f"scute{1 + i % 2}", j, (.010 if n == "upper_arm" else .014) + .012 * i, back=.12 if n == "upper_arm" else 1.)
            continue
        for i, h in enumerate((.12, .22, .32, .42) if b.lod < 3 else (.12, .32)):
            for q in ((-1, 0, 1) if b.lod < 2 else (0,)):
                w = .125 * (1 if q else 1.12) * (1 if b.lod < 2 else 1.6)
                c, o, up, _ = T.on(h - .02 * abs(q), q * math.degrees(w * .72 / float(T.r(h, 0))))
                b.scale(c + o * (.012 + .008 * (q == 0)), o, up, w, w * 1.35, pick(r, .25 + .22 * i + .15 * (q == 0)), j, bow=7., tip=.018, keel=.012, roll=r.uniform(-3, 3) + 6 * q, tag="leg")
        if b.lod < 3:                                                                        # elbow and knee: a cap that points up, a thorn on it, laid back
            lame(b, T, .175, -.150 if n == "forearm" else -.185, 52, "scute0", j, .012 if n == "forearm" else .018, .55, .55 if n == "forearm" else 1., "cap")
            c, o, up, _ = T.on(.085, 0)
            a = np.linspace(0, 1, b.R(6, 2) + 1)[:, None]
            b.blade(c + o * .030 + (o * .75 - up * .35 - Z * (.10 if n == "forearm" else .55)) * (.15 if n == "forearm" else .19) * a + Y * .04 * a ** 2, up, .070, .036, "thorn", j, lambda a: 1 - a ** 1.6, "thorn")


# ------------------------------------------------------------------------------------------------ what the armor does to the animal itself
def loses(name, P, F, level, L):
    """The driftwood on its hips and the twigs on its neck: the swords stand there now. One stump at the neck stays, it has grown through the steel."""
    return (P[:, 2] < 0) | (P[:, 2] > 1.27) | ((P[:, 0] > -.15) & (P[:, 2] > 0)) if name == "wood" else np.zeros(len(P), bool)


def flat(L, name, P, lead):
    """Its own scutes would come through the steel: under the plates the skin is pressed down to the smooth back."""
    if name not in PARTS:
        return P
    T, z = L.trunk, P[:, 2]
    phi = np.degrees(np.arctan2(P[:, 0], P[:, 1] - T.mid(z)))
    body = np.isin(lead, L.f.trunk) & ((z < SADDLE[0]) & (z > -4.36) | (z > SADDLE[1]) & (z < 1.72)) & (np.abs(phi) < np.where(z > 1.7, 0, HALF(z)) - 3)
    face_ = (lead == "head") & (z > NAPE) & (z < NOSE) & (np.abs(phi) < EDGE(z) - 1.5)
    r = np.hypot(P[:, 0], P[:, 1] - T.mid(z))
    want = np.where(body | face_, np.minimum(r, T.r(z, phi) + np.where(face_, -.004, .000)), r)
    k = (want / np.maximum(r, 1e-9))[:, None]
    return np.where((want < r)[:, None], np.column_stack([P[:, 0] * k[:, 0], T.mid(z) + (P[:, 1] - T.mid(z)) * k[:, 0], z]), P)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(4)
    plates(b, L)
    scales(b, L, r)
    rows = sail(b, L, r)
    strips(b, L, rows)
    glove(b, *rows[1][0][1:5])
    through(b, L)
    crest(b, L)
    mask(b, L)
    legs(b, L, r)
    return L
