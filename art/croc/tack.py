# SPDX-License-Identifier: MIT
"""The crocodile's saddle, light and its own kind: a quilted pad over the plates of its back, a low seat of leather with a roll in front and behind, two horns to hold on to instead of reins (its mouth
stays free), a peg of old bone on each side for the feet, two girths, and a rolled blanket behind. Made with the horse's own tools (art/model/forge.py), painted with its leather (paint_leather.py).

  blender -b --factory-startup --python-exit-code 1 --python art/croc/tack.py -- <film.npz> <clay.npz> <work>
 (art/kit/model/tack.py: what it writes; the space it is built in)"""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit.model import tack as t  # noqa: E402
import forge as f  # noqa: E402
from forge import R, Part, Surf, curve, lerp, raysurf, resample, spline, ss  # noqa: E402
from kit.model.tack import L, cord, over, tube  # noqa: E402

t.begin("croc", middle=.80, along=(-.6, 1.6), joint="spine_005")
ZC, foot, hand = t.ZC, t.foot, t.hand


# ------------------------------------------------------------------------------------------------ the pieces
FRONT, BACK = curve([0, .35, .6, 1], [-.93, -.88, -.70, -.60]), curve([0, .35, .6, 1], [.02, .02, .0, -.05])      # the pad's ends, from the back's middle down to its hem
seat_z = curve([-.90, -.82, -.72, -.62, -.50, -.38, -.28, -.20, -.13], [1.555, 1.530, 1.492, 1.468, 1.460, 1.470, 1.502, 1.555, 1.605])
half = curve([-.90, -.60, -.45, -.13], [.150, .175, .195, .215])
Y0, Y1 = -.885, -.140


def pad(T):
    n, m = R(18, 5), R(12, 3)
    a, el = np.linspace(0, 1, 37), np.linspace(90, 6, 29)
    t = np.linspace(0, 1, 29)
    O = np.zeros((37, 29, 3))
    O[..., 1] = lerp(FRONT(t)[None], BACK(t)[None], a[:, None])
    O[..., 2] = ZC
    e = np.radians(el)
    D = np.zeros_like(O)
    D[..., 0], D[..., 2] = np.cos(e), np.sin(e)
    away = lambda x: np.stack([x[..., 0], 0 * x[..., 0], x[..., 2] - ZC], -1)
    S = Surf(raysurf(T, O, D, .034, 9, hold=.016), out=away)
    p = Part("pad", L, "near", mirror=True)
    W = lambda U, V: -.010 * np.clip(1 - np.minimum.reduce([U, 1 - U, 1 - V]) / .07, 0, 1) ** 2
    p.plate(S.moved(W), n, m, "pad", thick=.018, lip=.012, edges="uUV", kind="pad")
    return S


def seat(S):
    ny, ne = 45, 41
    yy, t = np.linspace(Y0, Y1, ny), np.linspace(0, 1, ne)
    low = curve([0, .15, .40, .65, .85, 1], [58, 47, 42, 42, 46, 57])(np.linspace(0, 1, ny))      # the skirt's lower edge, degrees over the trunk's middle
    P = np.zeros((ny, ne, 3))
    for i, y in enumerate(yy):
        k = np.linspace(0, 1.9, 120)
        x = k * half(y)
        z = seat_z(y) - .105 * k ** 2.0 + .012 * np.exp(-((y + .74) / .05) ** 2) * ss(.3, .9, k) - .05 * np.maximum(k - 1.2, 0) ** 2
        an, rr = np.degrees(np.arctan2(z - ZC, x)), np.hypot(x, z - ZC)
        o = np.argsort(an)
        E = lerp(90., low[i], t)
        rs = np.interp(E, an[o], rr[o])
        d = np.stack([np.cos(np.radians(E)), 0 * E, np.sin(np.radians(E))], -1)
        rf = np.empty(ne)                                                                          # the pad under it, along the same rays
        for j in range(ne):
            r = np.linspace(.3, .75, 46)
            h = np.array([over(S, y, max(d[j, 0] * v, 0)) for v in r[::3]])
            up = ZC + d[j, 2] * r[::3] - h
            rf[j] = np.interp(0, up, r[::3]) if (np.diff(up) > 0).all() else r[::3][np.abs(up).argmin()]
        rf = f.blur(rf[:, None], 3)[:, 0] + .012
        w = .020
        P[i] = np.array([0, y, ZC]) + d * ((rs + rf + np.sqrt((rs - rf) ** 2 + w * w)) / 2)[:, None]
    P = lerp(P, f.blur(P, 4), .8)
    P[:, 0, 0] = 0                                                                                 # both halves meet in the middle
    Q = Surf(P, out=(0, 0, 1))
    p = Part("seat", L, "seat", mirror=True)
    p.plate(Q, R(16, 5), R(13, 4), "seat", thick=.012, lip=.012, edges="uUV", kind="seat")
    B = np.linspace(0, 1, 60)
    cord(Q.at(B, 0 * B + 1), Q.normal(B, 0 * B + 1), 22)
    # in front and behind it is closed down to the pad, stuffed, with a thick roll along the edge
    for name, u, s, lean, r in (("front", 0., -1, .030, .024), ("back", 1., 1, .055, .030)):
        k = np.linspace(0, 1, 33)
        A, N = Q.at(0 * k + u, k), Q.normal(0 * k + u, k)
        g = np.linspace(0, 1, 9)
        G = np.empty((33, 9, 3))
        for i in range(33):
            z = min(over(S, A[i, 1], A[i, 0]) + .004, A[i, 2] - .002)
            ends = 1 - k[i] ** 3                                                                     # it runs out into the skirt's corner
            G[i, :, 0], G[i, :, 2] = A[i, 0] * (1 + .06 * g * ends), A[i, 2] - .006 + (z - A[i, 2] + .006) * g
            G[i, :, 1] = A[i, 1] + s * (lean * g ** .8 + .016 * np.sin(np.pi * g)) * ends
        b = Part(name, L, "seat", mirror=True)
        b.plate(Surf(G, out=(0, s, .1)), R(13, 4), R(4, 1), name, thick=.004, lip=.004, edges="", kind="wrap")
        ro = resample(np.concatenate([A + N * (r * .25) + [0, s * .008, 0], N], 1), R(19, 6))
        ro[0, 0] = ro[0, 3] = 0
        ro[1, 2] = ro[0, 2] - .3 * (ro[0, 2] - ro[1, 2])
        uq = ro[:, 3:] / np.linalg.norm(ro[:, 3:], axis=1, keepdims=True)
        a = np.linspace(-.9, math.pi + .9, 9 if f.LOD[0] > .8 else 6 if f.LOD[0] > .4 else 4)
        Part(name + "_roll", L, "seat", mirror=True).sweep(ro[:, :3], np.stack([np.cos(a) * r, np.sin(a) * r], 1), "roll", up=uq, scale=lerp(1.0, .55, np.linspace(0, 1, len(ro)) ** 2))
    return Q


def holds(Q):
    """The two horns: bound with thong from the seat's front up past the hands, bare above."""
    x, y, z = hand + [-.030, -.070, -.018]                                                      # `hand` is the wrist: there the fist closes
    a = [[.092, y + .285, 1.455], [.096, y + .225, 1.525], [.104, y + .125, 1.580], [x - .004, y + .035, z - .030], [x, y, z], [x + .012, y - .040, z + .062]]
    b = [[x + .008, y - .030, z + .046], [x + .022, y - .058, z + .100], [x + .046, y - .070, z + .150], [x + .078, y - .060, z + .182]]
    tube("grip", a, [.032, .027, .0225, .0195, .0195, .0230], "roll", 13, 9)
    tube("horn", b, [.0200, .0185, .0140, .0085, .0015], "bone", 10, 8)


def pegs(S):
    """A bent bone from under the skirt over the pad's side, out to where the feet stand, bound where they stand, with a loop over the toes."""
    x, y, z = foot
    side = lambda h, out: float(np.interp(h, *np.array(sorted((q[2], q[0]) for q in S.P.reshape(-1, 3) if abs(q[1] - y) < .06 and q[0] > .3)).T)) + out          # how far out the pad is at that height
    out = [[side(z + .235, .000), y - .050, z + .235], [side(z + .170, .016), y - .040, z + .170], [side(z + .090, .026), y - .026, z + .090], [side(z + .020, .034), y - .014, z + .015], [x - .020, y - .004, z - .040], [x + .050, y, z - .038], [x + .098, y + .002, z - .022]]
    tube("peg", out, [.024, .026, .027, .026, .024, .022, .021, .012], "bone", 17, 8)
    tube("tread", [[x - .040, y - .008, z - .034], [x + .010, y - .002, z - .043], [x + .062, y, z - .035]], [.027, .029, .028], "roll", 6, 9)
    up = lambda P: np.stack([P[:, 0] - x, 0 * P[:, 0], P[:, 2] - z], -1)
    P = spline(np.array([[x - .050, y - .02, z - .020], [x - .056, y - .055, z + .030], [x - .036, y - .075, z + .074], [x + .002, y - .080, z + .086], [x + .046, y - .072, z + .074], [x + .074, y - .052, z + .030], [x + .068, y - .014, z - .026]]), R(15, 6))
    u = up(P)
    u /= np.linalg.norm(u, axis=1, keepdims=True)
    Part("toes", L, "seat", mirror=True).strap(P, u, .034, .005, "strap", caps=False)
    # the strap that holds the peg down on the pad
    for k in (0,):
        c = np.array(out[1])
        a = np.linspace(-.4, math.pi + .4, 9)
        P = np.stack([c[0] + 0 * a, c[1] + np.cos(a) * .040, c[2] - .012 + np.sin(a) * .036], 1)
        n = np.stack([0 * a, np.cos(a), np.sin(a)], 1)
        Part("keeper", L, "seat", mirror=True).strap(resample(P, R(9, 4)), resample(n, R(9, 4)), .036, .005, "strap", caps=False)


def girths(T, S):
    for k, y in enumerate((-.34, -.56)):
        th = np.linspace(24, -90, 41)
        P = np.array([[0, y, ZC] + (d := np.array([math.cos(math.radians(a)), 0, math.sin(math.radians(a))])) * (T.far((0, y, ZC), d) + .010) for a in th])
        r = np.hypot(P[:, 0], P[:, 2] - ZC)
        r = f.blur(np.maximum(f.blur(r[:, None], 8)[:, 0], r)[:, None], 3)[:, 0] + .026 * ss(4, 14, th)           # over the pad's hem, then on the skin
        P = np.stack([np.cos(np.radians(th)) * r, 0 * r + y, ZC + np.sin(np.radians(th)) * r], 1)
        P[-1, 0] = 0
        x = resample(P, R(16, 6))
        u = x - np.array([0, y, ZC])
        Part(f"girth{k}", L, "near", mirror=True).strap(x, u / np.linalg.norm(u, axis=1, keepdims=True), .058, .006, "strapw", caps=False)


def blanket(S):
    """Rolled up behind the seat, two straps round it."""
    y, r = -.045, .062
    x = np.linspace(0, .34, 12)
    z = np.array([over(S, y, v) for v in x])
    z = np.full(12, z.max()) - .02 * (x / .34) ** 2 + r * .92
    P = np.stack([x, 0 * x + y, z], 1)
    X = resample(P, R(8, 3))
    m = max(5, R(12, 5))
    a = np.linspace(0, 2 * math.pi, m + 1)
    p = Part("blanket", L, "seat", mirror=True)
    p.sweep(X, np.stack([np.cos(a), np.sin(a)], 1) * r, "blanket", up=(0, 0, 1), kind="felt", band=False) if False else None
    G = X[:, None] + np.stack([0 * a, np.sin(a) * r, np.cos(a) * r], 1)[None]
    p.grid(G, "blanket", flip=X, kind="pad")
    e = X[-1]
    p.lathe(e, (1, 0, 0), [(r, 0), (r * .92, .006), (r * .45, .001), (0, .004)], 12, "roll_end", kind="felt") if False else p.lathe(e, (1, 0, 0), [(r, 0), (r * .9, .007), (r * .45, .001), (0, .005)], 12, "end")
    for v in (.15, .26):
        c = np.array([v, y, float(np.interp(v, x, z))])
        b = np.linspace(-.9, 2 * math.pi - .9 - .6, 15)
        n = np.stack([0 * b, np.cos(b), np.sin(b)], 1)
        Part("belt", L, "seat", mirror=True).strap(resample(c + n * (r + .001), R(13, 5)), resample(n, R(13, 5)), .030, .005, "strap", caps=False)


def parts():
    S = pad(t.T)
    Q = seat(S)
    holds(Q), pegs(S), girths(t.T, S), blanket(S)


t.run(parts)
