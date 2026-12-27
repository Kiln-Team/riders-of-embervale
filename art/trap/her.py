# SPDX-License-Identifier: MIT
"""Our dragon as the net feels her: her skin at any second of any clip. y up, z the way she looks, her root at `z`."""
import json
import struct
import numpy as np

A = np.asarray


class Glb:
    def __init__(s, path):
        b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; s.j = json.loads(b[20:20 + n]); s.b = b[28 + n:]; s.nodes = s.j['nodes']; s.name = {x.get('name'): i for i, x in enumerate(s.nodes)}

    def read(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = np.dtype({5120: 'i1', 5121: 'u1', 5122: 'i2', 5123: 'u2', 5125: 'u4', 5126: 'f4'}[a['componentType']]); n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
        x = np.ndarray((a['count'], n), t, s.b, v.get('byteOffset', 0) + a.get('byteOffset', 0), (v.get('byteStride') or n * t.itemsize, t.itemsize)).copy(); return x / float(np.iinfo(t).max) if a.get('normalized') else x


def matrices(T, Q, S):
    x, y, z, w = Q.T; M = np.zeros((len(T), 4, 4)); M[:, 3, 3] = 1; M[:, :3, 3] = T
    M[:, :3, :3] = np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(-1, 3, 3) * S[:, None]; return M


class Clips:
    """The clips of one or more files, read once."""
    def __init__(s, her, paths):
        s.her, s.all, s.long = her, {}, {}
        for p in paths:
            g = Glb(p); keep = {}
            for a in g.j['animations']:
                c = []; end = 0
                for ch in a['channels']:
                    k = ('translation', 'rotation', 'scale').index(ch['target']['path']); q = a['samplers'][ch['sampler']]; i = her.name.get(g.nodes[ch['target']['node']]['name'])
                    if i is None: continue
                    f = lambda x: keep.setdefault(x, g.read(x)); T = f(q['input'])[:, 0]; end = max(end, float(T[-1])); c.append((i, k, T, f(q['output']).astype(float)))
                s.all[a['name']], s.long[a['name']] = c, end

    def at(s, clip, t):
        R = [x.copy() for x in s.her.rest]
        for i, k, T, V in s.all[clip]:
            j = int(np.clip(np.searchsorted(T, t) - 1, 0, max(0, len(T) - 2))); f = 0. if len(T) < 2 else float(np.clip((t - T[j]) / (T[j + 1] - T[j]), 0, 1)); p, r = V[j], V[min(j + 1, len(V) - 1)]
            if k == 1 and p @ r < 0: r = -r
            x = p * (1 - f) + r * f; R[k][i] = x / np.linalg.norm(x) if k == 1 else x
        return R


def mixed(a, b, f):
    """From one pose to another."""
    q = b[1] * np.where((a[1] * b[1]).sum(1) < 0, -1, 1)[:, None]; q = a[1] * (1 - f) + q * f; return [a[0] * (1 - f) + b[0] * f, q / np.linalg.norm(q, axis=1, keepdims=True), a[2] * (1 - f) + b[2] * f]


class Her:
    def __init__(s, path, z=0.):
        g = s.g = Glb(path); s.name, s.z = g.name, z; n = g.nodes; s.rest = [A([x.get('translation', (0, 0, 0)) for x in n], float), A([x.get('rotation', (0, 0, 0, 1)) for x in n], float), A([x.get('scale', (1, 1, 1)) for x in n], float)]
        up = {c: i for i, x in enumerate(n) for c in x.get('children', [])}; s.up = [up.get(i, -1) for i in range(len(n))]; s.order = []; done = set()
        def go(i):
            if i in done: return
            if s.up[i] >= 0: go(s.up[i])
            done.add(i); s.order.append(i)
        for i in range(len(n)): go(i)
        k = g.j['skins'][0]; s.joints = k['joints']; s.names = [n[j]['name'] for j in s.joints]; s.back = g.read(k['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float); V, F, J, W, P, c = [], [], [], [], [], 0
        for m in g.j['meshes']:
            for p in m['primitives']:
                a = p['attributes']; v = g.read(a['POSITION']); w = g.read(a['WEIGHTS_0']).astype(float); V.append(v); F.append(g.read(p['indices']).reshape(-1, 3).astype(np.int32) + c); J.append(g.read(a['JOINTS_0']).astype(int)); W.append(w / w.sum(1, keepdims=True)); P += [g.j['materials'][p['material']]['name']] * len(v); c += len(v)
        s.V, s.F, s.J, s.W, s.part = np.concatenate(V).astype(float), np.concatenate(F), np.concatenate(J), np.concatenate(W), A(P)

    def bones(s, R):
        """What each joint does to the corners that are bound to it, in the world."""
        L = matrices(*R); G = np.zeros_like(L)
        for i in s.order: G[i] = L[i] if s.up[i] < 0 else G[s.up[i]] @ L[i]
        M = G[s.joints] @ s.back; M[:, 2, 3] += s.z; return M

    def skin(s, M, V=None, J=None, W=None):
        V, J, W = (s.V, s.J, s.W) if V is None else (V, J, W); out = np.zeros((len(V), 3))
        for k in range(J.shape[1]):
            m = M[J[:, k]]; out += W[:, k, None] * (np.einsum('nij,nj->ni', m[:, :3, :3], V) + m[:, :3, 3])
        return out
