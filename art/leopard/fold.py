# SPDX-License-Identifier: MIT
"""Tufts for the fold between belly and thigh. There the coat closes over the crease (game.py, skin), so the strands of the painted leopard lie under it and give no strips; when the hind leg goes forward or far back
the skin over the crease is drawn out to several times its size, and it showed bare.

These strips lie on the skin and go with it, every corner with the skin under it, so whatever the leg does they stay flat: nothing stands up and nothing comes through the belly. They lie as the coat around them does
and end where the colour under them changes. Along the fold and longer, as they were first, they closed it as well, but tore the round spots to black streaks."""
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

from coat import ramp, unit

WHERE = (.24, 1.10, -.58), (.20, .32, .34)     # middle of it on the left side, and how far it reaches
MANY = (430, 170, 50, 0)                        # strips tried on each side, by level; those that would lie on two colours fall out
LONG, WIDE, LIES = (.040, .065), .017, (.002, .013)      # metres: how long, how wide, how far off the skin at the root and at the tip
KEEPS = .16                                     # so much lighter or darker the coat may get under one strip: it ends at the edge of a spot, or the round spots are torn to streaks
SWING = .35                                     # metres a thigh's skin goes against the belly's, at most


def slopes(P, F, w):
    """How a number changes over each triangle: its slope along the skin."""
    a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]
    n = np.cross(b - a, c - a)
    return (w[F[:, 0], None] * np.cross(n, c - b) + w[F[:, 1], None] * np.cross(n, a - c) + w[F[:, 2], None] * np.cross(n, b - a)) / np.maximum((n * n).sum(1), 1e-14)[:, None], np.linalg.norm(n, axis=1) / 2


def shades(picture, cols, rows):
    """The colour of each painted strip."""
    a = np.asarray(Image.open(picture), "f4") / 255
    s, h = a.shape[1] // cols, a.shape[0] // rows
    return np.array([(c[..., :3] * c[..., 3:]).sum((0, 1)) / max(c[..., 3].sum(), 1e-6) for k in range(cols * rows) for c in [a[k // cols * h:(k // cols + 1) * h, k % cols * s:(k % cols + 1) * s]]])


def tufts(level, skin, hair, order, textures, cols, rows, grow, covered):
    """skin, hair: the parts P N UV F D as they are at rest. -> more strips, a part like them."""
    P, F, D, N = skin["P"], skin["F"], skin["D"], skin["N"]
    H, G = hair["P"], hair["F"][::2]                                      # the first triangle of each piece of a strip goes from its root to its tip
    flow, at = unit(H[G[:, 1]] - H[G[:, 0]]), cKDTree(H[G].mean(1))
    strip, coat = shades(textures / "hair_albedo.png", cols, rows), np.asarray(Image.open(textures / "coat_albedo.png").convert("RGB"), "f4") / 255
    out, base = {k: [] for k in ("P", "N", "UV", "F", "D")}, 0
    for side, name in ((1, "L"), (-1, "R")):
        rng = np.random.default_rng(11)
        m = P[F].mean(1)
        near = np.linalg.norm((m - np.array(WHERE[0]) * [side, 1, 1]) / WHERE[1], axis=1)
        w = D[:, [order.index(f"{b}_{name}") for b in ("thigh", "lower_leg")]].sum(1)
        g, area = slopes(P, F, w)
        drawn = 1 + SWING * np.linalg.norm(g, axis=1)                     # so much larger the skin gets there
        bare = ramp(at.query(m)[0], .010, .035)
        want = area * drawn * (1 - ramp(near, .75, 1.0)) * (.12 + bare)
        # by turns the one farthest from those that lie there already, the drawn-out skin measured as it is then
        t = rng.choice(len(F), 14 * MANY[level], p=want / want.sum())
        u = rng.random((len(t), 2))
        u = np.where(u.sum(1, keepdims=True) > 1, 1 - u, u)
        u = np.c_[1 - u.sum(1), u]
        X = np.einsum("nk,nkc->nc", u, P[F[t]])
        free = ~covered(X)
        t, u, X = t[free], u[free], X[free]
        room, took = at.query(X)[0] * drawn[t] ** .5, []
        for _ in range(min(MANY[level], len(X))):
            k = int(room.argmax())
            took.append(k)
            room = np.minimum(room, np.linalg.norm(X - X[k], axis=1) * drawn[t] ** .5)
            room[k] = -1
        t, u, X = t[took], u[took], X[took]
        n = unit(np.einsum("nk,nkc->nc", u, N[F[t]]))
        # the way they lie
        d, j = at.query(X, k=16)
        c = unit((flow[j] * (1 / (d + .02))[..., None]).sum(1))
        c = unit(c - n * (c * n).sum(1, keepdims=True))
        v = unit(c + rng.normal(0, .10, c.shape))
        v = unit(v - n * (v * n).sum(1, keepdims=True))
        long = rng.uniform(*LONG, len(X)) * (1 + .25 * level)
        # each corner back onto the skin, and with the weights it has there
        few = np.flatnonzero(near < 1.8)
        k = np.repeat(few, np.clip((area[few] * 4e5).astype(int), 3, 400))
        b = np.random.default_rng(3).dirichlet((1, 1, 1), len(k))
        Z = np.einsum("nk,nkc->nc", b, P[F[k]])
        tree = cKDTree(Z)
        uv = np.einsum("nk,nkc->nc", b, skin["UV"][F[k]])
        shade = coat[np.clip((uv[:, 1] * coat.shape[0]).astype(int), 0, coat.shape[0] - 1), np.clip((uv[:, 0] * coat.shape[1]).astype(int), 0, coat.shape[1] - 1)]
        # as long as what it lies on is one colour
        spot, fits = np.zeros((len(X), 3)), np.zeros(len(X), bool)
        for part in (1, .75, .55, .4):
            under = shade[tree.query((X[:, None] + v[:, None] * (long[:, None] * part * np.linspace(0, 1, 5))[..., None]).reshape(-1, 3), k=5)[1]].mean(1).reshape(-1, 5, 3)
            now = ~fits & (np.ptp(under.mean(2), axis=1) < KEEPS)
            spot[now], long[now], fits = under[now].mean(1), long[now] * part, fits | now
        X, v, n, long, spot = (a[fits] for a in (X, v, n, long, spot))
        across = unit(np.cross(n, v)) * (WIDE * rng.uniform(.8, 1.25, len(X)) * grow[level] / 2)[:, None]
        rows_ = []
        for share, off in ((0., LIES[0]), (1., LIES[1])):
            for way in (-1, 1):
                q = tree.query(X + v * (long * share)[:, None] + across * way * (1 if share == 0 else .8))[1]
                nn = unit(np.einsum("nk,nkc->nc", b[q], N[F[k[q]]]))
                rows_.append((Z[q] + nn * off, nn, np.einsum("nk,nkc->nc", b[q], D[F[k[q]]])))
        V, M, W = (np.stack([r[i] for r in rows_], 1) for i in range(3))
        # which painted strip: one of the three whose colour is nearest to what it lies on
        kind = cKDTree(strip).query(spot, k=3)[1][np.arange(len(X)), rng.integers(0, 3, len(X))]
        px = 2048 // cols / 2048
        x0, y0 = kind % cols * px, kind // cols / rows
        UV = np.stack([np.c_[x0 + .002, y0 + .004 / rows], np.c_[x0 + px - .002, y0 + .004 / rows], np.c_[x0 + .002, y0 + .996 / rows], np.c_[x0 + px - .002, y0 + .996 / rows]], 1)
        if len(X):
            for key, x in (("P", V), ("N", M), ("UV", UV), ("D", W)):
                out[key].append(x.reshape(-1, x.shape[-1]))
            out["F"].append((np.array([(0, 2, 1), (1, 2, 3)])[None] + (np.arange(len(X)) * 4)[:, None, None]).reshape(-1, 3) + base)
            base += 4 * len(X)
    return {k: np.concatenate(v) for k, v in out.items()} if base else {k: np.zeros((0, 3), int) for k in out}
