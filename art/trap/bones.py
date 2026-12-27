# SPDX-License-Identifier: MIT
"""bones.py <work>: the net gets joints of its own, and each clip that fall.py worked out (clip-<kind>.npz) is written down on them: joints.npz. A joint goes with one piece of it only: what tears stays apart."""
import heapq
import os
import sys
import numpy as np
import fall

MANY, KINDS = int(os.environ.get('MANY', 224)), ('falls', 'alone', 'gives', 'bursts', 'beaten', 'beaten-half'); A = np.asarray


def flat(net):
    """The net spread out on a table: the shape its model is made in. x across, z along it, its middle at 0; the ropes with the bars go straight out."""
    P = np.zeros((net.n, 3)); P[:, 0] = (net.col - (fall.COLS - 1) / 2) * fall.ACROSS; P[:, 2] = (net.row - (fall.ROWS - 1) / 2) * fall.ALONG
    for k, (a, b) in enumerate(zip(net.ends, net.tails)): out = [0, 0, np.sign(P[a, 2])] if k < len(net.ends) - len(net.guys) else [np.sign(P[a, 0]), 0, 0]; P[b] = P[a] + A(out) * fall.TAIL
    return P


def along(ways, start):
    """How far everything is from there, along the ropes."""
    far = np.full(len(ways), np.inf); far[start] = 0; todo = [(0., start)]
    while todo:
        d, i = heapq.heappop(todo)
        if d > far[i]: continue
        for j, l in ways[i]:
            if d + l < far[j]: far[j] = d + l; heapq.heappush(todo, (d + l, j))
    return far


def centres(net, cell):
    """Where the joints sit, evenly along the ropes, and how far each place is from each of them along ropes that don't tear."""
    k = (net.soft > .1) & (net.long > 0) & (cell[net.a] == cell[net.b]); ways = [[] for _ in range(net.n)]; at, far, D = [], np.full(net.n, 1e9), []
    for a, b, l in zip(net.a[k].tolist(), net.b[k].tolist(), net.long[k].tolist()): ways[a].append((b, l)); ways[b].append((a, l))
    for q in net.pins: at.append(int(net.ends[q]))          # the bars that dig in have one each, and so has the middle of the net
    at.insert(0, int(net.knots[fall.ROWS // 2, fall.COLS // 2]))
    for i in range(MANY):
        if i >= len(at): at.append(int(far.argmax()))
        d = along(ways, at[i]); D.append(d); far = np.minimum(far, np.where(np.isfinite(d), d, 1e9))
    return A(at), np.stack(D, 1), far.max()


def turns(H):
    """The nearest turn to each of these."""
    U, _, V = np.linalg.svd(H); s = np.sign(np.linalg.det(U @ V)); V[..., 2, :] *= s[..., None]; return U @ V


def fitted(X, P, J, W, many, start, rounds=24):
    """How the joints have to move so that places P come to X (pictures, places, 3). They all move at once: each takes over what is still missing at the places it carries."""
    f, n = X.shape[:2]; k = J.shape[1]; j = J.ravel(); mass = np.bincount(j, W.ravel(), many); w = W.ravel(); S = lambda Y: np.stack([np.bincount(j, w * y, many) for y in Y.T], 1); PP = np.repeat(P, k, 0); mid = S(PP) / mass[:, None]; q = PP - mid[j]; back = np.repeat(np.arange(n), k); own = np.r_[True, np.diff(start) != 0]
    R = np.broadcast_to(np.eye(3), (f, many, 3, 3)).copy(); c = np.stack([S(x[back]) / mass[:, None] for x in X])
    for turn in range(rounds):
        calm = R.copy(); m = start[1:] == start[:-1]; calm[1:][m] += R[:-1][m]; calm[:-1][m] += R[1:][m]; hold = (.25 if turn < 3 else .06) * mass; worst = []
        for i in range(f):
            Y = np.einsum('nij,nj->ni', R[i][j], q) + c[i][j]; E = X[i] - (Y * W.ravel()[:, None]).reshape(n, k, 3).sum(1); Y += E[back]; c[i] = S(Y) / mass[:, None]; y = Y - c[i][j]; H = S((y[:, :, None] * q[:, None, :]).reshape(-1, 9)).reshape(many, 3, 3); R[i] = turns(H + hold[:, None, None] * calm[i] / 3); worst.append(np.linalg.norm(E, axis=1))
    return R, c, mid, A(worst)


if __name__ == '__main__':
    work = sys.argv[1]; d = np.load(work + '/hang.npz'); net = fall.Net(d['down'], d['across']); C = {k: np.load(f'{work}/clip-{k}.npz') for k in KINDS}; cell = C['bursts']['cell']; at, D, far = centres(net, cell); P = flat(net)
    w = np.exp(-(D / (far * .62)) ** 2) * np.isfinite(D); J = np.argsort(-w, 1)[:, :4]; W = np.take_along_axis(w, J, 1); W /= W.sum(1, keepdims=True); X, clip, T = [], [], []
    for i, k in enumerate(KINDS): c = C[k]; m = np.flatnonzero(c['t'] >= (0 if k in ('falls', 'alone') else -9))[::2]; x = c['net'][m].astype(float); x[..., 2] -= fall.HER; X.append(x); clip += [i] * len(m); T.append(c['t'][m])
    from concurrent.futures import ProcessPoolExecutor
    jobs = [(x, P, J, W, MANY, np.zeros(len(x), int)) for x in X]
    with ProcessPoolExecutor(6) as pool: got = list(pool.map(fitted, *zip(*jobs)))
    for k, g in zip(KINDS, got): print(k, len(g[0]), 'pictures: off', np.percentile(g[3], (50, 90, 99, 99.9)).round(3))
    np.savez(work + '/joints.npz', R=np.concatenate([g[0] for g in got]).astype(np.float32), c=np.concatenate([g[1] for g in got]).astype(np.float32), mid=got[0][2], J=J, W=W, flat=P, clip=A(clip), t=np.concatenate(T), cell=cell, at=at, **net.shape()); print(MANY, 'joints, every place within', round(float(far), 2), 'm of one')
