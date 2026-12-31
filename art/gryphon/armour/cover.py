# SPDX-License-Identifier: MIT
"""What of the gryphon's own feathers goes under an armor. What would come through a scale or a hide is laid down under it and comes out again at the edge; a feather that is rooted under the armor and lies under it goes altogether."""
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

from croc.armour.shapes import unit

FEATHERS = ("plume", "feather")                                                             # "small" is beak, claws and eyes: they stay as they are


def cards(n, F):
    """Which feather each corner belongs to: what hangs together by triangles."""
    return connected_components(coo_matrix((np.ones(2 * len(F)), (F[:, [0, 1]].ravel(), F[:, [1, 2]].ravel())), (n, n)), directed=False)[1]


def points(T, step=.012):
    """Triangles as a net of points a centimetre apart: (points, which triangle)."""
    out, of = [], []
    side = np.max([np.linalg.norm(T[:, i] - T[:, i - 1], axis=1) for i in range(3)], 0)
    count = np.clip(np.ceil(side / step).astype(int), 1, 40)
    for n in np.unique(count):
        i = np.flatnonzero(count == n)
        u, v = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, n + 1))
        u, v = u[u + v <= 1.0001], v[u + v <= 1.0001]
        out.append((T[i, 0][:, None] + (T[i, 1] - T[i, 0])[:, None] * u[:, None] + (T[i, 2] - T[i, 0])[:, None] * v[:, None]).reshape(-1, 3)), of.append(np.repeat(i, len(u)))
    return np.vstack(out), np.concatenate(of)


class Cover:
    def __init__(s, b, L, tags, deep=.13, beside=.016, closed=()):
        """b: the armor as built. tags: what covers feathers (scales, hides, plates). deep: so far under and over it feathers give way."""
        T, C = [], []
        for part in ("armour", "armour_soft"):
            for P, F, uv, N, isl, W, tag in b.got[part]:
                if tag in tags:
                    T.append(P[F])
                if tag in closed:
                    C.append(P[F])
        T = np.vstack(T)
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        ok = np.linalg.norm(n, axis=1) > 1e-10
        T, n = T[ok], unit(n[ok])
        f = L.f
        s.skin, s.S, s.N = cKDTree(f.P), f.P, f.N
        Q, of = points(T)
        d, i = s.skin.query(Q)
        o = s.N[i]
        far = d > .20                                                                            # on the wings: up there is up
        o[far] = [0, 1, 0]
        n = n[of] * np.where((n[of] * o).sum(1) < 0, -1, 1)[:, None]
        s.Q, s.n, s.t, s.deep, s.beside, s.hull = Q, n, cKDTree(Q), deep, beside, None
        if C:                                                                                    # a whole garment: where its edges are, and where it lies
            C = np.vstack(C)
            at, i = np.unique(np.round(C.reshape(-1, 3), 4), axis=0, return_inverse=True)
            i = i.reshape(-1, 3)
            e, k = np.unique(np.sort(np.vstack([i[:, [0, 1]], i[:, [1, 2]], i[:, [2, 0]]]), 1), axis=0, return_counts=True)
            e = e[k == 1]
            w = np.linspace(0, 1, 6)[:, None, None]
            s.hull = cKDTree(points(C)[0]), cKDTree((at[e[:, 0]] * (1 - w) + at[e[:, 1]] * w).reshape(-1, 3))

    def under(s, P):
        """how far each place must go down to lie 6 mm under the armor (0: it doesn't lie near it), and which way is down"""
        d, i = s.t.query(P, k=12, distance_upper_bound=s.deep)
        i = np.where(np.isfinite(d), i, 0)
        v = P[:, None] - s.Q[i]
        h = (v * s.n[i]).sum(2)
        side = np.sqrt(np.maximum((v ** 2).sum(2) - h ** 2, 0))
        on = np.isfinite(d) & (side < s.beside) & (h > -s.deep)
        need = np.where(on, h + .006, -9.)
        j = need.argmax(1)
        k = np.arange(len(P))
        return on.any(1), np.maximum(need[k, j], 0), s.n[i[k, j]]

    def trims(s, name, a, F):
        """The triangles of the feathers `name` that stay; the places of their corners in `a` change."""
        if name == "coat" and s.hull:                                                            # the skin under a whole garment is not drawn; it stays near the openings
            P = a["POSITION"].astype(float)
            gone = ((s.hull[0].query(P)[0] < .055) & (s.hull[1].query(P)[0] > .075))[F].all(1)
            print(f"  {name}: {int(gone.sum())} of {len(F)} triangles gone under the armor", flush=True)
            return F[~gone]
        if name not in FEATHERS or not len(F):
            return F
        P = a["POSITION"].astype(float)
        c = cards(len(P), F)
        on, need, way = s.under(P)
        n = np.bincount(c)
        d, i = s.skin.query(P)
        high = np.where(d < .15, ((P - s.S[i]) * s.N[i]).sum(1), 9.)                            # over its skin; on the wings there is none
        # a feather gives way as a whole: near a corner that is pushed down its neighbours go with it
        push = need.copy()
        order = np.argsort(c, kind="stable")
        start = np.r_[0, np.cumsum(n)]
        for k in np.flatnonzero(np.bincount(c, need) > 0):
            m = order[start[k]:start[k + 1]]
            if len(m) > 400:
                continue
            q = np.linalg.norm(P[m][:, None] - P[m][None], axis=2)
            w = need[m][None] * np.exp(-(q / .035) ** 2)
            j = w.argmax(1)
            push[m], way[m] = w[np.arange(len(m)), j], way[m[j]]
        push = np.minimum(push, np.maximum(high - .003, 0))
        a["POSITION"] = (P - way * push[:, None]).astype("<f4")
        lost = (np.bincount(c, on) / n > .72)[c]
        keep = ~lost[F[:, 0]]
        print(f"  {name}: {int((~keep).sum())} of {len(F)} triangles gone under the armor, {int((push > .002).sum())} corners laid down", flush=True)
        return F[keep]
