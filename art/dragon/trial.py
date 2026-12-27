# SPDX-License-Identifier: MIT
"""One build of her in the poses of the trial: BODY=<|a|b> trial.py <scene.npz>. Hunter's camera, standing from the front, from the side, straight from the front with the whole width, level flight from the side, from below and from the front, the crouch."""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show, stances, sculpt, wing
from ground import claw
from rig import A, nose_up, turn
c = show.dragon(); r, q, Z = c.rig, c.q, c.size; K = os.environ.get('BODY', 'b'); TMP = sys.argv[1] + '.pose.npz'
def at(M, up=0.): B = M[:, :3].copy(); B[..., 3] *= Z; B[:, 1, 3] += up; return B
def standing():
    if not K: return wing.follow(c, q, stances.stand(r, q), slack=.50)
    s = r.sink; o = dict(a=(4.00, 2.25, 1.30, .46, -1.45), b=(4.85, 2.35, 1.35, .50, -1.13))[K]
    M = stances.build(r, q, 5, (0, .22 - s + o[4], .05), neck=[-2, 8, 16, 18, 13, 4, -6, -12, -13, -11, -7, -4], head=-11, tail=[-19, -21, -20, -16, -10, -2, 5, 10, 13, 13, 11, 8, 4, 0, -4, -6], tail_yaw=-2.2, jaw=3, feet=((o[3], 0, -.15), (o[3], 0, .55)), wrists=((o[0], .26, o[1]), (o[0], .26, o[2])), tops=(None, (1, .14, .32)), elbow=(.7, 2.2, -.25), fans=((4, 1.3), (4, 1.3)), knee=(.55, .1, 1.), extra={'wing_root_L': turn((0, 0, 1), 22.), 'wing_root_R': turn((0, 0, 1), -22.)}); [claw(r, M, x, (.30 * s_, -.17, .94)) for x, s_ in (('L', 1), ('R', -1))]; return wing.follow(c, q, M, slack=.50)
if K:
    import stand, end; end.HUNTER[:] = (3.35, .55, 19.8)
    P = stand.put(20.1, TMP, nose=-9., at_=(.45, 3.0, 6.8), elbow={1: (1., 1.6, -.2), -1: (1.3, 1.7, -.4)}, fan={1: (12., 1.7), -1: (14., 1.8)}, neck=(40, 38, 24, 4, -20, -42, -52, -46, -30, -12, 0, 4), jaw=18., wrist={1: (5.2, 0, 7.2), -1: (4.6, 0, 9.4)}, head=(.6, 1.6, 13.3), feet={1: (2.0, 5.2), -1: (-.4, 4.2)}, look=(7., 0, 4.)); os.remove(TMP)
else: P = np.load('out/dragon/end/pose-stand-20.1-b.npz')['M'][0, :, :3].astype(float)
at_ = lambda B, n: B[r.i(n), :, :3] @ (A(r.at(n)) * Z) + B[r.i(n), :, 3]
S, G = at(standing()), at(wing.follow(c, q, stances.glide(r, q), billow=.06), 14.); V = [(P, (3.35, .53, 19.84, .62, 1.75, 13.6, 91.5, 0)), (S, (5., 3., 20., 0, 3.2, 1., 46, 0)), (S, (24, 4.2, 1.5, 0, 3.4, 1.5, 52, 0)), (S, (0, 3.2, 27., 0, 3.4, 0, 44, 0)), (G, (24, 17.2, 2., 0, 17., .5, 50, 0)), (G, (7, 1., 9., 0, 17.5, -1, 84, 0)), (G, (0, 17.5, 42., 0, 18., 0, 60, 0)), (P, (-7.5, 3.2, 17.5, .3, 2.4, 7.2, 58, 0))]; V = [(S, tuple(np.r_[at_(S, 'wing_arm_L') + o, at_(S, 'wing_arm_L') + (.0, -.1, .2), 40, 0])) for o in ((2.0, 1.6, 6.), (1.5, 6., 1.5))] + [(S, (4.5, .6, 11., .2, 2.3, 2., 40, 0)), (S, tuple(np.r_[at_(S, 'wing_root_L') + (1.2, 3.4, 4.2), at_(S, 'wing_root_L') + (.2, 0, .9), 40, 0]))] if os.environ.get('CLOSE') else V; n = len(V)
np.savez(sys.argv[1], **{'a.B': np.stack([v[0] for v in V]), 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'cam': A([v[1] for v in V], 'f4'), 'sun': A((.55, .62, .55)), 'level.floor': A(0.)})
w = lambda B, n: B[r.i(n), :, :3] @ (r.tip[r.i(n)] * Z) + B[r.i(n), :, 3]; e = lambda n: w(S, n).round(2)
print(K or 'lean', 'elbows', e('wing_arm_L'), e('wing_arm_R'), 'hands', e('wing_forearm_L'), e('wing_forearm_R'), 'apart', round(float(w(S, 'wing_forearm_L')[0] - w(S, 'wing_forearm_R')[0]), 2), 'back', e('spine_004'), 'wing tips in the air', np.ptp([w(G, f'wing_finger{i}_4_{x}')[0] for i in (1, 2, 3, 4) for x in 'LR']).round(1), 'm apart')
