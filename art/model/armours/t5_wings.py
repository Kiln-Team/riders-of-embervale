"""Winter on the wing: split steel frozen along the arm with the violet wound running through it, splinters that stand back over the feathers like a second row of them, fur where wing and body meet."""
import math

import numpy as np

import forge as f
from armours import peg_lib as g
from armours import t5_shapes as sh
from forge import R, lerp, ss


def build_wings(T, K, S, W):
    up = W.at('forearm')[2]
    for joint, isl, a, win, nu, count, L, wd in (('arm', 'underR', (-.36, .36), (0, .1, .7, .8), 6, 4, .20, .100), ('forearm', 'shellL', (-.44, .58), (0, .40, 1, 1), 10, 8, .27, .105), ('hand', 'shellR', (-.50, .60), (.3, .45, .9, 1), 5, 4, .21, .085)):
        u0, u1 = g.bone(W, joint); w = W.on(joint); s = W.surf(u0, u1, *a, off={'arm': .020, 'forearm': .028, 'hand': .040}[joint]); n = R(nu, 2); rows = np.array(g.at_level((0, .13, .27, .43, .68, 1), (0, .16, .36, .62, 1), (0, .3, 1), (0, .3, 1)), float); m = len(rows) - 1; q = np.random.default_rng(nu + 40); U, V = np.meshgrid(np.linspace(0, 1, n + 1), rows, indexing='ij'); inner = (V > 0) & (V < 1)
        if f.LOD[0] > .45:
            U = np.clip(U + q.uniform(-.30, .30, U.shape) / n * ((U > 0) & (U < 1)), 0, 1); V = V + np.where(inner, q.uniform(-.035, .035, V.shape) * (1 + 2 * V), np.where(V == 1, -q.uniform(0, .20, V.shape), 0))
        h = np.where(inner, q.uniform(.010, .026, V.shape), 0.); N = s.normal(U, V); p = f.Part('wing_ice_' + joint, 'AR_Main', w, mirror=True); p.window = win; sh.facets(p, s.at(U, V) + N * h[..., None], isl, nu, thick=.008, out=lambda G, N=N: N)
        # splinters, each from under the plate
        p = f.Part('wing_shards_' + joint, 'AR_Main', w, mirror=True); p.rooted = True; ahead, along = W.at(joint)[3], W.at(joint)[1]
        for k in range(count):
            if g.far() and k % 2:
                continue
            x = (k + .5) / count; l = L * (.78 + .44 * ((k * .618) % 1)); C, _ = g.back(W, joint, lerp(u0, u1, x), .34, .05, out=.4, n=3, lift=.022 if joint == 'hand' else .014); sh.shard(p, C[0], up, -ahead + along * (.35 + .25 * x), l, wd * (1.5 if g.far() else 1.), k + nu, lift=.16, curl=.02, high=.20)
    # the wound: violet stones at the bend, smaller ones on the elbow
    e = W.edge(np.array([W.WRIST]), 0.)[1][0]
    for joint, v, stones in (('wrist', W.WRIST, ((.55, .75, .10, .185, .032), (.10, 1., -.55, .160, .026), (.75, .55, .60, .135, .023), (-.35, .85, .45, .125, .021), (.40, .50, -.75, .100, .018))), ('elbow', W.ELBOW, ((-.35, .9, -.2, .150, .026), (.15, .8, .6, .110, .020), (-.7, .5, .4, .095, .017)))):
        s = W.surf(v - .01, v + .01, .08, .16, off=.0, n=(3, 3)); c, n = s.at(.5, .5), s.normal(.5, .5); along = W.at(joint)[1]; sh.cluster('wing_wound_' + joint, lambda K, V, j=joint: W.on(j)(K, V), c, 0, 31 if joint == 'wrist' else 47, [(e * a + n * b + along * d, L, r) for a, b, d, L, r in stones], slim=.45, mirror=True)
    # fur: a collar round the wing's root, a smaller one before the elbow
    for name, u, L, wd, n, seed in (('root', .15, .22, .125, 12, 5), ('elbow', W.ELBOW - .16, .15, .095, 9, 8)):
        q = np.random.default_rng(seed); p = f.Part('wing_fur_' + name, 'AR_Soft', W.on('arm'), mirror=True); p.hard = False; _, along, _, ahead = W.at('arm')
        for row in range(2):
            for k in range(n):
                if k % g.at_level(1, 1, 2, 3):
                    continue
                a = lerp(-.50, .85, (k + .5 * row) / (n - .5)); t = np.linspace(0, 1, g.at_level(4, 3, 3, 2)); l = L * q.uniform(.8, 1.2) * (1 - .25 * row); us = u + .035 * row + l * t * .92; P, N = W.skin_at(us, 0 * t + a); back = np.clip(a, 0, 1) * .10 * t ** 1.5; C = P + N * (.030 + .016 * row + .016 * np.sin(t * np.pi * .8) + .012 * t ** 2)[:, None] - ahead * back[:, None]; g.card(p, C, N, wd * g.at_level(1, 1, 1.5, 2.2) * q.uniform(.85, 1.15), f'fur{(k + row) % 4}', sh.FU, cols=2, bow=.14, flip=bool(k % 2), shape=lambda t: (.75 + .40 * np.sin(np.pi * np.clip(t * .95, 0, 1))) * (1 - .4 * t ** 3))
