# SPDX-License-Identifier: MIT
"""soften.py <net.npz>: the last touch of the thumb on the clay. Small dents along the lips, under the chin and where strokes meet go, the form stays: the net is smoothed without shrinking (Taubin),
strongly where the skin is plain, hardly at toes, lips' edges and eyes; under the chin the weights too. Then the folds are pressed in (folds.py)."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "kit", "film")]
import fine  # noqa: E402
import folds  # noqa: E402
import shape  # noqa: E402


def near(P, line):
    """How far every corner is from a line of points."""
    d = np.full(len(P), 9.0)
    for a, b in zip(line[:-1], line[1:]):
        t = np.clip((P - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
        d = np.minimum(d, np.linalg.norm(P - a - t[:, None] * (b - a), axis=1))
    return d


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def main():
    path = sys.argv[1]
    z = dict(np.load(path))
    P, F = z["clay.P"].astype(float), z["clay.F"]
    e = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    n = np.maximum(np.bincount(e.ravel(), minlength=len(P)), 1).astype(float)
    side = P * [1, 1, 1]
    side[:, 0] = np.abs(side[:, 0])

    def mean(X):
        return np.stack([(np.bincount(e[:, 0], x[e[:, 1]], len(P)) + np.bincount(e[:, 1], x[e[:, 0]], len(P))) / n for x in X.T], 1)
    lip = near(side, shape.mouth_line())
    eye = np.linalg.norm(side - shape.EYE, axis=1)
    nose = np.linalg.norm(side - [.140, .885, 2.395], axis=1)
    toes = ramp(P[:, 1], .10, .20)
    keep = ramp(lip, .018, .050) * (.30 + .70 * ramp(eye, 1.16 * shape.BALL, 1.75 * shape.BALL)) * ramp(nose, .035, .070) * toes          # what must stay as it is
    head = ramp(P[:, 2], 1.35, 1.60)
    chin = ramp(P[:, 2], 1.72, 1.98) * (1 - ramp(P[:, 1], .56, .64)) * (1 - ramp(P[:, 2], 2.36, 2.44) * .5)
    throat = ramp(P[:, 2], 1.10, 1.40) * (1 - ramp(P[:, 1], .56, .66))
    corner = (1 - ramp(np.linalg.norm(side - [.470, shape.mouth_line()[-1][1], 1.612], axis=1), .030, .085)) * (1 - ramp(P[:, 2], 1.625, 1.665))          # behind the corner of the mouth
    for rounds, w, back in ((40, .9 * corner, .50), (8, .5 * keep + .15, .515), (46, keep * head, .515), (60, throat, .515), (34, chin, 0)):
        w = np.clip(w, 0, 1)[:, None]
        for _ in range(rounds):
            P = P + .50 * w * (mean(P) - P)
            P = P - back * w * (mean(P) - P)
    # where the head's clay ends on the neck, and the shoulder on the chest: one form, no edge; the flank's furrows run out softly below
    x, y, w = side.T
    neck = ramp(w, .93, 1.10) * (1 - ramp(w, 1.50, 1.62)) * ramp(lip, .025, .075) * (1 - ramp(x, .50, .60)) * (1 - ramp(eye, .20, .12))
    flank = ramp(w, -1.05, -.85) * (1 - ramp(w, .50, .66)) * ramp(y, .34, .44) * (1 - ramp(y, .60, .74)) * ramp(x, .30, .40) * (1 - ramp(x, .60, .66))
    end = shape.mouth_line()[-1]
    below = (1 - ramp(near(side, [end + [-.004, -.030, -.012], end + [-.030, -.120, -.030]]), .030, .075)) * ramp(lip, .004, .014)
    for rounds, k in ((220, neck), (70, flank), (150, below)):
        for _ in range(rounds):
            P = P + .55 * k[:, None] * (mean(P) - P)
    mid = np.abs(z["clay.P"][:, 0]) < 1e-5
    P[mid, 0] = 0
    J, W = z["clay.J"].astype(int), z["clay.W"].astype(float)
    full = np.zeros((len(P), len(z["names"])))
    np.add.at(full, (np.arange(len(P))[:, None], J), W)
    use = np.flatnonzero(full[throat > .02].sum(0))
    q = full[:, use]
    for _ in range(24):
        q = q + .5 * throat[:, None] * (mean(q) - q)
    full[:, use] = q
    P, F, full = folds.press(P, F, fine.normals(P, F), full, fine.normals)
    J, W = fine.K.few(full)
    N = fine.normals(P, F)
    z["clay.bend"], z["clay.wide"] = fine.bends(P, F, N)
    z |= {"clay.F": F, "clay.J": J, "clay.W": W, "clay.N": N.astype("f4"), "clay.P": P.astype("f4")}
    names = [str(n) for n in z["names"]]                                                           # for the model: how much of a corner is a leg's, a foot's, a pad's
    for what, joints in (("leg", ("shoulder", "upper_arm", "forearm", "forefoot", "f_", "pelvis_hip", "thigh", "lower_leg", "hind_foot", "r_", "arm_root", "elbow", "hip_root", "knee")), ("foot", ("forefoot", "f_", "hind_foot", "r_")), ("pad", ("f_pad", "r_pad"))):
        z["clay." + what] = (np.isin(J, [i for i, n in enumerate(names) if n.startswith(joints)]) * W).sum(1).astype("f4")
    np.savez_compressed(path, **z)


if __name__ == "__main__":
    main()
