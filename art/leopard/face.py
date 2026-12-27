"""The leopard's face after photos: how the sculpted head is pulled into shape, and the strokes painted on it.
Everything in head lengths: x to the side, y up, z towards the nose (`hd` of coat.py). Eye at (.166, .083, .575), its radius .058."""
import numpy as np


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def pull(H, N, ear=0.):
    """H [n, 3] with x signed, N the skin's direction there -> the same points after the pull. The eyes and their lids stay where they are."""
    s, x, y, z = np.where(H[:, 0] < 0, -1., 1.), abs(H[:, 0]), H[:, 1], H[:, 2]
    away = ramp(np.sqrt((x - .166) ** 2 + (y - .083) ** 2 + (z - .575) ** 2), .068, .115)
    dx, dy, dz = np.zeros_like(x), np.zeros_like(x), np.zeros_like(x)
    # the muzzle: lower, further out, broad: a block with a long straight bridge
    m = ramp(z, .60, .82) * ramp(y, .12, .02)
    dy -= .040 * m
    dz += .014 * m
    pad = m * np.exp(-((y + .150) / .085) ** 4) * ramp(x, .05, .15)
    dx -= .024 * pad
    bridge = ramp(z, .60, .68) * ramp(z, .90, .80) * ramp(y, -.09, -.02) * ramp(y, .14, .06)
    dx += .016 * bridge * ramp(x, .02, .07) * ramp(x, .15, .08)
    # behind it the cheek falls back
    dx -= .022 * np.exp(-((z - .56) / .07) ** 2) * ramp(y, .02, -.06) * ramp(y, -.30, -.20) * ramp(x, .12, .22)
    # chin: small, set back
    c = ramp(-y, .205, .270) * ramp(z, .30, .62)
    dy += .020 * c
    dz -= .022 * c
    dx -= .12 * x * c
    # forehead: low and flat
    f = ramp(y, .150, .330) * ramp(z, .04, .34)
    dy -= .058 * f
    dz -= .030 * f * ramp(z, .35, .55)
    # a heavy brow over the eyes
    b = np.exp(-((x - .160) / .070) ** 2 - ((y - .158) / .036) ** 2) * ramp(z, .40, .52)
    dz += .024 * b
    dy -= .012 * b
    keep = (1 - ear)
    D = np.stack([dx * keep + .012 * ear, dy * keep - .040 * ear, dz * keep], 1) * away[:, None]
    return H + D * np.stack([s, np.ones_like(s), np.ones_like(s)], 1) + N * (relief(H) * (1 - ear) * ramp(z, .02, .16))[:, None]


def along(p, pts):
    """How far each point [n, 2] is from a line through pts, and where on it (0 to 1)."""
    pts = np.array(pts, float)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    best, at = np.full(len(p), 9.), np.zeros(len(p))
    for a, b, l0, l1 in zip(pts[:-1], pts[1:], L[:-1], L[1:]):
        t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
        d = np.linalg.norm(p - a - t[:, None] * (b - a), axis=1)
        m = d < best
        best, at = np.where(m, d, best), np.where(m, (l0 + t * (l1 - l0)) / L[-1], at)
    return best, at


def bell(d, w):
    return np.exp(-(d / w) ** 2)


def fade(u, a=.15, b=.15):
    return ramp(u, 0, a) * ramp(1 - u, 0, b)


def bridge(H):
    """The bridge of the nose: broad and nearly flat, two soft edges, between them a hint of a furrow (a little over half of what it was) that is gone before the nose. The nose itself has the little dip it always had."""
    x, y, z = abs(H[:, 0]), H[:, 1], H[:, 2]
    was = -.007 * bell(x, .018) * ramp(y, -.045, .0) * ramp(y, .13, .08) + .012 * bell(x - .050, .020) * ramp(y, -.055, -.01) * ramp(y, .12, .06)
    edge = np.where(x > .050, bell(x - .050, .020), 1 - .95 * bell(x, .029) * ramp(y, .002, .056))
    now = .012 * edge * ramp(y, -.055, -.01) * ramp(y, .12, .06)
    k = ramp(y, -.012, .034)
    return (was * (1 - k) + now * k) * ramp(z, .36, .50)


def relief(H):
    """How far the skin stands out (+) or falls in (-) along its own direction: brows, sockets, cheekbones, the step behind the muzzle, two lip cushions, the split between them."""
    x, y, z = abs(H[:, 0]), H[:, 1], H[:, 2]
    F, S = np.stack([x, y], 1), np.stack([z, y], 1)          # seen from the front, from the side
    front, r = ramp(z, .36, .50), np.zeros(len(H))
    side = ramp(x, .105, .165)
    eye = np.sqrt((x - .166) ** 2 + (y - .083) ** 2 + (z - .575) ** 2)

    def line(p, pts, high, w, on=1., a=.15, b=.15):
        d, u = along(p, pts)
        return high * bell(d, w) * fade(u, a, b) * on
    r += line(F, [(.062, .118), (.110, .158), (.165, .172), (.222, .155), (.262, .118)], .021, .036, front, .25, .3)          # the brow
    r += line(F, [(.120, .215), (.165, .225), (.215, .205)], -.007, .030, front, .3, .3)          # it stands clear of the forehead
    r -= .013 * bell(x, .026) * ramp(y, .075, .135) * ramp(y, .285, .200) * front          # between the brows
    r += bridge(H)          # on down the bridge
    r += line(F, [(.112, .070), (.100, .025), (.096, -.020), (.088, -.062)], -.019, .021, ramp(z, .52, .60), .05, .2)          # from the inner corner down beside the bridge
    r -= .012 * bell(eye - .078, .015) * ramp(z, .50, .58)          # the socket
    r += line(S, [(.625, .000), (.540, .004), (.440, .022), (.340, .055), (.250, .095)], .017, .036, side, .2, .45)          # cheekbone
    r += line(S, [(.610, -.070), (.520, -.074), (.420, -.060), (.330, -.028)], -.019, .048, side, .2, .4)          # the cheek under it
    r += line(S, [(.420, .160), (.340, .175), (.270, .185)], -.010, .045, side, .3, .3)          # the temple
    r += line(S, [(.735, -.048), (.680, -.092), (.655, -.150), (.655, -.205)], -.022, .030, ramp(x, .085, .130), .2, .15)          # the step behind the muzzle
    r += .018 * np.exp(-(((x - .098) / .072) ** 2 + ((y + .142) / .062) ** 2) ** 1.5) * ramp(z, .66, .76)          # the lip's cushions
    r -= .028 * bell(x, .013) * ramp(y, -.095, -.120) * ramp(y, -.225, -.205) * ramp(z, .70, .80)          # the split
    lip, u = along(F, [(0, -.206), (.060, -.216), (.120, -.222), (.180, -.234), (.225, -.258)])
    under = np.interp(x, [0, .06, .12, .18, .225], [-.206, -.216, -.222, -.234, -.258])
    r += .016 * bell(lip - .016, .012) * (y > under) * ramp(z, .48, .62)          # the lip's edge lies over
    r -= .026 * bell(lip - .010, .020) * (y < under) * ramp(z, .48, .62)          # and throws a shadow
    r += .028 * np.exp(-(x / .068) ** 2 - ((y + .290) / .040) ** 2) * ramp(z, .56, .70)          # chin
    return r * ramp(eye, .060, .074)


# strokes on one side, seen from the front: points (x, y), width at the first and the last, how dark
STROKES = [
    ([(.126, .064), (.112, .046), (.103, .022), (.099, -.006)], .0130, .0040, .95),          # inner corner, down beside the bridge
    ([(.208, .092), (.244, .106), (.272, .116), (.298, .122)], .0130, .0060, 1.),          # outer corner, back towards the ear
    ([(.140, .205), (.142, .180), (.147, .150)], .0085, .0075, 1.),          # upright over the eye
    ([(.180, .196), (.196, .178)], .0098, .0081, .95), ([(.214, .172), (.232, .158)], .0098, .0081, .95), ([(.250, .160), (.266, .150)], .0091, .0074, .95),
    ([(.048, .158), (.050, .186)], .0084, .0068, .95), ([(.052, .204), (.062, .240)], .0091, .0074, 1.), ([(.072, .258), (.090, .290)], .0091, .0074, 1.), ([(.098, .304), (.118, .328)], .0084, .0068, 1.),
    ([(.092, .200), (.102, .232)], .0091, .0074, 1.), ([(.114, .252), (.130, .278)], .0091, .0074, 1.), ([(.146, .292), (.164, .312)], .0084, .0068, 1.),
    ([(.166, .232), (.184, .254)], .0091, .0074, 1.), ([(.202, .216), (.220, .234)], .0084, .0068, 1.), ([(.236, .204), (.254, .216)], .0084, .0068, 1.),
    ([(.016, .126), (.017, .150)], .0070, .0057, .9), ([(.032, .110), (.033, .132)], .0063, .0054, .85), ([(.015, .172), (.018, .204)], .0077, .0065, .95), ([(.026, .222), (.031, .252)], .0081, .0068, 1.), ([(.012, .262), (.014, .288)], .0073, .0061, .95),
    ([(.040, .272), (.048, .300)], .0081, .0068, 1.), ([(.022, .310), (.026, .334)], .0077, .0065, 1.), ([(.066, .318), (.076, .338)], .0077, .0065, 1.),
    ([(.258, .062), (.280, .058)], .0070, .0060, .9), ([(.232, .024), (.250, .016)], .0055, .0048, .8), ([(.268, .018), (.292, .008)], .0085, .0070, .95), ([(.240, -.014), (.258, -.022)], .0060, .0052, .8),
    ([(.284, -.030), (.306, -.044)], .0110, .0090, .9), ([(.252, -.060), (.272, -.074)], .0085, .0070, .85), ([(.290, -.088), (.308, -.106)], .0110, .0090, .9),
    ([(.018, -.262), (.019, -.268)], .0052, .0048, .85), ([(.044, -.258), (.046, -.264)], .0055, .0050, .9), ([(.032, -.280), (.033, -.286)], .0050, .0046, .8), ([(.066, -.270), (.068, -.277)], .0055, .0050, .85),
    ([(.012, -.296), (.012, -.301)], .0045, .0042, .7), ([(.054, -.292), (.056, -.298)], .0050, .0045, .75), ([(.084, -.256), (.087, -.262)], .0055, .0050, .85),
]
# short dashes in rows on the upper lip: the row's two ends (inner, outer), how many, width
ROWS = [((.094, -.060), (.186, -.044), 4, .0066), ((.086, -.090), (.200, -.072), 5, .0076), ((.084, -.120), (.206, -.102), 5, .0080), ((.088, -.150), (.206, -.134), 5, .0080), ((.100, -.178), (.200, -.166), 4, .0076)]
# the mouth: from the line under the nose out along the lip, darkest and thickest at its corner, which hangs
LIPS = np.array([(0, -.196), (.026, -.203), (.060, -.204), (.100, -.202), (.140, -.204), (.176, -.213), (.206, -.230), (.228, -.250)])


def dashes():
    out = []
    for (a, b, n, w) in ROWS:
        a, b = np.array(a), np.array(b)
        for i in range(n):
            u = (i + .5 * (hash_(i, n) - .5)) / (n - 1)
            c = a + (b - a) * u
            d = (b - a) / np.linalg.norm(b - a) * (.0085 + .0035 * hash_(i, n + 7))
            out.append(([tuple(c - d), tuple(c + d)], w, w * .8, .96))
    return out


def hash_(a, b):
    return float(np.modf(abs(np.sin(a * 12.9898 + b * 78.233)) * 43758.5453)[0])
