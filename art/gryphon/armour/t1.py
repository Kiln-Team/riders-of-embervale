# SPDX-License-Identifier: MIT
"""Patched Hide Barding on the gryphon. A giant wanted a falcon. It made it a hood, foot straps, bells and a lure, and carried it on its glove. The gryphon scratched eyeholes into the hood, bit through the straps, put its hind legs
through two fingers of the glove and its tail through the third, and flew off in the giant's best glove as its trousers. The thumb hangs empty; in the little finger it keeps a bone for later; the cut-off fingertips sit on its shoulders.

The glove is cut out of the animal's own skin (hide.py), a thumb's breadth over it: it goes with every step and nothing comes through."""
import math

import numpy as np
from scipy.interpolate import LinearNDInterpolator
from scipy.spatial import cKDTree

from croc.armour.beast import DARK, LONG, MID, PALE, SOFT, horn  # noqa: F401
from croc.armour.shapes import NARROW, X, Y, Z, curve, lerp, spline, ss, unit

from . import hide
from .body import Lay, coat
from .hide import CROUP, END, HOOD, ROUND, TAIL, Leg, cut, eyehole, grid, hood_edge, kinds, lines, normals, patch, ragged, seams

COVERS = ("croup", "leg", "tail", "hood", "sleeve", "digit", "tip", "anklet")
CLOSED = ("croup", "leg", "tail")                                                           # under these no hair of it is ever seen
NECK = ("spine_004", "spine_005", "spine_006", "neck_001", "neck_002", "neck_003", "neck_004")
FURS = DARK + MID
TONGUE = curve([0, .30, .58, .82, 1], [1., .92, .58, .36, .04])                              # a torn piece, wide where it still hangs on


def cross(b, a, c, n, r, joint, high=.012, tag="stitch"):
    """One stitch from a to c over a hide with the normal n."""
    n = unit(n)
    if b.lod:
        b.rope(np.array([a, c]) + n * high * .5, r * 1.3, joint, "cord", 3, 150., tag, 1)
    else:
        b.rope(np.array([a - n * .004, lerp(a, c, .5) + n * high, c - n * .004]), r * 1.15, joint, "cord", 3, 150., tag, 2)


class Sheet:
    """A piece of hide: places, ways out, weights, and where each lies in its chart. One can ask it for the place at (x, y) of the chart."""

    def __init__(s, chart, V, F, N, W, x, y):
        s.chart, s.V, s.F, s.N, s.W, s.x, s.y = chart, V, F, N, W, x, y
        q = np.column_stack([x, y])
        _, i = np.unique(np.round(q, 4), axis=0, return_index=True)
        s.f, s.t, s.i = LinearNDInterpolator(q[i], np.column_stack([V, N])[i]), cKDTree(q[i]), i

    def on(s, x, y, d=0.):
        """places and ways out (nan where there is none)"""
        q = s.f(np.column_stack([np.atleast_1d(x), np.atleast_1d(y)]))
        n = unit(q[:, 3:])
        return q[:, :3] + n * np.reshape(d, (-1, 1)), n

    def w(s, x, y):
        return s.W[s.i[s.t.query(np.column_stack([np.atleast_1d(x), np.atleast_1d(y)]))[1]]]

    def draw(s, b, tag=None):
        b.add(s.V, s.F, hide.uv(s.chart, s.x, s.y), s.N, s.chart, s.W, False, tag or s.chart)

    def sewn(s, b, r=.0062, step=.071, half=.026, high=.011):
        """Crossed stitches over the seams between its hides."""
        if b.lod > 1:
            return
        for k, (c, d, i, j) in enumerate(seams(s.chart, step * (1, 1.9)[b.lod])):
            t = np.array([d[1], -d[0]]) * .013 * (-1) ** k
            q = np.array([c - d * half - t, c + d * half + t])
            P, n = s.on(q[:, 0], q[:, 1], .004)
            if np.isfinite(P).all() and np.linalg.norm(P[0] - P[1]) < .16:
                cross(b, P[0], P[1], n[0], r, s.w(*c)[0], high)

    def hair(s, b, n, r, long=.11, wide=.085, lean=.30, droop=.35, tag="fur", strips=FURS):
        """Hair where its hides have some; it lies along the chart's x."""
        a = np.linalg.norm(np.cross(s.V[s.F[:, 1]] - s.V[s.F[:, 0]], s.V[s.F[:, 2]] - s.V[s.F[:, 0]]), axis=1)
        f = s.F[np.searchsorted(np.cumsum(a) / a.sum(), r.random(n))]
        u, v = r.random((2, n))
        u, v = np.where(u + v > 1, 1 - u, u), np.where(u + v > 1, 1 - v, v)
        m = lambda A: A[f[:, 0]] * (1 - u - v).reshape((-1,) + (1,) * (A.ndim - 1)) + A[f[:, 1]] * u.reshape((-1,) + (1,) * (A.ndim - 1)) + A[f[:, 2]] * v.reshape((-1,) + (1,) * (A.ndim - 1))
        x, y = m(s.x), m(s.y)
        i, e, _ = patch(s.chart, x, y)
        k = (kinds(s.chart)[i] == "fur") & (r.random(n) < .25 + ss(.0, .05, e))
        P, N, W, x, y = m(s.V)[k], unit(m(s.N)[k]), m(s.W)[k], x[k], y[k]
        A, _ = s.on(x + .03, y)
        B, _ = s.on(x - .03, y)
        D = A - B
        ok = np.isfinite(D).all(1)
        P, N, W, D = P[ok], N[ok], W[ok], unit(D[ok])
        D = unit(D + N * lean + r.normal(0, .16, D.shape))
        b.fur(P, N, D, long * r.uniform(.75, 1.25, len(P)), wide, strips, W, seed=int(r.integers(1 << 30)), droop=droop, tag=tag)


def rim(b, V, N, W, line, r=.0075, isl="rim", d=.0, tag="rim", sides=3, step=.030):
    """A rolled edge along a line of corners."""
    P = V[line] + N[line] * d
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    n = max(6, int(l[-1] / (step * (1, 1.7, 3.2, 6)[b.lod])))
    t = np.linspace(0, l[-1], n + 1)
    f = lambda A: np.column_stack([np.interp(t, l, A[:, c]) for c in range(A.shape[1])])
    w = f(W[line])
    b.rope(f(P), r, w / w.sum(1, keepdims=True), isl, sides, 117., tag, n)
    return f(P), unit(f(N[line])), w


# ------------------------------------------------------------------------------------------------ the glove
def body_of_glove(b, L):
    """The animal's skin behind the saddle, a little smoother and a little larger, cut into the back of the glove and its three worn fingers."""
    f = L.f
    V, F, W = coat(f, b.lod)
    J = f.joints
    of = lambda *n: W[:, [J.index(q) for q in n]].sum(1)
    legs = {k: Leg(f.at, k, e) for k, e in (("L", 1), ("R", -1))}
    wl = {k: of(f"thigh_{k}", f"lower_leg_{k}", f"hind_foot_{k}") + (of(f"breech_{k}") if f"breech_{k}" in J else 0) for k in "LR"}
    tail = [j for j in J if j.startswith("tail")]
    wt = of(*tail)
    feet = [i for i, j in enumerate(J) if any(q in j for q in ("sole", "toe", "r_", "hind_foot"))]
    near = (V[:, 2] < -.10) & (V[:, 1] > .30) & (V[:, 1] < 2.0) & (W[:, [i for i, j in enumerate(J) if j.startswith("wing")]].sum(1) < .3)
    F = F[near[F].all(1)]
    N0 = normals(V, F)
    # softer than the muscles under it
    E = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    E = np.vstack([E, E[:, ::-1]])
    n = np.maximum(np.bincount(E[:, 0], minlength=len(V)), 1)[:, None]
    P = V.copy()
    for _ in range((3, 2, 1, 0)[b.lod]):
        q = np.zeros_like(P)
        np.add.at(q, E[:, 0], P[E[:, 1]])
        P = np.where(n > 2, P * .5 + q / n * .5, P)
    P = P + N0 * np.maximum(((V - P) * N0).sum(1), 0)[:, None]                                # never inside the skin
    # where each place lies in the glove
    x_leg, a_leg = np.zeros(len(V)), np.zeros(len(V))
    for k, l in legs.items():
        m = V[:, 0] * l.e > 0
        q = l(V)
        x_leg[m], a_leg[m] = q[0][m], q[1][m]
    way = np.array([[0, 1.62, TAIL + .0]] + [f.at[j] for j in tail if f.at[j][2] < TAIL - .02])
    way[0] = [0, float(L.tail.mid(-TAIL)), -TAIL]
    way = np.array([way[0]] + [f.at[j] for j in tail if f.at[j][2] < -TAIL - .02])
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))]
    fine = np.linspace(-.12, l[-1], 400)
    line = np.column_stack([np.interp(fine, l, way[:, c]) for c in range(3)])
    line[fine < 0] = way[0] - unit(way[1] - way[0]) * -fine[fine < 0][:, None]
    d, i = cKDTree(line).query(V)
    T = unit(np.gradient(line, axis=0))[i]
    x_tail = fine[i] + ((V - line[i]) * T).sum(1)
    up = unit(Y - T * T[:, 1:2])
    r_ = V - line[i]
    a_tail = np.arctan2((r_ * np.cross(up, T)).sum(1), (r_ * up).sum(1))
    phi = np.arctan2(V[:, 0], V[:, 1] - L.trunk.mid(V[:, 2]))
    wleg = np.maximum(wl["L"], wl["R"])
    leg = np.minimum((1.06 + .80 * np.abs(V[:, 0]) + .10 * (V[:, 2] + 1.0)) - V[:, 1], np.abs(V[:, 0]) - .050) + 2 * np.minimum(wleg - .25, 0)          # over 0: a finger for a leg
    tl = np.where(V[:, 2] < -1.20, x_tail - .02 + .8 * np.minimum(wt - .3, 0), -.2)
    front = CROUP + .010 * np.sin(phi * 7) - V[:, 2] + .50 * wleg * ss(1.45, 1.15, V[:, 1])
    ends = np.where((leg > -.05) & (x_leg > .3), END["leg"] + ragged(a_leg * .7) - x_leg, .5)
    ends = np.where(wt > .5, np.minimum(ends, END["tail"] + ragged(a_tail, .7) - x_tail), ends)
    val = np.minimum(front, ends)
    flare = .022 * ss(.10, .0, ends)
    lump = .0045 * (np.sin(V[:, 1] * 31 + 5 * V[:, 0]) * np.sin(V[:, 2] * 27 + 1) + np.sin(V[:, 2] * 43 + V[:, 1] * 23))
    P = P + N0 * (.016 + (0, .004, .010, .016)[b.lod] + flare + lump)[:, None]
    P, F, W, x_leg, a_leg, x_tail, a_tail, phi, leg, tl, z, e = cut(P, F, val, W, x_leg, a_leg, x_tail, a_tail, phi, leg, tl, V[:, 2], np.zeros(len(V)))[:12]
    N = normals(P, F)
    out, seam = {}, []

    def piece(name, chart, P, F, W, N, x, a, wrap):
        """Its corners in the chart; where it closes round, they are there twice."""
        w, h = hide.SIZE[chart]
        k = ROUND[chart]
        A = a[F]
        if wrap:
            A = A[:, :1] + (A - A[:, :1] + math.pi) % (2 * math.pi) - math.pi
        else:
            A = A[:, :1] + (A - A[:, :1] + math.pi) % (2 * math.pi) - math.pi
        yy = A * k if wrap else hide.fold(A * k, h / 2 - .02)
        key = np.column_stack([F.ravel(), np.round(yy.ravel(), 4)])
        _, one, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        c = F.ravel()[one]
        out[name] = Sheet(chart, P[c], back.reshape(-1, 3), N[c], W[c], x[c], yy.ravel()[one])
    R = (P, F, W, N, x_leg, a_leg, x_tail, a_tail, phi, leg, tl, z)

    def part(val, which):
        P, F, W, N, xl, al, xt, at, ph, lg, tt, z = which
        # an angle can't be halved across the back of a circle: cut its sine and cosine instead
        more = (W, N, xl, np.cos(al), np.sin(al), xt, np.cos(at), np.sin(at), np.cos(ph), np.sin(ph), lg, tt, z)
        q = cut(P, F, val, *more)
        P, F, (W, N, xl, c1, s1, xt, c2, s2, c3, s3, lg, tt, z), e = q[0], q[1], q[2:-1], q[-1]
        return (P, F, W, unit(N), xl, np.arctan2(s1, c1), xt, np.arctan2(s2, c2), np.arctan2(s3, c3), lg, tt, z), e
    t, e = part(R[10], R)
    seam.append((t, e))
    rest, _ = part(-R[10], R)
    piece("tail", "tail", t[0], t[1], t[2], t[3], t[6], t[7], True)
    for k, s in (("L", 1), ("R", -1)):
        q, e = part(np.minimum(rest[9], rest[0][:, 0] * s), rest)
        seam.append((q, e))
        piece("leg" + k, "leg", q[0], q[1], q[2], q[3], q[4], q[5], True)
    q, _ = part(-rest[9], rest)
    piece("croup", "croup", q[0], q[1], q[2], q[3], CROUP - q[11], q[8], False)
    L.whole = (P, N, W)
    L.skin_tree = cKDTree(P)
    return out, seam, lines(e_all(P, F))


def e_all(P, F):
    """The open edges of a net."""
    E = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    k, n = np.unique(np.sort(E, 1), axis=0, return_counts=True)
    return [tuple(q) for q in k[n == 1]]


def snap(L, Q, d=0., k=5):
    """Places near the glove, laid onto it: (place, way out, weights)"""
    P, N, W = L.whole
    e, i = L.skin_tree.query(np.asarray(Q, float), k=k)
    w = 1 / (e + .008) ** 2
    w = w / w.sum(-1, keepdims=True)
    n = unit((N[i] * w[..., None]).sum(-2))
    p = (P[i] * w[..., None]).sum(-2)
    q = np.asarray(Q, float)
    on = q - n * ((q - p) * n).sum(-1, keepdims=True)
    return on + n * np.reshape(d, np.shape(d) + (1,)) if np.ndim(d) else on + n * d, n, (W[i] * w[..., None]).sum(-2)


def glove(b, L, r):
    S, seam, edges = body_of_glove(b, L)
    L.S = S
    for q in S.values():
        q.draw(b)
        q.sewn(b)
    P, N, W = L.whole
    for line in edges:
        c, long = P[line].mean(0), np.linalg.norm(np.diff(P[line], axis=0), axis=1).sum()
        if long < .4:
            continue
        waist = c[1] > 1.05 and c[2] > -1.2
        if b.lod < 3:
            rim(b, P, N, W, line, .009 if waist else .0085, "rim", 0., "rim")
        if waist:
            cuff(b, L, r, P, N, W, line)
    if b.lod < 2:                                                                            # where the fingers are sewn to the hand
        for q, e in seam:
            for line in lines(e, 5):
                p, n, w = rim(b, q[0], q[3], q[2], line, .0070, "cord", .004, "seam", 3, .036)
                long = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
                for i, t in enumerate(np.arange(.03, long[-1] - .02, .072 * (1, 2)[b.lod])):
                    m = lambda A: np.array([np.interp(t, long, A[:, c]) for c in range(A.shape[1])])
                    o, a = unit(m(n)), unit(m(p[1:] - p[:-1]) if len(p) == len(long) + 1 else np.array([np.interp(t + .01, long, p[:, c]) - np.interp(t - .01, long, p[:, c]) for c in range(3)]))
                    s = np.cross(o, a)
                    v = m(w)
                    cross(b, m(p) - s * .030 - a * .010, m(p) + s * .030 + a * .010, o, .0060, v / v.sum(), .017)
    ridges(b, L, r)
    ties(b, L, r)
    thumb(b, L, r)
    pocket(b, L, r)
    for q, n in (("croup", 560), ("legL", 420), ("legR", 420)):
        S[q].hair(b, n, r)


def cuff(b, L, r, P, N, W, line):
    """The fur its cuff was trimmed with stands round the gryphon's loins."""
    p = P[line]
    long = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    f = lambda A, t: np.column_stack([np.interp(t, long, A[line][:, c]) for c in range(A.shape[1])])
    for k, (m, back, lean, side, ln, st) in enumerate(((150, .050, .75, .55, .10, DARK + MID), (150, .030, .55, 1., .12, MID + PALE[:1]), (170, .004, .38, 1.3, .13, DARK + MID + LONG))):
        t = np.sort(r.uniform(0, long[-1], m))
        q, n, w = f(P, t), unit(f(N, t)), f(W, t)
        a = unit(f(P, np.minimum(t + .02, long[-1])) - f(P, np.maximum(t - .02, 0)))
        o = np.cross(n, a)                                                                   # off the edge, to the front
        o = o * np.where(o[:, 2:] < 0, -1, 1)
        low = ss(1.0, 1.25, q[:, 1])                                                         # shorter at the belly
        b.fur(q - o * back + n * .006, n, unit(o * side + n * lean + r.normal(0, .14, q.shape)), ln * (.6 + .4 * low) * r.uniform(.8, 1.2, m), .088, st, w / w.sum(1, keepdims=True), seed=40 + k, droop=.25, tag="cuff")


def ridges(b, L, r):
    """The three raised seams every good glove has on its back; they run between the fingers."""
    if b.lod > 2:
        return
    S = L.S["croup"]
    for s in (0, 1, -1):
        x = np.linspace(.09, .60 if s else .66, b.R(26, 8) + 1)
        y = s * (.17 + .16 * (x / .6) ** 1.6)
        P, n = S.on(x, y, .006)
        ok = np.isfinite(P).all(1)
        P, w = P[ok], S.w(x[ok], y[ok])
        if len(P) > 3:
            b.limb(P, lambda t: .0125 * np.interp(t, [0, .06, .9, 1], [.3, 1, 1, .2]), "ridge", np.repeat(w, max(3, b.R(6, 3)) + 1, 0), 6, up=n[ok].mean(0), tag="ridge")
        for i in range(1, int(ok.sum()) - 1, 2 if b.lod == 0 else 4) if b.lod < 2 else ():
            a = unit(P[i + 1] - P[i - 1])
            q = np.cross(n[ok][i], a)
            cross(b, P[i] - q * .024, P[i] + q * .024 + a * .008, n[ok][i], .0052, w[i], .018)


def ties(b, L, r):
    """A cord pulled tight behind the cuff, its ends with bone toggles on the left; cord round the legs and the tail where the fingers end."""
    if b.lod > 2:
        return
    S = L.S["croup"]
    y = np.linspace(-.92, .92, 61)
    for x0, k in ((.060, 0), (.078, 1)):
        P, n = S.on(x0 + .008 * np.sin(y * 9 + k), y, .012)
        ok = np.isfinite(P).all(1)
        b.rope(P[ok], .0115, S.w(x0 + 0 * y[ok], y[ok]), sides=4, tag="tie", least=12)
    if b.lod < 2:
        for y0, dy, long in ((.30, .05, .25), (.34, .11, .19)):                               # the knot and its ends
            x = np.linspace(.07, .07 + long, 9)
            P, n = S.on(x, y0 + dy * np.linspace(0, 1, 9) ** 1.5, .018 + .010 * np.sin(np.linspace(0, 1, 9) * 3))
            w = S.w(x, 0 * x + y0)
            b.rope(P, .0085, w, sides=4, tag="tie", least=4)
            t = unit(P[-1] - P[-2])
            horn(b, [P[-1] - t * .012, P[-1] + t * .03 + n[-1] * .006, P[-1] + t * .07], .017, w[-1], "tooth", 5, 7, .5, .3, tag="tie")
        P, n = S.on([.055, .070, .085], [.29, .32, .35], .024)
        b.limb(P, lambda t: .030 * np.sqrt(np.maximum(1 - (2 * t - 1) ** 2, .05)), "rope", S.w(.07, .32)[0], 7, up=n[1], tag="tie")
    for q, x0, turns, amp in (("legL", .905, 3, math.pi), ("legR", .905, 3, math.pi), ("tail", .455, 3, math.pi)):
        S, k = L.S[q], ROUND[L.S[q].chart]
        a = np.linspace(-turns * math.pi, turns * math.pi, 24 * turns + 1)
        x, y = x0 + .040 * a / (2 * turns * math.pi), ((a + math.pi) % (2 * math.pi) - math.pi) * k
        P, n = S.on(x, np.clip(y, S.y.min() * .985, S.y.max() * .985), .010)
        ok = np.isfinite(P).all(1)
        b.rope(P[ok], .0105 if q != "tail" else .0085, S.w(x[ok], y[ok]), sides=4, tag="wrap", least=22)


def digit(b, L, C, wide, half, high, tag="digit"):
    """An empty finger lying on the glove: C its middle line (n, 3), wide the way across it for each place, half its half width, high how full it is; all along 0 to 1. -> places of its outline"""
    n, m = b.R(20, 5) + 1, 2 * b.R(6, 2) + 1
    t, x = np.linspace(0, 1, n), np.linspace(-1, 1, m)
    f = lambda A: np.column_stack([np.interp(t, np.linspace(0, 1, len(A)), A[:, c]) for c in range(3)])
    c, a = f(np.asarray(C, float)), unit(f(np.asarray(wide, float)))
    Q = c[:, None] + a[:, None] * (x[None] * half(t)[:, None])[..., None]
    h = high(t)[:, None] * np.sqrt(np.maximum(1 - np.abs(x[None]) ** 2.8, 0)) + .005 * np.sin(t * 23)[:, None] * (1 - x[None] ** 2)
    P, N, W = snap(L, Q, .004 + (0, .004, .010, .016)[b.lod] + h)
    y = (x[None] * half(t)[:, None])
    long = np.linalg.norm(np.diff(c, axis=0), axis=1).sum()
    b.grid(P, tag, (W / W.sum(-1, keepdims=True)).reshape(-1, W.shape[-1]), hide.uv("digit", t[:, None] * long + 0 * y, y), tag="digit", up=N)
    if b.lod < 3:
        e = np.r_[np.arange(n) * m, np.arange(n)[::-1] * m + m - 1]
        V, K = P.reshape(-1, 3), W.reshape(-1, W.shape[-1])
        q = V[e]
        keep = np.r_[True, np.linalg.norm(np.diff(q, axis=0), axis=1) > 1e-4]
        b.rope(q[keep], .0070, K[e][keep] / K[e][keep].sum(1, keepdims=True), "rim", 4, 117., "seam", 14)
        if b.lod < 2:
            o = N.reshape(-1, 3)
            for i in range(1, n - 2, 2 if b.lod else 1):                                       # sewn on over its edge
                for j, s in ((0, -1), (m - 1, 1)):
                    k = i * m + j
                    cross(b, V[k] - a[i] * s * .020 + o[k] * .008, V[k] + a[i] * s * .020, o[k], .0052, K[k] / K[k].sum(), .012)
    return P, N, W


def thumb(b, L, r):
    """The left flank: the thumb. Nothing on a lion fits into it."""
    C = spline([(.395, 1.500, -.780), (.420, 1.370, -.730), (.420, 1.220, -.680), (.400, 1.080, -.625), (.360, .965, -.575)], 24)
    wide = np.repeat([[0, -.35, 1.]], 24, 0)
    digit(b, L, C, wide, lambda t: .082 * (1 + .12 * ss(.5, .8, t)) * np.sqrt(np.clip((1 - t) / .22, 0, 1)) ** .9 + 1e-3, lambda t: (.036 + .034 * ss(.30, .8, t) - .016 * np.exp(-((t - .47) / .07) ** 2)) * np.sqrt(np.clip((1.001 - t) / .16, 0, 1)))


def pocket(b, L, r):
    """The right thigh: the little finger, and in it a bone for later."""
    C = spline([(-.385, 1.420, -1.020), (-.420, 1.290, -.985), (-.425, 1.160, -.940), (-.405, 1.030, -.890), (-.375, .920, -.850)], 24)
    wide = np.repeat([[0, .32, 1.]], 24, 0)
    P, N, W = digit(b, L, C, wide, lambda t: .070 * (1 + .18 * np.exp(-((t - .72) / .2) ** 2)) * (.55 + .45 * np.sqrt(np.clip((1 - t) / .10, 0, 1))) + 1e-3, lambda t: .036 + .036 * np.exp(-((t - .66) / .20) ** 2) - .012 * np.exp(-((t - .30) / .07) ** 2) - .006 * ss(.9, 1, t))
    m = P.shape[1] // 2
    e, n, w = P[-1, m] - N[-1, m] * .022, N[-1, m], W[-1, m] / W[-1, m].sum()
    d = unit(C[-1] - C[-4] + n * .05)
    s = unit(np.cross(n, d))
    q = np.linspace(0, 1, b.R(9, 3) + 1)
    b.limb(e - d * .06 + d * .20 * q[:, None], lambda t: np.interp(t, [0, .5, .72, .9, 1], [.019, .0165, .019, .030, .004]), "bone", w, 9, .8, up=n, tag="bone")
    if b.lod < 3:
        for k in (1, -1):                                                                    # the two knuckles at its end
            c = e + d * .132 + s * k * .020
            b.limb(c + d * np.linspace(-.026, .026, b.R(6, 3) + 1)[:, None], lambda t: .0245 * np.sqrt(np.maximum(1 - (2 * t - 1) ** 2, .01)), "bone", w, 8, up=n, tag="bone")
        g = np.linspace(-1.05, 1.05, 15)                                                      # tied up so that it can't fall out
        i = max(1, int(.86 * (P.shape[0] - 1)))
        x = np.linspace(0, P.shape[1] - 1, 15)
        R = np.column_stack([np.interp(x, np.arange(P.shape[1]), P[i, :, c]) for c in range(3)]) + N[i, m] * .008
        for k in (0, .016):
            b.rope(R - d * k, .0078, np.tile(w, (15, 1)), "cord", 4, 150., "tie", 6)


# ------------------------------------------------------------------------------------------------ the falcon's things
def hood(b, L, r):
    """Close as a second skin, sewn from left and right; where the giant had put blind panels it scratched itself two eyeholes."""
    H = L.head
    u, v, F = grid(*((50, 84), (32, 52), (19, 28), (8, 14))[b.lod])
    x, y = .03 + .61 * u, (v - .5) * 2 * .46
    phi = np.degrees(y / ROUND["hood"])
    f = L.f
    ear = np.array([j in ("ear_L", "ear_R", "ear_tip_L", "ear_tip_R") for j in f.joints])
    pts = []
    for k in ("skin", "plume", "small"):
        q = f.parts[k]
        m = (ear[q["J"].astype(int)] * q["W"]).sum(1) > .5
        t = q["F"][m[q["F"]].all(1)]
        if len(t):
            from .cover import points
            pts.append(points(q["P"][t].astype(float), .010)[0])
    P0 = H.at(HOOD - x, phi, .012)
    free = cKDTree(np.vstack(pts)).query(P0)[0] - .016
    e = eyehole(x, y)
    val = np.minimum(np.minimum(hood_edge(x, y), e), free)
    d = .013 + (0, .003, .008, .012)[b.lod] + .010 * np.exp(-((e - .030) / .020) ** 2) + .006 * np.exp(-((free - .012) / .012) ** 2) + .004 * ss(.02, .06, hood_edge(x, y)) * np.sin(x * 40 + np.abs(y) * 14)
    P = H.at(HOOD - x, phi, d)
    W = np.tile(f.like([0, 2.45, 1.40], ("head",)) * 0, (len(P), 1))
    W[:, f.joints.index("head")] = 1
    P, F, W, x, y, edges = cut(P, F, val, W, x, y)
    N = normals(P, F)
    N = N * np.sign((N * (P - np.column_stack([0 * x, H.mid(HOOD - x), HOOD - x]))).sum())
    c = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    F = F if (c * N[F[:, 0]]).sum() > 0 else F[:, ::-1]
    S = L.S["hood"] = Sheet("hood", P, F, N, W, x, y)
    S.draw(b)
    S.sewn(b, .0036, .050, .017, .007)
    if b.lod < 3:
        for line in lines(edges):
            eye = np.abs(eyehole(x[line], y[line])).mean() < .012
            rim(b, P, N, W, line, .0036 if eye else .0060, "rim", 0. if eye else .001, "rim", 3, .022)
    if b.lod < 2:                                                                            # what it tore stands off round the holes
        for s in (1, -1):
            for k, (t, w, l) in enumerate(((2.35, .044, .040), (1.75, .056, .030), (4.02, .052, .040), (.30, .040, .042), (5.40, .058, .034), (4.68, .046, .024))):
                for rr in np.arange(.03, .10, .002):
                    if eyehole(hide.EYE[0] + rr * math.cos(t), hide.EYE[1] + rr * math.sin(t)) > .003:
                        break
                q = (hide.EYE[0] + rr * math.cos(t), s * (hide.EYE[1] + rr * math.sin(t)))
                p, n = S.on(*q, .002)
                p2, _ = S.on(q[0] + .02 * math.cos(t), q[1] + s * .02 * math.sin(t), .002)
                if np.isfinite(p).all() and np.isfinite(p2).all():
                    o = unit(p2[0] - p[0])
                    b.scale(p[0] - o * .003 - n[0] * .002, n[0] - o * .35, o + n[0] * .35, w, l, "flap", W[0], lift=0., tip=.009, keel=-.003, bow=0., roll=(k * 37) % 23 - 11, tag="flap", leaf=TONGUE)
    if b.lod < 3:                                                                            # the braces at the back: two thongs, each with a tooth at its end
        T = L.neck
        for s in (1, -1):
            p, n = S.on(.535, s * .085, .006)
            if np.isfinite(p).all():
                h = np.linspace(1.36, 1.10 if s > 0 else 1.16, 10)
                R = np.vstack([p, p + n * .012 + [0, -.01, -.03], T.at(h, 180 + s * np.linspace(16, 24, 10), .030)])
                w = np.vstack([W[:1], W[:1], f.skin(R[2:], NECK + ("head",))])
                b.rope(R, .0072, w, "cord", 4, 150., "tie", 6)
                t = unit(R[-1] - R[-2])
                horn(b, [R[-1] - t * .01, R[-1] + t * .035, R[-1] + t * .085], .014, w[-1], "tooth", 5, 6, .6, .15, tag="tie")


def anklets(b, L, r):
    """The foot straps, bitten through, and a bell carved out of bone on each foot."""
    for s, k in ((1, "L"), (-1, "R")):
        T, j = L.limb["forearm", k], b.w(f"forearm_{k}")
        h0, h1 = .385, .500
        g, h = np.linspace(-180, 180, b.R(28, 7) + 1), np.array([h0, h0 + .004, (h0 + h1) / 2, h1 - .004, h1]) if b.lod < 2 else np.array([h0, h1])
        e = np.array([.002, .016, .013, .016, .002]) if b.lod < 2 else np.array([.016, .016])
        P = np.stack([T.at(h_ + .006 * np.sin(np.radians(g * 2 + 40)), g, d + (0, .002, .004, .010)[b.lod]) for h_, d in zip(h, e)], 1)
        b.grid(P, "band", j, np.stack(np.meshgrid(np.linspace(0, 1, len(g)), (h - h0) / (h1 - h0), indexing="ij"), -1), np.repeat((T.a + T.t * .44)[None], len(g), 0), tag="anklet")
        if b.lod < 3:
            for q in np.linspace(h0 + .020, h1 - .020, 3 if b.lod == 0 else 2):                # laced up in front
                for d in (1, -1):
                    a = np.array([T.at(q - .012 * d, -13, .020), T.at(q, 0, .030), T.at(q + .012 * d, 13, .020)])
                    b.rope(a, .0050, j, "cord", 4, 150., "tie", 2)
            c, o, down, side = T.on(.445, -96 if s > 0 else -96)                               # outside behind: the strap, with the marks of its beak at the end
            t = np.linspace(0, 1, b.R(8, 3) + 1)
            line = c + o * (.018 + .040 * np.sin(t * 1.9))[:, None] + down * (.215 * t ** 1.1)[:, None] + side * (.02 * t ** 2)[:, None]
            half = .021 * np.interp(t, [0, .85, 1], [1, 1, .55])
            b.grid(np.stack([line - side * half[:, None], line + o * .004, line + side * half[:, None]], 1), "flap", j, np.stack(np.meshgrid(t, [.2, .5, .8], indexing="ij"), -1), o, tag="strap")
            c, o, down, side = T.on(.448, 78)                                                  # the bell
            c = c + o * .056 + down * .012
            b.limb(c + down * np.linspace(-.038, .038, b.R(9, 4) + 1)[:, None], lambda t_: .0385 * np.sqrt(np.maximum(1 - (2 * t_ - 1) ** 2, .004)), "bell", j, 12, up=o, tag="bell")
            if b.lod < 2:
                b.rope(np.array([c - down * .036, c - down * .052 - o * .010, c - down * .046 - o * .040]), .0068, j, "cord", 4, 150., "tie", 2)


def tips(b, L, r):
    """The two fingertips it cut off for its hind legs: worn on the shoulders, hung on the breast strap."""
    T = L.neck
    names = NECK + ("shoulder_L", "shoulder_R", "upper_arm_L", "upper_arm_R")
    u, x = np.linspace(0, 1, b.R(18, 5) + 1), np.linspace(-1, 1, 2 * b.R(8, 2) + 1)
    U, V = np.meshgrid(u, x, indexing="ij")
    half = 20.5 * np.where(U < .45, .94 + .06 * U / .45, np.sqrt(np.maximum(1 - ((U - .45) / .56) ** 2, 0)))
    h = lerp(.565, .175, U) + .012 * np.cos(V * 2.4) * (U < .02)
    full = (.026 + .044 * ss(0, .35, U)) * np.sqrt(np.maximum(1 - np.abs(V) ** 2.6, 0)) * np.sqrt(np.clip((1.004 - U) / .22, 0, 1))
    for s, k in ((1, "L"), (-1, "R")):
        P = T.at(h, s * (86 + V * half), .010 + (0, .004, .010, .016)[b.lod] + full)
        W = L.f.skin(T.at(.40, s * (86 + V * half * .6)).reshape(-1, 3), names) if b.lod < 3 else np.tile(L.f.like(T.at(.40, s * 86.), names), (P.shape[0] * P.shape[1], 1))
        o = T.on(.38, s * 86)[1]
        b.grid(P, "tip", W, hide.uv("tip", U * .34, V * half / 20.5 * .155), o, tag="tip")
        if b.lod < 3:
            m, n = len(x), len(u)
            q = P.reshape(-1, 3)
            e = np.r_[np.arange(n) * m, np.arange(n - 1)[::-1] * m + m - 1]
            w = W.reshape(-1, W.shape[-1])
            b.rope(q[e] + o * .002, .0078, w[e], "rim", 4, 117., "seam", 12)
            b.rope(q[np.arange(m)] + o * .004, .0092, w[np.arange(m)], "rim", 4, 117., "rim", 6)
            for i in range(2, n - 2) if b.lod < 2 else ():
                for j, d in ((0, -1), (m - 1, 1)):
                    c = i * m + j
                    a = unit(q[i * m + m - 1] - q[i * m]) * d
                    cross(b, q[c] - a * .026 + o * .014, q[c] + a * .012, o, .0052, w[c], .012)
            for y in (-11, 11):                                                                 # two loops of cord up to the strap
                a = [T.at(.535, s * (86 + y), .040), T.at(.590, s * (86 + y * 1.05), .048), T.at(.645, s * (86 + y * 1.1), .040), T.at(.655, s * (86 + y * 1.1), .012)]
                b.rope(spline(a, 9), .0080, np.tile(L.f.like(a[0], names), (9, 1)), "cord", 4, 150., "tie", 4)


def lure(b, L, r):
    """What the giant swung to call it back: two wings of some smaller bird, tied together with cord. It caught that too."""
    T = L.neck
    c, o, up, side = T.on(.500, 0)
    j = L.f.like(c, NECK)
    c = c + o * .038
    down = unit(-up - o * .02)
    for row, (n, l, w, d, sp) in enumerate(((7, .34, .066, .000, .80), (6, .25, .060, .012, .74), (5, .16, .054, .022, .66)) if b.lod < 3 else ((4, .34, .11, .0, .7),)):
        for s in (1, -1):
            for i in range(n):
                a = (.10 + .90 * i / (n - 1)) * sp
                q = down * math.cos(a) + side * s * math.sin(a)
                b.scale(c + side * s * (.018 + .010 * i) + o * (d + .002 * i) + down * (.012 * row - .010 * i), o + side * s * .10, q, w * b.big ** .3, l * (1 - .30 * (i / n) ** 1.5) * r.uniform(.95, 1.05), f"quill{(i + row) % 3}", j, lift=.002, tip=.010, keel=.006, bow=2., leaf=NARROW if b.lod < 2 else None, tag="lure")
    if b.lod < 3:
        for k in range(4 if b.lod < 2 else 2):                                                # the cord round it
            g = np.linspace(0, 2 * math.pi, 13)
            b.rope(c + down * (.004 + .013 * k) + side * (np.cos(g) * .052)[:, None] + o * (.012 + np.sin(g) * .030)[:, None], .0085, j, "cord", 4, 150., "lure", 8)
        ring = T.at(.60, 0, .035)
        for s in (1, -1):
            b.rope(spline([c + side * s * .020 + o * .02, c - down * .05 + side * s * .034 + o * .016, ring + side * s * .012], 7), .0078, j, "cord", 4, 150., "lure", 3)
        horn(b, [c + down * .02 + o * .040, c + down * .10 + o * .052 + side * .012, c + down * .175 + o * .036 + side * .006], .019, j, "tooth", 7, 7, .7, .1, tag="lure")


# ------------------------------------------------------------------------------------------------ the wings
HEM = curve([.36, .7, 1.0, 1.4, 1.8, 2.06], [.30, .33, .29, .30, .26, .20])


def sleeves(b, L, r):
    """Hide sewn round the arm of the wing, upper arm and forearm by themselves so that it folds; its fringe lies on the feathers like one more row of them."""
    T, J = L.wing, L.f.joints
    for a0, a1, main, inner, outer in ((.46, 1.03, "wing_arm", "wing_shoulder1", "wing_shoulder4"), (1.12, 2.06, "wing_forearm", "wing_covert2", "wing_covert1")):
        nu, nv = ((30, 13), (18, 8), (10, 5), (4, 2))[b.lod]
        u, v, F = grid(int(nu * (a1 - a0) / .75), nv)
        x, y = a0 - .02 + (a1 - a0 + .04) * u, -.045 + .40 * v
        z = T.edge(x) - np.maximum(y, .012)
        top = np.array([T.top(p, q, .035) or np.nan for p, q in zip(x, z)])
        t = top.reshape(-1, nv + 1)
        for i in range(len(t)):
            g = np.isfinite(t[i])
            t[i] = np.interp(np.arange(nv + 1), np.flatnonzero(g), t[i][g])
        for _ in range((3, 2, 1, 0)[b.lod]):
            p = np.pad(t, 1, mode="edge")
            t = np.maximum((p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:] + 4 * t) / 8, t - .004)
        high = t.ravel() + .010 + (0, .003, .008, .012)[b.lod]
        k = np.clip(-(y - .012) / .057, 0, 1)                                                 # round the leading edge and under it
        P = np.column_stack([x, high - .062 * np.sin(k * math.pi / 2) ** 1.4, z + .020 * np.sin(k * 2.4)])
        val = np.minimum.reduce([x - a0 - ragged(y * 3, .5), a1 + ragged(y * 3 + 2, .5) - x, HEM(x) + ragged(x * 1.2, .8) - y])
        c = .85 * ss(.05, .24, y)
        far = np.clip((x - a0) / (a1 - a0), 0, 1)
        for s, e in ((1, "L"), (-1, "R")):
            W = np.zeros((len(P), len(J)))
            W[:, J.index(f"{main}_{e}")] += 1 - c
            W[:, J.index(f"{inner}_{e}")] += c * (1 - far)
            W[:, J.index(f"{outer}_{e}")] += c * far
            V, G, w, x_, y_, edges = cut(P * [s, 1, 1], F, val, W, x, np.maximum(y, 0) + .012 * (1 - k) - .012)
            n = np.cross(V[G[:, 1]] - V[G[:, 0]], V[G[:, 2]] - V[G[:, 0]])
            G = G if n[:, 1].sum() > 0 else G[:, ::-1]
            N = normals(V, G)
            S = Sheet("sleeve", V, G, N, w, x_, np.clip(y_, 0, .45))
            S.draw(b)
            S.sewn(b, .0055, .046, .022)
            S.hair(b, int(230 * (a1 - a0)), r, .10, .080)
            if b.lod < 3:
                for line in lines(edges):
                    rim(b, V, N, w, line, .0065, "rim", 0., "rim", 3, .042)
            m = int(120 * (a1 - a0))                                                          # the fringe
            for back, ln, st, lean in ((.030, .15, FURS, .16), (.0, .17, MID + LONG, .06)):
                xx = r.uniform(a0 + .03, a1 - .03, m)
                p, n = S.on(xx, HEM(xx) - back - .012)
                g = np.isfinite(p).all(1)
                b.fur(p[g], n[g], unit(np.column_stack([s * r.normal(.22, .12, g.sum()), 0 * xx[g], -1 + 0 * xx[g]]) + n[g] * lean), ln * r.uniform(.75, 1.2, g.sum()), .085, st, S.w(xx[g], HEM(xx[g]) - back - .012), seed=int(r.integers(1 << 30)), droop=.03, tag="fringe")
            # a rib of some large beast as a splint, tied on in three places
            q = np.linspace(a0 + .07, a1 - .06, b.R(16, 4) + 1)
            p, n = S.on(q, .060 + .020 * np.sin((q - a0) / (a1 - a0) * math.pi), .016)
            g = np.isfinite(p).all(1)
            p, n = p[g], n[g]
            w = S.w(q[g], .06 + 0 * q[g])
            sd = max(3, b.R(8, 3)) + 1
            b.limb(p, lambda t_: .020 * np.interp(t_, [0, .03, .12, .5, .9, .97, 1], [.35, 1.05, .85, .72, .80, 1.0, .3]), "bone", np.repeat(w, sd, 0), 8, .62, up=n.mean(0), tag="splint")
            if b.lod < 3:
                for f in (.16, .50, .84):
                    i = int(f * (len(p) - 1))
                    a = unit(p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)])
                    o = unit(np.cross(a, n[i]))
                    for k_ in ((-1, 0, 1) if b.lod == 0 else (0,)):
                        g_ = np.linspace(-1, 1, 7)
                        b.rope(p[i] + a * k_ * .015 + o * (g_ * .040)[:, None] + n[i] * (.026 * np.sqrt(1 - .98 * g_ ** 2) - .014)[:, None], .0072, np.tile(w[i], (7, 1)), "cord", 4, 150., "tie", 4)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(21)
    L.S = {}
    glove(b, L, r)
    hood(b, L, r)
    anklets(b, L, r)
    tips(b, L, r)
    lure(b, L, r)
    sleeves(b, L, r)
    return L
