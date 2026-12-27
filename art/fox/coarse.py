# SPDX-License-Identifier: MIT
"""The fox's skin for the two farthest levels, made out of the finest one so that it holds in every pose.

  python3 art/fox/coarse.py            $PELT_OUT/skins.npz (needs layers.npz there)

The first ones were simplified in the standing pose only: at the top of the pounce their long triangles cut through each other and tufts floated over the back. Here a corner goes only where all of the
poses can spare it, measured on the outside of the fur (from afar the skin itself is the cushion). Corners are taken away, never moved, so what stays keeps its joints and its place in the picture;
at a seam of the picture a corner goes along the seam or not at all. The way is the leopard's (art/leopard/coarse.py)."""
import heapq
import os
import sys
import time
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent)]
import pelt  # noqa: E402
from kit import glb  # noqa: E402

MANY = {2: 7600, 3: 3800}                                                 # triangles of coat and face together
T0 = time.time()


def say(*a):
    print(f"SKIN {time.time() - T0:4.0f} s", *a, flush=True)


def turn(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def bones(each=7):
    """The joints' matrices of `each` pictures of every clip."""
    doc, blob = glb.read(pelt.MODEL / "fox-clips.glb")
    ref, rb = glb.read(pelt.MODEL / "fox.glb")
    names = [ref["nodes"][i]["name"] for i in ref["skins"][0]["joints"]]
    IB = glb.numbers(ref, rb, ref["skins"][0]["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    up = {c: i for i, n in enumerate(doc["nodes"]) for c in n.get("children", [])}
    ix = {n.get("name"): i for i, n in enumerate(doc["nodes"])}
    out, said = [], []
    for a in doc["animations"]:
        V = {(c["target"]["node"], c["target"]["path"]): glb.numbers(doc, blob, a["samplers"][c["sampler"]]["output"], True) for c in a["channels"]}
        long = max(len(v) for v in V.values())
        for k in np.unique(np.linspace(0, long - 1, each).astype(int)):
            done = {}

            def world(i):
                if i not in done:
                    n = doc["nodes"][i]
                    get = lambda path, plain: np.array(V[i, path][min(k, len(V[i, path]) - 1)] if (i, path) in V else n.get(path, plain), float)  # noqa: E731
                    M = np.eye(4)
                    M[:3, :3] = turn(get("rotation", (0, 0, 0, 1))) * get("scale", (1, 1, 1))
                    M[:3, 3] = get("translation", (0, 0, 0))
                    done[i] = world(up[i]) @ M if i in up else M
                return done[i]
            out.append(np.array([world(ix[n]) @ IB[j] for j, n in enumerate(names)])[:, :3]), said.append(f"{a['name']}@{k}")
    return np.array(out), said


def posed(P, J, W, B):
    M = np.einsum("pk,pkab->pab", W, B[J])
    return np.einsum("pab,pb->pa", M[:, :, :3], P) + M[:, :, 3]


def near(A, B):
    """A laid on B as a whole."""
    a, b = A - A.mean(0), B - B.mean(0)
    u, _, v = np.linalg.svd(a.T @ b)
    return a @ (u @ np.diag([1, 1, np.sign(np.linalg.det(u @ v))]) @ v) + B.mean(0)


def pick(A, count=10):
    """The poses that differ most from each other: standing first, then always the one farthest from all chosen."""
    B, names = bones()
    k = np.random.default_rng(1).choice(len(A["P"]), 500, replace=False)
    X = np.array([posed(A["P"][k], A["J"][k], A["W"][k], b) for b in B])
    far = lambda Y: np.array([np.percentile(np.linalg.norm(near(x, Y) - Y, axis=1), 80) for x in X])  # noqa: E731
    d, took = far(A["P"][k]), []
    while len(took) < count - 1:
        took.append(int(d.argmax()))
        d = np.minimum(d, far(X[took[-1]]))
    say(len(B), "poses, taken:", [names[i] for i in took], "the farthest left out stands", round(float(d.max()) * 1000), "mm away")
    return np.array([np.tile(np.eye(4)[:3], (B.shape[1], 1, 1)), *B[took]]), ["rest", *[names[i] for i in took]]


def skins():
    old, z = pelt.parts_of(pelt.MODEL / "fox.glb"), np.load(pelt.OUT / "layers.npz")
    A = {k: np.concatenate([old["coat"][k], old["face"][k]]) for k in ("P", "N", "UV", "J", "W")}
    n0 = len(old["coat"]["P"])
    F = np.concatenate([old["coat"]["F"], old["face"]["F"] + n0])
    S = np.concatenate([z["layer_1.B"], z["layer_face.B"]]).astype(float)          # the outside of the fur
    assert len(S) == len(A["P"])
    B, names = pick(A)
    _, one, v_of = np.unique(np.round(A["P"] * 2e5).astype(int), axis=0, return_index=True, return_inverse=True)
    v_of = v_of.ravel()
    M = np.stack([np.bincount(v_of, S[:, k]) for k in range(3)], 1) / np.bincount(v_of)[:, None]
    X = np.stack([posed(M, A["J"][one], A["W"][one], b) for b in B], 1)          # place, pose, xyz
    n, K = X.shape[:2]
    R = A["P"][one]
    face, eye = np.zeros(n, bool), old["eye"]["P"]
    face[v_of[n0:]] = True
    ear, d = R[:, 1] > 2.12, pelt.cKDTree(eye).query(R)[0]
    leg = R[:, 1] < 1.0
    heavies = {2: 1 + 2 * face + 3 * ear + 5 * pelt.ramp(.07 - d, 0, .05) + 2 * (R[:, 1] < .14), 3: 1 + 3. * ear * (1 - face) + 5 * leg * (R[:, 2] > -1.5)}          # what counts: near the face, farther off the shape and its thin legs
    faces, VF, V = [list(f) for f in F], [set() for _ in range(n)], v_of[F]
    ok = (V[:, 0] != V[:, 1]) & (V[:, 1] != V[:, 2]) & (V[:, 0] != V[:, 2])
    alive = ok.copy()
    for i in np.flatnonzero(ok):
        for a in V[i]:
            VF[a].add(int(i))
    # how far a corner may go from the planes round it, pose by pose
    Q, P3 = np.zeros((n, K, 4, 4)), X[V]
    cr = np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0])
    ar = np.linalg.norm(cr, axis=-1)
    N = cr / np.maximum(ar, 1e-12)[..., None]
    pl = np.concatenate([N, -(N * P3[:, 0]).sum(-1, keepdims=True)], -1)
    q4 = pl[..., None] * pl[..., None, :] * (ar[:, :1, None, None] / 2)
    for k in range(3):
        np.add.at(Q, V[ok][:, k], q4[ok])
    edges, rim = {}, 0
    for i in np.flatnonzero(ok):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            edges.setdefault((min(V[i][a], V[i][b]), max(V[i][a], V[i][b])), []).append(int(i))
    for (a, b), fs in edges.items():
        if len(fs) == 1:                                                  # an open edge keeps its line
            e = X[b] - X[a]
            m = pelt.unit(np.cross(e, N[fs[0]]))
            p = np.concatenate([m, -(m * X[a]).sum(-1, keepdims=True)], -1)
            w = 4 * (e ** 2).sum(-1)[:, None, None]
            Q[a] += w * p[:, :, None] * p[:, None]
            Q[b] += w * p[:, :, None] * p[:, None]
            rim += 1
    size, X1 = np.einsum("nkii->n", Q[..., :3, :3]) / K, np.concatenate([X, np.ones((n, K, 1))], -1)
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
        return nb, heavy[u] * np.einsum("nki,kij,nkj->n", y, Q[u], y) + .0016 * size[u] * ((X[nb] - X[u]) ** 2).sum(-1).max(1)          # and no long thin ones

    def allowed(u, v):
        shared = [f for f in VF[u] if any(v_of[w] == v for w in faces[f])]
        if not 1 <= len(shared) <= 2 or len(set(around(u)) & set(around(v))) != len(shared):
            return None
        if len(shared) == 2 and any(len(VF[u] & VF[w]) == 1 for w in around(u)):          # from an open edge only along it
            return None
        to = {}
        for f in shared:
            a, b = next(w for w in faces[f] if v_of[w] == u), next(w for w in faces[f] if v_of[w] == v)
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
            c = (o * m).sum(-1) / np.maximum(lo * lm, 1e-14)
            if c[:, 0].min() < .35 or (c < -.2).any() or lm[:, 0].min() < 1e-9:
                return None
        return shared, to, rest
    stamp, heap, heavy = np.zeros(n, int), [], heavies[2]

    def push(u):
        e = costs(u)[1]
        if len(e):
            heapq.heappush(heap, (float(e.min()), int(u), int(stamp[u])))
    left, out = int(alive.sum()), {}
    for level in sorted(MANY):
        heavy, stamp, heap = heavies[level], stamp + 1, []
        for u in range(n):
            if VF[u]:
                push(u)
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
                v = int(nb[i])
                got = allowed(u, v)
                if got is None:
                    continue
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
            out |= {f"{level}.{name}.{k}": A[k][use] for k in ("P", "N", "UV", "J", "W")} | {f"{level}.{name}.F": g.reshape(-1, 3), f"{level}.{name}.at": use - lo}
        say("level", level, {k: len(out[f"{level}.{k}.F"]) for k in ("coat", "face")})
    np.savez(pelt.OUT / "skins.npz", **out)
    check(A, S, F, n0, out, B, names)


def check(A, S, F, n0, new, B, names):
    """How far the finest cushion's corners stand from the coarse one, in every pose: the levels as they were (skin against skin) and these."""
    rng = np.random.default_rng(1)
    for level in sorted(MANY):
        old = pelt.parts_of(pelt.MODEL / f"fox_lod{level}.glb")
        for who in ("before", "now"):
            rows = []
            for b in B:
                L = []
                for p, lo in (("coat", 0), ("face", n0)):
                    m = old[p] if who == "before" else {k: new[f"{level}.{p}.{k}"] for k in ("J", "W", "F")} | {"P": S[lo + new[f"{level}.{p}.at"]]}
                    Y, f = posed(m["P"], m["J"], m["W"], b), m["F"]
                    a = np.linalg.norm(np.cross(Y[f[:, 1]] - Y[f[:, 0]], Y[f[:, 2]] - Y[f[:, 0]]), axis=1)
                    t = rng.choice(len(f), 160000 if p == "coat" else 40000, p=a / a.sum())
                    L.append((Y[f[t]] * rng.dirichlet((1, 1, 1), len(t))[..., None]).sum(1))
                d = pelt.cKDTree(np.concatenate(L)).query(posed(A["P"] if who == "before" else S, A["J"], A["W"], b), workers=pelt.CORES)[0]
                rows.append(1000 * np.percentile(d, (50, 95, 99.8)))
            r = np.array(rows)
            say("level", level, who.ljust(6), "mm off: half", r[:, 0].max().round(1), "| 95%", r[:, 1].max().round(1), "| worst", r[:, 2].max().round(), "in", names[int(r[:, 2].argmax())])


if __name__ == "__main__":
    os.environ.setdefault("OMP_NUM_THREADS", "4")
    skins()
