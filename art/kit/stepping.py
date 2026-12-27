# SPDX-License-Identifier: MIT
"""Out of a gait to a stand: the body slows down as the rider's pull slows it, and every foot takes the steps that are left. A foot on the ground goes back under the body at exactly the speed the
body has at that moment, so it doesn't slide; the last step of each leg is set down where the leg will stand once the body does. The first picture is the gait's own, at the phase `begins`.

The description, "stop": `pull`, `pull_at_gallop`, `build`: how hard a pull slows it, m/s^2 at the trot and at the gallop, and how fast that builds up (the mod's own numbers); `begins`: the
phase of the gait it starts from; `sits`: what the body does while it brakes, {field: how much at full pull}; `from`: {clip: gait}.
"stand": how it stands: `body`, {field: how much}, and `feet`, how far ahead of its place at rest each foot is, metres: nobody stands square."""
import copy
import types

import numpy as np

from . import body as B
from .gait import FPS
from .space import bump, mix, smooth

LEFT = .12                                             # seconds in which the first picture goes over from the gait's own


class Going:
    """The way of an animal that is pulled up from v0 metres a second: `v(t)` its speed, `x(t)` the metres since the start, `stands`: when it stands."""

    def __init__(self, animal, v0, seconds, dt=.001):
        q, trot, gallop = animal["stop"], *(animal["gaits"].get(k, animal["gaits"]["walk"])["speed"] for k in ("trot", "gallop"))
        pull, most, build = (q[k] for k in ("pull", "pull_at_gallop", "build"))
        v, a, x, hard = v0, 0.0, 0.0, most * min(1, v0 / gallop)
        self.dt, self.V, self.X, self.stands = dt, [], [], None
        for i in range(int(seconds / dt) + 2):
            self.V.append(v)
            self.X.append(x)
            want = max(pull + (most - pull) * min(max((v - trot) / (gallop - trot), 0), 1), hard)
            a = min(a + build * dt, want)
            if v > 0 and v - a * dt <= 0:
                self.stands = i * dt
            v = max(v - a * dt, 0.0)
            x += v * dt

    def at(self, values, t):
        i = min(max(t / self.dt, 0), len(values) - 1.001)
        k = int(i)
        return values[k] + (values[k + 1] - values[k]) * (i - k)

    def v(self, t):
        return self.at(self.V, t)

    def x(self, t):
        return self.at(self.X, t)

    def when(self, t, metres):
        """When the body has gone `metres` on since t; None if it stands before that."""
        want = self.x(t) + metres
        if self.X[-1] <= want:
            return None
        return float(np.searchsorted(self.X, want)) * self.dt


class Contact:
    """A foot on the ground from `on` to `off`, set down `ahead` of its place at rest."""

    def __init__(self, on, off, ahead, f, last=False):
        self.on, self.off, self.ahead, self.f, self.last = on, off, ahead, f, last


def between(leg):
    """The steps of a leg (hoof.py, limb.py) with contacts that differ from one another."""
    kind = type(leg.step(None, None))

    class Between(kind):
        def __init__(self, pull, a, b):
            super().__init__(types.SimpleNamespace(turn=0.0, across=0.0, T=1.0, stride=None, v=0.0, vx=0.0, rig=pull.rig), leg, a.f)
            self.pull, self.a, self.b, self.now = pull, a, b, None

        def side(self, u):
            return self.a if u > .5 else self.b

        def stance(self, u):
            self.f = self.side(u).f
            return super().stance(u)

        def ground(self, u):
            c = self.side(u)
            t = c.on + u * (c.off - c.on) if self.now is None else self.now
            return leg.T + np.array([c.f.dx, 0.0, c.ahead - self.pull.x(t) + self.pull.x(c.on)])

        def yaw(self, u):
            return 0.0

        def times(self):
            return self.a.off - self.a.on, self.b.off - self.b.on, self.b.on - self.a.off

        def hang(self, ph):
            return self.pull.hang(leg, self.a.off if ph > self.a.f.on + self.a.f.duty / 2 else self.b.on)

        def swings(self, t, S, n):
            if self.now is None and not hasattr(self, "swing"):
                self.f = self.a.f
                self.prepare()
            self.f = f = self.a.f
            u = min(max((t - self.a.off) / (self.b.on - self.a.off), 1e-6), 1 - 1e-6)
            return self.at(f.on + f.duty + u * (1 - f.duty), S, n)

        def stands(self, t, S, n):
            c = self.a
            u = min(max((t - c.on) / (c.off - c.on), 0.0), .5 if c.last else 1 - 1e-9)
            self.b, self.now, self.f = c if u <= .5 else self.b, t, c.f
            return self.at(c.f.on + u * c.f.duty, S, n)
    return Between


class Pull:
    """The gait `name` pulled up to a stand."""

    def __init__(self, rig, g, begins=None):
        a = rig.animal
        q, self.home = a["stop"], a["stand"]["feet"]
        self.rig, self.g, self.begins = rig, g, q.get("begins", 0.0) if begins is None else begins
        self.sits, self.stand = q.get("sits", {}), a["stand"]["body"]
        self.go = Going(a, g.v, 4)
        self.S = self.go.stands
        self.hard = min(1.0, g.v / max(x["speed"] for x in a["gaits"].values()))
        table = sorted((x["speed"], x["duty"], x["frames"]) for x in a["gaits"].values())
        v = [r[0] for r in table]
        rate = lambda s: float(np.interp(s, v, [FPS / r[2] for r in table])) if s < g.v else 1 / g.T
        duty = lambda s: float(np.interp(s, v, [r[1] for r in table])) if s < g.v else next(iter(g.feet.values())).duty
        dt = .001
        ph = self.begins + np.concatenate([[0], np.cumsum([rate(self.go.v(i * dt)) * dt for i in range(4000)])])
        when = lambda p: float(np.interp(p, ph, np.arange(len(ph)) * dt)) if p >= self.begins else (p - self.begins) * g.T
        self.phase = lambda t: float(np.interp(t, np.arange(len(ph)) * dt, ph))
        end, walk = self.x(9.9), a["gaits"]["walk"]
        far = q.get("last", .42) * walk["speed"] * walk["duty"] * walk["frames"] / FPS                         # the last step of a leg reaches no further ahead than this
        self.contacts, self.middle = {}, {}
        for k, f in g.feet.items():
            row, i = [], -1
            self.middle[k] = f.lead - g.v * f.duty * g.T / 2                                                  # the middle of the leg's way on the ground, ahead of its place at rest
            while f.on + i + f.duty > self.begins:
                i -= 1
            while True:
                on = when(f.on + i)
                left, home = end - self.x(on), self.home.get(k, 0.0)
                if on >= 0 and left <= far:
                    w = copy.copy(f)
                    w.dx, w.give, w.lead = 0.0, 0.0, home
                    row.append(Contact(on, on + .5, home + left, w, True))
                    break
                d = duty(self.go.v(on)) if on >= 0 else f.duty
                off = when(f.on + i + d)
                w = self.share(on) if on > 0 else 1.0
                ahead = f.lead if on < 0 else (self.x(off) - self.x(on)) / 2 + self.middle[k] * w + home * (1 - w)
                w = copy.copy(f)
                row.append(Contact(on, off, ahead, w))
                i += 1
            self.contacts[k] = row
            B_ = between(rig.legs[k])
            for c in row:
                c.stance = B_(self, c, c)
            for c, d in zip(row, row[1:]):
                c.swing = B_(self, c, d)
        self.seconds = round((max(max(r[-1].on for r in self.contacts.values()) + .30, self.S + .42)) * FPS) / FPS

    def x(self, t):
        return self.go.x(t) if t >= 0 else self.g.v * t

    def share(self, t):
        return (max(self.go.v(t), 0.0) / self.g.v) ** .8

    def trunk(self, t):
        b, w = self.g.trunk(self.phase(t) % 1.0), self.share(t)
        for k in b.FIELDS:
            setattr(b, k, getattr(b, k) * w + self.stand.get(k, 0.0) * (1 - w))
        h = self.hard * smooth(t, 0, .24) * (1 - smooth(t, self.S - .14, self.S + .26))
        for k, x in self.sits.items():
            setattr(b, k, getattr(b, k) + x * h)
        nod = self.hard * bump(t, self.S - .10, self.S + .05, self.S + .07, self.S + .40)                     # the last of its weight comes through as it stands: once, small, and gone
        for k, x in self.sits.items():
            setattr(b, k, getattr(b, k) - .22 * x * nod)
        return b

    def of(self, k, t):
        """-> (the contact the foot is in or has left last, the next one or None while it stands)."""
        row = self.contacts[k]
        i = max([j for j, c in enumerate(row) if c.on <= t] or [0])
        c = row[i]
        return c, row[i + 1] if t > c.off and not c.last else None

    def blade(self, k, t):
        """The shoulder blade goes with the foot: forward where it lands, back where it leaves."""
        f = self.g.feet[k]
        c, d = self.of(k, t)
        long = max(self.g.v * f.duty * self.g.T / 2, .2)
        place = lambda c, t: (c.ahead - self.x(t) + self.x(c.on) - self.middle[k]) / long
        z = place(c, t) if d is None else place(c, c.off) + (place(d, d.on) - place(c, c.off)) * smooth(t, c.off, d.on)
        z = min(max(z, -1.0), 1.0)
        return ((f.blade[0] + f.blade[1]) / 2 + (f.blade[0] - f.blade[1]) / 2 * z) * min(1.0, abs(z) + self.share(t))

    def hike(self, k, t):
        f = self.g.feet[k]
        c, d = self.of(k, t)
        w = self.share(t)
        if d is None:
            return ((f.hike + f.droop) * bump((t - c.on) / (c.off - c.on), 0.0, .45, .45, .9) - f.droop) * w
        return f.droop * (bump((t - c.off) / (d.on - c.off), 0.0, .4, .55, 1.0) - 1) * w

    def shoulder(self, k, t):
        """Blade and hike: at first the gait's own."""
        mine = self.blade(k, t), self.hike(k, t)
        if t >= LEFT:
            return mine
        s, ph, w = self.g.steps[k], (self.begins + t / self.g.T) % 1.0, smooth(t, 0, LEFT)
        return tuple(a + (b - a) * w for a, b in zip((s.blade(ph), s.hike(ph)), mine))

    def hang(self, leg, t):
        out, fr = B.pose_trunk(self.rig, self.trunk(t))
        return B.swing_blade(self.rig, out, fr, leg, *self.shoulder(leg.key, t))

    def pose(self, t, b=None):
        rig = self.rig
        b = b or self.trunk(t)
        out, fr = B.pose_trunk(rig, b)
        info, was = {}, self.g.pose((self.begins + t / self.g.T) % 1.0)[0] if t < LEFT else None
        for k, leg in rig.legs.items():
            S, n = B.swing_blade(rig, out, fr, leg, *self.shoulder(k, t))
            c, d = self.of(k, t)
            pts, basis, C, foot, inf = c.stance.stands(t, S, n) if d is None else c.swing.swings(t, S, n)
            leg.place(out, pts, basis, C, foot)
            if "load" in inf:
                leg.spread(out, inf["load"])
            if was and d is not None:                                      # a foot in the air goes on its old way at first
                w = smooth(t, 0, min(LEFT, d.on))
                for part in leg.parts:
                    for j in part:
                        out[j] = mix(was[j], out[j], w, rig.p[j])
            info[k] = dict(inf, **leg.names(inf["ang"]))
        B.settle(rig, out, b.breath)
        return out, fr, info
