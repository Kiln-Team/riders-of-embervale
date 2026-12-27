# SPDX-License-Identifier: MIT
"""One beat of the wings. Phase 0: wings level on their way up; .275 top; .5 level on the way down; .725 bottom. Down takes 45 % of the beat, up 55 %.
Every flap of every state is this one stroke, stronger or weaker, so clips blended with each other never beat against each other."""
import numpy as np

TOP, BOTTOM = .275, .725


class Wave:
    """A smooth curve through (phase, value) that repeats exactly, speed and acceleration too: a monotone cubic, then only its first few overtones."""

    def __init__(self, knots, tones=6):
        k = sorted(knots.items()); x = np.array([a for a, _ in k]); y = np.array([b for _, b in k], float); n = len(x)
        X = np.concatenate([x - 1, x, x + 1]); Y = np.tile(y, 3); h = np.diff(X); d = np.diff(Y) / h; m = np.zeros(len(X))
        for i in range(1, len(X) - 1):
            if d[i - 1] * d[i] > 0:
                a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; m[i] = (a + b) / (a / d[i - 1] + b / d[i])
        t = np.arange(360) / 360; i = np.searchsorted(X, t, 'right') - 1; s = (t - X[i]) / h[i]; v = (2 * s**3 - 3 * s**2 + 1) * Y[i] + (s**3 - 2 * s**2 + s) * h[i] * m[i] + (3 * s**2 - 2 * s**3) * Y[i + 1] + (s**3 - s**2) * h[i] * m[i + 1]
        self.c = np.fft.rfft(v)[:tones + 1] / 360 * np.r_[1, 2 * np.ones(tones)] * (1 - (np.arange(tones + 1) / (tones + 1.5)) ** 4); self.k = np.arange(tones + 1)

    def __call__(self, p):
        return float((self.c * np.exp(2j * np.pi * self.k * p)).real.sum())


# the wing in a level glide; a weaker stroke stays nearer to it
STILL = dict(fold=0., raise_=4., sweep=0., twist=1., fore_up=0., wrist=0., hand_up=0., hand_twist=0., fan=1.03, slat=0., bend=13., trail=3., thumb=0.)
# The upper arm leads, forearm, hand and tips follow one after the other. Down: nearly straight, leading edge low, tips bent up by the load. Up: half closed at the wrist, primaries open like slats, tips hanging.
KNOTS = dict(
    raise_={0: 13, .14: 34, .275: 46, .37: 40, .5: 13, .62: -11, .725: -21, .80: -17, .90: -4},
    fore_up={0: -17, .12: -13, .24: 1, .34: 8, .46: 5, .60: -6, .73: -14, .86: -18},
    hand_up={0: -23, .13: -21, .26: -6, .38: 9, .50: 6, .63: -4, .77: -11, .89: -19},
    fold={0: .28, .12: .26, .25: .10, .35: 0, .50: 0, .68: 0, .77: .04, .88: .20},
    wrist={0: 24, .12: 22, .26: 6, .36: 0, .55: 0, .72: 0, .81: 6, .91: 18},
    twist={0: 10, .14: 9, .275: 2, .38: -7, .50: -10, .64: -8, .74: -2, .86: 7},
    sweep={0: 5, .14: 4, .275: -1, .40: -2, .50: -5, .64: -9, .735: -10, .86: -2},
    bend={0: -11, .14: -13, .27: -9, .37: 5, .48: 18, .60: 18, .71: 10, .81: -3, .91: -9},
    trail={0: -8, .14: -9, .27: -5, .39: 6, .50: 10, .64: 9, .74: 3, .86: -5},
    slat={0: 24, .13: 22, .26: 8, .36: 0, .55: 0, .72: 0, .80: 6, .90: 19},
    fan={0: .84, .14: .84, .28: 1.0, .40: 1.06, .60: 1.06, .76: .98, .88: .87},
    hand_twist={0: 7, .14: 6, .30: -1, .45: -4, .62: -4, .76: 1, .88: 6},
    thumb={0: 0, .28: 3, .48: 7, .66: 4, .80: 0})
BEAT = {k: Wave(v) for k, v in KNOTS.items()}
# The body hangs in the stroke: pushed up while the wings go down, it is lowest early in the downstroke and highest early in the upstroke.
HEAVE = Wave({.42: -1, .92: 1, .17: .10, .67: -.10}, 3)            # -1 to 1
NOD = Wave({.10: -.7, .36: .2, .60: 1, .85: -.1}, 3)               # nose up while the wings press


# The same stroke as a big bird flies it, a swan or a heron: the shoulder leads, and the wave runs out through elbow and wrist into the feathers, so each part turns round a little later than the one before it, and nothing stops at the top or at the bottom.
# LATE: parts of a beat; TONES: fewer overtones make rounder turns.
LATE, TONES = dict(raise_=0., sweep=.02, twist=.04, fore_up=.045, fold=.045, wrist=.06, hand_up=.085, hand_twist=.08, slat=.075, fan=.07, bend=.10, trail=.11, thumb=.05), 4
FLOW = {k: Wave({(x + LATE[k]) % 1: y for x, y in v.items()}, TONES) for k, v in KNOTS.items()}


def wing(p, power=1., depth=1., beat=None):
    """Wing controls at phase p. power: how much of a full stroke; depth: how far the arm swings, on top of that; beat: FLOW for the long wave."""
    out = {}
    for k, w in (beat or BEAT).items():
        s = STILL[k]; out[k] = s + (w(p) - s) * power * (depth if k in ('raise_', 'fore_up') else 1.)
    out['fold'] = max(out['fold'], 0.); out['slat'] = max(out['slat'], 0.); return out
