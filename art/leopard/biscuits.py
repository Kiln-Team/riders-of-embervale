# SPDX-License-Identifier: MIT
"""What a cat does before it lies down: once round itself with its nose in the straw (`spins`), then it makes biscuits (`kneads`) and lies down out of that (`goes_down`); and a lazy few of them while it lies
(`kneads_lying`). Used by at_home.py.

In `bed_spin` the root stays where it is and every other bone goes round: a paw on the ground stands still in the world, and the animal turns over it."""
import math

import numpy as np

from kit import body as B, follow, home
from kit.act import Curve
from kit.clip import act_clip, flick
from kit.gait import FPS
from kit.space import D, Ry, bump, smooth

TAU = 2 * math.pi
FORE, HIND = ("lf", "rf"), ("lh", "rh")
KNEADS = dict(hip=.99, shoulder=.82, loin=24, chest=-5, z=-.13), dict(neck=-31, head=12)              # the weight back on the hind legs, the breast a little low
ROUND = dict(hip=1.09, shoulder=.88, loin=20, chest=-6, z=0), dict(neck=-46, head=4)                  # the nose just over the straw
BENT = dict(chest_yaw=34, loin_yaw=-42, roll=-3, loin_roll=3)                                     # into a circle to her left
PLACE = dict(lf=(-.05, .06), rf=(-.05, .02), lh=(.03, .12), rh=(.03, .22))                        # where her paws stand as she kneads: (out, ahead) of their rest
EYES = .55


# ------------------------------------------------------------------------------------------------------------------- once round
TURN, SPIN = (.62, 4.10), 4.8                                                                     # seconds: when she goes round, and the whole clip
POINT = (.42, .02)                                                                                # she goes round this point: metres to her left and ahead
ROOM = dict(lf=(0, -.07, -.12), rf=(0, .07, .12), lh=(0, -.14, -.10), rh=(0, .14, .10))          # so that no paw goes through the other: how far in under her it stands, how far out from the point it stands besides, and how far out it swings as it passes
CYCLE, AIR, STEPS = .58, .46, 6                                                                   # a stride, how much of it a paw is in the air, strides
FIRST = dict(lf=.46, rh=.60, rf=.75, lh=.89)                                                      # when each paw leaves the ground for the first time


def posed(h, pose):
    """(how high hips and shoulders are, the fields of neck and head) -> the fields of the trunk"""
    return h.solve(dict(head=1.3, look=0) | pose[0]) | pose[1]


def _way():
    """Seconds -> degrees round, eased over a step at both ends."""
    a, b = TURN
    t = np.linspace(0, SPIN, 961)
    v = np.array([smooth(x, a, a + .8) * (1 - smooth(x, b - .8, b)) for x in t])
    s = np.concatenate([[0], np.cumsum((v[1:] + v[:-1]) / 2)])
    return lambda q: float(np.interp(q, t, 360 * s / s[-1]))


WAY = _way()


def placed(t):
    """Where her place is and how far it is round: (metres to the left, ahead, degrees to the left)."""
    a = WAY(t)
    c, s = math.cos(a * D), math.sin(a * D)
    x, z = POINT
    return x - (x * c + z * s), z - (-x * s + z * c), a


def out_of(way, p):
    x, z, a = way
    c, s = math.cos(a * D), math.sin(a * D)
    return np.array([x + p[0] * c + p[1] * s, z - p[0] * s + p[1] * c])


def into(way, w):
    x, z, a = way
    c, s, q = math.cos(a * D), math.sin(a * D), np.asarray(w) - [x, z]
    return np.array([q[0] * c - q[1] * s, q[0] * s + q[1] * c])


def curved(rig, table, t):
    """{leg: (x, z, yaw)}: where the bent trunk carries what stood under it."""
    b = rig.Trunk()
    for k, c in table.items():
        setattr(b, k, Curve(c)(t))
    fr = B.pose_trunk(rig, b)[1]
    out = {}
    for k, leg in rig.legs.items():
        M = fr[leg.carries]
        S = M[:3, :3] @ leg.S + M[:3, 3]
        yaw = math.atan2(M[0, 2], M[2, 2]) / D
        out[k] = (S - leg.S, yaw)
    return out


def spins(h, T=SPIN):
    rig, st = h.rig, h.stand
    low, end = posed(h, ROUND), posed(h, KNEADS)
    sniff = {**st, **{k: st.get(k, 0) + (low.get(k, 0) - st.get(k, 0)) * .75 for k in {*st, *low}}, "neck": low["neck"] - 3, "head": low["head"] + 3, "neck_yaw": 6, "head_yaw": 4}
    go = {**low, **BENT}
    a, b = TURN
    table = h.between((0, st), (.08, st), (a, sniff), (a + .75, go), (b - .55, go), (T - .2, end), (T, end))
    # the head and the shoulders lead, the hips come after
    table["head_yaw"] = [(0, 0), (.08, 0), (.30, -7), (.58, 14), (1.1, 15), (b - .9, 12), (b - .1, -3), (T, 0)]
    table["neck_yaw"] = [(0, 0), (.08, 0), (.32, -8), (.72, 34), (1.2, 32), (b - .9, 28), (b - .1, -4), (T, 0)]
    table["chest_yaw"] = [(0, st["chest_yaw"]), (.42, 0), (.98, BENT["chest_yaw"]), (b - .95, BENT["chest_yaw"]), (b, -2), (T, 0)]
    table["loin_yaw"] = [(0, st["loin_yaw"]), (.62, 0), (1.35, BENT["loin_yaw"]), (b - .55, BENT["loin_yaw"]), (b + .32, 3), (T, 0)]

    feet, steps = {}, []
    for k, leg in rig.legs.items():
        home_ = np.array([leg.T[0], leg.T[2] + h.feet[k]])
        last = np.array([leg.T[0] + leg.side * PLACE[k][0], leg.T[2] + PLACE[k][1]])
        spans = [(0.0, FIRST[k], home_, 0.0)]
        for n in range(STEPS):
            up = FIRST[k] + n * CYCLE
            on = up + CYCLE * AIR
            off = up + CYCLE if n < STEPS - 1 else T
            if n == STEPS - 1:
                spans.append((on, T, last, 360.0))
            else:
                m = (on + off) / 2
                q, yaw = curved(rig, table, m)[k]
                w = smooth(m, 0, 1.0)
                p = [leg.T[0] - leg.side * ROOM[k][0] + q[0], leg.T[2] + (.02 if k in FORE else .16) + q[2]]
                p = np.array(p)
                p += (p - POINT) / np.hypot(*(p - POINT)) * ROOM[k][1]
                spans.append((on, off, out_of(placed(m), p), WAY(m) + yaw * .8 * w))
            steps.append((k, round(on, 3), .25))
        rows = {n: [] for n in ("x", "y", "z", "yaw", "pitch")}
        for i in range(round(T * FPS) + 1):
            t = i / FPS
            on = next((q for q in spans if q[0] - 1e-9 <= t <= q[1] + 1e-9), None)
            y = p = 0.0
            if on:
                w, yaw = on[2], on[3]
                p = 20 * smooth(t, on[1] - .15, on[1] + .02) if on[1] < T else 0.0                # the heel comes up first
            else:
                q0, q1 = max(q for q in spans if q[1] < t), min(q for q in spans if q[0] > t)
                u = (t - q0[1]) / (q1[0] - q0[1])
                s = smooth(u, 0, 1)
                c = np.array(POINT)                                                               # round the point, not across it
                v0, v1 = q0[2] - c, q1[2] - c
                r = np.hypot(*v0) * (1 - s) + np.hypot(*v1) * s + ROOM[k][2] * math.sin(math.pi * s) ** 1.5
                a0 = math.atan2(v0[0], v0[1])
                turn = (math.atan2(v1[0], v1[1]) - a0) % TAU
                turn = turn if turn < 4.5 else turn - TAU
                w = c + r * np.array([math.sin(a0 + turn * s), math.cos(a0 + turn * s)])
                yaw = q0[3] + (q1[3] - q0[3]) * s
                y, p = (.13 if k in FORE else .09) * math.sin(math.pi * u) ** 1.3, 18.6 * (1 - smooth(u, .35, .9)) + 14 * bump(u, 0, .34, .38, .85) - 6 * bump(u, .7, .92, .93, 1)
            w = into(placed(t), w)
            y += max(0.0, -math.sin(p * D)) * abs(leg.H[2] - leg.T[2])
            for n, v in (("x", w[0] - leg.T[0]), ("z", w[1] - leg.T[2]), ("yaw", yaw - WAY(t)), ("pitch", p), ("y", y)):
                rows[n].append((t, float(v)))
        rows["load"] = [(0, 0)] + [q for s_ in spans[1:] for q in ((s_[0] - .10, -.2), (s_[0] + .08, .7), (s_[0] + .2, .3))]
        rows["lift"] = [(0, 0)] + [q for s_ in spans[1:] for q in ((s_[0] - .14, -.02), (s_[0] + .16, .05))] + [(T, 0)] if k in FORE else [(0, 0)]
        feet[k] = rows

    busy = lambda t: smooth(t, .5, 1.1) * (1 - smooth(t, b - .5, b + .2))

    def live(t, q):
        h.alive(q, t, .8, 2.4)
        w, f = busy(t), TAU * (t - FIRST["lf"]) / CYCLE
        q.chest_roll += 3.0 * w * math.sin(f + .4)
        q.loin_roll += 4.0 * w * math.sin(f + 1.9)
        q.y += .012 * w * math.sin(2 * f)
        q.neck += 2.6 * w * math.sin(TAU * t / 1.15) + 1.2 * w * math.sin(2 * f + 1)
        q.head_yaw += 5 * w * math.sin(TAU * t / 1.55)                                            # the nose wanders over the straw
        q.head += .8 * bump(t, .25, .4, .5, .62) * math.sin(TAU * t / .22)                       # it sniffs
        q.ear_l_yaw += 10 * smooth(t, .2, .5)
        q.ear_r_yaw += 10 * smooth(t, .2, .5)
        q.ear_l += 18 * flick(t, 2.3) + 5 * smooth(t, b, T)
        q.ear_r += 5 * smooth(t, b, T)
        for n in ("ear_l_yaw", "ear_r_yaw"):
            setattr(q, n, getattr(q, n) + 12 * smooth(t, b - .2, T))
    lids = lambda t: .9 * bump(t, 2.0, 2.08, 2.12, 2.3) + EYES * smooth(t, b - .3, T - .05)
    swing = Curve([(0, 0), (.55, 0), (1.55, 1), (b - .5, 1.0), (b + .28, -.42), (T, 0)])

    def tail(t, n):
        """The end goes last: it draws on the circle of her back, and swings past when she stops."""
        late = min(max(t - .028 * n, 0), T) if t < T - .5 else t - .028 * n * (T - t) / .5
        return swing(late) * (7.0 * min(n + 1, 8) + 5.0 * max(0, n - 7))
    free = lambda t: 1 - smooth(t, .0, .42)

    def loose(rig, frames, loop, style, fps, wind):
        follow.run(rig, frames, loop, style, fps, wind)
        h.shut(rig, frames, lids)
        h.hangs(rig, frames, tail, lambda t: 1 - free(t))
        home.as_it_stood(rig, frames, h.was, free)
        for i, f in enumerate(frames):
            x, z, a = placed(i / fps)
            W = np.eye(4)
            W[:3, :3], W[:3, 3] = Ry(a), (x, 0, z)
            for j in f:
                if j != "root":
                    f[j] = W @ f[j]
        return frames
    act = home.Lies(rig, T, table, feet, live, {}, h.skin, soft=.05, clear=True)
    c = act_clip(rig, "bed_spin", act, False, follow.Style(), steps=steps, moments=[dict(kind="exhale", at=.5, strength=.35), dict(kind="exhale", at=2.6, strength=.3), dict(kind="exhale", at=T - .35, strength=.45)], loose=loose)
    for s in c.steps:
        w = out_of(placed(s["at"]), [s["pos"][0], s["pos"][2]])
        s["pos"] = np.array([w[0], 0, w[1]])
    return c


# ------------------------------------------------------------------------------------------------------------------- biscuits
KNEAD = 4.1
PRESSES = (("lf", .74, 1.0), ("rf", 1.33, .85), ("lf", 1.94, 1.12), ("rf", 2.52, 1.0), ("lf", 3.08, .88), ("rf", 3.76, 1.08))     # which paw, when it presses hardest, how hard; the last one waits in the air before it comes down
LANDS, BOTH = .24, .10                                                                            # how long before that it lands, and how long both paws are down
HIGH = .175                                                                                       # metres


def paws_at(rig):
    return {k: {"x": [(0, leg.side * PLACE[k][0])], "z": [(0, PLACE[k][1])]} for k, leg in rig.legs.items()}


def kneads(h, T=KNEAD):
    """The loop begins and ends with both paws down and the weight between them, so that it can follow and be followed."""
    rig = h.rig
    pose = posed(h, KNEADS)
    feet = paws_at(rig)
    for k in FORE:
        z0 = PLACE[k][1]
        ch = {n: [(0, z0 if n == "z" else 0)] for n in ("y", "pitch", "z", "lift", "load", "blade")}
        for i, (leg, at_, big) in enumerate(PRESSES):
            if leg != k:
                continue
            up = PRESSES[i - 1][1] - LANDS + BOTH if i else .06
            on = at_ - LANDS
            m, hold = up + min(.22, .5 * (on - up)), on - .17                                     # it stays up there until then
            hold = max(hold, m + .02)
            ch["y"] += [(up, 0), (m, HIGH * big), (hold, HIGH * big * .97), (on, 0)]
            ch["pitch"] += [(up, 0), (up + .6 * (m - up), 48), (hold, 40), (on - .04, -7), (on, 0)]
            ch["z"] += [(up, z0), (m, z0 - .06), (hold, z0 - .03), (on - .05, z0 + .012), (on, z0)]
            ch["lift"] += [(up, .02), (m, -.04), (on, 0), (at_, .10 * big), (at_ + .30, .03)]
            ch["load"] += [(up, .2), (m, -.7), (on - .05, 1.6), (at_, 2.6 * big), (at_ + .30, .6)]
            ch["blade"] += [(up, 0), (m, 8), (on, 4), (at_, -5 * big), (at_ + .30, -1)]
        for n, q in ch.items():
            q.append((T, q[0][1]))
            q.sort()
            feet[k][n] = [p for i, p in enumerate(q) if i == 0 or p[0] > q[i - 1][0] + 1e-6]
    side = {"lf": 1, "rf": -1}
    rock = Curve([(0, 0)] + [(at_, side[k] * big) for k, at_, big in PRESSES] + [(T, 0)])
    push = Curve([(0, 0)] + [q for k, at_, big in PRESSES for q in ((at_ - .28, 0), (at_, big))] + [(T, 0)])

    def live(t, b):
        g = smooth(t, 0, .25) * (1 - smooth(t, T - .25, T))
        w, late, later = rock(t), rock(t - .07) * g, rock(t - .15) * g
        p = push(t)
        b.x += .055 * w
        b.chest_roll -= 9.0 * w
        b.chest_yaw += 5.0 * late
        b.roll -= 2.0 * w
        b.loin_yaw += 6.0 * later
        b.loin_roll += 4.0 * later
        b.y -= .022 * p
        b.z += .026 * p
        b.chest -= 2.0 * p
        b.neck_yaw -= 6.0 * late
        b.neck -= 3.2 * p
        b.head += 2.0 * p
        b.head_roll += 8.0 * later
        h.alive(b, t, .9, T / 2)
        content(b, t, T)
    tail = lambda t, n: swish(t, T, n)
    lids = lambda t: EYES + .30 * bump(t, .7, 1.4, 2.2, 3.0)
    act = home.Lies(rig, T, h.between((0, pose)), feet, live, {}, h.skin, soft=.04, clear=True)

    def loose(rig, frames, loop, style, fps, wind):
        follow.run(rig, frames, loop, style, fps, wind)
        h.shut(rig, frames, lids)
        return h.hangs(rig, frames, tail)
    return act_clip(rig, "bed_knead", act, True, follow.Style(), steps=[(k, round(at_ - LANDS, 3), .3 * big) for k, at_, big in PRESSES], moments=[dict(kind="exhale", at=1.0, strength=.4), dict(kind="exhale", at=2.95, strength=.4)], loose=loose)


def content(b, t, T):
    """Ears a bit to the side."""
    b.ear_l_yaw += 22
    b.ear_r_yaw += 22
    b.ear_l += 5 + (16 * flick(t, 2.05) if T > 3 else 0)
    b.ear_r += 5


def swish(t, T, n):
    """The end of the tail curls slowly from side to side."""
    s = math.sin(TAU * t / T - .30 * n) - math.sin(-.30 * n)
    return s * (1.2 * n + 2.6 * max(0, n - 4))


# ------------------------------------------------------------------------------------------------------------------- and down
def goes_down(h, T=3.6):
    """bed_down, out of the kneading: the paws stay a moment where they are, then she folds down over them."""
    rig, low, rest = h.rig, h.low, h.rest
    pose = posed(h, KNEADS)
    near = {k: low.get(k, 0) + (rest.get(k, 0) - low.get(k, 0)) * .75 for k in {*low, *rest}}
    table = h.between((0, pose), (.15, pose), (1.15, low), (2.15, near), (T - .5, {**rest, "y": rest.get("y", 0) - .006}), (T, rest))
    feet = {}
    spans = dict(rh=(.18, .50), lh=(.48, .80), lf=(.56, .92), rf=(.86, 1.20))
    for k, (a, b) in spans.items():
        s = rig.legs[k].side
        p, q = (s * PLACE[k][0], PLACE[k][1]), (s * h.paws[k][0], h.paws[k][1])
        feet[k] = {"x": [(0, p[0]), (a, p[0]), (b, q[0])], "z": [(0, p[1]), (a, p[1]), (b, q[1])], "y": [(0, 0), (a, 0), ((a + b) / 2, .07), (b, 0)], "pitch": [(0, 0), (a, 0), (a + (b - a) * .3, 20), (b, 0)]}
    go = dict(lf=(1.18, 1.80), rf=(1.40, 2.10), rh=(1.55, 2.35), lh=(1.80, 2.65))
    limbs = {k: (Curve([(0, 0), (a, 0), (b, 1), (T, 1)]), [(0, h.ways["rest"][k])]) for k, (a, b) in go.items()}

    def live(t, b):
        h.alive(b, t, .8, T)
        e = 1 - smooth(t, .8, T - .6)
        b.ear_l_yaw += 22 * e
        b.ear_r_yaw += 22 * e
        b.ear_l += 5 * e
        b.ear_r += 5 * e
    tail = (*h.tails((.45, "stand"), (T - .15, "rest")), lambda t: 1.0)
    lids = lambda t: EYES * (1 - smooth(t, .3, 1.0)) + .85 * bump(t, 1.7, 1.95, 2.2, 2.7)
    return h.act("bed_knead_down", T, table, live, limbs, tail, lids, feet=feet, steps=[(k, b, .2) for k, (a, b) in spans.items()],
                 moments=[dict(kind="exhale", at=.4, strength=.4), dict(kind="bodyfall", at=2.0, strength=.25), dict(kind="exhale", at=T - .7, strength=.5)])


# ------------------------------------------------------------------------------------------------------------------- lying, half asleep
LAZY = 3.6
SOFTLY = (("rf", .75, .8), ("lf", 1.25, 1.0), ("rf", 1.80, 1.0), ("lf", 2.42, .75))               # which paw, when it is highest, how high


def kneads_lying(h, T=LAZY):
    ways = h.lying("rest")
    lifts, toes = {}, {}
    for k in FORE:
        rows = [(0, 0.0)]
        for leg, at_, big in SOFTLY:
            if leg == k:
                rows += [(at_ - .24, 0.0), (at_, big), (at_ + .26, 0.0)]
        rows.append((T, 0.0))
        up = Curve(rows)
        rest = h.ways["rest"][k]
        curl = [rest[0], rest[1], [rest[2][0], rest[2][1] - .75, rest[2][2] * .8, *rest[2][3:]], [rest[3][0], rest[3][1] - 1.5, rest[3][2] * .6, *rest[3][3:]]]
        ts = np.arange(round(T * FPS) + 1) / FPS
        ways[k] = (lambda t: 1.0, [(float(t), home.turned(rest, curl, max(0.0, up(t)))) for t in ts])
        lifts[k] = lambda t, up=up: .12 * max(0.0, up(t))
        toes[k] = Curve([(0, 0)] + [q for leg, at_, big in SOFTLY if leg == k for q in ((at_ - .24, 0), (at_, -.5), (at_ + .20, 1.2), (at_ + .36, 2.0 * big), (at_ + .60, 0))] + [(T, 0)]) if _rises([0] + [x for leg, at_, _ in SOFTLY if leg == k for x in (at_ - .24, at_, at_ + .2, at_ + .36, at_ + .60)] + [T]) else None
    side = {"lf": 1, "rf": -1}
    rock = Curve([(0, 0)] + [(at_, -side[k] * big) for k, at_, big in SOFTLY] + [(T - .35, 0), (T, 0)])

    def live(t, b):
        h.alive(b, t, 1.0, T)
        w = rock(t)
        b.chest_roll -= 3.5 * w
        b.chest_yaw += 2.0 * w
        b.neck_yaw -= 2.0 * rock(t - .08)
        b.head_roll += 5.0 * rock(t - .12)
        c = bump(t, .1, .7, 2.7, T - .05)
        b.neck -= 5.0 * c
        b.head -= 3.0 * c
        for n, v in (("ear_l_yaw", 18), ("ear_r_yaw", 18), ("ear_l", 5), ("ear_r", 5)):
            setattr(b, n, getattr(b, n) + v * c)
    lids = lambda t: .72 * bump(t, .1, .6, 2.8, T - .05)
    a = home.Lies(h.rig, T, h.between((0, h.rest)), {}, live, ways, h.skin, soft=.05, clear=True, lifts=lifts)
    tail = h.tip("rest", 10.0)

    def loose(rig, frames, loop, style, fps, wind):
        for i, f in enumerate(frames):
            for k in FORE:
                if toes[k]:
                    v = toes[k](i / fps)
                    if abs(v) > 1e-6:
                        rig.legs[k].spread(f, v)
        still = tail[0](0.0), tail[1](0.0)
        return h.loose((lambda t: still[0], lambda t: still[1]), lids)(rig, frames, loop, style, fps, wind)
    return act_clip(h.rig, "bed_knead_low", a, False, follow.Style(), steps=(), moments=[dict(kind="exhale", at=1.6, strength=.35)], loose=loose)


def _rises(x):
    return all(b > a for a, b in zip(x, x[1:]))
