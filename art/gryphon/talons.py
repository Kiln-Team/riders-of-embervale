# SPDX-License-Identifier: MIT
"""What the gryphon's eight talons a side do, laid over a finished clip: open wide before the foot touches, close as it takes the weight, stay flat while the foot rolls off over them, hang half shut through the
swing. A clip can say otherwise: clip.grip = {"lf": seconds -> a mix of HOLDS, ...}."""
import json
from pathlib import Path

import numpy as np

import shape
from kit.gait import FPS
from kit.space import D, about, at, smooth

TOES = [(n, deg) for n, deg, *_ in shape.TALONS]
# how each toe is held: degrees its three joints close (+) against how it stands at rest: front toes, hind toe, how far they fan out (+)
HOLDS = {"flat": ((0, 0, 0), (0, 0, 0), 0), "open": ((-7, 2, 2), (-12, 0, 0), 9), "stand": ((-9, 17, 7), (-7, 14, 8), 2), "loose": ((20, 32, 22), (26, 26, 18), -4), "hang": ((3, 20, 13), (14, 16, 10), -3), "fist": ((40, 52, 34), (46, 40, 26), -8)}
CLAWS = {j: np.array(p) for j, p in json.loads(Path(__file__).with_name("under.json").read_text())["claws"].items()}          # the outside of every part of a toe (under.py)
DEEP, MOST, SOFT = (.004, .004, .014), (62.0, 88.0, 72.0), .005        # metres the pads and the claw may go into the ground; degrees each joint bends up at most; how softly it begins
TOUCH, CLOSE, DRAW = .17, .11, .15                                     # seconds: opening before it touches, closing after it, drawing in after it has left


def mixed(parts):
    """{hold: how much} -> (front, hind, fan)"""
    w = sum(parts.values()) or 1.0
    return tuple(sum(np.array(HOLDS[k][i], float) * v for k, v in parts.items()) / w for i in range(3))


def spin(axis, deg):
    x, y, z = axis
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    a = deg * D
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


class Foot:
    """The toes of one front foot, in the frame of its palm at rest."""

    def __init__(self, rig, key):
        self.side = 1 if key[0] == "l" else -1
        s = "L" if key[0] == "l" else "R"
        self.leg, self.palm, self.toes = rig.legs[key], f"f_toe_{s}", []
        for n, deg in TOES:
            J = [f"talon_{n}_{k}_{s}" for k in (1, 2, 3)]
            a = deg * D
            d = np.array([np.sin(a) * self.side, 0, np.cos(a)])
            self.toes.append((n, J, [rig.p[j] for j in J], np.cross([0, 1.0, 0], d), np.sign(deg) * self.side if n in ("in", "out") else 0.0))

    def lay(self, frame, hold, roll=0.0, ground=None, hooks=()):
        """Writes the toes into a picture. roll: how far the foot stands up over them, degrees: they stay on the ground. ground: how high it lies, if there is any: whatever would go into it bends up instead, from the knuckle out to the claw."""
        front, hind, fan = hold
        base = frame[self.palm]
        for n, J, P, axis, out in self.toes:
            deg = hind if n == "back" else front
            M = base @ about(P[0], spin(np.array([0, 1.0, 0]), out * fan))
            turns = [deg[k] - (roll if k == 1 and n != "back" else 0.0) + (.35 * roll if n == "back" and k == 0 else 0.0) for k in range(3)]
            if ground is not None and n not in hooks and at(M, P[0])[1] < ground + .42:
                turns = self.up(M, J, P, axis, turns, ground)
            for j, p, turn in zip(J, P, turns):
                M = M @ about(p, spin(axis, turn))
                frame[j] = M

    def up(self, M, J, P, axis, turns, ground):
        """The turns of one toe with which none of it is deeper than DEEP: each part bends up about its own joint; what the claw can't, the part before it does."""
        turns = list(turns)
        for _ in range(14):
            X, was = M, list(turns)
            for k, (j, p) in enumerate(zip(J, P)):
                Y = X @ about(p, spin(axis, turns[k]))
                Q = CLAWS[j] @ Y[:3, :3].T + Y[:3, 3]
                i = int(Q[:, 1].argmin())
                more = SOFT * float(np.log1p(np.exp(min((ground - DEEP[k] - Q[i, 1]) / SOFT, 60.0))))
                if more > .0004:
                    o = Y[:3, :3] @ p + Y[:3, 3]
                    add = min(np.degrees(more / max(np.hypot(Q[i, 0] - o[0], Q[i, 2] - o[2]), .05)), 40.0)
                    own = min(add, max(turns[k] + MOST[k], 0.0))
                    turns[k] -= own
                    if k and own < add:
                        turns[k - 1] -= .8 * (add - own)
                    Y = X @ about(p, spin(axis, turns[k]))
                X = Y
            if max(abs(a - b) for a, b in zip(was, turns)) < .3:
                break
        return turns


def hind(rig, clip, s, ground, pad=.022):
    """The toes of a hind paw as it leaves over them: what would go into the ground bends up about the pad the paw stands on."""
    leg, J = rig.legs[f"{s.lower()}h"], [f"r_toe_{s}", f"r_toe_out_{s}", f"r_toe_in_{s}"]
    for i, f in enumerate(clip.frames):
        low, M = ground(i / FPS) - pad, f[J[0]]
        o = M[:3, :3] @ leg.T + M[:3, 3]
        if o[1] > low + .25 or M[1, 2] > 0:
            continue
        out = np.cross([0, 1.0, 0], M[:3, 2])
        out /= max(np.linalg.norm(out), 1e-6)
        most = 0.0
        for j in J:
            Q = CLAWS[j] @ f[j][:3, :3].T + f[j][:3, 3]
            more, ahead = SOFT * np.log1p(np.exp(np.clip((low - Q[:, 1]) / SOFT, -40, 40))), (Q - o) @ np.cross(out, [0, 1.0, 0])
            most = max(most, float(np.degrees((more / np.maximum(ahead, .06))[ahead > 0].max(initial=0.0))))
        if most > .2:
            R = about(o, spin(out, -min(most, 40.0)))
            for j in J:
                f[j] = R @ f[j]


def standing(leg, frame):
    """(does it carry, how far it has rolled up over its toes)"""
    M = frame[leg.parts[-1][0]]
    low = min(at(M, leg.T)[1], at(M, leg.H)[1])
    f = M[:3, 2]
    return low < .012, max(float(np.degrees(np.arctan2(-f[1], np.hypot(f[0], f[2])))), 0.0)


def times(down, loop):
    """For every picture: seconds since it last landed, since it last left, until it lands (each at most 9)."""
    n = len(down) - 1 if loop else len(down)
    q = down[:n]
    land, left, to = np.full(n, 9.0), np.full(n, 9.0), np.full(n, 9.0)
    if q.all() or not q.any():
        return land, left, to
    rounds = 2 if loop else 1
    a = b = 9.0 * FPS
    for i in range(n * rounds):
        k = i % n
        was = q[k - 1] if loop or k else q[k]
        a = 0 if q[k] and not was else a + 1
        b = 0 if not q[k] and was else b + 1
        land[k], left[k] = min(a / FPS, 9), min(b / FPS, 9)
    c = 9.0 * FPS
    for i in reversed(range(n * rounds)):
        k = i % n
        c = 0 if q[k] else c + 1
        to[k] = min(c / FPS, 9)
    return land, left, to


def over(rig, clip, ground=lambda t: 0.0):
    """The toes for a whole clip. ground: seconds -> how high the ground lies in the space of the clip; None: it is in the air."""
    grip, n = getattr(clip, "grip", None) or {}, len(clip.frames)
    for key in ("lf", "rf"):
        foot = Foot(rig, key)
        got = [standing(foot.leg, f) for f in clip.frames]
        down = np.array([g[0] for g in got])
        land, left, to = times(down, clip.loop)
        late = 0.0 if key == "lf" else .6
        for i, f in enumerate(clip.frames):
            k = i % len(land)
            t = i / FPS
            if key in grip:
                foot.lay(f, mixed(grip[key](t)), got[i][1] if down[i] else 0.0, ground and ground(t))
                continue
            if down[k]:
                shut = smooth(land[k], 0.0, CLOSE)
                hold = {"open": 1 - shut, "stand": shut}
            else:
                near = 1 - smooth(to[k], .02, TOUCH)
                shut = smooth(left[k], .0, DRAW) * (1 - near)
                slow = .5 + .5 * np.sin(2 * np.pi * i / max(n - 1, 1) + late)
                hold = {"flat": (1 - shut) * (1 - near), "open": near} | ({"hang": shut} if down.any() else {"loose": shut * (.75 + .25 * slow), "fist": shut * (.30 - .15 * slow)})
            foot.lay(f, mixed(hold), got[i][1] if down[k] else 0.0, ground and ground(t))
    if ground:
        for s in "LR":
            hind(rig, clip, s, ground)
    clip.grip = None                                                   # functions: not for sending between processes
    return clip
