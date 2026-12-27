# SPDX-License-Identifier: MIT
"""A proposal, not in the game: the long dive with the wings shut along her body, as in the promo film. shut.py <folder of clips>: the dive, the way into it and the way out, under the game's names in a folder of their own; film2.py shows them beside the game's."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips

TUCK, CLOSE = 1.9, 22.
s, f, x, y = clips.LOOPS['dive']; clips.LOOPS['dive'] = (s, lambda a, b: dict(f(a, b), tuck=TUCK, close=CLOSE), (0,), (0,))
tip, pull = clips.tip, clips.pull


def falls(x):
    a, b, end, w, soft, k = tip(x); T = .55; k.update(tuck=[(T + .65, 0), (T + 2.3, 1.12), (end + .1, TUCK)], close=[(T + 1.9, 0), (end + .1, CLOSE)]); return a, b, end, w, soft, k


def opens(fire):
    """Torn open: the fingers go first, then the arms. Later and quicker than the game's, and the wings are full when she weighs most."""
    a, b, end, w, soft, k = pull(fire); k.update(tuck=[(.35, TUCK), (1.15, 0.)], close=[(.30, CLOSE), (.85, 0.)], ahead=[(0., .20), (1.6, .20), (2.4, 0.)]); return a, b, end, w, soft, k


clips.WAYS.update(dive_in_right=lambda: falls(1), pull_out=lambda: opens(False))
if __name__ == '__main__': clips.make(sys.argv[1], sys.argv[2:])
