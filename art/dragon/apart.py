# SPDX-License-Identifier: MIT
"""Her launch in the rage on the new hind legs: after the push both legs streamed behind her nearly alike through the first beat of the wings. The right foot has left the ground first (ragefeet.LEAVES); now that leg goes on folding, knee and hock, while the left one still pushes and streams out long. By the time the left one swings forward (1.1 s) it has streamed out behind her as before.
Only the right leg's own joints change, and only between BEGINS and ENDS; body, wings, course, both feet on the ground and every other picture keep every bit.
apart.py <folder of the clips>: rage_launch.npz there is made anew out of rage_launch-before.npz (kept the first time)"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
from standing import HZ
from airfit import P_, REST, fit
from flight import FPS
from ground import path
from ragefeet import LEAVES, LEG, turns_of, quat
from rig import nose_up

BEGINS, ENDS = LEAVES['R'] / FPS, 1.10
# degrees forward (minus: back) out of the way it had, in her own body: thigh, shin, foot; and how far the toes close
FOLDS = [(BEGINS - .1, 0, 0, 0, 0), (.415, 0, 0, 0, 0), *[(t, 22 * w, -60 * w, 30 * w, 12 * w) for t, w in ((.48, .26), (.55, .70), (.65, 1.), (.77, 1.02), (.88, .72), (.99, .22))], (ENDS - .04, 0, 0, 0, 0), (ENDS + .1, 0, 0, 0, 0)]


def main(W):
    now, was = f'{W}/rage_launch.npz', f'{W}/rage_launch-before.npz'
    if not os.path.exists(was): os.link(now, was)
    z = dict(np.load(was)); Q = z['Q'].astype(float).copy(); r = S.r; n = len(Q); t = np.arange(n) / FPS; fine = HZ // FPS; a = path(np.arange(n * fine) / HZ, FOLDS, .02)[::fine]; on = (t > BEGINS) & (t < ENDS); a = a * on[:, None]
    for i in np.flatnonzero(on):
        D = turns_of(Q[i]); B = D[P_]; N = {}
        for k, by in zip(LEG['R'][:3], a[i]): N[k] = B @ nose_up(by) @ B.T @ D[k]
        for f in (1, 2, 3, 4):
            J = [k for k in LEG['R'][3:] if int(r.names[k][3]) == f]; s = -1. if f < 4 else 1.; rel, *_ = fit([D[r.parent[k]].T @ D[k] @ nose_up(s * a[i, 3]) for k in J], f)
            for k, v in zip(J, rel): N[k] = N[r.parent[k]] @ v
        for k in LEG['R']: p = r.parent[k]; q = quat((N.get(p, D[p]) @ REST[p]).T @ N[k] @ REST[k]); Q[i, k] = q * (1 if q @ Q[i - 1, k] >= 0 else -1)
    out = np.where(on[:, None, None], Q, z['Q']).astype('f4'); v = np.degrees(2 * np.arccos(np.clip(np.abs((out[1:].astype(float) * out[:-1]).sum(2)), 0, 1))); j = np.abs(np.diff(v, axis=0))[:, LEG['R']]; same = (out == z['Q']).all((0, 2)); os.remove(now) if os.path.exists(now) else None; np.savez(now, **{**z, 'Q': out})
    print(f"rage_launch: changed joints {[r.names[i] for i in np.flatnonzero(~same)]}; pictures {np.flatnonzero((out != z['Q']).any((1, 2)))[[0, -1]].tolist()} of {n}; the right leg jerks {j.max():.1f} degrees (before {np.abs(np.diff(np.degrees(2 * np.arccos(np.clip(np.abs((z['Q'][1:].astype(float) * z['Q'][:-1]).sum(2)), 0, 1))), axis=0))[:, LEG['R']].max():.1f}) at {(j.max(1).argmax() + 1) / FPS:.2f} s, fastest {v[:, LEG['R']].max() * FPS:.0f} degrees a second")


if __name__ == '__main__': main(sys.argv[1])
