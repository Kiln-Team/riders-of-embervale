# SPDX-License-Identifier: MIT
"""A leg of any number of bones: a cat's, a turtle's, a scorpion's. Every bone keeps its length and its joints stay together, whatever shape the leg has at rest.

Between the leg's root and its end the inner joints bend, all together, each by its share, until the leg is as long as it has to be. Then the whole leg turns to where the foot is.
Two ways to do that, the description's `kind`:
  paw            goes forward and back under the body and bends about the body's own cross axis (a cat, a wolf)
  claw, spike    swings round its root like an oar and bends in the upright plane through root and foot (a reptile; a scorpion, whose foot is a point)

From the description: `joints`: the parts from the shoulder or hip down, the last one is the foot; `toe`, `heel`: how far ahead the ends of its sole lie at rest (a spike has none);
`spread`: [[joint, degrees], ...], toes that go outward (+) as the weight comes on them (load 1; 0 is how it stands, below 0 they close);
`shares`: degrees each inner joint gives when the leg folds, + the way a knee or a wrist folds, the lower part back (for a claw or a spike: in under the body). Without them each joint folds on the
way it is bent at rest, the more the more it is bent.

  `leans`        [from, to, degrees], for a claw or a spike: swung forward between so many degrees from its rest, the leg tips over about the line from root to foot, its knee out and back: so a first leg reaches
                 far ahead without its knee coming into the arm before it

For the game's foot solver the skeleton has to have at least three joints before the foot, each with its -x axis (as the glTF has it) along the bone to the next, and no scale (skeleton.py sees to it)."""
import math

import numpy as np

from . import step
from .space import D, Rx, Ry, Spline, about, at as place_at, bump, mat, quat, slerp, smooth, unit

DOWN = np.array([0.0, -1.0, 0.0])
CLOSED = -.35                                                      # a paw in the air, against how it stands
CLEAR = .03                                                        # how far a foot that swings keeps off the ground, at least


def spin(axis, a):
    """The turn by `a` degrees about a unit axis."""
    x, y, z = axis
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return np.eye(3) + math.sin(a * D) * K + (1 - math.cos(a * D)) * K @ K


def shortest(a, b):
    """The shortest turn from the direction a to b, both of length 1."""
    n = np.cross(a, b)
    s = np.linalg.norm(n)
    return spin(n / s, math.degrees(math.atan2(s, a @ b))) if s > 1e-9 else np.eye(3)


def frame(d, n):
    """A right-handed frame along d, with n as near to its first axis as it gets."""
    y = unit(d)
    x = unit(n - y * np.dot(n, y))
    return np.column_stack([x, y, np.cross(x, y)])


class Leg:
    def __init__(self, rig, q):
        self.key, self.row, self.carries, self.shoulder, self.sole = q["key"], q["row"], q["carries"], q.get("shoulder"), q.get("sole")
        self.round = q["kind"] != "paw"
        self.fore = rig.rows[self.row] == max(rig.rows.values())
        self.parts = [tuple(p) for p in q["joints"]]
        self.rest = P = np.array([rig.p[p[0]] for p in self.parts])
        self.side = self.outward = 1 if P[-1][0] > 0 else -1
        self.S, self.F = P[0], P[-1]
        self.T, self.H = ((np.array([self.F[0], 0.0, q[k]]) if k in q else self.F.copy()) for k in ("toe", "heel"))
        self.v = np.diff(P, axis=0)                                   # the bones
        ahead = np.array([0, 0, 1.0]) if not self.round else unit((self.F - self.S) * [1, 0, 1])
        self.axis = unit(np.cross(ahead, DOWN))                       # + about it takes the lower part back, or in under the body
        n = self.axis
        flat = [v - n * (v @ n) for v in self.v]
        self.bends = [math.degrees(math.atan2(np.cross(a, b) @ n, a @ b)) for a, b in zip(flat, flat[1:])]
        self.shares = q.get("shares") or self.bends
        self.toes = [(j, a * self.side, rig.p[j]) for j, a in q.get("spread", ())]
        self.most = 150.0
        s = np.linspace(-1.2, 1, 111)
        far = [np.linalg.norm(self._chain(x)[1]) for x in s]
        self.straight, self.reach = float(s[int(np.argmax(far))]), float(max(far))
        self.tight = (self.most - max(abs(b) for b in self.bends)) / max(abs(x) for x in self.shares)
        self.yaw0, self.leans = math.atan2(*(self.F - self.S)[[0, 2]]), q.get("leans")

    def _chain(self, s, extra=()):
        """The turn of each bone against its rest, and the way from root to foot, for a bend s: 0 is the rest."""
        a, R, e = 0.0, [np.eye(3)], self.v[0].copy()
        for i, v in enumerate(self.v[1:]):
            a += self.shares[i] * s + (extra[i] if len(extra) else 0.0)
            M = spin(self.axis, a)
            R.append(M)
            e = e + M @ v
        return R, e

    def solve(self, S, F, normal, extra=()):
        """The leg between S and F -> the places of its joints, the turn of each bone, the angles of its inner joints (180: straight), how far it is stretched (1: as long as it gets), the bend.
        extra: degrees the inner joints are bent on their own, besides."""
        d3 = F - S
        d = float(np.linalg.norm(d3))
        lo, hi = self.straight, self.tight
        want = min(d, float(np.linalg.norm(self._chain(lo, extra)[1])) * .99995)
        for _ in range(36):
            mid = (lo + hi) / 2
            if np.linalg.norm(self._chain(mid, extra)[1]) > want:
                lo = mid
            else:
                hi = mid
        s = (lo + hi) / 2
        R, e = self._chain(s, extra)
        n = Ry((math.atan2(d3[0], d3[2]) - self.yaw0) / D) @ self.axis if self.round else normal
        G = frame(d3, n) @ frame(e, self.axis).T
        if self.leans:
            a, b, most = self.leans
            G = spin(unit(d3), -self.side * most * smooth(self.side * (self.yaw0 - math.atan2(d3[0], d3[2])) / D, a, b)) @ G
        R = [G @ M for M in R]
        pts = [np.asarray(S, float)]
        for M, v in zip(R, self.v):
            pts.append(pts[-1] + M @ v)
        turned = [b + self.shares[i] * s + (extra[i] if len(extra) else 0.0) for i, b in enumerate(self.bends)]
        return pts, R, [180 - abs(x) for x in turned], d / self.reach, s

    def place(self, out, pts, R, C, foot):
        """Writes the rigid moves of the leg's parts into `out`; the foot is at C, turned by `foot`."""
        for i, part in enumerate(self.parts):
            M = np.eye(4)
            M[:3, :3], to = (foot, C) if i == len(self.v) else (R[i], pts[i])
            M[:3, 3] = to - M[:3, :3] @ self.rest[i]
            for j in part:
                out[j] = M

    def spread(self, out, load):
        for j, a, p in self.toes:
            out[j] = out[j] @ about(p, Ry(a * load))

    def names(self, ang):
        return {f"bend{i + 1}": a for i, a in enumerate(ang)}

    def free(self, out, S, F, n, curl, r):
        """The leg in the air or in the water: its end at F, the foot folded back by `curl`, the joints by `r` times their own bend more."""
        v = F - S
        far = np.linalg.norm(v)
        if far > self.reach * .985:
            F = S + v * (self.reach * .985 / far)
        pts, R, ang, d, s = self.solve(S, F, n, [r * b for b in self.bends])
        self.place(out, pts, R, pts[-1], R[-1] @ spin(self.axis, curl))
        self.spread(out, CLOSED)
        return dict(down=False, stretch=d, ang=ang, bend=s)

    def aimed(self, out, S, body, ways):
        """The leg with every bone, and last the foot from heel to toe, along a direction of its own in the frame of what carries it: laid back along the flank, or an oar in the water. Each part turns
        against the one before it by the shortest way, as a joint would; a fourth number twists it about itself, degrees, + the front of a left one outward."""
        A = body[:3, :3]
        R, pts, M = [], [np.asarray(S, float)], A
        for v, w in zip([*self.v, self.T - self.F], ways):
            d = unit(A @ w[:3])
            M = shortest(unit(M @ v), d) @ M
            if len(w) > 3 and w[3]:
                M = spin(d, self.side * w[3]) @ M
            R.append(M)
        for M, v in zip(R, self.v):
            pts.append(pts[-1] + M @ v)
        self.place(out, pts, R, pts[-1], R[-1])
        d = [unit(b - a) for a, b in zip(pts, pts[1:])]
        return dict(down=False, stretch=float(np.linalg.norm(pts[-1] - pts[0])) / self.reach, ang=[180 - math.degrees(math.acos(max(min(float(a @ b), 1), -1))) for a, b in zip(d, d[1:])], bend=0.0)

    def tied(self, S, h, near=.94, most=.985):
        """The channels `h` with the foot no further from the leg's root than the leg is long: from `near` of its reach on it comes along, up and with its toes down, ever more, and never gets beyond `most`."""
        v = self.F + np.array([h["x"], max(h["y"], 0.0), h["z"]]) - S
        far = np.linalg.norm(v) / self.reach
        if far <= near or h["free"] > 0:
            return h
        move = v * ((near + (most - near) * math.tanh((far - near) / (most - near))) / far - 1)
        up = float(move[1])
        return dict(h, x=h["x"] + move[0], y=max(h["y"], 0.0) + up, z=h["z"] + move[2], pitch=h["pitch"] + 28 * smooth(up, 0, .12))

    def keyed(self, out, body, S, n, h, heel=False, clear=False):
        """The leg as the channels `h` of an act have it (act.py). body: the move of what carries it."""
        w = min(max(h["free"], 0.0), 1.0)
        foot = Ry(h["yaw"]) @ Rx(h["pitch"])
        T = self.T + np.array([h["x"], max(h["y"], 0.0), h["z"]])
        if heel and h["pitch"] < 0:
            T = T + self.H - self.T + foot @ (self.T - self.H)
        F = T + foot @ (self.F - self.T)
        more = [h["r"] * b for b in self.bends]
        if w > 0:
            F = F * (1 - w) + place_at(body, self.F + np.array([h["fx"], h["fy"], h["fz"]])) * w

        def hang(F):
            v = F - S
            far = np.linalg.norm(v)
            if w > 0 and far > self.reach * .985:             # a leg cannot be longer than it is
                F = S + v * (self.reach * .985 / far)
            pts, R, ang, d, s = self.solve(S, F, n, more)
            return pts, R, ang, d, s, F, mat(slerp(quat(foot), quat(R[-1] @ spin(self.axis, h["curl"] - h["tuck"])), w)) if w > 0 else foot
        pts, R, ang, d, s, F, M = hang(F)
        for _ in range(4 if clear and w > 0 else 0):
            low = F[1] + min((M @ (q - self.F))[1] for q in (self.T, self.H))
            if low > -1e-4:
                break
            pts, R, ang, d, s, F, M = hang(F - np.array([0, low, 0]))
        self.place(out, pts, R, F, M)
        self.spread(out, (h["load"] or 0.0) * (1 - w) + CLOSED * w)
        return dict(down=w <= 0 and h["y"] <= 0, stretch=d, ang=ang, bend=s)

    def step(self, gait, foot):
        return Step(gait, self, foot)


class Step(step.Step):
    """A paw or a claw through a stride: flat on the ground, over its toes as it leaves, hanging as it swings, toes up as it lands. The joints between give under the weight."""

    def _each(self, much):
        n = len(self.leg.bends)
        return [much] * n if isinstance(much, (int, float)) else list(much) + [0.0] * (n - len(much))

    def stance(self, u):
        """(F, how the foot is turned, its pitch) at u of the stance."""
        leg = self.leg
        pitch, yaw = self.rolls(u), Ry(self.yaw(u))
        level = Rx(-float(np.interp(u, *zip(*self.f.level)))) if self.f.level else np.eye(3)
        if leg.H is None or np.allclose(leg.T, leg.F):
            return self.ground(u), yaw, 0.0
        foot = yaw @ Rx(pitch)
        T = self.ground(u)
        if u <= 0.5 and pitch <= 0:
            return T + yaw @ (leg.H - leg.T) + foot @ (leg.F - leg.H), foot @ level, pitch
        return T + foot @ (leg.F - leg.T), foot @ level, pitch

    def prepare(self):
        f = self.f
        p0, p1 = self.stance(1.0)[2], self.stance(0.0)[2]
        pitch = Spline([0, 0.24, 0.58, 0.88, 1], [p0, f.curl, f.curl * .45, -f.tuck, p1], 60, 30)
        fold = f.fold if f.fold and isinstance(f.fold[0], (list, tuple)) else [f.fold] * len(self.leg.bends)
        folds = [Spline([0, 0.2, 0.5, 0.8, 1], [0, *x, 0], x[0] * 4, -x[2] * 3) for x in fold]
        self.swing = (*self.way(), pitch, folds)

    def at(self, ph, S, n):
        """-> (points, turns of the bones, the foot's place and turn, info)."""
        f, leg = self.f, self.leg
        q, n0 = (ph - f.on) % 1.0, math.floor(ph - f.on)
        was = self.stray(n0) if f.strays else None
        if q < f.duty:
            u = q / f.duty
            F, foot, _ = self.stance(u)
            if was is not None:
                F = F + was * [1, 0, 1]
            w = bump(u, 0, .4, .5, 1)
            pts, R, ang, d, s = leg.solve(S, F, n, [w * x for x in self._each(f.give or 0.0)])
            return pts, R, F, foot, dict(down=True, u=u, stretch=d, ang=ang, bend=s, load=CLOSED + (1 - CLOSED) * bump(u, 0, .30, .62, 1))
        u = (q - f.duty) / (1 - f.duty)
        xs, ys, zs, pitch, folds = self.swing
        F = np.array([xs(u), ys(u), zs(u)])
        if was is not None:
            F = F + (was + (self.stray(n0 + 1) - was) * smooth(u)) * [1, 0, 1] + [0, was[1] * bump(u, 0, .4, .6, 1), 0]
        F = self.within(F, S, u)
        foot = Ry(-self.g.turn * (0.5 - u) * f.duty * self.g.T) @ Rx(pitch(u))
        low = F[1] + min(float((foot @ (p - leg.F))[1]) for p in (leg.T, leg.H))
        w = bump(u, 0, .12, .88, 1)
        if w > 0:                                                  # toes that hang don't brush the ground on their way: they keep off it, softly
            soft = CLEAR * w * .7
            x = (low - CLEAR * w) / soft
            F = F + [0, soft * (math.log1p(math.exp(-x)) if x > -30 else -x), 0]
        pts, R, ang, d, s = leg.solve(S, F, n, [x(u) for x in folds])
        return pts, R, pts[-1], foot, dict(down=False, u=u, stretch=d, ang=ang, bend=s, load=CLOSED)
