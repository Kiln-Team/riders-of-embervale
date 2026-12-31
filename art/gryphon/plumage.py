# SPDX-License-Identifier: MIT
"""The feathers that lie on the gryphon's front half, one by one like tiles on a roof: hackles down the neck, the breast, the shoulders, the cuffs behind the elbows, its feathered ears; and the long hair it has
from the lion: the tail's tuft and the backs of the thighs. Each is a card that follows the skin it grows on, takes that skin's joints, and lies a little over the next.

    parts = plumage.build(c, P, N, F, W, level=0)        c: shape.body(); P, N, F, W: its skin -> [dict(P, F, UV, W, kind)]"""
import numpy as np

from shape import EYE, MOUTH, TAIL, V, unit

# where feathers point: (place, way), left side
WAYS = [((0, 2.505, 1.54), (0, .12, -1)), ((.055, 2.485, 1.555), (.22, .10, -1)), ((.085, 2.445, 1.535), (.30, .05, -1)), ((.120, 2.515, 1.450), (.16, -.04, -1)), ((.145, 2.510, 1.330), (.10, -.10, -1)), ((.120, 2.405, 1.455), (.10, -.22, -1)), ((.150, 2.455, 1.385), (.06, -.12, -1)),
        ((.085, 2.325, 1.510), (.10, -.50, -.85)), ((.120, 2.330, 1.400), (.06, -.60, -.80)), ((0, 2.285, 1.520), (0, -.30, -1)), ((0, 2.262, 1.430), (0, -.75, -.66)),
        ((0, 2.56, 1.32), (0, .02, -1)), ((0, 2.47, 1.08), (0, -.75, -.65)), ((.15, 2.40, 1.30), (.08, -.45, -.90)), ((.14, 2.36, 1.20), (.05, -.80, -.55)), ((0, 2.20, 1.38), (0, -1, -.15)),
        ((.23, 2.02, 1.10), (.10, -1, -.22)), ((0, 1.92, 1.40), (0, -1, .10)), ((0, 1.98, .82), (0, -.85, -.55)), ((0, 1.55, 1.30), (0, -1, -.02)), ((0, 1.16, 1.18), (0, -.80, -.60)), ((0, .90, .70), (0, -.10, -1)),
        ((0, 1.90, .52), (0, -.15, -1)), ((.33, 1.60, .75), (.10, -.90, -.45)), ((.39, 1.30, .84), (.02, -1, -.22)), ((.20, 1.30, 1.18), (.06, -1, -.25)), ((.39, 1.35, .40), (0, -.50, -.86)), ((.30, 1.02, .36), (0, -.25, -.95)),
        ((.42, 1.00, .60), (.03, -1, -.12)), ((.36, .80, .62), (0, -1, .02)), ((0, 1.70, .20), (0, 0, -1)), ((.30, 1.66, .30), (.05, -.25, -1)), ((.12, 1.70, -.04), (.22, .02, -1)), ((.26, 1.72, -.06), (.30, -.10, -1))]
#         where                 long  half wide  pointed (1 lancet, 0 round)  loose (2: it may stand off 9 cm)
SIZES = [((0, 2.50, 1.550), .021, .0056, .7, 0), ((.055, 2.48, 1.555), .021, .0056, .7, 0), ((.085, 2.445, 1.535), .020, .0052, .8, 0), ((.105, 2.40, 1.480), .023, .0062, .7, 0), ((.075, 2.33, 1.545), .021, .0058, .7, 0), ((0, 2.29, 1.535), .026, .0070, .8, .1),
         ((.120, 2.515, 1.450), .034, .0080, .8, .1), ((.150, 2.505, 1.340), .055, .0130, .8, .2), ((.155, 2.455, 1.380), .040, .0105, .8, .1), ((.130, 2.375, 1.400), .050, .0135, .8, .15), ((.085, 2.310, 1.440), .055, .0145, .9, .2),
         ((0, 2.525, 1.450), .038, .0095, .7, .1), ((0, 2.550, 1.340), .068, .0170, .8, .3), ((0, 2.262, 1.420), .080, .0190, .9, .4),
         ((.15, 2.41, 1.27), .095, .0240, .9, .5), ((0, 2.46, 1.10), .200, .036, 1., 2.0), ((.17, 2.25, 1.16), .195, .036, 1., 1.4), ((0, 2.18, 1.40), .150, .030, 1., 1.2), ((.13, 2.18, 1.34), .175, .032, 1., 1.3),
         ((.24, 1.98, 1.08), .270, .046, 1., 1.9), ((0, 1.96, 1.42), .245, .039, 1., 2.0), ((.15, 1.90, 1.34), .260, .042, 1., 1.9), ((0, 1.98, .80), .260, .048, 1., 1.9), ((0, 1.60, 1.34), .270, .046, 1., 2.0), ((.22, 1.60, 1.18), .260, .050, 1., 1.7), ((.33, 1.80, .92), .270, .054, 1., 1.8), ((.25, 1.40, 1.10), .220, .056, .9, .8), ((0, 1.24, 1.22), .230, .052, .95, 1.4), ((0, 1.06, 1.06), .180, .056, .8, .6),
         ((.34, 1.58, .72), .185, .070, .7, .5), ((.39, 1.25, .80), .190, .066, .75, .6), ((0, 1.86, .52), .160, .066, .5, .4), ((.39, 1.35, .38), .130, .058, .5, .3), ((0, .90, .70), .130, .054, .6, .3), ((.42, 1.02, .58), .215, .044, 1., 1.2),
         ((.36, .84, .60), .175, .036, 1., 1.0), ((0, 1.70, .25), .100, .050, .5, .2), ((.30, 1.0, .34), .110, .052, .5, .2), ((.14, 1.70, -.02), .210, .086, .55, .3), ((.27, 1.70, -.06), .240, .092, .5, .3)]
SMALL = .072                                                            # below this length a feather is a flat slip (rows, below)


def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mixed(X, at, val, near=.16):
    """Values that stand at some places, spread over all others; sides alike."""
    X = np.c_[np.abs(X[:, 0]), X[:, 1:]]
    d = ((X[:, None] - at[None]) ** 2).sum(2)
    w = 1 / (d + near * near * .15) ** 2.2
    return (w @ val) / w.sum(1, keepdims=True)


def ways(X, N):
    d = mixed(X, np.array([a for a, _ in WAYS], float), np.array([unit(w) for _, w in WAYS]), .10)
    d[:, 0] *= np.sign(X[:, 0])
    r = X - EYE * np.c_[np.sign(X[:, 0]), np.ones((len(X), 2))]                                         # they part round the eye
    far = np.linalg.norm(r, axis=1, keepdims=True)
    r = r / np.maximum(far, 1e-6)
    d += r * (np.maximum(.25 - (d * r).sum(1, keepdims=True), 0) * (1 - step(far, .044, .085)))
    d -= N * (d * N).sum(1, keepdims=True)
    return d / np.linalg.norm(d, axis=1, keepdims=True)


def seam(y):
    """How far back the feathers of the flank reach."""
    return np.interp(y, [.85, 1.1, 1.38, 1.56, 1.66, 1.9], [.36, .25, .16, -.06, -.26, -.26])


def bald(X):
    """The places of the face where nothing grows, as metres inside their edge: the yellow skin over the bill, the corner of the mouth, the lids, the line of the mouth."""
    X = np.c_[np.abs(X[:, 0]), X[:, 1:]]

    def far(P):
        best = np.full(len(X), 9.)
        for a, b in zip(P, P[1:]):
            a, b = np.array(a, float), np.array(b, float)
            t = np.clip(((X - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
            best = np.minimum(best, np.linalg.norm(X - a - t[:, None] * (b - a), axis=1))
        return best
    cere = np.maximum(.072 - far([(0, 2.436, 1.618), (0, 2.430, 1.70)]), .070 - far([(0, 2.350, 1.618), (0, 2.330, 1.70)]))
    return cere, .0140 - far(MOUTH), .0400 - np.linalg.norm(X - EYE, axis=1), .0060 - far(MOUTH)


def grows(X):
    """1 where feathers grow: from the bill and the lids to behind the shoulders, and down to the elbow's cuff."""
    x, y, z = np.abs(X[:, 0]), X[:, 1], X[:, 2]
    arm = (y < 1.02) & (x > .13)
    return (z > seam(y)) & (np.max(bald(X)[:3], 0) < .001) & ~((y > 2.585) & (x > .07)) & (y > np.where(arm, .60, .78))


class Skin:
    """The nearest corner of the skin, for many places at once."""

    def __init__(self, P, N):
        self.P, self.N, self.n = P.astype("f4"), N, (P.astype("f4") ** 2).sum(1)

    def near(self, X, at=2500):
        out = []
        for i in range(0, len(X), at):
            x = X[i:i + at].astype("f4")
            out.append((self.n[None] - 2 * x @ self.P.T).argmin(1))
        return np.concatenate(out)


def seeds(P, F, N, rnd, close):
    """Places for feathers, as close as their size asks, no two alike."""
    keep = F[grows(P[F].mean(1))]
    a = np.linalg.norm(np.cross(P[keep[:, 1]] - P[keep[:, 0]], P[keep[:, 2]] - P[keep[:, 0]]), axis=1)
    size = lambda X: mixed(X, np.array([s[0] for s in SIZES], float), np.array([s[1:] for s in SIZES], float), .08)  # noqa: E731
    Q = size(P[keep].mean(1))
    a = a / (Q[:, 0] * Q[:, 1])                                                                         # many tries where they are small
    n = int(90000 / close ** 2)                                                                         # enough that no place stays bare
    f = keep[rnd.choice(len(keep), n, p=a / a.sum())]
    b = rnd.random((n, 2))
    b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
    b = np.c_[1 - b.sum(1), b]
    X, M = np.einsum("nk,nkd->nd", b, P[f]), np.einsum("nk,nkd->nd", b, N[f])
    M /= np.linalg.norm(M, axis=1, keepdims=True)
    edge = X[:, 2] - seam(X[:, 1])                                                                      # towards the lion they grow smaller and stand apart, and end without a line
    ok = rnd.random(n) < step(edge, -.02, .22) ** 1.3 + .02
    X, M = X[ok], M[ok]
    half = X[:, 0] > -.004                                                                              # one side, then the other alike: the eye counts the breast's rows
    X, M = X[half], M[half]
    D, S = ways(X, M), size(X)
    S[:, :2] *= (.55 + .45 * step(X[:, 2] - seam(X[:, 1]), 0, .30))[:, None]
    A = np.cross(M, D)
    got = np.zeros((9000, 3))
    m, take = 0, []
    for i in range(len(X)):
        d = got[:m] - X[i]
        u, v = d @ D[i] / (S[i, 0] * .39 * close), d @ A[i] / (S[i, 1] * .78 * close)
        o = d @ M[i] / min(.06, S[i, 0])                                                                              # one on the other side of the leg is no neighbour
        if m == 0 or (u * u + v * v + o * o).min() > 1:
            got[m] = X[i]
            m += 1
            take.append(i)
    return X[take], M[take], D[take], S[take]


def outline(s, point):
    """Half its width at s along it, 0 to 1."""
    lance = np.sin(np.pi * np.clip(s, 0, 1) ** .62) ** .85 * (1 - .25 * s)
    round_ = np.minimum(1, (s / .22) ** .6) * np.sqrt(np.clip(1 - np.clip((s - .55) / .45, 0, 1) ** 2.2, 0, 1))
    return lance * point + round_ * (1 - point)


ROWS = [np.array([0, .22, .52, .80, 1.]), np.array([0, .32, .72, 1.]), np.array([0, .45, 1.]), np.array([0, 1.])]
POINTS = (1., .72, .45)                                                 # the outlines in the picture (atlas.py): lancet, between, round
FILL = .46                                                             # half a feather's width there, of its cell's
_env = {}


def envelope(s, point):
    """Half widths of the card at its rows, so that the painted outline lies within its straight edges."""
    key = (len(s), point)
    if key not in _env:
        f = np.linspace(0, 1, 201)
        want, at = outline(f, point), outline(s, point)
        k = np.clip(np.searchsorted(s, f, "right") - 1, 0, len(s) - 2)
        w = (f - s[k]) / (s[k + 1] - s[k])
        for _ in range(60):
            d = np.maximum(want - (at[k] * (1 - w) + at[k + 1] * w), 0)
            up = np.zeros(len(s))
            np.maximum.at(up, k, d * (1 - w)), np.maximum.at(up, k + 1, d * w)
            at = at + up
        _env[key] = np.minimum(at + .05, 1.06)
    return _env[key]


def drawn(s, point):
    """-> which outline of the picture, the card's half widths [n, rows] (1 = the feather's own)."""
    kind = np.abs(np.asarray(point, float)[:, None] - np.array(POINTS)).argmin(1)
    return kind, np.stack([envelope(s, p) for p in POINTS])[kind]


def cards(skin, W, X, N, D, S, rnd, level, wide=1., tip=.45, flat=False, rows=None):
    """The feathers rooted at X. tip: how much their end goes with the skin it lies on. -> P, F, UV (across and along one feather), W, N, own (its root, a random number, its outline, what it is: 0 small feather, 1 mantle, 2 ear, 3 hair, 4 the ear's inside, 5 the ear's edge). flat: slips without a ridge"""
    s = np.array([0, .45, 1.]) if flat else ROWS[level] if rows is None else rows
    n, k = len(X), len(s)
    turn = rnd.normal(0, 5, n) * np.pi / 180
    A = np.cross(N, D)
    D = D * np.cos(turn)[:, None] + A * np.sin(turn)[:, None]
    A = np.cross(N, D)
    more = np.where(S[:, 3] > .7, rnd.choice([.66, .92, 1.08, 1.42], n), rnd.uniform(.86, 1.16, n))              # a ruff has short and long ones mixed
    L, w = S[:, 0] * more * rnd.uniform(.94, 1.06, n), S[:, 1] * more ** .4 * rnd.uniform(.9, 1.1, n) * wide
    loose = S[:, 3] * rnd.random(n) ** 1.25
    line, up, own = np.zeros((n, k, 3)), np.zeros((n, k, 3)), np.zeros((n, k), int)
    at, way = X.copy(), D.copy()
    for j in range(k):                                                                              # walks over the skin, step by step
        if j:
            at = at + way * ((s[j] - s[j - 1]) * L)[:, None]
        q = skin.near(at)
        m = skin.N[q]
        over = ((skin.P[q] - at) * m).sum(1)
        at = at + m * over[:, None]
        way = way - m * (way * m).sum(1, keepdims=True)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        line[:, j], up[:, j], own[:, j] = at, m, q
    up = up / np.linalg.norm(up, axis=2, keepdims=True)
    small = np.minimum(L / .10, 1)[:, None]
    high = -.004 * small - .0008 + .019 * small * s[None] ** .8 * (.6 + .4 * L / .2)[:, None] + .0030 * (1 - small) * s[None] + (loose * .046)[:, None] * s[None] ** 1.5 + rnd.uniform(0, .004, n)[:, None] * small * np.ones(k)
    calm = .60 * step(X[:, 1], 2.44, 2.51) if flat else .55 * step(X[:, 1], 2.12, 2.36)
    high = np.where(high > 0, high * (1 - calm)[:, None], high)                                         # on the head they lie close: seen from the saddle their ends stood up as a black rim
    high += (.012 * np.exp(-(((X - [0, 2.02, .77]) / [.24, .10, .11]) ** 2).sum(1)))[:, None] * (.35 + .65 * np.minimum(s / .3, 1))            # the hollow at the root of the neck: the game's coarser skin lies over the sculpture there and swallowed them
    if flat:                                                                                            # their roots go in, or one sees where a card begins
        high[:, 0] -= .0012
    mid = line + up * high[..., None]
    across = np.cross(up, np.gradient(line, axis=1))
    across /= np.linalg.norm(across, axis=2, keepdims=True)
    kind, e = drawn(s, S[:, 2])
    h = e * w[:, None]
    P = [mid + across * (h * 1.)[..., None] - up * (.22 * h)[..., None], mid + up * (.05 * h)[..., None], mid - across * (h * 1.)[..., None] - up * (.22 * h)[..., None]]              # [n, k, 3 across, 3]
    sides = np.array([-1, 1.]) if flat else np.array([-1, 0, 1.])
    c = len(sides)
    P = np.stack([P[0], P[2]] if flat else P, 2)
    F = []
    for j in range(k - 1):
        for a in range(c - 1):
            i = j * c + a
            F += [(i, i + 1, i + c + 1), (i, i + c + 1, i + c)]
    F = np.array(F)
    F = (F[None] + (np.arange(n) * k * c)[:, None, None]).reshape(-1, 3)
    P = P.reshape(-1, 3)
    f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    if (f * np.repeat(N, len(F) // n, 0)).sum() < 0:
        F = F[:, ::-1]
    f = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1)
    F = F[f > 1e-9]
    uv = np.stack([.5 + FILL * sides[None, None] * e[..., None], np.broadcast_to(s[None, :, None], (n, k, c))], -1).reshape(-1, 2)
    of = np.repeat(np.c_[X, rnd.random(n), kind, 0 * kind], k * c, 0)
    # it goes with the skin at its root, towards the tip half with the skin it lies on
    t = (tip * s)[None, :, None]
    w = W[own[:, :1]] * (1 - t) + W[own] * t
    return P, F, uv, np.repeat(w.reshape(n * k, -1), c, 0), np.repeat(up.reshape(-1, 3), c, 0), of


# the cloak: short feathers in close rows from under the saddle over the back and the root of the wing. Degrees round the trunk from straight up, how far back it is closed (z), over how much more it thins out into the fur
CLOAK = [(0, -.34, .46), (18, -.32, .44), (40, -.22, .32), (60, -.12, .18), (80, -.02, .10), (105, .06, .06)]
FIRST, STEP, BESIDE = .11, .037, .043                                                                 # where its first row lies (under the seat), from row to row, from feather to feather
AXIS, TURN, DEEP_Z = 1.42, (-12, 118), (-.70, .45)                                                    # the trunk's middle; degrees from straight up they go round; how far the hull reaches


class Hull:
    """How far out the animal reaches with its wing closed, round the trunk's middle: for each turn (degrees from straight up, to its left) and length."""

    def __init__(self, tris):
        T = np.concatenate([t.reshape(-1, 3, 3) for t in tris])
        T = T[(T[:, :, 2].max(1) > DEEP_Z[0]) & (T[:, :, 2].min(1) < DEEP_Z[1]) & (T[:, :, 0].max(1) > -.05)]
        g = np.array([(a, b, 7 - a - b) for a in range(8) for b in range(8 - a)]) / 7
        X = np.einsum("gk,tkd->tgd", g, T).reshape(-1, 3)
        a, r = np.degrees(np.arctan2(X[:, 0], X[:, 1] - AXIS)), np.hypot(X[:, 0], X[:, 1] - AXIS)
        self.a, self.z = np.arange(TURN[0], TURN[1] + 1, 3.), np.arange(DEEP_Z[0], DEEP_Z[1] + .001, .02)
        R = np.zeros((len(self.a), len(self.z)))
        i, k = np.round((a - self.a[0]) / 3).astype(int), np.round((X[:, 2] - self.z[0]) / .02).astype(int)
        ok = (i >= 0) & (i < R.shape[0]) & (k >= 0) & (k < R.shape[1])
        np.maximum.at(R, (i[ok], k[ok]), r[ok])
        for _ in range(6):                                                                              # a roof over it: hollows are closed, humps stay
            Q = np.pad(R, 1, mode="edge")
            R = np.maximum(R, sum(np.roll(np.roll(Q, x, 0), y, 1)[1:-1, 1:-1] for x in (-1, 0, 1) for y in (-1, 0, 1)) / 9)
        self.R = R

    def at(self, a, z):
        i, k = np.clip((a - self.a[0]) / 3, 0, len(self.a) - 1.001), np.clip((z - self.z[0]) / .02, 0, len(self.z) - 1.001)
        p, q = i.astype(int), k.astype(int)
        u, v = i - p, k - q
        R = self.R
        return (R[p, q] * (1 - u) + R[p + 1, q] * u) * (1 - v) + (R[p, q + 1] * (1 - u) + R[p + 1, q + 1] * u) * v


def cloak(c, P, F, N, W, rnd, level):
    """Left side and the middle. They lie on the back and go with it: laid over the wing they were torn as soon as it opened. In the wing's own picture (gquill), so they are the same feathers as on its shoulder."""
    import gfeathers as G
    hull, body = Hull([P[F]]), Skin(P, N)
    far, wide = [1, 1.5, 2.3, 3.4][level], [1, 1.3, 1.8, 2.4][level]
    m = [(5, 3), (4, 3), (3, 2), (2, 2)][level]
    edge = np.array(CLOAK, float)
    roots, z0, row = [], FIRST, 0
    while z0 > -.82:
        t = np.interp(z0, [-.80, -.30], [.62, 1])                                                        # behind they stand closer, for they are smaller
        a = (.5 if row % 2 else 0.) * BESIDE * far
        while np.degrees(a / .42) < edge[-1, 0]:
            d = np.degrees(a / .42)
            full, thin = np.interp(d, edge[:, 0], edge[:, 1]), np.interp(d, edge[:, 0], edge[:, 2])
            fade = np.clip((full - z0) / thin, 0, 1)
            if rnd.random() > fade ** .8 and (level < 2 or fade < .5):                               # from afar the last ones would be flakes on the fur
                roots.append((max(d + rnd.normal(0, 1.2) * (d > 0), 0) if d else 0., z0 + rnd.uniform(-.014, .014), fade, d == 0))
            a += BESIDE * far * t
        z0 -= STEP * far * t
        row += 1
    mid, side = [], []
    for d, z0, fade, middle in roots:
        kind, v = "C" if fade < .35 else "L", int(rnd.integers(0, 2))
        l = .168 * (1 - .66 * fade) * np.interp(d, [0, 30, 70, 105], [.92, 1, 1, .8]) * rnd.uniform(.88, 1.12) * [1, 1.15, 1.5, 2.][level]
        w = .088 * (1 - .58 * fade) * rnd.uniform(.9, 1.1) * wide
        s = G.rows(kind, m[0])
        T = G.cols(kind, s, m[1])
        lean = rnd.normal(0, 7) + np.interp(d, [0, 30, 90], [0, 10, -6])                                 # degrees to the side
        lift, roll = rnd.uniform(.006, .015) * (1 - .60 * fade), rnd.normal(0, .06)
        x = T * w
        z = z0 - l * s[:, None] * np.cos(np.radians(lean)) + 0 * x
        a = d + np.degrees((l * s[:, None] * np.sin(np.radians(lean)) + x) / .42)
        X = np.stack([np.sin(np.radians(a)) * hull.at(a, z), AXIS + np.cos(np.radians(a)) * hull.at(a, z), z], -1)
        q = body.near(X.reshape(-1, 3)).reshape(X.shape[:2])
        n = body.N[q]
        X = X - n * ((X - body.P[q]) * n).sum(-1, keepdims=True)
        s_ = s[:, None] + 0 * x
        up = -.006 * (1 - np.minimum(s_ / .2, 1)) + .002 + lift * s_ ** 1.4 + roll * x - .16 * np.abs(x)
        X = (X + n * up[..., None]).reshape(-1, 3)
        w_ = W[q].mean(1).repeat(len(T[0]), 0)
        t = np.repeat(s, len(T[0]))
        n = n.reshape(-1, 3)
        I = G.oriented(X, G.grid(*T.shape), n.mean(0))
        N_ = unit(.50 * G.normals(X, I) + .50 * n)
        (mid if middle else side).append((X, I, G.quill.uv(kind, v, s_, T).reshape(-1, 2), w_, N_, np.stack([t, np.full(len(X), rnd.random()), np.full(len(X), fade), np.full(len(X), d), 0 * t, 0 * t + 1], 1)))
    left = joined(side)
    return joined([left, mirrored(c, left)[:5] + (left[5],), *([joined(mid)] if mid else [])])


def swinging(c, P, W):
    """What the loose parts of the plumage take over from the body's joints."""
    r = c.rig
    out = W.copy()
    for joint, mid, far, most in (("bib", (0, 1.36, 1.26), (.30, .46, .30), .55), ("hackle", (.20, 1.90, .98), (.22, .34, .30), .45), ("cuff", (.38, .90, .55), (.16, .30, .20), .60)):
        for side in ((0,) if joint == "bib" else (1, -1)):
            m = np.array(mid) * ([side, 1, 1] if side else [0, 1, 1])
            d = np.sqrt((((P - m) / far) ** 2).sum(1))
            g = most * (1 - step(d, .3, 1.))
            j = r.i(joint + {0: "", 1: "_L", -1: "_R"}[side])
            out *= (1 - g)[:, None]
            out[:, j] += g
    return out


def ears(c, rnd, level):
    """Two broad pointed ears of feathers that lie over each other like shingles: the outside, the edges that stick out, the warm inside, and long ones that make the point."""
    r = c.rig
    a, b, t = r.at("ear_L"), r.at("ear_tip_L"), r.tip[r.i("ear_tip_L")]
    a, b, t = a - unit(b - a) * .040, a + (b - a) * .80, a + (b - a) * .80 + (t - b) * .72
    ax, long = unit(t - a), np.linalg.norm(t - a)
    side = unit(np.cross(ax, V(.80, .42, .55)))
    face = np.cross(side, ax)
    half = lambda q: np.interp(q, [0, .12, .32, .55, .78, 1], [.042, .056, .060, .047, .025, .003])  # noqa: E731
    bow = lambda q: a + (b - a) * min(q * long / np.linalg.norm(b - a), 1) + (t - b) * max(q * long - np.linalg.norm(b - a), 0) / np.linalg.norm(t - b)  # noqa: E731
    s, out = ROWS[min(level + 1, 2)] if level else ROWS[0], []
    #    place along, across (-1..1), way to the side, length, half width, height over the blade, what
    L = []
    for i, q in enumerate(np.linspace(.02, .72, [8, 4, 3, 2][level])):                                 # outside
        m = max(1, round([6, 3, 2, 1][level] * half(q) / .060))
        L += [(q, u, .30 * u, .128, .030 * [.76, 1.5, 2, 3][level], -.011 - .0035 * i * [.72, 1, 1, 1][level], 2) for u in (np.linspace(-.72, .72, m) if m > 1 else [0.])]
    for i, q in enumerate(np.linspace(.08, .64, [7, 3, 1, 0][level])):                                 # inside
        m = max(1, round([5, 2, 1, 1][level] * half(q) / .060))
        L += [(q, u, .12 * u, .112, .026 * [.76, 1.6, 2.6, 3][level], .007 + .0025 * i * [.70, 1, 1, 1][level], 4) for u in (np.linspace(-.55, .55, m) if m > 1 else [0.])]
    for sg in (-1, 1):                                                                                  # edges: those behind stand off more
        L += [(q, sg * .92, sg * (.42 if sg < 0 else .24) * (1 - 1.35 * q), .135 - .03 * q, .021 * [.80, 1.4, 2.2, 3][level], -.004, 5) for q in np.linspace(.06, .76, [9, 4, 2, 0][level])]
    L += [(.56, u, -.06 * u, .215, .022 * [.85, 1.3, 1.6, 2][level], -.012, 5) for u in ((-.6, .6) if level < 2 else ())] + [(.62, 0, 0, .310, .023 * [.90, 1.2, 1.5, 2][level], -.016, 5)]
    for q, u, lean, ln, w, over, what in L:
        ln, lean = ln * (1 - .50 * q) * rnd.uniform(.92, 1.12), lean + rnd.normal(0, .06)
        out_ = face * np.sign(over)
        root = bow(q) + side * u * half(q) * (.80 if what != 4 else .75) + face * over + face * (.10 * u * u * half(q))                      # hollow to the front
        d = unit(ax + side * lean)
        line = root + d * (s * ln)[:, None] + out_ * (.006 * s)[:, None] - side * (lean * .10 * ln * s ** 2)[:, None]
        e = envelope(s, POINTS[1] if what != 5 else 1.)
        h = e * w
        x = unit(np.cross(d, out_))
        P = np.stack([line + x * h[:, None] - out_ * (.20 * h)[:, None], line + out_ * (.05 * h)[:, None], line - x * h[:, None] - out_ * (.20 * h)[:, None]], 1).reshape(-1, 3)
        F = np.array([k for j in range(len(s) - 1) for z in (0, 1) for k in ((j * 3 + z, j * 3 + z + 1, j * 3 + z + 4), (j * 3 + z, j * 3 + z + 4, j * 3 + z + 3))])
        f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        F = F if f.sum(0) @ out_ > 0 else F[:, ::-1]
        W = np.zeros((len(P), len(r.names)))
        k = np.repeat(step(q + s * ln / long, .30, .80), 3)
        W[:, r.i("ear_L")], W[:, r.i("ear_tip_L")] = 1 - k, k
        uv = np.stack([.5 + FILL * np.tile([-1, 0, 1.], len(s)) * np.repeat(e, 3), np.repeat(s, 3)], 1)
        out.append((P, F, uv, W, np.broadcast_to(unit(out_ + side * u * .35), P.shape), np.tile([*root, rnd.random(), 1 if what != 5 else 0, what], (len(P), 1))))
    return joined(out)


def joined(parts):
    at = np.cumsum([0] + [len(q[0]) for q in parts])
    return np.vstack([q[0] for q in parts]), np.vstack([q[1] + a for q, a in zip(parts, at)]), *(np.vstack([q[k] for q in parts]) for k in range(2, 6))


def brow(c, skin, W, rnd, level):
    """The hard look: two rows of short stiff feathers that hang over the eye from the bill back to the temple."""
    out = []
    for lift, dy, ln, w in ((.004, -.004, .046, .0100), (.009, .006, .056, .0120)):
        P = np.array([(.066, 2.451 + dy, 1.580), (.112, 2.458 + dy, 1.538), (.172, 2.474 + dy, 1.480), (.191, 2.494 + dy, 1.420), (.188, 2.512 + dy, 1.350)])
        n = [13, 8][level]
        t = np.linspace(0, 4, n)
        X = np.stack([np.interp(t, np.arange(5), P[:, k]) for k in range(3)], 1)
        T = unit(np.gradient(X, axis=0))
        q = skin.near(X)
        m = skin.N[q]
        X = X + m * (((skin.P[q] - X) * m).sum(1, keepdims=True) - .002)
        d = unit(T + np.array([.50, -.36, 0]) * np.interp(t, [0, 2.4, 4], [1, 1, .25])[:, None] + rnd.normal(0, .05, (n, 3)))
        up = unit(np.cross(d, np.cross(np.array([.25, 1., .1]), d)))
        s = np.array([0, .45, 1.])
        long = ln * np.interp(t, [0, 1, 4], [.60, .9, 1.1]) * rnd.uniform(.9, 1.1, n)
        line = X[:, None] + d[:, None] * (long[:, None] * s)[..., None] + up[:, None] * (np.interp(t, [0, 2.4, 4], [1, 1, .1])[:, None] * lift * np.sin(np.pi * .6 * s))[..., None]
        a = np.cross(up, d)
        h = envelope(s, .72) * w * (1, 1.5)[level]
        Q = np.stack([line - a[:, None] * h[None, :, None], line + a[:, None] * h[None, :, None]], 2).reshape(-1, 3)
        F = (np.array([(0, 1, 3), (0, 3, 2), (2, 3, 5), (2, 5, 4)])[None] + 6 * np.arange(n)[:, None, None]).reshape(-1, 3)
        uv = np.stack([.5 + FILL * np.tile([-1, 1.], 3 * n) * np.tile(np.repeat(envelope(s, .72), 2), n), np.tile(np.repeat(s, 2), n)], 1)
        out.append((Q, F, uv, np.repeat(W[q], 6, 0), np.repeat(up, 6, 0), np.repeat(np.c_[X + [0, .012, 0], rnd.random(n), np.ones(n), np.zeros(n)], 6, 0)))
    return joined(out)


def hackles(skin, W, rnd, level):
    """The longest feathers: from the nape and the sides of the neck they hang over the shoulders, each a little off the next, and break the outline."""
    n = [34, 18, 7, 0][level]
    if not n:
        return None
    t = (np.arange(n) + rnd.random(n)) / n
    line = np.array([(.06, 2.44, 1.00), (.17, 2.28, .98), (.25, 2.10, .97), (.33, 1.92, .93), (.37, 1.76, .88)])
    X = np.stack([np.interp(t * 4, np.arange(5), line[:, k]) for k in range(3)], 1) + rnd.normal(0, .035, (n, 3)) * [.4, 1, 1.4]
    q = skin.near(X)
    X, M = skin.P[q].astype(float), skin.N[q]
    D = np.stack([.30 + .15 * t, -1 + .1 * rnd.normal(size=n), -.42 - .25 * rnd.random(n)], 1)
    D = unit(D - M * (D * M).sum(1, keepdims=True))
    S = np.stack([rnd.uniform(.25, .34, n), rnd.uniform(.036, .046, n), np.ones(n), np.full(n, 2.6)], 1)
    return cards(skin, W, X, M, D, S, rnd, level, [1, 1.3, 1.8, 2][level], .35)


def mirrored(c, q):
    P, F, uv, W, N, own = q
    return P * [-1, 1, 1], F[:, ::-1], uv, c.right(W), N * [-1, 1, 1], own * [-1, 1, 1, 1, 1, 1]


def tuft(c, rnd, level):
    """The tail's end: a full soft brush with a little curl. Its locks lie on one long shape that swells and ends in a point, are short and close where it begins, and are lit like one round thing."""
    r = c.rig
    J = [r.i(k) for k in TAIL[7:]]
    P = np.array([r.at(k) for k in TAIL[7:]] + [r.tip[J[-1]]])
    t = unit(P[-1] - P[-2])
    up = np.cross(V(1, 0, 0), t)
    up = up * np.sign(up[1] + 1e-9)
    more = np.linspace(0, 1, 9)[1:, None]
    axis = np.vstack([P, P[-1] + t * .36 * more - up * .19 * more ** 2.2])                                # the hair goes on beyond the last joint
    far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(axis, axis=0), axis=1))]
    end = far[len(P) - 1]
    full = lambda v: .310 * np.sin(np.pi * np.clip(v / far[-1], 0, 1) ** 1.25) ** .8 + .010 + .020 * np.clip(v / far[-1], 0, 1) ** 2  # noqa: E731
    n = [340, 120, 32, 13][level]
    s = [np.linspace(0, 1, 7), np.linspace(0, 1, 5), np.linspace(0, 1, 3), np.linspace(0, 1, 2)][level]
    out, one = [], np.eye(len(r.names))
    core = lambda v: full(v) * np.interp(v / far[-1], [0, .08, .60, .80, .92], [1., .92, .90, .74, .0])  # noqa: E731
    # a closed body under the locks, in the shade of them, or one sees through the brush
    m, k = [(10, 10), (7, 7), (4, 4), (3, 3)][level]
    v = np.linspace(.05 * end, far[-1] * .91, m)
    q = np.stack([np.interp(v, far, axis[:, i]) for i in range(3)], 1)
    T = unit(np.gradient(q, axis=0))
    U = unit(up - T * (T @ up)[:, None])
    a = np.arange(k + 1) / k * 2 * np.pi
    side = U[:, None] * np.cos(a)[None, :, None] + np.array([1., 0, 0]) * np.sin(a)[None, :, None]
    X = q[:, None] + side * (core(v) * [1, 1, 1.15, 1.3][level])[:, None, None]
    F = np.array([f for i in range(m - 1) for j in range(k) for f in ((i * (k + 1) + j, i * (k + 1) + j + 1, (i + 1) * (k + 1) + j + 1), (i * (k + 1) + j, (i + 1) * (k + 1) + j + 1, (i + 1) * (k + 1) + j))])
    f = np.cross(X.reshape(-1, 3)[F[:, 1]] - X.reshape(-1, 3)[F[:, 0]], X.reshape(-1, 3)[F[:, 2]] - X.reshape(-1, 3)[F[:, 0]])
    F = F if (f * side.reshape(-1, 3)[F[:, 0]]).sum() > 0 else F[:, ::-1]
    j = np.clip(np.searchsorted(far[:len(P)], v, "right") - 1, 0, len(J) - 1)
    W = np.repeat(np.stack([one[J[i]] for i in j]) * .7 + np.stack([one[J[min(i + 1, len(J) - 1)]] for i in j]) * .3, k + 1, 0)
    uv = np.stack([np.tile(.36 + .28 * np.abs(np.linspace(-1, 1, k + 1)), m), np.repeat(np.linspace(.12, .42, m), k + 1)], 1)
    own = np.c_[np.repeat(q, k + 1, 0), np.tile([.15, .55, 3], (m * (k + 1), 1))]
    out.append((X.reshape(-1, 3), F, uv, W, side.reshape(-1, 3), own))
    for i in range(n):
        v0 = ((i + rnd.random()) / n) ** .85 * end * 1.06
        l = min(.46 * np.interp(v0 / end, [0, .25, 1], [.42, .80, 1]), (far[-1] - v0) * .99) * rnd.uniform(.62, 1.05)
        v = v0 + l * s
        q = np.stack([np.interp(v, far, axis[:, k]) for k in range(3)], 1)
        T = unit(np.gradient(q, axis=0))
        a = i * 2.39996 + rnd.normal(0, .22) * s
        U = np.cross(np.array([1., 0, 0]), T)
        U = unit(U * np.sign((U * up).sum(1, keepdims=True)))
        side = U * np.cos(a)[:, None] + np.array([1., 0, 0]) * np.sin(a)[:, None]
        lies = rnd.uniform(0, 1) ** .7
        high = core(v) + (full(v) * (1.03 + .16 * lies * s ** 2) - core(v)) * (.15 + .80 * lies)            # each rises out of the body, lies in its own depth, and only its end stands off a little
        q = q + side * (.80 * core(v) + (high - .80 * core(v)) * step(s, -.02, .26))[:, None]
        h = .036 * min(1, l / .30) ** .5 * rnd.uniform(.8, 1.25) * [1, 1.6, 3.6, 5.5][level] * np.interp(s, [0, .3, .7, 1], [.35, 1, .95, .40])
        x = unit(np.cross(T, side) + side * rnd.normal(0, .16))
        X = np.stack([q + x * h[:, None], q - x * h[:, None]], 1).reshape(-1, 3)
        F = np.array([f for j in range(len(s) - 1) for f in ((2 * j, 2 * j + 1, 2 * j + 3), (2 * j, 2 * j + 3, 2 * j + 2))])
        k = np.clip(np.searchsorted(far[:len(P)], v, "right") - 1, 0, len(J) - 1)
        W = np.repeat(np.stack([one[J[a_]] for a_ in k]) * .7 + np.stack([one[J[min(a_ + 1, len(J) - 1)]] for a_ in k]) * .3, 2, 0)
        N = np.stack([side + T * .25 + x * .45, side + T * .25 - x * .45], 1).reshape(-1, 3)                  # round across, as a lock is
        lit = np.repeat((.50 + .49 * step(s, .0, .55)) * (.72 + .28 * lies), 2)
        out.append((X, F, np.stack([np.tile([0, 1.], len(s)), np.repeat(s, 2)], 1), W, unit(N), np.c_[np.tile([*q[0], rnd.random()], (len(X), 1)), lit, np.full(len(X), 3)]))
    return joined(out)


def build(c, P, N, F, W, level=0):
    rnd = np.random.default_rng(5)
    skin = Skin(P, N)
    close, wide = [1., 1.5, 2.2, 3.3][level], [1., 1.45, 2.05, 2.8][level]
    X, M, D, S = seeds(P, F, N, rnd, close)
    big = (S[:, 0] >= SMALL) & ((X[:, 1] < 2.2) | (S[:, 0] > .15))
    back = (X[:, 2] < FIRST - .02) & (np.degrees(np.arctan2(X[:, 0], X[:, 1] - AXIS)) < 88)                  # there the cloak lies
    ball = np.linalg.norm(X[:, None] + D[:, None] * (S[:, :1] * [.4, .7, 1.])[..., None] - EYE, axis=2).min(1) < .0365     # none grows through the eye
    X, M, D, S, big = (q[~(back | ball)] for q in (X, M, D, S, big))
    left = cards(skin, W, X[big], M[big], D[big], S[big], rnd, level, wide)
    long = hackles(skin, W, rnd, level)
    left = joined([left, long]) if long else left
    q = joined([left, mirrored(c, left)])
    q = (*q[:3], swinging(c, q[0], q[3]), *q[4:])
    more = [ears(c, rnd, level)]
    if level < 2:                                                                                       # the face's; farther off its paint does
        k = ~big & (S[:, 0] >= SMALL)
        more.append(cards(skin, W, X[k], M[k], D[k], S[k], rnd, level, wide, rows=ROWS[level + 1]))
        k = (S[:, 0] < SMALL) & (S[:, 0] > [0, .03][level])
        more += [cards(skin, W, X[k], M[k], D[k], S[k], rnd, level, wide, 1., True), brow(c, skin, W, rnd, level)]
    more = [e for part in more for e in (part, mirrored(c, part))]
    return {"plume": joined([q, *more]), "hair": tuft(c, rnd, level), "cloak": cloak(c, P, F, N, W, np.random.default_rng(29), level)}
