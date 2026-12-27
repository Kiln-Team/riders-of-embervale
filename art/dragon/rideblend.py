# SPDX-License-Identifier: MIT
"""Does a change of clip jerk? rideblend.py <folder of ride clips> [turns] : every state that can follow another one, begun from twelve places of it. Speeds of wing tip, wrist, head, tail and foot, seen from her trunk, metres a second: the fastest during the fade against the fastest of the two clips by themselves
(a fade that is too short shows up as a wing that is thrown), and how much of that is sudden (change of speed within three pictures). Says from which part of a beat the long fade (`_low`) is needed."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, ride, rideplay as RP, show
from flight import FPS
from play import matrices

r = show.dragon().rig; Z = show.dragon().size; H, T = np.asarray(r.head), np.asarray(r.tip); core = r.i('spine_002')
PART = dict(tip=['wing_finger2_4_L', 'wing_finger2_4_R'], wrist=['wing_hand_L', 'wing_hand_R'], head=['head'], tail=['tail_016'], foot=['hind_foot_L', 'hind_foot_R']); PART = {k: [r.i(n) for n in v if n in r.names] for k, v in PART.items()}
AIR = ['ride_flap', 'ride_surge', 'ride_tuck', 'ride_whip_right', 'ride_whip_left', 'ride_roll_right', 'ride_roll_left', 'ride_brake']
NEXT = dict(ride_glide=['ride_beat', 'ride_drive', *AIR], ride_beat=['ride_glide', 'ride_drive', *AIR], ride_drive=['ride_glide', 'ride_beat', *AIR], ride_dive=['ride_plunge', 'ride_fold', 'ride_unfold'], ride_plunge=['ride_dive', 'ride_burst'], ride_hover=['ride_tip'])
AFTER = dict(ride_flap=['ride_glide', 'ride_beat', 'ride_surge', 'ride_tuck'], ride_surge=['ride_drive', 'ride_glide', 'ride_tuck', 'ride_roll_right', 'ride_brake'], ride_tuck=['ride_dive', 'ride_unfold'], ride_fold=['ride_plunge', 'ride_burst'], ride_unfold=['ride_glide', 'ride_beat', 'ride_surge', 'ride_roll_left'], ride_burst=['ride_glide', 'ride_beat', 'ride_surge'], ride_brake=['ride_hover', 'ride_tip', 'ride_glide'], ride_tip=['ride_drive', 'ride_glide'], ride_whip_right=['ride_glide', 'ride_beat', 'ride_surge'], ride_roll_right=['ride_glide', 'ride_beat', 'ride_surge', 'ride_roll_right'], ride_roll_left=['ride_glide', 'ride_beat', 'ride_surge'])


def speeds(Q, X):
    M = matrices(Q, X); M[..., :3, 3] /= Z; C = M[:, core]; o = {}
    for k, J in PART.items():
        p = np.einsum("tjab,jb->tja", M[:, J][..., :3, :3], T[J]) + M[:, J][..., :3, 3] - (np.einsum('tab,b->ta', C[:, :3, :3], H[core]) + C[:, :3, 3])[:, None]; p = np.einsum('tba,tjb->tja', C[:, :3, :3], p) * Z; v = np.gradient(p, 1 / FPS, axis=0); o[k] = np.linalg.norm(v, axis=2).max(1), np.linalg.norm(v[3:] - v[:-3], axis=2).max(1)
    return o


def pair(W, a, b, turn, climb, t0, fade):
    """a plays, at its second t0 b begins and fades in"""
    n = int((fade + .25) * FPS); P = [RP.shown(W, a, t0 + (i - 6) / FPS, turn, climb) for i in range(n)]; N = [RP.shown(W, b, max(0, i - 6) / FPS, turn, climb) for i in range(n)]
    B = [RP.between(p, q, RP.soft(np.clip((i - 6) / FPS / fade, 0, 1))) for i, (p, q) in enumerate(zip(P, N))]
    def st(L):
        Q, X = np.stack([x[0] for x in L]), np.stack([x[1] for x in L])
        for i in range(1, len(Q)): Q[i] *= np.where((Q[i] * Q[i-1]).sum(1, keepdims=True) < 0, -1, 1)
        return speeds(Q, X)
    p, q, m = st(P), st(N[6:]), st(B); return {k: (m[k][0].max() / max(p[k][0].max(), q[k][0].max(), 4.), m[k][0].max(), m[k][1].max() / max(p[k][1].max(), q[k][1].max(), 2.), m[k][1].max()) for k in PART}


def row(j):
    """One change as the game makes it: the version of the answer that belongs to the place she is at, with its own fade"""
    W, a, b, turn = j; lo = a in ride.LOOPS; climb = -1.5 if a in ('ride_dive', 'ride_plunge') else 0.; T = ride.LOOPS[a][4] if lo else 0
    at = ([ride.RISES % 1] if b in ride.LOOPS else [u / 24 for u in range(24)]) if T else [None] * 3; when = [((p - ride.RISES) % 1) * T for p in at] if T else [0., .33 * ride.LOOPS[a][0], .66 * ride.LOOPS[a][0]] if lo else [ride.LEAVE[a], (ride.LEAVE[a] + ride.LINKS[a][2]) / 2, ride.LINKS[a][2]]; R = []
    for p, s in zip(at, when): n = RP.states([(a, 0.), (b, s)])[-1][0]; x = pair(W, a, n, turn, climb, s, RP.fade(n)); w = max(x, key=lambda k: x[k][0] * (x[k][1] > 9 or k in ('tip', 'wrist'))); d = max(x, key=lambda k: x[k][2]); R.append((x[w][0], f'{a:16s} -> {n:22s} turn {turn:+d}: x{x[w][0]:4.2f} {w:5s} {x[w][1]:5.1f} m/s, at {f"part {p:.2f}" if T else f"second {s:.2f}"} in {RP.fade(n)}; sudden x{x[d][2]:4.2f} {d} {x[d][3]:.1f} m/s within .05 s'))
    return max(R)


def table(j):
    """One pair: for every place of the beat (across) each of the answer's versions with its own fade (down): how much faster than by itself the worst part goes, and the wing tip in metres a second; and which version is the best there"""
    W, a, b, turn = j; T = ride.LOOPS[a][4]; N = 24; o = [f'{a} -> {b} turn {turn:+d}, part of a beat: ' + ' '.join(f'{p / N:4.2f}' for p in range(N))]; V = [b] if b in ride.LOOPS else [b] + [b + v for v in ('_high', '_low') if v == '_high' and b in ride.HIGH or v == '_low' and b in ride.BOTTOM]; R = {}
    for v in V:
        x = [pair(W, a, v, turn, 0., ((p / N - ride.RISES) % 1) * T, RP.fade(v)) for p in range(N)]; w = [max(y, key=lambda k: y[k][0]) for y in x]; R[v] = [y[k][0] for y, k in zip(x, w)]; o.append(f'   {v:22s} {RP.fade(v):.2f}  times own ' + ' '.join(f'{y[k][0]:3.1f}{k[0]}' for y, k in zip(x, w)) + '\n' + ' ' * 31 + 'tip m/s   ' + ' '.join(f'{y["tip"][1]:4.0f}' for y in x))
    if len(V) == 3: o.append(' ' * 41 + ' '.join('low ' if l < h else 'high' for h, l in zip(R[b + '_high'], R[b + '_low'])))
    return '\n'.join(o)


if __name__ == '__main__' and len(sys.argv) > 2 and '>' in sys.argv[2]:
    from multiprocessing import get_context; J = [(sys.argv[1], *(('ride_' + x) for x in k.split('>')), 0) for k in sys.argv[2].split(',')]
    with get_context('fork').Pool(int(os.environ.get('JOBS', 3))) as p: print('\n'.join(p.map(table, J, chunksize=1)))
    raise SystemExit

if __name__ == '__main__':
    W = sys.argv[1]; turns = [int(x) for x in (sys.argv[2] if len(sys.argv) > 2 else '0,1').split(',')]; from multiprocessing import get_context; J = [(W, a, b, t) for D in (NEXT, AFTER) for a, L in D.items() for b in L for t in turns if not (any(k in v for k in ('roll', 'whip') for v in (a, b)) and t)]
    with get_context('fork').Pool(int(os.environ.get('JOBS', 3))) as p: R = p.map(row, J, chunksize=1)
    for _, s in sorted(R, reverse=True)[:int(os.environ.get('TOP', 200))]: print(s)
