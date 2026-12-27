# SPDX-License-Identifier: MIT
"""Which part of each of her eyes a camera sees: eyes.py <folder with raw.npz, cams.npz> [from] [to] [step]. Rays from the camera to points all over the front of each eyeball, against her whole skin (level 1). 1 = nothing in the way of the half that is turned to the camera."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
W = sys.argv[1]; a, b, st = [float(x) for x in sys.argv[2:5]] + [18.9, 20.6, .1][len(sys.argv[2:5]):]; LOW = os.environ.get('LOW', 'out/dragon/kit/final/low'); r = show.dragon().rig; Z = 1.16
l = np.load(f'{LOW}/lod1.npz'); ks = sorted({k.split('.')[0] for k in l.files}); off = 0; P, J, V, F, K = [], [], [], [], []
for k in ks:
    if f'{k}.F' not in l.files: continue
    p = l[f'{k}.P']; P.append(p); J.append(l[f'{k}.J']); V.append(l[f'{k}.W']); F.append(l[f'{k}.F'] + off); K += [k] * len(p); off += len(p)
P, J, V, F = map(np.concatenate, (P, J, V, F)); V = V / V.sum(1, keepdims=True); K = np.array(K); names = np.array(r.names); own = names[J[np.arange(len(P)), V.argmax(1)]]; P1 = np.c_[P, np.ones(len(P))]
eye = {s: np.flatnonzero(own == 'eye_' + s) for s in 'LR'}; isl = ~np.isin(F, np.r_[eye['L'], eye['R']]).any(1); head = isl & np.array([o.startswith(('head', 'jaw', 'lip', 'neck_01', 'brow', 'lid', 'horn')) for o in own])[F].any(1)
if '-v' in sys.argv or __name__ == '__main__': print('parts', ks, 'eye corners', len(eye['L']), len(eye['R']), 'triangles in the way', int(head.sum()))
def seen(B, eyepoint):
    X = np.einsum('vk,vkab,vb->va', V, B[J], P1); T = X[F[head]]; e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]; s0 = eyepoint - T[:, 0]; q = np.cross(s0, e1); o = []
    for s in 'LR':
        Y = X[eye[s]]; c = Y.mean(0); f = (Y - c) @ (eyepoint - c) > 0; hit = 0; Y = Y[f]
        for y in Y:
            d = (y - eyepoint); h = np.cross(d, e2); det = (e1 * h).sum(1); inv = 1 / np.where(abs(det) < 1e-12, 1e-12, det); u = (s0 * h).sum(1) * inv; v = (q @ d) * inv; t = (e2 * q).sum(1) * inv; hit += bool(((u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-3) & (t < .9995)).any())
        o.append(1 - hit / max(len(Y), 1))
    return o
if __name__ == '__main__':
    z = np.load(f'{W}/raw.npz'); c = np.load(f'{W}/cams.npz'); i_h = r.i('head')
    for t in np.arange(a, b + 1e-6, st):
        i = abs(z['t'] - t).argmin(); j = abs(c['t'] - t).argmin(); B = z['B'][i].astype(float); e = c['cam'][j][:3].astype(float); H = B[i_h]; d = e - H[:, 3]; d /= np.linalg.norm(d); loc = H[:, :3].T @ d / Z ** 0; L, R_ = seen(B, e)
        print(f'{t:.2f}  left {L:.2f} right {R_:.2f}   camera seen from the head: {np.degrees(np.arcsin(loc[1] / np.linalg.norm(loc))):.0f} up {np.degrees(np.arctan2(loc[0], loc[2])):.0f} left')
