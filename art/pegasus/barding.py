# SPDX-License-Identifier: MIT
"""Opens the war horse's barding for the wings: cuts plates and cloth along curves and hems the new edges. Works on the finished meshes, so texture places stay the horse's own."""
import numpy as np


def clip(q, g):
    """Keep the part where g >= 0 (one value per vertex). -> mesh, cut edges as vertex pairs of the new mesh."""
    I = q['I']; s = g[I]; full = (s >= 0).all(1); part = (s >= 0).any(1) & ~full; keep = [I[full]]; A = {k: [q[k]] for k in ('P', 'N', 'UV')}; J, W = [q['J']], [q['W']]; n = len(q['P']); made = {}; new = []; edges = []

    def cut(a, b):
        k = (min(a, b), max(a, b))
        if k not in made:
            made[k] = n + len(new); new.append((k[0], k[1], g[k[0]] / (g[k[0]] - g[k[1]])))
        return made[k]
    for t in I[part]:
        poly = []; ends = []
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            if g[a] >= 0:
                poly.append(int(a))
            if (g[a] >= 0) != (g[b] >= 0):
                c = cut(int(a), int(b)); poly.append(c); ends.append(c)
        keep.append(np.array([(poly[0], poly[k], poly[k + 1]) for k in range(1, len(poly) - 1)])); edges.append(tuple(ends[:2]))
    if new:
        a = np.array([x[0] for x in new]); b = np.array([x[1] for x in new]); t = np.array([x[2] for x in new])[:, None]
        for k in A:
            v = q[k][a] * (1 - t) + q[k][b] * t; A[k].append(v / np.linalg.norm(v, axis=1, keepdims=True) if k == 'N' else v)
        near = np.where(t[:, 0] < .5, a, b); J.append(q['J'][near]); W.append(q['W'][near])
    out = {k: np.concatenate(v) for k, v in A.items()}; out['J'], out['W'] = np.concatenate(J), np.concatenate(W); F = np.concatenate(keep); used = np.unique(F); re = np.full(len(out['P']), -1); re[used] = np.arange(len(used)); out = {k: v[used] for k, v in out.items()}; out['I'] = re[F]; return out, [(re[a], re[b]) for a, b in edges if re[a] >= 0 and re[b] >= 0]


# the breast plate's new upper edge below the wing: height by place along the horse, from the old edge at the front to the plate's end
EDGE = np.array([(.50, 1.752), (.585, 1.755), (.66, 1.762), (.76, 1.782), (.86, 1.808), (.95, 1.838), (1.03, 1.874), (1.10, 1.925)])
STRAP = np.array([(.235, 1.80, .540), (.345, 2.015, .655)])          # the strap and buckle that ran where the wing's root is


def edge(z):
    return np.interp(z, EDGE[:, 0], EDGE[:, 1])


def weld(P):
    return np.unique(np.round(P / 1e-4).astype(np.int64), axis=0, return_inverse=True)[1].ravel()


def pieces(q):
    """Number of the connected piece per vertex, texture seams joined."""
    k = weld(q['P']); L = np.arange(k.max() + 1); I = k[q['I']]
    while True:
        m = L[I].min(1); K = L.copy()
        for c in range(3):
            np.minimum.at(K, I[:, c], m)
        K = K[K]
        if (K == L).all():
            return L[k]
        L = K


def drop(q, gone):
    """Without the triangles that touch a vertex marked `gone`."""
    I = q['I'][~gone[q['I']].any(1)]; used = np.unique(I); re = np.full(len(q['P']), -1); re[used] = np.arange(len(used)); return {**{k: q[k][used] for k in ('P', 'N', 'UV', 'J', 'W')}, 'I': re[I]}


def hem(P, J, W, r, sides, step, start=.070):
    """A gold cord along a line of points (front to back), on the cord strip of the metal texture."""
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); n = max(4, int(d[-1] / step)); s = np.linspace(0, d[-1], n); C = np.stack([np.interp(s, d, P[:, k]) for k in range(3)], 1)
    for _ in range(3):
        C[1:-1] = (C[:-2] + 2 * C[1:-1] + C[2:]) / 4
    T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); A = np.cross(T, [0, 1., 0]); A /= np.linalg.norm(A, axis=1, keepdims=True); B = np.cross(T, A); a = np.linspace(0, 2 * np.pi, sides + 1); N = A[:, None] * np.cos(a)[None, :, None] + B[:, None] * np.sin(a)[None, :, None]; V = C[:, None] + N * r * np.minimum(1, np.minimum(np.arange(n), np.arange(n)[::-1])[:, None, None] * .5 + .35)
    uv = np.stack(np.broadcast_arrays((a / (2 * np.pi) * .039 + .001)[None], (start + s * 1132 / 2048)[:, None]), -1); near = np.array([np.argmin(((P - c) ** 2).sum(1)) for c in C]); i = np.arange(n * (sides + 1)).reshape(n, sides + 1); p, q_, u, v = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel(); I = np.concatenate([np.stack([p, q_, u], 1), np.stack([p, u, v], 1)]); f = np.cross(V.reshape(-1, 3)[I[:, 1]] - V.reshape(-1, 3)[I[:, 0]], V.reshape(-1, 3)[I[:, 2]] - V.reshape(-1, 3)[I[:, 0]])
    if (f * N.reshape(-1, 3)[I[:, 0]]).sum() < 0:
        I = I[:, ::-1]
    return dict(P=V.reshape(-1, 3), N=N.reshape(-1, 3), UV=uv.reshape(-1, 2), I=I, J=np.repeat(J[near], sides + 1, 0), W=np.repeat(W[near], sides + 1, 0))


def add(a, b):
    n = len(a['P']); return {**{k: np.concatenate([a[k], b[k]]) for k in ('P', 'N', 'UV', 'J', 'W')}, 'I': np.concatenate([a['I'], b['I'] + n])}


def open_up(D, level):
    side = lambda P: (np.abs(P[:, 0]) > .20) & (P[:, 2] > .45) & (P[:, 2] < 1.10)
    # what ran across the wing's root: the strap from breast plate to saddle with its buckle
    for m in ('WH_Leather', 'WH_Brass'):
        q = D.get(m)
        if q:
            L = pieces(q); A = np.abs(q['P'][:, 0]); inside = (A > STRAP[0, 0]) & (A < STRAP[1, 0]) & (q['P'][:, 1:] > STRAP[0, 1:] - .005).all(1) & (q['P'][:, 1:] < STRAP[1, 1:] + .005).all(1); out = np.unique(L[~inside]); D[m] = drop(q, ~np.isin(L, out))
    # rivets of the old edge go as a whole, plate and cord are cut
    q = D['WH_Brass']; L = pieces(q); gone = np.zeros(len(L), bool); cen = {l: q['P'][L == l] for l in np.unique(L)}
    for l, P in cen.items():
        c = P.mean(0)
        if np.ptp(P, 0).max() < .03 and .20 < abs(c[0]) and .45 < c[2] < 1.10 and c[1] < 1.95 and c[1] > edge(c[2]) - .014:
            gone |= L == l
    D['WH_Brass'] = drop(q, gone); cords = []
    for m in ('WH_Steel', 'WH_Brass', 'WH_Cloth'):
        q = D[m]; P = q['P']; low = .030 if m == 'WH_Cloth' else 0; g = np.where(side(P) & (P[:, 1] < 2.0), edge(P[:, 2]) - low - P[:, 1], 1.); g = np.where(np.abs(g) < 1e-6, 1e-6, g)
        if m == 'WH_Cloth':                                      # under the saddle the cloth stays
            g = np.where(P[:, 2] < .56, 1., g)
        jump = side(P)[q['I']].any(1) & ~side(P)[q['I']].all(1); q2, cut = clip(q, g); D[m] = q2
        if m == 'WH_Steel' and cut:
            v = np.unique(np.array(cut)); C = q2['P'][v]
            for s in (1, -1):
                k = v[(C[:, 0] * s > 0)]; p = q2['P'][k]; o = np.argsort(-p[:, 2]); k, p = k[o], p[o]; keep = [0]
                for i in range(1, len(k)):                       # plates have an inner and an outer skin: the cord sits on the outer
                    if p[keep[-1], 2] - p[i, 2] > .012:
                        keep.append(i)
                    elif abs(p[i, 0]) > abs(p[keep[-1], 0]):
                        keep[-1] = i
                keep = [i for i in keep if abs(p[i, 1] - edge(p[i, 2])) < .01]
                if len(keep) > 2:
                    cords.append(hem(p[keep], q2['J'][k[keep]], q2['W'][k[keep]], .0092, [8, 5, 4, 3][level], [.016, .035, .06, .12][level]))
    for c in cords:
        D['WH_Brass'] = add(D['WH_Brass'], c)
    return D
