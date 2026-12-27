# SPDX-License-Identifier: MIT
"""What the paint wants to know of every point of the bogback's skin, worked out once from the resting shape:
  hx, hy, hz   place in the head's own measure (see head.py), far off (9) elsewhere
  lips, lipd   along the mouth's line, 0 at the corner, 1 at the hook; metres over it (+) or under it (-); lipk the same as a share of the horn's height there
  hornt        along a horn, 0 at its root, 1 at its tip
  pit, dip     how deep a point lies in what is around it (+) or stands out of it (-), millimetres: over about a finger's breadth, and over a hand's"""
import numpy as np

import head as K
from hide import on_line


def curve(P, n):
    from clayfile import curve as c
    return c(np.asarray(P, float), n)


def deep(P, F, N, rounds):
    """Millimetres that each point lies under the skin drawn smooth."""
    n = len(P)
    a, b = np.r_[F[:, 0], F[:, 1], F[:, 2]], np.r_[F[:, 1], F[:, 2], F[:, 0]]
    cnt = np.maximum(np.bincount(a, minlength=n), 1)
    Q, out, done = P.astype(float), [], 0
    for r in rounds:
        for _ in range(r - done):
            Q = np.stack([np.bincount(a, Q[b, j], n) for j in range(3)], 1) / cnt[:, None]
        done = r
        out.append(np.einsum("ij,ij->i", Q - P, N) * 1e3)
    return out


def head(r, P, beak, horn, low):
    """low: 1 where the point goes with the jaw."""
    o, L, R = K.frame(r)
    X = P * (np.where(P[:, 0] < 0, -1, 1)[:, None] * (1, 0, 0) + (0, 1, 1))
    H = (X - o) @ R / L
    out = {k: v for k, v in zip(("hx", "hy", "hz"), H.T)}
    lip = o + (curve(K.LIP, 60) * L) @ R.T
    s, d, near = on_line(X, lip)
    t = s / s.max()
    up = (X - near) @ R[:, 1]
    tall = np.where(low, np.interp(t, *K.HORN_LOW), np.interp(t, *K.HORN_UP))
    out |= dict(lips=t, lipd=np.where(low, -np.abs(up), up), lipk=np.clip(np.where(low, -up, up) / tall, -.6, 1.6), lipm=s)
    ht = np.zeros(len(P))
    for p, dr, ln, rad in K.HORNS:
        p, dr = o + R @ (np.asarray(p) * L), R @ K.unit(dr)
        v = X - p
        a = v @ dr / (ln * L)
        m = (horn > .5) & (np.linalg.norm(v - (v @ dr)[:, None] * dr, axis=1) < rad * L * 1.8)
        ht[m] = np.clip(a[m], .001, 1)
    return {k: np.asarray(v, "f4") for k, v in (out | dict(hornt=ht)).items()}
