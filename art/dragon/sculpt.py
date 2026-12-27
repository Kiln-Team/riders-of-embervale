# SPDX-License-Identifier: MIT
"""The chosen dragon in clay, muscle by muscle (shape.py and heads.py hold only the rough ideas of the first sheet). At rest: wings spread, standing, neck half raised, mouth half open. Left side; the tool mirrors it."""
import os
import numpy as np
import shape, skull, bones
from rig import A, unit, curve, turn
from clayfile import Clay, along
from shape import NECK, TAIL, SPINE

# the build, one number each (shorter legs, arms further out). leg: hind leg hip to sole against the first model, only thigh and shank give it; hip, shoulder: how far out the joints stand; wing: the whole wing against the first model
BODIES = {'first': dict(leg=1., hip=.66, shoulder=.88, wing=1.), 'a': dict(leg=.85, hip=.76, shoulder=1.04, wing=1.), '': dict(leg=.75, hip=.80, shoulder=1.08, wing=1.08)}          # '': the one we chose ('b' in the trial); first: the model before
BODY = BODIES[os.environ.get('BODY', '').replace('b', '')]; WAS = (1.46, 1.70, .84); SHORT = 1 - (1 - BODY['leg']) * sum(WAS) / (WAS[0] + WAS[1])
MEASURES = dict(shape.BASE, more=bones.more, head='own', head_l=2.25, pitch=-6, jaw=16, ball=.12, leg_r=1.70, toes=1.25, arm_r=1.60, shoulder=(BODY['shoulder'], 3.66, 1.12), arm=(2.4 * BODY['wing'], 3.55 * BODY['wing']), finger=tuple(v * BODY['wing'] for v in (13.8, 12.2, 10.0, 7.4)), fan=(-3, -19, -42, -73), scallop=.26, vane=1.25, hip=(BODY['hip'], 3.02, -1.85), leg=(WAS[0] * SHORT, WAS[1] * SHORT, WAS[2]), leg_was=SHORT,
    trunk=[(-2.35, 3.36, 2.60, .47), (-1.75, 3.62, 2.46, .58), (-1.15, 3.72, 2.66, .50), (-.45, 3.96, 2.30, .68), (.25, 4.32, 1.82, .92), (.90, 4.54, 1.50, 1.06), (1.45, 4.40, 1.62, .98), (1.95, 4.12, 2.06, .80)],
    neck=4.7, neck_up=[12, 18, 23, 27, 29, 29, 27, 23, 17, 11, 6, 2], neck_r=[(0, .84, 1.00, 1.08), (.10, .74, .88, .95), (.28, .60, .69, .73), (.52, .465, .52, .54), (.76, .375, .42, .43), (.90, .350, .39, .40), (1, .345, .39, .40)],
    tail=8.9, tail_r=[(0, .60, .60, .62), (.08, .53, .54, .57), (.25, .37, .39, .41), (.5, .21, .23, .24), (.8, .09, .10, .10), (1, .025, .03, .03)])
SIZE = 1.16                                                                               # the whole animal: about 5 m at the shoulders, 21 m long, 46 m wing to wing
Y = lambda *v: A(v or (0, 0, 0), float)


def dragon(q=MEASURES):
    r = shape.skeleton(q); c = Clay(r, SIZE); at, T = r.at, A(q['trunk'], float); ip = lambda k: (lambda z: float(np.interp(z, T[:, 0], T[:, k]))); TT, B, W = ip(1), ip(2), ip(3); c.TT, c.B, c.W, c.q = TT, B, W, q
    def m(P, R, on, k=.04, flat=1., up=(0, 1, 0), label=1, n=70, **kw): return c.add(P, A(R, float) * flat, A(R, float), on=on, k=k, up=up, n=n, label=label, **kw)
    trunk(c, q, r, m); neck_tail(c, q, r, m); arm(c, q, r, m); leg(c, q, r, m); skull.head(c, q, r); blades(c, q, r); return c


def trunk(c, q, r, m):
    T = A(q['trunk'], float); TT, B, W, at = c.TT, c.B, c.W, r.at; mid = (T[:, 1] + T[:, 2] * 1.15) / 2.15; H = lambda z: TT(z) - B(z); side = lambda f, h, z: Y(W(z) * f, TT(z) - H(z) * h, z)      # f: how far out, h: how far down from the back
    c.add(np.c_[0 * mid, mid, T[:, 0]], T[:, 3] * .96, T[:, 1] - mid, mid - T[:, 2], on=SPINE, k=0, e=2.0, n=90, label=1)
    m([Y(0, B(z) + .10, z) for z in (2.0, 1.55, 1.0, .45, -.1)], [.13, .20, .23, .18, .08], SPINE, .16, .8)                                                    # keel of the breastbone
    m([Y(.24, TT(z) - .08, z) for z in (2.0, 1.2, .5, -.3, -1.1, -1.8, -2.3)], [.17, .18, .18, .17, .17, .16, .13], SPINE, .08); c.crease([Y(0, TT(z) + .02, z) for z in (1.7, .6, -.6, -2.2)], .12, .018, on=SPINE, n=50)
    c.crease([side(.62, .13, z) for z in (.2, -.5, -1.1, -1.7)], .13, .016, on=SPINE, n=40)                                                                                                                    # the furrow beside the back's strap
    for i, z in enumerate(np.linspace(-1.05, .30, 7)):                                                                                                        # ribs, slanting back and down: seen most behind the shoulder, gone at the belly
        a = .022 * (.6 + .5 * np.sin(np.pi * (i + 1) / 8)); P = [side(.80, .20, z + .20), side(1.0, .34, z + .08), side(1.02, .52, z - .03), side(.90, .72, z + .02), side(.62, .88, z + .14)]
        c.swell(P, .10, a, on=SPINE, n=40); c.crease([p + Y(0, 0, .095) for p in P], .055, a * .5, on=SPINE, n=40)
    m([Y(.32, TT(-1.2) - .05, -1.18), Y(.45, TT(-1.7) - .10, -1.62), Y(.38, TT(-2.2) - .14, -2.15)], [.10, .16, .12], 'pelvis', .10, .8)                         # hip bone
    m([side(.90, .47, .40), side(.99, .50, -.05), side(1.0, .50, -.60), side(1.02, .52, -1.15), side(1.05, .50, -1.72)], [.11, .09, .07, .07, .10], SPINE, .12, .7)          # the line the wing's skin grows from
    m([side(.78, .80, -.55), side(.80, .72, -1.0), side(.84, .56, -1.45)], [.10, .11, .12], SPINE, .12, .5)                                                                                                    # the flank's fold to the thigh
    c.crease([side(.80, .92, -1.02), side(1.0, .70, -1.24), side(1.02, .42, -1.36)], .10, .030, on=['spine_001'], n=20); c.crease([side(.70, .96, -1.22), side(.95, .76, -1.42)], .07, .022, on=['pelvis'], n=12)
    for z, x0, dd in ((.62, .0, .020), (.30, .1, .016), (-.02, .0, .018), (-.36, .1, .015), (-.68, .0, .014), (1.0, .1, .014)): c.crease([Y(x0 * .3, B(z) - .01, z), side(.45, .96, z + .03), side(.80, .84, z + .10)], .05, dd, on=SPINE, n=20)                 # belly: broad folds from side to side


def neck_tail(c, q, r, m):
    at = r.at; N = A([at(n) for n in NECK] + [r.tip[r.i('neck_012')]]); NR = q['neck_r']; low = np.linspace(0, 1, 13)[:, None]; NC = N - Y(0, 1, 0) * (.20 * (1 - low) ** 2 + .02); D = np.gradient(NC, axis=0); D /= np.linalg.norm(D, axis=1, keepdims=True); U = np.cross(D, (1, 0, 0)); U *= np.sign(U[:, 1:2]); c.NC, c.NU = NC, U
    c.tube(np.vstack([at('spine_005') - Y(0, .22, 0), NC]), [(0, .88, .92, 1.20)] + [(t * .92 + .08, *v) for t, *v in NR], on=['spine_005'] + NECK, k=.40, n=110, label=2)
    R = lambda t: along(A([t]), NR)[0]; ip = lambda t, X: A([np.interp(t * 12, np.arange(13), X[:, k]) for k in range(3)])
    def line(ang, out, a=0., b=1., n=13):                                                # a line along the neck, at an angle from the top (0) round the side (90) to below (180)
        P = []
        for t in np.linspace(a, b, n): g = np.radians(ang(t) if callable(ang) else ang); s, u, d = R(t); v = u if np.cos(g) > 0 else d; P.append(ip(t, NC) + Y(1, 0, 0) * np.sin(g) * s * out + ip(t, U) * np.cos(g) * v * out)
        return P
    c.neck_line, c.neck_R, c.ip = line, R, ip; rr = lambda f, a=0., b=1., n=13: [f * R(t)[0] for t in np.linspace(a, b, n)]
    bump = lambda f, a, b, mid, lo=.35, n=13: [f * R(t)[0] * (lo + (1 - lo) * np.exp(-((x - mid) / .38) ** 2)) for x, t in zip(np.linspace(0, 1, n), np.linspace(a, b, n))]
    m(line(lambda t: 26 + 8 * t, .74, .0, .98), bump(.40, .0, .98, .35, .55), NECK, .07, label=2, n=110); m(line(lambda t: 72 - 26 * t, .76, .0, .96), bump(.44, .0, .96, .42), NECK, .06, label=2, n=110)                             # the nape's band; the long one from the withers to the back of the skull
    m(line(lambda t: 146 - 74 * t ** .8, .82, .0, .97), bump(.36, .0, .97, .45, .30), NECK, .05, label=2, n=110); m(line(lambda t: 108 + 22 * t, .76, .0, .92), bump(.42, .0, .92, .30, .30), NECK, .07, label=2, n=110)                    # the strap that winds from the breast up behind the jaw; the one below it
    m(line(180, .80, .06), rr(.36, .06), NECK, .10, label=2, n=90); m([line(58, .86, .42, .42, 1)[0], line(64, .92, .20, .20, 1)[0], Y(.66, 4.02, 1.86), Y(.80, 4.10, 1.36)], [.10, .24, .34, .26], ['neck_003', 'spine_005', 'spine_005', 'wing_root_L'][1:], .16, .8, label=2)      # windpipe; the mass between neck and shoulder
    c.crease(line(lambda t: 158 - 74 * t ** .8, 1.0, .04, .90), [.20 * R(t)[0] for t in np.linspace(.04, .90, 13)], .016, on=NECK, n=110, e=A([.2, .7, 1, 1, .8, .5, .7, 1, 1, 1, .8, .5, .1])); c.crease(line(lambda t: 58 - 20 * t, 1.0, .10, .95), [.18 * R(t)[0] for t in np.linspace(.10, .95, 13)], .012, on=NECK, n=110, e=A([.1, .4, .9, 1, .6, .3, .5, .9, 1, .8, .9, .7, .2]))
    rng = np.random.default_rng(3)
    had = []
    for i in range(26):                                                                   # folds round the throat and at the root, none like the next
        t = rng.choice([rng.uniform(.80, .985), rng.uniform(.02, .25), rng.uniform(.25, .8)], p=(.45, .35, .2)); a0, a1 = sorted(rng.uniform(70, 180, 2)); a1 = max(a1, a0 + 35)
        if any(abs(t - x) < .020 + .02 * (t < .3) and a0 < y1 and y0 < a1 for x, y0, y1 in had): continue                       # folds never lie on top of each other
        had.append((t, a0, a1)); g = np.linspace(a0, min(a1, 180), 7); k = rng.uniform(-.018, .018); s, u, d = R(t); P = [ip(t + k * np.sin(x * .05), NC) + Y(1, 0, 0) * np.sin(np.radians(x)) * s * 1.04 + ip(t, U) * np.cos(np.radians(x)) * (u if x < 90 else d) * 1.04 for x in g]; w = s * rng.uniform(.10, .17); c.crease(P, w * A([.4, .8, 1, 1, 1, .8, .4]), w * .26, on=NECK, n=16, e=A([.2, .8, 1, 1, 1, .8, .2]))
    # tail: thick muscles at the root, a ridge along each side, flat towards the vane
    TP = A([at(n) for n in TAIL] + [r.tip[r.i('tail_016')]]); c.TP = TP; c.tube(np.vstack([at('pelvis') - Y(0, .12, .1), TP]), [(0, .58, .56, .62)] + [(t * .94 + .06, *v) for t, *v in q['tail_r']], on=['pelvis'] + TAIL, k=.30, n=80, label=3); tr = lambda t: along(A([t]), q['tail_r'])[0]; tp = lambda t: A([np.interp(t * 16, np.arange(17), TP[:, k]) for k in range(3)])
    ts = np.linspace(.0, .86, 14); c.tr, c.tp = tr, tp; m([tp(t) + Y(.60 * tr(t)[0], .42 * tr(t)[1], 0) for t in ts], [.46 * tr(t)[0] for t in ts], TAIL, .035, label=3, n=60); m([tp(t) + Y(.62 * tr(t)[0], -.40 * tr(t)[2], 0) for t in ts], [.48 * tr(t)[0] for t in ts], TAIL, .035, label=3, n=60); c.crease([tp(t) + Y(1.02 * tr(t)[0], .0, 0) for t in ts], [.26 * tr(t)[0] for t in ts], .016, on=TAIL, n=60)
    m([Y(.26, 3.02, -2.05), Y(.44, 2.86, -2.45), Y(.42, 2.74, -3.2), Y(.20, 2.64, -4.3)], [.20, .32, .27, .09], ['pelvis'] + TAIL[:4], .08, 1, label=3)


def arm(c, q, r, m):
    at = r.at; sh, el, wr = at('wing_arm_L'), at('wing_forearm_L'), at('wing_hand_L'); g = q['arm_r']; TT, B, W = c.TT, c.B, c.W; G = g * .84; h = lambda t, *o: sh + (el - sh) * t + Y(*o) * G; v = lambda t, *o: el + (wr - el) * t + Y(*o) * G; AR, FO, HA = 'wing_arm_L', 'wing_forearm_L', 'wing_hand_L'; c.h, c.v = h, v
    # breast: three sheets of muscle from the keel to the upper arm
    for z0, y0, rr, t1, o in ((1.62, .34, .30, .46, (0, .02, .17)), (1.15, .22, .36, .42, (0, -.06, .05)), (.60, .26, .33, .36, (0, -.12, -.10))): m([Y(.16, B(z0) + y0 * .7, z0), Y(.62, B(z0) + y0 + .40, z0 + .05), Y(1.02, B(z0) + y0 + 1.12, z0 + .02), h(t1, *o)], [rr * .55, rr, rr * .95, rr * .34 * g], ['spine_004', 'spine_004', AR], .08, .70, (0, 0, 1))
    # shoulder: the highest mass of the animal. The blade, a muscle before it, one behind, a cap over the joint, the broad sheet from the flank
    m([Y(.64, TT(1.0) - .02, 1.12), Y(.54, TT(.4) + .10, .42), Y(.42, TT(-.2) + .02, -.26)], [.18, .18, .10], 'wing_root_L', .07, .8)
    m([Y(.38, TT(1.45) - .10, 1.66), Y(.76, TT(1.25) + .02, 1.34), h(.24, 0, .13, .14), h(.62, 0, .07, .16)], [.17, .29, .19 * g, .07 * g], ['wing_root_L', AR], .07, .85, (0, 0, 1)); m([Y(.42, TT(.45) - .08, .34), Y(.82, TT(.7) - .02, .62), h(.24, 0, .13, -.13), h(.60, 0, .08, -.13)], [.14, .28, .18 * g, .07 * g], ['wing_root_L', AR], .07, .85, (0, 0, 1))
    m([Y(.52, TT(1.05) + .07, 1.20), Y(.84, TT(.9) + .02, .92), h(.16, 0, .15, .0), h(.46, 0, .12, .02)], [.15, .25, .19 * g, .07 * g], ['wing_root_L', 'wing_root_L', AR], .10, .9, (0, 0, 1)); m([Y(W(-1.0) * .92, TT(-1.0) - .34, -1.05), Y(W(-.4) * 1.0, TT(-.4) - .56, -.42), Y(W(.25) * 1.02, TT(.25) - .74, .26), h(.12, 0, -.14, -.22), h(.44, 0, -.08, -.18)], [.09, .23, .28, .19 * g, .08 * g], ['spine_002', 'spine_003', 'spine_004', AR], .09, .45, (0, 1, .2))
    c.crease([Y(.62, TT(.98) + .10, 1.02), h(.08, 0, .27, -.02), h(.36, 0, .20, .0)], .08, .014, on=['wing_root_L', AR], n=24)
    # upper arm
    c.open(.13); c.tube([sh - Y(.25, 0, 0), h(.12), h(.5), el], [(0, .28*g, .28*g, .30*g), (.25, .24*g, .24*g, .27*g), (.6, .165*g, .165*g, .18*g), (1, .145*g, .13*g, .14*g)], on=[AR], k=0, n=40, label=6)
    m([h(.10, 0, .10, .14), h(.34, 0, .06, .19), h(.62, 0, .03, .15), h(1.02, 0, .0, .10)], [.11*g, .165*g, .125*g, .045*g], AR, .05, label=6); m([h(.12, 0, .03, -.18), h(.42, 0, .02, -.20), h(.72, 0, .02, -.15), h(1.0, 0, .02, -.13)], [.12*g, .165*g, .125*g, .06*g], AR, .05, label=6); m([h(.16, 0, -.15, .02), h(.48, 0, -.14, .02), h(.85, 0, -.09, .02)], [.11*g, .13*g, .05*g], AR, .05, label=6); m([h(.10, 0, .17, -.02), h(.40, 0, .155, -.01), h(.66, 0, .10, .0)], [.10*g, .12*g, .05*g], AR, .05, label=6)
    # elbow: the point behind, a knob on each side
    m([v(.10, 0, .01, -.10), el + Y(-.02, .02, -.16), el + Y(-.13, .02, -.17)], [.07*g, .095*g, .06*g], FO, .05, label=6); c.add([h(.93, 0, .075, .02), el + Y(0, .080*g, .01), v(.05, 0, .07, .03)], [.050*g, .074*g, .050*g], on=FO, k=.09, label=6); c.add([h(.93, 0, -.07, .02), el + Y(0, -.075*g, .01), v(.05, 0, -.065, .03)], [.050*g, .074*g, .050*g], on=FO, k=.09, label=6)
    # forearm: bellies near the elbow, sinews towards the wrist, two bones between
    g = q['arm_r'] * 1.14; G = g * .84
    c.tube([el, v(.25), v(.6), wr], [(0, .145*g, .12*g, .12*g), (.2, .15*g, .115*g, .115*g), (.55, .115*g, .088*g, .088*g), (.85, .098*g, .078*g, .078*g), (1, .115*g, .095*g, .095*g)], on=[AR, FO], k=.06, n=40, label=6)
    m([v(-.06, 0, .05, .10), v(.16, 0, .06, .135), v(.38, 0, .04, .10), v(.62, 0, .04, .07)], [.06*g, .105*g, .075*g, .025*g], FO, .038, label=6); m([v(-.03, 0, -.05, .09), v(.20, 0, -.06, .12), v(.45, 0, -.04, .09), v(.68, 0, -.04, .06)], [.06*g, .10*g, .065*g, .022*g], FO, .038, label=6); m([v(.02, 0, .04, -.11), v(.22, 0, .05, -.125), v(.48, 0, .04, -.09), v(.72, 0, .04, -.06)], [.07*g, .10*g, .06*g, .022*g], FO, .038, label=6); m([v(.02, 0, -.05, -.10), v(.24, 0, -.06, -.11), v(.50, 0, -.04, -.08), v(.74, 0, -.04, -.05)], [.06*g, .095*g, .055*g, .02*g], FO, .038, label=6)
    for y, z, s in ((.075, .065, 1), (.085, .0, .9), (.07, -.06, .9), (-.075, .05, .9), (-.075, -.04, .8)): c.add([v(.52, 0, y, z), v(.78, 0, y * 1.02, z * .95), wr + Y(-.10, y * 1.12, z * 1.0)], [.016*g*s, .020*g*s, .018*g*s], on=FO, k=.022, n=14, label=6)
    # wrist: small bones and the pad she walks on
    c.add([wr + Y(-.06, 0, -.02), wr + Y(.12, 0, 0)], .118*g, on=HA, k=.05, label=6)
    for o, s in (((-.09, .10, .06), .055), ((.03, .115, .035), .06), ((.11, .10, -.05), .055), ((-.05, .09, -.08), .055), ((-.02, .02, -.13), .06)): c.add([wr + Y(*o) * g * .80 - (wr - el) / np.linalg.norm(wr - el) * .05, wr + Y(*o) * g * .84 + (wr - el) / np.linalg.norm(wr - el) * .05], s * g * .92, on=HA, k=.06, label=6)
    c.add([wr + Y(-.06, -.085, .07), wr + Y(.09, -.09, .06)], [.085*g, .09*g], [.07*g, .07*g], on=HA, k=.045, label=6); c.crease([wr + Y(-.13, -.02, .13), wr + Y(-.12, -.12, .05), wr + Y(-.12, -.10, -.07)], .035, .014, on=HA, n=12); c.crease([wr + Y(.02, -.02, .16), wr + Y(.02, -.15, .07), wr + Y(.03, -.12, -.06)], .03, .012, on=HA, n=12)
    g = q['arm_r']; G = g * .84
    for k, P in enumerate(r.fing):
        on = [f'wing_finger{k+1}_{j}_L' for j in (1, 2, 3, 4)]; s = g * (1.05, 1, .9, .82)[k]; c.tube([wr] + P, [(0, .095*s, .085*s, .085*s), (.06, .080*s, .078*s, .078*s), (.20, .050*s, .054*s, .054*s), (.28, .050*s, .054*s, .054*s), (.325, .072*s, .074*s, .074*s), (.365, .046*s, .050*s, .050*s), (.55, .038*s, .040*s, .040*s), (.585, .055*s, .056*s, .056*s), (.62, .036*s, .038*s, .038*s), (.80, .027*s, .028*s, .028*s), (.82, .037*s, .038*s, .038*s), (.85, .024*s, .025*s, .025*s), (1, .009, .009, .009)], on=[HA] + on, k=.045, n=110, label=7)
        for j in (1, 2, 3):                                                               # knuckles: a knob above, a crease before and behind
            p, d = P[j], unit(P[j + 1 if j < 4 else j] - P[j - 1]); w = (.074, .056, .038)[j - 1] * s; c.add([p + Y(0, w * .55, 0) - d * w * .2], w * .72, on=on, k=.02, label=7); n = unit(np.cross((0, 1, 0), d))
            for e in (-1.25, 1.2): a = p + d * w * e; c.crease([a + n * w * 1.1, a + Y(0, w * 1.0, 0), a - n * w * 1.1], w * .42, w * .20, on=on, n=10)
        d = unit(P[4] - P[3]); b = Y(d[2], 0, -d[0]); c.horn(f'tip{k+1}', [P[4] - d * .20, P[4] + d * .02, P[4] + d * .24 + b * .03, P[4] + d * .44 + b * .13 - Y(0, .02, 0)], [(0, .022 * s), (.14, .036 * s), (.45, .029 * s), (.8, .014 * s), (1, .003)], on[-1], 14, 9, flat=.8, kind='claw')                       # a point of horn on every finger
        c.add([wr + Y(0, .075 * s, 0), P[0] + Y(0, .072 * s, 0), P[0] + (P[1] - P[0]) * .5 + Y(0, .052 * s, 0), P[1] + Y(0, .072 * s, 0)], [.022*s, .020*s, .014*s, .016*s], on=[HA] + on, k=.022, n=24, label=7)
    t0 = r.thumb; c.tube([wr, t0, t0 + Y(.10, .02, .30)], [(0, .09*g, .09*g, .09*g), (.5, .070*g, .072*g, .075*g), (.72, .062*g, .062*g, .070*g), (.86, .066*g, .068*g, .066*g), (1, .054*g, .054*g, .054*g)], on=['wing_thumb_1_L', 'wing_thumb_2_L'], k=.04, n=24, label=6)
    c.horn('thumb', [t0 + Y(.09, .015, .25), t0 + Y(.15, .05, .46), t0 + Y(.20, -.01, .64), t0 + Y(.21, -.15, .74)], [(0, .058*g), (.3, .054*g), (.7, .032*g), (1, .003)], 'wing_thumb_2_L', 22, 12, flat=.72, kind='claw'); c.horn('spur', [wr + Y(.05, -.03, .12), wr + Y(.02, -.07, .28), wr + Y(.02, -.18, .38)], [(0, .046*g), (.4, .036*g), (1, .003)], 'wing_hand_L', 14, 10, flat=.8, kind='claw'); c.close()


def leg(c, q, r, m):
    at = r.at; hp, kn, an, ba = at('thigh_L'), at('lower_leg_L'), at('hind_foot_L'), r.tip[r.i('hind_foot_L')]; g = q['leg_r']; F = (0, 0, 1); TH, LO, FT = 'thigh_L', 'lower_leg_L', 'hind_foot_L'; a = lambda t, *o: hp + (kn - hp) * t + Y(*o) * g; b = lambda t, *o: kn + (an - kn) * t + Y(*o) * g; f = lambda t, *o: an + (ba - an) * t + Y(*o) * g
    mm = lambda P, R, on, k=.075, flat=1., n=60: m(P, A(R) * g, on, k, flat, F, 4, n)
    c.open(.17); c.tube([hp + Y(-.10, .28, -.02), a(.35, .04, .05, 0), kn], [(0, .25*g, .44*g, .50*g), (.35, .25*g, .38*g, .42*g), (.7, .175*g, .24*g, .24*g), (1, .135*g, .17*g, .16*g)], on=[TH], k=0, up=F, n=40, label=4)
    # thigh: two before, one outside, two behind, with furrows between
    mm([a(-.12, .06, .10, .30), a(.22, .10, .10, .34), a(.60, .09, .07, .20), a(.97, .02, .03, .10)], [.14, .225, .175, .06], TH); mm([a(-.05, .16, .16, .05), a(.30, .20, .08, .10), a(.65, .15, .02, .05), a(1.0, .08, 0, .02)], [.13, .20, .15, .05], TH); mm([a(-.06, .12, .10, -.24), a(.30, .18, -.02, -.20), a(.66, .14, -.06, -.14), a(1.04, .07, -.03, -.10)], [.14, .20, .145, .05], [TH, LO]); mm([a(.0, .02, .02, -.42), a(.34, .06, -.10, -.36), a(.72, .03, -.12, -.22), a(1.12, .0, -.10, -.14)], [.15, .20, .14, .045], [TH, LO]); mm([a(.05, -.12, -.05, .16), a(.42, -.10, -.06, .08), a(.92, -.08, -.02, .02)], [.15, .19, .08], TH)
    mm([Y(.16, 3.10, -2.45), Y(.40, 2.92, -2.25), a(.30, .10, -.02, -.32)], [.15, .20, .12], ['pelvis', TH], .08)
    # knee: cap, shin ridge, folds behind
    c.add([kn + Y(.0, .05, .12) * g, kn + Y(.0, -.06, .13) * g], [.085*g, .070*g], on=LO, k=.05, label=4); c.add([kn + Y(.10, 0, .0) * g], .085*g, on=LO, k=.05, label=4); c.add([kn + Y(-.09, 0, .0) * g], .085*g, on=LO, k=.05, label=4); c.crease([kn + Y(.15, -.02, -.10) * g, kn + Y(.04, .0, -.20) * g, kn + Y(-.12, -.02, -.12) * g], .07, .026, on=LO, n=12); c.crease([kn + Y(.15, .10, .03) * g, kn + Y(.05, .13, .16) * g, kn + Y(-.10, .10, .08) * g], .05, .014, on=LO, n=12)
    # shank
    g = q['leg_r'] * 1.17
    c.tube([kn, an], [(0, .145*g, .14*g, .17*g), (.22, .165*g, .135*g, .25*g), (.5, .125*g, .11*g, .18*g), (.8, .092*g, .095*g, .12*g), (1, .095*g, .11*g, .115*g)], on=[LO], k=.05, up=F, n=40, label=4)
    mm([b(.02, .06, 0, -.10), b(.24, .09, 0, -.17), b(.50, .06, 0, -.13), b(.78, .02, 0, -.12)], [.09, .135, .085, .03], LO, .028); mm([b(.04, -.06, 0, -.09), b(.26, -.08, 0, -.15), b(.52, -.05, 0, -.12), b(.78, -.01, 0, -.12)], [.085, .125, .08, .03], LO, .028); mm([b(.0, .06, 0, .06), b(.26, .08, 0, .07), b(.55, .05, 0, .07), b(.95, .0, .02, .10)], [.07, .095, .055, .025], LO, .028); c.add([b(.06, -.01, 0, .13), b(.5, -.01, 0, .10), b(.92, -.02, 0, .08)], [.045*g, .036*g, .03*g], on=LO, k=.045, n=20, label=4)
    c.add([b(.60, .01, -.02, -.10), b(.84, .0, 0, -.115), an + Y(0, .10, -.105) * g], [.030*g, .037*g, .050*g], on=LO, k=.07, up=F, n=16, label=4)                                                             # heel sinew
    c.add([an + Y(0, .12, -.095) * g, an + Y(0, .0, -.088) * g, an + Y(0, -.13, -.045) * g], [.050*g, .054*g, .032*g], on=FT, k=.12, up=F, n=12, label=4); c.add([an + Y(.060, .05, .0) * g, an + Y(.058, -.03, .01) * g], .050*g, on=FT, k=.07, label=4); c.add([an + Y(-.058, .05, .0) * g, an + Y(-.056, -.03, .01) * g], .050*g, on=FT, k=.07, label=4)
    for k in (-1, 1, 2.6): c.crease([an + Y(.11, .035 * k, .06) * g, an + Y(.02, .035 * k + .02, .14) * g, an + Y(-.09, .035 * k, .07) * g], .032, .011, on=FT, n=10)
    # foot: three sinews that fan out, toes with knuckles and pads
    g = q['leg_r'] * .94
    c.tube([an, f(.5), ba + Y(0, .03, 0)], [(0, .105*g, .11*g, .115*g), (.5, .105*g, .085*g, .085*g), (1, .165*g, .10*g, .10*g)], on=[FT], k=.05, up=F, n=24, label=5)
    for k, P in enumerate(r.toes):
        on = [f'toe{k+1}_{j}_L' for j in (1, 2, 3)]; s = (.98, 1.14, .98, .76)[k] * g ** .5; d = unit((P[3] - P[2]) * (1, 0, 1)); n = Y(d[2], 0, -d[0]); c.tube([ba + (P[0] - ba) * .3 + Y(0, .02, 0)] + P, [(0, .090*s, .085*s, .08*s), (.30, .070*s, .070*s, .070*s), (.44, .062*s, .062*s, .066*s), (.53, .078*s, .080*s, .070*s), (.64, .060*s, .060*s, .066*s), (.76, .072*s, .073*s, .068*s), (.86, .056*s, .058*s, .060*s), (1, .056*s, .062*s, .052*s)], on=on, k=.045, n=50, label=5)
        if k < 3: c.add([f(.05, (.05, 0, -.05)[2 - k], 0, .10), f(.55, (.07, 0, -.07)[2 - k], .01, .09), P[0] + Y(0, .075 * s, 0), P[0] + (P[1] - P[0]) * .8 + Y(0, .075 * s, 0)], [.018*s, .020*s, .020*s, .014*s], on=FT, k=.022, n=24, label=5)
        for z, u in ((.05, .100), (.36, .092), (.68, .084), (.95, .066)): p = P[0] + (P[3] - P[0]) * z; p = Y(p[0], .050 * s, p[2]); c.add([p - d * .055 * s, p + d * .055 * s], u * s, .055 * s, .046 * s, on=on, k=.05, label=5, n=5)
        for z in (.22, .50, .60, .84): p = curve(P, 40)[int(z * 39)]; c.crease([p + n * .075 * s - Y(0, .02, 0), p + Y(0, .068 * s, 0), p - n * .075 * s - Y(0, .02, 0)], .026 * s, .010 * s, on=on, n=10)
        s0 = P[3] - d * .05; ln = .36 * s; c.horn(f'claw{k}', [s0 + Y(0, .008, 0), s0 + d * ln * .42 + Y(0, .042, 0), s0 + d * ln * .80 + Y(0, -.012, 0), s0 + d * ln + Y(0, -.092, 0)], [(0, .056*s), (.3, .053*s), (.7, .030*s), (1, .003)], on[-1], 20, 12, flat=.74, kind='claw')
    c.close()


def blades(c, q, r):
    """The mane on the neck and the row down back and tail: spikes that lie back, none like the next, some broken; none where somebody would sit (neck root to between the shoulders)."""
    rng = np.random.default_rng(5); n = 0
    def spike(p, d, up, h, on, w=.145, brk=0, side=False, flat=.42, lean=1.): nonlocal n; b = -d; k = rng.uniform(.8, 1.25) * lean; c.horn(f'sp{n:02d}', [p - up * .06, p + up * h * .34 + b * h * .24 * k, p + up * h * .64 + b * h * .64 * k, p + up * h * .84 + b * h * 1.14 * k], [(0, h * w * 1.25), (.18, h * w), (.55, h * w * .62), (.85, h * w * .24), (1, .003)], on, 12, 9, flat=flat, up=d, kind='spine', side=side, broken=brk); rr = min(h * .15, .060); c.add([p - up * .05 + d * rr * 1.3, p - up * .06 - d * rr * 1.3], rr, rr * 1.05, on=on, k=.07, label=-1); n += 1
    def ring(t, g, low=False): s, u, dn = c.neck_R(t); up, p = c.ip(t, c.NU), c.ip(t, c.NC); g = np.radians(g); X = Y(1, 0, 0); v = dn if low else u; d = unit(np.cross(X, up)); return p + X * np.sin(g) * s * 1.02 + up * np.cos(g) * v * 1.05, d if d[2] > 0 else -d, unit(X * np.sin(g) / s + up * np.cos(g) / v), NECK[min(11, int(t * 12))]        # a place on the neck, at an angle from the top
    def row(place, a, b, size, gap):                                                      # place(t) -> foot, forward, up, joint; every third or fourth one is tall
        t, i = a, 0
        while t < b: big = 1. if i % 4 == 0 else (.62 if i % 2 else .45); h = size(t) * big * rng.uniform(.82, 1.18); p, d, up, on = place(t); spike(p, d, up, h, on, .14 if big == 1 else .18, .55 if rng.random() < .10 else 0); t += gap * (.55 + .9 * big) * rng.uniform(.85, 1.15); i += 1
    def back(t): z = -t; return Y(0, c.TT(z) + .015, z), Y(0, 0, 1), Y(0, 1, 0), SPINE[int(np.clip((z + 1.75) / .6 + .5, 0, 5))]
    def tail(t): d = unit(c.tp(max(0, t - .02)) - c.tp(t + .02)); up = unit(np.cross(d, (1, 0, 0))); up = up if up[1] > 0 else -up; return c.tp(t) + up * c.tr(t)[1], d, up, TAIL[min(15, int(t * 16))]
    row(back, -.55, 2.25, lambda t: .24 + .30 * np.exp(-((t + .10) / .75) ** 2) + .08 * np.sin(np.pi * np.clip((t + .6) / 2.9, 0, 1)), .20); row(tail, .010, .80, lambda t: .32 * (1 - .70 * t), .024)
    # the mane: rows of tall spines from the crown to before the seat, tallest behind the head's horns, shorter towards the sides; no two alike
    for g, a, b, gap, tall, w in ((0, .17, .985, .028, 1., .080), (13, .21, .975, .035, .86, .085), (27, .32, .965, .042, .60, .10), (43, .46, .955, .050, .38, .13)):
        t = a + gap * rng.uniform(0, .6)
        while t < b:
            h = (.28 + .56 * np.sin(np.pi * np.clip((t - .14) / .98, 0, 1)) ** .8) * tall * rng.choice((1., .84, .66)) * rng.uniform(.90, 1.12); p, d, o, on = ring(t, g + rng.uniform(-3, 3) * (g > 0)); near = [i for i, x in enumerate(bones.SPIKES) if abs(x - t) < .016 and g == 0]
            spike(p, d, o, h, f'spike_{near[0] + 1}' if near else on, w, .60 if rng.random() < .04 else 0, g > 0, .55, .85); t += gap * rng.uniform(.8, 1.2)
    # small spikes along the throat, on both sides of its broad plates
    for g, a, b, h0 in ((154, .965, .40, .19), (128, .955, .66, .12)):
        t = a
        while t > b: p, d, o, on = ring(t, g + rng.uniform(-4, 4), True); f = (t - b) / (a - b); spike(p, d, o, h0 * (.35 + .65 * f) * rng.uniform(.75, 1.2), on, .17, 0, True, .7, 1.15); t -= rng.uniform(.030, .046)
    for i, P in enumerate(r.rays): c.horn(f'ray{i}', P, [(0, .050), (.3, .034), (.7, .020), (1, .006)], f'vane_{i + 1}_L', 14, 8, flat=1., kind='spine')
