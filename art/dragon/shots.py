# SPDX-License-Identifier: MIT
"""Finished pictures on the graphics chip, inside Blender: shots.py -- <level.npz> <textures> <work> <ref> <out> <pose>:<view>,<view> ...   Takes the pose and the cameras stance.py wrote (work/st_<pose>/pose.npy, look.txt). Env: SIZE, SAMPLES, PLAIN=1 (grey, to see the shape)."""
import math, os, sys, time
import bpy
import numpy as np
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mesh as M
lev, tex, work, ref, out, *jobs = sys.argv[sys.argv.index('--') + 1:]; w, h = map(int, os.environ.get('SIZE', '1500 1000').split()); plain = os.environ.get('PLAIN'); T0 = time.time(); Z = lambda p: np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; cy = sc.cycles; pr = bpy.context.preferences.addons['cycles'].preferences
try:
    card = os.environ.get('CYCLES_CARD', 'METAL')
    if not os.environ.get('CPU'): pr.compute_device_type = card; pr.get_devices(); [setattr(d, 'use', card == 'METAL' or d.type == card) for d in pr.devices]; cy.device = 'GPU'
    if not os.environ.get('CPU') and not any(d.use for d in pr.devices): raise RuntimeError(card)
except Exception as e:
    if 'CYCLES_CARD' in os.environ: raise SystemExit(f'no picture without the graphics card: {e}')
    print('no graphics chip:', e)
if os.environ.get('TONE') == '2' and os.path.exists(lev[:-4] + 'b.npz'): lev = lev[:-4] + 'b.npz'      # the second dragon has horns and spines of her own
HEAT = []
cy.samples = int(os.environ.get('SAMPLES', 96)); cy.use_denoising = True; cy.transparent_max_bounces = 12; cy.max_bounces = 6; sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.image_settings.file_format = 'PNG'
for k in ('AgX - Medium High Contrast', 'AgX - Base Contrast'):
    try: sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = k; break
    except TypeError: pass
wo = bpy.data.worlds.new('w'); sc.world = wo; wo.use_nodes = True; t = wo.node_tree; bg = next(n for n in t.nodes if n.type == 'BACKGROUND'); g, s, r = t.nodes.new('ShaderNodeTexCoord'), t.nodes.new('ShaderNodeSeparateXYZ'), t.nodes.new('ShaderNodeValToRGB'); t.links.new(g.outputs['Generated'], s.inputs[0]); t.links.new(s.outputs['Z'], r.inputs[0]); t.links.new(r.outputs[0], bg.inputs[0]); e = r.color_ramp.elements; e[0].position, e[0].color = 0., (.62, .66, .70, 1); e[1].position, e[1].color = .55, (.16, .27, .46, 1); x = e.new(.10); x.color = (.52, .60, .68, 1); bg.inputs[1].default_value = 1.1
SUN = Vector(Z(np.array((-.55, .72, .52)))).normalized(); su = bpy.data.lights.new('sun', 'SUN'); su.energy = 4.2; su.angle = math.radians(1.2); su.color = (1, .93, .83); so = bpy.data.objects.new('sun', su); so.rotation_euler = SUN.to_track_quat('Z', 'Y').to_euler(); sc.collection.objects.link(so)


def image(n, data):
    p = f'{tex}/{n}.png'
    if not os.path.exists(p): return None
    i = bpy.data.images.load(p, check_existing=True)
    if data: i.colorspace_settings.name = 'Non-Color'
    return i


def material(k):
    m = bpy.data.materials.new(k); m.use_nodes = True; t = m.node_tree; N, L = t.nodes, t.links; b = next(n for n in N if n.type == 'BSDF_PRINCIPLED'); o = next(n for n in N if n.type == 'OUTPUT_MATERIAL'); s = k.split('_')[1]; I = lambda n: b.inputs[n]
    def pic(n, data): i = image(n, data); q = N.new('ShaderNodeTexImage'); q.image = i; q.interpolation = 'Linear'; return q if i else None
    a, nm, orm = pic(f'{s}_albedo2', 0) if os.environ.get('TONE') == '2' and s != 'horn' else pic(f'{s}_albedo', 0), pic(f'{s}_normal', 1), pic(f'{s}_orm', 1)
    if nm: q = N.new('ShaderNodeNormalMap'); L.new(nm.outputs[0], q.inputs['Color']); L.new(q.outputs[0], I('Normal'))
    if orm: q = N.new('ShaderNodeSeparateColor'); L.new(orm.outputs[0], q.inputs[0]); L.new(q.outputs[1], I('Roughness')); L.new(q.outputs[2], I('Metallic'))
    if plain: I('Base Color').default_value = (.30, .29, .27, 1)
    elif a: L.new(a.outputs[0], I('Base Color'))
    g, fi = pic('head_glow', 1) if s == 'head' else None, pic(f'{s}_fire', 1) if s in ('head', 'body') else None
    if g or fi:                                                                            # the glow that is always there, and the fire that rises before it comes out (HEAT, set for every pose)
        ma = lambda op, a, b: (q := N.new('ShaderNodeMath'), setattr(q, 'operation', op), [L.new(x, q.inputs[i]) if hasattr(x, 'links') else setattr(q.inputs[i], 'default_value', x) for i, x in enumerate((a, b))], q.outputs[0])[3]; v = N.new('ShaderNodeValue'); v.outputs[0].default_value = 0; HEAT.append(v); q = N.new('ShaderNodeValToRGB'); e = q.color_ramp.elements; e[0].color, e[1].color = (1, .20, .025, 1), (1, .50, .13, 1); src = fi or g; L.new(src.outputs[0], q.inputs[0]); L.new(q.outputs[0], I('Emission Color')); L.new(ma('ADD', ma('MULTIPLY', g.outputs[0], .30) if g else 0., ma('MULTIPLY', fi.outputs[0], v.outputs[0]) if fi else 0.), I('Emission Strength'))
    if s == 'wing' and a:
        tr, mx, tp, m2 = N.new('ShaderNodeBsdfTranslucent'), N.new('ShaderNodeMixShader'), N.new('ShaderNodeBsdfTransparent'), N.new('ShaderNodeMixShader'); hs = N.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value = 1.12; hs.inputs['Value'].default_value = 2.8; L.new(a.outputs[0], hs.inputs['Color']); L.new(hs.outputs[0], tr.inputs[0]); mx.inputs[0].default_value = .48; L.new(b.outputs[0], mx.inputs[1]); L.new(tr.outputs[0], mx.inputs[2]); c = N.new('ShaderNodeMath'); c.operation = 'GREATER_THAN'; c.inputs[1].default_value = .5; L.new(a.outputs[1], c.inputs[0]); L.new(c.outputs[0], m2.inputs[0]); L.new(tp.outputs[0], m2.inputs[1]); L.new(mx.outputs[0], m2.inputs[2]); L.new(m2.outputs[0], o.inputs[0])
    return m


def add(name, P, F, mat, uv=None, N=None):
    me = bpy.data.meshes.new(name); me.from_pydata(Z(P).tolist(), [], F.tolist()); ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob); me.materials.append(mat); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
    if uv is not None: vi = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv[vi].astype('f4').ravel())
    if N is not None: me.normals_split_custom_set_from_vertices(Z(N).tolist())
    return ob


def flat(n, c, ro=.8): m = bpy.data.materials.new(n); m.use_nodes = True; b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = ro; return m


def jet(o, d, long=15.):
    """A stand-in for the fire, to see where it goes and what it hides: three ragged skins of light, one in the other."""
    out = []; u = np.cross((0, 1., 0), d); u /= np.linalg.norm(u); w = np.cross(d, u); t, a = np.meshgrid(np.linspace(0, 1, 60), np.linspace(0, 2 * np.pi, 41), indexing='ij'); I = np.arange(60 * 41).reshape(60, 41); F = np.stack([I[:-1, :-1], I[:-1, 1:], I[1:, 1:], I[1:, :-1]], -1).reshape(-1, 4)
    for k in range(3):
        r = (.10 + 1.55 * t ** .85) * (1 - .30 * k) * (1 + .16 * np.sin(3 * a + 9 * t + k) + .10 * np.sin(5 * a - 17 * t + 2 * k)); P = o + d * (t * long * (1 - .12 * k))[..., None] + (np.cos(a) * r)[..., None] * u + (np.sin(a) * r)[..., None] * w + np.array((0, .6, 0)) * (t ** 2)[..., None]; m = bpy.data.materials.new('jet'); m.use_nodes = True; T = m.node_tree; N, L = T.nodes, T.links; ou = next(n for n in N if n.type == 'OUTPUT_MATERIAL'); tc, mp, no, ra, em, tp, mx, sx, fa = (N.new('ShaderNode' + x) for x in ('UVMap', 'Mapping', 'TexNoise', 'ValToRGB', 'Emission', 'BsdfTransparent', 'MixShader', 'SeparateXYZ', 'ValToRGB')); mp.inputs['Scale'].default_value = (3.2, 5.5, 1); mp.inputs['Location'].default_value = (k * 3.3, k * 1.7, 0); no.inputs['Detail'].default_value = 7; no.inputs['Distortion'].default_value = 1.4; L.new(tc.outputs[0], mp.inputs[0]); L.new(mp.outputs[0], no.inputs['Vector']); L.new(tc.outputs[0], sx.inputs[0]); L.new(sx.outputs[1], fa.inputs[0]); e = fa.color_ramp.elements; e[0].color, e[1].color = (.85, .85, .85, 1), (0, 0, 0, 1); e[0].position, e[1].position = .15, 1.; mu = N.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; e = ra.color_ramp.elements; e[0].position, e[1].position = .40, .66; L.new(no.outputs[0], ra.inputs[0]); L.new(ra.outputs[0], mu.inputs[0]); L.new(fa.outputs[0], mu.inputs[1]); em.inputs[0].default_value = ((1, .22, .03, 1), (1, .36, .07, 1), (1, .62, .24, 1))[k]; em.inputs[1].default_value = (5, 9, 16)[k]; L.new(mu.outputs[0], mx.inputs[0]); L.new(tp.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], ou.inputs[0]); out.append(add('jet', P.reshape(-1, 3), F, m, np.stack([a / (2 * np.pi), t], -1).reshape(-1, 2)))
    return out


z = np.load(lev); mats = sorted({k.split('.')[0] for k in z.files}); MT = {k: material(k) for k in mats}; earth = flat('earth', (.17, .155, .135), .95); t = earth.node_tree; b = next(x for x in t.nodes if x.type == 'BSDF_PRINCIPLED'); n1 = t.nodes.new('ShaderNodeTexNoise'); n1.inputs['Scale'].default_value = .9; n1.inputs['Detail'].default_value = 12; tc = t.nodes.new('ShaderNodeTexCoord'); cr = t.nodes.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].color = (.085, .078, .070, 1); cr.color_ramp.elements[0].position = .32; cr.color_ramp.elements[1].color = (.24, .22, .185, 1); cr.color_ramp.elements[1].position = .70; bu = t.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .5; bu.inputs['Distance'].default_value = .12; t.links.new(tc.outputs['Object'], n1.inputs['Vector']); t.links.new(n1.outputs[0], cr.inputs[0]); t.links.new(cr.outputs[0], b.inputs['Base Color']); t.links.new(n1.outputs[0], bu.inputs['Height']); t.links.new(bu.outputs[0], b.inputs['Normal'])
KEY = dict(quarter=77, side=45, front=55, face=77, profile=42, eye=80, chest=60, muzzle=50, climb=85)      # where round her the sun stands in these views (degrees from ahead to her left); in all others behind her right shoulder
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.clip_end = 2000; brown, blue = flat('horse', (.12, .07, .04), .6), flat('rider', (.08, .11, .16), .7)
for j in jobs:
    pose, views = j.split(':'); views = views.split(','); B = np.load(f'{work}/st_{pose}/pose.npy').astype(float); obs = []
    for k in mats: m = {a: z[f'{k}.{a}'] for a in ('P', 'N', 'uv', 'J', 'W', 'F')}; P, N = M.bent(m, B); obs.append(add(k, P, m['F'], MT[k], m['uv'], N))
    extra, scene = [], []; jt = np.load(f'{work}/st_{pose}/jet.npy') if os.path.exists(f'{work}/st_{pose}/jet.npy') else np.zeros(7)
    for v in HEAT: v.outputs[0].default_value = float(os.environ.get('FIRE', jt[6]))
    if jt[6] > 10: obs += jet(jt[:3], jt[3:6])
    for line in open(f'{work}/st_{pose}/look.txt'):
        a = line.split()
        if a[0] == 'scene': scene = []
        elif a[0] == 'mesh' and ('horse' in a[1] or 'rider' in a[1]): scene.append((a[1], a[2]))
        elif a[0] == 'cam':
            v = os.path.basename(a[1])[:-4].rsplit('_', 1)[1]
            if v not in views: continue
            [bpy.data.objects.remove(o) for o in extra]; extra = [add('beside', np.load(p), np.load(f), brown if 'horse' in p else blue) for p, f in scene]; e, at = (Vector(Z(np.array([float(x) for x in a[i:i + 3]])).tolist()) for i in (4, 7)); fov = float(a[10]); dark = a[11] == 'black'; low = -16. if pose in ('top', 'bottom') or pose.startswith('beat_') else -40. if v == 'rider' and pose in ('glide', 'dive', 'fly', 'flyfire', 'divefire') else 0.; under = e.z < low; d = at - e; zz = -d.normalized(); up = Vector((0, 0, 1)) if abs(zz.z) < .999 else Vector((0, 1, 0)); xx = up.cross(zz).normalized(); yy = zz.cross(xx); co.matrix_world = Matrix(((xx.x, yy.x, zz.x, e.x), (xx.y, yy.y, zz.y, e.y), (xx.z, yy.z, zz.z, e.z), (0, 0, 0, 1))); cam.angle_x = math.radians(fov); cam.sensor_fit = 'HORIZONTAL'
            if not under and not a[-1] == 'air': bpy.ops.mesh.primitive_plane_add(size=1200, location=(0, 0, low)); gr = bpy.context.object; gr.data.materials.append(earth); extra.append(gr)
            az = KEY.get(v); so.rotation_euler = (SUN if az is None else Vector(Z(np.array((math.sin(math.radians(az)) * .76, .65, math.cos(math.radians(az)) * .76))).tolist())).to_track_quat('Z', 'Y').to_euler()
            sc.view_settings.exposure = dict(eye=.55, foot=.5, light=.6, mouth=.4, maw=.3, face=.05, profile=.05, muzzle=.05).get(v, .0 if az else .15); sc.render.filepath = f'{out}/{pose}_{v}.png'; bpy.ops.render.render(write_still=True); print('SHOT', pose, v, round(time.time() - T0), 's')
    [bpy.data.objects.remove(o) for o in obs + extra]
