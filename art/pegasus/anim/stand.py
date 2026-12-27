# SPDX-License-Identifier: MIT
"""Up from a stand and down to one. Both are written in the world, with hooves that stay where they stand; then the way of the body (`path`), which the game moves, is taken out again.
So the mod has to move the body along that way: write_clips.py hands it on in models/flight.json. In the air both are the hovering of fly.py, beat for beat, so they join it, and every flap, without a seam.

python3 stand.py [clip ...] builds them into the scratch folder."""
import hashlib
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import fly                                                         # first: it knows where the horse's own scripts are
import act
import clips as horse
import crash
import follow
import ground
import stroke
import water
import wing

R, FPS, D, mix, S = fly.R, fly.FPS, dict, fly.mix, fly.R.smooth
BEAT, LOOP = fly.STATES['hover'][1] / fly.BEATS['hover'], fly.STATES['hover'][1]
LEG = ('fx', 'fy', 'fz', 'r', 'curl', 'tuck', 'blade')
OPEN = lambda **k: D(D(fold=0., raise_=0., sweep=0., twist=0., fore_up=0., hand_up=0., wrist=0., bend=0., trail=0., thumb=0., slat=0., hand_twist=0., fan=1.), **k)
SHUT = OPEN(fold=1.)


def total(f, start, seconds):
    """The integral of f from `start` on, as a table to read from."""
    t = np.arange(-1., seconds + 1, 1 / 960); v = np.array([f(x) for x in t]); y = np.concatenate([[0], np.cumsum((v[1:] + v[:-1]) / 2)]) / 960; y -= np.interp(start, t, y); return lambda x: float(np.interp(x, t, y))


class Move(act.Act):
    """trunk and hoof keys as in the horse's act.py, in the world. air(t): how much of the hovering there is (0 to 1) and its climb; phase(t): beats; rows: the wings' own keys, `own(t)` how much they count; path(t): how high the game has carried the body."""

    def __init__(self, rig, seconds, trunk, hoof, extra, air, phase, rows, own, path, style):
        super().__init__(rig, seconds, trunk, hoof, extra, soft=.03); self.air, self.phase, self.rows, self.own, self.path, self.style = air, phase, rows, own, path, style; self.mean = {}; self.q = {}

    def look(self, t):
        """The hovering at time t, its lean and its own bobbing moved into the trunk."""
        if t in self.q:
            return self.q[t]
        c = self.air(t)[1]; at = lambda p: fly.hover(p * BEAT % LOOP, LOOP, 0., c); k = round(c, 2)
        if k not in self.mean:
            x = [fly.hover(i / FPS, LOOP, 0., k).b for i in range(round(LOOP * FPS))]; self.mean[k] = [np.mean([getattr(b, f) for b in x]) for f in ('y', 'z', 'pitch', 'chest')]
        q = at(self.phase(t)); fly.steady_head(self.rig, q.b, D(q.steady, at=self.mean[k])); b = q.b; p = fly.tilt_of(q) @ np.append(R.PIVOT + [b.x, b.y, b.z], 1); b.y, b.z = p[1] - R.PIVOT[1], p[2] - R.PIVOT[2]; b.pitch += q.tilt['pitch']; self.q[t] = q; return q

    def body(self, t):
        b = super().body(t); w = self.air(t)[0]
        if w > 0:
            c = self.look(t).b
            for f in R.Trunk.FIELDS:
                setattr(b, f, mix(getattr(b, f), getattr(c, f) + (self.path(t) if f == 'y' else 0.), w))
        return b

    def channel(self, k, t):
        h = super().channel(k, t); w = self.air(t)[0]
        if w > 0:
            for f in LEG:
                h[f] = mix(h[f], self.look(t).legs[k].get(f, 0.), w)
        return h

    def wings(self, t):
        w = self.own(t); r = ground.smooth(self.rows, t) if w > 0 else None; q = self.look(t); return [fly.blend(x, r, w) if w > 0 else dict(x) for x in (q.L, q.R)]

    def build(self):
        n = round(self.seconds * FPS); T = [i / FPS for i in range(n + 1)]; frames = []; tilt = []
        for t in T:
            out, fr, _ = self.pose(t); L, Rr = self.wings(t); out.update(wing.pose(L, Rr, body=out['spine_006'])); frames.append(out); tilt.append(self.lean(t))
        w = lambda t: self.air(min(t, T[-1]))[0]; q = lambda t: self.look(T[min(int(round(t * FPS)), n)]); s = self.style; follow.run(self.rig, frames, False, follow.Style(tail=lambda t: mix(s['tail'](t), q(t).tail, w(t)), swish=lambda t: mix(s['swish'](t), q(t).swish, w(t)), wind=lambda t: mix(0., q(t).wind, w(t))), FPS)
        J = self.rig.names; M = np.array([[f[j] for j in J] for f in frames]); up = np.array([self.path(t) for t in T]); M[:, :, 1, 3] -= up[:, None]; tilt = np.array(tilt); M[:, J.index('root')] = tilt; return J, M, tilt, up

    def lean(self, t):
        """What `root` shows: the lean of the hovering as it comes in. The joints stand where they stand, whatever it is; but only so do both sides of a fade turn as one piece."""
        w = self.air(t)[0]; a = w * self.look(t).tilt['pitch']; M = R.about(R.PIVOT, R.euler(a, 0, 0)); M[1, 3] = 0.; return M


def takeoff(rig):
    """It gathers, steps under, throws the forehand up while the wings go up, and leaps off its hind legs into the first great stroke."""
    P = horse._P; LEAVE, UP, OFF = .88, .60, 5.0
    rate = lambda t: mix(1.22, 1 / BEAT, S(t, .84, 1.15)); f = total(rate, UP, 3.); end = next(x for x in np.arange(1., 2.5, 1e-4) if f(x) + stroke.TOP >= 2); end = round(end * FPS) / FPS; g = total(rate, end, 3.); phase = lambda t: 2 + g(t)
    path = total(lambda t: OFF * S(t, .56, 1.12), 0., 3.); air = lambda t: (S(t, .84, 1.34), 1.)

    def ears(t, b):
        b.y += 0; horse.ears(b, t, 9., 42, 16 * R.bump(t, .05, .25, .8, 1.3), 0)
    trunk = D(pitch=[(0, 0), (.20, -3.6), (.40, 12), (.62, 30), (LEAVE, 35), (1.10, 31), (1.4, 28)], hy=[(0, horse.STAND), (.20, -.13), (.42, -.27), (.58, -.33), (LEAVE, -.33), (1.2, -.46), (3, -.46)], hz=[(0, 0), (.20, -.06), (.58, -.02), (LEAVE, .12), (1.3, .16)],
              loin=[(0, 0), (.22, 8), (.54, 14), (LEAVE, -5), (1.15, 3)], chest=[(0, 0), (.20, -3), (.55, 3), (1.2, 1)], neck=[(0, -2), (.20, -12), (.46, 0), (.72, -6), (LEAVE, -9), (1.3, -2)], crest=[(0, 0), (.5, 8), (1.2, 8)], head=[(0, 0), (.18, 5), (.50, -8), (LEAVE, -20), (1.3, -16)])
    for k in ('hy',):
        keys = trunk[k]; low = act.Curve(keys, .03); trunk[k] = [(t, low.raw(t) + path(t)) for t in [x / 60 for x in range(0, 150)]]

    def under(k, a, b, dz, off):
        c = horse.step(k, a, b, dz, high=.08); z = c['z'][-1][1]; p = P[k]; c['load'] = [(0, p), (a, p - 12), (b, p), (.58, p + 17), (.72, p + 12), (off, p - 24)]; c['pitch'] = c['pitch'][:-1] + [(b + .05, 0), (.70, 0), (off, 54), (off + .12, 30)]
        c.update(free=[(off, 0), (off + .11, 1), (9, 1)], fy=[(off, .05), (off + .14, .16), (off + .36, .36), (9, .36)], fz=[(off, -.38), (off + .12, -.56), (off + .38, -.44), (9, -.4)], curl=[(off, 0), (off + .16, 38), (off + .4, 34), (9, 34)]); return c

    def fold(k, a, high, fz):
        return horse.quiet(k, a, a + .13, 9, 10, r=[(a - .1, 0), (a + .14, 1.9), (9, 1.9)], curl=[(a - .02, 0), (a + .17, 56), (9, 56)], fy=[(a, .1), (a + .24, high), (9, high)], fz=[(a, -.05), (a + .22, .10), (a + .5, fz), (9, fz)], blade=[(0, 0), (.18, -4), (a + .3, 9), (9, 10)])
    hoof = horse.stand(lh=under('lh', .04, .23, .30, LEAVE), rh=under('rh', .11, .31, .20, LEAVE - .02), lf=fold('lf', .27, .78, .34), rf=fold('rf', .31, .74, .24))
    rows = {0: SHUT, .12: SHUT, .30: OPEN(fold=.66, raise_=14., sweep=-5., thumb=5., twist=4.), .46: OPEN(fold=.26, raise_=36., sweep=-5., wrist=8., twist=6., fan=.95, thumb=8.), UP: OPEN(raise_=50., fore_up=2., fan=1.04, bend=-4., thumb=8.), 9: OPEN(raise_=50.)}
    return Move(rig, end + .6, trunk, hoof, ears, air, phase, rows, lambda t: 1 - S(t, .36, .64), path, D(tail=lambda t: 34 * S(t, .06, .38), swish=lambda t: 0.)), D(next=end, path=path, start=.56, leave=LEAVE)


def landing(rig):
    """Out of the hovering: it rears against the fall, the hind hooves feel for the ground and take the weight, a last deep stroke lets the forehand down, and the wings go back where they belong."""
    P = horse._P; HIND, FORE, DOWN = .80, 1.20, 1.06; T = 2.6
    rate = lambda t: mix(mix(1 / BEAT, 1.20, S(t, .30, .75)), 1.0, S(t, 1.1, 1.3)); phase = total(rate, 0., 4.); v = lambda t: -mix(mix(1.5, .42, S(t, .15, .95)), 0., S(t, DOWN - .06, DOWN + .02)); path = total(v, 2.5, 4.); air = lambda t: (1 - S(t, .22, .70), -.35)

    def ears(t, b):
        horse.ears(b, t, 9., 47, 10 * R.bump(t, .3, .7, 1.2, 1.7), 0)
    trunk = D(pitch=[(0, 24), (.50, 28), (HIND, 27), (.91, 24), (1.04, 15), (FORE, 1), (FORE + .13, -4.2), (1.66, .8), (2.0, 0)], hy=[(0, .6), (.40, .20), (HIND, -.12), (.98, -.29), (1.13, -.27), (1.36, -.17), (1.62, -.09), (2.0, horse.STAND)], hz=[(0, .14), (HIND, .10), (1.05, -.03), (1.4, .03), (1.9, 0)],
              loin=[(0, 5), (.6, 10), (.98, 14), (FORE, 9), (1.42, 8), (1.9, 0)], chest=[(0, 0), (.9, 2), (FORE, 2), (FORE + .12, -5), (1.7, 0)], neck=[(0, -4), (.6, -6), (.95, 2), (FORE - .02, 6), (FORE + .17, -15), (1.75, -1), (2.1, -2)], crest=[(0, 9), (.9, 10), (1.8, 0)],
              head=[(0, -16), (.7, -24), (FORE - .05, -6), (FORE + .18, 8), (1.75, 0), (2.1, 0)])

    def down(k, at, fy, fz, z, r=0.):
        p = P[k]; h = horse.HOME[k]['z']; c = D(free=[(at - .24, 1), (at, 0), (at + .04, -.4)], fy=[(at - .4, fy), (at, .04)], fz=[(at - .4, fz), (at, fz * .5)], r=[(at - .3, r), (at, .1), (at + .02, 0)], curl=[(at - .3, 24), (at, 0)], pitch=[(at - .1, -10), (at + .05, 0)], z=[(at, h + z)], load=[(0, p - 14), (at, p - 10), (at + .09, p + 20), (at + .24, p + 9), (at + .5, p)])
        if k[1] == 'f':
            c['blade'] = [(at - .3, 12), (at, 8), (at + .22, -2), (at + .6, 0)]
        return c

    def home(c, k, a, b):
        """One more step to where it always stands."""
        s = horse.step(k, a, b, 0., high=.06); z = c['z'][-1][1]; p = P[k]; c['z'] = c['z'] + [(a, z), (b, horse.HOME[k]['z'])]; c['y'] = s['y']; c['pitch'] = c['pitch'] + s['pitch'][0:]; c['r'] = c['r'] + s['r']; c['load'] = c['load'][:-1] + [(a - .1, p), (a + .02, p - 14), (b - .03, p - 8), (b + .09, p + 7), (b + .28, p)]; return c
    hoof = horse.stand(lh=home(down('lh', HIND, .10, -.10, .30), 'lh', 1.62, 1.86), rh=home(down('rh', HIND + .05, .16, .0, .16), 'rh', 1.86, 2.08), lf=down('lf', FORE, .46, .34, 0., 1.4), rf=down('rf', FORE + .05, .56, .26, 0., 1.5))
    rows = {0: OPEN(), .95: OPEN(raise_=4., sweep=-6., twist=6., bend=12., thumb=10.), 1.16: OPEN(fold=.05, raise_=-2., sweep=-5., bend=11., fan=.98, thumb=8.), 1.44: OPEN(fold=.42, raise_=15., sweep=-6., twist=6., wrist=6., bend=2., fan=.95, thumb=7.), 1.80: OPEN(fold=.76, raise_=9., sweep=-3., thumb=3.), 2.16: OPEN(fold=.96, raise_=1.5), 2.4: SHUT, 9: SHUT}
    return Move(rig, T, trunk, hoof, ears, air, phase, rows, lambda t: S(t, .78, 1.12), path, D(tail=lambda t: 14 * (1 - S(t, 1.1, 1.7)), swish=lambda t: 0.)), D(path=path, contact=HIND, fore=FORE, down=DOWN)


MOVES = D(takeoff=takeoff, landing=landing, **crash.MOVES, **water.MOVES)


def plan(name, rig=None):
    rig = rig or fly.rig()
    for k, leg in rig.legs.items():
        horse._P[k] = leg.pastern
    return MOVES[name](rig)


def key(name=None):
    h = hashlib.sha256(); a = os.path.join(fly.horsekit.HORSE, 'art', 'anim')
    for p in (__file__, os.path.join(HERE, 'crash.py'), os.path.join(HERE, 'fly.py'), os.path.join(HERE, 'stroke.py'), os.path.join(HERE, '..', 'wing.py'), os.path.join(a, 'act.py'), os.path.join(a, 'clips.py'), os.path.join(a, 'rig.py'), os.path.join(a, 'follow.py')):
        h.update(open(p, 'rb').read())
    if name in water.MOVES:                                        # swimming, not standing: made of other things
        h = hashlib.sha256((ground.key(True) + fly.key('glide')).encode()); [h.update(open(os.path.join(HERE, p), 'rb').read()) for p in ('water.py', 'swoop.py')]
    return h.hexdigest()[:12]


def _make(name):
    m, _ = plan(name); J, M, tilt, up = m.build(); os.makedirs(fly.KEEP, exist_ok=True); f = os.path.join(fly.KEEP, f'{name}.npz'); np.savez(f + f'.{os.getpid()}.part.npz', key=key(name), names=J, M=M, tilt=tilt, path=up); os.replace(f + f'.{os.getpid()}.part.npz', f); return name


def ready(want=tuple(MOVES)):
    """{clip: (joint names, moves, tilt, how high the game has carried the body)}"""
    f = lambda n: os.path.join(fly.KEEP, f'{n}.npz'); fly.each(_make, [n for n in want if not os.path.exists(f(n)) or str(np.load(f(n))['key']) != key(n)]); return {n: (lambda z: ([str(x) for x in z['names']], z['M'], z['tilt'], z['path']))(np.load(f(n))) for n in want}


if __name__ == '__main__':
    print(len(ready(sys.argv[1:] or list(MOVES))), 'clips')
