# SPDX-License-Identifier: MIT
"""How the gryphon's crystal plates are broken: the horse's arithmetic (model/armours/l2_cells.py), with the gryphon's own plates added to it. The model (l2.py) and the painter (l2_paint.py) read the cracks from here.
A plate's size is in the painter's metres; REAL says how many of those go to one real metre."""
from croc.armour.l2_break import REAL, cells

#            real width and height, how finely it is painted
_SIZE = dict(brow=(.42, .62, 1.30), croup=(.88, .56, .92), haunch=(.46, .46, .95), shoulder=(.40, .42, .98), arm=(.60, .26, 1.00), fore=(.96, .27, .95), wrist=(.26, .18, 1.12))
REAL.update({n: k for n, (w, h, k) in _SIZE.items()})
cells.SIZE.update({n: (w * k, h * k) for n, (w, h, k) in _SIZE.items()})
cells.PLATES.update(brow=(31, .026, None, 1, 1), croup=(27, .050, (.62, .60), .40, .34), haunch=(41, .036, (.7, .7), .5, .4), shoulder=(43, .032, (.3, .7), .5, .4), arm=(5, .040, None, 1, 1), fore=(14, .050, (.62, .6), .4, .25), wrist=(47, .016, None, 1, 1))
cells.LOST.update(croup=[(.62, .62), (.20, .80)], haunch=[(.80, .80)], shoulder=[(.2, .85)], fore=[(.62, .8)], brow=[(.12, .10)])
cells.HOLD.update(brow=(0, 1), croup=(5, .24), haunch=(1, 1), shoulder=(1, 1), arm=(1, 1), fore=(2, .3), wrist=(1, 1))
cells.FREE.update(brow=((.5, .22), .10), croup=((.5, .50), .14))
cells.GAPS.update(brow=.0052, croup=.0062, haunch=.0055, shoulder=.0055, arm=.0050, fore=.0052, wrist=.0045)
cells.SHINE.update(brow=.42)
cells.CHINA = "none", (0, 0)                                                                # the breakfast plate is on the horse
# the mask: one long crack from the beak over the brow, the others run back from it like the barbs of a feather
cells.CUTS.update(brow=[((.46, 1), (.545, 0)), ((.525, .24), (0, .02)), ((.500, .52), (0, .30)), ((.478, .78), (0, .60)), ((.532, .14), (1, .0)), ((.512, .38), (1, .17)), ((.490, .66), (1, .46))])
PLATES = tuple(_SIZE)
