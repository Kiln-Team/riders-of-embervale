# SPDX-License-Identifier: MIT
"""All clips of the gryphon: the kit's, out of its description, with its wings and its talons laid over them; its own ones; and its flight."""
import functools
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:] = [str(HERE), str(HERE.parent)] + [p for p in sys.path if p not in (str(HERE), str(HERE.parent))]      # first, also in a process that inherits the path: the dragon has a shape.py too
import air  # noqa: E402
import cling  # noqa: E402
import closed  # noqa: E402
import death  # noqa: E402
import heard  # noqa: E402
import rests  # noqa: E402
import strike  # noqa: E402
import talons  # noqa: E402
import shape  # noqa: E402
import up  # noqa: E402
from kit import lids  # noqa: E402
from kit.body import pose_trunk  # noqa: E402
from kit.space import bump  # noqa: E402


class Lids(lids.Lids):
    """An eagle's: two hard shells, no skin between them and the brow that goes half the way."""

    def shut(self, b, left, right=None):
        for s, k, x in (("l", 1, left), ("r", -1, left if right is None else right)):
            for lid, d in self.much.items():
                for end, v in zip(("", "_yaw", "_roll"), self.turn(d * x, k)):
                    setattr(b, f"{lid}_{s}{end}", getattr(b, f"{lid}_{s}{end}") + v)


LIDS = Lids(shape.LID_LINE, up=-(shape.LID_OPEN[0] + 4), low=shape.LID_OPEN[1] - 2, pace=(.05, .04, .11))
#        second at which the lids meet, how far; a bird blinks as its head jerks to another place
BLINKS = {"idle": ((1.9, 1), (5.1, 1), (5.42, .8)), "idle_look": ((.62, 1), (2.75, 1), (4.9, 1)), "idle_winded": ((1.2, 1), (3.1, 1)), "alert": ((1.1, 1), (4.7, 1)), "perch": ((1.6, 1), (3.3, 1)), "perch_look": ((.62, 1), (2.32, 1), (4.38, 1)), "tread": ((2.0, 1),),
          "glide": ((2.2, 1),), "soar_left": ((3.4, 1),), "soar_right": ((3.4, 1),), "hit": ((.12, 1),), "walk": ((2.6, 1),), "strike_hit": ((.13, 1),), "death": ((.2, 1),)}


#        second at which the beak claps shut, how far it was open: twice, quickly
SNAPS = {"idle_look": ((2.2, 8), (2.36, 5)), "alert": ((3.6, 11), (3.78, 7)), "perch_look": ((3.9, 9), (4.06, 6))}


def snapping(rig, make, times):
    """The clip with its beak clapping."""
    clip, still = make(), pose_trunk(rig, rig.Trunk())[0]["jaw"]
    for i, f in enumerate(clip.frames):
        x = max(deg * bump(i / 60, t - .11, t - .045, t - .035, t) for t, deg in times)
        if x > .01:
            b = rig.Trunk()
            b.jaw = x
            f["jaw"] = f["jaw"] @ np.linalg.inv(still) @ pose_trunk(rig, b)[0]["jaw"]
    return clip


def dressed(rig, name, make):
    def f():
        c = make()
        c.name = name
        return talons.over(rig, closed.over(rig, c))
    return f


def heard_too(rig, make):
    return lambda: heard.over(rig, make())


def clips(rig):
    import nest                                                         # it needs at_home, and that needs this file
    out = {n: dressed(rig, n, make) for n, make in up.plain(rig).items()} | air.clips(rig) | {n: functools.partial(make, rig) for n, make in {**up.MOVES, **cling.CLIPS, **strike.FLIES, "death": death.death, **nest.MAKES}.items()}
    out |= {n: dressed(rig, n, functools.partial(make, rig)) for n, make in {**strike.STANDS, **rests.CLIPS}.items()}
    out |= {n: functools.partial(snapping, rig, out[n], t) for n, t in SNAPS.items()}
    return out | {n: heard_too(rig, out[n]) for n in {*heard.FEET, *heard.ELSE}}
