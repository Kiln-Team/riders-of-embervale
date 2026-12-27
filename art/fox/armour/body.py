# SPDX-License-Identifier: MIT
"""Where on the fox things lie: surfaces (shapes.Shell) over the skin at rest with the cushion of its fur on it, for the armor lies on the fur and not in it."""
import numpy as np

from .shapes import Shell

LEGS = "forearm", "forefoot", "f_toe", "f_sole", "lower_leg", "hind_foot", "r_toe", "r_sole"
TAIL = [(0, 1.50, -1.02), (0, 1.42, -1.16), (0, 1.37, -1.36), (0, 1.28, -1.55), (0, 1.18, -1.74), (0, 1.12, -1.95), (0, 1.09, -2.15), (0, 1.08, -2.35), (0, 1.10, -2.55), (0, 1.17, -2.75), (0, 1.24, -2.92)]


def line(P):
    P = np.asarray(P, float)
    return np.column_stack([np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))], P])


class Body:
    def __init__(s, skin):
        s.skin = skin
        s.trunk = Shell(skin.part((*LEGS, "tail", "head", "jaw", "ear", "eye")), [(-2, 0, 1.47, -2), (2, 0, 1.47, 2)], -1.28, .62, 60, 72, 3)
        s.front = Shell(skin.part((*LEGS, "tail", "head", "jaw", "ear", "eye", "pelvis", "thigh")), line([(0, 1.45, .28), (0, 1.48, .48), (0, 1.55, .72), (0, 1.66, .94), (0, 1.78, 1.12), (0, 1.86, 1.24)]), 0, 1.08, 60, 72, 3)
        s.head = Shell(skin.part(("ear", "eye", "spine", "shoulder")), line([(0, 1.86, 1.14), (0, 1.83, 1.50), (0, 1.72, 2.22)]), 0, 1.05, 90, 90, 2)
        s.tail = Shell(skin.part((*LEGS, "pelvis", "spine", "thigh", "neck", "shoulder", "upper")), line(TAIL), 0, 2.0, 80, 48, 2)
