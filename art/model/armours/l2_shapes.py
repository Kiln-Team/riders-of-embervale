"""Shapes of the Spellbound Barding (l2): pieces of a broken plate that stand in the air, cut crystal, rings of twelve tiles, signs, the book. Read l2.py first."""
import math

import numpy as np

import forge as f
import l2_cells as cells
import tack
from forge import R, curve, lerp, ss

X, Y, Z = np.eye(3)
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
BREAK, INSIDE = .030, .25          # height of the strip with the broken edge; side of the picture of the plates' backs


class Loose(f.Part):
    """A part of many stiff pieces, each with its own weights: say hang(dict) after each piece. Never mirrored."""

    def __init__(self, name, mat, wings='', sharp=30., **say):
        super().__init__(name, mat, self.weights); self.marks = []; self.hard = False; self.rooted = True; self.hug = 0.; self.wings = wings; self.sharp = sharp
        for k, v in say.items(): setattr(self, k, v)

    def hang(self, w):
        self.marks.append((self.n, w))

    def weights(self, K, V):
        W = np.zeros((len(V), len(K.names))); a = 0
        for b, w in self.marks:
            top = sorted(w.items(), key=lambda q: -q[1])[:4]
            for k, v in top: W[a:b, K.ix[k]] = v
            a = b
        W[a:, K.ix['spine_005']] += 1. * (W[a:].sum(1) == 0); return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


def spin(axis, deg):
    x, y, z = unit(axis); c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg)); k = 1 - c
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])


# ---------------------------------------------------------------- a plate and its pieces
class Plate:
    """A surface with its size in metres and its cracks. u and v in metres, as in l2_cells."""

    def __init__(self, name, P, out):
        self.name = name; self.S = f.Surf(P, out=out); d = lambda a: np.linalg.norm(np.diff(P, axis=a), axis=-1); self.w, self.h = cells.SIZE[name]; self.C, self.cracks = cells.fracture(name); self.lost, self.china = cells.special(name, self.C)
        if f.LOD[0] == 1: print(f'PARTS plate {name}: {d(0).sum(0).mean():.3f} x {d(1).sum(1).mean():.3f} m, in the picture {self.w} x {self.h}')

    def at(self, q, d=0.):
        q = np.asarray(q, float); P = self.S.at(q[..., 0] / self.w, q[..., 1] / self.h); return P + self.S.normal(q[..., 0] / self.w, q[..., 1] / self.h) * np.asarray(d, float)[..., None] if np.ndim(d) or d else P

    def normal(self, q):
        q = np.asarray(q, float); return self.S.normal(q[..., 0] / self.w, q[..., 1] / self.h)


def both(P):
    """The left half, its first row on the middle of the horse, and its mirror image: one plate from right to left."""
    P = P.copy(); P[0, :, 0] = 0; return np.concatenate([(P * [-1, 1, 1])[:0:-1], P])


def loop(P, step):
    """Points along the sides of a polygon, corners included; the same count for polygons with the same corners. -> list of (side, share)"""
    k = len(P); out = []
    for i in range(k):
        n = max(1, int(round(np.linalg.norm(P[(i + 1) % k] - P[i]) / step))); out += [(i, j / n) for j in range(n)]
    return out


FLAT = dict(mask=.12)          # how much flatter than the whole plate each piece is; the mask keeps the curve of the skull


def piece(p, pl, k, move=None, thick=.016, bevel=.0035, seed=0):
    """Piece k of the plate pl as a slab with a bevelled face, broken sides and a back. move(c, n) -> (turn 3 x 3, shift): from its place in the whole plate to where it hovers. -> its middle"""
    P, E = pl.C[k]; g = cells.gap(pl.name); flat = FLAT.get(pl.name, .45); a, b = cells.inset(P, E, g), cells.inset(P, E, g + bevel, bevel)
    if a is None or b is None: return None
    r = np.random.default_rng(seed * 1000 + k); size = math.sqrt(cells.area(P)); q = f.LOD[0] if f.LOD[0] > .4 or not pl.name.startswith('wing') else .1
    if q < .2 and size < .075: return None
    L = loop(P, .016 if q > .8 else .060 if q > .4 else 9.); ix = np.array([i for i, _ in L]); t = np.array([x for _, x in L])[:, None]; line = lambda Q: Q[ix] * (1 - t) + np.roll(Q, -1, 0)[ix] * t; A, B = line(a), line(b); m = cells.middle(P); n = len(L)
    if q > .8:          # the break is chipped: shallow shells of different depth along the edge
        chip = np.abs(np.convolve(r.normal(0, 1, n + 2), [.3, .4, .3], 'valid')) * .0085 * (~np.array(E, bool))[ix] * (t[:, 0] > 0); B = B + (m - B) / np.maximum(np.linalg.norm(m - B, axis=1, keepdims=True), 1e-9) * chip[:, None]
    c, nr = pl.at(m), pl.normal(m)
    rings = [1., .52, 0] if q > .4 and size > .07 else [1., 0]; UV = [m + (B - m) * s for s in rings[:-1]] + [m[None]]; PB = [pl.at(u) for u in UV]
    level = lambda X_: X_ - nr * (((X_ - c) @ nr) * flat)[:, None]          # cut, not hammered: every piece is a little flatter than the plate was, and mirrors the sky in its own way
    top = [level(x) for x in PB]; N = pl.normal(A); rim = level(pl.at(A)) - nr * bevel; rough = r.normal(0, .0016, (n, 1)); low = level(pl.at(m + (A - m) * (1 - .010 / max(size, .02)))) - nr * (thick + np.abs(r.normal(0, .0030, (n, 1)))) + (rim - c) * rough
    turn, shift = move(c, nr) if move else (np.eye(3), np.zeros(3)); go = lambda Q: c + (Q - c) @ turn.T + shift; j = np.roll(np.arange(n), -1); V, F, T = [], [], []; o = 0; sign = 1
    sign = 1 if np.cross(rim - rim.mean(0), np.roll(rim, -1, 0) - rim.mean(0)).sum(0) @ nr > 0 else -1; face = lambda q_: q_ if sign > 0 else q_[::-1]
    p.island(pl.name, pl.w, pl.h, fixed=True, kind='plate')
    for i in range(len(top) - 1):          # the face, from the rim to the middle
        s0, s1 = top[i], top[i + 1]; u0, u1 = UV[i], UV[i + 1]
        if len(s1) == 1: p.add(go(np.vstack([s0, s1])), [face((x, j[x], n)) for x in range(n)], [face((tuple(u0[x]), tuple(u0[j[x]]), tuple(u1[0]))) for x in range(n)], pl.name)
        else: p.add(go(np.vstack([s0, s1])), [face((x, j[x], n + j[x], n + x)) for x in range(n)], [face((tuple(u0[x]), tuple(u0[j[x]]), tuple(u1[j[x]]), tuple(u1[x]))) for x in range(n)], pl.name)
    if q <= .4: rim = top[0]
    if q > .4: p.add(go(np.vstack([rim, top[0]])), [face((x, j[x], n + j[x], n + x)) for x in range(n)], [face((tuple(A[x]), tuple(A[j[x]]), tuple(B[j[x]]), tuple(B[x]))) for x in range(n)], pl.name)
    if q < .2: return go(c[None])[0]          # from far away only the face is left
    p.island('break', 1., BREAK, band=True, fixed=True); s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(np.vstack([rim, rim[:1]]), axis=0), axis=1))]) + r.random(); hi, lo = .0015, min(BREAK - .001, .0015 + thick)
    p.island('edge', 1., .024, band=True, fixed=True)          # the plate's own edge is silver all round, not broken
    for own, name, h0, h1 in ((False, 'break', hi, lo), (True, 'edge', .003, .021)):
        on = [x for x in range(n) if bool(E[ix[x]]) == own]
        if on and q > .8 and not own:          # and it is not one flat cut: a step runs along the middle of it
            w = np.array([bool(E[ix[x]]) == bool(E[ix[x - 1]]) for x in range(n)], float)[:, None]; half = (rim + low) / 2 + ((rim - c) * r.normal(0, .010, (n, 1)) + nr * r.normal(0, .0025, (n, 1))) * w; hm = (h0 + h1) / 2
            for lo_, hi_, z1, z0 in ((low, half, h1, hm), (half, rim, hm, h0)): p.add(go(np.vstack([lo_, hi_])), [face((x, j[x], n + j[x], n + x)) for x in on], [face(((s[x], z1), (s[x + 1], z1), (s[x + 1], z0), (s[x], z0))) for x in on], name)
            continue
        if on: p.add(go(np.vstack([low, rim])), [face((x, j[x], n + j[x], n + x)) for x in on], [face(((s[x], h1), (s[x + 1], h1), (s[x + 1], h0), (s[x], h0))) for x in on], name)
    if q > .2:
        p.island('inside', INSIDE, INSIDE, fixed=True); w = A - m; w = INSIDE / 2 + w * (INSIDE * .48 / np.abs(w).max()); mid = low.mean(0); p.add(go(np.vstack([low, mid[None]])), [face((j[x], x, n)) for x in range(n)], [face((tuple(w[j[x]]), tuple(w[x]), (INSIDE / 2,) * 2)) for x in range(n)], 'inside')
    return go(c[None])[0]


def rail(p, pl, k, move=None, r=.0055, seed=0):
    """The silver bead along the plate's own edge, broken where the plate is broken."""
    P, E = pl.C[k]; a = cells.inset(P, E, cells.gap(pl.name) + .001, .004)
    if a is None or f.LOD[0] < .2: return
    c, nr = pl.at(cells.middle(P)), pl.normal(cells.middle(P)); turn, shift = move(c, nr) if move else (np.eye(3), np.zeros(3))
    for i in range(len(P)):
        if not E[i]: continue
        q, z = a[i], a[(i + 1) % len(P)]; n = max(2, R(np.linalg.norm(z - q) / .045, 1) + 1); L = q + (z - q) * np.linspace(0, 1, n)[:, None]
        if np.linalg.norm(z - q) < .012: continue
        G = pl.at(L); G = G - nr * (((G - c) @ nr) * FLAT.get(pl.name, .45))[:, None]; p.tube(c + (G - c) @ turn.T + shift, r, sides=6, island='trim', up=nr @ turn.T, scale=None)


# ---------------------------------------------------------------- light and signs
def thread(p, path, r=.003, island='light', closed=False, sides=4):
    if f.LOD[0] < .2: return
    p.tube(np.asarray(path, float), r, sides=sides, island=island, closed=closed)


def outline(p, pl, k, move=None, r=.0019):
    """A lost piece: only its edge, dashed in light where it was, just as the open page dots it."""
    P, E = pl.C[k]; a = cells.inset(P, E, cells.gap(pl.name) + .007, .004)
    if a is None: return
    c, nr = pl.at(cells.middle(P)), pl.normal(cells.middle(P)); turn, shift = move(c, nr) if move else (np.eye(3), np.zeros(3)); go = lambda Q: c + (Q - c) @ turn.T + shift
    for i in range(len(a)):
        q, z = a[i], a[(i + 1) % len(a)]; n = max(1, int(round(np.linalg.norm(z - q) / .046)))
        for j in range(n): thread(p, go(pl.at(q + (z - q) * ((j + np.array([.0 if j == 0 else .16, 1. if j == n - 1 else .84])) / n)[:, None])), r)


def sign(p, k, c, across, n, size, r=.0042, lift=0., island='rune'):
    """Sign k standing on the direction n (out), its upright along `across`: over a crack it holds both sides."""
    n = unit(n); up = unit(across - n * (across @ n)); side = np.cross(up, n); c = np.asarray(c, float) + n * lift
    if f.LOD[0] < .2: return
    for s in cells.SIGNS[k % 12]:
        q = s if f.LOD[0] > .8 or len(s) < 6 else s[::2 if f.LOD[0] > .4 else 4] if len(s) % 4 == 1 else s[[0, len(s) // 2, -1]]; path = c + (side * q[:, :1] + up * q[:, 1:]) * size; w = r * size / .06
        if f.LOD[0] > .4: p.sweep(path, [(-w, 0), (0, w * .62), (w, 0), (0, -w * .62), (-w, 0)] if f.LOD[0] > .8 else [(-w, 0), (0, w * .6), (w, 0)], island, up=n, caps=False); continue
        d = unit(np.gradient(path, axis=0)); G = np.stack([path - np.cross(n, d) * w, path + np.cross(n, d) * w], 1); L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]); p.grid(G, island, flip=p._flip(G, np.broadcast_to(n, G.shape)), uv=np.stack([np.stack([L, 0 * L], 1), np.stack([L, 0 * L + 2 * w], 1)], 1), size=(1., .022), band=True, fixed=True)


# ---------------------------------------------------------------- cut crystal
def gem(p, O, A, B, line, th, island, size=None, table=.5, broken=(), off=(0, 0)):
    """A flat cut stone: outline `line` (a, b) in metres in the plane of A and B from O, bevelled to a table on both sides, `th` thick in the middle. broken: the sides that are a break and not an edge."""
    A, B = unit(A), unit(B); N = unit(np.cross(A, B)); Q = np.asarray(line, float); k = len(Q); m = cells.middle(Q); I = m + (Q - m) * table; h = th / 2; e = np.zeros(k)
    for i in broken: e[i] = e[(i + 1) % k] = h * .92
    at = lambda q, z: O + A * q[:, :1] + B * q[:, 1:] + N * np.reshape(z, (-1, 1)); lo = Q.min(0); w, hh = size or np.ptp(Q, 0); p.island(island, w, hh, fixed=True, kind='gem', line=[[float(x) for x in q] for q in Q - lo + off], broken=[int(i) for i in broken]); uv = lambda q: [tuple(x) for x in np.clip(q - lo + off, 0, (w, hh))]; tq, ti = uv(Q), uv(I); ccw = (np.roll(Q, -1, 0)[:, 0] - Q[:, 0]) @ (np.roll(Q, -1, 0)[:, 1] + Q[:, 1]) < 0
    if f.LOD[0] < .2:          # far away: the outline, seen from both sides
        few = Q if k < 6 else Q[[0, k // 3, k // 2, k - 2, k - 1]]; tq = uv(few); q = tuple(range(len(few)))
        for s in (1, -1): V = at(few, np.zeros(len(few))); o = (s > 0) == ccw; p.add(V, [q if o else q[::-1]], [tuple(tq) if o else tuple(tq)[::-1]], island)
        return N
    if f.LOD[0] < .4:          # further off: a point in the middle instead of the table
        for s in (1, -1): o = lambda q_: q_ if (s > 0) == ccw else q_[::-1]; p.add(np.vstack([at(Q, e * 0), at(m[None], np.full(1, h * s))]), [o((i, (i + 1) % k, k)) for i in range(k)], [o((tq[i], tq[(i + 1) % k], uv(m[None])[0])) for i in range(k)], island)
        return N
    for s in (1, -1):
        o = lambda q_: q_ if (s > 0) == ccw else q_[::-1]; V = np.vstack([at(Q, e * s), at(I, np.full(k, h * s))]); j = lambda i: (i + 1) % k
        p.add(V, [o(tuple(range(k, 2 * k)))] + [o((i, j(i), k + j(i), k + i)) for i in range(k)], [o(tuple(ti))] + [o((tq[i], tq[j(i)], ti[j(i)], ti[i])) for i in range(k)], island)
    for i in range(k):          # the broken sides, and the slit that is left beside them
        j = (i + 1) % k
        if e[i] + e[j] <= 0: continue
        if min(e[i], e[j]) <= 0:
            z, y = (i, j) if e[i] > 0 else (j, i); V = np.vstack([at(Q[[z]], e[[z]]), at(Q[[z]], -e[[z]]), at(Q[[y]], 0)]); q = (0, 1, 2) if z == i else (1, 0, 2); p.island('break', 1., BREAK, band=True, fixed=True); t = ((0, .002), (0, .026), (.03, .014)); t = tuple(t[x] for x in q); p.add(V, [q if ccw else q[::-1]], [t if ccw else t[::-1]], 'break'); continue
        V = np.vstack([at(Q[[i, j]], e[[i, j]]), at(Q[[i, j]], -e[[i, j]])]); d = float(np.linalg.norm(Q[j] - Q[i])); p.island('break', 1., BREAK, band=True, fixed=True); u = (i * .37) % 1; q, t = (0, 2, 3, 1), ((u, .002), (u, .026), (u + d, .026), (u + d, .002)); p.add(V, [q if ccw else q[::-1]], [t if ccw else t[::-1]], 'break')
    return N


def prism(p, c, d, r0, r1, L, island, sides=6, turn=0., foot=True, tip=False, collar=None):
    """One drum of the horn: a six-sided cut stone along d, broken at both ends (or ending in a point)."""
    d = unit(d); a = unit(np.cross(d, X) if abs(d @ X) < .9 else np.cross(d, Y)); b = np.cross(d, a); w = np.radians(turn + np.arange(sides) * 360 / sides); ring = lambda r, s: c + d * s + (a * np.cos(w)[:, None] + b * np.sin(w)[:, None]) * r; P0 = ring(r0, 0.); k = sides; j = lambda i: (i + 1) % k; h = 2 * math.pi * r0 / k; p.island(island, .216, .165, fixed=True, kind='gem')
    if tip: p.add(np.vstack([P0, (c + d * L)[None]]), [(i, j(i), k) for i in range(k)], [((i * h, min(L, .165)), ((i + 1) * h, min(L, .165)), ((i + .5) * h, 0)) for i in range(k)], island)
    else: P1 = ring(r1, L); p.add(np.vstack([P0, P1]), [(i, j(i), k + j(i), k + i) for i in range(k)], [((i * h, L), ((i + 1) * h, L), ((i + 1) * h, 0), (i * h, 0)) for i in range(k)], island)
    p.island('break', 1., BREAK, band=True, fixed=True)
    for end, r, z in ([(0, r0, -.35)] + ([] if tip else [(L, r1, .35)])):          # broken ends: a shallow point, so light shows from the side too
        V = np.vstack([ring(r, end), (c + d * (end + z * r))[None]]); q = [(i, j(i), k) if end else (j(i), i, k) for i in range(k)]; p.add(V, q, [((i * .03, .026), (i * .03 + .03, .026), (i * .03 + .015, .002)) for i in range(k)], 'break')


def crumbs(p, a, z, at, normal, seed, n, wide=.006):
    """Splinters no longer than a fingertip that hang in a break: at(m) -> where, for a point on the plate."""
    r = np.random.default_rng(seed)
    for _ in range(n):
        m = a + (z - a) * r.uniform(.04, .96) + r.normal(0, wide, 2); l = r.uniform(.006, .017); c = at(m) + normal(m) * r.uniform(-.004, .030); B = unit(r.normal(0, 1, 3)); A = unit(np.cross(B, r.normal(0, 1, 3))); N = np.cross(A, B); V = c + np.array([B * l, A * l * .42, -B * l * .8, -A * l * .36, N * l * .34, -N * l * .34]); F = [(i, (i + 1) % 4, 4) for i in range(4)] + [((i + 1) % 4, i, 5) for i in range(4)]
        F = F if np.cross(V[1] - V[0], V[4] - V[1]) @ N > 0 else [q[::-1] for q in F]; u = r.random(); p.add(V, F, [((u, .004), (u + .01, .004), (u + .005, .018))] * 8, p.island('break', 1., BREAK, band=True, fixed=True))


# ---------------------------------------------------------------- the rings
def ring(name, c, axis, r0, r1, joint, island, wings='', thick=.012, beads=True, moons=True):
    """Twelve like tiles in silver frames round an axis, with a gap of light between them; the same after every 30 degrees (armour_float.py). Between the tiles, outside, a cut stone points away."""
    ax = unit(axis); e1 = X; e2 = np.cross(ax, e1); c = np.asarray(c, float); p = Loose(name, 'AR_Fine', wings, sharp=28.); n = max(1, R(7, 1)); go = lambda w, r, s=0.: c + (e1 * np.cos(w)[..., None] + e2 * np.sin(w)[..., None]) * np.asarray(r, float)[..., None] + ax * s; mid = (r0 + r1) / 2; gap = .011 / mid; W = 2 * math.pi * mid / 12; H = r1 - r0
    p.island(island, W, H, fixed=True, kind='tile')
    for k in range(12):
        w = np.linspace(k * math.pi / 6 + gap, (k + 1) * math.pi / 6 - gap, n + 1); u = np.linspace(.011, W - .011, n + 1)
        for s in (1, -1):
            G = np.stack([go(w, np.full(n + 1, r), s * thick / 2) for r in (r0, r1)], 1); t = np.stack([np.stack([u, np.full(n + 1, v)], 1) for v in (H, 0)], 1); p.grid(G, island, flip=p._flip(G, np.broadcast_to(ax * s, G.shape)), uv=t, size=(W, H), fixed=True)
        if f.LOD[0] > .2:
            for r, s in ((r0, -1), (r1, 1)): p.tube(go(w, np.full(n + 1, r)), .0062, sides=6, island='trim', up=ax)
            for i in (0, -1):
                q = np.array([go(w[i], r0, -thick / 2), go(w[i], r1, -thick / 2), go(w[i], r1, thick / 2), go(w[i], r0, thick / 2)]); m = q.mean(0) - go(w.mean(), mid); o = np.cross(q[1] - q[0], q[2] - q[1]) @ m > 0; p.island('break', 1., BREAK, band=True, fixed=True); F, T = (0, 1, 2, 3), ((0, .004), (H, .004), (H, .024), (0, .024)); p.add(q, [F if o else F[::-1]], [T if o else T[::-1]], 'break')
        if moons:
            a = k * math.pi / 6; out = go(np.array(a), 1.) - c; tan = np.cross(ax, out); s = H; gem(p, go(np.array(a), r1 + .020), tan, out, [(-.020, .22 * s), (0, -.012), (.020, .22 * s), (0, 1.25 * s)], .016, 'kite', size=(.06, .12), off=(.01, 0))
    p.hang({joint: 1}); return p


# ---------------------------------------------------------------- the book
def book(name, O, along, right, wings, w, leaf, size=(.235, .345), leaf_w=None, stands=.0):
    """An open book, O the middle of its back, `along` the back towards its head, `right` towards its right page. The leaf that is just turning hangs on its own weights and starts flat on the right."""
    a, r = unit(along), unit(right); n = unit(np.cross(r, a)); W, H = size; p = Loose(name, 'AR_Fine', wings, sharp=35.); m = R(9, 3); s = np.linspace(0, 1, m + 1)
    page = lambda s, side: (r * side * (W * s)[:, None] + n * (.034 * np.sin(np.pi * np.clip(s * .93 + .03, 0, 1)) ** .55 * (1 - .55 * s) + .006)[:, None]); L = np.array([-.5, .5]) * H
    for side, isl in ((1, 'page_r'), (-1, 'page_l')):
        C = O + page(s, side); G = C[:, None] + a * L[None, :, None]; u = s * W if side > 0 else W - s * W; t = np.stack([np.stack([u, np.full(m + 1, v)], 1) for v in (H, 0)], 1); p.grid(G, isl, flip=p._flip(G, np.broadcast_to(n, G.shape)), uv=t, size=(W, H), fixed=True)
        low = O + r * side * (W * s)[:, None] - n * .004          # the cut sides of the pages, then the board under them
        for v in (0, 1):
            Q = np.stack([C + a * L[v], low + a * L[v]], 1); t = np.stack([np.stack([s * W, np.full(m + 1, z)], 1) for z in (0, .03)], 1); p.grid(Q, 'pages', flip=p._flip(Q, np.broadcast_to(a * (2 * v - 1), Q.shape)), uv=t, size=(1., .03), band=True, fixed=True)
        Q = np.stack([np.stack([C[-1] + a * z, low[-1] + a * z]) for z in L]); t = np.array([[(0, 0), (0, .03)], [(H, 0), (H, .03)]], float); p.grid(Q, 'pages', flip=p._flip(Q, np.broadcast_to(r * side, Q.shape)), uv=t, size=(1., .03), band=True, fixed=True)
        x0, x1 = .004, W + .012; b = np.array([[O + r * side * x + a * y - n * .005 for y in (-H / 2 - .012, H / 2 + .012)] for x in (x0, x1)]); t = np.array([[(x, y) for y in (0, H + .024)] for x in (0, W + .012)], float)
        for z, q in ((0, 1), (-.008, -1)): p.grid(b + n * z, 'cover', flip=p._flip(b, np.broadcast_to(n * q, b.shape)), uv=t, size=(W + .012, H + .024), fixed=True)
        e = [b[0, 0], b[1, 0], b[1, 1], b[0, 1]]; p.tube(f.resample(np.array(e), 12) - n * .004, .0065, sides=5, island='trim', up=n)
        if f.LOD[0] > .4:          # silver corners and a clasp
            for y in (-1, 1): q = b[1, (y + 1) // 2]; gem(p, q - n * .004 - r * side * .024 - a * y * .024, r * side, a * y, [(-.028, .030), (.030, .030), (.030, -.028)], .019, 'corner', size=(.06, .06))
    p.tube(np.array([O + a * y - n * .010 for y in np.linspace(-H / 2 - .012, H / 2 + .012, 5)]), .016, sides=7, island='trim', up=n); p.hang(w)
    q = Loose(name + '_leaf', 'AR_Fine', wings); T = np.linspace(0, 1, R(11, 4) + 1); x = W * .97 * T; y = .052 + .030 * np.sin(np.pi * T) - .012 * T + stands * T ** 1.6          # one leaf on its way
    if stands: ang = np.radians(58 + 46 * T ** 1.2); d = np.stack([np.cos(ang), np.sin(ang)], 1); xy = np.cumsum(np.vstack([[0, 0.04], d[1:] * (W * .97 / len(d[1:]))]), 0); x, y = xy[:, 0], xy[:, 1]
    C = O + r * x[:, None] + n * y[:, None]; G = C[:, None] + a * L[None, :, None] * .985
    for z, isl in ((1, 'page_r'), (-1, 'page_l')):
        nn = np.cross(np.gradient(C, axis=0), a); nn = unit(nn) * np.sign((unit(nn) @ n).sum() or 1); u = T * W if z > 0 else W - T * W; t = np.stack([np.stack([u, np.full(len(T), v)], 1) for v in (H, 0)], 1); g_ = G + nn[:, None] * .0012 * z; q.grid(g_, isl, flip=q._flip(g_, np.broadcast_to((nn * z)[:, None], g_.shape)), uv=t, size=(W, H), fixed=True)
    q.hang(leaf_w or w); return p
