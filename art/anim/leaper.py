# SPDX-License-Identifier: MIT
"""The rider on an animal with a great leap (art/leopard/clips.py): low over the withers while it gathers, on its neck as it shoots up, open and leaning back as it comes down, folded and up again as it lands.
rider.py builds on everything here; an animal without those clips has none of it."""
import numpy as np

import rider as R


def low(st, stride):
    """It sinks on its hocks: the rider goes down with it over the withers, eyes up, hands ahead, and stays there with the weaving of its hips."""
    sc = R.rest_of(st)
    t = st.t
    k = R.keyed(t, (0, 0), (.08, 0), (.55, 1), (st.t[-1], 1))
    late = st.follow(k, 11, .7)
    sc.pp += 17 * k + .15 * st.pitch
    sc.cp += 31 * late
    sc.hp += -9 * late
    sc.arch += 7 * late
    sc.pr += .6 * st.roll
    sc.cr -= .3 * st.follow(st.roll, 9, .5)
    sc.pelvis += np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(k, [0, .006, .020]))
    sc.knee = np.array([1.10, .10, .62])
    sc.reach += 6 * late
    sc.heel += 3 * k
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(late, [s * .015, .010, .115]))
        sc.elbow[s] = np.array([s * .62, -.62, -.48]) * (1 - late[:, None]) + np.array([s * .80, -.35, -.48]) * late[:, None]
    R.alive(sc, st.t[-1], 3, .8, .5, 31)
    return sc


def up(st, stride):
    """The leap itself and all of the way down. Pressed to the neck as it shoots up; over the top the body opens; then the hips stay back and the feet go forward against the ground that comes."""
    sc = R.Score(st)
    t = st.t
    end = st.t[-1]
    k = R.keyed(t, (0, .75), (.10, 1), (.26, 1), (.62, 0), (end, 0))
    over = R.keyed(t, (0, 0), (.20, 0), (.46, 1), (.62, 1), (.95, .35), (end, .35))
    fall = R.keyed(t, (0, 0), (.48, 0), (.90, 1), (end, 1))
    p = st.soft(st.pitch, .035)
    late = st.follow(p, 10, .55)
    sc.pp = 2 + 24 * k + 12 * over - 3 * fall + .34 * p
    sc.cp = 6 + 44 * k + 16 * over - 10 * fall + .10 * late
    sc.hp = 1 - 12 * k - 4 * over + 7 * fall
    sc.arch += 6 * k + 3 * over
    sc.slump += 3 * fall
    lift = np.outer(k, [0, .030, .045]) + np.outer(over, [0, .085, .010]) + np.outer(fall, [0, .020, -.030])
    sc.pelvis = sc.pelvis * .8 + st.soft(st.sit, .08) * .2 + np.einsum("nab,nb->na", st.M[:, :3, :3], lift)
    sc.reach += 7 * k + 5 * over
    sc.heel += 3 * k + 9 * fall
    sc.knee = np.array([1.12, .10, .62])
    sway = np.sin(R.TAU * t / 1.2) * fall
    sc.cr += 2.0 * sway
    sc.hr -= 1.4 * sway
    steep = np.clip(-p / 42, 0, 1)                                # the neck stands up in front of the chest: the hands go down into its hair, ahead of the rider and not over them
    for s in (-1, 1):
        ahead = np.outer(steep, [s * .020, -.215, .215]) + np.outer(k, [s * .015, .040, .100]) + np.outer(over, [s * .020, .030, .110]) + np.outer(fall, [s * .030, .045, .030])
        sc.hand[s] = sc.hand[s] + np.einsum("nab,nb->na", st.M[:, :3, :3], ahead)
        sc.elbow[s] = np.array([s * .82, -.35, -.48]) + np.outer(fall, [s * .10, .16, 0]) + np.outer(steep, [s * .10, -.35, .10])
    sc.give = .8
    return sc


def down(rests=0.0, deep=1.0):
    def part(st, stride):
        """Hips back and heels down as the fore paws touch; the waist folds as it gives under them; up again with it."""
        sc = R.Score(st)
        t, w = st.t, rests
        end = st.t[-1]
        k = R.keyed(t, (0, 1), (.10, .8), (.26, 0), (end, 0))
        hit = deep * R.keyed(t, (0, 0), (.04, 0), (.24, 1), (.34 + w, .9), (.80 + w, 0), (end, 0))
        late = st.follow(hit, 13, .55)
        sc.pp = -5 + 4 * k + .42 * st.pitch + 14 * hit
        sc.cp = 2.5 - 4 * k + .10 * st.pitch + 27 * late
        sc.hp = 1.0 + 7 * k + 4 * hit - 6 * late
        sc.slump += 3 * k + 9 * late
        sc.pelvis += np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(k, [0, .035, -.022]) + np.outer(hit, [0, .004, .012]))
        sc.heel += 9 * k + 5 * hit
        sc.reach += 5 * hit
        for s in (-1, 1):
            sc.hand[s] = sc.hand[s] + np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(k, [s * .030, .045, .030]) + np.outer(late, [s * .010, .0, .060]))
            sc.elbow[s] = np.array([s * .62, -.62, -.48]) + np.outer(np.clip(k + late, 0, 1), [s * .20, .25, 0])
        sc.give = .9
        return sc
    return part


CLIPS = dict(
    saddle_leap_gather=((("leap_gather", 1),), low, False),
    saddle_leap_spring=((("leap_spring", 1), ("leap_fly", 2)), up, False),
    saddle_leap_land=((("leap_land", 1),), down(), False),
    saddle_leap_land_hard=((("leap_land_hard", 1),), down(.30, 1.25), False),
)
