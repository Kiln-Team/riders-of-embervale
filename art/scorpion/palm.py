"""palm.py FILE.npz: smooths the palms between the fingers; the sculpt leaves a dimple there that looks like an eye."""
import sys

import numpy as np


def main():
    q = dict(np.load(sys.argv[1]))
    names = [str(n) for n in q["names"]]
    P, F, N = q["clay.P"].astype(float), q["clay.F"], q["clay.N"].astype(float)
    J, W = q["clay.J"].astype(int), q["clay.W"].astype(float)
    soft = np.zeros(len(P))
    for s in "LR":
        a, b = names.index("claw_3_" + s), names.index("claw_finger_" + s)
        t = q["tip"][a] - q["head"][a]
        ln = np.linalg.norm(t)
        t = t / ln
        on = (W * ((J == a) | (J == b))).sum(1) > .5
        u = ((P - q["head"][a]) @ t) / ln
        ramp = lambda x, l, h: np.clip((x - l) / (h - l), 0, 1)  # noqa: E731
        soft = np.maximum(soft, on * ramp(u, .52, .60) * ramp(-u, -.83, -.76) * ramp(N @ t, .05, .45))
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    e = np.concatenate([e, e[:, ::-1]])
    many = np.maximum(np.bincount(e[:, 0], minlength=len(P)), 1)[:, None]
    mean = lambda X: np.stack([np.bincount(e[:, 0], X[e[:, 1], k], len(P)) for k in range(X.shape[1])], 1) / many  # noqa: E731
    for _ in range(6):
        soft = np.maximum(soft * .5 + .5 * mean(soft[:, None])[:, 0], 0)
    soft = np.clip(soft * 1.2, 0, 1)
    Q = P.copy()
    for _ in range(140):
        Q += (mean(Q) - Q) * soft[:, None] * .6
    fn = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]])
    n = np.stack([np.bincount(F.ravel(), np.repeat(fn[:, k], 3), len(Q)) for k in range(3)], 1)
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
    m = soft > .02
    q["clay.P"], q["clay.N"] = Q.astype("f4"), np.where(m[:, None], n, N).astype("f4")
    q["clay.bend"] = (q["clay.bend"] * (1 - .8 * soft)).astype("f4")
    np.savez_compressed(sys.argv[1], **q)
    print("palms:", m.sum(), "points, moved up to", np.abs(Q - P).max().round(3), "m")


main()
