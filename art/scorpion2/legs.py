# SPDX-License-Identifier: MIT
"""legs.py: a leg in seven parts: hip, ring, thigh, knee part, shin, two parts of the foot, two claws in the sand. Every part is a blade: flattened from side to side, with a sawn edge above and below, thickest a
third of the way along, narrow at the hinge; between two parts the horn stands apart and pale folded skin shows."""
import numpy as np

from plates import FAR, A, D, Plate, ball, bell, bristle, ease, folds, horn, net, noise, unit


def part(c, joint, a, e, up, size, keels, cell, seed, end=.0, start=.0, cut=(.0, .0), cut0=.0, grain=900, bow=.012, thick=.016, face=.012, cap=(False, False), near=False, give=True):
    """cut: how far the end draws back above and below (metres), so that only the two sides reach over the hinge; cut0: the same at the root, above."""
    d = unit(e - a)
    P0, P1 = a + d * start, e + d * end
    u = unit(up - d * (up @ d))
    L = np.linalg.norm(P1 - P0)

    def shape(U, T):
        s = np.sin(T * D)
        k = cut[0] * ease(s, .30, .95) + cut[1] * ease(-s, .30, .95)
        return U - U ** 7 * k / L + (1 - U) ** 7 * cut0 / L * ease(np.abs(s), .30, .95) + .006 / L * noise(np.stack([T * .05, 0 * T, 0 * T], -1), 1., seed) * U ** 5, T
    p = Plate([P0, P0 * .67 + P1 * .33 + u * bow, P0 * .33 + P1 * .67 + u * bow, P1], u, size, cell, close=tuple(k[0] if np.isscalar(k[0]) else k[0][0] for k in keels), near=((1, .035, .8),), seed=seed, shape=shape, fine=near)
    p.grain = (.036, .019)
    a_ = [np.mean(k[0]) for k in keels]
    p.hollow(a_, face, .14, .9)
    for th, u0, u1, h, w, r, hb, step in keels:
        p.ridge(th, u0, u1, h, w, (r, hb, step), grow=.25, stretch=1.25, lost=.05)
    p.collar(1, .015, .007, .007)
    zone = lambda u_, t: np.clip(.5 + noise(np.stack([u_ * 4 + seed, t * .02, 0 * u_], -1), 1., 19), 0, 1)  # noqa: E731
    p.grains(grain * (1.7 if near else .8 / FAR[0]), (.0050, .0125), (.0024, .0062), lambda u_, t: ease(u_, .10, .26) * np.clip(.40 + 1.2 * noise(np.stack([u_ * 5 + seed, t * .03, 0 * u_], -1), 1., 17), .03, 1), 1.25, 1.8, zone, 1.45, .2, .9)
    p.rough(.006, 9.), p.rough(.0020, 34.)
    if give:
        p.give(c, joint, (.012, thick), (.02, .05), cap)
    return p, d, u


def fur(c, p, joint, many, seed, spots, u=(.12, .95), long=(.04, .10), lean=.5, r=.0025):
    many = int(many / FAR[0] ** 2)
    g = np.random.default_rng(seed)
    for _ in range(many):
        q, N, T = p.spot(g.uniform(*u), g.choice(spots) + g.uniform(-9, 9))
        bristle(c, q, N, T, g.uniform(*long), joint, r, lean)


def skin(c, at, d, dn, up, r, a, b, seed, long=.05, cell=.017):
    """The pale folded skin in a hinge; r: half width, up, down where it shows."""
    k = lambda f: tuple(x * f for x in r)  # noqa: E731
    folds(c, [at - d * long, at - d * long * .3, at + dn * long * .3, at + dn * long], up, [(0, *k(.86), 2.1), (.3, *k(1.), 2.), (.7, *k(1.), 2.), (1, *k(.82), 2.1)], a, b, cell, 4, .0065, seed=seed)


def barrel(c, at, side, d, dn, half, R, a, b, seed, n=9, m=48, waves=12):
    """The pale skin of a knee: a barrel round the hinge's axis with creases that run along the hinge; hangs on both parts."""
    m = int(m / FAR[0] ** .8)
    waves = waves if FAR[0] < 1.1 else 9
    x, t = np.meshgrid(np.linspace(-1, 1, n), np.arange(m) / m * 2 * np.pi, indexing='ij')
    y = np.cross(side, d)
    w = np.sin(t * waves + .9 * np.sin(2 * t + seed) + .5 * x * np.sin(3 * t + seed))
    r = R * np.sqrt(np.maximum(1 - np.abs(x) ** 3.2 * .86, 0)) + .0026 * np.sign(w) * np.abs(w) ** .7 * (1 - x ** 4) * (.55 + .45 * np.sin(t * 3 + seed + x))
    V = at + side * (x * half)[..., None] + (d * np.cos(t)[..., None] + y * np.sin(t)[..., None]) * r[..., None]
    P = V.reshape(-1, 3)
    F = net(n, m, True)
    k = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    if (k * (P[F].mean(1) - at)).sum() < 0:
        F = F[:, ::-1]
    o = unit(P - at)
    f = ease(o @ unit(dn + d), -.2, .75)
    c.put('shell', P, F, [(a, 1 - f), (b, f)], soft=1., long=f)


def leg(c, head, tip, i, s):
    J = [f'leg{i}_{k}_L' for k in (1, 2, 3)]
    h, k, a = (A(*head[j]) for j in J)
    f = A(*tip[J[2]])
    body = 'spine_005' if i < 3 else 'spine_002'
    sd = 300 + i * 20 + (0 if s > 0 else 10)
    g_ = np.random.default_rng(sd + 777)
    lv = unit(A(k[0] - h[0], 0, k[2] - h[2]))
    up = lv * .6 + A(0, .8, 0)
    near = s > 0 and i <= 2
    # hip: a wedge of the body
    z = h[2]
    q = Plate([(.10, .700, z * .93 + .02), (.24, .715, z * .97), (.38, .755, z), h + A(.004, .004, 0)], (0, 1, 0), [(0, .115, .06, .055, 2.4), (.5, .125, .085, .085, 2.5), (.88, .118, .100, .105, 2.4), (1, .104, .090, .094, 2.3)], .020, near=((1, .03, .6),), seed=sd)
    q.collar(1, .024, .010, .008, row=(.011, .009, .03)), q.rough(.006, 8.), q.grains(700, (.0060, .013), (.003, .007))
    q.give(c, body, (.02, .022), (.02, .07), (True, False))
    folds(c, [h - lv * .06, h, h + unit(k - h) * .07], up, [(0, .082, .082, .082, 2.), (.5, .090, .090, .090, 2.), (1, .070, .070, .070, 2.)], body, J[0], .020, 4, .008, seed=sd + 1)
    # ring and thigh, both on the first joint
    m = h + (k - h) * .22
    part(c, J[0], h, m, up, [(0, .062, .062, .062, 2.1, 0), (.25, .080, .090, .088, 2.3, .1), (.65, .086, .108, .104, 2.4, .2), (1, .074, .090, .088, 2.3, .1)], [(90, .3, .85, .012, .014, .010, .011, .025), (-90, .3, .85, .012, .014, .010, .011, .025), (20, .3, .8, .008, .014, .009, .007, .028), (160, .3, .8, .008, .014, .009, .007, .028)], .019, sd + 2, .004, -.012, (.012, .012), cap=(True, False), near=near)
    e_ = unit(k - h)
    skin(c, m, e_, e_, up, (.060, .076, .074), J[0], J[0], sd + 3, .045)
    saw = lambda r=.0092, hb=.013, st=.0215: (r, hb, st)  # noqa: E731
    kl = [(90, .07, .90, .015, .012, *saw()), (-90, .07, .92, .014, .012, *saw(.0088, .012)), ((66, 71), .12, .90, .009, .010, .0068, .0070, .0205), ((114, 109), .12, .90, .009, .010, .0068, .0070, .0205), ((-62, -67), .12, .90, .009, .010, .0068, .0070, .0205), ((242, 247), .12, .90, .009, .010, .0068, .0070, .0205)]
    v = lambda: g_.uniform(.95, 1.05)  # noqa: E731
    b1, b2, w1 = v(), v(), v()
    size = [(0, .042, .058, .056, 2.1, 0), (.07, .054, .092, .086, 2.3, .2), (.18, .066 * w1, .136 * b1, .118 * b2, 2.4, .42), (.36, .073 * w1, .166 * b1, .140 * b2, 2.4, .52), (.60, .068 * w1, .152 * b1, .128, 2.4, .48), (.82, .060, .112, .096, 2.4, .32), (.93, .057, .082, .076, 2.25, .12), (1, .052, .062, .060, 2.1, .02)]
    p, d, u = part(c, J[0], m, k, up, size, kl, .0165, sd + 4, .010, .016, (.012, .012), .010, bow=.022, near=near, face=.014)
    fur(c, p, J[0], 18, sd + 5, (90, -90, 71, -66))
    # the thorn over the knee grows out of the thigh's upper edge
    q, N, T = p.spot(.86, 90)
    big = {1: 1., 2: .92, 3: 1.05, 4: .95}[i] * (.42 if (i, s) == (2, -1) else 1)
    broken = (i, s) == (2, -1)
    ln = .165 * big
    if broken:          # an old stump, worn round
        horn(c, [q - N * .040 - T * .040, q + N * .012 - T * .016, q + N * .052 - T * .002, q + N * .074 + T * .010], [(0, .024), (.28, .033), (.5, .031), (.86, .0245), (.95, .019), (1, .009)], J[0], 'claw', 12, 13)
    else:
        horn(c, [q - N * .040 - T * .055, q + N * .035 - T * .012, q + N * ln * .62 + T * .008, q + N * ln + T * .045 * big], [(0, .040), (.24, .030), (.6, .017), (.92, .006), (1, .0015)], J[0], 'claw', 12, 13)
    # knee: pale skin that swells out of the thigh's open end, held by a knob on each side
    dn = unit(a - k)
    up2 = lv * .75 + A(0, .65, 0)
    side = unit(np.cross(d, dn))
    barrel(c, k - u * .004, side, d, dn, .047, .060, J[0], J[1], sd + 6)
    for w in (1, -1):          # the hinge's knob: low and broad, grown out of the thigh's rim
        o_ = side * w
        q = Plate([k - d * .105 + o_ * .030, k - d * .050 + o_ * .046, k - d * .008 + o_ * .051, k + d * .026 + dn * .012 + o_ * .043], o_, [(0, .046, .012, .03, 2.2), (.40, .044, .017, .03, 2.3), (.74, .037, .018, .03, 2.3), (.92, .023, .013, .02, 2.2), (1, .008, .004, .008, 2.)], .0115, seed=sd + 40 + w, fine=near)
        q.h += .005 * bell(q.away(1) - .034, .016) * ease(np.sin(q.T * D), .2, .9)
        q.grain = (.024, .017)
        q.grains(500, (.0045, .0090), (.0022, .0046), lambda u_, t: ease(np.sin(t * D), .1, .6) * (1 - ease(u_, .7, .95)), 1.2, 1.6, None, 1.2, .3, .9)
        q.rough(.004, 16.), q.rough(.0014, 34.)
        q.give(c, J[0], (.01, .005), (.01, .005), (True, True), keel=.25)
    # knee part and shin: one joint of the skeleton, two parts of the leg with a bend between them
    b = k + (a - k) * .50 + unit(np.cross(np.cross(dn, up2), dn)) * .030
    kl = [(90, .08, .90, .014, .012, *saw(.0088, .012)), (-90, .08, .90, .013, .012, *saw(.0085, .0115)), ((68, 72), .14, .90, .008, .010, .0066, .0066, .0205), ((112, 108), .14, .90, .008, .010, .0066, .0066, .0205), ((26, -10), .10, .92, .011, .011, .0078, .0085, .0215), ((154, 190), .10, .92, .011, .011, .0078, .0085, .0215)]
    b1, b2, w1 = v(), v(), v()
    size = [(0, .036, .048, .048, 2.1, 0), (.06, .048, .084, .074, 2.3, .15), (.16, .064 * w1, .140 * b1, .098, 2.4, .40), (.33, .075 * w1, .176 * b1, .116 * b2, 2.4, .52), (.58, .070 * w1, .156 * b1, .104 * b2, 2.4, .46), (.82, .058, .108, .084, 2.4, .32), (.95, .053, .086, .072, 2.3, .18), (1, .050, .078, .066, 2.3, .1)]
    p, d, u = part(c, J[1], k, b, up2, size, kl, .0165, sd + 7, .012, .026, (.022, .012), .016, near=near, face=.012)
    fur(c, p, J[1], 16, sd + 8, (90, -90, 70, 8))
    db = unit(a - b)
    skin(c, b, d, db, up2, (.047, .070, .060), J[1], J[1], sd + 9, .042)
    kl = [(90, .10, .92, .010, .011, *saw(.0080, .0105, .021)), (-90, .10, .92, .011, .011, *saw(.0085, .0125, .021)), ((22, 8), .12, .9, .008, .010, .0070, .0068, .022), ((158, 172), .12, .9, .008, .010, .0070, .0068, .022)]
    b1, w1 = v(), v()
    p, d, u = part(c, J[1], b, a, up2, [(0, .031, .044, .040, 2.1, 0), (.07, .042, .068, .058, 2.3, .15), (.20, .053 * w1, .096 * b1, .076, 2.4, .36), (.34, .056 * w1, .104 * b1, .082, 2.4, .42), (.62, .048, .080, .068, 2.4, .34), (.88, .042, .060, .056, 2.3, .2), (1, .039, .054, .050, 2.2, .1)], kl, .0160, sd + 10, .010, .018, (.016, .008), .012, near=near, face=.009)
    fur(c, p, J[1], 26, sd + 11, (90, -90, 60, -60, 15, 180), (.15, .97), (.05, .12))
    for w in (1, -1):          # spurs at the end of the shin
        q, N, T = p.spot(.93, -90 + 34 * w)
        horn(c, [q - N * .02 - T * .01, q + N * .030 + T * .030, q + N * .040 + T * .085, q + N * .030 + T * .130], [(0, .015), (.4, .011), (.8, .005), (1, .001)], J[1], 'claw', 8, 9)
    # the foot in two parts
    dn = unit(f - a)
    skin(c, a, d, dn, up2, (.036, .048, .045), J[1], J[2], sd + 12, .040, .015)
    g = a + (f - a) * .52 + unit(up2 - dn * (up2 @ dn)) * .012
    p, d, u = part(c, J[2], a, g, up2, [(0, .028, .036, .034, 2.1, 0), (.10, .038, .056, .050, 2.3, .15), (.32, .044, .074, .064, 2.4, .34), (.62, .040, .062, .056, 2.4, .28), (.90, .035, .048, .046, 2.3, .15), (1, .033, .043, .042, 2.2, .1)], [(90, .14, .9, .007, .010, .0076, .0088, .022), (-90, .14, .92, .009, .010, .0084, .0130, .022), (10, .2, .85, .005, .010, .0062, .0052, .024), (170, .2, .85, .005, .010, .0062, .0052, .024)], .0145, sd + 13, .008, .016, (.012, .006), .008, bow=.006, thick=.012, face=.006, near=near)
    fur(c, p, J[2], 24, sd + 14, (-70, 250, -90, 90, 30, 150), (.12, .97), (.04, .10))
    for w in (1, -1):
        q, N, T = p.spot(.92, -90 + 40 * w)
        horn(c, [q - N * .015, q + N * .022 + T * .022, q + N * .026 + T * .070], [(0, .011), (.5, .008), (1, .001)], J[2], 'claw', 7, 7)
    e = f - dn * .070
    skin(c, g, d, dn, up2, (.030, .038, .037), J[2], J[2], sd + 15, .032, .015)
    p, d, u = part(c, J[2], g, e, up2, [(0, .025, .030, .029, 2.1, 0), (.12, .034, .046, .042, 2.3, .12), (.38, .039, .058, .050, 2.4, .26), (.80, .034, .046, .043, 2.3, .16), (1, .031, .038, .038, 2.2, .1)], [(90, .15, .9, .005, .009, .0066, .0066, .022), (-90, .1, .95, .008, .010, .0080, .0115, .021)], .0140, sd + 16, .010, .012, (.004, .004), .004, bow=.004, thick=.012, face=.005, near=near)
    fur(c, p, J[2], 26, sd + 17, (-70, 250, -90, 90, 30, 150), (.12, .98), (.04, .09))
    # two claws and the small one between them, down into the sand
    sd_ = np.cross(u, d)
    for w, l in ((1, 1.), (-1, 1. if (i, s) != (1, 1) else .5)):          # the near front foot has lost half a claw
        o = unit(lv + sd_ * w * .85)
        x = e + sd_ * w * .014 + u * .008
        horn(c, [x - d * .02, x + d * .022 + o * .034 + u * .010, x + d * .062 * l + o * .098 * l, x + d * .135 * l + o * .132 * l, x + d * .200 * l + o * .118 * l], [(0, .024), (.25, .022), (.6, .014), (1, .0015 if l == 1 else .009)], J[2], 'claw', 10, 13, up=tuple(lv))
    horn(c, [e - u * .012, e + d * .045 - u * .016, e + d * .090 - u * .004], [(0, .014), (.5, .009), (1, .001)], J[2], 'claw', 7, 6)
