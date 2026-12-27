#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Measures clips as a file holds them, not as they were authored: how far a planted hoof slides over the ground while the game moves the body.

  python3 art/anim/measure.py models/warhorse-clips.glb walk:2.4 trot:4.6 canter:7.5 gallop:12
  clip:ground speed in m/s[:playback speed]
A hoof stands while its lowest corner (toe or heel) is less than 1.2 cm above the ground (y = 0). The slide of a stance is how far that corner drifts from
where it first stood, over the ground, at its worst."""
import math
import sys

import numpy as np

import rig as R
from kit import clipfile

HOOF = R.HOOF


class File(clipfile.File):
    def __init__(self, path):
        super().__init__(path, R.Rig(path))


def corners(f, clip):
    W = f.worlds(clip, list(HOOF.values()))
    out = {}
    for k, j in HOOF.items():
        leg = f.rig.legs[k]
        inv = np.linalg.inv(f.rig.rest[j])
        out[k] = np.array([[(M @ inv @ np.array([*p, 1]))[:3] for p in (leg.T, leg.H)] for M in W[j]])
    return out


def slide(f, clip, v, play=1.0, side=0.0, turn=0.0, limit=.006):
    """A hoof stands while its lowest corner is within `limit` of the ground; one that is already lifting may move. Per hoof: (worst slide of a stance in cm, share of the stride it stands, touch-downs in shares of the clip)."""
    P = corners(f, clip)
    res = {}
    for k, X in P.items():
        X = X[:-1]
        n = len(X)
        dt = 1 / 60 / play
        y = X[:, :, 1].min(1)
        corner = X[:, :, 1].argmin(1)
        down = y < limit
        starts = [i for i in range(n) if down[i] and not down[i - 1]]
        worst, rows = 0.0, []
        for s in starts:
            idx = []
            i = s
            while down[i % n] and i < s + n:
                idx.append(i)
                i += 1
            if len(idx) < 3:
                continue
            # steps of the corner that stands, over the ground
            at = np.zeros(2)
            path = [at.copy()]
            for a, b in zip(idx, idx[1:]):
                c = corner[a % n]
                d = X[b % n, c] - X[a % n, c]
                p = (X[a % n, c] + X[b % n, c]) / 2                                # halfway, so that a step along an arc is not taken for a slide
                w = math.radians(turn)
                ground = np.array([-side - w * p[2], -v + w * p[0]]) * dt          # how the ground goes by under the body
                at = at + np.array([d[0], d[2]]) - ground
                path.append(at.copy())
            path = np.array(path)
            rows.append(np.linalg.norm(path - path[0], axis=1).max() * 100)
        res[k] = (max(rows) if rows else float("nan"), float(down.mean()), [round(s / n, 3) for s in starts], float(y.min()))
    return res


def main():
    f = File(sys.argv[1])
    for a in sys.argv[2:]:
        q = a.split(":")
        v, play = float(q[1]), float(q[2]) if len(q) > 2 else 1.0
        side = float(q[3]) if len(q) > 3 else 0.0
        turn = float(q[4]) if len(q) > 4 else 0.0
        r = slide(f, q[0], v, play, side, turn)
        print(f"{q[0]:12} at {v} m/s x{play}: slide cm " + " ".join(f"{k} {x[0]:5.1f}" for k, x in r.items()) + " | stands " + " ".join(f"{x[1]:.2f}" for x in r.values()) + " | lands " + " ".join(f"{k} {x[2]}" for k, x in r.items()) + " | lowest cm " + " ".join(f"{x[3] * 100:.1f}" for x in r.values()))


if __name__ == "__main__":
    main()
