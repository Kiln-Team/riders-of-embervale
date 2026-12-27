# SPDX-License-Identifier: MIT
"""The rider on a bare back, and on one that bucks (taming.py). One hand in the mane, the other one free in the air, the legs round the barrel.

What throws the rider about is the horse's own clip: the seat's way is followed by a small body with weight. The pelvis lies on the back and leaves it when the back falls away faster
than a body falls; the trunk stands on the pelvis like a reed and is left behind by every jerk; the head lags the trunk, the free arm lags both, the lower legs swing. On top of that
comes, for each throw, which way it means to throw (LEANS). All throws begin and end in one pose, the brace, as the horse's own begin and end in the gather.

Space, signs and the solver: rider.py. Imported by it, never by itself."""
import functools
import math
import types

import numpy as np

import mount
import ways

from rig import bump, mat, quat, slerp, smooth
from rider import Score, along, keyed, rmix, sit_still, sit_walk, smooth_all, turn

TAU = 2 * math.pi
G = 9.81
SITS = np.array([0.0, 2.128, .245])                         # the pelvis joint of somebody who sits on the bare back, a hand further forward than in a saddle
MANE = np.array([-.050, 2.244, .582])                       # the left wrist: a fist in the mane, a hand over the withers
FOOT = {-1: np.array([-.505, 1.425, .345]), 1: np.array([.505, 1.425, .345])}         # the toe joint of a leg that hangs round the barrel
SHOULDER = np.array([-.183, .444, -.045])                   # the left arm's root, from the pelvis, in the chest's frame
ARM = .482                                                  # and how far it reaches before it pulls,
PULLS, DRAWN = 54.0, .060                                   # by how many degrees it can pull the trunk forward, and how far the hips up to the withers
SUB = 8
JOIN = .13                                                  # seconds after which a throw has left the brace, and before the end from which it goes back there
CARRIED = (.32, .40)                                       # the same for the free arm, which is flung further and has to be carried back

# the brace: what the rider looks like between two throws. Angles of the world; hand: the free one, from the pelvis; foot: how far the feet are off FOOT
BRACE = dict(lift=0.0, slide=.010, side=0.0, pp=5.0, py=0.0, pr=0.0, cp=23.0, cy=5.0, cr=0.0, hp=3.0, hy=0.0, hr=0.0, slump=7.0, shrug=3.0, hx=.600, hyy=.540, hz=-.040, fz=-.020, fy=0.0, fx=0.0, both=0.0)

# which way each throw means to throw: the trunk's lean, over what its own weight does. pitch: + forward; roll: + to the left; float: how little the rider weighs
LEANS = dict(
    buck=dict(pitch=((0, 0), (.19, -32), (.32, -18), (.49, 38), (.64, 22), (.82, -4), (1.0, 0)), roll=((0, 0), (.36, -9), (.60, 6), (1.0, 0)), light=.40, back=.45),
    buck_left=dict(pitch=((0, 0), (.20, -22), (.38, -4), (.54, 14), (.80, 4), (1.05, 0)), roll=((0, 0), (.15, -12), (.34, 14), (.52, 44), (.68, 26), (.88, -10), (1.05, 0)), light=.42, back=.45),
    buck_up=dict(pitch=((0, 0), (.14, 6), (.40, -27), (.55, -25), (.67, 6), (.77, 36), (.95, 2), (1.10, 0)), roll=((0, 0), (.36, 8), (.56, -8), (.80, 0), (1.10, 0)), light=.50, back=.58),
    buck_hop=dict(pitch=((0, 0), (.20, -14), (.38, -8), (.61, 24), (.80, 0)), roll=((0, 0), (.36, 9), (.58, -6), (.80, 0)), light=.30, back=.40),
)
LEANS["buck_right"] = dict(LEANS["buck_left"], roll=tuple((t, -v) for t, v in LEANS["buck_left"]["roll"]))


def slope(a, dt, round_):
    """The second time derivative of a path (n, ...), a loop's or a single move's."""
    out = np.zeros_like(a)
    if round_:
        q = a[:-1]
        out[:-1] = np.roll(q, -1, 0) - 2 * q + np.roll(q, 1, 0)
        out[-1] = out[0]
    else:
        out[1:-1] = a[2:] - 2 * a[1:-1] + a[:-2]
    return out / dt ** 2


def curb(x, low, high):
    """x, held softly between two values."""
    m, r = (low + high) / 2, (high - low) / 2
    return m + r * math.tanh((x - m) / r)


def tossed(st, lean, rounds=4):
    """What the horse does to the rider: a dict of arrays like BRACE. rounds > 1: the clip begins where it ends, and is run until the rider does so too."""
    n, dt = st.n, 1 / st.fps
    seat = st.soft(st.at(SITS), .014)
    round_ = rounds > 1
    acc = slope(seat, dt, round_)
    acc = np.clip(acc, -32, 32)
    acc = st.soft(acc, .012)
    pitch, roll, yaw = st.soft(st.pitch, .012), st.soft(st.roll, .012), st.soft(st.yaw, .012)
    lp, lr = keyed(st.t, *lean["pitch"]), keyed(st.t, *lean["roll"])
    g = G * lean["light"]
    out = {k: np.zeros(n) for k in BRACE}
    h = v = 0.0                                             # how high over the back, and how fast
    a = dict(cp=[BRACE["cp"], 0.0], cr=[0.0, 0.0], cy=[0.0, 0.0], hp=[BRACE["hp"], 0.0], hr=[0.0, 0.0], hy=[0.0, 0.0], pp=[BRACE["pp"], 0.0], pr=[0.0, 0.0], fz=[0.0, 0.0], sl=[0.0, 0.0], sd=[0.0, 0.0], fold=[0.0, 0.0])
    hand, vh = np.array([BRACE["hx"], BRACE["hyy"], BRACE["hz"]]), np.zeros(3)
    d = dt / SUB

    def spring(k, target, w, z, push=0.0):
        x, u = a[k]
        f = w * w * (target - x) - 2 * z * w * u + push
        u += f * d
        a[k] = [x + u * d, u]
        return f
    for r in range(rounds):
        for i in range(n if r == rounds - 1 else n - 1):
            q = {k: s[0] for k, s in a.items()}
            out["lift"][i] = .19 * math.tanh(h / .19)
            for k in ("cp", "cr", "cy", "hp", "hr", "hy", "pp", "pr", "fz"):
                out[k][i] = q[k]
            out["slide"][i], out["side"][i], out["slump"][i] = q["sl"], q["sd"], q["fold"]
            out["hx"][i], out["hyy"][i], out["hz"][i] = hand
            j = min(i + 1, n - 1)
            for s in range(SUB):
                u = s / SUB
                ay, az, ax = (acc[i, c] * (1 - u) + acc[j, c] * u for c in (1, 2, 0))
                P, Q, Y = pitch[i] * (1 - u) + pitch[j] * u, roll[i] * (1 - u) + roll[j] * u, yaw[i] * (1 - u) + yaw[j] * u
                bp, br = lp[i] * (1 - u) + lp[j] * u, lr[i] * (1 - u) + lr[j] * u
                # the pelvis: it falls, the legs hold it down, the back takes it up
                f = -(g + ay) - 26 * h - 1.6 * v
                v += f * d
                h += v * d
                hit = 0.0
                if h <= 0:
                    hit = -v / d if v < 0 else 0.0           # what the back has to give to stop it
                    h, v = 0.0, 0.0
                own = ay + f + hit if h > 0 or hit else ay
                own = min(max(own, -30), 45)
                held = 1.0 if h <= 0 else math.exp(-h / .03)
                # the trunk on it
                th, ph = math.radians(a["cp"][0]), math.radians(a["cr"][0])
                k = .80 / .50
                fp = spring("cp", 17 + lean["back"] * P + bp, 8.0, .42, math.degrees(k * ((own + g) * math.sin(th) * .8 - az * held * math.cos(th))))
                fr = spring("cr", .45 * Q + br, 7.8, .42, math.degrees(k * ((own + g) * math.sin(ph) * .8 + ax * held * math.cos(ph))))
                spring("cy", .55 * Y + 5, 8.0, .45)
                spring("pp", -2 + .72 * P + .20 * (a["cp"][0] - 17), 17, .75)
                spring("pr", .74 * Q + .20 * a["cr"][0], 17, .75)
                spring("hp", 2 + .42 * a["cp"][0] - 4 + .12 * P, 11.5, .36, -.30 * fp)
                spring("hr", .40 * a["cr"][0], 11.0, .36, -.26 * fr)
                spring("hy", .60 * a["cy"][0] - .25 * a["cr"][0], 9.0, .40)
                spring("fold", 5 + 11.0 * math.tanh((own + g - 6) / 20), 16, .40)
                # slipping on the bare back: down the slope of it, and against the thighs
                spring("sl", .0016 * P, 11, .55, -az * held * .10)
                spring("sd", -.0010 * Q, 11, .55, -ax * held * .10)
                spring("fz", .0085 * P, 11.0, .36, -az * .20)
                # the free arm: carried by the chest, late, and light when everything falls
                D = turn(a["cp"][0], a["cy"][0], a["cr"][0])
                to = D @ np.array([.60, .72, -.16]) + [0, -.08, 0]
                vh += (54 * (to - hand) - 5.4 * vh + np.array([-ax, -own * .30, -az]) * .45) * d
                hand = hand + vh * d
                away = hand - (D @ np.array([.175, .455, -.02]))
                far = np.linalg.norm(away)
                if far > .60:
                    hand = hand - away * (1 - .60 / far) * .25
    for k, lo, hi in (("cp", -38, 64), ("cr", -48, 48), ("hp", -36, 50), ("hr", -30, 30), ("pp", -30, 40), ("pr", -30, 30), ("cy", -30, 30), ("slide", -.07, .09), ("side", -.05, .05), ("fz", -.28, .32)):
        out[k] = np.array([curb(x, lo, hi) for x in out[k]])
    out["lift"] = st.soft(out["lift"], .018)                 # legs and back take up the drop, over three frames instead of one
    for k in ("cp", "cr", "hp", "hr"):
        out[k] = st.soft(out[k], .013)
    out["hx"] = .36 + .05 * np.logaddexp(0, (out["hx"] - .36) / .05)      # beside the head, never across it
    out["shrug"] = 3 + .7 * out["slump"]
    out["fy"] = .35 * out["lift"] + .16 * np.abs(out["fz"])
    out["fx"] = .02 + .55 * out["lift"]
    return out


def mane(st, side=-1):
    """Where a hand holds the mane: the left one; the right one, when it does so too, a hand further up the neck."""
    p = MANE if side < 0 else MANE * [-1, 1, 1] + [0, .015, .085]
    return np.einsum("nab,b->na", st.withers[:, :3, :3], p) + st.withers[:, :3, 3]


def held(st, a, sigma, width=2):
    """A curve that rises before its peaks and falls after them, and never lies under them: what holds the hand on the mane may come early, not too late."""
    n = len(a)
    if a.max() <= 0:
        return a
    return st.soft(np.array([a[max(0, i - width):i + width + 1].max() for i in range(n)]), sigma)


def reached(st, s):
    """The hand in the mane doesn't let go: where the trunk would lean further than the arm is long, the arm pulls it back; and where that isn't enough, it pulls the hips down to the
    back and to the withers. So do both, where both hold it."""
    grip, other = mane(st), mane(st, 1)
    turns = .35 * (1 - s["both"])                           # one arm turns the chest, two don't

    def far(i, x, seat):
        C = turn(s["cp"][i] + x, s["cy"][i] + turns[i] * x, s["cr"][i])
        d = np.linalg.norm(grip[i] - seat - C @ SHOULDER)
        return max(d, np.linalg.norm(other[i] - seat - C @ (SHOULDER * [-1, 1, 1]))) if s["both"][i] > .5 else d

    def least(f, most):
        """The smallest number from 0 to `most` for which f is within the arm's reach."""
        if f(0.0) <= ARM:
            return 0.0
        lo, hi = 0.0, most
        for _ in range(18):
            m = (lo + hi) / 2
            lo, hi = (m, hi) if f(m) > ARM else (lo, m)
        return hi
    seat = place(st, s)
    most = PULLS if "hips" not in s else 1.35 * PULLS if s["cp"].mean() > 0 else 2 * PULLS      # where the hips stay, the arm takes back more of a lean: all of one to the back
    more = held(st, np.array([least(lambda x: far(i, x, seat[i]), most) for i in range(st.n)]), .030)
    if "hips" not in s:
        down = place(st, dict(s, lift=0 * s["lift"], slide=s["slide"] + DRAWN))
        k = held(st, np.array([least(lambda x: far(i, more[i], seat[i] * (1 - x) + down[i] * x), 1.0) for i in range(st.n)]), .030)
        s["lift"], s["slide"] = s["lift"] * (1 - k), s["slide"] + DRAWN * k
    s["pull"] = more
    s["cp"], s["cy"], s["hp"] = s["cp"] + more, s["cy"] + turns * more, s["hp"] + .35 * more
    return grip


def over(line, p):
    """How far the point p (up, ahead) is over or behind the line of the neck, which goes from the withers to the poll; under it: negative."""
    best = None
    for a, b in zip(line[:-1], line[1:]):
        d = b - a
        r = p - a - d * min(max(np.dot(p - a, d) / np.dot(d, d), 0), 1)
        far = np.linalg.norm(r)
        if best is None or far < abs(best):
            best = math.copysign(far, r[0] * d[1] - r[1] * d[0])
    return best


FACE, BREAST = .19, .09                                     # how far the middle of the head, and the front of the chest, stay off the neck's top: the mane is some 6 cm thick


def cleared(st, s):
    """A rider who lies on the neck goes back with it when it comes up: neither the face nor the chest goes into the mane."""
    line, seat, less = st.crest()[:, :, 1:], place(st, s), np.zeros(st.n)
    for i in range(st.n):
        def room(x):
            C, H = turn(s["cp"][i] - x, s["cy"][i], s["cr"][i]), turn(s["hp"][i] - .6 * x, s["hy"][i], s["hr"][i])
            return min(over(line[i], (seat[i] + C @ [0, .536, -.057] + H @ [0, .22, .085])[1:]) - FACE, over(line[i], (seat[i] + C @ [0, .36, .10])[1:]) - BREAST)
        if room(0) < 0:
            lo, hi = 0.0, 75.0
            for _ in range(18):
                m = (lo + hi) / 2
                lo, hi = (m, hi) if room(m) < 0 else (lo, m)
            less[i] = hi
    less = st.soft(less, .035)
    s["cp"], s["hp"], s["pp"] = s["cp"] - less, s["hp"] - .6 * less, s["pp"] - .25 * less


def place(st, s):
    """The pelvis. Under somebody who leans (seated: `under`) the hip joints stay where they are, and it turns about them."""
    if "hips" in s:
        return s["hips"] - tilted(s) @ st.hips
    on = np.array([0 * s["slide"], 0 * s["slide"], s["slide"]]).T + np.array([s["side"], 0 * s["side"], 0 * s["side"]]).T
    P = np.einsum("nab,nb->na", st.M[:, :3, :3], SITS + on) + st.M[:, :3, 3]
    P[:, 1] += s["lift"]
    return P


def tilted(s):
    return np.array([turn(*x) for x in zip(s["pp"], s["py"], s["pr"])])


def between(a, b, w):
    """Two states mixed: w = 0 is a. Either may hold numbers or arrays."""
    return {k: a[k] * (1 - w) + b[k] * w for k in BRACE}


def seated(st, s, under=None):
    """The state on the horse -> the solver's score. under: the score of the same moments without a lean. Hips, knees and feet stay as they are there, whatever the trunk does: Kiln
    blends a lean into it joint by joint, and legs that differ would slide on the horse on the way."""
    sc = Score(st)
    s = {k: np.zeros(st.n) + v for k, v in s.items()}
    if under is not None:
        s["hips"] = under.hips
    if s["both"].any():
        cleared(st, s)
    grip = reached(st, s)
    sc.pelvis = place(st, s)
    sc.hips = sc.pelvis + tilted(s) @ st.hips
    for k in ("pp", "py", "pr", "cp", "cy", "cr", "hp", "hy", "hr", "slump", "shrug"):
        setattr(sc, k, s[k])
    sc.arch = np.zeros(st.n)
    sc.reach = 6 + .25 * np.maximum(s["cp"], 0) + 12 * np.tanh(s.pop("pull") / 12)
    sc.hand = {-1: grip, 1: sc.pelvis + np.array([s["hx"], s["hyy"], s["hz"]]).T}
    sc.on = {-1: np.ones(st.n), 1: np.ones(st.n)}
    both = s["both"]                                        # 1: the free hand holds the mane too, a hand ahead of the left one
    sc.own = {-1: np.zeros(st.n), 1: np.ones(st.n)}
    sc.elbow = {-1: np.array([-.70, -.55, -.42]), 1: np.array([.45, -.62, -.62])}
    if both.any():
        B = both[:, None]
        sc.hand[1], sc.own[1] = sc.hand[1] * (1 - B) + mane(st, 1) * B, 1 - both
        sc.elbow[1] = sc.elbow[1] * (1 - B) + np.array([.70, -.55, -.42]) * B
    sc.fist = np.ones(st.n)
    if under is None:
        legs(st, s, sc)
        sc.stands, sc.sits = tilted(s), np.array([turn(*x) for x in zip(s["cp"], s["cy"], s["cr"])])
    else:
        sc.heel, sc.toe, sc.free, sc.bare, sc.thighs = under.heel, under.toe, under.free, under.bare, under.stands
        sc.elbows = under.sits                               # and the arm in the mane bends the same way: else the fist leaves it between two clips
    sc.give = 0.0
    sc.supple = .05
    return sc


def legs(st, s, sc):
    sc.heel = np.zeros(st.n) - 7.0
    for f in (-1, 1):
        off = np.array([f * s["fx"], s["fy"], s["fz"]]).T
        sc.toe[f] = np.einsum("nab,nb->na", st.M[:, :3, :3], FOOT[f] + off) + st.M[:, :3, 3]
        sc.free[f] = np.ones(st.n)
        sc.bare[f] = np.array([f * .62, .30, 1.0])


NOTES = {}                                                  # how far each throw goes: for the check of a film


# ------------------------------------------------------------------------------------------------------------------- the player leans against it
# What a full lean of the keys adds to any state on the horse, for a rider who sits. The player sees it from behind and a little above, small, on a horse that throws itself about: so the
# four have to be four outlines, not four angles. Right: the trunk hangs out over the horse's right side, the free arm low like the lower wing. Left: the trunk hangs out to the left, the free
# arm high over it. Ahead: flat down to the mane, which both hands hold: small, and no arm in the air. Back: tall, the shoulders behind the hips, the arm thrown up. Hips, knees and feet are the
# same in all five. The player's graph blends five clips of the same length by two numbers of ours, "side" and "ahead" (src/Wild/WildPoses.cs): the one without a word, and these four. So each leans
# from its first frame to its last, and all of it is a function of the state alone: where a throw begins and ends in the brace, its leaning clip does so in the leaning pause.
TOWARDS = dict(right=(1, 0), left=(-1, 0), ahead=(0, 1), back=(0, -1))
LEAN_SIDE = dict(pr=-5.0, cr=-42.0, cy=6.0, hr=-13.0)                                     # to the right; to the left is its mirror
LEAN_ON = dict(pp=20.0, cp=56.0, cy=-6.0, hp=30.0, slump=6.0, both=1.0)                   # ahead: both hands in the mane, the chest down to it
LEAN_BACK = dict(pp=-15.0, cp=-48.0, cy=14.0, hp=8.0, slump=-3.0)                       # back: as far as the arm in the mane lets the trunk go, so its shoulder comes ahead
FREE = dict(right=(.24, -.42, .02), left=(-.36, .42, .02), ahead=(0, 0, 0), back=(-.14, .40, -.06))       # where the free hand goes: right, up, ahead
BENDS = dict(cp=(-42, 74), cr=(-46, 46), hp=(-40, 54), hr=(-34, 34), pp=(-34, 44))      # a throw and a lean the same way don't add up beyond this
ELBOW = .565                                                # how far the free hand gets from its shoulder before the arm is straight
AGAINST = dict(buck="back", buck_left="right", buck_right="left", buck_up="ahead")       # which lean holds a rider best in which throw,
HOLDS = .42                                                 # and how much less of the throw they take then


def leant(s, to):
    """The state `s` of a rider who leans `to` (a name of TOWARDS) as far as the keys go."""
    r, a = TOWARDS[to]
    n = len(s["cr"])
    out = {k: np.zeros(n) + v for k, v in s.items()}
    for d, w in ((LEAN_SIDE, r), (LEAN_ON if a > 0 else LEAN_BACK, abs(a))):
        for k, v in d.items():
            out[k] = out[k] + v * w
    for k, (lo, hi) in BENDS.items():
        out[k] = np.array([curb(x, lo, hi) for x in out[k]])
    for k, v in zip(("hx", "hyy", "hz"), FREE[to]):
        out[k] = out[k] + v
    for i in range(n):
        root = turn(out["cp"][i], out["cy"][i], out["cr"][i]) @ np.array([-SHOULDER[0], SHOULDER[1], SHOULDER[2]])
        away = np.array([out[k][i] for k in ("hx", "hyy", "hz")]) - root
        far = float(np.linalg.norm(away))
        away *= .015 * np.logaddexp(0, (far - ELBOW) / .015) / far
        out["hx"][i], out["hyy"][i], out["hz"][i] = out["hx"][i] - away[0], out["hyy"][i] - away[1], out["hz"][i] - away[2]
    return out


def throw(name, to=None):
    """The rider in the throw `name`; `to`: leaning that way all along (TOWARDS)."""
    def part(st, stride):
        T = st.t[-1]
        w = smooth_all(st.t, 0, JOIN) * (1 - smooth_all(st.t, T - JOIN - .03, T))
        free = tossed(st, LEANS[name])
        s = between(BRACE, free, w)
        a = smooth_all(st.t, 0, CARRIED[0]) * (1 - smooth_all(st.t, T - CARRIED[1], T))
        for k in ("hx", "hyy", "hz"):
            s[k] = BRACE[k] * (1 - a) + free[k] * a
        under = seated(st, s) if to else None
        if to:
            if AGAINST.get(name) == to:
                s = {k: v if k in ("lift", "pr") else BRACE[k] + (v - BRACE[k]) * (1 - HOLDS) for k, v in s.items()}
            s = leant(s, to)
        sc = seated(st, s, under)
        NOTES[name] = {k: (round(float(np.min(v)), 2), round(float(st.t[np.argmin(v)]), 2), round(float(np.max(v)), 2), round(float(st.t[np.argmax(v)]), 2)) for k, v in dict(lift=s["lift"], cp=sc.cp, cr=sc.cr, hp=sc.hp, slump=s["slump"], fz=s["fz"], slide=s["slide"]).items()}
        return sc
    return part


def braced(st, stride, to=None):
    """Between two throws: held breath, small quick corrections, the free arm feeling for the balance."""
    T, t = st.t[-1], st.t
    s = dict(BRACE)
    b = np.sin(TAU * 2 * t / T)
    c = np.sin(TAU * t / T)
    s["cp"] = s["cp"] - 2.2 * b + .5 * (st.soft(st.pitch, .03) - st.pitch[0])
    s["shrug"] = s["shrug"] + 2.0 * b
    s["cr"] = s["cr"] + 3.0 * c + .5 * (st.soft(st.roll, .03) - st.roll[0])
    s["pr"] = .8 * (st.roll - st.roll[0])
    s["hp"] = s["hp"] + 2.0 * b
    s["hy"] = s["hy"] + 4 * c
    s["hx"] = s["hx"] + .020 * c
    s["hyy"] = s["hyy"] + .030 * b - .020 * c
    s["hz"] = s["hz"] + .015 * b
    return seated(st, leant(s, to), seated(st, s)) if to else seated(st, s)


# ------------------------------------------------------------------------------------------------------------------- calm on the bare back
def bare(part):
    """A part written for the saddle, on the bare back: deeper, the legs hang, the left hand lies on the mane."""
    def on_it(st, stride, *more):
        sc = part(st, stride, *more)
        sc.pelvis = sc.pelvis + np.einsum("nab,b->na", st.M[:, :3, :3], SITS - np.array([0.0, 2.198, .196]))
        grip = np.einsum("nab,b->na", st.withers[:, :3, :3], MANE + [0, .015, -.045]) + st.withers[:, :3, 3]
        sc.on[1] = np.zeros(st.n)                            # there are no reins: the right hand lies on the thigh
        sc.hand[-1] = grip
        legs(st, dict(fx=np.zeros(st.n), fy=np.zeros(st.n), fz=np.zeros(st.n)), sc)
        return sc
    return on_it


def begins(st, stride):
    """The horse's head comes up, its back humps: the rider sits up, takes hold of the mane, sinks forward, and the free arm goes out."""
    t = st.t
    sit = bare(sit_still)(st, stride)
    end = seated(st, dict(BRACE))
    start = smooth_all(t, .02, .16) * (1 - smooth_all(t, .24, .46))
    k = smooth_all(t, .20, .66)
    sit.cp = sit.cp - 7 * start
    sit.hp = sit.hp - 5 * start
    return passing(sit, end, k, right=smooth_all(t, .22, .62), left=smooth_all(t, .08, .30), over=np.array([.12, .16, .10]))


def passing(a, b, k, right, left, over=np.zeros(3)):
    """From one score to another; the hands in their own time, the right one in a bow over `over`."""
    n = len(k)
    K = k[:, None]
    for f in ("pp", "py", "pr", "cp", "cy", "cr", "hp", "hy", "hr", "slump", "shrug", "arch", "reach", "heel", "fist"):
        setattr(a, f, (np.zeros(n) + getattr(a, f)) * (1 - k) + (np.zeros(n) + getattr(b, f)) * k)
    a.pelvis = a.pelvis * (1 - K) + b.pelvis * K
    for s, w in ((-1, left), (1, right)):
        # a hand that lies on the thigh has a place of its own there (`on` = 0): it is lifted off it, not the target moved
        mid = np.outer(np.sin(np.pi * np.clip(w, 0, 1)), over) if s == 1 else 0
        lay = (np.asarray(a.on[s]) == 0).all()
        a.hand[s] = (b.hand[s] if lay else a.hand[s] * (1 - w[:, None]) + b.hand[s] * w[:, None]) + mid
        a.on[s] = a.on[s] * (1 - w) + b.on[s] * w
        a.own[s] = a.own[s] * (1 - w) + b.own[s] * w
        a.elbow[s] = np.asarray(a.elbow[s]) * (1 - w[:, None]) + np.asarray(b.elbow[s]) * w[:, None]
        a.toe[s] = a.toe[s] * (1 - K) + b.toe[s] * K
        a.free[s] = np.ones(n)
    a.give, a.supple = 0.0, .06
    return a


PATS = (2.18, 2.52, 2.86)


def calms(st, stride):
    """It stands. The rider waits for the next throw, understands that there is none, breathes out and sits up; bends down and pats the neck three times; sits up again."""
    t = st.t
    a = seated(st, dict(BRACE))
    b = bare(sit_still)(st, stride)
    k = smooth_all(t, .50, 1.30)
    out = passing(a, b, k, right=np.zeros(st.n), left=np.zeros(st.n))
    low = smooth_all(t, 1.62, 2.12) * (1 - smooth_all(t, 3.02, 3.62))
    sigh = np.array([bump(v, .95, 1.25, 1.35, 1.75) for v in t])
    out.cp = out.cp + 27 * low - 5 * sigh
    out.pp = out.pp + 12 * low
    out.cy = out.cy - 13 * low
    out.cr = out.cr - 5 * low
    out.hp = out.hp + 9 * low + 6 * np.array([bump(v, .7, 1.0, 1.4, 1.7) for v in t]) - 3 * sigh
    out.hy = out.hy + 7 * low
    out.slump = out.slump + 5 * low + 4 * sigh
    # the free arm comes down to the thigh, goes to the neck, pats, and comes back
    neck = np.einsum("nab,b->na", st.neck[:, :3, :3], PAT) + st.neck[:, :3, 3]
    beat = np.zeros(st.n)
    for p in PATS:
        beat += np.array([bump(v, p - .17, p - .08, p - .06, p) for v in t])
    neck = neck + np.outer(beat, [.055, .060, -.012])
    down, go, back = smooth_all(t, .62, 1.22), smooth_all(t, 1.66, 2.10), smooth_all(t, 3.02, 3.56)
    G_ = (go * (1 - back))[:, None]
    air = out.hand[1]
    out.hand[1] = air * (1 - smooth_all(t, 1.40, 1.70))[:, None] + neck * smooth_all(t, 1.40, 1.70)[:, None]
    out.on[1] = np.maximum(1 - down, G_[:, 0])
    out.own[1] = np.ones(st.n)
    out.fist = 1 - .85 * smooth_all(t, .6, 1.0) * (1 - smooth_all(t, 3.5, 4.0))
    # the left hand rests on the mane, lighter
    return out


PAT = np.array([.150, 2.300, .860])                         # the right wrist beside the crest, on the neck's lowest part

# ------------------------------------------------------------------------------------------------------------------- getting on
# without a stirrup: both feet push off, the hands lie in the mane and on the back and pull, the near leg trails up along the ribs (seconds after `ready`, x, y, z; the left side)
CLIMB = types.SimpleNamespace(sit=bare(sit_still), near=((.32, -.80, .30, .16), (.46, -.76, .72, .10), (.60, -.68, 1.06, .16), (.78, -.60, 1.30, .26), (.96, -.54, 1.40, .32)),
                              hands=((-.04, 2.215, .590), (.10, 2.075, .020), (-.10, 2.225, .600), (-.24, 2.050, .000)))

# ------------------------------------------------------------------------------------------------------------------- thrown off
FALLEN = dict(lands=ways.FALLS["lands"], up=ways.FALLS["stands"])           # when the body hits the ground, and when it stands


def fall_place(side):
    """seconds -> (place, yaw) of the player on the way down to `side` (-1 left): ways.Fall, in the pictures of a clip."""
    way = ways.Fall(side)
    f = [way.at(i / 60) for i in range(361)]
    return lambda t: f[min(int(round(t * 60)), len(f) - 1)]


def turned(t, keys, sigma=.035):
    """Turns through (seconds, pitch, yaw, roll) keys, the short way between any two, and round the corners."""
    fine = np.arange(-.25, t[-1] + .25, 1 / 240)
    x = [k[0] for k in keys]
    q = [quat(turn(*k[1:])) for k in keys]
    out = np.zeros((len(fine), 4))
    for i, v in enumerate(fine):
        if v <= x[0] or v >= x[-1]:
            out[i] = q[0] if v <= x[0] else q[-1]
        else:
            j = int(np.searchsorted(x, v, "right")) - 1
            out[i] = slerp(q[j], q[j + 1], (v - x[j]) / (x[j + 1] - x[j]))
        if i and out[i] @ out[i - 1] < 0:
            out[i] = -out[i]
    k = np.arange(-30, 31)
    w = np.exp(-.5 * (k / (240 * sigma)) ** 2)
    out = np.array([np.convolve(np.pad(out[:, c], 30, mode="edge"), w / w.sum(), "valid") for c in range(4)]).T
    out /= np.linalg.norm(out, axis=1)[:, None]
    return np.array([mat(out[int(round((v + .25) * 240))]) for v in t])


def angles(M):
    """Turns -> pitch, yaw, roll of rider.turn."""
    p = np.degrees(np.arcsin(np.clip(-M[:, 1, 2], -1, 1)))
    return p, np.degrees(np.arctan2(M[:, 0, 2], M[:, 2, 2])), np.degrees(np.arctan2(M[:, 1, 0], M[:, 1, 1]))


def thrown_off(s):
    """s: -1 to the left, 1 to the right. Up off the back, over it with the legs behind, down on the shoulder and the hip, on over onto the back; there the rider lies a moment, sits up, gets the feet
    under and stands, facing the horse. Written for the left."""
    near, far, m = s, -s, -s

    def part(st, stride):
        t = st.t
        sc = seated(st, dict(BRACE))
        sc.supple = .07
        way = fall_place(s)
        placed = [way(v) for v in t]
        sc.place = (np.array([p for p, _ in placed]), np.array([y for _, y in placed]))
        X = lambda *k: [(q[0], m * q[1], *q[2:]) for q in k]            # written as for the left: x to the left is negative
        from_ = lambda a: (0, m * a[0][0], a[0][1], a[0][2])
        hold = 1 - smooth_all(t, .0, .10)
        D, U = FALLEN["lands"], FALLEN["up"]
        p0 = from_(sc.pelvis)
        P = along(t, *X(p0, (.10, -.09, 2.245, .30), (.22, -.32, 2.345, .345), (.36, -.61, 2.225, .39), (.50, -.90, 1.875, .43), (.62, -1.14, 1.385, .46), (.72, -1.33, .855, .48), (D, -1.46, .345, .49),
                        (.90, -1.575, .205, .50), (1.06, -1.65, .150, .50), (1.38, -1.67, .138, .50), (1.62, -1.65, .140, .50), (1.80, -1.58, .185, .50), (1.98, -1.45, .39, .50), (2.18, -1.35, .68, .50), (2.42, -1.31, .945, .50), (U, -1.30, .985, .50), (9, -1.30, .985, .50)))
        sc.pelvis = P
        Y = 72
        k = lambda *q: [(a, b, m * c, m * d) for a, b, c, d in q]
        lie = lambda a: (a, 0, 90)                                       # on the back, the head away from the horse
        Dp = turned(t, k((0, BRACE["pp"], 0, 0), (.12, -6, 0, 13), (.30, 4, 6, 44), (.50, 11, 12, 76), (.70, 4, 8, 96), (D, -6, 4, 99), (.94, -48, 0, 92), (1.10, *lie(-84)), (1.40, *lie(-86)), (1.60, -52, 88, 0), (1.80, -16, 82, 0), (1.98, 22, 76, 0),
                           (2.18, 31, Y, 0), (2.42, 10, Y, 0), (U, 0, Y, 0), (9, 0, Y, 0)))
        Rc = turned(t, k((0, BRACE["cp"] - BRACE["pp"], BRACE["cy"] * m, 0), (.12, -20, 4, 8), (.32, 16, 6, 18), (.55, 30, 10, 10), (.74, 26, 8, -12), (.90, 8, 0, -10), (1.08, -6, 0, 0), (1.32, 0, 0, 0), (1.56, 34, 0, 0), (1.80, 24, -8, 0), (1.98, 26, -4, 0),
                           (2.18, 18, 0, 0), (2.42, 6, 0, 0), (U, 2, 0, 0), (9, 2, 0, 0)))
        Rh = turned(t, k((0, BRACE["hp"] - BRACE["cp"], 0, 0), (.12, 14, 0, -6), (.32, 12, 0, -20), (.55, 22, -6, -22), (.76, 30, 0, -26), (.88, 12, 0, 12), (1.02, 16, 0, 0), (1.20, -4, 14, 0), (1.42, 6, -8, 0), (1.60, 26, 0, 0), (1.80, 4, 0, 0), (2.0, -30, 0, 0),
                           (2.2, -30, 0, 0), (2.45, -8, 0, 0), (U, -2, 0, 0), (9, -2, 0, 0)), .045)
        Dc = Dp @ Rc
        Dh = Dc @ Rh
        sc.pp, sc.py, sc.pr = angles(Dp)
        sc.cp, sc.cy, sc.cr = angles(Dc)
        sc.hp, sc.hy, sc.hr = angles(Dh)
        blow = np.array([bump(v, D - .02, D + .06, D + .12, D + .32) for v in t])
        sc.slump = BRACE["slump"] * hold + 8 * blow + 7 * np.array([bump(v, 1.42, 1.62, 1.95, 2.3) for v in t])
        sc.shrug = BRACE["shrug"] * hold + 7 * blow
        sc.reach = 6 + 6 * blow
        # the legs: the far one comes up and over the horse's back, both fly after the body, drop, and are pulled in under it
        a = (Y * math.pi / 180)
        ahead, right = np.array([math.sin(a), 0, math.cos(a)]), np.array([math.cos(a), 0, -math.sin(a)])
        stand = lambda sign: np.array([-1.30, .035, .50]) + right * sign * .15 + ahead * .085
        n1, f1 = stand(-1), stand(1)
        sc.toe[near] = along(t, *X(from_(sc.toe[near]), (.10, -.60, 1.50, .33), (.24, -.74, 1.74, .47), (.40, -.86, 1.80, .62), (.55, -.92, 1.52, .72), (.68, -.94, 1.10, .74), (D, -.92, .72, .72), (.92, -.88, .34, .70), (1.03, -.90, .125, .68), (1.12, -.90, .150, .68), (1.22, -.90, .105, .68), (1.44, -.90, .105, .68),
                              (1.60, -1.02, .150, .66), (1.76, n1[0], .040, n1[2]), (9, *n1)))
        sc.toe[far] = along(t, *X(from_(sc.toe[far]), (.10, .60, 1.72, .18), (.22, .42, 2.34, -.06), (.34, .02, 2.66, -.06), (.48, -.46, 2.46, .10), (.60, -.76, 1.96, .22), (.72, -.90, 1.36, .30), (.84, -.90, .82, .34), (.97, -.84, .36, .35), (1.09, -.86, .115, .34), (1.18, -.86, .140, .34), (1.28, -.86, .105, .34), (1.42, -.88, .110, .34),
                             (1.56, -.98, .330, .36), (1.72, -1.12, .120, .33), (1.82, f1[0], .040, f1[2]), (9, *f1)))
        flat = turn(0, m * Y)
        for f, down in ((near, 1.76), (far, 1.82)):
            sc.free[f] = np.ones(st.n)
            sc.bare[f] = np.array([f * .50, .25, 1.0])
            sc.tip[f] = along(t, (0, 0), (.20, -22), (.60, -30), (1.0, -24), (1.40, -22), (down, -2), (U, -2), (9, -2))
        on = smooth_all(t, 1.52, 1.76)
        sc.facing = np.array([rmix(a_, flat, w) for a_, w in zip(Dp, on)])
        # the arms: the near one goes ahead to the ground, the far one flails over; both slap down beside the body, push it up, lie on the knee and hang
        hang = lambda sign: P + (np.outer(np.ones(st.n), right * sign * .325 + ahead * .05) * [m, 1, 1]) + [0, .015, 0]
        lay = {near: ((.20, -.62, 2.42, .74), (.42, -1.32, 1.98, .92), (.62, -1.86, 1.10, .94), (.76, -2.02, .36, .90), (.86, -2.06, .085, .90), (1.40, -2.06, .085, .92), (1.58, -1.98, .085, .86), (1.78, -1.86, .085, .80), (1.92, -1.66, .28, .76)),
               far: ((.16, .30, 3.02, .14), (.32, -.18, 3.10, -.05), (.52, -1.00, 2.52, -.08), (.70, -1.62, 1.52, .02), (.86, -1.94, .62, .06), (1.00, -2.02, .090, .04), (1.10, -2.02, .120, .04), (1.20, -2.02, .085, .04), (1.40, -2.00, .090, .06), (1.58, -1.60, .46, .24), (1.78, -1.33, .62, .34), (1.98, -1.22, .60, .36))}
        for f in (near, far):
            keys = X(from_(sc.hand[f]), *lay[f])
            free = along(t, *keys, (9, *keys[-1][1:]))
            w = smooth_all(t, keys[-1][0] - .02, 2.45)[:, None]
            sc.hand[f] = free * (1 - w) + hang(-1 if f == near else 1) * w
            sc.own[f] = smooth_all(t, 0, .10) if f == -1 else np.ones(st.n)
            sc.elbow[f] = np.array([f * .60, -.45, -.55]) * (1 - w) + np.array([f * .45, .05, -1.0]) * w
        sc.fist = 1 - .72 * smooth_all(t, .04, .16)
        return sc
    return part


# name: (the horse clips under it, one after the other, with how often; the part; loop)
CLIPS = dict(
    bare_sit=((("idle", 1),), bare(sit_still), True),
    bare_walk=((("walk", 1),), bare(sit_walk), True),
    bare_in=((("buck_in", 1),), begins, False),
    bare_set=((("buck_set", 1),), braced, True),
    **{f"bare_{n[5:]}": (((n, 1),), throw(n), False) for n in ("buck_left", "buck_right", "buck_up", "buck_hop")},
    bare_won=((("buck_won", 1),), calms, False),
    bare_off_l=((("buck_set", 1),), thrown_off(-1), False),
    bare_off_r=((("buck_set", 1),), thrown_off(1), False),
    **{f"bare_on_{'l' if s < 0 else 'r'}{w['name']}": ((("idle", 1),), mount.up(s, w, CLIMB), False) for s in (-1, 1) for w in ways.WALKS if "round" not in w},
)
CLIPS["bare_buck"] = ((("buck", 1),), throw("buck"), False)
for _to in TOWARDS:                                         # the same throws and the same pause, leaning: "bare_left_to_right" is the throw to the left, held by leaning right
    CLIPS[f"bare_set_to_{_to}"] = ((("buck_set", 1),), functools.partial(braced, to=_to), True)
    for _n, _q in dict(bare_buck="buck", bare_left="buck_left", bare_right="buck_right", bare_up="buck_up", bare_hop="buck_hop").items():
        CLIPS[f"{_n}_to_{_to}"] = (((_q, 1),), throw(_q, _to), False)
# Seconds of a clip that is not as long as the horse's under it.
SECONDS = {**{f"bare_off_{q}": FALLEN["up"] for q in "lr"}, **{f"bare_on_{q}{w['name']}": mount.seconds(f"saddle_up_{q}{w['name']}") for q in "lr" for w in ways.WALKS if "round" not in w}}
ONCE = ("bare_in", "bare_won", *SECONDS)                    # These end in another pose than they began in. The game holds the last picture until the next pose comes (src/Wild/WildPoses.cs: Loop = false).
PLACE = {"bare_off_l": fall_place(-1), "bare_off_r": fall_place(1)}      # the player's own place, where it isn't on the horse
