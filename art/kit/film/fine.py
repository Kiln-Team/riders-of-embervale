# SPDX-License-Identifier: MIT
"""From strokes to the film's net: sculpted fine, then a new net with small triangles where the shape is fine and large ones where nobody looks, both sides, joints and weights, and what the paint needs to
know of every corner (how the skin bends there, near and wide).

  python3 fine.py <folder> <file.build> <the tool> <work folder> <out.npz> [cell] [part of all sizes]

The file may name SIZES (base line of remesh.h) and FAR/NEAR: (place, radius, fade, size), and pose(c) -> {joint: 4x4 against rest}, the same on both
sides: it is sculpted like that and laid back into the rest pose with the inverse of its own weights. Out: like clay.py, and clay.bend (mean curvature, 1/m, + bulges out), clay.wide (the same over a hand's breadth), clay.N."""
import importlib
import os
import subprocess
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clay as K  # noqa: E402


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([sum(np.bincount(F[:, k], n[:, a], len(P)) for k in range(3)) for a in range(3)], 1)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


def spread(x, e, n, rounds):
    for _ in range(rounds):
        s = np.bincount(e[:, 0], x[e[:, 1]], len(x)) + np.bincount(e[:, 1], x[e[:, 0]], len(x))
        x = .5 * x + .5 * s / n
    return x


def bends(P, F, N):
    """How much the skin bends at every corner, from the normals along the edges; near, and over a hand's breadth."""
    e = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    d = P[e[:, 1]] - P[e[:, 0]]
    k = np.einsum("ij,ij->i", N[e[:, 1]] - N[e[:, 0]], d) / np.maximum((d ** 2).sum(1), 1e-10)
    n = np.maximum(np.bincount(e.ravel(), minlength=len(P)), 1)
    b = (np.bincount(e[:, 0], k, len(P)) + np.bincount(e[:, 1], k, len(P))) / n
    return spread(b, e, n, 1).astype("f4"), spread(b, e, n, 14).astype("f4")


def main():
    folder, one, tool, work, out, *more = sys.argv[1:]
    sys.path.insert(0, os.path.abspath(folder))
    name, build = one.split(".")
    mod = importlib.import_module(name)
    c = mod.body(build)
    os.makedirs(work, exist_ok=True)
    w, cell, big = f"{work}/{one}", more[0] if more else ".012", float(more[1]) if len(more) > 1 else 1
    M = np.tile(np.eye(4), (len(c.rig.names), 1, 1))
    posed = getattr(mod, "pose", None)
    if posed:
        for n, m in posed(c).items():
            M[c.rig.i(n)] = m
    c.write(w + ".txt", M if posed else None)
    us = [q for q in c.s if q["op"] == "U"]
    if posed:                                                                         # the strokes where they stand in that pose, both sides
        X, us_ = np.array((-1, 1, 1.)), []
        for q in us:
            for W_, f in ((q["W"], 1),) + (((c.right(q["W"]), X),) if np.abs(q["P"][:, 0]).max() > 1e-6 else ()):
                P, S, U = c.moved(W_, M, q["P"] * f, (q["S"] * f, q["U"] * f))
                us_.append(dict(q, P=P, S=S, U=U, W=W_))
        us = us_
    lo, hi = np.min([(q["P"] - q["R"].max()).min(0) for q in us], 0) - .08, np.max([(q["P"] + q["R"].max()).max(0) for q in us], 0) + .08
    lo[0] = -.02
    run = lambda *a: subprocess.run([tool, *map(str, a)], check=True)  # noqa: E731
    run("skin", w + ".txt", w + ".raw", cell, 1, *(f"{x:.3f}" for x in (*lo, *hi)))
    base = [float(x) for x in getattr(mod, "SIZES", "base .014 .06 .5 .3").split()[1:]]
    S = ["base " + " ".join(f"{x:.4f}" for x in (base[0] * big, base[1] * big, *base[2:]))]
    for word, rows in (("atleast", getattr(mod, "FAR", ())), ("at", getattr(mod, "NEAR", ()))):
        S += [f"{word} " + " ".join(f"{x:.4f}" for x in (*p, r, f, s * big)) for p, r, f, s in rows]
    open(w + ".sizes.txt", "w").write("\n".join(S) + "\n")
    run("remesh", w + ".txt", w + ".raw", w + ".sizes.txt", w + ".net", 8)
    P, F = np.load(w + ".net.P.npy").astype(float), np.load(w + ".net.F.npy").astype(int)
    if posed:
        class Stands:
            s, rig, right = us, c.rig, c.right
        W = K.share(K.hang(Stands, P, True), F, 3)
    else:
        W = K.share(K.hang(c, P), F, 3)
    mid = np.abs(P[:, 0]) < 1e-5                                                      # the other side; the corners on the middle are shared
    to = np.where(mid, np.arange(len(P)), len(P) + np.cumsum(~mid) - 1)
    Wr = c.right(W)
    W[mid] = (W[mid] + Wr[mid]) / 2
    P, F, W = np.vstack([P, P[~mid] * (-1, 1, 1)]), np.vstack([F, to[F][:, ::-1]]), np.vstack([W, Wr[~mid]])
    N = normals(P, F)
    near, wide = bends(P, F, N)
    J, W = K.few(W)
    r = c.rig
    if posed:
        B = np.einsum("pk,pkab->pab", W.astype(float), M[J.astype(int)])
        P = np.linalg.solve(B[:, :3, :3], (P - B[:, :3, 3])[..., None])[..., 0]
    z = {"names": np.array(r.names), "head": np.array(r.head), "tip": np.array(r.tip), "parent": np.array([-1 if q is None else q for q in r.parent]), "seat": np.array(r.seat) + [0, c.q.get("seat_up", 0), 0],
         "clay.P": P.astype("f4"), "clay.F": F.astype("i4"), "clay.J": J, "clay.W": W, "clay.colour": np.array(K.COLOURS["clay"]), "clay.N": N.astype("f4"), "clay.bend": near, "clay.wide": wide}
    kinds = {}
    for q in c.parts:
        for m in {True: (0, 1), "R": (1,)}.get(q["side"], (0,)):
            kinds.setdefault(q["kind"], []).append((q["P"] * [-1, 1, 1] if m else q["P"], q["F"][:, ::-1] if m else q["F"], c.right(q["W"]) if m else q["W"]))
    for k, L in kinds.items():
        at = np.cumsum([0] + [len(p) for p, _, _ in L])
        J, W = K.few(np.vstack([x for _, _, x in L]))
        long = np.concatenate([np.linalg.norm(p - p[0], axis=1) / max(np.linalg.norm(p - p[0], axis=1).max(), 1e-9) for p, _, _ in L])      # 0 at the root of a thorn, 1 at its point
        z |= {f"{k}.P": np.vstack([p for p, _, _ in L]).astype("f4"), f"{k}.F": np.vstack([f + a for (_, f, _), a in zip(L, at)]).astype("i4"), f"{k}.J": J, f"{k}.W": W, f"{k}.colour": np.array(K.COLOURS[k]), f"{k}.long": long.astype("f4")}
    np.savez_compressed(out, **z)
    print(one, len(P), "corners,", len(F), "triangles; parts", {k: len(z[f"{k}.F"]) for k in kinds}, "bend", np.percentile(near, (2, 25, 50, 75, 98)).round(1))


if __name__ == "__main__":
    main()
