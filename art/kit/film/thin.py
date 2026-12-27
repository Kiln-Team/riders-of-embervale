# SPDX-License-Identifier: MIT
"""A film's animal with far fewer triangles, the same joints and the same parts: to look at a movement quickly, and for a film in clay.

  blender -b --factory-startup --python-exit-code 1 --python art/kit/film/thin.py -- <animal.npz> <out.npz> [part=triangles ...]

Every corner that is left takes its joints and weights from the nearest corner of the fine mesh. Parts that aren't named stay as they are; part=0 leaves one out."""
import sys

import bpy
import numpy as np
from mathutils.kdtree import KDTree

COLOURS = dict(clay=(.27, .26, .245), eye=(.03, .025, .02), horn=(.20, .27, .13), claw=(.10, .09, .085), shell=(.37, .35, .30), snag=(.26, .20, .14), lid=(.24, .23, .215), rim=(.05, .04, .035))
src, out, *more = sys.argv[sys.argv.index("--") + 1:]
want = {k: int(v) for k, v in (m.split("=") for m in more)}
q = np.load(src)
z = {k: q[k] for k in ("names", "head", "tip", "parent", "seat")}


def fewer(P, F, n):
    me = bpy.data.meshes.new("m")
    me.vertices.add(len(P))
    me.vertices.foreach_set("co", P.astype("f4").ravel())
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.astype("i4").ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, 3, "i4"))
    me.update(calc_edges=True)
    ob = bpy.data.objects.new("m", me)
    bpy.context.scene.collection.objects.link(ob)
    m = ob.modifiers.new("d", "DECIMATE")
    m.ratio, m.use_collapse_triangulate = n / len(F), True
    e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    X, T = np.empty(len(e.vertices) * 3, "f4"), np.empty(len(e.loops), "i4")
    e.vertices.foreach_get("co", X)
    e.loops.foreach_get("vertex_index", T)
    bpy.data.objects.remove(ob)
    return X.reshape(-1, 3), T.reshape(-1, 3)


for k in sorted({k[:-2] for k in q.files if k.endswith(".J")}):
    P, F, J, W = (q[f"{k}.{c}"] for c in "PFJW")
    n = want.get(k, len(F))
    if not n:
        continue
    if n < len(F):
        X, F = fewer(P, F, n)
        t = KDTree(len(P))
        for i, p in enumerate(P):
            t.insert(p, i)
        t.balance()
        near = np.array([t.find(p)[1] for p in X])
        P, J, W = X, J[near], W[near]
    z |= {f"{k}.P": P.astype("f4"), f"{k}.F": F.astype("i4"), f"{k}.J": J, f"{k}.W": W, f"{k}.colour": np.array(COLOURS.get(k, (.27, .26, .245)))}
    print(k, len(P), "corners,", len(F), "triangles", flush=True)
np.savez_compressed(out, **z)
