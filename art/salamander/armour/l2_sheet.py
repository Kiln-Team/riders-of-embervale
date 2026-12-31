# SPDX-License-Identifier: MIT
"""The pieces of the spell's picture: name: (wide, high, how it is painted), in the painter's metres. The loose pages are the horse's own picture (models/textures/armour/l2_soft.png)."""
from croc.armour.l2_sheet import D, SOFT, WHOLE  # noqa: F401  (the bands are as fine as the crocodile's: its pieces measure along them)
from croc.armour.sheets import tight

from .l2_break import PLATES, cells

SCROLL = .30                                                                                # how wide the scroll is painted
PIECES = {**{n: (WHOLE, h, "band") for n, h in (("break", .030), ("edge", .024), ("trim", .014), ("light", .014), ("rune", .014), ("scroll", SCROLL), ("roll", .060))}, **{n: (*cells.SIZE[n], "plate") for n in PLATES},
          "star": (.22, .22, "star"), "inside": (.16, .16, "inside"), "silver": (.10, .10, "silver"), "quill": (.07, .28, "quill"), "tile_a": (.30, .075, "tile"), "wax": (.30, .30, "wax"), "seal": (.16, .16, "seal"), "wick": (.02, .06, "wick"), "gill": (.045, .20, "gill"),
          "ribbon": (.045, .40, "ribbon")}
ATLAS = tight(PIECES, density=D)
