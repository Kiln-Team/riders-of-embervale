# SPDX-License-Identifier: MIT
"""Three builds of the jungle fox in clay, for the outlines.  a: the sail ears, b: the wader, c: the roof tail.

A build is a table of measures (metres, x the fox's left, y up, z towards the nose; joint names are the horse's where a part is the same) and the strokes that
hang on those joints. The clay tool (art/kit/film/tool, `skin`) makes the mesh. Written after the snow leopard's scripts (art/mounts: beast.py, leopard.py)."""
import numpy as np

from beast import A, V, S7, Clay, quad, rope, limb, ball, headframe, tuft, legs, unit, nose_up, to_left

Q = {}
# ---------------------------------------------------------------------------------------------- A: the sail ears
Q['a'] = dict(
    trunk=[(-1.06, 1.38, 1.14, .11), (-.90, 1.49, 1.01, .24), (-.62, 1.53, .97, .285), (-.28, 1.49, 1.00, .25), (.08, 1.50, .88, .275), (.42, 1.55, .75, .31), (.72, 1.60, .73, .30), (.96, 1.55, .86, .235), (1.10, 1.47, 1.06, .12)],
    neck=[(1.42, .94), (1.54, 1.15), (1.66, 1.33)], neck_r=[(0, .28, .22, .30), (.45, .24, .20, .27), (1, .21, .18, .23)], head=(.82, -15), wide=1.18,
    tail=[(1.38, -1.06), (1.22, -1.42), (.94, -1.80), (.74, -2.18), (.72, -2.58), (.90, -2.90)],
    tail_r=[(0, .10, .10, .11), (.12, .17, .17, .18), (.45, .27, .26, .28), (.74, .26, .25, .25), (.92, .17, .17, .17), (1, .025, .025, .025)],
    fore=[(.17, 1.16, .70), (.185, .82, .52), (.17, .31, .61), (.175, .085, .69), (.18, .045, .85)],
    hind=[(.15, 1.28, -.76), (.215, .86, -.52), (.19, .47, -.97), (.19, .085, -.86), (.19, .045, -.69)],
    bone=1.0, paw=1.0, seat=.10, ear=dict(base=(.235, .12, .18), tip=(1.02, 1.24, -.18), wide=.42, deep=.20, root=.58, top=.32, point=.82, out=.55, thick=.040, frame=((-.62, .72), (-.20, .90), (.24, .86), (.66, .66))), tuftiness=1.0)
# ---------------------------------------------------------------------------------------------- B: the wader
Q['b'] = dict(
    trunk=[(-.96, 1.66, 1.42, .10), (-.80, 1.78, 1.30, .22), (-.55, 1.80, 1.28, .25), (-.22, 1.76, 1.33, .215), (.12, 1.79, 1.19, .24), (.46, 1.85, 1.05, .275), (.74, 1.91, 1.05, .265), (.93, 1.84, 1.20, .20), (1.05, 1.74, 1.40, .10)],
    neck=[(1.72, .90), (1.91, 1.11), (2.05, 1.31)], neck_r=[(0, .24, .20, .28), (.45, .20, .17, .22), (1, .18, .15, .19)], head=(.82, -17), wide=1.08,
    tail=[(1.60, -1.00), (1.42, -1.22), (1.14, -1.40), (.90, -1.54), (.74, -1.70), (.70, -1.92)],
    tail_r=[(0, .08, .08, .09), (.15, .13, .13, .14), (.5, .19, .19, .20), (.80, .17, .17, .17), (.93, .12, .12, .12), (1, .025, .025, .025)],
    fore=[(.165, 1.40, .68), (.175, 1.05, .53), (.165, .46, .62), (.175, .09, .68), (.19, .045, .90)],
    hind=[(.15, 1.55, -.66), (.21, 1.10, -.42), (.18, .62, -.92), (.19, .09, -.80), (.20, .045, -.58)],
    bone=.86, paw=1.24, seat=.08, ear=dict(base=(.165, .16, .16), tip=(.38, .80, .02), wide=.19, deep=.11, root=.62, top=.32, point=.85, out=.42, thick=.03, frame=((0, .6),)), tuftiness=1.0, web=1, crest=1)
# ---------------------------------------------------------------------------------------------- C: the roof tail
Q['c'] = dict(
    trunk=[(-1.22, 1.20, 1.00, .10), (-1.02, 1.33, .86, .24), (-.72, 1.37, .83, .27), (-.32, 1.33, .86, .255), (.08, 1.34, .79, .27), (.44, 1.40, .72, .295), (.76, 1.45, .73, .28), (1.00, 1.41, .83, .225), (1.15, 1.33, 1.00, .11)],
    neck=[(1.26, .92), (1.36, 1.14), (1.48, 1.33)], neck_r=[(0, .26, .22, .30), (.45, .23, .20, .26), (1, .20, .175, .22)], head=(.78, -10), wide=1.24,
    tail=[(1.30, -1.20), (1.86, -1.58), (2.66, -1.55), (3.22, -1.04), (3.40, -.30), (3.38, .45), (3.22, 1.10)],
    tail_r=[(0, .12, .12, .13), (.10, .19, .18, .19), (.35, .34, .22, .24), (.60, .62, .20, .18), (.80, .72, .17, .15), (.94, .50, .12, .11), (1, .08, .04, .04)], tails=14,
    fore=[(.21, 1.02, .72), (.235, .70, .54), (.215, .28, .64), (.225, .085, .72), (.235, .045, .92)],
    hind=[(.19, 1.10, -.90), (.27, .72, -.66), (.25, .40, -1.08), (.255, .085, -.98), (.265, .045, -.78)],
    bone=1.18, paw=1.28, seat=.10, ear=dict(base=(.18, .14, .18), tip=(.40, .60, .10), wide=.17, deep=.10, root=.64, top=.34, point=.60, out=.45, thick=.03, frame=((0, .55),)), tuftiness=1.0, web=1, fringe=1)

# ---------------------------------------------------------------------------------------------- D: the one we chose: bigger ears and a bushy tail
Q['d'] = dict(Q['b'],
    trunk=[(-.98, 1.665, 1.42, .115), (-.82, 1.755, 1.31, .205), (-.56, 1.805, 1.30, .250), (-.22, 1.81, 1.33, .252), (.12, 1.815, 1.25, .252), (.46, 1.855, 1.14, .255), (.74, 1.885, 1.12, .245), (.93, 1.865, 1.22, .185), (1.05, 1.80, 1.40, .10)],          # lean: the volume is fur
    neck=[(1.70, .90), (1.85, 1.13), (1.94, 1.35)], neck_r=[(0, .24, .22, .31), (.45, .185, .19, .25), (1, .15, .16, .19)],
    tail=[(1.60, -.98), (1.50, -1.34), (1.28, -1.70), (1.12, -2.08), (1.10, -2.44), (1.27, -2.74)],          # as long as the body with its hair, and off the ground
    tail_r=[(0, .090, .090, .100), (.12, .072, .072, .076), (.45, .058, .058, .060), (.74, .050, .050, .050), (.92, .036, .036, .036), (1, .014, .014, .014)],
    fore=[(.165, 1.42, .69), (.172, 1.07, .53), (.148, .44, .600), (.150, .095, .690), (.160, .040, .880)],
    hind=[(.15, 1.54, -.66), (.205, 1.08, -.40), (.175, .575, -.925), (.180, .095, -.800), (.188, .040, -.615)],
    head=(.88, -15),          # big for the body, like a young fox's
    bone=1.0, paw=.96, ear=dict(base=(.198, .118, .165), tip=(.515, .632, -.045), wide=.245, out=.52),          # the length kept, the width 1.2 times B's
    web=1, crest=0, anatomy=1, locks=1, head2=1)
# the same body with the fifth head: a sixth larger under ears of the same size, the neck's end drawn back for it. e: the grown fox, f: the younger one
Q['e'] = dict(Q['d'], neck=[(1.70, .90), (1.845, 1.105), (1.930, 1.265)], head=(1.06, -15), ear=dict(base=(.245, .195, .225), tip=(.485, .660, .160), wide=.2034, out=.50), face='A')
Q['f'] = dict(Q['e'], face='B')


def anatomy(c, q, s, e, w, p, h, kn, an, g, top, low, near):
    """Bone and tendon on the legs, blade and breastbone on the trunk: what keeps a leg from being a pipe."""
    b = q['bone']
    # the point of the elbow, the muscle before the forearm, the tendon cord behind it with its groove
    c.add([e + V(0, -.005, -.050 * b), e + V(0, .055, -.080 * b)], A([.042, .028]) * b, on=['upper_arm_L', 'forearm_L'], k=.035, label=4)
    c.add([e + V(.028 * b, -.01, .028), e + (w - e) * .32 + V(.022 * b, 0, .030), e + (w - e) * .66 + V(.006, 0, .012)], A([.050, .042, .012]) * b, on='forearm_L', k=.035, n=12, label=4)
    c.add([e + V(.006, -.02, -.012), e + (w - e) * .26 + V(.004, 0, -.018), e + (w - e) * .55 + V(0, 0, -.010)], A([.072, .056, .020]) * b, on='forearm_L', k=.045, n=12, label=4)
    c.add([e + (w - e) * .22 + V(-.004, 0, -.064 * b), e + (w - e) * .62 + V(0, 0, -.064 * b), w + V(0, .015, -.064 * b)], A([.030, .017, .017]) * b, on='forearm_L', k=.012, n=14, label=4)
    c.crease([e + (w - e) * .34 + V(.050 * b, 0, -.028), e + (w - e) * .94 + V(.043 * b, 0, -.030)], .026 * b, .007 * b, on='forearm_L', n=10) if not q.get('head2') else None
    # the wrist: the bone behind with its pad, the knob in front, the dew claw
    c.add([w + V(0, -.010, -.050 * b), w + V(0, -.048, -.042 * b)], A([.022, .015]) * b, on='forefoot_L', k=.022, label=4)
    c.add([w + V(-.014, .016, .026 * b), w + V(-.012, -.030, .026 * b)], A([.036, .030]) * b, on='forefoot_L', k=.028, label=4)
    c.crease([w + V(.004, -.070, .052 * b), p + V(.004, .070, .040)], .015, .006, on='forefoot_L', n=8) if not q.get('head2') else None
    c.horn('claw', [w + V(-.042 * b, -.058, .012), w + V(-.052 * b, -.078, .024), w + V(-.048 * b, -.095, .030)], [(0, .009), (.6, .006), (1, .001)], 'forefoot_L', 8, 7, kind='claw')
    # behind: the knee cap, the calf, the great tendon to the point of the hock with a hollow before it, the shin's edge
    c.add([kn + V(0, .055, .038 * b), kn + V(0, -.020, .036 * b)], A([.044, .038]) * b, on=['thigh_L', 'lower_leg_L'], k=.045, label=4)
    c.add([kn + V(0, .02, -.072 * b), kn * .66 + an * .34 + V(0, .02, -.074 * b), (kn + an) / 2 + V(0, 0, -.050 * b)], A([.064, .050, .018]) * b, on='lower_leg_L', k=.04, n=12, label=4)
    heel = an + V(0, .050, -.090 * b)
    c.add([(kn + an) / 2 + V(0, .030, -.078 * b), an * .68 + kn * .32 + V(0, .02, -.096 * b), heel], A([.022, .017, .020]) * b, on='lower_leg_L', k=.010, n=16, label=4)
    c.add([heel, an + V(0, -.015, -.030 * b)], A([.033, .040]) * b, on='hind_foot_L', k=.020, label=4)
    c.add([kn * .82 + an * .18 + V(0, 0, .046 * b), an * .72 + kn * .28 + V(0, 0, .028 * b)], A([.024, .015]) * b, on='lower_leg_L', k=.02, n=8, label=4)
    c.crease([an + V(.040 * b, -.050, -.012), g + V(.034, .095, -.012)], .018, .006, on='hind_foot_L', n=8) if not q.get('head2') else None
    if q.get('head2'):          # under fur: no ridges, pits or hollows on the trunk, the hair would part round every one of them
        c.add([s + V(.045, -.01, .075), s + V(.030, -.085, .095)], [.062, .046], on='upper_arm_L', k=.08, label=4)
        c.add([V(0, low(1.0) + .17, 1.02), V(0, low(.82) + .075, .86)], [.066, .085], on=near(.95), k=.085, label=1)
        return
    soft = 1.0
    # the trunk: the blade's ridge, the point of the shoulder, the breastbone, the hollow between neck and shoulder, the hip, the split of the thigh
    ts = top(s[2])
    c.crease([V(.165, ts - .05, s[2] - .20), V(.215, (ts + s[1]) / 2, s[2] - .07), s + V(.10, .06, .02)], [.012, .055, .040], .016 * soft, on='shoulder_L', n=12)
    c.add([s + V(.045, -.01, .075), s + V(.030, -.085, .095)], [.062, .046], on='upper_arm_L', k=.05, label=4)
    c.add([V(0, low(1.0) + .17, 1.02), V(0, low(.82) + .075, .86)], [.066, .085], on=near(.95), k=.06, label=1)
    c.crease([V(.165, ts - .01, s[2] + .05), V(.205, s[1] + .06, s[2] + .17), V(.135, s[1] - .12, s[2] + .21)], .065, .020 * soft, on=near(s[2]), n=12)
    c.add([V(.125, top(h[2]) - .055, h[2] + .05), V(.165, top(h[2]) - .12, h[2] - .02)], [.056 - .016 * (soft < 1), .046], on='pelvis_hip_L', k=.05, label=4)
    c.crease([V(.165, top(h[2]) - .09, h[2] - .17), h + V(.075, -.12, -.17), kn + V(.052, .05, -.115)], [.048, .040, .010], .016 * soft, on='thigh_L', n=14)
    c.crease([V(0, top(z_) + .008, z_) for z_ in (-.18, -.45, -.72)], .050, .014 * soft, on=near(-.45), n=10)


def paw(c, a, b, s, on, web=False, claw=True):
    """a: ball of the foot, b: the toe tips. A fox's paw is small, oval and springy: four toes with arched knuckles, the two in the middle ahead, deep splits between them,
    a pad under each and one broad one behind, short curved claws, tufts of hair over the splits; web: the toes spread, skin between them."""
    d = b - a; spread = 1.48 if web else 1.0; u = unit(d)
    at = lambda x, along, up: a + V(x * s * spread, up * s, 0) + d * along
    c.add([a + V(0, .02, -.055), a + d * .22 + V(0, .004, 0)], [.064 * s, .082 * s], [.060 * s, .052 * s], [.048 * s, .040 * s], on=on, k=.04, label=5)
    length = float(np.linalg.norm(d))
    blob(c, 'pad', at(0, .24, -.034), V(.050 * s, 0, 0), V(0, .018 * s, 0), u * length * .17, on[0], 'pad')                  # the broad pad
    toes = ((-.066, .80), (-.024, 1.0), (.024, 1.0), (.066, .80))
    for x, f in toes:
        P = [at(x * .55, .20, .010), at(x * .92, .50 * f + .04, .040), at(x * 1.06, .76 * f + .04, .026), at(x * 1.10, .90 * f + .02, -.006)]
        c.add(P, A([.029, .028, .026, .021]) * s, on=on, k=.008, n=12, label=5)
        c.add([at(x * .98, .48 * f + .05, .056), at(x * 1.04, .66 * f + .05, .058)], A([.023, .026]) * s, on=on, k=.008, n=6, label=5)             # the knuckle
        blob(c, 'pad', at(x * 1.08, .80 * f + .05, -.027), V(.018 * s, 0, 0), V(0, .013 * s, 0), u * length * .11, on[-1], 'pad', m=12, n=18)                          # the toe's pad
        if claw:
            t = P[-1]; c.horn('claw', [t - u * .004 * s + V(0, .008 * s, 0), t + u * .022 * s + V(0, .003 * s, 0), t + u * .034 * s + V(0, -.020 * s, 0)], [(0, .0125 * s), (.55, .0080 * s), (1, .0008)], on[-1], 9, 7, kind='claw', flat=.7)
        for k_ in (-1, 0, 1):                                                                                  # hair over the claw's root
            blade(c, at(x * 1.04 + k_ * .008, .66 * f + .05, .054 - .006 * abs(k_)), u + V(k_ * .22 + x * 1.4, -.50, 0), .062 * s * (1 - .2 * abs(k_)), .0105 * s, on[-1], bend=(0, -.16, 0), flat=.34)
    for x0, x1 in ((-.046, -.050), (0, 0), (.046, .050)):                                                          # the splits between the toes
        c.crease([at(x0 * .8, .40, .070), at(x0, .70, .054), at(x1 * 1.1, .98, .014)], .014 * s, .021 * s, on=on[-1], n=8)
        for k_ in range(3):
            blade(c, at(x0 * (.75 + .1 * k_), .26 + .12 * k_, .050 - .004 * k_), u + V(x0 * 2.0, -.28, 0), .052 * s * np.linalg.norm(d) / .17, .009 * s, on[-1], bend=(0, -.12, 0), flat=.3)
    if web:
        c.add([at(-.058, .34, -.012), at(.058, .34, -.012)], [.026 * s, .026 * s], [.008, .008], [.008, .008], on=on, k=.022, label=5)
        for (x0, f0), (x1, f1) in zip(toes[:-1], toes[1:]):                                                        # skin from toe to toe, its edge hollow
            c.add([at(x0 * 1.02, .84 * f0, .024), at((x0 + x1) * .51, .66 * min(f0, f1), .020), at(x1 * 1.02, .84 * f1, .024)], [.036 * s, .032 * s, .036 * s], [.0085, .0085, .0085], on=on[-1], k=.012, n=10, label=5)


TOES = ((-.0625, .136), (-.0235, .184), (.0235, .184), (.0625, .136))          # side, how far the tip reaches before the ball of the foot (metres)
SPLITS = ((-.0430, .070, .130), (0., .090, .170), (.0430, .070, .130))          # side, from, to


def paw2(c, a, b, s, on):
    """A fox's paw: a compact oval, four arched toes held together, the two in the middle ahead, their splits hidden half under hair; a short web low between them, a pad under each and a
    broad one behind, short curved claws. a: ball of the foot, b: the toe tips; heights are from the ground. Leaves its frame in c.feet for the hair."""
    u = unit((b - a) * (1, 0, 1)); o = a * (1, 0, 1); S = np.cross(V(0, 1, 0), u)
    at = lambda x, f, y: o + S * x * s + u * f * s + V(0, y * s, 0)          # noqa: E731
    c.add([at(0, -.040, .112), at(0, .020, .092), at(0, .085, .074)], A([.052, .070, .078]) * s, A([.046, .046, .036]) * s, A([.048, .056, .050]) * s, on=on, k=.034, label=5, n=9)
    c.add([at(0, .060, .050), at(0, .128, .043)], A([.060, .050]) * s, A([.024, .020]) * s, A([.022, .020]) * s, on=on, k=.010, label=5, n=6)          # nothing hollow between the toes
    blob(c, 'pad', at(0, .030, .019), S * .050 * s, V(0, .019 * s, 0), u * .040 * s, on[0], 'pad')
    for x, tip in TOES:
        c.add([at(x * .82, .050, .076), at(x, tip - .070, .078), at(x * 1.02, tip - .036, .060), at(x * 1.02, tip - .022, .041)], A([.034, .0335, .0325, .0285]) * s, on=on, k=.006, n=16, label=5)
        blob(c, 'pad', at(x * 1.02, tip - .034, .0130), S * .021 * s, V(0, .0130 * s, 0), u * .027 * s, on[-1], 'pad', m=12, n=18)
        c.horn('claw', [at(x * 1.03, tip - .010, .045), at(x * 1.04, tip + .013, .042), at(x * 1.04, tip + .027, .024)], [(0, .0088 * s), (.5, .0068 * s), (.9, .0028 * s), (1, .0010)], on[-1], 14, 12, kind='claw', flat=.62)
    for (x0, f0), (x1, f1) in zip(TOES[:-1], TOES[1:]):          # the web, its edge hollow
        m = min(f0, f1)
        c.add([at(x0, m - .036, .036), at((x0 + x1) / 2, m - .050, .032), at(x1, m - .036, .036)], [.026 * s, .022 * s, .026 * s], [.008, .008, .008], [.008, .008, .008], on=on[-1], k=.010, n=9, label=5)
    c.feet = getattr(c, 'feet', []) + [dict(o=o, u=u, S=S, s=s)]


def ear_width(v, wide, root, top, point):
    """How wide the ear is at v (0 foot, 1 tip)."""
    if v < top: return wide * (root + (1 - root) * np.sin(v / top * np.pi / 2)) * (.40 + .60 * min(v / .20, 1.0) ** .7)
    return wide * max(1 - ((v - top) / (1 - top)) ** (1.15 + 1.3 * (1 - point)), 0) ** (1.0 - .38 * (1 - point) - .10)


def ear_low(o, tip):
    """The bowl starts a little inside the skull, so that its lower edge is not seen."""
    return o - (tip - o) * .14


def ear_part(c, o, tip, face, wide, deep, on, root=.8, top=.3, point=.7, thick=.018, rows=34, cols=25, frame=()):
    """An ear: a bowl whose cup opens towards `face`. root: how wide the foot is against the widest; top: where it is widest (0 foot, 1 tip); point: 0 a round tip, 1 a sharp one."""
    X = tip - o; long = np.linalg.norm(X); X = X / long; Z = unit(face - X * (face @ X)); S = np.cross(X, Z); P = []
    o0, o = o, ear_low(o, tip); long = np.linalg.norm(tip - o)
    for v in np.linspace(0, 1, rows):
        w = max(ear_width(v, wide, root, top, point), .006); dd = deep * (1 - .65 * v) * min(1, w / wide * 1.3); mid = o + X * long * v - Z * deep * .25 * np.sin(v * np.pi) * v
        t = np.linspace(-1, 1, cols); u_ = np.sin(t * np.pi / 2); th = (.006 + thick * (1 - .6 * v) * np.sqrt(np.maximum(1 - u_ ** 2, 0))) * min(1, w / wide * 1.6 + .08)
        q0 = mid + np.outer(u_ * w, S) - np.outer(dd * (1 - u_ ** 2), Z)
        P += list(q0 - np.outer(th / 2 + .002, Z)) + list((q0 + np.outer(th / 2 + .002, Z))[::-1])
    k = 2 * cols; P = np.array(P)
    F = np.array([f for i in range(rows - 1) for j in range(k) for f in ((i * k + j, i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k), (i * k + j, (i + 1) * k + (j + 1) % k, (i + 1) * k + j))])
    a = P[F]; vol = np.einsum('ij,ij->i', a[:, 0] - o, np.cross(a[:, 1] - o, a[:, 2] - o)).sum()
    c.part('earbowl', P, F if vol > 0 else F[:, ::-1], on, 'earbowl', True)
    if frame:                                                                               # a thick rim and a few veins on the inside, standing out
        def surf(v, u_):
            w = max(ear_width(v, wide, root, top, point), .006); dd = deep * (1 - .65 * v) * min(1, w / wide * 1.3)
            return o + X * long * v - Z * deep * .25 * np.sin(v * np.pi) * v + S * u_ * w - Z * dd * (1 - u_ ** 2)
        for u_ in (-.97, .97):
            c.horn('rim', [surf(v, u_) for v in np.linspace(.14, .985, 15)], [(0, .0006), (.14, .027), (.5, .022), (1, .006)], on, 40, 8, kind='earbowl', side=True, up=tuple(Z))
        c.horn('midrib', [surf(v, 0) - Z * .018 for v in np.linspace(.06, .78, 10)], [(0, .026), (.5, .015), (1, .001)], on, 24, 8, kind='earbowl', side=True, up=tuple(Z))          # the ridge down its back
        for u_, end in frame:
            c.horn('vein', [surf(v, u_ * min(1.0, .35 + v)) + Z * (.012 * (1 - v)) for v in np.linspace(.20, end, 10)], [(0, .0004), (.3, .012), (.6, .007), (1, .001)], on, 24, 6, kind='earbowl', side=True, up=tuple(Z))


def more(r, q):
    """The fox's own joints: ears, eyes."""
    i = r.i('head'); o = r.head[i]; L = np.linalg.norm(r.tip[i] - o); z = (r.tip[i] - o) / L; y = np.cross(z, V(1, 0, 0)); H = lambda a, b, cc: o + (V(1, 0, 0) * a + y * b + z * cc) * L
    e = q['ear']; r.add('ear_L', 'head', H(*e['base']), H(*e['tip'])); E = H(*EYE); r.add('eye_L', 'head', E, E + unit(V(.45, .02, .89)) * .05 * L)


EYE = (.117, .062, .545)                                                                   # the left eye, in head lengths: set to the front, under a flat brow


def blade(c, p, d, ln, wide, on, side=True, up=(0, 1, 0), bend=(0, -.18, 0), flat=.30, kind='earbowl'):
    """A lock of long hair as a flat pointed leaf, for what fur does to an outline."""
    p, d = A(p, float), unit(d); q = p + d * ln * .55; t = p + d * ln + V(*bend) * ln
    c.horn('lock', [p - d * ln * .12, q, t], [(0, wide * .15), (.20, wide), (.50, wide * .76), (1, wide * .04)], on, 8, 8, kind=kind, side=side, flat=flat, up=up)


def blob(c, name, o, X, Y, Z, on, kind, side=True, m=24, n=32, warp=None):
    """A stiff ball pressed into shape: X, Y, Z are its half axes; warp bends the unit ball first."""
    u = np.linspace(0, np.pi, m)[1:-1]; w = np.arange(n) / n * 2 * np.pi; rows = len(u)                   # one point at each pole, or the shading shows a dot there
    U = np.stack([np.sin(u)[:, None] * np.cos(w)[None], np.cos(u)[:, None] + 0 * w[None], np.sin(u)[:, None] * np.sin(w)[None]], -1).reshape(-1, 3)
    U = np.vstack([U, [0, 1, 0], [0, -1, 0]])
    if warp: U = warp(U)
    P = o + U[:, :1] * X + U[:, 1:2] * Y + U[:, 2:] * Z
    top, bot, last = rows * n, rows * n + 1, (rows - 1) * n
    F = np.array([f for i in range(rows - 1) for j in range(n) for f in ((i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n), (i * n + j, (i + 1) * n + (j + 1) % n, (i + 1) * n + j))]
                 + [(top, (j + 1) % n, j) for j in range(n)] + [(bot, last + j, last + (j + 1) % n) for j in range(n)])
    a = P[F] - o; vol = np.einsum('ij,ij->i', a[:, 0], np.cross(a[:, 1], a[:, 2])).sum()
    c.part(name, P, F if vol > 0 else F[:, ::-1], on, kind, side)


def mouth(c, a):
    """A mouth that opens: the upper head ends in a flat palate with lips hanging past it; the lower jaw is a piece of its own (a group, so that the two never grow together),
    with a floor, a tongue, gums and teeth: two long fangs above and below, the lower ones in front, small incisors and the little pointed cheek teeth of a fox."""
    H, L = c.H, c.L
    c.add([H(0, -.066, .902), H(.024, -.066, .894)], A([.012, .012]) * L, A([.014, .014]) * L, A([.015, .016]) * L, on='head', k=.012 * L, up=c.hy, n=6, label=9)
    c.cut([H(0, -.150, .44), H(0, -.118, .58), H(0, -.112, .74), H(0, -.092, .94)], A([.104, .072, .050, .034]) * L, A([.070, .046, .042, .034]) * L, A([.060, .050, .046, .040]) * L, on='head', k=.008 * L, up=c.hy, n=18, e=3)

    def gum(row, on, r=.0105):
        for sx in (1,): c.add([H(*p) for p in row], r * L, on=on, k=.008 * L, label=9, n=10)

    up = [(.012, -.066, .885), (.034, -.068, .835), (.046, -.068, .775), (.068, -.070, .690), (.086, -.072, .590), (.100, -.076, .500)]
    gum(up, 'head')
    c.add([H(.022, -.066, .896), H(.052, -.076, .866), H(.064, -.085, .780), H(.082, -.093, .690), H(.104, -.099, .590), H(.122, -.098, .490), H(.128, -.084, .400)],
          A([.010, .014, .015, .016, .018, .021, .022]) * L, A([.010, .016, .020, .022, .026, .030, .030]) * L, A([.008, .012, .015, .016, .018, .022, .022]) * L, on='head', k=.012 * L, up=c.hy, n=30, label=9)
    c.open(.010 * L)
    a([(0, -.145, .24), (0, -.140, .45), (0, -.122, .65), (0, -.100, .81)], [.112 * c.q.get('wide', 1.0), .090, .068, .050], [.074, .062, .052, .040], [.104, .084, .062, .040], k=.030, on='jaw', n=16)      # lower jaw
    a([(0, -.114, .745), (0, -.108, .800)], [.042, .030], [.030, .022], [.036, .026], k=.028, on='jaw', n=6)                                             # the chin
    c.cut([H(0, -.076, .40), H(0, -.064, .58), H(0, -.058, .72), H(0, -.054, .82)], A([.082, .052, .032, .018]) * L, A([.030, .028, .026, .022]) * L, A([.034, .032, .026, .018]) * L, on='jaw', k=.010 * L, up=c.hy, n=14, e=2.4)
    c.horn('tongue', [H(0, -.130, .30), H(0, -.096, .50), H(0, -.084, .66), H(0, -.078, .785)], [(0, .022 * L), (.55, .018 * L), (.86, .013 * L), (1, .004 * L)], 'jaw', 26, 16, kind='tongue', side=False, flat=2.4, up=tuple(c.hy))
    low = [(.008, -.066, .842), (.028, -.070, .815), (.038, -.074, .760), (.046, -.080, .670), (.056, -.086, .590), (.068, -.094, .500)]
    gum(low, 'jaw')
    c.close()

    def tooth(path, r, on, flat=.75):
        c.horn('tooth', [H(*p) for p in path], [(0, r * L), (.45, r * .72 * L), (.80, r * .34 * L), (1, .0006)], on, 12, 9, kind='tooth', flat=flat)

    tooth([(.044, -.060, .778), (.050, -.100, .792), (.047, -.140, .772)], .0150, 'head')                     # the upper fangs, curved back
    tooth([(.032, -.084, .808), (.040, -.048, .826), (.037, -.012, .812)], .0130, 'jaw')                      # the lower ones, in front of them
    for x, z_ in ((.006, .890), (.017, .884), (.029, .870)):
        tooth([(x, -.060, z_ - .006), (x * 1.04, -.070, z_ - .003), (x * 1.04, -.079, z_ - .006)], .0052 if x < .02 else .0064, 'head')
        tooth([(x * .9, -.068, z_ - .040), (x * .9, -.055, z_ - .036), (x * .9, -.044, z_ - .040)], .0045, 'jaw')
    for x, z_, ln in ((.064, .715, .030), (.076, .650, .034), (.087, .585, .040), (.097, .515, .036)):
        tooth([(x, -.066, z_), (x + .001, -.066 - ln * .6, z_ - .004), (x, -.066 - ln, z_ - .014)], .0100, 'head', .45)
    for x, z_, y, ln in ((.043, .705, -.076, .026), (.049, .640, -.080, .030), (.056, .575, -.084, .034), (.064, .515, -.090, .028)):
        tooth([(x, y, z_), (x + .001, y + ln * .6, z_ - .002), (x, y + ln, z_ - .010)], .0092, 'jaw', .45)


def eyes(c):
    """An almond eye set slanting and deep under the brow: a ball, lids that lie on it, the upright slit of a fox's pupil."""
    H, L = c.H, c.L
    E, R = H(*EYE), .066 * L; f = unit(V(.48, .02, .88)); sd = unit(np.cross(V(0, 1, 0), f)); u = np.cross(f, sd); u = u if u[1] > 0 else -u
    u_ = unit(u - sd * .34); sd_ = unit(np.cross(u_, f)); sd_ = sd_ if sd_[0] > 0 else -sd_                                                                    # slanting: the outer corner higher
    c.cut([E - f * R * .2, E + f * R * 1.6], [.80 * R, .76 * R], [.62 * R, .58 * R], [.54 * R, .50 * R], on='head', k=.014 * L, up=u_, n=5)
    C, rb = E - f * R * .38, R * .96
    ball(c, 'eye', C, rb, 'head')

    def on_ball(t, h, r):                                                                              # t: -1 inner corner .. 1 outer corner; h: up the ball
        return C + unit(f + sd_ * np.tan(t * .68) + u_ * h) * rb * r
    T_ = np.linspace(-1.35, 1.35, 17); arch = np.clip(1 - (T_ / 1.35) ** 2, 0, 1) ** .8                   # the corners run out to the rim of the socket
    for lift, edge, fold, r_e, r_f in ((1, .66, 1.10, .130, .23), (-1, .50, .90, .105, .19)):
        c.add([on_ball(t, lift * edge * a_ + .09 * t * t, 1.07) for t, a_ in zip(T_, arch)], R * r_e, on='head', k=.002 * L, label=3)                             # the lid's edge lies on the ball
        c.add([on_ball(t, lift * (fold * a_ + .13) + .09 * t * t, 1.13) for t, a_ in zip(T_, arch)], R * r_f, on='head', k=.012 * L, label=3)                     # and its fold grows out of the face
    for t_ in (-1.35, 1.35):                                                                           # the corners, closed to the socket's wall
        c.add([on_ball(t_, .16, 1.07), E + sd_ * np.sign(t_) * R * .92 + u_ * R * .12 + f * R * .12], [R * .21, R * .17], on='head', k=.008 * L, label=3)
    over = lambda deg, h: C + unit(f * np.cos(np.radians(deg)) + sd_ * np.sin(np.radians(deg)) + u_ * h) * rb * 1.04          # round the ball's outer side, outside it
    for h_, r_ in ((.34, .24), (.04, .26), (-.26, .24), (-.52, .21), (-.76, .19)):                                                                       # the ball stands out of the face's side: skin goes round it
        c.add([over(54, h_ * .7), over(78, h_), over(104, h_)], [R * r_, R * (r_ + .08), R * (r_ + .06)], on='head', k=.012 * L, label=3)
    c.crease([on_ball(-1.55, .02, 1.22), H(.078, .020, .642), H(.066, -.006, .715)], [.003 * L, .008 * L, .004 * L], .0050 * L, on='head', up=c.hy, n=10)          # the line from the inner corner down the nose
    blob(c, 'pupil', C + f * rb * .985, sd_ * R * .14, u_ * R * .45, f * R * .07, 'head', 'pupil')


def nose(c):
    """The leather of the nose: wider above, flat in front, a comma of a nostril to each side and the split below."""
    H, L = c.H, c.L; Y, Z = c.hy, c.hz

    def warp(U):
        x, y, z = U[:, 0].copy(), U[:, 1].copy(), U[:, 2].copy()
        x *= 1 + .24 * y
        front = np.clip(z, 0, None)
        z = np.where(z > 0, z ** .62, z)
        for sx in (-1, 1):
            dx, dy = x - sx * .60, y - .02
            a, b = (dx * sx * .80 - dy * .60), (dx * sx * .60 + dy * .80)                                  # slanting
            hole = np.exp(-((a / .34) ** 2 + (b / .17) ** 2) ** 1.6) * (front > 0)
            z -= .62 * hole
            x -= sx * .10 * hole
        z -= .22 * np.exp(-(x / .075) ** 2) * np.clip((-y - .25) / .3, 0, 1) * (front > 0)
        return np.stack([x, y, z], 1)
    blob(c, 'nose', H(0, .003, .956), V(1, 0, 0) * .058 * L, Y * .046 * L, Z * .040 * L, 'head', 'nose', False, 48, 64, warp)



def head(c, q):
    """A fox's head: a wide wedge. Broad short skull, a ruff of cheek fur, a muzzle that is thick at its root and ends small, a slight step at the brow, almond eyes set slanting
    under it. Points are parts of the head's length: side, up, forward."""
    H, L = headframe(c); w = q.get('wide', 1.0)

    def a(P, side, up=None, down=None, k=.05, on='head', e=2.0, **kw):
        up = side if up is None else up
        c.add([H(*p) for p in P], A(side) * L, A(up) * L, A(up if down is None else down) * L, on=on, k=k * L, up=c.hy, label=3, e=e, **kw)

    a([(0, .030, .06), (0, .050, .34)], [.215 * w, .228 * w], [.185, .178], [.215, .205], .09)                                                               # skull
    a([(0, .080, .38), (0, .056, .53), (0, .020, .66), (0, .000, .78), (0, -.002, .885)], [.198, .156, .118, .092, .070], [.108, .096, .082, .068, .054], [.130, .122, .108, .090, .066], k=.07, e=2.3, n=24)      # forehead and muzzle
    a([(.140 * w, -.088, .20), (.132 * w, -.082, .34)], [.118 * w, .098 * w], [.118, .098], [.140, .108], k=.09, n=8)                                                                                                        # cheek
    a([(.165 * w, -.090, .28), (.112, -.076, .47), (.062, -.055, .66)], [.135, .092, .058], [.100, .070, .048], k=.06, n=10)                                    # cheek running into the muzzle
    a([(.056, -.048, .70), (.042, -.040, .850)], [.082, .062], [.064, .050], k=.03, n=8)                                                                        # whisker pad
    a([(.046, .122, .548), (.116, .138, .548), (.182, .114, .470)], [.036, .042, .032], [.024, .030, .022], k=.052, n=12)                                          # brow
    c.add([H(.130, -.010, .545), H(.172 * w, -.020, .440), H(.192 * w, .008, .290), H(.165 * w, .058, .170)], A([.019, .029, .029, .021]) * L, on='head', k=.030 * L, up=c.hy, n=16, label=3)          # the cheek bone
    c.crease([H(.152, .108, .455), H(.166, .130, .285)], .075 * L, .010 * L, on='head', up=c.hy, n=14)                                                 # the hollow of the temple
    c.crease([H(.158, -.076, .500), H(.190 * w, -.088, .330)], .070 * L, .009 * L, on='head', up=c.hy, n=14)                                           # and under the cheek bone
    c.crease([H(0, .205, .470), H(0, .190, .300)], .045 * L, .011 * L, on='head', up=c.hy, n=8)                                                          # between the brows
    c.add([H(.040, .040, .620), H(.034, .028, .755), H(.028, .019, .862)], A([.015, .013, .011]) * L, on='head', k=.022 * L, up=c.hy, n=12, label=3)
    for i_, y_ in enumerate((-.030, -.047, -.064)):                                                                                                    # the pits of the whiskers
        for j_ in range(4 - (i_ == 2)):
            z_ = .745 + .036 * j_ + .012 * i_; x_ = float(np.interp(z_, [.70, .82, .90], [.080, .062, .045]))
            c.cut([H(x_ + .008, y_, z_)], [.0050 * L], on='head', k=.004 * L)
    mouth(c, a)
    eyes(c)
    nose(c)
    rw = np.random.default_rng(33)
    for i_, y_ in enumerate((-.030, -.047, -.064)):                                                                                     # whiskers from the pads, long and springy
        for j_ in range(5 - (i_ == 2)):
            z_ = .735 + .030 * j_ + .012 * i_; x_ = float(np.interp(z_, [.70, .82, .90], [.092, .072, .052]))
            ln = (.27 - .022 * j_) * rw.uniform(.75, 1.15); o_ = H(x_ - .012, y_, z_)
            c.horn('whisker', [o_, o_ + (H(ln * .52, -.012 + .018 * (1 - i_), -.025) - H(0, 0, 0)), o_ + (H(ln * .86, -.075 + .035 * (1 - i_) + rw.uniform(-.015, .015), -.11) - H(0, 0, 0))],
                   [(0, .0030), (.5, .0018), (1, .0004)], 'head', 14, 5, kind='whisker')
    e = q['ear']; o, t = H(*e['base']), H(*e['tip'])
    up_ = unit(A(e['tip'], float) - A(e['base'], float))
    c.add([H(e['base'][0] * .74, e['base'][1] - .08, e['base'][2] + .01), H(e['base'][0] * .98, e['base'][1] - .005, e['base'][2] - .012)],          # the root of the ear (its 'up' is forward:
          A([.125, .090]) * L, A([.064, .044]) * L, A([.076, .050]) * L, on='head', k=.080 * L, up=c.hz, n=14, label=3)                                 # the stroke itself runs upward)
    out = e.get('out', .28)
    ear_part(c, o, t, unit(V(out, 0, 0) + c.hz * np.sqrt(1 - out * out) + c.hy * .02), e['wide'] * L, e['deep'] * L, 'ear_L', e['root'], e['top'], e['point'], e.get('thick', .022), frame=e.get('frame', ()))
    rng = np.random.default_rng(21)                                                                                                                           # the cheek ruff
    for k_ in range(0 if c.q.get('locks') else 56):
        f_ = k_ / 55.0; x_ = .235 * w * (1 - .12 * f_) + rng.uniform(-.015, .015); y_ = .02 - .21 * f_ + rng.uniform(-.015, .015); z_ = .20 + .16 * f_ + rng.uniform(-.03, .03)
        d_ = H(x_ + .16, y_ - .13 - .06 * f_, z_ - .26) - H(x_, y_, z_)
        blade(c, H(x_ - .03, y_, z_), d_, L * rng.uniform(.14, .30) * (1 - .25 * abs(f_ - .55)), .030 * L, 'head', up=c.hy, bend=(0, -.06, 0))


def body(name):
    q = dict(Q[name], more=more); r = quad(q); c = Clay(r); c.q = q; X = A(q['trunk'], float); mid = (X[:, 1] + X[:, 2]) / 2; top, low = r.top, r.low
    c.axis = lambda p: V(0, np.interp(p[2], X[:, 0], mid), p[2]); near = lambda z: S7[int(np.argmin([abs(r.at(k)[2] - z) for k in S7]))]
    b = q['bone']
    c.add(np.c_[0 * mid, mid, X[:, 0]], X[:, 3], X[:, 1] - mid, mid - X[:, 2], on=S7, k=0, e=2.05, n=36, label=1)                                                 # trunk
    N = rope(c, r.neck, S7[-1], [(0, q['neck_r'][0][1] * 1.0, q['neck_r'][0][2], q['neck_r'][0][3])] + [(.3 + .7 * t, *v) for t, *v in q['neck_r']], .16)
    T = rope(c, r.tail, 'pelvis', [(0, .11, .11, .11)] + [(.05 + .95 * t, *v) for t, *v in q['tail_r']], .10, 90, into=(0, -.05, -.02))
    s, e, w, p, u = [V(*x) for x in q['fore']]; h, kn, an, g, y = [V(*x) for x in q['hind']]
    # front: blade, upper arm, a straight slim forearm, pastern, paw
    low_ = .035 if q.get('head2') else 0          # under a real coat the blade and the hip stay below the back's line
    c.add([V(.085, top(s[2]) - .07 - low_, s[2] - .14), V(.14 * b, (top(s[2]) + s[1]) / 2, s[2] - .04), s + V(.01, 0, .03)], A([.080, .105, .115] if q.get('head2') else [.085, .125, .135]) * b, A([.12, .16, .14]) * b, A([.12, .17, .145]) * b, on=['shoulder_L', 'upper_arm_L'], k=.11, up=(0, 0, 1), n=12, label=4)
    limb(c, [s + V(-.02, .03, .0), (s + e) / 2 + V(.004, 0, .03), e + V(0, 0, .02)], A([.108, .102, .078]) * b, A([.135, .116, .076]) * b, A([.135, .120, .082]) * b, ['upper_arm_L'], .08, 12)
    limb(c, [e + V(0, .02, .01), (e * 2 + w) / 3 + V(.004, 0, .012), (e + w * 2) / 3 + V(0, 0, .002), w, p + V(0, .045, .0)], A([.094, .080, .052, .064, .047] if q.get('head2') else [.092, .080, .066, .064, .065]) * b, A([.090, .073, .056, .060, .050] if q.get('head2') else [.090, .073, .061, .062, .067]) * b, A([.100, .084, .060, .062, .048] if q.get('head2') else [.100, .084, .066, .066, .063]) * b, ['forearm_L', 'forefoot_L'], .045, 24)
    if q.get('head2'): paw2(c, p, u, q['paw'], ['forefoot_L', 'f_toe_L'])
    else: paw(c, p, u, q['paw'], ['forefoot_L', 'f_toe_L'], web=q.get('web'))
    # behind: the full thigh, the shank, the high heel, a long slim foot
    c.add([V(.10, top(h[2]) - (.20 if low_ else .09), h[2] - .05), h + V(0 if low_ else .02, -.03, -.01), (h + kn) / 2 + V(.004 if low_ else .012, 0, -.02), kn + V(-.004, -.01, -.02)], A([.100, .118, .104, .078] if q.get('head2') else [.11, .165, .135, .082]) * b, A([.15, .245, .190, .095]) * b, A([.16, .23, .175, .086]) * b, on=['pelvis_hip_L', 'thigh_L'], k=.10, up=(0, 0, 1), n=18, label=4)
    if q.get('head2'): limb(c, [V(.110, 1.42, -.80), V(.138, 1.24, -.80), V(.160, 1.08, -.735), V(.174, .94, -.705), V(.178, .81, -.760), V(.177, .69, -.870)], A([.075, .084, .086, .074, .048, .026]) * b, A([.10, .15, .18, .15, .080, .032]) * b, A([.12, .118, .102, .072, .048, .024]) * b, ['pelvis_hip_L', 'thigh_L', 'lower_leg_L'], .085, 30)
    else: limb(c, [V(.105, h[1] + .06, h[2] - .22), V(.17, kn[1] + .24, (h[2] + an[2]) / 2 - .05), V(.205, kn[1] + .02, kn[2] - .22)], A([.078, .086, .052]) * b, A([.095, .115, .062]) * b, A([.070, .082, .050]) * b, ['pelvis_hip_L', 'thigh_L', 'lower_leg_L'], .07, 14)
    limb(c, [kn + V(0, .02, -.01), (kn * 2 + an) / 3 + V(0, .004, -.012), (kn + an * 2) / 3, an, (an + g) / 2, g + V(0, .045, 0)], A([.096, .089, .060, .062, .049, .047] if q.get('head2') else [.096, .089, .068, .065, .059, .064]) * b, A([.096, .083, .061, .058, .052, .050] if q.get('head2') else [.096, .083, .061, .061, .058, .066]) * b, A([.106, .106, .080, .070, .053, .047] if q.get('head2') else [.106, .106, .080, .072, .058, .062]) * b, ['lower_leg_L', 'hind_foot_L'], .045, 24)
    if q.get('head2'):          # the fold of the flank: the belly's line runs into the front of the thigh, and the knee is no corner under the coat
        limb(c, [V(.055, low(-.10) + .10, -.10), V(.092, low(-.24) + .075, -.235), V(.148, kn[1] + .13, kn[2] + .070), kn + V(-.020, .005, .030)], A([.040, .042, .050, .058]) * b, A([.085, .080, .075, .070]) * b, A([.060, .055, .050, .050]) * b, ['pelvis_hip_L', 'thigh_L'], .095, 20)
        limb(c, [V(.140, 1.20, -.56), V(.166, 1.02, -.575), V(.172, .90, -.61)], A([.080, .080, .056]) * b, A([.12, .12, .08]) * b, A([.13, .12, .08]) * b, ['pelvis_hip_L', 'thigh_L'], .085, 14)          # the thigh is one muscle from the side, no groove before the trousers
    if q.get('head2'): paw2(c, g, y, q['paw'] * .94, ['hind_foot_L', 'r_toe_L'])
    else: paw(c, g, y, q['paw'] * .93, ['hind_foot_L', 'r_toe_L'], web=q.get('web'))
    if q.get('anatomy'): anatomy(c, q, s, e, w, p, h, kn, an, g, top, low, near)
    if name != 'c' and not q.get('head2'): c.crease([V(.21, top(.35) - .1, .48), V(.24, (top(.35) + low(.35)) / 2, .46), V(.215, low(.35) + .10, .50)], .07, .012, on='spine_005', n=9)
    if q.get('head2'):
        import head as second; second.head(c, q)
    else: head(c, q)
    H, L = c.H, c.L
    if q.get('locks'): return c                                                                     # its hair is laid on the finished skin (locks.py)
    # ---- fur that shows in the outline: a bib from the throat over the breast, feathered elbows, the trousers of the haunch
    rng = np.random.default_rng(5); tuf = q['tuftiness']
    nk = lambda f: np.array([np.interp(f * 4 + 1, np.arange(len(N)), N[:, i]) for i in range(3)])
    nr = lambda f, col: float(np.interp(f, [0, .45, 1], [q['neck_r'][0][col], q['neck_r'][1][col], q['neck_r'][2][col]]))
    for k_ in range(110):
        f = rng.uniform(.0, .92); m = r.neck[min(3, int(f * 4))]; o = nk(f); ang = np.radians(rng.uniform(-90, -18))
        x_ = np.cos(ang) * nr(f, 1) * .93; y_ = np.sin(ang) * nr(f, 3) * .93
        blade(c, o + V(max(x_, .01), y_, 0), V(np.cos(ang) * .18, -.86, -.48), rng.uniform(.14, .30) * tuf, .034, m, bend=(0, 0, -.14))
    for k_ in range(46):                                                                                            # down the breast between the forelegs
        z_ = rng.uniform(X[-4, 0] - .05, X[-2, 0]); half = float(np.interp(z_, X[:, 0], X[:, 3])); t_, l_ = top(z_), low(z_); ang = np.radians(rng.uniform(-88, -25))
        x_ = half * np.cos(ang) * .94; y_ = (t_ + l_) / 2 + (t_ - l_) / 2 * np.sin(ang) * .94
        blade(c, V(max(x_, .01), y_, z_), V(np.cos(ang) * .16, -.80, -.55), rng.uniform(.13, .24) * tuf, .034, near(z_), bend=(0, 0, -.14))
    for k_ in range(16):
        t_ = rng.uniform(0, 1); o = s + (e - s) * (.55 + .45 * t_)
        blade(c, o + V(rng.uniform(.0, .05), 0, -.075 * b), V(.06, -.55, -.83), rng.uniform(.12, .22) * tuf, .030, 'upper_arm_L')
    for k_ in range(46):
        t_ = rng.uniform(0, 1); o = h * (1 - t_) + kn * t_ if k_ % 2 else h + V(.0, -.05, -.20) * 1 + (kn - h) * t_ * .9
        blade(c, o + V(rng.uniform(.0, .10) * b, rng.uniform(-.04, .10), -rng.uniform(.10, .19) * b), V(.10, -.62, -.78), rng.uniform(.16, .30) * tuf, .036, 'thigh_L')
    tp = lambda f: np.array([np.interp(f * (len(T) - 1), np.arange(len(T)), T[:, i]) for i in range(3)])
    rr = lambda f: float(np.interp(f, [t for t, *_ in q['tail_r']], [v[0] for _, *v in q['tail_r']]))
    if not q.get('fringe'):
        rng = np.random.default_rng(9)
        for k_, f in enumerate(np.linspace(.12, .90, 150)):
            d = unit(tp(min(f + .06, 1)) - tp(max(f - .04, 0))); o = tp(f); sd_ = unit(np.cross(d, V(1, 0, 0))); ang = 2.39996 * k_
            n_ = V(1, 0, 0) * np.cos(ang) + sd_ * np.sin(ang)
            blade(c, o + n_ * rr(f) * .80, d * .92 + n_ * .26 + V(0, -.06, 0), rng.uniform(.22, .40), .052, r.tail[min(int(f * len(r.tail)), len(r.tail) - 1)], side=False, up=sd_, bend=(0, -.08, 0), flat=.34)
        tuft(c, tp(.96), unit(tp(1.0) - tp(.90)), .28, .05, r.tail[-1], .04, (0, -.03, 0), .7)
    else:                                                                                       # C: a fringe of long flat locks that hangs from the arch like a palm's leaflets; short over the rider's head
        rng = np.random.default_rng(7)
        for k_, f in enumerate(np.linspace(.14, .99, 150)):
            d = unit(tp(min(f + .03, 1.0)) - tp(max(f - .03, 0))); o = tp(f); j = r.tail[min(int(f * len(r.tail)), len(r.tail) - 1)]
            over = np.exp(-((o[2] - .10) / .55) ** 2)
            ln = (.90 - .52 * over) * rng.uniform(.62, 1.18) * (1 - .30 * max(f - .9, 0) / .1)
            side = (rng.uniform(.30, 1.05)) * (1 if k_ % 2 else -1)
            p0 = o + V(rr(f) * .86 * side, rng.uniform(-.10, .05), rng.uniform(-.05, .05))
            dr = unit(V(.34 * side + rng.uniform(-.06, .06), -1.0, -.30 + rng.uniform(-.12, .12)) + d * .14)
            p1 = p0 + dr * ln * .5 + V(side * .03, 0, 0); p2 = p0 + dr * ln + V(side * .08, .04 * ln, -.09 * ln)
            c.horn('leaflet', [p0 - dr * .08, p1, p2], [(0, .050), (.45, .046), (1, .003)], j, 9, 8, kind='earbowl', side=False, flat=.20, up=(0, 0, 1))
        for k_, f in enumerate(np.linspace(.20, .93, 80)):
            d = unit(tp(min(f + .03, 1.0)) - tp(max(f - .03, 0))); o = tp(f); j = r.tail[min(int(f * len(r.tail)), len(r.tail) - 1)]
            sd_ = unit(np.cross(d, V(1, 0, 0))); side = rng.uniform(-.9, .9)
            n_ = unit(V(side, 0, 0) + sd_ * np.sqrt(1 - side * side)); ru = float(np.interp(f, [t for t, *_ in q['tail_r']], [v[1] for _, *v in q['tail_r']]))
            blade(c, o + V(rr(f) * .80 * side, 0, 0) + sd_ * ru * .80 * np.sqrt(1 - side * side), d * .90 + n_ * .34, rng.uniform(.20, .38), .045, j, side=False, up=(0, 0, 1), bend=(0, -.05, 0), flat=.25)
        for k_ in range(34):
            dt = unit(tp(1.0) - tp(.92)); spread = V(rng.uniform(-.34, .34), rng.uniform(-.55, .10), rng.uniform(-.10, .10))
            blade(c, tp(rng.uniform(.93, .995)), dt + spread, rng.uniform(.22, .44), .034, r.tail[-1], side=False, bend=(0, -.16, 0), flat=.22)
    # ---- shaggy fur that breaks the line of the back, the chest and the haunch
    rng = np.random.default_rng(11)
    for z_ in np.arange(X[0, 0] + .14, X[-1, 0] - .12, .085):
        if abs(z_ - q['seat']) < .42: continue
        half = float(np.interp(z_, X[:, 0], X[:, 3])); t_, l_ = top(z_), low(z_)
        for ang in (86, 52, 18, -20):
            a_ = np.radians(ang + rng.uniform(-10, 10)); x_ = half * np.cos(a_) * .90; y_ = (t_ + l_) / 2 + (t_ - l_) / 2 * np.sin(a_) * .92
            tuft(c, V(max(x_, .02), y_, z_ + rng.uniform(-.03, .03)), V(np.cos(a_) * .16, np.sin(a_) * .16 - .16, -1), .17 * q['tuftiness'] * rng.uniform(.8, 1.2), .040, near(z_), .035, (0, -.04, 0), .45)
    if q.get('crest'):                                                                                             # B: a mane of long flat blades from the crown to the withers, standing like reeds
        rng = np.random.default_rng(4)
        spine = [(H(0, .15, .34), 'head'), (H(0, .17, .14), 'head')]
        for f in (.96, .80, .64, .48, .32, .16, .02):
            m = r.neck[min(3, int(f * 4))]; o = np.array([np.interp(f * 4 + 1, np.arange(len(N)), N[:, i]) for i in range(3)])
            up = float(np.interp(f, [0, .45, 1], [q['neck_r'][0][1], q['neck_r'][1][1], q['neck_r'][2][1]])); spine.append((o + V(0, up * .75, 0), m))
        spine += [(V(0, top(z_) - .05, z_), near(z_)) for z_ in (.80, .66, .52)]
        P_ = np.array([p for p, _ in spine]); n_ = len(P_)
        for k_ in range(96):
            f = k_ / 95.0; i = min(int(f * (n_ - 1)), n_ - 2); u_ = f * (n_ - 1) - i; o = P_[i] * (1 - u_) + P_[i + 1] * u_; j = spine[i][1]
            ln = float(np.interp(f, [0, .12, .45, .75, 1.0], [.20, .42, .62, .46, .22])) * rng.uniform(.75, 1.15); side = rng.uniform(-1, 1) * .075
            p0 = o + V(side, -.05, 0); d = unit(V(side * 1.2 + rng.uniform(-.05, .05), .80, -.62 + rng.uniform(-.14, .14)))
            c.horn('reed', [p0, p0 + d * ln * .55, p0 + d * ln * .88 + V(0, -.03 * ln / .5, -.10 * ln)], [(0, .032), (.45, .026), (1, .002)], j, 10, 8, kind='earbowl', side=False, flat=.28, up=(0, 0, 1))
    return c


def gape(c):
    """The mouth open, for looking into it."""
    return c.rig.pose({'jaw': nose_up(-27)})


# ---------------------------------------------------------------------------------------------- one running moment
def run(c, name):
    """The top of a springing bound: the back stretched, forepaws reaching, hind legs thrown out behind, ears back a little, the tail level behind as a counterweight."""
    r = c.rig
    t = {'pelvis': nose_up(7), 'spine_002': nose_up(5), 'spine_003': nose_up(4), 'spine_004': nose_up(-5), 'spine_005': nose_up(-6), 'neck_001': nose_up(-4), 'neck_002': nose_up(-5), 'head': nose_up(3)}
    if name == 'c': want = lambda i, n: 52 - 66 * min(i / (n - 1) * 1.25, 1.0) - 10 * max(i / (n - 1) - .72, 0) * 3                      # its roof stays up, swung back
    else: want = lambda i, n: -6 + 20 * np.sin(i / (n - 1) * 2.5) - 8 * (i > n - 4)
    was = 7.0
    for i, n in enumerate(r.tail):
        d = r.dir(n); now = np.degrees(np.arctan2(d[1], -d[2])); w = want(i, len(r.tail)); x = -(w - now) - was; t[n] = nose_up(x); was += x
    a = legs(r, None, dict(upper_arm=((.10, -.55, .83), (.06, -.40, .92)), forearm=((.02, -.16, 1), (0, .02, 1)), forefoot=((0, -.55, .83), (0, -.40, .92)), f_toe=((0, -.45, .9), (0, -.3, .95)),
                           thigh=((.10, -.55, -.83), (.12, -.70, -.71)), lower_leg=((.02, -.20, -1), (.02, -.34, -1)), hind_foot=((0, -.35, -.94), (0, -.50, -.87)), r_toe=((0, -.75, -.66), (0, -.88, -.47))))
    for s in 'LR':
        a['ear_' + s] = unit(r.dir('ear_' + s) + V(0, -.05, -.55 if name == 'a' else -.35))
    return r.pose(t, a, move=(0, .72, 0))
