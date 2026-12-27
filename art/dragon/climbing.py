# SPDX-License-Identifier: MIT
"""Getting on and off her while she lies, as climbs.json has it: for every clip a node each .05 s, 19 numbers.
Level, over even ground (0), ahead = along her neck, 0 = under the seat, metres and degrees: the pelvis (right, up, ahead), its yaw, pitch, roll, the chest's yaw, pitch, roll, and for the left and the right leg how far the thigh is bent forward, spread and turned, the knee, the ankle.
The numbers come out of one calculation over the whole clip (tools of 25 December, out/dragon/climb-seat/work/move.py): feet that stand still where they hold, hands within reach of what they hold, joints within what the accepted clips of the horse's rider reach, the body outside her skin, horn and mane, and no more hurry than needed."""
import json
from pathlib import Path
import numpy as np
from rider import LEG

DT, DEG = .05, 57.29578; V = np.array


def nodes(name): return V(json.loads((Path(__file__).resolve().parent / 'climbs.json').read_text())[name], float)


def between(X, fps=60):
    """A smooth curve through the nodes, a value each picture."""
    n, h = len(X), DT; A = np.diag(np.full(n, 4.)) + np.diag(np.ones(n - 1), 1) + np.diag(np.ones(n - 1), -1); A[0, :] = A[-1, :] = 0; A[0, 0] = A[-1, -1] = 1; r = np.zeros_like(X); r[1:-1] = 6 * (X[2:] - 2 * X[1:-1] + X[:-2]) / h ** 2; M = np.linalg.solve(A, r)
    t = np.arange(int(round((n - 1) * h * fps)) + 1) / fps; i = np.minimum((t / h + 1e-9).astype(int), n - 2); a, b = (i + 1) * h - t, t - i * h; a, b = a[:, None], b[:, None]
    return M[i] * a ** 3 / (6 * h) + M[i + 1] * b ** 3 / (6 * h) + (X[i] / h - M[i] * h / 6) * a + (X[i + 1] / h - M[i + 1] * h / 6) * b


def T3(y, p, r):
    """rider.turn for many: Ry(yaw) Rx(pitch) Rz(roll)."""
    y, p, r = y / DEG, p / DEG, r / DEG; cy, sy, cp, sp, cr, sr = np.cos(y), np.sin(y), np.cos(p), np.sin(p), np.cos(r), np.sin(r)
    return np.stack([cy * cr + sy * sp * sr, -cy * sr + sy * sp * cr, sy * cp, cp * sr, cp * cr, -sp, -sy * cr + cy * sp * sr, sy * sr + cy * sp * cr, cy * cp], -1).reshape(y.shape + (3, 3))


def body(X, b):
    """The 19 numbers -> places and turns in level; b: the rider's skeleton (riding.py body())."""
    ap = lambda M, v: np.einsum('...ab,...b->...a', M, v); o = dict(pel=X[..., :3], Dp=T3(X[..., 3], X[..., 4], X[..., 5]), Dc=T3(X[..., 6], X[..., 7], X[..., 8])); Dp = o['Dp']
    for s, x, i in ((-1, 'l', 9), (1, 'r', 14)):
        f, sp, tw, kn, an = (X[..., i + j] / DEG for j in range(5)); d = np.stack([s * np.sin(sp), -np.cos(sp) * np.cos(f), np.cos(sp) * np.sin(f)], -1); v = np.stack([-d[..., 2], 0 * f, d[..., 0]], -1); z = np.broadcast_to(V((0, 0, -1.)), d.shape); e = np.cross(v, z); w = z + e + np.cross(v, e) / (1 - d[..., 1] + 1e-6)[..., None]
        c = lambda a: np.cos(a)[..., None]; n = lambda a: np.sin(a)[..., None]; q = w * c(s * tw) + np.cross(d, w) * n(s * tw); sh = d * c(kn) + q * n(kn); fr = d * n(kn) - q * c(kn); ex = fr * c(an) - sh * n(an); up = -sh * c(an) - fr * n(an)      # q: where the shin goes when the knee bends; fr: the front of the shin
        F = Dp @ np.stack([np.cross(up, ex), up, ex], -1); hip = o['pel'] + ap(Dp, b.W[1] @ b.t[LEG[s][0]]); knee = hip + ap(Dp, d) * np.linalg.norm(b.t[LEG[s][1]]); ankle = knee + ap(Dp, sh) * np.linalg.norm(b.t[LEG[s][2]])
        o.update({'toe' + x: ankle + ap(F, b.W[LEG[s][2]] @ b.t[LEG[s][3]]), 'F' + x: F, 'pole' + x: ap(Dp, d * n(kn / 2) - q * c(kn / 2)), 'knee' + x: knee, 'ankle' + x: ankle})
    return o
