# SPDX-License-Identifier: MIT
"""scipy's PchipInterpolator for a machine without scipy, the same curve to the last digits: import pchip before chargefilm.py is asked for a place on her fall."""
import sys, types
import numpy as np


class Pchip:
    def __init__(s, x, y):
        s.x, s.y = x, y = np.asarray(x, float), np.asarray(y, float); h = np.diff(x); d = np.diff(y) / h; m = np.zeros_like(y); a, b = d[:-1], d[1:]; w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]; ok = a * b > 0
        m[1:-1] = np.where(ok, (w1 + w2) / (w1 / np.where(ok, a, 1) + w2 / np.where(ok, b, 1)), 0); m[0], m[-1] = s.end(h[0], h[1], d[0], d[1]), s.end(h[-1], h[-2], d[-1], d[-2]); s.m = m

    @staticmethod
    def end(h0, h1, d0, d1):
        v = ((2 * h0 + h1) * d0 - h0 * d1) / (h0 + h1); return 0. if np.sign(v) != np.sign(d0) else 3 * d0 if np.sign(d0) != np.sign(d1) and abs(v) > 3 * abs(d0) else v

    def __call__(s, u):
        u = np.asarray(u, float); i = np.clip(np.searchsorted(s.x, u, 'right') - 1, 0, len(s.x) - 2); l = s.x[i + 1] - s.x[i]; f = (u - s.x[i]) / l; return s.y[i] * (1 + 2 * f) * (1 - f) ** 2 + s.m[i] * l * f * (1 - f) ** 2 + s.y[i + 1] * f * f * (3 - 2 * f) + s.m[i + 1] * l * f * f * (f - 1)


try: import scipy.interpolate                                                               # noqa: F401
except ImportError: a, b = types.ModuleType('scipy'), types.ModuleType('scipy.interpolate'); b.PchipInterpolator = Pchip; a.interpolate = b; sys.modules.update({'scipy': a, 'scipy.interpolate': b})
