# SPDX-License-Identifier: MIT
"""A sculpted skin for a film animal, made the way the dragon's is (art/dragon/fields.py, sculpt.sh): clay -> an even net -> for every corner how its scales are -> plates set by hand -> every scale a thing of its own
-> the net cut finely and really raised. h = Hide(folder, clay); h.net(cell, sizes, box); set h.f[...] and h.flow; h.plate(...); h.make(step) -> P, F, detail, triangle, place in it."""
import os
import subprocess

import numpy as np

A = np.asarray
SIZE, LONG, OVER, KEEL, DOME, DEPTH, LIFT, SPREAD, S, T, RING, RINGW, ROW, ROWW, MICRO = range(15)
TOOL = os.environ.get("FORGE2", "out/mounts/kit/film/rebuild/forge2")
ip = lambda x, *t: np.interp(x, [a for a, _ in t], [b for _, b in t])  # noqa: E731
bell = lambda d, r: np.exp(-(A(d) / r) ** 2)  # noqa: E731
rows = lambda X: X / np.maximum(np.linalg.norm(X, axis=-1, keepdims=True), 1e-9)  # noqa: E731


def tool(*a):
    q = subprocess.run([TOOL, *map(str, a)], capture_output=True, text=True)
    print(q.stdout.strip()[-300:], q.stderr.strip()[-300:], flush=True)
    if q.returncode:
        raise SystemExit(f"forge2 {a[0]} ended with {q.returncode}")


def on_line(P, C):
    """For every place the nearest one on the line C: how far along (in C's own length), its index, the distance, and the line's place there."""
    P, C = A(P, float), A(C, float)
    a, d = C[:-1], np.diff(C, axis=0)
    l = np.linalg.norm(d, axis=1)
    s0 = np.r_[0, np.cumsum(l)]
    best, along, at = np.full(len(P), 9e9), np.zeros(len(P)), np.zeros((len(P), 3))
    for i in range(len(d)):
        t = np.clip((P - a[i]) @ d[i] / max(l[i] ** 2, 1e-12), 0, 1)
        q = a[i] + t[:, None] * d[i]
        e = np.linalg.norm(P - q, axis=1)
        m = e < best
        best[m], along[m], at[m] = e[m], s0[i] + t[m] * l[i], q[m]
    return along, best, at


def heal(P, F, rounds=14):
    """Little faults of the sculpting: folded triangles, and single pits or grains where all around is smooth. Only they and their neighbours are drawn smooth. -> the points, which ones were touched."""
    P, n = P.astype(float).copy(), len(P)
    a, b = np.r_[F[:, 0], F[:, 1], F[:, 2]], np.r_[F[:, 1], F[:, 2], F[:, 0]]
    cnt = np.maximum(np.bincount(a, minlength=n) + np.bincount(b, minlength=n), 1)
    mean = lambda V: np.stack([np.bincount(a, V[b, j], n) + np.bincount(b, V[a, j], n) for j in range(V.shape[1])], 1) / cnt[:, None]  # noqa: E731
    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-14)  # noqa: E731
    t = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(t[:, j], 3), n) for j in range(3)], 1)
    for _ in range(4):
        N = unit(N + mean(N))
    bad = np.zeros(n, bool)
    bad[F[np.einsum("ij,ij->i", unit(t), N[F[:, 0]]) < -.40]] = True
    h = np.abs(np.einsum("ij,ij->i", mean(P) - P, N))[:, None]
    wide = h
    for _ in range(7):
        wide = mean(wide)
    e = np.sqrt(np.linalg.norm(t, axis=1).mean())
    bad |= (h > 5.5 * (wide + .02 * e))[:, 0]
    free = bad.copy()
    for _ in range(3):
        k = free[a] | free[b]
        free[a[k]] = free[b[k]] = True
    for _ in range(rounds):
        P[free] = (.35 * P + .65 * mean(P))[free]
    return P, free


class Hide:
    def __init__(s, folder, clay, seed=4):
        s.W, s.c, s.PL, s.SC, s.rng = folder, clay, [], [], np.random.default_rng(seed)
        os.makedirs(os.path.dirname(folder) or ".", exist_ok=True)
        clay.write(folder + ".txt", None)

    def net(s, cell, sizes, box=None, rounds=6, half=1, keep=False):
        W = s.W
        if not keep or not os.path.exists(W + ".n.P.npy"):
            tool("skin", W + ".txt", W + ".raw", cell, half, *([f"{x:.4f}" for x in (*box[0], *box[1])] if box else []))
            open(W + ".sizes.txt", "w").write("\n".join(sizes) + "\n")
            tool("remesh", W + ".txt", W + ".raw", W + ".sizes.txt", W + ".n", rounds)
        s.P, s.F, s.N = (np.load(f"{W}.n.{k}.npy") for k in "PFN")
        s.P = s.P.astype(float)
        if box:                                                     # where the box cuts the animal the tool closes the hole with a fan: away with it
            s.F = s.F[np.max([np.linalg.norm(s.P[s.F[:, i]] - s.P[s.F[:, (i + 1) % 3]], axis=1) for i in range(3)], 0) < .05]
        tool("labels", W + ".txt", W + ".n.P.npy", W + ".lab.npy")
        s.lab, n = np.load(W + ".lab.npy"), len(s.P)
        e = np.vstack([s.F[:, [0, 1]], s.F[:, [1, 2]], s.F[:, [2, 0]]])
        s.a, s.b = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
        s.d = np.bincount(s.a, minlength=n) + 1.
        s.f, s.flow, s.half = np.zeros((n, 15)), np.zeros((n, 3)), half
        s.f[:, LONG], s.f[:, SPREAD], s.f[:, RINGW], s.f[:, ROWW], s.f[:, MICRO] = 1.1, 1., .05, .03, .0004
        return s

    def even(s, X, k=8):
        X = A(X, float)
        one = X.ndim == 1
        X = X[:, None] if one else X
        for _ in range(k):
            X = np.stack([(np.bincount(s.a, X[s.b, j], len(X)) + X[:, j]) / s.d for j in range(X.shape[1])], 1)
        return X[:, 0] if one else X

    def put(s, m, **kw):
        for k, v in kw.items():
            s.f[m, globals()[k]] = v[m] if np.ndim(v) else v

    def settle(s, bare):
        """Evens the values out; bare: 1 where there are no scales (horn, mouth)."""
        s.f[:, SIZE] = np.exp(s.even(np.log(np.maximum(s.f[:, SIZE], 1e-3)), 5))
        s.bare = s.even(bare, 1)
        for k in (LONG, OVER, KEEL, DOME, SPREAD, RING, RINGW, ROW, ROWW, MICRO):
            s.f[:, k] = s.even(s.f[:, k], 3)
        big = s.f[:, SIZE]
        s.f[:, DEPTH] = np.minimum(.0085, .20 * big) * (1 - s.bare)
        s.f[:, LIFT] = np.minimum(.0120, .24 * big) * (1 - s.bare)
        for k in (DOME, KEEL, OVER):
            s.f[:, k] *= 1 - s.bare
        fl = s.even(s.flow, 10)
        fl -= s.N * np.einsum("ij,ij->i", fl, s.N)[:, None]
        s.fl = rows(s.even(rows(fl), 3))
        if s.half:
            s.fl[np.abs(s.P[:, 0]) < 1e-6, 0] = 0

    def plate(s, at, w, l, over=.2, keel=0., dome=.12, lift=None, depth=None, fw=None, only=None, mid=False, even=.07):
        """One scale set by hand: half width and half length in metres; fw: where its free edge points."""
        k = np.arange(len(s.P)) if only is None else np.where(only)[0]
        k = k[np.linalg.norm(s.P[k] - A(at, float), axis=1).argmin()]
        o = s.P[k].copy()
        o[0] = 0 if mid else o[0]
        w, l = w * s.rng.uniform(1 - even, 1 + even), l * s.rng.uniform(1 - even, 1 + even)
        d = s.fl[k] if fw is None else rows(A(fw, float))
        m = min(w, l)
        s.PL.append((*o, *(d * ((0, 1, 1) if mid else (1, 1, 1))), w, l, over, keel, dome, .16 * m if depth is None else depth, .22 * m if lift is None else lift, 0, 0, 0 if mid or not s.half else 1))

    def scar(s, pts, w, d, side=1):
        k = [np.linalg.norm(s.P - A(p, float), axis=1).argmin() for p in pts]
        C = s.P[k] * (side, 1, 1)
        s.SC.append(f"{len(C)} {w} {d} " + " ".join("%.4f" % v for v in C.ravel()))

    def bend(s, B):
        """For every corner of the whole net (both sides) how the joints' movement B [joint, 3, 4] carries it; tie() first."""
        W = np.where(s.right[:, None], s.tiedR[s.src], s.tied[s.src])
        return np.einsum("ij,jkl->ikl", W / W.sum(1, keepdims=True), A(B, float))

    def make(s, step, seed=7, box=None, left=1., warp=None, pose=None):
        """pose: the joints' movement at the moment the skin is to be cut in (as the film shows it): the scales are laid and cut on the bent animal and every point is carried back afterwards (back()), so nothing is
        stretched there. warp(places, right, src, triangles) -> places, normals: changes one side only (damage). left: how much coarser the animal's left side may be, when the film only sees the right one."""
        W, P, F = s.W, s.P, s.F
        n, X = len(P), A((-1, 1, 1.))
        PL = list(s.PL) + [(-a[0], *a[1:3], -a[3], *a[4:]) for a in s.PL if a[15]]
        PL = A(PL, float).reshape(-1, 16)
        PL[:, 15] = 0
        if s.half:                                                  # both sides as one net, joined along the middle
            rim = np.abs(P[:, 0]) < 1e-6
            other = np.cumsum(~rim) - 1 + n
            other[rim] = np.where(rim)[0]
            k = ~rim
            s.src, s.right = np.r_[np.arange(n), np.where(k)[0]], np.r_[np.zeros(n, bool), np.ones(k.sum(), bool)]
            sg = np.where(s.right[:, None], X, 1.)
            WP, WN, fl = P[s.src] * sg, s.N[s.src] * sg, s.fl[s.src] * sg
            WF = np.vstack([F, other[F][:, ::-1]])
        else:
            s.src, s.right, WP, WN, fl, WF = np.arange(n), np.zeros(n, bool), P, s.N, s.fl, F
        if warp:
            WP, WN = warp(WP, s.right, s.src, WF)
        if pose is not None:
            M = s.bend(pose)
            WP = np.einsum("ijk,ik->ij", M[:, :, :3], WP) + M[:, :, 3]
            f_ = np.cross(WP[WF[:, 1]] - WP[WF[:, 0]], WP[WF[:, 2]] - WP[WF[:, 0]])
            WN = rows(np.stack([np.bincount(WF.ravel(), np.repeat(f_[:, j], 3), len(WP)) for j in range(3)], 1))
            fl = np.einsum("ijk,ik->ij", M[:, :, :3], fl)
            fl = rows(fl - WN * np.einsum("ij,ij->i", fl, WN)[:, None])
            rest = P[s.src] * sg if s.half else P
            for a in PL:                                            # the scales set by hand go along
                k = np.linalg.norm(rest - a[:3], axis=1).argmin()
                a[:3], a[3:6] = M[k, :, :3] @ a[:3] + M[k, :, 3], M[k, :, :3] @ a[3:6]
        s.WP, s.WF = WP, WF
        step = np.broadcast_to(A(step, float), n)[s.src] * np.where(s.right | (WP[:, 0] < .03), 1., left)
        for k, v, t in (("P", WP, "f4"), ("F", WF, "i4"), ("N", WN, "f4"), ("fields", s.f[s.src], "f4"), ("flow", fl, "f4"), ("step", step, "f4")):
            np.save(f"{W}.w.{k}.npy", np.ascontiguousarray(v.astype(t)))
        np.save(W + ".plates.npy", PL.astype("f4"))
        open(W + ".w.scars.txt", "w").write("\n".join(s.SC) + "\n")
        w = W + ".w"
        clay = W + ".txt" if pose is None else "-"
        tool("sow", w, w, clay, W + ".plates.npy", W + ".seeds.npy", seed)
        lo, hi = box or ((-30,) * 3, (30,) * 3)
        tool("sculpt", w, w, clay, W + ".seeds.npy", W + ".s", w + ".step.npy", *lo, *hi)
        return s.weld()

    def weld(s):
        """The finely cut triangles as one closed net: points that two triangles share become one, at the mean of their places."""
        W = s.W
        P, F, tri, bar, det = (np.load(f"{W}.s.{k}.npy") for k in ("P", "F", "tri", "bar", "det"))
        T_ = s.WF[tri]
        z = bar < 1e-5
        nz = z.sum(1)
        n = len(s.WP)
        q = np.round(bar * 5040).astype(np.int64)
        key = np.full(len(P), -1, np.int64)
        c = nz == 2
        key[c] = np.take_along_axis(T_[c], bar[c].argmax(1)[:, None], 1)[:, 0]
        e = np.where(nz == 1)[0]
        o = z[e].argmax(1)
        i, j = (o + 1) % 3, (o + 2) % 3
        r = np.arange(len(e))
        a, b, sa = T_[e][r, i], T_[e][r, j], q[e][r, i]
        sw = a > b
        a, b, sa = np.where(sw, b, a), np.where(sw, a, b), np.where(sw, 5040 - sa, sa)
        key[e] = n + (a.astype(np.int64) * n + b) * 5041 + sa
        inside = np.where(key < 0)[0]
        key[inside] = (1 << 62) + inside
        _, first, to = np.unique(key, return_index=True, return_inverse=True)
        cnt = np.bincount(to)
        Q = np.stack([np.bincount(to, P[:, k]) / cnt for k in range(3)], 1)
        F = to[F]
        F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]
        s.first = first
        s.det, s.tri, s.bar = det[first], tri[first], bar[first]
        print("SKIN DONE", len(Q), "points", len(F), "triangles", flush=True)
        return Q, F

    def back(s, Q, J, W, B):
        """The points cut on the bent animal, carried back to where they are at rest, by the same joints that will bend them again."""
        M = np.einsum("ij,ijkl->ikl", W / W.sum(1, keepdims=True), A(B, float)[J])
        return np.linalg.solve(M[:, :, :3], (Q - M[:, :, 3])[:, :, None])[:, :, 0]

    def tie(s, c, loose=None, rounds=160):
        """What every net corner hangs on, from the clay's strokes. loose: 0..1 for every net corner, where skin is not tied to one bone but stretches over a hand's breadth."""
        from kit.film import clay as K
        W = K.share(K.hang(c, s.P), s.F, 3)
        if loose is not None:
            W2 = W
            for _ in range(rounds // 40):
                W2 = K.share(W2, s.F, 40)
            m = np.clip(loose, 0, 1)[:, None]
            W = W * (1 - m) + W2 * m
        Wr = c.right(W)
        mid = np.abs(s.P[:, 0]) < 1e-6
        W[mid] = (W[mid] + Wr[mid]) / 2
        s.tied, s.tiedR = W, Wr

    def weigh(s, c, loose=None, rounds=160):
        """After make(): for every fine point the joints it hangs on and how much (four each)."""
        from kit.film import clay as K
        if not hasattr(s, "tied"):
            s.tie(c, loose, rounds)
        W, Wr = s.tied, s.tiedR
        W = np.where(s.right[:, None], Wr[s.src], W[s.src]).astype("f4")
        T_, J, V_ = s.WF[s.tri], [], []
        for k in np.array_split(np.arange(len(T_)), max(1, len(T_) // 60000)):
            j, v = K.few(np.einsum("ijk,ij->ik", W[T_[k]], s.bar[k].astype("f4")))
            J.append(j), V_.append(v)
        return np.vstack(J), np.vstack(V_)
