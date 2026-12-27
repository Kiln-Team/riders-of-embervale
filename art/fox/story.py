# SPDX-License-Identifier: MIT
"""The joke as a small film, to see whether its timing works: the tail twitches above the leaves; somebody comes nearer, the tail stops dead; a tug; out it comes, shakes, bows; and then the look back.
`pictures` gives what moments.py draws, picture by picture: which clip at which second, where the fox and the doll stand, how the leaves sway, where one looks from."""
import math

import numpy as np

HEARS, TUGS = 3.42, 5.55                                                                         # seconds in the first shot: a twist of the tail is cut off in the middle; the hand pulls
CAMS = {"front": ((.8, 1.95, -6.1), (2.95, 1.32, -.3), 48), "player": ((2.5, 2.25, -8.5), (1.70, 1.20, -.4), 50), "top": ((1.9, 11.5, -.7), (1.9, 0, -.69), 54), "above": ((.6, 11.0, 5.4), (.6, 0, 5.41), 40), "side": ((-3.6, 2.2, -8.2), (1.9, 1.2, -.4), 46)}


def smooth(x, a, b):
    u = min(max((x - a) / (b - a), 0), 1)
    return u * u * (3 - 2 * u)


def walks(t):
    """The doll, like a piece on a board: (metres along z, metres off the ground)."""
    z, y = -7.4, 0.0
    for start, long in ((.55, .62), (1.20, .62), (1.85, .62), (2.50, .62), (3.12, .55), (4.25, .42), (4.80, .42)):
        far = {.62: .92, .55: .74, .42: .32}[long]
        z += far * smooth(t, start, start + long * .8)
        u = (t - start) / (long * .8)
        y += .09 * far * math.sin(math.pi * u) if 0 < u < 1 else 0
    return z, y


def swayed(q, t, blows):
    """The leaves at t. blows: [(when, how hard in metres, where from: x, z), ...]: each pushes them away from there, and they swing back."""
    P, leaf = q[0][1], q[0][4]
    phase = (leaf * 2.399963) % (2 * math.pi)
    h = np.clip(P[:, 1] / 1.5, 0, 1.6) ** 1.6
    out = P + np.stack([np.sin(1.7 * t + phase), .4 * np.sin(2.3 * t + phase * 1.7), np.cos(1.4 * t + phase * 1.3)], 1) * (.012 * h)[:, None]
    for when, hard, x, z in blows:
        u = t - when
        if 0 < u < 2.5:
            d = P[:, [0, 2]] - [x, z]
            r = np.hypot(*d.T)
            much = hard * h * np.exp(-(r / 1.3) ** 2) * np.sin(2 * math.pi * 2.3 * u + .3 * np.sin(phase)) * math.exp(-2.6 * u)
            out = out + np.stack([d[:, 0] / (r + .2) * much, -.35 * abs(much), d[:, 1] / (r + .2) * much], 1)
    return out


def flying(q, t, bursts, seed=4):
    """Loose leaves in the air. bursts: [(when, how many, x, y, z, how fast), ...]"""
    P, leaf = q[0][1], q[0][4]
    rng, out, n = np.random.default_rng(seed), np.tile([0, -5.0, 0], (len(P), 1)), 0
    for when, many, x, y, z, fast in bursts:
        for i in range(n, n + many):
            a, up, far, spin, tilt = rng.uniform(0, 6.28), rng.uniform(.55, 1) * fast, rng.uniform(.15, .55) * fast, rng.uniform(3, 9), rng.uniform(0, 6.28)
            u = t - when
            if u <= 0:
                continue
            slow = (1 - math.exp(-2.6 * u)) / 2.6                                                # the air soon has it, and it sails down
            at = np.array([x + math.sin(a) * far * slow, y + (up + 1.9) * slow * 1.2 - 1.9 * u, z + math.cos(a) * far * slow])
            lies = at[1] < .03
            at[1] = max(at[1], .03)
            b, c = (0, a) if lies else (tilt + spin * u, a + 1.3 * u)
            cb, sb, cc, sc = math.cos(b), math.sin(b), math.cos(c), math.sin(c)
            R = np.array([[cc, 0, sc], [0, 1, 0], [-sc, 0, cc]]) @ np.array([[1, 0, 0], [0, cb, -sb], [0, sb, cb]])
            k = leaf == i
            out[k] = P[k] @ R.T + at
        n += many
    return out


def shot_hidden(t, tame, grown):
    long = TUGS + 4.4
    if t > long:
        return None
    if t < HEARS:
        clip, at = "hide", (t + 1.62) % 4.0                                                       # so that a twist of the tail is under way as it hears the step
    elif t < TUGS:
        clip, at = "hush", (t - HEARS) % 2.0
    else:
        clip, at = "found", t - TUGS
    q = dict(clip=clip, at=at, boot="mouth", thicket=[0, 0, 0], loose=[0, 0, 0])
    if clip == "found":
        q["fox"] = list(tame.WAYS["found"](at))
    up = TUGS + tame.UPS
    z, y = walks(t)
    back = smooth(t, up - .22, up + .12)
    q["doll_pulls" if TUGS - .32 < t < TUGS + .60 else "doll"] = [-.25 * back, z - .75 * back, 44 * smooth(t, up + .1, up + .7), y + .05 * math.sin(math.pi * back)]          # it steps back as the thing goes up
    blows = [(w - 1.62 + 4 * k, .035 * m, 0, -1.3) for k in (0, 1) for w, m, _ in tame.TWITCH if 0 < w - 1.62 + 4 * k < HEARS] + [(TUGS, .10, 0, -1.2), (TUGS + .10, .20, 0, .9), (up - .04, .42, .5, .4)]
    q["bent"] = dict(thicket=lambda: swayed(grown["thicket"], t, blows), loose=lambda: flying(grown["loose"], t, [(TUGS + .12, 5, 0, 1.6, 1.0, 2.8), (up, 12, .7, 1.4, .3, 4.0), (TUGS + tame.SHAKES[0] + .10, 5, tame.OUT[0] - .5, 1.9, tame.OUT[1] - .5, 2.6), (TUGS + tame.SHAKES[0] + .30, 4, tame.OUT[0], 1.7, tame.OUT[1], 2.6)]))
    return q


def shot_back(t, tame, grown):
    if t > 3.6:
        return None
    return dict(clip="look_back", at=(t + .25) % 3.2, fox=[.4, 6.4, 38], boot="mouth", doll=[-1.15, 2.9, 14, 0])


def shot_back_cam(t):
    return (.35, 2.05, -2.2), (.25, 1.25, 6.4), 46


SHOTS = {"hidden": shot_hidden, "back": shot_back}


def pictures(LIST, tame, grown):
    """LIST["shots"]: "SHOT:CAMERA" or "SHOT:CAMERA@SECOND it begins at"."""
    out, fps = [], LIST.get("fps", 30)
    for n, name in enumerate(LIST["shots"]):
        shot, cam, begin = (name.replace("@", ":") + ":0").split(":")[:3]
        i = i0 = round(float(begin) * fps)
        while (q := SHOTS[shot](i / fps, tame, grown)) is not None:
            eye, to, deg = shot_back_cam(i / fps) if shot == "back" and cam == "player" else CAMS[cam]
            out.append(q | dict(name=f"f_{n}{shot}-{cam}_{i - i0:04d}", eye=eye, to=to, deg=deg, size=LIST["size"], samples=LIST["samples"]))
            i += 1
    return out
