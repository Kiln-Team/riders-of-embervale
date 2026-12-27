# SPDX-License-Identifier: MIT
"""Coarser nets of the body and of the tongue, inside Blender: thin.py -- <folder> <name>:<body triangles>:<tongue triangles> ... The places on the pictures stay; weights are read off the finest net."""
import sys
import bpy
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils import Vector
W, *jobs = sys.argv[sys.argv.index('--') + 1:]; ld = lambda k: np.load(f'{W}/{k}.npy')


def thin(P, F, want, uv=None, mat=None):
    me = bpy.data.meshes.new('n'); me.from_pydata(P.tolist(), [], F.tolist()); ob = bpy.data.objects.new('n', me); bpy.context.scene.collection.objects.link(ob)
    if uv is not None: me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv.astype('f4').ravel())
    if mat is not None: [me.materials.append(bpy.data.materials.new(f'm{i}')) for i in range(mat.max() + 1)]; me.polygons.foreach_set('material_index', mat.astype('i4'))
    d = ob.modifiers.new('d', 'DECIMATE'); d.ratio = min(1., want / len(F)); d.use_collapse_triangulate = True; g = bpy.context.evaluated_depsgraph_get(); m = ob.evaluated_get(g).to_mesh(); m.calc_loop_triangles(); t = np.empty(len(m.loop_triangles) * 3, int); m.loop_triangles.foreach_get('vertices', t); l = np.empty(len(t), int); m.loop_triangles.foreach_get('loops', l); q = np.empty(len(m.vertices) * 3, 'f4'); m.vertices.foreach_get('co', q); u = s = None
    if uv is not None: z = np.empty(len(m.loops) * 2, 'f4'); m.uv_layers[0].data.foreach_get('uv', z); u = z.reshape(-1, 2)[l].reshape(-1, 3, 2)
    if mat is not None: s = np.empty(len(m.loop_triangles), 'i4'); m.loop_triangles.foreach_get('material_index', s)
    bpy.data.objects.remove(ob); return q.reshape(-1, 3), t.reshape(-1, 3), u, s


P, F, UV, S = ld('b.P'), ld('w.F'), ld('b.uv').reshape(-1, 3, 2), ld('b.sheet'); N = ld('b.LN'); tree = BVHTree.FromPolygons([Vector(p) for p in P.tolist()], F.tolist()); TP, TF = ld('tongue.P'), ld('tongue.F')
for j in jobs:
    name, a, b = j.split(':'); a, b = int(a), int(b); p, f, u, s = (P, F, UV, S) if a >= len(F) else thin(P, F, a, UV, S); k = np.zeros((len(p), 3), 'i4'); w = np.zeros((len(p), 3), 'f4')
    for i, x in enumerate(p.tolist()):
        loc, _, t, _ = tree.find_nearest(Vector(x)); t = F[t]; A_, B_, C_ = P[t].astype(float); q = np.array(loc); v0, v1, v2 = B_ - A_, C_ - A_, q - A_; d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; den = max(d00 * d11 - d01 * d01, 1e-18); v = (d11 * d20 - d01 * d21) / den; y = (d00 * d21 - d01 * d20) / den; z = np.clip([1 - v - y, v, y], 0, 1); k[i] = t; w[i] = z / z.sum()
    tp, tf, _, _ = thin(TP, TF, b); np.savez(f'{W}/thin_{name}.npz', P=p, F=f, uv=u, sheet=s, k=k, w=w, TP=tp, TF=tf); print('THIN', name, len(f), 'triangles', len(p), 'corners, tongue', len(tf))
