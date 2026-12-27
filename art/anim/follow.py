# SPDX-License-Identifier: MIT
"""The horse's hair moves after it: tail and mane. Damped springs, driven by how the part they hang from speeds up and turns. A looping clip is run round and round until it repeats
exactly. What the saddle has that is loose: art/kit/follow.py."""
import math

import numpy as np

import rig as R
from kit.follow import SUB, G, Spring, Style, arc, blend_moves, hung, track, val

__all__ = "Style", "Tail", "run"


# The tail as it hangs, from the dock's root to the tip (art/model/hair.py: TAIL), and how far down it the joints tail_001..005 act (hair.py: at).
HANG = np.array([[2.075, -.72], [2.075, -.82], [2.015, -.945], [1.880, -1.065], [1.690, -1.135], [1.430, -1.165], [1.130, -1.172], [.830, -1.165], [.540, -1.150]])
HOLD = (.055, .20, .44, .72)


def hanging(n=401):
    """The rest curve (y, z), evenly spaced, and its length."""
    k = np.r_[0, np.cumsum(np.linalg.norm(np.diff(HANG, axis=0), axis=1))]
    fy, fz = R.Spline(k, HANG[:, 0], 0, -1), R.Spline(k, HANG[:, 1], -1, 0)
    c = np.array([[fy(x), fz(x)] for x in np.linspace(0, k[-1], n)])
    ln = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    s = np.linspace(0, ln[-1], n)
    return np.stack([0 * s, np.interp(s, ln, c[:, 0]), np.interp(s, ln, c[:, 1])], 1), ln[-1]


class Tail:
    """Bone at the top and hair below. The dock is a spring that the horse lifts and swings and that the croup throws about; from its end the hair
    hangs as a chain with its own weight, some stiffness and the air it is dragged through. So the lift at speed, the wave that runs down to the tip and
    the tip's lateness come out of the horse's own motion."""
    BONE = (.055, .13, .205)
    LINKS = 8
    PUSH = 24.0                                               # how hard the croup throws the dock
    END, FAST = 14.0, 120.0                                   # stiffness of the hair's end; what is added at a run, where the wind presses the hair together
    SHARP = .20                                               # the bend from one link to the next from which the hair resists more and more
    LIMIT = .26                                               # and the most it ever takes
    TOP = 11.0                                                # m/s, no hair goes faster than that
    RUB, DRAG = 12.0, 3.0                                     # how much neighbours keep together; what the air takes from a fast swing, so it never cracks like a whip
    FLOAT, WET = 6.0, 7.0                                     # hair under water goes up (m/s^2), and the water takes it along so much more than air does
    DEEP, STREAM = (.17, .34), 3.0                            # in water that stands still it lies so deep, metres, at the dock and at the tip; from so many m/s on it streams along the surface

    def __init__(self, croup, seconds, stiff=1.0, seed=1, water=None):
        self.water = water
        C, self.length = hanging()
        s = np.r_[self.BONE, np.linspace(self.BONE[-1], 1, self.LINKS + 1)[1:]]
        self.s = s
        self.rest = np.stack([np.interp(s, np.linspace(0, 1, len(C)), C[:, i]) for i in range(3)], 1)
        d = np.diff(self.rest, axis=0)
        self.l = np.linalg.norm(d, axis=1)
        self.d = d / self.l[:, None]
        self.hold = np.stack([np.interp(HOLD, np.linspace(0, 1, len(C)), C[:, i]) for i in range(3)], 1)
        self.left = np.cumsum(self.l[:1:-1])[::-1]             # hair from the start of each link to the tip
        self.edge = C[::-1]                                   # for the buttocks: height -> how far forward the hair may go
        mid = (s[2:-1] + s[3:]) / 2
        self.scale = stiff
        self.droop = 0.0
        self.stiff = stiff * (240 * np.exp(-(mid - self.BONE[-1]) / .24) + self.END)
        self.air = np.interp(s[3:], [.2, .5, 1], [.12, .17, .26])
        self.mass = np.interp(s[3:], [.2, .55, 1], [1.0, .9, .55])
        self.dock = Spring(2, 12.5, .50)
        self.T = seconds
        rng = np.random.default_rng(seed)
        self.gust = [(max(1, round(f * seconds)), p, k, a) for f, k, a, p in zip((.75, 1.7, 2.6), (1.5, 3.5, 5.0), (.085, .060, .035), rng.uniform(0, 6.28, 3))]
        self.x = self.v = None
        self.links(croup, 0.0, 0.0)
        self.x = self.at_bone[-1] + np.cumsum(np.array([self.Rb[-1] @ q for q in self.d[2:]]) * self.l[2:, None], 0)
        self.v = np.zeros_like(self.x)

    def links(self, croup, lift, side):
        """The dock's two bones: the joints of the tail bend one after the other."""
        P = croup[:3, :3]
        p = [R.at(croup, self.rest[0])]
        self.Rb = []
        for k, w in enumerate((.62, 1.0)):
            B = P @ R.Rx(lift * w)
            u = B @ self.d[k]
            across = np.cross(u, B @ np.array([1.0, 0, 0]))
            u = u * math.cos(math.radians(side * w)) + B @ np.array([1.0, 0, 0]) * math.sin(math.radians(side * w)) if abs(across @ across) > 1e-9 else u
            B = arc(B @ self.d[k], u) @ B
            self.Rb.append(B)
            p.append(p[-1] + u * self.l[k])
        self.at_bone = p

    def along(self, w, at, P, i):
        """Where a link would like to point: on from the one before it, or, where more hair is left than there is room below, down and away behind the horse."""
        k = min(1, max(0, (self.left[i] - at[1] + .12) / .35)) * min(1, (i + 1) / 3)
        if k <= 0:
            return w
        away = np.array([-P[0, 2], 0, -P[2, 2]])
        g = R.unit(away * max(np.linalg.norm(away), .2) + np.array([0, -max(at[1] - .06, 0) * 2.0, 0]))
        return R.unit(w * (1 - k) + g * k)

    def step(self, croup, acc, lift, side, wind, t, dt, loose=1.0):
        P = croup[:3, :3]
        a = P.T @ acc
        a = a * min(1, 14 / max(np.linalg.norm(a), 1e-9))      # hair does not feel more than about a gravity and a half
        c, s = math.cos(math.radians(self.dock.x[0])), math.sin(math.radians(self.dock.x[0]))
        # what the croup's jerks do to the dock with its load of hair, degrees/s^2: up throws it down, forward throws it back
        d = np.array([0, self.d[1][1] * c - self.d[1][2] * s, self.d[1][1] * s + self.d[1][2] * c])
        push = np.array([a[1] * d[2] - a[2] * d[1], -a[0]]) * self.PUSH * loose
        pitch = math.degrees(math.atan2(P[1, 2], math.hypot(P[0, 2], P[2, 2])))
        lift += .95 * max(pitch - 12, 0)                        # a horse that rears holds its tail out of its hocks: the hair goes on hanging straight down
        low = -12.0
        if self.droop and pitch < -12:                          # a croup thrown up: the dock is pressed down between the buttocks instead of lying over the back
            lift += self.droop * (pitch + 12)
            low = max(-12 + self.droop * (pitch + 12), -48.0)
        self.dock.step(np.array([lift, side]), push, dt)
        x = np.array([np.clip(self.dock.x[0], low, 70), np.clip(self.dock.x[1], -38, 38)])
        old = self.at_bone[-1]
        self.links(croup, *x)
        base = self.at_bone[-1]
        n = len(self.x)
        # targets of the bending: each link goes on where the one before it points
        lies = float(np.clip((self.left[0] + .1 - base[1]) / .6, 0, 1))      # a dock lower than the hair is long: the hair goes along the ground, folds and comes to rest
        X = np.vstack([base, self.x])
        u = np.diff(X, axis=0)
        u /= np.linalg.norm(u, axis=1)[:, None]
        B = self.Rb[-1]
        want = np.zeros((n, 3))
        for i in range(n):
            w = B @ self.d[2 + i]
            want[i] = self.along(w, X[i], P, i)
            B = arc(w, u[i]) @ B
        bend = want - u
        run = min(np.linalg.norm((base - old) / dt + np.array([0, 0, wind])) / 8, 1) ** 2      # the wind this end of the dock feels: from the way the horse goes and from its own throw
        bend = bend * ((self.stiff + self.scale * self.FAST * run) * (1 - .5 * lies) * self.l[2:] * np.minimum(1 + (bend * bend).sum(1) / self.SHARP ** 2, 12))[:, None]     # a lock of hair takes no sharp bend
        f = np.zeros((n, 3))
        wet = np.zeros(n) if self.water is None else np.clip((self.water + .02 - self.x[:, 1]) / .08, 0, 1)
        f[:, 1] = -G + (G + self.FLOAT) * wet
        if self.water is not None:
            deep = np.interp(self.s[3:], (self.BONE[-1], 1), self.DEEP) * min(1, max(0, 1 - wind / self.STREAM))
            f[:, 1] = -G + (G + self.FLOAT) * np.clip((self.water - deep + .02 - self.x[:, 1]) / .08, 0, 1)
        f += bend
        f[:-1] -= bend[1:] * (self.mass[1:] / self.mass[:-1])[:, None] * .5
        W = np.zeros((n, 3))
        W[:, 2] = -wind
        ph = self.s[3:]
        for k, p, q, amp in self.gust:
            g = np.sin(2 * math.pi * k * t / self.T - q * ph + p) * amp * wind * np.clip((ph - .2) * 2, 0, 1)
            W[:, 0] += g
            W[:, 1] += .55 * np.roll(g, 1)
        r = W - self.v
        r = r - u * (r * u).sum(1)[:, None] * .75
        f += r * np.linalg.norm(r, axis=1)[:, None] * (self.air * (1 + self.WET * wet))[:, None] + r * (4.0 * wet)[:, None]
        # the hair rubs on itself: neighbours keep together
        V = np.vstack([(base - old) / dt, self.v])
        f += (V[:-1] - self.v) * self.RUB * (1 + 1.2 * run) - self.v * np.linalg.norm(self.v, axis=1)[:, None] * self.DRAG - self.v * 14 * lies
        new = self.x + self.v * dt + f * dt * dt
        im = 1 / self.mass
        for _ in range(2):                                    # the links keep their length
            Y = np.vstack([base, new])
            e = np.diff(Y, axis=0)
            ln = np.linalg.norm(e, axis=1)
            e /= ln[:, None]
            A = np.diag(im + np.r_[0, im[:-1]])
            k = -(e[1:] * e[:-1]).sum(1) * im[:-1]
            A += np.diag(k, 1) + np.diag(k, -1)
            lam = np.linalg.solve(A, self.l[2:] - ln)
            new += e * (lam * im)[:, None]
            new[:-1] -= e[1:] * (lam[1:] * im[:-1])[:, None]
        # and no link turns further from the one before it than a lock of hair can
        Y = np.vstack([base, new])
        e = np.diff(Y, axis=0)
        e /= np.linalg.norm(e, axis=1)[:, None]
        B = self.Rb[-1]
        most, ease = self.LIMIT + .2 * lies, .8 * lies         # hair on the ground is pulled out of a fold, not snapped
        for i in range(n):
            r = B @ self.d[2 + i]
            w = self.along(r, Y[i], P, i)
            c = float(w @ e[i])
            if c < math.cos(most):
                to = most + (math.acos(max(c, -1.0)) - most) * ease
                e[i] = w * math.cos(to) + R.unit(e[i] - w * c) * math.sin(to)
            B = arc(r, e[i]) @ B
        new = base + np.cumsum(e * self.l[2:, None], 0)
        # not into the buttocks, not through the ground
        q = (new - croup[:3, 3]) @ P
        lim = np.interp(q[:, 1], self.edge[:, 1], self.edge[:, 2]) + .035
        over = np.maximum(q[:, 2] - lim, 0) * (np.abs(q[:, 0]) < .4)
        new -= np.outer(over, P[:, 2])
        ahead = np.array([P[0, 2], 0, P[2, 2]])                # nor through between the hind legs when the horse rears: what hangs stays behind the dock's end
        ahead /= max(np.linalg.norm(ahead), .2)
        over = np.maximum((new - base) @ ahead - .05, 0) * np.clip((base[1] - .05 - new[:, 1]) / .15, 0, 1)
        new -= np.outer(over, ahead)
        low = new[:, 1] < .05
        go = new - self.x
        go *= np.minimum(1, self.TOP * dt / np.maximum(np.linalg.norm(go, axis=1), 1e-9))[:, None]
        new = self.x + go
        self.v = go / dt
        if low.any():
            new[low, 1] = .05
            self.v[low] *= np.array([.9, 0, .9])
        self.x = new

    def frames(self):
        """Rigid moves of tail_002..005."""
        X = np.vstack([np.array(self.at_bone), self.x])
        u = np.diff(X, axis=0)
        u /= np.linalg.norm(u, axis=1)[:, None]
        B, turn = self.Rb[0], [R.quat(self.Rb[0])]
        for i in range(1, len(u)):
            w = B @ self.d[i]
            B = arc(w, u[i]) @ B
            turn.append(R.quat(B))
        mid = (self.s[:-1] + self.s[1:]) / 2
        out = []
        for s, p in zip(HOLD, self.hold):
            k = int(np.clip(np.searchsorted(mid, s) - 1, 0, len(mid) - 2))
            B = R.mat(R.slerp(turn[k], turn[k + 1], float(np.clip((s - mid[k]) / (mid[k + 1] - mid[k]), 0, 1))))
            if s == HOLD[-1]:                                 # the last one carries all the hair below it: it points along the mean of that
                w = R.mat(turn[-4])
                B = arc(R.unit(w @ self.d[-2]), R.unit(.5 * u[-3] + .3 * u[-2] + .2 * u[-1])) @ w
            M = np.eye(4)
            M[:3, :3] = B
            M[:3, 3] = np.array([np.interp(s, self.s, X[:, i]) for i in range(3)]) - B @ p
            out.append(M)
        return out


def run(rig, frames, loop, style, fps=60, speed=0.0):
    """Adds the followers to every frame (a list of dicts joint -> rigid move). `speed`: forward, for the wind on the hair."""
    hung(rig, frames, loop, style, fps, speed)
    dt = 1.0 / fps
    n = len(frames)
    p = rig.p
    # mane: the tips lag the crest
    mane = []
    for i in range(1, 7):
        b, t = f"mane_base_0{i}", f"mane_top_0{i}"
        base = [f[b] for f in frames]
        acc = track(np.array([R.at(M, p[t]) for M in base]), dt, loop)
        mane.append((t, p[b], base, acc, Spring(2, 14.0 - i * .5, .30)))
    # tail
    seg = ["tail_002", "tail_003", "tail_004", "tail_005"]
    dock = [f["tail_001"] for f in frames]
    tacc = track(np.array([R.at(M, p["tail_003"]) for M in dock]), dt, loop)
    tail = Tail(dock[0], (n - 1) * dt, style.stiff, water=style.water)
    tail.droop = style.droop
    TSUB = 6
    twopi = 2 * math.pi
    rounds = 1
    if loop:
        rounds = max(3, int(math.ceil(9.0 / ((n - 1) * dt))))
    first = None
    for rnd in range(rounds + (1 if loop else 0)):
        last = rnd == rounds - (0 if loop else 1)
        for i in range(n):
            if loop and i == n - 1:
                break                                # the last frame is the first one
            t = i * dt
            warm = 240 if (not loop and i == 0) else 1   # a single clip starts settled
            f = frames[i]
            v = val(speed, t)
            wind = val(style.wind, t) + v
            for tj, hinge, base, acc, sp in mane:
                B = base[i][:3, :3]
                a = B.T @ (acc[i] if warm == 1 else np.zeros(3))
                sway = (.5 + .12 * min(wind, 12)) * math.sin(twopi * (t / (n - 1) / dt * (3 if loop else 1.5)) + hinge[2] * 3)
                tgt = np.array([-.5 * min(wind, 12) + .5 * sway, sway])
                for _ in range(SUB * warm):
                    sp.step(tgt, np.array([-a[2], a[0]]) * 120 * style.loose + np.array([-a[1], 0]) * 45, dt / SUB)
                x = np.clip(sp.x, -16, 16)
                if last:
                    f[tj] = base[i] @ R.about(hinge, R.Rz(x[1]) @ R.Rx(x[0]))
            carry = val(style.tail, t)
            sw = val(style.swish, t) if style.swish else 0.0
            nx = i + 1 if i + 1 < n else i
            for w in range(warm):
                for q in range(TSUB):
                    still = warm > 1 and w < warm - 1
                    B = dock[i] if still or nx == i else blend_moves(dock[i], dock[nx], (q + 1) / TSUB)
                    if last and w == warm - 1 and q == 0:
                        for j, M in zip(seg, tail.frames()):
                            f[j] = M
                    tail.step(B, 0 * tacc[i] if still else tacc[i], carry, sw, wind, t, dt / TSUB, style.loose)
    if loop:
        names = [q[0] for q in mane] + seg
        for j in names:
            frames[-1][j] = frames[0][j]
    return frames
