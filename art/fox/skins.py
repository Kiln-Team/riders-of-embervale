# SPDX-License-Identifier: MIT
"""What the head's sheet and the whole animal's share: the skin out of the clay (in a box, in a cell size), its relief, its colours and the dark line of the mouth."""
import os
import subprocess

import numpy as np

import coat
import head as H2


def forge(c, work, tag, M, cell, lo=None, hi=None, labels=True):
    """The clay in pose M as a mesh: P, F and the distances to the strokes of each label."""
    c.write(f'{work}/{tag}.txt', M)
    box = [] if lo is None else [f'{v:.4f}' for v in np.r_[lo, hi]]
    subprocess.run([os.environ['FORGE'], 'skin', f'{work}/{tag}.txt', f'{work}/{tag}', f'{cell}', '0', *box], check=True, stdout=subprocess.DEVNULL)
    P, F = (np.load(f'{work}/{tag}.{x}.npy') for x in ('P', 'F'))
    D = np.full((len(P), 12), 9., 'f4')
    if labels:
        subprocess.run([os.environ['FORGE'], 'labels', f'{work}/{tag}.txt', f'{work}/{tag}.P.npy', f'{work}/{tag}.L.npy'], check=True, stdout=subprocess.DEVNULL)
        D = np.load(f'{work}/{tag}.L.npy')
        os.remove(f'{work}/{tag}.L.npy')
    for x in ('P', 'F', 'N'):
        os.remove(f'{work}/{tag}.{x}.npy')
    return P.astype(float), F.astype(np.int64), D


def relieve(c, P, F, D, M=None):
    """The skin's relief, pressed along the skin's own direction; the open jaw's is read where it was shut."""
    N, _ = coat.normals(P, F)
    Q = P.copy()
    if M is not None:
        jaw, m = coat.jaw_of(D), M[c.rig.i('jaw')]
        Q[jaw] = (P[jaw] - m[:3, 3]) @ m[:3, :3]
    h = H2.headco(c, Q)
    return P + N * (H2.relief(h) * H2.ramp(h[:, 2], -.06, .14) * c.L)[:, None]


def colours(c, P, F, D, M=None, base=(.24, .23, .21)):
    """Grey skin (or `base`, a colour at every corner), pink gums and palate, dark lips and lids."""
    n, Q, jaw = coat.normals(P, F)[0], P.copy(), coat.jaw_of(D)
    if M is not None:
        m = M[c.rig.i('jaw')]
        Q[jaw], n[jaw] = (P[jaw] - m[:3, 3]) @ m[:3, :3], n[jaw] @ m[:3, :3]
    h = H2.headco(c, Q)
    wet, lid = coat.mouth_of(D, h, n @ c.hy)[:, None], H2.ramp(.115 - coat.at_eye(c, P)[0], 0, .050)[:, None]
    C = np.asarray(base, float) * (1 - wet) + np.array([.20, .085, .080]) * wet
    lips = np.clip(4 * wet * (1 - wet), 0, 1) ** .7
    C = C * (1 - lips) + np.array([.022, .017, .016]) * lips
    rim = H2.ramp(1.50 - H2.in_leather(h), 0, .35)[:, None]          # the nose's leather runs on under the first hairs
    C = C * (1 - rim) + np.array([.020, .016, .015]) * rim
    if M is not None:          # the open mouth: the lower lip, hidden while it is shut, is dark skin out to its edge and pink towards the gum
        low = (jaw * H2.ramp(n @ c.hy, -.10, .20) * H2.ramp(h[:, 2], .38, .44) * H2.ramp(-h[:, 1], .030, .045) * H2.ramp(h[:, 1], -.150, -.120))[:, None]
        gum = H2.ramp(.012 - D[:, 11], 0, .010)[:, None]
        C = C * (1 - low) + (np.array([.030, .022, .020]) * (1 - gum) + np.array([.17, .070, .066]) * gum) * low
    return C * (1 - lid) + np.array([.018, .014, .012]) * lid


def dense(pts, n=34):
    pts = np.array(pts, float)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    t = np.linspace(0, s[-1], n)
    return np.stack([np.interp(t, s, pts[:, 0]), np.interp(t, s, pts[:, 1])], 1)


def spot(m, by):
    m = np.flatnonzero(m)
    return m[np.argmax(by[m])] if len(m) else None


def smooth(got, times):
    got = np.array(got)
    for _ in range(times):
        got[1:-1] = (got[:-2] + 2 * got[1:-1] + got[2:]) / 4
    return got


def mouthline(c, P, F, D):
    """The line of the shut mouth as a dark part: from the middle under the nose out along the lip to the corner, and the short line up to the nose."""
    N, h, jaw, L = coat.normals(P, F)[0], H2.headco(c, P), coat.jaw_of(D), c.L
    for side in (1, -1):
        x_, ks = h[:, 0] * side, []
        for x in np.linspace(0, .040, 9):
            ks.append(spot(~jaw & (np.abs(x_ - x) < .006) & (np.abs(h[:, 1] + .058 + .007 * np.sin(np.pi * x / .045)) < .006), h[:, 2]))
        for z, y in dense([p for p in H2.LIP if p[0] < .91]):
            ks.append(spot(~jaw & (x_ > .004) & (np.abs(h[:, 2] - z) < .009) & (np.abs(h[:, 1] - y) < .009), x_))
        got = smooth([P[k] + N[k] * .0012 for k in ks if k is not None], 6)
        c.horn('liner', list(got), [(0, .0032 * L), (.12, .0050 * L), (.80, .0052 * L), (1, .0016 * L)], 'head', 110, 7, kind='liner', side=False)
    ks = [spot(~jaw & (np.abs(h[:, 0]) < .005) & (np.abs(h[:, 1] - y) < .005), h[:, 2]) for y in np.linspace(-.034, -.058, 7)]
    c.horn('liner', [P[k] + N[k] * .0008 for k in ks if k is not None], [(0, .0030 * L), (1, .0030 * L)], 'head', 12, 7, kind='liner', side=False)
