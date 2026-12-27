# SPDX-License-Identifier: MIT
"""Draws a scene of paces.py with Blender's Cycles on a graphics card: on the ground, or in the water with its bow wave and its wake, so that one sees how deep the animal lies.

  blender -b --factory-startup --python-exit-code 1 --python art/kit/film/wet.py -- <scene.npz> <folder> [--size 1920 540] [--rays 24] [--from 0] [--to 300] [--every 1] [--wake JSON]

--wake: what the water does, metres: nose, how far ahead the bow wave begins; high, the bow wave; wide, degrees of its arms; behind, how long it lasts; foam 0 to 1; long: how far behind the nose the
animal ends on the water; tail: the joint whose way leaves a trail; trail: how wide that is where it begins.
Pictures that are there already are left alone. Last line: LEFT <how many are missing>."""
import argparse
import json
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("scene")
ap.add_argument("out")
ap.add_argument("--size", type=int, nargs=2, default=[1920, 540])
ap.add_argument("--rays", type=int, default=24)
ap.add_argument("--from", type=int, default=0, dest="first")
ap.add_argument("--to", type=int, default=10 ** 9)
ap.add_argument("--every", type=int, default=1)
ap.add_argument("--wake", type=json.loads, default={})
o = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
T0 = time.time()
q = np.load(o.scene)
Z = lambda p: np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1)          # y up -> z up
os.makedirs(o.out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
pr = bpy.context.preferences.addons["cycles"].preferences
for kind in ("OPTIX", "CUDA"):
    try:
        pr.compute_device_type = kind
        pr.get_devices()
    except TypeError:
        continue
    has = [d for d in pr.devices if d.type == kind]
    if has:
        for d in pr.devices:
            d.use = d.type == kind
        sc.cycles.device = "GPU"
        break
print("draws on", sc.cycles.device, [d.name for d in pr.devices if d.use], flush=True)
cy = sc.cycles
cy.samples, cy.use_denoising, cy.use_adaptive_sampling = o.rays, True, False
cy.max_bounces, cy.diffuse_bounces, cy.glossy_bounces, cy.transparent_max_bounces, cy.caustics_reflective, cy.caustics_refractive = 4, 2, 2, 8, False, False
try:
    cy.denoiser = "OPTIX"
except TypeError:
    pass
sc.render.use_persistent_data = True
sc.render.resolution_x, sc.render.resolution_y = o.size
im = sc.render.image_settings
im.file_format, im.quality = "JPEG", 95
sc.view_settings.view_transform = "AgX"
sc.view_settings.exposure = .75


def nodes(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    return m, N, L, next(n for n in N if n.type == "BSDF_PRINCIPLED"), next(n for n in N if n.type == "OUTPUT_MATERIAL")


def plain(name, colour, rough=.8):
    m, N, L, b, _ = nodes(name)
    b.inputs["Base Color"].default_value = (*[float(c) for c in colour], 1)
    b.inputs["Roughness"].default_value = rough
    return m


def squares(name, a, c):
    """Squares of a metre: a foot that slides shows on them, and how fast it goes."""
    m, N, L, b, _ = nodes(name)
    g, k = N.new("ShaderNodeNewGeometry"), N.new("ShaderNodeTexChecker")
    L.new(g.outputs["Position"], k.inputs["Vector"])
    k.inputs["Scale"].default_value = 1.0
    k.inputs["Color1"].default_value, k.inputs["Color2"].default_value = (*a, 1), (*c, 1)
    L.new(k.outputs[0], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = .95
    return m


def mesh(name, P, F, mat, soft=True):
    P, F = Z(np.asarray(P, float)), np.asarray(F)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(P))
    me.vertices.foreach_set("co", P.astype("f4").ravel())
    n = F.shape[1]
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", F.astype("i4").ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, n, "i4"))
    me.polygons.foreach_set("use_smooth", np.full(len(F), soft))
    me.materials.append(mat)
    me.update(calc_edges=True)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


wo = bpy.data.worlds.new("w")
sc.world = wo
wo.use_nodes = True
bg = next(n for n in wo.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value, bg.inputs[1].default_value = (.56, .64, .74, 1), .8
su = bpy.data.lights.new("sun", "SUN")
su.energy, su.angle, su.color = 3.2, math.radians(2.5), (1, .94, .86)
so = bpy.data.objects.new("sun", su)
so.rotation_euler = Vector(Z(np.array([.62, .75, .30])).tolist()).to_track_quat("Z", "Y").to_euler()
sc.collection.objects.link(so)

parts = []
for k in sorted({k[:-2] for k in q.files if k.endswith(".J")}):
    P, J, w = q[f"{k}.P"], q[f"{k}.J"].astype(int), q[f"{k}.W"].astype("f4")
    parts.append((P, J, w, mesh(k, P, q[f"{k}.F"], plain(k, q[f"{k}.colour"], .3 if k.lower() == "eye" else .75))))
bones, cams, fps, speed = q["bones"], q["side"].astype(float), int(q["fps"]), float(q["speed"])
wet = float(q["water"]) if "water" in q.files else None
names = [str(n) for n in q["names"]]


def bent(i):
    for P, J, w, ob in parts:
        M = np.einsum("pk,pkab->pab", w, bones[i][J])
        ob.data.vertices.foreach_set("co", Z(np.einsum("pab,pb->pa", M[:, :, :3], P) + M[:, :, 3]).astype("f4").ravel())
        ob.data.update()


# --------------------------------------------------------------------------------------------------------------------------------------------- water
def smooth(x, a, b):
    s = np.clip((x - a) / (b - a), 0, 1)
    return s * s * (3 - 2 * s)


rng = np.random.default_rng(5)
WAVES = [(rng.uniform(.5, 1) * .012 * (l / 1.5) ** .7, 2 * math.pi / l, a, rng.uniform(0, 6.28)) for l, a in zip(np.geomspace(.45, 7, 16), rng.uniform(0, 6.28, 16))]
NOISE = rng.uniform(-1, 1, (256, 256))
NOISE = sum(np.roll(NOISE, (a, b), (0, 1)) for a in range(3) for b in range(3)) / 3


def rough(x, z, size):
    """Smooth noise that stands still in the world."""
    u, v = x / size, z / size
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    a, b = u - i, v - j
    a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    n = lambda p, r: NOISE[p % 256, r % 256]
    return (n(i, j) * (1 - a) + n(i + 1, j) * a) * (1 - b) + (n(i, j + 1) * (1 - a) + n(i + 1, j + 1) * a) * b


class Water:
    """A sheet round the animal that goes along with it; ripples stand in the world, bow wave and wake go with the animal."""

    def __init__(self, w):
        self.w = dict(nose=3.3, high=.0, wide=16, behind=9, foam=0.0, tail=None, body=.62, front=1.2, long=6.5, trail=.17) | w
        x = np.sort(np.r_[-np.geomspace(6, 650, 34), np.linspace(-5.95, 5.95, 200), np.geomspace(6, 650, 34)])
        z = np.sort(np.r_[-np.geomspace(14, 650, 36), np.linspace(-13.95, 6.95, 350), np.geomspace(7, 650, 36)])
        self.x, self.z = np.meshgrid(x, z, indexing="ij")
        a, b = len(x), len(z)
        i = np.arange(a * b).reshape(a, b)
        F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4)
        m, N, L, b_, end = nodes("water")
        N.remove(b_)
        clear, shine, foam, mix, top, fr, at = (N.new("ShaderNode" + k) for k in ("BsdfTransparent", "BsdfGlossy", "BsdfDiffuse", "MixShader", "MixShader", "Fresnel", "Attribute"))
        clear.inputs[0].default_value = (.50, .72, .74, 1)
        shine.inputs["Roughness"].default_value = .06
        shine.inputs["Color"].default_value = (.95, .97, 1, 1)
        foam.inputs["Color"].default_value = (.88, .92, .94, 1)
        fr.inputs["IOR"].default_value = 1.33
        at.attribute_name = "foam"
        L.new(fr.outputs[0], mix.inputs[0]), L.new(clear.outputs[0], mix.inputs[1]), L.new(shine.outputs[0], mix.inputs[2])
        geo, lace, more, less = (N.new("ShaderNode" + k) for k in ("NewGeometry", "TexNoise", "Math", "MapRange"))      # foam is lace: its holes stand still in the world
        lace.inputs["Scale"].default_value, lace.inputs["Detail"].default_value, lace.inputs["Roughness"].default_value = 5.5, 8, .72
        L.new(geo.outputs["Position"], lace.inputs["Vector"])
        more.operation = "ADD"
        L.new(at.outputs["Fac"], more.inputs[0]), L.new(next(s for s in lace.outputs if s.type == "VALUE"), more.inputs[1])
        less.inputs["From Min"].default_value, less.inputs["From Max"].default_value = .82, 1.16
        L.new(more.outputs[0], less.inputs["Value"])
        L.new(less.outputs["Result"], top.inputs[0]), L.new(mix.outputs[0], top.inputs[1]), L.new(foam.outputs[0], top.inputs[2])
        L.new(top.outputs[0], end.inputs["Surface"])
        P = np.stack([self.x, np.full_like(self.x, wet), self.z], -1).reshape(-1, 3)
        self.ob = mesh("water", P, F, m)
        self.foam = self.ob.data.attributes.new("foam", "FLOAT", "POINT")
        self.way = None
        if self.w["tail"]:
            j = names.index(self.w["tail"])
            tip = np.array([0, .5, -4.4]) if "tip" not in self.w else np.array(self.w["tip"])
            self.way = np.einsum("fab,b->fa", bones[:, j, :, :3], tip) + bones[:, j, :, 3]

    def set(self, i):
        w, go = self.w, i / fps * speed
        x, z = self.x, self.z
        Zw, t = z + go, i / fps
        h = sum(a * np.sin(k * (x * math.cos(d) + Zw * math.sin(d)) + p - math.sqrt(9.81 * k) * t) for a, k, d, p in WAVES)
        foam = np.zeros_like(h)
        back = w["nose"] - z                                                                                        # metres behind the nose
        if w["high"]:
            arm = math.tan(math.radians(w["wide"])) * np.maximum(back, 0) + .16
            shape = w["body"] * smooth(back, 0, w["front"] + 1.6)                                                   # as wide as the animal is there
            at = np.maximum(arm, shape + .10)
            d = np.abs(x) - at
            thick = .16 + .055 * np.maximum(back, 0)
            much = w["high"] * smooth(back, -.25, w["front"]) * np.exp(-np.maximum(back - w["front"], 0) / w["behind"])
            n = rough(x, Zw, .30) + .6 * rough(x, Zw, .13)
            crest = np.exp(-(d / thick) ** 2) * (1 + .22 * n)
            h = h + much * (crest - .55 * np.exp(-((d + 1.7 * thick) / (1.5 * thick)) ** 2))
            foam += np.clip(crest * (much / max(w["high"], 1e-6)) ** .6 * (1 + .25 * n), 0, 1) * w["foam"]
            near = np.exp(-((np.abs(x) - shape) / .13) ** 2) * smooth(back, .1, .8) * smooth(-back, -w["long"] - 3, -w["long"])          # along the flanks
            foam += w["foam"] * near * (.55 + .3 * n)
        if self.way is not None:
            zt = self.way[i][2] - go                                                                                # where the end of the tail is now, against the animal
            age = np.maximum(zt - z, 0) / max(speed, .1)
            k = np.clip(i - age * fps, 0, len(self.way) - 1)
            if i < 60:                                                                                              # what was before the film: the clip goes round
                k = i - age * fps
                n_ = self.w.get("beat", 32)
                k = np.where(k < 0, k % n_, k)
            mid = np.interp(k.ravel(), np.arange(len(self.way)), self.way[:, 0]).reshape(x.shape)
            wide = w["trail"] + .30 * np.sqrt(age)
            n = rough(x, Zw, .34) + .7 * rough(x, Zw, .15) + .5 * rough(x, Zw, .07)
            r = np.exp(-((x - mid) / wide) ** 2) * smooth(zt + .45 - z, 0, 1.1) * np.exp(-age / .55)              # it begins softly round the tip
            h = h + r * (.10 * n + .05) * w["high"] / .22
            foam += w["foam"] * np.clip(r * (1 + .35 * n), 0, 1)
        P = np.stack([x, wet + h, Zw], -1).reshape(-1, 3)
        self.ob.data.vertices.foreach_set("co", Z(P).astype("f4").ravel())
        self.foam.data.foreach_set("value", np.clip(foam, 0, .96).astype("f4").ravel())
        self.ob.data.update()


class Spray:
    """Drops that the bow throws aside and the end of the tail throws up: each flies its own way and falls back."""

    def __init__(self, water, n=4500):
        self.water, w = water, water.w
        r = np.random.default_rng(9)
        self.n, tail = n, (r.random(n) < .45) & (water.way is not None)
        self.t0 = r.uniform(-1, len(bones) / fps, n)
        now = np.clip(self.t0 * fps, 0, len(bones) - 1)
        side = r.choice([-1, 1], n)
        back = r.uniform(.3, 3.4, n)
        x = side * (w["body"] * smooth(back, 0, w["front"] + 1.6) + .08)
        z = w["nose"] - back
        big = r.random(n) ** 2
        v = np.stack([side * r.uniform(.6, 3.2, n), r.uniform(.8, 3.0, n) * (.5 + big), speed * r.uniform(.25, .75, n)], 1)
        if water.way is not None:
            X = np.stack([np.interp(now, np.arange(len(water.way)), water.way[:, k]) for k in range(3)], 1)
            go = now / fps * speed
            across = np.interp(now, np.arange(len(water.way)), np.gradient(water.way[:, 0]) * fps)
            x, z = np.where(tail, X[:, 0] + (w["trail"] - .17) * r.standard_normal(n), x), np.where(tail, X[:, 2] - go + r.uniform(-.1, .9, n), z)
            v[:, 0] = np.where(tail, across * r.uniform(.05, .45, n) + r.normal(0, .5, n), v[:, 0])
            v[:, 1] = np.where(tail, r.uniform(.8, 4.2, n), v[:, 1])
            v[:, 2] = np.where(tail, speed * r.uniform(-.02, .25, n), v[:, 2])
        self.p0 = np.stack([x, np.full(n, wet + .02), z + self.t0 * speed], 1)
        self.v, self.r = v, r.uniform(.004, .010, n) * (1 + 1.3 * big)
        O = np.array([[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]], float)
        T = np.array([[0, 2, 4], [2, 1, 4], [1, 3, 4], [3, 0, 4], [2, 0, 5], [1, 2, 5], [3, 1, 5], [0, 3, 5]])
        self.shape = O
        self.ob = mesh("spray", np.tile(O, (n, 1)), (T[None] + 6 * np.arange(n)[:, None, None]).reshape(-1, 3), plain("spray", (.90, .94, .96), .15))

    def set(self, i):
        t = i / fps - self.t0
        p = self.p0 + self.v * t[:, None] - np.stack([0 * t, 4.905 * t * t, 0 * t], 1)
        r = np.where((t > 0) & (p[:, 1] > wet - .05), self.r * smooth(t, 0, .05), 0)
        p[r == 0] = [0, -50, 0]
        self.ob.data.vertices.foreach_set("co", Z((p[:, None] + self.shape[None] * r[:, None, None]).reshape(-1, 3)).astype("f4").ravel())
        self.ob.data.update()


spray = None
far = 700
if wet is None:
    mesh("ground", [(-far, 0, -far), (far, 0, -far), (far, 0, far), (-far, 0, far)], [(0, 3, 2, 1)], squares("ground", (.23, .21, .17), (.165, .155, .125)), False)
    mesh("stones", q["stones.P"], q["stones.F"], plain("stones", (.24, .235, .22)), False)
    water = None
else:
    deep = wet - 2.6
    mesh("bed", [(-far, deep, -far), (far, deep, -far), (far, deep, far), (-far, deep, far)], [(0, 3, 2, 1)], squares("bed", (.10, .17, .17), (.075, .135, .14)), False)
    water = Water(o.wake)
    if water.w["foam"]:
        spray = Spray(water)
cam = bpy.data.cameras.new("c")
co = bpy.data.objects.new("c", cam)
sc.collection.objects.link(co)
sc.camera = co
cam.clip_start, cam.clip_end, cam.sensor_fit = .05, 2000, "HORIZONTAL"
name = lambda i: f"{o.out}/{i:05d}.jpg"
todo = [i for i in range(o.first, min(len(bones), o.to), o.every) if not os.path.exists(name(i))]
print("READY", round(time.time() - T0, 1), "s,", len(todo), "pictures to draw", flush=True)
T1 = time.time()
for n, i in enumerate(todo):
    bent(i)
    if water:
        water.set(i)
    if spray:
        spray.set(i)
    c = cams[i]
    e, at = Vector(Z(c[:3]).tolist()), Vector(Z(c[3:6]).tolist())
    z = (e - at).normalized()
    x = Vector((0, 0, 1)).cross(z).normalized()
    y = z.cross(x)
    co.matrix_world = Matrix(((x.x, y.x, z.x, e.x), (x.y, y.y, z.y, e.y), (x.z, y.z, z.z, e.z), (0, 0, 0, 1)))
    cam.angle_x = math.radians(c[6])
    sc.render.filepath = f"{o.out}/part-{o.first}.jpg"
    bpy.ops.render.render(write_still=True)
    os.replace(f"{o.out}/part-{o.first}.jpg", name(i))
    if n in (0, 9, 49):
        print(n + 1, "pictures,", round((time.time() - T1) / (n + 1), 2), "s each", flush=True)
print("DREW", len(todo), "in", round(time.time() - T1), "s")
print("LEFT", sum(not os.path.exists(name(i)) for i in range(o.first, min(len(bones), o.to), o.every)), flush=True)
