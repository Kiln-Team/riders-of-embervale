# SPDX-License-Identifier: MIT
"""The gryphon in the air. What the wings, the trunk and the legs do in every state, link and move is the pegasus's accepted flight (art/pegasus/anim: fly, link, swoop), read as it is, so that names, lengths and moments are the
same and the mod's flight runs on it unchanged. Here it gets the gryphon's body: an eagle's neck stretched ahead, talons drawn up under the breast, a lion's hind legs that trail behind, each late in its own way, and a long tail that steers.

The clips are level: the mod gives the lean (FlightVelocity.Attitude), about PIVOT, which stands in the description as "flies", "looks", "pivot"."""
import copy
import math

import numpy as np

import talons
from kit import body, follow
from kit.clip import Clip
from kit.space import about, at, euler, mix as between, smooth
from pegasus import fly, ground, gwing, link, stroke, swoop

FPS, TAU, D = 60, 2 * math.pi, dict
PIVOT = np.array([0, 1.9, .02])
fly.R.PIVOT = PIVOT

# ------------------------------------------------------------------------------------------------------------------------- what its own body does in a look
# where a foot hangs, from where it stands, in the frame of breast or hips: fy up, fz ahead; curl: folded back. Left and right never alike
HANG = D(
    cruise=D(lf=D(fy=.52, fz=.20, r=0., curl=26, blade=8), rf=D(fy=.59, fz=.08, r=0., curl=38, blade=4), lh=D(fy=.62, fz=-1.00, curl=52), rh=D(fy=.47, fz=-.86, curl=60)),
    climb=D(lf=D(fy=.54, fz=.27, r=0., curl=28, blade=11), rf=D(fy=.61, fz=.12, r=0., curl=42, blade=6), lh=D(fy=.42, fz=-.92, curl=46), rh=D(fy=.27, fz=-.74, curl=56)),
    dive=D(lf=D(fy=.66, fz=.03, r=0., curl=52, blade=2), rf=D(fy=.70, fz=-.06, r=0., curl=60, blade=0), lh=D(fy=.80, fz=-1.10, curl=62), rh=D(fy=.70, fz=-1.00, curl=68)),
    hover=D(lf=D(fy=.36, fz=.28, r=0., curl=18, blade=10), rf=D(fy=.27, fz=.14, r=0., curl=26, blade=5), lh=D(fy=.22, fz=-.52, curl=34), rh=D(fy=.36, fz=-.28, curl=46)),
    sink=D(lf=D(fy=.22, fz=.32, r=0., curl=2, blade=9), rf=D(fy=.16, fz=.20, r=0., curl=8, blade=5), lh=D(fy=.12, fz=-.34, curl=20), rh=D(fy=.20, fz=-.18, curl=28)),
    brake=D(lf=D(fy=.40, fz=.60, r=0., curl=-22, blade=15), rf=D(fy=.31, fz=.48, r=0., curl=-16, blade=11), lh=D(fy=.28, fz=.02, curl=12), rh=D(fy=.36, fz=.16, curl=20)),
    stoop=D(lf=D(fy=.74, fz=-.08, r=0., curl=66, blade=-2), rf=D(fy=.77, fz=-.15, r=0., curl=72, blade=-4), lh=D(fy=.86, fz=-1.20, curl=74), rh=D(fy=.80, fz=-1.10, curl=80)))
fly.HANG.update(HANG)
swoop.TUCKED.update(lf=D(fy=.76, fz=-.02, r=0., curl=66, blade=2), rf=D(fy=.79, fz=-.09, r=0., curl=72, blade=0), lh=D(fy=.84, fz=-.52, curl=70), rh=D(fy=.88, fz=-.40, curl=76))
CARRIED = D(cruise=(-23., 20.), hover=(-5., -2.), brake=(-3., -4.), stoop=(-31., 29.))      # neck and head on top of what the pegasus does with its own: the eagle's neck stands upright at rest


class Look(fly.Look):
    def __init__(self, legs="cruise"):
        super().__init__(legs)
        self.b.neck, self.b.head = CARRIED[legs]
        self.b.sink = 0.0                                                         # the horse had this once; flap still writes it


fly.Look = Look
SAME = [f for f in ("x", "y", "z", "pitch", "yaw", "roll", "loin", "loin_yaw", "loin_roll", "chest", "chest_yaw", "chest_roll", "neck_yaw", "neck_roll", "head", "head_yaw", "head_roll", "jaw", "breath", "ear_l", "ear_r", "ear_l_yaw", "ear_r_yaw")]


def trunk(rig, q):
    """A look's trunk in the settings of this body."""
    h = q.b
    b = rig.Trunk(**{f: getattr(h, f) for f in SAME})
    b.neck = h.neck + .5 * h.crest
    b.ear_l, b.ear_r = h.ear_l + min(q.wind, 22) * 1.1, h.ear_r + min(q.wind, 22) * 1.1                     # laid back by the wind
    b.tail, b.tail_curl, b.tail_yaw = 31 + .8 * (q.tail - 30), 62 + getattr(q, "curl", 0.0), 1.7 * q.swish
    return b


def steady_head(rig, b, calm):
    """The head stays where the trunk without its bobbing would carry it, but for a share `y`, and goes up `late` metres of itself, after the trunk (as fly.steady_head, with this neck)."""
    c = rig.Trunk(**{k: getattr(b, k) for k in rig.Trunk.FIELDS})
    c.y, c.z, c.pitch, c.chest = calm["at"]
    of = lambda x: body.pose_trunk(rig, x)[1]["head"]
    p, want = rig.p["head"], of(c)
    goal = at(want, p)[1] * (1 - calm["y"]) + at(of(b), p)[1] * calm["y"] + calm.get("late", 0.0)
    for _ in range(4):
        k, now = b.neck, at(of(b), p)[1]
        b.neck = k + 1.0
        g = at(of(b), p)[1] - now
        b.neck = k + float(np.clip((goal - now) / g, -6, 6))
    f, w = of(b)[:3, 2], want[:3, 2]
    b.head += math.degrees(math.atan2(w[1], math.hypot(w[0], w[2])) - math.atan2(f[1], math.hypot(f[0], f[2])))


EASE = .07


def eased(leg, S, F, r):
    """A foot drawn up all the way comes to rest softly: the elbow never runs into its stop, where the leg would freeze while the rest goes on moving."""
    v = F - S
    d, near = float(np.linalg.norm(v)), float(np.linalg.norm(leg._chain(leg.tight, [r * b for b in leg.bends])[1]))
    return S + v * ((near + EASE * float(np.logaddexp(0.0, (d - near) / EASE))) / d)


def picture(rig, q, b):
    """One look as the moves of the joints; the lean is left out."""
    out, fr = body.pose_trunk(rig, b)
    for k, leg in rig.legs.items():
        h = q.legs[k]
        S, n = body.swing_blade(rig, out, fr, leg, h.get("blade", 0.0))
        F = eased(leg, S, at(fr[leg.carries], leg.F + np.array([h.get("fx", 0.0), h["fy"], h["fz"]])), h.get("r", 0.0))
        leg.free(out, S, F, n, h.get("curl", 0.0), h.get("r", 0.0))
    body.settle(rig, out, b.breath)
    out.update(gwing.pose(q.L, q.R, body=out[gwing.CARRIER]))
    return out


def trunks(rig, looks, mean=None):
    """The trunk of every look, heads kept still. mean: what the bobbing goes about; else the middle of these looks."""
    B = [trunk(rig, q) for q in looks]
    m = mean or [float(np.mean([getattr(b, k) for b in B[:-1]])) for k in ("y", "z", "pitch", "chest")]
    for q, b in zip(looks, B):
        if q.steady:
            steady_head(rig, b, D(q.steady, at=m))
    return B


def shapes(rig, looks, loop):
    n = len(looks) - 1
    frames = [picture(rig, q, b) for q, b in zip(looks, trunks(rig, looks))]
    wind = lambda t: looks[min(int(round(t * FPS)), n)].wind
    follow.run(rig, frames, loop, follow.Style(wind=wind), FPS, 0.0)
    return frames


def lean(nose, roll):
    """The lean the mod gives (FlightVelocity.Attitude): nose up and roll to the right, degrees, about the pivot, whose height it keeps."""
    M = about(PIVOT, euler(nose, 0.0, roll))
    M[1, 3] = 0.0
    return M


def mean_lean(looks):
    return [float(np.mean([q.tilt[k] for q in looks[:-1]])) for k in ("pitch", "roll")]


def rocked(frames, looks, orders):
    """What is left of the looks' own lean once the mod has given its part: a little rocking about the saddle."""
    for f, q, o in zip(frames, looks, orders):
        M = np.linalg.inv(lean(*o)) @ fly.tilt_of(q)
        for j in f:
            if j != "root":
                f[j] = M @ f[j]
    return frames


# ------------------------------------------------------------------------------------------------------------------------- states
def soar(t, T, turn, climb):
    """Round and round in rising air: the wings as wide and as far forward as they go, slightly raised, every finger of the hand by itself; the head looks down into the circle, the tail steers."""
    q = Look()
    w1, w2, w3 = fly.wander(T, 91, (1, 2)), fly.wander(T, 92, (1, 2, 3)), fly.wander(T, 93, (4, 5, 7))
    W = D(stroke.STILL, raise_=9.0, sweep=-6.0, twist=4.0, fore_up=2.0, fan=1.13, bend=19.0, trail=6.0, thumb=6.0)
    q.L, q.R = dict(W), dict(W)
    for V, s in ((q.L, 1), (q.R, -1)):
        o = -s * turn                                                       # + on the wing at the outside of the circle
        fly.add(V, raise_=3.5 * o + 1.6 * s * w2(t) + 1.0 * w1(t), sweep=-1.5 * o, twist=3 * o + 1.5 * s * w1(t + 1.1), bend=4 * o + 3.4 * w3(t + .4 * s) + 2.5 * w2(t - .3), hand_up=2.2 * w1(t - .15 + .2 * s), hand_twist=1.6 * w3(t + .6 * s), trail=2.4 * w2(t - .12), fan=.025 * w3(t + .9 * s))
    fly.lean(q, turn, 0.0)
    b = q.b
    b.y += .016 * w2(t)
    b.loin += 2 + 1.4 * w1(t + .4)
    b.chest += 1.5
    b.neck += -6 + 1.2 * w2(t + .3)
    b.head += -1 + 1.0 * w1(t + .8)
    b.neck_yaw += -6 * turn + 3.0 * w2(t + 1.7)
    b.head_yaw += -7 * turn + 5.0 * w1(t + 1.5)
    b.head_roll += -7 * turn + 2 * w2(t + 1.4)
    for j, (k, leg) in enumerate(q.legs.items()):
        x = fly.wander(T, 100 + j, (1, 2))
        leg["fz"] += .05 * x(t)
        leg["fy"] += .035 * x(t + .5) - (.10 if k[1] == "h" else .04)
        leg["curl"] += 7 * x(t + .3)
    banked(q, turn, BANKS["soar"])
    q.tail, q.wind, q.curl = 28 + 5 * w1(t + .2), 9.0, 14 * w2(t + .6)
    q.swish += -11 * turn + 6 * w1(t + .6)
    return q


SOAR = 6.0
STATES = D(fly.STATES)
SWING = D(glide=1.0, flap=.6, flap_hard=.4, hover=.5, brake=.6, stoop=.25)      # how much the hind legs and the tail hang on a slow swing of their own


BANKS = D(glide=1.0, flap=.9, flap_hard=.6, hover=.15, brake=.15, stoop=.35, soar=1.0)


def banked(q, turn, much):
    """In a turn the feet aren't a pair: the inside forearm folds up against the breast, the outside one hangs a little lower and farther out; the hind legs swing to the outside after the hips."""
    w = much * abs(turn)
    into, away = ("rf", "lf") if turn > 0 else ("lf", "rf")
    fly.add(q.legs[into], fy=.085 * w, fz=-.055 * w, curl=26 * w, blade=-5 * w)
    fly.add(q.legs[away], fy=-.09 * w, fz=.05 * w, curl=-10 * w, blade=5 * w)
    fly.add(q.legs["rh" if turn > 0 else "lh"], fy=.05 * w, curl=8 * w)


def look(state, t, turn, climb):
    """A look of a state, with what this body adds: the hind legs and the tail are long and heavy and go their own slow way. t: seconds since the loop began, any."""
    make, T, _, _ = STATES[state]
    t = t % T
    q, k = make(t, T, float(turn), float(climb)), SWING[state]
    a = TAU * t / T
    for leg, late in (("lh", 0.0), ("rh", 1.9)):
        q.legs[leg]["fz"] += .055 * k * math.sin(a - late)
        q.legs[leg]["fy"] += .045 * k * math.sin(a - late - 1.1)
        q.legs[leg]["fx"] = q.legs[leg].get("fx", 0.0) - .07 * turn * -1 * k
        q.legs[leg]["curl"] += 7 * k * math.sin(a - late - 1.8)
    if turn:
        banked(q, turn, BANKS[state])
    q.curl = 11 * k * math.sin(a - .8)
    q.swish += 3.5 * k * math.sin(a + 1.2) - 5 * turn
    return q


MEANS = {}


def settled(rig, state, t, turn, climb):
    """The same with its head already kept still, for looks that are mixed with others."""
    T, k = STATES[state][1], (state, turn, climb)
    if k not in MEANS:
        B = [trunk(rig, look(state, i / 20 * T, turn, climb)) for i in range(20)]
        MEANS[k] = [float(np.mean([getattr(b, f) for b in B])) for f in ("y", "z", "pitch", "chest")]
    q = look(state, t, turn, climb)
    if q.steady:
        b = trunk(rig, q)
        neck, head = b.neck, b.head
        steady_head(rig, b, D(q.steady, at=MEANS[k]))
        q.b.neck += b.neck - neck
        q.b.head += b.head - head
        q.steady = None
    return q


def clip(name, frames, loop, grip=None):
    c = Clip(name, frames, loop, [])
    c.grip = grip
    return c


OPENING = lambda much: D(lf=lambda t: {"open": much, "loose": 1 - much}, rf=lambda t: {"open": much * .85, "loose": 1 - much * .85})


def closing(turn, much=1.0):
    """The toes in a turn: those of the inside foot are the ones that are shut."""
    into = "rf" if turn > 0 else "lf"
    return {k: (lambda t, w=much * abs(turn) * (1 if k == into else -.25): {"loose": .80 - .50 * w, "fist": .20 + .50 * w}) for k in ("lf", "rf")}


def state_clip(rig, name):
    s, x, y = fly.CLIPS[name]
    T = STATES[s][1]
    looks = [look(s, i / FPS, x, y) for i in range(round(T * FPS))]
    looks.append(looks[0])
    frames = shapes(rig, looks, True)
    m = mean_lean(looks)
    frames[-1] = dict(frames[0])
    return talons.over(rig, clip(name, rocked(frames, looks, [m] * len(looks)), True, OPENING(1.0) if s == "brake" else OPENING(.35) if s == "hover" else closing(x, BANKS[s]) if x else None), None)


def soar_clip(rig, name):
    x = -1 if name.endswith("left") else 1
    looks = [soar(i / FPS, SOAR, x, 0) for i in range(round(SOAR * FPS))]
    looks.append(looks[0])
    return talons.over(rig, clip(name, shapes(rig, looks, True), True), None)


# ------------------------------------------------------------------------------------------------------------------------- links and moves out of looks
BEFORE = 1.0                                                                      # seconds flown before the clip, for tail and feathers


def played(rig, make, seconds):
    """make(t) -> the look at t, also before 0. (frames, looks)"""
    n, early = round(seconds * FPS), round(BEFORE * FPS)
    looks = [make((i - early) / FPS) for i in range(early + n + 1)]
    return shapes(rig, looks, False)[early:], looks[early:]


LEANS = {}


def order(rig, state, x, y):
    k = (state, x, y)
    if k not in LEANS:
        T = STATES[state][1]
        LEANS[k] = mean_lean([look(state, i / 24 * T, x, y) for i in range(25)])
    return LEANS[k]


def link_clip(rig, name):
    s, x, y = link.CLIPS[name]
    q = link.LINKS[s]
    t, p, w, over = link.course(s)
    under = {e: link.under(q[e], x, y) if q[e] in fly.STATES else (x, y) for e in "ab"}
    of = {e: (lambda u, e=e: settled(rig, q[e], u, *under[e])) for e in "ab" if q[e] in fly.STATES}
    if s in ("leap_fly", "water_off"):
        import up
        return getattr(up, s)(rig, name, x, y, of["b"], lambda u: smooth(u, 0.0, q["over"]), float(t[-1]))
    if "own" in q:
        make = getattr(swoop, q["own"])
        frames, looks = played(rig, lambda u: make(u, x, y, of["a"], of["b"], q["next"]), float(t[-1]))
    else:
        ta, tb, w = link.times(s)
        rate = lambda T, i: T[0] + i / FPS if i < 0 else T[i]

        def at_(u):
            i = round(u * FPS)
            k = min(max(i, 0), len(w) - 1)
            A, B, v = of["a"](rate(ta, i)), of["b"](rate(tb, i)), float(w[k])
            return swoop.over(A, B, *[v] * 9)
        frames, looks = played(rig, at_, float(t[-1]))
    a, b = (order(rig, q[e], *under[e]) for e in "ab")
    orders = [[(1 - v) * m + v * n for m, n in zip(a, b)] for v in w]
    late = lambda u: smooth(u, .1, q["over"])
    grip = D(lf=lambda u: {"open": late(u), "loose": 1 - late(u)}, rf=lambda u: {"open": .85 * late(u - .06), "loose": 1 - .85 * late(u - .06)}) if q["b"] == "brake" else None
    return talons.over(rig, clip(name, rocked(frames, looks, orders), False, grip), None)


def roll_clip(rig, name):
    def level(t):
        q = settled(rig, "glide", t, 0, 0)
        q.tilt.update(pitch=0.0, roll=0.0, yaw=0.0, lift=0.0)
        return q
    frames, _ = played(rig, lambda t: swoop.roll(t, swoop.ROLLS[name], level), swoop.OVER)
    return talons.over(rig, clip(name, frames, False), None)


TWICE = D(surge_again="surge_up", hit_air_again="hit_air")                        # looks of the mod that show the very same clips


def clips(rig):
    of = lambda make, n: lambda: make(rig, n)
    return D({n: of(state_clip, n) for n in fly.CLIPS}, **{n: of(link_clip, n) for n in link.CLIPS}, **{n: of(roll_clip, n) for n in swoop.ROLLS}, soar_left=of(soar_clip, "soar_left"), soar_right=of(soar_clip, "soar_right"))
