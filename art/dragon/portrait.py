#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""portrait.py: the dragon's pictures for the stable's window, icons/portraits/dragon-{a,b}{,-night}.png (256 x 256) and -small.png (100 x 100): her head and neck on the plate all mounts have (art/portraits/frame.py).

    blender -b --factory-startup -P art/dragon/portrait.py -- OUT      # draws OUT/<key>.png, 1024 x 1024 with nothing behind her; a graphics card, some 10 seconds each. CYCLES_CARD=METAL on a Mac, OPTIX else
    python3 art/dragon/portrait.py OUT                                 # puts them on their plates, into icons/portraits
    python3 art/tools/pack_pictures.py icons/portraits/dragon-*.png

She is drawn from the models the game shows her with (models/sized), painted as her blocks say. All four are the same picture of her: only the coat and the armour change."""
import json
import math
import os
import sys

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.join(ROOT, 'art', 'dragon', 'armour'))
from icon import Glb, about, moment  # noqa: E402

SIZE, SAMPLES = 1024, 128
#            model, coat, armour, cloth and metal of the plate
LOOKS = {'dragon-a': ('dragon', 'a', False, '#86351d', '#c9a45c'), 'dragon-b': ('dragon_b', 'b', False, '#2f4f5a', '#b08d57'), 'dragon-a-night': ('dragon_night', 'a', True, '#2c4196', '#c8ccd2'), 'dragon-b-night': ('dragon_night_b', 'b', True, '#2c4196', '#c8ccd2')}
FROM, AT, OFF, WIDE = (.52, -.08, .85), 'head', (.53, 0), 4.2          # to the camera (x to her left, y up, z ahead); the window: this joint, metres to the right and up from it, metres across
SIDE, UP = (1, 0, 0), (0, 1, 0)
CLIP = 'listen@1'          # she holds her neck up and listens; the plate shows the middle two thirds of the window
TURN = {'head': ((UP, 24),), **{f'eyelid_{x}_{y}': ((SIDE, a),) for x, a in (('upper', -20), ('lower', 20)) for y in 'LR'}}          # degrees, over the clip: her face to us, her eyes open
JAW = -18          # degrees from the mouth she was built with, which is open: shut
# from (camera, right, up), strength, colour, how soft: the mounts' sun from the upper left, a weak one from behind for the edge of a dark coat
LIGHT = dict(sun=((.62, -.50, .72), 11., (1, .95, .88), .10), edge=((-.80, .55, .50), 4.8, (.86, .93, 1), .30))
SKY, GLOW, EYE, LAMP = ((.55, .66, .80), 1.1), 6., 15., 1.4          # GLOW: her armour's pearl and stars; EYE and LAMP: her eye, and the light it throws into its hollow


def draw(out, jobs=None):
    """in Blender"""
    import bpy
    from mathutils import Vector
    os.makedirs(out, exist_ok=True); blocks = {**json.load(open(f'{ROOT}/blocks/dragon.materials.json'))['materials'], **json.load(open(f'{ROOT}/art/dragon/armour/night.json'))['materials']}; card = os.environ.get('CYCLES_CARD', 'METAL' if sys.platform == 'darwin' else 'OPTIX')
    ground = Glb(f'{ROOT}/models/sized/dragon-ground-clips.glb'); turned = lambda q: np.stack([q[..., 0], -q[..., 2], q[..., 1]], -1); have = None

    def paint(name, k, eye, glow):
        q = bpy.data.materials.new(name); q.use_nodes = True; t = q.node_tree; b = next(x for x in t.nodes if x.type == 'BSDF_PRINCIPLED'); link = t.links.new

        def picture(f, data):
            x = t.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(f'{ROOT}/{f}', check_existing=True); x.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
            return x.outputs
        a = picture(k['albedo'], False); link(a[0], b.inputs['Base Color']); n = t.nodes.new('ShaderNodeNormalMap'); link(picture(k['normal'], True)[0], n.inputs['Color']); link(n.outputs[0], b.inputs['Normal'])
        s = t.nodes.new('ShaderNodeSeparateColor'); link(picture(k['metallicRoughness'], True)[0], s.inputs[0]); link(s.outputs[1], b.inputs['Roughness']); link(s.outputs[2], b.inputs['Metallic'])
        if k.get('kind') == 'cutout': link(a['Alpha'], b.inputs['Alpha'])
        if 'emissive' in k:
            e = k['emissive']; c = e.get('color', '#ffffff'); x = t.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; i = [y for y in x.inputs if y.type == 'RGBA']
            link(picture(e['map'], False)[0], i[0]); i[1].default_value = (*((int(c[y:y + 2], 16) / 255) ** 2.2 for y in (1, 3, 5)), 1); link(next(y for y in x.outputs if y.type == 'RGBA'), b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = e['strength'] * (eye if name.endswith('head') else glow)
        return q

    for job in jobs or [dict(name=k, look=k) for k in LOOKS]:
        model, coat, night = LOOKS[job['look']][:3]; turn, view = job.get('turn', TURN), [job.get(x) for x in ('look', 'turn', 'clip', 'jaw', 'eye', 'glow')]
        if view != have:
            bpy.ops.wm.read_factory_settings(use_empty=True); have = view; sc = bpy.context.scene
            m = Glb(f'{ROOT}/models/sized/{model}.glb'); N = m.g['nodes']; J = m.g['skins'][0]['joints']; names = [N[j]['name'] for j in J]; up = {c: i for i, x in enumerate(N) for c in x.get('children', [])}; above = [J.index(up[j]) if up.get(j) in J else -1 for j in J]
            bind = m.arr(m.g['skins'][0]['inverseBindMatrices']).reshape(-1, 4, 4).swapaxes(1, 2); clip, at = job.get('clip', CLIP).split('@'); L = moment(ground, clip, float(at), names); jaw = names.index('jaw'); own = np.linalg.inv(bind[jaw]); L[jaw] = bind[above[jaw]] @ own; L[jaw][:3, :3] = L[jaw][:3, :3] @ own[:3, :3].T @ about(SIDE, job.get('jaw', JAW)) @ own[:3, :3]
            G = [None] * len(L)
            for i, n in enumerate(names):
                G[i] = L[i] if above[i] < 0 else G[above[i]] @ L[i]
                for axis, degrees in turn.get(n, ()): G[i][:3, :3] = about(axis, degrees) @ G[i][:3, :3]
            G = np.array(G); skin = (G @ bind)[:, :3]
            for q in m.g['meshes'][0]['primitives']:
                n = m.g['materials'][q['material']]['name']; part = n.split('_')[-1]; P, nn, uv, j, w = (m.arr(q['attributes'][k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0', 'JOINTS_0', 'WEIGHTS_0')); F = m.arr(q['indices']).astype('i4').reshape(-1, 3); A = np.einsum('nk,nkab->nab', w / w.sum(1, keepdims=True), skin[j.astype(int)])
                me = bpy.data.meshes.new(n); me.from_pydata(turned(np.einsum('nab,nb->na', A[:, :, :3], P) + A[:, :, 3]).tolist(), [], F.tolist()); me.uv_layers.new(name='uv').uv.foreach_set('vector', (uv * (1, -1) + (0, 1))[F.ravel()].astype('f4').ravel()); me.polygons.foreach_set('use_smooth', [True] * len(F))
                nn = np.einsum('nab,nb->na', A[:, :, :3], nn); me.normals_split_custom_set_from_vertices(turned(nn / np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)).tolist())
                me.materials.append(paint(n, blocks['dragon.armour.night' if part == 'armour' else 'dragon.horn' if part == 'horn' else f'dragon.armour.night.{coat}.{part}' if night else f'dragon.{coat}.{part}'], job.get('eye', EYE), job.get('glow', GLOW))); sc.collection.objects.link(bpy.data.objects.new(n, me))
            p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = card; p.get_devices()
            for d in p.devices: d.use = d.type == card
            sc.render.engine = 'CYCLES'; cy = sc.cycles; cy.device = 'GPU'; cy.use_denoising = True; cy.use_adaptive_sampling = True; cy.adaptive_threshold = .02; cy.max_bounces = 5; cy.transparent_max_bounces = 64
            sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.render.film_transparent = True; f = sc.render.image_settings; f.file_format = 'PNG'; f.color_mode = 'RGBA'
            w = bpy.data.worlds.new('sky'); sc.world = w; w.use_nodes = True; bg = next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND'); bg.inputs[0].default_value = (*SKY[0], 1)
            cam = bpy.data.objects.new('camera', bpy.data.cameras.new('camera')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85; suns = {}
            for n in (*LIGHT, 'eye'): suns[n] = bpy.data.objects.new(n, bpy.data.lights.new(n, 'POINT' if n == 'eye' else 'SUN')); sc.collection.objects.link(suns[n])
        D = turned(np.array(job.get('from', FROM), float)); D /= np.linalg.norm(D); R = np.cross((0, 0, 1), D); R /= np.linalg.norm(R); U = np.cross(D, R); x, y = job.get('off', OFF); wide = job.get('wide', WIDE); at = turned(G[names.index(job.get('at', AT))][:3, 3]) + R * x + U * y
        for n, ((d, r, u), e, c, a) in LIGHT.items(): o = suns[n]; o.data.energy, o.data.color, o.data.angle = e * job.get(n, 1), c, a; o.rotation_euler = Vector(D * d + R * r + U * u).to_track_quat('Z', 'Y').to_euler()
        o = suns['eye']; o.data.energy, o.data.color, o.data.shadow_soft_size = job.get('lamp', LAMP), (1, .60, .14), .03; o.location = Vector(turned(G[names.index('eye_L')][:3, 3]) + D * .08)
        bg.inputs[1].default_value = job.get('sky', SKY[1]); cam.location = Vector(at + D * wide * 85 / 36); cam.rotation_euler = Vector(D).to_track_quat('Z', 'Y').to_euler(); cam.data.clip_end = 500
        sc.cycles.samples = job.get('samples', SAMPLES); sc.render.resolution_x = sc.render.resolution_y = job.get('size', SIZE); sc.render.filepath = os.path.join(os.path.abspath(out), job['name'] + '.png'); bpy.ops.render.render(write_still=True); print('DREW', job['name'], flush=True)


def frame(out, to=None):
    """on the horses' plate"""
    import runpy
    import tempfile
    from PIL import Image
    to = to or f'{ROOT}/icons/portraits'
    with tempfile.TemporaryDirectory() as empty:          # it frames nothing there, and we have its plate
        before, sys.argv = sys.argv, ['frame.py', empty, empty]; plate = runpy.run_path(f'{ROOT}/art/portraits/frame.py')['plate']; sys.argv = before
    for key, (*_, cloth, metal) in LOOKS.items():
        whole = plate(f'{out}/{key}.png', cloth, metal, .985, False); whole.save(f'{to}/{key}.png', optimize=True); whole.resize((100, 100), Image.LANCZOS, reducing_gap=3).save(f'{to}/{key}-small.png', optimize=True); print(key)


if __name__ == '__main__':
    if '--' in sys.argv: a = sys.argv[sys.argv.index('--') + 1:]; draw(a[0], json.load(open(a[1])) if len(a) > 1 else None)
    elif len(sys.argv) == 2: frame(sys.argv[1])
    else: sys.exit(__doc__)
