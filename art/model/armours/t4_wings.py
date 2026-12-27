"""The dragon's own wing over the feathers: rows of scales that go from steel at the shoulder to the colours of the fire at the tip, a torn teal skin behind them, and a claw at the bend."""
import numpy as np

import forge as f
from armours import peg_lib as g
from armours.t4_lib import Many, limb, scale
from forge import R, lerp, spline, ss


def build_wings(T, K, S, W):
    r = np.random.default_rng(17); up = W.at('forearm')[2]
    for joint, count, rows, w, l, isl, heat in (('arm', 5, (.30, .02), .150, .165, None, (3, 4)), ('forearm', 9, (-.14, .52, .27, .04), .142, .180, 'hem0', (4, 6.4)), ('hand', 5, (-.14, .42, .05), .118, .155, 'hem1', (6, 7.4))):
        u0, u1 = g.bone(W, joint, .05); _, along, _, ahead = W.at(joint); d = (u1 - u0) / count
        for row, a in enumerate(rows):          # the one below, then from the hindmost to the one over the leading edge, last and on top
            p = Many(f'wing_scales_{joint}{row}', W.on(joint), mirror=True); p.rooted = True
            for k in range(count):
                x = (k + .5 * (row % 2) + .35) / (count + .2)
                if g.far() and k % 2:
                    continue
                u = lerp(u0, u1, x); P, N = W.surf(u - .01, u + .01, a - .02, a + .02, off=.010 + .007 * row + .006 * (joint == 'hand'), n=(3, 3), smooth=1), None; c, n = P.at(.5, .5), P.normal(.5, .5); go = g.unit(-ahead + along * .55); p.sit(c); scale(p, c, n, go - n * (go @ n), w * (1.9 if g.far() else 1.) * lerp(1.05, .9, x), l, f'scale{int(np.clip(round(lerp(*heat, x) + r.uniform(-.6, .6)), 3, 7))}', bow=5., tip=.016 + .006 * (a > .4), keel=.012, roll=r.uniform(-4, 4))
        if isl:          # the skin: sewn on under the scales, torn at its free edge
            L, n = (.430, R(16, 4)) if joint == 'forearm' else (.330, R(8, 3)); us = np.linspace(u0, u1, n + 1); P = np.array([g.back(W, joint, u, .50, L, out=.30, n=6, lift=.014, rise=.020)[0] for u in us])[:, [0, 1, 3, 5]]; x = np.linspace(0, 1.1 if joint == 'forearm' else .60, n + 1); m = f.Part('wing_skin_' + joint, 'AR_Soft', W.on(joint), mirror=True); m.hard = False
            m.grid(P, isl, flip=m._flip(P, np.broadcast_to(up, P.shape)), uv=np.stack(np.meshgrid(x, np.array([0, .2, .6, 1.]) * .34, indexing='ij'), -1), size=(1.1, .34))
    if g.far():
        return
    # the claw at the bend, as a dragon has one there, out of a collar of scales; the elbow has only the collar
    e = W.edge(np.array([W.WRIST]), 0.)[1][0]
    for joint, v, big in (('wrist', W.WRIST, 1.), ('elbow', W.ELBOW, 1.15)):
        s = W.surf(v - .01, v + .01, .06, .14, off=.012, n=(3, 3)); c, n = s.at(.5, .5), s.normal(.5, .5); along = W.at(joint)[1]; p = Many('wing_claw_' + joint, W.on(joint), mirror=True); p.rooted = True; p.sit(None)
        if joint == 'wrist':
            t = np.array([0, .3, .65, 1.])[:, None]; limb(p, spline(c - n * .015 + g.unit(n + e * .25) * (.135 * t) + along * (.12 * t ** 2), R(12, 4)), lambda q: .036 * (1 - q) ** .75, 'horn2', 9, (.26, .10), ring=.05)
        for k in range(6):
            a = 2 * np.pi * k / 6 + .3; o = g.unit(along * np.cos(a) + np.cross(n, along) * np.sin(a)); p.sit(None); scale(p, c + n * .014 + o * (.014 if joint == 'wrist' else -.012), g.unit(n + o * .35), o, .090 * big, .110 * big, f'scale{(6 if joint == 'wrist' else 4) + k % 2}', bow=8., tip=.008)
