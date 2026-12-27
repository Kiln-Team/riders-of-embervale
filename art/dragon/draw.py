# SPDX-License-Identifier: MIT
"""Draws a film with Blender's quick engine, picture by picture: draw.py -- <scene.npz> <folder of the levels> <textures> <out> [first] [last] [step]. The scene (show.py writes it) holds the joints of every dragon in every picture, in the world, with
the camera, the fire and where the ground lies. Env: SIZE, SAMPLES, PLAIN=1 (bright and without fog, to judge a movement)."""
import math, os, sys, time
import bpy
import numpy as np
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mesh as M
a = sys.argv[sys.argv.index('--') + 1:]; scene, low, tex, out = a[:4]; q = np.load(scene); N = len(q['cam']); i0, i1, step = [int(x) for x in a[4:7]] + [0, N - 1, 1][len(a[4:7]):]; w, h = map(int, os.environ.get('SIZE', '1280 720').split()); plain = os.environ.get('PLAIN'); T0 = time.time(); Z = lambda p: np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1); os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
    try: sc.render.engine = e; break
    except TypeError: pass
ev = sc.eevee; ev.taa_render_samples = int(os.environ.get('SAMPLES', 12)); sc.render.resolution_x, sc.render.resolution_y = w, h; im = sc.render.image_settings; im.file_format = 'JPEG'; im.quality = 95
for k, v in dict(use_raytracing=False, use_shadows=True, shadow_ray_count=1, shadow_step_count=6, use_volumetric_shadows=False, shadow_pool_size='1024').items():
    if hasattr(ev, k): setattr(ev, k, v)
if os.environ.get('ENGINE') == 'CYCLES':                                                      # on a machine without a screen, where Eevee does not draw
    prefs = bpy.context.preferences.addons['cycles'].preferences; prefs.compute_device_type = 'OPTIX'; prefs.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in prefs.devices]; assert any(d.use for d in prefs.devices), 'no card'
    sc.render.engine = 'CYCLES'; cy = sc.cycles; cy.device = 'GPU'; cy.samples = int(os.environ.get('SAMPLES', 24)); cy.use_adaptive_sampling = False; cy.use_denoising = True; cy.denoiser = 'OPTIX'; cy.max_bounces = 4; cy.transparent_max_bounces = 8; sc.render.use_persistent_data = True
sc.view_settings.view_transform = os.environ.get('VIEW', 'Standard')
SUNS = np.broadcast_to(np.asarray(q['sun'], float), (N, 3)); SUNS = SUNS / np.linalg.norm(SUNS, axis=1, keepdims=True); SUN = SUNS[i0]; WARMER = []; FOG = dict(zip(('ground', 'high', 'haze'), q['fog'] if not plain else (0, 10, 0))); EYE = []        # EYE: the camera's height, set for every picture
SKY, MIST, WARM = ((.33, .39, .47), (.30, .335, .39), (1.0, .64, .34)) if not plain else ((.8, .82, .85),) * 3


def maths(t):
    N, L = t.nodes, t.links
    def f(op, *a):
        n = N.new('ShaderNodeMath'); n.operation = op
        for i, x in enumerate(a): L.new(x, n.inputs[i]) if hasattr(x, 'links') else setattr(n.inputs[i], 'default_value', float(x))
        return n.outputs[0]
    return f


def mixc(t, f, a, b):
    n = t.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; s = [i for i in n.inputs if i.type == 'RGBA'][-2:]; t.links.new(f, n.inputs[0])
    for x, i in zip((a, b), s): t.links.new(x, i) if hasattr(x, 'links') else setattr(i, 'default_value', (*x[:3], 1))
    return [o for o in n.outputs if o.type == 'RGBA'][0]


def toward_sun(t, d):
    """How much a line of sight goes towards the sun, 0 to 1."""
    n = t.nodes.new('ShaderNodeVectorMath'); n.operation = 'DOT_PRODUCT'; t.links.new(d, n.inputs[0]); n.inputs[1].default_value = Z(SUN).tolist(); WARMER.append(n); m = maths(t); return m('POWER', m('MAXIMUM', n.outputs['Value'], 0.), 5.)


def fogged(t, shader):
    """Fog that lies on the ground and thins out upwards, worked out along every line of sight; no grain, no cost."""
    m = maths(t); N, L = t.nodes, t.links; g, cd, xyz, e = N.new('ShaderNodeNewGeometry'), N.new('ShaderNodeCameraData'), N.new('ShaderNodeSeparateXYZ'), N.new('ShaderNodeValue'); EYE.append(e); L.new(g.outputs['Position'], xyz.inputs[0]); y, d, hc, H = xyz.outputs[2], cd.outputs['View Distance'], e.outputs[0], FOG['high']
    dh = m('MAXIMUM', m('ABSOLUTE', m('SUBTRACT', y, hc)), .05); lo = m('MAXIMUM', m('MINIMUM', y, hc), -10.); k = m('DIVIDE', m('MULTIPLY', m('EXPONENT', m('DIVIDE', lo, -H)), m('SUBTRACT', 1., m('EXPONENT', m('DIVIDE', dh, -H)))), dh); tau = m('ADD', m('MULTIPLY', d, FOG['haze']), m('MULTIPLY', m('MULTIPLY', d, FOG['ground'] * H), k)); f = m('SUBTRACT', 1., m('EXPONENT', m('MULTIPLY', tau, -1.)))
    v = N.new('ShaderNodeVectorMath'); v.operation = 'SCALE'; v.inputs['Scale'].default_value = -1; L.new(g.outputs['Incoming'], v.inputs[0]); em = N.new('ShaderNodeEmission'); L.new(mixc(t, toward_sun(t, v.outputs[0]), MIST, WARM), em.inputs[0]); mx = N.new('ShaderNodeMixShader'); L.new(f, mx.inputs[0]); L.new(shader, mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2]); return mx.outputs[0]


def new(name): m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; return m, t, next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'), next(n for n in t.nodes if n.type == 'OUTPUT_MATERIAL')


wo = bpy.data.worlds.new('w'); sc.world = wo; wo.use_nodes = True; t = wo.node_tree; bg = next(n for n in t.nodes if n.type == 'BACKGROUND'); tc = t.nodes.new('ShaderNodeTexCoord'); xyz = t.nodes.new('ShaderNodeSeparateXYZ'); t.links.new(tc.outputs['Generated'], xyz.inputs[0]); m = maths(t); up = m('MAXIMUM', xyz.outputs[2], 0.); e = t.nodes.new('ShaderNodeValue'); EYE.append(e)
sun = toward_sun(t, tc.outputs['Generated']); sky = mixc(t, m('POWER', up, .55), SKY, (.030, .075, .20) if not plain else SKY); sky = mixc(t, m('MULTIPLY', sun, .55), sky, (1.9, 1.05, .48) if not plain else SKY); f = m('SUBTRACT', 1., m('EXPONENT', m('DIVIDE', m('ADD', m('MULTIPLY', m('EXPONENT', m('DIVIDE', e.outputs[0], -FOG['high'])), FOG['ground'] * FOG['high']), FOG['haze'] * 260), m('MULTIPLY', m('MAXIMUM', up, .012), -1.)))); t.links.new(mixc(t, f, sky, mixc(t, sun, MIST, WARM)), bg.inputs[0]); lp = t.nodes.new('ShaderNodeLightPath'); t.links.new(m('ADD', m('MULTIPLY', m('SUBTRACT', 1., lp.outputs['Is Camera Ray']), .15), 1.), bg.inputs[1])
su = bpy.data.lights.new('sun', 'SUN'); su.energy = 6.6 if not plain else 3.; su.angle = math.radians(1.); su.color = (1, .73, .46); so = bpy.data.objects.new('sun', su); so.rotation_euler = Vector(Z(SUN).tolist()).to_track_quat('Z', 'Y').to_euler(); sc.collection.objects.link(so)


def image(n, data):
    p = f'{tex}/{n}.png'
    if not os.path.exists(p): return None
    i = bpy.data.images.load(p, check_existing=True)
    if data: i.colorspace_settings.name = 'Non-Color'
    return i


def material(k, tone, heat):
    m, t, b, o = new(f'{k}{tone}'); N, L = t.nodes, t.links; s = k.split('_')[1]; I = lambda n: b.inputs[n]; ma = maths(t)
    def pic(n, data):
        i = image(n, data)
        if i is None: return None
        x = N.new('ShaderNodeTexImage'); x.image = i; return x
    a, nm, orm = pic(f'{s}_albedo2', 0) if tone and s != 'horn' else pic(f'{s}_albedo', 0), pic(f'{s}_normal', 1), pic(f'{s}_orm', 1); x = N.new('ShaderNodeNormalMap'); L.new(nm.outputs[0], x.inputs['Color']); L.new(x.outputs[0], I('Normal')); x = N.new('ShaderNodeSeparateColor'); L.new(orm.outputs[0], x.inputs[0]); L.new(x.outputs[1], I('Roughness')); L.new(x.outputs[2], I('Metallic')); L.new(a.outputs[0], I('Base Color')); sh = b.outputs[0]
    if s == 'head': g, fi, v, x = pic('head_glow', 1), pic('head_fire', 1), N.new('ShaderNodeValue'), N.new('ShaderNodeValToRGB'); heat.append(v); e = x.color_ramp.elements; e[0].color, e[1].color = (1, .20, .025, 1), (1, .50, .13, 1); L.new(fi.outputs[0], x.inputs[0]); L.new(x.outputs[0], I('Emission Color')); L.new(ma('ADD', ma('MULTIPLY', g.outputs[0], .30), ma('MULTIPLY', fi.outputs[0], v.outputs[0])), I('Emission Strength'))
    if s == 'wing': tr, mx, hs = N.new('ShaderNodeBsdfTranslucent'), N.new('ShaderNodeMixShader'), N.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value = 1.12; hs.inputs['Value'].default_value = 2.6; L.new(a.outputs[0], hs.inputs['Color']); L.new(hs.outputs[0], tr.inputs[0]); mx.inputs[0].default_value = .45; L.new(sh, mx.inputs[1]); L.new(tr.outputs[0], mx.inputs[2]); sh = mx.outputs[0]
    sh = fogged(t, sh)
    if s == 'wing': tp, m2 = N.new('ShaderNodeBsdfTransparent'), N.new('ShaderNodeMixShader'); L.new(ma('GREATER_THAN', a.outputs[1], .5), m2.inputs[0]); L.new(tp.outputs[0], m2.inputs[1]); L.new(sh, m2.inputs[2]); sh = m2.outputs[0]
    L.new(sh, o.inputs[0]); return m


def mesh(name, P, F, mat, uv=None):
    P = Z(np.asarray(P, float)); me = bpy.data.meshes.new(name); me.vertices.add(len(P)); me.vertices.foreach_set('co', P.astype('f4').ravel()); n = F.shape[1]; me.loops.add(F.size); me.loops.foreach_set('vertex_index', F.astype('i4').ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, F.size, n, 'i4')); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool))
    if uv is not None: me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv[F.ravel()].astype('f4').ravel())
    me.materials.append(mat); me.update(calc_edges=True); ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob); return ob


class Beast:
    """One dragon: a level of detail for every picture, bent here and handed to Blender as it is."""

    def __init__(s, x, tone):
        s.B, s.level, s.heat, s.val, s.L = q[f'{x}.B'], q[f'{x}.level'], q[f'{x}.heat'], [], {}
        for n in sorted(set(s.level[i0:i1 + 1].tolist())):
            if n < 0: continue
            z = np.load(f'{low}/lod{n}{"b" if tone else ""}.npz'); P = []
            for k in sorted({k.split('.')[0] for k in z.files}):
                m = {a: z[f'{k}.{a}'] for a in ('P', 'N', 'uv', 'J', 'W', 'F')}; m['W'] = m['W'].astype('f4'); mat = bpy.data.materials.get(f'{k}{tone}') or material(k, tone, s.val); ob = mesh(k, m['P'], m['F'], mat, m['uv']); at = ob.data.attributes; nn = at.get('custom_normal') or at.new('custom_normal', 'FLOAT_VECTOR', 'POINT'); P.append((m, ob, nn.name))
            s.L[n] = P

    def show(s, i):
        for n, P in s.L.items():
            on = n == s.level[i]
            for m, ob, nn in P:
                ob.hide_render = not on
                if on: p, no = M.bent(m, s.B[i]); me = ob.data; me.vertices.foreach_set('co', Z(p).astype('f4').ravel()); me.attributes[nn].data.foreach_set('vector', Z(no).astype('f4').ravel()); me.update()
        for v in s.val: v.outputs[0].default_value = float(s.heat[i])


def rock():
    m, t, b, o = new('rock'); N, L = t.nodes, t.links; g, n1, n2, r, xyz, bu, co = (N.new('ShaderNode' + k) for k in ('NewGeometry', 'TexNoise', 'TexNoise', 'ValToRGB', 'SeparateXYZ', 'Bump', 'TexCoord')); L.new(co.outputs['Object'], n1.inputs['Vector']); L.new(co.outputs['Object'], n2.inputs['Vector']); n1.inputs['Scale'].default_value = .035; n1.inputs['Detail'].default_value = 9; n2.inputs['Scale'].default_value = .45; n2.inputs['Detail'].default_value = 7
    e = r.color_ramp.elements; e[0].position, e[0].color, e[1].position, e[1].color = .35, (.030, .034, .038, 1), .68, (.105, .108, .108, 1); L.new(n1.outputs[0], r.inputs[0]); L.new(g.outputs['Normal'], xyz.inputs[0]); ma = maths(t); flat = ma('SMOOTH_MIN', ma('MAXIMUM', ma('MULTIPLY', ma('SUBTRACT', xyz.outputs[2], .62), 4.), 0.), 1., .2); L.new(mixc(t, ma('MULTIPLY', flat, ma('MULTIPLY', n2.outputs[0], 1.3)), r.outputs[0], (.075, .085, .045)), b.inputs['Base Color']); b.inputs['Roughness'].default_value = .95; L.new(ma('ADD', n2.outputs[0], ma('MULTIPLY', n1.outputs[0], 3.)), bu.inputs['Height']); bu.inputs['Distance'].default_value = 1.6; bu.inputs['Strength'].default_value = .8; L.new(bu.outputs[0], b.inputs['Normal']); L.new(fogged(t, b.outputs[0]), o.inputs[0]); return m


def deck():
    """The upper side of the fog: a torn, slowly moving sheet over the fog that lies below it."""
    m, t, b, o = new('deck'); N, L = t.nodes, t.links; m.surface_render_method = 'BLENDED'; m.use_transparent_shadow = True; ma = maths(t); co, mp, n1, n2, tp, mx = (N.new('ShaderNode' + k) for k in ('NewGeometry', 'Mapping', 'TexNoise', 'TexNoise', 'BsdfTransparent', 'MixShader')); L.new(co.outputs['Position'], mp.inputs[0]); [L.new(mp.outputs[0], x.inputs['Vector']) for x in (n1, n2)]; n1.inputs['Scale'].default_value = .008; n1.inputs['Detail'].default_value = 6; n2.inputs['Scale'].default_value = .045; n2.inputs['Detail'].default_value = 8; n2.inputs['Distortion'].default_value = .6; DRIFT.append(mp)
    f = ma('MULTIPLY', ma('MAXIMUM', ma('MINIMUM', ma('MULTIPLY', ma('SUBTRACT', ma('ADD', ma('MULTIPLY', n1.outputs[0], .75), ma('MULTIPLY', n2.outputs[0], .45)), .50), 5.), 1.), 0.), .62); b.inputs['Base Color'].default_value = (.46, .56, .68, 1); e = N.new('ShaderNodeValue'); EYE.append(e); f = ma('MULTIPLY', f, ma('MAXIMUM', ma('MINIMUM', ma('DIVIDE', ma('SUBTRACT', ma('ABSOLUTE', ma('SUBTRACT', e.outputs[0], 44.)), 2.), 11.), 1.), 0.)); b.inputs['Roughness'].default_value = 1.; bu = N.new('ShaderNodeBump'); bu.inputs['Distance'].default_value = 9.; L.new(ma('ADD', n1.outputs[0], ma('MULTIPLY', n2.outputs[0], .35)), bu.inputs['Height']); L.new(bu.outputs[0], b.inputs['Normal']); L.new(f, mx.inputs[0]); L.new(tp.outputs[0], mx.inputs[1]); L.new(fogged(t, b.outputs[0]), mx.inputs[2]); L.new(mx.outputs[0], o.inputs[0]); return m


def flames():
    """Puffs of fire: a square each that looks at the camera; young ones are white hot, old ones go red, then brown smoke."""
    m, t, b, o = new('flames'); N, L = t.nodes, t.links; m.surface_render_method = 'BLENDED'; ma = maths(t); at = lambda n: (x := N.new('ShaderNodeAttribute'), setattr(x, 'attribute_name', n), x.outputs['Fac'])[2]; age, seed = at('age'), at('seed'); uv, sx, no, cv = N.new('ShaderNodeUVMap'), N.new('ShaderNodeSeparateXYZ'), N.new('ShaderNodeTexNoise'), N.new('ShaderNodeCombineXYZ'); L.new(uv.outputs[0], sx.inputs[0]); u, v = (ma('SUBTRACT', ma('MULTIPLY', x, 2.), 1.) for x in sx.outputs[:2]); r = ma('SQRT', ma('ADD', ma('MULTIPLY', u, u), ma('MULTIPLY', v, v))); [L.new(x, i) for x, i in zip((ma('ADD', u, ma('MULTIPLY', seed, 37.)), ma('ADD', v, ma('MULTIPLY', seed, 91.)), ma('MULTIPLY', age, 1.6)), cv.inputs)]; L.new(cv.outputs[0], no.inputs['Vector']); no.inputs['Scale'].default_value = 1.7; no.inputs['Detail'].default_value = 5; no.inputs['Distortion'].default_value = .8
    a = ma('MAXIMUM', ma('MINIMUM', ma('MULTIPLY', ma('SUBTRACT', ma('SUBTRACT', ma('ADD', no.outputs[0], .30), ma('MULTIPLY', r, .72)), ma('ADD', .10, ma('MULTIPLY', age, .20))), 4.2), 1.), 0.); hot, em, smoke, mx, tp, m2 = (N.new('ShaderNode' + k) for k in ('ValToRGB', 'Emission', 'BsdfDiffuse', 'MixShader', 'BsdfTransparent', 'MixShader')); L.new(ma('ADD', age, ma('MULTIPLY', ma('SUBTRACT', .5, no.outputs[0]), 1.5)), hot.inputs[0]); e = hot.color_ramp.elements; e[0].position, e[0].color = 0., (1, .56, .15, 1); e[1].position, e[1].color = 1., (.13, .010, .002, 1); x = e.new(.16); x.color = (1, .30, .030, 1); x = e.new(.50); x.color = (.80, .085, .006, 1); L.new(hot.outputs[0], em.inputs[0]); L.new(ma('MULTIPLY', ma('POWER', ma('SUBTRACT', 1., ma('MULTIPLY', age, .80)), 1.7), 3.6), em.inputs[1]); smoke.inputs[0].default_value = (.055, .048, .042, 1)
    L.new(ma('MAXIMUM', ma('MINIMUM', ma('MULTIPLY', ma('SUBTRACT', age, .62), 3.2), 1.), 0.), mx.inputs[0]); L.new(em.outputs[0], mx.inputs[1]); L.new(smoke.outputs[0], mx.inputs[2]); L.new(ma('MULTIPLY', a, ma('MULTIPLY', at('thick'), ma('MINIMUM', ma('MULTIPLY', ma('SUBTRACT', 1., age), 2.6), 1.))), m2.inputs[0]); L.new(tp.outputs[0], m2.inputs[1]); L.new(mx.outputs[0], m2.inputs[2]); L.new(m2.outputs[0], o.inputs[0]); return m


def floor():
    """Level ground for looking at a fight: earth with some grass, a faint line every five metres, so that one sees how far she goes."""
    m, t, b, o = new('floor'); N, L = t.nodes, t.links; ma = maths(t); g, sx, n1, n2 = (N.new('ShaderNode' + k) for k in ('NewGeometry', 'SeparateXYZ', 'TexNoise', 'TexNoise')); L.new(g.outputs['Position'], sx.inputs[0]); [L.new(g.outputs['Position'], x.inputs['Vector']) for x in (n1, n2)]; n1.inputs['Scale'].default_value = .22; n1.inputs['Detail'].default_value = 6; n2.inputs['Scale'].default_value = 2.6; n2.inputs['Detail'].default_value = 5
    line = lambda x: ma('LESS_THAN', ma('ABSOLUTE', ma('SUBTRACT', ma('FRACT', ma('ADD', ma('DIVIDE', x, 5.), 1000.5)), .5)), .008); on = ma('MAXIMUM', line(sx.outputs[0]), line(sx.outputs[1])); c = mixc(t, n1.outputs[0], (.10, .082, .055), (.075, .098, .040)); c = mixc(t, ma('MULTIPLY', n2.outputs[0], .7), c, (.17, .15, .11)); L.new(mixc(t, ma('MULTIPLY', on, .45), c, (.42, .40, .34)), b.inputs['Base Color']); b.inputs['Roughness'].default_value = .95; return m


def sun_at(i):
    if i == i0 or np.abs(SUNS[i] - SUNS[max(i0, i - step)]).max() > 1e-6: d = Z(SUNS[i]).tolist(); so.rotation_euler = Vector(d).to_track_quat('Z', 'Y').to_euler(); [setattr(n.inputs[1], 'default_value', d) for n in WARMER]


DRIFT = []; beasts = [Beast(x, int(x == 'b')) for x in 'ab' if f'{x}.B' in q.files]
if 'land.P' in q.files: g = mesh('land', q['land.P'], q['land.F'], rock()); 
if 'deck.P' in q.files and not plain: d = mesh('deck', q['deck.P'], q['deck.F'], deck()); d.visible_shadow = False
FIRE = flames() if 'fire.at' in q.files else None; lamps = []
for k in range(3 if FIRE else 0): l = bpy.data.lights.new('fire', 'POINT'); l.color = (1, .42, .12); l.shadow_soft_size = 1.5; l.use_shadow = k == 0; ob = bpy.data.objects.new('fire', l); sc.collection.objects.link(ob); lamps.append(ob)
if 'level.floor' in q.files: mesh('floor', np.array([(-300, 0, -300), (-300, 0, 300), (300, 0, 300), (300, 0, -300)], float) + (0, float(q['level.floor']), 0), np.array(((0, 1, 2, 3),)), floor())
if 'mine.P' in q.files and q['mine.F'].shape[1] == 3:                                          # the stones on the ground, the figures as high as a player, and the cone where the fire goes (the last 20 points)
    MP, MF = q['mine.P'], q['mine.F']; lit_ = (MF >= MP.shape[1] - 20).any(1); mt, _, b_, _ = new('stones'); b_.inputs['Base Color'].default_value = (.21, .20, .185, 1); b_.inputs['Roughness'].default_value = .9; MINE = mesh('mine', MP[i0], MF, mt); mt, _, b_, _ = new('cone'); b_.inputs['Emission Color'].default_value = (1, .33, .06, 1); b_.inputs['Emission Strength'].default_value = 1.6; b_.inputs['Alpha'].default_value = .5; MINE.data.materials.append(mt); MINE.data.polygons.foreach_set('material_index', lit_.astype('i4')); MINE.data.polygons.foreach_set('use_smooth', np.zeros(len(MF), bool))
else: MINE = None
SOFT = []                                                                                   # bodies that change their shape from picture to picture: soft.<name>.P (pictures, points, 3), .F, .C (colour); one picture only: it stands still
for k in sorted({k.split('.')[1] for k in q.files if k.startswith('soft.')}):
    P = q[f'soft.{k}.P']; mt, t_, b_, _ = new('soft_' + k); b_.inputs['Base Color'].default_value = (*q[f'soft.{k}.C'].tolist(), 1); b_.inputs['Roughness'].default_value = .45; mt.use_backface_culling = False; F_ = q[f'soft.{k}.F']; ob = mesh('soft_' + k, P[0], F_, mt); SOFT.append((ob, P))
def softly(i):
    if MINE: MINE.data.vertices.foreach_set('co', Z(MP[i].astype(float)).astype('f4').ravel()); MINE.data.update()
    for ob, P in SOFT:
        if len(P) > 1: ob.data.vertices.foreach_set('co', Z(P[i].astype(float)).astype('f4').ravel()); ob.data.update()
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.clip_start, cam.clip_end = .5, 6000; fire = None; print('READY', round(time.time() - T0, 1), 's', flush=True); T1 = time.time(); n = 0; tb = 0.
for i in range(i0, min(i1, N - 1) + 1, step):
    t2 = time.time(); [b.show(i) for b in beasts]; softly(i); c = q['cam'][i].astype(float); e, at = Vector(Z(c[:3]).tolist()), Vector(Z(c[3:6]).tolist()); zz = (e - at).normalized(); xx = Vector((0, 0, 1)).cross(zz).normalized(); yy = zz.cross(xx); co.matrix_world = Matrix(((xx.x, yy.x, zz.x, e.x), (xx.y, yy.y, zz.y, e.y), (xx.z, yy.z, zz.z, e.z), (0, 0, 0, 1))) @ Matrix.Rotation(math.radians(c[7]), 4, 'Z'); cam.sensor_fit = 'HORIZONTAL'; cam.angle_x = math.radians(c[6]); sc.view_settings.exposure = float(c[8]); [setattr(x.outputs[0], 'default_value', e.z) for x in EYE]; sun_at(i); [x.inputs['Location'].default_value.__setitem__(0, i * .02) for x in DRIFT]
    if FIRE:
        if fire: me = fire.data; bpy.data.objects.remove(fire); bpy.data.meshes.remove(me); fire = None
        j = slice(*q['fire.from'][i:i + 2]); P = Z(q['fire.at'][j].astype(float)); lit = q['lamp'][i]
        if len(P):
            o = np.argsort(-((P - np.array(e)) @ -np.array(zz))); P, A_ = P[o], q['fire.is'][j][o]; X, Y = np.array(xx), np.array(yy); s, tw = A_[:, 0:1], A_[:, 4]; ca, sa = np.cos(tw)[:, None], np.sin(tw)[:, None]; U, V = X * ca + Y * sa, Y * ca - X * sa; C = np.stack([P - U * s - V * s, P + U * s - V * s, P + U * s + V * s, P - U * s + V * s], 1).reshape(-1, 3); me = bpy.data.meshes.new('fire'); k = len(P); me.vertices.add(4 * k); me.vertices.foreach_set('co', C.astype('f4').ravel()); me.loops.add(4 * k); me.loops.foreach_set('vertex_index', np.arange(4 * k, dtype='i4')); me.polygons.add(k); me.polygons.foreach_set('loop_start', np.arange(0, 4 * k, 4, 'i4')); me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.tile(np.array((0, 0, 1, 0, 1, 1, 0, 1), 'f4'), k)); me.materials.append(FIRE); me.update(calc_edges=True)
            for nm, col in (('age', 1), ('seed', 2), ('thick', 3)): me.attributes.new(nm, 'FLOAT', 'POINT').data.foreach_set('value', np.repeat(A_[:, col], 4).astype('f4'))
            fire = bpy.data.objects.new('fire', me); fire.visible_shadow = False; sc.collection.objects.link(fire)
        for l, x in zip(lamps, lit): l.location = Z(x[:3].astype(float)).tolist(); l.data.energy = float(x[3])
    tb += time.time() - t2; sc.render.filepath = f'{out}/{i:05d}.jpg'; bpy.ops.render.render(write_still=True); n += 1
    if n in (1, 5) or n % 100 == 0: print('DRAWN', i, n, round((time.time() - T1) / n, 3), 's each, of it to bend', round(tb / n, 3), flush=True)
print('DONE', n, 'pictures', round(time.time() - T0), 's', flush=True)
