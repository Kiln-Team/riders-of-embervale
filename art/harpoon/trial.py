# SPDX-License-Identifier: MIT
"""blender -b --python trial.py -- <work folder> <out folder> <camera> [first last step | second,second,...]: two chains between the trap's posts and her in the air, drawn by the four numbers as the game would. Asks at each picture where she is at that
moment and nothing before. work: dragon.glb, dragon-clips.glb. Env: SIZE, SAMPLES, GRASS, TEX (her pictures), FAST=30."""
import math, os, sys
import bpy
from mathutils import Matrix, Vector
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.dirname(os.path.abspath(__file__)) + '/../trap']
from forge import *
import chain as C, seen, her, paint

W = sys.argv[sys.argv.index('--') + 1:]; WORK, OUT, CAM, *WHEN = W; os.makedirs(OUT, exist_ok=True); RATE = float(os.environ.get('RATE', 30)); up = lambda V: np.stack([V[..., 0], -V[..., 2], V[..., 1]], -1); X = A((-1, 1, 1)); BIG = .75
B = lambda p: Vector((p[0], -p[2], p[1]))
# ------------------------------------------------------------------------------------------------------------------ what happens. Places in the art's axes (x to the left as she looks at the posts), metres, seconds
PIVOT = [A((7.975, 1.30, 3.0)), A((-7.975, 1.30, 3.0))]; SHOTS = [(.40, 'wing_arm_R'), (4.10, 'wing_arm_L')]; FAST = 90.; PULLS = [3.0]; GLOWS = (5.2, 8.2); MELTS = 8.6; LAST = 10.4
def path(t):
    """Her root: she flies by, the first chain stops her, she throws herself against it, the second one takes the other side."""
    a = A((-3.6 + 3.9 * t, 11.0, 14.5 + 1.6 * t)); hit = .78; stop = A((.6 + 1.6 * np.exp(-max(t - 1.05, 0) / .5) * 0, 11., 17.)); f = sm(t, hit, hit + .55); p = a * (1 - f) + (stop + (1.5 * np.exp(-max(t - hit, 0) / .35) * sm(t, hit, hit + .2), 0, 0)) * f
    for k in PULLS: q = t - k; p = p + A((-1.0, 1.3, 1.9)) * (sm(q, -.55, 0) * np.exp(-max(q, 0) / .45))
    q = t - 4.45; p = p + A((-.5, -.5, .4)) * sm(q, 0, .5); w = sm(t, 1.4, 2.4); p = p + A((-.6, 3.2, 1.8)) * sm(t, MELTS + .25, MELTS + 1.7); return p + A((.35 * np.sin(1.3 * t), .30 * np.sin(2.1 * t + 1), .25 * np.sin(1.7 * t))) * w
def stance(t): f = sm(t, .75, 1.5); return ry(np.radians(68 * (1 - f) + 188 * f + 7 * np.sin(1.1 * t) * f)) @ rx(np.radians(-10 * f)) @ rz(np.radians(-26 * np.exp(-max(t - .8, 0) / .45) * sm(t, .74, .84) + 12 * np.exp(-max(t - 4.5, 0) / .5) * sm(t, 4.42, 4.52)))


def she(t):
    """Her joints at that second: from flying by into beating on the spot."""
    a = CLIPS.at('glide', t % CLIPS.long['glide']); h = CLIPS.at('hover', (t * 1.25) % CLIPS.long['hover']); R = her.mixed(a, h, float(sm(t, .70, 1.05)))
    for k, n in ((.80, 'hit_air'), (3.0, 'hit_air_left'), (4.46, 'hit_air_right'), (MELTS - .55, 'roar_air')):
        q = t - k
        if 0 < q < CLIPS.long[n]: R = her.mixed(R, CLIPS.at(n, q), float(sm(q, 0, .08) * (1 - sm(q, CLIPS.long[n] - .5, CLIPS.long[n])) * .9))
    M = HER.bones(R); T = np.eye(4); T[:3, :3] = stance(t) * BIG; T[:3, 3] = path(t); return T @ M


S = None; OBJ = {}
def mesh_(name, V, F, uv, mat, smooth=True):
    me = bpy.data.meshes.new(name); me.vertices.add(len(V)); me.vertices.foreach_set('co', up(V).astype(np.float32).ravel()); me.loops.add(F.size); me.loops.foreach_set('vertex_index', F.astype(np.int32).ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, F.size, 3, dtype=np.int32)); me.update(calc_edges=True); l = me.uv_layers.new(); l.data.foreach_set('uv', np.stack([uv[:, 0], 1 - uv[:, 1]], 1)[F.ravel()].astype(np.float32).ravel()); me.polygons.foreach_set('use_smooth', np.full(len(F), smooth)); o = bpy.data.objects.new(name, me); S.collection.objects.link(o); me.materials.append(mat); return o


def temper(h):
    """How hot -> the colour the glowing creature is given: from a dull red to nearly white."""
    k = ((0, (.0, .0, .0)), (.06, (.0018, .0002, .0)), (.30, (.0075, .0009, .0001)), (.55, (.04, .0065, .0004)), (.75, (.20, .048, .0032)), (.90, (.55, .22, .028)), (1., (1., .62, .20))); return [float(np.interp(h, [a for a, _ in k], [c[i] for _, c in k])) for i in range(3)]


def look(path_, glow=None):
    m = bpy.data.materials.new(path_); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED')
    def pic(k, data=True):
        f = f'{path_}_{k}.png'
        if not os.path.exists(f): return None
        n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(f); n.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; return n
    a, o, n = pic('albedo', False), pic('orm'), pic('normal'); t.links.new(a.outputs[0], b.inputs['Base Color']); s = t.nodes.new('ShaderNodeSeparateColor'); t.links.new(o.outputs[0], s.inputs[0]); t.links.new(s.outputs[1], b.inputs['Roughness']); t.links.new(s.outputs[2], b.inputs['Metallic']); q = t.nodes.new('ShaderNodeNormalMap'); t.links.new(n.outputs[0], q.inputs['Color']); t.links.new(q.outputs[0], b.inputs['Normal'])
    if glow: n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(glow); n.image.colorspace_settings.name = 'sRGB'; k = t.nodes.new('ShaderNodeVectorMath'); k.operation = 'MULTIPLY'; k.name = 'hot'; t.links.new(n.outputs[0], k.inputs[0]); t.links.new(k.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = float(os.environ.get('GLOW', 9))
    return m


class Body:
    """A model whose parts each go with one joint."""
    def __init__(s, path_, mat, name, skip=0):
        g = her.Glb(path_); p = g.j['meshes'][0]['primitives'][0]; a = p['attributes']; s.V = g.read(a['POSITION']).astype(float); s.J = g.read(a['JOINTS_0'])[:, 0].astype(int); G = g.read(g.j['skins'][0]['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); s.V = np.einsum('nij,nj->ni', G[s.J, :3, :3], s.V) + G[s.J, :3, 3]; s.o = mesh_(name, s.V, g.read(p['indices']).reshape(-1, 3), g.read(a['TEXCOORD_0']).astype(float), mat); s.first = skip
    def put(s, p, R, z, at, turned=I3):
        """Places in the game's axes, seen from the creature."""
        k = s.J - 3; V = np.einsum('nij,nj->ni', R[k], s.V * X * z[k][:, None]) + p[k]; V = V * X + at; s.o.data.vertices.foreach_set('co', up(V).astype(np.float32).ravel()); s.o.data.update()


def post(mats):
    for n, at in (('post_a', (6.375, 0, 0)), ('post_b', (-6.375, 0, 0)), ('core_a', (7.8186, 2.62, 0)), ('core_b', (-7.8186, 2.62, 0))):
        g = her.Glb(f'{ROOT}/models/trap/{n}.glb')
        for m in g.j['meshes']:
            for p in m['primitives']: a = p['attributes']; k = g.j['materials'][p['material']]['name']; mesh_(n, g.read(a['POSITION']).astype(float) + at, g.read(p['indices']).reshape(-1, 3), g.read(a['TEXCOORD_0']).astype(float), mats.setdefault(k, None) or mats.update({k: look(f'{ROOT}/models/textures/trap/{k}')}) or mats[k])


CAMS = {          # where from, where to, how wide: as places that may move with the time
    'player': lambda t: ((3.4, 1.9, -4.6), .55 * path(t) + .45 * A((1, 6.5, 12)), 62), 'side': lambda t: ((21, 2.2, 4), (1.5, 6.2, 11), 50), 'near': lambda t: ((8.35, 1.95, 3.6), PIVOT[0] + unit(path(t) - PIVOT[0]) * 2.6 + (0, -.05, 0), 55), 'along': lambda t: ((6.95, 1.95, 1.0), path(t), 58), 'below': lambda t: ((3.6, 1.7, 9.5), path(t) + (0, -.6, 0), 55), 'bolt': lambda t: (END[0] + (2.4, -1.9, -3.4), END[0], 40)}
END = [A((0., 0, 0)), A((0., 0, 0))]


def light(S):
    """The trap's own light, and how it is drawn."""
    w = bpy.data.worlds.new('w'); S.world = w; w.use_nodes = True; s = bpy.data.lights.new('sun', 'SUN'); so = bpy.data.objects.new('sun', s); S.collection.objects.link(so); paint.light(os.environ.get('LIGHT', 'day'), so, w, S)
    S.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'OPTIX'
    S.cycles.device = 'GPU'; S.cycles.samples = int(os.environ.get('SAMPLES', 64)); S.cycles.use_denoising = True; S.cycles.denoiser = 'OPENIMAGEDENOISE'; S.cycles.denoising_use_gpu = True; S.cycles.max_bounces = 5; S.view_settings.view_transform = 'AgX'; S.view_settings.look = 'AgX - Medium High Contrast'; S.render.resolution_x, S.render.resolution_y = [int(x) for x in os.environ.get('SIZE', '1600 900').split()]; S.render.use_persistent_data = True; S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 93


def main():
    global S, HER, CLIPS
    bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene; mats = {}; HER = her.Her(f'{WORK}/dragon.glb'); CLIPS = her.Clips(HER, [f'{WORK}/dragon-clips.glb']); played = seen.Played(); chains = [Body(f'{ROOT}/models/harpoon/chain.glb', look(f'{ROOT}/models/textures/harpoon/chain'), f'chain{k}') for k in range(2)]; T_ = f'{ROOT}/models/textures/harpoon/chain'; heats = [Body(f'{ROOT}/models/harpoon/heat.glb', look(T_, T_ + '_heat.png'), f'heat{k}') for k in range(2)]; post(mats); paint.meadow(S.collection); paint.bloom(S)
    skins = []; paint.TEX = os.environ.get('TEX', paint.TEX)
    for name in dict.fromkeys(HER.part): k = np.nonzero(HER.part == name)[0]; F = HER.F[np.isin(HER.F[:, 0], k)] - k[0]; uv = UV[k] if (UV := np.concatenate([HER.g.read(p['attributes']['TEXCOORD_0']).astype(float) for m in HER.g.j['meshes'] for p in m['primitives']])) is not None else 0; piece_ = next(q for q in ('body', 'head', 'wing', 'horn') if q in name); m = paint.skin(f'our.{name}', piece_); skins.append((mesh_(name, HER.V[k], F, uv, m), k))
    for at in PIVOT:          # where the throwers will stand: a block to scale, no more
        for (r, h, y) in ((.55, .75, .375), (.20, .5, .95)): bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=r, depth=h, location=B(at * (1, 0, 1) + (0, y, 0))); bpy.context.object.data.materials.append(mats.setdefault('block', paint.stone()))
    tubes = []
    for _ in PIVOT: bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=.17, depth=1.15); o = bpy.context.object; o.data.materials.append(mats['block']); tubes.append(o)
    light(S); c = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', c); S.collection.objects.link(co); S.camera = co; c.sensor_fit = 'VERTICAL'; c.clip_end = 400
    # the place on her skin where a bolt sits: on the arm of the wing, on the side the thrower sees as it hits
    held = []
    for k, (t0, joint) in enumerate(SHOTS):
        hit = t0 + .30
        for _ in range(4): M = she(hit); j = HER.names.index(joint); V = HER.skin(M); n = (HER.W * (HER.J == j)).sum(1) > .5; P = V[n]; q = P - PIVOT[k]; d = np.linalg.norm(q, axis=1); mid = P.mean(0); way = unit(mid - PIVOT[k]); off = np.linalg.norm(q - (q @ way)[:, None] * way, axis=1); i = np.argmin(d + 4 * off); at = P[i]; hit = t0 + (np.linalg.norm(at - PIVOT[k]) - 1.25) / FAST
        held.append((hit, j, np.linalg.inv(M[j]) @ np.r_[at, 1.])); print('bolt', k, 'hits after', round(hit - t0, 3), 's,', round(float(np.linalg.norm(at - PIVOT[k])), 1), 'm away, at', at.round(2).tolist(), flush=True)
    def frame_(t):
        M = she(t); V = HER.skin(M)
        for o, k in skins: o.data.vertices.foreach_set('co', up(V[k]).astype(np.float32).ravel()); o.data.update()
        for k, body in enumerate(chains):
            t0, (hit, j, own) = SHOTS[k][0], held[k]; aim = (she(hit)[j] @ own)[:3] if t < hit else (M[j] @ own)[:3]; d = (aim - PIVOT[k]) * X; n = np.linalg.norm(d); runs = []; lost = t - hit
            if t < t0: end, slack = d / n * -.25, 0.; long = -.25
            elif t < hit: long = -.25 + FAST * (t - t0); slack = .20 * sm(t, t0, t0 + .16); runs = [('flies', t - t0, 1.)]
            else:
                long = None; slack = .20 * (1 - sm(lost, 0, .25)); u = min([lost - .05] + [lost + hit - q for q in PULLS + ([4.46] if k == 0 else []) if lost + hit > q]); u = max(u, 0); runs = [('snaps', u, 1.)] if u < 1.6 else [('strains' if t > 5.3 else 'holds', t, sm(u, 1.6, 1.9))]
            END[k] = aim if t >= hit else PIVOT[k] + unit(aim - PIVOT[k]) * max(long, 0); x = seen.numbers(np.zeros(3), 0., d / n * (n - 1.25)); turn_, tilt, far = x; p, R, z = played.pose(turn_, tilt, far if long is None else long, slack, runs); 
            gone = t - MELTS - .06 * k; burst = ('melts', gone) if gone > 0 else None; hot = float(np.clip((t - GLOWS[0] - .15 * k) / (GLOWS[1] - GLOWS[0]), 0, 1)); body.put(*played.joints((p, R, z), played.own(None, burst, far if long is None else long, tilt)), PIVOT[k]); heats[k].o.hide_render = hot <= 0
            if hot > 0: heats[k].put(*played.joints((p, R, z), played.own(hot, burst, None, tilt)), PIVOT[k]); heats[k].o.data.materials[0].node_tree.nodes['hot'].inputs[1].default_value = temper(sm(t, GLOWS[0], MELTS - .1))

            Q = ry(np.radians(turn_)) @ rx(-np.radians(tilt)); way = (Q @ A((0, 0, 1.))) * X; tubes[k].matrix_world = Matrix.Translation(B(PIVOT[k] + way * .35 + (0, .0, 0))) @ B(way).to_track_quat('Z', 'Y').to_matrix().to_4x4()
        at, to, deg = CAMS[CAM](t); co.location = B(at); co.rotation_euler = (B(to) - B(at)).to_track_quat('-Z', 'Y').to_euler(); c.angle_y = math.radians(deg)
    if len(WHEN) == 1:
        for x in WHEN[0].split(','): frame_(float(x)); S.render.filepath = f'{OUT}/{CAM}-{x}.jpg'; bpy.ops.render.render(write_still=True); print('drawn', CAM, x, flush=True)
        return
    a, b, st = (int(x) for x in WHEN)
    for i in range(a, b, st):
        f = f'{OUT}/{CAM}-{i:04d}.jpg'
        if os.path.exists(f): continue
        frame_(i / RATE); S.render.filepath = f; bpy.ops.render.render(write_still=True)
    print('drawn', CAM, a, b, st, flush=True)


if __name__ == '__main__': main()
