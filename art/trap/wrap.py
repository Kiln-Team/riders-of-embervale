#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wrap.py <file.glb> ...: brings texture coordinates that run on (the ropes along their length, the far net's mesh both ways) near 0. The last step of every export; a second run changes nothing.

The game keeps them as half floats, and the cook refuses a model whose coordinates are off by more than 0.002 (uvs_match_f16), which is anything beyond 8. Those pictures repeat at every whole number, so each triangle gives
up whole steps of 4; a corner whose triangles differ in that is there twice, with the same place, normal and tangent. A picture that doesn't repeat lies between 0 and 1 and is never moved.
After it comes art/tools/round_looks.py, before the cook; it keeps the full quality in art/full."""
import json
import struct
import sys
import numpy as np

STEP, OFF = 4, .001          # within 4 the half float is off by less than 0.001
KIND = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDE = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
half = lambda uv: float(np.abs(uv - uv.astype(np.float16).astype(np.float32)).max())


def read(path):
    b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; return json.loads(b[20:20 + n]), b[28 + n:]


def take(g, data, i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; t, w = KIND[a['componentType']], WIDE[a['type']]
    assert not v.get('byteStride') or v['byteStride'] == w * t().itemsize, 'mixed attributes'
    return np.frombuffer(data, t, a['count'] * w, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, w)


def near(uv, tri):
    """The corners' new places and which old corner each is: (old corner per new one, moved by per new one, triangles)."""
    k = STEP * np.floor((uv[tri].mean(1) + STEP / 2) / STEP); key = np.c_[tri.ravel(), np.repeat(k, 3, 0)].astype(np.int64)
    new, at = np.unique(key, axis=0, return_inverse=True); return new[:, 0], new[:, 1:].astype(np.float32), at.reshape(-1, 3)


def wrap(path):
    g, data = read(path); out, views, access = bytearray(), [], []; said = []

    def put(a, kind, like, target):
        while len(out) % 4: out.append(0)
        views.append(dict(buffer=0, byteOffset=len(out), byteLength=a.nbytes, target=target)); out.extend(a.tobytes()); e = dict(bufferView=len(views) - 1, componentType=like, count=len(a), type=kind)
        if kind == 'VEC3' and like == 5126: e.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        access.append(e); return len(access) - 1

    for m in g['meshes']:
        for p in m['primitives']:
            assert set(p['attributes']) <= {'POSITION', 'NORMAL', 'TANGENT', 'TEXCOORD_0'} and not p.get('targets'), p['attributes']
            has = {k: take(g, data, i) for k, i in p['attributes'].items()}; tri = take(g, data, p['indices']).reshape(-1, 3).astype(np.int64); uv = has['TEXCOORD_0']; was = half(uv)
            if uv.min() < -.01 or uv.max() > 1.01:
                old, by, tri = near(uv, tri); has = {k: a[old] for k, a in has.items()}; has['TEXCOORD_0'] = (has['TEXCOORD_0'] - by).astype(np.float32)
            now = has['TEXCOORD_0']; n = len(now); assert n < 65535, (path, n)
            assert half(now) < OFF * 2, f'{path} {g["materials"][p["material"]]["name"]}: still off by {half(now):.4f}, {now.min(0)} to {now.max(0)}'
            p['attributes'] = {k: put(a, {2: 'VEC2', 3: 'VEC3', 4: 'VEC4'}[a.shape[1]], 5126, 34962) for k, a in has.items()}; p['indices'] = put(tri.astype(np.uint16).reshape(-1, 1), 'SCALAR', 5123, 34963)
            said.append(f'{g["materials"][p["material"]]["name"]} {len(uv)} to {n}, off {was:.4f} to {half(now):.4f}, {now.min(0).round(1).tolist()} to {now.max(0).round(1).tolist()}')
    while len(out) % 4: out.append(0)
    g['bufferViews'], g['accessors'], g['buffers'] = views, access, [dict(byteLength=len(out))]; j = json.dumps(g, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    open(path, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(out)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(out), b'BIN\0') + bytes(out)); print(path.rsplit('/', 1)[-1], '|', ' | '.join(said))


if __name__ == '__main__': [wrap(p) for p in sys.argv[1:]]
