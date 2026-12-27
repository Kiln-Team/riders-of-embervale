# SPDX-License-Identifier: MIT
"""Pictures of the game's own model (glb and pictures as the game gets them), drawn in Blender on the card.

  python3 art/fox/portrait.py OUT.jpg [VIEW ...] [--level 0] [--clip NAME@SECONDS] [--size 1600x900] [--samples 48] [--coat arctic] [--ground snow] [--light sky|dusk]

The bones of a clip are laid on in numbers here; Blender only gets the finished shape. Views: side front34 back34 head face top under paw film."""
import argparse
import json
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
VIEWS = {"side": ((11, 1.7, -.35), (0, 1.25, -.35), 32), "front34": ((5.6, 2.1, 6.4), (0, 1.3, 0), 34), "back34": ((5.4, 2.6, -6.6), (0, 1.25, -.4), 36), "head": ((2.3, 1.95, 4.6), (0, 1.75, 1.55), 26), "face": ((.3, 1.85, 5.4), (0, 1.75, 1.7), 20),
         "headside": ((4.6, 1.85, 1.65), (0, 1.80, 1.55), 24), "saddle": ((3.0, 2.7, 1.6), (0, 1.60, .1), 30), "stirrup": ((3.6, 1.6, .2), (.2, 1.4, .15), 28), "top": ((2.0, 7.2, -.3), (0, 1.0, -.3), 40), "under": ((4.2, .25, 1.2), (0, .95, .1), 40),
         "hindpaw": ((2.2, 1.0, -2.6), (0, .35, -.75), 22), "six": ((6.0, 1.7, -.35), (0, 1.27, -.35), 56), "two": ((1.53, 2.22, 3.02), (0, 1.97, 1.75), 36),          # as near as one stands beside it in the game
         "eyeleft": ((.62, 1.95, 3.5), (.20, 1.88, 1.83), 11), "eyeright": ((-.62, 1.95, 3.5), (-.20, 1.88, 1.83), 11), "headback": ((3.4, 1.9, -.2), (.2, 1.80, 1.35), 26), "jowl": ((1.9, .9, 3.6), (.22, 1.55, 1.40), 15),
         "far": ((9.5, 2.0, 9.5), (0, 1.2, 0), 16), "tail": ((4.4, 1.8, -4.0), (0, 1.2, -1.8), 32)}


def outside():
    sys.path[:0] = [str(HERE), str(ROOT / "art")]
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out", type=Path)
    ap.add_argument("views", nargs="*", default=["side", "front34"])
    ap.add_argument("--level", type=int, default=0)
    ap.add_argument("--clip")
    ap.add_argument("--size", default="1600x900")
    ap.add_argument("--samples", type=int, default=48)
    ap.add_argument("--only", default="")
    ap.add_argument("--light", default="day", choices=("day", "film", "sky", "dusk"), help="film: as draw.py lights the full fox; sky: sun and a clear blue sky; dusk: a low red sun, the rest cold")
    ap.add_argument("--layers", type=int, default=24, help="so many see-through strips one behind another; what lies deeper is drawn black")
    ap.add_argument("--ground", default="grey", choices=("grey", "snow"))
    ap.add_argument("--coat", default="red")
    ap.add_argument("--plain", default="", help="to find what makes a coat look scaly: shadow (strips throw none), bump (no normal pictures)")
    a = ap.parse_args()
    import numpy as np
    from kit import glb
    f = ROOT / "models/mounts/fox" / ("fox.glb" if not a.level else f"fox_lod{a.level}.glb")
    doc, blob = glb.read(f)
    names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
    B = np.tile(np.eye(4), (len(names), 1, 1))
    if a.clip:
        from kit import animal, body, clips
        name, at = a.clip.split("@")
        an = animal.load("fox")
        rig = body.Rig(str(ROOT / an["model"]["file"]), an)
        fr = clips.of(rig)[name]().frames
        x = fr[min(round(float(at) * 60), len(fr) - 1)]
        for i, n in enumerate(names):
            B[i] = x[n] if n in x else np.eye(4)
    tmp = Path(tempfile.mkdtemp(dir="/dev/shm"))
    z = {}
    for p in doc["meshes"][0]["primitives"]:
        m = doc["materials"][p["material"]]["name"]
        if a.only and m not in a.only.split(","):
            continue
        g = lambda k: glb.numbers(doc, blob, p["attributes"][k], True)  # noqa: E731
        P, N, J, W = g("POSITION"), g("NORMAL"), glb.numbers(doc, blob, p["attributes"]["JOINTS_0"]).astype(int), g("WEIGHTS_0")
        M = np.einsum("nk,nkij->nij", W, B[J])
        z[m + ".P"], z[m + ".N"] = (np.einsum("nij,nj->ni", M[:, :3, :3], P) + M[:, :3, 3]).astype("f4"), np.einsum("nij,nj->ni", M[:, :3, :3], N).astype("f4")
        z[m + ".UV"], z[m + ".F"] = g("TEXCOORD_0"), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype("i4")
    np.savez(tmp / "m.npz", **z)
    w, h = map(int, a.size.split("x"))
    blocks = json.loads((ROOT / "blocks/fox.materials.json").read_text())["materials"]
    kinds = {n.split(".")[2] for n in blocks if n.count(".") == 2}
    assert a.coat in kinds, (a.coat, "is none of", kinds)
    # a part of this coat's own goes before the one all coats share
    blocks = dict(sorted(((n, b) for n, b in blocks.items() if n.count(".") < 2 or n.split(".")[2] == a.coat), key=lambda x: -x[0].count(".")))
    (tmp / "job.json").write_text(json.dumps(dict(views=a.views, light=a.light, ground=a.ground, layers=a.layers, plain=a.plain, w=w, h=h, samples=a.samples, root=str(ROOT), blocks=blocks)))
    p = subprocess.run(["blender", "-b", "--factory-startup", "--python-exit-code", "1", "--python", str(Path(__file__).resolve()), "--", str(tmp)], capture_output=True, text=True)
    if p.returncode:
        print(p.stdout[-3000:], p.stderr[-3000:])
        raise SystemExit(1)
    from PIL import Image
    ims = [Image.open(tmp / f"{v}.png").convert("RGB") for v in a.views]
    cols = 1 if len(ims) == 1 else 2
    s = Image.new("RGB", (w * cols, h * -(-len(ims) // cols)))
    for i, im in enumerate(ims):
        s.paste(im, (w * (i % cols), h * (i // cols)))
    a.out.parent.mkdir(parents=True, exist_ok=True)
    s.save(a.out, quality=92)
    print(a.out)


def clothe(mat, b, k, root, bump=True):
    """Gives a material what the game's description k of it says. b: its principled node."""
    import bpy
    T, L = mat.node_tree.nodes, mat.node_tree.links

    def pic(path, plain):
        t = T.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(str(Path(root) / path), check_existing=True)
        if plain:
            t.image.colorspace_settings.name = "Non-Color"
        return t
    if "albedo" in k:
        t = pic(k["albedo"], False)
        c = t.outputs["Color"]
        if "tint" in k:
            h = k["tint"].lstrip("#")
            rgb = [(int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)]
            x = T.new("ShaderNodeMix")
            x.data_type, x.blend_type = "RGBA", "MULTIPLY"
            x.inputs[0].default_value = 1
            x.inputs[7].default_value = (*rgb, 1)
            L.new(c, x.inputs[6])
            c = x.outputs[2]
        L.new(c, b.inputs["Base Color"])
        if k.get("kind") == "dithered":
            L.new(t.outputs["Alpha"], b.inputs["Alpha"])
    if "normal" in k and bump:
        n = T.new("ShaderNodeNormalMap")
        L.new(pic(k["normal"], True).outputs["Color"], n.inputs["Color"])
        L.new(n.outputs["Normal"], b.inputs["Normal"])
    if "metallicRoughness" in k:
        s = T.new("ShaderNodeSeparateColor")
        L.new(pic(k["metallicRoughness"], True).outputs["Color"], s.inputs[0])
        L.new(s.outputs[1], b.inputs["Roughness"]), L.new(s.outputs[2], b.inputs["Metallic"])
    else:
        b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = k.get("roughness", .6), k.get("metallic", 0)


def inside(tmp):
    import bpy
    import numpy as np
    from mathutils import Matrix, Vector
    job = json.loads((Path(tmp) / "job.json").read_text())
    z = np.load(Path(tmp) / "m.npz")
    sc = bpy.context.scene
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    up = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)  # noqa: E731  y up -> z up
    for m in sorted({k.split(".")[0] for k in z.files}):
        P, N, U, F = up(z[m + ".P"]), up(z[m + ".N"]), z[m + ".UV"], z[m + ".F"]
        me = bpy.data.meshes.new(m)
        me.from_pydata(P.tolist(), [], F.tolist())
        me.uv_layers.new(name="uv").data.foreach_set("uv", (U[F.ravel()] * [1, -1] + [0, 1]).astype("f4").ravel())
        me.normals_split_custom_set_from_vertices(N.tolist())
        ob = bpy.data.objects.new(m, me)
        sc.collection.objects.link(ob)
        mat = bpy.data.materials.new(m)
        mat.use_nodes = True
        b = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        k = next((v for n, v in job["blocks"].items() if n.split(".")[1] == m), {})

        ob.visible_shadow = not ("shadow" in job["plain"] and "HAIR" in m.upper())
        clothe(mat, b, k, job["root"], bump="bump" not in job["plain"])
        me.materials.append(mat)
    bpy.ops.mesh.primitive_plane_add(size=200)
    g = bpy.data.materials.new("snow")
    g.use_nodes = True
    n = next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value = ((.80, .83, .87, 1) if job["ground"] == "snow" else (.30, .34, .33, 1)), .9
    bpy.context.object.data.materials.append(g)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.data.color = 3.2, .03, (1, .95, .88)
    sun.rotation_euler = Vector((-.62, .35, -.72)).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(sun)
    if job["light"] == "film":
        for ob, way, much, colour, deg in ((sun, (.62, .66, .42), 2.9, (1, .94, .86), 6), (bpy.data.objects.new("fill", bpy.data.lights.new("fill", "SUN")), (-.55, .35, .76), .8, (.82, .88, 1.0), 40)):
            ob.data.energy, ob.data.angle, ob.data.color = much, np.radians(deg), colour
            ob.rotation_euler = Vector((way[0], -way[2], way[1])).to_track_quat("Z", "Y").to_euler()
            if ob is not sun:
                sc.collection.objects.link(ob)
    if job["light"] == "sky":
        sun.data.energy = 4.4
    if job["light"] == "dusk":
        sun.data.energy, sun.data.angle, sun.data.color = 1.5, .05, (1, .62, .40)
        sun.rotation_euler = Vector((-.80, .45, -.20)).to_track_quat("-Z", "Y").to_euler()
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = dict(film=(.66, .72, .80, 1), sky=(.27, .47, .92, 1), dusk=(.20, .25, .44, 1)).get(job["light"], (.55, .66, .80, 1)), .85
    sc.render.engine = "CYCLES"
    p = bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type = "OPTIX"
    p.get_devices()
    for d in p.devices:
        d.use = d.type == "OPTIX"
    sc.cycles.device, sc.cycles.samples, sc.cycles.use_denoising = "GPU", job["samples"], True
    sc.cycles.transparent_max_bounces = job["layers"]
    sc.view_settings.view_transform = "AgX"
    if job["light"] == "film":
        sc.view_settings.look = "AgX - Medium High Contrast"
    sc.render.resolution_x, sc.render.resolution_y = job["w"], job["h"]
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    t = lambda p: Vector((p[0], -p[2], p[1]))  # noqa: E731
    for v in job["views"]:
        eye, at, deg = VIEWS[v]
        cam.data.angle = np.radians(deg)
        cam.matrix_world = Matrix.Translation(t(eye)) @ (t(at) - t(eye)).to_track_quat("-Z", "Y").to_matrix().to_4x4()
        sc.render.filepath = str(Path(tmp) / f"{v}.png")
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    if "bpy" in sys.modules or Path(sys.executable).name.startswith("blender") or "--python" in sys.argv:
        inside(sys.argv[-1])
    else:
        outside()
