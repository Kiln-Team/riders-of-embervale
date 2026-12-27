# SPDX-License-Identifier: MIT
"""Spellbound Barding on the turtle: how its plates are broken, and how the pieces of the tower's wall are built. The same arithmetic and the same signs as on the horse (model/armours/l2_cells.py); here only the turtle's own plates are
added to it. The model (l2.py) and the painter (l2_paint.py) read the cracks and the stones from here.

A plate's size is in the painter's metres; REAL says how many of those go to one real metre."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "model/armours"))
import l2_cells as cells  # noqa: E402

#            real width and height, how finely it is painted
_SIZE = dict(face=(.48, .90, 1.15), tail=(.90, .54, .92), tip=(.70, .33, .92), shin=(.27, .34, .90))
REAL = {n: k for n, (w, h, k) in _SIZE.items()}
cells.SIZE.update({n: (w * k, h * k) for n, (w, h, k) in _SIZE.items()})
cells.PLATES.update(face=(31, .026, None, 1, 1), tail=(9, .046, (.30, .62), .5, .4), tip=(5, .030, None, 1, 1), shin=(47, .022, None, 1, 1))
cells.LOST.update(face=[(.90, .10)], tail=[(.80, .80)], tip=[(.55, .30)])
cells.HOLD.update(face=(2, .30), tail=(2, .34), tip=(1, 1), shin=(1, 1))
cells.FREE.update(face=((.5, .30), .06))
cells.GAPS.update(face=.0048, tail=.0060, tip=.0052, shin=.0050)
cells.SHINE.update(face=.42)
cells.CHINA = "nothing", (0, 0)                                                             # the arch-mage's breakfast plate stands in the wall here, in place of a stone
# the mask: one long crack from the nose over the brow to the nape, the others run back from it like the wake of a ship
cells.CUTS.update(face=[((.545, 1), (.440, 0)), ((.527, .82), (0, .60)), ((.505, .62), (1, .36)), ((.478, .36), (0, .13)), ((.462, .20), (1, .03))])

# ---------------------------------------------------------------- the tower's wall
# One drawing of it, COLS stones wide and ROWS courses high; every piece of the wall takes its stones out of that drawing, so writing and stars run on from stone to stone.
STONE = .165, .104                                                                          # one stone, real metres
COLS, ROWS, FINE = 9, 5, .78
WALL = COLS * STONE[0] * FINE, ROWS * STONE[1] * FINE
# Between the front pieces and the next ones stays a way more than half a metre wide: there one climbs up (mounting.up in mounts/turtle.json, z .38).
# a piece of the wall: where round the house (degrees), how high its foot hangs, how far out its inner side is, from which column of the drawing on, and its courses from the top: # a stone, . nothing, o a lost one drawn in light, / one that
# drifts away, c the piece of the breakfast plate; every second course lies half a stone to the side. Last: at which stone (course, place) a window sits.
PIECES = (
    (46, 1.250, .115, 5.0, ("#.#", ".##", "##o"), None),
    (91, .985, .125, 0.0, ("#.#.", "###/", "####", "/##.", ".##o"), (2, 1.5)),
    (118, 1.150, .185, 4.0, (".#.#", "####", "o##/", ".#.."), None),
    (145, 1.010, .125, 2.0, ("#.#", "###", "###", "##o", "/#."), (2, 1.)),
    (-45, 1.270, .115, 1.0, ("#.#", "##.", "o#/"), None),
    (-91, 1.000, .125, 3.0, (".#.c", "o###", "####", ".###", "..#/"), None),
    (-118, 1.165, .185, 1.0, ("#.#.", "####", "/##o", "..#."), (1.5, 1.5)),
    (-143, 1.020, .125, 5.0, ("#.#", "###", "###", "/##", ".#o"), (2, 1.)),
)
