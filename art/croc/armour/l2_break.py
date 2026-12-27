# SPDX-License-Identifier: MIT
"""Spellbound Barding on the crocodile: how its plates are broken. The same arithmetic and the same signs as on the horse (model/armours/l2_cells.py); here only the crocodile's own plates are added to it. The model (l2.py) and the painter (l2_paint.py) read the cracks from here.

A plate's size is in the painter's metres; REAL says how many of those go to one real metre."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "model/armours"))
import l2_cells as cells  # noqa: E402

#            real width and height, how finely it is painted
_SIZE = dict(nape=(1.10, .56, .98), flank=(.72, .50, .95), tail=(1.12, .34, .92), tip=(1.02, .25, .92), thigh=(.27, .21, .95), arm=(.26, .26, .95), shin=(.30, .28, .90), face=(.42, 1.58, 1.18))
REAL = {n: k for n, (w, h, k) in _SIZE.items()}
cells.SIZE.update({n: (w * k, h * k) for n, (w, h, k) in _SIZE.items()})
cells.PLATES.update(nape=(28, .046, (.70, .40), .35, .34), flank=(3, .044, (.22, .70), .45, .40), tail=(14, .046, None, 1, 1), tip=(5, .026, None, 1, 1), thigh=(41, .024, None, 1, 1), arm=(43, .018, None, 1, 1), shin=(47, .022, None, 1, 1), face=(31, .026, None, 1, 1))
cells.LOST.update(nape=[(.80, .22)], flank=[(.84, .30)], tail=[(.46, .30)], tip=[(.62, .5)], face=[(.10, .06)])
cells.HOLD.update(nape=(3, .30), flank=(2, .26), tail=(2, .34), tip=(1, 1), thigh=(1, 1), arm=(1, 1), shin=(1, 1), face=(2, .5))
cells.FREE.update(nape=((.5, .50), .17), face=((.55, .22), .10))
cells.GAPS.update(face=.0050, nape=.0062, flank=.0058, tail=.0058, tip=.0050, thigh=.0055, arm=.0055, shin=.0050)
cells.SHINE.update(face=.42)
cells.CHINA = "nape", (.22, .72)                                                            # what the spell never found: here too a piece of the arch-mage's breakfast plate fits
# the mask: one long crack from the nose over the brow, the others run back from it like the wake behind a swimming crocodile
cells.CUTS.update(face=[((.43, 1), (.57, 0)), ((.530, .285), (0, .10)), ((.488, .585), (0, .36)), ((.450, .860), (0, .68)), ((.542, .200), (1, .03)), ((.504, .470), (1, .24)), ((.468, .730), (1, .53))])
