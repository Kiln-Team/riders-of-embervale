# SPDX-License-Identifier: MIT
"""Pictures of the game's own model (glb and pictures as the game gets them), drawn in Blender on the card.

  python3 art/leopard/portrait.py OUT.jpg [VIEW ...] [--level 0] [--clip NAME@SECONDS] [--size 1600x900] [--samples 48]
  python3 art/leopard/portrait.py OUT.png icon --size 1024x1024 --samples 200      its head alone on nothing, for the mod's window

The bones of a clip are laid on in numbers here; Blender only gets the finished shape. Views: side front34 back34 head face top under paw film."""
import argparse
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
VIEWS = {"icon": ((3.45, 1.78, 3.97), (0, 1.50, 1.62), 14.5), "side": ((11, 1.5, -.95), (0, 1.02, -.95), 33), "front34": ((5.2, 1.9, 6.0), (0, 1.05, -.2), 34), "back34": ((5.4, 2.6, -6.6), (0, 1.0, -.6), 36), "head": ((2.1, 1.75, 3.9), (0, 1.52, 1.45), 30), "face": ((.35, 1.70, 5.0), (0, 1.55, 1.7), 20),
         "top": ((2.0, 7.2, -.6), (0, 1.0, -.7), 40), "under": ((4.2, .25, 1.2), (0, .95, .1), 40), "paw": ((1.9, .55, 2.0), (.1, .22, .8), 28), "flank": ((3.2, 1.45, .1), (0, 1.2, .1), 30), "far": ((6.6, 2.6, 4.6), (0, .95, -.5), 60), "headside": ((3.4, 1.62, 1.75), (0, 1.56, 1.45), 26), "seat": ((3.0, 2.5, 2.3), (0, 1.40, .15), 34), "chest": ((1.6, 1.7, 4.4), (0, 1.25, .8), 30), "girth": ((3.4, 1.0, .5), (0, 1.15, .05), 34), "left": ((-11, 1.5, -.95), (0, 1.02, -.95), 33)}


def fade(drawn, out):
    """The neck goes out softly, down and behind."""
    import numpy as np
    from PIL import Image
    im = np.array(Image.open(drawn).convert("RGBA")).astype(float)
    y, x = np.mgrid[0:im.shape[0], 0:im.shape[1]] / np.array(im.shape[:2]).reshape(2, 1, 1)
    k = np.clip((1.0 - np.hypot(np.maximum(x - .45, 0) / .53, np.maximum(y - .45, 0) / .53)) / .35, 0, 1)
    im[..., 3] *= k * k * (3 - 2 * k)
    out.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(im.round().astype("u1"), "RGBA").save(out, optimize=True)
    print(out)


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
    ap.add_argument("--pack", type=Path, help="only write what Blender needs into this folder, for drawing on another machine: blender -b -P art/leopard/portrait.py -- FOLDER, from the mod's folder")
    ap.add_argument("--fade", type=Path, help="only the last step, on the icon that machine drew")
    a = ap.parse_args()
    if a.fade:
        return fade(a.fade, a.out)
    import numpy as np
    from kit import glb
    f = ROOT / "models/mounts/leopard" / ("leopard.glb" if not a.level else f"leopard_lod{a.level}.glb")
    doc, blob = glb.read(f)
    names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
    B = np.tile(np.eye(4), (len(names), 1, 1))
    if a.clip:
        import film
        name, at = a.clip.split("@")
        rig = film.rig_of("leopard")
        fr = film.see.clips.of(rig)[name]().frames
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
        if "COLOR_0" in p["attributes"]:
            z[m + ".C"] = g("COLOR_0").astype("f4")
        z[m + ".UV"], z[m + ".F"] = g("TEXCOORD_0"), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype("i4")
    icon = a.views == ["icon"]
    if icon:                                                                 # the head and a little neck, without tack
        z = {k: v for k, v in z.items() if k.split(".")[0] not in ("leather", "cloth", "metal")}
        for m in {k.split(".")[0] for k in z}:
            F = z[m + ".F"]
            z[m + ".F"] = F[z[m + ".P"][F][..., 2].max(1) > .78]
    np.savez(tmp / "m.npz", **z)
    w, h = map(int, a.size.split("x"))
    blocks = json.loads((ROOT / "blocks/leopard.materials.json").read_text())["materials"]
    (tmp / "job.json").write_text(json.dumps(dict(views=a.views, w=w, h=h, samples=a.samples, icon=icon, root="." if a.pack else str(ROOT), blocks=blocks)))
    if a.pack:
        a.pack.mkdir(parents=True, exist_ok=True)
        for name in ("m.npz", "job.json"):
            shutil.copy(tmp / name, a.pack / name)
        return
    p = subprocess.run(["blender", "-b", "--factory-startup", "--python-exit-code", "1", "--python", str(Path(__file__).resolve()), "--", str(tmp)], capture_output=True, text=True)
    if p.returncode:
        print(p.stdout[-3000:], p.stderr[-3000:])
        raise SystemExit(1)
    if icon:
        return fade(tmp / "icon.png", a.out)
    from PIL import Image
    ims = [Image.open(tmp / f"{v}.png").convert("RGB") for v in a.views]
    cols = 1 if len(ims) == 1 else 2
    s = Image.new("RGB", (w * cols, h * -(-len(ims) // cols)))
    for i, im in enumerate(ims):
        s.paste(im, (w * (i % cols), h * (i // cols)))
    a.out.parent.mkdir(parents=True, exist_ok=True)
    s.save(a.out, quality=92)
    print(a.out)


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
        T, L = mat.node_tree.nodes, mat.node_tree.links
        b = next(n for n in T if n.type == "BSDF_PRINCIPLED")
        k = next((v for want in (m, m.split("_")[0]) for n, v in job["blocks"].items() if n.split(".")[1] == want), {})

        def pic(path, plain):
            t = T.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(str(Path(job["root"]) / path), check_existing=True)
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
            if k.get("vertexColor") and m + ".C" in z.files:
                me.attributes.new("tone", "FLOAT_COLOR", "POINT").data.foreach_set("color", z[m + ".C"].astype("f4").ravel())
                tone = T.new("ShaderNodeAttribute")
                tone.attribute_name = "tone"
                x = T.new("ShaderNodeMix")
                x.data_type, x.blend_type = "RGBA", "MULTIPLY"
                x.inputs[0].default_value = 1
                L.new(c, x.inputs[6]), L.new(tone.outputs["Color"], x.inputs[7])
                c = x.outputs[2]
            L.new(c, b.inputs["Base Color"])
            if k.get("kind") == "dithered":
                L.new(t.outputs["Alpha"], b.inputs["Alpha"])
        if "normal" in k:
            n = T.new("ShaderNodeNormalMap")
            L.new(pic(k["normal"], True).outputs["Color"], n.inputs["Color"])
            L.new(n.outputs["Normal"], b.inputs["Normal"])
        if "metallicRoughness" in k:
            s = T.new("ShaderNodeSeparateColor")
            L.new(pic(k["metallicRoughness"], True).outputs["Color"], s.inputs[0])
            L.new(s.outputs[1], b.inputs["Roughness"]), L.new(s.outputs[2], b.inputs["Metallic"])
        else:
            b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = k.get("roughness", .6), k.get("metallic", 0)
        me.materials.append(mat)
    sc.render.film_transparent = job["icon"]
    bpy.ops.mesh.primitive_plane_add(size=200)
    if job["icon"]:
        bpy.context.object.is_shadow_catcher = False
        bpy.context.object.visible_camera = False
    g = bpy.data.materials.new("snow")
    g.use_nodes = True
    n = next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    n.inputs["Base Color"].default_value, n.inputs["Roughness"].default_value = (.30, .34, .33, 1), .9
    bpy.context.object.data.materials.append(g)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.data.color = 3.2, .03, (1, .95, .88)
    sun.rotation_euler = Vector((-.45, .62, -.66) if job["icon"] else (-.62, .35, -.72)).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(sun)
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (.55, .66, .80, 1), .5 if job["icon"] else .85
    sc.render.engine = "CYCLES"
    p = bpy.context.preferences.addons["cycles"].preferences
    kind = "METAL" if sys.platform == "darwin" else "OPTIX"
    p.compute_device_type = kind
    p.get_devices()
    for d in p.devices:
        d.use = d.type == kind
    sc.cycles.device, sc.cycles.samples, sc.cycles.use_denoising = "GPU", job["samples"], True
    sc.cycles.transparent_max_bounces = 96
    sc.view_settings.view_transform = "AgX"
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
