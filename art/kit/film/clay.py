# SPDX-License-Identifier: MIT
"""The clay of an animal as one mesh that bends with its joints, for a film before there is a model:

  python3 art/kit/film/clay.py <folder of the clay scripts> <animal.build> <the sculpting tool, built> <work> <out.npz> [cell, metres]

The clay is strokes hung on joints (art/mounts, art/dragon/clayfile.py). Every corner of the mesh takes the joints of the strokes it lies on, the nearer the more, and shares them with its neighbours."""
import importlib
import os
import subprocess
import sys

import numpy as np

COLOURS = dict(clay=(.27, .26, .245), eye=(.03, .025, .02), horn=(.30, .27, .22), claw=(.10, .09, .085), shell=(.37, .35, .30), snag=(.26, .24, .20), tooth=(.72, .66, .52), fur=(.27, .26, .245), lid=(.24, .23, .215), iris=(.27, .29, .15), pupil=(.012, .012, .012), nostril=(.008, .006, .006), rim=(.05, .04, .035))
SOFT = .035                                                       # metres over which one stroke hands over to the next
KEEP = 4                                                          # joints a corner


def rings(q, n):
    """The stroke's rings, close enough that the nearest one is as good as the nearest place."""
    t, u = np.linspace(0, 1, len(q["P"])), np.linspace(0, 1, n)
    f = lambda X: np.stack([np.interp(u, t, X[:, k]) for k in range(X.shape[1])], 1)
    return f(q["P"]), f(q["S"]), f(q["U"]), f(q["R"]), f(q["W"])


def hang(c, X, both=False):
    """Weights of the places X on the joints of the clay's rig. both: the strokes already stand on both sides (a clay in a pose)."""
    W = np.full((len(X), len(c.rig.names)), 0.0)
    for q in c.s:
        if q["op"] != "U":
            continue
        for mirrored in (False, True):
            if mirrored and (both or np.abs(q["P"][:, 0]).max() < 1e-6):
                continue
            P, S, U, R, w = rings(q, max(len(q["P"]) * 2, 24) if len(q["P"]) > 1 else 1)
            f = np.array([-1 if mirrored else 1, 1, 1])
            P, S, U = P * f, S * f, U * f
            w = c.right(w) if mirrored else w
            big = R[:, :3].max()
            near = np.all((X > P.min(0) - big - .15) & (X < P.max(0) + big + .15), axis=1)
            i = np.flatnonzero(near)
            for part in np.array_split(i, max(1, len(i) // 4000)):
                if not len(part):
                    continue
                D = X[part][:, None] - P[None]
                k = np.linalg.norm(D, axis=2).argmin(1)
                d = D[np.arange(len(part)), k]
                a, b = np.einsum("ij,ij->i", d, S[k]), np.einsum("ij,ij->i", d, U[k])
                along = np.sqrt(np.maximum((d ** 2).sum(1) - a * a - b * b, 0))
                rb = np.where(b > 0, R[k, 1], R[k, 2])
                rho = np.sqrt((a / R[k, 0]) ** 2 + (b / rb) ** 2 + (along / R[k, :3].min(1)) ** 2)
                far = (rho - 1) * np.minimum(R[k, 0], rb)
                W[part] += np.exp(-np.maximum(far, 0) / SOFT)[:, None] ** 2 * w[k] + 1e-9 * w[k]
    return W / np.maximum(W.sum(1, keepdims=True), 1e-12)


def share(W, F, rounds):
    """Every corner takes half of what its neighbours have."""
    e = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    n = np.bincount(e.ravel(), minlength=len(W))[:, None]
    for _ in range(rounds):
        S = np.zeros_like(W)
        for k in np.flatnonzero(W.max(0) > 1e-4):
            S[:, k] = np.bincount(e[:, 0], W[e[:, 1], k], len(W)) + np.bincount(e[:, 1], W[e[:, 0], k], len(W))
        W = W * .5 + S / np.maximum(n, 1) * .5
    return W


def few(W):
    J = np.argsort(-W, axis=1)[:, :KEEP]
    w = np.take_along_axis(W, J, 1)
    return J.astype("i2"), (w / w.sum(1, keepdims=True)).astype("f4")


def main():
    folder, one, tool, work, out, *more = sys.argv[1:]
    sys.path.insert(0, os.path.abspath(folder))
    animal, build = one.split(".")
    c = importlib.import_module(animal).body(build)
    os.makedirs(work, exist_ok=True)
    c.write(f"{work}/{one}.txt")
    lo = np.min([(q["P"] - q["R"].max()).min(0) for q in c.s if q["op"] == "U"], 0) - .1              # strokes of the left side stand for the right one too: the box has to hold both
    hi = np.max([(q["P"] + q["R"].max()).max(0) for q in c.s if q["op"] == "U"], 0) + .1
    lo[0] = -max(hi[0], -lo[0])
    hi[0] = -lo[0]
    subprocess.run([tool, "skin", f"{work}/{one}.txt", f"{work}/{one}", more[0] if more else ".022", "0", *(f"{x:.3f}" for x in (*lo, *hi))], check=True)
    P, F = np.load(f"{work}/{one}.P.npy").astype(float), np.load(f"{work}/{one}.F.npy")
    wide = P[:, 0].min(), P[:, 0].max()
    assert abs(sum(wide)) < .05, f"one side of the clay is missing: x {wide}"
    J, W = few(share(hang(c, P), F, 6))
    z = {"names": np.array(c.rig.names), "head": np.array(c.rig.head), "tip": np.array(c.rig.tip), "parent": np.array([-1 if q is None else q for q in c.rig.parent]), "seat": np.array(c.rig.seat) + [0, c.q.get("seat_up", 0), 0], "clay.P": P.astype("f4"), "clay.F": F.astype("i4"), "clay.J": J, "clay.W": W, "clay.colour": COLOURS["clay"]}
    kinds = {}
    for q in c.parts:
        for r in {True: (0, 1), "R": (1,)}.get(q["side"], (0,)):
            kinds.setdefault(q["kind"], []).append((q["P"] * [-1, 1, 1] if r else q["P"], q["F"][:, ::-1] if r else q["F"], c.right(q["W"]) if r else q["W"]))
    for k, L in kinds.items():
        at = np.cumsum([0] + [len(p) for p, _, _ in L])
        J, W = few(np.vstack([w for _, _, w in L]))
        z |= {f"{k}.P": np.vstack([p for p, _, _ in L]).astype("f4"), f"{k}.F": np.vstack([f + a for (_, f, _), a in zip(L, at)]).astype("i4"), f"{k}.J": J, f"{k}.W": W, f"{k}.colour": COLOURS[k]}
    np.savez_compressed(out, **z)
    print(one, len(P), "corners,", len(F), "triangles; parts", {k: len(z[f"{k}.P"]) for k in kinds}, "seat", z["seat"].round(3))


if __name__ == "__main__":
    main()
