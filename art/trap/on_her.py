# SPDX-License-Identifier: MIT
"""on_her.py <work> <out.npz> [half]: the net on her as tubes with joints and weights, in the space of models/sized/dragon.glb, for whoever draws her. V, F, J (four of her skin's joints), W, joints (their names); uv: once round, along."""
import sys
import numpy as np
import fall
import her


def tubes(on, H, sides=6, clip=fall.DRAPED):
    C = her.Clips(H, [fall.CLIPS]); M = H.bones(C.at(*clip)); J, W, V0 = on['J'].astype(int), on['W'].astype(float), on['V'].astype(float); P = H.skin(M, V0, J, W); m = np.einsum('nk,nkij->nij', W, M[J]); back = np.linalg.inv(m); V, F, U, JJ, WW, n, i0 = [], [], [], [], [], 0, 0; torn = {tuple(x) for x in on['torn'].tolist()}; off = on['strip'];  an = np.arange(sides) * 2 * np.pi / sides
    for lines, thick in ((on['down'], lambda i: .046 if i in (0, len(on['down']) - 1) else .034), (on['across'], lambda i: .055 if i in (0, fall.BACK, len(on['across']) - 1) else .034), (np.split(on['guys'], np.cumsum(on['guy'])[:-1]), lambda i: .046)):
        for i, l in enumerate(lines):
            Q, r = P[l], thick(i); T = np.gradient(Q, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); a = np.cross(T, [.31, .23, .92]); a /= np.linalg.norm(a, axis=1, keepdims=True); b = np.cross(T, a); X = Q[:, None] + r * (np.cos(an)[None, :, None] * a[:, None] + np.sin(an)[None, :, None] * b[:, None]); X = np.einsum('nij,nsj->nsi', back[l][:, :3, :3], X) + back[l][:, None, :3, 3]
            k, j = [x.ravel() for x in np.meshgrid([q for q in range(len(l) - 1) if (i0 + i, q) not in torn and not off[l[q]]], np.arange(sides), indexing='ij')]; q = (j + 1) % sides; A0, A1, B0, B1 = k * sides + j, k * sides + q, (k + 1) * sides + j, (k + 1) * sides + q; F += [n + np.stack([A0, A1, B1], 1), n + np.stack([A0, B1, B0], 1)]; V.append(X.reshape(-1, 3)); JJ.append(np.repeat(J[l], sides, 0)); WW.append(np.repeat(W[l], sides, 0)); U.append(np.stack([np.tile(an / 6.283, len(l)), np.repeat(np.arange(len(l)) * .12, sides)], 1)); n += len(V[-1])
        i0 += len(lines)
    B = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float); Q = np.array([[0, 1, 3], [0, 3, 2], [4, 6, 7], [4, 7, 5], [0, 4, 5], [0, 5, 1], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]])
    for (k, j, w), three in zip(on['bars'], on['three']):          # each bar goes with the knot it hangs from
        k, j = int(k), int(j)
        if off[k]: continue
        L = P[j] - P[k]; L /= np.linalg.norm(L); s = np.cross([.02, .03, 1.], L); s /= np.linalg.norm(s)
        for q in (-1, 0, 1) if three else (0,): X = P[j] + (B * [.066, .051, .225] + [q * .15, 0, 0]) @ np.stack([s, np.cross(L, s), L]); V.append(X @ back[k][:3, :3].T + back[k][:3, 3]); F.append(n + Q); U.append(np.zeros((8, 2))); JJ.append(np.repeat(J[k:k + 1], 8, 0)); WW.append(np.repeat(W[k:k + 1], 8, 0)); n += 8
    return np.concatenate(V), np.concatenate(F), np.concatenate(U), np.concatenate(JJ), np.concatenate(WW)


if __name__ == '__main__':
    H = her.Her(fall.MODELS + 'dragon_lod2.glb', 0.); V, F, U, J, W = tubes(np.load(sys.argv[1] + ('/half-on.npz' if len(sys.argv) > 3 else '/worn-on.npz')), H); np.savez_compressed(sys.argv[2], V=V.astype(np.float32), F=F.astype(np.int32), uv=U.astype(np.float32), J=J.astype(np.uint8), W=W.astype(np.float32), joints=np.array(H.names)); print(len(V), 'corners', len(F), 'triangles; as she is bound: from', V.min(0).round(1), 'to', V.max(0).round(1))
