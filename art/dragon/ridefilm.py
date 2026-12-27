# SPDX-License-Identifier: MIT
"""The ride's movements as two scenes for paint.sh: ridefilm.py <folder of clips> <scene without .npz> [step] <clip,clip,...> ... Each group (clip,clip@seconds left out at the beginning) is played on its own, one after the other. <scene>-behind: as the rider sees it, a camera behind and over the neck that stays level; <scene>-beside: from her side and a little in front."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import play, show, clips
from flight import keys
from rig import A, nose_up, lean_left

if __name__ == '__main__':
    W, out, st, *groups = sys.argv[1:]; st = int(st); r = show.dragon().rig; k = r.i('neck_005'); Z = 1.16; parts, seat = [], []
    for g in groups:                                                                       # clip,clip,...@seconds: that much of the beginning is left out
        g, _, cut = g.partition('@'); cut = int(float(cut or 0) * 60); M, E, starts = play.played(W, g.split(','), level=True); up = np.zeros(len(M))
        for n, s in starts:
            if n in clips.LEAN: a = int(s * 60); up[a:] += keys(np.arange(len(M) - a) / 60, clips.LEAN[n][2])
        R = np.stack([nose_up(a) @ lean_left(-b) for a, b in E]); B = show.world(M, R, np.tile(show.PIVOT, (len(M), 1))); B[:, :, 1, 3] += up[:, None] + 20; print('PLAYS', len(parts), 'from picture', sum(map(len, parts)) , *(f'{n} {s - cut / 60:.2f}' for n, s in starts), 'to', round((len(M) - cut) / 60, 2)); B = B[cut::st]; parts.append(B)
        p = np.einsum('tab,b->ta', B[:, k, :, :3], r.head[k] * Z) + B[:, k, :, 3]; q = np.ones(max(int(24 / st), 1) * 2 + 1); q /= len(q); h = len(q) // 2; seat.append(np.stack([np.convolve(np.pad(p[:, j], h, 'edge'), q, 'valid') for j in range(3)], 1))
    B = np.concatenate(parts); s = np.concatenate(seat); n = len(B); base = dict(**{'a.B': B, 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'sun': A((-.45, .72, .52)), 'level.floor': A(-200.)})
    np.savez(out + '-behind.npz', **base, cam=np.c_[s + (0, 5.2, -11.5), s + (0, 1.2, 6.), np.full(n, 70.), np.zeros(n)].astype('f4')); np.savez(out + '-beside.npz', **base, cam=np.tile(A((-27, 24.5, 23, 0, 24., -1, 66, 0), 'f4'), (n, 1))); print('SCENE', n, 'pictures')
