# SPDX-License-Identifier: MIT
"""The pieces of the steel's picture: name: (wide, high, how it is painted), in the painter's metres. Names and kinds as on the horse and the crocodile where they have them."""
from croc.armour.sheets import tight

PIECES = {"melt": (1.2, .535, "melt"), "mask": (.84, .28, "face"), **{f"scale{k}": (.12, .14, "scale") for k in range(8)}, "scute1": (.28, .15, "scute"), **{f"drip{k}": (.07, .24, "drip") for k in range(3)}, "horn": (.36, .09, "horn"),
          "sword": (.40, .06, "sword"), "rib": (.32, .05, "blade"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"), **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")},
          "gilt": (.20, .04, "gilt"), "iron": (.30, .07, "iron")}
ATLAS = tight(PIECES)
