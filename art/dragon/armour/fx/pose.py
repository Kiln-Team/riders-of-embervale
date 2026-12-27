# SPDX-License-Identifier: MIT
"""Her joints in the pose of a clip, from the glb files (numpy only). glTF space: x to her left, y up, z ahead, metres as she is modelled."""
import json, struct, numpy as np
KIND = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}; CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
class Glb:
    def __init__(self, path):
        b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; self.j = json.loads(b[20:20 + n]); self.b = b[28 + n:]
    def get(self, i):
        a = self.j['accessors'][i]; v = self.j['bufferViews'][a['bufferView']]; t, k = CT[a['componentType']], KIND[a['type']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride', 0); size = np.dtype(t).itemsize * k
        if step and step != size:
            raw = np.frombuffer(self.b, np.uint8, step * (a['count'] - 1) + size, at); out = np.lib.stride_tricks.as_strided(raw, (a['count'], size), (step, 1)).copy().view(t).reshape(a['count'], k)
        else: out = np.frombuffer(self.b, t, a['count'] * k, at).reshape(a['count'], k)
        return out.astype(np.float32) / np.iinfo(t).max if a.get('normalized') else out
class Clip:
    def __init__(self, glb, name):
        a = next(x for x in glb.j['animations'] if x['name'] == name); self.tracks = []
        for c in a['channels']:
            s = a['samplers'][c['sampler']]; self.tracks.append((glb.j['nodes'][c['target']['node']]['name'], c['target']['path'], glb.get(s['input'])[:, 0], glb.get(s['output']), s.get('interpolation', 'LINEAR')))
        self.length = float(max(t[2][-1] for t in self.tracks))
    def at(self, t):
        out = {}
        for node, path, times, vals, kind in self.tracks:
            i = int(np.clip(np.searchsorted(times, t, 'right') - 1, 0, len(times) - 1)); k = min(i + 1, len(times) - 1); f = 0. if k == i or kind == 'STEP' else float(np.clip((t - times[i]) / (times[k] - times[i]), 0, 1)); a, b = vals[i], vals[k]
            if path == 'rotation' and np.dot(a, b) < 0: b = -b
            v = a * (1 - f) + b * f; out[node, path] = v / np.linalg.norm(v) if path == 'rotation' else v
        return out
def quat_m(q):
    x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y)], [2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)], [2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)]])
class Body:
    def __init__(self, path):
        g = self.g = Glb(path); self.nodes = g.j['nodes']; self.id = {n['name']: i for i, n in enumerate(self.nodes) if 'name' in n}; self.parent = {c: i for i, n in enumerate(self.nodes) for c in n.get('children', [])}
        self.order = []; todo = [i for i in range(len(self.nodes)) if i not in self.parent]
        while todo: i = todo.pop(0); self.order.append(i); todo += self.nodes[i].get('children', [])
        self.rest = self.world({}); self.inv = [np.linalg.inv(m) for m in self.rest]
        for s in g.j.get('skins', [])[:1]:
            m = g.get(s['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)
            for j, x in zip(s['joints'], m): self.inv[j] = x
    def world(self, pose):
        W = [None] * len(self.nodes)
        for i in self.order:
            n = self.nodes[i]; name = n.get('name'); L = np.eye(4); s = pose.get((name, 'scale'), n.get('scale', [1, 1, 1])); L[:3, :3] = quat_m(pose.get((name, 'rotation'), n.get('rotation', [0, 0, 0, 1]))) * np.array(s); L[:3, 3] = pose.get((name, 'translation'), n.get('translation', [0, 0, 0])); W[i] = W[self.parent[i]] @ L if i in self.parent else L
        return W
