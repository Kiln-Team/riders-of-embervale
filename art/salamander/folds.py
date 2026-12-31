# SPDX-License-Identifier: MIT
"""The folds of the salamander's skin, pressed into the finished net (soften.py asks): each is a line drawn near the skin, which looks for the skin itself, and presses in a sharp furrow with a soft lip on both sides.
Deep in the crook of elbows and knees and round the legs' roots, thin over the joints, rings at the wrists, knuckles and folds on every toe, across throat, nape and belly. Drawn once, on its left side."""
import numpy as np
import shape as S
from rig import curve, unit
from scipy.spatial import cKDTree

V = S.V


def on_hull(z, a):
    H = np.array(S.HULL)
    y, w, u, d = (float(np.interp(-z, -H[:, 0], H[:, k])) for k in range(1, 5))
    s = np.sin(np.radians(a))
    return V(w * np.cos(np.radians(a)), y + (u if s > 0 else d) * s, z)


def ring(at, way, up, r, a0, a1, n=11):
    """Part of a ring round a limb: about `way` at `at`, from a0 to a1 degrees, 0 towards `up`."""
    w = unit(way)
    u = unit(up - w * (up @ w))
    v = np.cross(w, u)
    return np.array([at + r * (np.cos(q) * u + np.sin(q) * v) for q in np.radians(np.linspace(a0, a1, n))])


def round_(z, lean, a0, a1, n=13, high=.78, wave=0.):
    """Round the neck, from a0 to a1 degrees (90 is up): where it really lies, the net says (cast)."""
    t, out = np.linspace(0, 1, n), []
    for k, q in zip(t, np.radians(a0 + (a1 - a0) * t)):
        out.append((V(0, high, z - lean * k * k + .009 * np.sin(7 * k + 31 * z)), V(np.cos(q), np.sin(q), 0)))
    return out


def cast(rays, side):
    """Rays from inside -> the outermost skin each one meets."""
    out = []
    for o, d in rays:
        t = (side - o) @ d
        off = np.linalg.norm(side - o - t[:, None] * d, axis=1) + ((t < .05) | (t > .58)) * 9          # not the hand below it
        near_ = off < max(.012, 1.6 * off.min())
        out.append(side[near_][t[near_].argmax()])
    return np.array(out)


def lines():
    """[(points, metres wide, metres deep, how high its lips are against that)]"""
    out = []
    add = lambda P, wide, deep, lips=.45: out.append((np.asarray(P, float), wide, deep, lips))
    for A, B, C, thick, thin in ((S.SHOULDER, S.ELBOW, S.WRIST, .190, .165), (S.HIP, S.KNEE, S.ANKLE, .190, .165)):
        a, b = unit(B - A), unit(C - B)
        crook, over = unit(b - a), unit(a - b)
        for u, deep, wide, wing in ((-.150, .0040, .015, 74), (-.098, .0062, .017, 96), (-.046, .0085, .019, 110), (.012, .0105, .021, 114), (.066, .0076, .018, 102), (.116, .0046, .015, 80), (.165, .0030, .013, 60)):
            way = unit(a * (1 - (u + .15) / .3) + b * (u + .15) / .3)
            add(ring(B + (a if u < 0 else b) * u, way, crook, thick if u < 0 else thin, -wing, wing), wide, deep, .55)
        for u, deep, wing in ((-.095, .0030, 40), (-.060, .0042, 52), (-.024, .0050, 60), (.014, .0048, 56), (.050, .0036, 46), (.086, .0026, 38)):
            add(ring(B + (a if u < 0 else b) * u, unit(a + b), over, .165, -wing, wing), .0095, deep, .5)
        for u, deep, wide, lean in ((.70, .0026, .010, .10), (.785, .0055, .012, -.10), (.85, .0040, .010, .12), (.915, .0085, .014, -.08), (.975, .0050, .011, .10)):
            add(ring(B + (C - B) * u, unit(C - B + V(0, 0, lean * .4)), V(0, 0, 1.), .112, -165, 165, 21), wide, deep, .5)
    # round the legs' roots, each with a thinner one beside it
    for P, deep, beside in (([V(.250, 1.030, 1.130), V(.410, .930, 1.165), V(.510, .770, 1.150), V(.450, .560, 1.090), V(.290, .440, 1.020)], .014, .050), ([V(.330, 1.040, .590), V(.490, .920, .585), V(.560, .740, .580), V(.515, .540, .605), V(.380, .400, .650)], .016, -.050),
                            ([V(.330, 1.010, -.760), V(.490, .900, -.780), V(.550, .740, -.790), V(.495, .550, -.800), V(.350, .400, -.830)], .015, .050), ([V(.260, 1.010, -1.410), V(.430, .900, -1.425), V(.490, .740, -1.435), V(.430, .560, -1.425), V(.290, .420, -1.390)], .013, -.055)):
        add(P, .024, deep)
        P = np.array(P)
        add(P[:4] + np.outer((1.5, 1.05, .55, .05), V(0, .01, beside)), .015, deep * .42)                 # they run into it, one from above, one from below
        add(P[2:] + np.outer((.05, .6, 1.2), V(0, -.01, -beside * .8)), .013, deep * .34)
    # the nape, behind the glands, and the throat: they pass each other at the neck's sides, no two end at one height
    for z, lean, a0, a1, deep, wide in ((1.350, .07, 82, -24, .0115, .019), (1.285, -.01, 64, 6, .0060, .014), (1.195, .10, 86, -10, .0080, .017), (1.105, -.05, 62, 22, .0045, .013)):
        out.append((round_(z, lean, a0, a1), wide, deep, .45))
    for z, deep, wide, far in ((1.235, .0085, .022, 74), (1.310, .0032, .015, 40), (1.385, .0052, .018, 58), (1.465, .0070, .020, 66), (1.545, .0034, .015, 42), (1.640, .0042, .017, 52), (1.745, .0026, .014, 34), (1.850, .0028, .014, 38), (1.950, .0018, .012, 28)):
        out.append((round_(z, .10, -90, -90 + far), wide, deep, .32))
    # the belly
    for k, z in enumerate((1.02, .90, .78, .66, .53, .42, .30, .20, .08, -.03, -.14, -.27, -.37, -.50, -.60, -.72, -.86, -.98, -1.10, -1.24, -1.36, -1.52, -1.68, -1.86, -2.04, -2.25, -2.48)):
        far = (58, 34, 46, 28)[k % 4]
        add([on_hull(z + .016 * np.sin(1.9 * k + q * .06), -90 + q) for q in np.linspace(0, far, 8)], (.021, .015, .018, .014)[k % 4], (.0056, .0026, .0042, .0022)[k % 4], .30)
    # the smile runs on behind the mouth's corner; under and over the eye
    add([V(.468, .806, 1.650), V(.462, .842, 1.606), V(.448, .880, 1.575), V(.432, .912, 1.560)], .012, .0075, .6)
    o, y, z = S.eye_frame()
    for r, a0, a1, deep in ((1.62, 200, 318, .0034), (1.86, 212, 306, .0024), (1.72, 56, 150, .0032), (1.98, 64, 138, .0022)):
        add([S.EYE + S.BALL * r * (np.cos(q) * z + np.sin(q) * y) - o * .02 for q in np.radians(np.linspace(a0, a1, 11))], .0085, deep, .5)
    for kind in "fr":
        ball = S.HAND if kind == "f" else S.SOLE
        for i in range(5):
            root, pad, e = S.toe(kind, i)
            r = (.043, .046, .048, .046, .044)[i] * 1.11
            x, long = np.cross(V(0, 1., 0), e), np.linalg.norm(pad - root)
            for t, deep, wide in ((-.02, .0034, .0075), (.12, .0026, .0065), (.30, .0044, .0072), (.40, .0036, .0065), (.62, .0040, .0068), (.715, .0056, .0078)):
                add([root + e * long * t + x * r * q + V(0, r * (.92 - .62 * q * q), 0) for q in np.linspace(-1, 1, 7)], wide, deep, .55)
        for back, deep in ((.004, .0036), (-.040, .0048)):                                               # and over the back of the hand
            d = unit(V(*(S.toe(kind, 2)[2])))
            x = np.cross(V(0, 1., 0), d)
            add([ball + d * back + x * q + V(0, .055 - 3.0 * q * q, 0) for q in np.linspace(-.095, .095, 7)], .009, deep, .5)
    return out


def knobs():
    """[(place, radius, height)]: a knuckle on every toe, one where it begins; the elbow's and the knee's own bone."""
    out = [(S.ELBOW + V(.10, .10, -.09), .085, .010), (S.KNEE + V(.09, .11, .09), .090, .010), (S.WRIST + V(.085, .02, -.03), .045, .007), (S.ANKLE + V(.080, .02, .03), .045, .007)]
    for kind in "fr":
        for i in range(5):
            root, pad, e = S.toe(kind, i)
            r = (.043, .046, .048, .046, .044)[i] * 1.11
            out += [(root + (pad - root) * .50 + V(0, r * .80, 0), r * .72, .0058), (root + (pad - root) * .04 + V(0, r * .9, 0), r * .85, .0060)]
    return out


def split(P, F, N, W, near_, most):
    """Edges longer than `most` near the folds are halved, on the skin's own curve; whoever shares one is cut to fit, so the net stays shut."""
    for _ in range(4):
        E = np.sort(np.stack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]], 1).reshape(-1, 2), 1)
        e, inv = np.unique(E, axis=0, return_inverse=True)
        a, b = e.T
        long = np.linalg.norm(P[a] - P[b], axis=1)
        cut = (long > most) & (near_[a] | near_[b])
        if not cut.any():
            break
        new = np.full(len(e), -1)
        new[cut] = len(P) + np.arange(cut.sum())
        a, b = a[cut], b[cut]
        d = P[b] - P[a]
        mid = (P[a] + P[b]) / 2 - ((d * N[a]).sum(1)[:, None] * N[a] - (d * N[b]).sum(1)[:, None] * N[b]) / 8
        n = N[a] + N[b]
        flat = (np.abs(P[a, 0]) < 1e-7) & (np.abs(P[b, 0]) < 1e-7)
        mid[flat, 0] = 0
        P, N, W, near_ = np.vstack([P, mid]), np.vstack([N, n / np.linalg.norm(n, axis=1)[:, None]]), np.vstack([W, (W[a] + W[b]) / 2]), np.concatenate([near_, near_[a] | near_[b]])
        m = new[inv.reshape(-1, 3)]
        has = (m >= 0).sum(1)
        out = [F[has == 0]]
        i = np.flatnonzero(has == 3)
        (x, y, w), (p, q, r) = F[i].T, m[i].T
        out += [np.c_[x, p, r], np.c_[p, y, q], np.c_[r, q, w], np.c_[p, q, r]]
        i = np.flatnonzero(has == 1)
        k = (m[i] >= 0).argmax(1)
        x, y, w = (F[i, (k + j) % 3] for j in range(3))
        p = m[i, k]
        out += [np.c_[x, p, w], np.c_[p, y, w]]
        i = np.flatnonzero(has == 2)
        k = ((m[i] < 0).argmax(1) + 1) % 3                                                              # the two halved edges are x-y and y-w
        x, y, w = (F[i, (k + j) % 3] for j in range(3))
        p, q = m[i, k], m[i, (k + 1) % 3]
        out += [np.c_[p, y, q]]
        s = np.linalg.norm(P[x] - P[q], axis=1) < np.linalg.norm(P[p] - P[w], axis=1)
        out += [np.c_[x, p, q][s], np.c_[x, q, w][s], np.c_[x, p, w][~s], np.c_[p, q, w][~s]]
        F = np.vstack(out).astype(F.dtype)
    return P, F, N, W


def halves(P, N):
    side, n = P * [1, 1, 1], N * [1, 1, 1]
    side[:, 0] = np.abs(side[:, 0])
    n[:, 0] *= np.where(P[:, 0] < 0, -1, 1)
    return side, n


def lay(line, side, left, skin):
    """A line laid on the skin: the longest piece of it that runs on without a jump."""
    L = cast(line, side[left]) if isinstance(line[0], tuple) else np.asarray(line)
    m = max(12, int(np.linalg.norm(np.diff(L, axis=0), axis=1).sum() / .004))
    Q = curve(L, m)
    for _ in range(2):
        i = left[skin.query(Q)[1]]
        Q = side[i]
        for _ in range(8):
            Q[1:-1] = (Q[:-2] + 2 * Q[1:-1] + Q[2:]) / 4
    gap = np.flatnonzero(np.linalg.norm(np.diff(Q, axis=0), axis=1) > .020)
    ends = np.r_[-1, gap, m - 1]
    k = np.diff(ends).argmax()
    part = slice(ends[k] + 1, ends[k + 1] + 1)
    return Q[part], i[part]


def press(P, F, N, W, normals):
    """-> P, F and the weights W, with all of it pressed in, on both sides; the net is made finer where a fold runs."""
    side, _ = halves(P, N)
    left = np.flatnonzero(P[:, 0] > -1e-6)
    skin, every, near_ = cKDTree(side[left]), cKDTree(side), np.zeros(len(P), bool)
    rough = [(lay(l, side, left, skin)[0], wide) for l, wide, _, _ in lines()]
    for Q, wide in rough:
        near_[np.unique(np.concatenate(every.query_ball_point(Q, 3.4 * wide + .03)).astype(int))] = True
    P, F, N, W = split(P, F, N, W, near_, .0085)
    N = normals(P, F)
    side, n = halves(P, N)
    left = np.flatnonzero(P[:, 0] > -1e-6)
    skin, every, high = cKDTree(side[left]), cKDTree(side), np.zeros(len(P))
    rng = np.random.default_rng(5)
    for line, wide, deep, lips in lines():
        Q, i = lay(line, side, left, skin)
        a, b = rng.uniform(0, 6.28, 2)
        if len(Q) < 6:
            continue
        t = np.linspace(0, 1, len(Q))
        open_ = Q[0][0] < .012                                                                          # it goes on on the other side: no end there
        fade = np.sin(np.pi * np.clip(.5 + t * .5 if open_ else t, 0, 1)) ** .8
        fade = fade * (1 + .22 * np.sin(9 * t + a) + .14 * np.sin(23 * t + b))
        at = np.unique(np.concatenate(every.query_ball_point(Q, 3.4 * wide)).astype(int))
        d, k = cKDTree(Q).query(side[at])
        same = np.clip((n[at] * n[i[k]]).sum(1) * 1.6 - .3, 0, 1)                                          # not on what only lies near it
        high[at] += same * deep * fade[k] * (-np.exp(-(d / wide) ** 1.35) + lips * np.exp(-((d - 1.75 * wide) / (.85 * wide)) ** 2))
    for c, r, up in knobs():
        c = side[left[skin.query(c)[1]]]
        d = np.linalg.norm(side - c, axis=1)
        high += up * np.exp(-(d / r) ** 2) * np.clip(n @ n[np.argmin(d)] * 1.4, 0, 1)
    flat = np.abs(P[:, 0]) < 1e-6
    P = P + N * high[:, None]
    P[flat, 0] = 0
    return P, F, W
