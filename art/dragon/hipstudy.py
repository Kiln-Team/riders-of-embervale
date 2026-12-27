# SPDX-License-Identifier: MIT
"""How far today's hip bears it: her standing pose with the feet narrow and wide, the pelvis low, rolled and shifted, one second each. hipstudy.py make <folder with stand.npz> <out folder>: the poses as a clip and the skin in numbers; hipstudy.py draw <folder> <out.jpg> <x,y,z of the camera's direction> <metres> <degrees>"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import airfeet as W, ragefeet as R
from rig import A
r = W.r; F = W.F; Z = 1.
# name, feet apart (None: as she stands), pelvis down, pelvis to her left, roll in degrees (right side down), right foot ahead of the left
SETS = [('as she stands', None, 0., 0., 0., 0.), ('narrow, 1.3 m', 1.3, 0., 0., 0., 0.), ('narrow, one step', 1.3, 0., 0., 0., 1.2), ('wide, 3.8 m', 3.8, .25, 0., 0., 0.), ('wide and low, 4.8 m', 4.8, .55, 0., 0., 0.), ('weight on one leg, hip rolled 10', None, .05, .55, 10., 0.), ('hip rolled 18', None, .10, .70, 18., 0.)]


def about(a, d): a = A(a, float) / np.linalg.norm(a); c, s = np.cos(np.radians(d)), np.sin(np.radians(d)); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + s * K + (1 - c) * K @ K
def onto(a, b): a, b = a / np.linalg.norm(a), b / np.linalg.norm(b); v = np.cross(a, b); return np.eye(3) if np.linalg.norm(v) < 1e-9 else about(v, np.degrees(np.arctan2(np.linalg.norm(v), a @ b)))


def posed(Q, X, apart, down, over, roll, step):
    """-> Q, X: the feet stay flat and where they are asked to be, the knee keeps its plane, everything else goes along with the pelvis"""
    L = F.qR(Q.astype(float)); K = np.zeros_like(L); T = np.zeros((len(L), 3)); [(K.__setitem__(i, L[i] if p < 0 else K[p] @ L[i]), T.__setitem__(i, X[i] if p < 0 else T[p] + K[p] @ X[i])) for i, p in enumerate(r.parent)]
    pe = r.i('pelvis'); K2 = K.copy(); X2 = X.astype(float).copy(); B = about((0, 0, 1), -roll); K2[pe] = B @ K[pe]; at = T[pe] + (over, -down, 0); q = r.parent[pe]; X2[pe] = K[q].T @ (at - T[q]); mid = (T[r.i('hind_foot_L')] + T[r.i('hind_foot_R')]) / 2; reach = []; new = {pe: K2[pe]}
    for x, s in (('L', 1), ('R', -1)):
        a, b, c = (r.i(f'{n}_{x}') for n in ('thigh', 'lower_leg', 'hind_foot')); side = np.sign(T[c][0] - mid[0]); goal = T[c].copy()
        if apart: goal[0] = mid[0] + side * apart / 2
        goal[2] += step / 2 * (1 if x == 'R' else -1); h = at + K2[pe] @ X[a]; l1, l2 = np.linalg.norm(T[b] - T[a]), np.linalg.norm(T[c] - T[b]); d = goal - h; far = np.linalg.norm(d); reach.append(far / (l1 + l2)); d *= min(1, .985 * (l1 + l2) / far); far = np.linalg.norm(d)
        u = onto(T[c] - T[a], d); kn = u @ (T[b] - T[a]); e = d / far; n = kn - (kn @ e) * e; n /= np.linalg.norm(n); k = (l1 ** 2 - l2 ** 2 + far ** 2) / (2 * far); kn2 = k * e + np.sqrt(max(l1 ** 2 - k ** 2, 0)) * n
        A1 = onto(u @ (T[b] - T[a]), kn2) @ u; A2 = onto(u @ (T[c] - T[b]), d - kn2) @ u; new[a], new[b], new[c] = A1 @ K[a], A2 @ K[b], K[c]
    G = np.zeros_like(K); Ln = L.copy()
    for i, p in enumerate(r.parent):
        G[i] = new[i] if i in new else (L[i] if p < 0 else G[p] @ L[i])
        if i in new: Ln[i] = G[p].T @ G[i]
    TAIL = 'tail_001', 'tail_002', 'tail_003', 'tail_004'
    if os.environ.get('TAIL'):                                                                   # the tail lifted, only to see behind it
        for k, n in enumerate(TAIL): i = r.i(n); G[i] = about((1, 0, 0), float(os.environ['TAIL']) / 4 * (1 + k)) @ G[i]
        for n in TAIL: i = r.i(n); Ln[i] = G[r.parent[i]].T @ G[i]; new[i] = G[i]
    out = Q.astype(float).copy(); [out.__setitem__(i, R.quat(Ln[i])) for i in new]; return out, X2, reach


def make(src, out):
    import feetcheck as C
    z = np.load(f'{src}/stand.npz'); q0, x0 = z['Q'][0], z['X'][0]; Qs, Xs = [], []; hip = (C.share('thigh') > .05) & (C.share('pelvis', 'spine', 'tail') > .05); base = None
    for name, *k in SETS:
        Q, X, reach = posed(q0, x0, *k); M = C.pose(Q, X); V = np.einsum('vk,vkab,vb->va', C.WE, M[C.J][:, :, :3, :3], C.P) + np.einsum('vk,vka->va', C.WE, M[C.J][:, :, :3, 3]); D, T = W.places(Q, X); f = [T[r.i(f'hind_foot_{x}')] for x in 'LR']
        N = C.normal(V); c = (N[C.PAIR[:, 0]] * N[C.PAIR[:, 1]]).sum(1); rolls = C.H[C.PAIR].reshape(len(C.PAIR), -1); at = hip[rolls].any(1); over = int(((c < -.3) & (C.rest_c > .3) & at).sum()); e = hip[C.EA] | hip[C.EB]; s = (np.linalg.norm(V[C.EA] - V[C.EB], axis=1) / np.maximum(C.L0, 1e-9))[e & C.long_]
        print(f'{name:34s} feet apart {abs(f[0][0] - f[1][0]):.2f}, ankles {f[0][1]:.2f} {f[1][1]:.2f}, leg stretched to {max(reach):.2f} of its length | hip skin: folded over {over}, 1 in 100 longer than {np.percentile(s, 99):.2f}, 1 in 100 shorter than {np.percentile(s, 1):.2f}, most {s.max():.1f}'); Qs += [Q] * 60; Xs += [X] * 60
    Qs.append(Qs[-1]); Xs.append(Xs[-1]); np.savez(f'{out}/stance.npz', Q=A(Qs, 'f4'), X=A(Xs, 'f4'), next=len(SETS), loop=1)


def draw(src, out, d, far, wide):
    import airfilm as f; from PIL import Image, ImageDraw
    f.SCENES['stance'] = ('', [('stance', 0., 0.)], 'still', tuple(float(v) for v in d.split(',')), float(far), float(wide), (0, 7)); f.ONE = 'stance',; f.BRIGHT['stance'] = .62; old = f.way; f.way = lambda s: (lambda t: (0., 0., 0.)) if s == 'stance' else old(s); w, h = 620, 560; P = f.pictures(src, src, np.arange(len(SETS)) + .5, 'stance', out[:-4], (w, h))[0]; im = Image.new('RGB', (len(P) * (w + 2), h + 34), 'white')
    for i, p in enumerate(P): im.paste(p, (i * (w + 2), 34)); ImageDraw.Draw(im).text((i * (w + 2) + 8, 5), SETS[i][0], fill=(10, 10, 10), font_size=22)
    im.save(out, quality=90); print(out, im.size)


if __name__ == '__main__': (make if sys.argv[1] == 'make' else draw)(*sys.argv[2:])
