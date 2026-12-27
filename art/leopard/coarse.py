# SPDX-License-Identifier: MIT
"""The leopard's skin for the farther levels, made out of the finest one so that it holds in every pose.

  python3 art/leopard/coarse.py pick <bones.npz>       which poses count (coarse_poses.npz, kept beside this script)
  python3 art/leopard/coarse.py skins                  $PELT_OUT/skins.npz

The first ones were simplified in the standing pose only: there her back is flat, so its triangles grew long, and when she arches they cut straight through her: tufts floated over them. Here a corner goes only
where all the poses can spare it. Corners are taken away, never moved, so what stays keeps its joints, its normal and its place in the picture to the bit; at a seam of the picture a corner goes along the seam or not at all."""
import heapq
import sys
import time
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE)]
import pelt  # noqa: E402
from coat import ramp  # noqa: E402

POSES = HERE / "coarse_poses.npz"
MANY = {1: 21000, 2: 8000, 3: 3400}                                       # triangles of coat and face together
T0 = time.time()


def say(*a):
    print(f"SKIN {time.time() - T0:4.0f} s", *a, flush=True)


def posed(P, J, W, B):
    M = np.einsum("pk,pkab->pab", W, B[J])
    return np.einsum("pab,pb->pa", M[:, :, :3], P) + M[:, :, 3]


def pick(path, count=9):
    """The poses that differ most from each other: standing first, then always the one farthest from all chosen."""
    z, m = np.load(path), pelt.parts_of(pelt.MODEL / "leopard.glb")["coat"]
    k = np.random.default_rng(1).choice(len(m["P"]), 700, replace=False)
    names, B = [], []
    for n in z.files:
        b = z[n]
        if b.ndim != 4:                                                   # names and steps, not poses
            continue
        for i in range(0, len(b), max(len(b) // 14, 1)):
            names.append(f"{n}@{i}"), B.append(b[i][:, :3])
    X = np.array([posed(m["P"][k], m["J"][k], m["W"][k], b) for b in B])
    far = lambda i: np.array([np.median(np.linalg.norm(near(x, X[i]) - X[i], axis=1)) for x in X])  # noqa: E731
    stand = np.tile(np.eye(4)[:3], (B[0].shape[0], 1, 1))
    first = int(np.argmin([np.linalg.norm(near(x, m["P"][k]) - m["P"][k], axis=1).mean() for x in X]))
    took, d = [first], far(first)
    while len(took) < count - 1:
        took.append(int(d.argmax()))
        d = np.minimum(d, far(took[-1]))
    say("poses:", [names[i] for i in took], "the farthest left out stands", round(float(d.max()) * 1000), "mm away")
    np.savez(POSES, bones=np.array([stand, *[B[i] for i in took]], "f4"), names=np.array(["rest", *[names[i] for i in took]]))


def near(A, B):
    """A laid on B as a whole."""
    a, b = A - A.mean(0), B - B.mean(0)
    u, _, v = np.linalg.svd(a.T @ b)
    s = np.diag([1, 1, np.sign(np.linalg.det(u @ v))])
    return a @ (u @ s @ v) + B.mean(0)


def skins():
    old, bones = pelt.parts_of(pelt.MODEL / "leopard.glb"), np.load(POSES)["bones"].astype(float)
    A = {k: np.concatenate([old["coat"][k], old["face"][k]]) for k in ("P", "N", "UV", "J", "W")}
    n0 = len(old["coat"]["P"])
    F = np.concatenate([old["coat"]["F"], old["face"]["F"] + n0])
    _, one, v_of = np.unique(np.round(A["P"] * 2e5).astype(int), axis=0, return_index=True, return_inverse=True)
    v_of = v_of.ravel()
    X = np.stack([posed(A["P"][one], A["J"][one], A["W"][one], b) for b in bones], 1)          # place, pose, xyz
    n, K = X.shape[:2]
    G = pelt.Groom.__new__(pelt.Groom)
    q = np.load(pelt.G / "coat.npz", allow_pickle=True)
    c = pelt.Coat({k: q[k] for k in q.files}, only=True)
    at = pelt.cKDTree(c.P).query(X[:, 0])[1]
    heavy = 1 + 3 * c.face[at] + 5 * ramp(-c.eyed(X[:, 0]), -2.2 * c.er, -1.2 * c.er) + 2 * c.paw[at] + 3 * c.ear[at] + 6 * c.nose[at]
    faces = [list(f) for f in F]
    VF = [set() for _ in range(n)]
    V = v_of[F]
    ok = (V[:, 0] != V[:, 1]) & (V[:, 1] != V[:, 2]) & (V[:, 0] != V[:, 2])
    alive = ok.copy()
    for i in np.flatnonzero(ok):
        for a in V[i]:
            VF[a].add(int(i))
    # how far a corner may go from the planes round it, pose by pose
    Q = np.zeros((n, K, 4, 4))
    P3 = X[V]                                                             # face, corner, pose, xyz
    cr = np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0])
    ar = np.linalg.norm(cr, axis=-1)
    N = cr / np.maximum(ar, 1e-12)[..., None]
    pl = np.concatenate([N, -(N * P3[:, 0]).sum(-1, keepdims=True)], -1)
    q4 = pl[..., None] * pl[..., None, :] * (ar[:, :1, None, None] / 2)
    for k in range(3):
        np.add.at(Q, V[ok][:, k], q4[ok])
    edges = {}
    for i in np.flatnonzero(ok):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            edges.setdefault((min(V[i][a], V[i][b]), max(V[i][a], V[i][b])), []).append(int(i))
    rim = 0
    for (a, b), fs in edges.items():
        if len(fs) == 1:                                                  # an open edge keeps its line
            e = X[b] - X[a]
            m = pelt.unit(np.cross(e, N[fs[0]]))
            p = np.concatenate([m, -(m * X[a]).sum(-1, keepdims=True)], -1)
            w = 4 * (e ** 2).sum(-1)[:, None, None]
            Q[a] += w * p[:, :, None] * p[:, None]
            Q[b] += w * p[:, :, None] * p[:, None]
            rim += 1
    Q *= heavy[:, None, None, None]
    size = np.einsum("nkii->n", Q[..., :3, :3]) / K                       # area it stands for
    X1 = np.concatenate([X, np.ones((n, K, 1))], -1)
    say(len(F), "triangles", n, "places", K, "poses", rim, "open edges")

    def around(u):
        out = set()
        for f in VF[u]:
            out.update(v_of[w] for w in faces[f])
        out.discard(u)
        return np.fromiter(out, int)

    def costs(u):
        nb = around(u)
        if not len(nb):
            return nb, np.zeros(0)
        y = X1[nb]
        e = np.einsum("nki,kij,nkj->n", y, Q[u], y)
        far = ((X[nb] - X[u]) ** 2).sum(-1).max(1)
        return nb, e + .0016 * size[u] * far                              # and no long thin ones

    def allowed(u, v):
        shared = [f for f in VF[u] if any(v_of[w] == v for w in faces[f])]
        if not 1 <= len(shared) <= 2:
            return None
        if len(set(around(u)) & set(around(v))) != len(shared):
            return None
        if len(shared) == 2 and any(len(edge(u, w)) == 1 for w in around(u)) and True:          # from an open edge only along it
            return None
        to = {}
        for f in shared:
            a = next(w for w in faces[f] if v_of[w] == u)
            b = next(w for w in faces[f] if v_of[w] == v)
            if to.setdefault(a, b) != b:
                return None
        rest = [f for f in VF[u] if f not in shared]
        if any(w not in to for f in rest for w in faces[f] if v_of[w] == u):
            return None
        if rest:
            t = np.array([[v_of[w] for w in faces[f]] for f in rest])
            t2 = np.where(t == u, v, t)
            o, m = (np.cross(X[x[:, 1]] - X[x[:, 0]], X[x[:, 2]] - X[x[:, 0]]) for x in (t, t2))
            lo, lm = np.linalg.norm(o, axis=-1), np.linalg.norm(m, axis=-1)
            c_ = (o * m).sum(-1) / np.maximum(lo * lm, 1e-14)
            if c_[:, 0].min() < .35 or (c_ < -.2).any() or lm[:, 0].min() < 1e-9:
                return None
        return shared, to, rest

    def edge(a, b):
        return [f for f in VF[a] if f in VF[b]]
    stamp = np.zeros(n, int)
    heap = []

    def push(u):
        nb, e = costs(u)
        if len(e):
            heapq.heappush(heap, (float(e.min()), int(u), int(stamp[u])))
    for u in range(n):
        if VF[u]:
            push(u)
    left, out = int(alive.sum()), {}
    for level in (1, 2, 3):
        while left > MANY[level] and heap:
            e0, u, s = heapq.heappop(heap)
            if s != stamp[u] or not VF[u]:
                continue
            nb, e = costs(u)
            done = False
            for i in np.argsort(e):
                if e[i] > max(e0 * 1.6, e0 + 1e-12) and heap and e[i] > heap[0][0]:
                    heapq.heappush(heap, (float(e[i]), u, s))             # later, when it is its turn
                    done = True
                    break
                got = allowed(u, int(nb[i]))
                if got is None:
                    continue
                v = int(nb[i])
                shared, to, rest = got
                for f in shared:
                    alive[f] = False
                    for w in faces[f]:
                        VF[v_of[w]].discard(f)
                for f in rest:
                    faces[f] = [to.get(w, w) for w in faces[f]]
                    VF[v].add(f)
                VF[u] = set()
                Q[v] += Q[u]
                size[v] += size[u]
                left -= len(shared)
                for w in {v, *around(v)}:
                    stamp[w] += 1
                    push(w)
                done = True
                break
            if not done:
                stamp[u] += 1                                             # it stays until something round it changes
        f = np.array([faces[i] for i in np.flatnonzero(alive)])
        for name, lo, hi in (("coat", 0, n0), ("face", n0, len(A["P"]))):
            g = f[(f[:, 0] >= lo) & (f[:, 0] < hi)]
            assert ((g >= lo) & (g < hi)).all()
            use, g = np.unique(g, return_inverse=True)
            out |= {f"{level}.{name}.{k}": A[k][use] for k in ("P", "N", "UV", "J", "W")} | {f"{level}.{name}.F": g.reshape(-1, 3)}
        say("level", level, {k: len(out[f"{level}.{k}.F"]) for k in ("coat", "face")})
    np.savez(pelt.OUT / "skins.npz", **out)
    check(out, bones)


def check(new, bones):
    """How far the finest skin's corners stand from the coarse surface, in every pose: the old levels and these."""
    fine, names, rng = pelt.parts_of(pelt.MODEL / "leopard.glb"), [str(x) for x in np.load(POSES)["names"]], np.random.default_rng(1)
    for level in (1, 2, 3):
        old = pelt.parts_of(pelt.MODEL / f"leopard_lod{level}.glb")
        for who, get in (("before", lambda p, k: old[p][k]), ("now", lambda p, k: new[f"{level}.{p}.{k}"])):
            rows = []
            for b in bones:
                S = []
                for p in ("coat", "face"):
                    Y, F = posed(get(p, "P"), get(p, "J"), get(p, "W"), b), get(p, "F")
                    a = np.linalg.norm(np.cross(Y[F[:, 1]] - Y[F[:, 0]], Y[F[:, 2]] - Y[F[:, 0]]), axis=1)
                    t = rng.choice(len(F), 160000 if p == "coat" else 40000, p=a / a.sum())
                    S.append((Y[F[t]] * rng.dirichlet((1, 1, 1), len(t))[..., None]).sum(1))
                X = np.concatenate([posed(fine[p]["P"], fine[p]["J"], fine[p]["W"], b) for p in ("coat", "face")])
                rows.append(1000 * np.percentile(pelt.cKDTree(np.concatenate(S)).query(X, workers=pelt.CORES)[0], (50, 95, 99.8)))
            r = np.array(rows)
            say("level", level, who.ljust(6), "mm off: half", r[:, 0].max().round(1), "| 95%", r[:, 1].max().round(1), "| worst", r[:, 2].max().round(), "in", names[int(r[:, 2].argmax())])


if __name__ == "__main__":
    pick(sys.argv[2]) if sys.argv[1] == "pick" else skins()
