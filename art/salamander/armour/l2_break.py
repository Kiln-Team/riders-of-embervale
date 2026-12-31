# SPDX-License-Identifier: MIT
"""How the salamander's crystal plates are broken: the horse's arithmetic (model/armours/l2_cells.py), with the salamander's own plates added to it. The model (l2.py) and the painter (l2_paint.py) read the cracks from here.
A plate's size is in the painter's metres; REAL says how many of those go to one real metre."""
from croc.armour.l2_break import REAL, cells

#            real width and height, how finely it is painted
_SIZE = dict(neck=(1.16, .50, 1.05), upper=(.27, .25, 1.10), hip=(.30, .27, 1.10), under=(.28, .27, 1.05), brow=(.62, .80, 1.20))
REAL.update({n: k for n, (w, h, k) in _SIZE.items()})
cells.SIZE.update({n: (w * k, h * k) for n, (w, h, k) in _SIZE.items()})
cells.PLATES.update(neck=(19, .040, (.5, .95), .45, .40), upper=(43, .022, None, 1, 1), hip=(41, .026, None, 1, 1), under=(47, .022, None, 1, 1), brow=(33, .040, (.5, .30), .55, .5))
cells.HOLD.update(neck=(3, .26), upper=(1, 1), hip=(1, 1), under=(1, 1), brow=(2, .3))
cells.GAPS.update(neck=.0062, upper=.0055, hip=.0055, under=.0050, brow=.0052)
cells.SHINE.update(brow=.42)
PLATES = tuple(_SIZE)
