# SPDX-License-Identifier: MIT
"""Steel Barding on the salamander: the knights gave up and threw the dragon into the forge, and it went to sleep in there. Its scales ran down its sides and set as drops that never quite went cold, the swords in its back came out
soft, the knights' cloaks grew on behind its cheeks as three pairs of gills and along its tail as a newt's fin, and the smith's tongs still hold on to its tail. Between the drops its own skin stays free, and what glows in it."""
import json
import math
from pathlib import Path

import numpy as np

from croc.armour.shapes import X, Y, Z, curve, lerp, spline, ss, unit
from croc.armour.t4 import cloak, lame, pick

from .body import SADDLE, Lay
from .melt import Melt

SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture
NECK = ("neck_001", "neck_002", "neck_003", "neck_004", "head")


# ------------------------------------------------------------------------------------------------ steel that ran
def drip(b, L, T, way, w, isl, joint=None, n=11, tag="drip", names=None, thick=1., neck=.46):
    """A run of steel down a surface T, from way[0] to way[-1] (each: along it, round it in degrees), with a drop at its end; w = how wide it begins. It goes with the skin under it, or with one joint."""
    q = spline(np.column_stack([np.asarray(way, float), np.zeros(len(way))]), b.R(n, 3) + 1)[:, :2]
    k = np.linspace(0, 1, len(q))
    k = k + .16 * np.sin(math.pi * k) * k                                                    # closer together towards the drop
    q = np.column_stack([np.interp(k, np.linspace(0, 1, len(q)), q[:, c]) for c in (0, 1)])
    C = T.at(q[:, 0], q[:, 1])
    N = np.array([T.on(*p)[1] for p in q])
    A = unit(np.gradient(C, axis=0))
    N = unit(N - A * (N * A).sum(1, keepdims=True))
    B = np.cross(N, A)
    drop = np.sqrt(np.maximum(1 - ((k - .86) / .14) ** 2, 0))
    wide = w * np.where(k > .86, .80 * drop, np.interp(k, [0, .22, .52, .70, .86], [1.15, .82, neck, .58 if neck < .58 else neck, .80]))
    high = w * thick * np.where(k > .86, .56 * drop, np.interp(k, [0, .22, .52, .70, .86], [.0, .24, .26, .38, .56]))
    x = np.linspace(-1, 1, (7, 5, 3, 3)[b.lod])
    P = C[:, None] + B[:, None] * (wide[:, None] / 2 * x)[..., None] + N[:, None] * (high[:, None] * np.sqrt(np.maximum(1 - x ** 2, 0)) - .006 * np.abs(x) ** 3 + (0, .004, .010, .016)[b.lod])[..., None]
    W = np.repeat(L.f.skin(C, names), len(x), 0) if joint is None else joint
    b.grid(P, isl, W, np.stack(np.meshgrid(k, (x + 1) / 2, indexing="ij")[::-1], -1), tag=tag, up=np.repeat(N, len(x), 0))


def back(b, L, r):
    """From the saddle back: one skin of steel that left the bright spots open and hangs down the flanks in drops; along the ridge the scales it was still stand out of it."""
    m, T = L.melt, L.trunk
    m.sheet(b, L, "melt", (.024, .038, .065, .15)[b.lod], (.0095, .012, .016, 0)[b.lod])
    if b.lod == 3:
        return
    for k, (p, q, rad) in enumerate(m.runs if b.lod < 2 else m.runs[::2]):
        way = [(z, float(m.round_(z, a))) for z, a in (p, (p + q) / 2, q)]
        drip(b, L, T, way, rad * 2.5, f"drip{k % 3}")
    z, i = SADDLE[0] + .03, 0
    while z > -3.02:
        size = float(np.interp(z, [-3.1, -2.4, -1.5, -.6], [.55, .72, .95, 1.])) * b.big ** .7
        step = .118 * size
        across = float(np.interp(z, [-3.0, -1.7, -1.3, -.5], [.12, .22, .25, .30]))
        n = int(across / (step * .86))
        for q in range(-n, n + 1):
            x = (q + .5 * (i % 2)) * step * .86
            if abs(x) > across or m.inside(z - step * .55, x) < .030 or m.inside(z - step * 1.35, x) < .012:
                continue
            k = abs(x) / across
            c, o, ahead, side = T.on(z, float(m.round_(z, x)))
            b.scale(c + o * (.015 - .006 * k), o, -ahead + side * .30 * np.sign(x) * k, step * 1.02, step * 1.62, pick(r, .12 + .30 * k + .25 * r.random()), L.f.like(c), bow=2.4, tip=.020 * (1 - .5 * k), keel=.012, roll=r.uniform(-4, 4), tag="scale")
        z, i = z - step * .92, i + 1


# ------------------------------------------------------------------------------------------------ the swords
def soft_sword(b, L, z, phi, lean, turn, long, joint=None, w=.070, kind="brown", pommel="ball", guard=.25, start=(0, 1, -.25), curl=1.7, rust=None):
    """A sword that went soft in the fire: it rises, then it hangs its head. lean: which way it falls; turn: how far round, in degrees; curl: over 1 = most of the bend near the hilt."""
    c, o, *_ = L.trunk.on(z, phi)
    j = L.f.like(c) if joint is None else joint
    d0, to = unit(np.asarray(start, float) * 1.0 + o * .35), np.asarray(lean, float)
    g = unit(np.cross(d0, to))
    e = np.cross(g, d0)
    n = b.R(13, 3) + 1
    a = np.linspace(0, 1, n)
    q = np.radians(turn) * a ** curl
    D = d0 * np.cos(q)[:, None] + e * np.sin(q)[:, None]
    P = c - d0 * .10 + np.vstack([np.zeros(3), np.cumsum((D[1:] + D[:-1]) / 2, 0)]) * ((long + .10) / (n - 1))
    b.torn(c + o * .012, o, j, turn=phi)
    b.blade(P, g, w, .018, "sword", j, lambda t: .84 + .20 * np.sin(math.pi * np.clip(t * 1.3 - .2, 0, 1)) ** 2, "sword")
    b.hilt(P[-1], unit(D[-1]), g, np.cross(D[-1], g), j, guard, .17, kind, pommel, .02, 0., "sword")
    return P, D, g, j


def swords(b, L):
    straight = L.trunk.on(-.72, 7)
    j = L.f.like(straight[0])
    b.torn(straight[0] + straight[1] * .012, straight[1], j, turn=.6)
    q, d, g, h = b.sword(straight[0], (.10, 1, -.42), X + Z * .3, j, blade=.34, w=.074, guard=.27, kind="teal", pommel="disc", root=-.10)      # one of them the fire could do nothing to
    p = b.knot(q, d, g, .085, j, (0, -.6, -1))
    b.rag(p, (.12, -.75, -.75), Y * .5 + X * .6, .40, .12, "rag0", j, None, .6, tag="strip")
    for s in (1, -1):                                                                       # two pairs that did: they hang their heads to both sides
        soft_sword(b, L, -.70, s * 23, (s, .25, -.30), 122 + 6 * s, .56, kind=("brown", "black")[s > 0], pommel=("ball", "disc")[s > 0], w=.072)
        soft_sword(b, L, -1.24, s * 17, (s * .9, .15, -.70), 128 - 5 * s, .45, kind=("teal", "brown")[s > 0], pommel=("spike", "ball")[s > 0], w=.064, guard=.22)


HIGH = curve([-3.62, -3.3, -2.9, -2.4, -1.95, -1.68, -1.52], [.10, .17, .25, .33, .31, .20, .09])     # a newt's fin: how high it stands


def fin(b, L, r):
    """Along the tail: the dragon's own spines and two daggers, a cloak from one to the next."""
    rows = []
    for k, z in enumerate((-1.52, -1.74, -1.98, -2.23, -2.48, -2.73, -2.98, -3.22, -3.44, -3.62)):
        c, o, *_ = L.trunk.on(z, 0)
        h, j = float(HIGH(z)) * r.uniform(.94, 1.08), L.f.like(c)
        d = unit(Y * 1. - Z * (.62 + .10 * r.uniform(-1, 1)) + X * .05 * (-1) ** k)
        if k in (2, 5):                                                                     # a dagger
            q, d, g, _ = b.sword(c, d, Z + Y * .5, j, blade=h - .02, w=.050, guard=.16, grip=.11, kind=("teal", "brown")[k // 5], pommel=("ball", "spike")[k // 5], root=-.05)
        else:
            a = np.linspace(0, 1, b.R(7, 2) + 1)[:, None]
            b.blade(c - d * .04 + d * (h + .10) * a - Z * .05 * a ** 2, Z + Y * .4, .046 if b.lod < 3 else .07, .026, "rib", j, lambda t: 1 - .92 * t ** 1.6, "rib")
            q, g = c + d * (h + .03), unit(np.cross(X, d))
        rows.append((c, q, d, g, j, z))
    for i, (p, q) in enumerate(zip(rows, rows[1:])):
        cloak(b, p, q, ("fin", "wing1", "wing0", "fin", "wing3", "fin")[i % 6], (-1) ** i, .030)


# ------------------------------------------------------------------------------------------------ the gills
ROOTS = ((1.44, 32, (.62, .92, -.40), .36), (1.46, 56, (.92, .62, -.46), .48), (1.45, 80, (1.0, .34, -.50), .42))      # where on the neck, which way, how long


def gills(b, L):
    """Three pairs, as the young salamander has them: a ringed stalk with a feather of torn cloak on three sides."""
    for s in (1, -1):
        for k, (z, phi, to, long) in enumerate(ROOTS):
            c, o, *_ = L.trunk.on(z, s * phi)
            d, j = unit(np.array(to) * [s, 1, 1]), L.f.like(c, NECK)
            n = 25
            a = np.linspace(0, 1, n)[:, None]
            P = c - o * .02 + (o * .55 + d) / 1.35 * long * a - Z * .20 * a ** 2 + Y * (.10 if k < 2 else .13) * a ** 2      # out first, then swept back
            W = np.array([lerp(j, b.w("neck_002"), .30 * float(t)) for t in a[:, 0]])
            i = np.unique(np.round(np.linspace(0, n - 1, b.R(14, 3) + 1)).astype(int))
            T = unit(np.gradient(P, axis=0))
            U = unit(np.cross(T, -Z + .3 * Y))
            m = max(3, b.R(8, 3)) + 1
            g = np.linspace(0, 2 * math.pi, m)
            V = np.cross(T, U)
            R = np.interp(a[:, 0], [0, .08, .5, 1], [.050, .040, .027, .006])
            b.grid(P[i][:, None] + (U[i][:, None] * np.cos(g)[None, :, None] + V[i][:, None] * np.sin(g)[None, :, None]) * R[i][:, None, None], "horn", np.repeat(W[i], m, 0), None, P[i], tag="gill")
            if b.lod < 2:
                for e_, w_ in ((.016, .0105), (.040, .0070)):
                    q_ = np.linspace(0, 2 * math.pi, b.R(18, 6) + 1)
                    m_ = c + T[1] * e_
                    b.limb(m_ + (U[1] * np.cos(q_)[:, None] + V[1] * np.sin(q_)[:, None]) * (.047 + .003 * (e_ < .02)), lambda t: 0 * t + w_, "gilt", j, 6, up=T[1], tag="gill")
            behind = unit(-Z * 1. - T * (T @ -Z)[:, None])                                   # the feather: its rows stand back, up and down from the stalk
            side = np.cross(T, behind)
            side = side * np.sign(side[:, 1:2] + 1e-9)
            for e, (lean, wide) in enumerate(((.95, .21), (-.75, .19), (.10, .17)) if b.lod < 2 else ((.95, .22), (-.75, .20)) if b.lod < 3 else ((.5, .24),)):
                f = unit(behind * math.cos(lean) + side * math.sin(lean))
                u, v = np.linspace(.05, .99, b.R(11, 3) + 1), np.linspace(0, 1, b.R(4, 1) + 1)
                ii = u * (n - 1)
                at = lambda A: np.stack([np.interp(ii, np.arange(n), A[:, q]) for q in range(A.shape[1])], 1)
                p, ff, tt, ww = at(P), at(f), at(T), at(W)
                w_ = wide * np.interp(u, [.05, .30, .75, 1], [.62, 1., .92, .55])
                S = p[:, None] + ff[:, None] * (w_[:, None] * v)[..., None] + tt[:, None] * (w_[:, None] * .30 * v ** 1.4)[..., None] - Y * (.030 * v ** 2 * (1 + .5 * np.sin(u * 17 + e)[:, None]))[..., None] + np.cross(ff, tt)[:, None] * (.012 * np.sin(u * 23 + 2 * e)[:, None] * v)[..., None]
                uv = np.stack(np.meshgrid(u if (k + e) % 2 else 1 - u, .04 + .96 * v, indexing="ij"), -1)
                b.grid(S, f"hem{(k + e + (s < 0)) % 2}", np.repeat(ww, len(v), 0), uv, soft=True, tag="gill", up=np.broadcast_to(np.cross(ff, tt)[:, None], S.shape))


# ------------------------------------------------------------------------------------------------ the mask
NAPE, NOSE = 1.50, 2.375
EDGE = curve([1.50, 1.56, 1.64, 1.72, 1.80, 1.90, 2.00, 2.08, 2.16, 2.24, 2.31, 2.375], [30, 48, 62, 62, 52, 47, 50, 60, 62, 46, 28, 8])       # how far round the head the steel goes: it leaves the eyes, the nostrils and the smile free
BROW = curve([1.50, 1.60, 1.72, 1.80, 1.90, 2.00, 2.10, 2.20, 2.30, 2.375], [16, 30, 40, 42, 41, 41, 38, 28, 16, 5])                          # the one long line, from the nose over the eye to the nape


def brow_line(u):
    """Where the brow runs in the mask's picture: u from the nape to the nose -> share of the way from the middle to the edge."""
    z = NAPE + (NOSE - NAPE) * np.asarray(u)
    return BROW(z) / EDGE(z)


def face(L, z, t, d=0.):
    """A place on the mask: t from -1 (its right edge) over the middle to 1."""
    z, t = np.broadcast_arrays(np.asarray(z, float), np.asarray(t, float))
    phi = np.abs(t) * EDGE(z)
    q = phi - BROW(z)
    line = np.where(q < 0, np.exp(q / 10), np.exp(-q / 3.2))
    high = .012 + .030 * np.exp(-((z - 1.90) / .16) ** 2)
    keel = .016 * np.clip(1 - phi / 9, 0, 1) ** 1.1 * ss(NAPE, 1.68, z) * ss(NOSE, 2.25, z)
    return L.trunk.at(z, np.sign(t) * phi, .012 + line * high * ss(NAPE, 1.62, z) * ss(NOSE, 2.22, z) + keel + d)


def mask(b, L, r):
    j, n = b.w("head"), b.R(22, 3)
    z = np.linspace(NAPE, NOSE, b.R(48, 7) + 1)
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
            b.grid(np.stack([A, face(L, z, s * 1.02, -.022)], 1), "mask", j, np.stack([np.stack([(z - NAPE) / (NOSE - NAPE)] * 2, 1), np.tile([.985, 1.], (len(z), 1))], -1), [s, 0, 0], tag="mask")
            b.limb(A, lambda a: 0 * a + .0065, "gilt", j, 5, tag="edge")
        if b.lod < 2:                                                                        # its lower edge ran too, before and behind the eye
            for z0, long, w in ((1.60, 22, .040), (1.665, 34, .048), (1.735, 17, .036), (2.105, 15, .034), (2.165, 24, .040)):
                p0 = float(EDGE(z0)) - 2
                drip(b, L, L.trunk, [(z0, s * p0), (z0 + .004, s * (p0 + long * .5)), (z0 - .006, s * (p0 + long * r.uniform(.85, 1.1)))], w, f"drip{int(r.integers(3))}", j, 9, "mask")
    # behind the head the mask breaks up into scales that lie over the neck, down to where the gills grow
    for i, (z0, half) in enumerate(((1.375, 27), (1.44, 25), (1.515, 24))):
        n = int(half / 11)
        for q in range(-n, n + 1):
            phi = (q + .5 * (i % 2)) * 12.5
            if abs(phi) > half:
                continue
            c, o, ahead, _ = L.trunk.on(z0, phi)
            b.scale(c + o * (.012 + .004 * i), o, -ahead, .092 * b.big ** .5, .135, pick(r, .75 - .3 * abs(phi) / half), L.f.like(c, NECK), bow=2.5, tip=.016, keel=.012, tag="scale")


# ------------------------------------------------------------------------------------------------ the legs
def legs(b, L, r):
    for (n, k), T in L.limb.items():
        j = b.w(f"{n}_{k}")
        if n in ("upper_arm", "thigh"):                                                      # shoulder and hip: three bent plates, the uppermost lies over the next, and what ran out from under them
            front = n == "upper_arm"
            for h, phi, dh, dphi, w in ((.17, -46, .12, -24, .050), (.24, -10, .11, -4, .056), (.21, 34, .11, 18, .048)) if front else ((.30, -44, .13, -22, .052), (.38, -4, .11, 4, .058), (.33, 36, .12, 20, .050)):
                if b.lod < 3:
                    drip(b, L, T, [(h - .03, phi), (h + dh * .5, phi + dphi * .6), (h + dh, phi + dphi)], w, f"drip{int(r.integers(3))}", j, 9, "leg")
            for i, h in enumerate((.135, .070, .005) if front else (.250, .165, .080)):
                lame(b, T, h, .135 if front else .165, (58, 66, 70)[i], "scute1", j, .012 + .011 * i, point=.45, back=.62 if front else 1.)
        else:
            front = n == "forearm"
            for i, h in enumerate((.10, .175, .25) if b.lod < 3 else (.14,)):
                for q in ((-1, 0, 1) if b.lod < 2 else (0,)):
                    w = .118 * (1 if q else 1.14) * (1 if b.lod < 2 else 1.6)
                    c, o, up, _ = T.on(h - .02 * abs(q), q * math.degrees(w * .74 / float(T.r(h, 0))))
                    b.scale(c + o * (.010 + .008 * (q == 0)), o, up, w, w * 1.35, pick(r, .25 + .25 * i + .15 * (q == 0)), j, bow=6., tip=.014, keel=.012, roll=r.uniform(-3, 3) + 7 * q, tag="leg")
            if b.lod < 3:
                for phi, long, w in ((-46, .11, .036), (-22, .16, .042), (6, .12, .038), (30, .17, .044), (52, .10, .034)):
                    drip(b, L, T, [(.29, phi), (.29 + long * .5, phi * 1.03), (min(.29 + long, .44), phi * 1.06)], w, f"drip{int(r.integers(3))}", j, 8, "leg")
                lame(b, T, .155, -.150 if front else -.170, 50, "scute1", j, .016, .55, tag="cap")


# ------------------------------------------------------------------------------------------------ what the smith left in it
def tongs(b, L):
    """The smith tried to pull it out by its tail. He let go first."""
    z = -3.70
    m, half = np.array([0, float(L.trunk.mid(z)), z]), float(L.trunk.r(z, 90)) + .010
    j = L.f.like(m + Y * .1)
    up = unit([0, 1., -.62])
    v = m + up * .46                                                                        # the rivet
    n = b.R(10, 3)
    for s in (1, -1):
        jaw = spline([v + X * s * .012 * -1, v - up * .10 + X * s * .085, m + up * .17 + X * s * (half + .055), m + up * .03 + X * s * (half + .038), m - up * .075 + X * s * (half + .004)], n + 1)
        w = np.interp(np.linspace(0, 1, n + 1), [0, .5, .85, 1], [.034, .031, .036, .024])
        b.limb(jaw, lambda t: w, "iron", j, 6, .72, up=Z, tag="tongs")
        rein = spline([v + X * s * .010, v + up * .10 - X * s * .050, v + up * .36 - X * s * .105, v + up * .62 - X * s * .085 + Z * .02 * s], n + 1)
        g = np.interp(np.linspace(0, 1, n + 1), [0, .2, .9, 1], [.034, .027, .021, .025])
        b.limb(rein, lambda t: g, "iron", j, 6, up=Z, tag="tongs")
    b.limb(np.array([v - Z * .055, v - Z * .046, v + Z * .046, v + Z * .055]), lambda t: np.interp(t, [0, .1, .9, 1], [.012, .042, .042, .012]), "iron", j, 8, up=X, tag="tongs")


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(7)
    L.melt = Melt(L.trunk, flesh)
    back(b, L, r)
    swords(b, L)
    fin(b, L, r)
    gills(b, L)
    mask(b, L, r)
    legs(b, L, r)
    tongs(b, L)
    return L
