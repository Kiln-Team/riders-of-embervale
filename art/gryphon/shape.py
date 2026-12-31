# SPDX-License-Identifier: MIT
"""The gryphon in clay: an eagle to behind the wings, a lion from there on. Strokes hung on joints (art/dragon/clayfile.py), at rest, the left side; the tool mirrors it.
x to its left, y up, z towards the beak, metres, feet on y = 0. The wings are not here (wing.py), nor the feathers that lie on it (plumage.py).

    c = shape.body()          the soft shape, one skin; c.parts: claws, eyes
    b = shape.beak()          both halves of the beak, sculpted by themselves: they are horn and meet the skin in a sharp line"""
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent / "dragon")]
theirs = sys.modules.pop("rig", None)                                  # art/anim has a rig.py too: whoever read that one first keeps it
from clayfile import Clay, along  # noqa: E402
from rig import A, Rig, curve, unit  # noqa: E402

if theirs:
    sys.modules["rig"] = theirs

V = lambda *v: A(v, float)
S7 = ["pelvis"] + [f"spine_{i:03d}" for i in range(1, 7)]
NECK = [f"neck_{i:03d}" for i in range(1, 5)]
TAIL = [f"tail_{i:03d}" for i in range(1, 13)]
FORE, HIND = ("upper_arm", "forearm", "forefoot", "f_toe"), ("thigh", "lower_leg", "hind_foot", "r_toe")

# ------------------------------------------------------------------------------------------------------------------- where its bones stand
SPINE = [(1.50, -1.06), (1.52, -.77), (1.505, -.48), (1.47, -.18), (1.46, .11), (1.48, .39), (1.54, .66)]                # y, z
NECKS = [(1.68, .90), (1.87, 1.03), (2.06, 1.11), (2.24, 1.17), (2.40, 1.22)]                                             # the last one is the head's own joint
HEAD = V(0, 2.40, 1.22), V(0, 2.375, 1.86)                                                                                 # the skull's hinge, the tip of the beak
LEG_F = [V(.265, 1.31, .84), V(.315, .985, .575), V(.300, .295, .745), V(.300, .092, .80)]                                 # shoulder, elbow, wrist, ball of the foot
LEG_H = [V(.195, 1.385, -.985), V(.300, .945, -.655), V(.265, .505, -1.225), V(.285, .105, -1.115)]                        # hip, knee, hock, ball of the paw
TAILS = [(1.505, -1.27), (1.41, -1.46), (1.275, -1.63), (1.115, -1.785), (.955, -1.94), (.825, -2.12), (.74, -2.33), (.70, -2.56), (.705, -2.80), (.755, -3.03), (.85, -3.24), (.975, -3.42), (1.13, -3.60)]
# toes of the front foot, seen from the ball: (name, degrees outward, length of the bones, how thick)
TALONS = [("in", -36, (.120, .108), 1.04), ("mid", -3, (.150, .132), 1.0), ("out", 33, (.132, .116), .95), ("back", 172, (.090, .086), 1.02)]
CLAW = dict(zip(("in", "mid", "out", "back"), (.235, .222, .200, .250)))
SEAT = V(0, 1.198, .20)                                            # the rider sits half a metre above this joint: in the hollow between the neck and the roots of the wings
EYE = V(.120, 2.461, 1.475)
EYE_LOOK = unit(V(.93, .02, .36))
EYE_R = .0355
LID_LINE = unit(V(-.36, -.28, .92))                                 # from the eye's back corner to its front one, which lies lower
LID_OPEN = 26, 30                                                  # degrees above and below its middle where the lids stand
# The head was drawn by itself, 1:1, on a long neck. So much lower does each joint of the neck stand in the end, and so much larger is the head (settled): metres, times
LOWER = {"neck_001": .010, "neck_002": .035, "neck_003": .065, "neck_004": .090, "head": .112}
LARGER = 1.15
OF_HEAD = "head", "jaw", "crest", "ear_L", "ear_tip_L", "eye_L", "lid_up_L", "lid_low_L", "ear_R", "ear_tip_R", "eye_R", "lid_up_R", "lid_low_R"


def toe_points(name):
    """The three joints of a toe and its tip, at rest on the ground: knuckle up, the end down."""
    _, deg, (a, b), _ = next(t for t in TALONS if t[0] == name)
    r = np.radians(deg)
    d, o = V(np.sin(r), 0, np.cos(r)), LEG_F[3]
    lift = .020 if name == "back" else .032
    p0 = o + d * .055 + V(0, -.006, 0)
    p1 = o + d * (.055 + a) + V(0, lift - .012, 0)
    p2 = o + d * (.055 + a + b) + V(0, -.028, 0)
    return [p0, p1, p2, p2 + d * CLAW[name] * .8 + V(0, -.05, 0)]


def settled(r):
    """What the drawn skeleton's joints do to what hangs on them on the way to how the animal stands in the end: one matrix a joint. The neck sinks, the head grows about its hinge."""
    M = np.tile(np.eye(4), (len(r.names), 1, 1))
    for i, n in enumerate(r.names):
        low = LOWER.get("head" if n in OF_HEAD else "neck_003" if n.startswith("hackle") else n, 0.0)
        M[i, 1, 3] = -low
        if n in OF_HEAD:
            M[i, :3, :3] *= LARGER
            M[i, :3, 3] += HEAD[0] * (1 - LARGER)
    return M


def rig(drawn=False):
    """The skeleton at rest. drawn: as the shapes here are drawn on it, before `settled`."""
    r = _rig()
    if not drawn:
        M = settled(r)
        to = lambda m, p: m[:3, :3] @ p + m[:3, 3]
        head, tip = [to(m, p) for m, p in zip(M, r.head)], []
        for i, (m, p) in enumerate(zip(M, r.tip)):
            on = next((k for k in range(len(r.names)) if r.parent[k] == i and np.allclose(r.head[k], p)), None)                      # a bone ends where the next one begins
            tip.append(head[on] if on is not None else to(m, p))
        r.head, r.tip = head, tip
    return r


def _rig():
    r = Rig()
    r.add("root", None, V(0, 0, 0), V(0, 0, 1))
    r.chain(S7, "root", [V(0, *p) for p in SPINE] + [V(0, *NECKS[0])])
    r.neck, r.tail = NECK, TAIL
    r.chain(NECK, S7[-1], [V(0, *p) for p in NECKS])
    r.add("head", NECK[-1], *HEAD)
    r.add("jaw", "head", V(0, 2.352, 1.43), V(0, 2.285, 1.77))
    r.add("crest", "head", V(0, 2.545, 1.24), V(0, 2.52, 1.00))                                                             # feathers of the crown and nape that rise when it is cross
    r.chain(TAIL, "pelvis", [V(0, *p) for p in TAILS])
    r.add("seat", "spine_003", SEAT, SEAT + V(0, 0, .3))
    r.add("ear_L", "head", V(.118, 2.555, 1.335), V(.170, 2.70, 1.20))
    r.add("ear_tip_L", "ear_L", V(.170, 2.70, 1.20), V(.215, 2.845, 1.055))
    r.add("eye_L", "head", EYE, EYE + V(.08, 0, .06))
    r.add("lid_up_L", "head", EYE, EYE + V(0, .05, .02))
    r.add("lid_low_L", "head", EYE, EYE + V(0, -.05, .02))
    r.add("shoulder_L", "spine_005", V(.115, 1.755, .66), LEG_F[0])
    r.chain([n + "_L" for n in FORE], "shoulder_L", [*LEG_F, LEG_F[3] + V(0, 0, .12)], (0, 0, 1))
    for name, *_ in TALONS:
        P = toe_points(name)
        r.chain([f"talon_{name}_{k}_L" for k in (1, 2, 3)], "f_toe_L", P)
    r.add("pelvis_hip_L", "pelvis", V(.085, 1.60, -.98), LEG_H[0])
    r.chain([n + "_L" for n in HIND], "pelvis_hip_L", [*LEG_H, LEG_H[3] + V(0, 0, .14)], (0, 0, 1))
    for way, x in (("out", .098), ("in", -.092)):
        p = LEG_H[3] + V(x, -.040, .10)
        r.add(f"r_toe_{way}_L", "r_toe_L", p, p + V(0, 0, .11))
    # what swings after the body: the bib of breast feathers, the hackles of the neck, the feathers behind the elbow, the long hair of the thigh and under the belly
    r.add("bib", "spine_006", V(0, 1.86, 1.10), V(0, 1.20, 1.22))
    r.add("hackle_L", "neck_003", V(.12, 2.15, 1.05), V(.27, 1.75, .92))
    r.add("cuff_L", "upper_arm_L", V(.33, 1.22, .62), V(.36, .80, .52))
    r.add("breech_L", "thigh_L", V(.19, 1.52, -1.16), V(.21, 1.05, -1.22))
    r.add("belly", "spine_002", V(0, 1.45, -.38), V(0, .98, -.38))
    sides = len(r.names)
    for i in range(sides):
        n = r.names[i]
        if n.endswith("_L"):
            p, f = r.names[r.parent[i]], V(-1, 1, 1)
            r.add(n[:-2] + "_R", p[:-2] + "_R" if p.endswith("_L") else p, r.head[i] * f, r.tip[i] * f, r.up[i] * f)
    import gwing as wing
    for s in "LR":                                                                                                          # the wings, in the order the pegasus has them
        for j in wing.ORDER:
            up, fr, p = wing.J[j]
            f = V(1 if s == "L" else -1, 1, 1)
            r.add(wing.NAME(j, s), wing.CARRIER if up is None else wing.NAME(up, s), p * f, (p + fr[:, 0] * .3) * f, fr[:, 1] * f)
    r.seat = SEAT
    return r


# ------------------------------------------------------------------------------------------------------------------- the soft shape
#        z      top    bottom half width
TRUNK = [(-1.27, 1.585, 1.34, .130), (-1.14, 1.675, 1.19, .240), (-.95, 1.715, 1.11, .308), (-.70, 1.700, 1.045, .310), (-.45, 1.672, .995, .304), (-.18, 1.655, .945, .312), (.10, 1.645, .905, .322),
         (.38, 1.700, .885, .350), (.62, 1.840, .880, .378), (.84, 1.885, .960, .335), (.90, 1.88, 1.08, .27)]                    # it ends inside the breast: farther ahead its blunt end shows as a step there


def mass(c, P, side, front, back, on, k=.08, n=14, up=(0, 0, 1), **kw):
    return c.add([V(*p) for p in P], side, front, back, on=on, k=k, n=n, up=up, **kw)


def flank(D):
    """1 where the skin is loose between belly and thigh, 0 a hand's breadth beyond: a leg that reaches far back pulls on all of it (make.loose), and the hair is short there (paint.fur)."""
    s = lambda x, a, b: np.clip((x - a) / (b - a), 0, 1)  # noqa: E731
    return s(D[:, 1], .74, 1.00) * s(D[:, 1], 1.63, 1.37) * s(D[:, 2], -1.06, -.80) * s(D[:, 2], 0, -.26)


def lion(c):
    """Hips, thighs, hind legs, paws, tail."""
    h, n, a, g = LEG_H
    # the croup, the great muscle of the thigh, and behind it the one that runs down from the seat bone to the shank
    mass(c, [(.105, 1.565, -.90), h + V(.012, .0, .005), (h + n) / 2 + V(.012, .02, -.02), n + V(-.010, .05, -.02)], [.182, .246, .232, .160], [.205, .300, .282, .168], [.195, .292, .292, .184], ["pelvis_hip_L", "thigh_L"], k=.13, n=22)
    mass(c, [(.145, 1.47, -1.17), (.215, 1.22, -1.215), (.268, 1.00, -1.07), (.280, .85, -.93)], [.120, .152, .130, .092], [.12, .155, .14, .10], [.105, .118, .116, .09], ["pelvis_hip_L", "thigh_L"], k=.12)
    mass(c, [(.17, 1.42, -.80), (.245, 1.16, -.66), n + V(-.010, .02, .0)], [.120, .138, .110], [.125, .150, .112], [.115, .125, .108], ["thigh_L"], k=.12)                                              # the front of the thigh, with the fold to the flank
    # a lion's loose skin: it hangs along the belly and runs as a fold from the flank to the knee
    mass(c, [(.0, 1.035, .06), (.0, 1.000, -.26), (.0, 1.020, -.52), (.0, 1.075, -.74)], [.13, .155, .15, .11], .060, [.070, .092, .092, .070], ["spine_003", "belly", "spine_001"], k=.12, n=16)
    mass(c, [(.150, 1.120, -.26), (.205, 1.085, -.44), (.250, 1.060, -.585), (.272, 1.010, -.640)], [.060, .058, .052, .046], [.085, .090, .085, .070], [.085, .100, .100, .070], ["belly", "spine_001", "thigh_L"], k=.11, n=18)
    # shank: calf high up and behind, a thin strong tendon to the point of the hock
    mass(c, [n + V(0, .06, .0), n * .68 + a * .32 + V(.006, 0, -.020), n * .32 + a * .68 + V(0, 0, -.010), a + V(0, .01, .014)], [.156, .162, .128, .102], [.156, .146, .112, .096], [.172, .200, .148, .098], ["lower_leg_L"], k=.07, n=22)
    mass(c, [n * .45 + a * .55 + V(-.004, .0, -.085), a + V(0, .075, -.060), a + V(0, .020, -.068)], [.044, .042, .054], .046, .048, ["lower_leg_L", "hind_foot_L"], k=.055, n=10)                    # the tendon and the hock's point
    # what one sees of the muscles from the side: the great one in front, the groove behind it, the long one behind that, the hollow before the tendon
    on = ["pelvis_hip_L", "thigh_L"]
    c.swell([V(.470, 1.34, -.86), V(.490, 1.16, -.80), V(.480, 1.00, -.72)], [.13, .15, .11], .020, on=on, n=8)
    c.swell([V(.420, 1.34, -1.17), V(.420, 1.14, -1.15), V(.405, .97, -1.06)], [.085, .095, .075], .016, on=on, n=8)
    c.crease([V(.435, 1.46, -1.08), V(.466, 1.32, -1.055), V(.464, 1.17, -1.040), V(.450, 1.03, -.985), V(.452, .90, -.900), V(.456, .80, -.830)], [.10, .13, .14, .13, .11, .08], .013, on=on, n=26)
    c.crease([V(.300, 1.44, -.58), V(.375, 1.28, -.575), V(.425, 1.12, -.560), V(.440, 1.00, -.560)], [.09, .11, .11, .08], .007, on=["spine_001", "thigh_L"], n=18)
    c.swell([V(.450, .78, -.92), V(.430, .69, -1.00)], [.075, .065], .012, on="lower_leg_L", n=5)
    c.crease([V(.400, .72, -1.115), V(.392, .63, -1.185), V(.372, .55, -1.235)], [.050, .055, .045], .010, on="lower_leg_L", n=12)
    c.swell([n + V(.004, .010, .095)], [.075], .014, on="lower_leg_L")                                                                                                                           # the kneecap
    mass(c, [a + V(0, .02, -.004), (a + g) / 2 + V(0, .0, .004), g + V(0, .060, .004)], [.104, .104, .118], [.104, .098, .098], [.106, .092, .086], ["hind_foot_L", "hind_foot_L"], k=.05, n=16)
    mass(c, [a + V(0, .035, -.072), a * .62 + g * .38 + V(0, 0, -.074), a * .25 + g * .75 + V(0, 0, -.062), g + V(0, .050, -.046)], [.036, .030, .034, .040], .030, .034, ["hind_foot_L", "hind_foot_L"], k=.035, n=20)          # the tendon runs on from the hock into the heel
    paw(c, g)
    P = [V(0, 1.555, -1.06)] + [V(0, *p) for p in TAILS]
    c.tube(P, [(0, .200, .135, .190), (.05, .160, .126, .172), (.11, .122, .110, .134), (.20, .092, .088, .096), (.36, .070, .069, .071), (.58, .057, .057, .057), (.80, .050, .050, .050), (.93, .040, .040, .040), (1, .018, .018, .018)], on=["pelvis"] + TAIL, k=.12, n=110)


def paw(c, g):
    """A lion's hind paw: broad and soft, four toes that stand close, the two in the middle ahead."""
    on = ["hind_foot_L", "r_toe_L"]
    c.add([g + V(0, .010, -.020), g + V(0, .020, .045)], [.116, .160], [.076, .092], [.078, .102], on=on, k=.07, n=6)
    for x, z, f, j in ((-.116, .112, .92, "r_toe_in_L"), (-.043, .162, 1.0, "r_toe_L"), (.045, .164, 1.0, "r_toe_L"), (.120, .114, .92, "r_toe_out_L")):
        c.add([g + V(x * .84, .020, .035), g + V(x * 1.10, .004, z * .84), g + V(x * 1.16, -.036, z + .044)], A([.058, .069, .060]) * f, A([.070, .082, .062]) * f, A([.062, .072, .066]) * f, on=["r_toe_L", j], k=.014, n=8)


def eagle(c):
    """Breast, shoulders, neck, front legs to the scales."""
    s, e, w, g = LEG_F
    # breast: the keel an eagle's flight muscles sit on, broad and full
    c.add([V(0, 1.86, .80), V(0, 1.66, 1.00), V(0, 1.42, 1.075), V(0, 1.18, 1.00), V(0, 1.03, .76)], [.18, .265, .285, .268, .200], [.12, .195, .200, .180, .150], [.20, .26, .28, .28, .24], on=["spine_006", "spine_006", "spine_005"], k=.18, n=30, up=(0, 0, 1))
    mass(c, [(.165, 1.50, .98), (.205, 1.24, .92), (.180, 1.04, .72)], [.150, .160, .130], .175, .20, ["spine_006", "spine_005"], k=.14)
    # neck: thick, upright, a slight bow to the front
    P = [V(0, 1.60, .72)] + [V(0, *p) for p in NECKS] + [V(0, 2.455, 1.27)]
    c.tube(P, [(0, .345, .27, .42), (.20, .368, .275, .410), (.40, .382, .270, .385), (.60, .345, .242, .340), (.80, .262, .206, .252), (1, .176, .160, .170)], on=["spine_006"] + NECK + ["head"], k=.14, n=70)
    # the shoulder blade with the wing's muscles over it, and the wing's own shoulder
    mass(c, [(.125, 1.72, .60), (.205, 1.60, .70), s + V(-.015, .06, .0)], [.105, .130, .135], [.17, .20, .17], [.17, .20, .19], ["shoulder_L"], k=.12)
    import gwing
    w0 = V(*gwing.S)                                                                                                       # the wing's own shoulder: a round muscle beside the spine, behind the rider
    c.add([w0 + V(-.10, -.055, .02), w0 + V(-.015, -.010, .0)], [.12, .095], [.095, .080], [.110, .090], on=[gwing.CARRIER], k=.10, n=6, up=(0, 1, 0))
    c.add([w0 + V(-.09, -.05, -.10), w0 + V(-.07, -.08, -.36)], [.085, .06], [.07, .05], [.08, .06], on=[gwing.CARRIER], k=.12, n=8, up=(0, 1, 0))
    # upper arm in feathers down over the elbow
    mass(c, [s + V(.005, .05, -.01), (s + e) / 2 + V(.012, .01, .015), e + V(.0, .015, .02), e * .72 + w * .28 + V(.004, 0, .004), e * .56 + w * .44], [.168, .168, .156, .138, .124], [.200, .186, .158, .138, .124], [.196, .182, .152, .140, .128], ["upper_arm_L", "forearm_L"], k=.09, n=22)
    # the scaled shank and the wrist
    mass(c, [e * .66 + w * .34, e * .35 + w * .65, w + V(0, .045, 0), w + V(0, -.02, .002), g + V(0, .055, -.012), g + V(0, .012, -.004)], [.124, .110, .100, .106, .104, .104], [.126, .112, .106, .112, .100, .086], [.132, .118, .116, .124, .108, .080], ["forearm_L", "forefoot_L", "f_toe_L"], k=.04, n=26)
    foot(c, g)


def foot(c, g):
    """The talon's soft part: a small palm, four toes with a knuckle at each joint and pads below."""
    c.add([g + V(0, .010, -.030), g + V(0, .002, .034)], [.100, .108], [.072, .062], [.094, .090], on="f_toe_L", k=.03, n=5)
    for name, _, _, f in TALONS:
        p0, p1, p2, tip = toe_points(name)
        d = unit((p2 - p0) * [1, 0, 1])
        J = [f"talon_{name}_{k}_L" for k in (1, 2, 3)]
        end = p2 + d * .034 + V(0, -.004, 0)
        n = 31
        T = np.linspace(0, 1, n)
        Q = curve([p0 - d * .02, p1, p2, end], n)
        a, b = (np.linalg.norm(Q - p, axis=1).argmin() / (n - 1) for p in (p1, p2 - d * .012))                               # slim between the joints, a knuckle on each
        r = along(T, [(0, .068, .062, .064), (a * .52, .056, .051, .058), (a * .80, .060, .058, .059), (a, .067, .069, .060), (a + (b - a) * .28, .060, .058, .058), (a + (b - a) * .55, .053, .048, .056), (b - (b - a) * .16, .056, .054, .057), (b, .061, .064, .059), (1, .047, .046, .050)]) * f
        c.add(Q, r[:, 0], r[:, 1], r[:, 2], on=["f_toe_L", *J], k=.018, n=0)
        out = p2 + d * .030 + V(0, .006, 0)
        c.add([out + d * .006, out + d * .024 + V(0, .002, 0)], [.0600 * f, .0570 * f], [.0610 * f, .0585 * f], [.0560 * f, .0520 * f], on=J[2], k=.007, n=5)              # the rolled cuff the claw comes out of
        for u in (a, b):                                                                                                     # the folds of skin before and behind a knuckle
            for s_, amp in ((-.105, .0050), (.105, .0050)):
                i = int(np.clip(u + s_, .02, .97) * (n - 1))
                w = unit(np.cross(V(0, 1, 0), d))
                R_ = r[i] * .97
                c.crease([Q[i] + w * R_[0] * np.sin(q) + V(0, 1, 0) * R_[1] * np.cos(q) for q in np.radians([-88, -58, -28, 0, 28, 58, 88])], .0085, amp, on=J[min(2, int(u * 3))], n=16)
        for t, a in ((.26, .010), (.62, .011), (.90, .008)):                                                                 # pads below, one between every two joints
            i = int(t * (n - 1))
            c.swell([Q[i] + V(0, -.042 * f, 0)], [.042 * f], a, on=J[min(2, int(t * 3))])


# the line of the mouth, on the skin: from the beak back to below the eye
MOUTH = [V(.066, 2.367, 1.596), V(.105, 2.369, 1.545), V(.121, 2.374, 1.500), V(.139, 2.383, 1.455)]


def head(c):
    """An eagle's: a long low skull, a hard brow over the eye, cheeks that run into the neck; the beak grows out of a cere of bare yellow skin."""
    on = "head"
    f = lambda P, r, u=None, d=None, k=.05, **kw: c.add([V(*p) for p in P], r, u, d, on=on, k=k, **kw)
    f([(0, 2.445, 1.20), (0, 2.462, 1.34), (0, 2.448, 1.47)], [.150, .152, .118], [.128, .122, .092], [.150, .148, .112], .09, n=12)                    # skull
    f([(0, 2.500, 1.30), (0, 2.512, 1.42), (0, 2.482, 1.545)], [.105, .098, .062], [.060, .046, .032], [.06, .06, .05], .05, n=10)                       # flat crown running down to the bill
    f([(.062, 2.352, 1.27), (.070, 2.345, 1.42), (.048, 2.365, 1.545)], [.088, .078, .050], [.085, .072, .050], [.075, .058, .040], .06, n=10)            # cheek and the corner of the mouth
    f([(0, 2.300, 1.26), (0, 2.302, 1.42), (0, 2.312, 1.53)], [.100, .072, .042], [.07, .05, .03], [.060, .036, .024], .05, n=8, )                        # throat
    f([(0, 2.436, 1.510), (0, 2.430, 1.560)], [.066, .040], [.062, .038], [.056, .036], .03, n=6)                                                          # cere
    # the brow: a hard ridge that hangs over the eye and falls toward the bill, 18 degrees: level it looks bored
    f([(.050, 2.452, 1.582), (.110, 2.469, 1.534), (.158, 2.4945, 1.464), (.162, 2.519, 1.385), (.146, 2.533, 1.290)], [.020, .031, .040, .032, .028], [.020, .024, .028, .028, .030], [.010, .012, .014, .016, .022], .024, n=22)
    c.cut([V(.150, 2.456, 1.512), V(.168, 2.460, 1.462), V(.180, 2.468, 1.410)], [.030, .040, .030], [.010, .012, .010], [.022, .027, .021], on=on, k=.016, n=8)                                # the socket
    c.swell([V(.120, 2.400, 1.500)], [.060], -.008, on=on)                                                                     # the hollow before the cheek
    c.crease(MOUTH, .012, .005, on=on, n=18)                                                                                                                # a bed for the lips, which belong to the beak
    f([EYE - EYE_LOOK * .012, EYE - EYE_LOOK * .006], .037, .037, .037, .022, n=3)                                                                          # the skin comes up to the eye all round; the lids are parts of their own


def ear(c):
    """Feathered ears: a stiff upright blade of short feathers, hollow to the front; the long feathers on them are plumage."""
    a, b, t = V(.118, 2.545, 1.335), V(.160, 2.670, 1.226), V(.196, 2.780, 1.118)
    c.add([a + V(-.01, -.03, .01), a * .5 + b * .5, b, t], [.052, .056, .034, .006], [.022, .013, .008, .004], [.024, .015, .009, .004], on=["head", "ear_L", "ear_tip_L"], k=.035, n=12, up=(.75, .45, .55))
    c.cut([a * .7 + b * .3 + V(.032, .012, .022), b + V(.018, .010, .014)], [.034, .024], [.012, .007], [.012, .007], on=["ear_L"], k=.014, n=6, up=(.75, .45, .55))


def body():
    r = rig(True)
    c = Clay(r)
    c.q = dict(seat_up=0)
    T = A(TRUNK, float)
    mid = (T[:, 1] + T[:, 2]) / 2
    c.add(np.c_[0 * mid, mid, T[:, 0]], T[:, 3], T[:, 1] - mid, mid - T[:, 2], on=S7, k=0, e=2.15, n=96)
    lion(c)
    eagle(c)
    head(c)
    ear(c)
    claws(c)
    eyes(c)
    lids(c)
    return c


# ------------------------------------------------------------------------------------------------------------------- stiff parts
def claws(c):
    for name, _, _, f in TALONS:
        p0, p1, p2, tip = toe_points(name)
        d = unit((p2 - p0) * [1, 0, 1])
        L, base = CLAW[name], p2 + d * .030 + V(0, .006, 0)
        up = V(0, 1, 0)
        way = [base - d * .02, base + d * L * .34 + up * .024, base + d * L * .68 - up * .006, base + d * L * .86 - up * .046, base + d * L * .90 - up * .070]
        c.horn(f"talon_{name}", way, [(0, .047 * f), (.18, .044 * f), (.45, .033 * f), (.75, .0175 * f), (1, .0018)], f"talon_{name}_3_L", 22, 14, kind="claw", flat=.80)
    g = LEG_H[3]
    for x, z, j in ((-.116, .112, "r_toe_in_L"), (-.043, .162, "r_toe_L"), (.045, .164, "r_toe_L"), (.120, .114, "r_toe_out_L")):                  # a cat's, almost sheathed
        b = g + V(x * 1.16, -.026, z + .062)
        c.horn("claw", [b - V(0, 0, .02), b + V(0, .006, .030), b + V(0, -.016, .062), b + V(0, -.046, .074)], [(0, .016), (.4, .013), (1, .0015)], j, 12, 10, kind="claw", flat=.6)


def eyes(c, r=EYE_R):
    m, n = 14, 20
    u, w = np.linspace(0, np.pi, m)[1:-1], np.arange(n) / n * 2 * np.pi
    P = [V(0, 1, 0)] + [V(np.sin(a) * np.cos(b), np.cos(a), np.sin(a) * np.sin(b)) for a in u for b in w] + [V(0, -1, 0)]
    F = [(0, 1 + (j + 1) % n, 1 + j) for j in range(n)]
    for i in range(m - 3):
        F += [f for j in range(n) for f in ((1 + i * n + j, 1 + i * n + (j + 1) % n, 1 + (i + 1) * n + j), (1 + i * n + (j + 1) % n, 1 + (i + 1) * n + (j + 1) % n, 1 + (i + 1) * n + j))]
    b = 1 + (m - 3) * n
    F += [(b + j, b + (j + 1) % n, len(P) - 1) for j in range(n)]
    c.part("eye", A(P) * r + EYE, F, "eye_L", "eye", True)


def lids(c, r=EYE_R):
    """Two shells round the ball that meet in the corners of the eye, each with a thick soft rim: they turn over the ball when it blinks (clips.LIDS)."""
    K = LID_LINE
    out = unit(EYE_LOOK - K * (EYE_LOOK @ K))
    up = np.cross(K, out)
    up = up * np.sign(up[1])
    n = 17
    th = np.linspace(.10, np.pi - .10, n)
    #        degrees beyond the rim, radius in the ball's
    rows = [(2.5, 1.015), (0, 1.05), (.5, 1.11), (4, 1.15), (11, 1.155), (24, 1.12), (48, 1.08), (85, 1.04)]
    for name, edge, s in (("lid_up_L", LID_OPEN[0], 1), ("lid_low_L", LID_OPEN[1], -1)):
        P = []
        for more, f in rows:
            for t in th:
                arch = np.sin(t) ** .5                                          # the opening is an almond, its corners sharp
                a = np.radians((edge * arch + more) * 1.)
                k = 1 + (f - 1) * (.45 + .55 * np.sin(t))
                P.append(EYE + r * k * (np.cos(t) * -K + np.sin(t) * (np.cos(a) * out + s * np.sin(a) * up)))
        F = []
        for i in range(len(rows) - 1):
            for j in range(n - 1):
                a, b, d, e = i * n + j, i * n + j + 1, (i + 1) * n + j, (i + 1) * n + j + 1
                F += [(a, b, d), (b, e, d)]
        P, F = A(P), np.array(F)
        m = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        if ((P[F].mean(1) - EYE) * m).sum() < 0:
            F = F[:, ::-1]
        c.part("lid", P, F, name, "lid", True)


BEAK = ([V(0, 2.414, 1.535), V(0, 2.416, 1.590), V(0, 2.405, 1.640), V(0, 2.382, 1.681), V(0, 2.350, 1.706), V(0, 2.316, 1.713), V(0, 2.288, 1.705)], [V(0, 2.338, 1.500), V(0, 2.334, 1.570), V(0, 2.332, 1.622), V(0, 2.337, 1.660)])      # the middle lines of its halves


def beak(which):
    """'up' or 'low': one half of the beak as clay of its own."""
    c = Clay(rig(True))
    if which == "up":
        #  deep where it leaves the cere, its ridge level for a hand's breadth, then over in a short strong hook
        c.tube(BEAK[0], [(0, .062, .060, .050), (.24, .055, .054, .052), (.46, .045, .046, .052), (.64, .033, .037, .045), (.80, .021, .025, .031), (.93, .010, .013, .015), (1, .003, .004, .004)], on="head", k=0, n=40, e=2.2)
        c.add([V(.036, 2.372, 1.540), V(.033, 2.368, 1.612), V(.020, 2.354, 1.664)], [.022, .020, .013], [.022, .022, .016], [.010, .011, .012], on="head", k=.02, n=14)                             # the cutting edge
        c.swell([V(.050, 2.430, 1.608), V(.054, 2.420, 1.588)], .020, .0040, on="head", n=5)                                     # the nostril: a slanting oval with a raised edge
        c.add([V(.052, 2.376, 1.612), *[p + V(-.004, .0070, 0) for p in MOUTH], MOUTH[-1] + V(.002, .0005, -.010)], [.010, .011, .011, .010, .009, .006], [.0085, .0085, .0080, .0075, .0070, .005], [.0072, .0072, .0068, .0064, .0060, .005], on="head", k=.010, n=26)     # the yellow lip runs on back to the corner of the mouth
    else:
        c.tube(BEAK[1], [(0, .056, .030, .032), (.4, .045, .028, .029), (.75, .030, .022, .022), (1, .010, .010, .009)], on="jaw", k=0, n=24, e=2.2)
        c.add([V(.048, 2.356, 1.606), *[p + V(-.004, -.0070, 0) for p in MOUTH], MOUTH[-1] + V(.002, -.0005, -.010)], [.010, .011, .011, .010, .009, .006], [.0072, .0072, .0068, .0064, .0060, .005], [.0085, .0085, .0080, .0075, .0070, .005], on="jaw", k=.010, n=26)
    return c
