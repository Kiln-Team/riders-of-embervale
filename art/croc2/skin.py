# SPDX-License-Identifier: MIT
"""skin.py: the crocodile's skin: guide lines of skull, neck, trunk and tail, then what has grown on it: bone skin on the skull, cracked jaws, round scales, raised plates."""
import numpy as np
from net import A, Cells, Tube, bell, calm, ease, edges, noise, normals, pchip, refine, seeds, unit

EYE, SMALL = A(.176, 1.058, 2.291), .70          # the old ball was .0725 thick; a crocodile's is smaller
BALL = .0725 * SMALL
LONG = unit(A(0., -.0698, .9976))          # the line the lids turn about
UP, LOW = 60., -47.                        # degrees round it where the skin's edge lies above and below the ball

HEAD = [          # z, top, upper edge, upper side, lip, jaw's side, lower edge, bottom
    (1.55, 1.060, (.210, 1.045), (.355, .955), (.405, .820), (.385, .690), (.210, .575), .550),
    (1.74, 1.046, (.200, 1.040), (.335, .955), (.398, .835), (.388, .700), (.215, .590), .562),
    (1.84, 1.054, (.204, 1.060), (.322, .965), (.392, .860), (.385, .720), (.220, .596), .568),
    (1.90, 1.076, (.212, 1.100), (.314, .985), (.386, .900), (.386, .745), (.226, .582), .552),
    (2.02, 1.074, (.197, 1.098), (.294, .985), (.366, .902), (.368, .750), (.216, .584), .556),
    (2.15, 1.062, (.180, 1.119), (.279, .993), (.343, .870), (.341, .738), (.198, .594), .570),
    (2.29, 1.050, (.166, 1.131), (.250, 1.030), (.318, .826), (.309, .724), (.178, .606), .588),
    (2.40, 1.022, (.146, 1.086), (.240, .990), (.295, .809), (.285, .715), (.162, .622), .606),
    (2.50, .980, (.118, 1.020), (.212, .944), (.270, .803), (.258, .711), (.147, .628), .614),
    (2.62, .944, (.100, .958), (.182, .906), (.240, .808), (.228, .711), (.131, .635), .621),
    (2.80, .915, (.085, .921), (.154, .888), (.203, .818), (.192, .715), (.112, .646), .632),
    (2.96, .900, (.078, .902), (.146, .873), (.194, .800), (.180, .712), (.104, .652), .640),
    (3.09, .892, (.070, .892), (.120, .872), (.152, .826), (.157, .726), (.095, .659), .648),
    (3.17, .894, (.073, .903), (.126, .877), (.161, .806), (.148, .722), (.089, .665), .655),
    (3.24, .896, (.069, .903), (.121, .871), (.152, .796), (.136, .721), (.080, .672), .664),
    (3.29, .880, (.056, .880), (.100, .852), (.123, .796), (.108, .727), (.063, .685), .678),
    (3.325, .853, (.033, .850), (.058, .831), (.070, .802), (.060, .749), (.035, .710), .704),
    (3.345, .800, (.001, .800), (.001, .799), (.001, .797), (.001, .794), (.001, .792), .792)]
BODY = [          # z, top, bottom, half width, how square the upper edge is
    (-4.41, .545, .455, .004, .5), (-4.30, .575, .400, .018, .5), (-4.0, .690, .290, .035, .5), (-3.6, .800, .215, .055, .5), (-3.0, .868, .205, .095, .5), (-2.4, .955, .285, .165, .55), (-1.8, 1.00, .385, .265, .62), (-1.5, 1.045, .395, .405, .68),
    (-1.2, 1.13, .355, .560, .74), (-.6, 1.225, .290, .630, .78), (0., 1.240, .290, .640, .78), (.6, 1.215, .355, .545, .76), (.9, 1.18, .385, .585, .72), (1.2, 1.125, .430, .480, .68)]
TEETH_UP = [(3.302, .50, .030), (3.268, .62, .040), (3.222, 1.0, .062), (3.172, .66, .044), (3.052, .52, .030), (3.018, .74, .044), (2.972, 1.05, .064), (2.922, .84, .050), (2.876, .62, .036), (2.832, .54, .032), (2.786, .66, .038), (2.736, .84, .048), (2.686, .86, .048), (2.638, .68, .038), (2.592, .56, .032), (2.548, .52, .028), (2.506, .46, .025), (2.466, .42, .022), (2.428, .38, .018)]          # z, width, length out of the lip
TEETH_LOW = [(3.286, .50, .024), (3.246, .55, .026), (3.106, 1.0, .056), (3.074, .5, .020), (2.996, .5, .015)]


def tube():
    u, G, Z = [], [], []
    for z, t, b, w, s in BODY:
        h = t - b
        u.append(z), Z.append(z)
        G.append([(0, t), (s * .72 * w, t - .035 * h), (.86 * w, t - .19 * h), (w, t - .48 * h), (.90 * w, t - .76 * h), (.52 * w, b + .05 * h), (0, b)])
    for z, t, *m, b in HEAD:
        u.append(z), Z.append({3.29: 3.283, 3.325: 3.318, 3.345: 3.334}.get(z, z))
        G.append([(0, t), *m, (0, b)])
    return Tube(u, G, Z)


def round_eye(P):
    """Distance from the ball's middle, degrees round the lids' line (0 outwards, 90 up), degrees along it."""
    s = np.where(P[:, 0] >= 0, 1., -1.)
    d = P * np.stack([s, 0 * s + 1, 0 * s + 1], 1) - EYE
    r = np.linalg.norm(d, axis=1)
    l = d @ LONG
    up = np.cross(LONG, A(1., 0, 0)); out = np.cross(up, LONG)
    f = np.degrees(np.arctan2(d @ up, d @ out))
    return r, f, np.degrees(np.arcsin(np.clip(l / np.maximum(r, 1e-6), -1, 1)))


def sight(P):
    """Degrees along and across the slit, seen from its own middle: the eye looks outwards and a little forward."""
    s = np.where(P[:, 0] >= 0, 1., -1.)
    d = unit(P * np.stack([s, 0 * s + 1, 0 * s + 1], 1) - EYE)
    up = np.cross(LONG, A(1., 0, 0)); out = np.cross(up, LONG)
    t, b = np.radians(25.), np.radians(6.)
    f = np.cos(t) * out + np.sin(t) * LONG; g = np.cross(up, f)
    f, up = np.cos(b) * f + np.sin(b) * up, np.cos(b) * up - np.sin(b) * f
    return np.degrees(np.arctan2(d @ g, d @ f)) * (-1 if g @ LONG < 0 else 1), np.degrees(np.arcsin(np.clip(d @ up, -1, 1)))


def opening(P):
    """< 1 inside the lids' slit, 1 on the skin's edge: almost straight under the brow, round below."""
    r, f, l = round_eye(P)
    al, be = sight(P)
    el = be; be = be + .10 * al * ease(be, -4, 22)          # the brow comes down towards the nose
    e = np.where(be > 0, 2.7, 2.0)
    o = ((np.abs(al) / 60.) ** e + (np.abs(be) / np.where(be > 0, 27., 45.)) ** e) ** (1 / e)
    return o, r, el, al          # the last two: degrees across and along the slit


def size(u, v, P):
    a = np.abs(v) * 6
    s = np.interp(u, [-4.4, -2.4, -1.5, 0, 1., 1.5, 1.75, 1.95, 3.35], [.018, .014, .011, .0080, .0070, .0056, .0044, .0034, .0031])
    s = np.where((a < 1.9) & (u > .7) & (u < 1.8), np.minimum(s, .0046), np.where((a < 1.7) & (u > -1.6) & (u < .8), np.minimum(s, .0062), s))
    low = ease(a, 3.7, 4.6)
    s = s * (1 + 1.9 * low) * (1 + .5 * ease(a, 2.6, 3.4) * (u < 1.7))
    s = np.where((a > 2.95) & (a < 3.24) & (u > 1.98), np.minimum(s, .0026), s)
    o, r, _, _ = opening(P)
    return np.where((o > .80) & (o < 1.7) & (r < .13), np.minimum(s, .0027), s)


def widen(x, a, b):
    return np.sqrt(((x - a) / b) ** 2 + 1e-6)


def form(P, N, u, a, side):
    """The big forms that are not in the guide lines. Returns the lift along N."""
    x, z = np.abs(P[:, 0]), P[:, 2]
    head = ease(u, 1.86, 1.93)
    d = -.010 * bell(x - .085, .042) * bell(z - 2.03, .070) * head                                    # the two hollows of the skull's table
    d += .011 * bell(a - .98, .13) * ease(z, 1.87, 1.92) * (1 - ease(z, 2.36, 2.44))                   # its raised rim
    d -= .023 * bell(a - 1.40 + .5 * (z - 2.05), .085) * ease(z, 1.90, 1.95) * (1 - ease(z, 2.14, 2.20)) * (a > 1)         # the slit of the ear under it
    d += .010 * bell(a - 1.64 + .5 * (z - 2.05), .12) * ease(z, 1.93, 1.98) * (1 - ease(z, 2.10, 2.17))                    # and the flap that shuts it
    d += (.011 * bell(a - 1.0, .22) * ease(z, 2.40, 2.47) * (1 - ease(z, 2.62, 2.90)))                    # the ridge from the eye forward
    d += .010 * bell(x, .040) * bell(z - 2.60, .075) + .004 * bell(x, .022) * ease(z, 2.66, 2.72) * (1 - ease(z, 3.0, 3.1))
    d -= .007 * bell(x - .045, .018) * ease(z, 2.66, 2.74) * (1 - ease(z, 2.95, 3.08))
    r = np.hypot(x / .062, (z - 3.205) / .056)
    d += .013 * (1 - ease(r, .55, 1.15)) * (a < 2)                                                       # the nostrils' mound
    n = np.hypot((x - .031 + 9. * (z - 3.214) ** 2 - .22 * (z - 3.214)) / .0095, (z - 3.214) / .025)
    d -= .026 * (1 - ease(n, .55, 1.2)) * (a < 2)
    d += .0075 * bell(n - 1.75, .45) * (a < 2)
    d += .016 * bell(a - 4.0, .55) * bell(z - 1.93, .13)                                                 # the jaw's muscle
    d += .017 * ease(a, 2.15, 2.62) * (1 - ease(a, 2.93, 3.02)) * ease(z, 1.90, 2.02) * (1 - ease(z, 2.30, 2.50))          # the cheek hangs over the mouth's corner
    d -= .008 * bell(a - 2.10, .12) * ease(z, 1.93, 2.05) * (1 - ease(z, 2.25, 2.42))
    return d


def lips(u, a):
    """Every tooth pushes its own swelling into the lip; the lip hangs lower round the big ones."""
    d, hang = np.zeros(len(u)), np.zeros(len(u))
    for (z, w, l) in TEETH_UP:
        b = bell(u - z, .0115 + .0085 * w)
        d += (.0150 * w * b - .0035 * bell(u - z - .023, .006)) * ease(a, 2.12, 2.70) * (1 - ease(a, 3.0, 3.12)); hang += (.004 + .008 * w) * w * b * ease(a, 2.55, 2.95) * (1 - ease(a, 3.04, 3.16))
    for z, h, w in ((3.224, .0170, .021), (2.974, .0215, .023), (2.918, .0100, .015), (2.735, .0150, .020), (2.682, .0085, .014), (3.268, .0070, .014)):          # the pockets of the biggest teeth, no two alike
        e = np.hypot((u - z) / w, (a - 2.70) / .30); d += h * np.exp(-e ** 2.6) * (1 - ease(a, 3.0, 3.12)); d -= .34 * h * bell(u - z + 1.42 * w, .0060) * ease(a, 2.25, 2.7) * (1 - ease(a, 3.0, 3.1))
        hang += .38 * h * bell(u - z, w * .8) * ease(a, 2.55, 2.95) * (1 - ease(a, 3.04, 3.16))
    for (z, w, l) in TEETH_LOW:
        d += .008 * w * bell(u - z, .013 + .009 * w) * ease(a, 3.2, 3.4) * (1 - ease(a, 3.5, 4.2))
    d += .013 * bell(u - 3.106, .015) * ease(a, 3.28, 3.50) * (1 - ease(a, 3.62, 4.2))          # the gum round the long lower tooth
    return d, hang


def plates():
    """The raised plates: z, x along the skin from the middle, half length, half width, height, keel."""
    r, out = np.random.default_rng(5), []
    for x, w in ((.052, .044), (.150, .048), (.245, .042)):                                             # a small row right behind the skull
        for s in (1, -1):
            out.append((1.735 + .02 * r.normal() - .10 * (x - .05), s * x, .042, w, .017, .020))
    for z, x, l, w, h, k in ((1.500, .078, .082, .072, .030, .040), (1.485, .222, .070, .062, .024, .034), (1.340, .082, .078, .076, .028, .038), (1.335, .215, .052, .046, .018, .022), (1.415, .335, .046, .040, .015, .018), (1.60, .175, .035, .034, .012, .014)):
        for s in (1, -1):
            out.append((z + .010 * r.normal(), s * (x + .006 * r.normal()), l, w, h * r.uniform(.9, 1.1), k * r.uniform(.85, 1.15)))
    z, i = 1.16, 0
    while z > -1.62:                                                                                    # rows across the back, square and close
        n = int(np.interp(z, [-1.6, -1.2, -.6, .3, .9, 1.16], [2, 3, 4, 4, 3, 2])); l = .0735
        w = np.interp(z, [-1.6, -1., 0, .8, 1.16], [.070, .072, .078, .074, .070])
        for k in range(n):
            for s in (1, -1):
                if k == n - 1 and r.random() < .22:
                    continue
                e = k / max(n - 1, 1)
                out.append((z + .008 * r.normal() - .012 * k, s * (w * (2 * k + 1.02) + .004 * r.normal()), l * (1 - .16 * e) * r.uniform(.92, 1.), w * (.955 - .15 * e * (k > 1)) * r.uniform(.94, 1.), (.021 - .006 * e) * r.uniform(.85, 1.15), (.030 - .008 * (k == 0) + .006 * (k == 1)) * r.uniform(.75, 1.25)))
        z -= .156 * r.uniform(.96, 1.04); i += 1
    while z > -4.3:                                                                                     # on the tail two crests, then one
        l = np.interp(z, [-4.3, -3, -1.6], [.040, .058, .072]); f = ease(z, -2.9, -2.4)
        if f > .3:
            for s in (1, -1):
                out.append((z, s * .070 * (.55 + .45 * f), l, .060, .016, np.interp(z, [-2.7, -1.6], [.085, .040]) * r.uniform(.9, 1.1)))
                out.append((z + .02, s * .185, l * .9, .050, .010, .014))
        else:
            out.append((z, 0., l, .055, .010, np.interp(z, [-4.3, -3.6, -2.8], [.045, .110, .115]) * r.uniform(.9, 1.1)))
        z -= 2.12 * l
    return np.array(out)


def lay(u, s, L, P):
    """Lift, keel, edge of the plates; s: the way along the skin from the middle of the back. Each is a low shield whose faces climb hollow to a worn blade."""
    h, keel, on, which = np.zeros(len(u)), np.zeros(len(u)), np.zeros(len(u)), np.full(len(u), -1)
    r = np.random.default_rng(9); rough = noise(P, .030, 210) * .07 + noise(P, .012, 211) * .035
    for i, (z, x, l, w, up, k) in enumerate(L):
        q = np.flatnonzero((np.abs(u - z) < 1.4 * l) & (np.abs(s - x) < 1.4 * w))
        if not len(q):
            continue
        t = r.normal(0, .08); du, ds = u[q] - z, s[q] - x
        p, c = (du + t * ds) / l, (ds - t * du) / w
        n = r.uniform(2.6, 3.8); e = (np.abs(p) ** n + np.abs(c) ** n) ** (1 / n) + rough[q]
        m = 1 - ease(e, .74, 1.05)
        back, off, bow = .5 - .5 * p, r.uniform(-.14, .14), r.uniform(-.12, .12)                          # the keel rises towards the tail
        cc = np.sqrt((c - off - bow * p) ** 2 + .0036) - .06
        blade = np.exp(-cc / .33) * .80 + .20 * np.exp(-(cc / .15) ** 2)
        way = ease(back, -.04, .78) * (1 - .8 * ease(back, .86, 1.03))
        chip = 1 - .22 * np.clip(noise(np.stack([p, 0 * p, 0 * p + i], 1), .42, 212), 0, 1)
        v = m * (up * (.52 + .20 * back) + k * 1.25 * blade * (.16 + .84 * way) * chip)
        b_ = v > h[q]
        h[q] = np.maximum(h[q], v); keel[q] = np.where(b_, np.exp(-(cc / .14) ** 2) * (.3 + .7 * way) * m, keel[q]); which[q] = np.where(b_ & (m > .02), i, which[q]); on[q] = np.maximum(on[q], m)
    return h, keel, on, which


def build(quick=False, start=-9., lay=lambda P: P):
    T_ = tube(); T = lambda u, v: lay(T_(u, v)); k = 2.0 if quick else 1.
    n = 48
    us = np.concatenate([np.arange(-4.41, -1.6, .07), np.arange(-1.6, 1.6, .05), np.arange(1.6, 3.3, .03), [3.305, 3.32, 3.332, 3.340, 3.345]])
    us = us[us >= start]; vs = np.linspace(-1, 1, n + 1)
    U, V = (x.ravel() for x in np.meshgrid(us, vs, indexing='ij'))
    i, j = (x.ravel() for x in np.meshgrid(np.arange(len(us) - 1), np.arange(n), indexing='ij'))
    q = np.stack([i * (n + 1) + j, i * (n + 1) + j + 1, (i + 1) * (n + 1) + j + 1, (i + 1) * (n + 1) + j], 1)
    F = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
    U, V, F = refine(T, U, V, F, lambda u, v, P: k * size(u, v, P), 6)
    key = np.round(np.stack([U, np.where(np.abs(np.abs(V) - 1) < 1e-9, 1., V)], 1) / 1e-7).astype(np.int64)          # the seam under the belly shut
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    back = back.ravel(); U, V, F = U[first], V[first], back[F]
    P = T_(U, V); a = np.abs(V) * 6
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    if np.einsum('ij,ij->i', np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), P[F].mean(1) * [1, 1, 0] - [0, .75, 0]).mean() < 0:
        F = F[:, ::-1]
    return P, F, U, V, a
