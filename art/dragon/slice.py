# SPDX-License-Identifier: MIT
"""Cuts through the raw skin of the clay, to find hollows: slice.py <folder> <picture> <axis>:<place>,<place>.. ..."""
import sys
import numpy as np
import OpenImageIO as oiio
W, out, *jobs = sys.argv[1:]; P = np.load(f'{W}/raw.P.npy').astype(float); I = []
for j in jobs:
    a, l = j.split(':'); a = int(a); u, v = [(2, 1), (0, 2), (0, 1)][a]
    for x in map(float, l.split(',')):
        q = P[np.abs(P[:, a] - x) < .007]; im = np.full((620, 900, 3), 20, 'uint8'); lo = {(2, 1): (1.0, 3.0), (0, 1): (-.4, 3.0), (0, 2): (-.4, 1.0)}[(u, v)]; X = ((q[:, u] - lo[0]) * 200).astype(int); Y = (619 - (q[:, v] - lo[1]) * 200).astype(int); ok = (X > 0) & (X < 899) & (Y > 0) & (Y < 619)
        for d in (0, 1): im[Y[ok] - d, X[ok]] = (240, 200, 120)
        I.append(im)
n = 2; I += [np.zeros_like(I[0])] * (-len(I) % n); im = np.vstack([np.hstack(I[i:i + n]) for i in range(0, len(I), n)]); o = oiio.ImageOutput.create(out); o.open(out, oiio.ImageSpec(im.shape[1], im.shape[0], 3, 'uint8')); o.write_image(np.ascontiguousarray(im)); o.close()
