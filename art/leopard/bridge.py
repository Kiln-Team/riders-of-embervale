# SPDX-License-Identifier: MIT
"""The furrow on the bridge of the leopard's nose, shallower and softer; not one other thing moves: bridge.py <sculpted.npz> <leopard.npz> <out.npz>
sculpted: the skin before face.pull (the same corners in the same order). Skin and roots of the hair go out along the skin's normal by the difference between the new furrow (face.relief) and the old one (here); the hair turns with the skin."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import coat  # noqa: E402
import face  # noqa: E402
from face import bell, ramp  # noqa: E402


def before(H):
    """The two lines of face.relief as they were until 8 PM on December 23."""
    x, y, z = abs(H[:, 0]), H[:, 1], H[:, 2]
    front = ramp(z, .36, .50)
    return (-.007 * bell(x, .018) * ramp(y, -.045, .0) * ramp(y, .13, .08) + .012 * bell(x - .050, .020) * ramp(y, -.055, -.01) * ramp(y, .12, .06)) * front


def main():
    src, old, out = sys.argv[1:4]
    q0, q = dict(np.load(src, allow_pickle=True)), dict(np.load(old, allow_pickle=True))
    c = coat.Coat(q0, only=True)
    i = c.names.index("head")
    B = np.stack([[1., 0, 0], c.hy, c.hz])
    X = q0["clay.P"].astype(float)
    H = (X - c.head[i]) @ B.T / c.size
    share = lambda *k: (q0["clay.W"].astype(float) * np.array([n.startswith(k) for n in c.names])[q0["clay.J"].astype(int)]).sum(1)  # noqa: E731
    eye = np.sqrt((abs(H[:, 0]) - .166) ** 2 + (H[:, 1] - .083) ** 2 + (H[:, 2] - .575) ** 2)
    d = (face.bridge(H) - before(H)) * ramp(eye, .060, .074) * (1 - share("ear")) * ramp(H[:, 2], .02, .16) * share("head", "jaw", "ear", "eye", "lid") * c.size
    D = c.VN * d[:, None]
    P = q["clay.P"].astype(float)
    N0, N1 = c.normals(P)[0], c.normals(P + D)[0]
    k = np.flatnonzero(np.linalg.norm(D, axis=1) > 1e-6)
    print("skin: moved", len(k), "of", len(P), "corners, at most", round(1000 * np.linalg.norm(D, axis=1).max(), 2), "mm; head length", round(c.size, 3), "m")
    q["clay.P"] = (P + D).astype("f4")
    R = q["fur.root"].astype(float)
    lo, hi = P[k].min(0) - .004, P[k].max(0) + .004
    f = np.flatnonzero(((R > lo) & (R < hi)).all(1))
    near = np.flatnonzero(((P > lo - .02) & (P < hi + .02)).all(1))
    dist, j = coat.nearest(R[f], P[near], 4)
    w = 1 / np.maximum(dist, 1e-5) ** 2
    w /= w.sum(1, keepdims=True)
    mix = lambda V: (V[near][j] * w[..., None]).sum(1)  # noqa: E731
    a, b, move = coat.unit(mix(N0)), coat.unit(mix(N1)), mix(D)
    ax, cs = np.cross(a, b), (a * b).sum(1, keepdims=True)
    turn = lambda v: v * cs + np.cross(ax, v) + ax * (ax * v).sum(1, keepdims=True) / (1 + cs)  # noqa: E731
    keep = np.linalg.norm(move, axis=1) > 1e-6
    f, move = f[keep], move[keep]
    ax, cs = ax[keep], cs[keep]
    q["fur.root"][f] = (R[f] + move).astype("f4")
    for n in ("fur.n", "fur.d"):
        q[n][f] = turn(q[n][f].astype(float)).astype("f4")
    print("hair: moved", len(f), "of", len(R), "strands")
    np.savez_compressed(out, **q)


if __name__ == "__main__":
    main()
