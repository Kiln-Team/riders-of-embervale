"""What Sunfeather is made of: feathers as bent cards, a jointed body of rings along a path, stepped studs, and weights that go with each small piece."""
import numpy as np

import forge as f
import tack
from forge import R, curve, lerp, ss

X = np.array([1., 0, 0]); Y = np.array([0, 1., 0]); Z = np.array([0, 0, 1.])
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
rad = np.radians
at_level = lambda *v: v[0] if f.LOD[0] > .9 else v[1] if f.LOD[0] > .45 else v[2] if f.LOD[0] > .2 else v[3]          # one value for each of the four levels
broad = lambda: at_level(1., 1.12, 1.40, 1.90)          # from afar fewer feathers stand there, but wider ones: the outline stays closed


def many(n, lo=1, keep=(1., .80, .58, .22)):
    """How many of n pieces a level keeps: more than forge.R, which is meant for the steps along one piece."""
    return max(lo, int(round(n * at_level(*keep))))


def picks(n, lo=1, must=(), pairs=True, keep=(1., .80, .58, .22)):
    """Which of the finest level's n pieces this level keeps: the first and the last always, `must` too, and the two kinds in turn (`pairs`: every second piece is another colour). The same place has the same feather at every level."""
    m = many(n, lo, keep)
    if m >= n: return set(range(n))
    out = [int(round(x)) for x in np.linspace(0, n - 1, m)]
    if pairs: out = [k if i in (0, m - 1) or k % 2 == i % 2 or k + 1 >= n - 1 else k + 1 for i, k in enumerate(out)]
    for k in must:
        if k not in out: out[min(range(1, m - 1), key=lambda i: abs(out[i] - k))] = k
    return set(out)


SEEN = {}


def steady(key, at, drawn):
    """What was drawn by lot for the piece of the finest level that is nearest to here. Every level's run builds the finest one first (armour.layout), and remembers it."""
    if f.LOD[0] > .9: SEEN.setdefault(key, []).append((np.asarray(at, float), drawn)); return drawn
    return min(SEEN[key], key=lambda q: float(((q[0] - at) ** 2).sum()))[1] if key in SEEN else drawn


class Bits(f.Part):
    """A part of many small pieces, each with weights of its own: set `w`, a function (K, points) -> weights, then add pieces."""

    def __init__(s, name, mat, mirror=False, w=None, **say):
        s.jobs = []; s.w = w; super().__init__(name, mat, s._skin, mirror=mirror); [setattr(s, k, v) for k, v in say.items()]

    def add(s, V, F, T, island):
        s.jobs.append((len(np.asarray(V).reshape(-1, 3)), s.w)); super().add(V, F, T, island)

    def _skin(s, K, V):
        out, a = [], 0
        for n, w in s.jobs:
            out.append(w(K, V[a:a + n])); a += n
        return np.concatenate(out)


#  width and length of a feather's drawing in the picture (metres), and the card's half width along it, 0 the quill .. 1 the tip: the drawing (t6_paint.py) stays inside
SHAPES = dict(plume=(.130, .620, curve([0, .06, .22, .50, .74, .90, 1], [.14, .30, .52, .74, 1.0, .92, .30])),
              short=(.100, .280, curve([0, .10, .40, .75, 1], [.30, .68, 1.0, .96, .40])),
              train=(.120, 1.10, curve([0, .04, .25, .60, .80, .91, 1], [.12, .28, .42, .52, .82, 1.0, .35])))


def card(p, isl, C, out, width, cup=.18, w=None, twist=0.):
    """A feather along the line C (points from quill to tip), its face to `out` (one direction, or one a point), hollowed by `cup`."""
    W, H, prof = SHAPES[isl.split('_')[0]]; n = len(C); t = np.linspace(0, 1, n); tan = unit(np.gradient(C, axis=0)); out = np.broadcast_to(np.asarray(out, float), C.shape); N = unit(out - tan * (tan * out).sum(1, keepdims=True)); S = np.cross(tan, N); a = twist * t
    S, N = S * np.cos(a)[:, None] + N * np.sin(a)[:, None], N * np.cos(a)[:, None] - S * np.sin(a)[:, None]; k = prof(t) * width * broad() / 2; cols = np.array([-1., 0, 1]) if f.LOD[0] > .2 else np.array([-1., 1])
    P = C[:, None] + S[:, None] * (k[:, None] * cols)[..., None] - N[:, None] * (np.abs(cols) * cup * k[:, None])[..., None]; uv = np.stack([W / 2 * (1 + prof(t)[:, None] * cols), np.repeat((H * (1 - t))[:, None], len(cols), 1)], -1); p.w = w or p.w; p.grid(P, isl, uv=uv, size=(W, H), kind='feather')


def feather(p, isl, base, go, out, length, width, bend=0., side=0., sag=0., cup=.18, seg=7, w=None, twist=0., curl=2.):
    """From `base` along `go`. bend: how far the tip leans to `out`, side: to its side, sag: down (parts of its length)."""
    t = np.linspace(0, 1, R(seg, 3 if seg > 8 else 2) + 1); go = unit(go); out = np.asarray(out, float); out = unit(out - go * (out @ go)); s = np.cross(go, out); c = (length * t ** curl)[:, None]
    card(p, isl, np.asarray(base, float) + go * (length * t)[:, None] + out * bend * c + s * side * c - Z * sag * c, out, width, cup, w, twist)


def lay(p, T, isl, base, go, length, width, lift=.012, flare=.03, cup=.15, seg=5, w=None):
    """A feather that lies along the body: it follows the coat `lift` over it and ruffles off it by `flare` at the tip."""
    n = max(2, R(seg, 2)); q = np.asarray(base, float); d = unit(go); C, N = [], []
    for i in range(n + 1):
        c, nr = [np.array(x, float) for x in T.nearest(q)[:2]]; nr = nr if (q - c) @ nr >= -.05 else -nr; C.append(c + nr * (lift + flare * (i / n) ** 2)); N.append(nr); d = unit(d - nr * (d @ nr)); q = c + nr * lift + d * length / n
    card(p, isl, np.array(C), f.blur(np.array(N)[:, None], 1)[:, 0], width, cup, w)


class Path:
    """A body's middle line, smooth, by arc length (metres), with an outward direction (away from the horse) and a radius at each place."""

    def __init__(s, pts, n=500):
        P0 = np.array([q[0] for q in pts], float); s.P = f.spline(P0, n); L0 = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))]; L0 /= L0[-1]; s.L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(s.P, axis=0), axis=1))]; s.len = s.L[-1]; t = s.L / s.len; s.key = L0 * s.len
        s.tan = unit(np.gradient(s.P, axis=0)); U = curve(L0, unit(np.array([q[1] for q in pts], float)))(t); s.up = unit(U - s.tan * (U * s.tan).sum(1, keepdims=True)); s.side = np.cross(s.tan, s.up); s.r = curve(L0, np.array([q[2] for q in pts], float))(t)

    def at(s, d, A=None):
        A = s.P if A is None else A; return np.interp(d, s.L, A) if A.ndim == 1 else np.stack([np.interp(d, s.L, A[:, k]) for k in range(3)], -1)

    def frame(s, d):
        return s.at(d), unit(s.at(d, s.tan)), unit(s.at(d, s.up)), unit(s.at(d, s.side)), float(s.at(d, s.r))


#           along one ring: how far (parts of its pitch) and how wide (parts of the body's radius). It starts under the ring before it, climbs two square steps and ends in a lip over the next one
RING = np.array([(0, .84), (.22, .93), (.24, 1.00), (.74, 1.03), (.76, 1.10), (1.16, 1.115), (1.17, 1.00)]); RING_LOW = np.array([(0, .88), (.5, 1.0), (1.16, 1.11)]); RING_FAR = np.array([(0, .92), (1.16, 1.10)])
KEEL = lambda a: 1 + .13 * np.exp(-(a / .22) ** 2) - .10 * ss(rad(95), rad(150), np.abs(a))


def ring(name, path, d, pitch, isl, w, span=128, **say):
    """One stiff ring of the body from d to d + pitch, open towards the horse by 360 - 2 x span degrees."""
    q = at_level(RING, RING, RING_LOW, RING_FAR); th = rad(np.linspace(-span, span, R(15, 5))); p = Bits(name, 'AR_Main', w=w, hug=0., **say); c0, t0, u0, s0, _ = path.frame(d + pitch * .5); P = []
    for a, k in q:
        c, t, u, s, r = path.frame(min(path.len, max(0, d + pitch * a))); P.append(c + (u[None] * np.cos(th)[:, None] + s[None] * np.sin(th)[:, None]) * (r * k * KEEL(th))[:, None])
    P = np.array(P); W, H = .52, .075; v = q[:, 0] / 1.17 * H; uv = np.stack(np.meshgrid(v, (th / rad(180) + 1) / 2 * W, indexing='ij'), -1)[..., ::-1]; p.grid(P, isl, uv=uv, size=(W, H), flip=np.repeat(c0[None], len(P), 0), kind='ring'); return p


def stud(p, c, n, t, w, l, h, isl, steps=((1, 0), (1, .45), (.80, .45), (.80, .80), (.56, 1.)), point=0.):
    """A stepped, square stone setting: w across, l along t, h high along n. point > 0 pulls its far end out to a tip."""
    n = unit(n); t = unit(t - n * (t @ n)); s = np.cross(n, t); V, T, F = [], [], []; steps = at_level(steps, steps, (steps[0], steps[1], steps[-1]), (steps[0], steps[-1])); k = [(-1, -1), (1, -1), (1, 1), (0, 1 + point), (-1, 1)] if point else [(-1, -1), (1, -1), (1, 1), (-1, 1)]; m = len(k); W, H = p_isl_size(p, isl, w, l * (1 + point / 2))
    for q, z in steps:
        for x, y in k:
            V.append(c + s * x * w / 2 * q + t * y * l / 2 * q + n * h * z); T.append((W / 2 * (1 + x * q), H * (.5 + y * q / (2 + point) - point / (4 + 2 * point))))
    for i in range(len(steps) - 1):
        for j in range(m): a, b = i * m + j, i * m + (j + 1) % m; F.append((a, b, b + m, a + m))
    F.append(tuple(range(len(V) - m, len(V)))); g = np.array(V); a, b, d = g[F[-1][0]], g[F[-1][1]], g[F[-1][2]]
    F = F if np.cross(b - a, d - a) @ n > 0 else [q[::-1] for q in F]; p.add(V, F, [[T[i] for i in q] for q in F], isl)


def p_isl_size(p, isl, w, h):
    p.island(isl, w, h, kind='stud'); return f.ISLANDS[('armour', isl)][:2]


def cone(p, base, go, up, length, r, isl='tooth', curve_=.35, seg=5, sides=5, flat=1.):
    """A fang: thick at `base`, bent towards `up`."""
    a = np.linspace(0, 1, R(seg, 2) + 1); go = unit(go); C = np.asarray(base, float) + go * (length * a)[:, None] + unit(up) * (length * curve_ * a ** 2)[:, None]; p.tube(C, r, sides=sides, island=isl, scale=np.maximum(.04, (1 - a) ** .8))
