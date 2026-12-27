# SPDX-License-Identifier: MIT
"""packclips.py MODELS OUT MODEL.glb CLIPS [--new=FILE:clip,clip] [FILE ...]: the clips of a folder (npz, counted from the model's own rest: modelrest.py) put into her files dragon-*clips.glb.
MODELS is where the files lie, OUT where the new ones go (it may be the same folder), MODEL.glb the body with the legs she has. Every joint of a clip that already goes the way of the npz keeps its bytes; every other gets new keys, and
a way of its own if it had none. Clips the folder does not have keep theirs. Her leg joints get the places they have in the model, in every file. --new puts clips a file has not yet at its end.
Then it reads what it wrote and says how far a joint of it is from the npz, in millimeters of her model, and how much of the old file is still there byte for byte."""
import json, os, struct, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from oneclip import arr, between, keys_of, load, raw, skeleton, world

LEGS = 'thigh_', 'lower_leg_', 'hind_foot_', 'toe'


def played(g, d, an, n, joints):
    """Every joint's turn and place in the clip, picture by picture; and which it has a way of its own for."""
    N = g['nodes'][:joints]; Q = np.repeat(np.array([x.get('rotation', (0, 0, 0, 1)) for x in N], float)[None], n, 0); X = np.repeat(np.array([x.get('translation', (0, 0, 0)) for x in N], float)[None], n, 0); had = {}
    for c in an['channels']:
        w, i = c['target']['path'], c['target']['node']; had[i, w] = c
        if w == 'scale' or i >= joints: continue
        s = an['samplers'][c['sampler']]; k = np.round(arr(g, d, s['input'])[:, 0] * 60).astype(int); v = arr(g, d, s['output']); r = w == 'rotation'
        (Q if r else X)[:, i] = between(v, k, r, n) if len(k) > 1 else v
    return Q, X, had


def length(g, d, an): return int(round(max(arr(g, d, i)[-1, 0] for i in {s['input'] for s in an['samplers']}) * 60)) + 1
def off(v, u, turns): return 2 * np.arccos(np.clip(np.abs((u * v).sum(1)), 0, 1)).max() if turns else np.linalg.norm(u - v, axis=1).max()


def pack(old, new, places, folder, add=()):
    g, d = load(old); names, par = skeleton(old); n0 = len(par); before = json.loads(json.dumps(g)); at = {x: i for i, x in enumerate(names)}; blocks = []; kept = made = more = 0; want = {}
    for k, v in places.items(): g['nodes'][at[k]]['translation'] = v
    for name in add:
        assert all(a['name'] != name for a in g['animations']), name; g['animations'].append(dict(name=name, channels=[], samplers=[]))
    for an in g['animations']:
        f = f"{folder}/{an['name']}.npz"
        if not os.path.exists(f): continue
        z = np.load(f); Q, X = z['Q'].astype(float), z['X'].astype(float); Q /= np.linalg.norm(Q, axis=-1, keepdims=True); n = len(Q); s = np.sign((Q[1:] * Q[:-1]).sum(-1, keepdims=True)); Q[1:] *= np.cumprod(np.where(s == 0, 1, s), 0); assert Q.shape[1] == n0
        if an['channels']: assert length(g, d, an) == n, (an['name'], length(g, d, an), n)
        Q0, X0, had = played(g, d, an, n, n0); times, block, view = {}, bytearray(), len(g['bufferViews']) + len(blocks)
        def put(x, ty, short=False, box=False):
            x = np.ascontiguousarray(np.round(np.clip(x, -1, 1) * 32767) if short else x, '<i2' if short else '<f4'); a = dict(bufferView=view, **({'byteOffset': len(block)} if block else {}), componentType=5122 if short else 5126, count=len(x), type=ty, **({'normalized': True} if short else {})); a.update(dict(min=x.min(0).tolist(), max=x.max(0).tolist()) if box else {})
            block.extend(x.tobytes()); block.extend(b'\0' * (-len(block) % 4)); g['accessors'].append(a); return len(g['accessors']) - 1
        for i, x in enumerate(names):
            skin = x.startswith('wing_skin'); leg = x.startswith(LEGS)
            for v, v0, w, ty, tol in ((Q[:, i], Q0[:, i], 'rotation', 'VEC4', 1.2e-3 if skin else 4e-4), (X[:, i], X0[:, i], 'translation', 'VEC3', 2e-3 if skin else 5e-4)):
                r = w == 'rotation'; c = had.get((i, w))
                if off(v, v0, r) < tol * (1.5 if leg else 2.2): kept += 1; continue      # the keys in the file may be off by tol, and are rounded
                k = keys_of(v, r, tol); times[len(k)] = times[len(k)] if len(k) in times else put((k / 60)[:, None], 'SCALAR', box=True); s = dict(input=times[len(k)], output=put(v[k], ty, short=r), interpolation='LINEAR')
                if c: an['samplers'][c['sampler']] = s; made += 1
                else: an['samplers'].append(s); an['channels'].append(dict(sampler=len(an['samplers']) - 1, target=dict(node=i, path=w))); more += 1
        if block: blocks.append(bytes(block))
        want[an['name']] = Q, X
    # what nobody reads any more goes; the rest stays in the order it had
    whole = [(g, d, i) for i in range(len(before['bufferViews']))]; used = sorted({i for a in g['animations'] for s in a['samplers'] for i in (s['input'], s['output'])} | {s['inverseBindMatrices'] for s in g['skins']}); assert not g.get('images') and not g.get('meshes'); buf = bytearray(); acc, V, to, viewed = [], [], {}, {}
    for i in sorted(used, key=lambda i: (g['accessors'][i]['bufferView'], g['accessors'][i].get('byteOffset', 0), i)):
        a = dict(g['accessors'][i]); vi = a.pop('bufferView'); o0 = a.pop('byteOffset', 0); size = a['count'] * {5122: 2, 5126: 4}[a['componentType']] * dict(SCALAR=1, VEC3=3, VEC4=4, MAT4=16)[a['type']]; b = raw(before, d, i) if vi < len(whole) else blocks[vi - len(whole)][o0:o0 + size]; assert len(b) == size
        if vi not in viewed: buf.extend(b'\0' * (-len(buf) % 4)); viewed[vi] = len(V); V.append({**{k: x for k, x in (before['bufferViews'][vi] if vi < len(whole) else dict(buffer=0)).items() if k not in ('byteOffset', 'byteLength')}, 'byteOffset': len(buf), 'byteLength': 0})
        buf.extend(b'\0' * (-len(buf) % 4)); v = V[viewed[vi]]; o = len(buf) - v['byteOffset']; buf.extend(b); v['byteLength'] = len(buf) - v['byteOffset']; to[i] = len(acc); acc.append(dict(bufferView=viewed[vi], **({'byteOffset': o} if o else {}), **a))
    buf.extend(b'\0' * (-len(buf) % 4)); g['accessors'], g['bufferViews'], g['buffers'] = acc, V, [dict(byteLength=len(buf))]
    for a in g['animations']:
        live = sorted({c['sampler'] for c in a['channels']}); assert live == list(range(len(a['samplers'])))
        for s in a['samplers']: s['input'], s['output'] = to[s['input']], to[s['output']]
    for s in g['skins']: s['inverseBindMatrices'] = to[s['inverseBindMatrices']]
    j = json.dumps(g, separators=(',', ':'), ensure_ascii=False).encode(); j += b' ' * (-len(j) % 4); tmp = f'{new}.part'
    with open(tmp, 'wb') as f: f.write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(buf)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(buf), b'BIN\0') + bytes(buf))
    big = os.path.getsize(old); os.replace(tmp, new); g1, d1 = load(new); worst = (0., '', '', 0.); foot = (0., '', '', 0.); alike = 0; toes = [i for i, x in enumerate(names) if x.startswith(LEGS)]
    for a in before['animations']:                                                             # the clips the folder does not have, and every way that was kept
        b = next(b for b in g1['animations'] if b['name'] == a['name']); assert a['channels'] == b['channels'][:len(a['channels'])]
        for c in a['channels']:
            s, t = a['samplers'][c['sampler']], b['samplers'][c['sampler']]; e = all(raw(before, d, s[k]) == raw(g1, d1, t[k]) for k in ('input', 'output')); alike += e; assert e or a['name'] in want
    for a in g1['animations']:
        if a['name'] not in want: continue
        Q, X = want[a['name']]; Q1, X1, _ = played(g1, d1, a, len(Q), n0); e = np.linalg.norm(world(Q1, X1, par)[1] - world(Q, X, par)[1], axis=-1)
        for on, m in (('all', e), ('leg', e[:, toes])):
            k = np.unravel_index(m.argmax(), m.shape); h = float(m[k]), a['name'], names[toes[k[1]] if on == 'leg' else k[1]], k[0] / 60
            if on == 'all': worst = max(worst, h)
            else: foot = max(foot, h)
    say = lambda h: f'{h[0] * 1000:.0f} mm ({h[1]}, {h[2]}, {h[3]:.2f} s)'
    print(f'{os.path.basename(new)}: {len(want)} of {len(g1["animations"])} clips written, {made} ways new, {more} added, {alike} byte for byte as before; {big} -> {os.path.getsize(new)} bytes; off at most {say(worst)}, a leg {say(foot)}', flush=True)


def main(args):
    new = dict(x[6:].split(':') for x in args if x.startswith('--new=')); models, out, model, folder, *files = [x for x in args if not x.startswith('--')]; legs = {x['name']: x['translation'] for x in load(model)[0]['nodes'] if x.get('name', '').startswith(LEGS)}; assert len(legs) == 30, len(legs); os.makedirs(out, exist_ok=True)
    for f in files or sorted(x[:-4] for x in os.listdir(models) if x.startswith('dragon-') and x.endswith('clips.glb')):
        if 'thigh_L' not in {x.get('name') for x in load(f'{models}/{f}.glb')[0]['nodes']}: continue      # her riders' clips
        pack(f'{models}/{f}.glb', f'{out}/{f}.glb', legs, folder, [x for x in new.get(f, '').split(',') if x])


if __name__ == '__main__': main(sys.argv[1:])
