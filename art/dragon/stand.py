# SPDX-License-Identifier: MIT
"""One pose of the ending for a still: stand.py <second> <out.npz>. She stands on her wrists over the queen, pressed down to leap, and looks at the hunter. Tries a pose before end.py moves into it."""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import end
from end import *


def put(s, out, at_=(1.15, 3.55, 5.9), nose=-5., turn_=0., bank=0., wrist={1: (5.6, 0., 6.6), -1: (2.3, 0., 9.0)}, elbow={1: (.55, 1.1, -.55), -1: (.55, 1.1, -.55)}, fan={1: (6., 1.2), -1: (6., 1.2)}, head=(1.0, 2.15, 11.5), look=(0., 0., 0.), neck=(16, 15, 8, -4, -16, -26, -30, -28, -22, -16, -10, -6), tail='high', tail_side=1.35, jaw=11., feet={1: (2.6, 4.7), -1: (-.6, 3.7)}, sole_=1.05):
    i = k_(s); p[i] = at_; R[i] = to_left(turn_) @ nose_up(nose) @ lean_left(-bank); pitch[i] = nose; acc[i] = 0; root = (p[i] + R[i] @ (A(r.at('neck_001')) * Z - PIVOT))[None]; head = A(head, float); up, left = hu(head); up, left = up + look[0], left + look[1]
    y_ = np.linspace(.12, 1, 12) ** .8 * left; a, yw, miss_ = stretch(root, A(neck, float)[None], y_[None], Ln, head[None], np.ones(1)); NA2[i], NY[i] = a[0], yw[0]; HU[i], HL[i], HR[i] = up, left, look[2]; TA[i] = WAYS_T[tail] if isinstance(tail, str) else tail; SY[i] = turn_ + np.cumsum(tail_side * (.35 + .09 * np.arange(16))); f.jaw[i] = jaw
    for sd in (1, -1): W_AT[sd][i] = wrist[sd][0], wrist[sd][2]; W_UP[sd][i] = wrist[sd][1]; W_ON[sd][i] = 1; W_ELBOW[sd][i] = elbow[sd]; W_FAN[sd][i] = fan[sd]
    F = {sd: (A((feet[sd][0], sole_, feet[sd][1])), unit(r.dir('hind_foot_L') * A((sd, 1, 1.))), 1., 34., 8.) for sd in (1, -1)}; M = np.repeat(pose(i, F)[None], 5, 0); U = np.repeat((R[i].T @ UP)[None], 5, 0); high = lambda P: ((P * Z - PIVOT) * U).sum(1) / Z + p[i, 1] / Z; [off_floor(r, M, high, U, sd, 1.) for sd in (1, -1)]
    M = f.skin.follow(M, {k: {u: np.repeat(v[i][None] * 0 + .02, 5, 0) for u, v in f.W[k]['fill'].items()} for k in (1, -1)}, {k: np.full(5, .55) for k in (1, -1)})[2]; B = M[:, :3].copy(); B[..., 3] *= Z; B[..., 3] -= PIVOT; B = np.einsum('ab,jbc->jac', R[i], B); B[..., 3] += p[i]; W = np.zeros((1, len(B), 4, 4), 'f4'); W[0, :, :3] = B; W[0, :, 3, 3] = 1
    np.savez_compressed(out, names=np.array(r.names), M=W, fps=60., t=np.array([s]), glow=np.zeros(1), fire=np.zeros(1), jaws=jaws(B[None])); tip = lambda n_: B[r.i(n_), :, :3] @ (r.tip[r.i(n_)] * Z) + B[r.i(n_), :, 3]; H_ = np.einsum('jab,jb->ja', B[..., :3], A(r.tip) * Z) + B[..., 3]
    print('neck misses', miss_.round(2), 'elbows', tip('wing_arm_L').round(2), tip('wing_arm_R').round(2), 'wrists', tip('wing_forearm_L').round(2), tip('wing_forearm_R').round(2), 'neck root', root[0].round(2), 'lowest', H_[:, 1].min().round(2), r.names[int(H_[:, 1].argmin())], 'highest', H_[:, 1].max().round(2), r.names[int(H_[:, 1].argmax())]); return B


if __name__ == '__main__': put(float(sys.argv[1]), sys.argv[2], **(eval(sys.argv[3]) if len(sys.argv) > 3 else {}))
