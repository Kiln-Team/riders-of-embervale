# SPDX-License-Identifier: MIT
"""The crocodile at home: it lets itself down leg by leg, lies like a log and looks out of one eye, sleeps flat with its legs along its flanks and its mouth a little open. What it did before (lie_in, lie, lie_out: out of a fight, in 0.7 s) stays.

  python3 art/croc/at_home.py [BARE.glb]        writes models/mounts/croc/croc-care-clips.glb and croc-care.footfalls.json"""
import functools
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import home, make, standing  # noqa: E402
from kit.act import Curve  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import bump, smooth  # noqa: E402

_q = importlib.util.spec_from_file_location("croc_clips", HERE / "clips.py")
C = importlib.util.module_from_spec(_q)
_q.loader.exec_module(C)
LIDS, joined = C.LIDS, C.tame.joined
ROOT = HERE.parents[1]
MOUTH = (0.0, .75, 3.26)                                       # where the lips meet in front
REST = dict(y=C.SINK, chest=-3.3, neck=-22.5, head=21.5, tail=-3.0, tail_yaw=16.0, loin_yaw=4.0)
SLEEP = dict(y=C.SINK - .004, chest=-3.6, neck=-24.0, head=28.5, head_yaw=-5.0, neck_yaw=-9.0, head_roll=2.0, jaw=6.0, tail=-3.0, tail_yaw=34.0, loin_yaw=7.0)
# The elbow back and out along the flank in every pose, never ahead; the forearm forward, the hand flat beside the throat. Left and right never the same.
ARMS = dict(rest=dict(lf=([.66, -.62, -.42], [.36, -.26, .90], 16, 40), rf=([.62, -.60, -.50], [.50, -.28, .82], 28, 40)),
            sleep=dict(lf=([.68, -.72, -.14], [.42, -.12, .90], 20, 50), rf=([.50, -.70, -.51], [.66, -.12, .74], 36, 50)))          # upper arm, forearm, degrees the fingers point outward, degrees the back of the hand folds down
GIVES = [-.02, -.055, -.02]                                                                   # metres the shoulders sink between the arms as they lie; asleep more
FLANK = dict(rh=([.86, -.32, .22], [.56, -.46, -.69], 72, 30))          # let go and turned out, the sole on the ground

AHEAD, PAST = .88, .20                                         # metres: how far it creeps to the trough; how far its lips reach over the trough's middle


@functools.lru_cache
def ways(rig, pose):
    out = {}
    for k, q in rig.legs.items():
        out[k] = home.flat(q, *ARMS[pose][k]) if q.fore else home.flat(q, *FLANK[k]) if pose == "sleep" and k in FLANK else [[a[0] * q.side, *a[1:]] for a in C.LIE[q.row]]
    return out


def gape(b, much):
    """The mouth opens as a crocodile's does over water: the lower jaw stays where it is, the rest of the head goes up."""
    b.jaw += much
    b.head += 1.03 * much


class House:
    def __init__(self, rig, skin, was):
        self.rig, self.skin, self.was = rig, skin, was
        b = rig.Trunk()
        standing.alive(rig, 8.0)(0.0, b)
        self.stand = {f: getattr(b, f) for f in b.FIELDS if abs(getattr(b, f)) > 1e-6 and f != "breath"}
        self.feet = rig.animal["stand"]["feet"]
        self.drinks, self.ahead = {}, {}
        for n, row, y in (("drink", dict(hip=.80, shoulder=.99, loin=2, chest=3, look=-36), .745), ("eat_trough", dict(hip=.80, shoulder=.99, loin=2, chest=3, look=-36), .765), ("drink_low", dict(hip=.82, shoulder=.72, loin=0, look=-10), .035)):
            self.drinks[n], self.ahead[n] = home.lips(rig, row, MOUTH, y)
        self.ahead = {n: v + (AHEAD - PAST) * (n != "drink_low") for n, v in self.ahead.items()}
        self.drinks["over"] = home.lips(rig, dict(hip=.80, shoulder=.99, loin=2, chest=3, look=-6), MOUTH, 1.06)[0]

    def act(self, name, T, table, limbs, extra=None, lids=None, loop=False, moments=(), first=None, last=None, over=.8, deep=None, lifts=None, holds=None):
        def live(t, b):
            s = math.sin(TAU * t / (6.0 if "sleep" in name else 5.0 if loop else T))
            b.breath += 1.3 * s
            b.y += .002 * s
            if extra:
                extra(t, b)
            if lids:
                q = lids(t)
                LIDS.shut(b, *(q if isinstance(q, tuple) else (q, q)))
        a = home.Lies(self.rig, T, table, {k: {"z": [(0, v)]} for k, v in self.feet.items()}, live, limbs, self.skin, roots={k: ((lambda t, f=limbs[k][0]: f(t) * (deep(t) if deep else 1.0)), GIVES) for k, q in self.rig.legs.items() if q.fore}, lifts=lifts, holds=holds, soft=.04, clear=True)
        return joined(self.rig, act_clip(self.rig, name, a, loop, Style(), moments=list(moments)), first, last, over)

    def lies(self, pose):
        return {k: (lambda t: 1.0, [(0, w)]) for k, w in ways(self.rig, pose).items()}

    @functools.cache
    def rest(self, T=10.0):
        look = [(0, 0), (1.6, 0), (2.6, 1), (4.6, 1), (6.0, 0), (T, 0)]
        table = {k: [(0, v)] for k, v in REST.items()} | dict(neck_yaw=[(t, 9 * v) for t, v in look], head_yaw=[(t, 8 * v) for t, v in look])

        def live(t, b):
            up = bump(t, 1.5, 2.5, 4.6, 6.0)
            b.neck += 3.5 * up
            b.head -= 1.5 * up
            for e in ("eye_l_yaw", "eye_r_yaw"):
                setattr(b, e, getattr(b, e) + 11 * bump(t, 1.2, 1.4, 4.2, 4.5) - 9 * bump(t, 6.8, 7.0, 8.2, 8.5))
            tip = 3.0 * math.exp(-.5 * ((t - 5.6) / .45) ** 2) - 2.2 * math.exp(-.5 * ((t - 6.7) / .5) ** 2)
            b.turns = {f"tail_{i:03d}": tip for i in range(9, 17)}
        lids = lambda t: max(bump(t, a, a + .09, a + .14, a + .32) for a in (1.15, 4.75, 8.6))
        return self.act("bed_rest", T, table, self.lies("rest"), live, lids, True, [dict(kind="exhale", at=3.6, strength=.3), dict(kind="exhale", at=8.6, strength=.3)])

    @functools.cache
    def sleep(self, T=12.0):
        def live(t, b):
            b.jaw += 1.2 * math.sin(TAU * t / 6.0)
            b.turns = {f"tail_{i:03d}": 2.6 * math.exp(-.5 * ((t - 7.9) / .28) ** 2) - 1.8 * math.exp(-.5 * ((t - 8.5) / .32) ** 2) for i in range(11, 17)}
        peeks = lambda t: (1.0, 1.0 - .55 * bump(t, 4.0, 4.5, 5.3, 6.0))                   # one eye opens a slit and shuts again
        return self.act("bed_sleep", T, {k: [(0, v)] for k, v in SLEEP.items()}, self.lies("sleep"), live, peeks, True, deep=lambda t: 1.6, moments=[dict(kind="exhale", at=3.2, strength=.35), dict(kind="exhale", at=9.2, strength=.35)])

    def goes(self, name, T, a, b, rows, limbs, extra=None, lids=None, moments=(), first=None, last=None, deep=None, lifts=None, holds=None):
        """The trunk from a to b; rows {field: [(second, share of the way), ...]}, the rest as "*"."""
        names = {*a, *b, *(k for k in rows if k != "*")}
        table = {k: [(t, a.get(k, 0) + (b.get(k, 0) - a.get(k, 0)) * w) for t, w in rows.get(k, rows["*"])] for k in names}
        return self.act(name, T, table, limbs, extra, lids, False, moments, first, last, deep=deep, lifts=lifts, holds=holds)

    def down(self, T=3.4):
        go = dict(lf=(.35, 1.25), rh=(.80, 1.75), rf=(1.15, 2.05), lh=(1.55, 2.50))
        limbs = {k: (Curve([(0, 0), (a, 0), (b, 1), (T, 1)]), [(0, ways(self.rig, "rest")[k])]) for k, (a, b) in go.items()}

        def live(t, b):
            b.pitch += -2.4 * bump(t, .3, 1.2, 1.5, 2.3)
            b.roll += 2.0 * bump(t, .4, .9, 1.1, 1.6) - 1.8 * bump(t, 1.3, 1.8, 1.9, 2.4)
            b.neck += 5 * bump(t, .5, 1.4, 2.0, 2.9)
        rows = {"*": [(0, 0), (.4, 0), (2.4, .98), (2.8, 1), (T, 1)], "y": [(0, 0), (.25, 0), (1.3, .52), (2.35, 1.02), (2.6, .985), (T, 1)], "neck": [(0, 0), (1.2, .2), (2.9, 1), (T, 1)], "head": [(0, 0), (1.2, .2), (3.0, 1), (T, 1)]}
        return self.goes("bed_down", T, self.stand, REST, rows, limbs, live, lambda t: .9 * bump(t, 2.5, 2.7, 2.9, 3.2), [dict(kind="bodyfall", at=2.3, strength=.35), dict(kind="exhale", at=2.6, strength=.6)], self.was, self.rest().frames[0], lifts={k: home.clear(*q, .11) for k, q in go.items()}, holds=home.stays(go, T, True))

    def drop(self, T=3.2):
        r, s = ways(self.rig, "rest"), ways(self.rig, "sleep")
        limbs = {k: (lambda t: 1.0, [(0, r[k])]) for k in r} | dict(lf=(lambda t: 1.0, [(.5, r["lf"]), (1.7, s["lf"])]), rf=(lambda t: 1.0, [(1.5, r["rf"]), (2.7, s["rf"])]), rh=(lambda t: 1.0, [(1.2, r["rh"]), (2.5, s["rh"])]))

        def live(t, b):
            b.roll += 1.6 * bump(t, .5, 1.1, 1.3, 2.0) - 1.3 * bump(t, 1.2, 1.8, 2.0, 2.7)
            b.neck += 2.5 * bump(t, .2, .8, 1.2, 2.2)
        return self.goes("bed_drop", T, REST, SLEEP, {"*": [(0, 0), (.4, 0), (2.7, 1), (T, 1)], "jaw": [(0, 0), (1.9, 0), (3.0, 1), (T, 1)]}, limbs, live, lambda t: .75 * bump(t, .8, 1.2, 1.4, 1.8) + smooth(t, 1.8, 2.8), [dict(kind="exhale", at=2.0, strength=.6)], self.rest().frames[0], self.sleep().frames[0], deep=lambda t: 1 + .6 * smooth(t, .6, 2.8))

    def wake(self, T=2.0):
        r, s = ways(self.rig, "rest"), ways(self.rig, "sleep")
        limbs = {k: (lambda t: 1.0, [(0, r[k])]) for k in r} | dict(lf=(lambda t: 1.0, [(.45, s["lf"]), (1.35, r["lf"])]), rf=(lambda t: 1.0, [(.2, s["rf"]), (1.0, r["rf"])]), rh=(lambda t: 1.0, [(.8, s["rh"]), (1.8, r["rh"])]))

        def live(t, b):
            b.neck += 4 * bump(t, .3, .8, 1.1, 1.7)
            b.roll -= 1.4 * bump(t, .4, .9, 1.1, 1.7)
        return self.goes("bed_wake", T, SLEEP, REST, {"*": [(0, 0), (.3, 0), (1.7, 1), (T, 1)], "jaw": [(0, 1), (0, 0), (.45, 1), (T, 1)][1:]}, limbs, live, lambda t: (1 - smooth(t, .25, .55), 1 - smooth(t, .05, .30)), [dict(kind="exhale", at=.5, strength=.4)], self.sleep().frames[0], self.rest().frames[0], deep=lambda t: 1.6 - .6 * smooth(t, .2, 1.6))

    def up(self, T=2.6, name="bed_up"):
        q = T / 2.6
        go = dict(rf=(.20, .95), lh=(.60, 1.35), lf=(.98, 1.70), rh=(1.30, 2.10))
        limbs = {k: (Curve([(0, 1), (a * q, 1), (b * q, 0), (T, 0)]), [(0, ways(self.rig, "rest")[k])]) for k, (a, b) in go.items()}

        def live(t, b):
            b.pitch += 3.0 * bump(t, .3 * q, 1.0 * q, 1.2 * q, 1.9 * q)
            b.roll += -2.8 * bump(t, 0, .40 * q, .70 * q, 1.15 * q) + 2.6 * bump(t, .75 * q, 1.15 * q, 1.45 * q, 2.1 * q)
        rows = {"*": [(0, 0), (.15 * q, 0), (1.9 * q, 1), (T, 1)], "y": [(0, 0), (.2 * q, -.01), (1.0 * q, .45), (1.95 * q, 1.03), (2.25 * q, 1), (T, 1)], "neck": [(0, 0), (.9 * q, .9), (T, 1)], "head": [(0, 0), (.9 * q, .9), (T, 1)]}
        return self.goes(name, T, REST, self.stand, rows, limbs, live, None, [dict(kind="grunt", at=round(.3 * q, 2), strength=.3)], self.rest().frames[0], self.was, lifts={k: home.clear(a * q, b * q, .11) for k, (a, b) in go.items()}, holds=home.stays({k: (a * q, b * q) for k, (a, b) in go.items()}, T, False))

    def creeps(self, name, part, T, live, moments):
        """Its snout is as high as the trough's side: it stands off, lifts its head, creeps AHEAD metres closer, two small steps with each foot, and lays its jaw over the rim; and back again."""
        from kit.act import Act
        there, over = self.drinks[name] | {"z": AHEAD}, self.drinks["over"]
        feet = {k: {"z": [(0, v + AHEAD)]} for k, v in self.feet.items()}
        steps = []
        if not part:
            table = {k: [(0, v)] for k, v in there.items()}
        else:
            lifted = {k: over.get(k, 0) for k in {*there, *self.stand}}
            mid = lambda w: {**lifted, "z": AHEAD * w}
            rows = [(0, self.stand), (.30, self.stand), (.95, mid(.13)), (1.6, mid(.50)), (2.35, mid(.90)), (2.75, {**{k: lifted[k] + (there.get(k, 0) - lifted[k]) * .6 for k in lifted}, "z": AHEAD * .985}), (T - .12, there), (T, there)]
            back = part == "_out"
            if back:
                rows = [(round(T - t, 3), r) for t, r in reversed(rows)]
            names = {k for _, r in rows for k in r}
            table = {k: [(t, r.get(k, 0)) for t, r in rows] for k in names}
            for k, begin in dict(rh=0, rf=.27, lh=.52, lf=.79).items():
                z, y, pitch = [(0, self.feet[k])], [(0, 0)], [(0, 0)]
                for i in range(2):
                    a = .62 + begin + 1.0 * i
                    z += [(a, self.feet[k] + AHEAD * i / 2), (a + .30, self.feet[k] + AHEAD * (i + 1) / 2)]
                    y += [(a, 0), (a + .15, .085), (a + .30, 0)]
                    pitch += [(a, 0), (a + .10, 18), (a + .30, 0)]
                    steps.append((k, round(T - a if back else a + .30, 3), .25))
                if back:
                    z, y = ([(round(T - t, 3), v) for t, v in reversed(q + [(T, q[-1][1])])] for q in (z, y))
                    pitch = [(round(T - t, 3), v * .5) for t, v in reversed(pitch + [(T, 0)])]
                feet[k] = dict(z=z, y=y, pitch=pitch)

        def moves(t, b):
            live(t, b, 1.0)
            if part:                                                                      # its trunk snakes as it creeps
                w = bump(t, .5, 1.1, 2.2, 2.9) if part == "_in" else bump(T - t, .5, 1.1, 2.2, 2.9)
                b.loin_yaw += 4.5 * w * math.sin(TAU * t)
                b.chest_yaw -= 4.0 * w * math.sin(TAU * t)
        a = Act(self.rig, T, table, feet, moves, soft=.05, clear=True)
        return act_clip(self.rig, name + part, a, not part, Style(), steps=sorted(steps, key=lambda q: q[1]), moments=moments)

    def heads(self, name, part):
        trough = name != "drink_low"
        T = {"": 10.0 if name == "eat_trough" else 9.0, "_in": 3.5 if trough else 2.2, "_out": 3.5 if trough else 2.2}[part]
        eats = name == "eat_trough"
        gulps = (6.3, 6.9, 7.5)

        def live(t, b, much):
            b.breath += 1.2 * math.sin(TAU * t / (T / 2 if not part else T))
            if part:
                gape(b, 6 * bump(t, .5 * T, .75 * T, .8 * T, T) if part == "_in" else 0)
                return
            if eats:                                                                       # it takes a mouthful, throws it back twice and swallows
                for a in (.6, 5.4):
                    gape(b, 15 * bump(t, a, a + .45, a + .55, a + .85))
                    b.jaw += 11 * bump(t, a + 1.55, a + 1.72, a + 1.78, a + 2.0) + 9 * bump(t, a + 2.35, a + 2.5, a + 2.56, a + 2.8)
                    b.neck += 9 * bump(t, a + .7, a + 1.5, a + 2.8, a + 3.7) + 3 * bump(t, a + 1.5, a + 1.68, a + 1.76, a + 2.1)
                    b.head += 7 * bump(t, a + .7, a + 1.5, a + 2.8, a + 3.7) + 5 * bump(t, a + 1.5, a + 1.66, a + 1.74, a + 2.1) + 4 * bump(t, a + 2.3, a + 2.45, a + 2.52, a + 2.9)
                    b.head_roll += (6 if a < 1 else -6) * bump(t, a + .9, a + 1.4, a + 1.9, a + 2.6)
            else:                                                                          # it lets the water run in, then lifts its head and lets it run down
                up = bump(t, 4.6, 5.8, 7.6, 8.7)
                wide = (4.0 if name == "drink_low" else 5.5) * bump(t, .3, 1.0, 4.2, 4.7)
                gape(b, wide * (1 + .18 * math.sin(TAU * t / 1.5)))
                b.neck += (10 if name == "drink" else 13) * up
                b.head += 13 * up
                g = sum(bump(t, a, a + .10, a + .15, a + .34) for a in gulps)
                b.neck += 1.6 * g
                b.head -= 2.0 * g
                b.jaw += 2.0 * g
            LIDS.shut(b, *((max(bump(t, a, a + .1, a + .16, a + .4) for a in ((1.9, 6.7) if eats else (5.6, 8.2))),) * 2))
        moments = [dict(kind="exhale", at=round(T * .8, 2), strength=.3)] + ([dict(kind="hit", at=a, strength=.3) for a in (1.35, 6.15)] if eats and not part else [])
        c = self.creeps(name, part, T, live, moments) if trough else home.bows(self.rig, name, part, self.drinks[name], self.stand, self.feet, T, live, dict(rf=.10, lf=-.05), moments=moments)
        if part:
            loop = self.heads(name, "").frames[0]
            c = joined(self.rig, c, *((self.was, loop) if part == "_in" else (loop, self.was)), over=.8)
        return c

    def clips(self):
        return dict(bed_down=self.down, bed_rest=self.rest, bed_drop=self.drop, bed_sleep=self.sleep, bed_wake=self.wake, bed_up=self.up, bed_up_quick=lambda: self.up(1.2, "bed_up_quick")) | {n + p: (lambda n=n, p=p: self.heads(n, p)) for n in self.ahead for p in ("_in", "", "_out")}


def one(a):
    model, name, was = a
    rig = make.rig_of("croc")
    c = House(rig, home.skins(model, rig), was).clips()[name]()
    c.name, c.gait = name, None
    return c


def build(model, names=None, jobs=5):
    from concurrent.futures import ProcessPoolExecutor
    rig = make.rig_of("croc")
    was = standing.idle(rig).frames[0]
    h = House(rig, home.skins(model, rig), was)
    names = names or list(h.clips())
    with ProcessPoolExecutor(jobs) as ex:
        return rig, h, dict(zip(names, ex.map(one, [(model, n, was) for n in names])))


if __name__ == "__main__":
    to = ROOT / "models/mounts/croc"
    rig, h, built = build(sys.argv[1] if len(sys.argv) > 1 else str(to / "croc_bare.glb"))
    print("the mouth is ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write("croc", rig, built, to / "croc-care-clips.glb", "art/croc/at_home.py")
