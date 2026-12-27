# SPDX-License-Identifier: MIT
"""What a horse in a wild herd does when nobody sits on it. All but the two loops begin and end as it stands (idle), so they follow each other in any order.

  graze_wide     13.2 s   the other foreleg ahead, the muzzle goes along an arc from side to side; a hind leg rests
  graze_lift     15.6 s   crops, lifts the head half-way and looks about while it chews, goes down again on the other side, stamps at a fly
  walk_low       loop     goes on step by step with the muzzle over the grass, 1.0 m/s
  uneasy         loop     tall, ears on whatever it is, weight back; nods to see it better, picks up a hoof, blows
  uneasy_left    3.2 s    a quick step aside to its left, the head stays on what comes from the right (and uneasy_right)
  startle        1.3 s    a flinch, down on the haunches, and off: ends in the first instant of `canter`
  startle_left   1.3 s    the same, thrown round to the left by TURN degrees on the hind legs (and startle_right: ends in `canter_off`)
  shake          2.7 s    legs apart, neck low: the shake runs from the ears down the neck and through the trunk to the tail

With idle_graze (10 s) there are three ways to graze, of three lengths: a herd that starts together is out of step after the first one.

The step aside and the startles go somewhere: the hooves are planted for a horse that moves as `aside` and `bolt` say, and the game has to move it so."""
import math

import numpy as np

import follow
import rig as R
from act import KEYS, Act, Curve
from kit import gait as gaits
from rig import bump, smooth

TAU = 2 * math.pi
NAMES = ("graze_wide", "graze_lift", "walk_low", "uneasy", "uneasy_left", "uneasy_right", "startle", "startle_left", "startle_right", "shake")


# ------------------------------------------------------------------------------------------------------------------------------- hooves that stay behind
def goes(rig, cl, a, way, steps, left=None):
    """Plants the hooves of `a` for a horse that moves: way(t) = (left, ahead, turn) since the start, steps = {leg: ((up, down, middle, height), ...)}. A hoof stands where its place under the horse
    is at the time `middle` (the middle of its stand) and stays there on the ground until it is lifted again; from left[leg] on it is in the air for good."""
    def under(k, w, at):
        """The place that hoof k has when the horse is at way(at), seen from a horse at w."""
        x, z, turn = way(at)
        p = R.Ry(turn) @ (rig.legs[k].T + [0, 0, cl.HOME[k]["z"]]) + [x, 0, z]
        q = R.Ry(-w[2]) @ (p - [w[0], 0, w[1]]) - rig.legs[k].T
        return np.array([q[0], q[2], turn - w[2]])

    def path(k, t):
        mids = [0.0, *[s[2] for s in steps[k]]]
        if left and t > left[k]:                            # and trails after the horse for a moment
            t = left[k] + TRAILS * (1 - math.exp((left[k] - t) / TRAILS))
        w = way(t)
        for i, (up, down, _, _) in enumerate(steps[k]):
            if t < up:
                return under(k, w, mids[i])
            if t < down:                                   # in the air it belongs to the horse, not to the ground
                s = R.smooth((t - up) / (down - up))
                return under(k, way(up), mids[i]) * (1 - s) + under(k, way(down), mids[i + 1]) * s
        return under(k, w, mids[-1])
    for k in KEYS:
        ch = {}
        for up, down, _, high in steps.get(k, ()):
            for n, keys in cl.step(k, up, down, high=high).items():
                if n != "z":
                    ch.setdefault(n, []).extend(keys)
        if left:                                            # the last push: the heel comes up, then the hoof
            ch["pitch"] += [(left[k] - .12, 0), (left[k], 30), (left[k] + .10, 46)]
            ch["y"] += [(left[k], 0), (left[k] + .12, .13)]
        for n, keys in ch.items():
            keys = sorted(keys)
            a.feet[k][n] = Curve([q for i, q in enumerate(keys) if not i or q[0] > keys[i - 1][0] + 1e-6], .03 if n in ("load", "r") else 0.0)
        if k in steps:
            for i, n in enumerate(("x", "z", "yaw")):
                a.feet[k][n] = lambda t, k=k, i=i: float(path(k, t)[i])


TRAILS = .06                                                  # seconds
ASIDE, FROM, TILL = .34, .14, .78                             # the step aside: metres to its left, and the seconds in which the horse goes there


def aside(t):
    return ASIDE * smooth(t, FROM, TILL), 0.0, 0.0


TURN, HIPS = 150.0, -.62                                      # the startle: degrees it is thrown round, and the point it turns about: between the hind hooves, behind the middle of the horse
ROUND, OFF, PUSH = (.13, .86), .50, 6.0                       # seconds in which it turns; from when it goes ahead, and how fast it gains speed (m/s in a second)
BOLT = 1.30                                                   # its length: it leaves with PUSH * (BOLT - OFF) = 4.8 m/s


def bolt(share):
    """Its way for a turn of share * TURN degrees (left, ahead, turn), as a table over the frames."""
    n, dt = 400, BOLT / 400
    x = z = 0.0
    rows = []
    for i in range(n + 1):
        t = i * dt
        turn = share * TURN * smooth(t, *ROUND)
        s, c = math.sin(math.radians(turn)), math.cos(math.radians(turn))
        rows.append((x - HIPS * s, z + HIPS - HIPS * c, turn))
        v = PUSH * max(0.0, t + dt / 2 - OFF)
        x, z = x + v * s * dt, z + v * c * dt
    rows = np.array(rows)
    at = np.linspace(0, BOLT, n + 1)
    return lambda t: tuple(float(np.interp(t, at, rows[:, i])) for i in range(3))


# ------------------------------------------------------------------------------------------------------------------------------------------- grazing
LOW = dict(neck=-137, head=60, crest=-45, chest=-22, pitch=-6, y=-.12, z=.05, loin=3)      # the muzzle in the grass (idle_graze)
HALF = dict(neck=-66, head=38, crest=-26, chest=-13, pitch=-3.5, y=-.100, z=.035, loin=2)       # the head half-way up


def split(cl, ahead, a, b, c, d, by=(.42, -.29)):
    """The forelegs one before the other, so that the muzzle gets down: `ahead` steps out in a..b, the other one just before; both go back in c..d."""
    other = "rf" if ahead == "lf" else "lf"
    k = cl.HOME[other]["z"]
    back = dict(z=[(0, k), (a - .35, k), (a + .05, k + by[1]), (d - .05, k + by[1]), (d + .42, k)], y=[(a - .35, 0), (a - .17, .07), (a + .05, 0), (d - .05, 0), (d + .16, .08), (d + .42, 0)],
                pitch=[(a - .45, 0), (a - .25, 26), (a + .05, 0), (d - .10, 0), (d + .10, 30), (d + .38, 0)], r=[(a - .40, 0), (a - .15, 1.6), (a + .05, 0), (d - .10, 0), (d + .15, 1.6), (d + .42, 0)],
                blade=[(a - .35, 0), (a + .05, -8), (d - .05, -8), (d + .42, 0)])
    return {ahead: {**cl.step(ahead, a, b, by[0], back=(c, d)), "blade": [(a, 0), (b, 9), (c, 9), (d, 0)]}, other: back}


def lows(at, T, **more):
    """Trunk keys for a head that goes down and up: at = ((seconds, 0 up | 1 down | 2 half), ...)."""
    out = {}
    for k in {*LOW, *more}:
        rest = -2 if k == "neck" else 0
        out[k] = [(0, rest), *[(t, (rest, LOW.get(k, 0), HALF.get(k, 0))[int(h)]) for t, h in at], *([(T, rest)] if at[-1][0] < T else [])]
        if k in more:
            out[k] = more[k]
    return out


def crops(T, *at):
    """The short tug with which it tears the grass off: nose in, and a jerk back."""
    keys = []
    for t in at:
        keys += [(t, 0), (t + .13, 7.5), (t + .42, 0)]
    return Curve([(0, 0), *keys, (T, 0)], .03)


def wide(rig, cl):
    T = 13.2
    PULLS = (2.75, 3.75, 5.15, 6.35, 7.25, 8.75, 9.75)
    pull = crops(T, *PULLS)
    away = sum(([(a, 0), (a + .55, 0), (a + .85, 4.5), (a + .95, 0)] for a in (2.9, 5.45, 7.45)), [])      # between two mouthfuls the muzzle comes up a hand's breadth and goes on
    up = Curve([(0, 0), *away, (T, 0)], .06)

    def live(t, b):
        b.y += cl.STAND
        cl.breathe(b, math.sin(TAU * t / 4.4), .8)
        cl.ears(b, t, T, 132, 0, 16, ((3.1, "r"), (4.9, "l"), (7.9, "r"), (8.2, "r")))
        low = bump(t, 1.6, 2.2, 10.2, 10.6)
        b.jaw += low * 6 * max(0.0, math.sin(TAU * t / .60)) + 4.5 * bump(t, 11.3, 11.7, 12.6, 13.0) * max(0.0, math.sin(TAU * t / .55))
        b.head_yaw += low * 2.0 * math.sin(TAU * t / 1.20)
        b.neck += .35 * pull(t) + up(t)
        b.head -= pull(t) + .5 * up(t)
    keys = lows(((.25, 0), (2.2, 1), (10.3, 1), (12.0, 0)), T, neck=[(0, -2), (.3, 1), (2.2, -137), (4.0, -134), (6.0, -138), (8.2, -135), (10.3, -137), (12.0, -2), (T, -2)],
                neck_yaw=[(0, 0), (2.2, 4), (3.5, 0), (5.0, 9), (6.7, 16), (8.6, 25), (10.2, 27), (11.9, 0), (T, 0)], neck_roll=[(0, 0), (2.4, 0), (6.5, -2), (9.5, -4), (11.8, 0), (T, 0)],
                chest_yaw=[(0, 0), (2.4, 0), (6.5, 2), (9.5, 4), (11.8, 0), (T, 0)], x=[(0, .01), (2.2, .012), (4.0, .030), (8.6, .030), (10.4, -.005), (T, .01)],
                roll=[(0, 0), (3.0, 0), (4.2, -.6), (8.4, -.6), (9.4, 0), (T, 0)], loin_roll=[(0, 0), (3.2, 0), (4.3, 4.6), (8.3, 4.8), (9.2, 0), (T, 0)])
    p, z = cl.R_PASTERN("rh"), cl.HOME["rh"]["z"]
    rest = dict(z=[(0, z), (3.4, z), (3.95, z + .15), (8.35, z + .15), (8.9, z), (T, z)], y=[(0, 0), (3.4, 0), (3.62, .05), (3.95, 0), (8.35, 0), (8.62, .06), (8.9, 0)],
                pitch=[(0, 0), (3.3, 0), (3.55, 30), (4.0, 34), (8.35, 34), (8.6, 30), (8.9, 0), (T, 0)], load=[(0, p), (3.35, p), (3.9, p - 20), (8.35, p - 20), (8.86, p - 8), (9.0, p + 6), (9.25, p)])
    a = Act(rig, T, keys, cl.stand(**split(cl, "rf", .65, 1.30, 11.0, 11.6), rh=rest), live)
    return cl.act_clip(rig, "graze_wide", a, False, follow.Style(tail=0, swish=lambda t: 13 * cl.flick(t, 5.6, .9) - 15 * cl.flick(t, 6.05, 1.0) + 9 * cl.flick(t, 9.4, 1.0)),
                       steps=[("lf", .70, .25), ("rf", 1.30, .3), ("rh", 3.95, .2), ("rh", 8.9, .3), ("rf", 11.6, .3), ("lf", 12.02, .25)],
                       moments=[dict(kind="graze_pull", at=round(q + .1, 3), strength=.5) for q in PULLS] + [dict(kind="snort", at=10.4, strength=.4), dict(kind="tail_swish", at=5.8, strength=.4)])


def lifting(rig, cl):
    T = 15.6
    PULLS = (2.55, 3.60, 4.45, 9.65, 10.55, 12.00)
    pull = crops(T, *PULLS)

    def live(t, b):
        b.y += cl.STAND
        cl.breathe(b, math.sin(TAU * t / 5.2), .8)
        looks = bump(t, 5.4, 6.0, 8.2, 8.8)
        cl.ears(b, t, T, 142, -13 * looks, 16 - 20 * looks, ((3.3, "l"), (7.4, "r"), (10.0, "l"), (11.5, "l")))
        low = max(bump(t, 1.4, 2.0, 5.0, 5.3), bump(t, 8.9, 9.3, 12.7, 13.0))
        chews = max(bump(t, 5.5, 5.9, 6.7, 6.9), bump(t, 7.35, 7.6, 8.3, 8.7))      # it stops chewing to listen
        b.jaw += low * 6 * max(0.0, math.sin(TAU * t / .62)) + 5 * max(chews, bump(t, 13.7, 14.1, 15.0, 15.4)) * max(0.0, math.sin(TAU * t / .52))
        b.head_yaw += low * 2.0 * math.sin(TAU * t / 1.24)
        b.head_roll += 1.2 * chews * math.sin(TAU * t / 1.04)
        b.neck += .35 * pull(t)
        b.head -= pull(t)
    keys = lows(((.2, 0), (2.0, 1), (5.0, 1), (6.1, 2), (8.2, 2), (9.35, 1), (12.8, 1), (14.5, 0)), T,
                neck=[(0, -2), (.25, 1), (2.0, -137), (3.5, -134), (5.0, -137), (6.1, -66), (6.9, -60), (7.3, -54), (8.2, -58), (9.35, -138), (11.0, -134), (12.8, -137), (14.5, -2), (T, -2)],
                neck_yaw=[(0, 0), (2.0, -8), (3.4, -5), (5.0, -11), (6.1, 5), (6.7, 9), (7.25, 27), (8.2, 24), (9.35, -17), (11.0, -22), (12.6, -27), (14.4, 0), (T, 0)],
                head_yaw=[(0, 0), (6.2, 0), (6.7, 4), (7.2, 15), (8.2, 11), (9.2, 0), (T, 0)], head_roll=[(0, 0), (6.7, 0), (7.3, -4), (8.2, -4), (9.2, 0), (T, 0)],
                x=[(0, .01), (2.0, -.012), (5.0, .008), (10.2, .010), (10.9, .030), (11.6, .030), (12.3, .008), (T, .01)], roll=[(0, 0), (10.3, 0), (10.8, -.5), (11.5, -.5), (12.1, 0), (T, 0)],
                loin_roll=[(0, 0), (10.3, 0), (10.85, 2.6), (11.35, 2.6), (12.0, 0), (T, 0)])
    p, z = cl.R_PASTERN("rh"), cl.HOME["rh"]["z"]
    fly = dict(z=[(0, z), (10.75, z), (11.0, z + .16), (11.18, z + .10), (11.34, z)], y=[(10.75, 0), (11.0, .20), (11.16, .17), (11.34, 0)], pitch=[(10.65, 0), (10.86, 34), (11.1, 22), (11.32, 0)],
               r=[(10.7, 0), (11.0, 1.8), (11.2, 1.0), (11.34, 0)], load=[(10.6, p), (10.8, p - 15), (11.28, p - 12), (11.42, p + 12), (11.7, p)])
    a = Act(rig, T, keys, cl.stand(**split(cl, "lf", .55, 1.15, 13.65, 14.2), rh=fly), live)
    return cl.act_clip(rig, "graze_lift", a, False, follow.Style(tail=0, swish=lambda t: 15 * cl.flick(t, 10.55, .8) - 20 * cl.flick(t, 10.95, .9) + 8 * cl.flick(t, 3.9, 1.0)),
                       steps=[("rf", .60, .25), ("lf", 1.15, .3), ("rh", 11.34, .7), ("lf", 14.2, .3), ("rf", 14.62, .25)],
                       moments=[dict(kind="graze_pull", at=round(q + .1, 3), strength=.5) for q in PULLS] + [dict(kind="exhale", at=6.3, strength=.35), dict(kind="tail_swish", at=11.0, strength=.6)])


def low_walk(rig, cl):
    """Four strides of 1.5 s: it goes where the grass is, the muzzle swings from side to side a hand above it and dips twice."""
    V, S, N = 1.0, 1.5, 4
    T = S * N
    wave = gaits.wave

    def body(ph, b):
        b.neck += -143 - 2.6 * wave(ph, .33, 2)
        b.head += 65 + 1.4 * wave(ph, .41, 2)
        b.crest += -42
        b.chest += -17
        b.pitch += -2.0
        b.roll += 1.0 * wave(ph, .02)
        b.x += .024 * wave(ph, .36)
        b.yaw += .8 * wave(ph, .02)
        b.loin += 2.5
        b.loin_roll += 4.0 * wave(ph, .20)
        b.loin_yaw += -2.8 * wave(ph, .04)
        b.chest_yaw += 1.4 * wave(ph, .29)
        b.chest_roll += 1.6 * wave(ph, .52)
    d = .655
    F = dict(H=(.295, .345, .315), fold=(1.15, 1.0, .5), curl=26, rise=1.1, blade=(11, -12), load=42, land=20, hike=.012, swing_dx=.012)
    H = dict(H=(.365, .385, .32), curl=28, load=41, land=19, lead=-.08, swing_dx=.02)
    g = gaits.Gait(rig, S, V, {k: gaits.foot(rig, k, on, d, q) for k, on, q in (("lh", 0, H), ("lf", .25, F), ("rh", .5, H), ("rf", .75, F))}, bounce=.26, shape=.55, body=body, drop=.060)
    dip = lambda t: bump(t, .55, .95, 1.75, 2.15) + bump(t, 3.7, 4.1, 5.0, 5.4)
    tear = Curve([(0, 0), *sum(([(a, 0), (a + .13, 7), (a + .42, 0)] for a in (1.25, 4.25, 4.80)), []), (T, 0)], .03)

    def extra(t, ph, b, T):
        cl.ears(b, t, T, 152, 0, 15, ((1.4, "l"), (4.4, "r")))
        q = dip(t)
        b.neck += -10.5 * q + .3 * tear(t)
        b.head += 5.5 * q - tear(t)
        b.neck_yaw += 8 * math.sin(TAU * t / T + .5) + 1.6 * math.sin(TAU * 2 * t / T)
        b.head_yaw += 3.0 * math.sin(TAU * t / T + 1.1)
        b.jaw += 5 * max(0.0, math.sin(TAU * t / .60)) * (.35 + .65 * q)
        b.breath = math.sin(TAU * t / 3)
    c = cl.gait_clip(rig, "walk_low", g, N, follow.Style(tail=1, swish=lambda t: 5 * math.sin(TAU * t / T) + 9 * cl.flick(t, 3.0, 1.0) - 10 * cl.flick(t, 3.5, 1.1)), extra)
    c.moments = [dict(kind="graze_pull", at=round(a + .1, 3), strength=.4) for a in (1.25, 4.25, 4.80)]
    return c


# -------------------------------------------------------------------------------------------------------------------------------------------- uneasy
def tall(t, b, cl, w=1.0):
    """Up on its toes: the head high, the ears on it, the weight a little back."""
    b.neck += 16 * w
    b.crest += 5 * w
    b.head += -3 * w
    b.z += -.034 * w
    b.y += .006 * w
    b.loin += 4.0 * w


def uneasy(rig, cl):
    T = 7.2

    def live(t, b):
        b.y += cl.STAND
        tall(t, b, cl)
        cl.breathe(b, math.sin(TAU * t / 1.8), 1.3)
        w = cl.drift(T, 161, 1.0, (1, 2, 3))
        b.neck += .9 * w(t)
        b.neck_yaw += 2.6 * w(t + .5)
        b.head_yaw += 2.0 * w(t + .9)
        cl.ears(b, t, T, 162, -14, -8, ())
        for at, s in ((2.9, "l"), (5.9, "r")):              # one ear goes back for an instant: is anybody behind?
            q = bump(t, at, at + .14, at + .55, at + .80)
            setattr(b, f"ear_{s}", getattr(b, f"ear_{s}") + 34 * q)
            setattr(b, f"ear_{s}_yaw", getattr(b, f"ear_{s}_yaw") + 42 * q)
        q = bump(t, 1.02, 1.08, 1.30, 1.55)                  # it blows: the nostrils and the belly
        b.jaw += .8 * q
        b.breath += -1.6 * q
    keys = dict(neck=[(0, 0), (.80, 0), (1.02, 2.5), (1.25, -2.0), (1.75, 0), (3.55, 0), (4.05, -11), (4.40, -9), (4.75, 3), (5.3, 0), (T, 0)],      # a nod: down and up again, to see how far it is
                head=[(0, 0), (.80, 0), (1.02, 3), (1.25, -4), (1.75, 0), (3.55, 0), (4.0, 9), (4.4, 7), (4.8, -2), (5.3, 0), (T, 0)],
                z=[(0, 0), (.95, 0), (1.25, -.012), (2.0, 0), (5.2, 0), (5.6, -.010), (6.5, -.008), (7.0, 0), (T, 0)], x=[(0, -.006), (2.0, -.006), (2.7, .008), (4.9, .008), (5.5, .016), (6.4, .012), (T, -.006)],
                roll=[(0, 0), (5.1, 0), (5.55, .2), (6.3, .2), (6.7, 0), (T, 0)], loin_roll=[(0, .8), (2.0, .8), (2.7, -1.0), (6.2, -1.0), (T, .8)])
    p, z = cl.R_PASTERN("rf"), cl.HOME["rf"]["z"]
    paw = dict(z=[(0, z), (5.45, z), (5.75, z + .05), (6.02, z + .04), (6.32, z)], y=[(5.45, 0), (5.72, .13), (6.02, .11), (6.32, 0)], pitch=[(5.35, 0), (5.58, 30), (6.0, 26), (6.30, 0)],
               r=[(5.4, 0), (5.72, 1.8), (6.05, 1.6), (6.32, 0)], load=[(5.3, p), (5.5, p - 14), (6.26, p - 10), (6.42, p + 7), (6.7, p)])
    a = Act(rig, T, keys, cl.stand(rf=paw), live)
    return cl.act_clip(rig, "uneasy", a, True, follow.Style(tail=18, swish=lambda t: 6 * math.sin(TAU * t / T) + 11 * cl.flick(t, 3.2, .8) - 12 * cl.flick(t, 3.6, .9)),
                       steps=[("rf", 6.32, .35)], moments=[dict(kind="snort", at=1.05, strength=.6), dict(kind="exhale", at=4.8, strength=.35)])


def steps_aside(rig, cl):
    """Two quick beats on the diagonal legs, away from the right, on bent legs; then it stands tall over them and looks, and lets it go."""
    T = 3.2

    def live(t, b):
        b.y += cl.STAND
        w = smooth(t, .02, .26) * (1 - smooth(t, 2.25, 3.05))
        tall(t, b, cl, w)
        cl.breathe(b, w * math.sin(TAU * t / 1.6) + (1 - w) * math.sin(TAU * t / 3.2), .9 + .5 * w)
        cl.ears(b, t, T, 172, -14 * w, 8 - 16 * w, ((2.45, "l"),))
    keys = dict(y=[(0, 0), (.16, -.045), (.40, -.030), (.62, -.042), (.90, .004), (1.2, 0), (T, 0)], roll=[(0, 0), (.20, -3.2), (.48, -1.8), (.74, 1.4), (1.02, -.3), (1.3, 0), (T, 0)],
                x=[(0, .01), (.18, .022), (.55, .012), (.86, .022), (1.25, .0), (2.4, .0), (T, .01)], pitch=[(0, 0), (.20, 1.8), (.50, 1.0), (.85, .2), (1.2, 0), (T, 0)], z=[(0, 0), (.22, -.020), (.8, -.010), (1.3, 0), (T, 0)],
                neck=[(0, -2), (.20, 3), (.46, 0), (.72, 2), (1.05, 0), (2.3, 0), (3.0, -2), (T, -2)], neck_yaw=[(0, 0), (.24, -13), (.7, -17), (1.3, -14), (2.2, -12), (2.95, 0), (T, 0)],
                head_yaw=[(0, 0), (.28, -9), (.8, -9), (2.2, -7), (2.9, 0), (T, 0)], neck_roll=[(0, 0), (.3, 3), (2.2, 2), (2.9, 0), (T, 0)], yaw=[(0, 0), (.24, -2.4), (.62, -1.6), (.95, 0), (T, 0)],
                loin_yaw=[(0, 0), (.3, 2.0), (.7, 0), (T, 0)], loin_roll=[(0, 0), (.28, 2.2), (.58, -2.2), (.95, .5), (1.3, 0), (T, 0)], loin=[(0, 0), (.24, 6), (.6, 4), (1.1, 0), (T, 0)])
    a = Act(rig, T, keys, cl.stand(), live)
    beats = dict(lf=(.10, .38), rh=(.14, .43), rf=(.43, .74), lh=(.47, .80))
    goes(rig, cl, a, aside, {k: ((u, d, 9.0, .105 if k[1] == "f" else .085),) for k, (u, d) in beats.items()})
    n = round(T * cl.FPS)
    poses = [a.pose(i / cl.FPS) for i in range(n + 1)]
    style = follow.Style(tail=lambda t: 12 * bump(t, .05, .35, 2.0, 2.9), swish=lambda t: 12 * bump(t, .25, .55, .6, 1.0) - 9 * bump(t, .8, 1.15, 1.2, 1.8))
    return finished(rig, cl, "uneasy_left", [p[0] for p in poses], [p[2] for p in poses], a, aside, style, [(k, d, .5) for k, (u, d) in beats.items()], [dict(kind="snort", at=1.05, strength=.6)])


# ------------------------------------------------------------------------------------------------------------------------------------------- startled
# The first step of the forelegs with knees that give: they open over four pictures as the weight comes onto them, instead of in one and a half. `r`: how much more the leg folds meanwhile; `pitch`: how
# the hoof tips instead, up to the last of these keys. A hoof leaves, goes and lands as it did. The wild pegasus has them (art/pegasus/anim/unbroken.py).
GIVES = dict(lf=dict(r=[(.060, 0), (.112, .90), (.165, .62), (.240, 0)], pitch=[(-.06, 0), (.0443, 34), (.064, 20), (.150, -1), (.204, 0)]),
             rf=dict(r=[(.060, 0), (.112, .90), (.165, .62), (.250, 0)], pitch=[(-.05, 0), (.0516, 34), (.064, 20), (.146, -1), (.200, 0)]))


def bolts(rig, cl, name, share, gives=None):
    """It has seen it: the whole horse drops and spreads its legs, the head flies up; then the weight sinks on the haunches, the forehand is thrown round, the hind hooves scrabble after it, and it is
    pushed off into the canter. From .82 s on the hooves land and leave as they do in the last three quarters of a stride of `canter_slow`, so that the first stride of the canter follows."""
    T = BOLT
    g = gaits.speeds(rig, "canter")["canter_slow"]
    phase = lambda t: 1 - (T - t) / g.T
    off = lambda k: T - g.T * (1 - (g.feet[k].on + g.feet[k].duty))
    on = lambda k: T - g.T * (1 - g.feet[k].on)
    way = bolt(share)
    s = share

    def live(t, b):
        b.y += cl.STAND
        fear = bump(t, .0, .10, .16, .40)
        ears = smooth(t, .20, .46)
        cl.ears(b, t, T, 182, -14 * fear + 34 * ears, 8 - 14 * fear - 6 * ears)
        b.breath += 1.2 * smooth(t, .0, .16) * (1 - smooth(t, .5, .9))
        b.jaw += 2.0 * bump(t, .05, .12, .3, .6)
        w = smooth(t, .74, 1.12)
        if w > 0:                                           # from here on the trunk goes over into the canter's
            c = g.trunk(phase(t) % 1.0)
            c.ear_l = c.ear_r = 5.0
            c.ear_l_yaw = c.ear_r_yaw = 6.0
            c.breath = math.cos(TAU * (phase(t) - .93))
            for k in R.Trunk.FIELDS:
                setattr(b, k, getattr(b, k) * (1 - w) + getattr(c, k) * w)
    keys = dict(y=[(0, 0), (.10, -.085), (.24, -.075), (.44, -.055), (.66, -.075), (.86, -.050), (1.05, .0), (T, 0)], z=[(0, 0), (.14, -.05), (.40, -.10), (.64, -.09), (.90, .02), (T, 0)],
                pitch=[(0, 0), (.10, -.8), (.22, 3.5), (.42, 12.5), (.58, 12), (.80, 3), (1.0, -1), (T, 0)], loin=[(0, 0), (.12, 7), (.42, 19), (.66, 20), (.92, 0), (1.1, -4), (T, 0)],
                neck=[(0, -2), (.13, 15), (.26, 16), (.50, 7), (.80, 1), (1.05, -8), (T, -6)], crest=[(0, 0), (.13, 3), (.5, 8), (1.0, 4), (T, 4)], head=[(0, 0), (.13, 2), (.30, -3), (.55, -8), (.9, -2), (T, 0)],
                chest=[(0, 0), (.12, 3), (.40, 4), (.8, -2), (T, 0)],
                neck_yaw=[(0, 0), (.14, -5 * s), (.38, 24 * s), (.62, 15 * s), (.88, 0), (T, 0)], head_yaw=[(0, 0), (.14, -5 * s), (.34, 12 * s), (.66, 6 * s), (.9, 0), (T, 0)], chest_yaw=[(0, 0), (.16, 0), (.38, 7 * s), (.66, 4 * s), (.86, 0), (T, 0)],
                roll=[(0, 0), (.18, 0), (.46, -9 * s), (.66, -7 * s), (.92, 0), (T, 0)], loin_yaw=[(0, 0), (.18, 0), (.40, -5 * s), (.68, 3 * s), (.9, 0), (T, 0)])
    a = Act(rig, T, keys, cl.stand(), live)
    # the hooves: up, down, middle of the stand, how high. Forelegs: a small brace first, then in the air all the way round. Hind legs: two short steps each.
    tidy = .55 + .45 * abs(s)
    steps = dict(lf=((.02, .155, .17, .045), (.235, on("lf"), (on("lf") + off("lf")) / 2 + .01, .36)), rf=((.03, .150, .16, .045), (.200, on("rf"), (on("rf") + off("rf")) / 2, .34)),
                 lh=((.24, .375, .43, .10 * tidy), (.50, .635, .885, .10 * tidy)), rh=((.37, .505, .56, .10 * tidy), (.625, .745, .81, .09 * tidy)))
    left = dict(rh=off("rh"), lh=off("lh") - .065, rf=off("rf") - .03, lf=off("lf") - .07)      # a little before the canter's own hoof leaves: this one is slower, and has to catch up
    goes(rig, cl, a, way, steps, left)
    for k, ch in (gives or {}).items():
        r, tips = a.feet[k]["r"], a.feet[k]["pitch"]
        a.feet[k]["r"] = lambda t, r=r, more=Curve(ch["r"]): r(t) + more(t)
        a.feet[k]["pitch"] = Curve([*ch["pitch"], *(q for q in zip(tips.x, tips.y) if q[0] > ch["pitch"][-1][0] + 1e-6)], tips.soft)
    frames, info = [], []
    for i in range(round(T * cl.FPS) + 1):
        t = i / cl.FPS
        out, fr, inf = a.pose(t)
        if t > min(left.values()):                          # a hoof that has left the ground goes over into the canter's own swing
            can, cfr, ci = g.pose(phase(t) % 1.0, a.body(t))
            for k, at in left.items():
                if t > at:
                    swung(rig, k, out, fr, can, cfr, smooth(t, at, min(at + .19, T)))
                    inf[k] = dict(ci[k], down=False)
        frames.append(out)
        info.append(inf)
    hits = [(k, q[1], .9 if q[1] > .8 else .5) for k, two in steps.items() for q in two]
    style = follow.Style(tail=lambda t: 34 * smooth(t, .10, .55), swish=lambda t: -6 * s * bump(t, .2, .5, .6, .95))
    return finished(rig, cl, name, frames, info, a, way, style, hits, [dict(kind="snort", at=.06, strength=1.0), dict(kind="grunt", at=.80, strength=.6)])


def swung(rig, k, out, fr, can, cfr, w):
    """Leg k of the pose `out` goes over into that of the pose `can`, joint by joint, from the trunk down."""
    leg = rig.legs[k]
    a, b = (f[leg.carries] for f in (fr, cfr))
    m = a
    for part in ([(f"shoulder_{'L' if leg.side > 0 else 'R'}",)] if leg.fore else []) + leg.parts:
        j = part[0]
        a2, b2 = out[j], can[j]
        m = m @ R.mix(np.linalg.inv(a) @ a2, np.linalg.inv(b) @ b2, w, rig.p[j])
        a, b = a2, b2
        for q in part:
            out[q] = m


def finished(rig, cl, name, frames, info, a, way, style, hits, moments):
    """Hair, tail and mane, thrown about by the way the whole horse goes; then the clip."""
    ways = []
    for i in range(len(frames)):
        x, z, turn = way(i / cl.FPS)
        m = np.eye(4)
        m[:3, :3], m[:3, 3] = R.Ry(turn), [x, 0, z]
        ways.append(m)
    there = [{j: m @ M for j, M in f.items()} for m, f in zip(ways, frames)]
    follow.run(rig, there, False, style, cl.FPS, 0.0)
    back = [{j: np.linalg.inv(m) @ M for j, M in f.items()} for m, f in zip(ways, there)]
    steps = []
    for k, at, much in hits:
        h = a.channel(k, at)
        steps.append(dict(foot=k, at=round(at, 4), strength=much, pos=rig.legs[k].T + np.array([h["x"], 0, h["z"]])))
    return cl.Clip(name, back, False, info, (0, 0, 0), None, sorted(steps, key=lambda q: q["at"]), moments)


# ------------------------------------------------------------------------------------------------------------------------------------------- the shake
def shakes(rig, cl):
    T, F = 2.7, 4.3
    # part: from when, how long it swells, until when, and the angle; each a beat later than the one before it
    PARTS = (("head_roll", .42, 1.62, 25, 0.0), ("neck_roll", .46, 1.74, 18, .9), ("chest_roll", .62, 1.86, 5.0, 1.9), ("roll", .74, 1.96, 3.6, 2.5), ("loin_roll", .84, 2.06, 7.0, 3.3))

    def live(t, b):
        b.y += cl.STAND
        cl.breathe(b, math.sin(TAU * t / 2.7), 1.0)
        cl.ears(b, t, T, 192, 12 * bump(t, .1, .4, 1.8, 2.3), 8)
        for k, on, end, much, late in PARTS:
            q = bump(t, on, on + .26, end - .42, end) * much
            setattr(b, k, getattr(b, k) + q * math.sin(TAU * F * (t - .42) - late))
        q = bump(t, .44, .70, 1.30, 1.80)
        f = TAU * F * (t - .42)
        b.head_yaw += 6 * q * math.sin(f + .6)
        b.x += .010 * bump(t, .74, 1.0, 1.5, 1.95) * math.sin(f - 2.2)
        b.ear_l_yaw += 30 * q * math.sin(f - 1.5)            # the ears are thrown from side to side after the head
        b.ear_r_yaw -= 30 * q * math.sin(f - 1.5)
        b.jaw += 2.5 * q * (.5 + .5 * math.sin(f - .5))
    keys = dict(neck=[(0, -2), (.42, -44), (1.25, -50), (1.85, -26), (2.40, 1), (T, -2)], head=[(0, 0), (.42, 19), (1.3, 22), (1.9, 8), (2.4, -2), (T, 0)], crest=[(0, 0), (.42, -8), (1.4, -8), (2.2, 0), (T, 0)],
                chest=[(0, 0), (.42, -5), (1.5, -5), (2.2, 0), (T, 0)], y=[(0, 0), (.45, -.030), (1.7, -.030), (2.3, 0), (T, 0)], x=[(0, .01), (.5, .0), (T, .01)], pitch=[(0, 0), (.45, -1.0), (1.7, -1.0), (2.3, 0), (T, 0)])
    out = lambda k, side, a, d, c, e: cl.step(k, a, d, 0.0, side, high=.05, back=(c, e))
    a = Act(rig, T, keys, cl.stand(lf=out("lf", .085, .10, .32, 2.12, 2.36), rh=out("rh", -.075, .16, .38, 2.28, 2.52)), live)
    return cl.act_clip(rig, "shake", a, False, follow.Style(tail=lambda t: 9 * bump(t, .9, 1.2, 1.9, 2.4), swish=lambda t: 17 * bump(t, .95, 1.25, 1.6, 2.1) * math.sin(TAU * 2.6 * (t - .95))),
                       steps=[("lf", .32, .3), ("rh", .38, .3), ("lf", 2.36, .25), ("rh", 2.52, .25)], moments=[dict(kind="exhale", at=2.05, strength=.8), dict(kind="tail_swish", at=1.2, strength=.6)])


def way(name):
    """How the horse goes in a clip that goes somewhere: a function of the seconds -> (left, ahead, turn); None for the others."""
    stem, _, side = name.partition("_")
    s = -1 if side == "right" else 1
    if stem == "startle":
        f = bolt(1.0 if side else 0.0)
    elif stem == "uneasy" and side:
        f = aside
    else:
        return None
    return lambda t: (s * f(t)[0], f(t)[1], s * f(t)[2])


def build(rig, want, cl, gives=None):
    """`cl`: the module clips (it calls this one). `gives`: GIVES, or nothing for the horse's own startles."""
    from taming import mirrored
    out = {}
    for name, f in dict(graze_wide=wide, graze_lift=lifting, walk_low=low_walk, uneasy=uneasy, shake=shakes).items():
        if name in want:
            out[name] = f(rig, cl)
    if "startle" in want:
        out["startle"] = bolts(rig, cl, "startle", 0.0, gives)
    for stem, f in dict(uneasy=lambda: steps_aside(rig, cl), startle=lambda: bolts(rig, cl, "startle_left", 1.0, gives)).items():
        if any(f"{stem}_{side}" in want for side in ("left", "right")):
            one = f()
            if f"{stem}_left" in want:
                out[f"{stem}_left"] = one
            if f"{stem}_right" in want:
                other = {"l": "r", "r": "l"}
                hits = [dict(q, foot=other[q["foot"][0]] + q["foot"][1], pos=q["pos"] * [-1, 1, 1]) for q in one.steps]
                out[f"{stem}_right"] = cl.Clip(f"{stem}_right", mirrored(rig, one.frames), one.loop, [{other[k[0]] + k[1]: v for k, v in i.items()} for i in one.info], one.speed, None, hits, one.moments)
    return out
