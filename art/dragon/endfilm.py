# SPDX-License-Identifier: MIT
"""The ending as a scene through the film's own cameras: endfilm.py <folder with raw.npz, queen.npz, cams.npz> <scene.npz> [side | quarter | fall]. side, quarter: one still camera instead; fall: the first 9.4 seconds, seen from beside her. The queen is my own simple body, so that it may be drawn on a rented server."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import queen
A = np.asarray; W, out = sys.argv[1:3]; z = np.load(f'{W}/raw.npz'); T = z['t']; fall = 'fall' in sys.argv; c = np.load(f'{W}/cams.npz') if not fall else dict(t=np.arange(int(9.4 * 60)) / 60., cam=np.zeros((int(9.4 * 60), 8), 'f4')); i = np.round((T - c['t'][0]) * 60).astype(int); m = (i >= 0) & (i < len(c['t'])); i = i[m]; n = len(i)
cam = c['cam'][i]; cam = np.tile(A((-25., 5.5, 5., 0, 3.8, 5., 58, 0), 'f4'), (n, 1)) if 'side' in sys.argv else np.tile(A((13., 3.4, 21., .4, 2.6, 6.4, 58, 0), 'f4'), (n, 1)) if 'quarter' in sys.argv else cam
if fall:                                                                                                          # flies along beside her, half in front
    at = np.stack([np.convolve(np.pad(z['B'][m][:, 0, k, 3], 20, 'edge'), np.ones(41) / 41, 'valid') for k in range(3)], 1); cam = np.c_[at + (-24., 5., 17.), at + (0, .5, 1.), np.full(n, 58.), np.zeros(n)].astype('f4')
cam = cam.copy(); low = np.maximum(.22 - cam[:, 1], 0); cam[:, 1] += low; cam[:, 4] += low                      # the film's land lies lower where the hunter crouches; here the ground is flat, so the eye stays above it
Q = queen.Queen(f'{W}/queen.npz'); P0, F = queen.simple(40, 26); X = np.stack([Q.press(P0, t) for t in T[m]]).astype('f4')
np.savez(out, **{'a.B': z['B'][m], 'a.level': np.ones(n, int), 'a.heat': z['heat'][m], 'cam': cam, 'sun': A((.55, .62, .55)), 'level.floor': A(0.), 'floor': A(0.), 'mine.P': X, 'mine.F': F}); print('SCENE', n, 'pictures from', T[m][0])
