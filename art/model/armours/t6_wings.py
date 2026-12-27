"""The serpent has wings of its own: its golden rings run along the wing's edge from the red of the morning at the shoulder to the blue of the night at the tip, and its short feathers lie in rows behind them."""
import numpy as np

import forge as f
from armours import peg_lib as g
from armours.t6_helpers import Bits, Path, at_level, card, many, ring, stud, unit
from forge import R, lerp, ss


FULL, FLAT = ((1, 0), (1, .45), (.80, .45), (.80, .80), (.56, 1.)), ((1, 0), (1, .45), (.56, 1.))          # the stones' settings; at the second level without their small step


def build_wings(T, K, S, W):
    total = W.END - .22
    for joint, r0, r1, pitch in (('arm', .064, .060, .066), ('forearm', .064, .052, .064), ('hand', .050, .028, .058)):
        u0, u1 = g.bone(W, joint, .055); w = W.on(joint); us = np.linspace(u0, u1, 7); r = lerp(r0, r1, np.linspace(0, 1, 7)); P, N = W.edge(us, 0.); up = W.at(joint)[2]; out = unit(N + up * .55); C = P - N * (r * .30)[:, None] + up * (r * .15)[:, None]; A = Path([(c, o, q) for c, o, q in zip(C, out, r)]); n = many(A.len / pitch, 2); L = A.len / n; j = Bits('wing_studs_' + joint, 'AR_Main', mirror=True, w=w); j.hard = False
        for k in range(n):
            d = k * L; q = lerp(u0, u1, (k + .5) / n) / total; ring(f'wing_ring_{joint}{k}', A, d, L, f'ring{int(np.clip((1 - q) * 6 + (k % 3 - 1) * .4, 0, 5.99))}', w, 118, mirror=True)
            c_, t, u, s, rr = A.frame(d + L * .55); f.LOD[0] > .2 and stud(j, c_ + u * rr * 1.16, u, -t, (.90 if k % 2 else 1.05) * rr, L * 1.02, rr * .26, 'scute_c' if q < .28 and k % 2 == 0 else 'scute_a' if k % 2 else 'scute_b', steps=at_level(FULL, FLAT, FULL, FULL))
        # the rows: long ones first, then the short ones over their quills
        for row, (a, L_, wd, count, tones) in enumerate(((.42, .30, .105, {'arm': 6, 'forearm': 11, 'hand': 5}[joint], (('turq', 'coral'), ('turq', 'jade'), ('night', 'jade'))), (.22, .175, .080, {'arm': 7, 'forearm': 12, 'hand': 6}[joint], (('gold', 'gold'), ('coral', 'gold'), ('turq', 'gold'))))):
            if g.far():          # one row of broad ones, closed, for the two
                if row:
                    continue
                a = .28
            p = Bits(f'wing_row_{joint}{row}', 'AR_Soft', mirror=True, w=w); p.hard = False; tone = tones[('arm', 'forearm', 'hand').index(joint)]; m = many(count * (2.6 if g.far() else 1), 2)
            for k in range(m):
                x = (k + .5) / m; l = L_ * (.92 + .16 * ((k * .618) % 1)) * (.85 if joint == 'hand' else 1); C, N = g.back(W, joint, lerp(u0, u1, x), a, l, out=lerp(.15, .55, lerp(u0, u1, x) / total), n=R(5, 2) + 1, lift=.020 + .012 * row, rise=.014 + .010 * row); card(p, 'short_' + tone[k % 2], C, N, wd, cup=.16)
    if f.LOD[0] > .2:          # a golden eye on each joint
        for joint, r in (('elbow', .070), ('wrist', .078)):
            c, n, p = g.cap('wing_eye_' + joint, W, joint, [(r, -.018), (r, .010), (r * .84, .022), (r * .70, .016), (r * .56, .030)], 'gem_gold', off=.046, a=.06, seg=16, uvscale=.034); p.lathe(c, n, [(r * .54, .020), (r * .46, .040), (r * .26, .052), (0, .056)], 12, 'gem_jade', uvscale=.034)
