#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The horse and the pegasus shut their eyes when they sleep. Their upper lid hangs on the joint of the eye (art/model), so an eye that rolls down round its own middle draws the lid over it: SHUT degrees, and it is closed.
python3 art/anim/eyes_shut.py models/warhorse.glb models/warhorse-care-clips.glb models/pegasus-care-clips.glb ...     in place, once, as the last step after armour_joints.py. Only the two eyes' tracks in the clips of LIDS change."""
import json
import struct
import sys
from pathlib import Path

import numpy as np

SHUT, GAZE = 58., (.87, 0., .48)                      # how far it rolls; where the left eye looks in the model
WAKES = ((0, 1), (.35, 1), (.6, .45), (.85, .75), (1.1, .1), (1.5, 0), (1.6, 1), (1.68, 1), (1.85, 0), (2.2, 0))
LIDS = {'bed_drop': ((0, 0), (.7, .25), (1.3, .55), (1.55, .15), (2.1, .6), (2.4, .45), (3., 1), (3.6, 1)), 'bed_sleep': ((0, 1), (12, 1)), 'bed_wake': WAKES,          # second, how far shut
        'bed_flat_in': ((0, 1), (.5, 1), (.8, .5), (2.2, .5), (2.9, 1), (3.4, 1)), 'bed_flat': ((0, 1), (12, 1)), 'bed_flat_out': ((0, 1), (.3, 1), (.6, .4), (.9, 0), (2.8, 0)),
        'nap_in': ((0, 0), (.8, .2), (1.4, .55), (1.7, .35), (2.4, .8), (2.6, .8)), 'nap': ((0, .8), (4., .8), (4.6, .5), (5.4, .5), (6.2, .8), (12, .8)), 'nap_out': ((0, .8), (.3, .8), (.55, 0), (.9, 0), (1., 1), (1.08, 1), (1.25, 0), (2., 0))}
# in the yard (yard.py): it enjoys the grooming, squeezes them shut in the dust, and blinks
LIDS |= {'greet': ((0, 0), (.5, 0), (.58, 1), (.66, 1), (.82, 0), (2.0, 0), (2.4, .35), (2.9, .35), (3.0, .9), (3.2, .5), (3.45, 0), (4.4, 0)), 'groom_in': ((0, 0), (1.3, 0), (2.0, .5), (2.2, .5)),
         'groom': ((0, .5), (1.6, .62), (3.6, .55), (4.0, .3), (5.2, .3), (5.35, 1), (5.45, 1), (5.7, .45), (8., .5)), 'groom_out': ((0, .5), (.25, .5), (.55, 0), (1.05, 0), (1.13, 1), (1.21, 1), (1.38, 0), (2., 0)),
         'shake': ((0, 0), (.35, 0), (.5, .85), (1.75, .8), (2.05, 0), (2.4, 0), (2.8, 0)), 'roll': ((0, 0), (1.9, 0), (1.98, 1), (2.06, 1), (2.25, 0), (3.2, 0), (3.7, .75), (5.2, .55), (6.1, .75), (6.6, 0), (9.67, 0))}
KIND = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5122: '<i2', 5121: 'u1', 5120: 'i1'}
WIDE = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16)


def load(path): b = Path(path).read_bytes(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), bytearray(b[28 + n:])


def read(j, B, i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; d = np.dtype(KIND[a['componentType']]); k = WIDE[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); s = v.get('byteStride') or d.itemsize * k
    x = np.stack([np.frombuffer(B, d, k, o + q * s) for q in range(a['count'])]); return np.maximum(x / np.iinfo(d).max, -1.) if a.get('normalized') else x.astype(float)


def add(j, B, x, kind):
    x = np.asarray(x, '<f4').reshape(len(x), -1); B.extend(b'\0' * (-len(B) % 4)); j['bufferViews'].append(dict(buffer=0, byteOffset=len(B), byteLength=x.nbytes)); B.extend(x.tobytes())
    j['accessors'].append(dict(bufferView=len(j['bufferViews']) - 1, componentType=5126, count=len(x), type=kind, **(dict(min=x.min(0).tolist(), max=x.max(0).tolist()) if kind == 'SCALAR' else {}))); return len(j['accessors']) - 1


def mat(q): x, y, z, w = np.moveaxis(q, -1, 0); return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*q.shape[:-1], 3, 3)
def times(a, b): ax, ay, az, aw = np.moveaxis(a, -1, 0); bx, by, bz, bw = np.moveaxis(b, -1, 0); return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def quat(R):
    w = np.sqrt(max(0, 1 + np.trace(R))) / 2
    if w > .1: return np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], 4 * w * w]) / (4 * w)
    e, v = np.linalg.eigh(R + R.T); a = v[:, -1]; s = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]); return np.r_[a * np.sqrt(1 - w * w) * (1 if s @ a >= 0 else -1), w]


def between(t, T, X, turn=False):
    """What a track says at t, straight between two keys."""
    if len(T) == 1: return np.repeat(X, len(t), 0)
    i = np.clip(np.searchsorted(T, t, 'right') - 1, 0, len(T) - 2); k = np.clip((t - T[i]) / (T[i + 1] - T[i]), 0, 1)[:, None]; a, b = X[i], X[i + 1]
    if turn: b = b * np.where((a * b).sum(1) < 0, -1, 1)[:, None]
    x = a + (b - a) * k; return x / np.linalg.norm(x, axis=1, keepdims=True) if turn else x


def eyes(model):
    """Of each eye in the model: its joint at rest and the middle of its ball."""
    j, B = load(model); s = j['skins'][0]; names = [j['nodes'][q]['name'] for q in s['joints']]; ib = read(j, B, s['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); out = {}
    p = next(p for p in j['meshes'][0]['primitives'] if j['materials'][p['material']]['name'] == 'WH_Eye'); P, J, W = (read(j, B, p['attributes'][k]) for k in ('POSITION', 'JOINTS_0', 'WEIGHTS_0')); on = J[np.arange(len(J)), W.argmax(1)]
    for n in ('eye_L', 'eye_R'): i = names.index(n); q = P[on == i]; out[n] = np.linalg.inv(ib[i]), (q.min(0) + q.max(0)) / 2
    return out


def shut(path, them):
    j, B = load(path)
    if j['asset'].get('extras', {}).get('eyesShut'): raise SystemExit(f'{path}: its eyes shut already; write the clips anew first')
    for a in j['animations']:
        if a['name'] not in LIDS: continue
        key = np.array(LIDS[a['name']], float)
        for n, (G0, c) in them.items():
            ch = {q['target']['path']: q for q in a['channels'] if j['nodes'][q['target']['node']]['name'] == n}; tr, Q, tt, X = (read(j, B, a['samplers'][ch[k]['sampler']][w]) for k in ('rotation', 'translation') for w in ('input', 'output')); tr, tt = tr[:, 0], tt[:, 0]; end = max(max(q[-1] for q in (tr, tt)), key[-1, 0])
            move = np.concatenate([np.arange(p[0], q[0], 1 / 30) for p, q in zip(key, key[1:]) if p[1] != q[1]] or [np.zeros(1)]); t = np.unique(np.concatenate([tr, tt, key[:, 0], move]).round(5)); t = t[(t <= end + 1e-6) & np.r_[True, np.diff(t) > 1e-3]]
            i = np.clip(np.searchsorted(key[:, 0], t, 'right') - 1, 0, len(key) - 2); k = np.clip((t - key[i, 0]) / (key[i + 1, 0] - key[i, 0]), 0, 1); k = k * k * (3 - 2 * k); lid = key[i, 1] + (key[i + 1, 1] - key[i, 1]) * k
            g = np.array(GAZE) * [1 if n == 'eye_L' else -1, 1, 1]; ax = np.cross([0, 1., 0], g); ax /= np.linalg.norm(ax); h = np.radians(SHUT * lid) / 2; K = np.c_[np.sin(h)[:, None] * ax, np.cos(h)]; R0, p0 = G0[:3, :3], G0[:3, 3]; r0 = quat(R0); inv = r0 * [-1, -1, -1, 1]
            L = times(times(np.repeat(inv[None], len(t), 0), K), np.repeat(r0[None], len(t), 0)); at = (np.einsum('tab,b->ta', mat(K), p0 - c) + c - p0) @ R0          # the roll round the ball's middle, in the joint's own axes
            q, x = between(t, tr, Q, True), between(t, tt, X); x = x + np.einsum('tab,tb->ta', mat(q), at); q = times(q, L); q *= np.cumprod(np.r_[1, np.where((q[1:] * q[:-1]).sum(1) < 0, -1, 1)])[:, None]; T = add(j, B, t, 'SCALAR')
            for w, y, kind in (('rotation', q, 'VEC4'), ('translation', x, 'VEC3')): a['samplers'].append(dict(input=T, output=add(j, B, y, kind), interpolation='LINEAR')); ch[w]['sampler'] = len(a['samplers']) - 1
        used = sorted({q['sampler'] for q in a['channels']}); a['samplers'] = [a['samplers'][i] for i in used]
        for q in a['channels']: q['sampler'] = used.index(q['sampler'])
    j['asset'].setdefault('extras', {})['eyesShut'] = SHUT; B.extend(b'\0' * (-len(B) % 4)); j['buffers'][0]['byteLength'] = len(B); J = json.dumps(j, separators=(',', ':')).encode(); J += b' ' * (-len(J) % 4)
    Path(path).write_bytes(struct.pack('<4sIIII', b'glTF', 2, 28 + len(J) + len(B), len(J), 0x4E4F534A) + J + struct.pack('<II', len(B), 0x004E4942) + bytes(B)); print(path, len(B) // 1024, 'KB')


if __name__ == '__main__':
    them = eyes(sys.argv[1])
    for p in sys.argv[2:]: shut(p, them)
