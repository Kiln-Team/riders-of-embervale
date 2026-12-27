# SPDX-License-Identifier: MIT
"""What the harpoon thrower, its bolt and its chain are forged with: numpy alone. From the smith who made the trap and the spear (art/dragon/spear.py), so the same tools.

A piece is a sheet: f(U, V) -> places in metres, U round or across it, V along it. The same formula gives the corners of all levels and the picture, so what is a groove in one is a groove in the other. A piece may lie in the
model many times (`at`: which joint, turned how, where), and has one place on the picture. The game's axes: x right, y up, z ahead. A glTF file has x the other way round: `Glb` turns it as it writes."""
import json, struct, sys, uuid
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent; ROOT = HERE.parents[1]; sys.path[:0] = [str(HERE.parent / 'dragon'), str(HERE.parent / 'trap')]
from spear import Noise as Straight, groove, mix, sm, soft, line, ring, turned, unit, quats          # noqa: E402,F401

A = np.asarray; TAU = 2 * np.pi; FPS = 60; I3 = np.eye(3)
n_ = lambda n: np.linspace(0, 1, n + 1)
def L(*a): return np.unique(np.round(np.r_[a], 6))


# ------------------------------------------------------------------------------------------------------------------ turns
class Noise(Straight):
    """The spear's soft noise; on a sheet that also ends where it begins (loops) it closes that way too."""
    loops = False
    def one(s, cu, cv):
        if not s.loops: return super().one(cu, cv)
        nu, nv = max(3, int(round(s.a / cu))), max(3, int(round(s.l / cv))); G = s.g.normal(size=(nv + 4, nu + 4)) * .75; G[:, -4:] = G[:, :4]; G[-4:] = G[:4]
        def base(n, k): x = (np.arange(n) + .5) / n * k; i = np.floor(x).astype(int); t = x - i; B = np.zeros((n, k + 4)); r = np.arange(n); B[r, i] = (1 - t) ** 3 / 6; B[r, i + 1] = (3 * t ** 3 - 6 * t * t + 4) / 6; B[r, i + 2] = (-3 * t ** 3 + 3 * t * t + 3 * t + 1) / 6; B[r, i + 3] = t ** 3 / 6; return B
        return base(s.h, nv) @ G @ base(s.w, nu).T * 1.9


def noise_of(p, h, w, P): around, long = np.linalg.norm(np.diff(P, axis=1), axis=2).sum(1).mean(), np.linalg.norm(np.diff(P, axis=0), axis=2).sum(0).mean(); N = Noise(uuid.uuid5(uuid.NAMESPACE_OID, p['name']).int % 2 ** 32, around, long, h, w, p['closed']); N.loops = p.get('loops', False); return N


def rx(a): c, s = np.cos(a), np.sin(a); return A([[1, 0, 0], [0, c, -s], [0, s, c]], float)
def ry(a): c, s = np.cos(a), np.sin(a); return A([[c, 0, s], [0, 1, 0], [-s, 0, c]], float)
def rz(a): c, s = np.cos(a), np.sin(a); return A([[c, -s, 0], [s, c, 0], [0, 0, 1]], float)


def quat(R):
    """Turns (..., 3, 3) as x y z w."""
    R = A(R, float); m00, m11, m22 = R[..., 0, 0], R[..., 1, 1], R[..., 2, 2]; t = np.stack([1 + m00 - m11 - m22, 1 - m00 + m11 - m22, 1 - m00 - m11 + m22, 1 + m00 + m11 + m22], -1); k = t.argmax(-1); a, b, c = R[..., 2, 1], R[..., 0, 2], R[..., 1, 0]; d, e, f = R[..., 1, 2], R[..., 2, 0], R[..., 0, 1]
    q = np.stack([np.stack([t[..., 0], c + f, b + e, a - d], -1), np.stack([c + f, t[..., 1], a + d, b - e], -1), np.stack([b + e, a + d, t[..., 2], c - f], -1), np.stack([a - d, b - e, c - f, t[..., 3]], -1)], -2); q = np.take_along_axis(q, k[..., None, None], -2)[..., 0, :]; return q / np.linalg.norm(q, axis=-1, keepdims=True)


def turn(q):
    x, y, z, w = np.moveaxis(A(q, float), -1, 0); return np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], -1), np.stack([2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], -1), np.stack([2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1)], -2)


# ------------------------------------------------------------------------------------------------------------------ sheets
def piece(name, what, f, box, u, v, at=((0, I3, (0, 0, 0)),), out=None, closed=True, bend=40, **more):
    """u, v: one line of places for each level, None: it isn't there. out: a place inside of it, if the middle of each cut won't do."""
    return dict(name=name, what=what, f=f, box=box, u=u, v=v, at=list(at), out=out, closed=closed, bend=bend, **more)


def corners(p, level, size):
    u, v = p['u'][min(level, len(p['u']) - 1)], p['v'][min(level, len(p['v']) - 1)]
    if u is None or v is None: return None
    U, V = np.meshgrid(u, v); P = p['f'](U, V); H, W = U.shape; i = np.arange(H * W).reshape(H, W); q = np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 4); F = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); X = P.reshape(-1, 3); a = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); keep = np.linalg.norm(a, axis=1) > 1e-10; F, a = F[keep], a[keep]; mid = X[F].mean(1)
    if p['out'] is not None: way = mid - A(p['out'], float) if not callable(p['out']) else p['out'](mid)
    elif p['closed']: c = P[:, :-1].mean(1); row = np.concatenate([np.repeat(np.arange(H - 1), W - 1)] * 2)[keep]; way = mid - (c[row] + c[row + 1]) / 2
    else: raise ValueError(p['name'])
    if (a * way).sum() < 0: F, a = F[:, [0, 2, 1]], -a
    f = unit(a); key = np.unique(np.round(X * 5e4).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); at = [[] for _ in range(key.max() + 1)]
    for t, tri in enumerate(F):
        for c in tri: at[key[c]].append(t)
    bend = np.cos(np.radians(p['bend'])); seen, V_, N_, I = {}, [], [], np.zeros_like(F)
    for t, tri in enumerate(F):
        for c, j in enumerate(tri):
            m = A(at[key[j]]); m = m[f[m] @ f[t] > bend]; nn = a[m].sum(0); nn = nn / np.linalg.norm(nn); k = (int(j), *np.round(nn * 100).astype(int))
            if k not in seen: seen[k] = len(V_); V_.append(j); N_.append(nn)
            I[t, c] = seen[k]
    V_, N_ = A(V_), A(N_); x, y, w, h = p['box']; uv = np.stack([(x + U.ravel()[V_] * w) / size[0], (y + V.ravel()[V_] * h) / size[1]], 1); X = X[V_]; e1, e2 = X[I[:, 1]] - X[I[:, 0]], X[I[:, 2]] - X[I[:, 0]]; d1, d2 = uv[I[:, 1]] - uv[I[:, 0]], uv[I[:, 2]] - uv[I[:, 0]]; r = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; g = np.sign(r)[:, None]; tu, tv = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * g, (e2 * d1[:, :1] - e1 * d2[:, :1]) * g; T, B = np.zeros_like(X), np.zeros_like(X)
    for c in range(3): np.add.at(T, I[:, c], tu); np.add.at(B, I[:, c], tv)
    T = unit(T - N_ * (T * N_).sum(1, keepdims=True)); T = np.where(np.linalg.norm(T, axis=1, keepdims=True) < .5, unit(np.cross(N_, A((.3, .9, .2)))), T); side = np.where((np.cross(N_, T) * -B).sum(1) < 0, -1., 1.); return X, N_, T, side, uv, I


def mesh(pieces, level, size):
    """-> places, normals, tangents (x y z side), places on the picture, joints (two, and how much of the second), triangles: in the game's axes."""
    out, n = [[] for _ in range(6)], 0
    for p in pieces:
        c = corners(p, level, size)
        if c is None: continue
        X, N, T, side, uv, I = c
        for j, R, at in p['at']:
            R = A(R, float); assert np.linalg.det(R) > 0; s = np.cbrt(np.linalg.det(R)); J = np.stack([np.full(len(X), j)] * 2 + [np.zeros(len(X))], 1).astype(float)
            if 'skin' in p: x, y, w, h = p['box']; J = np.stack(np.broadcast_arrays(*p['skin']((uv[:, 0] * size[0] - x) / w, (uv[:, 1] * size[1] - y) / h)), 1).astype(float)          # -> two joints and how much of the second
            [o.append(q) for o, q in zip(out, (X @ R.T + A(at, float), N @ (R / s).T, np.c_[T @ (R / s).T, side], uv, J, I + n))]; n += len(X)
    return tuple(np.concatenate(q) for q in out)


# ------------------------------------------------------------------------------------------------------------------ shapes a thing is put together from
def along(P, n=400):
    """A smooth way through places -> f(0..1) = place, the way there, and how long it is."""
    P = A(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); out = []
    for i in range(1, len(Q) - 2): t = np.linspace(0, 1, 60, endpoint=False)[:, None]; a, b, c, d = Q[i - 1:i + 3]; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - 3 * c + d - a) * t ** 3))
    C = np.vstack(out + [P[-1:]]) if len(P) > 2 else P; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; L_ = s[-1]; q = np.linspace(0, L_, n); C = np.stack([np.interp(q, s, C[:, k]) for k in range(3)], 1); T = unit(np.gradient(C, axis=0)); at = lambda M, v: np.stack([np.interp(v, q / L_, M[:, k]) for k in range(3)], -1); return (lambda v: at(C, v)), (lambda v: unit(at(T, v))), L_


def beam(P, wide, thick, side, e=8., cap=.010, more=None, ridge=0.):
    """A bar along a way. wide, thick: half of it, a number or f(0..1); side: which way `wide` goes. e: 2 round, 8 nearly square. Its ends are rounded over `cap` metres. more(u, metres along) -> thicker by so much."""
    at, way, L_ = along(P); w, t = (k if callable(k) else (lambda v, k=k: k + 0 * v) for k in (wide, thick)); side = A(side, float)
    def f(U, V):
        T = way(V); S = unit(side - T * (T @ side)[..., None]); N = np.cross(T, S); s = V * L_; k = np.sqrt(np.clip(1 - (1 - np.clip(np.minimum(s, L_ - s) / cap, 0, 1)) ** 2, 0, 1)); a = U * TAU; c, d = np.cos(a), np.sin(a); r = (np.abs(c) ** e + np.abs(d) ** e) ** (-1 / e); m = 0 if more is None else more(U, s); W_, H_ = w(V), t(V) * (1 - ridge * np.abs(np.clip(r * c, -1, 1)))
        return at(V) + S * (r * c * (W_ * (.80 + .20 * k) * (k > 0) + m))[..., None] + N * (r * d * (H_ * (.80 + .20 * k) * (k > 0) + m))[..., None]
    f.long, f.cap = L_, cap; return f


def rims(f, n, least=(0, 0, 0, 0), cap=.010):
    """Rows for a beam in each of four levels: its rounded ends and n[level] pieces between."""
    c = cap / f.long; return [None if k is None else L(0, *((c * .02, c * .3, c) if i == 0 else (c * .05, c) if i == 1 else (c * .5,)), *np.linspace(c, 1 - c, k + 1)[1:-1], *((1 - c, 1 - c * .3, 1 - c * .02) if i == 0 else (1 - c, 1 - c * .05) if i == 1 else (1 - c * .5,)), 1) for i, k in enumerate(n)]
def square_u(): d = lambda *a: L(0, 1, *[c + s * q / 360 for c in (.125, .375, .625, .875) for q in a for s in (-1, 1)]); return [d(5, 17), d(8), L(0, .125, .375, .625, .875, 1), L(0, .125, .375, .625, .875, 1)]


def bevel(P, b=.006):
    """An outline (r, y) with its corners taken off."""
    P = [A(p, float) for p in P]; out = [P[0]]
    for a, p, c in zip(P, P[1:], P[2:]): x, y = np.linalg.norm(a - p), np.linalg.norm(c - p); k = min(b, x * .4, y * .4); out += [p + (a - p) / x * k, p + (c - p) / y * k]
    return A(out + [P[-1]])


def spun(P, sides=0, flat=None, teeth=None):
    """An outline (r, y) turned round y. sides: forged with so many flats, where flat(r, y) says so (0 to 1)."""
    P = A(P, float); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; s = s / s[-1]
    def f(U, V):
        r, y = np.interp(V, s, P[:, 0]), np.interp(V, s, P[:, 1]); a = U * TAU
        if sides: b = (a % (TAU / sides)) - np.pi / sides; r = r * (1 + (np.cos(np.pi / sides) / np.cos(b) - 1) * (1 if flat is None else flat(r, y)))
        return np.stack([r * np.cos(a), y, -r * np.sin(a)], -1)
    f.rows = s; f.long = np.linalg.norm(np.diff(P, axis=0), axis=1).sum(); f.mid = P.mean(0); return f


def rows(f, eps=(0, .009, .03, .09)):
    """Rows for a spun thing: every corner of the outline, coarser levels without what is finer than eps metres."""
    out = []
    for e in eps:
        if e is None: out.append(None); continue
        q = [0.]
        for k in f.rows[1:-1]:
            if (k - q[-1]) * f.long >= e and (1 - k) * f.long >= e * .6: q.append(k)
        out.append(A(q + [1.]))
    return out
def flats_u(n): return [n_(2 * n), n_(n), n_(n), n_(max(3, n // 2))]


def mirrored(f):
    g = lambda U, V: f(1 - U, V) * A((-1., 1, 1)); g.__dict__.update(f.__dict__); return g


def packed(pieces, size, px, pad=6):
    """Gives every sheet its place on the picture, by its size in metres (px a metre, times the piece's `fine`). Pieces with the same `sheet` share one."""
    want = {}
    for p in pieces:
        k = p.get('sheet', p['name'])
        if k not in want: U, V = np.meshgrid(np.linspace(0, 1, 60), np.linspace(0, 1, 120)); P = p['f'](U, V); want[k] = [int(np.clip(np.linalg.norm(np.diff(P, axis=a), axis=2).sum(a - 0 if a == 1 else 0).mean() * px * p.get('fine', 1.), 24, size[i] - 2 * pad)) for i, a in ((0, 1), (1, 0))]
    q = 4; W = size[0] // q; sky = np.zeros(W, int); at = {}          # each where the pile is lowest, the tall ones first
    for k, (w, h) in sorted(want.items(), key=lambda v: (-v[1][1], -v[1][0])):
        n = -(-(w + 2 * pad) // q); top = np.max(np.lib.stride_tricks.sliding_window_view(sky, n), 1); i = int(top.argmin()); at[k] = (i * q + pad, int(top[i]) + pad, w, h); sky[i:i + n] = top[i] + h + 2 * pad
    used = sum(w * h for w, h in want.values()) / size[0] / size[1]
    if sky.max() > size[1]: raise SystemExit(f'the picture is too small: {sky.max()} of {size[1]} lines; used {used:.2f}')
    print('sheets', len(want), 'lines', sky.max(), 'of', size[1], f'used {used:.2f}')
    for p in pieces: p['box'] = at[p.get('sheet', p['name'])]
    return pieces


def edges(P, closed, out=None):
    """Of a sheet: where it is sharp outwards (things rub there) and where it is hollow (dirt stays), 0 to 1 each."""
    du, dv = (np.roll(P, -1, 1) - np.roll(P, 1, 1)) / 2 if closed else np.gradient(P, axis=1), np.gradient(P, axis=0); n = np.cross(du, dv); n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-15); way = P - P.mean(1, keepdims=True) if closed else np.broadcast_to(out if out is not None else n[n.shape[0] // 2, n.shape[1] // 2], P.shape); n = n * (1 if (n * way).sum() > 0 else -1)
    a, b = (np.roll(n, -1, 1) - np.roll(n, 1, 1)) / 2 if closed else np.gradient(n, axis=1), np.gradient(n, axis=0); k = [(x * y).sum(-1) / np.maximum((y * y).sum(-1), 1e-9) for x, y in ((a, du), (b, dv))]; k = [np.clip(q, -900, 900) for q in k]
    def soft_(m, n_=2):
        for _ in range(n_): m = (np.roll(m, 1, 1) + np.roll(m, -1, 1) + m * 2 + np.vstack([m[1:], m[-1:]]) + np.vstack([m[:1], m[:-1]])) / 6
        return m
    return soft_(sm(np.maximum(*k), 45, 260)), soft_(sm(-np.minimum(*k), 25, 180), 4)


# ------------------------------------------------------------------------------------------------------------------ the picture
CELEST = dict(deep=(.008, .018, .024), body=(.016, .050, .058), light=(.040, .150, .158), sheen=(.040, .036, .084), edge=(.23, .31, .32)); BRONZE = dict(deep=(.045, .030, .017), body=(.136, .090, .050), light=(.235, .160, .090), edge=(.52, .39, .22), green=(.055, .115, .098))


def veins(N):
    """The lines in it, 0 to 1: the same ones glow when it gets hot."""
    g = np.random.default_rng(N.g.bit_generator.seed_seq); q = Noise(1, N.a, N.l, N.h, N.w, N.closes); q.g, q.loops = g, N.loops; flow = q(.035, .10, 3, .55) * 3.0 + q(.09, .09, 2) * 1.2; return sm(np.abs((flow % 1) * 2 - 1), .74, 1.)


def celestium(N, worn, hollow, waves=1., hammer=1.):
    """Dark blue-green metal, oily, with lines in it like in water; pale where it rubs. -> colour, rough, metal, height"""
    big, mid, fine = N(.09, .09, 2), N(.016, .016, 2), N(.0028, .0028, 2); s = N.scratches(int(240 * N.a * N.l / .05), .03); w, d = np.clip(worn + .25 * mid * (worn > .02) + .10 * fine, 0, 1), np.clip(hollow + .20 * mid * (hollow > .02), 0, 1)
    vein = veins(N) * waves; c = mix(CELEST['body'], CELEST['light'], np.clip(.18 + .26 * mid + .75 * vein + .10 * fine, 0, 1)[..., None]); c = mix(c, CELEST['sheen'], (np.clip(big * .9 - .1, 0, 1) * .55)[..., None]); c = mix(c, CELEST['deep'], (d * .85)[..., None]); c = mix(c, (.085, .068, .048), (np.clip(d * 1.3 - .45 + .35 * mid, 0, 1) * .55)[..., None]); c = mix(c, CELEST['edge'], np.clip(w * .72 + s * .14 * (1 - d), 0, 1)[..., None])
    return c, np.clip(.40 + .20 * d - .12 * w + .05 * mid + .04 * fine - .05 * vein, .18, .92), np.clip(1 - .45 * d, 0, 1), .00045 * hammer * mid + .00004 * fine + .00040 * vein * waves - .00006 * s


def bronze(N, worn, hollow, hammer=1.):
    mid, fine = N(.016, .016, 2), N(.0028, .0028, 2); s = N.scratches(int(220 * N.a * N.l / .05), .025); w, d = np.clip(worn + .22 * mid * (worn > .02), 0, 1), np.clip(hollow + .22 * mid * (hollow > .02), 0, 1); c = mix(BRONZE['body'], BRONZE['light'], np.clip(.38 + .40 * mid + .14 * fine, 0, 1)[..., None]); c = mix(c, BRONZE['deep'], (d * .88)[..., None])
    c = mix(c, BRONZE['green'], (np.clip(.75 * mid + d - .60, 0, 1) * .55)[..., None]); return mix(c, BRONZE['edge'], np.clip(w * .72 + s * .18, 0, 1)[..., None]), np.clip(.47 + .22 * d - .16 * w + .05 * fine, .2, .9), np.clip(1 - .45 * d, 0, 1), .00030 * hammer * mid + .00004 * fine - .00005 * s


IRON = dict(deep=(.0055, .0052, .0050), body=(.0190, .0188, .0195), light=(.043, .042, .042), edge=(.36, .355, .345), rust=(.105, .036, .011), crust=(.030, .0115, .0055), blue=(.010, .046, .055))


def iron(N, worn, hollow, hammer=1., rust=1., blue=1.):
    """Black forged iron: scale from the fire on it, hammer marks, bright only where something rubs, rust in the hollows, and there too what is left of the Ancients' blue. -> colour, rough, metal, height"""
    big, mid, fine = N(.09, .09, 2), N(.015, .015, 2), N(.0026, .0026, 2); s = N.scratches(int(260 * N.a * N.l / .05), .03); w = np.clip(worn + .30 * mid * (worn > .02) + .14 * fine * (worn > .02), 0, 1); d = np.clip(hollow + .20 * mid * (hollow > .02), 0, 1); scale = sm(N(.011, .014, 2) + .35 * fine, .15, .45)          # plates of scale that haven't come off
    r_ = np.clip(sm(d * .95 + .42 * big + .30 * mid + .12 * fine, .42, .95) * (1 - w) * rust, 0, 1); b_ = np.clip(sm(d * .8 - .50 * big + .25 * mid, .45, .9) * (1 - w) * (1 - r_) * blue, 0, 1)
    c = mix(IRON['body'], IRON['light'], np.clip(.30 + .30 * mid + .20 * fine - .35 * scale, 0, 1)[..., None]); c = mix(c, IRON['deep'], (np.clip(d * .8, 0, 1))[..., None]); c = mix(c, mix(IRON['crust'], IRON['rust'], np.clip(.35 + .45 * mid + .45 * fine, 0, 1)[..., None]), (r_ * .85)[..., None]); c = mix(c, IRON['blue'], (b_ * .75)[..., None]); c = mix(c, IRON['edge'], np.clip(w ** 1.4 * .85 + s * .10 * (1 - d), 0, 1)[..., None])
    return c, np.clip(.56 + .10 * scale + .28 * r_ + .06 * fine - .30 * w - .04 * mid, .2, .95), np.clip(1 - .80 * r_ - .30 * b_ - .15 * scale, 0, 1), .00050 * hammer * mid + .00004 * fine + .00016 * scale + .00012 * r_ * fine - .00005 * s


def plates(N, wide, long):
    """Scale as it breaks: angular plates of about wide x long metres. -> each plate's own number 0 to 1, how far from its edge (0 to 1)"""
    nu, nv = max(3, round(N.a / wide)), max(2, round(N.l / long)); jit = N.g.uniform(.08, .92, (nv + 2, nu, 2)); own = N.g.uniform(size=(nv + 2, nu)); wob = N(wide * .5, long * .5, 2) * .16
    x, y = (np.arange(N.w) + .5) / N.w * nu, (np.arange(N.h) + .5) / N.h * nv; X, Y = np.meshgrid(x, y); X, Y = X + wob, Y + wob[::-1, ::-1]; i, j = np.floor(X).astype(int), np.floor(Y).astype(int); near, next_, which = np.full(X.shape, 9.), np.full(X.shape, 9.), np.zeros(X.shape)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1): r, c = (j + b) % nv if N.loops else np.clip(j + b + 1, 0, nv + 1), (i + a) % nu; d = np.hypot(i + a + jit[r, c, 0] - X, j + b + jit[r, c, 1] - Y); less = d < near; next_ = np.where(less, near, np.minimum(next_, d)); which = np.where(less, own[r, c], which); near = np.where(less, d, near)
    return which, np.clip((next_ - near) / .5, 0, 1)


def forge_heat(x):
    """How hot a place of the iron is against the rest of it, 0 to 1 -> the light it gives, before the creature's own colour is laid over it: what is cooler is redder as well as darker."""
    x = np.clip(x, 0, 1); return np.stack([np.interp(x, (0, .2, .45, .7, 1), k) for k in ((.004, .055, .30, .70, 1.), (.0005, .008, .085, .36, .92), (.0, .001, .014, .13, .72))], -1)


def pictures(pieces, paint, size, out):
    """paint(piece, h, w, U, V, P, noise) -> colour (linear), rough, metal, height (metres), shade[, glow]. Writes <out>_albedo, _normal, _orm."""
    from PIL import Image
    W, H = size; alb, orm, nrm = np.full((H, W, 3), .10), np.tile(A((1., .7, 0)), (H, W, 1)), np.tile(A((.5, .5, 1.)), (H, W, 1)); done = set()
    for p in pieces:
        x, y, w, h = p['box']
        if p['box'] in done: continue
        done.add(p['box']); pad = 5; closed = p['closed']; U, V = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h); P = p['f'](U, V); N = noise_of(p, h, w, P); c, r, m, z, s = paint(p, h, w, U, V, P, N)
        du, dv = np.linalg.norm(np.gradient(P, axis=1), axis=2), np.linalg.norm(np.gradient(P, axis=0), axis=2); gu = ((np.roll(z, -1, 1) - np.roll(z, 1, 1)) / 2 if closed else np.gradient(z, axis=1)) / np.maximum(du, 2e-5); gv = np.gradient(z, axis=0) / np.maximum(dv, 2e-5); n = unit(np.stack([-np.clip(gu, -1.2, 1.2), np.clip(gv, -1.2, 1.2), np.ones_like(z)], -1)); lin = np.clip(c, 0, 1); srgb = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.maximum(lin, 1e-9) ** (1 / 2.4) - .055)
        for img, q in ((alb, srgb * (.62 + .38 * s)[..., None]), (orm, np.stack([s, r, m], -1)), (nrm, n * .5 + .5)): big = np.pad(q, ((pad, pad), (pad, pad), (0, 0)), 'edge'); big[:, :pad], big[:, -pad:] = (big[:, w:w + pad], big[:, pad:2 * pad]) if closed else (big[:, :pad], big[:, -pad:]); a, b = max(y - pad, 0), max(x - pad, 0); t = img[a:y + h + pad, b:x + w + pad]; t[:] = big[a - (y - pad):, b - (x - pad):][:t.shape[0], :t.shape[1]]
    out = Path(out); out.parent.mkdir(parents=True, exist_ok=True)
    for name, q in (('albedo', alb), ('normal', nrm), ('orm', orm)): Image.fromarray((np.clip(q, 0, 1) * 255 + .5).astype('u1')).save(f'{out}_{name}.png', optimize=True)
    print('picture:', len(done), 'sheets on', size, sum(Path(f'{out}_{k}.png').stat().st_size for k in ('albedo', 'normal', 'orm')) // 1024, 'KB')


def glow(pieces, how, size, out, less=2):
    """how(piece, h, w, U, V, P, noise) -> 0..1: how hot, or (h, w, 3) the light itself. One picture, `less` times as coarse."""
    from PIL import Image
    img, done = np.zeros((size[1] // less, size[0] // less, 3)), set()
    for p in pieces:
        if p['box'] in done: continue
        done.add(p['box']); x, y, w, h = p['box']; pad = 6; U, V = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h); P = p['f'](U, V); N = noise_of(p, h, w, P); g = how(p, h, w, U, V, P, N); g = np.repeat(g[..., None], 3, 2) if g.ndim == 2 else g
        g = np.pad(g, ((pad, pad), (pad, pad), (0, 0)), 'wrap'); g = g[:g.shape[0] // less * less, :g.shape[1] // less * less].reshape(g.shape[0] // less, less, -1, less, 3).mean((1, 3)); a, b = max(y - pad, 0) // less, max(x - pad, 0) // less; t = img[a:a + g.shape[0], b:b + g.shape[1]]; t[:] = g[:t.shape[0], :t.shape[1]]
    lin = np.clip(img, 0, 1); q = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.maximum(lin, 1e-9) ** (1 / 2.4) - .055); Image.fromarray((q * 255 + .5).astype('u1')).save(out, optimize=True); print('glow:', Path(out).stat().st_size // 1024, 'KB')


# ------------------------------------------------------------------------------------------------------------------ files
class Glb:
    """joints: (name, its parent's name or None, place in the parent, turn in the parent). Everything goes in with the game's x and is turned round on the way."""
    def __init__(s, joints, by):
        s.b, s.names = bytearray(), [j[0] for j in joints]; at = {}; nodes = []
        for name, up, p, R in joints:
            M = np.eye(4); M[:3, :3], M[:3, 3] = R, p; at[name] = (at[up] if up else np.eye(4)) @ M; q = s.q(quat(A(R, float))); nodes.append(dict(name=name, translation=[float(-p[0]), float(p[1]), float(p[2])], rotation=[float(x) for x in q]))
        for i, (name, up, *_) in enumerate(joints):
            if up: nodes[s.names.index(up)].setdefault('children', []).append(i)
        s.j = dict(asset=dict(version='2.0', generator=by), scene=0, scenes=[dict(nodes=[0])], nodes=nodes, accessors=[], bufferViews=[]); m = np.diag((-1., 1, 1, 1)); s.rest = at; s.j['skins'] = [dict(joints=list(range(len(joints))), skeleton=0, inverseBindMatrices=s.put(A([np.linalg.inv(m @ at[n] @ m).T.reshape(16) for n in s.names]).astype('f4')))]
    @staticmethod
    def q(q): return A(q) * (1, -1, -1, 1)
    def put(s, a, kind=None, target=None, ends=False):
        a = A(a); a = a.astype('<f4') if a.dtype.kind == 'f' else a
        while len(s.b) % 4: s.b.append(0)
        s.j['bufferViews'].append(dict(buffer=0, byteOffset=len(s.b), byteLength=a.nbytes, **({'target': target} if target else {}))); s.b += a.tobytes(); k = a.reshape(len(a), -1).shape[1]; s.j['accessors'].append(dict(bufferView=len(s.j['bufferViews']) - 1, componentType={'<f4': 5126, '<u2': 5123, '<u4': 5125, '|u1': 5121}[a.dtype.str], count=len(a), type=kind or {1: 'SCALAR', 2: 'VEC2', 3: 'VEC3', 4: 'VEC4', 16: 'MAT4'}[k], **(dict(min=[float(x) for x in a.reshape(len(a), -1).min(0)], max=[float(x) for x in a.reshape(len(a), -1).max(0)]) if ends else {}))); return len(s.j['accessors']) - 1
    def body(s, name, material, M):
        P, N, T, uv, J, F = M; assert len(P) < 65536, len(P); j = np.zeros((len(P), 4), 'u1'); w = np.zeros((len(P), 4), 'f4'); two = (J[:, 2] > 1e-4) & (J[:, 0] != J[:, 1]); j[:, 0], j[:, 1] = J[:, 0], np.where(two, J[:, 1], 0); w[:, 1] = np.where(two, J[:, 2], 0); w[:, 0] = 1 - w[:, 1]; x = A((-1, 1, 1)); a = dict(POSITION=s.put(P * x, target=34962, ends=True), NORMAL=s.put(N * x, target=34962), TANGENT=s.put(np.c_[T[:, :3] * x, -T[:, 3]], target=34962), TEXCOORD_0=s.put(uv, target=34962), JOINTS_0=s.put(j, target=34962), WEIGHTS_0=s.put(w, target=34962))
        s.j.setdefault('materials', []).append(dict(name=material, doubleSided=False, pbrMetallicRoughness=dict(metallicFactor=1, roughnessFactor=1))); s.j.setdefault('meshes', []).append(dict(name=name, primitives=[dict(attributes=a, indices=s.put(F[:, [0, 2, 1]].reshape(-1).astype('<u2'), target=34963), material=len(s.j['materials']) - 1)])); s.j['nodes'].append(dict(name=name + '_body', mesh=len(s.j['meshes']) - 1, skin=0)); s.j['scenes'][0]['nodes'].append(len(s.j['nodes']) - 1)
    def clip(s, name, t, moves):
        """moves: joint -> dict(at=(n, 3), turn=(n, 4), size=(n, 3)); what isn't there stays as at rest."""
        t = A(t, float); i = s.put(t, ends=True); an = dict(name=name, samplers=[], channels=[])
        for j, m in moves.items():
            for k, path in (('turn', 'rotation'), ('at', 'translation'), ('size', 'scale')):
                if k in m: v = A(m[k], float); v = s.q(v) if k == 'turn' else v * (-1, 1, 1) if k == 'at' else v; an['samplers'].append(dict(input=i, output=s.put(v), interpolation='LINEAR')); an['channels'].append(dict(sampler=len(an['samplers']) - 1, target=dict(node=s.names.index(j), path=path)))
        s.j.setdefault('animations', []).append(an)
    def save(s, path):
        while len(s.b) % 4: s.b.append(0)
        s.j['buffers'] = [dict(byteLength=len(s.b))]; j = json.dumps(s.j, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); path = Path(path); path.parent.mkdir(parents=True, exist_ok=True); path.write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(s.b)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(s.b), b'BIN\0') + bytes(s.b)); return path
