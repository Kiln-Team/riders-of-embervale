# SPDX-License-Identifier: MIT
"""An animal on its way through the world as the game would show it: its clips, played as fast as the ground goes by, one gait fading into the next, a stop at the end. For films and checks; the
mod itself takes nothing from here.

    ride = Ride(rig, Way([(0, 2.4), (4, 2.4), (6, 12)], [(8, 0), (8.5, 1), (10, 1)], stop=12), seconds=15)
    ride.moves          [picture][joint] -> 4x4, from the body at rest to its place in the world

Between two gaits the game fades (a gait's "fade", seconds), and the new one begins at the moment of the old one's stride in which the feet that stand slide least (begins)."""
import functools
import math

import numpy as np

from . import follow, gait as gaits, leaping, stepping, turning
from .clip import Clip, gait_clip
from .gait import FPS, G
from .space import D, mat, quat, smooth

FADE = .28
EASE = .15                          # seconds in which body, head and tail go over from a gait into a leap or a stop; the legs know where they come from
PUSH = .10                          # seconds a leg pushes or gives at either end of a leap


class Table:
    """A clip as numbers, quick to mix: where every joint is and how it is turned, picture by picture."""

    def __init__(self, rig, clip, names):
        P = np.array([rig.p[j] for j in names])
        M = np.array([[f.get(j, np.eye(4)) for j in names] for f in clip.frames])
        self.at = np.einsum("fjab,jb->fja", M[:, :, :3, :3], P) + M[:, :, :3, 3]
        self.turn = np.array([[quat(m[:3, :3]) for m in f] for f in M])
        for i in range(1, len(self.turn)):
            self.turn[i] *= np.where((self.turn[i] * self.turn[i - 1]).sum(1) < 0, -1, 1)[:, None]
        self.clip, self.n = clip, len(clip.frames) - 1
        self.v, self.T = clip.speed[1], clip.stride or clip.seconds

    def look(self, i):
        """At the picture i, a number between two of them."""
        i = i % self.n if self.clip.loop else min(max(i, 0.0), self.n - 1e-9)
        k = int(i)
        w = i - k
        return (1 - w) * self.at[k] + w * self.at[k + 1], (1 - w) * self.turn[k] + w * self.turn[k + 1]


def mixed(looks):
    """[(share, (places, turns))] -> one."""
    whole = sum(w for w, _ in looks)
    P = sum(w * p for w, (p, _) in looks) / whole
    first = looks[0][1][1]
    Q = sum(w * q * np.where((q * first).sum(1) < 0, -1, 1)[:, None] for w, (_, q) in looks)
    return P, Q / np.linalg.norm(Q, axis=1, keepdims=True)


def matrices(P, Q, rest):
    """Places and turns -> moves from the body at rest."""
    x, y, z, w = Q.T
    M = np.tile(np.eye(4), (len(P), 1, 1))
    M[:, :3, :3] = np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
                             2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], 1).reshape(-1, 3, 3)
    M[:, :3, 3] = P - np.einsum("jab,jb->ja", M[:, :3, :3], rest)
    return M


def begins(rig, old, new, v, fade=FADE, steps=20, at=0.0):
    """When one gait (Gaits) takes over from another at `v` metres a second: [(where in the stride of the old one, how far the feet that stand slide meanwhile, metres)], best first. The new one
    begins at its own beginning: the game starts a clip there and nowhere else (`at`: if it began there instead, for whoever looks for a better beginning)."""
    span = max(round(fade * FPS), 2)

    def way(g, start):
        X = np.array([g.toes(start + i / FPS * g.rate(v), v) for i in range(span + 1)])
        return X, X[:, :, 1] < .012                                                      # [picture, foot, xyz]; whether it stands
    B, b = way(new, at)
    w = np.array([smooth(i / span) for i in range(span + 1)])[:, None, None]
    out = []
    for s in range(steps):
        A, a = way(old, s / steps)
        d = B - A                                                                        # the foot shown is A + w d: over the ground it goes as far as it leaves the one that stands
        P = np.linalg.norm(np.diff(w * d, axis=0)[:, :, [0, 2]], axis=2) * (a[1:] & a[:-1])
        Q = np.linalg.norm(np.diff((1 - w) * d, axis=0)[:, :, [0, 2]], axis=2) * (b[1:] & b[:-1])
        out.append((s / steps, float(((1 - w[1:, :, 0]) * P + w[1:, :, 0] * Q).sum(0).max())))
    return sorted(out, key=lambda r: r[1])


class Way:
    """speed: (seconds, metres a second); turn: (seconds, share of the sharpest turn at that speed, + to the left); stop: from when on it is pulled up; leaps: from when on it goes over something."""

    def __init__(self, speed, turn=((0, 0),), stop=None, leaps=()):
        self.speed, self.turn, self.stop, self.leaps = speed, turn, stop, tuple(leaps)

    @staticmethod
    def _at(keys, t):
        for (a, x), (b, y) in zip(keys, keys[1:]):
            if t <= b:
                return x + (y - x) * smooth(t, a, b) if t > a else x
        return keys[-1][1]

    def v(self, t):
        return self._at(self.speed, t)

    def share(self, t):
        return self._at(self.turn, t)


class Gaits:
    """One gait with its speeds and its turns, as the graph mixes them. `ph` everywhere: where in the clip, 0 to 1; the clip begins at the phase `starts` of the stride."""

    def __init__(self, rig, name, names):
        self.name, self.q = name, rig.animal["gaits"][name]
        life = lambda t, ph, b, T: None
        self.starts = gaits.starts(rig, name)
        cut = lambda g: Table(rig, gait_clip(rig, name, g, 1, follow.Style(), life, start=self.starts), names)
        straight = gaits.speeds(rig, name)
        self.straight = sorted((cut(g) for g in straight.values()), key=lambda t: t.v)
        at, clip = self.q.get("turns_at", [""]), self.q["clip"]
        self._round = functools.cache(lambda s: sorted((cut(turning.round_a_turn(straight[f"{clip}_{w}" if w else clip], name, s)) for w in at), key=lambda t: t.v))
        ends = [(names.index(leg.parts[-1][0]), leg.T - rig.p[leg.parts[-1][0]]) for leg in rig.legs.values()]
        self._ends, self._reach = [i for i, _ in ends], np.array([r for _, r in ends])

    @staticmethod
    def _by_speed(tables, v):
        v = min(max(v, tables[0].v), tables[-1].v)
        for a, b in zip(tables, tables[1:]):
            if v <= b.v:
                w = (v - a.v) / (b.v - a.v)
                return [(1 - w, a), (w, b)]
        return [(1.0, tables[-1])]

    def look(self, ph, v, share):
        side = 1 if share > 0 else -1
        parts = [(w * (1 - abs(share)), t) for w, t in self._by_speed(self.straight, v)]
        if share:
            parts += [(w * abs(share), t) for w, t in self._by_speed(self._round(side), v)]
        return mixed([(w, t.look(ph * t.n)) for w, t in parts if w > 1e-6])

    def toes(self, ph, v):
        """Where the ends of the feet are, in the body's frame."""
        P, Q = self.look(ph, v, 0)
        return np.array([P[i] + mat(Q[i]) @ r for i, r in zip(self._ends, self._reach)])

    def phase(self, stride):
        """Where in the clip the moment `stride` of the stride is."""
        return (stride - self.starts) % 1

    def rate(self, v):
        """Strides a second. Outside of what its clips are made for they run faster or slower."""
        return v / min(max(v, self.straight[0].v), self.straight[-1].v) / self.straight[0].T


def eased(s, gait, one, legs):
    """`one` (places, turns) begins where the look `gait` leaves off, all but the legs: over the first EASE seconds."""
    if s >= EASE:
        return one
    w = np.where(legs, 1.0, smooth(s, 0, EASE))[:, None]
    P, Q = gait
    Q = Q * np.where((Q * one[1]).sum(1) < 0, -1, 1)[:, None]
    Q = w * one[1] + (1 - w) * Q
    return w * one[0] + (1 - w) * P, Q / np.linalg.norm(Q, axis=1, keepdims=True)


class Over:
    """A leap out of a gallop and back into it: the clips "leap" and "land_run", and how high it is meanwhile: as high as something thrown that is as long in the air."""

    def __init__(self, rig, gait, names):
        g = gaits.gait(rig, gait.name)
        up, down = leaping.leap(rig), leaping.land_run(rig, "land_run", g)
        off, on = leaping.air(rig, g)
        self.up, self.down = Table(rig, up, names), Table(rig, down, names)
        self.leaves, self.lands, self.T, self.S = gait.phase(off), gait.phase(on), up.seconds, down.seconds
        self.gait, self.rate = gait, 1 / g.T

    def height(self, s):
        return max(G / 2 * s * (self.T - s), 0.0)

    def look(self, s, v):
        if s < self.T:
            return self.up.look(s * FPS)
        a = self.down.look((s - self.T) * FPS)
        w = smooth(s - self.T, self.S - .25, self.S)
        return a if w <= 0 else mixed([(1 - w, a), (w, self.gait.look(self.at(s), v, 0))])

    def at(self, s):
        """Where the gait is meanwhile, once it is down."""
        return (self.lands + (s - self.T) * self.rate) % 1


class Ride:
    def __init__(self, rig, way, seconds, idle=None, fps=FPS):
        self.rig, self.seconds, self.fps = rig, seconds, fps
        self.names = [n for n in rig.names if n != rig.animal["skeleton"]["root"]]
        legs = np.array([any(n in part for leg in rig.legs.values() for part in leg.parts) for n in self.names])
        self.rest = np.array([rig.p[j] for j in self.names])
        q = rig.animal["gaits"]
        self.gaits = {}
        order = sorted(q, key=lambda k: q[k]["speed"])
        has = lambda k: self.gaits.setdefault(k, None) or self.gaits.__setitem__(k, Gaits(rig, k, self.names)) or self.gaits[k]
        begin = {}
        x, z, head, t, dt = 0.0, 0.0, 0.0, 0.0, 1 / fps
        now, ph = next(k for k in reversed(order) if way.v(0) >= q[k]["from"] or k == order[0]), 0.0
        old, fades = [], {}
        self.moves, self.way, self.said = [], [], [(0.0, now)]
        pull = since = over = ready = None
        highs = []
        steers = way.share(0)
        leaps, self.leaps = list(way.leaps), []                                                         # [(where it leaves the ground, where it comes down, heading)]
        n = round(seconds * fps)
        for i in range(n + 1):
            t = i * dt
            v, share = way.v(t), way.share(t)
            if over and t - since >= over.T + over.S - 1e-9:
                ph, over, old = over.at(t - since), None, []
            if over:
                share = 0.0
            share = steers = min(max(share, steers - 4 * dt), steers + 4 * dt)                          # after a leap it goes into the turn as anywhere else
            if over:
                pass
            elif leaps and t >= leaps[0] and now == leaping.numbers(rig)["gait"] and pull is None and t - fades.get(now, -9) > q[now].get("fade", FADE):
                o = ready = ready or Over(rig, has(now), self.names)
                if abs((ph - o.leaves + .5) % 1 - .5) <= has(now).rate(v) * dt / 2 + 1e-9:
                    over, since, share, steers = o, t, 0.0, 0.0
                    self.leaps.append((x, z, head, v * o.T))
                    self.said.append((t, f"leaps, {v * o.T:.1f} m far and {o.height(o.T / 2):.2f} m high"))
                    leaps.pop(0)
            if pull is None and not over:
                k = order.index(now)
                if k + 1 < len(order) and v >= q[order[k + 1]]["from"]:
                    new = order[k + 1]
                elif k and v < q[now]["until"]:
                    new = order[k - 1]
                else:
                    new = now
                if new != now and not any(t - a < q[k].get("fade", FADE) for k, a in fades.items()):
                    if (now, new) not in begin:
                        begin[now, new] = begins(rig, has(now), has(new), v, q[new].get("fade", FADE))
                    p = min(begin[now, new], key=lambda r: abs((r[0] - ph + .5) % 1 - .5))
                    if p[1] <= 1.25 * begin[now, new][0][1] + .01:                                            # it waits for a good moment, a stride at most
                        old, fades = [(now, ph)], {new: t}
                        now, ph = new, (ph - p[0]) % 1
                        self.said.append((t, f"{new} (feet slide up to {p[1] * 100:.0f} cm as it takes over)"))
                if way.stop is not None and t >= way.stop:
                    g = gaits.gait(rig, now)
                    p = stepping.Pull(rig, g)
                    if abs((ph + has(now).starts - p.begins + .5) % 1 - .5) <= has(now).rate(v) * dt / 2 + 1e-9:
                        pull, since = p, t
                        self.stop = Table(rig, stop_clip(rig, "stop", p), self.names)
                        self.said.append((t, f"stop, stands after {p.S:.2f} s and {p.x(9):.1f} m"))
            highs.append(over.height(t - since) if over else 0.0)
            if over:
                s = t - since
                (P, Q), rate = eased(s, has(now).look(over.leaves + s * over.rate, v, 0), over.look(s, v), legs), 0.0
            elif pull is None:
                looks = [(1.0, has(now).look(ph, v, share))]
                fade = q[now].get("fade", FADE)
                if now in fades and t - fades[now] < fade:
                    w = smooth(t - fades[now], 0, fade)
                    o, op = old[0]
                    looks = [(w, looks[0][1]), (1 - w, has(o).look(op, v, share))]
                rate = share * turning.at(rig.animal["turns"]["rate"], v)
                P, Q = mixed([q for q in looks if q[0] > 1e-6])
            else:
                s = t - since
                v, rate = pull.go.v(s), 0.0
                P, Q = eased(s, has(now).look(ph + s * has(now).rate(way.v(since)), way.v(since), 0), self.stop.look(s * FPS), legs)
                if idle and s > self.stop.n / FPS - .35:
                    w = smooth(s - self.stop.n / FPS + .35, 0, .35)
                    P, Q = mixed([q for q in ((1 - w, (P, Q)), (w, idle.look((s - self.stop.n / FPS + .35) * FPS))) if q[0] > 1e-6])
            M = matrices(P, Q, self.rest)
            W = np.eye(4)
            c, s_ = math.cos(head * D), math.sin(head * D)
            W[:3, :3] = [[c, 0, s_], [0, 1, 0], [-s_, 0, c]]
            W[:3, 3] = x, 0, z
            self.moves.append(W @ M)
            self.way.append((x, z, head, v, rate))
            half = (head + rate * dt / 2) * D
            step = (pull.x(t - since + dt) - pull.x(t - since)) if pull else (v + way.v(t + dt)) / 2 * dt
            x, z, head = x + math.sin(half) * step, z + math.cos(half) * step, head + rate * dt
            if pull is None:
                r = has(now).rate(v)
                ph = (ph + r * dt) % 1
                old = [(o, (op + has(o).rate(v) * dt) % 1) for o, op in old]
        self.moves, self.way = np.array(self.moves), np.array(self.way)
        push = round(PUSH * fps)                                                                        # nothing leaves the ground or lands from one picture to the next
        w = push + 1 - np.abs(np.arange(-push, push + 1))
        self.high = np.convolve(np.pad(highs, push, mode="edge"), w / w.sum(), "valid")
        self.moves[:, :, 1, 3] += self.high[:, None]

    def slides(self):
        """{leg: (how far a foot goes over the ground while it is on it, most in one step; when)}, millimetres and seconds: over all fades."""
        out = {}
        for k, leg in self.rig.legs.items():
            j = self.names.index(leg.parts[-1][0])
            pts = [leg.T] if leg.H is None or np.allclose(leg.H, leg.T) else [leg.T, leg.H]
            X = np.array([np.einsum("fab,b->fa", self.moves[:, j, :3, :3], p) + self.moves[:, j, :3, 3] for p in pts])
            low = X[:, :, 1].argmin(0)
            down = X[:, :, 1].min(0) < .012
            worst, gone, a = (0.0, 0.0), 0.0, 0
            for i in range(1, len(down)):
                if not (down[i] and down[i - 1]):
                    gone = np.zeros(3)
                    continue
                gone = gone + X[low[i], i] - X[low[i], i - 1]
                d = math.hypot(gone[0], gone[2]) * 1000
                if d > worst[0]:
                    worst = d, i / self.fps
            out[k] = worst
        return out


    def jumps(self, most=5):
        """[(picture, joint, metres a second)]: where body, head or tail go another way from one picture to the next, against how they move around it; the worst first. A tail that did 3.5 was seen in a film; 1 to 2 is how a shoulder lands.
        Legs are left out: a foot that lands stops at once."""
        body = [i for i, n in enumerate(self.names) if not any(n in part for leg in self.rig.legs.values() for part in leg.parts)]
        M = self.moves[:, body]
        P = np.einsum("fjab,jb->fja", M[:, :, :3, :3], self.rest[body]) + M[:, :, :3, 3]
        A = np.linalg.norm(np.diff(P, 2, axis=0), axis=2) * self.fps
        B = A - 2 * np.array([np.median(A[max(0, i - 8):i + 9], 0) for i in range(len(A))])
        out = []
        for q in np.argsort(-B, axis=None):
            i, j = divmod(int(q), B.shape[1])
            if all(abs(i + 1 - a) > 5 for a, _, _ in out):
                out.append((i + 1, self.names[body[j]], float(A[i, j])))
                if len(out) == most:
                    break
        return out


def stop_clip(rig, name, p, loose=follow.run, comes=True):
    """The clip of a pull (stepping.py). comes: what is loose knows the strides before it; without that a tail would begin at rest."""
    n = round(p.seconds * FPS)
    made = [p.pose(i / FPS) for i in range(n + 1)]
    frames = [f[0] for f in made]
    frames = leaping.follows(rig, leaping.running(p.g, p.begins, leaping.COMES) if comes else [], frames, loose, p.go.v)
    steps = [dict(foot=k, at=round(c.on, 4), strength=round(.4 + .6 * p.share(c.on), 2), pos=rig.legs[k].T + np.array([0, 0, c.ahead])) for k, row in p.contacts.items() for c in row if 0 <= c.on <= p.seconds]
    c = Clip(name, frames, False, [f[2] for f in made], steps=sorted(steps, key=lambda q: q["at"]))
    c.going = p.go
    return c
