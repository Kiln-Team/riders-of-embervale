# SPDX-License-Identifier: MIT
"""Between the ground and the air: up from a stand and down to one, off the ground at a run and onto it, out of a leap, into the ground, out of the water and into it.
Lengths and moments are the pegasus's (art/pegasus/anim: stand, ground, swoop, crash, water), so the mod's flight finds each foot where it expects it; what the body does is the gryphon's: it gathers like a lion, goes up off its
hind legs with the talons closing under it, and comes down like an eagle, hind paws first, the talons open.

takeoff and landing are drawn in the world, with feet that stay where they stand; then the way of the body (`path`), which the game moves, is taken out again."""
import copy
import json
import math
from pathlib import Path

import numpy as np

import air
import gwing
import talons
from kit import act, body, follow, glb
from kit import clips as kit
from kit import gait as gaits
from kit.clip import Clip, gait_clip
from kit.space import about, at, bump, euler, mat, quat, slerp, smooth as S
from pegasus import fly, ground, stroke, swoop

ART = Path(__file__).resolve().parents[1]
FPS, D, mix = 60, dict, fly.mix
BEAT, LOOP = fly.STATES["hover"][1] / fly.BEATS["hover"], fly.STATES["hover"][1]
LEG = ("fx", "fy", "fz", "r", "curl", "blade")


def wings(**k):
    return D(D(fold=0., raise_=0., sweep=0., twist=0., fore_up=0., hand_up=0., wrist=0., bend=0., trail=0., thumb=0., slat=0., hand_twist=0., fan=1.), **k)


SHUT = wings(fold=1.)


def total(f, start, seconds):
    """The integral of f from `start` on, as a table to read from."""
    t = np.arange(-1., seconds + 1, 1 / 960)
    v = np.array([f(x) for x in t])
    y = np.concatenate([[0], np.cumsum((v[1:] + v[:-1]) / 2)]) / 960
    y -= np.interp(start, t, y)
    return lambda x: float(np.interp(x, t, y))


# ------------------------------------------------------------------------------------------------------------------------- feet
def home(rig, k):
    return rig.animal["stand"]["feet"].get(k, 0.0)


def feet(rig, **own):
    return {k: {"z": [(0, home(rig, k))], **own.get(k, {})} for k in rig.legs}


def step(rig, k, a, b, z0, z1, high=.08):
    """One step from z0 to z1 (metres ahead of where the foot stands at rest)."""
    d = b - a
    return D(z=[(a, z0), (b, z1)], y=[(a, 0), (a + d * .45, high), (b, 0)], pitch=[(a - .07, 0), (a + d * .22, 24), (a + d * .62, 12), (b - .03, -3), (b + .05, 0)], r=[(a - .03, 0), (a + d * .45, .9), (b, 0)], load=[(a - .08, 0), (a + .04, -.35), (b - .02, -.3), (b + .09, .9), (b + .32, 0)])


def after(c, d):
    """The keys of d behind those of c."""
    return {k: c.get(k, []) + d.get(k, []) for k in {*c, *d}}


# ------------------------------------------------------------------------------------------------------------------------- up from a stand, down to one
class Move(act.Act):
    """trunk and feet keyed in the world. air(t): how much of the hovering there is (0 to 1), and its climb; phase(t): beats; rows: the wings' own keys, `own(t)` how much they count; path(t): how high the game has carried the body."""

    def __init__(self, rig, seconds, trunk, foot, extra, sky, phase, rows, own, path, tail, late=None):
        """late(t, trunk or None, leg, its channels or None): what is put on top of all of it, the hovering too."""
        super().__init__(rig, seconds, trunk, foot, extra, soft=.03, clear=True)
        self.late = late
        self.sky, self.phase, self.rows, self.own, self.path, self.tail, self.q = sky, phase, rows, own, path, tail, {}

    def look(self, t):
        """The hovering at t: (look, its trunk in the settings of this body with the lean put into it)"""
        if t not in self.q:
            q = air.settled(self.rig, "hover", self.phase(t) * BEAT % LOOP, 0.0, 0.0) if self.sky(t)[1] == 0 else self.climbs(t)
            b = air.trunk(self.rig, q)
            p = fly.tilt_of(q) @ np.append(air.PIVOT + [b.x, b.y, b.z], 1)
            b.y, b.z = p[1] - air.PIVOT[1], p[2] - air.PIVOT[2]
            b.pitch += q.tilt["pitch"]
            self.q[t] = q, b
        return self.q[t]

    def climbs(self, t):
        c = self.sky(t)[1]
        A, B = (air.settled(self.rig, "hover", self.phase(t) * BEAT % LOOP, 0.0, x) for x in (0.0, math.copysign(1.0, c)))
        return swoop.over(A, B, *[abs(c)] * 9)

    def body(self, t):
        b = super().body(t)
        w = self.sky(t)[0]
        if w > 0:
            c = self.look(t)[1]
            for f in b.FIELDS:
                setattr(b, f, mix(getattr(b, f), getattr(c, f) + (self.path(t) if f == "y" else 0.0), w))
        if self.late:
            self.late(t, b, None, None)
        return b

    def channel(self, k, t):
        h = super().channel(k, t)
        w = self.sky(t)[0]
        if w > 0:
            for f in LEG:
                h[f] = mix(h[f], self.look(t)[0].legs[k].get(f, 0.0), w)
        if self.late:
            self.late(t, None, k, h)
        return h

    def clip(self, name, grip):
        n = round(self.seconds * FPS)
        frames = []
        for i in range(n + 1):
            t = i / FPS
            out = self.pose(t)[0]
            w, q = self.own(t), self.look(t)[0]
            r = ground.smooth(self.rows, t) if w > 0 else None
            out.update(gwing.pose(*(fly.blend(x, gwing.perked(r), w) if w > 0 else x for x in (q.L, q.R)), body=out[gwing.CARRIER]))
            frames.append(out)
        follow.run(self.rig, frames, False, follow.Style(wind=lambda t: self.look(min(max(round(t * FPS), 0), n) / FPS)[0].wind * self.sky(t)[0]), FPS)
        for i, f in enumerate(frames):
            for j in f:
                f[j] = f[j].copy()
                f[j][1, 3] -= self.path(i / FPS)
        c = Clip(name, frames, False, [])
        c.grip = grip
        return talons.over(self.rig, c, lambda t: -self.path(t))


def hold(rows):
    """Talons by keys: [(second, {hold: share}), ...]"""
    names = {k for _, r in rows for k in r}
    c = {k: act.Curve([(t, r.get(k, 0.0)) for t, r in rows]) for k in names}
    return lambda t: {k: max(f.raw(t), 0.0) for k, f in c.items()}


def ears(b, t, back):
    b.ear_l += back
    b.ear_r += .9 * back


LEAVE, PRESS, OFF = .88, .60, 5.0


def takeoff(rig):
    """It crouches onto its haunches like a cat, the neck drawn in, the wings go up over it; the talons let go, the breast rises, and the hind legs throw it up into the first great stroke."""
    rate = lambda t: mix(1.22, 1 / BEAT, S(t, .84, 1.15))
    f = total(rate, PRESS, 3.)
    end = next(x for x in np.arange(1., 2.5, 1e-4) if f(x) + stroke.TOP >= 2)
    end = round(end * FPS) / FPS
    g = total(rate, end, 3.)
    path = total(lambda t: OFF * S(t, .56, 1.12), 0., 3.)

    def extra(t, b):
        ears(b, t, 22 * bump(t, .05, .25, .8, 1.3))
        b.jaw += 9 * bump(t, .50, .66, .78, 1.0)
    st = rig.animal["stand"]["body"]
    trunk = D(pitch=[(0, 0), (.20, -5.5), (.40, 10), (.62, 31), (LEAVE, 38), (1.10, 33), (1.4, 28)], hz=[(0, 0), (.20, -.09), (.44, -.05), (.62, .01), (LEAVE, .16), (1.3, .20)],
              loin=[(0, st["loin"]), (.24, 17), (.54, 24), (LEAVE, -9), (1.15, 4)], chest=[(0, st["chest"]), (.20, -5), (.55, 5), (1.2, 1)],
              neck=[(0, st["neck"]), (.22, -21), (.44, -6), (.66, 8), (LEAVE, -10), (1.3, -8)], head=[(0, st["head"]), (.20, 13), (.46, -4), (.66, -14), (LEAVE, -20), (1.3, -16)],
              tail=[(0, st["tail"]), (.24, 16), (.56, 24), (LEAVE, -8), (1.15, 6), (1.5, 10)], tail_curl=[(0, st["tail_curl"]), (.30, -30), (.70, 6), (1.0, 46), (1.5, 30)], tail_yaw=[(0, 0), (.30, 14), (.62, -9), (1.0, 5), (1.5, 0)])
    low = act.Curve([(0, st["y"]), (.22, -.17), (.44, -.36), (.58, -.40), (.72, -.24), (LEAVE, -.13), (1.2, -.30), (3, -.30)], .03)
    trunk["hy"] = [(t, low.raw(t) + path(t)) for t in (x / 60 for x in range(150))]

    def under(k, a, b, ahead, off):
        """A hind leg: steps under, takes all of it, and is the last to leave, stretched out behind over its toes."""
        z = home(rig, k)
        c = step(rig, k, a, b, z, z + ahead)
        c["load"] += [(.58, 1.0), (.74, .8), (off, -.35)]
        c["pitch"] = c["pitch"][:-1] + [(b + .05, 0), (.64, 0), (off, 52), (off + .12, 34)]
        return D(c, free=[(off, 0), (off + .11, 1), (9, 1)], fy=[(off, .04), (off + .16, .10), (off + .40, .24), (9, .24)], fz=[(off, -.42), (off + .12, -.70), (off + .40, -.52), (9, -.45)], curl=[(off, 0), (off + .16, 44), (off + .42, 36), (9, 36)])

    def drawn(k, a, high, ahead, z):
        """A foretalon: lets go, is thrown up and ahead with the breast and drawn in under it."""
        return D(z=[(0, z)], pitch=[(a - .12, 0), (a, 34), (a + .1, 20)], load=[(a - .1, 0), (a, -.35)], free=[(a, 0), (a + .13, 1), (9, 1)], r=[(a - .05, 0), (a + .16, .5), (a + .5, .1), (9, 0)], curl=[(a, 0), (a + .18, 48), (a + .6, 24), (9, 22)],
                 fy=[(a, .06), (a + .26, high), (a + .7, high - .16), (9, high - .16)], fz=[(a, -.06), (a + .22, .16), (a + .55, ahead), (9, ahead)], blade=[(0, 0), (.18, -4), (a + .3, 11), (9, 9)])
    foot = feet(rig, lh=under("lh", .04, .23, .34, LEAVE), rh=under("rh", .11, .31, .20, LEAVE - .02), lf=drawn("lf", .27, .66, .34, home(rig, "lf")), rf=drawn("rf", .31, .58, .22, home(rig, "rf")))
    rows = {0: SHUT, .12: SHUT, .30: wings(fold=.66, raise_=16., sweep=-5., thumb=5., twist=4.), .46: wings(fold=.26, raise_=38., sweep=-5., wrist=8., twist=6., fan=.95, thumb=8.), PRESS: wings(raise_=52., fore_up=2., fan=1.04, bend=-4., thumb=8.), 9: wings(raise_=52.)}
    grip = D(lf=hold([(0, D(stand=1)), (.20, D(stand=1)), (.30, D(flat=1)), (.42, D(fist=.6, loose=.4)), (1.2, D(loose=.8, fist=.2)), (2.3, D(open=.35, loose=.65))]),
             rf=hold([(0, D(stand=1)), (.24, D(stand=1)), (.34, D(flat=1)), (.48, D(fist=.7, loose=.3)), (1.3, D(loose=.7, fist=.3)), (2.3, D(open=.35, loose=.65))]))

    def late(t, b, k, h):
        """The hips come up behind the first stroke, the legs stream out behind, the talons go in under the breast; with the second stroke the breast lifts out of it again."""
        if b is not None:
            w = bump(t, 1.00, 1.36, 1.46, 2.0)
            b.pitch += -15 * w + 5 * bump(t, 1.44, 1.60, 1.66, 1.95)
            b.loin += -9 * bump(t, .98, 1.26, 1.44, 1.9)
            b.chest += 5 * bump(t, .92, 1.06, 1.12, 1.4) + 4 * bump(t, 1.44, 1.60, 1.66, 1.95)
            b.neck += 4 * w
            b.head += 9 * w
        else:
            d = dict(lf=.0, rf=.03, lh=.02, rh=.07)[k]
            w = bump(t, .98 + d, 1.34 + d, 1.52 + d, 2.0)
            if k[1] == "h":
                fly.add(h, fz=-.34 * w, fy=.13 * w, curl=14 * w)
            else:
                fly.add(h, fz=-.20 * w, fy=.10 * w, curl=20 * w, blade=-6 * w)
    return Move(rig, end + .6, trunk, foot, extra, lambda t: (S(t, .84, 1.34), 1.0), lambda t: 2 + g(t), rows, lambda t: 1 - S(t, .36, .64), path, None, late).clip("takeoff", grip)


HIND, FORE, DOWN = .80, 1.20, 1.06


def landing(rig):
    """Out of the hovering: it rears against the fall, talons spread ahead of it, the hind paws reach for the ground and give deep; a last stroke lets the breast down, the talons come down open and close, the wings go back where they belong."""
    rate = lambda t: mix(mix(1 / BEAT, 1.20, S(t, .30, .75)), 1.0, S(t, 1.1, 1.3))
    phase = total(rate, 0., 4.)
    path = total(lambda t: -mix(mix(1.5, .42, S(t, .15, .95)), 0., S(t, DOWN - .06, DOWN + .02)), 2.5, 4.)
    st = rig.animal["stand"]["body"]

    def extra(t, b):
        ears(b, t, 14 * bump(t, .3, .7, 1.2, 1.7))
    trunk = D(pitch=[(0, 24), (.50, 30), (HIND, 29), (.91, 26), (1.04, 16), (FORE, 1), (FORE + .13, -5.5), (1.66, 1), (2.0, 0)], hy=[(0, .6), (.40, .24), (HIND, -.06), (.98, -.32), (1.13, -.31), (1.36, -.18), (1.62, -.08), (2.0, st["y"])], hz=[(0, .14), (HIND, .10), (1.05, -.05), (1.4, .03), (1.9, 0)],
              loin=[(0, 5), (.6, 10), (.80, 4), (.98, 22), (FORE, 14), (1.42, 11), (1.9, st["loin"])], chest=[(0, 0), (.9, 3), (FORE, 3), (FORE + .12, -7), (1.7, st["chest"])],
              neck=[(0, -8), (.6, -14), (.95, -6), (FORE - .02, 12), (FORE + .17, -17), (1.75, 1), (2.1, st["neck"])], head=[(0, -16), (.7, -26), (.98, -14), (FORE - .05, -8), (FORE + .18, 12), (1.75, -2), (2.1, st["head"])],
              tail=[(0, 6), (.6, -6), (HIND, 2), (1.0, 22), (1.35, 2), (1.8, -6), (2.2, st["tail"])], tail_curl=[(0, 30), (.7, 48), (1.05, 4), (1.5, -30), (2.2, st["tail_curl"])], tail_yaw=[(0, 0), (.8, 9), (1.25, -14), (1.8, 6), (2.3, 0)])

    def down(k, on, fy, fz, z):
        c = D(free=[(on - .22, 1), (on, 0), (on + .04, -.4)], fy=[(on - .45, fy), (on, .02)], fz=[(on - .45, fz), (on, fz * .45)], curl=[(on - .34, 26), (on - .05, 2), (on, 0)], pitch=[(on - .1, -9), (on + .06, 0)], z=[(on, z)], load=[(0, -.35), (on, -.3), (on + .10, 1.2), (on + .26, .6), (on + .55, 0)])
        return D(c, blade=[(on - .35, 13), (on, 8), (on + .22, -3), (on + .6, 0)], r=[(on - .4, .2), (on - .1, 0)], curl=[(on - .34, -8), (on, 0)]) if k[1] == "f" else c

    def back(k, on, fy, fz, z, a, b):
        """Down, and later one more step to where it always stands."""
        return after(down(k, on, fy, fz, home(rig, k) + z), step(rig, k, a, b, home(rig, k) + z, home(rig, k), .06))
    foot = feet(rig, lh=back("lh", HIND, .14, -.06, .30, 1.62, 1.86), rh=back("rh", HIND + .05, .20, .04, .14, 1.86, 2.08), lf=down("lf", FORE, .40, .44, home(rig, "lf")), rf=down("rf", FORE + .05, .48, .34, home(rig, "rf")))
    rows = {0: wings(), .95: wings(raise_=4., sweep=-6., twist=6., bend=12., thumb=10.), 1.16: wings(fold=.05, raise_=-2., sweep=-5., bend=11., fan=.98, thumb=8.), 1.44: wings(fold=.42, raise_=17., sweep=-6., twist=6., wrist=6., bend=2., fan=.95, thumb=7.),
            1.80: wings(fold=.76, raise_=10., sweep=-3., thumb=3.), 2.16: wings(fold=.96, raise_=1.5), 2.4: SHUT, 9: SHUT}
    grip = D(lf=hold([(0, D(open=.35, loose=.65)), (.55, D(open=1)), (FORE, D(open=1)), (FORE + .13, D(stand=1)), (9, D(stand=1))]), rf=hold([(0, D(open=.3, loose=.7)), (.62, D(open=1)), (FORE + .05, D(open=1)), (FORE + .18, D(stand=1)), (9, D(stand=1))]))
    return Move(rig, 3.1, trunk, foot, extra, lambda t: (1 - S(t, .22, .70), -.35), phase, rows, lambda t: S(t, .78, 1.12), path, None).clip("landing", grip)


# ------------------------------------------------------------------------------------------------------------------------- at a run
RUNS = D(takeoff_run=D(speed=12.0, duty=.19, power=1.12, wings=D(sweep=-3., twist=4., fan=.03, thumb=5.), pitch=7., lift=.16), touchdown_run=D(speed=7.8, duty=.27, power=.62, wings=D(raise_=17., sweep=-9., twist=13., fan=.08, bend=5., trail=5., thumb=16.), pitch=9., lift=.20))
STRIDES, STRIDE, PHASE = 6, 32, .993                                               # pictures of a stride: a wing beats once in it; where in a beat the wings are as it begins


RIM = -8.                                                                          # from this rise of the arm on downward


def run_clip(rig, name):
    """The gallop under beating wings, one beat to a stride. It carries its lean itself: nose up about the middle, high enough for the hind paws."""
    q = RUNS[name]
    r = copy.copy(rig)
    g = copy.deepcopy(rig.animal["gaits"]["gallop"]) | D(frames=STRIDE)
    r.animal = {**rig.animal, "gaits": {**rig.animal["gaits"], "gallop": g}}
    G = gaits.gait(r, "gallop", q["speed"], q["duty"])
    c = gait_clip(rig, name, G, STRIDES, follow.Style(), lambda t, ph, b, T: None)
    c = talons.over(rig, c)
    n = len(c.frames) - 1
    # the wings press while the gallop would let the forehand sink, so that stroke and stride lift together: the stride is shifted, for the beat has to begin where the mod counts on it
    y = np.array([at(f["spine_006"], [0, 2., .3])[1] for f in c.frames[:-1]])
    z = np.exp(-2j * np.pi * STRIDES * np.arange(n) / n)
    h = np.array([stroke.HEAVE((STRIDES * i / n + PHASE) % 1) for i in range(n)])
    late = round(((np.angle((h * z).sum()) - np.angle((y * z).sum())) / (2 * np.pi) % 1) * STRIDE) % STRIDE
    M = about(air.PIVOT, euler(q["pitch"], 0, 0), (0, q["lift"], 0))
    frames = []
    for i in range(n + 1):
        f = dict(c.frames[(i - late) % n])
        w = fly.add(stroke.wing((STRIDES * i / n + PHASE) % 1, q["power"]), **q["wings"])
        low = min(w["raise_"] - RIM, 0.0)                                       # over the ground a stroke ends flat: the arm stops short, and the outer feathers bend up over the grass
        w["raise_"] -= .75 * low
        w["bend"] -= .22 * low
        w["fold"], w["slat"], w["wrist"] = max(w["fold"], 0.0), max(w["slat"], 0.0), max(w["wrist"], 0.0)
        f.update(gwing.pose(w, w, body=f[gwing.CARRIER]))
        frames.append({j: (X if j == "root" else M @ X) for j, X in f.items()})
    c.frames, c.info = frames, []
    for s in c.steps:
        s["at"] = round((s["at"] + late / FPS) % (n / FPS), 4)
    c.steps.sort(key=lambda s: s["at"])
    return c


# ------------------------------------------------------------------------------------------------------------------------- one clip over into another
class Joined:
    """Two pictures on top of each other, joint against joint, so that no bone gets longer or shorter."""

    def __init__(self, rig):
        self.names = [n for n in rig.names if not n.startswith("wing_")]
        nodes = glb.read(ART.parent / "packs/heights" / rig.animal["model"]["file"])[0]["nodes"]
        up = {nodes[c]["name"]: n["name"] for n in nodes for c in n.get("children", [])}
        self.parent = {n: up.get(n) for n in self.names}
        self.p, self.order, seen = rig.p, [], set()

        def add(n):
            if n in seen:
                return
            if self.parent[n] in self.parent:
                add(self.parent[n])
            seen.add(n)
            self.order.append(n)
        for n in self.names:
            add(n)

    def local(self, M):
        out = {}
        for n in self.order:
            k = self.parent[n]
            P = M[k] if k in M else np.eye(4)
            out[n] = quat(P[:3, :3].T @ M[n][:3, :3]), P[:3, :3].T @ (at(M[n], self.p[n]) - P[:3, 3])
        return out

    def fade(self, A, B, w):
        A = {**A, "root": A.get("root", np.eye(4))}
        B = {**B, "root": B.get("root", np.eye(4))}
        a, b, out = self.local(A), self.local(B), {}
        for n in self.order:
            k = self.parent[n]
            P = out[k] if k in out else np.eye(4)
            M = np.eye(4)
            M[:3, :3] = P[:3, :3] @ mat(slerp(a[n][0], b[n][0], w))
            M[:3, 3] = P[:3, :3] @ ((1 - w) * a[n][1] + w * b[n][1]) + P[:3, 3] - M[:3, :3] @ self.p[n]
            out[n] = M
        return out


def leaned(frames, looks, share):
    """Level pictures with what is left of the looks' lean once the mod has given its part, all by `share`."""
    m = air.mean_lean(looks)
    out = []
    for i, (f, q) in enumerate(zip(frames, looks)):
        w = share(i / FPS)
        M = np.linalg.inv(air.lean(m[0] * w, m[1] * w)) @ about(air.PIVOT, euler(q.tilt["pitch"] * w, 0.0, q.tilt["roll"] * w))
        M[1, 3] = M[1, 3] if abs(M[1, 3]) < .2 else 0.0
        out.append({j: (X if j == "root" else M @ X) for j, X in f.items()})
    return out


def plain(rig):
    """The kit's clips alone, bare of wings and talons: {name: maker}"""
    r = copy.copy(rig)
    r.animal = {**rig.animal, "key": "gryphon-plain"}                  # a key without a script of its own, or that one would be asked again
    return kit.of(r)


def joined(rig, name, under, make, share, both, seconds, first=0.0, leans=None, grip=None):
    """`under`: a clip of the ground or the water; make(t): the look in the air; share(t): how much of it there is; both(t, look): the two wings; first: where in the clip it begins."""
    c = plain(rig)[under]()
    n = len(c.frames) - 1
    frames, looks = air.played(rig, make, seconds)
    J, out = Joined(rig), []
    for i, (f, q) in enumerate(zip(frames, looks)):
        k = i + round(first * FPS)
        m = J.fade(c.frames[k % n if c.loop else min(k, n)], f, share(i / FPS))
        m.update(gwing.pose(*both(i / FPS, q), body=m[gwing.CARRIER]))
        out.append(m)
    if leans:
        out = leaned(out, looks, leans)
    k = Clip(name, out, False, [])
    k.grip = grip
    return talons.over(rig, k, None)


SIDE = fly.SIDE


def leap_fly(rig, name, x, y, b, share, seconds):
    """Out of its own leap: the wings, half open, are thrown up and the first strong beat goes under it before it would come down."""
    half = ground.OPEN["leap"]
    make = lambda t: swoop.surge_up(t - swoop.LATE, float(x), float(y), None, b, swoop.BEAT[5][0])
    both = lambda t, q: [fly.blend(gwing.perked(ground.smooth(half, t + swoop.LEAPT)), c, S(t, 0., .20)) for c in (q.L, q.R)]
    return joined(rig, name, "leap" + SIDE[x], make, share, both, seconds, first=swoop.LEAPT, leans=share)


LATE = .05
DANGLE = D(lf=D(fy=.22, fz=.06, r=.2, curl=30, blade=5), rf=D(fy=.15, fz=-.04, r=.1, curl=22, blade=2), lh=D(fy=.06, fz=-.62, curl=30), rh=D(fy=.12, fz=-.46, curl=38))
REACH = D(lf=D(fy=.30, fz=.50, r=.1, curl=-10, blade=12), rf=D(fy=.38, fz=.38, r=.2, curl=-4, blade=9), lh=D(fy=.18, fz=.10, curl=10), rh=D(fy=.26, fz=-.04, curl=18))
FLOATS, LASTS = .62, 1.9
WINGS = {0: D(raise_=16., sweep=-5., twist=6., bend=9., thumb=9., fan=1.04), .15: D(fold=.05, raise_=52., sweep=-9., twist=9., fore_up=6., hand_up=3., bend=-6., trail=-4., thumb=15., fan=1.10),
         .34: D(fold=.14, raise_=58., sweep=-8., twist=7., fore_up=8., hand_up=6., bend=4., trail=2., thumb=12., fan=1.06, tert=-20.), .47: D(fold=.32, raise_=46., sweep=-8., twist=7., fore_up=8., elbow=-8., hand_up=6., bend=4., trail=3., thumb=8., fan=1.02, tert=-32.),
         .62: D(fold=.58, raise_=40., sweep=-4., twist=3., fore_up=8., elbow=-16., hand_up=3., trail=3., tert=-34., thumb=5.), .92: ground.AFLOAT, 3.: ground.AFLOAT}


def water_off(rig, name, x, y, b, share, seconds):
    """Swimming, with the first strong beat over it: the head comes up, the wings are thrown up out of the water and strike it, and the legs, heavy and limp, are drawn out of it behind the body."""
    def make(t):
        q = swoop.surge_up(t - LATE, float(x), float(y), None, b, swoop.BEAT[5][0])
        up, w = bump(t, -.02, .16, .24, .50), 1 - S(t, .46, .90)
        q.b.neck += 9. * up
        q.b.head -= 5. * up
        q.b.chest += 2. * up
        q.b.loin -= 2.5 * up
        q.legs = {k: fly.blend(leg, DANGLE[k], w) for k, leg in q.legs.items()}
        q.tail -= 9. * w
        return q
    return joined(rig, name, "swim" + SIDE[x], make, lambda t: S(t, .02, .46), lambda t, q: [fly.blend(ground.AFLOAT | D(fan=1.), c, S(t, .0, .25)) for c in (q.L, q.R)], seconds, leans=share)


def water_in(rig):
    """It sits back against the water, talons ahead and open; the water takes the legs and folds them up under it, the breast goes in and comes up again."""
    def make(t):
        q = air.look("glide", t, 0.0, 0.0)
        q.tilt.update(pitch=0., roll=0., yaw=0., lift=0.)
        b, sit, takes, dip, up = q.b, bump(t, -.16, .10, .18, .50), bump(t, .06, .24, .34, .74), bump(t, .24, .42, .48, .80), bump(t, .44, .68, .78, 1.25)
        b.pitch += 11. * sit - 6. * dip + 3. * up
        b.y += -.03 * sit + .05 * takes - .05 * dip
        b.z -= .05 * sit
        b.loin += 11. * sit - 4. * dip
        b.chest += -2. * sit + 3. * takes
        b.neck += 9. * sit + 10. * dip
        b.head += -9. * sit - 6. * dip
        b.jaw += 6. * bump(t, .02, .16, .24, .5)
        b.ear_l += 24. * bump(t, -.02, .12, .30, .9)
        b.ear_r += 24. * bump(t, -.02, .12, .30, .9)
        for k, leg in q.legs.items():
            f, n = k[1] == "f", dict(lf=0., rf=.03, lh=.06, rh=.09)[k]
            h = fly.blend(leg, REACH[k], S(t, -.12, .12))
            p = bump(t, .06 + n, .26 + n, .36 + n, .90)
            q.legs[k] = fly.add(h, fy=(.30 if f else .24) * p, fz=(-.20 if f else -.16) * p, curl=(34 if f else 26) * p) or h
        q.tail += -16. * bump(t, .02, .26, .44, 1.0)
        q.wind *= 1 - S(t, .05, .4)
        q.steady = None
        return q
    grip = D(lf=lambda t: {"open": 1 - S(t, .1, .4), "loose": S(t, .1, .4)}, rf=lambda t: {"open": 1 - S(t, .14, .44), "loose": S(t, .14, .44)})
    return joined(rig, "water_in", "swim", make, lambda t: 1 - S(t, .22, .80), lambda t, q: [ground.smooth(WINGS, max(t - late, 0.)) for late in (0., .025)], LASTS, grip=grip)


# ------------------------------------------------------------------------------------------------------------------------- into the ground
HIT, UP, HOLD, SLIDES = .11, 1.25, .5, .62
UNDER = Path(__file__).resolve().with_name("under.json")                            # the underside of trunk and legs, joint by joint (under.py)


class Crash(act.Act):
    """trunk and feet as keys; springs(t): metres the trunk is thrown back up off the ground; rows: the keys of the left and of the right wing. How deep it lies comes from its own underside, not from a number."""

    def __init__(self, rig, trunk, foot, extra, springs, rows):
        super().__init__(rig, UP + HOLD + .35, trunk, foot, extra, soft=.02, clear=True)
        self.springs, self.rows, self.kept, self.raised, self.more = springs, rows, {}, {}, None
        t = json.loads(UNDER.read_text())
        self.under = {j: np.array(P) for j, P in t["trunk"].items()}
        self.legs = {k: {j: np.array(P) for j, P in q.items()} for k, q in t["legs"].items()}

    lowest = staticmethod(lambda out, parts: min((P @ out[j][1, :3]).min() + out[j][1, 3] for j, P in parts.items()))

    def body(self, t):
        if t not in self.kept:
            b = super().body(t)
            deep = .02 + self.springs(t) - self.lowest(body.pose_trunk(self.rig, b)[0], self.under)
            b.y += .012 * np.log1p(np.exp(min(deep / .012, 500.)))
            self.kept[t] = b
        return copy.copy(self.kept[t])

    def channel(self, k, t):
        h = super().channel(k, t)
        if self.more:
            h["fy"] += self.more[k]
        return h

    def pose(self, t):
        """A leg that hangs free under a trunk on the ground lies on it too, folded: it is raised until nothing of it is in the ground."""
        more = self.raised.get(t)
        self.more = more or dict.fromkeys(self.rig.legs, 0.)
        if more is None:
            free = {k: min(max(super(Crash, self).channel(k, t)["free"], 0.), 1.) for k in self.rig.legs}
            for _ in range(5 if any(free.values()) else 0):
                out = super().pose(t)[0]
                for k, w in free.items():
                    if w > 0:
                        low = self.lowest(out, self.legs[k])
                        self.more[k] += .9 * .012 * float(np.log1p(np.exp(min((.004 - low) / .012, 500.)))) / max(w, .35) * S(w, 0., .35)
            self.raised[t] = self.more
        got = super().pose(t)
        self.more = None
        return got

    def clip(self, name, wind, grip):
        frames = []
        for i in range(round(self.seconds * FPS) + 1):
            out = self.pose(i / FPS)[0]
            out.update(gwing.pose(*(gwing.perked(ground.smooth(r, i / FPS)) for r in self.rows), body=out[gwing.CARRIER]))
            frames.append(out)
        follow.run(self.rig, frames, False, follow.Style(wind=wind), FPS)
        c = Clip(name, frames, False, [])
        c.grip = grip
        return talons.over(self.rig, c)


def give(rig, k, d, on, dz, reach, a, b):
    """A foretalon: stretched out against the ground, gives, slides out flat in front of the breast, is drawn in again to `on`, where it carries; one more step, a to b, to where it always stands."""
    z = home(rig, k)
    s = step(rig, k, a, b, z + dz, z)
    return after(D(free=[(0, 1), (on - .20, 1), (on, 0), (on + .05, -.4)], fy=[(0, .46), (.05 + d, .30), (.13 + d, .62), (.24, .74), (on - .26, .74), (on - .10, .58), (on, .40)], fz=[(0, .42), (.05 + d, reach), (.13 + d, .86), (.26, .96), (on - .26, .88), (on - .10, .62), (on, .46)],
                 r=[(0, .5), (.05 + d, .1), (on - .22, 0), (on, .3), (on + .22, 0)], curl=[(0, 14), (.05 + d, -14), (.15 + d, -6), (on - .24, 4), (on - .07, 14), (on, 0)], blade=[(0, 9), (.10 + d, -4), (.36, 0), (on, 12), (on + .45, 3), (b, 0)], load=[(0, -.3), (on - .05, -.2), (on + .12, 1.0), (on + .34, .9), (UP - .16, .2)]), s)


def gather(rig, k, d, on, dz, trail, a, b):
    """A hind leg: dragged behind or driven under, then folded below the belly like a lying cat's with the paw on the ground at `on`, where it pushes the croup up; one more step to its place."""
    z = home(rig, k)
    s = step(rig, k, a, b, z + dz, z)
    return after(D(free=[(0, 1), (on - .14, 1), (on, 0), (on + .05, -.4)], fy=[(0, .26), (.10 + d, .44), (on - .10, .66), (on, .80)], fz=[(0, -.66), (.10 + d, trail), (on - .10, trail * .35), (on, .33)], fx=[(0, 0), (.18, .05 if k[0] == "l" else -.05), (on, 0)],
                 curl=[(0, 30), (.12 + d, 46), (on - .16, 26), (on, 0)], load=[(0, -.3), (on, .2), (on + .22, 1.2), (UP - .14, .3)]), s)


def buckle(rig, k, on, dz, a, b):
    """A hind leg that comes down first and gives way: the paw stands at `on` and the leg folds over it like a lying cat's, then pushes the croup up; one more step to its place."""
    z = home(rig, k)
    s = step(rig, k, a, b, z + dz, z)
    return after(D(free=[(0, 1), (on - .05, 1), (on, 0), (on + .05, -.4)], fy=[(0, .26), (on * .5, .30), (on, .74)], fz=[(0, -.30), (on * .6, .02), (on, .30)], fx=[(0, 0)], curl=[(0, 24), (on, 0)], load=[(0, 0), (on, .4), (on + .10, 1.4), (.60, .6), (UP - .14, .3)]), s)


def late(rows, by, more):
    """The other wing: a moment later and not quite as high, or both would snap like a mirror picture. They end alike."""
    return {(t if t in (0, 3) else t + by * (1 - S(t, .8, 1.5))): D(r, raise_=r["raise_"] - more * bump(t, .0, .2, .5, 1.0)) for t, r in rows.items()}


def crash(rig, down=False):
    """At speed along the ground: nose down, breast first, the croup thrown up behind; it skids a length, the wings brake like two sails; the talons claw out in front, and the hind legs push. down: straight down, belly first; it bounces once."""
    st = rig.animal["stand"]["body"]
    rise = [(.64, -.86), (.84, -.52), (1.04, -.10), (1.14, .01), (UP + .03, -.09), (1.52, st["y"]), (3, st["y"])]
    end = lambda f, *k: [*k, (1.6, st[f])]
    if down:
        trunk = D(y=[(0, -.02), (.05, -.36), (HIT, -1.3), (.46, -1.3), *rise], z=[(0, 0), (.13, .02), (.70, -.04), (1.0, .03), (1.5, 0)], pitch=[(0, 4), (.06, 7), (.14, 2), (.25, -5), (.40, 1), (.54, 0), (.75, 14), (.92, 12), (1.12, -3), (1.36, .8), (1.6, 0)],
                  loin=end("loin", (0, 3), (.14, -8), (.28, 11), (.55, 17), (.92, 15), (1.13, 1), (1.36, 7)), chest=end("chest", (0, 1), (.14, -7), (.30, 4), (.82, 4), (1.14, -6)), roll=[(0, 0), (.14, -2), (.30, 4), (.58, 2), (.88, -1), (1.2, 0)],
                  neck=end("neck", (0, -10), (.06, 10), (.18, -34), (.40, 10), (.58, 6), (.84, -16), (1.10, 6), (1.36, -6)), head=end("head", (0, 0), (.07, 6), (.20, -10), (.42, 2), (.70, 2), (.94, 11), (1.2, -5)), neck_yaw=[(0, 0), (.24, -7), (.50, 11), (.84, -2), (1.1, 0)], head_yaw=[(0, 0), (.50, 10), (.85, -3), (1.2, 0)])
    else:
        trunk = D(y=[(0, -.02), (.05, -.42), (HIT, -1.3), (.52, -1.3), *rise], z=[(0, 0), (.13, .11), (.34, .05), (.70, -.03), (1.0, .06), (1.3, .02), (1.55, 0)], pitch=[(0, 2), (.10, -13), (.21, -10), (.38, -4), (.56, -1), (.76, 14), (.92, 12), (1.12, -3), (1.36, .8), (1.6, 0)],
                  loin=end("loin", (0, 2), (.10, -9), (.24, 13), (.55, 17), (.92, 15), (1.13, 1), (1.36, 7)), chest=end("chest", (0, 1), (.12, -7), (.32, 4), (.82, 4), (1.14, -6)), roll=[(0, 0), (.13, 4), (.32, -6), (.58, -3), (.88, 2), (1.2, 0)], loin_yaw=[(0, 0), (.22, 6), (.50, 10), (.90, -2), (1.2, 0)], yaw=[(0, 0), (.3, -3), (.6, -4), (1.0, 0)],
                  neck=end("neck", (0, -14), (.06, 2), (.18, -22), (.40, 14), (.60, 8), (.86, -17), (1.10, 6), (1.36, -6)), head=end("head", (0, 4), (.07, 14), (.21, -4), (.42, -4), (.70, 0), (.94, 11), (1.2, -5)), neck_yaw=[(0, 0), (.20, 7), (.46, -13), (.80, 3), (1.1, 0)], head_yaw=[(0, 0), (.46, -10), (.85, 4), (1.2, 0)])
    trunk |= D(tail=end("tail", (0, 6), (.14, 26), (.36, 4), (.7, 8), (1.1, -8)), tail_curl=[(0, 40), (.16, 10), (.40, 60), (.8, 20), (1.2, -20), (1.7, st["tail_curl"])], tail_yaw=[(0, 0), (.25, 18), (.62, -16), (1.0, 8), (1.5, 0)])
    much = 40 if down else 36

    def extra(t, b):
        ears(b, t, much * bump(t, .0, .10, .60, 1.2))
        b.jaw += 14 * bump(t, .08, .16, .30, .56)
        shake, wag = bump(t, 1.18, 1.30, 1.44, 1.68), np.sin(2 * np.pi * (t - 1.18) / .22)
        b.head_roll += 9 * shake * wag
        b.neck_roll += 5 * shake * wag
    A, B = (1.28, 1.50), (1.44, 1.66)
    C, E = (1.22, 1.44), (1.36, 1.58)
    if down:
        foot = feet(rig, lf=give(rig, "lf", .015, .64, .32, .40, *A), rf=give(rig, "rf", 0., .74, .22, .34, *B), lh=buckle(rig, "lh", .10, .30, *C), rh=buckle(rig, "rh", .14, .38, *E))
        L = {0: wings(raise_=5., twist=2., bend=12., trail=3.), .10: wings(raise_=34., sweep=-6., twist=4., fore_up=8., bend=-16., hand_up=-12., trail=-9., thumb=10., fan=1.08), .25: wings(raise_=62., sweep=-8., twist=8., fore_up=8., bend=4., hand_up=4., thumb=12., fan=1.12),
             .46: wings(raise_=38., sweep=-6., twist=4., fore_up=2., bend=14., trail=8., thumb=8., fan=1.10), .68: wings(raise_=19., sweep=-5., bend=18., trail=9., thumb=5., fan=1.06)}
        springs, R = lambda t: .10 * bump(t, .13, .24, .27, .40) + .025 * bump(t, .40, .46, .48, .55), (.02, -3.)
    else:
        foot = feet(rig, lf=give(rig, "lf", .02, .66, .34, .66, *A), rf=give(rig, "rf", 0., .77, .22, .60, *B), lh=gather(rig, "lh", .0, .39, .30, -.82, *C), rh=gather(rig, "rh", .04, .47, .36, -.70, *E))
        L = {0: wings(raise_=5., twist=2., bend=12., trail=3.), .10: wings(raise_=30., sweep=-10., twist=12., fore_up=6., bend=-10., hand_up=-8., trail=-6., thumb=16., fan=1.08), .24: wings(raise_=57., sweep=-13., twist=16., fore_up=8., bend=6., hand_up=4., thumb=16., fan=1.12),
             .44: wings(raise_=45., sweep=-10., twist=12., fore_up=4., bend=13., trail=6., thumb=12., fan=1.10), .68: wings(raise_=23., sweep=-6., twist=2., bend=17., trail=9., thumb=6., fan=1.06)}
        springs, R = lambda t: .07 * bump(t, .13, .23, .26, .38) + .02 * bump(t, .38, .45, .47, .55), (.025, 5.)
    L |= {.88: wings(fold=.10, raise_=15., sweep=-5., bend=11., trail=4., fan=1.02), 1.12: wings(fold=.46, raise_=19., sweep=-6., twist=6., wrist=6., bend=2., thumb=6.), 1.40: wings(fold=.80, raise_=9., sweep=-3., thumb=2.), 1.72: wings(fold=.97, raise_=1.), 1.90: SHUT, 3: SHUT}
    claw = lambda on: hold([(0, D(open=1)), (.30, D(open=.8, stand=.2)), (.46, D(fist=.5, loose=.5)), (on - .16, D(open=1)), (on, D(open=1)), (on + .12, D(stand=1)), (3, D(stand=1))])
    return Crash(rig, trunk, foot, extra, springs, (L, late(L, *R))).clip("crash_down" if down else "crash", 0.0 if down else lambda t: 9 * (1 - S(t, .1, SLIDES)), D(lf=claw(.64), rf=claw(.76)))


MOVES = D(takeoff=takeoff, landing=landing, takeoff_run=lambda rig: run_clip(rig, "takeoff_run"), touchdown_run=lambda rig: run_clip(rig, "touchdown_run"), crash=crash, crash_down=lambda rig: crash(rig, True), water_in=water_in)
