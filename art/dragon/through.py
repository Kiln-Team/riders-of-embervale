# SPDX-License-Identifier: MIT
"""How deep a wing goes into her own trunk: through.py <folder of clips> <lod0 or lod1 .npz> <clip:second> ... Points of the wing (skin, fingers, forearm, hand) behind the nearest trunk skin, by more than 5 cm; SKIN: how many corners the skin has, without the scales that stand on it. Those next to the shoulder and the root of the skin belong there and don't count."""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show, lean
from play import matrices
r = show.dragon().rig; z = np.load(sys.argv[2]); names = np.array(r.names); O = {}
for k in ('body', 'wing', 'head'): O[k] = [z[f'dragon_{k}.{x}'] for x in 'PJWF']
def skin(k, M): P, J, W, _ = O[k]; W = W / W.sum(1, keepdims=True); return np.einsum('vk,vkab,vb->va', W, M[J], np.c_[P, np.ones(len(P))])
own = {k: names[O[k][1][np.arange(len(O[k][0])), O[k][2].argmax(1)]] for k in O}; trunk = np.char.startswith(own['body'], 'spine') | np.char.startswith(own['body'], 'ribs') | np.char.startswith(own['body'], 'belly') | np.char.startswith(own['body'], 'pelvis') | np.char.startswith(own['body'], 'thigh'); F = O['body'][3]; F = F[trunk[F].all(1)]; cut = int(os.environ.get('SKIN', 10 ** 9)); F = F[(F < cut).all(1)]; use = np.unique(F)
far = O['wing'][0][:, 0]; w_ok = np.abs(far) > 2.6; arm = np.char.startswith(own['body'], 'wing_forearm') | np.char.startswith(own['body'], 'wing_hand')
for a in sys.argv[3:]:
    n, s = a.split(':'); q = np.load(f'{sys.argv[1]}/{n}.npz'); i = min(int(float(s) * 60), len(q['Q']) - 1); M = matrices(q['Q'][i:i+1].astype(float), q['X'][i:i+1].astype(float))[0, :, :3]; B = skin('body', M); N = lean.normals(B, F); X = np.vstack([skin('wing', M)[w_ok], B[arm]]); kind = np.r_[own['wing'][w_ok], own['body'][arm]]; X_ = X[np.abs(X[:, 0]) < 3.2]; kind = kind[np.abs(X[:, 0]) < 3.2]; U = B[use]; NU = N[use]; k = np.concatenate([((x[:, None] - U[None]) ** 2).sum(2).argmin(1) for x in np.array_split(X_, max(1, len(X_) // 300))]) if len(X_) else np.zeros(0, int); d = ((X_ - U[k]) * NU[k]).sum(1); bad = d < -.05; o = {}
    for j, e in zip(kind[bad], d[bad]): o[j] = (o.get(j, (0, 0))[0] + 1, round(min(o.get(j, (0, 0))[1], float(e)), 2))
    print(f'{n} {s}: {int(bad.sum())} of {len(X_)} near points inside her, deepest {d.min() if len(d) else 0:.2f} m;', sorted(o.items(), key=lambda t: t[1][1])[:5], flush=True)
