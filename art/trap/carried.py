# SPDX-License-Identifier: MIT
"""The net that moves, as the game gets it: the ropes of fall.py with their thickness, their knots and the bars of the accepted trap, in four levels, all in its pictures (cords.py, paint.py).
carried.py her <work>     on her: models/sized/dragon_net.glb, dragon_net_half.glb and the same of dragon_b, each with its further levels: her own skin as it is, and the net bound to it
carried.py self <work>    by itself, on the joints of bones.py: models/trap/net_moves.glb with its levels, net_rags.glb, the same once it is torn, and the clips of both net-moves-clips.glb
carried.py posts          the two posts as they whip when their net is let go: models/trap/post_a_whips.glb ..., post_a-whips-clips.glb
After it nothing but art/tools/round_looks.py and wire.py."""
import json
import struct
import sys
import numpy as np
import fall
import her
from wrap import near

A = np.asarray; HERE = fall.HERE; ROOT = HERE + '/../..'; FINE = fall.FINE
MESH, HEAD = .034, .050          # as in trap.py: half the thickness of its rope, and of the one it hung from
COLUMN = dict(net=0, rope=2)          # cords.py: where in the picture of the ropes
# sides of a rope down, across, of a hem; every how many places it bends; its knots: tied, a lump, none
LEVELS = [(4, 4, 5, (2, 3), 'tied'), (4, 3, 4, 3, 'lump'), (3, 3, 3, 6, None), (0, 0, 3, 6, None)]
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


class Shape:
    """Corners with the place of the net they belong to; its pictures the way Blender counts them, from below."""
    def __init__(s): s.all = {}

    def add(s, look, V, N, T, uv, F, at): s.all.setdefault(look, []).append((A(V, float), unit(A(N, float)), A(T, float), A(uv, float), A(F, int), A(at, int)))

    def whole(s, look):
        k, out = 0, [[] for _ in range(6)]
        for V, N, T, uv, F, at in s.all[look]: [o.append(x) for o, x in zip(out, (V, N, T, uv, F + k, at))]; k += len(V)
        return [np.concatenate(x) for x in out]

    def triangles(s): return {k: sum(len(p[4]) for p in v) for k, v in s.all.items()}


def frames(P):
    """Two ways across a line, turning with it no more than they must."""
    T = np.gradient(P, axis=0); T = unit(T); U = np.zeros_like(P); u = np.cross(T[0], [0, 1, 0] if abs(T[0, 1]) < .8 else [1, 0, 0]); u = u / np.linalg.norm(u)
    for i, t in enumerate(T): u = u - t * (u @ t); u = u / max(np.linalg.norm(u), 1e-9); U[i] = u
    return T, U, np.cross(T, U)


def tube(m, P, r, sides, v, at, what='net'):
    """r, v (how far along its picture) and at (the net's place): for each point of the line. Its ends are closed."""
    n = len(P); r = np.broadcast_to(A(r, float), n); T, U, W = frames(P); a = np.arange(sides + 1) * 2 * np.pi / sides; N = np.cos(a)[None, :, None] * U[:, None] + np.sin(a)[None, :, None] * W[:, None]; V = P[:, None] + r[:, None, None] * N; round_ = -np.sin(a)[None, :, None] * U[:, None] + np.cos(a)[None, :, None] * W[:, None]
    uv = np.stack(np.broadcast_arrays((COLUMN[what] + .012 + .976 * np.arange(sides + 1)[None] / sides) / 4, A(v, float)[:, None]), -1); i, j = [x.ravel() for x in np.meshgrid(np.arange(n - 1), np.arange(sides), indexing='ij')]; k = i * (sides + 1) + j; F = np.concatenate([np.stack([k, k + 1, k + sides + 2], 1), np.stack([k, k + sides + 2, k + sides + 1], 1)])
    # seen from outside: N, round and along
    if np.einsum('i,i', np.cross(V[0, 1] - V[0, 0], V[1, 1] - V[0, 0]), N[0, 0] + N[0, 1]) < 0: F = F[:, ::-1]
    V, N, uv, R = V.reshape(-1, 3), N.reshape(-1, 3), uv.reshape(-1, 2), round_.reshape(-1, 3); B = np.repeat(T, sides + 1, 0); at = np.repeat(at, sides + 1); caps = []
    if sides > 3:
        for e, s in ((0, -1), (n - 1, 1)):
            c = len(V); V = np.vstack([V, P[e] + T[e] * s * r[e] * .5]); N = np.vstack([N, T[e] * s]); uv = np.vstack([uv, uv[e * (sides + 1) + sides // 2]]); R = np.vstack([R, U[e]]); B = np.vstack([B, W[e]]); at = np.r_[at, at[e * (sides + 1)]]
            for q in range(sides): a_, b_ = e * (sides + 1) + q, e * (sides + 1) + q + 1; t = [a_, b_, c]; caps.append(t if np.cross(V[b_] - V[a_], V[c] - V[a_]) @ (T[e] * s) > 0 else t[::-1])
        F = np.vstack([F, caps])
    w = np.sign(np.einsum('ij,ij->i', np.cross(N, R), B)); m.add('trap_cords', V, N, np.c_[R, np.where(w == 0, 1, w)], uv, F, at)


def lumps(m, P, at, size):
    """A knot seen from farther off."""
    o = A([[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]], float); f = A([[0, 2, 4], [2, 1, 4], [1, 3, 4], [3, 0, 4], [2, 0, 5], [1, 2, 5], [3, 1, 5], [0, 3, 5]]); n = len(P)
    V = (P[:, None] + o[None] * size).reshape(-1, 3); N = np.tile(o, (n, 1)); T = np.tile(np.c_[o[:, [2, 0, 1]], np.ones(6)], (n, 1)); uv = np.tile((o[:, :2] * .09 + [.125, 0]), (n, 1)); m.add('trap_cords', V, N, T, uv, (f[None] + np.arange(n)[:, None, None] * 6).reshape(-1, 3), np.repeat(at, 6))


def wraps(c, along, over, w, thick, turns=1.5, points=6):
    """Round another rope: from one side of it over it and out on the other."""
    x = unit(along); y = over - x * (over @ x); y = unit(y); z = np.cross(x, y); q = np.linspace(np.pi, np.pi - 2 * np.pi * turns, points); return c + np.outer(np.cos(q) * w, x) + np.outer(np.sin(q) * w, z) + np.outer(np.linspace(1., -1., points) * thick * turns, y)


class Bars:
    """The celestium of the net's hems, out of the hanging net as it was accepted: one bar, and three tied together. In its own axes: along the hem, square to it, down from it; its picture as it is."""
    def __init__(s, level):
        g = her.Glb(f'{ROOT}/models/trap/net{f"_lod{level}" if level else ""}.glb'); d = np.load(sys.argv[2] + '/hang.npz')['across'][-1]; s.has = {}
        for kind, col, wide in (('one', 7, .13), ('three', 5, .27)):
            p = d[col * FINE]; t = unit(d[col * FINE + 1] - d[col * FINE - 1]); t = unit(t * [1, 0, 1]); L = A([0, -1., 0]); o = np.cross(L, t); out = []
            for m in g.j['meshes']:
                for q in m['primitives']:
                    look = g.j['materials'][q['material']]['name']; V, N, T, uv, F = [g.read(q['attributes'][k]).astype(float) for k in ('POSITION', 'NORMAL', 'TANGENT', 'TEXCOORD_0')] + [g.read(q['indices']).reshape(-1, 3).astype(int)]; X = (V - p) @ np.stack([t, o, L], 1)
                    # whole pieces only: corners at one place belong together
                    _, i = np.unique(V.round(4), axis=0, return_inverse=True); i = i.reshape(-1); lab = np.arange(i.max() + 1); f = i[F]
                    while True:
                        low = lab[f].min(1); new = lab.copy(); np.minimum.at(new, f.ravel(), np.repeat(low, 3)); new = new[new]
                        if (new == lab).all(): break
                        lab = new
                    lab = lab[i]; inside = (np.abs(X[:, 0]) < wide) & (np.abs(X[:, 1]) < (.16 if kind == 'one' else .36)) & (X[:, 2] > -.13) & (X[:, 2] < .75); bad = np.unique(lab[~inside]); keep = ~np.isin(lab, bad) & inside
                    if look == 'trap_cords' and not level:          # of its harness the upper band, the one along it and the loop will do
                        for u in np.unique(lab[keep]): z = X[lab == u, 2]; keep &= (lab != u) | (z.max() - z.min() > .3) | (z.min() > .15) & (z.max() < .45) | (z.min() < -.05)
                    if not keep.any(): continue
                    F = F[keep[F].all(1)]; k = np.unique(F); to = np.zeros(len(V), int); to[k] = np.arange(len(k)); R = np.stack([t, o, L], 1); Y = X[k].copy(); top = .17; Y[:, 2] = np.where(Y[:, 2] < top, Y[:, 2] * (fall.TAIL - .225) / top, Y[:, 2] - .395 + fall.TAIL); uv = uv[k].copy(); uv[:, 1] = 1 - uv[:, 1]; out.append((look, Y, N[k] @ R, np.c_[T[k, :3] @ R, T[k, 3]], uv, to[F]))
            s.has[kind] = out

    def put(s, m, kind, p, along, down, at, end):
        """At the net's place `at`, its end's place `end` (the same: it goes with the hem and doesn't swing)."""
        L = unit(down); t = unit(along - L * (along @ L)); R = np.stack([t, np.cross(L, t), L])
        for look, X, N, T, uv, F in s.has[kind]: m.add(look, p + X @ R, N @ R, np.c_[T[:, :3] @ R, T[:, 3]], uv, F, np.where(X[:, 2] < .05, at, end))


class Loose:
    """What a rope does that carries nothing: from knot to knot it hangs in a bow, and what is torn of it curls and frays. Each rope always has the same bows, on her and in the rags."""
    def __init__(s, net, least=.2):
        g = np.random.default_rng(12); n = fall.COLS + fall.ROWS; many = max(fall.COLS, fall.ROWS); s.net = net; s.side = np.where(g.random((n, 1)) < .5, -1, 1) * (-1) ** np.arange(many) * np.where(g.random((n, many)) < .15, -1, 1);          # from one mesh to the next it swings over to the other side, so it runs through its knots without a kink
        s.bow = .10 + .14 * g.random((n, many)); s.twist = g.uniform(-.45, .45, (n, many)); s.up = g.uniform(-.25, .4, (n, many)); s.gone = {}
        hems = (0, fall.COLS - 1, fall.COLS, fall.COLS + fall.BACK, n - 1); s.stiff = np.isin(np.arange(n), hems)
        for i in range(n):          # of the ropes themselves a few are missing, and some of those leave an end at one of its knots
            for k in range((len(net.ropes[i]) - 1) // FINE):
                if not s.stiff[i] and g.random() < least: s.gone[i, k] = [(0, 0), (0, 0), (0, 0), (3, 0), (0, 3)][g.integers(5)]
        for i, k in [q for q in s.gone if (q[0], q[1] + 1) in s.gone]: s.gone.pop((i, k), None)          # not two one after the other: what hangs in the air has to hang from something

    def missing(s, cut, lost=lambda i, k: True):
        """Which ropes aren't there at all: most of those that tear, tear at their knot, so that not every one leaves an end; and here and there one more."""
        g = np.random.default_rng(21); out = {q: e for q, e in s.gone.items() if lost(*q)}
        for i, W in enumerate(s.net.ropes[:fall.COLS + fall.ROWS]):
            for k in np.unique(np.flatnonzero(cut(W[:-1], W[1:])) // FINE).tolist():
                if g.random() < .62: out[i, k] = (0, 0)
                else: out.pop((i, k), None)
        return out

    def bent(s, P, bow, free=False):
        """P with these bows (rope, mesh; as a part of the length of a piece). free: it lies on something, so that no bow may go down into it."""
        net, P = s.net, P.astype(float); K = P[net.knots]; n = np.cross(np.gradient(K, axis=0), np.gradient(K, axis=1)); n = unit(n).reshape(-1, 3); out = P.copy(); u = np.arange(1, FINE) / FINE
        for i, W in enumerate(net.ropes[:fall.COLS + fall.ROWS]):
            for k in range((len(W) - 1) // FINE):
                a, b = W[k * FINE], W[(k + 1) * FINE]; c = P[b] - P[a]; N = unit(n[a] + n[b]); x = unit(np.cross(N, c)); sign = s.side[i, k]
                if free and abs(x[1]) > .35: sign = -np.sign(x[1])          # it hangs down
                h = bow[i, k] * np.linalg.norm(c) * (.45 if s.stiff[i] else 1); wave = np.sin(np.pi * u) + s.twist[i, k] * np.sin(2 * np.pi * u); up = abs(s.up[i, k]) if free else s.up[i, k]; line = P[a] + np.outer(u, c); at = W[k * FINE + 1:(k + 1) * FINE]
                # what it does already counts; only as much is put on top as is missing
                out[at] = P[at] + np.outer(h * wave, x * sign) * 1. + np.outer(h * np.sin(np.pi * u), N * up)
        g = np.random.default_rng(3)
        for W in net.guys: q = np.arange(len(W)); c = unit(P[W[-1]] - P[W[0]]); x = unit(np.cross([0, 1., 0] if abs(c[1]) < .8 else [1., 0, 0], c)); out[W] += np.outer(.13 * np.sin(q * fall.STEP * 2 * np.pi / 1.7 + g.uniform(0, 6)) * np.minimum(q, len(W) - 1 - q).clip(0, 4) / 4, x)
        return out


def frays(m, p, way, r, at, v, level, g, down=None):
    """The last bit of a torn rope: it bends away, comes apart, and its yarns hang on beside each other, limp and each a little its own way. down: it hangs, and that is where; else it lies, spread out flat as the net is. Returns the places by which the rope itself goes on."""
    side = g.normal(size=3); side = side * [1, .15, 1] if down is None else unit(side) * .5 + down; side = unit(side - way * (side @ way)); a = p + way * .05; w = unit(way + side * .35); b = a + w * .07
    if level: return [a, b], [r * .95, r * .5]
    x = unit(np.cross(w, side)); y = np.cross(w, x); turn = g.uniform(0, 6)
    for q in range(3):
        o = np.cos(turn + q * 2.1) * x + np.sin(turn + q * 2.1) * y; l = g.uniform(.07, .15); c = b + o * r * .42; d = c + unit(w + o * g.uniform(.05, .22) + side * .15) * l; e = d + unit(w + o * g.uniform(-.1, .4) + side * g.uniform(.4, .9)) * l; tube(m, A([c - w * .05, d, e]), [r * .5, r * .34, r * .15], 3, v + np.arange(3) * .2, [at] * 3)
    return [a, b], [r * 1.04, r * .86]


def made(net, P, level, cut=lambda a, b: False, gone=None, swings=True, whole=True, hang=None, loose=None, few=None):
    """The whole net where its places are P. cut(places, their next ones): between them a rope is torn. gone: places that aren't there. whole: it isn't torn yet, only made so that it can. hang: which way its bars hang, where that isn't the way they lie. loose: it frays; few: which of its ropes (rope, mesh) are missing."""
    m = Shape(); down, across, hem, step, knot = LEVELS[level]; two = step if isinstance(step, tuple) else (step, step); gone = np.zeros(net.n, bool) if gone is None else gone; C, R = fall.COLS, fall.ROWS; axis = lambda W, k: P[W[min(k + 1, len(W) - 1)]] - P[W[max(k - 1, 0)]]; g = np.random.default_rng(7); few = few or {}
    wave = loose and level == 0
    for i, W in enumerate(net.ropes):
        torn = cut(W[:-1], W[1:]) | gone[W[:-1]] | gone[W[1:]]
        for k in range((len(W) - 1) // FINE if i < C + R else 0):
            if (i, k) in few: a, b = few[i, k]; torn[k * FINE + a:(k + 1) * FINE - b] = True
        starts = np.r_[0, np.flatnonzero(torn) + 1]; ends = np.r_[np.flatnonzero(torn), len(W) - 1]; col, row = i < C, i - C; guy = i >= C + R; edge = not col and not guy and row in (0, R - 1); head = not col and not guy and row == fall.BACK
        r = MESH * (1.35 if i in (0, C - 1) else 1) if col else HEAD if head else MESH * 1.5 if edge else MESH * 1.15 if guy else MESH; sides = hem if edge or head or guy else down if col else across; sides -= bool(wave and swings and (not col or i % 2) and not guy and not head); what = 'rope' if head else 'net'; r *= (1, 1.05, 1.2, 1.3)[level]; step = two[0 if col or edge or head else 1]
        if not sides: continue
        for a, b in zip(starts, ends):
            if gone[W[a]] or b - a < 1 and (level or loose): continue
            if loose and i < C + R and (a + FINE - 1) // FINE * FINE > b: continue          # it hangs from no knot
            k = [q for q in range(a, b + 1) if q in (a, b) or (q % 2 == 1 or q % FINE == 0 if wave and not guy else q % step == 0) or guy and q % 2 == 0]; Q, v, at = [P[W[q]] for q in k], [q / FINE for q in k], [W[q] for q in k]
            # a torn end hangs over by half a piece; where the net is only made to tear later, nobody sees a gap
            R0, thin = r, {}
            if loose:
                for e, o in ((0, a > 0), (-1, b < len(W) - 1)):
                    if not o: continue
                    w = W[a if e == 0 else b]; way = unit(Q[e] - P[W[a + 1] if e == 0 else W[b - 1]]); X, y = frays(m, Q[e], way, r, w, v[e], level, g, None if hang is None else A([0, -1., 0])) if level < 2 and (a if e == 0 else b) % FINE else ([Q[e] + way * .06], [r * .9]); q = [v[e] + (z + 1) * .11 * (1 if e else -1) for z in range(len(X))]
                    if e == 0: Q[:0], v[:0], at[:0], k[:0] = X[::-1], q[::-1], [w] * len(X), [-1] * len(X); thin[0] = y[::-1]
                    else: Q += X; v += q; at += [w] * len(X); k += [-1] * len(X); thin[1] = y
            if a > 0 and not loose: Q.insert(0, P[W[a]] + (P[W[a - 1]] - P[W[a]] if whole else unit(P[W[a]] - P[W[min(a + 1, len(W) - 1)]]) * .11) * .55); v.insert(0, (a - .55) / FINE); at.insert(0, W[a]); k.insert(0, -1)
            if b < len(W) - 1 and not loose: Q.append(P[W[b]] + (P[W[b + 1]] - P[W[b]] if whole else unit(P[W[b]] - P[W[max(b - 1, 0)]]) * .11) * .55); v.append((b + .55) / FINE); at.append(W[b]); k.append(-1)
            if len(Q) < 2: continue
            if knot == 'tied' and not head and not guy:
                Q2, v2, at2 = [], [], []
                for q, x, y, w in zip(k, Q, v, at):
                    tie = q >= 0 and q % FINE == 0 and (not edge and not col or col and q in (0, len(W) - 1)); other = net.down[q // FINE] if not col and tie else net.across[0 if q == 0 else R - 1] if tie else None
                    if not tie: Q2.append(x); v2.append(y); at2.append(w); continue
                    o = int(np.flatnonzero(other == w)[0]); thick = MESH if not col else MESH * 1.5
                    if col: z = wraps(x, axis(W, q) * (1 if q == 0 else 1), axis(other, o), thick + r * .95, r, 1.25, 5); z = z[::-1] if q == 0 else z; z = z[:] if q else z
                    else: z = wraps(x, axis(W, q), axis(other, o), (r + thick) * .97, r, *((1.1, 4) if loose else ()))
                    n = len(z); Q2 += list(z); v2 += list(y + np.linspace(-.25, .25, n)); at2 += [w] * n
                Q, v, at = Q2, v2, at2
            r = np.full(len(Q), R0)
            if 0 in thin: r[:len(thin[0])] = thin[0]
            if 1 in thin: r[-len(thin[1]):] = thin[1]
            tube(m, A(Q), r, sides, v, A(at), what); r = R0
    K = net.knots
    if knot == 'lump': k = K[1:-1].ravel(); k = k[~gone[k] & (net.row[k] != fall.BACK)]; lumps(m, P[k], k, MESH * 2.2)
    if level == 3:          # far off it is a cloth with holes
        a, b, c, d = K[:-1, :-1], K[:-1, 1:], K[1:, 1:], K[1:, :-1]; n = lambda x, y: cut(x.ravel(), y.ravel()).reshape(x.shape); lost = gone[a] | gone[b] | gone[c] | gone[d]
        for q in range(FINE):          # any rope round a mesh that is torn opens it
            for W0, W1 in ((net.across[:-1, q:-1:FINE][:, :C - 1], net.across[:-1, q + 1::FINE][:, :C - 1]), (net.across[1:, q:-1:FINE][:, :C - 1], net.across[1:, q + 1::FINE][:, :C - 1]), (net.down[:-1, q:-1:FINE].T, net.down[:-1, q + 1::FINE].T), (net.down[1:, q:-1:FINE].T, net.down[1:, q + 1::FINE].T)): lost = lost | n(W0, W1)
        rr, cc = np.nonzero(~lost); q = np.stack([x[rr, cc] for x in (a, b, c, d)], 1); V = P[q]; uv = np.stack([np.stack([cc, rr], 1), np.stack([cc + 1, rr], 1), np.stack([cc + 1, rr + 1], 1), np.stack([cc, rr + 1], 1)], 1).astype(float); N = unit(np.cross(V[:, 2] - V[:, 0], V[:, 3] - V[:, 1])); up = N[:, 1] < 0; N = np.where(up[:, None], -N, N); i = np.arange(len(q))[:, None] * 4; F = np.concatenate([i + [0, 1, 2], i + [0, 2, 3]]); F = np.where(np.r_[up, up][:, None], F, F[:, ::-1]); T = unit(V[:, 1] - V[:, 0]); s = np.sign(np.einsum('ij,ij->i', np.cross(N, T), V[:, 3] - V[:, 0])); m.add('trap_mesh', V.reshape(-1, 3), np.repeat(N, 4, 0), np.repeat(np.c_[T, np.where(s == 0, 1, s)], 4, 0), uv.reshape(-1, 2), F, q.ravel())
    if level < 3:
        bars = Bars(level)
        for q, (k, j, w) in enumerate(net.bars):
            k, j = int(k), int(j)
            if gone[k]: continue
            if q < len(net.bars) - len(net.guys): row = net.across[0 if net.row[k] < .5 else R - 1]; o = int(np.flatnonzero(row == k)[0]); along = axis(row, o)
            else: along = np.cross(P[j] - P[k], [0, 0, 1.] if abs(P[j][2] - P[k][2]) < .2 else [1., 0, 0])
            bars.put(m, 'three' if w < .2 else 'one', P[k], along, P[j] - P[k] if hang is None else hang[q], k, j if swings else k)
    return m


class File:
    """A .glb, written or added to."""
    def __init__(s, path=None):
        if path: b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; s.j = json.loads(b[20:20 + n]); s.b = bytearray(b[28 + n:])
        else: s.j, s.b = dict(asset=dict(version='2.0', generator='art/trap/carried.py'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], materials=[], accessors=[], bufferViews=[]), bytearray()

    def put(s, a, kind, target=None, ends=False):
        t = {'f': 5126, 'H': 5123, 'B': 5121, 'I': 5125}[a.dtype.char]
        while len(s.b) % 4: s.b.append(0)
        v = dict(buffer=0, byteOffset=len(s.b), byteLength=a.nbytes); target and v.update(target=target); s.j['bufferViews'].append(v); s.b.extend(a.tobytes()); e = dict(bufferView=len(s.j['bufferViews']) - 1, componentType=t, count=len(a), type=kind)
        if ends: e.update(min=np.atleast_2d(a.reshape(len(a), -1).min(0)).ravel().tolist(), max=a.reshape(len(a), -1).max(0).tolist())
        s.j['accessors'].append(e); return len(s.j['accessors']) - 1

    def look(s, name):
        for i, x in enumerate(s.j['materials']):
            if x['name'] == name: return i
        s.j['materials'].append(dict(name=name, doubleSided=name == 'trap_mesh', pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=.8))); return len(s.j['materials']) - 1

    def part(s, look, V, N, T, uv, F, J, W):
        """uv from below, as in Blender: here from above."""
        uv = np.stack([uv[:, 0], 1 - uv[:, 1]], 1).astype(np.float32); old, by, F = near(uv, F); uv = uv[old] - by; f = lambda a: a.astype(np.float32); T = T[old]; T = np.c_[np.round(unit(T[:, :3]) * 1024) / 1024, T[:, 3]]; W = W[old]; W = np.round(W * 255); W[np.arange(len(W)), W.argmax(1)] += 255 - W.sum(1)
        at = dict(POSITION=s.put(f(V[old]), 'VEC3', 34962, True), NORMAL=s.put(f(N[old]), 'VEC3', 34962), TANGENT=s.put(f(T), 'VEC4', 34962), TEXCOORD_0=s.put(f(uv), 'VEC2', 34962), JOINTS_0=s.put(J[old].astype(np.uint8), 'VEC4', 34962), WEIGHTS_0=s.put(f(W / 255), 'VEC4', 34962)); n = len(old); return dict(attributes=at, indices=s.put(F.astype(np.uint16 if n < 65535 else np.uint32).reshape(-1), 'SCALAR', 34963), material=s.look(look))

    def write(s, path):
        while len(s.b) % 4: s.b.append(0)
        s.j['buffers'] = [dict(byteLength=len(s.b))]; j = json.dumps(s.j, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); open(path, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(s.b)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(s.b), b'BIN\0') + bytes(s.b))


def hanging(net, P, H, S):
    """Which way each bar hangs from its knot: as far down as it can without going into her."""
    a = S[H.F[:, 1]] - S[H.F[:, 0]]; b = S[H.F[:, 2]] - S[H.F[:, 0]]; n = np.zeros_like(S); [np.add.at(n, H.F[:, k], np.cross(a, b)) for k in range(3)]; n = unit(n); g = np.random.default_rng(1).normal(size=(500, 3)); ways = unit(np.r_[[[0, -1., 0]], g * [1, .8, 1] - [0, .5, 0]]); out = []
    for q, (k, j, w) in enumerate(net.bars):
        p = P[int(k)]; own = unit(P[int(j)] - p)
        if q in net.pins and p[1] < 1.2: out.append(own); continue
        near_ = np.linalg.norm(S - p, axis=1) < 1.1
        if not near_.any(): out.append(ways[0]); continue
        V, N = S[near_], n[near_]; at = p + ways[:, None] * A([.12, .24, .38, .52])[None, :, None]; d = np.linalg.norm(at[:, :, None] - V[None, None], axis=3); i = d.argmin(2); e = d.min(2); o = V[np.linalg.norm(V - p, axis=1).argmin()]; s0 = 1. if (p - o) @ N[np.linalg.norm(V - p, axis=1).argmin()] >= 0 else -1.
        free = np.einsum('abi,abi->ab', at - V[i], N[i]) * s0; free = np.where(e < .30, free, .3); worst = np.minimum(free - [.02, .05, .07, .07], 0).sum(1); out.append(ways[(ways[:, 1] - worst * 30 + .15 * np.maximum(at[:, :, 1].min(1) < .08, 0)).argmin()])
    return A(out)


def load(work): d = np.load(work + '/hang.npz'); return fall.Net(d['down'], d['across'])


def slack(work, net, P, cut):
    """The half torn net on her: a rope hangs in a bow as deep as it is too long for the way between its knots, all the time in which she wears it. And which are missing: only beside the tear."""
    l = Loose(net); X = np.load(work + '/half.npz')['X']; bow = np.zeros(l.bow.shape)
    for i, W in enumerate(net.ropes[:fall.COLS + fall.ROWS]): a, b = W[:-1:FINE], W[FINE::FINE]; long = fall.ALONG if i < fall.COLS else fall.ACROSS; c = np.quantile(np.linalg.norm(X[:, b] - X[:, a], axis=2), .8, axis=0) / long; bow[i, :len(a)] = np.sqrt(.375 * np.maximum(.985 - c, 0) / np.maximum(c, .3)).clip(0, .30)
    beside = lambda i, k: fall.strip(net.row[W[k * FINE]]) - net.col[W[k * FINE]] < 5 if (W := net.ropes[i]) is not None else False
    return l.bent(P, bow, free=True), l.missing(cut, beside)


def on_her(work):
    net = load(work); far = lambda n: f'_lod{n}' if n else ''
    H = her.Her(fall.MODELS + 'dragon_lod2.glb'); M = H.bones(her.Clips(H, [fall.CLIPS]).at(*fall.DRAPED))
    for half in ('', '_half'):
        on = np.load(work + ('/half-on.npz' if half else '/worn-on.npz')); J, W, V0 = on['J'].astype(int), on['W'].astype(float), on['V'].astype(float); P = H.skin(M, V0, J, W); m = np.einsum('nk,nkij->nij', W, M[J]); print('least squeezed', half, np.linalg.det(m[:, :3, :3]).min().round(3)); torn = {(int(net.ropes[i][k]), int(net.ropes[i][k + 1])) for i, k in on['torn']}; cut = lambda a, b: A([(x, y) in torn for x, y in zip(a.tolist(), b.tolist())]); gone = on['strip']; down = hanging(net, P, H, H.skin(M)); more = {}
        if half: P, few = slack(work, net, P, cut); more = dict(loose=True, few=few)
        for level in range(4):
            s = made(net, P, level, cut, gone, swings=False, whole=False, hang=down, **more); said = s.triangles()
            for coat in ('dragon', 'dragon_b'):
                f = File(f'{fall.MODELS}{coat}{far(level)}.glb'); names = [f.j['nodes'][i]['name'] for i in f.j['skins'][0]['joints']]; to = A([names.index(n) for n in H.names]); mesh = next(n for n in f.j['nodes'] if 'mesh' in n and 'skin' in n)['mesh']
                for look in s.all:
                    V, N, T, uv, F, at = s.whole(look); q = m[at]; V = np.linalg.solve(q[:, :3, :3], (V - q[:, :3, 3])[..., None])[..., 0]; Q = lambda x: unit(np.linalg.solve(q[:, :3, :3], x[..., None])[..., 0]); N = unit(np.einsum('nji,nj->ni', q[:, :3, :3], N)); f.j['meshes'][mesh]['primitives'].append(f.part(look, V, N, np.c_[Q(T[:, :3]), T[:, 3]], uv, F, to[J[at]], W[at]))
                f.j['asset']['generator'] = 'art/trap/carried.py'; f.write(f'{fall.MODELS}{coat}_net{half}{far(level)}.glb')
            print('on her', half or 'whole', level, said, sum(said.values()), flush=True)


def matrix_turns(R):
    """Turns as four numbers, each near the one before it."""
    t = R[..., 0, 0] + R[..., 1, 1] + R[..., 2, 2]; q = np.stack([np.stack([R[..., 2, 1] - R[..., 1, 2], R[..., 0, 2] - R[..., 2, 0], R[..., 1, 0] - R[..., 0, 1], 1 + t], -1), np.stack([1 + R[..., 0, 0] - R[..., 1, 1] - R[..., 2, 2], R[..., 0, 1] + R[..., 1, 0], R[..., 0, 2] + R[..., 2, 0], R[..., 2, 1] - R[..., 1, 2]], -1), np.stack([R[..., 0, 1] + R[..., 1, 0], 1 - R[..., 0, 0] + R[..., 1, 1] - R[..., 2, 2], R[..., 1, 2] + R[..., 2, 1], R[..., 0, 2] - R[..., 2, 0]], -1), np.stack([R[..., 0, 2] + R[..., 2, 0], R[..., 1, 2] + R[..., 2, 1], 1 - R[..., 0, 0] - R[..., 1, 1] + R[..., 2, 2], R[..., 1, 0] - R[..., 0, 1]], -1)], -2)
    n = np.linalg.norm(q, axis=-1); q = np.take_along_axis(q, n.argmax(-1)[..., None, None], -2)[..., 0, :]; q /= np.linalg.norm(q, axis=-1, keepdims=True)
    for i in range(1, len(q)): q[i] *= np.where((q[i] * q[i - 1]).sum(-1) < 0, -1, 1)[..., None]
    return q


class Rig(File):
    """A model with joints that all hang on a root, or one on the other; and its clips in a file of their own."""
    def rig(s, names, at, up):
        """up: whose child each of them is, -1: the root's."""
        s.names, s.at, s.up = names, A(at, float), up; s.first = len(s.j['nodes']); s.j['nodes'].append(dict(name='root', children=[]))
        for n, p, u in zip(names, s.at, up): i = len(s.j['nodes']); s.j['nodes'].append(dict(name=n, translation=(p - (s.at[u] if u >= 0 else 0)).tolist())); s.j['nodes'][s.first if u < 0 else s.first + 1 + u].setdefault('children', []).append(i)
        back = np.tile(np.eye(4, dtype=np.float32), (len(names) + 1, 1, 1)); back[1:, 3, :3] = -s.at; s.j['skins'] = [dict(joints=list(range(s.first, s.first + len(names) + 1)), skeleton=s.first, inverseBindMatrices=s.put(back.reshape(-1, 16), 'MAT4'))]; s.j['scenes'][0]['nodes'].append(s.first)

    def body(s, name, shape, J, W):
        """J: 0 is the root."""
        parts = []
        for look in shape.all: V, N, T, uv, F, at = shape.whole(look); parts.append(s.part(look, V, N, T, uv, F, J[at], W[at]))
        s.j['meshes'].append(dict(name=name, primitives=parts)); s.j['nodes'].append(dict(name=name, mesh=len(s.j['meshes']) - 1, skin=0)); s.j['scenes'][0]['nodes'].append(len(s.j['nodes']) - 1)

    def clip(s, name, T, Q, P):
        """Turns and places of all joints (pictures, joints, 4 and 3), as their parents see them."""
        T = s.put(A(T, np.float32), 'SCALAR', ends=True); c, a = [], []
        for i in range(Q.shape[1]):
            for what, x, kind, fine in (('rotation', Q[:, i], 'VEC4', 2 ** 14), ('translation', P[:, i], 'VEC3', 2 ** 12)): a.append(dict(input=T, output=s.put((np.round(x * fine) / fine).astype(np.float32), kind), interpolation='LINEAR')); c.append(dict(sampler=len(a) - 1, target=dict(node=s.first + 1 + i, path=what)))
        s.j.setdefault('animations', []).append(dict(name=name, channels=c, samplers=a))


DEEP = -40.; TAKEN, SHOWS = 3.0, 1.8          # so deep in the ground is what isn't there; the second at which the net on her has long taken over from the falling one, and the second of tear_loose from which on the rags are there


def itself(work):
    """The net as a body of its own: its shape spread out flat, cut where it will tear, each clip on the joints of bones.py."""
    net, d = load(work), dict(np.load(work + '/joints.npz')); cell = d['cell']; J, W, mid = d['J'] + 1, d['W'], d['mid']; n = len(mid); far = lambda k: f'_lod{k}' if k else ''; names = [f'n{i:03}' for i in range(n)]; cut = lambda a, b: cell[a] != cell[b]; part = cell[d['at']]
    for level in range(4): g = Rig(); g.rig(names, mid, [-1] * n); m = made(net, d['flat'], level, cut); g.body('net', m, J, W); g.write(f'{ROOT}/models/trap/net_moves{far(level)}.glb'); print('by itself', level, m.triangles(), sum(m.triangles().values()))
    l = Loose(net); bent = l.bent(d['flat'], l.bow)
    for level in range(4): g = Rig(); g.rig(names, mid, [-1] * n); m = made(net, bent if level < 3 else d['flat'], level, cut, whole=False, loose=True, few=l.missing(cut)); g.body('net', m, J, W); g.write(f'{ROOT}/models/trap/net_rags{far(level)}.glb'); print('torn', level, m.triangles(), sum(m.triangles().values()))
    g = Rig(); g.rig(names, mid, [-1] * n); kinds = ['falls', 'alone', 'gives', 'bursts', 'beaten', 'beaten-half']; Q, c = matrix_turns(d['R'].astype(float)), d['c'].astype(float); away = mid * [1, 0, 1] + [0, DEEP, 0]; one = np.tile([0, 0, 0, 1.], (n, 1)); g.clip('waits', [0, 1], np.stack([one, one]), np.stack([away, away]))
    for i, k in enumerate(kinds):
        u = np.flatnonzero((d['clip'] == i) & (d['t'] >= -1e-6)); t, q, p = d['t'][u], Q[u].copy(), c[u].copy(); gone = np.zeros((len(u), n), bool)
        if k == 'falls': gone[t >= TAKEN] = True; keep = t < TAKEN + .1; t, q, p, gone = t[keep], q[keep], p[keep], gone[keep]
        if k == 'gives': gone[:, part != 7] = True
        if k == 'bursts': gone[t < SHOWS] = part != 7
        q[gone], p[gone] = [0, 0, 0, 1.], np.broadcast_to(away, p.shape)[gone]; g.clip(k.replace('-', '_'), t - t[0], q, p); said = f'{k} {t[-1] - t[0]:.2f} s'
        if k == 'falls': g.clip('hangs', [0, 1], np.stack([q[0]] * 2), np.stack([p[0]] * 2))
        else: g.clip('lies_' + k.replace('-', '_'), [0, 1], np.stack([q[-1]] * 2), np.stack([p[-1]] * 2))
        print(said, 'reaches', p[~gone].min(0).round(1), p[~gone].max(0).round(1))
    g.write(f'{ROOT}/models/trap/net-moves-clips.glb'); print('clips', len(g.b) // 1024, 'kB')


# ------------------------------------------------------------------------------------------------------------ the posts
HIGH, WHIPS = (2.6, 5.4, 8.2), 4.          # where a post bends; seconds until it stands as it stood
smooth = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))


def post(side):
    """One post that is let go: it whips to the front, swings back beyond where it stood and trembles; its wheel runs as the head rope tears out of it, its blades snap forward. In the end it stands as before, so that the thing with its hard sides can take its place again."""
    name = 'post_a' if side > 0 else 'post_b'; axle = A([side * (5.63 - 6.375), 8.97, 0]); at = A([[0, h, 0] for h in HIGH] + [axle, axle - [0, .885, 0]]); names = ['low', 'middle', 'high', 'wheel', 'blades']; up = [-1, 0, 1, 2, 2]
    for level in range(4):
        far = f'_lod{level}' if level else ''; g = her.Glb(f'{ROOT}/models/trap/{name}{far}.glb'); m = Rig(); m.rig(names, at, up); parts = []
        for x in g.j['meshes']:
            for q in x['primitives']:
                V, N, T, uv = [g.read(q['attributes'][k]).astype(float) for k in ('POSITION', 'NORMAL', 'TANGENT', 'TEXCOORD_0')]; F = g.read(q['indices']).reshape(-1, 3).astype(int); look = g.j['materials'][q['material']]['name']; h = V[:, 1]; stops = A([.9] + [(a + b) / 2 for a, b in zip(HIGH[:-1], HIGH[1:])] + [HIGH[-1]]); J = np.zeros((len(V), 4), int); K = np.zeros((len(V), 4)); f = np.interp(h, [.9, 2.6, 4.0, 5.4, 6.8, 8.2], [0, .5, 1, 1.5, 2, 3]); a = np.floor(f).astype(int).clip(0, 2); J[:, 0], J[:, 1] = a, a + 1; K[:, 1] = f - a; K[:, 0] = 1 - K[:, 1]
                X = V - axle; r = np.hypot(X[:, 0], X[:, 1]); wheel = (r < .67) & (np.abs(X[:, 2]) < .09) & (r > .11); blade = (r > .70) & (r < 1.4) & (h > 7.7) & (np.abs(X[:, 2]) > .09) & (np.abs(X[:, 2]) < .27) & ~((np.abs(X[:, 0]) < .20) & (X[:, 1] < 0))
                for k, j in ((wheel, 4), (blade, 5)):
                    if look == 'trap_post': k = k & True; J[k] = [j, 0, 0, 0]; K[k] = [1, 0, 0, 0]
                parts.append(m.part(look, V, N, T, np.stack([uv[:, 0], 1 - uv[:, 1]], 1), F, J, K))
        m.j['meshes'].append(dict(name=name, primitives=parts)); m.j['nodes'].append(dict(name=name, mesh=0, skin=0)); m.j['scenes'][0]['nodes'].append(len(m.j['nodes']) - 1); m.write(f'{ROOT}/models/trap/{name}_whips{far}.glb')
    m = Rig(); m.rig(names, at, up); t = np.arange(0, WHIPS + .001, 1 / 30); calm = 1 - smooth((t - 2.6) / 1.4); f = (1.15 * np.exp(-t * 2.3) * np.sin(t * 15.5) + .10 * np.exp(-t) * np.sin(t * 47)) * calm; inw = side * (.30 * np.exp(-t * 2) * np.sin(t * 13 + .4) - .12 * (1 - np.exp(-t * 6))) * (1 - np.exp(-t * 25)) * calm; wheel = side * 8 * np.pi * (1 - (1 - t / WHIPS) ** 3.2); blades = np.radians(34) * (1 - np.exp(-t * 14) * np.cos(t * 40)) * (1 - smooth((t - 1.4) / 2.2)); Q, P = np.zeros((len(t), 5, 4)), np.zeros((len(t), 5, 3)); Q[..., 3] = 1
    for i in range(3): share = (.22, .33, .45)[i] / 5.; Q[:, i] = np.stack([np.sin(f * share / 1.6), 0 * t, np.sin(inw * share / 1.6), np.ones(len(t))], 1)          # so much of the bend in each: the tip goes farthest
    Q[:, 3], Q[:, 4] = np.stack([0 * t, 0 * t, np.sin(wheel / 2), np.cos(wheel / 2)], 1), np.stack([np.sin(blades / 2), 0 * t, 0 * t, np.cos(blades / 2)], 1); Q = unit(Q); P[:] = [at[i] - (at[u] if u >= 0 else 0) for i, u in enumerate(up)]; rest = np.zeros((2, 5, 4)); rest[..., 3] = 1; m.clip('waits', [0, 1], rest, P[:2]); m.clip('whips', t, Q, P); m.write(f'{ROOT}/models/trap/{name}-whips-clips.glb'); print(name, 'whips')


def solid():
    """What the thing with a post's hard sides is drawn with once the post itself moves: a splinter inside its foot, that nobody sees."""
    g = Rig(); e = A([[x, y, z] for x in (-.03, .03) for y in (.27, .33) for z in (-.03, .03)]); F = A([[0, 1, 3], [0, 3, 2], [4, 6, 7], [4, 7, 5], [0, 4, 5], [0, 5, 1], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]]); n = unit(e - e.mean(0)); q = g.part('trap_post', e, n, np.c_[unit(np.cross(n, [0, 1, .01])), np.ones(8)], np.full((8, 2), .5) + e[:, :2], F, np.zeros((8, 4), int), np.tile([1., 0, 0, 0], (8, 1)))
    for k in ('JOINTS_0', 'WEIGHTS_0'): del q['attributes'][k]
    g.j['meshes'].append(dict(name='post_solid', primitives=[q])); g.j['nodes'].append(dict(name='post_solid', mesh=0)); g.j['scenes'][0]['nodes'].append(0); g.write(f'{ROOT}/models/trap/post_solid.glb')


if __name__ == '__main__': {'her': on_her, 'self': itself, 'posts': lambda *a: [post(k) for k in (1, -1)] + [solid()]}[sys.argv[1]](*sys.argv[2:])
