# SPDX-License-Identifier: MIT
"""A gait as numbers: when each foot lands and leaves, how fast the ground goes by, how high the feet come. The feet are planted by construction: in stance a foot moves back at exactly the
ground speed (step.py), and the leg is solved to it. The bounce of the body comes from the push of the legs: each end of it rides on the legs that carry it.

Which gaits an animal has stands in its description, "gaits" and "paces": lands, duty, what the feet of each row do ("step" for all gaits, then the gait's own, then one leg's), and `body`, the
waves of the trunk: {field: [how much, or [how much, when, times a stride], or {"keys": [[when, how much], ...]}, a smooth way through these once a stride, ...]}. "follows": a tail that snakes over the
ground after the hips (waving.py, Follows)."""
import functools
import math

import numpy as np

from . import body as B
from .space import D, Spline
from .step import Foot

FPS = 60
TAU = 2 * math.pi
G = 9.81


def wave(ph, at, times=1):
    """1 at the phase `at`, -1 half a period away."""
    return math.cos(TAU * times * (ph - at))


@functools.cache
def _way(keys):
    return Spline(*zip(*keys), period=1.0)


def keyed(term, ph):
    """What a term with "keys" is at `ph`."""
    return _way(tuple(map(tuple, term["keys"])))(ph)


def add_waves(b, ph, table, big=1.0):
    """The waves of a table added to the body's settings `b` at `ph` of the stride. big: how large the waves are; what stands still stays as it is."""
    for field, terms in table.items():
        x = 0.0
        for t in terms:
            x += t[0] * big * wave(ph, *t[1:]) if isinstance(t, list) else big * keyed(t, ph) if isinstance(t, dict) else t
        setattr(b, field, getattr(b, field) + x)


class Gait:
    def __init__(self, rig, T, v, feet, bounce=1.0, shape=0.0, body=None, drop=0.03, vx=0.0, turn=0.0, like=None, tilt=0.0):
        """T seconds a stride, v ground speed forward (negative: backing), vx to the left, turn degrees a second to the left. shape > 0: the double push of a walk. drop: how much lower than standing the
        body travels. body(ph, trunk) adds the gait's own motion to a Trunk whose y and pitch are the bounce. like: another speed of the same gait whose bounce this one takes over, so that
        a rider fits both and the two blend. tilt: how far the whole animal leans to the left, degrees: what stands under it leans with it."""
        self.rig, self.T, self.v, self.feet, self.body, self.vx, self.turn, self.tilt = rig, T, v, feet, body, vx, turn, tilt
        self.across = math.tan(.75 * tilt * D)
        self.follows = getattr(like, "follows", None)           # a chain that goes where its root was (waving.py, Follows)
        n = 480
        ph = np.arange(n) / n
        push = {}
        for row in rig.rows:
            a = np.zeros(n)
            for k, f in feet.items():
                if rig.legs[k].row != row:
                    continue
                u = ((ph - f.on) % 1.0) / f.duty
                a += np.where(u < 1, f.strength * (np.sin(np.pi * np.clip(u, 0, 1)) + shape * np.sin(3 * np.pi * np.clip(u, 0, 1))), 0.0)
            a = a / a.mean() * G - G
            A = np.fft.rfft(a)
            om = 2 * np.pi * np.fft.rfftfreq(n, 1 / n) / T
            om[0] = 1
            Y = -A / om ** 2
            Y[0] = 0
            push[row] = np.fft.irfft(Y, n) * bounce
        self.push, self.n = like.push if like else push, n
        self.stride = None                                                                            # which stride of a clip it is in, for feet that stray; None: every stride is the same
        self.drop, self.wind = drop, abs(like.v if like else v)      # the hair of two speeds that blend flies alike
        self.steps = {k: rig.legs[k].step(self, f) for k, f in feet.items()}
        for s in self.steps.values():
            s.centre()
            s.prepare()

    def _wave(self, w, ph):
        x = (ph % 1.0) * self.n
        i = int(x) % self.n
        return w[i] + (w[(i + 1) % self.n] - w[i]) * (x - int(x))

    def trunk(self, ph):
        """The body's settings: the straight line through what each row of legs carries, and the gait's own waves."""
        rows, z = [self._wave(w, ph) for w in self.push.values()], list(self.rig.rows.values())
        if len(rows) == 2:
            (yf, yh), (zf, zh) = rows, z
        else:
            zf, zh = max(z), min(z)
            yf, yh = np.polyval(np.polyfit(z, rows, 1), (zf, zh))
        b = self.rig.Trunk(y=yh + (yf - yh) * (self.rig.pivot[2] - zh) / (zf - zh) - self.drop, pitch=math.atan2(yf - yh, zf - zh) / D)
        if self.body:
            self.body(ph, b)
        return b

    def ground(self, k, u):
        """Where the leg `k` has its toe, u of the stance."""
        return self.steps[k].ground(u)

    def pose(self, ph, b=None):
        """Every joint's rigid move at `ph` of the stride, with per-leg facts for the checks."""
        b = b or self.trunk(ph)
        out, fr = B.pose_trunk(self.rig, b)
        info = {}
        for k, leg in self.rig.legs.items():
            s = self.steps[k]
            S, n = B.swing_blade(self.rig, out, fr, leg, s.blade(ph), s.hike(ph))
            pts, basis, C, foot, inf = s.at(ph, S, n)
            leg.place(out, pts, basis, C, foot)
            if "load" in inf:
                leg.spread(out, inf["load"])
            info[k] = dict(inf, **leg.names(inf["ang"]))
        B.settle(self.rig, out, b.breath)
        return out, fr, info


# ------------------------------------------------------------------------------------------------------------------- out of the description
def foot(rig, k, on, duty, *more):
    """The foot of the leg `k`: what all of its row have in common ("step"), and each of `more` on top."""
    o = dict(rig.animal["step"][rig.legs[k].row])
    for m in more:
        o.update(m)
    for a in ("dx", "swing_dx"):
        if a in o:
            o[a] = [x * rig.legs[k].outward for x in o[a]] if isinstance(o[a], list) else o[a] * rig.legs[k].outward
    return Foot(on, duty, **{a: tuple(x) if isinstance(x, list) else x for a, x in o.items()})


STRAYS = 4                                                                                            # strides after which feet that stray begin again: a clip has as many (clips.py)


def strays(k, much):
    """The gait's "strays", [aside, ahead, higher] in metres: how far off its place the foot `k` comes down, stride after stride, and how much higher it was carried on the way. The same in all that is made out of the
    gait, so that they still blend."""
    r = np.random.default_rng(sum(map(ord, k)) * 7).uniform(-1, 1, (STRAYS, 3))
    r = (r - r.mean(0)) / np.abs(r - r.mean(0)).max(0)
    return [(x * much[0], abs(y) * much[2], z * much[1]) for x, y, z in r]


def feet_of(rig, layers, duty):
    """The feet of a gait whose tables are laid over each other. "whole": every foot lands and leaves on a key of the clip, so that it doesn't slip on its way from one key to the next."""
    g = layers[0]
    n = g["frames"] if g.get("whole") else None
    snap = (lambda x: round(x * n) / n) if n else (lambda x: x)
    out = {k: foot(rig, k, snap(on), snap(duty), *(q for g in layers for q in (g.get(rig.legs[k].row, {}), g.get(k, {})))) for k, on in g["lands"].items()}
    for k, f in out.items():
        f.strays = strays(k, g["strays"]) if "strays" in g else ()
    return out


def gait(rig, name, v=None, duty=None, like=None, layer=None):
    """A gait or a pace of the animal. v, duty: another speed of it, whose bounce is that of `like`. layer: a table inside it that lies on top, as the horse's "flat_out"."""
    g = {**rig.animal["gaits"], **rig.animal.get("paces", {})}[name]
    layers = [g, g[layer]] if layer else [g]

    def body(ph, b):
        for q in layers:
            add_waves(b, ph, q["body"])
    out = Gait(rig, g["frames"] / FPS, v or g["speed"], feet_of(rig, layers, duty or g["duty"]), bounce=g["bounce"], shape=g.get("shape", 0.0), body=body, drop=g["drop"], like=like)
    out.follows = g.get("follows")
    return out


def starts(rig, name):
    """Where in its stride the clip of a gait begins ("starts"), on a key of the clip: so that few feet slide as it takes over from another (ride.py, begins)."""
    q = rig.animal["gaits"][name]
    return round(q.get("starts", 0.0) * q["frames"]) / q["frames"]


def speeds(rig, name):
    """A gait and its other speeds ("also"), which take over its bounce: {clip: gait}"""
    q = rig.animal["gaits"][name]
    g = gait(rig, name)
    return {q["clip"]: g} | {f"{q['clip']}_{way}": gait(rig, name, x["speed"], x["duty"], g, x.get("layer")) for way, x in q.get("also", {}).items()}


def one_sided(b, ph, table, side, k=1.0):
    """The waves of a table written for the left; an entry [much, more] without a time grows with `k`, how sharp it is."""
    for field, terms in table.items():
        x = 0.0
        for t in terms:
            x += side * (t[0] + t[1] * k) if isinstance(t, list) and len(t) == 2 else side * t[0] * wave(ph, *t[1:]) if isinstance(t, list) else side * t
        setattr(b, field, getattr(b, field) + x)


def strafe(rig, side, ahead=0.0):
    """Sideways: the legs reach out and cross, the body bent a little against the way it goes. side 1 goes to its left; ahead: 1 forward and as much to the side, -1 back and to the side."""
    g = rig.animal["paces"]["strafe"]
    n = math.hypot(1.0, ahead)
    vx, vz = g["speed"] * side / n, g["speed"] * ahead / n

    def body(ph, b):
        add_waves(b, ph, g["body"])
        one_sided(b, ph, g["side"], side)
        if ahead < 0:
            add_waves(b, ph, g["back"])
    feet = feet_of(rig, [g], g["duty"])
    q = g["reach"]
    for k, f in feet.items():
        leg = rig.legs[k]
        if leg.shoulder:
            f.blade = (q["blade"] * ahead, -q["blade"] * ahead)
        f.back, f.over = q["back"] * ahead, q["over"] * ahead
        f.lead += q["crosses"] if (leg.side < 0) == (side > 0) else q["stands"]         # the leg that crosses goes in front of the one that stands
        f.dx = -side * q["aside"]
        f.even = bool(q.get("even"))
    return Gait(rig, g["frames"] / FPS, vz, feet, bounce=g["bounce"], shape=g.get("shape", 0.0), body=body, drop=g["drop"], vx=vx)


def turn(rig, side, share=1.0):
    """Turning on the spot, a step at a time: the forehand goes round the croup, the forelegs cross, the neck leads. share: of the sharpest turn; slower, the steps are smaller and lower."""
    g = rig.animal["paces"]["turn"]
    full = rig.animal["turns"]["rate"][0][1]
    rate = full * share
    k = min(1, rate / full)

    def body(ph, b):
        one_sided(b, ph, g["side"], side, k)
        add_waves(b, ph, g["body"])
    feet = feet_of(rig, [g], g["duty"])
    q = g["reach"]
    front = max(rig.rows.values())
    for name, f in feet.items():
        leg = rig.legs[name]
        fore = rig.rows[leg.row] == front
        f.lead += (q["crosses"] if (leg.side < 0) == ((side > 0) == fore) else q["stands"]) * k + (0 if fore else q["behind"])
        f.H = tuple(h - (h - low) * .45 * (1 - k) for h, low in zip(f.H, q["low"]))
    return Gait(rig, g["frames"] / FPS, 0.0, feet, bounce=g["bounce"], shape=g.get("shape", 0.0), body=body, drop=g["drop"], turn=rate * side)
