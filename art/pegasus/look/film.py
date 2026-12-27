# SPDX-License-Identifier: MIT
"""python3 film.py <out dir> <first> <end> [frames=180] [width=640]: frames of the turntable with the small renderer, two at a time. The light stays, the animal turns. Frames that are there are kept."""
import os
import sys
from multiprocessing import Pool

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), 'photo')]
import poses
import scenes
from look import raster, scene


def one(a):
    out, f, n, w = a; p = f'{out}/{f:04d}.png'
    if os.path.exists(p):
        return
    m = scenes.turntable(f / n * 6); T = scene.tilt(yaw=38 + 360 * f / n); s = m['seat'] @ np.linalg.inv(scene.seat_moves('saddle', 0)['seat']); h = w * 9 // 16
    q = scene.horse(scene.turned(m, T), lod=0) + scene.rider_full('stand', T @ s); im = raster.picture(q, (0, 2.6, 12.6), (0, 1.92, 0), 47, (w, h), aa=2, ground=True, bg=(.030, .032, .040), sun=(-.55, .75, .62), sunk=3.1, amb=.85, floor=(.050, .046, .044), fade=(3.5, 9.), reach=6, shadow=1400, bias=.05); im.save(p + '.tmp', 'PNG'); os.replace(p + '.tmp', p)


if __name__ == '__main__':
    out, a, b = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); n, w = [int(x) for x in (sys.argv[4:6] + ['180', '640'][len(sys.argv[4:6]):])]; os.makedirs(out, exist_ok=True)
    with Pool(int(os.environ.get('JOBS', 2))) as p:
        p.map(one, [(out, f, n, w) for f in range(a, b)], chunksize=3)
    print('FRAMES', a, b)
