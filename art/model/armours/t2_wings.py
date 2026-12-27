"""The ram's wings: the copper of its horns goes on along the arm, sleeve over sleeve, a little shield sits on the wrist, and torn ends of its red cloth look out from under the copper."""
import numpy as np

import forge as f
from armours import peg_lib as g
from armours.t2_helpers import cloth_strip
from forge import R, lerp, ss


def build_wings(T, K, S, W):
    # sleeves as on the horns: each widens towards the next one, twelve of them on the drawing `horn` (its first is torn off), nine on `horn_end`
    for joint, isl, first, count, of, a, end in (('arm', 'horn', 1, 4, 12, (-.30, .38), (1., 1.)), ('forearm', 'horn', 5, 7, 12, (-.34, .60), (1., .94)), ('hand', 'horn_end', 3, 4, 9, (-.45, .62), (1., .50))):
        x = np.unique(np.concatenate([[k / count + 1e-6 * (k > 0), (k + .5) / count, (k + 1) / count - .004 * (k < count - 1)] for k in range(count)])); step = lambda U, V, c=count: .003 + .013 * np.clip((U * c) % 1, 0, 1) * (1 - .3 * V)
        cut = lambda U, c=count, e=end: lerp(e[0], e[1], U) * (1 - .10 * (1 - np.abs(2 * ((U * c) % 1) - 1)) ** .7) if f.LOD[0] > .45 else lerp(e[0], e[1], U) * .96
        g.lies('wing_' + joint, W, joint, isl, a=a, off=.024 if joint == 'hand' else .018, relief=step, hi=cut, xs=x, n=(count * 2, 9), window=(first / of, .12, (first + count) / of, .72))
    for joint, r in (('wrist', .098), ('elbow', .080)):
        g.cap('wing_shield_' + joint, W, joint, [(r, -.016), (r, .004), (r * .92, .012), (r * .52, .020), (r * .46, .034), (r * .26, .050), (0, .056)], 'shield', off=.026, a=.16)
    # the cloth: under the copper's back edge, over the feathers
    p = f.Part('wing_cloth', 'AR_Soft', W.on('forearm'), mirror=True); p.hard = False; u0, u1 = g.bone(W, 'forearm'); rows = [(.06, .34, 'end0', .150), (.27, .27, 'end1', .135), (.47, .33, 'ribbon1', .125), (.66, .25, 'end2', .120), (.85, .29, 'end1', .125)]
    for k, (x, L, isl, w) in enumerate(rows):
        if g.far() and k % 2:
            continue
        C, N = g.back(W, 'forearm', lerp(u0, u1, x), .30, L, out=.22 + .10 * (k % 2), n=R(7, 2) + 1, lift=.010 + .004 * (k % 2), rise=.020); cloth_strip(p, C, np.cross(np.gradient(C, axis=0), N) / np.linalg.norm(np.cross(np.gradient(C, axis=0), N), axis=1, keepdims=True), w, isl, n=4, fold=.045, phase=k * 1.7)
