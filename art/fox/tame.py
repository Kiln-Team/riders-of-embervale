# SPDX-License-Identifier: MIT
"""The wild fox and its thief's game: it snatches a boot out of a pack, looks back over its shoulder with it, hides so that only the tail stands out of the leaves, and at last lays the boot down before you.

Told as in clips.py. New here: a tail that stands up bone by bone (`stands`), a mouth that goes to a place (`reaches`), and feet that stay on the ground while the fox's place turns and goes over it (`holds`; WAYS says how the code moves
the place).

  python3 art/fox/tame.py          writes models/mounts/fox/fox-wild-clips.glb, fox-wild.footfalls.json and fox-wild.made.json, beside the finished fox's own files, which stay as they are"""
import importlib.util
import json
import math
from pathlib import Path

import numpy as np

_q = importlib.util.spec_from_file_location("fox_moves", Path(__file__).with_name("clips.py"))          # by its place: other animals have a clips.py too
C = importlib.util.module_from_spec(_q)
_q.loader.exec_module(C)
L = C.L
from kit import follow, gait as gaits, standing  # noqa: E402
from kit.act import Act, Curve  # noqa: E402
from kit.clip import act_clip, drift, flick  # noqa: E402
from kit.follow import Style, arc  # noqa: E402
from kit.gait import FPS, TAU  # noqa: E402
from kit.space import D, Ry, about, at, bump, mix, smooth, unit  # noqa: E402

FORE, HIND = C.FORE, C.HIND
TAIL = [f"tail_{i:03d}" for i in range(1, 13)]
MOUTH = np.array([0.0, 1.555, 2.14])                                                             # between the lips in front, at rest
HOLD = np.array([.076, 1.552, 2.04])                                                             # there the teeth hold the boot's strap: at the left side, between the lower jaw (which ends at 2.11) and the edge of the lip


REACH = np.array([(-.9, .6), (-60, 60), (-80, 62), (-85, 85)])                                  # what the trunk may do: metres down and up, degrees of the whole trunk, neck, head


def solved(rig, row, x):
    """The trunk's keys for such a row, from the last ones x on. The leopard's shape.solve looks without limits: for a head held high it came back with a neck wound round by 673 degrees, right at the end and a whirl on the way there."""
    want, size = np.array([row["hip"], row["shoulder"], row["head"], row["look"] / 50]), np.array([1, 10, 10, 10.0])

    def miss(x):
        b = rig.Trunk(y=x[0], pitch=x[1], neck=x[2], head=x[3], loin=row["loin"], chest=row["chest"])
        h, s, k, look, _ = L.shape.places(rig, b)
        return np.array([h[1], s[1], k[1], look / 50]) - want
    e, damp = miss(x), 1e-3
    for _ in range(60):
        J = np.array([(miss(x + d) - e) / 1e-4 for d in np.diag(size) * 1e-4]).T
        to = np.clip(x - size * np.linalg.solve(J.T @ J + damp * np.eye(4), J.T @ e), *REACH.T)
        g = miss(to)
        if g @ g < e @ e:
            x, e, damp = to, g, max(damp / 4, 1e-7)
        else:
            damp *= 6
        if e @ e < 1e-9 or damp > 1e4:
            break
    if np.abs(e).max() > .02:
        print("   not reached:", {k: round(float(row[k]), 2) for k in ("hip", "shoulder", "head", "look")}, "off by", (e * [1, 1, 1, 50]).round(3).tolist(), "with neck and head", x[2:].round(1).tolist())
    return x


def trunk(rig, rows, more=None):
    """As the leopard's clips.trunk, with `solved`: rows of [(time, {hip, shoulder, head: metres; loin, chest, look: degrees; z: metres ahead}), ...]"""
    now, keys, x = {}, {}, np.zeros(4)
    for t, row in rows:
        now = now | row
        x = solved(rig, now, x)
        for k, v in (("y", x[0]), ("pitch", x[1]), ("loin", now["loin"]), ("chest", now["chest"]), ("neck", x[2]), ("head", x[3]), ("z", now.get("z", 0.0))):
            keys.setdefault(k, []).append((t, float(v)))
    return keys | (more or {})


def steep(way):
    """For `stands`: way(t) -> (how steep each bone of the tail is, degrees, 0 straight back, 90 up; how far it leans to its left, degrees)."""
    def told(t, n, p, long):
        up, side = way(t)
        e, s = up[n] * D, side[n] * D
        return np.array([math.sin(s), math.sin(e) * math.cos(s), -math.cos(e) * math.cos(s)])
    return told


def stands(rig, frames, told, much=lambda t: 1.0):
    """The tail as it is told: told(t, n, p, long) -> which way its bone n goes, that begins at p and is so long. much(t): 0 leaves it as it swings by itself."""
    rest = np.array([rig.p[j] for j in TAIL] + [np.array(rig.animal["loose"]["tail"]["tip"], float) * [-1, 1, 1]])
    bone = np.diff(rest, axis=0)
    long = np.linalg.norm(bone, axis=1)
    for i, f in enumerate(frames):
        t = i / FPS
        w = much(t)
        if w <= 0:
            continue
        R, p = f["pelvis"][:3, :3], at(f["pelvis"], rest[0])
        moves = {}
        for n, j in enumerate(TAIL):
            to = told(t, n, p, long[n])
            if w < 1:
                to = unit(to * w + f[j][:3, :3] @ bone[n] / long[n] * (1 - w))
            R = arc(R @ bone[n] / long[n], to) @ R
            M = np.eye(4)
            M[:3, :3], M[:3, 3] = R, p - R @ rest[n]
            moves[j] = M
            p = p + to * long[n]
        f.update(moves)
    return frames


NECK = (("neck_001", .15), ("neck_002", .20), ("neck_003", .22), ("neck_004", .23), ("head", .20))      # how the joints share a turn
ON_HEAD = ["jaw", "ear_L", "ear_R", "eye_L", "eye_R"]


def turned(rig, frames, angle):
    """The raised neck turns round upright, as an owl's: each of its joints a share, so that what it looks at stays level. angle(t, a): degrees to its left, a being where the nose points so far. (The yaw of the trunk's keys turns each joint round its own axis: with a steep neck the nose then points at the
    ground.)"""
    for i, f in enumerate(frames):
        nose = f["head"][:3, 2]
        a = angle(i / FPS, math.atan2(nose[0], nose[2]) / D)
        if a:
            for n, (j, share) in enumerate(NECK):
                M = about(at(f[j], rig.p[j]), Ry(a * share))
                for k in [q for q, _ in NECK[n:]] + ON_HEAD:                                       # the joints all hang on the root, so each is told by itself
                    f[k] = M @ f[k]
    return frames


def step(feet, k, t0, t1, z0, z1, high=.07):
    """A small step of a foot that otherwise stands. It comes down flat: with the toes up, the heel of so big a paw goes 2 cm into the ground."""
    q, mid = feet[k], (t0 + t1) / 2
    for n, rest, more in (("z", z0, [(t0, z0), (t1, z1)]), ("y", 0, [(t0, 0), (mid, high), (t1, 0)]), ("pitch", 0, [(t0, 0), (t0 + (t1 - t0) * .3, 22), (t1 - (t1 - t0) * .12, 0)])):
        q[n] = q.get(n, [(0, rest)]) + more


def holds(rig, feet, key, way, spans, T, high):
    """A foot over ground its place turns and goes over (as LEOPARD's `stands_on`). spans: [(down, up, its place in the world: x, z, degrees), ...]; between two of them it is in the air."""
    leg = rig.legs[key]

    def inside(w, t):
        x, z, a = way(t)
        c, s, q = math.cos(a * D), math.sin(a * D), np.array(w[:2]) - [x, z]
        return np.array([q[0] * c - q[1] * s, q[0] * s + q[1] * c, w[2] - a])
    rows = {n: [] for n in ("x", "y", "z", "yaw", "pitch")}
    for i in range(round(T * FPS) + 1):
        t = i / FPS
        on = next((q for q in spans if q[0] - 1e-9 <= t <= q[1] + 1e-9), None)
        y = p = 0.0
        if on:
            q = inside(on[2], t)
        else:
            a, b = max(q for q in spans if q[1] < t), min(q for q in spans if q[0] > t)
            u = (t - a[1]) / (b[0] - a[1])
            k = smooth(u, 0, 1)
            q = inside(a[2], t) * (1 - k) + inside(b[2], t) * k
            y, p = high * math.sin(math.pi * u) ** 1.2, 30 * bump(u, 0, .28, .32, .85)
        for n, v in (("x", q[0] - leg.T[0]), ("z", q[1] - leg.T[2]), ("yaw", q[2]), ("pitch", p), ("y", y)):
            rows[n].append((t, float(v)))
    feet[key] |= rows


def world(way, t, x, z):
    """A place beside the fox, as it has it at t -> (x, z, how it is turned) in the world."""
    a, b, d = way(t)
    c, s = math.cos(d * D), math.sin(d * D)
    return a + x * c + z * s, b - x * s + z * c, d


def after(tail, angle=None):
    """What an act_clip takes as `loose`: the neck turns, everything swings by itself, then the tail is told (None: it swings like the rest)."""
    def loose(rig, frames, loop, style, fps, wind):
        if angle:
            turned(rig, frames, angle)
        follow.run(rig, frames, loop, style, fps, wind)
        return stands(rig, frames, *tail) if tail else frames
    return loose


def deeper(loose, deep):
    """What an act_clip takes as `loose`, and then the whole animal lower, paws and all: deep(t) metres. Its place stays on the ground, so everything that reaches for it does too."""
    def told(rig, frames, *how):
        loose(rig, frames, *how)
        for i, f in enumerate(frames):
            d = deep(i / FPS)
            if d:
                for j, M in f.items():
                    f[j] = M = M.copy()
                    M[1, 3] -= d
        return frames
    return told


def reaches(rig, row, point, tip=MOUTH, rounds=40):
    """The row with which `tip` of the head is at `point`: how far it leans out and how high it holds its head."""
    x, last = np.array([row.get("z", 0.0), row["head"]]), [np.zeros(4)]

    def where(x):
        q = last[0] = solved(rig, row | dict(head=x[1]), last[0])
        return (at(L.shape.body.pose_trunk(rig, rig.Trunk(y=q[0], pitch=q[1], neck=q[2], head=q[3], loin=row["loin"], chest=row["chest"], z=x[0]))[1]["head"], tip) - point)[1:]
    for _ in range(rounds):
        e = where(x)
        J = np.column_stack([(where(x + d) - e) / 1e-3 for d in np.eye(2) * 1e-3])
        x = x - np.clip(np.linalg.solve(J.T @ J + 1e-5 * np.eye(2), J.T @ e), -.06, .06)
    print("reaches", point, "with", x.round(3), "off by", np.abs(where(x)).max().round(4))
    return row | dict(z=float(x[0]), head=float(x[1]))


# ------------------------------------------------------------------------------------------------------------------- the theft
PACK = np.array([0.0, 1.14, 2.84])                                                               # where its teeth close on the strap that sticks out of the pack
BITES, FREE = .55, .85                                                                           # seconds


def snatch(rig, T=1.30):
    """Long as a rubber band: the fore paws steal forward, the shoulders weaving, the neck goes out, the rump wiggles once like a cat's before it jumps; the hind legs stay where they are, ready to be off. Teeth, a tug with the whole back from side to side, and it is free."""
    home, end = rig.animal["stand"]["feet"], L.stood(rig)
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    step(feet, "lf", .04, .25, home["lf"], home["lf"] + .80, .07)
    step(feet, "rf", .17, .41, home["rf"], home["rf"] + 1.05, .08)
    step(feet, "rf", .84, 1.05, home["rf"] + 1.05, home["rf"], .12)
    step(feet, "lf", .91, 1.13, home["lf"] + .80, home["lf"], .12)
    h, s, k = end["hip"], end["shoulder"], end["head"]
    out = reaches(rig, dict(hip=h - .26, shoulder=s - .50, loin=-6, chest=9, head=k - .45, look=6, z=.45), PACK)
    tug = out | dict(hip=h - .42, shoulder=s - .34, loin=22, chest=-6, z=out["z"] - .20, head=out["head"] + .04, look=-8)
    rows = [(0, end), (.14, dict(hip=h - .10, shoulder=s - .16, head=k - .22, look=-4, z=.02)), (BITES - .04, out), (BITES + .04, out), (.70, tug), (.76, tug | dict(z=tug["z"] + .06)), (FREE, tug | dict(z=tug["z"] - .10, head=k - .30, look=6)), (1.06, end | dict(hip=h - .12, z=-.12, look=8)), (T, end)]
    table = trunk(rig, rows, {"jaw": [(0, 0), (.36, 0), (.48, 20), (BITES, 2), (T, 0)], "head_roll": [(0, 0), (.4, 0), (BITES, 6), (.66, -12), (.76, 10), (FREE, -8), (1.1, 0), (T, 0)], "head_yaw": [(0, 0), (BITES, 0), (.66, 7), (.76, -8), (FREE, 0), (T, 0)],
                                "ear_l": [(0, 0), (.3, 26), (BITES, 34), (.9, 10), (T, -4)], "ear_r": [(0, 0), (.3, 30), (BITES, 34), (.95, 10), (T, -4)], "tail": [(0, 0), (.4, 4), (.7, 24), (T, 4)], "tail_curl": [(0, 0), (.4, -34), (.8, -10), (T, 0)]})

    def alive(t, b):
        one, two = bump(t, .02, .12, .18, .30), bump(t, .16, .28, .34, .46)                        # the shoulders go with the paw that steps, the rump the other way
        w, c = bump(t, .24, .32, .44, .54), math.sin(TAU * 4.6 * (t - .24))                         # the wiggle before the jump
        g, d = bump(t, BITES, .62, .78, .90), math.sin(TAU * 4.0 * (t - BITES))                     # the tug
        back = bump(t, .90, 1.00, 1.06, 1.24)
        b.chest_yaw += 10 * (one - two) - 5 * w * c - 11 * g * d - 8 * back
        b.loin_yaw += -9 * (one - two) + 15 * w * c + 19 * g * d + 10 * back
        b.loin_roll += -8 * w * c - 9 * g * d
        b.roll += 4 * (two - one)
        b.tail_yaw += 22 * w * c + 26 * g * math.sin(TAU * 4.0 * (t - BITES) - .8)
        b.tail_curl_yaw += 30 * w * math.sin(TAU * 4.6 * (t - .24) - 1.0) + 40 * g * math.sin(TAU * 4.0 * (t - BITES) - 1.7)
    return act_clip(rig, "snatch", Act(rig, T, table, feet, alive, soft=.02), False, Style(), steps=[("lf", .25, .2), ("rf", .41, .2), ("rf", 1.05, .4), ("lf", 1.13, .4)], moments=[dict(kind="tug", at=BITES, strength=.6), dict(kind="free", at=FREE, strength=.6)],
                    loose=after(None, lambda t, a: -.75 * a * bump(t, .04, .20, .80, 1.05)))          # whatever the back does, the nose stays on the bag


# ------------------------------------------------------------------------------------------------------------------- come on, then
def look_back(rig, T=3.2, side=1):
    """Turned away from you, it looks over its shoulder, the thing in its mouth; the tail swings, and once a round it bounces on its fore paws: come on!"""
    end, home = L.stood(rig), rig.animal["stand"]["feet"]
    hop = (2.10, 2.52)
    feet = {k: {"z": [(0, home[k])]} for k in rig.legs}
    for i, k in enumerate(FORE):
        a, b = hop[0] + .03 * i, hop[1] + .02 * i
        feet[k] |= {"y": [(0, 0), (a, 0), ((a + b) / 2, .27), (b, 0), (T, 0)], "pitch": [(0, 0), (a, 0), (a + .10, 26), (b, 0), (T, 0)], "load": [(0, 0), (hop[0] - .1, .5), (hop[0], 0), (b, 0), (b + .08, 1.0), (T, 0)]}
    lame = "lf" if side > 0 else "rf"                                                             # the paw on the side it looks to hangs in the air: it was just going on
    feet[lame] |= {"free": [(0, 1), (hop[1] - .12, 1), (hop[1], 0), (hop[1] + .10, 0), (hop[1] + .42, 1), (T, 1)]}
    L.flown([rig.legs[lame]], feet, [(0, dict(angle=24, long=.70, curl=58)), (.9, dict(angle=21, long=.71, curl=62)), (hop[0], dict(angle=26, long=.68, curl=58)), (hop[1] - .12, dict(angle=20, long=.86, curl=20)), (hop[1] + .10, dict(angle=8, long=.93, curl=0)), (hop[1] + .42, dict(angle=26, long=.69, curl=60)), (T, dict(angle=24, long=.70, curl=58))])
    h, s, k = end["hip"], end["shoulder"], end["head"]
    here = dict(hip=h - .04, shoulder=s - .02, loin=end["loin"], chest=end["chest"], head=k + .02, look=0, z=0.0)
    rows = [(0, here), (hop[0] - .14, here), (hop[0] - .02, here | dict(hip=h - .10, shoulder=s - .25, head=k - .20, z=-.08)), ((hop[0] + hop[1]) / 2, here | dict(hip=h - .12, shoulder=s + .20, head=k + .22, z=-.02)), (hop[1] + .06, here | dict(shoulder=s - .16, head=k - .12)), (hop[1] + .34, here), (T, here)]
    hold = dict(chest_yaw=20, neck_yaw=78, head_yaw=38, loin_yaw=-9, neck_roll=-6)
    way = drift(T, 31, 1.0, (1, 2))

    def lively(t, b):
        standing.add(b, {f: v * side for f, v in hold.items()})
        c = bump(t, .55, .75, 1.45, 1.70)                                                        # a tilt of the head: well?
        b.head_roll += side * (5 + 13 * c + 2 * way(t))
        b.breath += .9 * math.sin(TAU * t / (T / 2))
        b.tail_yaw += 17 * math.sin(TAU * t / (T / 2))
        b.tail_curl_yaw += 34 * math.sin(TAU * t / (T / 2) - .9)
        b.tail += 12
        b.tail_curl -= 14
        b.loin_yaw += 5 * math.sin(TAU * t / (T / 2) - .3)
        b.loin_roll -= 3 * math.sin(TAU * t / (T / 2) - .3)
        b.ear_l += -4 + 5 * c
        b.ear_r += -4
    return act_clip(rig, "look_back", Act(rig, T, trunk(rig, rows), feet, lively), True, Style(), steps=[(k_, hop[1] + .02 * i, .4) for i, k_ in enumerate(FORE)], moments=[dict(kind="exhale", at=.4, strength=.3)])


# ------------------------------------------------------------------------------------------------------------------- nobody sees me
UP = (22, 48, 70, 84, 91, 95, 97, 97, 95, 90, 82, 72)                                            # how steep each bone of the tail is
TWITCH = ((.30, 1.0, 1), (.56, .8, -1), (1.85, .6, 1), (2.80, 1.0, -1), (3.04, .7, 1))           # when, how much, to which side
FLAT_DOWN = dict(hip=.76, shoulder=.54, loin=20, chest=-4, head=.62, look=-12, z=0.0)
FLAT_FEET = dict(lf=(.03, .34), rf=(-.03, .26), lh=(.06, .30), rh=(-.06, .36))                    # metres to its left and ahead of where each paw is at rest
STIFF = (26, 60, 84, 90, 90, 90, 90, 90, 90, 90, 90, 90)
BED, DEEP = .22, .90                                                                             # metres it lies lower than on flat ground: the whole tail stands out, and no ear and no back; only the tail's tip stands out. What lies between by blending the two


def flat_feet():
    return {k: {"x": [(0, x)], "z": [(0, z)]} for k, (x, z) in FLAT_FEET.items()}


def trembles(t, much=1.0):
    """The tail straight as a candle; only its tip shivers."""
    return list(STIFF), [much * 2.6 * (n / 11) ** 4 * math.sin(TAU * 11 * t) for n in range(12)]


def hush(rig, name="hush", deep=BED, T=2.0):
    """It has heard you. From one picture to the next the tail stands stiff and dead still (the code goes over into this clip without any blending), and then its tip begins to shiver, ever so little. Not a breath."""
    def still(t, b):
        b.ear_l += 54
        b.ear_r += 54
    return act_clip(rig, name, Act(rig, T, trunk(rig, [(0, FLAT_DOWN)]), flat_feet(), still), True, Style(), loose=deeper(after((steep(trembles),)), lambda t: deep))


def waves(t, T=4.0):
    """The tail as it stands out of the leaves and twitches; before 0 it only sways."""
    up, lean = list(UP), [0.0] * 12
    for w, much, s in TWITCH:
        for n in range(12):
            u = n / 11
            lean[n] += 54 * s * much * u ** 1.3 * flick(t, w + .012 * n * u, .34)
            up[n] -= 16 * much * u ** 2 * flick(t, w + .015 * n * u, .40)
    slow = math.sin(TAU * t / T)
    return [e + 3 * slow * n / 11 for n, e in enumerate(up)], [x + 5 * math.sin(TAU * t / T + 1.1 - n * .12) * n / 11 for n, x in enumerate(lean)]


def hide(rig, name="hide", deep=BED, T=4.0):
    """As flat as it gets, the nose between its paws, sure that nobody can see it; and above the leaves its tail stands straight up and twitches."""
    def still(t, b):
        b.breath += .7 * math.sin(TAU * t / 2.0)
        b.y += .004 * math.sin(TAU * t / 2.0)
        b.ear_l += 52 - 22 * bump(t, 1.2, 1.35, 1.7, 1.9)
        b.ear_r += 52 - 22 * bump(t, 2.4, 2.55, 2.8, 3.0)

    return act_clip(rig, name, Act(rig, T, trunk(rig, [(0, FLAT_DOWN)]), flat_feet(), still), True, Style(), loose=deeper(after((steep(waves),)), lambda t: deep))


SETTLES = .92                                                                                    # seconds: the tail stands as in `hide` from then on


def dive_in(rig, T=1.30):
    """Out of the air (`leap_fly`) nose first into the leaves, where `leap_land` would come down on the grass: fore paws and nose strike, and the rump stays up. Both hind legs paddle in the air to push the rest of it in, the tail thrashes; in it slides, a wriggle of the hips,
    and up comes the tail, straight as a flag. A last shiver, and it is sure that it is gone. Ends in the first picture of `hide`."""
    y = C.hangs(rig)
    h, s, k, look, _ = L.shape.places(rig, rig.Trunk(**C.DOWN, y=y))
    first = dict(hip=h[1], shoulder=s[1], loin=C.DOWN["loin"], chest=C.DOWN["chest"], head=k[1], look=look, z=0.0)
    rows = [(0, first), (.07, dict(hip=h[1] - .03, shoulder=s[1] - .14, loin=18, chest=-23, head=k[1] - .20, look=look - 4, z=.05)), (.18, dict(hip=1.66, shoulder=.96, loin=14, chest=-15, head=.98, look=-50, z=.10)),
            (.32, dict(hip=1.72, shoulder=.80, loin=12, chest=-8, head=.82, look=-33, z=.08)), (.46, dict(hip=1.60, shoulder=.72, loin=4, chest=-8, head=.76, look=-27, z=.06)), (.58, dict(hip=1.54, shoulder=.66, loin=14, chest=-6, head=.70, look=-20, z=.04)),
            (.80, dict(hip=.84, shoulder=.56, loin=24, chest=-4, head=.62, look=-12, z=.0)), (.90, FLAT_DOWN | dict(hip=.70)), (1.04, FLAT_DOWN), (T, FLAT_DOWN)]
    feet, hung = {q: {} for q in rig.legs}, Act(rig, 1, {a: [(0, v)] for a, v in C.DOWN.items()} | {"y": [(0, y)]}, L._hung(rig, C.HANG_FORE, C.HANG_HIND)).pose(0)[0]
    for i, q in enumerate(FORE):                                                                 # they strike where they hang, and in the leaves they go under the chin
        leg, on = rig.legs[q], .03 * i
        z, (x1, z1), a = float(at(hung[leg.parts[-1][0]], leg.T)[2] - leg.T[2]), FLAT_FEET[q], .50 + .09 * i
        feet[q] = {"free": [(0, 1), (on, 0)] if i else [(0, 0)], "load": [(0, 0), (on + .09, 1.4), (.40, .6), (T, 0)], "x": [(0, 0), (a, 0), (a + .20, x1)], "z": [(0, z), (a, z), (a + .20, z1)], "y": [(0, 0), (a, 0), (a + .10, .07), (a + .20, 0)],
                   "pitch": [(0, 7), (.05 + on, 0), (a, 0), (a + .06, 18), (a + .20, 0)]}
        if i:
            L.flown([leg], feet, [(0, dict(angle=C.HANG_FORE["angle"][1], long=C.HANG_FORE["long"][1], curl=6)), (.03, dict(angle=C.HANG_FORE["angle"][1] - 3, long=.90, curl=0))])
    for i, q in enumerate(HIND):                                                                 # they paddle, one after the other
        leg, late, (x1, z1) = rig.legs[q], .12 * i, FLAT_FEET[q]
        down = .74 + .06 * i
        feet[q] = {"free": [(0, 1), (down - .14, 1), (down, 0)], "x": [(0, x1)], "z": [(0, z1)], "load": [(0, 0), (down, 0), (down + .08, .9), (T, 0)]}
        L.flown([leg], feet, [(0, dict(angle=C.HANG_HIND["angle"][i], long=C.HANG_HIND["long"][i], curl=40)), (.12 + late, dict(angle=-58, long=.93, curl=46)), (.24 + late, dict(angle=-4, long=.62, curl=16)), (.36 + late, dict(angle=-60, long=.95, curl=48)),
                              (.48 + late, dict(angle=-6, long=.62, curl=16)), (down - .06, dict(angle=-26, long=.66, curl=20)), (down, dict(angle=6, long=.52, curl=6))])
    table = trunk(rig, rows, {"tail": [(0, C.DOWN["tail"]), (.12, 34), (.34, 26), (.60, 20), (.80, 40), (T, 30)], "tail_curl": [(0, C.DOWN["tail_curl"]), (.2, -8), (T, 0)], "ear_l": [(0, 6), (.05, 34), (.6, 40), (SETTLES, 52), (T, 52)], "ear_r": [(0, 6), (.05, 34), (.6, 40), (SETTLES, 52), (T, 52)]})

    def alive(t, b):
        p, a = bump(t, .10, .22, .54, .74), TAU * t / .24                                        # the rump goes with the paddling
        b.loin_yaw += 9 * p * math.sin(a)
        b.loin_roll += 7 * p * math.sin(a - .6)
        b.tail_yaw += 30 * p * math.sin(a / 1.5 - .8)
        b.tail_curl_yaw += 44 * p * math.sin(a / 1.5 - 1.7)
        w, c = bump(t, .72, .80, .94, 1.08), math.sin(TAU * (t - .72) / .17)                      # and it wriggles itself a place
        b.loin_yaw += 10 * w * c
        b.chest_yaw -= 5 * w * c
        b.loin_roll -= 6 * w * c

    def tail(t):
        up, lean = waves(t - T)
        flag = bump(t, SETTLES - .20, SETTLES, SETTLES + .04, T - .02)                           # it comes up too fast and swings over, the tip last
        return [e + 9 * flag * n / 11 for n, e in enumerate(up)], [x + 26 * flag * (n / 11) ** 1.4 * math.sin(TAU * (t - SETTLES) / .26 - .16 * n) for n, x in enumerate(lean)]
    return act_clip(rig, "dive_in", Act(rig, T, table, feet, alive, soft=.015, clear=True), False, Style(), steps=[("lf", 0.0, .7), ("rf", .03, .7)],
                    moments=[dict(kind="landing", at=0.0, strength=.45), dict(kind="exhale", at=.14, strength=.6), dict(kind="chuckle", at=1.06, strength=.35)],
                    loose=deeper(after((steep(tail), lambda t: smooth(t, SETTLES - .30, SETTLES))), lambda t: BED * smooth(t, .54, .92)))


# ------------------------------------------------------------------------------------------------------------------- found
UPS, LANDS, SHAKES, BOWS, RISES = 1.12, 1.70, (2.00, 2.74), (3.00, 3.94), 4.24                     # seconds: it leaves the ground, comes down, shakes itself from when until when, is all the way down in the bow from when until when, stands again
OUT = (3.45, .05, 227.0)                                                                         # where its place is then: metres to its left, metres ahead, degrees round to its left


def leaves(t):
    """The way of its place as it is found: up and out over the leaves to its left, turning in the air until it faces whoever pulled."""
    a, b = smooth(t, UPS - .06, LANDS + .10), smooth(t, UPS - .10, LANDS + .06)
    return OUT[0] * a, OUT[1] * a, OUT[2] * b


def found(rig, T=4.4):
    """Somebody has it by the tail. The head shoots up out of the leaves, ears and all; a beat; it looks round: you?! Then straight up, round in the air, down before you with all fours; it shakes the leaves off from the nose to the tail's tip, and bows: elbows on the
    ground, rump up, the tail wagging as wide as it goes. And up again: catch me."""
    home, end = rig.animal["stand"]["feet"], L.stood(rig)
    h, s, k = end["hip"], end["shoulder"], end["head"]
    feet = flat_feet()
    far = {"lf": (.10, .56), "rf": (-.10, .44), "lh": (.10, .02), "rh": (-.10, -.08)}               # as it lands, shakes and bows: stands wide
    for i, q in enumerate(("lf", "rf", "lh", "rh")):
        leg, on, off = rig.legs[q], LANDS + (0, .03, .07, .10)[i], UPS - (.05, .03, 0, .01)[i]
        x0, z0 = FLAT_FEET[q]
        first = world(leaves, 0, leg.T[0] + x0, leg.T[2] + z0)
        then = world(leaves, T, leg.T[0] + far[q][0], leg.T[2] + far[q][1] - (.30 if q in FORE else 0))
        reach = world(leaves, T, leg.T[0] + far[q][0], leg.T[2] + far[q][1])
        last = world(leaves, T, leg.T[0], leg.T[2] + home[q])
        go = BOWS[0] - .26 + .05 * i
        spans = [(0, off, first), (on, go, then), (go + .16, BOWS[1] + .06 + .04 * i, reach), (BOWS[1] + .22 + .04 * i, T, last)] if q in FORE else [(0, off, first), (on, BOWS[1] + .12 + .06 * i, then), (BOWS[1] + .28 + .06 * i, T, last)]
        holds(rig, feet, q, leaves, spans, T, .07)
        feet[q]["free"] = [(0, 0), (off, 0), (off + .06, 1), (on - .05, 1), (on, 0), (T, 0)]
        feet[q]["load"] = [(0, 0), (on, 0), (on + .07, 1.5), (on + .30, .2), (BOWS[0], .8 if q in FORE else .2), (BOWS[1], .8 if q in FORE else .2), (T, 0)]
    L.flown([rig.legs[q] for q in FORE], feet, [(0, dict(angle=(20, 12), long=.60, curl=50)), (UPS, dict(angle=(12, 4), long=(.74, .78), curl=40)), (UPS + .20, dict(angle=(34, 22), long=(.52, .56), curl=84)), (LANDS - .16, dict(angle=(30, 24), long=(.74, .78), curl=34)), (LANDS, dict(angle=(16, 14), long=(.90, .88), curl=4))])
    L.flown([rig.legs[q] for q in HIND], feet, [(0, dict(angle=(0, 4), long=.50, curl=10)), (UPS, dict(angle=(-16, -10), long=(.95, .93), curl=16)), (UPS + .22, dict(angle=(8, -8), long=(.60, .66), curl=58)), (LANDS - .12, dict(angle=(12, 4), long=(.70, .74), curl=30)), (LANDS + .08, dict(angle=(4, 0), long=(.84, .84), curl=4))])
    peek = dict(hip=.98, shoulder=1.40, loin=6, chest=4, head=2.14, look=-9)
    bow = dict(hip=h + .06, shoulder=.66, loin=-10, chest=6, head=1.06, look=10, z=-.36)
    wide = dict(hip=h - .10, shoulder=s - .12, loin=8, chest=-2, head=k - .20, look=-4, z=-.04)
    rows = [(0, FLAT_DOWN), (.08, FLAT_DOWN | dict(z=-.05)), (.22, peek | dict(z=0.0, shoulder=1.42, head=2.18)), (.30, peek), (.50, peek), (.62, peek | dict(head=2.09)), (UPS - .20, peek | dict(head=2.13)), (UPS - .06, dict(hip=.80, shoulder=.92, loin=30, chest=-6, head=1.60, look=0)), (UPS + .06, dict(hip=1.50, shoulder=1.86, loin=4, chest=0, head=2.36, look=4)),
            ((UPS + LANDS) / 2, dict(hip=2.00, shoulder=2.12, loin=26, chest=-6, head=2.50, look=-10)), (LANDS, dict(hip=1.52, shoulder=1.30, loin=16, chest=-2, head=1.80, look=-6)), (LANDS + .13, dict(hip=h - .34, shoulder=s - .42, loin=26, chest=-8, head=k - .56, look=-8)), (SHAKES[0], wide), (SHAKES[1], wide),
            (BOWS[0] - .20, dict(hip=h - .06, shoulder=s - .06, loin=2, chest=2, head=k - .04, look=4, z=-.08)), (BOWS[0] - .02, bow | dict(shoulder=.60, head=.98)), (BOWS[0] + .10, bow), (BOWS[1], bow), (BOWS[1] + .17, dict(hip=h - .12, shoulder=s - .10, loin=14, chest=-2, head=k + .02, look=4, z=-.10)), (RISES, end), (T, end)]
    look = [(0, 0), (.44, 0), (.62, 1.04), (.70, 1), (UPS - .12, 1), (UPS + .16, .5), (LANDS, .1), (LANDS + .16, 0), (T, 0)]                                       # over its left shoulder
    L_look = Curve(look)
    turns = {f: [(t, x * v) for t, v in look] for f, x in (("chest_yaw", 20), ("loin_yaw", 4))}
    table = trunk(rig, rows, turns | {"ear_l": [(0, 54), (.10, 54), (.18, -10), (UPS - .1, -8), (UPS + .1, 24), (LANDS, 20), (LANDS + .3, 0), (T, -4)], "ear_r": [(0, 54), (.10, 54), (.18, -10), (UPS - .1, -8), (UPS + .1, 24), (LANDS, 20), (LANDS + .3, 0), (T, -4)]})

    def alive(t, b):
        w = bump(t, SHAKES[0], SHAKES[0] + .12, SHAKES[1] - .26, SHAKES[1])
        a = TAU * 5.4 * (t - SHAKES[0])
        for f, x, late in (("head_roll", 34, 0), ("head_yaw", 9, .4), ("neck_roll", 15, .5), ("chest_roll", 10, 1.0), ("chest_yaw", 15, 1.0), ("roll", 5, 1.3), ("loin_roll", 14, 2.0), ("loin_yaw", 21, 2.2), ("tail_yaw", 30, 2.9), ("tail_curl_yaw", 40, 3.6), ("x", .03, 1.2)):          # it runs through the body from front to back
            v = smooth(t, SHAKES[0] + .05 * late, SHAKES[0] + .05 * late + .12) * (1 - smooth(t, SHAKES[1] - .30 + .07 * late, SHAKES[1] - .06 + .07 * late))
            setattr(b, f, getattr(b, f) + x * v * math.sin(a - late))
        b.ear_l_yaw += 26 * w * math.sin(a - .9)
        b.ear_r_yaw -= 26 * w * math.sin(a - .9)
        g = bump(t, BOWS[0] - .12, BOWS[0] + .08, BOWS[1], BOWS[1] + .18)                           # the rump goes with the tail, the head stays on you
        c = math.sin(TAU * 2.9 * (t - BOWS[0]) + .6)
        b.loin_yaw += 17 * g * c
        b.chest_yaw -= 13 * g * c
        b.loin_roll -= 9 * g * c
        o = bump(t, LANDS - .22, LANDS + .02, LANDS + .10, SHAKES[0] + .10)                         # its hindquarters swing on when the fore paws are down already
        b.loin_yaw -= 16 * o
        b.chest_yaw += 7 * o
        b.neck_yaw += 12 * o
        b.tail_yaw += 26 * o
        b.head_roll += 9 * g
        b.breath += .8 * math.sin(TAU * t / .9) * smooth(t, .7, 1.2)
        b.head_roll += 11 * bump(t, .74, .84, UPS - .16, UPS - .04)                               # its head a little aside: you?!

    def tail(t):
        pull = bump(t, 0, .06, .10, .24)
        up = [e - 34 * pull * (n / 11) ** .5 for n, e in enumerate(STIFF)]
        lean = trembles(t, 1 - smooth(t, .3, .6))[1]
        g, c = smooth(t, BOWS[0] - .20, BOWS[0]), TAU * 2.9 * (t - BOWS[0]) + .6
        if g > 0:
            up = [(1 - g) * u + g * (40 + 40 * min(n / 4, 1) - 1.6 * n) for n, u in enumerate(up)]
            lean = [g * 60 * min((n + 1) / 5, 1) * math.sin(c - .13 * n) for n in range(12)]
        return up, lean
    hold = lambda t: 1 - smooth(t, UPS + .10, UPS + .42) + bump(t, BOWS[0] - .20, BOWS[0] + .02, BOWS[1] + .04, BOWS[1] + .26)  # noqa: E731
    return act_clip(rig, "found", Act(rig, T, table, feet, alive, soft=.02, clear=True), False, Style(), steps=[("lf", LANDS, .8), ("rf", LANDS + .03, .8), ("lh", LANDS + .07, .7), ("rh", LANDS + .10, .7), ("lf", BOWS[0] - .10, .4), ("rf", BOWS[0] - .05, .4)],
                    moments=[dict(kind="yip", at=.10, strength=.7), dict(kind="landing", at=LANDS, strength=.5), dict(kind="shake", at=SHAKES[0], strength=.8), dict(kind="chuckle", at=BOWS[0] + .10, strength=.6)], loose=deeper(after((steep(tail), hold), lambda t, a: 134 * L_look(t) - .92 * a * bump(t, BOWS[0] - .30, BOWS[0] - .05, BOWS[1] + .05, RISES)), lambda t: BED * (1 - smooth(t, .06, .26))))          # in the bow the head stays on you, whatever the rump does


# ------------------------------------------------------------------------------------------------------------------- there you are
LETS_GO, FALLS, SHOVES, PUSHES, LOOKS = 1.05, .20, 1.48, 1.72, 2.28                              # seconds: the teeth open; so long the boot takes to tip over; the nose is against its sole; the push is over; it looks up
LIES = np.array([HOLD[0], .55, 2.34])                                                            # where its teeth hold the strap as the boot touches the ground


def lay_down(rig, T=2.80):
    """The head goes down to your feet and lets go of the boot, which tips over away from it; it draws back, puts its nose to the sole and shoves it nearer to you (den.py reckons the boot's way from this clip); then it looks up from below, ears forward, its head a little aside."""
    end, home = L.stood(rig), rig.animal["stand"]["feet"]
    h, s, k = end["hip"], end["shoulder"], end["head"]
    feet = {q: {"z": [(0, home[q])]} for q in rig.legs}
    step(feet, "lf", .10, .34, home["lf"], home["lf"] + .30, .08)
    step(feet, "lf", 2.36, 2.60, home["lf"] + .30, home["lf"], .08)
    low = dict(hip=h - .10, shoulder=s - .46, loin=10, chest=-8, head=.95, look=-38, z=.42)
    down = reaches(rig, low, LIES, HOLD)
    back = reaches(rig, low | dict(look=-34), np.array([0, .42, 1.98]))
    behind = reaches(rig, low | dict(look=-26), np.array([0, .12, 1.90]))
    push = reaches(rig, low | dict(look=-24), np.array([0, .13, 2.22]))
    rows = [(0, end), (.34, dict(hip=h - .02, shoulder=s - .14, head=k - .35, look=-18, z=.04)), (LETS_GO - .12, down), (LETS_GO + .05, down), (1.30, back), (SHOVES - .02, behind), (PUSHES, push), (PUSHES + .08, push), (LOOKS, dict(hip=h - .06, shoulder=s - .42, loin=10, chest=-4, head=1.17, look=13, z=.10)), (2.52, {}), (T, end)]
    table = trunk(rig, rows, {"jaw": [(0, 0), (LETS_GO - .08, 0), (LETS_GO, 13), (LETS_GO + .2, 0), (T, 0)], "head_roll": [(0, 0), (PUSHES, 0), (LOOKS - .05, 15), (2.54, 15), (T, 0)], "ear_l": [(0, 0), (.5, 14), (1.78, 14), (LOOKS, -8), (T, 0)], "ear_r": [(0, 0), (.5, 14), (1.78, 14), (LOOKS + .05, -8), (T, 0)],
                                "tail": [(0, 0), (1.0, -10), (1.88, -8), (LOOKS, 14), (T, 0)]})

    def alive(t, b):
        w, c = bump(t, .02, .30, .70, 1.00), math.sin(TAU * t / .80)                                # it comes with a sway, a little ashamed
        lies = smooth(t, .62, 1.02) * (1 - smooth(t, 1.88, 2.18))                                    # bent to one side over the boot; then, as it looks up, to the other
        up = smooth(t, 1.92, 2.26) * (1 - smooth(t, 2.48, 2.76))
        p = bump(t, SHOVES - .06, PUSHES - .06, PUSHES + .04, 1.96)                                         # the push comes from the hind legs
        b.loin_yaw += 11 * w * c + 17 * lies - 20 * up - 6 * p
        b.chest_yaw += -8 * w * c - 10 * lies + 11 * up
        b.loin_roll += -5 * w * c - 5 * lies + 7 * up
        b.roll += 3 * lies - 4 * up
        b.loin += 7 * p
        g = bump(t, .70, 1.0, 1.6, 1.9) + 1.5 * bump(t, 2.03, 2.23, 2.54, 2.78)
        b.tail_yaw += 13 * g * math.sin(TAU * 1.7 * t)
        b.tail_curl_yaw += 24 * g * math.sin(TAU * 1.7 * t - 1.0)
    return act_clip(rig, "lay_down", Act(rig, T, table, feet, alive, soft=.03), False, Style(), steps=[("lf", .34, .3), ("lf", 2.60, .3)], moments=[dict(kind="drop", at=LETS_GO + FALLS, strength=.4), dict(kind="scrape", at=SHOVES + .04, strength=.4), dict(kind="whine", at=LOOKS, strength=.5)],
                    loose=after(None, lambda t, a: -.85 * a * bump(t, .10, .40, 2.48, 2.76)))


# ------------------------------------------------------------------------------------------------------------------- and off
TURNS, PIVOT = 150.0, -.60                                                                       # how far round it is thrown at the most, and the point it turns about: between its hind paws, metres ahead of its middle
ROUND, OFF, PUSH, WHIRLS = (.06, .50), .34, 10.6, .85                                             # seconds in which it turns; from when it goes ahead, how fast it gains speed (m/s in a second), how long it all takes: it leaves with 5.4 m/s


def whirls(share):
    """Its way for a turn of share * TURNS degrees (left, ahead, turn), as herd.bolt does it for the horse."""
    n = 400
    dt, x, z, rows = WHIRLS / n, 0.0, 0.0, []
    for i in range(n + 1):
        a = share * TURNS * smooth(i * dt, *ROUND)
        s, c = math.sin(a * D), math.cos(a * D)
        rows.append((x - PIVOT * s, z + PIVOT - PIVOT * c, a))
        v = PUSH * max(0.0, (i + .5) * dt - OFF)
        x, z = x + v * s * dt, z + v * c * dt
    rows, ts = np.array(rows), np.linspace(0, WHIRLS, n + 1)
    return lambda t: tuple(float(np.interp(t, ts, rows[:, i])) for i in range(3))


class Into(Act):
    """An act that goes over into a gait: from left[k] on the leg k swings on as in the gait."""

    def pose(self, t):
        out, fr, info = super().pose(t)
        if t > min(self.left.values()):
            can, cfr, ci = self.g.pose(self.phase(t) % 1.0, self.body(t))
            for k, on in self.left.items():
                if t > on:
                    leg, w = self.rig.legs[k], smooth(t, on, min(on + .13, self.seconds))
                    a, b = fr[leg.carries], cfr[leg.carries]
                    m = a
                    for part in ([(leg.shoulder,)] if leg.shoulder else []) + leg.parts:           # joint by joint, from the trunk down
                        a2, b2 = out[part[0]], can[part[0]]
                        m = m @ mix(np.linalg.inv(a) @ a2, np.linalg.inv(b) @ b2, w, self.rig.p[part[0]])
                        a, b = a2, b2
                        for q in part:
                            out[q] = m
                    under = -min(0.0, at(m, leg.T)[1], at(m, leg.H)[1])                         # between two ways to stand a paw dips a few millimetres into the ground: the leg gives way a little, joint by joint
                    for i, part in enumerate(leg.parts):
                        for q in part:
                            out[q] = about((0, 0, 0), np.eye(3), (0, under * (i + 1) / len(leg.parts), 0)) @ out[q]
                    info[k] = dict(ci[k], down=False)
        return out, fr, info


def whirl_off(rig, name, share, T=WHIRLS):
    """Got it! A flinch on all fours, the forehand flies round over the hind paws, head first, the spine bent like a bow after it, two quick steps behind, and away: from .5 s on its paws land and leave as in the last three quarters of a stride of `canter_slow`, so that the canter follows without a seam."""
    g, last = gaits.speeds(rig, "canter")["canter_slow"], gaits.starts(rig, "canter")                # the canter's clip begins at `last` of its stride
    way, home, end, s = whirls(share), rig.animal["stand"]["feet"], L.stood(rig), share
    phase = lambda t: last - (T - t) / g.T  # noqa: E731
    on = {k: T - (last - f.on) % 1.0 * g.T for k, f in g.feet.items()}
    off = {k: on[k] + g.T * f.duty for k, f in g.feet.items()}
    quick = dict(rf=(.05, .35, .54), lf=(.08, .39, .60), rh=(.13, .26, .40), lh=(.19, .33, .46))     # each paw: up, down for a short brace once it is round, up again
    if s < 0:                                                                                    # the paw on the side it goes to leaves first
        quick = dict(lf=(.05, .36, .60), rf=(.08, .37, .54), rh=(.13, .26, .40), lh=(.19, .33, .46))
    feet = {}
    for k, (up, down, again) in quick.items():
        leg = rig.legs[k]
        mid, till = (down + again) / 2, min(off[k], T)
        x, _, z = g.ground(k, (till - on[k]) / (off[k] - on[k]))
        spans = [(0, up, world(way, 0, leg.T[0], leg.T[2] + home[k])), (down, again, world(way, mid, leg.T[0], leg.T[2] + home[k] + .06)), (on[k], T, world(way, till, x, z))]
        feet[k] = {}
        holds(rig, feet, k, way, spans, T, .15 if k in FORE else .10)
        load = [(0, 0), (up - .03, 1.0), (up + .01, 0), (down, 0), (down + .05, 1.1), (again, 0), (on[k], 0), (min(on[k] + .05, T), 1.2)]
        feet[k]["load"] = [q for i, q in enumerate(load) if not i or q[0] > load[i - 1][0] + 1e-6]
    for k in FORE:
        up, down, _ = quick[k]
        feet[k]["free"] = [(0, 0), (up, 0), (up + .05, 1), (down - .06, 1), (down, 0), (T, 0)]
        L.flown([rig.legs[k]], feet, [(0, dict(angle=8, long=.92, curl=10)), (up + .06, dict(angle=14, long=.78, curl=50)), (.22, dict(angle=30, long=.62, curl=74)), (down - .06, dict(angle=26, long=.80, curl=24)), (down, dict(angle=16, long=.90, curl=0))])
    h, sh, k = end["hip"], end["shoulder"], end["head"]
    rows = [(0, end), (.06, dict(hip=h - .13, shoulder=sh - .17, loin=12, chest=2, head=k - .14, look=6, z=-.05)), (.20, dict(hip=h - .26, shoulder=sh + .16, loin=24, chest=-6, head=k - .02, look=-4, z=-.12)), (.30, dict(hip=h - .20, shoulder=sh + .08, loin=18, chest=-6, head=k - .06, look=-6, z=-.10)),
            (.43, dict(hip=h - .08, shoulder=sh - .20, loin=8, chest=2, head=k - .22, look=-8, z=-.02)), (.54, dict(hip=h - .20, shoulder=sh - .04, loin=24, chest=-4, head=k - .12, look=-8, z=0)), (T, dict(hip=h, shoulder=sh, loin=0, chest=0, head=k - .10, look=-6, z=0))]

    def runs(t, b):
        w = smooth(t, .50, .76)
        if w > 0:                                                                                # from here on the trunk goes over into the canter's
            c = g.trunk(phase(t) % 1.0)
            c.ear_l = c.ear_r = 14.0
            for f in b.FIELDS:
                setattr(b, f, getattr(b, f) * (1 - w) + getattr(c, f) * w)
    c = lambda *q: [(0, 0), *((t, x * s) for t, x in q), (T, 0)]  # noqa: E731
    table = trunk(rig, rows, {"chest_yaw": c((.05, -3), (.20, 26), (.36, 16), (.54, 0)), "loin_yaw": c((.05, 2), (.20, 20), (.38, 4), (.52, -8), (.68, 0)), "roll": c((.08, 0), (.26, -13), (.44, -9), (.64, 0)), "loin_roll": c((.10, 0), (.30, 8), (.50, 0)), "tail": [(0, 0), (.06, -12), (.24, 22), (.50, 10), (T, 6)],
                              "tail_yaw": c((.10, 0), (.24, -30), (.44, 14), (.64, 0)), "ear_l": [(0, 0), (.05, 38), (.5, 32), (T, 14)], "ear_r": [(0, 0), (.05, 38), (.5, 32), (T, 14)]})
    a = Into(rig, T, table, feet, runs, soft=.01, clear=True)
    a.g, a.phase, a.left = g, phase, {k: q - .02 for k, q in off.items() if q < T}
    head = Curve([(0, 0), (.04, 0), (.17, 46), (.30, 34), (.52, 0), (T, 0)])

    def loose(rig, frames, loop, style, fps, wind):
        turned(rig, frames, lambda t, _: s * head(t))
        ways = [about((0, 0, 0), Ry(way(i / fps)[2]), (way(i / fps)[0], 0, way(i / fps)[1])) for i in range(len(frames))]
        there = [{j: m @ M for j, M in f.items()} for m, f in zip(ways, frames)]                       # hair and tail are thrown about by the way the whole fox goes
        follow.run(rig, there, False, style, fps, 0.0)
        for m, f, q in zip(ways, frames, there):
            m = np.linalg.inv(m)
            f.update({j: m @ M for j, M in q.items()})
    return act_clip(rig, name, a, False, Style(), steps=[(k_, q[1], .4) for k_, q in quick.items()] + [(k_, on[k_], .7) for k_ in on], moments=[dict(kind="chuckle", at=.20, strength=.6)], loose=loose)


# ------------------------------------------------------------------------------------------------------------------- it sits and watches you
SITS = dict(hip=.54, shoulder=1.45, loin=19, chest=-9, head=2.04, look=5, z=0.0)
SITS_FEET = dict(lf=(-.015, -.10), rf=(.015, -.13), lh=(.10, .88), rh=(-.10, .85))                # metres to its left and ahead of where each paw is at rest
ROUND_IT = np.array([(.10, .30, -.92), (.36, .23, -.90), (.55, .20, -.62), (.58, .19, -.22), (.54, .19, .20), (.41, .19, .55), (.16, .20, .82), (-.20, .21, .90)])        # where the tail lies: behind it, round its left side, before its fore paws


class Sits(Act):
    """The hind legs folded as they are when it sits: the whole foot on the ground up to its heel, the knee up beside the belly."""

    def pose(self, t):
        out, fr, info = super().pose(t)
        for k in HIND:
            leg = self.rig.legs[k]
            toe = out[leg.parts[-1][0]]
            S, F, (a, b, c) = at(fr[leg.carries], leg.S), at(toe, leg.F), np.linalg.norm(leg.v, axis=1)
            H = F + [0, .03, -math.sqrt(c * c - .03 ** 2)]
            d, far = unit(H - S), min(np.linalg.norm(H - S), (a + b) * .999)
            e = (a * a + far * far - b * b) / (2 * far)
            out_ = np.array([leg.side * .30, .45, 1.0])
            K = S + d * e + unit(out_ - d * (d @ out_)) * math.sqrt(max(a * a - e * e, 0))
            pts, R = [S, K, H, F], []
            for i, part in enumerate(leg.parts[:-1]):
                M = out[part[0]][:3, :3]
                R.append(arc(unit(M @ leg.v[i]), unit(pts[i + 1] - pts[i])) @ M)
            leg.place(out, pts, R, F, toe[:3, :3])
        return out, fr, info


def sit_watch(rig, T=6.0, sits=None):
    """It sits as foxes do, quite upright, the brush laid round its paws, and watches what you do with the thing: the head aside, first to the left, then to the right. Now and then the tail's tip pats the ground."""
    feet = {k: {"x": [(0, x)], "z": [(0, z)]} for k, (x, z) in SITS_FEET.items()}
    ways = {f: drift(T, 60 + i, x, (1, 2, 3)) for i, (f, x) in enumerate((("neck_yaw", 5), ("chest_yaw", 2), ("chest_roll", 1.2), ("ear_l_yaw", 7), ("ear_r_yaw", 7)))}

    def lively(t, b):
        one, two = bump(t, .70, .98, 2.35, 2.62), bump(t, 3.45, 3.72, 5.10, 5.40)
        for f, w in ways.items():
            setattr(b, f, getattr(b, f) + w(t))
        b.head_roll += 16 * one - 17 * two
        b.neck_roll += 12 * one - 14 * two
        b.neck += 3 * one - 4 * two
        b.head += 5 * two
        b.chest_roll += 2 * one - 2 * two
        b.ear_l += 4 - 10 * one + 5 * two - 14 * flick(t, 2.95, .22)
        b.ear_r += 4 + 5 * one - 10 * two - 14 * flick(t, 5.60, .22)
        b.breath += 1.0 * math.sin(TAU * t / 3.0)                                                 # out at 1.5 and 4.5
        b.y += .004 * math.sin(TAU * t / 3.0)
    curve = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(ROUND_IT, axis=0), axis=1))])

    def lies(t, n, p, long):
        j = int(np.argmin(np.linalg.norm(ROUND_IT - p, axis=1)))
        a, b = ROUND_IT[max(j - 1, 0)], ROUND_IT[min(j + 1, len(ROUND_IT) - 1)]
        s = curve[j] + float((p - ROUND_IT[j]) @ unit(b - a)) + long * 1.6                        # a little further along the way than the bone reaches
        q = np.array([np.interp(s, curve, ROUND_IT[:, i]) for i in range(3)]) + max(0.0, s - curve[-1]) * unit(ROUND_IT[-1] - ROUND_IT[-2])
        u = max(0.0, (n - 6) / 5)
        q[1] += long * 1.3 * u * (flick(t, 2.70, .36) + .8 * flick(t, 3.02, .30) + flick(t, 5.45, .36)) + .008 * math.sin(TAU * t / 3.0)
        return unit(q - p)
    return act_clip(rig, "sit_watch", Sits(rig, T, trunk(rig, [(0, SITS | (sits or {}))]), feet, lively), True, Style(), moments=[dict(kind="exhale", at=1.5, strength=.3), dict(kind="exhale", at=4.5, strength=.3)], loose=after((lies,)))


SHARES = {"whirl_off": 0.0, "whirl_off_left": 1.0, "whirl_off_right": -1.0}
WAYS = {"found": leaves} | {n: whirls(x) for n, x in SHARES.items()}


def clips(rig):
    return {"snatch": lambda: snatch(rig), "hush": lambda: hush(rig), "found": lambda: found(rig), "look_back": lambda: look_back(rig), "hide": lambda: hide(rig), "hide_deep": lambda: hide(rig, "hide_deep", DEEP), "hush_deep": lambda: hush(rig, "hush_deep", DEEP), "dive_in": lambda: dive_in(rig), "lay_down": lambda: lay_down(rig), "sit_watch": lambda: sit_watch(rig)} | {n: lambda n=n, x=x: whirl_off(rig, n, x) for n, x in SHARES.items()}


def main():
    from kit import make, writer
    rig, to = make.rig_of("fox"), make.ROOT / "models/mounts/fox"
    built = {}
    for n, f in clips(rig).items():
        built[n] = f()
        built[n].name = n
        for m in built[n].moments:                                                              # what is heard of it comes from its mouth, the shake from its back; the boot lies on the ground
            if m["kind"] not in rig.animal["moments"]:
                f = built[n].frames[min(round(m["at"] * FPS), len(built[n].frames) - 1)]
                q = at(f["spine_004"], rig.p["spine_004"]) if m["kind"] == "shake" else at(f["head"], MOUTH)
                m["pos"] = q * [1, 0, 1] if m["kind"] in ("drop", "scrape") else q
    model = str(make.ROOT / rig.animal["model"]["file"])
    writer.write(model, str(to / "fox-wild-clips.glb"), built, rig, made_by="art/fox/tame.py")
    writer.check(str(to / "fox-wild-clips.glb"), built, rig)
    (to / "fox-wild.footfalls.json").write_text(json.dumps(writer.footfalls(built, rig, make.SAYS.replace("art/kit/make.py", "art/fox/tame.py")), indent=1) + "\n", encoding="utf-8")
    ways = {n: [[round(x, 4) for x in w(i / 30)] for i in range(round((len(built[n].frames) - 1) / 2) + 1)] for n, w in WAYS.items()}
    made = {"comment": "Made by art/fox/tame.py. ways: where the clip's place is, 30 rows a second: metres to its left, metres ahead, degrees round to its left, from where it stood and faced. The paws stand still only when the body goes just so. "
                       "into: the clip that follows without a seam, from its first picture, and how fast it goes then, metres a second. hard: goes over into it from one picture to the next, without any blending.",
            "seconds": {n: round((len(c.frames) - 1) / FPS, 4) for n, c in built.items()}, "loops": [n for n, c in built.items() if c.loop], "hard": {"hide": "hush", "hide_deep": "hush_deep", "hush": "found"}, "deep": {"hide": BED, "hush": BED, "hide_deep": DEEP, "hush_deep": DEEP}, "bed": dict(comes_from="leap_fly", ends_in="hide"),
            "into": {n: ["canter_slow", PUSH * (WHIRLS - OFF)] for n in SHARES}, "whirl": dict(turns=TURNS, pivot=PIVOT, turns_from=ROUND[0], turns_until=ROUND[1], goes_from=OFF, push=PUSH, seconds=WHIRLS), "twitches": [w[0] for w in TWITCH], "ways": ways}
    (to / "fox-wild.made.json").write_text(make.written(made), encoding="utf-8")
    print("WRITTEN", len(built), "clips,", round((to / "fox-wild-clips.glb").stat().st_size / 1e6, 1), "MB", {n: round((len(c.frames) - 1) / FPS, 2) for n, c in built.items()})


if __name__ == "__main__":
    main()
