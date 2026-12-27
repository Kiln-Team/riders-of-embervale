# SPDX-License-Identifier: MIT
"""A short film of the game's own fox (glb, strips of hair and pictures as the game gets them) with a rider, drawn in Blender on the card: gallop, bends, the mouse leap.

  python3 art/fox/showfilm.py OUT.mp4 [--size 1280x720] [--samples 32] [--jobs 2]        the film
  python3 art/fox/showfilm.py OUT.jpg --only gallop:0,30 leap:70,90,110 [--cols 3]         single pictures of it (shot : picture numbers)

The bones are laid on in numbers here; Blender only gets finished shapes. The way through the air is the mod's (src/Leaping.cs), as in the leopard's tale.py."""
import argparse
import json
import math
import os
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
FPS = 60
SKY = (.70, .755, .78)


def outside():
    import numpy as np
    sys.path[:0] = [str(HERE), str(ROOT / "art"), str(ROOT / "art/leopard")]
    os.environ.setdefault("LEOPARD_OUT", os.environ.get("FOX_OUT", "."))
    import ridden
    import see
    import tale
    from kit import animal, body, clips, glb, turning
    from kit.space import smooth
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out", type=Path)
    ap.add_argument("--only", nargs="*")
    ap.add_argument("--size", default="1280x720")
    ap.add_argument("--samples", type=int, default=32)
    ap.add_argument("--every", type=int, default=1, help="only every so many pictures, as quickly shown: a draft")
    ap.add_argument("--close", default="", help="with --only: near or behind, a camera at the rider instead of the film's")
    ap.add_argument("--jobs", type=int, default=2)
    ap.add_argument("--cols", type=int, default=2)
    a = ap.parse_args()
    an = animal.load("fox")
    rig = body.Rig(str(ROOT / an["model"]["file"]), an)
    makers = clips.of(rig)
    doc, blob = glb.read(ROOT / "models/mounts/fox/fox.glb")
    names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
    figure = see.Cast([])
    plain = ridden.body

    def grown():
        """The figure with arms as short as the player's: one sees whether the hands reach."""
        b = plain()
        for side in (-1, 1):
            k = .524 / b.reach(side)
            for j in ridden.rider.ARM[side][2:6]:
                b.t[j] = b.t[j] * k
        b.W, b.P = b.fk(b.L, b.t)
        return b
    ridden.body = grown
    seen = {}

    def fox(n):
        if n not in seen:
            c = makers[n]()
            seen[n] = np.array([[f.get(j, np.eye(4)) for j in names] for f in c.frames]), c
        return seen[n][0]

    def rider(n):
        if "saddle:" + n not in seen:
            P, R, _ = ridden.places(n, "fox")
            mv = ridden.moves(P, R) if figure.parts else ridden.add(figure, P, R)
            seen["saddle:" + n] = np.array([[f[k] for k in figure.names] for f in mv])
        return seen["saddle:" + n]

    def placed(x, y, z, head=0.0):
        W = np.eye(4)
        c, s = math.cos(math.radians(head)), math.sin(math.radians(head))
        W[:3, :3], W[:3, 3] = [[c, 0, s], [0, 1, 0], [-s, 0, c]], (x, y, z)
        return W

    # ---- on its way: one gait at one speed, bends mixed in
    fox("gallop")
    v = seen["gallop"][1].speed[1]
    n = len(fox("gallop")) - 1
    rate = turning.at(an["turns"]["rate"], v)

    def journey(seconds, share):
        x = z = head = 0.0
        out = []
        for i in range(round(seconds * FPS)):
            s = share(i / FPS)
            side, w, k = ("left" if s > 0 else "right"), abs(s), i % n
            A, B = fox("gallop")[k], rider("saddle_gallop")[k]
            if w > 1e-4:
                A, B = A * (1 - w) + fox("gallop_" + side)[k] * w, B * (1 - w) + rider("saddle_gallop_" + side)[k] * w
            W = placed(x, 0, z, head)
            out.append((W @ A, W @ B, (x, 0, z), head))
            half = math.radians(head + s * rate / FPS / 2)
            x, z, head = x + math.sin(half) * v / FPS, z + math.cos(half) * v / FPS, head + s * rate / FPS
        return out

    def leap(high=2.3, ahead=5.0, before=.35, after=.55):
        way = tale.arc(high)
        air = len(fox("leap_spring")) - 1
        rows = [("idle", "saddle", i, i, 0, 0) for i in range(round(before * FPS))]
        rows += [("leap_gather", "saddle_leap_gather", i, i, 0, 0) for i in range(len(fox("leap_gather")) - 1)]
        for i, y in enumerate(way):
            q = i - air
            rows.append((("leap_spring", "saddle_leap_spring", i, i) if q < 0 else ("leap_fly", "saddle_leap_spring", q, i)) + (y, ahead * i / FPS))
        far = ahead * (len(way) - 1) / FPS
        rows += [("leap_land", "saddle_leap_land", i, i, 0, far) for i in range(1, len(fox("leap_land")) - 1)] + [("idle", "saddle", i, i, 0, far) for i in range(round(after * FPS))]
        A = np.array([fox(c)[i % (len(fox(c)) - 1) if c in ("idle", "leap_fly") else min(i, len(fox(c)) - 1)] for c, _, i, _, _, _ in rows])
        B = np.array([rider(c)[min(i, len(rider(c)) - 1)] for _, c, _, i, _, _ in rows])
        for T, at in ((A, 0), (B, 1)):                                    # a new clip takes over within a few pictures, as the game's graph does it
            Z = T.copy()
            for i in range(1, len(rows)):
                if rows[i][at] != rows[i - 1][at]:
                    k = {"leap_spring": 4, "leap_fly": 7, "leap_land": 3, "saddle_leap_spring": 4, "saddle_leap_land": 3}.get(rows[i][at], 12)
                    for j in range(min(k, len(rows) - i)):
                        w = smooth((j + 1) / (k + 1))
                        T[i + j] = T[i - 1] * (1 - w) + Z[i + j] * w
        return [(placed(0, y, z) @ p, placed(0, y, z) @ q, (0, y, z), 0.0) for p, q, (_, _, _, _, y, z) in zip(A, B, rows)]

    def followed(rows, times=8, wide=9):
        """Where a camera looks that follows softly."""
        p = np.array([r[2] for r in rows], float)
        q = np.concatenate([2 * p[:1] - p[wide:0:-1], p, 2 * p[-1:] - p[-2:-wide - 2:-1]])
        for _ in range(times):
            q = np.concatenate([q[:1], (q[:-2] + q[1:-1] + q[2:]) / 3, q[-1:]])
        return q[wide:wide + len(p)]
    shots = {}                                                          # name: pictures, cameras (eye, at, degrees), where the sun stands
    morning = (.62, .60, .48)

    def round_it(p, angle, far, high, at=1.42, ahead=-.20, deg=40):
        """A camera beside it; angle: 0 in front, 90 at its left, 180 behind."""
        q = math.radians(angle)
        return (p[0] + far * math.sin(q), high, p[2] + far * math.cos(q) + ahead), (p[0], at, p[2] + ahead), deg
    straight = journey(3.6, lambda t: 0.0)
    shots["gallop"] = straight, [round_it(p, 40 + 62 * smooth(i / 215), 8.3 - .5 * smooth(i / 215), 1.55) for i, p in enumerate(followed(straight))], morning
    # as the player sees it: from behind and above, the camera comes round a little late
    bends = journey(4.6, lambda t: smooth(t, .35, .85) - 2 * smooth(t, 2.0, 2.8) + smooth(t, 4.0, 4.6))
    P, late, look = followed(bends), 0.0, []
    for p, r in zip(P, bends):
        late += (r[3] - late) / FPS * 2.6
        q = math.radians(late + 14)
        look.append(((p[0] - 8.6 * math.sin(q), 3.0, p[2] - 8.6 * math.cos(q)), (p[0] + .8 * math.sin(q), 1.35, p[2] + .8 * math.cos(q)), 44))
    shots["bends"] = bends, look, (-.10, .62, -.78)
    jump = leap()
    P = followed(jump)
    shots["leap"] = jump, [((8.8, 1.5 + .30 * p[1], p[2] * .6 + 3.6), (0, 1.66 + .85 * p[1], p[2] * .92 + .10), 49) for p in P], morning
    f = lambda i: i * .4 + round((.35 + .80) * FPS)  # noqa: E731
    slow, eyes = [], []
    for i in range(round(3.1 * FPS)):
        k, w = int(f(i)), f(i) % 1
        A, B = jump[k], jump[k + 1]
        slow.append((A[0] * (1 - w) + B[0] * w, A[1] * (1 - w) + B[1] * w, tuple(np.array(A[2]) * (1 - w) + np.array(B[2]) * w), 0.0))
        p = P[k] * (1 - w) + P[k + 1] * w
        eyes.append(((6.4, 1.45 + .45 * p[1], p[2] * .5 + 7.4), (0, 1.76 + .86 * p[1], p[2] * .9), 49))
    shots["slow"] = slow, eyes, morning
    print({k: (len(r), round(len(r) / FPS, 2)) for k, (r, *_) in shots.items()}, "gallop", v, "m/s, turns", rate, "degrees a second")

    wanted = [(k, i) for k, (r, *_) in shots.items() for i in range(0, len(r), a.every)]
    if a.only:
        wanted = [(o.split(":")[0], int(i)) for o in a.only for i in o.split(":")[1].split(",")]
    if a.close:
        for k, (r, looks, *_) in shots.items():
            for i, (_, _, p, head) in enumerate(r):
                q, (dx, dy, dz) = math.radians(head), {"near": (3.0, 2.6, 2.3), "behind": (-1.7, 3.4, -3.6)}[a.close]
                at = lambda x, y, z: (p[0] + x * math.cos(q) + z * math.sin(q), p[1] + y, p[2] - x * math.sin(q) + z * math.cos(q))  # noqa: E731
                looks[i] = at(dx, dy, dz), at(0, 2.05, .35), 36
    tmp = Path(tempfile.mkdtemp(dir="/dev/shm"))
    z = {}
    for p in doc["meshes"][0]["primitives"]:
        m = doc["materials"][p["material"]]["name"]
        g = lambda k: glb.numbers(doc, blob, p["attributes"][k], True)  # noqa: E731
        z |= {m + ".P": g("POSITION"), m + ".N": g("NORMAL"), m + ".UV": g("TEXCOORD_0"), m + ".J": glb.numbers(doc, blob, p["attributes"]["JOINTS_0"]).astype(int), m + ".W": g("WEIGHTS_0"),
              m + ".F": glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype("i4")}
    rows = [shots[k][0][i] for k, i in wanted]
    np.savez(tmp / "m.npz", **z)
    np.savez(tmp / "way.npz", fox=np.array([r[0] for r in rows], "f4"), rider=np.array([r[1] for r in rows], "f4"), eye=np.array([shots[k][1][i][0] for k, i in wanted]), at=np.array([shots[k][1][i][1] for k, i in wanted]),
             deg=np.array([shots[k][1][i][2] for k, i in wanted]), sun=np.array([shots[k][2] for k, i in wanted]), path=np.concatenate([np.array([r[2] for r in shots[k][0]])[::6] for k in shots]))
    np.savez(tmp / "figure.npz", **{f"{i}.{k}": x for i, (P_, F_, J_, _, c) in enumerate(figure.parts) for k, x in (("P", P_), ("F", F_), ("J", J_[:, 0]), ("c", np.array(c)))})
    w, h = map(int, a.size.split("x"))
    jobs = 1 if a.only else a.jobs
    base = dict(w=w, h=h, samples=a.samples, root=str(ROOT), blocks=json.loads((ROOT / "blocks/fox.materials.json").read_text())["materials"])
    ps = []
    for j in range(jobs):
        part = np.array_split(np.arange(len(wanted)), jobs)[j]
        (tmp / f"job{j}.json").write_text(json.dumps(base | dict(pictures=[int(x) for x in part])))
        ps.append(subprocess.Popen(["blender", "-b", "--factory-startup", "-t", "4", "--python-exit-code", "1", "--python", str(Path(__file__).resolve()), "--", str(tmp), str(j)], stdout=open(tmp / f"log{j}", "w"), stderr=subprocess.STDOUT))
    bad = [j for j, p in enumerate(ps) if p.wait()]
    if bad:
        print((tmp / f"log{bad[0]}").read_text()[-3000:])
        raise SystemExit(1)
    a.out.parent.mkdir(parents=True, exist_ok=True)
    if a.only:
        from PIL import Image
        ims = [Image.open(tmp / f"{i:05d}.png").convert("RGB") for i in range(len(wanted))]
        s = Image.new("RGB", (w * a.cols, h * -(-len(ims) // a.cols)))
        for i, im in enumerate(ims):
            s.paste(im, (w * (i % a.cols), h * (i // a.cols)))
        s.save(a.out, quality=90)
    else:
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS // a.every), "-i", str(tmp / "%05d.png"), "-c:v", "libx264", "-crf", "17", "-preset", "slow", "-threads", "4", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(a.out)], check=True)
    subprocess.run(["rm", "-r", str(tmp)])
    print(a.out)


def inside(tmp, j):
    import bpy
    import numpy as np
    from mathutils import Matrix, Vector
    sys.path.insert(0, str(HERE))
    tmp = Path(tmp)
    job = json.loads((tmp / f"job{j}.json").read_text())
    z, way, fig = np.load(tmp / "m.npz"), np.load(tmp / "way.npz"), np.load(tmp / "figure.npz")
    sc = bpy.context.scene
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    up = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)  # noqa: E731  y up -> z up

    def matter(name, colour, rough=.9):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (*colour, 1), rough
        return m, b

    def hazy(m, b, begin=16, full=95):
        """What is far away goes over into the colour of the air."""
        T, L = m.node_tree.nodes, m.node_tree.links
        end = next(n for n in T if n.type == "OUTPUT_MATERIAL")
        far, r, e, x = T.new("ShaderNodeCameraData"), T.new("ShaderNodeMapRange"), T.new("ShaderNodeEmission"), T.new("ShaderNodeMixShader")
        r.inputs[1].default_value, r.inputs[2].default_value, r.inputs[4].default_value = begin, full, .93
        e.inputs[0].default_value, e.inputs[1].default_value = (*SKY, 1), .80
        L.new(far.outputs["View Distance"], r.inputs[0]), L.new(r.outputs[0], x.inputs[0]), L.new(b.outputs[0], x.inputs[1]), L.new(e.outputs[0], x.inputs[2]), L.new(x.outputs[0], end.inputs[0])

    def thing(name, P, F, m):
        me = bpy.data.meshes.new(name)
        me.from_pydata(P.tolist(), [], F.tolist())
        me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
        me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        sc.collection.objects.link(ob)
        return ob
    # ---- the fox
    import portrait
    skins = []
    for m in sorted({k.split(".")[0] for k in z.files}):
        mat, b = matter(m, (.5, .5, .5))
        portrait.clothe(mat, b, next((v for n, v in job["blocks"].items() if n.split(".")[1] == m), {}), job["root"])
        P, U, F = up(z[m + ".P"]), z[m + ".UV"], z[m + ".F"]
        ob = thing(m, P, F, mat)
        ob.data.uv_layers.new(name="uv").data.foreach_set("uv", (U[F.ravel()] * [1, -1] + [0, 1]).astype("f4").ravel())
        skins.append((ob, z[m + ".P"], z[m + ".N"], z[m + ".J"], z[m + ".W"].astype("f4")))
    # ---- who rides it
    limbs = []
    for i in sorted({int(k.split(".")[0]) for k in fig.files}):
        mat, _ = matter(f"rider{i}", tuple(fig[f"{i}.c"]), .75)
        limbs.append((thing(f"rider{i}", up(fig[f"{i}.P"]), fig[f"{i}.F"], mat), fig[f"{i}.P"], int(fig[f"{i}.J"][0])))
    # ---- a meadow at the edge of a wood
    rng = np.random.default_rng(4)
    path = way["path"][:, [0, 2]]
    g, b = matter("ground", (.1, .1, .05))
    T, L = g.node_tree.nodes, g.node_tree.links
    co, no, ra = T.new("ShaderNodeTexCoord"), T.new("ShaderNodeTexNoise"), T.new("ShaderNodeValToRGB")
    no.inputs["Scale"].default_value, no.inputs["Detail"].default_value = .55, 9
    L.new(co.outputs["Object"], no.inputs["Vector"]), L.new(no.outputs[0], ra.inputs[0]), L.new(ra.outputs[0], b.inputs["Base Color"])
    ra.color_ramp.elements[0].position, ra.color_ramp.elements[0].color = .34, (.030, .045, .014, 1)
    ra.color_ramp.elements[1].position, ra.color_ramp.elements[1].color = .68, (.115, .105, .040, 1)
    hazy(g, b)
    thing("ground", np.array([[-300, -300, 0], [300, -300, 0], [300, 300, 0], [-300, 300, 0]], float), np.array([[0, 1, 2], [0, 2, 3]]), g)
    greens = []
    for i, c in enumerate(((.060, .105, .022), (.095, .130, .030), (.150, .140, .050))):
        m, b = matter(f"grass{i}", c, .8)
        hazy(m, b)
        greens.append(m)
    S, tiles = 8.0, []
    for i, (count, tall) in enumerate(((5200, .15), (5200, .13), (2600, .24))):
        at = rng.uniform(-S / 2, S / 2, (count // 6, 2)).repeat(6, 0) + rng.normal(0, .055, (count // 6 * 6, 2))
        k = len(at)
        a, hgt, lean = rng.uniform(0, 2 * np.pi, k), tall * rng.uniform(.5, 1.25, k), rng.uniform(.15, .7, k)
        across, over = np.stack([np.cos(a), np.sin(a)], 1) * .0075, np.stack([-np.sin(a), np.cos(a)], 1)
        up_ = lambda s: (hgt * s)[:, None]  # noqa: E731
        q = lambda s, side, w: np.concatenate([at + across * side * w + over * (lean * hgt * s * s)[:, None], up_(s) - .004], 1)  # noqa: E731
        P = np.stack([q(0, -1, 1), q(0, 1, 1), q(.55, 1, .75), q(.55, -1, .75), q(1, 0, 0)], 1).reshape(-1, 3)
        o = np.arange(k)[:, None] * 5
        F = np.concatenate([o + [0, 1, 2], o + [0, 2, 3], o + [3, 2, 4]])
        tiles.append(thing(f"tile{i}", P, F, greens[i]).data)
        bpy.data.objects.remove(bpy.data.objects[f"tile{i}"])
    lo, hi = path.min(0) - 36, path.max(0) + 36
    for x in np.arange(lo[0], hi[0], S):
        for y in np.arange(lo[1], hi[1], S):
            if np.linalg.norm(path - (x, y), axis=1).min() > 34:
                continue
            for i, me in enumerate(tiles):
                ob = bpy.data.objects.new("grass", me)
                ob.matrix_world = Matrix.Translation((x, -y, 0)) @ Matrix.Rotation(rng.integers(4) * np.pi / 2, 4, "Z")
                sc.collection.objects.link(ob)
    bark, b = matter("bark", (.060, .045, .032))
    hazy(bark, b)
    leaf, b = matter("leaf", (.035, .070, .020))
    hazy(leaf, b)
    a = np.linspace(0, 2 * np.pi, 14, endpoint=False)
    eyes = way["eye"][:, [0, 2]]
    for _ in range(420):
        p = rng.uniform(lo - 20, hi + 20)
        if np.linalg.norm(path - p, axis=1).min() < 11 or np.linalg.norm(eyes - p, axis=1).min() < 7:
            continue
        r, bow = rng.uniform(.22, .7), rng.normal(0, .35, 2)
        steps = np.array([0, .25, .8, 3, 7, 13, 20., 34, 60])
        thick = r * np.array([1.9, 1.35, 1.08, 1, .9, .78, .66, .55, .4])
        P = np.concatenate([np.stack([p[0] + bow[0] * h / 7 + np.cos(a) * t * (1 + .10 * np.sin(3 * a + r * 40)), -p[1] + bow[1] * h / 7 + np.sin(a) * t, np.full(len(a), h - .02)], 1) for h, t in zip(steps, thick)])
        n = len(a)
        F = np.array([[i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k] for i in range(len(steps) - 1) for k in range(n)])
        thing("trunk", P, F[:6 * n], bark)
        thing("trunk", P, F[6 * n:], bark).visible_shadow = False          # up out of the picture, but it takes no light from the way
        if rng.random() < .8:                                             # a fern or bush at its foot
            k = 46
            t, h, l = rng.uniform(0, 2 * np.pi, k), rng.uniform(.5, 1.3, k), rng.uniform(.6, 1.5, k)
            o = np.stack([np.cos(t), np.sin(t)], 1)
            s = np.stack([-o[:, 1], o[:, 0]], 1) * .10
            c = np.array([p[0], -p[1]]) + o * (r + .05)
            P = np.stack([np.c_[c, np.zeros(k)], np.c_[c + o * l[:, None] * .45 - s, h], np.c_[c + o * l[:, None] * .45 + s, h], np.c_[c + o * l[:, None], h * .75]], 1).reshape(-1, 3)
            q = np.arange(k)[:, None] * 4
            thing("fern", P, np.concatenate([q + [0, 1, 2], q + [1, 3, 2]]), leaf)
    # ---- light, camera
    sun = None
    for key, to, much, colour, deg in (("sun", (.62, .60, .48), 4.8, (1, .89, .73), 2.5), ("fill", (-.55, .35, .76), .55, (.82, .88, 1.0), 40)):
        ob = bpy.data.objects.new(key, bpy.data.lights.new(key, "SUN"))
        ob.data.energy, ob.data.angle, ob.data.color = much, np.radians(deg), colour
        ob.rotation_euler = Vector((to[0], -to[2], to[1])).to_track_quat("Z", "Y").to_euler()
        sc.collection.objects.link(ob)
        sun = ob if key == "sun" else sun
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (*SKY, 1), .80
    sc.render.engine = "CYCLES"
    p = bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type = "OPTIX"
    p.get_devices()
    for d in p.devices:
        d.use = d.type == "OPTIX"
    sc.cycles.device, sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.transparent_max_bounces, sc.cycles.max_bounces = "GPU", job["samples"], True, 16, 4
    sc.render.use_persistent_data = True
    sc.view_settings.view_transform, sc.view_settings.look = "AgX", "AgX - Medium High Contrast"
    sc.render.resolution_x, sc.render.resolution_y = job["w"], job["h"]
    sc.render.image_settings.color_mode = "RGB"
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    t = lambda p: Vector((p[0], -p[2], p[1]))  # noqa: E731
    for i in job["pictures"]:
        B = way["fox"][i]
        for ob, P, N, J, W in skins:
            M = np.einsum("nk,nkij->nij", W, B[J])
            me = ob.data
            me.vertices.foreach_set("co", up(np.einsum("nij,nj->ni", M[:, :3, :3], P) + M[:, :3, 3]).astype("f4").ravel())
            me.normals_split_custom_set_from_vertices(up(np.einsum("nij,nj->ni", M[:, :3, :3], N)).tolist())
            me.update()
        for ob, P, k in limbs:
            M = way["rider"][i][k]
            ob.data.vertices.foreach_set("co", up(P @ M[:3, :3].T + M[:3, 3]).astype("f4").ravel())
            ob.data.update()
        to = way["sun"][i]
        sun.rotation_euler = Vector((to[0], -to[2], to[1])).to_track_quat("Z", "Y").to_euler()
        cam.data.angle = np.radians(way["deg"][i])
        cam.matrix_world = Matrix.Translation(t(way["eye"][i])) @ (t(way["at"][i]) - t(way["eye"][i])).to_track_quat("-Z", "Y").to_matrix().to_4x4()
        sc.render.filepath = str(tmp / f"{i:05d}.png")
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    if "bpy" in sys.modules or "--python" in sys.argv:
        inside(*sys.argv[-2:])
    else:
        outside()
