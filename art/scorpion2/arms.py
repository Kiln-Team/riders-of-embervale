# SPDX-License-Identifier: MIT
"""arms.py: the arm with its hinges and the great hand: a swollen palm with grains and keels that runs out into the fixed finger, a finger that turns on a knob at each side, rows of teeth along both edges."""
import numpy as np

from plates import FAR, A, D, Plate, ball, bell, bristle, ease, folds, horn, noise, tab, unit

UP = A(0, 1, 0)


def across(a, e, up=UP):
    d = unit(e - a)
    u = unit(up - d * (d @ up))
    return d, u, np.cross(u, d)


def socket(c, at, before, after, r, a, b, seed):
    """The ball of soft folded skin in a joint that turns any way."""
    d0, d1 = unit(before), unit(after)
    up = unit(np.cross(d0, A(.31, .2, .93)))
    folds(c, [at - d0 * r * 1.05, at - d0 * r * .4, at + d1 * r * .4, at + d1 * r * 1.05], up, [(0, r * .74, r * .74, r * .74, 2.1), (.3, r * .93, r * .93, r * .93, 2.), (.7, r * .93, r * .93, r * .93, 2.), (1, r * .70, r * .70, r * .70, 2.1)], a, b, .019, 6, r * .055, seed=seed, turn=(.2, .8))


def link(c, joint, a, e, up, size, keels, cell, seed, s, lap=(0., .03), grain=1000, face=.024, near=False):
    """One stiff part of an arm: a bar with strong keels, sunken faces between them, a neck at its root and a rim at its end."""
    d = unit(e - a)
    P0, P1 = a + d * lap[0], e + d * lap[1]
    L = np.linalg.norm(P1 - P0)

    def shape(U, T):
        return U * (1 + .020 / L * noise(np.stack([T * .03, 0 * T, 0 * T], -1), 1., seed + s) * U ** 4), T
    bow = up * .024
    p = Plate([P0, P0 * .67 + P1 * .33 + bow, P0 * .33 + P1 * .67 + bow, P1], up, size, cell, close=tuple(np.mean(k[0]) for k in keels), near=((1, .045, .9), (0, .04, .4)), seed=seed * 10 + s, shape=shape, fine=near)
    p.grain = (.044, .024)
    p.hollow([np.mean(k[0]) for k in keels], face, .16, .92)
    for th, u0, u1, h, w, r, hb, step in keels:
        p.ridge(th, u0, u1, h, w, (r, hb, step), fade=.08, grow=.30, worn=.35, flat=.45, stretch=1.35, lost=.07)
    p.collar(1, .026, .012, .010, row=(.0100, .0075, .026))
    zone = lambda u, t: np.clip(.5 + 1.1 * noise(np.stack([u * 4 + seed, t * .02, 0 * u], -1), 1., 23), 0, 1)  # noqa: E731
    p.grains(grain, (.0055, .0155), (.0028, .0080), lambda u, t: ease(u, .12, .28) * np.clip(.45 + 1.2 * noise(np.stack([u * 5 + seed, t * .03, 0 * u], -1), 1., 13), .03, 1), 1.2, 1.7, zone, 1.4, .25, .9)
    p.rough(.007, 7.), p.rough(.0025, 30.)
    return p


def fur(c, p, joint, many, seed, spots, u=(.15, .95), long=(.05, .13)):
    many = int(many / FAR[0] ** 2)
    g = np.random.default_rng(seed)
    for _ in range(many):
        q, N, T = p.spot(g.uniform(*u), g.choice(spots) + g.uniform(-14, 14))
        bristle(c, q, N, T, g.uniform(*long), joint, .0026, .5)


def arm(c, head, tip, s):
    k = (1 - s) // 2
    p0, p1, p2 = (A(*head[f'claw_{i}_L']) for i in (1, 2, 3))
    # the part that belongs to the body: out from under the shield's corner
    q = Plate([(.13, .90, 1.00), (.23, .925, 1.16), (.325, .965, 1.30), (.385, .992, 1.385)], UP, [(0, .13, .12, .14, 2.3), (.35, .160, .135, .165, 2.5), (.7, .175, .150, .172, 2.5), (.92, .168, .150, .165, 2.4), (1, .152, .138, .150, 2.3)], .017, near=((1, .05, .8),), seed=200 + k)
    q.collar(1, .030, .014, .010, row=(.011, .009, .029)), q.grains(800, (.0065, .014), (.0035, .008)), q.rough(.007, 7.)
    q.ridge(40, .3, .9, .014, .022, (.013, .011, .032)), q.ridge(-40, .3, .9, .014, .022, (.013, .011, .032))
    q.give(c, 'spine_006', (.02, .028), (.02, .09), (True, False))
    # first a short knuckle, then the long one: both on claw_1
    d, u, o = across(p0, p1)
    m = p0 + (p1 - p0) * .27
    p = Plate([p0 + d * -.035, p0 + d * .05 + u * .012, p0 + d * .13 + u * .012, m + d * .012], u, [(0, .085, .085, .085, 2.1), (.18, .122, .120, .122, 2.2), (.5, .148, .142, .148, 2.4), (.80, .146, .140, .148, 2.4), (1, .122, .118, .124, 2.3)], .0150, near=((1, .04, .7),), seed=204 + k)
    p.collar(1, .026, .012, .010, row=(.0105, .008, .027)), p.grains(800, (.0065, .014), (.0035, .008), lambda u_, t: ease(u_, .3, .5) * .8), p.rough(.006, 9.)
    for th in (47, 133, -43, 223):
        p.ridge(th, .30, .88, .024, .024, (.014, .013, .031), worn=.3, flat=.4, stretch=1.3)
    p.give(c, 'claw_1_L', (.02, .024), (.02, .08), (True, False))
    socket(c, p0, d, d, .135, 'spine_006', 'claw_1_L', 206 + k)
    folds(c, [m - d * .07, m, m + d * .07], u, [(0, .104, .100, .104, 2.2), (.5, .108, .104, .108, 2.2), (1, .092, .090, .092, 2.2)], 'claw_1_L', 'claw_1_L', .02, 4, .008, seed=208 + k)
    keels = [((46, 50), .13, .93, .036, .026, .0175, .017, .036), ((134, 130), .13, .93, .036, .026, .0175, .017, .036), ((-44, -48), .13, .93, .034, .026, .0170, .016, .036), ((224, 228), .13, .93, .034, .026, .0170, .016, .036), ((-88, -93), .15, .92, .036, .026, .0170, .016, .036), ((4, -6), .20, .84, .018, .020, .0120, .010, .034), ((178, 186), .18, .88, .020, .022, .0135, .011, .034)]
    p = link(c, 'claw_1_L', m, p1, u, [(0, .078, .078, .080, 2.2), (.08, .104, .102, .106, 2.5), (.22, .148, .142, .152, 2.9), (.38, .176, .166, .180, 3.1), (.66, .162, .152, .166, 3.0), (.90, .134, .126, .136, 2.8), (1, .120, .112, .122, 2.6)], keels, .0130, 21, k, (.020, .0), near=s > 0)
    if s > 0:
        p.dent(.55, 12, .055, .017)
    p.give(c, 'claw_1_L', (.016, .026), (.03, .10))
    fur(c, p, 'claw_1_L', 26, 210 + k, (48, 132, 4, 90))
    for x, r, l in ((.40, .026, 2.6), (.70, .033, 3.4)) if s > 0 else ((.34, .024, 2.2), (.56, .034, 3.6), (.82, .025, 2.0)):          # thorns on the upper inner keel, to hold what it has caught: they stand up against the sky
        q, N, T = p.spot(x, 118)
        N = unit(N + u * .9)
        horn(c, [q - N * .03, q + N * r * 1.1, q + N * r * l * .8 + T * r * .2, q + N * r * l + T * r * .8], [(0, r), (.35, r * .74), (.8, r * .28), (1, .002)], 'claw_1_L', 'claw', 10, 10)
    # the elbow and the thick short part before the hand
    d2, u2, o2 = across(p1, p2)
    socket(c, p1, d, d2, .126, 'claw_1_L', 'claw_2_L', 212 + k)
    keels = [((44, 54), .12, .92, .036, .028, .0185, .017, .038), ((136, 126), .12, .92, .036, .028, .0185, .017, .038), ((-38, -50), .12, .92, .034, .028, .0180, .016, .038), ((218, 230), .12, .92, .034, .028, .0180, .016, .038), ((2, 4), .16, .88, .024, .024, .0150, .013, .036), ((174, 182), .16, .88, .022, .024, .0150, .012, .036), ((-68, -74), .14, .90, .030, .026, .0165, .014, .037), ((-104, -112), .14, .90, .030, .026, .0165, .014, .037), ((92, 88), .22, .84, .016, .022, .0130, .010, .036)]
    p = link(c, 'claw_2_L', p1, p2, u2, [(0, .082, .082, .084, 2.2), (.08, .114, .110, .116, 2.4), (.22, .178, .164, .176, 2.6), (.38, .218, .198, .214, 2.8), (.64, .198, .180, .196, 2.8), (.88, .152, .142, .152, 2.6), (1, .134, .126, .134, 2.4)], keels, .0130, 22, k, (.012, .004), near=s > 0)
    p.give(c, 'claw_2_L', (.016, .028), (.03, .10))
    fur(c, p, 'claw_2_L', 28, 214 + k, (52, 128, 0, 90))
    q, N, T = p.spot(.42, 128)          # the great spur before the hand: up from the inner upper keel
    N = unit(N + u2 * .9)
    k_ = 1. if s > 0 else .72
    horn(c, [q - N * .05 - T * .02, q + N * .05, q + N * .13 * k_ + T * .03, q + N * .21 * k_ + T * .085 * k_], [(0, .026), (.16, .041), (.26, .042), (.6, .022), (1, .002)], 'claw_2_L', 'claw', 13, 14)
    q, N, T = p.spot(.72, 126)
    N, r = unit(N + u2 * .9), .030 if s > 0 else .024
    horn(c, [q - N * .03, q + N * r * 1.1, q + N * r * 2.2 + T * r * .2, q + N * r * 2.9 + T * r * .9], [(0, r), (.35, r * .72), (.8, r * .28), (1, .002)], 'claw_2_L', 'claw', 9, 9)
    hand(c, head, tip, s)


def hand(c, head, tip, s):
    k = (1 - s) // 2
    p2, e, f = A(*head['claw_3_L']), A(*tip['claw_3_L']), A(*head['claw_finger_L'])
    L = 1.06          # wrist to the finger's tip
    d = unit(e - p2)
    o = A(.537, .831, -.143)          # towards the finger that moves
    o = unit(o - d * (o @ d))
    n = np.cross(o, d)
    J, G = 'claw_3_L', 'claw_finger_L'
    at = lambda x, y, z=0.: p2 + d * L * x + o * y + n * z  # noqa: E731
    d2 = unit(p2 - A(*head['claw_2_L']))
    socket(c, p2, d2, d, .130, 'claw_2_L', J, 220 + k)
    # palm and fixed finger, one piece
    ax = [at(-.02, 0), at(.09, .004), at(.20, .002), at(.32, -.012), at(.43, -.045), at(.52, -.105), at(.61, -.172), at(.70, -.222), at(.79, -.236), at(.88, -.206), at(.95, -.146), at(1.0, -.050)]
    # u of the table runs along that line (about 1.17 m)
    size = [(0, .098, .098, .098, 2.1), (.045, .140, .150, .150, 2.2), (.11, .206, .238, .236, 2.35), (.19, .252, .300, .288, 2.45), (.28, .270, .326, .300, 2.5), (.355, .262, .322, .286, 2.5), (.42, .232, .275, .250, 2.45), (.475, .196, .196, .212, 2.4), (.53, .160, .140, .176, 2.35), (.60, .128, .110, .140, 2.3), (.70, .102, .092, .110, 2.3), (.80, .080, .076, .086, 2.25), (.90, .052, .052, .056, 2.1), (.965, .026, .027, .028, 2.), (1, .004, .004, .004, 2.)]
    p = Plate(ax, o, size, .0128, close=(90, -90), near=((.40, .20, .25),), seed=230 + k, most=(200, 170), fine='hand')
    palm = ease(p.U, .06, .12) * (1 - ease(p.U, .42, .56))
    fing = ease(p.U, .47, .56)
    # the seat of the other finger: the palm's end is hollowed towards it, with a thick rim
    F0 = at(.475, .165)
    r = np.linalg.norm((p.P - F0), axis=2)
    seat = 1 - ease(r, .150, .190)
    p.h -= .045 * seat
    p.h += .026 * bell(r - .205, .024) * ease((p.P - F0) @ o, -.16, -.04)
    p.rim_ = np.maximum(p.rim_, .8 * bell(r - .205, .024))
    # keels over the palm that run together towards the finger, no two hands alike; their grains are large, worn flat and grown together
    g_ = np.random.default_rng(277 + 40 * k)
    j_ = lambda w=4.: g_.uniform(-w, w)  # noqa: E731
    p.grain, p.big = (.027, .019), 1. - .6 * fing
    p.ridge(-90, .10, .86, .022, .026, (.0150, .012, .034), fade=.04, grow=-.35, worn=.4, flat=.5, stretch=1.4, lost=.06)
    for th, to, u0, u1, g, r in ((-58, -68, .08, .64, .026, .0185), (-28, -44, .06, .60, .032, .0210), (6, -20, .06, .54, .030, .0205), (36, 6, .06, .48, .027, .0190), (62, 40, .08, .36, .020, .0160)):
        for f_ in (0, 1):
            a_, b_ = th + j_(), to + j_(3)
            if f_:
                a_, b_ = 180 - a_, 180 - b_
            e_ = u1 * g_.uniform(.88, 1.05)
            p.ridge((a_, b_), u0, e_, g * g_.uniform(.8, 1.12), .023, (r, .0085, r * 1.60), fade=.05, grow=-.35, jag=.42, worn=.7, flat=.9, stretch=1.30, lost=.10)
    p.ridge(90, .09, .27, .016, .024, (.0145, .009, .030), fade=.04, worn=.6, flat=.8, stretch=1.3)
    # between them small ones, close together and low; almost none towards the finger
    zone = lambda u, t: np.clip(.35 + .9 * noise(np.stack([u * 6 + 5 * k, t * .025, 0 * u], -1), 1., 25), 0, 1)  # noqa: E731
    p.grains(3000, (.0060, .0130), (.0030, .0068), lambda u, t: ease(u, .06, .11) * (1 - .97 * ease(u, .36, .54)) * np.clip(.80 + .7 * noise(np.stack([u * 7, t * .03, 0 * u + k], -1), 1., 15), .25, 1), 1.02, 1.5, zone, 1.35, .25, .85)
    for th in (-40, 220, 0, 180):          # long shallow flutes on the finger
        p.h -= .010 * bell(np.abs((p.T - th + 180) % 360 - 180) * D * .10, .020) * fing * (1 - ease(p.U, .80, .93))
    p.collar(0, .034, .010, .012)
    p.rough(.009, 5.), p.rough(.0024 * (1 - .7 * fing), 30.)
    if s > 0:          # the near hand carries the marks of old fights
        for pts, dp in (([(.17, -8), (.27, 14), (.38, 22)], -.022), ([(.22, -38), (.31, -20), (.40, -12)], -.016), ([(.62, -30), (.68, 12)], -.012)):
            p.scar_ = np.maximum(p.scar_, p.line(pts, dp, .012))
        p.dent(.25, 196, .070, .022)
    else:
        p.scar_ = np.maximum(p.scar_, p.line([(.20, 170), (.30, 190), (.40, 196)], -.020, .012))
        p.dent(.30, -30, .060, .018)
    p.give(c, J, (.018, .003), (.03, .002), (True, True), horny=np.r_[ease(p.U, .56, .74).ravel(), 0., 1.])
    fur(c, p, J, 46, 240 + k, (-90, -58, 238, -22, 202, 14, 166, 90), (.10, .75), (.05, .15))
    # the finger that moves: a broad root with an ear on each side, then a sickle
    ay = [at(.405, .120), at(.47, .160), at(.55, .205), at(.64, .240), at(.74, .252), at(.83, .230), at(.91, .176), at(.965, .110), at(1.005, .025)]
    size = [(0, .110, .085, .090, 2.2), (.07, .160, .118, .120, 2.4), (.16, .172, .124, .122, 2.5), (.28, .142, .112, .106, 2.4), (.42, .110, .096, .092, 2.3), (.58, .088, .080, .078, 2.25), (.74, .064, .060, .060, 2.2), (.88, .038, .037, .038, 2.05), (.96, .020, .020, .020, 2.), (1, .004, .004, .004, 2.)]
    m = Plate(ay, o, size, .0118, close=(90, -90), near=((.1, .12, .4),), seed=250 + k)
    m.h += .012 * bell(m.away(0) - .150, .022) - .010 * bell(m.away(0) - .195, .018)
    for th, u0, u1, g in ((90, .16, .80, .018), (52, .2, .72, .012), (128, .2, .72, .012)):
        m.ridge(th, u0, u1, g, .022, (.013, .010, .033), grow=-.4)
    for th in (20, 160, -30, 210):
        m.h -= .010 * bell(np.abs((m.T - th + 180) % 360 - 180) * D * .10, .020) * ease(m.U, .22, .34) * (1 - ease(m.U, .76, .9))
    m.grain = (.030, .018)
    m.grains(1500, (.0050, .0105), (.0026, .0056), lambda u, t: ease(u, .10, .18) * (1 - ease(u, .28, .50)), 1.15, 1.6, None, 1.3, .2, .8)
    m.rough(.006, 7.), m.rough(.0016, 30.)
    if s < 0:
        m.dent(.50, 90, .035, .022)          # a chip out of its back
    m.give(c, G, (.01, .003), (.02, .002), (True, True), horny=np.r_[ease(m.U, .26, .50).ravel(), 0., 1.])
    fur(c, m, G, 14, 260 + k, (90, 52, 128), (.15, .6), (.04, .10))
    for z in (1, -1):          # the tongue of the palm that holds the finger at each side: low and grown into the palm (a ring with a round pin in it looked like an eye)
        q = f + n * z * .160 + o * .040 + d * .012
        g = Plate([q - o * .150 - d * .030 - n * z * .052, q - o * .070 - d * .012 - n * z * .016, q + o * .006, q + o * .066 + d * .012 - n * z * .006], n * z, [(0, .096, .034, .05, 2.2), (.40, .084, .034, .05, 2.3), (.72, .062, .030, .04, 2.3), (.90, .038, .022, .03, 2.2), (1, .014, .008, .012, 2.)], .0095, seed=262 + k + z, fine='hand')
        g.h += .008 * bell(g.away(1) - .055, .020)          # swollen over the pin
        g.grain = (.022, .017)
        g.grains(260, (.0055, .0110), (.0028, .0060), lambda u, t: ease(np.sin(np.radians(t)), -.1, .5) * (1 - ease(u, .72, .95)), 1.1, 1.5, None, 1.2, .3, .85)
        g.rough(.004, 14.), g.rough(.0016, 34.)
        g.give(c, J, (.012, .006), (.01, .006), (True, True), keel=.25)
    ball(c, at(.43, .110), .150, [(J, .6), (G, .4)], 'shell', 14, 22, n, .95, soft=1.)          # pale soft skin between the fingers' roots
    # teeth: a row of small ones along each edge, every fourth larger, and a second, finer row beside it
    g = np.random.default_rng(270 + k)
    for w, joint, th, u0, u1, many in ((p, J, 90, .575, .955, 27), (m, G, -90, .27, .945, 27)):
        for row, turn in ((0, 0), (1, 17), (1, -17)):
            for i, u in enumerate(np.linspace(u0, u1, many) if not row else np.linspace(u0 + .01, u1 - .06, many - 4)):
                q, N, T = w.spot(u + g.uniform(-.003, .003), th + turn + g.uniform(-3, 3))
                big = (not row) and i % 5 == 2
                r = ((.024 if big else .0135) if not row else .0085) * (1 - .45 * ease(u, .6, .96)) * g.uniform(.82, 1.12)
                h = r * (2.1 if big else 1.35) * (g.uniform(.35, .7) if g.random() < .14 else 1)          # some worn down
                horn(c, [q - N * r * .7, q + N * h * .5, q + N * h + T * r * .15], [(0, r * 1.1), (.40, r * .92), (.75, r * .55), (1, r * .16)], joint, 'claw', (8 if big else 6) - (row > 0), 6 if big else 4 - (row > 0))
