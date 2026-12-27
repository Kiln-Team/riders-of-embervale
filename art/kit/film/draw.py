# SPDX-License-Identifier: MIT
"""Draws a scene (scene.py) with Blender's quick engine, both views of every picture:

  blender -b --factory-startup --python-exit-code 1 --python draw.py -- <scene.npz> <folder of the pictures> [seconds at most] [every n-th]

Pictures that are there already are left alone, so a run that had to stop goes on where it was. Last line: LEFT <how many are missing>.
Env: SIZE, SAMPLES, NICE, VIEWS ("side eyes"), PART (0/3: every third picture, for three of them side by side)."""
import math
import os
import shutil
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

scene, out, *more = sys.argv[sys.argv.index("--") + 1:]
most, step = float(more[0]) if more else 1e9, int(more[1]) if len(more) > 1 else 1
W, H = map(int, os.environ.get("SIZE", "1280 720").split())
T0 = time.time()
q = np.load(scene)
Z = lambda p: np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1)
os.makedirs(out, exist_ok=True)
for old in os.listdir(os.path.dirname(os.path.abspath(out))):          # pictures of an older scene of the same animal
    if "-" in os.path.basename(out) and old != os.path.basename(out) and old.rsplit("-", 1)[0] == os.path.basename(out).rsplit("-", 1)[0]:
        shutil.rmtree(os.path.join(os.path.dirname(os.path.abspath(out)), old))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        sc.render.engine = e
        break
    except TypeError:
        pass
ev = sc.eevee
ev.taa_render_samples = int(os.environ.get("SAMPLES", 10))
for k, v in dict(use_raytracing=False, use_shadows=True, shadow_ray_count=1, shadow_step_count=6, use_volumetric_shadows=False).items():
    if hasattr(ev, k):
        setattr(ev, k, v)
if os.environ.get("NICE"):                                             # light that comes back from the ground and stays out of corners: for a big card
    ev.use_raytracing, ev.use_fast_gi, ev.fast_gi_method = True, True, "GLOBAL_ILLUMINATION"
    ev.ray_tracing_options.trace_max_roughness = 0.0
    ev.fast_gi_ray_count, ev.fast_gi_step_count, ev.fast_gi_distance = 3, 8, 3.0
    ev.shadow_ray_count = 2
    sc.view_settings.exposure = .55
sc.render.resolution_x, sc.render.resolution_y = W, H
im = sc.render.image_settings
im.file_format, im.quality = "JPEG", 94
sc.view_settings.view_transform = "AgX"


def material(name, colour, rough=.85):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*[float(c) for c in colour], 1)
    b.inputs["Roughness"].default_value = rough
    return m, b


def ground():
    """Squares of a metre, a little uneven in tone: a foot that slides shows on them."""
    m, b = material("ground", (.2, .2, .2), .95)
    N, L = m.node_tree.nodes, m.node_tree.links
    g, c, n, x = (N.new("ShaderNode" + k) for k in ("NewGeometry", "TexChecker", "TexNoise", "Mix"))
    L.new(g.outputs["Position"], c.inputs["Vector"])
    L.new(g.outputs["Position"], n.inputs["Vector"])
    c.inputs["Scale"].default_value = 1.0
    c.inputs["Color1"].default_value, c.inputs["Color2"].default_value = (.23, .21, .17, 1), (.165, .155, .125, 1)
    n.inputs["Scale"].default_value = 3.0
    n.inputs["Detail"].default_value = 6
    x.data_type = "RGBA"
    x.blend_type = "MULTIPLY"
    s = [i for i in x.inputs if i.type == "RGBA"][-2:]
    x.inputs[0].default_value = .35
    L.new(c.outputs[0], s[0])
    L.new(n.outputs[0], s[1])
    L.new([o for o in x.outputs if o.type == "RGBA"][0], b.inputs["Base Color"])
    return m


def mesh(name, P, F, mat):
    P, F = Z(np.asarray(P, float)), np.asarray(F)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(P))
    me.vertices.foreach_set("co", P.astype("f4").ravel())
    n = F.shape[1]
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.astype("i4").ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, n, "i4"))
    me.polygons.foreach_set("use_smooth", np.full(len(F), name not in ("stones", "ground")))
    me.materials.append(mat)
    me.update(calc_edges=True)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


wo = bpy.data.worlds.new("w")
sc.world = wo
wo.use_nodes = True
bg = next(n for n in wo.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value, bg.inputs[1].default_value = (.52, .60, .70, 1), .62 if os.environ.get("NICE") else .75
su = bpy.data.lights.new("sun", "SUN")
su.energy, su.angle, su.color = 3.4, math.radians(2.0), (1, .93, .84)
so = bpy.data.objects.new("sun", su)
so.rotation_euler = Vector(Z(np.array([.55, .80, -.25])).tolist()).to_track_quat("Z", "Y").to_euler()
sc.collection.objects.link(so)
mesh("ground", [(-600, 0, -600), (600, 0, -600), (600, 0, 600), (-600, 0, 600)], [(0, 3, 2, 1)], ground())
mesh("stones", q["stones.P"], q["stones.F"], material("stones", (.24, .235, .22))[0])
parts = []
for k in sorted({k[:-2] for k in q.files if k.endswith(".J")}):
    m = material(k, q[f"{k}.colour"], .35 if k == "eye" else .8)[0]
    P, J, w, F = q[f"{k}.P"], q[f"{k}.J"].astype(int), q[f"{k}.W"].astype("f4"), q[f"{k}.F"]
    obs = [mesh(k, P, F, m)]
    if f"{k}.head" in q.files:                              # and once more without its head
        obs.append(mesh(k + " headless", P, F[~q[f"{k}.head"]], m))
    parts.append((P, J, w, obs))
cam = bpy.data.cameras.new("c")
co = bpy.data.objects.new("c", cam)
sc.collection.objects.link(co)
sc.camera = co
cam.clip_start, cam.clip_end, cam.sensor_fit = .05, 1500, "HORIZONTAL"
bones, views = q["bones"], {v: q[v].astype(float) for v in os.environ.get("VIEWS", "side eyes").split()}
name = lambda v, i: f"{out}/{v}-{i:05d}.jpg"
todo = [i for i in range(0, len(bones), step) if not all(os.path.exists(name(v, i)) for v in views)]
part, parts_ = map(int, os.environ.get("PART", "0/1").split("/"))
todo = [i for i in todo if i // step % parts_ == part]
print("READY", round(time.time() - T0, 1), "s,", len(todo), "pictures to draw", flush=True)
T1, done = time.time(), 0
for i in todo:
    if time.time() - T0 > most:
        break
    for P, J, w, obs in parts:
        M = np.einsum("pk,pkab->pab", w, bones[i][J])
        X = Z(np.einsum("pab,pb->pa", M[:, :, :3], P) + M[:, :, 3]).astype("f4").ravel()
        for ob in obs:
            ob.data.vertices.foreach_set("co", X)
            ob.data.update()
    for v, C in views.items():
        for *_, obs in parts:
            if len(obs) == 2:
                obs[0].hide_render, obs[1].hide_render = v == "eyes", v != "eyes"
        c = C[i]
        e, at = Vector(Z(c[:3]).tolist()), Vector(Z(c[3:6]).tolist())
        z = (e - at).normalized()
        x = Vector((0, 0, 1)).cross(z).normalized()
        y = z.cross(x)
        co.matrix_world = Matrix(((x.x, y.x, z.x, e.x), (x.y, y.y, z.y, e.y), (x.z, y.z, z.z, e.z), (0, 0, 0, 1))) @ Matrix.Rotation(math.radians(c[7]), 4, "Z")
        cam.angle_x = math.radians(c[6])
        sc.render.filepath = f"{out}/part{part}.jpg"
        bpy.ops.render.render(write_still=True)
        os.replace(f"{out}/part{part}.jpg", name(v, i))
    done += 1
print("DREW", done, "in", round(time.time() - T1), "s,", round((time.time() - T1) / max(done, 1), 3), "s each for both views")
print("LEFT", len(todo) - done, flush=True)
