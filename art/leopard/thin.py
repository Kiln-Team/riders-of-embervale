# SPDX-License-Identifier: MIT
"""Makes meshes coarser, in Blender: blender -b --factory-startup --python-exit-code 1 --python thin.py -- IN.npz OUT.npz
IN: for every part K.P, K.F, K.keep (0 to 1 a corner: where it stays fine), K.goal (triangles; several = each level out of the one before), and K.UV [triangles, 3, 2] where it has one -> K.0.P, K.0.F (K.0.UV), K.1.P ..."""
import sys

import bpy
import numpy as np

src, out = sys.argv[sys.argv.index("--") + 1:][:2]
q, r = np.load(src), {}


def mesh(P, F, UV=None):
    me = bpy.data.meshes.new("m")
    me.vertices.add(len(P))
    me.vertices.foreach_set("co", np.asarray(P, "f4").ravel())
    me.loops.add(3 * len(F))
    me.loops.foreach_set("vertex_index", np.asarray(F, "i4").ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, 3 * len(F), 3, dtype="i4"))
    if UV is not None:
        me.uv_layers.new(name="uv").data.foreach_set("uv", np.asarray(UV, "f4").ravel())
    me.update(calc_edges=True)
    return me


def arrays(me):
    me.calc_loop_triangles()
    P = np.empty(3 * len(me.vertices), "f4")
    me.vertices.foreach_get("co", P)
    F, L = np.empty(3 * len(me.loop_triangles), "i4"), np.empty(3 * len(me.loop_triangles), "i4")
    me.loop_triangles.foreach_get("vertices", F), me.loop_triangles.foreach_get("loops", L)
    UV = None
    if me.uv_layers:
        UV = np.empty(2 * len(me.loops), "f4")
        me.uv_layers[0].data.foreach_get("uv", UV)
        UV = UV.reshape(-1, 2)[L].reshape(-1, 3, 2)
    return P.reshape(-1, 3), F.reshape(-1, 3), UV


for k in sorted({n[:-2] for n in q.files if n.endswith(".P")}):
    P, F, keep, UV = q[k + ".P"], q[k + ".F"], q[k + ".keep"], q[k + ".UV"] if k + ".UV" in q.files else None
    for i, goal in enumerate(np.atleast_1d(q[k + ".goal"])):
        if goal < len(F):
            ob = bpy.data.objects.new("o", mesh(P, F, UV))
            bpy.context.scene.collection.objects.link(ob)
            g = ob.vertex_groups.new(name="thin")
            w = np.round(1 - .97 * keep, 2)
            for v in np.unique(w):
                g.add(np.flatnonzero(w == v).tolist(), float(v), "REPLACE")
            m = ob.modifiers.new("d", "DECIMATE")
            m.use_collapse_triangulate, m.ratio, m.vertex_group, m.vertex_group_factor = True, float(goal) / len(F), "thin", 1.0
            P1, F, UV = arrays(bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())))
            bpy.data.objects.remove(ob)
            from mathutils.kdtree import KDTree
            t = KDTree(len(P))
            for j, p in enumerate(P):
                t.insert(p, j)
            t.balance()
            keep = keep[[t.find(p)[1] for p in P1]]
            P = P1
        r[f"{k}.{i}.P"], r[f"{k}.{i}.F"] = P, F
        if UV is not None:
            r[f"{k}.{i}.UV"] = UV
        print("THIN", k, i, len(F), "triangles", len(P), "corners", flush=True)
np.savez(out, **r)
