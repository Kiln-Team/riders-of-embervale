# SPDX-License-Identifier: MIT
"""How one rides a turtle: like the captain of an old ship. The rider sits back, at ease, as in a low chair on deck: the feet up against a bar in front, one hand on the fork, the other on the thigh, and looks about; the hips roll with the
shell at every heavy step, the shoulders answer late and the head stays level, as on a deck. When it runs through the water both hands are on the bar and the arms are straight. art/anim/rider.py asks (`others`)."""
import numpy as np

HOLDS = ("saddle_jump", "saddle_leap", "saddle_land", "saddle_land_run", "saddle_stop")            # the horse's own, with both hands on the bar


def clips(r, has):
    """{name: (its clips, part, loop)}. r: the module rider.py; has: {clip: the clip that is played for it}."""
    TAU = r.TAU

    def deck(st, hips, chest, look, sway=1.0, quick=5.0, both=False, back=.0, up=.0):
        """hips, chest: degrees they lean, + forward; look: how far the face is turned down; quick: how fast the shoulders answer, rad/s; back, up: metres the seat slides."""
        sc = r.Score(st)
        roll = st.soft(st.roll, .03)
        x = st.soft(st.dip[:, 0], .03)
        q = (x - x.mean()) / max(np.ptp(x) / 2, .004)
        big = min(np.ptp(x) / .03, 1.0) * sway
        late, last = st.follow(roll, quick, .42), st.follow(roll, quick * .7, .40)
        side = st.follow(q, quick, .42)
        sc.pp += hips + .8 * st.pitch
        sc.pr += .95 * st.roll + 1.4 * big * q
        sc.py += .8 * st.yaw + 1.8 * big * side
        sc.cp += chest - .5 * st.follow(st.pitch, 6, .45)
        sc.cr += -.35 * sway * late - 3.0 * big * side                                       # like on a deck: the shoulders stay over the feet, a moment late
        sc.cy += -2.4 * big * side
        sc.hp += look
        sc.hr += -.45 * sway * last
        sc.slump += 3.5
        sc.shrug += -1.0
        sc.knee = np.array([.42, .90, .55])                                                  # a low chair: the knees up, a little apart, the soles against the bar in front
        sc.heel += -6
        sc.pelvis = sc.pelvis + np.einsum("nab,b->na", st.M[:, :3, :3], [0, up, -back])
        for s in (-1, 1):
            sc.hand[s] = st.at(r.REIN[s])
            sc.elbow[s] = np.array([s * .80, -.55, -.35])
        if not both:
            sc.on[1][:] = 0
        return sc

    def gaze(sc, T, wide, seed):
        """Somebody with time looks about: far to one side, stays there, then to the other; the shoulders go a little with it."""
        t = sc.seat.t
        w = r.wander(T, seed, (1, 2))
        far = np.tanh(2.2 * w(t))
        sc.hy += wide * far
        sc.cy += .22 * wide * np.tanh(2.2 * w(t - .18))
        sc.hp += -.10 * wide * np.abs(far)
        return sc

    def rest(st, stride, T=None):
        """The animal stands: all the way back, the hand lies on the bar, a long look round."""
        T = T or st.t[-1]
        sc = deck(st, -18, -3, 6, 1.0, 4.0, back=.04)
        sc.reach += 6
        r.alive(sc, T, 2, 1.5, .5, 61)
        gaze(sc, T, 26, 67)
        w = r.wander(T, 71, (1, 2))(st.t)
        sc.cr += 2.4 * w
        sc.pr += 1.0 * w
        sc.hr -= 1.2 * w
        sc.pelvis[:, 0] += .006 * w
        return sc

    def walk(st, stride):
        sc = deck(st, -15, -1, 4, 1.25, 4.6, back=.03)
        sc.reach += 5
        T = st.t[-1]
        r.alive(sc, T, max(round(T / 4), 1), 1.2, .4, 73)
        return gaze(sc, T, 18, 79)

    def trot(st, stride):
        """Now it hurries: both hands on the bar, a little forward, every step goes through the back."""
        sc = deck(st, -2, 9, 1, 1.3, 8.0, True, 0, .006)
        sc.slump += 4.0 * np.clip(st.follow(st.push(), 12, .4), -1.2, 1.4)
        sc.give = 1.4
        r.alive(sc, st.t[-1], 1, 1.0, .5, 83)
        return sc

    def swim(st, stride):
        """The boat: it carries, the rider leans back and lets it."""
        sc = deck(st, -17, -2, 5, 1.4, 3.6, back=.035)
        sc.reach += 6
        T = st.t[-1]
        r.alive(sc, T, max(round(T / 4), 1), 1.4, .4, 89)
        return gaze(sc, T, 20, 97)

    def fast(st, stride):
        """Now the boat flies: thrown back against the seat's back by the pull, the feet hard against the bar, hanging on the fork with long arms, the back round and the chin down behind the spray."""
        sc = deck(st, -21, -4, 14, 1.7, 9.0, True, .035)
        sc.slump += 9
        T, t = st.t[-1], st.t
        n = max(round(T / .27), 1)
        a, b = np.sin(TAU * n * t / T), np.sin(TAU * (n + 1) * t / T + 1.1)
        sc.pp += .8 * a
        sc.cp += 2.4 * a + 1.2 * b
        sc.hp += 1.8 * b - 1.6 * a
        sc.slump += 3.5 * a
        sc.cr += 1.6 * b
        sc.shrug += 5
        sc.reach += 14
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * .80, -.60, -.10])
        r.alive(sc, T, 1, .8, .25, 101)
        return sc

    def tread(st, stride):
        sc = deck(st, -19, -3, 6, 1.4, 3.2, back=.04)
        sc.reach += 6
        T = st.t[-1]
        r.alive(sc, T, 3, 1.5, .4, 103)
        return gaze(sc, T, 26, 107)

    def duck(st, stride=None):
        """Shut up in the shell: crouched behind the fork, small, the back round, both fists on it; only the eyes look over it. Not over it: its tips would be in the chest (fork.py)."""
        sc = deck(st, 14, 76, 12, .8, 6.0, True, .16, -.01)
        sc.slump += 27
        sc.shrug += 8
        sc.reach += 10
        for s in (-1, 1):
            sc.elbow[s] = np.array([s * .85, -.35, .45])
        return sc

    def hides(st, stride):
        """One round of it: the back lifts with the animal's slow breath; once a round the rider looks over the edge."""
        sc = duck(st)
        T, t = st.t[-1], st.t
        r.alive(sc, T, 2, .9, .15, 109)
        up = np.exp(-.5 * ((t - .52 * T) / (.09 * T)) ** 2)
        sc.hp += -17 * up
        sc.cp += -5 * up
        sc.hy += 16 * np.exp(-.5 * ((t - .47 * T) / (.05 * T)) ** 2) - 16 * np.exp(-.5 * ((t - .58 * T) / (.05 * T)) ** 2)
        return sc

    def struck(st, stride):
        """The shell rocks under the rider: pressed down harder, thrown a little to the side, and still there."""
        sc = duck(st)
        t = st.t
        hit = np.where(t < .07, t / .07, np.exp(-np.maximum(t - .07, 0) / .17)) * (1 - r.smooth_all(t, .5, st.t[-1]))
        sc.cp += 2 * hit
        sc.hp += 4 * hit
        sc.slump += 8 * hit
        sc.pp -= 5 * hit
        sc.cr += -5 * hit
        sc.give = 1.5
        return sc

    def goes(there):
        """Down into it, or up out of it: the hands first, then the chest falls after them; up again slower, the head first."""
        def made(st, stride):
            t = st.t
            w = r.smooth_all(t, .05, .36) if there else 1 - r.smooth_all(t, .30, .92)
            return r.between(rest(st, stride, 8.0), duck(st), w)
        made.stays = True
        return made

    def held(part):
        def made(st, stride):
            sc = part(st, stride)
            sc.pp, sc.cp = sc.pp - 4, sc.cp - 2
            sc.knee = np.array([.42, .90, .55])
            for s in (-1, 1):
                sc.hand[s] = st.at(r.REIN[s])
            return sc
        return made

    def turned(part, way, deep=1.0):
        """Eyes first, then the shoulders; the weight goes to the inner foot, slowly."""
        def made(st, stride):
            sc = r.looking(part, way, deep)(st, stride)
            for s in (-1, 1):
                sc.hand[s] = st.at(r.REIN[s])
            return sc
        return made

    r.mount.sit_still = rest                                                                   # getting on ends in this, getting off begins with it
    clip = lambda n: (has[n], 1)
    out = {}
    for name, n, part, turns in (("saddle", "idle", rest, 0), ("saddle_walk", "walk", walk, .8), ("saddle_trot", "trot", trot, 1), ("saddle_gallop", "trot", trot, 1), ("saddle_swim", "swim", swim, .8),
                                 ("saddle_swim_fast", "swim_fast", fast, 1), ("saddle_tread", "tread", tread, 0)):
        out[name] = (clip(n),), part, True
        for end, way in (("left", -1), ("right", 1)) if turns else ():
            out[f"{name}_{end}"] = (clip(f"{n}_{end}"),), turned(part, way, turns), True
    for w in ("", "_water"):
        for n, part, loop in (("in", goes(True), False), ("", hides, True), ("hit", struck, False), ("out", goes(False), False)):
            n = f"shell{w}{n and '_' + n}"
            out[f"saddle_{n}"] = (clip(n),), part, loop
    from offering import offers, PLANT
    out["feed"] = (("doze_eat", 1),), offers("plant", 2.86 + PLANT[2]), False                    # the player stands in the water before it and feeds it while it sleeps
    for name in HOLDS:
        parts, part, loop = r.CLIPS[name]
        out[name] = tuple((has[c], k) for c, k in parts), held(part), loop
    return out
