# SPDX-License-Identifier: MIT
"""python3 hind_clear.py <new|old> flight|looks <part/parts> <out.json>: what the hind legs touch, on the finished model with saddle, armour and rider: along the test flight of hind_film.py every 1/15 s, or every look at and between its places, with the legs' numbers behind the body's by as much as they ever are. old: with the legs the finished clips have.
python3 hind_clear.py table <out.json> <out.json>: adds the parts up, both kinds next to each other."""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import check
import fly
import hind
import hind_film as film
from look import scene

LOW, FORE = ('lower_leg_', 'hind_foot_', 'r_toe_', 'r_hoof_'), ('shoulder_', 'upper_arm_', 'forearm_', 'forefoot_', 'f_toe_', 'f_hoof_')      # from the stifle down; the thigh is under the cloth in every pose of the horse


def owners(part, names):
    """Per triangle: L or R of a hind leg from the stifle down, `thigh`, `tail`, `fore`, or `trunk`: whatever weighs most in it."""
    j = part['J'][np.arange(len(part['J'])), part['W'].argmax(1)]; kind = [n[len(next(a for a in LOW if n.startswith(a)))] if n.startswith(LOW) else 'fore' if n.startswith(FORE) else 'thigh' if n.startswith('thigh') else 'tail' if n.startswith('tail') else 'trunk' for n in names]
    v = np.array(kind, dtype=object)[j]; t = v[part['I']]; out = t[:, 0].copy(); same = t[:, 1] == t[:, 2]; out[same] = t[same, 1]; return out


class Clear:
    def __init__(self):
        parts, names, _ = scene.model(0); self.own = {p['mat']: owners(p, names) for p in parts}

    def __call__(self, m, rider):
        """{what: (edges through, deepest place)}: each leg against everything that isn't it."""
        q = {p['mat']: p for p in scene.horse(m, lod=0, size=64)}; back = np.linalg.inv(m['pelvis_L']); out = {}
        of = lambda mat, *who: q[mat]['I'][np.isin(self.own[mat], who)] if mat in q else np.zeros((0, 3), int)

        def meet(name, P, I, B, K):
            if len(I) and len(K):
                a, b = P[np.unique(I)], B[np.unique(K)]
                if (a.min(0) > b.max(0)).any() or (b.min(0) > a.max(0)).any():
                    return
                at = np.concatenate([check.through(P, I, B, K)[2], check.through(B, K, P, I)[2]])
                if len(at):
                    n, z = out.get(name, (0, None)); out[name] = (n + len(at), (at.mean(0) @ back[:3, :3].T + back[:3, 3]).round(2).tolist())
        for s in 'LR':
            P, I = q['WH_Coat']['P'], of('WH_Coat', s); H, J = q['WH_Hoof']['P'], of('WH_Hoof', s)
            for X, K in ((P, I), (H, J)):
                meet('trunk', X, K, P, of('WH_Coat', 'trunk')); meet('forelegs', X, K, P, of('WH_Coat', 'fore')); meet('wings', X, K, q['WH_Feather']['P'], q['WH_Feather']['I']); meet('tail', X, K, q['WH_Hair']['P'], of('WH_Hair', 'tail'))
                if s == 'L':
                    meet('each other', X, K, P, of('WH_Coat', 'R')); meet('each other', X, K, H, of('WH_Hoof', 'R'))
                for mat in ('WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth'):
                    meet('tack ' + mat[3:].lower(), X, K, q[mat]['P'], q[mat]['I'][~np.isin(self.own[mat], (s,))])
                for p in rider:
                    meet('rider ' + p['k'][2:], X, K, p['P'], p['I'])
        return out


def poses(kind):
    if kind == 'flight':
        return [q for i, q in enumerate(film.flight()) if i % 4 == 0]
    out = []
    for look in (*hind.LOOKS,):
        seconds, loop = hind.wants(look)[1:]; roll = look in hind.swoop.ROLLS; X, Y = ((0,), (0,)) if roll else (sorted({p[i] for p in hind.link.grid(look)[2]}) for i in (0, 1))
        for u in ((0.,) if len(X) < 2 else (-1., -.5, 0., .5, 1.)):
            for v in ((0.,) if len(Y) < 2 else (-1., 0., 1.)):
                for k, late in enumerate((0., .55, -.55) if abs(u) == 1 else (0.,)):
                    for t in np.linspace(0, seconds, 8)[:-1 if loop else None] + .13 * k:
                        out.append(dict(state=look, t=float(t), t0=0., shown=[(look, float(min(t, seconds)) if not loop else float(t), 1.)], turn=u, climb=v, legs=(float(np.clip(u + late, -hind.FAR, hind.FAR)), v), rolled=0.))
    return out


if __name__ == '__main__':
    if sys.argv[1] == 'table':
        A = [json.load(open(p)) for p in sys.argv[2:]]; names = sorted({k for a in A for r in a for k in r[3]})
        print('%-14s' % 'touches', *('%-34s' % os.path.basename(p) for p in sys.argv[2:]))
        for k in names:
            print('%-14s' % k, *('%-34s' % ('%4d of %4d poses, most %4d edges' % (sum(k in r[3] for r in a), len(a), max([r[3][k][0] for r in a if k in r[3]], default=0))) for a in A))
        sys.exit()
    legs = None if sys.argv[1] == 'new' else False; F = poses(sys.argv[2]); k, of = (int(x) for x in sys.argv[3].split('/')); show = film.Show(legs, F); clear = Clear(); rows = []
    for i in range(k, len(F), of):
        q = F[i]; m, T = show.p.pose(q, legs is not False); r = show.r.pose(q); rider = show.f.draw(r, T, q['t'], .8, -9 * q['turn']); h = clear(m, rider); rows.append((q['state'], [round(x, 2) for x in (q['t'], q['t'] - q['t0'], q['turn'], q['climb'], *q['legs'])], i, h))
    json.dump(rows, open(sys.argv[4], 'w')); print(len(rows), 'poses')
