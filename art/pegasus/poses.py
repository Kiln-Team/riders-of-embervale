# SPDX-License-Identifier: MIT
"""The proof poses of the wing rig. Each: a frame of one of the horse's own clips for legs and trunk, the tilt of the whole animal, the wing controls, the rider's figure.
`resolve(name)` -> joint moves, rider figure, the rider's own move."""
import numpy as np

import horsekit
import wing
from look import glbz, scene

W = dict
POSES = {
    'folded': W(say='folded', clip=('idle', 0.), wings=W(fold=1.), fig='stand'),
    'half': W(say='half open', clip=('idle', 0.), wings=W(fold=.52, raise_=10, fore_up=6), fig='stand'),
    'glide': W(say='spread glide', clip=('jump', .55), wings=W(raise_=3, bend=13, trail=3, fan=1.03), fig='fly'),
    'top': W(say='top of the downstroke', clip=('jump', .5), tilt=W(pitch=6), wings=W(raise_=56, sweep=-4, twist=4, fore_up=7, hand_up=4, bend=-6, trail=-5), fig='fly'),
    'bottom': W(say='bottom of the downstroke', clip=('jump', .5), tilt=W(pitch=4), wings=W(raise_=-20, sweep=-9, twist=-7, fore_up=-15, hand_up=-12, bend=17, trail=9), fig='fly'),
    'up': W(say='middle of the upstroke, wrist folded', clip=('jump', .5), tilt=W(pitch=5), wings=W(fold=.30, raise_=24, twist=8, fore_up=-14, wrist=26, hand_up=-20, hand_twist=6, slat=24, bend=-13, trail=-9, fan=.8), fig='fly'),
    'bank': W(say='bank 45 left, the whole body tilts', clip=('jump', .55), tilt=W(roll=45, pitch=4), wings=W(raise_=4, bend=17, trail=4, fan=1.06), left=W(raise_=-3, sweep=5, twist=-4), right=W(raise_=8, twist=5, sweep=-3), fig='fly'),
    'dive': W(say='dive with swept wings', clip=('jump', .6), tilt=W(pitch=-38), wings=W(fold=.44, raise_=4, sweep=8, fan=.45, fan_back=10, bend=6, fore_up=12, twist=6), fig='fly'),
    'brake': W(say='brake, wings up and fanned', clip=('fall', .6), tilt=W(pitch=24), wings=W(raise_=36, sweep=-15, twist=24, fore_up=5, hand_up=6, fan=1.18, bend=19, trail=13, thumb=26), fig='fly'),
    'rear': W(say='rearing, wings spread high', clip=('rear', 64 / 60), wings=W(raise_=50, sweep=-8, twist=12, fore_up=9, hand_up=6, fan=1.12, bend=8, thumb=14), fig='rear'),
    'steer': W(say='level body, wings in a hard bank', clip=('jump', .55), wings=W(bend=17, trail=3, fan=1.05), left=W(raise_=-15, sweep=11, twist=-13, fore_up=-7, bend=12), right=W(raise_=31, sweep=-6, twist=13, fore_up=6, trail=9), fig='fly'),
}
_C = {}; FIT = dict(stand=('saddle', 0), fly=('saddle', 0), rear=('saddle_rear', 64))


def clip_moves(name, t):
    if 'c' not in _C:
        _C['c'] = glbz.Clips(f'{horsekit.HORSE}/models/warhorse-clips.glb'); _, _C['n'], _C['i'] = glbz.mesh(f'{horsekit.HORSE}/models/warhorse.glb')
    w = _C['c'].world(name, t); return {n: w[n] @ _C['i'][i] for i, n in enumerate(_C['n'])}


def resolve(name):
    p = POSES[name]; m = clip_moves(*p['clip']); m.update(wing.pose(p.get('left'), p.get('right'), body=m['spine_006'], **p['wings'])); T = scene.tilt(**p.get('tilt', {})); c, f = FIT[p['fig']]
    seat = m['seat'] @ np.linalg.inv(scene.seat_moves(c, f)['seat']); return scene.turned(m, T), p['fig'], T @ seat
