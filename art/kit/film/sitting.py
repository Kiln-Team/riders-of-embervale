# SPDX-License-Identifier: MIT
"""A rider for films in clay that sits as one does: the hips go with the saddle, the back bends in the waist and comes after them, the head stays quiet, knees and elbows give, the feet stay in the stirrups and
the hands on the reins. A plain figure of our own out of rounded limbs (figure.py); nothing in it comes from the game, and the game's own rider clips are not made from it (art/make_rider_pose.py).

    parts, bones = sitting.rider(seat, heading, speed, fps, where)

seat: [picture] -> the move of the joint `seat` from its rest, in the world; heading: degrees; speed: metres a second; where: the description's "seat". parts: {name: (points, triangles, bone, colour)},
bones: [picture, bone, 4, 4]."""
import math

import numpy as np

from kit.film import figure
from kit.space import Rx, Ry, Rz, mat, quat, unit

THIGH, SHIN, UPPER, LOWER = .45, .47, .29, .28
HIP, SHOULDER = .105, .195                                        # half as wide as the hips and the shoulders
BACK, CHEST = .20, .27                                            # from the hips to the waist, from there to between the shoulders
CLOTH, SKIN, BOOT, HAIR = (.15, .22, .33), (.42, .27, .19), (.09, .065, .05), (.10, .07, .05)
NAMES = "hips", "waist", "chest", "head", "thigh_l", "shin_l", "foot_l", "upper_l", "lower_l", "hand_l", "thigh_r", "shin_r", "foot_r", "upper_r", "lower_r", "hand_r"


def soft(X, sigma, fps):
    """Smoothed over time, no later than it was."""
    n = max(1, round(3 * sigma * fps))
    w = np.exp(-.5 * (np.arange(-n, n + 1) / (sigma * fps)) ** 2)
    P = np.pad(np.asarray(X, float), [(n, n)] + [(0, 0)] * (np.ndim(X) - 1), mode="edge")
    return sum(k * P[i:i + len(X)] for i, k in enumerate(w / w.sum()))


def late(X, w, z, fps):
    """What has weight and is held by X: it comes after it and goes a little too far."""
    X = np.asarray(X, float)
    out, x, v, sub = np.empty_like(X), X[0].copy(), (X[1] - X[0]) * fps, 8
    dt = 1 / fps / sub
    for i in range(len(X)):
        a, b = X[max(i - 1, 0)], X[i]
        for k in range(sub):
            t = a + (b - a) * (k + 1) / sub
            goes = (b - a) * fps if i else v
            v = (v + dt * (w * w * (t - x) + 2 * z * w * goes)) / (1 + 2 * z * w * dt)
            x = x + dt * v
        out[i] = x
    return out


def frame(d, front):
    """A frame with y along d and z as near to `front` as it gets."""
    y = unit(d)
    x = unit(np.cross(y, front))
    return np.column_stack([x, y, np.cross(x, y)])


def bent(a, b, long, short, pole):
    """Where the knee or the elbow is between a and b, towards `pole`; and b, nearer if the limb is too short."""
    d = b - a
    r = float(np.clip(np.linalg.norm(d), abs(long - short) * 1.05, (long + short) * .995))
    e = unit(d)
    x = (long * long - short * short + r * r) / (2 * r)
    n = unit(pole - e * (pole @ e))
    return a + e * x + n * math.sqrt(max(long * long - x * x, 0)), a + e * r


def parts():
    """Each limb in its own frame: it begins at 0 and goes along y, the front is z."""
    L = figure.limb
    P = dict(hips=[L((0, -.02, 0), (0, BACK - .02, 0), .128, .118, 1.30)], waist=[L((0, -.03, 0), (0, .13, .005), .116, .122, 1.38)],
             chest=[L((0, 0, 0), (0, CHEST - .06, .012), .122, .112, 1.55), L((-SHOULDER + .05, CHEST - .045, 0), (SHOULDER - .05, CHEST - .045, 0), .072, .072)],
             head=[L((0, -.03, 0), (0, .10, .015), .056, .050), L((0, .165, .030), (0, .235, .022), .090, .098)])
    for s in "lr":
        P |= {f"thigh_{s}": [L((0, 0, 0), (0, THIGH, 0), .098, .066)], f"shin_{s}": [L((0, 0, 0), (0, SHIN - .02, 0), .064, .045)], f"foot_{s}": [L((0, -.01, -.055), (0, -.035, .165), .047, .038)],
              f"upper_{s}": [L((0, 0, 0), (0, UPPER, 0), .056, .043)], f"lower_{s}": [L((0, 0, 0), (0, LOWER, 0), .043, .032)], f"hand_{s}": [L((0, 0, 0), (0, .075, .01), .038, .032)]}
    out = {}
    for name, pieces in P.items():
        at = np.cumsum([0] + [len(p) for p, _ in pieces])
        colour = SKIN if name[:4] in ("head", "hand") else BOOT if name[:4] in ("foot", "shin") else CLOTH
        out[name] = np.vstack([p for p, _ in pieces]).astype("f4"), np.vstack([f + n for (_, f), n in zip(pieces, at)]).astype("i4"), NAMES.index(name), colour
    p, f = L((0, .215, .000), (0, .235, -.035), .101, .098)
    out["hair"] = p.astype("f4"), f.astype("i4"), NAMES.index("head"), HAIR
    return out


def rider(seat, heading, speed, fps, where, brace=None):
    """brace: [picture] -> (degrees the chest goes down ahead, degrees it leans to the right): what he does himself while the animal strikes."""
    n = len(seat)
    brace = np.zeros((n, 2)) if brace is None else soft(brace, .03, fps)
    game = lambda p: np.array(p, float) * [-1, 1, 1]
    up = np.array([0, 1.0, 0])
    turn = np.array([Ry(h) for h in np.broadcast_to(heading, n)])
    v = np.broadcast_to(np.asarray(speed, float), n)
    fast = np.clip((v - 4) / 6, 0, 1)
    braced = "grip" in where                         # one hand on a grip in front of him, the other one out for balance: his hips go with the back under him, and the rest comes late
    see = lambda M, p: M[:3, :3] @ p + M[:3, 3]
    sits = game(where["dip"]) + game(where["pelvis"])
    H = np.array([see(M, sits) for M in seat])
    Q = np.array([quat(R.T @ M[:3, :3]) for R, M in zip(turn, seat)])
    Q *= np.where((Q * Q[0]).sum(1) < 0, -1, 1)[:, None]
    # at speed he stands in the stirrups a little and his knees take most of what comes from below
    calm = soft(H, .16, fps)
    if not braced:
        H = H + (calm - H) * (fast * .55)[:, None] * [0.35, 1, 0.35] + np.outer(.045 * fast, up)
    # the hips tip with the saddle; the chest wants to stand upright over them, a little ahead at speed, and comes late
    lean = 12 + 12 * fast if braced else 5 + 17 * fast
    waist, want = [], []
    for i in range(n):
        R = turn[i] @ mat(Q[i])
        down, over = brace[i]
        tip = R @ Rz(.45 * over) @ Rx(4 + .45 * lean[i] + .35 * down)
        waist.append((tip, H[i] + tip @ np.array([0, BACK, 0])))
        want.append(waist[-1][1] + turn[i] @ Rz(over) @ Rx(lean[i] + down) @ np.array([0, CHEST, 0]))
    W = np.array([p for _, p in waist])
    C = W + late(np.array(want) - H, 9.0, .45 if braced else .55, fps) + (late(H, 15.0, .45 if braced else .62, fps) - H) * (.95 if braced else .55) - (W - H)          # held by the hips, late against them
    C = W + (C - W) / np.linalg.norm(C - W, axis=1)[:, None] * CHEST
    look = np.array([turn[i] @ Rz(.5 * o) @ Rx(3 + .62 * d) for i, (d, o) in enumerate(brace)])
    N = np.array([c + unit(c - w) * .015 for c, w in zip(C, W)])
    foot, hand = game(where["foot"]), game(where["hand"])
    B = np.tile(np.eye(4), (n, len(NAMES), 1, 1))

    def put(i, name, R, p):
        k = NAMES.index(name)
        B[i, k, :3, :3], B[i, k, :3, 3] = R, p
    grip = {s: soft(np.array([see(M, hand * [k, 1, 1]) for M in seat]), .05, fps) for s, k in (("l", -1), ("r", 1))} if hand[0] < 0 else {s: soft(np.array([see(M, hand * [k, 1, 1]) for M in seat]), .05, fps) for s, k in (("l", 1), ("r", -1))}
    if braced:
        hold = 1 if where["grip"][0] <= 0 else -1                                                              # his left hand holds on, unless the grip is on his right
        a = game(where["grip"]) * [hold if where["grip"][0] else 1, 1, 1]
        out = np.array([C[i] + turn[i] @ (Rz(-10 * hold) @ np.array([-hold * .50, .06, .20])) for i in range(n)])
        swing = late(out, 8.5, .32, fps)
        grip = {"l" if hold > 0 else "r": np.array([see(M, a) for M in seat]), "r" if hold > 0 else "l": out + np.clip(swing - out, -.16, .16)}
    for i in range(n):
        front = turn[i] @ np.array([0, 0, 1.0])
        side = turn[i] @ np.array([1.0, 0, 0])
        tip, w = waist[i]
        chest = frame(C[i] - w, front)
        put(i, "hips", tip, H[i])
        put(i, "waist", frame(unit(C[i] - w) * .6 + tip[:, 1] * .4, front), w - unit(C[i] - w) * .02)
        put(i, "chest", chest, w + unit(C[i] - w) * .06)
        put(i, "head", look[i], N[i] + chest @ np.array([0, .02, .01]))
        for s, k in (("l", 1), ("r", -1)):
            a = H[i] + tip @ np.array([k * HIP, -.02, .02])
            R = seat[i][:3, :3]
            b = see(seat[i], np.array([abs(foot[0]) * k, foot[1] + .075, foot[2] - .03]))                  # the ankle over the stirrup
            knee, b = bent(a, b, THIGH, SHIN, front * 1.0 + side * k * .55 + up * .25)
            put(i, f"thigh_{s}", frame(knee - a, front + up * .2), a)
            put(i, f"shin_{s}", frame(b - knee, front), knee)
            put(i, f"foot_{s}", R @ Ry(k * 14) @ Rx(-6), b)
            a = w + unit(C[i] - w) * (CHEST + .02) + chest @ np.array([k * SHOULDER, 0, 0])
            elbow, b = bent(a, grip[s][i], UPPER, LOWER, -front * .7 + side * k * .55 - up * .5)
            put(i, f"upper_{s}", frame(elbow - a, front), a)
            put(i, f"lower_{s}", frame(b - elbow, up), elbow)
            put(i, f"hand_{s}", frame(unit(b - elbow) + front * .3, up), b)
    return parts(), B
