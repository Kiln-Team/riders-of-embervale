# SPDX-License-Identifier: MIT
"""The pieces of the steel's picture: name: (wide, high, how it is painted), in the painter's metres. Names and kinds as on the horse and the crocodile where they have them."""
from croc.armour.sheets import tight

PIECES = {"mask": (.72, .20, "face"), **{f"scale{k}": (.13, .155, "scale") for k in range(8)}, **{f"scute{k}": (.28, .16, "scute") for k in range(3)}, "palm": (.30, .30, "palm"), "finger": (.46, .10, "finger"), "wrist": (.40, .10, "palm"), "horn": (.36, .09, "horn"),
          "sword": (.50, .07, "sword"), "sword1": (.50, .07, "sword"), "rib": (.32, .05, "blade"), "thorn": (.20, .06, "blade"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"), **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")},
          "gilt": (.20, .04, "gilt"), "back": (.10, .10, "inside")}
ATLAS = tight(PIECES)
