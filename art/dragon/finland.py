# SPDX-License-Identifier: MIT
"""The finish on land that isn't level: puts the player's clip through the mod's own rule for their place (src/Dragon/Hunt/FinishWay.cs, Acts) and says what stands and what hangs in the air. finland.py <folder of the clips> [picture]

She lies as the ground under her body does (pitch, roll), and the ground beside her head may be higher or lower than that. On the ground the player stands upright in the world, on her they lean with her. Draws the game's bodies: this PC only."""
import sys
import numpy as np
import finfilm as g
f, p, V, Kt = g.f, g.p, g.f.V, g.Kt
FPS = 60; ON_HER, OFF_HER, DOWN = 2.6, 7.4, 7.9; way, run, STANDS = p.way, p.run, p.STANDS


def tilted(pitch, roll):
    """How she lies: nose down by pitch, her right side down by roll."""
    a, b = np.radians((pitch, -roll)); X = np.array(((1, 0, 0), (0, np.cos(a), -np.sin(a)), (0, np.sin(a), np.cos(a)))); Z = np.array(((np.cos(b), -np.sin(b), 0), (np.sin(b), np.cos(b), 0), (0, 0, 1))); return X @ Z


def part(R, w):
    """The w-th part of a turn."""
    a = np.arccos(np.clip((np.trace(R) - 1) / 2, -1, 1)); x = V(R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1])
    if a < 1e-9: return np.eye(3)
    x = x / np.linalg.norm(x); K = np.array(((0, -x[2], x[1]), (x[2], 0, -x[0]), (-x[1], x[0], 0))); a *= w; return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def placed(X, pitch=0., roll=0., first=0., there=0., on=(STANDS, ON_HER), off=(OFF_HER, DOWN)):
    """X: the clip on level ground, in her frame -> the same as the mod sets it down. first, there: how much higher the ground is where the clip begins and where they stand, seen in her frame."""
    n = len(X); t = np.arange(n) / FPS; w = way(t); hers = run(t, *on, .2, .2) - run(t, *off, .2, .2); up = tilted(pitch, roll).T; there = first + (there - first) * run(t, 0, STANDS, .5, .5); out = X.copy()
    for i in range(n): o = V(w[i, 0], 0, w[i, 1]); T = part(up, 1 - hers[i]); out[i, :, :3, :3] = T @ X[i, :, :3, :3]; out[i, :, :3, 3] = (X[i, :, :3, 3] - o) @ T.T + o + (0, there[i] * (1 - hers[i]), 0)
    return out, hers


def feet(X, Y, high):
    """What a foot does that stands on the ground in the clip: how far over (+) or in (-) the ground it is, and how far it slides."""
    n = len(X); t = np.arange(n) / FPS; said = []
    for s, x in p.SIDES:
        j = p.LEG[s][3]
        for a, b, what, _, _ in p.FEET[x]:
            if what != 'ground': continue
            i = np.flatnonzero((t >= max(a, 0)) & (t <= min(b, p.END))); d = Y[i, j, :3, 3] - X[i, j, :3, 3]; h = d[:, 1] - high; k = int(np.abs(h).argmax()); said.append((x, round(float(t[i[0]]), 2), round(float(t[i[-1]]), 2), round(100 * float(np.median(h))), round(100 * float(h[k])), round(float(t[i[k]]), 2), round(100 * float(np.linalg.norm(np.ptp(d[:, [0, 2]], axis=0))))))
    return said


CASES = {'level': {}, 'nose down 10': dict(pitch=10), 'nose down 15': dict(pitch=15), 'nose up 10': dict(pitch=-10), 'nose up 15': dict(pitch=-15), 'her left side down 10': dict(roll=-10), 'her left side down 15': dict(roll=-15), 'her right side down 10': dict(roll=10), 'her right side down 15': dict(roll=15),
         **{f'ground {d:+.1f} m': dict(first=d, there=d) for d in (-1., -.6, -.3, .3, .6, 1.)}}
if __name__ == '__main__':
    B, X, M = g.load(sys.argv[1]); print('foot: from .. to s | usually, at worst (when): cm over the ground | slides cm')
    for name, c in CASES.items(): Y, _ = placed(X, **c); print(f'{name:24}', '  '.join(f'{x} {a}-{b}: {m:+d}, {w:+d} ({k}) | {s}' for x, a, b, m, w, k, s in feet(X, Y, c.get('there', 0.))))
