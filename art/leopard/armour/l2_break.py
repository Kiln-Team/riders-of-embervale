# SPDX-License-Identifier: MIT
"""How the leopard's Spellbound Barding is broken. The horse's own tool does it (art/model/armours/l2_cells.py: cracks, gaps, signs); here stand only her plates. The model (l2.py) and the painter (l2_paint.py) read the same
cracks from here, so the engraving runs on from piece to piece."""
import sys
from pathlib import Path

sys.path[:0] = [str(Path(__file__).resolve().parents[2] / "model/armours")]
import l2_cells as cells  # noqa: E402

# plate: metres across and along (from its front end back; the mask from the nape to the nose)
SIZE = dict(back=(.52, 1.06), nape=(.22, .42), bladeL=(.27, .42), bladeR=(.27, .42), haunchL=(.23, .42), haunchR=(.23, .42), brow=(.30, .53))
#                seed, square metres a piece has, where it was hit, how much smaller there, how far that reaches
BROKEN = dict(back=(25, .030, (.26, .66), .42, .30), nape=(24, .0144, None, 1, 1), bladeL=(13, .0176, None, 1, 1), bladeR=(10, .0176, None, 1, 1), haunchL=(19, .015, None, 1, 1), haunchR=(23, .015, None, 1, 1), brow=(31, .02, None, 1, 1))
# pieces that are gone: where they were the book has drawn one of her spots
LOST = dict(back=[(.37, .22), (.66, .32), (.45, .58)], bladeR=[(.55, .42)], haunchL=[(.60, .47)])
HOLD = dict(back=(6, .24), nape=(1, 1), bladeL=(1, 1), bladeR=(1, 1), haunchL=(1, 1), haunchR=(1, 1), brow=(1, 1))
CHINA = "back", (.58, .68)                                                                  # the gap a shard of the vase fits into
GAP = .0016                                                                                 # half a crack when the plate is whole: a hair
cells.SIZE.update(SIZE), cells.PLATES.update(BROKEN), cells.LOST.update(LOST), cells.HOLD.update(HOLD)
cells.GAPS.update({k: GAP for k in SIZE} | {"brow": .0050})
cells.CHINA = CHINA
cells.SHINE.update(brow=.40)
# two signs of her own instead of the horse's anchor and double cross: a moon, and a cat's eye with its slit
cells.SIGNS[0] = [cells._arc(-.04, 0, .42, 50, 310, 17), cells._arc(.12, 0, .338, 71, 289, 13), cells._arc(.20, 0, .07, 0, 360, 7)]
cells.SIGNS[5] = [cells._arc(0, -.075, .355, 12.2, 167.8, 11), cells._arc(0, .075, .355, 192.2, 347.8, 11), cells._l((-.055, 0), (0, .20), (.055, 0), (0, -.20), (-.055, 0))]
GRIP = 5, 6, 9, 0, 3, 8, 1                                                                  # the signs that hold two pieces together, in this order: none that could be read as a letter
# the mask: one long crack from between the eyes over the brow to the nape, the others run back from it
cells.CUTS["brow"] = [((.42, 1), (.62, 0)), ((.50, .56), (0, .16)), ((.545, .36), (1, .08)), ((.47, .72), (0, .46)), ((.485, .62), (1, .38))]
