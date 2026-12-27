# SPDX-License-Identifier: MIT
"""What the film gets: endgive.py <work folder> <out folder>. end.npz (7.5 to 21.6 of the gap), fall.npz (0 to 7.5) and two single pictures; names, M (pictures, joints, 4, 4: from the rest pose, metres, already on the stage), fps, t (seconds of the gap), glow and fire (0 to 1)."""
import sys, os, shutil
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
W, D = sys.argv[1:3]; z = np.load(f'{W}/raw.npz'); B, t = z['B'], z['t']; M = np.zeros((*B.shape[:2], 4, 4), 'f4'); M[:, :, :3] = B; M[..., 3, 3] = 1; N = np.array(show.dragon().rig.names)
def put(n, i): np.savez_compressed(f'{D}/{n}.npz', names=N, M=M[i], fps=60., t=t[i], glow=np.clip(z['heat'][i] / 15, 0, 1), fire=np.clip(z['fire'][i], 0, 1), jaws=z['jaws'][i]); print(n, len(t[i]), 'pictures', round(float(t[i][0]), 2), 'to', round(float(t[i][-1]), 2))
k = lambda s: int(np.searchsorted(t, s - 1e-6)); put('fall', slice(0, k(7.5) + 1)); put('end', slice(k(7.5), None)); put('pose-fall-4.5', slice(k(4.5), k(4.5) + 1)); put('pose-look-19.4', slice(k(19.4), k(19.4) + 1)); [shutil.copyfile(a, b) for a, b in ((f'{W}/queen.npz', f'{D}/queen.npz'), (f'{W}/events.json', f'{D}/events.json'), (os.path.dirname(os.path.abspath(__file__)) + '/queen.py', f'{D}/queen.py'))]
