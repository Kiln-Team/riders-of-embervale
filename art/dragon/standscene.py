# SPDX-License-Identifier: MIT
"""A single pose of the ending from five sides, for here.sh: standscene.py <pose.npz> <scene.npz> [queen.npz]"""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen, herself
A = np.asarray; z = np.load(sys.argv[1]); B = z['M'][0, :, :3].astype(float); N = [str(n) for n in z['names']]; t = float(z['t'][0]); import show; r = show.dragon().rig; h = B[N.index('head'), :, :3] @ (A(r.head[r.i('head')]) * 1.16) + B[N.index('head'), :, 3]; f = B[N.index('head'), :, :3] @ (A(r.head[r.i('head')]) * 1.16 + (0, .05, .35)) + B[N.index('head'), :, 3]
P = A((1.5, .94, 18.)) + (0, .05, 0); c = P                                                 # the game's camera behind the hunter, as in the film's end_kit.GameView
for _ in range(8): d = (f - c) / np.linalg.norm(f - c); s = np.cross(d, (0, 1., 0)); s /= np.linalg.norm(s); c = P + s - 2.45 * d
cam = [(*c, *(c + 10 * d), 91.5, 0), (-17, 4.2, 15., .8, 2.8, 6.5, 52, 0), (20, 4., 7., .8, 2.8, 5.5, 60, 0), (9., 3.2, 20., .8, 2.6, 7., 52, 0), (-6, 13, 22., .8, 1.8, 6., 52, 0), (.8, 30, 6.1, .8, 0, 6., 46, 0)]; n = len(cam)
Q = queen.Queen(sys.argv[3] if len(sys.argv) > 3 else 'out/dragon/end/work/queen.npz'); P0, F = herself.struck(); X = Q.press(P0, t)
np.savez(sys.argv[2], **{'a.B': np.repeat(B[None], n, 0), 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'cam': A(cam, 'f4'), 'sun': A((.55, .62, .55)), 'soft.queen.P': np.repeat(X[None], n, 0).astype('f4'), 'soft.queen.F': F, 'level.floor': A(0.)})
