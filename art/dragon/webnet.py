# SPDX-License-Identifier: MIT
"""The skins of the wings and of the tail vane as finished nets: webnet.py <folder>. Writes for `forge web`: web.P, web.F, web.att, web.uv (after webflat.py), veins, holes. Other scripts call skins()."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt, wing
from rig import A


def grids(c):
    """Every panel of both sides: dict with P (nu, nv, 3) in metres at rest, W, u, v, k, side, and per corner the way to the free edge, to the nearest bone and the width."""
    out = []; q = c.q; L = [(P, W, u, v, k, *g) for (P, W, F, u, v, k), g in zip(wing.panels(c, q['scallop']), wing.GRID)]; P, W, F, u, v, _ = wing.vane(c); n = len(P) // 4
    for j in range(4): s = slice(j * n, (j + 1) * n); L.append((P[s], W[s], u[s], v[s] - j, 5 + j, *wing.VANE))
    for side in (0, 1):
        for P, W, u, v, k, nu, nv in L:
            G = P.reshape(nu, nv, 3) * c.size; w = np.linalg.norm(np.diff(G, axis=1), axis=2).sum(1); st = np.linalg.norm(np.diff(G, axis=0), axis=2); s = np.vstack([0 * st[:1], np.cumsum(st, 0)]); U, V = u.reshape(nu, nv), v.reshape(nu, nv); wd = np.repeat(w[:, None], nv, 1); df = s[-1:] - s if k != 4 else (1 - V) * wd; db = np.minimum(V, 1 - V) * wd if k != 4 else V * wd
            out.append(dict(P=G * (1, 1, 1) if not side else G * (-1, 1, 1), W=(W if not side else c.right(W)).reshape(nu, nv, -1), u=U, v=V, k=k, side=side, df=df, db=db, wd=wd))
    return out


def faces(nu, nv, flip):
    I = np.arange(nu * nv).reshape(nu, nv); a, b, d, e = I[:-1, :-1].ravel(), I[1:, :-1].ravel(), I[1:, 1:].ravel(), I[:-1, 1:].ravel(); i, j = np.meshgrid(np.arange(nu - 1), np.arange(nv - 1), indexing='ij'); t = ((i + j) % 2 == 0).ravel()[:, None]; F = np.vstack([np.where(t, np.c_[a, b, d], np.c_[a, b, e]), np.where(t, np.c_[a, d, e], np.c_[b, d, e])]); return F[:, ::-1] if flip else F


def skins(c, step=1, uv=None):
    """One net of all panels, every step-th row and column (the coarsest keeps enough columns for the drawn-in edges, they are her outline from afar): P, uv, W, F, att."""
    P, W, F, T, Q, o, o0 = [], [], [], [], [], 0, 0
    for g in grids(c):
        nu, nv = g['u'].shape; m = 2 if g['k'] >= 5 else 1; pickr = lambda n, s: np.unique(np.r_[np.arange(0, n, s), n - 1]); i, j = pickr(nu, max(1, step // m)), pickr(nv, 3 if step > 4 else max(1, step // m)); s = np.ix_(i, j); f = faces(len(i), len(j), (g['k'] in (4,)) ^ (g['k'] >= 5) ^ (g['side'] == 1)); X = g['P'][s]; P.append(X.reshape(-1, 3)); W.append(g['W'][s].reshape(X.shape[0] * X.shape[1], -1)); F.append(f + o); o += X.shape[0] * X.shape[1]
        T.append(np.stack([g['u'][s], g['v'][s], np.full(g['u'][s].shape, g['k']), np.full(g['u'][s].shape, g['side']), g['df'][s], g['db'][s], g['wd'][s]], -1).reshape(-1, 7)); Q.append((np.arange(nu * nv).reshape(nu, nv)[s] + o0).ravel()); o0 += nu * nv
    P, W, F = np.vstack(P), np.vstack(W), np.vstack(F); n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); g = np.vstack(T)[F[:, 0]]; g = (g[:, 2] * 2 + g[:, 3]).round().astype(int); up = np.bincount(g, n[:, 1])[g] < 0; F[up] = F[up][:, ::-1]                        # all look up at rest
    return P, None if uv is None else uv[np.concatenate(Q)], W, F, np.vstack(T)


def grow(g, rng, reach=.42, gap=.085):
    """Veins of one panel: they start at the bones and grow towards places that have none yet, as in a leaf. In (along, across) metres of the panel; returns pieces as grid places and widths."""
    nu, nv = g['u'].shape; L, wd = g['df'][0].max(), g['wd'][:, 0]; place = lambda s, t: (np.clip(s / L, 0, 1), t); n = int(np.clip(g['wd'].mean() * L / (gap ** 2 * 3.4), 60, 2600)); a = np.sqrt(rng.uniform(0, 1, n)) if g['k'] < 4 else rng.uniform(0, 1, n); s = a * L; W = lambda s: np.interp(s / L, g['u'][:, 0], wd); t = rng.uniform(.03, .97, n) * W(s); at = np.c_[s, t]
    G = g['P']; cell = np.linalg.norm(np.cross(G[1:, :-1] - G[:-1, :-1], G[:-1, 1:] - G[:-1, :-1]), axis=2) / np.maximum(np.diff(g['u'][:, :1], axis=0) * L * g['wd'][:-1, :1] / (nv - 1), 1e-9); cell /= np.median(cell)
    room = lambda s, t: cell[np.clip(np.interp(np.asarray(s) / L, g['u'][:, 0], np.arange(nu)).astype(int), 0, nu - 2), np.clip((np.asarray(t) / np.maximum(W(np.asarray(s)), 1e-6) * (nv - 1)).astype(int), 0, nv - 2)]        # how much real skin there is for a place of the net: no veins where it is squeezed together
    keep = room(at[:, 0], at[:, 1]) > .5; at, n = at[keep], int(keep.sum()); roots = []; x = .10 * L
    while x < .93 * L: roots.append((x, 0.)); (g['k'] != 4) and roots.append((min(.95 * L, x + rng.uniform(-.05, .05) * L), float(W(x)))); x += rng.uniform(.35, .75) * (.6 + .10 * L)
    X = A(roots, float); X = X[(room(X[:, 0], X[:, 1]) > .5) | (X[:, 1] == 0)]; par = np.full(len(X), -1); alive = np.ones(n, bool); step = gap * .55; lean = A((.55, 0))
    for _ in range(420):
        if not alive.any(): break
        q = at[alive]; D = np.linalg.norm(q[:, None] - X[None], axis=2); j = D.argmin(1); d = D[np.arange(len(q)), j]; near = d < reach * 2.2; dirs = np.zeros_like(X); v = (q - X[j]) / np.maximum(d, 1e-6)[:, None]; np.add.at(dirs, j[near], v[near]); k = np.unique(j[near])
        if not len(k): break
        dirs = dirs[k] / np.maximum(np.linalg.norm(dirs[k], axis=1), 1e-6)[:, None] + lean * .5 + rng.normal(0, .22, (len(k), 2)); dirs /= np.linalg.norm(dirs, axis=1, keepdims=True); new = X[k] + dirs * step; new[:, 0] = np.clip(new[:, 0], 0, L * .995); w = W(new[:, 0]); ok = (new[:, 1] > -.02) & (new[:, 1] < w + .02) & (room(new[:, 0], new[:, 1]) > .35); new, k = new[ok], k[ok]
        if not len(new): break
        E = np.linalg.norm(new[:, None] - X[None], axis=2); ok = E.min(1) > step * .45; new, k = new[ok], k[ok]
        if not len(new): break
        X = np.vstack([X, new]); par = np.r_[par, k]; ii = np.where(alive)[0]; alive[ii[np.linalg.norm(at[ii][:, None] - new[None], axis=2).min(1) < gap * .9]] = False
    w3 = np.full(len(X), 0.); kids = np.bincount(par[par >= 0], minlength=len(X)); w3[kids == 0] = .0032 ** 2.6
    for i in range(len(X) - 1, -1, -1):
        if par[i] >= 0: w3[par[i]] += w3[i]
    r = np.minimum(1.35 * w3 ** (1 / 2.6), .034); uu = X[:, 0] / L; vv = X[:, 1] / np.maximum(W(X[:, 0]), 1e-6); xz = lookup(g, uu, vv); i = np.where(par >= 0)[0]; return np.c_[np.full(len(i), g['side']), xz[par[i]], np.minimum(r[par[i]], r[i] * 1.5), xz[i], r[i]]


def lookup(g, u, v):
    """The place (x without its sign, z) at along u, across v of a panel."""
    nu, nv = g['u'].shape; a = np.interp(u, g['u'][:, 0], np.arange(nu)); b = np.clip(v, 0, 1) * (nv - 1); i, j = np.minimum(a.astype(int), nu - 2), np.minimum(b.astype(int), nv - 2); s, t = (a - i)[:, None], (b - j)[:, None]; G = g['P']; p = (G[i, j] * (1 - s) + G[i + 1, j] * s) * (1 - t) + (G[i, j + 1] * (1 - s) + G[i + 1, j + 1] * s) * t; return np.c_[np.abs(p[:, 0]), p[:, 2]]


# side, panel, along, across, half length, half width, kind (0 a healed hole, 1 a tear): old wounds, set by hand. The first dragon's, then the second's, whose left wing three claws have raked
HOLES = [(0, 0, .55, .42, .10, .06, 0), (0, 0, .62, .52, .05, .035, 0), (0, 1, .80, .30, .16, .07, 0), (0, 1, .98, .62, .36, .045, 1), (0, 2, .70, .70, .07, .06, 0), (0, 2, .52, .30, .035, .03, 0), (0, 3, .66, .52, .20, .11, 0), (0, 3, .60, .60, .06, .05, 0), (0, 3, .985, .74, .26, .04, 1),
    (1, 1, .985, .42, .70, .065, 1), (1, 1, .62, .66, .09, .05, 0), (1, 1, .56, .24, .045, .04, 0), (1, 2, .74, .45, .24, .12, 0), (1, 2, .66, .56, .06, .055, 0), (1, 2, .99, .70, .22, .04, 1), (1, 3, .78, .62, .12, .08, 0), (1, 3, .50, .40, .05, .045, 0), (0, 6, .93, .5, .16, .025, 1), (1, 7, .90, .4, .20, .03, 1)]
HOLES_B = [(0, 3, .70, .36, .50, .034, 1), (0, 3, .74, .45, .68, .040, 1), (0, 3, .71, .54, .42, .030, 1), (0, 1, .985, .30, .55, .055, 1), (0, 0, .74, .55, .12, .05, 0), (0, 2, .80, .30, .11, .07, 0), (0, 2, .62, .62, .045, .04, 0), (0, 7, .92, .50, .22, .03, 1),
    (1, 0, .985, .60, .42, .05, 1), (1, 0, .66, .40, .09, .05, 0), (1, 2, .985, .28, .60, .06, 1), (1, 2, .58, .55, .07, .06, 0), (1, 3, .62, .70, .17, .10, 0), (1, 3, .74, .30, .06, .05, 0), (1, 1, .72, .50, .05, .045, 0)]


if __name__ == '__main__':
    N = sys.argv[1]; c = sculpt.dragon(); P, _, W, F, T = skins(c); G = grids(c); rng = np.random.default_rng(17); V = np.vstack([grow(g, rng, gap=.12 if g['k'] < 4 else .07) for g in G]); H = []
    for who, (side, k, u, v, a, b, kind) in [(0, x) for x in HOLES] + [(1, x) for x in HOLES_B]: g = next(g for g in G if g['side'] == side and g['k'] == k); p, q = lookup(g, A([u, max(0, u - .04)]), A([v, v])); H.append((side, *p, a, b, np.arctan2(*(p - q)[::-1]), kind, who))
    sv = lambda n, x, t: np.save(f'{N}/{n}.npy', np.ascontiguousarray(x, t)); sv('web.P', P, 'f4'); sv('web.F', F, 'i4'); sv('web.att', T, 'f4'); sv('veins', V, 'f4'); sv('holes', H, 'f4'); print('WEB', len(P), 'corners', len(F), 'triangles', len(V), 'pieces of vein, half span %.1f m' % np.abs(P[:, 0]).max(), 'area %.0f m2' % (np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1).sum() / 2))
