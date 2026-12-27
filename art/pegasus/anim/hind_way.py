# SPDX-License-Identifier: MIT
"""python3 hind_way.py [out.json]: how far each hind hoof goes against the pelvis in every look, with the legs of the finished clips and with their own: up and down, to and fro, sideways (centimetres), and the whole way in a second (metres)."""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import hind
import hind_film as film

SAY = dict(glide='glide', flap='flapping', flap_hard='boost, held', harder='boost, first stroke', surge_up='strong beat upward', hover='hover', brake='braking', rein_in='reined in', stoop='fast dive', tuck='into the dive', unfurl='dive caught', easier='boost over', hover_off='out of the hover', hit_air='hit in the air', roll_left='roll to the left', roll_right='roll to the right')


def way(P, look, turn, climb, legs):
    """(frames, 2, 3) places of the hooves against the pelvis, over the look or, if it repeats, as long as its legs take to repeat."""
    seconds, loop = hind.wants(look)[1:]; out = []
    for i in range(round(seconds * 60) + 1):
        q = dict(shown=[(look, i / 60, 1.)], turn=turn, climb=climb, legs=(turn, climb), rolled=0.); m, _ = P.pose(q, legs); back = np.linalg.inv(m['pelvis_L']); out.append([(back @ m[f'r_hoof_{s}'] @ np.r_[P.rig.p[f'r_hoof_{s}'], 1])[:3] for s in 'LR'])
    return np.array(out)


def main():
    P = film.Player(set(SAY)); rows = []; places = lambda s: film.Player.places(s)
    print(f"{'':44}{'as it was':^46}  {'now':^46}\n{'look':22}{'turn':>5}{'climb':>6}  leg     " + '  '.join([f"{'up/down':>9}{'to/fro':>9}{'aside':>9}{'m a second':>13}      "] * 2))
    for look, name in SAY.items():
        X, Y = (sorted({p[i] for p in places(look)}) for i in (0, 1))
        for u, v in [(0, 0)] + [(0, y) for y in Y if y] + [(x, 0) for x in X if x]:
            A, B = (way(P, look, u, v, w) for w in (False, True)); seconds = (len(A) - 1) / 60
            for k, side in enumerate(('left', 'right')):
                r = [[*(np.ptp(Q[:, k], 0)[[1, 2, 0]] * 100).round(1), round(float(np.linalg.norm(np.diff(Q[:, k], axis=0), axis=1).sum() / seconds), 2)] for Q in (A, B)]; rows.append((look, u, v, side, *r)); print(f"{name if k == 0 else '':22}{u if k == 0 else '':>5}{v if k == 0 else '':>6}  {side:6}  " + '  '.join(f"{a:9.1f}{b:9.1f}{c:9.1f}{d:13.2f}      " for a, b, c, d in r), flush=True)
    if len(sys.argv) > 1:
        json.dump(rows, open(sys.argv[1], 'w'))


if __name__ == '__main__':
    main()
