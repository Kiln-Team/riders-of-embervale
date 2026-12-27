# SPDX-License-Identifier: MIT
"""The fox's head, fifth sculpt, after the photograph of a real one from the side: a deep skull, a forehead that climbs at 45 degrees from the brow to the ears, a snout that is
40 % of the head's length deep where it leaves the face and tapers in straight lines, a lower jaw with a chin, small almond eyes set in under a brow. Two faces: A the grown fox, B the same skull younger.
Everything in head lengths: x to the side, y up, z towards the nose (its tip near z = 1). Mouth, coat and paint are written in the fourth sculpt's flatter measures; `KNOTS` carries heights from those onto the real outline:
the jaw's lower edge, the line of the mouth, the middle (eye to nose) and the top, all along z. `raise_` there, `lower_` back."""
import numpy as np

from beast import A, V, unit, headframe

EYE = (.148, .055, .520)          # the left eye
SLANT = 7.0                       # degrees: the outer corner higher
HALF = .97                        # the opening's half length, as an angle on the ball (radians)
NOSE = (0, -.052, .944)          # the middle of its leather, on the real outline
# z, then written: jaw, mouth, middle, top; then real: jaw, mouth, middle, top (the skin; the coat comes on it)
KNOTS = np.array([
    (-.25, -.270, -.060, .050, .150, -.270, -.060, .050, .150), (.00, -.270, -.075, .050, .195, -.285, -.085, .066, .235), (.15, -.270, -.080, .050, .225, -.290, -.095, .078, .288),
    (.25, -.268, -.082, .050, .248, -.288, -.108, .085, .322), (.35, -.255, -.085, .050, .212, -.282, -.122, .087, .322), (.43, -.245, -.088, .052, .180, -.272, -.133, .089, .312),
    (.50, -.230, -.088, .055, .155, -.260, -.140, .092, .279), (.55, -.217, -.092, .055, .135, -.250, -.142, .089, .234), (.60, -.205, -.094, .045, .110, -.234, -.144, .068, .176),
    (.66, -.193, -.092, .030, .087, -.231, -.153, .030, .119), (.72, -.172, -.087, .018, .073, -.234, -.166, .005, .078), (.78, -.148, -.080, .010, .060, -.226, -.171, -.018, .047),
    (.84, -.126, -.071, .004, .048, -.200, -.160, -.035, .020), (.89, -.110, -.064, .000, .038, -.160, -.137, -.046, .003), (.94, -.100, -.057, -.002, .030, -.135, -.118, -.055, -.010), (1.10, -.090, -.050, -.002, .025, -.125, -.108, -.060, -.020)])
FACES = dict(A=dict(SNOUT=1.0, ER=.088, PUPIL=(.40, .49), dome=0.), B=dict(SNOUT=.87, ER=.100, PUPIL=(.43, .52), dome=.018))
SNOUT, ER, PUPIL, REAL = 1.0, .078, (.36, .45), KNOTS[:, 5:]          # set by `use`


def use(face):
    """A or B: everything that asks for the head's measures gets that face's."""
    global SNOUT, ER, PUPIL, REAL
    f = FACES[face]
    SNOUT, ER, PUPIL, REAL = f['SNOUT'], f['ER'], f['PUPIL'], KNOTS[:, 5:].copy()
    REAL[:, 3] += f['dome'] * np.exp(-((KNOTS[:, 0] - .47) / .13) ** 2)          # a cub's forehead is higher and rounder
    REAL[:, 3] = np.maximum(REAL[:, 3], REAL[:, 2] + .02)


def carry(y, z, back=False):
    """Heights written in the old measures at z -> the real head's (or back)."""
    y, z = np.broadcast_arrays(np.asarray(y, float), np.asarray(z, float))
    a, b = (np.stack([np.interp(z, KNOTS[:, 0], T[:, i]) for i in range(4)], -1) for T in (KNOTS[:, 1:5], REAL))
    a, b = (b, a) if back else (a, b)
    out = np.where(y < a[..., 0], y - a[..., 0] + b[..., 0], y - a[..., 3] + b[..., 3])
    for i in range(3):
        m = (y >= a[..., i]) & (y <= a[..., i + 1])
        out = np.where(m, b[..., i] + (y - a[..., i]) / np.maximum(a[..., i + 1] - a[..., i], 1e-6) * (b[..., i + 1] - b[..., i]), out)
    return out


# the mouth, seen from the side (z, y): from under the nose along the lip to the corner under the eye, turned up
LIP = [(.952, -.052), (.930, -.058), (.855, -.069), (.770, -.082), (.680, -.091), (.590, -.094), (.530, -.091), (.492, -.084), (.474, -.073)]
LOWLIP = [(.900, -.070), (.820, -.078), (.720, -.087), (.620, -.092), (.540, -.089), (.500, -.078)]
# the pits of the whiskers on the pad, (z, y)
PITS = [(z + .012 * i, y) for i, (y, z, n) in enumerate(((-.006, .765, 5), (-.022, .755, 6), (-.039, .765, 5), (-.055, .790, 4))) for z in (z + .030 * k for k in range(n))]


def headco(c, P):
    """World places of the rest pose -> head lengths as they are written here, x with its sign."""
    r = c.rig; o = r.head[r.i('head')]; d = np.asarray(P, float) - o
    x, y, z = d[:, 0] / c.L, d @ c.hy / c.L, d @ c.hz / c.L
    z = np.where(z > .5, .5 + (z - .5) / SNOUT, z)
    return np.stack([x, carry(y, z, True), z], 1)


def droop(t):          # the inner corner runs on, down towards the nose
    return -.12 * ramp(-np.asarray(t, float), .35, 1.05)


def lid_top(t):          # t: -1 inner corner .. 1 outer corner; an almond: the upper lid lies over the iris, round towards the inner corner too: a straight line there makes it stern from the front
    t = np.asarray(t, float)
    return .47 * np.clip(1 - t ** 2, 0, 1) ** np.where(t < 0, .56, .74) * (1 + .05 * t) + droop(t)


def lid_low(t):
    t = np.asarray(t, float)
    return -.37 * np.clip(1 - t ** 2, 0, 1) ** .92 * (1 + .05 * t) + droop(t)


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(d, w):
    return np.exp(-(d / w) ** 2)


def along(p, pts):
    """How far each point [n, 2] is from a line through pts, and where on it (0 to 1)."""
    pts = np.array(pts, float)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    best, at = np.full(len(p), 9.), np.zeros(len(p))
    for a, b, l0, l1 in zip(pts[:-1], pts[1:], L[:-1], L[1:]):
        t = np.clip(((p - a) @ (b - a)) / max((b - a) @ (b - a), 1e-12), 0, 1)
        d = np.linalg.norm(p - a - t[:, None] * (b - a), axis=1)
        m = d < best
        best, at = np.where(m, d, best), np.where(m, (l0 + t * (l1 - l0)) / L[-1], at)
    return best, at


def relief(h):
    """How far the skin stands out (+) or falls in (-) along its own direction, in head lengths. h [n, 3] head coordinates."""
    x, y, z = np.abs(h[:, 0]), h[:, 1], h[:, 2]
    F, S = np.stack([x, y], 1), np.stack([z, y], 1)          # seen from the front, from the side
    front, side = ramp(z, .36, .50), ramp(x, .085, .140)
    eye = np.sqrt((x - EYE[0]) ** 2 + (y - EYE[1]) ** 2 + (z - EYE[2]) ** 2)
    r = np.zeros(len(h))

    def line(p, pts, high, w, on=1., a=.2, b=.2):
        d, u = along(p, pts)
        return high * bell(d, w) * ramp(u, 0, a) * ramp(1 - u, 0, b) * on if a else high * bell(d, w) * on

    r += line(F, [(.066, .088), (.118, .118), (.176, .130), (.224, .116)], .0048, .036, front, .3, .3)          # a hint of a brow
    r += line(S, [(.500, -.004), (.400, -.006), (.300, .006)], .005, .040, side)                      # a hint of the cheek bone
    r += .008 * np.exp(-(((x - .070) / .046) ** 2 + ((y + .030) / .040) ** 2) ** 1.5) * ramp(z, .735, .80)          # the pad's cushion
    for z_, y_ in PITS:
        r -= .0016 * np.exp(-((z - z_) ** 2 + (y - y_) ** 2) / .0070 ** 2) * ramp(x, .028, .046)
    d, u = along(S, LIP)
    on = ramp(x, .014, .040) * ramp(1 - u, 0, .34)
    under = np.interp(z, [p[0] for p in LIP][::-1], [p[1] for p in LIP][::-1])
    r -= .016 * bell(d, .0085) * on                                                                                                    # the line of the mouth
    r += .010 * bell(d - .014, .010) * (y > under) * on                                                                                # the upper lip lies over it
    r -= .005 * bell(d - .012, .014) * (y < under) * on
    r -= .022 * bell(x, .0085) * ramp(y, -.010, -.028) * ramp(y, -.078, -.060) * ramp(z, .86, .92)                                    # the split under the nose
    return r * ramp(eye, .100, .125)


# ------------------------------------------------------------------------------------------------------------------------------------ the clay
def mouth(c):
    """A mouth that opens: the upper head ends in a flat palate with lips hanging past it; the lower jaw is a piece of its own (a group, so that the two never grow together)."""
    H, L = c.H, c.L

    def m(P, side, up, down, k, on='head', op='U', **kw):
        P, up, down = A(P), A(up), A(down)
        y = carry(P[:, 1], P[:, 2])
        c.add([H(*p) for p in P], A(side) * L, (carry(P[:, 1] + up, P[:, 2]) - y) * L, (y - carry(P[:, 1] - down, P[:, 2])) * L, on=on, k=k * L, up=c.hy, op=op, **kw)

    m([(0, -.066, .880), (.024, -.066, .872)], [.014, .014], [.014, .014], [.015, .016], .012, n=6, label=3)
    m([(0, -.152, .42), (0, -.120, .58), (0, -.114, .74), (0, -.094, .95)], [.108, .074, .050, .034], [.072, .050, .044, .036], [.060, .050, .046, .040], .008, op='S', n=18, e=3, label=11)

    def gum(row, on, r=.0105):
        c.horn('gum', [H(*p) for p in row], [(0, r * L * .8), (.2, r * L), (1, r * L * .9)], on, 40, 9, kind='gum', side=True, up=tuple(c.hy))

    m([(.022, -.056, .880), (.047, -.061, .852), (.060, -.072, .775), (.078, -.080, .690), (.102, -.082, .590), (.124, -.080, .495), (.134, -.066, .420)],          # the lips that hang: they end on the line of the mouth
      [.010, .013, .015, .017, .019, .021, .022], [.014, .022, .028, .032, .036, .036, .030], [.007, .010, .012, .013, .014, .014, .016], .012, n=30, label=3)
    c.open(.010 * L)
    m([(0, -.160, .22), (0, -.144, .45), (0, -.119, .66), (0, -.087, .845)], [.125, .104, .078, .046], [.086, .072, .058, .038], [.108, .098, .074, .038], .030, on='jaw', n=48, label=10)          # the lower jaw
    m([(.012, -.080, .848), (.036, -.090, .800), (.054, -.103, .720), (.076, -.109, .630), (.098, -.108, .540), (.112, -.100, .460)], [.010, .012, .014, .017, .020, .022], [.012, .013, .014, .016, .018, .020], [.018, .024, .030, .036, .040, .040], .030, on='jaw', n=30, label=10)          # the lower lip, up to the upper one
    m([(0, -.112, .760), (0, -.092, .838)], [.044, .032], [.028, .020], [.040, .032], .030, on='jaw', n=6, label=10)                  # the chin
    m([(0, -.080, .38), (0, -.068, .58), (0, -.062, .72), (0, -.056, .83)], [.084, .054, .033, .018], [.030, .028, .026, .022], [.034, .032, .026, .018], .010, on='jaw', op='S', n=14, e=2.4, label=11)
    c.horn('tongue', [H(0, -.136, .30), H(0, -.100, .50), H(0, -.087, .66), H(0, -.080, .79)], [(0, .022 * L), (.55, .019 * L), (.86, .014 * L), (1, .004 * L)], 'jaw', 26, 16, kind='tongue', side=False, flat=2.4, up=tuple(c.hy))
    gum([(.006, -.052, .846), (.024, -.057, .822), (.042, -.066, .775), (.064, -.072, .690), (.084, -.075, .590), (.096, -.078, .490)], 'head')
    gum([(.006, -.070, .826), (.024, -.073, .806), (.035, -.074, .760), (.044, -.080, .670), (.054, -.085, .590), (.064, -.091, .500)], 'jaw', .0095)
    c.close()

    def tooth(path, r, on, flat=.75):
        c.horn('tooth', [H(*p) for p in path], [(0, r * L), (.45, r * .72 * L), (.80, r * .34 * L), (1, .0006)], on, 12, 9, kind='tooth', flat=flat)

    tooth([(.044, -.062, .778), (.049, -.086, .788), (.047, -.106, .776)], .0118, 'head')                     # the upper fangs, curved back
    tooth([(.031, -.084, .805), (.038, -.054, .818), (.036, -.028, .808)], .0110, 'jaw')                      # the lower ones, in front of them
    for x, z_ in ((.006, .878), (.017, .870), (.027, .856)):
        tooth([(x, -.060, z_ - .024), (x * 1.04, -.070, z_ - .021), (x * 1.04, -.078, z_ - .025)], .0055 if x < .02 else .0068, 'head')
        tooth([(x * .9, -.067, z_ - .044), (x * .9, -.053, z_ - .040), (x * .9, -.042, z_ - .044)], .0048, 'jaw')
    for x, z_, ln in ((.062, .715, .024), (.074, .650, .034), (.086, .580, .052), (.094, .515, .027)):
        tooth([(x, -.072, z_), (x + .001, -.072 - ln * .6, z_ - .004), (x, -.072 - ln, z_ - .015)], .0105, 'head', .45)
    for x, z_, y, ln in ((.041, .705, -.077, .020), (.048, .645, -.082, .030), (.055, .570, -.086, .044), (.062, .510, -.090, .021)):
        tooth([(x, y, z_), (x + .001, y + ln * .6, z_ - .002), (x, y + ln, z_ - .010)], .0096, 'jaw', .45)


def cap(c, name, C, rb, f, sx, sy, half_x, half_y, r, on='head', rings=7, spokes=40, inner=0.):
    """A shallow cap on the ball round f: half angles to the side and up; inner: the share left open in the middle (a ring)."""
    P, F = [], []
    inner = max(inner, .03)
    for i in range(rings + 1):
        q = inner + (1 - inner) * i / rings
        for j in range(spokes):
            t = j / spokes * 2 * np.pi
            d = unit(f + sx * np.tan(half_x * q) * np.cos(t) + sy * np.tan(half_y * q) * np.sin(t))
            P.append(C + d * rb * r)
    for i in range(rings):
        for j in range(spokes):
            a, b, d_, e = i * spokes + j, i * spokes + (j + 1) % spokes, (i + 1) * spokes + j, (i + 1) * spokes + (j + 1) % spokes
            F += [(a, b, e), (a, e, d_)]
    if inner <= .03:
        hub = len(P)
        P.append(C + unit(f) * rb * r)
        F += [(hub, (j + 1) % spokes, j) for j in range(spokes)]
    P, F = np.array(P), np.array(F)
    a = P[F] - C
    vol = np.einsum('ij,ij->i', a[:, 0], np.cross(a[:, 1], a[:, 2])).sum()
    c.part(name, P, F if vol > 0 else F[:, ::-1], on, name, True)


def eyes(c):
    """A fox's eye: a ball set in under the brow, one soft ring of lid lying on it, dark at its margin; an amber iris that fills the opening and a dark pupil, higher than wide."""
    H, L = c.H, c.L
    E, R = H(*EYE), ER * L
    f = unit(V(.60, .030, .80))          # the opening looks out to the side, the iris in it more to the front
    g = unit(V(.48, .015, .877))
    up = unit(c.hy - f * (c.hy @ f))
    sd = unit(np.cross(up, f))
    sd = sd if sd[0] > 0 else -sd
    s = np.radians(SLANT)
    sl, ul = sd * np.cos(s) + up * np.sin(s), up * np.cos(s) - sd * np.sin(s)
    C, rb = E - f * R * .47, R * .96

    def ring(k, r, n=44):          # round the opening, k times as wide, on the ball r times as big
        w = np.linspace(0, 2 * np.pi, n)
        t = np.cos(w)
        h = np.where(w <= np.pi, lid_top(t), lid_low(t))
        return [C + unit(f + sl * np.tan(a * HALF * min(k, 1.7)) + ul * b * k) * rb * r for a, b in zip(t, h)]

    c.add([C - f * R * .30], [R * 1.05], on='head', k=.040 * L, label=3)          # nothing hollow behind the ball
    for wide, high, r, w in ((1.10, .72, .95, .17),):          # the face closes softly round it (ovals: a ring with corners tears the skin at the bridge of the nose)
        t = np.linspace(0, 2 * np.pi, 44)
        c.add([C + unit(f + sl * np.tan(wide) * np.cos(b) + ul * np.tan(high) * np.sin(b)) * rb * r * (1 - .10 * max(-np.cos(b), 0)) for b in t], R * w * (1 - .62 * np.clip(np.sin(t), 0, 1)), on='head', k=.050 * L, up=tuple(f), label=3)
    c.cut([C, C + f * R * 1.40], [rb * .78, rb * 1.00], [rb * .55, rb * .70], [rb * .50, rb * .66], on='head', k=.020 * L, up=ul, n=6)
    c.add(ring(1.08, 1.010), R * .060, on='head', k=.010 * L, up=tuple(f), label=3)          # the lid itself
    cap(c, 'eye', C, rb, f, sd, up, 1.16, .90, .996, rings=14, spokes=48)
    cap(c, 'iris', C, rb, g, sd, up, .82, .82, 1.004, rings=26, spokes=96)
    cap(c, 'pupil', C, rb, g, sd, up, *PUPIL, 1.008, rings=10, spokes=64)
    q = unit(g + up * .25 + sd * .17)          # the light in it
    cap(c, 'spark', C, rb, q, sd, up, .070, .082, 1.012, rings=5, spokes=32)
    c.eye_at = (C, rb, g, sd, up)
    c.lids = (C, f, sl, ul)


# the leather from the side: (z, y) round its middle, as the photograph shows it: the upper edge slants up and back over the bridge, blunt in front, the lower edge runs back under the lip
LEATHER = A([(-.056, .050), (-.026, .046), (.006, .038), (.035, .026), (.049, .010), (.047, -.012), (.036, -.038), (.012, -.058), (-.022, -.055), (-.056, -.042), (-.074, .000), (-.072, .034)])
NOSTRIL = A([(.0235, -.002, .046), (.033, -.010, .040), (.045, -.012, .026), (.053, -.005, .008), (.056, .004, -.008)])          # a comma: round in front, a thin tail back round the wing


def _outline():
    """How far the leather's outline is from its middle, seen from the side, at 721 angles from -180 to 180 degrees."""
    turn_ = np.unwrap(np.arctan2(LEATHER[:, 1], LEATHER[:, 0]))
    o_ = np.argsort(turn_)
    far, angle = np.hypot(*LEATHER.T)[o_], turn_[o_]
    fine = np.linspace(-np.pi, np.pi, 721)
    edge = np.interp(fine, np.r_[angle - 2 * np.pi, angle, angle + 2 * np.pi], np.r_[far, far, far])
    soft = np.exp(-(np.arange(-40, 41) / 15.) ** 2)
    return fine, np.convolve(np.r_[edge[-41:-1], edge, edge[1:41]], soft / soft.sum(), 'valid')


def in_leather(h):
    """For places in written head coordinates: 0 in the middle of the nose, 1 on its outline, more outside of it."""
    z, y = h[:, 2] - NOSE[2], carry(h[:, 1], h[:, 2]) - NOSE[1]
    return np.maximum(np.hypot(z, y) / np.interp(np.arctan2(y, z), *_outline()), np.abs(h[:, 0]) / .066)


def nose(c):
    """The leather of the nose after its outline in the photograph: a block with soft corners, not a ball; a comma of a nostril to each side, a groove down the middle and the split below."""
    L, O = c.L, c.HR(*NOSE)
    fine, edge = _outline()
    m, n = 130, 150
    u, w = np.linspace(-1, 1, m)[1:-1], np.arange(n) / n * 2 * np.pi - np.pi          # u from one side to the other, w round the outline
    x = np.sign(u) * np.abs(u) ** .9
    r = (1 - np.abs(x) ** 2.7) ** (1 / 2.7)
    zz, yy = (r[:, None] * (edge_ := np.interp(w, fine, edge))[None] * g(w)[None] for g in (np.cos, np.sin))
    wide = .065 * (1 - .30 * ramp(-yy, .012, .058) - .20 * ramp(yy, .020, .050)) * (1 - .10 * ramp(zz, .0, .05))
    P = np.stack([x[:, None] * wide, yy, zz], -1).reshape(-1, 3)
    P = np.vstack([P, [-.065, 0, 0], [.065, 0, 0]])
    inward = -P * (1.6, 1, 1)
    inward /= np.linalg.norm(inward, axis=1, keepdims=True)
    q = np.abs(P) * (1, 0, 0) + P * (0, 1, 1)
    best, at = np.full(len(q), 9.), np.zeros(len(q))
    for i, (a, b) in enumerate(zip(NOSTRIL[:-1], NOSTRIL[1:])):
        t = np.clip((q - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
        d = np.linalg.norm(q - a - t[:, None] * (b - a), axis=1)
        best, at = np.where(d < best, d, best), np.where(d < best, (i + t) / (len(NOSTRIL) - 1), at)
    broad = np.interp(at, [0, .30, .62, 1], [.0080, .0092, .0052, .0028])
    aside = ramp(np.abs(P[:, 0]), .034, .054)[:, None]          # the hole goes straight in, its tail in from the side
    deep = np.concatenate([-np.sign(P[:, :1]) * aside, .15 * (1 - aside), -(1 - .7 * aside)], 1)
    P = P + deep / np.linalg.norm(deep, axis=1, keepdims=True) * (np.interp(at, [0, .3, .65, 1], [.022, .026, .012, .003]) * np.exp(-(best / broad) ** 4))[:, None]
    P = P - inward * (.0035 * np.exp(-((best - broad * 1.9) / (broad * .8)) ** 2) * (1 - at))[:, None]          # the wing round it stands up a little
    front = ramp(P[:, 2], .0, .03)
    P = P + inward * ((.0045 * np.exp(-(P[:, 0] / .0040) ** 2) + .010 * np.exp(-(P[:, 0] / .0050) ** 2) * ramp(-P[:, 1], .020, .045)) * front)[:, None]
    F = []
    rows = m - 2
    for i in range(rows - 1):
        for j in range(n):
            a, b, d, e = i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j
            F += [(a, b, d), (a, d, e)]
    F += [(rows * n, (j + 1) % n, j) for j in range(n)] + [(rows * n + 1, (rows - 1) * n + j, (rows - 1) * n + (j + 1) % n) for j in range(n)]
    P, F = O + (P[:, :1] * V(1, 0, 0) + P[:, 1:2] * c.hy + P[:, 2:] * c.hz) * L, np.array(F)
    t = P[F] - O
    vol = np.einsum('ij,ij->i', t[:, 0], np.cross(t[:, 1], t[:, 2])).sum()
    c.part('nose', P, F if vol > 0 else F[:, ::-1], 'head', 'nose', False)


def ears(c, q):
    """An ear: at its foot nearly a tube that wraps the corner of the skull and opens forward and out, above it a cup, then a rounded tip. The outer edge runs down the side of the head and is lost
    in the fur there; the inner edge in the hair of the forehead."""
    H, L = c.H, c.L
    e = q['ear']
    o, t = c.HR(*e['base']), c.HR(*e['tip'])
    long = float(np.linalg.norm(t - o))
    X = (t - o) / long
    out = e['out']
    face = unit(V(out, 0, 0) + c.hz * np.sqrt(1 - out * out) + c.hy * .02)
    Z = unit(face - X * (face @ X))
    S = unit(np.cross(X, Z))
    S = S if S[0] > 0 else -S          # S: towards the outer edge
    W = e['wide'] * L

    def width(v):
        v = np.clip(v, 0, 1)
        s = np.clip((v - .30) / .70, 0, 1)
        return np.where(v < .30, W * (.70 + .30 * np.sin(v / .30 * np.pi / 2)), W * np.maximum(1 - s ** 2.0, 0) ** .68) + .004

    fine = np.linspace(-.3, 1.3, 321)
    soft = np.exp(-(np.arange(-24, 25) / 11.) ** 2)
    soft /= soft.sum()
    even = lambda xs, ys: np.convolve(np.pad(np.interp(fine, xs, ys), 24, mode='edge'), soft, 'valid')          # noqa: E731  a table without corners
    SPAN, DEEP = even([0, .12, .25, .42, .65, 1], [310, 275, 222, 172, 146, 130]), even([0, .2, .4, .7, 1], [.76, .64, .50, .38, .30])

    def surf(v, a):
        """v 0 foot .. 1 tip, a -1 inner edge .. 1 outer edge (arrays of one shape) -> place, the direction out of the back of the ear."""
        v, a = np.broadcast_arrays(np.asarray(v, float), np.asarray(a, float))
        w = width(v)
        span = np.radians(np.interp(v, fine, SPAN))
        ph = a * span / 2
        rx = w / np.sin(np.minimum(span, np.pi) / 2)
        rz = w * np.interp(v, fine, DEEP)
        mid = o + X * (long * v)[..., None] - Z * (.055 * long * np.sin(np.clip(v, 0, 1) * np.pi))[..., None]
        p = mid + S * (rx * np.sin(ph))[..., None] - Z * (rz * np.cos(ph))[..., None]
        n = S * (np.sin(ph) / rx)[..., None] - Z * (np.cos(ph) / rz)[..., None]
        return p, n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)

    def thick(v, a):
        return .024 * L * (1 - .50 * np.clip(v, 0, 1)) * (.55 + .45 * np.sqrt(np.maximum(1 - a ** 2, 0)))

    rows, cols = 70, 57
    v = np.linspace(-.10, 1.0, rows)[:, None] * np.ones((1, cols))
    a = np.sin(np.linspace(-1, 1, cols) * np.pi / 2)[None] * np.ones((rows, 1))
    p, n = surf(v, a)
    th = thick(v, a)[..., None]
    fold = np.exp(-((a + .34 + .16 * v) / .07) ** 2) * ramp(v, .05, .20) * ramp(.80 - v, 0, .3)          # the ridge inside, along the inner half
    inner = p - n * th / 2 - n * (fold * .022 * L)[..., None]
    P = np.concatenate([p + n * th / 2, inner[:, ::-1]], 1).reshape(-1, 3)
    k = 2 * cols
    F = np.array([f for i in range(rows - 1) for j in range(k) for f in ((i * k + j, i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k), (i * k + j, (i + 1) * k + (j + 1) % k, (i + 1) * k + j))])
    last, hub = (rows - 1) * k, len(P)          # the tip is closed
    P = np.concatenate([P, P[last:last + k].mean(0)[None]])
    F = np.concatenate([F, [(last + j, last + (j + 1) % k, hub) for j in range(k)]])
    tri = P[F]
    vol = np.einsum('ij,ij->i', tri[:, 0] - o, np.cross(tri[:, 1] - o, tri[:, 2] - o)).sum()
    c.part('earbowl', P, F if vol > 0 else F[:, ::-1], 'ear_L', 'earbowl', True)
    c.add([c.HR(.185, .120, .190), c.HR(.232, .170, .205)], A([.100, .084]) * L, A([.080, .064]) * L, A([.090, .076]) * L, on='head', k=.070 * L, up=c.hz, n=12, label=3)          # the muscle at its root
    c.ear = dict(surf=surf, thick=thick, X=X, Z=Z, S=S, o=o, long=long)


def head(c, q):
    use(q['face'])
    H0, L = headframe(c)

    def real(x, y, z):          # places on the real outline
        return H0(x, y, .5 + (z - .5) * SNOUT if z > .5 else z)

    c.HR, c.H = real, lambda x, y, z: real(x, float(carry(y, z)), z)

    def a(P, side, up=None, down=None, k=.05, on='head', e=2.0, label=3, **kw):
        up = side if up is None else up
        c.add([real(*p) for p in P], A(side) * L, A(up) * L, A(up if down is None else down) * L, on=on, k=k * L, up=c.hy, label=label, e=e, **kw)

    # Skull and snout between the top and the line of the mouth. The tool makes a ball of every section, so no section may be larger than the way to the nearest outline, or it swells out over a slope:
    # the skull's own stroke stays inside, and the forehead is a second one that runs along under the outline
    drawn = lambda z: np.where(np.asarray(z) > .5, .5 + (np.asarray(z) - .5) * SNOUT, z)          # noqa: E731
    fine = np.linspace(0, 1.0, 401)
    soft = np.exp(-(np.arange(-14, 15) / 6.) ** 2)
    level = lambda T: np.convolve(np.pad(np.interp(fine, drawn(KNOTS[:, 0]), T), 14, mode='edge'), soft / soft.sum(), 'valid')          # noqa: E731
    roof, floor = np.stack([fine, level(REAL[:, 3])], 1), np.stack([fine, level(REAL[:, 1]) + .004], 1)
    near = lambda z, y, line: float(np.hypot(line[:, 0] - z, line[:, 1] - y).min())          # noqa: E731

    def b(P, side, up, down, k, n):
        c.add([H0(*p) for p in P], A(side) * L, A(up) * L, A(down) * L, on='head', k=k * L, up=c.hy, label=3, n=n)

    rows = [(.06, .230, .16), (.16, .254, .165), (.25, .264, .165), (.34, .254, .160), (.43, .226, .140), (.50, .187, None), (.55, .148, None), (.60, .118, None), (.66, .100, None), (.72, .092, None), (.78, .085, None), (.84, .076, None), (.895, .063, None)]
    zs = drawn([r[0] for r in rows])
    P = [(0, .035 - .130 * z_, z) for (z_, *_), z in zip(rows, zs)]
    b(P, [r[1] for r in rows], [near(z, y, roof) for _, y, z in P], [r[2] or near(z, y, floor) for r, (_, y, z) in zip(rows, P)], .06, 70)
    rows = np.array([(.10, .130, .185), (.22, .140, .200), (.34, .140, .195), (.43, .130, .170), (.50, .112, .132), (.56, .092, .098), (.62, .076, .076), (.68, .066, .064), (.75, .054, .054), (.82, .042, .044)])          # where on the outline, how deep under it, half width
    way = np.gradient(roof, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    at = np.array([np.interp(drawn(rows[:, 0]), fine, v) for v in (roof[:, 1], way[:, 0], way[:, 1])]).T
    P = [(0, y - tz * r, z + ty * r) for z, (y, tz, ty), r in zip(drawn(rows[:, 0]), at, rows[:, 1])]
    b(P, rows[:, 2], rows[:, 1], rows[:, 1], .045, 60)
    a([(.085, .205, .385), (.110, .215, .290), (.120, .210, .170)], [.090, .105, .110], [.074, .090, .085], [.10, .11, .11], .080, n=14)          # the corners of the crown, where the ears stand
    a([(.090, .153, .548), (.146, .157, .505), (.192, .127, .435)], [.024, .034, .046], [.018, .028, .040], [.016, .025, .036], .055, n=14)          # the brow over the eye
    a([(.108, -.012, .575), (.165, .002, .490), (.203, .002, .390), (.205, .000, .280)], [.042, .068, .088, .096], [.038, .056, .080, .095], [.056, .080, .100, .110], .080, n=18)          # the cheek bone, out and back from under the eye
    c.cut([real(.178, .088, .585), real(.150, .050, .670)], A([.040, .026]) * L, A([.036, .024]) * L, A([.034, .024]) * L, on='head', k=.055 * L, up=c.hy, n=8)          # the hollow before the eye: from the front one sees into it
    a([(.095, -.110, .520), (.140, -.125, .400), (.150, -.130, .270)], [.062, .092, .110], [.055, .080, .100], [.056, .085, .105], .075, n=14)          # the muscle of the jaw
    a([(.056, -.105, .755), (.047, -.098, .862)], [.058, .048], [.052, .044], [.052, .036], .060, n=8)          # the whisker pad
    a([(.056, -.112, .755), (.068, -.110, .670), (.090, -.104, .580), (.112, -.098, .490)], [.034, .034, .038, .044], [.050, .054, .056, .056], [.036, .034, .034, .036], .050, n=16)          # the side of the snout comes down to the lip without a gap
    a([(0, -.108, .898), (.030, -.112, .884)], [.020, .018], [.018, .018], [.018, .016], .025, n=6)          # the upper lip under the nose
    a([(0, -.215, .43), (0, -.285, .27), (0, -.390, .10), (0, -.480, -.06)], [.085, .135, .155, .165], [.080, .120, .140, .140], k=.075, n=18)          # the throat: the neck grows out from under the jaw
    a([(0, -.100, .16), (0, -.170, .00), (0, -.240, -.16)], [.180, .175, .170], [.130, .140, .150], k=.080, n=12)          # nothing open between the skull and the neck
    a([(.088, -.040, .590), (.066, -.052, .690)], [.052, .044], [.056, .046], [.056, .046], .080, n=8)          # the snout grows out of the cheek without a crease
    mouth(c)
    eyes(c)
    nose(c)
    ears(c, q)
