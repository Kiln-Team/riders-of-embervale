# SPDX-License-Identifier: MIT
"""Stills of the gryphon (or of anything in the film's npz form) in plain clay light:

  blender -b --factory-startup --python-exit-code 1 --python art/gryphon/look.py -- FILE.npz OUT_PREFIX view [view ...]        [SIZE=1400x900 SAMPLES=48 PAINT=0 CLEAR=0]

A view is a name out of VIEWS, or eye=x,y,z:target=x,y,z:lens=50. Parts are drawn in their .colour, or by .rgb (one colour a corner). With `M` [joints, 4, 4] in the file (moves from rest) it stands in that pose."""
import os
import sys

import bpy
import numpy as np

VIEWS = {"side": ((9.5, 1.6, -.35), (0, 1.45, -.75), 60), "front": ((0, 1.9, 9), (0, 1.6, 0), 70), "back": ((0, 1.9, -10), (0, 1.5, 0), 70), "top": ((0, 11, -.6), (0, 0, -.75), 62), "q": ((5.6, 2.6, 5.6), (0, 1.45, -.3), 60),
         "qback": ((5.2, 2.7, -6.4), (0, 1.35, -.6), 60), "low": ((3.6, .7, 4.6), (0, 1.35, .2), 50), "head": ((1.9, 2.55, 2.75), (0, 2.42, 1.42), 85), "headside": ((2.6, 2.45, 1.45), (0, 2.42, 1.42), 80), "headfront": ((0.35, 2.45, 3.9), (0, 2.42, 1.42), 85),
         "foot": ((1.35, .62, 1.75), (.30, .10, .86), 60), "footside": ((1.9, .30, .86), (.30, .16, .84), 60), "paw": ((1.5, .5, -.3), (.28, .14, -1.02), 60), "chest": ((2.2, 1.7, 4.0), (0, 1.6, .9), 60), "breast": ((0, 1.6, 5), (0, 1.55, .9), 60), "ref": ((6.6, 1.7, 2.6), (0, 1.55, -.55), 52),
         "hip": ((4.2, 1.5, -2.4), (.1, 1.0, -1.0), 60), "belly": ((3.2, .35, .2), (0, 1.0, -.1), 40)}
file, out, *views = sys.argv[sys.argv.index("--") + 1:]
W, H = map(int, os.environ.get("SIZE", "1400x900").split("x"))
q = np.load(file, allow_pickle=True)
s = bpy.context.scene
for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob)
flip = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)                                   # y up, z ahead -> Blender
parts = [k[:-2] for k in q.files if k.endswith(".P")]
hide = set(os.environ.get("HIDE", "").split(","))


def painted(me, m, b, q, k):
    """A part of the finished model (show.py): .UV and the files of its pictures .albedo .normal .orm; its corners' colours .rgb over them."""
    if k + ".UV" not in q.files or k + ".albedo" not in q.files:
        return
    F = q[k + ".F"]
    at = me.uv_layers.new(name="uv")
    uv = q[k + ".UV"][F.ravel()].astype("f4")
    uv[:, 1] = 1 - uv[:, 1]
    at.data.foreach_set("uv", uv.ravel())
    t, link = m.node_tree.nodes, m.node_tree.links.new

    def picture(what, data):
        n = t.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(str(q[f"{k}.{what}"]), check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    a = picture("albedo", False)
    out = a.outputs["Color"]
    if k + ".rgb" in q.files:
        x, c = t.new("ShaderNodeMix"), next(n for n in t if n.type == "VERTEX_COLOR")
        x.data_type, x.blend_type = "RGBA", "MULTIPLY"
        x.inputs[0].default_value = 1
        link(out, x.inputs[6]), link(c.outputs[0], x.inputs[7])
        out = x.outputs[2]
    link(out, b.inputs["Base Color"])
    if k + ".cut" in q.files:
        g = t.new("ShaderNodeMath")
        g.operation, g.inputs[1].default_value = "GREATER_THAN", .45
        link(a.outputs["Alpha"], g.inputs[0]), link(g.outputs[0], b.inputs["Alpha"])
    if k + ".glow" in q.files:
        link(picture("glow", False).outputs["Color"], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = float(q[k + ".bright"])
    if k + ".normal" in q.files:
        n, v = picture("normal", True), t.new("ShaderNodeNormalMap")
        v.uv_map = "uv"
        link(n.outputs["Color"], v.inputs["Color"]), link(v.outputs[0], b.inputs["Normal"])
    if k + ".orm" in q.files:
        o, p = picture("orm", True), t.new("ShaderNodeSeparateColor")
        link(o.outputs["Color"], p.inputs[0]), link(p.outputs[1], b.inputs["Roughness"]), link(p.outputs[2], b.inputs["Metallic"])


for k in parts:
    if k in hide:
        continue
    P, F = q[k + ".P"].astype(float), q[k + ".F"]
    if "M" in q.files and k + ".J" in q.files:
        B = np.einsum("pj,pjab->pab", q[k + ".W"].astype(float), q["M"][q[k + ".J"].astype(int)])
        P = np.einsum("pab,pb->pa", B[:, :3, :3], P) + B[:, :3, 3]
    me = bpy.data.meshes.new(k)
    me.from_pydata(flip(P), [], F.tolist())
    me.update()
    me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
    m = bpy.data.materials.new(k)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    col = tuple(float(v) for v in q[k + ".colour"]) if k + ".colour" in q.files else (.27, .26, .245)
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Roughness"].default_value = float(q[k + ".rough"]) if k + ".rough" in q.files else {"eye": .08, "claw": .35, "beak": .38, "metal": .3}.get(k, .75)
    if k + ".rgb" in q.files:
        a = me.color_attributes.new("rgb", "FLOAT_COLOR", "POINT")
        a.data.foreach_set("color", np.c_[q[k + ".rgb"], np.ones(len(P))].astype("f4").ravel())
        n = m.node_tree.nodes.new("ShaderNodeVertexColor")
        n.layer_name = "rgb"
        m.node_tree.links.new(n.outputs[0], b.inputs["Base Color"])
    painted(me, m, b, q, k)
    me.materials.append(m)
    ob = bpy.data.objects.new(k, me)
    s.collection.objects.link(ob)
me = bpy.data.meshes.new("ground")
me.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)])
g = bpy.data.materials.new("ground")
g.use_nodes = True
next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (.36, .37, .38, 1)
me.materials.append(g)
if not os.environ.get("NOGROUND"):
    s.collection.objects.link(bpy.data.objects.new("ground", me))
w = bpy.data.worlds.new("w")
w.use_nodes = True
next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (.42, .46, .52, 1)
next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[1].default_value = .45
s.world = w
for at, power, size, col in (((6, -7, 9), 900, 4, (1, .95, .88)), ((-8, -3, 5), 260, 6, (.8, .88, 1)), ((3, 9, 6), 420, 5, (1, .97, .92))):
    L = bpy.data.lights.new("l", "AREA")
    L.energy, L.size, L.color = power, size, col
    o = bpy.data.objects.new("l", L)
    o.location = at
    o.rotation_euler = (__import__("mathutils").Vector((0, 0, 1.4)) - __import__("mathutils").Vector(at)).to_track_quat("-Z", "Y").to_euler()
    s.collection.objects.link(o)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
s.collection.objects.link(cam)
s.camera = cam
s.render.engine = "CYCLES"
p = bpy.context.preferences.addons["cycles"].preferences
for kind in ("OPTIX", "CUDA"):
    try:
        p.compute_device_type = kind
        p.get_devices()
        break
    except TypeError:
        pass
for d in p.devices:
    d.use = d.type != "CPU"
s.cycles.device = "GPU"
s.cycles.samples = int(os.environ.get("SAMPLES", 20))
s.cycles.use_denoising = True
s.cycles.max_bounces = 4
s.render.resolution_x, s.render.resolution_y = W, H
CLEAR = bool(os.environ.get("CLEAR"))                                                         # nothing behind it: a png with an alpha (portrait.py)
s.render.image_settings.file_format = "PNG" if CLEAR else "JPEG"
s.render.image_settings.quality = 90
if CLEAR:
    s.render.film_transparent, s.render.image_settings.color_mode = True, "RGBA"
s.view_settings.view_transform = "Standard" if os.environ.get("PAINT") else s.view_settings.view_transform
from mathutils import Vector  # noqa: E402
for v in views:
    if v in VIEWS:
        eye, to, lens = VIEWS[v]
        name = v
    else:
        name, _, rest = v.partition(":")
        d = dict(x.split("=") for x in rest.split(":"))
        eye, to, lens = [float(x) for x in d["eye"].split(",")], [float(x) for x in d["to"].split(",")], float(d.get("lens", 60))
    e, t = Vector((eye[0], -eye[2], eye[1])), Vector((to[0], -to[2], to[1]))
    cam.location, cam.data.lens = e, lens
    cam.rotation_euler = (t - e).to_track_quat("-Z", "Y").to_euler()
    s.render.filepath = f"{out}{name}.{'png' if CLEAR else 'jpg'}"
    bpy.ops.render.render(write_still=True)
