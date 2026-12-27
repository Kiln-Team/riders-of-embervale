# SPDX-License-Identifier: MIT
"""python3 hind.py: models/pegasus-hind-clips.glb, the hind legs of the flight, as clips of their own: sixteen joints of the legs and the cloth over the thighs, nothing else; and models/pegasus-hind.json, which says where the graph puts them. python3 hind.py numbers: that alone.
The clips of the flight (models/pegasus-air-clips.glb) are finished and stay as they are, legs and all. The graph lays these over them (art/anim/turn_graph.py), so wings, trunk, neck, head and rider are untouched, and without the layer the pegasus flies as it did.

A look says what the horse wants of its thighs, stifles and pasterns; what the hoof then does comes from weight. Each part of a leg hangs from the one above it by a damped spring and is thrown by it: the thigh goes first, the shank is late, the cannon later, the pastern
later still, and the hoof flicks last. The hips are where the finished clip has them, frame by frame. A loop is some rounds of its look's loop long, so its beats stay with the wings and nobody sees it begin again; it is run until it repeats.

Degrees in the plane of the pelvis, forward is +: a thigh from straight down, s bend of the stifle (the hock bends with it, as a horse's tendons make it), h what the hock does besides, c how far the pastern is folded back, k the hoof on it; o the whole leg outward, x to the animal's left."""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]; sys.dont_write_bytecode = True
import fly
import follow
import link
import stroke
import swoop
from look import glbz

R, D, S, bump, mix, FPS, TAU = fly.R, dict, fly.R.smooth, fly.R.bump, fly.mix, fly.FPS, 2 * math.pi
KEYS, PARTS = ('lh', 'rh'), ('a', 's', 'h', 'c', 'k', 'o', 'x')
LEGS = [f'{j}_{s}{t}' for s in 'LR' for j, t in (('thigh', ''), ('thigh', '_001'), ('lower_leg', ''), ('lower_leg', '_001'), ('hind_foot', ''), ('hind_foot', '_001'), ('r_toe', ''), ('r_hoof', ''))]
JOINTS = [*LEGS, 'skirt_rl', 'skirt_rr']
TWICE = dict(surge_again='surge_up', hit_air_again='hit_air')        # as in write_clips.py: another state with the very same clips
LATE = dict(turn=dict(spring=4.6, damping=.22, behind=.05), climb=dict(spring=4.6, damping=.30, behind=.03))     # the numbers legs_turn and legs_climb: after the body's by a spring, and behind by so many seconds of its going over (hind_film.Late, src/HindLegs.cs)
UP = dict(spring=2.6, damping=1., over=.35)                        # out of a dive, while legs_climb is below 0 and on its way up, another spring: slower, and without a swing past it. Over the last `over` below level it goes back into the one above
FADE = dict(brake=1.2)                                             # seconds into a look, where the legs take longer than the body (flight.json): a dive that ends in the brake would throw them forward
FAR = 1.25                                                         # the places on `turn` and `climb` lie further out than any flight asks for, so that legs that come late can swing past it


# ------------------------------------------------------------------------------------------------------------------------- what the horse wants
def leg(a, s, c, o=0., h=0., k=0., x=0.):
    return D(a=a, s=s, c=c, o=o, h=h, k=k, x=x)


def more(leg, /, **kw):
    for c, v in kw.items():
        leg[c] += v
    return leg


def both(A, B, w):
    return [fly.blend(p, q, w) for p, q in zip(A, B)]


def cycle(rows, tones=7):
    return stroke.Wave(rows, tones)


def step(d):
    """One push of a leg, over a cycle that begins as it drives back and is over with that at d: gathered under the belly, back against the air and straight, folded behind, and slowly forward again."""
    e = 1 - d
    return D(a=cycle({0: 1., .5 * d: .12, d: -1., d + .13 * e: -.88, d + .50 * e: .08, d + .84 * e: .92}), s=cycle({0: .55, .55 * d: -.55, d: -1., d + .16 * e: -.35, d + .42 * e: .92, d + .66 * e: 1.}),
             c=cycle({0: .10, .45 * d: -1., d: -.35, d + .20 * e: .95, d + .46 * e: .80, d + .80 * e: .25}))


SLOW, QUICK, TREAD = step(.24), step(.38), step(.42)               # one after the other over two beats; both on every beat; treading on the spot
DRIVE = .29                                                        # where in a beat the push begins: with the wings, which turn at the top at .275


def push(way, x, a, A, s, B, c, C, **rest):
    """Leg in the cycle `way` at x: middle and swing of each."""
    x %= 1; return leg(a + A * way['a'](x), s + B * way['s'](x), c + C * way['c'](x), **rest)


def swell(n, rows):
    """Not every push is as hard as the last: a factor that goes softly from one to the next and round again."""
    i = int(math.floor(n)); f = n - i; return mix(rows[i % len(rows)], rows[(i + 1) % len(rows)], S(f, .55, 1.))


def bank(q, u, share=1., mid=(40., 40.)):
    """The leg on the inside of a turn is drawn up; the outer one reaches out and down, clear of the tail, which swings to the same side; the weight of both hangs to the outside. What they do besides goes on. u < 0: to the left. mid: about how far each stifle is bent in this look: one that is folded already folds less."""
    a = abs(u) * share
    if a > 0:
        i, o = (0, 1) if u < 0 else (1, 0); f, g = 1 - .62 * min(max(mid[i], 0.) / 75., 1.), min(max(mid[o], 0.) / 45., 1.)
        more(q[i], a=(5. + 9. * f) * a, s=46. * f * a, c=22. * f * a, o=-4.5 * a); more(q[o], a=11. * a, s=-15. * g * a, c=-10. * g * a, o=9.5 * a)
    return q


def glide(t, u, v, T=16.):
    """Loose. One leg trails long, the other is half drawn up, and now and then they change places, one after the other; between that a small paddle, a kick, a shift of the weight, each once in sixteen seconds. It begins anew with every glide, so something happens early."""
    up, down = max(v, 0.), max(-v, 0.); t %= T; calm = 1 - .62 * down; q = []
    at = lambda a, b, c, d: (S(t, a, b) - S(t, c, d)); far = [1 - .86 * at(3.3, 4.9, 10.9, 12.6), .10 + .86 * at(4.1, 5.8, 11.9, 13.5)]; far = [mix(w, 1. if (u < 0) == (i == 1) else 0., min(.85 * abs(u), 1.)) for i, w in enumerate(far)] if u else far      # in a turn it is the inner one that is drawn up
    for i, w in enumerate(far):
        w1, w2, w3 = (fly.wander(T, 211 + 10 * i + j, tones) for j, tones in enumerate(((2, 3, 5), (3, 4, 7), (5, 7, 11))))
        p = fly.blend(leg(-9., 68., 50., o=.4), leg(-27., 27., 27., o=1.4), w); p = fly.blend(p, leg(-4. - 14. * w, 60. - 20. * w, 40.), .85 * up); p = fly.blend(p, leg(-39. - 3 * w, 34. - 8 * w, 53., o=-2.6), .92 * down)
        more(p, a=(3.4 * w1(t)) * calm, s=(6.5 * w1(t - .22) + 3.5 * w2(t)) * calm, c=(6. * w2(t - .15) + 3. * w3(t)) * calm, o=1.3 * w2(t + 2.) * calm)
        beat, much = TAU * (6, 5)[i] / T, (1 + .55 * abs(u) + .25 * w2(t + 5.)) * calm; y = lambda late: math.sin(beat * (t - late) + (0., 2.1)[i])          # and they hang there and swing, each in its own time: never quite still, and more in a turn, where they help to steer
        q.append(more(p, a=5.2 * much * y(0.), s=(22. + 2. * w) * much * y(.30), c=15. * much * y(.62), o=3.6 * much * y(1.1)))
    b = lambda x, l=.9: bump(t, x, x + .36 * l, x + .46 * l, x + l)          # the small things: a paddle of the drawn leg, a kick of the trailing one, a paddle again when they have changed, a shift of both
    k = 1 - .8 * down; more(q[1], a=14. * k * b(1.3, 1.0), s=(16. * b(1.15, .9) - 26. * b(1.75, .8)) * k, c=(8. * b(1.2) - 21. * b(1.8, .7)) * k)
    more(q[1], a=(10. * b(8.25, .7) - 10. * b(8.68, .55)) * k, s=(44. * b(8.20, .62) - 17. * b(8.67, .5)) * k, c=(14. * b(8.2, .6) - 22. * b(8.65, .5)) * k); more(q[0], a=12. * k * b(6.5, 1.1), s=(13. * b(6.3, 1.) - 22. * b(7.0, .8)) * k, c=-14. * k * b(7.1, .7))
    more(q[0], a=6. * k * b(9.8, 1.1), o=3.5 * b(9.8, 1.2), s=9. * k * b(9.7)); more(q[1], a=5. * k * b(10.05, 1.1), o=2.5 * b(10.05, 1.2)); more(q[0], a=(9. * b(14.0, .7) - 8. * b(14.42, .55)) * k, s=(28. * b(13.95, .62) - 12. * b(14.4, .5)) * k, c=(12. * b(13.95, .6) - 18. * b(14.4, .5)) * k)
    if up:                                                         # up on what speed is left: they work a little, one after the other
        for i, p in enumerate(q):
            z = push(SLOW, t / 2. - .5 * i, 0., 9., 0., 12., 0., 10.); more(p, **{c: up * z[c] for c in 'asc'})
    return bank(q, u, 1 - .25 * down, [56. - 39. * w for w in far])


def flap(n, u, v):
    """n: beats. On each stroke of the wings one hind leg pushes, the left one, then the right one. Level it is a light paddle; uphill they work, hocks bent, and the steeper the heavier."""
    up, down = max(v, 0.), max(-v, 0.); q = []; hard = swell(n / 2, (1., .62, .84)) if up == 0 else mix(swell(n / 2, (1., .62, .84)), swell(n / 2, (1., .88, .95)), up)
    for i in (0, 1):
        g = hard * (1.04 if i else .96); inner = 1 - .12 * abs(u) * ((u < 0) == (i == 0)); x = (n - DRIVE - i) / 2
        L = [mix(mix(l, c, up), d, down) for l, c, d in ((-21. + 3 * i, -8., -37.), (14., 27., 3.5), (42. + 4 * i, 45., 30.), (32., 36., 6.), (33. + 4 * i, 33., 49.), (24., 27., 6.))]
        q.append(push(SLOW, x, L[0], L[1] * g * inner, L[2], L[3] * g * inner, L[4], L[5] * g, o=.8 - 2. * down))
    return bank(q, u, 1., [L[2]] * 2)


def hard(n, u, v):
    """The boost, as long as it is held: on every stroke of the wings both hind legs gather and push, as in a gallop, nearly together. The one that leads changes, and none is as hard as the first one was (thrust)."""
    up, down = max(v, 0.), max(-v, 0.); q = []; g = swell(n, (1.12, .78, .92, .72, .96, .84, .76, .90)); lead = .055 * math.cos(TAU * n / 8 + .5)
    for i, side in enumerate((1, -1)):
        inner = 1 - .15 * abs(u) * ((u < 0) == (i == 0)); x = n - DRIVE - side * (lead + .055 * up)
        L = [mix(mix(l, c, up), d, down) for l, c, d in ((-15. - i, -10., -34.), (24., 27., 9.), (37., 40., 32.), (25., 28., 10.), (32., 32., 46.), (26., 28., 10.))]
        q.append(push(QUICK, x, L[0], L[1] * g * inner, L[2], L[3] * g * inner, L[4], L[5] * g, o=.6 - 2.4 * down))
    return bank(q, u, 1., [L[2]] * 2)


def hover(n, u, v):
    """Held up by the wings, and the legs hang from it: together, bent and loose. Each stroke lifts the body off them, so they lengthen a little and fold again as it sinks; the right one hangs a little higher and answers a little later. They never step, neither with the wings nor with
    a turn on the spot, which a rider does all the time while looking around: there both swing to the same side, late, as they hang plumb. (Until 12-23 they trod the air one after the other, and it looked like a horse jogging.) n: beats, ten to a round."""
    up, down = max(v, 0.), max(-v, 0.); g = swell(n, (1., .82, .95, .76, .90)) * (1 + .25 * up - .2 * down); q = []
    for i in (0, 1):
        w1, w2 = (fly.wander(10., 361 + 10 * i + j, tones) for j, tones in enumerate(((1, 2), (1, 2, 3)))); y = lambda late: math.sin(TAU * (n - DRIVE - .10 * i - late))
        a, s, c = (mix(mix(l, x, up), d, down) for l, x, d in ((-10. + 5 * i, -14. + 5 * i, 0. + 3 * i), (45. + 13 * i, 39. + 12 * i, 31. + 9 * i), (35. + 8 * i, 41. + 7 * i, 22. + 5 * i)))
        q.append(leg(a - 1.8 * g * y(0.) + 2. * w1(n), s - 6.5 * g * y(.05) + 4. * w2(n), c - 6.5 * g * y(.13) + 4. * w1(n - .4), o=1.8 + 1.2 * w2(n + 3.), h=-4., x=-7. * u))
    return q


def brake(n, u, v):
    """Reined in: both are braced ahead of it, hocks under, and give with every stroke of the wings, together; the wind shakes the hooves. It ends in the hover, so a turn moves them as little against each other as there."""
    q = []; w = [fly.wander(6., 341 + i, (4, 5, 7)) for i in (0, 1)]; g = swell(n, (1., .7, .9, .8, 1., .75))
    for i in (0, 1):
        y = lambda late: math.sin(TAU * (n - DRIVE - .07 * i - late)); q.append(leg(10. - 3 * i + 4. * g * y(0.), 48. + 6 * i + 8. * g * y(.14), 12. + 4 * i + 7. * g * y(.28) + 4. * w[i](n), o=2.2, k=3. * w[1 - i](n + .3), x=-5. * u))
    return bank(q, u, .25, (48., 54.))


def stoop(t, u, v, T=4.8):
    """The fast dive: long, closed and quiet behind the body. Only the wind has them: the cannons give in gusts, the hooves tremble."""
    q = []
    for i in (0, 1):
        slow, gust, buzz, fine = (fly.wander(T, 401 + 10 * i + j, tones) for j, tones in enumerate(((1, 2, 3), (6, 9, 13), (34, 38, 43), (39, 45)))); deep = .8 + .4 * max(-v, 0.)
        q.append(leg(-50. + 2.5 * i + 1.6 * slow(t) + .8 * gust(t), 11. + 4 * i + 2.2 * slow(t - .3) + 1.6 * gust(t - .05), 56. + 3 * i + 3.4 * gust(t - .1) + 2.4 * deep * buzz(t), o=-4.6 + .7 * slow(t + 1.), h=1.6 * gust(t - .08) + .7 * deep * buzz(t + .3), k=4.6 * deep * fine(t)))
    return bank(q, u, .42, (11., 15.))


LOOPS = D(glide=(glide, 4), flap=(lambda t, u, v: flap(t / 1.05, u, v), 3), flap_hard=(lambda t, u, v: hard(t / .85, u, v), 4), hover=(lambda t, u, v: hover(t / .55, u, v), 5), brake=(lambda t, u, v: brake(t / .6, u, v), 3), stoop=(stoop, 2))   # look -> (what it wants at t, rounds of the finished loop in one of these)


def rows(t, base, late=0., **keys):
    """Through keys (seconds, value); None is what the look it comes from has at that time."""
    out = dict(base)
    for c, k in keys.items():
        out[c] = swoop.track([(a + late, base[c] if b is None else b) for a, b in k], t)
    return out


def thrust(t, u, A, late=0., most=1.):
    """The one great push. While the wings go up both hind legs gather, far under the belly; as they come down the legs drive back, straight to the last joint, and the hooves are flung up behind. The left one goes first by a hair. The wings press hardest at .38 + late."""
    q = [rows(t, p, late + .035 * i, a=[(-1, None), (-.02 - late, None), (.19, 25. * most - 4 * i), (.27, 21. * most - 4 * i), (.49, -48. + 3 * i), (.60, -49. + 3 * i), (.82, -30.), (3, -30.)], s=[(-1, None), (-.04 - late, None), (.17, 72. * most), (.27, 60. * most), (.44, 7.), (.54, 9.), (.74, 54.), (.92, 46.), (3, 46.)],
              c=[(-1, None), (-.01 - late, None), (.18, 54.), (.29, 6.), (.45, -12.), (.60, 48.), (.74, 58.), (.95, 38.), (3, 38.)], o=[(-1, None), (-.01 - late, None), (.2, -1.), (.5, 1.5), (3, 1.)]) for i, p in enumerate(A)]
    return bank(q, .6 * u) if u else q


def surge(t, u, v, a, b):
    """The strong beat upward, for a key."""
    return both(thrust(t, u, a(t)), b(t - .86), S(t, .70, 1.02))


def harder(t, u, v, a, b):
    """The first stroke of a boost, out of flapping: the great push, then those of hard()."""
    return both(thrust(t, u, a(t), .23), b(t - 1.035), S(t, .95, 1.22))


def tuck(t, u, v, a, b):
    """Into the fast dive: drawn up under the croup first, then both shoot out long behind it, and close."""
    q = [rows(t, p, .06 * i, a=[(-1, None), (.02, None), (.32, 3. - 3 * i), (.42, 1. - 3 * i), (.80, -54.), (.96, -51.), (3, -50.)], s=[(-1, None), (0, None), (.32, 80.), (.46, 72.), (.80, 4.), (1., 11.), (3, 11.)], c=[(-1, None), (.02, None), (.34, 64.), (.50, 50.), (.72, 34.), (.95, 58.), (3, 56.)],
              o=[(-1, None), (.1, None), (.4, 1.), (.85, -4.6), (3, -4.6)]) for i, p in enumerate(a(t))]
    return both(q, b(t - 1.), S(t, .82, 1.15))


def lets_down(far, near, t, begin, over, after=.12):
    """From one look into the next by their weight alone: they stay where they are until `begin`, then come down in `over` seconds, the right one `after` later, and never past the place they go to."""
    return [fly.blend(p, q, S(t - after * i, begin, begin + over)) for i, (p, q) in enumerate(zip(far, near))]


def unfurl(t, u, v, a, b):
    """The dive is caught. The wings hold and the body begins to come round; the hind legs stay long and closed behind it meanwhile, and only then are they let down, slowly, one a moment after the other, into the hang of the glide. Whoever dives on at once hardly moves them.
    (Until 12-23 they fell forward past the plumb line and braced: they kicked out too soon.)"""
    return lets_down(a(t), b(t - 1.25), t, .45, 1.45)


def rein_in(t, u, v, a, b):
    """Out of the glide against the air: they lag behind the body as it rears back, then come under it without haste, bent all the way, and brace."""
    return lets_down(a(t), b(t - 1.2), t, .22, 1.25, .08)


def hit_air(t, u, v, a, b):
    """A blow: each leg strikes out in its own moment, the left one back and out, the right one forward; they flail once more, are drawn in, and the wings beat on."""
    A = a(t); L = rows(t, A[0], a=[(-1, None), (-.03, None), (.14, -52.), (.22, -46.), (.46, 14.), (.66, -20.), (.92, -8.), (3, -8.)], s=[(-1, None), (-.03, None), (.15, 5.), (.30, 34.), (.44, 74.), (.62, 24.), (.86, 58.), (3, 50.)], c=[(-1, None), (0, None), (.14, -8.), (.27, 62.), (.46, 40.), (.62, 0.), (.88, 48.), (3, 40.)], o=[(-1, None), (-.03, None), (.14, 14.), (.44, -2.), (.66, 5.), (3, 1.)])
    B = rows(t, A[1], a=[(-1, None), (.02, None), (.21, 27.), (.29, 20.), (.52, -38.), (.76, 2.), (.98, -12.), (3, -12.)], s=[(-1, None), (.0, None), (.13, 70.), (.27, 24.), (.50, 20.), (.70, 72.), (.95, 44.), (3, 44.)], c=[(-1, None), (.02, None), (.15, 50.), (.26, -8.), (.52, 52.), (.70, 40.), (.92, 30.), (3, 36.)], o=[(-1, None), (.02, None), (.2, 9.), (.5, 0.), (.72, 7.), (3, 1.)])
    return both([L, B], b(t - 1.), S(t, .82, 1.15))


def roll(t, side, a):
    """Once round. Pulled in tight as it is thrown over; when they are let go the turn flings them out, and they swing on to the side it went as it stops. side: 1 to the right."""
    q = [rows(t, p, .05 * (i if side > 0 else 1 - i), a=[(-1, None), (0, None), (.24, 3.), (.44, 2.), (.72, -22.), (.86, -25.), (1.1, -18.), (3, -22.)], s=[(-1, None), (-.02, None), (.24, 90.), (.44, 86.), (.68, 7.), (.82, 12.), (1.08, 44.), (3, 36.)], c=[(-1, None), (0, None), (.26, 70.), (.46, 62.), (.68, -8.), (.84, 30.), (1.08, 48.), (3, 40.)],
              o=[(-1, None), (.0, None), (.25, -4.), (.46, -3.), (.72, 11.), (1., 3.), (3, 1.)], x=[(-1, 0.), (.0, 0.), (.12, -5. * side), (.34, -2. * side), (.74, 13. * side), (1.02, -4. * side), (1.3, 0.), (3, 0.)]) for i, p in enumerate(a(t))]
    return both(q, a(t - .8), S(t, 1.0, 1.35))


OWN = D(surge_up=surge, harder=harder, tuck=tuck, unfurl=unfurl, rein_in=rein_in, hit_air=hit_air)
LINKS = ('hover_off', 'easier', *OWN)
WAYS = D(hover=hover, flap=flap, flap_hard=hard)


def wants(name):
    """The clip of a look (without its place): t, u, v -> both legs; seconds; does it repeat."""
    if name in LOOPS:
        f, k = LOOPS[name]; return f, k * fly.STATES[name][1], True
    if name in swoop.ROLLS:
        return (lambda t, u, v: roll(t, swoop.ROLLS[name], lambda x: glide(x, 0., 0.))), swoop.OVER, False
    q = link.LINKS[name]; t, p, w, _ = link.course(name); seconds = float(t[-1])
    if name in OWN:                                                # it comes from the middle of its first look, whichever moment of it that was: only its beats are known
        a, b = LOOPS[q['a']][0], LOOPS[q['b']][0]; T = fly.STATES[q['a']][1]; begin = link.START * 1.05 if q['a'] == 'flap' else 0.
        return (lambda t, u, v: OWN[name](t, u, v, (lambda x: a(max(x, -.4) + begin, u, v)) if q['a'] == 'flap' else (lambda x: a(0. * T, u, v)), lambda x: b(max(x, -.3), u, v))), seconds, False
    A, B = WAYS[q['a']], WAYS[q['b']]; ta, tb = link.long(q['a']), link.long(q['b'])

    def f(x, u, v):                                                # beat by beat out of one into the other
        n = float(np.interp(x, t, p)) + min(x, 0.) / ta + max(x - seconds, 0.) / tb; return both(A(n, u, v), B(n - q['beats'], u, v), float(np.interp(x, t, w)))
    return f, seconds, False


# ------------------------------------------------------------------------------------------------------------------------- what their weight makes of it
SPRING = D(a=(15., .82), s=(12.5, .56), h=(14., .34), c=(11., .34), k=(12., .30), f1=(8.5, .50), f2=(10., .40), f3=(11., .34))      # stiffness per second and damping, from the hip down
THROWN = D(s=.22, h=.42, c=.44, k=.36)                             # how much of the jerk of the part above it a part doesn't go along with
EARLY = .115                                                       # seconds the wish is ahead of the leg that follows it
BOUND = D(s=(0., 104.), h=(-16., 16.), c=(-26., 88.), k=(-24., 30.))   # what the joints allow, softly
SUB, WARM = 6, 1.5


def soft(x, lo, hi, share=.45):
    """x, but never past lo or hi, without a corner: over the last `share` of the way from the middle it gives way more and more."""
    mid, half = (lo + hi) / 2, (hi - lo) / 2; y = (x - mid) / half; free = 1 - share; far = np.abs(y) - free; return mid + half * np.where(far > 0, np.sign(y) * (free + share * np.tanh(np.maximum(far, 0) / share)), y)


def swing(want, loop):
    """want: (frames, legs, PARTS). -> (frames, legs, a s h c k f1 f2 f3): the springs from the hip to the hoof."""
    n, dt = len(want), 1 / FPS / SUB; W = {c: want[..., i] for i, c in enumerate(PARTS)}; side = np.array([1., -1.]); names = tuple(SPRING); w, z = (np.array([SPRING[c][i] for c in names])[None] for i in (0, 1)); T = SPRING
    goal = np.stack([W['a'], W['s'], W['h'], W['c'], W['k'], side * W['o'] + W['x']], -1); x = np.concatenate([goal[0], goal[0, :, 5:], goal[0, :, 5:]], -1); d = np.zeros_like(x); out = np.zeros((n, 2, 8)); G = lambda i: goal[i]; m = n - 1 if loop else n; rounds = max(3, math.ceil(7. / (m / FPS))) if loop else 1; dd = np.zeros_like(x)
    for r in range(rounds):
        for i in range(m):
            out[i] = x; g0, g1 = goal[i], goal[(i + 1) % m if loop else min(i + 1, n - 1)]
            for q in range(SUB):
                g = g0 + (g1 - g0) * q / SUB; to = np.concatenate([g, x[:, 5:7]], -1); push = np.zeros_like(x)
                A0 = w[0, 0] ** 2 * (to[:, 0] - x[:, 0]) - 2 * w[0, 0] * z[0, 0] * d[:, 0]; push[:, 1] = THROWN['s'] * A0; A1 = A0 + .03 * dd[:, 1]; push[:, 2] = -THROWN['h'] * A1; A2 = A1 + dd[:, 2]; push[:, 3] = THROWN['c'] * A2; A3 = A2 - dd[:, 3]; push[:, 4] = THROWN['k'] * A3
                new = (d + dt * (w ** 2 * (to - x) + push)) / (1 + 2 * z * w * dt); dd = (new - d) / dt; d = new; x = x + dt * d
    if loop:
        out[-1] = out[0]; gap = x - out[0]; assert np.abs(gap).max() < .25, ('does not repeat', float(np.abs(gap).max()))
    for c, (lo, hi) in BOUND.items():
        j = names.index(c); out[..., j] = soft(out[..., j], lo, hi)
    return out


def place(out, L, P, q):
    """Writes the leg L, hung from the pelvis P (its move from the bind pose), at the angles q into `out`."""
    a, s, h, c, k, *f = (float(x) for x in q); A = (a, a - 5 - s, a + 4 + .03 * s + h); B = P[:3, :3]; tilt = [B @ R.Rz(v) for v in f]; pts = [R.at(P, L.S)]
    for i in range(3):
        d = R.direction(A[i]) * L.L[i]; pts.append(pts[-1] + tilt[i] @ np.array([0., d[1], d[0]]))
    e = A[2] + L.fetlock - c; d = R.direction(e) * L.low; T = tilt[2]; C = pts[3] + T @ np.array([-L.out, d[1], d[0]]); L.place(out, pts, (B[:, 0], None, None), C, T @ R.Rx(L.pastern - e + k)); return pts + [C]


# ------------------------------------------------------------------------------------------------------------------------- the hips and the cloth, from the finished clips
class Finished:
    """Moves of some joints of models/pegasus-air-clips.glb, frame by frame. They hang from the still root."""

    def __init__(self, rig, path=None):
        self.c, self.rig, self.kept = glbz.Clips(path or os.path.join(fly.horsekit.MODELS, 'pegasus-air-clips.glb')), rig, {}; self.node = {n['name']: i for i, n in enumerate(self.c.J['nodes']) if 'name' in n}

    def __call__(self, clip, joint):
        """(places, turns) of the joint itself."""
        if (clip, joint) not in self.kept:
            n = self.node[joint]; assert self.c.J['nodes'][self.c.par[n]]['name'] == 'root'; self.kept[clip, joint] = self.c.track(clip, n)
        return self.kept[clip, joint]


def lead(a, b, w):
    """Between two rows of places and turns, or on past b."""
    q = b[1] * np.where((a[1] * b[1]).sum(-1, keepdims=True) < 0, -1, 1); q = a[1] + (q - a[1]) * w; return a[0] + (b[0] - a[0]) * w, q / np.linalg.norm(q, axis=-1, keepdims=True)


def carried(done, look, u, v, joint, n, loop):
    """What a joint of the finished clips does at a place that may lie further out than they go: (frames, 4, 4) moves from the bind pose."""
    if look in swoop.ROLLS:
        X = done(look, joint)
    else:
        names = link.grid(look)[2]; sx, sy = int(np.sign(u)), int(np.sign(v)); along = lambda x: (lambda a: a if not sy else lead(a, done(names[x, sy], joint), abs(v)))(done(names[x, 0], joint)); X = along(0); X = lead(X, along(sx), abs(u)) if sx else X
    m = len(X[0]) - 1; i = np.arange(n) % m if loop else np.minimum(np.arange(n), m); M = np.zeros((n, 4, 4)); M[:, :3, :3] = glbz.q2m(X[1][i]); M[:, :3, 3] = X[0][i]; M[:, 3, 3] = 1; return done.rig.rest['root'] @ M @ np.linalg.inv(done.rig.rest[joint])


def skirts(rig, frames, loop, wind=11.):
    """The cloth over the thighs, as the horse's follow.py swings it, for these thighs."""
    dt, n = 1 / FPS, len(frames)
    for j in ('skirt_rl', 'skirt_rr'):
        side, p = 1 if j[-1] == 'l' else -1, rig.p[j]; base = [follow.blend(f, follow.BASE[j], p) for f in frames]; acc = follow.track(np.array([R.at(M, p) for M in base]), dt, loop); sp = follow.Spring(2, 8.5, .26); lim = (13, 15, 3); done = []
        for r in range(max(3, math.ceil(9. / ((n - 1) * dt))) if loop else 1):
            done = []
            for i in range(n - 1 if loop else n):
                warm = 240 if not loop and i == 0 else 1; g = base[i][:3, :3].T @ (np.array([0, -follow.G, 0]) - (acc[i] if warm == 1 else 0)); back, out = (math.degrees(math.atan2(x, max(-g[1], 3.))) for x in (-g[2], g[0] * side))
                to = np.array([np.clip(back * .75 + .35 * min(wind, 12), -lim[0], lim[0]), np.clip(out * .75, -lim[2], lim[1])])
                for _ in range(follow.SUB * warm):
                    sp.step(to, 0., dt / follow.SUB)
                x = lim[0] * math.tanh(sp.x[0] / lim[0]); o = lim[1] * math.tanh(sp.x[1] / lim[1]) if sp.x[1] > 0 else lim[2] * math.tanh(sp.x[1] / lim[2]); done.append(base[i] @ R.about(p, R.Rz(side * o) @ R.Rx(x)))
        for f, M in zip(frames, done + done[:1] if loop else done):
            f[j] = M
    return frames


# ------------------------------------------------------------------------------------------------------------------------- the clips
def places(look):
    if look in swoop.ROLLS:
        return {(0, 0): look}
    X, Y, N = link.grid(look); return {(x * FAR, y * FAR): N[x, y] for x in X for y in Y}


LOOKS = (*LOOPS, *LINKS, *swoop.ROLLS); NAME = 'hind_'
CLIPS = {NAME + n: (s, u, v) for s in LOOKS for (u, v), n in places(s).items()}


def angles(clip):
    """The springs' answer for a clip: (frames, legs, angles), and whether it repeats."""
    look, u, v = CLIPS[clip]; f, seconds, loop = wants(look); n = round(seconds * FPS); early = 0 if loop else round(WARM * FPS); want = np.array([[[p[c] for c in PARTS] for p in f(i / FPS + EARLY, u, v)] for i in range(-early, n + 1)])
    if loop:
        want[-1] = want[0]
    return swing(want, loop)[early:], loop


def make(rig, done, clip):
    look, u, v = CLIPS[clip]; q, loop = angles(clip); n = len(q); P, B = (carried(done, look, u, v, j, n, loop) for j in ('pelvis_L', 'spine_002')); frames = []
    if (u, v) == (0, 0):                                           # the hips are the finished clip's: its own thighs hang from the same place
        near = max(np.linalg.norm(R.at(M, rig.p[f'thigh_{s}']) - (rig.rest['root'] @ np.r_[done(clip[len(NAME):], f'thigh_{s}')[0][i % (len(done(clip[len(NAME):], 'pelvis_L')[0]) - 1) if loop else i], 1.])[:3]) for i, M in enumerate(P) for s in 'LR'); assert near < 1e-3, (clip, near)
    for i in range(n):
        out = D(root=np.eye(4), pelvis_L=P[i], pelvis_R=P[i], spine_002=B[i])
        for k, key in enumerate(KEYS):
            place(out, rig.legs[key], P[i], q[i, k])
        frames.append(out)
    skirts(rig, frames, loop)
    if loop:
        frames[-1] = frames[0]
    return frames


def _one(clip):
    global _RIG
    if '_RIG' not in globals():
        r = fly.rig(); _RIG = r, Finished(r)
    f = make(*_RIG, clip); return clip, np.array([[g[j] for j in JOINTS] for g in f])


def build(names=tuple(CLIPS)):
    """{clip: (frames, JOINTS, 4, 4) moves from the bind pose}"""
    import multiprocessing as mp
    jobs = int(os.environ.get('JOBS', 0)) or os.cpu_count()
    if jobs == 1 or len(names) == 1:
        return dict(map(_one, names))
    with mp.Pool(min(jobs, len(names))) as p:
        return dict(p.imap_unordered(_one, names))


def write(built, path):
    """Skeleton and clips in a file, with the horse's own writer; read back and compared."""
    from write_clips import Kept, horse
    rig = fly.rig(); some = type('Legs', (), dict(names=JOINTS, joints=[rig.joints[rig.names.index(j)] for j in JOINTS], rest=rig.rest, legs=rig.legs, p=rig.p)); parents = horse.parents_of
    full = lambda doc, _: {n: q for n, q in parents(doc, rig).items() if n in JOINTS}
    kept = {n: Kept(n, ['root', *JOINTS], np.concatenate([np.broadcast_to(np.eye(4), (len(M), 1, 4, 4)), M], 1)) for n, M in built.items()}; horse.parents_of = full
    try:
        horse.write(os.path.join(fly.horsekit.MODELS, 'pegasus.glb'), path, kept, some); horse.check(path, kept, some)
    finally:
        horse.parents_of = parents
    print(os.path.basename(path), len(kept), 'clips', round(sum(len(M) for M in built.values()) / FPS), 'seconds', round(os.path.getsize(path) / 1e6, 1), 'MB', flush=True)


def numbers():
    """models/pegasus-hind.json: what the graph has to know (art/anim/turn_graph.py), the recipe (write_recipe.py) and the mod (src/HindLegs.cs)."""
    looks = {}
    for look in LOOKS:
        _, seconds, loop = wants(look); looks[look] = dict(seconds=round(seconds, 4), loop=loop, **({'fade': FADE[look]} if look in FADE else {}), clips={n: dict(turn=u, climb=v) for n, (s, u, v) in CLIPS.items() if s == look})
    return dict(comment='Made by art/pegasus/anim/hind.py. The hind legs in the air: a layer over the looks of models/flight.json, of these joints alone. Every other look leaves them as its clip has them. turn and climb are numbers of their own in the graph, legs_turn and legs_climb: the body\'s, but late.',
                clips='pegasus-hind-clips.glb', joints=JOINTS, far=FAR, late=LATE, up=UP, looks=looks | {n: dict(looks[s]) for n, s in TWICE.items()})


if __name__ == '__main__':
    if 'numbers' not in sys.argv:
        write(build(tuple(sys.argv[1:]) or tuple(CLIPS)), os.environ.get('OUT') or os.path.join(fly.horsekit.MODELS, 'pegasus-hind-clips.glb'))
    if not sys.argv[1:] or 'numbers' in sys.argv:
        json.dump(numbers(), open(os.path.join(fly.horsekit.MODELS, 'pegasus-hind.json'), 'w'), indent=1)
