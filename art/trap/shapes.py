# SPDX-License-Identifier: MIT
"""What a trap is made of: rope that is pulled tight round things, raw trunks, boulders, and lumps of clay. numpy only. Metres; x to the side, y up, z ahead."""
import numpy as np

A = np.asarray
RNG = np.random.default_rng


def unit(v, axis=-1):
    return v / np.maximum(np.linalg.norm(v, axis=axis, keepdims=True), 1e-9)


# ------------------------------------------------------------------------------------------------------------------ noise
_P = RNG(7).permutation(256)
_G = unit(RNG(8).normal(size=(256, 3)))


def noise(p):
    """Smooth noise in space, about -1 to 1."""
    p = A(p, float); i = np.floor(p).astype(int); f = p - i; w = f * f * f * (f * (f * 6 - 15) + 10); out = 0.
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = _P[(_P[(_P[(i[..., 0] + dx) & 255] + i[..., 1] + dy) & 255] + i[..., 2] + dz) & 255]
                g = np.einsum('...k,...k->...', _G[h], f - A([dx, dy, dz]))
                out = out + g * (w[..., 0] if dx else 1 - w[..., 0]) * (w[..., 1] if dy else 1 - w[..., 1]) * (w[..., 2] if dz else 1 - w[..., 2])
    return out * 1.6


def fbm(p, n=4, gain=.5):
    out, a = 0., 1.
    for k in range(n):
        out, a, p = out + a * noise(A(p) + 17.3 * k), a * gain, A(p) * 2.03
    return out


# ------------------------------------------------------------------------------------------------------------------ meshes
class Model:
    """Parts with a name, corners, triangles, places on the picture and what they are made of."""

    def __init__(s): s.parts, s.lines = [], []          # lines: how each rope runs and how thick it is there, for the models of the game (levels.py)

    def add(s, name, V, F, what, uv=None, smooth=True):
        F = A(F, int)
        if F.shape[1] == 4: F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]])
        s.parts.append(dict(name=name, V=A(V, np.float32), F=F.astype(np.int32), what=what, uv=np.zeros((len(V), 2), np.float32) if uv is None else A(uv, np.float32), smooth=smooth))
        return s

    def join(s, o, move=None):
        for p in o.parts: s.parts.append(dict(p, V=p['V'] if move is None else A(move(p['V']), np.float32)))
        for q in o.lines: s.lines.append(dict(q, P=q['P'] if move is None else A(move(q['P']), np.float32)))
        return s

    def count(s): return sum(len(p['F']) for p in s.parts)

    def save(s, path):
        d = {}
        for i, p in enumerate(s.parts):
            for k in ('V', 'F', 'uv'): d[f'{i}.{k}'] = p[k]
        for i, q in enumerate(s.lines): d[f'line{i}.P'], d[f'line{i}.r'] = A(q['P'], np.float32), A(q['r'], np.float32)
        d['line_names'], d['line_what'] = A([q['name'] for q in s.lines], str), A([q['what'] for q in s.lines], str); d['names'] = A([p['name'] for p in s.parts]); d['what'] = A([p['what'] for p in s.parts]); d['smooth'] = A([p['smooth'] for p in s.parts])
        np.savez(path, **d)


def grid(n, m, wrap):
    """Squares between n rings of m corners."""
    i = np.arange(n * m).reshape(n, m); j = np.roll(i, -1, 1) if wrap else i[:, 1:]; a = i if wrap else i[:, :-1]
    return np.stack([a[:-1], j[:-1], j[1:], a[1:]], -1).reshape(-1, 4)


def frames(P):
    """Two directions square to a line, that don't spin along it."""
    T = unit(np.gradient(P, axis=0)); U = np.zeros_like(P); a = np.eye(3)[np.abs(T[0]).argmin()]; U[0] = unit(a - T[0] * (a @ T[0]))
    for i in range(1, len(P)):
        u = U[i - 1] - T[i] * (U[i - 1] @ T[i]); n = np.linalg.norm(u); U[i] = u / n if n > 1e-6 else U[i - 1]
    return T, U, np.cross(T, U)


def along(P, ds=None, n=None):
    """The same line in even steps."""
    P = A(P, float); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; n = n or max(2, int(round(d[-1] / ds)) + 1); s = np.linspace(0, d[-1], n)
    return np.stack([np.interp(s, d, P[:, k]) for k in range(3)], 1)


def smooth(P, ds):
    """A soft line through these places."""
    P = A(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); out = []
    for i in range(len(P) - 1):
        a, b, c, d = Q[i:i + 4]; t = np.linspace(0, 1, 12, endpoint=False)[:, None]
        out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return along(np.vstack(out + [P[-1:]]), ds)


def tube(P, r, sides=7, ends=True):
    """A round line, with places on the picture: once round, and metres along by its thickness."""
    P = A(P, float); n = len(P); r = np.broadcast_to(A(r, float), n); T, U, W = frames(P); a = np.arange(sides + 1) * 2 * np.pi / sides
    V = P[:, None] + r[:, None, None] * (np.cos(a)[None, :, None] * U[:, None] + np.sin(a)[None, :, None] * W[:, None]); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    uv = np.stack(np.broadcast_arrays(np.arange(sides + 1)[None] / sides, (d / (2 * np.pi * np.maximum(r.mean(), 1e-6)))[:, None]), -1); V, uv, F = V.reshape(-1, 3), uv.reshape(-1, 2), grid(n, sides + 1, False)
    F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]])
    if ends:
        k = len(V); V = np.vstack([V, P[:1] - T[:1] * r[0] * .5, P[-1:] + T[-1:] * r[-1] * .5]); uv = np.vstack([uv, [[.5, 0]], [[.5, uv[-1, 1]]]]); i = np.arange(sides); z = (n - 1) * (sides + 1)
        F = np.vstack([F, np.stack([i + 1, i, np.full(sides, k)], 1), np.stack([z + i, z + i + 1, np.full(sides, k + 1)], 1)])
    return V, F, uv


def rope(m, name, P, r, what='rope', strands=False, sides=7, ds=None, fray=(False, False), seed=0):
    """A rope along a line. strands: three real ones laid round each other; else a round one whose strands are painted later."""
    P = A(P, float)
    if strands:
        pitch = 7.2 * r; Q = along(P, pitch / 10); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]; _, U, W = frames(Q)
        for k in range(3):
            a = 2 * np.pi * (d / pitch + k / 3); V, F, uv = tube(Q + r * .50 * (np.cos(a)[:, None] * U + np.sin(a)[:, None] * W), r * .56, 6); m.add(name, V, F, what, uv)
    else:
        V, F, uv = tube(along(P, ds or 2.2 * r), r, sides); m.add(name, V, F, what, uv)
    m.lines.append(dict(name=name, what=what, P=along(P, 1.0 * r), r=np.full(1, r * (1.06 if strands else 1.)))); g = RNG(seed + 5)
    for end, on in ((0, fray[0]), (-1, fray[1])):
        if not on: continue
        T = unit(P[end] - P[1 if end == 0 else -2]); a = np.eye(3)[np.abs(T).argmin()]; U = unit(a - T * (a @ T)); W = np.cross(T, U)
        V, F, uv = tube(along(np.stack([P[end] - T * 2.4 * r, P[end] - T * 1.0 * r]), n=6), r * A([1.02, 1.13, 1.15, 1.15, 1.13, 1.02]), 10); m.add(name, V, F, 'cord', uv); m.lines.append(dict(name=name, what='cord', P=np.stack([P[end] - T * 2.5 * r, P[end] - T * .7 * r]), r=np.full(1, r * 1.16)))          # whipped, or it would come apart altogether
        for k in range(11):
            b = 2 * np.pi * k / 11 + g.normal() * .2; o = (np.cos(b) * U + np.sin(b) * W) * r * (.62 if k % 3 else .2); long = r * g.uniform(3, 5.5)
            t = np.linspace(0, 1, 5)[:, None]; L = P[end] - T * r + o + T * long * t + (o * 1.5 + A([0, -r * .8, 0])) * t ** 2 + g.normal(size=3) * r * .25 * t
            V, F, uv = tube(L, r * .17 * (1 - .75 * t[:, 0]), 4); m.add(name, V, F, what, uv)
    return m


# ------------------------------------------------------------------------------------------------------------------ rope pulled tight
class Round:
    """Something round along a line, thicker here and thinner there: a trunk, a spar, another rope."""

    def __init__(s, P, R): s.P, s.R = A(P, float), np.broadcast_to(A(R, float), len(P)).copy()

    def close(s, X, far):
        """The part of it near these places."""
        lo, hi = X.min(0) - far - s.R.max(), X.max(0) + far + s.R.max(); a, b = np.minimum(s.P[:-1], s.P[1:]), np.maximum(s.P[:-1], s.P[1:]); i = np.nonzero(((b > lo) & (a < hi)).all(1))[0]
        return s if not len(i) else Round(s.P[i[0]:i[-1] + 2], s.R[i[0]:i[-1] + 2])

    def off(s, X):
        """How far these places are outside it, and which way out."""
        a, b = s.P[:-1], s.P[1:]; d = b - a; best, way = np.full(len(X), 1e9), np.zeros((len(X), 3))
        for lo in range(0, len(a), 64):
            aa, dd = a[lo:lo + 64], d[lo:lo + 64]; t = np.clip(np.einsum('ijk,jk->ij', X[:, None] - aa[None], dd) / np.maximum((dd * dd).sum(1), 1e-12), 0, 1)
            w = X[:, None] - (aa[None] + t[..., None] * dd[None]); l = np.linalg.norm(w, axis=2); R = s.R[:-1][lo:lo + 64][None] * (1 - t) + s.R[1:][lo:lo + 64][None] * t; q = l - R; j = q.argmin(1); i = np.arange(len(X))
            c = q[i, j]; k = c < best; best[k] = c[k]; way[k] = (w[i, j] / np.maximum(l[i, j], 1e-9)[:, None])[k]
        return best, way


class Skin(Round):
    """A trunk as uneven as it really is: its half thickness at places along it (rows) and round it (columns)."""

    def __init__(s, P, G, U, W): s.P, s.G, s.U, s.W, s.R = P, G, U, W, G.max(1)

    def close(s, X, far):
        lo, hi = X.min(0) - far - s.R.max(), X.max(0) + far + s.R.max(); i = np.nonzero(((s.P > lo) & (s.P < hi)).all(1))[0]
        if not len(i): return s
        k = slice(max(0, i[0] - 2), i[-1] + 3); return Skin(s.P[k], s.G[k], s.U[k], s.W[k])

    def off(s, X):
        a, d = s.P[:-1], np.diff(s.P, axis=0); q = X[:, None] - a[None]; t = np.clip(np.einsum('ijk,jk->ij', q, d) / (d * d).sum(1), 0, 1); w = q - t[..., None] * d[None]; l = np.linalg.norm(w, axis=2); j = l.argmin(1); i = np.arange(len(X)); t, w, l = t[i, j], w[i, j], np.maximum(l[i, j], 1e-9)
        return l - s.half(j, t, np.arctan2((w * s.W[j]).sum(1), (w * s.U[j]).sum(1))), w / l[:, None]

    def half(s, j, t, ang):
        n = s.G.shape[1]; c = (ang / (2 * np.pi) % 1) * n; k = c.astype(int) % n; f = c - np.floor(c); g = lambda r: s.G[r, k] * (1 - f) + s.G[r, (k + 1) % n] * f; return g(j) * (1 - t) + g(np.minimum(j + 1, len(s.G) - 1)) * t

    def at(s, height, way=None):
        """Its middle at a height, the way it grows there, and how thick it is towards a side."""
        i = np.interp(height, s.P[:, 1], np.arange(len(s.P))); j = int(min(i, len(s.P) - 2)); t = i - j; c = s.P[j] * (1 - t) + s.P[j + 1] * t; T = unit(s.P[j + 1] - s.P[j])
        return c, T, None if way is None else float(s.half(np.array([j]), np.array([t]), np.array([np.arctan2(way @ s.W[j], way @ s.U[j])]))[0])


class Hull:
    """A thing with flat sides: their ways out, and how far from its middle they lie."""

    def __init__(s, at, N, D): s.at, s.N, s.D = A(at, float), unit(A(N, float)), A(D, float)

    def close(s, X, far): return s

    def off(s, X): q = (X - s.at) @ s.N.T - s.D; j = q.argmax(1); return q[np.arange(len(X)), j], s.N[j]


class Ball:
    """A lump, longer one way than the other."""

    def __init__(s, at, half): s.at, s.half = A(at, float), A(half, float)

    def close(s, X, far): return s

    def off(s, X):
        q = (X - s.at) / s.half; l = np.maximum(np.linalg.norm(q, axis=1), 1e-9); n = unit(q / s.half); return (l - 1) * np.linalg.norm(q / l[:, None] * s.half, axis=1), n


def tighten(P, r, things=(), steps=220, pull=.45, ds=None, hold=(1, 1), sinks=.10):
    """The line a rope takes when both ends are pulled: as short as it can be, outside of all things and of itself."""
    ds = ds or .8 * r; P = along(P, ds); near = 2 * r * .96; gap = int(np.ceil(3.4 * r / ds)); every = 6; things = [t.close(P, 6 * r + .12) for t in things]; pairs = None
    for n in range(steps):
        if n and n % 20 == 0: a, b = P[0].copy(), P[-1].copy(); P = along(P, ds); P[0], P[-1] = a, b; pairs = None
        if pairs is None or n % every == 0:          # who may touch whom in the next steps
            c = P.astype(np.float32); q = (c * c).sum(1); D2 = q[:, None] + q[None] - 2 * c @ c.T; i, j = np.nonzero(np.triu(D2 < (near + 2.2 * r) ** 2, gap)); pairs = i, j
        k = pull * (1 if n < steps * .75 else max(0., (steps - n) / (steps * .25)))
        H0, H1 = P[:hold[0]].copy(), P[-hold[1]:].copy(); Q = P.copy(); e = (1, 7, 1, 4)[n % 4] if n < steps * .8 else 1; e = min(e, (len(P) - 1) // 2); Q[e:-e] += np.clip(k * ((P[:-2 * e] + P[2 * e:]) / 2 - P[e:-e]), -.9 * r, .9 * r); P = Q; i, j = pairs
        for _ in range(3):
            D = P[i] - P[j]; l = np.linalg.norm(D, axis=1); x = l < near
            if x.any():
                ii, jj = i[x], j[x]; push = D[x] * ((near - l[x]) / np.maximum(l[x], 1e-6) * .5)[:, None]; m = np.bincount(ii, minlength=len(P)) + np.bincount(jj, minlength=len(P)); w = np.stack([np.bincount(ii, push[:, e], len(P)) - np.bincount(jj, push[:, e], len(P)) for e in range(3)], 1); P = P + w / np.maximum(m, 1)[:, None]
            for t in things:
                o, w = t.off(P); inside = o < r * (1 - sinks); P[inside] += w[inside] * (r * (1 - sinks) - o[inside])[:, None]
            P[:hold[0]], P[-hold[1]:] = H0, H1
    return P


def hangs(a, b, sag, n=24):
    """From one place to the other, sagging by so much in the middle."""
    t = np.linspace(0, 1, n)[:, None]; return A(a) * (1 - t) + A(b) * t - A([0, 1, 0]) * sag * 4 * t * (1 - t)


def turn_to(way, up=(0, 1, 0)):
    """The turn that lays the y axis along a way. Columns: x, y, z."""
    y = unit(A(way, float)); u = A(up, float); u = u if abs(u @ y) < .95 else A([1., 0, 0]); x = unit(np.cross(y, u)); return np.stack([x, y, np.cross(x, y)], 1)


def spiral(at, way, r, first, last, turns, rise, n=26, out=0.):
    """Round an axis: from one angle on, so many turns, climbing by `rise` in all."""
    B = turn_to(way); t = np.linspace(0, 1, int(n * abs(turns)) + 2); a = first + 2 * np.pi * turns * t; return A(at) + ((r + out * t)[:, None] * (np.cos(a)[:, None] * B[:, 0] + np.sin(a)[:, None] * B[:, 2]) + (t * rise)[:, None] * B[:, 1])


# ------------------------------------------------------------------------------------------------------------------ wood
def trunk(m, name, P, table, seed=0, rings=700, sides=150, stubs=(), bark=.35, what='wood', crack=1., top='cut', twist=.35):
    """A raw trunk. table: (part of its length, radius). stubs: (part of the length, angle, length, radius) of broken branches. bark: how much of it is still on."""
    P = along(smooth(P, .05), n=rings); T, U, W = frames(P); s = np.linspace(0, 1, rings); L = np.linalg.norm(np.diff(P, axis=0), axis=1).sum(); tb = A(table, float); R0 = np.interp(s, tb[:, 0], tb[:, 1]); a = np.arange(sides + 1) * 2 * np.pi / sides
    S, AA = np.meshgrid(s, a, indexing='ij'); H = S * L; tw = AA + twist * H / 3; o = 40. * seed; big = np.clip(R0[:, None] / .3, .25, 1.4)
    for at, ang, long, r in stubs:          # the grain flows round a branch
        d = (tw - twist * at * L / 3 - ang + np.pi) % (2 * np.pi) - np.pi; tw = tw + .55 * d * np.exp(-((d * R0[:, None]) ** 2 + (H - at * L) ** 2) / (2 * (r * 2.6) ** 2))
    q = np.stack([np.cos(tw), np.sin(tw)], -1); at3 = lambda f, h, k=0.: np.stack([q[..., 0] * f, H * h + o + k, q[..., 1] * f], -1)
    R = R0[:, None] * (1 + .055 * noise(at3(1.1, .30)) + .030 * np.sin(3 * tw + 1.3 + seed) + .020 * np.sin(5 * tw + .5 * H))          # not round, and never the same
    b = fbm(at3(1.3, .42, 21), 4) + (bark - .5) * 1.9; on = np.clip(b * 60, 0, 1); on = on * on * (3 - 2 * on)
    fine = min(1., sides / 110); wood = -.011 * big * np.abs(noise(at3(4.6, .30))) - .0075 * big * np.abs(noise(at3(9.5, .55, 3))) - .005 * fine * big * np.abs(noise(at3(17, 1.0, 5)))          # fibres
    c = np.abs(noise(at3(2.6, .16, 9))); e = np.abs(noise(at3(4.4, .24, 14))); open_ = np.clip(noise(at3(1.2, .55, 3)) * 2 + .7, 0, 1); wood -= crack * big * (.065 * np.exp(-(c / .013) ** 2) + .034 * np.exp(-(e / .016) ** 2)) * open_          # it has dried and split along the grain
    f = np.abs(noise(at3(4.2, 1.5, 5))); g_ = np.abs(noise(at3(7.5, 3.1, 11))); plate = .034 * big + .012 * big * fbm(at3(5, 1.6, 2), 4) - .030 * big * np.exp(-(f / .05) ** 2) - .014 * big * np.exp(-(g_ / .06) ** 2)          # bark, in plates with furrows between them
    R = R + wood * (1 - on) + plate * on
    for at, ang, long, r in stubs:
        d = (AA + twist * H / 3 - twist * at * L / 3 - ang + np.pi) % (2 * np.pi) - np.pi; w = np.sqrt((d * R0[:, None]) ** 2 + (H - at * L) ** 2) / r; R += r * (.52 * np.exp(-(w / 1.5) ** 2) - .10 * np.exp(-((w - 1.9) / .25) ** 2))          # a collar has grown round it
    G = R[:, :-1]; G = np.maximum(np.maximum(G, np.roll(G, 1, 1)), np.maximum(np.roll(G, -1, 1), np.r_[G[1:], G[-1:]])); G = (G + np.roll(G, 1, 1) + np.roll(G, -1, 1)) / 3; k = max(1, rings // 220); m.skin = Skin(P[::k], G[::k], U[::k], W[::k])
    V = P[:, None] + R[..., None] * (np.cos(AA)[..., None] * U[:, None] + np.sin(AA)[..., None] * W[:, None])
    g = RNG(seed + 31)
    if top == 'cut':          # hewn off with an axe: a few flat strokes
        for k in range(6):
            ang = 2 * np.pi * (k / 6 + g.uniform(-.06, .06)); out = np.cos(ang) * U[-1] + np.sin(ang) * W[-1]; n = unit(T[-1] * g.uniform(.45, .9) + out); d0 = (P[-1] + out * R0[-1] * g.uniform(.25, .55)) @ n; h = V @ n - d0; V = V - np.maximum(h, 0)[..., None] * n * .985
    v = V.reshape(-1, 3); uv = np.stack([AA / (2 * np.pi), H], -1).reshape(-1, 2); F = grid(rings, sides + 1, False); F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]])
    k = len(v); z = (rings - 1) * (sides + 1); i = np.arange(sides); v = np.vstack([v, V[0, :-1].mean(0)[None], V[-1, :-1].mean(0)[None] + T[-1:] * .004]); uv = np.vstack([uv, [[.5, 0], [.5, L]]])
    F = np.vstack([F, np.stack([i + 1, i, np.full(sides, k)], 1), np.stack([z + i, z + i + 1, np.full(sides, k + 1)], 1)]); m.add(name, v, F, what, uv)
    for at, ang, long, r in stubs:
        j = int(at * (rings - 1)); out = np.cos(ang) * U[j] + np.sin(ang) * W[j]; way = unit(out + T[j] * g.uniform(.25, .6)); a0 = P[j] + out * R0[j] * .45
        broken(m, name, a0, a0 + way * (long + R0[j] * .55), r * 1.15, r * .78, seed * 7 + j, what)
    return P, R0


def broken(m, name, a, b, r0, r1, seed, what='wood', sides=14, jag=1.6):
    """A branch that was broken off: it ends in splinters."""
    g = RNG(seed); n = 15; P = along(np.stack([a, b]), n=n); P[1:-1] += g.normal(size=(n - 2, 3)) * r0 * .05; _, U, W = frames(P); s = np.linspace(0, 1, n); ang = np.arange(sides + 1) * 2 * np.pi / sides; way = unit(A(b) - A(a))
    R = (r0 + (r1 - r0) * s)[:, None] * (1 + .10 * np.sin(3 * ang + seed)[None] + .06 * np.sin(5 * ang + 4 * s[:, None])); V = P[:, None] + R[..., None] * (np.cos(ang)[None, :, None] * U[:, None] + np.sin(ang)[None, :, None] * W[:, None])
    j = g.uniform(-.5, jag, sides); j = np.r_[j, j[:1]] * r1; V[-1] += way * j[:, None]; V[-2] += way * (j[:, None] * .45); k = V.reshape(-1, 3); c = len(k)
    inner = P[-1] + .62 * (V[-1] - P[-1]) - way * (r1 * .5 + .6 * np.abs(j)[:, None]); k = np.vstack([k, inner, P[-1:] - way * r1 * .7]); F = grid(n, sides + 1, False); z = (n - 1) * (sides + 1); i = np.arange(sides)
    F = np.vstack([F, np.stack([z + i, z + i + 1, c + i + 1, c + i], 1)]); F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]], np.stack([c + i, c + i + 1, np.full(sides, c + sides + 1)], 1)])
    m.add(name, k, F, what, np.stack([np.r_[np.tile(ang / 6.283, n), ang / 6.283, .5], np.r_[np.repeat(s, sides + 1), np.ones(sides + 2)]], 1)); return P, r0 + (r1 - r0) * s


def pole(m, name, a, b, r0, r1, seed=0, what='wood', bark=.15, rings=90, sides=40, bend=.02, top='cut', stubs=()):
    """A thin trunk: a spar, a stake, a peg."""
    a, b = A(a, float), A(b, float); g = RNG(seed + 77); mid = (a + b) / 2 + unit(np.cross(b - a, g.normal(size=3))) * np.linalg.norm(b - a) * bend; return trunk(m, name, np.stack([a, mid, b]), [(0, r0), (1, r1)], seed, rings, sides, stubs, bark, what, .5 * min(1, r0 / .15), top, .2)


# ------------------------------------------------------------------------------------------------------------------ stone, iron
def icosphere(n):
    t = (1 + 5 ** .5) / 2; V = unit(A([[-1, t, 0], [1, t, 0], [-1, -t, 0], [1, -t, 0], [0, -1, t], [0, 1, t], [0, -1, -t], [0, 1, -t], [t, 0, -1], [t, 0, 1], [-t, 0, -1], [-t, 0, 1]], float))
    F = A([[0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11], [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8], [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9], [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]])
    for _ in range(n):
        E = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); u, inv = np.unique(E, axis=0, return_inverse=True); inv = inv.reshape(3, -1) + len(V); V = np.vstack([V, unit(V[u].mean(1))]); a, b, c = F.T; x, y, z = inv; F = np.vstack([np.stack(q, 1) for q in ((a, x, z), (x, b, y), (z, y, c), (x, y, z))])
    return V, F


def boulder(m, name, at, half, seed=0, detail=4, cuts=13, what='stone'):
    """A stone broken out of a rock: flat faces, blunt edges, a grain."""
    g = RNG(seed + 400); V, F = icosphere(detail); D = V.copy()
    for n in unit(g.normal(size=(cuts, 3))):
        h = np.maximum(V @ n - g.uniform(.58, .86), 0); V = V - h[:, None] * n * .94
    V += D * (.035 * fbm(D * 2.6 + seed, 4) - .02 * np.abs(noise(D * 5 + seed)))[:, None]; q, _ = np.linalg.qr(g.normal(size=(3, 3))); V = (V @ q) * A(half) + A(at); m.add(name, V, F, what, D[:, :2]); return Ball(at, A(half) * .86)


def boxy(m, name, at, B, half, taper=1., what='steel', seed=0, round_=.12):
    """A forged bar: blunt edges, a little uneven. B: its axes as columns."""
    V, F = icosphere(4); n = np.abs(V).max(1); V = V / n[:, None]; e = round_; c = np.clip(V, -1 + e, 1 - e); d = V - c; V = c + unit(d) * e * (np.linalg.norm(d, axis=1) > 1e-9)[:, None]; V[:, [0, 2]] *= (1 + (taper - 1) * (V[:, 1:2] + 1) / 2); V *= 1 + .03 * noise(V * 3 + seed)[:, None]
    m.add(name, (V * A(half)) @ A(B).T + A(at), F, what, V[:, :2])


def welded(V, F):
    """One corner where several lie at one place, every face looking outwards. For closed things."""
    q, i = np.unique(np.round(V, 6), axis=0, return_inverse=True); F = i.reshape(-1)[A(F)]; F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]]) if F.shape[1] == 4 else F; F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]; a, b, c = (q[F[:, k]] - q.mean(0) for k in range(3)); return q, F if np.einsum('ij,ij->i', a, np.cross(b, c)).sum() > 0 else F[:, ::-1]


def bar(m, name, at, B, half, seed=0, what='steel'):
    """A cast bar as they come from the smelter: narrower at the top, with a hollow in it. B: its axes as columns, x wide, y up, z long; half: half of each."""
    l = A([-1, -.95, -.86, -.70, -.62, -.3, 0, .3, .62, .70, .86, .95, 1.]); n = len(l); X, Y = np.meshgrid(l, l, indexing='ij'); X, Y = X.ravel(), Y.ravel(); V, F = [], []; i = np.arange(n * n).reshape(n, n); q = np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 4)
    for ax in range(3):
        for sg in (-1, 1): p = np.zeros((n * n, 3)); p[:, ax] = sg; p[:, (ax + 1) % 3] = X; p[:, (ax + 2) % 3] = Y; F.append((q if sg > 0 else q[:, ::-1]) + len(V) * n * n); V.append(p)
    V = np.vstack(V); h = A(half, float); e = min(h) * .22; hollow = (V[:, 1] > .99) & (np.abs(V[:, 0]) < .66) & (np.abs(V[:, 2]) < .66 + .16); p = V * h; c = np.clip(p, -h + e, h - e); p = c + unit(p - c) * e; t = (p[:, 1] / h[1] + 1) / 2; p[hollow, 1] -= h[1] * .20
    p[:, 0] *= 1.12 - .34 * t; p[:, 2] *= 1.02 - .07 * t; p += .035 * min(h) * np.stack([noise(p * 14 + seed * 3.3 + 9 * k) for k in range(3)], 1); v, f = welded(p, np.vstack(F)); m.add(name, v @ A(B).T + A(at), f, what, v[:, [0, 2]])
    N = A([[0, 1, 0], [0, -1, 0], [1, .17 * h[0] * 2 / (2 * h[1]) * 1., 0], [-1, .17 * h[0] * 2 / (2 * h[1]), 0], [0, 0, 1], [0, 0, -1]]); return Hull(at, N @ A(B).T, [h[1], h[1], h[0] * .96, h[0] * .96, h[2], h[2]])


def sweep(m, name, P, wide, thick, side, what='steel', n=12, square=.6):
    """A forged piece along a line, so wide towards `side` and so thick square to it. square: 0 round, 1 like a plank."""
    P = A(P, float); k = len(P); T = unit(np.gradient(P, axis=0)); S = np.broadcast_to(A(side, float), P.shape); S = unit(S - T * (S * T).sum(1, keepdims=True)); N = np.cross(T, S); a = np.arange(n) * 2 * np.pi / n + np.pi / n; e = 2 / (2 + 6 * square); f = lambda x: np.sign(x) * np.abs(x) ** e
    w, h = (np.broadcast_to(A(x, float), k)[:, None, None] for x in (wide, thick)); V = P[:, None] + w * f(np.cos(a))[None, :, None] * S[:, None] + h * f(np.sin(a))[None, :, None] * N[:, None]; V = np.vstack([V.reshape(-1, 3), P[:1], P[-1:]]); z = (k - 1) * n; i = np.arange(n); j = (i + 1) % n
    F = grid(k, n, True); F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]], np.stack([j, i, np.full(n, k * n)], 1), np.stack([z + i, z + j, np.full(n, k * n + 1)], 1)]); v, f_ = welded(V, F); m.add(name, v, f_, what, v[:, :2])


def collar(m, name, skin, i, high, thick=.014, bolts=8, first=0., what='steel', lug=True):
    """A forged band round a trunk, at its i-th place: tight like a strap, with a thick rim above and below, bolts, and a clamp that closes it."""
    P, U, W = skin.P, skin.U, skin.W; j = np.nonzero(np.abs(np.linalg.norm(P - P[i], axis=1)) < high * .6)[0]; g = skin.G[j].max(0); n = len(g); a = np.arange(n) * 2 * np.pi / n; q = np.stack([np.cos(a), np.sin(a)], 1) * g[:, None]; D = np.stack([np.cos(a), np.sin(a)], 1); r = (q @ D.T).max(0)          # how far a straight edge laid on it stands off
    r = np.minimum(r, g * 1.12 + .004); T = unit(P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]); h = high / 2; prof = A([(-h, -.02), (-h, thick * 1.2), (-h * .94, thick * 1.7), (-h * .76, thick * 1.7), (-h * .68, thick), (h * .68, thick), (h * .76, thick * 1.7), (h * .94, thick * 1.7), (h, thick * 1.2), (h, -.02)]); O = np.cos(a)[:, None] * U[i] + np.sin(a)[:, None] * W[i]
    V = P[i] + prof[:, 0][:, None, None] * T + (r[None] + prof[:, 1][:, None])[..., None] * O[None]; F = grid(len(prof), n, True); v = V.reshape(-1, 3); f = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]]); k = f[len(f) // 4]; o = np.cross(v[k[1]] - v[k[0]], v[k[2]] - v[k[0]]) @ (v[k].mean(0) - P[i]); m.add(name, v, f if o > 0 else f[:, ::-1], what, np.stack([np.tile(a, len(prof)), np.repeat(prof[:, 0], n)], 1), smooth=False)
    edge = lambda an: (lambda k: (P[i] + O[k] * (r[k] + thick), O[k]))(int(round((an / (2 * np.pi) % 1) * n)) % n); s = high * .10
    for b in range(bolts): c, o = edge(first + 2 * np.pi * (b + .5) / bolts); lathe(m, name, c - o * .004, o, [(0, s * 1.5), (s * .4, s * 1.45), (s * .55, s * .95), (s * 1.0, s * .8), (s * 1.25, s * .4), (s * 1.3, .0005)], what, 12)
    if lug:
        c, o = edge(first); e = unit(np.cross(T, o)); t = max(.012, thick)
        for x in (-1, 1): sweep(m, name, np.stack([c + e * x * 1.6 * t - o * .01, c + e * x * 1.6 * t + o * high * .22, c + e * x * 1.6 * t + o * high * .42, c + e * x * 1.6 * t + o * high * .46]), high * A([.46, .46, .36, .2]), t * .8, T, what, 12, .7)
        b = c + o * high * .24; lathe(m, name, b, e, [(-t * 4.6, .0005), (-t * 4.6, s * 1.3), (-t * 2.8, s * 1.3), (-t * 2.7, s * .7), (t * 2.7, s * .7), (t * 2.8, s * 1.3), (t * 4.6, s * 1.3), (t * 4.6, .0005)], what, 6)
    return r


def ring(m, name, at, normal, R, r, what='steel', n=40, sides=10, squash=1.):
    B = turn_to(normal); a = np.linspace(0, 2 * np.pi, n + 1); P = A(at) + R * (np.cos(a)[:, None] * B[:, 0] + squash * np.sin(a)[:, None] * B[:, 2]); V, F, uv = tube(P, r, sides, False); m.add(name, V, F, what, uv)


def lathe(m, name, at, axis, prof, what='wood', n=40, smooth=True):
    """Turned: (height along the axis, radius) round it."""
    B = turn_to(axis); p = A(prof, float); a = np.linspace(0, 2 * np.pi, n + 1); V = A(at) + p[:, 0][:, None, None] * B[:, 1] + p[:, 1][:, None, None] * (np.cos(a)[None, :, None] * B[:, 0] + np.sin(a)[None, :, None] * B[:, 2])
    F = grid(len(p), n + 1, False); up = (np.diff(p[:, 0]) * (p[1:, 1] + p[:-1, 1])).sum() > 0; m.add(name, V.reshape(-1, 3), F[:, ::-1] if up else F, what, np.stack(np.broadcast_arrays(a[None] / 6.283, p[:, :1]), -1).reshape(-1, 2), smooth=smooth)


def prism(m, name, at, prof, n=6, first=0., what='steel'):
    """Like turned on a lathe, but with n flat sides, upright. prof: (height, how far its corners are out)."""
    a = first + np.arange(n) * 2 * np.pi / n; p = A(prof, float); V = A(at) + np.stack([p[:, 1][:, None] * np.cos(a), np.broadcast_to(p[:, 0][:, None], (len(p), n)), p[:, 1][:, None] * np.sin(a)], -1); F = grid(len(p), n, True); up = (np.diff(p[:, 0]) * (p[1:, 1] + p[:-1, 1])).sum() > 0; F = F[:, ::-1] if up else F
    F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]]); v = V.reshape(-1, 3); m.add(name, v[F.ravel()], np.arange(F.size).reshape(-1, 3), what, smooth=False); return a


def mirrored(m):
    """The same on the other side."""
    o = Model()
    for p in m.parts: o.parts.append(dict(p, V=p['V'] * A([-1, 1, 1], np.float32), F=p['F'][:, ::-1]))
    for q in m.lines: o.lines.append(dict(q, P=q['P'] * A([-1, 1, 1], np.float32)))
    return o


# ------------------------------------------------------------------------------------------------------------------ clay
class Clay:
    """Lumps that melt into each other, and what is cut out of them. The skin round it is found on a grid."""

    def __init__(s): s.ops = []

    def put(s, P, R, k=.04, cut=False): s.ops.append((smooth(P, .04) if len(P) > 2 else A(P, float), A(R, float), k, cut)); return s

    def value(s, X):
        d = np.full(len(X), 9.)
        for P, R, k, cut in s.ops:
            r = np.interp(np.linspace(0, 1, len(P)), np.linspace(0, 1, len(R)), R); lo, hi = P.min(0) - r.max() - .12, P.max(0) + r.max() + .12; i = np.nonzero(((X > lo) & (X < hi)).all(1))[0]
            if not len(i): continue
            o, _ = Round(P, r).off(X[i]); e = d[i]
            if cut: h = np.clip(.5 - .5 * (e + o) / k, 0, 1); d[i] = e * (1 - h) - o * h + k * h * (1 - h)
            else: h = np.clip(.5 + .5 * (e - o) / k, 0, 1); d[i] = e * (1 - h) + o * h - k * h * (1 - h)
        return d

    def skin(s, m, name, step=.014, what='flesh', bump=None):
        P = np.vstack([o[0] for o in s.ops]); r = max(o[1].max() for o in s.ops) + .1; lo, hi = P.min(0) - r, P.max(0) + r; n = np.ceil((hi - lo) / step).astype(int) + 1; ax = [lo[k] + step * np.arange(n[k]) for k in range(3)]; G = np.stack(np.meshgrid(*ax, indexing='ij'), -1).reshape(-1, 3)
        d = np.concatenate([s.value(G[i:i + 200000]) + (0 if bump is None else bump(G[i:i + 200000])) for i in range(0, len(G), 200000)]).reshape(n); V, F = nets(d); m.add(name, V * step + lo, F, what)


def nets(d):
    """The surface where d is 0: one corner in each cell it passes, squares between them."""
    n = A(d.shape); c = A([[i, j, k] for i in (0, 1) for j in (0, 1) for k in (0, 1)]); I = np.stack(np.meshgrid(*[np.arange(x - 1) for x in n], indexing='ij'), -1).reshape(-1, 3); D = np.stack([d[I[:, 0] + a, I[:, 1] + b, I[:, 2] + e] for a, b, e in c], 1); on = (D < 0).any(1) & (D >= 0).any(1); I, D = I[on], D[on]
    s, w = np.zeros((len(I), 3)), np.zeros(len(I))
    for a in range(8):
        for b in range(a + 1, 8):
            if np.abs(c[a] - c[b]).sum() != 1: continue
            x = (D[:, a] < 0) != (D[:, b] < 0); t = D[:, a] / np.where(x, D[:, a] - D[:, b], 1); s += np.where(x[:, None], c[a] + t[:, None] * (c[b] - c[a]), 0); w += x
    V = I + s / w[:, None]; ix = np.full(n - 1, -1); ix[tuple(I.T)] = np.arange(len(I)); F = []
    for ax in range(3):
        u, v = [k for k in range(3) if k != ax]; e = [slice(None)] * 3; e[ax] = slice(0, -1); f = [slice(None)] * 3; f[ax] = slice(1, None); p, q = d[tuple(e)] < 0, d[tuple(f)] < 0; J = np.argwhere(p != q); J = J[(J[:, u] > 0) & (J[:, v] > 0) & (J[:, u] < n[u] - 1) & (J[:, v] < n[v] - 1)]; way = p[tuple(J.T)]
        U, W = np.eye(3, dtype=int)[u], np.eye(3, dtype=int)[v]; Q = np.stack([ix[tuple((J - o).T)] for o in (U + W, W, 0 * U, U)], 1); way = way if ax != 1 else ~way; F.append(np.where(way[:, None], Q, Q[:, ::-1]))
    return V, np.concatenate(F)
