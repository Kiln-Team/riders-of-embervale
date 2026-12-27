# SPDX-License-Identifier: MIT
"""All clips of the war horse. `build(rig)` -> {name: Clip}. Seconds, metres, degrees; 60 frames a second; the game moves the body, so every clip is in place."""
import functools
import math
import sys


import feeding
import follow
import herd
import rig as R
import running
import taming
import write_blends
from act import Act, Curve
from follow import Style
from kit import clip as kit_clip, gait as gaits, hills, swimming, turning
from kit.clip import Clip, Wanted, drift, flick
from rig import bump, smooth

FPS, TAU = gaits.FPS, gaits.TAU
WATER = R.HORSE["water"]
gait_clip, act_clip = (functools.partial(f, loose=follow.run) for f in (kit_clip.gait_clip, kit_clip.act_clip))          # with the horse's hair


# --------------------------------------------------------------------------------------------------------------------------- gaits
def breathe(b, s, k=1.0):
    """s from -1 (out) to 1 (in)."""
    b.y += .0035 * k * s
    b.pitch += .16 * k * s
    b.chest += .35 * k * s
    b.neck += .55 * k * s
    b.head -= .45 * k * s
    b.breath = s * k


def ears(b, t, T, seed, pin=0.0, turn=0.0, flicks=()):
    """Each ear goes its own way; `flicks`: (seconds, 'l' or 'r')."""
    l, r = drift(T, seed, 6), drift(T, seed + 1, 6)
    b.ear_l += pin + .6 * l(t)
    b.ear_r += pin + .6 * r(t)
    b.ear_l_yaw += turn + 2.2 * l(t + .4)
    b.ear_r_yaw += turn + 2.2 * r(t + .7)
    for at, s in flicks:
        q = flick(t, at)
        if s == "l":
            b.ear_l_yaw += 38 * q
            b.ear_l += 12 * q
        else:
            b.ear_r_yaw += 38 * q
            b.ear_r += 12 * q


def _walk_life(seed, pin=-4, flicks=((.8, "l"), (2.9, "r"))):
    def f(t, ph, b, T):
        ears(b, t, T, seed, pin, 6, flicks)
        w = drift(T, seed + 7, 1.0, (1, 2))
        b.neck_yaw += 2.2 * w(t)
        b.head_yaw += 1.6 * w(t + .3)
        b.head_roll += .8 * w(t + .6)
        b.neck += .8 * w(t + .9)
    return f


def moving(rig, want):
    out = {}

    def add(name, g, strides, style, extra):
        if name in want:
            out[name] = gait_clip(rig, name, g, strides, style, extra)
    swish = lambda T, amp, seed: (lambda t, d=drift(T, seed, amp, (1, 2, 3)): d(t))

    def turned(name, g, gait, strides, style, extra, ways=("left", "right")):
        """A gait straight on, in the sharpest turn both ways, and up and down a steep hill."""
        add(name, g, strides, style, extra)
        for way in hills.WAYS if ways else ():
            if f"{name}_{way}" in want:
                add(f"{name}_{way}", hills.on_a_hill(g, gait, way), strides, style, extra)
        for way in ways:
            if f"{name}_{way}" in want:
                add(f"{name}_{way}", turning.round_a_turn(g, gait, 1 if way == "left" else -1), strides, style, extra)

    def both_leads(name, g, gait, strides, style, extra, ways=("left", "right")):
        """On the left lead, and "off" on the right one."""
        turned(name, g, gait, strides, style, extra, ways)
        head, _, tail = name.partition("_")
        off = f"{head}_off" + (f"_{tail}" if tail else "")
        add(off, turning.Mirrored(g), strides, style, extra)
        for way in hills.WAYS if ways else ():
            if f"{off}_{way}" in want:
                add(f"{off}_{way}", turning.Mirrored(hills.on_a_hill(g, gait, way)), strides, style, extra)
        for way in ways:
            if f"{off}_{way}" in want:
                add(f"{off}_{way}", turning.Mirrored(turning.round_a_turn(g, gait, -1 if way == "left" else 1)), strides, style, extra)
    g = gaits.gait(rig, "walk")
    turned("walk", g, "walk", 4, Style(tail=5, swish=swish(4 * g.T, 9, 3)), _walk_life(10))
    if any(name.startswith("wade") for name in want):       # the walk in water up to the back: the hooves go as on land, the head stays out, the tail floats
        def wades(t, ph, b, T, life=_walk_life(12, 4, ((1.6, "r"),))):
            life(t, ph, b, T)
            swimming.head_up(rig, b, ph)
        for way, k in (("", g), ("_left", turning.round_a_turn(g, "walk", 1)), ("_right", turning.round_a_turn(g, "walk", -1))):
            add("wade" + way, k, 4, Style(tail=30, stiff=.6, swish=swish(4 * g.T, 9, 14), water=WATER["wade"]["deep"]), wades)
    g = gaits.gait(rig, "walk_back")
    add("walk_back", g, 6, Style(tail=2, swish=swish(6 * g.T, 6, 4)), _walk_life(20, 10, ((1.5, "r"),)))
    for i, (way, ahead) in enumerate((("", 0), ("fore_", 1), ("back_", -1))):
        for side, s in (("left", 1), ("right", -1)):
            g = gaits.strafe(rig, s, ahead)
            add(f"strafe_{way}{side}", g, 6, Style(tail=6, swish=swish(6 * g.T, 6, 5 + i * 2 + (s < 0))), _walk_life((30 if s > 0 else 40) + 100 * i, 2, ((2.2, side[0]),)))
    for way, s, seed in (("left", 1, 50), ("right", -1, 60)):
        for name, share in ((f"turn_{way}", 1.0), (f"turn_{way}_slow", R.HORSE["turns"]["slow"])):
            if name in want:
                add(name, gaits.turn(rig, s, share), 4, Style(tail=4), _walk_life(seed, 2, ((.9, way[0]),)))

    def trot(t, ph, b, T):
        ears(b, t, T, 70, -4, 4, ((1.2, "r"),))
        w = drift(T, 71, 1.0, (1, 2))
        b.neck_yaw += 1.0 * w(t)
        b.head_yaw += 1.0 * w(t + .4)
    g = gaits.gait(rig, "trot")
    for name, k in gaits.speeds(rig, "trot").items():
        turned(name, k, "trot", 4, Style(tail=18, swish=swish(4 * g.T, 6, 7)), trot, () if name == "trot" else ("left", "right"))

    def canter(t, ph, b, T):
        ears(b, t, T, 80, 5, 6, ((1.7, "l"),))
        w = drift(T, 81, 1.0, (1, 2))
        b.neck_yaw += .9 * w(t)
        b.head_yaw += .9 * w(t + .4)
        s = math.cos(TAU * (ph - .93))              # one breath a stride: in while the forehand rises, out as it comes down
        b.breath = s
    g = gaits.gait(rig, "canter")
    for name, k in gaits.speeds(rig, "canter").items():
        both_leads(name, k, "canter", 4, Style(tail=30, swish=swish(4 * g.T, 6, 8)), canter, () if name == "canter" else ("left", "right"))

    def swims(t, ph, b, T):
        ears(b, t, T, 100, 8, 4, ((1.3, "l"), (2.9, "r")))
        w = drift(T, 101, 1.0, (1, 2))
        b.neck_yaw += 1.6 * w(t)
        b.head_yaw += 1.6 * w(t + .4)
    for side, s in (("", 0), ("_left", 1), ("_right", -1)):
        g = swimming.Swim(rig, "swim", s)
        add("swim" + side, g, 4, Style(tail=56, stiff=.5, swish=swish(4 * g.T, 8, 12), water=WATER["floats"]), swims)

    def treads(t, ph, b, T):
        ears(b, t, T, 110, 0, 8, ((1.1, "r"), (3.6, "l")))
        w = drift(T, 111, 1.0, (1, 2, 3))
        b.neck_yaw += 6.0 * w(t)
        b.head_yaw += 5.0 * w(t + .4)
        b.neck += 1.5 * w(t + 1.7)
    g = swimming.Swim(rig, "tread")
    add("tread", g, 4, Style(tail=44, stiff=.4, swish=swish(4 * g.T, 12, 13), water=WATER["floats"]), treads)

    for name in want:
        if name.startswith("land_run"):
            out[name] = running.landing(rig, name, Clip, FPS, ears, follow)

    def gallop(t, ph, b, T):
        ears(b, t, T, 90, 30, 0)
        w = drift(T, 91, 1.0, (1, 2))
        b.neck_yaw += .7 * w(t)
        b.breath = 1.3 * math.cos(TAU * (ph - .93))
    g = gaits.gait(rig, "gallop")
    for name, k in gaits.speeds(rig, "gallop").items():
        both_leads(name, k, "gallop", 6, Style(tail=46, swish=swish(6 * g.T, 6, 9)), gallop)
    return out


# --------------------------------------------------------------------------------------------------------------------------- standing
HOME = {k: dict(z=z) for k, z in R.HORSE["stand"]["feet"].items()}                   # nobody stands square
STAND = R.HORSE["stand"]["body"]["y"]


def stand(**kw):
    """Hoof keys that start from where the horse stands; a leg given in `kw` has its own channels over that."""
    out = {k: {"z": [(0, v["z"])]} for k, v in HOME.items()}
    for k, ch in kw.items():
        out[k].update(ch)
    return out


def step(k, t0, t1, dz=0.0, dx=0.0, z=None, high=.09, back=None):
    """One step in place or to a new spot: channels for one leg. Starts and ends on HOME unless told."""
    z0 = HOME[k]["z"] if z is None else z
    d = t1 - t0
    ch = {"z": [(t0, z0), (t1, z0 + dz)], "y": [(t0, 0), (t0 + d * .42, high), (t1, 0)], "pitch": [(t0 - .08, 0), (t0 + d * .18, 34), (t0 + d * .55, 26), (t1 - .02, -2), (t1 + .05, 0)],
          "r": [(t0 - .05, 0), (t0 + d * .4, 1.7), (t1 - .03, .2), (t1, 0)], "load": [(t0 - .1, None or R_PASTERN(k)), (t0 + .02, R_PASTERN(k) - 14), (t1 - .03, R_PASTERN(k) - 8), (t1 + .09, R_PASTERN(k) + 7), (t1 + .28, R_PASTERN(k))]}
    if dx:
        ch["x"] = [(t0, 0), (t1, dx)]
    if back is not None:                      # returns to HOME at back = (t0, t1)
        b0, b1 = back
        e = b1 - b0
        ch["z"] += [(b0, z0 + dz), (b1, z0)]
        ch["y"] += [(b0, 0), (b0 + e * .42, high), (b1, 0)]
        ch["pitch"] += [(b0 - .08, 0), (b0 + e * .18, 34), (b0 + e * .55, 26), (b1 - .02, -2), (b1 + .05, 0)]
        ch["r"] += [(b0 - .05, 0), (b0 + e * .4, 1.7), (b1 - .03, .2), (b1, 0)]
        p = R_PASTERN(k)
        ch["load"] += [(b0 - .1, p), (b0 + .02, p - 14), (b1 - .03, p - 8), (b1 + .09, p + 7), (b1 + .28, p)]
        if dx:
            ch["x"] += [(b0, dx), (b1, 0)]
    return ch


_P = {}


def R_PASTERN(k):
    return _P[k]


def winded(t, b, T=4.0):
    """How it stands after a gallop."""
    b.y += STAND
    breathe(b, math.sin(TAU * t / .8), 2.3)
    b.neck += -13 + 1.0 * drift(T, 5, 1, (1, 2))(t)
    b.head += 6
    ears(b, t, T, 6, 12, 14, ((1.4, "l"),))
    b.jaw += 1.0 + .8 * math.sin(TAU * t / .8)
    b.x += .010 * math.sin(TAU * t / 4)


def winded_start(rig):
    b = R.Trunk()
    winded(0.0, b)
    return b


def idles(rig, want):
    out = Wanted(want)
    # ---- idle: two breaths, a slow shift of weight from side to side
    T = 8.0

    def idle(t, b):
        b.y += STAND
        breathe(b, math.sin(TAU * t / 4))
        w = drift(T, 1, 1.0, (1, 2, 3))
        b.neck_yaw += 3.0 * w(t)
        b.head_yaw += 2.2 * w(t + .5)
        b.neck += -2.0 + 1.2 * w(t + 2)
        b.head_roll += 1.0 * w(t + 1)
        ears(b, t, T, 2, 0, 8, ((1.9, "l"), (5.7, "r"), (6.05, "r")))
        b.jaw += 1.2 * bump(t, 3.0, 3.2, 3.3, 3.6)
    # the weight goes over in the croup; the saddle stays where it is, because the rider's own clip need not run in step with this one
    keys = dict(x=[(0, .002), (1.6, .005), (3.4, .005), (5.0, -.005), (6.9, -.004), (8.0, .002)],
                roll=[(0, -.03), (1.6, -.08), (3.4, -.08), (5.0, .08), (6.9, .07), (8.0, -.03)],
                loin_roll=[(0, .5), (1.6, 1.5), (3.4, 1.4), (5.0, -1.6), (6.9, -1.4), (8.0, .5)])
    tail = lambda t: 13 * flick(t, 4.0, 1.0) - 16 * flick(t, 4.45, 1.1) + 5 * math.sin(TAU * t / 8)
    out["idle"] = lambda: act_clip(rig, "idle", Act(rig, T, keys, stand(), idle), True, Style(tail=0, swish=tail),
                           moments=[dict(kind="exhale", at=1.2, strength=.25), dict(kind="exhale", at=5.2, strength=.25), dict(kind="tail_swish", at=4.3, strength=.3)])

    # ---- winded: after a gallop. Quick deep breaths, head low, nostrils wide
    T = 4.0

    out["idle_winded"] = lambda: act_clip(rig, "idle_winded", Act(rig, T, {}, stand(), winded), True, Style(tail=2, swish=lambda t: 5 * math.sin(TAU * t / 4)),
                                  moments=[dict(kind="exhale", at=round(.2 + .8 * i, 3), strength=.7) for i in range(5)])

    # ---- alert: tall, ears forward, a snort and a stamp
    T = 6.0

    def alert(t, b):
        b.y += STAND + .008
        breathe(b, math.sin(TAU * t / 2), 1.2)
        w = drift(T, 11, 1.0, (1, 2, 3))
        b.neck += 9 + 1.2 * w(t)
        b.crest += 7
        b.head += -5 + 1.0 * w(t + 1)
        b.neck_yaw += 5.0 * w(t + .5)
        b.head_yaw += 3.0 * w(t + .9)
        ears(b, t, T, 12, -12, -6, ((4.4, "r"),))
    keys = dict(z=[(0, .004), (1.9, .0), (2.5, -.008), (3.35, .004), (6, .004)], x=[(0, 0), (1.9, 0), (2.35, .010), (3.2, .010), (3.8, 0), (6, 0)], roll=[(0, 0), (1.9, 0), (2.35, .15), (3.2, .15), (3.7, 0), (6, 0)],
                neck=[(0, 0), (.9, 0), (1.05, 3.5), (1.25, -5), (1.6, 0), (2.3, 2), (3.1, 3), (3.25, -2), (3.7, 0), (6, 0)], head=[(0, 0), (.9, 0), (1.05, 4), (1.25, -7), (1.6, 0), (6, 0)],
                pitch=[(0, 0), (2.0, 0), (2.4, .7), (3.1, .7), (3.2, -.5), (3.6, 0), (6, 0)])
    p = _P["rf"]
    paw = dict(free=[(0, 0), (2.15, 0), (2.42, 1), (2.95, 1), (3.13, 0), (6, 0)], fz=[(0, 0), (2.15, 0), (2.5, .10), (2.75, .13), (2.98, .12), (3.13, 0), (6, 0)], fy=[(0, 0), (2.15, 0), (2.5, .30), (2.75, .34), (2.95, .28), (3.13, 0), (6, 0)],
               r=[(0, 0), (2.1, 0), (2.4, 1.9), (2.9, 1.8), (3.12, .1), (3.2, 0), (6, 0)], curl=[(0, 0), (2.15, 0), (2.4, 48), (2.85, 40), (3.1, 0), (6, 0)], pitch=[(0, 0), (2.0, 0), (2.2, 30), (3.0, 0), (6, 0)],
               load=[(0, p), (2.05, p), (2.2, p - 16), (3.05, p - 12), (3.2, p + 10), (3.45, p), (6, p)], z=[(0, HOME["rf"]["z"])])
    out["alert"] = lambda: act_clip(rig, "alert", Act(rig, T, keys, stand(rf=paw), alert), True, Style(tail=16, swish=lambda t: 8 * math.sin(TAU * t / 3) * bump(t, 0, 1, 5, 6)),
                            steps=[("rf", 3.13, .55)], moments=[dict(kind="snort", at=1.08, strength=.8), dict(kind="exhale", at=4.6, strength=.4)])

    # ---- look: the head goes up, left, then right; a hind leg rests meanwhile
    T = 6.4

    def look(t, b):
        b.y += STAND
        breathe(b, math.sin(TAU * t / 3.2))
        w = bump(t, .3, .9, 5.2, 6.1)
        ears(b, t, T, 22, -14 * w, 8 - 14 * w, ((2.1, "r"), (4.0, "l")))
    keys = dict(neck=[(0, -2), (.7, 10), (1.6, 8), (2.5, 9), (3.6, 7), (4.7, 8), (6.0, -2)], crest=[(0, 0), (.8, 5), (5, 5), (6, 0)],
                neck_yaw=[(0, 0), (.45, -3), (1.35, 40), (2.45, 43), (3.5, -36), (4.6, -40), (5.8, 0)], head_yaw=[(0, 0), (.4, 4), (1.1, 22), (2.4, 20), (3.2, -20), (4.55, -18), (5.5, 0)],
                neck_roll=[(0, 0), (1.35, -6), (2.45, -6), (3.5, 5), (4.6, 5), (5.8, 0)], head=[(0, 0), (.8, -4), (2.4, -2), (4.5, -3), (5.8, 0)],
                chest_yaw=[(0, 0), (1.4, 4), (2.45, 4), (3.5, -4), (4.6, -4), (5.8, 0)], x=[(0, .01), (1.0, .03), (4.9, .034), (5.9, .01)], roll=[(0, 0), (1.2, -.6), (4.9, -.6), (5.8, 0)],
                loin_roll=[(0, 0), (1.3, 0), (2.0, 4.8), (4.8, 5.0), (5.5, 0)], loin=[(0, 0), (1.3, 0), (2.0, 1.5), (4.8, 1.5), (5.5, 0)])
    p = _P["rh"]
    z0 = HOME["rh"]["z"]
    rest = dict(z=[(0, z0), (1.35, z0), (1.85, z0 + .16), (4.95, z0 + .16), (5.45, z0), (6.4, z0)], y=[(0, 0), (1.35, 0), (1.55, .05), (1.85, 0), (4.95, 0), (5.2, .06), (5.45, 0)],
                pitch=[(0, 0), (1.25, 0), (1.5, 30), (1.9, 34), (4.95, 34), (5.2, 30), (5.45, 0), (6.4, 0)], load=[(0, p), (1.3, p), (1.8, p - 20), (4.95, p - 20), (5.42, p - 8), (5.55, p + 6), (5.8, p)])
    out["idle_look"] = lambda: act_clip(rig, "idle_look", Act(rig, T, keys, stand(rh=rest), look), False, Style(tail=0, swish=lambda t: 12 * flick(t, 2.8, .9) - 14 * flick(t, 3.2, 1.0)),
                                steps=[("rh", 1.85, .2), ("rh", 5.45, .3)], moments=[dict(kind="snort", at=4.95, strength=.45)])

    # ---- graze: a foreleg goes forward, the head goes down, crops, pulls and chews, and comes up again
    T = 10.0

    def graze(t, b):
        b.y += STAND
        breathe(b, math.sin(TAU * t / 5), .8)
        ears(b, t, T, 32, 0, 16, ((3.4, "l"), (5.6, "r"), (7.0, "l")))
        down = bump(t, 1.4, 2.0, 7.6, 8.0)
        b.jaw += down * 6 * max(0.0, math.sin(TAU * t / .62)) + 4.5 * bump(t, 8.4, 8.8, 9.5, 9.9) * max(0.0, math.sin(TAU * t / .55))
        b.head_yaw += down * 2.0 * math.sin(TAU * t / 1.24)
    down, up, top = 2.0, 7.7, 9.3
    pulls = []
    for at in (2.7, 4.0, 5.2, 6.5):
        pulls += [(at, 0), (at + .13, 7.5), (at + .42, 0)]
    keys = dict(neck=[(0, -2), (.25, 1), (down, -137), (3.4, -134), (4.6, -138), (6.0, -135), (up, -137), (top, -2)], head=[(0, 0), (down, 60), (3.4, 57), (4.6, 61), (6.0, 58), (up, 60), (top, 0)],
                crest=[(0, 0), (down, -45), (up, -45), (top, 0)], chest=[(0, 0), (.5, 0), (down, -22), (up, -22), (top - .1, 0)], pitch=[(0, 0), (.5, 0), (down, -6), (up, -6), (top - .1, 0)],
                y=[(0, 0), (.5, 0), (down, -.12), (up, -.12), (top - .1, 0)], z=[(0, 0), (down, .05), (up, .05), (top, 0)], neck_yaw=[(0, 0), (down, -2), (3.5, 2), (4.7, -10), (6.1, -17), (up, -5), (top, 0)],
                loin=[(0, 0), (down, 3), (up, 3), (top, 0)], x=[(0, .01), (down, -.012), (up, .012), (T, .01)])
    act = Act(rig, T, keys, stand(lf={**step("lf", .55, 1.15, .42, back=(8.45, 9.0)), "blade": [(.55, 0), (1.15, 9), (8.45, 9), (9.0, 0)]},
                                  rf={"z": [(0, HOME["rf"]["z"]), (.2, HOME["rf"]["z"]), (.6, -.34), (9.0, -.34), (9.5, HOME["rf"]["z"])], "y": [(.2, 0), (.38, .07), (.6, 0), (9.0, 0), (9.2, .08), (9.5, 0)],
                                      "pitch": [(.1, 0), (.3, 26), (.6, 0), (8.95, 0), (9.15, 30), (9.45, 0)], "r": [(.15, 0), (.4, 1.6), (.6, 0), (8.95, 0), (9.2, 1.6), (9.5, 0)],
                                      "blade": [(.2, 0), (.6, -8), (9.0, -8), (9.5, 0)]}), graze)
    pull = Curve([(0, 0)] + pulls + [(T, 0)], .03)
    ex = act.extra

    def graze2(t, b):
        ex(t, b)
        b.head -= pull(t)
        b.neck += .35 * pull(t)
    act.extra = graze2
    out["idle_graze"] = lambda: act_clip(rig, "idle_graze", act, False, Style(tail=0, swish=lambda t: 14 * flick(t, 3.0, .9) - 16 * flick(t, 3.45, 1.0) + 12 * flick(t, 6.3, .9) - 10 * flick(t, 6.7, 1)),
                                 steps=[("rf", .6, .25), ("lf", 1.15, .3), ("lf", 9.0, .3), ("rf", 9.5, .25)],
                                 moments=[dict(kind="graze_pull", at=round(at + .1, 3), strength=.5) for at in (2.7, 4.0, 5.2, 6.5)] + [dict(kind="snort", at=7.6, strength=.5)])
    return out


def quiet(k, *keys, **more):
    """Channels of a leg that swings free between times: keys = (free on, gone, back, down) and what it does there in `more`."""
    a, b, c, d = keys
    p = R_PASTERN(k)
    return {"free": [(a, 0), (b, 1), (c, 1), (d, 0), (d + .05, -.5)], "load": [(a - .12, p), (a, p - 18), (d, p - 10), (d + .07, p + 16), (d + .30, p)], "pitch": [(a - .10, 0), (a, 42), (b, 20), (c, 0)],
            "z": [(0, HOME[k]["z"])], **more}


def acts(rig, want):
    out = Wanted(want)

    # ---- rear: the hind hooves step under, the forehand comes up into a levade, the forelegs paw, and both come down as one blow
    T, HIT = 2.5, 1.5

    def up(t, b):
        b.y += STAND
        ears(b, t, T, 42, 26 * bump(t, .05, .3, 1.7, 2.4), 0)
        b.jaw += 9 * bump(t, .5, .75, 1.2, 1.5)

    def under(k, t0, t1, dz, b0, b1):
        c = step(k, t0, t1, dz, high=.07, back=(b0, b1))
        c["load"] = [(0, R_PASTERN(k)), (t0, R_PASTERN(k) - 12), (t1, R_PASTERN(k)), (.75, R_PASTERN(k) + 15), (1.25, R_PASTERN(k) + 15), (HIT, R_PASTERN(k) - 6), (b0, R_PASTERN(k) - 12), (b1, R_PASTERN(k)), (T, R_PASTERN(k))]
        return c
    keys = dict(pitch=[(0, 0), (.24, -4.5), (.62, 38), (.82, 48), (1.08, 46), (1.20, 41), (1.36, 22), (HIT, 1), (HIT + .10, -4.5), (1.95, .5), (2.3, 0)],
                hy=[(0, STAND), (.24, -.10), (.62, -.22), (.90, -.27), (1.2, -.24), (HIT, -.10), (1.68, -.09), (2.2, STAND)], hz=[(0, 0), (.24, -.05), (.7, .02), (.95, -.02), (HIT, .05), (1.7, .04), (2.2, 0)],
                loin=[(0, 0), (.24, 9), (.7, 13), (1.2, 12), (HIT, 4), (2.1, 0)], chest=[(0, 0), (.24, -3), (.7, 4), (1.2, 2), (HIT + .08, -5), (2.0, 0)],
                neck=[(0, -2), (.22, -11), (.55, -4), (.85, -13), (1.2, -10), (HIT - .06, 8), (HIT + .12, -19), (1.9, -3), (2.3, -2)], crest=[(0, 0), (.6, 12), (1.3, 10), (2.2, 0)],
                head=[(0, 0), (.22, 4), (.6, -14), (.9, -23), (1.2, -20), (HIT, -6), (HIT + .16, 9), (2.0, 0)], neck_yaw=[(0, 0), (.7, 4), (1.0, -5), (1.3, 0)], roll=[(0, 0), (.7, -1.2), (1.0, 1.2), (HIT, 0)])
    fore_l = quiet("lf", .30, .44, 1.33, HIT, r=[(.2, 0), (.4, 1.9), (.8, 1.7), (1.0, 1.9), (1.25, 1.5), (HIT, 0)], curl=[(.28, 0), (.45, 52), (.86, 14), (1.02, 50), (1.25, 24), (HIT, 0)],
                   fy=[(.30, .1), (.55, .74), (.74, .82), (.88, .66), (1.04, .80), (1.22, .80), (1.36, .30), (HIT, 0)], fz=[(.30, -.05), (.55, .06), (.72, .30), (.88, .62), (1.04, .10), (1.22, .42), (1.36, .38), (HIT, .1)],
                   blade=[(.3, 0), (.6, 9), (.88, 17), (1.04, 7), (1.25, 15), (HIT, 6), (2, 0)])
    fore_r = quiet("rf", .33, .47, 1.35, HIT + .035, r=[(.2, 0), (.42, 1.9), (.7, 1.8), (.9, 1.9), (1.25, 1.5), (HIT + .03, 0)], curl=[(.3, 0), (.48, 52), (.70, 20), (.88, 52), (1.08, 14), (1.25, 30), (HIT + .03, 0)],
                   fy=[(.33, .1), (.58, .78), (.70, .70), (.88, .84), (1.08, .66), (1.22, .82), (1.37, .32), (HIT + .035, 0)], fz=[(.33, -.05), (.52, .08), (.70, .46), (.88, .08), (1.08, .60), (1.22, .36), (1.37, .36), (HIT + .035, .1)],
                   blade=[(.3, 0), (.7, 14), (.88, 6), (1.08, 17), (1.25, 13), (HIT, 6), (2, 0)])
    out["rear"] = lambda: act_clip(rig, "rear", Act(rig, T, keys, stand(lf=fore_l, rf=fore_r, lh=under("lh", .08, .28, .33, 1.78, 2.05), rh=under("rh", .16, .36, .24, 1.98, 2.24)), up, soft=.03), False,
                           Style(tail=6, swish=lambda t: 10 * flick(t, .8, .8) - 12 * flick(t, 1.5, .8)),
                           steps=[("lh", .28, .35), ("rh", .36, .4), ("lf", HIT, 1.0), ("rf", HIT + .035, 1.0), ("lh", 2.05, .3), ("rh", 2.24, .3)],
                           moments=[dict(kind="whinny", at=.45, strength=1.0), dict(kind="hit", at=HIT, strength=1.0), dict(kind="exhale", at=HIT + .06, strength=.8), dict(kind="jingle", at=.3, strength=.6), dict(kind="jingle", at=HIT + .02, strength=1.0)])

    # ---- kick: the head goes down, the croup comes up, both hind legs shoot back
    T, HIT = 1.45, .55

    def buck(t, b):
        b.y += STAND
        ears(b, t, T, 43, 44 * bump(t, .0, .15, 1.0, 1.4), 0)
    keys = dict(pitch=[(0, 0), (.16, 2.2), (.40, -17), (HIT, -22), (.68, -17), (.92, -1), (1.02, 2.5), (1.3, 0)], hy=[(0, STAND), (.16, -.12), (.40, .22), (HIT, .33), (.68, .24), (.90, -.03), (1.02, -.10), (1.35, STAND)],
                hz=[(0, 0), (.16, .0), (.40, .17), (HIT, .20), (.7, .17), (.92, .05), (1.3, 0)], loin=[(0, 0), (.16, 11), (.36, 10), (HIT, -13), (.70, 5), (.95, 7), (1.3, 0)],
                neck=[(0, -2), (.14, 3), (.42, -30), (HIT, -34), (.72, -26), (.98, -4), (1.12, -8), (1.4, -2)], head=[(0, 0), (.42, 4), (HIT, 12), (.8, 4), (1.3, 0)], chest=[(0, 0), (.16, 0), (HIT, -5), (.95, 0)],
                neck_yaw=[(0, 0), (.4, 7), (HIT, 9), (.9, 0)], roll=[(0, 0), (HIT, -1.5), (.95, 0)])
    both = lambda k, d: quiet(k, .24 + d, .36 + d, .76 + d, .92 + d * 2, curl=[(.2, 0), (.36, 36), (HIT, -4), (.68, 30), (.88, 0)], tuck=[(.3, 0), (HIT, 26), (.7, 0)],
                              fy=[(.24, .1), (.41, .72), (HIT, .80), (.66, .74), (.80, .35), (.92, 0)], fz=[(.24, 0), (.41, .34), (HIT, -.80), (.66, -.05), (.80, .16), (.92, .1)])
    out["kick"] = lambda: act_clip(rig, "kick", Act(rig, T, keys, stand(lh=both("lh", 0), rh=both("rh", .012), lf={"blade": [(0, 0), (.5, -9), (.95, 0)]}, rf={"blade": [(0, 0), (.5, -9), (.95, 0)]}), buck, soft=.03), False,
                           Style(tail=lambda t: 4 + 14 * bump(t, .30, .48, .52, .75), loose=.45, stiff=3.5), steps=[("lh", .92, .85), ("rh", .944, .85)],
                           moments=[dict(kind="snort", at=.10, strength=.7), dict(kind="hit", at=HIT, strength=1.0), dict(kind="jingle", at=.4, strength=.8), dict(kind="jingle", at=.94, strength=1.0)])

    # ---- hit: struck on the near side; it throws its head up and gives a step
    T = .8

    def flinch(t, b):
        b.y += STAND
        ears(b, t, T, 44, 40 * bump(t, 0, .07, .35, .7), 0)
        b.jaw += 8 * bump(t, .03, .10, .22, .4)
    keys = dict(neck=[(0, -2), (.10, 11), (.24, 6), (.42, -5), (.75, -2)], head=[(0, 0), (.08, 13), (.24, -4), (.5, 0)], neck_yaw=[(0, 0), (.12, -15), (.35, -6), (.75, 0)], head_roll=[(0, 0), (.12, 9), (.35, -3), (.7, 0)],
                x=[(0, 0), (.13, -.075), (.38, -.045), (.75, 0)], roll=[(0, 0), (.12, 3.6), (.3, -.8), (.7, 0)], y=[(0, 0), (.12, -.055), (.32, .0), (.5, -.012), (.75, 0)], pitch=[(0, 0), (.12, 2.2), (.32, -1), (.7, 0)],
                loin_yaw=[(0, 0), (.13, 3), (.6, 0)], loin=[(0, 0), (.12, 4), (.5, 0)])
    p = _P["rf"]
    side = dict(x=[(.05, 0), (.22, -.12), (.50, -.12), (.70, 0)], y=[(.05, 0), (.14, .10), (.22, 0), (.50, 0), (.60, .07), (.70, 0)], pitch=[(0, 0), (.1, 24), (.22, 0), (.48, 0), (.57, 26), (.69, 0)],
                r=[(.03, 0), (.13, 1.7), (.22, 0), (.48, 0), (.6, 1.6), (.7, 0)], load=[(0, p), (.1, p - 14), (.21, p - 6), (.30, p + 12), (.45, p), (.7, p), (.76, p + 4), (.8, p)])
    out["hit"] = lambda: act_clip(rig, "hit", Act(rig, T, keys, stand(rf=side), flinch, soft=.02), False, Style(tail=0), steps=[("rf", .22, .5), ("rf", .70, .25)],
                          moments=[dict(kind="grunt", at=.04, strength=.8), dict(kind="jingle", at=.08, strength=.7)])

    # ---- jump: starts as the body rises (the game has already made the jump): the forelegs snap up, the hind legs push off behind, then it hangs as in `fall`
    T = .7

    def leap(t, b):
        ears(b, t, T, 45, -6, 0)
    AIR = dict(fl=(.60, .42), fr=(.66, .30), hl=(.34, .02), hr=(.40, .14))      # fetlocks in the air: up, forward, from where they stand
    keys = dict(y=[(0, -.07), (.10, .02), (.24, .05), (T, .02)], pitch=[(0, 5), (.12, 15), (.30, 13), (T, 4)], loin=[(0, 6), (.15, -7), (.4, 3), (T, 3)], chest=[(0, 0), (.2, 3), (T, 1)],
                neck=[(0, -3), (.13, 6), (.32, -8), (T, -5)], crest=[(0, 0), (.3, 6), (T, 4)], head=[(0, 0), (.13, -4), (.32, 5), (T, 2)])
    fl = lambda k, d, a: {**quiet(k, .0 + d, .09 + d, 5, 6), "fy": [(0, .05), (.15 + d, .72), (.34, .74), (T, a[0])], "fz": [(0, .02), (.15 + d, .16), (.34, .30), (T, a[1])], "r": [(0, .8), (.1, 1.9), (.4, 1.8), (T, 1.5)],
                          "curl": [(0, 14), (.15, 58), (.4, 50), (T, 36)], "blade": [(0, 3), (.2, 11), (T, 9)], "pitch": [(0, 24), (.04, 40), (.1, 20)], "load": [(0, _P[k] - 4), (.03, _P[k] - 22)]}
    hl = lambda k, d, a: {**quiet(k, .16 + d, .26 + d, 5, 6), "fy": [(.16, .05), (.29 + d, .20), (.47, .42), (T, a[0])], "fz": [(.16, -.40), (.29 + d, -.52), (.47, -.10), (T, a[1])], "curl": [(.16, 0), (.31, 40), (.5, 46), (T, 34)],
                          "z": [(0, HOME[k]["z"])], "pitch": [(.02, 0), (.16 + d, 52), (.25, 30)], "load": [(0, _P[k] + 13), (.03, _P[k] + 13), (.16, _P[k] - 26)]}
    out["jump"] = lambda: act_clip(rig, "jump", Act(rig, T, keys, stand(lf=fl("lf", .02, AIR["fl"]), rf=fl("rf", 0, AIR["fr"]), lh=hl("lh", 0, AIR["hl"]), rh=hl("rh", .02, AIR["hr"])), leap, soft=.03), False, Style(tail=lambda t: 34 * smooth(t, .0, .4)),
                                   moments=[dict(kind="takeoff", at=.04, strength=1.0), dict(kind="exhale", at=.12, strength=.8), dict(kind="jingle", at=.1, strength=.8)], wind=5)

    # ---- fall: in the air, the forelegs reach for the ground
    T = 1.2

    def air(t, b):
        ears(b, t, T, 46, 4, 6)
        s, c = math.sin(TAU * t / T), math.cos(TAU * t / T)
        b.y += .02 + .006 * (c - 1)
        b.pitch += 4 + 1.2 * s
        b.loin += 3 + 1.5 * s
        b.chest += 1
        b.neck += -5 - 1.6 * s
        b.crest += 4
        b.head += 2 + 1.2 * s
    hang = lambda k, a, f, c0: {"free": [(0, 1), (T, 1)], "fy": [(0, a[0]), (T * .5, a[0] - .05 * f), (T, a[0])], "fz": [(0, a[1]), (T * .5, a[1] + .09 * f), (T, a[1])], "r": [(0, 1.5), (T, 1.5)], "curl": [(0, c0), (T, c0)], "z": [(0, HOME[k]["z"])],
                                "blade": [(0, 9 if k[1] == "f" else 0), (T, 9 if k[1] == "f" else 0)]}
    out["fall"] = lambda: act_clip(rig, "fall", Act(rig, T, {}, stand(lf=hang("lf", AIR["fl"], 1, 36), rf=hang("rf", AIR["fr"], -1, 36), lh=hang("lh", AIR["hl"], -.8, 34), rh=hang("rh", AIR["hr"], .8, 34)), air), True,
                           Style(tail=34, swish=lambda t: 5 * math.sin(TAU * t / T)), wind=5)

    # ---- land: near fore, off fore, then the hind legs; the shoulders sink and push up again
    T = .75

    def touch(t, b):
        ears(b, t, T, 47, 4 * (1 - smooth(t, .2, .6)), 0)
    keys = dict(y=[(0, .02), (.06, -.03), (.17, -.155), (.30, -.13), (.55, -.02), (.70, STAND)], pitch=[(0, 4), (.05, 0), (.15, -7), (.27, -3), (.45, 1.5), (.68, 0)], loin=[(0, 3), (.16, 10), (.30, 8), (.6, 0)], chest=[(0, 1), (.15, -4), (.4, 1), (.65, 0)],
                neck=[(0, -5), (.07, 5), (.20, -14), (.42, -1), (.7, -2)], crest=[(0, 4), (.6, 0)], head=[(0, 2), (.07, -4), (.22, 7), (.6, 0)])

    def down(k, at, a, f0):
        p = _P[k]
        c = {"free": [(0, f0), (at, 0), (at + .04, -.4)], "fy": [(0, a[0] * .55), (at, .05)], "fz": [(0, a[1]), (at, .22 if k[1] == "f" else .1)], "r": [(0, 1.1), (at, .1), (at + .02, 0)], "curl": [(0, 26), (at, 0)], "z": [(0, HOME[k]["z"])],
             "load": [(0, p - 14), (at, p - 10), (at + .07, p + 21), (at + .20, p + 8), (at + .42, p)]}
        if k[1] == "f":
            c["blade"] = [(0, 11), (at, 7), (.3, -2), (.6, 0)]
        return c
    out["land"] = lambda: act_clip(rig, "land", Act(rig, T, keys, stand(lf=down("lf", .05, AIR["fl"], .55), rf=down("rf", .085, AIR["fr"], .75), lh=down("lh", .19, AIR["hl"], 1), rh=down("rh", .225, AIR["hr"], 1)), touch, soft=.025), False,
                           Style(tail=lambda t: 26 * (1 - smooth(t, .05, .5))), steps=[("lf", .05, 1.0), ("rf", .085, .95), ("lh", .19, .8), ("rh", .225, .8)],
                           moments=[dict(kind="landing", at=.05, strength=1.0), dict(kind="exhale", at=.13, strength=.9), dict(kind="jingle", at=.07, strength=1.0)])

    # ---- death: struck, the forelegs give way, it goes down on its knees, tips over and lands on its right side; the neck and then the legs follow
    T, BODY = 3.2, 1.30

    def dying(t, b):
        ears(b, t, T, 49, 34 * bump(t, .02, .15, .8, 1.6) + 10 * smooth(t, 1.4, 2.2), 0)
        b.jaw += 9 * bump(t, .1, .25, .7, 1.2) + 5 * smooth(t, 1.5, 2.1)
        last = math.sin(TAU * (t - 1.9) / 1.0) * bump(t, 1.9, 2.1, 2.5, 2.9)       # the last breath
        b.y += .012 * last
        b.chest += .8 * last
    keys = dict(y=[(0, STAND), (.14, -.035), (.40, -.24), (.70, -.72), (.95, -.86), (1.12, -1.02), (BODY, -1.315), (BODY + .10, -1.27), (BODY + .24, -1.315), (T, -1.315)],
                x=[(0, 0), (.4, .02), (.75, -.02), (1.0, -.18), (BODY, -.52), (BODY + .25, -.55), (T, -.55)], z=[(0, 0), (.14, -.05), (.45, .02), (.8, .10), (BODY, .06), (T, .06)],
                pitch=[(0, 0), (.13, 2.4), (.42, -9), (.72, -11), (1.02, -4), (BODY, 0), (T, 0)], roll=[(0, 0), (.45, 2), (.78, 11), (1.05, 42), (BODY, 87), (BODY + .10, 83), (BODY + .26, 87), (T, 87)], yaw=[(0, 0), (.8, 3), (BODY, 6), (T, 6)],
                loin=[(0, 0), (.45, 8), (.8, 14), (BODY, 6), (T, 4)], loin_roll=[(0, 0), (.8, -4), (1.1, -10), (BODY, -5), (BODY + .3, 0), (T, 0)], chest_roll=[(0, 0), (.9, 4), (BODY, 0), (T, 0)],
                neck=[(0, -2), (.12, 14), (.40, 2), (.70, -16), (.95, 6), (1.2, 10), (BODY + .25, -6), (BODY + .5, -14), (T, -14)], crest=[(0, 0), (.7, 6), (1.2, -8), (T, 0)],
                neck_yaw=[(0, 0), (.4, -6), (.8, 10), (1.12, 30), (BODY + .05, 10), (BODY + .23, -17), (BODY + .33, -13), (BODY + .45, -17), (T, -17)],
                head=[(0, 0), (.12, 12), (.4, -4), (.75, 14), (1.1, -8), (BODY + .3, 4), (T, 8)], head_yaw=[(0, 0), (1.1, 8), (BODY + .23, -8), (BODY + .34, 0), (BODY + .5, -5), (T, -5)], head_roll=[(0, 0), (1.1, 4), (BODY + .3, 0), (T, 0)])
    LIE = dict(lf=(-.465, .10, .40), rf=(-.09, .26, .02), lh=(-.475, .10, .24), rh=(-.04, .08, -.10))      # where the fetlocks rest, in the lying trunk's own frame
    # the forelegs fold at the knee and the cannons go flat on the ground; then all four are pushed out to the side the horse falls away from
    knee = lambda k, d: {"free": [(.22 + d, 0), (.42 + d, 1), (T, 1)], "fx": [(0, 0), (.8, 0), (1.05, .05 if k == "lf" else 0), (BODY + .30, LIE[k][0] * .75), (BODY + .52, LIE[k][0]), (T, LIE[k][0])],
                         "fy": [(.22 + d, .05), (.45 + d, .42), (.70, .72), (1.0, .74), (BODY + .1, .5), (BODY + .5, LIE[k][1]), (T, LIE[k][1])], "fz": [(.22 + d, 0), (.45 + d, -.16), (.70, -.24), (1.0, -.10), (BODY + .1, .3), (BODY + .5, LIE[k][2]), (T, LIE[k][2])],
                         "r": [(.18 + d, 0), (.42 + d, 1.6), (.7, 1.75), (1.0, 1.5), (BODY + .5, 1.0), (T, 1.0)], "curl": [(.2, 0), (.45, 40), (.75, 62), (1.1, 40), (BODY + .5, 22), (T, 22)], "tuck": [(.4, 0), (.75, 8), (1.2, 0)],
                         "blade": [(0, 0), (.6, -4), (1.0, 6), (T, 4)], "pitch": [(.1, 0), (.24 + d, 40)], "load": [(0, _P[k]), (.12, _P[k] - 6), (.22 + d, _P[k] + 18)], "z": [(0, HOME[k]["z"])]}
    hock = lambda k, d: {"free": [(.88 + d, 0), (1.16 + d, 1), (T, 1)], "fx": [(0, 0), (.95, 0), (1.15, .10 if k == "rh" else 0), (BODY + .32, LIE[k][0] * .7), (BODY + .58, LIE[k][0]), (T, LIE[k][0])], "fy": [(.8, .60), (1.0, .66), (1.09, .82 if k == "rh" else .58), (1.16, .84 if k == "rh" else .52), (BODY + .15, .46 if k == "rh" else .34), (BODY + .55, LIE[k][1]), (T, LIE[k][1])],
                         "fz": [(.8, .35), (1.16, .42), (BODY + .15, .40), (BODY + .55, LIE[k][2]), (T, LIE[k][2])], "curl": [(.8, 0), (1.2, 30), (BODY + .6, 16), (T, 16)], "load": [(0, _P[k]), (.5, _P[k] + 14), (.88, _P[k] + 22)],
                         "z": [(0, HOME[k]["z"]), (.40 + d, HOME[k]["z"]), (.62 + d, HOME[k]["z"] + .30)], "y": [(.40 + d, 0), (.50 + d, .05), (.62 + d, 0)], "pitch": [(.7, 0), (1.0, 20)]}
    out["death"] = lambda: act_clip(rig, "death", Act(rig, T, keys, stand(lf=knee("lf", .05), rf=knee("rf", 0), lh=hock("lh", 0), rh=hock("rh", .06)), dying, soft=.03), False, Style(tail=0),
                                    steps=[("rf", .62, .7), ("lf", .66, .7)], moments=[dict(kind="grunt", at=.05, strength=.9), dict(kind="knees", at=.68, strength=.7), dict(kind="bodyfall", at=BODY, strength=1.0), dict(kind="jingle", at=BODY, strength=1.0),
                                                                                    dict(kind="headfall", at=BODY + .23, strength=.6), dict(kind="exhale", at=2.4, strength=.8)])

    # ---- rise: from where `death` left it: the head and neck first, up onto the breast, the forelegs out in front, then the push of the hind legs
    T = 2.8

    def rising(t, b):
        ears(b, t, T, 50, 10 * (1 - smooth(t, .1, .6)), 4)
        b.jaw += 5 * (1 - smooth(t, 0, .4))
    keys = dict(y=[(0, -1.315), (.18, -1.27), (.35, -1.15), (.60, -1.0), (.85, -.96), (1.25, -.78), (1.62, -.52), (2.02, -.01), (2.25, -.045), (2.7, STAND)], x=[(0, -.55), (.35, -.46), (.85, -.10), (1.3, 0), (T, 0)], z=[(0, .06), (.85, .02), (1.3, -.06), (1.65, .06), (2.05, .02), (2.6, 0)],
                pitch=[(0, 0), (.85, 4), (1.32, 23), (1.62, 17), (2.02, -3.5), (2.35, .5), (2.7, 0)], roll=[(0, 87), (.35, 66), (.85, 10), (1.2, 2), (1.6, 0), (T, 0)], yaw=[(0, 6), (1.0, 0), (T, 0)],
                loin=[(0, 4), (.85, 14), (1.5, 15), (2.0, 3), (2.6, 0)], loin_roll=[(0, 0), (.45, 7), (1.0, 0), (T, 0)],
                neck=[(0, -14), (.30, 10), (.85, 12), (1.25, 16), (1.62, -16), (2.02, 2), (2.35, -4), (T, -2)], crest=[(0, 0), (1.2, 4), (2.4, 0)], neck_yaw=[(0, -17), (.28, 14), (.8, 5), (1.3, 0), (T, 0)],
                head=[(0, 8), (.3, 0), (1.2, -10), (1.62, 6), (2.1, -2), (2.6, 0)], head_yaw=[(0, -5), (.3, 5), (.9, 0), (T, 0)])

    def out_front(k, at, dz):
        p, L = _P[k], LIE[k]
        return {"free": [(0, 1), (at - .22, 1), (at, 0), (at + .05, -.4)], "fx": [(0, L[0]), (.16, L[0] * .5 + (.06 if k == "rf" else 0)), (.40, .06), (.75, 0), (T, 0)], "fy": [(0, L[1]), (.18, .50), (.40, .86), (.8, .92), (at - .1, .82), (at, .6)], "fz": [(0, L[2]), (.40, .1), (.8, .05), (at - .1, .50), (at, .55)],
                "r": [(0, 1.0), (.6, 1.6), (at, .9), (1.4, .2), (1.6, 0), (2.28, 0), (2.42, 1.5), (2.56, 0)], "curl": [(0, 22), (.6, 56), (at - .1, 22), (at, 0)], "blade": [(0, 4), (.6, 5), (at, 12), (1.7, 4), (2.3, 0)],
                "z": [(0, HOME[k]["z"] + dz), (2.22 + (.16 if k == "rf" else 0), HOME[k]["z"] + dz), (2.48 + (.16 if k == "rf" else 0), HOME[k]["z"])], "y": [(2.22 + (.16 if k == "rf" else 0), 0), (2.34 + (.16 if k == "rf" else 0), .08), (2.48 + (.16 if k == "rf" else 0), 0)],
                "load": [(0, p), (at - .05, p - 8), (at + .15, p + 8), (1.6, p + 20), (2.0, p + 4), (2.6, p)]}

    def gather(k, at, dz, back):
        p, L = _P[k], LIE[k]
        return {"free": [(0, 1), (at - .25, 1), (at, 0), (at + .05, -.4)], "fx": [(0, L[0]), (.18, L[0] * .5 + (.10 if k == "rh" else 0)), (.40, .10 if k == "rh" else .02), (.75, 0), (T, 0)], "fy": [(0, L[1]), (.18, .40), (.4, .96), (.62, 1.04), (.8, 1.0), (at, .84)], "fz": [(0, L[2]), (.4, .4), (.8, .52), (at, .5)], "curl": [(0, 16), (.6, 30), (at, 0)],
                "z": [(0, HOME[k]["z"] + dz), (back, HOME[k]["z"] + dz), (back + .25, HOME[k]["z"])], "y": [(back, 0), (back + .11, .07), (back + .25, 0)], "pitch": [(0, 0), (back - .06, 0), (back + .08, 28), (back + .24, 0)],
                "load": [(0, p), (at, p + 5), (1.6, p + 24), (1.95, p + 2), (back + .25, p), (back + .33, p + 6), (T, p)]}
    out["rise"] = lambda: act_clip(rig, "rise", Act(rig, T, keys, stand(lf=out_front("lf", 1.08, .34), rf=out_front("rf", 1.28, .20), lh=gather("lh", .98, .34, 2.10), rh=gather("rh", 1.06, .40, 2.28)), rising, soft=.03), False,
                                   Style(tail=0, swish=lambda t: 9 * flick(t, 2.0, .7)), steps=[("lf", 1.08, .6), ("rf", 1.28, .6), ("lh", 2.35, .4), ("rh", 2.53, .4), ("lf", 2.48, .3), ("rf", 2.64, .3)],
                                   moments=[dict(kind="grunt", at=.15, strength=.5), dict(kind="jingle", at=.8, strength=.7), dict(kind="exhale", at=1.55, strength=.9), dict(kind="jingle", at=2.0, strength=.9), dict(kind="snort", at=2.4, strength=.8)])

    # ---- out of the stride: art/anim/running.py
    if "leap" in want:
        out["leap"] = lambda: running.leap(rig, act_clip, stand, ears, R_PASTERN, HOME)
    for way, side in (("left", 1), ("right", -1)):
        if f"leap_{way}" in want:
            def out_of_a_turn(way=way, side=side):
                c = turning.lean_over(running.leap(rig, act_clip, stand, ears, R_PASTERN, HOME), side, turning.at(R.HORSE["turns"]["lean"], 10))
                c.name = f"leap_{way}"
                return c
            out[f"leap_{way}"] = out_of_a_turn
    for name, c in running.stops(rig, HOME, R_PASTERN, act_clip, stand, ears, want).items():
        out[name] = lambda c=c: c
    return out


NAMES = ("leap", "land_run", "land_run_slow", "land_run_fast", "stop_short", "death", "rise", "rear", "kick", "hit", "jump", "fall", "land", "stop", "idle", "idle_look", "idle_graze", "idle_winded", "alert", "walk", "walk_back", "strafe_left", "strafe_right", "strafe_fore_left", "strafe_fore_right", "strafe_back_left", "strafe_back_right",
         "trot", "trot_slow", "trot_fast", "canter", "canter_slow", "canter_fast", "gallop", "gallop_slow", "turn_left", "turn_right", "turn_left_slow", "turn_right_slow", "leap_left", "leap_right",
         "canter_off", "canter_off_slow", "canter_off_fast", "gallop_off", "gallop_off_slow", "land_run_off", "land_run_off_slow", "land_run_off_fast", "wade", "wade_left", "wade_right", "swim", "swim_left", "swim_right", "tread",
         *write_blends.clips(), *herd.NAMES, *feeding.NAMES, *taming.NAMES)


def build(rig, want=NAMES):
    for k, leg in rig.legs.items():
        _P[k] = leg.pastern
    out = {}
    out.update(moving(rig, want))
    out.update(idles(rig, want))
    out.update(acts(rig, want))
    out.update(taming.build(rig, want, sys.modules[__name__]))
    out.update(feeding.build(rig, want, sys.modules[__name__]))
    out.update(herd.build(rig, want, sys.modules[__name__]))
    return out


def _one(a):
    path, name = a
    c = build(R.Rig(path), (name,))[name]
    c.gait = None                                    # holds functions: not for sending between processes
    return c


def build_all(path, names=NAMES, workers=3):
    """Every clip in its own process."""
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(workers) as ex:
        return dict(zip(names, ex.map(_one, [(path, n) for n in names])))
