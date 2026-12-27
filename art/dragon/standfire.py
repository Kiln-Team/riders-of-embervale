#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""standfire.py [MODELS]: her neck with a rider of her own on it as she stands and walks, and that rider's fire there. Writes models/dragon-stand-fire-clips.glb and its rows in models/dragon-flight.json; then size.py,
game.py make, game.py install.

The bow. Her own clips for the ground put her neck up at 80 degrees and fold it over, as a wild one stands. With somebody on it that is a wall they cling to,
and it looks terrible. So a layer of its own, `bow`, lowers it to one long bow (BOW) while one of her own rides her (the graph's number `ridden` at 3 to 5; a wild one and one that is being tamed keep the neck they have). How
much of it shows follows from how steep her own neck is at that moment: all of it as she stands, half as she walks, none as she lies or flies. So there is a clip of it for each clip of hers in which that changes, just as
long as that one, and her neck stays on one line from one into the other.

The fire is that of the air (aim.py) on four feet. burn_stand, burn_step_left and burn_step_right are the clips she has for standing and for a step on the spot, joint for joint, only that neck_007 to the head hold still in
her own axes as in every burn_ clip, her mouth straight ahead and 20 degrees down. The front of her neck is still steeper than in flight. It goes over in one long bow (LEAN), not in two joints, and so it has poses of its own
for the aim: aim_stand_<side>_<height>, which add the same turns as those for the air.
As she walks nothing is held still: she burns in the very clips of her walk (art/dragon/game.py), or her feet would have to stop for a fade, and only the two layers come over them. Her head goes with her steps by 4 degrees
there. For that neck there is a third set of poses, aim_walk_<side>_<height>. In a bend her neck is turned as well, about the way up: `aim.walk.turned` says by how much with the graph's number `turn` at 1, and the mod
takes that off the aim. burn_walk_out, in which she comes to a stand, is held like the steps: she nods in walk_out.
The layer `breath` is the one there is, and so is the table's mouth.reach. The clips she has stay as they are, byte for byte: this reads them out of their files and nothing else, so it needs no folder of the artist's and no model.
After clips.py, layers.py and aim.py write, which make what this reads, it has to run again."""
import json, struct, sys
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]; FILE = 'dragon-stand-fire-clips'
CLIPS = {'stand': 'burn_stand', 'step_left': 'burn_step_left', 'step_right': 'burn_step_right', 'walk_out': 'burn_walk_out'}
WALKS = {'walk': 'burn_walk', 'walk_left': 'burn_walk_left', 'walk_right': 'burn_walk_right', 'walk_in': 'burn_walk_in'}      # burnt in as they are; the names are those of the table's mouths
JOINTS = [f'neck_{i:03d}' for i in range(7, 13)] + ['head']                                   # as aim.py has them, and the two rows below
MOUTH = ['jaw'] + [f'tongue_{i}' for i in range(1, 5)] + ['lip_corner_L', 'lip_corner_R', 'throat_1', 'throat_2', 'throat_3'] + ['eyelid_upper_L', 'eyelid_lower_L', 'eyelid_upper_R', 'eyelid_lower_R']
NECK = [f'neck_{i:03d}' for i in range(1, 7)] + JOINTS; SPINES = ['spike_4', 'spike_5']
LEAN = np.array((1, .8, .6, .4, .2, .07, 0, 0.))                                               # how much of the bend between the front of her neck as she stands and as she flies is left at neck_006, 007, ... head
SWAY = np.array((1, .5, .15, 0, 0, 0, 0, 0.))                                                  # and how much of what breast and step do to it, as in the air (aim.py, EVENS)
BOW = 32, 40, 41, 37, 28, 24, 14, 4, -4, -10, -12, -13, -6                                      # degrees each piece of her neck, neck_001 to neck_012, and her head point up on average as she stands with somebody of her own on her. The rider sits on neck_005; between it and neck_006 she never bends (clips.py, still)
STEEP = 38., 82.                                                                               # neck_003 in her own clip so far up: none of the bow, and all of it
BOWS = dict(stand=('stand', 'waits', 'burn_stand'), walk=('walk', 'walk_left', 'walk_right', 'turn_left', 'turn_right'), step_left=('step_left', 'burn_step_left'), step_right=('step_right', 'burn_step_right'), walk_out=('walk_out', 'burn_walk_out'),
            **{n: (n,) for n in ('walk_in', 'turn_left_in', 'turn_right_in', 'turn_left_out', 'turn_right_out', 'lie_in', 'lie_out', 'land', 'land_beat', 'ride_take_off')})      # the clip of the bow: under which of hers it plays. The first two are loops, and stand still
ENDS = dict(step_left=(1, 1), step_right=(1, 1), walk_out=(.5, 1), walk_in=(1, .5), turn_left_in=(1, .5), turn_right_in=(1, .5), turn_left_out=(.5, 1), turn_right_out=(.5, 1), lie_in=(1, 0), lie_out=(0, 1), land=(0, 1), land_beat=(0, 1), ride_take_off=(1, 0))      # how much of it before and after them
WALKING = .5                                                                                  # so much of the bow as she walks
INTO, OUT = .45, .7                                                                            # seconds: her neck comes up out of the standing pose, no longer than anybody holds the key at least; and sinks back into it, as her head goes home in the air
WIDE = {5122: ('<i2', 2), 5126: ('<f4', 4)}; MANY = dict(SCALAR=1, VEC3=3, VEC4=4, MAT4=16)
T = lambda R: np.swapaxes(R, -1, -2)


def turn(v):
    a = np.linalg.norm(v, axis=-1)[..., None, None]; k = v / np.maximum(a[..., 0], 1e-12); K = np.zeros((*v.shape[:-1], 3, 3)); K[..., 0, 1], K[..., 0, 2], K[..., 1, 0], K[..., 1, 2], K[..., 2, 0], K[..., 2, 1] = -k[..., 2], k[..., 1], k[..., 2], -k[..., 0], -k[..., 1], k[..., 0]
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def vector(R):
    c = np.clip((np.trace(R, axis1=-2, axis2=-1) - 1) / 2, -1, 1); a = np.arccos(c); v = np.stack([R[..., 2, 1] - R[..., 1, 2], R[..., 0, 2] - R[..., 2, 0], R[..., 1, 0] - R[..., 0, 1]], -1); return v * (np.where(a > 1e-6, a / np.maximum(2 * np.sin(a), 1e-9), .5))[..., None]


def mats(q):
    x, y, z, w = np.moveaxis(np.asarray(q, float), -1, 0); return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*np.shape(q)[:-1], 3, 3)


def quats(R):
    a = lambda i, j: R[..., i, j]; z = np.zeros(R.shape[:-2]); K = np.stack([a(0, 0) - a(1, 1) - a(2, 2), z, z, z, a(0, 1) + a(1, 0), a(1, 1) - a(0, 0) - a(2, 2), z, z, a(0, 2) + a(2, 0), a(1, 2) + a(2, 1), a(2, 2) - a(0, 0) - a(1, 1), z, a(2, 1) - a(1, 2), a(0, 2) - a(2, 0), a(1, 0) - a(0, 1), a(0, 0) + a(1, 1) + a(2, 2)], -1).reshape(*R.shape[:-2], 4, 4) / 3; Q = np.linalg.eigh(K)[1][..., 3]; return Q * np.where(Q[..., 3:] < 0, -1, 1)


class Clips:
    """A file of clips for her skeleton, as clips.py writes it."""
    def __init__(self, path):
        raw = Path(path).read_bytes(); n, = struct.unpack_from('<I', raw, 12); self.g = json.loads(raw[20:20 + n]); self.data = raw[28 + n:]; self.nodes = self.g['nodes']; self.i = {x['name']: k for k, x in enumerate(self.nodes)}; self.parent = [-1] * len(self.nodes)
        for k, x in enumerate(self.nodes):
            for c in x.get('children', []): self.parent[c] = k
        assert all(p < k for k, p in enumerate(self.parent)); self.clips = {a['name']: a for a in self.g['animations']}

    def raw(self, i): a = self.g['accessors'][i]; o = self.g['bufferViews'][a['bufferView']].get('byteOffset', 0) + a.get('byteOffset', 0); return self.data[o:o + a['count'] * MANY[a['type']] * WIDE[a['componentType']][1]]
    def numbers(self, i): a = self.g['accessors'][i]; x = np.frombuffer(self.raw(i), WIDE[a['componentType']][0]).reshape(-1, MANY[a['type']]).astype(float); return x / 32767 if a.get('normalized') else x
    def times(self, name): return max((self.numbers(s['input'])[:, 0] for s in self.clips[name]['samplers']), key=lambda t: (t[-1], len(t)))

    def at(self, name, t):
        """-> turns [t, joint, 4] and places [t, joint, 3], each under its parent"""
        Q, X = (np.repeat(np.array([x[k] for x in self.nodes], float)[None], len(t), 0) for k in ('rotation', 'translation')); a = self.clips[name]
        for c in a['channels']:
            s = a['samplers'][c['sampler']]; k, v = self.numbers(s['input'])[:, 0], self.numbers(s['output']); i = np.clip(np.searchsorted(k, t, 'right') - 1, 0, max(len(k) - 2, 0)); j = np.minimum(i + 1, len(k) - 1); u = np.clip((t - k[i]) / np.maximum(k[j] - k[i], 1e-9), 0, 1)[:, None]; p, q = v[i], v[j]
            if c['target']['path'] == 'rotation': y = p * (1 - u) + np.where((p * q).sum(-1, keepdims=True) < 0, -q, q) * u; Q[:, c['target']['node']] = y / np.linalg.norm(y, axis=-1, keepdims=True)
            else: X[:, c['target']['node']] = p * (1 - u) + q * u
        return Q, X

    def stands(self, Q, X):
        """The same in her own axes. -> [t, joint, 3, 3], [t, joint, 3]"""
        R, M, P = mats(Q), np.zeros((*Q.shape[:2], 3, 3)), np.zeros((*Q.shape[:2], 3))
        for i, p in enumerate(self.parent): M[:, i] = R[:, i] if p < 0 else M[:, p] @ R[:, i]; P[:, i] = X[:, i] if p < 0 else P[:, p] + np.einsum('tab,tb->ta', M[:, p], X[:, i])
        return M, P


def under(R): return T(R[..., :-1, :, :]) @ R[..., 1:, :, :]                                    # each joint under the one before it


def home(air):
    """neck_006 to head as every burn_ clip holds them (aim.py, home), out of burn_glide itself. -> [8, 3, 3]"""
    J = [air.i[n] for n in NECK[5:]]; t = air.times('burn_glide')[:-1]; R = air.stands(*air.at('burn_glide', t))[0][:, J]; rest = air.stands(np.array([[x['rotation'] for x in air.nodes]]), np.array([[x['translation'] for x in air.nodes]]))[0][0, J]
    near = lambda m: (lambda u, _, v: u @ v)(*np.linalg.svd(m)); S = np.diag((-1., 1, 1)); m = (R[:, 0] @ rest[0].T).mean(0); H = [near(m + S @ m @ S) @ rest[0]]; E = vector(R[:, 0] @ H[0].T); H += [near((T(turn(E * SWAY[k])) @ R[:, k]).mean(0)) for k in range(1, 8)]
    H = np.array(H); off = np.degrees(np.linalg.norm(vector(T(turn(E[:, None] * SWAY[:, None]) @ H) @ R), axis=-1)).max(); assert off < .1, f'burn_glide holds her head otherwise: {off:.2f} degrees'; return H


class Rider:
    """What the layers add to her neck for a rider, as the game does it: still pictures against look_ahead. The bow comes first, then `ridden`, then the aim."""
    def __init__(self, own, air, ground):
        pic = lambda c, n, names: c.at(n, np.zeros(1))[0][0, [c.i[x] for x in names]]; self.air, self.K = air, [own.i[n] for n in NECK]; self.ahead, self.sits, self.left, self.right = (pic(own, n, NECK) for n in ('look_ahead', 'ridden', 'follow_left', 'follow_right'))
        self.aims = lambda n: T(mats(self.ahead[6:])) @ mats(pic(air, n, JOINTS)); self.spines = lambda n: pic(air, n, SPINES); self.round = {s: vector(T(mats(self.ahead[6:])) @ mats(q[6:])) for s, q in ((-1, self.left), (1, self.right))}
        off = np.degrees(np.linalg.norm(vector(T(mats(self.ahead)) @ mats(self.sits)), axis=-1)).max(); assert off < .02, f'`ridden` bends her neck by {off:.2f} degrees: layers.py first'
        self.level = own.stands(*own.at('look_ahead', np.zeros(1)))[0][0, self.K]; self.rest = own.stands(*(np.array([[x[k] for x in own.nodes]], float) for k in ('rotation', 'translation')))[0][0, self.K[-1]]
        up = self.rises(ground, *ground.at('stand', ground.times('stand')[:-1])).mean(0); more = np.array(BOW) - up; more[5] = more[4]; self.bends = T(self.level) @ np.array((1., 0, 0)) * -np.radians(np.diff(np.r_[0, more]))[:, None]; print('her own neck as she stands', up.round().astype(int).tolist(), 'and with the bow', (up + more).round().astype(int).tolist())

    def rises(self, her, Q, X):
        """Degrees each piece of her neck, and her head, point up. -> [t, 13]"""
        M, P = her.stands(Q, X); d = np.concatenate([np.diff(P[:, self.K], axis=1), (M[:, self.K[-1]] @ self.rest.T @ np.array((0, 0, 1.)))[:, None]], 1); return np.degrees(np.arctan2(d[..., 1], np.hypot(d[..., 0], d[..., 2]) * np.sign(d[..., 2] + 1e-9)))

    def bow(self, share): return turn(np.asarray(share, float)[..., None, None] * self.bends)      # so much of the bow, neck_001 to head

    def shares(self, her, name):
        """How much of the bow shows in each picture of one of her clips, 1/30 s apart, both ends as in the loops beside it."""
        end = float(her.times(name)[-1]); t = np.arange(round(end * 30) + 1) * end / round(end * 30); x = np.clip((self.rises(her, *her.at(name, t))[:, 2] - STEEP[0]) / (STEEP[1] - STEEP[0]), 0, 1); a, b = ENDS[name]
        if name == 'ride_take_off': x = np.minimum.accumulate(x)                               # she crouches and is up: once down it doesn't come again
        k = np.hanning(15)[1:-1]; x = np.convolve(np.r_[np.full(6, x[0]), x, np.full(6, x[-1])], k / k.sum(), 'valid'); u = t / end; return t, x + (a - x[0]) * np.clip(1 - 3 * u, 0, 1) ** 2 + (b - x[-1]) * np.clip(3 * u - 2, 0, 1) ** 2

    def adds(self, side, share=1.):
        """The layers `bow` and `ridden`, neck_001 to head, while the second turns her head so many degrees to a side."""
        q, u = self.left if side < 0 else self.right, abs(side) / 70; q = self.sits * (1 - u) + np.where((self.sits * q).sum(-1, keepdims=True) < 0, -q, q) * u; return self.bow(share) @ T(mats(self.ahead)) @ mats(q / np.linalg.norm(q, axis=-1, keepdims=True))

    def follows(self, side): return turn(self.round[-1 if side < 0 else 1] * abs(side) / 70)     # and what aim.py takes it for

    def stands(self, her, Q, X, share=1.):
        """A clip as it is seen with somebody of her own on her."""
        Q = Q.copy(); Q[:, self.K] = quats(mats(Q[:, self.K]) @ self.adds(0, share)); return her.stands(Q, X)


def held(her, rider, name, t, H, lean, still, share):
    """That clip with neck_007 to head held still once somebody sits on her, and a mouth that waits for the breath's layer. lean: how neck_006 is turned from home as she stands, on average."""
    J = [her.i[n] for n in NECK[5:]]; Q, X = her.at(name, t); M = rider.stands(her, Q, X, share)[0]; E = vector(M[:, J[0]] @ T(turn(lean) @ H[0])); R = turn(E[:, None] * SWAY[:, None]) @ turn(lean * LEAN[:, None]) @ H; R[:, 0] = M[:, J[0]]; q = quats(under(R) @ T(rider.adds(0, share)[..., 6:, :, :]))
    s = np.sign((q[1:] * q[:-1]).sum(-1, keepdims=True)); q[1:] *= np.cumprod(np.where(s == 0, 1, s), 0); Q[:, J[1:]] = q
    for n in MOUTH: Q[:, her.i[n]], X[:, her.i[n]] = still[0][0, her.i[n]], still[1][0, her.i[n]]
    return Q, X


def poses(rider, places, H, lean, clip=None, share=1.):
    """Her neck for each place of the aim as she stands, for the layer: every joint turned in her own axes as in the pose for the air. clip: what the layer comes over, neck_007 to head each under the one before it, if that
    isn't held. -> {name of that one: {joint: quaternion}}"""
    S = turn(lean * LEAN[:, None]) @ H; clip = under(S) @ T(rider.adds(0, share)[6:]) if clip is None else clip; out = {}
    for n, p in places.items():
        side = (p['ridden'] - 4) * 70; W = [H[0]]
        for one in under(H) @ rider.follows(side) @ rider.aims(n): W.append(W[-1] @ one)
        out[n] = {**dict(zip(NECK, rider.ahead)), **dict(zip(JOINTS, quats(mats(rider.ahead[6:]) @ T(clip @ rider.adds(side, share)[6:]) @ under(np.array(W) @ T(H) @ S)))), **dict(zip(SPINES, rider.spines(n)))}
    return out


def near(m): u, _, v = np.linalg.svd(m); return u @ v


def walking(her, rider, aims, places, H):
    """Her walk with the aim of `poses` over it. -> degrees her neck is turned to the right in the bend to the right, {name: where her mouth is while she aims ahead}"""
    J, K = [her.i[n] for n in JOINTS], rider.K; level = sorted(((places[n]['ridden'] - 4) * 70, p) for n, p in aims.items() if places[n]['climb'] == 0); sides = np.array([s for s, _ in level])
    def seen(clip, side):
        t = her.times(clip)[:-1]; Q, X = her.at(clip, t); i = int(np.clip(np.searchsorted(sides, side, 'right') - 1, 0, len(sides) - 2)); u = (side - sides[i]) / (sides[i + 1] - sides[i]); p, q = (np.array([level[k][1][n] for n in JOINTS]) for k in (i, i + 1))
        q = p * (1 - u) + np.where((p * q).sum(-1, keepdims=True) < 0, -q, q) * u; q /= np.linalg.norm(q, axis=-1, keepdims=True); add = rider.adds(side, WALKING); add[6:] = add[6:] @ T(mats(rider.ahead[6:])) @ mats(q); Q[:, K] = quats(mats(Q[:, K]) @ add); return her.stands(Q, X)
    head = {c: near(seen(c, 0)[0][:, J[-1]].mean(0)) for c in ('walk', 'walk_left', 'walk_right')}; left, right = (np.degrees(vector(head[c] @ head['walk'].T)) for c in ('walk_left', 'walk_right'))
    turned = (left[1] - right[1]) / 2; off = np.abs((left - (0, turned, 0), right + (0, turned, 0))).max(0); assert (off < (1, 1, 3)).all(), (left, right)      # one number is enough: it goes about the way up, and as far to the one side as to the other; she tilts her head a little into it
    return turned, {WALKS[c]: np.round((seen(c, dict(walk_left=turned, walk_right=-turned).get(c, 0))[1][:, her.i['mouth_fire']] * (-1, 1, 1)).mean(0), 2).tolist() for c in WALKS}


def main(models):
    air, ground, own_clips = (Clips(models / f'dragon-{n}.glb') for n in ('aim-clips', 'ground-clips', 'clips')); assert all(c.i == ground.i and all(np.allclose(x[k], y[k], atol=1e-5) for x, y in zip(c.nodes, ground.nodes) for k in ('rotation', 'translation')) for c in (air, own_clips))
    path = models / 'dragon-flight.json'; table = json.loads(path.read_text()); H = home(air); still = air.at('burn_glide', np.zeros(1)); buf, views, acc, known, anims = bytearray(), [], [], {}, []; homes = {}
    rider = Rider(own_clips, air, ground); flies = Clips(models / 'dragon-ride-clips.glb'); shares = {n: rider.shares(ground if n in ground.clips else flies, n) for n in BOWS if n in ENDS}; lean = vector(rider.stands(ground, *ground.at('stand', ground.times('stand')[:-1]))[0][:, ground.i['neck_006']] @ H[0].T).mean(0); aims = poses(rider, table['aim']['clips'], H, lean); named = {n: n.replace('aim_', 'aim_stand_') for n in aims}
    Q, X = ground.at('walk', ground.times('walk')[:-1]); goes = vector(rider.stands(ground, Q, X, WALKING)[0][:, ground.i['neck_006']] @ H[0].T).mean(0); walks = poses(rider, table['aim']['clips'], H, goes, near(mats(Q[:, [ground.i[n] for n in JOINTS]]).mean(0)), WALKING); turned, mouths = walking(ground, rider, walks, table['aim']['clips'], H)
    print('as she walks by', np.degrees(goes).round(1), f'degrees; in a bend it is turned by {turned:.1f}; her mouth at', mouths)
    print('the front of her neck is turned from where it is in flight by', np.degrees(lean).round(1), 'degrees')
    def put(raw, like, count, box=None):
        if (raw, like['type']) in known: return known[raw, like['type']]
        a = dict(bufferView=0, **({'byteOffset': len(buf)} if buf else {}), componentType=like['componentType'], count=count, type=like['type'], **({'normalized': True} if like.get('normalized') else {}), **(box or {})); buf.extend(raw); buf.extend(b'\0' * (-len(buf) % 4)); acc.append(a); known[raw, like['type']] = len(acc) - 1; return len(acc) - 1
    def copy(i): a = ground.g['accessors'][i]; return put(ground.raw(i), a, a['count'], {k: a[k] for k in ('min', 'max') if k in a})
    skin = dict(ground.g['skins'][0]); skin['inverseBindMatrices'] = copy(skin['inverseBindMatrices']); own = {ground.i[n] for n in JOINTS + MOUTH}
    for old, new in CLIPS.items():
        t = ground.times(old); t = np.round(np.arange(round(t[-1] * 30) + 1) / 30, 6) if len(t) < t[-1] * 29 else t; share = np.interp(t, *shares[old]) if old in shares else np.ones(len(t)); Q, X = held(ground, rider, old, t, H, lean, still, share); loops = old in table['states']
        if loops: Q[-1], X[-1] = Q[0] * np.sign((Q[0] * Q[-1]).sum(-1, keepdims=True)), X[0]
        a = ground.clips[old]; sa, ch = [], []
        for c in a['channels']:
            if c['target']['node'] in own: continue
            s = a['samplers'][c['sampler']]; sa.append(dict(input=copy(s['input']), output=copy(s['output']), interpolation='LINEAR')); ch.append(dict(sampler=len(sa) - 1, target=dict(c['target'])))
        f = t.astype('<f4'); when = put(f.tobytes(), dict(componentType=5126, type='SCALAR'), len(f), dict(min=[float(f[0])], max=[float(f[-1])]))
        for i in sorted(own):
            for v, rest, ty, way in ((Q[:, i], 'rotation', 'VEC4', 'rotation'), (X[:, i], 'translation', 'VEC3', 'translation')):
                if np.abs(v - np.array(ground.nodes[i][rest])).max() < 2e-5: continue
                still_ = np.ptp(v, axis=0).max() < 1e-6; w = v[[0, -1]] if still_ else v; g = f[[0, -1]] if still_ else f; k = put(g.tobytes(), dict(componentType=5126, type='SCALAR'), len(g), dict(min=[float(g[0])], max=[float(g[-1])])) if still_ else when
                raw = np.round(np.clip(w, -1, 1) * 32767).astype('<i2').tobytes() if way == 'rotation' else w.astype('<f4').tobytes(); sa.append(dict(input=k, output=put(raw, dict(componentType=5122 if way == 'rotation' else 5126, type=ty, normalized=way == 'rotation'), len(w)), interpolation='LINEAR')); ch.append(dict(sampler=len(sa) - 1, target=dict(node=i, path=way)))
        anims.append(dict(name=new, samplers=sa, channels=ch)); at = rider.stands(ground, Q, X, share)[1][:, ground.i['mouth_fire']] * (-1, 1, 1); homes[new] = np.round(at.mean(0), 2).tolist()
        moves = np.linalg.norm(at - at.mean(0), axis=1).max(); print(f'{new}: {t[-1]:.2f} s, {len(t)} pictures; her mouth at {homes[new]}, never more than {moves:.2f} m from there')
        e = table['states' if loops else 'links'][old]; e = {**{k: v for k, v in e.items() if k in ('seconds', 'blendIn', 'blendCurve', 'from', 'to', 'goOverAt', 'walked')}, 'clips': {new: dict(e['clips'][old])}}
        if loops: e['on'] = {new + '_on': INTO}; table['states'][old]['on'] = {'ride_' + old + '_on': OUT}
        table['states' if loops else 'links'][new] = e; table['flame'][new] = [0, e['seconds'] if loops else e['goOverAt']]
        if old in table['moments']: table['moments'][new] = table['moments'][old]
    f = np.array((0, .1), '<f4'); when = put(f.tobytes(), dict(componentType=5126, type='SCALAR'), 2, dict(min=[0.], max=[float(f[1])]))
    called = {n: n.replace('aim_', 'aim_walk_') for n in walks}
    for name, pose in [(named[n], p) for n, p in aims.items()] + [(called[n], p) for n, p in walks.items()]:
        sa = [dict(input=when, output=put(np.round(np.array((q, q)) * 32767).astype('<i2').tobytes(), dict(componentType=5122, type='VEC4', normalized=True), 2), interpolation='LINEAR') for q in pose.values()]
        anims.append(dict(name=name, samplers=sa, channels=[dict(sampler=k, target=dict(node=ground.i[x], path='rotation')) for k, x in enumerate(pose)]))
    for name in BOWS:
        t, x = shares.get(name, (np.array((0, .1)), np.full(2, dict(stand=1., walk=WALKING).get(name)))); g = t.astype('<f4'); when = put(g.tobytes(), dict(componentType=5126, type='SCALAR'), len(g), dict(min=[float(g[0])], max=[float(g[-1])])); q = quats(mats(rider.ahead) @ rider.bow(x))
        anims.append(dict(name='bow_' + name, samplers=[dict(input=when, output=put(np.round(np.clip(q[:, k], -1, 1) * 32767).astype('<i2').tobytes(), dict(componentType=5122, type='VEC4', normalized=True), len(g)), interpolation='LINEAR') for k in range(len(NECK))], channels=[dict(sampler=k, target=dict(node=ground.i[n], path='rotation')) for k, n in enumerate(NECK)]))
        print(f'bow_{name}: {t[-1]:.2f} s,', ' '.join(f'{v:.2f}' for v in x[::max(1, len(x) // 16)]))
    table['bow'] = dict(comment='Her neck lowered while one of her own carries somebody on the ground (art/dragon/standfire.py): each clip of the layer `bow`, whether it loops, and under which of hers it plays.', joints=NECK, clips={'bow_' + n: dict(loop=n not in ENDS, under=list(c)) for n, c in BOWS.items()})
    table['aim']['stand'] = dict(comment='The same places of the aim for her neck as she stands (art/dragon/standfire.py): what the layer `aim` shows over the clips in `burns`.', burns=sorted(CLIPS.values()), clips={named[n]: dict(p) for n, p in table['aim']['clips'].items()})
    table['aim']['walk'] = dict(comment='And for her neck as she walks, over the clips of her walk themselves. turned: degrees to the right her neck is turned by the bend with the number `turn` at 1, which the aim has to make up for.', turned=round(float(turned), 1), clips={called[n]: dict(p) for n, p in table['aim']['clips'].items()})
    views = [dict(buffer=0, byteOffset=0, byteLength=len(buf))]; g = dict(asset=dict(version='2.0', generator='art/dragon'), scene=0, scenes=[dict(nodes=[0])], nodes=ground.nodes, skins=[skin], animations=anims, accessors=acc, bufferViews=views, buffers=[dict(byteLength=len(buf))])
    text = json.dumps(g, separators=(',', ':')).encode(); text += b' ' * (-len(text) % 4); (models / f'{FILE}.glb').write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(text) + len(buf)) + struct.pack('<I4s', len(text), b'JSON') + text + struct.pack('<I4s', len(buf), b'BIN\0') + bytes(buf))
    table['aim']['mouth']['home'] = dict(sorted({**table['aim']['mouth']['home'], **homes, **mouths}.items())); table['files'][f'models/{FILE}.glb'] = sorted((*CLIPS.values(), *named.values(), *called.values(), *('bow_' + n for n in BOWS)))
    for k in ('states', 'links', 'flame', 'moments'): table[k] = dict(sorted(table[k].items()))
    import re; t = json.dumps(table, indent=1); t = re.sub(r'\[\s+([^\[\]{}]*?)\s+\]', lambda q: '[' + ' '.join(q[1].split()) + ']', t); t = re.sub(r'\{\s+("(?:turn|climb|second)": [^{}]*?)\s+\}', lambda q: '{' + ' '.join(q[1].split()) + '}', t); path.write_text(t + '\n')       # as clips.py tells it
    print(f'{FILE}.glb', round((models / f'{FILE}.glb').stat().st_size / 1e6, 2), 'MB')


if __name__ == '__main__': main(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / 'models')
