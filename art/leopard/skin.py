# SPDX-License-Identifier: MIT
"""How the leopard's skin hangs on its joints. The clay (kit/tries/lean.py) was weighted for one stance: the fold from flank to knee went all with the thigh and stood out as a spike when the leg
swung forward. Here thigh and upper arm let go of the trunk's skin little by little, as loose skin does, and the weights run softly over hip, shoulder and joints.

  python3 art/leopard/skin.py [FOLDER]     lean.npz and lean.c.npz -> clay/fine.npz and clay/quick.npz

Shoulder blades take the skin over their upper edge along, so one sees them rise; outer and inner toes get joints of their own (bones.py).

As a module: better(names, P, F, J, W), for any body that stands as the clay does."""
import os
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bones  # noqa: E402

OUT = Path(os.environ.get("LEOPARD_OUT", "out/mounts/leopard"))
KIT = OUT.parent / "kit/film"

# where the trunk's skin begins, seen from the side: the limb's axis (y, z), how far in front of and behind it its own flesh goes at the top and at the bottom, and over how much the skin lets go
LIMBS = (("thigh", ("lower_leg", "hind_foot", "r_toe"), (1.36, -1.03), (.88, -.745), (.10, .10), (.14, .12), (.27, .24)),
         ("upper_arm", ("forearm", "forefoot", "f_toe"), (1.15, .93), (.80, .62), (.10, .09), (.10, .07), (.20, .20)))
# where it runs softly: middle, how far round it, over how much of the skin (metres)
SOFT = (((.20, 1.20, -.62), .42, .085), ((.06, 1.00, -.80), .32, .07), ((.18, 1.50, -1.02), .34, .085), ((.14, 1.25, -1.32), .26, .06), ((.20, 1.30, .60), .42, .085), ((.10, .92, .66), .30, .07),
        ((.10, 1.70, .70), .34, .085), ((.12, 1.20, 1.12), .34, .085), ((.26, .88, -.76), .15, .035), ((.225, .475, -1.27), .11, .025), ((.235, .80, .62), .14, .035), ((.225, .28, .73), .10, .025),
        ((.0, 1.50, -1.30), .30, .06))


def smooth(x, a, b):
    x = np.clip((x - a) / (b - a), 0, 1)
    return x * x * (3 - 2 * x)


def full(n, J, W):
    D = np.zeros((len(J), n))
    np.add.at(D, (np.arange(len(J))[:, None].repeat(J.shape[1], 1), J), W)
    return D / np.maximum(D.sum(1, keepdims=True), 1e-12)


def four(D):
    J = np.argsort(-D, axis=1)[:, :4]
    W = np.take_along_axis(D, J, 1)
    W[W < .004] = 0
    return np.where(W > 0, J, 0), W / W.sum(1, keepdims=True)


def better(names, P, F, J, W):
    """-> the names of all joints, joints and weights of every point, four each."""
    names, P = [*names, *(n for n in bones.toes() if n not in names)], np.asarray(P, float)
    at = {n: i for i, n in enumerate(names)}
    P1, one = np.unique(P.round(5), axis=0, return_inverse=True)            # points that lie on each other stay together
    one = one.ravel()
    D = np.zeros((len(P1), len(names)))
    D[one] = full(len(names), np.asarray(J), np.asarray(W, float))
    F1 = one[np.asarray(F)]
    trunk = [at[n] for n in names if n == "pelvis" or n.startswith(("spine", "neck", "tail"))]
    for s, sg in (("L", 1), ("R", -1)):
        side = sg * P1[:, 0]
        for limb, below, top, end, front, back, ease in LIMBS:
            top, end = np.array(top), np.array(end)
            a = (end - top) / np.linalg.norm(end - top)
            n = np.array([-a[1], a[0]]) * (1 if -a[1] > 0 else -1)          # up
            n = n if limb == "thigh" else -n                                 # the side of the limb the belly is on: ahead of the thigh, behind the upper arm
            q = P1[:, 1:] - top
            u, v = np.clip(q @ a / np.linalg.norm(end - top), 0, 1), q @ n
            edge = front[0] + (front[1] - front[0]) * u
            hold = 1 - smooth(v, edge - .02, edge + ease[0])
            hold *= 1 - .75 * smooth(-(q @ a), .02, .22)                     # above the joint
            inner = smooth(side, .02, .12)                                   # under the belly the two sides meet
            j = at[f"{limb}_{s}"]
            keep = D[:, j] * hold * (inner + (1 - inner) * .5)
            free = D[:, j] - keep
            rest = D[:, trunk] + 1e-9 * np.exp(-((P1[:, 2:3] - _z(names, trunk, P1, D)) / .12) ** 2)
            D[:, trunk] += rest / rest.sum(1, keepdims=True) * free[:, None]
            D[:, j] = keep
    E = np.unique(np.sort(np.vstack([F1[:, [0, 1]], F1[:, [1, 2]], F1[:, [2, 0]]]), axis=1), axis=0)
    E = E[E[:, 0] != E[:, 1]]
    A, B = np.r_[E[:, 0], E[:, 1]], np.r_[E[:, 1], E[:, 0]]
    order = np.argsort(A, kind="stable")
    A, B = A[order], B[order]
    count = np.bincount(A, minlength=len(P1)).astype(float)
    has = np.flatnonzero(count)
    begins = np.r_[0, np.cumsum(count[has]).astype(int)[:-1]]
    edge2 = np.bincount(A, ((P1[A] - P1[B]) ** 2).sum(1), len(P1)) / np.maximum(count, 1)
    far = np.zeros(len(P1))                                                  # over how much of the skin: each round of averaging goes on by about an edge, squared
    for c, r, much in SOFT:
        d = np.linalg.norm(np.abs(P1) * [1, 1, 0] + P1 * [0, 0, 1] - np.array(c), axis=1)
        far = np.maximum(far, much * (1 - smooth(d, r * .45, r)))
    rounds = np.ceil(2 * far ** 2 / np.maximum(edge2, 1e-9))
    used = np.flatnonzero(D.max(0) > 0)
    X = D[:, used]
    for i in range(int(rounds.max())):
        k = np.minimum(np.maximum(rounds - i, 0), 1)[has, None] * .5
        X[has] += k * (np.add.reduceat(X[B], begins, axis=0) / count[has, None] - X[has])
    D[:, used] = X
    for s, sg in (("L", 1), ("R", -1)):
        side, y, z = sg * P1[:, 0], P1[:, 1], P1[:, 2]
        j = at[f"shoulder_{s}"]
        top = .92 * smooth(side, .015, .10) * (1 - smooth(side, .24, .34)) * smooth(y, 1.48, 1.66) * smooth(z, .36, .54) * (1 - smooth(z, .70, .90))
        more = np.maximum(D[:, j], top)
        D *= ((1 - more) / np.maximum(1 - D[:, j], 1e-9))[:, None]
        D[:, j] = more
        for paw, (x, _, ahead) in bones.TOES.items():
            whole = D[:, at[f"{paw}_{s}"]].copy()
            for way, k in (("out", 1), ("in", -1)):
                off = k * (side - x)
                part = whole * (.35 * smooth(off, .0, .03) + .65 * smooth(off, .066, .098)) * smooth(z, ahead - .04, ahead + .07)
                D[:, at[f"{paw}_{way}_{s}"]] = part
                D[:, at[f"{paw}_{s}"]] -= part
    return names, *four(D[one])


def _z(names, trunk, P, D):
    """How far ahead the skin of each joint of the trunk lies."""
    w = D[:, trunk]
    return (w * P[:, 2:3]).sum(0) / np.maximum(w.sum(0), 1e-9)


def main():
    to = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT / "clay"
    to.mkdir(parents=True, exist_ok=True)
    for src, name in (("lean.c.npz", "quick.npz"), ("lean.npz", "fine.npz")):
        z = dict(np.load(KIT / src))
        z["names"], z["clay.J"], z["clay.W"] = better([str(n) for n in z["names"]], *(z["clay." + k] for k in "PFJW"))
        np.savez_compressed(to / name, **z)
        print(to / name, flush=True)


if __name__ == "__main__":
    main()
