# SPDX-License-Identifier: MIT
"""A rider who braces: on a wide, hard back on many quick legs, which never swings like a horse's but shakes. Feet wide on the shell's shoulders, the left hand on the grip ahead of the seat. The hips are part
of the shell; the chest comes after it and the head last, so every step runs up through the rider. The right hand lies on the thigh while the animal stands or walks and goes out for balance where it runs,
turns hard or strikes. For the animal's own blows there is a part each: they lean into a claw's, and fold down to the side where the sting comes over their head.

The description, "seat": "brace": true, "grip": where the left hand holds on. rider.others() asks here for an animal that has it."""
import copy
import types

import numpy as np

import rider as R


PALM = np.array([-.012, .030, -.070])                                                  # where the wrist is when the palm lies on the grip


def seat(st, x, y, z):
    """That much to the right, up and ahead, as the seat lies."""
    return np.einsum("nab,nb->na", st.M[:, :3, :3], np.column_stack(np.broadcast_arrays(x, y, z, np.zeros(st.n))[:3]))


def rested(a, loop):
    """A turn without its mean, or without where it began."""
    return a - (a[:-1].mean() if loop else a[0])


def brace(st, down=0.0, out=0.0, late=9.0, shake=1.0, seed=5, look=.6, breaths=2, low=0.0):
    """down: degrees the chest leans ahead of upright. low: degrees the whole trunk goes down over the grip, from the hips. out: 0 the right hand lies on the thigh, 1 the arm is out for balance.
    late: how soon the chest follows (rad/s). shake: how much of the seat's own travel runs up into chest and head."""
    sc = R.Score(st)
    ones = np.ones(st.n)
    out = np.clip(out * ones, 0, 1)
    p, w, r = st.soft(st.pitch, .012), st.soft(st.yaw, .012), st.soft(st.roll, .012)
    sc.pp += 1 + .35 * down + p                                                      # the hips are held by knees and feet: they do all the shell does
    sc.py += w
    sc.pr += r
    sc.cp += 7 + down + .55 * p + 1.1 * shake * rested(st.follow(p, late, .35), st.loop)
    sc.cy += .7 * st.follow(w, late, .40)
    sc.cr += .4 * r + 1.0 * shake * rested(st.follow(r, late, .35), st.loop)
    sc.hp += -1 + .45 * down + .5 * shake * rested(st.follow(p, .65 * late, .40), st.loop)
    sc.hy += .4 * st.follow(w, .6 * late, .45)
    sc.hr += .45 * shake * rested(st.follow(r, .65 * late, .40), st.loop)
    if st.n > 2:                                                                     # sideways and up and down: the chest stays behind for a moment, the waist takes it up
        side = st.dip[:, 0] - (st.follow(st.dip[:, 0], late, .5))
        high = st.dip[:, 1] - (st.follow(st.dip[:, 1], 1.4 * late, .5))
        sc.cr += 95 * shake * side
        sc.hr -= 40 * shake * st.soft(side, .02, .05)
        sc.slump += 110 * shake * high
        sc.hp += 60 * shake * st.soft(high, .02, .06)
        sc.shrug += 45 * shake * np.abs(high)
    bows(sc, low)
    sc.arch += 3
    sc.shrug += 2 + 3 * out
    sc.knee = np.array([.62, .30, 1.0])                                              # ahead and out: the thighs lie on the seat, the shins go down the flank to the foot rests
    sc.heel += -2
    sc.reach += 5
    sc.hand[-1] = st.at(np.array(R.SEAT["grip"]) + PALM)
    sc.elbow[-1] = np.array([-.80, -.42, -.30])
    if out.any():
        free(sc, out)
    R.alive(sc, max(st.t[-1], .1), breaths, .9, look, seed)
    return sc


def bows(sc, low):
    """The whole trunk that many degrees ahead, out of the hips: the weight goes over the grip, the arm that holds on bends, the eyes stay ahead."""
    sc.pp += .85 * low
    sc.cp += 1.12 * low
    sc.hp += .30 * low
    k = low / 20 * np.ones(sc.seat.n)
    sc.pelvis += seat(sc.seat, 0, -.008 * k, .020 * k)
    sc.elbow[-1] = np.array([-.80, -.42, -.30]) + np.outer(np.clip(k, 0, 1), [-.15, .30, -.25])


def jolts(sc, k=1.0, push=None):
    """Every time the feet take the weight it goes through them once: the seat pushes up into the hips, the waist folds, the shoulders jump, the head nods last."""
    st = sc.seat
    push = np.clip(rested(st.push(.016) if push is None else push, st.loop), -1.2, 1.2) * k
    hips, chest, head = st.follow(push, 34, .40), st.follow(push, 24, .32), st.follow(push, 16, .32)
    sc.pp += 3.0 * hips
    sc.slump += 9 * chest
    sc.cp += 5.5 * chest
    sc.shrug += 9 * np.clip(chest, -.4, 2)
    sc.hp += 6.5 * head
    sc.pelvis += seat(st, 0, -.012 * hips, 0)
    sc.elbow[-1] = np.asarray(sc.elbow[-1]) + np.outer(chest, [-.30, .35, 0])


def free(sc, out, x=.60, y=.44, z=.03, spring=8.5, much=1.35, most=.10):
    """The right arm out for balance, `out` 0 .. 1 of it: it hangs in the air, so what the shell does reaches it last."""
    st = sc.seat
    base = st.sit + seat(st, x, y, z)
    if st.n > 2:
        swing = np.column_stack([st.follow(base[:, i], spring, .32) for i in range(3)])
        base = base + most * np.tanh(much * (swing - base) / most)
    sc.hand[1] = base
    sc.on[1] = np.minimum(out, 1) * np.ones(st.n)
    sc.own[1] = np.ones(st.n)
    sc.elbow[1] = np.array([.35, -.80, -.45])
    if sc.palm is None:
        sc.palm = {-1: np.zeros(st.n), 1: np.zeros(st.n)}
    sc.supple = .05
    return sc


def rest(st, stride, T=None):
    """It stands. Upright and easy, one hand on the grip, the other one on the thigh; the eyes go round."""
    sc = brace(st, 0, 0, 7.0, 1.4, 3, 1.7)
    w = R.wander(T or max(st.t[-1], .1), 9, (1, 2))(st.t)
    sc.on[1] = np.zeros(st.n)
    sc.pr += 1.2 * w
    sc.cr += 1.6 * w
    sc.hr -= 1.0 * w
    sc.pelvis += seat(st, .005 * w, 0, 0)
    return sc


def wary(st, stride):
    """The animal rears up before something: closer to the grip, eyes ahead."""
    sc = brace(st, 9, 0, 8.0, 1.5, 3, .8, 3)
    sc.on[1] = np.zeros(st.n)
    return sc


def walk(st, stride):
    """Eight feet, a small shake with each pair: the hips take it, the shoulders roll after it."""
    sc = brace(st, 2, 0, 8.0, 1.9, 5, .9, 1, low=6)
    jolts(sc, .8)
    sc.on[1] = np.zeros(st.n)
    return sc


def runs(low, late, floats=.012):
    def part(st, stride):
        """The run: low over the grip and holding on, knees tight, everything above the hips late, each step a jolt, the free arm thrown about for balance."""
        sc = brace(st, 4, 1, late, 1.6, 13, .4, 3, low=low)
        jolts(sc)
        free(sc, np.ones(st.n), **SWINGS)
        light = np.clip(st.soft(-st.push(), .02), 0, 1)
        sc.pelvis += light[:, None] * [0, floats, 0]
        sc.knee = np.array([.48, .30, 1.0])
        sc.heel += 3 * np.clip(st.push(), -1, 1)
        sc.give = 1.25
        return sc
    return part


def swim(calm):
    def part(st, stride):
        """In the water: the free hand stays up and dry, over the thigh."""
        sc = brace(st, 6, .55, 6.0, 1.6, 17, .9, 3)
        sc.shrug += 3
        sc.pelvis[:, 1] += .010 * calm
        return sc
    return part


STEP, PACE = .2667, .3333                                                            # seconds between two jolts of the run and of the walk, at any speed
SWINGS = dict(x=.60, y=.42, z=-.06, spring=7.0, much=2.6, most=.17)


def turns(part, side, deep=1.0, out=1.0):
    def turning(st, stride):
        """In a turn, side 1 to the right: the shell turns flat, so the rider leans in on their own; hips to the inside, the free arm out on the far side or low on the near one."""
        sc = part(st, stride)
        sc.pr -= side * 9 * deep
        sc.cr -= side * 18 * deep
        sc.hr -= side * 3 * deep                                                     # the head stays nearly level and looks where it goes
        sc.hy += side * 24 * deep
        sc.cy += side * 8 * deep
        sc.py += side * 3 * deep
        sc.pelvis = sc.pelvis + seat(st, side * .030 * deep, 0, 0)
        was = np.max(sc.on[1])
        if out > was:
            free(sc, out * np.ones(st.n), .60 + .06 * deep * (side < 0), .44 + (.12 if side < 0 else -.12) * deep, .03 - .04 * side * deep)
        elif was:
            sc.hand[1] = sc.hand[1] + seat(st, .06 * deep * (side < 0), (.12 if side < 0 else -.12) * deep, -.02 * side * deep)
        return sc
    return turning


def once(st, down=0.0, shake=1.2):
    """The seat for a single move, that begins and ends as at rest."""
    sc = brace(st, down, 0, 8.0, shake, 3, .5)
    sc.on[1] = np.zeros(st.n)
    return sc


def stop(st, stride):
    """All eight feet hold at once: the hips stop with the shell, the chest goes on over the grip, comes back, and the arm sinks on the thigh."""
    sc = once(st)
    t = st.t
    ahead = R.keyed(t, (0, .55), (.20, 1), (.54, -.30), (.92, 0), (9, 0))
    late = st.follow(ahead, 14, .5)
    bows(sc, 34 * ahead)
    sc.pelvis += seat(st, 0, .015 * np.clip(ahead, 0, 1), .020 * ahead)
    sc.hp += 13 * late
    sc.slump += 8 * np.clip(ahead, 0, 1)
    sc.cr -= 3 * late
    free(sc, 1 - R.smooth_all(t, .60, 1.05), y=.46, z=-.06)
    sc.hand[1] = sc.hand[1] + seat(st, 0, .14 * np.clip(late, 0, 1), -.20 * np.clip(late, 0, 1))     # it flies up behind as the trunk goes down
    return sc


def jump(st, stride):
    """Up: pressed down into the knees, then stretched, out of the seat in the air, the arm high."""
    sc = once(st, 6)
    t = st.t
    end = t[-1]
    k = R.keyed(t, (0, .3), (.16, 1), (end, 1))
    push = R.keyed(t, (0, .5), (.10, 1), (.24, 0), (end, 0))
    calm = R.keyed(t, (0, 0), (.55, 0), (1.0, 1), (end, 1))
    sc.pp += 9 * k - .35 * st.pitch
    sc.cp += 16 * k - 6 * calm + 7 * push
    sc.hp += -5 * k + 6 * push
    sc.slump += 7 * push
    sc.arch += 5 * k
    sc.pelvis = sc.pelvis * .85 + st.soft(st.sit, .10) * .15 + seat(st, 0, .062 * k, -.012 * k)
    sc.heel += 4 * k
    free(sc, R.keyed(t, (0, .5), (.18, 1), (end, 1)), .60, .56, .02)
    sc.hand[1] = sc.hand[1] + seat(st, .02 * np.sin(R.TAU * t / .9) * calm, .035 * np.sin(R.TAU * t / .9 + 1) * calm, 0)
    return sc


def land(st, stride):
    """The knees take it, the chest comes down over the grip, the arm drops, and up again."""
    sc = once(st, 4)
    t = st.t
    k = R.keyed(t, (0, 1), (.10, .8), (.26, .1), (.45, 0), (9, 0))
    hit = R.keyed(t, (0, 0), (.04, 0), (.17, 1), (.25, 1), (.62, 0), (9, 0))
    late = st.follow(hit, 15, .5)
    sc.pp += 9 * k + 8 * hit
    sc.cp += 14 * k + 24 * late
    sc.hp += -4 * k + 10 * late
    sc.slump += 12 * hit
    sc.shrug += 6 * late
    sc.pelvis += seat(st, 0, .062 * k - .012 * hit, -.012 * k + .010 * hit)
    sc.heel += 5 * hit
    free(sc, 1 - R.smooth_all(t, .55, 1.0), .60, .48, .04)
    sc.hand[1] = sc.hand[1] + seat(st, 0, .10 * k - .13 * late, .06 * late)
    return sc


def land_run(st, stride):
    return R.mixed(land(st, stride), runs(13, 9.0)(st, stride), R.smooth_all(st.t, .20, .52))


def hit(st, stride):
    """Something struck it: thrown aside once, and caught at the grip."""
    sc = once(st)
    t = st.t
    k = R.keyed(t, (0, 0), (.12, 1), (.30, -.4), (.55, 0), (9, 0))
    late = st.follow(k, 13, .4)
    sc.cr += 17 * late
    sc.pr += 5 * late
    sc.cp += 13 * np.abs(late)
    sc.hr += 9 * st.follow(k, 9, .4)
    return free(sc, R.keyed(t, (0, 0), (.12, .8), (.40, .8), (.75, 0), (9, 0)))


# what the rider does while it strikes: seconds, and degrees the chest goes down and to the right (mounts/drafts/scorpion.json "film" "braces" shows the same on the film's rider)
def blow(name, gait=None):
    """gait: the blow comes out of the "run" or the "walk", whose seat it keeps (runs(), walk()), with its jolts. Where in its stride the animal is nobody knows
    here, so the seat itself doesn't bob; the shell does that under them, two centimetres up and down."""
    def part(st, stride):
        t = st.t
        if gait is None:
            sc = once(st, 0, 1.0)
        elif gait == "walk":
            sc = brace(st, 2, 0, 8.0, 1.9, 5, .9, 1, low=6)
            jolts(sc, .5, push=np.sin(2 * np.pi * t / PACE))
            sc.on[1] = np.zeros(st.n)
        else:
            sc = brace(st, 4, 1, 9.5, 1.6, 13, .4, 3, low=15)
            jolts(sc, push=np.sin(2 * np.pi * t / STEP))
            free(sc, np.ones(st.n), **SWINGS)
            sc.knee = np.array([.48, .30, 1.0])
            sc.give = 1.25
        b = R.ANIMAL["film"]["braces"][name]
        down, over = (R.keyed(t, *b[k], (99, b[k][-1][1])) if k in b else np.zeros(st.n) for k in ("down", "over"))
        d, o = st.soft(down, .03), st.soft(over, .03)
        far = np.abs(b["down"][-1][0])
        deep = np.clip(d / 60, 0, 1.4)                                               # 0 .. 1: folded over the grip (only under the sting)
        sc.pp += .30 * d
        sc.pr -= .35 * o
        sc.cp += (1 - .10 * deep) * d
        sc.cr -= o * (1 - .35 * deep)
        sc.cy += .55 * o * deep
        sc.hp += .62 * d + 12 * deep
        sc.hr -= .5 * o
        sc.hy += .35 * o * deep
        sc.slump += 9 * deep + .16 * np.clip(d, 0, 20)
        sc.shrug += 5 * deep
        sc.pelvis += seat(st, .015 * deep, 0, -.035 * deep)
        sc.elbow[-1] = np.asarray(sc.elbow[-1]) * (1 - np.clip(deep, 0, 1))[:, None] + np.array([-1.0, .10, -.25]) * np.clip(deep, 0, 1)[:, None]
        if gait != "run":
            free(sc, R.keyed(t, (0, 0), (.22, 1), (far - .22, 1), (far + .08, 0), (99, 0)))
        under = np.clip(deep, 0, 1)
        sc.hand[1] = sc.hand[1] + seat(st, .08 * under, -.40 * under, .22 * under)          # under the tail the arm goes out low
        return sc
    return part


def guards(way, struck=False, ends=True):
    def part(st, stride):
        """Behind its claws: down over the grip with it, chin low, looking out over the upper claw. way: how far, over the seconds."""
        t = st.t
        k = R.keyed(t, *way, (99, way[-1][1])) if way else np.ones(st.n)
        k = st.soft(k, .02) if way else k
        sc = brace(st, 7 * k, 0, 8.0, 1.5, 3, .6, 2, low=25 * k)
        sc.on[1] = np.zeros(st.n)
        sc.hp -= 7 * k
        sc.shrug += 6 * k
        sc.slump += 5 * k
        if struck:                                                                   # the blow goes through claws and shell into them: pressed down on the grip, thrown up, and down again
            blow = R.keyed(t, (0, 0), (.10, 1), (.26, -.45), (.46, .1), (.58, 0), (99, 0))
            late = st.follow(blow, 20, .45)
            sc.pp += 6 * blow
            sc.cp += 15 * late
            sc.slump += 10 * np.clip(late, 0, 1)
            sc.hp += 12 * st.follow(blow, 13, .4)
            sc.shrug += 7 * np.clip(late, 0, 1)
            sc.cr += 5 * late
            sc.pelvis += seat(st, 0, -.012 * blow, .02 * blow)
        return sc
    part.stays = not ends
    return part


def leans(side):
    def part(st, stride):
        """Out of the sting's way, side 1 to the right: hips across the seat, the trunk down beside it, hanging from the hand on the grip, eyes on the sting; and up again."""
        sc = once(st, 3)
        t = st.t
        k = st.soft(R.keyed(t, (0, 0), (.05, .12), (.17, 1.04), (.24, 1), (.66, 1), (.96, 0), (9, 0)), .012)
        sc.pr -= side * 30 * k
        sc.cr -= side * 56 * k
        sc.cp += 12 * k
        sc.cy -= side * 10 * k                                                       # the chest turns up to it
        sc.hr += side * 24 * k
        sc.hy -= side * 30 * k
        sc.hp -= 12 * k
        sc.shrug += 5 * k
        sc.pelvis = sc.pelvis + seat(st, side * .10 * k, -.02 * k, -.01 * k)
        sc.heel += 3 * k
        free(sc, np.clip(1.15 * k, 0, 1), .74 if side > 0 else .11, .16 if side > 0 else .17, .05 if side > 0 else .40)      # to the left the right hand takes the grip as well
        sc.elbow[-1] = np.array([-.80, -.42, -.30]) + np.outer(np.clip(k, 0, 1), [.20, .25, 0] if side > 0 else [-.35, .10, -.2])
        return sc
    return part


def stabbed(side):
    def part(st, stride):
        """It comes down on side (1 the right) and they are still there: a look up, too late; thrown over to the other side, and hanging on."""
        sc = once(st, 2)
        t = st.t
        sees = R.keyed(t, (0, 0), (.26, 0), (.46, 1), (.68, 1), (.80, 0), (9, 0))
        blow = st.soft(R.keyed(t, (0, 0), (.68, 0), (.78, 1), (.98, .85), (1.32, 0), (9, 0)), .01)
        late = st.follow(blow, 15, .45)
        sc.hp -= 18 * sees
        sc.hy += side * 24 * sees
        sc.shrug += 8 * sees + 6 * blow
        sc.cp += -4 * sees + 24 * late
        sc.pr += side * 16 * blow
        sc.cr += side * 44 * late
        sc.hr += side * 20 * st.follow(blow, 11, .4)
        sc.hp += 16 * late
        sc.slump += 12 * np.clip(late, 0, 1)
        sc.pelvis = sc.pelvis + seat(st, -side * .05 * blow, -.01 * blow, 0)
        return free(sc, R.keyed(t, (0, 0), (.30, 0), (.50, .7), (.78, 1), (1.0, 1), (1.34, 0), (9, 0)), .66, .40, .02)
    return part


def stuck(st, stride):
    """Just got on, and it heaves against its own tail: low over the grip, the arm out, shaken with every pull."""
    sc = brace(st, 6, 1, 7.0, 1.9, 13, .7, 4, low=13)
    jolts(sc)
    return free(sc, np.ones(st.n), x=.45, y=.32, z=.08, spring=7.0, much=2.2, most=.15)


def comes_free(st, stride):
    """The sting tears loose: the shell drops back under them, the chest goes on over the grip, then back with the tail."""
    sc = brace(st, 6, 0, 8.0, 1.6, 13, .5, 2, low=13 * (1 - R.smooth_all(st.t, .85, 1.25)))
    t = st.t
    ahead = R.keyed(t, (0, 0), (.48, -.25), (.64, 1), (.92, -.35), (1.25, 0), (9, 0))
    late = st.follow(ahead, 15, .5)
    bows(sc, 26 * np.clip(ahead, -.4, 1))
    sc.hp += 13 * late
    sc.slump += 8 * np.clip(late, 0, 1)
    return free(sc, 1 - R.smooth_all(t, .92, 1.28), x=.45, y=.38, z=.08, much=2.2, most=.15)


comes_free.stays = True                                                              # begins as in `stuck`, ends at rest


def bare(part, flies=1.0, low=9.0):
    """The same without a saddle, as in the fight for a wild one: lower by as much as a saddle is thick, both hands on the edge of the plate ahead. The right one comes off only where that arm is flung
    out (`flies`: how much of that stays); who hangs over to one side holds on nearer the middle. The description, "film": "bare": how much lower, how much
    further out the feet (the shell is wider there), and where the right hand holds on."""
    def mine(st, stride):
        sc, q = part(st, stride), R.ANIMAL["film"]["bare"]
        down = seat(st, 0, -q["lower"], 0)
        sc.pelvis = sc.pelvis + down
        sc.toe = {s: v + down + seat(st, s * q["out"], 0, 0) for s, v in sc.toe.items()}
        bows(sc, low)
        over = np.clip(sc.cr / 56, -1, 1)                                            # + to the left
        off = np.clip(sc.on[1] * sc.own[1] * flies, 0, 1)
        away = np.asarray(sc.hand[1]) + down
        for s in (-1, 1):
            x = s * q["edge"][0] - s * (q["edge"][0] + .05) * np.clip(s * over, 0, 1)
            sc.hand[s] = st.at(np.array([0, *q["edge"][1:]]) + PALM * [0, 1, 1]) + seat(st, x + s * .012, 0, 0)
        sc.hand[1] = sc.hand[1] + (away - sc.hand[1]) * off[:, None]
        sc.on[1], sc.own[1] = np.ones(st.n), off
        sc.elbow[1] = np.array([.80, -.42, -.30]) + np.outer(off, [-.45, -.38, -.15])
        if sc.palm is None:
            sc.palm = {-1: np.zeros(st.n), 1: np.zeros(st.n)}
        sc.supple = .05
        return sc
    mine.stays = getattr(part, "stays", False)
    return mine


def blow_in(q):
    """The hands where they come down first and where they pull and stay, on the model at rest: the plate's edge."""
    x, y, z = q["edge"]
    return (-x, y, z), (x, y, z), (-.44, y - .06, z - .20), (-.44, y - .07, z - .52)


# Up onto a wild one, from the left, while its sting is stuck: both feet push off, the hands come down on the plate's edge and stay there, the far leg goes over behind them. See mount.up().
NEAR = ((.32, -.93, .34, .12), (.50, -.88, .76, .20), (.68, -.82, 1.06, .30), (.88, -.74, 1.20, .35))


CLOSE = {"1b": .22, "1h": .30, "2b": .30, "2h": .34}                                  # walks that begin beside its legs, and until when


def hand_up(sc, st, far, walk):
    """Such a walk begins right beside the shell or a leg: the hand on that side is up in front of the chest until they are clear of it."""
    if until := CLOSE.get(walk):
        (at, yaw), up = sc.place, 1 - R.smooth_all(st.t, until, until + .20)
        chest = np.array([p + r * .04 * far + a * .27 + [0, 1.45, 0] for p, (r, a) in zip(at, map(R.mount.flat, yaw))])
        sc.hand[far] = sc.hand[far] * (1 - up)[:, None] + chest * up[:, None]
        sc.elbow[far] = np.asarray(sc.elbow[far]) * np.ones((st.n, 1)) * (1 - up)[:, None] + np.outer(up, [.70 * far, -.30, .55])


def jumps_on(walk):
    def part(st, stride):
        q = R.ANIMAL["film"]["bare"]
        how = types.SimpleNamespace(sit=lambda st, stride, T=None: bare(stuck, 0)(st, stride), near=NEAR, grips=blow_in(q))
        sc = R.mount.up(-1, walk, how)(st, stride)
        hand_up(sc, st, 1, walk["name"])
        return sc
    return part


def jumps_off(s):
    """Off a wild one that stands still, to the left (s = -1) or the right: up on both hands, which stay on the plate's edge, the far leg over behind them, down along the shell and a step back from it."""
    def part(st, stride):
        q = R.ANIMAL["film"]["bare"]
        return R.mount.down(s, types.SimpleNamespace(sit=lambda st, stride, T=None: bare(rest)(st, stride), grips=blow_in(q), lower=.5 * q["lower"]))(st, stride)
    part.stays = True                                                                # ends on the ground
    return part


def goes_round(part, near, walk):
    """Getting on by the stirrup: with the foot in it and the hips still out beside the animal, the leg lies along the very line the seated knee points, and the least thing sends it over the top or through the shell.
    So the near knee is held outside until the hips are up, and the calf turns round the leg, not within a picture."""
    def mine(st, stride):
        sc = part(st, stride)
        c = st.t - (st.t[-1] - R.mount.TAIL["up"] - R.mount.ways.UP["seated"])
        w, seated = R.smooth_all(c, .50, .78), np.outer(np.ones(st.n), sc.knee)
        sc.knee = {-near: seated, near: np.outer(1 - w, [1.0, .35, -.45]) + seated * w[:, None]}
        sc.steady = .13
        hand_up(sc, st, -near, walk)
        return sc
    return mine


EVEN = .07                                                   # seconds


def thrown(side):
    """The sting hits and nothing holds them any more: off to `side` (1 the right), away from the blow. Begins as `stabbed` is at the hit; from the ground on it is the horse's fall (bareback.thrown_off),
    further out, between the second and the third leg: over the shoulder, onto the back, up again, eyes on it."""
    import bareback as B

    def part(st, stride):
        t, D, H = st.t, R.ways.FALLS["lands"], B.FALLEN["lands"]
        hit = copy.copy(st)
        hit.t = t + R.ANIMAL["film"]["bare"]["hit"]
        fast = copy.copy(st)
        fast.t = np.where(t < D, t * H / D, t - D + H)
        start = lambda: bare(stabbed(-side))(hit, stride)
        a, first, was = start(), start(), B.seated
        B.seated = lambda *_: first                                                  # it begins from this rider's seat, not from the horse's
        try:
            sc = B.thrown_off(side)(fast, stride)
        finally:
            B.seated = was
        w = R.smooth_all(t, 0, .14)
        sc.heel = np.zeros(st.n) - 7.0
        for k in ("pp", "py", "pr", "cp", "cy", "cr", "hp", "hy", "hr", "slump", "arch", "shrug", "reach", "heel", "fist"):
            setattr(sc, k, getattr(a, k) * (1 - w) + getattr(sc, k) * w)
        struck = R.smooth_all(t, 0, .08) * (1 - R.smooth_all(t, .14, .34))             # the blow comes from above on the shoulder: the chest goes first, the head stays behind it
        sc.cr, sc.pr, sc.hr, sc.cp = sc.cr - side * 20 * struck, sc.pr - side * 7 * struck, sc.hr - side * 6 * struck, sc.cp + 9 * struck
        for s in (-1, 1):
            sc.free[s] = R.smooth_all(t, 0, .10)
            sc.own[s] = a.own[s] * (1 - w) + sc.own[s] * w
            e, g = (np.asarray(x.elbow[s]) * np.ones((st.n, 1)) for x in (a, sc))
            sc.elbow[s] = e * (1 - w)[:, None] + g * w[:, None]
        # the way of the hips: a throw, as physics has it, to where the horse's rider lies, but further out; hands and feet keep their place about them
        P, p0, u = sc.pelvis, a.pelvis[0], np.clip(t / D, 0, 1)
        L = np.array([np.interp(H, fast.t, P[:, i]) for i in range(3)])
        out, z = np.array([side * R.ways.FALLS["out"], 0, 0]), R.ways.FALLS["ahead"] - L[2]
        up = (L[1] - p0[1] + 4.905 * D * D) / D
        new = np.column_stack([P[:, 0] + (p0[0] - P[0, 0]) * (1 - u) + out[0] * u, p0[1] + up * t - 4.905 * t * t, p0[2] + (L[2] + z - p0[2]) * u])
        d = np.where((t < D)[:, None], new - P, np.array([out[0], 0, z]))
        d = np.column_stack([st.soft(d[:, i], .012) for i in range(3)])
        d[0] = 0
        sc.pelvis = P + d
        for s in (-1, 1):
            sc.toe[s], sc.hand[s] = sc.toe[s] + d, sc.hand[s] + d
        # the legs are drawn up before they go across the shell; on the ground the elbows lie beside the body, not under it
        up, down = R.smooth_all(t, 0, .05) * (1 - R.smooth_all(t, .09, .21)), R.smooth_all(t, D - .10, D + .04) * (1 - R.smooth_all(t, 1.40, 1.60))
        sc.toe[-side] = sc.toe[-side] + np.outer(up, [-side * .07, .14, 0])
        sc.toe[side] = sc.toe[side] + np.outer(up, [side * .04, .07, 0])
        for s in (-1, 1):
            sc.elbow[s] = sc.elbow[s] * (1 - down)[:, None] + np.outer(down, [s * .15, -.45, .90] if s == side else [s * .85, -.35, .30])           # the arm they fall on: its elbow goes ahead of the chest
        right, wide = R.mount.flat(-side * R.ways.FALLS["way"][-1][4])[0], R.smooth_all(t, 1.40, 1.62)                                               # they get up with the feet apart
        squat = R.smooth_all(t, 1.38, 1.55) * (1 - R.smooth_all(t, 1.82, 2.10))                                                                      # and in the crouch the knees point up, not along the folded legs
        for s in (-1, 1):
            sc.toe[s] = sc.toe[s] + np.outer(wide, right * s * .045)
            sc.bare[s] = np.outer(1 - squat, sc.bare[s]) + np.outer(squat, [s * .55, 1.0, .45])
        sc.even = EVEN * R.smooth_all(t, .70, 1.00)                                                                                                  # sitting up, with the legs folded under them, the thighs roll over slowly
        way = B.fall_place(side)
        at = [way(v) for v in t]
        sc.place = np.array([p for p, _ in at]), np.array([y for _, y in at])
        return sc
    return part


# what the animal does -> what the rider does; the clips a horse has none of
PARTS = dict(
    saddle=rest, saddle_walk=walk, saddle_trot=walk, saddle_canter=runs(13, 9.0), saddle_gallop=runs(16, 10.0), saddle_canter_off=runs(13, 9.0), saddle_gallop_off=runs(16, 10.0),
    saddle_walk_left=turns(walk, -1, .5), saddle_walk_right=turns(walk, 1, .5), saddle_trot_left=turns(walk, -1, .8), saddle_trot_right=turns(walk, 1, .8),
    saddle_canter_left=turns(runs(13, 9.0), -1, .75), saddle_canter_right=turns(runs(13, 9.0), 1, .75), saddle_gallop_left=turns(runs(16, 10.0), -1, .82), saddle_gallop_right=turns(runs(16, 10.0), 1, .82),
    saddle_swim=swim(1), saddle_swim_left=turns(swim(1), -1, .4), saddle_swim_right=turns(swim(1), 1, .4), saddle_tread=swim(.6),
    saddle_jump=jump, saddle_leap=jump, saddle_land=land, saddle_land_run=land_run, saddle_land_run_off=land_run, saddle_stop=stop, saddle_stop_short=stop)
CLIPS = dict(
    saddle_alert=((("alert", 1),), wary, True),
    saddle_walk_back=((("walk_back", 1),), walk, True),
    saddle_turn_left=((("turn_left", 1),), turns(walk, -1, .4), True),
    saddle_turn_right=((("turn_right", 1),), turns(walk, 1, .4), True),
    saddle_hit=((("hit", 1),), hit, False),
    saddle_claw_left=((("claw_left", 1),), blow("claw_left"), False),
    saddle_claw_right=((("claw_right", 1),), blow("claw_right"), False),
    saddle_claws=((("claws", 1),), blow("claws"), False),
    saddle_sting=((("sting", 1),), blow("sting"), False),
    saddle_claws_run=((("claws_run", 1),), blow("claws_run", "run"), False),
    saddle_sting_run=((("sting_run", 1),), blow("sting_run", "run"), False),
    saddle_claws_walk=((("claws_walk", 1),), blow("claws_walk", "walk"), False),
    saddle_sting_walk=((("sting_walk", 1),), blow("sting_walk", "walk"), False),
    saddle_guard_up=((("guard_up", 1),), guards(((0, 0), (.04, .1), (.24, 1.08), (.36, 1)), ends=False), False),
    saddle_guard=((("guard", 1),), guards(None), True),
    saddle_guard_hit=((("guard_hit", 1),), guards(None, True), False),
    saddle_guard_down=((("guard_down", 1),), guards(((0, 1), (.06, .95), (.40, -.04), (.54, 0)), ends=False), False),
    saddle_sting_stuck=((("sting_stuck", 1),), stuck, True),
    saddle_sting_free=((("sting_free", 1),), comes_free, False),
    saddle_stab_left=((("stab_left", 1),), stabbed(-1), False),
    saddle_stab_right=((("stab_right", 1),), stabbed(1), False),
    saddle_lean_left=((("stay", 1),), leans(-1), False),
    saddle_lean_right=((("stay", 1),), leans(1), False),
    bare_idle=((("idle", 1),), bare(rest), True),
    bare_alert=((("alert", 1),), bare(wary), True),
    bare_sting_stuck=((("sting_stuck", 1),), bare(stuck, 0), True),
    bare_sting_free=((("sting_free", 1),), bare(comes_free, 0), False),
    bare_stab_left=((("stab_left", 1),), bare(stabbed(-1)), False),
    bare_stab_right=((("stab_right", 1),), bare(stabbed(1)), False),
    bare_lean_left=((("stay", 1),), bare(leans(-1), 0), False),
    bare_lean_right=((("stay", 1),), bare(leans(1)), False),
    bare_down_l=((("idle", 1),), jumps_off(-1), False),
    bare_down_r=((("idle", 1),), jumps_off(1), False),
    bare_off_l=((("stay", 1),), thrown(-1), False),
    bare_off_r=((("stay", 1),), thrown(1), False),
)


def braced(clips, table):
    """rider.others() for an animal one braces on. table: what it found so far."""
    R.mount.sit_still = rest                                                         # getting on ends, and getting down begins, as this rider sits
    out = {n: (mine, goes_round(part, -1 if n[10] == "l" else 1, n[11:]) if n.startswith("saddle_up_") else PARTS.get(n, part), loop) for n, (mine, part, loop) in table.items()}
    CLIPS.update({f"bare_on_l{w['name']}": ((("sting_hold", 1),), jumps_on(w), False) for w in R.ways.WALKS if "round" not in w})
    for q in "lr":                                                                   # as long as from the saddle, and like there no foot has to stay where it was
        R.bareback.SECONDS[f"bare_down_{q}"], R.bareback.CLIPS[f"bare_down_{q}"] = R.mount.seconds(f"saddle_down_{q}"), CLIPS[f"bare_down_{q}"]
    done = {mine for mine, _, _ in out.values()}
    for name, (parts, part, loop) in CLIPS.items():
        if name not in out and all(clips.get(c) == c for c, _ in parts) and (tuple(parts) not in done or name.startswith("bare_")):
            out[name] = parts, part, loop
    return out
