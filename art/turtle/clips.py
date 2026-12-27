# SPDX-License-Identifier: MIT
"""What the turtle has of its own. No gallop, so it stops out of its trot. And its shell: as long as its rider holds the key it is shut up in it.

After a film of a giant tortoise that is startled: the head starts back first, the shell drops 0.05 s later, front first, everything is in after 0.45 s, and then it settles once more. The forelegs do
not go in: the elbows come together in front of the head and the forearms stand before it, and are the door. So the head has to be in before they close, and they open before it comes out."""
import importlib.util
import math
from pathlib import Path

from kit import gait, ride, stepping
from kit.act import Curve
from kit.clip import act_clip
from kit.drawn import Drawn, hung_on
from kit.follow import Style
from kit.gait import TAU
from kit.space import bump, smooth
from kit.standing import alive, home, keys

# every bone's direction, from the root down, in the frame of the trunk: out, up, ahead, and degrees about itself
SHUT = {"fore": [[-.62, .02, .84, -25], [.58, -.76, .34, -45], [.15, -.93, .32, -40], [.19, -.42, .88]],
        "hind": [[.20, -.36, .91], [.06, -.20, -.97, -20], [.05, -.93, .10, -34], [.23, -.42, .87]]}                # the last: from heel to toe, flat on the ground
ROOTS = {"fore": [-.18, -.06, .10], "hind": [-.06, -.02, .16]}
ROUND = {f"tail_{i + 1:03d}": d for i, d in enumerate((15, 20, 24, 24, 20, 13, 11, 11, 12, 12, 13, 14))}      # degrees to the left at each joint: out from under the rim and close along it
NECK = {"neck_001": .43, "neck_002": .58, "neck_003": .73, "neck_004": .87}                     # the neck folds up inside; its joints come to lie one beside the other
BACK = [-.025, -.09, -1.18]                                                                    # metres the head comes in: its nose behind the elbows
BOWS = -25                                                                                     # degrees: the forehead is the lid, not the face
DOWN = -.31                                                                                    # and the shell goes down, until its belly lies on the ground

_spec = importlib.util.spec_from_file_location("turtle_tame", Path(__file__).with_name("tame.py"))
tame = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(tame)
LIDS = tame.LIDS
BLINKS = {"idle": ((2.70, 1), (3.55, .6), (6.90, 1)), "idle_look": ((.55, 1), (2.75, 1), (5.20, .8)), "idle_winded": ((1.60, 1),), "tread": ((1.90, 1), (6.30, 1), (7.10, .6), (12.8, 1)),
          "swim": ((3.10, 1), (8.60, 1)), "swim_left": ((4.00, 1),), "swim_right": ((4.00, 1),)}          # seconds, and how far; slow, as a tortoise does it, and never evenly


def flat(v):
    return [(0, v), (1, v)]


def shut(rig, name, T, head, legs, sinks, more=None, extra=None, loop=False, calm=lambda t: 0.0, moments=(), water=None):
    """head, legs, sinks: keys of 0 (out) to 1 (in, down); in water the shell doesn't go down, it lies `sinks` lower in it."""
    slid = dict.fromkeys(hung_on(rig, "head"), 1.0) | NECK
    table = dict(more or {})
    down = DOWN if water is None else -.05
    table["y"] = [(t, v * down) for t, v in sinks]
    tail = Curve(legs[1], .02)
    table["head"] = [(t, BOWS * v) for t, v in head] if "head" not in table else [(t, v + BOWS * Curve(head)(t)) for t, v in table["head"]]
    table["tail"] = table.get("tail", []) or [(t, (13 if water is None else 6) * v) for t, v in legs[1]]
    fore, hind = (Curve(q, .02) for q in legs)
    drawn = {k: (fore if leg.fore else hind, SHUT[leg.row], *([rig.animal["water"]["holds"]["hung"][leg.row]] if water else [])) for k, leg in rig.legs.items()}
    roots = {k: ROOTS[leg.row] for k, leg in rig.legs.items()}
    live = alive(rig, max(T, 4.0), 4.0, .5, 31, calm)

    def lives(t, b):
        live(t, b)
        b.turns = {j: d * tail(t) for j, d in ROUND.items()}
        if extra:
            extra(t, b)
    a = Drawn(rig, T, keys(rig, table), home(rig), lives, drawn, [(Curve(head, .02), BACK, slid)], roots, floor=water is None, soft=.02)
    return act_clip(rig, name, a, loop, Style(water=water), moments=list(moments))


def shell_in(rig, name="shell_in", T=.60, water=None):
    more = dict(pitch=[(0, 0), (.10, 1.0), (.24, -5.0), (.36, .8), (.46, -.5), (T, 0)], roll=[(0, 0), (.30, 1.6), (.44, -.6), (T, 0)], head=[(0, 0), (.12, 8), (.34, 0), (T, 0)])
    return shut(rig, name, T, [(0, 0), (.04, .02), (.34, 1.02), (T, 1)], ([(0, 0), (.06, 0), (.22, .42), (.45, 1.01), (T, 1)], [(0, 0), (.08, 0), (.44, 1), (T, 1)]),
                [(0, 0), (.05, 0), (.32, 1.0), (.40, .90), (.50, 1.0), (T, 1)], more, calm=lambda t: .3 * (1 - smooth(t, 0, .1)), moments=[dict(kind="exhale", at=.12, strength=1.0), dict(kind="bodyfall", at=.32, strength=1.0)][: 1 if water else 2], water=water)


def shell(rig, name="shell", T=4.0, water=None):
    """Held: it breathes, slow and careful. The shell rises a finger's breadth with every breath in, and once a round the arms part a little, it lifts its forehead and looks out between them, to one side and to the other, and they close again before it."""
    wave = lambda a, b=0.0, n=1: [(T * i / 16, a * math.sin(TAU * (n * i / 16 + b))) for i in range(17)]
    much = 1.0 if water is None else 2.6
    look = [(0, 1), (1.1, 1), (1.7, .945), (2.6, .940), (3.0, 1.0), (T, 1)]
    part = Curve([(0, 0), (1.0, 0), (1.5, .17), (2.7, .16), (3.25, 0), (T, 0)])
    return shut(rig, name, T, look, ([(T * i / 32, 1 - .018 * (1 + math.sin(TAU * i / 32)) / 2 - part(T * i / 32)) for i in range(33)], [(0, 1), (T, 1)]), [(T * i / 16, 1 - .05 * much * (1 + math.sin(TAU * i / 16 - 1.2))) for i in range(17)],
                dict(pitch=wave(.45 * much, .1), roll=wave(.5 * much, .35), yaw=wave(.4 * (much - 1), .6), head=[(0, 0), (1.05, 0), (1.55, 15), (2.60, 14), (3.10, 0), (T, 0)], head_yaw=[(0, 0), (1.5, 0), (1.9, 7), (2.5, -6), (3.0, 0), (T, 0)]), loop=True,
                moments=[dict(kind="exhale", at=1.0, strength=.35)], water=water)


def shell_hit(rig, name="shell_hit", T=.75, water=None):
    """Something strikes the shell: it rocks on its belly, twice, and everything inside pulls tighter."""
    k = 1.0 if water is None else 1.7
    more = dict(roll=[(0, 0), (.07, 5.5 * k), (.22, -3.2 * k), (.38, 1.6 * k), (.55, -.6 * k), (T, 0)], x=[(0, 0), (.08, -.05 * k), (.40, -.02), (T, 0)], yaw=[(0, 0), (.09, 2.2 * k), (.34, .5), (T, 0)],
                pitch=[(0, 0), (.07, 1.4 * k), (.25, -.8 * k), (T, 0)])
    return shut(rig, name, T, [(0, 1), (.08, 1.06), (.40, 1.03), (T, 1)], ([(0, 1), (T, 1)], [(0, 1), (T, 1)]), [(0, 1), (.07, .80), (.17, 1.0), (.27, .92), (.38, 1), (T, 1)], more,
                moments=[dict(kind="grunt", at=.06, strength=.5), dict(kind="bodyfall", at=.05, strength=.8)], water=water)


def shell_out(rig, name="shell_out", T=1.0, water=None):
    """The arms part, the nose comes out between them, a look, then they push it up and the head comes all the way."""
    more = dict(pitch=[(0, 0), (.30, -1.0), (.55, 2.4), (.80, -.4), (T, 0)], head=[(0, 0), (.30, 3), (.70, -2), (T, 0)], roll=[(0, 0), (.48, -1.6), (.72, .8), (T, 0)])
    return shut(rig, name, T, [(0, 1), (.10, .99), (.32, .74), (.44, .66), (.88, 0), (T, 0)], ([(0, 1), (.04, 1), (.24, .55), (.36, .45), (.64, 0), (T, 0)], [(0, 1), (.20, 1), (.66, 0), (T, 0)]), [(0, 1), (.28, 1), (.74, -.03), (.90, 0), (T, 0)], more,
                calm=lambda t: .3 * smooth(t, .8, T), moments=[dict(kind="exhale", at=.30, strength=.5)], water=water)


def clips(rig):
    w = rig.animal["water"]["floats"]
    out = {"stop": lambda: ride.stop_clip(rig, "stop", stepping.Pull(rig, gait.gait(rig, "trot")))}
    for n, f in dict(shell_in=shell_in, shell=shell, shell_hit=shell_hit, shell_out=shell_out).items():
        out[n] = lambda n=n, f=f: f(rig, n)
        out[n.replace("shell", "shell_water", 1)] = lambda n=n, f=f: f(rig, n.replace("shell", "shell_water", 1), water=w)
    return out | tame.clips(rig)
