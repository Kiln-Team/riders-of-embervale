# SPDX-License-Identifier: MIT
"""Taming: a horse with somebody on its bare back for the first time.

Every throw starts and ends in one pose, the gather: the bottom of the crouch, where the horse has come down from one throw and pushes off into the next. All four hooves are
down, nothing moves for that instant, and ears, mane and tail pass through it the same way in every clip. So the throws can follow each other in any order without a seam.

  buck_in      from standing into the gather
  buck         straight: up off the forehand, down on it, both hind legs out behind             throws the rider forward
  buck_left    the back bends like a bow and the top of it tips to the horse's left             throws the rider to the left
  buck_right   the other way round                                                              throws the rider to the right
  buck_up      a short stiff rear, dropped on straight forelegs                                 throws the rider back
  buck_hop     all four at once off stiff legs, the back humped: what a horse still has left     up, and down hard
  buck_set     the gather, held and breathing (a loop), for when the next throw is not known yet
  buck_won     out of the gather: it stands, blows, shakes its head, and lets it sink

The horse stays on its spot. AIR says when no hoof is on the ground: then the game may turn or move it."""
import math

import numpy as np

import follow
import rig as R
from act import KEYS, Act
from rig import bump, smooth

TAU = 2 * math.pi
THROWS = ("buck", "buck_left", "buck_right", "buck_up", "buck_hop")
NAMES = ("buck_in", *THROWS, "buck_set", "buck_won")
SECONDS = dict(buck=1.0, buck_left=1.05, buck_right=1.05, buck_up=1.10, buck_hop=.80)
AIR = dict(buck=(.215, .385), buck_left=(.225, .395), buck_right=(.225, .395), buck_hop=(.190, .515))        # seconds from, to
# the gather: the trunk, and where the hooves stand (forward, against where they stand at rest)
GATHER = dict(y=-.165, z=-.010, pitch=3.0, loin=22.0, chest=-8.0, neck=-46.0, crest=22.0, head=-15.0)
FEET = dict(lf=.040, rf=-.040, lh=.370, rh=.490)
EARS, FLAT = 135.0, 27.0                                       # laid back, and turned in so that they lie along the neck instead of standing out
HAIR = ("tail_002", "tail_003", "tail_004", "tail_005")
JOIN = .16                                                    # seconds on either side of the gather over which the hair comes together


class Soft:
    """A curve softened over `w` seconds, less and less towards both ends, so that it still begins and ends exactly in the gather."""

    def __init__(self, curve, T, w=.045):
        self.c, self.T, self.w = curve, T, w

    def __call__(self, t):
        w = min(self.w, .5 * t, .5 * (self.T - t))
        return self.c(t) if w <= 0 else sum(k * self.c(t + (i - 2) * w / 2) for i, k in enumerate((1, 4, 6, 4, 1))) / 16


def held(*keys, **more):
    """Trunk keys that begin and end in the gather: {field: [(t, v), ...]} without the ends -> with them. keys = (seconds,)."""
    T, = keys
    out = {}
    for k in {*GATHER, *more}:
        g = GATHER.get(k, 0.0)
        out[k] = [(0, g), *more.get(k, ()), (T, g)]
    return out


def on_ground(k, T, p):
    return {"z": [(0, FEET[k])], "load": [(0, p + 9), (T, p + 9)]}


def flown(k, T, p, a, b, c, d, heel=40.0, hard=20.0, late=.16, up=.0, **more):
    """A leg that leaves the ground from a to b and comes down from c to d; `hard`: how far the pastern gives as it lands; `late`: how long it takes to come back; `up`: how the toe is lifted clear."""
    return {"z": [(0, FEET[k])], "free": [(a, 0), (b, 1), (c, 1), (d, 0), (d + .05, -.6)], "y": [(a, 0), (b, up), (c, up * .6), (d, 0)], "pitch": [(max(a - .11, 0), 0), (a, heel), (b, heel * .5), (c, 0)],
            "load": [(0, p + 9), (max(a - .07, .01), p + 11), (a, p - 20), (d, p - 12), (d + .06, p + hard), (min(d + late, T - .01), p + 7), (T, p + 9)], **more}


def mirrored(rig, frames):
    """The same on the other side."""
    F = np.diag([-1.0, 1, 1, 1])
    return [{rig.flip(j): F @ M @ F for j, M in f.items()} for f in frames]


# ------------------------------------------------------------------------------------------------------------------------------------- the throws
def straight(rig, p):
    """Forehand up off the hind legs that stand far under it, down on the forelegs with the head between the knees; the croup goes over and both hind legs shoot out."""
    T, HIT = SECONDS["buck"], .56
    keys = held(T, y=[(.05, -.180), (.20, .000), (.34, .185), (.43, .130), (HIT, .165), (.70, .075), (.86, -.125), (.94, -.200)],
                z=[(.18, .04), (.40, .07), (HIT, .115), (.72, .06), (.88, -.02)],
                pitch=[(.05, 4), (.195, 19), (.42, -15), (HIT, -33), (.66, -29), (.85, -1), (.93, 5)],
                loin=[(.05, 23), (.18, 7), (.31, 23), (.43, 17), (HIT, -17), (.72, 13), (.91, 26)], chest=[(.18, 7), (.33, -10), (HIT, -3), (.86, -9)],
                neck=[(.05, -47), (.23, -34), (.35, -43), (.53, -80), (.64, -83), (.84, -44), (.94, -51)], crest=[(.2, 12), (.5, 27), (.62, 27), (.84, 20)], head=[(.17, -20), (.36, -8), (.52, 3), (.66, -3), (.86, -20)],
                neck_yaw=[(.30, 3), (HIT, 6), (.85, 1)], roll=[(HIT, -1.5), (.85, 0)])
    fore = lambda k, d: flown(k, T, p[k], .085 + d, .165 + d, .325 + d, .385 + d, hard=26, r=[(0, 0), (.06, 0), (.21, 1.9), (.30, 1.0), (.38 + d, .05), (.42, 0)], curl=[(.08, 0), (.21 + d, 60), (.29, 34), (.38 + d, 0)],
                              fy=[(.08, .06), (.21 + d, .44), (.30, .32), (.385 + d, .02)], fz=[(.08, .0), (.21 + d, .06), (.30, .26), (.385 + d, .20)], blade=[(0, 0), (.08, 0), (.24, 12), (.385, 9), (HIT, -9), (.85, -2), (T, 0)])
    hind = lambda k, d: flown(k, T, p[k], .175 + d, .255 + d, .765 + d, .845 + d, heel=44, hard=20, late=.11, up=.16, curl=[(.17, 0), (.31, 42), (.43, 40), (HIT, -6), (.68, 34), (.80, 12), (.845, 0)], tuck=[(.45, 0), (HIT, 28), (.68, 0)],
                              fy=[(.17, .10), (.30, .44), (.43, .66), (HIT + d, .74), (.67, .68), (.77, .36), (.845, .08)], fz=[(.17, -.10), (.30, -.10), (.43, .20), (HIT + d, -.86), (.67, -.12), (.77, .16), (.845, .12)])
    return dict(T=T, trunk=keys, hoof=dict(lf=fore("lf", .012), rf=fore("rf", 0), lh=hind("lh", 0), rh=hind("rh", .014)), jaw=((.03, .12, .30, .45, 9),),
                tail=lambda t: 6 + 8 * bump(t, .60, .72, .76, .92), swish=lambda t: 8 * R.bump(t, .3, .5, .55, .8),
                steps=[("rf", .385, 1.0), ("lf", .397, 1.0), ("lh", .845, .9), ("rh", .859, .9)],
                moments=[dict(kind="snort", at=.06, strength=.8), dict(kind="hit", at=HIT, strength=1.0), dict(kind="grunt", at=.40, strength=.8)])


def bowed(rig, p):
    """To the left: it goes up as before, and in the air the barrel slides out to the right from under the rider while head and croup come round to the left, and the back tips."""
    T, HIT = SECONDS["buck_left"], .56
    keys = held(T, y=[(.05, -.180), (.21, .005), (.33, .145), (.43, .075), (HIT, .110), (.72, .045), (.90, -.130), (.985, -.200)],
                z=[(.18, .04), (.40, .06), (HIT, .070), (.74, .04), (.92, -.02)], x=[(.12, .030), (.34, -.075), (.53, -.175), (.72, -.115), (.92, .020)],
                pitch=[(.05, 4), (.20, 16), (.42, -9), (HIT, -22), (.70, -17), (.90, 0), (.98, 5)], roll=[(.12, 5.0), (.36, -17), (.54, -29), (.74, -15), (.93, 4.0)],
                yaw=[(.12, -5), (.36, 9), (.55, 15), (.76, 7), (.94, -2)],
                loin=[(.05, 23), (.18, 7), (.31, 22), (.44, 17), (HIT, -8), (.74, 13), (.94, 26)], loin_yaw=[(.14, 7), (.40, -21), (.56, -31), (.76, -12), (.93, 2)], loin_roll=[(.36, -7), (.56, -14), (.80, 0)],
                chest=[(.18, 6), (.38, -10), (.88, -9)], chest_yaw=[(.13, -3), (.42, 12), (.56, 16), (.80, 3)],
                neck=[(.05, -47), (.23, -33), (.36, -41), (.54, -66), (.66, -64), (.88, -42), (.98, -52)], crest=[(.2, 13), (.5, 25), (.66, 24)], neck_yaw=[(.13, -8), (.35, 30), (.54, 50), (.72, 28), (.92, -5)],
                neck_roll=[(.36, -7), (.56, -12), (.84, 0)], head=[(.17, -20), (.38, -9), (.53, 0), (.68, -6), (.88, -20)], head_yaw=[(.12, -3), (.31, 15), (.50, 18), (.70, 5), (.86, -2)], head_roll=[(.34, 11), (.54, 16), (.80, 0)])
    fore = lambda k, d: flown(k, T, p[k], .085 + d, .170 + d, .33 + d, .390 + d, hard=26, r=[(0, 0), (.06, 0), (.22, 1.9), (.31, 1.0), (.39 + d, .05), (.43, 0)], curl=[(.08, 0), (.22 + d, 60), (.30, 34), (.39 + d, 0)],
                              fy=[(.08, .06), (.22 + d, .44), (.31, .32), (.390 + d, .02)], fz=[(.08, .0), (.22 + d, .06), (.31, .24), (.390 + d, .16)], blade=[(0, 0), (.08, 0), (.24, 12), (.390, 8), (HIT, -8), (.90, -2), (T, 0)])
    # the near hind leg (the inside of the bow) folds, the off one goes out furthest
    hind = lambda k, d, out, side: flown(k, T, p[k], .185 + d, .265 + d, .795 + d, .885 + d, heel=44, hard=20, late=.11, up=.16, curl=[(.18, 0), (.32, 44), (.44, 42), (HIT + d, -4 if out > .6 else 14), (.70, 36), (.83, 12), (.885, 0)], tuck=[(.45, 0), (HIT + d, 26), (.70, 0)],
                                         fx=[(.20, 0), (.40, side * .4), (HIT + d, side), (.80, 0)], fy=[(.18, .10), (.31, .44), (.44, .62), (HIT + d, .74), (.69, .62), (.81, .32), (.885, .07)],
                                         fz=[(.18, -.10), (.31, -.10), (.44, .16), (HIT + d, -out), (.69, -.10), (.81, .16), (.885, .12)])
    return dict(T=T, trunk=keys, hoof=dict(lf=fore("lf", .014), rf=fore("rf", 0), lh=hind("lh", .020, .55, .16), rh=hind("rh", 0, .88, .28)), jaw=((.03, .12, .32, .48, 10),),
                tail=lambda t: 6 + 8 * bump(t, .60, .72, .78, .95), swish=lambda t: 20 * bump(t, .22, .46, .54, .84),
                steps=[("rf", .390, 1.0), ("lf", .404, 1.0), ("rh", .885, .9), ("lh", .905, .9)],
                moments=[dict(kind="snort", at=.06, strength=.8), dict(kind="hit", at=HIT, strength=.9), dict(kind="grunt", at=.41, strength=.8)])


def reared(rig, p):
    """The forehand goes up off planted hind legs, hangs, strikes out, and is dropped on two stiff forelegs."""
    T, HIT = SECONDS["buck_up"], .70
    keys = held(T, pitch=[(.05, 2), (.24, 23), (.42, 38), (.52, 35), (HIT - .01, 3), (HIT + .12, -5), (.94, 4.0), (1.03, 3.6)],
                loin=[(.10, 21), (.36, 11), (.56, 13), (HIT, 16), (.92, 24)], chest=[(.06, -8), (.28, 6), (.52, 1), (HIT + .10, -11), (.95, -8)],
                neck=[(.24, -5), (.40, -13), (.54, -16), (HIT - .06, -14), (HIT + .20, -52), (1.0, -48)], crest=[(.18, 9), (.42, 17), (HIT - .06, 14), (HIT + .20, 23)], head=[(.16, -8), (.40, -24), (.56, -20), (HIT - .04, -13), (HIT + .20, -9), (1.0, -15)],
                neck_yaw=[(.30, -7), (.52, 6), (.78, 0)], roll=[(.34, -2.2), (.56, 1.6), (.78, 0)])
    # this one hangs from the hips, not from the middle of the back; the ends are set so that they meet the gather (see `hips`)
    keys["hy"] = [(0, None), (.10, -.215), (.40, -.125), (.58, -.135), (HIT, -.120), (HIT + .12, -.190), (.95, -.235), (T, None)]
    keys["hz"] = [(0, None), (.24, .13), (.44, .12), (HIT, .12), (.95, .10), (T, None)]
    del keys["y"], keys["z"]
    fore = lambda k, d, w: flown(k, T, p[k], .075 + d, .17 + d, .635 + d, HIT + d, hard=32, late=.26, r=[(0, 0), (.05, 0), (.22, 1.9), (.40, 1.8), (.55, 1.3), (.66, .05), (HIT + .03, 0)], curl=[(.08, 0), (.22, 62), (.33 + w, 58), (.43 + w, 12), (.53 + w, 48), (.66, 2), (HIT, 0)],
                                 fy=[(.08, .06), (.22 + d, .58), (.33 + w, .66), (.43 + w, .66), (.53 + w, .56), (.62, .20), (HIT + d, .01)], fz=[(.08, .0), (.22 + d, .02), (.33 + w, .10), (.43 + w, .50), (.53 + w, .18), (.62, .26), (HIT + d, .12)],
                                 blade=[(0, 0), (.07, 0), (.28, 9), (.43 + w, 17), (.60, 9), (HIT, 7), (HIT + .12, -3), (T, 0)])
    hind = lambda k: {"z": [(0, FEET[k])], "load": [(0, p[k] + 9), (.12, p[k] + 15), (.42, p[k] + 18), (.60, p[k] + 11), (HIT + .02, p[k] - 2), (.92, p[k] + 9), (T, p[k] + 9)]}
    return dict(T=T, trunk=keys, hoof=dict(lf=fore("lf", 0, .03), rf=fore("rf", .018, -.03), lh=hind("lh"), rh=hind("rh")), jaw=((.10, .24, .46, .62, 12),),
                tail=lambda t: 5 + 6 * bump(t, .1, .4, .5, .8), swish=lambda t: -9 * bump(t, .25, .5, .6, .95),
                steps=[("lf", HIT, 1.0), ("rf", HIT + .018, 1.0)], moments=[dict(kind="whinny", at=.12, strength=.7), dict(kind="hit", at=HIT, strength=.8), dict(kind="grunt", at=HIT + .02, strength=1.0)])


def hopped(rig, p):
    """Straight up off four stiff legs with the back humped like a cat's, and straight down on them."""
    T = SECONDS["buck_hop"]
    keys = held(T, y=[(.045, -.182), (.17, .030), (.35, .200), (.52, .025), (.585, -.090), (.70, -.205)], z=[(.2, .02), (.5, .02)],
                pitch=[(.05, 4.0), (.17, 6.0), (.35, -1), (.52, -6), (.64, -1), (.73, 5)], loin=[(.05, 23), (.15, 15), (.34, 32), (.52, 26), (.62, 20), (.72, 25)], chest=[(.16, -3), (.35, -17), (.55, -13)],
                neck=[(.17, -28), (.35, -58), (.52, -62), (.64, -42), (.73, -50)], crest=[(.18, 16), (.37, 27), (.54, 25)], head=[(.16, -18), (.36, -10), (.55, -4), (.69, -18)], roll=[(.3, 2.5), (.56, -1)], neck_yaw=[(.3, -9), (.6, 0)], loin_yaw=[(.34, 5), (.6, 0)])
    leg = lambda k, a, d, z: flown(k, T, p[k], a, a + .07, d - .055, d, heel=34, hard=28, late=.18, up=.06, r=[(0, 0), (.1, 0), (.30, .7), (.48, .1), (.54, 0)], curl=[(a, 0), (.33, 18), (d, 0)],
                                   fx=[(a, 0), (.34, .05 if k[0] == "l" else -.05), (d, 0)], fy=[(a, .0), (.34, .14), (d, .0)], fz=[(a, z[0]), (.34, z[1]), (d, z[2])], blade=[(0, 0), (.3, 6 if k[1] == "f" else 0), (d, 4 if k[1] == "f" else 0), (T, 0)])
    return dict(T=T, trunk=keys, hoof=dict(lf=leg("lf", .130, .522, (.02, .10, .06)), rf=leg("rf", .122, .514, (-.02, .04, .00)), lh=leg("lh", .132, .534, (.10, .06, .10)), rh=leg("rh", .140, .544, (.18, .14, .18))), jaw=(),
                tail=lambda t: 5 + 8 * bump(t, .15, .35, .45, .7), swish=None,
                steps=[("rf", .514, 1.0), ("lf", .522, 1.0), ("lh", .534, .9), ("rh", .544, .9)], moments=[dict(kind="snort", at=.05, strength=.6), dict(kind="grunt", at=.53, strength=1.0)])


def hips(rig):
    """Where the hips are in the gather: hy, hz of act.Act."""
    b = R.Trunk(**GATHER)
    _, fr = R.pose_trunk(rig, b)
    hip = np.array([0, 1.89, -.604])
    return R.at(fr["loin"], hip) - hip


def pinned(jaws, more=None):
    """Ears flat back all through, the mouth open where it squeals."""
    def extra(t, b):
        b.ear_l += EARS
        b.ear_r += EARS
        b.ear_l_yaw += FLAT
        b.ear_r_yaw += FLAT
        for a, c, d, e, deg in jaws:
            b.jaw += deg * bump(t, a, c, d, e)
        if more:
            more(t, b)
    return extra


def throws(rig, cl):
    """{name: Clip}: all of them, because their hair meets in the same place."""
    p = {k: leg.pastern for k, leg in rig.legs.items()}
    spec = dict(buck=straight(rig, p), buck_left=bowed(rig, p), buck_up=reared(rig, p), buck_hop=hopped(rig, p))
    h = hips(rig)
    out = {}
    for name, s in spec.items():
        for f, i in (("hy", 1), ("hz", 2)):
            if f in s["trunk"]:
                s["trunk"][f] = [(t, float(h[i]) if v is None else v) for t, v in s["trunk"][f]]
        a = Act(rig, s["T"], s["trunk"], s["hoof"], pinned(s["jaw"]), soft=0.0, clear=True)
        a.trunk = {k: Soft(c, s["T"]) for k, c in a.trunk.items()}
        a.hip = {k: Soft(c, s["T"]) for k, c in a.hip.items()}
        style = follow.Style(tail=s["tail"], swish=s["swish"], loose=.7, stiff=1.6, droop=.8)
        c = cl.act_clip(rig, name, a, True, style, steps=s["steps"], moments=s["moments"])
        c.loop = False
        calm(rig, c)
        out[name] = c
    L = out["buck_left"]
    c = cl.Clip("buck_right", mirrored(rig, L.frames), False, L.info, steps=[dict(q, foot=dict(l="r", r="l")[q["foot"][0]] + q["foot"][1], pos=q["pos"] * [-1, 1, 1]) for q in L.steps], moments=L.moments)
    out["buck_right"] = c
    together(rig, [out[n] for n in THROWS], cl.FPS)
    return out


# ------------------------------------------------------------------------------------------------------------------------------------- one seam for the hair
def calm(rig, clip, sigma=1.7):
    """Thrown about so hard, the tail bounces between the buttocks and its own stiffness from one picture to the next. Its way against the dock is evened out over some pictures (sigma)."""
    n = len(clip.frames) - 1                                    # the last picture is the first
    k = np.exp(-.5 * (np.arange(-6, 7) / sigma) ** 2)
    k /= k.sum()
    for j in HAIR:
        rel = [np.linalg.inv(f["tail_001"]) @ f[j] for f in clip.frames[:n]]
        at = np.array([R.at(m, rig.p[j]) for m in rel])
        turn = [R.quat(m[:3, :3]) for m in rel]
        for i in range(1, n):
            turn[i] = turn[i] if turn[i] @ turn[i - 1] >= 0 else -turn[i]
        for i in range(n):
            near = [(i + q) % n for q in range(-6, 7)]
            q = sum(w * (turn[m] if turn[m] @ turn[i] >= 0 else -turn[m]) for w, m in zip(k, near))
            M = np.eye(4)
            M[:3, :3] = R.mat(q / np.linalg.norm(q))
            M[:3, 3] = k @ at[near] - M[:3, :3] @ rig.p[j]
            clip.frames[i][j] = clip.frames[i]["tail_001"] @ M
        clip.frames[n][j] = clip.frames[0][j]


def parents():
    """What each part that follows is measured against."""
    out = {j: "tail_001" for j in HAIR}
    out.update({f"mane_top_0{i}": f"mane_base_0{i}" for i in range(1, 7)})
    out.update({j: "spine_004" for j in ("stirrup_l", "stirrup_r")})
    out.update({j: "spine_006" for j in ("skirt_fl", "skirt_fr")})
    out.update({j: "spine_002" for j in ("skirt_rl", "skirt_rr")})
    return out


def together(rig, clips, fps):
    """Around the gather the hair of all throws goes the same way: the mean of them, as each would go if it came again and again."""
    k = round(JOIN * fps)
    for j, par in parents().items():
        rel = [[np.linalg.inv(f[par]) @ f[j] for f in c.frames] for c in clips]
        for side in (0, 1):
            pick = (lambda r, i: r[i]) if side == 0 else (lambda r, i: r[len(r) - 1 - i])
            for i in range(k + 1):
                m = pick(rel[0], i)
                for n, r in enumerate(rel[1:], 2):
                    m = R.mix(m, pick(r, i), 1 / n, rig.p[j])
                w = 1 - smooth(i / k)
                for c, r in zip(clips, rel):
                    f = c.frames[i if side == 0 else len(c.frames) - 1 - i]
                    f[j] = f[par] @ R.mix(pick(r, i), m, w, rig.p[j])


def onto(rig, clip, frame, fps, first=False, seconds=JOIN):
    """The hair of a clip that ends (or begins) in the gather comes to where the throws have it."""
    k = round(seconds * fps)
    for j, par in parents().items():
        m = np.linalg.inv(frame[par]) @ frame[j]
        for i in range(k + 1):
            f = clip.frames[i if first else len(clip.frames) - 1 - i]
            f[j] = f[par] @ R.mix(np.linalg.inv(f[par]) @ f[j], m, 1 - smooth(i / k), rig.p[j])


# ------------------------------------------------------------------------------------------------------------------------------------- into it and out of it
def begin(rig, cl, home, stand):
    """It feels the weight: the head comes up, the ears go back, the hind legs step under one after the other, and the back humps."""
    T = .72
    p = {k: leg.pastern for k, leg in rig.legs.items()}
    keys = {k: [(0, a), *m, (T, GATHER.get(k, 0.0))] for k, a, m in (
        ("y", stand, [(.16, stand + .004), (.45, -.115)]), ("z", 0, [(.2, .008), (.5, -.02)]), ("pitch", 0, [(.18, 1.0), (.45, -1.0)]), ("loin", 0, [(.2, 2), (.5, 13)]), ("chest", 0, [(.18, 2)]),
        ("neck", -2, [(.17, 9), (.46, -15)]), ("crest", 0, [(.2, 7)]), ("head", 0, [(.13, 6), (.40, -12)]), ("neck_yaw", 0, [(.2, 7), (.5, 2)]))}

    def under(k, a, b):
        c = {"z": [(a, home[k]), (b, FEET[k])], "y": [(a, 0), (a + (b - a) * .45, .085), (b, 0)], "pitch": [(a - .08, 0), (a + .03, 32), (a + (b - a) * .6, 22), (b, 0)],
             "load": [(0, p[k]), (a - .05, p[k] + 3), (a + .02, p[k] - 14), (b - .02, p[k] - 8), (b + .08, p[k] + 12), (T, p[k] + 9)]}
        return c
    a = Act(rig, T, keys, dict(lf=under("lf", .30, .47), rf=under("rf", .40, .56), lh=under("lh", .10, .32), rh=under("rh", .24, .48)),
            lambda t, b: [setattr(b, k, v * smooth(t, *w)) for k, v, w in (("ear_l", EARS, (.04, .22)), ("ear_r", EARS, (.07, .25)), ("ear_l_yaw", FLAT, (.04, .22)), ("ear_r_yaw", FLAT, (.07, .25)))], soft=0.0)
    c = cl.act_clip(rig, "buck_in", a, False, follow.Style(tail=lambda t: 6 * smooth(t, 0, .5), loose=.7, stiff=1.6, droop=.8), steps=[("lh", .32, .3), ("lf", .47, .3), ("rh", .48, .35), ("rf", .56, .3)],
                    moments=[dict(kind="snort", at=.10, strength=.9)])
    return c


def gathered(rig, cl):
    """Held: quick hard breaths, the head working against the rein, weight going from side to side."""
    T = 1.2
    p = {k: leg.pastern for k, leg in rig.legs.items()}

    def live(t, b):
        s = math.sin(TAU * t / .6)
        b.y += .008 * s
        b.chest += 1.2 * s
        b.neck += 2.2 * math.sin(TAU * t / .6 + .6) - 2.2 * math.sin(.6)
        b.head += 2.5 * math.sin(TAU * t / .6 + 1.2) - 2.5 * math.sin(1.2)
        b.breath = 1.6 * s
        b.x += .018 * math.sin(TAU * t / T)
        b.loin_roll += 2.4 * math.sin(TAU * t / T)
        b.neck_yaw += 5 * math.sin(TAU * t / T)
    a = Act(rig, T, {k: [(0, v)] for k, v in GATHER.items()}, {k: on_ground(k, T, p[k]) for k in KEYS}, pinned((), live), soft=0.0)
    return cl.act_clip(rig, "buck_set", a, True, follow.Style(tail=8, swish=lambda t: 9 * math.sin(TAU * t / T), loose=.7, stiff=1.6, droop=.8), moments=[dict(kind="exhale", at=round(.15 + .6 * i, 2), strength=.8) for i in range(2)])


def won(rig, cl, home, stand, end):
    """It is over: the back lets go, it comes up on braced legs, blows, shakes its head, chews, and the head sinks. Ends as `idle_winded` begins (`end`: its first trunk)."""
    T = 4.2
    p = {k: leg.pastern for k, leg in rig.legs.items()}
    keys = {k: [(0, GATHER.get(k, 0.0)), *m, (T, a)] for k, a, m in (
        ("y", end.y, [(.38, stand + .010), (.62, stand - .012), (1.0, stand)]), ("z", end.z, [(.4, .012), (.9, 0)]), ("pitch", end.pitch, [(.32, -1.6), (.62, .8), (1.0, 0)]),
        ("loin", end.loin, [(.45, -1), (.8, 1.5), (1.2, 0)]), ("chest", end.chest, [(.4, 2), (.9, 0)]),
        ("neck", end.neck, [(.42, 9), (.95, 3), (1.40, -3), (1.72, -8), (2.20, -16), (2.95, -68), (3.35, -64)]), ("crest", end.crest, [(.5, 6), (1.5, 3), (2.1, 4), (2.95, -6), (3.35, -6)]),
        ("head", end.head, [(.36, 6), (.8, -3), (1.36, -4), (1.62, 3), (2.2, 0), (2.95, 21), (3.35, 17)]))}
    # two hind steps back to where it stands, and the forelegs a little apart
    def back(k, a, b):
        return {"z": [(a, FEET[k]), (b, home[k])], "y": [(a, 0), (a + (b - a) * .42, .08), (b, 0)], "pitch": [(a - .08, 0), (a + .04, 30), (a + (b - a) * .6, 22), (b, 0)],
                "load": [(0, p[k] + 9), (a - .06, p[k] + 3), (a + .02, p[k] - 14), (b - .02, p[k] - 8), (b + .09, p[k] + 8), (b + .30, p[k])]}

    def live(t, b):
        wake = 1 - smooth(t, .15, .9)
        ears = EARS * wake
        b.ear_l += ears + 10 * smooth(t, 2.4, 3.4) + (end.ear_l - 10) * smooth(t, 3.2, T)
        b.ear_r += ears + 10 * smooth(t, 2.6, 3.6) + (end.ear_r - 10) * smooth(t, 3.2, T)
        b.ear_l_yaw += end.ear_l_yaw * smooth(t, 2.4, T) + FLAT * wake
        b.ear_r_yaw += end.ear_r_yaw * smooth(t, 2.4, T) + FLAT * wake
        w = smooth(t, .4, 1.0) * (1 - smooth(t, 3.6, T))                       # deep breaths, twice as quick at first
        s = math.sin(TAU * (t / .8 - .25))
        cl.breathe(b, s * w * 1.0, 2.6)
        q = bump(t, 1.42, 1.62, 1.98, 2.36)                                    # the shake: from the poll down the neck
        f = TAU * 4.1 * (t - 1.42)
        b.head_roll += 21 * q * math.sin(f)
        b.neck_roll += 15 * q * math.sin(f - .9)
        b.head_yaw += 5 * q * math.sin(f + .6)
        b.ear_l_yaw += 26 * q * math.sin(f - 1.6)
        b.ear_r_yaw -= 26 * q * math.sin(f - 1.6)
        b.jaw += 3.5 * bump(t, .55, .62, .8, 1.0) + 4.5 * bump(t, 2.4, 2.7, 3.5, 3.9) * max(0.0, math.sin(TAU * t / .5)) + end.jaw * smooth(t, 3.8, T)
        b.breath += end.breath * smooth(t, 3.6, T)
    a = Act(rig, T, keys, dict(lf=back("lf", .62, .84), rf=back("rf", .80, 1.00), lh=back("lh", .46, .72), rh=back("rh", .22, .50)), live, soft=0.0)
    return cl.act_clip(rig, "buck_won", a, False, follow.Style(tail=lambda t: 8 - 6 * smooth(t, .4, 1.4), swish=lambda t: 9 * bump(t, 1.2, 1.5, 1.6, 2.0) - 9 * bump(t, 1.7, 2.0, 2.1, 2.6)),
                       steps=[("rh", .50, .3), ("lh", .72, .3), ("lf", .84, .25), ("rf", 1.00, .25)],
                       moments=[dict(kind="snort", at=.55, strength=1.0), dict(kind="exhale", at=1.10, strength=.9), dict(kind="exhale", at=1.90, strength=.8), dict(kind="exhale", at=2.70, strength=.7), dict(kind="exhale", at=3.50, strength=.6)])


def build(rig, want, cl):
    """`cl`: the module clips (it calls this one)."""
    out = {}
    if not set(want) & set(NAMES):
        return out
    home = {k: v["z"] for k, v in cl.HOME.items()}
    t = throws(rig, cl)
    gather = t["buck"].frames[0]
    out.update(t)
    if "buck_in" in want:
        out["buck_in"] = begin(rig, cl, home, cl.STAND)
        onto(rig, out["buck_in"], gather, cl.FPS)
    if "buck_set" in want:
        out["buck_set"] = c = gathered(rig, cl)
        onto(rig, c, gather, cl.FPS)
        onto(rig, c, gather, cl.FPS, True)
    if "buck_won" in want:
        end = cl.winded_start(rig)
        out["buck_won"] = won(rig, cl, home, cl.STAND, end)
        onto(rig, out["buck_won"], gather, cl.FPS, True)
    return {k: v for k, v in out.items() if k in want}
