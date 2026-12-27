# SPDX-License-Identifier: MIT
"""The animal itself: skeleton at rest, muscles, head, limbs and wings, from one table of measures. Four tables for the first sheet, one of them is the dragon."""
import numpy as np
from rig import A, Rig, unit, curve, bent, turn
from clayfile import Clay, along
from skull import warp

HEADS, L = {}, {}
BASE = dict(
    trunk=[(-2.35, 3.40, 2.62, .40), (-1.75, 3.62, 2.34, .60), (-1.05, 3.72, 2.30, .64), (-.30, 3.83, 2.04, .80), (.40, 3.95, 1.80, .93), (1.0, 4.02, 1.74, .92), (1.5, 3.99, 1.98, .80), (1.95, 3.96, 2.34, .64)],   # z, top, bottom, half width
    neck=4.9, neck_up=[14, 20, 26, 30, 32, 32, 30, 27, 23, 18, 12, 6], neck_r=[(0, .62, .76, .84), (.12, .53, .64, .70), (.35, .43, .50, .53), (.65, .355, .41, .42), (.88, .31, .36, .36), (1, .30, .35, .36)],
    tail=8.3, tail_up=[-9, -10, -10, -9, -8, -6, -5, -4, -2, -1, 0, 1, 2, 3, 3, 3], tail_r=[(0, .46, .46, .46), (.08, .40, .40, .42), (.25, .29, .31, .31), (.5, .18, .20, .20), (.8, .085, .10, .095), (1, .025, .03, .03)],
    hip=(.56, 2.98, -1.85), leg=(1.46, 1.70, .84), leg_r=1., toes=1., shoulder=(.74, 3.36, 1.15), arm=(1.95, 2.65), arm_r=1., finger=(7.6, 6.9, 5.7, 4.2), fan=(-4, -21, -47, -79), scallop=.17, head='plunger', head_l=1.9, pitch=-6, spines='low', jaw=16)


def measure(name): d = dict(BASE); d.update(L.get(name, {})); return d


def skeleton(q):
    r = Rig(); Y = lambda *v: A(v, float); T = A(q['trunk'], float); top = lambda z: float(along(A([z]), np.c_[T[:, 0], T[:, 1]])[0, 0]); zs = [-1.75, -1.15, -.55, .05, .65, 1.2, 1.75]; sp = [Y(0, top(z) - .42 - .06 * max(0, z), z) for z in zs]
    r.add('root', None, Y(0, 0, 0), Y(0, 0, 1)); r.add('pelvis', 'root', sp[0], sp[1]); r.chain([f'spine_{i:03d}' for i in range(1, 6)], 'pelvis', sp[1:])
    N = bent(sp[-1], q['neck_up'], q['neck'] / 12); r.chain([f'neck_{i:03d}' for i in range(1, 13)], 'spine_005', N); h = N[-1]; hl = q['head_l']; R = turn((1, 0, 0), -q['pitch']); r.R, r.h0 = R, h; H = lambda *v: h + R @ (A(v, float) * hl / 1.9)
    r.add('head', 'neck_012', h, H(*warp((0, 0, 1.9))[0])); r.jaw0 = H(*warp((0, -.08, .10))[0]); r.add('jaw', 'head', r.jaw0, H(0, -.55, 1.7))
    TA = bent(Y(0, top(-2.3) - .42, -2.2), [180 - a for a in q['tail_up']], q['tail'] / 16); r.chain([f'tail_{i:03d}' for i in range(1, 17)], 'pelvis', TA)
    hp = Y(*q['hip']); a, b, c = q['leg']; f = q.get('leg_was', 1.); kn = hp + a / f * unit((.20, -.72, .62)); an = kn + b / f * unit((-.06, -.64, -.76)); bh = q.get('ball', .17); ba = Y(an[0] + .05, bh, 0); ba[2] = an[2] + np.sqrt(max(.01, c * c - (an[1] - bh) ** 2)); d = (1 - f) * (hp - an); kn = hp + (kn - hp) * f; an, ba = an + d, ba + d; r.sink = d[1]          # shorter legs (sculpt.LEG): thigh and shank drawn together, the foot as it was; at rest she then hangs r.sink over the ground
    r.add('thigh_L', 'pelvis', hp, kn, (0, 0, 1)); r.add('lower_leg_L', 'thigh_L', kn, an, (0, 0, 1)); r.add('hind_foot_L', 'lower_leg_L', an, ba, (0, 0, 1))
    r.toes = []
    for k, (ang, ln, off) in enumerate(((-20, .80, (-.12, -.01, .02)), (3, .98, (.0, 0, .06)), (27, .80, (.13, -.01, .0)), (196, .42, (-.09, .02, -.12)))):
        d = Y(np.sin(np.radians(ang)), 0, np.cos(np.radians(ang))); s0 = ba + Y(*off); l = ln * q['toes']; P = [s0, s0 + d * l * .36 + Y(0, .03, 0), s0 + d * l * .72 + Y(0, -.005, 0), s0 + d * l + Y(0, -.04, 0)]; r.toes.append(P); r.chain([f'toe{k+1}_{j}_L' for j in (1, 2, 3)], 'hind_foot_L', P)
    sh = Y(*q['shoulder']); a, b = q['arm']; el = sh + a * unit((.87, .13, -.40)); wr = el + b * unit((.92, .07, .34)); r.add('wing_root_L', 'spine_004', sh - Y(.42, -.22, .1), sh); r.add('wing_arm_L', 'wing_root_L', sh, el); r.add('wing_forearm_L', 'wing_arm_L', el, wr); hd = wr + .30 * unit((.95, 0, .05)); r.add('wing_hand_L', 'wing_forearm_L', wr, hd); r.fing = []
    for k, (ln, ang) in enumerate(zip(q['finger'], q['fan'])):
        P = [wr + .16 * Y(np.cos(np.radians(ang)), 0, np.sin(np.radians(ang)))]; aa = ang + 7
        for j, f in enumerate((.30, .27, .24, .19)): P.append(P[-1] + ln * f * Y(np.cos(np.radians(aa)), -.012 * j - .012, np.sin(np.radians(aa)))); aa -= (5, 6, 8, 0)[j]
        r.fing.append(P); r.chain([f'wing_finger{k+1}_{j}_L' for j in (1, 2, 3, 4)], 'wing_hand_L', P)
    th = wr + Y(.02, .03, .10); r.chain(['wing_thumb_1_L', 'wing_thumb_2_L'], 'wing_hand_L', [th, th + Y(.10, .02, .30), th + Y(.16, -.05, .55)]); r.thumb = th
    r.seat = Y(0, top(1.55) + .02, 1.55); r.add('seat', 'spine_005', r.seat, r.seat + Y(0, 0, .3))
    if q.get('more'): q['more'](r, q)
    for i in range(len(r.names)):
        n = r.names[i]
        if n.endswith('_L'): p = r.names[r.parent[i]]; f = A((-1, 1, 1.)); r.add(n[:-2] + '_R', p[:-2] + '_R' if p.endswith('_L') else p, r.head[i] * f, r.tip[i] * f, r.up[i] * f)
    return r


SPINE = ['pelvis'] + [f'spine_{i:03d}' for i in range(1, 6)]; NECK = [f'neck_{i:03d}' for i in range(1, 13)]; TAIL = [f'tail_{i:03d}' for i in range(1, 17)]


def body(q):
    r = skeleton(q); c = Clay(r); Y = lambda *v: A(v or (0, 0, 0), float); at, T = r.at, A(q['trunk'], float)
    # trunk
    mid = (T[:, 1] + T[:, 2] * 1.15) / 2.15; P = np.c_[0 * mid, mid, T[:, 0]]; c.add(P, T[:, 3], T[:, 1] - mid, mid - T[:, 2], on=['tail_001'][:0] + SPINE, k=0, e=2.15, n=26, label=1)
    N = np.array([at(n) for n in NECK] + [r.tip[r.i('neck_012')]]); NR = q['neck_r']; low = np.linspace(0, 1, 13)[:, None]; NC = N - Y(0, 1, 0) * (.20 * (1 - low) ** 2 + .02); c.tube(np.vstack([at('spine_005') - Y(0, .22, 0), NC]), [(0, .70, .72, .95)] + [(t * .92 + .08, *v) for t, *v in NR], on=['spine_005'] + NECK, k=.35, n=40, label=2)
    TP = np.array([at(n) for n in TAIL] + [r.tip[r.i('tail_016')]]); c.tube(np.vstack([at('pelvis') - Y(0, .12, .1), TP]), [(0, .52, .50, .56)] + [(t * .94 + .06, *v) for t, *v in q['tail_r']], on=['pelvis'] + TAIL, k=.30, n=44, label=3)
    # neck: two long muscles on each side, the windpipe below, the strong band above
    f = lambda t: float(np.interp(t, A(NR)[:, 0], A(NR)[:, 1])); line = lambda off, a=0., b=1., n=9: np.array([NC[0] * 0 + [np.interp(t * 12, np.arange(13), NC[:, k]) for k in range(3)] + off(t) * f(t) for t in np.linspace(a, b, n)])
    c.add(line(lambda t: Y(.62, .52, 0)), [f(t) * .42 for t in np.linspace(0, 1, 9)], on=NECK, k=.07, label=2); c.add(line(lambda t: Y(.80 - .25 * t, -.28 - .25 * t, 0)), [f(t) * .40 for t in np.linspace(0, 1, 9)], on=NECK, k=.06, label=2); c.add(line(lambda t: Y(0, -1.02, 0), .1), [f(t) * .40 for t in np.linspace(.1, 1, 9)], on=NECK, k=.09, label=2); c.add(line(lambda t: Y(0, .98, 0)), [f(t) * .30 for t in np.linspace(0, 1, 9)], on=NECK, k=.12, label=2)
    # chest, shoulder, flank
    sh, el, wr = at('wing_arm_L'), at('wing_forearm_L'), at('wing_hand_L'); ar = q['arm_r']; h = lambda t, *o: sh + (el - sh) * t + Y(*o); B = lambda z: float(np.interp(z, T[:, 0], T[:, 2])); W = lambda z: float(np.interp(z, T[:, 0], T[:, 3])); TT = lambda z: float(np.interp(z, T[:, 0], T[:, 1])); X = [('spine_004', 'wing_arm_L')]
    mus = lambda P, R, j0, j1, k=.10, fl=1., up=(0, 1, 0), **kw: c.add(P, A(R) * fl, R, on='root', k=k, up=up, n=12, label=kw.pop('label', 1), **kw) or c
    def muscle(P, R, on, k=.10, flat=1., up=(0, 1, 0), label=1): c.add(P, A(R) * flat, A(R), on=on, k=k, up=up, n=34, label=label)
    two = lambda a, b: [a, b]
    for z0, y0, r0, t1, o in ((1.45, .42, .30, .42, (.0, .02, .16)), (1.05, .24, .34, .36, (0, -.06, .02)), (.45, .26, .30, .30, (0, -.12, -.12))): muscle([Y(.20, B(z0) + y0, z0), Y(.62, B(z0) + y0 + .55, z0 + .02), h(t1, *o)], [r0 * .8, r0, r0 * .55 * ar], ['spine_004', 'wing_arm_L'], .16, .75, (0, 0, 1))
    muscle([Y(.34, TT(.55) - .10, .45), Y(.72, TT(.8) - .16, .72), h(.42, -.02, .13, -.02)], [.22, .30 * ar, .15 * ar], ['wing_root_L', 'wing_arm_L'], .14, .8, (0, 0, 1)); muscle([Y(.36, TT(1.3) - .16, 1.45), Y(.72, 3.62, 1.36), h(.45, 0, .05, .17)], [.20, .27 * ar, .14 * ar], ['wing_root_L', 'wing_arm_L'], .14, .8, (0, 0, 1))
    muscle([Y(.46, TT(-.9) - .34, -1.0), Y(.86, 3.20, -.05), Y(.98, 3.14, .62), h(.35, 0, -.10, -.18)], [.14, .24, .26, .12 * ar], ['spine_002', 'spine_004', 'wing_arm_L'][0:1] + ['wing_arm_L'], .16, .55, (0, 1, 0)); muscle([Y(.50, 3.72, 1.75), Y(.52, 3.78, 1.1), Y(.44, TT(.3) - .10, .3)], [.20, .24, .12], 'spine_004', .16, .8)
    for i, z in enumerate(np.linspace(-.75, .85, 7)): w = W(z); c.swell([Y(w * .72, TT(z) - .42, z + .10), Y(w * 1.02, (TT(z) + B(z)) / 2 + .1, z - .02), Y(w * .92, B(z) + .55, z + .02), Y(w * .5, B(z) + .18, z + .16)], .115, .030, on=SPINE, n=10)
    # hind leg
    hp, kn, an, ba = at('thigh_L'), at('lower_leg_L'), at('hind_foot_L'), r.tip[r.i('hind_foot_L')]; g = q['leg_r']; F = (0, 0, 1)
    c.open(.22); c.tube([hp + Y(-.08, .30, -.02), hp + (kn - hp) * .35 + Y(.06, .05, 0), kn], [(0, .30*g, .52*g, .58*g), (.35, .31*g, .47*g, .50*g), (.7, .22*g, .30*g, .30*g), (1, .165*g, .21*g, .19*g)], on=['pelvis', 'thigh_L'][1:], k=0, up=F, n=16, label=4)
    muscle([hp + Y(.10, .34, .34), hp + (kn - hp) * .45 + Y(.12, .10, .14), kn + Y(.02, .10, .10)], [.18*g, .24*g, .10*g], 'thigh_L', .08, .8, F, 4); muscle([hp + Y(.05, .22, -.46), hp + (kn - hp) * .5 + Y(.10, -.12, -.30), kn + Y(.05, -.16, -.16)], [.20*g, .24*g, .10*g], ['thigh_L', 'lower_leg_L'], .08, .8, F, 4); muscle([Y(.20, 3.02, -2.55), Y(.42, 2.78, -2.2), hp + (kn - hp) * .55 + Y(-.08, -.10, -.22)], [.18, .25, .13], ['pelvis', 'thigh_L'], .14, 1, F, 4)
    c.tube([kn, an], [(0, .165*g, .17*g, .20*g), (.22, .185*g, .15*g, .31*g), (.5, .13*g, .115*g, .20*g), (.8, .095*g, .10*g, .12*g), (1, .10*g, .12*g, .13*g)], on='lower_leg_L', k=.07, up=F, n=14, label=4); muscle([kn + (an - kn) * .06 + Y(.07, 0, -.10), kn + (an - kn) * .30 + Y(.08, -.02, -.12), kn + (an - kn) * .66 + Y(.02, 0, -.06)], [.09*g, .14*g, .05*g], 'lower_leg_L', .05, 1, F, 4); muscle([kn + Y(0, -.02, .09), kn + (an - kn) * .35 + Y(.03, 0, .09), an + Y(0, .10, .09)], [.08*g, .09*g, .045*g], 'lower_leg_L', .04, 1, F, 4)
    c.add([kn + (an - kn) * .62 + Y(0, -.02, -.13), an + Y(0, .06, -.15)], [.045*g, .05*g], on='lower_leg_L', k=.06, up=F, label=4); c.add([kn + Y(0, .02, .10)], .13*g, on='lower_leg_L', k=.09, label=4); c.add([an + Y(0, .07, -.13)], .10*g, on='hind_foot_L', k=.08, label=4)
    c.tube([an, ba + Y(0, .03, 0)], [(0, .115*g, .12*g, .13*g), (.5, .115*g, .10*g, .10*g), (1, .17*g, .11*g, .11*g)], on='hind_foot_L', k=.06, up=F, n=10, label=5); claws = []
    for k, P in enumerate(r.toes):
        on = [f'toe{k+1}_{j}_L' for j in (1, 2, 3)]; s = (.92, 1.08, .92, .72)[k] * g ** .5; c.tube([ba + (P[0] - ba) * .3 + Y(0, .02, 0)] + P, [(0, .085*s, .08*s, .07*s), (.35, .078*s, .078*s, .07*s), (.52, .066*s, .066*s, .066*s), (.70, .072*s, .072*s, .066*s), (.84, .058*s, .06*s, .06*s), (1, .056*s, .062*s, .05*s)], on=on, k=.05, n=18, label=5)
        for j, (z, u) in enumerate(((.20, .085), (.55, .085), (.92, .07))): p = P[0] + (P[3] - P[0]) * z; c.add([Y(p[0], p[1] - .035 * s, p[2])], u * s * .95, .055 * s, .055 * s, on=on, k=.05, label=5)
        d = unit((P[3] - P[2]) * (1, 0, 1)); s0 = P[3] - d * .03; ln = .30 * s; c.horn(f'claw{k}', [s0 + Y(0, .005, 0), s0 + d * ln * .42 + Y(0, .035, 0), s0 + d * ln * .80 + Y(0, -.015, 0), s0 + d * ln + Y(0, -.075, 0)], [(0, .052*s), (.3, .050*s), (.7, .028*s), (1, .004)], on[-1], 14, 10, flat=.78, kind='claw')
    c.close()
    # wing arm
    c.open(.12); c.tube([sh - Y(.25, 0, 0), h(.12), h(.5), el], [(0, .30*ar, .32*ar, .34*ar), (.25, .27*ar, .30*ar, .32*ar), (.6, .20*ar, .21*ar, .22*ar), (1, .165*ar, .16*ar, .17*ar)], on=['wing_arm_L'], k=0, up=(0, 1, 0), n=16, label=6)
    muscle([h(.18, 0, .02, .16), h(.5, 0, .02, .17), h(.92, 0, .0, .10)], [.12*ar, .165*ar, .06*ar], 'wing_arm_L', .05, 1, label=6); muscle([h(.15, 0, -.02, -.18), h(.5, 0, -.01, -.17), h(.98, 0, .02, -.12)], [.14*ar, .17*ar, .07*ar], 'wing_arm_L', .05, 1, label=6)
    v = lambda t, *o: el + (wr - el) * t + Y(*o); c.tube([el, v(.25), v(.6), wr], [(0, .17*ar, .15*ar, .15*ar), (.2, .185*ar, .15*ar, .15*ar), (.55, .125*ar, .11*ar, .11*ar), (.85, .10*ar, .095*ar, .095*ar), (1, .125*ar, .11*ar, .11*ar)], on='wing_forearm_L', k=.08, n=16, label=6)
    muscle([v(-.04, 0, .02, .10), v(.2, 0, .02, .13), v(.62, 0, .02, .07), v(.95, 0, .03, .05)], [.08*ar, .115*ar, .045*ar, .03*ar], 'wing_forearm_L', .04, 1, label=6); muscle([v(0, 0, -.02, -.10), v(.22, 0, -.01, -.12), v(.6, 0, 0, -.06), v(.95, 0, 0, -.05)], [.08*ar, .11*ar, .045*ar, .03*ar], 'wing_forearm_L', .04, 1, label=6); c.add([el + Y(-.02, .03, -.13)], .11*ar, on='wing_forearm_L', k=.08, label=6)
    c.add([wr + Y(-.05, 0, -.02), wr + Y(.12, .0, .0)], .135*ar, on='wing_hand_L', k=.08, label=6); c.add([wr + Y(0, -.07, .08), wr + Y(.10, -.07, .06)], .095*ar, on='wing_hand_L', k=.06, label=6)
    for k, P in enumerate(r.fing):
        on = [f'wing_finger{k+1}_{j}_L' for j in (1, 2, 3, 4)]; s = ar * (1.05, 1, .9, .82)[k]; c.tube([wr] + P, [(0, .10*s, .09*s, .09*s), (.10, .088*s, .084*s, .084*s), (.28, .060*s, .062*s, .062*s), (.325, .078*s, .078*s, .078*s), (.37, .056*s, .058*s, .058*s), (.55, .044*s, .046*s, .046*s), (.585, .058*s, .058*s, .058*s), (.63, .042*s, .044*s, .044*s), (.80, .030*s, .032*s, .032*s), (.82, .038*s, .038*s, .038*s), (.86, .027*s, .028*s, .028*s), (1, .010, .010, .010)], on=on, k=.05, n=64, label=7)
    t0 = r.thumb; c.tube([wr, t0, t0 + Y(.10, .02, .30)], [(0, .09*ar, .09*ar, .09*ar), (.5, .075*ar, .075*ar, .075*ar), (1, .058*ar, .058*ar, .058*ar)], on=['wing_thumb_1_L', 'wing_thumb_2_L'], k=.05, n=10, label=6); c.horn('thumb', [t0 + Y(.09, .015, .27), t0 + Y(.15, .05, .46), t0 + Y(.20, -.01, .62), t0 + Y(.21, -.13, .70)], [(0, .055*ar), (.3, .052*ar), (.7, .030*ar), (1, .004)], 'wing_thumb_2_L', 16, 10, flat=.75, kind='claw')
    c.horn('spur', [wr + Y(.05, -.02, .10), wr + Y(.02, -.06, .26), wr + Y(.02, -.15, .36)], [(0, .045*ar), (.4, .036*ar), (1, .004)], 'wing_hand_L', 12, 9, flat=.8, kind='claw'); c.close()
    HEADS[q['head']](c, q, r); spines(c, q, r, NC, TP, TT); c.TT, c.NC, c.TP = TT, NC, TP; return c


def spines(c, q, r, NC, TP, TT):
    """A row of blades down the middle; none where somebody would sit."""
    kind = q['spines']; n = 0
    if kind == 'none': return
    big = dict(low=.17, high=.40, fan=.30)[kind]; Y = lambda *v: A(v, float)
    def blade(p, t, up, h, on, w=.5): c.horn(f'sp{n}', [p - up * .06, p + up * h * .45 - t * h * .12, p + up * h * .85 - t * h * .48, p + up * h - t * h * .95], [(0, h * w), (.25, h * w * .80), (.7, h * w * .36), (1, .004)], on, 10, 8, flat=.30, up=t, kind='horn', side=False)
    for i in range(22):
        t = i / 21 * .93 + .05; p = A([np.interp(t * 12, np.arange(13), NC[:, k]) for k in range(3)]); d = unit([np.interp(min(12, t * 12 + .3), np.arange(13), NC[:, k]) - np.interp(max(0, t * 12 - .3), np.arange(13), NC[:, k]) for k in range(3)]); up = unit(np.cross(d, (1, 0, 0))); up = up if up[1] > 0 else -up; ru = float(along(A([t]), q['neck_r'])[0, 1])
        if t < .12: continue
        s = big * (.55 + .45 * np.sin(np.pi * min(1, t * 1.15)) + (.25 if kind != 'low' and t > .7 else 0)) * (1 if i % 2 else .72); blade(p + up * (ru * 1.10), d, up, s, NECK[min(11, int(t * 12))]); n += 1
    for i, z in enumerate(np.linspace(.75, -2.1, 13)): h = big * (.5 + .35 * np.sin(i / 12 * np.pi)) * (1 if i % 2 else .75); blade(Y(0, TT(z), z), Y(0, 0, 1), Y(0, 1, 0), h, SPINE[int(np.clip((z + 1.75) / .6 + .5, 0, 5))]); n += 1
    for i in range(30):
        t = (i + .5) / 30; p = A([np.interp(t * 16, np.arange(17), TP[:, k]) for k in range(3)]); d = -unit([np.interp(min(16, t * 16 + .3), np.arange(17), TP[:, k]) - np.interp(max(0, t * 16 - .3), np.arange(17), TP[:, k]) for k in range(3)]); up = unit(np.cross(d, (1, 0, 0))); up = up if up[1] > 0 else -up; ru = float(along(A([t]), q['tail_r'])[0, 1]); blade(p + up * ru, d, up, big * (.85 - .6 * t) * (1 if i % 2 else .7), TAIL[min(15, int(t * 16))]); n += 1
