#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The gold shafts on the long feathers of the Oathlight wings (armour l1) lie on the feathers' own shafts and bend with them.

  python3 art/model/shafts.py FILE...            bends them in finished models: models/armour/l1_pegasus.glb and its _lod1 (the farther levels have none)
  python3 art/model/shafts.py --check OLD NEW    proves that nothing else in NEW is different, and that the shafts lie where they should; 0 = yes

They were straight and hung on the joint at the feather's root alone. The feather is swept back and has a second joint near its tip: the shafts' ends stood 5 cm beside it at rest and 12 cm in flight (12-23, first seen
in the film as pale bars). armours/l1.py builds them right since then; this is for the models that were finished before. Rounded models: round_looks.py --off first, and round them again afterwards.
A file that is right already stays as it is."""
import json
import os
import struct
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'pegasus'))
sys.dont_write_bytecode = True
import feathers
import wing

TYPES = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}


def parts(data):
    """The glTF, its numbers, and views into them: material -> {attribute: array}."""
    size, = struct.unpack_from('<I', data, 12); doc, rest = json.loads(data[20:20 + size]), bytearray(data[20 + size:]); out = {}
    for q in doc['meshes'][0]['primitives']:
        for k, i in q['attributes'].items():
            a = doc['accessors'][i]; v = doc['bufferViews'][a['bufferView']]; n = int(a['type'][-1]); assert 'byteStride' not in v and 'sparse' not in a
            out.setdefault(doc['materials'][q['material']]['name'], {})[k] = (np.frombuffer(rest, TYPES[a['componentType']], a['count'] * n, 8 + v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, n), a)
    return doc, rest, out


def shafts(doc, gold):
    """(feather, side, its joint, the joint near its tip or None, the points of its gold shaft)"""
    names = [doc['nodes'][i]['name'] for i in doc['skins'][0]['joints']]; J, W = gold['JOINTS_0'][0], gold['WEIGHTS_0'][0].astype(float) / 65535
    for i in range(1, 11):
        for side in 'LR':
            b, t = (names.index(n) if n in names else None for n in (f'wing_primary{i:02d}_{side}', f'wing_primary{i:02d}_tip_{side}')); on = (W * (J == b)).sum(1) + ((W * (J == t)).sum(1) if t is not None else 0); v = np.flatnonzero(on > .99)
            if len(v):
                yield i, side, b, t, v


def places(i, side, P):
    """Where points lie on feather i: share of its length, and above and before the straight line from its root, in the feather's own frame."""
    q = wing.flights()[i - 1]; X = (P * [1 if side == 'L' else -1, 1, 1] - q['base']) @ q['F']; return q, X[:, 0] / q['L'], X


def bend(data):
    doc, rest, m = parts(data); g = m['AR_Main']; J, W = g['JOINTS_0'][0], g['WEIGHTS_0'][0]; done = 0
    for i, side, b, t, v in list(shafts(doc, g)):
        P, N = g['POSITION'][0], g['NORMAL'][0]; q, s, X = places(i, side, P[v].astype(float)); up, ahead, dup, dahead, share = feathers.shaft(i, s); far = s > .5
        if abs((X[far, 2] - ahead[far]).mean()) < .004:
            continue                                               # lies on the shaft already
        assert abs(X[far, 2].mean()) < .004 and (J[v][W[v] > 0] == b).all(), f'feather {i}: neither straight nor bent'
        flip = np.array([1 if side == 'L' else -1, 1, 1]); X[:, 1] += up; X[:, 2] += ahead; P[v] = (q['base'] + X @ q['F'].T) * flip
        n = (N[v].astype(float) * flip) @ q['F']; n[:, 0] -= n[:, 1] * dup + n[:, 2] * dahead; n /= np.linalg.norm(n, axis=1, keepdims=True); N[v] = (n @ q['F'].T) * flip          # a surface that is sheared turns the other way
        if t is not None:
            w = np.round(share * 65535).astype('<u2'); J[v] = 0; W[v] = 0; J[v, 0] = b; W[v, 0] = 65535 - w; J[v, 1] = np.where(w > 0, t, 0); W[v, 1] = w
        done += 1
    if not done:
        return data, 0
    a = g['POSITION'][1]; a['min'], a['max'] = g['POSITION'][0].min(0).tolist(), g['POSITION'][0].max(0).tolist(); text = json.dumps(doc, separators=(',', ':'), ensure_ascii=False).encode(); text += b' ' * (-len(text) % 4)
    return struct.pack('<4sIIII', b'glTF', 2, 20 + len(text) + len(rest), len(text), 0x4E4F534A) + text + rest, done


def check(old, new):
    (da, ra, a), (db, rb, b) = parts(old), parts(new); g = b['AR_Main']; own = np.zeros(len(g['POSITION'][0]), bool); off = [0.]; n = 0
    for i, side, _, t, v in shafts(db, g):
        _, s, X = places(i, side, g['POSITION'][0][v].astype(float)); up, ahead, _, _, share = feathers.shaft(i, s); own[v] = True; n += 1; off.append(np.hypot(X[:, 1] - up - .008, X[:, 2] - ahead).max())
        if t is not None:
            off.append(abs((g['WEIGHTS_0'][0][v] / 65535. * (g['JOINTS_0'][0][v] == t)).sum(1) - share).max())
    was = np.zeros(len(own), bool); [was.__setitem__(q[4], True) for q in shafts(da, a['AR_Main'])]
    for k in ('POSITION', 'NORMAL', 'JOINTS_0', 'WEIGHTS_0'):          # put the old shafts back: then all must be the same
        assert len(own) == len(was); g[k][0][own] = a['AR_Main'][k][0][own]
    for d in (da, db):
        for q in d['meshes'][0]['primitives']:
            d['accessors'][q['attributes']['POSITION']].update(min=0, max=0)
    good = da == db and ra == rb and (own == was).all() and max(off) < .010 and n == 18
    print(f"{'right' if good else 'WRONG'}: {n} gold shafts, {own.sum()} points, at most {max(off) * 100:.2f} cm (and hundredths) off the feather's shaft; all else {'the same' if ra == rb and da == db else 'DIFFERENT'}"); return good


if __name__ == '__main__':
    if sys.argv[1] == '--check':
        sys.exit(not check(*(open(p, 'rb').read() for p in sys.argv[2:4])))
    for p in sys.argv[1:]:
        data, n = bend(open(p, 'rb').read())
        if n:
            open(p + '.new', 'wb').write(data); os.replace(p + '.new', p)
        print(p, f'{n} gold shafts bent' if n else 'as it was')
