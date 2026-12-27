# SPDX-License-Identifier: MIT
"""Flies her as a rider would, from the clips of ride.py, by the rules of the game's graph: a state is its clips mixed joint by joint by turn and climb, a new state fades in over whatever is shown, along SmoothStep, and the old one goes on playing under it.

  rideplay.py <folder of clips> <out without .npz> <flight> [view,view] [every n-th picture]      a scene for draw.py, filmsticks.py, paint.sh and ridedraw.py

A flight is a dict in FLIGHTS: which state begins when, and speed, way and lean over time. The turns of her way follow from the lean, as in the air."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, ride, show
from flight import FPS, sm, keys, spring
from rig import A, nose_up, lean_left, to_left

r = show.dragon().rig; Z = show.dragon().size; CACHE = {}
soft = lambda w: w * w * (3 - 2 * w)


def clip(W, n):
    if n not in CACHE: z = np.load(f'{W}/{n}.npz'); CACHE[n] = z['Q'].astype(float), z['X'].astype(float), bool(z['loop'])
    return CACHE[n]


def at(W, n, t):
    """A clip at second t, between its pictures too."""
    Q, X, lo = clip(W, n); L = len(Q) - 1; f = t * FPS; f = f % L if lo else min(f, L); i = min(int(f), L - 1); w = f - i; return clips.slerp(Q[i], Q[i + 1], np.full((len(Q[0]), 1), w)), X[i] * (1 - w) + X[i + 1] * w


def between(a, b, w): return (clips.slerp(a[0], b[0], np.full((len(a[0]), 1), w)), a[1] * (1 - w) + b[1] * w) if 0 < w < 1 else a if w <= 0 else b


def bare(n):
    """the clip a state shows, without the turn: `_low` is a clip of its own"""
    return n.removesuffix('_high').removesuffix('_again')


def of(n): return bare(n).removesuffix('_low')                                             # the answer itself


def shown(W, n, t, turn, climb):
    """A state as the graph mixes it: over turn, and at each place of it over climb."""
    n = bare(n); lo = n in ride.LOOPS; xs, ys = (ride.LOOPS[n][2], ride.LOOPS[n][3]) if lo else (ride.LINKS[of(n)][4], (0,))
    def places(v, p): v = np.clip(v, p[0], p[-1]); i = int(np.clip(np.searchsorted(p, v, 'right') - 1, 0, max(0, len(p) - 2))); return (p[i], p[min(i + 1, len(p) - 1)], (v - p[i]) / (p[i + 1] - p[i]) if len(p) > 1 else 0.)
    def one(x):
        if not lo: return at(W, n + ({-1: '_left', 0: '', 1: '_right'}[x] if len(xs) > 1 else ''), t)
        a, b, w = places(climb, ys); return between(at(W, ride.name(n, x, a), t), at(W, ride.name(n, x, b), t) if w > 0 else None, w) if w > 0 else at(W, ride.name(n, x, a), t)
    a, b, w = places(turn, xs); return between(one(a), one(b), w) if w > 0 else one(a)


def fade(n): return ride.LOW if n.endswith('_low') else ride.AGAIN if n.endswith('_again') else ride.HIGH[bare(n)] if n.endswith('_high') else ride.fades(n)


def states(S):
    """[(answer or loop, second)] as a rider asks for it -> the names the graph gets, by what is shown when it is asked for"""
    o = []
    for n, s in S:
        m = n
        if o and n in ride.LOOPS and of(o[-1][0]) == n: continue
        if o and n in ride.LINKS:
            q, a = o[-1]; b = of(q); u = (s - a) % ride.LOOPS[b][0] if b in ride.LOOPS else s - a; down = any(x <= u < y for x, y in ride.lows(bare(q)))
            m = n + ('_again' if b == n and not q.endswith('_again') else '_low' if down and n in ride.BOTTOM else '_high' if n in ride.HIGH and not (b in ('ride_glide', 'ride_dive', 'ride_plunge')) else '')
        o.append((m, s))
    return o


def matrices(Q, X):
    from play import matrices as m
    return m(Q, X)


def layers(Q, ridden, look, turn):
    """Head and tail as the graph's two layers turn them, on top of whatever is shown"""
    def mul(a, b): return np.concatenate([a[:, 3:] * b[:, :3] + b[:, 3:] * a[:, :3] + np.cross(a[:, :3], b[:, :3]), a[:, 3:] * b[:, 3:] - (a[:, :3] * b[:, :3]).sum(1, keepdims=True)], 1)
    for j, d in clips.FOLLOW.items(): h = np.radians(d) / 2 * -(ridden - 4); i = r.i(j); Q[:, i] = mul(Q[:, i], np.stack([0 * h, np.sin(h), 0 * h, np.cos(h)], 1))
    for i, q in ride.swing(look, turn).items(): Q[:, i] = mul(Q[:, i], q)
    return Q


def played(W, S, turn, climb, count):
    """S: [(state, second it begins)]. -> joints rest -> posed, the weights of each state over time"""
    Q, X = np.empty((count, len(r.names), 4)), np.empty((count, len(r.names), 3)); w_ = np.zeros((count, len(S)))
    for i in range(count):
        t = i / FPS; on = [(k, n, t - s) for k, (n, s) in enumerate(S) if s <= t + 1e-9]; w = [1.] + [soft(min(1., (u + 0.) / max(fade(n), 1e-6))) for _, n, u in on[1:]]; a = max(j for j, v in enumerate(w) if v >= 1 or j == 0); p = shown(W, on[a][1], on[a][2], turn[i], climb[i]); w_[i, on[a][0]] = 1
        for (k, n, u), v in zip(on[a + 1:], w[a + 1:]):
            if v > 0: p = between(p, shown(W, n, u, turn[i], climb[i]), v); w_[i] *= 1 - v; w_[i, k] = v
        s = 1 if i == 0 else np.where((p[0] * Q[i - 1]).sum(1, keepdims=True) < 0, -1, 1); Q[i], X[i] = p[0] * s, p[1]
    return Q, X, w_


class Way:
    """speed, degrees up, lean to the right over time, and the answers' own lean on top -> where she is and how she lies"""

    def __init__(s, T, speed, path, bank, S, w, up=0.):
        n = int(T * FPS) + 1; t = np.arange(n) / FPS; k = lambda v: keys(t, v); s.V, s.g = k(speed), k(path); s.b = k(bank); tu = s.b / ride.LEAN
        heading = np.radians(np.cumsum(np.degrees(9.81 * np.tan(np.radians(np.clip(s.b, -66, 66))) / np.maximum(s.V, 14)) * sm(s.V / 14.)) / FPS); g = np.radians(s.g); v = np.stack([-np.sin(heading) * np.cos(g), np.sin(g), np.cos(heading) * np.cos(g)], 1) * s.V[:, None]; v[:, 1] += k(up) if up else 0
        add = np.zeros((n, 3)); hang = np.zeros(n)
        for j, (m, a) in enumerate(S):
            b = of(m); d = ride.BOTTOM[b][1] if m.endswith('_low') else 0.; u = t - a - d; e = ride.adds(b, np.clip(u, 0, 60)); lean = b in ('ride_brake', 'ride_tip'); on = u >= 0
            if b == 'ride_hover': add[:, 0] += w[:, j] * ride.HANGS
            elif lean: add[:, 0] += w[:, j] * e[:, 0]
            else: end = ride.LINKS[b][2] if b in ride.LINKS else 0; add += e * (on & (u <= end))[:, None] * (1 if 'roll' in b else np.maximum(w[:, j], 0)[:, None])
        s.p = np.cumsum(v, 0) / FPS + np.c_[0 * t, add[:, 2], 0 * t]; s.heading, s.t = heading, t; s.R = np.stack([to_left(-np.degrees(h)) @ nose_up(a + 3 + c) @ lean_left(-(b + d)) for h, a, c, b, d in zip(heading, s.g, add[:, 0], s.b, add[:, 1])])
        s.way = v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-6)


def cameras(w, views, fov=64.):
    """chase: 19 m behind the rider, level, following her way late; beside: 34 m to her right, flying along; front"""
    out = {}; n = len(w.t); h = spring(np.repeat(w.heading, 4), 3.2, 1.)[::4]; g = spring(np.repeat(w.g * sm(w.V / 14.), 4), 2.6, 1.)[::4]
    for v in views:
        d = np.stack([-np.sin(h) * np.cos(np.radians(g)), np.sin(np.radians(g)), np.cos(h) * np.cos(np.radians(g))], 1); side = np.stack([np.cos(h), 0 * h, np.sin(h)], 1); up = np.cross(d, side); up = up * np.sign(up[:, 1:2] + 1e-9); seat = w.p + A((0, 1.4, 0)) + d * 3.
        if v == 'chase':                                                                   # the mod's own view (DragonShots.Follows): 19 m from a point 5.5 m over her middle, 9 degrees down, 60 degrees high, further off and wider with her speed
            q = np.radians(9.); o = w.p + A((0, 5.5, 0)); l = d * np.cos(q) - up * np.sin(q); m = 19 + np.interp(w.V, (8, 18, 26, 38, 52), (-4, -1.5, 0, 2.5, 5)); e, c, f = o - l * m[:, None], o + l * 10, np.degrees(2 * np.arctan(np.tan(np.radians(60 + np.interp(w.V, (8, 18, 26, 38, 52), (-5, -2, 0, 8, 16))) / 2) * 16 / 9))
        elif v == 'beside': e, c, f = w.p - side * 46 + up * 6 + d * 2, w.p + up * 1., 64.
        elif v == 'front': e, c, f = w.p + d * 38 - side * 20 + up * 5, w.p, 52.
        elif v == 'top': e, c, f = w.p + up * 46 - d * 6, w.p, 52.
        elif v == 'near': e, c, f = seat - d * 7.5 + up * 3.0 - side * 1.2, seat + d * 5 + up * .4, 70.
        out[v] = np.c_[e, c, np.broadcast_to(f, n), np.zeros(n), np.zeros(n)]
    return out


# T, states, speed, way up, lean right, more metres a second up
FLIGHTS = dict(
    # every answer once, out of the glide or what comes before it, straight on, to judge each alone
    tour=dict(T=36., S=[('ride_glide', 0), ('ride_whip_left', 1.6), ('ride_glide', 2.6), ('ride_whip_right', 4.4), ('ride_glide', 5.4), ('ride_surge', 8.0), ('ride_drive', 9.6), ('ride_tuck', 14.0), ('ride_dive', 15.1), ('ride_unfold', 17.6), ('ride_glide', 19.1), ('ride_roll_right', 21.2), ('ride_glide', 22.8), ('ride_roll_left', 24.4), ('ride_glide', 26.0), ('ride_brake', 27.4), ('ride_hover', 29.4), ('ride_tip', 33.0), ('ride_drive', 34.6)],
              V=[(0, 26), (8.3, 26), (9.6, 40), (13.8, 34), (17.2, 52), (20.5, 40), (27.4, 32), (29.2, 1), (33.3, 1), (35.5, 32)], G=[(0, 0), (8.4, 0), (10.4, 34), (13.6, 34), (15.4, -62), (17.6, -62), (19.4, 12), (21., 0)], B=[(0, 0), (1.6, 0), (2.5, -42), (4.4, -42), (5.5, 60), (7.4, 60), (8.6, 0)]))


FLIGHTS['turns'] = dict(T=14., S=[('ride_glide', 0), ('ride_whip_right', 6.2), ('ride_glide', 7.2)], V=[(0, 27), (14, 27)], G=[(0, 0), (6.2, 0), (7.4, -3), (10.6, 0)], A=[(0, 0), (2.4, 0), (2.7, -24), (6.1, -24), (6.4, 60), (9.8, 60), (10.15, 0)])       # straight, a gentle turn left, a hard one right, straight


def leans(f, t):
    """The lean the rider asks for and the one she has. `A`: what they ask for, she goes after it as the mod's flight does; `B`: hers, and what was asked a quarter of a second before"""
    if 'A' in f: a = keys(t, f['A']); return a, spring(np.repeat(a, 4), 5.4, .95)[::4]
    b = keys(t, f['B']); return np.interp(t + .25, t, b), b


def scene(W, F, views, out, st=1):
    f = FLIGHTS[F]; T = f['T']; S = states(f['S']); n = int(T * FPS) + 1; t = np.arange(n) / FPS; asked, lean = leans(f, t); turn, ridden, look = ride.numbers(asked, lean, 1 / FPS); climb = np.clip(keys(t, f['G']) / 40., -2, 1.2); Q, X, w = played(W, S, turn, climb, n); Q = layers(Q, ridden, look, turn); M = matrices(Q, X); M[..., :3, 3] /= Z; way = Way(T, f['V'], f['G'], lambda t: lean, S, w, f.get('up', 0.)); p = way.p + (0, 400., 0); way.p = p; B = show.world(M, way.R, p); C = cameras(way, views)
    k = np.arange(0, n, st); m = len(views); np.savez(f'{out}.npz', **{'a.B': np.concatenate([B[k]] * m), 'a.level': np.ones(m * len(k), int), 'a.heat': np.zeros(m * len(k)), 'cam': np.concatenate([C[v][k] for v in views]).astype('f4'), 'sun': A((-.45, .72, .52)), 'fog': A((0, 10, 0.)), 'level.floor': A(-200.)}); print('SCENE', F, len(k), 'pictures each', views, S); return Q, X, w, way


if __name__ == '__main__': W, out, F, *a = sys.argv[1:]; scene(W, F, (a[0] if a else 'chase').split(','), out, int(a[1]) if len(a) > 1 else 1)
