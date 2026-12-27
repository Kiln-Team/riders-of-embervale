# SPDX-License-Identifier: MIT
"""python3 scenes.py [name ...] : the posed pegasus of each picture as plain triangles, <work>/scenes/<name>.npz, for photo.py. Blender only draws, it computes no pose."""
import os
import sys

import numpy as np

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__)))]
import poses
import wing
from look import scene

W = dict
# pictures that are not proof poses: same fields as poses.POSES, `up` lifts the whole animal
EXTRA = {
    'hero': W(clip=('rear', 50 / 60), wings=W(raise_=33, sweep=-10, twist=10, fore_up=5, hand_up=5, fan=1.10, bend=9, thumb=12), fig='rear'),
    'leap': W(clip=('jump', .42), tilt=W(pitch=9), wings=W(raise_=34, sweep=-7, twist=7, fore_up=4, hand_up=4, fan=1.08, bend=4), fig='fly', up=.55),
    'alight': W(clip=('jump', .74), tilt=W(pitch=17), wings=W(raise_=31, sweep=-13, twist=24, fore_up=6, hand_up=5, fan=1.13, bend=13, trail=6, thumb=20), fig='fly', up=.35),
    'soar': W(clip=('jump', .55), tilt=W(pitch=2, roll=14), wings=W(raise_=8, bend=15, trail=3, fan=1.08), fig='fly'),
    'side': W(clip=('jump', .50), tilt=W(pitch=7), wings=W(raise_=38, sweep=-3, twist=6, fore_up=6, hand_up=5, fan=1.10, bend=7, thumb=8), fig='fly', up=.45),
    'stand': W(clip=('idle', .8), wings=W(fold=1.), fig='stand'),
}


def write(name, lod=0):
    p = {**poses.POSES, **EXTRA}[name]; poses.POSES[name] = p; m, fig, T = poses.resolve(name); up = np.array([0, p.get('up', 0), 0]); out = {}; pr, names, _ = scene.model(lod); M = np.stack([m.get(n, np.eye(4)) for n in names])
    for q in pr:
        P, N = scene.skin(q, M); k = q['mat']; out.update({f'{k}/P': (P + up).astype('f4'), f'{k}/N': N.astype('f4'), f'{k}/UV': q['UV'].astype('f4'), f'{k}/I': q['I'].astype('i4')})
    f = f'{scene.WORK}/rider/fig_{fig}.npz'
    if os.path.exists(f):
        z = np.load(f); P, N, I, K = z['P'].astype(float), z['N'].astype(float), z['I'], z['K']; P = P @ T[:3, :3].T + T[:3, 3] + up; N = N @ T[:3, :3].T
        for k in np.unique(K):
            t = I[K[I[:, 0]] == k]; u, i = np.unique(t, return_inverse=True); out.update({f'{k}/P': P[u].astype('f4'), f'{k}/N': N[u].astype('f4'), f'{k}/I': i.reshape(-1, 3).astype('i4')})
    d = f'{scene.WORK}/scenes'; os.makedirs(d, exist_ok=True); np.savez(f'{d}/{name}.npz', **out); print('SCENE', name, sum(len(v) for k, v in out.items() if k.endswith('/I')), 'triangles', flush=True)


def turntable(t):
    """The turntable's joint moves at t seconds of 6: during one turn the wings open, stay open and close again; the end meets the start."""
    ease = lambda a, b: (lambda x: x * x * x * (x * (x * 6 - 15) + 10))(np.clip((t - a) / (b - a), 0, 1)); o = ease(.35, 1.9) - ease(4.05, 5.65); late = ease(.75, 2.15) - ease(4.0, 5.2); lift = ease(.3, 1.5) - ease(4.4, 5.7); sway = np.sin((t - 2.2) * 2.4) * o * late
    if 'm' not in _T:
        poses.POSES['stand'] = EXTRA['stand']; _T['m'], _, _ = poses.resolve('stand')
    m = dict(_T['m']); m.update(wing.pose(body=m['spine_006'], fold=1 - o, raise_=25 * lift - 7 * o + 1.5 * sway, sweep=-6 * o, twist=9 * late, fore_up=5 * o, hand_up=5 * late, fan=1 + .08 * late, bend=9 * late + 1.5 * sway, thumb=10 * late)); return m


_T = {}


def film(n=180, a=0, b=None):
    """The turntable for photo.py: only what the wings move is written per frame."""
    pr, names, _ = scene.model(0); d = f'{scene.WORK}/scenes/turn'; os.makedirs(d, exist_ok=True)
    for f in range(a, b or n):
        m = turntable(f / n * 6); M = np.stack([m.get(x, np.eye(4)) for x in names]); out = {}
        for q in pr:
            if q['mat'] in ('WH_Feather', 'WH_Coat'):
                P, N = scene.skin(q, M); out.update({q['mat'] + '/P': P.astype('f4'), q['mat'] + '/N': N.astype('f4')})
        np.savez(f'{d}/{f:04d}.npz', **out)
    print('FILM', a, b or n)


if __name__ == '__main__':
    if sys.argv[1:2] == ['film']:
        film(*[int(x) for x in sys.argv[2:]]); sys.exit()
    for n in sys.argv[1:] or [*poses.POSES, *EXTRA]:
        write(n)
