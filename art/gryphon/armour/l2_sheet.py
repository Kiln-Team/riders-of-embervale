# SPDX-License-Identifier: MIT
"""The pieces of the spell's two pictures: name: (wide, high, how it is painted), in the painter's metres. SOFT is cut out: the written feathers, from the page to the bare sketch."""
from croc.armour.sheets import tight

from .l2_break import PLATES, cells

D, DS = 1250, 1980
WHOLE = 2048 / D
PIECES = {**{n: (WHOLE, h, "band") for n, h in (("break", .030), ("edge", .024), ("trim", .014), ("light", .014), ("rune", .014))}, **{n: (*cells.SIZE[n], "plate") for n in PLATES},
          "inside": (.16, .16, "inside"), "silver": (.10, .10, "silver"), "quill": (.07, .28, "quill"), "glass": (.24, .13, "glass"), "horn": (.04, .24, "horn")}
ATLAS = tight(PIECES, density=D)
#            how wide and long the card is; its outline reaches to 6 mm from the card's edge
PAGES, HALVES, LIGHTS, DRAFTS = tuple(f"page{k}" for k in range(5)), tuple(f"half{k}" for k in range(4)), tuple(f"light{k}" for k in range(4)), ("draft0", "draft1")
SOFTS = {**{n: (.120, .310, "page") for n in PAGES}, **{n: (.120, .330, "half") for n in HALVES}, **{n: (.120, .330, "light") for n in LIGHTS}, **{n: (.110, .300, "draft") for n in DRAFTS},
         "long0": (.130, .780, "light"), "long1": (.130, .780, "light"), "pen": (.080, .420, "pen"), "words": (.60, .036, "words")}
SOFT = tight(SOFTS, density=DS)
