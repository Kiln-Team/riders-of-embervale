# SPDX-License-Identifier: MIT
"""Out of deep water into the air, and out of the air into deep water. The horse's own swimming goes over into flying, or flying into swimming; on top of that come the wings and what the water does to the legs.
In the water the wings lie over the back like a swan's (ground.AFLOAT). Out of it they come up and strike, and the legs hang and stream behind: there is no ground that they could push off from.
Into it the hooves go first, reached out ahead, the wings stand high until the body floats, and then they close down to how a swimming pegasus holds them."""
import copy

import numpy as np

import fly
import ground
import swoop

R, FPS, D, S, bump = fly.R, fly.FPS, dict, fly.R.smooth, fly.R.bump
LATE = .05                                                         # how much later than in surge_up the first beat comes: the wings have to come up out of the wet first
DANGLE = D(lf=D(fy=.32, fz=.08, r=.9, curl=26, blade=5), rf=D(fy=.24, fz=-.02, r=.6, curl=20, blade=2), lh=D(fy=.08, fz=-.46, curl=26), rh=D(fy=.13, fz=-.34, curl=33))
REACH = D(lf=D(fy=.34, fz=.46, r=1.0, curl=16, blade=11), rf=D(fy=.44, fz=.34, r=1.2, curl=22, blade=8), lh=D(fy=.16, fz=.10, curl=10), rh=D(fy=.23, fz=-.02, curl=17))
FLOATS, LASTS = .62, 1.9                                           # seconds after which the clip into the water swims, and how long it swims on: the mod shows the swimming as soon as the game says it swims
# The wings come down before they fold: folding while they stand steep, the inner feathers sweep over the rider's sleeves (tert: they make room).
WINGS = {0: D(raise_=16., sweep=-5., twist=6., bend=9., thumb=9., fan=1.04), .15: D(fold=.05, raise_=52., sweep=-9., twist=9., fore_up=6., hand_up=3., bend=-6., trail=-4., thumb=15., fan=1.10),
         .34: D(fold=.14, raise_=58., sweep=-8., twist=7., fore_up=8., hand_up=6., bend=4., trail=2., thumb=12., fan=1.06, tert=-20.),
         .47: D(fold=.32, raise_=46., sweep=-8., twist=7., fore_up=8., elbow=-8., hand_up=6., bend=4., trail=3., thumb=8., fan=1.02, tert=-32.),
         .62: D(fold=.58, raise_=40., sweep=-4., twist=3., fore_up=8., elbow=-16., hand_up=3., trail=3., tert=-34., thumb=5.), .92: ground.AFLOAT, 3.: ground.AFLOAT}


def joined(rig, clip, make, share, wings, seconds, leans=None):
    """The horse's swimming and a look in the air on top of each other. make(t): the look; share(t): how much of it there is; wings(t, look): both wings; leans(t): how much of its lean, if that comes at another pace. (frames, tilts), as from swoop.build."""
    import blend
    import wing
    J, L = ground.ready([clip])[clip]; L = L[:-1]; g = blend.Graph(()); frames, _, looks = swoop.build(rig, make, seconds); order = [J.index(j) for j in g.names]; k = g.names.index('root'); out, tilts = [], []
    for i, (f, q) in enumerate(zip(frames, looks)):
        t = i / FPS; w = share(t); A = L[i % len(L)][order]; B = np.linalg.inv(fly.tilt_of(q)) @ np.array([f[j] for j in g.names]); B[k] = np.eye(4); m = g.moves(blend.fade(*(tuple(z[0] for z in g.local((M @ g.rest)[None])) for M in (A, B)), w))
        m.update(wing.pose(*wings(t, q), body=m['spine_006'])); v = (leans or share)(t); a = R.about(R.PIVOT, R.euler(q.tilt['pitch'] * v, 0., q.tilt['roll'] * v)); a[1, 3] = 0.; m = {j: a @ X for j, X in m.items()}; m['root'] = a; out.append(m); tilts.append(a)
    return out, tilts


# ----------------------------------------------------------------------------------------------------------------------- out of it
def water_off(rig, x, y, b, share, seconds):
    """share(t): how much of the lean of flying it has by then; the mod orders just that. Swimming, with the first strong beat over it: the head comes up, the wings are thrown up out of the water and strike it, and the legs, heavy and limp, are drawn out of it behind the body."""
    def make(t):
        q = swoop.surge_up(t - LATE, float(x), float(y), None, b, swoop.BEAT[5][0]); up = bump(t, -.02, .16, .24, .50); w = 1 - S(t, .46, .90)
        q.b.neck += 9. * up; q.b.head -= 5. * up; q.b.crest += 3. * up; q.b.chest += 2. * up; q.b.loin -= 2.5 * up; q.legs = {k: fly.blend(leg, DANGLE[k], w) for k, leg in q.legs.items()}; q.tail -= 9. * w; return q
    return joined(rig, 'swim' + fly.SIDE[x], make, lambda t: S(t, .02, .46), lambda t, q: [fly.blend(ground.AFLOAT | D(fan=1.), c, S(t, .0, .25)) for c in (q.L, q.R)], seconds, share)


# ------------------------------------------------------------------------------------------------------------------------- into it
def make_in(t):
    """It sits back against the water, all four legs ahead; the water takes the legs and folds them up under it, the breast goes in and comes up again."""
    q = copy.deepcopy(fly.glide(t % 4., 4., 0., 0.)); q.tilt.update(pitch=0., roll=0., yaw=0., lift=0.); b = q.b; sit, takes, dip, up = bump(t, -.16, .10, .18, .50), bump(t, .06, .24, .34, .74), bump(t, .24, .42, .48, .80), bump(t, .44, .68, .78, 1.25)
    b.pitch += 10. * sit - 6. * dip + 3. * up; b.y += -.03 * sit + .05 * takes - .05 * dip; b.z -= .05 * sit; b.loin += 9. * sit - 4. * dip; b.chest += -2. * sit + 3. * takes; b.neck += 11. * sit + 8. * dip; b.head += -9. * sit - 5. * dip; b.crest += 5. * sit; b.jaw += 6. * bump(t, .02, .16, .24, .5)
    for k in ('ear_l', 'ear_r'): setattr(b, k, getattr(b, k) + 24. * bump(t, -.02, .12, .30, .9))
    for k, leg in q.legs.items():
        f, n = k[1] == 'f', dict(lf=0., rf=.03, lh=.06, rh=.09)[k]; h = fly.blend(leg, REACH[k], S(t, -.12, .12)); p = bump(t, .06 + n, .26 + n, .36 + n, .90); fly.add(h, fy=(.30 if f else .24) * p, fz=(-.20 if f else -.16) * p, curl=(34 if f else 26) * p); h['r'] = min(h.get('r', 0.) + .7 * p * f, 1.95); q.legs[k] = h
    q.tail += 22. * bump(t, .02, .26, .44, 1.0); q.wind *= 1 - S(t, .05, .4); q.steady = None; return q


class In:
    """Like a move of stand.py: build() -> joint names, moves, tilts, how high the game has carried the body (nothing)."""
    seconds = LASTS

    def __init__(self, rig):
        self.rig = rig

    def build(self):
        both = lambda t, q: [ground.smooth(WINGS, max(t - late, 0.)) for late in (0., .025)]; F, tilts = joined(self.rig, 'swim', make_in, lambda t: 1 - S(t, .22, .80), both, LASTS); J = self.rig.names; return J, np.array([[f[j] for j in J] for f in F]), np.array(tilts), np.zeros(len(F))


MOVES = D(water_in=lambda rig: (In(rig), D(floats=FLOATS)))
