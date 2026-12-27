# SPDX-License-Identifier: MIT
"""The pieces of the steel's picture: name: (wide, high, how it is painted), in the painter's metres. Names and kinds as on the horse where the horse has them."""
from .sheets import pack

PIECES = {"rope": (2048 / 1692.5, .050, "rope"), "mask": (1.18, .30, "face"), **{f"scale{k}": (.12, .14, "scale") for k in range(8)}, **{f"scute{k}": (.30, .16, "scute") for k in range(3)}, "crest": (.30, .10, "blade"), "horn": (.40, .10, "horn"),
          "sword": (.40, .06, "sword"), "rib": (.32, .05, "blade"), "thorn": (.16, .06, "blade"), "tooth": (.05, .05, "tooth"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"), **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")},
          "gilt": (.20, .04, "gilt"), "glove": (.16, .10, "glove"), "cuff": (.16, .24, "cuff"), "back": (.10, .10, "inside")}
ATLAS = pack(PIECES)
