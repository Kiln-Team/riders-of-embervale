"""The hide goes on along the wing: hide with its own fur at the edge, a boar's tusk as a splint along the forearm, tied on with rope, a piece of rusty iron on the hand and two fangs at the wrist."""
import numpy as np

import forge as f
from armours import peg_lib as g, t1_helpers as h
from forge import R, lerp, spline, ss


def build_wings(T, K, S, W):
    for joint, isl, a, win, seed in (('arm', 'cape-1', (-.32, .40), (0, .46, 1, 1), 3), ('forearm', 'cape1', (-.40, .62), (0, .36, 1, .86), 7), ('hand', 'nape', (-.50, .62), (0, 0, .5, .6), 11)):
        q = g.noise(seed); cut = lambda U, q=q: .96 - .20 * np.abs(q(U * 11)) - .05 * np.abs(q(U * 29 + 5)); s, p = g.lies('wing_hide_' + joint, W, joint, isl, a=a, off=.022 if joint == 'hand' else .016, hi=cut, n=(26, 8) if joint == 'forearm' else (16, 7), thick=.007, window=win, hard=False)
        # its fur: a fringe that lies back over the feathers, and shorter tufts on the hide
        u0, u1 = g.bone(W, joint); r = np.random.default_rng(seed); p = f.Part('wing_fur_' + joint, 'AR_Soft', W.on(joint), mirror=True); p.hard = False; n = {'arm': 9, 'forearm': 15, 'hand': 6}[joint]
        for row, (at, L, wd, strip) in enumerate(((.36 if joint == 'arm' else .50, .235, .125, ('fd0', 'fm1', 'fd1', 'fm3', 'fd2')), (.18, .150, .105, ('fm0', 'fd1', 'fm2', 'fl0', 'fm3')))):
            for k in range(n):
                x, l, o = (k + .5 * row + r.uniform(.2, .8)) / (n + .5 * row), r.uniform(.8, 1.2), r.uniform(.10, .55)
                if k % g.at_level(1, 1, 2, 3):
                    continue
                C, N = g.back(W, joint, lerp(u0, u1, min(x, 1)), at, L * l, out=o, n=g.at_level(4, 3, 3, 2), lift=.016 + .010 * row, rise=.018 + .012 * row); g.card(p, C, N, wd * g.at_level(1, 1, 1.5, 2.2), strip[k % 5], (.10, .30), cols=1, flip=bool(k % 2), shape=lambda t: .8 + .45 * np.sin(np.pi * np.clip(t * .85, 0, 1)))
    # the tusk, its tip off the wing at the wrist, and three lashings
    u = np.linspace(W.ELBOW + .10, W.WRIST - .02, 9); P, N = W.edge(u, .0); up = W.at('forearm')[2]; t = np.linspace(0, 1, 9)[:, None]; C = P + N * (.012 + .012 * t + .085 * t ** 4) + up * (.030 + .020 * t); p = h.horn('wing_tusk', C, .036, W.on('forearm'), 'tusk', n=20, sides=10, tip=.05, power=.62); p.mirror = True
    if not g.far():
        for k, x in enumerate((.12, .42, .70)):
            v = lerp(W.ELBOW + .10, W.WRIST - .02, x); c = np.stack([np.interp(v, u, C[:, i]) for i in range(3)]); r = .036 * (1 - x) ** .62 + .010; s = W.surf(v - .03, v + .03, -.36, .58, off=.018, n=(5, 25)); n = s.normal(.5, .38)
            for j in range(g.at_level(3, 2, 1, 1)):
                w = .5 + .30 * (j - 1); path = np.concatenate([s.at(w, np.array([0., .12, .22])), [c + N[0] * r * .98 - up * r * .3 + s.at(w, .3) - s.at(.5, .3), c + (N[0] * .5 + up * .87) * r * 1.02 + s.at(w, .3) - s.at(.5, .3)], s.at(w, np.array([.62, .80, 1.]))]); q = h.rope(f'wing_lash{k}{j}', path, .0095, W.on('forearm'), sides=6, n=16); q.mirror = True; q.hard = False
    # iron on the hand, fangs at the wrist
    s, p = g.lies('wing_iron', W, 'hand', 'iron', u=(W.WRIST + .12, W.END - .17), a=(-.30, .52), off=.032, relief=lambda x, y: .010 * np.exp(-((y - .5) / .16) ** 2), hi=lambda U: 1 - .16 * U, n=(8, 6), window=(.05, 0, .55, 1)); p.rooted = True
    if f.LOD[0] > .4:
        for x in (.08, .92):
            for y in (.2, .8):
                p.rivet(s.at(x, y), s.normal(x, y), .011, .008, 7)
    for k, (v, a, L) in enumerate(((W.WRIST - .035, -.02, .20), (W.WRIST + .055, .06, .15))):
        P, N = W.skin_at(np.array([v]), np.array([a])); e = W.edge(np.array([v]), 0.)[1][0]; along = W.at('wrist')[1]; t = np.linspace(0, 1, 5)[:, None]; p = h.horn(f'wing_fang{k}', P[0] - e * .02 + up * .012 + e * (L * t) + along * (L * .55 * t ** 2) - up * (L * .18 * t ** 2), .024 - .004 * k, W.on('wrist'), 'fang', n=10, sides=8, tip=.05); p.mirror = True
