# SPDX-License-Identifier: MIT
"""The pieces of the Spellbound Barding's pictures on the fox: name: (wide, high, kind), in metres. The bands run once across the picture. SOFT: the light its tails are made of."""
from . import l2_break
from .sheets import tight

D = 1240.
WHOLE = 2048 / D
BREAK, EDGE, INSIDE, KITE = .030, .024, .20, [(0, .20), (.5, 0), (1, .20), (.5, 1)]
TILE = (.200, .092)
PIECES = {"break": (WHOLE, BREAK, "break"), "edge": (WHOLE, EDGE, "edge"), "trim": (WHOLE, .020, "trim"), "light": (WHOLE, .010, "light"), "rune": (WHOLE, .010, "rune"), "spot": (WHOLE, .010, "spot"),
          **{k: (*l2_break.SIZE[k], "plate") for k in l2_break.SIZE}, "tile_clasp": (*TILE, "tile"), "inside": (INSIDE, INSIDE, "inside"), "kite": (.034, .070, "kite"), "star": (.34, .17, "star")}
ATLAS = tight(PIECES, density=D)
ATLAS["size"]["kite"][2]["line"] = [(x * .034, y * .070) for x, y in KITE]
VEILS, WISPS = ("veil0", "veil1"), tuple(f"wisp{i}" for i in range(6))
SOFT = tight({**{k: (1.90, .52, "veil") for k in VEILS}, **{k: (.30, .90, "wisp") for k in WISPS}}, px=2048, density=1024.)
