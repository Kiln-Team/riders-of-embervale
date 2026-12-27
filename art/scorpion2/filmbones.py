# SPDX-License-Identifier: MIT
"""filmbones.py: writes the joints of the film's scorpion at every picture, with the scene's own change to the arm, legs and life, and the film's camera in the animal's axes. Reads the scene only; Blender is not needed."""
import math, os, sys, types
from unittest.mock import MagicMock
import numpy as np
W = '.'; OUT = f'{W}/out/mounts/scorpion2/work/film-bones.npz'
sys.dont_write_bytecode = True
os.environ['SCORPION'] = f'{W}/out/mounts/film/scorpion.npz'
for m in ('bpy', 'mathutils', 'bmesh', 'gpu', 'armour_float', 'kit', 'stage', 'valley', 'ground', 'lands_sand', 'gamekit', 'pack', 'contact', 'coat'):
    sys.modules[m] = MagicMock()
sys.path[:0] = [f'{W}/wt/promo/art/promo/film/scenes', f'{W}/wt/promo/art/promo/film']
import lands_kit as L
import l4_sand as S
b = L.Clip(os.environ['SCORPION'], (math.sin(math.radians(S.TURN)), -math.cos(math.radians(S.TURN))))
if len(sys.argv) > 1:          # a trial: another swing of the near arm: <degrees out> <roll> <out.npz>
    o, r = float(sys.argv[1]), float(sys.argv[2]); OUT = sys.argv[3]
    S.pose(b, out=((.16, 0.), (.62, o), (.90, o), (1.32, -12.)), roll=((.22, 0.), (.62, r), (.88, r), (1.32, -60.)))
else:
    S.pose(b)
n = len(b.B); t = (np.arange(n) - b.before) / b.fps
E = [S.camera(x) for x in t]
mm = E[0][2]
np.savez(OUT, B=b.B.astype('f4'), names=np.array(b.names), eye=np.array([(e[0] - b.at) @ b.M for e in E]), to=np.array([(e[1] - b.at) @ b.M for e in E]), deg=2 * math.degrees(math.atan(18 / mm)), M=b.M, at=b.at)
print(n, b.at, 'camera at 2.4 in the animal axes', ((E[int(2.4 * 60) + 21][0] - b.at) @ b.M).round(2), 'degrees', 2 * math.degrees(math.atan(18 / mm)))
