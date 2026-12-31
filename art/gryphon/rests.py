# SPDX-License-Identifier: MIT
"""How it stands: the breast fills and the wings rise on it, the croup hangs on one hind leg and then on the other, the wings are set right once in a while, the tail has a mood of its own. The head is an
eagle's: it keeps still in the air whatever the body does under it, and is somewhere else at once.

Seat and feet stay where the kit's clips have them, and so do the lengths and the breaths that are heard. `idle` begins and ends as it always did: all that happens at home, in the yard and in the nest does too."""
import math

import numpy as np

from kit import standing
from kit.act import Act
from kit.clip import act_clip, flick
from kit.follow import Style
from kit.gait import FPS, TAU
from kit.space import about, bump, smooth, Rx

D = dict
FILL = D(bib=((0, .010, .016), -1.5), hackle_L=((.004, .004, .004), 0), hackle_R=((-.004, .004, .004), 0), belly=((0, -.012, 0), 0))      # where a full breath moves the breast, the throat, the belly: metres, degrees


def places(rows, quick=.13):
    """Where the head is: (second, yaw, pitch up, tilt) -> t: the three. It is there within `quick` seconds and stays, but for a last small settling."""
    def f(t):
        out, was = np.zeros(3), np.zeros(3)
        for at, *to in rows:
            to = np.array(to, float)
            out = out + (to - was) * (smooth(t, at, at + quick) * 1.06 - .06 * smooth(t, at + quick, at + quick + .22))
            was = to
        return out
    return f


def leans(rows):
    """On which hind leg it stands: (second, seconds it takes, -1 right .. 1 left)."""
    def f(t):
        x = was = 0.0
        for at, long, to in rows:
            x += (to - was) * smooth(t, at, at + long)
            was = to
        return x
    return f


def fills(rig, clip, breath):
    """The breath in what no bone moves: breast, throat and belly."""
    for i, f in enumerate(clip.frames):
        b = breath(i / FPS)
        for j, (d, deg) in FILL.items():
            f[j] = f[j] @ about(rig.p[j], Rx(deg * b), np.array(d) * b)
    return clip


class Rest:
    """extra(t, trunk) for an act, and the wings to it. deep: how much more than the kit's breath the breast does; seconds a breath takes; looks: `places`; lean: `leans`; flicks: (ear, second, how far); tips: (second,
    how far) the end of the tail; sways: (from, until, how far to the left) of the whole tail; settles: seconds at which the wings are set right; carried: how the wings are held all the time."""

    def __init__(self, rig, T, plain, breath, deep, looks=(), lean=(), flicks=(), tips=(), sways=(), settles=(), carried=None, still=.25, rise=1.7):
        self.rig, self.T, self.plain, self.breath, self.deep = rig, T, plain, breath, deep
        self.looks, self.lean, self.flicks, self.tips, self.sways, self.settles = places(looks), leans(lean), flicks, tips, sways, settles
        self.carried, self.still, self.rise, self.first = carried or {}, still, rise, None

    def full(self, t, late=0.0):
        return math.sin(TAU * (t - late) / self.breath)

    def __call__(self, t, b):
        now = self.rig.Trunk()
        self.plain(t, now)
        if self.first is None:
            self.first = self.rig.Trunk()
            self.plain(0.0, self.first)
        stood = {f: getattr(self.first, f) + (getattr(now, f) - getattr(self.first, f)) * self.still for f in ("neck_yaw", "head_yaw", "head_roll", "neck_roll")}      # the kit's slow looking about: hardly any
        for f in b.FIELDS:
            setattr(b, f, getattr(b, f) + stood.get(f, getattr(now, f)))
        s, (yaw, up, tilt), x = self.full(t), self.looks(t), self.lean(t)
        after = self.lean(t - .22)
        b.chest += self.deep * s + .9 * abs(after)
        b.neck += -.55 * self.deep * s - 1.6 * abs(after)
        b.head += -.45 * self.deep * s + .7 * abs(after) + .75 * up
        b.neck += .35 * up
        b.neck_yaw += .42 * yaw
        b.head_yaw += .58 * yaw
        b.head_roll += tilt
        # the croup goes over the leg that carries, that hip stands up, the other one hangs; the breast goes a little the other way
        b.loin_yaw += 6.6 * x
        b.loin_roll += 6.0 * x
        b.loin += 2.2 * abs(x)
        b.chest_yaw += 2.0 * after
        b.chest_roll += -2.2 * after
        b.neck_yaw += -2.0 * after
        b.neck_roll += 2.2 * after
        for ear, at, much in self.flicks:
            q = much * flick(t, at)
            setattr(b, f"ear_{ear}", getattr(b, f"ear_{ear}") + q)
            setattr(b, f"ear_{ear}_yaw", getattr(b, f"ear_{ear}_yaw") + .5 * q)
        for a, e, much in self.sways:
            m = (a + e) / 2
            b.tail_yaw += much * bump(t, a, m, m, e)
        b.tail_yaw += -9 * x
        for at, much in self.tips:
            b.tail_curl += much * bump(t, at, at + .16, at + .20, at + .55) - .35 * much * bump(t, at + .3, at + .55, at + .6, at + 1.0)

    def feet(self):
        """The hind leg that carries nothing: its heel comes up, the paw stays."""
        out, n = standing.home(self.rig), round(self.T * 20)
        for k, side in (("lh", 1), ("rh", -1)):
            free = [(i / 20, max(-side * self.lean(i / 20), 0.0)) for i in range(n + 1)]
            out[k] |= D(pitch=[(t, 9 * q) for t, q in free], r=[(t, .22 * q) for t, q in free], load=[(t, .5 * max(side * self.lean(t), 0) - .25 * q) for t, q in free])
        return out

    def wings(self, t):
        """(left, right): what comes to the wings."""
        out = []
        for side, late in ((1, 0.0), (-1, .085)):
            up = self.rise * self.full(t, .18)
            up -= self.rise * self.full(0, .18) * (1 - smooth(t, 0, .5) * (1 - smooth(t, self.T - .5, self.T)))        # it begins and ends as it did
            c = D(self.carried)
            c["raise_"] = c.get("raise_", 0) + up
            c["trail"] = c.get("trail", 0) - .35 * up
            for at in self.settles:
                q = t - at - late
                lift, shuffle = bump(q, 0, .30, .42, .95), bump(q, .30, .42, .75, 1.05) * math.sin(TAU * 5.0 * q)
                c["raise_"] += 6.5 * lift + 2.2 * shuffle
                c["fold"] = c.get("fold", 0) - .075 * lift
                c["sweep"] = c.get("sweep", 0) - 2.5 * lift
                c["hand_up"] = c.get("hand_up", 0) + 3.0 * bump(q, .08, .38, .48, 1.0) + 2.5 * bump(q, .34, .46, .8, 1.1) * math.sin(TAU * 5.0 * q - 1.1)
                c["trail"] += 2.6 * bump(q, .34, .46, .8, 1.15) * math.sin(TAU * 5.0 * q - 1.7)
            out.append(c)
        return out


def clip(rig, name, rest, trunk, exhales, grip=None):
    c = act_clip(rig, name, Act(rig, rest.T, trunk, rest.feet(), rest), True, Style(), moments=[D(kind="exhale", at=t, strength=k) for t, k in exhales])
    c.wings = rest.wings
    if grip:
        c.grip = grip
    return fills(rig, c, rest.full)


def kneads(times):
    """The toes of a front foot close on the ground a little, and let go."""
    return lambda t: D(stand=1.0, fist=max(.30 * bump(t, a, a + .22, a + .34, a + .75) for a in times))


def idle(rig, T=8.0):
    rest = Rest(rig, T, standing.alive(rig, T), 4.0, 1.5, looks=((1.80, 11, 0, 0), (2.65, 13, -5, 5), (3.55, -6, 1, 0), (5.02, -15, -2, -6), (5.40, -13, 3, -2), (6.55, 0, 0, 0)),
                lean=((.45, 1.0, 1), (3.15, 1.15, -.9), (5.75, 1.0, 0)), flicks=(("r", 2.95, 20), ("l", 4.35, 24), ("r", 6.05, 16)), tips=((1.35, 34), (4.45, 40), (5.35, 24)), sways=((1.6, 3.8, 11), (3.8, 6.0, -9)), settles=(5.35,))
    return clip(rig, "idle", rest, {}, ((1.2, .25), (5.2, .25)), D(lf=kneads((4.15,)), rf=kneads((2.1,))))


def winded(rig, T=4.0):
    """Beak open, wings off the body: so a bird gets rid of its heat."""
    rest = Rest(rig, T, standing.alive(rig, T, .8, 2.4, 6, .5), .8, 1.5, looks=((1.12, 5, 1, 0), (3.02, 0, 0, 0)), lean=((.5, .9, .35), (2.2, 1.0, 0)), flicks=(("l", 2.4, 18),), tips=((1.7, 20),), carried=D(fold=-.05, raise_=4.0, sweep=-1.5), rise=1.6)
    trunk = standing.keys(rig, D(neck=[(0, -10), (T, -10)], head=[(0, 6), (T, 6)], tail=[(0, -4), (T, -4)], jaw=[(0, 9), (T, 9)]))
    plain = rest.__call__

    def pants(t, b):
        plain(t, b)
        b.jaw += 3.0 * rest.full(t, .1)
    c = act_clip(rig, "idle_winded", Act(rig, T, trunk, rest.feet(), pants), True, Style(), moments=[D(kind="exhale", at=round(.2 + .8 * i, 3), strength=.7) for i in range(5)])
    c.wings = rest.wings
    return fills(rig, c, rest.full)


def alert(rig, T=6.0):
    """As the kit has it, but with an eagle's head, and the wings a little up on the shoulders."""
    rest = Rest(rig, T, standing.alive(rig, T, 2.0, 1.1, 11, 1.2), 2.0, .8, looks=((1.02, 16, 0, 0), (2.10, 19, 2, 6), (2.95, -9, 0, 0), (4.62, -17, 1, -5), (5.45, 0, 0, 0)), lean=((2.7, .8, -.30), (4.7, .8, 0)),
                flicks=(("l", 1.6, -12), ("r", 3.3, -12)), tips=((.7, 34), (2.4, 28), (4.1, 38)), settles=(), carried=D(fold=-.02, raise_=1.6), rise=1.1)
    up = D(neck=[(0, 9), (2.5, 11), (T, 9)], head=[(0, -5), (T, -5)], tail=[(0, 6), (3, 9), (T, 6)], y=[(0, .010), (T, .010)])
    return clip(rig, "alert", rest, standing.keys(rig, up), ((1.0, .5), (4.6, .4)))


CLIPS = D(idle=idle, idle_winded=winded, alert=alert)
