# SPDX-License-Identifier: MIT
"""The Fire Salamander in clay, and its skeleton: a smooth, moist, round amphibian. A broad flat head with a wide mouth and golden eyes, a trunk like a cylinder with the soft ribs' furrows of a newt, legs that
stand out to the sides, five toes with round pads on every foot, a thick round tail. Everything is drawn once, on its left side; the tool mirrors it. x to its left, y up, z ahead, metres.

  python3 art/kit/film/fine.py art/salamander shape.ember <the sculpting tool> <work> <out.npz>          (needs art/dragon beside it: rig.py, clayfile.py)"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "dragon"), os.path.join(HERE, "..", "kit", "film")]
from clayfile import Clay, along  # noqa: E402
from rig import A, Rig, curve, unit  # noqa: E402

V = lambda *v: A(v, float)
SPINE = ["pelvis"] + [f"spine_{i:03d}" for i in range(1, 7)]
NECK = [f"neck_{i:03d}" for i in range(1, 5)]
TAIL = [f"tail_{i:03d}" for i in range(1, 17)]
FORE, HIND = ("upper_arm", "forearm", "forefoot", "f_toe"), ("thigh", "lower_leg", "hind_foot", "r_toe")

# the hull from the skull to the tip of the tail: z, middle's height, half the width, up, down
HULL = [(1.46, .775, .436, .280, .292), (1.30, .770, .476, .300, .336), (1.10, .765, .516, .324, .380), (.88, .765, .542, .342, .410), (.55, .765, .550, .350, .436), (.15, .765, .562, .358, .452), (-.25, .765, .568, .358, .452),
        (-.62, .762, .558, .354, .438), (-.95, .755, .532, .346, .410), (-1.22, .745, .502, .336, .378), (-1.48, .728, .476, .326, .354), (-1.80, .690, .454, .316, .338), (-2.15, .632, .428, .304, .318), (-2.52, .555, .398, .288, .294),
        (-2.90, .468, .356, .262, .264), (-3.25, .384, .294, .222, .224), (-3.58, .306, .206, .162, .164), (-3.85, .248, .112, .092, .094), (-3.99, .220, .046, .042, .042), (-4.03, .214, .008, .008, .008)]
SHOULDER, ELBOW, WRIST, HAND = V(.375, .800, .86), V(.790, .640, .705), V(.850, .215, .900), V(.880, .088, .990)
HIP, KNEE, ANKLE, SOLE = V(.330, .770, -1.10), V(.810, .705, -.860), V(.865, .235, -1.120), V(.905, .090, -1.035)
FANS = {"f": (20, ((66, .222), (32, .286), (0, .315), (-32, .291), (-68, .229))), "r": (26, ((68, .227), (35, .302), (3, .342), (-29, .318), (-64, .240)))}          # which way a foot points, and its toes: degrees (+ outward), length
EYE, BALL = V(.362, .926, 1.925), .080
JAW = V(0, .735, 1.560)                                            # where the lower jaw turns
SNOUT = V(0, .770, 2.400)
SEAT = V(0, 1.105, .16)
LIDS, SHUT = (40, -44), -8                                        # where the open lids' edges are, degrees up from straight outward, and where they meet
CORNERS = (2, 64)
SIZES = "base .015 .060 .5 .3"
NEAR = [((.37, .93, 1.93), .145, .25, .0045), ((.140, .885, 2.405), .045, .08, .0032), ((.470, .765, 1.650), .07, .08, .0045), ((0, .74, 2.34), .30, .25, .0075), ((.40, .74, 1.90), .24, .22, .0075), ((0, .52, 2.27), .30, .25, .0075), ((.38, .60, 1.88), .26, .22, .0075), ((.93, .05, 1.10), .34, .22, .0080), ((.97, .05, -.92), .36, .22, .0080), ((.80, .60, .72), .24, .16, .0090), ((.82, .66, -.90), .25, .16, .0090),
        ((.85, .24, .90), .16, .12, .0085), ((.86, .26, -1.10), .16, .12, .0085), ((.44, .80, 1.24), .30, .20, .0110)]
FAR = [((0, .5, -.4), .9, .5, .022), ((0, .4, -2.8), 1.1, .4, .022)]


def toe(foot, i):
    """The i-th toe of the left fore ("f") or hind ("r") foot -> where it starts, where its pad is, which way it goes."""
    yaw, fan = FANS[foot]
    a, long = np.radians(yaw + fan[i][0]), fan[i][1]
    d, c = V(np.sin(a), 0, np.cos(a)), HAND if foot == "f" else SOLE
    root = c + d * (.075 if abs(fan[i][0]) < 50 else .065)
    return V(root[0], .062, root[2]), V(*(root + d * long)[[0]], .040, (root + d * long)[2]), d


def skeleton():
    r = Rig()
    r.add("root", None, V(0, 0, 0), V(0, 0, 1))
    zs = np.linspace(-1.16, .98, 8)
    mid = lambda z: float(np.interp(-z, [-h[0] for h in HULL], [h[1] + .10 for h in HULL]))
    r.chain(SPINE, "root", [V(0, mid(z), z) for z in zs])
    r.neck = r.chain(NECK, SPINE[-1], [V(0, .845 - .012 * i, .98 + .105 * i) for i in range(5)]) and NECK
    r.add("head", NECK[-1], V(0, .800, 1.40), SNOUT)
    r.add("jaw", "head", JAW, V(0, .660, 2.30))
    r.add("throat", "jaw", V(0, .640, 1.36), V(0, .560, 1.86))
    z = np.r_[np.linspace(-1.27, -3.83, 16), -4.03]
    r.tail = r.chain(TAIL, "pelvis", [V(0, float(np.interp(-q, [-h[0] for h in HULL], [h[1] + .02 for h in HULL])), q) for q in z]) and TAIL
    for names, pts, base, hub, foot, a in ((FORE, (SHOULDER, ELBOW, WRIST, HAND), SPINE[-1], "shoulder", "f", V(.17, .97, .86)), (HIND, (HIP, KNEE, ANKLE, SOLE), "pelvis", "pelvis_hip", "r", V(.15, .93, -1.10))):
        r.add(hub + "_L", base, a, pts[0])
        yaw = np.radians(FANS[foot][0])
        r.chain([n + "_L" for n in names], hub + "_L", [*pts, V(pts[3][0] + .30 * np.sin(yaw), .04, pts[3][2] + .30 * np.cos(yaw))], (0, 0, 1))
        for i in range(5):
            root, pad, d = toe(foot, i)
            m = root + (pad - root) * .60
            r.add(f"{foot}_toe{i + 1}_L", names[-1] + "_L", root, m), r.add(f"{foot}_pad{i + 1}_L", f"{foot}_toe{i + 1}_L", m, pad + d * .05)
    for n, on, p, q in (("arm_root_L", "shoulder_L", SHOULDER, ELBOW), ("elbow_L", "upper_arm_L", ELBOW, WRIST), ("hip_root_L", "pelvis_hip_L", HIP, KNEE), ("knee_L", "thigh_L", KNEE, ANKLE)):
        r.add(n, on, p, q)          # skin between two bones goes half the way with each
    r.add("rib_L", "spine_003", V(.30, .74, -.30), V(.52, .74, -.30))
    r.add("seat", "spine_004", SEAT, SEAT + V(0, 0, .3))
    for n in ("cloth_L",):
        r.add(n, "spine_004", V(.40, 1.02, .02), V(.56, .74, .02))
    for n in ("eye_L", "lid_up_L", "lid_low_L", "lid_up_half_L", "lid_low_half_L"):
        r.add(n, "head", EYE, EYE + V(BALL, 0, 0))
    for i in range(len(r.names)):
        n = r.names[i]
        if n.endswith("_L"):
            p, f = r.names[r.parent[i]], V(-1, 1, 1)
            r.add(n[:-2] + "_R", p[:-2] + "_R" if p.endswith("_L") else p, r.head[i] * f, r.tip[i] * f, r.up[i] * f)
    r.seat = SEAT
    return r


def on_body(c, Z):
    """Weights along the body: every place between the two joints whose bones' middles are nearest."""
    r = c.rig
    row = ["head", *NECK[::-1], *SPINE[::-1], *TAIL]
    m = np.array([(r.head[r.i(n)][2] + r.tip[r.i(n)][2]) / 2 if n != "head" else 1.48 for n in row])
    W = np.zeros((len(Z), len(r.names)))
    for k, z in enumerate(Z):
        i = int(np.clip(np.searchsorted(-m, -z) - 1, 0, len(m) - 2))
        u = float(np.clip((m[i] - z) / (m[i] - m[i + 1]), 0, 1))
        W[k, r.i(row[i])] += 1 - u
        W[k, r.i(row[i + 1])] += u
    return W


def foot(c, kind):
    """A soft hand: a flat palm, five round toes that lie on the ground, each with a round cushion at its end."""
    ball, on = (HAND, "f_toe_L") if kind == "f" else (SOLE, "r_toe_L")
    yaw = np.radians(FANS[kind][0])
    d = V(np.sin(yaw), 0, np.cos(yaw))
    big = 1.14 if kind == "f" else 1.08
    c.open(.050)
    c.add([ball - d * .070 + V(0, -.018, 0), ball - d * .01 + V(0, -.022, 0), ball + d * .055 + V(0, -.028, 0)], *((np.array(q) * big).tolist() for q in ([.098, .118, .104], [.052, .050, .038], [.066, .062, .056])), on=on, k=.03, n=8, label=5)
    for i in range(5):
        root, pad, e = toe(kind, i)
        r = (.043, .046, .048, .046, .044)[i] * (1.12 if kind == "f" else 1.10)
        a = ball + (root - ball) * .30
        mid = (root + pad) / 2 + V(0, .012, 0)
        c.add([V(a[0], .060, a[2]), root, mid, pad - e * .045], [r * 1.12, r * 1.03, r * .86, r * .82], [r * 1.02, r * .96, r * .82, r * .74], [r * 1.1, r, r * .88, r * .76], on=[f"{kind}_toe{i + 1}_L", f"{kind}_pad{i + 1}_L"], k=.040, n=9, label=5)
        q = r * 1.30
        c.add([pad - e * .018, pad + e * .024], [q, q * .97], [q * .68, q * .63], [q * .66, q * .62], on=f"{kind}_pad{i + 1}_L", k=.016, label=5)
    c.close()
    # the skin between the toes' roots
    for i in range(4):
        p, q = toe(kind, i), toe(kind, i + 1)
        m = (p[0] + q[0]) / 2 + (unit(p[2] + q[2])) * .018
        c.add([ball * [1, 0, 1] + V(0, .046, 0), V(m[0], .042, m[2])], [.045, .028], [.018, .012], [.022, .014], on=on, k=.035, label=5)


def limb(c, pts, rows, on, k=.10, up=(0, 0, 1), n=26, label=4):
    """rows: (how far along, side, front, back)"""
    P = curve(pts, n)
    T = along(np.linspace(0, 1, n), rows)
    c.add(P, T[:, 0], T[:, 1], T[:, 2], on=on, k=k, up=up, label=label)


def legs(c):
    # the arm: a round shoulder that grows out of the flank, a soft elbow, a forearm that is thicker than its wrist
    limb(c, [V(.16, .80, .90), SHOULDER, (SHOULDER + ELBOW) / 2 + V(0, .012, -.012), ELBOW], [(0, .240, .232, .238), (.32, .268, .254, .262), (.62, .250, .236, .240), (.88, .200, .190, .194), (1, .166, .160, .164)], ["shoulder_L", "upper_arm_L"], .17)
    limb(c, [ELBOW + V(-.018, .012, -.004), ELBOW + (WRIST - ELBOW) * .34 + V(.014, 0, .012), ELBOW + (WRIST - ELBOW) * .70, WRIST, HAND + V(-.004, -.004, -.022)], [(0, .164, .160, .164), (.25, .188, .178, .186), (.55, .160, .150, .156), (.80, .118, .108, .113), (1, .109, .095, .095)], ["forearm_L", "forefoot_L"], .085)
    c.swell([ELBOW + V(.055, .035, -.075)], .12, .012, on="elbow_L")
    limb(c, [V(.14, .77, -1.12), HIP, (HIP + KNEE) / 2 + V(0, .014, .010), KNEE], [(0, .252, .258, .252), (.32, .278, .284, .270), (.62, .252, .256, .244), (.88, .196, .194, .188), (1, .164, .160, .160)], ["pelvis_hip_L", "thigh_L"], .19)
    limb(c, [KNEE + V(-.018, .010, 0), KNEE + (ANKLE - KNEE) * .32 + V(.014, 0, -.018), KNEE + (ANKLE - KNEE) * .70, ANKLE, SOLE + V(-.006, -.004, -.024)], [(0, .162, .158, .160), (.25, .184, .168, .188), (.55, .154, .138, .154), (.80, .112, .100, .110), (1, .103, .090, .090)], ["lower_leg_L", "hind_foot_L"], .085)
    c.swell([KNEE + V(.05, .035, .075)], .13, .012, on="knee_L")
    foot(c, "f"), foot(c, "r")
    # the muscle of the upper arm and of the thigh
    for a, b, on in ((SHOULDER, ELBOW, "upper_arm_L"), (HIP, KNEE, "thigh_L")):
        c.swell([a + (b - a) * u + V(-.03, h, 0) for u, h in ((.20, .200), (.45, .205), (.70, .165))], [.13, .15, .11], .016, on=on, n=10)


def head(c):
    r = c.rig
    # the skull and the upper jaw, one broad smooth shovel; its front and its lips are a roll that goes round the muzzle
    X = A([(1.34, .760, .400, .275, .05), (1.50, .757, .445, .290, .04), (1.68, .790, .472, .257, .054), (1.86, .790, .466, .248, .054), (1.98, .790, .346, .216, .052), (2.08, .792, .270, .184, .050), (2.17, .796, .190, .150, .046)])
    c.open(.13)
    c.open(0)
    c.add(np.c_[0 * X[:, 0], X[:, 1], X[:, 0]], X[:, 2], X[:, 3], X[:, 4], on="head", k=0, e=2.35, n=30, label=3)
    c.add(round_the_muzzle(.115, .082), both(.115, .115, .115, .115, .112, .100, .080), both(.118, .118, .114, .098, .072, .052, .052), both(.062, .062, .062, .060, .056, .048, .036), on="head", k=.075, e=2.15, n=150, label=3)
    c.add(round_the_muzzle(.036, .034, 9), both(.032, .032, .032, .032, .032, .032, .032, .030, .024), both(.040, .040, .040, .040, .040, .040, .040, .034, .026), both(.030, .030, .030, .030, .030, .030, .030, .027, .022), on="head", k=.050, n=170, label=3)          # the lip
    c.close()
    # the lower jaw, a shallow bowl that closes just under it
    B = A([(1.40, .690, .370, .070, .208), (1.56, .668, .408, .062, .176), (1.74, .656, .418, .058, .136), (1.92, .654, .398, .055, .106), (2.00, .654, .335, .054, .092), (2.09, .654, .242, .052, .076), (2.17, .654, .158, .050, .066)])
    c.open(.012)
    c.add(np.c_[0 * B[:, 0], B[:, 1], B[:, 0]], B[:, 2], B[:, 3], B[:, 4], on="jaw", k=0, e=2.2, n=30, label=3)
    c.s[-1]["W"] = jaws(c, c.s[-1]["P"])
    c.add(round_the_muzzle(.140, -.060), both(.100, .100, .100, .100, .098, .088, .070), both(.044, .044, .044, .042, .040, .034, .028), both(.056, .058, .062, .068, .070, .062, .046), on="jaw", k=.060, e=2.1, n=150, label=3)
    c.s[-1]["W"] = jaws(c, c.s[-1]["P"])
    c.add(round_the_muzzle(.056, -.026, 9), both(.030, .030, .030, .030, .030, .030, .030, .028, .022), both(.027, .027, .027, .027, .027, .027, .027, .024, .020), both(.036, .036, .036, .036, .036, .036, .036, .030, .022), on="jaw", k=.045, n=170, label=3)
    c.s[-1]["W"] = jaws(c, c.s[-1]["P"])
    c.close()
    c.add([V(0, .694, 1.76), V(0, .699, 1.90), V(0, .700, 2.05), V(0, .697, 2.17)], [.085, .135, .130, .080], [.018, .024, .023, .015], [.03, .03, .03, .03], on="jaw", k=.014, e=2.3, n=20, label=3)          # the tongue, flat and round, as much as the shut mouth has room for
    c.s[-1]["W"] = jaws(c, c.s[-1]["P"])
    c.close()
    # the mouth: a line round the snout that rises into a smile behind the eye
    c.crease([V(.452, .798, 1.665), V(.446, .826, 1.625), V(.428, .846, 1.590)], .026, .010, on="head", n=12)          # the corner turns up a little
    c.crease([V(.440, .872, 1.605), V(.446, .836, 1.575), V(.446, .792, 1.566), V(.436, .744, 1.582)], .024, .015, on=NECK[-1], n=16)          # and ends in a small fold of the cheek
    c.swell([V(.440, .850, 1.535), V(.440, .790, 1.520)], .060, .010, on=NECK[-1], n=8)
    c.swell([V(.44, .70, 1.62), V(.43, .66, 1.72)], .10, .012, on="jaw", n=8)
    # the eye stands out of the head on a mound of its own, in front of the glands that make a salamander's neck broad
    o, y, z = eye_frame()
    c.add([EYE - o * .066 - z * .022, EYE - o * .070 + z * .012 + y * .004], [.124, .118], on="head", k=.080, up=tuple(o), label=3)
    a, f = np.radians(82), np.radians(np.linspace(-14, 186, 21))
    c.add([EYE + BALL * 1.12 * (np.cos(a) * o + np.sin(a) * (np.cos(q) * z + np.sin(q) * y)) for q in f], [.023 + .005 * np.sin(np.clip(q, 0, np.pi)) for q in f], on="head", k=.036, label=3)          # the brow: a soft roll the upper lid comes out of
    c.swell([EYE + z * .150 - y * .050], .15, -.016, on="head")          # hollow in front of it
    c.swell([V(.24, 1.00, 1.70), V(.285, .985, 1.55), V(.30, .955, 1.40)], [.10, .125, .10], .032, on="head", n=10)
    c.swell([V(.0, 1.045, 1.90)], .16, -.012, on="head")          # a shallow trough between the eyes
    c.swell([V(.085, .930, 2.22)], .085, .009, on="head")
    c.cut([EYE - o * .02, EYE], [BALL * 1.05, BALL * 1.075], on="head", k=.004, label=3)          # the ball's own room: the lids fill it, so the skin closes round them and no groove shows
    c.cut([EYE + o * BALL * .56, EYE + o * BALL * 1.7], [BALL * .93, BALL * 1.35], on="head", k=.014, label=3)          # how far the skin comes over the lids
    N = V(.140, .885, 2.395)
    c.swell([N], .050, .007, on="head")
    c.cut([N + V(-.006, .003, -.012), N + V(.014, .005, .026)], [.0150, .0205], on="head", k=.012, label=3)
    c.add([V(0, .585, 1.50), V(0, .576, 1.64), V(0, .582, 1.80), V(0, .596, 1.94)], [.24, .27, .24, .17], .06, [.090, .088, .080, .062], on="throat", k=.085, e=2.2, n=14, label=2)
    c.s[-1]["W"] = jaws(c, c.s[-1]["P"], "throat")
    # the throat: loose, with two folds of skin across it
    c.swell([V(0, .500, 1.62), V(0, .505, 1.86)], [.26, .20], .020, on="throat", n=6)
    for z, d in ((1.30, .012),):
        c.crease([V(x, y, z - .10 * (x / .45) ** 2) for x, y in ((0, .452), (.16, .468), (.30, .535), (.40, .640))], .040, d, on=NECK, n=26)
        c.swell([V(x, y, z + .055 - .10 * (x / .45) ** 2) for x, y in ((0, .448), (.16, .464), (.30, .530), (.42, .650), (.45, .760))], .055, d * .6, on=NECK, n=20)


def jaws(c, P, on="jaw"):
    """The jaw's own bone in front, the head's behind the hinge."""
    W = np.zeros((len(P), len(c.rig.names)))
    w = np.clip((P[:, 2] - 1.46) / .16, 0, 1)
    W[:, c.rig.i(on)], W[:, c.rig.i("head")] = w, 1 - w
    return W


def round_the_muzzle(inside, above, k=7):
    """The mouth's line moved in towards the middle of the head and up, from one side of the head to the other: the middle of a lip."""
    L = mouth_line()[:k]
    L = np.vstack([L[:0:-1] * (-1, 1, 1), L])
    T = np.gradient(L, axis=0)
    n = np.stack([-T[:, 2], 0 * T[:, 0], T[:, 0]], 1)
    n = n / np.linalg.norm(n, axis=1)[:, None]
    n *= np.sign(n @ V(0, 0, -1) - n[:, 0] * L[:, 0])[:, None]
    return L + n * inside + V(0, above, 0)


def both(*x):
    """Radii along the left half of a line, for the whole of it."""
    return [*x[:0:-1], *x]


def pose(c):
    """The head is made with its mouth open; the tool lays it back shut."""
    def about(deg):
        a = np.radians(deg)
        M = np.eye(4)
        M[1:3, 1:3] = (np.cos(a), -np.sin(a)), (np.sin(a), np.cos(a))
        M[:3, 3] = JAW - M[:3, :3] @ JAW
        return M
    return {"jaw": about(15), "throat": about(15)}


def mouth_line():
    return A([V(0, .7220, 2.420), V(.120, .7215, 2.402), V(.235, .7210, 2.345), V(.335, .7225, 2.245), V(.410, .7270, 2.110), V(.455, .7365, 1.960), V(.474, .7540, 1.820), V(.477, .7790, 1.715), V(.466, .8110, 1.640)])


def eyes(c):
    import eyelid
    from eyelid import almond, globe
    eyelid.way = lambda la, mid, wide: np.clip(1 - ((la - mid) / wide) ** 2, 0, 1) ** .40          # rounder than a crocodile's
    o, y, z = eye_frame()
    globe(c, "eye", EYE, BALL, "eye_L")
    (up, low), (mid, wide) = LIDS, CORNERS
    almond(c, EYE, BALL, o, y, z, up, SHUT, 200, mid, wide, ("head", "lid_up_half_L", "lid_up_L"), "lid_up")
    almond(c, EYE, BALL, o, y, z, low, SHUT, -170, mid, wide, ("head", "lid_low_half_L", "lid_low_L"), "lid_low")


def eye_frame():
    """Which way the left eye looks (out, ahead and a little up), its up, and the line from its back corner to its front one."""
    o = unit(V(.80, .20, .57))
    z = unit(V(-.57, -.06, .82) - o * (V(-.57, -.06, .82) @ o))
    return o, np.cross(z, o), z


def flanks(c):
    """The furrows of a newt between its legs, softer above and below; the pads of the back's muscles; a line down the middle of the back; the soft belly."""
    H = A(HULL)
    at = lambda z: [float(np.interp(-z, -H[:, 0], H[:, k])) for k in range(1, 5)]

    def skin(z, a):
        """On the hull at z, a degrees up from straight out."""
        y, w, u, d = at(z)
        s = np.sin(np.radians(a))
        return V(w * np.cos(np.radians(a)), y + (u if s > 0 else d) * s, z)
    # soft folds of the flank: none like the one beside it in depth, length, lean or distance
    for z, top, low, lean, deep, wide in ((.47, 38, -48, .16, .013, .060), (.31, 56, -20, .06, .006, .050), (.12, 44, -58, .12, .010, .066), (-.05, 20, -46, .02, .005, .048), (-.27, 50, -52, .10, .009, .070), (-.45, 34, -14, .04, .004, .046), (-.60, 46, -56, -.03, .010, .064),
                                          (-.80, 30, -50, -.12, .013, .058)):
        t = np.linspace(0, 1, 9)
        c.crease([skin(z + lean * (.5 - k) + .018 * np.sin(5 * k + 9 * z), a) for k, a in zip(t, np.linspace(top, low, 9))], wide, deep * 2.5, e=np.sin(np.pi * np.clip(t, .06, .94)) ** .8, on=SPINE, n=30)
        c.swell([skin(z - wide * 1.15 + lean * (.5 - k), a) for k, a in zip(t[1:-1], np.linspace(top - 8, low + 8, 7))], wide * 1.5, deep * 1.35, e=np.sin(np.pi * t[1:-1]) ** .8, on=SPINE, n=18)
    c.crease([skin(z, 90) for z in np.linspace(.9, -1.5, 12)], .050, .008, on=SPINE, n=40)
    c.swell([skin(z, 66) for z in np.linspace(.9, -1.1, 10)], .15, .010, on=SPINE, n=24)
    for z, a0, a1, deep, wide in ((-1.52, 40, -46, .007, .060), (-1.70, 58, -8, .004, .050), (-1.86, 52, -20, .005, .055), (-2.10, 24, -50, .006, .056), (-2.31, 54, -26, .004, .048), (-2.50, 46, -38, .005, .050), (-2.69, 22, -50, .003, .044), (-2.86, 30, -44, .004, .044), (-3.08, 48, -30, .003, .040), (-3.28, 34, -40, .0026, .036)):          # and a few on the tail
        t = np.linspace(0, 1, 7)
        c.crease([skin(z + .05 * (.5 - k), a) for k, a in zip(t, np.linspace(a0, a1, 7))], wide, deep * 2.3, e=np.sin(np.pi * np.clip(t, .06, .94)), on=TAIL, n=16)


def body(name="ember"):
    sys.path.insert(0, os.path.join(HERE, "..", "kit", "tries"))          # eyelid.py
    c = Clay(skeleton())
    c.q = {}
    H = A(HULL)
    c.add(np.c_[0 * H[:, 0], H[:, 1], H[:, 0]], H[:, 2], H[:, 3], H[:, 4], on=SPINE, k=0, e=2.05, n=110, label=1)
    c.s[-1]["W"] = on_body(c, c.s[-1]["P"][:, 2])
    head(c)
    flanks(c)
    legs(c)
    eyes(c)
    return c
