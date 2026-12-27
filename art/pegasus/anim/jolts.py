# SPDX-License-Identifier: MIT
"""python3 jolts.py [first | second | tour] [blend curve]: looks for jolts in a test flight of flight_film.py: how hard wing tips, wrists, head, hooves and saddle speed up from one frame to the next, against what the same clips do on their own."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import blend
import flight_film
import fly
import link
import seat
import stand
import steer
import wing

R = fly.R; AT = {'tip L': ('wing_primary10_tip_L', wing.J['P10t'][2]), 'tip R': ('wing_primary10_tip_R', wing.X[:3, :3] @ wing.J['P10t'][2]), 'wrist L': ('wing_hand_L', wing.WRIST), 'head': ('skull', None), 'near fore': ('f_hoof_L', None), 'off hind': ('r_hoof_R', None), 'saddle': ('seat', None), 'tail': ('tail_005', None)}


def places(g, m):
    return np.array([R.at(m[j], g.rig.p[j] if p is None else p) for j, p in AT.values()])


if __name__ == '__main__':
    plan = sys.argv[1] if len(sys.argv) > 1 else 'first'; steer.CURVE = sys.argv[2] if len(sys.argv) > 2 else steer.CURVE; used = flight_film.states(plan); show = flight_film.Show.__new__(flight_film.Show); g = show.g = blend.Graph(used); F = show.F = flight_film.flight(plan); P = np.array([places(g, show.animal(q)) for q in F]); own = np.zeros(len(AT))
    if plan == 'tour':
        P[:, :, 1] += np.array([q['high'] for q in F])[:, None]    # near the ground it counts what the world sees
    a = np.linalg.norm(P[2:] - 2 * P[1:-1] + P[:-2], axis=2) * 3600; C = {n: (*x[:2], None) for n, x in fly.ready([n for s in used if s in fly.STATES for n in fly.names(s).values()]).items()}; C.update({s: (seat.single(s)[0], seat.single(s)[1], seat.single(s)[3] if s in stand.MOVES else None) for s in used if s not in fly.STATES and s not in link.LINKS})
    for n, (J, M, up) in C.items():
        Q = np.array([places(g, dict(zip(J, x))) for x in M]); Q = np.concatenate([Q, Q[1:3]]) if up is None else Q + np.array(up)[:, None, None] * np.array([0, 1, 0]); own = np.maximum(own, (np.linalg.norm(Q[2:] - 2 * Q[1:-1] + Q[:-2], axis=2) * 3600).max(0))
    for i, k in enumerate(AT):
        o = np.argsort(-a[:, i]); top = []
        for j in o:
            if all(abs(j - x) > 20 for x in top):
                top.append(j)
            if len(top) == 5:
                break
        print(f'{k:10s} hardest in the clips {own[i]:6.0f} m/s2 | in the flight', ', '.join(f'{a[j, i]:.0f} at {(j + 1) / 60:.2f}s' for j in top))
    print('states', [(q['state'], round(q['t0'], 2)) for i, q in enumerate(F) if i == 0 or q['state'] != F[i - 1]['state']])
