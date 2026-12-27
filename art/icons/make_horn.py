"""The War Horn's icon: blender -b --factory-startup --python make_horn.py -- <out.png> [size] [samples]
A carved ox horn with steel bands, a brass-lipped bell and a strap. Everything is made here: no outside sources."""
import math
import os
import sys
import tempfile

import bpy
import numpy as np

a = sys.argv[sys.argv.index('--') + 1:]; OUT = a[0]; SIZE = int(a[1]) if len(a) > 1 else 512; SPP = int(a[2]) if len(a) > 2 else 96
rng = np.random.default_rng(3)


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


# ---- the curve: mouthpiece up left, belly at the bottom, bell up right and turned to the viewer
def spline(P, n):
    P = np.asarray(P, float); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1) ** .5)]; t = np.linspace(0, d[-1], n); out = np.zeros((n, P.shape[1]))
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); D = np.r_[2 * d[0] - d[1], d, 2 * d[-1] - d[-2]]
    for k, x in enumerate(t):
        i = min(np.searchsorted(d, x, side='right') - 1, len(P) - 2) + 1; h = D[i + 1] - D[i]; u = (x - D[i]) / h
        m0 = (Q[i + 1] - Q[i - 1]) / (D[i + 1] - D[i - 1]) * h; m1 = (Q[i + 2] - Q[i]) / (D[i + 2] - D[i]) * h
        out[k] = (2 * u ** 3 - 3 * u ** 2 + 1) * Q[i] + (u ** 3 - 2 * u ** 2 + u) * m0 + (-2 * u ** 3 + 3 * u ** 2) * Q[i + 1] + (u ** 3 - u ** 2) * m1
    return out


N = 400
C = spline([(-.93, .10, .62), (-.88, .06, .30), (-.72, .02, -.10), (-.40, 0, -.42), (.02, -.02, -.50), (.42, -.12, -.30), (.68, -.34, .06)], N)
s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; s /= s[-1]
C = np.stack([np.interp(np.linspace(0, 1, N), s, C[:, k]) for k in range(3)], 1); U = np.linspace(0, 1, N); LEN = np.linalg.norm(np.diff(C, axis=0), axis=1).sum()
T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
F = np.zeros_like(C); f = np.array([0, -1., 0])                                                      # parallel frame
for i in range(N):
    f = f - T[i] * (f @ T[i]); f /= np.linalg.norm(f); F[i] = f
B = np.cross(T, F)
RAD = lambda u: .040 + .235 * np.asarray(u) ** 1.35 + .045 * ss(.90, 1.0, u)


def at(u):
    i = np.asarray(u) * (N - 1); return [np.stack([np.interp(i, np.arange(N), A[:, k]) for k in range(3)], -1) for A in (C, T, F, B)]


def tube(name, prof, mat, n=128, uvs=True):
    """prof: rows of (u along the horn, radius). Closed ring by ring."""
    prof = np.asarray(prof, float); c, t, f, b = at(np.clip(prof[:, 0], 0, 1)); over = (prof[:, 0] - np.clip(prof[:, 0], 0, 1))[:, None] * LEN; c = c + t * over
    th = np.linspace(0, 2 * np.pi, n, endpoint=False); V = (c[:, None] + prof[:, 1, None, None] * (np.cos(th)[None, :, None] * f[:, None] + np.sin(th)[None, :, None] * b[:, None])).reshape(-1, 3)
    m = len(prof); Fc = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(m - 1) for j in range(n)]
    me = bpy.data.meshes.new(name); me.from_pydata(V.tolist(), [], Fc); uv = me.uv_layers.new(name='UVMap')
    k = 0
    for i in range(m - 1):
        for j in range(n):
            for (q, r) in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)):
                uv.data[k].uv = (prof[q, 0], r / n); k += 1
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(mat); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


# ---- the carving, as a height map and a colour map over (u, angle)
W, H = 4096, 1024
u = (np.arange(W) + .5)[None] / W; v = (np.arange(H) + .5)[:, None] / H; Hh = np.zeros((H, W)); groove = np.zeros((H, W))
R = RAD(u); arc = v * 2 * np.pi * R                                                                      # metres round the horn


def noise(nu, nv, seed):
    g = np.random.default_rng(seed).random((nv, nu + 1)); x = u * nu; i = np.floor(x).astype(int).clip(0, nu - 1); fx = ss(0, 1, x - i); y = v * nv; j = np.floor(y).astype(int); fy = ss(0, 1, y - j); j0, j1 = j % nv, (j + 1) % nv
    return (g[j0, i] * (1 - fx) + g[j0, i + 1] * fx) * (1 - fy) + (g[j1, i] * (1 - fx) + g[j1, i + 1] * fx) * fy


def cut(d, w):
    """A V groove round distance zero, width w metres."""
    return np.clip(1 - np.abs(d) / w, 0, 1)


def knot(u0, u1, turns):
    """Three strands plaited round the horn, over and under."""
    mid, half = (u0 + u1) / 2, (u1 - u0) / 2; inside = ss(u0, u0 + .004, u) * ss(u1, u1 - .004, u); w = half * LEN * .27; best = np.full((H, W), -1.); edge = np.zeros((H, W))
    for k in range(3):
        ph = 2 * np.pi * (turns * v + k / 3); d = (u - (mid + .66 * half * np.sin(ph))) * LEN / np.sqrt(1 + (.66 * half * LEN * 2 * np.pi * turns * np.cos(ph) / (2 * np.pi * RAD(mid))) ** 2); z = np.sin(2 * ph) * .5
        body = np.sqrt(np.clip(1 - (d / w) ** 2, 0, 1)); on = np.abs(d) < w; h = body + z * .9; take = on & (h > best); best = np.where(take, h, best); rim = np.clip((np.abs(d) - w * .72) / (w * .28), 0, 1) * on; edge = np.where(take, rim, np.where(on, edge, edge))
    lay = np.where(best > -1, np.clip(best, -.4, 1.4), -1.1); return inside, lay, np.where(best > -1, edge, 1.)


for a0, a1, n in ((.315, .425, 3), (.700, .840, 4)):
    ins, lay, edge = knot(a0, a1, n); Hh += ins * (lay * .013 - .010); groove = np.maximum(groove, ins * np.clip(edge ** .7 * .95 + (lay < -1) * 1., 0, 1))
    for e in (a0 - .010, a0 - .002, a1 + .002, a1 + .010):
        g = cut((u - e) * LEN, .007); Hh -= .007 * g; groove = np.maximum(groove, g)
# a row of wolf teeth beside each plait, and a spiral of small cuts on the narrow end
for e, n, sg in ((.445, 22, 1), (.685, 30, -1)):
    tri = np.abs(((v * n) % 1) - .5) * 2; h = (u - e) * sg / .030; g = ((h > 0) & (h < 1 - tri)) * 1.; g = g * np.clip((1 - tri - h) * 6, 0, 1) * np.clip(h * 8, 0, 1); Hh -= .008 * g; groove = np.maximum(groove, g * .9)
tw = cut(((u * 26 + v) % 1 - .5) / 26 * LEN, .007) * ss(.10, .115, u) * ss(.262, .25, u); Hh -= .006 * tw; groove = np.maximum(groove, tw)
grain = noise(24, 90, 1) * .5 + noise(70, 260, 2) * .3 + noise(200, 512, 4) * .2; Hh += (grain - .5) * .0045
cr = cut(noise(10, 60, 7) - .5, .018) * ss(.42, .6, noise(9, 14, 8)); groove = np.maximum(groove, cr * .5); Hh -= cr * .0015
age = noise(7, 7, 9) * .6 + noise(26, 20, 10) * .4
base = lin('#dcb873') * (1 - ss(.36, .06, u)[..., None]) + lin('#2a1a11') * ss(.36, .06, u)[..., None]                       # a dark tip, as horn has
base = base * (1 - .55 * ss(.45, .75, age)[..., None]) + lin('#8f5a24') * .55 * ss(.45, .75, age)[..., None]
base = base * (.74 + .52 * grain[..., None]); wear = ss(.0, .008, Hh)[..., None]; col = base * (1 - .88 * np.clip(groove, 0, 1)[..., None]) + lin('#1d0e06') * .88 * np.clip(groove, 0, 1)[..., None]; col = col * (1 + .12 * wear)
D = tempfile.mkdtemp(prefix='horn_', dir=os.path.dirname(os.path.abspath(OUT)))


def image(name, A, data):
    A = np.asarray(A, 'f4'); A = np.repeat(A[..., None], 3, 2) if A.ndim == 2 else A; im = bpy.data.images.new(name, A.shape[1], A.shape[0], float_buffer=True); im.colorspace_settings.name = 'Non-Color' if data else 'Linear Rec.709'
    im.pixels.foreach_set(np.concatenate([A, np.ones(A.shape[:2] + (1,), 'f4')], 2).ravel()); im.update(); return im


def material(name, color=(1, 1, 1), rough=.5, metal=0., img=None, height=None, dist=.02, bump=None, coat=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*color, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .25
    if img is not None:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = image(name + '_c', img, False); nt.links.new(t.outputs[0], b.inputs['Base Color'])
    if height is not None:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = image(name + '_h', height, True); q = nt.nodes.new('ShaderNodeBump'); q.inputs['Strength'].default_value = 1; q.inputs['Distance'].default_value = dist; nt.links.new(t.outputs[0], q.inputs['Height']); nt.links.new(q.outputs[0], b.inputs['Normal'])
    if bump:
        sc, st, stretch = bump; tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = stretch; no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = sc; no.inputs['Detail'].default_value = 6; q = nt.nodes.new('ShaderNodeBump'); q.inputs['Strength'].default_value = st; q.inputs['Distance'].default_value = .02
        nt.links.new(tc.outputs['Object'], mp.inputs[0]); nt.links.new(mp.outputs[0], no.inputs['Vector']); nt.links.new(no.outputs[0], q.inputs['Height']); nt.links.new(q.outputs[0], b.inputs['Normal'])
        r = nt.nodes.new('ShaderNodeValToRGB'); e = r.color_ramp.elements; e[0].position = .35; e[1].position = .62; e[0].color = (*[c * .45 for c in color], 1); e[1].color = (*color, 1); nt.links.new(no.outputs[0], r.inputs[0]); nt.links.new(r.outputs[0], b.inputs['Base Color'])
    return m


HORN = material('horn', rough=.38, img=col, height=(Hh - Hh.min()) / (Hh.max() - Hh.min()), dist=float(Hh.max() - Hh.min()), coat=.35)
DARK = material('inside', lin('#2c1a10'), .8); STEEL = material('steel', lin('#c3c8cf'), .30, 1., bump=(9, .25, (1, 1, 1))); BRASS = material('brass', lin('#dda544'), .27, 1., bump=(12, .18, (1, 1, 1))); LEATHER = material('leather', lin('#8a4a22'), .55, bump=(16, .5, (1, 1, 1)))

tube('horn', [(x, float(RAD(x))) for x in np.linspace(.0, .985, 360)], HORN); tube('inside', [(x, float(RAD(x)) - .016) for x in np.linspace(.99, .55, 60)], DARK)


def band(u0, u1, mat, thick=.016, lip=.010, rope=0):
    """A metal ring: a flat body with a rolled bead at both ends."""
    n = 40; x = np.linspace(u0, u1, n); r = RAD(x) + thick; q = np.linspace(0, np.pi, 9)
    P = [(u0, float(RAD(u0)) - .004)] + [(x[i], r[i]) for i in range(n)] + [(u1, float(RAD(u1)) - .004)]; tube('band', P, mat)
    for e in (u0, u1):
        w = lip / LEN; rr = float(RAD(e)) + thick; tube('bead', [(e + w * math.cos(t), rr + lip * math.sin(t)) for t in np.linspace(0, 2 * np.pi, 17)], BRASS if mat is STEEL else STEEL)


def studs(e, n, r, mat, lift=.014):
    c, t, f, b = [q[0] for q in at(np.array([e]))]
    for k in range(n):
        th = 2 * np.pi * (k + .5) / n; d = math.cos(th) * f + math.sin(th) * b; bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=(c + d * (float(RAD(e)) + lift)).tolist(), segments=20, ring_count=12); o = bpy.context.object; o.data.materials.append(mat); bpy.ops.object.shade_smooth()


band(.862, .898, STEEL, .014, .010); band(.915, .985, STEEL, .018, .013); studs(.950, 14, .021, BRASS, .018); band(.545, .610, STEEL, .016, .011); studs(.5775, 10, .017, BRASS, .016); band(.075, .100, BRASS, .012, .008); band(.262, .286, STEEL, .012, .009)
e = 1.0; R1 = float(RAD(1.0)); tube('lip', [(.985 + (.030 * math.cos(t)) / LEN, R1 + .008 + .030 * math.sin(t)) for t in np.linspace(0, 2 * np.pi, 25)], BRASS)
tube('mouth', [(.02, .040), (.012, .056), (-.012, .060), (-.030, .072), (-.046, .078), (-.056, .070), (-.052, .050), (-.03, .024), (.0, .018)], BRASS)

# ---- the strap: from a ring on the belly band over the top to a ring behind the mouthpiece
def ring(e, th, rad=.052, wire=.011):
    c, t, f, b = [q[0] for q in at(np.array([e]))]; d = math.cos(th) * f + math.sin(th) * b; p = c + d * (float(RAD(e)) + .012 + rad * .8); w = np.linspace(0, 2 * np.pi, 41)[:-1]; V, Fc = [], []
    for i, x in enumerate(w):
        o = math.cos(x) * d + math.sin(x) * t
        V += [(p + o * (rad + wire * math.cos(y)) + np.cross(d, t) * wire * math.sin(y)).tolist() for y in np.linspace(0, 2 * np.pi, 13)[:-1]]
    Fc = [(i * 12 + j, i * 12 + (j + 1) % 12, ((i + 1) % 40) * 12 + (j + 1) % 12, ((i + 1) % 40) * 12 + j) for i in range(40) for j in range(12)]; me = bpy.data.meshes.new('ring'); me.from_pydata(V, [], Fc); me.materials.append(STEEL)
    for q in me.polygons:
        q.use_smooth = True
    o = bpy.data.objects.new('ring', me); bpy.context.scene.collection.objects.link(o); return p + d * rad * .45


up = lambda e: (lambda f, b: math.atan2(b[2], f[2]))(*[q[0] for q in at(np.array([e]))][2:])
p0, p1 = ring(.274, up(.274)), ring(.880, up(.880)); q0, q1 = p0 + np.array([.0, .03, -.02]), p1 + np.array([0, .03, -.02])
S = spline([q0, q0 + [.03, .08, .24], (-.42, .24, .54), (-.06, .32, .70), (.28, .28, .56), q1 + [-.03, .16, .20], q1], 160); Ts = np.gradient(S, axis=0); Ts /= np.linalg.norm(Ts, axis=1, keepdims=True); side = np.array([.10, -1., .12]); side = side - Ts * (Ts @ side)[:, None]; side /= np.linalg.norm(side, axis=1, keepdims=True); nrm = np.cross(Ts, side)
tw = np.radians(38 + 16 * np.sin(np.linspace(0, 7, 160)))[:, None]; wd = side * np.sin(tw) + nrm * np.cos(tw); nn = np.cross(Ts, wd); hw, ht = .050, .011
prof = [(-1, -.6), (-.9, -1), (.9, -1), (1, -.6), (1, .6), (.9, 1), (-.9, 1), (-1, .6)]; V = [(S[i] + wd[i] * hw * x + nn[i] * ht * y).tolist() for i in range(160) for x, y in prof]; Fc = [(i * 8 + j, i * 8 + (j + 1) % 8, (i + 1) * 8 + (j + 1) % 8, (i + 1) * 8 + j) for i in range(159) for j in range(8)]
me = bpy.data.meshes.new('strap'); me.from_pydata(V, [], Fc); me.materials.append(LEATHER); o = bpy.data.objects.new('strap', me); bpy.context.scene.collection.objects.link(o); o.modifiers.new('b', 'SUBSURF').render_levels = 1
THREAD = material('thread', lin('#d9b878'), .8)
for sg in (-1, 1):
    for i in range(6, 154, 4):
        for face in (-1, 1):
            p = S[i] + wd[i] * hw * .74 * sg + nn[i] * ht * 1.05 * face; bpy.ops.mesh.primitive_uv_sphere_add(radius=.0062, location=p.tolist(), segments=8, ring_count=6); o = bpy.context.object; o.scale = (1, 1, 1); o.data.materials.append(THREAD)

# ---- light and camera
for n in ('Cube', 'Light', 'Camera'):
    if n in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects[n])
sc = bpy.context.scene; w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == 'BACKGROUND'); tc = nt.nodes.new('ShaderNodeTexCoord'); sp = nt.nodes.new('ShaderNodeSeparateXYZ'); mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value = -1; rp = nt.nodes.new('ShaderNodeValToRGB'); el = rp.color_ramp.elements
el[0].color = (.02, .017, .015, 1); el[1].color = (.30, .38, .52, 1)
for p, c in ((.40, (.05, .04, .035, 1)), (.52, (.20, .17, .14, 1)), (.68, (1.0, .95, .85, 1)), (.78, (.30, .34, .42, 1))):
    el.new(p).color = c
nt.links.new(tc.outputs['Generated'], sp.inputs[0]); nt.links.new(sp.outputs[2], mr.inputs[0]); nt.links.new(mr.outputs[0], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = .75


def area(loc, en, size, col, to=(0, 0, 0)):
    l = bpy.data.lights.new('l', 'AREA'); l.energy = en; l.size = size; l.color = col; o = bpy.data.objects.new('l', l); o.location = loc; from mathutils import Vector; o.rotation_euler = (Vector(to) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)


area((-2.2, -2.6, 2.8), 170, 1.0, (1, .93, .82)); area((2.8, -1.6, .4), 26, 2.0, (.75, .85, 1)); area((1.2, 2.4, 2.2), 150, .8, (1, .90, .74)); area((-2.6, 1.6, -.6), 60, .8, (.7, .82, 1))
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; from mathutils import Vector
d = Vector((.10, -1, .16)).normalized(); mid = Vector((-.06, -.05, .085)); cam.location = mid + d * 6; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = 2.13
sc.render.engine = 'CYCLES'; sc.cycles.samples = SPP; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'; sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = SIZE; sc.view_settings.view_transform = 'AgX'
try:
    sc.view_settings.look = 'AgX - Medium High Contrast'
except TypeError:
    pass
sc.view_settings.exposure = .25; sc.render.image_settings.color_mode = 'RGBA'; sc.render.filepath = os.path.abspath(OUT); bpy.ops.render.render(write_still=True); os.rmdir(D)
