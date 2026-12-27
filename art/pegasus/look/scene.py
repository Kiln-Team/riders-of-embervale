# SPDX-License-Identifier: MIT
"""What the quick pictures show: the finished pegasus model in any pose, with a rider if there is one. Model space (x left, y up, z forward), lists for raster.py."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]; sys.dont_write_bytecode = True
import glbz
import horsekit
import raster
import wing
from coats import LIVERIES

WORK = os.environ.get('PEGASUS_WORK', os.path.abspath(os.path.join(horsekit.ROOT, '..', 'out', 'pegasus', 'work'))); _M = {}
PIVOT = np.array([0, 1.80, .231])                                 # the horse's middle, as in the horse's rig.py


def tex(name, size=1024, srgb=True):
    return raster.tex(horsekit.picture(name), size, srgb)


def look(key, size=1024):
    """material -> drawing settings, as horse/art/model/mats.py wires them."""
    L = LIVERIES[key]; c = lambda h: tuple(raster.lin([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])); n = lambda a: tex(a, size, False)
    return {'WH_Coat': dict(tex=tex(f'coat_{key}', size), nrm=n('coat_normal'), rough=.56, two=False), 'WH_Hoof': dict(tex=tex('hoof_albedo', size), tint=c(L['hoof']), nrm=n('hoof_normal'), rough=.62), 'WH_Eye': dict(tex=tex('eye_albedo', size), rough=.06), 'WH_Mouth': dict(tex=tex('mouth_albedo', size), rough=.45),
            'WH_Hair': dict(tex=tex('hair_albedo', size), tint=c(L['hair']), nrm=n('hair_normal'), rough=.5, mask=True), 'WH_Steel': dict(tex=tex('metal_albedo', size), tint=c(L['steel']), orm=n('metal_orm'), nrm=n('metal_normal')), 'WH_Brass': dict(tex=tex('metal_albedo', size), tint=c(L['brass']), orm=n('metal_orm'), nrm=n('metal_normal')),
            'WH_Leather': dict(tex=tex('leather_albedo', size), tint=c(L['leather']), orm=n('leather_orm'), nrm=n('leather_normal')), 'WH_Cloth': dict(tex=tex(f'cloth_{key}', size), orm=n('cloth_orm'), nrm=n('cloth_normal')), 'WH_Feather': dict(tex=tex(f'feather_{key}', size), orm=n('feather_orm'), nrm=n('feather_normal'), mask=True)}


def model(lod=0):
    if lod not in _M:
        _M[lod] = glbz.mesh(f"{horsekit.MODELS}/pegasus{'' if lod == 0 else f'_lod{lod}'}.glb")
    return _M[lod]


def skin(q, M):
    T = np.einsum('vk,vkij->vij', q['W'], M[q['J']]); n = np.einsum('vij,vj->vi', T[:, :3, :3], q['N']); return np.einsum('vij,vj->vi', T[:, :3, :3], q['P']) + T[:, :3, 3], n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def horse(moves=None, key='pearl', lod=0, size=1024, only=None):
    """moves: {joint: 4 x 4 move from the bind pose}; joints left out stay."""
    pr, names, _ = model(lod); L = look(key, size); M = np.stack([(moves or {}).get(n, np.eye(4)) for n in names]); out = []
    for q in pr:
        if only and q['mat'] not in only:
            continue
        P, N = skin(q, M); out.append(dict(P=P, N=N, UV=q['UV'], I=q['I'], mat=q['mat'], **L[q['mat']]))
    return out


def rider(name, tilt=None):
    z = np.load(f'{WORK}/rider/fig_{name}_s.npz'); P, N, I, C = z['P'].astype(float), z['N'].astype(float), z['I'], z['C']; out = []
    if tilt is not None:
        P = P @ tilt[:3, :3].T + tilt[:3, 3]; N = N @ tilt[:3, :3].T
    for c in np.unique(C, axis=0):
        m = (C[I[:, 0]] == c).all(1); out.append(dict(P=P, N=N, UV=np.zeros((len(P), 2)), I=I[m], color=tuple(c * 1.6), rough=.85, mat='rider'))
    return out


CLOTHES = dict(R_tunic=(.085, .062, .040), R_breeches=(.045, .036, .028), R_boots=(.040, .022, .013), R_gloves=(.060, .034, .020), R_head=(.075, .056, .044), R_belt=(.030, .016, .009), R_cloak=(.085, .011, .011))


def rider_full(name, tilt=None):
    """The rider's figure as the Blender pictures show it: smooth, but five times the triangles."""
    z = np.load(f'{WORK}/rider/fig_{name}.npz'); P, N, I, K = z['P'].astype(float), z['N'].astype(float), z['I'], z['K']; out = []
    if tilt is not None:
        P = P @ tilt[:3, :3].T + tilt[:3, 3]; N = N @ tilt[:3, :3].T
    for k in np.unique(K):
        u, i = np.unique(I[K[I[:, 0]] == k], return_inverse=True); out.append(dict(P=P[u], N=N[u], UV=np.zeros((len(u), 2)), I=i.reshape(-1, 3), color=tuple(1.5 * x for x in CLOTHES[str(k)]), rough=.85, mat='rider'))
    return out


def rider_parts(name, tilt=None):
    z = np.load(f'{WORK}/rider/fig_{name}_s.npz'); P, I, K = z['P'].astype(float), z['I'], z['K']
    if tilt is not None:
        P = P @ tilt[:3, :3].T + tilt[:3, 3]
    return {str(k): dict(P=P, I=I[K[I[:, 0]] == k]) for k in np.unique(K)}


def seat_moves(name, frame):
    """The horse's joints at one frame of a clip with a rider: the moves the rider was fitted to."""
    z = np.load(f'{WORK}/rider/ws_{name}.npz'); return {str(n): m for n, m in zip(z['names'], z['M'][frame])}


def tilt(pitch=0., roll=0., yaw=0., lift=0.):
    """The one control that turns the whole animal, wings and rider included, about its middle: nose up, left side down, nose left."""
    R = wing.rot([0, 1, 0], yaw) @ wing.rot([1, 0, 0], -pitch) @ wing.rot([0, 0, 1], -roll); M = np.eye(4); M[:3, :3] = R; M[:3, 3] = PIVOT - R @ PIVOT + [0, lift, 0]; return M


def turned(moves, T):
    return {k: T @ m for k, m in moves.items()}
