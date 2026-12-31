# SPDX-License-Identifier: MIT
"""Grey pictures of the salamander's clay, beside our horse if wanted.

  blender -b --factory-startup --python art/salamander/see.py -- <film.npz> <folder> <view,view,...> [--horse [x z]] [--slope pitch lean] [--size 1500 1000] [--samples 48] [--pose <pose.npz>] [--paint <lod.npz> <pictures>] [--glow 1]

Views: side, front, back, top, three, head, face, below, hand, hind, near; besides the horse: bside, bfront, bback, btop, bthree; on a slope (its nose down `pitch` degrees, the rock leaning `lean` degrees
to its left): slope, slopetop. pose.npz: names, M (joint, 4, 4): moves from the pose of rest. --paint: the game's mesh with paint.py's pictures instead of the clay; --glow: how hard its fire burns. --camera: where it stands, what it looks at, its angle. --clear: nothing behind the animal."""
import argparse
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art"))
from kit import glb  # noqa: E402
from kit.film import figure  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("film"), ap.add_argument("out"), ap.add_argument("views")
ap.add_argument("--horse", type=float, nargs="*"), ap.add_argument("--slope", type=float, nargs=2), ap.add_argument("--rider", action="store_true")
ap.add_argument("--size", type=int, nargs=2, default=[1000, 640]), ap.add_argument("--samples", type=int, default=20), ap.add_argument("--pose"), ap.add_argument("--tag", default="")
ap.add_argument("--paint", nargs=2), ap.add_argument("--tack"), ap.add_argument("--camera", type=float, nargs=7), ap.add_argument("--glow", type=float, default=1.0), ap.add_argument("--dusk", type=float, default=1.0), ap.add_argument("--clear", action="store_true")
o = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
cp = bpy.context.preferences.addons["cycles"].preferences
for kind in ("OPTIX", "CUDA"):
    try:
        cp.compute_device_type = kind
        cp.get_devices()
        for d in cp.devices:
            d.use = d.type == kind
        sc.cycles.device = "GPU"
        break
    except Exception as e:  # noqa: BLE001
        print(kind, e)
sc.cycles.samples, sc.cycles.use_denoising = o.samples, True
sc.render.resolution_x, sc.render.resolution_y = o.size
sc.view_settings.view_transform, sc.view_settings.look = "AgX", "AgX - Medium High Contrast"


def material(name, colour, rough=.5, coat=0.):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (*colour, 1), rough
    if "Coat Weight" in b.inputs:
        b.inputs["Coat Weight"].default_value = coat
    return m


def tilt(P):
    """The rock's slope, for everything that stands on it."""
    if not o.slope:
        return P
    a, b = map(math.radians, o.slope)
    X = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    Z = np.array([[math.cos(b), math.sin(b), 0], [-math.sin(b), math.cos(b), 0], [0, 0, 1]])
    return P @ (Z @ X).T + [0, 2.2, 0]


def mesh(name, P, F, m, at=(0, 0, 0)):
    P = tilt(np.asarray(P, float) + at)
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.c_[P[:, 0], -P[:, 2], P[:, 1]].tolist(), [], np.asarray(F).tolist())
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


q = np.load(o.film)
names = [str(n) for n in q["names"]]
M = None
if o.pose:
    p = np.load(o.pose)
    M = np.tile(np.eye(4), (len(names), 1, 1))
    for n, m in zip(p["names"], p["M"]):
        if str(n) in names:
            M[names.index(str(n))] = m
def painted(group, folder):
    """The game's material: colour, normal, occlusion with roughness, and the glow times how hard it burns."""
    m = material(group, (1, 1, 1))
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def picture(what, data=False):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(f"{folder}/{group}_{what}.png")
        n.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        return n.outputs[0]
    nt.links.new(picture("albedo"), b.inputs["Base Color"])
    parts = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(picture("orm", True), parts.inputs[0])
    nt.links.new(parts.outputs[1], b.inputs["Roughness"])
    n = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(picture("normal", True), n.inputs["Color"])
    nt.links.new(n.outputs[0], b.inputs["Normal"])
    nt.links.new(parts.outputs[2], b.inputs["Metallic"])
    if Path(f"{folder}/{group}_glow.png").exists():
        nt.links.new(picture("glow"), b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = o.glow
        m.cycles.emission_sampling = "NONE"                                                             # else a hundred thousand glowing triangles take the sun's samples away
    return m


COLOUR = dict(clay=((.34, .33, .31), .42, .25), eye=((.035, .03, .025), .08, .6), lid=((.31, .30, .28), .42, .25), rim=((.22, .20, .19), .3, .4))
parts = [(k, g) for g in ([np.load(o.paint[0]) if o.paint else q] + ([np.load(o.tack)] if o.tack else [])) for k in sorted({f[:-2] for f in g.files if f.endswith(".J")})]
for k, g in parts:
    P = g[k + ".P"].astype(float)
    if M is not None:
        B = np.einsum("pk,pkab->pab", g[k + ".W"].astype(float), M[g[k + ".J"].astype(int)])
        P = np.einsum("pab,pb->pa", B[:, :3, :3], P) + B[:, :3, 3]
    ob = mesh(k, P, g[k + ".F"], painted(k, o.paint[1]) if o.paint and Path(f"{o.paint[1]}/{k}_albedo.png").exists() else material(k, *COLOUR.get(k, ((.3, .3, .3), .5, 0))))
    if k + ".uv" in g.files:
        ob.data.uv_layers.new(name="uv").data.foreach_set("uv", g[k + ".uv"][np.asarray(g[k + ".F"]).ravel()].astype("f4").ravel())
        N = g[k + ".N"].astype(float)
        if M is not None:
            N = np.einsum("pab,pb->pa", B[:, :3, :3], N)
        ob.data.normals_split_custom_set_from_vertices(np.c_[N[:, 0], -N[:, 2], N[:, 1]].tolist())
if o.rider:
    import json
    seat = json.loads((ROOT / "packs/heights" / "mounts/drafts/salamander.json").read_text())["seat"]
    for (P, F), c in ((figure.sitting(seat), (.16, .23, .34)), (figure.pad(seat), (.17, .10, .06))):
        if M is not None:
            i = names.index("seat")
            P = P @ M[i, :3, :3].T + M[i, :3, 3]
        mesh("rider", P, F, material("r", c, .7))
if o.horse is not None:
    place = (o.horse[0], 0, o.horse[1]) if o.horse else (3.0, 0, 0)
    doc, blob = glb.read(str(ROOT / "models/warhorse.glb"))
    for me in doc["meshes"]:
        for p in me["primitives"]:
            mesh("horse", glb.numbers(doc, blob, p["attributes"]["POSITION"], False), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3), material("h", (.30, .28, .25), .6), place)
    P, F = figure.rider()
    mesh("rider2", P, F, material("r2", (.16, .23, .34), .7), place)
low = -6 if o.slope else 0
if o.slope:
    n, rng = 90, np.random.default_rng(8)                                                          # rock: a sheet with low waves and steps, flat where the animal stands
    x, z = np.meshgrid(np.linspace(-9, 9, n), np.linspace(-9, 9, n), indexing="ij")
    y = -.012 - np.clip(np.hypot(x / 1.3, (z + .6) / 3.4) - 1, 0, 1) * (.10 + .10 * np.sin(1.7 * x + .6 * z) * np.cos(1.1 * z - .5 * x) + .05 * rng.standard_normal(x.shape))
    i = np.arange(n * n).reshape(n, n)
    mesh("rock", np.c_[x.ravel(), y.ravel(), z.ravel()], np.concatenate([np.c_[i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel()], np.c_[i[:-1, :-1].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()]]), material("rock", (.20, .19, .185), .85))
g = bpy.data.meshes.new("ground")
g.from_pydata([(-60, -60, low), (60, -60, low), (60, 60, low), (-60, 60, low)], [], [(0, 1, 2, 3)])
g.materials.append(material("ground", (.23, .22, .21), .9))
sc.collection.objects.link(bpy.data.objects.new("ground", g))
w = bpy.data.worlds.new("w")
sc.world = w
w.use_nodes = True
b = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
b.inputs[0].default_value, b.inputs[1].default_value = (.55, .62, .72, 1), (.95 if o.slope else .55) * o.dusk
s = bpy.data.lights.new("sun", "SUN")
s.energy, s.angle = (2.2 if o.slope else 3.4) * o.dusk, math.radians(28 if o.slope else 6)
so = bpy.data.objects.new("sun", s)
sc.collection.objects.link(so)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
VIEWS = dict(side=((14, 1.6, -.7), (0, .75, -.7), 30), front=((0, 1.5, 12), (0, .65, 0), 22), back=((0, 2.2, -13), (0, .6, 0), 22), top=((0, 16, -.72), (0, 0, -.72), 27), three=((4.6, 2.5, 6.2), (.1, .55, .1), 33), head=((2.6, 1.35, 4.0), (0, .80, 1.75), 26), face=((0, 1.2, 5.6), (0, .78, 1.9), 17),
             below=((2.2, -.0, 4.4), (0, .7, 1.5), 28), hand=((2.6, 1.3, 2.9), (.85, .10, 1.05), 20), hind=((3.0, 1.2, .4), (.85, .25, -1.0), 24), near=((4.5, 1.9, 3.0), (0, .75, .7), 32), both=((13, 2.6, 9), (1.5, 1.1, -.5), 32), flank=((4.2, 1.5, .2), (0, .75, -.2), 34), slope=((6.6, 1.9, 6.6), (.05, 2.05, -.75), 45), slopetop=((3.6, 10.5, 1.8), (.2, 1.9, -1.1), 44),
             bside=((13.5, 1.9, .3), (0, 1.15, .3), 37), bfront=((-1.3, 2.0, 13), (-1.3, 1.25, 0), 28), bback=((-1.3, 2.7, -14), (-1.3, 1.05, 0), 28), btop=((-1.2, 17, -.6), (-1.2, 0, -.6), 27), bthree=((6.2, 2.6, 9.0), (-.7, .95, .1), 32), topfront=((0, 6.0, 5.2), (0, .7, 1.2), 24))
if o.clear:                                                                                            # nothing behind it: for its portrait
    sc.render.film_transparent, sc.render.image_settings.color_mode = True, "RGBA"
    bpy.data.objects["ground"].hide_render = True
for v in o.views.split(","):
    eye, look, angle = VIEWS[v] if not o.camera else (o.camera[:3], o.camera[3:6], o.camera[6])
    e, a = Vector((eye[0], -eye[2], eye[1])), Vector((look[0], -look[2], look[1]))
    d = (a - e).normalized()
    cam.matrix_world = Matrix.Translation(e) @ d.to_track_quat("-Z", "Y").to_matrix().to_4x4()
    if v in ("top", "btop"):
        cam.rotation_euler = (0, 0, math.pi / 2)
        cam.location = e
    cam.data.angle = math.radians(angle)
    f = Vector((-d.x, -d.y, 0)).normalized() if abs(d.z) < .95 else Vector((1, 0, 0))
    l = (f * .55 + Vector((0, 0, 1)) * .85 + Vector((-f.y, f.x, 0)) * -.65).normalized()
    if o.slope:                                                                                        # on a rock the sun stands before its face, a little to the camera's left
        n_ = tilt(np.array([[0, 1.0, 0]]))[0] - tilt(np.zeros((1, 3)))[0]
        l = (Vector((n_[0], -n_[2], n_[1])) * .9 + Vector((0, 0, 1)) * .55 + f * .35 + Vector((-f.y, f.x, 0)) * -.35).normalized()
    so.rotation_euler = l.to_track_quat("Z", "Y").to_euler()
    sc.render.filepath = f"{o.out}/{o.tag}{v}.png"
    bpy.ops.render.render(write_still=True)
