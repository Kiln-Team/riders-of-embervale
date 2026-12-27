# SPDX-License-Identifier: MIT
"""The net in motion, worked out: ropes that keep their length against our dragon's moving body.
fall.py lie <work>            it is dropped flat over her as she stands, its bars dig in, it comes to rest and gets her joints: lying.npz
fall.py learn <work> [half]   worked out rope by rope through everything she does under it, and the joints that carry it best: worn-on.npz, or half-on.npz with the bars of her left side torn out
fall.py check <work> [half]   how deep it runs into her in each clip, and how far its ropes stretch
fall.py clip <work> <kind>    the net by itself (KINDS): the hit, the flight and the fall; the breakout; clip-<kind>.npz
fall.py film <work>           all of it one after the other: film.npz, for film.py"""
import ctypes
import os
import sys
import numpy as np
from concurrent.futures import ThreadPoolExecutor
import her

A = np.asarray; HERE = os.path.dirname(os.path.abspath(__file__)); MODELS = HERE + '/../../models/sized/'; CLIPS = os.environ.get('CLIPS', HERE + '/../../../../out/dragon/fight2/net/for-trap/3/clips.glb'); HER = 9.9          # so far before the posts she stands
COLS, ROWS, BACK, FINE = 24, 23, 13, 6; ACROSS, ALONG = .75, .63          # as in trap.py, but a third of its ropes hang in folds: 24 run down it once it flies open. And the size of a mesh then
FPS, ROPE, HEM = 60, .05, .075; FRONT, LEFT, RIGHT = [float(x) for x in os.environ.get('AT', '12.65 2.2 4.2').split()]          # where the front hem comes down, and how much further back its corners do: her right arm (x below 0) stays free, she claws with it
# What holds her down: a rope with a bar at its end off each side of the net. Row, side (1 is her left), how long, where its bar digs in (x, z); and two bars of the rear hem: column, x, z
GUYS = [(18, 1, 1.9, 7.5, 9.0), (13, 1, 2.5, 7.8, 6.4), (8, 1, 2.6, 7.9, 4.0), (3, 1, 2.3, 7.9, 1.9), (17, -1, 2.0, -7.6, 7.4), (12, -1, 2.5, -7.8, 5.4), (8, -1, 2.6, -7.9, 3.6), (3, -1, 2.3, -7.9, 1.8)]; REAR = [(4, -4.9, 1.0), (19, 4.9, 1.0)]; UP, TAIL, STEP = .32, .30, .15          # a rope's end above the ground, from it to the middle of its bar, and a guy's pieces
f32 = lambda a: np.ascontiguousarray(a, np.float32); i32 = lambda a: np.ascontiguousarray(a, np.int32); ptr = lambda a: a.ctypes.data_as(ctypes.c_void_p)
step01 = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))


class Box(ctypes.Structure): _fields_ = [(k, ctypes.c_int) for k in ('nx', 'ny', 'nz')] + [(k, ctypes.c_float) for k in ('x0', 'y0', 'z0', 's')]


def strip(row):
    """When a rope gives, the outer part of her left side comes off with its four bars: everything beyond this column."""
    return 16.6 + .36 * np.clip(14 - row, 0, 99) + .35 * np.sin(row * 2.3)


SNAPPED = [(16, 9 * FINE + 2), (14, 18 * FINE + 3), (COLS + 5, 18 * FINE + 1)]          # single ropes that snap with it, and hang from their knots: (rope, place); first the columns' ropes, then the rows'


class Net:
    """Places along every rope. down[column, place], across[row, place]: which of them; a, b, long: the pieces between."""
    def __init__(s, D, X):
        at = np.linspace(0, len(D) - 1, COLS); D = np.stack([D[int(np.floor(q))] * (1 - q % 1) + D[int(np.ceil(q))] * (q % 1) for q in at]); at = np.linspace(0, X.shape[1] - 1, (COLS - 1) * FINE + 1); X = np.stack([[np.interp(at, np.arange(X.shape[1]), x[:, k]) for k in range(3)] for x in X]).transpose(0, 2, 1)
        n = COLS * ROWS; knots = np.arange(n).reshape(ROWS, COLS); s.down, s.across = np.zeros((COLS, (ROWS - 1) * FINE + 1), int), np.zeros((ROWS, (COLS - 1) * FINE + 1), int); s.knots = knots
        for i in range(COLS):
            for v in range(ROWS):
                s.down[i, v * FINE] = knots[v, i]
                if v < ROWS - 1: s.down[i, v * FINE + 1:(v + 1) * FINE] = np.arange(n, n + FINE - 1); n += FINE - 1
        for v in range(ROWS):
            for i in range(COLS):
                s.across[v, i * FINE] = knots[v, i]
                if i < COLS - 1: s.across[v, i * FINE + 1:(i + 1) * FINE] = np.arange(n, n + FINE - 1); n += FINE - 1
        s.n0 = n; bars = [(ROWS - 1, i, .12 if i % 6 in (0, 5) else .22) for i in (0, 2, 5, 7, 9, 11, 12, 14, 16, 18, 21, 23)] + [(0, i, .22) for i in (1, 4, 7, 10, 13, 16, 19, 22)]; s.guys = []
        for g in GUYS: k = round(g[2] / STEP); s.guys.append(np.r_[s.down[-1 if g[1] > 0 else 0, g[0] * FINE], np.arange(n, n + k)]); n += k
        ends = [(knots[v, i], w) for v, i, w in bars] + [(g[-1], .22) for g in s.guys]; s.bars = A([(k, n + q, w) for q, (k, w) in enumerate(ends)]); s.ends = s.bars[:, 0].astype(int); s.tails = s.bars[:, 1].astype(int); n += len(ends)
        s.pins = A([len(bars) + q for q in range(len(GUYS))] + [q for q, (v, i, w) in enumerate(bars) for c, x, z in REAR if v == 0 and i == c]); s.pin = A([[g[3], UP, g[4]] for g in GUYS] + [[x, UP, z] for c, x, z in REAR]); s.left = s.pin[:, 0] > 6          # which bars dig in, and where the rope is tied to each
        s.n = n; s.hangs = np.zeros((n, 3)); s.hangs[s.across] = X; s.hangs[s.down] = D; s.row, s.col = np.zeros(n), np.zeros(n)
        for i in range(COLS): s.row[s.down[i]] = np.arange(s.down.shape[1]) / FINE; s.col[s.down[i]] = i
        for v in range(ROWS): s.row[s.across[v]] = v; s.col[s.across[v]] = np.arange(s.across.shape[1]) / FINE
        for g, (v, side, l, x, z) in zip(s.guys, GUYS):          # it hangs beside its post, and what is too long lies on the ground
            for q in range(1, len(g)): p = s.hangs[g[q - 1]]; y = max(p[1] - STEP, .08); s.hangs[g[q]] = [p[0], y, p[2] + np.sqrt(max(STEP ** 2 - (p[1] - y) ** 2, 0))]; s.row[g[q]], s.col[g[q]] = v, s.col[g[0]] + side * q * STEP / ACROSS
        for k, j in zip(s.ends, s.tails): p = s.hangs[k]; y = max(p[1] - TAIL, .07); s.hangs[j] = [p[0], y, p[2] + np.sqrt(max(TAIL ** 2 - (p[1] - y) ** 2, 0))]; s.row[j], s.col[j] = s.row[k], s.col[k]
        s.strip = s.col > strip(s.row)
        along, wide = ALONG / FINE, ACROSS / FINE; a, b, L, soft, rope = [], [], [], [], []
        def piece(W, i, by, l, k): j = np.arange(0, len(W) - by, FINE if k == 0 else 1); a.append(W[j]); b.append(W[j + by]); L.append(np.full(len(j), by * l)); soft.append(np.full(len(j), k)); rope.append(np.stack([np.full(len(j), i), j, j + by], 1))
        s.ropes = list(s.down) + list(s.across) + s.guys
        for i, W in enumerate(s.ropes):
            l = along if i < COLS else wide if i < COLS + ROWS else STEP; piece(W, i, 1, l, .25); piece(W, i, 2, l, .015)          # it is as thick as an arm: it doesn't fold like thread
            if i < COLS + ROWS: piece(W, i, FINE, l, 0.)          # from knot to knot, so that a pull runs through it at once
        a.append(s.ends); b.append(s.tails); L.append(np.full(len(s.ends), TAIL)); soft.append(np.ones(len(s.ends))); rope.append(np.full((len(s.ends), 3), -1)); s.w = np.ones(n, np.float32); s.r = np.full(n, ROPE, np.float32); s.rope = np.concatenate(rope)
        s.a, s.b, s.long, s.soft = i32(np.concatenate(a)), i32(np.concatenate(b)), f32(np.concatenate(L)), f32(np.concatenate(soft))
        for v, w in ((BACK, .6), (0, .5), (ROWS - 1, .5)): s.w[s.across[v]] = w; s.r[s.across[v]] = HEM
        for k, j, w in s.bars: s.w[[int(k), int(j)]] = w; s.r[int(k)] = .08; s.r[int(j)] = .07
        s.w0, s.r0, s.long0 = s.w.copy(), s.r.copy(), s.long.copy(); s.torn = []; s.rent = [(i, int(k)) for i, W in enumerate(s.ropes) for k in np.flatnonzero(s.strip[W[1:]] != s.strip[W[:-1]])] + SNAPPED

    def dig(s, which, gone=None):
        """These of its pins are in the ground and stay there. G: where, for each place; pull: how hard. gone: where the strip lies that came off."""
        G, pull = np.zeros((s.n, 3)), np.zeros(s.n); s.w, s.r = s.w0.copy(), s.r0.copy(); k, j, p = s.ends[s.pins[which]], s.tails[s.pins[which]], s.pin[which]; lean = np.stack([-.34 * np.sign(p[:, 0]), np.full(len(p), -.94), np.zeros(len(p))], 1); G[k], G[j] = p, p + lean * TAIL; pull[k] = pull[j] = 1; s.w[k] = s.w[j] = 0; s.r[j] = -9
        if gone is not None: k = s.strip; G[k], pull[k], s.w[k], s.r[k] = gone[k], 1, 0, -9          # the strip lies beside her
        return G, pull

    def shape(s): return dict(down=s.down, across=s.across, guys=np.concatenate(s.guys), guy=A([len(x) for x in s.guys]), bars=s.bars, three=A([w < .2 for w in s.bars[:, 2]]))

    def tear(s, at):
        """Rope i breaks between its places k and k+1."""
        s.torn = list(at); s.long = s.long0.copy()
        for i, k in at: s.long[(s.rope[:, 0] == i) & (s.rope[:, 1] <= k) & (s.rope[:, 2] > k)] = 0


class World:
    """Her, and what the net lies against: everything under the highest place of her skin."""
    def __init__(s, work):
        s.lib = ctypes.CDLL(work + '/fall.so'); s.her = her.Her(MODELS + 'dragon_lod2.glb', HER); s.clips = her.Clips(s.her, [MODELS + 'dragon-ground-clips.glb'] + [MODELS + 'dragon-fight-clips.glb', CLIPS]); arm = A([n.startswith('wing_') and not n.startswith(('wing_root', 'wing_arm')) for n in s.her.names]); k = (s.her.W * arm[s.her.J]).sum(1) > .5; s.bare = i32(s.her.F[~k[s.her.F].any(1)])          # her without her wings: what is torn off falls past them

    def ground(s, V, wings=True, wide=9., high=8., cell=.1):
        b = Box(int(2 * wide / cell), int(high / cell), int(24 / cell), -wide, 0, -4, cell); h, D = np.zeros((b.nx, b.nz), np.float32), np.zeros((b.nx, b.ny, b.nz), np.float32); V = f32(V); F = s.her.F if wings else s.bare
        s.lib.roof(ptr(V), ptr(F), len(F), ptr(h), b.nx, b.nz, *[ctypes.c_float(x) for x in (b.x0, b.z0, cell)]); s.lib.far(ptr(h), ptr(D), b.nx, b.ny, b.nz, ctypes.c_float(cell)); return b, D

    def step(s, net, P, V, fields, skin, G=None, pull=None, push=None, sub=16, turns=2, rub=14., air=.012, long=None):
        """One sixtieth of a second. fields, skin: before and after it. P and V change in place."""
        n = net.n; b, D0 = fields[0]; D1 = fields[1][1]; z = np.zeros((n, 3), np.float32); U, how = np.zeros((n, 3), np.float32), np.zeros(n, np.float32); k = slice(None, None, 3); S0, S1 = f32(skin[0][k]), f32(skin[1][k]); dS = f32((S1 - S0) * FPS)
        skin[0] is skin[1] or s.lib.nearest(ptr(P), n, ptr(S0), ptr(dS), len(S0), ptr(U), ptr(how)); G0, G1 = (f32(G[0]), f32(G[1])) if G is not None else (z, z); pull = f32(np.zeros(n) if pull is None else np.broadcast_to(pull, n)); push = z if push is None else f32(push); long = net.long if long is None else f32(long); touch = np.zeros(n, np.uint8); c = ctypes.c_float
        s.lib.step(n, ptr(P), ptr(V), ptr(net.w), ptr(net.r), len(net.a), ptr(net.a), ptr(net.b), ptr(long), ptr(net.soft), ptr(D0), ptr(D1), ctypes.byref(b), ptr(U), ptr(G0), ptr(G1), ptr(pull), ptr(push), c(1 / FPS), sub, turns, c(rub), c(air), ptr(touch)); return touch


def weights(P, V, J, W, joints, near=.55, keep=4):
    """Whose skin lies under a rope, moves it. Taken from a wide patch, so that the net bends softly where her joints bend sharply."""
    out = np.zeros((len(P), joints)); full = np.zeros((len(V), joints)); np.add.at(full, (np.arange(len(V))[:, None], J), W)
    for k in range(0, len(P), 256):
        d = np.linalg.norm(P[k:k + 256, None] - V[None], axis=2); m = d.min(1, keepdims=True); g = np.exp(-((d - m) / near) ** 2 * 2) * (d < m + near * 2); out[k:k + 256] = (g / g.sum(1, keepdims=True)) @ full
    return out


def best(M, keep=4):
    J = np.argsort(-M, 1)[:, :keep]; W = np.take_along_axis(M, J, 1); return J, W / W.sum(1, keepdims=True)


def even(M, net, times=30, fixed=None):
    """What a rope's next places do, it does nearly too. fixed: what the bars in the ground do, stays."""
    n = net.n; k = (net.soft > .1) & (net.long > 0); a, b = net.a[k], net.b[k]; c = np.bincount(a, minlength=n) + np.bincount(b, minlength=n)
    for _ in range(times):
        S = np.zeros_like(M); np.add.at(S, a, M[b]); np.add.at(S, b, M[a]); M = M * .4 + S / np.maximum(c, 1)[:, None] * .6; fixed is None or M.__setitem__(fixed[0], fixed[1])
    return M


cornered = lambda side: np.where(side < 0, RIGHT * np.abs(side) ** 1.4, LEFT * np.abs(side) ** 2); DRAPED = ('net_stand', 0.)


def bound(w, net, P, S, M, on=None):
    """The joints of each place, and where it is on her model as it was bound. The bars in the ground go with her root, which stands still."""
    W = even(weights(P, S, w.her.J, w.her.W, len(w.her.joints)), net); J, W = best(W); return J, W, back(P, M, J, W)


def back(P, M, J, W):
    m = np.einsum('nk,nkij->nij', W, M[J]); return np.linalg.solve(m[:, :3, :3], (P - m[:, :3, 3])[..., None])[..., 0]


def rooted(w, net, G, pull, J, W, V):
    k = pull > 0; J, W, V = J.copy(), W.copy(), V.copy(); o = w.her.names.index('root'); J[k], W[k] = o, 0; W[k, 0] = 1; V[k] = back(G[k], np.repeat(w.her.bones(w.clips.at(*DRAPED))[None, o], len(w.her.joints), 0), J[k], W[k]); return J, W, V


def said(net, P, V, touch):
    k = (net.soft > .1) & (net.long > 0); s = np.linalg.norm(P[net.a[k]] - P[net.b[k]], axis=1) / net.long[k]; print(f'at rest: moves {np.linalg.norm(V, axis=1).mean():.3f} m/s, ropes {s.mean():.3f} of their length, longest {np.percentile(s, 99.5):.2f}; x {P[:, 0].min():.1f} {P[:, 0].max():.1f}, y to {P[:, 1].max():.1f}, z {P[:, 2].min():.1f} {P[:, 2].max():.1f}; on the ground {np.mean(P[:, 1] < .12):.0%}, on her {np.mean(touch & 1):.0%}', flush=True)


def lie(work, clip=DRAPED[0], at=DRAPED[1]):
    d = np.load(work + '/hang.npz'); net, w = Net(d['down'], d['across']), World(work); M = w.her.bones(w.clips.at(clip, at)); S = w.her.skin(M); F = w.ground(S)
    side = np.clip((net.col - (COLS - 1) / 2) / (COLS - 1) * 2, -1, 1); ahead = net.row / (ROWS - 1); P = np.zeros((net.n, 3)); P[:, 0] = side * (COLS - 1) / 2 * ACROSS * .97; P[:, 2] = FRONT - (1 - ahead) * (ROWS - 1) * ALONG * .97 - cornered(side) * ahead ** 1.5; P[:, 1] = 7.4 - .02 * P[:, 0] ** 2 - .012 * (P[:, 2] - 5) ** 2
    for g in net.guys: P[g] = P[g[0]] - np.arange(len(g))[:, None] * [0, STEP, 0]
    P[net.tails] = P[net.ends] - [0, TAIL, 0]; P, V = f32(P), np.zeros((net.n, 3), np.float32); print('root moves', max(np.abs(w.her.bones(w.clips.at(c, t))[w.her.names.index('root')] - M[w.her.names.index('root')]).max() for c, a, b in UNDER[''] for t in np.arange(a, min(b, w.clips.long[c]), .3)))
    for t in range(24): w.step(net, P, V, (F, F), (S, S), G=(P.copy(), P.copy()), pull=.01, sub=8); V[:] = 0          # first it finds its lengths in the air
    open_ = P.copy(); G, pull = net.dig(slice(None)); k = pull > 0; r = net.r.copy(); net.r[:] = net.r0
    for t in range(int(4.2 * FPS)):
        a = [step01(q / 60) for q in (t, t + 1)]; g = [np.where(k[:, None], open_ + (G - open_) * q, 0) for q in a]
        if t == 60: net.r = r
        touch = w.step(net, P, V, (F, F), (S, S), G=g, pull=pull, rub=60. if t < 80 else 220., air=.02 if t < 150 else .4)
    said(net, P, V, touch); J, W, V0 = bound(w, net, P, S, M); np.savez(work + '/lying.npz', V=V0.astype(np.float32), J=J.astype(np.uint8), W=W.astype(np.float32), rest=P, open=open_, row=net.row, col=net.col)


BLOWS = [(c, 0, 9.) for c in 'net_bite net_bite_left net_bite_right net_snap net_claw_right net_drop net_kick_left net_kick_right net_sweep_fire net_sweep_fire_back net_stagger_left net_stagger_right net_chokes net_tail_slap'.split()]
UNDER = {'': [('struggle', 0, 5.75), ('net_falls', 1.3, 2.5), ('net_stand', 0, 2.5), ('rope_gives_left', 0, .3)] + BLOWS, 'half': [('rope_gives_left', .06, 1.9), ('rope_gives_right', 0, 1.9), ('tear_loose', 0, 2.4), ('net_stand', 0, 2.5)] + BLOWS}          # what she does under it, whole and with her left side loose


def simplex(X):
    """The nearest weights: none below nothing, together one."""
    U = -np.sort(-X, 1); c = np.cumsum(U, 1) - 1; k = np.arange(1, X.shape[1] + 1); r = (U - c / k > 0).sum(1); return np.maximum(X - (c[np.arange(len(X)), r - 1] / r)[:, None], 0)


def worn(args):
    """One clip under the net, worked out rope by rope: where it is, and her bones, ten times a second."""
    work, half, (clip, t0, t1) = args; d, on = np.load(work + '/hang.npz'), np.load(work + ('/loose.npz' if half else '/lying.npz')); net, w = Net(d['down'], d['across']), World(work); C = w.clips; dug, pull = net.dig(~net.left, on['rest']) if half else net.dig(slice(None)); net.tear(net.rent if half else []); t1 = min(t1, C.long[clip]); T = np.arange(-.5, t1 - t0, 1 / FPS); stand = C.at(*DRAPED)
    pose = lambda t: her.mixed(stand, C.at(clip, t0), step01((t + .5) / .5)) if t < 0 else C.at(clip, t0 + t); P, V, out = f32(on['rest']), np.zeros((net.n, 3), np.float32), []; S0 = E0 = H0 = None; near = w.her.skin(w.her.bones(stand))[::2]; far = np.concatenate([np.linalg.norm(p[:, None] - near[None], axis=2).min(1) for p in np.array_split(on['rest'].astype(float), 40)]); hooked = HOOKED * step01((.45 - far) / .3)          # where it lies on her it hangs from her spikes and claws; between her wings it swings
    def all_(t): B = w.her.bones(pose(t)); S = w.her.skin(B); return B, S, w.ground(S)
    pool = ThreadPoolExecutor(3); ahead = [pool.submit(all_, t) for t in T[:8]]
    for i, t in enumerate(T):
        B, S1, E1 = ahead.pop(0).result(); i + 8 < len(T) and ahead.append(pool.submit(all_, T[i + 8]))
        H1 = np.where(pull[:, None] > 0, dug, w.her.skin(B, on['V'].astype(float), on['J'].astype(int), on['W'].astype(float)))
        if S0 is not None: w.step(net, P, V, (E0, E1), (S0, S1), G=(H0, H1), pull=np.maximum(pull, hooked), rub=220., air=.05, sub=12)
        if i % 6 == 0: out.append((P.copy(), B))
        S0, E0, H0 = S1, E1, H1
    return np.float32([o[0] for o in out]), np.float32([o[1] for o in out])


def gives(work, clip='rope_gives_left'):
    """She heaves and the bars on her left come out one after the other. The strip they held tears off from the front to the back, slides over her wing and lies beside her: clip-gives.npz. How the rest lies on her then: loose.npz."""
    d, on = np.load(work + '/hang.npz'), np.load(work + '/worn-on.npz'); net, w = Net(d['down'], d['across']), World(work); C = w.clips; pose = lambda t: C.at(clip, t) if t < C.long[clip] else C.at('net_stand', (t - C.long[clip]) % C.long['net_stand']); T = np.arange(0, C.long[clip] + 2.5, 1 / FPS); own = lambda B: w.her.skin(B, on['V'].astype(float), on['J'].astype(int), on['W'].astype(float))
    B = [w.her.bones(pose(t)) for t in T]
    with ThreadPoolExecutor(4) as pool: S = list(pool.map(w.her.skin, B)); E = list(pool.map(w.ground, S))
    # the strip: it hangs together with the rest until the rent has come by
    dug, pull = net.dig(slice(None)); tears = CRACK + .30 * (1 - np.clip(net.row / (ROWS - 1), 0, 1)); a, b = net.a, net.b; rent = net.strip[a] != net.strip[b]; cut = np.where(rent, np.minimum(tears[a], tears[b]), 99.); P, V, G = f32(own(B[0])), np.zeros((net.n, 3), np.float32), []; first = int(np.ceil(CRACK * FPS)) - 1; sharp = net.r.copy(); jumps = {}
    for k in net.pins[net.left]: jumps[k] = CRACK + .05 * len(jumps)          # one bar after the other
    out = np.zeros(net.n); [out.__setitem__([net.ends[k], net.tails[k]], t) for k, t in jumps.items()]; bar = out > 0
    for i, t in enumerate(T):
        G.append(P.copy())
        if i + 1 == len(T): break
        if i < first: P = f32(own(B[i + 1])); V = f32((P - own(B[i])) * FPS); continue
        h0, h1 = own(B[i]), own(B[i + 1]); held = np.where(net.strip, np.where(bar, t < out, 0), 1.); push = np.zeros((net.n, 3)); q = t - tears; k = net.strip & (net.col <= COLS) & (q > 0) & (q < .22); push[k] = ([3.6, .7, 0] - V[k]) * 9; k = bar & (t >= out) & (t < out + .05); push[k] = ([1.6, 4.6, .5] - V[k]) * 40
        net.w = np.where(held >= 1, 0, net.w0).astype(np.float32); net.r = np.where(bar & (t < out + .25), -9, net.r0).astype(np.float32); w.step(net, P, V, (E[i], E[i + 1]), (S[i], S[i + 1]), G=(np.where(bar[:, None], dug, h0), np.where(bar[:, None], dug, h1)), pull=held, push=push, long=np.where(t >= cut, 0, net.long0), rub=12. if t < 1.3 else 90., air=.02 if t < 2.4 else .2)
    strip = P.astype(float); far = strip[net.strip]; print('the strip ends up at x', np.percentile(far[:, 0], (2, 50, 98)).round(1), 'z', np.percentile(far[:, 2], (2, 50, 98)).round(1), 'up to', far[:, 1].max().round(2)); gone = G
    # the rest: only its new edge comes loose
    dug, pull = net.dig(~net.left, strip); net.tear(net.rent); P, V = f32(np.where(net.strip[:, None], strip, own(B[first]))), np.zeros((net.n, 3), np.float32); stays = .02 * step01((strip_side(net) - 1.2) / 2.); stays[net.strip] = 0; rest = []
    for i in range(first, len(T) - 1): was = [np.where(pull[:, None] > 0, dug, own(B[j])) for j in (i, i + 1)]; rest.append(P.copy()); touch = w.step(net, P, V, (E[i], E[i + 1]), (S[i], S[i + 1]), G=was, pull=np.maximum(pull, stays), rub=220., air=.05)
    for _ in range(90): touch = w.step(net, P, V, (E[-1], E[-1]), (S[-1], S[-1]), G=(dug, dug), pull=pull, rub=220., air=.4)
    said(net, P, V, touch); J, W, V0 = bound(w, net, P, S[-1], B[-1]); lies = w.her.skin(w.her.bones(C.at(*DRAPED)), V0, J, W); np.savez(work + '/loose.npz', V=V0.astype(np.float32), J=J.astype(np.uint8), W=W.astype(np.float32), rest=np.where(pull[:, None] > 0, dug, lies).astype(np.float32), row=net.row, col=net.col)
    for i, p in enumerate(rest): gone[first + i][~net.strip] = p[~net.strip]
    cell = np.where(net.strip, 7, 0); np.savez(work + '/clip-gives.npz', net=np.float32(gone), bones=np.float32(B), t=T, cell=cell, own=np.where(net.strip, CRACK, 99.))


def strip_side(net):
    """How far a place is from where the strip came off, in meshes."""
    return strip(net.row) - net.col


def check(work, half=''):
    d, on, got = np.load(work + '/hang.npz'), np.load(work + ('/half-on.npz' if half else '/worn-on.npz')), np.load(work + ('/half.npz' if half else '/worn.npz')); net, w = Net(d['down'], d['across']), World(work); net.tear([tuple(x) for x in on['torn']]); k = (net.soft > .1) & (net.long > 0); g = np.isin(net.rope[k][:, 0], np.arange(COLS + ROWS, COLS + ROWS + len(GUYS)))
    for clip in dict.fromkeys(got['clip']):
        deep, long, was = [], [], []
        for X, B in list(zip(got['X'][got['clip'] == clip], got['B'][got['clip'] == clip]))[5::3]:
            B = B.astype(float); b, D = w.ground(w.her.skin(B)); P = w.her.skin(B, on['V'].astype(float), on['J'].astype(int), on['W'].astype(float))
            for Q, o in ((P, deep), (X, was)): i = np.rint((Q - [b.x0, b.y0, b.z0]) / b.s).astype(int).clip(0, [b.nx - 1, b.ny - 1, b.nz - 1]); o.append(D[tuple(i.T)])
            long.append(np.linalg.norm(P[net.a[k]] - P[net.b[k]], axis=1) / net.long[k])
        deep, long, was = A(deep), A(long), A(was); print(f'{clip:17} deeper than .2 m in her {np.mean(deep < -.2):5.1%} (worked out {np.mean(was < -.2):5.1%}), deepest {np.percentile(deep, .2):5.2f}; ropes {np.median(long):.2f}, the longest {np.percentile(long, 99):.2f}, the guys {np.median(long[:, g]):.2f} to {np.percentile(long[:, g], 98):.2f}', flush=True)


def poses(work, out, *what):
    """The net on her, as the game will show it, for film.py: [half/]clip:second ..."""
    d = np.load(work + '/hang.npz'); net, w = Net(d['down'], d['across']), World(work); on = {k: np.load(work + f) for k, f in (('', '/worn-on.npz'), ('half', '/half-on.npz')) if os.path.exists(work + f)}; G, B, T = [], [], []
    for x in what: h, c = x.rsplit('/', 1) if '/' in x else ('', x); c, t = c.split(':'); o = on[h]; B.append(w.her.bones(w.clips.at(c, float(t)))); G.append(w.her.skin(B[-1], o['V'].astype(float), o['J'].astype(int), o['W'].astype(float))); T.append(20. if h else 9.)
    np.savez(out, net=np.float32(G), bones=np.float32(B), t=A(T), **net.shape(), torn=A(net.rent), strip=net.strip, crack=15.)


def learn(work, half='', many=int(os.environ.get('MANY', 12)), keep=4):
    """The joints that carry each place of the net best through all of that. Neighbours are asked to agree."""
    from concurrent.futures import ProcessPoolExecutor; to = '/half' if half else '/worn'; half and not os.environ.get('AGAIN') and gives(work)
    if not os.environ.get('AGAIN'):
        with ProcessPoolExecutor(6) as pool: got = list(pool.map(worn, [(work, half, u) for u in sorted(UNDER[half], key=lambda u: -u[2])]))
        np.savez(work + to + '.npz', X=np.concatenate([g[0] for g in got]), B=np.concatenate([g[1] for g in got]), clip=np.concatenate([[u[0]] * len(g[0]) for u, g in zip(sorted(UNDER[half], key=lambda u: -u[2]), got)]))
    d, on, got = np.load(work + '/hang.npz'), dict(np.load(work + ('/loose.npz' if half else '/lying.npz'))), np.load(work + to + '.npz'); net = Net(d['down'], d['across']); dug, pull = net.dig(~net.left, on['rest']) if half else net.dig(slice(None)); net.tear(net.rent if half else []); X, B = got['X'].astype(float), got['B'].astype(float); X, B = X[::len(X) // 150 + 1], B[::len(X) // 150 + 1]; R3, t3 = B[:, :, :3, :3], B[:, :, :3, 3]; f, n = len(X), net.n
    if half: whole = np.load(work + '/worn-on.npz'); on.update({q: np.where(net.strip[:, None], on[q], whole[q]) for q in 'VJW'})          # what stays, begins as it was
    o = her.Her(MODELS + 'dragon_lod2.glb').names.index('root'); W = np.zeros((n, B.shape[1])); np.add.at(W, (np.arange(n)[:, None], on['J'].astype(int)), on['W']); W[pull > 0] = 0; W[pull > 0, o] = 1; W = even(W, net, 8 if half else 60, (pull > 0, W[pull > 0])); far = W.copy(); far[:, o] += 9; J = np.argsort(-far, 1)[:, :many]; w = simplex(np.take_along_axis(W, J, 1)); V, h = on['V'].astype(float), np.ones_like(X); parts = np.array_split(np.arange(n), 24)
    def at(V, J, w): P = np.zeros((f, n, 3)); [np.add(P, w[:, q, None] * (np.einsum('fnij,nj->fni', R3[:, J[:, q]], V) + t3[:, J[:, q]]), out=P) for q in range(J.shape[1])]; return P
    def some(i):          # her joints' own ways first, then how much each of them counts
        R, t, g, yy = R3[:, J[i]], t3[:, J[i]], np.sqrt(h[:, i]).transpose(1, 0, 2).reshape(len(i), -1), y[:, i].transpose(1, 0, 2).reshape(len(i), -1); A3 = np.einsum('nq,fnqij->nfij', w[i], R).reshape(len(i), -1, 3) * g[..., None]; b = (yy - np.einsum('nq,fnqi->nfi', w[i], t).reshape(len(i), -1)) * g; tie = .02 * f
        v = np.linalg.solve(A3.transpose(0, 2, 1) @ A3 + np.eye(3) * tie, (A3.transpose(0, 2, 1) @ b[..., None]) + (V[i] * tie)[..., None])[..., 0]; M = (np.einsum('fnqij,nj->fnqi', R, v) + t).transpose(1, 0, 3, 2).reshape(len(i), -1, J.shape[1]) * g[..., None]; Q = M.transpose(0, 2, 1) @ M; z = (M.transpose(0, 2, 1) @ (yy * g)[..., None])[..., 0]; L = np.linalg.norm(Q, axis=(1, 2)) + tie; u = last = w0 = w[i]
        for it in range(300 if turn < 4 else 60): new = simplex(u - ((Q @ u[..., None])[..., 0] - z + tie * (u - w0)) / L[:, None]); u = new + (new - last) * it / (it + 3.); last = new
        return v, last if turn < int(os.environ.get('WTURNS', 99)) else w[i]
    k = (net.soft > .1) & (net.long > 0); a, b = net.a[k], net.b[k]; beside = [[] for _ in range(n)]; [(beside[i].append(j), beside[j].append(i)) for i, j in zip(a.tolist(), b.tolist())]; many_ = np.maximum([len(q) for q in beside], 1); beside = A([(q + [i] * 4)[:4] for i, q in enumerate(beside)]); own = np.maximum(4 - many_, 0); free = (pull <= 0).astype(float)
    def shared(E, times=int(os.environ.get('SHARE', 5))):          # what is off at a place is off beside it too: a rope that runs a little elsewhere looks right, a crooked one doesn't
        for _ in range(times): E = (sum(E[:, beside[:, q]] for q in range(4)) - own[None, :, None] * E) / many_[None, :, None] * free[None, :, None]
        return E
    y = X; TURNS = int(os.environ.get('TURNS', 28))
    for turn in range(TURNS):
        if turn in [int(q) for q in os.environ.get('EVEN', '4 8 12').split()]: W = np.zeros((n, B.shape[1])); W[np.arange(n)[:, None], J] = w; J, w = best(even(W, net, 3, (pull > 0, W[pull > 0])))
        if turn > 2: S = shared(P - X); y = X + float(os.environ.get('KEEP', .93)) * S; y[..., 1] = np.maximum(y[..., 1], .04)
        with ThreadPoolExecutor(8) as pool: r = list(pool.map(some, parts))
        V, w = np.concatenate([x[0] for x in r]), np.concatenate([x[1] for x in r]); P = at(V, J, w); h[..., 1] = np.where(P[..., 1] < .03, np.minimum(h[..., 1] * 3, 30), h[..., 1])          # under the ground is worse than beside where it was
        if turn in (0, 3, TURNS // 2, TURNS - 1): E = P - X; print(half or 'whole', turn, f'{f} pictures: off', np.percentile(np.linalg.norm(E, axis=2), (50, 90, 99)).round(3), f'under the ground {np.mean(P[..., 1] < -.08):.1%}, from one place to the next {np.linalg.norm(E[:, a] - E[:, b], axis=2).mean():.3f}', flush=True)
    J, w, V = rooted(World(work), net, dug, pull, J, w, V); on.update(V=V.astype(np.float32), J=J.astype(np.uint8), W=w.astype(np.float32)); np.savez(work + to + '-on.npz', **net.shape(), torn=A(net.rent if half else np.zeros((0, 2), int)), strip=net.strip if half else np.zeros(n, bool), **on)


HOOKED = float(os.environ.get('HOOKED', .006))
FALLS, STRUGGLES, GIVES, TEARS, LEFT_OUT, ENDS = 2.5, 5.75, 1.9, 2.95, 2.40, 6.8; CRACK = float(os.environ.get('CRACK', .06))          # seconds of her clips: net_falls, struggle, rope_gives_left (and in it, when the bars are torn out); in tear_loose: when the net bursts, when her left wing breaks out of it, and how long it is


KINDS = {          # from when to when; what she does; from when on the strip is gone; when it tears at her left wing, and everywhere
    'falls': (-.6, 5.5, lambda C, t: C.at('eat', .01 if t < -.5 else 3.2 + t) if t < -.5 else her.mixed(C.at('eat', 3.2 + t), C.at('net_falls', 0), step01((t + .5) / .5)) if t < 0 else C.at('net_falls', t) if t < FALLS else C.at('struggle', t - FALLS), 99, 99, 99),
    'alone': (-.1, 3.5, None, 99, 99, 99), 'bursts': (0, 6.8, lambda C, t: C.at('tear_loose', t), -9, LEFT_OUT, TEARS),
    'beaten': (-.2, 4.5, lambda C, t: C.at('dazed_in', max(t, 0)) if t >= 0 else C.at('net_stand', 0), 99, .0, .04), 'beaten-half': (-.2, 4.5, lambda C, t: C.at('dazed_in', max(t, 0)) if t >= 0 else C.at('net_stand', 0), -9, .0, .04)}


def clip(work, kind):
    """One clip of the net by itself, sixty times a second: flung, falling over her and taken over by her own skin; the same with nobody there; or torn off her, and its rags fly. Seconds since the core burst, or since her clip began."""
    d, on = np.load(work + '/hang.npz'), np.load(work + '/worn-on.npz'); net, w = Net(d['down'], d['across']), World(work); C, g = w.clips, np.random.default_rng(5); n = net.n; start, end, pose, crack, left, burst = KINDS[kind]; free = np.load(work + '/half-on.npz') if crack < 0 else on; T = np.arange(start, end + .001, 1 / FPS); alone = pose is None; flies = kind in ('falls', 'alone')
    if not alone:
        B = [w.her.bones(pose(C, t)) for t in T]
        with ThreadPoolExecutor(4) as pool: S = list(pool.map(w.her.skin, B))
    else: B = [np.zeros((1, 4, 4))] * len(T); S = [None] * len(T); level = w.ground(np.full((len(w.her.V), 3), -9.))
    pool, E = ThreadPoolExecutor(4), {}

    def around(i):
        """What she is to the net at this picture and the next. Worked out a few ahead, and thrown away again."""
        if alone: return level, level
        for q in [q for q in E if q < i]: del E[q]
        for q in range(i, min(i + 8, len(T))):
            if q not in E: E[q] = pool.submit(w.ground, S[q], T[q] < left - .1)
        return E[i].result(), E[i + 1].result()
    held = lambda i: w.her.skin(B[i], *[(free if T[i] >= crack else on)[k].astype(t) for k, t in (('V', float), ('J', int), ('W', float))]); dug, pins = net.dig(slice(None)); held_w, held_r = net.w, net.r; net.w, net.r = net.w0, net.r0; ends = pins > 0; still = np.zeros((9, 3), np.float32); skins = lambda i: (still, still) if alone else (S[i], S[i + 1]); gone = net.strip & (crack < 0)
    # ---- the flight: each place on its own arc to where the net is open above her
    H = net.hangs; side = np.clip((net.col - (COLS - 1) / 2) / (COLS - 1) * 2, -1, 1); ahead = net.row / (ROWS - 1); R = on['rest'].astype(float); mid = np.abs(side) < .5
    O = on['open'].astype(float); O[:, 1] += .25 - 1.0 * np.abs(side) ** 2.2; strikes = np.where(np.abs(dug[:, 0]) > 6, 1.02 + .012 * (dug[:, 2] < 5) * (6 - dug[:, 2]), 1.12)          # open in the air above her, no rope longer than it is
    fly = .76 + .05 * ahead + .05 * np.sin(side * 5 + 1) * ahead; wave = .30 * np.sin(net.row * .9 + net.col * .35) + .22 * np.sin(net.col * 1.1 - net.row * .4)
    def path(t):
        """Until it is over her on an arc; from there on it falls, spread as it is."""
        late = np.maximum(t - .03 - .05 * (1 - ahead) - fly, 0); s = np.clip((t - .03 - .05 * (1 - ahead)) / fly, 0, 1); e = 1 - (1 - s) ** 1.55; q = H + (O - H) * np.stack([e ** 1.25, s, e], 1); q[:, 1] += 4.905 * fly ** 2 * s * (1 - s) + (1.9 * ahead ** 2 + .6) * 4 * s * (1 - s) + wave * np.sin(np.pi * s); q[:, 2] += .5 * wave * np.sin(np.pi * s); q[:, 1] -= 6.3 * late + 4.9 * late ** 2; e = np.clip(t / strikes, 0, 1); f = 1 - (1 - e) ** 1.3; own_ = H + (dug - H) * np.stack([f, e, f], 1); own_[:, 1] += 5.2 * 4 * e * (1 - e); return np.where(ends[:, None], own_, q)
    L0 = np.linalg.norm(H[net.a] - H[net.b], axis=1) * 1.002; P, V, G = f32(H.copy() if flies else held(0)), np.zeros((n, 3), np.float32), []; soft = net.soft.copy()
    # ---- what tears from what
    # across and along the net; which way it flies, how fast, how fast up; how it turns
    rags = A([[.42, .80, 1, .12, 6.8, 3.6, .6, 0, -1.7], [.50, .28, 1, -.22, 7.4, 3.0, 0, -.8, -1.6], [-.10, .90, -1, .32, 6.6, 3.8, -.8, -.4, 1.5], [-.76, .80, -1, .10, 7.4, 3.6, .6, -.3, 1.7], [-.74, .32, -1, -.15, 7.0, 3.8, 0, .8, 1.7], [.02, .52, .15, -1, 7.5, 5.6, -1.6, -.3, -.4], [-.04, .12, -.1, -1, 5.5, 3.4, -1.3, 0, .4], [9, 9, 1, -.05, 8.0, 3.2, 0, -.4, -1.5]]); seeds = rags[:, :2]; q = np.stack([side, ahead], 1) + .055 * np.stack([np.sin(net.row * 2.1 + net.col), np.cos(net.col * 1.7 - net.row)], 1); cell = (((q[:, None] - seeds[None]) * [1, .9]) ** 2).sum(2).argmin(1); cell = cell[net.knots][np.rint(net.row).astype(int), np.rint(net.col).astype(int).clip(0, COLS - 1)]; cell[net.strip] = 7; own = np.where((cell == 0) | (cell == 7), left, np.where(cell == 1, left + min(.10, burst - left), burst + .06 * (1 - ahead) + np.where(np.isin(cell, (3, 4)), -.08, 0.))); own = np.where(gone, 99., own); a, b = net.a, net.b; cut = np.where(cell[a] != cell[b], np.where(gone[a] != gone[b], -9, np.minimum(own[a], own[b]) - .03), 99.)
    hit = {}
    for i, t in enumerate(T):
        G.append(P.copy()); L_ = net.long0
        if i + 1 == len(T): break
        if t < 0 and flies: continue
        if flies and (t < 2.45 or alone):          # flies, falls, lies down
            k = step01((t - .05) / .60); long = L0 * (1 - k) + L_ * k; net.soft = f32(soft * k); hold = .30 * (1 - step01((t - .60 - .10 * np.abs(side) ** 2) / .25)); home = .0014 * step01((t - .95) / .15) + .06 * step01((t - 1.6) / .8) ** 4; a0, a1 = path(t), path(t + 1 / FPS)
            if t > .95 and alone: hold = np.zeros(n)
            elif t > .95: q0, q1 = a0, a1; a0, a1, hold = held(i), held(i + 1), np.full(n, home); a0[ends], a1[ends] = q0[ends], q1[ends]
            now = t + 1 / FPS >= strikes; net.w = np.where(ends & now, held_w, net.w0).astype(np.float32); net.r = np.where(ends & now, held_r, net.r0).astype(np.float32); hold = np.where(ends, np.where(now, 1, .12 + .5 * step01((t - .5) / .5)), hold)
            touch = w.step(net, P, V, around(i), skins(i), G=(a0, a1), pull=hold, long=long, rub=220. if t > .95 else 15., air=.012)
            for name, m in () if t < .7 else (('hips', (net.row < 9) & mid), ('wings', (np.abs(side) > .4) & (net.row < 17) & (net.row > 3)), ('neck', (net.row > 18) & mid)): name in hit or (touch[m] & 1).mean() < .03 or hit.setdefault(name, round(t, 2))
            for name, m in (('side hems on the ground', np.abs(side) > .97), ('rear hem on the ground', net.row < .5), ('front corners on the ground', (net.row > 21.5) & (np.abs(side) > .7) & (net.col < COLS))): name in hit or t < .8 or (touch[m] & 2).mean() < .10 or hit.setdefault(name, round(t, 2))
        elif t < left - .1: P = f32(held(i + 1)); V = f32((P - held(i)) * FPS * (abs(T[i + 1] - crack) > .02)); net.soft = soft; net.w, net.r = net.w0, net.r0; net.tear(net.rent if crack < 0 else [])
        else:          # one seam runs from her neck to her tail, then everything tears; her wings fling it
            now = t >= cut; long = np.where(now, 0, net.long); push = np.zeros((n, 3)); k = np.clip((t - own + .02) / .16, 0, 1) * (t < own + .16)
            c = np.stack([P[cell == q].mean(0) for q in range(len(rags))])[cell]; go = np.stack([rags[:, 2] * rags[:, 4], rags[:, 5], rags[:, 3] * rags[:, 4]], 1)[cell] * [1.15, 1.25, 1.15]; want = go + np.cross(rags[cell, 6:] * .8, P - c) + (P - c) * [1.1, .5, 1.1]          # as it turns it flares open
            push = (want - V) * (k * 14)[:, None]; stay = np.where(t < own - .02, .5, 0.) * np.where((net.col >= COLS) | gone, 0, 1); net.r = np.where(ends & (t < own), held_r, net.r0).astype(np.float32)
            w.step(net, P, V, around(i), skins(i), G=(held(i), held(i + 1)), pull=stay, push=push, long=long, rub=45., air=.012)
        if not np.isfinite(P).all(): raise SystemExit(f'lost it at {t:.2f}')
    print(kind, 'touches', {k: float(v) for k, v in hit.items()}, 'rags end up at', [tuple(P[cell == q].mean(0).round(1).tolist()) for q in range(len(rags))] if left < 99 else ''); np.savez(f'{work}/clip-{kind}.npz', net=np.float32(G), bones=np.float32(B), t=T, cell=cell, own=own)


def film(work):
    """All of it one after the other, for film.py: the fall, the first heaves, a bar gives, the breakout. Thirty pictures a second."""
    d = np.load(work + '/hang.npz'); net, w = Net(d['down'], d['across']), World(work); on, free, a, b, c = [np.load(f'{work}/{k}.npz') for k in ('worn-on', 'half-on', 'clip-falls', 'clip-bursts', 'clip-gives')]; gives = FALLS + STRUGGLES; tear = gives + GIVES; crack = gives + CRACK; k = a['t'] < FALLS; G, B, T = [a['net'][k][::2]], [a['bones'][k][::2]], [a['t'][k][::2]]; t = np.arange(T[0][-1] + 1 / 30, tear - .01, 1 / 30)
    M = np.float32([w.her.bones(w.clips.at('struggle', x - FALLS) if x < gives else w.clips.at('rope_gives_left', x - gives)) for x in t]); G += [np.float32([w.her.skin(m.astype(float), *[(free if x >= crack else on)[k].astype(c) for k, c in (('V', float), ('J', int), ('W', float))]) for x, m in zip(t, M)]), b['net'][::2]]; k = t >= crack; G[1][np.ix_(k, net.strip)] = c['net'][np.ix_(np.rint((t[k] - gives) * FPS).astype(int).clip(0, len(c['t']) - 1), net.strip)]; B += [M, b['bones'][::2]]; T += [t, b['t'][::2] + tear]
    np.savez(work + '/film.npz', net=np.concatenate(G), bones=np.concatenate(B), t=np.concatenate(T), **net.shape(), cell=b['cell'], own=b['own'] + tear, torn=A(net.rent), strip=net.strip, crack=crack); print('struggle', FALLS, 'a bar gives', round(crack, 2), 'tear_loose', tear, 'bursts', tear + TEARS, 'ends', round(T[-1][-1], 2))


if __name__ == '__main__': {'lie': lie, 'learn': learn, 'check': check, 'poses': poses, 'clip': clip, 'film': film}[sys.argv[1]](*sys.argv[2:])
