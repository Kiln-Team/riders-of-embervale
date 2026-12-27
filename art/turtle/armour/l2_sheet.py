# SPDX-License-Identifier: MIT
"""The pieces of the crystal's picture: name: (wide, high, how it is painted), in the painter's metres; and where the loose pages lie in the horse's own picture of them (models/textures/armour/l2_soft.png)."""
from .l2_break import WALL, cells
from .sheets import tight

D = 850
WHOLE = 2048 / D
PLATES = "face", "tail", "tip", "shin"
PAGE = .44, .60                                                                             # a page of the great book, painted at nine twentieths of its size
PIECES = {**{n: (WHOLE, h, "band") for n, h in (("break", .030), ("edge", .024), ("light", .014), ("rune", .014), ("pages", .060))}, **{n: (*cells.SIZE[n], "plate") for n in PLATES}, "wall": (*WALL, "wall"),
          "page_l": (*PAGE, "page"), "page_r": (*PAGE, "page"), "leaf_a": (*PAGE, "page"), "leaf_b": (*PAGE, "page"), "cover": (.62, .82, "cover"), "spine": (.12, .82, "spine"), "ribbon": (.045, .40, "ribbon"),
          "inside": (.16, .16, "inside"), "silver": (.10, .10, "silver"), "quill": (.07, .28, "quill"), "step": (.27, .17, "step"), "china": (.14, .10, "china"), "pane": (.10, .18, "pane")}
ATLAS = tight(PIECES, density=D)
_K = 2494.488198852539
SOFT = {"px": 1024, "density": _K, "rect": {"sheet0": [6, 12, 625, 439, 1], "sheet1": [6, 463, 610, 428, 1], "sheet2": [643, 12, 358, 510], "sheet3": [628, 534, 337, 479]},
        "size": {"sheet0": [439 / _K, 625 / _K, {}], "sheet1": [428 / _K, 610 / _K, {}], "sheet2": [358 / _K, 510 / _K, {}], "sheet3": [337 / _K, 479 / _K, {}]}}
