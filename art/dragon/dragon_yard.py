# SPDX-License-Identifier: MIT
"""By day at her roost: she bends down to a small one and smells at it, stretches back and wings, rubs her cheek on her own arm. Additions only. All begin and end in `stand`; hands and feet stay on their places.
LEGSHAPE=<legs> LOW=<folder of lod1.npz> onlegs.py <folder of the clips, with `stand`> dragon_yard.py <name ...>: makes them, as at_home.py does.
Then modelrest.py <folder> models/dragon.glb <out> <name ...>, and onlegs.py <out> dragon_yard.py write models <dragon-ground-clips.glb>: dragon-yard-clips.glb, with the skeleton at rest as that file has it, and its table dragon-yard.json."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
import at_home as H
from ground import path
from standing import shakes
from flight import sm

N_, none = S.NECKS, [0.] * 12
bump = lambda t, a, b, c, d: sm((t - a) / (b - a)) * (1 - sm((t - c) / (d - c)))


def sniffs(T): return bump(T, 2.2, 2.5, 3.0, 3.2) + .8 * bump(T, 3.45, 3.65, 4.1, 4.3)


# somebody small stands before her nest: she sees it, the neck lets the head down in a bow, she smells it from one side to the other, gives it a soft push of warm breath, and the root of the neck takes the head up again
SNIFF = 7.6
S.LINKS['sniff_low'] = ('stand', 'stand', SNIFF, dict(high=[(0, 'A'), (.7, 3.08), (2.2, 2.64), (3.6, 2.58), (4.7, 2.62), (6.2, 3.06), (SNIFF, 'B')], pitch=[(0, 'A'), (.7, 1.5), (2.2, -4.5), (4.6, -4.), (6.1, 1.6), (SNIFF, 'B')], roll=[(0, 'A'), (2.2, 1.2), (3.4, 1.8), (4.2, -1.2), (5.6, .4), (SNIFF, 'B')], yaw=[(0, 'A'), (1.8, 0), (3.2, 1.2), (4.1, -1.2), (5.6, 0), (SNIFF, 'B')], side=[(0, 'A'), (2., .10), (3.4, .14), (4.3, -.10), (6., 0), (SNIFF, 'B')], ahead=[(0, 'A'), (.8, .48), (2.3, .82), (4.6, .90), (6.2, .5), (SNIFF, 'B')],
    neck=[(0, 'A'), (2.2, N_['stand']), (5.2, N_['stand']), (SNIFF, 'B')], mouth=[(0, 'A'), (2.3, 0, 1.6, 8.2), (4.8, 0, 1.6, 8.4), (SNIFF, 'B')], look=[(0, 'A'), (2.3, -22, 0, 0), (4.8, -16, 0, 0), (SNIFF, 'B')],
    jaw=[(0, 'A'), (1.6, 2), (2.2, 3.5), (3.2, 2.5), (3.7, 4), (4.3, 2), (4.75, 7), (5.2, 6), (5.7, 2), (SNIFF, 'B')], throat=[(0, 'A'), (4.3, 0), (4.8, .30), (5.4, .05), (SNIFF, 'B')], lids=[(0, 'A'), (.3, .05), (1.9, .12), (2.8, .30), (4.2, .34), (4.65, .92), (5.05, .85), (5.5, .12), (SNIFF, 'B')], breath=[(0, 'A'), (1.4, .2), (3.1, 1.8), (4.2, 2.4), (5.1, -.8), (6.2, .6), (SNIFF, 'B')],
    tail=[(0, 'A'), (2.4, S.TAILS['down']), (5.0, S.TAILS['down']), (SNIFF, 'B')], sway=[(0, 'A'), (1.6, 1.4), (3.2, -1.3), (4.7, 1.2), (6.2, -.4), (SNIFF, 'B')], fan_l=[(0, 'A'), (2.2, 6, 1.2), (4.4, 6, 1.2), (SNIFF, 'B')], fan_r=[(0, 'A'), (2.4, 6, 1.2), (4.5, 6, 1.2), (SNIFF, 'B')],
    plus=dict(jaw=lambda T: 1.1 * sniffs(T) * np.sin(2 * np.pi * 3.4 * T), breath=lambda T: .35 * sniffs(T) * np.sin(2 * np.pi * 3.4 * T))))
H.WAYS['sniff_low'] = ('head', .085, -.03, .9, [(0., 'A'), (.15, 'A'), (.95, (N_['watch'], none, (.15, 3.0, 7.8), (-30, 4, 5))), (2.15, (N_['stand'], none, (.05, 1.75, 8.15), (-27, 0, 0))), (2.8, (N_['stand'], none, (.30, 1.48, 8.2), (-22, 5, 6))), (3.35, (N_['stand'], none, (.34, 1.62, 8.25), (-17, 4, 7))), (4.05, (N_['stand'], none, (-.28, 1.50, 8.25), (-20, -5, -7))), (4.45, (N_['stand'], none, (-.12, 1.48, 8.25), (-21, -1, -2))), (4.85, (N_['stand'], none, (0, 1.62, 8.55), (-10, 0, 0))), (5.15, (N_['stand'], none, (0, 1.66, 8.48), (-12, 0, 0))), (6.3, (N_['watch'], none, (.1, 3.0, 7.9), (-24, 2, 2))), (SNIFF, 'B')])

# a stretch that goes through her from behind to the front: she leans back off her planted hands, breast low, neck long, and yawns; rises, breast out; then each wing for itself, up over the back, a shiver in it, and the hand is set down where it stood
STRETCH = 11.4


def arm(k, a, out):
    """One arm off the ground from second a on for 2.7 s, half open over her back. out: 1 left, -1 right."""
    e = STRETCH
    return {f'on_{k}': [(0, 'A'), (a, 1), (a + .45, 0), (a + 2.0, 0), (a + 2.5, 1), (e, 'B')], f'hand_{k}': [(a, a + 2.62, 'B', 1.5)], f'fan_{k}': [(0, 'A'), (a, 4, 1.2), (a + 1.2, 10, 1.5), (a + 2.6, 4, 1.2), (e, 'B')]}, dict(tuck=[(a, 1.6), (a + .55, 1.0), (a + 1.25, .62), (a + 1.6, .60), (a + 2.05, 1.35), (a + 2.4, 1.55)], lift=[(a, 0.), (a + .55, 26.), (a + 1.25, 46.), (a + 1.6, 48.), (a + 2.05, 24.), (a + 2.4, 2.)], sweep=[(a, 0.), (a + 1.25, -18.), (a + 1.6, -22.), (a + 2.05, -30.), (a + 2.4, 0.)])


(HL, WL), (HR, WR) = arm('l', 5.3, 1), arm('r', 8.0, -1)
S.LINKS['stretch'] = ('stand', 'stand', STRETCH, dict({**HL, **HR, **{k: [(0, 'A')] + WL[k] + WR[k] + [(STRETCH, 'B')] for k in WL}},
    high=[(0, 'A'), (.5, 3.10), (1.5, 2.62), (2.6, 2.56), (3.6, 3.20), (4.4, 3.36), (5.3, 3.12), (6.5, 3.20), (7.9, 3.02), (9.2, 3.20), (10.6, 3.02), (STRETCH, 'B')], pitch=[(0, 'A'), (.5, 2), (1.5, -7), (2.6, -8), (3.6, 4), (4.4, 7), (5.3, 2), (6.6, 4), (7.9, 1), (9.2, 4), (10.6, .5), (STRETCH, 'B')], roll=[(0, 'A'), (5.0, 0), (5.7, 6), (6.8, 8), (7.8, 0), (8.4, -6), (9.5, -8), (10.6, 0), (STRETCH, 'B')], yaw=[(0, 'A'), (5.2, 0), (6.6, -4), (7.9, 0), (9.3, 4), (10.6, 0), (STRETCH, 'B')],
    side=[(0, 'A'), (4.7, 0), (5.45, -.60), (7.0, -.70), (7.95, 0), (8.2, .55), (9.7, .70), (10.7, 0), (STRETCH, 'B')], ahead=[(0, 'A'), (.5, .5), (1.6, -.35), (2.7, -.50), (3.7, .60), (4.4, .75), (5.3, .5), (6.6, .3), (7.9, .45), (9.3, .3), (10.6, .5), (STRETCH, 'B')],
    neck=[(0, 'A'), (1.6, N_['out']), (2.8, N_['out']), (4.2, N_['up']), (5.4, N_['watch']), (STRETCH, 'B')], mouth=[(0, 'A'), (1.7, 0, 1.6, 8.2), (2.7, 0, 1.9, 8.2), (4.2, 0, 4.4, 6.9), (5.4, 0, 3.0, 7.6), (STRETCH, 'B')], look=[(0, 'A'), (1.7, 6, 0, 0), (2.7, 16, 0, 0), (4.2, 10, 0, 0), (5.4, -14, 0, 0), (STRETCH, 'B')],
    jaw=[(0, 'A'), (1.4, 6), (2.0, 34), (2.65, 37), (3.05, 5), (5.8, 3), (6.4, 9), (7.2, 3), (9.1, 8), (9.9, 3), (STRETCH, 'B')], throat=[(0, 'A'), (1.5, .1), (2.4, .75), (3.1, .1), (4.4, 0), (STRETCH, 'B')], lids=[(0, 'A'), (.9, .2), (1.9, .95), (2.7, .95), (3.3, .2), (4.2, .5), (4.9, .1), (6.2, .75), (7.0, .6), (7.5, .1), (8.9, .75), (9.7, .6), (10.3, .1), (STRETCH, 'B')], breath=[(0, 'A'), (1.2, .4), (2.6, 2.6), (3.3, .4), (4.4, 2.6), (5.4, -.4), (6.6, 1.6), (7.7, -.3), (9.3, 1.6), (10.5, -.4), (STRETCH, 'B')],
    tail=[(0, 'A'), (1.6, S.TAILS['high']), (2.8, S.TAILS['high']), (4.2, S.TAILS['down']), (STRETCH, 'B')], sway=[(0, 'A'), (1.8, .8), (3.2, -.8), (5.9, 1.4), (7.6, -.2), (8.7, -1.4), (10.4, .3), (STRETCH, 'B')],
    elbow_l=[(0, 'A'), (1.6, .2, 1.6, -.8), (2.7, .2, 1.6, -.8), (4.0, 'A'), (STRETCH, 'B')], elbow_r=[(0, 'A'), (1.6, .2, 1.6, -.8), (2.7, .2, 1.6, -.8), (4.0, 'A'), (STRETCH, 'B')],
    stamps=[(7.92, 1, .15), (10.62, -1, .15)], plus=dict(look=shakes(1.95, 2.7, (.7, .7, 1.0), 3), lift=shakes(6.7, 7.4, (1.8,), 5), fan_l=shakes(6.65, 7.4, (2.4, .05), 6), fan_r=shakes(10.1, 10.9, (2.4, .05), 7))))
H.WAYS['stretch'] = ('head', .085, .0, .85, [(0., 'A'), (.15, 'A'), (.75, (N_['stand'], none, (.05, 2.2, 7.8), (-20, 0, 0))), (1.75, (N_['stand'], none, (0, 1.65, 7.9), (2, 3, 3))), (2.6, (N_['stand'], none, (0, 2.15, 7.95), (18, -3, -4))), (3.3, (N_['watch'], none, (0, 3.3, 7.4), (0, 0, 0))), (4.25, (N_['up'], none, (0, 4.7, 6.6), (12, 0, 0))), (5.2, (N_['watch'], none, (.2, 3.2, 7.5), (-12, 6, 0))), (6.5, (N_['watch'], none, (1.2, 2.9, 7.6), (-14, 22, 9))), (7.6, (N_['watch'], none, (.2, 3.0, 7.7), (-12, 0, 0))), (9.2, (N_['watch'], none, (-1.2, 2.9, 7.6), (-14, -22, -9))), (10.4, (N_['watch'], none, (-.1, 2.9, 7.8), (-14, 0, 0))), (STRETCH, 'B')])

def slower(K, t0=5.3, f=1.28):
    """The keys after second t0 take f times as long: a wing that big wants its time."""
    at = lambda t: t if t <= t0 else t0 + (t - t0) * f; two = lambda k: k[:4] in ('hand', 'foot'); return {k: v if k == 'plus' else [(at(q[0]), at(q[1]), *q[2:]) if two(k) else (at(q[0]), *q[1:]) for q in v] for k, v in K.items()}, at


a_, b_, end_, K_ = S.LINKS['stretch']; K_, later = slower(K_); S.LINKS['stretch'] = a_, b_, later(end_), K_; H.WAYS['stretch'] = (*H.WAYS['stretch'][:4], [(later(t), k) for t, k in H.WAYS['stretch'][4]])

# she rubs her cheek on her own left arm: no stone is as high as every size of hers needs it
SCRATCH = 7.4
S.LINKS['scratch'] = ('stand', 'stand', SCRATCH, dict(high=[(0, 'A'), (.6, 3.08), (1.8, 2.80), (4.9, 2.78), (6.2, 3.04), (SCRATCH, 'B')], pitch=[(0, 'A'), (1.8, -1.5), (4.9, -1.5), (6.2, 1.5), (SCRATCH, 'B')], roll=[(0, 'A'), (1.8, -3), (2.5, -4.2), (3.1, -2.8), (3.7, -4.2), (4.3, -2.8), (4.8, -3.6), (6.2, .5), (SCRATCH, 'B')], yaw=[(0, 'A'), (1.8, 5), (4.9, 5), (6.2, .5), (SCRATCH, 'B')], side=[(0, 'A'), (1.8, .15), (4.9, .15), (6.2, 0), (SCRATCH, 'B')], ahead=[(0, 'A'), (1.8, .30), (4.9, .30), (6.2, .5), (SCRATCH, 'B')],
    neck=[(0, 'A'), (1.8, H.HALF), (4.9, H.HALF), (SCRATCH, 'B')], bend=[(0, 'A'), (1.8, H.ROUND), (4.9, H.ROUND), (SCRATCH, 'B')], mouth=[(0, 'A'), (1.0, 3.4, 2.6, 7.2), (2.0, 6.2, 1.7, 5.4), (4.9, 6.2, 1.7, 5.4), (5.9, 3.0, 2.8, 7.3), (SCRATCH, 'B')], look=[(0, 'A'), (2.0, -10, 90, 0), (4.9, -10, 90, 0), (SCRATCH, 'B')],
    jaw=[(0, 'A'), (2.0, 3), (2.6, 4), (3.2, 2.5), (3.8, 4), (4.4, 2.5), (5.0, 3), (SCRATCH, 'B')], lids=[(0, 'A'), (1.5, .3), (2.1, .9), (4.7, .95), (5.3, .15), (SCRATCH, 'B')], breath=[(0, 'A'), (2.0, 1.2), (3.4, .2), (4.6, 1.8), (5.8, -.4), (SCRATCH, 'B')], tail=[(0, 'A'), (2., S.TAILS['down']), (SCRATCH, 'B')], sway=[(0, 'A'), (1.6, -1.8), (3.2, .8), (4.8, -1.0), (6.2, .5), (SCRATCH, 'B')]))
RUBS = [(2.05, .0), (2.65, 1.), (3.25, .0), (3.85, 1.), (4.4, .1), (4.85, .8)]
H.WAYS['scratch'] = ('head', .075, -.02, .95, [(0., 'A'), (.1, 'A'), (.95, (H.HALF, none, (3.2, 2.7, 7.4), (-18, 44, -6))), (1.6, (H.HALF, H.HOOK, (5.6, 2.1, 6.5), (-14, 74, 0)))] + [(t, (H.HALF, H.HOOK, (5.65 + 1.25 * w, 1.75 - .35 * w, 5.02 - .60 * w), (-14 + 8 * w, 92, -8 + 20 * w))) for t, w in RUBS] + [(5.45, (H.HALF, H.HOOK, (4.9, 2.3, 7.3), (-14, 58, -4))), (6.2, (N_['stand'], none, (1.6, 3.0, 7.9), (-14, 18, 0))), (SCRATCH, 'B')])


def smells(go):
    def f(T, *q): a, y, u, l, r = go(T, *q); w = sniffs(T); return a, y, u + 1.9 * w * np.sin(2 * np.pi * 3.4 * T), l, r
    return f


CLIPS = 'sniff_low', 'stretch', 'scratch'
S.OWN.update({n: H.way(n) for n in CLIPS}); S.OWN['sniff_low'] = smells(S.OWN['sniff_low'])
S.MOMENTS.update(sniff_low=dict(sniffs=[2.4, 3.6], breathesOut=[4.85]), stretch=dict(yawns=[[1.9, 2.8]], leftHandStrikes=[round(later(7.92), 2)], rightHandStrikes=[round(later(10.62), 2)]), scratch=dict(rubs=[[2.0, 4.9]]))


def rests_like(path, other):
    """The skeleton at rest as the accepted file has it: the cook takes only files that agree with her model there."""
    import json, struct
    def read(p): b = open(p, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), bytearray(b[28 + n:])
    def binds(d): a = d['accessors'][d['skins'][0]['inverseBindMatrices']]; o = d['bufferViews'][a['bufferView']]['byteOffset'] + a.get('byteOffset', 0); return slice(o, o + 64 * a['count'])
    d, blob = read(path); D, B = read(other); assert [n['name'] for n in d['nodes']] == [n['name'] for n in D['nodes']]; d['nodes'] = D['nodes']; d['skins'][0]['joints'] = D['skins'][0]['joints']; blob[binds(d)] = B[binds(D)]; j = json.dumps(d, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    open(path, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(blob)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob))


def write(W, models, other):
    import clips
    clips.SETS['yard'] = CLIPS; S.LINKS_OF.update({n: S.LINKS[n][:2] for n in CLIPS}); clips.BLEND = {**clips.BLEND, **{n: .4 for n in CLIPS}}; t = clips.write(W, f'{models}/dragon-yard-', 'yard'); rests_like(f'{models}/dragon-yard-clips.glb', other)
    clips.tell(dict(comment='Made by art/dragon/dragon_yard.py, in the shape of dragon-care.json.', files={'models/dragon-yard-clips.glb': sorted(CLIPS)}, **{k: t[k] for k in ('states', 'links', 'moments')}), f'{models}/dragon-yard.json')


if __name__ == '__main__': write(sys.argv[1], *sys.argv[3:5]) if sys.argv[2:3] == ['write'] else S.make(sys.argv[1], sys.argv[2:])
