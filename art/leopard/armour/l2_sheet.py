# SPDX-License-Identifier: MIT
"""The pieces of the Spellbound Barding's picture on the leopard: name: (wide, high, kind), in metres. The bands run once across the picture."""
from . import l2_break
from .sheets import tight

D = 1290.
WHOLE = 2048 / D
BREAK, EDGE, INSIDE, PAGE, KITE = .030, .024, .20, (.165, .235), [(0, .20), (.5, 0), (1, .20), (.5, 1)]
TILE, FERRULE, SHEETS = (.215, .052), (.105, .110), {"sheet0": (.105, .145), "sheet1": (.105, .145)}
PIECES = {"break": (WHOLE, BREAK, "break"), "edge": (WHOLE, EDGE, "edge"), "trim": (WHOLE, .020, "trim"), "light": (WHOLE, .010, "light"), "rune": (WHOLE, .010, "rune"), "spot": (WHOLE, .010, "spot"), "pages": (WHOLE, .030, "pages"),
          **{k: (*l2_break.SIZE[k], "plate") for k in l2_break.SIZE}, "tile_neck": (*TILE, "tile"), "tile_tail": (.080, .050, "tile"), "ferrule": (*FERRULE, "tile"), "inside": (INSIDE, INSIDE, "inside"), "kite": (.034, .070, "kite"),
          "page_r": (*PAGE, "page"), "page_l": (*PAGE, "page"), "cover": (PAGE[0] + .012, PAGE[1] + .024, "cover"), "corner": (.05, .05, "corner"), **{k: (*v, "sheet") for k, v in SHEETS.items()}}
ATLAS = tight(PIECES, density=D)
ATLAS["size"]["kite"][2]["line"] = [(x * .034, y * .070) for x, y in KITE]
