"""Pieces for the pegasus's wing that the seven craftable armours share (armours/t1_wings.py ... t7_wings.py). Lengths in metres; u, a and the joints: armour_wings.py.

  bone(W, 'forearm')             from where to where along the arm one stiff plate goes, with room for the joints
  lies(...)                      a plate on one bone, its two long edges cut as you like, with a relief
  over(W, joint, P, lift)        points laid onto the feathers from above: for everything that reaches behind the arm
  back(W, joint, u, a, ...)      a line that lies on the feathers and runs back over them, with its normals: for scales, cloth, fur, feathers
  card(p, C, N, wide, ...)       a strip with a drawing of its own along such a line
  cap(...)                       a turned boss on elbow or wrist"""
import math

import numpy as np

import forge as f
from forge import R, lerp, ss

unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
at_level = lambda *v: v[0] if f.LOD[0] > .9 else v[1] if f.LOD[0] > .45 else v[2] if f.LOD[0] > .2 else v[3]          # one value for each of the four levels
far = lambda: f.LOD[0] < .15


def bone(W, joint, room=.09):
    """Across (`a` in lies): up to .38 on the upper arm, .60 on the other two. Behind that the small feathers turn when the wing folds and come up through a stiff plate (wing_check's `feathers`). And 15 cm before the end of the hand: there the smallest feathers stand up round the edge."""
    return {'arm': (.29, W.ELBOW - room), 'forearm': (W.ELBOW + room, W.WRIST - room), 'hand': (W.WRIST + room, W.END - .15)}[joint]


def noise(seed, n=48):
    v = np.random.default_rng(seed).uniform(-1, 1, n); return lambda x: np.interp(np.asarray(x, float) % (n - 1), np.arange(n), v)


def lies(name, W, joint, isl, u=None, a=(-.30, .38), off=.016, lo=None, hi=None, relief=None, xs=None, n=(24, 10), thick=.006, lip=.014, window=None, turn=False, mat='AR_Main', hard=True, edges='uUvV', on=None, **say):
    """lo(x), hi(x): where the plate begins and ends across, 0 the front below, 1 the back above, x from 0 to 1 along the bone. relief(x, y): metres. xs: places along it that must have a row of points (steps)."""
    u0, u1 = u or bone(W, joint); S = W.surf(u0, u1, a[0], a[1], off=off); D = S.moved(relief) if relief else S; p = f.Part(name, mat, on or W.on(joint), mirror=True); p.hard = hard
    for k, v in say.items():
        setattr(p, k, v)
    x = np.asarray(xs, float) if xs is not None and f.LOD[0] > .45 else np.linspace(0, 1, R(n[0], 3) + 1); y = np.linspace(0, 1, R(n[1], 2) + 1); U, V = np.meshgrid(x, y, indexing='ij'); l, h = [np.broadcast_to(q(U) if q else e, U.shape) for q, e in ((lo, 0.), (hi, 1.))]; V = l + (h - l) * V; P, N = D.at(U, V), S.normal(U, V)
    if relief:          # a step in the relief lies between two rows, not beside one
        P = S.at(U, V) + N * np.asarray(relief(U, V))[..., None]
    L, H = np.linalg.norm(np.diff(S.at(np.linspace(0, 1, 9), .5 + 0 * np.linspace(0, 1, 9)), axis=0), axis=1).sum(), np.linalg.norm(np.diff(S.at(.5 + 0 * np.linspace(0, 1, 9), np.linspace(0, 1, 9)), axis=0), axis=1).sum()
    if window:
        p.window = window
    p.turn = turn; p.plate(f.Surf(P, out=N), len(x) - 1, len(y) - 1, isl, thick=thick, lip=lip, edges=edges, uv=np.stack([U * L, V * H], -1), size=(L, H)); return S, p


def over(W, joint, P, lift=.010):
    """Each point as high as the feathers below it."""
    up = W.at(joint)[2]; P = np.asarray(P, float); out = P.reshape(-1, 3).copy(); last = None
    for i, q in enumerate(out):
        d = W.T.first(q + up * .16, -up, .36); d = d if d is not None and np.isfinite(d) else last if last is not None else .16; last = d; out[i] = q + up * (.16 - d + lift)
    return out.reshape(P.shape)


def back(W, joint, u, a, L, out=.0, n=6, lift=.012, rise=.0):
    """From (u, a) on the arm L metres back over the feathers. out: leaning to the wing's tip (tangent of the angle), rise: how far the end stands off. -> points, normals"""
    _, along, up, ahead = W.at(joint); P0, N0 = W.skin_at(np.array([u]), np.array([a])); t = np.linspace(0, 1, n); d = unit(-ahead + along * out); C = P0[0] + d * (L * t)[:, None]; C = over(W, joint, C, lift); C = f.blur(C[:, None], 2)[:, 0] if n > 4 else C; C = C + up * (rise * t ** 2)[:, None]; T = unit(np.gradient(C, axis=0)); N = unit(up - T * (T @ up)[:, None]); return C, N


def card(p, C, N, wide, isl, size, across='u', cols=2, bow=0., flip=False, fold=0., phase=0., v=(0., 1.), shape=None):
    """A strip along C, `wide` broad (times shape(t)). Its drawing is size = (width, height); across='u': the strip runs down the drawing, 'v': along it. v: which part of its length. bow: hollow, fold: waves, both in parts of the width."""
    m = len(C); t = np.linspace(0, 1, m); T = unit(np.gradient(C, axis=0)); N = unit(np.broadcast_to(N, C.shape) - T * (np.broadcast_to(N, C.shape) * T).sum(1, keepdims=True)); S = np.cross(T, N); c = np.linspace(-1, 1, max(1, at_level(cols, cols, 1, 1)) + 1); w = wide * (shape(t) if shape else np.ones(m)); h = bow * (1 - c ** 2)[None] + fold * np.sin(c[None] * 4.2 + phase + 2.5 * t[:, None]) * t[:, None]
    P = C[:, None] + S[:, None] * (c[None] * w[:, None] / 2)[..., None] + N[:, None] * (h * w[:, None])[..., None]; q = np.broadcast_to((c + 1) / 2 if not flip else (1 - c) / 2, P.shape[:2]); s = np.broadcast_to(lerp(v[0], v[1], t)[:, None], P.shape[:2]); uv = np.stack([q * size[0], s * size[1]] if across == 'u' else [s * size[0], q * size[1]], -1); p.grid(P, isl, flip=p._flip(P, np.broadcast_to(N[:, None], P.shape)), uv=uv, size=size)


def cap(name, W, joint, prof, isl, a=.12, off=.020, seg=18, mat='AR_Main', u=0., uvscale=None, **say):
    """prof: (radius, height) from the rim to the middle. -> place and direction of its top"""
    w = {'elbow': W.ELBOW, 'wrist': W.WRIST}[joint] + u; S = W.surf(w - .012, w + .012, a - .03, a + .03, off=off, n=(9, 9)); c, n = S.at(.5, .5), S.normal(.5, .5); p = f.Part(name, mat, W.on(joint), mirror=True); p.rooted = True
    for k, v in say.items():
        setattr(p, k, v)
    if not far():
        p.lathe(c, n, prof, seg, isl, uvscale=uvscale)
    return c, n, p


def right(W, joint):
    """The same joint of the right wing, for a piece that only that side has: build it with x turned round and mirror=False."""
    return lambda K, V: K.one(V, **{f'wing_{joint}_R': 1})
