# SPDX-License-Identifier: MIT
"""How one rides a crocodile: crouched low behind the two horns of the saddle, both hands on them (they never leave them as on reins), the hips with the snaking trunk, the shoulders late and against
it, the head quiet. In the fast swim flat forward against the spray, in the dive pressed to the back. art/anim/rider.py asks (`others`)."""
import importlib.util
from pathlib import Path

import numpy as np

_spec = importlib.util.spec_from_file_location("croc_bareback", Path(__file__).with_name("bareback.py"))
wild = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(wild)

HOLDS = ("saddle_jump", "saddle_leap", "saddle_land", "saddle_land_run", "saddle_stop")            # the horse's own, only lower and with the hands on the horns


def clips(r, has):
    """{name: (its clips, part, loop)}. r: the module rider.py; has: {clip: the clip that is played for it}."""
    TAU = r.TAU

    def grip(sc, tight=1.0):
        """Both fists stay where the horns are, whatever the part under it has done with reins."""
        st = sc.seat
        for s in (-1, 1):
            sc.hand[s] = st.at(r.REIN[s])
            sc.elbow[s] = np.array([s * (.92 - .10 * tight), -.30, -.50])
        sc.fist = 0 * sc.fist + 1.0
        return sc

    def side(st):
        """-1 .. 1: where the back is, to the right, in the swing of a stride; and its half width in metres."""
        x = st.soft(st.dip[:, 0], .02)
        x = x - (x[:-1].mean() if st.loop else x.mean())
        w = max(np.abs(x).max(), 1e-4)
        return x / w, w

    def crouch(st, stride, hips, chest, look, sway=1.0, back=0.0, up=0.0, quick=9.0):
        """hips, chest: degrees they lean; look: how far the face is turned down; back, up: metres the seat slides; quick: how fast the shoulders answer, rad/s."""
        sc = r.Score(st)
        q, w = side(st)
        big = min(w / .041, 1.0) * sway
        late, last = st.follow(q, quick, .42), st.follow(q, quick * .72, .40)
        sc.pp += hips + .85 * st.pitch
        sc.pr += .95 * st.roll - 1.5 * big * q
        sc.py += .9 * st.yaw + 3.2 * big * late                                              # one hip goes ahead, then the other
        sc.cp += chest + .35 * st.follow(st.pitch, 9, .45)
        sc.cr += 6.5 * big * late + .25 * st.roll                                           # the hips swing out from under the shoulders
        sc.cy += .6 * st.yaw - 5.0 * big * last
        sc.hp += look
        sc.hr += -2.2 * big * last
        sc.hy += 2.0 * big * last
        sc.slump += 5.0
        sc.reach += 8
        sc.shrug += 2.0
        sc.knee = np.array([.20, .0, 1.0])                                                   # the thighs down along the flaps, the shins a little back to the pegs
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
        """At rest: low, one hand on a horn, the other on the thigh; the rider looks round for what the animal may be looking at."""
        T = T or st.t[-1]
        sc = crouch(st, stride, 7, 21, 5, 0)
        sc.reach += 5
        sc.on[1][:] = 0
        r.alive(sc, T, 2, 1.3, .6, 23)
        gaze(sc, T, 24, 29)
        w = r.wander(T, 31, (1, 2))(st.t)                                                    # the weight goes from one hip to the other
        sc.cr += 4.5 * w
        sc.pr += 2.0 * w
        sc.hr -= 2.4 * w
        sc.pelvis[:, 0] += .012 * w
        lean = r.wander(T, 37, (1, 2))(st.t)
        sc.pp += 2.0 * lean
        sc.cp += 3.5 * lean
        return sc

    def walk(st, stride):
        sc = crouch(st, stride, 9, 25, 3, 1.0)
        r.alive(sc, st.t[-1], 1, .8, .9, 31)
        return sc

    def trot(st, stride):
        """Out of the seat by a hand's breadth: the knees take what comes, the trunk swings under them."""
        sc = crouch(st, stride, 20, 37, 1, 1.25, .015, .030, 10.5)
        sc.pelvis = sc.pelvis * .55 + st.soft(sc.pelvis, .12) * .45
        sc.give = 1.5
        r.alive(sc, st.t[-1], 2, .8, .5, 37)
        return sc

    def gallop(st, stride):
        """Low over the horns, the elbows out; the back comes up and the rider is thrown into the knees at every bound."""
        sc = crouch(st, stride, 28, 48, -1, 1.1, .030, .045, 11)
        sc.pelvis = sc.pelvis * .5 + st.soft(sc.pelvis, .14) * .5
        late, whip = st.follow(st.pitch, 12, .38), st.follow(st.pitch, 8.5, .36)
        sc.cp += 1.1 * late
        sc.hp += -.7 * whip
        sc.slump += 5.0 * np.clip(st.follow(st.push(), 14, .4), -1.2, 1.4)
        sc.give = 1.8
        r.alive(sc, st.t[-1], 3, .8, .25, 41)
        return sc

    def swim(st, stride):
        """In water to the shins: the seat goes with the tail's beat, hands dry."""
        sc = crouch(st, stride, 10, 26, 2, 1.0, 0, .004, 8)
        r.alive(sc, st.t[-1], 2, 1.0, 1.0, 43)
        return sc

    def tread(st, stride):
        sc = crouch(st, stride, 8, 22, 5, .8, 0, .002, 5)
        sc.reach += 5
        r.alive(sc, st.t[-1], 3, 1.2, .5, 47)
        return gaze(sc, st.t[-1], 18, 61)

    def fast(st, stride):
        """Flat over the horns, the face behind the fists, the whole body shaken by the speed."""
        sc = crouch(st, stride, 47, 66, 5, 1.2, .085, .012, 15)
        T, t = st.t[-1], st.t
        n = max(round(T / .16), 1)                                                            # small quick knocks of the water, whole ones in a round
        a, b = np.sin(TAU * n * t / T), np.sin(TAU * (n + 2) * t / T + 1.3)
        sc.cp += .9 * a + .6 * b
        sc.cr += .8 * b
        sc.hp += .8 * b - .5 * a
        sc.hr += .7 * a
        sc.shrug += 7
        sc.slump += 4
        sc.reach += 4
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * 1.0, .05, -.55])
        sc.knee = np.array([.24, .0, 1.0])
        r.alive(sc, T, 1, .5, .15, 53)
        return sc

    def dive(st, stride):
        """Pressed to the back, the head down between the arms: nothing for the water to take hold of."""
        sc = crouch(st, stride, 60, 78, 40, .9, .115, .004, 7)
        sc.shrug += 9
        sc.reach += 6
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * 1.0, .10, -.40])
        sc.knee = np.array([.30, .0, 1.0])
        r.alive(sc, st.t[-1], 1, .4, .1, 59)
        return sc

    def lower(part):
        def made(st, stride):
            sc = part(st, stride)
            least = lambda x, low, soft: low + soft * np.logaddexp(0, (x - low) / soft)          # noqa: E731  the horse's rider leans back when it pulls up: with both hands on the horns nobody gets further back than the arms are long
            sc.pp, sc.cp, sc.hp = least(sc.pp + 8, 6.5, 2.5), least(sc.cp + 13, 20, 3), sc.hp + 2
            sc.knee = np.array([.20, .0, 1.0])
            return grip(sc)
        return made

    def turned(part, way, deep=1.0):
        """Into a turn: eyes first, the shoulders after them, the weight on the inner peg."""
        def made(st, stride):
            sc = r.looking(part, way, deep)(st, stride)
            sc.cr -= way * 4.0 * deep
            return grip(sc)
        return made

    def flat(st, stride=None, look=22):
        """Lying low: as flat as on the back of a log, the chin just over the fists, the eyes ahead."""
        sc = crouch(st, stride, 62, 75, look, .9, .13, .015, 6)                         # no flatter: the shoulders would come so close to the fists that no elbow bends that far
        sc.shrug += 8
        sc.reach -= 4
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * .75, .30, .90])                                      # out and down before the shoulders, round the horns: flat as this, the shoulders are ahead of the fists
        sc.knee = np.array([.30, .0, 1.0])
        return sc

    def lies(st, stride):
        sc = flat(st, stride)
        T, t = st.t[-1], st.t
        r.alive(sc, T, 2, 1.0, .2, 67)
        w = np.tanh(2 * r.wander(T, 71, (1, 2))(t))
        sc.hy += 13 * w                                                                      # only the head turns, slowly
        return sc

    def goes(there):
        """Down onto its back with it, or up again."""
        def made(st, stride):
            w = r.smooth_all(st.t, .08, .50) if there else 1 - r.smooth_all(st.t, .12, .62)
            return r.between(rest(st, stride, 6.0), flat(st, stride), w)
        made.stays = True
        return made

    def braced(st, stride):
        """The wrench: low, clamped on with knees and fists; the hips are thrown about with the trunk, the shoulders fight it and come late, the head stays level and looks at what the jaws hold."""
        T, t = st.t[-1], st.t
        w = r.smooth_all(t, .02, .26) * (1 - r.smooth_all(t, T - .62, T - .06))
        sc = crouch(st, stride, 30, 47, 10, 0, .035, .0, 11)
        late, whip = st.follow(st.roll, 13, .40), st.follow(st.roll, 9, .36)
        jerk = st.soft(st.roll, .02) - late
        sc.cr += -.75 * late - .5 * jerk
        sc.cy += .22 * whip
        sc.hr += -.55 * late - .2 * whip
        sc.pr += -.25 * late
        sc.slump += 6
        sc.shrug += 6
        sc.knee = np.array([.10, .0, 1.0])
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * 1.0, -.10, -.50])
        sc.give = 1.2
        return r.between(rest(st, stride, 4.0), grip(sc), w)

    def rolled(st, stride):
        """Pressed flat for as long as it goes round, face down between the arms; up again when it is over, and a deep breath."""
        T, t = st.t[-1], st.t
        w = r.smooth_all(t, .05, .34) * (1 - r.smooth_all(t, T - .55, T - .02))
        sc = flat(st, stride, 48)
        sc.shrug += 3
        sc.cp += 2.0 * np.sin(TAU * 1.1 * t)
        return r.between(tread(st, stride), sc, w)

    r.mount.sit_still = rest                                                                   # getting on ends in this, getting off begins with it
    clip = lambda n: (has[n], 1)
    out = {}
    for name, n, part, turns in (("saddle", "idle", rest, 0), ("saddle_walk", "walk", walk, .8), ("saddle_trot", "trot", trot, 1), ("saddle_gallop", "gallop", gallop, 1), ("saddle_swim", "swim", swim, .8),
                                 ("saddle_swim_fast", "swim_fast", fast, 1), ("saddle_dive", "dive", dive, 0), ("saddle_tread", "tread", tread, 0)):
        out[name] = (clip(n),), part, True
        for end, way in (("left", -1), ("right", 1)) if turns else ():
            out[f"{name}_{end}"] = (clip(f"trot_fast_{end}" if n == "trot" else f"{n}_{end}"),), turned(part, way, turns), True
    for n, part, loop in (("roll", braced, False), ("roll_slip", braced, False), ("roll_miss", braced, False), ("roll_water", rolled, False), ("roll_water_slip", rolled, False), ("roll_water_miss", rolled, False),
                          ("lie_in", goes(True), False), ("lie", lies, True), ("lie_walk", lies, True), ("lie_out", goes(False), False), ("low", lies, True), ("low_swim", lies, True)):
        out[f"saddle_{n}"] = (clip(n),), part, loop
    from offering import offers, MEAT
    out["feed"] = (("idle", 1),), offers("meat", 3.67 + MEAT[2]), False                          # the player lays the meat down on the bank; it isn't there yet
    for name in HOLDS:
        parts, part, loop = r.CLIPS[name]
        out[name] = tuple((has[c], k) for c, k in parts), lower(part), loop
    return out | wild.clips(r)
