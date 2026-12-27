# SPDX-License-Identifier: MIT
"""Small helpers for finished nets: one corner per place on the picture, directions, tangents, the four strongest joints. A piece is a dict: P, N, T, uv, J, W, F."""
import numpy as np
A = np.asarray
rows = lambda X: X / np.maximum(np.linalg.norm(X, axis=1, keepdims=True), 1e-12)


def normals(P, F, weld=None):
    """weld: number per corner; corners with the same number share one direction (seams)."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); g = np.arange(len(P)) if weld is None else weld; m = g.max() + 1; S = np.stack([sum(np.bincount(g[F[:, k]], n[:, j], m) for k in range(3)) for j in range(3)], 1); return rows(S[g])


def whole(N, T, F):
    """Normals and tangents without the few that came to nothing (two tiny faces back to back): such a point takes the mean of its neighbours. A direction of length 0 can show as a black dot in the game."""
    N, T = N.copy(), T.copy()
    for v in np.flatnonzero((np.linalg.norm(N, axis=1) < .5) | (np.linalg.norm(T[:, :3], axis=1) < .5)):
        near = np.setdiff1d(F[(F == v).any(1)], v)
        if np.linalg.norm(N[v]) < .5: n = N[near].sum(0); N[v] = n / np.linalg.norm(n)
        t = T[near, :3].sum(0); t = t - N[v] * (t @ N[v]); T[v, :3] = t / np.linalg.norm(t)
    return N, T


def weld(P, eps=1e-5): return np.unique(np.round(P / eps).astype(np.int64), axis=0, return_inverse=True)[1].ravel()


def corners(P, N, F, UV, *more):
    """From corners of triangles to corners of the file: split where the place on the picture or the turn of the tangent differs. -> piece without joints, and which old corner each one was"""
    e1, e2 = P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]; d1, d2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]; det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; sg = np.where(det < 0, -1., 1.); T = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * sg[:, None]
    key = np.c_[F.ravel(), np.round(UV.reshape(-1, 2) * 65536).astype(int), np.repeat(sg > 0, 3)]; _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); a = np.repeat(np.sqrt(np.abs(np.einsum('ij,ij->i', e1, e1) * np.einsum('ij,ij->i', e2, e2) - np.einsum('ij,ij->i', e1, e2) ** 2)), 3); tr = np.repeat(rows(T), 3, axis=0) * a[:, None]; TV = np.stack([np.bincount(inv, tr[:, j], len(first)) for j in range(3)], 1); vid = F.ravel()[first]; n = N[vid]; TV -= n * np.einsum('ij,ij->i', TV, n)[:, None]
    bad = np.linalg.norm(TV, axis=1) < 1e-9; TV[bad] = np.cross(n[bad], (.3, .5, .8)); return dict(P=P[vid].astype('f4'), N=n.astype('f4'), T=np.c_[rows(TV), np.repeat(sg, 3)[first]].astype('f4'), uv=UV.reshape(-1, 2)[first].astype('f4'), F=inv.reshape(-1, 3).astype('i4')), vid


def four(W):
    """Four strongest joints of every corner, sum one, in 255ths as the game keeps them; and the largest part that was dropped."""
    k = np.argpartition(-W, 3, axis=1)[:, :4]; w = np.take_along_axis(W, k, 1); o = np.argsort(-w, axis=1, kind='stable'); k, w = np.take_along_axis(k, o, 1), np.take_along_axis(w, o, 1); s = W.sum(1); lost = (1 - w.sum(1) / s).max(); return k, w / w.sum(1, keepdims=True), lost


def joined(L):
    """Several (P, uv, W, F) as one piece with directions and tangents."""
    o = np.cumsum([0] + [len(p[0]) for p in L]); P, uv, W, F = np.vstack([p[0] for p in L]), np.vstack([p[1] for p in L]), np.vstack([p[2] for p in L]), np.vstack([p[3] + a for p, a in zip(L, o)]); piece = np.repeat(np.arange(len(L)), np.diff(o)); g = weld(np.c_[P, piece * 1.]); N = normals(P, F, g); m, vid = corners(P, N, F, uv[F]); m['J'], m['W'], lost = four(W[vid]); return m, lost


def bent(m, B):
    """A piece in a pose. B: (joints, 3, 4), rest place -> posed place."""
    Q = np.einsum('pk,pkab->pab', m['W'], B[m['J']]); return np.einsum('pab,pb->pa', Q[:, :, :3], m['P']) + Q[:, :, 3], rows(np.einsum('pab,pb->pa', Q[:, :, :3], m['N']))
