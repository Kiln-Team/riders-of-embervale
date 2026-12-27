# SPDX-License-Identifier: MIT
"""A flight as a rider flies it, for a film: ridefly.py <folder of ride clips> <folder of the rider's clips> <out without .npz> <flight> [views] [every n-th]. Her clips by the graph's rules (rideplay.py), the rider kneeling on her neck in clips of their own, crags and mist below (film.py), the mod's camera behind.
The rider is a figure of round limbs, a man's size, not the player's model."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, ride, rideplay as RP, seat as sits, show
from film import Land, fbm
from flight import FPS, sm, keys
from ridershow import LIMBS, round_limb
from rig import A

r = show.dragon().rig; Z = show.dragon().size; MIST = 44.
# which of the rider's clips belongs to which of hers, and how long it takes to come in
HIS = dict(ride_glide=('dragon_sit', .5), ride_beat=('dragon_sit', .5), ride_flap=('dragon_lift', .15), ride_drive=('dragon_low', .4), ride_surge=('dragon_go', .15), ride_tuck=('dragon_low', .5), ride_dive=('dragon_low', .5), ride_fold=('dragon_low', .5), ride_plunge=('dragon_low', .5), ride_unfold=('dragon_pull', .15), ride_burst=('dragon_pull', .15),
           ride_roll_right=('dragon_over_right', .12), ride_roll_left=('dragon_over_left', .12), ride_whip_right=('dragon_lean_right', .35), ride_whip_left=('dragon_lean_left', .35), ride_brake=('dragon_brake', .15), ride_hover=('dragon_sit', .5), ride_tip=('dragon_go', .15))


def rider(D, S, n, turns=()):
    """-> the rider's joints over time in the seat's own frame. turns: (from, to, clip): there they lean, whatever loop she is in"""
    C, L = {}, []; E = [(s, *HIS[RP.of(m)]) for m, s in S if not any(a <= s < b for a, b, _ in turns)] + [(a, h, .4) for a, _, h in turns] + [(b, HIS[RP.of([m for m, s in S if s <= b][-1])][0], .5) for _, b, _ in turns]
    for s, h, f in sorted(E):
        if not L or L[-1][0] != h: L.append((h, s, f))
    def at(h, u):
        if h not in C: q = np.load(f'{D}/{h}.npz'); C[h] = (q['W'].astype(float)[:, :, :3, 3] + sits.ORIGIN) / sits.HER, bool(q['loop'])
        w, lo = C[h]; k = u * FPS; k = k % (len(w) - 1) if lo else min(k, len(w) - 1); i = min(int(k), len(w) - 2); return w[i] + (w[i + 1] - w[i]) * (k - i)
    P = []
    for i in range(n):
        t = i / FPS; p = None
        for h, s, f in L:
            if s <= t + 1e-9: q = at(h, t - s); p = q if p is None else p + (q - p) * RP.soft(min(1., (t - s) / f))
        P.append(p)
    return np.stack(P)


def lap(M):
    """The spikes under the rider, laid down as the game's layer does it; M: joints rest -> posed, before she is turned into the world"""
    rq, rx = clips.ridden(); q = rq[0].astype(float); x, y, z, w = np.moveaxis(q, -1, 0); R = np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(-1, 3, 3); G = r.rest().copy(); G[:, :3, 3] *= Z; Gi = np.linalg.inv(G)
    for n in clips.RIDDEN: j = r.i(n); L = np.eye(4); L[:3, :3] = R[j]; L[:3, 3] = rx[0][j]; L[:3, :3] *= clips.SMALLER.get(n, 1.); T = M[:, r.parent[j]].copy(); T = np.concatenate([T[:, :3], np.tile(A((0, 0, 0, 1.)), (len(M), 1, 1))], 1); T[:, :3, 3] *= Z; T = T @ G[r.parent[j]] @ L @ Gi[j]; T[:, :3, 3] /= Z; M[:, j] = T[:, :M.shape[2]]
    return M


def seat(B):
    """where the rider sits: place and axes (to the right, up, ahead) in the world"""
    k = r.i(clips.SEAT['joint']); ax = B[:, k, :, :3] @ r.rest()[k][:3, :3]; o = np.einsum('tab,b->ta', B[:, k, :, :3], r.head[k] * Z) + B[:, k, :, 3]; f, u = ax[:, :, 0], ax[:, :, 1]; f = f / np.linalg.norm(f, axis=1)[:, None]; u = u / np.linalg.norm(u, axis=1)[:, None]; rt = np.cross(f, u); o = o + f * clips.SEAT['at'][0] + u * clips.SEAT['at'][1]; c, s = np.cos(np.radians(clips.SEAT['pitch'])), np.sin(np.radians(clips.SEAT['pitch'])); f, u = f * c + u * s, u * c - f * s; return o, np.stack([rt, u, f], 2)


def figure(P):
    parts = [round_limb(P[:, a], P[:, b], ra / sits.HER, rb / sits.HER) for a, b, ra, rb in LIMBS]; c = 0; F = []
    for p, q in parts: F.append(q + c); c += p.shape[1]
    return np.concatenate([p for p, _ in parts], 1), np.concatenate(F)


# ---- the flights: as RP.FLIGHTS; low: how high over the ground the lowest place of the way lies
RP.FLIGHTS['owner'] = dict(T=37., low=88., S=[('ride_glide', 0), ('ride_whip_right', 6.3), ('ride_glide', 7.3), ('ride_surge', 10.4), ('ride_drive', 12.0), ('ride_tuck', 16.6), ('ride_dive', 17.7), ('ride_unfold', 20.6), ('ride_glide', 22.1), ('ride_flap', 23.6), ('ride_glide', 25.8), ('ride_roll_right', 26.8), ('ride_glide', 28.4), ('ride_brake', 29.9), ('ride_hover', 31.9)],
    V=[(0, 27), (10.6, 26), (12.0, 38), (16.4, 33), (17.4, 38), (20.6, 55), (23.4, 41), (29.9, 33), (31.7, 2), (37., 1.)], G=[(0, -1), (5.8, -1), (6.6, -4), (9.8, 0), (11.2, 16), (13., 33), (16.2, 33), (18.3, -56), (20.7, -58), (22.6, 9), (24.6, 5), (26., -2), (29.8, 0), (31.6, 4), (33, 0)],
    B=[(0, 0), (1.4, 0), (2.4, -36), (5.4, -36), (6.3, -30), (7.25, 60), (9.2, 60), (10.3, 0), (13.2, 0), (14.4, 14), (16.6, 10), (17.6, 0), (22.2, 0), (23.4, -20), (25.4, -16), (26.6, 0)], up=[(0, 0), (23.9, 0), (24.4, 6), (25.2, 0)])


# every answer once, forty seconds. says: the words for the film, from second to second
RP.FLIGHTS['all'] = dict(T=39.5, low=92., S=[('ride_glide', 0), ('ride_flap', 1.4), ('ride_beat', 3.0), ('ride_surge', 5.65), ('ride_drive', 7.25), ('ride_tuck', 11.45), ('ride_dive', 12.4), ('ride_fold', 13.6), ('ride_plunge', 14.5), ('ride_burst', 16.0), ('ride_glide', 17.6), ('ride_whip_right', 20.4), ('ride_glide', 21.2), ('ride_tuck', 23.6), ('ride_dive', 24.6), ('ride_unfold', 25.5), ('ride_glide', 27.0), ('ride_roll_right', 27.7), ('ride_glide', 29.2), ('ride_roll_left', 29.9), ('ride_glide', 31.4), ('ride_brake', 31.9), ('ride_hover', 33.8), ('ride_tip', 35.9), ('ride_drive', 37.5)],
    V=[(0, 27), (5.8, 27), (7.2, 38), (11.2, 33), (12.4, 38), (16.1, 60), (19., 42), (23.4, 33), (25.6, 45), (28., 36), (31.9, 32), (33.7, 2), (36.2, 1), (37.8, 26), (39.5, 32)], G=[(0, -2), (1.6, 0), (2.4, 9), (5.4, 6), (6.8, 14), (8.4, 33), (11., 33), (13., -52), (16.1, -66), (18., 10), (19.4, 3), (23.2, -2), (24.8, -44), (25.6, -46), (27.2, 8), (28.6, 0), (31.9, 0), (33.6, 4), (35.6, 0), (36.8, -6), (38.6, 8)],
    B=[(0, 0), (17.6, 0), (18.4, -30), (19.9, -30), (20.4, -24), (21.3, 60), (22.9, 60), (23.8, 0), (39.5, 0)], up=[(0, 0), (1.7, 0), (2.2, 6), (3.0, 0)], turns=[(20.4, 23.4, 'dragon_lean_right')],
    says=[(0, 1.4, 'Glide'), (1.4, 3.0, 'One stroke up (Jump)'), (3.0, 5.6, 'Easy beat'), (5.6, 7.2, 'Surge (Sprint)'), (7.2, 11.4, 'Climb'), (11.4, 13.6, 'Into the dive'), (13.6, 16.0, 'Wings shut'), (16.0, 17.8, 'Wings burst open'), (17.8, 20.4, 'Gentle turn'), (20.4, 23.4, 'Hard turn'), (23.6, 25.5, 'Short dive'), (25.5, 27.2, 'Out of it'), (27.7, 29.4, 'Roll right'), (29.9, 31.6, 'Roll left'), (31.9, 33.8, 'Brake'), (33.8, 35.9, 'Hover'), (35.9, 37.5, 'Off again'), (37.5, 39.5, 'Strong beat')])


def scene(W, D, F, views, out, st=1):
    f = RP.FLIGHTS[F]; T = f['T']; n = int(T * FPS) + 1; t = np.arange(n) / FPS; S = RP.states(f['S']); asked, lean = RP.leans(f, t); turn, ridden, look = ride.numbers(asked, lean, 1 / FPS); climb = np.clip(keys(t, f['G']) / 40., -2, 1.2); Q, X, w = RP.played(W, S, turn, climb, n); Q = RP.layers(Q, ridden, look, turn); M = RP.matrices(Q, X); M[..., :3, 3] /= Z; M = lap(M)
    way = RP.Way(T, f['V'], f['G'], lambda t: lean, S, w, f.get('up', 0.)); p = way.p / sits.HER; p = p - A((p[:, 0].mean(), p[:, 1].min() - f.get('low', 88.), p[:, 2].mean())); way.p = p; B = show.world(M, way.R, p); o, N = seat(B); P, FR = figure(np.einsum('tab,tjb->tja', N, rider(D, S, n, f.get('turns', ()))) + o[:, None]); C = RP.cameras(way, views); cam = np.concatenate([C[v] for v in views]); cam[:, 8] = .10
    m = len(views); mid = A((0, 0.)); land = Land(np.concatenate([p[:, [0, 2]], cam[:, [0, 2]]]), mid); P1, F1 = land.sheet(mid, 1500, 16.); P3, F3 = land.crags(3.9); g = np.linspace(-2600, 2600, 180); X_, Z_ = np.meshgrid(g, g, indexing='ij'); I = np.arange(180 ** 2).reshape(180, 180); deck = np.stack([X_.ravel(), MIST + 7 * fbm(X_.ravel() / 130, Z_.ravel() / 130, 3), Z_.ravel()], 1); dF = np.stack([I[:-1, :-1], I[:-1, 1:], I[1:, 1:], I[1:, :-1]], -1).reshape(-1, 4)
    k = np.arange(0, n, st); kk = np.concatenate([k + j * n for j in range(m)]); np.savez(f'{out}.npz', **{'a.B': np.concatenate([B[k]] * m), 'a.level': np.full(m * len(k), int(os.environ.get('LEVEL', 1))), 'a.heat': np.zeros(m * len(k)), 'cam': cam[kk].astype('f4'), 'sun': A(f.get('sun', (-.55, .50, .42))), 'fog': A((.0038, 17., .00034)), 'land.P': np.vstack([P1, P3]).astype('f4'), 'land.F': np.vstack([F1, F3 + len(P1)]), 'deck.P': deck.astype('f4'), 'deck.F': dF, 'soft.rider.P': np.concatenate([P[k]] * m).astype('f4'), 'soft.rider.F': FR, 'soft.rider.C': A((.30, .07, .05))})
    np.savez(f'{out}-way.npz', p=p, t=t, V=way.V, g=way.g, b=way.b); print('FILM', F, len(k), 'pictures each', views, S, 'heights', p[:, 1].min().round(), p[:, 1].max().round(), 'crags', len(land.R)); return B


if __name__ == '__main__': W, D, out, F, *a = sys.argv[1:]; scene(W, D, F, (a[0] if a else 'chase').split(','), out, int(a[1]) if len(a) > 1 else 1)
