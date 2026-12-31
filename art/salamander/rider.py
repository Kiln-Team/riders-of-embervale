# SPDX-License-Identifier: MIT
"""How one rides the salamander: low, both fists in the loop in front of the seat (nothing goes to its mouth), the hips with the trunk as it snakes, the shoulders late and against it, the head quiet. On the wall flat over
its neck and clamped on: the same clip is ridden upward, along and headfirst down, so nobody hangs back and nobody leans to where the ground is; only the face is lifted to where it goes. art/anim/rider.py asks (`others`)."""
import numpy as np

SADDLE = .115                                                                                    # metres its pad lifts them
NECK, SITS, FLANK = (.27, 1.155, .55), (.22, 1.19, .345), (.63, .66, -.30)                             # where the wrists, lying and sitting, and the toe joints are on its bare skin, as it stands at rest
HOLDS = ("saddle_jump", "saddle_leap", "saddle_land", "saddle_land_run", "saddle_stop")            # the horse's own, only lower and with the hands in the loop


def clips(r, has):
    """{name: (its clips, part, loop)}. r: the module rider.py; has: {clip: the clip that is played for it}."""
    TAU, up_, run = r.TAU, r.smooth_all, r.between

    def grip(sc):
        """Both fists stay in the loop, whatever the part under it has done with reins."""
        for s in (-1, 1):
            sc.hand[s] = sc.seat.at(r.REIN[s])
            sc.elbow[s] = np.array([s * .86, -.34, -.46])
        sc.fist = 0 * sc.fist + 1.0
        return sc

    def side(st):
        """-1 .. 1: where the back is, to the right, in the swing of a stride; and its half width in metres."""
        x = st.soft(st.dip[:, 0], .02)
        x = x - (x[:-1].mean() if st.loop else x.mean())
        w = max(np.abs(x).max(), 1e-4)
        return x / w, w

    def low(st, stride, hips, chest, look, sway=1.0, back=0.0, up=0.0, quick=9.0):
        """hips, chest: degrees they lean; look: how far the face is turned down; back, up: metres the seat slides; quick: how fast the shoulders answer, rad/s."""
        sc = r.Score(st)
        q, w = side(st)
        big = min(w / .045, 1.0) * sway
        late, last = st.follow(q, quick, .42), st.follow(q, quick * .70, .40)
        sc.pp += hips + .80 * st.pitch
        sc.pr += .90 * st.roll - 1.8 * big * q
        sc.py += .9 * st.yaw + 4.0 * big * late                                              # one hip goes ahead, then the other
        sc.cp += chest + .35 * st.follow(st.pitch, 9, .45)
        sc.cr += 6.0 * big * late + .25 * st.roll
        sc.cy += .55 * st.yaw - 6.0 * big * last                                             # its trunk bends from side to side more than the others': shoulders against the hips
        sc.hp += look
        sc.hr += -2.2 * big * last
        sc.hy += 2.4 * big * last
        sc.slump += 4.0
        sc.reach += 7
        sc.shrug += 2.0
        sc.knee = np.array([1.45, .16, .55])
        sc.heel += -4
        sc.pelvis = sc.pelvis + np.einsum("nab,b->na", st.M[:, :3, :3], [0, up, -back])
        return grip(sc)

    def gaze(sc, T, wide, seed):
        """A look to one side, held, then to the other; the shoulders go a little with it."""
        w = r.wander(T, seed, (1, 2))
        far = np.tanh(2.0 * w(sc.seat.t))
        sc.hy += wide * far
        sc.cy += .24 * wide * np.tanh(2.0 * w(sc.seat.t - .16))
        sc.hp += .08 * wide * np.abs(far)
        return sc

    def rest(st, stride, T=None):
        """At rest: low, one fist in the loop, the other hand on the thigh; the rider looks round."""
        T = T or st.t[-1]
        sc = low(st, stride, 14, 34, -5, 0)
        sc.reach += 5
        sc.on[1][:] = 0
        r.alive(sc, T, 2, 1.3, .6, 23)
        gaze(sc, T, 24, 29)
        w = r.wander(T, 31, (1, 2))(st.t)                                                    # the weight goes from one hip to the other
        sc.cr += 4.0 * w
        sc.pr += 2.0 * w
        sc.hr -= 2.4 * w
        sc.pelvis[:, 0] += .012 * w
        lean = r.wander(T, 37, (1, 2))(st.t)
        sc.pp += 2.0 * lean
        sc.cp += 3.5 * lean
        return sc

    def walk(st, stride):
        sc = low(st, stride, 15, 36, -5, 1.0)
        r.alive(sc, st.t[-1], 1, .8, .9, 31)
        return sc

    def trot(st, stride):
        """Out of the seat by a hand's breadth: the knees take what comes, the trunk swings under them."""
        sc = low(st, stride, 23, 42, -4, 1.2, .012, .028, 10.5)
        sc.pelvis = sc.pelvis * .55 + st.soft(sc.pelvis, .12) * .45
        sc.give = 1.5
        r.alive(sc, st.t[-1], 2, .8, .5, 37)
        return sc

    def gallop(st, stride):
        """Low over the loop, the elbows out; the back comes up and throws the rider into the knees at every bound."""
        sc = low(st, stride, 30, 50, -4, 1.0, .026, .042, 11)
        sc.pelvis = sc.pelvis * .5 + st.soft(sc.pelvis, .14) * .5
        late, whip = st.follow(st.pitch, 12, .38), st.follow(st.pitch, 8.5, .36)
        sc.cp += 1.1 * late
        sc.hp += -.7 * whip
        sc.slump += 5.0 * np.clip(st.follow(st.push(), 14, .4), -1.2, 1.4)
        sc.give = 1.8
        r.alive(sc, st.t[-1], 3, .8, .25, 41)
        return sc

    def swim(st, stride):
        sc = low(st, stride, 15, 36, -4, 1.0, 0, .004, 8)
        r.alive(sc, st.t[-1], 2, 1.0, 1.0, 43)
        return sc

    def tread(st, stride):
        sc = low(st, stride, 14, 35, -3, .8, 0, .002, 5)
        sc.reach += 5
        r.alive(sc, st.t[-1], 3, 1.2, .5, 47)
        return gaze(sc, st.t[-1], 18, 61)

    def fast(st, stride):
        """Low over the loop against the spray."""
        sc = low(st, stride, 40, 60, 2, 1.1, .055, .012, 14)
        sc.shrug += 6
        sc.slump += 4
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * 1.0, .0, -.50])
        r.alive(sc, st.t[-1], 2, .8, .2, 53)
        return sc

    def lower(part):
        def made(st, stride):
            sc = part(st, stride)
            least = lambda x, most, soft: most + soft * np.logaddexp(0, (x - most) / soft)       # noqa: E731  the horse's rider leans back when it pulls up: with both hands in the loop nobody gets further back than the arms are long
            sc.pp, sc.cp, sc.hp = least(sc.pp + 13, 13, 2.5), least(sc.cp + 24, 34, 3), sc.hp + 1
            sc.knee = np.array([1.45, .16, .55])
            return grip(sc)
        return made

    def turned(part, way, deep=1.0):
        """Into a turn: eyes first, the shoulders after them, the weight on the inner stirrup."""
        def made(st, stride):
            sc = r.looking(part, way, deep)(st, stride)
            sc.cr -= way * 4.0 * deep
            return grip(sc)
        return made

    # -------------------------------------------------------------------------------------------- on the wall
    def cling(st, stride, sway=1.0, hips=57, chest=75, look=-34, back=.105, quick=8.0):
        """Flat over its neck, knees and elbows clamped to it, the face up to where it goes."""
        sc = low(st, stride, hips, chest, look, sway, back, .006, quick)
        sc.shrug += 6
        sc.slump += 1
        sc.reach += 1
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * .98, -.20, -.32])
        sc.knee = np.array([1.40, .12, .65])
        sc.heel += 3
        return sc

    def pulled(st, quick):
        """-1 .. 1: how the seat goes ahead from under them and waits again, a little late."""
        z = st.soft(st.dip[:, 2], .02)
        z = z - (z[:-1].mean() if st.loop else z.mean())
        return -st.follow(z / max(np.abs(z).max(), .01), quick, .4)

    def climb(st, stride):
        """Every grip pulls it on: it goes ahead from under them, the arms lengthen and draw them after it."""
        sc = cling(st, stride, 1.15)
        late = pulled(st, 11)
        sc.cp += 2.0 * late
        sc.slump += 2.4 * late
        r.alive(sc, st.t[-1], 1, .7, .3, 67)
        return sc

    def climb_fast(st, stride):
        """Pulled along by the arms at every reach."""
        sc = cling(st, stride, 1.25, 60, 78, -36, .115, 11)
        late = pulled(st, 14)
        sc.cp += 2.4 * late
        sc.slump += 3.0 * late
        sc.give = 1.4
        r.alive(sc, st.t[-1], 2, .7, .2, 71)
        return sc

    def hangs(st, stride):
        """Holding on while it clings: breath by breath, and a look over one shoulder, then the other, down to the ground."""
        T, t = st.t[-1], st.t
        sc = cling(st, stride, .8, 52, 69, -20, .09)
        r.alive(sc, T, 3, 1.6, .5, 73)
        far = np.tanh(2.6 * r.wander(T, 79, (1, 2))(t))
        sc.hy += 46 * far
        sc.hp += 22 * np.abs(far)
        sc.cy += 9 * np.tanh(2.6 * r.wander(T, 79, (1, 2))(t - .14))
        sc.cr += 3.5 * far
        return sc

    def slips(st, stride):
        """It gives way under them: thrown flat, head down between the arms, then a look down past the shoulder."""
        T, t = st.t[-1], st.t
        beat = .5 - .5 * np.cos(TAU * t / T)
        sc = cling(st, stride, 1.2, 62, 79, -4, .12, 12)
        sc.shrug += 5
        jerk = st.soft(st.pitch, .02) - st.follow(st.pitch, 10, .4)
        sc.cp += -1.2 * jerk + 2.5 * np.sin(TAU * t / T)
        sc.hy += -24 * beat
        sc.hp += 16 * beat
        sc.give = 1.4
        return sc

    def blend(first, then, a, b):
        """One posture goes over into another between a and b seconds."""
        def made(st, stride):
            return run(first(st, stride), then(st, stride), up_(st.t, a, b))
        made.stays = True
        return made

    calm = lambda st, stride: rest(st, stride, 6.0)                                        # noqa: E731

    def onto(first, at, hit):
        """Onto the wall: into the stirrups and forward as it rears up to it, thrown against its neck where the hands catch, and clamped on."""
        def made(st, stride):
            t = st.t
            sc = run(first(st, stride), cling(st, stride, .6), up_(t, 0, at))
            blow = up_(t, hit - .03, hit + .05) * (1 - up_(t, hit + .06, hit + .34))
            sc.cp += 9 * blow
            sc.hp += 15 * blow
            sc.slump += 8 * blow
            sc.shrug += 6 * blow
            sc.give = 1.6
            return sc
        made.stays = True
        return made

    def over(st, stride):
        """Over the edge: flat while it heaves itself up, the hips come out of the seat as the hind legs push, and up again when it stands."""
        t = st.t
        sc = run(cling(st, stride, .8, 58, 76, -32, .105), calm(st, stride), up_(t, .66, 1.28))
        heave = up_(t, .30, .54) * (1 - up_(t, .62, .98))
        sc.cp += 8 * heave
        sc.slump += 4 * heave
        sc.pelvis = sc.pelvis + np.einsum("nab,b,n->na", st.M[:, :3, :3], [0, .030, .020], heave)
        sc.hp += -6 * up_(t, .45, .70) * (1 - up_(t, .80, 1.15))
        sc.give = 1.5
        return sc
    over.stays = True

    def off(st, stride):
        """The push from the wall: small and tight on its back while it turns in the air, opened for the ground."""
        t = st.t
        sc = run(cling(st, stride, .5), trot(st, stride), up_(t, .52, .92))
        tuck = up_(t, .06, .24) * (1 - up_(t, .55, .88))
        sc.cp += 7 * tuck
        sc.hp += 20 * tuck
        sc.shrug += 7 * tuck
        sc.slump += 6 * tuck
        look = up_(t, .30, .50) * (1 - up_(t, .70, .95))
        sc.hy += 18 * look
        sc.give = 1.5
        return sc
    off.stays = True

    # -------------------------------------------------------------------------------------------- what it can do
    def huddled(st, stride):
        """Behind its raised back and tail: small, the face behind the arms, shaken by the heat."""
        T, t = st.t[-1], st.t
        sc = low(st, stride, 40, 62, 38, .6, .045, 0, 8)
        sc.shrug += 9
        sc.slump += 8
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * .95, .10, -.20])
        n = max(round(T / .22), 1)
        sc.cr += .5 * np.sin(TAU * n * t / T)
        sc.hr += .6 * np.sin(TAU * (n + 1) * t / T + 1)
        r.alive(sc, T, 2, 1.2, .3, 83)
        return sc

    def lifted(st, stride):
        """Over the warm air: up in the stirrups' width, the face turned up after the sparks."""
        T, t = st.t[-1], st.t
        sc = low(st, stride, 14, 32, -38, .6, 0, .004, 7)
        sc.reach += 4
        r.alive(sc, T, 2, 1.6, .5, 89)
        sc.hy += 10 * np.tanh(2 * r.wander(T, 97, (1, 2))(t))
        return sc

    def bitten(st, stride):
        """Back with its head, forward into the loop as the jaws clap shut, and home."""
        t = st.t
        T = t[-1]
        w = up_(t, .02, .20) * (1 - up_(t, T - .32, T - .02))
        sc = run(calm(st, stride), low(st, stride, 24, 42, -2, .8, .02, .010, 11), w)
        sc.pp += 5 * up_(t, .20, .40) * (1 - up_(t, .44, .72)) - 5 * up_(t, .02, .16) * (1 - up_(t, .18, .32))
        clap = up_(t, .36, .43) * (1 - up_(t, .46, .74))
        sc.cp += 11 * clap
        sc.hp += 7 * clap
        sc.slump += 5 * clap
        sc.shrug += 4 * w
        sc.give = 1.5
        return sc

    def whipped(st, stride):
        """Its hips go one way, the shoulders stay behind; a look back to where the tail strikes."""
        t = st.t
        T = t[-1]
        w = up_(t, .02, .22) * (1 - up_(t, T - .40, T - .02))
        sc = run(calm(st, stride), low(st, stride, 20, 38, 2, 1.3, .012, .012, 10), w)
        look = up_(t, .10, .34) * (1 - up_(t, .58, .92))
        sc.hy += -52 * look
        sc.cy += -16 * up_(t, .16, .40) * (1 - up_(t, .60, .98))
        sc.hp += 6 * look
        sc.shrug += 4 * w
        sc.give = 1.4
        return sc

    # -------------------------------------------------------------------------------------------- without a saddle, on the wild one
    def bared(part, nearer=0.):
        """The same on its bare skin: a hand's breadth lower, the hands flat between its shoulder blades instead of in the loop, the feet clamped to its flanks behind the ribs."""
        def made(st, stride):
            sc = part(st, stride)
            sc.pelvis = sc.pelvis + np.einsum("nab,b->na", st.M[:, :3, :3], [0, -SADDLE, .02])
            far = np.interp(sc.cp, (40, 58, 77), (0, .35, 1))                                                  # who sits up has them nearer
            hold = lambda s: np.einsum("nab,nb->na", st.withers[:, :3, :3], (np.array(SITS) + [0, 0, -nearer] + far[:, None] * (np.array(NECK) - SITS)) * [s, 1, 1]) + st.withers[:, :3, 3]          # noqa: E731
            sc.hand = {s: hold(s) for s in (-1, 1)}
            sc.palm = {s: np.zeros(st.n) + .55 for s in (-1, 1)}
            sc.fist = np.zeros(st.n) + .25
            for s in (-1, 1):
                sc.elbow[s] = np.array([s * 1.0, .10, -.35])
                sc.free[s] = np.ones(st.n)
                sc.toe[s] = np.einsum("nab,b->na", st.M[:, :3, :3], np.array(FLANK) * [s, 1, 1]) + st.M[:, :3, 3]
                sc.bare[s] = np.array([s * 1.25, .10, .75])
                sc.tip[s] = np.zeros(st.n) - 24
            sc.reach += 6
            return sc
        made.stays = getattr(part, "stays", False)
        return made

    r.mount.sit_still = rest                                                                   # getting on ends in this, getting off begins with it
    clip = lambda n: (has[n], 1)                                                           # noqa: E731
    out = {}
    for name, n, part, turns in (("saddle", "idle", rest, 0), ("saddle_walk", "walk", walk, .8), ("saddle_trot", "trot", trot, 1), ("saddle_gallop", "gallop", gallop, 1), ("saddle_swim", "swim", swim, .8),
                                 ("saddle_swim_fast", "swim_fast", fast, 1), ("saddle_tread", "tread", tread, 0)):
        out[name] = (clip(n),), part, True
        for end, way in (("left", -1), ("right", 1)) if turns else ():
            out[f"{name}_{end}"] = (clip(f"trot_fast_{end}" if n == "trot" else f"{n}_{end}"),), turned(part, way, turns), True
    for n, part in (("climb", climb), ("climb_left", turned(climb, -1, .7)), ("climb_right", turned(climb, 1, .7)), ("climb_turn_left", turned(climb, -1, .9)), ("climb_turn_right", turned(climb, 1, .9)), ("climb_fast", climb_fast),
                    ("climb_idle", hangs), ("climb_slip", slips), ("shield", huddled), ("updraft", lifted)):
        out[f"saddle_{n}"] = (clip(n),), part, True
    for n, part in (("climb_in", onto(trot, .34, .40)), ("climb_in_air", onto(trot, .26, .38)), ("climb_over", over), ("climb_off", off), ("shield_in", blend(calm, huddled, .04, .34)), ("shield_out", blend(huddled, calm, .10, .50)),
                    ("updraft_in", blend(calm, lifted, .10, .60)), ("updraft_out", blend(lifted, calm, .10, .60)), ("bite", bitten), ("tail", whipped)):
        out[f"saddle_{n}"] = (clip(n),), part, False
    for n, part, loop in (("climb", climb, True), ("climb_idle", hangs, True), ("climb_in", onto(walk, .34, .40), False), ("climb_over", over, False), ("sit", rest, True)):
        out[f"bare_{n}"] = (clip("idle" if n == "sit" else n),), bared(part, -.04 if n == "climb_in" else 0.), loop
    for name in HOLDS:
        parts, part, loop = r.CLIPS[name]
        out[name] = tuple((has[c], k) for c, k in parts), lower(part), loop
    return out
