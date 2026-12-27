# SPDX-License-Identifier: MIT
"""The second film: film2.py <folder with clips/ and shut/> <out.npz> [shot letters]. She is played from the game's own clips: A the roar, B a ball of fire hits her and she catches herself, C the blow that kills her, D the dive as the game has it, E the same dive with the wings shut (a proposal, shut.py): same camera, same rocks, for the two halves of one picture (SHAPE=.889, a scene of their own: DE).
Every shot has a sky of its own over the same land; x to her left, y up, z the way she flies in."""
import os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, show
from film import Land, fbm, noise, un
from flight import FPS, HZ, G, keys, sm, spring
from play import played
from rig import A, nose_up, lean_left

rad, deg = np.radians, np.degrees; Y = A((0, 1., 0)); CUT = dict(L=12.5, A=6.0, R=6.0, B=4.6, C=7.4, D=7.2, E=7.2); SHAPE = float(os.environ.get('SHAPE', 16 / 9)); HIT_B, HIT_C, MIST = .95, .85, 44.
yaw = lambda h: A(((np.cos(h), 0, -np.sin(h)), (0, 1, 0), (np.sin(h), 0, np.cos(h))))


def soft(x, w=3.):
    """A camera that follows without haste and without lagging: the track goes on straight past both ends, so that it begins in full swing and has something to look ahead to."""
    m = 2 * FPS; k = np.arange(1, m + 1)[:, None]; x = np.vstack([(x[0] - (x[1] - x[0]) * k)[::-1], x, x[-1] + (x[-1] - x[-2]) * k]); t = np.arange(len(x)) / FPS; q = spring(np.repeat(x, HZ // FPS, 0), w, 1.)[::HZ // FPS]; return np.stack([np.interp(t + 1.6 / w, t, q[:, k]) for k in range(x.shape[1])], 1)[m:-m]


def middle(*Bs):
    """The middle of all of her, wing tips and tail and all, and where every joint ends."""
    c = show.dragon(); X = A(c.rig.tip) * c.size; V = np.concatenate([np.einsum('tjab,jb->tja', B[..., :3], X) + B[..., 3] for B in Bs], 1); return (V.min(1) + V.max(1)) / 2, V


def wide(eye, look, fov, V, room=1.07):
    """The lens opens in good time, and slowly, when she would not fit into the picture."""
    z = un(look - eye); a = un(np.cross(z, Y)); u = np.cross(a, z); W = V - eye[:, None]; d = np.maximum(np.einsum('tja,ta->tj', W, z), 1); need = np.maximum(np.abs(np.einsum('tja,ta->tj', W, a) / d).max(1), np.abs(np.einsum('tja,ta->tj', W, u) / d).max(1) * SHAPE) * room
    n = 36; q = np.pad(np.maximum(need, np.tan(rad(fov / 2))), 2 * n, 'edge'); q = np.array([q[i - n:i + n + 1].max() for i in range(n, len(q) - n)]); k = np.hanning(2 * n + 3)[1:-1]; return 2 * deg(np.arctan(np.convolve(q, k / k.sum(), 'valid')))


def flown(W, order, seconds, skip=0.):
    """What the game does with these clips: joints, attitude, place (the pivot's, from 0), heading; for so many seconds, the first `skip` left out."""
    M, E, starts = played(W, order); N = len(M); t = np.arange(N) / FPS; V, C, H1 = np.full(N, 26.), np.zeros(N), np.zeros(N); up = np.zeros(N); drop = None
    for i, (k, s) in enumerate(starts):
        a = int(round(s * FPS)); b = k.split('_left')[0].split('_right')[0]; z = np.load(f'{W}/{k}.npz'); x = k.endswith('_right') * 1. - k.endswith('_left') * 1.; u = t[a:] - s; kind = clips.LOOPS[b][1](x, 0) if b in clips.LOOPS else {}
        if 'way' in z.files: w = z['way']; V[a:], C[a:], H1[a:] = (np.interp(u, w[:, 0], w[:, j]) for j in (3, 4, 5))
        elif b in ('dive', 'dive_fire', 'plunge', 'plunge_fire'): V[a:], C[a:], H1[a:] = 52, -60, 0
        else: V[a:], C[a:], H1[a:] = 26, 0, x * deg(G * np.tan(rad(clips.BANK)) / 26)
        if b in clips.LEAN: up[a:] += keys(u, clips.LEAN[b][2])
        if b == 'fall_in': drop = (a, *clips.dropped(30., rows=1 / FPS))
    k = np.ones(31) / 31; V, C, H1 = (np.convolve(np.pad(v, 15, 'edge'), k, 'valid') for v in (V, C, H1)); it = lambda x: np.r_[0, np.cumsum((x[1:] + x[:-1]) / 2)] / FPS; h = it(rad(H1)); p = np.stack([it(-V * np.cos(rad(C)) * np.sin(h)), it(V * np.sin(rad(C))) + up, it(V * np.cos(rad(C)) * np.cos(h))], 1)
    if drop: a, T, H = drop; m = N - a; p[a:] = p[a] + np.c_[-T[:m, 9], T[:m, 7], T[:m, 8]]; h = h.copy(); h[a:] = h[a] + rad(np.interp(np.arange(m) / FPS, np.arange(len(H)) / HZ, H))
    R = np.stack([yaw(q) @ nose_up(e) @ lean_left(-b) for (e, b), q in zip(E, h)]); a = int(round(skip * FPS)); n = int(round(seconds * FPS)); assert N >= a + n, (N, a + n); print('PLAYS', *(f'{k} {s - skip:.2f}' for k, s in starts)); return M[a:a+n], R[a:a+n], p[a:a+n] - p[a], h[a:a+n]


def bolt(n, frm, to, hit, seed, size=1., drift=None):
    """A ball of fire that flies from one place to another and bursts there: as film.burn's puffs. to: a place for every picture; hit: when. -> puffs of every picture, lamps"""
    g = np.random.default_rng(seed); X, V, Q = np.zeros((0, 3)), np.zeros((0, 3)), np.zeros((0, 6)); out, lamps = [], []; dt = 1 / (FPS * 4); fly = .80; k1 = int(round(hit * FPS)); end = to[k1]; done = False
    for k in range(n):
        for u in range(4):
            t = (k + u / 4) / FPS; w = (t - hit + fly) / fly
            if 0 <= w < 1: m = frm * (1 - w) + end * w + Y * 7 * w * (1 - w); c = 9; X = np.vstack([X, m + g.normal(size=(c, 3)) * .22 * size]); V = np.vstack([V, un(end - frm) * 22 + g.normal(size=(c, 3)) * 2.]); Q = np.vstack([Q, np.c_[g.uniform(0, .05, c), g.uniform(.16, .46, c), g.uniform(0, 1, c), g.uniform(0, 6.3, c), g.normal(size=c) * 3, np.full(c, .9 * size)]])
            if w >= 1 and not done: done = True; c = int(210 * size); d = un(g.normal(size=(c, 3))); X = np.vstack([X, end + d * g.uniform(0, 1.2, c)[:, None]]); V = np.vstack([V, d * g.uniform(3, 21, c)[:, None] + drift]); Q = np.vstack([Q, np.c_[g.uniform(0, .10, c), g.uniform(.35, 1.25, c), g.uniform(0, 1, c), g.uniform(0, 6.3, c), g.normal(size=c) * 2, np.full(c, 1.5 * size)]])
            if len(X): X = X + dt * V; V = V * (1 - dt * 2.6) + A((0, 5., 0)) * dt; Q[:, 0] += dt; Q[:, 3] += dt * Q[:, 4]; m = Q[:, 0] < Q[:, 1]; X, V, Q = X[m], V[m], Q[m]
        a = Q[:, 0] / Q[:, 1] if len(X) else np.zeros(0); out.append(np.c_[X, Q[:, 5] * (.55 + 1.9 * np.minimum(Q[:, 0] / .7, 1) ** .6), np.clip(a, 0, 1), Q[:, 2], np.full(len(X), .8), Q[:, 3]] if len(X) else np.zeros((0, 8))); t = k / FPS; w = (t - hit + fly) / fly
        lamps.append((*(frm * (1 - w) + end * w), 26e3 * size) if 0 <= w < 1 else (*(to[k] + Y), 190e3 * size * np.exp(-(t - hit) / .16)) if 1 <= w and t < hit + 1 else (0, -500, 0, 0))
    return out, lamps


def main(D, out, which='ABC'):
    t0 = time.time(); r = show.dragon().rig; size = show.dragon().size; H0 = np.asarray(r.head) * size; S = {}; J = r.i('spine_004') if 'spine_004' in r.names else r.i('spine_003'); far = np.zeros((189, 3, 4))
    def spot(B, j=J): return np.einsum('tab,b->ta', B[:, j, :, :3], H0[j]) + B[:, j, :, 3]
    def head(B): return spot(B, r.i('head'))
    if 'A' in which:                                                                      # she comes gliding, draws breath and roars; far behind her the dark one circles
        n = int(CUT['A'] * FPS); t = np.arange(n) / FPS; M, R, p, _ = flown(f'{D}/clips', ['glide:.55', 'roar_air', 'glide:1'], CUT['A']); p = p + A((0, 205., -330)); B = show.world(M, R, p); M2, R2, p2, _ = flown(f'{D}/clips', ['glide_left:8'], CUT['A']); p2 = p2 - p2.mean(0) + p[0] + A((40., 74, -150)); b = show.world(M2, R2, p2)
        w = sm(t / 6.)[:, None]; eye = p + A((0, 0, 1.)) * (58 - 20 * w) + A((1., 0, 0)) * (-20 + 4 * w) + Y * (-4.5 - 1.5 * w); eye[:, 1] -= np.r_[p[:, 1] - 205]; look = soft(.55 * p + .45 * head(B), 6.) + Y * .8; S['A'] = dict(B=B, b=b, lb=2, cam=np.c_[eye, look, wide(eye, look, np.full(n, 47.), middle(B)[1]), np.zeros(n), np.full(n, .10)], sun=A((-.62, .40, .50)), heat=keys(t, [(.9, 0), (2.5, 4.), (4.7, 0)]))
    if 'R' in which:                                                                      # the same roar from near by: head and neck fill the picture, jaws, throat and trembling can be seen
        n = int(CUT['R'] * FPS); t = np.arange(n) / FPS; M, R, p, _ = flown(f'{D}/clips', ['glide:.55', 'roar_air', 'glide:1'], CUT['R']); p = p + A((0, 205., -330)); B = show.world(M, R, p); m = (.55 * head(B) + .45 * spot(B, r.i('neck_006'))); look = soft(m, 5.); w = sm(t / 6.)[:, None]
        eye = p + A((-9., 1.0, 19.5)) + A((1.5, -.8, -2.5)) * w; S['R'] = dict(B=B, cam=np.c_[eye, look, np.full(n, 40.), np.zeros(n), np.full(n, .10)], sun=A((-.62, .40, .50)), heat=keys(t, [(.9, 0), (2.5, 4.), (4.7, 0)]))
    if 'B' in which:                                                                      # from below a ball of fire strikes her breast; she is thrown aside, drops, throws both wings open and catches herself
        n = int(CUT['B'] * FPS); t = np.arange(n) / FPS; M, R, p, _ = flown(f'{D}/clips', [f'glide:{HIT_B}', 'hit_air', 'glide:1'], CUT['B']); p = p + A((0, 190., -60)); B = show.world(M, R, p); to = spot(B) - Y * 1.6; k = int(HIT_B * FPS); fire = bolt(n, to[k] + A((-34, -46, 58.)), to, HIT_B, 11, 1., A((0, 0, 16.)))
        w = sm((t - .2) / 4.2)[:, None]; eye = p * A((0, 0, 1)) + Y * 190 + A((-22., -9, 47.)) + A((-2, -4.5, -4.)) * w; m, V = middle(B); look = soft(.5 * p + .5 * m, 5.); S['B'] = dict(B=B, cam=np.c_[eye, look, wide(eye, look, np.full(n, 46.), V), np.zeros(n), np.full(n, .10)], sun=A((-.66, .46, .36)), heat=np.zeros(n), fire=fire)
    if 'C' in which:                                                                      # the last blow; one wing folds, she falls turning and is gone in the mist
        n = int(CUT['C'] * FPS); t = np.arange(n) / FPS; M, R, p, h = flown(f'{D}/clips', [f'glide:{HIT_C}', 'fall_in', 'fall:6'], CUT['C']); down = np.argmin(np.abs(t - 6.35)); p = p + A((40, MIST - p[down, 1], 260.)); B = show.world(M, R, p); to = spot(B) - Y * 1.6; k = int(HIT_C * FPS); fire = bolt(n, to[k] + A((-30, -40, 62.)), to, HIT_C, 23, 1.25, A((0, 0, 12.)))
        go = p[-1] - p[0]; w = sm((t - .5) / 5.)[:, None]; eye = p[0] + A((-52., -9, 62)) + A((-14, -34., 48.)) * w; m, V = middle(B); look = soft(m, 6.); S['C'] = dict(B=B, cam=np.c_[eye, look, wide(eye, look, 50 - 14 * sm((t - 2.) / 4.), V), np.zeros(n), np.full(n, .10)], sun=A((-.60, .50, -.30)), heat=np.zeros(n), fire=fire)
    if 'D' in which:                                                                      # the same dive twice: D as the game has it, E with the wings shut
        n = int(CUT['D'] * FPS); t = np.arange(n) / FPS; o = ['glide_right:1', 'dive_in_right', 'dive:1.2', 'pull_out', 'launch:1']; q = [flown(f'{D}/{W}', o, CUT['D'], skip=2.9) for W in ('clips', 'shut')]
        p = q[0][2]; h1 = q[0][3][int(3.0 * FPS)]; fw, lf = A((-np.sin(h1), 0, np.cos(h1))), A((np.cos(h1), 0, np.sin(h1))); base = A((-120, 250. - p[:, 1].min() - 170, -420)); Bs = [show.world(M, R, x + base) for M, R, x, _ in q]; m, V = middle(*Bs)
        w = sm(t / 6.5)[:, None]; look = soft(m, 7.); eye = look + fw * (52 - 4 * w) + lf * (20 - 36 * w) + Y * (16 - 12 * w); cam = np.c_[eye, look, wide(eye, look, np.full(n, 36.), V), np.zeros(n), np.full(n, .10)]
        for x, B in zip('DE', Bs): S[x] = dict(B=B, cam=cam, sun=lf * .72 + Y * .50 + fw * .30, heat=np.zeros(n))
    if 'L' in which:                                                                      # the long dive for the game: shut wings, fire, torn open
        n = int(CUT['L'] * FPS); t = np.arange(n) / FPS; M, R, p, h = flown(f'{D}/clips', ['glide_right:1', 'plunge_in_right', 'plunge:1.2', 'plunge_fire_in', 'plunge_fire:1.0', 'plunge_out_fire', 'launch:1'], CUT['L'], skip=.9); h1 = h[int(6.0 * FPS)]; fw, lf = A((-np.sin(h1), 0, np.cos(h1))), A((np.cos(h1), 0, np.sin(h1))); p = p + A((-120, 70. - p[:, 1].min(), -420)); B = show.world(M, R, p); m, V = middle(B)
        w = sm((t - 2.) / 8.)[:, None]; look = soft(m, 7.); eye = look + fw * (34 - 4 * w) + lf * (24 - 34 * w) + Y * (10 - 12 * w); eye[:, 1] = np.maximum(eye[:, 1], 47.5); S['L'] = dict(B=B, cam=np.c_[eye, look, wide(eye, look, np.full(n, 38.), V), np.zeros(n), np.full(n, .10)], sun=lf * .72 + Y * .50 + fw * .30, heat=np.zeros(n))
    k = [x for x in 'ARLBCDE' if x in S]; n = [len(S[x]['B']) for x in k]; N = sum(n); cam = np.concatenate([S[x]['cam'] for x in k]); Ba = np.concatenate([S[x]['B'] for x in k]); Bb = np.concatenate([S[x].get('b', np.zeros((m, *far.shape), 'f4')) for x, m in zip(k, n)]); lb = np.concatenate([np.full(m, S[x].get('lb', -1)) for x, m in zip(k, n)]); q = {}
    d = np.linalg.norm(head(Ba) - cam[:, :3], axis=1); la = np.where(d < 75, 0, np.where(d < 170, 1, 2)); clear = np.concatenate([spot(Ba)[:, [0, 2]], cam[:, [0, 2]]]); mid = A((0, 0.)); land = Land(clear, mid); P1, F1 = land.sheet(mid, 1500, 7.5); P3, F3 = land.crags(); g = np.linspace(-2600, 2600, 180); X, Z = np.meshgrid(g, g, indexing='ij'); I = np.arange(180 ** 2).reshape(180, 180)
    deck = np.stack([X.ravel(), MIST + 7 * fbm(X.ravel() / 130, Z.ravel() / 130, 3), Z.ravel()], 1); dF = np.stack([I[:-1, :-1], I[:-1, 1:], I[1:, 1:], I[1:, :-1]], -1).reshape(-1, 4); fires = [S[x]['fire'] if 'fire' in S[x] else ([np.zeros((0, 8))] * m, [(0, -500, 0, 0)] * m) for x, m in zip(k, n)]; F = [f for a, _ in fires for f in a]; lamp = np.stack([[l, (0, -500, 0, 0), (0, -500, 0, 0)] for _, a in fires for l in a]); FF = np.vstack(F).astype('f4')
    if len(FF): q.update({'fire.from': np.r_[0, np.cumsum([len(f) for f in F])], 'fire.at': FF[:, :3], 'fire.is': FF[:, 3:], 'lamp': lamp.astype('f4')})
    if (lb >= 0).any(): q.update({'b.B': Bb, 'b.level': lb, 'b.heat': np.zeros(N)})
    np.savez(out, **{'a.B': Ba, 'a.level': la, 'a.heat': np.concatenate([S[x]['heat'] for x in k]), 'cam': cam, 'sun': np.concatenate([np.tile(S[x]['sun'], (m, 1)) for x, m in zip(k, n)]), 'fog': A((.0038, 17., .00034)), 'land.P': np.vstack([P1, P3]).astype('f4'), 'land.F': np.vstack([F1, F3 + len(P1)]), 'deck.P': deck.astype('f4'), 'deck.F': dF, **q})
    j0 = 0
    for x, m in zip(k, n):                                                                # where she stands in the picture, in hundredths, before anything is drawn
        for i in range(0, m, 24):
            i += j0; e = cam[i, :3]; z = un(cam[i, 3:6] - e); a = un(np.cross(z, Y)); u = np.cross(a, z); f = 50 / np.tan(rad(cam[i, 6] / 2)); s = f'{x} {(i - j0) / FPS:5.2f}'
            for nm, BB in (('a', Ba), ('b', Bb)):
                if nm == 'b' and lb[i] < 0: continue
                P = np.einsum('jab,jb->ja', BB[i, :, :, :3], H0) + BB[i, :, :, 3] - e; dd = P @ z; ok = dd > 1; s += f'  {nm} across {50 + (f * (P[ok] @ a) / dd[ok]).min():4.0f} {50 + (f * (P[ok] @ a) / dd[ok]).max():4.0f}  up {50 + (f * SHAPE * (P[ok] @ u) / dd[ok]).min():4.0f} {50 + (f * SHAPE * (P[ok] @ u) / dd[ok]).max():4.0f}  {np.linalg.norm(P, axis=1).min():4.0f} m  height {(P[:, 1] + e[1]).mean():4.0f}'
            print(s)
        j0 += m
    print('SCENE', N, 'pictures', N / FPS, 's; worked out in', round(time.time() - t0), 's; crags', len(land.R), 'puffs at most', max(len(f) for f in F))


if __name__ == '__main__': main(*sys.argv[1:])
