# SPDX-License-Identifier: MIT
"""pose.py <dragon.glb> <clips.glb> <clip> <second> <out.npz> [z of her root] [her size]: our dragon at one moment of a clip, as parts for look.py. Beside it <out>.body.npz: her corners with bones and weights, for the net that lies on her.
pose.py <dragon.glb> head <out.npz>: her head alone, half as large, hanging by its horns: the stand-in for the young dragon's."""
import json
import struct
import sys
import numpy as np

A = np.asarray


class Glb:
    def __init__(s, path):
        b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; s.j = json.loads(b[20:20 + n]); s.b = b[28 + n:]; s.nodes = s.j['nodes']; s.name = {x.get('name'): i for i, x in enumerate(s.nodes)}

    def read(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = {5120: 'i1', 5121: 'u1', 5122: 'i2', 5123: 'u2', 5125: 'u4', 5126: 'f4'}[a['componentType']]; n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride', 0) or np.dtype(t).itemsize * n
        x = np.ndarray((a['count'], n), t, s.b, at, (step, np.dtype(t).itemsize)).copy(); return x / float(np.iinfo(x.dtype).max) if a.get('normalized') else x

    def rest(s): return {i: [A(x.get('translation', (0, 0, 0)), float), A(x.get('rotation', (0, 0, 0, 1)), float), A(x.get('scale', (1, 1, 1)), float)] for i, x in enumerate(s.nodes)}

    def at(s, clip, t):
        """What a clip says about each bone at this second."""
        a = next(x for x in s.j['animations'] if x['name'] == clip); out = {}
        for c in a['channels']:
            q = a['samplers'][c['sampler']]; T = s.read(q['input'])[:, 0]; V = s.read(q['output']).astype(float); k = c['target']['path']
            if k not in ('translation', 'rotation', 'scale'): continue
            i = int(np.clip(np.searchsorted(T, t) - 1, 0, max(0, len(T) - 2))); f = 0 if len(T) < 2 else np.clip((t - T[i]) / (T[i + 1] - T[i]), 0, 1); p, r = V[i], V[min(i + 1, len(V) - 1)]
            if k == 'rotation' and p @ r < 0: r = -r
            x = p * (1 - f) + r * f; out[s.nodes[c['target']['node']]['name'], k] = x / np.linalg.norm(x) if k == 'rotation' else x
        return out, float(max(s.read(q['input'])[-1, 0] for q in a['samplers']))


def matrix(t, q, s):
    x, y, z, w = q; R = A([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]); M = np.eye(4); M[:3, :3] = R * s; M[:3, 3] = t; return M


def bones(g, rest):
    """Where each bone is."""
    up = {c: i for i, n in enumerate(g.nodes) for c in n.get('children', [])}; W = {}
    def of(i):
        if i not in W: W[i] = (of(up[i]) if i in up else np.eye(4)) @ matrix(*rest[i])
        return W[i]
    k = g.j['skins'][0]; I = g.read(k['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); return np.stack([of(j) @ m for j, m in zip(k['joints'], I)]), {g.nodes[i].get('name'): of(i) for i in range(len(g.nodes))}, [g.nodes[j]['name'] for j in k['joints']]


def bodies(g, B):
    for m in g.j['meshes']:
        for p in m['primitives']:
            a = p['attributes']; V = g.read(a['POSITION']).astype(float); J = g.read(a['JOINTS_0']).astype(int); W = g.read(a['WEIGHTS_0']).astype(float); W /= W.sum(1, keepdims=True); P = np.einsum('ni,nijk,nk->nj', W, B[J][:, :, :3], np.c_[V, np.ones(len(V))]); yield g.j['materials'][p['material']]['name'].split('_')[1], P, g.read(p['indices']).reshape(-1, 3).astype(np.int32), g.read(a['TEXCOORD_0']), J, W


def save(path, parts):
    d = {}
    for i, (n, w, V, F, uv) in enumerate(parts): d[f'{i}.V'], d[f'{i}.F'], d[f'{i}.uv'] = V.astype(np.float32), F.astype(np.int32), uv.astype(np.float32)
    np.savez_compressed(path, names=A([p[0] for p in parts]), what=A([p[1] for p in parts]), smooth=np.ones(len(parts), bool), **d)


LOOK = dict(head='dragon', body='dragon', wing='wing', horn='horn')

if __name__ == '__main__' and sys.argv[2] != 'head':
    g, c = Glb(sys.argv[1]), Glb(sys.argv[2]); t, out, z, size = float(sys.argv[4]), sys.argv[5], *[float(x) for x in (sys.argv[6:8] + ['0', '1'][len(sys.argv) - 6:])]; r = g.rest(); said, long = c.at(sys.argv[3], t)
    for (n, k), x in said.items(): r[g.name[n]][('translation', 'rotation', 'scale').index(k)] = x
    B, _, names = bones(g, r); parts, body = [], []
    for w, V, F, uv, J, W in bodies(g, B): V = V * size + [0, 0, z]; parts.append(('dragon.' + w, LOOK[w], V, F, uv)); body.append((V, J, W, F, w))
    save(out, parts); V = np.concatenate([p[2] for p in parts]); print(f'{sys.argv[3]} {t} of {long:.2f} s: x {V[:, 0].min():.1f} to {V[:, 0].max():.1f}, y {V[:, 1].min():.2f} to {V[:, 1].max():.2f}, z {V[:, 2].min():.1f} to {V[:, 2].max():.1f}')
    k = np.cumsum([0] + [len(b[0]) for b in body]); np.savez_compressed(out[:-4] + '.body.npz', V=np.concatenate([b[0] for b in body]).astype(np.float32), J=np.concatenate([b[1] for b in body]).astype(np.uint8), W=np.concatenate([b[2] for b in body]).astype(np.float32), F=np.concatenate([b[3] + n for b, n in zip(body, k)]).astype(np.int32), kind=np.concatenate([[b[4]] * len(b[0]) for b in body]), names=names)


def rims(F):
    """The open edges, as closed lines."""
    E = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); n = F.max() + 1; k = set((E[:, 0] * n + E[:, 1]).tolist()); nxt = {int(a): int(b) for a, b in E if int(b) * n + int(a) not in k}; out = []
    while nxt:
        a, b = nxt.popitem(); line = [a]
        while b != a and b in nxt: line.append(b); b = nxt.pop(b)
        out.append(line)
    return out


if __name__ == '__main__' and sys.argv[2] == 'head':
    g = Glb(sys.argv[1]); r = g.rest(); q = r[g.name['jaw']][1]; a = np.radians(float(sys.argv[4]) if len(sys.argv) > 4 else 20) / 2; w = A([np.sin(a), 0, 0, np.cos(a)]); x1, y1, z1, w1 = q; x2, y2, z2, w2 = w
    r[g.name['jaw']][1] = A([w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2, w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2, w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2, w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2])          # the jaw hangs open
    B, at, names = bones(g, r); H = at['head'][:3, 3]; back = H - (at['neck_012'][:3, 3] - H) * 0; nose = None; parts = []; mine = {i for i, n in enumerate(names) if n.startswith(('head', 'jaw', 'eye', 'lip', 'tongue', 'mouth', 'throat')) or n in ('neck_012', 'neck_011')}
    for w, V, F, uv, J, W in bodies(g, B):
        on = (W * np.isin(J, list(mine))).sum(1) > .5; f = F[on[F].all(1)]; u, i = np.unique(f, return_inverse=True)
        if len(u): parts.append([w, V[u], i.reshape(-1, 3).astype(np.int32), uv[u]])
    allv = np.vstack([p[1] for p in parts]); print('head at', H.round(2), 'from', allv.min(0).round(2), 'to', allv.max(0).round(2)); out = [(('head.' + w), LOOK[w], V - H, F, uv) for w, V, F, uv in parts]
    q, i = np.unique(parts[0][1].round(5), axis=0, return_inverse=True); L = max(rims(i.reshape(-1)[parts[0][2]]), key=len); P = q[L] - H; c = P.mean(0); n = c / np.linalg.norm(c); g_ = np.random.default_rng(3); V = []          # where it was cut off: flesh, and the end of the spine
    for k, (f, up) in enumerate(((1.02, -.02), (.93, .035), (.72, .02), (.5, .05), (.3, .01))): V.append(c + (P - c) * f + n * (up + g_.normal(size=(len(P), 1)) * (.012 if k else 0)))
    m = len(P); V = np.vstack(V + [c[None]]); a = np.arange(m); b = (a + 1) % m; F = np.vstack([np.vstack([np.stack([k * m + a, k * m + b, k * m + m + b], 1), np.stack([k * m + a, k * m + m + b, k * m + m + a], 1)]) for k in range(4)] + [np.stack([4 * m + a, 4 * m + b, np.full(m, 5 * m)], 1)]); f0 = V[F[0]]; F = F if np.cross(f0[1] - f0[0], f0[2] - f0[0]) @ n > 0 else F[:, ::-1]; out.append(('head.cut', 'flesh', V, F, V[:, :2]))
    save(sys.argv[3], out)
    for w, V, F, uv in parts: q, i = np.unique(V.round(5), axis=0, return_inverse=True); L = [l for l in rims(i.reshape(-1)[F]) if len(l) > 7]; print(w, len(V), len(F), 'open edges', [(len(l), q[l].mean(0).round(2).tolist()) for l in L][:8])
