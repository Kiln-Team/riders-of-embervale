# SPDX-License-Identifier: MIT
"""Weight and texture instead of a ball. On top of lean.py's keel and waist: hind legs shorter and massive, the breast a mass of muscle that runs without a step out of the neck, rows of scales that lie backwards over breast and lower neck.
Bends the finished net at rest: the order of its points, their weights and their places in the pictures stay; the scales are a part of their own that hangs on the same joints.
body.py <a|b> <folder with lod*.npz> <new folder> [file ...]"""
import os, sys
import numpy as np
A = np.asarray; HERE = os.path.dirname(os.path.abspath(__file__)); K = sys.argv[1] if __name__ == '__main__' else 'b'
ST = 'tail_012 tail_006 tail_001 pelvis spine_001 spine_002 spine_003 spine_004 spine_005 neck_001 neck_003 neck_006 neck_009 neck_012 head'.split()      # places along her middle line; how much broader, higher and deeper she gets there:
KINDS = dict(
    a=dict(now=(3.06, 3.06, 3.10, 3.04, 2.86, 2.62, 2.40, 2.25, 2.19, 2.23, 2.37, 2.59, 2.86, 3.04, 3.25, 3.50), thigh=1.42, shank=1.42, foot=1.24, long=.33, wide=.215, lift=(8, 15), rough=.10, tall=.10, up=92., muscle=.17,
        side=(1, 1.16, 1.34, 1.18, 1.10, 1.10, 1.14, 1.19, 1.21, 1.23, 1.25, 1.21, 1.14, 1.06, 1), top=(1, 1.14, 1.34, 1.30, 1.18, 1.16, 1.12, 1.06, 1.02, 1.08, 1.24, 1.21, 1.14, 1.05, 1), low=(1, 1.12, 1.22, 1.08, 1, 1, 1, 1, 1., 1.05, 1.22, 1.30, 1.17, 1.05, 1), ridge=.10, arm=(1.36, 1.36, 1.30, 1.16), plate=(1.12, 1.3, 1.45, 1.6), delt=.20),
    b=dict(now=(3.04, 3.02, 3.05, 2.98, 2.80, 2.58, 2.38, 2.25, 2.20, 2.24, 2.35, 2.54, 2.77, 2.97, 3.20, 3.48), thigh=1.50, shank=1.52, foot=1.30, long=.52, wide=.215, lift=(8, 21), rough=.22, tall=.22, up=96., muscle=.17,
        side=(1, 1.24, 1.50, 1.26, 1.15, 1.15, 1.20, 1.26, 1.28, 1.31, 1.34, 1.29, 1.20, 1.08, 1), top=(1, 1.20, 1.50, 1.44, 1.28, 1.24, 1.18, 1.08, 1.02, 1.12, 1.34, 1.30, 1.20, 1.07, 1), low=(1, 1.16, 1.30, 1.12, 1, 1, 1, 1, 1., 1.06, 1.28, 1.40, 1.23, 1.06, 1), ridge=.16, arm=(1.46, 1.48, 1.40, 1.22), plate=(1.12, 1.9, 1.85, 2.3), delt=.26))
if __name__ == '__main__': os.environ['BODY'] = K
sys.path.insert(0, HERE)
import lean, shape, sculpt
from rig import unit, turn
sm = lean.sm; Z = sculpt.SIZE
KEEL = A((0, .10, .20, .30, .38, .42, .44, .45, .45, .45, .43, .39, .32, .22, .10, 0))          # still a keel, but with flesh on it


SM = lambda x: x * x * (3 - 2 * x)
share = lambda W: W.astype(float) / np.maximum(W.astype(float).sum(1, keepdims=True), 1e-9)


class Middle:
    """Her middle line from the tail over the back to the head, at rest, in metres: where along it a point lies, and which way is up there."""

    def __init__(s, rig, k):
        n = [f'tail_{i:03d}' for i in range(16, 0, -1)] + ['pelvis'] + [f'spine_{i:03d}' for i in range(1, 6)] + [f'neck_{i:03d}' for i in range(1, 13)] + ['head']; C = A([rig.at(x) for x in n]) * Z; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; at = [l[n.index(x)] for x in ST]; s.l = np.arange(0, l[-1], .04); s.C = np.stack([np.interp(s.l, l, C[:, j]) for j in range(3)], 1); g = np.exp(-.5 * (np.arange(-12, 13) / 5.) ** 2); g /= g.sum(); soft = lambda v: np.convolve(np.pad(v, 12, mode='edge'), g, 'valid')
        s.C = np.stack([soft(s.C[:, j]) for j in range(3)], 1); s.D = np.gradient(s.C, axis=0); s.D /= np.linalg.norm(s.D, axis=1, keepdims=True); s.U = np.cross(s.D, (1., 0, 0)); s.U *= np.sign(s.U[:, 1:2]); s.F = np.stack([soft(np.interp(s.l, at, k[v])) for v in ('side', 'top', 'low')], 1); s.R = soft(np.interp(s.l, [l[n.index(x)] for x in ('tail_004', 'tail_001', 'spine_001', 'spine_004', 'spine_005', 'neck_001', 'neck_003', 'neck_007')], A((0, .7, 1, .75, .25, .35, .9, 0)) * k['ridge']))

    def move(s, P):
        """Every point carried outwards from the middle line: broader, higher, deeper, and two ridges of muscle beside the spine."""
        i = np.concatenate([((p[:, None, 1:] - s.C[None, :, 1:]) ** 2).sum(2).argmin(1) for p in np.array_split(P, max(1, len(P) // 4000))]); v = P - s.C[i]; h = (v * s.U[i]).sum(1); f = s.F[i]; up = SM(np.clip(.5 + h / .5, 0, 1)); d = h * (np.where(h > 0, f[:, 1], f[:, 2]) - 1); r = s.R[i] * up * np.exp(-((np.abs(P[:, 0]) / .36 - 1) / .55) ** 2); Q = P + s.U[i] * (d + r)[:, None]; Q[:, 0] = P[:, 0] * f[:, 0]; return Q


def limbs(P, J, W, new, old, k, flat=False):
    """Hind legs: thigh and shank drawn together lengthwise and thicker across, more to the outside; feet carried along. Wings: carried out with the shoulder, the arm thicker (flat: a skin, which has no thickness)."""
    w = share(W); D = np.zeros_like(P); s0 = sculpt.BODY['wing']
    for i, n in enumerate(old.names):
        leg = n.startswith(('thigh', 'lower_leg', 'hind_foot', 'toe')); wing = n.startswith('wing')
        if not (leg or wing): continue
        own = ((J == i) * w).sum(1); m = own > 0
        if not m.any(): continue
        a, b, a1, b1 = old.head[i] * Z, old.tip[i] * Z, new.head[i] * Z, new.tip[i] * Z; d = unit(b - a); v = P[m] - a; s = v @ d; L = np.linalg.norm(b - a); f = np.linalg.norm(b1 - a1) / L; c = v - s[:, None] * d; t = np.clip(s / L, 0, 1); side = 1 if n.endswith('_L') else -1; big = np.ones((len(c), 3))
        if wing:
            f = s0; q = k['arm']; big *= s0
            if not flat and n.startswith(('wing_arm', 'wing_forearm', 'wing_hand')): big *= (np.interp(t, (0, 1), q[:2]) if n.startswith('wing_arm') else np.interp(t, (0, .3, 1), (q[1], q[2], q[3])) if n.startswith('wing_forearm') else np.interp(t, (0, 1), (q[3], 1.)))[:, None]
            along = s * f
        else:
            g = np.interp(t, (0, .3, .7, 1), (k['thigh'], k['thigh'] + .06, k['thigh'], (k['thigh'] + k['shank']) / 2)) if n.startswith('thigh') else np.interp(t, (0, .3, 1), ((k['thigh'] + k['shank']) / 2, k['shank'] + .04, k['foot'])) if n.startswith('lower_leg') else np.interp(t, (0, 1), (k['foot'], 1.06)) if n.startswith('hind_foot') else np.full(len(t), 1.06)
            big *= g[:, None]; big[:, 0] = 1 + (g - 1) * (1.05 + .55 * np.tanh(c[:, 0] * side / .25)); along = np.where(s > 0, s * f, s)
            if n.startswith('thigh'): e = unit(np.cross(d, (1, 0, 0))); e = e if e[1] > 0 else -e; q = c @ e; c = c - np.outer(np.maximum(q, 0) * (1 - (1.04 - .44 * np.exp(-(np.maximum(s, 0) / L / .55) ** 2)) / g), e)
        D[m] += own[m, None] * (a1 + along[:, None] * d + c * big - P[m])
    return P + D


def pieces(P, F):
    """Which loose piece every point belongs to."""
    _, i = np.unique(P.round(5), axis=0, return_inverse=True); i = i.ravel(); a, b = np.vstack([i[F[:, [0, 1]]], i[F[:, [1, 2]]]]).T; l = np.arange(i.max() + 1)
    while True:
        o = l.copy(); np.minimum.at(l, a, o[b]); np.minimum.at(l, b, o[a]); l = l[l]
        if (l == o).all(): return np.unique(l, return_inverse=True)[1].ravel()[i]


def softer(P, F, J, W, old, joint='wing_arm_L', reach=2.2, wide=.90, out=.30):
    """The skin around the shoulder shares its movement over a wider stretch, so that a raised arm pushes no fold into the back: the weights spread out over the net there, and only there."""
    u, i = np.unique(P.round(5), axis=0, return_inverse=True); i = i.ravel(); f = i[F]; e = np.unique(np.sort(np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), axis=1), axis=0); e = e[e[:, 0] != e[:, 1]]; a = old.at(joint) * Z; X = u * np.sign(u[:, :1] + 1e-9) ** A((1, 0, 0)); r = sm((reach - np.linalg.norm((X - a - (out, 0, 0)) * (.85, 1, 1), axis=1)) / (reach * .55)); near = np.nonzero(r > 0)[0]; at = np.full(len(u), -1); at[near] = np.arange(len(near)); m = (at[e] >= 0).all(1); e = at[e[m]]; js = np.unique(J[np.isin(i, near)]); D = np.zeros((len(near), len(js))); w = share(W); k = np.isin(i, near); q = np.nonzero(k)[0]
    for c in range(J.shape[1]): D[at[i[q]], np.searchsorted(js, J[q, c])] = 0
    seen = np.zeros(len(near), bool); first = q[np.unique(at[i[q]], return_index=True)[1]]
    for c in range(J.shape[1]): np.add.at(D, (at[i[first]], np.searchsorted(js, J[first, c])), w[first, c])
    n = np.maximum(np.bincount(e.ravel(), minlength=len(near)), 1)[:, None]; step = np.linalg.norm(u[near][e[:, 0]] - u[near][e[:, 1]], axis=1).mean(); rr = r[near][:, None]
    for _ in range(int(np.clip((wide / step) ** 2 * 2, 8, 700))):
        s = np.zeros_like(D); np.add.at(s, e[:, 0], D[e[:, 1]]); np.add.at(s, e[:, 1], D[e[:, 0]]); D += rr * .8 * (s / n - D)
    limb = np.array([old.names[x].startswith(('wing', 'thigh', 'lower_leg', 'hind_foot')) for x in js]); J, W = J.copy(), w.copy(); K, V = [], []
    for g in (limb, ~limb):          # two joints of the limb and two of the trunk; what each side has together stays, so nothing jumps from one point to the next
        E = D[:, g]; k = np.argsort(-E, axis=1)[:, :2]; v = np.take_along_axis(E, k, 1) - (np.sort(E, axis=1)[:, -3][:, None] if E.shape[1] > 2 else 0) + 1e-9; K.append(np.nonzero(g)[0][k]); V.append(v / v.sum(1, keepdims=True) * E.sum(1, keepdims=True))
    top, v = np.hstack(K), np.hstack(V); v /= v.sum(1, keepdims=True); J[q] = js[top][at[i[q]]]; W[q] = v[at[i[q]]]; return J, W


def shoulder(P, F, old, h):
    """A heavy muscle that comes from the neck and the back over the joint and onto the arm."""
    N = lean.normals(P, F); a, b, n0 = old.at('wing_arm_L') * Z, old.at('wing_forearm_L') * Z, old.at('neck_001') * Z; C = A([n0 + (.45, .15, .1), a + (-.25, .22, .15), a + (.15, .08, .02), a + (b - a) * .30, a + (b - a) * .55]); X = P * np.sign(P[:, :1] + 1e-9) ** A((1, 0, 0)); d = np.full(len(P), 9e9); t = np.zeros(len(P)); best = np.zeros(len(P))
    for i, (p, q) in enumerate(zip(C[:-1], C[1:])): u = np.clip(((X - p) @ (q - p)) / ((q - p) @ (q - p)), 0, 1); e = np.linalg.norm(X - p - u[:, None] * (q - p), axis=1); m = e < d; d[m] = e[m]; best[m] = (i + u)[m]
    d = N * (h * np.interp(best, (0, 1, 1.6, 2.2, 2.9, 3.6, 4), (.2, .4, 1.1, 1.3, .7, .15, 0)) * (.45 + .75 * np.clip(N[:, 1], 0, 1)) * np.exp(-(np.maximum(d - .35, 0) / .45) ** 2))[:, None]
    u, i = np.unique(P.round(5), axis=0, return_inverse=True); i = i.ravel(); f = i[F]; e = np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); e = e[(np.linalg.norm(u[e[:, 0]] - a * np.where(u[e[:, 0], :1] < 0, (-1, 1, 1), (1, 1, 1)), axis=1) < 3.2)]; D = np.zeros((len(u), 3)); D[i] = d; n = np.maximum(np.bincount(e.ravel(), minlength=len(u)), 1)[:, None]; step = np.linalg.norm(u[e[:, 0]] - u[e[:, 1]], axis=1).mean(); m = np.zeros(len(u), bool); m[e] = True
    for _ in range(int(np.clip((.30 / step) ** 2 * 2, 8, 300))): s = np.zeros_like(D); np.add.at(s, e[:, 0], D[e[:, 1]]); np.add.at(s, e[:, 1], D[e[:, 0]]); D[m] += .8 * (s / n - D)[m]
    return P + D[i]          # the skin is lifted as a whole: point by point along its own normal it would fold in the armpit


CORE = ('pelvis', 'spine', 'ribs', 'belly', 'seat', 'neck', 'tail', 'spike', 'throat_2', 'throat_3', 'vane')


def whole(P, F, J, W, new, old, k, part, mid, cap=None, soft=None):
    """-> places after the slimming and after everything, and how much of each point is trunk."""
    core = (np.isin(J, [i for i, n in enumerate(old.names) if n.startswith(CORE)]) * share(W)).sum(1); on = lean.trunk(old.names, J, W); P1 = lean.slim(P, on, NOW=A(k['now']), KEEL=KEEL, MUSCLE=k['muscle'], RIBS=.8)
    P1 = P1 if cap is None else P1 + cap
    if soft: J, W = soft; core = (np.isin(J, [i for i, n in enumerate(old.names) if n.startswith(CORE)]) * share(W)).sum(1)          # the shape follows the same soft shares as the movement, or the arm's root would fold into the flank
    if part != 'dragon_horn': return P1, limbs(P1 + core[:, None] * (mid.move(P1) - P1), J, W, new, old, k, part == 'dragon_wing'), on
    c = pieces(P, F); foot = np.zeros((c.max() + 1, 3)); C = mid.C[np.concatenate([((p[:, None] - mid.C[None]) ** 2).sum(2).argmin(1) for p in np.array_split(P, max(1, len(P) // 4000))])]; far = np.linalg.norm(P - C, axis=1); own = np.zeros(c.max() + 1); np.add.at(own, c, core); own /= np.bincount(c); lo = np.full(c.max() + 1, 9e9); np.minimum.at(lo, c, far); m = far < lo[c] + .05; n = np.bincount(c, m, minlength=len(foot)); [foot.__setitem__((slice(None), j), np.bincount(c, m * P[:, j], minlength=len(foot)) / n) for j in range(3)]
    f1 = lean.slim(foot, np.minimum(own, 1), NOW=A(k['now']), KEEL=KEEL, MUSCLE=k['muscle'], RIBS=.8) ; to = mid.move(f1); v = P - foot[c]; back = foot[:, 2] < old.at('neck_001')[2] * Z + .1; hi, br = np.where(back, k['plate'][2], k['plate'][0]), np.where(back, k['plate'][3], k['plate'][1]); mean = np.abs(foot[:, 0]) < .12; z = np.where(mean, 1, .45); hi, br = (1 + (hi - 1) * z)[c], (1 + (br - 1) * z)[c]; big = np.stack([hi, hi, br], 1); spine = own[c] > .9; Q = np.where(spine[:, None], to[c] + v * big, P1); return P1, limbs(Q, J, W, new, old, k), on


def places(P, F, uv, on, rig, k, seed=11):
    """Rows of scales over the breast and the lower neck, every row covering the root of the next one behind it. Each is a keeled leaf of nine triangles and rides on one point of the skin."""
    g = np.random.default_rng(seed); N = lean.normals(P, F); names = [f'spine_{i:03d}' for i in (1, 2, 3, 4, 5)] + [f'neck_{i:03d}' for i in range(1, 9)]; C = A([rig.at(n) for n in names]) * Z; C[:5, 1] -= .35; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; ok = np.nonzero((on > .80) & (N[:, 1] < .55))[0]; Q = P[ok]
    a, b = l[1] - .10, l[-1] - .30; s = a; row = 0; out = []; edge = g.uniform(.86, 1.06, 100)
    while s < b:
        c = A([np.interp(s, l, C[:, j]) for j in range(3)]); d = unit(A([np.interp(s + .3, l, C[:, j]) - np.interp(s - .3, l, C[:, j]) for j in range(3)])); down = unit(np.cross(d, (1, 0, 0))); down = down if down[1] < 0 else -down; u = (s - a) / (b - a); size = (.50 + .50 * lean.sm(u / .25)) * (1 - .52 * lean.sm((u - .32) / .60)); top = k['up'] * (.62 + .38 * lean.sm(u / .25)) * (1 - .45 * lean.sm((u - .32) / .6))
        for sd in (1, -1):
            phi = 0. if row % 2 == 0 else .5; first = True; ang = None
            ang = 0.; step = 0
            while True:
                if step or row % 2:
                    q = np.radians(ang); dd = down * np.cos(q) + A((sd, 0, 0)) * np.sin(q); e = Q - c; r_ = e @ dd; off = np.linalg.norm(e - r_[:, None] * dd, axis=1) + 9 * (r_ < .2); R = r_[off.argmin()]; ang += np.degrees(k['wide'] * size * .80 * (1 - .40 * ang / top) / max(R, .4)) * (.5 if step == 0 else 1)
                if ang > top * edge[min(row, 99)]: break
                if ang == 0. and sd < 0: step += 1; continue
                q = np.radians(ang + (g.normal(0, 1.2) if ang else 0)); dd = down * np.cos(q) + A((sd, 0, 0)) * np.sin(q); e = Q - c; r_ = e @ dd; off = np.linalg.norm(e - r_[:, None] * dd, axis=1) + 9 * (r_ < .2); i = off.argmin()
                if off[i] < .16: out.append((ok[i], d, size * (1 - .55 * (ang / top) ** 1.5) * (1 + g.normal(0, k['rough'])), ang / top, row, (ok[(np.abs(Q[:, 2] - P[ok[i], 2]) + .6 * np.abs(Q[:, 1] - P[ok[i], 1] - .9) + 5 * (N[ok, 1] > .5) + g.uniform(0, .5, len(ok)) + 5 * (Q[:, 0] * sd < .2) + 99 * ~np.isfinite(uv[ok, 0])).argmin()])))
                step += 1
        s += k['long'] * size * .56; row += 1
    return g, N, out, row


def scales(P, F, J, W, uv, on, rig, k, seed=11):
    g, N, out, row = places(P, F, uv, on, rig, k, seed); rows = row; own = np.isfinite(uv[:, 0]); body = np.nonzero(own & (on > .8))[0]; mine = lambda i: i if own[i] else body[((P[body] - P[i] * (1, 1, 0) - (0, 0, 2.2)) ** 2 @ (1, .3, 1.)).argmin()]; V, T, UV, JJ, WW, TT = [], [], [], [], [], []; X = np.array(((0, 3, 5), (0, 5, 2), (2, 5, 4), (2, 4, 1), (3, 6, 5), (5, 6, 4), (3, 4, 6), (0, 1, 4), (0, 4, 3)))
    for i, d, z, far, row, side in out:
        n = N[i]; b = unit(-d + n * (d @ n)); b = turn(n, g.normal(0, 5 + 14 * k['rough'])) @ b; x = np.cross(n, b); lift = np.radians(g.uniform(*k['lift'])) * (.35 + .65 * (1 - far)); L = k['long'] * z; w = k['wide'] * z * .5 * (1 + g.normal(0, k['rough'] * .5)); spike = g.random() < k['tall'] and far > .12
        if spike: L *= 1.18; w *= .74; lift += np.radians(9)
        f = b * np.cos(lift) + n * np.sin(lift); h = np.cross(x, f); h = h if h @ n > 0 else -h; o = P[i] - n * .004 - b * L * .22
        V.append(A((o - x * w * .72, o + x * w * .72, o + h * w * .30, o + f * L * .46 - x * w - h * .01, o + f * L * .46 + x * w - h * .01, o + f * L * .48 + h * w * .42, o + f * L - h * L * .05))); T.append(X + 7 * len(T)); UV.append(np.repeat(uv[mine(i) if far < .10 + .06 * g.random() or row > rows * (.55 + .3 * g.random()) else side][None], 7, 0)); JJ.append(np.repeat(J[i][None], 7, 0)); WW.append(np.repeat(W[i][None], 7, 0)); m = (1 + g.normal(0, .10)) * (.52 if far < .16 or row > rows * .6 else .95); TT.append(A((.42, .42, .5, .85, .85, 1.0, 1.7)) * m)
    print('scales', len(out), 'in', row, 'rows,', 9 * len(out), 'triangles'); return [np.concatenate(v) for v in (V, T, UV, JJ, WW, TT)] + [P[[o[0] for o in out]]]


def cover(P, C, r=.26):
    """How far a point lies among the scales."""
    d = np.concatenate([((p[:, None] - C[None]) ** 2).sum(2).min(1) for p in np.array_split(P.astype(float), max(1, len(P) // 3000))]) ** .5; return sm((r - d) / (r * .6))


def rigs():
    q = dict(sculpt.MEASURES); o = sculpt.BODIES['first']; return shape.skeleton(q), shape.skeleton(dict(q, leg=sculpt.WAS, leg_was=1., hip=(o['hip'], *q['hip'][1:]), shoulder=(o['shoulder'], *q['shoulder'][1:]), arm=(2.4, 3.55), finger=(13.8, 12.2, 10.0, 7.4)))


def bend(z, k, new, old, mid, f=''):
        """The whole net of one level, bent; .tone: how bright the paint has to be against before."""
        z = dict(z); names = sorted({n.split('.')[0] for n in z}); two = ('dragon_body', 'dragon_head'); nb = len(z['dragon_body.P'])          # body and neck are two parts with one skin: what is done to it is done to both at once
        join = lambda v: np.concatenate([z[f'{n}.{v}'] for n in two]); P, F, J, W = join('P').astype(float), np.vstack([z['dragon_body.F'], z['dragon_head.F'] + nb]), join('J'), join('W'); s1 = lean.slim(P, lean.trunk(old.names, J, W), NOW=A(k['now']), KEEL=KEEL, MUSCLE=k['muscle'], RIBS=.8); cap = shoulder(s1, F, old, k['delt']) - s1; J1, W1 = softer(P, F, J, W, old); J1, W1 = softer(P, F, J1, W1, old, 'thigh_L', 1.45, .42, .1); part = dict(dragon_body=slice(0, nb), dragon_head=slice(nb, None)); done = {}
        for n in names:
            P, J, W = z[n + '.P'].astype(float), z[n + '.J'], z[n + '.W']; P1, P2, on = whole(P, z[n + '.F'], J, W, new, old, k, n, mid, *((cap[part[n]], (J1[part[n]], W1[part[n]])) if n in part else ())); done[n] = P1
            if n in part: z[n + '.J'], z[n + '.W'] = J1[part[n]].astype(J.dtype), W1[part[n]].astype(W.dtype)
            t = lean.tone(P, P1, on, NOW=A(k['now']), DARK=.48, WIDE=.30, KEPT=.70); z[n + '.tone'] = t.astype('f4'); z[n + '.P'] = P2.astype(z[n + '.P'].dtype)
            if n == 'dragon_body' and len(P) > 40000:
                s = new.at('seat') * Z; g = lambda Q, dz: (lambda m: (float(Q[m][:, 1].max().round(2)), float(np.ptp(Q[m & (Q[:, 1] > s[1] - .55)][:, 0]).round(2))))((np.abs(Q[:, 2] - s[2] - dz) < .06) & (on > .8)); b = (np.abs(P2[:, 2] - 1.3 * Z) < .1) & (on > .8)
                print(f, 'before, at and behind the seat: top, width of the uppermost half metre; was', [g(P, d) for d in (.4, 0, -.4)], 'now', [g(P2, d) for d in (.4, 0, -.4)], '; breast', np.ptp(P2[b][:, 1]).round(2), 'm deep; shoulders apart', (2 * new.at('wing_arm_L')[0] * Z).round(2), 'm, was', (2 * old.at('wing_arm_L')[0] * Z).round(2))
        return z


if __name__ == '__main__':
    k = KINDS[K]; new, old = rigs(); mid = Middle(old, k); os.makedirs(sys.argv[3], exist_ok=True)
    for f in sorted(os.listdir(sys.argv[2])):
        if not f.startswith('lod') or (len(sys.argv) > 4 and f not in sys.argv[4:]): continue
        z = bend(np.load(f'{sys.argv[2]}/{f}'), k, new, old, mid, f); two = ('dragon_body', 'dragon_head'); nb = len(z['dragon_body.P']); join = lambda v: np.concatenate([z[f'{n}.{v}'] for n in two]); F = np.vstack([z['dragon_body.F'], z['dragon_head.F'] + nb])
        S = scales(join('P').astype(float), F, join('J'), join('W'), np.vstack([z['dragon_body.uv'], np.full_like(z['dragon_head.uv'], np.nan)]), (np.isin(join('J'), [i for i, n in enumerate(old.names) if n.startswith(('pelvis', 'spine', 'ribs', 'belly', 'seat', 'neck', 'throat', 'spike'))]) * share(join('W'))).sum(1), new, k); s = 'dragon_body_scales'; z[s + '.P'], z[s + '.F'], z[s + '.uv'], z[s + '.J'], z[s + '.W'] = S[0].astype('f4'), S[1].astype('i4'), S[2].astype('f4'), S[3], S[4]; z[s + '.tone'] = (S[5] * 1.35).astype('f4')
        for n in two: z[n + '.tone'] = (z[n + '.tone'] * (1 - .34 * cover(z[n + '.P'], S[6]))).astype('f4')
        np.savez(f'{sys.argv[3]}/{f}', **z); print(f, 'done')
