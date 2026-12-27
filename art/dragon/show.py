# SPDX-License-Identifier: MIT
"""Writes scenes for draw.py. show.py loops <out.npz>: glide, slow beat and hard beat one after the other, seen from the front quarter and from the side, to judge the movement alone."""
import os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt, legshape
from flight import Flight, HZ, FPS
from rig import A, nose_up, to_left, lean_left, unit

PIVOT = A((0, 4.4, .6))                                                                    # metres from the feet: the point she turns about in the air
C = None


def dragon():
    global C; C = C or legshape.wear(sculpt.dragon()); return C


def world(M, R, p):
    """Joints of a performance put into the world. R: (pictures, 3, 3) attitude, p: where the pivot is."""
    B = M[:, :, :3].copy(); B[..., 3] *= dragon().size; B[..., 3] -= PIVOT; B = np.einsum('tab,tjbc->tjac', R, B); B[..., 3] += p[:, None]; return B.astype('f4')


def loop(score, seconds=7.8, settle=3): f = Flight(dragon(), seconds * (settle + 1), score, period=7.8); return f, f.frames(seconds * settle, seconds * (settle + 1))


SLOW, HARD = 1 / 2.6, 1 / 1.95
LOOPS = dict(glide=dict(), flap=dict(rate=SLOW, force=1., speed=26.), flap_hard=dict(rate=HARD, force=1.28, hold='climb', legs='climb', speed=24.))
if __name__ == '__main__' and sys.argv[1] == 'loops':
    t0 = time.time(); Ms, cams = [], []
    for k in sys.argv[3:] or LOOPS:
        f, M = loop(LOOPS[k]); print(k, 'seam', np.abs(M[0] - M[-1]).max().round(5), 'heave', np.ptp(f.y[-int(7.8 * HZ):]).round(2), 'tip of finger 1 up to', f.W[1]['bend'][-1800:, 0].sum(1).max().round(1), 'down to', f.W[1]['bend'][-1800:, 0].sum(1).min().round(1), round(time.time() - t0), 's', flush=True); M = M[:-1]; Ms += [M[:312], M[:312]]; cams += [np.tile((17, 9, 33, 0, 3.6, -1, 58, 0, .1), (312, 1)), np.tile((46, 6.5, -1.5, 0, 3.8, -1.5, 50, 0, .1), (312, 1))]
    M = np.concatenate(Ms); n = len(M); np.savez(sys.argv[2], **{'a.B': world(M, np.tile(np.eye(3), (n, 1, 1)), np.tile(PIVOT, (n, 1))), 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'cam': np.concatenate(cams), 'sun': A((.55, .72, .52)), 'fog': A((0, 10, 0.))}); print('SCENE', n, 'pictures')
