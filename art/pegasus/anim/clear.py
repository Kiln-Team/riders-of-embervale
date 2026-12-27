# SPDX-License-Identifier: MIT
"""python3 clear.py <state> <frames, e.g. 0,6,12> [turns=-1,-.5,0] [climbs=-1,-.5,0,.5,1]: what the wings touch, at the corners and between them, blended as the game blends. The rider sits as in the game, cloak and all.
python3 clear.py first|second|tour <every so many 60ths of a second> [part/parts] [from-to,from-to ... in seconds]: the same along the test flight, state changes and all.
python3 clear.py ground <moments of each clip> [clip,clip ...]: the horse's clips with the wings of ground.py, and a rider who sits still.
python3 clear.py move <clip,clip ...> <every so many frames> [part/parts]: the moves from and to the ground, with their own rider."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import blend
import check
import fly
import flight_film as film
import ground
import seat
from look import figure, scene

BODY = ('WH_Coat', 'WH_Hair', 'WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth')


def touches(m, rider):
    """{part: (edges, low corner, high corner)} outside the wing root, places carried back to the standing animal."""
    q = {p['mat']: p for p in scene.horse(m, lod=0, size=256)}; f = q['WH_Feather']; bod = {k: q[k] for k in BODY}; bod.update({p['k']: p for p in rider}); back = np.linalg.inv(m['spine_006']); hits = {}
    for k, b in bod.items():
        at = np.concatenate([check.through(f['P'], f['I'], b['P'], b['I'])[2], check.through(b['P'], b['I'], f['P'], f['I'])[2]]); z = at @ back[:3, :3].T + back[:3, 3]; a = np.abs(z[:, 0]) if len(z) else z; y = np.column_stack([a, z[:, 1:]]) if len(z) else z; far = ~((y > check.ROOT[0]) & (y < check.ROOT[1])).all(1) if len(z) else np.zeros(0, bool)
        if far.any():
            hits[k.replace('WH_', '').replace('R_', 'rider ')] = (int(far.sum()), z[far].min(0).round(2).tolist(), z[far].max(0).round(2).tolist())
    return hits


def report(name, h):
    h = {k: v for k, v in h.items() if k != 'Hair' and (v[0] > 25 or 'rider' in k)}      # a few edges at the wing root are always there
    if h:
        print(name, h, flush=True)
    return bool(h)


if __name__ == '__main__':
    num = lambda s: [float(x) for x in s.split(',')]; state = sys.argv[1]; fig = figure.Figure(); n = bad = 0
    if state == 'ground':
        want = sys.argv[3].split(',') if len(sys.argv) > 3 else ground.names(); S0 = np.linalg.inv(scene.seat_moves('saddle', 0)['seat'])
        for c, (J, M) in ground.ready(want).items():
            for i in np.linspace(0, len(M) - 1, int(sys.argv[2]) + 2).round().astype(int)[1:-1]:
                m = dict(zip(J, M[i])); n += 1; bad += report(f'{c} frame {i}:', touches(m, [dict(p, k=k) for k, p in scene.rider_parts('stand', m['seat'] @ S0).items()]))
    elif state == 'move':
        k, of = (int(x) for x in sys.argv[4].split('/')) if len(sys.argv) > 4 else (0, 1)
        for c in sys.argv[2].split(','):
            J, M, _, _, _, _ = seat.single(c); W = seat.ready([c])[c]
            for i in range(0, len(M), int(sys.argv[3]))[k::of]:
                m = dict(zip(J, M[i])); n += 1; bad += report(f'{c} {i / fly.FPS:.2f}s:', touches(m, fig.draw(W[i], m['root'], i / fly.FPS, .25, 0)))
    elif state in film.PLANS or state == 'tour':
        show = film.Show.__new__(film.Show); used = film.states(state); show.g = blend.Graph(used); rider = film.Rider(used); F = film.flight(state); k, of = (int(x) for x in sys.argv[3].split('/')) if len(sys.argv) > 3 else (0, 1)
        parts = [[float(x) for x in a.split('-')] for a in sys.argv[4].split(',')] if len(sys.argv) > 4 else [[0, 1e9]]
        for i in [i for i in range(0, len(F), int(sys.argv[2])) if any(a <= i / 60 <= b for a, b in parts)][k::of]:
            q = F[i]; m = show.animal(q); n += 1; bad += report(f"{state} {q['t']:.2f}s {q['state']} turn {q['turn']:+.2f} climb {q['climb']:+.2f}:", touches(m, fig.draw(rider.pose(q), m['root'], q['t'], film.airy(q), -9 * q['turn'])))
    else:
        frames = [int(x) for x in sys.argv[2].split(',')]; X = num(sys.argv[3]) if len(sys.argv) > 3 else (-1, -.5, 0); Y = num(sys.argv[4]) if len(sys.argv) > 4 else (-1, -.5, 0, .5, 1); g = blend.Graph((state,)); rider = film.Rider((state,)); side = lambda v: int(np.sign(v)) if abs(v) > .45 else 0
        for x in X:
            for y in Y:
                for f in frames:
                    t = f / fly.FPS; m = g.moves(g.pose(state, t, x, y)); W = rider.pose(dict(t=t, state=state, t0=0., fades=[], seats=[(state, side(x), side(y), -9., 0.)])); n += 1
                    bad += report(f'{state} turn {x:+.2f} climb {y:+.2f} frame {f}:', touches(m, fig.draw(W, m['root'], t, 1.1, -9 * x)))
    print(n, 'poses,', bad, 'with contact (mane left out)')
