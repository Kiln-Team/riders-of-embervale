# SPDX-License-Identifier: MIT
"""Preview frames of the clips, in Blender (blender -b [scene.blend] --python preview.py -- ...).

  make  horse.glb scene.blend            the model with flat colours, for quick frames
  shoot scene.blend clip.npz outdir      frames of one clip (a .npz of rigid moves: names, M[frame, joint, 4, 4], speed, fps, rider_*)
The ground is a grid that runs past at the clip's own speed, so a hoof that slides shows."""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

A = sys.argv[sys.argv.index("--") + 1:]
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # glTF (y up) -> Blender (z up)
COLOURS = {"Coat": (.20, .095, .05), "Hoof": (.05, .045, .04), "Eye": (.02, .01, .01), "Mouth": (.12, .06, .05), "Hair": (.025, .02, .02), "Leather": (.28, .13, .06),
           "Metal": (.42, .45, .50), "ClothTrim": (.75, .55, .2), "Cloth": (.5, .03, .03), "Brass": (.7, .5, .2), "Rider": (.25, .42, .30), "Skin": (.65, .45, .35)}


def make(glb, blend):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb)
    for o in list(bpy.data.objects):
        if o.type not in ("ARMATURE", "MESH") or (o.type == "MESH" and not o.vertex_groups):
            bpy.data.objects.remove(o)
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    for m in bpy.data.materials:
        key = next((k for k in ("ClothTrim", *COLOURS) if k in m.name), "Coat")
        m.use_nodes = False
        m.diffuse_color = (*COLOURS[key], 1)
        m.roughness = 0.6
    for im in list(bpy.data.images):
        bpy.data.images.remove(im)
    for o in bpy.data.objects:
        if o.type == "MESH":
            for p in o.data.polygons:
                p.use_smooth = True
            for a in list(o.data.color_attributes):
                o.data.color_attributes.remove(a)
    sc = bpy.context.scene
    m = bpy.data.materials.new("Ground"); m.diffuse_color = (.62, .64, .58, 1)
    d = bpy.data.materials.new("Dark"); d.diffuse_color = (.47, .50, .45, 1)
    # a chequered strip, one square a metre
    v, f, mi = [], [], []
    for i in range(-14, 15):
        for j in range(-5, 5):
            n = len(v)
            v += [(j, i, 0), (j + 1, i, 0), (j + 1, i + 1, 0), (j, i + 1, 0)]
            f.append((n, n + 1, n + 2, n + 3)); mi.append((i + j) % 2)
    me = bpy.data.meshes.new("Ground"); me.from_pydata(v, [], f); me.materials.append(m); me.materials.append(d)
    for p, k in zip(me.polygons, mi):
        p.material_index = k
    g = bpy.data.objects.new("Ground", me); sc.collection.objects.link(g)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.lens = 50
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "MATERIAL"; sh.show_shadows = True; sh.shadow_intensity = 0.35; sh.show_cavity = True
    sc.display.light_direction = (0.35, 0.45, 0.82)
    sh.background_type = "VIEWPORT"; sh.background_color = (.62, .68, .74)
    sc.view_settings.view_transform = "Standard"
    sc.display.render_aa = "8"
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)


VIEWS = {"side": ((1, 0, .10), 7.4, (0, -.25, 1.32)), "front": ((0, -1, .12), 8.6, (0, 0, 1.35)), "tq": ((.8, -.75, .28), 8.8, (0, 0, 1.30)), "back": ((-.62, .85, .3), 8.8, (0, 0, 1.3)),
         "left": ((1, 0, .10), 8.4, (0, 0, 1.3)), "right": ((-1, 0, .10), 8.4, (0, 0, 1.3)), "tqr": ((-.8, -.75, .28), 8.8, (0, 0, 1.30)), "backl": ((.62, .85, .3), 8.8, (0, 0, 1.3)),
         "wide": ((.8, -.62, .42), 13, (0, 0, .9)), "wider": ((-.8, -.62, .42), 13, (0, 0, .9)), "wideb": ((.62, .8, .42), 13, (0, 0, .9)), "above": ((.02, 0, 1), 13, (0, 0, 1)),
         "rider": ((1, -.12, .15), 5.2, (0, 0, 2.3)), "top": ((.02, 0, 1), 9, (0, 0, 1)), "legs": ((1, 0, .02), 6.2, (0, 0, .85)), "low": ((.9, -.55, .02), 8.4, (0, 0, 1.2)), "high": ((1, -.25, .08), 8.4, (0, -.2, 2.1)), "hands": ((.55, -.8, .45), 2.6, (0, -.3, 2.4)), "foot": ((.8, -.6, .12), 2.4, (.35, -.35, 1.6)), "seatback": ((.5, .85, .35), 3.2, (0, 0, 2.2)), "saddle": ((.95, -.35, .35), 3.4, (0, -.1, 2.35))}


def shoot(npz, out, views, frames, width):
    sc = bpy.context.scene
    d = np.load(npz, allow_pickle=True)
    M, names, speed, fps = d["M"], [str(n) for n in d["names"]], d["speed"], float(d["fps"])
    arms = [(o, "") for o in bpy.data.objects if o.type == "ARMATURE" and not o.name.startswith("Rider")]
    rig = arms[0][0]
    n = len(M) - 1
    idx = [round(i * n / frames) for i in range(frames)] if isinstance(frames, int) else frames
    sc.render.resolution_x = width; sc.render.resolution_y = int(width * .72); sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 88
    cam = sc.camera
    rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
    inv = rig.matrix_world.inverted()
    root = rig.data.bones["root"]
    ground = bpy.data.objects["Ground"]
    rider = bpy.data.objects.get("Rider")
    if rider is not None:
        rider.hide_render = "rider_v" not in d
    Path(out).mkdir(parents=True, exist_ok=True)
    for vi, view in enumerate(views):
        dr, dist, tgt = VIEWS[view]
        dr, tgt = Vector(dr).normalized(), Vector(tgt)
        cam.location = tgt + dr * dist
        cam.rotation_euler = (-dr).to_track_quat("-Z", "Y").to_euler()
        for i, k in enumerate(idx):
            t = k / fps
            D = {nm: C @ Matrix(M[k][j].tolist()) @ C.inverted() for j, nm in enumerate(names)}
            Pr = inv @ D["root"] @ rig.matrix_world @ rest["root"]
            rig.pose.bones["root"].matrix = Pr
            for b in rig.pose.bones:
                if b.name == "root":
                    continue
                P = inv @ D.get(b.name, Matrix()) @ rig.matrix_world @ rest[b.name]
                # flat rig: straight from the parent's pose, without waiting for an update per bone
                rel = rest["root"].inverted() @ rest[b.name]
                b.matrix_basis = rel.inverted() @ Pr.inverted() @ P
            # the grid passes under the horse: speed is (left, forward, turn) in m/s and degrees/s, or per-frame offsets
            if "ground" in d:
                gx, gz, gy = d["ground"][k]
            else:
                gx, gz, gy = -speed[0] * t, -speed[1] * t, -speed[2] * t
            ground.location = ((gx % 2.0), -(gz % 2.0), -0.004)
            ground.rotation_euler = (0, 0, math.radians(gy))
            if rider is not None and "rider_v" in d:
                me = rider.data
                v = d["rider_v"][k]
                me.vertices.foreach_set("co", np.column_stack([v[:, 0], -v[:, 2], v[:, 1]]).astype(np.float32).ravel())
                me.update()
            sc.render.filepath = f"{out}/{view}_{i:03d}.jpg"
            bpy.ops.render.render(write_still=True)


if A[0] == "make":
    make(A[1], A[2])
else:
    fr = A[4]
    shoot(A[1], A[2], A[3].split(","), int(fr) if "," not in fr else [int(x) for x in fr.split(",")], int(A[5]) if len(A) > 5 else 480)
