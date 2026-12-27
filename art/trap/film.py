# SPDX-License-Identifier: MIT
"""blender -b --python film.py -- <film.npz> <out folder> <view> [first last step] : what fall.py worked out, in clay. Views: archer, side, near, top. A picture for each time in the file."""
import math
import os
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import her
W = sys.argv[sys.argv.index('--') + 1:]; SRC, OUT, VIEW = W[:3]; A = np.asarray; MODELS = os.environ.get('MODELS', HERE + '/../../models/'); FAST = os.environ.get('ENGINE', 'eevee') == 'fast'; SIZE = [int(x) for x in os.environ.get('SIZE', '1280 720').split()]
VIEWS = {'archer': ((-20, 1.75, 22), (0, 3.4, 6.5), 36), 'side': ((27, 3.2, 7), (0, 3.6, 6.6), 40), 'near': ((10.5, 5.2, 17.5), (0, 2.6, 7.2), 52), 'nearleft': ((-10.5, 5.2, 15.5), (0, 2.6, 7.2), 52), 'top': ((0.01, 26, 5), (0, 0, 6.5), 48), 'back': ((7, 6, -9), (0, 2.5, 7), 50)}
d = np.load(SRC); N = d['net']; Z = N.shape[0]; up = lambda V: np.stack([V[..., 0], -V[..., 2], V[..., 1]], -1)
bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene


def clay(name, c, rough=.8):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = rough; m.diffuse_color = (*c, 1); return m


def mesh(name, V, F, mat, smooth=True):
    F = A(F); me = bpy.data.meshes.new(name); me.vertices.add(len(V)); me.vertices.foreach_set('co', up(A(V, np.float32)).ravel()); k = F.shape[1]; me.loops.add(F.size); me.loops.foreach_set('vertex_index', F.ravel().astype(np.int32)); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, F.size, k, dtype=np.int32)); me.polygons.foreach_set('use_smooth', np.full(len(F), smooth)); me.update(calc_edges=True); me.materials.append(mat); o = bpy.data.objects.new(name, me); S.collection.objects.link(o); return o


def moved(o, V): o.data.vertices.foreach_set('co', up(A(V, np.float32)).ravel()); o.data.update()


class Ropes:
    """Tubes along the net's ropes."""
    def __init__(s, sides=7):
        D, X = d['down'], d['across']; s.sides = sides; s.lines = [(l, .047 if i in (0, len(D) - 1) else .036) for i, l in enumerate(D)] + [(l, .055 if v in (0, 13, len(X) - 1) else .034) for v, l in enumerate(X)] + [(l, .047) for l in np.split(d['guys'], np.cumsum(d['guy'])[:-1])] + [(A([int(k), int(j)]), .02) for k, j, w in d['bars']]; F, c = [], 0; s.piece, s.at_ = [], []
        for i, (l, _) in enumerate(s.lines):
            k, j = np.meshgrid(np.arange(len(l) - 1), np.arange(sides), indexing='ij'); k, j = k.ravel(), j.ravel(); q = (j + 1) % sides; F.append(c + np.stack([k * sides + j, k * sides + q, (k + 1) * sides + q, (k + 1) * sides + j], 1)); s.piece.append(np.stack([l[k], l[k + 1]], 1)); s.at_.append(np.stack([np.full(len(k), i), k], 1)); c += len(l) * sides
        s.F, s.piece, s.at_ = np.concatenate(F), np.concatenate(s.piece), np.concatenate(s.at_)

    def at(s, P):
        out = []; an = np.arange(s.sides) * 2 * np.pi / s.sides
        for l, r in s.lines:
            Q = P[l]; T = np.gradient(Q, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-9; n = np.cross(T, [.31, .23, .92]); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9; b = np.cross(T, n); out.append((Q[:, None] + r * (np.cos(an)[None, :, None] * n[:, None] + np.sin(an)[None, :, None] * b[:, None])).reshape(-1, 3))
        return np.concatenate(out)


rope, skin, wing, wood, steel, glow = clay('rope', (.30, .17, .08)), clay('her', (.30, .30, .31)), clay('wing', (.36, .34, .33)), clay('wood', (.20, .15, .11)), clay('steel', (.13, .24, .22), .45), clay('core', (.9, .4, .1))
H = her.Her(MODELS + 'sized/dragon_lod1.glb', 9.9); M = d['bones']; dragon = mesh('her', H.V, H.F, skin); dragon.data.materials.append(wing); dragon.data.polygons.foreach_set('material_index', np.char.find(H.part[H.F[:, 0]].astype(str), 'wing').clip(-1, 0).astype(np.int32) + 1)
R = Ropes(); net = mesh('net', R.at(N[0]), R.F, rope); bars = []
for (k, j, w), three in zip(d['bars'], d['three']):
    n = 3 if three else 1
    for q in range(n): bars.append((int(k), int(j), A([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]) * [.066, .051, .225] + [(q - (n - 1) / 2) * .15, 0, 0]))
BF = A([[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [0, 2, 6, 4], [1, 5, 7, 3]])


def hung(P):
    out = []
    for k, j, B in bars:          # each hangs from its rope; j is its middle
        L = P[j] - P[k]; L = L / (np.linalg.norm(L) + 1e-9); s = np.cross([.02, .03, 1.], L); s /= np.linalg.norm(s) + 1e-9; out.append(P[j] + B @ np.stack([s, np.cross(L, s), L]))
    return np.concatenate(out)


iron = mesh('bars', hung(N[0]), np.concatenate([BF + 8 * i for i in range(len(bars))]), steel, False); posts = []
for side, name in ((1, 'post_a'), (-1, 'post_b')):
    g = her.Glb(f'{MODELS}trap/{name}_lod1.glb')
    for m in g.j['meshes']:
        for p in m['primitives']:
            V = g.read(p['attributes']['POSITION']).astype(float); lo = A([side * 6.375, 0, 0])
            if abs(V[:, 0].mean()) < 4: V = V + lo
            posts.append((mesh(name, V, g.read(p['indices']).reshape(-1, 3), wood if 'post' in g.j['materials'][p['material']]['name'] else steel), V, side))
print('POSTS', [(p[1].min(0).round(1).tolist(), p[1].max(0).round(1).tolist(), p[0].data.materials[0].name) for p in posts])


def whipped(V, side, t):
    """t: seconds since the hit. They fling the net's head rope forward, swing back beyond where they stood, and tremble. The wheel spins, the crescent snaps forward."""
    axle = A([side * 5.63, 8.97, 0]); X = V - axle; r = np.hypot(X[:, 0], X[:, 1]); V = V.copy(); high = V[:, 1].copy()
    if t > 0:
        wheel = (r < .67) & (np.abs(X[:, 2]) < .09) & (r > .11); a = side * 26 * (1 - math.exp(-t * 1.1)); c, s = math.cos(a), math.sin(a); V[wheel, 0] = axle[0] + c * X[wheel, 0] - s * X[wheel, 1]; V[wheel, 1] = axle[1] + s * X[wheel, 0] + c * X[wheel, 1]
        blade = (r > .70) & (r < 1.4) & (high > 7.7) & (np.abs(X[:, 2]) > .09) & (np.abs(X[:, 2]) < .27) & ~((np.abs(X[:, 0]) < .20) & (X[:, 1] < 0)); a = math.radians(34) * (1 - math.exp(-t * 14) * math.cos(t * 40)); c, s = math.cos(a), math.sin(a); Y, Q = X[blade, 1] + .885, X[blade, 2]; V[blade, 1] = axle[1] - .885 + c * Y - s * Q; V[blade, 2] = s * Y + c * Q
        f = 1.15 * math.exp(-t * 2.3) * math.sin(t * 15.5) + .10 * math.exp(-t * 1.0) * math.sin(t * 47); inw = .30 * math.exp(-t * 2.0) * math.sin(t * 13 + .4) - .12 * (1 - math.exp(-t * 6)); h = np.clip(high / 9., 0, 1.2) ** 1.7; tall = np.hypot(V[:, 0] - side * 6.4, V[:, 2]) < 2.2; h = h * tall; V[:, 2] += f * h; V[:, 0] -= side * inw * h
    return V


g = mesh('ground', [[-90, 0, -90], [90, 0, -90], [90, 0, 90], [-90, 0, 90]], [[3, 2, 1, 0]], clay('ground', (.17, .18, .15), 1.)); man = mesh('man', A([[x, y, z] for x in (-.25, .25) for y in (0, 1.8) for z in (-.15, .15)]) + [-6.5, 0, 20], BF, clay('man', (.6, .55, .5)), False)
eye, look, deg = VIEWS[VIEW]; cam = bpy.data.objects.new('eye', bpy.data.cameras.new('eye')); S.collection.objects.link(cam); S.camera = cam; e, l = Vector(up(A(eye, float))), Vector(up(A(look, float))); cam.location = e; cam.rotation_euler = (l - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.angle = math.radians(deg) * 1.3; cam.data.clip_end = 400
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); S.collection.objects.link(sun); sun.data.energy = 3.4; sun.data.angle = .03; sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(-38)); world = bpy.data.worlds.new('w'); S.world = world; world.use_nodes = True; next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.55, .62, .70, 1); world.color = (.6, .65, .7)
S.render.resolution_x, S.render.resolution_y = SIZE; S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 90; S.render.fps = 30
if FAST:
    S.render.engine = 'BLENDER_WORKBENCH'; q = S.display.shading; q.light = 'STUDIO'; q.color_type = 'MATERIAL'; q.show_shadows = True; q.show_cavity = True; q.cavity_type = 'BOTH'; S.display.render_aa = '5'; S.display.light_direction = (.35, .55, .75)
else:
    for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try: S.render.engine = e; break
        except TypeError: pass
    S.eevee.taa_render_samples = int(os.environ.get('SAMPLES', '16')); S.eevee.use_raytracing = False; S.eevee.use_shadows = True
S.view_settings.view_transform = 'Standard'; S.view_settings.exposure = -.45
K = [int(x) for x in W[3:6]] if len(W) > 5 else (0, Z, 1); os.makedirs(OUT, exist_ok=True); torn = 0; TORN = None
a, b = R.piece.T; TORN = np.where(d['cell'][a] != d['cell'][b], np.minimum(d['own'][a], d['own'][b]) - .03, 99.) if 'cell' in d.files else np.full(len(R.F), 99.); TORN = np.where((R.at_[:, None] == d['torn'][None]).all(2).any(1), d['crack'], TORN)
for i in range(*K):
    P = N[i].astype(float); T = float(d['t'][i]); moved(dragon, H.skin(M[i])); moved(iron, hung(P))
    if TORN is not None:          # pieces of rope that are cut no longer join
        gone = T >= TORN
        if gone.sum() != torn: torn = gone.sum(); bpy.data.objects.remove(net); net = mesh('net', R.at(P), R.F[~gone], rope)
    moved(net, R.at(P)); [moved(o, whipped(V, side, T)) for o, V, side in posts]; S.render.filepath = f'{OUT}/{i:04d}.jpg'; bpy.ops.render.render(write_still=True)
print('DRAWN', len(range(*K)))
