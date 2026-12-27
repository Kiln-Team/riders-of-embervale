# SPDX-License-Identifier: MIT
"""Her feet close up, with the toes closed in several ways, to choose between them: ridefoot.py <out> [lean]. For each way one picture from the rider's camera and one from beside and below."""
import sys
from multiprocessing import get_context
import numpy as np
import flight, ride, show

A = np.array; r = show.dragon().rig; Z = show.dragon().size; WAYS = [(32, 0), (32, 1), (50, 1), (66, 1), (80, 1), (10, 1)]        # toes curled in, how far the outer ones draw together


def one(a):
    (cu, shut), lean = a; flight.LEGS['rest'] = (*flight.LEGS['rest'][:4], cu); ride.TOES = shut; T, f, *_ = ride.LOOPS['ride_glide']; t = ride.lead_of(T); M = ride.Flight(show.dragon(), t + .2, f(lean / 60, 0), period=T).frames(t, t + .001)[:1]
    c, s = np.cos(np.radians(lean)), np.sin(np.radians(lean)); B = show.world(M, A([[c, s, 0], [-s, c, 0], [0, 0, 1.]])[None], A([[0, 400., 0]]))[0]; foot = [B[k, :, :3] @ (r.head[k] * Z) + B[k, :, 3] for k in (r.i('toe2_1_L'), r.i('toe2_1_R'))]
    far = max(foot, key=lambda p: abs(p[0])); eye = A((0, 405.5, 0)) - A((0, -np.sin(np.radians(9)), np.cos(np.radians(9)))) * 19; return B, [[*eye, *far, 16., 0, 0], [*(far + A((np.sign(far[0]) * 5, -1.5, 2.))), *far, 40., 0, 0]]


if __name__ == '__main__':
    out, lean = sys.argv[1], float(sys.argv[2]) if len(sys.argv) > 2 else -36.
    with get_context('fork').Pool(6) as p: R = p.map(one, [(w, lean) for w in WAYS], chunksize=1)
    n = 2 * len(R); np.savez(out + '.npz', **{'a.B': np.stack([b for b, _ in R for _ in (0, 1)]), 'a.level': np.zeros(n, int), 'a.heat': np.zeros(n), 'cam': A([c for _, C in R for c in C]).astype('f4'), 'sun': A((-.45, .72, .52)), 'fog': A((0, 10, 0.)), 'level.floor': A(-200.)}); print('FEET', n, 'pictures')
