# SPDX-License-Identifier: MIT
"""Measures a pose: what goes through what. Edges of the wings against coat, tack and rider, and feather against feather. Uses the finished model."""
import ctypes

import numpy as np

import look.raster as raster
from look import scene

CROSS = ctypes.CDLL(raster.SO).cross


def edges(I):
    e = np.sort(np.concatenate([I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]]), 1); return np.unique(e, axis=0)


def through(Pa, Ia, Pb, Ib, own_a=None, own_b=None, limit=200000):
    """Edges of mesh a through triangles of mesh b -> edge ends, triangle numbers, places."""
    E = edges(Ia); ed = np.ascontiguousarray(np.concatenate([Pa[E[:, 0]], Pa[E[:, 1]]], 1), 'f8'); T = np.ascontiguousarray(Pb[Ib].reshape(-1, 9), 'f8'); oa = np.ascontiguousarray(own_a[E[:, 0]] if own_a is not None else np.full(len(E), -1), 'i4'); ob = np.ascontiguousarray(own_b[Ib[:, 0]] if own_b is not None else np.full(len(Ib), -2), 'i4')
    he, ht, hs = np.empty(limit, 'i4'), np.empty(limit, 'i4'), np.empty(limit, 'f8'); p = lambda a: a.ctypes.data_as(ctypes.c_void_p); n = CROSS(len(ed), p(ed), p(oa), len(T), p(T), p(ob), ctypes.c_double(.05), limit, p(he), p(ht), p(hs)); he, ht, hs = he[:n], ht[:n], hs[:n]; return E[he], ht, ed[he, :3] + (ed[he, 3:] - ed[he, :3]) * hs[:, None]


def pieces(I, n):
    """Connected pieces of a mesh: a number per vertex."""
    L = np.arange(n)
    while True:
        m = np.minimum(np.minimum(L[I[:, 0]], L[I[:, 1]]), L[I[:, 2]]); K = L.copy()
        for k in range(3):
            np.minimum.at(K, I[:, k], m)
        K = K[K]
        if (K == L).all():
            return L
        L = K


def report(moves, rider=None, tilt=None, lod=0, name=''):
    q = {p['mat']: p for p in scene.horse(moves, lod=lod, size=256)}; f = q['WH_Feather']; own = pieces(f['I'], len(f['P'])); left = f['P'][:, 0] > 0; out = {}
    body = {k: q[k] for k in ('WH_Coat', 'WH_Hair', 'WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth') if k in q}
    if rider:
        for part, r in scene.rider_parts(rider, tilt).items():
            body[part] = r
    for k, b in body.items():
        e, t, at = through(f['P'], f['I'], b['P'], b['I']); e2, t2, at2 = through(b['P'], b['I'], f['P'], f['I']); at = np.concatenate([at, at2])
        if len(at):
            c = at[at[:, 0] > 0] if (at[:, 0] > 0).any() else at; out[k] = (len(at), c.min(0).round(2).tolist(), c.max(0).round(2).tolist())
    return out


ROOT = np.array([[.10, 1.66, .28], [.345, 2.16, 1.18]])            # where the wing grows out of the body: skin and tack meet the feathers here on purpose


def feathers_cross(P, I, own, kinds=None):
    """How far feathers stick through one another: for every crossing edge the length on its shorter side, mm. Roots lie in the arm and are left out."""
    e, t, at = through(P, I, P, I, own, own); a, b = P[e[:, 0]], P[e[:, 1]]; return np.minimum(np.linalg.norm(at - a, axis=1), np.linalg.norm(at - b, axis=1)) * 1000, at


def measure(names, lod=0):
    import poses
    from look import scene as sc
    for n in names:
        m, fig, T = poses.resolve(n); q = {p['mat']: p for p in sc.horse(m, lod=lod, size=256)}; f = q['WH_Feather']; own = pieces(f['I'], len(f['P'])); back = np.linalg.inv(m['spine_006']); hits = {}
        bod = {k: q[k] for k in ('WH_Coat', 'WH_Hair', 'WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth')}; bod.update(sc.rider_parts(fig, T))
        for k, b in bod.items():
            A = through(f['P'], f['I'], b['P'], b['I'])[2]; B = through(b['P'], b['I'], f['P'], f['I'])[2]; at = np.concatenate([A, B]); z = at @ back[:3, :3].T + back[:3, 3]; z[:, 0] = np.abs(z[:, 0]); far = ~((z > ROOT[0]) & (z < ROOT[1])).all(1)
            if far.any():
                hits[k.replace('WH_', '').replace('R_', 'rider ')] = (int(far.sum()), z[far].min(0).round(2).tolist(), z[far].max(0).round(2).tolist())
        d, at = feathers_cross(f['P'], f['I'], own); print(f"POSE {n:7s} outside the root: {hits or 'nothing'} | feather through feather: {len(d)} edges, 90% under {np.percentile(d, 90):.0f} mm, worst {d.max():.0f} mm", flush=True)


if __name__ == '__main__':
    import json
    import sys

    import poses
    import wing
    if sys.argv[1:] and sys.argv[1].startswith('{'):
        c = json.loads(sys.argv[1]); m = scene.seat_moves('saddle', 0); m.update(wing.pose(body=m['spine_006'], **c))
        for k, v in report(m, 'stand').items():
            print(k, v)
    else:
        measure(sys.argv[1:] or list(poses.POSES))
