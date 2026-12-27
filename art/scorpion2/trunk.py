# SPDX-License-Identifier: MIT
"""trunk.py: the body: shield over the head with eyes, seven back plates, belly plates, the soft flanks, the small jaws, and the tail with its sting."""
import numpy as np

from plates import A, D, Plate, ball, bell, bristle, ease, folds, horn, noise, ring, tab, unit, way

# z, half width, middle height, top, down (metres): the body's plain shape; the waist where a rider sits stays, a little less narrow
BODY = [(-1.46, .335, .955, .175, .175), (-1.20, .545, .965, .235, .280), (-.90, .655, .985, .290, .330), (-.55, .700, .985, .350, .345), (-.18, .560, .995, .340, .325), (.10, .465, 1.00, .322, .315), (.36, .500, 1.00, .326, .315), (.62, .605, 1.01, .345, .335), (.92, .660, 1.01, .352, .325), (1.18, .610, .990, .300, .270), (1.36, .500, .965, .222, .215), (1.50, .385, .945, .150, .165)]
EDGE = [.485, .30, .075, -.185, -.475, -.775, -1.085, -1.425]          # where one back plate ends and the next begins
SPINE = ('spine_005', 'spine_004', 'spine_004', 'spine_003', 'spine_002', 'spine_001', 'pelvis')


def body_at(z):
    return tab(z, BODY)


def rows(z0, z1, lift=lambda u: 0., wide=lambda u: 0., n=14, e=2.35, down=None):
    """The body's shape as rows of a plate that goes from z0 to z1."""
    out = []
    for u in np.linspace(0, 1, n):
        w, m, t, d = body_at(z0 + (z1 - z0) * u)
        k = lift(u)
        out.append((u, w + k + wide(u), t + k, (d if down is None else down) + k, e))
    return out


def middle(z0, z1, n=9):
    return [(0, body_at(z)[1], z) for z in np.linspace(z0, z1, n)]


def shield(c):
    """The head's shield: broad behind, with a notch in front, the hump of the great eyes, furrows and grains."""
    z0, z1 = 1.485, .455
    L = z0 - z1

    def shape(U, T):
        x = np.cos(T * D)                                          # -1 .. 1 across
        front = .050 * bell(x, .17) + .020 * bell(np.abs(x) - .36, .22) * -1 + .070 * ease(np.abs(x), .55, 1.02)
        rear = -.030 * bell(x, .5) + .05 * ease(np.abs(x), .72, 1.)
        chip = .022 * bell(x - .52, .07) + .012 * bell(x + .27, .06)
        return (front + chip) * (1 - U) ** 1.5 + U * (1 - rear), 90 + (T - 90) * (1 - .10 * (1 - U) ** 6 - .12 * U ** 9)
    p = Plate(middle(z0, z1), (0, 1, 0), rows(z0, z1, lambda u: .016 + .040 * ease(u, .75, 1.), n=16, e=2.55), .0145, (-14, 194), close=(90,), near=((0, .05, .8), (1, .05, .8), (.47, .08, .9)), seed=3, shape=shape, fine=True)
    x, z = p.P[..., 0], p.P[..., 2]
    ax = np.abs(x)
    p.grain = (.030, .026)
    # broad forms: two lobes in front, a hollow before the eyes, swollen flanks behind them
    p.h += -.034 * bell(x, .085) * ease(z, 1.10, 1.22) + .020 * bell(ax - .20, .13) * bell(z - 1.32, .13)
    p.h += -.030 * bell(x, .060) * (1 - ease(z, .84, .92)) * ease(z, .50, .56)
    p.h += .030 * bell(ax - .34, .15) * bell(z - .78, .20) - .020 * bell(ax - .15, .07) * bell(z - .80, .18)
    for s in (0, 1):
        m = lambda t: 180 - t if s else t  # noqa: E731
        p.line([(.33, m(68)), (.46, m(60)), (.60, m(48)), (.72, m(34)), (.80, m(14))], -.026, .030)
        p.line([(.98, m(66)), (.84, m(70)), (.72, m(79)), (.64, m(86))], -.024, .028)
        p.line([(.13, m(64)), (.22, m(56)), (.30, m(38)), (.36, m(18))], -.016, .026)
        p.ridge((m(80), m(66)), .06, .32, .016, .022, (.012, .010, .028))          # from the notch back to the eyes
        p.ridge((m(62), m(40)), .52, .93, .014, .026, (.013, .011, .031))
    # the side: a lobe over the root of every leg, furrows that run down between them, a keel along the shoulder
    for s in (0, 1):
        m = lambda t: 180 - t if s else t  # noqa: E731,B023
        for u, w in ((.24, .8), (.43, 1.), (.62, 1.), (.80, .9)):
            p.line([(u - .02, m(33)), (u, m(20)), (u + .015, m(6)), (u + .02, m(-9))], -.024 * w, .024)
        for u in (.335, .525, .71, .89):
            q = p.at(u, m(9))
            p.h += .026 * bell(np.linalg.norm((p.P - q) * (1, .75, 1), axis=2), .080)
        p.ridge((m(33), m(28)), .20, .92, .014, .024, (.0135, .012, .033))
        p.ridge((m(3), m(1)), .24, .93, .010, .022, (.0125, .011, .032))
    # the hump that carries the great eyes
    hump = bell(z - .985, .125) * (1 - ease(ax, .075, .175))
    p.h += .098 * hump - .040 * bell(x, .026) * bell(z - .985, .13)
    for s in (1, -1):          # and it swells up round each eye, so that they lie in it
        o = unit(A(s * .80, .52, .28))
        v = p.P + p.N * p.h[..., None] - A(s * .080, 1.440, .998)
        y = v @ o
        p.h += np.clip(.012 - y, 0, .05) * bell(np.linalg.norm(v - y[..., None] * o, axis=2) - .058, .022) * (np.abs(y) < .12)
    p.collar(1, .040, .016, .012, row=(.012, .009, .030))
    d = p.edge()
    k = 1 - ease(d, .022, .050)
    p.h += .016 * k - .010 * bell(d - .062, .018)
    p.rim_ = np.maximum(p.rim_, k)
    i = p.edge() < .02
    q = p.P[i][p.P[i][:, 2] > .6]
    q = q[np.argsort(np.arctan2(q[:, 0], q[:, 2] - .5))]
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    p.beads(np.stack([np.interp(np.arange(.02, 2.9, .030), np.linspace(0, 2.9, len(s)), q[:, a]) for a in range(3)], 1), .011, .008)
    p.grains(3000, (.0055, .0190), (.0034, .0108), lambda u, t: np.clip(.50 + 1.1 * noise(np.stack([u * 5, t * .05, 0 * u], -1), 1., 5), .04, 1) * (1 - .9 * bell((t - 90) / 14, 1) * bell(u - .5, .16)), 1.3, 1.9, lambda u, t: np.clip(.45 + 1.1 * noise(np.stack([u * 3, t * .03, 0 * u], -1), 1., 27), 0, 1), 1.12, .15, .8)
    p.rough(.009, 6.), p.rough(.0030, 27.)
    # the veteran: a healed gash across the left side, dents
    g = p.line([(.44, 28), (.56, 37), (.70, 44), (.83, 57)], -.024, .013)
    p.h += .011 * bell(np.abs(p.line([(.44, 28), (.56, 37), (.70, 44), (.83, 57)], 0, .032)) - .5, .2)
    p.scar_ = np.maximum(p.scar_, g)
    p.dent(.66, 128, .055, .020), p.dent(.30, 118, .038, .012)
    p.give(c, 'spine_006', (.034,), (.07,))
    J = 'spine_006'
    for s in (1, -1):
        e = A(s * .080, 1.440, .998)
        o = unit(A(s * .80, .52, .28))
        ball(c, e, .044, J, axis=o, n=16, m=24)
        ring(c, e + o * .0150, o, .0445, .0085, J, seed=s, keel=.55, rim=1.)          # a rim: the eye lies in it
        for u_, th, r in ((.085, 27, .0270), (.125, 20.5, .0250), (.170, 15.5, .0205)):          # three small ones at each front corner, each under a brow
            q, N, T = p.spot(u_, th if s > 0 else 180 - th)
            ball(c, q + N * r * .42, r, J, axis=N, n=10, m=14)
            ball(c, q - N * r * .22 + A(0, 1, 0) * r * .62 + T * r * .30, r * 1.12, J, 'clay', 9, 14, N, keel=.3)


def back(c):
    """Seven plates, each lying on the next one's front edge."""
    for i in range(7):
        z0, z1 = EDGE[i] + .055, EDGE[i + 1] - .035
        last = i == 6
        L = z0 - z1
        lift = (lambda u: -.012 + .058 * ease(u, .05, 1.) ** 1.4) if not last else (lambda u: -.012 + .040 * ease(u, .05, .9))

        def shape(U, T):
            x = np.cos(T * D)
            r = np.random.default_rng(40 + i)
            chip = sum(r.uniform(.012, .030) / L * bell(x - q, r.uniform(.05, .10)) for q in r.uniform(-.85, .85, 2 if i in (1, 3, 5) else 1))
            wave = .010 / L * noise(np.stack([T * .045, 0 * T, 0 * T], -1), 1., 9 + i)
            return U * (1 - chip * U ** 4 + wave * U ** 3 - .16 * ease(np.abs(x), .80, 1.0) * U ** 3), 90 + (T - 90) * (1 - .07 * U ** 8)
        p = Plate(middle(z0, z1), (0, 1, 0), rows(z0, z1, lift, e=2.5), .0160, (-6, 186), close=(90, 58, 122), near=((1, .05, .9),), seed=20 + i, shape=shape, fine=i < 1)
        p.grain = (.022, .034)
        front = ease(p.away(0), .055, .085)          # a smooth band slides under the plate before, then a step
        p.h += .014 * front - .008 * bell(p.away(0) - .070, .012)
        u0 = (.11 + .02) / L
        for th in ((90,) if not last else ()):
            p.ridge(th, u0, .93, .020, .022, (.014, .012, .031), grow=.5)
        for th, g in (((58, .016), (122, .016)) if not last else ((66, .028), (114, .028), (30, .024), (150, .024))):
            p.ridge((th, th + np.sign(th - 90) * (3 if not last else -4)), u0, .93, g, .022, (.014, .012, .032), grow=.6)
        for s in (74, 106, 38, 142):          # shallow hollows between the keels, where the muscles are fixed
            q = p.at(.55, s)
            p.h -= (.012 if not last else .016) * bell(np.linalg.norm((p.P - q) * (1, 1, 1.3 / max(L, .2) * .3), axis=2), .085)
        p.collar(1, .036, .013, .010, row=(.012, .009, .030))
        d = p.edge()
        p.h += .010 * (1 - ease(d, .015, .040))
        p.grains(1050, (.0075, .0165), (.0042, .0095), lambda u, t: ease(u, .25, .5) * np.clip(.35 + .9 * noise(np.stack([u * 3 + i, t * .05, 0 * u], -1), 1., 7), .05, 1))
        p.rough(.007, 5.), p.rough(.002, 32.)
        if i == 2:
            g = p.line([(.30, 128), (.55, 136), (.92, 139)], -.022, .014)
            p.scar_ = np.maximum(p.scar_, g)
        if i in (1, 4):
            p.dent(.55, 48 if i == 1 else 112, .05, .017)
        p.give(c, SPINE[i], (.030,), (.09,))
        if last:          # the keels end in a tooth each
            for th in (64, 116, 33, 147):
                P, N, T = p.spot(.95, th)
                horn(c, [P - N * .02 - T * .03, P + N * .035 + T * .02, P + N * .055 + T * .075], [(0, .024), (.5, .015), (1, .002)], 'pelvis', 'claw')


def under(c):
    """Belly plates, the soft flanks between back and belly, combs."""
    w = [(u, *A(*body_at(1.40 - 2.86 * u))[[0, 2, 3]] * (.90, .84, .90), 2.3) for u in np.linspace(0, 1, 18)]
    ax = middle(1.40, -1.46, 18)
    p = Plate(ax, (0, 1, 0), w, .036, near=(), seed=60)
    side = bell(np.sin(p.T * D), .42)          # pleats along the flanks
    p.h += side * (.030 * np.sin(p.T * D * 24 + 2.2 * noise(p.P, 5., 3)) + .018 * np.sin(p.P[..., 2] * 2 * np.pi / .15 + 3. * noise(p.P, 4., 5)))
    z = p.P[..., 2].ravel()
    # hangs on the plates over it
    J = ('spine_006', *dict.fromkeys(SPINE))
    at = A(.75, .35, -.02, -.33, -.62, -.93, -1.25)
    W = np.maximum(1 - np.abs(np.r_[z, 1.4, -1.46][:, None] - at[None]) / .32, 0) + 1e-6 * (np.abs(np.r_[z, 1.4, -1.46][:, None] - at[None]) == np.abs(np.r_[z, 1.4, -1.46][:, None] - at[None]).min(1, keepdims=True))
    W /= W.sum(1, keepdims=True)
    p.give(c, [(j, W[:, k]) for k, j in enumerate(J)], (.004, .004), (.01, .01), (True, True), 'shell', soft=1.)
    B = [.36, .06, -.26, -.60, -.98, -1.40]
    for i in range(5):
        z0, z1 = B[i] + .04, B[i + 1] - .03
        q = Plate(middle(z0, z1), (0, 1, 0), rows(z0, z1, lambda u: -.012 + .040 * ease(u, 0, 1), lambda u: -.04, e=2.5), .030, (204, 336), near=((1, .05, .6),), seed=70 + i)
        q.collar(1, .035, .010, .008)
        q.h += .010 * (1 - ease(q.edge(), .015, .04))
        for th in (246, 294):
            q.ridge(th, .2, .92, .010, .024, (.015, .010, .044))
        q.rough(.006, 6.)
        q.give(c, SPINE[min(i + 2, 6)], (.026,), (.06,))


def jaws(c, s):
    """The two small jaws under the shield's front edge: a swollen hand, two hooked fingers with teeth, bristles. One side, hung on jaw_L."""
    J = 'jaw_L'
    ax = [(.122, .985, 1.20), (.126, .992, 1.36), (.124, .985, 1.52), (.118, .962, 1.655)]
    p = Plate(ax, (0, 1, 0), [(0, .088, .088, .092, 2.4), (.25, .108, .104, .112, 2.5), (.6, .114, .110, .120, 2.4), (.86, .108, .092, .112, 2.3), (1, .092, .070, .094, 2.2)], .0105, near=((1, .04, .8),), seed=80 + s)
    p.ridge(52, .35, .90, .010, .016, (.011, .009, .026)), p.ridge(118, .35, .90, .010, .016, (.011, .009, .026))
    p.h += -.014 * bell(np.abs((p.T - 5 + 180) % 360 - 180) * D * .11, .035) * ease(p.U, .3, .6)
    p.collar(1, .020, .007, .006)
    p.grains(900, (.005, .010), (.002, .006), lambda u, t: .5 * ease(u, .2, .4))
    p.rough(.004, 14.)
    p.give(c, J, (.020, .020), (.03, .06), (True, False), tooth=.3)
    # the fixed finger (inside, above) and the one that moves (outside, below), hooked down like a beak
    for nm, pts, r0, th in (('a', [(.080, 1.000, 1.585), (.076, 1.006, 1.69), (.066, .975, 1.785), (.054, .912, 1.830), (.048, .862, 1.828)], .060, 268), ('b', [(.156, .930, 1.560), (.178, .898, 1.66), (.172, .846, 1.752), (.138, .800, 1.800), (.106, .772, 1.806)], .060, 150)):
        q = Plate(pts, (0, 1, 0), [(0, r0 * .95, r0 * .95, r0 * .95, 2.2), (.15, r0 * 1.04, r0 * 1.02, r0, 2.2), (.45, r0 * .78, r0 * .74, r0 * .74, 2.2), (.75, r0 * .46, r0 * .46, r0 * .46, 2.), (.93, r0 * .21, r0 * .21, r0 * .21, 2.), (1, r0 * .05, r0 * .05, r0 * .05, 2.)], .0085, seed=84 + s)
        q.h += .008 * bell(q.away(0) - .03, .016) - .004 * bell(np.abs((q.T - 90 + 180) % 360 - 180) * D * r0, .010) * ease(q.U, .1, .3) * (1 - ease(q.U, .7, .9))
        q.rough(.0022, 26.)
        q.give(c, J, (.01, .004), (.02, .002), (True, True), horny=np.r_[ease(q.U, .30, .62).ravel(), 0., 1.])
        for k, u in enumerate((.34, .46, .58, .70, .81)):
            P, N, T = q.spot(u, th)
            b = (.022, .016, .023, .015, .011)[k]
            horn(c, [P - N * b * .6, P + N * b * .9, P + N * b * 1.7 + T * b * .5], [(0, b), (.5, b * .72), (1, b * .12)], J, 'claw', 8, 6)
    g = np.random.default_rng(90 + s)
    for k in range(26):          # a brush of bristles round the mouth
        P, N, T = p.spot(g.uniform(.45, .97), g.uniform(190, 350))
        bristle(c, P, N, T, g.uniform(.05, .12), J, .0028, .9)


def mouth(c):
    """What lies under and behind the jaws: the lobes of the arms' first parts that close the mouth."""
    for s in (0, 1):
        x = -1 if s else 1
        p = Plate([(x * .06, .80, 1.05), (x * .075, .795, 1.30), (x * .070, .800, 1.50), (x * .06, .815, 1.60)], (0, 1, 0), [(0, .075, .06, .07, 2.4), (.6, .078, .06, .07, 2.4), (.92, .055, .045, .05, 2.2), (1, .03, .025, .03, 2.)], .016, seed=95 + s)
        p.rough(.006, 12.)
        p.give(c, 'spine_006', (.01, .01), (.02, .02), (True, True))


# ------------------------------------------------------------------------------------------------------------------- the tail
TAIL = ('tail_001', 'tail_002', 'tail_003', 'tail_004', 'tail_005', 'tail_006', 'sting')
R = (.285, .272, .262, .250, .238, .214)
X = A(1, 0, 0)


def tail(c, head, tip):
    P = [A(*head[t]) for t in TAIL]
    for i in range(6):
        a, e = P[i], P[i + 1]
        d = unit(e - a)
        r = R[i]
        U = np.cross(X, d)          # the hollow side: up on the back, forward where the tail stands
        L = np.linalg.norm(e - a)
        ln = L + .030
        if i == 0:          # the last ring of the body: broad in front, it tapers into the tail
            size = [(0, .325, .200, .205, 2.6), (.12, .345, .222, .225, 2.6), (.45, .315, .232, .240, 2.7), (.8, .268, .226, .235, 2.8), (.94, .252, .212, .225, 2.8), (1, .238, .200, .212, 2.7)]
        else:
            size = [(0, r * .60, r * .56, r * .60, 2.4), (.05, r * .70, r * .64, r * .70, 2.5), (.13, r * .88, r * .78, r * .88, 2.7), (.30, r * 1.02, r * .90, r * 1.02, 2.9), (.62, r * 1.10, r * .98, r * 1.10, 3.0), (.84, r * 1.09, r * 1.00, r * 1.10, 3.0), (.95, r * 1.00, r * .92, r * 1.02, 2.8), (1, r * .93, r * .84, r * .95, 2.7)]

        def shape(U_, T_):
            s, k = np.sin(T_ * D), np.abs(np.cos(T_ * D))
            end = 1 + (-.085 * ease(s, .35, .95) + .020 * ease(k, .80, 1.) - .03 * ease(-s, .6, 1.)) * (.30 / ln if ln < .6 else .55)
            return U_ * (1 + (end - 1) * U_ ** 5) + .05 * ease(s, .4, .95) * (1 - U_) ** 6, T_
        tops, sides, lows = (57, 123), (17, 163, -14, 194), (-50, 230, -78, 258)
        near_ = i >= 2
        p = Plate([a - d * .015, a + d * ln * .33, a + d * ln * .66, a + d * ln], U, size, .0145 if near_ else .0155, close=(*tops, *sides, *lows), near=((1, .05, .9), (.02, .05, .4)), seed=100 + i, shape=shape)
        p.grain = (.040, .022)
        p.hollow((*tops, *sides, *lows), r * .075, .18, .92)
        grow = 1.1
        for th in tops:
            p.ridge((th + (6 if th < 90 else -6), th), .15, .93, r * .085, .021, (.0165, .019, .035), grow=grow)
        for th in sides[:2]:
            p.ridge(th, .16, .92, r * .070, .020, (.015, .016, .034), grow=.8)
        for th in sides[2:]:
            p.ridge(th, .34 if i > 1 else .20, .92, r * .050, .018, (.0135, .012, .034), grow=.6)
        for th in lows:
            p.ridge(th, .16, .92, r * .070, .020, (.015, .016, .034), grow=1.)
        p.collar(1, .030, .012, .012, row=(.013, .010, .034))
        p.h += .010 * bell(p.away(0) - .085, .022)          # the ring where it turns in the one before
        p.grains(600, (.0075, .014), (.0038, .0080), lambda u, t: ease(u, .15, .3) * (1 - .75 * bell((t - 90) / 22, 1)) * np.clip(.35 + noise(np.stack([u * 4 + i, t * .04, 0 * u], -1), 1., 11), .04, 1))
        p.rough(.007, 6.), p.rough(.002, 34.)
        if i == 3:
            p.scar_ = np.maximum(p.scar_, p.line([(.32, -8), (.48, 8), (.66, 30), (.78, 44)], -.020, .013))
        if i in (2, 4):
            p.dent(.5, 2 if i == 2 else 40, .045, .014)
        p.give(c, TAIL[i], (.016, .030), (.03, .10), (i == 0, False))
        if i:
            folds(c, [a - d * .10, a, a + d * .10], U, [(0, r * .80, r * .74, r * .80, 2.3), (.5, r * .84, r * .80, r * .84, 2.3), (1, r * .60, r * .55, r * .60, 2.3)], TAIL[i - 1], TAIL[i], .017, 5, .014, seed=130 + i)
            for s in (0, 180):          # the hinge: a knob on each side
                q, N, _ = p.spot(.075, s)
                ball(c, q + N * .004, .036, TAIL[i], 'clay', 9, 14, N, .55, keel=.5)
        # the keels of the outer side run out into thorns, the largest in the middle of the tail
        for th, big in ((-78, 1.), (258, 1.), (-50, .55), (230, .55), (57, .70), (123, .70)):
            if i == 0 and th in (57, 123):
                continue
            q, N, T = p.spot(.90, th)
            k = big * (.55, .95, 1.1, 1.05, .85, .6)[i] * p.rng.uniform(.85, 1.12)
            if i == 2 and th == 258:
                k *= .45          # broken off
            horn(c, [q - N * .030 - T * .045 * k, q + N * .045 * k + T * .005, q + N * .095 * k + T * .060 * k, q + N * .115 * k + T * .125 * k], [(0, .034 * k + .006), (.25, .026 * k + .003), (.65, .013 * k if not (i == 2 and th == 258) else .016), (1, .0018 if not (i == 2 and th == 258) else .009)], TAIL[i], 'claw', 10, 10)
        g = np.random.default_rng(140 + i)
        for k in range(26):
            q, N, T = p.spot(g.uniform(.2, .95), g.choice((57, 123, 17, 163, -50, 230, -78, 258)) + g.uniform(-9, 9))
            bristle(c, q, N, T, g.uniform(.05, .13), TAIL[i], .0026, .5)
    sting(c, P[6], unit(A(*tip['sting']) - P[6]))


def sting(c, a, d):
    """A pear that runs out into the sting in one line; furrows and rows of grains below it."""
    U = np.cross(X, d)
    # in the plane of the tail: along d, and away from the hollow side
    pt = lambda x, y: a + d * x + U * y  # noqa: E731
    ax = [pt(-.01, 0), pt(.10, -.004), pt(.25, -.012), pt(.40, .004), pt(.53, .055), pt(.635, .150), pt(.705, .285), pt(.725, .435)]
    ax = np.array(ax)
    size = [(0, .105, .095, .105, 2.2), (.05, .145, .130, .150, 2.2), (.13, .212, .185, .222, 2.15), (.23, .252, .205, .262, 2.1), (.34, .242, .185, .250, 2.05), (.44, .188, .140, .196, 2.), (.53, .122, .100, .130, 2.), (.61, .080, .074, .086, 2.), (.72, .056, .054, .058, 2.), (.84, .036, .036, .038, 2.), (.94, .018, .018, .018, 2.), (1, .003, .003, .003, 2.)]
    p = Plate(ax, U, size, .0110, close=(-90,), near=((.62, .12, .4),), seed=150, most=(200, 170))
    body = ease(p.U, .06, .13) * (1 - ease(p.U, .44, .58))
    for th in (-90, -58, 238, -24, 204, 12, 168):
        p.h += .011 * bell(np.abs((p.T - th + 180) % 360 - 180) * D * .24, .030) * body
        p.ridge(th, .09, .47, .000, .02, (.015, .012, .042), jag=.4)
    for th in (-74, 254, -41, 221, -6, 186):
        p.line([(.09, th), (.20, th), (.34, th), (.50, th - (th + 90) * .3 if th < 0 else th)], -.013, .020)
    p.h += .012 * bell(p.away(0) - .040, .020)
    p.h += .026 * bell(np.linalg.norm(p.P - p.at(.515, -90), axis=2), .036)          # the small tooth under the root of the sting
    p.grains(420, (.009, .017), (.003, .009), lambda u, t: body.mean() * 0 + ease(u, .08, .16) * (1 - ease(u, .40, .52)) * .6)
    p.rough(.006 * body + .0012, 9.)
    p.h -= .004 * bell(np.abs((p.T - 0 + 180) % 360 - 180) * D * .06, .012) * ease(p.U, .60, .70) * (1 - ease(p.U, .85, .93))          # the two pores' grooves
    p.give(c, 'sting', (.012, .002), (.03, .002), (True, True), horny=np.r_[ease(p.U, .52, .70).ravel(), 0., 1.], bulb=np.r_[(ease(p.U, .02, .12)).ravel(), 0., 1.])
    folds(c, [a - d * .09, a, a + d * .06], U, [(0, .165, .15, .165, 2.3), (.5, .168, .155, .168, 2.3), (1, .125, .115, .125, 2.2)], 'tail_006', 'sting', .016, 4, .012, seed=151)
    g = np.random.default_rng(152)
    for k in range(64):          # evenly over both flanks; a clump in the middle of the front read as an eye
        q, N, T = p.spot(.12 + .40 * ((k * .618034) % 1) + g.uniform(-.01, .01), (-10 - 46 * ((k * .754878) % 1)) if k % 2 else (-170 + 46 * ((k * .754878) % 1)))
        bristle(c, q, N, T, g.uniform(.05, .14), 'sting', .0026, .5)
