# SPDX-License-Identifier: MIT
"""The wild one throws her rider in the run: `throw_left`, `throw_right`, and both on the round to her left (`..._round`).

A throw is one stride of the gallop, .2 s longer than the others: the moment in which she is gathered and nothing stands is drawn out from .10 to .30 s. There, all four paws under her, the barrel slides out from under
the rider to one side, head and rump come round to the other, and the back tips after them. As with the horse, "left" is where the rider is thrown to: the top of the back tips to her left.

It begins and ends on the first picture of the gallop, for every state of the graph begins with its first picture. On the ground each paw goes back exactly as fast as the ground, so nothing slips; what the throw is
longer lies in the time a paw is in the air, for each paw its own."""
import copy

import numpy as np

from kit import body as B, clips as K, follow, gait as gaits, turning
from kit.act import Curve
from kit.clip import Clip, gait_clip
from kit.follow import Style, arc, blend_moves
from kit.gait import FPS
from kit.space import at, mat, quat, slerp, smooth, unit

GAIT = "gallop"
FRAMES = 48                                                                              # .8 s
ROUND = 49.1                                                                             # degrees a second to her left: 12 m/s on a circle of 14 m
# What the throw adds to the gallop: (second, how much); sideways as for a throw to the left. First a little the other way, so that one sees it coming; then the whip; then it swings back over the middle once.
ADDS = dict(ear_l=[(0, 0), (.10, 48), (.52, 48), (.74, 0), (.8, 0)], ear_r=[(0, 0), (.10, 48), (.52, 48), (.74, 0), (.8, 0)], jaw=[(0, 0), (.10, 2), (.26, 24), (.42, 18), (.62, 0), (.8, 0)])
WHIPS = dict(x=[(0, 0), (.08, .02), (.30, -.12), (.46, -.03), (.58, .03), (.74, 0), (.8, 0)], roll=[(0, 0), (.09, 5), (.31, -25), (.46, -8), (.58, 5), (.74, 0), (.8, 0)],
             loin_yaw=[(0, 0), (.09, 6), (.31, -24), (.47, -7), (.60, 6), (.74, 0), (.8, 0)], chest_yaw=[(0, 0), (.09, -4), (.30, 17), (.46, 5), (.60, -4), (.74, 0), (.8, 0)],
             loin_roll=[(0, 0), (.31, -9), (.50, 0), (.8, 0)], chest_roll=[(0, 0), (.31, 7), (.50, 0), (.8, 0)],
             neck_yaw=[(0, 0), (.10, -4), (.31, 12), (.48, 2), (.62, -3), (.74, 0), (.8, 0)], head_yaw=[(0, 0), (.33, 9), (.52, 0), (.8, 0)], neck_roll=[(0, 0), (.31, 8), (.50, 0), (.8, 0)],
             head_roll=[(0, 0), (.31, 9), (.50, 0), (.8, 0)], tail_yaw=[(0, 0), (.12, 14), (.34, -46), (.56, 18), (.72, 0), (.8, 0)])

# How high the middle of her trunk is, against how the clip begins: (second, metres, metres a second). While nothing stands, from .133 to .433 and from .617 to .752, it is thrown up and falls as a stone does; in between
# the forelegs throw it up, and the hind legs, which take the fall, give way and push it off again. None: as the gallop has it.
HIGH = ((0, 0, None), (.1333, .045, 1.15), (.4333, -.051, -1.79), (.6167, -.110, 1.45), (.7517, -.004, .12), (.8, 0, None))
TRUNK = ("pelvis", "spine_001", "spine_003", "spine_005", "spine_006")
UNDER = .35                                                                              # so much of the body's tipping the paws in the air go along with: a cat that twists keeps them under it


def on_the_round(rig):
    """The gallop on her round, which is not the sharpest turn she can run: every number of the turn by the same share, as the graph blends the two."""
    r = copy.copy(rig)
    r.animal = copy.deepcopy(rig.animal)
    t, q = r.animal["turns"], r.animal["gaits"][GAIT]["bend"]
    k = ROUND / turning.at(t["rate"], r.animal["gaits"][GAIT]["speed"])
    for f in ("rate", "lean", "sink"):
        t[f] = [[v, x * k] for v, x in t[f]]
    q["ahead"] = q.get("ahead", .025)
    for f, x in q.items():
        q[f] = {a: y * k for a, y in x.items()} if isinstance(x, dict) else x * k
    return turning.round_a_turn(gaits.speeds(r, GAIT)[GAIT], GAIT, 1)


class Throw:
    """side: 1 to her left, -1 to her right. g: the gallop it is made of."""

    def __init__(self, rig, g, side):
        self.rig, self.g, self.side, self.start = rig, g, side, gaits.starts(rig, GAIT)
        self.more = FRAMES - round(g.T * FPS)                                            # pictures more than a stride has
        n, first = g.T * FPS, self.start * g.T * FPS
        self.adds = {f: Curve(q, .02) for f, q in ADDS.items()} | {f: Curve([(t, side * x) for t, x in q], .02) for f, q in WHIPS.items()}
        # when each paw leaves and lands again, in pictures; a paw that is in the air as the clip begins has left by then
        self.air = {}
        for k, f in g.feet.items():
            left = (f.on + f.duty) * n - first
            left -= n * np.ceil((left - n * (1 - f.duty)) / n - 1e-9) if left > n * (1 - f.duty) else 0
            lands = left + n * (1 - f.duty)
            if lands < 1e-6:
                left, lands = left + n, lands + n
            self.air[k] = (max(left, 0.0), min(lands + self.more, FRAMES))
        ph0, e = self.start, .5 / FPS / g.T
        self.h0, was, comes = (self.middle(B.pose_trunk(rig, g.trunk((ph0 + x) % 1.0))[0]) for x in (0, -e, e))
        self.up = (comes - was) * FPS                                                    # how fast the gallop lifts it there
        self.last = max(b for k, (a, b) in self.air.items() if not rig.legs[k].fore)      # as the second hind paw lands

    def phase(self, i, a, b):
        """The phase of the stride at the picture i, for what has its longer time from a to b."""
        return self.start + (i - self.more * smooth(i, a, b)) / (self.g.T * FPS)

    def middle(self, out):
        return float(np.mean([at(out[j], self.rig.p[j])[1] for j in TRUNK]))

    def high(self, t):
        """How high the middle of the trunk has to be."""
        k = min(max(sum(t >= q[0] for q in HIGH) - 1, 0), len(HIGH) - 2)
        (t0, y0, v0), (t1, y1, v1) = HIGH[k], HIGH[k + 1]
        (v0, v1), h = (self.up if v is None else v for v in (v0, v1)), t1 - t0
        s = (t - t0) / h
        return self.h0 + (2 * s ** 3 - 3 * s ** 2 + 1) * y0 + (s ** 3 - 2 * s ** 2 + s) * h * v0 + (3 * s ** 2 - 2 * s ** 3) * y1 + (s ** 3 - s ** 2) * h * v1

    def pose(self, i, wanders):
        rig, g, t = self.rig, self.g, i / FPS
        ph = self.phase(i, 0, self.last)
        b0, b = g.trunk(ph % 1.0), g.trunk(ph % 1.0)
        for q in (b0, b):
            wanders(q)
        for f, c in self.adds.items():
            setattr(b, f, getattr(b, f) + c(t))
        _, was = B.pose_trunk(rig, b0)
        b.y += self.high(t) - self.middle(B.pose_trunk(rig, b)[0])
        out, fr = B.pose_trunk(rig, b)
        lift = np.array([0, b.y - b0.y, 0])
        info = {}
        for k, leg in rig.legs.items():
            s, p, (a, e) = g.steps[k], self.phase(i, *self.air[k]) % 1.0, self.air[k]
            S, n = B.swing_blade(rig, out, fr, leg, s.blade(p), s.hike(p))
            w = smooth(i, a, a + 9) * (1 - smooth(i, e - 11, e))                          # in the air a paw goes where the body throws it
            E = fr[leg.carries] @ np.linalg.inv(was[leg.carries])
            if w > 0:
                s.within = lambda F, S, u, s=s, E=E, w=w: type(s).within(s, F + ((at(E, F) - F) * UNDER + lift * (1 - UNDER)) * w, S, u)
            pts, R, C, foot, inf = s.at(p, S, n)
            s.__dict__.pop("within", None)
            if w > 0:
                foot = mat(slerp(np.array([0, 0, 0, 1.0]), quat(E[:3, :3]), w * UNDER)) @ foot
            leg.place(out, pts, R, C, foot)
            if "load" in inf:
                leg.spread(out, inf["load"])
            info[k] = dict(inf, **leg.names(inf["ang"]))
        B.settle(rig, out, b.breath)
        return out, fr, info


def swings_as(rig, frames, like, much):
    """What swings after the body goes over into how it is in `like`, picture for picture: much(i) from 0 to 1."""
    loose = rig.animal["loose"]
    tail = [q[0] for c in rig.chains if c.name == "tail" for q in c.bends]
    rest = np.array([rig.p[j] for j in tail] + [np.array(loose["tail"]["tip"], float) * [-1, 1, 1]])
    way = np.diff(rest, axis=0)
    for i, (f, g) in enumerate(zip(frames, like)):
        w = much(i)
        if w <= 0:
            continue
        for j, q in loose.items():
            if q["kind"] != "tail":
                f[j] = blend_moves(f[j], g[j], w)
        p = at(f[tail[0]], rest[0]) * (1 - w) + at(g[tail[0]], rest[0]) * w
        for n, j in enumerate(tail):
            a, b = f[j][:3, :3], g[j][:3, :3]
            M = np.eye(4)
            M[:3, :3] = mat(slerp(quat(a), quat(b) * (1 if quat(a) @ quat(b) >= 0 else -1), w))
            M[:3, 3] = p - M[:3, :3] @ rest[n]
            p = p + M[:3, :3] @ way[n]
            f[j] = M
    return frames


def throws(rig, name, side, round_=False):
    g = on_the_round(rig) if round_ else gaits.speeds(rig, GAIT)[GAIT]
    seed = 100 * (list(rig.animal["gaits"]).index(GAIT) + 1)                             # as kit/clips.py has it
    alive, start = K.alive(rig, seed), gaits.starts(rig, GAIT)
    runs = gait_clip(rig, GAIT, g, K.STRIDES, Style(), alive, start=start).frames         # the gallop as it is in the game
    whole = len(runs) - 1
    wanders = lambda b: alive(0.0, start, b, whole / FPS)
    q = Throw(rig, g, side)
    made = [q.pose(i, wanders) for i in range(FRAMES + 1)]
    n = round(g.T * FPS)
    before = [dict(f) for f in runs[whole - 2 * n:whole]]
    frames = before + [f[0] for f in made] + [dict(f) for f in runs[1:n + 1]]
    follow.run(rig, frames, False, Style(), FPS, g.wind)
    frames = frames[2 * n:2 * n + FRAMES + 1]
    like = [runs[i] if i < FRAMES / 2 else runs[whole - (FRAMES - i)] for i in range(FRAMES + 1)]
    swings_as(rig, frames, like, lambda i: 1 - smooth(i, 0, 7) if i < FRAMES / 2 else smooth(i, FRAMES - 15, FRAMES))
    steps = []
    for k, f in g.feet.items():
        lands = q.air[k][1] if q.air[k][1] < FRAMES else (f.on - start) % 1.0 * n         # one lands just after the clip begins, and again just after its end
        steps.append(dict(foot=k, at=round(lands / FPS, 4), strength=1.0 if not rig.legs[k].fore else .8, pos=g.ground(k, 0.0)))
    return Clip(name, frames, False, [f[2] for f in made], (0, g.v, g.turn), None, sorted(steps, key=lambda s: s["at"]),
                [dict(kind="growl", at=.12, strength=.9), dict(kind="swing", at=.27, strength=1.0), dict(kind="landing", at=round(q.last / FPS - .067, 4), strength=.7), dict(kind="exhale", at=.46, strength=.7)])


def clips(rig):
    return {f"throw_{way}{'_round' if r else ''}": lambda way=way, s=s, r=r: throws(rig, f"throw_{way}{'_round' if r else ''}", s, r) for r in (False, True) for way, s in (("left", 1), ("right", -1))}
