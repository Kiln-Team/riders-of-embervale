# SPDX-License-Identifier: MIT
"""The pieces of the hide's picture: name: (wide, high, how it is painted), in metres. Names and kinds as on the horse; the charts of the glove, the hood and the sleeves are the gryphon's own (hide.py)."""
from croc.armour.sheets import tight

from .hide import SIZE

D = 640.
WHOLE = 2048 / D
PIECES = {"rope": (WHOLE, .1020, "rope"), "cord": (WHOLE, .0400, "cord"), "rim": (WHOLE, .030, "rim"), **{k: (*v, "leather") for k, v in SIZE.items()}, "ridge": (.60, .06, "strap"), "band": (.72, .13, "band"), "flap": (.30, .12, "strap"),
          "bone": (.70, .16, "bone"), "tooth": (.36, .12, "tooth"), "bell": (.26, .15, "bell"), **{f"quill{i}": (.075, .34, "quill") for i in range(3)}}
ATLAS = tight(PIECES, density=D)
