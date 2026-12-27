# SPDX-License-Identifier: MIT
"""Puts a level together again after wrap.py: the body on its new places with its new shares, the wing's skin grown out of the fold (skinroot.py), the new claws on the toes, directions and tangents. relay.py <old lod*.npz> <wrapped *-body.npz> <finest old> <finest wrapped> <claws.npz or -> <out.npz>
Triangles, their number and their places in the pictures stay; only along the fold's edge a point becomes two, one for the upper and one for the lower side."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mesh, show, skinroot
from rig import unit

A = np.asarray; sm = skinroot.sm; two = ('dragon_body', 'dragon_head')


def dense(z, k, n):
    J, w = z[k + '.J'].astype(int), z[k + '.W'].astype(float); w = w / w.sum(1, keepdims=True); W = np.zeros((len(J), n)); [np.add.at(W, (np.arange(len(J)), J[:, c]), w[:, c]) for c in range(J.shape[1])]; return W


def spine(W, rig):
    """The shares along spine, tail and neck go to the joints next to their middle: they change evenly from corner to corner, and nothing jumps when only four joints are kept. Three joints with a soft course where there is room, two where the wing takes two places of the four"""
    n = list(rig.names); c = [i for i in reversed(range(len(n))) if n[i].startswith('tail_')] + [n.index('pelvis')] + [i for i, x in enumerate(n) if x.startswith(('spine_', 'neck_'))]; X = W.astype(float).copy(); w = X[:, c]; t = w.sum(1); r = np.flatnonzero(t > 1e-6); t = t[r]; m = (w[r] @ np.arange(len(c))) / t; Y = np.zeros_like(w)
    rest = np.delete(X[r], c, axis=1); second = -np.partition(-rest, 1, axis=1)[:, 1]; a = np.clip(second / .06, 0, 1); lo = np.minimum(m.astype(int), len(c) - 2); f = m - lo; np.add.at(Y, (r, lo), t * a * (1 - f)); np.add.at(Y, (r, lo + 1), t * a * f)
    k = np.clip(np.round(m).astype(int), 1, len(c) - 2); f = m - k; [np.add.at(Y, (r, k + j), t * (1 - a) * g) for j, g in ((-1, .5 * (.5 - f) ** 2), (0, .75 - f ** 2), (1, .5 * (.5 + f) ** 2))]; X[:, c] = Y; return X


def elbow(W, X, rig, size):
    """No share of the forearm on the upper arm's inner half and the flank: with a raised, bent wing that skin would be drawn after the elbow"""
    n = list(rig.names); H = np.asarray(rig.head) * size; W = W.copy()
    for s, sg in (('L', 1), ('R', -1)): a, f = n.index('wing_arm_' + s), n.index('wing_forearm_' + s); d = H[f] - H[a]; t = (X - H[a]) @ d / (d @ d); m = X[:, 0] * sg > 0; off = W[m, f] * (1 - sm((t[m] - .50) / .40)); W[m, f] -= off; W[m, a] += off
    return W


def nearest(P, Q, k=1):
    out = np.zeros((len(P), k), int); D = np.zeros((len(P), k))
    for c in np.array_split(np.arange(len(P)), max(1, len(P) // 500)): d = ((P[c][:, None] - Q[None]) ** 2).sum(2); i = np.argpartition(d, min(k, d.shape[1] - 1), axis=1)[:, :k]; out[c] = i; D[c] = np.take_along_axis(d, i, 1)
    return out, D


def tangents(P, F, uv, N, T0):
    """Along the picture's x, for the new shape; the turn (w) stays"""
    a, b = P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]; c, d = uv[F[:, 1]] - uv[F[:, 0]], uv[F[:, 2]] - uv[F[:, 0]]; det = c[:, 0] * d[:, 1] - d[:, 0] * c[:, 1]; t = (a * d[:, 1:] - b * c[:, 1:]) * np.where(det < 0, -1., 1.)[:, None]; t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12); ar = np.linalg.norm(np.cross(a, b), axis=1)[:, None]; S = np.stack([np.bincount(F.ravel(), np.repeat((t * ar)[:, j], 3), len(P)) for j in range(3)], 1); S -= N * (S * N).sum(1, keepdims=True); l = np.linalg.norm(S, axis=1); ok = l > 1e-9; T = T0.copy(); T[ok, :3] = S[ok] / l[ok, None]; bad = ~ok; T[bad, :3] = T0[bad, :3] - N[bad] * (T0[bad, :3] * N[bad]).sum(1, keepdims=True); return T


def claws(z, z0, C, rig):
    """The hind claws take the shape of the new ones: same points and picture, each at its place along and around. C: the new claws as hind.py wrote them (rings x sides, then the tip)"""
    P, uv, F, J = z['dragon_horn.P'].astype(float).copy(), z['dragon_horn.uv'], z['dragon_horn.F'], z['dragon_horn.J'][:, 0].astype(int); P0, uv0, J0 = z0['dragon_horn.P'].astype(float), z0['dragon_horn.uv'], z0['dragon_horn.J'][:, 0].astype(int); ch = np.zeros(len(P), bool); lab = piece(mesh.weld(P)[F], len(P))[mesh.weld(P)]; lab0 = piece(mesh.weld(P0)[z0['dragon_horn.F']], len(P0))[mesh.weld(P0)]
    for t in (1, 2, 3, 4):
        N = C['P'][C['on'] == f'toe{t}_3_L'].astype(float); SI = 28; R = (len(N) - 1) // SI; G = N[:R * SI].reshape(R, SI, 3); mid = G.mean(1); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.vstack([mid, N[-1:]]), axis=0), axis=1))]; l /= l[-1]; ax = np.gradient(mid, axis=0); ax /= np.linalg.norm(ax, axis=1, keepdims=True); sd = np.cross((0, 1, 0), ax); sd /= np.linalg.norm(sd, axis=1, keepdims=True); up = np.cross(ax, sd); q = G - mid[:, None]; a = np.arctan2((q * up[:, None]).sum(2), (q * sd[:, None]).sum(2))
        for s, sg in (('L', 1), ('R', -1)):
            j = rig.i(f'toe{t}_3_{s}'); i = np.flatnonzero(J == j); i0 = np.flatnonzero(J0 == j)
            if not len(i): continue
            k0 = np.bincount(lab0[i0]).argmax(); i0 = i0[lab0[i0] == k0]; i = i[lab[i] == np.bincount(lab[i]).argmax()]; u0, v0 = uv0[i0].T; lo, hi = v0.min(), v0.max(); X = P0[i0] * (sg, 1, 1); ends = X[np.abs(v0 - lo) < 1e-4].mean(0), X[np.abs(v0 - hi) < 1e-4].mean(0); flip = np.linalg.norm(X[np.abs(v0 - lo) < 1e-4] - ends[0], axis=1).mean() < np.linalg.norm(X[np.abs(v0 - hi) < 1e-4] - ends[1], axis=1).mean(); lo, hi = (hi, lo) if flip else (lo, hi)
            ring = np.flatnonzero(np.abs(v0 - np.unique(v0.round(3))[1 if not flip else -2]) < 2e-3); c = X[ring].mean(0); d = unit(X[np.abs(v0 - hi) < 1e-4].mean(0) - X[np.abs(v0 - lo) < 1e-4].mean(0)); s0 = unit(np.cross((0, 1, 0), d)); p0 = np.cross(d, s0); fr = (u0[ring] - u0.min()) / (u0.max() - u0.min()) * 2 * np.pi; an = np.arctan2((X[ring] - c) @ p0, (X[ring] - c) @ s0); best = max(((np.abs(np.exp(1j * (an - h * fr)).mean()), h, np.angle(np.exp(1j * (an - h * fr)).mean())) for h in (1, -1)))
            T = np.clip((uv[i, 1] - lo) / (hi - lo), 0, 1); phi = best[1] * (uv[i, 0] - u0.min()) / (u0.max() - u0.min()) * 2 * np.pi + best[2]; out = np.zeros((len(i), 3))
            for n, (x, f) in enumerate(zip(T, phi)):
                k = min(np.searchsorted(l, x, 'right') - 1, R - 1); w = (x - l[k]) / max(l[k + 1] - l[k], 1e-9)
                def on(r):
                    if r >= R: return N[-1]
                    e = np.angle(np.exp(1j * (a[r] - f))); o = np.argsort(e); e = e[o]; g = G[r][o]; e = np.r_[e[-1] - 2 * np.pi, e, e[0] + 2 * np.pi]; g = np.vstack([g[-1:], g, g[:1]]); return A([np.interp(0, e, g[:, m]) for m in range(3)])
                out[n] = on(k) * (1 - w) + on(k + 1) * w
            P[i] = out * (sg, 1, 1); ch[i] = True
    N1 = mesh.normals(P, F, mesh.weld(P)); N0 = mesh.normals(z['dragon_horn.P'].astype(float), F, mesh.weld(z['dragon_horn.P'])); N = z['dragon_horn.N'].astype(float).copy(); N[ch] = N1[ch] * np.where((N0[ch] * N[ch]).sum(1, keepdims=True) < 0, -1, 1); T = z['dragon_horn.T'].astype(float).copy(); T[ch] = tangents(P, F, uv.astype(float), N, T)[ch]; return P.astype('f4'), N.astype('f4'), T.astype('f4'), ch


def sit(PW, WW, X, N, W, n):
    """The last word on the wing's root: along the whole of it the skin's edge lies on the body (a finger deep) and hangs on exactly what the body hangs on there, its hidden end goes with it. Outwards both fade out by column OUT, towards the wrist by row 20"""
    PW, WW = PW.copy(), WW.copy(); J, V, _ = mesh.four(W); W4 = np.zeros_like(W); np.put_along_axis(W4, J.astype(int), V, 1); b = sm((np.arange(skinroot.NU) - 20) / 4.)[:, None]; a = sm((np.arange(skinroot.NV) - skinroot.OUT) / (skinroot.EDGE - skinroot.OUT))[None, :, None]; o_ = skinroot.FIRST; m = skinroot.NU * skinroot.NV; E = skinroot.EDGE
    for side in (0, 1):
        o = o_ + side * skinroot.SIDE; G = PW[o:o + m].reshape(skinroot.NU, skinroot.NV, 3); g = WW[o:o + m].reshape(skinroot.NU, skinroot.NV, n); i, d = nearest(G[:, E], X, 1); i, d = i[:, 0], np.sqrt(d[:, 0]); mv = (X[i] - N[i] * .015 - G[:, E]) * b * sm((d - .015) / .03)[:, None]
        for _ in range(2): mv[1:-1] = .25 * mv[:-2] + .5 * mv[1:-1] + .25 * mv[2:]
        G += mv[:, None] * a; i, d = nearest(G[:, E], X, 4); h = 1 / (d + 1e-4); h /= h.sum(1, keepdims=True); new = (W4[i] * h[:, :, None]).sum(1); g += (new - g[:, E])[:, None] * a * b[:, None]; c = sm((np.arange(skinroot.NU) - 26.) / 3)[:, None, None]; H_ = G[:, E + 1:].reshape(-1, 3); i, d = nearest(H_, X, 4); h = 1 / (d + 1e-4); h /= h.sum(1, keepdims=True); own = (W4[i] * h[:, :, None]).sum(1).reshape(skinroot.NU, -1, n); g[:, E + 1:] = g[:, E + 1:] * (1 - b[:, None]) + (own * (1 - c) + new[:, None] * c) * b[:, None]; g[:] = np.maximum(g, 0); g /= g.sum(2, keepdims=True)
    return PW, WW


def settle(PW, X, N):
    """Where the skin runs into the upper arm, its edge lies on the arm (a finger deep) instead of floating beside it; towards the wrist this fades out"""
    PW = PW.copy(); b = sm((np.arange(skinroot.NU) - 20) / 4.)[:, None]; a = sm((np.arange(skinroot.NV) - skinroot.OUT) / (skinroot.EDGE - skinroot.OUT))[None, :, None]; E = skinroot.EDGE; m = skinroot.NU * skinroot.NV
    for side in (0, 1):
        o = skinroot.FIRST + side * skinroot.SIDE; G = PW[o:o + m].reshape(skinroot.NU, skinroot.NV, 3); i, d = nearest(G[:, E], X, 1); i, d = i[:, 0], np.sqrt(d[:, 0]); mv = (X[i] - N[i] * .015 - G[:, E]) * b * sm((d - .015) / .03)[:, None]
        for _ in range(2): mv[1:-1] = .25 * mv[:-2] + .5 * mv[1:-1] + .25 * mv[2:]
        G += mv[:, None] * a; i, _ = nearest(G[:, E], X, 6); q = N[i].mean(1); q /= np.linalg.norm(q, axis=1, keepdims=True); c = (sm((np.arange(skinroot.NU) - 20) / 3.) * (1 - sm((np.arange(skinroot.NU) - 28) / 3.)))[:, None]
        for j in range(E + 1, skinroot.NV): G[:, j] = G[:, j] * (1 - c) + (G[:, E] - q * .05 * (j - E)) * c          # its hidden end just under the arm's surface
    return PW


def few(W):
    """Four joints for every corner without a jump: the fifth largest share is taken off all of them, so a joint that drops out does so at nothing"""
    k = np.maximum(W, 0); f = -np.partition(-k, 4, axis=1)[:, 4:5]; k = np.maximum(k - f, 0); return k / k.sum(1, keepdims=True)


def spread(w, Wb, change, PW, WW, rig, reach=float(os.environ.get('REACH', '.8')), firm=float(os.environ.get('FIRM', '.1'))):
    """The body around the wing's root: on the fold's edge it moves exactly as the wing's skin does, farther than `reach` as it did, and in between the shares change as evenly over the surface as they can (smallest bend, by least squares), above and below the fold each for itself"""
    import scipy.sparse as sp, scipy.sparse.linalg as la
    V, F, n = w['V'].astype(float), w['F'], Wb.shape[1]; k = len(V); body = w['body']; F = F[body[F].all(1)]; e = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); g = 1 / np.maximum(np.linalg.norm(V[e[:, 0]] - V[e[:, 1]], axis=1), 1e-3); A_ = sp.coo_matrix((np.r_[g, g], (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (k, k)).tocsr(); deg = np.maximum(A(A_.sum(1)).ravel(), 1e-9); L = (sp.identity(k) - sp.diags(1 / deg) @ A_).tocsr()
    Wb = Wb.copy(); d = np.full(k, 9.); pinned = np.zeros(k, bool); soft = np.zeros(k); to = np.zeros_like(Wb); f = int(w['first']); E, NU, NV = skinroot.EDGE, skinroot.NU, skinroot.NV
    for side, sl in ((0, slice(0, f)), (1, slice(f, None))):
        o = skinroot.FIRST + side * skinroot.SIDE; G = PW[o:o + NU * NV].reshape(NU, NV, 3)[:, E]; g = WW[o:o + NU * NV].reshape(NU, NV, n)[:, E]; u = np.linspace(22, NU - 1, 300); C = np.stack([np.interp(u, np.arange(NU), G[:, j]) for j in range(3)], 1); q = np.flatnonzero(body & (np.linalg.norm(V - G[36], axis=1) < 4)); i, dd = nearest(V[q], C, 1); dd = np.sqrt(dd[:, 0]); r = u[i[:, 0]]; d[q] = np.minimum(d[q], dd)
        fu, fv = np.linspace(24, NU - 1, 4 * (NU - 25) + 1), np.linspace(16, NV - 1, 4 * (NV - 17) + 1); mix = lambda Q: (lambda R_: (lambda c0, c: R_[:, c0] * (1 - c)[None, :, None] + R_[:, c0 + 1] * c[None, :, None])(np.minimum(fv.astype(int), NV - 2), fv - np.minimum(fv.astype(int), NV - 2)))((lambda r0, c: Q[r0] * (1 - c)[:, None, None] + Q[r0 + 1] * c[:, None, None])(np.minimum(fu.astype(int), NU - 2), fu - np.minimum(fu.astype(int), NU - 2)))
        S3, Sw = mix(PW[o:o + NU * NV].reshape(NU, NV, 3)).reshape(-1, 3), mix(WW[o:o + NU * NV].reshape(NU, NV, n)).reshape(-1, n); p = w['paths'][sl][w['pin'][w['paths'][sl]]]; i, dd = nearest(V[p], S3, 3); h = 1 / (np.sqrt(dd) + 2e-3) ** 2; h /= h.sum(1, keepdims=True); pinned[p] = True; Wb[p] = few(spine((Sw[i] * h[:, :, None]).sum(1), rig)); print('edge', side, 'from the skin at most %.3f m' % np.sqrt(dd[:, 0]).max())          # the fold's edge moves as the nearest place of the skin does
    R = change & body & (d < reach) & ~pinned; i = np.flatnonzero(R); near = R.copy(); near[e[R[e[:, 1]], 0]] = True; near[e[R[e[:, 0]], 1]] = True; r = np.flatnonzero(near & ~pinned & body); o = np.flatnonzero(~R); Lr = L[r]; Li, Lo = Lr[:, i], Lr[:, o]; lam = firm * sm(d[i] / reach) ** 4 + 1e-7; s_ = soft[i] * .3
    S = (Li.T @ Li + sp.diags(lam + s_)).tocsc(); X = la.splu(S).solve(lam[:, None] * Wb[i] + s_[:, None] * to[i] - Li.T @ (Lo @ Wb[o])); X = np.maximum(X, 0); Wb[i] = X / X.sum(1, keepdims=True); Wb[i] = few(spine(Wb[i], rig)); return Wb, WW, R


def ridge(z, w, claws_, z0, dr, out, high=float(os.environ.get('HIGH', '.6')), wide=float(os.environ.get('BROAD', '.9'))):
    """The new body with the wing's skin as it always was: where the clay has a thin fold along the flank, the body gets a soft, full ridge instead (at most about `high` metres above the old body), and the skin runs into it. No seam on the surface, so nothing can open in a hard pose"""
    rig = dr.rig; n = len(rig.names); V, Vo, F, I, body = w['V'].astype(float), w['old'].astype(float), w['F'], w['i'], w['body']; E = skinroot.lines()[1]; E = np.vstack([E[26:], E[26:] * (-1, 1, 1)]); _, d = nearest(V, E, 1); _, d2 = nearest(Vo, E, 1); g = 1 - sm((np.sqrt(np.minimum(d, d2))[:, 0] - .15) / (wide - .15)); g[~body] = 0
    D = V - Vo; l = np.linalg.norm(D, axis=1); k = 1 / np.sqrt(1 + (l / high) ** 2); k = 1 - g * (1 - k); seat = np.linalg.norm(Vo - (0, 5.801, 3.331), axis=1); calm = sm((seat - 1.75) / .7); X = Vo + D * (k * calm)[:, None]; e = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); e = e[body[e].all(1)]
    for _ in range(int(os.environ.get('CALM', 12))):          # the clay's sharp edge is gone from the places, so it goes from the net too
        S = np.zeros_like(X); c = np.zeros(len(X)); [(np.add.at(S, e[:, a], X[e[:, 1 - a]]), np.add.at(c, e[:, a], 1)) for a in (0, 1)]; X += ((S / np.maximum(c, 1)[:, None]) - X) * (.6 * g * calm * (l > 1e-4))[:, None]
    ids0 = np.zeros(len(V), int); ids0[I] = np.arange(len(I)); W0 = np.vstack([dense(z, p, n) for p in two])[ids0]; W1 = elbow(spine(np.maximum(w['W'].astype(float), 0), rig), X, rig, dr.size); r = np.clip(np.linalg.norm(X - Vo, axis=1) / np.maximum(l, 1e-6), 0, 1)[:, None]; r = np.minimum(np.where(g[:, None] > 0, r, 1), calm[:, None]); Wb = few(W1 * r + W0 * (1 - r)); change = ((l > 1e-5) | w['free']) & body & (calm > 0)
    q = {k: v for k, v in z.items()}; nb = len(z['dragon_body.P']); N1 = mesh.normals(X, F)
    for part in two:
        ids = I[:nb] if part == 'dragon_body' else I[nb:]; ch = change[ids]; P = X[ids]; N = z[part + '.N'].astype(float).copy(); a = w['N'][ids].astype(float); b = N1[ids]; t = np.maximum(g, 1 - calm)[ids][:, None]; m = a * (1 - t) + b * np.sign((a * b).sum(1, keepdims=True) + 1e-9) * t; m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9); N[ch] = m[ch]; kk, v, _ = mesh.four(np.maximum(Wb[ids], 0)); J, Wn = z[part + '.J'].copy(), z[part + '.W'].astype(float).copy(); Wn /= Wn.sum(1, keepdims=True); J[ch], Wn[ch] = kk[ch], v[ch]; T = z[part + '.T'].astype(float).copy(); Fp = z[part + '.F']
        if part == 'dragon_body':          # loose scales ride on what is next to them, moved with it
            ls = np.flatnonzero(~body[ids]); lab, inv = np.unique(piece(Fp, len(ids))[ls], return_inverse=True); c = np.stack([np.bincount(inv, Vo[ids[ls]][:, j]) for j in range(3)], 1) / np.bincount(inv)[:, None]; bb = np.flatnonzero(body); k2, _ = nearest(c, Vo[bb], 1); k2 = bb[k2[:, 0]]; near_ = g[k2] > .02; mv = near_[inv]; P[ls[mv]] = Vo[ids[ls[mv]]] + (X - Vo)[k2[inv[mv]]]; dn = N1[k2] * np.sign((N1[k2] * w['N'][k2]).sum(1, keepdims=True) + 1e-9); size_ = np.zeros(len(lab)); np.maximum.at(size_, inv, np.linalg.norm(Vo[ids[ls]] - c[inv], axis=1)); bb2 = bb[g[bb] > 0]; ring = np.flatnonzero(near_[inv]); k4, _ = nearest(P[ls[ring]], X[bb2], 1); k4 = bb2[k4[:, 0]]; N_ = N1[k4] * np.sign((N1[k4] * w['N'][k4]).sum(1, keepdims=True) + 1e-9); k5, _ = nearest(Vo[ids[ls[ring]]], Vo[bb2], 1); k5 = bb2[k5[:, 0]]; No = mesh.normals(Vo, F)[k5]; No = No * np.sign((No * w['N'][k5]).sum(1, keepdims=True) + 1e-9); hn, ho = np.full(len(lab), -9.), np.full(len(lab), -9.); np.maximum.at(hn, inv[ring], ((P[ls[ring]] - X[k4]) * N_).sum(1)); np.maximum.at(ho, inv[ring], ((Vo[ids[ls[ring]]] - Vo[k5]) * No).sum(1)); sink = near_ & ((np.linalg.norm((X - Vo)[k2], axis=1) > .06) | (hn > ho + .025)); low_ = X[k2] - dn * (.05 + size_[:, None]); mv = sink[inv]; P[ls[mv]] = low_[inv[mv]] + (Vo[ids[ls[mv]]] - c[inv[mv]]) * .35; sunk = int(sink.sum()); far_ = (np.linalg.norm((X - Vo)[k2], axis=1) > .03) & change[k2]; mv = far_[inv]; k3, v3, _ = mesh.four(np.maximum(Wb[k2], 0)); J[ls[mv]], Wn[ls[mv]] = k3[inv[mv]], v3[inv[mv]]
        q[part + '.P'] = P.astype('f4'); T[ch] = tangents(P, Fp, z[part + '.uv'].astype(float), N, T)[ch]; q[part + '.N'], q[part + '.T'], q[part + '.J'], q[part + '.W'] = N.astype('f4'), T.astype('f4'), J, Wn.astype('f4')
    note = [f'ridge: {(g * (l > 1e-4) > .02).sum()} corners, at most {np.linalg.norm(X - Vo, axis=1)[g > .5].max():.2f} m above the old body; {sunk} loose scales sunk under it']
    if claws_ != '-': q['dragon_horn.P'], q['dragon_horn.N'], q['dragon_horn.T'], c = claws(z, z0, np.load(claws_, allow_pickle=True), rig); note.append(f'{c.sum()} points of the hind claws')
    q['from.body'] = np.arange(nb); np.savez(out, **{k: v for k, v in q.items() if k != 'skin'}); print(os.path.basename(out), '; '.join(note), '; triangles', sum(len(v) for k, v in q.items() if k.endswith('.F')), 'as before' if all(len(q[k]) == len(z[k]) for k in z if k.endswith('.F')) else 'CHANGED')


def main(old, laid, old0, laid0, claws_, out):
    dr = show.dragon(); rig = dr.rig; n = len(rig.names); z, w, z0, w0 = (dict(np.load(f, allow_pickle=True)) for f in (old, laid, old0, laid0)); note = []
    # the finest skin first: where the fold's edge really lies, and what the body hangs on there
    V, W, body = w0['V'].astype(float), w0['W'].astype(float), np.flatnonzero(w0['body']); W = elbow(W, V, rig, dr.size); B, C, on = skinroot.lines(); K = np.interp(np.arange(skinroot.NU), skinroot.ROWS, skinroot.KNOTS); first = int(w0['first']); p, at = w0['paths'][:first], w0['at'][:first]; m = w0['pin'][p]; edge = C.copy(); q = (K >= at[m].min()) & (K <= at[m].max()); edge[q] = np.stack([np.interp(K[q], at[m], V[p[m], j]) for j in range(3)], 1)
    def hangs(X): i, d = nearest(X, V[body], 8); g = 1 / (d + 1e-3); g /= g.sum(1, keepdims=True); return (W[body][i] * g[:, :, None]).sum(1)
    if os.environ.get('LEAD', 'ridge') == 'ridge': return ridge(z, w, claws_, z0, dr, out)
    P0 = z0['dragon_wing.P'].astype(float); PW = skinroot.places(P0, edge); deep = PW.copy(); o = skinroot.FIRST; m = skinroot.NU * skinroot.NV; B_ = skinroot.lines()[0]; h_ = skinroot.lines()[2][:, None]
    for side, sg in ((0, 1), (1, -1)): i = o + side * skinroot.SIDE + np.arange(skinroot.NU) * skinroot.NV + skinroot.NV - 1; deep[i] = P0[i] * (1 - h_) + B_ * (sg, 1, 1) * h_
    WW = skinroot.weights(dense(z0, 'dragon_wing', n), hangs, rig, deep); r = np.abs(WW - dense(z0, 'dragon_wing', n)).sum(1) > 1e-3; WW[r] = spine(WW[r], rig); j = np.arange(len(WW)) % skinroot.SIDE - skinroot.FIRST; j = np.where((j >= 0) & (j < skinroot.NU * skinroot.NV), j % skinroot.NV, 0); a = sm((j - skinroot.OUT + 3.) / (skinroot.EDGE - skinroot.OUT)); a[2 * skinroot.SIDE:] = 0; WW = WW + (elbow(WW, PW, rig, dr.size) - WW) * (a * r)[:, None]
    held = skinroot.lines()[2][:, None, None]
    for side in (0, 1): o = side * skinroot.SIDE + skinroot.FIRST; g = WW[o:o + skinroot.NU * skinroot.NV].reshape(skinroot.NU, skinroot.NV, n); g[:, skinroot.EDGE + 1:] = g[:, skinroot.EDGE + 1:] * (1 - held) + g[:, skinroot.EDGE:skinroot.EDGE + 1] * held          # the hidden end goes with the edge
    if os.environ.get('LEAD', 'skin') == 'skin':          # the skin moves as it always did, the body's fold follows it
        WW = dense(z0, 'dragon_wing', n)
        for side in (0, 1): o = side * skinroot.SIDE + skinroot.FIRST; g = WW[o:o + skinroot.NU * skinroot.NV].reshape(skinroot.NU, skinroot.NV, n); g += skinroot.soft(g[:, skinroot.EDGE])[:, None] * sm((np.arange(skinroot.NV) - skinroot.OUT + 3) / (skinroot.EDGE - skinroot.OUT + 3.))[None, :, None]; g[:] = np.maximum(g, 0); g /= g.sum(2, keepdims=True); h_ = held; g += (spine(g.reshape(-1, n), rig).reshape(g.shape) - g) * sm((np.arange(skinroot.NV) - skinroot.OUT) / (skinroot.EDGE - skinroot.OUT))[None, :, None]; c_ = np.ix_(range(18, skinroot.NU), range(skinroot.OUT - 2, skinroot.NV)); v_ = g[c_]; g[c_] = few(spine(v_.reshape(-1, n), rig)).reshape(v_.shape); g[:, skinroot.EDGE + 1:] = g[:, skinroot.EDGE + 1:] * (1 - h_) + g[:, skinroot.EDGE:skinroot.EDGE + 1] * h_
    # the body: the fold's edge moves exactly as the skin does there, and the fold in between
    Vb, Wb, far = w['V'].astype(float), w['W'].astype(float).copy(), w['far'].astype(float); o = skinroot.FIRST; row = WW[o:o + skinroot.NU * skinroot.NV].reshape(skinroot.NU, skinroot.NV, n)[:, skinroot.EDGE]; names = list(rig.names); sw = [names.index(x[:-2] + '_R') if x.endswith('_L') else names.index(x[:-2] + '_L') if x.endswith('_R') else i for i, x in enumerate(names)]
    if os.environ.get('LEAD', 'skin') != 'skin':
        act = np.flatnonzero(w['free'] & w['body'] & (far < .55) & (Vb[:, 2] < .6)); rr = np.flatnonzero(on > .5); L = edge[rr]; side = np.sign(Vb[act, 0]); X = Vb[act] * np.c_[side, np.ones(len(act)), np.ones(len(act))]; i, d = nearest(X, L, 2); i, d = np.take_along_axis(i, np.argsort(d, 1), 1), np.sort(d, 1); g = sm(1 - np.sqrt(d[:, 0]) / .50) * on[rr[i[:, 0]]]; h = 1 / (np.sqrt(d) + 1e-3) ** 2; h /= h.sum(1, keepdims=True); to = (row[rr[i]] * h[:, :, None]).sum(1); to = np.where(side[:, None] > 0, to, to[:, sw]); Wb[act] = Wb[act] * (1 - g[:, None]) + to * g[:, None]
    # directions: of the clay; on the fold's edge two of them
    q = {k: v for k, v in z.items()}; nb = len(z['dragon_body.P']); I = w['i']; moved = np.linalg.norm(w['V'] - w['old'], axis=1) > 1e-5; change = (moved | w['free']) & w['body']; Wb[change] = elbow(spine(np.maximum(Wb[change], 0), rig), Vb[change], rig, dr.size)
    if os.environ.get('LEAD', 'skin') == 'skin': Wb, WW, R = spread(w, Wb, change, PW, WW, rig); lost = mesh.four(Wb[R])[2]; note.append(f'{R.sum()} corners around the root spread evenly, at most {lost:.2f} of a share dropped')
    else: PW, WW = sit(PW, WW, Vb[w['body']], w['N'][w['body']].astype(float), Wb[w['body']], n)
    for part in two:
        ids = I[:nb] if part == 'dragon_body' else I[nb:]; ch = change[ids]; q[part + '.P'] = w['V'][ids].astype('f4'); N = z[part + '.N'].astype(float).copy(); N[ch] = w['N'][ids][ch]; k, v, _ = mesh.four(np.maximum(Wb[ids], 0)); J, Wn = z[part + '.J'].copy(), z[part + '.W'].astype(float).copy(); Wn /= Wn.sum(1, keepdims=True); J[ch], Wn[ch] = k[ch], v[ch]; F = z[part + '.F'].copy(); uv = z[part + '.uv']; T = z[part + '.T'].astype(float).copy()
        if part == 'dragon_body':          # loose scales take the shares they had: they ride on what is next to them
            ls = np.flatnonzero(~w['body'][ids]); mv = ls[np.linalg.norm(w['V'][ids[ls]] - w['old'][ids[ls]], axis=1) > .03]
            if len(mv):
                bb = np.flatnonzero(w['body'] & change); lab, inv = np.unique(piece(F, len(ids))[mv], return_inverse=True); c = np.stack([np.bincount(inv, q[part + '.P'][mv][:, j]) for j in range(3)], 1) / np.bincount(inv)[:, None]; k2, _ = nearest(c, Vb[bb], 1); kk, vv, _ = mesh.four(Wb[bb[k2[:, 0]]]); J[mv], Wn[mv] = kk[inv], vv[inv]
            pin = np.zeros(len(Vb), bool); pin[w['paths']] = w['pin'][w['paths']]; X = q[part + '.P'].astype(float); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); up = fn[:, 1] > 0; e = pin[ids]; low = np.unique(F[~up][e[F[~up]]]); high = np.unique(F[up][e[F[up]]]); both = np.intersect1d(low, high); num = np.arange(len(ids)); num[both] = len(ids) + np.arange(len(both)); F[~up] = num[F[~up]]; dup = lambda a: np.concatenate([a, a[both]]); q[part + '.P'], N, J, Wn, uv, T = (dup(a) for a in (q[part + '.P'], N, J, Wn, uv, T)); ch = dup(ch); fN = mesh.normals(q[part + '.P'].astype(float), F); at_ = np.r_[np.flatnonzero(e), len(ids) + np.arange(len(both))]; N[at_] = fN[at_]; note.append(f'{len(both)} points of the edge doubled')
        Nl = np.linalg.norm(N, axis=1, keepdims=True); N = N / np.maximum(Nl, 1e-9); T2 = tangents(q[part + '.P'].astype(float), F, uv.astype(float), N, T); T[ch] = T2[ch]
        q[part + '.N'], q[part + '.T'], q[part + '.uv'], q[part + '.J'], q[part + '.W'], q[part + '.F'] = N.astype('f4'), T.astype('f4'), uv, J, Wn.astype('f4'), F
    # the wing's skin: every level takes the finest one's change at the nearest place
    P = z['dragon_wing.P'].astype(float); i, d = nearest(P, P0, 1); D = (PW - P0)[i[:, 0]]; q['dragon_wing.P'] = (P + D).astype('f4'); ch = np.linalg.norm(D, axis=1) > 1e-4; ch |= (np.abs(WW - dense(z0, 'dragon_wing', n)).sum(1) > 1e-3)[i[:, 0]]; k, v, _ = mesh.four(WW[i[:, 0]]); J, Wn = z['dragon_wing.J'].copy(), z['dragon_wing.W'].astype(float).copy(); Wn /= Wn.sum(1, keepdims=True); J[ch], Wn[ch] = k[ch], v[ch]; q['dragon_wing.J'], q['dragon_wing.W'] = J, Wn.astype('f4'); F = z['dragon_wing.F']; w1 = mesh.weld(q['dragon_wing.P']); n1 = mesh.normals(q['dragon_wing.P'].astype(float), F, w1); n0 = mesh.normals(P, F, mesh.weld(z['dragon_wing.P'])); N = z['dragon_wing.N'].astype(float).copy(); N[ch] = n1[ch] * np.sign((n0[ch] * N[ch]).sum(1, keepdims=True)); q['dragon_wing.N'] = N.astype('f4'); T = z['dragon_wing.T'].astype(float).copy(); T[ch] = tangents(q['dragon_wing.P'].astype(float), F, z['dragon_wing.uv'].astype(float), N, T)[ch]; q['dragon_wing.T'] = T.astype('f4'); note.append(f'{ch.sum()} points of the wing skin led to the fold')
    if claws_ != '-': q['dragon_horn.P'], q['dragon_horn.N'], q['dragon_horn.T'], c = claws(z, z0, np.load(claws_, allow_pickle=True), rig); note.append(f'{c.sum()} points of the hind claws')
    q['from.body'] = np.r_[np.arange(nb), both]; np.savez(out, **{k: v for k, v in q.items() if k != 'skin'}); print(os.path.basename(out), '; '.join(note), '; triangles', sum(len(v) for k, v in q.items() if k.endswith('.F')), 'as before' if all(len(q[k]) == len(z[k]) for k in z if k.endswith('.F')) else 'CHANGED')


def piece(F, n):
    lab = np.arange(n)
    while True:
        m = lab[F].min(1); new = lab.copy(); [np.minimum.at(new, F[:, k], m) for k in range(3)]; new = new[new]
        if (new == lab).all(): return lab
        lab = new


def places(uv, uvT, old, P0, F0):
    """Where the corners of a coarse net lie on the finest one: both have the same places in the pictures. -> triangle, shares, how far off"""
    T, B, D = np.zeros(len(uv), int), np.zeros((len(uv), 3)), np.zeros(len(uv)); lo, hi = uvT.min(1), uvT.max(1); C = P0[F0]
    for i, q in enumerate(uv):
        for r in (2e-3, 1e-2, 4e-2, 2.):
            t = np.flatnonzero((lo - r <= q).all(1) & (hi + r >= q).all(1))
            if len(t): break
        a, b, c = uvT[t, 0], uvT[t, 1], uvT[t, 2]; d = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1]); d = np.where(abs(d) < 1e-14, 1e-14, d); v = ((q[0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (q[1] - a[:, 1])) / d; w = ((b[:, 0] - a[:, 0]) * (q[1] - a[:, 1]) - (q[0] - a[:, 0]) * (b[:, 1] - a[:, 1])) / d
        k = np.clip(np.c_[1 - v - w, v, w], 0, 1); k /= k.sum(1, keepdims=True); at = (C[t] * k[:, :, None]).sum(1); off = np.linalg.norm((uvT[t] * k[:, :, None]).sum(1) - q, axis=1); e = np.linalg.norm(at - old[i], axis=1) + off * 40; j = e.argmin(); T[i], B[i], D[i] = t[j], k[j], np.linalg.norm(at[j] - old[i])
    return T, B, D


def steady(P, S, W, z0, w, n):
    """A corner of a coarser level must lie on the new skin as closely as it lay on the old one. Where the way found through the pictures leads off it (their seams), the way of the nearest corner in space is taken, if that is the better one. P the old places, S how far each goes, W its shares"""
    from scipy.spatial import cKDTree
    m = min(len(z0['dragon_body.P']), len(w['dragon_body.P'])); A0 = np.vstack([z0['dragon_body.P'][:m], z0['dragon_head.P']]).astype(float); A1 = np.vstack([w['dragon_body.P'][:m], w['dragon_head.P']]).astype(float); W1 = np.vstack([dense(w, 'dragon_body', n)[:m], dense(w, 'dragon_head', n)]); new = cKDTree(A1); d, i = cKDTree(A0).query(P, k=3); h = 1 / (d + 1e-3) ** 2; h /= h.sum(1, keepdims=True); S2 = ((A1 - A0)[i] * h[:, :, None]).sum(1); W2 = (W1[i] * h[:, :, None]).sum(1); a, b = new.query(P + S)[0], new.query(P + S2)[0]; far = (a > d[:, 0] + .025) & (b < a - .01); S, W = S.copy(), W.copy(); S[far], W[far] = S2[far], W2[far]
    return S, W, int(far.sum())


def coarse(old, old0, new0, claws_, out):
    """A coarser level: every corner goes where its place on the finest net went"""
    rig = show.dragon().rig; n = len(rig.names); z, z0, w = (dict(np.load(f, allow_pickle=True)) for f in (old, old0, new0)); q = {k: v for k, v in z.items()}; note = []
    got = {}
    for part in two:
        P, uv = z[part + '.P'].astype(float), z[part + '.uv'].astype(float); F0, F1 = z0[part + '.F'], w[part + '.F']; T, B, D = places(uv, z0[part + '.uv'].astype(float)[F0], P, z0[part + '.P'].astype(float), F0); mixed = lambda x, f: (x[f[T]] * B[:, :, None]).sum(1); got[part] = [mixed(w[part + '.P'].astype(float), F1) - mixed(z0[part + '.P'].astype(float), F0), mixed(dense(z0, part, n), F0), mixed(dense(w, part, n), F1), mixed(w[part + '.N'].astype(float), F1), D]
    # corners that lay on each other (the pictures' seams, the neck's ring) go to one place; the one that was found best counts most
    P = np.vstack([z[p + '.P'] for p in two]).astype(float); one = mesh.weld(P); D = np.r_[got[two[0]][4], got[two[1]][4]]; g = 1 / (D + 2e-3) ** 2; tot = np.bincount(one, g, len(P)); same = lambda x: np.stack([np.bincount(one, g * x[:, c], len(P)) for c in range(x.shape[1])], 1)[one] / tot[one][:, None]; S, W0, W1 = (same(np.vstack([got[p][k] for p in two])) for k in range(3)); S, W1, k_ = steady(P, S, W1, z0, w, n); note.append(f'{k_} corners taken the nearest way'); ch = (np.linalg.norm(S, axis=1) > 1e-4) | (np.abs(W1 - W0).sum(1) > 1e-3); nb = len(z[two[0] + '.P']); FF = np.vstack([z[two[0] + '.F'], z[two[1] + '.F'] + nb]); X = P + np.where(ch[:, None], S, 0); own = mesh.normals(X, FF, one)
    for part, r in ((two[0], slice(0, nb)), (two[1], slice(nb, None))):
        c, x, F, uv = ch[r], X[r], z[part + '.F'], z[part + '.uv'].astype(float); q[part + '.P'] = x.astype('f4'); N = z[part + '.N'].astype(float).copy(); m = got[part][3]; m = m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9) * .6 + own[r] * .4; N[c] = m[c] / np.maximum(np.linalg.norm(m[c], axis=1, keepdims=True), 1e-9); q[part + '.N'] = N.astype('f4'); t = z[part + '.T'].astype(float).copy(); t[c] = tangents(x, F, uv, N, t)[c]; q[part + '.T'] = t.astype('f4')
        k, v, _ = mesh.four(np.maximum(W1[r], 0)); J, Wn = z[part + '.J'].copy(), z[part + '.W'].astype(float).copy(); Wn /= Wn.sum(1, keepdims=True); J[c], Wn[c] = k[c], v[c]; q[part + '.J'], q[part + '.W'] = J, Wn.astype('f4'); D = got[part][4]; note.append(f'{part[7:]}: {c.sum()} of {len(c)} corners carried, places off by {np.percentile(D, 99) * 1000:.0f} mm at most in 99 %, worst {D.max() * 1000:.0f}')
    P, P0 = z['dragon_wing.P'].astype(float), z0['dragon_wing.P'].astype(float); i, _ = nearest(P, P0, 1); i = i[:, 0]; D = (w['dragon_wing.P'] - P0)[i]; q['dragon_wing.P'] = (P + D).astype('f4'); W1 = dense(w, 'dragon_wing', n); ch = (np.linalg.norm(D, axis=1) > 1e-4) | (np.abs(W1 - dense(z0, 'dragon_wing', n)).sum(1) > 1e-3)[i]; k, v, _ = mesh.four(W1[i]); J, Wn = z['dragon_wing.J'].copy(), z['dragon_wing.W'].astype(float).copy(); Wn /= Wn.sum(1, keepdims=True); J[ch], Wn[ch] = k[ch], v[ch]; q['dragon_wing.J'], q['dragon_wing.W'] = J, Wn.astype('f4'); X = q['dragon_wing.P'].astype(float); F = z['dragon_wing.F']; n1, n0 = mesh.normals(X, F, mesh.weld(X)), mesh.normals(P, F, mesh.weld(P)); N = z['dragon_wing.N'].astype(float).copy(); N[ch] = n1[ch] * np.where((n0[ch] * N[ch]).sum(1, keepdims=True) < 0, -1, 1); q['dragon_wing.N'] = N.astype('f4'); T = z['dragon_wing.T'].astype(float).copy(); T[ch] = tangents(X, F, z['dragon_wing.uv'].astype(float), N, T)[ch]; q['dragon_wing.T'] = T.astype('f4')
    if claws_ != '-': q['dragon_horn.P'], q['dragon_horn.N'], q['dragon_horn.T'], c = claws(z, z0, np.load(claws_, allow_pickle=True), rig); note.append(f'{c.sum()} points of the hind claws')
    np.savez(out, **{k: v for k, v in q.items() if k != 'skin'}); print(os.path.basename(out), '; '.join(note), '; triangles', sum(len(v) for k, v in q.items() if k.endswith('.F')))


if __name__ == '__main__': coarse(*sys.argv[2:7]) if sys.argv[1] == 'coarse' else main(*sys.argv[1:7])
