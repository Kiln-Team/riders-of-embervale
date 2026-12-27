"""trial_sting: the scorpion built anew with its paint, on plain sand in the light of l4_sand. CAM: film, head, right, left, tail, back, leg, arm."""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
os.environ['SCORPION'] = CLIP = f'{HERE}/scorpion_new.npz'
import kit  # noqa: E402
import l4_sand as S  # noqa: E402
import lands_kit as L  # noqa: E402
import stage  # noqa: E402
import valley  # noqa: E402
import beasts_scorpion  # noqa: E402

LENGTH = 2.5
CAMS = os.environ.get('CAM', 'film').split(',')
NOW = float(os.environ.get('NOW', 2.4))


def build():
    b = build.b = L.Clip(CLIP, (math.sin(math.radians(S.TURN)), -math.cos(math.radians(S.TURN))))
    S.pose(b)
    build.o = kit.mesh('beast', b(NOW), b.F)
    beasts_scorpion.scorpion(build.o, b, CLIP)
    stage.floor(0., (.50, .31, .17), 200)
    k = {**valley.DAWN, **S.SUN, 'to': valley.toward(S.SUN['sun'])}
    stage.sun(*k['sun'], k['power'], k['color'], k['size'])
    stage.heaven(k['to'], **k['sky'])
    stage.bpy.context.scene.view_settings.exposure = k['expo']


def at(t):
    b = build.b
    i = int(round(NOW * b.fps)) + b.before
    TIP = np.load(CLIP)['tip'].astype(float)
    J = b.names.index
    w = lambda j, e=0.: b.M @ (b.B[i, J(j), :, :3] @ (b.head[J(j)] + e * (TIP[J(j)] - b.head[J(j)])) + b.B[i, J(j), :, 3])  # noqa: E731
    c = CAMS[int(round(t)) % len(CAMS)]
    if c == 'film':
        return stage.look(*S.camera(NOW))
    eye = S.camera(2.4)[0]
    p, d, mm, up = dict(head=(w('head', 1.), 3.4, 55., .8), right=(w('claw_3_R', .4), 3.6, 50., .1), left=(w('claw_3_L', .4), 3.6, 50., .1), tail=(w('tail_006', .6), 4.2, 50., -.2), back=(w('spine_003'), 5., 45., 3.),
                        leg=(w('leg1_2_L', .3), 3.4, 50., .1), arm=(w('claw_1_L', .75), 3.4, 50., -.3))[c]
    v = eye - p + np.array([0, 0, up])
    stage.look(p + v / np.linalg.norm(v) * d, p, mm)
