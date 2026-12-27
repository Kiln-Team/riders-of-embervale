# SPDX-License-Identifier: MIT
"""Where on the leopard things lie: her trunk, neck, head and tail as surfaces (shapes.Shell) over the skin at rest."""
import numpy as np

from .shapes import Shell

MID = 1.22                                                                                  # how high the trunk's middle lies, as in saddle.py
LEGS = "forearm", "forefoot", "f_toe", "f_sole", "lower_leg", "hind_foot", "r_toe", "r_sole"
TAIL = [(0, 1.42, -1.30), (0, 1.31, -1.53), (0, 1.16, -1.74), (0, .99, -1.93), (0, .84, -2.13), (0, .70, -2.35), (0, .60, -2.58), (0, .54, -2.83), (0, .53, -3.08), (0, .59, -3.33), (0, .70, -3.56), (0, .88, -3.74), (0, 1.02, -3.86)]


def line(P):
    P = np.asarray(P, float)
    return np.column_stack([np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))], P])


class Body:
    def __init__(s, skin):
        s.skin = skin
        T = skin.part((*LEGS, "tail", "head", "jaw", "ear", "eye", "lid"))
        s.trunk = Shell(T, [(-2, 0, MID, -2), (2, 0, MID, 2)], -1.34, 1.06, 61, 72, 3, skin.hair)
        s.neck = Shell(skin.part((*LEGS, "tail", "ear", "eye", "lid")), line([(0, 1.44, .86), (0, 1.53, 1.12), (0, 1.62, 1.36), (0, 1.67, 1.52)]), 0, .68, 30, 72, 3, skin.hair)
        s.head = Shell(skin.part(("ear", "eye", "lid", "spine", "neck", "shoulder")), line([(0, 1.64, 1.44), (0, 1.60, 2.14)]), 0, .70, 71, 90, 2)
        s.tail = Shell(skin.part((*LEGS, "pelvis", "spine", "thigh", "neck", "shoulder", "upper")), line(TAIL), 0, 2.9, 88, 36, 2, skin.hair)
