# SPDX-License-Identifier: MIT
"""A clip: the pictures of one movement, 60 a second, and what the game wants to know of it: when each foot lands and how hard, what is heard, how fast the ground goes by."""
import math

import numpy as np

from . import follow, waving
from .gait import FPS, STRAYS, TAU
from .space import bump


class Clip:
    def __init__(self, name, frames, loop, info, speed=(0, 0, 0), stride=None, steps=None, moments=None, gait=None):
        self.name, self.frames, self.loop, self.info, self.speed = name, frames, loop, info, speed      # speed: left, forward m/s, left turn degrees/s
        self.stride, self.steps, self.moments, self.gait = stride, steps or [], moments or [], gait
        self.seconds = (len(frames) - 1) / FPS


def drift(T, seed, amp=1.0, k=(1, 2, 3, 5)):
    """Slow wandering that repeats after T seconds."""
    rng = np.random.default_rng(seed)
    a, f = rng.uniform(.5, 1, len(k)) / np.sqrt(np.array(k)), rng.uniform(0, TAU, len(k))
    n = amp / np.abs(a).sum()
    return lambda t: n * sum(a[i] * math.sin(TAU * k[i] * t / T + f[i]) for i in range(len(k)))


def flick(t, at, d=.28):
    """An ear flick, a skin twitch: up fast, down slower."""
    return bump(t, at, at + d * .3, at + d * .4, at + d)


def gait_clip(rig, name, g, strides, style, extra, loop=True, start=0.0, loose=follow.run):
    """`start`: the phase of the stride the clip begins with; loose: what adds all that swings after the body."""
    n = round(g.T * FPS * strides)
    T = n / FPS
    frames, info = [], []
    snakes = waving.Follows(g) if getattr(g, "follows", None) else None
    if snakes:
        style.held = (*style.held, snakes.chain)
    whole = strides % STRAYS == 0
    for i in range(n + 1):
        t = (i % n if loop else i) / FPS
        ph = (start + t / g.T) % 1.0
        g.stride = math.floor(start + t / g.T) if whole else None
        b = g.trunk(ph)
        if snakes:
            snakes.on(b, ph)
        extra(t, ph, b, T)
        out, _, inf = g.pose(ph, b)
        frames.append(out)
        info.append(inf)
    loose(rig, frames, loop, style, FPS, g.wind)
    steps = []
    for k, f in g.feet.items():
        for s in range(strides):
            at = ((f.on - start + s) * g.T) % T
            where = g.ground(k, 0.0)
            if f.strays and whole:
                where = where + np.array(f.strays[s % len(f.strays)]) * [1, 0, 1]
            steps.append(dict(foot=k, at=round(at, 4), strength=f.strength, pos=where))
    steps.sort(key=lambda q: q["at"])
    g.stride = None
    return Clip(name, frames, loop, info, (g.vx, g.v, g.turn), g.T, steps, gait=g)


class Wanted(dict):
    """Builds a clip only if it is asked for."""

    def __init__(self, want):
        super().__init__()
        self.want = want

    def __setitem__(self, name, make):
        if name in self.want:
            super().__setitem__(name, make())


def act_clip(rig, name, a, loop, style, steps=(), moments=(), speed=(0, 0, 0), wind=0.0, loose=follow.run):
    n = round(a.seconds * FPS)
    frames, info = [], []
    for i in range(n + 1):
        out, _, inf = a.pose((i % n if loop else i) / FPS)
        frames.append(out)
        info.append(inf)
    loose(rig, frames, loop, style, FPS, wind)
    legs = rig.legs
    st = []
    for q in steps:
        k, at, s = q[:3]
        h = a.channel(k, min(at + 1 / FPS, a.seconds))
        st.append(dict(foot=k, at=round(at, 4), strength=s, pos=legs[k].T + np.array([h["x"], 0, h["z"]])))
    return Clip(name, frames, loop, info, speed, None, sorted(st, key=lambda q: q["at"]), list(moments))
