# SPDX-License-Identifier: MIT
"""Hips, thighs, legs and feet anew: a heavy hunting reptile, after crocodile and monitor lizard. hind.py <clay.txt> [the surface of the forms alone]
The root of the tail is as thick as the hips and the back runs into it in one line; the great muscle comes out of the tail into a full thigh like a drop; a real calf and a heel; a broad sole, thick toes that taper, skin between them, claws that grow out of the flesh.
Clay strokes in metres at rest, left side, on the skeleton as it is. The surface is made by forge (`hind`), which runs over into the body's own skin before the hips and behind the root of the tail."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
from clayfile import Clay
from rig import A, unit, curve

Y = lambda *v: A(v, float)
#        z     half   top   low       her trunk and the root of her tail: at both ends the body's own measures, between them no waist and no box
TRUNK = [(.60, 1.20, 5.42, 2.16), (.10, 1.12, 5.24, 2.41), (-.30, 1.02, 5.08, 2.56), (-.70, .94, 4.89, 2.72), (-1.10, .88, 4.70, 2.83), (-1.50, .87, 4.55, 2.86), (-1.90, .87, 4.46, 2.85), (-2.30, .87, 4.39, 2.81), (-2.70, .87, 4.32, 2.77), (-3.10, .86, 4.25, 2.73), (-3.50, .83, 4.16, 2.69), (-3.90, .79, 4.04, 2.64), (-4.40, .72, 3.86, 2.56), (-5.00, .62, 3.66, 2.47), (-5.60, .54, 3.48, 2.42), (-6.20, .47, 3.35, 2.42)]


def clay():
    r = show.dragon().rig; Z = show.dragon().size; at = lambda n: A(r.head[r.i(n)]) * Z; tip = lambda n: A(r.tip[r.i(n)]) * Z; c = Clay(r, 1.); one = lambda P, R, k=.1, flat=1., up=(0, 1, 0), n=90, **kw: c.add(P, A(R, float) * flat, A(R, float), k=k, up=up, n=n, **kw)
    H, K, An, B = at('thigh_L'), at('lower_leg_L'), at('hind_foot_L'), tip('hind_foot_L'); T = A(TRUNK); mid = T[:, 2] * .52 + T[:, 3] * .48
    c.add(np.c_[0 * mid, mid, T[:, 0]], T[:, 1], T[:, 2] - mid, mid - T[:, 3], k=0, e=2.05, n=260)
    # the back's two straps, from the loins over the hips down the tail: no corner, a soft furrow between them
    one([Y(.30, 4.98, -.25), Y(.34, 4.72, -.85), Y(.36, 4.45, -1.5), Y(.38, 4.30, -2.2), Y(.38, 4.19, -3.0), Y(.34, 3.98, -3.8), Y(.26, 3.70, -4.6), Y(.16, 3.48, -5.4)], [.16, .22, .26, .28, .28, .24, .18, .10], .16)
    # the hip: broad and round, from the loins over the joint
    one([Y(.52, 4.34, -1.05), Y(.72, 4.12, -1.55), Y(.86, 3.92, -2.05), Y(.86, 3.74, -2.65), Y(.76, 3.58, -3.3)], [.20, .35, .43, .42, .30], .24, .92)
    # out of the tail into the thigh: the greatest muscle a crocodile has
    one([Y(.32, 3.06, -5.2), Y(.47, 3.10, -4.5), Y(.61, 3.17, -3.85), Y(.74, 3.24, -3.20), Y(.88, 3.22, -2.65), Y(1.04, 3.04, -2.15)], [.14, .30, .42, .49, .48, .38], .16, .88)
    one([Y(.22, 2.80, -4.7), Y(.34, 2.84, -3.9), Y(.46, 2.88, -3.1), Y(.66, 2.88, -2.4)], [.10, .20, .27, .26], .16, .9)
    # the thigh: one full drop, then what lies on it
    c.open(.11)
    c.tube([H + Y(.06, .26, .04), H + Y(.20, -.10, .12), H + (K - H) * .55 + Y(.12, .0, -.05), K + Y(.02, .02, .0)], [(0, .50, .66, .64), (.30, .58, .70, .72), (.62, .50, .56, .58), (.85, .35, .36, .39), (1, .26, .27, .28)], k=0, up=(0, 0, 1), n=50)
    one([Y(.80, 4.02, -1.42), Y(1.13, 3.66, -1.27), Y(1.32, 3.22, -1.19), Y(1.31, 2.84, -1.15), Y(1.22, 2.62, -1.20)], [.24, .39, .38, .26, .12], .17, .9, (0, 0, 1))                       # before: from the hip bone over the front to the knee cap
    one([Y(1.13, 3.94, -1.98), Y(1.46, 3.54, -1.90), Y(1.58, 3.12, -1.72), Y(1.43, 2.75, -1.48), Y(1.29, 2.52, -1.43)], [.29, .43, .38, .24, .10], .16, .74, (0, 0, 1))                     # outside: the broad sheet
    one([Y(1.08, 3.52, -2.76), Y(1.32, 3.12, -2.52), Y(1.33, 2.76, -2.17), Y(1.23, 2.49, -1.92), Y(1.17, 2.28, -1.94)], [.38, .43, .36, .25, .12], .10, .85, (0, 0, 1))                     # behind: down to the calf
    one([Y(.42, 3.02, -1.95), Y(.72, 2.92, -1.85), Y(.96, 2.74, -1.66), Y(1.06, 2.56, -1.50)], [.30, .36, .28, .16], .14, .9, (0, 0, 1))                                                     # inside
    c.close()
    # skin from the flank to the front of the thigh, and the one that hangs behind it
    one([Y(.80, 3.62, -.62), Y(1.00, 3.40, -.86), Y(1.12, 3.06, -1.02), Y(1.14, 2.78, -1.14)], [.10, .16, .14, .07], .26, .45); one([Y(.62, 2.92, -1.02), Y(.86, 2.80, -1.18), Y(1.02, 2.68, -1.28)], [.12, .15, .09], .22, .5)
    # knee
    c.add([K + Y(.03, .06, .15), K + Y(.02, -.08, .14)], [.135, .115], k=.10); c.add([K + Y(.15, .0, .03), K + Y(.14, -.12, .0)], [.12, .10], k=.10); c.add([K + Y(-.13, .0, .03)], [.12], k=.10)
    # shank: back is up and behind, the shin is before and below
    d = unit(An - K); L = np.linalg.norm(An - K); back = unit(np.cross(d, (1, 0, 0))); back = back if back[2] < 0 else -back; s = lambda t, x=0., b=0.: K + (An - K) * t + Y(x, 0, 0) + back * b
    c.open(.14)
    c.tube([s(-.02), s(.3), s(.65), s(1.)], [(0, .245, .25, .25), (.25, .24, .25, .23), (.6, .185, .19, .18), (.85, .155, .17, .165), (1, .165, .18, .18)], k=0, up=tuple(back), n=40)
    one([s(-.04, .07, .10), s(.18, .12, .25), s(.38, .10, .27), s(.60, .05, .205), s(.80, .01, .185), s(1.04, .0, .205)], [.17, .29, .275, .165, .082, .062], .055, .85, tuple(back)); one([s(.02, -.09, .10), s(.22, -.12, .22), s(.43, -.08, .225), s(.66, -.02, .175)], [.15, .235, .215, .09], .055, .85, tuple(back))   # the calf, outer and inner belly, and its sinew
    one([s(.0, .12, -.06), s(.25, .15, -.03), s(.55, .10, -.05), s(.9, .03, -.10)], [.11, .15, .11, .05], .06, .9, tuple(back)); one([s(.02, -.03, -.17), s(.4, -.03, -.17), s(.85, -.01, -.14)], [.08, .075, .06], .07, 1., tuple(back))                                             # outside, and the edge of the shin
    c.close()
    # heel and instep
    m = lambda t, x=0., b=0.: An + (B - An) * t + Y(x, 0, 0) + n2 * b; n2 = unit(np.cross(unit(B - An), (1, 0, 0))); n2 = n2 if n2[2] > 0 else -n2                                  # b: before
    c.add([An + back * .20 + d * -.02, An + back * .13 + d * .06, m(.16, 0, -.13), m(.40, 0, -.12)], [.080, .125, .105, .06], [.075, .11, .10, .06], k=.09, n=16, up=tuple(back)); c.add([An + Y(.115, .02, .03)], .098, k=.09); c.add([An + Y(-.105, .02, .03)], .098, k=.09)
    c.open(.12)
    c.tube([m(0), m(.35), m(.72), B + Y(0, .06, -.02)], [(0, .175, .19, .17), (.3, .195, .18, .175), (.65, .255, .185, .195), (1, .35, .20, .21)], k=0, up=tuple(n2), n=40)
    for x, w in ((-.13, .9), (.02, 1.), (.16, .92)): one([m(.05, x * .5, .125), m(.5, x * .9, .125), m(.95, x * 1.5, .135)], [.045 * w, .055 * w, .06 * w], .07, 1., tuple(n2), 24)                                                                                                     # sinews that fan out to the toes
    c.close(); foot(c, r, Z, B); roots(c)
    return c


#        the line along which the wing's skin leaves the body: from under the arm round the armpit and along the flank, up over the hip before the thigh, where it runs out;  how far it reaches outwards, and how thick it is there
FOLD = [(3.05, 4.28, .16, .22, .13), (2.35, 4.08, .02, .42, .19), (1.75, 3.95, -.24, .56, .22), (1.34, 3.86, -.64, .54, .20), (1.20, 3.84, -1.03, .44, .16), (1.27, 3.88, -1.40, .30, .11), (1.36, 3.92, -1.76, .11, .05)]


def roots(c):
    """The wings grow out of the body: muscles that fan out from the arm over the shoulder blade into the back and the breast, and the skin's own fold along the flank. Label 7: laid onto the old body."""
    on = lambda P, R, k, up=(0, 1, 0), thin=1., e=2, n=70: c.add([Y(*p) for p in P], A(R, float), A(R, float) * thin, k=k, up=up, n=n, label=7, e=e)
    on([(1.55, 5.10, .98), (1.06, 5.20, .46), (.76, 5.07, -.10), (.54, 4.92, -.72), (.40, 4.79, -1.35)], [.28, .33, .29, .18, .07], .30)          # over the shoulder blade, down the back
    on([(2.50, 4.64, .52), (1.80, 4.76, .26), (1.22, 4.80, -.06), (.84, 4.74, -.55), (.60, 4.62, -1.15)], [.24, .32, .33, .24, .09], .26)        # out of the back into the arm from behind
    on([(2.60, 4.42, .40), (1.90, 4.36, .10), (1.34, 4.28, -.22), (1.02, 4.16, -.68), (.92, 4.10, -1.15)], [.24, .31, .31, .21, .08], .26)
    on([(1.20, 4.96, 2.34), (1.60, 4.86, 1.90), (2.15, 4.70, 1.45), (2.85, 4.66, .95)], [.14, .27, .30, .18], .30)                              # before: from the neck's root over the joint
    on([(1.30, 4.26, 2.38), (1.76, 4.27, 2.10), (2.30, 4.32, 1.86), (2.90, 4.40, 1.62)], [.22, .28, .24, .14], .24, thin=.8)      # the front skin's edge out of neck and breast
    F = A(FOLD); c.add(F[:, :3], F[:, 3], F[:, 4], k=.20, n=90, label=7, e=1.35)                                                                   # the fold


def foot(c, r, Z, B):
    g = np.random.default_rng(8); toes = [A(p) * Z for p in r.toes]; SOLE = .762; ln = lambda P, t: (lambda q: A([np.interp(t, np.arange(4), q[:, k]) for k in range(3)]))(A(P))          # t: 0 the root of a toe, 1 and 2 its joints, 3 the end
    # one broad sole under heel of the foot and roots of the toes
    c.add([B + Y(-.05, .02, -.24), B + Y(.0, .02, .02), B + Y(.02, .015, .30), B + Y(.03, .01, .56)], [.25, .41, .52, .50], [.16, .20, .14, .06], [.16, .172, .165, .14], k=.09, e=2.4, n=30)
    fat = ((.93, 1.00), (1.12, 1.06), (1.0, .96))                                         # how thick, how long the flesh of a toe is
    for k in range(3):
        P, (w, l) = toes[k], fat[k]; end = 2.62 + .16 * (l - 1); Q = [ln(P, t) for t in (.0, .5, 1., 1.5, 2., end)]; Q = [Y(q[0], 0, q[2]) for q in Q]; ru = A([.235, .215, .200, .150, .148, .088]) * w; rd = A([.17, .165, .168, .135, .145, .108]); rs = A([.250, .225, .218, .166, .172, .108]) * w; Q = [q + Y(0, SOLE + d, 0) for q, d in zip(Q, rd)]
        c.add(Q, rs, ru, rd, k=.075, e=2.15, n=60); d3 = unit((P[3] - P[2]) * (1, 0, 1)); side = Y(d3[2], 0, -d3[0])
        # knuckles, none like the next, and the fat pads she stands on
        for t, a, b in ((1., .140, .105), (2., .118, .088)): f = w * g.uniform(.92, 1.12); p = ln(P, t); y = SOLE + np.interp(t, (0, 1, 2, end), (.17 + ru[0], rd[2] + ru[2], rd[4] + ru[4], .25)); c.add([Y(p[0], y - .070, p[2]) - d3 * .05 + side * g.uniform(-.02, .02), Y(p[0], y - .075, p[2]) + d3 * .05], a * f, b * f, k=.055, n=6)
        for t, s in ((.55, 1.05), (1.45, .92), (2.32, .84)): p = ln(P, t + g.uniform(-.05, .05)); c.add([Y(p[0], SOLE + .062, p[2]) - d3 * .11 * s, Y(p[0], SOLE + .062, p[2]) + d3 * .09 * s], .165 * s * w, .085, .078, k=.04, n=6)
        for t in (1.0, 1.95): p = ln(P, t); c.crease([Y(p[0], SOLE + .10, p[2]) + side * .24 * w, Y(p[0], SOLE - .02, p[2]) + side * .10, Y(p[0], SOLE - .02, p[2]) - side * .10, Y(p[0], SOLE + .10, p[2]) - side * .24 * w], .060, .040, n=20, e=A([.05, 1, 1, .05]))
        claw(c, f'claw{k}', ln(P, end), d3, SOLE, .124 * (.94 + .06 * w), .54 * l, on=f'toe{k + 1}_3_L')
    # skin between the toes, up to the first joint and a little over it, thinnest at its edge
    for k in (0, 1):
        for t in np.linspace(.15, 1.24, 9):
            a, b = ln(toes[k], t), ln(toes[k + 1], t); sag = .10 * max(0, t - .7); m = (a + b) / 2 - unit((a + b) / 2 - B * (1, 1, 1)) * sag; h = np.interp(t, (0, .7, 1.24), (.105, .070, .040)); y = SOLE + np.interp(t, (0, .7, 1.24), (.14, .115, .100)); one = [Y(a[0], y, a[2]), Y(m[0], y - .012, m[2]), Y(b[0], y, b[2])]; c.add(one, [h] * 3, [h] * 3, k=.075, n=14)
    # the back toe: short, higher up, off the ground
    P = [p + Y(0, .055, 0) for p in toes[3]]; e = 2.05; Q = [ln(P, t) for t in (-.35, .5, 1.1, e)]; c.add(Q, [.17, .150, .135, .100], [.16, .145, .130, .098], [.15, .135, .118, .092], k=.10, e=2.1, n=30); d = unit((P[2] - P[1]) * (1, .3, 1)); p = ln(P, 1.05); c.add([p + Y(0, .06, 0)], .085, k=.06); c.add([p - Y(0, .06, 0) + d * .06], .085, k=.05)
    claw(c, 'claw3', ln(P, e) + Y(0, .0, 0), d, None, .080, .30, on='toe4_3_L')


def claw(c, name, p, d, sole, r0, ln, on):
    """Thick at the root, bent like a hook, sunk into the flesh; a roll of skin lies round its root."""
    up = Y(0, 1, 0); y0 = p[1] if sole is None else sole + r0 * 1.26; b = Y(p[0], y0, p[2]); low = -.10 if sole is None else min(0, sole + .012 - y0); path = [b - d * .16 + up * .0, b + d * ln * .10 + up * .034, b + d * ln * .45 + up * .066, b + d * ln * .82 + up * (.012 + low * .35), b + d * ln * 1.02 + up * low]
    c.horn(name, path, [(0, r0 * .95), (.22, r0), (.45, r0 * .84), (.72, r0 * .50), (.92, r0 * .17), (1, .004)], on, 40, 28, flat=.80, kind='claw'); s = Y(d[2], 0, -d[0]); w = r0 * 1.16
    c.add([b - d * .10, b + d * .015 + up * .012], [w * 1.02, w * .98], [w * 1.14, w * 1.10], [w * .98, w * .92], k=.05, n=8)


class Skin:
    """The surface as the forms alone make it: folds and plates are laid onto it."""
    def __init__(s, path): z = [np.load(f'{path}.{k}.npy').astype(float) for k in 'PN']; s.P, s.N = z; i = np.argsort(s.P[:, 1]); s.P, s.N = s.P[i], s.N[i]
    def on(s, Q):
        out = []
        for q in np.atleast_2d(A(Q, float)):
            a, b = np.searchsorted(s.P[:, 1], (q[1] - .45, q[1] + .45)); d = ((s.P[a:b] - q) ** 2).sum(1); i = np.argsort(d)[:6] + a; w = 1 / (d[i - a] + 1e-4); n = unit((s.N[i] * w[:, None]).sum(0)); v = (s.P[i] * w[:, None]).sum(0) / w.sum(); out.append(q - n * ((q - v) @ n))
        return A(out)


def scutes(c, sk, at, cols, t0, t1, st, g, r=.026, amp=.020, bulge=.011, late=(0, 0)):
    """Broad plates in rows side by side, each row half a plate further: at(t, a) is a place on the limb, a the angle from its ridge; cols the angles between the rows."""
    for j, (a0, a1) in enumerate(zip(cols[:-1], cols[1:])):
        first, last = j == 0, j == len(cols) - 2; t = max(t0 + (st * .5 if j % 2 else 0), late[0] if first else late[1] if last else 0)
        while t < t1:
            s_ = st * g.uniform(.86, 1.14) * (1 - .16 * (t - t0) / (t1 - t0)); a = np.linspace(a0, a1, 6); bow = -.10 * st * np.sin((a - a0) / (a1 - a0) * np.pi); e = np.ones(6); e[0], e[-1] = (.0 if first else 1), (.0 if last else 1); c.crease(sk.on([at(t + b, q) for b, q in zip(bow, a)]), r, amp, n=16, e=e)
            m = (a0 + a1) / 2; L = np.linalg.norm(at(t + s_, m) - at(t, m)); W = np.linalg.norm(at(t, a1) - at(t, a0)); c.swell(sk.on([at(t + s_ * .55, m - (a1 - a0) * .28), at(t + s_ * .55, m), at(t + s_ * .55, m + (a1 - a0) * .28)] if W > L else [at(t + s_ * .34, m), at(t + s_ * .55, m), at(t + s_ * .76, m)]), min(L, W) * .62, bulge, n=8, e=A([1., 1., 1.])); t += s_
        if not last: T = np.linspace(t0, t1, 14); c.crease(sk.on([at(t, a1 + .05 * np.sin(9 * t + j)) for t in T]), r, amp * .9, n=60, e=np.minimum(1, np.minimum(np.arange(14), np.arange(14)[::-1]) * .5))


def details(c, r, Z, sk):
    """Skin that lies in folds, at the groin, behind the knee, over the heel, round the tail; plates on toes and instep."""
    H, K, An = (A(r.head[r.i(x)]) * Z for x in ('thigh_L', 'lower_leg_L', 'hind_foot_L')); B = A(r.tip[r.i('hind_foot_L')]) * Z; bump = lambda n: np.sin(np.linspace(.12, np.pi - .12, n))
    f = lambda P, r_, a, n=30: c.crease(sk.on(P), r_, a, n=n, e=bump(len(P)))
    # before the thigh
    f([Y(.86, 4.06, -1.02), Y(1.02, 3.72, -.98), Y(1.12, 3.36, -.96), Y(1.13, 3.02, -1.00), Y(1.08, 2.80, -1.08)], .13, .038); f([Y(.90, 3.84, -.72), Y(1.00, 3.50, -.76), Y(1.04, 3.18, -.84), Y(1.0, 2.94, -.96)], .10, .022); f([Y(.86, 3.60, -.50), Y(.93, 3.32, -.58), Y(.94, 3.04, -.70)], .08, .016)
    # behind it, where it stands out of the root of the tail
    f([Y(1.00, 4.06, -2.72), Y(1.20, 3.72, -2.80), Y(1.30, 3.34, -2.76), Y(1.28, 3.00, -2.56), Y(1.22, 2.74, -2.30)], .18, .034); f([Y(.94, 3.98, -3.14), Y(1.14, 3.58, -3.16), Y(1.18, 3.16, -3.10), Y(1.04, 2.84, -2.94)], .10, .020)
    # behind the knee, and between the muscles of the thigh
    f([Y(1.42, 2.62, -1.72), Y(1.30, 2.52, -1.98), Y(1.12, 2.50, -2.03), Y(.96, 2.54, -1.86)], .09, .024); f([Y(1.40, 2.74, -1.92), Y(1.28, 2.68, -2.18), Y(1.10, 2.66, -2.20), Y(.94, 2.70, -2.0)], .07, .012)
    f([Y(1.16, 3.86, -1.60), Y(1.36, 3.46, -1.56), Y(1.40, 3.02, -1.42), Y(1.32, 2.78, -1.28)], .12, .016); f([Y(1.20, 3.72, -2.34), Y(1.42, 3.32, -2.20), Y(1.40, 2.96, -1.96), Y(1.28, 2.66, -1.78)], .12, .024); f([Y(1.02, 4.02, -1.36), Y(1.18, 3.90, -1.76), Y(1.14, 3.86, -2.20), Y(1.04, 3.92, -2.62)], .13, .018)
    for z, a in ((-3.42, .016), (-3.74, .012), (-4.12, .013), (-4.55, .010)): t, q = (np.interp(-z, -A(TRUNK)[:, 0], A(TRUNK)[:, k]) for k in (1, 3)); f([Y(t * 1.02, 3.35, z), Y(t * .98, 2.95, z + .06), Y(t * .66, q + .12, z + .04), Y(.04, q, z + .02)], .055, a)          # under the root of the tail
    # the heel, and the bend before it
    d = unit(An - K); back = unit(np.cross(d, (1, 0, 0))); back = back if back[2] < 0 else -back; n2 = unit(np.cross(unit(B - An), (1, 0, 0))); n2 = n2 if n2[2] > 0 else -n2; fr = unit(n2 - back)
    for b, a in ((-.02, .020), (.09, .014), (-.12, .014)): v = unit((B - An) - (An - K)) * -b; f([An + v + Y(.19, 0, 0) + fr * .02, An + v + Y(.12, 0, 0) + fr * .15, An + v + fr * .20, An + v + Y(-.11, 0, 0) + fr * .15, An + v + Y(-.18, 0, 0) + fr * .02], .042, a)
    # the skin at the wing's root: long soft creases that run out of the armpit along the flank, above and below, and a few short ones across them
    C = curve(A(FOLD), 61); T = np.gradient(C[:, :3], axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); S = np.cross((0, 1, 0), T); S /= np.linalg.norm(S, axis=1, keepdims=True); S *= np.sign((S * (.4, 0, -1)).sum(1))[:, None]
    def run(u, w, up, r_, a): u = A(u, float) * 60; w = A(w, float); p, q = (np.stack([np.interp(u, np.arange(61), X[:, k]) for k in range(3)], 1) for X in (C[:, :3], S)); f(p + q * w[:, None] + Y(0, up, 0), r_, a)
    for up in (.16, -.16):
        run((.16, .30, .44, .60, .74), (-.02, .06, .10, .07, .02), up, .085, .015); run((.10, .24, .38, .52, .64), (-.18, -.14, -.12, -.12, -.10), up, .105, .021); run((.20, .34, .50, .66, .82), (-.34, -.33, -.30, -.24, -.16), up, .115, .019); run((.14, .26, .38, .50), (-.52, -.55, -.52, -.44), up, .120, .015)
        for u in (.27, .41, .55, .68): run((u - .05, u - .015, u + .02, u + .04), (-.40, -.24, -.08, .08), up, .055, .008)
    # plates: the instep in five rows, then every toe in three
    g = np.random.default_rng(3); L = np.linalg.norm(B - An); wd = lambda t: np.interp(t, (0, .3, .65, 1.), (.175, .195, .255, .36)); hg = lambda t: np.interp(t, (0, .3, .65, 1.), (.19, .185, .195, .20)); scutes(c, sk, lambda t, a: An + (B - An) * t + Y(wd(t) * np.sin(a), 0, 0) + n2 * (hg(t) * np.cos(a) + .01), (-1.5, -.98, -.34, .34, .98, 1.5), .16, .84, .150, g, .026, .017, .010)
    for k in range(3):
        P = A(r.toes[k]) * Z; w = (.93, 1.12, 1.0)[k]; ln = lambda t: A([np.interp(t, np.arange(4), P[:, q]) for q in range(3)]); top = lambda t: np.interp(t, (0, .5, 1, 1.5, 2, 2.62), (.40, .38, .37, .285, .29, .20)); wide = lambda t: np.interp(t, (0, .5, 1, 1.5, 2, 2.62), (.25, .225, .218, .166, .172, .11)) * w
        def at(t, a): d = unit(((P[1] - P[0]) if t < .9 else (P[2] - P[0]) if t < 1.6 else (P[3] - P[1])) * (1, 0, 1)); s = Y(d[2], 0, -d[0]); p = ln(max(t, 0)) + (P[1] - P[0]) * min(t, 0); return Y(p[0], SOLE + .15 + (top(t) - .15) * np.cos(a), p[2]) + s * wide(t) * np.sin(a)
        scutes(c, sk, at, (-1.12, -.60, .60, 1.12) if k == 1 else (-1.12, -.60, .60, 1.35) if k == 2 else (-1.35, -.60, .60, 1.12), .10 if k != 1 else .0, 2.50, .30, g, .026, .021, .012, late=((0, 1.05), (1.05, 1.15), (1.15, 0))[k])


SOLE = .762
if __name__ == '__main__':
    c = clay(); d = show.dragon()
    if len(sys.argv) > 2: details(c, d.rig, d.size, Skin(sys.argv[2]))
    c.write(sys.argv[1]); P, F, o = [], [], 0
    for q in c.parts: P.append(q['P']); F.append(q['F'] + o); o += len(q['P'])
    np.savez(sys.argv[1].replace('.txt', '-claws.npz'), P=np.vstack(P), F=np.vstack(F), on=np.concatenate([[q['on']] * len(q['P']) for q in c.parts])); print('CLAY', len(c.s), 'strokes', len(c.parts), 'claws')
