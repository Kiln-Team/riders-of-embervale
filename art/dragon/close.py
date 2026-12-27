# SPDX-License-Identifier: MIT
"""Close pictures of the sculpt: close.py <folder> <out> <views> <step>; writes a script that cuts the needed pieces of the sculpt and draws them."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt
from rig import A
N, out, views, step = sys.argv[1:5]; c = sculpt.dragon(); r, q, Z = c.rig, c.q, c.size; h, R, s = r.h0 * Z, r.R, q['head_l'] / 1.9 * Z; G = lambda *p: h + R @ (A(p, float) * s); at = lambda n: r.at(n) * Z; O = lambda *v: A(v, float) * Z; HB = '-2 %.3f %.3f 2 %.3f %.3f' % (h[1] - 2.5, h[2] - 2.7, h[1] + 1.7, h[2] + 3.4); full = '-30 -5 -30 30 20 30'
V = dict(face=(G(2.6, .55, 3.85), G(.03, -.12, .62), 38, HB), side=(G(5.6, .25, .40), G(0, .02, .36), 37, HB), front=(G(.55, .22, 5.6), G(0, -.10, .9), 30, HB), above=(G(1.2, 4.2, 2.6), G(0, 0, .45), 29, HB), eye=(G(1.30, .26, 1.40), G(.26, .155, .69), 25, HB), mouth=(G(1.1, .25, 3.0), G(.0, -.25, 1.0), 30, HB), nose=(G(1.3, .35, 2.9), G(.03, .02, 1.55), 22, HB), jaw=(G(2.2, -.2, 1.0), G(.25, -.12, .25), 30, HB),
    neck=(G(5.6, .9, .2), G(0, -.15, -1.1), 38, full), root=(O(6.5, 5.2, 7.5), O(.3, 3.6, 2.2), 38, full), chest=(O(2.6, 1.6, 9.0), O(0, 3.0, 1.6), 38, full), back=(O(5.5, 7.4, -4.6), O(.3, 3.6, -.4), 42, full), hip=(at('thigh_L') + O(5.0, .7, .6), at('thigh_L') + O(0, -.75, -.1), 42, full), foot=(at('hind_foot_L') + O(1.9, .9, 2.4), at('hind_foot_L') + O(.05, -.55, .75), 38, full), wrist=(at('wing_hand_L') + O(.9, 1.5, 2.6), at('wing_hand_L') + O(.25, 0, 0), 40, full), tail=(at('tail_006') + O(4, 2.0, -1), at('tail_006'), 40, full), flank=(O(13, 4.6, 1), O(0, 3.3, .6), 46, full))
COL = dict(spine=(.20, .185, .16), horn=(.24, .21, .17), claw=(.10, .09, .085), tooth=(.72, .66, .52), eye=(.50, .27, .05)); W, H = os.environ.get('SIZE', '1400 933').split(); rays = os.environ.get('RAYS', '32'); sh, box = [], {}
for v in views.split(','): box.setdefault(V[v][3], []).append(v)
for i, (b, vs) in enumerate(box.items()):
    lo, hi = A(b.split(), float).reshape(2, 3)
    for k in COL: p, f = np.load(f'{N}/{k}.P.npy'), np.load(f'{N}/{k}.F.npy'); np.save(f'{N}/cut{i}_{k}.F.npy', np.ascontiguousarray(f[((p > lo + .1) & (p < hi - .1)).all(1)[f].all(1)], 'i4'))      # nothing stiff where the skin is cut away
    L = ['scene', f'mesh {N}/sc.P.npy {N}/sc.F.npy .33 .31 .285 0', f'mesh {N}/tongue.P.npy {N}/tongue.F.npy .40 .20 .18 0'] + [f'mesh {N}/{k}.P.npy {N}/cut{i}_{k}.F.npy %g %g %g 0' % x for k, x in COL.items()] + [f'cam {out}/{v}.npy {W} {H} ' + ' '.join('%.4f' % x for x in (*V[v][0], *V[v][1])) + f' {V[v][2]} clay {rays}' for v in vs]; open(f'{N}/look{i}.txt', 'w').write('\n'.join(L) + '\n'); st = float(step) * (1 if b != full else 2.4); sh.append(f'forge sculpt $N/w $N/w $N/clay.txt $N/seeds.npy $N/sc {st} {b} && forge look $N/look{i}.txt || exit 1')
open(f'{N}/close.sh', 'w').write('\n'.join(sh) + '\n')
