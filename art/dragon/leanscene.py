# SPDX-License-Identifier: MIT
"""Old and new shape in the same poses: leanscene.py <pose.npz of the ending> <scene.npz>. From the hunter's camera, from the front right, standing from the side and from the front, level flight from the side and from below."""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show, stances
from rig import A
c = show.dragon(); r, q, Z = c.rig, c.q, c.size; z = np.load(sys.argv[1]); P = z['M'][0, :, :3].astype(float)
def at(M, up=0.): B = M[:, :3].copy(); B[..., 3] *= Z; B[:, 1, 3] += up; return B
S, G = at(stances.stand(r, q)), at(stances.glide(r, q), 14.); K = [(P, (3.35, .53, 19.84, .62, 1.75, 13.6, 91.5, 0)), (P, (-7.5, 3.2, 17.5, .3, 2.4, 7.2, 50, 0)), (S, (24, 4.2, 1.5, 0, 3.7, 1.5, 48, 0)), (S, (5., 3., 20., 0, 3.4, 1., 38, 0)), (G, (24, 17.2, 2., 0, 17., .5, 50, 0)), (G, (7, 9., 17., 0, 17.5, 0, 62, 0))]; n = len(K)
np.savez(sys.argv[2], **{'a.B': np.stack([k[0] for k in K]), 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'cam': A([k[1] for k in K], 'f4'), 'sun': A((.55, .62, .55)), 'level.floor': A(0.)})
