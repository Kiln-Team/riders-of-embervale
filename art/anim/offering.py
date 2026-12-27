# SPDX-License-Identifier: MIT
"""How the player feeds an animal whose mouth isn't as high as a horse's (feeding.py): two clips on the player's own feet, 4.5 s each, "feed" among the rider's clips of that animal.

  plant   the turtle asleep in shallow water: they wade up, stoop, and hold a water plant under its beak on the open hand. It bites at GIVES; the hand draws back slowly, for nobody wants to wake it, and they stay bent and watch
          until RISES
  meat    the crocodile's bank: down on one heel, the meat laid on the ground at arm's length, let go at GIVES, and up again without taking the eyes off the water

Places are the player's own: right, up, ahead of where they stand. PLANT and MEAT say where the hand gives: well out to the right, for the game's camera looks from behind them, and straight ahead the body
hides all of it. The body stands `away` metres before the animal's middle, as far to the side as the food lies out ("stands" in mounts/drafts/*.code.json), and faces as if it looked at it."""
import numpy as np

PLANT = (.40, .89, .57)                                      # the middle of the open hand; the beak is there (mounts/drafts/turtle.json: 2.86 ahead)
MEAT = (.38, .10, .60)                                       # the middle of the meat on the ground, the hand on top of it
GIVES = {"plant": 1.42, "meat": 1.30}                        # seconds: it leaves the hand
RISES = {"plant": 2.95, "meat": 1.75}


def offers(kind, away):
    low = kind == "meat"

    def part(st, stride):
        from rider import Score, alive, along, smooth_all
        t, n, sc = st.t, st.n, Score(st)
        here = lambda x, y, z: np.array([-x, y, away - z])                        # noqa: E731  from the player's own place to the animal's, whom they face
        way = lambda *keys: along(t, *[(k[0], *here(*k[1:])) for k in keys])      # noqa: E731
        gives, up = GIVES[kind], RISES[kind]
        w = smooth_all(t, .10, gives - .32) * (1 - smooth_all(t, up, up + 1.05))   # bent down
        sc.place = (np.repeat(here(0, 0, 0)[None], n, 0), np.full(n, 180.0))
        high, back, pp, cp = (.41, .055, 46, 32) if low else (.850, -.025, 24, 22)
        sc.pelvis = np.repeat(here(0, .985, 0)[None], n, 0) + np.outer(w, here(.012 if low else -.050, high, back) - here(0, .985, 0))
        sc.pp, sc.py, sc.pr = pp * w, np.full(n, 180.0), np.zeros(n)
        sc.cp, sc.cy, sc.cr = 2 + (pp + cp) * w, 180 - (16 if low else 20) * w, -2.0 * w            # the right shoulder goes ahead with the hand
        eyes = along(t, (0, 0), (.40, 1), (gives + .2, 1), (gives + .75, 0), (9, 0))      # on the hand, then on the animal
        sc.hp, sc.hy, sc.hr = 2 + 26 * eyes * w + (14 if low else 20) * (1 - eyes) * w, 180 + (22 * eyes + 9 * (1 - eyes)) * w, 4.0 * w * (not low)
        alive(sc, t[-1], 1, 1.0, .5, 7)
        toes = {-1: (-.17, .035, .33 if low else .16), 1: (.17, .035, -.10 if low else .02)}
        step = smooth_all(t, .10, .55) * (1 - smooth_all(t, up + .55, up + 1.15))  # the left foot goes a little ahead, and comes back
        lift = lambda a, b: np.sin(np.pi * np.clip((t - a) / (b - a), 0, 1)) * .05         # noqa: E731
        for s in (-1, 1):
            rest = here(s * .15, .035, .085 + (.03 if s < 0 else -.02))
            sc.toe[s] = np.repeat(rest[None], n, 0) + np.outer(step, here(*toes[s]) - rest)
            sc.toe[s][:, 1] += (lift(.10, .55) + lift(up + .55, up + 1.15)) if s < 0 else (lift(.16, .60) + lift(up + .45, up + 1.0)) * .5
            sc.tip[s] = -2.0 - 38.0 * w * (low and s > 0)                           # the right heel comes up under them
            sc.free[s], sc.own[s], sc.on[s] = np.ones(n), np.ones(n), np.ones(n)
            sc.bare[s] = np.array([s * .55, .25, 1.0])
            sc.elbow[s] = np.outer(1 - w, (.55, .05, -1.0)) + np.outer(w, (.70, -.35, -.65)) if s > 0 else np.array([-.55, .05, -1.0]) if not low else np.array([-1.0, -.25, -.55])
        g = MEAT if low else PLANT
        top = g[1] + (.075 if low else -.022)                                     # over the meat; under the plant
        side = (.325, 1.000, .05)
        x, z = g[0] - .035, g[2] - .065                                           # the wrist: the food lies in the middle of the hand, 7 cm further on, and the hand points outward
        sc.hand[1] = way((0, *side), (.12, *side), (.50, .36, .93 if low else 1.02, .28), (gives - .55, x + .02, top + .20 if low else top + .10, z - (.03 if low else .06)), (gives - .12, x, top, z),
                         (gives, x, top, z), (gives + .16, x, top + (.05 if low else -.02), z - .02), (gives + .60, .33, top + (.28 if low else .03), .33), (max(up, gives + .65) + .12, .32, top + (.34 if low else .06), .30), *([(up + .60, .32, .80, .20)] if low else []),
                         (up + 1.10, *side), (9, *side))
        knee = (-.29, .505, .25) if low else (-.19, .79, .10)
        sc.hand[-1] = way((0, -.325, 1.000, .05), (.15, -.325, 1.000, .05), (.55, -.31, .80 if low else .90, .12), (.90, *knee), (up + .15, *knee), (up + .60, -.31, .74 if low else .88, .12), (up + 1.05, -.325, 1.000, .05), (9, -.325, 1.000, .05))      # the other one props itself on the left thigh
        hold = smooth_all(t, .20, .70) * (1 - smooth_all(t, gives + .25, gives + .80))
        sc.palm = {1: hold * (0 if low else 1), -1: np.zeros(n)}
        sc.wrist = {1: 40.0 * hold, -1: np.zeros(n)}
        sc.fist = np.where(t < gives - .06, .28 + (.30 if low else -.18) * smooth_all(t, 0, .4), .28 + ((.30 if low else -.18) * (1 - smooth_all(t, gives - .06, gives + .10))) - (.16 * smooth_all(t, gives - .06, gives + .10) * (1 - smooth_all(t, up, up + .8)) if low else 0))
        sc.supple, sc.give = .06, 0.0                                              # nobody sits on anything here
        return sc
    return part
