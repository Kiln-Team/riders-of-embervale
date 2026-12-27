# SPDX-License-Identifier: MIT
"""The turtle's head, bone by bone: a deep skull, broad behind and narrow in front; eyes far forward under a ledge; two halves of horn that close on each other; horns that grow out of a row of thick plates over the
temple. Mouth shut at rest. Places in the head's own measure: x to the left, y up, z from the joint behind the skull (0) to the beak (1), one unit = the head's length."""
import numpy as np

A = np.asarray
Y = lambda *v: A(v, float)  # noqa: E731
unit = lambda v: A(v, float) / (np.linalg.norm(v) + 1e-12)  # noqa: E731

EYE, BALL = (.183, .108, .646), .057                                # the eye's middle and how big
YAW, PITCH = 26., 14.                                                # it looks so far forward from straight out, and so far up
# where the two halves of the beak meet, from the corner to the point: side, height, place along the head
LIP = A([(.314, -.206, .330), (.300, -.168, .405), (.268, -.142, .51), (.224, -.124, .62), (.176, -.110, .72), (.138, -.101, .80), (.100, -.096, .875), (.056, -.098, .935), (0, -.104, .962)])
SKIN, UPPER, LOWER, JAW, LID, HORN = 8, 9, 10, 11, 7, 6                      # labels: whose surface a corner is
SCUTE = [(.245, .182, .50, .052), (.282, .196, .395, .062), (.312, .190, .275, .074), (.326, .168, .140, .086)]       # the plates over the temple, front to back: place, half width

HORN_UP, HORN_LOW = ((0, .12, .4, .7, .88, 1), (.004, .026, .054, .076, .088, .098)), ((0, .12, .4, .75, 1), (.006, .030, .060, .074, .085))          # how far the horn reaches from the mouth's line: place along it, metres
HORNS = (((.298, .150, .030), (.74, .24, -.63), .205, .080), ((.336, .010, .010), (.86, .00, -.52), .105, .058), ((.160, .205, -.050), (.34, .56, -.76), .095, .056), ((.330, -.120, .020), (.86, -.22, -.46), .050, .042))          # root, where it points, how long, how thick


def frame(r):
    i = r.i("head")
    o = r.head[i]
    L = np.linalg.norm(r.tip[i] - o)
    z = (r.tip[i] - o) / L
    y = np.cross(z, (1., 0, 0))
    R = np.stack([(1., 0, 0), y, z], 1)
    return o, L, R


def eye(r):
    """Middle, radius, and the eye's own axes: out, up, along (towards the beak)."""
    o, L, R = frame(r)
    a, b = np.radians(YAW), np.radians(PITCH)
    out = unit((np.cos(a) * np.cos(b), np.sin(b), np.sin(a) * np.cos(b)))
    al = unit(np.cross(out, (0, 1., 0)))
    al = al if al[2] > 0 else -al
    up = np.cross(al, out)
    up = up if up[1] > 0 else -up
    return o + R @ (A(EYE) * L), BALL * L, R @ out, R @ up, R @ al


def head(c, horns=True):
    o_, L, R = frame(c.rig)
    H = lambda p: o_ + (np.atleast_2d(A(p, float)) * L) @ R.T  # noqa: E731

    def put(P, rad, k=.04, n=0, e=2, up=(0, 1, 0), label=SKIN, op="U", amp=0, on="head"):
        P = np.atleast_2d(A(P, float))
        rad = [rad] * len(P) if isinstance(rad, (int, float, tuple)) else rad          # one number or one (side, up[, down]) for all, or a list, one a place
        V = A([(v,) * 3 if np.ndim(v) == 0 else (v[0], v[1], v[-1]) for v in rad], float) * L
        c.add(H(P), V[:, 0], V[:, 1], V[:, 2], on=on, k=k * L, e=e, up=R @ unit(up), label=label, op=op, amp=amp * L, n=n if len(P) > 1 else 0)

    swell = lambda P, rad, amp, n=24, **kw: put(P, rad, op="B", amp=amp, e=1, k=0, n=n, **kw)  # noqa: E731
    fold = lambda P, rad, deep, n=24, **kw: put(P, rad, op="C", amp=-deep, e=1, k=0, n=n, **kw)  # noqa: E731
    cut = lambda P, rad, k=.02, **kw: put(P, rad, k=k, op="S", **kw)  # noqa: E731
    low = dict(on="jaw", label=JAW)
    # ---- the skull: high and broad behind, sloping to the snout
    c.open(.10 * L)
    put([(0, .03, -.16), (0, .035, 0), (0, .030, .18), (0, .022, .34), (0, .025, .50), (0, .035, .64), (0, .045, .78), (0, .055, .90), (0, .065, .965)],
        [(.27, .19, .22), (.325, .210, .27), (.340, .212, .27), (.312, .196, .235), (.240, .166, .20), (.172, .138, .150), (.122, .112, .110), (.082, .088, .085), (.058, .062, .060)], 0, 70, 2.35)
    put([(.24, .05, -.02), (.262, .03, .14), (.245, .02, .28)], [(.10, .13), (.11, .15), (.09, .13)], .10, 16)                          # the muscle that bites, under the temple
    put([(.268, -.115, .06), (.275, -.125, .20), (.262, -.130, .32)], [(.085, .11), (.082, .11), (.060, .08)], .08, 16)               # the cheek over the joint of the jaw
    # the ledge from the temple over the eye to the snout: bone under the skin
    put([(.300, .150, .02), (.292, .172, .18), (.272, .180, .33), (.242, .178, .46), (.222, .176, .56), (.212, .180, .640), (.186, .170, .720), (.140, .148, .80), (.092, .130, .88)],
        [.050, .050, .046, .042, (.040, .034), (.042, .030), (.038, .030), .034, .030], .055, 60)
    put([(.136, .058, .80), (.180, .022, .70), (.220, -.004, .60), (.258, -.016, .50), (.292, -.02, .38)], [.032, .038, .042, .044, .050], .05, 40)                                       # cheekbone: under the eye and back
    put([(.150, .146, .745), (.118, .102, .825), (.082, .042, .900), (.054, -.022, .945)], [(.040, .034), (.044, .038), (.042, .040), (.034, .034)], .055, 24, up=(.6, .6, .5))                    # the plane from the brow down to the hook
    put([(.140, -.040, .76), (.186, -.068, .63), (.224, -.092, .52), (.262, -.108, .42), (.285, -.125, .30)], [.034, .044, .050, .058, .066], .08, 24)                                                               # flesh between it and the beak, drawn in
    put([(.150, -.018, .735), (.118, -.012, .800), (.086, -.012, .862)], [.036, .038, .034], .05, 12)
    swell([(0, .20, .74), (0, .235, .58)], [.075, .09], -.018)                                                                         # hollow between the eyes
    swell([(.130, .240, .10), (.120, .235, .34)], .10, -.014)
    put([(0, .232, -.12), (0, .238, .10), (0, .222, .32), (0, .200, .50)], [(.040, .022), (.044, .024), (.036, .020), (.02, .012)], .06, 30)                                              # low keel along the crown
    put([(0, .205, .02), (0, .215, .16), (0, .195, .30)], [(.19, .055), (.18, .060), (.14, .045)], .10, 16)                                                                               # the crown swells over the biting muscles
    # snout: a short fleshy tube, two nostrils side by side
    put([(0, .172, .60), (0, .150, .74), (0, .122, .86), (0, .088, .945), (0, .030, .972), (0, -.040, .982)], [(.095, .040), (.080, .042), (.062, .046), (.050, .044), (.043, .040), (.036, .034)], .05, 40, 1.9)   # the bridge: a wedge, broad between the brows, narrow over the hook
    put([(0, .092, .92), (0, .090, .975)], [(.052, .042), (.044, .035)], .045, 8)
    put([(.026, .092, .985)], .026, .02)
    # ---- the socket: a deep hollow with the ball in it
    E, er, eo, eu, ea = eye(c.rig)
    e_, oo, uu, aa = A(EYE), R.T @ eo, R.T @ eu, R.T @ ea
    b = BALL
    at = lambda a, h, f=0.: e_ + aa * a * b + uu * h * b + oo * f * b  # noqa: E731
    cut([e_ + oo * b * 1.55, e_ + oo * b * .55], [b * 1.55, b * 1.22], .035, n=8, up=uu, label=-1)
    put([e_ - oo * b * .16], b * .94, .02)                                                                                                # the socket's floor stays well behind the ball
    put([at(-1.05, -.75, .15), at(-.2, -1.15, .15)], [b * .50, b * .42], .02, 8)
    put([at(-1.20, .1, .10)], b * .45, .02)
    put([at(1.12, -.92, .34), at(.55, -1.30, .38), at(-.25, -1.42, .36)], [b * .38, b * .38, b * .34], .02, 12)                               # no gap under the lower lid
    put([at(1.75, -.10, .22), at(2.6, -.25, -.15)], [b * .62, b * .70], .03, 8)                                                             # flesh in the front corner
    for w_, k_, x0, x1 in ((82, 1.56, -1.0, 1.25), (106, 1.54, -1.25, 1.45), (130, 1.58, -1.25, 1.45), (155, 1.62, -1.1, 1.3)):                # the bone over and behind the ball, towards the middle of the face: the hollow must not open there
        put([at(k_ * np.sin(v), k_ * np.cos(v) * np.sin(np.radians(w_)), k_ * np.cos(v) * np.cos(np.radians(w_))) for v in np.linspace(np.arcsin(x0 / k_), np.arcsin(x1 / k_), 9)], b * .31, .022, 24)
    ring = lambda q, f, a0=0., a1=360., n=25: [at(q * np.cos(np.radians(w)) * 1.06, q * np.sin(np.radians(w)) * .94, f) for w in np.linspace(a0, a1, n)]  # noqa: E731
    put(ring(1.34, .52), [(b * v, b * v) for v in .185 + .06 * np.sin(np.radians(np.linspace(0, 360, 25)))], .018, 40, up=oo, label=LID)                                                              # the fold of skin that carries the lids
    put(ring(1.16, .92, 6, 172, 14), [(b * x, b * x) for x in (.12, .24, .34, .41, .46, .49, .50, .49, .47, .43, .38, .31, .22, .12)], .030, 40, up=oo)                                  # the ledge above hangs over it
    for q, f, w, d in ((1.76, .50, .14, .060), (2.16, .36, .15, .060), (2.60, .20, .15, .05)):                                            # folds round the eye, deeper below
        fold(ring(q, f, 178, 372, 16), b * w, b * d, 40, up=oo)
    for q, f, m, s in ((1.92, .52, 13, .17), (2.36, .36, 15, .15)):                                                                      # warts in rays
        for w in np.linspace(165, 385, m):
            swell([at(q * np.cos(np.radians(w)) * 1.06, q * np.sin(np.radians(w)) * .94, f)], b * s * 1.25, b * s * .55)
    c.close()
    # ---- the upper beak: a plate of horn standing along the edge, thick, with a rim where the skin begins
    c.open(.020 * L)
    n = len(LIP)
    s = np.linspace(0, 1, n)
    hi = np.interp(s, (0, .15, .45, .75, 1), (.030, .056, .078, .090, .100))
    put(LIP + (-.004, .040, 0), [(.022, h * .62, .030) for h in hi], .028, 90, 2.3, label=UPPER)                                             # its broad side
    v_ = np.linspace(0, 1, 90)
    g_ = np.random.default_rng(21)
    worn = np.convolve(g_.normal(0, 1, 98), np.ones(9) / 9, "valid") * .0042                                                                   # the edge is worn, here and there a chip is gone
    for at_, w_, d_ in ((.33, .010, .0065), (.52, .014, .0080), (.71, .008, .0055), (.80, .012, .0060)):
        worn = worn + d_ * np.exp(-((v_ - at_) / w_) ** 2)
    down = np.interp(v_, (0, .10, .25, .9, 1), (.004, .014, .021, .022, .018)) - np.clip(worn, -.002, .010)
    edge_ = np.stack([np.interp(v_, s, LIP[:, j]) for j in range(3)], 1) + np.c_[np.interp(v_, (0, .2, .8, 1), (.002, .010, .010, .002)), 0 * v_, 0 * v_]
    put(edge_, [(.0145, .062, q_) for q_ in down], .010, 90, 1.35, label=UPPER)                                                                # and its edge: thin, sharp, standing over the lower jaw
    put([(0, .030, .950), (0, -.045, .984), (0, -.105, .990), (0, -.142, .978), (0, -.160, .966)], [(.074, .046), (.062, .040), (.044, .032), (.024, .022), (.008, .010)], .026, 28, 2.2, label=UPPER, up=(0, 0, 1))          # the hook, short
    put([(.030, .020, .945), (.075, .000, .905)], [.045, .042], .04, 8, label=UPPER)
    c.close()
    t_ = np.r_[0, np.cumsum(np.linalg.norm(np.diff(LIP, axis=0), axis=1))]
    t_ /= t_[-1]
    k_ = np.linspace(.03, .97, 30)
    on_lip = np.stack([np.interp(k_, t_, LIP[:, j]) for j in range(3)], 1)
    fold(on_lip + np.c_[np.full(30, .028), np.interp(k_, *HORN_UP) / L + .004, np.full(30, .006)], .0075, .0036, 90)                         # the seam between horn and skin, and the skin swelling over it
    swell(on_lip + np.c_[np.full(30, .026), np.interp(k_, *HORN_UP) / L + .020, np.full(30, .004)], .016, .0016, 90)
    # ---- lower jaw, its horn a little further in: the upper edge closes over it like shears
    c.open(.012 * L)
    back = lambda z: z - .060 * np.clip((z - .58) / .38, 0, 1) ** 1.5  # noqa: E731  the lower half ends behind the hook
    put([(.290, -.262, .06), (.284, -.268, .22), (.256, -.258, .36), (.214, -.232, .49), (.168, -.204, .61), (.124, -.188, .71), (.082, -.178, .790), (.038, -.172, .842), (0, -.172, .855)],
        [(.066, .080, .105), (.061, .072, .100), (.052, .064, .092), (.046, .060, .084), (.041, .056, .074), (.036, .054, .064), (.033, .050, .054), (.030, .046, .046), (.028, .044, .042)], 0, 60, 2.3, **low)
    put([(0, -.285, -.06), (0, -.300, .15), (0, -.285, .38), (0, -.250, .58), (0, -.215, .76)], [(.27, .07, .085), (.255, .07, .085), (.20, .06, .075), (.13, .06, .06), (.06, .05, .04)], .07, 30, **low)
    q = LIP * (.94, 1, .985) + (-.026, -.036, -.012)
    q[:, 2] = back(q[:, 2])
    q[-3:, 1] += (.004, .010, .020)
    put(q[1:], [(.017, .046, .060)] * (n - 1), .03, 80, 2.8, on="jaw", label=LOWER)
    put([(0, -.108, .870), (0, -.165, .880), (0, -.222, .850)], [(.044, .020), (.042, .024), (.028, .018)], .035, 14, on="jaw", label=LOWER, up=(0, 0, 1))
    put(np.vstack([q[3:-1] + (.012, .014, .004), [(.030, -.118, .893), (0, -.117, .903)]]), [(.0085, .016, .034)] * (n - 2), .007, 60, 1.35, on="jaw", label=LOWER)          # its own hard edge, standing up behind the upper one
    put([(0, -.120, .902), (0, -.172, .902), (0, -.218, .872)], [(.020, .015), (.017, .013), (.010, .010)], .012, 14, 1.35, on="jaw", label=LOWER, up=(0, 0, 1))              # a keel down its front
    c.close()
    for h_, a0, a1, d_ in ((.034, .10, .62, .0012), (.050, .30, .93, .0014), (.066, .55, .97, .0013), (.080, .74, .98, .0012)):                       # steps of its growth, along the edge
        v_ = np.linspace(a0, a1, 12)
        fold(np.stack([np.interp(v_, s, LIP[:, j]) for j in range(3)], 1) + np.c_[np.full(12, .030), h_ + .005 * np.sin(v_ * 23 + h_ * 90), np.full(12, .012)], .0055, d_, 60)
    put([(0, -.170, -.22), (0, -.205, -.08), (0, -.220, .06)], [(.25, .13), (.25, .11), (.22, .09)], .09, 14)                                                    # the throat hangs together with the neck
    fold(on_lip * (.96, 1, 1) + np.c_[np.full(30, .020), -np.interp(k_, *HORN_LOW) / L - .004, -.060 * np.clip((on_lip[:, 2] - .58) / .38, 0, 1) ** 1.5], .0085, .0026, 90, on="jaw")
    # the mouth's line: a narrow, deep slit from the hook to the corner, and the corner itself
    cut((edge_ - np.c_[np.full(90, .008), down + .0048, 0 * down])[9:-12], [(.019, .0056, .0056)] * 69, .003, n=90, e=2, label=-1)                 # right under the edge: its shadow
    # the corner: the blade runs in under a pleat of skin, folds from there down and back
    put([(.306, -.128, .432), (.322, -.160, .382), (.326, -.204, .340), (.318, -.246, .318)], [(.010, .018), (.014, .021), (.015, .022), (.011, .018)], .016, 20, up=(1, 0, .3))
    put([(.318, -.120, .372), (.336, -.165, .325), (.336, -.220, .285), (.322, -.268, .262)], [.018, .024, .026, .018], .022, 20)
    for q_, w_, d_ in (([(.330, -.118, .404), (.346, -.160, .356), (.348, -.206, .315), (.334, -.256, .290)], .0105, .0062), ([(.342, -.120, .345), (.358, -.170, .300), (.356, -.225, .258), (.334, -.280, .235)], .012, .0066),
                       ([(.300, -.262, .372), (.322, -.258, .318), (.336, -.276, .262)], .010, .0060), ([(.292, -.196, .395), (.318, -.186, .352), (.338, -.196, .300), (.346, -.216, .250)], .0075, .0052), ([(.300, -.226, .372), (.322, -.224, .325), (.340, -.242, .270)], .0070, .0050), ([(.312, -.142, .405), (.334, -.146, .352), (.348, -.150, .300)], .0070, .0045), ([(.286, -.288, .400), (.312, -.290, .322), (.326, -.306, .250)], .009, .0055)):
        fold(q_, w_, d_, 40)
    put([(.300, -.200, .02), (.305, -.205, .14), (.296, -.215, .25)], [(.055, .10), (.055, .095), (.045, .07)], .07, 14)                                                        # skin from the cheek over the jaw's joint
    # wrinkles of the cheek, round the joint of the jaw
    for x0, y0, d in ((.0, .0, .012), (.05, .015, .010), (.10, .02, .009), (.155, .01, .008)):
        fold([(.345, -.10 + y0, .30 - x0), (.366, -.165 + y0, .235 - x0), (.360, -.235 + y0, .20 - x0), (.325, -.31, .18 - x0)], .024, d)
    # nostrils last: round holes, a rim of flesh
    for z0, r_ in ((1.02, .0150), (.985, .0135), (.950, .0120), (.915, .0100)):
        cut([(.0245, .096, z0)], r_, .010, label=-1)
    swell([(.0245, .096, 1.0)], .034, .003)
    # barbels: two little tags of skin under the chin, as snapping turtles have
    for x, y, z, l in ((.052, -.238, .775, .030),):
        put([(x, y, z), (x + .006, y - l * .6, z + .006), (x + .010, y - l, z + .020)], [.022, .013, .005], .02, 10, on="jaw", label=JAW)
    # ---- thick plates over the temple and what grows out of the last ones
    for x, y, z, w in SCUTE:
        swell([(x, y, z)], w * 1.25, w * .20)
    if horns:
        g = np.random.default_rng(8)
        for i, (p, d, ln, rad) in enumerate(HORNS):
            p, d = A(p), unit(d)
            a = unit(np.cross(d, (0, 1., .2)))
            b_ = np.cross(d, a)
            put([p - d * .05, p + d * .012], [rad * 1.62, rad * 1.22], .05, 6)                                                            # the thick plate it grows out of
            way = lambda t: p + d * ln * t + Y(.030, -.016, .014) * (ln / .2) * t * t  # noqa: E731, B023  bends out a little
            t = np.linspace(0, 1, 9)
            put([p - d * .06] + [way(v) for v in t], [rad * 1.0] + [rad * (1.02 - .72 * v - .13 * v ** 4) for v in t], .012, 40, label=HORN)
            put([way(.97), way(1.10)], [rad * .19, rad * .05], .004, 6, label=HORN)
            for k, v in enumerate(np.linspace(.10, .92, max(6, round(ln / .0135)))):                                                        # rings of growth, close together at the root, uneven
                rr = rad * (1.02 - .72 * v - .13 * v ** 4)
                put([way(v) + (a * np.cos(q_) + b_ * np.sin(q_)) * rr * .93 for q_ in np.linspace(0, 2 * np.pi, 17)], [rad * (.070 - .025 * v) * (1 + .3 * np.sin(2 * q_ + 2 * k + i)) for q_ in np.linspace(0, 2 * np.pi, 17)], .0035, 34, up=d, label=HORN)
            for h, w, t_ in ((.016, 1.20, .19), (-.014, 1.46, .16)):                                                                       # rough rings at the root, not even
                put([p + d * h + (a * np.cos(q_) + b_ * np.sin(q_)) * rad * w * (1 + .05 * np.sin(3 * q_ + i)) for q_ in np.linspace(0, 2 * np.pi, 19)], [rad * t_ * (1 + .25 * np.sin(2 * q_ + 3 * i) + .15 * g.normal()) for q_ in np.linspace(0, 2 * np.pi, 19)], .014, 36, up=d)
    return H, L, R


UPLID, UPR, LOWLID, LOWR = .36, 1.75, -.50, 1.36
FALL = .26                                                             # both edges fall towards the beak: a grim look                       # the lids' edges in the ball's radii: height in the middle, and how curved; they meet in the corners


def edge(which, x):
    """Height of a lid's edge over the ball's middle at x along it, in radii."""
    e, r_, f = (UPLID, UPR, 1) if which == "up" else (LOWLID, LOWR, -1)
    return e - f * r_ + f * np.sqrt(np.maximum(r_ ** 2 - np.asarray(x) ** 2, .02)) - FALL * np.asarray(x)


def lids(c, which):
    """One lid on its own (it moves): a thick shell round the ball with a rounded, wet edge and folds."""
    E, b, o, u, a = eye(c.rig)
    at = lambda x, h, f=0.: E + (a * x + u * h + o * f) * b  # noqa: E731
    f = 1 if which == "up" else -1
    e, R_ = (UPLID, UPR) if which == "up" else (LOWLID, LOWR)
    c.open(.10 * b)
    c.add([at(0, 0)], b * (1.25 if f > 0 else 1.18), on="head", k=0, up=u, label=LID)
    c.add([at(0, 0)], b * 1.015, on="head", k=.02 * b, up=u, label=-1, op="S")
    c.add([at(f * FALL * -R_ * .96, e - f * R_, -1.5), at(f * FALL * -R_ * .96, e - f * R_, 1.6)], b * R_ * (1 + FALL ** 2 / 2), on="head", k=.05 * b, up=u, label=-1, op="S", n=9)
    w = np.linspace(-1.0, 1.0, 21)
    deep = lambda x, h, r_: np.sqrt(max(.02, r_ ** 2 - x * x - h * h))  # noqa: E731
    c.add([at(x, edge(which, x) + f * .040, deep(x, edge(which, x) + f * .040, 1.088)) for x in w], b * ((.075 + .085 * (1 - w ** 2)) if f > 0 else (.045 + .030 * (1 - w ** 2))), on="head", k=.05 * b, up=o, label=LID, n=50)                            # the thick edge
    c.close()
    for q, d in ((.22, .040), (.38, .036), (.56, .032)):                                                                                                             # folds along the edge
        c.crease([at(x, edge(which, x) + f * q, deep(x, edge(which, x) + f * q, 1.18)) for x in w[1:-1]], b * .095, b * d, on="head", n=40)
    return c
