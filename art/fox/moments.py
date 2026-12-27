# SPDX-License-Identifier: MIT
"""The moments of the thief's game as pictures: the wild fox (wild.py) in the poses of tame.py, with boot, thicket and the wooden doll for a player, in a plain grey world.

  blender -b --factory-startup --python art/fox/moments.py -- LIST.json OUT PART/OF

LIST: {"facts": [clips], "coat": "red", "model": "fox_wild.glb", "tack": true (with blanket and saddle, for fox.glb), "pics": [{"name", "clip", "at": seconds, "fox": [x, z, degrees] or "goes": where its clip has taken it by then, "boot": "mouth" or "way" (as lay_down leaves it, from tame.LETS_GO on) or [x, z, degrees], "doll": [x, z, degrees], "thicket": [x, z, degrees], "eye", "to": places, "deg", "size", "samples"}]}
"den": 0 to 3: boot, thicket and drift as the mod has them at that distance (den.py, which has to have painted its pictures before), not as the plain shapes of things.py.
"icon": true: the head's portrait for the mod's window as stand.py asks draw.py for it, on nothing; then stand.py --fade},
or {"story": true, "fps": 30, "shots": [names of story.py's shots], "size", "samples"}: every picture of a small film, f_SHOT_0000.jpg and on.
Runs whole inside Blender: its Python has numpy."""
import json
import math
import sys
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art")]
import den  # noqa: E402
import portrait  # noqa: E402
import posture  # noqa: E402
import story  # noqa: E402
import tame  # noqa: E402
import things  # noqa: E402
from kit import clips as kit_clips, glb, make  # noqa: E402
from kit.space import Ry, about, at  # noqa: E402

a = sys.argv[sys.argv.index("--") + 1:]
LIST, OUT = json.loads(Path(a[0]).read_text()), Path(a[1])
part, of = map(int, a[2].split("/"))
t0 = time.time()
rig = make.rig_of("fox")
makers, got = kit_clips.of(rig) | tame.clips(rig), {}
makers |= {n: lambda d=d: tame.sit_watch(rig, sits=d) for n, d in LIST.get("sits", {}).items()}
coat = LIST.get("coat", "red")
doc, blob = glb.read(ROOT / "models/mounts/fox" / LIST.get("model", "fox_wild.glb"))
names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
BODY = {}
for p in doc["meshes"][0]["primitives"]:
    m = doc["materials"][p["material"]]["name"]
    if m in ("cloth", "leather") and not LIST.get("tack"):                                                               # the wild one wears nothing
        continue
    g = lambda k: glb.numbers(doc, blob, p["attributes"][k], True).astype(float)  # noqa: E731
    BODY[m] = (g("POSITION"), g("NORMAL"), glb.numbers(doc, blob, p["attributes"]["JOINTS_0"]).astype(int), g("WEIGHTS_0"), g("TEXCOORD_0"), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int))


def clip(n):
    if n not in got:
        got[n] = makers[n]()
    return got[n]


def frame(n, t):
    if n == "portrait":
        got[n] = got.get(n) or posture.pose(rig, 22)
        return got[n]
    c = clip(n)
    m, i = len(c.frames) - 1, round(t * 60)
    return c.frames[i % m if c.loop else min(i, m)]


def skin(fr):
    B, out = np.array([fr.get(k, np.eye(4)) for k in names]), {}
    for n, (P, N, J, W, _, _) in BODY.items():
        M = np.einsum("nk,nkij->nij", W, B[J])
        out[n] = np.einsum("nij,nj->ni", M[:, :3, :3], P) + M[:, :3, 3], np.einsum("nij,nj->ni", M[:, :3, :3], N)
    return out


def put(q):
    M = np.eye(4)
    M[:3, :3], M[:3, 3] = Ry(q[2]), (q[0], 0, q[1])
    return M


def facts():
    P = BODY["face"][0]
    mid = P[abs(P[:, 0]) < .03]
    print("FACE farthest ahead", mid[mid[:, 2].argmax()].round(3).tolist(), "chin line", [mid[(mid[:, 2] > z - .03) & (mid[:, 2] < z + .03)][:, 1].min().round(3) if ((mid[:, 2] > z - .03) & (mid[:, 2] < z + .03)).any() else None for z in (1.9, 1.95, 2.0, 2.05, 2.1, 2.15, 2.2)])
    print("STANDS", {k: round(float(v), 3) for k, v in tame.L.stood(rig).items()}, "head joint", rig.p["head"].round(3).tolist(), "tail from", rig.p["tail_001"].round(3).tolist())
    for n in LIST.get("facts", []):
        c = clip(n)
        m, low, slip, last, far = len(c.frames) - 1, 9, (0.0, "-", 0), {}, (0,)
        print(f"== {n}: {m / 60:.2f} s, loop {c.loop}, first against last {max(np.abs(c.frames[0][k] - c.frames[-1][k]).max() for k in c.frames[0]):.4f}")
        for i in range(m + 1):
            f = c.frames[i]
            for k, leg in rig.legs.items():
                toe, heel, inf = at(f[leg.parts[-1][0]], leg.T), at(f[leg.parts[-1][0]], leg.H), c.info[i][k]
                if n in tame.WAYS:
                    M = put(tame.WAYS[n](i / 60))
                    toe, heel = at(M, toe), at(M, heel)
                low, far = min(low, toe[1], heel[1]), max(far, (round(float(inf["stretch"]), 3), round(i / 60, 2), k))
                if inf["down"]:
                    if k in last and last[k][0] == i - 1:
                        slip = max(slip, (float(np.hypot(*(toe - last[k][1])[[0, 2]])), k, round(i / 60, 2)))
                    last[k] = i, toe
            if i % max(1, m // 10) == 0:
                s = skin(f)
                b, h = s["coat"][0], s["hair"][0]
                print(f"{i / 60:.2f} skin lowest {b[:, 1].min():.3f} at z {b[b[:, 1].argmin()][2]:.2f}, highest {b[:, 1].max():.2f}, hair {h[:, 1].min():.2f}..{h[:, 1].max():.2f}, z {h[:, 2].min():.2f}..{h[:, 2].max():.2f}, mouth {at(f['head'], tame.MOUTH).round(2).tolist()}, stretch", {k: round(float(q['stretch']), 2) for k, q in c.info[i].items()})
        print(f"   {n}: slides {1000 * slip[0]:.1f} mm a picture at most {slip[1:]}, sinks {-1000 * low:.1f} mm, longest leg {far}")


if part == 0:
    facts()
print("MADE", round(time.time() - t0, 1), "s", flush=True)
up = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)  # noqa: E731  y up -> z up
sc = bpy.context.scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
job = json.loads((ROOT / "blocks/fox.materials.json").read_text())["materials"]
blocks = dict(sorted(((n, b) for n, b in job.items() if n.count(".") < 2 or n.split(".")[2] == coat), key=lambda x: -x[0].count(".")))


def mesh(name, P, F, mat, uv=None, colour=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(P.tolist(), [], F.tolist())
    if uv is not None:
        me.uv_layers.new(name="uv").data.foreach_set("uv", (uv[F.ravel()] * [1, -1] + [0, 1]).astype("f4").ravel())
    if colour is not None:
        me.color_attributes.new("tone", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.hstack([colour, np.ones((len(colour), 1))]).astype("f4").ravel())
    me.materials.append(mat)
    me.polygons.foreach_set("use_smooth", [True] * len(F))
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


def plain(name, colour, rough):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    b = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (*colour, 1), rough
    return mat, b


FOX = {}
for n, (P, N, J, W, U, F) in BODY.items():
    mat, b = plain(n, (.5, .5, .5), .8)
    portrait.clothe(mat, b, next(v for k, v in blocks.items() if k.split(".")[1] == n), str(ROOT))
    if n in ("coat", "face", "eye"):                                                                            # the game draws these from outside only; from inside one looks through
        t = mat.node_tree
        end = next(x for x in t.nodes if x.type == "OUTPUT_MATERIAL").inputs["Surface"]
        both, back = t.nodes.new("ShaderNodeMixShader"), t.nodes.new("ShaderNodeNewGeometry")
        t.links.new(back.outputs["Backfacing"], both.inputs[0]), t.links.new(end.links[0].from_socket, both.inputs[1])
        t.links.new(t.nodes.new("ShaderNodeBsdfTransparent").outputs[0], both.inputs[2]), t.links.new(both.outputs[0], end)
    if n in LIST.get("tint", {}):                                                                # to see which part one is looking at
        mat = plain(n + "_tint", LIST["tint"][n], .8)[0]
    FOX[n] = mesh(n, up(P), F, mat, U)
STUFF = {n: plain(n, c, r)[0] for n, c, r in (("sole", (.035, .025, .02), .7), ("leather", (.20, .095, .045), .5), ("lining", (.50, .36, .20), .8), ("leaf", (.10, .20, .05), .62), ("snow", (.80, .83, .87), .9), ("brass", (.62, .47, .20), .35), ("wood", (.34, .36, .40), .7), ("pack", (.20, .185, .165), .8), ("ground", (.80, .83, .87) if coat == "arctic" else (.30, .32, .32), .9))}
t = STUFF["leaf"].node_tree                                                                      # a leaf has its own colours, and light comes through it
b, tone, thin, both = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED"), t.nodes.new("ShaderNodeVertexColor"), t.nodes.new("ShaderNodeBsdfTranslucent"), t.nodes.new("ShaderNodeMixShader")
tone.layer_name, both.inputs[0].default_value = "tone", .28
t.links.new(tone.outputs[0], b.inputs["Base Color"]), t.links.new(tone.outputs[0], thin.inputs["Color"])
t.links.new(b.outputs[0], both.inputs[1]), t.links.new(thin.outputs[0], both.inputs[2])
t.links.new(both.outputs[0], next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL").inputs["Surface"])
GROWN = {"thicket": things.thicket(), "loose": things.loose_leaves()}
if part == 0:
    print("THINGS", {k: sum(len(q[2]) for q in v) for k, v in (GROWN | dict(boot=things.boot(), drift=things.drift())).items()}, "triangles", flush=True)
SETS = {k: [mesh(f"{k}{i}", up(q[1]), q[2], STUFF[q[0]], colour=q[3] if len(q) > 3 else None) for i, q in enumerate(v)] for k, v in (("boot", things.boot()), ("doll", things.doll()), ("doll_pulls", things.doll(True)), ("drift", things.drift()), *GROWN.items())}
if "den" in LIST:
    for k in ("boot", "thicket", "drift"):
        for o in SETS[k]:
            bpy.data.objects.remove(o)
        (_, q), = getattr(den, k)(LIST["den"]).items()
        mat, b = plain(f"den_{k}", (.5, .5, .5), .55 if k == "boot" else .7)
        t = mat.node_tree
        im = t.nodes.new("ShaderNodeTexImage")
        im.image = bpy.data.images.load(str(ROOT / "models/textures/fox" / f"den_{dict(boot='boot', thicket='leaves', drift='snow')[k]}.png"))
        t.links.new(im.outputs["Color"], b.inputs["Base Color"])
        if k == "thicket":                                                                       # cut out as the game does it: there or not there
            cut = t.nodes.new("ShaderNodeMath")
            cut.operation, cut.inputs[1].default_value = "GREATER_THAN", .5
            t.links.new(im.outputs["Alpha"], cut.inputs[0]), t.links.new(cut.outputs[0], b.inputs["Alpha"])
        SETS[k] = [mesh(f"den_{k}", up(q["P"] + (things.STRAP if k == "boot" else 0)), q["F"], mat, q["UV"])]
        SETS[k][0].data.normals_split_custom_set_from_vertices(up(q["N"]).tolist())
        print("DEN", k, LIST["den"], len(q["F"]), "triangles", len(q["P"]), "corners", flush=True)
mesh("ground", np.array([(-90, -90, 0), (90, -90, 0), (90, 90, 0), (-90, 90, 0)], float), np.array([(0, 1, 2), (0, 2, 3)]), STUFF["ground"])
for d, e, deg, c in (((.62, .66, .42), 2.9, 6, (1, .94, .86)), ((-.55, .35, .76), .8, 40, (.82, .88, 1.0))):
    li = bpy.data.lights.new("s", "SUN")
    li.energy, li.angle, li.color = e, math.radians(deg), c
    o = bpy.data.objects.new("s", li)
    o.rotation_euler = Vector((d[0], -d[2], d[1])).to_track_quat("Z", "Y").to_euler()
    sc.collection.objects.link(o)
SUN = bpy.data.objects["s"]
w = bpy.data.worlds.new("w")
sc.world, w.use_nodes = w, True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value, bg.inputs[1].default_value = (.66, .72, .80, 1), .85
sc.render.engine = "CYCLES"
pr = bpy.context.preferences.addons["cycles"].preferences
pr.compute_device_type = "METAL" if sys.platform == "darwin" else "OPTIX"
pr.get_devices()
for d in pr.devices:
    d.use = d.type == pr.compute_device_type
print("DEVICE", [d.name for d in pr.devices if d.use], flush=True)
sc.cycles.device, sc.cycles.use_denoising, sc.cycles.transparent_max_bounces, sc.render.use_persistent_data = "GPU", True, 96, True
sc.view_settings.view_transform, sc.view_settings.look = "AgX", "AgX - Medium High Contrast"
sc.render.image_settings.file_format, sc.render.image_settings.quality = "JPEG", 93
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
sc.collection.objects.link(cam)
sc.camera = cam


def icon(q, f, eyes):
    """The camera beside the head, 57 degrees round from where it looks, and the sun a little from behind the camera: stand.py's view of that name."""
    F = f["head"][:3, :3] @ [0, 0, 1.0]
    way = np.array([F[0], 0, F[2]]) / np.hypot(F[0], F[2])
    side, r = np.array([way[2], 0, -way[0]]), math.radians(57)
    to = eyes + [0, .035, -.30]
    off = (way * math.cos(r) + side * math.sin(r)) * 6 + [0, .38, 0]
    q["to"], q["eye"], q["deg"], q["size"] = to.tolist(), (to + off).tolist(), math.degrees(2 * math.atan(1.95 / 2 / np.linalg.norm(off))), [1024, 1024]
    SUN.rotation_euler = Vector((.42, -.62, .80)).to_track_quat("Z", "Y").to_euler()
    bpy.data.objects["ground"].hide_render = sc.render.film_transparent = True
    sc.render.image_settings.file_format, sc.render.image_settings.color_mode = "PNG", "RGBA"


Q = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))                           # our axes -> Blender's
IN_MOUTH = np.eye(4)
IN_MOUTH[:3, :3] = den.IN_MOUTH
IN_MOUTH[:3, 3] = tame.HOLD - IN_MOUTH[:3, :3] @ things.STRAP
ASIDE = np.eye(4)                                                                               # lying on its side, toe ahead
ASIDE[:3, :3], ASIDE[1, 3] = den.ASIDE, .078


def show(k, M):
    for o in SETS[k]:
        o.hide_render = M is None
        if M is not None:
            o.matrix_world = Q @ Matrix(M.tolist()) @ Q.inverted()


def bend(k, P):
    me = SETS[k][0].data
    me.vertices.foreach_set("co", up(P).astype("f4").ravel())
    me.update()


WAY = den.way(rig, clip("lay_down")) if any(q.get("boot") == "way" for q in LIST.get("pics", [])) else []
t0, last = time.time(), None
todo = (story.pictures(LIST, tame, GROWN) if LIST.get("story") else LIST["pics"])[part::of]
todo = [q for q in todo if not (OUT / (q["name"] + ".jpg")).exists()]                                # a second run draws only what is missing
for q in sorted(todo, key=lambda q: (q["clip"], q["at"])):
    q["fox"] = q.get("fox") or (list(tame.WAYS[q["clip"]](q["at"])) if q.get("goes") else [0, 0, 0])
    G, f = put(q["fox"]), frame(q["clip"], q["at"])
    if last != (q["clip"], q["at"], tuple(q["fox"])):
        last = q["clip"], q["at"], tuple(q["fox"])
        for n, (P, N) in skin(f).items():
            me = FOX[n].data
            me.vertices.foreach_set("co", up(P @ G[:3, :3].T + G[:3, 3]).astype("f4").ravel())
            me.normals_split_custom_set_from_vertices(up(N @ G[:3, :3].T).tolist())
            me.update()
    b = q.get("boot")
    show("boot", None if b is None else G @ f["head"] @ IN_MOUTH if b == "mouth" else G @ WAY[min(round(q["at"] * 60) - round(tame.LETS_GO * 60), len(WAY) - 1)] if b == "way" else put(b) @ ASIDE)
    for k in ("doll", "doll_pulls", "thicket", "drift", "loose"):
        show(k, put(q[k][:3]) if q.get(k) is not None else None)
        if q.get(k) is not None and len(q[k]) > 3:                                              # how high it is off the ground
            for o in SETS[k]:
                o.matrix_world = Matrix.Translation((0, 0, q[k][3])) @ o.matrix_world
        if k in q.get("bent", {}):
            bend(k, q["bent"][k]())
    if q.get("icon"):                                                                           # a list of its own: ground and light stay as it sets them
        icon(q, f, skin(f)["eye"][0][(BODY["eye"][0] * [0, 1, 0]).sum(1) > 1.8].mean(0))          # that part has the nose and the claws in it too
    t = lambda p: Vector((p[0], -p[2], p[1]))  # noqa: E731
    cam.data.angle = math.radians(q["deg"])
    cam.matrix_world = Matrix.Translation(t(q["eye"])) @ (t(q["to"]) - t(q["eye"])).to_track_quat("-Z", "Y").to_matrix().to_4x4()
    sc.render.resolution_x, sc.render.resolution_y = q.get("size", [960, 640])
    sc.cycles.samples, sc.render.filepath = q.get("samples", 32), str(OUT / (q["name"] + (".png" if q.get("icon") else ".jpg")))
    bpy.ops.render.render(write_still=True)
print("DRAWN", len(todo), "in", round(time.time() - t0), "s", flush=True)
