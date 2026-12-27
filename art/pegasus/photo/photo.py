# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -t 2 --python photo.py -- <shot> ... : one picture per shot of shots.py, or a film with FILM=<frames>.
Environment: ENGINE cycles|eevee, DEVICE cpu|gpu, SPP samples, SCALE of the resolution, TAG for the file name, OUT folder."""
import json
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.dont_write_bytecode = True; sys.path[:0] = [HERE, os.path.dirname(HERE)]
import horsekit
import shots
import stage
from coats import LIVERIES

WORK = os.environ.get('PEGASUS_WORK', os.path.abspath(os.path.join(horsekit.ROOT, '..', 'out', 'pegasus', 'work'))); E = os.environ.get; OUT = E('OUT', WORK + '/raw')
TWO = ('WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth', 'WH_Hair', 'WH_Feather')
RIDER = dict(R_tunic=((.085, .062, .040), .92, .05, .5, 90), R_breeches=((.045, .036, .028), .9, .03, .4, 120), R_boots=((.040, .022, .013), .48, 0, .35, 40), R_gloves=((.060, .034, .020), .6, 0, .3, 70), R_head=((.075, .056, .044), .9, 0, .5, 120), R_belt=((.030, .016, .009), .45, 0, .3, 50), R_cloak=((.075, .010, .010), .95, .06, .5, 140))
THROUGH = .30                                                      # light that comes through a feather from behind: the same number as `translucent` in blocks/pegasus.materials.json


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]; return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c]


def table(key):
    """material -> albedo, tint, orm, normal, roughness: as horse/art/model/mats.py, and the feathers."""
    L = LIVERIES[key]; return {'WH_Coat': (f'coat_{key}', '#ffffff', None, 'coat_normal', .56), 'WH_Hoof': ('hoof_albedo', L['hoof'], None, 'hoof_normal', .62), 'WH_Eye': ('eye_albedo', '#ffffff', None, None, .06), 'WH_Mouth': ('mouth_albedo', '#ffffff', None, None, .45), 'WH_Hair': ('hair_albedo', L['hair'], 'hair_orm', 'hair_normal', .5), 'WH_Steel': ('metal_albedo', L['steel'], 'metal_orm', 'metal_normal', .4),
        'WH_Brass': ('metal_albedo', L['brass'], 'metal_orm', 'metal_normal', .4), 'WH_Leather': ('leather_albedo', L['leather'], 'leather_orm', 'leather_normal', .6), 'WH_Cloth': (f'cloth_{key}', '#ffffff', 'cloth_orm', 'cloth_normal', .9), 'WH_Feather': (f'feather_{key}', '#ffffff', 'feather_orm', 'feather_normal', .6)}


def material(name, key, fog):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, K = nt.nodes.new, nt.links.new; o, b = N('ShaderNodeOutputMaterial'), N('ShaderNodeBsdfPrincipled'); out = b.outputs[0]
    if name in RIDER:
        c, r, sheen, bump, sc = RIDER[name]; b.inputs['Roughness'].default_value = r; b.inputs['Sheen Weight'].default_value = sheen; g = N('ShaderNodeTexCoord'); t = N('ShaderNodeTexNoise'); t.inputs['Scale'].default_value = sc; t.inputs['Detail'].default_value = 6; q = N('ShaderNodeBump'); q.inputs['Strength'].default_value = bump; q.inputs['Distance'].default_value = .004; K(g.outputs['Object'], t.inputs['Vector']); K(t.outputs[0], q.inputs['Height']); K(q.outputs[0], b.inputs['Normal'])
        x = N('ShaderNodeValToRGB'); x.color_ramp.elements[0].color = (*[v * .55 for v in c], 1); x.color_ramp.elements[1].color = (*[v * 1.35 for v in c], 1); t2 = N('ShaderNodeTexNoise'); t2.inputs['Scale'].default_value = 7; t2.inputs['Detail'].default_value = 5; K(g.outputs['Object'], t2.inputs['Vector']); K(t2.outputs[0], x.inputs[0]); K(x.outputs[0], b.inputs['Base Color'])
    else:
        def img(n, data):
            i = bpy.data.images.load(horsekit.picture(n), check_existing=True)
            if data:
                i.colorspace_settings.name = 'Non-Color'
            t = N('ShaderNodeTexImage'); t.image = i; return t
        alb, tint, orm, nrm, rough = table(key)[name]; T = img(alb, False); mx = N('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1; c = [i for i in mx.inputs if i.type == 'RGBA']; K(T.outputs[0], c[0]); c[1].default_value = (*lin(tint), 1); col = [q for q in mx.outputs if q.type == 'RGBA'][0]; K(col, b.inputs['Base Color']); b.inputs['Roughness'].default_value = rough
        if orm:
            q = img(orm, True); s = N('ShaderNodeSeparateColor'); K(q.outputs[0], s.inputs[0]); K(s.outputs[1], b.inputs['Roughness']); K(s.outputs[2], b.inputs['Metallic'])
        if nrm:
            q = img(nrm, True); k = N('ShaderNodeNormalMap'); K(q.outputs[0], k.inputs[1]); K(k.outputs[0], b.inputs['Normal'])
        if name == 'WH_Feather':
            t = N('ShaderNodeBsdfTranslucent'); K(col, t.inputs[0]); s = N('ShaderNodeMixShader'); s.inputs[0].default_value = THROUGH; K(b.outputs[0], s.inputs[1]); K(t.outputs[0], s.inputs[2]); out = s.outputs[0]
        if name in ('WH_Hair', 'WH_Feather'):
            t = N('ShaderNodeBsdfTransparent'); s = N('ShaderNodeMixShader'); K(T.outputs[1], s.inputs[0]); K(t.outputs[0], s.inputs[1]); K(out, s.inputs[2]); out = s.outputs[0]; m.surface_render_method = 'DITHERED'
        m.use_backface_culling = name not in TWO
    K(stage.fog(nt, out, fog) if fog else out, o.inputs[0]); return m


def animal(name, key, sc, fog, loc=(0, 0, 0), yaw=0):
    z = np.load(f'{WORK}/scenes/{name}.npz'); pa = bpy.data.objects.new('H', None); sc.collection.objects.link(pa); pa.location = loc; pa.rotation_euler[2] = math.radians(yaw); B = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)
    for k in sorted({x.split('/')[0] for x in z.files}):
        P, I = B(z[k + '/P']), z[k + '/I']; me = bpy.data.meshes.new(k); n, m = len(P), len(I); me.vertices.add(n); me.vertices.foreach_set('co', P.astype('f4').ravel()); me.loops.add(m * 3); me.loops.foreach_set('vertex_index', I.ravel().astype('i4')); me.polygons.add(m); me.polygons.foreach_set('loop_start', np.arange(0, m * 3, 3, dtype='i4')); me.update(calc_edges=True)
        if k + '/UV' in z.files:
            uv = me.uv_layers.new(name='UVMap'); U = z[k + '/UV'][I.ravel()].copy(); U[:, 1] = 1 - U[:, 1]; uv.data.foreach_set('uv', U.ravel())
        me.polygons.foreach_set('use_smooth', np.ones(m, bool)); me.normals_split_custom_set_from_vertices(B(z[k + '/N']).tolist()); mt = bpy.data.materials.get(k + '@' + key) or material(k, key, fog); mt.name = k + '@' + key; me.materials.append(mt); o = bpy.data.objects.new(k, me); o.parent = pa; sc.collection.objects.link(o)
    return pa


def settings(sc, j, keep):
    """Size, colours and the renderer."""
    r = sc.render; k = float(E('SCALE', 1)); assert 0 < k <= 2, 'SCALE is a factor, 0.6 for 60 percent'; r.resolution_x, r.resolution_y = [int(x * k) // 2 * 2 for x in j['res']]; r.image_settings.file_format = 'PNG'; r.image_settings.color_depth = '16'; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = j.get('look', 'AgX - Medium High Contrast'); sc.view_settings.exposure = j.get('exposure', 0); spp = int(E('SPP', j.get('samples', 160))); r.threads_mode = 'FIXED'; r.threads = int(E('THREADS', 2))
    if E('ENGINE', 'cycles') == 'eevee':
        r.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = spp; sc.eevee.use_raytracing = True
    else:
        r.engine = 'CYCLES'; y = sc.cycles; y.samples = spp; y.use_adaptive_sampling = True; y.adaptive_threshold = float(E('NOISE', .015)); y.use_denoising = True; y.max_bounces = 7; y.diffuse_bounces = 3; y.glossy_bounces = 3; y.transparent_max_bounces = 64; y.sample_clamp_indirect = 4; y.device = 'CPU'
        if E('DEVICE', 'cpu') == 'gpu':
            p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in p.devices]; y.device = 'GPU'; r.use_persistent_data = keep
    return r


def shoot(name, film=0):
    t0 = time.time(); j = shots.SHOTS[name]; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; F = j.get('fog'); H = [animal(h['pose'], h.get('coat', 'pearl'), sc, F, h.get('loc', (0, 0, 0)), h.get('yaw', 0)) for h in j['animals']]
    if j.get('ground'):
        G, u = stage.ground(j['ground'], sc, F)
        for g in j.get('grass', []):
            stage.grass(g, sc, F, G, u)
    if j.get('ridges'):
        stage.ridges(j['ridges'], sc)
    stage.world(j['world'], sc)
    for l in j.get('lights', []):
        stage.light(l, sc)
    c = j['cam']; cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; e, t = Vector(c['eye']), Vector(c['target']); cam.location = e; cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = c.get('lens', 50); cam.data.clip_start = .05; cam.data.clip_end = 2000
    if c.get('f'):
        cam.data.dof.use_dof = True; cam.data.dof.aperture_fstop = c['f']; cam.data.dof.focus_distance = c.get('focus', (t - e).length)
    r = settings(sc, j, bool(film))
    print('built', name, round(time.time() - t0, 1), flush=True)
    if film:                                                       # the animal turns on the spot, light and place stay
        r.image_settings.color_depth = '8'; d = f'{OUT}/{name}{E("TAG", "")}'; os.makedirs(d, exist_ok=True); a, b = [int(x) for x in E('PART', f'0,{film}').split(',')]
        for f in range(a, b):
            for h, s in zip(H, j['animals']):
                h.rotation_euler[2] = math.radians(s.get('yaw', 0) + 360 * f / film); g = f'{WORK}/scenes/{name}/{f:04d}.npz'
                if os.path.exists(g):                              # the wings of this frame
                    z = np.load(g)
                    for o in [o for o in h.children if o.name.split('.')[0] + '/P' in z.files]:
                        k = o.name.split('.')[0]; B = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1); o.data.vertices.foreach_set('co', B(z[k + '/P']).ravel()); o.data.normals_split_custom_set_from_vertices(B(z[k + '/N']).tolist()); o.data.update()
            r.filepath = f'{d}/{f:04d}.png'
            if not os.path.exists(r.filepath):
                bpy.ops.render.render(write_still=True)
        print('FILM', name, round(time.time() - t0, 1), flush=True); return
    os.makedirs(OUT, exist_ok=True); r.filepath = f'{OUT}/{name}{E("TAG", "")}.png'; bpy.ops.render.render(write_still=True); print('SHOT', name, round(time.time() - t0, 1), flush=True)


SIDES = [(.50, .16, -.86), (-1, .10, .02), (.42, .62, .80), (.50, -.72, -.50)]     # from the front left, the right side, behind and above, below


def sheet(pose):
    """A proof pose from four sides, as large as the frame takes it: <OUT>/sheet/<pose>_<n>.png."""
    t0 = time.time(); j = shots.SHEET; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; h = animal(pose, 'pearl', sc, None); stage.world(j['world'], sc); [stage.light(l, sc) for l in j['lights']]; P = np.concatenate([np.array([v.co for v in o.data.vertices]) for o in h.children]); r = settings(sc, j, True)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 60; tx = 18 / 60 * .94; ty = tx * j['res'][1] / j['res'][0]; d = f'{OUT}/sheet'; os.makedirs(d, exist_ok=True)
    for k, (x, up, z) in enumerate(SIDES):
        v = Vector((x, z, up)).normalized(); R = np.array(v.to_track_quat('Z', 'Y').to_matrix()); q = P @ R; lo = np.array([(q[:, 0] + q[:, 2] * 0).min(), q[:, 1].min()]); hi = np.array([q[:, 0].max(), q[:, 1].max()]); c = (lo + hi) / 2
        for _ in range(30):                                        # move aside and back until every point just fits
            D = max((np.abs(q[:, 0] - c[0]) / tx + q[:, 2]).max(), (np.abs(q[:, 1] - c[1]) / ty + q[:, 2]).max()); w = D - q[:, 2]; a, b = (q[:, 0] - c[0]) / w, (q[:, 1] - c[1]) / w; c = c + np.array([a.max() + a.min(), b.max() + b.min()]) / 2 * w.min() * .8
        cam.location = Vector(R @ np.array([c[0], c[1], D])); cam.rotation_euler = v.to_track_quat('Z', 'Y').to_euler(); r.filepath = f'{d}/{pose}_{k}.png'; bpy.ops.render.render(write_still=True)
    print('SHEET', pose, round(time.time() - t0, 1), flush=True)


def views(args):
    """view:<pose>:<eye x,y,z,target x,y,z,lens>[:...] : quick looks in the light of the sheet, Blender axes -> <OUT>/view_<n>.png."""
    pose, *cams = args.split(':'); j = shots.SHEET; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; animal(pose, 'pearl', sc, None); stage.world(j['world'], sc); [stage.light(l, sc) for l in j['lights']]; r = settings(sc, j, True); cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    for i, c in enumerate(cams):
        v = [float(x) for x in c.split(',')]; e, t = Vector(v[:3]), Vector(v[3:6]); cam.location = e; cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = v[6]; r.filepath = f'{OUT}/view_{pose}_{i}.png'; bpy.ops.render.render(write_still=True)


for n in sys.argv[sys.argv.index('--') + 1:]:
    if n.startswith('view:'):
        views(n[5:]); continue
    sheet(n[6:]) if n.startswith('sheet:') else shoot(n, int(E('FILM', 0)))
