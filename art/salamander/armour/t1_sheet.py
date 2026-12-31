# SPDX-License-Identifier: MIT
"""The pieces of the hide's picture: name: (wide, high, how it is painted), in metres. Names and kinds as on the horse; the two pelts and the flaps are the salamander's own."""
from croc.armour.sheets import tight

D = 560.
WHOLE = 2048 / D
PIECES = {"rope": (WHOLE, .1163, "rope"), "cord": (WHOLE, .0442, "cord"), "wood": (WHOLE, .1033, "wood"), "rim": (WHOLE, .040, "char"), "face": (1.70, 1.48, "face"), "pelt0": (.92, 1.56, "pelt"), "pelt1": (.64, 1.56, "pelt"), "hide": (.80, .60, "hide"),
          "quilt": (.90, .80, "quilt"), "flap": (.50, .30, "flap"), "palate": (.50, .30, "palate"), "jaw": (1.30, .33, "bone"), "tusk": (1.00, .38, "tusk"), "stump": (.70, .33, "stump"), "fang": (.80, .20, "fang"), "tooth": (.40, .140, "tooth"),
          "claw": (.55, .130, "claw"), "ear": (.42, .30, "ear")}
ATLAS = tight(PIECES, density=D)
