# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -P fill.py -- <folder>: feed_trough_fill out of feed_trough_full (make.py): the hay and the grain alone, in the same place, for the mod to lay into the empty trough. Nothing of them is moved but a few stalks that lay flat on the wood; and close up, where one looks through the slits between the boards, hay and grain hang down behind them."""
import math
import os
import sys
import bpy
import numpy as np

sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.environ.get('PYLIB', '')]
from beds import METRES
from make import export, faces, joined, mesh, normals, uvs
from pieces import wide


def islands(V, F):
    """Which faces hang together, by where their corners are."""
    _, same = np.unique(V.round(4), axis=0, return_inverse=True); T = same.ravel()[F]; up = np.arange(T.max() + 1)
    while True:
        new = up.copy(); np.minimum.at(new, T.ravel(), np.repeat(up[T].min(1), 3)); new = new[new]
        if (new == up).all(): return up[T[:, 0]]
        up = new


def flat_on(f, w, near=.003, slant=5.):
    """Which faces of f lie flat on a face of w (three corners each), so close that they would flicker."""
    n = lambda t: (lambda c: c / np.maximum(np.linalg.norm(c, axis=1, keepdims=True), 1e-12))(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])); nw, nf = n(w), n(f); P = np.einsum('sk,tkj->tsj', np.random.default_rng(2).dirichlet([1, 1, 1], 60), f); bad = np.zeros(len(f), bool)
    for t, q in zip(w, nw):
        par = np.flatnonzero(np.abs(nf @ q) > math.cos(math.radians(slant))); e, g = t[1] - t[0], t[2] - t[0]; G = np.array([[e @ e, e @ g], [e @ g, g @ g]])
        if not len(par) or np.linalg.det(G) < 1e-14: continue
        p = P[par] - t[0]; uv = np.einsum('ab,bts->ats', np.linalg.inv(G), np.stack([p @ e, p @ g])); bad[par] |= ((uv.min(0) > 0) & (uv.sum(0) < 1) & (np.abs(p @ q) < near)).any(1)
    return bad


def curtain(name, x, top, bottom, at):
    """Behind the slits of both sides: from the edge of what lies in the trough down, 1.6 cm inside the boards, looking out. at: a place's u and v."""
    V, F = [], []
    for s in (-1, 1):
        for a in np.linspace(*x, 7)[:-1]:
            b = a + (x[1] - x[0]) / 6; k = len(V); V += [(a, s * (wide(top) - .014), top), (b, s * (wide(top) - .014), top), (b, s * (wide(bottom) - .016), bottom), (a, s * (wide(bottom) - .016), bottom)]; F += [(k, k + 2, k + 1), (k, k + 3, k + 2)] if s > 0 else [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    V, F = np.array(V), np.array(F); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); out = n[:, 1] * V[F[:, 0], 1] > 0; F[~out] = F[~out][:, ::-1]; return mesh(name, V, F, at(V)[F])


def main():
    out = sys.argv[sys.argv.index('--') + 1]
    for level in range(4):
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.preferences.addon_enable(module='io_scene_gltf2'); end = f'_lod{level}' if level else ''; bpy.ops.import_scene.gltf(filepath=f'{out}/models/feed_trough_full{end}.glb'); o = next(q for q in bpy.data.objects if q.type == 'MESH'); o.data.transform(o.matrix_world); o.matrix_world.identity(); o.parent = None
        for m in o.data.materials: m.name = m.name.split('.')[0]
        me = o.data; V = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', V); V = V.reshape(-1, 3); F = faces(o); names = [m.name for m in me.materials]; mat = np.zeros(len(F), np.int32); me.polygons.foreach_get('material_index', mat); wood = mat == names.index('feed_trough'); lab = islands(V, F); grain = np.zeros(len(F), bool)
        for k in np.unique(lab[wood]): f = wood & (lab == k); q = V[F[f]].reshape(-1, 3); grain |= f & (q[:, 2].min() > .60 and q[:, 2].max() < .72 and q[:, 0].min() > .33 and q[:, 0].max() < 1. and np.ptp(q[:, 0]) > .4 and np.ptp(q[:, 1]) > .4)
        P, U = V[F[grain]].reshape(-1, 3), uvs(o)[grain].reshape(-1, 2); M = np.linalg.lstsq(np.c_[P[:, :2], np.ones(len(P))], U, rcond=None)[0]; off = np.abs(np.c_[P[:, :2], np.ones(len(P))] @ M - U).max()
        print(level, 'grain', grain.sum(), 'hay', (~wood).sum(), 'of', len(F), 'grain is laid flat on the picture within', round(float(off), 4), flush=True); assert grain.any()
        gone = wood & ~grain; import bmesh
        b = bmesh.new(); b.from_mesh(me); b.faces.ensure_lookup_table(); ln = np.zeros(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get('vector', ln); ln = ln.reshape(-1, 3, 3)[~gone]; bmesh.ops.delete(b, geom=[b.faces[k] for k in np.flatnonzero(gone)], context='FACES'); b.to_mesh(me); b.free(); me.normals_split_custom_set(ln.reshape(-1, 3).tolist())
        # A stalk that lies flat on the wood would flicker: it is lifted off, only it; if a centimetre is not enough, it is left out.
        was = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f'{out}/models/feed_trough{end}.glb'); t = next(q for q in bpy.data.objects if q not in was and q.type == 'MESH'); t.data.transform(t.matrix_world); c = lambda q: np.array([v.co[:] for v in q.data.vertices])[faces(q)]; W = c(t); bpy.data.objects.remove(t); lab = islands(np.array([v.co[:] for v in me.vertices]), faces(o)); lifted = set()
        for k in range(3):
            bad = np.unique(lab[flat_on(c(o), W)])
            if not len(bad) or k == 2: break
            lifted |= set(bad.tolist())
            for v in np.unique(faces(o)[np.isin(lab, bad)]): me.vertices[v].co.z += .005
        off = np.isin(lab, bad); print('lifted', len(lifted) - len(bad), 'left out', len(bad), 'stalks', flush=True)
        if off.any(): b = bmesh.new(); b.from_mesh(me); b.faces.ensure_lookup_table(); ln = np.zeros(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get('vector', ln); ln = ln.reshape(-1, 3, 3)[~off]; bmesh.ops.delete(b, geom=[b.faces[k] for k in np.flatnonzero(off)], context='FACES'); b.to_mesh(me); b.free(); me.normals_split_custom_set(ln.reshape(-1, 3).tolist())
        assert not flat_on(c(o), W).any()
        parts = [o]
        if level < 2:
            uv = o.data.uv_layers[0].name; h = curtain('hay behind', (-.970, .325), .654, .50, lambda v: np.c_[v[:, 0], v[:, 2] * 1.1] / METRES); h.data.materials.append(bpy.data.materials['straw']); g = curtain('grain behind', (.368, .962), .638, .50, lambda v: np.c_[v[:, 0], (v[:, 2] - .57) * 1.5, np.ones(len(v))] @ M); g.data.materials.append(bpy.data.materials['feed_trough'])
            for q in (h, g): q.data.uv_layers[0].name = uv
            parts += [h, g]
        o = joined(parts, 'feed_trough_fill' + end); o.data.validate(); print(o.name, 'triangles', len(o.data.polygons), [m.name for m in o.data.materials], flush=True); export(o, f'{out}/models/feed_trough_fill{end}.glb')


if __name__ == '__main__': main()
