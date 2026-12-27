# SPDX-License-Identifier: MIT
"""A rider who perches: short in the stirrups and out of the seat, on a small, quick animal whose back swings. The knees are the springs: what the back does comes through them late and smaller at the hips, later
again at the chest, last at the head. The elbows are soft, the hands lie in the ruff and go with the neck. In the trot the hips are thrown up a moment after the back is; at the gallop the rider lies along the
neck and is thrown forward and back by every stride.

The description, "seat": "jockey": true, "hold": where in the ruff the right hand holds on when the rider is out of the seat ("hand": at rest). rider.others() asks here for an animal that has it."""
import numpy as np

import rider as R


def seat(st, x, y, z):
    """That much to the right, up and ahead, as the seat lies."""
    return np.einsum("nab,nb->na", st.M[:, :3, :3], np.column_stack(np.broadcast_arrays(x, y, z, np.zeros(st.n))[:3]))


def held(s, back=.08):
    """Where in the ruff a fist holds, side s: a hand's width behind the place the description names, for the player's arm is 52 cm long and no more."""
    return np.array(R.SEAT["hold"], float) * [s, 1, 1] - [0, 0, back]


def rested(a, loop):
    """A turn without its mean, or without where it began."""
    return a - (a[:-1].mean() if loop else a[0])


def turned_by(st, joint):
    """How a part of the back behind or before the saddle turns against it: pitch, yaw, roll in degrees, about its middle way."""
    A = np.einsum("nba,nbc->nac", st.M[:, :3, :3], st.joint(joint)[:, :3, :3])
    a = np.degrees(np.arctan2(-A[:, 1, 2], A[:, 2, 2])), np.degrees(np.arctan2(A[:, 0, 2], np.hypot(A[:, 1, 2], A[:, 2, 2]))), np.degrees(np.arctan2(A[:, 1, 0], A[:, 1, 1]))
    return [rested(st.soft(x, .012), st.loop) for x in a]


def perch(st, up, ahead, low, pelvis, springs=17.0, damp=.34, whip=1.0, late=11.0, reach=1.0, seed=7, breaths=2, look=.5):
    """up: metres the hips are above the seat. ahead: and in front of it. low: degrees the chest leans. pelvis: degrees the hips tip. springs, damp: the knees (rad/s). whip: how much of the back's swing runs
    up through chest and head. reach: 0 the hands hold where they do at rest, 1 up in the ruff; there they go with the withers."""
    sc = R.Score(st)
    y = st.dip[:, 1]
    mean = y[:-1].mean() if st.loop else y[0]
    thrown = st.follow(y - mean, springs, damp)                                      # the hips on the knees: late, and a little too far
    gap = up + (mean + thrown - y)
    gap = .012 + np.logaddexp(0, (gap - .012) / .012) * .012                         # they never go through the saddle
    x, z = (st.follow(st.dip[:, i], springs * .8, .5) - st.dip[:, i] for i in (0, 2))
    sc.pelvis = st.sit + np.column_stack([.7 * x, gap, .8 * z]) + seat(st, 0, 0, ahead)
    p, w, r = (rested(st.soft(a, .012), st.loop) for a in (st.pitch, st.yaw, st.roll))
    croup = turned_by(st, "pelvis")
    sc.pp += pelvis + .75 * p
    sc.py += 1.3 * w + .5 * croup[1]                                                # the hips go with the back, more than the saddle alone would turn them
    sc.pr += 1.1 * r + .4 * croup[2]
    pl, wl, rl = st.follow(p, late, .34), st.follow(w, late, .38), st.follow(r, late, .38)
    spring = (thrown - st.follow(thrown, late, .5))                                  # + while the hips go up away from the chest
    sc.cp += low + whip * (.95 * pl + 95 * spring)
    front = turned_by(st, "spine_006")
    sc.cy += -.55 * whip * wl + .45 * st.follow(front[1], late, .4) - .35 * st.follow(croup[1], late, .4)          # the shoulders against the hips, as the fox's own
    sc.cr += -.45 * whip * rl - .35 * st.follow(croup[2], late, .4)
    turned = [rested(x + y, st.loop) for x, y in ((sc.pp, sc.cp), (sc.py, sc.cy), (sc.pr, sc.cr))]          # what the body under it does, the neck takes back: the eyes stay on the way, a little late
    sc.hp += -4 - .10 * low - .80 * st.follow(turned[0], 26, .7)
    sc.hy += -.80 * st.follow(turned[1], 26, .7)
    sc.hr += -.70 * st.follow(turned[2], 26, .7)
    sc.slump += 150 * np.clip(-spring, -.05, .05) * whip
    sc.shrug += 3 + 60 * np.clip(-spring, 0, .06) * whip
    sc.arch += 5
    sc.knee = np.array([1.12, .16, .80])
    sc.heel += 3 + 120 * np.clip(y - mean - thrown, -.05, .05)                       # the heels go down as the back comes up
    sc.reach += 5
    for s in (-1, 1):
        ruff = held(s)                                                              # the fists are in the hair of the neck and go where it goes: a good quarter as far as the neck itself: the hair gives, and an arm is only so long
        hold = .72 * st.at(ruff, st.withers) + .28 * st.at(ruff, st.neck)
        sc.hand[s] = st.at(R.REIN[s]) * (1 - reach) + hold * reach
        out = 6.0 * spring
        sc.elbow[s] = np.column_stack([s * (.86 + out), -.36 + out, -.46 - .3 * out])
    sc.give = .55 * whip
    if st.loop:
        R.alive(sc, max(st.t[-1], .1), breaths, .8, look, seed)
    return sc


def hold_on(body, sc, near=.90, most=48.0):
    """Leans a rider who sits too far off down until the hands reach what they hold: the waist, a little of the hips, the shoulders. Told by the arms this body has; without it the player's hands stopped 10 to 20 cm
    short of the ruff (LEOPARD found that out). near: how much of its length an arm may be straightened."""
    if sc.give:
        R.yielding(sc)
    n = sc.seat.n
    full = {s: body.reach(s) for s in (-1, 1)}
    on = {s: np.broadcast_to(np.asarray(sc.on[s], float) * (np.asarray(sc.own[s], float) < .6), (n,)) for s in (-1, 1)}      # getting on or off a hand counts only while it holds the animal
    if sc.place is not None:
        most = min(most, 34.0)                                                       # but not head first over the saddle

    yaw = np.radians(sc.place[1]) if sc.place is not None else np.zeros(n)
    ahead = np.column_stack([np.sin(yaw), 0 * yaw, np.cos(yaw)])
    hips = getattr(sc.seat, "hips", np.zeros(3))

    def along(k, d):
        """Where the pelvis goes with it: a little ahead in the saddle; getting on or off it turns about the hip joints, which stay, for the leg on the stirrup or the ground is stretched already."""
        if sc.place is None:
            return ahead[k] * .0011 * d
        return (R.turn(sc.pp[k], sc.py[k], sc.pr[k]) - R.turn(sc.pp[k] + .4 * d, sc.py[k], sc.pr[k])) @ hips

    def bent(k, d):
        return R.turn(sc.pp[k] + .4 * d, sc.py[k], sc.pr[k]), R.turn(sc.cp[k] + d, sc.cy[k], sc.cr[k]), sc.pelvis[k] + along(k, d), sc.reach[k] + .25 * d

    def short(k, d):
        Dp, Dc, at, reach = bent(k, d)
        p = R.Pose(body) if sc.place is None else R.Pose(body, sc.place[0][k], sc.place[1][k])
        p.trunk(at, Dp, Dc, R.turn(sc.hp[k], sc.hy[k], sc.hr[k]), sc.slump[k], sc.arch[k])
        far = 0.0
        for s in (-1, 1):
            if on[s][k] > .5:
                p.shoulder(s, Dc, droop=3.0, reach=reach, up=sc.shrug[k])
                far = max(far, np.linalg.norm(sc.hand[s][k] - p.P[R.ARM[s][1]]) / full[s])
        return far
    need = np.zeros(n)
    for k in range(n):
        top = min(most, max(96 - sc.cp[k], 0))
        if short(k, 0) <= near:
            continue
        lo, hi = 0.0, top
        if short(k, top) > near:                                                     # still too far: as near as it gets
            need[k] = min(np.linspace(0, top, 9), key=lambda d: short(k, d))
            continue
        for _ in range(9):
            mid = (lo + hi) / 2
            lo, hi = (lo, mid) if short(k, mid) <= near else (mid, hi)
        need[k] = hi
    pad = lambda a, m: np.concatenate([a[-1 - m:-1], a, a[1:1 + m]]) if sc.seat.loop else np.pad(a, m, mode="edge")
    a = pad(need, 5)
    a = np.array([a[i:i + 11].max() for i in range(n)])
    w = np.exp(-.5 * (np.arange(-12, 13) / 4.5) ** 2)
    d = np.convolve(pad(a, 12), w / w.sum(), "valid") if n > 13 else a
    sc.pelvis = sc.pelvis + np.array([along(k, d[k]) for k in range(n)])
    sc.pp = sc.pp + .4 * d
    sc.cp = sc.cp + d
    sc.hp = sc.hp + .15 * d                                                          # the chin a little lower too
    sc.reach = sc.reach + .25 * d
    sc.leant = d


def rest(st, stride, T=None):
    """It stands: upright and awake, short in the stirrups, one hand in the ruff."""
    sc = R.sit_still(st, stride, T)
    sc.pp += 3
    sc.cp += 3
    return sc


def wary(st, stride):
    """It pricks its ears at something: half out of the seat, both hands in the ruff, eyes ahead."""
    return perch(st, .035, .02, 36, 20, 7, .7, .7, 6, .7, 3, 3, .8)


def walk(st, stride):
    """In the seat, but only just: the hips sway with the back, the shoulders against it, the head stays with the way."""
    sc = perch(st, .014, .0, 17, 5, 15, .5, 1.1, 9, .1, 5, 1, .9)
    sc.pr += .3 * rested(st.roll, st.loop)
    sc.cr += -.55 * st.follow(rested(st.roll, st.loop), 8, .45)
    return sc


def trot(st, stride):
    """Out of the seat, bouncing on the knees, twice a stride."""
    sc = perch(st, .085, .015, 47, 32, 19, .24, 1.0, 12, .85, 7, 2, .5)
    bounce = st.follow(rested(st.dip[:, 1], True), 21, .20)
    sc.pelvis += seat(st, 0, .55 * bounce, 0)
    sc.hp += 70 * st.follow(bounce, 12, .4)
    return sc


def canter(st, stride):
    """Hips high over the withers, rocked through once a stride."""
    return perch(st, .095, .010, 58, 40, 13, .32, 1.25, 11, 1, 11, 2, .4)


def gallop(st, stride):
    """Along the neck, hips high and back, thrown forward and back; the hands go out with the neck and the elbows fold as it comes back."""
    sc = perch(st, .105, -.010, 71, 50, 11, .30, 1.45, 11, 1, 13, 3, .25)
    drive = st.follow(rested(st.pitch, True), 13, .32)
    k = drive / max(np.abs(drive).max(), 1e-6)
    sc.pelvis += seat(st, 0, .012 * k, .050 * k)
    sc.cp += 7.0 * st.soft(k, .02, .05)
    sc.hp -= 4
    return sc


def swim(calm):
    def part(st, stride):
        """In the water: hips up out of the wet, hands high in the ruff."""
        sc = perch(st, .055, .02, 40, 24, 8, .6, .9 * calm, 7, .8, 17, 3, .9)
        sc.shrug += 3
        return sc
    return part


def turns(part, side, deep=1.0):
    def turning(st, stride):
        """In a turn, side 1 to the right: eyes and head go first, the whole body comes in with them, the weight on the inner foot, the inner knee open and the outer hand on the neck."""
        sc = part(st, stride)
        sc.pr -= side * 6 * deep
        sc.cr -= side * 11 * deep
        sc.hr += side * 6 * deep
        sc.py += side * 5 * deep
        sc.cy += side * 9 * deep
        sc.hy += side * 20 * deep
        sc.pelvis = sc.pelvis + seat(st, side * .040 * deep, -.006 * deep, 0)
        for s in (-1, 1):
            inner = s == side
            sc.hand[s] = sc.hand[s] + seat(st, side * (.030 if inner else .020) * deep, -.012 * deep if inner else .012 * deep, -.020 * deep if inner else .025 * deep)
        return sc
    return turning


def still(st, stride):
    """The seat at rest, for the ends of single moves."""
    sc = R.rest_of(st)
    sc.pp += 3
    sc.cp += 3
    return sc


def stop(st, stride):
    """Out of the gallop it props on its fore paws, once hard and once more: the rider is thrown up the neck, the hands catch it, and as it stands the hips drop back into the seat."""
    run = gallop(st, stride)
    sc = still(st, stride)
    t = st.t
    k = R.keyed(t, (0, .3), (.38, .3), (.56, 1), (.80, .45), (1.02, .75), (1.36, 0), (9, 0))
    late = st.follow(k, 13, .42)
    back = R.keyed(t, (0, 0), (1.12, 0), (1.38, 1), (1.72, 0), (9, 0))
    sc.pp += 24 * k + .4 * st.pitch - 5 * back
    sc.cp += 44 * late - 9 * back
    sc.hp += 11 * st.follow(k, 9, .4) - 12 * k + 4 * back
    sc.slump += 8 * np.clip(late, 0, 1.3) + 4 * back
    sc.shrug += 6 * late
    sc.pelvis += seat(st, 0, .075 * k, .050 * k)
    sc.heel += 9 * k
    for s in (-1, 1):
        ruff = held(s)                                                              # the fists are in the hair of the neck and go where it goes: half as far as the neck itself, for the hair gives
        hold = .72 * st.at(ruff, st.withers) + .28 * st.at(ruff, st.neck)
        up = np.clip(1.3 * late, 0, 1)[:, None]
        sc.hand[s] = sc.hand[s] * (1 - up) + hold * up
        sc.elbow[s] = np.array([s * .70, -.55, -.48]) + np.outer(late, [s * .25, .30, 0])
    sc.give = .7
    return R.mixed(run, sc, R.smooth_all(t, .30, .56))


def gather(st, stride):
    """It freezes and sinks on its hocks to spring: the rider goes down along the neck with it, still but for a breath."""
    low = perch(st, .045, .015, 60, 40, 7, .7, .5, 6, 1, 31, 3, .2)
    return R.mixed(still(st, stride), low, R.keyed(st.t, (0, 0), (.06, 0), (.50, 1), (9, 1)))


def ruffed(st, sc, reach, neck=.28):
    """Both fists in the hair of the neck. reach (one number a picture): 0 where they lie at rest, 1 all the way up in the ruff. neck: how much of its way they go with the neck and not with the withers."""
    neck = np.broadcast_to(np.asarray(neck, float), (st.n,))[:, None]
    for s in (-1, 1):
        ruff = held(s)
        hold = (1 - neck) * st.at(ruff, st.withers) + neck * st.at(ruff, st.neck)
        sc.hand[s] = st.at(R.REIN[s]) * (1 - reach[:, None]) + hold * reach[:, None]


def spring(st, stride):
    """Straight up and head first down again, and never a hand off the ruff: pressed to the neck as it shoots up; over the top the back drops away and the rider flies up out of the saddle as far as the arms let them;
    then all the way down they hang back on both fists, the feet braced ahead."""
    sc = R.rest_of(st)
    t, end = st.t, st.t[-1]
    p = st.soft(st.pitch, .03)
    k = R.keyed(t, (0, .85), (.08, 1), (.26, 1), (.48, 0), (end, 0))
    over = R.keyed(t, (0, 0), (.22, 0), (.46, 1), (.66, .85), (1.15, .30), (end, .30))
    fall = R.keyed(t, (0, 0), (.36, 0), (.74, 1), (end, 1))
    late = st.follow(over, 12, .45)
    sway = np.sin(R.TAU * t / 1.2) * fall
    sc.pp = .8 * p + R.keyed(t, (0, 38), (.08, 44), (.26, 44), (.48, 42), (.80, 26), (end, 26))
    sc.cp = p + st.follow(R.keyed(t, (0, 66), (.08, 74), (.26, 74), (.46, 64), (.80, 47), (end, 47)), 16, .6)
    sc.hp = .45 * p + 6 * k - 6 * late + 10 * fall
    sc.pelvis = st.sit + seat(st, .012 * sway, .045 * k + .130 * late + .020 * fall, .020 * k - .035 * fall)
    sc.pr += 2.5 * sway
    sc.cr -= 4.0 * st.follow(sway, 9, .5)
    sc.hr += 2.0 * sway
    sc.arch += 5
    sc.shrug += 4 + 5 * late
    sc.slump += 5 * fall
    sc.knee = np.array([1.12, .16, .80])
    sc.heel += 4 * k - 12 * late + 12 * fall
    sc.reach += 6 + 5 * fall
    ruffed(st, sc, 1 - .42 * fall, .28 - .2 * np.maximum(fall, over))
    for s in (-1, 1):
        sc.elbow[s] = np.array([s * .86, -.36, -.46]) + np.outer(fall, [s * .06, -.22, .02])
    sc.give = .5
    return sc


def touch(rests=0.0, deep=1.0):
    def part(st, stride):
        """Fore paws and nose strike the ground: out of the air down into the saddle and on over the neck, the arms give, the chin goes down on the hands; it pushes itself up again and takes the rider along."""
        sc = still(st, stride)
        t, w = st.t, rests
        p = st.soft(st.pitch, .03)
        k = R.keyed(t, (0, 1), (.05, 1), (.20, 0), (9, 0))
        hit = deep * R.keyed(t, (0, 0), (.03, 0), (.19, 1), (.34 + w, .85), (.78 + w, 0), (9, 0))
        late = st.follow(hit, 14, .42)
        sc.pp = (.8 * p + 26) * k + (sc.pp + .40 * p + 20 * hit) * (1 - k)
        sc.cp = (p + 47) * k + (sc.cp + .30 * p + 46 * late) * (1 - k)
        sc.hp = (.45 * p + 10) * k + (sc.hp + 14 * st.follow(hit, 9, .4) - 12 * hit) * (1 - k)
        sc.pelvis = sc.pelvis + seat(st, 0, .059 * k, -.035 * k + .040 * late)
        sc.slump += 5 * k + 10 * late
        sc.shrug += 4 * k + 7 * late
        sc.heel += 12 * k + 6 * hit
        sc.reach += 11 * k + 6 * hit
        ruffed(st, sc, np.clip(.58 * k + 1.1 * late, 0, 1), .08 + .20 * (1 - k))
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * .70, -.55, -.48]) + np.outer(np.clip(late, 0, 1), [s * .25, .30, 0])
        sc.give = .7
        return sc
    return part


def jump(st, stride):
    """Up: folded along the neck, hips high, hands given all the way."""
    sc = R.ride_jump(st, stride)
    k = R.keyed(st.t, (0, .4), (.18, 1), (st.t[-1], 1))
    sc.pp += 8 * k
    sc.cp += 9 * k
    sc.hp -= 6 * k
    sc.pelvis += seat(st, 0, .030 * k, -.015 * k)
    return sc


def land(st, stride):
    sc = R.ride_land(st, stride)
    hit = R.keyed(st.t, (0, 0), (.05, 0), (.17, 1), (.24, 1), (.55, 0), (9, 0))
    late = st.follow(hit, 14, .42)
    sc.cp += 9 * late
    sc.hp += 5 * st.follow(hit, 9, .4)
    sc.pelvis += seat(st, 0, .020 * (1 - hit) * R.keyed(st.t, (0, 1), (.5, 0), (9, 0)), .012 * hit)
    return sc


def land_run(st, stride):
    return R.mixed(land(st, stride), canter(st, stride), R.smooth_all(st.t, .20, .55))


def hit(st, stride):
    """Something struck it: thrown aside, and caught at the ruff."""
    sc = still(st, stride)
    k = R.keyed(st.t, (0, 0), (.10, 1), (.30, -.4), (.55, 0), (9, 0))
    late = st.follow(k, 13, .4)
    sc.cr += 12 * late
    sc.cp += 13 * np.abs(late)
    sc.hr += 7 * st.follow(k, 9, .4)
    sc.pelvis += seat(st, .02 * k, .02 * np.abs(k), 0)
    return sc


# what the animal does -> what the rider does; and the clips a horse has none of
PARTS = dict(
    saddle=rest, saddle_walk=walk, saddle_trot=trot, saddle_canter=canter, saddle_gallop=gallop, saddle_canter_off=canter, saddle_gallop_off=gallop,
    saddle_walk_left=turns(walk, -1, .5), saddle_walk_right=turns(walk, 1, .5), saddle_trot_left=turns(trot, -1, .8), saddle_trot_right=turns(trot, 1, .8),
    saddle_canter_left=turns(canter, -1, .9), saddle_canter_right=turns(canter, 1, .9), saddle_gallop_left=turns(gallop, -1), saddle_gallop_right=turns(gallop, 1),
    saddle_swim=swim(1), saddle_swim_left=turns(swim(1), -1, .5), saddle_swim_right=turns(swim(1), 1, .5), saddle_tread=swim(.6),
    saddle_jump=jump, saddle_leap=jump, saddle_land=land, saddle_land_run=land_run, saddle_land_run_off=land_run, saddle_stop=stop, saddle_stop_short=stop, saddle_leap_gather=gather,
    saddle_leap_spring=spring, saddle_leap_land=touch(), saddle_leap_land_hard=touch(.30, 1.25))
CLIPS = dict(
    saddle_alert=((("alert", 1),), wary, True),
    saddle_walk_back=((("walk_back", 1),), walk, True),
    saddle_turn_left=((("turn_left", 1),), turns(walk, -1, .5), True),
    saddle_turn_right=((("turn_right", 1),), turns(walk, 1, .5), True),
    saddle_hit=((("hit", 1),), hit, False),
)


# Getting on and off (mount.HOLDS, for the left side): the fox's saddle lies 36 cm lower than the horse's, its seat only 18, so the horse's places hung a hand's length above it in the air.
# front, rear: the saddle's near edge; near: the pommel; far: the cantle; past: round the hip
GRIPS = dict(front=(-.36, 1.77, .40), rear=(-.345, 1.76, -.14), near=(-.075, 2.045, .29), far=(.03, 2.03, -.10), past=(.42, 2.22, .10))


def mounts(name, part):
    """Getting on and off as on the horse, with the hands on this animal's own saddle."""
    left = name[len("saddle_down_") if "down" in name else len("saddle_up_")] == "l"

    def on(st, stride):
        def at_rest(st, h):
            """The left hand in the ruff; the right one, whose last way to the thigh is the body's own, on what it held."""
            return rest(st, stride, 8.0).hand[-1] if h == -1 else np.array(GRIPS["far" if left else "near"]) * [1 if left else -1, 1, 1]
        R.mount.HOLDS = GRIPS | {"rest": at_rest}
        try:
            sc = part(st, stride)
        finally:
            R.mount.HOLDS = None
        up = "_up_" in name
        if up:
            sc.steady = .07                                                          # the swinging leg's knee changes sides over the saddle; it flipped over within two pictures
        c = st.t - (st.t[-1] - R.mount.TAIL["up"] - R.mount.ways.UP["seated"]) if up else st.t
        sc.on[1] = 1 - R.smooth_all(c, .82, 1.10) if up else R.smooth_all(c, .02, .20)
        return sc
    return on


def perched(clips, table):
    """rider.others() for an animal one perches on. table: what it found so far."""
    R.mount.sit_still = rest                                                         # getting on ends, and getting down begins, as this rider sits
    out = {n: (mine, mounts(n, part) if n.startswith(("saddle_up_", "saddle_down_l", "saddle_down_r")) else PARTS.get(n, part), loop) for n, (mine, part, loop) in table.items()}
    done = {mine for mine, _, _ in out.values()}
    for name, (parts, part, loop) in CLIPS.items():
        if all(clips.get(c) == c for c, _ in parts) and tuple(parts) not in done:
            out[name] = parts, part, loop
    return out
