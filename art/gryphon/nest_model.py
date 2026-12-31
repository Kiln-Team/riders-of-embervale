# SPDX-License-Identifier: MIT
"""The gryphon's nest: models/mounts/gryphon/nest.glb with two simpler ones, models/textures/gryphon/nest_{albedo,normal}.png. "nest-hollow" in effect_blocks.py shows it.

  python3 art/gryphon/nest_model.py            (Pillow; calls blender for the pictures)

Two thousand sticks, straw and feathers are made here and drawn from right above: that is its picture. The model is a low mound with that picture on it, and on the mound some hundred loose sticks and feathers
that really stand out. Metres; y is up; its middle is where the animal lies, and its rim reaches 30 cm into the ground, for ground that isn't even."""
import json
import math
import struct
import subprocess
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
WORK = Path("/tmp/gryphon-nest")
ACROSS, SIZE = 5.9, 1024                                       # metres and pixels the picture is wide
RING, HIGH = 2.05, .34                                         # from the middle to the crest of the ring, and how high it is
CORNER = 146                                                   # pixels of each corner, outside of everything: bark, a feather, down
BARKS = 8
IVORY, BROWN, GOLD = (np.array(c) for c in ((.66, .58, .45), (.17, .10, .045), (.68, .40, .085)))


def height(r, a):
    """Of the mound, r metres from the middle on the side a: a crest that rises and sinks a little, flat inside, down into the ground outside."""
    top = HIGH * (1 + .16 * np.sin(3 * a + .7) + .10 * np.sin(5 * a + 2.1) + .06 * np.sin(11 * a))
    way = np.where(r < RING, (RING - r) / .42, (r - RING) / .52)
    ring_ = top * np.exp(-way ** 2 * 1.15)
    return .035 + ring_ - .62 * (np.maximum(r - RING - .15, 0) / .55) ** 1.3 if np.ndim(r) else float(height(np.array([r]), np.array([a]))[0])


# ------------------------------------------------------------------ in Blender: two pictures from above
def pictures():
    import bpy
    rng = np.random.default_rng(8)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    made = []

    def mesh(name, P, F, rgb):
        me = bpy.data.meshes.new(name)
        me.from_pydata(np.stack([P[:, 0], P[:, 2], P[:, 1]], -1).tolist(), [], np.asarray(F).tolist())       # Blender's up is z
        me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
        me.color_attributes.new("rgb", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.c_[rgb, np.ones(len(P))].astype("f4").ravel())
        o = bpy.data.objects.new(name, me)
        scene.collection.objects.link(o)
        made.append(o)

    def twigs(n):
        """Each is a bent, tapering stick, now and then with a fork."""
        k, P, F, C, b = 7, [], [], [], 0
        an = np.linspace(0, 2 * np.pi, k, endpoint=False)
        faces = np.array([(j * k + i, j * k + (i + 1) % k, (j + 1) * k + (i + 1) % k, (j + 1) * k + i) for j in range(6) for i in range(k)])
        for _ in range(n):
            a, r = rng.random() * 2 * np.pi, RING + .30 * rng.normal()
            y = max(height(r, a), 0) + .03 + .10 * rng.random()
            d = np.array([math.cos(a), .10 * rng.normal(), -math.sin(a)]) + .36 * rng.normal(size=3) * [1, .2, 1]
            d /= np.linalg.norm(d)
            L, thick = .35 + .85 * rng.random(), .007 + .014 * rng.random() ** 2
            mid = np.array([r * math.sin(a), y, r * math.cos(a)])
            u = np.cross(d, [0, 1, 0])
            u /= np.linalg.norm(u)
            v = np.cross(d, u)
            bend, kink, old = .07 * rng.normal(size=2), .02 * rng.normal(size=7), rng.random()
            col = (np.array([.19, .112, .055]) * (1 - old) + np.array([.40, .32, .22]) * old) * (.65 + .6 * rng.random())
            sticks = [(mid - d * L / 2, d, L, thick)]
            if rng.random() < .35:
                at = .35 + .4 * rng.random()
                e = d + (.7 if rng.random() < .5 else -.7) * u
                sticks.append((mid + d * L * (at - .5) + u * bend[0] * (1 - 4 * (at - .5) ** 2), e / np.linalg.norm(e), L * .38, thick * .6))
            for foot, way, long, t in sticks:
                s = np.linspace(0, 1, 7)
                arc = 1 - 4 * (s - .5) ** 2 if long == L else 0 * s
                line = foot + way * long * s[:, None] + (bend[0] * arc + kink * long * (long == L))[:, None] * u + (.4 * bend[1] * arc)[:, None] * v
                w = t * (1.05 - .65 * s) * (1 + .12 * rng.normal(size=7))
                P.append((line[:, None] + w[:, None, None] * (np.cos(an)[:, None] * u + np.sin(an)[:, None] * v)).reshape(-1, 3))
                broken = np.repeat((s < .02) | (s > .98), k)[:, None]
                shade = np.repeat(1 + .25 * rng.normal(size=7), k)[:, None] * (1 + .10 * rng.normal(size=(7 * k, 1)))
                C.append(np.clip(col * shade * (1 - broken) + np.array([.46, .36, .22]) * broken, .01, .8))
                F.append(faces + b)
                b += 7 * k
        mesh("twigs", np.concatenate(P), np.concatenate(F), np.concatenate(C))

    def straw(n):
        a, r = rng.random(n) * 2 * np.pi, (RING - .1) * np.sqrt(rng.random(n))
        way = a + math.pi / 2 + .8 * rng.normal(size=n)                          # trodden round by who turned in it
        L, w = .10 + .30 * rng.random(n), .0035 + .003 * rng.random(n)
        d, side = np.stack([np.sin(way), .06 * rng.normal(size=n), np.cos(way)], -1), np.stack([np.cos(way), 0 * way, -np.sin(way)], -1)
        mid = np.stack([r * np.sin(a), height(r, a) + .004 + .03 * rng.random(n), r * np.cos(a)], -1)
        e, w = d * L[:, None] / 2, w[:, None]
        old = rng.random(n)[:, None]
        c = (np.array([.42, .31, .13]) * (1 - old) + np.array([.24, .17, .08]) * old) * (.6 + .7 * rng.random((n, 1)))
        mesh("straw", np.stack([mid - e - side * w, mid - e + side * w, mid + e + side * w / 2, mid + e - side * w / 2], 1).reshape(-1, 3), np.arange(4 * n).reshape(-1, 4), np.repeat(c, 4, 0))

    def down(n):
        P, F, C, b = [], [], [], 0
        for _ in range(n):
            a, r, turn, L = rng.random() * 2 * np.pi, 1.7 * math.sqrt(rng.random()), rng.random() * 2 * np.pi, .10 * (.6 + .7 * rng.random())
            for _k in range(46):                                                  # fluff: thin hairs out of one end
                b_ = turn + .75 * rng.normal()
                p = np.array([r * math.sin(a), .055 + .03 * rng.random(), r * math.cos(a)])
                q = p + L * (.4 + .6 * rng.random()) * np.array([math.sin(b_), .10 * rng.normal(), math.cos(b_)])
                w = .0022 * np.array([math.cos(b_), 0, -math.sin(b_)])
                P += [p - w, p + w, q + w * .4, q - w * .4]
                F.append([b, b + 1, b + 2, b + 3])
                C += [np.array([.80, .75, .66]) * (.8 + .2 * rng.random())] * 4
                b += 4
        mesh("down", np.array(P), F, np.array(C))

    def ground():
        n = 121
        x, z = np.meshgrid(np.linspace(-ACROSS / 2, ACROSS / 2, n), np.linspace(-ACROSS / 2, ACROSS / 2, n))
        r = np.hypot(x, z)
        c = np.where((r < RING - .25)[..., None], np.array([.150, .108, .062]), np.array([.075, .050, .028])) * (1 + .22 * rng.normal(size=(n, n, 1)))
        F = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(n - 1) for i in range(n - 1)]
        mesh("ground", np.stack([x, np.maximum(height(r, np.arctan2(x, z)), -.1), z], -1).reshape(-1, 3), F, np.clip(c, .01, 1).reshape(-1, 3))

    twigs(3400)
    straw(9500)
    down(22)
    ground()

    def material(name, glow):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        n, link = m.node_tree.nodes, m.node_tree.links.new
        out = next(x for x in n if x.type == "OUTPUT_MATERIAL")
        if glow:                                                                  # its normal as a colour: right, ahead, up
            g, half, e = n.new("ShaderNodeNewGeometry"), n.new("ShaderNodeVectorMath"), n.new("ShaderNodeEmission")
            half.operation = "MULTIPLY_ADD"
            half.inputs[1].default_value = half.inputs[2].default_value = (.5, .5, .5)
            link(g.outputs["Normal"], half.inputs[0])
            link(half.outputs[0], e.inputs[0])
            link(e.outputs[0], out.inputs["Surface"])
        else:
            c, d = n.new("ShaderNodeVertexColor"), n.new("ShaderNodeBsdfDiffuse")
            c.layer_name = "rgb"
            link(c.outputs[0], d.inputs[0])
            link(d.outputs[0], out.inputs["Surface"])
        return m

    scene.world = bpy.data.worlds.new("w")                                        # light from the whole sky, as much as shows each colour as it is where nothing covers it
    scene.world.use_nodes = True
    sky = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    sky.inputs[0].default_value, sky.inputs[1].default_value = (1, 1, 1, 1), 1.12
    cam = bpy.data.cameras.new("cam")
    cam.type, cam.ortho_scale = "ORTHO", ACROSS
    eye = bpy.data.objects.new("cam", cam)
    eye.location = (0, 0, 5)
    scene.collection.objects.link(eye)
    scene.camera = eye
    scene.render.engine = "CYCLES"
    scene.cycles.use_denoising = False
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format, scene.render.image_settings.color_mode = "PNG", "RGB"
    scene.render.threads_mode, scene.render.threads = "FIXED", 6
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    for name, samples in (("albedo", 96), ("normal", 24)):
        m = material(name, name == "normal")
        for o in made:
            o.data.materials.clear()
            o.data.materials.append(m)
        if name == "normal":
            scene.view_settings.view_transform = "Raw"
        scene.cycles.samples = samples
        scene.render.filepath = str(WORK / f"{name}.png")
        bpy.ops.render.render(write_still=True)


# ------------------------------------------------------------------ outside: the corners, the model, the files
def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-7) ** (1 / 2.4) - .055)


def corners(albedo, normal):
    """Bark in the upper left, eight sticks of it side by side; its feather in the upper right, down below that one."""
    rng = np.random.default_rng(4)
    y, x = np.mgrid[0:CORNER, 0:CORNER] / (CORNER - 1)
    k = np.minimum((x * BARKS).astype(int), BARKS - 1)
    old = rng.random(BARKS)[k][..., None]
    grain = np.repeat(rng.normal(size=(CORNER // 9 + 2, CORNER)), 9, 0)[:CORNER]
    ring_ = np.repeat(rng.normal(size=(CORNER, BARKS)), CORNER // BARKS + 1, 1)[:, :CORNER]
    c = (np.array([.19, .112, .055]) * (1 - old) + np.array([.40, .32, .22]) * old) * (1 + .16 * grain + .09 * ring_ + .06 * rng.normal(size=x.shape))[..., None] * (.8 + .5 * rng.random(BARKS))[k][..., None]
    albedo[:CORNER, :CORNER] = srgb(np.clip(c, .012, .8))
    slope = np.clip(.10 * np.gradient(grain, axis=1), -.5, .5)
    normal[:CORNER, :CORNER] = np.dstack([.5 - slope / 2, .5 + 0 * slope, np.sqrt(1 - slope ** 2) / 2 + .5])
    s, u = 1 - y, 2 * x - 1                                                        # the quill is below
    b = s - .16 * np.abs(u)
    step = lambda a_, b_: np.clip((b - a_) / (b_ - a_), 0, 1)[..., None]
    f = (IVORY * (1 - step(.44, .50)) + BROWN * step(.44, .50)) * (1 - step(.60, .65)) + GOLD * step(.60, .65)
    f = f * (.90 + .10 * np.sin(170 * b))[..., None] * np.where(np.abs(u) < .05, 1.10, 1)[..., None]
    albedo[:CORNER, -CORNER:] = srgb(f)
    normal[:CORNER, -CORNER:] = np.dstack([.5 + .16 * u, .5 + .06 * np.cos(170 * b), np.full_like(u, .97)])
    return albedo, normal


def model(sticks, feathers, rounds, around):
    """Corners, normals, uv, triangles."""
    rng = np.random.default_rng(15)
    P, N, U, F, n = [], [], [], [], 0

    def add(p, no, uv, f):
        nonlocal n
        P.append(p), N.append(no), U.append(uv), F.append(np.asarray(f) + n)
        n += len(p)

    r = np.r_[0, np.linspace(.5, 1.45, 3), np.linspace(1.62, 2.72, rounds)]                     # the mound
    a = np.linspace(0, 2 * np.pi, around + 1)
    R, A = np.meshgrid(r, a, indexing="ij")
    rough = .028 * rng.normal(size=R.shape) * (R > 1.5) * (R < 2.6)
    rough[:, -1] = rough[:, 0]
    H = height(R, A) + rough
    p = np.stack([R * np.sin(A), H, R * np.cos(A)], -1)
    e = 1e-3
    dr, da = (height(R + e, A) - height(R - e, A)) / 2 / e, (height(R, A + e) - height(R, A - e)) / 2 / e / np.maximum(R, .05)
    no = np.stack([-dr * np.sin(A) - da * np.cos(A), np.ones_like(R), -dr * np.cos(A) + da * np.sin(A)], -1)
    no /= np.linalg.norm(no, axis=-1, keepdims=True)
    uv = np.stack([.5 + p[..., 0] / ACROSS, .5 - p[..., 2] / ACROSS], -1)
    i, j = np.meshgrid(np.arange(len(r) - 1), np.arange(around), indexing="ij")
    i, j = i.ravel(), j.ravel()
    q = lambda x, y: x * (around + 1) + y
    f = np.concatenate([np.stack([q(i, j), q(i + 1, j), q(i + 1, j + 1)], -1), np.stack([q(i, j), q(i + 1, j + 1), q(i, j + 1)], -1)[i > 0]])
    add(p.reshape(-1, 3), no.reshape(-1, 3), uv.reshape(-1, 2), f)

    bark = CORNER / SIZE
    sides, rows = 4, 5
    for s_ in range(sticks):                                                                     # loose sticks: along the ring, some of them out of it
        a, r = 2 * np.pi * (s_ + rng.random()) / sticks * 7, RING + .28 * rng.normal()
        out, fell = rng.random() < .22, rng.random() < .17
        r = 2.52 + .40 * rng.random() if fell else r
        L, t = .45 + .85 * rng.random(), .009 + .013 * rng.random() ** 2
        d = np.array([math.cos(a), 0, -math.sin(a)]) + (.95 if out else .30) * rng.normal() * np.array([math.sin(a), 0, math.cos(a)])
        d /= np.linalg.norm(d)
        s = np.linspace(-.5, .5, rows)
        u = np.cross(d, [0, 1, 0])
        line = np.array([r * math.sin(a), 0, r * math.cos(a)]) + d * L * s[:, None] + u * (.10 * rng.normal() * (1 - 4 * s ** 2))[:, None] * L
        far, at = np.hypot(line[:, 0], line[:, 2]), np.arctan2(line[:, 0], line[:, 2])
        on = height(far, at)
        lift = np.polyval(np.polyfit(s, on, 1), s)                                              # a stick is straight: it bridges what the mound has bent
        line[:, 1] = np.maximum(np.maximum(lift, .02) + max((on - lift).max(), 0) * .55 + .010 + .05 * rng.random() + (.16 * rng.random() * (s + .5) if out else 0), on - .02)
        if fell:
            line[:, 1] = .012 + .03 * rng.random()
        w = t * (1.05 - .55 * (s + .5))
        way = np.gradient(line, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        x_ = np.cross(way, [0, 1, 0])
        x_ /= np.linalg.norm(x_, axis=1, keepdims=True)
        y_ = np.cross(x_, way)
        an = np.linspace(0, 2 * np.pi, sides + 1)
        no = np.cos(an)[None, :, None] * x_[:, None] + np.sin(an)[None, :, None] * y_[:, None]
        p = line[:, None] + no * w[:, None, None]
        k = rng.integers(BARKS)
        uv = np.stack(np.broadcast_arrays((k + .12 + .76 * np.abs(np.linspace(-1, 1, sides + 1))[None]) / BARKS * bark, (.03 + .94 * (s + .5))[:, None] * bark), -1)
        i, j = np.meshgrid(np.arange(rows - 1), np.arange(sides), indexing="ij")
        i, j = i.ravel(), j.ravel()
        q = lambda x, y: x * (sides + 1) + y
        f = np.concatenate([np.stack([q(i, j), q(i, j + 1), q(i + 1, j + 1)], -1), np.stack([q(i, j), q(i + 1, j + 1), q(i + 1, j)], -1)])
        add(p.reshape(-1, 3), no.reshape(-1, 3), uv.reshape(-1, 2), f)

    for s_ in range(feathers):                                                                   # its feathers, in the bed and caught in the ring: cut to their outline, so nothing has to be see-through
        a, r, turn = rng.random() * 2 * np.pi, (1.55 * math.sqrt(rng.random()) if s_ % 4 else RING + .25 * rng.normal()), rng.random() * 2 * np.pi
        L = .34 + .22 * rng.random()
        s = np.array([0, .16, .24, .42, .64, .82, .94, 1.])
        w = np.array([.007, .010, .062, .092, .100, .088, .052, .010]) * L
        curl, bow = .16 * L * (.4 + rng.random()), .12 * L * rng.normal()
        d, u = np.array([math.sin(turn), 0, math.cos(turn)]), np.array([math.cos(turn), 0, -math.sin(turn)])
        mid = np.array([r * math.sin(a), 0, r * math.cos(a)])
        base = mid + d * (L * (s - .5))[:, None] + u * (bow * (s - .3) ** 2 * 2)[:, None]
        y0 = height(np.hypot(base[:, 0], base[:, 2]), np.arctan2(base[:, 0], base[:, 2])).max() + (.02 if r < 1.6 else .07)
        side = np.array([-1, 0, 1])
        p = base[:, None] + u * (side[None, :, None] * w[:, None, None]) + np.array([0, 1, 0]) * (y0 + curl * (s - .35) ** 2 * 1.6 + .0)[:, None, None] - np.array([0, 1, 0]) * (np.abs(side)[None, :, None] * w[:, None, None] * .35)
        uv = np.stack(np.broadcast_arrays(1 - bark + bark * (.5 + side[None] * .49 * (w / w.max())[:, None]), bark * (.99 - .98 * s)[:, None]), -1)
        no = np.broadcast_to(np.array([0, 1., 0]), p.shape)
        i, j = np.meshgrid(np.arange(7), np.arange(2), indexing="ij")
        i, j = i.ravel(), j.ravel()
        q = lambda x, y: x * 3 + y
        f = np.concatenate([np.stack([q(i, j), q(i + 1, j), q(i + 1, j + 1)], -1), np.stack([q(i, j), q(i + 1, j + 1), q(i, j + 1)], -1)])
        add(p.reshape(-1, 3), no.reshape(-1, 3), uv.reshape(-1, 2), f)
        if s_ % 4 == 0:                                                                          # one that stands off the ring is seen from below too
            add(p.reshape(-1, 3), -no.reshape(-1, 3), uv.reshape(-1, 2), f[:, ::-1])
    P, N, U, F = np.concatenate(P), np.concatenate(N), np.concatenate(U), np.concatenate(F)
    c = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])                                  # every triangle faces the way its corners do
    wrong = (c * N[F].mean(1)).sum(-1) < 0
    F[wrong] = F[wrong][:, ::-1]
    F = F[np.linalg.norm(c, axis=1) > 1e-9]
    return P.astype("<f4"), N.astype("<f4"), U.astype("<f4"), F.astype("<u2" if len(P) < 65535 else "<u4")


def write(path, P, N, U, F):
    sys.path.insert(0, str(ROOT / "art/kit"))
    import glb
    blob, views, at = b"", [], 0
    for a, target in ((P, 34962), (N, 34962), (U, 34962), (F.reshape(-1), 34963)):
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": a.nbytes, "target": target})
        blob += a.tobytes() + b"\0" * (-a.nbytes % 4)
    kind = {2: 5123, 4: 5125}[F.itemsize]
    doc = {"asset": {"version": "2.0", "generator": "art/gryphon/nest_model.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0, "name": path.stem}],
           "meshes": [{"name": path.stem, "primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2}, "indices": 3, "material": 0}]}], "materials": [{"name": "nest", "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .92}}],
           "accessors": [{"bufferView": 0, "componentType": 5126, "count": len(P), "type": "VEC3", "min": P.min(0).tolist(), "max": P.max(0).tolist()}, {"bufferView": 1, "componentType": 5126, "count": len(P), "type": "VEC3"},
                         {"bufferView": 2, "componentType": 5126, "count": len(P), "type": "VEC2"}, {"bufferView": 3, "componentType": kind, "count": int(F.size), "type": "SCALAR"}], "bufferViews": views}
    glb.write(path, doc, blob)
    print(path.name, len(F), "triangles", len(P), "corners, from", P.min(0).round(2), "to", P.max(0).round(2))


def main():
    from PIL import Image
    WORK.mkdir(exist_ok=True)
    if "again" not in sys.argv:
        subprocess.run(["blender", "-b", "--factory-startup", "--python-exit-code", "1", "--python", __file__], check=True, stdout=subprocess.DEVNULL)
    load = lambda n: np.asarray(Image.open(WORK / f"{n}.png").convert("RGB")) / 255.
    albedo, normal = corners(load("albedo").copy(), load("normal").copy())
    v = normal * 2 - 1                                                                         # the sticks' own slopes, without those the mound has anyway; a stick's side is steeper than a picture can say
    v[..., :2] *= .8
    v[..., 2] = np.maximum(v[..., 2], .25)
    v /= np.linalg.norm(v, axis=-1, keepdims=True)
    out = ROOT / "packs/heights" / "models/textures/gryphon"
    for name, a in (("albedo", albedo), ("normal", v / 2 + .5)):
        Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(out / f"nest_{name}.png", optimize=True)
    for tail, numbers in (("", (330, 14, 15, 88)), ("_lod1", (120, 8, 9, 48)), ("_lod2", (0, 0, 6, 28))):
        write(ROOT / "packs/heights" / f"models/mounts/gryphon/nest{tail}.glb", *model(*numbers))


if "bpy" in sys.modules or "--python" in sys.argv:
    pictures()
elif __name__ == "__main__":
    main()
