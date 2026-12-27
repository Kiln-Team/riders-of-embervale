# SPDX-License-Identifier: MIT
"""The dragon at rest in plain clay, close: rest.py <work> <out> [view,view,...]; writes the clay, the stiff parts and the list for `forge look`."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt
from rig import A

work, out = sys.argv[1:3]; W = f'{work}/rest'; os.makedirs(W, exist_ok=True); c = sculpt.dragon(); q, r, Z = c.q, c.rig, c.size; c.write(f'{W}/clay.txt'); c.tongue.size = Z; c.tongue.write(f'{W}/tongue.txt'); COL = dict(spine=(.20, .185, .16), horn=(.24, .21, .17), claw=(.10, .09, .085), tooth=(.72, .66, .52), eye=(.50, .27, .05))
L = [f'pair {W}/head.P.npy {W}/head.F.npy .36 .34 .31 0', f'pair {W}/tongue.P.npy {W}/tongue.F.npy .40 .20 .18 0'] + ([] if os.environ.get('HEADONLY') else [f'pair {W}/body.P.npy {W}/body.F.npy .36 .34 .31 0'])
for kd, (P, F) in c.stiff().items(): np.save(f'{W}/{kd}.P.npy', P.astype('f4')); np.save(f'{W}/{kd}.F.npy', F.astype('i4')); L.append(f'mesh {W}/{kd}.P.npy {W}/{kd}.F.npy %g %g %g 0' % COL[kd])
h, R, s = r.h0 * Z, r.R, q['head_l'] / 1.9 * Z; G = lambda *p: h + R @ (A(p, float) * s); at = lambda n: r.at(n) * Z; O = lambda *v: A(v, float) * Z
V = dict(face=(G(2.5, .55, 3.7), G(.05, -.06, .72), 32), side=(G(5.4, .25, .55), G(0, .02, .42), 29), front=(G(.5, .20, 5.4), G(0, -.02, .9), 24), above=(G(1.2, 4.2, 2.6), G(0, 0, .45), 29), below=(G(1.8, -3.4, 3.0), G(0, -.1, .7), 28), eye=(G(1.30, .26, 1.40), G(.26, .155, .69), 25), mouth=(G(1.1, .25, 3.0), G(.0, -.25, 1.0), 30), corner=(G(1.7, -.15, .9), G(.25, -.12, .28), 30), nose=(G(1.3, .35, 2.9), G(.03, .02, 1.55), 22), back=(G(2.4, 1.3, -2.6), G(.1, .1, .1), 34),
    neck=(G(6.0, 1.0, .4), G(0, -.15, -1.1), 38), shoulder=(at('wing_arm_L') + O(3.4, 2.0, 5.2), at('wing_arm_L') + O(.1, -.40, -.1), 42), pit=(at('wing_arm_L') + O(3.9, -2.6, 2.9), at('wing_arm_L') + O(.2, -.6, 0), 44), chest=(O(1.6, 2.2, 9.4), O(0, 2.9, 1.3), 38), top=(O(3.6, 8.0, -3.6), O(.3, 3.6, .2), 42), hip=(at('thigh_L') + O(4.8, .7, .6), at('thigh_L') + O(0, -.75, -.1), 42), hipb=(at('thigh_L') + O(2.4, .5, -5.4), at('thigh_L') + O(-.2, -.9, -.2), 38),
    foot=(at('hind_foot_L') + O(1.9, .9, 2.4), at('hind_foot_L') + O(.05, -.55, .75), 38), wrist=(at('wing_hand_L') + O(.9, 1.3, 2.5), at('wing_hand_L') + O(.25, 0, 0), 40), elbow=(at('wing_forearm_L') + O(.6, 2.6, 2.8), at('wing_forearm_L') + O(.1, 0, 0), 46), whole=(O(15, 6, 14), O(1.5, 3.2, -1.0), 44), flank=(O(15, 3.6, -.6), O(0, 3.0, -.6), 60))
SV = (sys.argv[3] if len(sys.argv) > 3 else 'face,side,front,above,eye,mouth').split(','); w, hh = os.environ.get('SIZE', '900 640').split(); rays = os.environ.get('RAYS', '24')
L = ['scene'] + L + [f'cam {out}/{k}.npy {w} {hh} ' + ' '.join('%.4f' % x for x in (*V[k][0], *V[k][1])) + f' {V[k][2]} clay {rays}' for k in SV]; open(f'{W}/look.txt', 'w').write('\n'.join(L) + '\n'); a = G(0, 0, -.45)
open(f'{W}/box.sh', 'w').write(f'HEADBOX="-0.1 {h[1]-1.7:.3f} {a[2]:.3f} 1.6 {h[1]+1.6:.3f} {h[2]+3.4:.3f}"\nBODYBOX="-0.1 -0.5 -15 18 10 {a[2]+.02:.3f}"\nVIEWS="{" ".join(SV)}"\n'); np.savez(f'{W}/rig.npz', names=r.names, parent=r.parent, head=A(r.head) * Z, tip=A(r.tip) * Z, up=r.up); print('STROKES', len(c.s), 'JOINTS', len(r.names), 'HEAD', h.round(3), 'TIP', r.tip[r.i('wing_finger1_4_L')].round(2) * Z, 'TAIL', r.tip[r.i('tail_016')].round(2) * Z)
