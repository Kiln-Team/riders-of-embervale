# SPDX-License-Identifier: MIT
"""A rider who holds on for dear life: on a cat, whose back bends under its rider. Low along the neck, both hands deep in its hair, knees high and clamped, heels back. The hips go with the animal's back,
the chest follows late, the eyes look ahead.

The description, "seat": "cling": `on`, `grip`: the joint far up the neck the rider leans towards, and where on it at rest; `hold`: the same for the place the right hand really holds; `foot`: the ball
of the right foot at rest."""
import numpy as np

import rider as R

# Where the hands hold: as far up the ruff as the player's arms reach in every clip (.97 of their length at most, .83 at rest). `grip` was out of their reach: they hung 10 to 25 cm short of it.
# It stands here and not in the leopard's description, because a changed description asks for all of its own clips anew. Move it there with the next making.
HOLD = {"on": "neck_001", "at": (.19, 1.765, .84)}


# The outside of the leopard's neck, hair included, as a rope 30 cm thick each way: height and place of its middle at rest, and how much of each joint the hair there goes with.
# Measured on the game model.
ROPE = ((1.51, .60, dict(spine_005=.5, spine_006=.5)), (1.51, .80, dict(spine_005=.12, spine_006=.88)), (1.51, .90, dict(spine_006=.65, neck_001=.25, neck_002=.10)),
        (1.51, .98, dict(spine_006=.12, neck_002=.65, neck_003=.23)), (1.515, 1.06, dict(neck_002=.65, neck_003=.35)), (1.535, 1.16, dict(neck_002=.10, neck_003=.75, neck_004=.15)),
        (1.55, 1.22, dict(neck_002=.08, neck_003=.52, neck_004=.40)), (1.575, 1.30, dict(neck_004=1.0)), (1.60, 1.44, dict(neck_004=.72, head=.28)))
THICK, HEAD, OVER = .30, .10, .045                          # the rope, the rider's head, and the air there has to be between the two


def clears(body, sc):
    """The neck comes up at the rider who lies on it (every stride of the gallop, the take-off of a leap): the upper back and the neck give way just as far as the face needs to stay over the hair,
    chin up. Hips, hands and feet stay. Where there is room all through a clip nothing changes at all."""
    st = sc.seat
    Q = np.stack([sum(w * st.at([0, y, z], st.joint(j)) for j, w in goes.items()) for y, z, goes in ROPE], 1)
    turn, over = R.turn, getattr(sc, "over", OVER)

    def air(k, u):
        p = R.Pose(body)
        Dh = turn(sc.hp[k] - .55 * u, sc.hy[k], sc.hr[k])
        p.trunk(sc.pelvis[k], turn(sc.pp[k] - .25 * u, sc.py[k], sc.pr[k]), turn(sc.cp[k] - u, sc.cy[k], sc.cr[k]), Dh, sc.slump[k], sc.arch[k] + .15 * u)
        h, a, b = p.P[17] + Dh @ np.array([0, .112, .022]), Q[k][:-1], Q[k][1:]
        w = np.clip(((h - a) * (b - a)).sum(1) / ((b - a) ** 2).sum(1), 0, 1)
        return np.linalg.norm(h - a - w[:, None] * (b - a), axis=1).min() - THICK - HEAD

    need = np.zeros(st.n)
    for k in range(st.n):
        if air(k, 0) < over:
            lo, hi = 0.0, 60.0
            for _ in range(9):
                u = (lo + hi) / 2
                lo, hi = (u, hi) if air(k, u) < over else (lo, u)
            need[k] = hi
    if not need.any():
        return
    m, w = st.n - 1, int(.05 * st.fps)                                    # early enough and long enough that it isn't a jerk
    i = np.arange(st.n)[:, None] + np.arange(-w, w + 1)
    u = st.soft(need[i % m if st.loop else np.clip(i, 0, m)].max(1), .028)
    sc.cp, sc.hp, sc.pp, sc.arch = sc.cp - u, sc.hp - .55 * u, sc.pp - .25 * u, sc.arch + .15 * u


def angles(M):
    """Degrees of a joint's turn through a clip: forehand down, to the right, leaning left."""
    r = M[:, :3, :3]
    return np.degrees(np.arctan2(-r[:, 1, 2], r[:, 2, 2])), np.degrees(np.arctan2(r[:, 0, 2], np.hypot(r[:, 1, 2], r[:, 2, 2]))), np.degrees(np.arctan2(r[:, 1, 0], r[:, 1, 1]))


def with_seat(st, w, v):
    return np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(w, v))


def unit(x):
    """-1 .. 1 round its middle."""
    m = x[:-1] if len(x) > 1 else x
    x = x - (m.max() + m.min()) / 2
    return x / max(np.abs(x).max(), 1e-6)


def held(st, s):
    """Where the hand `s` holds the ruff, all through a clip."""
    hold = R.SEAT["cling"].get("hold", HOLD)
    return st.at(np.array(hold["at"]) * [s, 1, 1], st.joint(hold["on"]))


def cling(st, low=.5, goes=1.0, late=9.0, seed=5, look=.6):
    """low: 0 half raised, 1 pressed flat. goes: how much of the back's swing the hips take. late: how soon the chest follows (rad/s): slower is later."""
    q = R.SEAT["cling"]
    sc = R.Score(st)
    ones = np.ones(st.n)
    if st.loop and st.n > 2:                                              # how long the back is: 1 stretched, -1 rolled up
        far = np.linalg.norm(st.at([0, *q["grip"][1:]], st.joint(q["on"])) - st.sit, axis=1)
        sc.long = unit(st.soft(far, .02)) if np.ptp(far) > .03 else 0 * ones
    else:
        sc.long = 0 * ones
    _, y0, r0 = angles(st.joint(R.SEAT.get("croup", "spine_002")))
    _, y1, r1 = angles(st.joint("spine_005"))
    hip_yaw, hip_roll = .45 * y0 + .30 * y1, .45 * r0 + .30 * r1
    p = st.soft(st.pitch, .02)
    sc.pp += 51 + 14 * low + goes * p
    sc.cp += 71 + 17 * low + .85 * st.follow(p, late, .50)
    sc.hp += 17 + 15 * low + .25 * st.follow(p, .7 * late, .6)
    sc.py += goes * hip_yaw
    sc.pr += goes * hip_roll
    sc.cy += .8 * st.follow(y1, late, .55)
    sc.cr += .8 * st.follow(r1, late, .55)
    sc.hy += .25 * st.follow(y1, .7 * late, .6)
    sc.arch += 7 + 3 * low
    sc.shrug += 3 + 3 * low
    sc.reach += 9 + 5 * low
    sc.pelvis += with_seat(st, ones, [0, -.005 - .012 * low, .160 + .045 * low])
    sc.heel += -30 - 6 * low
    sc.knee = np.array([.80, .22, 1.0])
    for s in (-1, 1):
        sc.hand[s] = held(st, s)
        sc.toe[s] = st.at(np.array(q["foot"]) * [s, 1, 1], st.M)
        sc.elbow[s] = np.array([s * .78, -.55, -.12])
    R.alive(sc, max(st.t[-1], .1), 2 if st.t[-1] < 2 else 3, .8, look, seed)
    sc.clears = clears
    return sc


def stalk(st, stride):
    """The walk: half raised over the withers, hands in the ruff. The hips roll with each hind leg, the shoulders come after."""
    sc = cling(st, .12, 1.25, 7.0, 5, .8)
    side = unit(st.soft(st.dip[:, 0], .03))
    sc.pelvis += np.outer(side, [.014, 0, 0])
    sc.cr += 3.0 * st.follow(side, 7, .5)
    sc.hr -= 1.5 * st.follow(side, 6, .5)
    return sc


def run(low, floats=.05, throws=6.0):
    def part(st, stride):
        """Pressed to the neck. The back throws the rider up a little as it rolls up, and pulls the arms long as it stretches."""
        sc = cling(st, low, 1.0, 10.0, 13, .35)
        light = np.clip(st.soft(-st.push(), .025), 0, 1.0)
        free = st.soft(st.sit, .12)
        sc.pelvis += .16 * (free - st.sit) + light[:, None] * [0, floats, 0]
        sc.pelvis += with_seat(st, st.follow(sc.long, 14, .6), [0, 0, -.045])
        sc.pp += -.5 * throws * st.follow(sc.long, 13, .5)
        sc.cp += throws * st.follow(sc.long, 10, .5)
        sc.slump += -throws * sc.long
        sc.hp += -.4 * throws * st.follow(sc.long, 8, .5)
        sc.heel += -6 * light
        sc.give = 1.2
        sc.over = .03                                                     # flat along the neck: here the hair lies a little lower than the outline says
        return sc
    return part


def rest(st, stride):
    """The cat stands: the rider stays over the neck, raised as far as straight arms let it, and looks about."""
    sc = cling(st, -.30, 1.0, 6.0, 3, 1.6)
    return sc


def swims(calm):
    def part(st, stride):
        sc = cling(st, .25, .9, 6.0, 17, .8)
        sc.pelvis[:, 1] += .02
        sc.pp += 2.5 * calm * unit(st.soft(st.dip[:, 2], .04))
        sc.shrug += 3
        return sc
    return part


def hangs(part, side, deep=1.0):
    """In a turn, side 1 to the right: hangs on to the inside, hips over the inner edge of the back, the outer knee hooked, eyes round the corner first."""
    def turning(st, stride):
        sc = part(st, stride)
        sc.pelvis = sc.pelvis + np.einsum("nab,b->na", st.M[:, :3, :3], [side * .055 * deep, -.012 * deep, 0])
        sc.pr -= side * 6 * deep
        sc.cr -= side * 13 * deep
        sc.cy += side * 7 * deep
        sc.hy += side * 20 * deep
        sc.hr += side * 6 * deep
        for s in (-1, 1):
            if s == side:
                sc.elbow[s] = np.asarray(sc.elbow[s]) + [0, -.25, 0]
        return sc
    return turning


def stops(st, stride, stands=.75, deep=1.0):
    """The cat sinks on its haunches: the rider is thrown on its neck, and comes up again."""
    sc = cling(st, .2, .8, 9.0, 23, .4)
    t = st.t
    k = deep * R.keyed(t, (0, 0), (.14, 1), (stands - .15, .8), (stands + .25, 0), (9, 0))
    late = st.follow(k, 11, .5)
    sc.cp += 13 * late
    sc.pp += 7 * k
    sc.hp -= 7 * late
    sc.slump += 5 * late
    sc.pelvis += with_seat(st, k, [0, .012, .045])
    sc.cp -= 14 * R.keyed(t, (0, 0), (stands + .1, 0), (stands + .6, 1), (9, 1))
    return sc


def jumps(st, stride):
    sc = cling(st, .8, 1.0, 10.0, 25, .3)
    k = R.keyed(st.t, (0, 0), (.18, 1), (st.t[-1], 1))
    sc.pelvis += with_seat(st, k, [0, .055, -.02])
    sc.slump -= 3 * k
    return sc


def lands(st, stride):
    """Folded onto the neck as the paws take the fall, then up to where it held on before."""
    sc = cling(st, .35, 1.0, 10.0, 27, .3)
    t = st.t
    hit = R.keyed(t, (0, .3), (.18, 1), (.30, 1), (.70, 0), (9, 0))
    late = st.follow(hit, 13, .5)
    sc.cp += 17 * late
    sc.pp += 9 * hit
    sc.hp -= 6 * late
    sc.slump += 8 * late
    sc.pelvis += with_seat(st, hit, [0, .0, .035]) + with_seat(st, R.keyed(t, (0, 1), (.16, 0), (9, 0)), [0, .05, -.02])
    return sc


# ------------------------------------------------------------------------------------------------------------------- the great leap
def gathers(st, stride):
    """Down with it as it crouches, chin over the ruff, and along with the weaving of its hips."""
    sc = cling(st, .5, 1.0, 9.0, 31, .3)
    k = R.keyed(st.t, (0, 0), (.08, 0), (.55, 1), (st.t[-1], 1))
    sc.cp += 13 * st.follow(k, 11, .7)
    sc.pp += 5 * k
    sc.pelvis += with_seat(st, k, [0, -.004, .025])
    return sc


def flies(st, stride):
    """Clings as it shoots up; over the top hips and legs almost come off; then they come down again and the heels look for a hold."""
    sc = cling(st, 1.0, 1.0, 13.0, 33, .15)
    t, end = st.t, st.t[-1]
    over = R.keyed(t, (0, 0), (.16, 0), (.46, 1), (.60, 1), (1.05, .30), (end, .22))
    legs = st.follow(over, 9, .45)
    up = R.keyed(t, (0, .4), (.08, 1), (.24, 1), (.45, 0), (end, 0))
    sway = np.sin(R.TAU * t / 1.2) * R.keyed(t, (0, 0), (.5, 0), (.9, 1), (end, 1))
    sc.pelvis += with_seat(st, over, [0, .155, -.045]) + with_seat(st, up, [0, .0, -.035])
    sc.pp += 9 * over - 4 * up
    sc.cp += -3 * over
    sc.slump += -6 * up
    for s in (-1, 1):
        sc.toe[s] = sc.toe[s] + with_seat(st, legs, [s * .085, .31 + .05 * s, -.13 + .05 * s]) + np.outer(sway, [0, 0, .03 * s])
        sc.free[s] = np.clip(.9 * legs, 0, 1)
        sc.bare[s] = np.array([s * .62, -.10, .80])
    sc.cr += 2.5 * sway
    sc.give = .8
    return sc


def comes_down(rests=0.0, deep=1.0):
    def part(st, stride):
        sc = cling(st, .45, 1.0, 11.0, 35, .2)
        t, w, end = st.t, rests, st.t[-1]
        hit = deep * R.keyed(t, (0, 0), (.04, 0), (.22, 1), (.34 + w, .9), (.80 + w, 0), (max(end, .81 + w), 0))
        off = R.keyed(t, (0, .22), (.14, 0), (end, 0))
        late = st.follow(hit, 13, .5)
        sc.cp += 20 * late
        sc.pp += 9 * hit
        sc.hp -= 7 * late
        sc.slump += 9 * late
        sc.pelvis += with_seat(st, off, [0, .155, -.045]) + with_seat(st, hit, [0, 0, .045])
        for s in (-1, 1):
            sc.toe[s] = sc.toe[s] + with_seat(st, off, [s * .085, .30, -.27])
        return sc
    return part


PARTS = dict(
    saddle=rest, saddle_walk=stalk, saddle_trot=run(.45, .03, 4.5), saddle_canter=run(.75, .045, 6.0), saddle_gallop=run(1.0, .06, 7.5),
    saddle_walk_left=hangs(stalk, -1, .8), saddle_walk_right=hangs(stalk, 1, .8), saddle_trot_left=hangs(run(.45, .03, 4.5), -1), saddle_trot_right=hangs(run(.45, .03, 4.5), 1),
    saddle_canter_left=hangs(run(.75, .045, 6.0), -1), saddle_canter_right=hangs(run(.75, .045, 6.0), 1), saddle_gallop_left=hangs(run(1.0, .06, 7.5), -1), saddle_gallop_right=hangs(run(1.0, .06, 7.5), 1),
    saddle_canter_off=run(.75, .045, 6.0), saddle_gallop_off=run(1.0, .06, 7.5),
    saddle_swim=swims(1.0), saddle_swim_left=hangs(swims(1.0), -1, .6), saddle_swim_right=hangs(swims(1.0), 1, .6), saddle_tread=swims(.6),
    saddle_stop=stops, saddle_stop_short=lambda st, stride: stops(st, stride, .73, .7), saddle_jump=jumps, saddle_leap=jumps, saddle_land=lands, saddle_land_run=lands, saddle_land_run_off=lands,
    saddle_leap_gather=gathers, saddle_leap_spring=flies, saddle_leap_land=comes_down(), saddle_leap_land_hard=comes_down(.30, 1.2),
)


def balances(goes):
    def part(st, stride):
        """The cat stretches or treads under its rider, who gives with the hips and stays over the seat."""
        sc = cling(st, -.30, goes, 6.0, 41, .7)
        return sc
    return part


# ------------------------------------------------------------------------------------------------------------------- the pounce
def between(w, a, b):
    """The pose `a` where w is 1, `b` where it is 0, for two scores of one clip."""
    for k in ANGLES:
        setattr(a, k, getattr(a, k) * w + getattr(b, k) * (1 - w))
    a.pelvis = a.pelvis * w[:, None] + b.pelvis * (1 - w)[:, None]
    for s in (-1, 1):
        a.elbow[s] = np.outer(w, a.elbow[s]) + np.outer(1 - w, b.elbow[s])
    return a


def shoots(st, stride):
    """She goes off like a bolt: the arms are pulled long, the hips slide back, the heels fly up behind; then all of it comes forward again and lies down on her, chin over the ruff, before she strikes."""
    sc = cling(st, .95, 1.0, 13.0, 51, .1)
    t, end = st.t, st.t[-1]
    pull = R.keyed(t, (0, .5), (.06, 1), (.17, 1), (.36, .15), (.60, .10), (end, .10))
    over = R.keyed(t, (0, 0), (.10, 0), (.25, 1), (.42, .55), (.70, .35), (end, .35))
    legs = st.follow(.75 * pull + .55 * over, 12, .5)
    sway = np.sin(R.TAU * t / .8) * R.keyed(t, (0, 0), (.4, 0), (.8, 1), (end, 1))
    sc.pelvis += with_seat(st, pull, [0, .015, -.095]) + with_seat(st, over, [0, .095, -.010])
    sc.pp += -5 * pull + 6 * over
    sc.cp += -7 * pull + 3 * over
    sc.slump += -8 * pull
    sc.hp += -5 * over
    for s in (-1, 1):
        sc.toe[s] = sc.toe[s] + with_seat(st, legs, [s * .070, .18 + .04 * s, -.16 + .04 * s]) + np.outer(sway, [0, 0, .02 * s])
        sc.free[s] = np.clip(.85 * legs, 0, 1)
        sc.bare[s] = np.array([s * .62, -.10, .80])
    sc.cr += 2.0 * sway
    sc.give = .8
    return sc


def hits(st, stride):
    """The blow stops her and not the rider: hips up and forward, chest into the ruff, heels in the air. Then they fall back into the seat, the arms long, hang on over what she holds down and look at it past her neck; as she lets go they come up again."""
    t, end = st.t, st.t[-1]
    sc = between(R.keyed(t, (0, 1), (1.05, 1), (1.62, 0), (end, 0)), cling(st, .70, .8, 12.0, 53, .1), cling(st, -.30, 1.0, 6.0, 53, .8))
    thrown = R.keyed(t, (0, .15), (.02, .15), (.13, 1), (.23, 1), (.42, 0), (end, 0))
    back = R.keyed(t, (0, 0), (.27, 0), (.46, 1), (.60, .8), (.95, 0), (end, 0))
    late, after = st.follow(thrown, 15, .5), st.follow(back, 12, .5)
    legs = st.follow(thrown, 13, .5)
    down = np.clip(st.soft(st.pitch, .05), 0, 90) * (1 - .8 * thrown)                    # her shoulders go far down: the rider doesn't go head first after them
    sc.pelvis += with_seat(st, thrown, [0, .135, .070]) + with_seat(st, back, [0, 0, -.085])
    sc.pp += 24 * thrown - 9 * back - .45 * down
    sc.cp += 24 * late - 13 * after - .65 * down
    sc.hp += -15 * late + 8 * after - .30 * down
    sc.slump += 6 * late - 6 * after
    looks = R.keyed(t, (0, 0), (.42, 0), (.68, 1), (.95, 1), (1.28, 0), (end, 0))
    sc.hy -= 17 * looks
    sc.cy -= 5 * looks
    for s in (-1, 1):
        sc.toe[s] = sc.toe[s] + with_seat(st, legs, [s * .075, .22 + .05 * s, -.08 + .04 * s])
        sc.free[s] = np.clip(.9 * legs, 0, 1)
        sc.bare[s] = np.array([s * .62, -.10, .80])
    return sc


def pushed_off(st, stride):
    """The same blow, but what she struck stands: hips up and forward, then she stands up under the rider, who slides back to the end of their arms and hangs there while she tears at it; down with her as she drops on all fours, and settled again."""
    t, end = st.t, st.t[-1]
    sc = between(R.keyed(t, (0, 1), (.62, 1), (.98, 0), (end, 0)), cling(st, .70, .8, 12.0, 53, .1), cling(st, -.30, 1.0, 6.0, 53, .8))
    thrown = R.keyed(t, (0, .15), (.02, .15), (.13, 1), (.17, .9), (.33, 0), (end, 0))
    back = R.keyed(t, (0, 0), (.18, 0), (.36, 1), (.46, .8), (.62, 0), (end, 0))
    down = R.keyed(t, (0, 0), (.55, 0), (.68, 1), (.74, .9), (.96, 0), (end, 0))
    late, after, low = st.follow(thrown, 15, .5), st.follow(back, 13, .5), st.follow(down, 14, .5)
    legs = st.follow(thrown, 13, .5)
    sc.pelvis += with_seat(st, thrown, [0, .135, .070]) + with_seat(st, back, [0, .010, -.090]) + with_seat(st, down, [0, 0, .040])
    sc.pp += 24 * thrown - 7 * back + 8 * down
    sc.cp += 24 * late - 10 * after + 13 * low
    sc.hp += -15 * late + 4 * after - 5 * low
    sc.slump += 6 * late - 7 * after + 6 * low
    for s in (-1, 1):
        sc.toe[s] = sc.toe[s] + with_seat(st, legs, [s * .075, .22 + .05 * s, -.08 + .04 * s])
        sc.free[s] = np.clip(.9 * legs, 0, 1)
        sc.bare[s] = np.array([s * .62, -.10, .80])
    return sc


def goes_past(st, stride):
    """Nothing there to stop her: down onto her neck as the fore paws take the fall, thrown back by the bound that follows, and up again."""
    t, end = st.t, st.t[-1]
    sc = between(R.keyed(t, (0, 1), (.60, 1), (1.10, 0), (end, 0)), cling(st, .75, 1.0, 12.0, 55, .1), cling(st, -.30, 1.0, 6.0, 55, .8))
    off = R.keyed(t, (0, .35), (.10, .6), (.24, 0), (end, 0))
    hit = R.keyed(t, (0, 0), (.15, 0), (.30, 1), (.36, .9), (.54, 0), (end, 0))
    back = R.keyed(t, (0, 0), (.34, 0), (.55, 1), (.88, 0), (end, 0))
    late, after = st.follow(hit, 14, .5), st.follow(back, 11, .5)
    sc.pelvis += with_seat(st, off, [0, .095, -.010]) + with_seat(st, hit, [0, .020, .060]) + with_seat(st, back, [0, .010, -.075])
    sc.pp += 12 * hit - 6 * back
    sc.cp += 18 * late - 12 * after
    sc.hp += -7 * late + 3 * after
    sc.slump += 8 * late - 5 * after
    for s in (-1, 1):
        sc.toe[s] = sc.toe[s] + with_seat(st, off, [s * .070, .17 + .04 * s, -.17 + .04 * s])
        sc.free[s] = np.clip(.8 * off, 0, 1)
        sc.bare[s] = np.array([s * .62, -.10, .80])
    return sc


def looks_too(st, stride):
    """The cat has seen something: the rider ducks behind the ruff, keeps as still as it does and looks where it looks, a moment later."""
    sc = cling(st, .15, .8, 6.0, 43, .15)
    t, end = st.t, st.t[-1]
    seen = R.keyed(t, (0, 0), (.75, 0), (1.35, 1), (4.45, 1), (5.10, 0), (end, 0))
    rest_ = cling(st, -.30, 1.0, 6.0, 43, .8)
    sc = between(seen, sc, rest_)
    way = R.keyed(t, (0, 0), (.55, 0), (.95, 1), (1.8, 1), (4.2, -.62), (4.7, -.62), (5.35, 0), (end, 0))
    sc.hy += 26 * st.soft(way, .05)
    sc.cy += 7 * st.soft(way, .08)
    sc.hp += 4 * seen
    return sc


CLIPS = dict(
    saddle_idle_stretch=((("idle_stretch", 1),), balances(.45), False),       # small things a standing cat does, with somebody on it
    saddle_idle_knead=((("idle_knead", 1),), balances(.9), False),
    saddle_idle_watch=((("idle_watch", 1),), looks_too, False),               # and idle_wash is for a cat without a rider: she sits down to it
    saddle_pounce_spring=((("pounce_spring", 1), ("pounce_fly", 2)), shoots, False),
    saddle_pounce_hit=((("pounce_hit", 1),), hits, False),
    saddle_pounce_rake=((("pounce_rake", 1),), pushed_off, False),
    saddle_pounce_miss=((("pounce_miss", 1),), goes_past, False),
)


# ------------------------------------------------------------------------------------------------------------------- on and off
# mount.HOLDS for this animal, written for its left side: the blanket's front edge, the saddle's rear edge, the top of the withers, the front of the seat
GRABS = dict(front=(-.31, 1.60, .46), rear=(-.27, 1.55, -.08), near=(-.18, 1.78, .53), far=(.06, 1.80, .38), past=(.37, 1.80, .30), rest=held)
ANGLES = ("pp", "py", "pr", "cp", "cy", "cr", "hp", "hy", "hr", "slump", "arch", "shrug", "reach", "heel")


CROUCH = (13.0, 17.0)                                       # degrees the hips and the chest lean further forward than over a horse's saddle: the cat's back is low, and the arms must reach it


def mounts(name, part):
    """Getting on and off as on the horse (mount.py), but the hands take what this animal has, and it ends, or begins, lying over the neck with both hands in the ruff and the feet in its own
    stirrups, not sitting up with reins in one hand."""
    near = -1 if name[len("saddle_down_") if "down" in name else len("saddle_up_")] == "l" else 1

    def on(st, stride):
        R.mount.HOLDS = GRABS
        try:
            sc = part(st, stride)
        finally:
            R.mount.HOLDS = None
        sat, t = rest(st, stride), st.t
        if "_up_" in name:
            c = t - (t[-1] - R.mount.TAIL["up"] - R.mount.ways.UP["seated"])
            low = R.along(c, (.02, 0), (.18, 1), (.34, .85), (.55, 1), (.88, 1), (1.04, 0))
            sits, foot = R.smooth_all(c, .74, 1.16), {near: R.smooth_all(c, .70, 1.02), -near: R.smooth_all(c, .92, 1.14)}
        else:
            low = R.along(t, (.04, 0), (.18, 1), (.34, 1), (.46, 1.35), (.58, 1.35), (.82, 0))
            sits, foot = 1 - R.smooth_all(t, 0, .28), {near: 1 - R.smooth_all(t, .40, .54), -near: 1 - R.smooth_all(t, .02, .15)}
        sc.pp, sc.cp = sc.pp + CROUCH[0] * low, sc.cp + CROUCH[1] * low
        for k in ANGLES:
            setattr(sc, k, getattr(sc, k) * (1 - sits) + getattr(sat, k) * sits)
        sc.pelvis = sc.pelvis * (1 - sits)[:, None] + sat.pelvis * sits[:, None]
        for s in (-1, 1):
            w = foot[s][:, None]
            sc.toe[s] = sc.toe[s] * (1 - w) + sat.toe[s] * w
            sc.tip[s] = sc.tip[s] * (1 - foot[s])
            sc.elbow[s] = np.asarray(sc.elbow[s]) * (1 - sits)[:, None] + np.asarray(sat.elbow[s]) * sits[:, None]
        sc.knee = sat.knee
        if "_up_" in name:
            sc.shin = R.smooth_all(c, .02, .14) * (1 - R.smooth_all(c, .62, .95))
        return sc
    return on
