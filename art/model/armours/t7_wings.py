"""The phoenix need not leave its golden wings at home: here they lie on living ones. Pleated gold along the arm with blue enamel over it, an ember at the bend, and the nine feathers with the names of the riders on the great feathers where they come out from under the small ones, the unnamed one of today on the left."""
import numpy as np

import build
import forge as f
from armours import peg_lib as g
from armours.t7_helpers import FLAME, blade, far, rosette
from forge import R, curve, lerp, ss


def build_wings(T, K, S, W):
    tri = lambda x: np.abs(2 * (x % 1) - 1)
    # pleats as on the breast: every ray a ridge that ends in a flame's tip
    for joint, isl, sectors, of, a, blue, share in (('arm', 'croup', 3, 9, (-.30, .46), 'croup_blue', 8), ('forearm', 'breast', 5, 7.5, (-.38, .78), 'breast_blue', 7), ('hand', 'croup', 3, 9, (-.50, .80), 'croup_blue', 8)):
        k = 4 if f.LOD[0] > .8 else 2; xs = np.linspace(0, 1, sectors * k + 1); g.lies('wing_gold_' + joint, W, joint, isl, a=a, off=.022 if joint == 'hand' else .016, xs=xs, n=(sectors * 2 / max(f.LOD[0], .4) if not far() else sectors * 8, 8), hi=lambda U, c=sectors: 1 - .30 * tri(U * c) ** .75, relief=lambda x, y, c=sectors: .016 * (1 - tri(x * c)) ** .8 * ss(0, .4, y) + .016 * ss(.6, 1, y) * (1 - tri(x * c)), window=(0, 0, sectors / of, 1), edges='uUV', thick=.005, lip=.010)
        if not far():
            g.lies('wing_enamel_' + joint, W, joint, blue, a=(a[0] + .10, a[0] + .62), off=.035 if joint == 'hand' else .030, xs=xs, n=(sectors * 2 / max(f.LOD[0], .4), 5), hi=lambda U, c=sectors: 1 - .30 * tri(U * c) ** .75, relief=lambda x, y, c=sectors: .012 * (1 - tri(x * c)) ** .8 * ss(0, .4, y), window=(0, 0, sectors / share, 1), edges='uUvV', thick=.004, lip=.008)
    for joint, r in (('wrist', .072), ('elbow', .056)):
        v = {'wrist': W.WRIST, 'elbow': W.ELBOW}[joint]; s = W.surf(v - .01, v + .01, .10, .16, off=.034, n=(5, 5)); p, st = f.Part('wing_rose_' + joint, 'AR_Main', W.on(joint), mirror=True), f.Part('wing_ember_' + joint, 'AR_Main', W.on(joint), mirror=True); p.rooted = st.rooted = True; rosette(p, s.at(.5, .5), s.normal(.5, .5), r, st, 12)
    # the names, one on each great feather from the second on; they bend with it (from afar the feather is too coarse for that near its tip: they end sooner). Made one by one for left and right: the drawings are not the same
    for k in range(9):
        if far() and k % 2:
            continue
        i = 10 - k; q = W.feather(i); C = W.shaft(i, np.linspace(.27, .65 if far() else .76, 14), .010); w = W.with_shaft(i); wide = .046
        for side in (1, -1):
            isl = 'newborn' if k == 3 and side > 0 else f'pin{k}'; m = np.array([side, 1., 1.]); p = f.Part(f'wing_name{k}' + 'lr'[side < 0], 'AR_Main', (lambda K, V, w=w: w(K, V)) if side > 0 else (lambda K, V, w=w: w(K, V * [-1, 1, 1])[:, [K.ix[build.swap(n)] for n in K.names]])); p.rooted = True; blade(p, C * m, np.broadcast_to(q['forward'], C.shape) * m * side, wide * (1.5 if far() else 1.), isl, ridge=.16, skew=.2, n=10, back=False, twin=True, few=2)
