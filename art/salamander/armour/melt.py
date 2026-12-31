# SPDX-License-Identifier: MIT
"""Steel that ran over the animal's back and set: one skin of it, that left the bright spots open and hangs down the flanks in drops. How far inside its edge a place lies is one function here; the model is cut by it (sheet) and the
painter paints by it (art/salamander/armour/t4_paint.py), so colour, relief and edge meet. Places: z along the animal, s round it from the ridge, in metres on the skin (positive to its left)."""
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

from croc.armour.shapes import curve, ss, unit

from .. import paint
from ..coats import Ember

Z0, Z1, WIDE = -.43, -3.50, .80                                                              # from under the blanket to the tail; how far down each side the picture goes
BASE = curve([-3.5, -3.1, -2.6, -2.0, -1.62, -1.40, -1.10, -.82, -.64, -.40], [.15, .22, .31, .40, .44, .40, .33, .36, .50, .52])      # how far down the steel lies as one skin


def smax(a, b, k):
    h = np.clip(.5 + .5 * (a - b) / k, 0, 1)
    return b * (1 - h) + a * h + k * h * (1 - h)


def loops(F):
    """The free edges of a net of triangles, as closed rows of corners."""
    E = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    _, i, n = np.unique(np.sort(E, 1), axis=0, return_index=True, return_counts=True)
    go = {}
    for p, q in E[i[n == 1]]:
        go.setdefault(int(p), []).append(int(q))
    out = []
    while go:
        p = next(iter(go))
        row = [p]
        while p in go:
            q = go[p].pop()
            if not go[p]:
                del go[p]
            p = q
            row.append(p)
            if p == row[0]:
                break
        out.append(row)
    return out


class Cover:
    """Something that lies on the trunk as one skin with holes in it: a class of its own says how far inside its edge a place lies (inside)."""
    Z0, Z1, WIDE, CRUMB, HIGH, LOW = Z0, Z1, WIDE, .03, .009, .006                                # from, to, how far down each side; the smallest piece (square metres); how high it lies in the middle, and how much less at its edge

    def __init__(s, trunk, flesh, zz=(-3.9, -.2, 150)):
        s.T, s.f = trunk, flesh
        m = np.isin(flesh.J, [flesh.joints.index(j) for j in flesh.trunk])
        s.skin, s.S, s.N = cKDTree(flesh.P[m]), flesh.P[m], flesh.N[m]
        s.zz = np.linspace(*zz)
        s.phi = np.linspace(0, 170, 120)
        s.arc = np.array([np.r_[0, np.cumsum(np.linalg.norm(np.diff(trunk.at(z, s.phi), axis=0), axis=1))] for z in s.zz])
        m = np.linspace(0, .95, 96)
        s.step, s.table = m[1], np.array([np.interp(m, A, s.phi) for A in s.arc])

    def round_(s, z, a):
        """metres from the ridge -> degrees"""
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        k = np.clip((z - s.zz[0]) / (s.zz[1] - s.zz[0]), 0, len(s.zz) - 1.001)
        i, f = k.astype(int), k % 1
        q = np.clip(np.abs(a) / s.step, 0, s.table.shape[1] - 1.001)
        j, g = q.astype(int), q % 1
        t = (s.table[i, j] * (1 - g) + s.table[i, j + 1] * g) * (1 - f) + (s.table[i + 1, j] * (1 - g) + s.table[i + 1, j + 1] * g) * f
        return np.sign(a) * t

    def at(s, z, a, d=None):
        """The place; with d: so many metres above the skin as it really is there."""
        P = s.T.at(z, s.round_(z, a))
        if d is None:
            return P
        Q = P.reshape(-1, 3)
        _, i = s.skin.query(Q, k=8)
        n = s.N[i].mean(1)
        n = n / np.linalg.norm(n, axis=1, keepdims=True)
        high = ((Q[:, None] - s.S[i]) * n[:, None]).sum(-1).min(1)
        return (Q + n * (np.broadcast_to(np.asarray(d, float), P.shape[:-1]).ravel() - high)[:, None]).reshape(P.shape)

    def free(s, z, a):
        """metres to the nearest bright spot (negative: on it)"""
        P = s.at(z, a)
        return -paint.spots(P.reshape(-1, 3).astype("f4"), Ember).reshape(P.shape[:-1])

    def uv(s, z, a):
        return np.stack([(s.Z0 - z) / (s.Z0 - s.Z1), .5 + a / s.WIDE / 2], -1)

    def net(s, b, L, isl, cell, tag):
        """The skin as triangles: a net whose corners near the edge are drawn onto it. -> its corners' places (z, a) and its triangles, for what runs along the edge"""
        nz, na = int((s.Z0 - s.Z1) / cell), int(2 * s.WIDE / cell)
        z, a = np.meshgrid(np.linspace(s.Z0, s.Z1, nz + 1), np.linspace(-s.WIDE, s.WIDE, na + 1), indexing="ij")
        for _ in range(4):                                                                    # onto the edge
            f, e = s.inside(z, a), .006
            gz, ga = (s.inside(z + e, a) - s.inside(z - e, a)) / (2 * e), (s.inside(z, a + e) - s.inside(z, a - e)) / (2 * e)
            n = np.maximum(gz ** 2 + ga ** 2, .15)
            m = (np.abs(f) < cell * .62) & (np.abs(f) > 1e-4)
            m[0] = False
            z, a = np.where(m, z - np.clip(f * gz / n, -cell * .5, cell * .5), z), np.where(m, a - np.clip(f * ga / n, -cell * .5, cell * .5), a)
        f = s.inside(z, a)
        i = np.arange(z.size).reshape(z.shape)
        q = [i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]]
        turn = (np.add.outer(np.arange(nz), np.arange(na)) % 2).astype(bool)
        F = np.concatenate([np.stack([q[0], q[1], q[2]], -1)[turn], np.stack([q[0], q[2], q[3]], -1)[turn], np.stack([q[0], q[1], q[3]], -1)[~turn], np.stack([q[1], q[2], q[3]], -1)[~turn]])
        v = f.ravel()
        F = F[(v[F] > -.0025).all(1) & (v[F].max(1) > .002)]
        _, part = connected_components(coo_matrix((np.ones(2 * len(F)), (F[:, [0, 1]].ravel(), F[:, [1, 2]].ravel())), (z.size, z.size)), directed=False)
        F = F[np.bincount(part[F[:, 0]], minlength=part.max() + 1)[part[F[:, 0]]] * cell ** 2 > s.CRUMB]   # no crumbs: what hangs together is at least two hands wide
        used, F = np.unique(F, return_inverse=True)
        F, z, a, f = F.reshape(-1, 3), z.ravel()[used], a.ravel()[used], v[used]
        up = (0, .003, .008, .016)[b.lod]
        P, e = s.at(z, a, up + s.HIGH + s.LOW * ss(.0, .025, f)), .02
        N = np.cross(s.at(z + e, a) - s.at(z - e, a), s.at(z, a + e) - s.at(z, a - e))
        c = np.stack([0 * z, s.T.mid(z), z], 1)
        N = unit(N) * np.sign(((P - c) * N).sum(1, keepdims=True))
        w = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        flip = (w * N[F].mean(1)).sum(1) < 0
        F[flip] = F[flip][:, ::-1]
        W = L.f.skin(P)
        b.add(P, F, s.uv(z, a), N, isl, W, tag=tag)
        return z, a, F

    def bead(s, b, L, z, a, F, isl, thick, step=(.030, .055, .11), tag="bead", skip=None, per=.20):
        """A round bead along the free edges."""
        up = (0, .003, .008, .016)[b.lod]
        for row in loops(F):
            q = np.array(row[:-1] if row[0] == row[-1] else row)
            if len(q) < 6:
                continue
            x = np.stack([z[q], a[q]], 1)
            for _ in range(3):
                x = (np.roll(x, 1, 0) + 2 * x + np.roll(x, -1, 0)) / 4
            l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.vstack([x, x[:1]]), axis=0), axis=1))]
            n = max(7, int(l[-1] / step[min(b.lod, 2)]))
            t = np.linspace(0, l[-1], n + 1)
            x = np.stack([np.interp(t, l, np.r_[x[:, k], x[0, k]]) for k in (0, 1)], 1)
            keep = x[:, 0] < s.Z0 - .02 if skip is None else ~skip(x[:, 0], x[:, 1])           # not along the edge under the blanket
            C, J = s.at(x[:, 0], x[:, 1], up + s.HIGH + .001), None
            J = L.f.skin(C)
            T = unit(np.roll(C[:-1], -1, 0) - np.roll(C[:-1], 1, 0))
            T = np.vstack([T, T[:1]])
            U = s.N[s.skin.query(C, k=8)[1]].mean(1)
            U = unit(U - T * (U * T).sum(1, keepdims=True))
            V = np.cross(T, U)
            g = np.linspace(0, 2 * np.pi, (6, 5, 4)[min(b.lod, 2)])
            G = C[:, None] + (V[:, None] * np.cos(g)[None, :, None] * 1.15 + U[:, None] * np.sin(g)[None, :, None]) * thick
            if keep.all():
                runs = [np.arange(n + 1)]
            else:
                k = int(np.flatnonzero(~keep[:-1])[0])                                         # begin where there is none, then one piece for each run
                o = (np.arange(n + 1) + k) % n
                runs = [o[q] for q in np.split(np.arange(n + 1), np.flatnonzero(~keep[o])) if len(q) > 3]
                runs = [q[1:] if not keep[q[0]] else q for q in runs]
            for m in runs:
                h = np.arange(len(m)) * l[-1] / n / per
                b.grid(G[m], isl, np.repeat(J[m], len(g), 0), np.stack(np.meshgrid(np.abs((h + 1) % 2 - 1), (g / (2 * np.pi)), indexing="ij"), -1), C[m], tag=tag)


class Melt(Cover):
    def __init__(s, trunk, flesh, seed=3):
        super().__init__(trunk, flesh)
        r, s.runs = np.random.default_rng(seed), []
        for side in (1, -1):                                                                  # where it runs on from its lower edge: (from, to, half as wide)
            z = -.47
            while z > -3.10:
                size = np.interp(z, [-3.4, -2.2, -.6], [.55, .9, 1.]) * r.uniform(.8, 1.2)
                hip = ss(-.70, -.86, z) * ss(-1.56, -1.42, z)                                  # over the hips it stays short: the leg begins there
                long = size * (r.uniform(.07, .13) if r.random() < .45 else r.uniform(.16, .27)) * (1 - .60 * hip)
                a, rad = float(BASE(z)), .0190 * size * r.uniform(.85, 1.25)
                p, q = np.array([z, side * (a - .035)]), np.array([z - r.uniform(.0, .07) * long / .2, side * (a + long)])
                line = p + (q - p) * np.linspace(.0, 1.06, 9)[:, None]
                if s.free(line[:, 0], line[:, 1]).min() > rad + .020:                         # not across a bright spot
                    s.runs.append((p, q, rad))
                z -= r.uniform(.060, .125) * (.6 + .4 * size)
        for x, long in ((-.17, .10), (-.095, .24), (-.015, .13), (.07, .29), (.15, .12)):     # and towards the end of the tail
            s.runs.append((np.array([-3.06, x]), np.array([-3.14 - long, x * .8]), .016))

    def inside(s, z, a):
        """How far inside its edge a place lies, metres (negative: no steel there)."""
        z, a = np.broadcast_arrays(np.asarray(z, float), np.asarray(a, float))
        if not z.shape:
            return float(s.inside(z[None], a[None])[0])
        f = BASE(z) + .020 * np.sin(z * 17 + 2 * np.sign(a)) + .012 * np.sin(z * 37 + np.sign(a)) - np.abs(a)
        f = -smax(-f, -(z + 3.16 + .03 * np.sin(a * 30)), .05)
        return -smax(-f, -(s.free(z, a) - .018), .016)

    def sheet(s, b, L, isl, cell, bead):
        """The skin of steel, and a bead of gold along its edge (bead: how thick, none if 0)."""
        z, a, F = s.net(b, L, isl, cell, "melt")
        if bead:
            s.bead(b, L, z, a, F, "gilt", bead)
