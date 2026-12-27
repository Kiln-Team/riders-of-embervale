# SPDX-License-Identifier: MIT
"""What of the leopard's own coat goes under an armor. Fur that would come through a scale or a hide is pressed down under it and comes out again at the edge; a cord makes a dent in it; what lies deep under the armor
from root to tip goes altogether, and so does the thin fur over the skin (the layers)."""
import numpy as np

from leopard.strips import ends

from .shapes import unit

FAR = 500, 1, 1000, 1000000                                                               # cells of 10 cm, numbered
cell = lambda X: (np.floor(X / .10).astype(int) + FAR[0]) @ FAR[1:]
BESIDE = [x + 1000 * y + 1000000 * z for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1)]


def points(A, B, C, step=.010):
    """Every triangle as a net of points a centimetre apart: (points, which triangle)."""
    out, of = [], []
    side = np.maximum(np.linalg.norm(A - B, axis=1), np.linalg.norm(A - C, axis=1))
    count = np.clip(np.ceil(side / step).astype(int), 1, 40)
    for n in np.unique(count):
        i = np.flatnonzero(count == n)
        u, v = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, n + 1))
        u, v = u[u + v <= 1.0001], v[u + v <= 1.0001]
        out.append((A[i][:, None] + (B - A)[i][:, None] * u[:, None] + (C - A)[i][:, None] * v[:, None]).reshape(-1, 3)), of.append(np.repeat(i, len(u)))
    return np.vstack(out), np.concatenate(of)


def away(P, skin):
    """For points: the nearest corner of her skin and which way is out there."""
    near = np.concatenate([((P[i:i + 400, None].astype("f4") - skin.P[None, ::2].astype("f4")) ** 2).sum(2).argmin(1) * 2 for i in range(0, len(P), 400)]) if len(P) else np.zeros(0, int)
    return skin.P[near], skin.out[near]


class Cover:
    def __init__(s, b, skin, sheets, cords=(), closed=(), rim=.02):
        """b: the armor as built (shapes.Build). By tag: `sheets` cover the fur (hides, scales, plates, a bell); `cords` are laid round her and press it down; under `closed` ones nobody ever sees her skin.
        rim: how far in from the armor's edge the fur under it still counts as seen, for the poses in which the edge lifts.
        Blades, horns and what sticks out of the fur stand in neither."""
        if not hasattr(skin, "out"):
            f, out = np.cross(skin.P[skin.F[:, 1]] - skin.P[skin.F[:, 0]], skin.P[skin.F[:, 2]] - skin.P[skin.F[:, 0]]), np.zeros((len(skin.P), 3))
            for k in range(3):
                np.add.at(out, skin.F[:, k], f)
            skin.out = unit(out)
        s.skin, s.rim = skin, rim
        s.sheet, s.cord, s.shut = (s.net(b, tags) for tags in (sheets, cords, closed))
        if s.cord:                                                                             # of a cord only its outer side, and out is where her skin says
            Q, n, _ = s.cord
            up = away(Q, skin)[1]
            top = (n * up).sum(1) > .75
            s.cord = s.homes(Q[top], up[top])

    def net(s, b, tags):
        T = [P[F] for P, F, uv, N, isl, W, tag in b.got["armour"] if tag.split(" ")[0] in tags and isl != "fang"]
        if not T:
            return None
        T = np.vstack(T)
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        T, n = T[np.linalg.norm(n, axis=1) > 1e-10], n[np.linalg.norm(n, axis=1) > 1e-10]
        n = unit(n) * np.where((n * away(T.mean(1), s.skin)[1]).sum(1) < 0, -1, 1)[:, None]
        Q, of = points(*(T[:, k] for k in range(3)))
        one = np.unique(np.concatenate([np.round(Q / .006).astype(int), np.round(n[of] * 2).astype(int)], 1), axis=0, return_index=True)[1]
        return s.homes(Q[one], n[of][one])

    @staticmethod
    def homes(Q, n):
        home = {}
        for i, c in enumerate(cell(Q)):
            home.setdefault(int(c), []).append(i)
        return Q, n, home

    @staticmethod
    def meet(net, P):
        """(these points, those of the net near them, how high above each, how far beside it), cell by cell"""
        if net is None or not len(P):
            return
        Q, n, home = net
        k = np.flatnonzero(((P > Q.min(0) - .1) & (P < Q.max(0) + .1)).all(1))
        where = cell(P[k])
        for c in np.unique(where):
            q = np.array([i for d in BESIDE for i in home.get(int(c + d), ())], int)
            if len(q):
                i = k[where == c]
                v = P[i][:, None] - Q[q][None]
                up = (v * n[q][None]).sum(2)
                yield i, q, up, np.sqrt(np.maximum((v ** 2).sum(2) - up ** 2, 0))

    def under(s, net, P, close=.009, above=.085, below=.10):
        out = np.zeros(len(P), bool)
        for i, q, up, far in s.meet(net, P):
            out[i] = ((far < close) & (up < above) & (up > -below)).any(1)
        return out

    def deep(s, net, P, margin):
        """Under it, and still so a little further to all four sides: nothing of this shows at the armor's edge."""
        k = np.flatnonzero(s.under(net, P))
        up = away(P[k], s.skin)[1]
        a = unit(np.cross(up, [.1, .2, 1.]))
        for way in (a, -a, np.cross(up, a), -np.cross(up, a)):
            ok = s.under(net, P[k] + way[:len(k)] * margin)
            k, a, up = k[ok], a[ok], up[ok]
            if not len(k):
                break
        out = np.zeros(len(P), bool)
        out[k] = True
        return out

    def pressed(s, P):
        """The places of the fur's corners with the armor on: what would come through a sheet goes under it, what crosses a cord is held down by it."""
        down, way = np.zeros(len(P)), np.zeros((len(P), 3))
        for net, kind in ((s.sheet, 0), (s.cord, 1)):
            for i, q, up, far in s.meet(net, P):
                d = np.where((far < .009) & (up > -.008) & (up < .085), up + .014, 0) if not kind else np.where((far < .075) & (up > -.03) & (up < .10), up + .006 - .6 * np.maximum(far - .025, 0), 0)
                j = d.argmax(1)
                d = d[np.arange(len(i)), j]
                more = d > down[i]
                down[i[more]], way[i[more]] = d[more], net[1][q[j[more]]]
        k = np.flatnonzero(down)
        base, out = away(P[k], s.skin)
        high = ((P[k] - base) * out).sum(1)                                                   # but not into her
        P = P.copy()
        P[k] -= way[k] * np.minimum(down[k], np.maximum(high - .002, 0))[:, None]
        return P, len(k)

    def trims(s, name, a, F):
        """The triangles of the coat's part `name` that stay; its corners' places in `a` change."""
        P, n = a["POSITION"].astype(float), 0
        if name == "coat" and s.shut:
            keep = ~s.deep(s.shut, P, .06)[F].all(1)
        elif name.startswith(("fur_", "layer_")):
            P, n = s.pressed(P)
            a["POSITION"] = P.astype("<f4")
            lost = s.deep(s.sheet, P, s.rim)
            if name.startswith("fur_"):
                strip = ends(len(P), F)
                seen = np.zeros(strip[-1] + 1, bool)
                seen[strip[~lost]] = True
                keep = seen[strip[F[:, 0]]]
            else:
                keep = ~lost[F].all(1)
        else:
            return F
        print(f"{name}: {int((~keep).sum())} of {len(F)} triangles are gone under the armor, {n} corners pressed down", flush=True)
        return F[keep]
