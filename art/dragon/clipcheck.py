# SPDX-License-Identifier: MIT
"""Reads dragon-clips.glb back as any glTF reader would and compares it with the movement it was made from: clipcheck.py <folder of clips> <dragon-clips.glb>. Millimetres at the ends of wings, head, tail and toe."""
import json, os, struct, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
from clips import slerp

r = show.dragon().rig; N = len(r.names); b = open(sys.argv[2], 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); o = 20 + n + 8


def acc(i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]; x = np.frombuffer(b, {5122: '<i2', 5126: '<f4'}[a['componentType']], a['count'] * k, o + v['byteOffset'] + a.get('byteOffset', 0)).reshape(-1, k).astype(float); return x / 32767 if a.get('normalized') else x


def fk(Q, X):
    W = np.zeros((len(Q), N, 4, 4)); x, y, z, w = np.moveaxis(Q, -1, 0); R = np.stack([1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w), 2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w), 2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)], -1).reshape(len(Q), -1, 3, 3)
    for i in range(N): L = np.zeros((len(Q), 4, 4)); L[:, :3, :3] = R[:, i]; L[:, :3, 3] = X[:, i]; L[:, 3, 3] = 1; W[:, i] = L if r.parent[i] < 0 else W[:, r.parent[i]] @ L
    return W[..., :3, 3]


if __name__ == '__main__':
    ends = [r.i(k) for k in ('wing_finger1_4_L', 'wing_finger3_4_R', 'head', 'tail_016', 'toe2_3_L')]; nodes = j['nodes'][:N]; assert [x['name'] for x in nodes] == list(r.names); rq, rx = np.array([x['rotation'] for x in nodes]), np.array([x['translation'] for x in nodes]); names, W = [], []
    for a in j['animations']:
        if a['name'] in ('look_ahead', 'ridden', 'look_back', 'follow_left', 'follow_right') or a['name'].startswith('slip_'): continue      # clips.py lays these together as it writes: there is no movement of their own to compare with
        z = np.load(f"{sys.argv[1]}/{a['name']}.npz"); Q0, X0 = z['Q'].astype(float), z['X'].astype(float); T = len(Q0); Q, X = np.repeat(rq[None], T, 0), np.repeat(rx[None], T, 0); t = np.arange(T) / 60.
        for c in a['channels']:
            s = a['samplers'][c['sampler']]; k, v, q = acc(s['input'])[:, 0], acc(s['output']), c['target']['node']; i = np.clip(np.searchsorted(k, t + 1e-6, 'right') - 1, 0, len(k) - 2); w = np.clip((t - k[i]) / (k[i + 1] - k[i]), 0, 1)[:, None]
            if c['target']['path'] == 'rotation': Q[:, q] = slerp(v[i], v[i + 1], w)
            else: X[:, q] = v[i] * (1 - w) + v[i + 1] * w
        names.append(a['name']); W.append(np.linalg.norm(fk(Q0[::3], X0[::3])[:, ends] - fk(Q[::3], X[::3])[:, ends], axis=2).max(0) * 1000)
    W = np.array(W); print(len(W), 'clips read back; off by at most (mm): finger 1', *(f'{n_} {W[:, i].max():.1f} in {names[int(W[:, i].argmax())]};' for i, n_ in enumerate(('', 'finger 3', 'head', 'tail', 'toe'))))
