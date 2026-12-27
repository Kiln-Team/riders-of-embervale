"""Tier 1's own tools: a coat of fur made of cards with soft normals, weights for one side only, teeth, tusks, claws, rope and lashings."""
import math

import numpy as np

import build
import forge as f
from forge import R, lerp, spline, ss

X, Y, Z = np.eye(3)
NRM = {}                                                   # part -> (points, normals): fur takes its light from the hide it grows on, not from its own flat cards


def lod():
    """Which level is being built, 0 to 3."""
    k = f.LOD[0]; return 0 if k > .7 else 1 if k > .4 else 2 if k > .2 else 3


def unit(v):
    v = np.asarray(v, float); return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def other(skin):
    """The weights of the left side for a piece that is only on the right."""
    def w(K, V):
        return skin(K, V * [-1, 1, 1])[:, [K.ix[build.swap(n)] for n in K.names]]
    return w


def side_of(skin, s):
    return skin if s > 0 else other(skin)


def stiff(**j):
    """One set of weights for the whole piece."""
    return lambda K, V: K.one(V, **j)


def as_at(skin, P):
    """The whole piece hangs as `skin` hangs at the place P."""
    return lambda K, V: np.repeat(skin(K, np.asarray(P, float).reshape(1, 3)), len(V), 0)


# ------------------------------------------------------------------------------------------------ fur
from armours.t1_plan import STRIP


def WINGS(Q, room=0.):
    """Where a pegasus has its wings (CONTRACT.md chapter 3)."""
    x, y, z = np.moveaxis(np.asarray(Q, float), -1, 0); return (np.abs(x) > .14 - room) & (y > -1.02 - room) & (y < -.55 + room) & (z > np.interp(-y, (.55, .66, .76, .86, .95, 1.03), (1.76, 1.77, 1.79, 1.82, 1.85, 1.88)) - room) & (z < 2.08 + room)


def fur(name, P, N, D, L, W, strip, w0, w1=None, seg=3, droop=.25, twist=.5, seed=1, lift=.02, taper=.45, up=1.5, reach=(.15, .9), whole=False):
    """Tufts: roots P, the hide's normals N, directions D, lengths L, widths W, `strip` (names), weights w0 at the root and w1 at the tip (rows for each tuft)."""
    n = len(P)
    if not n:
        return None
    rng = np.random.default_rng(seed); P, N, D = np.asarray(P, float), unit(N), unit(D); L, W = np.broadcast_to(L, n).astype(float), np.broadcast_to(W, n).astype(float); strip = [strip] if isinstance(strip, str) else list(strip)
    seg0 = seg
    seg = max(2, R(seg)) if f.LOD[0] > .4 else 2 if f.LOD[0] > .2 else 1; pts = [P]; d = D
    for _ in range(seg):
        d = unit(d - Z * droop / seg); low = (d * N).sum(1, keepdims=True); d = unit(d - N * np.minimum(low - lift, 0)); pts.append(pts[-1] + d * (L / seg)[:, None])
    on = WINGS(np.stack(pts, 1), .5 * W.max() + .004).any(1)
    if on.any() and not whole:                             # the tufts where a pegasus has its wings are a piece of their own
        a = dict(seg=seg0, droop=droop, twist=twist, lift=lift, taper=taper, up=up, reach=reach, whole=True); p = None
        for m, nm in ((~on, name), (on, name + "w")):
            q = fur(nm, P[m], N[m], D[m], L[m], W[m], strip, w0[m], None if w1 is None else w1[m], seed=seed + (nm != name) * 500, **a); p = q or p
            if q and nm != name:
                q.wings = True
        return p
    C = np.stack(pts, 1); t = np.linspace(0, 1, seg + 1); side = unit(np.cross(D, N)); a = rng.uniform(-twist, twist, n)[:, None]; side = side * np.cos(a) + N * np.sin(a)
    w = W[:, None] * (.78 + .5 * np.sin(np.pi * np.clip(t * .85 + .08, 0, 1))[None]) * (1 - (1 - taper) * t[None] ** 2) / 1.2
    V = np.stack([C - side[:, None] * w[..., None] / 2, C + side[:, None] * w[..., None] / 2], 2)                                     # tuft, along, left and right
    nr = unit(np.stack([N * up - side * .5, N * up + side * .5], 1))[:, None] * np.ones((1, seg + 1, 1, 1)); m = 2 * (seg + 1); flip = rng.random(n) < .5; pick = rng.integers(0, len(strip), n); p = f.Part(name, 'AR_Soft', None); [p.island(s, *STRIP, kind='fur', fixed=True) for s in strip]
    F, T, I = [], [], []; e = .0015
    for i in range(n):
        u0, u1 = (STRIP[0] - e, e) if flip[i] else (e, STRIP[0] - e)
        for k in range(seg):
            q = i * m + 2 * k; F.append((q, q + 1, q + 3, q + 2)); v0, v1 = t[k] * (STRIP[1] - 2 * e) + e, t[k + 1] * (STRIP[1] - 2 * e) + e; T.append(((u0, v0), (u1, v0), (u1, v1), (u0, v1))); I.append(strip[pick[i]])
    V = V.reshape(-1, 3); p.V.append(V); p.F, p.I, p.n = F, I, len(V); p.T = [list(x) for x in T]; NRM[name] = (V, nr.reshape(-1, 3))
    k = ss(reach[0], reach[1], t)[None, :, None]; wt = w0[:, None] if w1 is None else w0[:, None] * (1 - k) + w1[:, None] * k; wt = np.repeat(np.broadcast_to(wt, (n, seg + 1, w0.shape[1]))[:, :, None], 2, 2).reshape(-1, w0.shape[1]); p.skin = lambda K, V: wt
    return p


def scatter(S, n, seed, where=None, box=(0, 1, 0, 1)):
    """Places on a surface, evenly by area; `where`(u, v) 0 to 1 thins them out."""
    rng = np.random.default_rng(seed); g = 60; u, v = np.meshgrid(np.linspace(box[0], box[1], g + 1), np.linspace(box[2], box[3], g + 1), indexing='ij'); P = S.at(u, v); a = np.linalg.norm(np.cross(P[1:, :-1] - P[:-1, :-1], P[:-1, 1:] - P[:-1, :-1]), axis=-1)
    if where is not None:
        a = a * np.clip(where((u[1:, 1:] + u[:-1, :-1]) / 2, (v[1:, 1:] + v[:-1, :-1]) / 2), 0, 1)
    k = min(1, 1.25 * f.LOD[0] * (1, 1, .70, .98)[lod()]) if f.LOD[0] < 1 else 1; n = max(6, int(n * k)); c = np.cumsum(a.ravel()); at = np.searchsorted(c, (np.arange(n) + rng.random(n)) / n * c[-1]); i, j = np.unravel_index(np.minimum(at, len(c) - 1), a.shape)
    return box[0] + (i + rng.random(n)) / g * (box[1] - box[0]), box[2] + (j + rng.random(n)) / g * (box[3] - box[2]), rng


def wide():
    """Coarser levels have fewer tufts, so each is wider."""
    return min(2.4, 1 / max(.18, min(1, 1.25 * f.LOD[0])) ** .75) if f.LOD[0] < 1 else 1.


def flow(S, u, v, du, dv, up):
    """Directions on a surface: du along its first axis, dv along its second, `up` off it."""
    e = 1e-2; a = unit(S.at(np.clip(u + e, 0, 1), v) - S.at(np.clip(u - e, 0, 1), v)); b = unit(S.at(u, np.clip(v + e, 0, 1)) - S.at(u, np.clip(v - e, 0, 1))); return unit(a * np.asarray(du)[..., None] + b * np.asarray(dv)[..., None] + S.normal(u, v) * np.asarray(up)[..., None])


def soften(worn):
    """Give the fur the normals of the hide it grows on. Called from finish(), when the objects stand."""
    for o in worn:
        k = o.name[2:].split('.')[0]
        if k not in NRM:
            continue
        P, N = NRM[k]; d = {tuple(q): n for q, n in zip(np.round(P, 4).tolist(), N)}; me = o.data; out = []
        for v in me.vertices:
            n = d.get(tuple(np.round(np.array(v.co[:]), 4).tolist())); out.append(tuple(n) if n is not None else tuple(v.normal))
        me.normals_split_custom_set_from_vertices(out)


# ------------------------------------------------------------------------------------------------ bone, horn, rope
def horn(name, pts, r, skin, island='tusk', n=22, sides=12, tip=.06, power=.8, up=None, rooted=True, mat='AR_Main', flat=1., uoff=0.):
    """A tusk, fang or claw along points; thick at the foot, thin at the tip."""
    q = spline(np.asarray(pts, float), R(n, 5 if lod() < 2 else 3 if n < 10 else 7 - lod())); t = np.linspace(0, 1, len(q)); p = f.Part(name, mat, skin); p.rooted = rooted; m = max(3, R(sides, 4 if lod() < 3 or n > 9 else 3)) + 1; a = np.linspace(0, 2 * math.pi, m); p.sweep(q, np.stack([np.cos(a) * r * flat, np.sin(a) * r], 1), island, up=up, scale=np.maximum((1 - t) ** power, tip * (t < 1) + .0), band=False, uoff=uoff); return p


WOUND = ("lash", "splint", "root", "spear_tie", "string1", "string2", "string3")          # what is wound round something: one turn is enough from afar, and none from farther


def rope(name, pts, r, skin, sides=7, n=40, closed=False, island="rope", hard=False, raw=False):
    if lod() > 2 and not name.startswith("collar"):
        return f.Part(name, "AR_Main", skin)
    if lod() == 2 and name.startswith(WOUND):
        n = n / 3
    q = np.asarray(pts, float) if closed or raw else spline(pts, R(n, 4)); p = f.Part(name, 'AR_Main', skin); p.hard = hard; p.tube(q, r, sides=sides, island=island, closed=closed); return p


def ring(c, a, b, ra, rb, n=14, turns=1, pitch=0., axis=None, start=0.):
    """Points round an oval at c with half axes a*ra and b*rb; more turns wind along the axis."""
    turns = turns if lod() < 2 else 1; m = max(5, R(n, 5)) * turns; t = np.linspace(0, 2 * math.pi * turns, m + 1) + start; ax = np.cross(unit(a), unit(b)) if axis is None else axis; return c + np.cos(t)[:, None] * unit(a) * ra + np.sin(t)[:, None] * unit(b) * rb + ax * np.linspace(-.5, .5, m + 1)[:, None] * pitch * turns


def cord(p, pts, r=.0045, sides=3, n=4, island='cord'):
    p.tube(spline(np.asarray(pts, float), max(3, R(n, 3))), r, sides=sides, island=island)


def cross(p, a, b, N, r=.005, high=.010, sides=3):
    """One stitch from a to b over the surface."""
    a, b, N = np.asarray(a), np.asarray(b), unit(N); cord(p, [a - N * .004, lerp(a, b, .25) + N * high, lerp(a, b, .75) + N * high, b - N * .004], r, sides)


def blade(name, pts, up, w, t, skin, island='iron', n=16, shape=None):
    """A flat piece of iron along points, sharp on both sides."""
    q = spline(np.asarray(pts, float), R(n, 5)); s = np.linspace(0, 1, len(q)); p = f.Part(name, 'AR_Main', skin); p.rooted = True; prof = [(-1., 0), (-.55, .5), (.55, .5), (1., 0), (.55, -.5), (-.55, -.5), (-1., 0)]; k = shape(s) if shape else np.maximum(1 - s ** 2.2, .02); p.sweep(q, np.array(prof) * [w, t], island, up=np.broadcast_to(np.asarray(up, float), q.shape), scale=k, band=False); return p
