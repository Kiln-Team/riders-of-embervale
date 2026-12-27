# SPDX-License-Identifier: MIT
"""Who moves when in a turn, in numbers: rideorder.py <clips> <flight> [from] [to] [every]. Degrees to the right, all against her own hips: where the head looks, the line from wrist to wrist, the outer and inner wing's reach, the tail; and how fast each goes at its fastest."""
import sys
import numpy as np
import ride, show, rideplay as RP
from flight import FPS

A = np.array; r = show.dragon().rig; Z = show.dragon().size


def places(M):
    P = lambda n: np.einsum('tab,b->ta', M[:, r.i(n), :3, :3], r.head[r.i(n)]) + M[:, r.i(n), :3, 3]; return P


if __name__ == '__main__':
    W, F, *a = sys.argv[1:]; a = [float(x) for x in a] + [0, 99, .1][len(a):]; f = RP.FLIGHTS[F]; n = int(f['T'] * FPS) + 1; t = np.arange(n) / FPS; S = RP.states(f['S']); asked, lean = RP.leans(f, t); turn, ridden, look = ride.numbers(asked, lean, 1 / FPS)
    Q, X, w = RP.played(W, S, turn, np.clip(RP.keys(t, f['G']) / 40., -2, 1.2), n); M = RP.matrices(RP.layers(Q, ridden, look, turn), X); P = places(M); d = lambda v, s=1.: np.degrees(np.arctan2(-v[:, 0] * s, v[:, 2] * s)); hd = M[:, r.i('head'), :3, :3] @ (A((0, 0, 1.)))
    L, R = P('wing_hand_L'), P('wing_hand_R'); tl, tr = P('wing_finger1_4_L'), P('wing_finger1_4_R'); root = P('spine_004'); line = lambda a, b: np.degrees(np.arctan2(a[:, 1] - b[:, 1], a[:, 0] - b[:, 0])); reach = lambda p: np.linalg.norm(p - root, axis=1) * Z; tail = P('tail_016') - P('tail_001'); mid = P('tail_006') - P('tail_001')
    c = dict(asked=asked, lean=lean, head=d(hd), wrists=line(L, R), tips=line(tl, tr), tipL=reach(tl), tipR=reach(tr), tail6=-d(mid, -1.), tailend=-d(tail, -1.)); print('second ' + ' '.join(f'{k:>8s}' for k in c))
    for i in range(n):
        if a[0] <= t[i] <= a[1] and i % max(1, round(a[2] * FPS)) == 0: print(f'{t[i]:6.2f} ' + ' '.join(f'{v[i]:8.1f}' for v in c.values()))
    print('fastest a second:', {k: round(float(np.abs(np.gradient(v, 1 / FPS)).max()), 0) for k, v in c.items()})
