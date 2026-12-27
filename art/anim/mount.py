# SPDX-License-Identifier: MIT
"""Getting on and off: the walk to the stirrup, the climb and the way down, for both sides. One clip for each length of walk (mounts/horse.json, "mounting").

The player's own place moves while a clip runs, and the clip hangs on that place: so everything here is written in the horse's own space, on the way the place takes
(ways.py), and `rider.play` takes the place out again. For the walk that way is a straight line towards the saddle; the server bends it to where the player really comes from. A foot that stands slides where it bends: so the longest walks,
round a tail and a hind leg, are laid on the bent way itself, each from the spot its "round" says (Laid), and the server takes the one from nearest by.
Written for the left side; the right one is its mirror. `near` is the horse's side the rider is on, `far` the other one. Imported by rider.py, never by itself."""
import math

import numpy as np

import ways
from rig import HORSE, smooth
import rider
from rider import Ry as rider_turn
from rider import along, sit_still, smooth_all

TAIL = {"up": 0.8, "down": 3.0}                             # seconds a clip goes on after its end: a pose loops, and the next one may come late
REACH = .50                                                 # metres the body may be ahead of a planted foot
ANKLE = .035                                                # the toe joint's height over the ground on a flat foot
# The points below are written on the horse. On another animal those near the ground go with the place where the rider stands, those at the saddle with its seat, those between with both. For
# each part of the body: how high it is on somebody who stands, and how high on somebody who sits on the horse.
HIPS, FEET, HANDS = (.97, 2.198), (ANKLE, 1.458), (1.00, 2.03)
# For somebody who holds on elsewhere than on a horse (clinger.py sets it while its clips are made): places on that animal itself, for the left side: "front", "rear": the saddle's near edge;
# "near", "far": what each hand takes next; "past": how the far hand gets round the hip; "rest": (st, hand) -> where that hand is on somebody who sits.
HOLDS = None


def flat(yaw):
    a = math.radians(yaw)
    return np.array([math.cos(a), 0, -math.sin(a)]), np.array([math.sin(a), 0, math.cos(a)])          # to the right, ahead


def elbows(at_work, h, w):
    """An arm that hangs or swings has its elbow behind it; one that holds the saddle has it out and down."""
    w = w[:, None]
    return np.asarray(at_work) * (1 - w) + np.array([h * .45, .05, -1.0]) * w


class Side:
    """The mirror: `s` is -1 on the left (as written) and 1 on the right."""

    def __init__(self, s, here=(0, 0), horse=(0, 0)):
        """here, horse: where the rider stands beside this animal and beside the horse, x and z on the left side."""
        self.s, self.near, self.far, self.m = s, s, -s, -s
        self.low = np.array([here[0] - horse[0], 0, here[1] - horse[1]])
        self.high = ways.SEAT - HORSE["seat"]["place"]
        self.moved = np.zeros(3)                            # how far from there its seat is in this clip, from the left side (follows)

    def follows(self, st):
        """An animal that doesn't stand as it does in `idle`: everything at the seat goes with it."""
        moved = (st.at(rider.DIP)[-1] - rider.DIP - ways.LIFT) * [self.m, 1, 1]
        self.high, self.moved = self.high + moved - self.moved, moved

    def fit(self, part, a):
        a = np.asarray(a, float)
        w = min(max((a[1] - part[0]) / (part[1] - part[0]), 0), 1)
        return a + self.low * (1 - w) + self.high * w if self.low.any() or self.high.any() else a

    def swung(self, a):
        """A point of the foot that goes over the back. Less far back where legs or a tail stand close behind (ways.SWING)."""
        q, k = self.fit(FEET, a), ways.SWING
        if k != 1:
            q = q + [0, 0, (min(q[2] - ways.SEAT[2] - self.moved[2], 0)) * (k - 1)]
        return q * [self.m, 1, 1]

    def at(self, a, part=None):
        return (self.fit(part, a) if part else np.asarray(a, float)) * [self.m, 1, 1]

    def keys(self, *k, part=None):
        """(t, x, y, z) keys, mirrored."""
        return [(q[0], *self.at(q[1:], part)) for q in k]


def knees(sc, side, up=None, down=None, walk=None):
    """Round a wide back the knees have to go outside, not through it. With a third entry, [from, to] in seconds after the walk, they turn that way only then: they walk like anybody's before, and land like anybody's.
    up: seconds after the walk; down: seconds from the start of the way down."""
    K, sc.hinge = ways.KNEES, ways.HINGE
    sc.lets_go = None if not ways.HINGE else np.ones(len(down)) if up is None else smooth_all(up, .30, .46)      # not on the way to its first hold: there it reaches out for it
    if K and len(K) > 2:
        w = (along(down, (.56, 1), (.76, 0)) if up is None else along(up, (K[2][0], 0), (K[2][1], 1)))[:, None]
        for f, q in ((side.near, K[0]), (side.far, K[1])):
            q = np.array([f, 1, 1]) * q
            sc.bare[f] = sc.bare[f] / np.linalg.norm(sc.bare[f]) * (1 - w) + q / np.linalg.norm(q) * w
    elif K:
        sc.bare = {side.near: np.array([side.near, 1, 1]) * K[0], side.far: np.array([side.far, 1, 1]) * K[1]}


def higher(t, path, much, *keys):
    """A way over a back that is wide for its height: raised by `much` metres where the keys say 1."""
    return path + np.outer(along(t, *keys), [0, much, 0]) if much else path


def outside(side, t, path, much, *keys):
    """Round the rim of a wide shell: further out by `much` metres where the keys say 1."""
    return path + np.outer(along(t, *keys), [-side.m * much, 0, 0]) if much else path


def beside(sc, side, w):
    """Between two legs of the animal the rider keeps back from the one ahead, stoops less and faces the saddle more, as much as w says."""
    if b := ways.BESIDE:
        sc.pelvis = sc.pelvis + np.outer(w, [0, 0, b["back"]])
        sc.pp, sc.cp = (v * (1 - w * (1 - b["lean"])) for v in (sc.pp, sc.cp))
        sc.py, sc.cy, sc.hy = (v + side.m * b["yaw"] * w for v in (sc.py, sc.cy, sc.hy))


def past_hip(sc, foot, much, out):
    """A foot on its way up from the ground to a high foothold swings past its hip, never into it: at least `much` metres from it, on the side it passes on and `out` as much outward."""
    hip = sc.pelvis + np.array([rider_turn(a) @ [foot * .095, -.05, 0] for a in sc.py])
    way = sc.toe[foot] - hip
    far = np.linalg.norm(way, axis=1)
    w = np.exp(-.5 * (np.arange(-12, 13) / 4.0) ** 2)
    soft = lambda a: np.convolve(np.pad(a, 12, mode="edge"), w / w.sum(), "valid")
    side = np.stack([soft(way[:, i] / far) for i in range(3)], 1)
    side[:, 0] = foot * np.maximum(side[:, 0] * foot, 0) + foot * out
    side /= np.maximum(np.linalg.norm(side, axis=1), 1e-6)[:, None]
    for _ in range(3):
        sc.toe[foot] = sc.toe[foot] + side * soft(np.maximum(much - np.linalg.norm(sc.toe[foot] - hip, axis=1), 0))[:, None]


def reached(side, *places):
    """Where the hands lie on the near edge: further out and up on a wide shell."""
    out, up = ways.BESIDE["hand"] if ways.BESIDE else (0, 0)
    return [p + [-side.m * out, up, 0] for p in places] if out or up else places


class Feet:
    """Where both feet are during the walk: down, with the toe on one spot, or on their way to the next."""

    def __init__(self, side, walk, stop):
        """walk: one of ways.WALKS. stop: when the last foot leaves the ground for the climb."""
        lead = walk["lead"]
        D, A = walk["metres"], walk["seconds"]
        self.metres = D
        self.quick = min(1.0, D / A / 3.2) if D else .25
        self.gone = lambda t: D * ways.run(t, 0, A, ways.WALK["ramp"], ways.WALK["ramp"])
        steps, n = walk["steps"], len(walk["steps"])
        self.rows = {-1: [], 1: []}                         # (down from, until, metres along the way) for each foot
        order = [side.far if (n - 1 - i) % 2 == 0 else side.near for i in range(n)]
        first, second = order[0], -order[0]
        lift = lambda i: steps[i] + (.20 if D > 1.5 else steps[i + 1] - steps[i] + .03)
        self.rows[first].append((-9, .04, 0.0))
        self.rows[second].append((-9, max(steps[0] - (.02 if D > 1.5 else -.02), .1), 0.0))
        for i, s in enumerate(steps):
            spot = D if i == n - 1 else self.gone(s + .10)
            if lead > 0 and D < 1 and i < n - 1:             # one short step towards the far foot: up to it, not through it
                spot = min(spot, .20 / math.sin(math.radians(lead)))
            self.rows[order[i]].append((s, stop if i == n - 1 else min(lift(i), A + .02), spot))
        for f in self.rows:                                  # off the ground before the leg is too short: at a run there is a moment with both feet in the air
            self.rows[f] = [(a, min(b, next((v for v in np.arange(max(a, 0), A, .005) if self.behind(side.m * f, self.gone(v) - spot, lead) > REACH), b)), spot) for a, b, spot in self.rows[f]]
        self.steps, self.order, self.last = steps, order, steps[-1]

    def behind(self, out, metres, lead):
        """How far a foot is left behind. Sideways the feet stand apart already, and that counts too."""
        if not lead:
            return metres
        a = math.radians(lead)
        return math.hypot(out * .05 - metres * math.sin(a), .085 - metres * math.cos(a)) + .085

    def __call__(self, foot, t):
        """-> (metres along the way, height, heel up in degrees, in the air)"""
        rows = self.rows[foot]
        for i, (a, b, spot) in enumerate(rows):
            if t < a:
                a0, b0, was = rows[i - 1]
                u = (t - b0) / (a - b0)
                high = (.07 + .13 * self.quick) * math.sin(math.pi * u ** .85) ** 1.2
                up = 30 * self.quick * (1 - smooth(u, 0, .3)) + (12 + 46 * self.quick) * math.sin(math.pi * min(u * 1.15, 1)) - 6 * smooth(u, .75, 1)
                return was + (spot - was) * (.55 * smooth(u) + .45 * u), ANKLE + high, up, 1.0
            if t <= b:
                roll = smooth(t, b - .10, b) if a > -5 or t > b - .10 else 0.0
                return spot, ANKLE, 30 * self.quick * roll - 6 * (1 - smooth(t, a, a + .05)) * (a > -5), 0.0
        return rows[-1][2], ANKLE, 30 * self.quick, 0.0

    def swing(self, foot, t):
        """-1 .. 1: how far the arm on this side is ahead. It goes with the other foot."""
        x = [0.0] + [s + .02 for s in self.steps]
        y = [0.0] + [1.0 if f != foot else -1.0 for f in self.order]
        return along(np.array([t]), *zip(x, y))[0] if len(x) > 1 else 0.0


class Laid:
    """A walk round the animal: where the body is and looks in each picture, where on the ground each metre of the way is, and how a foot is turned that comes down there."""

    def __init__(self, walk, side, t):
        m, A, unit = side.m, walk["seconds"], ways.WALK["ramp"]
        led, way = ways.laid(walk, side.s)                    # the player's own place, which the clip hangs on, and the way of the clip's own feet
        self.place = tuple(np.array(q) for q in zip(*(led.at(v) for v in t)))
        self.metres, self.stance = way.metres, m * ways.UP["yaw"]
        whole = 360 * round((way.stand - self.stance) / 360)
        c, gone = t - A, lambda v: way.metres * ways.run(v, 0, A, unit, unit)
        n = self.n = np.linspace(0, way.metres, 400)
        on = [way.along(v) for v in n]
        start, look = way.yaw - whole, np.array([y for _, y in on]) - whole
        into, to = smooth_all(n, 0, .55), smooth_all(n, way.metres - .55, way.metres - .05)
        self.spots, self.turns = np.array([p for p, _ in on]), (start * (1 - into) + look * into) * (1 - to) + self.stance * to
        # the body looks a little ahead of itself, takes the bends rounder than the feet and leans into them
        gone_, end = np.array([gone(v) for v in t]), smooth_all(c, -.10, .05)
        into, to = smooth_all(t, 0, .30), smooth_all(c, -.32, 0)
        yaw = (start * (1 - into) + np.interp([gone(v + .03) for v in t], n, look) * into) * (1 - to) + self.stance * to
        self.yaw = soft(yaw, .08) * (1 - end) + self.stance * end
        self.look = np.interp(t + .13, t, self.yaw)
        pull = np.gradient(gone_, 1 / 60) * soft(np.radians(np.gradient(np.interp(gone_, n, look), 1 / 60)), .06) / 9.81      # sideways, in g; + to the right
        self.lean = LEAN * np.tanh(np.degrees(np.arctan(pull)) / LEAN) * (1 - end)
        out = -np.sin(np.radians(self.lean)) * .95                                   # the feet come down further out than the hips are: most of it by the feet, for on the inside are the legs of the animal
        right = np.array([flat(y)[0] for y in np.interp(gone_, n, look)])
        base = np.column_stack([soft(np.interp(gone_, n, self.spots[:, 0]), .04), 0 * t, soft(np.interp(gone_, n, self.spots[:, 1]), .04)]) - right * (.3 * out)[:, None]
        self.base = base * (1 - end)[:, None] + self.place[0] * [1, 0, 1] * end[:, None]
        self.outward = np.interp(n, gone_[c < 0], .7 * out[c < 0])

    def spot(self, metres, aside, before):
        """The place on the ground of a foot that stands there, `aside` metres to the right of the way and `before` ahead, and its yaw."""
        a = np.interp(metres, self.n, self.turns)
        right, ahead = flat(a)
        p = np.array([np.interp(metres, self.n, self.spots[:, i]) for i in (0, 1)])
        return np.array([p[0], 0, p[1]]) + right * (aside + np.interp(metres, self.n, self.outward)) + ahead * before, a

    def ground(self, rows, metres, aside, before):
        """The same in every picture for a foot that goes from one of its spots to the next (Feet.rows): on its way it turns as evenly as it moves, however sharp the bend between them is."""
        at = np.array([r[2] for r in rows])
        turns = np.array([self.spot(v, aside, before)[1] for v in at])
        yaw = np.array([np.interp(v, at, turns) for v in metres])
        return np.array([self.spot(v, aside, before)[0] for v in metres]), yaw


LEAN = 13.0                                                 # degrees at the most


def soft(a, sigma):
    """`a`, one number for each picture, smoothed over `sigma` seconds."""
    sigma *= 60
    k = int(math.ceil(3 * sigma))
    w = np.exp(-.5 * (np.arange(-k, k + 1) / sigma) ** 2)
    return np.convolve(np.pad(a, k, mode="edge"), w / w.sum(), "valid")


def up(s, walk, bare=None):
    """bare: how it is done on a horse without a saddle (bareback.Climb): no stirrup to step into, a jump, and the hands in the mane and on the back."""
    side = Side(s, ways.UP["stand"], HORSE["mounting"]["up"]["stand"])

    def part(st, stride):
        near, far, m = side.near, side.far, side.m
        t, A = st.t, walk["seconds"]
        c = t - A
        sc = (bare.sit if bare else sit_still)(st, stride, 8.0)
        sc.supple = .06
        yaw = ways.UP["yaw"]
        grips = getattr(bare, "grips", None)                 # on an animal of its own: where the hands go, on its model at rest, and the near foot's way in metres
        if grips:
            side.follows(st)
        knees(sc, side, c, walk=walk["name"])
        right, ahead = flat(m * yaw)
        S = np.array([ways.stand(s)[0], 0, ways.stand(s)[1]])
        bent = Laid(walk, side, t) if "round" in walk else None
        feet = Feet(side, {**walk, "metres": bent.metres} if bent else walk, A + ways.UP["rise"][0])
        k = feet.quick
        D, lead = feet.metres, walk["lead"]
        off_way = math.cos(math.radians(lead))
        course = flat(m * (yaw + lead))[1]                    # where the steps go; the hips turn half into it, or half out of it when they go backwards
        hips = (lead if abs(lead) <= 90 else lead - math.copysign(180, lead)) * .5 * smooth_all(t, 0, .14) * (1 - smooth_all(t, A - .16, A + .06))
        place, turned = [], []
        for v in t:
            if v < A:
                p = S - course * (D - feet.gone(v))
                y = m * yaw
            else:
                p, w = ways.climb_place(s, v - A)
                y = m * yaw * (1 - w)
            place.append(p)
            turned.append(y)
        sc.place = (np.array(place), np.array(turned))
        body = lambda i, r, y, f: place[i] + right * r + np.array([0, y, 0]) + ahead * f
        if bent:
            sc.place, turned = bent.place, bent.yaw
            sides = [flat(y) for y in turned]
            low = sc.place[0] * [0, 1, 0]
            body = lambda i, r, y, f: bent.base[i] + low[i] + sides[i][0] * r + np.array([0, y, 0]) + sides[i][1] * f

        # ---- the pelvis: over the feet, then the last foot throws it up, the near foot takes it in the stirrup and pushes, and it comes over and down
        end = sc.pelvis[-1]
        bob = np.array([sum(math.sin(math.pi * min(max((v - x - .02) / .20, 0), 1)) for x in feet.steps[:-1]) for v in t])
        P = np.array([body(i, 0, .965 - .030 * k - .035 * k * bob[i], .01 + .03 * k * smooth(t[i], 0, .15)) for i in range(len(t))])
        climb = along(c, *side.keys((0, *(S + [m * .02, .925 - .03 * k, .012]) * [m, 1, 1]), (.10, -.925, .83, .225), (.20, -.875, 1.00, .235), (.36, -.735, 1.40, .245), (.50, -.605, 1.74, .215), (.66, -.42, 2.13, .14), (.80, -.225, 2.32, .085), (.92, -.06, 2.325, .125), part=HIPS),
                      (1.06, *(end - [0, .010, 0])), (1.16, *end))
        climb = higher(c, climb, ways.OVER[1], (.20, 0), (.44, 1), (.66, 1), (.90, 0))
        climb = outside(side, c, climb, ways.OUT[1], (.12, 0), (.30, 1), (.44, 1), (.64, 0))
        w = smooth_all(c, -.10, .05)[:, None]
        P = P * (1 - w) + climb * w
        a = smooth_all(c, .96, 1.16)
        sc.pelvis = P * (1 - a)[:, None] + sc.pelvis * a[:, None]
        w = w[:, 0]

        def mixin(v, walks, *keys):
            return (walks * (1 - w) + along(c, *keys) * w) * (1 - a) + v * a
        go = smooth_all(t, 0, .14)
        slow = smooth_all(c, -.22, -.02)
        lean = go * (1 - .55 * slow) * off_way
        turn = np.array(turned) * m
        sway = np.array([feet.swing(near, v) for v in t])
        sc.pp = mixin(sc.pp, 1 + 10 * k * lean, (0, 8), (.10, 20), (.24, 10), (.40, 17), (.62, 35), (.78, 42), (.93, 20), (1.08, -2), (1.16, -5))
        sc.py = m * mixin(sc.py * m, turn + hips + 7 * k * sway * go * off_way, (0, yaw), (.18, yaw - 2), (.40, 50), (.62, 32), (.80, 13), (1.00, 0), (1.16, 0))
        sc.pr = m * mixin(sc.pr * m, 0 * t, (0, 0), (.45, 0), (.70, 20), (.84, 13), (1.02, 0), (1.16, 0))
        sc.cp = mixin(sc.cp, 2 + 13 * k * lean, (0, 12), (.10, 30), (.24, 18), (.40, 26), (.62, 41), (.78, 46), (.93, 29), (1.08, 10), (1.16, 2.5))
        sc.cy = m * mixin(sc.cy * m, turn + .35 * hips - 9 * k * sway * go * off_way, (0, yaw), (.20, yaw - 4), (.40, 46), (.62, 26), (.80, 8), (1.00, 0), (1.16, 0))
        sc.cr = m * mixin(sc.cr * m, 0 * t, (0, 0), (.45, 0), (.70, 8), (.84, 5), (1.02, 0), (1.16, 0))
        sc.hp = mixin(sc.hp, -2 - 5 * k * lean, (0, -2), (.10, 6), (.26, -10), (.44, -6), (.70, 13), (.93, 6), (1.16, 1))
        sc.hy = m * mixin(sc.hy * m, turn, (0, yaw - 3), (.36, 44), (.62, 24), (.80, 6), (1.04, 0), (1.16, 0))
        sc.slump += 7 * along(c, (-.02, 0), (.10, 1), (.24, 0)) * (1 - a)
        if bent:                                             # into the bend with hips and chest, the head stays upright and looks where it goes next
            sc.pr, sc.cr, sc.hr = sc.pr - .8 * bent.lean, sc.cr - bent.lean, sc.hr - .35 * bent.lean
            sc.hy = sc.hy + (bent.look - bent.yaw) * (1 - w) * (1 - a)
        beside(sc, side, along(c, (-.28, 0), (-.04, 1), (.46, 1), (.78, 0)))

        # ---- the feet
        on, off = sc.toe[near][-1], sc.toe[far][-1]
        for foot, sign in ((near, -1), (far, 1)):
            q = [feet(foot, v) for v in t]
            spot = np.array([S - course * (D - f[0]) + right * (m * sign * (.155 - .045 * k)) + ahead * .085 + [0, f[1], 0] for f in q])
            if bent:
                spot, looks = bent.ground(feet.rows[foot], [f[0] for f in q], m * sign * (.155 - .045 * k), .085)
                spot = spot + np.outer([f[1] for f in q], [0, 1, 0])
                sc.footing[foot] = looks, 1 - smooth_all(t, feet.rows[foot][-1][1], feet.rows[foot][-1][1] + .14)
            if foot == near and 0 < lead < 90:                # across in front of the other foot
                spot = spot + np.outer([.08 * (f[1] - ANKLE) / (.07 + .13 * k) for f in q], ahead)
            tip = np.array([-9.0 - f[2] * (1 if abs(lead) <= 90 else .45) for f in q])
            if foot == near and bare:
                b = ways.UP["rise"][0]
                from_ = spot[min(int(round((b + A) * 60)), len(t) - 1)]
                sc.toe[near] = np.where((c > b)[:, None], along(c, (b, *from_), *(side.keys(*((q[0], *(np.array(q[1:]) + side.moved * q[2])) for q in bare.near)) if grips else side.keys(*bare.near, part=FEET)), (1.12, *on)), spot)
                heel = along(c, (.02, tip[min(int(round((.02 + A) * 60)), len(t) - 1)]), (.06, -9), (b, -46), (.32, -44), (.62, -34), (.95, -8), (1.12, 0))
                sc.tip[near] = np.where(c > .02, heel, tip)
            elif foot == near:
                b = feet.rows[near][-1][1] - A                # it leaves the ground here and goes up in one swing
                go_up = along(c, (b, *spot[min(int(round((b + A) * 60)), len(t) - 1)]), (b + (.36 - b) * .27, *side.at((-.86, .27, .24), FEET)), (b + (.36 - b) * .56, *side.at((-.73, .80, .31), FEET)),
                              (b + (.36 - b) * .82, *side.at((-.655, 1.35, .33), FEET)), (.345, *(on + side.at((-.03, .045, -.035)))), (.385, *on))
                sc.toe[near] = np.where((c > b)[:, None], go_up, spot)
                sc.tip[near] = np.where(c > b, along(c, (b, tip[min(int(round((b + A) * 60)), len(t) - 1)]), (b + (.36 - b) * .4, -52), (.26, -30), (.35, -4), (.42, 0)), tip)
                sc.free[near] = 1 - smooth_all(c, .28, .44)
                if "step" in ways.UP:                         # too broad to reach the stirrup from the ground: first onto a foothold at the side, and as the rider sits down on to its place
                    on_it = np.array(ways.UP["step"]) * [side.m, 1, 1]
                    over = lambda q, up: on_it * (1 - q) + on * q + [0, up, 0]
                    go_up = along(c, (b, *spot[min(int(round((b + A) * 60)), len(t) - 1)]), (b + (.36 - b) * .5, *(spot[-1] * .45 + on_it * .55 + [0, .10, 0])), (.345, *(on_it + [0, .045, 0])), (.385, *on_it), (.64, *on_it), (.76, *over(.25, .17)),
                                  (.90, *over(.68, .20)), (1.02, *over(.96, .05)), (1.08, *on))
                    sc.toe[near] = np.where((c > b)[:, None], go_up, spot)
                    sc.tip[near] = sc.tip[near] + along(c, (.62, 0), (.74, -26), (.94, -8), (1.08, 0))
                    sc.free[near] = 1 - smooth_all(c, .96, 1.10)
                    if ways.PAST:
                        was, w = sc.toe[near].copy(), (smooth_all(c, -.02, .08) * (1 - smooth_all(c, .30, .345)))[:, None]
                        past_hip(sc, near, *ways.PAST)
                        sc.toe[near] = was * (1 - w) + sc.toe[near] * w
            else:
                b = ways.UP["rise"][0]
                from_ = spot[min(int(round((b + A) * 60)), len(t) - 1)]
                go_up = along(c, (b, *from_), (.31, *side.swung((-.865, .34, .02))), (.44, *side.swung((-.86, 1.08, -.17))), (.56, *side.swung((-.74, 1.74, -.43))), (.68, *side.swung((-.42, 2.29, -.63))), (.78, *side.swung((-.04, 2.52, -.57))),
                              (.88, *side.swung((.33, 2.44, -.27))), (.97, *side.swung((.57, 1.96, .13))), (1.06, *(off + side.at((.025, .04, 0)))), (1.12, *off))
                go_up = higher(c, go_up, ways.OVER[0], (.24, 0), (.44, .7), (.56, 1), (.68, .5), (.80, 0))
                go_up = outside(side, c, go_up, ways.OUT[0], (.22, 0), (.36, 1), (.50, 1), (.64, 0))
                sc.toe[far] = np.where((c > b)[:, None], go_up, spot)
                heel = along(c, (.02, tip[min(int(round((.02 + A) * 60)), len(t) - 1)]), (.06, -9), (b, -46), (.32, -40), (.62, -42), (.88, -30), (1.06, -2), (1.12, 0))
                sc.tip[far] = np.where(c > .02, heel, tip)
                sc.free[far] = 1 - smooth_all(c, .94, 1.10) if not bare else np.ones(len(t))

        # ---- the hands: they swing with the walk, take the near edge of the saddle, then pommel and cantle, and pull
        pommel, cantle = st.at(side.at([-.075, 2.425, .475], HANDS) - ways.LIFT)[-1], st.at(side.at([.02, 2.40, -.075], HANDS) - ways.LIFT)[-1]
        front, rear = side.at((-.375, 2.03, .52), HANDS), side.at((-.385, 2.02, -.10), HANDS)
        if bare:
            pommel, cantle, front, rear = (st.at(side.at(q) if grips else side.at(q, HANDS) - ways.LIFT)[-1] for q in grips or bare.hands)
        elif "hold" in ways.UP:                                # so broad that the saddle's edge is out of reach: what the hands take first
            front, rear = (side.at(q) for q in ways.UP["hold"])
        if HOLDS:
            pommel, cantle, front, rear = (side.at(HOLDS[k]) for k in ("near", "far", "front", "rear"))
        by_n, by_f = side.at((-.60, 1.40, .55), HANDS), side.at((-.52, 1.46, .11), HANDS)       # up in front of the chest, not through the shoulder
        by_n, by_f, front, rear = reached(side, by_n, by_f, front, rear)
        by_n, by_f = (q + [-side.m * ways.BY[0], ways.BY[1], 0] for q in (by_n, by_f))
        for h, by, first, then, out in ((near, by_n, front, pommel, -1), (far, by_f, rear, cantle, 1)):
            sw = np.array([feet.swing(h, v) for v in t]) * k * go
            hang = np.array([body(i, m * out * (.335 - .05 * k * go[i] - .03 * max(sw[i], 0) - (ways.BY[2] * go[i] if h == far else 0)), 1.00 + .10 * k * go[i] + .13 * abs(sw[i]) * (sw[i] > 0) + .03 * abs(sw[i]) * (sw[i] < 0), .06 + .06 * k * go[i] + .29 * sw[i]) for i in range(len(t))])
            g = smooth_all(c, -.10 if h == near else -.06, .17)[:, None]
            g0 = smooth_all(c, .04, .28)[:, None]
            g1 = smooth_all(c, .42 if h == near else .44, .60 if h == near else .62)[:, None]
            path = ((hang * (1 - g) + by * g) * (1 - g0) + first * g0) * (1 - g1) + then * g1
            if h == near:
                back = smooth_all(c, .96, 1.16)[:, None]
            else:
                back = smooth_all(c, .88, 1.12)[:, None]
            rest = HOLDS["rest"](st, h) if HOLDS else sc.hand[h] if h == -1 else then            # the left hand takes the reins, the right one comes to rest on the thigh
            if h == far and (h == -1 or HOLDS):                # from the cantle by way of the hip, not through the rider
                past = smooth_all(c, .82, .98)[:, None]
                path = path * (1 - past) + (side.at(HOLDS["past"]) if HOLDS else side.at((.42, 2.40, .10), HANDS)) * past
            sc.hand[h] = path * (1 - back) + rest * back
            sc.own[h] = 1 - smooth_all(c, 0, .26)
            sc.elbow[h] = elbows(sc.elbow[h], h, 1 - smooth_all(c, -.02, .24))
            if h == 1:
                sc.on[1] = 1 - smooth_all(c, .82, 1.10) if not HOLDS else np.ones(len(t))
        sc.fist = .55 - .25 * smooth_all(c, -.05, .12) + .70 * smooth_all(c, .22, .34)
        return sc
    return part


def down(s, bare=None):
    """bare: off a back without a saddle. How one sits there (sit), where the hands press and then hold on, on the model at rest and from the left side (grips), and how much lower the hips go over (lower)."""
    side = Side(s, ways.DOWN["land"], HORSE["mounting"]["down"]["land"])

    def part(st, stride):
        near, far, m = side.near, side.far, side.m
        t = st.t
        sc = (bare.sit if bare else sit_still)(st, stride, 8.0)
        sc.supple = .06
        yaw = ways.DOWN["yaw"]
        knees(sc, side, down=t)
        way = ways.Down(s)
        placed = [way.at(v) for v in t]
        sc.place = (np.array([p for p, _ in placed]), np.array([y for _, y in placed]))
        right, ahead = flat(m * yaw)
        E = np.array([ways.stands_after(s)[0], 0, ways.stands_after(s)[1]])
        L = np.array([ways.land(s)[0], 0, ways.land(s)[1]])
        a = 1 - smooth_all(t, 0, .16)
        s0 = sc.pelvis[0]
        P = along(t, (0, *s0), (.10, *(s0 + [0, .03, .03])), (.28, *side.at((-.15, 2.335, .10), HIPS)), (.42, *side.at((-.38, 2.27, .085), HIPS)), (.56, *side.at((-.63, 1.90, .10), HIPS)), (.70, *side.at((-.86, 1.34, .16), HIPS)), (.80, *(L + side.at((.035, .955, -.03)))),
                  (.90, *(L + side.at((.0, .80, -.02)))), (1.06, *(L * .45 + E * .55 + [0, .93, 0])), (1.22, *(E + [0, .985, 0])), (1.34, *(E + [0, .990, 0])))
        P = higher(t, P, ways.DOWN_OVER[1], (.14, 0), (.34, 1), (.56, 1), (.76, 0))
        P = outside(side, t, P, ways.DOWN_OUT[1], (.38, 0), (.54, 1), (.66, 1), (.80, 0))
        P = higher(t, P, -bare.lower if bare else 0, (.10, 0), (.28, 1), (.42, .8), (.60, 0))
        sc.pelvis = sc.pelvis * a[:, None] + P * (1 - a)[:, None]
        mixin = lambda v, *keys: v * a + along(t, *keys) * (1 - a)
        sc.pp = mixin(sc.pp, (0, -5), (.12, 14), (.28, 40), (.42, 33), (.60, 12), (.78, 8), (.90, 24), (1.10, 6), (1.30, 0))
        sc.py = m * mixin(sc.py * m, (0, 0), (.14, 2), (.30, 15), (.48, 38), (.66, yaw), (1.3, yaw))
        sc.pr = m * mixin(sc.pr * m, (0, 0), (.12, 4), (.28, 18), (.44, 5), (.62, 0), (1.3, 0))
        sc.cp = mixin(sc.cp, (0, 2.5), (.12, 22), (.28, 42), (.42, 34), (.60, 14), (.78, 10), (.90, 28), (1.10, 9), (1.30, 2))
        sc.cy = m * mixin(sc.cy * m, (0, 0), (.28, 7), (.48, 30), (.70, yaw - 4), (.95, yaw), (1.3, yaw))
        sc.hp = mixin(sc.hp, (0, 1), (.18, 10), (.40, 24), (.62, 22), (.86, 12), (1.10, 2), (1.3, 0))
        sc.hy = m * mixin(sc.hy * m, (0, 0), (.14, -10), (.34, -4), (.58, 34), (.80, yaw), (1.3, yaw))
        sc.slump += 6 * along(t, (.78, 0), (.90, 1), (1.12, 0))
        beside(sc, side, along(t, (.36, 0), (.52, 1), (.80, 1), (1.02, 0)))
        on, off = sc.toe[near][0], sc.toe[far][0]
        spot = lambda C, sign, wide=.155: C + right * (m * sign * wide) + ahead * .085 + [0, ANKLE, 0]
        ln, lf, en, ef = spot(L, -1), spot(L, 1), spot(E, -1), spot(E, 1)
        sc.toe[far] = along(t, (0, *off), (.03, *off), (.13, *side.swung((.57, 2.00, .07))), (.22, *side.swung((.25, 2.50, -.34))), (.31, *side.swung((-.18, 2.46, -.58))), (.42, *side.swung((-.54, 1.92, -.46))), (.56, *side.swung((-.80, 1.12, -.20))), (.70, *(lf + side.at((.02, .33, -.05)))), (.80, *lf),
                            (1.00, *lf), (1.07, *(lf * .55 + ef * .45 + [0, .075, 0])), (1.15, *ef), (9, *ef))
        sc.toe[far] = higher(t, sc.toe[far], ways.DOWN_OVER[0], (.20, 0), (.31, .5), (.44, 1), (.56, .9), (.70, 0))
        sc.toe[far] = outside(side, t, sc.toe[far], ways.DOWN_OUT[0], (.32, 0), (.46, 1), (.62, 1), (.76, 0))
        sc.toe[near] = along(t, (0, *on), (.42, *on), (.54, *side.at((-.80, 1.16, .33), FEET)), (.66, *(ln + side.at((.03, .52, .02)))), (.80, *ln), (.875, *ln), (.945, *(ln * .5 + en * .5 + [0, .085, 0])), (1.02, *en), (9, *en))
        sc.free[far] = smooth_all(t, .02, .14)
        sc.free[near] = smooth_all(t, .41, .52)
        if "step" in ways.UP:                                 # by way of the foothold again
            on_it = np.array(ways.UP["step"]) * [side.m, 1, 1]
            over = lambda q, up: on * (1 - q) + on_it * q + [0, up, 0]
            sc.toe[near] = along(t, (0, *on), (.04, *on), (.14, *over(.28, .18)), (.25, *over(.74, .18)), (.35, *on_it), (.46, *on_it), (.56, *(on_it * .5 + ln * .5 + side.at((-.05, .10, 0)))), (.66, *(ln + side.at((.03, .52, .02)))), (.80, *ln), (.875, *ln),
                                 (.945, *(ln * .5 + en * .5 + [0, .085, 0])), (1.02, *en), (9, *en))
            sc.free[near] = smooth_all(t, .02, .12)
        sc.tip[far] = along(t, (0, 0), (.08, -20), (.26, -34), (.56, -36), (.74, -30), (.84, -9), (.98, -9), (1.02, -28), (1.08, -30), (1.15, -14), (1.20, -9))
        sc.tip[near] = along(t, (0, 0), (.42, -6), (.56, -36), (.74, -30), (.84, -9), (.86, -9), (.90, -30), (.96, -30), (1.02, -14), (1.07, -9))
        pommel, cantle = st.at(side.at([-.075, 2.425, .475], HANDS) - ways.LIFT)[0], st.at(side.at([.02, 2.40, -.075], HANDS) - ways.LIFT)[0]
        front, rear = side.at((-.385, 2.03, .50), HANDS), side.at((-.395, 2.02, -.08), HANDS)
        if "hold" in ways.DOWN:
            front, rear = (side.at(q) for q in ways.DOWN["hold"])
        if bare:
            pommel, cantle, front, rear = (st.at(side.at(q))[0] for q in bare.grips)
        front, rear = reached(side, front, rear)
        if HOLDS:
            pommel, cantle, front, rear = (side.at(HOLDS[k]) for k in ("near", "far", "front", "rear"))
        for h, first, then, out in ((near, pommel, front, -1), (far, cantle, rear, 1)):
            hang = np.array([p + right * (m * out * .335) + ahead * .06 for p in P]) + [0, .015, 0]
            bent = along(t, (.74, 0), (.90, 1), (1.20, 0))[:, None]            # the arms balance the landing
            hang = hang + bent * (right * (m * out * .07) + ahead * .12 + np.array([0, .16, 0]))
            go = smooth_all(t, 0, .13)[:, None]
            g1, g2 = smooth_all(t, .36, .54)[:, None], smooth_all(t, .56 if HOLDS and h == near else .62, .80 if HOLDS and h == near else .86)[:, None]
            start = HOLDS["rest"](st, h) if HOLDS else sc.hand[h] if h == -1 or bare else np.repeat(first[None], len(t), 0)
            if h == far and (h == -1 or HOLDS) and not bare:
                by = (smooth_all(t, 0, .10) * (1 - smooth_all(t, .08, .22)))[:, None]
                start = start * (1 - by) + (side.at(HOLDS["past"]) if HOLDS else side.at((.42, 2.42, .12), HANDS)) * by
                go = smooth_all(t, .08, .22)[:, None]
            sc.hand[h] = outside(side, t, start * (1 - go) + ((first * (1 - g1) + then * g1) * (1 - g2) + hang * g2) * go, ways.DOWN_OUT[2], (.54, 0), (.68, 1), (.88, 1), (1.06, 0))
            sc.own[h] = smooth_all(t, .56, .82)
            sc.elbow[h] = elbows(sc.elbow[h], h, smooth_all(t, .58, .84))
        sc.on[1] = smooth_all(t, .02, .20) if not (HOLDS or bare) else np.ones(len(t))
        sc.fist = 1 - .62 * smooth_all(t, .60, .80)
        return sc
    return part


def behind():
    """Between two walls: out of the stirrups, up on the hands over the cantle, back over the croup with the legs wide, and down behind the tail."""
    def part(st, stride):
        t = st.t
        sc = sit_still(st, stride, 8.0)
        sc.supple = .06
        placed = [ways.Behind().at(v)[0] for v in t]
        sc.place = (np.array(placed), np.zeros(len(t)))
        a = 1 - smooth_all(t, 0, .16)
        z = ways.BEHIND["z"]
        fit = Side(1, (0, z), (0, HORSE["mounting"]["behind"]["z"])).fit
        keys = lambda part, *k: [(q[0], *fit(part, q[1:])) for q in k]
        s0 = sc.pelvis[0]
        P = along(t, (0, *s0), (.12, *(s0 + [0, .02, .05])), *keys(HIPS, (.26, 0, 2.42, .10), (.38, 0, 2.615, -.21), (.50, 0, 2.63, -.62), (.64, 0, 2.44, -1.13), (.78, 0, 2.02, -1.57), (.92, 0, 1.42, -1.88)), (1.04, 0, .945, z + .03),
                  (1.14, 0, .80, z + .02), (1.34, 0, .985, z), (1.5, 0, .990, z))
        sc.pelvis = sc.pelvis * a[:, None] + P * (1 - a)[:, None]
        mixin = lambda v, *keys: v * a + along(t, *keys) * (1 - a)
        sc.pp = mixin(sc.pp, (0, -5), (.12, 12), (.26, 34), (.40, 50), (.54, 46), (.70, 26), (.88, 8), (1.04, 10), (1.14, 27), (1.36, 0))
        sc.cp = mixin(sc.cp, (0, 2.5), (.12, 20), (.26, 40), (.40, 52), (.54, 50), (.70, 32), (.88, 14), (1.04, 14), (1.14, 31), (1.36, 2))
        sc.hp = mixin(sc.hp, (0, 1), (.20, 6), (.40, 4), (.70, 20), (.95, 18), (1.14, 8), (1.36, 0))
        sc.slump += 6 * along(t, (1.02, 0), (1.14, 1), (1.34, 0))
        for f in (-1, 1):
            on = sc.toe[f][0]
            down = np.array([f * .165, ANKLE, z + .085])
            sc.toe[f] = along(t, (0, *on), (.03, *on), *keys(FEET, (.14, f * .70, 1.40, .20), (.26, f * .74, 1.64, -.12), (.38, f * .73, 1.98, -.55), (.50, f * .73, 2.07, -.98), (.64, f * .64, 1.82, -1.42), (.78, f * .50, 1.16, -1.80), (.92, f * .26, .47, -1.98)), (1.04, *down), (9, *down))
            sc.free[f] = smooth_all(t, .02, .14)
            sc.tip[f] = along(t, (0, 0), (.10, -18), (.30, -38), (.70, -42), (.94, -30), (1.06, -9), (9, -9))
        pommel, rear = st.at(fit(HANDS, [.075, 2.425, .475]) - ways.LIFT)[0], fit(HANDS, [.15, 2.40, -.12])
        for h in (-1, 1):
            m = np.array([h, 1, 1])
            hang = P + np.array([h * .335, .015, .06])
            swing = along(t, (.56, 0), (.74, 1), (1.06, .8), (1.34, 0))[:, None]        # the arms go out for the balance
            hang = hang + swing * np.array([h * .16, .26, .20])
            go = smooth_all(t, 0, .12)[:, None]
            g1, g2 = smooth_all(t, .24, .38)[:, None], smooth_all(t, .48, .70)[:, None]
            start = sc.hand[h] if h == -1 else np.repeat((pommel * m)[None], len(t), 0)
            sc.hand[h] = start * (1 - go) + (((pommel * m) * (1 - g1) + rear * m * g1) * (1 - g2) + hang * g2) * go
            sc.own[h] = smooth_all(t, .46, .70)
            sc.elbow[h] = elbows(sc.elbow[h], h, smooth_all(t, .48, .72))
        sc.on[1] = smooth_all(t, .02, .16)
        sc.fist = 1 - .62 * smooth_all(t, .44, .60)
        return sc
    return part


def clips():
    """{name: (the clip under it, part, loop)}: one for each length of walk of ways.WALKS and each side; back over the croup only where the animal lets somebody down there."""
    side = lambda s: "l" if s < 0 else "r"
    out = {f"saddle_up_{side(s)}{w['name']}": up(s, w) for s in (-1, 1) for w in ways.WALKS} | {f"saddle_down_{side(s)}": down(s) for s in (-1, 1)}
    if ways.BEHIND:
        out["saddle_down_b"] = behind()
    return {name: ((("idle", 1),), part, False) for name, part in out.items()}


CLIPS = clips()


def seconds(name):
    """How long the clip runs, with its tail."""
    if name == "saddle_down_b":
        return ways.BEHIND["stands"] + TAIL["down"]
    if name.startswith("saddle_down_"):
        return ways.DOWN["stands"] + TAIL["down"]
    return next(w["seconds"] for w in ways.WALKS if w["name"] == name[len("saddle_up_l"):]) + ways.UP["seated"] + TAIL["up"]
