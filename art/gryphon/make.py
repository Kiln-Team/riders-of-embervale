# SPDX-License-Identifier: MIT
"""The gryphon from its strokes to one file for looking and for everything after it:

  python3 art/gryphon/make.py <the sculpting tool, built> <work folder> <out.npz> [--fine] [--no-wings] [--no-plumage] [--level N]

out.npz is what art/kit/film reads (clay.py): names, head, tip, parent, seat and PART.P .F .J .W .colour, and .D, where it was drawn before the neck sank (shape.settled). The parts: clay (the skin), beak, claw, eye, and with them feather (wings.py), plume (plumage.py) and the tack (tack.py)."""
import argparse
import subprocess
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "kit/film")]
import clay as K  # noqa: E402
import shape  # noqa: E402

COLOURS = dict(clay=(.27, .26, .245), beak=(.20, .19, .175), claw=(.10, .09, .085), eye=(.03, .025, .02), lid=(.10, .08, .06), feather=(.25, .24, .225), plume=(.29, .28, .262), hair=(.17, .165, .155), cloak=(.25, .24, .225), leather=(.13, .115, .10), cloth=(.20, .12, .11), metal=(.34, .32, .28))


def forge(tool, c, work, name, cell, lo, hi):
    c.write(f"{work}/{name}.txt")
    subprocess.run([tool, "skin", f"{work}/{name}.txt", f"{work}/{name}", str(cell), "0", *(f"{x:.3f}" for x in (*lo, *hi))], check=True, stdout=subprocess.DEVNULL)
    return np.load(f"{work}/{name}.P.npy").astype(float), np.load(f"{work}/{name}.F.npy")


def boxed(c, room=.1):
    lo = np.min([(q["P"] - q["R"][:, :3].max()).min(0) for q in c.s if q["op"] == "U"], 0) - room
    hi = np.max([(q["P"] + q["R"][:, :3].max()).max(0) for q in c.s if q["op"] == "U"], 0) + room
    lo[0], hi[0] = -hi[0], hi[0]
    return lo, hi


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


def smoothed(P, F, much, rounds=10):
    """Takes the rings off that strokes leave, without shrinking what is thin; much: 0 to 1 a corner."""
    e = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    n = np.bincount(e.ravel(), minlength=len(P))[:, None]
    for i in range(2 * rounds):
        S = np.stack([np.bincount(e[:, 0], P[e[:, 1], k], len(P)) + np.bincount(e[:, 1], P[e[:, 0], k], len(P)) for k in range(3)], 1) / np.maximum(n, 1)
        P = P + (S - P) * (much[:, None] * (.60 if i % 2 == 0 else -.62))
    return P


def loose(P, F, W, cell, wide=.20):
    """Shares the pull of a leg that reaches back over the whole flank: without it a strip of two hands' breadth is drawn out to five times its length, and its hairs with it."""
    from scipy import sparse
    m = shape.flank(P)
    k = np.flatnonzero(m > 0)
    at = np.full(len(P), -1)
    at[k] = np.arange(len(k))
    f = at[F]
    f = f[(f >= 0).all(1)]
    i, j = f.ravel(), f[:, [1, 2, 0]].ravel()
    A = sparse.csr_matrix((np.ones(2 * len(i), "f4"), (np.r_[i, j], np.r_[j, i])), (len(k),) * 2)
    A.data[:] = 1
    A = sparse.diags((1 / np.maximum(np.asarray(A.sum(1)).ravel(), 1)).astype("f4")) @ A
    c = np.flatnonzero(W[k].max(0) > .002)
    X, b = W[k][:, c].astype("f4"), (.6 * m[k, None]).astype("f4")
    for _ in range(round((wide / cell) ** 2 / .36)):
        X = X + b * (A @ X - X)
    fifth = np.sort(X, 1)[:, -5:-4]                                                          # a corner has four joints: what the fifth has is taken from all, so none of them ends with a jump
    X = np.maximum(X - fifth * np.clip(4 * m[k, None], 0, 1), 0)
    W = W.copy()
    W[np.ix_(k, c)] = X
    return W / W.sum(1, keepdims=True)


def calm(P):
    """How much of that a place takes: all of it on the body, hardly any on the head and the toes."""
    s = lambda x, a, b: np.clip((x - a) / (b - a), 0, 1)
    face = s(P[:, 1], 2.15, 2.30) * s(P[:, 2], 1.15, 1.30)
    feet = s(P[:, 1], .24, .12)
    ears = s(P[:, 1], 2.55, 2.60)
    return 1 - .85 * np.maximum(np.maximum(face, feet), ears)


def winged(r, level=0):
    """Both wings of the glide, on their own joints, which stand after the body's in `names`."""
    import gfeathers as feathers
    parts = feathers.build(level)
    names = list(r.names)
    P, F, J, W, at = [], [], [], [], 0
    for side, x in (("L", 1), ("R", -1)):
        for q in parts:
            w = np.zeros((len(q["P"]), len(names)))
            for j, s in q["W"].items():
                w[:, names.index(feathers.G.NAME(j, side))] = s
            j, w = K.few(w)
            P.append(q["P"] * [x, 1, 1]), F.append((q["I"] if x > 0 else q["I"][:, ::-1]) + at), J.append(j), W.append(w)
            at += len(q["P"])
    return np.vstack(P), np.vstack(F), np.vstack(J), np.vstack(W)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("tool"), ap.add_argument("work"), ap.add_argument("out")
    for k in ("fine", "no-wings", "no-plumage"):
        ap.add_argument(f"--{k}", action="store_true")
    ap.add_argument("--level", type=int, default=0)
    o = ap.parse_args()
    Path(o.work).mkdir(parents=True, exist_ok=True)
    c = shape.body()
    P, F = forge(o.tool, c, o.work, "body", .006 if o.fine else .013, *boxed(c))
    used, F = np.unique(F, return_inverse=True)                                                                                                             # the tool leaves a corner or two that no triangle has
    P, F = P[used], F.reshape(-1, 3)
    P = smoothed(P, F, calm(P), 40 if o.fine else 14)
    W = loose(P, F, K.share(K.hang(c, P), F, 14 if o.fine else 6), .006 if o.fine else .013)
    J, w = K.few(W)
    r, end, M = c.rig, shape.rig(), shape.settled(c.rig)
    z = {"names": np.array(end.names), "head": np.array(end.head), "tip": np.array(end.tip), "parent": np.array(end.parent), "seat": np.array(end.seat)}

    def put(name, P, F, J, W):
        z[f"{name}.D"] = np.asarray(P, "f4")                                                             # where it is drawn: the places the paint is told by
        P = np.einsum("nk,nkab,nb->na", np.asarray(W, float), M[J][:, :, :3], np.c_[P, np.ones(len(P))])                       # from how it is drawn to how it stands
        z.update({f"{name}.P": np.asarray(P, "f4"), f"{name}.F": np.asarray(F, "i4"), f"{name}.J": J, f"{name}.W": W, f"{name}.colour": COLOURS[name]})
    put("clay", P, F, J, w)
    bits = []
    for which in ("up", "low"):
        b = shape.beak(which)
        Pb, Fb = forge(o.tool, b, o.work, "beak_" + which, .0032, *boxed(b, .02))
        bits.append((Pb, Fb, np.full(len(Pb), r.i("head" if which == "up" else "jaw"))))
    at = np.cumsum([0] + [len(q[0]) for q in bits])
    j = np.concatenate([q[2] for q in bits])
    put("beak", np.vstack([q[0] for q in bits]), np.vstack([q[1] + a for q, a in zip(bits, at)]), np.stack([j] + [0 * j] * 3, 1).astype("i2"), np.stack([1. + 0 * j] + [0. * j] * 3, 1).astype("f4"))
    kinds = {}
    for q in c.parts:
        for m in {True: (0, 1)}.get(q["side"], (0,)):
            kinds.setdefault(q["kind"], []).append((q["P"] * [-1, 1, 1] if m else q["P"], q["F"][:, ::-1] if m else q["F"], c.right(q["W"]) if m else q["W"]))
    for k, L in kinds.items():
        at = np.cumsum([0] + [len(p) for p, _, _ in L])
        put(k, np.vstack([p for p, _, _ in L]), np.vstack([f + a for (_, f, _), a in zip(L, at)]), *K.few(np.vstack([w for _, _, w in L])))
    if not o.no_wings:
        put("feather", *winged(r, o.level))
    if not o.no_plumage:
        import plumage
        for k, (Pp, Fp, uv, Wp, Np, own) in plumage.build(c, P, normals(P, F), F, W, o.level).items():
            put(k, Pp, Fp, *K.few(Wp))
            z[k + ".UV"], z[k + ".N"], z[k + ".own"] = uv.astype("f4"), Np.astype("f4"), own.astype("f4")
    np.savez_compressed(o.out, **z)
    print("gryphon", {k[:-2]: (len(z[k]), len(z[k[:-2] + ".F"])) for k in z if k.endswith(".P")}, len(r.names), "joints")


if __name__ == "__main__":
    main()
