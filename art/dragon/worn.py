# SPDX-License-Identifier: MIT
"""worn.py MODELS [BODY] [clip ...]: her body as the game wears it: the skin of models/<BODY>.glb on the clips as they lie in the files. Says how far the lowest point of each hind foot is from the ground, every tenth of a second; metres of her model. A last look at the whole chain, model and clips and rest, before anybody cooks."""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from oneclip import load, mul, rot, skeleton
from packclips import length, played


def view(g, d, i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; t, w = {5120: ('i1', 127), 5121: ('u1', 255), 5122: ('<i2', 32767), 5123: ('<u2', 65535), 5125: ('<u4', 1), 5126: ('<f4', 1)}[a['componentType']]; m = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16)[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); s = v.get('byteStride') or np.dtype(t).itemsize * m
    x = np.ndarray((a['count'], m), t, d, o, (s, np.dtype(t).itemsize)); return x / w if a.get('normalized') else np.array(x)


def main(models, body='dragon_lod2', *want):
    g, d = load(f'{models}/{body}.glb'); skin = g['skins'][0]; names = [g['nodes'][i]['name'] for i in skin['joints']]; IB = view(g, d, skin['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); V, J, W = [], [], []
    for n in g['nodes']:
        if 'mesh' in n and 'skin' in n:
            for p in g['meshes'][n['mesh']]['primitives']: a = p['attributes']; V.append(view(g, d, a['POSITION'])); J.append(view(g, d, a['JOINTS_0']).astype(int)); W.append(view(g, d, a['WEIGHTS_0']))
    V, J, W = map(np.concatenate, (V, J, W)); part = np.array([1 if n.startswith(('toe', 'hind_foot')) and n.endswith('_L') else 2 if n.startswith(('toe', 'hind_foot')) and n.endswith('_R') else 0 for n in names]); on = part[J[np.arange(len(J)), W.argmax(1)]]; feet = {s: np.flatnonzero(on == k) for s, k in (('left', 1), ('right', 2))}; T = json.load(open(f'{models}/dragon-flight.json'))
    for c in want or ('stand', 'walk', 'turn_left', 'kick_left', 'rage_charge', 'rage_crouch', 'net_stand', 'burn_stand', 'stalk'):
        p = f'{models}/' + os.path.basename(next(f for f, cs in T['files'].items() if c in cs)); h, e = load(p); own, par = skeleton(p); an = next(a for a in h['animations'] if a['name'] == c); Q, X, _ = played(h, e, an, length(h, e, an), len(own)); Q, X = Q[::6], X[::6]; R, P = np.zeros_like(Q), np.zeros_like(X)
        todo = [i for i in range(len(par)) if par[i] < 0]
        while todo:
            i = todo.pop(); q = par[i]; todo += [k for k in range(len(par)) if par[k] == i]
            if q < 0: R[:, i], P[:, i] = Q[:, i], X[:, i]
            else: R[:, i], P[:, i] = mul(R[:, q], Q[:, i]), P[:, q] + rot(R[:, q], X[:, i])
        at = [own.index(n) for n in names]; say = []
        for s, k in feet.items():
            v = np.c_[V[k], np.ones(len(k))]; low = np.zeros((len(Q), len(k), 3))
            for m in range(4): u = np.einsum('nab,nb->na', IB[J[k, m]], v)[:, :3]; b = np.array(at)[J[k, m]]; low += W[k, m][None, :, None] * (rot(R[:, b], np.broadcast_to(u, (len(Q), *u.shape))) + P[:, b])
            y = low[:, :, 1].min(1); say.append(f'{s} {y.min():+.2f} to {y.max():+.2f}, now {y[0]:+.2f}, {np.mean(np.abs(y) < .06) * 100:.0f} % of the time within 6 cm')
        print(f'{c}: ' + '; '.join(say), flush=True)


if __name__ == '__main__': main(*sys.argv[1:])
