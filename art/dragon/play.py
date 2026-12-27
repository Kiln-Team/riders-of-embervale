# SPDX-License-Identifier: MIT
"""Plays the finished clips one after the other, as the game does: play.py <folder of the clips> <out.npz> <clip[:seconds]> ... A loop is shown for its seconds (glide_right+look:8 with the look down as the game lays it over neck and head), a link until its `next`; between two clips lies a short fade. The lean is what the tables order; where there is none, what the loop is made for.
Writes a scene for draw.py, seen from the front quarter, and for jolts.py, which finds every jerk."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, show
from flight import FPS, sm, keys
from rig import A, nose_up, lean_left

r = show.dragon().rig; n = len(r.names); G = r.rest().copy(); G[:, :3, 3] *= show.dragon().size; Gi = np.linalg.inv(G)


def matrices(Q, X):
    x, y, z, w = np.moveaxis(Q, -1, 0); R = np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*Q.shape[:2], 3, 3); L = np.zeros((*Q.shape[:2], 4, 4)); L[..., :3, :3], L[..., :3, 3], L[..., 3, 3] = R, X, 1; M = L.copy()
    for i in range(1, n): M[:, i] = M[:, r.parent[i]] @ L[:, i]
    return np.einsum('tjab,jbc->tjac', M, Gi)


ON = FPS                                                                                    # pictures an old clip is kept playing under the next one's fade
NOSE = dict(plunge=(-61., 0), plunge_fire=(-61., 0), dive=(-61., 0), dive_fire=(-61., 0), launch=(45., 0), hover=(40., 0), hover_fire=(40., 0))
def looked(W, q, side, m):
    """The layer 'look' over a loop: from the first picture a second and a half to come, as long to go. The part is what look_down turns away from the glide's first picture, neck and head only."""
    L = np.load(f'{W}/look_down{side}.npz')['Q'].astype(float); ref = np.load(f'{W}/glide.npz')['Q'][0].astype(float); u = np.arange(len(q)) / FPS; w = np.minimum(sm(u / 1.5), sm((m / FPS - u) / 1.5)); q = q.copy(); J = [i for i, x in enumerate(r.names) if x.startswith('neck_') or x == 'head']; l = L[np.arange(len(q)) % (len(L) - 1)][:, J]; c = ref[J] * (-1, -1, -1, 1)
    mul = lambda a, b: np.concatenate([a[..., 3:] * b[..., :3] + b[..., 3:] * a[..., :3] + np.cross(a[..., :3], b[..., :3]), a[..., 3:] * b[..., 3:] - (a[..., :3] * b[..., :3]).sum(-1, keepdims=True)], -1)
    d = mul(np.broadcast_to(c, l.shape), l); d = clips.slerp(np.broadcast_to(A((0, 0, 0, 1.)), d.shape), d, w[:, None, None]); q[:, J] = mul(q[:, J], d); return q


def followed(W, q, side, m):
    """The same for `follow_left` and `follow_right`: neck and head turned to where the rider looks, .8 s to come and .8 to go."""
    ref = clips.still(np.load(f'{W}/glide.npz')['Q'][:1])[0].astype(float); L = clips.follow(side)[0][0]; u = np.arange(len(q)) / FPS; w = np.minimum(sm(u / .8), sm((m / FPS - u) / .8)); q = q.copy(); J = [r.i(x) for x in (*clips.FOLLOW, 'eye_L', 'eye_R')]
    mul = lambda a, b: np.concatenate([a[..., 3:] * b[..., :3] + b[..., 3:] * a[..., :3] + np.cross(a[..., :3], b[..., :3]), a[..., 3:] * b[..., 3:] - (a[..., :3] * b[..., :3]).sum(-1, keepdims=True)], -1)
    d = np.broadcast_to(mul(ref[J] * (-1, -1, -1, 1), L[J]), (len(q), len(J), 4)); d = clips.slerp(np.broadcast_to(A((0, 0, 0, 1.)), d.shape), d, w[:, None, None]); q[:, J] = mul(q[:, J], d); return q


def played(W, order, level=False):
    """The clips one after the other, each faded in over the one before. -> joints rest -> posed, how she leans (nose up, roll right), [(clip, the second it begins)]"""
    Q = X = E = None; starts, more = [], []
    was = dict(NOSE); NOSE.clear() if level else None                                      # level: the loops are flown straight ahead, only what a clip itself orders is added
    for k in order:
        k, _, s = k.partition(':'); k, _, layer = k.partition('+'); z = np.load(f'{W}/{k}.npz'); s = float(s) if s else float(z['next']); m = int(round(s * FPS)); b = k if k in clips.PLAIN else k.split('_left')[0].split('_right')[0]; fade = clips.BLEND.get(b, clips.FADE); f = int(fade * FPS) if Q is not None else 0; L = len(z['Q']) - 1; i = np.arange(m + ON + 1); i = i % L if z['loop'] else np.minimum(i, L); q, x = z['Q'][i].astype(float), z['X'][i].astype(float); u = np.arange(len(i)) / FPS if z['loop'] else i / FPS
        if layer in ('left', 'right'): q = followed(W, q, 1 if layer == 'right' else -1, m)
        elif layer: q = looked(W, q, '_left' if k.endswith('_left') else '_right' if k.endswith('_right') else '', m)
        if 'way' in z.files: w = z['way']; roll = np.interp(u, w[:, 0], np.unwrap(np.radians(w[:, 2]))); e = np.c_[np.interp(u, w[:, 0], w[:, 1]), np.degrees(roll)]
        else: e = np.tile((NOSE.get(b, (3., 0))[0], clips.BANK * (k.endswith('_right') * 1. - k.endswith('_left') * 1.)), (len(i), 1)) if b in clips.LOOPS else None
        if e is None and b not in clips.LINKS: e = np.zeros((len(i), 2))                      # on the ground (standing.py): nothing is ordered here
        if e is None: a_, b_ = (NOSE.get(v, (3., 0))[0] for v in clips.LINKS[b][:2]); g = sm(u / float(z['next'])); e = np.c_[a_ + (b_ - a_) * g, np.full(len(u), clips.BANK * (k.endswith('_right') * 1. - k.endswith('_left') * 1.) * (b not in clips.PLAIN))]
        side = -1 if k.endswith('_left') and b not in clips.PLAIN else 1
        if b in clips.LEAN or b == 'fall_in': more.append((b, side, 0 if Q is None else len(Q) - ON - 1))
        if Q is None: Q, X, E = q, x, e; starts = [(k, 0.)]
        else:
            c = len(Q) - ON - 1; t = np.minimum(np.arange(len(Q) - c) / f, 1.)[:, None]; t = t * t * (3 - 2 * t); h = len(t); starts.append((k, c / FPS)); Q = np.concatenate([Q[:c], clips.slerp(Q[c:], q[:h], t[..., None]), q[h:]]); X = np.concatenate([X[:c], X[c:] * (1 - t[..., None]) + x[:h] * t[..., None], x[h:]]); E = np.concatenate([E[:c], E[c:] * (1 - t) + e[:h] * t, e[h:]])
    NOSE.update(was); M = matrices(Q, X); M[..., :3, 3] /= show.dragon().size; k = np.ones(31) / 31; E = np.stack([np.convolve(np.pad(E[:, j], 15, 'edge'), k, 'valid') for j in (0, 1)], 1)
    for b, side, a in more:                                                                 # a blow is not to be seen before it comes: what a clip adds stays as sharp as it was written
        u = np.arange(len(E) - a) / FPS
        if b == 'fall_in': E[a:] = clips.dropped(30., rows=1 / FPS)[0][:len(u), 1:3]
        else: E[a:] += np.c_[keys(u, clips.LEAN[b][0]), side * keys(u, clips.LEAN[b][1])]
    return M, E, starts


if __name__ == '__main__':
    W, out, *order = sys.argv[1:]; M, E, starts = played(W, order); N = len(M); print('PLAYS', *(f'{k} {s:.2f}' for k, s in starts), 'to', round(N / FPS, 2)); R = np.stack([nose_up(a) @ lean_left(-b) for a, b in E])
    np.savez(out, **{'a.B': show.world(M, R, np.tile(show.PIVOT, (N, 1))), 'a.level': np.ones(N, int), 'a.heat': np.zeros(N), 'cam': np.tile((-31, 11, 36, 0, 4.4, -1, 58, 0, .1), (N, 1)), 'sun': A((-.45, .72, .52)), 'fog': A((0, 10, 0.))}); print('SCENE', N, 'pictures')
