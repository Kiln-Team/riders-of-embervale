# SPDX-License-Identifier: MIT
"""The finish, her part: `slain`, out of `dazed` (any moment of it) into `slain_lies`, which is `dead_ground` with the tongue between her teeth. slain.py <folder of the clips> makes both; then art/dragon/finisher.py for whoever does it, and for her eyes; then
slain.py <folder> write <models> puts them into a file of their own and into the one table (models/dragon-flight.json), nothing else of it changes. After that size.py and game.py, as with every clip of hers. What is heard of it comes from the scene (src/Dragon/Show/FinishSeen.cs), not from the clip.

She lies on her right cheek, her left eye and the open jaws towards whoever comes. She opens the eye, finds them and tries once to lift her head; one heavy breath. They step onto her jaw and her cheek: the head gives under the weight. She draws breath for a last fire. The blow goes in behind her skull. Then, one after the other and slowly, for she weighs tons: the jaws fly open, the neck stiffens, the breast heaves itself up, the wing goes up, the tail; and it all falls again in the same order. A long breath, and none after it.
The head hardly moves from the blow on: somebody stands on it."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
from standing import LINKS, STATES, TAILS, shakes
N_ = S.N_; END = 8.6
# the seconds both clips and everything around them go by: a boot on the jaw, one on the cheek, both stand, the weapon is up, the blow (skin, home), her breast falls, her wing, her tail, the last breath is out
MARKS = dict(eyeOpens=.55, seesThem=1.05, breath=(1.62, 2.35), onJaw=2.62, onCheek=3.08, stands=3.52, raised=3.95, blow=4.36, home=4.43, wingTop=5.35, breastFalls=5.92, rightWingFalls=5.90, wingFalls=6.16, tailFalls=6.42, lastBreath=(6.45, 7.6), still=7.6)
m = MARKS
IN = .2                                                                                      # how far the tongue is out at the end: from the side, by day, a red fork on the ground looks like blood; at .2 nothing of it hangs out
def slain_lies(u, P=5.2): return dict(S.dead_ground(u, P), tongue=IN)


STATES['slain_lies'] = (slain_lies, 5.2)
LINKS['slain'] = ('dazed', 'slain_lies', END, dict(laid=1., cheek=1., tongue=[(0, 'A'), (.10, 1), (.62, 0), (4.40, 0), (4.60, .25), (5.6, .15), (6.5, .2), (7.5, 'B'), (END, 'B')], on_r=0., trail=(.05, 9.),
    high=[(0, 'A'), (.9, 'A'), (1.55, 2.47), (2.3, 2.34), (2.75, 2.32), (4.0, 2.60), (4.34, 2.60), (4.45, 2.44), (4.70, 2.60), (4.95, 2.84), (5.26, 3.04), (5.52, 2.88), (5.92, 2.25), (6.30, 2.46), (6.45, 2.45), (7.6, 'B'), (END, 'B')],
    pitch=[(0, 'A'), (.9, 'A'), (1.55, 4.6), (2.3, 3.), (4.0, 5.6), (4.36, 5.6), (4.46, 4.), (4.78, 6.8), (5.28, 11.5), (5.56, 7.), (5.94, .2), (6.32, 2.4), (7.3, 'B'), (END, 'B')],
    arch=[(0, 'A'), (.95, 'A'), (1.60, [2, 4, 5, 3, 0, -3, -4, 0, 0, 0, 0, 0]), (2.35, [-1, -1, -1, 0, 1, 1, 1, 0, 0, 0, 0, 0]), (2.80, [0, -1, -2, -1, 1, 2, 2, 0, 0, 0, 0, 0]), (4.10, [2, 3, 4, 3, 0, -2, -3, 0, 0, 0, 0, 0]), (4.36, [2, 3, 4, 3, 0, -2, -3, 0, 0, 0, 0, 0]),
        (4.50, [0, -1, -3, -5, -4, 2, 7, 0, 0, 0, 0, 0]), (4.78, [-2, 1, 8, 14, 12, 0, -9, 0, 0, 0, 0, 0]), (5.16, [6, 14, 17, 11, -1, -11, -14, 0, 0, 0, 0, 0]), (5.47, [9, 13, 9, 0, -9, -10, -6, 0, 0, 0, 0, 0]), (5.74, [4, 3, -1, -4, -5, -2, 1, 0, 0, 0, 0, 0]), (5.98, [-1, -3, -3, -1, 2, 3, 3, 0, 0, 0, 0, 0]), (6.32, [2, 2, 2, 1, 0, -1, -2, 0, 0, 0, 0, 0]), (7.4, 'B'), (END, 'B')],
    roll=[(0, 'A'), (4.36, 1.6), (4.74, -3.2), (5.22, -5.5), (5.56, .6), (5.95, 4.6), (6.4, 2.4), (7.2, 'B'), (END, 'B')],
    yaw=[(0, 'A'), (4.40, 'A'), (4.85, -2.5), (5.4, 1.5), (6.0, 'B'), (END, 'B')],
    mouth=[(0, 'A'), (.85, 'A'), (1.50, 1.12, .56, 9.06), (1.80, 1.11, .50, 9.08), (2.25, 1.06, .34, 9.14), (2.60, 1.05, .33, 9.15), (2.74, 1.05, .25, 9.15), (3.08, 1.05, .28, 9.15), (3.20, 1.05, .23, 9.15), (3.9, 1.06, .33, 9.12), (4.34, 1.06, .33, 9.12), (4.44, 1.05, .20, 9.15), (4.62, 1.07, .47, 9.10), (4.86, 1.05, .28, 9.15), (5.4, 1.05, .32, 9.14), (5.95, 1.05, .24, 9.15), (6.6, 'B'), (END, 'B')],
    look=[(0, 'A'), (.85, 'A'), (1.50, 3., -1., 46.), (1.90, 2., -2., 47.), (2.38, -5., -6., 65.), (2.60, -5., -6., 65.), (2.74, -7., -6., 68.), (3.20, -7., -6., 67.), (3.9, -4., -6., 66.), (4.34, -4., -6., 66.), (4.44, -9., -7., 68.), (4.62, 4., -8., 63.), (4.90, -4., -7., 67.), (5.5, -4., -7., 68.), (6.2, -7., -7., 71.), (7.2, 'B'), (END, 'B')],
    jaw=[(0, 'A'), (.8, 15.), (1.45, 7.), (1.66, 9.), (1.92, 27.), (2.35, 19.), (2.60, 17.), (2.74, 10.), (3.3, 9.), (4.05, 17.), (4.33, 15.), (4.41, 7.), (4.55, 33.), (5.0, 30.), (5.6, 22.), (5.94, 13.), (6.12, 24.), (6.7, 19.), (7.5, 'B'), (END, 'B')],
    throat=[(0, 'A'), (1.0, .2), (1.55, .8), (2.1, 0), (3.1, .2), (4.15, 1.6), (4.36, 1.7), (4.6, .5), (5.4, 0), (END, 'B')],
    lids=[(0, 'A'), (.35, .78), (.62, .06), (1.02, .0), (1.18, .34), (2.4, .30), (2.70, .55), (2.95, .22), (3.7, .10), (4.33, .0), (4.42, .8), (4.56, 0.), (5.3, .10), (5.95, .55), (6.15, .40), (7.0, .62), (7.6, 'B'), (END, 'B')],
    breath=[(0, 'A'), (.85, .2), (1.55, 3.4), (1.68, 3.4), (2.4, -.9), (2.9, -.6), (4.05, 3.8), (4.36, 3.8), (4.58, -.8), (5.2, 2.2), (5.92, -.6), (6.32, 2.6), (7.6, -1.8), (END, 'B')],
    lift=[(0, 'A'), (4.42, -27.), (4.82, -20.), (5.12, -8.), (5.36, -3.), (5.62, -12.), (5.90, -29.), (6.14, -33.), (6.5, 'B'), (END, 'B')], tuck=[(0, 'A'), (4.42, 'A'), (4.90, .34), (5.40, .34), (6.0, .10), (END, 'B')],
    hand_l=['way', (0, 5.7, 1.5, -.05), (4.46, 5.7, 1.5, -.05), (4.70, 5.8, 1.6, .42), (4.94, 5.95, 1.75, 1.45), (5.20, 6.1, 1.9, 2.5), (5.40, 6.15, 1.95, 2.8), (5.66, 6.1, 1.9, 2.35), (5.94, 5.9, 1.7, 1.15), (6.15, 5.7, 1.5, -.02), (6.3, 5.7, 1.5, -.05), (END, 5.7, 1.5, -.05)],
    elbow_l=[(0, 'A'), (4.5, 'A'), (5.15, .9, .5, -.8), (5.6, .9, .5, -.8), (6.2, 'B'), (END, 'B')],
    fan_l=[(0, 'A'), (4.5, 'A'), (4.85, -14, 1.35), (5.20, 14, 1.55), (5.46, 22, 1.62), (5.75, 12, 1.58), (6.0, -8, 1.45), (6.20, -29, 1.30), (6.45, -25, 1.27), (END, 'B')],
    fan_r=[(0, 'A'), (4.5, 'A'), (4.95, -6, 1.1), (5.4, -3, 1.12), (6.12, -18, 1.02), (END, 'B')],
    tail=[(0, 'A'), (4.62, 'A'), (5.05, TAILS['down']), (5.55, TAILS['high']), (5.85, TAILS['high']), (6.42, TAILS['slack']), (END, 'B')], sway=[(0, 'A'), (4.6, 'A'), (5.1, -2.6), (5.7, 3.6), (6.4, 2.2), (END, 'B')],
    stamps=[(4.43, 0, .25), (5.92, 0, 1.2), (6.16, 1, .9)], plus=dict(look=shakes(3.4, 4.36, (.5, .5, .7), 31), pitch=shakes(4.55, 5.85, (.9,), 32), roll=shakes(4.6, 5.9, (1.2,), 33), jaw=shakes(4.5, 5.6, (3.,), 34))))
S.MOMENTS['slain'] = dict(opensEyes=[m['eyeOpens']], struck=[m['home']], breathes=[1.9], wings=[m['wingFalls']], breathesOut=[list(m['breath']), list(m['lastBreath'])], breastSinks=[m['breastFalls']], rightHandStrikes=[m['rightWingFalls']], leftHandStrikes=[m['wingFalls']], still=[m['still']])

FILE, MINE = 'models/dragon-finish-clips.glb', ('slain', 'slain_lies')


def write(W, models):
    import json; assert 'eyes' in np.load(f'{W}/slain.npz').files, 'finisher.py first: her eyes'
    c = S.clips; c.SETS['finish'] = MINE; c.BLEND = {**c.BLEND, 'slain': .3, 'slain_lies': .25}; S.LINKS_OF['slain'] = LINKS['slain'][:2]; path = f'{models}/dragon-flight.json'; T = json.load(open(path)); t = c.write(W, f'{models}/dragon-finish-', 'finish')
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in MINE}, **t[k]}.items()))
    f = {k: v for k, v in T['files'].items() if k != FILE}; feel = 'models/dragon-feel-clips.glb'; T['files'] = {**{k: v for k, v in f.items() if k != feel}, FILE: sorted(MINE), feel: f[feel]}; c.tell(T, path); print('written:', ', '.join(MINE))


if __name__ == '__main__' and sys.argv[2:3] == ['write']: write(sys.argv[1], sys.argv[3])
elif __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True); S.make(sys.argv[1], ['slain_lies', 'slain'])
