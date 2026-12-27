# SPDX-License-Identifier: MIT
"""Into the ground, because the player wanted it: at speed along it, or straight down. The forelegs give and slide out in front, the breast hits, the wings are thrown up and out, and it is on its feet again after a good second.
Written like the horse's own falls (horse/art/anim/clips.py, death and rise), with one thing more: the trunk can't go through the ground. How deep it lies comes from its own underside, not from a number.
The clips are in place. While it skids, the game moves the body: SLIDES says how."""
import os

import numpy as np

import fly                                                         # first: it knows where the horse's own scripts are
import act
import clips as horse
import follow
import ground
import wing
from look import glbz

R, FPS, D, S, bump = fly.R, fly.FPS, dict, fly.R.smooth, fly.R.bump
HIT, UP, HOLD = .11, 1.25, .5                                      # seconds: the breast hits; it stands and may do anything else; it stands on at the end of its clip
SLIDES = .62                                                       # seconds in which the body goes on along the ground: of the way it slides, 1 - (1 - t / SLIDES)^3 is done after t, so it begins with 3 / SLIDES of that way a second
OPEN = lambda **k: D(D(fold=0., raise_=0., sweep=0., twist=0., fore_up=0., hand_up=0., wrist=0., bend=0., trail=0., thumb=0., slat=0., hand_twist=0., fan=1.), **k)
SHANK = dict(f=('forefoot', 'f_'), h=('hind_foot', 'r_'))                     # what a leg has below its knee or its hock
TRUNK = ('spine_001', 'spine_002', 'spine_003', 'spine_004', 'spine_005', 'spine_006', 'chest', 'pelvis_L', 'pelvis_R', 'breast_L', 'breast_R')


def skin():
    """The lower half of the trunk's skin and that of the lower legs, by the joint that carries it: {joint: points}, {leg: {joint: points}}"""
    P, names, _ = glbz.mesh(os.path.join(fly.horsekit.MODELS, 'pegasus_lod1.glb')); q = next(p for p in P if p['mat'] == 'WH_Coat'); most = q['W'].argmax(1); j = np.array(names)[q['J'][np.arange(len(most)), most]]; low = q['P'][:, 1] < 1.5
    legs = {k: {n: q['P'][j == n].astype(float) for n in set(j) if n.startswith(SHANK[k[1]]) and n.endswith('_L' if k[0] == 'l' else '_R')} for k in act.KEYS}; hooves = [x for x in P if x['mat'] == 'WH_Hoof']
    for x in hooves:
        o = np.array(names)[x['J'][np.arange(len(x['P'])), x['W'].argmax(1)]]
        for k in legs: legs[k] |= {n: np.concatenate([legs[k].get(n, np.zeros((0, 3))), x['P'][o == n].astype(float)]) for n in set(o) if n.startswith(SHANK[k[1]]) and n.endswith('_L' if k[0] == 'l' else '_R')}
    assert all(legs.values()); return {('spine_006' if n.startswith('breast') else n): q['P'][(j == n) & low].astype(float) for n in TRUNK if ((j == n) & low).any()}, legs


class Crash(act.Act):
    """trunk and hoof keys as in the horse's act.py; springs(t): metres the trunk is thrown back up off the ground; rows: the keys of the left and of the right wing."""

    def __init__(self, rig, trunk, hoof, extra, springs, rows, style):
        super().__init__(rig, UP + HOLD + .35, trunk, hoof, extra, soft=.02); self.springs, self.rows, self.style, self.kept, self.raised, self.more = springs, rows, style, {}, {}, None; self.under, self.legs = skin()

    def body(self, t):
        if t not in self.kept:
            b = super().body(t); out, _ = R.pose_trunk(self.rig, b); low = min((P @ out[j][1, :3]).min() + out[j][1, 3] for j, P in self.under.items()); deep = .03 + self.springs(t) - low; b.y += .012 * np.log1p(np.exp(min(deep / .012, 500.))); self.kept[t] = b
        b = R.Trunk(); b.__dict__.update(self.kept[t].__dict__); return b

    def channel(self, k, t):
        h = super().channel(k, t)
        if self.more: h['fy'] += self.more[k]
        return h

    def pose(self, t):
        """A leg that hangs free under a trunk on the ground lies on it too, folded: its fetlock is raised until nothing of it is in the ground."""
        more = self.raised.get(t); self.more = more or dict.fromkeys(act.KEYS, 0.)
        if more is None:
            free = {k: min(max(super(Crash, self).channel(k, t)['free'], 0.), 1.) for k in act.KEYS}
            for _ in range(5 if any(free.values()) else 0):
                out = super().pose(t)[0]
                for k, w in free.items():
                    if w > 0: low = min((P @ out[j][1, :3]).min() + out[j][1, 3] for j, P in self.legs[k].items()); self.more[k] += .9 * .012 * float(np.log1p(np.exp(min((.004 - low) / .012, 500.)))) / max(w, .35) * S(w, 0., .35)
            self.raised[t] = self.more
        got = super().pose(t); self.more = None; return got

    def build(self):
        n = round(self.seconds * FPS); T = [i / FPS for i in range(n + 1)]; frames = []
        for t in T:
            out, fr, _ = self.pose(t); out.update(wing.pose(*(ground.smooth(r, t) for r in self.rows), body=out['spine_006'])); frames.append(out)
        follow.run(self.rig, frames, False, follow.Style(**self.style), FPS); J = self.rig.names; M = np.array([[f[j] for j in J] for f in frames]); return J, M, np.repeat(np.eye(4)[None], n + 1, 0), np.zeros(n + 1)


def give(k, d, at, dz, reach, home):
    """A foreleg: stretched out against the ground, gives, slides out flat in front of the breast, is drawn in again to `at`, where it carries; one more step at `home` to where it always stands.
    Folded beside the breast it had no room: the ground pushed it up until the knee had gone once round and the forearm stood out of the breastplate."""
    p, z = horse._P[k], horse.HOME[k]['z']; a, b = home
    return D(free=[(0, 1), (at - .20, 1), (at, 0), (at + .05, -.4)], fy=[(0, .62), (.05 + d, .40), (.13 + d, .80), (.24, .96), (at - .26, .96), (at - .10, .80), (at, .55)], fz=[(0, .42), (.05 + d, reach), (.13 + d, .98), (.26, 1.10), (at - .26, 1.02), (at - .10, .72), (at, .52)],
             r=[(0, 1.7), (.05 + d, .8), (.15 + d, .18), (at - .22, .2), (at, .9), (at + .22, .2), (at + .40, 0), (a, 0), (a + .12, 1.6), (b, 0)], curl=[(0, 50), (.05 + d, 6), (.15 + d, 4), (at - .24, 10), (at - .07, 16), (at, 0)], tuck=[(0, 0), (.10 + d, 10), (.3, 0)],
             blade=[(0, 9), (.10 + d, -5), (.36, 0), (at, 12), (at + .45, 4), (b, 0)], z=[(0, z + dz), (a, z + dz), (b, z)], y=[(a, 0), (a + (b - a) * .42, .075), (b, 0)], pitch=[(a - .06, 0), (a + .05, 30), (b - .03, 0)],
             load=[(0, p), (at - .05, p - 8), (at + .12, p + 14), (at + .34, p + 15), (UP - .16, p + 2), (a + .02, p - 12), (b + .08, p + 6), (b + .25, p)])


def gather(k, d, at, dz, trail, home):
    """A hind leg: dragged behind or driven under, then set down below the belly at `at`, where it pushes the croup up; one more step to its place at `home`."""
    p, z = horse._P[k], horse.HOME[k]['z']; a, b = home
    return D(free=[(0, 1), (at - .20, 1), (at, 0), (at + .05, -.4)], fy=[(0, .38), (.10 + d, .60), (.26 + d, .74), (at - .16, .98), (at, .84)], fz=[(0, -.62), (.10 + d, trail), (.26 + d, trail * .7), (at - .16, .34), (at, .46)], fx=[(0, 0), (.18, .05 if k[0] == 'l' else -.05), (at, 0)],
             curl=[(0, 30), (.12 + d, 46), (at - .18, 40), (at, 0)], z=[(0, z + dz), (a, z + dz), (b, z)], y=[(a, 0), (a + (b - a) * .42, .07), (b, 0)], pitch=[(a - .06, 0), (a + .06, 28), (b - .02, 0)],
             load=[(0, p), (at, p + 4), (at + .22, p + 24), (UP - .14, p + 4), (a + .02, p - 12), (b + .08, p + 6), (b + .25, p)])


def crash(rig):
    """At speed along the ground: nose down, breast first, the croup thrown up behind; it skids a length, the head whips down and comes up, the wings brake like two sails; the forelegs come out in front, and the hind legs push."""
    trunk = D(y=[(0, -.02), (.05, -.42), (HIT, -1.15), (.52, -1.15), (.66, -.94), (.84, -.56), (1.04, -.10), (1.14, .015), (UP + .03, -.085), (1.52, horse.STAND), (3, horse.STAND)], z=[(0, 0), (.13, .11), (.34, .05), (.70, -.03), (1.0, .06), (1.3, .02), (1.55, 0)], pitch=[(0, 2), (.10, -13), (.21, -10), (.38, -4), (.56, -1), (.76, 14), (.92, 12), (1.12, -3), (1.36, .8), (1.6, 0)],
              loin=[(0, 2), (.10, -7), (.24, 11), (.55, 14), (.92, 13), (1.13, 1), (1.36, 3), (1.6, 0)], chest=[(0, 1), (.12, -6), (.32, 3), (.82, 3), (1.14, -5), (1.5, 0)], roll=[(0, 0), (.13, 4), (.32, -6), (.58, -3), (.88, 2), (1.2, 0)], loin_yaw=[(0, 0), (.22, 5), (.50, 8), (.90, -2), (1.2, 0)], yaw=[(0, 0), (.3, -3), (.6, -4), (1.0, 0)],
              neck=[(0, -6), (.06, 3), (.18, -25), (.40, 13), (.60, 9), (.86, -15), (1.10, 4), (1.36, -6), (1.7, -2)], crest=[(0, 4), (.18, 10), (.45, 0), (.9, 6), (1.4, 0)], head=[(0, 3), (.07, 13), (.21, -12), (.42, -4), (.70, -5), (.94, 7), (1.2, -3), (1.6, 0)], neck_yaw=[(0, 0), (.20, 5), (.46, -9), (.80, 3), (1.1, 0)], head_yaw=[(0, 0), (.46, -8), (.85, 4), (1.2, 0)])

    def extra(t, b):
        horse.ears(b, t, 9., 48, 36 * bump(t, .0, .10, .60, 1.2), 0); b.jaw += 12 * bump(t, .08, .16, .30, .56); shake = bump(t, 1.18, 1.30, 1.44, 1.68); wag = np.sin(2 * np.pi * (t - 1.18) / .22); b.head_roll += 6 * shake * wag; b.neck_roll += 4 * shake * wag
    hoof = horse.stand(lf=give('lf', .02, .66, .36, .66, (1.28, 1.50)), rf=give('rf', 0., .77, .24, .60, (1.44, 1.66)), lh=gather('lh', .0, .68, .32, -.78, (1.22, 1.44)), rh=gather('rh', .04, .78, .40, -.66, (1.36, 1.58)))
    L = {0: OPEN(raise_=5., twist=2., bend=12., trail=3.), .10: OPEN(raise_=30., sweep=-10., twist=12., fore_up=6., bend=-10., hand_up=-8., trail=-6., thumb=16., fan=1.08), .24: OPEN(raise_=57., sweep=-13., twist=16., fore_up=8., bend=6., hand_up=4., thumb=16., fan=1.12), .44: OPEN(raise_=45., sweep=-10., twist=12., fore_up=4., bend=13., trail=6., thumb=12., fan=1.10),
         .68: OPEN(raise_=21., sweep=-6., twist=2., bend=17., trail=9., thumb=6., fan=1.06), .88: OPEN(fold=.10, raise_=13., sweep=-5., bend=11., trail=4., fan=1.02), 1.12: OPEN(fold=.46, raise_=18., sweep=-6., twist=6., wrist=6., bend=2., thumb=6.), 1.40: OPEN(fold=.80, raise_=8., sweep=-3., thumb=2.), 1.72: OPEN(fold=.97, raise_=1.), 1.90: OPEN(fold=1.), 3: OPEN(fold=1.)}
    return Crash(rig, trunk, hoof, extra, lambda t: .07 * bump(t, .13, .23, .26, .38) + .02 * bump(t, .38, .45, .47, .55), (L, late(L, .025, 5.)), D(tail=lambda t: 40 * (1 - S(t, .5, 1.1)), swish=lambda t: 14 * bump(t, .1, .3, .4, .7) - 12 * bump(t, .5, .8, .9, 1.3), wind=lambda t: 9 * (1 - S(t, .1, SLIDES)))), D(slides=SLIDES)


def crash_down(rig):
    """Straight down: all four legs give at once, the belly slaps the ground and it bounces once; the wings are thrown up over it and fall open; then up, forehand first."""
    trunk = D(y=[(0, -.02), (.05, -.36), (HIT, -1.15), (.46, -1.15), (.64, -.94), (.84, -.52), (1.04, -.10), (1.14, .01), (UP + .03, -.08), (1.52, horse.STAND), (3, horse.STAND)], z=[(0, 0), (.13, .02), (.70, -.04), (1.0, .03), (1.5, 0)], pitch=[(0, 4), (.06, 7), (.14, 2), (.25, -5), (.40, 1), (.54, 0), (.75, 14), (.92, 12), (1.12, -3), (1.36, .8), (1.6, 0)],
              loin=[(0, 3), (.14, -6), (.28, 9), (.55, 14), (.92, 13), (1.13, 1), (1.36, 3), (1.6, 0)], chest=[(0, 1), (.14, -5), (.30, 3), (.82, 3), (1.14, -5), (1.5, 0)], roll=[(0, 0), (.14, -2), (.30, 4), (.58, 2), (.88, -1), (1.2, 0)],
              neck=[(0, -4), (.06, 8), (.18, -30), (.40, 10), (.58, 8), (.84, -14), (1.10, 4), (1.36, -6), (1.7, -2)], crest=[(0, 6), (.18, 14), (.45, 2), (.9, 6), (1.4, 0)], head=[(0, -4), (.07, 8), (.20, -16), (.42, 2), (.70, -5), (.94, 7), (1.2, -3), (1.6, 0)], neck_yaw=[(0, 0), (.24, -5), (.50, 7), (.84, -2), (1.1, 0)], head_yaw=[(0, 0), (.50, 8), (.85, -3), (1.2, 0)])

    def extra(t, b):
        horse.ears(b, t, 9., 48, 36 * bump(t, .0, .10, .56, 1.2), 0); b.jaw += 14 * bump(t, .08, .16, .28, .52); shake = bump(t, 1.18, 1.30, 1.44, 1.68); wag = np.sin(2 * np.pi * (t - 1.18) / .22); b.head_roll += 6 * shake * wag; b.neck_roll += 4 * shake * wag
    hoof = horse.stand(lf=give('lf', .015, .64, .34, .40, (1.28, 1.50)), rf=give('rf', 0., .74, .24, .34, (1.44, 1.66)), lh=gather('lh', .0, .62, .32, -.20, (1.22, 1.44)), rh=gather('rh', .02, .70, .40, -.08, (1.36, 1.58)))
    L = {0: OPEN(raise_=5., twist=2., bend=12., trail=3.), .10: OPEN(raise_=34., sweep=-6., twist=4., fore_up=8., bend=-16., hand_up=-12., trail=-9., thumb=10., fan=1.08), .25: OPEN(raise_=62., sweep=-8., twist=8., fore_up=8., bend=4., hand_up=4., thumb=12., fan=1.12), .46: OPEN(raise_=38., sweep=-6., twist=4., fore_up=2., bend=14., trail=8., thumb=8., fan=1.10),
         .68: OPEN(raise_=17., sweep=-5., twist=0., bend=18., trail=9., thumb=5., fan=1.06), .88: OPEN(fold=.10, raise_=13., sweep=-5., bend=11., trail=4., fan=1.02), 1.12: OPEN(fold=.46, raise_=18., sweep=-6., twist=6., wrist=6., bend=2., thumb=6.), 1.40: OPEN(fold=.80, raise_=8., sweep=-3., thumb=2.), 1.72: OPEN(fold=.97, raise_=1.), 1.90: OPEN(fold=1.), 3: OPEN(fold=1.)}
    return Crash(rig, trunk, hoof, extra, lambda t: .10 * bump(t, .13, .24, .27, .40) + .025 * bump(t, .40, .46, .48, .55), (L, late(L, .02, -3.)), D(tail=lambda t: 34 * (1 - S(t, .5, 1.1)), swish=lambda t: -10 * bump(t, .1, .3, .4, .7), wind=0.)), D(slides=0.)


def late(rows, by, more):
    """The other wing: a moment later and not quite as high, or both would snap like a mirror picture. They end alike."""
    return {(t if t in (0, 3) else t + by * (1 - S(t, .8, 1.5))): D(r, raise_=r['raise_'] - more * bump(t, .0, .2, .5, 1.0)) for t, r in rows.items()}


MOVES = D(crash=crash, crash_down=crash_down)
