# SPDX-License-Identifier: MIT
"""The beast's skin over the salamander, in two pieces (behind the saddle and before it), pieced together from what was left of other hides, with a hole burnt through wherever the salamander glows. How far inside its edge a place lies,
which hide it belongs to and how near the next seam is: functions here, for the model (art/salamander/armour/t1.py) and for the painter (t1_paint.py). Places: z along the animal, a round it from the ridge, metres, positive to its left."""
import numpy as np

from croc.armour.shapes import curve, ss

from .. import paint
from ..coats import Ember
from .melt import Cover, smax

#         z, a, what: "fur" long hair, "pale" bare with spots, "dark" and "raw" bare leather, "quilt" a rag of the quilt
SEEDS = {"pelt0": ((-.60, .13, "fur"), (-.62, -.50, "dark"), (-.60, .62, "fur"), (-.94, .45, "raw"), (-.96, .06, "fur"), (-.98, -.36, "pale"), (-1.00, -.70, "fur"), (-1.24, -.10, "fur"), (-1.24, .46, "fur"), (-1.26, -.52, "fur")),
         "pelt1": ((.86, .47, "pale"), (.84, .02, "fur"), (.80, -.46, "quilt"), (1.10, .20, "fur"), (1.08, -.30, "raw"), (1.12, .58, "fur"), (1.08, -.66, "dark"))}
BRAND = (.865, .490, .80)                                                                   # the hunters' sign on the pale one: where, and how large


class Pelt(Cover):
    CRUMB, HIGH, LOW = .02, .014, .010

    def __init__(s, trunk, flesh, which):
        super().__init__(trunk, flesh, (-1.5, 1.45, 140))
        s.name, s.seeds = which, SEEDS[which]
        s.Z0, s.Z1, s.WIDE = (-.42, -1.34, .78) if which == "pelt0" else (1.30, .66, .78)
        s.hem = curve([-1.4, -1.2, -1.0, -.8, -.6, -.4], [.56, .62, .70, .70, .64, .60]) if which == "pelt0" else curve([.6, .75, .95, 1.10, 1.30], [.60, .64, .70, .66, .58])

    def free(s, z, a):
        """metres to the nearest bright spot (negative: on it)"""
        P = s.at(z, a)
        return -paint.spots(P.reshape(-1, 3).astype("f4"), Ember).reshape(P.shape[:-1])

    def edge(s, a):
        """Where the salamander burnt itself a door: the front edge."""
        a = np.asarray(a, float)
        return 1.205 + .026 * np.sin(a * 9 + 1) + .017 * np.sin(a * 23 + .4) + .008 * np.sin(a * 51)

    def low(s, z, a):
        """metres from the torn lower edge up."""
        k = np.where(np.asarray(a) < 0, 1.7, 0)
        return s.hem(z) + .024 * np.sin(z * 19 + k) + .015 * np.sin(z * 43 + 2 * k) + .007 * np.sin(z * 97 + k) - np.abs(a)

    def inside(s, z, a):
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        if not z.shape:
            return float(s.inside(z[None], a[None])[0])
        f = s.low(z, a)
        if s.name == "pelt1":
            f = -smax(-f, -(s.edge(a) - z), .03)
        return -smax(-f, -(s.free(z, a) - .012 + .005 * np.sin(z * 90 + a * 30) * np.sin(a * 110)), .014)

    def patch(s, z, a):
        """(which hide, metres to the seam, the hide on the other side of it)"""
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        x, y = z + .018 * np.sin(a * 17 + 1) + .008 * np.sin(a * 41), a + .018 * np.sin(z * 19) + .008 * np.sin(z * 47 + 1)
        C = np.array([q[:2] for q in s.seeds])
        d = np.hypot(x[..., None] - C[:, 0], y[..., None] - C[:, 1])
        o = np.argsort(d, -1)
        i, j = o[..., 0], o[..., 1]
        away = np.hypot(C[i, 0] - C[j, 0], C[i, 1] - C[j, 1])
        e = (np.take_along_axis(d, j[..., None], -1)[..., 0] ** 2 - np.take_along_axis(d, i[..., None], -1)[..., 0] ** 2) / (2 * away)
        return i, e, j

    def seams(s, step):
        """Places on the seams with the way across: ((z, a), (dz, da), one side, the other side)"""
        C, out = np.array([q[:2] for q in s.seeds]), []
        for i in range(len(C)):
            for j in range(i + 1, len(C)):
                m, n = (C[i] + C[j]) / 2, C[j] - C[i]
                n = n / np.linalg.norm(n)
                t = np.arange(-.5, .5, step)
                p = m + np.array([-n[1], n[0]]) * t[:, None]
                for _ in range(4):                                                          # onto the seam as it really runs
                    e = np.stack([s.patch(*(p + n * k).T)[0] == i for k in (0,)], 0)[0]
                    k = s.patch(p[:, 0], p[:, 1])
                    on = ((k[0] == i) & (k[2] == j)) | ((k[0] == j) & (k[2] == i))
                    p = p + n * (np.where(e, 1, -1) * k[1] * on)[:, None] * .9
                k = s.patch(p[:, 0], p[:, 1])
                on = (((k[0] == i) & (k[2] == j)) | ((k[0] == j) & (k[2] == i))) & (k[1] < .02)
                out += [(q, n, i, j) for q in p[on]]
        return out

    def furry(s, z, a):
        """0 to 1: how thick the hair is."""
        i, e, _ = s.patch(z, a)
        k = np.array([q[2] == "fur" for q in s.seeds])[i]
        return k * ss(.0, .03, e)


class Under(Pelt):
    """The quilt under it: it looks out below the torn edge, a hand wide."""
    CRUMB, HIGH, LOW = .01, .008, .004

    def inside(s, z, a):
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        if not z.shape:
            return float(s.inside(z[None], a[None])[0])
        l = s.low(z, a)
        f = np.minimum(l + .095 + .022 * np.sin(z * 31 + 1) + .010 * np.sin(z * 71), .07 - l)
        if s.name == "pelt1":
            f = np.minimum(f, s.edge(a) - .03 - z)
        return np.minimum(f, s.free(z, a) - .035)
