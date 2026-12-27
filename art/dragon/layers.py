#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""layers.py [MODELS] [--check]: every picture of a layer that adds says something about every joint of that layer.

The game adds to each joint of such a layer the turn from the layer's reference (look_ahead, the glide's first picture) to the picture, and a joint for which a picture has no channel it takes as she was built, not as "leave
it alone". Where the glide's first picture isn't as she was built, that turns the joint. So it was with `ridden` until 25 December: only five spikes were meant, the rest of the picture was she as she was built, and the front
of her neck came up by 25 degrees and the rest bent down again whenever somebody sat on her.
clips.py lays the reference's pose there now, and writes it. This does the same to a file that was written before, for the pictures of the layer `ridden`: a joint they leave alone gets the reference's own pose. Everything
else in the file stays byte for byte, so it needs no folder of the artist's. --check changes nothing and lists what is wrong in all the layers. After it: standfire.py, size.py, game.py."""
import json, struct, sys
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from standfire import Clips, mats, vector, T

ROOT = Path(__file__).resolve().parents[2]; AHEAD = 'look_ahead'
NECK, EYES = [f'neck_{i:03d}' for i in range(1, 13)] + ['head'], ['eye_L', 'eye_R']           # as game.py has them


def layers(table):
    """-> {name: (its joints, its pictures)}, as game.py builds them"""
    L, a = table['layer'], table.get('aim'); out = dict(look=(NECK + EYES, [n for k in ('look_back', 'look_down') for n in L[k]['clips']]), tail=(L['ride_tail_left_left']['joints'], [n for k in L if k.startswith('ride_tail') for n in L[k]['clips']]), ridden=(L['ridden']['joints'], list(L['ridden']['clips'])))
    if 'bow' in table: out['bow'] = table['bow']['joints'], list(table['bow']['clips'])
    if a: out.update(aim=(a['joints'], [n for k in (a, *(a[k] for k in ('stand', 'walk') if k in a)) for n in k['clips']]), breath=(a['breathes'], list(a['breath'])))
    return out


def owns(name, joint):
    """Whether that picture of the layer `ridden` means something by this joint: the spikes in the rider's lap; for a look to the side also what turns (clips.FOLLOW); all of them for a jerk."""
    return joint.startswith('spike_') or name.startswith('slip_') or name.startswith('follow_') and joint in (*NECK[6:], *EYES)


def told(file, name): return {(file.nodes[c['target']['node']]['name'], c['target']['path']) for c in file.clips[name]['channels']}


def wrong(files, table):
    """-> [(layer, picture, joint, degrees, metres)]: what the game adds to a joint for want of a channel, or in `ridden` to one that is to be left alone; those worth a word"""
    own = next(f for f in files if AHEAD in f.clips); q, x = (v[0] for v in own.at(AHEAD, np.zeros(1))); out = []
    for layer, (joints, names) in layers(table).items():
        for n in names:
            f = next(f for f in files if n in f.clips); has = told(f, n); u, y = (v[0] for v in f.at(n, np.zeros(1)))
            for j in joints:
                k = own.i[j]; left = layer == 'ridden' and not owns(n, j)
                a = np.degrees(np.linalg.norm(vector(mats(q[k]).T @ mats(u[k])))) if left or (j, 'rotation') not in has else 0.; b = np.linalg.norm(x[k] - y[k]) if left or (j, 'translation') not in has else 0.
                if a > .02 or b > .0005: out.append((layer, n, j, round(float(a), 2), round(float(b), 4)))
    return out


def mend(path, joints, names):
    """The reference's pose for each joint that one of these pictures leaves alone, and a channel for every other one. -> how many channels are new or other ones"""
    f = Clips(path); g, data = f.g, bytearray(f.data[:f.g['buffers'][0]['byteLength']]); data.extend(b'\0' * (-len(data) % 4)); start = len(data); acc, known, new = g['accessors'], {}, 0; q, x = (v[0] for v in f.at(AHEAD, np.zeros(1)))
    def put(raw, **a):
        if raw not in known: acc.append(dict(bufferView=len(g['bufferViews']), byteOffset=len(data) - start, **a)); data.extend(raw); data.extend(b'\0' * (-len(raw) % 4)); known[raw] = len(acc) - 1
        return known[raw]
    for n in names:
        a = f.clips[n]; has = {(c['target']['node'], c['target']['path']): c for c in a['channels']}; end = float(f.times(n)[-1]); u, y = (v[0] for v in f.at(n, np.zeros(1)))
        for j in joints:
            k = f.i[j]
            for way, v, is_, rest in (('rotation', q[k], u[k], f.nodes[k]['rotation']), ('translation', x[k], y[k], f.nodes[k]['translation'])):
                v = is_ if owns(n, j) else v; near = np.abs(v - is_ * (np.sign(v @ is_) if way == 'rotation' else 1)).max() < 4e-5
                if near and ((k, way) in has or way == 'translation' and np.abs(v - np.array(rest, float)).max() < 1e-4): continue
                raw = np.round(np.array((v, v)) * 32767).astype('<i2').tobytes() if way == 'rotation' else np.array((v, v), '<f4').tobytes(); when = put(np.array((0, end), '<f4').tobytes(), componentType=5126, count=2, type='SCALAR', min=[0.], max=[end])
                a['samplers'].append(dict(input=when, output=put(raw, **(dict(componentType=5122, count=2, type='VEC4', normalized=True) if way == 'rotation' else dict(componentType=5126, count=2, type='VEC3'))), interpolation='LINEAR')); new += 1
                if (k, way) in has: has[k, way]['sampler'] = len(a['samplers']) - 1
                else: a['channels'].append(dict(sampler=len(a['samplers']) - 1, target=dict(node=k, path=way)))
        used = sorted({c['sampler'] for c in a['channels']}); a['samplers'] = [a['samplers'][i] for i in used]
        for c in a['channels']: c['sampler'] = used.index(c['sampler'])
    if new:
        g['bufferViews'].append(dict(buffer=0, byteOffset=start, byteLength=len(data) - start)); g['buffers'][0]['byteLength'] = len(data); text = json.dumps(g, separators=(',', ':')).encode(); text += b' ' * (-len(text) % 4)
        Path(path).write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(text) + len(data)) + struct.pack('<I4s', len(text), b'JSON') + text + struct.pack('<I4s', len(data), b'BIN\0') + bytes(data))
    return new


def main(models, check):
    table = json.loads((models / 'dragon-flight.json').read_text()); joints, names = layers(table)['ridden']; file = models / 'dragon-clips.glb'
    if not check: print(file.name, mend(file, joints, names), 'channels made')
    found = wrong([Clips(models / Path(n).name) for n in table['files']], table)
    for layer, n in dict.fromkeys(x[:2] for x in found): print(f'{layer}: {n} turns', ', '.join(f'{j} ({a} degrees, {b} m)' for l, m, j, a, b in found if (l, m) == (layer, n)))
    print(len(found), 'joints are turned or moved that nobody meant'); return bool(found)


if __name__ == '__main__': a = [x for x in sys.argv[1:] if x != '--check']; sys.exit(main(Path(a[0]) if a else ROOT / 'models', '--check' in sys.argv))
