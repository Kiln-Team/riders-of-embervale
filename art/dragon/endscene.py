# SPDX-License-Identifier: MIT
"""Scenes for draw.py out of what end.py worked out: endscene.py <folder with raw.npz and queen.npz> <out.npz> <first>-<last>[/<step>]:<camera> ... Seconds of the gap; cameras: side, close, hunter, front, fall, quarter, top, back. The queen is the game's own, out of the film's folder, without her paint (SIMPLE=1: my simple body), with a person of 1.80 m for the size."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen, herself
A = np.asarray
W, out, *parts = sys.argv[1:]; z = np.load(f'{W}/raw.npz'); T = z['t']; B = z['B']; HUNTER = A((2.6, .6, 20.4)); THEY = A((1.5, -.52, 18.)); piv = np.einsum('tab,b->ta', B[:, 5, :, :3], A((0, 4.4, .6))) + B[:, 5, :, 3]; J = z['jaws']


def smooth(x, n=21): k = np.hanning(n + 2)[1:-1]; k /= k.sum(); return np.stack([np.convolve(np.pad(c, n // 2, 'edge'), k, 'valid') for c in x.T], 1)


def camera(name, i):
    n = len(i); o = np.ones((n, 1)); p = piv[i]
    if name == 'side': return np.c_[o * (34, 5.2, 4.5), o * (0, 5.6, 1.6), o * (52, 0, .1)]
    if name == 'near': return np.c_[o * (19, 3.6, 12.), o * (0, 4.6, 3.6), o * (52, 0, .1)]
    if name == 'eyes': return np.c_[o * HUNTER, smooth(J[i], 31) + A((0, .9, 0)), o * (72, 0, .1)]          # about the game's own view
    if name == 'stare': return np.c_[o * HUNTER, smooth(J[i], 31) + A((-.15, .95, -1.2)), o * (17, 0, .1)]
    if name == 'below': return np.c_[o * (-4., 1.3, 11.), p, o * (40, 0, .1)]
    if name == 'tear': return np.c_[o * (-7., 2.9, 13.2), o * (.2, 3.4, 6.3), o * (50, 0, .1)]
    if name == 'land': return np.c_[o * (-15., 3.5, 3.), o * (0, 4., .5), o * (46, 0, .1)]
    if name == 'close': return np.c_[o * (6.4, 3.6, 12.6), o * (.3, 4.0, 6.6), o * (52, 0, .1)]
    if name == 'hunter': return np.c_[o * HUNTER, o * (0, 6.6, 3.2), o * (66, 0, .1)]
    if name == 'front': return np.c_[o * (3, 5, 40), o * (0, 7, 2), o * (62, 0, .1)]
    if name == 'back': return np.c_[o * (-22, 12, -24), o * (0, 4, 2), o * (58, 0, .1)]
    if name == 'top': return np.c_[o * (.5, 48, 2), o * (0, 0, 2), o * (52, 0, .1)]
    if name == 'dive':                                                                                             # the whole of her with shut wings, tail and tips and all, for a picture that is TALL times as high as it is wide
        import show; c = show.dragon(); r = c.rig; X = A(r.tip) * c.size; V = np.einsum('tjab,jb->tja', B[i][..., :3], X) + B[i][..., 3] - p[:, None]; d = A((25, 8, 15.)); d /= np.linalg.norm(d); s = np.cross(-d, (0, 1., 0)); s /= np.linalg.norm(s); u = np.cross(s, -d); a, b = V @ s, V @ u; m = s * (a.min() + a.max()) / 2 + u * (b.min() + b.max()) / 2; tall = float(os.environ.get('TALL', 1.5)); far = max(np.ptp(a), np.ptp(b) / tall) / 2 / np.tan(np.radians(20)) * 1.08 + (V @ d).max()
        print('camera', round(far, 1), 'm away; she is', round(float(np.ptp(a)), 1), 'x', round(float(np.ptp(b)), 1), 'm in it'); return np.c_[p + m + d * far, p + m, o * (40, 0, .1)]
    if name == 'fall': return np.c_[p + A((26, 6, 20)), p + A((0, 0, 1.)), o * (58, 0, .1)]
    raise SystemExit(name)


def person(at, k=1.8):
    P, F = [], []
    for (x0, y0, x1, y1, r) in ((-.10, 0, -.09, .86, .085), (.10, 0, .09, .86, .085), (0, .8, 0, 1.46, .18), (-.24, 1.42, -.30, .8, .055), (.24, 1.42, .30, .8, .055), (0, 1.5, 0, 1.8, .10)):
        a = np.linspace(0, 2 * np.pi, 8, endpoint=False); o = sum(map(len, P)); P.append(np.concatenate([np.stack([x + r * np.cos(a), 0 * a + y, r * np.sin(a)], 1) for x, y in ((x0, y0), (x1, y1))])); F += [(o + j, o + (j + 1) % 8, o + 8 + (j + 1) % 8, o + 8 + j) for j in range(8)] + [(o + 8, o + 9, o + 10, o + 11), (o + 8, o + 11, o + 12, o + 15)]
    return np.vstack(P) * k / 1.8 + at, A(F)


I, C, M = [], [], []
for q in parts:
    r, cam = q.split(':'); r, _, st = r.partition('/'); a, b = map(float, r.split('-')); i = np.arange(np.searchsorted(T, a - 1e-6), np.searchsorted(T, b - 1e-6), int(st or 1)); I.append(i); C.append(camera(cam, i))
i = np.concatenate(I); cam = np.concatenate(C); Q = queen.Queen(f'{W}/queen.npz'); P0, F = queen.simple() if os.environ.get('SIMPLE') else herself.struck();  near = [(T[k], Q.press(P0, T[k])) for k in i]; g = np.linspace(-70, 70, 2); G = np.stack([*[v.ravel() for v in np.meshgrid(g, g, indexing='ij')]], 1); GP = np.c_[G[:, 0], 0 * G[:, 0], G[:, 1]]
pp = [person(THEY), person(A((7.0, 0, 5.)))]; PP = np.vstack([a for a, _ in pp]); PF = np.vstack([pp[0][1], pp[1][1] + len(pp[0][0])]); lines = []; LF = []
for x in range(-60, 61, 5):
    for a in ((x - .03, -60, x + .03, 60), (-60, x - .03, 60, x + .03)): o = len(lines); lines += [(a[0], .02, a[1]), (a[2], .02, a[1]), (a[2], .02, a[3]), (a[0], .02, a[3])]; LF.append((o, o + 1, o + 2, o + 3))
net = A([(14, 23, -20), (-14, 23, -20), (-12.5, 1.2, -25.5), (12.5, 1.2, -25.5)], float); trees = []; TF = []
for x in (14.5, -14.5): a = np.linspace(0, 2 * np.pi, 9)[:-1]; o = len(trees); trees += [(x + rr * np.cos(u), h, -21.5 + rr * np.sin(u)) for h, rr in ((0, .9), (29, .3)) for u in a]; TF += [(o + j, o + (j + 1) % 8, o + 8 + (j + 1) % 8, o + 8 + j) for j in range(8)]
x = {'a.B': B[i], 'a.level': np.full(len(i), int(os.environ.get('LEVEL', 1))), 'a.heat': z['heat'][i], 'cam': cam, 'sun': A((.55, .62, .55)), 'fog': A((0, 10, 0.)), 't': T[i], 'soft.queen.P': A([p for _, p in near], 'f4'), 'soft.queen.F': F, 'soft.queen.C': A((.42, .40, .16)), 'soft.soil.P': GP[None], 'soft.soil.F': A([(0, 1, 3, 2)]), 'soft.soil.C': A((.20, .19, .17)), 'soft.lines.P': A(lines, 'f4')[None], 'soft.lines.F': A(LF), 'soft.lines.C': A((.10, .10, .10)), 'soft.men.P': PP[None], 'soft.men.F': PF, 'soft.men.C': A((.05, .10, .35)), 'soft.trees.P': A(trees, 'f4')[None], 'soft.trees.F': A(TF), 'soft.trees.C': A((.09, .07, .05))}
if any(':hunter' in q or ':front' in q for q in parts): x.update({'soft.net.P': net[None], 'soft.net.F': A([(0, 1, 2, 3)]), 'soft.net.C': A((.30, .25, .17))})
os.makedirs(os.path.dirname(out), exist_ok=True); np.savez(out, **x); print('SCENE', len(i), 'pictures')
