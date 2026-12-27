# SPDX-License-Identifier: MIT
"""A leg that stands on one hoof: five bones, solved from where the hoof is. A leg's angles are measured in its own plane from straight down, + forward."""
import math

import numpy as np

from . import step
from .space import D, Rx, Ry, Spline, at as place_at, bump, direction, mat, quat, slerp, unit


class Leg:
    """One leg: shoulder or hip S, elbow or stifle E, knee or hock K, fetlock F, hoof joint C, toe tip T, heel H.

    round: it goes forward and back under the body, and does not swing round the hip like a reptile's. From the description: `joints`, five parts from the shoulder or hip down to the hoof; `toe` and `heel`, how far ahead the ends of the sole lie at rest; `tied` for a hind leg:
    (stifle, hock, hock for each degree of the stifle), for the horse's own tendons bend the two together. Without it elbow and knee bend each on its own."""

    round = False
    outward = 1                                    # a swing_dx goes to the left on both sides: so it is in the horse's walk, and that is accepted

    def __init__(self, rig, q):
        self.key, self.row, self.carries, self.shoulder, self.sole, self.tied = q["key"], q["row"], q["carries"], q.get("shoulder"), q.get("sole"), q.get("tied")
        self.fore = self.row == "fore"
        self.parts = [tuple(p) for p in q["joints"]]
        self.side = 1 if rig.p[self.parts[0][0]][0] > 0 else -1
        toe, heel = q["toe"], q["heel"]
        self.rest = [rig.p[p[0]] for p in self.parts]
        self.S, self.E, self.K, self.F, self.C = self.rest
        self.T = np.array([self.C[0], 0.0, toe])
        self.H = np.array([self.C[0], 0.0, heel])
        self.L = [float(np.linalg.norm(self.rest[i + 1] - self.rest[i])) for i in range(4)]
        ang = [math.atan2(self.rest[i + 1][2] - self.rest[i][2], self.rest[i][1] - self.rest[i + 1][1]) / D for i in range(4)]
        self.angles = ang
        self.low = float(np.hypot(*(self.C - self.F)[1:]))   # the pastern's length seen from the side
        self.out = float(self.F[0] - self.C[0])
        self.pastern = ang[3]                      # the pastern at rest, from straight down
        self.fetlock = ang[3] - ang[2]             # the pastern against the cannon at rest
        self.stifle, self.hock = ang[0] - ang[1], ang[2] - ang[1]
        X = np.array([1.0, 0, 0])
        self.rest_frames = [self._frame(unit(self.rest[i + 1] - self.rest[i]), X) for i in range(4)]
        self.reach = self._chain(0.0)[0]
        # The rest leg bends sideways by a centimetre or two; the solver's leg is flat. Measuring its moves from its own answer for the rest
        # pose keeps the bones where the mesh has them (the difference lies along the axis every joint turns about).
        pts, (n, _, _), _, _, _ = self.solve(self.S, self.F, X)
        self.anchor = pts[:3] + [self.F]
        for i in range(3):
            self.rest_frames[i] = self._frame(unit(pts[i + 1] - pts[i]), n)
        self.rest_frames[3] = self._frame(unit(self.C - self.F), n)

    @staticmethod
    def _frame(y, x):
        x = unit(x - y * np.dot(x, y))
        return np.column_stack([x, y, np.cross(x, y)])

    def _chain(self, s, r=0.0, k0=0.0):
        """Length from S to F and the relative angles for a bend s. The elbow bends by s and the knee by r*s + k0; tied, stifle and hock bend
        together."""
        if not self.tied:
            e, k = s, r * s + k0
            rel = (0.0, e, e - k)
        else:
            st, h = self.tied[0] + s, self.tied[1] + self.tied[2] * s
            rel = (0.0, -st, -st + h)
        v = sum(self.L[i] * direction(rel[i]) for i in range(3))
        return float(np.hypot(*v)), rel, v

    def fetlock_of(self, C, a):
        """The fetlock above a hoof joint at C, with the pastern at `a`."""
        d = direction(a) * self.low
        return C + np.array([self.out, -d[1], -d[0]])

    def solve(self, S, F, normal, r=0.0, k0=0.0):
        """The leg between S and F. Returns joint positions and the plane's basis, the angles, and how far it is stretched (1 = straight)."""
        d3 = F - S
        d = float(np.linalg.norm(d3))
        u = d3 / d
        n = unit(normal - u * np.dot(normal, u))
        fwd = np.array([0, 0, 1.0])
        fwd = unit(fwd - n * np.dot(fwd, n))
        up = np.cross(fwd, n)
        up = up if up[1] > 0 else -up
        most = self._chain(0.0, r, k0)[0]
        lo, hi = 0.0, 150.0
        want = min(d, most * 0.99995)
        for _ in range(40):
            mid = (lo + hi) / 2
            if self._chain(mid, r, k0)[0] > want:
                lo = mid
            else:
                hi = mid
        s = (lo + hi) / 2
        _, rel, v = self._chain(s, r, k0)
        base = math.atan2(d3 @ fwd, -(d3 @ up)) - math.atan2(v[0], -v[1])
        ang = [base / D + a for a in rel]
        pts = [S]
        for i in range(3):
            q = direction(ang[i]) * self.L[i]
            pts.append(pts[-1] + fwd * q[0] + up * q[1])
        return pts, (n, fwd, up), ang, d / self.reach, s

    def place(self, out, pts, basis, C, hoof_R, pastern_n=None):
        """Writes the rigid moves of the leg's five parts into `out`."""
        n, _, _ = basis
        P = list(pts) + [C]
        for i in range(4):
            F = self._frame(unit(P[i + 1] - P[i]), n if i < 3 or pastern_n is None else pastern_n)
            M = np.eye(4)
            M[:3, :3] = F @ self.rest_frames[i].T
            M[:3, 3] = P[i] - M[:3, :3] @ self.anchor[i]
            for j in self.parts[i]:
                out[j] = M
        M = np.eye(4)
        M[:3, :3] = hoof_R
        M[:3, 3] = C - hoof_R @ self.C
        out[self.parts[4][0]] = M

    def free(self, out, S, F, n, curl, r):
        """The leg in the air or in the water: the fetlock at F, folded by `curl`. -> what a check wants to know"""
        v = F - S
        far = np.linalg.norm(v)
        if far > self.reach * .992:
            F = S + v * (self.reach * .992 / far)
        pts, basis, ang, d, s = self.solve(S, F, n, r=r)
        side, fwd, up = basis
        a = ang[2] + self.fetlock - curl
        M = np.column_stack([side, up, fwd]) @ Rx(self.pastern - a)
        q = direction(a) * self.low
        self.place(out, pts, basis, F + fwd * q[0] + up * q[1] - side * self.out, M)
        return dict(down=False, stretch=d, ang=ang, bend=s)

    def keyed(self, out, body, S, n, h, heel=False, clear=False):
        """The leg as the channels `h` of an act have it (act.py). body: the move of what carries it."""
        w = min(max(h["free"], 0.0), 1.0)                 # keys may run past 0 and 1: a hoof then hits the ground at speed instead of easing onto it
        h["y"] = max(h["y"], 0.0)
        load = self.pastern if h["load"] is None else h["load"]
        hoof = Ry(h["yaw"]) @ Rx(h["pitch"])
        T = self.T + np.array([h["x"], h["y"], h["z"]])
        if heel and h["pitch"] < 0:
            T = T + self.H - self.T + hoof @ (self.T - self.H)
        Cg = T + hoof @ (self.C - self.T)
        Fg = self.fetlock_of(Cg, load)
        if w <= 0:
            pts, basis, ang, d, s = self.solve(S, Fg, n, r=max(h["r"], 0.0))
            self.place(out, pts, basis, Cg, hoof)
        else:
            Ff = place_at(body, self.F + np.array([h["fx"], h["fy"], h["fz"]]))
            F = Fg * (1 - w) + Ff * w

            def hang(F):
                # a leg cannot be longer than it is: hold a free hoof within reach
                v = F - S
                L = np.linalg.norm(v)
                if L > self.reach * .995:
                    F = S + v * (self.reach * .995 / L)
                pts, basis, ang, d, s = self.solve(S, F, n, r=max(h["r"], 0.0))
                n3, fwd, up = basis
                rel = self.fetlock - h["curl"]
                a = load * (1 - w) + (ang[2] + rel) * w
                pitch = self.pastern - (ang[2] + rel) + h["tuck"]
                lean = np.column_stack([n3, up, fwd]) @ Rx(pitch)
                Rm = mat(slerp(quat(hoof), quat(lean), w))
                dv = direction(a) * self.low
                C = F + (fwd * dv[0] + up * dv[1] - n3 * self.out) * w + (np.array([-self.out, dv[1], dv[0]])) * (1 - w)
                return pts, basis, ang, d, s, C, Rm
            pts, basis, ang, d, s, C, Rm = hang(F)
            for _ in range(4 if clear else 0):
                low = min(C[1] + (Rm @ (q - self.C))[1] for q in (self.T, self.H))
                if low > -1e-4:
                    break
                F = F - np.array([0, low, 0])
                pts, basis, ang, d, s, C, Rm = hang(F)
            self.place(out, pts, basis, C, Rm)
        return dict(down=w <= 0 and h["y"] <= 0, stretch=d, ang=ang, bend=s)

    def step(self, gait, foot):
        return Step(gait, self, foot)

    def names(self, ang):
        """The angles a check looks at, in words."""
        out = dict(cannon=ang[2])
        if self.tied:
            out.update(hock=180 - (ang[2] - ang[1]), stifle=180 - (ang[0] - ang[1]))
        else:
            out.update(knee=ang[1] - ang[2], elbow=ang[1] - ang[0])
        return out


class Step(step.Step):
    """A hoof through a stride. The pastern gives under the load, the hoof rolls over its toe at the end, and in the swing fetlock and hoof fold on their own."""

    def above(self, C, a):
        """The fetlock over a hoof joint at C, with the pastern at `a`."""
        F = self.leg.fetlock_of(C, a)
        return F + np.array([self.g.across * (F[1] - C[1]), 0.0, 0.0])

    def stance(self, u):
        """(F, C, hoof pitch, pastern angle) at u of the stance."""
        leg, f = self.leg, self.f
        a = Spline([0, 0.16, 0.45, f.off - 0.07, f.off + 0.08, 1.0], [f.land, (f.land + 1.2 * f.load) / 2.2, f.load, f.load * 0.72 + 5, 16, -14], (f.load - f.land) * 2.5, -230)(u)
        pitch = self.rolls(u)
        T = self.ground(u)
        yaw = self.yaw(u)
        hoof = Ry(yaw) @ Rx(pitch)
        pivot = leg.T if u > 0.5 else leg.H
        if u <= 0.5:
            C = T + Ry(yaw) @ (leg.H - leg.T) + hoof @ (leg.C - leg.H)
        else:
            C = T + hoof @ (leg.C - pivot)
        F = self.above(C, a)
        if f.level:
            e = float(np.interp(u, *zip(*f.level)))
            C, pitch, a = F + Rx(-e) @ (C - F), pitch - e, a + e
        return F, C, pitch, a

    def prepare(self):
        f, leg = self.f, self.leg
        F0, _, p0, a0 = self.stance(1.0)
        F1, _, p1, a1 = self.stance(0.0)
        # the relative angles of fetlock and hoof as they leave and land
        S0, n0 = self.hang(f.on + f.duty)
        S1, n1 = self.hang(f.on)
        c0 = leg.solve(S0, F0, n0)[2][2]
        c1 = leg.solve(S1, F1, n1)[2][2]
        rel0, rel1 = a0 - c0, a1 - c1
        w0, w1 = p0 + a0 - leg.pastern, p1 + a1 - leg.pastern
        rel = Spline([0, 0.26, 0.55, 0.85, 1], [rel0, rel1 * 0.25 - f.curl, -f.curl * 0.55, rel1 * 0.62, rel1], -120, 40)
        tuck = Spline([0, 0.28, 0.6, 0.88, 1], [w0, f.tuck, f.tuck * 0.8, w1 * 0.5 - 2, w1], 0, 0)
        fold = Spline([0, 0.2, 0.5, 0.8, 1], [0, f.fold[0], f.fold[1], f.fold[2], 0], f.fold[0] * 5, -f.fold[2] * 3)
        self.swing = (*self.way(), rel, tuck, fold)

    def at(self, ph, S, n):
        """-> (points, basis, C, hoof rotation, info)."""
        f, leg = self.f, self.leg
        q = (ph - f.on) % 1.0
        if q < f.duty:
            u = q / f.duty
            F, C, pitch, _ = self.stance(u)
            pts, basis, ang, d, s = leg.solve(S, F, n)
            return pts, basis, C, Ry(self.yaw(u)) @ Rx(pitch), dict(down=True, u=u, stretch=d, ang=ang, bend=s)
        u = (q - f.duty) / (1 - f.duty)
        xs, ys, zs, rel, tuck, fold = self.swing
        F = self.within(np.array([xs(u), ys(u), zs(u)]), S, u)
        pts, basis, ang, d, s = leg.solve(S, F, n, r=max(fold(u), 0.0))
        a = ang[2] + rel(u)
        pitch = leg.pastern - a + tuck(u)
        n3, fwd, up = basis
        dv = direction(a) * leg.low
        C = F + fwd * dv[0] + up * dv[1] - n3 * leg.out
        # the hoof hangs in the leg's plane in the middle of the swing and is square to the ground at both ends
        flat = Ry(-self.g.turn * (0.5 - u) * f.duty * self.g.T) @ Rx(pitch)
        lean = np.column_stack([n3, up, fwd]) @ Rx(pitch)
        w = bump(u, 0, 0.25, 0.7, 1)
        Rm = mat(slerp(quat(flat), quat(lean), w))
        dw = direction(a) * leg.low
        C = C * w + (F + np.array([-leg.out + self.g.across * dw[1], dw[1], dw[0]])) * (1 - w)
        return pts, basis, C, Rm, dict(down=False, u=u, stretch=d, ang=ang, bend=s, r=fold(u))
