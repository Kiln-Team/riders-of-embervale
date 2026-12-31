# SPDX-License-Identifier: MIT
"""The salamander's twenty toes, laid over every finished clip. The kit knows a foot as one piece; a toe does this:

  on the ground   it lies flat, however the foot rolls over it, and spreads as the weight comes on; its round pad presses flat
  leaving         the pad comes off first, tip up, then the toe: it peels
  in the air      it hangs, curled down and closed with the others
  landing         it opens before the ground is there, tip up, and is laid down from its root to its pad, one toe after the other
  on a wall       all of that wider: the toes open like a fan and close a little as the pads take hold, and to let go they roll up from the tip

When a foot stands is what the clip says of it (info, "down"); where nothing is said, the toes stay with their foot. The throat pumps besides, as an amphibian's does, a little quicker than it breathes."""
import math

import numpy as np

from kit.gait import FPS, TAU
from kit.space import Rx, about, bump, smooth

PEELS, LAYS, LETS = .100, .060, .13                            # seconds
CLEAR, PAD = .008, .10                                         # metres a pad stays off the ground on its way; how far its tip is from its joint
HANGS, OPENS, PEEL, SPREADS, CLOSES = (-6, -8), (6, 6), (8, 24), 6.0, -9.0          # degrees: toe and pad in the air; before the landing; each toe outward from the next one
ROCK = dict(PEELS=.140, OPENS=(9, 13), PEEL=(13, 40), SPREADS=11.0, SNAPS=4.0)         # the same on a wall; SNAPS: so much further they are open for a moment as they hit it
TAPS = 13.0, 15.0                                              # a standing foot that lifts its toes: degrees, toe and pad


def turns(axes, degrees):
    """[toe, 3, 3]: right-handed turns about unit axes."""
    a = np.radians(degrees)
    c, s = np.cos(a), np.sin(a)
    x, y, z = axes.T
    k = 1 - c
    return np.stack([np.stack([c + x * x * k, x * y * k - z * s, x * z * k + y * s], 1), np.stack([y * x * k + z * s, c + y * y * k, y * z * k - x * s], 1), np.stack([z * x * k - y * s, z * y * k + x * s, c + z * z * k], 1)], 1)


class Foot:
    def __init__(self, rig, leg):
        self.joint = leg.parts[-1][0]
        kind, side = self.joint[0], self.joint[-1]
        self.toes, self.pads = ([f"{kind}_{w}{i}_{side}" for i in range(1, 6)] for w in ("toe", "pad"))
        self.root, self.mid = (np.array([rig.p[n] for n in names]) for names in (self.toes, self.pads))
        d = (self.mid - self.root) * [1, 0, 1]
        self.d = d / np.linalg.norm(d, axis=1)[:, None]
        self.across = np.cross(self.d, [0, 1.0, 0])                 # + about it: tips up
        self.long = np.linalg.norm(self.mid - self.root, axis=1)
        self.rest = np.degrees(np.arcsin((self.mid[:, 1] - self.root[:, 1]) / self.long))
        self.fan = np.array([2, 1, 0, -1, -2.0]) * leg.side

    def lay(self, out, w, toe, pad, spread, floor, air, guard=1.0, round_edge=False):
        """w: how far each toe lies on the ground, 0 to 1; toe, pad: degrees it is bent up besides; floor: the plane it stands on, (its normal, how far off the origin). air: the foot has left it: the toes come out
        of how they lay, and no pad dips into the ground, as far as guard, 0 to 1, says."""
        M = out[self.joint]
        R = M[:3, :3]
        r = self.root @ R.T + M[:3, 3]
        n, off = floor
        now = np.degrees(np.arcsin(np.clip(self.d @ R.T @ n, -1, 1)))                                  # how far the foot points its toes up
        high = r @ n - off
        if not air:
            self.lay_ = np.degrees(np.arcsin(np.clip((self.mid[:, 1] - high) / self.long, -.75, .6))) - self.rest
        level = np.clip(self.lay_ - now, -60, 60) * w
        pad = pad + np.clip(-now * w - level, -60, 60)                                                 # and the pad lies level, whatever the toe does
        if air:
            here = guard * smooth(high.min(), -.01, .05) * (smooth(R[:, 1] @ n, .8, .97) if round_edge else 1)                                                       # past the edge of a wall its plane says nothing any more
            least = np.degrees(np.arcsin(np.clip((self.mid[:, 1] + CLEAR - high) / self.long, -1, .8))) - self.rest
            more = here * (above(now + level + toe, least) - (now + level + toe))
            level, pad = level + more, pad - more
            tip = high + self.long * np.sin(np.radians(now + level + toe + self.rest)) - self.mid[:, 1] - CLEAR
            least = -np.degrees(np.arcsin(np.clip(tip / PAD, 0, 1)))
            pad = pad + here * (above(now + level + toe + pad, least) - (now + level + toe + pad))
        T = turns(np.tile([0, 1.0, 0], (5, 1)), self.fan * spread) @ turns(self.across, level + toe)
        P = turns(self.across, pad)
        for i in range(5):
            A = np.eye(4)
            A[:3, :3] = R @ T[i]
            A[:3, 3] = r[i] - A[:3, :3] @ self.root[i]
            out[self.toes[i]] = A
            B = np.eye(4)
            B[:3, :3] = A[:3, :3] @ P[i]
            B[:3, 3] = A[:3, :3] @ self.mid[i] + A[:3, 3] - B[:3, :3] @ self.mid[i]
            out[self.pads[i]] = B


def above(x, least, soft=6.0):
    """x, but not under `least`, without a corner."""
    return least + soft * np.logaddexp(0, (x - least) / soft)


def spans(down, loop):
    """For every picture: seconds since the foot landed or left, and until it leaves or lands (long, where nothing comes)."""
    n = len(down) - (1 if loop else 0)
    since, until = np.full(len(down), 9.0), np.full(len(down), 9.0)
    for times, way in ((since, 1), (until, -1)):
        k = 9.0
        order = range(n) if way > 0 else range(n - 1, -1, -1)
        for i in [*order, *order] if loop else order:
            before = i - way
            if (loop or 0 <= before < n) and down[before % n] != down[i]:
                k = .5 / FPS
            times[i] = k
            k += 1 / FPS
        if loop:
            times[-1] = times[0]
    return since, until


GROUND = np.array([0, 1.0, 0]), 0.0


def lie(rig, clip, flat=None, taps={}, rock=False):
    """rock: it holds on to a wall. Bends the toes of every picture. flat(picture, leg) -> the plane that foot stands on, where it isn't the ground. taps: {leg: [(from, until, how much)]}: standing, it lifts its toes one after the other, and
    presses them on again."""
    if not clip.info or not clip.info[0]:
        return clip
    late = np.arange(5) * .007
    of = dict(PEELS=PEELS, OPENS=OPENS, PEEL=PEEL, SPREADS=SPREADS, SNAPS=0.0) | (ROCK if rock else {})
    peels, opened, peel_, spreads, snaps = (of[k] for k in ("PEELS", "OPENS", "PEEL", "SPREADS", "SNAPS"))
    for key, leg in rig.legs.items():
        foot = Foot(rig, leg)
        foot.lay_ = -foot.rest
        down = [bool(q.get(key, {}).get("down")) for q in clip.info]
        since, until = spans(down, clip.loop)
        n = len(clip.frames) - (1 if clip.loop else 0)
        planes = [flat(i, key) if flat else GROUND for i in range(n)]
        turns_ = [i for i in range(1, n) if planes[i][0] @ planes[i - 1][0] < .99]                     # there the foot goes from one plane over to another
        first = next((i for i in range(n) if clip.loop and down[i] and not down[i - 1]), 0)            # a round begins where the foot lands: a foot in the air comes out of how it lay
        for i in ((first + q) % n for q in range(n)) if clip.loop else range(n):
            f, a, b = clip.frames[i], since[i], until[i]
            order = late if leg.fore else late[::-1]
            if down[i]:
                laid = np.array([smooth(a - t, 0, LAYS) for t in order])
                peel = smooth(peels - b, 0, peels)
                toe = (1 - laid) * opened[0] + peel_[0] * smooth(peel, .2, 1)
                pad = (1 - laid) * opened[1] + peel_[1] * peel
                w, spread = laid, ((spreads + snaps * bump(a, -.05, .03, .06, .20)) if rock else spreads * bump(a, 0, .10, .10 + 9, 99)) * (1 - peel) + CLOSES * .3 * peel
                for t0, t1, much in taps.get(key, ()):
                    t = i / FPS - .055 * np.arange(5)
                    up = much * np.array([bump(x, t0, t0 + .10, t0 + .20, t1 - .22) for x in t])
                    toe, pad = toe + TAPS[0] * up, pad + TAPS[1] * up
            else:
                T = min(a + b, 1.2)                                    # how long this swing is
                off = 1 - smooth(a, 0, min(.18, .62 * T))
                hang = smooth(a, 0, min(.24, .65 * T)) * (1 - smooth(-b, -min(.17, .50 * T), -min(.03, .1 * T)))
                opens = smooth(-b, -min(.17, .50 * T), -.01)
                toe = np.full(5, peel_[0] * off + HANGS[0] * hang + opened[0] * opens)
                pad = np.full(5, peel_[1] * off + HANGS[1] * hang + opened[1] * opens)
                w, spread = np.full(5, 1 - smooth(a, 0, min(LETS, .4 * T))), CLOSES * hang + (spreads + snaps * .7 if rock else SPREADS) * opens + CLOSES * .3 * off
            foot.lay(f, w, toe, pad, spread, planes[i], not down[i], smooth(min((abs(i + .5 - q) for q in turns_), default=99), .5, 9), bool(turns_))
        if clip.loop:
            for j in foot.toes + foot.pads:
                clip.frames[-1][j] = clip.frames[0][j]
    return clip


def soft_knees(rig, clip, long=6):
    """A leg folded short turns its knee from ahead to behind within a few pictures: here it takes `long` more on each side for it. The knee only goes round the line from the leg's root to its foot, so both stay."""
    n = len(clip.frames) - (1 if clip.loop else 0)
    w = np.hanning(2 * long + 3)[1:-1]
    w /= w.sum()
    for leg in rig.legs.values():
        top, low, foot = (q[0] for q in leg.parts[:3])
        order = [i % n if clip.loop else min(max(i, 0), n - 1) for i in range(-long, n + long)]
        S, K, F = (np.array([clip.frames[i][j][:3, :3] @ rig.p[j] + clip.frames[i][j][:3, 3] for i in order]) for j in (top, low, foot))
        axis = (F - S) / np.linalg.norm(F - S, axis=1)[:, None]
        out = np.empty_like(axis)
        o = np.array([leg.side, 0, 0.0])
        for i, a in enumerate(axis):                                                                  # a direction square to that line, carried along from picture to picture
            o = o - a * (o @ a)
            o /= np.linalg.norm(o)
            out[i] = o
        k, on = K - S, np.cross(axis, out)
        turn = np.unwrap(np.arctan2((k * on).sum(1), (k * out).sum(1)))
        much = np.linalg.norm(k - axis * (k * axis).sum(1)[:, None], axis=1) + .02                     # where it is hardly bent its way counts little
        by = np.convolve(turn * much, w, "valid") / np.convolve(much, w, "valid") - turn[long:-long]
        axis, S = axis[long:-long], S[long:-long]
        for i in range(n):
            T = np.eye(4)
            T[:3, :3] = turns(axis[i:i + 1], [np.degrees(by[i])])[0]
            T[:3, 3] = S[i] - T[:3, :3] @ S[i]
            for j in (top, low):
                clip.frames[i][j] = T @ clip.frames[i][j]
        if clip.loop:
            for j in (top, low):
                clip.frames[-1][j] = clip.frames[0][j]
    return clip


def pump(rig, clip, much=3.4, often=1.9):
    """The floor of the mouth goes down and up, now quicker, now hardly."""
    if clip.seconds < .3 or "throat" not in clip.frames[0]:
        return clip
    n, slow = max(1, round(often * clip.seconds)), max(1, round(clip.seconds / 3.2))
    for i, f in enumerate(clip.frames):
        t = i / FPS / clip.seconds
        x = much * (.5 - .5 * math.cos(TAU * n * t)) * (.72 + .28 * math.cos(TAU * slow * t))
        f["throat"] = f["throat"] @ about(rig.p["throat"], Rx(x))
    return clip
