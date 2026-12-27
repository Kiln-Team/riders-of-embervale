# SPDX-License-Identifier: MIT
"""The fox as it stands for its portrait: no two legs in line, the head turned to whoever looks. For stand.py (the full fox) and moments.py (the game's)."""
import clips as own
from kit.act import Act
from kit.clip import act_clip
from kit.follow import Style

STEP = dict(lf=-.13, rf=.16, lh=-.20, rh=.16)          # metres each paw stands ahead of where it stands at rest


def pose(rig, turn):
    home = rig.animal["stand"]["feet"]
    feet = {k: {"z": [(0, home[k] + STEP[k])]} for k in rig.legs}
    table = own.L.trunk(rig, [(0, own.L.stood(rig))], {"neck_yaw": [(0, turn * .55)], "head_yaw": [(0, turn * .45)], "chest_yaw": [(0, turn * .10)], "tail": [(0, 5)], "tail_yaw": [(0, -7)], "head_roll": [(0, 3)], "head": [(0, 5)]})
    return act_clip(rig, "stand", Act(rig, .5, table, feet), False, Style()).frames[-1]
