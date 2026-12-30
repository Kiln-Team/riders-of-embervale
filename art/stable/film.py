# SPDX-License-Identifier: MIT
"""A film of the animals at the stable's pieces, in plain colours (Blender, on the Mac).  film.py -- SHOT.npz OUT [every] [only,these,pictures]
SHOT.npz: names, M (frame, joint, 4, 4: rigid moves out of the rest pose, y up), fps, model, props (json: [[glb, x, y, z, turn], ...]), eye, look, lens, lift; colours (json: {part of a material's name: [r, g, b]}). Writes OUT.mp4 frames as OUT/00001.jpg.
A second animal beside the first: model2, names2, M2 (as many frames), at2: x, z, turn, size."""
import json, sys
from pathlib import Path
import bpy
import numpy as np
from mathutils import Matrix, Vector
A = sys.argv[sys.argv.index("--") + 1:]; d = np.load(A[0]); out = Path(A[1]); every = int(A[2]) if len(A) > 2 else 1; only = [int(v) for v in A[3].split(",")] if len(A) > 3 else None
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1))); Ci = C.inverted(); base = Path(A[0]).parent
COLOURS = dict(Coat=(.23, .11, .06), Hoof=(.05, .045, .04), Eye=(.01, .008, .008), Mouth=(.13, .07, .06), Hair=(.03, .023, .02), Tuft=(.05, .035, .03), Leather=(.20, .09, .045), Steel=(.36, .39, .43), Brass=(.55, .38, .14), Cloth=(.33, .035, .035), AR_Main=(.36, .36, .38), AR_Soft=(.25, .07, .06), AR_Fine=(.55, .42, .18),
               straw_tufts=(.62, .47, .20), straw=(.55, .41, .17), water_trough=(.20, .125, .07))
COLOURS = {**(own := json.loads(str(d["colours"])) if "colours" in d else {}), **{k: v for k, v in COLOURS.items() if k not in own}}
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def load(path):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=str(base / path)); return [o for o in bpy.data.objects if o not in before]
def animal(path):
    new = load(path); rig = next(o for o in new if o.type == "ARMATURE")
    for o in new:
        if o.type == "MESH" and not o.vertex_groups: bpy.data.objects.remove(o)
    if rig.animation_data: rig.animation_data_clear()
    return rig
rigs = [(animal(str(d["model"])), "", Matrix())]
if "model2" in d: x, z, turn, size = (float(v) for v in d["at2"]); rigs.append((animal(str(d["model2"])), "2", Matrix.Translation((x, -z, 0)) @ Matrix.Rotation(np.radians(turn), 4, "Z") @ Matrix.Scale(size, 4)))
for q in json.loads(str(d["props"])):
    e = bpy.data.objects.new("at", None); sc.collection.objects.link(e); e.location = (q[1], -q[3], q[2]); e.rotation_euler = (0, 0, np.radians(q[4]))
    for o in load(q[0]):
        if o.parent is None: o.parent = e
for m in bpy.data.materials:
    k = next((k for k in COLOURS if k in m.name), None); m.diffuse_color = (*COLOURS.get(k, (.4, .4, .4)), 1); m.roughness = .7; m.metallic = 0
me = bpy.data.meshes.new("Ground"); me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)]); m = bpy.data.materials.new("Ground"); m.diffuse_color = (.30, .33, .25, 1); me.materials.append(m); g = bpy.data.objects.new("Ground", me); sc.collection.objects.link(g)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = float(d["lens"]); cv = lambda p: Vector((p[0], -p[2], p[1])); E, L = cv(d["eye"]), cv(d["look"]); cam.location = E; cam.rotation_euler = (L - E).to_track_quat("-Z", "Y").to_euler()
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "MATERIAL"; sh.show_shadows = True; sh.shadow_intensity = .45; sh.show_cavity = True; sh.cavity_type = "BOTH"; sh.background_type = "VIEWPORT"; sh.background_color = (.45, .50, .55); sc.display.render_aa = "8"; sc.display.light_direction = (.45, .35, .82)
sc.render.resolution_x, sc.render.resolution_y = 1280, 720; sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 90; sc.view_settings.view_transform = "Standard"
lift = Matrix.Translation((0, 0, float(d["lift"]))); bodies = [(rig, {b.name: b.matrix_local.copy() for b in rig.data.bones}, rig.matrix_world.inverted(), [str(n) for n in d["names" + k]], d["M" + k], rig.matrix_world.copy(), at) for rig, k, at in rigs]
out.mkdir(parents=True, exist_ok=True)
for i in only if only else range(0, len(d["M"]), every):
    for rig, rest, inv, names, M, W, at in bodies:
        D = {n: C @ Matrix(M[i][j].tolist()) @ Ci for j, n in enumerate(names)}
        P = {n: inv @ D.get(n, Matrix()) @ W @ rest[n] for n in rest}
        for b in rig.pose.bones:
            b.matrix_basis = (rest[b.parent.name].inverted() @ rest[b.name]).inverted() @ P[b.parent.name].inverted() @ P[b.name] if b.parent else rest[b.name].inverted() @ P[b.name]
        rig.matrix_world = lift @ at @ W
    sc.render.filepath = str(out / f"{i // every if not only else i:05d}.jpg"); bpy.ops.render.render(write_still=True)
