# SPDX-License-Identifier: MIT
"""The skins of the wings and of the tail vane: nets at rest, weights, and where their own joints go in a pose."""
import numpy as np
import bones
from bones import SKINS, edge_cut
from rig import A, unit, curve
from shape import SPINE, TAIL

GRID = [(49, 13), (49, 13), (49, 13), (61, 25), (33, 9)]; VANE = (13, 7); ARMS = ['wing_arm_L', 'wing_forearm_L', 'wing_hand_L']; fing = lambda k: ['wing_hand_L'] + [f'wing_finger{k + 1}_{j}_L' for j in (1, 2, 3, 4)]
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); at80 = lambda C, t: np.stack([np.interp(t, np.arange(80), C[:, k]) for k in range(C.shape[1])], -1)


def edge_weights(c):
    """Weights along the two lines of every panel."""
    r = c.rig; E = r.edges; F = [c.hang(E[k][0], fing(k)) for k in (0, 1, 2, 3)]; back = E[3][1]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(back, axis=0), axis=1))]; j = int(np.linalg.norm(back - (r.at('wing_arm_L') + r.at('wing_forearm_L')) * .5, axis=1).argmin()); g = sm(s[j] + .30, s[j] + 1.05, s)[:, None]; h = sm(-2.2, -2.7, back[:, 2])[:, None]; B = c.hang(back, ARMS) * (1 - g) + (c.hang(back, SPINE) * (1 - h) + c.hang(back, TAIL[:4]) * h) * g
    lead, free = E[4]; u = np.linspace(0, 1, 80)[:, None]; g = sm(.0, .30, u); L = c.hang(lead, ['spine_005']) * (1 - g) + c.hang(lead, ARMS) * g; J = ['spine_005'] + [n for k, *_, n in SKINS if k == 4] + ['wing_hand_L']; W = np.zeros((80, len(r.names))); W[:, [r.i(n) for n in J]] = np.stack([np.interp(u[:, 0], np.linspace(0, 1, len(J)), h) for h in np.eye(len(J))], 1); return [(F[0], F[1]), (F[1], F[2]), (F[2], F[3]), (F[3], B), (L, W)]


def panels(c, sc, fine=1, seed=3):
    """Left wing at rest: list of (places, weights, triangles, u, v, panel)."""
    r, E, EW, out = c.rig, c.rig.edges, edge_weights(c), []; n = len(r.names); rng = np.random.default_rng(seed)
    for k, (nu, nv) in enumerate(GRID):
        nu, nv = (nu - 1) * fine + 1, (nv - 1) * fine + 1
        u, v = np.meshgrid(np.linspace(.015 if k < 4 else 0, 1, nu), np.linspace(0, 1, nv), indexing='ij'); ph = rng.uniform(0, 6, 4); rag = (.006 * np.sin(v * 23 + ph[0]) + .004 * np.sin(v * 41 + ph[1]) + .010 * np.sin(v * 9 + ph[2])) * np.clip(4 * v * (1 - v), 0, 1) ** .5 * (k < 4) * u ** 4; t = np.clip(u * (edge_cut(k, v, sc) + rag), 0, 1) * 79
        a, b = E[k]; pa, pb = at80(a, t), at80(b, t); P = pa * (1 - v[..., None]) + pb * v[..., None]; w = np.linalg.norm(pa - pb, axis=-1); bow = 4 * v * (1 - v); P[..., 1] += (.045 if k < 3 else .030) * w * bow * u ** .5 if k < 4 else .02 * bow
        Wa, Wb = at80(EW[k][0], t), at80(EW[k][1], t); W = Wa * (1 - v[..., None]) + Wb * v[..., None]; K = [(uu, vv, r.i(nm)) for kk, uu, vv, nm in SKINS if kk == k < 4]; g = sm(.05, .32, u) if k < 4 else 0 * u; lo, hi = (min(q[1] for q in K), max(q[1] for q in K)) if K else (.5, .5); f = np.where(v < lo, v / lo, np.where(v > hi, (1 - v) / (1 - hi), 1.)); f = .5 * f + .5 * sm(0, 1, f); m, g = (g * f)[..., None], g[..., None]; near = np.where(v[..., None] < .5 * (lo + hi), Wa, Wb); W = W * (1 - g) + near * g; S = np.zeros((nu, nv, n)); us = sorted({q[0] for q in K}); vs = sorted({q[1] for q in K})
        hat = lambda x, xs, i: np.interp(x, xs, np.eye(len(xs))[i])
        for uu, vv, j in K: S[..., j] += hat(u, us, us.index(uu)) * hat(v, vs, vs.index(vv))
        W = W * (1 - m) + S * m; I = np.arange(nu * nv).reshape(nu, nv); q0, q1, q2, q3 = I[:-1, :-1].ravel(), I[1:, :-1].ravel(), I[1:, 1:].ravel(), I[:-1, 1:].ravel(); flip = (np.arange(len(q0)) + np.arange(len(q0)) // (nv - 1)) % 2 == 0; F = np.vstack([np.where(flip[:, None], np.c_[q0, q1, q2], np.c_[q0, q1, q3]), np.where(flip[:, None], np.c_[q0, q2, q3], np.c_[q1, q2, q3])])
        if k == 4: F = F[:, ::-1]
        out.append((P.reshape(-1, 3), W.reshape(-1, n), F, u.ravel(), v.ravel(), k))
    return out


def vane(c):
    """The left half of the tail's rudder: from the tail's line over three rays."""
    r = c.rig; TP = A([r.at(n) for n in TAIL] + [r.tip[r.i('tail_016')]]); line = lambda a, b, m: A([[np.interp(t * 16, np.arange(17), TP[:, j]) for j in range(3)] for t in np.linspace(a, b, m)]); R = [curve(P, 14) for P in r.rays]; ends = [line(.765, .775, 14), R[0], R[1], R[2], line(.965, 1.0, 14)]; P, W, F, U, V = [], [], [], [], []; o = 0
    names = [None, 'vane_1_L', 'vane_2_L', 'vane_3_L', None]; ew = [c.hang(L, TAIL if n is None else [n]) * 1. for L, n in zip(ends, names)]
    for k in range(4):
        a, b = ends[k], ends[k + 1]; nu, nv = VANE; u, v = np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv), indexing='ij'); t = u * (1 - (.30, .22, .22, .20)[k] * np.clip(4 * v * (1 - v), 0, 1) ** .8) * 13; f = lambda C: np.stack([np.interp(t, np.arange(14), C[:, j]) for j in range(C.shape[1])], -1); vv = v[..., None]; G = f(a) * (1 - vv) + f(b) * vv; G[..., 1] += .02 * 4 * v * (1 - v) * u; P.append(G.reshape(-1, 3)); W.append((f(ew[k]) * (1 - vv) + f(ew[k + 1]) * vv).reshape(-1, len(r.names))); I = np.arange(nu * nv).reshape(nu, nv) + o; o += nu * nv
        q0, q1, q2, q3 = I[:-1, :-1].ravel(), I[1:, :-1].ravel(), I[1:, 1:].ravel(), I[:-1, 1:].ravel(); F.append(np.vstack([np.c_[q0, q2, q1], np.c_[q0, q3, q2]])); U.append(u.ravel()); V.append(v.ravel() + k)
    return np.vstack(P), np.vstack(W), np.vstack(F), np.concatenate(U), np.concatenate(V), 5


def bend(W, M, P): Q = np.einsum('pj,jab->pab', W, M); return np.einsum('pab,pb->pa', Q[:, :3, :3], P) + Q[:, :3, 3]


def front(c, M, u, side):
    """The front skin's free edge is a sinew: always taut between the neck's root and the wrist, in the plane of the bent arm."""
    r = c.rig; X = A((1 if side == 'L' else -1, 1, 1.)); free = r.edges[4][1]; W = edge_weights(c)[4][1]; W = W if side == 'L' else c.right(W); j = r.i('wing_forearm_' + side); p0 = at80(free, np.atleast_1d(u * 79.))[0] * X; a0, b0, e0 = free[0] * X, free[-1] * X, r.head[j]; a, b = bend(W[:1], M, free[:1] * X)[0], bend(W[-1:], M, free[-1:] * X)[0]; e = M[j, :3, :3] @ e0 + M[j, :3, 3]
    def fr(a, b, e, n): x = unit(b - a); m = np.cross(x, unit(e - a)); h = min(1., np.linalg.norm(m) / .15); m = unit(m) * h + n * (1 - h); m = unit(m - x * (m @ x)); return np.stack([x, m, np.cross(x, m)], 1)
    n = np.cross(unit(b0 - a0), unit(e0 - a0)); F0 = fr(a0, b0, e0, unit(n)); F1 = fr(a, b, e, M[j, :3, :3] @ unit(n)); l = F0.T @ (p0 - a0); l[0] *= np.linalg.norm(b - a) / np.linalg.norm(b0 - a0); D = F1 @ F0.T; R = np.eye(4); R[:3, :3] = D; R[:3, 3] = a + F1 @ l - D @ p0; return R


def follow(c, q, M, billow=0., slack=.34):
    """Puts the skins' own joints where the skin would hang: half way between its two bones, lower the more skin there is than room; in a wing that stands upright it falls inwards between the fingers. billow: blown up (> 0) or down, as a part of the width; a number, or something that says it for a panel and a place along it."""
    r = c.rig; M = M.copy(); E, EW = r.edges, edge_weights(c); sc = q['scallop']; X = np.diag((-1, 1, 1, 1.))
    for side in 'LR':
        for k, u, v, n in SKINS:
            j = r.i(n[:-1] + side)
            if k == 4: M[j] = front(c, M, u, side); continue
            t = np.atleast_1d(u * edge_cut(k, v, sc) * 79); a0, b0 = at80(E[k][0], t), at80(E[k][1], t); wa, wb = at80(EW[k][0], t), at80(EW[k][1], t)
            if side == 'R': a0, b0, wa, wb = a0 * (-1, 1, 1), b0 * (-1, 1, 1), c.right(wa), c.right(wb)
            a, b = bend(wa, M, a0)[0], bend(wb, M, b0)[0]; w0, w = np.linalg.norm(a0 - b0), np.linalg.norm(a - b); Ra, Rb = (np.einsum('j,jab->ab', x[0], M)[:3, :3] for x in (wa, wb)); up = unit(Ra[:, 1] * (1 - v) + Rb[:, 1] * v + 1e-6)
            Q = Ra * (1 - v) + Rb * v; s, _, h = np.linalg.svd(Q); D = s @ np.diag((1, 1, np.sign(np.linalg.det(s @ h)))) @ h; loose = np.sqrt(max(0., (w0 * 1.02) ** 2 - w ** 2)); hang = min(slack, .30 * loose); p = a * (1 - v) + b * v + up * (billow(k, u) if callable(billow) else billow) * w
            p = p - unit(A((0, 1, 0)) + up * 1.6 * (1 - abs(up[1]))) * hang; M[j, :3, :3] = D; M[j, :3, 3] = p - D @ r.head[j]
    return M


def pleats(P, F, u, v, k, side, seed=9):
    """Loose skin gathers in folds along the bones, most near them and near the wrist (for the clay pictures; the finished skin has them in its picture)."""
    g = np.random.default_rng(seed + k * 2 + side); nv = int(np.argmax(np.diff(v) < 0)) + 1; G = P.reshape(-1, nv, 3); wd = np.linalg.norm(G[:, -1] - G[:, 0], axis=1); a = np.repeat(wd, nv) * v; db = np.repeat(wd, nv) * np.minimum(v, 1 - v); h = 0
    for lam, am in ((.55, .030), (.31, .018), (.17, .009)): x = a / lam + .5 * np.sin(u * g.uniform(3, 7) + g.uniform(0, 6)) + .3 * np.sin(u * g.uniform(9, 16) + g.uniform(0, 6)) + g.uniform(0, 1); h = h + am * (np.abs(np.sin(np.pi * x)) ** .7 - .6) * (.55 + .45 * np.sin(a / lam * .37 + g.uniform(0, 6) + 2 * u))
    n = np.zeros_like(P); t = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); [np.add.at(n, F[:, i], t) for i in range(3)]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); return P + n * (h * (.30 + np.exp(-db / .5) + .8 * np.exp(-u * 4)) * np.clip(db / .10, 0, 1) * np.clip(u * 12, 0, 1))[:, None]


def skins(c, q, M=None, fine=1):
    """Both wings and the vane in a pose, scaled: places, triangles."""
    L = panels(c, q['scallop'], fine) + [vane(c)]; P, F, o = [], [], 0
    for x, w, f, u, v, k in L:
        for s in (1, -1): p, ww = (x, w) if s == 1 else (x * (-1, 1, 1), c.right(w)); p = p if M is None else bend(ww, M, p); P.append(pleats(p, f, u, v, k, s < 0) if fine > 1 and k < 5 else p); F.append((f if s == 1 else f[:, ::-1]) + o); o += len(x)
    return np.vstack(P) * c.size, np.vstack(F)
