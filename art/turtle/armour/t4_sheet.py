# SPDX-License-Identifier: MIT
"""The pieces of the steel's picture: name: (wide, high, how it is painted), in the painter's metres. Names and kinds as on the horse where the horse has them."""
from .sheets import pack

PIECES = {"rope": (2048 / 1692.5, .050, "rope"), "mask": (.92, .30, "face"), "helm": (.60, .26, "helm"), **{f"scale{k}": (.12, .14, "scale") for k in range(8)}, **{f"scute{k}": (.30, .16, "scute") for k in range(3)}, "crest": (.30, .10, "blade"),
          "sword": (.40, .06, "sword"), "rib": (.32, .05, "blade"), "thorn": (.16, .06, "blade"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"), **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")},
          "gilt": (.20, .04, "gilt"), "back": (.10, .10, "inside")}
ATLAS = pack(PIECES)
