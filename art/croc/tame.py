# SPDX-License-Identifier: MIT
"""How the crocodile is won: raw meat at the water's edge, and then it tries to roll whoever is on its back off, three times.

  meat_in           it snaps the meat sideways off the ground and goes down on its belly with it
  meat              goes round: it lies there with its head up and throws the meat about in its jaws, jerk by jerk; it never chews. That is the time to get on its back
  meat_out          nobody came: it swallows with its head high up, and gets up
  buck_in           somebody is up there: it lets the meat drop, hisses round at them and shoves itself backwards into the water
  buck_set          goes round, under water: it waits, tense, for its next try
  buck_left         it bends towards one side, that is the sign, and goes round that way once, whoever is on it with it. buck_right the other way
  buck_left_held    the same until SPLIT; then somebody leans against it: it hangs there, straining, and tips back
  buck_won          one more half-hearted try; it lets its air go, sinks a little, and comes up

After a film of a big saltwater crocodile with meat at the edge of its pond: head up by 25 to 35 degrees, every 0.6 to 1.5 s the jaws fly open for 0.2 s and snap shut in 0.1, to swallow the head goes to
45 degrees and the throat pumps; its eyes go shut with every bite. Then it slid backwards into the water."""
import copy
import functools
import math

import numpy as np

from kit import clips as kit_clips, standing
from kit.act import Curve
from kit.clip import act_clip
from kit.drawn import Drawn, over
from kit.follow import Style, blend_moves
from kit.gait import FPS, TAU
from kit.lids import Lids
from kit.space import Rz, bump, smooth
from kit.standing import alive, home, keys

LIDS = Lids([0, -.05, 1], up=-10, low=68, sinks=.008)         # a crocodile shuts its eyes from below
PROPPED = {"fore": [[.78, -.52, .34], [.72, -.66, .20], [.36, -.86, .36], [.34, -.03, .94, -50]], "hind": [[.90, -.24, .42], [.70, -.46, -.62], [.62, -.30, .78], [.50, -.03, .86, -72]]}
LIES = dict(y=-.215, pitch=4.5, chest=3.0, neck=13.0, head=11.0, tail=-7.0)
FRONT = 11.5                                                   # and in front, while it still hangs in the front teeth
HOLDS = 15.0                                                   # degrees the jaws stand open round the meat
SPLIT = .75
AXIS = [0, .62]


def joined(rig, clip, first=None, last=None, over=.45):
    """The tail swings after the animal, so where it is at the end of a clip nobody has said. Here it goes over, link by link, from the picture `first` and into the picture `last`, those of the clips before and after it."""
    tail, n = [b[0] for c in rig.chains if c.name == "tail" for b in c.bends], len(clip.frames)
    for i, f in enumerate(clip.frames):
        for to, t in ((first, i / FPS), (last, (n - 1 - i) / FPS)):
            w = 1 - smooth(t, 0, over)
            if to is None or not w:
                continue
            go, at = f["pelvis"] @ np.linalg.inv(to["pelvis"]), None
            for j in tail:
                M = blend_moves(f[j], go @ to[j], w)
                p = rig.p[j]
                at = M[:3, :3] @ p + M[:3, 3] if at is None else on[:3, :3] @ p + on[:3, 3]
                M[:3, 3] = at - M[:3, :3] @ p
                f[j] = on = M
    return clip


@functools.cache
def begins(rig, name):
    """The first picture of a clip that goes round."""
    return copy.deepcopy(dict(idle=lambda: standing.idle(rig), meat=lambda: meat(rig), tread=lambda: kit_clips.of(rig)["tread"]())[name]().frames[0])


def tosses(t, at, wide=38.0):
    """What a throw of the head adds: the upper head flies up, the jaws open and are shut again before one has seen it."""
    out = dict.fromkeys(("jaw", "head", "neck", "chest", "pitch", "y"), 0.0)
    for a, k in at:
        go = bump(t, a - .11, a, a + .06, a + .16)
        snap = bump(t, a + .08, a + .18, a + .22, a + .50)
        for f, v in dict(jaw=(wide - HOLDS) * k * go - 4 * k * snap, head=11 * k * go - 5 * k * snap, neck=5 * k * go - 2.5 * k * snap, chest=1.5 * k * go, pitch=.8 * k * go - .5 * k * snap, y=-.008 * k * snap).items():
            out[f] += v
    return out


def add(b, more):
    for k, v in more.items():
        setattr(b, k, getattr(b, k) + v)


def squeezed(t, at):
    return max([bump(t, a + .02, a + .13, a + .24, a + .48) for a, _ in at], default=0.0)


def on_land(rig, name, T, down, table, at=(), lids=None, loop=False, extra=None, moments=(), feet=None):
    """down: keys of 0 standing to 1 lying at its meat."""
    d = Curve(down, .03)
    live = alive(rig, max(T, 4.0), T / 2 if loop else 4.0, .6, 91, lambda t: .3)

    def lives(t, b):
        live(t, b)
        w = d(t)
        add(b, {k: v * w for k, v in LIES.items()})
        add(b, tosses(t, at))
        x = max(squeezed(t, at), lids(t) if lids else 0.0)
        LIDS.shut(b, x)
        if extra:
            extra(t, b)
    drawn = {k: (d, PROPPED[q.row]) for k, q in rig.legs.items()}
    return act_clip(rig, name, Drawn(rig, T, keys(rig, table), feet or home(rig), lives, drawn, soft=.025), loop, Style(), moments=list(moments))


def meat_in(rig, name="meat_in", T=1.60):
    """The lower jaw comes down behind the meat, pushes in under it, the front teeth close on it and lift it; the throw at 1.06 tosses it back to where it is chewed."""
    BITE = .56
    table = dict(z=[(0, 0), (.22, -.10), (.46, .22), (BITE, .40), (.66, .38), (1.0, .06), (T, 0)], y=[(0, 0), (.24, -.03), (.50, -.12), (.75, -.07), (T, 0)], pitch=[(0, 0), (.22, 2), (.50, -2.5), (.80, 0), (T, 0)],
                 neck=[(0, 0), (.22, 4), (.46, -7.0), (.56, -7.2), (.95, 3), (T, 0)], head=[(0, 0), (.24, 7), (.42, 13), (.53, 3), (.62, 2), (.95, 4), (T, 0)],
                 head_roll=[(0, 0), (.22, 0), (.46, 26), (.58, 24), (.95, 4), (T, 0)], neck_roll=[(0, 0), (.24, 0), (.48, 10), (.60, 9), (1.0, 0), (T, 0)], neck_yaw=[(0, 0), (.26, -6), (.50, 5), (.80, -4), (T, 0)],
                 jaw=[(0, 0), (.20, 2), (.42, 27), (.49, 23), (BITE + .02, FRONT), (.94, FRONT), (1.12, HOLDS), (T, HOLDS)], tail_yaw=[(0, 0), (.30, 10), (.62, -14), (1.1, 5), (T, 0)])
    return on_land(rig, name, T, [(0, 0), (.62, .08), (1.18, 1.03), (T, 1)], table, [(1.06, .9)], lambda t: bump(t, .44, .54, .60, .80),
                   moments=[dict(kind="takeoff", at=.20, strength=.4), dict(kind="hit", at=BITE, strength=.8), dict(kind="bodyfall", at=1.14, strength=.6), dict(kind="hit", at=1.19, strength=.6)])


BITES = ((.45, 1.0), (1.35, .85), (2.85, 1.0))


def meat(rig, name="meat", T=4.2):
    """Three throws; between the second and the third a look at whoever brought it."""
    look = [(0, 0), (1.72, 0), (2.02, 1), (2.45, 1), (2.75, 0), (T, 0)]
    table = dict(jaw=[(0, HOLDS), (T, HOLDS)], neck_yaw=[(t, 9 * v) for t, v in look], head_yaw=[(t, 7 * v) for t, v in look], head_roll=[(0, 2), (1.35, -5), (2.85, 6), (T, 2)])

    def extra(t, b):
        for e in ("eye_l_yaw", "eye_r_yaw"):
            if e in b.FIELDS:
                setattr(b, e, getattr(b, e) + 9 * bump(t, 1.66, 1.80, 2.45, 2.70))
    return on_land(rig, name, T, [(0, 1), (T, 1)], table, BITES, None, True, extra, moments=[*[dict(kind="hit", at=round(a + .13, 3), strength=.7 * k) for a, k in BITES], dict(kind="exhale", at=3.6, strength=.4)])


GULPS = (.78, 1.08, 1.42)


def meat_out(rig, name="meat_out", T=3.0):
    up = [(0, 0), (.12, 0), (.52, 1), (1.55, 1), (2.05, 0), (T, 0)]
    table = dict(head=[(t, 3 * v) for t, v in up], neck=[(t, 5 * v) for t, v in up], chest=[(t, 1 * v) for t, v in up], jaw=[(0, HOLDS), (.10, HOLDS), (.24, 33), (.40, 30), (.54, 3), (.80, 1), (1.6, 0), (1.95, 7), (2.4, 0), (T, 0)],
                 pitch=[(0, 0), (1.9, 0), (2.25, 2), (2.6, -.4), (T, 0)], roll=[(0, 0), (1.9, 0), (2.25, -1.5), (T, 0)])

    def extra(t, b):
        g = sum(bump(t, a, a + .10, a + .14, a + .30) for a in GULPS)
        b.neck += 3.0 * g
        b.head -= 4.0 * g
        b.jaw += 3.0 * g
        b.breath += .8 * g
    return on_land(rig, name, T, [(0, 1), (1.85, 1), (2.55, -.03), (T, 0)], table, (), lambda t: bump(t, .46, .56, 1.50, 1.75), extra=extra, moments=[dict(kind="hit", at=.54, strength=.8), dict(kind="grunt", at=GULPS[0], strength=.5), dict(kind="exhale", at=1.95, strength=.6)])


def in_water(rig, name, T, table, legs=((0, 1),), turned=None, loop=False, extra=None, lids=None, moments=(), held=("tail",)):
    w = rig.animal["water"]
    c = Curve([*legs, (T, legs[-1][1])], .02)

    def lives(t, b):
        if lids:
            LIDS.shut(b, lids(t))
        if extra:
            extra(t, b)
    a = Drawn(rig, T, keys(rig, table), None, lives, {k: (c, w["holds"]["laid"][q.row], w["holds"]["hung"][q.row]) for k, q in rig.legs.items()}, floor=False, soft=.02)
    spins = lambda t: np.eye(4)
    if turned:
        def spins(t):
            M, m = np.eye(4), np.array([*AXIS, 0.0])
            M[:3, :3] = Rz(turned(t))
            M[:3, 3] = m - M[:3, :3] @ m
            return M
        pose = a.pose

        def rolled(t):
            out, fr, info = pose(t)
            M = spins(t)
            return {j: M @ m for j, m in out.items()}, fr, info
        a.pose = rolled
    q = act_clip(rig, name, a, loop, Style(water=w["floats"], held=held), moments=list(moments))
    if turned:
        q.spun = [spins(i / FPS) for i in range(len(q.frames))]
    return q


def sculls(b, t, T, much=1.0):
    """The tail works slowly from side to side, the swing runs down it."""
    b.turns = {f"tail_{i:03d}": much * (1.4 + .30 * i) * math.sin(TAU * (t / T - .045 * i)) for i in range(1, 17)}
    b.loin_yaw += 3.0 * much * math.sin(TAU * (t / T + .08))
    b.neck_yaw -= 2.0 * much * math.sin(TAU * (t / T + .02))


TENSE = dict(jaw=3.0, neck=2.0, head=2.0)
S = 1.2                                                        # seconds of one stroke of its tail while it waits; every try begins and ends at the same place of it


def buck_set(rig, name="buck_set", T=2 * S):
    def extra(t, b):
        sculls(b, t, S)
        add(b, TENSE)
        for a, s in ((.55, 1), (1.65, -1)):                    # it feels where they sit
            b.head_yaw += 6 * s * bump(t, a, a + .08, a + .22, a + .50)
            b.head_roll -= 5 * s * bump(t, a, a + .10, a + .25, a + .55)
    return in_water(rig, name, T, {}, loop=True, extra=extra, moments=[dict(kind="exhale", at=1.0, strength=.3)])


OVER = [(0, 0), (.20, 0), (.46, 9), (SPLIT, -22), (.82, -39), (1.30, -205), (1.72, -340), (1.98, -367), (2.25, -358), (2.4, -360)]
HELD = [(0, 0), (.20, 0), (.46, 9), (SPLIT, -22), (.82, -39), (1.06, -73), (1.26, -69), (1.52, -76), (1.92, 11), (2.18, -4), (2.4, 0)]


def buck(rig, name):
    """To its left; the other one is its mirror image."""
    s, held, T = (1 if "left" in name else -1), name.endswith("_held"), 2 * S
    turn = Curve([(t, v * s) for t, v in (HELD if held else OVER)])
    end = 1.62 if held else 1.70
    bent = [(0, 0), (.16, 0), (.50, 1.0), (SPLIT, 1.0), (.82, 1.0), (1.25, .95), (end, .8), (2.05, -.12), (2.25, 0), (T, 0)]
    lead = [(0, 0), (.18, 0), (.40, .25), (SPLIT, 1.0), (.82, 1.0), (1.2, .45), (end, .2), (1.95, -.35), (2.25, 0), (T, 0)]
    k = lambda way, much, by=0.0: [(t if t in (0, T) else min(t + by, T - .02 * (len(way) - i)), v * much * s) for i, (t, v) in enumerate(way)]
    table = dict(neck_yaw=k(bent, 24), head_yaw=k(bent, 14), chest_yaw=k(bent, 8, .04), loin_yaw=k(bent, -10, .05), tail_yaw=k(bent, -66, .08), head_roll=k(lead, -26), neck_roll=k(lead, -22, .03), chest_roll=k(lead, -5, .05),
                 neck=[(0, 0), (.3, 4), (.7, -3), (1.6, -2), (2.1, 2), (T, 0)], jaw=[(0, 0), (.30, 5), (.62, 0), (SPLIT, 0), (.82, 0), *([(1.2, 9), (1.55, 11), (1.85, 2)] if held else [(1.5, 0), (1.95, 4)]), (T, 0)])

    def extra(t, b):
        sculls(b, t, S, 1 - bump(t, .05, .45, 1.8, T - .1))
        add(b, TENSE)
        if held:                                               # it hangs on its side and strains
            q = bump(t, 1.0, 1.12, 1.48, 1.62) * math.sin(TAU * 11 * t)
            b.head_roll += 2.6 * q
            b.neck_yaw += 1.4 * q
            b.tail_yaw += 3.0 * q
    marks = [dict(kind="grunt", at=.24, strength=.6), dict(kind="blow", at=.80, strength=.8)] + ([dict(kind="grunt", at=1.15, strength=1.0), dict(kind="exhale", at=1.95, strength=.8)] if held else [dict(kind="blow", at=1.40, strength=1.0), dict(kind="exhale", at=2.0, strength=.7)])
    return in_water(rig, name, T, table, turned=turn, extra=extra, lids=lambda t: bump(t, .45, .60, 1.6, 2.0), moments=marks)


PUSHED = {"fore": [[.70, -.46, .55], [.52, -.52, .68], [.32, -.62, .72], [.34, -.03, .94, -50]], "hind": [[.84, -.20, .50], [.70, -.62, -.30], [.60, -.34, .72], [.50, -.03, .86, -72]]}


class Shoves(Drawn):
    """Lies on land with its legs bent out, pushes itself off backwards with them, and once it floats lays them along its flanks."""

    def __init__(self, *a, off, floats, laid, **kw):
        super().__init__(*a, **kw)
        self.off, self.floats, self.laid = off, floats, laid

    def pose(self, t):
        out, fr, info = super().pose(t)
        for much, ways, floor in ((self.off, PUSHED, True), (self.floats, self.laid, False)):
            w = min(max(much(t), 0.0), 1.0)
            if not w:
                continue
            for key, leg in self.rig.legs.items():
                stood, body = [out[p[0]][:3, :3].copy() for p in leg.parts], fr[leg.carries]
                M = out[leg.parts[0][0]]
                S = M[:3, :3] @ self.rig.p[leg.parts[0][0]] + M[:3, 3]
                info[key] = leg.aimed(out, S, body, [[q[0] * leg.side, *q[1:]] for q in ways[leg.row]])
                R = [over(q, out[p[0]][:3, :3], w, body[:3, :3]) for q, p in zip(stood, leg.parts)]
                skin, self.skin = self.skin, self.skin if floor else None
                self.lay(out, leg, S, R, 1.0)
                self.skin = skin
        return out, fr, info


def passing(rig, ashore, afloat, w):
    """The two clips differ only in what swings after the animal: over from the one to the other, the tail link by link."""
    tail = [b[0] for c in rig.chains if c.name == "tail" for b in c.bends]
    for i, (A, B) in enumerate(zip(ashore.frames, afloat.frames)):
        k, at = w(i / FPS), None
        for j in A:
            if j not in tail and np.abs(A[j] - B[j]).max() > 1e-9:
                A[j] = blend_moves(A[j], B[j], k)
        for j in tail:
            M = blend_moves(A[j], B[j], k)
            p = rig.p[j]
            at = M[:3, :3] @ p + M[:3, 3] if at is None else at @ [*p, 1]
            M[:3, 3] = at - M[:3, :3] @ p
            A[j], at = M, M[:3]
    return ashore


def buck_in(rig, name="buck_in", T=2.0):
    """On land until 0.55; from there until 1.55 it slides backwards, 3 m, down into the water."""
    w = rig.animal["water"]
    g, still = Curve([(0, 1), (.50, 1), (1.25, 0), (T, 0)], .03), alive(rig, 4.0, 4.0, .6, 91, lambda t: .3)
    table = dict(jaw=[(0, HOLDS), (.10, HOLDS), (.24, 40), (.62, 37), (.90, 12), (1.3, 0), (T, 0)], neck_yaw=[(0, 0), (.08, 0), (.34, 34), (.60, 32), (.98, -8), (1.4, 0), (T, 0)], head_yaw=[(0, 0), (.06, 0), (.28, 26), (.58, 24), (.95, -5), (1.4, 0), (T, 0)],
                 chest_yaw=[(0, 0), (.10, 0), (.38, 9), (.62, 8), (1.0, 0), (T, 0)], neck=[(0, 0), (.10, 3), (.32, 7), (.66, 3), (1.0, -8), (1.5, 0), (T, 0)], head=[(0, 0), (.12, 4), (.34, 5), (.8, 0), (T, 0)], head_roll=[(0, 2), (.32, -14), (.60, -10), (.95, 0), (T, 0)],
                 pitch=[(0, 0), (.45, 1.5), (.66, 5), (1.05, 9), (1.5, 2), (T, 0)], y=[(0, 0), (.45, .01), (.62, .07), (.95, .04), (T, 0)], z=[(0, 0), (.44, .08), (.70, -.10), (1.2, .04), (T, 0)],
                 roll=[(0, 0), (.30, 5), (.62, -3), (1.0, 2), (T, 0)], tail_yaw=[(0, 0), (.14, 0), (.42, -34), (.75, 30), (1.15, -22), (1.6, 6), (T, 0)], loin_yaw=[(0, 0), (.20, 0), (.46, -8), (.78, 8), (1.2, -5), (T, 0)])

    def lives(t, b):
        was = {f: getattr(b, f) for f in b.FIELDS}
        still(t, b)
        for f, v in was.items():
            setattr(b, f, v + (getattr(b, f) - v) * g(t))
        add(b, {k: v * g(t) for k, v in LIES.items()})
        add(b, {k: v * (1 - g(t)) for k, v in TENSE.items()})
        LIDS.shut(b, bump(t, .95, 1.1, 1.3, 1.5))
        sculls(b, t - T, S, smooth(t, 1.2, T))
    one = Curve([(0, 1), (T, 1)])
    a = Shoves(rig, T, keys(rig, table), home(rig), lives, {k: (one, PROPPED[q.row]) for k, q in rig.legs.items()}, soft=.02, off=Curve([(0, 0), (.46, 0), (.70, 1), (T, 1)], .02), floats=Curve([(0, 0), (.72, 0), (1.35, 1), (T, 1)], .02), laid=w["holds"]["laid"])
    marks = [dict(kind="exhale", at=.16, strength=1.0), dict(kind="grunt", at=.24, strength=1.0), dict(kind="takeoff", at=.58, strength=.8), dict(kind="blow", at=1.20, strength=1.0)]
    return passing(rig, act_clip(rig, name, a, False, Style(), moments=marks), act_clip(rig, name, a, False, Style(water=w["floats"], held=("tail",))), lambda t: smooth(t, .55, 1.15))


def buck_won(rig, name="buck_won", T=4.2):
    turn = Curve([(0, 0), (.25, 0), (.55, -16), (.80, -13), (1.15, 5), (1.6, 0), (T, 0)])
    out = lambda t: smooth(t, 2.2, 3.4)
    table = dict(neck_yaw=[(0, 0), (.20, 0), (.50, 14), (.85, 6), (1.3, 0), (T, 0)], tail_yaw=[(0, 0), (.25, 0), (.60, -28), (1.2, 4), (1.8, 0), (T, 0)], jaw=[(0, 0), (.9, 0), (1.15, 15), (1.7, 9), (2.3, 0), (T, 0)],
                 neck=[(0, 0), (1.0, 0), (1.7, -13), (2.2, -11), (3.0, 7), (3.5, 1), (T, 0)], head=[(0, 0), (1.0, 0), (1.7, -5), (2.3, 3), (3.0, 6), (3.6, 0), (T, 0)], y=[(0, 0), (1.0, 0), (1.9, -.16), (2.3, -.14), (3.2, .03), (3.7, -.005), (T, 0)],
                 pitch=[(0, 0), (1.2, 0), (1.9, -3), (2.8, 5), (3.5, 0), (T, 0)], tail=[(0, 0), (1.2, 0), (1.9, -8), (3.0, 3), (T, 0)])

    def extra(t, b):
        sculls(b, t, S, (1 - smooth(t, .3, 1.0)) + .35 * smooth(t, 2.4, 3.2) * (1 - smooth(t, 3.7, T)))
        add(b, {k: v * (1 - smooth(t, .8, 1.6)) for k, v in TENSE.items()})
        b.breath -= 1.2 * bump(t, 1.0, 1.3, 1.9, 2.6)
    return in_water(rig, name, T, table, [(0, 1), (1.0, 1), (1.9, .35), (3.2, 0)], turned=turn, extra=extra, lids=lambda t: max(.55 * bump(t, .9, 1.4, 2.0, 2.5), bump(t, 3.45, 3.60, 3.68, 3.95)), held=(),
                    moments=[dict(kind="grunt", at=.35, strength=.4), dict(kind="exhale", at=1.10, strength=1.0), dict(kind="exhale", at=2.95, strength=.9)])


def clips(rig):
    ends = dict(meat_in=("idle", "meat"), meat_out=("meat", "idle"), buck_in=("meat", None), buck_won=(None, "tread"))
    get = lambda n: begins(rig, n) if n else None  # noqa: E731

    def one(n, f):
        c = f(rig, n)
        return joined(rig, c, *map(get, ends[n])) if n in ends else c
    out = {n: functools.partial(one, n, f) for n, f in dict(meat_in=meat_in, meat=meat, meat_out=meat_out, buck_in=buck_in, buck_set=buck_set, buck_won=buck_won).items()}
    return out | {n: functools.partial(buck, rig, n) for n in ("buck_left", "buck_right", "buck_left_held", "buck_right_held")}
