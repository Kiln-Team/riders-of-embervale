# SPDX-License-Identifier: MIT
"""airfeet.py's clips in numbers: aircheck.py <models> <folder>. For every clip: how far left and right are apart and how far they go together (before, after), the toes, the hardest jerk; that nothing else has moved; that a loop closes; and the legs at every join the mod blends, before and after."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import airfeet as W, ragefeet as R
from flight import FPS
fl = W.Files(sys.argv[1]); out = sys.argv[2]; r = W.r; MINE = sorted(R.LEG['L'] + R.LEG['R']); REST = [i for i in range(len(r.names)) if i not in MINE]; new = {f[:-4]: np.load(f'{out}/{f}') for f in sorted(os.listdir(out)) if f.endswith('.npz')}
turn = lambda p, q: np.degrees(2 * np.arccos(np.clip(np.abs((p.astype(float) * q).sum(-1)), 0, 1)))
def says(Q):
    a = W.angles(Q[::2]); d = np.abs((a['L'] - a['R'] + 180) % 360 - 180)[:, :3]; c = [np.corrcoef(a['L'][:, i], a['R'][:, i])[0, 1] if min(np.ptp(a['L'][:, i]), np.ptp(a['R'][:, i])) > 1 else np.nan for i in range(3)]; v = turn(Q[1:], Q[:-1])[:, MINE]; j = np.abs(np.diff(v, axis=0)); m = np.unravel_index(j.argmax(), j.shape); toes = [i for i in MINE if r.names[i].startswith('toe')]
    return f'{d.mean():4.0f} {np.nanmean(c) if not np.all(np.isnan(c)) else 9:5.2f} toes {np.mean([turn(Q[:, i], np.broadcast_to(Q[0, i], Q[:, i].shape)).max() for i in toes]):3.0f} jerk {j[m]:4.1f} at {m[0] / FPS:.2f} fastest {v.max():4.1f}'
for n, z in new.items():
    Q, X = fl.clip(n); assert np.abs(z['Q'][:, REST] - Q[:, REST]).max() < 1e-6 and np.abs(z['X'] - X).max() < 1e-6, n
    if n.startswith(('hover', 'ride_hover')) and n not in ('hover', 'ride_hover', 'hover_in', 'hover_out', 'hover_fire_in', 'ride_hover_rise', 'ride_hover_sink_left'): continue
    if n.endswith(('_left', '_right')) and 'chained' not in n and 'sink' not in n: continue
    print(f'{n:18s} before {says(Q)} | after {says(z["Q"])}' + (f' | closes {turn(z["Q"][0], z["Q"][-1])[MINE].max():.2f}' if z['loop'] else ''))
import airfilm, standing as S
from rig import nose_up
print('the lowest claw or ball over the ground (m) and where, before -> after; and how far a foot that stands slides')
for name in ('up', 'ride_up', 'leap', 'pounce'):
    for c, o in W.STARTS[name]['clips']:
        if c not in new: continue
        res = []
        for Q in (fl.clip(c)[0], new[c]['Q']):
            X = fl.clip(c)[1]; low = []
            for i in range(len(Q)):
                u, v, n = airfilm.moved(c, i / FPS); w = W.places(Q[i], X[i])[1]; E = nose_up(n); w = (w - W.F.PIVOT) @ E.T + W.F.PIVOT + (0, max(u, 0), v); low.append([w[r.i(f'toe2_{k}_{x}')] for x in 'LR' for k in (1, 3)])
            low = np.array(low); m = np.unravel_index(low[:, :, 1].argmin(), low.shape[:2]); res.append(f'{low[m][1]:.2f} at {m[0] / FPS:.2f} s')
        print(f'  {c:14s} {res[0]} -> {res[1]}')
get = lambda n, w: new[n]['Q'] if w and n in new else fl.clip(n)[0]
print('joins: the most a joint of the legs is off as one goes over into the other (degrees), and the place of the toes (m), before -> after')
S = fl.row; seen = set()
for n, e in S.items():
    a, b = e.get('from'), e.get('to')
    for x, y, how in ((a, n, 'in'), (n, b, 'out')):
        if not x or not y or x not in S or y not in S or not ({x, y} & set(new)) or (x, y) in seen: continue
        seen.add((x, y)); f = S[y]['blendIn']; res = []
        for w in (0, 1):
            worst = 0
            for i, xx in enumerate(S[x]['clips']):
                yy = list(S[y]['clips'])[i] if len(S[y]['clips']) == len(S[x]['clips']) else y if y in S[y]['clips'] else list(S[y]['clips'])[0]; p, q = get(xx, w), get(yy, w)
                if how == 'in' and 'goOverAt' not in S[x]: every = S[x].get('leaveEvery') or S[x]['seconds'] / 8; at = np.arange(0, S[x]['seconds'] - .01, every)
                else: at = [S[x]['goOverAt']]
                for t0 in at:
                    for u in np.linspace(0, max(f, .02), 5):
                        k = round(t0 * FPS) + round(u * FPS); k = k % (len(p) - 1) if 'goOverAt' not in S[x] else min(k, len(p) - 1); worst = max(worst, turn(p[k], q[min(round(u * FPS), len(q) - 1)])[MINE].max())
            res.append(worst)
        print(f'  {x:16s} -> {y:16s} over {f:.2f} s: {res[0]:5.1f} -> {res[1]:5.1f}')
# loops the mod may fade straight into each other, without a clip between
print('loop to loop, at any moment of both (the worst joint of thigh, shin and foot; of the toes), before -> after')
LEGS = [i for i in MINE if not r.names[i].startswith('toe')]; TOES = [i for i in MINE if i not in LEGS]
for x, y in (('ride_beat', 'ride_drive'), ('ride_drive', 'ride_race'), ('ride_glide', 'ride_beat'), ('ride_glide', 'ride_soar_left'), ('ride_dive', 'ride_glide'), ('ride_hover', 'ride_drive'), ('beat', 'launch'), ('beat', 'glide'), ('glide', 'dive'), ('burn_beat', 'burn_drive'), ('burn_glide', 'burn_dive'), ('hover', 'beat')):
    if x not in S or y not in S: continue
    res = [[max(turn(get(x, w)[::15, None][:, :, j], get(y, w)[None, ::15][:, :, j]).max() for _ in (0,)) for j in (LEGS, TOES)] for w in (0, 1)]; print(f'  {x:12s} {y:16s} {res[0][0]:4.0f} {res[0][1]:4.0f} -> {res[1][0]:4.0f} {res[1][1]:4.0f}')
