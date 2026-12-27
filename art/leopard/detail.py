# SPDX-License-Identifier: MIT
"""What one sees close up on the game's leopard and the film's skin alone doesn't give: the ring between its two shells closed, how deep every fold lies, whiskers, claws."""
import numpy as np


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def zipped(P, F):
    """The sculpt's head and body are two shells, open towards each other in the ruff, where the film's hair lies over it. -> triangles with the two rings sewn together."""
    _, first, same = np.unique(P.round(5), axis=0, return_index=True, return_inverse=True)
    G = same.ravel()[F]
    e = np.concatenate([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]])
    n = len(first)
    key, back = e[:, 0].astype("i8") * n + e[:, 1], e[:, 1].astype("i8") * n + e[:, 0]
    after = {int(a): int(b) for a, b in e[~np.isin(key, back)]}
    rings = []
    while after:
        a, ring = next(iter(after)), []
        while a in after:
            ring.append(a)
            a = after.pop(a)
        rings.append(np.array(ring))
    A, B = sorted(rings, key=len)[-2:]
    Q = P[first]
    assert np.ptp(Q[A], 0)[:2].min() > .4 and np.ptp(Q[B], 0)[:2].min() > .4, "not the two rings of the neck"
    mid = Q[np.r_[A, B]].mean(0)

    def round_(r):
        w = np.arctan2(Q[r, 1] - mid[1], Q[r, 0] - mid[0])
        o = np.argsort(w)
        return r[o], np.r_[w[o], w[o][0] + 2 * np.pi]
    (A, a), (B, b) = round_(A), round_(B)
    i, j, T = 0, 0, []
    while i < len(A) or j < len(B):
        x, y = A[i % len(A)], B[j % len(B)]
        if j >= len(B) or i < len(A) and a[i + 1] < b[j + 1]:
            i += 1
            T.append((x, A[i % len(A)], y))
        else:
            j += 1
            T.append((x, B[j % len(B)], y))
    T = np.array(T)
    # it looks the way the rest of the skin does: an edge runs through it the other way than through its neighbour
    k = set(key.tolist())
    wrong = sum(int(x) * n + int(y) in k for t in T for x, y in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])))
    right = sum(int(y) * n + int(x) in k for t in T for x, y in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])))
    if wrong > right:
        T = T[:, ::-1]
    return np.vstack([F, first[T]]), mid[2]


def cave(P, F, N, spread, sizes):
    """How deep a place lies between what is round it, 0 to 1. sizes: (rounds of evening out, metres that count as deep, share)."""
    D = np.zeros(len(P))
    for rounds, deep, share in sizes:
        D += share * np.clip(((spread(P, F, rounds) - P) * N).sum(1) / deep, 0, 1)
    return np.clip(spread(D, F, 1), 0, 1)


def tube(X, r, sides, flat=1.0, side=(1.0, 0, 0)):
    """Round a line of places [n, 3], r thick at each -> P, F and how far along each corner is."""
    X, r = np.asarray(X, float), np.asarray(r, float)
    t = unit(np.gradient(X, axis=0))
    a = unit(np.cross(np.cross(t, side), t))
    b = np.cross(t, a)
    w = np.arange(sides) / sides * 2 * np.pi
    P = X[:, None] + r[:, None, None] * (np.cos(w)[None, :, None] * a[:, None] * flat + np.sin(w)[None, :, None] * b[:, None])
    F = [q for i in range(len(X) - 1) for k in range(sides) for q in ((i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + k), ((i + 1) * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides))]
    P, F = P.reshape(-1, 3), np.array(F)
    out = (np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]) * (P[F].mean(1) - np.repeat(X[:-1] + X[1:], 2 * sides, 0) / 2)).sum()
    return P, F if out > 0 else F[:, ::-1], np.repeat(np.linspace(0, 1, len(X)), sides)


def whiskers(q, X):
    """The film's own whisker strands, and the few over the eyes -> [(places, thickness)]."""
    k = np.flatnonzero((abs(q["fur.wide"] - .0016) < 1e-5) & (q["fur.long"] > .08) & (q["fur.stiff"] < .3))
    assert 20 < len(k) < 80, len(k)
    return X[k].astype(float), q["fur.long"][k]


# the middle of each toe on the left side: how far out, how far ahead its skin reaches
CLAWS = {"fore": [(.120, 1.050), (.194, 1.066), (.286, 1.066), (.358, 1.050)], "hind": [(.120, -.903), (.203, -.883), (.283, -.883), (.358, -.903)]}


def claws(fine):
    """Sixteen claws, as far out as a cat shows them when it walks -> [(P, F, along)]."""
    out = []
    for row, toes in CLAWS.items():
        for x, z in toes:
            for s in (1, -1):
                a, b, c = np.array([x, .060, z - .014]), np.array([x, .064, z + .022]), np.array([x, .024, z + .027])
                t = np.linspace(0, 1, 6 if fine else 4)[:, None]
                X = (a * (1 - t) ** 2 + 2 * b * t * (1 - t) + c * t * t) * [s, 1, 1]
                out.append(tube(X, .0080 * (1 - t[:, 0] ** 1.7) + .0008, 6 if fine else 4, 1.35))
    return out
