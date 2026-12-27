# SPDX-License-Identifier: MIT
"""blender -b --python look.py -- <trap.npz> <out folder> <view ...>: the sculpt in grey clay, each thing in its own tone so that one can tell them apart. More npz files with parts may follow after +."""
import math
import os
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

PAINT = bool(os.environ.get('PAINT')); sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
if PAINT: import paint
W = sys.argv[sys.argv.index('--') + 1:]; FILES, OUT, WANT = W[0].split('+'), W[1], W[2:]
TONE = dict(wood=.13, rope=.40, net=.30, coat=.17, cord=.30, pale=.62, stone=.42, steel=.22, trim=.52, strap=.20, strapcord=.26, flesh=.46, bone=.72, core=1., glass=.12, dragon=.36, wing=.42, horn=.30, ground=.20, man=.6)
B = lambda p: Vector((p[0], -p[2], p[1]))          # y up here, z up there

# (where the eye is, what it looks at, degrees from top to bottom)
VIEWS = {
    'far': ((19, 1.7, 38), (1.6, 3.5, 3), 27), 'far_dark': ((19, 1.7, 38), (1.6, 3.5, 3), 27), 'near': ((11.4, 1.7, 4.3), (8.0, 2.45, .3), 54), 'front': ((0, 2.6, 32), (0, 4.2, 0), 28), 'side': ((35, 3.6, -1), (0, 4, -1), 27), 'behind': ((-13, 1.8, -21), (0, 3.8, -1.5), 40),
    'knot': ((9.7, 2.45, 2.6), (8.15, 2.55, .35), 46), 'head': ((7.6, 7.6, 3.4), (5.6, 8.65, 0), 46), 'foot': ((8.2, 1.7, 4.0), (6.7, .75, 0), 48), 'foot_b': ((-5.0, 1.6, 3.4), (-6.5, .9, 0), 50), 'whole': ((11.6, 1.7, 12.2), (6.5, 4.75, 0), 41), 'hide': ((12.5, 1.7, 23), (.6, 3.9, 2), 44), 'mesh': ((-1.2, 2.4, 3.0), (-2.2, 3.0, .5), 46), 'weights': ((1.9, 1.2, 2.7), (.8, .75, .5), 44),
    'pegs': ((1.8, 1.2, -7.6), (.3, .3, -5.1), 44), 'bait': ((2.2, 1.7, 18.4), (-.15, 1.45, 15), 46), 'bait_b': ((-2.9, 1.6, 17), (-.15, 1.55, 15), 48), 'brace': ((11.5, 1.2, .9), (9.7, .5, -1.5), 40), 'post': ((10.2, 1.7, 6.5), (6.0, 4.2, 0), 66), 'up': ((2.6, 1.6, 5.2), (3.4, 6.1, 0), 60),
    'player': ((11.5, 1.75, 5.6), (8.55, 1.62, 0), 46), 'sixty': ((17, 1.7, 59), (.6, 4.3, 2), 17), 'post_day': ((12.6, 1.7, 13.4), (7.3, 4.55, 0), 43), 'under_hide': ((12.5, 1.7, 31), (.8, 2.9, 8), 40), 'under_head': ((4.4, 1.7, 19.0), (.2, 1.6, 14.6), 44),
    'bait_foot': ((1.3, 1.15, 16.6), (-.15, .22, 15), 36), 'taken': ((9.4, 1.7, 21.5), (1.0, 1.9, 10.5), 52),
    'part': ((5.2, 1.6, 6.0), (0, .3, .7), 34), 'part_side': ((8, .8, .7), (0, .3, .7), 34), 'part_back': ((-3.5, 2.5, -5.5), (0, .3, .7), 34),
    'under': ((19, 1.7, 44), (1.0, 3.0, 7), 27), 'under_near': ((6.6, 1.7, 18.3), (.8, 1.75, 11.4), 62), 'under_side': ((19, 2.4, 8.3), (0, 2.0, 8.3), 36), 'under_top': ((10.5, 12.7, 18.7), (0, 1.1, 8.2), 40),
}


def clay(name, tone):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (tone, tone, tone * .985, 1); b.inputs['Roughness'].default_value = dict(steel=.34, trim=.36, glass=.15, coat=.5).get(name, .74); b.inputs['Metallic'].default_value = .85 if name in ('steel', 'trim') else 0.
    N, L = nt.nodes.new, nt.links.new
    if name in ('rope', 'net', 'pale', 'cord', 'strapcord'):          # the strands that will be painted later
        uv = N('ShaderNodeUVMap'); s = N('ShaderNodeSeparateXYZ'); L(uv.outputs[0], s.inputs[0]); f = lambda op, a, v: (lambda n: (setattr(n, 'operation', op), L(a, n.inputs[0]), v is not None and (L(v, n.inputs[1]) if hasattr(v, 'links') else setattr(n.inputs[1], 'default_value', v)), n.outputs[0])[-1])(N('ShaderNodeMath'))
        k = 5. if name == 'net' else 3.; q = f('ADD', f('MULTIPLY', s.outputs[0], k), f('MULTIPLY', s.outputs[1], k * .87)); h = f('ABSOLUTE', f('SINE', f('MULTIPLY', q, math.pi), None), None); h = f('POWER', h, .5); bump = N('ShaderNodeBump'); bump.inputs['Strength'].default_value = .45 if name == 'net' else .8; bump.inputs['Distance'].default_value = .012; L(h, bump.inputs['Height']); L(bump.outputs[0], b.inputs['Normal'])
    if name == 'wood':          # its finest grain, that will be painted later
        uv = N('ShaderNodeUVMap'); s = N('ShaderNodeSeparateXYZ'); L(uv.outputs[0], s.inputs[0]); c = N('ShaderNodeCombineXYZ')
        for k, op in enumerate(('COSINE', 'SINE')): a = N('ShaderNodeMath'); a.operation = 'MULTIPLY'; a.inputs[1].default_value = 2 * math.pi; L(s.outputs[0], a.inputs[0]); q = N('ShaderNodeMath'); q.operation = op; L(a.outputs[0], q.inputs[0]); q2 = N('ShaderNodeMath'); q2.operation = 'MULTIPLY'; q2.inputs[1].default_value = 9.; L(q.outputs[0], q2.inputs[0]); L(q2.outputs[0], c.inputs[k])
        L(s.outputs[1], c.inputs[2]); n = N('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 2.6; n.inputs['Detail'].default_value = 6; n.inputs['Roughness'].default_value = .62; L(c.outputs[0], n.inputs['Vector']); bump = N('ShaderNodeBump'); bump.inputs['Strength'].default_value = .55; bump.inputs['Distance'].default_value = .02; L(n.outputs[0], bump.inputs['Height']); L(bump.outputs[0], b.inputs['Normal'])
    if name == 'core':
        b.inputs['Emission Color'].default_value = (1, .95, .88, 1); tc = N('ShaderNodeTexCoord'); n = N('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 7; n.inputs['Detail'].default_value = 4; n.inputs['Distortion'].default_value = 1.6; L(tc.outputs['Object'], n.inputs['Vector']); r = N('ShaderNodeMapRange'); r.inputs['From Min'].default_value = .36; r.inputs['From Max'].default_value = .66; r.inputs['To Min'].default_value = .35; r.inputs['To Max'].default_value = 3.4; L(n.outputs[0], r.inputs['Value']); L(r.outputs[0], b.inputs['Emission Strength'])
    return m


HER = []          # our dragon, whom SHOTS moves beside what is looked at
# picture: (as VIEWS), light, where she stands and which way she looks (x, z, degrees)
SHOTS = {
    'p_foot': (((8.7, 1.55, 3.9), (6.45, .72, .3), 50), 'day', (-.2, 5.5, 127)), 'p_core': (((9.5, 2.35, 2.9), (7.55, 2.62, .2), 44), 'day', (1.0, 5.0, 127)), 'p_knot': (((5.75, 1.10, 2.35), (4.93, .74, .45), 40), 'day', (-1.52, 5.19, 127)), 'p_wound': (((8.6, 3.2, 3.4), (6.3, 4.0, 0), 40), 'day', None), 'p_bait': (((1.9, 1.75, 17.3), (-.25, 1.70, 15), 44), 'day', (-8.9, 12.4, 60)),
    'day': (((15, 1.7, 26), (.8, 3.9, 3), 33), 'day', None), 'dusk': (((15, 1.7, 26), (.8, 3.9, 3), 33), 'dusk', None), 'night': (((15, 1.7, 26), (.8, 3.9, 3), 33), 'night', None), 'shroud': (((15, 1.7, 26), (.8, 3.9, 3), 33), 'shroud', None),
}
HIDE = tuple(x for x in os.environ.get('HIDE', '').split(',') if x)


def load(path, mats):
    d = np.load(path); byw = {}
    for i, (n, w, sm) in enumerate(zip(d['names'], d['what'], d['smooth'])):
        if not HIDE or not str(n).startswith(HIDE): byw.setdefault((paint.kind(str(n), str(w)) if PAINT else str(w), bool(sm)), []).append(i)
    if PAINT and any(k == 'glass' for k, _ in byw): h = np.concatenate([d[f'{i}.V'][:, 1] for (k, _), ix in byw.items() if k == 'glass' for i in ix]); paint.GLASS[:] = [float(h.min()), float(h.max())]
    for (w, sm), ix in byw.items():
        V, F, U, k = [], [], [], 0
        for i in ix: V.append(d[f'{i}.V']); F.append(d[f'{i}.F'] + k); U.append(d[f'{i}.uv']); k += len(V[-1])
        V, F, U = np.concatenate(V), np.concatenate(F), np.concatenate(U); V = np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1); U = np.stack([U[:, 0], 1 - U[:, 1]], 1) if '.' in w else U; me = bpy.data.meshes.new(w); me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype(np.float32).ravel()); me.loops.add(len(F) * 3); me.loops.foreach_set('vertex_index', F.astype(np.int32).ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, len(F) * 3, 3, dtype=np.int32)); me.update(calc_edges=True)
        uv = me.uv_layers.new(); uv.data.foreach_set('uv', U[F.ravel()].astype(np.float32).ravel()); me.polygons.foreach_set('use_smooth', np.full(len(F), sm)); me.validate(); o = bpy.data.objects.new(w, me); bpy.context.collection.objects.link(o); me.materials.append(mats.setdefault(w, None) or mats.update({w: paint.of(w) if PAINT else clay(w, TONE.get(w, .4))}) or mats[w])
        if w.startswith('our.'): HER.append(o)


def game(folder, tex, level):
    """The models of the game with their own pictures, where the trap has them. LEVEL: which of the four."""
    made = {}
    def of(name):
        m = bpy.data.materials.new('game ' + name); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED')
        def pic(what, data=True):
            p = f'{tex}/{name}_{what}.png'
            if not os.path.exists(p): return None
            n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(p); n.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; return n
        a, o, n, g = pic('albedo', False), pic('orm'), pic('normal'), pic('glow', False)
        if a: t.links.new(a.outputs[0], b.inputs['Base Color'])
        if name == 'trap_mesh': c = t.nodes.new('ShaderNodeMath'); c.operation = 'GREATER_THAN'; c.inputs[1].default_value = .5; t.links.new(a.outputs[1], c.inputs[0]); t.links.new(c.outputs[0], b.inputs['Alpha'])
        if o: q = t.nodes.new('ShaderNodeSeparateColor'); t.links.new(o.outputs[0], q.inputs[0]); t.links.new(q.outputs[1], b.inputs['Roughness']); t.links.new(q.outputs[2], b.inputs['Metallic'])
        if n: q = t.nodes.new('ShaderNodeNormalMap'); t.links.new(n.outputs[0], q.inputs[1]); t.links.new(q.outputs[0], b.inputs['Normal'])
        if g: t.links.new(g.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = float(os.environ.get('GLOW', 5.))
        return m
    for n, at in (('post_a', (6.375, 0, 0)), ('post_b', (-6.375, 0, 0)), ('core_a', (7.8186, 2.62, 0)), ('core_b', (-7.8186, 2.62, 0)), ('bait', (0, 0, 15)), ('net_lies', (0, 0, 10)) if os.environ.get('LIES') else ('net', (0, 0, 0))):
        bpy.ops.import_scene.gltf(filepath=f'{folder}/{n}{"" if not level else f"_lod{level}"}.glb')
        for o in bpy.context.selected_objects:
            o.location = o.location + B(at)
            for s in o.material_slots: k = s.material.name.split('.')[0]; made.setdefault(k, None) or made.update({k: of(k)}); s.material = made[k]


def man(mats, at, turn=0.):
    """Somebody of 1.8 m, to compare it with."""
    c, s = math.cos(turn), math.sin(turn); mats.setdefault('man', clay('man', TONE['man']))
    for a, b, r0, r1 in (((.10, .06, .03), (.10, .50, .01), .055, .065), ((.10, .50, .01), (.09, .93, 0), .068, .09), ((-.10, .06, -.05), (-.10, .50, -.01), .055, .065), ((-.10, .50, -.01), (-.09, .93, 0), .068, .09), ((0, .95, 0), (0, 1.20, .0), .15, .14), ((0, 1.20, 0), (0, 1.42, .0), .145, .16), ((.20, 1.43, 0), (.27, 1.14, .02), .055, .045), ((.27, 1.14, .02), (.25, .86, .12), .045, .035), ((-.20, 1.43, 0), (-.27, 1.14, .02), .055, .045), ((-.27, 1.14, .02), (-.25, .86, .12), .045, .035), ((-.19, 1.44, 0), (.19, 1.44, 0), .06, .06), ((0, 1.46, 0), (0, 1.62, .01), .055, .05), ((0, 1.66, .02), (0, 1.70, .02), .10, .105), ((.10, .05, .03), (.11, .04, .20), .05, .04), ((-.10, .05, -.05), (-.11, .04, .12), .05, .04)):
        a, b = (A3 := [np.array([p[0] * c + p[2] * s + at[0], p[1] + at[1], p[2] * c - p[0] * s + at[2]]) for p in (a, b)]); n = 8
        for k in range(n + 1):
            p, r = a + (b - a) * k / n, r0 + (r1 - r0) * k / n; bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=r, location=B(p)); o = bpy.context.object; o.data.materials.append(mats['man']); o.data.shade_smooth()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; mats = {}
    for f in FILES: game(*f.split(':')[1:3], int(f.split(':')[3])) if f.startswith('game:') else load(f, mats)
    if PAINT: paint.meadow(sc.collection); paint.bloom(sc)
    else:
        n = 161; g = np.linspace(-70, 90, n); X, Z = np.meshgrid(g, g, indexing='ij'); Y = .05 * np.sin(X * .31 + 1) * np.sin(Z * .27) - .02; far = np.maximum(np.hypot(X, Z - 8) - 42, 0); Y += .0016 * far ** 2 * (.6 + .4 * np.sin(X * .06 + Z * .05)); Y *= 1.; me = bpy.data.meshes.new('ground'); i = np.arange(n * n).reshape(n, n); me.from_pydata([(a, -c, b) for a, b, c in zip(X.ravel(), Y.ravel(), Z.ravel())], [], np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4).tolist()); o = bpy.data.objects.new('ground', me); sc.collection.objects.link(o); me.materials.append(clay('ground', TONE['ground'])); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
    if os.environ.get('MAN'): man(mats, [float(x) for x in os.environ['MAN'].split(',')][:3], float(os.environ['MAN'].split(',')[3]))
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; bg = next(q for q in w.node_tree.nodes if q.type == 'BACKGROUND'); NL = w.node_tree; tc = NL.nodes.new('ShaderNodeTexCoord'); sx = NL.nodes.new('ShaderNodeSeparateXYZ'); NL.links.new(tc.outputs['Generated'], sx.inputs[0]); cr = NL.nodes.new('ShaderNodeValToRGB'); NL.links.new(sx.outputs[2], cr.inputs[0]); cr.color_ramp.elements[0].color = (.92, .93, .95, 1); cr.color_ramp.elements[0].position = .0; cr.color_ramp.elements[1].color = (.34, .43, .56, 1); cr.color_ramp.elements[1].position = .55; NL.links.new(cr.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = .42
    s = bpy.data.lights.new('sun', 'SUN'); s.energy = 5.0; s.angle = .02; s.color = (1, .95, .88); so = bpy.data.objects.new('sun', s); sc.collection.objects.link(so); so.rotation_euler = (B((0, 0, 0)) - B((16, 13, 11))).to_track_quat('-Z', 'Y').to_euler()
    c = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co; c.sensor_fit = 'VERTICAL'; c.clip_end = 400
    sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; slow = bool(os.environ.get('CPU')); pr.compute_device_type = 'NONE' if slow else 'OPTIX'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'OPTIX'
    sc.cycles.device = 'CPU' if slow else 'GPU'; sc.cycles.samples = int(os.environ.get('SAMPLES', 64)); sc.cycles.use_denoising = True; sc.cycles.denoiser = 'OPENIMAGEDENOISE'; sc.cycles.denoising_use_gpu = not slow; sc.cycles.max_bounces = 4; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - High Contrast'; sc.render.resolution_x, sc.render.resolution_y = [int(x) for x in os.environ.get('SIZE', '1600 900').split()]; sc.render.use_persistent_data = True
    if PAINT: sc.view_settings.look = 'AgX - Medium High Contrast'
    for v in WANT:
        if v in SHOTS:
            (at, to, deg), when, where = SHOTS[v]; paint.light(when, so, w, sc); sc.cycles.max_bounces = 8
            for o in HER: o.hide_render = where is None; o.matrix_world = Matrix.Translation(B((where[0], 0, where[1]))) @ Matrix.Rotation(math.radians(where[2]), 4, 'Z') if where else Matrix()
            co.location = B(at); co.rotation_euler = (B(to) - B(at)).to_track_quat('-Z', 'Y').to_euler(); c.angle_y = math.radians(deg); sc.render.filepath = f'{OUT}/{v}.png'; bpy.ops.render.render(write_still=True); print('drawn', v, flush=True); continue
        at, to, deg = VIEWS[v]; dark = v.endswith('_dark'); bg.inputs[1].default_value = .05 if dark else .42; s.energy = .10 if dark else 5.0; co.location = B(at); co.rotation_euler = (B(to) - B(at)).to_track_quat('-Z', 'Y').to_euler(); c.angle_y = math.radians(deg); sc.render.filepath = f'{OUT}/{v}.png'; bpy.ops.render.render(write_still=True); print('drawn', v, flush=True)


main()
