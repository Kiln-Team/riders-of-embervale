# SPDX-License-Identifier: MIT
"""Where a laid net is tangled: cut the spot out along a line that lies right, spread it flat, spread the same piece of the new skin flat inside the same circle, and carry every point over. Two flat pieces with the same rim always fit onto each other, so nothing can lie on its back afterwards."""
import heapq, time
import os, sys
import numpy as np
if os.environ.get('SCIPY'): sys.path.append(os.environ['SCIPY'])          # Blender has none of its own
try: import scipy.sparse as sp, scipy.sparse.linalg as spl
except ImportError: sp = None

A = np.asarray


def solve(n, e, w, fixed, X, tol=1e-9, most=6000):
    """Every free point becomes the weighted mean of its neighbours"""
    if sp is not None:
        a, b = e.T; m = ~fixed; no = np.cumsum(m) - 1; D = np.bincount(a, w, n) + np.bincount(b, w, n); r, c, v = np.r_[a, b], np.r_[b, a], np.r_[w, w]; k = m[r] & m[c]; M = sp.csc_matrix((np.r_[-v[k], D[m]], (np.r_[no[r[k]], no[np.flatnonzero(m)]], np.r_[no[c[k]], no[np.flatnonzero(m)]])), shape=(m.sum(), m.sum())); k = m[r] & ~m[c]; R = np.stack([np.bincount(no[r[k]], v[k] * X[c[k], j], m.sum()) for j in range(X.shape[1])], 1); X = X.copy()
        if m.any(): X[m] = spl.splu(M).solve(R)
        return X
    # without scipy: conjugate gradients
    a, b = e.T; D = np.bincount(a, w, n) + np.bincount(b, w, n); m = ~fixed; mul = lambda x: np.stack([D * x[:, k] - np.bincount(a, w * x[b, k], n) - np.bincount(b, w * x[a, k], n) for k in range(x.shape[1])], 1); X = X.copy(); X[m] = 0; r = -mul(X); r[fixed] = 0; Di = 1 / np.maximum(D, 1e-12)[:, None]; z = r * Di; p = z.copy(); rz = (r * z).sum(0); r0 = np.sqrt((r * r).sum(0)) + 1e-30
    for _ in range(most):
        q = mul(p); q[fixed] = 0; al = rz / np.maximum((p * q).sum(0), 1e-300); X += al * p; r -= al * q
        if (np.sqrt((r * r).sum(0)) < tol * r0).all(): break
        z = r * Di; rn = (r * z).sum(0); p = z + rn / np.maximum(rz, 1e-300) * p; rz = rn
    return X


def loops(F):
    """Rims of a piece, each walked the way its triangles turn; None where it only hangs together in a point"""
    E = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); have = set(map(tuple, E.tolist())); rim = [(a, b) for a, b in have if (b, a) not in have]; nx = {}
    for a, b in rim:
        if a in nx: return None, a
        nx[a] = b
    out = []
    while nx:
        a, b = nx.popitem(); L = [a]
        while b != a:
            L.append(b)
            if b not in nx: return None, b
            b = nx.pop(b)
        out.append(L)
    return out, None


def cut(F, n, path):
    """Slits a net along a row of edges: what lies on the right of it gets corners of its own. -> triangles, whom the new corners stand for, {old: new}"""
    F = F.copy(); at = {p: i for i, p in enumerate(path)}; on = np.flatnonzero(np.isin(F, path).any(1)); wall = {(min(a, b), max(a, b)) for a, b in zip(path[:-1], path[1:])}; way = set(zip(path[:-1], path[1:])); new, of = {}, []
    for p in path[1:-1]:
        fan = [t for t in on if p in F0(F, t, new)]; side = {}; T = {t: F0(F, t, new) for t in fan}
        for t in fan:
            a, b, c = T[t]
            for x, y in ((a, b), (b, c), (c, a)):
                if p in (x, y) and (x, y) in way: side[t] = 0
                if p in (x, y) and (y, x) in way: side.setdefault(t, 1)
        st = list(side)
        while st:
            t = st.pop()
            for q in fan:
                if q in side: continue
                c = set(T[t]) & set(T[q])
                if len(c) == 2 and tuple(sorted(c)) not in wall: side[q] = side[t]; st.append(q)
        new[p] = n + len(of); of.append(p)
        for t in fan:
            if side.get(t) == 1: F[t][F[t] == p] = new[p]
    return F, of, new


def F0(F, t, new):
    back = {v: k for k, v in new.items()}; return [back.get(int(x), int(x)) for x in F[t]]


class Skin:
    """The new surface as a net to walk on"""
    def __init__(s, P, F):
        # both halves are one at the middle line
        k = np.round(P, 5); u, i = np.unique(k, axis=0, return_inverse=True); i = i.ravel(); f = i[F]; ok = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2]); s.F = f[ok]; s.P = np.zeros((len(u), 3)); s.P[i] = P; s.link(); s.gate = {}

    def link(s):
        s.of = {}
        for t, (a, b, c) in enumerate(s.F.tolist()): s.of[(a, b)] = t; s.of[(b, c)] = t; s.of[(c, a)] = t
        s.nb = {}
        for a, b in s.of: s.nb.setdefault(a, set()).add(b); s.nb.setdefault(b, set()).add(a)
        s.used = np.zeros(len(s.P), bool); s.used[s.F.ravel()] = True

    def slit(s, R, p, new):
        """Slits the skin where the net is slit: R the places of the net's row p, new its corners on the right"""
        near = np.flatnonzero(s.used & (s.P > R.min(0) - .3).all(1) & (s.P < R.max(0) + .3).all(1)); S = [int(near[((s.P[near] - r) ** 2).sum(1).argmin()]) for r in R]; path = [S[0]]
        for k in S[1:]:
            if k in path: continue
            w = s.walk(path[-1], k, set(path), 9.); path += w[1:] if w else []
        s.F, of, n2 = cut(s.F, len(s.P), path); s.P = np.vstack([s.P, s.P[of]]); s.link(); Q = s.P[path]; s.used[path] = False; s.used[list(n2.values())] = False
        for i, (x, r) in enumerate(zip(p, R)):
            j = int(((Q - r) ** 2).sum(1).argmin()); j = min(max(j, 1), len(path) - 2) if x in new else j; s.gate[x] = path[j]
            if x in new: s.gate[new[x]] = n2[path[j]]

    def walk(s, a, b, taken, far):
        """The shortest way along edges, searched towards its end"""
        if a == b: return [a]
        P = s.P; gx, gy, gz = P[b].tolist(); D = {a: 0.}; prev = {}; Q = [(0., a)]; done = set(); lo, hi = np.minimum(P[a], P[b]) - .12 - far * .15, np.maximum(P[a], P[b]) + .12 + far * .15; (lx, ly, lz), (hx, hy, hz) = lo.tolist(), hi.tolist()
        while Q:
            _, x = heapq.heappop(Q)
            if x == b:
                p = [b]
                while p[-1] != a: p.append(prev[p[-1]])
                return p[::-1]
            if x in done: continue
            done.add(x); l = D[x]; px, py, pz = P[x].tolist()
            for y in s.nb[x]:
                if y in done or (y in taken and y != b): continue
                qx, qy, qz = P[y].tolist()
                if not (lx < qx < hx and ly < qy < hy and lz < qz < hz): continue
                w = l + ((px - qx) ** 2 + (py - qy) ** 2 + (pz - qz) ** 2) ** .5; h = w + ((gx - qx) ** 2 + (gy - qy) ** 2 + (gz - qz) ** 2) ** .5
                if h < far and w < D.get(y, 1e9): D[y] = w; prev[y] = x; heapq.heappush(Q, (h, y))
        return None


def place(q, U, F):
    """Triangle and shares of flat places q in the flat net U"""
    a, b, c = U[F[:, 0]], U[F[:, 1]], U[F[:, 2]]; d = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1]); d = np.where(np.abs(d) < 1e-300, 1e-300, d); T = np.zeros(len(q), int); B = np.zeros((len(q), 3))
    for i in np.array_split(np.arange(len(q)), max(1, len(q) * len(F) // 4000000 + 1)):
        x, y = q[i, 0][:, None], q[i, 1][:, None]; v = ((x - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (y - a[:, 1])) / d; w = ((b[:, 0] - a[:, 0]) * (y - a[:, 1]) - (x - a[:, 0]) * (b[:, 1] - a[:, 1])) / d; m = np.minimum(np.minimum(v, w), 1 - v - w); t = m.argmax(1); T[i] = t; k = np.arange(len(i)); v, w = np.clip(v[k, t], 0, 1), np.clip(w[k, t], 0, 1); g = np.maximum(v + w, 1); v, w = v / g, w / g; B[i] = np.c_[1 - v - w, v, w]
    return T, B


def flat(P, F, L, at):
    """Spread inside a circle: rim L at the places `at` (0 ... 1 round it)"""
    v, f = np.unique(F, return_inverse=True); f = f.reshape(-1, 3); n = len(v); e = np.sort(np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1); X = P[v]; w = []
    for a, b, c in ((0, 1, 2), (1, 2, 0), (2, 0, 1)): x, y = X[f[:, a]] - X[f[:, c]], X[f[:, b]] - X[f[:, c]]; w.append((x * y).sum(1) / np.maximum(np.linalg.norm(np.cross(x, y), axis=1), 1e-12) / 2)
    e, j = np.unique(e, axis=0, return_inverse=True); w = np.clip(np.bincount(j.ravel(), np.concatenate(w)), .05, 5.); U = np.zeros((n, 2)); fx = np.zeros(n, bool); i = np.searchsorted(v, L); fx[i] = True; U[i] = np.c_[np.cos(2 * np.pi * at), np.sin(2 * np.pi * at)]; return v, f, solve(n, e, w, fx, U)


def carry(sk, V, u, F, most=9.):
    """F: the piece's triangles (one rim). -> its inner points and their new places, or why not"""
    L, pinch = loops(F)
    if L is None or len(L) != 1: return None, 'rims'
    L = L[0]; n = len(np.unique(F)); e = len(np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0))
    if n - e + len(F) != 1: return None, 'no disk'
    R = V[L]; size = np.linalg.norm(np.roll(R, -1, 0) - R, axis=1); lo, hi = R.min(0) - .3, R.max(0) + .3; near = np.flatnonzero(sk.used & (sk.P > lo).all(1) & (sk.P < hi).all(1))
    if not len(near): return None, 'nothing there'
    S = [sk.gate[x] if x in sk.gate else int(near[((sk.P[near] - r) ** 2).sum(1).argmin()]) for x, r in zip(L, R)]; keep = [0]
    for k in range(1, len(S)):
        if S[k] != S[keep[-1]]: keep.append(k)
    if len(keep) > 1 and S[keep[-1]] == S[keep[0]]: keep.pop()
    if len(keep) < 4 or len({S[k] for k in keep}) < len(keep): 
        seen = {}; kk = []
        for k in keep:
            if S[k] in seen: continue
            seen[S[k]] = 1; kk.append(k)
        keep = kk
        if len(keep) < 4: return None, 'rim too short'
    cum = np.r_[0, np.cumsum(size)]; at = cum[:-1] / cum[-1]; way, wt = [], []
    for j, k in enumerate(keep):
        k2 = keep[(j + 1) % len(keep)]; a, b = S[k], S[k2]; d = np.linalg.norm(sk.P[a] - sk.P[b]); p = sk.walk(a, b, (), d * 2 + .15)
        if p is None: return None, 'no way'
        l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(sk.P[p], axis=0), axis=1))]; t0, t1 = at[k], at[k2] if k2 > k else at[k2] + 1; way += p[:-1]; wt += (t0 + (t1 - t0) * l[:-1] / max(l[-1], 1e-9)).tolist()
    # where the rim meets itself, the smaller loop falls away
    path, pt, seen = [], [], {}; half = len(way) / 2
    for x, t in zip(way, wt):
        if x in seen:
            i = seen[x]
            if len(path) - i > half: path, pt = path[i:], pt[i:]; seen = {y: q for q, y in enumerate(path)}; continue
            for y in path[i + 1:]: del seen[y]
            path, pt = path[:i + 1], pt[:i + 1]; continue
        seen[x] = len(path); path.append(x); pt.append(t)
    if len(path) < 6: return None, 'rim too short'
    m = len(path); wall = {(path[i], path[(i + 1) % m]) for i in range(m)}; back = {(b, a) for a, b in wall}; st = [sk.of[e_] for e_ in wall if e_ in sk.of]; got = set(st); size_ = len(F); area = 0
    while st:
        a, b, c = sk.F[st.pop()].tolist()
        for x, y in ((a, b), (b, c), (c, a)):
            if (x, y) in wall: continue
            t = sk.of.get((y, x))
            if t is not None and t not in got: got.add(t); st.append(t)
        if len(got) > 60000: return None, 'runs out'
    if any(sk.of.get(e_) in got for e_ in back): return None, 'both sides'
    G = sk.F[sorted(got)]; L2, _ = loops(G); n2 = len(np.unique(G)); e2 = len(np.unique(np.sort(np.vstack([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]]), 1), axis=0))
    if L2 is None or len(L2) != 1 or n2 - e2 + len(G) != 1: return None, 'new skin is no disk there'
    v, f, U = flat(u, F, A(L), at); v2, f2, U2 = flat(sk.P, G, A(path), A(pt) % 1); inner = ~np.isin(v, L)
    if not inner.any(): return None, 'nothing inside'
    T, B = place(U[inner], U2, f2); return (v[inner], (sk.P[v2][f2[T]] * B[:, :, None]).sum(1)), 'carried'


def mend(net, V, sf, free, folds, wrong, log, rounds=10, off=None):
    """folds: rows of points that no piece may cross"""
    F, sk, n = net.F, Skin(sf.P, sf.F), len(V); F0_ = F; of = np.arange(n)
    for p in folds: p = [int(x) for x in p]; F, o, new = cut(F, len(of), p); of = np.r_[of, o].astype(int); sk.slit(V[p], p, new)
    u = net.u[of]; E = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); own = np.tile(np.arange(len(F)), 3); o = np.lexsort(E.T[::-1]); E, own = E[o], own[o]; two = (E[1:] == E[:-1]).all(1); pairs = np.c_[own[:-1][two], own[1:][two]]; ok = free[F0_].any(1); nb = [[] for _ in range(len(F))]
    for a, b in pairs.tolist():
        if ok[a] and ok[b]: nb[a].append(b); nb[b].append(a)
    fm = np.flatnonzero(ok); vf = {}
    for t in fm: [vf.setdefault(x, []).append(t) for x in F[t].tolist()]
    def grow(q, k):
        q = set(q); rim = q
        for _ in range(k): rim = {y for x in rim for y in nb[x]} - q; q |= rim
        return q
    def whole(q):
        """No holes, no places that hang together in one point only"""
        for _ in range(60):
            L, pinch = loops(F[sorted(q)])
            if L is None: more = {t for t in vf.get(pinch, ()) if ok[t]} - q; q |= more; 
            if L is None and not more: return None
            if L is None: continue
            if len(L) <= 1: return q
            size = [np.linalg.norm(np.diff(V[of[l + l[:1]]], axis=0), axis=1).sum() for l in L]; big = int(np.argmax(size)); done = False
            for i, l in enumerate(L):
                if i == big: continue
                edge = set(zip(l, l[1:] + l[:1])); st = [t for x in l for t in vf.get(x, ()) if t not in q]; add = set(st)
                while st and len(add) < 4000:
                    for y in nb[st.pop()]:
                        if y not in q and y not in add: add.add(y); st.append(y)
                if add and len(add) < 4000: q |= add; done = True
            if not done: return None
        return None
    sizes = ((9, 14, 20, 28), (5, 7, 11, 17), (2, 3, 4, 36)); lo = 0; t0 = time.time()
    for r in range(rounds):
        bad, _, _ = wrong(net, V, sf, fm); b = set(fm[bad].tolist()); last = len(b); note = {}
        if not b or time.time() - t0 > 240: break
        left = set(b); done = 0; tell = []
        while left:
            s = left.pop(); comp = grow([s], 2); st = list(comp & left)
            while st: x = st.pop(); left.discard(x); more = grow([x], 2); st += [y for y in more & left if y not in comp]; comp |= more
            best = None; says = []
            feet = V[F0_[sorted(comp & b)]][:, :, 1].mean() < 1.45          # there with the smallest piece that will do, so that the toes keep their points
            for k in (((1, 2, 3, 4), (3, 4, 5, 7), (5, 7, 9, 12), (9, 13, 18, 26))[min(r // 2, 3)] if feet else sizes[lo]):
                q = whole(grow(comp, k))
                if q is None: note['no piece'] = note.get('no piece', 0) + 1; says.append('-'); continue
                q = A(sorted(q)); got, why = carry(sk, V[of], u, F[q]); note[why] = note.get(why, 0) + 1; says.append(why)
                if got is None: continue
                W = V.copy(); W[of[got[0]]] = got[1]; n0, n1 = (int(wrong(net, X, sf, q)[0].sum()) for X in (V, W))
                if n1 < n0 and (best is None or n1 < best[0]): best = (n1, got[1], of[got[0]], q)
                if n1 == 0: break
            tell.append((V[F0_[sorted(comp & b)]].mean((0, 1)).round(2).tolist(), len(comp & b), says, best[0] if best else None))
            if best: V = V.copy(); V[best[2]] = best[1]; done += 1; left -= set(best[3].tolist())
        print(f'  {time.time() - t0:.0f} s round', r, 'of', last, 'wrong;', done, 'spots, rings', sizes[lo], note, flush=True)
        if r == rounds - 1 or (lo == len(sizes) - 1 and not done): [print('     ', *x, flush=True) for x in sorted(tell, key=lambda x: -x[1])[:16]]
        if done < 3 and r > 5 or (done < 3 and lo + 1 < len(sizes)):
            if lo + 1 >= len(sizes) and not done: break
            lo = min(lo + 1, len(sizes) - 1)
    F = F0_
    bad, _, _ = wrong(net, V, sf, fm); c = V[F[fm[bad]]].mean(1); log.append(f'mended: {bad.sum()} of {len(fm)} triangles still wrong' + (f', at {c[::max(1, len(c) // 8)].round(2).tolist()}' if len(c) else '')); return V
