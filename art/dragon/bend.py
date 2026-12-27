# SPDX-License-Identifier: MIT
"""The last touches on a laid net. bend.py <net.npz> <old net.npz> <out.npz> [clips folder]
knees(): behind the knee the skin lies in a deep fold as long as she stands; in flight her leg is nearly straight and the fold would gape like a hole. The skin there gets shares that change evenly from thigh to shank and is laid smooth in standing and in flight at once.
iron(): the same for the few small spots where a triangle stands on edge in one of the poses.
cuffs(): the last corners of a coarsely netted hind toe sink into its claw, so that no jagged edge stands around it; on the coarser levels the toe is drawn out to the claw."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mesh, show

POSES = (('stand', 0, 1.5), ('glide', 60, 2.), ('dive', 60, 1.), ('harder_left', 205, 1.), ('walk', 189, 1.), ('lie', 0, .5), ('harder', 251, .7), ('leap_off', 78, .7), ('plunge', 156, .7))


def sm(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)


def dense(J, W, n): D = np.zeros((len(J), n)); [np.add.at(D, (np.arange(len(J)), J[:, c]), W[:, c]) for c in range(J.shape[1])]; return D / D.sum(1, keepdims=True)


class Skin:
    """One part with its corners joined; along the fold's edge the upper and the lower side stay two"""

    def __init__(s, q, rig, size, clips, part='dragon_body'):
        import scipy.sparse as sp
        from crash import rests
        s.q, s.part, s.rig, s.names = q, part, rig, list(rig.names); n = len(s.names); s.H = np.asarray(rig.head) * size; s.P = q[part + '.P'].astype(float); s.F = q[part + '.F']; w = mesh.weld(s.P); two = np.zeros(len(w), bool)
        if 'from.body' in q and part == 'dragon_body': f = q['from.body']; two[len(np.unique(f)):] = True
        _, first, w = np.unique(w * 2 + two, return_index=True, return_inverse=True); s.w = w.ravel(); s.m = m = len(first); s.X = s.P[first]; D = dense(q[part + '.J'].astype(int), q[part + '.W'].astype(float), n); s.W = np.zeros((m, n)); np.add.at(s.W, s.w, D); s.W /= s.W.sum(1, keepdims=True); s.G = s.w[s.F]; s.G = s.G[(s.G[:, 0] != s.G[:, 1]) & (s.G[:, 1] != s.G[:, 2]) & (s.G[:, 0] != s.G[:, 2])]
        e = np.sort(np.vstack([s.G[:, [0, 1]], s.G[:, [1, 2]], s.G[:, [2, 0]]]), 1); e, k = np.unique(e, axis=0, return_counts=True); lab = np.arange(m)
        while True:
            a = np.minimum(lab[e[:, 0]], lab[e[:, 1]]); new = lab.copy(); np.minimum.at(new, e[:, 0], a); np.minimum.at(new, e[:, 1], a); new = new[new]
            if (new == lab).all(): break
            lab = new
        s.lab = lab; s.main = lab == np.bincount(lab).argmax(); s.rim = np.zeros(m, bool); s.rim[e[k == 1]] = True; c = 1 / np.maximum(np.linalg.norm(s.X[e[:, 0]] - s.X[e[:, 1]], axis=1), .01); s.A = sp.coo_matrix((np.r_[c, c], (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (m, m)).tocsr(); s.deg = np.asarray(s.A.sum(1)).ravel(); s.poses = [(rests(np.load(f'{clips}/{c}.npz'), k), g) for c, k, g in POSES]; s.X0, s.W0 = s.X.copy(), s.W.copy()

    def grow(s, r, k):
        for _ in range(k): r = r | (s.A @ r.astype(float) > 0)
        return r

    def spots(s, R):
        """R falls into pieces: its corners, the piece of each, how big each piece is"""
        i = np.flatnonzero(R); lab = np.arange(s.m); A = s.A[i][:, i].tocoo()
        while True:
            new = lab.copy(); np.minimum.at(new, i[A.row], lab[i[A.col]])
            if (new == lab).all(): return i, lab[i], np.bincount(lab[i], minlength=s.m)
            lab = new

    def posed(s, k, i=slice(None)): (R, X), _ = s.poses[k]; W = s.W[i]; return np.einsum('kab,kb->ka', np.einsum('kj,jab->kab', W, R), s.X[i]) + W @ (X - np.einsum('jab,jb->ja', R, s.H))

    def even(s, R, hold=.02, shares=True, stand=None):
        """Shares and places of the corners R, so that they lie smooth in every pose at once; everything around them stays. hold: how firmly they keep their place at rest, or, with `stand`, the place they had when she stood"""
        import scipy.sparse as sp, scipy.sparse.linalg as la
        R = R & s.main & ~s.rim; i = np.flatnonzero(R); hold = np.broadcast_to(hold, s.m)[i]
        if not len(i): return
        if shares: o = np.flatnonzero(s.grow(R, 1) & ~R); L = (sp.diags(s.deg) - s.A).tocsr()[i]; W = la.splu(L[:, i].tocsc()).solve(-(L[:, o] @ s.W[o])); W = np.maximum(W, 0); s.W[i] = W / W.sum(1, keepdims=True)
        K = np.flatnonzero(s.grow(R, 2)); num = -np.ones(s.m, int); num[i] = np.arange(len(i)); r = np.flatnonzero(s.grow(R, 1) & ~s.rim); LL = (sp.identity(s.m) - sp.diags(1 / s.deg) @ s.A).tocsr()[r][:, K].tocoo(); rows, rhs = [], []; free = num[K] >= 0
        for (Rr, Xx), g in s.poses:
            M = np.einsum('kj,jab->kab', s.W[K], Rr); b = s.W[K] @ (Xx - np.einsum('jab,jb->ja', Rr, s.H)); con = np.where(free[:, None], b, np.einsum('kab,kb->ka', M, s.X[K]) + b); B = np.zeros((len(r), 3)); np.add.at(B, LL.row, -LL.data[:, None] * con[LL.col]); k = free[LL.col]; ro, co, da = LL.row[k], LL.col[k], LL.data[k]; one = np.ones((1, 3, 3), int); rr = (ro[:, None, None] * 3 + np.arange(3)[None, :, None]) * one; cc = (num[K[co]][:, None, None] * 3 + np.arange(3)[None, None, :]) * one; rows.append(sp.coo_matrix(((g * da[:, None, None] * M[co]).ravel(), (rr.ravel(), cc.ravel())), (len(r) * 3, len(i) * 3))); rhs.append(g * B.ravel())
        h = np.repeat(hold, 3); keep, y = sp.diags(h), h * s.X[i].ravel()
        if stand is not None: (Rr, Xx), _ = s.poses[0]; M = np.einsum('kj,jab->kab', s.W[i], Rr); b = s.W[i] @ (Xx - np.einsum('jab,jb->ja', Rr, s.H)); keep = sp.diags(h) @ sp.csr_matrix(sp.block_diag([sp.csr_matrix(x) for x in M])); y = h * (stand[i] - b).ravel()
        S = sp.vstack(rows + [keep]).tocsr(); y = np.concatenate(rhs + [y]); s.X[i] = la.splu((S.T @ S).tocsc()).solve(S.T @ y).reshape(-1, 3)

    def edgy(s, on, limit=.25):
        """Triangles that stand across the skin around them in some pose"""
        t = np.flatnonzero(on[s.G].any(1) & s.main[s.G[:, 0]]); G = s.G[t]; v = np.unique(s.G[s.grow(on, 3)[s.G].any(1)]); num = np.zeros(s.m, int); num[v] = np.arange(len(v)); A = s.A[v][:, v]; near = s.G[np.isin(s.G, v).all(1)]; bad = np.zeros(len(t), bool)
        for k in range(len(s.poses)):
            Y = s.posed(k, v); f = num[near]; c = np.cross(Y[f[:, 1]] - Y[f[:, 0]], Y[f[:, 2]] - Y[f[:, 0]]); N = np.zeros_like(Y); [np.add.at(N, f[:, j], c) for j in range(3)]; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
            for _ in range(2): N = N + A @ N / np.maximum(np.asarray(A.sum(1)), 1e-9); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
            f = num[G]; c = np.cross(Y[f[:, 1]] - Y[f[:, 0]], Y[f[:, 2]] - Y[f[:, 0]]); m = N[f].sum(1); bad |= (c * m).sum(1) < limit * np.linalg.norm(c, axis=1) * np.linalg.norm(m, axis=1)
        return G[bad]

    def close(s):
        """Loose scales ride along; then back into the file's corners"""
        import relay
        ch = (np.linalg.norm(s.X - s.X0, axis=1) > 1e-6) | (np.abs(s.W - s.W0).sum(1) > 1e-6); mv = np.flatnonzero(s.main & ch); q, part = s.q, s.part
        for t in np.unique(s.lab[~s.main]) if len(mv) else ():
            k = np.flatnonzero(s.lab == t); a = np.linalg.norm(s.X0[mv] - s.X0[k].mean(0), axis=1); j = a.argmin()
            if a[j] < .12 and len(k) < 400: s.X[k] += s.X[mv[j]] - s.X0[mv[j]]; s.W[k] = s.W[mv[j]]; ch[k] = True
        moved = ch[s.w]; P1 = s.P + (s.X - s.X0)[s.w]; F = s.F; near = moved.copy(); near[np.unique(F[moved[F].any(1)])] = True; N = q[part + '.N'].astype(float).copy(); N[near] = mesh.normals(P1, F, s.w)[near]; T = q[part + '.T'].astype(float).copy(); T[near] = relay.tangents(P1, F, q[part + '.uv'].astype(float), N, T)[near]; k, v, _ = mesh.four(s.W[s.w[moved]]); J, W = q[part + '.J'].copy(), q[part + '.W'].astype(float).copy(); W /= W.sum(1, keepdims=True); J[moved], W[moved] = k, v; q[part + '.P'], q[part + '.N'], q[part + '.T'], q[part + '.J'], q[part + '.W'] = P1.astype('f4'), N.astype('f4'), T.astype('f4'), J, W.astype('f4'); return moved


OLD, FIRM, FROM, WIDE = (float(x) for x in os.environ.get('KNEE', '1,1,.6,1.2').split(','))


def hollow(X, a, k, b):
    """1 on the side of the leg that faces into the bend a-k-b, 0 on the outer side"""
    u = lambda v: v / np.linalg.norm(v); a, b = a - k, b - k; bis = u(u(a) + u(b)); best = np.full(len(X), 1e9); c = np.zeros(len(X))
    for d in (a, b): t = np.clip((X - k) @ d / (d @ d), 0, 1.2); v = X - k - t[:, None] * d; l = np.linalg.norm(v, axis=1); n = u(bis - u(d) * (u(d) @ bis)); m = l < best; c[m] = (v[m] @ n) / np.maximum(l[m], 1e-9); best[m] = l[m]
    return sm((c + FROM) / WIDE)


def knees(s, log=print):
    outer = np.zeros(s.m, bool)
    for side, sg in (('L', 1), ('R', -1)):
        sh = s.names.index('lower_leg_' + side); knee = s.H[sh]; W, X = s.W, s.X; on = s.main & (X[:, 0] * sg > .2) & (X[:, 1] > knee[1] - .55); R = s.grow(on & (np.linalg.norm(X - knee, axis=1) < 1.25) & (W[:, sh] > .03) & (W[:, sh] < .95), 1); i, lab, c = s.spots(R); R[i] = lab == c.argmax(); near = s.main & ~s.rim & s.grow(R, 30) & ~R; i, lab, c = s.spots(near); R[i] = c[lab] < 250; was = X.copy(); W_ = W.copy(); Y = s.posed(0); front = 1 - hollow(X, s.H[s.names.index('thigh_' + side)], knee, s.H[s.names.index('hind_foot_' + side)])
        g = R.copy(); ring = np.zeros(s.m)
        for k in range(1, 5): h = s.grow(g, 1); ring[h & ~g] = k; g = h
        s.even(R, hold=.02 + .5 * front); X[:] = was; t = W[R, sh]; to = .35 * t + .65 * sm(t); W[R] *= ((1 - to) / np.maximum(1 - t, 1e-6))[:, None]; W[R, sh] = to; W[R] /= W[R].sum(1, keepdims=True); W[:] = W + (W_ - W) * OLD * front[:, None]; s.even(g & on & (front < .97), hold=.015 + np.maximum(FIRM * front, .4 * (ring / 4) ** 2), shares=False, stand=Y); d = np.linalg.norm(X - was, axis=1)[g]; log(f'knee {side}: {g.sum()} corners, moved {np.median(d):.3f} m, at most {d.max():.3f}'); outer |= (X[:, 0] * sg > 0) & (front > .5) & (np.linalg.norm(X - knee, axis=1) < 1.3)
    return outer


def iron(s, on, log=print, rounds=4, limit=.25, most=10 ** 6, wide=2):
    """Small spots only; a round that does not make it better is taken back"""
    b = s.edgy(on, limit); n = len(b); say = [str(n)]
    for r in range(rounds):
        R = np.zeros(s.m, bool); R[b] = True; R = s.grow(R, 1) & on; i, lab, c = s.spots(R); R[i] = c[lab] <= most; X, W = s.X.copy(), s.W.copy(); s.even(s.grow(R, wide - 1) & on, hold=.01); b = s.edgy(on, limit)
        if len(b) >= n: s.X[:], s.W[:] = X, W; break
        n = len(b); say.append(str(n))
        if not n: break
    log('ironed, triangles on edge: ' + ' > '.join(say))


def cuffs(q, s, log=print, stretch=False):
    X, D, names = s.X, s.W, s.names; C, cv, cj = q['dragon_horn.P'].astype(float), q['dragon_horn.uv'][:, 1], q['dragon_horn.J'][:, 0]; note = []
    for t in (1, 2, 3, 4):
        for side in 'LR':
            c = np.flatnonzero(cj == names.index(f'toe{t}_3_{side}'))
            if not len(c): continue          # the coarsest level has no claw there
            v = cv[c]; wide = lambda x: np.linalg.norm(x - x.mean(0), axis=1).mean(); g = np.unique(v.round(3)); mid = np.array([C[c[np.abs(v - x) < 1.5e-3]].mean(0) for x in g]); rad = np.array([wide(C[c[np.abs(v - x) < 1.5e-3]]) for x in g])
            if rad[0] < rad[-1]: mid, rad = mid[::-1], rad[::-1]
            ax = mid[min(2, len(mid) - 1)] - mid[0]; ax /= np.linalg.norm(ax); toe = D[:, [names.index(f'toe{t}_{i}_{side}') for i in (2, 3)]].sum(1); y = X - mid[0]; u = y @ ax; r = np.linalg.norm(y - u[:, None] * ax, axis=1); on = (toe > .35) & (u > -.75) & (r < .45) & s.main
            if not on.any(): continue
            tip = u[on].max()
            if stretch and tip < .08: X += (sm((u - (tip - .45)) / .45) * on * (.10 - tip))[:, None] * ax; note.append(f'toe{t}{side} drawn out {.10 - tip:.2f}'); u = (X - mid[0]) @ ax
            e = np.flatnonzero(on & (u > (.0 if stretch else .09)))
            if len(e) > 60: continue          # finely netted: closes round the claw by itself
            y = X[e] - mid[0]; ue = y @ ax; d = y - ue[:, None] * ax; rr = np.linalg.norm(d, axis=1); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))]; at = np.stack([np.interp(ue, l, mid[:, j]) for j in range(3)], 1); cr = .82 * np.interp(ue, l, rad); f = 1. if stretch else sm((ue - .08) / .08); X[e] = X[e] * (1 - np.reshape(f, (-1, 1))) + np.reshape(f, (-1, 1)) * (at + d / np.maximum(rr, 1e-6)[:, None] * np.minimum(rr, cr)[:, None]); note.append(f'toe{t}{side} {len(e)}')
    log('claw rims: ' + ', '.join(note))


def fresh(s, old):
    """The corners that are new since the old net"""
    P0 = np.unique(old[s.part + '.P'].astype('f4').round(5), axis=0); key = lambda a: np.ascontiguousarray(a.round(5).astype('f4')).view([('', 'f4')] * 3).ravel(); return ~np.isin(key(s.X.astype('f4')), key(P0))


SPOTS = eval(os.environ.get('SPOTS', '((0., 150, 3),)'))


def last(q, old, d, clips, log=print):
    s = Skin(q, d.rig, d.size, clips); on = fresh(s, old) & s.main; x, y, z = np.abs(s.X.T[0]), s.X.T[1], s.X.T[2]; groin = on & (y < 3.5) & (y > 2.2) & (x < 1.45) & (z > -1.9) & (z < 1.0); outer = knees(s, log); lim = float(os.environ.get('LIM', '.1')); iron(s, on & ~outer & (y < 3.6) & (z < -.3) & (z > -2.9) & (x > .3), log, limit=lim, wide=2); [s.even(on & (np.linalg.norm(s.X0 - np.array((g * 1.30, 3.80, .20)), axis=1) < .50), hold=.004) for g in (1, -1)]; iron(s, groin & ~outer, log, limit=lim, wide=3); [iron(s, groin & (x < 1.15), log, limit=l, most=m, wide=w) for l, m, w in SPOTS]; cuffs(q, s, log); log(f'{s.close().sum()} corners of the file moved'); return q


if __name__ == '__main__':
    q = dict(np.load(sys.argv[1], allow_pickle=True)); np.savez(sys.argv[3], **last(q, np.load(sys.argv[2]), show.dragon(), sys.argv[4] if len(sys.argv) > 4 else '../../../../out/dragon/keep/clips2'))
