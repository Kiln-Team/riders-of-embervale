# SPDX-License-Identifier: MIT
"""What an animal carries and grows moves after it: stirrups, saddle cloths, a tail with bones in it. Damped springs, driven by how the part they hang from speeds up and turns. A looping clip
is run round and round until it repeats exactly.

The description, "loose": joint or chain -> {"kind", "on": [[joint, share], ...] what it hangs from, and any number of its kind that is to be another}:
  strap   a stirrup on its leather
  cloth   a skirt of the saddle cloth
  tail    a chain of the skeleton that is muscle and bone: each joint goes where the gait wants it, late, and the end latest. `stiff`: how hard its root holds (rad/s), `end`: and its tip;
          `round`: so many times stiffer in a clip that goes round: there the gait itself says how the tail swings, and soft springs would swallow it;
          `level`: how much of what the body pitches and rolls under it its root takes back; `damp`: 1 = it never swings past; `feels`: how much of a jerk reaches it; `most`: degrees one joint may be off; `above`: how near its joints come to the ground, metres
What hangs on such a chain (a finger on its claw) goes with it.

What only one animal has (a horse's hair) is a script of its own that calls these."""
import math

import numpy as np

from .space import Rx, Rz, about, at, mat, quat, slerp, unit

G = 9.81
SUB = 4                     # steps per frame
KINDS = {"strap": dict(w=5.2, z=.30, share=.55, lim=(15, 10, 0)), "cloth": dict(w=8.5, z=.26, share=.75, lim=(13, 15, 3)),
         "tail": dict(level=.5, stiff=16.0, end=6.5, round=1.0, damp=.62, feels=.55, most=16.0, above=.10)}


class Spring:
    """x'' = w^2 (target - x) - 2 z w x' + push, for a small vector."""

    def __init__(self, n, w, z):
        self.x, self.v, self.w, self.z = np.zeros(n), np.zeros(n), w, z

    def step(self, target, push, dt):
        # semi-implicit, stable at these rates
        self.v = (self.v + dt * (self.w ** 2 * (target - self.x) + push)) / (1 + 2 * self.z * self.w * dt)
        self.x = self.x + dt * self.v
        return self.x


def track(P, dt, loop):
    """Positions of a point -> its accelerations, softened a little (a spring does not feel one-frame jerks)."""
    n = len(P)
    if loop:
        Q = P[:-1]
        a = (np.roll(Q, -1, 0) - 2 * Q + np.roll(Q, 1, 0)) / dt ** 2
        a = (np.roll(a, 1, 0) + 2 * a + np.roll(a, -1, 0)) / 4
        return np.vstack([a, a[:1]])
    a = np.zeros_like(P)
    a[1:-1] = (P[2:] - 2 * P[1:-1] + P[:-2]) / dt ** 2
    k = np.array([1, 2, 3, 2, 1]) / 9
    b = np.pad(a, ((2, 2), (0, 0)), mode="edge")
    return sum(k[i] * b[i:i + n] for i in range(5))


class Style:
    """How a clip carries its tail and how much wind there is. tail: how far the dock is lifted from hanging, swish: how far it swings to the left
    (degrees, or a function of the time); stiff: how much the hair resists a bend; droop: how much a dock hangs back down when the croup is thrown up; wind in m/s (forward), on top of the
    horse's own speed; water: how high the water stands, metres (None: there is none). What hangs in it floats and trails. held: chains that the clip moves itself, so that nothing swings after it."""

    def __init__(self, tail=0.0, wind=0.0, swish=None, loose=1.0, stirrup=1.0, stiff=1.0, droop=0.0, water=None, held=()):
        self.tail, self.wind, self.swish, self.loose, self.stirrup, self.stiff, self.droop, self.water, self.held = tail, wind, swish, loose, stirrup, stiff, droop, water, held


def val(x, t):
    return x(t) if callable(x) else x


def blend_moves(A, B, w):
    """Between two rigid moves a frame apart."""
    M = A + (B - A) * w
    q, _ = np.linalg.qr(M[:3, :3])
    M[:3, :3] = q * np.sign((q * M[:3, :3]).sum(0))
    return M


def number(part, name):
    return part.get(name, KINDS[part["kind"]][name])


def hung(rig, frames, loop, style, fps=60, speed=0.0):
    """Straps and cloths: angle fore and aft (+ back) and outwards, in the frame of what they hang from."""
    from .body import blend
    dt, n, p = 1.0 / fps, len(frames), rig.p
    parts = []
    for j, q in rig.animal.get("loose", {}).items():
        if q["kind"] not in ("strap", "cloth"):
            continue
        base = [blend(f, q["on"], p[j]) for f in frames]
        acc = track(np.array([at(M, p[j]) for M in base]), dt, loop)
        parts.append((j, base, acc, Spring(2, number(q, "w"), number(q, "z")), number(q, "share"), number(q, "lim"), 1 if p[j][0] > 0 else -1, q["kind"] == "strap"))
    rounds = max(3, int(math.ceil(9.0 / ((n - 1) * dt)))) if loop else 1
    for rnd in range(rounds + (1 if loop else 0)):
        last = rnd == rounds - (0 if loop else 1)
        for i in range(n):
            if loop and i == n - 1:
                break                                # the last frame is the first one
            t = i * dt
            warm = 240 if (not loop and i == 0) else 1   # a single clip starts settled
            wind = val(style.wind, t) + val(speed, t)
            for j, base, acc, sp, share, lim, side, strap in parts:
                B = base[i][:3, :3]
                g = B.T @ (np.array([0, -G, 0]) - (acc[i] if warm == 1 else 0))
                back = math.degrees(math.atan2(-g[2], max(-g[1], 3.0)))
                out = math.degrees(math.atan2(g[0] * side, max(-g[1], 3.0)))
                sh = share * (style.stirrup if strap else style.loose)
                tgt = np.array([np.clip(back * sh + (0 if strap else .35 * min(wind, 12)), -lim[0], lim[0]), np.clip(out * sh, -lim[2], lim[1])])
                if style.water is not None and not strap:      # cloth in water stands off the animal and waves
                    wave = 2 * math.pi * (3 * t / (n - 1) / dt + p[j][2])
                    tgt = np.array([4 + 1.5 * min(wind, 4) + 3 * math.sin(wave), 9 + 3 * math.cos(wave * side + 1)])
                for _ in range(SUB * warm):
                    sp.step(tgt, 0.0, dt / SUB)
                x = lim[0] * math.tanh(sp.x[0] / lim[0])
                o = lim[1] * math.tanh(sp.x[1] / lim[1]) if sp.x[1] > 0 else max(lim[2], .01) * math.tanh(sp.x[1] / max(lim[2], .01))
                if last:
                    frames[i][j] = base[i] @ about(p[j], Rz(side * o) @ Rx(x))
    if loop:
        for q in parts:
            frames[-1][q[0]] = frames[0][q[0]]
    return frames


def arc(a, b):
    """The shortest turn from the direction a to b."""
    q = np.array([a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0], 1 + a[0] * b[0] + a[1] * b[1] + a[2] * b[2]])
    return mat(q / math.sqrt(max(q @ q, 1e-12)))


class Chain:
    """A tail of muscle and bone. Every link wants to stand to the one before it as the pose has it, and gets there late: so a swing of the croup runs down it as a wave, and nothing
    of that has to be drawn."""

    def __init__(self, rig, name, part, tip):
        c = next(c for c in rig.chains if c.name == name)
        self.joints = [b[0] for b in c.bends]
        self.rest = np.array([rig.p[j] for j in self.joints] + [tip])
        self.held = part["on"][0][0]
        on = {c.name: c for c in rig.chains}
        over = lambda c: c.on == name or c.on in on and over(on[c.on])
        self.carries = [j for c in rig.chains if over(c) for b in c.bends for j in b[4]]
        d = np.diff(self.rest, axis=0)
        self.l = np.linalg.norm(d, axis=1)
        self.d = d / self.l[:, None]
        n = len(self.l)
        k = np.linspace(0, 1, n)
        a, b = number(part, "stiff"), number(part, "end")
        self.w = a * (b / a) ** k
        self.level, self.round = number(part, "level"), number(part, "round")
        self.z, self.feels, self.above = number(part, "damp"), number(part, "feels"), number(part, "above")
        self.most = math.radians(number(part, "most"))
        self.x = np.zeros((n, 3))                             # how far each link's end is off where the pose has it, as a share of the link's length: a small turn
        self.v = np.zeros((n, 3))

    def step(self, moves, root, acc, dt, water):
        """moves: the pose's own moves of the links. root: where the chain begins. acc: how that place speeds up. -> the moves as they are"""
        out, at_, B = [], root, None
        for i, M in enumerate(moves):
            W = M[:3, :3] if B is None else B @ (moves[i - 1][:3, :3].T @ M[:3, :3])      # as the pose has it against the link before, which is late itself
            want = W @ self.d[i]
            pull = -acc * self.feels / max(self.l[i] * len(moves), .5)                    # what jerks the root leaves the rest behind
            if water:
                pull = pull * .4 - self.v[i] * 4
            old = self.u[i]
            e = want - old
            self.v[i] = (self.v[i] + dt * (self.w[i] ** 2 * e + pull)) / (1 + 2 * self.z * self.w[i] * dt)
            self.v[i] -= old * (self.v[i] @ old)
            u = unit(old + dt * self.v[i])
            c = float(u @ want)
            if c < math.cos(self.most):                       # and no joint goes further than it can
                u = want * math.cos(self.most) + unit(u - want * c) * math.sin(self.most)
            low = at_[1] + u[1] * self.l[i]
            if low < self.above and at_[1] > self.above * .5:
                y = max((self.above - at_[1]) / self.l[i], -.98)
                f = np.array([u[0], 0, u[2]])
                u = unit(f) * math.sqrt(max(1 - y * y, 0)) + np.array([0, y, 0])
            self.u[i] = u
            B = arc(want, u) @ W
            T = np.eye(4)
            T[:3, :3], T[:3, 3] = B, at_ - B @ self.rest[i]
            out.append(T)
            at_ = at_ + u * self.l[i]
        return out

    def quiet(self, holds, loop, fps):
        """The turns that take back `level` of how the part it hangs from swings about its middle way."""
        Q = np.array([quat(M[:3, :3]) for M in holds])
        for i in range(1, len(Q)):
            Q[i] *= -1 if Q[i] @ Q[i - 1] < 0 else 1
        if loop:
            mid = np.tile(Q[:-1].mean(0), (len(Q), 1))
        else:
            w = np.exp(-.5 * (np.arange(-fps, fps + 1) / (.30 * fps)) ** 2)
            P = np.pad(Q, ((fps, fps), (0, 0)), mode="edge")
            mid = sum(k * P[i:i + len(Q)] for i, k in enumerate(w / w.sum()))
        return [mat(slerp(q, m / np.linalg.norm(m), self.level)) @ mat(q).T for q, m in zip(Q, mid)]

    def run(self, rig, frames, loop, style, fps):
        n, dt = len(frames), 1.0 / fps
        moves = [[f[j].copy() for j in self.joints] for f in frames]
        root = np.array([at(M[0], self.rest[0]) for M in moves])
        if self.level:
            for M, p, R in zip(moves, root, self.quiet([f[self.held] for f in frames], loop, fps)):
                T = about(p, R)
                M[:] = [T @ X for X in M]
        if loop:
            self.w = self.w * self.round
        acc = track(root, dt, loop)
        self.u = np.array([M[:3, :3] @ d for M, d in zip(moves[0], self.d)])
        rounds = max(3, int(math.ceil(6.0 / ((n - 1) * dt)))) if loop else 1
        sub = 4
        for r in range(rounds + (1 if loop else 0)):
            last = r == rounds - (0 if loop else 1)
            for i in range(n):
                if loop and i == n - 1:
                    break
                for q in range(sub * (60 if not loop and i == 0 else 1)):
                    out = self.step(moves[i], root[i], acc[i] if loop or i else acc[i] * 0, dt / sub, style.water is not None)
                if last:
                    if self.carries:
                        T = out[-1] @ np.linalg.inv(frames[i][self.joints[-1]])
                        for j in self.carries:
                            frames[i][j] = T @ frames[i][j]
                    for j, M in zip(self.joints, out):
                        frames[i][j] = M
        if loop:
            for j in self.joints + self.carries:
                frames[-1][j] = frames[0][j]
        return frames


def run(rig, frames, loop, style, fps=60, speed=0.0):
    """Adds all that is loose to every frame (a list of dicts joint -> rigid move). `speed`: forward, for the wind."""
    hung(rig, frames, loop, style, fps, speed)
    for name, q in rig.animal.get("loose", {}).items():
        if q["kind"] == "tail" and name not in style.held:
            Chain(rig, name, q, np.array(q["tip"], float) * [-1, 1, 1]).run(rig, frames, loop, style, fps)
    return frames
