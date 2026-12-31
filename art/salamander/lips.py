# SPDX-License-Identifier: MIT
"""The lips lie closer together than the game's mesh is fine: the kit takes each point's joints from the nearest place of the clay, and there a point of the palate finds the lower jaw. Here every point round the
mouth takes them from skin that faces the way it does itself. After build.py's levels, before the files are put together.

The same goes for the lids: single points of one hung on the head beside it, and stayed behind as it shut. Each point of a lid takes its joints from the lid.

  <python with scipy> art/salamander/lips.py <film.npz> <work with low.npz, lod0.npz ...> [--lids: only those; --back: only the mouth's back]"""
import sys
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import model  # noqa: E402


def normals(P, F):
    n, N = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), np.zeros((len(P), 3))
    for k in range(3):
        np.add.at(N, F[:, k], n)
    return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]


def lids(clay, work):
    """Which piece a point belongs to its place alone doesn't say: a lid's inner side lies on the ball. It faces the other way."""
    B = np.array([[a, b, 4 - a - b] for a in range(5) for b in range(5 - a)]) / 4                   # places on a triangle: the net is wide, its corners alone say too little
    pieces, n = {}, len(clay["names"])
    for k in ("clay", "lid", "rim", "eye"):
        P, F = clay[k + ".P"].astype(float), clay[k + ".F"].reshape(-1, 3).astype(int)
        N, F = normals(P, F), F[P[F, 2].min(1) > 1.6]
        pieces[k] = cKDTree(np.einsum("kc,tca->tka", B, P[F]).reshape(-1, 3)), np.einsum("kc,tca->tka", B, N[F]).reshape(-1, 3)
        if k == "lid":
            whole = np.zeros((len(P), n))
            for b in range(clay["lid.J"].shape[1]):
                np.add.at(whole, (np.arange(len(P)), clay["lid.J"][:, b].astype(int)), clay["lid.W"][:, b])
            shares = np.einsum("kc,tcj->tkj", B, whole[F]).reshape(-1, n)

    def far(k, P, N):
        d, i = pieces[k][0].query(P, 12)
        return d + .03 * np.clip(.35 - np.einsum("vkc,vc->vk", pieces[k][1][i], N), 0, 1.35), i
    for f in ("low", "lod0", "lod1", "lod2", "lod3"):
        q = dict(np.load(work / f"{f}.npz"))
        g = "lid" if "lid.P" in q else "head"
        P, N = q[g + ".P"].astype(float), q[g + ".N"].astype(float)
        d, near = far("lid", P, N)
        i = np.flatnonzero((d.min(1) < .012) & (d.min(1) < np.min([far(k, P, N)[0].min(1) for k in ("clay", "rim", "eye")], 0)))
        H, old = np.einsum("vk,vkj->vj", 1 / (d[i] + .0005) ** 2, shares[near[i]]), np.zeros((len(i), n))
        H /= H.sum(1, keepdims=True)
        for b in range(4):
            np.add.at(old, (np.arange(len(i)), q[g + ".J"][i][:, b].astype(int)), q[g + ".W"][i][:, b])
        j = np.argsort(-H, 1)[:, :4]
        v = np.take_along_axis(H, j, 1)
        v[v < .01] = 0
        v /= v.sum(1, keepdims=True)
        q[g + ".J"][i], q[g + ".W"][i] = np.where(v > 0, j, 0), v
        if "head.P" in q and "eye.P" not in q:                                                       # and at the corner of the eye the coarser net folds over itself: it is drawn smooth there
            P, F = q["head.P"].astype(float), q["head.F"].reshape(-1, 3).astype(int)
            X, at = np.unique(P.round(5), axis=0, return_inverse=True)
            T, by = at.ravel()[F], pieces["eye"][0].query(X)[0]
            free = (by > .012) & (by < .09)
            for _ in range(12):
                c = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
                bad = np.flatnonzero((np.einsum("ta,ta->t", c, q["head.N"][F].sum(1)) < .15 * 3 * np.linalg.norm(c, axis=1)) & free[T].all(1))
                if not len(bad):
                    break
                for a in np.unique(T[bad]):
                    r = np.unique(T[(T == a).any(1)])
                    X[a] += .6 * (X[r[r != a]].mean(0) - X[a])
                P = X[at.ravel()]
            q["head.P"] = P.astype("f4")
            print(f"{f}: {len(bad)} triangles still folded beside the eyes")
        np.savez(work / f"{f}.npz", **q)
        print(f"{f}: {len(i)} points of the lids, {(np.abs(old - H).sum(1) > .5).sum()} hung on something else")


def main():
    clay, work = np.load(sys.argv[1]), Path(sys.argv[2])
    P, F, J, W = clay["clay.P"].astype(float), clay["clay.F"].reshape(-1, 3), clay["clay.J"].astype(int), clay["clay.W"].astype(float)
    N, near = normals(P, F), P[:, 2] > 1.25
    P, N, J, W = P[near], N[near], J[near], W[near]
    tree, names = cKDTree(P), [str(x) for x in clay["names"]]
    n = len(names)
    small = {k: (cKDTree(clay[k + ".P"]), clay[k + ".J"], clay[k + ".W"]) for k in ("eye", "lid", "rim")}
    above = lambda X: X[..., 1] - model.lips(X[..., 2])
    mine = above(P)
    for f in ("low", "lod0", "lod1", "lod2", "lod3"):
        q = dict(np.load(work / f"{f}.npz"))
        for g in {k[:-2] for k in q if k.endswith(".W")}:                                            # the lids have folded triangles no share can be read from
            for i in np.flatnonzero(~np.isfinite(q[g + ".W"]).all(1)):
                x = q[g + ".P"][i].astype(float)
                _, j, w = min(small.values(), key=lambda t: t[0].query(x)[0])
                at = min(small.values(), key=lambda t: t[0].query(x)[0])[0].query(x)[1]
                o = np.argsort(-w[at])[:4]
                q[g + ".J"][i], q[g + ".W"][i] = np.resize(j[at][o], 4), np.pad(w[at][o] / w[at][o].sum(), (0, 4 - len(o)))
        G = [g for g in ("head", "hide", "skin") if g + ".P" in q]                                    # the inside of the mouth is on the trunk's picture
        at = np.cumsum([0, *[len(q[g + ".P"]) for g in G]])
        X, M, OJ, OW = (np.concatenate([q[f"{g}.{k}"] for g in G]).astype(t) for k, t in (("P", float), ("N", float), ("J", int), ("W", float)))
        i = np.flatnonzero((X[:, 2] > 1.35) & (np.abs(above(X)) < .16) & (np.abs(X[:, 0]) < .60))
        E = np.concatenate([q[g + ".F"].reshape(-1, 3).astype(int) + a for g, a in zip(G, at)])
        own = normals(X, E)                                                                          # a coarser level's normals were read off the wrong lip too
        turned = np.flatnonzero((own * M).sum(1) < .2)
        turned = turned[(X[turned, 2] > 1.66) & (np.abs(above(X[turned])) < .06)]
        M[turned] = own[turned]
        lab = np.arange(len(X))
        while True:                                                                                  # what hangs together
            new = lab.copy()
            np.minimum.at(new, E.ravel(), np.repeat(lab[E].min(1), 3))
            if (new == lab).all():
                break
            lab = new
        skin = tree.query(X)[0] - np.min([t[0].query(X)[0] for t in small.values()], 0)
        i = i[[np.median(skin[lab == lab[a]]) < 0 for a in i]]                                       # no eye, no lid
        d, k = tree.query(X[i], 200)
        y = above(X[i])[:, None]
        far = d + .25 * np.clip(.35 - (N[k] * M[i][:, None]).sum(2), 0, 1.35)                       # facing away counts like lying up to a third of a metre off, and so does the other side of the mouth's line
        far += .30 * (np.sign(mine[k]) != np.sign(y)) * np.minimum(np.abs(y) / .006, 1) * (X[i][:, 2:] > 1.66)
        o = np.argsort(far, 1)[:, :6]
        k, s = np.take_along_axis(k, o, 1), 1 / (np.take_along_axis(far, o, 1) + .004) ** 2
        H, old = np.zeros((len(i), n)), np.zeros((len(i), n))
        for a in range(k.shape[1]):
            for b in range(J.shape[1]):
                np.add.at(H, (np.arange(len(i)), J[k[:, a], b]), W[k[:, a], b] * s[:, a])
        H /= H.sum(1, keepdims=True)
        to = np.full(len(X), -1)
        to[i] = np.arange(len(i))
        e = np.concatenate([E[:, [0, 1]], E[:, [1, 2]], E[:, [2, 0]]])
        e = to[e[(to[e] >= 0).all(1)]]
        e = np.concatenate([e, e[:, ::-1]])
        weak = (np.abs(y[:, 0]) < (.008 if f in ("low", "lod0") else .014)) & (X[i][:, 2] > 1.66)                                       # on the line itself: what the skin beside it says that it hangs together with, from the outside inward
        while True:
            use = weak[e[:, 0]] & ~weak[e[:, 1]]
            if not use.any():
                break
            S, m = np.zeros_like(H), np.zeros(len(i))
            np.add.at(S, e[use][:, 0], H[e[use][:, 1]]), np.add.at(m, e[use][:, 0], 1)
            H[m > 0] = S[m > 0] / m[m > 0][:, None]
            weak &= m == 0
        _, same = np.unique(X[i].round(5), axis=0, return_inverse=True)
        side = H[:, names.index("jaw")] + H[:, names.index("throat")] > .5
        for a in np.unique(same[np.flatnonzero(np.abs(y[:, 0]) < .02)]):                             # where a seam of the picture splits a point both halves stay together
            for b in (True, False):
                g = np.flatnonzero((same == a) & (side == b))
                H[g] = H[g].mean(0) if len(g) else 0
        j = np.argsort(-H, 1)[:, :4]
        v = np.take_along_axis(H, j, 1)
        v[v < .01] = 0
        v /= v.sum(1, keepdims=True)
        for b in range(4):
            np.add.at(old, (np.arange(len(i)), OJ[i][:, b]), OW[i][:, b])
        OJ[i], OW[i] = np.where(v > 0, j, 0), v
        for g, a, b in zip(G, at, at[1:]):
            for k, new in (("N", M), ("J", OJ), ("W", OW)):
                q[f"{g}.{k}"] = new[a:b].astype(q[f"{g}.{k}"].dtype)
        np.savez(work / f"{f}.npz", **q)
        print(f"{f}: {len(i)} points round the mouth, {(np.abs(old - H).sum(1) > .5).sum()} hung on the wrong lip, {len(turned)} looked the wrong way")


def back(work):
    """Where palate and floor meet at the mouth's back, one narrow strip holds them together, and its points hung now on the head, now on the jaw: a wide open mouth tore it into spikes. They share the pull now, each
    as the points round it do (the shares come to rest between those of the palate and those of the floor), and they face out of the mouth."""
    from scipy.sparse import coo_matrix, diags
    from scipy.sparse.csgraph import connected_components
    from scipy.sparse.linalg import spsolve
    for f in ("low", "lod0", "lod1", "lod2", "lod3"):
        q = dict(np.load(work / f"{f}.npz"))
        G = [g for g in ("head", "hide", "skin") if g + ".P" in q]
        at = np.cumsum([0, *[len(q[g + ".P"]) for g in G]])
        X, M, J, W = (np.concatenate([q[f"{g}.{k}"] for g in G]).astype(t) for k, t in (("P", float), ("N", float), ("J", int), ("W", float)))
        n = J.max() + 1
        E = np.concatenate([q[g + ".F"].reshape(-1, 3).astype(int) + a for g, a in zip(G, at)])
        one, same = np.unique(X.round(5), axis=0, return_inverse=True)
        same = same.ravel()
        e = same[np.concatenate([E[:, [0, 1]], E[:, [1, 2]], E[:, [2, 0]]])]
        A = coo_matrix((np.ones(2 * len(e)), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (len(one),) * 2).tocsr()
        A.data[:] = 1
        H, m = np.zeros((len(one), n)), np.bincount(same, minlength=len(one))
        for b in range(4):
            np.add.at(H, (same, J[:, b]), W[:, b])
        H /= m[:, None]
        look = np.stack([np.bincount(same, M[:, a], len(one)) for a in range(3)], 1)
        free = model.back(one, look / np.maximum(np.linalg.norm(look, axis=1, keepdims=True), 1e-9))
        _, part = connected_components(A)
        free &= np.isin(part, part[~free])                                                             # a piece that lies in there as a whole keeps its own
        free = np.flatnonzero(free)
        if not len(free):
            continue
        L = diags(np.asarray(A.sum(1)).ravel()) - A
        held = np.setdiff1d(np.arange(len(one)), free)
        H[free] = spsolve(L[free][:, free].tocsc(), -(L[free][:, held] @ H[held])).reshape(len(free), n)
        i = np.flatnonzero(np.isin(same, free))
        h = H[same[i]]
        j = np.argsort(-h, 1)[:, :4]
        v = np.take_along_axis(h, j, 1)
        v[v < .01] = 0
        v /= v.sum(1, keepdims=True)
        J[i], W[i] = np.where(v > 0, j, 0), v
        M[i] = .35 * M[i] + [0, 0, 1.0]
        M[i] /= np.linalg.norm(M[i], axis=1, keepdims=True)
        for g, a, b in zip(G, at, at[1:]):
            for k, new in (("N", M), ("J", J), ("W", W)):
                q[f"{g}.{k}"] = new[a:b].astype(q[f"{g}.{k}"].dtype)
        np.savez(work / f"{f}.npz", **q)
        print(f"{f}: {len(free)} places at the mouth's back share the pull")


if __name__ == "__main__":
    if "--back" not in sys.argv:
        if "--lids" not in sys.argv:
            main()
        lids(np.load(sys.argv[1]), Path(sys.argv[2]))
    back(Path(sys.argv[2]))
