# SPDX-License-Identifier: MIT
"""How near the rider's limbs come to her skin: ridecheck.py <folder of riding.py> <withhorn.npz> <name> [every]. Smallest gap between each limb's surface and her skin (minus = inside), and where."""
import sys
import numpy as np
import riding

if __name__ == '__main__':
    d, mesh, n, *e = sys.argv[1:]; W = np.load(f'{d}/{n}.npz')['W'].astype(float); P = riding.places(W)[::int(e[0]) if e else 30]; z = np.load(mesh); X, N = [], []
    for k in ('dragon_body', 'dragon_head'):
        v, f = z[k].astype(float), z[k + '.F']; a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]; m = np.cross(b - a, c - a); m /= np.maximum(np.linalg.norm(m, axis=1), 1e-12)[:, None]
        for w in ((1/3, 1/3, 1/3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6), (.45, .45, .1), (.1, .45, .45), (.45, .1, .45)): X.append(a * w[0] + b * w[1] + c * w[2]); N.append(m)
    X, N = np.concatenate(X), np.concatenate(N); out = np.array((0, .3, 0)) - X; near = np.argmin((out ** 2).sum(1)); N *= np.sign((out[near] * N[near]).sum())
    print(n, 'joints:', *(f'{j} {P[0, i].round(2)}' for j, i in dict(hip=6, knee=7, ankle=8, toe=9, shoulder=70, elbow=72, wrist_r=74, wrist_l=44, head=17).items()))
    H = z['dragon_horn'].astype(float); H = H[(np.abs(H[:, 0]) < .3) & (H[:, 2] > .3) & (H[:, 2] < 1.3) & (H[:, 1] > -.1)]; A = np.load(f'{d}/{n}.npz')['W'].astype(float); Q = riding.places(A); c = Q[:, 17] + A[:, 17, :3, 0] * .10 + A[:, 17, :3, 2] * .02      # the spines in front: how near their points come to face and breast
    for w, p, r in (('head', c, .115), ('breast', (Q[:, 13] + Q[:, 16]) / 2, .13)): D = np.linalg.norm(p[:, None] - H[None], axis=2) - r; i, j = np.unravel_index(D.argmin(), D.shape); print(f'  {w} to the spines: {D.min():+.3f} at second {i / 60:.2f}, spine {H[j].round(2)}, {w} {p[i].round(2)}')
    for a, b, r0, r1 in riding.LIMBS:
        best = (9, None)
        for p in P:
            for u in np.linspace(0, 1, 9):
                q = p[a] + (p[b] - p[a]) * u; D = ((X - q) ** 2).sum(1); i = np.argpartition(D, 6)[:6]; g = np.median(((q - X[i]) * N[i]).sum(1)); g = np.sign(g) * np.sqrt(D.min()) - (r0 + (r1 - r0) * u)
                if g < best[0]: best = (g, q.round(2))
        print(f'  {a}-{b}: gap {best[0]:+.3f} at {best[1]}')
