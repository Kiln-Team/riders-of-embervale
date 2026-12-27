# SPDX-License-Identifier: MIT
"""How the turtle is won: patience. It lies in the water like a small overgrown island, asleep. Somebody lays water plants before its beak; it eats without waking up. The second time it peeks. Then it
opens its eyes.

  doze        asleep, goes round: shell and forehead are out, the chin lies on the water, the island rises and sinks with its breath
  doze_eat    it smells the plants, stretches its neck, takes them, tears them off with a jerk, and chews; the eyes stay shut. Begins and ends in doze
  doze_peek   the same, and while it chews a slit opens, first in one eye, looks at who it is, and falls shut again
  wake        the lids tremble, open, shut once more, and then are open; it blows, and the head and the island come up out of the water. Ends as it floats awake
  trust       it stretches its head to whoever stands before it, shuts its eyes, nudges them softly, and tips its shell to its left, for them to get on

After films of giant tortoises and of a slider in duckweed: the neck goes out slowly (0.5 to 0.8 s), the beak opens only at the food, it bites, and it tears by pulling its head back; it chews at 0.6 s."""
import math

from kit.act import Curve
from kit.clip import act_clip
from kit.drawn import Drawn, hung_on
from kit.follow import Style
from kit.gait import TAU
from kit.lids import Lids
from kit.space import bump, smooth
from kit.standing import alive, keys

LIDS = Lids([-.438, -.156, .885], up=-10, low=38, pace=(.18, .10, .34))              # a turtle's lower lid goes up
LOW = -.335                                                    # metres it lies lower than when it is awake: its belly is on the bottom where the water is just deep enough for it to float
CHIN = dict(neck=13.0, head=-6.5, tail=7.0)                    # its chin lies on the water, the eyes are out
LIMP = {"fore": [[.88, -.30, .36], [.50, -.52, .69], [.30, -.30, .90], [.24, -.10, .97]], "hind": [[.84, -.26, .48], [.44, -.46, -.77], [.40, -.36, -.84], [.40, -.10, -.91]]}          # folded; the last: from heel to toe
NECK = {"neck_001": .30, "neck_002": .48, "neck_003": .66, "neck_004": .84}
OUT = [0, 0, .20]                                              # metres the neck gets longer


def plays(rig, name, T, awake, table, lids, reach=((0, 0),), loop=False, calm=lambda t: .15, extra=None, moments=(), breath=8.0):
    """awake: keys of 0 (dozing) to 1 (as it floats when it is awake). lids(t) -> how shut the left and the right eye are. reach: keys of 0 to 1, the neck goes out."""
    w = rig.animal["water"]
    up = Curve(awake, .06)
    asleep = Curve([(t, 1 - v) for t, v in awake], .06)
    live = alive(rig, max(T, breath), breath, .7, 83, calm)
    out = Curve(list(reach) + [(T, reach[0][1])], .04)

    def lives(t, b):
        live(t, b)
        a = asleep(t)
        b.y += LOW * a + a * (.012 + .012 * math.sin(TAU * t / breath - .9))                  # deep and slow: the whole island rises with it
        b.pitch += a * .5 * math.sin(TAU * t / breath + .4)
        b.roll += a * .7 * math.sin(TAU * t / breath + 2.0)
        for k, v in CHIN.items():
            setattr(b, k, getattr(b, k) + v * a)
        b.jaw -= .8 * a                                        # asleep the beak lies shut, a little pressed
        LIDS.shut(b, *lids(t))
        if extra:
            extra(t, b)
    drawn = {k: (asleep, LIMP[q.row], w["holds"]["hung"][q.row]) for k, q in rig.legs.items()}
    a = Drawn(rig, T, keys(rig, table), None, lives, drawn, [(out, OUT, dict.fromkeys(hung_on(rig, "head"), 1.0) | NECK)], floor=True, soft=.03)
    return act_clip(rig, name, a, loop, Style(water=w["floats"]), moments=list(moments))


def doze(rig, name="doze", T=8.0):
    return plays(rig, name, T, [(0, 0), (T, 0)], dict(yaw=[(0, 0)]), lambda t: (1, 1), loop=True, moments=[dict(kind="exhale", at=4.4, strength=.35)])


CHEWS = (2.15, 2.75, 3.35, 3.95)


def eats(T):
    """What head, neck and jaw do with the plants."""
    chew = [(a + d, v) for a, k in zip(CHEWS, (12, 11, 9, 6)) for d, v in ((-.19, 1), (0, k), (.19, 1))]
    return dict(head=[(0, 0), (.20, 2.5), (.70, 2), (1.10, 7), (1.24, 6), (1.42, -3), (1.52, -3), (1.72, 8), (2.05, 5), (3.9, 4), (T - .1, 0), (T, 0)],
                neck=[(0, 0), (.6, 1), (1.10, 8), (1.24, 8), (1.44, 1), (1.52, 1), (1.75, 6), (2.2, 6), (4.0, 5), (T - .1, 0), (T, 0)],
                head_yaw=[(0, 0), (1.50, 0), (1.68, 9), (1.90, -3), (2.3, 0), (T, 0)], neck_yaw=[(0, 0), (1.52, 0), (1.76, 4), (2.1, 0), (T, 0)], head_roll=[(0, 0), (1.52, 0), (1.68, -6), (2.0, 1), (2.4, 0), (T, 0)],
                jaw=[(0, 0), (.92, 0), (1.22, 27), (1.42, 4), (1.80, 3), *chew, (4.5, 0), (T, 0)])


REACH = [(0, 0), (.62, 0), (1.32, 1), (1.50, 1.05), (1.72, .45), (2.2, .22), (3.2, .10), (4.2, 0)]


def doze_eat(rig, name="doze_eat", T=5.0):
    peeks = name == "doze_peek"

    def lids(t):
        squeeze = .06 * sum(bump(t, a - .15, a, a + .1, a + .3) for a in CHEWS)
        if not peeks:
            return 1 + squeeze, 1 + squeeze
        left, right = (1 - much * smooth(t, a, a + .45) * (1 - smooth(t, 3.7, 4.55)) for a, much in ((2.35, .62), (2.75, .48)))
        return left + squeeze * .5, right + squeeze * .5

    def extra(t, b):
        smells = bump(t, .10, .25, .62, .80)
        b.breath += 1.2 * smells * math.sin(TAU * t / .24)
        b.head += .5 * smells * math.sin(TAU * t / .24)
        b.jaw_roll += 0
        for i, a in enumerate(CHEWS):                          # a beak grinds a little to the sides
            b.jaw_yaw += (1.6 if i % 2 else -1.6) * bump(t, a - .2, a, a + .05, a + .25)
        if peeks:
            look = smooth(t, 2.5, 2.9) * (1 - smooth(t, 3.7, 4.3))
            b.eye_l_yaw -= 10 * look
            b.eye_r_yaw += 10 * look
    marks = [dict(kind="exhale", at=.30, strength=.3), dict(kind="graze_pull", at=1.42, strength=.7), dict(kind="graze_pull", at=1.66, strength=1.0), dict(kind="exhale", at=4.5, strength=.35)]
    return plays(rig, name, T, [(0, 0), (T, 0)], eats(T), lids, REACH, extra=extra, moments=marks, calm=lambda t: .15)


def wake(rig, name="wake", T=4.8):
    """Slowly: whoever is as old as that has time."""
    def lids(t):
        trembles = .10 * bump(t, .10, .25, .55, .70) * (1 + math.sin(TAU * t / .16)) / 2
        first = 1 - trembles - .62 * smooth(t, .70, 1.35) + .55 * smooth(t, 1.55, 1.72) - .93 * smooth(t, 1.90, 2.45)
        again = .9 * smooth(t, 3.70, 3.90) * (1 - smooth(t, 3.98, 4.30))
        return first + again + .06 * bump(t, .6, .8, 1.1, 1.4), first + again
    table = dict(head=[(0, 0), (.7, 0), (1.5, 4), (1.75, 1), (2.5, 7), (3.0, 3), (T, 0)], neck=[(0, 0), (.6, 0), (1.5, 5), (2.6, 6), (3.2, 2), (T, 0)], head_yaw=[(0, 0), (2.3, 0), (3.0, 5), (3.9, 4), (T, 0)],
                 head_roll=[(0, 0), (2.6, 0), (3.2, -9), (4.0, -8), (T, 0)], pitch=[(0, 0), (1.5, -.8), (2.4, 2.6), (3.2, -.8), (T, 0)], y=[(0, 0), (1.45, -.02), (2.5, .035), (3.1, -.012), (3.7, .004), (T, 0)],
                 jaw=[(0, 0), (1.5, 0), (1.8, 7), (2.3, 3), (2.7, 0), (T, 0)], roll=[(0, 0), (2.0, 1.4), (2.8, -1.2), (3.6, .4), (T, 0)])

    def extra(t, b):
        out = smooth(t, 2.4, 3.0) * (1 - smooth(t, 4.0, T))
        b.eye_l_yaw -= 12 * out
        b.eye_r_yaw += 12 * out
    return plays(rig, name, T, [(0, 0), (1.35, 0), (2.75, 1), (T, 1)], table, lids, extra=extra, calm=lambda t: .15, moments=[dict(kind="exhale", at=1.75, strength=1.0), dict(kind="exhale", at=4.2, strength=.3)])


def trust(rig, name="trust", T=4.6):
    lids = lambda t: (.92 * smooth(t, 1.05, 1.45) * (1 - smooth(t, 2.35, 2.9)),) * 2
    table = dict(neck=[(0, 0), (.9, 5), (1.45, 1), (1.62, 4), (2.2, 3), (3.0, 0), (T, 0)], head=[(0, 0), (.8, -3), (1.30, -9), (1.60, -2), (1.95, -8), (2.4, -5), (3.0, 1), (T, 0)],
                 head_roll=[(0, 0), (1.3, 5), (2.3, 7), (3.0, 0), (T, 0)], neck_yaw=[(0, 0), (2.5, 0), (3.1, 22), (3.9, 20), (T, 0)], head_yaw=[(0, 0), (2.5, 0), (3.0, 16), (3.9, 14), (T, 0)],
                 roll=[(0, 0), (2.5, .5), (3.15, -8.0), (3.45, -7.0), (3.9, -7.0), (T, 0)], y=[(0, 0), (2.5, 0), (3.2, -.05), (3.9, -.05), (T, 0)], pitch=[(0, 0), (1.3, -1.5), (1.6, -.4), (2.4, -.6), (3.1, 0), (T, 0)], z=[(0, 0), (1.3, .05), (1.6, .08), (2.6, .02), (T, 0)])
    return plays(rig, name, T, [(0, 1), (T, 1)], table, lids, [(0, 0), (.35, 0), (1.25, .9), (1.60, 1.15), (2.2, .9), (3.0, 0)], calm=lambda t: .3, moments=[dict(kind="exhale", at=1.2, strength=.4), dict(kind="grunt", at=2.9, strength=.3)], breath=4.0)


def clips(rig):
    return {n: (lambda n=n, f=f: f(rig, n)) for n, f in dict(doze=doze, doze_eat=doze_eat, doze_peek=doze_eat, wake=wake, trust=trust).items()}
