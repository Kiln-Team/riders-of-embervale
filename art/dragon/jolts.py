# SPDX-License-Identifier: MIT
"""What jerks: jolts.py <scene.npz> [first last]. For every joint of every dragon: how much its push (acceleration) changes from one picture to the next, seen from her trunk, against what is usual for that joint in the seconds around; and turns that jump. A living
animal has no corner in its movement: the worst places are named with their second."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show

q = np.load(sys.argv[1]); r = show.dragon().rig; Z = show.dragon().size; H = np.asarray(r.head) * Z; T = np.asarray(r.tip) * Z; core = r.i('spine_002')
for x in 'ab':
    if f'{x}.B' not in q.files: continue
    B = q[f'{x}.B'].astype(float); B = B[int(sys.argv[2]):int(sys.argv[3]) + 1] if len(sys.argv) > 3 else B; o = int(sys.argv[2]) if len(sys.argv) > 3 else 0; C = B[:, core]; Q = np.einsum('tba,tjbc->tjac', C[:, :, :3], B[..., :3]); p = np.einsum('tjab,jb->tja', B[..., :3], T) + B[..., 3]; c = np.einsum('tab,b->ta', C[:, :, :3], H[core]) + C[:, :, 3]; p = np.einsum('tba,tjb->tja', C[:, :, :3], p - c[:, None])
    v = np.diff(p, axis=0) * 60; a = np.diff(v, axis=0) * 60; j = np.linalg.norm(np.diff(a, axis=0), axis=2); k = np.ones(61) / 61; usual = np.stack([np.convolve(np.pad(j[:, i], 30, 'edge'), k, 'valid') for i in range(j.shape[1])], 1); R = j / (usual + 3.); L = []
    for i in range(R.shape[1]):
        t = int(R[:, i].argmax()); L.append((R[t, i], t, i))
    L.sort(reverse=True); print(f'{x}: change of push from picture to picture, times the usual'); [print(f'   {r.names[i]:18s} at {(t + o) / 60:6.2f} s  x{s:4.1f}  {j[t, i]:6.1f} m/s2 (usual {usual[t, i]:5.1f})') for s, t, i in L[:10]]
    W = np.einsum('tjba,tjbc->tjac', Q[:-1], Q[1:]); w = np.degrees(np.arccos(np.clip((np.trace(W, axis1=2, axis2=3) - 1) / 2, -1, 1))) * 60; dw = np.abs(np.diff(w, axis=0)); i = np.unravel_index(np.argsort(-dw.ravel())[:400], dw.shape); seen = set(); print('   turns that jump, degrees a second from one picture to the next:', end=' ')
    for t, n in zip(*i):
        if r.names[n] not in seen and len(seen) < 6: seen.add(r.names[n]); print(f'{r.names[n]} {dw[t, n]:.0f} at {(t + o) / 60:.2f} s', end='; ')
    print()
