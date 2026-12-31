# SPDX-License-Identifier: MIT
"""The bright spots on the salamander's back as a map of the sky: where each one lies, how large it is, and which ones a line of light joins."""
import numpy as np
from scipy import ndimage
from scipy.sparse.csgraph import minimum_spanning_tree

from .. import paint
from ..coats import Ember
from .melt import Cover

SADDLE = (-.55, .76)                                                                        # no stars under the saddle and the blanket
WIDE = {"back": .66, "front": .60}


class Sky(Cover):
    def __init__(s, trunk, flesh):
        super().__init__(trunk, flesh, (-3.9, 1.45, 230))
        s.stars, s.lines = [], []
        for name, z0, z1, most in (("back", -3.45, SADDLE[0], .52), ("front", SADDLE[1], 1.38, .46)):
            z, a = np.meshgrid(np.arange(z0, z1, .0125), np.arange(-WIDE[name], WIDE[name], .0125), indexing="ij")
            f = -s.free(z, a)
            what, n = ndimage.label(ndimage.binary_opening(f > .004, iterations=1))
            got = []
            for k in range(1, n + 1):
                on = what == k
                size = float(np.sqrt(on.sum() * .0125 ** 2 / np.pi))
                if size < .036:
                    continue
                i = np.unravel_index(np.argmax(np.where(on, ndimage.gaussian_filter(f, 2), -1)), f.shape)
                got.append((float(z[i]), float(a[i]), size))
            got.sort(key=lambda q: -q[2])
            keep = []
            for q in got:                                                                    # two that nearly touch are one star
                if all(np.hypot(q[0] - p[0], q[1] - p[1]) > .115 for p in keep):
                    keep.append(q)
            P = np.array([q[:2] for q in keep])
            D = np.hypot(*(P[:, None] - P[None]).transpose(2, 0, 1))
            T = minimum_spanning_tree(np.where(D < most, D + 1e-6, 0)).toarray()
            o = len(s.stars)
            s.lines += [(o + int(i), o + int(j)) for i, j in zip(*np.nonzero(T))]
            s.stars += keep

    def free(s, z, a):
        """metres to the nearest bright spot (negative: on it)"""
        P = s.at(z, a)
        return -paint.spots(P.reshape(-1, 3).astype("f4"), Ember).reshape(P.shape[:-1])
