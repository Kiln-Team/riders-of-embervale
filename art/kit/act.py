# SPDX-License-Identifier: MIT
"""Clips that are not a gait, written as keys: what the trunk does, and for every foot whether it stands on the ground (and where) or hangs free.
A curve holds still between two equal keys, so a planted foot does not creep."""
import numpy as np

from . import body as B
from .space import at, smooth


class Curve:
    """Through (t, value) keys without overshooting them (monotone cubic); flat at both ends."""

    def __init__(self, keys, soft=0.0):
        self.x = np.array([k[0] for k in keys], float)
        self.y = np.array([k[1] for k in keys], float)
        self.soft = soft
        n = len(self.x)
        m = np.zeros(n)
        if n > 2:
            h = np.diff(self.x)
            d = np.diff(self.y) / h
            for i in range(1, n - 1):
                if d[i - 1] * d[i] > 0:
                    w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                    m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
        self.m = m

    def raw(self, t):
        x, y, m = self.x, self.y, self.m
        if t <= x[0]:
            return float(y[0])
        if t >= x[-1]:
            return float(y[-1])
        i = int(np.searchsorted(x, t, "right")) - 1
        h = x[i + 1] - x[i]
        s = (t - x[i]) / h
        if m[i] == 0 and m[i + 1] == 0:              # a move from rest to rest eases like a muscle
            return float(y[i] + (y[i + 1] - y[i]) * smooth(s) * 0.6 + (y[i + 1] - y[i]) * (3 * s * s - 2 * s ** 3) * 0.4)
        return float((2 * s ** 3 - 3 * s ** 2 + 1) * y[i] + (s ** 3 - 2 * s ** 2 + s) * h * m[i] + (3 * s ** 2 - 2 * s ** 3) * y[i + 1] + (s ** 3 - s ** 2) * h * m[i + 1])

    def __call__(self, t):
        if not self.soft:
            return self.raw(t)
        w = (1, 4, 6, 4, 1)
        return sum(k * self.raw(t + (i - 2) * self.soft / 2) for i, k in enumerate(w)) / 16


FOOT = dict(x=0.0, y=0.0, z=0.0, yaw=0.0, pitch=0.0, load=None,       # on the ground: the toe's offset from where it stands at rest, the foot's pitch (+ heel up); a hoof's pastern
            free=0.0, fx=0.0, fy=0.0, fz=0.0, curl=0.0, tuck=0.0,     # free = 1: the leg's end hangs off its place in the trunk's own frame; the foot's fold, a hoof's own fold
            r=0.0, blade=0.0, lift=0.0)                               # how much the knee bends against the elbow, any other leg: how much more its joints bend; the shoulder blade


class Act:
    """trunk: {field: [(t, v), ...]}; feet: {leg: {channel: [(t, v), ...]}}. hy, hz in the trunk move the hip and keep the trunk hung from it (for rearing); where the hip is stands in the
    description, "skeleton": "hip"."""

    def __init__(self, rig, seconds, trunk, feet=None, extra=None, soft=0.05, base=None, heel=False, clear=False, tied=False):
        """heel: a foot that lands heel first rolls about its heel, not about its toe. clear: a foot on its way up or down is lifted as far as it would dip into the ground.
        tied: a foot that stands further off than its leg is long is torn off the ground and comes along; else the leg gets longer."""
        self.rig, self.seconds, self.extra, self.base, self.heel, self.clear, self.tied = rig, seconds, extra, base, heel, clear, tied
        self.hip = {k: Curve(v, soft) for k, v in trunk.items() if k in ("hy", "hz", "fy", "fz")}
        self.trunk = {k: Curve(v, soft) for k, v in trunk.items() if k not in self.hip}
        self.feet = {k: {} for k in rig.legs}
        for k, ch in (feet or {}).items():
            for name, keys in ch.items():
                if name not in FOOT:
                    raise KeyError(name)
                self.feet[k][name] = Curve(keys, soft if name in ("load", "curl", "tuck", "r", "blade", "lift") else 0.0)

    def body(self, t):
        b = self.rig.Trunk()
        if self.base:
            self.base(t, b)
        for k, c in self.trunk.items():
            setattr(b, k, getattr(b, k) + c(t))
        if self.hip:
            # where the croup hangs decides where the barrel is
            hip = np.array(self.rig.animal["skeleton"]["hip"], float)
            out, fr = B.pose_trunk(self.rig, b)
            now = at(fr["loin"], hip)
            b.y += hip[1] + self.hip["hy"](t) - (now[1] - b.y) - b.y if "hy" in self.hip else 0.0
            b.z += hip[2] + self.hip["hz"](t) - (now[2] - b.z) - b.z if "hz" in self.hip else 0.0
        if self.extra:
            self.extra(t, b)
        return b

    def channel(self, k, t):
        h = dict(FOOT)
        for n, c in self.feet[k].items():
            h[n] = c(t)
        return h

    def pose(self, t):
        rig = self.rig
        b = self.body(t)
        out, fr = B.pose_trunk(rig, b)
        info = {}
        for k, leg in rig.legs.items():
            h = self.channel(k, t)
            S, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            info[k] = leg.keyed(out, fr[leg.carries], S, n, leg.tied(S, h) if self.tied else h, self.heel, self.clear)
        B.settle(rig, out, b.breath)
        return out, fr, info
