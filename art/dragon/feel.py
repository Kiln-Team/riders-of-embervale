#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""feel.py [MODELS]: what her body does on top of her clips when a flight gets hard, so that her rider sees it from behind. Writes models/dragon-feel-clips.glb and `feel` in models/dragon-flight.json; then size.py, game.py make,
game.py install.

The pegasus answers speed, bank, dive and pull-up, and so should the dragon. Her clips have the strokes and the banks; the view shows them now (src/Dragon/Own/OwnCamera.cs). What they don't have
is weight that comes late: a tail that is left behind when she is torn out of a dive and then whips through, and wings that stay bent for as long as they hold her. That is a layer of its own, `feel`, that adds to her clips and
changes none of them: under each of those in UNDER a clip of its own begins with it and is as long. Only turns, no places, and nothing of her neck and head, which are finished.
All of it is in her own axes: degrees, wings up and tail up are positive."""
import json, re, struct, sys
from pathlib import Path
import numpy as np
from standfire import Clips, T, mats, quats, turn, ROOT

FILE = 'dragon-feel-clips'
TAIL = [f'tail_{i:03d}' for i in range(1, 17)]
WING = ['wing_arm', 'wing_forearm', 'wing_hand'], *[[f'wing_finger{f}_{k}' for f in range(1, 5)] for k in range(1, 5)]
WINGS = {n: k for k, ns in enumerate(([WING[0][0]], [WING[0][1]], [WING[0][2]], *WING[1:])) for n in ns}      # each joint: how far out it is, 0 the arm to 6 the last piece of the fingers. All four fingers bend alike, or the skin between them would fold
UPS = 6., 3., 4., 1.5, 2.5, 3., 3.                                                               # degrees each of these bends up under all of her weight: 23 at the tips, on top of what the clip has
SHUTS = 2., 0., 7., 0., 0., 0., 0.                                                              # and in towards her body in a plunge
#           clip: how long its wave takes from the root of her tail to its end, seconds; (seconds, degrees of each joint) of the tail; (seconds, share) of the wings under load; and of the wings drawn in
FEELS = {
    'feel_burst': ('ride_burst', .45, ((.3, 0), (.8, 3.2), (1.4, -2.6), (1.85, 0)), ((.6, 0), (1.15, 1), (1.6, .9), (2.25, 0)), ((0, 1), (.45, 0))),
    'feel_unfold': ('ride_unfold', .4, ((.15, 0), (.6, 2.6), (1.15, -2.1), (1.55, 0)), ((.4, 0), (.95, .85), (1.35, .75), (1.95, 0)), ()),
    'feel_surge': ('ride_surge', .35, ((.0, 0), (.4, 1.8), (.95, -2.0), (1.4, .7), (1.7, 0)), (), ()),
    'feel_fold': ('ride_fold', 0, (), (), ((.2, 0), (1.3, 1))),
    'feel_plunge': ('ride_plunge', 0, (), (), ((0, 1),)),
}
UNDER = {'feel_surge': ('ride_surge', 'ride_surge_low')}                                       # which of her clips it plays under, where it isn't just the one it was made for
LOOPS = ('feel_plunge',)


def keys(points, t):
    """Through these, soft at each of them."""
    if not points: return np.zeros(np.shape(t))
    x, y = np.array(points, float).T; i = np.clip(np.searchsorted(x, t, 'right') - 1, 0, max(len(x) - 2, 0)); j = np.minimum(i + 1, len(x) - 1); u = np.clip((t - x[i]) / np.maximum(x[j] - x[i], 1e-9), 0, 1); return y[i] + (y[j] - y[i]) * u * u * (3 - 2 * u)


def main(models):
    ride, own = (Clips(models / f'dragon-{n}.glb') for n in ('ride-clips', 'clips')); assert ride.i == own.i
    names = [f'{n}_{x}' for n in WINGS for x in 'LR'] + TAIL; J = [ride.i[n] for n in names]; ahead = mats(own.at('look_ahead', np.zeros(1))[0][0, J]); path = models / 'dragon-flight.json'; table = json.loads(path.read_text())
    buf, acc, anims, clips = bytearray(), [], [], {}
    def put(x, kind, **more): raw = x.tobytes(); acc.append(dict(bufferView=0, byteOffset=len(buf), componentType=kind, count=len(x), type={1: 'SCALAR', 4: 'VEC4', 16: 'MAT4'}[1 if x.ndim == 1 else x.shape[1]], **more)); buf.extend(raw); buf.extend(b'\0' * (-len(buf) % 4)); return len(acc) - 1
    skin = dict(ride.g['skins'][0]); skin['inverseBindMatrices'] = put(ride.numbers(skin['inverseBindMatrices']).astype('<f4'), 5126)
    for name, (clip, wave, tail, loads, shut) in FEELS.items():
        end = float(ride.times(clip)[-1]); t = np.arange(round(end * 30) + 1) * end / round(end * 30); M, _ = ride.stands(*ride.at(clip, t)); late = np.linspace(0, wave, 16)[None]; load, shuts = keys(loads, t), keys(shut, t); D = np.zeros((len(t), len(J), 3))
        for k, n in enumerate(names):
            if n in TAIL: D[:, k, 0] = keys(tail, t - late[0, TAIL.index(n)])                      # about her own x, to her left: her tail's end goes up
            else: side = 1 if n.endswith('_L') else -1; D[:, k, 2] = side * UPS[WINGS[n[:-2]]] * load; D[:, k, 1] = side * SHUTS[WINGS[n[:-2]]] * shuts
        q = quats(ahead @ (T(M[:, J]) @ turn(np.radians(D)) @ M[:, J])); s = np.sign((q[1:] * q[:-1]).sum(-1, keepdims=True)); q[1:] *= np.cumprod(np.where(s == 0, 1, s), 0); loops = name in LOOPS; sa, ch = [], []
        if loops: q[-1] = q[0]
        elif not shut or shut[-1][1] == 0: assert np.abs(q[-1] - quats(ahead)[None] * np.sign((q[-1] * quats(ahead)).sum(-1, keepdims=True))).max() < 1e-6, f'{name} is not over at its end'
        f = t.astype('<f4'); when = put(f, 5126, min=[float(f[0])], max=[float(f[-1])]); short = put(f[[0, -1]], 5126, min=[float(f[0])], max=[float(f[-1])])
        for k, i in enumerate(J):
            still = np.ptp(q[:, k], axis=0).max() < 1e-6; v = q[[0, -1], k] if still else q[:, k]; sa.append(dict(input=short if still else when, output=put(np.round(np.clip(v, -1, 1) * 32767).astype('<i2'), 5122, normalized=True), interpolation='LINEAR')); ch.append(dict(sampler=len(sa) - 1, target=dict(node=i, path='rotation')))
        anims.append(dict(name=name, samplers=sa, channels=ch)); clips[name] = dict(loop=loops, under=list(UNDER.get(name, (clip,))))
        Q, X = ride.at(clip, t); base = ride.stands(Q, X)[1]; Q[:, J] = quats(mats(Q[:, J]) @ T(ahead) @ mats(q)); P = ride.stands(Q, X)[1]; tip, last = ride.i['wing_finger1_4_L'], ride.i['tail_016']; d = lambda j, a: (P[:, j, a] - base[:, j, a])
        print(f'{name}: {end:.2f} s; the tip of a wing up by {d(tip, 1).max():.1f} m, out by {d(tip, 0).min():.1f} to {d(tip, 0).max():.1f}; the end of her tail from {d(last, 1).min():.1f} to {d(last, 1).max():.1f} m up')
    g = dict(asset=dict(version='2.0', generator='art/dragon'), scene=0, scenes=[dict(nodes=[0])], nodes=ride.nodes, skins=[skin], animations=anims, accessors=acc, bufferViews=[dict(buffer=0, byteOffset=0, byteLength=len(buf))], buffers=[dict(byteLength=len(buf))])
    text = json.dumps(g, separators=(',', ':')).encode(); text += b' ' * (-len(text) % 4); (models / f'{FILE}.glb').write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(text) + len(buf)) + struct.pack('<I4s', len(text), b'JSON') + text + struct.pack('<I4s', len(buf), b'BIN\0') + bytes(buf))
    table['feel'] = dict(comment='What her body does on top of her clips when a flight gets hard (art/dragon/feel.py): each clip of the layer `feel`, whether it loops, and under which of hers it plays.', joints=names, clips=clips); table['files'][f'models/{FILE}.glb'] = sorted(clips)
    t = json.dumps(table, indent=1); t = re.sub(r'\[\s+([^\[\]{}]*?)\s+\]', lambda q: '[' + ' '.join(q[1].split()) + ']', t); t = re.sub(r'\{\s+("(?:turn|climb|second)": [^{}]*?)\s+\}', lambda q: '{' + ' '.join(q[1].split()) + '}', t); path.write_text(t + '\n')       # as clips.py tells it


if __name__ == '__main__': main(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / 'models')
