# SPDX-License-Identifier: MIT
"""The rider's figure bent to any pose: the skin of the one figure in the scratch folder, hung on the joints it was built around. Only for pictures and films; the game draws the player."""
import os

import numpy as np

from look import scene

S4 = np.diag([-1., 1, 1, 1]); G = lambda a, r: {j: r for j in a}
TRUNK, ARMS, LEGS = {1: .16, 10: .15, 11: .15, 12: .15, 13: .16, 14: .16, 15: .16}, {39: .085, 40: .080, 41: .068, 42: .062, 43: .055, 69: .085, 70: .080, 71: .068, 72: .062, 73: .055}, {2: .115, 6: .115, 3: .072, 7: .072}
PARTS = dict(R_tunic={**TRUNK, **ARMS, 2: .125, 6: .125}, R_belt=G((10, 11), .16), R_breeches={**LEGS, 1: .16}, R_boots={3: .075, 4: .055, 5: .05, 7: .075, 8: .055, 9: .05}, R_gloves={42: .055, 43: .05, 44: .045, 72: .055, 73: .05, 74: .045}, R_head={16: .06, 17: .09})
END = {1: 10, 10: 11, 11: 12, 12: 13, 13: 14, 14: 15, 15: 16, 16: 17, 2: 3, 3: 4, 4: 5, 6: 7, 7: 8, 8: 9, 39: 40, 40: 41, 41: 42, 42: 43, 43: 44, 69: 70, 70: 71, 71: 72, 72: 73, 73: 74, 44: 53, 74: 83}


class Figure:
    def __init__(self):
        z = np.load(f'{scene.WORK}/rider/fig_fly.npz'); W = np.load(f'{scene.WORK}/rider/ws_saddle.npz')['Ws'][0]; W = S4 @ W @ S4; self.inv = np.linalg.inv(W); at = W[:, :3, 3]; self.parts = []; P, N, I, K = z['P'].astype(float), z['N'].astype(float), z['I'], z['K']; self.neck = at[15] + [0, .06, -.10]
        for k in np.unique(K):
            u, i = np.unique(I[K[I[:, 0]] == k], return_inverse=True); p = P[u]; k = str(k); q = dict(P=p, N=N[u], I=i.reshape(-1, 3), k=k)
            if k == 'R_cloak':
                h = np.clip((p[:, 1] - at[15, 1] - .12) / .16, 0, 1); d = p - self.neck; s = np.clip((-.45 * d[:, 1] - .89 * d[:, 2] - .10) / 1.15, 0, 1) * (h <= 0); q.update(J=np.tile([17, 15, 1], (len(p), 1)), W=np.stack([h, (1 - h) * (1 - .75 * s), (1 - h) * .75 * s], 1), s=s)
            else:
                J = list(PARTS[k]); D = []
                for j in J:
                    a = at[j]; b = at[END[j]] if j in END else a + W[j, :3, :3] @ [.0, .12, .02]; t = np.clip(((p - a) @ (b - a)) / max((b - a) @ (b - a), 1e-9), 0, 1); D.append(np.linalg.norm(p - a - t[:, None] * (b - a), axis=1) / PARTS[k][j])
                D = np.stack(D, 1); o = np.argsort(D, 1)[:, :3]; d = np.take_along_axis(D, o, 1); w = np.exp(-9 * (d - d[:, :1])); q.update(J=np.array(J)[o], W=w / w.sum(1, keepdims=True))
            self.parts.append(q)

    def draw(self, W, place=None, t=0., wind=1., side=0.):
        """W: the rider's joints in the game's space (seat.py). place: the tilt of the animal. t: seconds, for the cloak's flutter; side: how far it swings to the left, degrees."""
        A = S4 @ W @ S4 @ self.inv; T = np.eye(4) if place is None else place; A = T @ A; out = []
        for q in self.parts:
            M = np.einsum('vk,vkij->vij', q['W'], A[q['J']]); P = np.einsum('vij,vj->vi', M[:, :3, :3], q['P']) + M[:, :3, 3]; N = np.einsum('vij,vj->vi', M[:, :3, :3], q['N']); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
            if q['k'] == 'R_cloak':                               # waves run down the cloth; it lifts off the croup and never sinks into it
                s, x = q['s'], q['P'][:, 0]; f = wind * s ** 1.2 * (.050 + .030 * np.sin(2 * np.pi * (1.9 * t - 1.35 * s) + 3 * x) + .018 * np.sin(2 * np.pi * (3.1 * t - 2.3 * s) - 5 * x)); x0 = (P - T[:3, 3]) @ T[:3, 0]; P = P - np.outer(x0 * .30 * s ** .7 * (1 - min(wind, 1.)), T[:3, 0])      # in still air it hangs in folds, narrower
                P = P + np.outer(f, T[:3, 1]) + np.outer(np.sin(np.radians(side)) * 1.15 * s ** 1.3 + .02 * s * np.sin(2 * np.pi * (1.1 * t - s)), T[:3, 0])
            out.append(dict(P=P, N=N, UV=np.zeros((len(P), 2)), I=q['I'], color=tuple(1.5 * c for c in scene.CLOTHES[q['k']]), rough=.85, mat='rider', k=q['k']))
        return out
