# SPDX-License-Identifier: MIT
"""The gryphon at home: it lies down like a lion, talons ahead and the head up, looks about, curls up, puts its head under its left wing and sleeps as a bird does; it drinks and eats.

  python3 art/gryphon/at_home.py [OUT.glb]        writes models/mounts/gryphon/gryphon-care-clips.glb and gryphon-care.footfalls.json; the finished files stay as they are

The body is art/kit/home.py's, the tail lies as the leopard's does; the wings go by the pegasus's rules (art/pegasus/anim/ground.py) with rows of their own, WINGS."""
import functools
import importlib.util
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:] = [str(HERE), str(HERE.parent)] + [p for p in sys.path if p not in (str(HERE), str(HERE.parent))]
import closed  # noqa: E402
import talons  # noqa: E402
from kit import follow, home, make  # noqa: E402
from kit.gait import FPS  # noqa: E402
from kit.space import bump, mat, quat, slerp, smooth  # noqa: E402
from pegasus import ground  # noqa: E402

ROOT = HERE.parents[1]


def mine():
    """The gryphon's clips.py, whoever has loaded it (art/kit/clips.py does, under a name of its own); art/anim has a clips.py too."""
    name = "gryphon_clips"
    if name not in sys.modules:
        q = importlib.util.spec_from_file_location(name, HERE / "clips.py")
        sys.modules[name] = importlib.util.module_from_spec(q)
        q.loader.exec_module(sys.modules[name])
    return sys.modules[name]


@functools.lru_cache
def cat():
    """The leopard's file about lying: how a tail lies on the ground (`lies`) and how a trunk is told (`C.trunk`)."""
    q = importlib.util.spec_from_file_location("leopard_tame", HERE.parent / "leopard/tame.py")
    path, was = list(sys.path), sys.modules.get("shape")
    sys.modules.pop("shape", None)
    m = importlib.util.module_from_spec(q)
    try:
        sys.path[:0] = [str(HERE.parent / "leopard")]
        q.loader.exec_module(m)
    finally:
        sys.path[:] = path
        sys.modules.pop("shape", None)
        if was:
            sys.modules["shape"] = was
    return m


REST = dict(hip=.53, shoulder=.53, loin=6, chest=4, head=1.50, look=-3), dict(loin_roll=17, loin_yaw=7)
SLEEP = dict(hip=.54, shoulder=.52, loin=18, chest=-2, head=1.2, look=-10), dict(loin_roll=22, loin_yaw=26, chest_yaw=16, chest_roll=-4)
TUCKED = dict(at=(.60, .74, .84), bill=(.12, -.30, -.95), up=(.22, .96, -.20))          # asleep: where the skull lies, which way the bill points, where the crown points: back along its left side, into the feathers of the shoulder
LOW = dict(hip=.80, shoulder=.72, loin=22, chest=-2, head=1.45, look=-8, z=-.04)
LEFT, RIGHT = [[.30, -.82, -.48], [-.10, -.05, 1], [0, -.34, .94], [.03, -.36, .93]], [[-.34, -.80, -.48], [.10, -.05, 1], [-.03, -.34, .94], [-.06, -.36, .93]]
WAYS = dict(rest=dict(lf=LEFT, rf=RIGHT, lh=[[.7, -.34, .64], [.3, -.38, -.85], [.5, -.16, .85], [.35, -.06, 1]], rh=[[-.1, -.25, .95], [.45, -.12, -.8], [.35, -.10, .9], [.3, 0, 1]]),
            sleep=dict(lf=[[.42, -.76, -.48], [.02, -.05, 1], [.14, -.34, .92], [.18, -.36, .90]], rf=[[-.20, -.82, -.52], [.30, -.05, .95], [.28, -.34, .90], [.24, -.36, .90]],
                       lh=[[.72, -.20, .66], [.1, -.42, -.9], [.5, -.10, .88], [.5, -.05, .88]], rh=[[.25, -.25, .95], [.55, -.05, -.8], [.6, -.05, .8], [.6, 0, .8]]))
FLAT = (.20, .19, .185, .18, .175, .17, .165, .16, .155, .15, .145, .14)
TAIL = dict(stand=((0, 0, 0, 0, 0, 1, 3, 6, 9, 11, 13, 17), (.21, .21, .21, .21, .21, .21, .21, .21, .23, .30, .45, .62)),
            rest=((14, 34, 54, 72, 88, 102, 116, 128, 140, 150, 160, 168), FLAT), sleep=((20, 48, 76, 100, 120, 136, 150, 162, 174, 186, 198, 210), FLAT))
PAWS = dict(lf=(.03, .34), rf=(.01, .26), lh=(.10, .30), rh=(.10, .40))
MOUTH = np.array([0.0, 2.12, 1.70])                                # the bill's edge behind its hook, at rest

D = dict
BALANCE = D(fold=.84, raise_=14., sweep=-5., twist=5., fore_up=2., thumb=6.)
LAID = D(fold=.98, raise_=3., sweep=-1.), D(fold=.98, raise_=1., sweep=0.)
COVER = D(fold=.95, raise_=0., sweep=-12., fore_up=-9., trail=-3.), D(fold=.97, raise_=-3., sweep=1.)
CLOSED = ground.CLOSED
pair = lambda *rows: tuple({t: (c[s] if isinstance(c, tuple) else c) for t, c in rows} for s in (0, 1))
WINGS = D(
    bed_down=pair((0, CLOSED), (.9, CLOSED), (1.6, D(BALANCE, fold=.88, raise_=9.)), (2.3, BALANCE), (3.2, D(fold=.90, raise_=8., sweep=-2.)), (4.2, LAID)),
    bed_rest=pair((0, LAID), (10., LAID)), bed_sleep=pair((0, COVER), (12., COVER)),
    bed_drop=pair((0, LAID), (.8, LAID), (1.8, (D(fold=.62, raise_=14., sweep=-30., twist=4.), LAID[1])), (3.0, COVER), (3.4, COVER)),
    bed_wake=pair((0, COVER), (.15, COVER), (.9, (D(fold=.66, raise_=12., sweep=-26.), D(fold=.92, raise_=6.))), (2.0, LAID)),
    bed_up=pair((0, LAID), (.4, LAID), (1.1, D(BALANCE, fold=.88, raise_=9.)), (1.8, D(BALANCE, fold=.76, raise_=18.)), (2.5, D(fold=.93, raise_=3.)), (3.0, CLOSED)),
    bed_up_quick=pair((0, LAID), (.10, LAID), (.55, D(BALANCE, fold=.80, raise_=16.)), (1.1, D(BALANCE, fold=.88)), (1.6, CLOSED)))


@functools.lru_cache
def fitted(rig):
    """(the first picture of `idle`, the fields of the trunk that give it): there everything begins and ends."""
    was = mine().clips(rig)["idle"]().frames[0]
    chain = [(b[0], c.name) for c in rig.chains if c.name in ("loin", "chest", "neck", "head", "tail") for b in c.bends] + [("pelvis", "")]
    from kit.body import pose_trunk
    names = ["x", "y", "z", "pitch", "yaw", "roll"] + [c + e for c in ("loin", "chest", "neck", "head", "tail") for e in ("", "_yaw", "_roll")] + ["tail_curl"]

    def miss(v):
        out = pose_trunk(rig, rig.Trunk(**dict(zip(names, v))))[0]
        return np.concatenate([(out[j][:3] - was[j][:3]).ravel() * (.15 if j.startswith("tail") else 1) for j, _ in chain if j in out and j in was])
    v = np.array([getattr(rig.Trunk(), n) for n in names], float)
    size = np.array([.01] * 3 + [1.0] * (len(names) - 3))
    for _ in range(12):
        e = miss(v)
        J = np.array([(miss(v + d) - e) / 1e-3 for d in np.diag(size) * 1e-3]).T
        v = v + size * np.linalg.lstsq(np.vstack([J, 1e-5 * np.eye(len(v))]), np.r_[-e, np.zeros(len(v))], rcond=None)[0]
    out = pose_trunk(rig, rig.Trunk(**dict(zip(names, v))))[0]
    return was, dict(zip(names, map(float, v))), float(max(np.abs(out[j] - was[j]).max() for j, c in chain if c != "tail" and j in out and j in was))         # the tail swings: home.as_it_stood hangs it as it was


def tucks(rig, trunk, want):
    """`trunk` with chest, neck and head turned until the skull lies as `want` says."""
    from kit.body import pose_trunk
    names, p = ("chest_yaw", "neck", "neck_yaw", "neck_roll", "head", "head_yaw", "head_roll"), rig.p["head"]
    base = np.array([trunk.get(n, 0.0) for n in names])
    stiff = np.array([.020, .006, .006, .008, .008, .008, .010])

    def miss(v):
        M = pose_trunk(rig, rig.Trunk(**{**trunk, **dict(zip(names, v))}))[0]["head"]
        return np.r_[(M[:3, :3] @ p + M[:3, 3] - want["at"]) * 6, M[:3, 2] - np.array(want["bill"]) / np.linalg.norm(want["bill"]), (M[:3, 1] - np.array(want["up"]) / np.linalg.norm(want["up"])) * .6, (v - base) * stiff * .25]
    v, damp = base + [10, -20, 60, 0, 0, 40, 0], 1e-2
    e = miss(v)
    for _ in range(200):
        J = np.array([(miss(v + d) - e) / 1e-3 for d in np.eye(len(v)) * 1e-3]).T
        to = v - np.linalg.solve(J.T @ J + damp * np.diag(np.diag(J.T @ J) + 1e-9), J.T @ e)
        g = miss(to)
        v, e, damp = (to, g, max(damp / 3, 1e-6)) if g @ g < e @ e else (v, e, damp * 4)
        if damp > 1e8:
            break
    return {**trunk, **{n: float(x) for n, x in zip(names, v)}}


def tip(pose, T):
    beats = ((1.0, .55, 1), (2.9, .8, -1), (3.6, .5, 1), (6.4, .75, -1), (8.5, .45, 1)) if pose == "rest" else ((8.3, .30, 1),)
    return lambda t: cat().tip(t, beats, *TAIL[pose])[0], lambda t: cat().tip(t, beats, *TAIL[pose])[1]


def swallows(b, t, a, b_, high=1.0, turn=0.0):
    """From second a to b_ the head is up and back, the bill to the sky: what is in it runs down the throat in gulps."""
    neck, head = bump(t, a, a + .62, b_ - .95, b_), bump(t, a + .10, a + .80, b_ - 1.05, b_ - .16)
    b.y += .035 * high * neck
    b.pitch += 3.5 * high * neck
    b.chest += 7 * high * neck
    b.neck += 40 * high * neck
    b.head += 34 * high * head
    b.neck_yaw += turn * neck
    b.head_yaw += .5 * turn * head
    for i in range(int((b_ - a - 1.9) / .42) + 1):
        g = bump(t, a + .92 + .42 * i, a + 1.00 + .42 * i, a + 1.04 + .42 * i, a + 1.22 + .42 * i)
        b.jaw += 5 * g
        b.neck -= 2.5 * g
        b.head += 3 * g


def sips(b, t):
    for at in (.25, .85, 4.75, 5.30):                               # it draws the bill through the water, twice, and
        g = bump(t, at, at + .16, at + .26, at + .50)
        b.jaw += 7 * g
        b.head += 5 * g
        b.neck += 2 * g
    swallows(b, t, 1.35, 4.35)
    swallows(b, t, 5.85, 8.65, .92, -7)


def tears(b, t):
    for at, side in ((.35, 1), (1.45, -1), (2.45, 1), (6.95, -1), (8.15, 1)):          # it takes hold, pulls, and it gives
        grip, pull = bump(t, at, at + .14, at + .20, at + .32), bump(t, at + .30, at + .62, at + .68, at + .98)
        b.jaw += 15 * grip
        b.head -= 3 * grip
        b.neck += 13 * pull
        b.head += 9 * pull
        b.y += .012 * pull
        b.pitch += 1.5 * pull
        b.head_roll += side * 11 * pull
        b.neck_yaw += side * 5 * pull
    swallows(b, t, 3.40, 6.55, .85, 9)


GO = dict(bed_down=dict(lf=(1.75, 2.40), rf=(1.98, 2.70)), bed_up=dict(rf=(.15, .80), lf=(.35, 1.05)), bed_up_quick=dict(rf=(.08, .43), lf=(.19, .56)),
          bed_drop=dict(lf=(1.35, 2.25), rf=(1.6, 2.6)), bed_wake=dict(lf=(.35, 1.0), rf=(.55, 1.25)))          # when a front foot goes over (home.Paws)
HIND = dict(bed_down=dict(rh=(2.15, 2.95), lh=(2.40, 3.25)), bed_up=dict(lh=(.50, 1.20), rh=(.70, 1.45)), bed_up_quick=dict(lh=(.27, .64), rh=(.37, .77)))
FROM = dict(bed_down="rest rest", bed_up="rest rest", bed_up_quick="rest rest", bed_rest="rest rest", bed_sleep="sleep sleep", bed_drop="rest sleep", bed_wake="sleep rest")


class Settled(home.Lies):
    """The kit lets a leg down onto its skin anew in every picture; with four long talons that has more than one answer, and the hand hops between them. So a front leg is let down once for each way of lying,
    and goes from the one it has to the one it gets. What lies keeps its place, however the body breathes; what is on its way is lifted, so that no talon rakes the floor."""
    lain, lies, now = {}, None, 0.0

    def pose(self, t):
        self.now = t
        return super().pose(t)

    def lay(self, out, leg, S, R, w, up=0.0, hold=None):
        if not self.lies or leg.key not in ("lf", "rf"):
            return super().lay(out, leg, S, R, w, up, hold)
        name, laid = self.lies
        a, b = (laid(leg.key, p) for p in FROM[name].split())
        go = GO.get(name, {}).get(leg.key)
        x = smooth(self.now, *go) if go and a is not b else 0.0
        full = self.limbs[leg.key][0](self.now)
        wrist = a["wrist"] + (b["wrist"] - a["wrist"]) * x
        R = [mat(slerp(quat(np.eye(3)), slerp(quat(p), quat(q), x), full)) @ M for p, q, M in zip(a["turn"], b["turn"], R)]
        lift = home.clear(*go, .13 if a is b else .05)(self.now) if go else 0.0
        to = (wrist - (S + R[0] @ leg.v[0] + R[1] @ leg.v[1])) * smooth(full, .45, 1.0) + [0, lift, 0]
        low = a["low"] + (b["low"] - a["low"]) * x
        for _ in range(4):
            Q = home.raised(leg, S, R, to)
            pts = [np.asarray(S, float)]
            for M, v in zip(Q, leg.v):
                pts.append(pts[-1] + M @ v)
            deep = low * full - .006 * (1 - full) - min(float((pts[i] + self.skin[leg.key][i] @ Q[i].T)[:, 1].min()) for i in range(1, len(Q)))
            if deep < 1e-4 or full >= 1 and not go:
                break
            to = to + [0, deep, 0]
        leg.place(out, pts, Q, pts[-1], Q[-1])


class House(home.Paws):
    def laid(self, key, pose):
        """How a front leg lies: what the floor turned each part by, where the wrist came to lie, how deep its lowest skin is."""
        kept = Settled.lain
        if (key, pose) not in kept:
            a, seen = home.Lies(self.rig, 1.0, self.between((0, self.poses[pose])), {}, None, self.lying(pose), self.skin, soft=.05, clear=True), {}
            floor = home.Lies.lay

            def lay(out, leg, S, R, w, up=0.0, hold=None):
                was = [M.copy() for M in R]
                floor(a, out, leg, S, R, w, up, hold)
                now = [out[p[0]][:3, :3].copy() for p in leg.parts]
                pts = [np.asarray(S, float)]
                for M, v in zip(now, leg.v):
                    pts.append(pts[-1] + M @ v)
                seen[leg.key] = dict(turn=[n @ o.T for n, o in zip(now, was)], wrist=pts[2], low=min(0.0, min(float((pts[i] + self.skin[leg.key][i] @ now[i].T)[:, 1].min()) for i in range(1, len(now)))))
            a.lay = lay
            a.pose(0.0)
            kept.update({(k, pose): v for k, v in seen.items()})
        return kept[key, pose]

    def act(self, name, T, trunk, extra, limbs, tail, lids=None, loop=False, feet=None, steps=(), moments=(), soft=.05, hangs=None):
        """As in the kit, with front legs that are Settled."""
        from kit.clip import act_clip
        feet = {k: {c: [(t, y * 2.3) for t, y in v] if c == "y" and k in ("lf", "rf") else v for c, v in q.items()} for k, q in (feet or {}).items()}          # so much more hangs from a talon than from a paw
        a = Settled(self.rig, T, trunk, feet, extra, limbs, self.skin, soft=soft, clear=True, lifts={k: home.clear(*q, .08) for k, q in HIND.get(name, {}).items()})
        a.lies = (name, self.laid) if name in FROM else None
        first = self.loose(tail, lids)
        return act_clip(self.rig, name, a, loop, follow.Style(), steps=steps, moments=moments, loose=lambda *q: home.as_it_stood(self.rig, first(*q), self.was, *hangs) if hangs else first(*q))

    yawns = .8

    def solve(self, row):
        return {k: v[0][1] for k, v in cat().C.trunk(self.rig, [(0, row)]).items()}

    def hangs(self, rig, frames, sway, much=lambda t: 1.0):
        heads, highs = TAIL["stand"]
        return cat().lies(rig, frames, lambda t: [a + sway(t, n) for n, a in enumerate(heads)], lambda t: highs, much)

    def heads(self, name, part):
        """At the water and at the food as a bird of prey: it scoops, lifts the head far back and swallows; it tears off a piece and throws it back into the throat."""
        if part:
            return super().heads(name, part)
        eats, T = name == "eat_trough", 10.0 if name == "eat_trough" else 9.0

        def live(t, b):
            self.alive(b, t, .7, T / 2)
            (tears if eats else sips)(b, t)
            b.ear_l_yaw += 20 * bump(t, 2.0, 2.2, 2.9, 3.2)
            b.ear_r_yaw += 20 * bump(t, 4.4, 4.6, 5.2, 5.5)
            b.ear_l += 18 * bump(t, 7.7, 7.78, 7.8, 7.95)
        swings = lambda t, n: 2.2 * math.sin(2 * math.pi * t / T * 2 - .25 * n) - 2.2 * math.sin(-.25 * n)
        feet = {k: {"z": [(0, self.feet[k] + self.spread.get(name, {}).get(k, 0))]} for k in self.rig.legs}
        return self.act(name, T, self.between((0, self.drinks[name])), live, {}, None, None, True, feet=feet, moments=[dict(kind="exhale", at=7.0 if eats else 6.9, strength=.35)], hangs=(lambda t: 1.0, swings))

    def shut(self, rig, frames, much):
        from kit.body import pose_trunk
        still = pose_trunk(rig, rig.Trunk())[0]
        for i, f in enumerate(frames):
            w = much(i / FPS)
            if w > .003:
                b = rig.Trunk()
                mine().LIDS.shut(b, min(w, 1.0))
                got = pose_trunk(rig, b)[0]
                for s in "LR":
                    for j in (f"lid_up_{s}", f"lid_low_{s}"):
                        f[j] = f["head"] @ np.linalg.inv(still["head"]) @ got[j]
        return frames


def loose(tail=None, lids=None):
    def run(rig, frames, loop, style, fps, wind):
        follow.run(rig, frames, loop, style, fps, wind)
        if tail:
            cat().lies(rig, frames, *tail)
        if lids:
            House.shut(None, rig, frames, lids)
        return frames
    return run


def rests(on):
    """The talons of a foot that lies: half shut, one after the other stretched a little now and then."""
    return lambda t: {"stand": on(t), "loose": .5 * on(t), "flat": 1 - on(t) + .001}


GRIP = {"bed_rest": (0, 0), "bed_sleep": (0, 0), "bed_drop": (0, 0), "bed_wake": (0, 0)}      # clips in which both front feet lie all the time


@functools.lru_cache
def house(rig, model):
    was, stand, off = fitted(rig)
    assert off < .006, off
    C = cat().C
    s = lambda q: {k: v[0][1] for k, v in C.trunk(rig, [(0, q)]).items()}
    drinks, ahead = {}, {}
    high = dict(hip=1.30, shoulder=1.02, loin=10, chest=0, look=-52)
    for n, row, y in (("drink", high, .665), ("eat_trough", high, .70), ("drink_low", dict(hip=1.20, shoulder=.80, loin=16, chest=2, look=-50), .035)):
        drinks[n], ahead[n] = home.lips(rig, row, MOUTH, y)
        drinks[n] |= {k: stand[k] for k in ("tail_yaw", "tail", "tail_curl")}
    h = House(rig, home.skins(model, rig), stand, s(LOW), s(REST[0]) | REST[1], tucks(rig, s(SLEEP[0]) | SLEEP[1], TUCKED), WAYS, TAIL, rig.animal["stand"]["feet"], PAWS, lambda tail, lids: loose(tail, lids), drinks,
              dict(drink_low=dict(lf=.10, rf=-.06)), tip, was)
    h.ahead, h.poses = ahead, dict(rest=h.rest, sleep=h.sleep)
    return h


def finished(rig, name, clip):
    """Wings, talons and lids over it."""
    clip.name, clip.gait = name, None
    if name in GRIP:
        clip.grip = {k: rests(lambda t: 1.0) for k in ("lf", "rf")}
    return talons.over(rig, closed.over(rig, clip))


def one(a):
    model, name = a
    rig = make.rig_of("gryphon", pack=make.ROOT / "packs/heights")
    ground.OPEN.update(WINGS)
    return finished(rig, name, house(rig, model).clips()[name]())


def build(model, names=None, jobs=6):
    from concurrent.futures import ProcessPoolExecutor
    rig = make.rig_of("gryphon", pack=make.ROOT / "packs/heights")
    h = house(rig, model)
    names = names or list(h.clips())
    with ProcessPoolExecutor(jobs) as ex:
        return rig, h, dict(zip(names, ex.map(one, [(model, n) for n in names])))


if __name__ == "__main__":
    to = ROOT / "packs/heights" / "models/mounts/gryphon"
    model = str(to / "gryphon_bare_lod1.glb")
    rig, h, built = build(model)
    print("the bill is ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write("gryphon", rig, built, Path(sys.argv[1]) if len(sys.argv) > 1 else to / "gryphon-care-clips.glb", "art/gryphon/at_home.py")
