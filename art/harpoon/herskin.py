# SPDX-License-Identifier: MIT
"""Her skin in a clip of hers (<name>.npz as art/dragon/chained.py makes it), in the game's metres and axes, from the place where she stands."""
import json, os, struct
from pathlib import Path
import numpy as np
SIZE = .75; ROOT = Path(__file__).resolve().parents[2]; MODEL = Path(os.environ.get('HER', ROOT / 'models/sized/dragon.glb'))
KIND = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16); TYPE = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4', 5122: '<i2', 5120: 'i1'}; X = np.array((-SIZE, SIZE, SIZE))


class Her:
    def __init__(s, path=MODEL):
        b = Path(path).read_bytes(); n = struct.unpack_from('<I', b, 12)[0]; s.j = json.loads(b[20:20 + n]); s.b = b[28 + n:]; N = s.j['nodes']; s.name = [n['name'] for n in N]; s.up = {c: i for i, n in enumerate(N) for c in n.get('children', [])}
        k = s.j['skins'][0]; s.joints = k['joints']; s.inv = s.get(k['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float); s.names = [s.name[i] for i in s.joints]; V, J, W, T, NN = [], [], [], [], []; base = 0
        for m in s.j['meshes'][:1]:
            for p in m['primitives']: a = p['attributes']; v = s.get(a['POSITION']); V.append(v); NN.append(s.get(a['NORMAL'])); J.append(s.get(a['JOINTS_0']).astype(int)); W.append(s.get(a['WEIGHTS_0']).astype(float)); T.append(s.get(p['indices'])[:, 0].astype(int) + base); base += len(v)
        s.V, s.N, s.J, s.W, s.T = np.concatenate(V).astype(float), np.concatenate(NN).astype(float), np.concatenate(J), np.concatenate(W), np.concatenate(T).reshape(-1, 3); s.W /= s.W.sum(1, keepdims=True); s.order = [i for i in range(len(N)) if i not in s.up]
        for i in s.order: s.order += N[i].get('children', [])
        s.rest = {i: (n.get('rotation', (0, 0, 0, 1)), n.get('translation', (0, 0, 0))) for i, n in enumerate(N)}
    def get(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = np.dtype(TYPE[a['componentType']]); k = KIND[a['type']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); size = t.itemsize * k; step = v.get('byteStride', 0) or size
        o = np.lib.stride_tricks.as_strided(np.frombuffer(s.b, 'u1', step * (a['count'] - 1) + size, at), (a['count'], size), (step, 1)).copy().view(t).reshape(a['count'], k); return o.astype('f4') / np.iinfo(t).max if a.get('normalized') else o
    def world(s, Q, P, names):
        """Q, P: (n, joints, 4 / 3), each joint in the one over it. -> (n, nodes, 4, 4)"""
        at = {k: i for i, k in enumerate(names)}; n = len(Q); G = np.zeros((n, len(s.name), 4, 4)); G[:] = np.eye(4)
        for i in s.order:
            k = at.get(s.name[i]); q, p = (Q[:, k], P[:, k]) if k is not None else (np.repeat([s.rest[i][0]], n, 0), np.repeat([s.rest[i][1]], n, 0)); x, y, z, w = np.moveaxis(np.asarray(q, float) / np.linalg.norm(q, axis=1, keepdims=True), 1, 0); M = np.zeros((n, 4, 4)); M[:, 3, 3] = 1; M[:, :3, 3] = p
            M[:, :3, :3] = np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y)], -1), np.stack([2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)], -1), np.stack([2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)], -1)], -2); G[:, i] = G[:, s.up[i]] @ M if i in s.up else M
        return G
    def skin(s, G, which=slice(None)):
        """One picture's corners and the way out of the skin there."""
        S = G[s.joints] @ s.inv; J, W = s.J[which], s.W[which]; B = np.einsum('vk,vkij->vij', W, S[J]); v = np.einsum('vij,vj->vi', B[:, :3, :3], s.V[which]) + B[:, :3, 3]; n = np.einsum('vij,vj->vi', B[:, :3, :3], s.N[which]); return v * X, n / np.linalg.norm(n, axis=1, keepdims=True) * np.sign(X)
