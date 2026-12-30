# SPDX-License-Identifier: MIT
"""One foot through a stride, whatever it is made of: on the ground it goes back at exactly the speed of the ground, so it cannot slide; in the air it follows a smooth way from where it left to
where it lands. What the leg does to that is the business of its kind: hoof.py, limb.py."""
import math

import numpy as np

from . import body
from .space import D, Ry, Spline, bump, smooth


class Foot:
    """What one foot does in a stride. Times are fractions of the stride, distances metres, angles degrees.
    on: touch-down; duty: share of the stride on the ground; lead: shifts the stance forward of the middle of the leg's reach (it is worked out);
    H: height of the leg's end (a hoof's fetlock, a paw's ball, a claw's tip) at (0.3, 0.6, 0.86) of the swing; roll: heel lift as it leaves;
    blade: shoulder blade swing; hike: how far the shoulder blade rides up under load, droop: how far it slides down to reach; off: when the heel starts to lift; rise: how fast it leaves the ground,
    metres a swing; dx: how far outside its place at rest it stands, swing_dx: and how much further it swings, one number or three, at a quarter, half and three quarters of the swing; back, over: how far it goes on behind where it left, and past where it lands;
    level: (share of the stance, degrees) of what the foot solver will turn the foot over its toe on a hill: the clip turns it back by so much (hills.py).
    even: the stance lies as far ahead of the foot's place at rest as behind it, without looking how far the leg reaches: for a step mostly to the side.
    A hoof: load: pastern angle at full load, land: as it lands; fold: knee bend against elbow bend at (0.2, 0.5, 0.8) of the swing; curl: fetlock fold; tuck: hoof fold.
    strays: [(aside, ahead, higher), ...] metres, stride after stride: no foot comes down where it did the time before (gait.py, `strays`; not a hoof's).
    Any other leg: give: how much more each inner joint bends in the middle of the stance; fold: the same in the swing, one number or three for each joint, at (0.2, 0.5, 0.8); curl: how far the
    foot hangs down behind in the swing, tuck: and how far its toes are up as it lands; folds_in: seconds in which a leg with a limit for its elbow folds as it leaves (the kit on the
    branch kit-fox-gait, where the fox's clips are made, knows it; here it is only read)."""

    def __init__(self, on, duty, lead=0.0, load=46, land=26, roll=48, H=(0.42, 0.46, 0.38), fold=(1.9, 1.7, 0.8), curl=62, tuck=14, dx=0.0, swing_dx=0.0,
                 back=0.10, over=0.06, blade=(9.0, -9.0), mid=0.5, reach_at=0.86, back_at=0.13, strength=1.0, hike=0.0, droop=0.0, off=0.80, rise=1.3, level=(), give=(), even=False, strays=(), folds_in=None):
        self.__dict__.update(locals())
        del self.__dict__["self"]


class Step:
    """`g`: the gait (gait.py), `leg`: the leg's solver, `f`: its Foot."""

    def __init__(self, g, leg, f):
        self.g, self.leg, self.f = g, leg, f

    def ground(self, u):
        """The toe's tip in stance, u from 0 (landing) to 1 (leaving)."""
        g, leg, f = self.g, self.leg, self.f
        t = u * f.duty * g.T
        half = f.duty * g.T * 0.5
        s = t - half
        if not g.turn:
            return leg.T + np.array([f.dx - g.vx * s, 0.0, f.lead - g.v * t])
        # the body goes along an arc and turns with it; the foot stays
        w = g.turn * D
        sin, cos = math.sin(w * s) / w, (1 - math.cos(w * s)) / w
        gone = np.array([g.vx * sin + g.v * cos, 0.0, g.v * sin - g.vx * cos])
        return Ry(-g.turn * s) @ (leg.T + np.array([f.dx, 0.0, f.lead - g.v * half]) - gone)

    def stray(self, more=0):
        """How far off its place the foot stands in the stride the gait is in (gait.py, `stride`); more: strides after that one."""
        n = self.g.stride if self.f.strays else None
        return np.zeros(3) if n is None else np.array(self.f.strays[(n + more) % len(self.f.strays)], float)

    def yaw(self, u):
        """How far the foot has turned under the body that goes round, u of the stance."""
        return -self.g.turn * (u - 0.5) * self.f.duty * self.g.T

    def hang(self, ph):
        """Shoulder or hip, and the axis the leg bends about, with the body at `ph`."""
        rig = self.g.rig
        out, fr = body.pose_trunk(rig, self.g.trunk(ph))
        return body.swing_blade(rig, out, fr, self.leg, self.blade(ph), self.hike(ph))

    def hike(self, ph):
        """The trunk sinks between its shoulder blades while the leg carries it."""
        f = self.f
        q = (ph - f.on) % 1.0
        if q < f.duty:
            return (f.hike + f.droop) * bump(q / f.duty, 0.0, 0.45, 0.45, 0.9) - f.droop
        return f.droop * (bump((q - f.duty) / (1 - f.duty), 0.0, 0.4, 0.55, 1.0) - 1)

    def blade(self, ph):
        """The shoulder blade: forward as the foot lands, back as it leaves."""
        f = self.f
        u = ((ph - f.on) % 1.0)
        s = Spline([0, f.duty * 0.5, f.duty, f.duty + (1 - f.duty) * 0.55, ], [f.blade[0], (f.blade[0] + f.blade[1]) / 2, f.blade[1], (f.blade[0] * 0.75 + f.blade[1] * 0.25)], period=1.0)
        return s(u)

    def centre(self):
        """Places the stance under the body: the foot lands as far ahead as the leg reaches there and leaves as far behind, `lead` shifts it."""
        f, leg, v = self.f, self.leg, self.g.v
        us = (0.0, 0.08, 0.6, 0.75, 0.85, 0.93, 1.0)
        hang = [self.hang(f.on + u * f.duty)[0] for u in us]
        bias = f.bias = f.lead

        def worst(lead):
            f.lead = lead
            d = [float(np.linalg.norm(self.stance(u)[0] - S)) / leg.reach for u, S in zip(us, hang)]
            return max(d[:2]) - max(d[2:]), max(d)
        if abs(v) < 0.05:                            # stepping sideways or round: straight under the body
            f.lead = bias
            f.stretch = worst(bias)[1]
            return
        if leg.round or f.even:                      # a leg that swings round its hip stands out to the side: as far ahead of its place at rest as behind it
            f.lead = v * f.duty * self.g.T / 2 + bias
            f.stretch = worst(f.lead)[1]
            return
        lo, hi = -1.5, 2.5
        for _ in range(30):
            mid = (lo + hi) / 2
            if (worst(mid)[0] > 0) == (v >= 0):
                hi = mid
            else:
                lo = mid
        f.lead = (lo + hi) / 2 + bias
        f.stretch = worst(f.lead)[1]

    def times(self):
        """How long it stands before the swing and after it, and the swing itself."""
        return self.f.duty, self.f.duty, 1 - self.f.duty

    def way(self):
        """Splines x, y, z of the leg's end through the swing: it leaves and lands as fast as the ground goes by."""
        f = self.f
        e = 0.02
        F0, F0b, F1, F1b = (self.stance(u)[0] for u in (1.0, 1.0 - e, 0.0, e))
        before, after, sw = self.times()
        v0 = (F0 - F0b) / (e * before) * sw
        v1 = (F1b - F1) / (e * after) * sw
        zs = Spline([0, f.back_at, f.mid, f.reach_at, 1], [F0[2], F0[2] - f.back, (F0[2] + F1[2]) / 2 + 0.05, F1[2] + f.over, F1[2]], v0[2], v1[2])
        ys = Spline([0, 0.30, 0.60, 0.86, 1], [F0[1], f.H[0], f.H[1], f.H[2], F1[1]], min(max(v0[1], f.rise), 3.2), max(v1[1] - 0.5, -1.6))
        if isinstance(f.swing_dx, tuple):
            xs = Spline([0, .25, .5, .75, 1], [F0[0], *(F0[0] + (F1[0] - F0[0]) * u + x for u, x in zip((.25, .5, .75), f.swing_dx)), F1[0]], v0[0], v1[0])
        else:
            xs = Spline([0, 0.5, 1], [F0[0], (F0[0] + F1[0]) / 2 + f.swing_dx, F1[0]], v0[0], v1[0])
        return xs, ys, zs

    def within(self, F, S, u):
        """A swinging leg never snaps straight: it nears its full length softly."""
        v = F - S
        L, m = np.linalg.norm(v), self.leg.reach
        if L > .965 * m:
            soft = .965 * m + .025 * m * (1 - math.exp(-(L - .965 * m) / (.025 * m)))
            F = S + v * ((L + (soft - L) * bump(u, 0, .15, .80, 1)) / L)
        return F

    def rolls(self, u):
        """The foot's pitch in stance: flat, and from `off` on over its toe."""
        f = self.f
        return f.roll * smooth(u, f.off, 1.24) / smooth(1.0, f.off, 1.24) if u > f.off else -3.0 * (1 - smooth(u, 0.0, 0.10))
