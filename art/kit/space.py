# SPDX-License-Identifier: MIT
"""Turns, places and smooth curves: what every animal's movement is counted with. Knows no animal.

Everything is in glTF model space, metres: +X the animal's left, +Y up, +Z forward. Angles in degrees.
  Rx(+) nose down, Ry(+) turns left, Rz(+) lifts the left side."""
import math

import numpy as np

D = math.pi / 180
I4 = np.eye(4)


def Rx(a):
    c, s = math.cos(a * D), math.sin(a * D)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def Ry(a):
    c, s = math.cos(a * D), math.sin(a * D)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def Rz(a):
    c, s = math.cos(a * D), math.sin(a * D)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def euler(pitch=0.0, yaw=0.0, roll=0.0):
    """Nose up is +pitch, a turn to the left +yaw, the left side up +roll."""
    return Ry(yaw) @ Rx(-pitch) @ Rz(roll)


def about(p, R, t=(0, 0, 0)):
    """Rotates by R about the point p, then moves by t."""
    M = np.eye(4)
    M[:3, :3] = R
    M[:3, 3] = np.asarray(p) - R @ np.asarray(p) + np.asarray(t)
    return M


def at(M, p):
    return M[:3, :3] @ np.asarray(p) + M[:3, 3]


def unit(v):
    return v / np.linalg.norm(v)


def quat(R):
    """Rotation matrix -> quaternion x, y, z, w."""
    m = R
    t = np.trace(m)
    if t > 0:
        s = math.sqrt(t + 1) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4]
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = math.sqrt(max(1e-12, m[i, i] - m[j, j] - m[k, k] + 1)) * 2
        q = [0, 0, 0, (m[k, j] - m[j, k]) / s]
        q[i], q[j], q[k] = s / 4, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s
    q = np.array(q)
    return q / np.linalg.norm(q)


def mat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def slerp(a, b, w):
    d = float(np.dot(a, b))
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        q = a + (b - a) * w
        return q / np.linalg.norm(q)
    th = math.acos(min(1, d))
    return (math.sin((1 - w) * th) * a + math.sin(w * th) * b) / math.sin(th)


def mix(A, B, w, p):
    """Between two rigid moves, for something at the point p."""
    R = mat(slerp(quat(A[:3, :3]), quat(B[:3, :3]), w))
    to = (1 - w) * at(A, p) + w * at(B, p)
    M = np.eye(4)
    M[:3, :3] = R
    M[:3, 3] = to - R @ np.asarray(p)
    return M


def direction(a):
    """Unit vector in (forward, up) of a leg angle: 0 is straight down, + forward."""
    return np.array([math.sin(a * D), -math.cos(a * D)])


class Spline:
    """A smooth curve through knots; the ends' slopes are given, or the curve is periodic, or (default) flat at the ends."""

    def __init__(self, x, y, v0=0.0, v1=0.0, period=None):
        x, y = np.asarray(x, float), np.asarray(y, float)
        self.period = period
        if period is not None:
            n = len(x)
            xs = np.concatenate([x - period, x, x + period])
            ys = np.concatenate([y, y, y])
            self.x, self.y, self.m = xs, ys, self._slopes(xs, ys, 0, 0)
            self.x0, _ = x[0], n
        else:
            self.x, self.y, self.m = x, y, self._slopes(x, y, v0, v1)

    @staticmethod
    def _slopes(x, y, v0, v1):
        n = len(x)
        A, r = np.zeros((n, n)), np.zeros(n)
        A[0, 0] = A[-1, -1] = 1
        r[0], r[-1] = v0, v1
        for i in range(1, n - 1):
            h0, h1 = x[i] - x[i - 1], x[i + 1] - x[i]
            A[i, i - 1], A[i, i], A[i, i + 1] = 1 / h0, 2 * (1 / h0 + 1 / h1), 1 / h1
            r[i] = 3 * ((y[i] - y[i - 1]) / h0 ** 2 + (y[i + 1] - y[i]) / h1 ** 2)
        return np.linalg.solve(A, r)

    def __call__(self, t):
        if self.period is not None:
            t = self.x0 + (t - self.x0) % self.period
        else:
            t = min(max(t, self.x[0]), self.x[-1])
        i = min(max(int(np.searchsorted(self.x, t, "right")) - 1, 0), len(self.x) - 2)
        h = self.x[i + 1] - self.x[i]
        s = (t - self.x[i]) / h
        a, b = self.y[i], self.y[i + 1]
        ma, mb = self.m[i] * h, self.m[i + 1] * h
        return (2 * s ** 3 - 3 * s ** 2 + 1) * a + (s ** 3 - 2 * s ** 2 + s) * ma + (3 * s ** 2 - 2 * s ** 3) * b + (s ** 3 - s ** 2) * mb


def smooth(x, a=0.0, b=1.0):
    """0 before a, 1 after b, with flat ends (acceleration too)."""
    s = min(max((x - a) / (b - a), 0.0), 1.0)
    return s * s * s * (s * (6 * s - 15) + 10)


def bump(x, a, b, c, d):
    """Up from a to b, held to c, down to d."""
    return smooth(x, a, b) * (1 - smooth(x, c, d))
