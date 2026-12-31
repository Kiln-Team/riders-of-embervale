# SPDX-License-Identifier: MIT
"""Where arms and legs grow out of the trunk the kit takes each point's joints from the nearest place of the clay, and from one point to the next they change at once: an arm that reaches far back turned the skin behind
the shoulder inside out. Here the shares run over into each other round shoulders and hips, over the finest level's net, and the coarser levels take them from there. Five or six joints then want a point and the game
allows four: the four, and their shares, that come nearest to where all of them would carry the point in the animal's own clips. The saddle's
straps go with the skin under them in the same way (what hangs on the seat or the blanket stays). Last, the flanks get their share of the two rib joints: without it no breath shows. After lips.py, with tack.py's files beside the levels.

  <python with scipy> art/salamander/limbs.py <work with low.npz, lod0.npz ..., tack_lod0.npz ...>          done twice it gets softer: always on fresh levels"""
import itertools
import sys
from pathlib import Path

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb, make  # noqa: E402
from kit.clipfile import File  # noqa: E402

ROOTS = ((.40, .86, .80), 150), ((.36, .82, -1.10), 120)        # shoulder and hip, and how often: an arm reaches further back than a leg does forward
INNER, OUTER = .35, .60                                        # metres from there: all of it, nothing any more


def much(P, after=0):
    q = np.abs(P * [1, 0, 0]) + P * [0, 1, 1]
    return np.max([1 - np.clip((np.linalg.norm(q - c, axis=1) - INNER) / (OUTER - INNER), 0, 1) for c, often in ROOTS if often > after], 0)


def read(q):
    G = [g for g in ("hide", "skin", "head") if g + ".P" in q]
    at = np.cumsum([0, *[len(q[g + ".P"]) for g in G]])
    P, J, W = (np.concatenate([q[f"{g}.{k}"] for g in G]).astype(t) for k, t in (("P", float), ("J", int), ("W", float)))
    return G, at, P, J, W, np.concatenate([q[g + ".F"].reshape(-1, 3).astype(int) + a for g, a in zip(G, at)])


def ribs(P):
    """How much of the skin goes with the rib joint of its side: the flank between arm and leg, not the back, nothing at the legs' roots."""
    s = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
    x, y, z = np.abs(P[:, 0]), P[:, 1], P[:, 2]
    return .55 * np.exp(-((z + .36) / .46) ** 2) * s(y, .32, .48) * (1 - s(y, .84, 1.00)) * s(x, .10, .32) * (1 - s(-z, .70, .92)) * (1 - s(z, .25, .50))


def breathe(P, J, W, names, share):
    side = np.where(P[:, 0] > 0, names.index("rib_L"), names.index("rib_R"))
    i = np.flatnonzero(share > .01)
    o = np.argsort(-W[i], 1)
    j, w = np.take_along_axis(J[i], o, 1), np.take_along_axis(W[i], o, 1).astype(float)
    w = w[:, :3] / w[:, :3].sum(1, keepdims=True) * (1 - share[i])[:, None]
    J[i], W[i] = np.c_[j[:, :3], side[i]], np.c_[w, share[i]]


def poses(names, every=20):
    """Pictures out of all clips: where each joint carries the skin, seen from the shoulders' spine."""
    out = []
    for f in sorted((Path(__file__).resolve().parents[2] / "packs/heights" / "models/mounts/salamander").glob("salamander-*clips.glb")):
        F = File(str(f), make.rig_of("salamander", pack=make.ROOT / "packs/heights"))
        k = F.doc["skins"][0]
        J = [F.nodes[j]["name"] for j in k["joints"]]
        B = glb.numbers(F.doc, F.blob, k["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
        for n in F.names:
            a = F.doc["animations"][F.names.index(n)]
            last = round(max(F.doc["accessors"][q["input"]]["max"][0] for q in a["samplers"]) * 60)
            X = F.worlds(n, J, only=list(range(0, min(last, 180) + 1, every)))
            M = np.stack([X[j] @ B[i] for i, j in enumerate(J)], 1)
            out.append(np.linalg.inv(M[:, J.index("spine_005")])[:, None] @ M)
    return np.concatenate(out)[:, [J.index(n) if n in J else 0 for n in names]]


def four(H, P, M):
    """The four joints and shares that carry P most like the shares H of all joints do."""
    c = np.argsort(-H, 1)[:, :6]
    h = np.take_along_axis(H, c, 1)
    h /= h.sum(1, keepdims=True)
    A = np.einsum("pvkab,vb->vkpa", M[:, c][..., :3, :], np.c_[P, np.ones(len(P))]).reshape(len(P), 6, -1)
    A -= np.einsum("vk,vkx->vx", h, A)[:, None]                                                     # how far off each joint alone would carry it
    G = np.einsum("vkx,vlx->vkl", A, A) / A.shape[2] + np.eye(6) * 1e-7
    best, J, W = np.full(len(P), np.inf), np.zeros((len(P), 4), int), np.zeros((len(P), 4))
    for n in range(1, 5):
        for s in map(list, itertools.combinations(range(6), n)):
            w = np.linalg.solve(G[:, s][:, :, s], np.ones((len(P), n, 1)))[..., 0]                    # least of w G w with a sum of one
            w /= w.sum(1, keepdims=True)
            e = np.einsum("vk,vkl,vl->v", w, G[:, s][:, :, s], w)
            i = np.flatnonzero((w >= 0).all(1) & (h[:, s] > 1e-4).all(1) & (e < best))
            best[i], J[i], W[i] = e[i], 0, 0
            J[i, :n], W[i, :n] = c[i][:, s], w[i]
    return J, W, np.sqrt(best * 3) * 1000


def held(P, N, J, W, n):
    """Corners that lie in one place and look the same way (where two leaves of the pictures meet, or head and trunk) go with the same joints: otherwise the skin tears open there in a pose. Lips that lie on each other look
    opposite ways and stay as they are. How many were not alike."""
    a, b = cKDTree(P).query_pairs(3e-5, output_type="ndarray").T
    ok = (N[a] * N[b]).sum(1) > .3
    a, b = a[ok], b[ok]
    _, w = connected_components(coo_matrix((np.ones(len(a)), (a, b)), (len(P), len(P))), False)
    H = np.zeros((w.max() + 1, n))
    for k in range(4):
        np.add.at(H, (w, J[:, k]), W[:, k])
    H /= H.sum(1, keepdims=True)
    own = np.zeros((len(P), n))
    for k in range(4):
        np.add.at(own, (np.arange(len(P)), J[:, k]), W[:, k])
    i = np.flatnonzero((np.bincount(w) > 1)[w])
    off = np.abs(own[i] - H[w[i]]).sum(1) / 2 > .004
    i, G = i[off], H[w[i[off]]]
    J[i] = np.argsort(-G, 1, kind="stable")[:, :4]
    W[i] = np.take_along_axis(G, J[i].astype(int), 1)
    W[i] /= W[i].sum(1, keepdims=True)
    return len(i)


def main():
    work = Path(sys.argv[1])
    q = np.load(work / "lod0.npz")
    n = len(q["names"])
    _, _, P, J, W, F = read(q)
    _, one, w = np.unique(P.round(5), axis=0, return_index=True, return_inverse=True)              # the seams of the pictures hold together
    w, X, H = w.ravel(), P[one], np.zeros((len(one), n))
    for b in range(4):
        np.add.at(H, (np.arange(len(one)), J[one][:, b]), W[one][:, b])
    e = np.unique(np.sort(np.concatenate([w[F[:, k]] for k in ([0, 1], [1, 2], [2, 0])]), 1), axis=0)
    e = e[e[:, 0] != e[:, 1]]
    e = np.concatenate([e, e[:, ::-1]])
    pull = 1 / (np.linalg.norm(X[e[:, 0]] - X[e[:, 1]], axis=1) + .01)
    total, m = np.maximum(np.bincount(e[:, 0], pull, len(X)), 1e-9), much(X)
    for k in range(max(often for _, often in ROOTS)):
        G = np.zeros_like(H)
        np.add.at(G, e[:, 0], H[e[:, 1]] * pull[:, None])
        H += (G / total[:, None] - H) * (.6 * much(X, k))[:, None]
    names = [str(x) for x in q["names"]]
    M, whole, every = poses(names), cKDTree(X), H
    tree, H = cKDTree(X[m > 0]), H[m > 0]
    for f in ("low", "lod0", "lod1", "lod2", "lod3"):
        q = dict(np.load(work / f"{f}.npz"))
        G, at, P, J, W, _ = read(q)
        i = np.flatnonzero(much(P) > 0)
        d, k = tree.query(P[i], 4)
        s = 1 / (d + 1e-4) ** 2
        new = (H[k] * (s / s.sum(1, keepdims=True))[..., None]).sum(1)
        old = np.zeros_like(new)
        for b in range(4):
            np.add.at(old, (np.arange(len(i)), J[i][:, b]), W[i][:, b])
        a = np.minimum(much(P[i]) * 8, 1)[:, None]                                                  # at the edge nothing changed anyway
        new = new * a + old * (1 - a)
        J[i], W[i], off = four(new, P[i], M)
        breathe(P, J, W, names, ribs(P))
        torn = held(P, np.concatenate([q[g + ".N"] for g in G]).astype(float), J, W, len(names))
        for g, x, y in zip(G, at, at[1:]):
            q[g + ".J"], q[g + ".W"] = J[x:y].astype(q[g + ".J"].dtype), W[x:y].astype(q[g + ".W"].dtype)
        np.savez(work / f"{f}.npz", **q)
        print(f"{f}: {len(i)} points round shoulders and hips; off by {np.median(off):.1f} mm, 99 of 100 under {np.percentile(off, 99):.1f}, at most {off.max():.1f}; {torn} corners held to their neighbours")
    for f in sorted(work.glob("tack_lod?.npz")):
        q = dict(np.load(f))
        J, W, P = q["leather.J"], q["leather.W"], q["leather.P"].astype(float)
        own = [i for i, n in enumerate(names) if n == "seat" or n.startswith("cloth")]
        i = np.flatnonzero(~(np.isin(J, own) & (W > 0)).any(1))
        d, k = whole.query(P[i], 12)
        s = 1 / (d + .01) ** 2
        J[i], W[i], off = four((every[k] * (s / s.sum(1, keepdims=True))[..., None]).sum(1), P[i], M)
        d, k = whole.query(P)
        breathe(P, J, W, names, ribs(X[k]) * (1 - np.clip((d - .03) / .04, 0, 1)))                        # what lies on the flank goes with it, the stirrup doesn't
        q["leather.J"], q["leather.W"] = J, W
        np.savez(f, **q)
        print(f"{f.stem}: {len(i)} of {len(P)} points; off by {np.median(off):.1f} mm, at most {off.max():.1f}")


if __name__ == "__main__":
    main()
