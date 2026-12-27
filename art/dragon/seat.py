# SPDX-License-Identifier: MIT
"""Where the rider sits on her and how big she is beside them: the one place for it (clips.py puts it into the table, riding.py makes the rider's clips for it, ridershow.py and riderfit.py show and check them)."""
import os
import numpy as np

HER = .75                                       # how big she is made for the game beside the size she is modelled in (tools/dragon_size.py, src/Dragon/DragonNumbers.cs MadeAt); the rider stays a person's size
FIRST = .2757, .9285, 3.99                      # the first seat, on the joint neck_005 of the model (ahead along it, up from it, metres; degrees the rider looks further up than it): what riding.py's numbers were measured from
BACK, RISE = .20, .04                           # the seat lies this much further back and up on her neck since she is smaller (metres of the model): there both spines are as far ahead of the rider as on the big one, and her neck is as broad again as it was
if 'FIRSTSEAT' in os.environ: HER, BACK, RISE = 1., 0., 0.                                # to compare with the big one
_a = np.radians(FIRST[2]); AHEAD, UPWARD = np.array((np.cos(_a), np.sin(_a))), np.array((-np.sin(_a), np.cos(_a)))
AT = np.array(FIRST[:2]) - BACK * AHEAD + RISE * UPWARD
UNDER = .502                                    # the player's own place lies this far under the hips' place on her skin: a person's length, whatever size she has
ORIGIN = np.array((0., -UNDER, -.001))          # the same in the seat's frame
PLACE = AT - UNDER / HER * UPWARD               # and on the joint, in metres of the model
# what a rider's body is thick, for the checks and the stand-in that is drawn: joint, joint, thickness at each
LIMBS = [(1, 13, .145, .150), (13, 16, .160, .085), (16, 17, .065, .065)] + [x for s in (0, 1) for x in (((2, 3, .088, .066), (3, 4, .064, .048), (4, 5, .048, .040), (40, 42, .055, .046), (42, 44, .044, .034)) if s == 0 else ((6, 7, .088, .066), (7, 8, .064, .048), (8, 9, .048, .040), (70, 72, .055, .046), (72, 74, .044, .034)))]


def hers_at(p): return (np.array(p, float) - (0, RISE, -BACK)) * HER                       # a place on her, measured on the model from the first seat -> the same place from the rider's seat, in real metres
