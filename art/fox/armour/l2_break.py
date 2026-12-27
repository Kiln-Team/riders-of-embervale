# SPDX-License-Identifier: MIT
"""How the fox's Spellbound Barding is broken. The horse's own tool does it (art/model/armours/l2_cells.py: cracks, gaps, signs); here stand only its plates. The model (l2.py) and the painter (l2_paint.py) read the same
cracks from here, so the engraving runs on from piece to piece."""
import sys
from pathlib import Path

sys.path[:0] = [str(Path(__file__).resolve().parents[2] / "model/armours")]
import l2_cells as cells  # noqa: E402

# plate: metres across and along (from its front end back; the leaves from their upper end down; the brow from between the ears to the point)
SIZE = dict(croup=(.80, .70), bladeL=(.30, .46), bladeR=(.30, .46), haunchL=(.23, .40), haunchR=(.23, .40), brow=(.17, .30))
#              seed, square metres a piece has, where it was hit, how much smaller there, how far that reaches
BROKEN = dict(croup=(12, .036, (.70, .36), .42, .34), bladeL=(13, .0190, None, 1, 1), bladeR=(10, .0190, None, 1, 1), haunchL=(19, .0150, None, 1, 1), haunchR=(23, .0150, None, 1, 1), brow=(31, .02, None, 1, 1))
LOST = dict(croup=[(.24, .30)], bladeR=[(.52, .30)])                                         # pieces that are gone: there the book has drawn a small flame
HOLD = dict(croup=(5, .22), bladeL=(1, 1), bladeR=(1, 1), haunchL=(1, 1), haunchR=(1, 1), brow=(0, 1))
CHINA = "croup", (.80, .70)                                                                 # the gap a shard of a plate fits into, with a hen on it
GAP = .0032                                                                                 # half a crack while it stands: a thread of light; when it arches its back they open by themselves
cells.SIZE.update(SIZE), cells.PLATES.update(BROKEN), cells.LOST.update(LOST), cells.HOLD.update(HOLD)
cells.GAPS.update({k: GAP for k in SIZE} | {"brow": .0040})
cells.CHINA = CHINA
cells.SHINE.update(brow=.40)
# two signs of its own instead of the horse's anchor and double cross: a flame, and a fan of tails over a point
cells.SIGNS[0] = [cells._l((0, -.5), (-.20, -.34), (-.26, -.08), (-.12, .12), (-.10, .30), (.06, .5), (.10, .24), (.24, .02), (.22, -.28), (0, -.5)), cells._l((0, -.34), (-.06, -.14), (.04, .06))]
cells.SIGNS[5] = [cells._arc(0, -.42, .08, 0, 360, 9)] + [cells._l((.10 * s, -.34), (.26 * s, 0), (.20 * s, .34)) for s in (-1.3, -.45, .45, 1.3)]
GRIP = 5, 6, 9, 0, 3, 8, 1                                                                  # the signs that hold two pieces together, in this order: none that could be read as a letter
# the brow: one long crack from between the ears to the point, two short ones
cells.CUTS["brow"] = [((.42, 0), (.56, 1)), ((.50, .52), (0, .30)), ((.52, .66), (1, .44))]
