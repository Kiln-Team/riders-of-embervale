# SPDX-License-Identifier: MIT
"""The pieces of the hide's picture: name: (wide, high, how it is painted), in metres. Names and kinds as on the horse and the scorpion."""
from .sheets import tight

D = 524.8770751953125                                                                       # as fine as the horse's
WHOLE = 2048 / D
PIECES = {"rope": (WHOLE, .1163, "rope"), "cord": (WHOLE, .0442, "cord"), "wood": (WHOLE, .1033, "wood"), "toy": (WHOLE, .100, "toy"), "face": (1.86, 1.62, "face"), "hide": (1.20, .92, "hide"), "quilt": (1.00, 1.05, "quilt"), "brand": (.86, .74, "brand"),
          "dark": (.40, .36, "hide"), "quiltpatch": (.36, .34, "hide"), "palate": (.62, .34, "palate"), "jaw": (1.85, .35, "bone"), "tusk": (1.10, .412, "tusk"), "stump": (.90, .36, "stump"),
          "fang": (.90, .2236, "fang"), "tooth": (.45, .158, "tooth"), "claw": (.60, .140, "claw"), "iron": (.90, .24, "iron"), "bit": (.50, .1154, "bit"), "rim": (.50, .040, "rim"), "ear": (.42, .30, "ear")}
ATLAS = tight(PIECES, density=D)
#        sheet: (middle along it, middle down it, half length, half height, how it is cut, what), metres on the sheet
PATCH = {"dark": (.20, .18, .165, .148, 2, "dark"), "quiltpatch": (.18, .17, .148, .140, 5, "quilt"), "brand": (.43, .37, .375, .322, 1, "pale")}
