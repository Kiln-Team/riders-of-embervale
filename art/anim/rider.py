# SPDX-License-Identifier: MIT
"""The rider. Every pose is solved from the horse's own clip: the seat carries the pelvis, the stirrups carry the feet, the hands stay over the pommel where the reins end.

Game space here: x right, y up, z forward (the glTF model with x mirrored), metres, degrees. `Body` holds the player's rest skeleton (102 joints, read from the game at
build time, never stored here). Positive pitch leans forward, positive yaw turns right, positive roll leans left."""
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

from act import Curve
from kit import turning
from rig import HORSE, Rx, Ry, Rz, mat, mix, quat, slerp, smooth, bump

TAU = 2 * math.pi
S4 = np.diag([-1.0, 1, 1, 1])
def on(animal):
    """Puts the rider on an animal: everything here that is measured on one comes from its description. The horse, until somebody says otherwise."""
    global ANIMAL, SEAT, ATTACH, DIP, PELVIS, TOE, REIN, STIRRUP, CREST
    ANIMAL, SEAT = animal, animal["seat"]
    ATTACH = np.array(SEAT["place"], float)                     # where the rider's own origin sits on the animal (SaddlePresentation)
    DIP = np.array(SEAT["dip"], float)                          # the lowest point of the seat
    PELVIS = DIP + np.array(SEAT["pelvis"], float)              # the pelvis joint of a rider who sits: checked against the player's body and a plate armour
    TOE, REIN = ({s: np.array([s * SEAT[k][0], *SEAT[k][1:]], float) for s in (-1, 1)} for k in ("foot", "hand"))          # the toe joint of a foot on the stirrup's tread; the wrists, over the pommel (the horse's top is y 2.36 at z 0.53). -1 left, 1 right
    STIRRUP = dict(zip((-1, 1), SEAT.get("stirrups", ("seat", "seat"))))      # stirrups without a joint of their own go with the saddle
    CREST = SEAT.get("crest", ())                               # measured on the bare horse at rest


on(HORSE)
LEG = {-1: (2, 3, 4, 5, 101), 1: (6, 7, 8, 9, 100)}
ARM = {-1: (39, 40, 41, 42, 43, 44, 98), 1: (69, 70, 71, 72, 73, 74, 99)}
FINGERS = {-1: ((49, 50, 51), (53, 54, 55), (57, 58, 59), (61, 62, 63)), 1: ((79, 80, 81), (83, 84, 85), (87, 88, 89), (91, 92, 93))}
THUMB = {-1: (46, 47), 1: (76, 77)}
SPINE = (10, 11, 12, 13, 14, 15)
KNEE_TURNS = .07                                             # seconds (sigma) a knee takes to turn over (turned_over)
FOOT_TURNS = 30.0                                            # degrees a calf goes round with a foot that is turned out or in


def unit(v):
    return v / max(np.linalg.norm(v), 1e-9)


def frame(ex, hint):
    """A joint's axes: x down the limb, z as near `hint` as it goes."""
    ex = unit(np.asarray(ex, float))
    ez = unit(hint - ex * np.dot(hint, ex))
    return np.column_stack([ex, np.cross(ez, ex), ez])


def twisted(W, degrees):
    """Joint axes turned about their own length."""
    a = math.radians(degrees)
    y, z = W[:, 1], W[:, 2]
    return np.column_stack([W[:, 0], y * math.cos(a) + z * math.sin(a), z * math.cos(a) - y * math.sin(a)])


def hinged(W, front, w):
    """Joint axes turned about their own length towards `front`, by the share w."""
    return twisted(W, -w * math.degrees(math.atan2(np.dot(front, W[:, 1]), np.dot(front, W[:, 2]))))


def turn(pitch=0.0, yaw=0.0, roll=0.0):
    return Ry(yaw) @ Rx(pitch) @ Rz(roll)


def rmix(A, B, w):
    return mat(slerp(quat(A), quat(B), w))


def untwisted(calf, knee, hint, w):
    """What a calf's z goes by, `hint`, without the snap: where the hint comes close to the calf's own line, or stands against the knee, the calf would spin about itself from one picture to the next. The
    turn away from the knee's own plane stays as it is up to 40 degrees, and beyond that, and with a hint that says little, it goes back to none, evenly. w: how much of this, 0 leaves the hint as it is."""
    ex = unit(calf)
    a = unit(knee - ex * np.dot(knee, ex))
    b = np.cross(ex, a)
    x, y = np.dot(hint, a), np.dot(hint, b)
    g = math.degrees(math.atan2(y, x))
    m = min(math.hypot(x, y) / .45, 1.0)
    e = (g if abs(g) <= 40 else math.copysign(40 * (180 - abs(g)) / 140, g)) * m * m * (3 - 2 * m)
    e = math.radians(g + (e - g) * w)
    return a * math.cos(e) + b * math.sin(e)


class Body:
    def __init__(self, q, t, parents):
        self.n, self.par = len(parents), list(parents)
        self.t = np.asarray(t, float)
        self.L = [mat(np.asarray(x, float) / np.linalg.norm(x)) for x in q]
        self.W, self.P = self.fk(self.L, self.t)

    def reach(self, s):
        """From the shoulder to the wrist of a straight arm."""
        return sum(np.linalg.norm(self.t[j]) for j in ARM[s][2:6])

    def fk(self, L, t):
        W, P = [None] * self.n, [None] * self.n
        for i, p in enumerate(self.par):
            W[i] = L[i] if p < 0 else W[p] @ L[i]
            P[i] = t[i] if p < 0 else P[p] + W[p] @ t[i]
        return W, P


class Pose:
    """One frame, set from the pelvis outwards in the game's own space with the horse at the origin."""

    def __init__(self, body, place=None, yaw=0.0):
        self.b = body
        self.L = [m.copy() for m in body.L]
        self.t = body.t.copy()
        self.W, self.P = [None] * body.n, [None] * body.n
        self.W[0], self.P[0] = Ry(yaw) @ body.W[0], np.asarray(ATTACH if place is None else place, float)

    def set(self, j, W=None, P=None):
        """Joint j turns to W (world), or keeps its rest turn; moves only if P is given."""
        p = self.b.par[j]
        if P is not None:
            self.t[j] = self.W[p].T @ (P - self.P[p])
        if W is not None:
            self.L[j] = self.W[p].T @ W
        self.W[j] = self.W[p] @ self.L[j]
        self.P[j] = self.P[p] + self.W[p] @ self.t[j]

    def trunk(self, pelvis, Dp, Dc, Dh, slump=0.0, arch=0.0):
        W = self.b.W
        self.set(1, Dp @ W[1], pelvis)
        for i, j in enumerate(SPINE):
            w = (.10, .26, .46, .68, .88, 1.0)[i]
            curl = (-.35, -.55, -.35, .15, .30, 0)[i] * slump + (.1, .3, .3, .2, .1, 0)[i] * -arch     # a soft back gives in the middle; chest and pelvis keep their own aim
            self.set(j, rmix(Dp, Dc, w) @ Rx(curl) @ W[j])
        self.set(16, rmix(Dc, Dh, .45) @ W[16])
        self.set(17, Dh @ W[17])

    def shoulder(self, s, Dc, droop=3.0, reach=0.0, up=0.0):
        """reach: degrees the shoulder comes forward."""
        self.set(ARM[s][0], Dc @ Ry(-s * reach) @ Rz(-s * droop + s * up) @ self.b.W[ARM[s][0]])
        self.set(ARM[s][1])

    def arm(self, s, target, pole, ex, ez, palm=0.0):
        """palm: 0 .. 1, how far the palm is turned up. At rest the right hand is turned by about -75 degrees against its forearm, thumb on top, and with the palm up by about -200: the forearm goes along on
        that side. Taken the short way round it stood on the other side from one picture to the next."""
        _, sh, ut, el, ft, ha, helper = ARM[s]
        b = self.b
        l1 = np.linalg.norm(b.t[ut]) + np.linalg.norm(b.t[el])
        l2 = np.linalg.norm(b.t[ft]) + np.linalg.norm(b.t[ha])
        S = self.P[sh]
        d = target - S
        L = np.linalg.norm(d)
        reach = L / (l1 + l2)
        L = min(max(L, abs(l1 - l2) + .08), .985 * (l1 + l2))
        u = unit(d)
        n = self.bend = unit(pole - u * np.dot(pole, u))
        c = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L)
        E = S + u * l1 * c + n * l1 * math.sqrt(max(0.0, 1 - c * c))
        H = S + u * L
        u1, u2 = unit(E - S), unit(H - E)
        self.set(sh, frame(u1, u2))
        self.set(ut)
        self.set(el, frame(u2, -u1))
        hand = frame(ex, ez)
        q = quat(self.W[el].T @ hand)
        q = q if q[3] >= 0 else -q
        tw = 2 * math.atan2(q[0], q[3])
        if palm > 0 and s > 0 and tw > math.radians(60):
            tw -= 2 * math.pi
        most = math.radians(80 + 100 * palm)
        tw = max(min(tw, most), -most)
        self.L[ft] = Rx(math.degrees(tw) * .5)
        self.set(ft)
        self.set(ha, hand)
        self.set(helper, P=self.P[el])
        return reach, np.linalg.norm(target - self.P[ha]), math.degrees(tw)

    def fingers(self, s, curl, thumb=1.0):
        """curl: 0 flat .. 1 a fist."""
        for k, chain in enumerate(FINGERS[s]):
            for j, a in zip(chain, (52 + 3 * k, 70 + 2 * k, 46 + 2 * k)):
                self.L[j] = Ry(a * curl)
        for j, a in zip(THUMB[s], (26, 22)):
            self.L[j] = Rz(s * a * thumb)

    def leg(self, s, toe, pole, yaw=17.0, heel=9.0, roll=0.0, D=np.eye(3), out=None, hinge=0.0, shin=0.0, steady=None, front=None):
        """The ball of the foot stays on the tread; the knee takes up the rest; the heel comes up before the leg would be too short.
        hinge: 1 = thigh and calf turn about their own length only as a knee lets them, wherever the leg points. 0 = both look ahead, which fails where one of them points ahead or back itself.
        shin: how much the calf is kept from spinning about itself (untwisted). steady: True = its turn is held back where the knee points away from `out`, a number = that many degrees. front: where the thigh's front looks."""
        hip, kn, an, to, helper = LEG[s]
        b = self.b
        self.set(hip)
        H = self.P[hip]
        l1, l2 = np.linalg.norm(b.t[kn]), np.linalg.norm(b.t[an])

        def ankle(h):
            F = D @ turn(-h, s * yaw, roll)
            Wa = F @ b.W[an]
            return F, Wa, toe - Wa @ b.t[to]
        lim = .985 * (l1 + l2)
        h = heel
        if np.linalg.norm(ankle(h)[2] - H) > lim:
            lo, hi = -38.0, heel
            for _ in range(22):
                m = (lo + hi) / 2
                lo, hi = (lo, m) if np.linalg.norm(ankle(m)[2] - H) > lim else (m, hi)
            h = lo
        F, Wa, A = ankle(h)
        d = A - H
        L = np.linalg.norm(d)
        reach = L / (l1 + l2)
        L = min(L, lim)
        u = unit(d)
        n = unit(pole - u * np.dot(pole, u))
        c = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L)
        K = H + u * l1 * c + n * l1 * math.sqrt(max(0.0, 1 - c * c))
        A = H + u * L
        self.knee, self.line = n, u
        out = np.array([s * .42, 0, .9]) if out is None else out
        z = n * .45 + out * .55
        self.thigh, self.front = K - H, n * .75 + out * .25 if front is None else front
        if steady is not None:                                                       # where the knee points away from `out` the two all but cancel, and the shin spun round its own length: it follows `out` up to 70 degrees and lets go again beyond
            down = unit(A - K)
            a, w = unit(n - down * np.dot(n, down)), unit(z - down * np.dot(z, down))
            d = math.degrees(math.atan2(np.dot(np.cross(a, w), down), np.dot(a, w)))
            self.shin = d if abs(d) <= 70 else math.copysign((180 - abs(d)) * 70 / 110, d)
            z = turned(a, down, self.shin if steady is True else steady)             # a number: that many degrees
        thigh, calf = frame(self.thigh, self.front), frame(A - K, untwisted(A - K, n, z, shin) if shin > 0 else z)
        if hinge > 0:
            thigh, calf = (hinged(W, n * np.dot(W[:, 0], u) - u * np.dot(W[:, 0], n), hinge) for W in (thigh, calf))      # their front lies in the plane the knee bends in
            calf = twisted(calf, -FOOT_TURNS * np.dot(F[:, 2], calf[:, 1]) * hinge)                                      # and the calf goes some way with the foot
        self.set(hip, thigh)
        self.set(kn, calf)
        self.set(an, Wa)
        self.set(to, D @ turn(-h * .8, s * yaw, roll) @ b.W[to])
        self.set(helper, P=K)
        return reach, np.linalg.norm(self.P[to] - toe), h

    def finish(self):
        """Local turns (quaternions) and places of all joints, in the skeleton's own order."""
        return np.array([quat(m) for m in self.L]), self.t


# ------------------------------------------------------------------------------------------------------------------- the horse under the rider
class Seat:
    """What the saddle does over a clip: places (n, 3) and turns, smoothed copies of them, and the stirrups."""

    def __init__(self, frames, loop, fps=60):
        self.n, self.loop, self.fps = len(frames), loop, fps
        g = lambda name: np.array([S4 @ f[name] @ S4 for f in frames])
        self.M, self.joint = g("seat"), g
        self.St = {s: g(STIRRUP[s]) for s in (-1, 1)}
        self.neck = g(nods) if (nods := SEAT.get("nods", "neck_001")) in frames[0] else None        # an animal without a neck doesn't nod
        self.withers = g("spine_006")
        self.crest = lambda: np.stack([np.einsum("nab,b->na", M[:, :3, :3], np.array(p)) + M[:, :3, 3] for M, p in ((g(j), p) for j, p in CREST)], 1)      # (n, 4, 3): the top of the neck, from the withers up
        R = self.M[:, :3, :3]
        self.pitch = np.degrees(np.arctan2(-R[:, 1, 2], R[:, 2, 2]))              # + = the horse's forehand goes down, as a rider leans forward
        self.yaw = np.degrees(np.arctan2(R[:, 0, 2], np.hypot(R[:, 1, 2], R[:, 2, 2])))
        self.roll = np.degrees(np.arctan2(R[:, 1, 0], R[:, 1, 1]))
        self.dip = self.at(DIP)
        self.sit = self.at(PELVIS)
        self.t = np.arange(self.n) / fps
        self.lean = 0.0                                      # degrees the horse leans into the turn: the player's own place leans with it (src/HorseLean.cs), so nothing here does

    def at(self, p, M=None):
        M = self.M if M is None else M
        return np.einsum("nab,b->na", M[:, :3, :3], np.asarray(p, float)) + M[:, :3, 3]

    def soft(self, a, sigma, lag=0.0):
        """`a` smoothed over `sigma` seconds and `lag` seconds late. A loop stays a loop."""
        a = np.asarray(a, float)
        one = a.ndim == 1
        x = a[:, None] if one else a
        k = max(int(math.ceil((3 * sigma + abs(lag)) * self.fps)), 1)
        i = np.arange(-k, k + 1)
        w = np.exp(-.5 * ((i / self.fps - lag) / max(sigma, 1e-3)) ** 2)
        w /= w.sum()
        m = self.n - 1
        out = np.zeros_like(x)
        for j, c in zip(i, w):
            idx = (np.arange(self.n) - j) % m if self.loop else np.clip(np.arange(self.n) - j, 0, m)
            out += c * x[idx]
        return out[:, 0] if one else out

    def follow(self, a, w, z):
        """`a` through a damped spring (rad/s, damping): late, and a little too far. A loop is run round until it repeats."""
        m = self.n - 1
        x, v, h = float(np.mean(a[:m])) if self.loop else float(a[0]), 0.0, 1.0 / (self.fps * 4)
        out = np.zeros(self.n)
        for r in range(max(3, int(math.ceil(4.0 * self.fps / m))) if self.loop else 1):
            for i in range(m if self.loop else self.n):
                out[i] = x
                for _ in range(4):
                    v = (v + h * w * w * (a[i] - x)) / (1 + 2 * z * w * h)
                    x += h * v
        if self.loop:
            out[-1] = out[0]
        return out

    def jolt(self, axis, sigma=.022):
        """How the saddle speeds up along one axis (0 right, 1 up, 2 forward), in g, smoothed; a rider's own muscles never feel more than about two."""
        y = self.soft(self.dip[:, axis], sigma)
        m = self.n - 1
        a = np.zeros(self.n)
        if self.loop:
            q = y[:m]
            a[:m] = np.roll(q, -1) - 2 * q + np.roll(q, 1)
            a[-1] = a[0]
        else:
            a[1:-1] = y[2:] - 2 * y[1:-1] + y[:-2]
        return 2 * np.tanh(a * self.fps ** 2 / 9.81 / 2)

    def push(self, sigma=.03):
        """How hard the saddle pushes up, in g, smoothed."""
        y = self.soft(self.dip[:, 1], sigma)
        m = self.n - 1
        if self.loop:
            z = np.concatenate([y[m - 1:m], y[:m], y[:2]])
            a = z[2:] - 2 * z[1:-1] + z[:-2]
        else:
            a = np.zeros(self.n)
            a[1:-1] = y[2:] - 2 * y[1:-1] + y[:-2]
        return a[:self.n] * self.fps ** 2 / 9.81


class Score:
    """The rider's part for one clip: arrays over the frames; what isn't set follows the saddle."""

    def __init__(self, seat):
        n = seat.n
        self.seat = seat
        z = lambda: np.zeros(n)
        self.pelvis = seat.sit.copy()
        self.pp, self.py, self.pr = z(), z(), z()            # pelvis: pitch, yaw, roll
        self.cp, self.cy, self.cr = z(), z(), z()            # chest
        self.hp, self.hy, self.hr = z(), z(), z()            # head
        self.slump, self.arch, self.shrug = z(), z(), z()
        self.reach = z() + 4.0
        self.hand = {s: seat.at(REIN[s]) for s in (-1, 1)}   # wrists
        self.on = {-1: np.ones(n), 1: np.ones(n)}            # 1 = on the reins, 0 = resting on the thigh
        self.heel = z() + 9.0
        self.toe = {s: seat.at(TOE[s], seat.St[s]) for s in (-1, 1)}
        self.elbow = {-1: np.array([-.62, -.62, -.48]), 1: np.array([.62, -.62, -.48])}
        self.knee = np.array([1.05, .10, .50])               # which way the knee points: wide enough that a plated calf lies on the cloth, not in it
        self.fist = z() + 1.0
        self.bare = {-1: np.array([-.35, .40, 1.0]), 1: np.array([.35, .40, 1.0])}        # which way the knee of a free foot points, from the pelvis
        self.free = {-1: z(), 1: z()}                        # 1 = the foot is out of the stirrup and goes with the body
        self.tip = {-1: z(), 1: z()}                         # its heel, over `heel`
        self.lets_go = None                                  # (n,), 0 .. 1: when a hand that can't reach its place lets go of it and swings out to the side, until it can again (free_hand)
        self.hinge = False                                   # a free leg turns about its own length only as a knee lets it (Pose.leg)
        self.give = 1.0                                      # how much waist, shoulders and neck give when the saddle jolts
        self.place = None                                    # (places, yaws) of the player's own place, where it isn't in the saddle all the time (mount.py)
        self.own = {-1: z(), 1: z()}                         # 1 = the hand turns with the body, not with the horse
        self.supple = 0.0                                    # seconds over which an elbow may turn the other way (moves where a hand leaves the reins)
        self.steady = 0.0                                    # seconds over which a knee may change sides, going round the leg (needs supple); 0: as a plain direction, which can flip
        self.even = None                                     # (n,): seconds over which a thigh's turn about its own length is spread, picture by picture; the knees stay where they are (needs supple)
        self.facing = None                                   # (n, 3, 3): how a free foot and a hand of its own are turned, where the pelvis lies down and has no yaw
        self.footing = {}                                    # {side: ((n,) degrees, (n,))}: where a free foot looks that stands on the ground or steps there, where it isn't where the pelvis looks, and how much (mount.py, round a bend)
        self.palm = None                                     # {side: (n,)}: 1 = that palm is turned up, open to somebody
        self.wrist = None                                    # {side: (n,)}: degrees by which that hand points farther to the right than the body it goes with (feeding.py)
        self.shin = None                                     # n numbers, 0 to 1: how much a calf is kept from spinning about itself (untwisted)
        self.thighs = None                                   # (n, 3, 3): the turn the knees go by, where it is not the pelvis's: legs that stay as they are under somebody who leans (bareback.py)
        self.elbows = None                                   # the same for the elbow of the left arm, where it is not the chest's
        self.clears = None                                   # f(body, score): a last look at the finished part, for somebody who lies so low that their head could sink into the animal's neck (clinger.py)


def between(a, b, w):
    """One part of the rider that goes over into another: a where w (one number for each picture) is 0, b where it is 1."""
    w = np.asarray(w, float)
    for f in ("pp", "py", "pr", "cp", "cy", "cr", "hp", "hy", "hr", "slump", "arch", "shrug", "reach", "heel", "fist"):
        setattr(a, f, getattr(a, f) * (1 - w) + getattr(b, f) * w)
    a.pelvis = a.pelvis * (1 - w)[:, None] + b.pelvis * w[:, None]
    full = lambda v: np.broadcast_to(v, (len(w), 3))
    for s in (-1, 1):
        a.on[s] = a.on[s] * (1 - w) + b.on[s] * w
        for f in ("hand", "toe", "elbow"):
            getattr(a, f)[s] = full(getattr(a, f)[s]) * (1 - w)[:, None] + full(getattr(b, f)[s]) * w[:, None]
    a.knee = full(a.knee) * (1 - w)[:, None] + full(b.knee) * w[:, None]
    return a


def yielding(sc):
    """A living back: a push from below folds the waist, rounds the shoulders and drops the chin; a horse that shoots forward leaves the chest and then the head behind.
    The head is last, and the elbows swing out with it. The hands stay where the reins are."""
    st, g = sc.seat, sc.give
    up, on, side = st.jolt(1), st.jolt(2), st.jolt(0)
    fold, late = st.follow(up, 17, .42), st.follow(up, 11, .38)
    back, whip = st.follow(on, 13, .42), st.follow(on, 9, .36)
    lean = st.follow(side, 12, .45)
    sc.slump += g * 5.5 * fold
    sc.pp += g * 1.6 * fold
    sc.cp += g * (3.6 * fold - 5.0 * back)
    sc.hp += g * (4.2 * late - 5.5 * whip)
    sc.shrug += g * 2.6 * late
    sc.cr += g * 4.0 * lean
    sc.hr += g * 2.5 * st.follow(side, 8, .4)
    for s in (-1, 1):
        sc.elbow[s] = np.asarray(sc.elbow[s]) + np.outer(g * .16 * fold, [s, .25, 0]) + np.outer(g * .10 * back, [0, 0, -1])
    sc.give = 0.0


def turned_over(n, u, over=KNEE_TURNS):
    """Which way a knee points, n, about the line from hip to foot, u, picture by picture. Where the leg points straight away from its knee, n turns right over from one picture to the next: smoothing
    n itself only hides that. So the angle about the line is followed, and that is smoothed: the knee goes round in its own time."""
    r, angle = n[0], np.zeros(len(n))
    refs = [r]
    for i in range(1, len(n)):
        x, c = np.cross(u[i - 1], u[i]), float(u[i - 1] @ u[i])
        r = r * c + np.cross(x, r) + x * float(x @ r) / (1 + c)      # carried along without a turn about the line
        r = unit(r - u[i] * (r @ u[i]))
        refs.append(r)
        angle[i] = math.atan2(np.cross(r, n[i]) @ u[i], r @ n[i])
    x = np.arange(-round(240 * over), round(240 * over) + 1)
    w = np.exp(-.5 * (x / (60 * over)) ** 2)
    angle = np.convolve(np.pad(np.unwrap(angle), len(x) // 2, mode="edge"), w / w.sum(), "valid")
    return np.array([r * math.cos(a) + np.cross(q, r) * math.sin(a) for r, q, a in zip(refs, u, angle)])


FREE_HAND = np.array([.30, -.14, .27])                       # where a hand swings that has let go: from its shoulder, out, up, ahead, in the chest's own turn


LAP = .50                                                    # how far down the thigh a resting hand lies; an animal whose rider's legs hang steeper sets less


def free_hand(short, over=.02):
    """-> 0 .. 1 in every picture: how much a hand has let go that would be further than `over` metres off its place. It lets go a little before and takes hold a little after."""
    b = np.convolve(np.pad(np.array(short) > over, 6, mode="edge"), np.ones(13), "valid") > 0
    w = np.exp(-.5 * (np.arange(-9, 10) / 3.0) ** 2)
    return np.convolve(np.pad(b.astype(float), 9, mode="edge"), w / w.sum(), "valid")


def turned(v, axis, deg):
    """v, across `axis`, turned round it."""
    a = math.radians(deg)
    return v * math.cos(a) + np.cross(axis, v) * math.sin(a)


def round_the_leg(U, N, seconds, ahead=(0, 0, 1)):
    """Which way a knee points, picture by picture (N, across the line U from hip to ankle), softened as an angle round that line. As a plain direction it went through nothing where the knee has to change sides, and came out on the other
    side within a picture or two. Changing sides it goes by the front: over the top was free too, but there the knee went round behind the rider."""
    A = np.empty_like(N)
    a = N[0]
    for i in range(len(U)):
        a = A[i] = unit(a - U[i] * np.dot(a, U[i]))
    B = np.cross(U, A)
    g = np.degrees(np.arctan2((N * B).sum(1), (N * A).sum(1)))
    way = g[0] + np.concatenate([[0], np.cumsum((np.diff(g) + 180) % 360 - 180)])
    # where it whips round (more than 40 degrees in a picture, and all of that stretch above 12), only where it comes from and where it goes to counts: of the two ways round it takes the one by the front
    fast = np.abs(np.diff(way)) > 12
    i = 0
    while i < len(fast):
        j = i
        while j < len(fast) and fast[j:j + 3].any():
            j += 1
        if j > i and np.abs(np.diff(way[i:j + 1])).max() > 40:
            far, m = way[j] - way[i], (i + j) // 2
            side = lambda e: math.cos(math.radians(way[i] + e / 2)) * np.dot(A[m], ahead) + math.sin(math.radians(way[i] + e / 2)) * np.dot(B[m], ahead)  # noqa: B023, E731
            go = max((e for e in (far - 360, far, far + 360) if abs(e) < 330), key=side)
            way[j:] += go - far
            way[i:j + 1] = np.linspace(way[i], way[j], j - i + 1)
        i = max(j, i + 1)
    x = np.arange(-30, 31)
    w = np.exp(-.5 * (x / (60 * seconds)) ** 2)
    way = np.radians(np.convolve(np.pad(way, 30, mode="edge"), w / w.sum(), "valid"))
    return A * np.cos(way)[:, None] + B * np.sin(way)[:, None]


def evenly(T, N, seconds):
    """How a limb (T, down its length) is turned about that length, by the side of it that looks to the front (N), spread over `seconds` (one number for each picture, 0: as it is). With the leg folded tight the thigh points nearly where the
    knee does, and what is left to tell its front by comes from either side: it spun round within a picture, with the knee in its place."""
    A, F = np.empty_like(N), np.array([unit(n - unit(t) * np.dot(n, unit(t))) for t, n in zip(T, N)])
    a = F[0]
    for i in range(len(T)):
        a = A[i] = unit(a - unit(T[i]) * np.dot(a, unit(T[i])))
    B = np.array([np.cross(unit(t), a) for t, a in zip(T, A)])
    g = np.degrees(np.arctan2((F * B).sum(1), (F * A).sum(1)))
    way = np.radians(g[0] + np.concatenate([[0], np.cumsum((np.diff(g) + 180) % 360 - 180)]))
    x = np.arange(-30, 31)
    long, out = np.pad(way, 30, mode="edge"), way.copy()
    for i in np.flatnonzero(np.asarray(seconds) > .002):
        w = np.exp(-.5 * (x / (60 * seconds[i])) ** 2)
        out[i] = np.dot(long[i:i + 61], w) / w.sum()
    return A * np.cos(out)[:, None] + B * np.sin(out)[:, None]


def play(body, sc, report=None, bends=None, thighs=None):
    """-> list of (quaternions, places) per frame. With sc.supple (seconds) a first pass finds which way elbows and knees point and a second one turns them there without a snap."""
    if sc.give:
        yielding(sc)
    if sc.clears:
        look, sc.clears = sc.clears, None
        look(body, sc)
    if sc.supple and bends is None:
        bends = {-1: [], 1: [], -2: [], 2: [], "line": {-1: [], 1: []}}               # elbows, knees, and the lines from hip to ankle
        play(body, sc, first := {}, bends)
        go = {s: free_hand(first["short"][s]) * sc.lets_go for s in (-1, 1)} if sc.lets_go is not None else None
        line = bends.pop("line")
        x = np.arange(-30, 31)
        w = np.exp(-.5 * (x / (60 * sc.supple)) ** 2)
        soft = {s: np.array([np.convolve(np.pad(np.array(b)[:, c], 30, mode="edge"), w / w.sum(), "valid") for c in range(3)]).T for s, b in bends.items() if s in (-1, 1) or not sc.hinge}
        shins = None
        if sc.hinge:                                                                 # knees that turn over in their own time ...
            soft |= {2 * s: turned_over(np.array(bends[2 * s]), np.array(line[s])) for s in (-1, 1)}
        elif sc.steady:                                                              # ... or go round by the front
            soft |= {2 * s: round_the_leg(np.array(line[s]), np.array(bends[2 * s]), sc.steady) for s in (-1, 1)}
        if sc.steady:
            play(body, sc, None, (soft, go, found := {-1: [], 1: []}))               # and how far the shins are turned, with those knees
            v = np.exp(-.5 * (x / (60 * sc.steady)) ** 2)
            shins = {s: np.convolve(np.pad(np.array(b), 30, mode="edge"), v / v.sum(), "valid") for s, b in found.items()}
        soft = (soft, go, shins)
        if sc.even is None:
            return play(body, sc, report, soft)
        said = {-1: [], 1: []}
        play(body, sc, None, soft, said)                                             # and how the thighs are turned, with those knees
        return play(body, sc, report, soft, {s: evenly(*map(np.array, zip(*q)), sc.even) for s, q in said.items()})
    st = sc.seat
    out = []
    worst = dict(leg=0.0, toe=0.0, arm=0.0, hand=0.0, heel=99.0, twist=0.0)
    short = {-1: [], 1: []}                                  # metres each hand is off the place it was meant to be, in every picture
    for i in range(st.n):
        k = 0 if (st.loop and i == st.n - 1) else i
        p = Pose(body) if sc.place is None else Pose(body, sc.place[0][k], sc.place[1][k])
        Dp, Dc, Dh = turn(sc.pp[k], sc.py[k], sc.pr[k]), turn(sc.cp[k], sc.cy[k], sc.cr[k]), turn(sc.hp[k], sc.hy[k], sc.hr[k])
        p.trunk(sc.pelvis[k], Dp, Dc, Dh, sc.slump[k], sc.arch[k])
        Ds = st.M[k][:3, :3]
        Ds = rmix(np.eye(3), Ds, .85)
        for s in (-1, 1):
            f = sc.free[s][k]
            own = turn(0, sc.py[k]) if sc.facing is None else sc.facing[k]
            if s in sc.footing and (g := sc.footing[s][1][k]) > 0:
                own = turn(0, sc.py[k] + (sc.footing[s][0][k] - sc.py[k]) * g)
            Df = rmix(Ds, own, f) if f > 0 else Ds
            pole, out_ = Df @ ((sc.knee[s][k] if isinstance(sc.knee, dict) else sc.knee if sc.knee.ndim == 1 else sc.knee[k]) * [s, 1, 1]), None          # a dict: {side: (n, 3)}, where it changes
            if f > 0:
                bare = sc.bare[s][k] if np.ndim(sc.bare[s]) == 2 else sc.bare[s]
                pole = unit(pole) * (1 - f) + unit((Dp if sc.thighs is None else sc.thighs[k]) @ bare) * f
                out_ = rmix(np.eye(3), Df, f) @ np.array([s * .42, 0, .9])
            if isinstance(bends, tuple):
                pole = bends[0][2 * s][k]
            shins = bends[2] if isinstance(bends, tuple) else None                   # lists: they are to be found; numbers: they are known
            r, e, h = p.leg(s, sc.toe[s][k], pole, heel=sc.heel[k] + sc.tip[s][k], D=Df, out=out_, hinge=f if sc.hinge else 0.0, shin=0.0 if sc.shin is None else sc.shin[k],
                            steady=None if not sc.steady else True if shins is None or isinstance(shins[s], list) else shins[s][k], front=thighs[s][k] if thighs and not isinstance(thighs[s], list) else None)
            if thighs and isinstance(thighs[s], list):
                thighs[s].append((p.thigh, p.front))
            if shins is not None and isinstance(shins[s], list):
                shins[s].append(p.shin)
            if isinstance(bends, dict):
                bends[2 * s].append(p.knee)
                bends["line"][s].append(p.line)
            worst["leg"], worst["toe"], worst["heel"] = max(worst["leg"], r), max(worst["toe"], e), min(worst["heel"], h)
        for s in (-1, 1):
            w = sc.on[s][k]
            Dg = rmix(Ds, turn(0, sc.py[k]) if sc.facing is None else sc.facing[k], sc.own[s][k]) if sc.own[s][k] > 0 else Ds
            if sc.wrist is not None:
                Dg = turn(0, sc.wrist[s][k]) @ Dg
            p.shoulder(s, Dc, droop=3.0, reach=sc.reach[k] * (.35 + .65 * w), up=sc.shrug[k])
            hip, kn = LEG[s][:2]
            H, K = p.P[hip], p.P[kn]
            u = unit(K - H)
            up = unit(np.array([s * .30, 1, 0]) - u * np.dot([s * .30, 1, 0], u))
            rest = H + (K - H) * LAP + up * .118 - u * .05
            T = sc.hand[s][k] * w + rest * (1 - w)
            ex = (Dg @ np.array([-s * .30, -.10, .95])) * w + unit(u + np.array([-s * .55, -.22, .12])) * (1 - w)
            ez = (Dg @ np.array([s * .80, .56, .16])) * w + unit(up + np.array([s * .22, 0, 0])) * (1 - w)
            if sc.palm is not None and sc.palm[s][k] > 0:
                a = math.radians(-s * 122 * sc.palm[s][k])
                n_ = unit(ez - ex * np.dot(ex, ez))
                ez = n_ * math.cos(a) + np.cross(unit(ex), n_) * math.sin(a)
            pole = (Dc if sc.elbows is None or s > 0 else sc.elbows[k]) @ ((sc.elbow[s][k] if np.ndim(sc.elbow[s]) == 2 else sc.elbow[s]) * w + np.array([s * .72, -.30, -.62]) * (1 - w))
            if isinstance(bends, tuple):
                pole = bends[0][s][k]
            S = p.P[ARM[s][1]]                               # a hand that is still out of reach goes as far as the arm lets it, and never snaps the elbow straight
            if isinstance(bends, tuple) and bends[1] is not None:
                T = T * (1 - bends[1][s][k]) + (S + Dc @ (FREE_HAND * [s, 1, 1])) * bends[1][s][k]
            far, full = np.linalg.norm(T - S), body.reach(s)
            want = T
            if far > .88 * full:
                T = S + (T - S) * (.88 + .09 * (1 - math.exp(-(far / full - .88) / .09))) * full / far
            r, e, tw = p.arm(s, T, pole, ex, ez, 0.0 if sc.palm is None else sc.palm[s][k])
            if isinstance(bends, dict):
                bends[s].append(p.bend)
            worst["arm"], worst["hand"], worst["twist"] = max(worst["arm"], r), max(worst["hand"], e, np.linalg.norm(T - want) if w > .98 else 0.), max(worst["twist"], abs(tw))
            short[s].append(float(np.linalg.norm(want - p.P[ARM[s][5]])))
            c = sc.fist[k] * w + .24 * (1 - w)
            if isinstance(bends, tuple) and bends[1] is not None:
                c = c * (1 - bends[1][s][k]) + .22 * bends[1][s][k]
            p.fingers(s, c, thumb=.35 + .65 * w)
        out.append(p.finish())
    if report is not None:
        report.update(worst, short=short)
    return out


# ------------------------------------------------------------------------------------------------------------------- the parts
def wander(T, seed, k=(1, 2, 3)):
    rng = np.random.default_rng(seed)
    a, f = rng.uniform(.5, 1, len(k)) / np.sqrt(np.array(k)), rng.uniform(0, TAU, len(k))
    return lambda t: sum(a[i] * np.sin(TAU * k[i] * t / T + f[i]) for i in range(len(k))) / a.sum()


def alive(sc, T, breaths, deep=1.0, look=1.0, seed=1):
    """Breath and small looks; on top of any seat."""
    t = sc.seat.t
    b = np.sin(TAU * breaths * t / T)
    w = wander(T, seed)
    sc.cp -= 1.3 * deep * b
    sc.hp += .9 * deep * b
    sc.shrug += 1.5 * deep * b
    sc.arch += 1.5 * deep * b
    sc.hy += 9.0 * look * w(t)
    sc.cy += 2.2 * look * w(t - .15)
    sc.hp += 1.6 * look * w(t + T * .37)
    sc.hr += 1.2 * look * w(t + T * .61)


def sit_still(st, stride, T=None):
    """At rest: upright and easy, the left hand holds the reins, the right one lies on the thigh."""
    sc = Score(st)
    T = T or st.t[-1]
    sc.on[1][:] = 0
    sc.pp += -5 + .7 * st.pitch
    sc.pr += .5 * st.roll
    sc.cp += 2.5
    sc.hp += 1.0
    alive(sc, T, 2, 1.0, 1.7, 3)
    w = wander(T, 9, (1, 2))(st.t)
    sc.pelvis[:, 0] += .004 * w
    sc.cr += 1.4 * w
    sc.pr += .9 * w
    sc.hr -= .8 * w
    sc.hand[-1][:, 1] += .004 * np.sin(TAU * 2 * st.t / T)
    sc.hand[-1] += [.045, 0, 0]
    return sc


def sit_walk(st, stride):
    """The hips go with the back, twice a stride, and give to each side; shoulders and head stay quiet."""
    sc = Score(st)
    T = st.t[-1]
    p2 = st.soft(st.dip[:, 2], .02, .05)
    p2 = (p2 - p2.mean()) / max(np.ptp(p2) / 2, 1e-6)
    side = st.soft(st.dip[:, 0], .03)
    side = side - side.mean()
    q = side / max(np.ptp(side) / 2, 1e-6)
    sc.pelvis[:, 2] += .006 * p2
    sc.pp += -4 + .8 * st.pitch + 3.0 * p2
    sc.pr += .85 * st.roll + 1.2 * q
    sc.py += 2.6 * st.soft(q, .02, .10)
    sc.cp += 4.0 - 1.0 * p2
    sc.cr += -1.1 * st.soft(q, .03, .06)
    sc.cy += -1.6 * st.soft(q, .02, .14)
    sc.hp += 1.0 + .6 * st.soft(p2, .03, .12)
    sc.slump += 2.0 * p2
    for s in (-1, 1):                                        # the hands go with the nod of the head
        sc.hand[s] += np.outer(nodding(st), [0, -.004, .020])
    alive(sc, T, 1, .8, 1.0, 5)
    return sc


def sit_swim(st, stride, calm=1.0):
    """In the water to the hips: the thighs close on the saddle and the seat stays in it, the back gives to each stroke, the hands go forward over the crest and stay dry."""
    sc = Score(st)
    T = st.t[-1]
    surge = st.soft(st.dip[:, 2], .03, .08)
    surge = (surge - surge.mean()) / max(np.ptp(surge) / 2, 1e-6)
    sc.pelvis[:, 1] += .010                                  # the water lifts a little
    sc.pp += 3 + .75 * st.pitch + 2.4 * calm * surge
    sc.pr += .6 * st.roll
    sc.cp += 13 + .15 * st.pitch - 2.6 * calm * surge
    sc.cr += -.5 * st.soft(st.roll, .03, .08)
    sc.hp += 3 - .8 * calm * surge
    sc.slump += 2.0 * calm * surge
    sc.shrug += 3.0                                          # nobody lets the shoulders hang in cold water
    sc.reach += 5
    sc.knee = np.array([.86, .16, .62])
    sc.heel += -6
    nod = nodding(st)
    for s in (-1, 1):
        sc.hand[s] = st.soft(st.at(REIN[s] + [s * .010, .075, .095]), .04) + np.outer(nod, [0, -.004, .014])
        sc.elbow[s] = np.array([s * .86, -.34, -.44])
    alive(sc, T, 3, 1.1, .9, 17)
    return sc


def sit_tread(st, stride):
    """On the spot in deep water: upright again, looking about."""
    sc = sit_swim(st, stride, .7)
    sc.pp -= 4
    sc.cp -= 6
    alive(sc, st.t[-1], 0, 0, 1.2, 19)
    return sc


def post_trot(st, stride):
    """A posting trot: up with one diagonal, down with the other. In the air the body goes on in its own arc, the saddle bounces under it."""
    sc = Score(st)
    T = st.t[-1]
    ph = (st.t / stride) % 1.0
    u = .5 - .5 * np.cos(TAU * (ph - .06))                   # 0 = in the saddle, 1 = highest
    up = u ** 1.35
    free = st.soft(st.sit, .16)
    path = st.sit * (1 - up)[:, None] + free * up[:, None]
    sc.pelvis = path + up[:, None] * np.array([0, .066, .070])
    v = np.sin(TAU * (ph - .06))                             # + while rising
    sc.pp += 1 + 13 * up + 3.0 * v
    sc.cp += 10 + 7 * up + 3.0 * v
    sc.hp += 2 + 2.0 * up
    push = st.push()
    sc.slump += 5.0 * (1 - up) * np.maximum(push, 0)
    sc.arch += 3 * up
    sc.heel += -5 * up + 3 * (1 - up)
    sc.pr += .5 * st.roll
    for s in (-1, 1):                                        # hands stay with the horse, not with the seat
        sc.hand[s] = st.soft(sc.hand[s], .03) + [0, .004, 0]
    alive(sc, T, 2, .8, .7, 7)
    return sc


def sit_canter(st, stride, lead=-1):
    """Deep in the saddle: the pelvis rolls with it from back to front, the shoulders swing against it a little later. lead: -1 left, 1 right."""
    sc = Score(st)
    T = st.t[-1]
    y = st.dip[:, 1] - st.dip[:, 1].mean()
    free = st.soft(st.sit, .10)
    light = np.clip(st.soft(-st.push(), .02), 0, 1.0)        # as the horse sinks away from under it the seat goes light
    sc.pelvis = st.sit * .82 + free * .18 + [0, .006, 0] + light[:, None] * [0, .014, .006]
    sc.pp += 0 + .95 * st.pitch
    late = st.soft(st.pitch, .03, .07)
    sc.cp += 7.0 + .45 * late + 1.6 * st.soft(np.clip(st.push(), -1, 1), .03, .05)
    sc.hp += 3.0 + .12 * late
    sc.slump += 4.0 * np.clip(st.soft(st.push(), .02, .03), -1, 1.4)
    sc.pr += .6 * st.roll
    sc.cy += 3.0 * lead                                      # the outside shoulder goes with the leading foreleg
    sc.py += 2.0 * lead
    sc.heel += 2.0 * np.clip(st.push(), -1, 1)
    nod = nodding(st)
    for s in (-1, 1):
        sc.hand[s] = st.soft(sc.hand[s], .03) + np.outer(nod, [0, -.004, .022]) + [0, .004, .012]
    alive(sc, T, 2, .9, .6, 11)
    return sc


def two_point(st, stride):
    """Out of the saddle over the withers: knees and hips take the horse's stride, the head hardly moves."""
    sc = Score(st)
    T = st.t[-1]
    free = st.soft(st.sit, .22)
    sc.pelvis = st.sit * .50 + free * .50 + [0, .010, -.012]
    sc.knee = np.array([1.20, .10, .70])                     # a long leg is nearly straight; only a wide knee keeps the calf out of the barrel
    late = st.follow(st.pitch, 12, .40)
    sc.pp += 28 + .70 * st.pitch
    sc.cp += 41 + .85 * late
    sc.hp += -1 + .30 * st.follow(st.pitch, 9, .4)
    sc.arch += 6
    sc.pr += .5 * st.roll
    sc.cy += 2.2 * st.follow(st.roll, 10, .4)
    sc.reach += 6
    sc.heel += 2.0 + 3.5 * np.clip(st.push(), -1, 1)
    sc.give = 1.5
    nod = nodding(st)
    for s in (-1, 1):                                        # the hands give to the horse's mouth, once a stride
        sc.hand[s] = st.soft(st.at(REIN[s] + [s * .015, .012, .105]), .03) + np.outer(nod, [0, -.006, .026])
        sc.elbow[s] = np.array([s * .80, -.35, -.48])
    alive(sc, T, 3, .8, .35, 13)
    return sc


def nodding(st):
    """-1 .. 1: how far the horse's neck reaches out and down in this stride."""
    if st.neck is None:
        return np.zeros(st.n)
    R = st.neck[:, :3, :3]
    a = st.soft(np.degrees(np.arctan2(-R[:, 1, 2], R[:, 2, 2])), .03, .02)
    a = a - a[:-1].mean()
    return a / max(np.abs(a).max(), 1e-6)


def keyed(t, *keys):
    """Straight through the keys, eased."""
    x, y = [k[0] for k in keys], [k[1] for k in keys]
    out = np.zeros(len(t))
    for i, v in enumerate(t):
        if v <= x[0]:
            out[i] = y[0]
        elif v >= x[-1]:
            out[i] = y[-1]
        else:
            j = int(np.searchsorted(x, v, "right")) - 1
            out[i] = y[j] + (y[j + 1] - y[j]) * smooth((v - x[j]) / (x[j + 1] - x[j]))
    return out


def rest_of(st):
    """The seat at rest, for the ends of a single move, so it joins `saddle` without a jump."""
    sc = Score(st)
    sc.pp += -5 + .7 * st.pitch
    sc.cp += 2.5
    sc.hp += 1.0
    return sc


def ride_rear(st, stride):
    """The horse stands up: the rider goes to its neck, out of the saddle, and folds over the blow."""
    sc = rest_of(st)
    t = st.t
    k = keyed(t, (0, 0), (.10, 0), (.62, 1), (1.22, 1), (1.52, 0), (2.5, 0))
    hit = keyed(t, (0, 0), (1.42, 0), (1.60, 1), (1.72, 1), (2.15, 0), (2.5, 0))
    back = keyed(t, (0, 0), (.12, 0), (.26, 1), (.50, 0), (2.5, 0))
    sc.pp = -5 + 5 * k + st.soft(st.pitch, .03) * .62 + 10 * hit - 3 * back
    sc.cp = 2.5 + 27 * k + st.soft(st.pitch, .04, .04) * .10 + 22 * hit - 6 * back
    sc.hp = 1.0 + 4 * k + 7 * hit + 3 * back
    for w, v in ((k, [0, .040, .085]), (hit, [0, -.004, .012])):
        sc.pelvis += np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(w, v))
    sc.slump += 9 * hit
    sc.reach += 9 * k
    for s in (-1, 1):
        a = st.at(REIN[s] + [s * .020, .050, .085])
        sc.hand[s] = sc.hand[s] * (1 - k)[:, None] + a * k[:, None]
        sc.elbow[s] = np.array([s * .80, -.40, -.45])
    sc.heel += 3 * hit
    sc.hy += 5 * np.sin(TAU * t / 2.5) * k
    return sc


def ride_kick(st, stride):
    """The horse gathers itself and the rider sinks with it; the croup throws the hips up while the rider leans far back on the reins, feet forward; as it lands the
    waist folds, the chin drops, and the rider sits up again."""
    sc = rest_of(st)
    t = st.t
    load = keyed(t, (0, 0), (.02, 0), (.17, 1), (.36, 0), (1.45, 0))
    k = keyed(t, (0, 0), (.18, 0), (.50, 1), (.60, 1), (.90, 0), (1.45, 0))
    hit = keyed(t, (0, 0), (.74, 0), (.99, 1), (1.05, 1), (1.40, 0), (1.45, 0))
    late, head = st.follow(k, 15, .45), st.follow(k, 11, .40)
    fold, chin = st.follow(hit, 17, .50), st.follow(hit, 13, .45)
    end = 1 - smooth_all(t, 1.30, 1.45)                      # both ends join the pose at rest
    sc.pp = -5 + .55 * st.pitch + (5 * load - 9 * k + 9 * hit) * end
    sc.cp = 2.5 + .10 * st.pitch + (9 * load - 27 * late + 25 * fold) * end
    sc.hp = 1.0 + (5 * load - 9 * head + 6 * k + 17 * chin) * end
    sc.pelvis += np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(k, [0, .034, -.034]))
    sc.arch += 9 * late * end
    sc.slump += (6 * load + 13 * fold) * end
    sc.shrug += 5 * fold * end
    sc.heel += 9 * k
    sc.hy += 5 * np.sin(TAU * t / 1.45) * k
    sc.cr += 3.5 * late * end
    sc.give = .8
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(late * end, [s * .020, .060, -.085]) + np.outer(fold * end, [0, -.012, .020])
        sc.elbow[s] = np.array([s * .62, -.62, -.48]) + np.outer(late * end, [s * .30, .28, 0])
    return sc


def ride_jump(st, stride):
    """Up and forward as the horse leaves the ground, still in the air, and back to the start of the clip at the very end."""
    sc = Score(st)
    t = st.t
    k = keyed(t, (0, .35), (.20, 1), (st.t[-1], 1))
    calm = keyed(t, (0, 0), (.55, 0), (1.1, 1), (st.t[-1], 1))
    p = st.soft(st.pitch, .03)
    sc.pp = 4 + 21 * k + .45 * p
    sc.cp = 12 + 27 * k + .10 * p - 6 * calm
    sc.hp = 1 - 3 * k
    sc.arch += 6 * k
    sc.pelvis = sc.pelvis * .75 + st.soft(st.sit, .12) * .25 + np.outer(k, [0, .075, -.010])
    sc.reach += 7 * k
    for s in (-1, 1):
        sc.hand[s] = st.at(REIN[s] + [s * .015, .020, .0]) + np.outer(k, [0, .005, .115])
        sc.elbow[s] = np.array([s * .80, -.35, -.48])
    sc.heel += 2 * k
    return sc


def ride_land(st, stride):
    """The knees take the fall, the chest comes down over the pommel, then the rider sits up again."""
    sc = Score(st)
    t = st.t
    k = keyed(t, (0, 1), (.10, .85), (.30, .25), (.55, 0), (1.5, 0))
    hit = keyed(t, (0, 0), (.05, 0), (.20, 1), (.27, 1), (.62, 0), (1.5, 0))
    sc.pp = -5 + 30 * k + .5 * st.pitch + 8 * hit
    sc.cp = 2.5 + 30.5 * k + .10 * st.pitch + 20 * hit
    sc.hp = 1.0 - 3 * k + 6 * hit
    sc.arch += 6 * k
    sc.slump += 9 * hit
    sc.pelvis += np.outer(k, [0, .075, -.010]) + np.outer(hit, [0, .004, .010])
    sc.reach += 7 * k
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(k, [s * .015, .025, .115])
    sc.heel += 5 * hit
    return sc


def mixed(a, b, w):
    """The part `a` that turns into the part `b`: w 0 .. 1 over the frames."""
    for k, x in vars(a).items():
        y = getattr(b, k)
        if k == "knee":
            continue
        if isinstance(x, dict):
            for s in x:
                p, q = np.asarray(x[s], float), np.asarray(y[s], float)
                v = w if p.ndim == q.ndim == 1 and len(p) == len(w) else w[:, None]
                x[s] = p * (1 - v) + q * v
        elif isinstance(x, np.ndarray):
            v = w if x.ndim == 1 and len(x) == len(w) else w[:, None]
            setattr(a, k, x * (1 - v) + y * v)
    return a


def ride_land_run(st, stride, lead=-1):
    """The same landing at a run: the knees take it, and by the end of the stride the rider sits the canter, which goes on under a pose that is changed late."""
    return mixed(ride_land(st, stride), sit_canter(st, stride, lead), smooth_all(st.t, .26, .62))


def ride_stop(st, stride, stands=.755, deep=1.0):
    """The horse sits down on its haunches: the rider sits deep against it, shoulders back, heels down and forward, the hands closed at the waist; as it stands the chest swings
    forward once and comes to rest. `stands`: when the horse stands; `deep`: how hard it stops."""
    sc = rest_of(st)
    t = st.t
    k = deep * keyed(t, (0, 0), (.16, 1), (stands - .15, .85), (stands + .15, 0), (9, 0))
    swing = deep * keyed(t, (0, 0), (stands - .06, 0), (stands + .13, 1), (stands + .46, 0), (9, 0))
    late = st.follow(k, 12, .5)
    sc.pp = -5 + .45 * st.pitch - 7 * k + 3 * swing
    sc.cp = 2.5 + .08 * st.pitch - 13 * late + 9 * swing
    sc.hp = 1.0 + 7 * late + 5 * st.follow(swing, 11, .5)
    sc.slump += 4 * k + 5 * swing
    sc.heel += 7 * k
    sc.pelvis += np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(k, [0, .004, -.012]))
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(late, [s * .010, .020, -.075])
        sc.elbow[s] = np.array([s * .62, -.62, -.48]) + np.outer(late, [s * .10, .10, -.20])
    sc.give = .8
    return sc


def ride_stop_short(st, stride):
    return ride_stop(st, stride, .731, .7)


def along(t, *keys):
    """A path through (seconds, x, y, z) or (seconds, value) keys that keeps moving through them."""
    c = [Curve([(k[0], k[i]) for k in keys]) for i in range(1, len(keys[0]))]
    out = np.array([[f(v) for f in c] for v in t])
    return out[:, 0] if len(c) == 1 else out


def smooth_all(t, a, b):
    return np.array([smooth(v, a, b) for v in t])


def off(part):
    """The same on the right lead."""
    return lambda st, stride: part(st, stride, 1)


def looking(part, side, deep=1.0):
    """The part in a turn, side 1 to the right: the eyes go first, the inside shoulder back so that the shoulders lie as the horse's do, the weight in the inside stirrup, the outside
    leg a little behind the girth. The rider leans with the horse and no further, and keeps the eyes nearer to level than the back."""
    def turning(st, stride):
        sc = part(st, stride)
        sc.hy += side * 15 * deep
        sc.cy += side * 6.5 * deep
        sc.py += side * 3.0 * deep
        sc.hr += side * .45 * st.lean
        sc.cr += side * .12 * st.lean
        sc.pelvis = sc.pelvis + np.einsum("nab,b->na", st.M[:, :3, :3], [side * .012 * deep, -.002, 0])
        sc.heel += 1.5 * deep
        for s in (-1, 1):
            inner = s == side
            sc.hand[s] = sc.hand[s] + np.array([side * (.030 if inner else .012), .006 if inner else 0, -.022 if inner else .014]) * deep      # the inside rein opens, the outside one gives
        return sc
    return turning


# name: (the horse clips under it, one after the other, with how often; the part; loop)
CLIPS = dict(
    saddle=((("idle", 1),), sit_still, True),
    saddle_walk=((("walk", 1),), sit_walk, True),
    saddle_trot=((("trot", 1),), post_trot, True),
    saddle_canter=((("canter", 1),), sit_canter, True),
    saddle_gallop=((("gallop", 1),), two_point, True),
    saddle_canter_off=((("canter_off", 1),), off(sit_canter), True),
    saddle_gallop_off=((("gallop_off", 1),), two_point, True),
    saddle_walk_left=((("walk_left", 1),), looking(sit_walk, -1, .8), True),
    saddle_walk_right=((("walk_right", 1),), looking(sit_walk, 1, .8), True),
    saddle_trot_left=((("trot_fast_left", 1),), looking(post_trot, -1), True),
    saddle_trot_right=((("trot_fast_right", 1),), looking(post_trot, 1), True),
    saddle_canter_left=((("canter_fast_left", 1),), looking(sit_canter, -1), True),
    saddle_canter_right=((("canter_off_fast_right", 1),), looking(off(sit_canter), 1), True),
    saddle_gallop_left=((("gallop_left", 1),), looking(two_point, -1), True),
    saddle_gallop_right=((("gallop_off_right", 1),), looking(two_point, 1), True),
    saddle_swim=((("swim", 1),), sit_swim, True),
    saddle_swim_left=((("swim_left", 1),), looking(sit_swim, -1, .8), True),
    saddle_swim_right=((("swim_right", 1),), looking(sit_swim, 1, .8), True),
    saddle_tread=((("tread", 1),), sit_tread, True),
    saddle_rear=((("rear", 1),), ride_rear, False),
    saddle_kick=((("kick", 1),), ride_kick, False),
    saddle_jump=((("jump", 1), ("fall", 3)), ride_jump, False),
    saddle_leap=((("leap", 1), ("fall", 3)), ride_jump, False),
    saddle_land=((("land", 1),), ride_land, False),
    saddle_land_run=((("land_run", 1), ("canter", 1)), ride_land_run, False),
    saddle_land_run_off=((("land_run_off", 1), ("canter_off", 1)), off(ride_land_run), False),
    saddle_stop=((("stop", 1),), ride_stop, False),
    saddle_stop_short=((("stop_short", 1),), ride_stop_short, False),
)
import mount                                                 # noqa: E402  it builds on everything above
import ways                                                  # noqa: E402
CLIPS.update(mount.CLIPS)
import bareback                                              # noqa: E402
CLIPS.update(bareback.CLIPS)
import feeding                                               # noqa: E402
CLIPS.update(feeding.CLIPS)
import leaper                                                # noqa: E402  only for animals that leap: others()
import clinger                                               # noqa: E402  only for animals one lies on: others()


def horse_for(name, clips):
    """The horse's frames under a rider clip."""
    parts, _, loop = CLIPS[name]
    frames = []
    for clip, times in parts:
        f = clips[clip].frames
        for _ in range(times):
            frames += f if not frames else f[1:]
    if name in bareback.SECONDS:                             # it goes on after the horse's clip under it, or ends before
        n = round(bareback.SECONDS[name] * 60) + 1
        frames = (frames + [frames[-1]] * n)[:n]
    if name in feeding.CLIPS:
        frames = frames[:round(feeding.T * 60) + 1]
    if name in mount.CLIPS:                                  # under a horse that stands; longer than the move, so a late change of pose does no harm
        frames = frames[:round(mount.seconds(name) * 60) + 1]
    if name in ("saddle_land", "saddle_stop", "saddle_stop_short") or name.startswith("saddle_leap_land"):
        frames = frames + [frames[-1]] * 45                  # stays down until the next pose is asked for
    if name == "saddle_leap_gather" and SEAT.get("jockey"):
        frames = frames + [frames[-1]] * 300                 # and for as long as anybody holds the key
    return frames, loop


SITS = dict(walk=sit_walk, trot=post_trot, canter=sit_canter, gallop=two_point)


def others(clips):
    """{name: (its own clips, part, loop)}: what a rider needs on an animal that isn't the horse. clips: {name: the clip that is played for it, `missing` thought of}. Of several that would come
    out the same only the first one is made. Its "seat" may say in "sits" how a gait is sat that isn't sat as on a horse: {"gallop": "canter"}, or have a whole
    way of its own to be ridden (art/<key>/rider.py)."""
    out, seen = dict(mount.CLIPS) if "mounting" in ANIMAL else {}, {}
    if "cling" in SEAT:
        out = {name: (parts, clinger.mounts(name, part), loop) for name, (parts, part, loop) in out.items()}
    for name, (parts, part, loop) in (CLIPS | leaper.CLIPS | clinger.CLIPS).items():
        if name in mount.CLIPS or name in bareback.CLIPS or name in feeding.CLIPS or not all(c in clips for c, _ in parts):
            continue
        mine = tuple((clips[c], n) for c, n in parts)
        if mine in seen or not loop and mine[0] != parts[0]:         # a rider who folds over a horse that rears has nothing to do on an animal that only looks up
            continue
        gait = next((g for g in SITS if g in name), None)
        if new := SITS.get(SEAT.get("sits", {}).get(gait)):
            part = looking(new, -1 if name.endswith("_left") else 1) if name.endswith(("_left", "_right")) else new
        if "cling" in SEAT:
            part = clinger.PARTS.get(name, part)
        seen[mine] = name
        out[name] = mine, part, loop
    if SEAT.get("brace"):
        import bracer                                        # only for animals one braces on
        out = bracer.braced(clips, out)
    if SEAT.get("jockey"):
        import jockey                                        # only for animals one perches on
        out = jockey.perched(clips, out)
    own = Path(__file__).resolve().parents[1] / ANIMAL.get("key", "horse") / "rider.py"          # an animal that is ridden in its own way: art/<key>/rider.py, clips(this module, clips)
    if own.exists():
        spec = importlib.util.spec_from_file_location(f"{ANIMAL['key']}_rider", own)
        m = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(m)
        out |= m.clips(sys.modules[__name__], clips)
        if hasattr(m, "over"):                              # over(this module, all clips): what this animal changes in every one of them, the hands where there are no reins for one
            out = m.over(sys.modules[__name__], out)
    return out


def make(body, name, clips):
    """-> (frames [(quaternions, places)], report)."""
    frames, loop = horse_for(name, clips)
    lean = 0.0
    way = clips[CLIPS[name][0][0][0]].speed
    if loop and way[2] and way[1]:                           # in a turn the player's own place leans with the horse: the horse as it looks from there
        side, v = (1 if way[2] > 0 else -1), abs(way[1])
        lean = turning.at(ANIMAL["turns"]["lean"], v)
        U = np.eye(4)
        U[:3, :3] = Rz(side * lean)
        U[:3, 3] = U[:3, :3] @ [0, turning.at(ANIMAL["turns"]["sink"], v), 0]
        frames = [{j: U @ M for j, M in f.items()} for f in frames]
    spun = getattr(clips[CLIPS[name][0][0][0]], "spun", None)       # an animal that rolls over: its rider is posed on it as if it didn't, and then goes round with it
    st = Seat(frames if spun is None else [{j: np.linalg.inv(S) @ M for j, M in f.items()} for f, S in zip(frames, spun)], loop)
    st.lean = lean
    st.hips = np.mean([body.W[1] @ body.t[LEG[s][0]] for s in (-1, 1)], 0)      # the middle between the hip joints, from the pelvis joint, in the pelvis's own frame
    rep = {}
    stride = clips[CLIPS[name][0][0][0]].stride
    sc = CLIPS[name][1](st, stride)
    if SEAT.get("jockey"):
        import jockey
        jockey.hold_on(body, sc)                             # the arms are as long as they are: the body goes down to where the hands hold
    out = play(body, sc, rep)
    if spun is not None:
        out = [round_with(body, q, t, S4 @ S @ S4) for (q, t), S in zip(out, spun)]
    if not loop and name not in mount.CLIPS and name not in bareback.ONCE and not getattr(CLIPS[name][1], "stays", False):       # a part that `stays` goes over into another pose and ends there
        out = close(out, .30 if name in ("saddle_jump", "saddle_leap", "saddle_land", "saddle_land_run", "saddle_land_run_off", "saddle_stop", "saddle_stop_short") else .06, 60)
    return out, rep, frames


def round_with(body, q, t, M):
    """A pose with everything that hangs from the root moved by M, a move in the rider's space."""
    q, t, W, P = q.copy(), t.copy(), body.W[0], np.asarray(ATTACH, float)
    for j in range(1, body.n):
        if body.par[j] == 0:
            t[j] = W.T @ (M[:3, :3] @ (P + W @ t[j]) + M[:3, 3] - P)
            q[j] = quat(W.T @ M[:3, :3] @ W @ mat(q[j]))
    return q, t


def close(frames, seconds, fps):
    """A pose always loops in the game, so a single move ends on its own first frame, in case it is held too long."""
    n, k = len(frames) - 1, int(seconds * fps)
    q0, t0 = frames[0]
    out = list(frames)
    for i in range(n - k, n + 1):
        w = smooth((i - (n - k)) / k)
        q, t = frames[i]
        sgn = np.where((q * q0).sum(1) < 0, -1.0, 1.0)[:, None]
        m = q * (1 - w) + q0 * sgn * w
        out[i] = (m / np.linalg.norm(m, axis=1)[:, None], t * (1 - w) + t0 * w)
    return out
