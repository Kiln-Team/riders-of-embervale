# SPDX-License-Identifier: MIT
"""Her hind legs' skin on her own net (lod1), against the ground and against her belly: skincheck.py <accepted> <new> <clip> [clip ...]. For every third picture: how low the skin of each foot and shin lies under the ground (only where the clip begins or ends on it), and how deep the thighs and shins go into the trunk; the worst of each and when, before and after."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import feetcheck as C, airfilm, airfeet as W
from rig import A, nose_up

names, own, P, J, WE = C.names, C.own, C.P, C.J, C.WE; r, Z = C.r, C.Z
HIND = {x: np.flatnonzero(C.on('hind_foot', 'toe') & C.side(x)) for x in 'LR'}; SHIN = {x: np.flatnonzero(C.on('lower_leg') & C.side(x)) for x in 'LR'}
LEG = np.flatnonzero(C.on('lower_leg', 'hind_foot', 'toe')); trunk = [i for i, n in enumerate(names) if n.startswith(('pelvis', 'spine', 'chest'))]; body = np.isin(J, trunk); TR = np.flatnonzero((np.where(body, WE, 0).sum(1) > .85))
GROUND = 'take_off', 'rise_up', 'ride_take_off', 'ride_rise_up', 'leap_off', 'pounce_off', 'leap_land', 'strike_land'


def skin(Q, X): M = C.pose(Q, X); return np.einsum('vk,vkab,vb->va', WE, M[J][:, :, :3, :3], P) + np.einsum('vk,vka->va', WE, M[J][:, :, :3, 3])


def deep(V):
    """how far points of the shins and feet lie inside the trunk: behind the nearest point of its skin, against that point's own direction"""
    N = np.zeros_like(V); F = C.FA; n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); [np.add.at(N, F[:, k], n) for k in range(3)]; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); p = V[LEG[::3]]; t = V[TR[::2]]; d = p[:, None] - t[None]; k = (d ** 2).sum(2).argmin(1); s = (d[np.arange(len(p)), k] * N[TR[::2]][k]).sum(1); near = np.sqrt((d[np.arange(len(p)), k] ** 2).sum(1)) < .8; s = np.where(near, s, 9.); i = int(s.argmin()); return float(s[i]), own[LEG[::3][i]]


def main(old, new, *clips):
    for c in clips:
        for word, w in (('before', old), ('after', new)):
            q = np.load(f'{w}/{c}.npz'); g, b = [], []
            for n in range(0, len(q['Q']), 3):
                V = skin(q['Q'][n], q['X'][n]); b.append((*deep(V), n / 60))
                if c in GROUND:
                    u, v, a = airfilm.moved(c, n / 60); E = nose_up(a); y = ((V - W.F.PIVOT) @ E.T + W.F.PIVOT)[:, 1] + (u if c == 'strike_land' else max(u, 0)); g += [(float(y[ix[x]].min()), f'{t} {x}', n / 60) for x in 'LR' for t, ix in (('foot', HIND), ('shin', SHIN))]
            k = min(b); under = {}; [under.setdefault(e[1], []).append(e) for e in g]
            print(f'{c:14s} {word:6s} into the trunk {k[0]:.2f} ({k[1]} at {k[2]:.2f})' + (' | ground ' + ', '.join(f'{t} {min(e)[0]:.2f} at {min(e)[2]:.2f}' for t, e in under.items()) if under else ''), flush=True)
            if g: s = sorted({e[2] for e in g}); print('     ' + ' '.join(f"{t:.2f}:{min(e[0] for e in g if e[2] == t and e[1] == 'foot L'):.2f}/{min(e[0] for e in g if e[2] == t and e[1] == 'foot R'):.2f}" for t in s[::max(len(s) // 14, 1)]))


if __name__ == '__main__': main(*sys.argv[1:])
