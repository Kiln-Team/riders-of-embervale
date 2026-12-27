# SPDX-License-Identifier: MIT
"""The two chains across her while she lies: one over the base of her neck, one over the wing she lies under. bonds.py <folder of her clips> [measure | make | model]
Both are laid on her skin as it is in each picture of her clips (herskin.py) and let go: links that keep their length, weigh, lie on her and on the ground, and are held at both ends by the earth she was dragged through.
So they are tight where she heaves and hang where she sinks back. Metres of the game, x to the right, from her root, to which the creature is tied."""
import json, sys
from forge import *
import chain as C, herskin as HER, lines as LN

LAST = dict(crash=2.8, free=3.2)          # when hers goes over into the next clip; what the files have after that is only for the blend
LIES = .085                                                                                 # so high over what it lies on runs the middle of a chain
CELL = .05; OUT = Path(__file__).resolve().parents[2] / 'models/harpoon'
# where each goes into the earth, over which place of hers it runs, and when it gives in chained_free and in rage_charge_bound
BONDS = dict(neck=dict(ends=((-2.4, 2.4), (1.55, 2.2)), free=2.2, burns=6.70), wing=dict(ends=((2.1, 3.3), (1.7, -2.4)), free=2.45, burns=6.40))


def spread(H, n, how=np.maximum):
    """The highest (or lowest) of the n x n cells round each."""
    for axis in (0, 1):
        P = np.pad(H, [(n // 2, n // 2) if a == axis else (0, 0) for a in (0, 1)], 'edge'); H = how.reduce([np.take(P, range(i, i + H.shape[axis]), axis) for i in range(n)])
    return H


def smooth(H):
    for axis in (0, 1): P = np.pad(H, [(1, 1) if a == axis else (0, 0) for a in (0, 1)], 'edge'); t = lambda i: np.take(P, range(i, i + H.shape[axis]), axis); H = (t(0) + 2 * t(1) + t(2)) / 4
    return H


class Ground:
    """Her upper side over the ground in one stretch of the world, picture by picture: how high, every five centimetres."""
    def __init__(s, h, file, box, times=None):
        z = np.load(file); G = h.world(z['Q'], z['X'], h.names); s.lo, s.n = A(box[0]), np.ceil((A(box[1]) - box[0]) / CELL).astype(int); s.long = (len(G) - 1) / FPS; s.H = np.zeros((len(G), *s.n), 'f4')
        near = np.zeros(len(h.V), bool)
        for k in np.linspace(0, len(G) - 1, 7).astype(int): v, _ = h.skin(G[k]); near |= ((v[:, [0, 2]] > s.lo - .6) & (v[:, [0, 2]] < A(box[1]) + .6)).all(1)
        which = np.flatnonzero(near)
        for k in range(len(G)):
            v, _ = h.skin(G[k], which); i = np.floor((v[:, [0, 2]] - s.lo) / CELL).astype(int); ok = ((i >= 0) & (i < s.n)).all(1); H = np.zeros(s.n); np.maximum.at(H, (i[ok, 0], i[ok, 1]), v[ok, 1]); H = spread(spread(H, 5), 5, np.minimum); H = spread(spread(H, 7, np.minimum), 7); s.H[k] = smooth(smooth(H))          # no holes, and no thorns
    def at(s, k, p):
        """How high it is there, and how it slopes."""
        k = min(k, len(s.H) - 1); q = np.clip((p[:, [0, 2]] - s.lo) / CELL - .5, 0, s.n - 1.001); i = q.astype(int); f = q - i; H = s.H[k]; a, b, c, d = H[i[:, 0], i[:, 1]], H[i[:, 0] + 1, i[:, 1]], H[i[:, 0], i[:, 1] + 1], H[i[:, 0] + 1, i[:, 1] + 1]
        x, y = f[:, 0], f[:, 1]; return a * (1 - x) * (1 - y) + b * x * (1 - y) + c * (1 - x) * y + d * x * y, np.stack([((b - a) * (1 - y) + (d - c) * y) / CELL, ((c - a) * (1 - x) + (d - b) * x) / CELL], 1)


def taut(g, k, a, b):
    """How long a string is that is pulled tight over her from one end to the other."""
    u = np.linspace(0, 1, 160); p = np.stack([a[0] + (b[0] - a[0]) * u, 0 * u, a[1] + (b[1] - a[1]) * u], 1); y = np.maximum(g.at(k, p)[0], 0) + LIES; y[0] = y[-1] = -.12; s = u * np.hypot(b[0] - a[0], b[1] - a[1]); hull = []
    for q in zip(s, y):
        while len(hull) > 1 and (hull[-1][0] - hull[-2][0]) * (q[1] - hull[-2][1]) - (hull[-1][1] - hull[-2][1]) * (q[0] - hull[-2][0]) >= 0: hull.pop()
        hull.append(q)
    return np.linalg.norm(np.diff(hull, axis=0), axis=1).sum(), max(h[1] for h in hull)


if __name__ == '__main__' and sys.argv[2] == 'measure':
    W, what = Path(sys.argv[1]), sys.argv[2]; h = HER.Her()
    for clip in sys.argv[3:]:
        for n, b in BONDS.items():
            e = A(b['ends']); g = Ground(h, W / f'{clip}.npz', (e.min(0) - 1.2, e.max(0) + 1.2)); T = [taut(g, k, *e) for k in range(0, len(g.H), 6)]; print(clip, n, 'metres of chain, every .1 s:', ' '.join(f'{x:.1f}' for x, _ in T)); print('   highest', ' '.join(f'{y:.1f}' for _, y in T))


# ------------------------------------------------------------------------------------------------------------------ iron that lies on her
SUB, ROUNDS = 6, 26; DT = 1 / FPS / SUB
class Iron:
    """One chain as links between points. Links that hang together share a point; where it breaks, both get one of their own."""
    def __init__(s, g, ends, links, over, seed=1):
        s.g, s.n = g, links; s.a, s.b = np.arange(links), np.arange(links) + 1; s.fast = {0: A((ends[0][0], -.12, ends[0][1])), links: A((ends[1][0], -.12, ends[1][1]))}; s.held = [0, links]; s.over = A(over, float); s.g_ = np.random.default_rng(seed); s.side = None; s.roll = np.zeros(links); s.spin = np.zeros(links); s.size = np.ones(links)
        u = np.linspace(0, 1, links + 1); p = s.fast[0] + (s.fast[links] - s.fast[0]) * u[:, None]; p[:, 1] = np.maximum(g.at(0, p)[0], 0) + .3 + .8 * np.sin(np.pi * u); s.p, s.v = p, np.zeros_like(p); s.gives = True; s.air, s.stiff, s.most, s.grips = 2.2, .30, 5.5, 12.          # a link slips over a ridge of hers, it does not jump
    def state(s): return dict(p=s.p.copy(), v=s.v.copy(), side=s.side.copy(), roll=s.roll.copy(), fast={k: v.copy() for k, v in s.fast.items()})
    def begins(s, x): s.p, s.v, s.side, s.roll = (x[k].copy() for k in ('p', 'v', 'side', 'roll')); s.fast = {k: v.copy() for k, v in x['fast'].items()}; return s
    def rubs(s):
        """Link rubs in link: what one does the next one does too, a moment later. So nothing trembles, and what swings comes to rest."""
        for w in (slice(0, None, 2), slice(1, None, 2)): a, b = s.a[w], s.b[w]; d = (s.v[b] - s.v[a]) * s.stiff / 2; s.v[a] += d; s.v[b] -= d
    def settles(s, times=400):
        """Every link its length, before it is let go."""
        for _ in range(times):
            for w in (slice(0, None, 2), slice(1, None, 2)): a, b = s.a[w], s.b[w]; d = s.p[b] - s.p[a]; l = np.linalg.norm(d, axis=1); q = d * ((l - C.PITCH) / np.maximum(l, 1e-6) / 2)[:, None]; s.p[a] += q; s.p[b] -= q
    def step(s, k, g=None, to=None, how=0.):
        """A sixtieth of a second; k: her picture. to: places the points are led to, and how much of the way at once: 0 to 1."""
        g = g or s.g; even, odd = slice(0, None, 2), slice(1, None, 2)
        for _ in range(SUB):
            s.v[:, 1] -= 9.81 * DT; s.v *= np.exp(-s.air * DT); s.rubs(); old = s.p; p = s.p + s.v * DT
            if how: p = p + (to - p) * (1 - max(1 - how, 1e-4) ** (1 / SUB))
            for r in range(ROUNDS):
                for w in (even, odd):
                    a, b = s.a[w], s.b[w]; d = p[b] - p[a]; l = np.linalg.norm(d, axis=1); q = d * ((l - C.PITCH) / np.maximum(l, 1e-6) / 2)[:, None]; p[a] += q; p[b] -= q
                for i in s.held: p[i] = s.fast[i]
                if r % 6 == 5 or r == ROUNDS - 1:
                    H, slope = g.at(k, p); low = np.maximum(H, 0) + LIES; free = np.ones(len(p), bool); free[s.held] = False
                    for i in s.held: free[i + 1 if i == 0 else i - 1] = False          # the first link comes out of the earth
                    on = (p[:, 1] < low) & free; m = np.linalg.norm(slope, axis=1, keepdims=True); sl = slope / np.maximum(m, 1e-6) * np.minimum(m, 2.5); n = unit(np.stack([-sl[:, 0], np.ones(len(p)), -sl[:, 1]], 1)); d = (low - p[:, 1]) * n[:, 1]; p[on] += n[on] * np.minimum(d[on], .12)[:, None]
            if s.gives:          # what no chain can do, the earth has to: its end is dragged through it
                for i in s.held:
                    j = i + 1 if i == 0 else i - 1; d = p[j] - s.fast[i]; far = np.linalg.norm(d) - C.PITCH * 1.03
                    if far > 0: s.fast[i] = s.fast[i] + d / np.linalg.norm(d) * far * (1, 0, 1)
            d = p - old; l = np.linalg.norm(d, axis=1, keepdims=True); d *= np.minimum(1, s.most * DT / np.maximum(l, 1e-9)); d[s.held] = (p - old)[s.held]; p = old + d; s.v = d / DT; H, _ = g.at(k, p); on = p[:, 1] < np.maximum(H, 0) + LIES + .02; s.v[on] *= np.exp(-np.where(H[on] > .1, s.grips, 40.) * DT)[:, None] * (1, 0, 1) + (0, 1, 0); s.p = p
        s.roll += s.spin / FPS
    def look(s):
        """Where each link is and how it is turned."""
        a, b = s.p[s.a], s.p[s.b]; way = unit(b - a); side = np.broadcast_to(s.over, way.shape) if s.side is None else s.side; side = side - way * (side * way).sum(1, keepdims=True); s.side = unit(side); y = np.cross(way, s.side); R = np.stack([s.side, y, way], -1); t = s.roll + np.radians(45 + 90 * (np.arange(s.n) % 2)) + TILT[:s.n]; c, d, o, e = np.cos(t), np.sin(t), 0 * t, 0 * t + 1
        return (a + b) / 2, R @ np.stack([np.stack([c, -d, o], -1), np.stack([d, c, o], -1), np.stack([o, o, e], -1)], -2), s.size.copy()
    def breaks(s, joint):
        """The two links at this point come apart."""
        if joint in (0, s.n) or s.b[joint - 1] != s.a[joint]: return
        s.p = np.concatenate([s.p, s.p[[s.a[joint]]]]); s.v = np.concatenate([s.v, s.v[[s.a[joint]]]]); s.a = s.a.copy(); s.a[joint] = len(s.p) - 1
    def thrown(s, link, v, spin=0.): s.v[s.a[link]] += v; s.v[s.b[link]] += v + s.g_.normal(0, 2.2, 3); s.spin[link] += spin
TILT = np.random.default_rng(5).uniform(-.16, .16, 64)


LINKS_ = dict(neck=33, wing=36); OVER = dict(neck=(0, 0, 1), wing=(1, 0, 0)); BOX_ = (A((-4.2, -4.0)), A((4.2, 5.0)))
def played(iron, g, first, n, act=None):
    F = [iron.look()]
    for k in range(1, n + 1):
        if act: act(iron, k / FPS)
        iron.step(first + k, g); F.append(iron.look())
    return F


def between(a, b, w):
    """From one picture of the links to another: places, turns, sizes."""
    q, p = quat(a[1]), quat(b[1]); p = p * np.where((q * p).sum(1, keepdims=True) < 0, -1, 1); m = q * (1 - w) + p * w; return a[0] * (1 - w) + b[0] * w, turn(m / np.linalg.norm(m, axis=1, keepdims=True)), a[2] * (1 - w) + b[2] * w


def lies(g, name, rounds=4):
    """Round after round; in the last one the chain is led to where it lay when that round began. -> pictures, how it stands at the start"""
    b = BONDS[name]; i = Iron(g, b['ends'], LINKS_[name], OVER[name]); N = len(g.H) - 1; F, P, S = [i.look()], [i.p.copy()], None; last, m = (rounds - 1) * N, round(1.0 * FPS)
    for k in range(rounds * N):
        if k == last: S = i.state()
        left = last + N - k; i.step((k + 1) % N, None, P[k + 1 - N] if left <= m else None, 1 / left if left <= m else 0.); F.append(i.look()); P.append(i.p.copy())
    out = [(F[last + k][0], *between(F[last + k], F[last], float(sm(k, N - 9, N)))[1:]) if k > N - 9 else F[last + k] for k in range(N + 1)]; gap = lambda f: np.abs(np.linalg.norm(np.diff(f[0], axis=0), axis=1) - C.PITCH)
    print(f'{name}: closes within {np.abs(out[0][0] - out[-1][0]).max() * 100:.1f} cm; a picture before that {np.abs(out[-1][0] - out[-2][0]).max() * 100:.1f} cm; two links never drift apart further than {max(np.linalg.norm(np.diff(x, axis=0), axis=1).max() for x in P[last:]) / C.PITCH:.3f} of a link; ends dragged {[round(float(np.linalg.norm(i.fast[q] - A((e[0], -.12, e[1])))), 2) for q, e in zip((0, i.n), b["ends"])]} m', flush=True); return out, S


def low(g, most=3.2):
    """Her without what stands up higher: a wing that is raised throws no chain into the sky, it goes past it."""
    import copy; g = copy.copy(g); g.H = np.minimum(g.H, most); return g


def crash(g, name, start, first):
    """She strikes the ground and ploughs on: both chains come down over her out of the dust, are dragged along, catch in the earth and lie as `lies` begins. first: the pictures of `lies`."""
    g = low(g)
    b = BONDS[name]; n = LINKS_[name]; i = Iron(g, b['ends'], n, OVER[name], 3).begins(start); N = round(LAST['crash'] * FPS); u = np.linspace(0, 1, n + 1); late = .50 if name == 'neck' else .62          # in the dust, as the wing that stood up in the wind goes over
    i.held = []; i.air, i.most, i.grips = .15, 22., 4.; up = 1.2 + .5 * np.sin(np.pi * u) + .22 * np.sin(9 * u); i.p = i.p * (1.06, 1, 1) + np.stack([.22 * np.sin(5 * u + 1), up, .35 + .3 * np.sin(4 * u)], 1)          # nearly as it will lie: it slaps down
    i.p[:, 1] = np.maximum(i.p[:, 1], np.maximum(g.at(round(late * FPS), i.p)[0], 0) + .5); i.v = np.tile((0, -8.5, -1.5), (n + 1, 1)) + i.g_.normal(0, .5, (n + 1, 3)); i.settles(); F = [i.look()]; caught, lies_ = 1.15, 1.8; frm = None; m = round(.9 * FPS)
    for k in range(1, N + 1):
        t = k / FPS
        if t < late: F.append((*F[0][:2], np.zeros(n))); continue
        if t > late + .22: i.air, i.grips = 2.2, 12.; i.most = max(5.5, 20 - 25 * (t - late - .22)); i.v[:, 1] = np.minimum(i.v[:, 1], 1.5)          # it lies: iron as heavy as that isn't thrown up again by her humps
        if t >= caught:
            if frm is None: frm = {0: i.p[0].copy(), n: i.p[n].copy()}; i.held = [0, n]; i.gives = False
            for q in frm: i.fast[q] = frm[q] + (start['fast'][q] - frm[q]) * float(sm(t, caught, lies_))
        left = N + 1 - k; i.step(k, g, start['p'] if left <= m else None, 1 / left if left <= m else 0.); i.size = np.full(n, float(sm(t, late, late + .10))); F.append(i.look())
    F[0] = (*F[0][:2], np.zeros(n)); print(f'{name}: comes down within {np.abs(F[-1][0] - first[0][0]).max() * 100:.1f} cm of where it lies', flush=True)
    return [(f[0] * (1 - w) + first[0][0] * w, *between(f, first[0], w)[1:]) if (w := float(sm(k, N - 12, N))) > 0 else f for k, f in enumerate(F)] + first[1:31]


def way_off(i, l, k):
    """Level and away from her, where this link lies."""
    m = (i.p[i.a[l]] + i.p[i.b[l]]) / 2; _, v = i.g.at(k, m[None]); v = np.r_[-v[0, 0], 0, -v[0, 1]]; return v / max(np.linalg.norm(v), 1.)


def free(g, name, start, key='free', long=None):
    """She breaks them: a link gives where they lie highest on her, both ends whip back, two links fly."""
    b = BONDS[name]; i = Iron(g, b['ends'], LINKS_[name], OVER[name]).begins(start); done = []
    def act(i, t, at=b[key], name=name):
        if t < at or done: return
        done.append(1); i.most, i.grips, i.air = 26., .4, .1; top = int(np.argmax(i.p[:LINKS_[name] + 1, 1])); G = i.g_
        for j in (top - 1, top + 1): i.breaks(j)
        for l in range(LINKS_[name]):
            near = np.exp(-abs(l + .5 - top) / 7); way = i.p[i.b[l]] - i.p[i.a[l]]; way = way / np.linalg.norm(way) * np.sign(l + .5 - top) + way_off(i, l, round(t * FPS)) * .45; i.v[i.a[l]] += (way * 14 + A((0, 2.0, 0))) * near / 2; i.v[i.b[l]] += (way * 14 + A((0, 2.0, 0))) * near / 2
        for l in (top - 1, top): i.thrown(l, A((G.normal(0, 2.5), 6.5, G.normal(0, 2.5))), G.choice((-1, 1)) * G.uniform(7, 12))
    end = long or g.long; r = i.g_.uniform(size=LINKS_[name]); F = played(i, g, 0, round(end * FPS), act); return [(p, R, 1 - sm(k / FPS, end - .42 + .15 * r, end - .20 + .15 * r)) for k, (p, R, _) in enumerate(F)]          # gone as she walks away


def burns(g, name, start, rest=2.4):
    """Glowing they burst, the one over the wing first: every link for itself, away from her and up, and they lie there and are gone."""
    end = round((max(b['burns'] for b in BONDS.values()) + rest) * FPS)
    b = BONDS[name]; i = Iron(g, b['ends'], LINKS_[name], OVER[name]).begins(start); n = LINKS_[name]; G = np.random.default_rng(9); todo = {}; r = G.uniform(size=(n, 4))
    def act(i, t, at=b['burns']):
        if t < at: return
        if not todo: top = int(np.argmax(i.p[:n + 1, 1])); todo.update({l: at + abs(l + .5 - top) * .010 + .03 * r[l, 0] for l in range(n)}); i.gives = False; i.most, i.air, i.grips = 26., .1, 2.
        for l, w in list(todo.items()):
            if t < w or w < 0: continue
            todo[l] = -1.
            if r[l, 1] < .78: i.breaks(l)
            if l == 0: i.held = [x for x in i.held if x != 0]
            if l == n - 1: i.held = [x for x in i.held if x != n]
            m = (i.p[i.a[l]] + i.p[i.b[l]]) / 2; H, slope = i.g.at(round(t * FPS), m[None]); out_ = unit(np.r_[-slope[0, 0], 1.3, -slope[0, 1]] + G.normal(0, .35, 3)); i.thrown(l, out_ * (2.5 + 9 * r[l, 2] ** 2), G.choice((-1, 1)) * G.uniform(4, 11))
        i.size = np.where(t > at, 1 - sm(t, at + 1.45 + .5 * r[:, 3], at + 1.85 + .5 * r[:, 3]), 1.)
    return played(i, g, 0, end, act)


def other(F):
    """The same for the other side of her."""
    M = A((-1., 1, 1)); return [(p * M, (M[:, None] * R) * M, s) for p, R, s in F]


def calm(H, how=4):
    """The same over the pictures before and after it: her skin runs through the squares, it does not jump from one to the next."""
    w = np.hanning(2 * how + 3)[1:-1]; w /= w.sum(); P = np.pad(H, ((how, how), (0, 0), (0, 0)), 'edge'); return sum(P[i:i + len(H)] * x for i, x in enumerate(w)).astype('f4')


def seen(file, h=[]):
    """Her upper side in this clip; kept beside it."""
    keep = file.with_suffix('.ground.npy'); g = Ground.__new__(Ground)
    if keep.exists() and keep.stat().st_mtime > file.stat().st_mtime: g.lo, g.H = A(BOX_[0]), np.load(keep); g.n = A(g.H.shape[1:]); g.long = (len(g.H) - 1) / FPS; return g
    h.extend([] if h else [HER.Her()]); g = Ground(h[0], file, BOX_); g.H = calm(g.H); np.save(keep, g.H); return g


def one(job):
    """One of the two chains in all her clips that are there."""
    W, name = job; L, start = lies(seen(W / 'chained_lies_left.npz'), name); out = {'lies': L}
    for clip, how, file in (('burns', burns, 'rage_charge_bound_left'), ('free', free, 'chained_free_left')):
        if (W / f'{file}.npz').exists(): g = seen(W / f'{file}.npz'); out[clip] = how(low(g) if name == 'wing' else g, name, start, **({'long': LAST['free']} if clip == 'free' else {}))
    if (W / 'chained_crash_left.npz').exists(): out['crash'] = crash(seen(W / 'chained_crash_left.npz'), name, start, L)
    return name, out


if __name__ == '__main__' and sys.argv[2] == 'make':
    import time; from multiprocessing import Pool; t0 = time.time(); W = Path(sys.argv[1])
    with Pool(2) as p: p.map(seen, sorted(f for f in W.glob('*_left.npz'))); made = dict(p.map(one, [(W, n) for n in BONDS]))
    np.savez_compressed(sys.argv[3], **{f'{c}_{n}_{k}': np.stack([f[j] for f in F]).astype('f4') for n, m in made.items() for c, F in m.items() for j, k in enumerate(('p', 'R', 's'))}); print({c: len(F) for c, F in made['neck'].items()}, f'{time.time() - t0:.0f} s')


# ------------------------------------------------------------------------------------------------------------------ the model, the clips, and what they hang on in the mod
KIND, SKELETON = 'harpoon-bonds', 'harpoon_bonds'; SAYS = 'Made by art/harpoon/bonds.py: change it there and run it again. '; WHY = 'Written by art/harpoon/bonds.py'; VISIBLE = dict(min=[-8, -2, -6], max=[8, 10, 9]); JOINTS = [f'{n}_{i:02d}' for n, k in LINKS_.items() for i in range(k)]
LOOPS, SLOWER, HOT = ('lies',), ('lies', 'burns'), ('lies', 'burns')          # what repeats; what is stored at thirty pictures a second; when there may be a glow on them
def links(z, clip): return tuple(np.concatenate([z[f'{clip}_{n}_{k}'] for n in LINKS_], 1).astype(float) for k in 'pRs')


def model(z):
    P0, R0, _ = links(z, 'lies'); at = [np.eye(4)]; J = [('root', None, (0, 0, 0), I3)] + [(j, 'root', P0[0, i], R0[0, i]) for i, j in enumerate(JOINTS)]; tops = np.concatenate([np.abs(np.arange(k) - np.argmax(P0[0, sum(list(LINKS_.values())[:m]):][:k, 1])) for m, k in enumerate(LINKS_.values())])
    for what, material in (('bonds', 'harpoon_chain'), ('bonds_heat', 'harpoon_heat')):
        for level in range(4):
            P = [p for p in C.pieces() if p['what'] in ('link', 'stud')]; which = lambda i: (i * 7 + i // 5) % 4 if what == 'bonds' else 0 if tops[i] + (i * 5 % 7 - 3) < 7 else 1 if tops[i] + (i * 5 % 7 - 3) < 13 else 2; L4 = [p for p in P if p['what'] == 'link']; box = [p['box'] for p in L4]; M = []
            for i in range(len(JOINTS)):
                p = L4[(i * 7 + i // 5) % 4]; q = dict(p, name=f'link_{which(i)}', box=box[which(i)], at=[(i + 1, R0[0, i], P0[0, i])]); M.append(q if what == 'bonds' else dict(q, f=C.swollen(q['f'], .0012)))
            for p in P:
                if p['what'] == 'stud': q = dict(p, at=[(i + 1, R0[0, i], P0[0, i]) for i in range(len(JOINTS))]); M.append(q if what == 'bonds' else dict(q, f=C.swollen(q['f'], .0012)))
            m = mesh(M, level, C.SIZE); g = Glb(J, 'art/harpoon/bonds.py'); g.body(what, material, m); f = g.save(OUT / f'{what}{f"_lod{level}" if level else ""}.glb'); print(f'{what} level {level}: {len(m[5])} triangles, {f.stat().st_size // 1024} KB')
    return J


def clips(z, J):
    g = Glb(J, 'art/harpoon/bonds.py'); names = sorted({k.split('_')[0] for k in z.files}); M = A((-1., 1, 1)); g.clip('hidden', A((0., 1.)), {j: dict(size=np.full((2, 3), .001)) for j in JOINTS})
    for c in names:
        P, R, s = links(z, c); step = 2 if c in SLOWER else 1; P, R, s = P[::step], R[::step], np.maximum(s[::step], .001); t = np.arange(len(P)) * step / FPS
        for side in ('left', 'right'):
            p, r = (P, R) if side == 'left' else (P * M, (M[:, None] * R) * M); q = LN.same(quat(r.reshape(-1, 3, 3)).reshape(*r.shape[:2], 4)); g.clip(f'{c}_{side}', t, {j: dict(at=p[:, i], turn=q[:, i], **({'size': np.repeat(s[:, i, None], 3, 1)} if s.min() < .999 else {})) for i, j in enumerate(JOINTS)})
    f = g.save(OUT / 'bonds-clips.glb'); print([(a['name']) for a in g.j['animations']], f.stat().st_size // 1024, 'KB'); return [a['name'] for a in g.j['animations']]


def wire(names):
    text = lambda d: json.dumps(d, indent=2, ensure_ascii=False) + '\n'; write = lambda file, key, v, why: (ROOT / f'blocks/{KIND}.{file}.json').write_text(text({'format': 1, 'comment': SAYS + why, key: v})); like = json.loads((ROOT / 'blocks/trap-moves.creatures.json').read_text())['creatures']['trap-post-a-moving']; still = {'clip': 'hidden', 'blendIn': 0}
    def graph(heat): return {'clips': 'models/harpoon/bonds-clips.glb', 'skeleton': SKELETON, 'retarget': {}, 'idle': still, 'walk': still, 'run': still, 'states': {'bonds_waits': {'clip': 'hidden', 'loop': True, 'blendIn': 0}, **{f'bonds_{n}': {'clip': 'hidden' if heat and not n.startswith(HOT) else n, 'loop': n.startswith(LOOPS) or (heat and not n.startswith(HOT)), 'blendIn': 0} for n in names if n != 'hidden'}}}
    write('bodies', 'bodies', {f'{KIND}-body': {'model': 'models/harpoon/bonds.glb', 'skeleton': SKELETON, 'slots': {'Head': 'neck_16', 'Chest': 'wing_18', 'Pelvis': 'root'}, 'size': {'radius': .15, 'height': .3}, 'colliders': [{'shape': 'capsule', 'radius': .1, 'height': .2}] * 2, 'visualBounds': VISIBLE}}, 'A joint for each link; the root stands where she has hers. What glows of it wears the model models/harpoon/bonds_heat (LiveLooks) on the same body.')
    write('animations', 'animations', {f'{KIND}-moves': graph(False), f'{KIND}-heat-moves': graph(True)}, 'They have the seconds of her own clips and begin with them; _left and _right as hers.'); write('creatures', 'creatures', {KIND: {**like, 'name': 'The chains across a dragon', 'body': f'{KIND}-body', 'animation': f'{KIND}-moves'}, f'{KIND}-heat': {**like, 'name': 'The glow of the chains across a dragon', 'body': f'{KIND}-body', 'animation': f'{KIND}-heat-moves'}}, 'As the chain of a thrower: no mind, nothing to strike, never in a save.')
    recipe = lambda n: f'{SKELETON}.{n}' + ('' if n.startswith((*LOOPS, 'hidden')) else '.once'); mine = [{'tool': 'animcook', 'op': 'skeleton', 'name': SKELETON, 'gltf': '../models/harpoon/bonds.glb', 'comment': WHY}, {'tool': 'animcook', 'op': 'clips', 'skeleton': SKELETON, 'gltf': '../models/harpoon/bonds-clips.glb', 'comment': WHY, 'tolerance': {'rotation': .002, 'position': .003, 'scale': .004}, 'clips': {recipe(n): {'animation': n, 'loop': n.startswith((*LOOPS, 'hidden'))} for n in names}},
        *({'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/harpoon/{n}.glb', 'lods': [f'../models/harpoon/{n}_lod{k}.glb' for k in (1, 2, 3)], 'pixelSizes': [0, .010, .026, .060], 'skeleton': SKELETON, 'materialMap': {f'harpoon_{m}': f'harpoon.{m}'}, 'bounds': VISIBLE, 'name': f'models/harpoon/{n}', 'stem': f'models_harpoon_{n}', 'mode': 'new', 'comment': 'The chains across a dragon that lies bound (art/harpoon/bonds.py)'} for n, m in (('bonds', 'chain'), ('bonds_heat', 'heat')))]
    p = ROOT / 'art/harpoon/steps.json'; p.write_text(json.dumps([x for x in json.loads(p.read_text()) if x['comment'] not in {y['comment'] for y in mine}] + mine, indent=2, ensure_ascii=False) + '\n')


if __name__ == '__main__' and sys.argv[2] == 'model': z = np.load(sys.argv[3]); wire(clips(z, model(z)))
