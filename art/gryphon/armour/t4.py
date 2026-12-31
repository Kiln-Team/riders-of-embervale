# SPDX-License-Identifier: MIT
"""Steel Barding on the gryphon. It tore the dragon no knight could kill out of the sky. The dragon's steel hand still clutches its breast, bitten off at the wrist; out of the swords in the dragon's back and the cloaks between them
it made itself the eagle's tail it never had; and the rest of the dragon it wears where a gryphon needs it: over the lion's croup and thighs, on the shoulders, down the nape and along the arms of its wings.

What stands off stays where neither wings nor rider ever come (measured over all 238 clips): between the folded wings, over the tail, on the breast."""
import json
import math
from pathlib import Path

import numpy as np

from croc.armour.shapes import NARROW, X, Y, Z, curve, lerp, spline, ss, unit
from croc.armour.t4 import lame, pick

from .body import Lay

SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture
COVERS = ("croup", "haunch", "nape", "shoulder", "wing", "mask", "palm", "finger", "leg", "cap", "brow")
NECK = ("spine_004", "spine_005", "spine_006", "neck_001", "neck_002", "neck_003", "neck_004")


def SPLIT(v):
    """A scale at the edge of a patch: its root is a point too, so no cut end shows."""
    return np.interp(v, [0, .16, .36, .58, .82, 1], [.10, .62, .96, 1., .70, 0])


def along(T, pts, n):
    """A line on a surface through these places (h, degrees round it): places, outwards, ahead."""
    q = np.asarray(pts, float) * [1, .0085]
    q = spline(np.column_stack([q, 0 * q[:, 0]]), n)[:, :2] / [1, .0085]
    C = T.at(q[:, 0], q[:, 1])
    N = np.array([T.on(*p)[1] for p in q])
    A = unit(np.gradient(C, axis=0))
    return C, unit(N - A * (N * A).sum(1, keepdims=True)), A


# ------------------------------------------------------------------------------------------------ the tail it never had
FAN = [(0, 1.77, .080), (1, 1.73, .078), (2, 1.65, .074), (3, 1.53, .068)]                    # which one from the middle, how far back its point is, how broad
KINDS = {-3: ("black", "ball"), -2: ("teal", "disc"), -1: ("brown", "ball"), 0: ("teal", "spike"), 1: ("black", "disc"), 2: ("brown", "disc"), 3: ("teal", "ball")}


def fan(b, L, r):
    """Seven swords, points out, in two layers as feathers lie; the cloaks of the dead between them; a gilt rope round their grips."""
    j, T, ribs = b.w({"pelvis": 1.}), L.trunk, {}
    for i in range(-3, 4):
        k, end, w = FAN[abs(i)]
        s, low = np.sign(i), abs(i) % 2
        z0 = (-.835, -.900)[low]
        c = T.at(z0, 12.5 * i, .058 - .012 * low - .004 * k)
        e = np.array([s * (.122 * k + .003 * k * k), 1.975 - .036 * k * k, -end])
        d = unit(e - c)
        flat = unit(np.cross(d, unit(Y + X * s * .24 * k)))
        n = b.R(8, 2) + 1
        t = np.linspace(0, 1, n)
        P = c + (e - c) * t[:, None] + unit(np.cross(flat, d)) * (.030 * np.sin(math.pi * t) * -1)[:, None]
        if np.cross(flat, d)[1] < 0:
            P = c + (e - c) * t[:, None] + unit(np.cross(flat, d)) * (.030 * np.sin(math.pi * t))[:, None]      # it bows up in the middle, like a feather
        b.blade(P, flat, w, .016, "sword" if i % 3 else "sword1", j, lambda a: np.interp(a, [0, .1, .55, .82, .93, 1], [.86, .84, 1., .92, .58, 0]), "sword")
        kind, pommel = KINDS[i]
        b.hilt(c, -d, flat, np.cross(-d, flat), j, .150, .120, kind, pommel, -.012, 0., "hilt")
        ribs[i] = P
    for i in range(-3, 3):
        web(b, ribs[i], ribs[i + 1], ("wing2", "wing0", "fin", "wing1", "fin", "wing3")[i + 3], j, i)
    if b.lod < 3:
        for z, d in ((-.712, .082), (-.728, .080), (-.744, .079)) if b.lod < 2 else ((-.728, .084),):
            a = np.linspace(-47, 47, b.R(26, 8) + 1)
            P = T.at(z, a, d - .050 * ss(34, 47, np.abs(a)) + .007 * np.cos(np.radians(a * 360 / 12.5)) * ss(44, 38, np.abs(a)))
            b.limb(P, lambda t: 0 * t + .0085, "gilt", j, 6, up=Z, tag="tie")
        for s in (1, -1):                                                                     # its two ends hang down beside the croup
            c = T.at(-.728, s * 47, .032)
            b.rag(c, T.on(-.728, s * 60)[3] * s - Z * .5, -Z + Y * .2, .26 - .05 * s, .085, f"rag{int(s > 0)}", j, None, .6, .02, "tie")


def web(b, A, B, isl, j, i):
    """The cloak between two swords: laced to them, torn at its hem, hanging through a little."""
    u, v = np.linspace(0, 1, b.R(6, 2) + 1), np.linspace(0, 1, b.R(8, 2) + 1)
    n = len(A)
    g = lambda P, x: np.stack([np.interp(x * (n - 1), np.arange(n), P[:, k]) for k in range(3)], 1)
    P = np.zeros((len(u), len(v), 3))
    for a, x in enumerate(u):
        e = math.sin(math.pi * x)
        reach = .085 + (.80 - .15 * e ** .7 + .03 * math.sin(i * 5 + x * 9)) * v
        P[a] = g(A, reach) * (1 - x) + g(B, reach) * x - Y * (.020 * e * np.sin(math.pi * (.1 + .8 * v)))[:, None] - Y * .005
    b.grid(P, isl, j, np.stack(np.meshgrid(u, .10 + .90 * v, indexing="ij"), -1), soft=True, tag="web")


# ------------------------------------------------------------------------------------------------ the dragon's hand
def finger(b, L, r, pts, w0, w1, claw, lift=.030, tag="finger", roll=0.):
    """One steel finger along the breast: plates over its back, knuckles, and a claw that goes in between the feathers."""
    n = b.R(26, 5) + 1
    C, N, A = along(L.neck, pts, n)
    B = np.cross(N, A)
    k = np.linspace(0, 1, n)
    knot = sum(np.exp(-((k - q) / .065) ** 2) for q in (.02, .40, .74))
    hw = lerp(w0, w1, k) / 2 * (1 + .16 * knot)
    hh = hw * .66
    P = C + N * (lift + .014 * np.sin(math.pi * k) + .010 * knot - .016 * ss(.78, 1, k))[:, None]
    W = L.f.skin(C, NECK)
    m = max(4, b.R(12, 4)) + 1
    g = np.linspace(0, 2 * math.pi, m)
    b.grid(P[:, None] + (B[:, None] * np.cos(g)[None, :, None]) * hw[:, None, None] + (N[:, None] * np.sin(g)[None, :, None]) * hh[:, None, None], "finger", np.repeat(W, m, 0), np.stack(np.meshgrid(k, np.abs(g / math.pi - 1), indexing="ij"), -1), P, tag=tag)
    if b.lod < 3:                                                                            # plates over its back, each over the next, the knuckles with the largest
        long = float(np.linalg.norm(np.diff(P, axis=0), axis=1).sum())
        for i, x in enumerate(np.arange(.0, .93, .050 / long * b.big ** .8)):
            q = x * (n - 1)
            at = lambda M: np.array([np.interp(q, np.arange(n), M[:, c]) for c in range(M.shape[1])])
            p, o, a, w, h, kn = at(P), unit(at(N)), unit(at(A)), float(np.interp(q, np.arange(n), hw)), float(np.interp(q, np.arange(n), hh)), float(np.interp(q, np.arange(n), knot))
            b.scale(p + o * h * .80 - a * .016, o, a, w * 2.06, .086 * b.big ** .6 + .016 * kn, pick(r, .22 + .66 * x + .16 * kn), at(W), lift=.004, tip=.012, keel=.010 + .010 * kn, bow=.92 / w, tag=tag)
    t = np.linspace(0, 1, b.R(9, 3) + 1)[:, None]                                            # the claw: along, then down and in
    a, o, e = A[-1], N[-1], P[-1]
    Q = e - a * .012 + a * (claw * 1.25 * np.sin(t * 1.25) / .95) + o * (.060 * np.sin(math.pi * np.clip(t * 1.05, 0, 1)) - .060 * t ** 2.6)
    b.limb(Q, lambda x: np.interp(x, [0, .10, .22, .6, 1], [hw[-1] * .95, hw[-1] * 1.06, hw[-1] * .90, hw[-1] * .52, .001]), "horn", W[-1], 9, .78, up=o, tag="claw")


YY, HALFS = [0, .18, .55, .85, 1], [13., 15., 23., 28., 26.]                                # how broad its back is


def hand(b, L, r):
    """It comes from below, between the forelegs, turned a little, and lies over the ring of the breast strap. The thumb went the other way round."""
    T = L.neck
    turn = lambda h: 5. - 14. * (h - .55)
    side, v = np.linspace(-1, 1, 2 * b.R(9, 2) + 1), np.linspace(0, 1, b.R(10, 3) + 1)
    H = .405 + .345 * v
    half = np.interp(v, YY, HALFS)
    prof = lambda x, y: .012 + (.050 + .020 * math.sin(math.pi * min(1, y * 1.1))) * np.sqrt(np.maximum(1 - np.abs(x) ** 2.6, 0)) + .012 * ss(.62, .92, y) * np.cos(x * math.pi * 2 * 1.75) * (np.abs(x) < .86)
    P = np.array([[T.at(h + .010 * (1 - x * x), turn(h) + x * a, prof(x, y)) for h, a, y in zip(H, half, v)] for x in side])
    W = L.f.skin(P.reshape(-1, 3), NECK)
    b.grid(P, "palm", W, np.stack(np.meshgrid((side + 1) / 2, v, indexing="ij"), -1), Z, tag="palm")
    step = .052 * b.big ** .8                                                                  # its back in scales, toward the fingers
    for i, h in enumerate(np.arange(.425, .715, step)):
        y = (h - .405) / .345
        a = float(np.interp(y, YY, HALFS))
        w = .072 * b.big
        g = math.degrees(w * .80 / float(T.r(h, 0)))
        m = int(a * .92 / g) + 1
        for q in range(-m, m + 1):
            x = (q + .5 * (i % 2)) * g / a
            if abs(x) > .90:
                continue
            c, o, up, _ = T.on(h, turn(h) + x * a)
            o = unit(o + X * x * .45)
            b.scale(T.at(h, turn(h) + x * a, prof(x, y) - .002), o, up, w, .098 * b.big ** .6, pick(r, .10 + .45 * y), L.f.like(c, NECK), lift=.004, tip=.012, keel=.009, bow=3.5, roll=r.uniform(-3, 3) - 10 * x, tag="palm")
    for pts, w0, w1, claw in ((((.715, -14), (.80, -30), (.845, -50), (.840, -70)), .106, .074, .135), (((.740, -7), (.86, -15), (.97, -23), (1.070, -27)), .112, .078, .150),
                              (((.740, 8), (.87, 12), (.99, 15), (1.09, 14)), .112, .078, .150), (((.715, 20), (.80, 35), (.855, 52), (.865, 71)), .104, .072, .135)):
        finger(b, L, r, pts, w0, w1, claw)
    finger(b, L, r, ((.500, 16), (.505, 32), (.535, 48), (.585, 61)), .108, .076, .125)          # the thumb
    # bitten off: the wrist, its torn edge, a last strip of cloak in it
    j = b.w({"spine_006": .7, "neck_001": .3})
    c0, o, up, _ = T.on(.43, turn(.43))
    d = unit(-Y * .96 - Z * .20 - X * .13)
    m = max(6, b.R(18, 6)) + 1
    g = np.linspace(0, 2 * math.pi, m)
    e1 = unit(X - d * (X @ d))
    e2 = np.cross(d, e1)
    e2 = e2 if e2[2] > 0 else -e2
    c0 = c0 + o * .030
    rows = [(.0, 1.0), (.05, .97), (.09, 1.02), (.12, 1.08)] if b.lod < 2 else [(.0, 1.), (.12, 1.05)]
    tear = lambda a: .016 * np.sin(a * 5 + 1) + .010 * np.sin(a * 11)
    S = np.stack([c0 + d * ((q + (tear(g) if i == len(rows) - 1 else 0 * g))[:, None]) + (e1 * np.cos(g)[:, None] * .088 + e2 * np.sin(g)[:, None] * .060) * f for i, (q, f) in enumerate(rows)], 1)
    b.grid(S, "wrist", j, np.stack(np.meshgrid(np.linspace(0, 1, m), [q / .12 for q, _ in rows], indexing="ij"), -1), np.repeat(c0[None], m, 0), tag="wrist")
    if b.lod < 3:
        S2 = np.stack([S[:, -1], c0 + d * .045 + (e1 * np.cos(g)[:, None] * .070 + e2 * np.sin(g)[:, None] * .045), np.repeat((c0 + d * .030)[None], m, 0)], 1)
        b.grid(S2, "back", j, None, d, tag="wrist")
        for i, a in enumerate(np.linspace(0, 2 * math.pi, 9)[:-1]):                              # scales at the edge, bent outwards
            q = e1 * math.cos(a) + e2 * math.sin(a) * .8
            b.scale(c0 + d * (.055 + .012 * (i % 2)) + (e1 * math.cos(a) * .088 + e2 * math.sin(a) * .060), unit(q - d * .1), d + unit(q) * .22, .066 * b.big ** .5, .098, f"scale{(1, 4, 2, 6, 0, 5, 3, 7)[i]}", j, lift=.004, tip=.018, keel=.008, bow=4., roll=r.uniform(-9, 9), tag="wrist")
        b.rag(c0 + d * .06 - o * .010, d - o * .12, e1, .27, .085, "rag0", j, None, .5, .03, "wrist")
        b.rag(c0 + d * .06 + e1 * .03, d + e1 * .22, e1 + e2 * .8, .19, .065, "rag1", j, None, .5, .02, "wrist")


# ------------------------------------------------------------------------------------------------ the mask
NAPE, NOSE = 1.055, 1.665
EDGE = curve([1.055, 1.12, 1.20, 1.28, 1.36, 1.43, 1.49, 1.54, 1.59, 1.63, 1.665], [10, 20, 26, 27, 29, 37, 47, 52, 44, 28, 8])     # how far round the head the steel goes: between the tufts, out over the brows, a point on the beak's root
BROW = curve([1.055, 1.12, 1.20, 1.28, 1.36, 1.43, 1.49, 1.54, 1.59, 1.63, 1.665], [5, 11, 15, 17, 20, 28, 38, 42, 34, 19, 5])


def brow_line(u):
    """Where the brow runs in the mask's picture: u from the nape to the nose -> share of the way from the middle to the edge."""
    z = NAPE + (NOSE - NAPE) * np.asarray(u)
    return BROW(z) / EDGE(z)


def face(L, z, t, d=0.):
    """A place on the mask: t from -1 (its right edge) over the middle to 1."""
    z, t = np.broadcast_arrays(np.asarray(z, float), np.asarray(t, float))
    phi = np.abs(t) * EDGE(z)
    q = phi - BROW(z)
    line = np.where(q < 0, np.exp(q / 9), np.exp(-q / 3.0))
    high = .006 + .016 * np.exp(-((z - 1.52) / .07) ** 2)
    keel = .012 * np.clip(1 - phi / 8, 0, 1) ** 1.1 * ss(NAPE, 1.20, z) * ss(NOSE, 1.60, z)
    return L.head.at(z, np.sign(t) * phi, .010 + line * high * ss(NAPE, 1.15, z) * ss(NOSE, 1.60, z) + keel + d)


def mask(b, L, r):
    j, n = b.w("head"), b.R(18, 3)
    z = np.linspace(NAPE, NOSE, b.R(44, 7) + 1)
    x = np.linspace(0, 1, n + 1)
    x = np.r_[-x[:0:-1], x]
    ZZ, XX = np.meshgrid(z, x, indexing="ij")
    if b.lod < 3:                                                                            # one row of corners runs exactly along the brow, so its edge stays sharp
        m, s0 = int(round(n * .62)), brow_line((ZZ - NAPE) / (NOSE - NAPE))
        i = np.abs(np.arange(-n, n + 1))[None]
        XX = np.sign(XX) * np.where(i <= m, i / m * s0, s0 + (1 - s0) * np.maximum(i - m, 0) / (n - m))
    b.grid(face(L, ZZ, XX), "mask", j, np.stack([(ZZ - NAPE) / (NOSE - NAPE), np.abs(XX)], -1), Y, tag="mask")
    for s in (1, -1):
        if b.lod < 3:
            A = face(L, z, s * 1.)
            b.grid(np.stack([A, face(L, z, s * 1.02, -.016)], 1), "mask", j, np.stack([np.stack([(z - NAPE) / (NOSE - NAPE)] * 2, 1), np.tile([.985, 1.], (len(z), 1))], -1), [s, 0, 0], tag="mask")
            b.limb(A, lambda a: 0 * a + .0048, "gilt", j, 5, tag="edge")
        # from the brow a long steel feather goes back over the eye, under the tuft, and a shorter one lies under it
        for k, (z0, p0, z1, p1, w, up) in enumerate(((1.565, 47, 1.225, 74, .060, .020), (1.52, 57, 1.265, 92, .046, .012))[:2 if b.lod < 2 else 1]):
            t = np.linspace(0, 1, b.R(9, 3) + 1)
            C = L.head.at(lerp(z0, z1, t), s * (lerp(p0, p1, t) - 5 * np.sin(math.pi * t)), up + .010 * t ** 2 - .008 * (1 - t) ** 2)
            o = np.array([L.head.on(float(q), s * float(p))[1] for q, p in zip(lerp(z0, z1, t), lerp(p0, p1, t))])
            A = unit(np.gradient(C, axis=0))
            b.blade(C, unit(np.cross(o, A)), w, .012, "thorn" if k else "rib", j, lambda a: np.interp(a, [0, .12, .4, .75, 1], [.30, .80, 1., .66, 0]), "brow")
    # behind the head it breaks up into scales


def nape(b, L, r):
    """Long narrow scales down the back of the neck, like its own hackles, to where the rider's hands are."""
    T, step = L.neck, .060 * b.big ** .7
    names = NECK + ("head",)
    for i, h in enumerate(np.arange(.90, 1.445, step)):
        half = float(np.interp(h, [.90, .98, 1.1, 1.24, 1.33, 1.44], [18, 40, 58, 56, 52, 46]))
        w = .074 * b.big
        g = math.degrees(w * .78 / float(T.r(h, 180)))
        m = int(half / g) + 1
        for q in range(-m, m + 1):
            a = (q + .5 * (i % 2)) * g
            if abs(a) > half:
                continue
            c, o, up, _ = T.on(h, 180 + a)
            b.scale(c + o * .012, o, -up, w, .165 * b.big ** .5, pick(r, .42 + .5 * abs(a) / half), L.f.like(c, names), lift=.004, tip=.014, keel=.010, bow=4., leaf=None if b.lod > 1 else SPLIT if abs(a) + g > half else NARROW, tag="nape")
    for i, z in enumerate((1.075, 1.13) if b.lod < 3 else (1.10,)):                             # and up under the end of the mask, so that the neck can bend
        for a in ((-54, -36, -18, 0, 18, 36, 54), (-45, -27, -9, 9, 27, 45))[i]:
            c, o, ahead, side = L.head.on(z, a)
            b.scale(c + o * .002, o, -ahead - o * (.30, .16)[i] + side * np.sign(a) * .10, w, (.135, .150)[i] * b.big ** .5, pick(r, .40 + .5 * abs(a) / 54), L.f.like(c, names), lift=.003, tip=.004, keel=.006, bow=4., leaf=None if b.lod > 1 else SPLIT if abs(a) > 40 else NARROW, tag="nape")


def shoulders(b, L, r):
    """On each shoulder rows of long scales, like the feathers they lie on: the lowest first."""
    T, W = L.neck, L.f
    names = NECK + ("shoulder_L", "shoulder_R", "upper_arm_L", "upper_arm_R")
    for i, (h, lo, hi, n, w, l) in enumerate(((.36, 74, 100, 3, .110, .165), (.46, 66, 104, 4, .110, .170), (.56, 70, 106, 4, .108, .165), (.66, 78, 108, 4, .098, .150), (.75, 88, 110, 3, .086, .130))):
        for a in np.linspace(lo, hi, n if b.lod < 3 else 2):
            for s in (1, -1):
                c, o, up, side = T.on(h, s * a)
                b.scale(c + o * (.010 + .003 * i), o, -up - Z * .25, w * b.big ** .6, l, pick(r, .95 - .12 * i), W.like(c, names), lift=.006, tip=.020, keel=.012, bow=3., roll=r.uniform(-3, 3), leaf=SPLIT if b.lod < 2 and (i == 4 or a in (lo, hi)) else None, tag="shoulder")


# ------------------------------------------------------------------------------------------------ the lion's half
HALF = curve([-1.36, -1.24, -1.12, -1.0, -.88, -.76, -.66, -.56], [44, 64, 80, 86, 80, 62, 42, 24])


def croup(b, L, r):
    T = L.trunk
    z, i = -.575, 0
    while z > -1.345:
        size = float(np.interp(z, [-1.30, -1.1, -.6], [.72, .95, 1.]))
        w, half = .108 * b.big * size, float(HALF(z))
        g = math.degrees(w * .80 / float(T.r(z, 20)))
        m = int(half / g) + 1
        for q in range(-m, m + 1):
            a = (q + .5 * (i % 2)) * g
            if abs(a) > half:
                continue
            c, o, ahead, side = T.on(z, a)
            k = abs(a) / half
            to = T.at(max(z - w * 1.3, -1.36), a) - c                                              # along the rump, as it falls away
            to = unit(to) if -z < 1.32 else -ahead - o * .25
            b.scale(c + o * .012, o, to + side * .42 * np.sign(a) * k, w * (1 - .08 * k), w * 1.62, pick(r, .24 + .66 * k ** 1.4 + .30 * ss(-1.1, -1.3, z)), L.f.like(c), bow=2.4, tip=.018, keel=.012, roll=r.uniform(-4, 4), leaf=SPLIT if b.lod < 2 and abs(a) + g > half else None, tag="croup")
        z, i = z - .080 * b.big ** .85 * size, i + 1


def haunch(b, L, r):
    """Down the outside of each thigh in long rows that run together at the knee, and two bent plates below the hock."""
    for s, k in ((1, "L"), (-1, "R")):
        T, j = L.limb["thigh", k], f"thigh_{k}"
        names = (f"thigh_{k}", "pelvis", f"lower_leg_{k}")
        for i, h in enumerate(np.arange(.04, .53, .070 * b.big ** .85)):
            half = float(np.interp(h, [.04, .25, .53], [60, 58, 22]))
            w = float(np.interp(h, [.03, .5], [.112, .086])) * b.big
            g = math.degrees(w * .80 / float(T.r(h, 0)))
            m = int(half / g) + 1
            for q in range(-m, m + 1):
                a = (q + .5 * (i % 2)) * g - 6
                if abs(a + 6) > half or a > 40:                                                   # in front the flank folds
                    continue
                c, o, down, side = T.on(h, a)
                e = abs(a + 6) / half
                b.scale(c + o * .010, o, down - side * .28 * np.sign(a + 6) * e, w, w * 1.58, pick(r, .32 + .35 * e + .75 * h), L.f.like(c, names), bow=2.6, tip=.016, keel=.012, roll=r.uniform(-4, 4), leaf=SPLIT if b.lod < 2 and (e > .72 or i == 0) else None, tag="haunch")
        T, j = L.limb["hind_foot", k], b.w(f"hind_foot_{k}")                                    # below the hock two bent plates, as on the forelegs
        for i, h in enumerate((.165, .095) if b.lod < 3 else (.12,)):
            lame(b, T, h, .135, (70, 78)[i], f"scute{1 + i}", j, .008 + .010 * i, point=.60, back=1., tag="leg")


def forelegs(b, L, r):
    """Where the feathers end and the eagle's scales begin: a cuff of three bent plates, the lowest with the longest point."""
    for s, k in ((1, "L"), (-1, "R")):
        T, j = L.limb["forearm", k], b.w(f"forearm_{k}")
        for i, h in enumerate((.36, .285, .21) if b.lod < 3 else (.28,)):
            lame(b, T, h, .150 if b.lod < 3 else .24, (72, 78, 84)[i], f"scute{i % 3}", j, .008 + .010 * i, point=.62, back=1., tag="leg")
        if b.lod < 3:
            c, o, down, _ = T.on(.225, 0)
            t = np.linspace(0, 1, b.R(6, 2) + 1)[:, None]
            b.blade(c + o * .030 + (o * .62 - down * .72) * .072 * t + Y * .012 * t ** 2, down, .052, .028, "thorn", j, lambda a: 1 - a ** 1.6, "thorn")


# ------------------------------------------------------------------------------------------------ the wings, the tail
def wings(b, L, r):
    """Three short rows along the arm, as its coverts lie, from plain steel at the shoulder to the colours of the fire at the wrist; the dragon's thumb claw at the wrist."""
    T = L.wing
    for row, (back, w, l, x0, x1, heat, out) in enumerate(((.215, .118, .175, .52, 2.16, .24, .42), (.125, .110, .160, .44, 2.13, .40, .36), (.045, .100, .140, .40, 2.06, .55, .30))):
        if b.lod == 3 and row != 1:
            continue
        step = w * .82 * b.big
        for i, x in enumerate(np.arange(x0 + .5 * step * (row % 2), x1, step)):
            u = (x - x0) / (x1 - x0)
            z = float(T.edge(x)) - back
            for s in (1, -1):
                c, o, a, f = T.on(s * x, z)
                o = unit(o + Y * .25)
                q = [T.top(x + d * out, z - d) for d in (.02, l * .7)]                             # from its feathers there to those under its point
                if None in q:
                    continue
                c, to = np.array([c[0], q[0] + .004 * row, c[2]]), unit(np.array([s * out * l * .7, q[1] - q[0], -l * .7 + .02]))
                b.scale(c, unit(o - to * (o @ to)), to, w * b.big * (1 - .10 * u), l * b.big ** .5 * (1 - .12 * u), pick(r, heat + .62 * u ** 1.4), T.skin([c], "arm")[0], lift=.004, tip=.012, keel=.011, bow=1.4, roll=r.uniform(-3, 3), tag="wing")
    for s, k in ((1, "L"), (-1, "R")):
        x = 2.13
        c = T.at(s * x, float(T.edge(x)) - .030, -.006)
        W = T.skin([c], "arm")[0]
        t = np.linspace(0, 1, b.R(9, 3) + 1)[:, None]
        P = c + (Z * .70 + X * s * .70) * .098 * np.sin(t * 1.35) - Y * .040 * t ** 2 + X * s * .025 * t ** 2
        b.limb(P, lambda q: np.interp(q, [0, .12, .3, .7, 1], [.020, .023, .019, .011, .001]), "horn", W, 9, .85, up=Y, tag="claw")
        if b.lod < 2:
            for q, e in ((.12, .0050), (.20, .0042)):
                i = int(q * (len(P) - 1) + .5)
                g = np.linspace(0, 2 * math.pi, b.R(14, 6) + 1)
                A = unit(P[1] - P[0])
                U = unit(Y - A * (Y @ A))
                V = np.cross(A, U)
                b.limb(c + (P[1] - P[0]) * q * 6 + (U * np.cos(g)[:, None] + V * np.sin(g)[:, None]) * .023, lambda t: 0 * t + e, "gilt", W, 5, up=A, tag="gilt")


def tail(b, L, r):
    """A dragon's ridge that runs out on the lion's tail; before the tuft a gilt ring with a strip of cloak tied in it."""
    T = L.tail
    tails = [j for j in L.f.joints if j.startswith("tail")]
    names = tails + ["pelvis"]
    for i, z in enumerate(np.arange(-1.34, -2.62, -.070 * b.big ** .9)):
        u = max(-1.62 - z, 0) / 1.0
        root = float(ss(-1.86, -1.40, z))                                                      # at its root the ridge is a whole coat of scales: it comes out of the croup
        w = (lerp(.092, .054, u) + .012 * root) * b.big ** .7
        half = lerp(50, 104, root) if b.lod < 2 else 100 * root
        g = lerp(48, math.degrees(w * .80 / max(float(T.r(z, 0)), .05)), root)
        m = int(half / g) + 1
        for q in range(-m, m + 1):
            a = (q + .5 * (i % 2) * (root > .02)) * g
            if abs(a) > half:
                continue
            c, o, ahead, side = T.on(z, a, .03)
            o = unit(o - ahead * (o @ ahead))
            k = min(abs(a) / 100, 1)
            mid = abs(a) < 8 and root <= .02
            b.scale(c + o * .007, o, -ahead + side * np.sign(a) * .22 * k * root, w * (1 if mid else .82 + .14 * root), (lerp(.135, .085, u) + .015 * root) * b.big ** .4 * (1 if mid else .86), pick(r, .25 + .6 * u + .3 * k),
                    L.f.like(c, names), bow=8. - 4 * root, tip=(.022 if mid else .011) * (1 - .4 * u), keel=.012, leaf=SPLIT if b.lod < 2 and (abs(a) + g > half) else None, tag="tail")
    if b.lod < 3:
        g = np.linspace(0, 360, b.R(20, 8) + 1)
        for z, e in ((-3.13, .011), (-3.16, .008)):
            P = T.at(z, g, .012)
            b.limb(P, lambda t: 0 * t + e, "gilt", L.f.like(P[0], tails), 6, up=Z, tag="ring")
        c, o, ahead, side = T.on(-3.15, 30)
        j = L.f.like(c, tails)
        b.rag(c + o * .010, -ahead * .75 + o * .45, side, .25, .075, "rag1", j, "tail_012", .7, .03, "ring")
        c, o, ahead, side = T.on(-3.15, -60)
        b.rag(c + o * .010, -ahead * .8 + o * .25, side, .19, .060, "rag0", j, "tail_012", .7, .02, "ring")


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(11)
    croup(b, L, r)
    fan(b, L, r)
    haunch(b, L, r)
    hand(b, L, r)
    shoulders(b, L, r)
    nape(b, L, r)
    mask(b, L, r)
    forelegs(b, L, r)
    wings(b, L, r)
    tail(b, L, r)
    return L
