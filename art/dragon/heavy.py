# SPDX-License-Identifier: MIT
"""How she shall move on the new hind legs, in gray, before anything of it is a clip of the mod (out/dragon/legs-new/BRIEF.md): on her toes with the heel high, narrow when she walks, wide when she braces, the hips roll and sink on the side of the free leg, claws closed in the air and open like a grip just before they touch.
All of it is said by the foot (where the ball stands, how far the heel is up, how steep each bone of the toes lies) and by the hips in degrees, so that it can be laid on another shape of leg.
heavy.py <folder of the clips> [name ...]: makes them, as standing.py does, and says how far each leg is stretched."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S, storm, legshape
from standing import STRIDE, WALKS, NECKS, TAILS, cyc, breaths, wander, goes, gait, HZ
from rig import A
from flight import sm
from storm import ROOT, BLOW

HIGH, PITCH, WALKS_AT = 3.50 + legshape.RISE, -4., .15                                                                     # how high she carries herself on the taller legs: her breast, and the slope of her back
LINE = .55                                                                                  # half of how far apart her feet are when she walks
DUTY = .62                                                                                  # how much of a stride a hind foot stands


# what depends on the legs she stands on (legshape.py): heights of her breast she has standing go up with her hips, those where she lies nearly on the ground don't; a foot that hangs hangs as far as the leg is long
up_ = lambda K: [(t, v if isinstance(v, str) else v + legshape.RISE * float(np.clip((v - 2.6) / .9, 0, 1))) for t, v in K]
hangs = lambda *K: [k if isinstance(k[1], str) else (k[0], k[1], k[2] * legshape.LONG, k[3] * legshape.LONG) for k in K]


# one stride of a hind foot from the moment it is down (0) to the next (1). How it leaves the ground, goes through the air and opens is a rule, not a pose of one leg. The claws are as long as the foot: a toe that is steep needs a metre of room. So the toes lie flat while they carry her and she rolls over them (how far each joint bends: legshape.py), they hang only right after they let go of the ground, far behind her; they are level when the foot passes under her, and open before it stands
PUSH = 58.                                                                                  # degrees the heel is up when the claws let go of the ground: from there on it only comes down
HEEL = (0., -3.), (.07, -1.), (.20, 6.), (.36, 18.), (.48, 33.), (.56, 48.), (DUTY, PUSH), (.675, PUSH - 6), (.73, 40.), (.785, 23.), (.84, 9.), (.90, 0.), (.965, -6.)
TOE = (0., -3., -2., 0., -2.), (.06, 0., 0., 2., 1.), (.16, 0., 1., 4., 3.), (.34, 0., 0., 2., 2.), (.47, 0., 0., 0., -2.), (.56, 6., 2., 0., -12.), (DUTY, 22., 12., 4., -20.), (.68, 31., 26., 20., -20.), (.74, 22., 23., 25., -14.), (.80, 4., 9., 17., -8.), (.86, -9., -2., 8., -8.), (.92, -16., -8., 2., -12.), (.965, -16., -9., 0., -12.)      # the toes' three bones and the hind toe, tips down
SHUT = (.60, 0.), (.72, .75), (.80, .75), (.90, 0.)                                         # the toes come together, not steeper: 0 to 1
AIR = (0., 0.), (.61, 0.), (.66, .05), (.72, .14), (.785, .24), (.85, .27), (.91, .21), (.96, .09), (1., 0.)


def foot(t, side, when, x, z, root, out=.26, turned=4., push=1.):
    """One hind foot of an even gait: where it stands it stands in the world, whatever `root` does (seconds -> to her left, ahead, heading). when: where in a stride it comes down; x, z: where the ball is when her weight is over it; out: how far round it swings; turned: the toes point outwards; push: how much of the push-off, less where the foot leaves the ground under her and not behind her"""
    n = np.floor(t / STRIDE - when); f = t / STRIDE - when - n; k = lambda K, soft=.026: cyc(f * STRIDE, STRIDE, *((a * STRIDE, *b) for a, *b in K), soft=soft); g = np.clip((f - DUTY) / (1 - DUTY), 0, 1); e = g * g * (3 - 2 * g); e = (.55 * e + .45 * sm(g))[:, None]
    rot = lambda p, h: np.stack([p[:, 0] * np.cos(np.radians(h)) + p[:, 1] * np.sin(np.radians(h)), p[:, 1] * np.cos(np.radians(h)) - p[:, 0] * np.sin(np.radians(h))], 1); own = np.tile(A((side * x, z)), (len(t), 1)); mid = lambda m: root((m + when + DUTY / 2) * STRIDE); a, b, now = mid(n), mid(n + 1), root(t); W = (a[:, :2] + rot(own, a[:, 2])) * (1 - e) + (b[:, :2] + rot(own, b[:, 2])) * e; L = rot(W - now[:, :2], -now[:, 2]); h = a[:, 2] * (1 - e[:, 0]) + b[:, 2] * e[:, 0] - now[:, 2]
    L[:, 0] += side * out * np.sin(np.pi * g) ** 2; toe = k(TOE); roll = .12 * sm((f - .47) / .15) * (1 - sm((f - .62) / .2)); w = np.clip(k(SHUT), 0, 1); less = lambda v, a: v - (1 - push) * np.maximum(v - a, 0); heel = less(k(HEEL), 12.); toe = less(toe, 14.); return dict(foot=np.c_[L[:, 0], L[:, 1] + roll, k(AIR)], heel=heel, toe=toe, grip=w, point=turned + side * h)


def walk(u, P=2 * STRIDE, w=0.):
    """Slow and heavy on tall legs: the feet nearly on one line, she rolls over her toes and pushes off, the hip of the free leg sinks and goes ahead with it, the root of the tail swings against the hips."""
    f = 2 * np.pi * u / STRIDE; c = lambda ph, k=1: np.cos(k * f - 2 * np.pi * k * ph); d = gait(u, w=w); lean = np.clip(w / 20., -1, 1); up = HIGH - 3.02; go = lambda t: goes(t, WALKS, w); L, R_ = foot(u, 1, 0., LINE, -1.72, go), foot(u, -1, .5, LINE, -1.72, go)
    d.update(tall=1., fits=1., high=HIGH + WALKS_AT + .14 * c(.32, 2), pitch=PITCH - 1. + 1.4 * c(.22, 2), roll=2.2 * c(.05) - 2. * lean, yaw=-5. * c(.26) + 3. * lean, curl=5. * c(.24) + 5. * lean, side=-.24 * c(.08) + .10 * lean, hip=np.stack([7.5 * c(.31), -9. * c(.02), 2. * c(.60, 2)], 1), fling=4. * c(.12), sway=1.1 * c(.2), knee_l=.22, knee_r=.22,
             mouth=d['mouth'] + A((0, up * .8, 0)), tail=A(TAILS['walk']) + 4., **{f'{a}_{x}': v for x, F in (('l', L), ('r', R_)) for a, v in F.items()})
    return d


def turn(u, P=2 * STRIDE, w=S.TURNS):
    """On the spot, to her left: the outer leg reaches out wide and round, the inner one steps under her and turns on its toes; the hips lead, the breast follows."""
    f = 2 * np.pi * u / STRIDE; c = lambda ph, k=1: np.cos(k * f - 2 * np.pi * k * ph); d = gait(u, v=0., w=w); up = HIGH - 3.02; go = lambda t: goes(t, 0., w); L, R_ = foot(u, 1, 0., .80, -1.55, go, .10, push=.6), foot(u, -1, .5, 1.25, -1.45, go, .62, 10., push=.6)
    d.update(tall=1., fits=1., high=HIGH + WALKS_AT - .03 + .11 * c(.32, 2), pitch=PITCH - .7 + 1.2 * c(.22, 2), roll=1.6 * c(.05) - 1.5, yaw=3. - 4. * c(.26), curl=5. + 4. * c(.24), side=.10 - .20 * c(.08), hip=np.stack([8. * c(.31) + 1.5, 5. - 7. * c(.02), 1.5 * c(.6, 2)], 1), fling=-6. + 4. * c(.12), sway=-1.5 + 1.2 * c(.2), knee_l=.30, knee_r=.55, mouth=d['mouth'] + A((0, up * .8, 0)), tail=A(TAILS['walk']) + 4., **{f'{a}_{x}': v for x, F in (('l', L), ('r', R_)) for a, v in F.items()})
    return d


def lifts(a, b, h, after, top=24, hang=1.):
    """One step by itself, by the same rule: she rolls over the toes, they hang right after they let go, are level when the foot passes under her, open before it stands -> keys of heel, toe and grip from the last moment on the ground (`h`: the heel there) to the first (`after`)"""
    d = b - a; e = min(.13, .25 * d); c = min(.045, .1 * d); return [(a - .46, h), (a - .02, h + top), (a + .14 * d, h + top + 2), (a + .36 * d, 14 + 12 * hang), (a + .58 * d, 6), (a + .80 * d, -4), (b - .9 * c, -6), (b + .10, -2), (b + .50, after)], [(a - .42, 0., 0., 3., 2.), (a - .03, 8. * hang, 4., 2., -10.), *((a + x * d, *(v * hang for v in w)) for x, *w in ((.18, 25., 21., 17., -16.), (.36, 15., 18., 21., -10.))), (a + .58 * d, -3., 3., 11., -6.), (b - e, -14., -7., 4., -10.), (b - c, -15., -8., 0., -10.), (b + .08, 0., 0., 2., 2.), (b + .5, 0., 1., 4., 3.)], [(a - .05, 0), (a + .30 * d, .7), (a + .55 * d, .7), (b - min(.10, .2 * d), 0)]


def stepping(rows, first, last, end, point=8.):
    """A hind foot that steps now and then: (second it leaves, second it stands, x, z, how high, heel when it stands again, toes point outwards) each -> foot, heel, toe, grip, point as keys"""
    F, H, T_, G, O = [], [(0, 'A')], [(0, 'A')], [(0, 0)], [(0, 'A')]; h = first
    for a, b, x, z, top, after, out in rows: k = lifts(a, b, h, after); h = after; F.append((a, b, x, z, top)); H += k[0]; T_ += k[1]; G += k[2]; O += [(a, O[-1][1]), (b, out)]
    return dict(foot=F, heel=H + [(end, 'B')], toe=T_ + [(end, 'B')], grip=G + [(end, 0)], point=O + [(end, 'B')])


STOOD = (*legshape.NOW['feet'][0], legshape.NOW['heel'][0], *legshape.NOW['feet'][1], legshape.NOW['heel'][1]) if legshape.NOW and 'feet' in legshape.NOW else (1.38, -1.45, 8., -1.38, -1.95, 14.)      # where her feet are when she stands: across, along, heel up; left, then right


def stand(u, P=7.8):
    """Awake on tall legs: the feet as wide as the hips are, one a little ahead, the heels up, the claws holding the ground; her weight lies a little more on one side, then on the other."""
    d = S.stand(u); lx, lz, lh, rx, rz, rh = STOOD; x = cyc(u, P, (.5, .4), (2.4, 1.), (4.4, -.7), (6.4, -1.), soft=.12); b = breaths(u, P, 2); o = 0 * u; toe = lambda w: np.stack([o, 1 + w, 4 + 2 * w, 3 + 2 * w], 1)
    d.update(tall=1., high=HIGH + .04 * b, pitch=PITCH + .6 * b, side=d['side'] + .10 * x, hip=np.stack([-3.2 * x, 1.5 * x, .8 * b], 1), foot_l=(lx, lz, 0.), foot_r=(rx, rz, 0.), heel_l=lh - 3 * x, heel_r=rh + 3 * x, toe_l=toe(x), toe_r=toe(-x), knee_l=.45, knee_r=.45, point_l=8., point_r=8., mouth=d['mouth'] + A((0, .38, 0)))
    return d


S.STATES.update(gray_walk=(walk, 2 * STRIDE), gray_stand=(stand, 7.8))

# ---------------------------------------------------------------------------------------------- the landing before the rage. Along a slope, hips and legs swing forward under her, two short beats brake; one foot grips and tears the ground (FIRST, the scene's -26.0 s), the other half a second later and wider; the hips sink deep between them, then breast and hands, the tail last; then she gathers herself
TAILS['swung'] = [-29, -29, -23, -13, -3, 6, 12, 15, 16, 16, 14, 12, 9, 6, 4, 2]              # the root goes down with the hips as they swing under her, the end stays up behind
TAILS['sinks'] = [-15, -15, -9, -2, 5, 10, 13, 14, 13, 11, 9, 7, 5, 3, 2, 1]             # and level behind her while the hips go down
FIRST, SECOND, HAND_L, HAND_R, OVER = 1.67, 1.91, 2.70, 2.83, 4.9
CLOSED, OPEN_ = (140., 196., 250., -6.), (-26., -16., 14., -34.)      # counted from the foot's own way of lying when it hangs


def comes_in(T):
    U = FIRST; up = S.ends(T, [(-9, -5.5), (0, -6.), (.6, -8.2), (1.1, -7.), (1.5, -3.4), (U, -2.5), (2.05, -1.1), (2.4, -.4), (2.9, 0), (12, 0)]); on = S.ends(T, [(-9, 16.), (0, 16.), (.6, 15.8), (1.1, 13.), (1.5, 8.6), (U, 6.2), (2.1, 2.8), (2.5, .7), (2.95, 0), (12, 0)])
    return np.stack([up, on], 1), S.path(T, [(-9, -16), (0, -16), (.40, -13), (.85, 10), (1.25, 33), (U, 39), (SECOND, 34), (2.15, 26), (2.42, 14), (2.66, 1), (2.90, -4.5), (3.45, 0), (12, 0)], .05).reshape(len(T))


def falls_shut(state, knees):
    """A fall as it is (standing.py's `strike`, storm.py's `bomb`), but on these legs: drawn up behind her, the feet shut, the left one nearer than the right one, each a little loose in a time of its own. Both landings begin here."""
    f, P = S.STATES[state]
    def held(u):
        w = lambda k, a, *n: a * wander(u, P, k, n or (1, 2)); o = 0 * u; leg = lambda k, x, y, z: np.stack([x + w(k, .03), (y + w(k + 1, .05)) * legshape.LONG, (z + w(k + 2, .05)) * legshape.LONG], 1); toe = lambda k: A(CLOSED) + np.stack([w(k, 2.), w(k, 3.), w(k, 3.), w(k + 1, 2.)], 1)
        return dict(f(u), tall=1., hung_l=1., hung_r=1., trail_l=leg(201, .10, -1.05, -1.50), trail_r=leg(211, .10, -1.20, -1.68), heel_l=92. + w(221, 2.5), heel_r=98. + w(222, 2.5), toe_l=toe(231), toe_r=toe(241), grip_l=1., grip_r=1., knee_l=knees, knee_r=knees)
    return held, P


S.STATES.update(gray_strike=falls_shut('strike', .25), gray_bomb=falls_shut('bomb', .3)); S.PRE.update(gray_strike=2, gray_bomb=2)


def landing():
    U, V_, L, R_, E = FIRST, SECOND, HAND_L, HAND_R, OVER; N = NECKS; toe = lambda a, *more: [(0, 'A'), (a - 1.0, *CLOSED), (a - .64, 108., 168., 226., -6.), (a - .40, 66., 130., 192., -8.), (a - .13, *OPEN_), (a - .02, -10., -6., 4., -14.), (a + .07, 0., 2., 8., 6.), (a + .45, 0., 3., 9., 7.), *more, (E, 'B')]; GR, GL = 3.56, 4.13; q, p = lifts(GL, GL + .60, 24, STOOD[2], 18, .6), lifts(GR, GR + .58, 28, STOOD[5], 12, .5); on = lambda T: comes_in(T)[0]
    B = S.BASE; hl, hr = B['hand_l'][:2], B['hand_r'][:2]                                         # the hands come down where she will stand on them: nothing more to put right afterwards
    return ('gray_strike', 'gray_stand', E, dict(carried=comes_in, tall=1., fits=[(0, 0), (2.4, 0), (2.9, 1), (E, 1)], air=[(0, 1), (U + .02, 1), (U + .40, 0), (E, 0)], follow=1., muscle=dict(high=13., ahead=10., pitch=12.),
        # weight: the hips sink first, the breast goes on over the second foot, tips forward and falls until the arms catch it; elbows and shoulders give, it comes up, sinks once more and is still
        high=up_([(0, 'A'), (U - .05, 4.4), (V_, 4.0), (V_ + .32, 3.42), (L, 2.74), (R_ + .13, 2.66), (3.36, 3.08), (3.74, 2.95), (4.25, 3.30), (E, 'B')]), ahead=[(0, 'A'), (U, 0.), (V_ + .04, .20), (V_ + .32, .72), (R_ + .06, 1.0), (3.45, .62), (3.8, .68), (E, 'B')], pitch=[(0, 'A'), (V_, 0), (R_ + .15, -3.5), (3.4, -3), (3.75, -5), (E, 'B')], roll=[(0, 'A'), (U, 0), (U + .18, 4), (V_ + .25, -4), (L + .10, 3.5), (R_ + .2, -2.5), (3.5, 1), (3.95, -1.5), (E, 'B')], yaw=[(0, 'A'), (U, 2), (V_ + .1, 6), (3.0, -2), (E, 'B')], side=[(0, 'A'), (U, 0), (U + .20, .22), (V_ + .3, -.25), (3.1, 0), (3.72, .22), (4.28, -.2), (E, 'B')],
        hip=[(0, 0., 0., 0.), (.8, 0., 0., 0.), (1.3, 3., -6., 14.), (U, 4., -9., 16.), (U + .13, -8., -4., 13.), (V_ + .20, 9., 6., 6.), (V_ + .42, 3., 3., 5.), (R_ + .15, 0., 0., -4.), (3.4, 2., 1., -1.), (3.9, 3., 3., 0.), (4.4, -3., -3., 0.), (E, 'B')],
        hung_l=[(0, 1), (U - .30, 1), (U - .01, 0), (E, 0)], hung_r=[(0, 1), (V_ - .33, 1), (V_ - .01, 0), (E, 0)], trail_l=hangs((0, 'A'), (.50, .10, -1.07, -1.42), (.95, .15, -1.92, -.35), (1.35, .22, -2.20, .55), (U, .25, -2.35, .55), (E, .25, -2.3, .5)), trail_r=hangs((0, 'A'), (.56, .10, -1.20, -1.60), (.98, .25, -1.88, -.60), (1.38, .55, -2.0, .40), (V_ - .25, .95, -1.85, .72), (V_, 1.10, -2.05, .75), (E, .9, -1.9, .7)),
        heel_l=[(0, 'A'), (.55, 90), (1.0, 54), (1.36, 0), (U, -10), (U + .12, -2), (V_ + .2, 16), (2.62, 30), (3.0, 34), (3.5, 24), *q[0], (E, 'B')], heel_r=[(0, 'A'), (.62, 95), (1.08, 58), (1.52, 2), (V_, -10), (V_ + .12, 0), (2.62, 26), (3.0, 32), *p[0], (E, 'B')],
        toe_l=toe(U, *q[1]), toe_r=toe(V_, *p[1]), grip_l=[(0, 1), (U - .42, 1), (U - .13, 0), *q[2], (E, 0)], grip_r=[(0, 1), (V_ - .40, .9), (V_ - .12, 0), *p[2], (E, 0)], point_l=[(0, 0), (U, 6), (2.6, 14), (GL, 14), (GL + .6, 'B'), (E, 'B')], point_r=[(0, 0), (V_, 16), (GR, 18), (GR + .55, 'B'), (E, 'B')], knee_l=[(0, 'A'), (1.2, .4), (2.6, .85), (GL, .8), (E, 'B')], knee_r=[(0, 'A'), (1.35, .5), (2.4, .95), (GR, .9), (E, 'B')],
        foot_l=[(.6, U, 1.55, -2.75, 1.5), (U + .01, U + .24, 1.62, -2.35, 0.), (GL, GL + .60, 'B', .14)], foot_r=[(.8, V_, -2.55, -1.30, 1.5), (V_ + .01, V_ + .16, -2.62, -1.12, 0.), (GR, GR + .58, 'B', .14)],
        # wings: one great beat that brakes, up again half folded and without hurry, a smaller one down to the second foot; then the outer wings fold at once and the arms reach out in front of the falling breast: the wrists take it
        hold=[(.70, 'brace', .9), (1.75, 'hover', .8)], legs=[(.55, 'reach', .55)], tuck=[(0, 'A'), (.12, .9), (.45, -.05), (1.06, -.05), (1.28, .42), (1.48, .12), (1.62, -.03), (1.80, .02), (2.00, .45), (2.26, 1.15), (2.6, 1.6), (E, 'B')], early=[(0, 0), (.06, .2), (.5, .2), (1., 0), (E, 0)], lift=[(0, 0), (.15, 0), (.55, 14), (1.0, 17), (1.48, 12), (1.78, 15), (2.02, 30), (2.30, 24), (2.60, 3), (2.75, 0), (E, 0)], sweep=[(0, 0), (.2, 0), (.6, 16), (1.06, 24), (1.48, 14), (1.76, 20), (2.0, 10), (2.3, 4), (2.75, 0), (E, 0)], twist=[(0, 0), (.3, -.14), (1.6, -.2), (2.15, 0), (E, 0)], splay=[(0, 0), (.6, 4), (1.75, 4), (2.4, 0), (E, 0)], g=[(0, 'A'), (.4, 1.2), (.8, 2.4), (1.25, 2.2), (1.55, 1.3), (1.92, 1.7), (2.25, 1), (E, 'B')], speed=[(0, 'A'), (.9, 17), (1.9, 6), (E, 'B')], rate=[(0, 0), (.42, 0), (.56, 1.0), (1.1, 1.0), (1.3, 1.1), (1.44, 1.25), (1.56, 1.7), (1.74, 1.7), (1.88, 0), (E, 0)], force=[(0, 0), (.30, 0), (.54, 1.12), (1.1, 1.12), (1.48, .80), (1.78, .58), (2.04, 0), (E, 0)],
        gn=[(0, 0), (.70, 0), (1.35, 1), (E, 1)], gt=[(0, 0), (.62, 0), (1.15, 1), (E, 1)], plus=dict(mouth=lambda T: np.c_[0 * T, on(T)]), gf=1., on_l=[(0, 0), (V_ + .20, 0), (L + .05, 1), (E, 1)], on_r=[(0, 0), (V_ + .32, 0), (R_ + .05, 1), (E, 1)], hand_l=[(V_ + .06, L, *hl, 4.1), ], hand_r=[(V_ + .18, R_, *hr, 3.6)], elbow_l=[(0, 'A'), (L, .9, 1.9, -.2), (R_ + .15, 1.3, 1.6, -.5), (3.4, 'B'), (E, 'B')], elbow_r=[(0, 'A'), (R_, .9, 1.9, -.2), (R_ + .2, 1.3, 1.6, -.5), (3.5, 'B'), (E, 'B')],
        neck=[(0, N['watch']), (2.40, N['watch']), (3.00, N['low']), (3.55, N['watch']), (E, 'B')], mouth=[(0, 0, 5.2, 7.2), (1.0, 0, 5.2, 7.2), (U, 0, 5.3, 6.9), (2.1, .1, 4.5, 7.3), (2.56, .1, 3.5, 7.7), (3.06, .2, 1.72, 8.2), (3.55, .1, 2.95, 7.9), (3.95, -.1, 2.72, 7.95), (4.5, -.1, 3.15, 7.9), (E, 'B')], look=[(0, -20, 0, 0), (1.9, -18, 0, 0), (2.75, -13, 0, 2), (3.08, -17, 2, 4), (3.6, -10, 3, 0), (E, 'B')], jaw=[(0, 'A'), (.7, 9), (1.5, 20), (2.5, 24), (3.0, 8), (3.45, 20), (4.2, 8), (E, 'B')], lids=[(0, 0), (R_ - .02, 0), (R_ + .06, .8), (R_ + .34, 0), (E, 'B')], breath=[(0, 0), (1.9, 1.), (R_ + .12, -1.3), (3.6, 1.7), (4.4, -.3), (E, 'B')], tail=[(0, TAILS['down']), (.9, TAILS['slack']), (1.3, TAILS['swung']), (V_, TAILS['swung']), (V_ + .32, TAILS['sinks']), (2.75, TAILS['high']), (3.15, TAILS['high']), (3.62, TAILS['prop']), (3.98, TAILS['down']), (E, 'B')], sway=[(0, 0), (2.0, .6), (2.8, -2.0), (3.6, 1.8), (4.3, -.8), (E, 'B')], fling=[(0, 0), (U, 0), (U + .3, 7), (2.8, -7), (3.6, 4), (4.2, -2), (E, 0)],
        fan_l=[(0, 6, 1.2), (1.93, 56, 1.2), (2.26, 48, 1.2), (L, 13, 1.40), (L + .30, -6, 1.06), (L + .72, 8, 1.28), (L + 1.15, 1, 1.12), (E, 'B')], fan_r=[(0, 6, 1.2), (2.05, 40, 1.2), (2.42, 38, 1.2), (R_, 13, 1.40), (R_ + .30, -6, 1.06), (R_ + .74, 8, 1.28), (R_ + 1.2, 1, 1.12), (E, 'B')], stamps=[(U + .02, 1, .8), (V_ + .02, -1, 1.1), (L, 1, .9), (R_, -1, 1.1)]))


def moves():
    """How far she can go on her feet: the weight over one leg, over the other; narrow, one foot before the other; then wide apart, deep down and braced; and up again."""
    E = 15.; N = NECKS
    l = stepping([(4.66, 5.36, .62, -1.25, .08, 10, 4), (7.40, 8.15, 2.20, -1.25, .10, 18, 20), (12.15, 12.90, *STOOD[:2], .10, STOOD[2], 8)], STOOD[2], 8, E); q = stepping([(3.80, 4.52, -.60, -2.15, .08, 20, 4), (8.45, 9.20, -2.25, -2.05, .10, 24, 22), (13.00, 13.75, *STOOD[3:5], .10, STOOD[5], 8)], STOOD[5], 14, E)
    return ('gray_stand', 'gray_stand', E, dict(fits=1., high=[(0, 'A'), (1.2, HIGH - .05), (2.4, HIGH - .02), (4.2, HIGH + .02), (6.4, HIGH + .10), (7.8, HIGH), (8.8, HIGH - .14), *up_([(9.4, 3.10), (10.2, 2.78), (11.3, 2.80), (12.2, 3.2)]), (13.4, HIGH - .06), (E, 'B')], pitch=[(0, 'A'), (6.4, PITCH), (9.4, -4.5), (10.2, -2.), (11.4, -2.), (13., PITCH), (E, 'B')], side=[(0, 'A'), (.9, .42), (1.7, .46), (2.8, -.44), (3.6, -.46), (3.98, .38), (4.55, .30), (4.85, -.30), (5.4, -.05), (7.2, -.05), (7.6, -.32), (8.25, .10), (8.75, .20), (9.4, 0), (12.0, 0), (12.4, -.34), (13.0, 0.), (13.25, .32), (13.9, 0), (E, 'B')], roll=[(0, 'A'), (1.4, -2), (3.2, 2), (4.3, -1.5), (5.0, 1.5), (6, 0), (7.8, 2), (8.8, -2), (9.6, 0), (12.6, 1.5), (13.4, -1.5), (14.2, 0), (E, 'B')], yaw=[(0, 'A'), (1.4, -3), (3.2, 3), (4.4, -2), (5.4, 0), (E, 'B')], ahead=[(0, 'A'), (6.4, .62), (8.6, .85), (10.1, .35), (11.4, .35), (13., .6), (E, 'B')],
        hip=[(0, 'A'), (.9, 9, -4, 0), (1.7, 10, -4, 0), (2.8, -9, 4, 0), (3.6, -10, 4, 0), (4.1, 8, -3, 0), (4.6, 5, 0, 0), (5.0, -8, 3, 0), (5.6, 0, 0, 2), (7.2, 0, 0, 2), (7.75, -5, 2, 0), (8.3, 0, 0, 0), (8.75, 2, -2, 0), (9.5, 0, 0, -3), (10.1, 0, 0, -6), (11.4, 0, 0, -5), (12.55, -5, 2, 0), (13.35, 5, -2, 0), (14.2, 0, 0, 0), (E, 'B')], knee_l=[(0, 'A'), (4.8, .45), (5.4, .20), (7.5, .20), (8.3, .75), (10.1, 1.05), (11.5, 1.05), (13.0, 'B'), (E, 'B')], knee_r=[(0, 'A'), (4.0, .45), (4.6, .20), (8.5, .20), (9.2, .75), (10.1, 1.05), (11.5, 1.05), (13.7, 'B'), (E, 'B')], **{f'{k}_l': v for k, v in l.items()}, **{f'{k}_r': v for k, v in q.items()},
        hand_l=[(8.95, 9.4, 5.5, 4.55, .5), (13.5, 13.95, 'B', .5)], hand_r=[(9.5, 9.95, -5.5, 4.2, .5), (14.05, 14.5, 'B', .5)], neck=[(0, 'A'), (8.4, N['watch']), (10.2, N['low']), (11.4, N['low']), (12.8, N['watch']), (E, 'B')], mouth=[(0, 'A'), (8.4, 0, 3.0, 7.9), (10.2, .2, 1.8, 8.3), (11.4, -.3, 1.8, 8.3), (12.8, 0, 2.9, 7.9), (E, 'B')], tail=[(0, 'A'), (8.6, TAILS['rest']), (10.2, TAILS['high']), (11.6, TAILS['high']), (13.4, TAILS['rest']), (E, 'B')], sway=[(0, 'A'), (1.4, 2.2), (3.2, -2.2), (5, .6), (7.8, -1.8), (8.9, 1.8), (10.4, 0), (12.6, -1.6), (13.5, 1.6), (E, 'B')], fling=[(0, 0), (1.3, 5), (3.1, -5), (4.2, 4), (5.0, -4), (6, 0), (7.8, -5), (8.9, 5), (10, 0), (12.6, -4), (13.4, 4), (E, 0)], stamps=[(8.15, 1, .5), (9.15, -1, .6), (9.4, 1, .6), (9.95, -1, .6)]))


# ---------------------------------------------------------------------------------------------- the landing of the blow, in her own crater: its floor is so deep that lying there only her head is seen. So she stands on its walls, legs wide apart, claws in the slope, the hands on the edge, the wings half open on them; when the smoke opens the shape is there, low and broad, and the head comes up last
EDGE = 4.3, 6.3, -4.4, 6.0                                                                  # where her hands take hold of the crater's edge: so far ahead that the folded outer wings stand beside her back; wider apart they cross over it. Her haunches sink (the nose comes up 9 degrees): the floor is flat and deep under them, or her legs would not reach it
WIDE = 2.20, -2.15, -2.45, -1.50                                                            # where the left ball and the right one stand: across, along
def steep_at(x, z): d = .25; return float(np.degrees(np.arctan2(storm.bowl(A(x), A(z - d)) - storm.bowl(A(x), A(z + d)), 2 * d)))
SL, SR = steep_at(*WIDE[:2]), steep_at(*WIDE[2:])


LOWER = float(os.environ.get('LOWHEAD') or 0)                                             # metres her head lies lower over her crater than it was: only to be compared
low = lambda a, b: b if LOWER else a


def braced(u, P=5.2, b=None, x=None):
    """Over her crater: she breathes deep and hard, the weight goes from one leg to the other, the claws take hold again, the head hangs low between the shoulders and looks for them."""
    b = breaths(u, P, 2, skew=.12) if b is None else b; x = cyc(u, P, (.4, .5), (1.7, 1.), (3.0, -.6), (4.4, -1.), soft=.12) if x is None else x; o = 0 * u; toe = lambda sl, w: np.stack([sl - 2 + o, sl + 1 + w, sl + 7 + 2 * w, -sl + 6 + 2 * w], 1)
    return dict(tall=1., high=4.50 + legshape.RISE + .13 * b, pitch=9. + 1.6 * b, roll=1.6 * x, yaw=-1.5 * x, side=.20 * x, ahead=.30 + .04 * b, breath=1.7 * b, hip=np.stack([-6. * x, 2. * x, 1. * b], 1), foot_l=(*WIDE[:2], 0.), foot_r=(*WIDE[2:], 0.), slant_l=SL, slant_r=SR, heel_l=26 - 4 * x, heel_r=32 + 4 * x, toe_l=toe(SL, x), toe_r=toe(SR, -x), point_l=16., point_r=20., knee_l=1.0, knee_r=1.05,
                hand_l=(*EDGE[:2], 0.), hand_r=(*EDGE[2:], 0.), elbow_l=(.9, 2., -1.), elbow_r=(.9, 2., -1.), fan_l=np.stack([20 + 3 * b, 1.55 + o], 1), fan_r=np.stack([20 + 3 * b, 1.55 + o], 1), tuck=.8, neck=NECKS[low('watch', 'stand')], mouth=np.stack([.9 * x, ROOT + 2.35 - LOWER + .12 * b, low(8.1, 8.3) - .1 * x * x], 1), look=np.stack([low(-12, -5) + 2 * b, 13 * x, 4 * x], 1), jaw=9 + 9 * b, throat=.2 * b, tail=TAILS['pit'], sway=1.8 * x, wind=.8)


HITS_R, LATER = .53, .07                                                                     # seconds: her right side strikes, the left in the picture; the other comes so much later in the air, which makes .12 s when the hands meet the edge


def blow():
    """The clip of the blow as it was up to the moment she strikes (it hangs on the fall); from there on new."""
    E = 3.3; N = NECKS; K = dict(S.LINKS['bomb_land'][3]); cut = lambda k, t: [x for x in K[k] if x[0] <= t]; toe = lambda t, sl: [(0, 'A'), (t - .24, *CLOSED), (t - .06, *OPEN_), (t + .03, sl - 6, sl, sl + 8, -sl + 6), (t + .3, sl - 1, sl + 2, sl + 10, -sl + 8), (E, 'B')]
    K.update(tall=1., follow=0., air=[(0, 1), (.42, 1), (.60, 0), (E, 0)], high=cut('high', .50) + [(.60, 2.95), (.68, 2.60), (.92, 3.05), (1.12, 2.86), *up_([(1.55, 3.6), (2.05, 4.43), (2.45, 4.62), (E, 'B')])], pitch=[k for k in storm.NOSE if k[0] <= .78] + [(.95, -10), (1.3, -9), (1.7, -1), (2.2, 8), (2.6, 10), (E, 'B')], roll=[(0, 0), (.44, 0), (.56, 6), (.69, 13), (.86, -8), (1.06, 1), (1.45, -5), (1.85, 5), (2.4, 0), (E, 'B')], yaw=[(0, 0), (.50, 0), (.68, -6), (.90, 4), (1.2, 2), (1.7, -3), (E, 'B')], side=[(0, 0), (.5, 0), (.68, -.35), (.88, .22), (1.45, -.3), (1.9, .3), (2.4, 0), (E, 'B')], ahead=[(0, 0), (.45, 0), (.62, .55), (.9, .25), (1.6, .25), (E, 'B')],
        hip=[(0, 0., 0., 0.), (.4, 0., 0., 10.), (.58, -8., -5., 10.), (.76, 9., 5., 0.), (1.1, 2., 0., -8.), (1.5, 7., 2., -4.), (1.9, -7., -2., 0.), (2.5, 2., 0., 1.), (E, 'B')], hung_l=[(0, 1), (.50, 1), (.62, 0), (E, 0)], hung_r=[(0, 1), (.54, 1), (.70, 0), (E, 0)], trail_l=hangs((0, 'A'), (.22, .1, -1.07, -1.4), (.42, .7, -2.12, -.40), (.57, 1.3, -2.5, .0), (E, 1.3, -1.9, .1)), trail_r=hangs((0, 'A'), (.30, .1, -1.2, -1.55), (.54, .8, -1.9, -.30), (.70, 1.5, -1.95, .2), (E, 1.5, -1.7, .4)),
        foot_l=['way', (.30, 1.9, -3.0, 6.), (.46, 2.2, -2.7, 4.4), (.54, 2.2, -2.4, 2.2), (.61, *WIDE[:2], 0.), (.72, *WIDE[:2], -.3), (E, *WIDE[:2], -.3)], foot_r=['way', (.40, -2.0, -2.6, 2.6), (.60, -2.5, -2.2, 1.2), (.71, *WIDE[2:], 0.), (.82, *WIDE[2:], -.3), (E, *WIDE[2:], -.3)], slant_l=SL, slant_r=SR, heel_l=[(0, 'A'), (.26, 88), (.54, 10), (.64, 18), (.9, 36), (1.7, 30), (E, 'B')], heel_r=[(0, 'A'), (.38, 92), (.64, 14), (.75, 20), (1.05, 28), (1.8, 32), (E, 'B')], toe_l=toe(.61, SL), toe_r=toe(.71, SR), grip_l=[(0, 1), (.33, 1), (.55, 0), (E, 0)], grip_r=[(0, 1), (.47, 1), (.65, 0), (E, 0)], point_l=[(0, 'A'), (.26, 5), (.54, 16), (E, 'B')], point_r=[(0, 'A'), (.38, 7), (.64, 20), (E, 'B')], knee_l=[(0, 'A'), (.5, .8), (.8, 1.2), (E, 'B')], knee_r=[(0, 'A'), (.64, .8), (.95, 1.2), (E, 'B')],
        legs=[(.30, 'trail', .1)], jaw=cut('jaw', .84) + [(1.1, 5), (2.2, 6), (2.7, 24), (E, 'B')], throat=cut('throat', .6) + [(E, 'B')], lids=[(0, 0), (.50, 0), (.60, 1), (1.9, 1), (2.15, .3), (2.35, 0), (E, 'B')], breath=[(0, 0), (.56, -1.8), (1.5, 1.8), (2.3, -.2), (E, 'B')], buffet=cut('buffet', .60) + [(E, 0)], tuck=[(0, 'A'), (.02, S.clips.TUCK), (.17, -.05), (1.02, .02), (1.5, .35), (2.0, .7), (E, 'B')], close=cut('close', .12) + [(E, 0)], early=cut('early', .6) + [(E, 0)], lift=cut('lift', 1.15) + [(1.7, 0), (E, 0)], fore_up=cut('fore_up', 1.2) + [(1.8, 0), (E, 0)], sweep=cut('sweep', 1.2) + [(1.9, 0), (E, 0)], twist=cut('twist', .62) + [(E, 0)], splay=cut('splay', 1.1) + [(1.7, 0), (E, 0)], g=cut('g', .64) + [(E, 'B')], speed=cut('speed', .62) + [(E, 'B')],
        gn=[(0, 0), (.30, 0), (.50, 1), (E, 1)], gt=[(0, 0), (.42, 0), (.60, 1), (E, 1)], gf=1., on_l=[(0, 0), (1.15, 0), (1.55, 1), (E, 1)], on_r=[(0, 0), (1.45, 0), (1.88, 1), (E, 1)], hand_l=['way', (.60, 8.4, 5.4, .2), (1.10, 8.1, 5.4, .2), (1.28, 7.0, 5.9, .7), (1.45, 5.2, 6.3, .6), (1.58, *EDGE[:2], 0.), (1.68, *EDGE[:2], -.5), (E, *EDGE[:2], -.5)], hand_r=['way', (.60, -8.4, 5.2, .2), (1.40, -8.1, 5.2, .2), (1.60, -7.0, 5.6, .7), (1.78, -5.3, 6.0, .6), (1.92, *EDGE[2:], 0.), (2.02, *EDGE[2:], -.5), (E, *EDGE[2:], -.5)], elbow_l=[(0, 'A'), (1.2, 1.4, 1.4, -1.8), (1.6, .9, 2., -1.), (E, 'B')], elbow_r=[(0, 'A'), (1.5, 1.4, 1.4, -1.8), (1.95, .9, 2., -1.), (E, 'B')],
        neck=[(0, N['up']), (.56, N['up']), (.70, N['flat']), (.84, N['reach']), (1.02, N['edge']), (2.0, N['edge']), (2.75, N[low('watch', 'stand')]), (E, 'B')], mouth=[(0, 0, ROOT + 3., 8.), (.44, 0, ROOT + 3.1, 8.1), (.56, 0, ROOT + 2.5, 8.6), (.72, 0, ROOT + .30, 9.1), (.78, 0, ROOT + .28, 9.1), (.92, .1, ROOT + 1.05, 8.8), (1.08, .3, ROOT + .30, 8.8), (1.95, .3, ROOT + .34, 8.7), *low([(2.5, .1, ROOT + 1.5, 8.4), (2.95, 0, ROOT + 2.6, 8.0)], [(2.5, .1, ROOT + .80, 8.55), (2.95, 0, ROOT + 2.55 - LOWER, 8.25)]), (E, 'B')], look=[(0, -10, 0, 0), (.30, -6, 0, 0), (.48, 10, 0, 0), (.60, 8, 0, 0), (.72, -8, 0, 0), (.90, 2, 3, 5), (1.08, -9, 6, 8), (1.95, -10, 5, 7), *low([(2.5, -20, 2, 2), (2.95, -9, 0, 0)], [(2.5, -13, 2, 2), (2.95, -3, 0, 0)]), (E, 'B')], tail=[(0, TAILS['pit']), (.58, TAILS['pit']), (.76, TAILS['drop']), (1.6, TAILS['drop']), (E, 'B')], sway=[(0, 0), (.6, 0), (.95, 2.6), (1.7, 1.2), (E, 'B')], fan_l=[(0, 2, 1.4), (1.3, 0, 1.4), (1.6, 26, 1.6), (E, 'B')], fan_r=[(0, 2, 1.4), (1.6, 0, 1.4), (1.94, 26, 1.6), (E, 'B')], stamps=[(HITS_R, -1, 1.7), (HITS_R + LATER, 1, 1.3), (1.58, 1, .7), (1.92, -1, .7)], snaps=(.75,), after={1: [(0, 0), (.22, 0), (.54, LATER), (.90, LATER), (1.2, 0)]}, hold=[(0, 'dive'), (.17, 'roar', .28)])
    return ('gray_bomb', 'gray_braced', E, K)


def _falls(s): P, N = storm.falls(A([float(s)])); return 0., float(P[0, 0]) - ROOT, float(P[0, 1]), float(N[0]), 0.
S.STATES['gray_braced'] = (braced, 5.2); S.GROUNDS.update(gray_blow=storm.bowl, gray_braced=storm.bowl); S.LINKS['gray_blow'] = blow()
S.LINKS.update(gray_land=landing(), gray_moves=moves()); S.STATES['gray_turn'] = (turn, 2 * STRIDE)
def _comes(s): P, N = comes_in(np.arange(-1., 8., 1 / HZ)); i = int(np.clip(round((s + 1.) * HZ), 0, len(P) - 1)); return 0., float(P[i, 0]), float(P[i, 1]), float(N[i]), 0.
WAYS = dict(gray_strike=lambda s: (0., 6., 0., 0., 0.), gray_bomb=lambda s: (0., 6., 0., 0., 0.), gray_walk=lambda s: (0., 0., WALKS * s, 0., 0.), gray_stand=lambda s: (0.,) * 5, gray_moves=lambda s: (0.,) * 5, gray_blow=_falls, gray_braced=lambda s: (0., -ROOT, 0., 0., 0.), gray_turn=lambda s: (0., 0., 0., 0., S.TURNS * s), gray_land=_comes)                                  # how the mod carries her over the ground: to the left, up, ahead, nose up, heading to the left
def way(n, s):
    """The same for every clip of the mod's: what it says itself."""
    if n in WAYS: return WAYS[n](s)
    if n not in CARRIED: t = np.arange(-1., 16., 1 / 60); CARRIED[n] = t, *S.carried(n, np.maximum(t, -.99))      # over the whole clip: her nose follows with a speed of its own
    t, P, N = CARRIED[n]; x, z, h = S.roams(n, A([float(s)]))[0]; at = lambda v: float(np.interp(s, t, v)); return float(x), at(P[:, 0]), float(z + at(P[:, 1])), at(N), float(h)


CARRIED = {}


BREAKS = dict(gray_blow=BLOW, gray_braced=-1.)                                                 # the second from which the ground has her crater

def tells(W, names):
    """How far each leg was stretched and folded, and where a clip jerks most."""
    from flight import FPS
    for s, x in ((1, 'left'), (-1, 'right')):
        t = np.array(S.REACH.get(s, [(0,) * 10])); a, b = t[t[:, 1].argmin()], t[t[:, 1].argmax()]; print(f'{names[-1]} {x} leg {a[1]:.2f} to {b[1]:.2f} of thigh and shin; shortest at {a[0]:.2f} s: hip, heel, ball {np.round(a[2:5], 2)} m up, heel {a[5]:.0f}, toes {np.round(a[6:])}; longest at {b[0]:.2f} s')
    for n in names:
        Q = np.load(f'{W}/{n}.npz')['Q'].astype(float); v = np.degrees(2 * np.arccos(np.clip(np.abs((Q[1:] * Q[:-1]).sum(2)), 0, 1))); j = np.abs(np.diff(v, axis=0)); top = sorted(((j[:, i].max(), S.r.names[i], j[:, i].argmax() / FPS, v[:, i].max()) for i in range(j.shape[1]) if not S.r.names[i].startswith(('wing_skin', 'eyelid', 'lip'))), reverse=True)[:7]; print(f'{n} jerks: ' + '; '.join(f'{b} {a:.0f} at {t:.2f} s (fastest {m * FPS:.0f} a second)' for a, b, t, m in top))


if __name__ == '__main__': S.make(sys.argv[1], sys.argv[2:]); tells(sys.argv[1], sys.argv[2:])
