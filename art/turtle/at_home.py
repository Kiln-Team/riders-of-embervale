# SPDX-License-Identifier: MIT
"""The turtle at home: it lets its shell down on the ground, looks about with its neck out, and sleeps shut up in its shell, its limbs laid out round it. Nothing it does is quick. What it did before (shell*, doze, wake) stays.

  python3 art/turtle/at_home.py [BARE.glb]        writes models/mounts/turtle/turtle-care-clips.glb and turtle-care.footfalls.json"""
import functools
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
from kit import body as B, home, make, standing  # noqa: E402
from kit.act import Curve  # noqa: E402
from kit.clip import act_clip  # noqa: E402
from kit.drawn import hung_on  # noqa: E402
from kit.follow import Style  # noqa: E402
from kit.gait import TAU  # noqa: E402
from kit.space import at, bump, smooth  # noqa: E402


def of(name, path):
    q = importlib.util.spec_from_file_location(name, path)
    m = importlib.util.module_from_spec(q)
    q.loader.exec_module(m)
    return m


C = of("turtle_clips", HERE / "clips.py")
joined = of("croc_tame", HERE.parent / "croc/tame.py").joined          # the tail from one clip into the next
LIDS = C.LIDS
ROOT = HERE.parents[1]
MOUTH = (0.0, .87, 2.55)                                       # the beak, where it shuts
PAST = .15                                                     # metres its beak reaches over the trough's middle
# Awake it lies on its belly with its arms before it: the elbow out and back, the forearm flat ahead, the hand on the straw. Left and right never the same.
LIMP = dict(lf=([.80, -.60, -.06], [.42, -.26, .87], 18), rf=([.76, -.62, -.20], [.58, -.28, .76], 32), lh=([.84, -.34, .42], [.62, -.50, -.60], 38), rh=([.88, -.36, .30], [.58, -.52, -.63], 50))          # upper leg, lower leg, and degrees the toes point outward
REST = dict(y=C.DOWN - .03, neck=-7.0, head=5.0, tail=7.0)
SLEEP = dict(y=C.DOWN - .03, pitch=-2.5, neck=-14.0, head=14.0, tail=13.0)
# Asleep nothing carries: the same legs let go. One arm has slid out to the side, the other hand lies turned in beside the chin; the hind legs further out, one more than the other. All palms down.
LETS = dict(lf=([.88, -.48, -.02], [.86, -.24, .45], 62), rf=([.74, -.62, .26], [.02, -.30, .95], -22), lh=([.90, -.36, .24], [.70, -.44, -.56], 62), rh=([.86, -.42, .30], [.40, -.46, -.79], 40))
SINKS = dict(fore=[-.04, -.10, -.04], hind=[-.02, -.06, .04])                                  # metres the shoulders and hips let go
IN = [0.0, -.20, -.45]                                                                         # metres the head comes in: the chin on the straw, the neck still fills the front of the shell
OUT = [0, 0, .20]


@functools.lru_cache
def limp(rig, k, asleep=False): return home.flat(rig.legs[k], *(LETS if asleep else LIMP)[k])


class _Between:
    def __init__(self, a, b, much):
        self.a, self.b, self.much = a, b, much


class Tucks(home.Lies):
    """Legs between lying about and tucked into the shell."""
    def ways(self, key, t):
        q = self.limbs[key][1]
        w = min(max(q.much(t), 0.0), 1.0)
        out = home.turned(q.a, q.b, w)
        out[1, 1] += .35 * w * (1 - w)                                 # the wrist comes up while the hand turns
        return out


ON, NO = (lambda t: 1.0), (lambda t: 0.0)


class House:
    def __init__(self, rig, was, skin=None):
        self.rig, self.was, self.skin = rig, was, skin
        b = rig.Trunk()
        standing.alive(rig, 8.0)(0.0, b)
        self.stand = {f: getattr(b, f) for f in b.FIELDS if abs(getattr(b, f)) > 1e-6 and f != "breath"}
        self.feet = rig.animal["stand"]["feet"]
        self.slid = dict.fromkeys(hung_on(rig, "head"), 1.0) | C.NECK
        fr = B.pose_trunk(rig, rig.Trunk(**self.stand))[1]
        hip, sh = (next(at(fr[q.carries], q.S)[1] for q in rig.legs.values() if q.fore == f) for f in (False, True))
        self.drinks, self.ahead = {}, {}
        for n, row, y in (("drink", dict(hip=hip, shoulder=sh + .04, loin=0, look=-45), .622), ("eat_trough", dict(hip=hip, shoulder=sh + .04, loin=0, look=-45), .705), ("drink_low", dict(hip=hip, shoulder=sh - .20, loin=0, look=-45), -.040)):
            self.drinks[n], z = home.lips(rig, row, MOUTH, y)
            self.ahead[n] = z - PAST * (n != "drink_low")

    def act(self, name, T, table, legs, extra=None, lids=None, loop=False, moments=(), first=None, last=None, head=None, curl=None, breath=5.0, lifts=None, holds=None):
        """legs {leg: (off its feet, how far it is tucked in)}, both curves from 0 to 1; head: keys of 0 (out) to 1 (in its shell); curl: how far the tail lies round, 0 to 1."""
        inside, round_ = Curve(head or [(0, 0), (T, 0)], .02), curl or (lambda t: 0.0)

        def live(t, b):
            s = math.sin(TAU * t / (breath if loop else T))
            b.breath += 1.2 * s
            b.y += .005 * s
            b.turns = {j: d * round_(t) for j, d in C.ROUND.items()}
            if extra:
                extra(t, b)
            if lids:
                q = lids(t)
                LIDS.shut(b, *(q if isinstance(q, tuple) else (q, q)))
        limbs = {k: (off, _Between(limp(self.rig, k), limp(self.rig, k, True), tucked)) for k, (off, tucked) in legs.items()}
        a = Tucks(self.rig, T, table, {k: {"z": [(0, v)]} for k, v in self.feet.items()}, live, limbs, self.skin, None, [(inside, IN, self.slid)], {k: (off, SINKS[self.rig.legs[k].row]) for k, (off, _) in legs.items()}, lifts, holds, soft=.05, clear=True)
        return joined(self.rig, act_clip(self.rig, name, a, loop, Style(), moments=list(moments)), first, last, .9)

    def goes(self, name, T, a, b, rows, *q, **kw):
        table = {k: [(t, a.get(k, 0) + (b.get(k, 0) - a.get(k, 0)) * w) for t, w in rows.get(k, rows["*"])] for k in {*a, *b}}
        return self.act(name, T, table, *q, **kw)

    def ways(self, k, table):
        q = self.rig.legs[k]
        return [[a[0] * q.side, *a[1:]] for a in table[q.row]]

    @functools.cache
    def rest(self, T=12.0):
        look = [(0, 0), (1.8, 0), (3.4, 1), (5.2, 1), (7.0, -.75), (8.6, -.7), (10.4, 0), (T, 0)]
        table = {k: [(0, v)] for k, v in REST.items()} | dict(neck_yaw=[(t, 17 * v) for t, v in look], head_yaw=[(t, 11 * v) for t, v in look], head_roll=[(t, -4 * v) for t, v in look])

        def live(t, b):
            up = bump(t, 1.6, 3.2, 5.2, 6.4) + .6 * bump(t, 6.2, 7.2, 8.4, 9.8)
            b.neck += 6 * up
            b.head -= 2 * up
            b.jaw += 1.6 * max(0, math.sin(TAU * t / .8)) * bump(t, 9.2, 9.5, 11.0, 11.4)
        lids = lambda t: max(bump(t, a, a + .18, a + .28, a + .62) for a in (1.5, 5.6, 9.0))
        return self.act("bed_rest", T, table, {k: (ON, NO) for k in self.rig.legs}, live, lids, True, [dict(kind="exhale", at=4.2, strength=.3), dict(kind="exhale", at=10.2, strength=.3)], curl=lambda t: .5 + .05 * math.sin(TAU * t / T), breath=6.0)

    @functools.cache
    def sleep(self, T=12.0):
        """Belly on the straw, the limbs let go, the head drawn in between the shoulders. The shell rises and sinks with its breath; once a hand twitches."""
        stirs = Curve([(0, 0), (7.4, 0), (7.7, .10), (8.1, .03), (8.5, .07), (9.3, 0), (T, 0)])

        def live(t, b):
            b.y += .010 * (1 + math.sin(TAU * t / 6.0 - 1.2)) / 2
            b.pitch += .35 * math.sin(TAU * t / 6.0)
            b.roll += .3 * math.sin(TAU * t / 6.0 + 2.0)
        legs = {k: (ON, (lambda t: 1 - stirs(t)) if k == "lf" else ON) for k in self.rig.legs}
        return self.act("bed_sleep", T, {k: [(0, v)] for k, v in SLEEP.items()}, legs, live, lambda t: 1.0, True, [dict(kind="exhale", at=3.0, strength=.3), dict(kind="exhale", at=9.0, strength=.3)], head=[(0, 1), (T, 1)], curl=lambda t: 1.0, breath=6.0)

    def down(self, T=4.4):
        go = dict(rh=(.50, 1.9), lf=(1.0, 2.4), lh=(1.45, 2.85), rf=(1.9, 3.3))
        legs = {k: (Curve([(0, 0), (a, 0), (b, 1), (T, 1)]), NO) for k, (a, b) in go.items()}

        def live(t, b):
            b.pitch += 2.6 * bump(t, .4, 1.3, 1.7, 2.6) - 1.4 * bump(t, 1.8, 2.5, 2.7, 3.4)
            b.roll += -2.4 * bump(t, .5, 1.2, 1.4, 2.0) + 2.4 * bump(t, 1.3, 2.0, 2.2, 2.8) - 1.0 * bump(t, 2.3, 2.8, 2.9, 3.4)
            b.neck += 5 * bump(t, .6, 1.6, 2.4, 3.6)
        rows = {"*": [(0, 0), (.5, 0), (3.4, 1), (T, 1)], "y": [(0, 0), (.45, 0), (1.5, .40), (2.6, 1.0), (2.85, .97), (3.2, 1), (T, 1)]}
        return self.goes("bed_down", T, self.stand, REST, rows, legs, live, lambda t: .9 * bump(t, 2.6, 2.9, 3.1, 3.6), moments=[dict(kind="bodyfall", at=2.6, strength=.5), dict(kind="exhale", at=2.9, strength=.7)], first=self.was, last=self.rest().frames[0], lifts={k: home.clear(*q, .13) for k, q in go.items()}, holds=home.stays(go, T, True), curl=lambda t: .5 * smooth(t, 1.2, T - .3))

    def drop(self, T=4.6):
        """The eyes fall shut, one leg after the other lets go and comes round on the straw, the head goes in between the shoulders; a deep breath in, and with it out the whole shell slumps."""
        go = dict(rh=(.5, 1.8), lf=(1.0, 2.5), lh=(1.7, 3.0), rf=(2.0, 3.5))
        legs = {k: (ON, Curve([(0, 0), (a, 0), (b, 1), (T, 1)])) for k, (a, b) in go.items()}

        def live(t, b):
            b.neck += 3 * bump(t, .1, .7, .9, 1.7)
            b.roll += 1.3 * bump(t, .8, 1.5, 1.7, 2.4) - 1.5 * bump(t, 2.2, 2.9, 3.1, 3.7)
            b.y += .035 * bump(t, 2.5, 3.2, 3.3, 3.62) - .008 * bump(t, 3.5, 3.66, 3.72, 4.1)
            b.breath += 1.6 * bump(t, 2.5, 3.2, 3.3, 3.9)
            b.pitch += .9 * bump(t, 2.6, 3.2, 3.3, 3.7)
        rows = {"*": [(0, 0), (.4, 0), (2.9, 1), (T, 1)]}
        return self.goes("bed_drop", T, REST, SLEEP, rows, legs, live, lambda t: .7 * bump(t, .3, .6, .7, 1.1) + smooth(t, .9, 1.9), moments=[dict(kind="exhale", at=1.0, strength=.5), dict(kind="exhale", at=3.35, strength=.8), dict(kind="bodyfall", at=3.6, strength=.25)], first=self.rest().frames[0], last=self.sleep().frames[0],
                         head=[(0, 0), (.8, 0), (1.9, .55), (3.5, 1.0), (T, 1)], curl=lambda t: .5 + .5 * smooth(t, .8, 3.2), lifts={k: home.clear(*q, .085 if k in ("lf", "rf") else .06) for k, q in go.items()})

    def wake(self, T=4.4):
        """The head first; then an arm is drawn in and set, then the other, then the hind legs."""
        go = dict(rf=(1.1, 2.4), lf=(1.6, 3.0), lh=(2.2, 3.5), rh=(2.6, 3.9))
        legs = {k: (ON, Curve([(0, 1), (a, 1), (b, 0), (T, 0)])) for k, (a, b) in go.items()}

        def live(t, b):
            b.neck += 4 * bump(t, .8, 1.7, 2.0, 3.0)
            b.head_yaw += 6 * bump(t, 1.1, 1.7, 2.2, 3.1)
            b.roll += 1.2 * bump(t, 1.1, 1.7, 1.9, 2.5) - 1.2 * bump(t, 1.9, 2.5, 2.7, 3.3)
        rows = {"*": [(0, 0), (.3, 0), (3.2, 1), (T, 1)], **{k: [(0, 0), (.3, 0), (2.0, 1), (T, 1)] for k in ("neck", "head")}}
        return self.goes("bed_wake", T, SLEEP, REST, rows, legs, live, lambda t: (1 - smooth(t, .5, 1.1) + .8 * bump(t, 2.6, 2.8, 2.9, 3.3), 1 - smooth(t, .75, 1.4) + .8 * bump(t, 2.6, 2.8, 2.9, 3.3)), moments=[dict(kind="exhale", at=1.0, strength=.6)],
                         first=self.sleep().frames[0], last=self.rest().frames[0], head=[(0, 1), (.35, 1), (1.9, .12), (2.4, 0), (T, 0)], curl=lambda t: 1 - .5 * smooth(t, 1.2, 3.8), lifts={k: home.clear(*q, .085 if k in ("lf", "rf") else .06) for k, q in go.items()})

    def up(self, T=3.6, name="bed_up"):
        q = T / 3.6
        go = dict(lf=(.35, 1.25), rf=(1.35, 2.2), lh=(1.2, 2.1), rh=(1.9, 2.8))
        legs = {k: (Curve([(0, 1), (a * q, 1), (b * q, 0), (T, 0)]), NO) for k, (a, b) in go.items()}

        def live(t, b):
            t = t / q
            b.pitch += 3.0 * bump(t, .5, 1.4, 1.7, 2.6) - .8 * bump(t, 2.2, 2.7, 2.8, 3.3)
            b.roll += 3.2 * bump(t, .0, .55, .95, 1.6) - 3.4 * bump(t, 1.0, 1.65, 2.0, 2.8)
            b.neck += 6 * bump(t, .1, .9, 1.6, 2.8)
        rows = {"*": [(0, 0), (.3 * q, 0), (2.7 * q, 1), (T, 1)], "y": [(0, 0), (.5 * q, 0), (1.35 * q, .28), (2.7 * q, 1.02), (3.1 * q, 1), (T, 1)]}
        return self.goes(name, T, REST, self.stand, rows, legs, live, None, moments=[dict(kind="grunt", at=round(.6 * q, 2), strength=.35), dict(kind="exhale", at=round(2.8 * q, 2), strength=.4)], first=self.rest().frames[0], last=self.was, lifts={k: home.clear(a * q, b * q, .13) for k, (a, b) in go.items()}, holds=home.stays({k: (a * q, b * q) for k, (a, b) in go.items()}, T, False), curl=lambda t: .5 * (1 - smooth(t, .3 * q, 2.4 * q)))

    def heads(self, name, part):
        eats = name == "eat_trough"
        T = {"": 10.0 if eats else 9.0, "_in": 2.8, "_out": 2.8}[part]

        def gape(b, much):
            b.jaw += much
            b.head += 1.0 * much

        def live(t, b, much):
            b.breath += 1.0 * math.sin(TAU * t / (T / 2 if not part else T))
            lids = 0.0
            if part == "_in":
                gape(b, 5 * bump(t, 1.8, 2.3, 2.4, 2.8))
            elif not part and eats:
                for a, side in ((.3, 1), (5.3, -1)):
                    gape(b, 20 * bump(t, a, a + .5, a + .6, a + .85))
                    pull = bump(t, a + .85, a + 1.05, a + 1.15, a + 1.5)
                    b.neck += 7 * bump(t, a + .7, a + 1.5, a + 3.4, a + 4.6) + 3 * pull                    # it lifts its head out and chews
                    b.head += 9 * bump(t, a + .7, a + 1.5, a + 3.4, a + 4.6)
                    b.head_yaw += 6 * side * pull
                    b.head_roll -= 5 * side * pull
                    for i in range(4):
                        k = a + 1.6 + .55 * i
                        b.jaw += (9 - 1.2 * i) * bump(t, k, k + .2, k + .26, k + .5)
                        b.jaw_yaw += (1.6 if i % 2 else -1.6) * bump(t, k, k + .2, k + .3, k + .5)
                    lids = max(lids, bump(t, a + 1.9, a + 2.1, a + 2.2, a + 2.6))
            elif not part:                                                                 # beak in the water, the throat pumps; then up with it, and it runs down
                sips = bump(t, .3, .9, 4.6, 5.2)
                gape(b, 4.5 * sips * (.6 + .4 * math.sin(TAU * t / .9)))
                up = bump(t, 5.2, 6.3, 7.6, 8.8)
                b.neck += 9 * up
                b.head += 14 * up
                for a in (6.2, 6.8, 7.4):
                    g = bump(t, a, a + .14, a + .20, a + .45)
                    b.neck += 1.4 * g
                    b.head -= 2.0 * g
                    b.jaw += 2.2 * g
                lids = max(bump(t, 2.6, 2.8, 2.9, 3.3), .8 * bump(t, 6.2, 6.6, 7.6, 8.1))
            LIDS.shut(b, lids, lids)
        c = home.bows(self.rig, name, part, self.drinks[name], self.stand, self.feet, T, live, dict(lf=.10, rf=-.06) if name == "drink_low" else dict(rf=.06, lf=-.05),
                      moments=[dict(kind="exhale", at=round(T * .8, 2), strength=.3)] + ([dict(kind="graze_pull", at=a, strength=.6) for a in (1.3, 6.3)] if eats and not part else []))
        if part:
            loop = self.heads(name, "").frames[0]
            c = joined(self.rig, c, *((self.was, loop) if part == "_in" else (loop, self.was)), over=.9)
        return c

    def clips(self):
        return dict(bed_down=self.down, bed_rest=self.rest, bed_drop=self.drop, bed_sleep=self.sleep, bed_wake=self.wake, bed_up=self.up, bed_up_quick=lambda: self.up(2.2, "bed_up_quick")) | {n + p: (lambda n=n, p=p: self.heads(n, p)) for n in self.ahead for p in ("_in", "", "_out")}


def one(a):
    model, name, was = a
    rig = make.rig_of("turtle")
    c = House(rig, was, home.skins(model, rig)).clips()[name]()
    c.name, c.gait = name, None
    return c


def build(model, names=None, jobs=5):
    from concurrent.futures import ProcessPoolExecutor
    rig = make.rig_of("turtle")
    was = standing.idle(rig).frames[0]
    h = House(rig, was)
    names = names or list(h.clips())
    with ProcessPoolExecutor(jobs) as ex:
        return rig, h, dict(zip(names, ex.map(one, [(model, n, was) for n in names])))


if __name__ == "__main__":
    to = ROOT / "models/mounts/turtle"
    rig, h, built = build(sys.argv[1] if len(sys.argv) > 1 else str(to / "turtle_bare.glb"))
    print("the trough's middle, and the water at its feet, ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write("turtle", rig, built, to / "turtle-care-clips.glb", "art/turtle/at_home.py")
