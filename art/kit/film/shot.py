# SPDX-License-Identifier: MIT
"""One shot of the promo film: a movement made by hand for one camera, not a clip for the game. An animal's own script (art/<key>/film.py) says where its joints are at a second; this writes them down:

  python3 art/<key>/film.py <clay.npz (clay.py)> <out.npz>

out.npz: the clay's points, joints and weights as clay.py has them, `bones` [pictures, joints, 3, 4] in the order of `names`, `fps`, `before`: the pictures before the shot's own 0. Metres, y up,
the shot's ground at 0, the nose along +z, the animal's right side at -x. `side` and `eyes` are two cameras for our own look at it (cpu.py): the film's, roughly, and one from the animal's right."""
import math

import numpy as np

from kit.space import D, Rx, about, at, unit
from kit.limb import spin

FPS, BEFORE, LONG = 60, 21, 150


def seconds():
    return (np.arange(BEFORE + LONG) - BEFORE) / FPS


def onto(a, b):
    """The shortest turn from the direction a to the direction b."""
    a, b = unit(a), unit(b)
    v, c = np.cross(a, b), float(a @ b)
    s = np.linalg.norm(v)
    return np.eye(3) if s < 1e-9 else spin(v / s, math.degrees(math.atan2(s, c)))


def way(up, side=0.0):
    """A direction: degrees up from level, and round from straight ahead to the animal's left."""
    u, w = up * D, side * D
    return np.array([math.sin(w) * math.cos(u), math.sin(u), math.cos(w) * math.cos(u)])


def back(up, side=0.0):
    """The same for what points backwards: 0 is straight back, + side to the animal's right."""
    u, w = up * D, side * D
    return np.array([-math.sin(w) * math.cos(u), math.sin(u), -math.cos(w) * math.cos(u)])


def put(p, R, to):
    """The rigid move that turns by R and brings the rest place p to `to`."""
    M = np.eye(4)
    M[:3, :3], M[:3, 3] = R, np.asarray(to) - R @ p
    return M


def two_bones(S, E, W, to, pole):
    """Shoulder S, elbow E, wrist W at rest, the wrist wanted at `to`, the elbow towards `pole`: the elbow's place, and the wrist's (nearer, if the arm is too short)."""
    a, b, d = np.linalg.norm(E - S), np.linalg.norm(W - E), to - S
    r = float(np.clip(np.linalg.norm(d), abs(a - b) * 1.02, (a + b) * .992))
    e = unit(d)
    x = (a * a - b * b + r * r) / (2 * r)
    n = unit(pole - e * (pole @ e))
    return S + e * x + n * math.sqrt(max(a * a - x * x, 0)), S + e * r


def spring(X, w, z, fps=FPS):
    """A thing with weight that is pulled after X: w how hard (rad/s), z how soon it is quiet (1: never past it). It starts at rest."""
    X = np.asarray(X, float)
    out, x, v, sub = np.empty_like(X), X[0].copy() if X.ndim > 1 else float(X[0]), 0.0, 8
    dt = 1 / fps / sub
    for i in range(len(X)):
        a, b = X[max(i - 1, 0)], X[i]
        for k in range(sub):
            t = a + (b - a) * (k + 1) / sub
            v = (v + dt * w * w * (t - x)) / (1 + 2 * z * w * dt)
            x = x + dt * v
        out[i] = x
    return out


def camera(eye, look, angle):
    eye, look = np.broadcast_to(eye, (BEFORE + LONG, 3)), np.broadcast_to(look, (BEFORE + LONG, 3))
    return np.c_[eye, look, np.full(len(eye), float(angle)), np.zeros(len(eye))].astype("f4")


def write(out, clay, frames, film, side):
    c = np.load(clay)
    names = [str(n) for n in c["names"]]
    B = np.array([[f.get(n, np.eye(4))[:3] for n in names] for f in frames]).astype("f4")
    flat = np.array([[-9, -.2, -9], [9, -.2, -9], [9, -.2, 9]], "f4")                         # cpu.py wants stones
    np.savez_compressed(out, bones=B, fps=FPS, before=BEFORE, side=film, eyes=side, way=np.zeros((len(B), 5), "f4"), **{"stones.P": flat, "stones.F": np.array([[0, 1, 2]], "i4")}, **{k: c[k] for k in c.files})
    return names, B, c["head"]


def bent(q, i, kinds=None, every=1):
    """The points of picture i."""
    out = []
    for k in kinds or [f[:-2] for f in q.files if f.endswith(".J")]:
        P, J, W, M = q[k + ".P"][::every], q[k + ".J"][::every].astype(int), q[k + ".W"][::every], q["bones"][i]
        out.append(sum(W[:, n, None] * (np.einsum("nab,nb->na", M[J[:, n]][:, :, :3], P) + M[J[:, n]][:, :, 3]) for n in range(J.shape[1])))
    return np.vstack(out)


def jumps(names, B, head, most=4):
    """The most sudden joints: how much a joint's speed changes from one picture to the next, m/s."""
    X = B[:, :, :, 3] + np.einsum("fjab,jb->fja", B[:, :, :, :3], head)
    V = np.linalg.norm(np.diff(X, 2, axis=0), axis=2) * FPS
    out = []
    for b in np.argsort(-V.max(0))[:most]:
        a = int(V[:, b].argmax())
        out.append((names[b], round((a + 1 - BEFORE) / FPS, 2), round(float(V[a, b]), 1)))
    return out


class Puppet:
    """The clay's own skeleton, for an animal that has no description of its own yet (clay.py writes `parent`)."""

    def __init__(self, clay):
        q = np.load(clay)
        self.names = [str(n) for n in q["names"]]
        self.p, self.tip = dict(zip(self.names, q["head"].astype(float))), dict(zip(self.names, q["tip"].astype(float)))
        self.over = {n: self.names[i] if i >= 0 else None for n, i in zip(self.names, q["parent"])}
        self.order = []
        while len(self.order) < len(self.names):                                                 # who hangs on another comes after it
            self.order += [n for n in self.names if n not in self.order and (self.over[n] is None or self.over[n] in self.order)]

    def pose(self, turns, shifts=None, whole=None):
        """turns: {joint: how it turns against what it hangs on}; shifts: {joint: metres, in the frame of what it hangs on}; whole: the move of everything."""
        out, shifts = {}, shifts or {}
        for n in self.order:
            M = np.eye(4) if whole is None else whole
            if self.over[n] is not None:
                M = out[self.over[n]]
            if n in turns or n in shifts:
                M = M @ about(self.p[n], np.asarray(turns.get(n, np.eye(3)))[:3, :3], shifts.get(n, (0, 0, 0)))
            out[n] = M
        return out


def above(q, i, every=3):
    """What is over the ground or the water in picture i: the share of the points, the highest one, and which joints they hang on, highest first."""
    kinds = [f[:-2] for f in q.files if f.endswith(".J")]
    P = bent(q, i, kinds, every)
    J = np.concatenate([q[k + ".J"][::every][np.arange(len(q[k + ".J"][::every])), q[k + ".W"][::every].argmax(1)] for k in kinds])
    up = P[:, 1] > 0
    names = [str(n) for n in q["names"]]
    tops = sorted(((round(float(P[J == j][:, 1].max()), 2), names[j]) for j in np.unique(J[up])), reverse=True)
    return round(float(up.mean()), 3), tops
