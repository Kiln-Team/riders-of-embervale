# SPDX-License-Identifier: MIT
"""The rider's clips on her, for paint.sh: ridershow.py <folder of clips.py> <folder of riding.py> <scene> <step> [views] <her clips|the rider's clips> ... e.g. 'glide:3.9|dragon_sit'. Views: behind,side,front,near (all by default), over, beside, chase and others, one after the other in the scene.
The rider is a stand-in made of round limbs, 1.80 m tall beside a dragon of the game's size (so they are drawn that much bigger on her model), not the player's model. With `ridden` laid over her as in the game."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, play, seat as sits, show, standing
from flight import keys
from rig import A, nose_up, lean_left

LIMBS = [(1, 13, .145, .150), (13, 16, .160, .085), (17, 17, .115, .115), (16, 17, .06, .06)] + [x for a, b, c, d, e, f, g in ((2, 3, 4, 5, 40, 42, 44), (6, 7, 8, 9, 70, 72, 74)) for x in ((a, b, .088, .066), (b, c, .064, .048), (c, d, .050, .042), (e, f, .055, .046), (f, g, .044, .034), (g, g, .05, .05))]


def round_limb(p, q, a, b, n=10, m=6):
    """A limb with round ends for every picture -> [picture, corner, 3], quads"""
    d = q - p; L = np.linalg.norm(d, axis=1, keepdims=True); d = np.where(L > 1e-4, d / np.maximum(L, 1e-9), A((0, 1, 0.))); h = np.where(np.abs(d[:, :1]) < .8, A((1, 0, 0.)), A((0, 0, 1.))); u = np.cross(d, h); u /= np.linalg.norm(u, axis=1)[:, None]; v = np.cross(d, u); w = np.linspace(0, TAU, n + 1)[:-1]; P = []
    for k in range(2 * m): e = np.linspace(-np.pi / 2, np.pi / 2, 2 * m)[k]; c, r = (p, a) if k < m else (q, b); P.append(c[:, None] + d[:, None] * r * np.sin(e) + (u[:, None] * np.cos(w)[:, None] + v[:, None] * np.sin(w)[:, None]) * r * np.cos(e))
    return np.concatenate(P, 1), np.array([[k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i] for k in range(2 * m - 1) for i in range(n)])


TAU = 2 * np.pi
if __name__ == '__main__':
    W, D, out, st, *groups = sys.argv[1:]; st = int(st); views = groups.pop(0).split(',') if '|' not in groups[0] else ['behind', 'side', 'front', 'near']; r = show.dragon().rig; k = r.i(clips.SEAT['joint']); Z = show.dragon().size; Bs, Xs, Js, seat, F = [], [], [], [], None; clips.W_OF[0] = W; rq, rx = clips.ridden(); J = [r.i(n) for n in clips.RIDDEN]
    for g in groups:
        x, y, z_, w = np.moveaxis(rq[0].astype(float), -1, 0); R = np.stack([1 - 2 * (y * y + z_ * z_), 2 * (x * y - z_ * w), 2 * (x * z_ + y * w), 2 * (x * y + z_ * w), 1 - 2 * (x * x + z_ * z_), 2 * (y * z_ - x * w), 2 * (x * z_ - y * w), 2 * (y * z_ + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(-1, 3, 3)
        hers, his = g.split('|'); hers, _, cut = hers.partition('@'); cut = int(float(cut or 0) * 60); M, E, starts = play.played(W, hers.split(','), level=True); up, on = np.zeros(len(M)), np.zeros(len(M)); E = 0 * E if 'FLOOR' in os.environ else E      # FLOOR=20: she stands on the ground
        for n, s in starts:
            if n in clips.LEAN: a = int(s * 60); up[a:] += keys(np.arange(len(M) - a) / 60, clips.LEAN[n][2])
        for n, s in starts:                                                                    # on the ground: how the mod moves her there
            if n in standing.LINKS and 'carried' in standing.LINKS[n][3]: a = int(s * 60); b = min(len(M), a + int(standing.LINKS[n][2] * 60)); way, nose = standing.carried(n, np.arange(b - a) / 60); up[a:b] += way[:, 0]; on[a:b] += way[:, 1]; E[a:b, 0] = nose
        for n, s in starts:                                                                    # and over it while she walks, straight ahead only
            if n in ('walk', *standing.WAYS_ON): a = int(s * 60); b = min(len(M), a + int(round(standing.LINKS[n][2] * 60 if n in standing.WAYS_ON else standing.STATES[n][1] * 60))); w = standing.roams(n, np.arange(b - a + 1) / 60)[:, 1]; on[a:b] += w[:-1]; on[b:] += w[-1]
        G = r.rest().copy(); G[:, :3, 3] *= Z; Gi = np.linalg.inv(G)
        q = np.load(f'{W}/{hers.split(",")[0]}.npz'); extra = q['spines'] if 'spines' in q.files else None
        if extra is not None: import aim
        for j in J:                                                                        # the spikes under the rider, from the layer
            L = np.tile(np.eye(4), (len(M), 1, 1)); L[:, :3, :3] = R[j]; L[:, :3, 3] = rx[0][j]; nm = r.names[j]; small = clips.SMALLER.get(nm, 1.)
            if extra is not None and nm in aim.SPINES: L[:, :3, :3] = R[j] @ aim.mats(extra[np.minimum(np.arange(len(M)), len(extra) - 1), list(aim.SPINES).index(nm)])      # and what a rider's fire adds to two of them
            L[:, :3, :3] *= small; T = M[:, r.parent[j]].copy(); T = np.concatenate([T[:, :3], np.tile(A((0, 0, 0, 1.)), (len(M), 1, 1))], 1); T[:, :3, 3] *= Z; T = T @ G[r.parent[j]] @ L @ Gi[j]; T[:, :3, 3] /= Z; M[:, j] = T[:, :M.shape[2]]
        R = np.stack([nose_up(a) @ lean_left(-b) for a, b in E]); B = show.world(M, R, np.tile(show.PIVOT, (len(M), 1))); B[:, :, 1, 3] += up[:, None] + 20; B[:, :, 2, 3] += on[:, None]; B = B[cut:][:int(float(os.environ.get('LONG', 1e4)) * 60)]                                          # @seconds: that much of her beginning is left out
        # the neck bone's own axes, in the picture's space, and the rider in them (x to the right there is minus her left)
        ax = r.rest()[k][:3, :3]; ax = B[:, k, :, :3] @ ax; o = np.einsum('tab,b->ta', B[:, k, :, :3], r.head[k] * Z) + B[:, k, :, 3]; f, u = ax[:, :, 0], ax[:, :, 1]; f = f / np.linalg.norm(f, axis=1)[:, None]; u = u / np.linalg.norm(u, axis=1)[:, None]; rt = np.cross(f, u); o = o + f * clips.SEAT['at'][0] + u * clips.SEAT['at'][1]; c, s_ = np.cos(np.radians(clips.SEAT['pitch'])), np.sin(np.radians(clips.SEAT['pitch'])); f, u = f * c + u * s_, u * c - f * s_; N = np.stack([rt, u, f], 2); P = []
        for c in his.split(','):
            c, _, s = c.partition(':'); q = np.load(f'{D}/{c}.npz'); w = q['W'].astype(float)[:, :, :3, 3] + sits.ORIGIN; w = w / sits.HER; n = int(float(s) * 60) if s else len(w) - 1; i = np.arange(n); i = i % (len(w) - 1) if bool(q['loop']) else np.minimum(i, len(w) - 1); P.append(w[i])
        P = np.concatenate(P); P = P[np.minimum(np.arange(len(B)), len(P) - 1)]; P = np.einsum('tab,tjb->tja', N, P) + o[:, None]; parts = [round_limb(P[:, a], P[:, b], ra / sits.HER, rb / sits.HER) for a, b, ra, rb in LIMBS]; c = 0; F = []
        for p, q in parts: F.append(q + c); c += p.shape[1]
        F = np.concatenate(F)
        
        jet = np.load(f'{W}/{hers.split(",")[0]}.npz'); jet = jet['jet'] if 'jet' in jet.files else None
        if jet is not None:                                                                # a thin cone along the way the fire SHOULD go, from her mouth: aim.py says which way, in her own axes
            import aim
            jet = np.atleast_2d(jet)[np.minimum(np.arange(cut, cut + len(B)), len(np.atleast_2d(jet)) - 1)]; e = np.einsum('tab,tb->ta', np.stack([nose_up(a) @ lean_left(-b) for a, b in E])[cut:][:len(B)], np.stack([aim.way(*x[:2]) for x in jet])); j = r.i('mouth_fire'); at = np.einsum('tab,b->ta', B[:, j, :, :3], r.head[j] * Z) + B[:, j, :, 3]; on = jet[:, 2:] if jet.shape[1] > 2 else np.ones((len(B), 1)); q_, JF = round_limb(at + e * .4, at + e * 14, .03, .42); q_ = at[:, None] + (q_ - at[:, None]) * np.maximum(on, .001)[:, None]; Js.append(q_[::st])
        B, X, o, N = B[::st], np.concatenate([p for p, _ in parts], 1)[::st], o[::st], N[::st]; Bs.append(B); Xs.append(X); seat.append(np.concatenate([o[:, :, None], N], 2)); print('PLAYS', hers, '|', his, len(B), 'pictures')
    B, X, s = map(np.concatenate, (Bs, Xs, seat)); n = len(B); o = s[:, :, 0]; q = np.ones(max(int(18 / st), 1) * 2 + 1); q /= len(q); h = len(q) // 2; so = np.stack([np.convolve(np.pad(o[:, j], h, 'edge'), q, 'valid') for j in range(3)], 1); base = dict(**{'a.B': B, 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'sun': A((-.45, .72, .52)) if 'FLOOR' not in os.environ else A((.62, .70, .35)), 'level.floor': A(float(os.environ.get('FLOOR', -200.))), 'fog': A((0, 10, 0.)), 'soft.rider.P': X.astype('f4'), 'soft.rider.F': F, 'soft.rider.C': A((.30, .07, .05))})
    if len(Js) == len(Bs): base.update({'soft.jet.P': np.concatenate(Js).astype('f4'), 'soft.jet.F': JF, 'soft.jet.C': A((1., .30, .03))})
    if 'FLOOR' in os.environ: G_, H_ = standing.stones(); base.update({'mine.P': np.tile((G_ + (0, 20, 0)).astype('f4'), (n * len(views), 1, 1)), 'mine.F': H_})
    cams = []
    for v in views:
        e, t, fov = dict(behind=((0, 2.6, -6.2), (0, .7, 2.), 60), side=((3.6, .9, .5), (0, .3, .3), 44), front=((1.6, 1.5, 3.4), (0, .25, .2), 44), near=((-1.5, 1.9, -1.9), (0, .2, .35), 50), top=((0, 4.2, .3), (0, 0, .35), 40), wide=((5.5, 2.2, -5.5), (0, .5, 1.), 52), tight=((0, 1.7, -2.6), (0, .3, .5), 50), over=((.6, 3.6, -9.5), (0, .2, 3.), 62), left=((-3.3, 1.0, 1.9), (-.45, -.75, .05), 48), beside=((5.6, 1.5, 3.2), (0, .1, -.4), 50), chase=((1.2, 5.2, -17.), (0, -.6, 3.), 58), above=((-1.9, 3.1, .4), (-.45, -.6, .1), 50), flank=((-6.4, .9, 1.6), (-.35, -.75, .1), 46), rear=((-3.4, 3.2, -4.6), (-.4, -.35, .3), 46), aside=((11.5, .6, 3.4), (0, -1.1, 3.2), 50), quarter=((6.6, 2.2, 11.5), (0, -.9, 2.4), 48), under=((8.5, -4.6, 7.), (0, -.8, 2.6), 50), rider=((.5, 2.9, -5.2), (0, -.6, 4.), 66), whole=((22, 2., -5.), (0, -2., -5.), 52), belly=((9., -17., 1.), (0, -1.5, -4.5), 52), back=((5., 17., -13.), (0, -1., -5.), 52), corner=((13., -3., 6.), (0, -1.8, -3.5), 52))[v]
        x = lambda p: np.einsum('tab,b->ta', s[:, :, 1:], A(p)) if v in ('side', 'front', 'near', 'top', 'tight') else A((-p[0], p[1], p[2]))
        cams.append(np.c_[so + x(e), so + x(t), np.full(n, float(fov)), np.zeros(n), np.full(n, float(os.environ.get('EXPOSE', .35)))].astype('f4'))
    m = len(views); np.savez(f'{out}.npz', **{a: np.concatenate([b] * m) if a in ('a.B', 'a.level', 'a.heat', 'soft.rider.P', 'soft.jet.P') else b for a, b in base.items()}, cam=np.concatenate(cams)); print('SCENE', n, 'pictures each', views)
