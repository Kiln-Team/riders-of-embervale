"""The pegasus's wings: a white wing betrays a thief, so it has been dyed into a magpie's (the picture: l3_paint.py). Black leather along the arm, throwing knives where the small feathers lie, and underneath, where only those look who are below it, the thief's collection on crimson."""
import math

import numpy as np

import forge as f
from armours.l3_cloak import dag
from armours.l3_head import knife
from armours.l3_lib import *


# Fixed places in the picture. W measures the wing of the level that is being built, a few millimetres different each time, and the whole picture would be laid out differently for every level.
SIZE = dict(upper=(.64, .21), fore=(1.00, .225), hand=(.45, .15), under=(.89, .134), blade=(.79, .046))


def spread(p, P, isl, N, size, **say):
    """A sheet that fills exactly this much of the picture."""
    a, b = [np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=x), axis=-1).mean(1 - x))] for x in (0, 1)]; p_ = np.stack(np.meshgrid(a / a[-1] * size[0], b / b[-1] * size[1], indexing='ij'), -1); sheet(p, P, isl, N, uv=p_, size=say.pop('room', size), **say)


def build(T, K, S, W):
    bones = (('upper', .20, W.ELBOW - .10, 'arm'), ('fore', W.ELBOW + .08, W.WRIST - .08, 'forearm'), ('hand', W.WRIST + .08, W.END - .05, 'hand'))
    for name, u0, u1, joint in bones:
        front, back = (-.17, .28) if name == 'upper' else (-.22, .36); s = W.surf(u0, u1, front, back, off=.016); w = W.on(joint); n, m = segs(34, 13, 9, 4), segs(16, 6, 4, 3); u, v = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, m + 1), indexing='ij'); L = u1 - u0; edge = lambda u: .24 * (ss(.55, 1, u) if name == 'upper' else ss(.30, 0, u) if name == 'fore' else 0 * u); cut_ = 1 - .20 * dag(u * L, .105, .8); v = edge(u) + (1 - edge(u)) * v; P, N = s.at(u, v * cut_), s.normal(u, v * cut_); p = Piece('wing_' + name, 'AR_Main', w, mirror=True); p.hard = False; spread(p, P, 'wing_' + name, N, SIZE[name], kind='sleeve'); a = np.linspace(0, 1, 60)
        if FAR():
            continue
        for q in () if MID() else (0., 1.):
            p.tube(f.resample(s.at(0 * a + q, edge(q) + (1 - edge(q)) * a, .004), R(18, 6)), .0065, sides=5, island='piping')
        # in front, where the folded forearm comes to lie, the sleeve makes room (edge); knives in a row, handles at the leading edge, points towards the flight feathers
        c = {'upper': 4, 'fore': 7, 'hand': 3}[name]; k_ = Bits('wing_knives_' + name, 'AR_Fine', w, mirror=True, rooted=True); b = Bits('wing_loops_' + name, 'AR_Main', w, mirror=True, rooted=True); b.hard = False
        for i in range(c):
            x = (i + .5) / c; o, o2 = s.at(x, .36, .012), s.at(x, .92, .016); n0 = s.normal(x, .5); d = unit(o2 - o); along = unit(s.at(min(x + .02, 1), .5) - s.at(max(x - .02, 0), .5)); d = unit(d + along * .28); knife(k_, o, d, unit(np.cross(d, n0)), .175 if name != 'hand' else .150, w=.030, handle=True, flat=True); f.LOD[0] > .9 and b.strap(np.stack([o + d * .030 - along * .030 - n0 * .010, o + d * .030 - along * .014 + n0 * .006, o + d * .030 + along * .014 + n0 * .006, o + d * .030 + along * .030 - n0 * .010]), np.repeat(n0[None], 4, 0), .020, .003, 'strap_small', vsize=.026)
        # below: crimson, and what belongs to other people pinned on it
        s = W.surf(u0 + .02, u1 - .02, -.58, -.16, off=.010); u, v = np.meshgrid(np.linspace(0, 1, segs(24, 8, 5, 3) + 1), np.linspace(0, 1, segs(8, 3, 2, 1) + 1), indexing='ij'); p = Piece('wing_in_' + name, 'AR_Main', w, mirror=True); p.hard = False; spread(p, s.at(u, v), 'wing_in', s.normal(u, v), (SIZE['under'][0] * (u1 - u0) / (W.WRIST - W.ELBOW - .16), SIZE['under'][1]), room=SIZE['under'], kind='velvet'); g = Bits('wing_loot_' + name, 'AR_Fine', w, mirror=True, rooted=True); c = 0 if MID() else many({'upper': 6, 'fore': 10, 'hand': 5}[name], 2, (1, .6, 0, 0))
        for i in range(c):
            x, y = (i + .5) / c, (.32, .68)[i % 2]; o, n0 = s.at(x, y, .003), s.normal(x, y); e = unit(np.cross(n0, Y)); r = (.030, .022, .026)[i % 3]
            if i % 3 == 0:
                g.lathe(o, n0, [(r, 0), (r, .005), (r * .8, .008), (r * .7, .005), (0, .007)], seg=14, island='rose', kind='gold')
            elif i % 3 == 1:
                torus(g, o + n0 * .004, n0, r, .0045, 'gold_rod', seg=12, sides=5); g.lathe(o + e * r + n0 * .004, e, [(.010, 0), (.008, .008), (0, .011)], seg=7, island='ruby', kind='gem')
            else:
                torus(g, o + n0 * .004 + e * .03, n0, .016, .0045, 'gold_rod', seg=10, sides=5); g.tube(np.stack([o + n0 * .004 + e * .014, o + n0 * .004 - e * .05]), .0045, sides=4, island='gold_rod'); g.tube(np.stack([o + n0 * .004 - e * .046, o + n0 * .004 - e * .046 + np.cross(n0, e) * .018]), .0045, sides=4, island='gold_rod')
    if FAR():
        return
    # a cap of blued steel on each joint, cut like a bird's round eye: ring, ring, and a green glass in the wrist's
    for joint, u in (('elbow', W.ELBOW), ('wrist', W.WRIST)):
        s = W.surf(u - .01, u + .01, .10, .14, off=.024); q, n0 = s.at(.5, .5), s.normal(.5, .5); p = Piece('wing_cap_' + joint, 'AR_Fine', W.on(joint), mirror=True); p.rooted = True; p.lathe(q, n0, [(.080, -.012), (.078, .006), (.062, .020), (.052, .017), (.040, .028), (.026, .026)], seg=20, island='cap', kind='steel'); p.lathe(q, n0, [(.026, .022), (.022, .032), (.012, .038), (0, .040)], seg=12, island='eye' if joint == 'wrist' else 'ruby', kind='gem')
    # the three outermost primaries have edges
    for i in (8, 9, 10):
        q = W.feather(i); j = f'primary{i:02d}'; a = np.linspace(.06, .50, 12); k = Bits(f'wing_blade_{i}', 'AR_Fine', W.on(j), mirror=True, rooted=True); C = q['root'] + q['along'] * (a * q['length'])[:, None] + q['up'] * .012 + q['forward'] * .012; blade(k, C, q['forward'], .026, 'wing_blade', shape=curve([0, .1, .6, .9, 1], [.3, .9, 1, .5, .05]), ridge=.3, n=10, kind='knife', size=SIZE['blade'])
