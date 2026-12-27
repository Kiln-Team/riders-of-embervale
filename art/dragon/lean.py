# SPDX-License-Identifier: MIT
"""No belly. Bends the finished net at rest: the breast a quarter less deep, a wedge with a keel instead of a barrel, one long line from the keel up to a real waist, bands of muscle from the keel to the shoulder, ribs just showing behind them; the pale underside narrower and darker. Only places move: the order of the points, their weights, their place in the pictures and every joint stay, so all clips and paint stay valid.
lean.py <folder with lod*.npz> <new folder>        slim(P, on) -> new places (metres, at rest)"""
import os, sys
import numpy as np
A = np.asarray; sm = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))
Z_ = A((-2.6, -1.8, -1.4, -1.0, -.6, -.2, .2, .6, 1.0, 1.4, 1.8, 2.2, 2.6, 3.0, 3.5, 4.2))
WAS = A((3.10, 2.98, 2.90, 2.73, 2.32, 2.06, 1.83, 1.67, 1.60, 1.58, 1.68, 1.85, 2.09, 2.41, 2.90, 3.4))          # her underside as it was
NOW = A((3.10, 3.10, 3.24, 3.26, 3.12, 2.95, 2.78, 2.63, 2.56, 2.58, 2.68, 2.86, 3.05, 3.20, 3.34, 3.55))          # and as it is now: lowest between the shoulders, from there up into the neck and up to the loins
MID = 4.15                                                                                # over this nothing gets less deep
WAIST = A((0, .05, .16, .22, .22, .17, .10, .05, .02, 0, 0, 0, 0, 0, 0, 0))                # how much narrower she is there all the way up
KEEL = A((0, .10, .22, .34, .46, .54, .60, .63, .65, .65, .62, .55, .44, .30, .14, 0))      # how much narrower at the very bottom


def smooth(z, v): return np.mean([np.interp(z + d, Z_, v) for d in np.linspace(-.3, .3, 7)], 0)


def slim(P, on, NOW=NOW, WAIST=WAIST, KEEL=KEEL, MUSCLE=.12, RIBS=1.):
    """P: (n, 3) places at rest, metres; on: (n) how much of each belongs to the trunk."""
    x, y, z = P[:, 0], P[:, 1], P[:, 2]; b0, b1 = smooth(z, WAS), smooth(z, NOW); t = np.clip((MID - y) / (MID - b0), 0, 1.15); low = t * t * (1.6 - .6 * t)
    y1 = y + (b1 - b0) * low; narrow = 1 - smooth(z, KEEL) * np.clip(t, 0, 1) ** 1.25 - smooth(z, WAIST) * sm((5.0 - y) / 1.2) * (1 - .45 * np.clip(t, 0, 1)); x1 = x * narrow
    # what lies under the skin: the breast muscle as a flat band from the keel up and out to the shoulder, its hind edge a step; seven ribs behind it, leaning back
    u = np.clip((MID + .1 - y1) / (MID - b1), 0, 1); side = np.sign(x) * np.minimum(np.abs(x) / .35, 1); edge = .55 + .95 * (1 - u); pec = sm((z - edge) / .28) * sm((2.75 - z) / .9) * np.sin(np.pi * np.clip(u * 1.02, 0, 1)) ** .7; bands = np.cos(2 * np.pi * ((z - edge) / .52 + .25 * u)) * pec
    ribs = np.cos(2 * np.pi * (z + .42 * (1 - u) * 1.3 - .1) / .40) * sm((edge - .05 - z) / .25) * sm((z + 1.0) / .5) * np.sin(np.pi * np.clip(u * 1.15, 0, 1)) ** .8
    out = MUSCLE * pec + .026 * bands + .042 * RIBS * ribs - .03 * sm((edge - .05 - z) / .3) * sm((z + .9) / .5) * (1 - u); x1 = x1 + side * out; y1 = y1 - .35 * out * u
    d = np.stack([x1 - x, y1 - y, 0 * z], 1); return P + d * on[:, None]


def trunk(names, J, W):
    """How much of a point belongs to the trunk: the legs, the arms and their skin stay where they are."""
    w = W.astype(float) / np.maximum(W.astype(float).sum(1, keepdims=True), 1e-9); T = [i for i, n in enumerate(names) if n.startswith(('pelvis', 'spine', 'ribs', 'belly', 'seat', 'neck_001', 'neck_002', 'neck_003', 'neck_004'))]; return (np.isin(J, T) * w).sum(1)


def tone(P, P1, on, NOW=NOW, DARK=.62, WIDE=.34, KEPT=.55):
    """The pale underside: a narrow band along the keel, darker than it was. -> how bright, and how much of the flank's own colour"""
    b1 = smooth(P[:, 2], NOW); u = np.clip((MID - P1[:, 1]) / (MID - b1), 0, 1); band = np.exp(-(np.abs(P1[:, 0]) / WIDE) ** 2) * sm((u - .55) / .4); return (1 - on * sm((u - .15) / .4) * (1 - KEPT * band) * DARK)


def normals(P, F):
    n = np.zeros_like(P); f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); [np.add.at(n, F[:, i], f) for i in range(3)]; _, i = np.unique(P.round(5), axis=0, return_inverse=True); i = i.ravel(); s = np.zeros((i.max() + 1, 3)); np.add.at(s, i, n); n = s[i]; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


if __name__ == '__main__':
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import show; names = show.dragon().rig.names; os.makedirs(sys.argv[2], exist_ok=True)
    for f in sorted(os.listdir(sys.argv[1])):
        if not f.startswith('lod') or (len(sys.argv) > 3 and f not in sys.argv[3:]): continue
        z = dict(np.load(f'{sys.argv[1]}/{f}'))
        for k in sorted({k.split('.')[0] for k in z}): P = z[k + '.P'].astype(float); on = trunk(names, z[k + '.J'], z[k + '.W']); P1 = slim(P, on); z[k + '.tone'] = tone(P, P1, on).astype('f4'); z[k + '.P'] = P1.astype(z[k + '.P'].dtype); print(f, k, 'moved', int((np.abs(P1 - P).max(1) > .01).sum()), 'most', np.linalg.norm(P1 - P, axis=1).max().round(2), 'm')
        np.savez(f'{sys.argv[2]}/{f}', **z)
