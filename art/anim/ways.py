# SPDX-License-Identifier: MIT
"""Where the player's own place is while they get on and off: src/ClimbWay.cs once more, with the numbers of an animal's description, "mounting".

rider.py takes from here the place its clips hang on, and films step it as the server does. `python3 art/anim/ways.py` writes
tests/WarHorse.Tests/ways.json, with which the C# is compared.

On the horse: x right, y up, z forward, metres; yaw in degrees to the right."""
import json
import math
from pathlib import Path

import numpy as np

from act import Curve
from rig import HORSE

ROOT = Path(__file__).resolve().parent.parent.parent


def of(animal):
    """Puts everything here on an animal: its description's "mounting". When and where everything happens while a rider gets on and off: places for the left side, the right one mirrors
    them; seconds from the start of a way, for `up` from the end of the walk."""
    global WALK, UP, DOWN, BEHIND, FALLS, WALKS, SEAT, CORNERS, GATE, SWING, OVER, KNEES, BESIDE, OUT, BY, DOWN_OVER, DOWN_OUT, HINGE, PAST, LIFT, CLEAR
    m = animal["mounting"]
    WALK, UP, DOWN, FALLS = (m[k] for k in ("walk", "up", "down", "fall"))
    BEHIND = m.get("behind")                               # none: nobody gets down over a tail that is in the way
    WALKS = [{"lead": 0, **w} for w in WALK["ups"]]        # one clip for each and each side: metres, seconds, when a foot comes down; lead: degrees off the straight way to the saddle, + towards the tail; round: laid on the way from that spot (laid)
    SEAT = np.array(animal["seat"]["place"], float)
    LIFT = np.array([0, animal.get("stand", {}).get("lift", 0), 0])      # how much higher every clip has it than its model stands at rest (art/kit/clips.py): SEAT is up there, st.at() goes there by itself
    CORNERS = np.array(m["outline"], float)                # the room it takes, standing, from somebody who walks round it
    GATE = m.get("gate")                                   # where one goes in between the legs of an animal whose saddle can't be reached from outside: {"place": [x, z], "half": metres}
    SWING, OVER = m["up"].get("swing", 1), m["up"].get("over", (0, 0))      # a wide, low back: how far behind the seat the leg swings, in shares of the horse's; how much higher foot and hips go over it
    KNEES = m["up"].get("knees")                            # and which way the knees of the near and the far leg point meanwhile, from the pelvis: out, up, ahead
    PAST = m["up"].get("past")                              # with a "step": metres the foot keeps from the hip on its way up to it, and how much of that is outward
    HINGE = m["up"].get("hinge", bool(KNEES) and not animal["seat"].get("brace"))      # the free leg's thigh and calf turn as a knee lets them (rider.Pose.leg): needed wherever a leg goes far round or over a back. One who braces has `steady` for it (bracer.py)
    BESIDE = m["up"].get("beside")                         # where its legs stand close by: {"back": metres the rider keeps back, "lean": share of the stoop, "yaw": degrees more towards the saddle, "hand": [out, up] metres for the hands on its near edge}
    OUT, BY = m["up"].get("out", (0, 0, 0)), m["up"].get("by", (0, 0, 0))      # a shell with a rim: how much further out foot, hips and hands go round it; how much further out and up the hands pass before they take hold, and how much closer the far hand keeps to the rider in the walk
    DOWN_OVER, DOWN_OUT = m["down"].get("over", OVER), m["down"].get("out", OUT)
    CLEAR = WALK.get("clear")                              # read by Python alone: how far a clip laid round it keeps its body off legs and tail, which may be further than the server's outline: the right half of a ring from the nose to the tail, and where it goes in


of(HORSE)
LEFT, RIGHT = -1, 1
POINTS = 64
SHUFFLE = 1.2
D = math.pi / 180


def run(t, a, b, up, down):
    n = b - a
    t = t - a
    if t <= 0:
        return 0.0
    if t >= n:
        return 1.0
    most = min(1.0, n / (up + down))
    up, down = up * most, down * most
    v = 1 / (n - (up + down) / 2)
    if t < up:
        return v * t * t / (2 * up)
    if t <= n - down:
        return v * (t - up / 2)
    return 1 - v * (n - t) ** 2 / (2 * down)


def stand(side):
    return np.array([-side * UP["stand"][0], UP["stand"][1]])


def land(side):
    return np.array([-side * DOWN["land"][0], DOWN["land"][1]])


def stands_after(side):
    y = -side * DOWN["yaw"] * D
    return land(side) - np.array([math.sin(y), math.cos(y)]) * DOWN["back_metres"]


def side_of(x):
    return RIGHT if x > 0.15 else LEFT


# ---------------------------------------------------------------------------------------------------------------- round the horse
def _out(i):
    a = CORNERS[(i + 1) % len(CORNERS)] - CORNERS[i]
    n = np.array([-a[1], a[0]])
    return n / np.linalg.norm(n)


def _inside(i, p):
    return float(np.dot(CORNERS[i] - p, _out(i)))


def depth(p):
    return min(_inside(i, np.asarray(p, float)) for i in range(len(CORNERS)))


def crosses(a, b):
    enter, leave = 0.0, 1.0
    for i in range(len(CORNERS)):
        x, y = _inside(i, a), _inside(i, b)
        if x <= 0 and y <= 0:
            return False
        if x <= 0:
            enter = max(enter, x / (x - y))
        elif y <= 0:
            leave = min(leave, x / (x - y))
    return leave - enter > 1e-4


def around(a, b):
    """The shortest way from a to b past the animal. With a gate b lies inside: round to the gate first, and straight in; whoever stands in the gate's strip goes straight."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    if GATE:
        gate = np.array([math.copysign(GATE["place"][0], b[0]), GATE["place"][1]])
        if a[0] * b[0] > 0 and abs(a[0]) > abs(b[0]) * .8 and abs(a[1] - gate[1]) < GATE["half"]:
            return [a, b]
        return past(a, gate) + [b]
    return past(a, b)


def past(a, b):
    way = [a]
    n = len(CORNERS)
    if depth(a) > 0:
        i = min(range(n), key=lambda i: _inside(i, a))
        a = a + _out(i) * (_inside(i, a) + .01)
        way.append(a)
    nodes = [a]
    for i in range(n):
        o = _out(i) + _out((i - 1) % n)
        nodes.append(CORNERS[i] + o / np.linalg.norm(o) * .01)
    nodes.append(b)
    far, before, done = [math.inf] * len(nodes), [0] * len(nodes), [False] * len(nodes)
    far[0] = 0
    while True:
        left = [i for i in range(len(nodes)) if not done[i] and far[i] < math.inf]
        if not left:
            break
        at = min(left, key=lambda i: far[i])
        done[at] = True
        for i in range(len(nodes)):
            d = far[at] + np.linalg.norm(nodes[i] - nodes[at])
            if not done[i] and d < far[i] and not crosses(nodes[at], nodes[i]):
                far[i], before[i] = d, at
    back, i = [], len(nodes) - 1
    while i > 0:
        back.append(nodes[i])
        i = before[i]
    return way + back[::-1]


def length(way):
    return float(sum(np.linalg.norm(b - a) for a, b in zip(way, way[1:])))


def on(way, m):
    for i in range(1, len(way)):
        n = np.linalg.norm(way[i] - way[i - 1])
        if m <= n or i == len(way) - 1:
            return way[i] if n <= 1e-6 else way[i - 1] + (way[i] - way[i - 1]) * min(max(m / n, 0), 1)
        m -= n


def near(a, b):
    return a - 360 * round((a - b) / 360)


# ---------------------------------------------------------------------------------------------------------------- the ways
class Climb:
    def __init__(self, x, z, yaw, side=None, y0=0.0, y1=0.0, walk=None, soft=.22):
        """walk: one of WALKS that is taken whatever would be picked, for the clip that is laid on this very way (laid). soft: metres over which its corners are rounded; the server's are always .22."""
        self.side = side_of(x) if side is None else side
        self.y0, self.y1, self.yaw = y0, y1, yaw
        way = around((x, z), stand(self.side))
        n = length(way)
        raw = np.array([on(way, n * i / (POINTS - 1)) for i in range(POINTS)])
        wide = min(soft, n / 8) / max(n / (POINTS - 1), 1e-6)
        r = math.ceil(3 * wide)
        self.path = np.zeros((POINTS, 2))
        for i in range(POINTS):
            s, w = np.zeros(2), 0.0
            for k in range(-r, r + 1):
                j = i + k
                p = 2 * raw[0] - raw[min(-j, POINTS - 1)] if j < 0 else 2 * raw[-1] - raw[max(2 * POINTS - 2 - j, 0)] if j >= POINTS else raw[j]
                g = math.exp(-.5 * k * k / max(wide * wide, 1e-6))
                s, w = s + p * g, w + g
            self.path[i] = s / w
        self.run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(self.path, axis=0), axis=1))])
        self.metres = float(self.run[-1])
        self.walk = walk or self.pick(self.path[-1] - self.path[0], (x, z))
        self.seconds = self.walk["seconds"] + UP["seated"]
        self.course = np.zeros(POINTS)
        last = yaw
        for i in range(POINTS):
            s = self.path[min(i + 1, POINTS - 1)] - self.path[max(i - 1, 0)]
            if self.metres > SHUFFLE and np.dot(s, s) > 1e-10:
                last = near(math.atan2(s[0], s[1]) / D, last)
            self.course[i] = last
        self.stand = self.toward(last)

    def pick(self, way, start=(0, 0)):
        short = self.metres <= SHUFFLE
        fast = lambda w: self.metres <= WALK["fastest"] * (w["seconds"] - WALK["ramp"])
        plain = [w for w in WALKS if w["lead"] == 0 and "round" not in w]
        slow = [w for w in plain if fast(w) and (w["metres"] < SHUFFLE) == short]
        if not slow and (bent := [w for w in WALKS if "round" in w]):            # further than anybody walks straight: the one that was laid from the nearest spot
            return min((w for w in bent if fast(w)), key=lambda w: math.hypot(abs(w["round"][0]) + self.side * -start[0], w["round"][1] - start[1]), default=max(bent, key=lambda w: w["seconds"]))
        walk = min(slow or plain[-1:], key=lambda w: abs(math.log((w["metres"] + .25) / (self.metres + .25))))
        if not short or np.dot(way, way) < 1e-6:
            return walk
        facing = self.yaw + (self.toward(self.yaw) - self.yaw) / 2       # they turn while they step
        lead = near(-self.side * (math.atan2(way[0], way[1]) / D - facing), 0)
        return min((w for w in WALKS if w["metres"] == walk["metres"]), key=lambda w: abs(near(lead - w["lead"], 0)))

    def toward(self, last):
        return near(-self.side * UP["yaw"], last)

    @property
    def clip(self):
        return f"saddle_up_{'l' if self.side < 0 else 'r'}{self.walk['name']}"

    def along(self, m):
        i = 1
        while i < POINTS - 1 and self.run[i] < m:
            i += 1
        n = self.run[i] - self.run[i - 1]
        w = 1 if n <= 1e-9 else min(max((m - self.run[i - 1]) / n, 0), 1)
        return self.path[i - 1] + (self.path[i] - self.path[i - 1]) * w, self.course[i - 1] + (self.course[i] - self.course[i - 1]) * w

    def facing(self, t, course):
        walk = self.walk["seconds"]
        if self.metres <= SHUFFLE:
            return self.yaw + (self.stand - self.yaw) * run(t, 0, walk + .10, .14, .14)
        into = run(t, 0, min(.42, .65 * walk), .15, .15)
        to = run(t, walk - .28, walk + .16, .12, .12)
        y = self.yaw + (course - self.yaw) * into
        return y + (self.stand - y) * to

    def at(self, t):
        """-> (place, yaw)"""
        if t >= self.seconds:
            return SEAT.copy(), 0.0
        walk = self.walk["seconds"]
        if t < walk:
            s = run(t, 0, walk, WALK["ramp"], WALK["ramp"])
            p, c = self.along(s * self.metres)
            return np.array([p[0], self.y0 + (self.y1 - self.y0) * s, p[1]]), self.facing(t, c)
        p, turn = climb_place(self.side, t - walk, self.y1)
        return p, self.facing(t, self.course[-1]) if turn <= 0 else (self.stand - 360 * round(self.stand / 360)) * (1 - turn)


def laid(walk, side):
    """-> the way a long walk's clip is laid on, from its own spot, "round" (x: metres out on the side they get on at), by somebody who looks at the animal: as the server leads them, and as the clip has them run,
    who may keep further off legs and tail and take the corners rounder. Both begin and end on the same spots."""
    global CORNERS, GATE
    x, z = side * abs(walk["round"][0]), walk["round"][1]
    way = Climb(x, z, math.atan2(-x, -z) / D, side, walk=walk)
    if not CLEAR:
        return way, way
    was, half = (CORNERS, GATE), CLEAR["half"]
    CORNERS, GATE = np.array(half[1:] + [[-a, b] for a, b in half[-2:0:-1]] + half[:1], float), {"place": CLEAR["gate"], "half": 0}
    try:
        return way, Climb(x, z, way.yaw, side, walk=walk, soft=.30)
    finally:
        CORNERS, GATE = was


def climb_place(side, c, y=0.0):
    """The player's place `c` seconds after the walk, and how far they have turned to the front (0 .. 1)."""
    r = UP["ramp"]
    rise, cross, turn = (run(c, *UP[k], r, r) for k in ("rise", "cross", "turn"))
    s = stand(side)
    return np.array([s[0] * (1 - cross), SEAT[1] * rise + y * (1 - rise), s[1] + (SEAT[2] - s[1]) * cross]), turn


class Behind:
    """Back over the croup."""
    clip, side = "saddle_down_b", LEFT

    def __init__(self, y1=0.0):
        self.y1, self.seconds = y1, BEHIND["stands"]

    def at(self, t):
        w = run(t, *BEHIND["move"], BEHIND["ramp"], BEHIND["ramp"])
        return SEAT * (1 - w) + np.array([0, self.y1, BEHIND["z"]]) * w, 0.0


class Down:
    def __init__(self, side, y1=0.0, y2=0.0):
        self.side, self.y1, self.y2 = side, y1, y2
        self.seconds = DOWN["stands"]
        self.clip = f"saddle_down_{'l' if side < 0 else 'r'}"

    def at(self, t):
        r = DOWN["ramp"]
        drop, aside, turn = (run(t, *DOWN[k], r, r) for k in ("drop", "aside", "turn"))
        back = run(t, *DOWN["back"], DOWN["back_ramp"], DOWN["back_ramp"])
        a, b = land(self.side), stands_after(self.side)
        xz = np.array([a[0] * aside, SEAT[2] + (a[1] - SEAT[2]) * aside]) + (b - a) * back
        return np.array([xz[0], SEAT[1] * (1 - drop) + self.y1 * drop + (self.y2 - self.y1) * back, xz[1]]), -self.side * DOWN["yaw"] * turn


class Fall:
    """Thrown off to `side` by a wild horse: down on the shoulder, over onto the back, and up again."""

    def __init__(self, side, y1=0.0):
        self.side, self.y1, self.seconds = side, y1, FALLS["stands"]
        self.clip = f"bare_off_{'l' if side < 0 else 'r'}"
        self.aside, self.up, self.ahead, self.turn = (Curve([(k[0], k[i]) for k in FALLS["way"]]) for i in range(1, 5))

    def at(self, t):
        up = self.up(t)
        return np.array([self.side * self.aside(t), up + self.y1 * (1 - up / SEAT[1]), self.ahead(t)]), -self.side * self.turn(t)


def golden():
    out = []
    for x, z, yaw, y0, y1 in ((-1.6, -1.2, 40, 0, 0), (-1.0, .3, 100, 0, .1), (1.4, 1.0, -120, .1, -.2), (0, 3.6, 180, 0, 0), (.3, -3.8, 10, 0, .3), (-3.2, 2.1, -30, -.2, 0), (.5, .3, 0, 0, 0)):
        w = Climb(x, z, yaw, None, y0, y1)
        rows = []
        for t in np.arange(0, w.seconds + .05, .05):
            p, a = w.at(t)
            rows.append([round(float(t), 3), *np.round(p, 5).tolist(), round((a + 180) % 360 - 180, 3)])
        out.append(dict(start=[x, y0, z], yaw=yaw, standY=y1, clip=w.clip, way=rows))
    for side, y1 in ((LEFT, 0), (RIGHT, -.3)):
        w = Fall(side, y1)
        rows = [[round(float(t), 3), *np.round(p, 5).tolist(), round(a, 3)] for t in np.arange(0, w.seconds + .05, .05) for p, a in (w.at(t),)]
        out.append(dict(falls=True, standY=y1, clip=w.clip, way=rows))
    return out


if __name__ == "__main__":
    f = ROOT / "tests" / "WarHorse.Tests" / "ways.json"
    f.write_text("[\n" + ",\n".join(json.dumps(g) for g in golden()) + "\n]\n")
    print(f)
