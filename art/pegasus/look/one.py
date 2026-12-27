# SPDX-License-Identifier: MIT
"""python3 one.py <out.png> <pose> <x,y,z of the view direction> [width=1920] [ground]: one picture with the small renderer, the animal as large as the frame takes it. Poses: poses.POSES and photo/scenes.EXTRA."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), 'photo')]
import poses
import scenes
from look import poses_sheet, raster, scene

out, name, v = sys.argv[1:4]; w = int(sys.argv[4]) if len(sys.argv) > 4 else 1920; poses.POSES.update(scenes.EXTRA); m, fig, T = poses.resolve(name); q = scene.horse(m, lod=0, size=2048) + scene.rider_full(fig, T); poses_sheet.W, poses_sheet.H = w, w * 9 // 16
e, t = poses_sheet.fit(np.concatenate([p['P'] for p in q]), [float(x) for x in v.split(',')]); raster.picture(q, e, t, poses_sheet.LENS, (w, w * 9 // 16), aa=int(os.environ.get('AA', 2)), ground='ground' in sys.argv, sun=(.75, .70, .45), sunk=3.0, amb=.95, reach=6, shadow=2400, bias=.05).save(out); print('PICTURE', out)
