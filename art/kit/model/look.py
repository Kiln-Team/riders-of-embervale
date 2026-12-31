# SPDX-License-Identifier: MIT
"""Pictures of the game's own files, as they are: model, paint, clips and rider, beside the film's animal in the same pose.

  blender -b --factory-startup --python-exit-code 1 --python art/kit/model/look.py -- <key> <film.npz> <clay.npz> <work> <shots.json> <out> [--film] [--grey] [--glb FILE] [--pictures DIR] [--part 0/2] [--glow 1] [--clips FILE [--filed]]
                [--pack packs/heights]

shots.json: [{"name", "clip", "at" (picture), "rider" (its clip, or none), "eye", "look", "angle", "size"}]; metres, y up, the nose along +z, x to the animal's left. The rider is ridden.py's: nothing of it
comes from the game. --film: the film's animal instead. --grey: no paint. A shot with "frames": [from, to, step] is a run of pictures, NAME-00012-VIEW.jpg, one for each of its "views" ({"eye", "look",
"angle"}); "speed": metres a second the ground goes by; "water": how high the water stands. "props": [[model.glb, [x, y, z], degrees round, [red, green, blue]]], what stands there besides.
--clips: a file of clips, as the game gets it, where the animal's own scripts have none of that name (care, yard); --filed: every clip out of it."""
import json
import math
import sys
from pathlib import Path

ART = Path(__file__).resolve().parents[2]
argv = sys.argv[sys.argv.index("--") + 1:]
key, film, clay, work, shots, out, *more = argv
flag = lambda n, d=None: more[more.index(n) + 1] if n in more else d
sys.argv = [sys.argv[0], "--", key, film, clay, work, "--do", "none"]
sys.path[:0] = [str(ART), str(ART / "kit/model")]
import build as W  # noqa: E402  its scene, its painted animal, the animal's own model.py

import bpy  # noqa: E402
import numpy as np  # noqa: E402

from kit import animal, clips, glb, make  # noqa: E402
from kit.clipfile import File  # noqa: E402
from kit.film import ridden  # noqa: E402

ROOT = Path(flag("--pack", ART.parent)).resolve()                     # a content pack's folder: its animals, models and pictures
if "--pack" in more:
    animal.use(ROOT)
REEL = '"frames"' in Path(shots).read_text()                          # a film: quick rather than fine
sc = bpy.context.scene
rig = make.rig_of(key)
makers = {} if "--filed" in more else clips.of(rig)
turned = lambda P: np.stack([P[..., 0], -P[..., 2], P[..., 1]], -1)
W.card()
sc.cycles.samples, sc.cycles.use_denoising = 48, True
sc.render.image_settings.file_format = "JPEG"
sc.render.image_settings.quality = 92


def plain(name, colour, rough=.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (*colour, 1), rough
    return m


def painted(name, folder, both):
    """The game's material: colour, turns of the surface, roughness and metal out of the three pictures."""
    m = plain(name, (1, 1, 1))
    t = m.node_tree
    b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")

    def picture(what, plain_):
        n = t.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(str(Path(folder) / f"{name}_{what}.png"))
        n.image.colorspace_settings.name = "Non-Color" if plain_ else "sRGB"
        return n.outputs["Color"]
    s, k = t.nodes.new("ShaderNodeSeparateColor"), t.nodes.new("ShaderNodeNormalMap")
    colour = picture("albedo", False)
    t.links.new(colour, b.inputs["Base Color"])
    if colour.node.image.depth == 32:                                 # cloth, fur, pages: holes where the picture has them
        t.links.new(colour.node.outputs["Alpha"], b.inputs["Alpha"])
    t.links.new(picture("orm", True), s.inputs[0])
    t.links.new(s.outputs[1], b.inputs["Roughness"]), t.links.new(s.outputs[2], b.inputs["Metallic"])
    t.links.new(picture("normal", True), k.inputs["Color"]), t.links.new(k.outputs[0], b.inputs["Normal"])
    if (Path(folder) / f"{name}_glow.png").exists():                  # what shines by itself, as hard as --glow says
        t.links.new(picture("glow", False), b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = float(flag("--glow", 1))
        m.cycles.emission_sampling = "NONE"
    return m


def skinned(P, J, V, names, moves):
    """The points in a picture of a clip. moves: {joint: how it has moved from rest}."""
    over = rig.animal["skeleton"]["root"]
    M = np.array([moves.get(n, moves.get(over, np.eye(4))) for n in names])[:, :3]
    return sum(V[:, k, None] * (np.einsum("nab,nb->na", M[J[:, k]][:, :, :3], P) + M[J[:, k]][:, :, 3]) for k in range(J.shape[1]))


class Game:
    def __init__(self):
        doc, blob = glb.read(flag("--glb", ROOT / f"models/mounts/{key}/{key}.glb"))
        names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
        self.parts = []
        for p in doc["meshes"][0]["primitives"]:
            g = lambda k, real=False: glb.numbers(doc, blob, p["attributes"][k], real)
            name = doc["materials"][p["material"]]["name"]
            F, uv = glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype("i4"), g("TEXCOORD_0") * [1, -1] + [0, 1]
            P, N = g("POSITION").astype(float), g("NORMAL").astype(float)
            ob = W.mesh(name, turned(P), F, uv[F])
            ob.data.materials.append(plain(name, (.42, .42, .42), .6) if "--grey" in more else painted(name, flag("--pictures", ROOT / f"models/textures/{key}"), True))
            self.parts.append((ob, P, N, g("JOINTS_0").astype(int), g("WEIGHTS_0", True).astype(float), names))

    def pose(self, moves):
        for ob, P, N, J, V, names in self.parts:
            X = skinned(P, J, V, names, moves)
            n = None if REEL else skinned(P + N * 1e-3, J, V, names, moves) - X
            ob.data.vertices.foreach_set("co", turned(X).astype("f4").ravel())
            ob.data.update()
            if REEL:                                                # setting them takes longer than the picture
                continue
            ob.data.normals_split_custom_set_from_vertices(turned(n / np.linalg.norm(n, axis=1, keepdims=True)).astype("f4"))


class Film:
    def __init__(self):
        self.ob, self.c = W.painted()
        if "--grey" in more:
            self.ob.data.materials.clear()
            self.ob.data.materials.append(plain("grey", (.42, .42, .42), .6))
            self.ob.data.polygons.foreach_set("material_index", np.zeros(len(self.ob.data.polygons), "i4"))

    def pose(self, moves):
        X = skinned(self.c.P, self.c.J, self.c.W, self.c.names, moves)
        self.ob.data.vertices.foreach_set("co", turned(X).astype("f4").ravel())
        self.ob.data.update()


class Filed:
    """A clip out of a file, a picture at a time."""
    loop = False
    files = {}

    def __init__(self, path, name):
        f = self.f = self.files.setdefault(path, File(path, rig))
        skin, self.name = f.doc["skins"][0], name
        self.joints = [f.nodes[j]["name"] for j in skin["joints"]]
        self.bind = glb.numbers(f.doc, f.blob, skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
        a = f.doc["animations"][f.names.index(name)]
        self.last = round(max(f.doc["accessors"][q["input"]]["max"][0] for q in a["samplers"]) * 60)
        self.frames = self

    def __len__(self):
        return self.last + 1

    def __getitem__(self, i):
        M = self.f.worlds(self.name, self.joints, only=[i])
        return {n: M[n][0] @ B for n, B in zip(self.joints, self.bind)}


def props(rows, of={}):
    for obs in of.values():
        for ob in obs:
            ob.hide_render = True
    for path, at, degrees, colour in rows:
        if (path, *at, degrees) not in of:
            doc, blob = glb.read(path)
            a, new = math.radians(degrees), []
            for p in doc["meshes"][0]["primitives"]:
                P = glb.numbers(doc, blob, p["attributes"]["POSITION"]).astype(float) @ np.array([[math.cos(a), 0, -math.sin(a)], [0, 1, 0], [math.sin(a), 0, math.cos(a)]]) + at
                new.append(W.mesh("prop", turned(P), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype("i4")))
                new[-1].data.materials.append(plain("prop", colour, .85))
            of[(path, *at, degrees)] = new
        for ob in of[(path, *at, degrees)]:
            ob.hide_render = False


class Rider:
    """Limbs of our own figure; each turns with a move of its own."""
    parts, of = {}, {}

    @classmethod
    def pose(cls, clip, i):
        if clip and clip not in cls.of:
            P, R, _ = ridden.places(clip, key)

            def meet(k, m, colour):
                if k not in cls.parts:
                    ob = W.mesh(k, turned(m[0]), m[1])
                    ob.data.materials.append(plain(k, colour))
                    cls.parts[k] = ob, m[0].astype(float)
            cls.of[clip] = ridden.moves(P, R, meet)
        for k, (ob, P) in cls.parts.items():
            ob.hide_render = not clip
            if clip:
                a = cls.of[clip]
                M = a[i % (len(a) - 1)][k]
                ob.data.vertices.foreach_set("co", turned(P @ M[:3, :3].T + M[:3, 3]).astype("f4").ravel())
                ob.data.update()


def stage():
    g = W.mesh("ground", np.array([(-60, 60, 0), (-60, -60, 0), (60, -60, 0), (60, 60, 0.)]), np.array([(0, 1, 2), (0, 2, 3)]))
    m = plain("ground", (.23, .205, .16), .95)
    t = m.node_tree
    c, k, b = t.nodes.new("ShaderNodeTexCoord"), t.nodes.new("ShaderNodeTexChecker"), next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    k.inputs["Scale"].default_value, k.inputs[1].default_value, k.inputs[2].default_value = 1.0, (.235, .21, .165, 1), (.20, .18, .14, 1)
    t.links.new(c.outputs["Object"], k.inputs["Vector"])
    if REEL:                    # something to see the ground go by
        t.links.new(k.outputs[0], b.inputs["Base Color"])
    g.data.materials.append(m)
    wet = W.mesh("water", np.array([(-60, 60, 0), (-60, -60, 0), (60, -60, 0), (60, 60, 0.)]), np.array([(0, 1, 2), (0, 2, 3)]))
    wet.data.materials.append(plain("water", (.02, .07, .075), .08))
    next(n for n in wet.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Alpha"].default_value = .62
    wet.hide_render = True
    s = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    s.data.energy, s.data.angle, s.data.color = 3.6, math.radians(1.5), (1, .95, .86)
    s.rotation_euler = math.radians(48), 0, math.radians(142)
    sc.collection.objects.link(s)
    w = sc.world
    w.use_nodes = True
    b = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    b.inputs[0].default_value, b.inputs[1].default_value = (.52, .64, .82, 1), .75
    c = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    sc.collection.objects.link(c)
    sc.camera = c
    return c, g, wet


(camera, ground, water), one = stage(), Film() if "--film" in more else Game()
W.say("there")
Path(out).mkdir(parents=True, exist_ok=True)
i, n = map(int, flag("--part", "0/1").split("/"))
made = {}
from mathutils import Vector  # noqa: E402

todo = []
for q in json.loads(Path(shots).read_text()):
    todo += [(q, q["at"], "")] if "frames" not in q else [(q, k, f"-{k:05d}") for k in range(*q["frames"])]
if REEL:
    sc.cycles.samples, sc.cycles.use_denoising, sc.render.use_persistent_data, sc.cycles.max_bounces = 40, False, True, 3
for q, at, end in todo[i::n]:
    if q["clip"] not in made:
        made[q["clip"]] = None if not q["clip"] else makers[q["clip"]]() if q["clip"] in makers else Filed(flag("--clips"), q["clip"])
    c = made[q["clip"]]
    props(q.get("props", []))
    one.pose(c.frames[at % max(len(c.frames) - 1, 1) if c.loop else min(at, len(c.frames) - 1)] if c else {j: np.eye(4) for j in rig.names})
    Rider.pose(None if "--film" in more and not q.get("both") else q.get("rider"), at)
    ground.location, water.hide_render = (0, q.get("speed", 0) * at / 60 % 2, -9 if q.get("water") else 0), not q.get("water")
    water.location = 0, 0, q.get("water", 0)
    for v, w in enumerate(q.get("views", [q])):
        eye, look = Vector(turned(np.array(w["eye"], float))), Vector(turned(np.array(w["look"], float)))
        camera.location, camera.rotation_euler = eye, (look - eye).to_track_quat("-Z", "Y").to_euler()
        camera.data.angle = math.radians(w.get("angle", 35))
        sc.render.resolution_x, sc.render.resolution_y = q.get("size", (900, 600))
        sc.render.filepath = str(Path(out) / (q["name"] + ("-film" if "--film" in more else "") + (f"{end}-{v}" if end else "") + ".jpg"))
        bpy.ops.render.render(write_still=True)
    W.say("drew", q["name"], at)
