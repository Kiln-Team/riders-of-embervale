# SPDX-License-Identifier: MIT
"""The salamander at home: it lets itself down leg by leg and curls to its left; awake it has its head up and both hands ahead, asleep its chin lies on the straw, one hand slack behind it and the tail round its side.
At the trough it comes two short steps closer, props its chest up and lays its throat over the rim. It has no lips to suck with: it dips its snout in, lifts it and lets the water run down, and with every gulp its eyes
sink into its head, as an amphibian swallows. It takes its food in quick snaps.

  nice -n 19 python3 art/salamander/at_home.py [BARE.glb] [--only a,b] [--out DIR]     writes salamander-care-clips.glb and salamander-care.footfalls.json

It lies as at its den (clips.py, on_stone); trough and water with the kit's own heights (kit/home.py)."""
import argparse
import functools
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from croc.tame import joined  # noqa: E402
from kit import home, make, standing  # noqa: E402
from kit.act import Act  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.follow import Style, blend_moves  # noqa: E402
from kit.gait import FPS, TAU  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from salamander import clips as own  # noqa: E402

ROOT, KEY = HERE.parents[1], "salamander"
MOUTH = (0.0, .77, 2.442)                                      # where the lips meet in front
AHEAD, PAST = .95, .10                                         # metres: how far it comes closer to the trough; how far its lips reach over the trough's middle

# where hands and feet lie: {leg: (ahead, outward, degrees turned out)} from their places in the stand (clips.py), and how far elbows and knees sink outward
HANDS = {"lf": (.16, .02, 4), "rf": (.02, .08, 14), "lh": (.16, .06, 0), "rh": (-.30, .10, 20)}
SLACK = {"lf": (.16, .02, 4), "rf": (-.50, .24, 95), "lh": (.16, .06, 0), "rh": (-.42, .12, 30)}
BENT = {"lf": -40, "rf": -34, "lh": -52, "rh": -46}
SUNK = {"lf": -58, "rf": -14, "lh": -52, "rh": -50}
AWAKE = dict(y=-.312, chest=4.0, loin=-1.0, neck=4.0, head=1.0, tail=4.0, tail_yaw=-78.0, loin_yaw=-13.0, chest_yaw=9.0, neck_yaw=6.0, head_yaw=3.0)
ASLEEP = dict(y=-.322, chest=-3.0, neck=-13.5, head=11.0, tail=4.0, tail_yaw=-138.0, loin_yaw=-22.0, chest_yaw=8.0, neck_yaw=28.0, head_yaw=12.0, head_roll=3.0)


def mixed(a, b, w, **more):
    return {k: a.get(k, 0.0) + (b.get(k, 0.0) - a.get(k, 0.0)) * w for k in {*a, *b}} | more


def meets(rig, clip, first=None, last=None, over=.35):
    """Its first and last pictures are those of the clips before and after it; what lies between fades. What differs is a breath."""
    n = len(clip.frames)
    for i, f in enumerate(clip.frames):
        for to, t in ((first, i / FPS), (last, (n - 1 - i) / FPS)):
            w = 1 - smooth(t, 0, over)
            if to is not None and w:
                on = {j: (np.linalg.inv(f["head"]) @ f[j], np.linalg.inv(to["head"]) @ to[j]) for j in f if j.startswith(("lid_", "eye_"))}
                for j in f:
                    f[j] = blend_moves(f[j], to[j], w)
                for j, (a, b) in on.items():                              # lids turn in the head, about their own hinge, or they come off it in the middle of a blink
                    c, p = blend_moves(a, b, w), rig.p[j]
                    c[:3, 3] = (a[:3, :3] @ p + a[:3, 3]) * (1 - w) + (b[:3, :3] @ p + b[:3, 3]) * w - c[:3, :3] @ p
                    f[j] = f["head"] @ c
    return clip


def gape(b, much):
    """Its lower jaw lies on the rim: the head goes up instead."""
    b.jaw += much
    b.head += 1.05 * much


def gulp(t, at):
    """A swallow, one after the other: 0 to 1."""
    return max((bump(t, a, a + .10, a + .17, a + .42) for a in at), default=0.0)


class House:
    def __init__(self, rig, was):
        self.rig, self.was = rig, was
        b = rig.Trunk()
        standing.alive(rig, 8.0)(0.0, b)
        self.stand = {f: getattr(b, f) for f in b.FIELDS if abs(getattr(b, f)) > 1e-6 and f != "breath"}
        self.stands = rig.animal["stand"]["body"]
        self.feet = rig.animal["stand"]["feet"]
        up = dict(hip=.80, shoulder=1.03, loin=3, chest=10)
        self.drinks, self.ahead = {}, {}
        for n, row, y in (("drink", up | {"look": -36}, .785), ("eat_trough", up | {"look": -32}, .855), ("drink_low", dict(hip=.76, shoulder=.60, loin=0, look=-9), .035)):
            self.drinks[n], self.ahead[n] = home.lips(rig, row, MOUTH, y)
        self.ahead = {n: v + (AHEAD - PAST) * (n != "drink_low") for n, v in self.ahead.items()}
        self.drinks["over"] = home.lips(rig, up | {"look": -4}, MOUTH, 1.20)[0]

    # -- lying
    def lies(self, name, T, poses, feet, folds, loop=False, first=None, last=None, lids=None, extra=None, **more):
        rig = self.rig

        def live(t, b):
            if extra:
                extra(t, b)
            if lids:
                q = lids(t)
                own.LIDS.shut(b, *(q if isinstance(q, tuple) else (q, q)))
        c = own.over_all(rig, name, lambda: own.on_stone(rig, name, T, poses, feet, folds, loop, extra=live, **more))
        if first is self.was or last is self.was:
            joined(rig, c, first if first is self.was else None, last if last is self.was else None, .8)
        return meets(rig, c, first, last) if first or last else c

    @functools.cache
    def rest(self, T=10.0):
        """It looks to its left, then a long while up to its right with its head tilted."""
        look = [(0, 0), (1.3, 0), (1.9, 1), (3.3, 1), (4.3, -.9), (6.9, -1), (8.0, 0), (T, 0)]
        side = own.Curve(look, .12)

        def live(t, b):
            w = side(t)
            b.neck_yaw += 10 * w
            b.head_yaw += 9 * w
            b.head_roll += 9 * bump(t, 4.7, 5.0, 6.3, 6.7)
            b.neck += 4 * bump(t, 4.0, 4.6, 6.6, 7.6)
            b.breath += .8 * math.sin(TAU * 2 * t / T)
            b.y += .005 * math.sin(TAU * 2 * t / T)
            tip = 5.5 * math.exp(-.5 * ((t - 3.0) / .28) ** 2) - 3.5 * math.exp(-.5 * ((t - 3.8) / .33) ** 2) + 3.0 * math.exp(-.5 * ((t - 7.6) / .4) ** 2)
            b.turns = {f"tail_{i:03d}": tip for i in range(9, 17)}
        return self.lies("bed_rest", T, [(0, AWAKE), (T, AWAKE)], own.lies(HANDS), {k: [(0, v)] for k, v in BENT.items()}, True, extra=live, lids=lambda t: gulp(t, (1.25, 4.25, 8.4)),
                         moments=[dict(kind="exhale", at=3.6, strength=.25), dict(kind="exhale", at=8.6, strength=.25)])

    @functools.cache
    def sleep(self, T=12.0):
        def live(t, b):
            b.breath += 1.3 * math.sin(TAU * t / 6.0)
            b.y += .006 * math.sin(TAU * t / 6.0)
            twitch = bump(t, 7.7, 7.8, 8.4, 8.8) * math.sin(TAU * 4 * t)
            b.head_roll += .7 * twitch
            b.jaw += .8 * abs(twitch)
            tip = 4.5 * math.exp(-.5 * ((t - 8.2) / .26) ** 2) - 3.0 * math.exp(-.5 * ((t - 8.9) / .3) ** 2)
            b.turns = {f"tail_{i:03d}": tip for i in range(10, 17)}
        return self.lies("bed_sleep", T, [(0, ASLEEP), (T, ASLEEP)], own.lies(SLACK), {k: [(0, v)] for k, v in SUNK.items()}, True, extra=live, lids=lambda t: 1.0,
                         moments=[dict(kind="exhale", at=3.2, strength=.35), dict(kind="exhale", at=9.2, strength=.35)])

    def down(self, T=3.0):
        st = {k: v for k, v in self.stands.items()}
        poses = [(0, st), (.30, {**st, "pitch": .8}), (1.0, mixed(st, AWAKE, .42, y=-.14, neck=-4.0, head=3.0)), (1.75, mixed(st, AWAKE, .85, y=-.325, neck=-3.0, head=3.0)), (2.35, AWAKE), (T, AWAKE)]
        when = {"lf": (.28, .60), "rh": (.62, 1.00), "rf": (1.05, 1.36), "lh": (1.42, 1.76)}
        return self.lies("bed_down", T, poses, own.goes({k: (0, 0, 0) for k in HANDS}, HANDS, when), {k: [(0, 0), (.5, 0), (1.75, v), (T, v)] for k, v in BENT.items()}, first=self.was, last=self.rest().frames[0],
                         lids=lambda t: .9 * bump(t, 1.72, 1.84, 2.0, 2.4), table=dict(roll=[(0, 0), (.5, 2.6), (1.2, -2.4), (1.7, .6), (2.2, 0), (T, 0)], loin_roll=[(0, 0), (.8, -3), (1.55, 3), (2.1, 0), (T, 0)]),
                         moments=[dict(kind="bodyfall", at=1.72, strength=.4), dict(kind="exhale", at=1.95, strength=.6)])

    def drop(self, T=3.0):
        """It lets its head sink, starts, lets it sink again; the one hand slides back along its side, the tail comes round."""
        poses = [(0, AWAKE), (.35, AWAKE), (1.0, mixed(AWAKE, ASLEEP, .30, neck=-6.0, head=6.0)), (1.30, mixed(AWAKE, ASLEEP, .42, neck=-1.0, head=3.0)), (2.2, mixed(AWAKE, ASLEEP, .92)), (T - .2, ASLEEP), (T, ASLEEP)]
        return self.lies("bed_drop", T, poses, own.goes(HANDS, SLACK, {"rf": (1.45, 2.10), "rh": (.75, 1.20)}), {k: [(0, BENT[k]), (.8, BENT[k]), (2.3, v), (T, v)] for k, v in SUNK.items()}, first=self.rest().frames[0], last=self.sleep().frames[0],
                         lids=lambda t: max(.8 * bump(t, .5, .95, 1.05, 1.25), smooth(t, 1.5, 2.3)), table=dict(breath=[(0, 0), (1.2, .9), (2.2, -.7), (T, 0)]), moments=[dict(kind="exhale", at=1.6, strength=.6)])

    def wake(self, T=2.0):
        """First the eye that looks up, then the other; the head comes up, the hand comes back ahead."""
        poses = [(0, ASLEEP), (.25, ASLEEP), (.95, mixed(ASLEEP, AWAKE, .55, neck=5.0, head=2.0)), (1.6, AWAKE), (T, AWAKE)]
        return self.lies("bed_wake", T, poses, own.goes(SLACK, HANDS, {"rf": (.62, 1.12), "rh": (1.10, 1.45)}), {k: [(0, v), (.4, v), (1.5, BENT[k]), (T, BENT[k])] for k, v in SUNK.items()}, first=self.sleep().frames[0], last=self.rest().frames[0],
                         lids=lambda t: (max(1 - smooth(t, .30, .55), gulp(t, (1.3,))), max(1 - smooth(t, .08, .30), gulp(t, (1.3,)))), table=dict(jaw=[(0, 0), (.55, 0), (.95, 9), (1.35, 0), (T, 0)]), moments=[dict(kind="exhale", at=.5, strength=.4)])

    def up(self, T=2.4, name="bed_up"):
        q = T / 2.4
        st = self.stands
        poses = [(0, AWAKE), (.18 * q, {**AWAKE, "chest": 6.0, "neck": 8.0}), (.85 * q, mixed(AWAKE, st, .45, y=-.16, chest=9.0, neck=7.0, head=-2.0)), (1.55 * q, mixed(AWAKE, st, .95, y=.01)), (2.0 * q, st), (T, st)]
        when = {k: (a * q, b * q) for k, (a, b) in {"rf": (.30, .60), "lh": (.72, 1.04), "lf": (1.12, 1.42), "rh": (1.36, 1.72)}.items()}
        return self.lies(name, T, poses, own.goes(HANDS, {k: (0, 0, 0) for k in HANDS}, when), {k: [(0, v), (.15 * q, v), (1.2 * q, 0), (T, 0)] for k, v in BENT.items()}, first=self.rest().frames[0], last=self.was,
                         lids=lambda t: gulp(t, (.10 * q,)), table=dict(roll=[(0, 0), (.45 * q, -2.6), (1.15 * q, 2.4), (1.7 * q, -.6), (T, 0)]), moments=[dict(kind="grunt", at=round(.25 * q, 2), strength=.25)])

    # -- trough and water
    def creeps(self, name, part, T, live, moments):
        """It stands off with its long head clear of the trough, lifts it, comes AHEAD metres closer, two small steps with each foot, and lays its throat over the rim; and back again."""
        there, over = self.drinks[name] | {"z": AHEAD}, self.drinks["over"]
        feet = {k: {"z": [(0, v + AHEAD)]} for k, v in self.feet.items()}
        steps = []
        if not part:
            table = {k: [(0, v)] for k, v in there.items()}
        else:
            lifted = {k: over.get(k, 0) for k in {*there, *self.stand}}
            mid = lambda w: {**lifted, "z": AHEAD * w}
            rows = [(0, self.stand), (.22, self.stand), (.85, mid(.14)), (1.45, mid(.52)), (2.05, mid(.90)), (2.42, {**{k: lifted[k] + (there.get(k, 0) - lifted[k]) * .55 for k in lifted}, "z": AHEAD * .985}), (T - .12, there), (T, there)]
            back = part == "_out"
            if back:
                rows = [(round(T - t, 3), r) for t, r in reversed(rows)]
            table = {k: [(t, r.get(k, 0)) for t, r in rows] for k in {k for _, r in rows for k in r}}
            for k, begin in dict(rh=0, rf=.22, lh=.45, lf=.67).items():
                z, y, pitch = [(0, self.feet[k])], [(0, 0)], [(0, 0)]
                for i in range(2):
                    a = .52 + begin + .88 * i
                    z += [(a, self.feet[k] + AHEAD * i / 2), (a + .27, self.feet[k] + AHEAD * (i + 1) / 2)]
                    y += [(a, 0), (a + .135, .085), (a + .27, 0)]
                    pitch += [(a, 0), (a + .09, 14), (a + .27, 0)]
                    steps.append((k, round(T - a if back else a + .27, 3), .25))
                if back:
                    z, y = ([(round(T - t, 3), v) for t, v in reversed(q + [(T, q[-1][1])])] for q in (z, y))
                    pitch = [(round(T - t, 3), v * .5) for t, v in reversed(pitch + [(T, 0)])]
                feet[k] = dict(z=z, y=y, pitch=pitch)

        def moves(t, b):
            live(t, b)
            if part:                                                                      # its trunk snakes as it comes
                w = bump(t, .4, .9, 1.9, 2.5) if part == "_in" else bump(T - t, .4, .9, 1.9, 2.5)
                b.loin_yaw += 6.0 * w * math.sin(TAU * t / .88)
                b.chest_yaw -= 5.0 * w * math.sin(TAU * t / .88)
        a = Act(self.rig, T, table, feet, moves, soft=.05, clear=True)
        return act_clip(self.rig, name + part, a, not part, Style(), steps=sorted(steps, key=lambda q: q[1]), moments=moments)

    def heads(self, name, part):
        trough, eats = name != "drink_low", name == "eat_trough"
        T = {"": 10.0 if eats else 9.0, "_in": 3.0 if trough else 2.0, "_out": 3.0 if trough else 2.0}[part]
        gulps = (3.75, 4.35, 8.05, 8.45) if eats else (5.75, 6.40, 7.05)
        snaps = (.90, 1.75, 5.60, 6.25, 6.95)

        def live(t, b, much=1.0):
            b.breath += 1.0 * math.sin(TAU * t / (T / 2 if not part else T))
            if part:
                own.LIDS.shut(b, *((gulp(t, (.18 * T,)),) * 2))
                return
            if eats:                                                                       # a look, a snap, a look; then its head up, and it swallows
                for i, a in enumerate(snaps):
                    s = 1 if i % 2 else -1
                    b.neck_yaw += 7 * s * bump(t, a - .42, a - .16, a + .05, a + .5)
                    b.head_roll += 6 * s * bump(t, a - .42, a - .16, a + .05, a + .4)
                    gape(b, 21 * bump(t, a - .19, a - .07, a - .04, a + .02))
                    b.head -= 4 * bump(t, a - .10, a + .01, a + .05, a + .26)
                    b.neck -= 1.2 * bump(t, a - .16, a, a + .04, a + .30)
                    b.head += 3 * bump(t, a - .5, a - .3, a - .22, a - .08)
                up = bump(t, 2.5, 3.2, 4.5, 5.0) + bump(t, 7.3, 7.8, 8.7, 9.4)
                b.neck += 9 * up
                b.head += 9 * up
            else:                                                                          # it dips its snout in and lets it run, then lifts its head and lets it down its throat
                dips = bump(t, .5, 1.0, 4.0, 4.6)
                gape(b, 5.0 * dips * (1 + .25 * math.sin(TAU * t / .75)))
                up = bump(t, 4.5, 5.5, 7.4, 8.6)
                b.neck += (11 if name == "drink" else 15) * up
                b.head += 14 * up
                b.head_yaw += 7 * bump(t, 6.6, 7.2, 7.6, 8.5)
            g = gulp(t, gulps)
            b.throat += 9 * g
            b.head -= 1.5 * g
            own.LIDS.shut(b, *((max(g, gulp(t, (2.2,))),) * 2))
        moments = [dict(kind="exhale", at=round(T * .8, 2), strength=.3)] + ([dict(kind="hit", at=a, strength=.25) for a in snaps] if eats and not part else [])

        def made():
            return self.creeps(name, part, T, live, moments) if trough else home.bows(self.rig, name, part, self.drinks[name], self.stand, self.feet, T, live, dict(rf=.14, lf=.04), moments=moments)
        c = own.over_all(self.rig, name + part, made)
        if part:
            loop = self.heads(name, "").frames[0]
            a, b = (self.was, loop) if part == "_in" else (loop, self.was)
            c = meets(self.rig, joined(self.rig, c, a, b, over=.8), a, b, .2)
        return c

    def clips(self):
        return dict(bed_down=self.down, bed_rest=self.rest, bed_drop=self.drop, bed_sleep=self.sleep, bed_wake=self.wake, bed_up=self.up, bed_up_quick=lambda: self.up(1.2, "bed_up_quick")) | {n + p: (lambda n=n, p=p: self.heads(n, p)) for n in self.ahead for p in ("_in", "", "_out")}


def house():
    rig = make.rig_of(KEY, pack=make.ROOT / "packs/heights")
    was = own.over_all(rig, "idle", lambda: standing.idle(rig)).frames[0]
    return House(rig, was)


def one(name):
    c = house().clips()[name]()
    c.name, c.gait = name, None
    return c


def built(one, names, jobs=6):
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(jobs) as ex:
        return dict(zip(names, ex.map(one, names)))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--only")
    ap.add_argument("--out", type=Path, default=ROOT / "packs/heights" / "models/mounts" / KEY)
    a = ap.parse_args()
    h = house()
    print("the mouth is ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write(KEY, h.rig, built(one, a.only.split(",") if a.only else list(h.clips())), a.out / f"{KEY}-care-clips.glb", "art/salamander/at_home.py")
