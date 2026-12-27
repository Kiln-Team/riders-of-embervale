# SPDX-License-Identifier: MIT
"""Lays the finished net of her body onto new clay (hind.py): the same points, triangles and places in the pictures, in all levels, so that only the shape changes. Loose scales ride along; points that the clay leaves alone stay exactly where they are.
blender -b -noaudio --python-exit-code 7 -P wrap.py -- <surface of the forms> <weights of the new hind part .npz> <out folder> <lod file> ...      (runs on Blender's own search for the nearest place on a surface)"""
import os, sys, heapq, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from mathutils.bvhtree import BVHTree
import hind, patch, show
from rig import curve, unit

A = np.asarray; sm = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))
fresh = lambda P: np.maximum(sm((-.10 - P[:, 2]) / .70) * sm((P[:, 2] + 5.66) / .60), sm((2.45 - P[:, 1]) / .40) * sm((.2 - P[:, 2]) / .3))
# where the edge of the fold lies on the old body, knot for knot as in hind.FOLD: behind the arm, through the armpit, along the flank, on the hip
OLD = A([(3.05, 4.42, -.10), (2.45, 4.40, .0), (1.84, 4.06, .42), (1.15, 4.08, .0), (.93, 4.05, -.50), (.78, 3.98, -1.0), (1.00, 3.93, -1.60)])

# the skin between the toes: the old walls back to the root and out again -> the new skin's front edge
WEB = [(A([(.80, .95, -1.02), (.87, .95, -1.25), (.97, .95, -1.50), (1.01, .95, -1.60), (1.05, .95, -1.45), (1.08, .95, -1.25), (1.09, .95, -1.02)]), A([(.79, .93, -.99), (.83, .93, -1.06), (.88, .93, -1.11), (.93, .93, -1.135), (.98, .93, -1.11), (1.02, .93, -1.04), (1.035, .93, -.97)])),
       (A([(1.30, .95, -1.0), (1.28, .95, -1.25), (1.30, .95, -1.50), (1.31, .95, -1.66), (1.38, .95, -1.45), (1.47, .95, -1.30), (1.58, .95, -1.05)]), A([(1.335, .93, -.99), (1.35, .93, -1.08), (1.385, .93, -1.135), (1.435, .93, -1.155), (1.49, .93, -1.12), (1.545, .93, -1.05), (1.60, .93, -.98)]))]


def edges(F): return np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1); return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


def pieces(n, F):
    lab = np.arange(n)
    while True:
        m = lab[F].min(1); new = lab.copy(); [np.minimum.at(new, F[:, k], m) for k in range(3)]; new = new[new]
        if (new == lab).all(): return lab
        lab = new


def evened(P, F, reach=.085):
    """Small ripples of the old net go where the back runs into the new clay"""
    e = edges(F); w = sm((P[:, 2] + 1.5) / .4) * sm((.75 - P[:, 2]) / .4) * sm((P[:, 1] - 3.75) / .25) * sm((2.3 - P[:, 0]) / .4); ec = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); u, c = np.unique(ec, axis=0, return_counts=True); rim = np.unique(u[c == 1]); mid = rim[P[rim, 0] < .02]; w[np.setdiff1d(rim, mid)] = 0; on = np.flatnonzero(w > 0); l = np.linalg.norm(P[e[:, 0]] - P[e[:, 1]], axis=1).mean(); e = e[(w[e] > 0).any(1)]; k, j = np.unique(e, return_inverse=True); j = j.reshape(-1, 2); Q = P[k].copy(); q = w[k][:, None]; n = np.bincount(j.ravel(), minlength=len(k))[:, None]
    for _ in range(int((reach / l) ** 2 * 1.5)):
        for lam in (.6, -.62): Q += lam * q * (np.stack([np.bincount(j[:, 0], Q[j[:, 1], a], len(k)) + np.bincount(j[:, 1], Q[j[:, 0], a], len(k)) for a in range(3)], 1) / n - Q)
    P = P.copy(); P[k] = Q; P[mid, 0] = np.minimum(P[mid, 0], 0); return P


class Surface:
    def __init__(s, name):
        P, F = np.load(name + '.P.npy').astype(float), np.load(name + '.F.npy').astype(int); lab = pieces(len(P), F); c = np.bincount(lab[F[:, 0]]); F = F[lab[F[:, 0]] == c.argmax()]; print('surface', len(P), 'inner bubbles left out', len(c[c > 0]) - 1)
        k, F = np.unique(F, return_inverse=True); P = evened(P[k], F.reshape(-1, 3)); F = F.reshape(-1, 3); s.keep = k; s.P = np.vstack([P, P * (-1, 1, 1)]); s.F = np.vstack([F, F[:, ::-1] + len(P)]); s.N = normals(P, F); s.N[P[:, 0] < 1e-3, 0] = 0; s.N = np.vstack([s.N, s.N * (-1, 1, 1)]); s.t = BVHTree.FromPolygons(s.P.tolist(), s.F.tolist()); s.fn = np.cross(s.P[s.F[:, 1]] - s.P[s.F[:, 0]], s.P[s.F[:, 2]] - s.P[s.F[:, 0]]); s.fn /= np.maximum(np.linalg.norm(s.fn, axis=1, keepdims=True), 1e-15)

    def near(s, Q, N=None, far=.7):
        """The nearest place whose skin looks the same way as N; -> places, triangle (-1: none)"""
        X = Q.copy(); T = np.full(len(Q), -1)
        for i, q in enumerate(Q):
            p, _, t, d = s.t.find_nearest(q)
            if p is None: continue
            if N is not None and s.fn[t] @ N[i] < .15:
                best = None
                for sg in (1, -1):
                    o = q
                    for _ in range(4):
                        h, _, k, e = s.t.ray_cast(o, N[i] * sg, far)
                        if h is None: break
                        l = np.linalg.norm(A(h) - q)
                        if s.fn[k] @ N[i] > .15: best = (l, h, k) if best is None or l < best[0] else best; break
                        o = A(h) + N[i] * sg * 1e-4
                if best is None: continue
                _, p, t = best
            X[i] = p; T[i] = t
        return X, T

    def at(s, X, T, V):
        """Values V of the surface's points at places X on triangles T"""
        f = s.F[T]; a, b, c = (s.P[f[:, k]] for k in range(3)); u, v, w = b - a, c - a, X - a; uu, uv, vv, wu, wv = ((x * y).sum(1) for x, y in ((u, u), (u, v), (v, v), (w, u), (w, v))); D = np.maximum(uu * vv - uv * uv, 1e-20); q, r = (vv * wu - uv * wv) / D, (uu * wv - uv * wu) / D
        q, r = np.clip(q, 0, 1), np.clip(r, 0, 1); return V[f[:, 0]] * (1 - q - r)[:, None] + V[f[:, 1]] * q[:, None] + V[f[:, 2]] * r[:, None]


class Net:
    """Points at one place are one; loose scales are left out and ride along."""

    def __init__(s, P, F):
        s.u, i = np.unique(P.round(4), axis=0, return_inverse=True); s.i = i.ravel(); f = s.i[F]; f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; lab = pieces(len(s.u), f); c = np.bincount(lab[f[:, 0]], minlength=len(s.u)); s.body = lab == c.argmax(); s.F = f[lab[f[:, 0]] == c.argmax()]; s.lab = lab; n = len(s.u)
        s.build(s.F)

    def build(s, F):
        n = len(s.u); E, W = [], []
        for k in range(3): a, b, c_ = s.F[:, k], s.F[:, (k + 1) % 3], s.F[:, (k + 2) % 3]; x, y = s.u[a] - s.u[c_], s.u[b] - s.u[c_]; cot = (x * y).sum(1) / np.maximum(np.linalg.norm(np.cross(x, y), axis=1), 1e-9); E.append(np.sort(np.c_[a, b], 1)); W.append(cot / 2)
        E, W = np.vstack(E), np.concatenate(W); s.e, j = np.unique(E, axis=0, return_inverse=True); s.w = np.clip(np.bincount(j.ravel(), W), .08, 3.); s.sum = np.maximum(np.bincount(s.e.ravel(), np.repeat(s.w, 2), n), 1e-9)

    def mean(s, X):
        a, b = s.e.T; n = len(s.u); return np.stack([np.bincount(a, s.w * X[b, k], n) + np.bincount(b, s.w * X[a, k], n) for k in range(X.shape[1])], 1) / s.sum[:, None]

    def even(s, X, m):
        """The plain mean of the neighbours, for the points m only"""
        e = s.e[m[s.e].any(1)]; a, b = e.T; n = len(s.u); c = np.maximum(np.bincount(e.ravel(), minlength=n), 1); return (np.stack([np.bincount(a, X[b, k], n) + np.bincount(b, X[a, k], n) for k in range(X.shape[1])], 1) / c[:, None])[m]

    def grow(s, m, k):
        for _ in range(k): h = m[s.e].any(1); m = m.copy(); m[s.e[h].ravel()] = True
        return m


def path(net, G, side, tight=.16):
    """The row of edges on the old body that follows the line G; -> points, and where along G each lies (0 ... knots - 1)"""
    X = net.u * (side, 1, 1); L = np.vstack([np.linspace(a, b, 12, endpoint=False) for a, b in zip(G[:-1], G[1:])] + [G[-1:]]); at = np.linspace(0, len(G) - 1, len(L)); near = np.flatnonzero(net.body & (X > G.min(0) - .45).all(1) & (X < G.max(0) + .45).all(1))
    d2 = ((X[near][:, None] - L[None]) ** 2).sum(2); d = np.full(len(X), 9.); d[near] = np.sqrt(d2.min(1)); t = np.zeros(len(X)); t[near] = at[d2.argmin(1)]; nb = {}
    for a, b in net.e[(d[net.e] < 9).all(1)]: l = np.linalg.norm(X[a] - X[b]) * (1 + ((d[a] + d[b]) / tight) ** 2); nb.setdefault(a, []).append((b, l)); nb.setdefault(b, []).append((a, l))
    s0, s1 = near[((X[near] - G[0]) ** 2).sum(1).argmin()], near[((X[near] - G[-1]) ** 2).sum(1).argmin()]; D = {s0: 0.}; prev = {}; Q = [(0., s0)]
    while Q:
        l, a = heapq.heappop(Q)
        if a == s1: break
        if l > D[a]: continue
        for b, w in nb.get(a, ()):
            if l + w < D.get(b, 1e9): D[b] = l + w; prev[b] = a; heapq.heappush(Q, (l + w, b))
    p = [s1]
    while p[-1] != s0: p.append(prev[p[-1]])
    p = A(p[::-1]); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X[p], axis=0), axis=1))]; k = np.maximum.accumulate(t[p]); k[0], k[-1] = 0, len(G) - 1; k = .5 * k + .5 * np.convolve(np.r_[[k[0]] * 2, k, [k[-1]] * 2], np.ones(5) / 5, 'valid'); return p, k


def crest():
    """The edge of the new fold, 121 places from the arm to the hip, and how far out of its middle line it lies"""
    F = curve(A(hind.FOLD), 121); T = np.gradient(F[:, :3], axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); S = np.cross((0, 1, 0), T); S /= np.linalg.norm(S, axis=1, keepdims=True); S *= np.sign((S * (.4, 0, -1)).sum(1))[:, None]; return F[:, :3] + S * F[:, 3:4] * .99, S, F


def bones_():
    """Lines to map around: the trunk with the tail, thigh, shank, instep and the four toes: name, points, how far out to look, which joints' skin"""
    c = show.dragon(); r, Z = c.rig, c.size; at = lambda n: A(r.head[r.i(n)]) * Z; tip = lambda n: A(r.tip[r.i(n)]) * Z; T = A(hind.TRUNK); mid = T[:, 2] * .5 + T[:, 3] * .5; L = [('trunk', np.c_[0 * mid, mid, T[:, 0]], 2.6, ('pelvis', 'tail', 'spine_00', 'belly', 'ribs'))]
    H, K, An, B = at('thigh_L'), at('lower_leg_L'), at('hind_foot_L'), tip('hind_foot_L'); L += [('thigh', A([H, K]), 1.25, ('thigh_L',)), ('shank', A([K, An]), .62, ('lower_leg_L',)), ('instep', A([An, B]), .50, ('hind_foot_L',))]
    return L + [(f'toe{t}', A([at(f'toe{t}_1_L'), at(f'toe{t}_2_L'), at(f'toe{t}_3_L'), tip(f'toe{t}_3_L')]), .30, (f'toe{t}_',)) for t in (1, 2, 3, 4)], r.names


def onto_bones(net, V, share, sf, free, log):
    """Every point that can be seen from outside goes along its ray around the bone to the new skin; -> targets, which points"""
    L, names = bones_(); old = BVHTree.FromPolygons(net.u.tolist(), net.F.tolist()); T = V.copy(); ok = np.zeros(len(V), bool); N0 = normals(net.u, net.F)
    for name, C, far, js in L:
        own = share[:, [i for i, n in enumerate(names) if n.startswith(js) and not n.endswith('_R')]].sum(1); X = net.u * np.where(net.u[:, :1] < 0, (-1, 1, 1), (1, 1, 1)) if name == 'trunk' else net.u; sides = (0,) if name == 'trunk' else (1, -1); hits = 0; every = 0
        for sd in sides:
            if sd: jn = [i for i, n in enumerate(names) if n.startswith(tuple(j[:-2] if j.endswith('_L') else j for j in js)) and n.endswith('_L' if sd > 0 else '_R')]; own = share[:, jn].sum(1); X = net.u * (sd, 1, 1)
            go = np.flatnonzero(free & (own > (.80 if name == 'trunk' else .60)) & net.body); every += len(go)
            if not len(go): continue
            if name == 'trunk': t = X[go, 2]; o = np.argsort(C[:, 2]); base = np.c_[0 * t, np.interp(t, C[o, 2], C[o, 1]), t]; k = 1.
            else:
                a, b = C[:-1], C[1:]; d = b - a; q = X[go][:, None] - a[None]; f = (q * d).sum(2) / (d * d).sum(1); f = np.where(np.arange(len(a)) == 0, np.minimum(f, 1), np.clip(f, 0, 1)); f = np.where(np.arange(len(a)) == len(a) - 1, np.maximum(f, 0) if len(a) > 1 else f, f); e = np.linalg.norm(q - f[..., None] * d, axis=2); i = e.argmin(1); f = f[np.arange(len(go)), i]
                if name.startswith('toe'): f = np.where((i == len(a) - 1) & (f > .3), .3 + (f - .3) * REACH, f)
                base = a[i] + f[:, None] * d[i]; base0 = a[i] + ((q[np.arange(len(go)), i] * d[i]).sum(1) / (d[i] * d[i]).sum(1))[:, None] * d[i]
            foot = base if name == 'trunk' else base0; u = X[go] - foot; rad = np.linalg.norm(u, axis=1); u /= np.maximum(rad, 1e-9)[:, None]; m = (sd or 1, 1, 1); mir = np.sign(net.u[go, :1]) if name == 'trunk' else sd; W = np.c_[np.ones(len(go)) * np.ravel(mir), np.ones((len(go), 2))]
            for n, g in enumerate(go):
                w = W[n]; o, dr = (foot[n] + u[n] * far) * w, -u[n] * w; h, nn, _, _ = old.ray_cast(o, dr, far)
                if name in ('toe1', 'toe2', 'toe3') and abs(u[n, 1]) < .62 and foot[n, 2] < -.92 and (name == 'toe2' or (u[n, 0] > 0) == (name == 'toe1')): continue          # the walls that become the skin between the toes
                if rad[n] > far or h is None or np.linalg.norm(A(h) - net.u[g]) > .03: continue
                h, _, k, _ = sf.t.ray_cast((base[n] + u[n] * far) * w, dr, far)
                if h is None or sf.fn[k] @ dr > -.10: continue
                T[g] = h; ok[g] = True; hits += 1
        log.append(f'{name}: {hits} of {every} points along their rays')
    # a target that lies far from what its neighbours want is no good
    for _ in range(3):
        D = np.where(ok[:, None], T - net.u, 0); a, b = net.e.T; k = np.maximum(np.bincount(a, ok[b], len(V)) + np.bincount(b, ok[a], len(V)), 1e-9); M = np.stack([np.bincount(a, D[b, j], len(V)) + np.bincount(b, D[a, j], len(V)) for j in range(3)], 1) / k[:, None]; bad = ok & ((np.linalg.norm(D - M, axis=1) > .10) | (k < 2)); ok &= ~bad
    return T, ok


REACH = .80          # the last bone of a toe carries less flesh in front than before: the claw grows out of it


def wrong(net, V, sf, near):
    """Triangles that lie on their back or stand on edge against the clay"""
    f = net.F[near]; a = np.cross(V[f[:, 1]] - V[f[:, 0]], V[f[:, 2]] - V[f[:, 0]]); l = np.linalg.norm(a, axis=1); c = V[f].mean(1); N = np.zeros((len(f), 3)); D = np.zeros(len(f))
    for i, q in enumerate(c): _, _, t, d = sf.t.find_nearest(q); N[i] = sf.fn[t]; D[i] = d
    e = np.stack([np.linalg.norm(V[f[:, k]] - V[f[:, (k + 1) % 3]], axis=1) for k in range(3)], 1).max(1); return ((N * a).sum(1) < .35 * l) | (l < e * e * .02) | (D > np.maximum(.03, e * .35)), l, e


def settle(net, V, sf, free, pin, log, rounds=130, plain=False):
    """Evens the net along the skin, towards the proportions it was drawn with; where that would turn a triangle over, the points stay as they are"""
    F = net.F[free[net.F].any(1)]; m = free & ~pin; i = np.flatnonzero(m); S = normals(V, net.F); X, T = sf.near(V[free], S[free]); S[free] = np.where((T >= 0)[:, None], sf.fn[np.maximum(T, 0)], S[free]); held = 0; t0 = time.time()
    def over(V, S): a = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); l = np.linalg.norm(a, axis=1); n = S[F].sum(1); e = np.max([((V[F[:, k]] - V[F[:, (k + 1) % 3]]) ** 2).sum(1) for k in range(3)], 0); return ((n * a).sum(1) < .3 * l * np.linalg.norm(n, axis=1)) | (l < .03 * e)
    bad0 = over(V, S)
    for r in range(rounds):
        N = normals(V, net.F); D = (net.mean(V)[i] if r % 3 and not plain else net.even(V, m)) - V[i]; D -= (D * N[i]).sum(1, keepdims=True) * N[i]; W, SW = V.copy(), S.copy(); W[i] += .55 * D; X, T = sf.near(W[i], N[i], .25); W[i] = np.where((T < 0)[:, None], V[i], X); SW[i] = np.where((T < 0)[:, None], S[i], sf.fn[np.maximum(T, 0)])
        for _ in range(12):
            bad = over(W, SW); new = bad & ~bad0
            if not new.any(): break
            v = np.unique(F[new]); W[v] = V[v]; SW[v] = S[v]; held += len(v)
        if not new.any(): V, S, bad0 = W, SW, bad
    print(f'  settled {time.time() - t0:.0f} s, {bad0.sum()} over', flush=True); log.append(f'settled: {bad0.sum()} triangles over, {held / rounds:.0f} points held a round'); return V


def wrap(P, F, sf, log, share):
    if os.environ.get('FROM'): q = np.load(os.environ['FROM']); net = Net(P, F); V, free, pin = q['V'].copy(), q['free'], q['pin']; V[~net.body] = net.u[~net.body]; rows = [path(net, OLD, sd, .16) for sd in (1, -1)]; return finish(net, V, sf, free, pin, rows, log)
    net = Net(P, F); V = net.u.copy(); inside = net.body & (V[:, 2] < 2.92) & (V[:, 2] > -5.70) & (abs(V[:, 0]) < 4.0); i = np.flatnonzero(inside); X, _ = sf.near(V[i]); off = np.zeros(len(V)); off[i] = np.linalg.norm(X - V[i], axis=1); fr = fresh(V); free = inside & ((off > .004) | (fr > .02)); size = np.median(np.linalg.norm(V[net.e[:, 0]] - V[net.e[:, 1]], axis=1)[inside[net.e].all(1)]); free = net.grow(free, max(1, int(.10 / size))) & inside
    C, S, _ = crest(); C, _ = sf.near(C); pin = np.zeros(len(V), bool); rows = []; start = V.copy(); box = inside & (abs(V[:, 0]) < 3.5) & (V[:, 2] > -1.9) & (V[:, 2] < 1.3) & (V[:, 1] > 2.9)
    for G, C1, wide, tight in [(OLD, C, .60, .16)] + [(g, sf.near(curve(n_, 61))[0], 0, .05) for g, n_ in WEB]:
        K = np.linspace(0, 6, len(C1))
        for side in (1, -1):
            p, k = path(net, G, side, tight); T = np.stack([np.interp(k, K, C1[:, j]) for j in range(3)], 1) * (side, 1, 1); T, _ = sf.near(T); m = (k > .25) & (k < 5.75) & free[p]; V[p[m]] = T[m]; pin[p[m]] = True; log.append(f'edge: {m.sum()} points')
            if wide: rows.append((p, k)); g = np.zeros(len(V), bool); g[p] = True; free |= net.grow(g, int(wide / size)) & box
    hip = fr > .5; upper = free & ~pin & (net.u[:, 2] > -1.3) & (net.u[:, 1] > 2.9); foot = net.u[:, 1] < 1.45
    # the shoulder starts as a skin stretched between the fold's edge and what stays; the hips start faired, so that their old corners are gone
    W = np.zeros((len(V), share.shape[1])); W[net.i] = share; T, ok = onto_bones(net, V, W, sf, free & ~pin & ~(upper & (net.u[:, 2] > -.9)), log); V[ok] = T[ok]; hold = ~free | pin | ok; log.append(f'stretched between: {(~hold).sum()} points')
    base = V.copy()
    for q in range(5):          # targets that lay the net on its back are let go
        V = base.copy(); [V.__setitem__(~hold, net.mean(V)[~hold]) for _ in range(700 if q < 4 else 1500)]; fm = np.flatnonzero(free[net.F].any(1)); f = net.F[fm]; a = np.cross(V[f[:, 1]] - V[f[:, 0]], V[f[:, 2]] - V[f[:, 0]]); n0 = np.zeros((len(f), 3)); c = V[f].mean(1); D = np.zeros(len(f))
        for i, x in enumerate(c): _, _, t, D[i] = sf.t.find_nearest(x); n0[i] = sf.fn[t]
        bad = ((n0 * a).sum(1) < .2 * np.linalg.norm(a, axis=1)) & hold[f].any(1); g = np.zeros(len(V), bool); g[f[bad].ravel()] = True; g = net.grow(g, 1) & ok; log.append(f'let go {g.sum()}')
        if q == 4 or not g.any(): break
        ok &= ~g; hold = ~free | pin | ok
    n = 46
    for r in range(n):
        go = np.flatnonzero(free & ~pin); N = normals(V, net.F); X, T = sf.near(V[go], N[go]); al = min(1., .35 + r / 25); V[go] += al * (X - V[go])
        if r < n - 2:
            D = net.mean(V) - V; N = normals(V, net.F); tang = D - (D * N).sum(1, keepdims=True) * N; q = np.clip(1 - r / 25, 0, 1); D = D * q + tang * (1 - q); l = np.where(foot, .10, .5)[:, None] * (1 - .5 * r / n); V[go] += (l * D)[go]
    if os.environ.get('STATE'): np.savez(os.environ['STATE'], V=V, free=free, pin=pin, a=rows[0][0], b=rows[1][0])
    return finish(net, V, sf, free, pin, rows, log)


def finish(net, V, sf, free, pin, rows, log):
    folds = [rows[0][0], rows[1][0]]; tidy = lambda V, n: patch.mend(net, V, sf, free, folds, wrong, log, n)
    if not os.environ.get('LATE'): V = tidy(settle(net, V, sf, free, pin, log, 1), 10); V = tidy(settle(net, V, sf, free, pin, log, 60), 6)
    toes = free & (V[:, 1] < 1.32) & (V[:, 2] > -1.75); V = settle(net, V, sf, toes, pin & ~toes, log, 420, True); V = tidy(V, 5); V = settle(net, V, sf, free, pin, log, 40); V = tidy(V, 4)
    go = np.flatnonzero(free); X, T = sf.near(V[go], normals(V, net.F)[go]); d = np.linalg.norm(X - V[go], axis=1); log.append(f'free {len(go)}, off the clay: median {np.median(d) * 1000:.1f} mm, worst {d.max() * 1000:.0f} mm, more than 5 mm {(d > .005).sum()}'); X = np.where((T < 0)[:, None], V[go], X); V[go] = X
    a = np.cross(V[net.F[:, 1]] - V[net.F[:, 0]], V[net.F[:, 2]] - V[net.F[:, 0]]); ar = np.linalg.norm(a, axis=1) / 2; a0 = np.linalg.norm(np.cross(net.u[net.F[:, 1]] - net.u[net.F[:, 0]], net.u[net.F[:, 2]] - net.u[net.F[:, 0]]), axis=1) / 2; fm = free[net.F].any(1); c = V[net.F].mean(1); Xc, Tc = sf.near(c[fm]); back = (sf.fn[Tc] * a[fm]).sum(1) < 0
    log.append(f'turned over {back.sum()} of {fm.sum()}, area {np.percentile(ar[fm] / np.maximum(a0[fm], 1e-9), (1, 10, 50, 90, 99)).round(2).tolist()} of before'); B = BVHTree.FromPolygons(V.tolist(), net.F.tolist()); q = np.flatnonzero((sf.P[:, 2] < 2.9) & (sf.P[:, 2] > -5.6) & (sf.P[:, 0] < 3.95) & (sf.P[:, 0] >= 0))[::7]; h = A([B.find_nearest(sf.P[k])[3] for k in q]); w = np.argsort(-h)[:400]; log.append(f'clay not covered: 90 % under {np.percentile(h, 90) * 1000:.0f} mm, 99 % {np.percentile(h, 99) * 1000:.0f}, worst {h.max() * 1000:.0f} mm at {sf.P[q[w[::80]]].round(2).tolist()}')
    if back.any(): log.append(f'turned over at {c[fm][back][::max(1, back.sum() // 6)].round(2).tolist()}')
    return net, V, free, pin, rows


def shares(net, V, free, rows, share, sf, WH, log):
    """What every point hangs on: the hind part's own shares where the clay is new, before it the old ones, and in between and round the armpit evened out over the new skin, so that no place jumps against its neighbour"""
    W0 = np.zeros((len(V), share.shape[1])); W0[net.i] = share; f = fresh(V) * free; i = np.flatnonzero(f > 0); X, T = sf.near(V[i]); N = sf.at(X, T, WH); N /= N.sum(1, keepdims=True); W = W0.copy(); W[i] = W0[i] * (1 - f[i])[:, None] + N * f[i][:, None]
    new = Net.__new__(Net); new.u = V; new.F = net.F; new.body = net.body; new.lab = net.lab; new.build(net.F); C, S, _ = crest(); D = np.full(len(V), 9.)
    for sd in (1, -1): D = np.minimum(D, np.sqrt(((V[:, None] * (sd, 1, 1) - C[None, ::6]) ** 2).sum(2)).min(1))
    a = free & (V[:, 1] > 2.9) & (V[:, 2] > -1.9) & (f < .97); js = np.flatnonzero(W[new.grow(a, 1)].sum(0) > 1e-6); X = W[:, js]; near = np.flatnonzero(a)
    for _ in range(500): X[near] = new.even(X, a)
    W[:, js] = X; e = np.linalg.norm(V[net.e[:, 0]] - V[net.e[:, 1]], axis=1); jump = np.abs(W[net.e[:, 0]] - W[net.e[:, 1]]).sum(1) / 2; q = a[net.e].any(1); log.append(f'shares: evened over {len(near)} points; the greatest jump along an edge there {jump[q].max():.2f}, 99 % under {np.percentile(jump[q], 99):.2f}, before {np.percentile((np.abs(W0[net.e[:, 0]] - W0[net.e[:, 1]]).sum(1) / 2)[q], 99):.2f}'); return W, new, D


def ride(net, V):
    """Loose scales go with the skin under them"""
    loose = np.flatnonzero(~net.body); lab = net.lab[loose]; D = V - net.u; moved = net.body & (np.linalg.norm(D, axis=1) > 1e-4)
    if not len(loose) or not moved.any(): return V
    u, j = np.unique(lab, return_inverse=True); C = np.stack([np.bincount(j, net.u[loose, k]) for k in range(3)], 1) / np.bincount(j)[:, None]; b = np.flatnonzero(net.body); d = np.zeros((len(u), 3))
    for c in np.array_split(np.arange(len(u)), max(1, len(u) // 200)): q = ((C[c][:, None] - net.u[b][None]) ** 2).sum(2); k = np.argpartition(q, 6, axis=1)[:, :6]; w = 1 / (np.take_along_axis(q, k, 1) + 1e-4); d[c] = (D[b][k] * w[:, :, None]).sum(1) / w.sum(1, keepdims=True)
    gone = np.linalg.norm(d, axis=1) > .16; V = V.copy(); V[loose] += d[j]; Cn = C + d; N = normals(V, net.F)[b]; g = np.flatnonzero(gone)
    for x in g: y = ((V[b] - Cn[x]) ** 2).sum(1).argmin(); m = loose[j == x]; V[m] = V[b[y]] - N[y] * .14 + (V[m] - Cn[x]) * .4
    print('loose scales that ride along', len(u), 'of them laid under the skin', len(g)); return V


if __name__ == '__main__':
    import faulthandler, signal; faulthandler.register(signal.SIGUSR1)          # kill -USR1: where it is just now
    a = sys.argv[sys.argv.index('--') + 1:]; sf = Surface(a[0]); os.makedirs(a[2], exist_ok=True)
    for f in a[3:]:
        z = dict(np.load(f)); log = []; n = len(z['dragon_body.P']); parts = ('dragon_body', 'dragon_head'); P = np.vstack([z[p + '.P'] for p in parts]).astype(float); F = np.vstack([z['dragon_body.F'], z['dragon_head.F'] + n]).astype(int); J = np.vstack([z[p + '.J'] for p in parts]).astype(int); w = np.vstack([z[p + '.W'] for p in parts]).astype(float); w /= w.sum(1, keepdims=True); S = np.zeros((len(P), len(show.dragon().rig.names)), 'f4'); [np.add.at(S, (np.arange(len(P)), J[:, k]), w[:, k]) for k in range(J.shape[1])]
        net, V, free, pin, rows = wrap(P, F, sf, log, S); half = np.load(a[1])['W'][sf.keep]; names = list(show.dragon().rig.names); sw = [names.index(x[:-2] + '_R') if x.endswith('_L') else names.index(x[:-2] + '_L') if x.endswith('_R') else i for i, x in enumerate(names)]; WH = np.vstack([half, half[:, sw]]).astype(float); W, new, D = shares(net, V, free, rows, S, sf, WH, log); go = np.flatnonzero(free); Xn, Tn = sf.near(V[go], normals(V, net.F)[go]); NN = normals(V, net.F); NN[go] = sf.at(Xn, np.maximum(Tn, 0), sf.N); NN /= np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-9); V = ride(net, V); np.savez(os.path.join(a[2], os.path.basename(f)[:-4] + '-body.npz'), W=W.astype('f4'), N=NN.astype('f4'), far=D.astype('f4'), P=V[net.i][:n].astype('f4'), H=V[net.i][n:].astype('f4'), V=V, F=net.F, i=net.i, old=net.u, free=free, pin=pin, body=net.body, paths=np.concatenate([p for p, _ in rows]), at=np.concatenate([k for _, k in rows]), first=len(rows[0][0])); print('WRAPPED', os.path.basename(f), *log, sep='\n   ', flush=True)
