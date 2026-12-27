#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""icon.py: icons/dragon-armor-night.png, the picture of The Stolen Night for its slot, 256 x 256 with alpha.

    python3 art/dragon/armour/icon.py [--from TREE] [--keep PICTURE.png]      # some 20 seconds with a graphics card; CYCLES_CARD=METAL on a Mac, OPTIX else
    python3 art/tools/pack_pictures.py icons/dragon-armor-night.png

TREE: a checkout with her armour's models and pictures (models/mounts/dragon/armour), if this one lacks them. --keep: the drawing itself, 1024 x 1024.

It is the horse's legendary icons once more (icons/horse-armor-l1.png to l4.png): the same angle, lens, lights, studio and fading edge. Three things are different, because she is in the picture and the horse isn't:
- Every light is there three times, for the armour, for the skin of her wings and for herself (STRONG). All alike, her dark coat turns pale and the skin of the wings white, and at 40 pixels nobody sees the armour any more: it gets the most, she the least.
- One light more from below for the armour: her breastplate and its gold look down.
- Her pose is put together from her own clips: standing with the bent neck, so that the moon stands free behind it; the wings as she lies, their fan close behind the moon; the legs as she glides. TURN takes the far arm behind her head, the sextant of
  the near one out of the picture, and her face a little towards us."""
import argparse
import json
import math
import os
import struct
import subprocess
import sys
import tempfile

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..'))
OUT = 'icons/dragon-armor-night.png'
SIZE, SAMPLES = 1024, 96

FROM = (.80, -.62, .16)          # to the camera (Blender's axes: x to her left, -y ahead, z up), as for the horse
AT, OFF, WIDE = 'neck_006', (-.12, -.61), 7.5          # the window: this joint, metres to the right and up from it, and how many metres it shows
VIEW, SIDE, UP = (.80, .16, .62), (1, 0, 0), (0, 1, 0)          # axes of the model: towards the camera, to her left, up
TURN = {'head': ((SIDE, -12), (UP, 8)), 'wing_arm_L': ((VIEW, 28),), 'wing_arm_R': ((VIEW, -8),), 'wing_hand_R': ((VIEW, 6),)}          # degrees

# from (camera, right, up), strength, colour, how soft: all but the last from the horse's
LIGHT = dict(key=((.62, -.50, .72), 5., (1, .95, .88), .30), fill=((.80, .75, .05), 2.4, (.86, .92, 1), .9), top=((-.45, .10, 1.), 7.5, (.92, .96, 1), .30), rim_r=((-.80, .70, .50), 11., (.86, .93, 1), .30), rim_l=((-.70, -.85, .35), 8., (.90, .95, 1), .30),
             edge_r=((-1., .55, .12), 60., (.86, .93, 1), .20), edge_l=((-1., -.60, .20), 60., (.90, .95, 1), .20), low=((.80, -.10, -.55), 5., (1, .96, .90), 2.4))
STRONG = dict(armour=dict(key=2.7, fill=1., top=.35, rim_r=1.3, rim_l=1.3, edge_r=.35, edge_l=.35, low=1.4), wing=dict(key=3., fill=2.4, top=.8, rim_r=.15, rim_l=.1, edge_r=.05, edge_l=0, low=0), her=dict(key=.65, fill=.7, top=.5, rim_r=.8, rim_l=.35, edge_r=1., edge_l=.08, low=.15))
WHOSE = dict(armour='armour', dragon_wing='wing', dragon_head='her', dragon_body='her', dragon_horn='her')
ROUND, STARS, EYE = 1.5, 4., 2.5          # the light all round; how much brighter than in the game her stars and her eye glow (more of the second, and the corner of her mouth burns)

TYPES = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
MANY = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16)


class Glb:
    def __init__(self, path):
        b = open(path, 'rb').read()
        n, = struct.unpack_from('<I', b, 12)
        self.g, self.d = json.loads(b[20:20 + n]), b[28 + n:]

    def arr(self, i):
        a = self.g['accessors'][i]; v = self.g['bufferViews'][a['bufferView']]; t = np.dtype(TYPES[a['componentType']]); m = MANY[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); s = v.get('byteStride') or t.itemsize * m
        x = np.lib.stride_tricks.as_strided(np.frombuffer(self.d, 'u1', count=(a['count'] - 1) * s + t.itemsize * m, offset=o), (a['count'], t.itemsize * m), (s, 1)).copy().view(t).astype(float).reshape(a['count'], m)
        return np.maximum(x / np.iinfo(t).max, -1) if a.get('normalized') else x


def matrix(q, x):
    a, b, c, w = q / np.linalg.norm(q); M = np.eye(4); M[:3, 3] = x
    M[:3, :3] = [[1 - 2 * (b * b + c * c), 2 * (a * b - c * w), 2 * (a * c + b * w)], [2 * (a * b + c * w), 1 - 2 * (a * a + c * c), 2 * (b * c - a * w)], [2 * (a * c - b * w), 2 * (b * c + a * w), 1 - 2 * (a * a + b * b)]]
    return M


def moment(glb, clip, t, names):
    """every joint in the frame of the one above it, at `t` seconds of a clip"""
    N = glb.g['nodes']; at = {n['name']: i for i, n in enumerate(N)}; rot = {i: np.array(n.get('rotation', (0, 0, 0, 1)), float) for i, n in enumerate(N)}; pos = {i: np.array(n.get('translation', (0, 0, 0)), float) for i, n in enumerate(N)}
    a = next(a for a in glb.g['animations'] if a['name'] == clip)
    for c in a['channels']:
        s = a['samplers'][c['sampler']]; k, v = glb.arr(s['input'])[:, 0], glb.arr(s['output']); j = c['target']['node']; i = int(np.clip(np.searchsorted(k, t, 'right') - 1, 0, max(len(k) - 2, 0))); e = min(i + 1, len(k) - 1); u = float(np.clip((t - k[i]) / max(k[e] - k[i], 1e-9), 0, 1))
        if c['target']['path'] == 'rotation': rot[j] = v[i] * (1 - u) + (v[e] if v[i] @ v[e] >= 0 else -v[e]) * u
        elif c['target']['path'] == 'translation': pos[j] = v[i] * (1 - u) + v[e] * u
    return [matrix(rot[at[n]], pos[at[n]]) for n in names]


def about(axis, degrees):
    x, y, z = np.array(axis, float) / np.linalg.norm(axis); K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); r = math.radians(degrees)
    return np.eye(3) + math.sin(r) * K + (1 - math.cos(r)) * K @ K


def pose(tree, names, above):
    ground, ride, all_ = (Glb(f'{tree}/models/{f}.glb') for f in ('dragon-ground-clips', 'dragon-ride-clips', 'dragon-clips'))
    L = moment(ground, 'stand', 1., names); wings, legs, back = moment(ground, 'lie', .5, names), moment(ride, 'ride_glide', .5, names), moment(all_, 'ridden', .5, names)
    for i, n in enumerate(names):
        if 'wing' in n: L[i] = wings[i]
        elif n.startswith(('thigh', 'lower_leg', 'hind_foot', 'toe')): L[i] = legs[i]
        elif n in ('spike_1', 'spike_2', 'spike_3', 'spike_4', 'spike_5'): L[i] = back[i]          # laid down under the saddle
    W = [None] * len(L)
    for i, n in enumerate(names):          # a joint always stands behind the one above it
        W[i] = L[i] if above[i] < 0 else W[above[i]] @ L[i]
        for axis, degrees in TURN.get(n, ()): W[i][:3, :3] = about(axis, degrees) @ W[i][:3, :3]
    return np.array(W)


def draw(tree, path):
    """in Blender"""
    import bpy
    from mathutils import Vector
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; p = bpy.context.preferences.addons['cycles'].preferences; card = os.environ.get('CYCLES_CARD', 'METAL' if sys.platform == 'darwin' else 'OPTIX')
    p.compute_device_type = card; p.get_devices()
    for d in p.devices: d.use = d.type == card
    sc.render.engine = 'CYCLES'; cy = sc.cycles; cy.device = 'GPU'; cy.samples = SAMPLES; cy.use_denoising = True; cy.use_adaptive_sampling = True; cy.adaptive_threshold = .03; cy.max_bounces = 5; cy.transparent_max_bounces = 64
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.render.film_transparent = True; f = sc.render.image_settings; f.file_format = 'PNG'; f.color_mode = 'RGBA'; sc.render.resolution_x = sc.render.resolution_y = SIZE

    small = json.load(open(f'{tree}/art/dragon/armour/night.json')); blocks = {**json.load(open(f'{tree}/blocks/dragon.materials.json'))['materials'], **small['materials']}

    def paint(name):          # as the small file says
        k = blocks[small['wears'][name]]; q = bpy.data.materials.new(name); q.use_nodes = True; t = q.node_tree; b = next(x for x in t.nodes if x.type == 'BSDF_PRINCIPLED'); link = t.links.new

        def picture(f, data):
            x = t.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(f'{tree}/{f}', check_existing=True); x.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
            return x.outputs
        a = picture(k['albedo'], False); link(a[0], b.inputs['Base Color']); n = t.nodes.new('ShaderNodeNormalMap'); link(picture(k['normal'], True)[0], n.inputs['Color']); link(n.outputs[0], b.inputs['Normal'])
        s = t.nodes.new('ShaderNodeSeparateColor'); link(picture(k['metallicRoughness'], True)[0], s.inputs[0]); link(s.outputs[1], b.inputs['Roughness']); link(s.outputs[2], b.inputs['Metallic'])
        if k.get('kind') == 'cutout': link(a['Alpha'], b.inputs['Alpha'])
        if 'emissive' in k:
            e = k['emissive']; c = e.get('color', '#ffffff'); x = t.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; i = [y for y in x.inputs if y.type == 'RGBA']
            link(picture(e['map'], False)[0], i[0]); i[1].default_value = (*((int(c[y:y + 2], 16) / 255) ** 2.2 for y in (1, 3, 5)), 1); link(next(y for y in x.outputs if y.type == 'RGBA'), b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = e['strength'] * (EYE if name == 'dragon_head' else STARS)
        return q

    m = Glb(f"{tree}/{small['models']['a']['gltf']}"); N = m.g['nodes']; J = m.g['skins'][0]['joints']; names = [N[j]['name'] for j in J]; up = {c: i for i, x in enumerate(N) for c in x.get('children', [])}; above = [J.index(up[j]) if up.get(j) in J else -1 for j in J]
    G = pose(tree, names, above); skin = (G @ m.arr(m.g['skins'][0]['inverseBindMatrices']).reshape(-1, 4, 4).swapaxes(1, 2))[:, :3]; turned = lambda q: np.stack([q[..., 0], -q[..., 2], q[..., 1]], -1); lit = {}
    for q in m.g['meshes'][0]['primitives']:
        n = m.g['materials'][q['material']]['name']; P, nn, uv, j, w = (m.arr(q['attributes'][k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0', 'JOINTS_0', 'WEIGHTS_0')); F = m.arr(q['indices']).astype('i4').reshape(-1, 3); A = np.einsum('nk,nkab->nab', w / w.sum(1, keepdims=True), skin[j.astype(int)])
        me = bpy.data.meshes.new(n); me.from_pydata(turned(np.einsum('nab,nb->na', A[:, :, :3], P) + A[:, :, 3]).tolist(), [], F.tolist()); me.uv_layers.new(name='uv').uv.foreach_set('vector', (uv * (1, -1) + (0, 1))[F.ravel()].astype('f4').ravel()); me.polygons.foreach_set('use_smooth', [True] * len(F))
        nn = np.einsum('nab,nb->na', A[:, :, :3], nn); me.normals_split_custom_set_from_vertices(turned(nn / np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)).tolist()); me.materials.append(paint(n)); o = bpy.data.objects.new(n, me); sc.collection.objects.link(o)
        k = WHOSE[n]; lit.setdefault(k, bpy.data.collections.new(k)).objects.link(o)

    D = np.array(FROM) / np.linalg.norm(FROM); R = np.cross((0, 0, 1), D); R /= np.linalg.norm(R); U = np.cross(D, R); at = turned(G[names.index(AT)][:3, 3]) + R * OFF[0] + U * OFF[1]
    for k, strong in STRONG.items():
        for n, ((d, r, u), e, c, a) in LIGHT.items():
            if not strong[n]: continue
            o = bpy.data.objects.new(f'{n}.{k}', bpy.data.lights.new(f'{n}.{k}', 'SUN')); o.data.energy, o.data.color, o.data.angle = e * strong[n], c, a; o.rotation_euler = Vector(D * d + R * r + U * u).to_track_quat('Z', 'Y').to_euler(); o.light_linking.receiver_collection = lit[k]; sc.collection.objects.link(o)
    w = bpy.data.worlds.new('studio'); sc.world = w; w.use_nodes = True; t = w.node_tree; bg = next(x for x in t.nodes if x.type == 'BACKGROUND'); bg.inputs[1].default_value = ROUND; tc, sp, mp, rp = (t.nodes.new('ShaderNode' + k) for k in ('TexCoord', 'SeparateXYZ', 'MapRange', 'ValToRGB')); mp.inputs[1].default_value = -1
    for a, b in ((tc.outputs['Generated'], sp.inputs[0]), (sp.outputs[2], mp.inputs[0]), (mp.outputs[0], rp.inputs[0]), (rp.outputs[0], bg.inputs[0])): t.links.new(a, b)
    e = rp.color_ramp.elements; e[0].position, e[1].position = 0, 1
    for x in (.46, .505, .56, .7): e.new(x)
    for x, g in zip(e, (.10, .30, .85, 1., .75, .55)): x.color = (g, g, g * 1.03, 1)          # what metal mirrors: dark below, bright all round
    cam = bpy.data.objects.new('camera', bpy.data.cameras.new('camera')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85; cam.data.clip_end = 2000; cam.location = Vector(at + D * WIDE * 85 / 36); cam.rotation_euler = Vector(D).to_track_quat('Z', 'Y').to_euler()
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)


def finish(path, out):
    """256 x 256, as for the horse: what runs out of the picture on the right or below fades over the last bit"""
    from PIL import Image
    a = np.asarray(Image.open(path).convert('RGBA')).astype(float).copy(); n = a.shape[0]; x = np.clip((n - 1 - np.arange(n)) / (.05 * n), 0, 1); x = x * x * (3 - 2 * x); A = a[..., 3] > 24; ys, xs = np.nonzero(A)
    if A[:3].any() or A[:, :3].any(): raise SystemExit('cut off above or on the left: move the window (OFF, WIDE)')
    a[..., 3] *= x[None, :] * x[:, None]; big = np.dstack([a[..., :3] * a[..., 3:] / 255, a[..., 3]]); s = np.dstack([np.asarray(Image.fromarray(big[..., i].astype('f4')).resize((256, 256), Image.LANCZOS)) for i in range(4)])
    Image.fromarray(np.dstack([np.clip(s[..., :3] * 255 / np.clip(s[..., 3:], 1e-3, 255), 0, 255), np.clip(s[..., 3], 0, 255)]).round().astype('u1'), 'RGBA').save(out, optimize=True)
    print(f'{out}: fills {100 * (np.ptp(xs) + 1) // n} % of the width, {100 * (np.ptp(ys) + 1) // n} % of the height')


def main():
    if '--' in sys.argv: return draw(*sys.argv[sys.argv.index('--') + 1:])
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter); a.add_argument('--from', dest='tree', default=ROOT); a.add_argument('--keep'); a = a.parse_args(); tree = os.path.abspath(a.tree)
    with tempfile.TemporaryDirectory() as d:
        path = os.path.abspath(a.keep) if a.keep else f'{d}/icon.png'; subprocess.run(['blender', '-b', '-noaudio', '--factory-startup', '--python-exit-code', '7', '-P', os.path.abspath(__file__), '--', tree, path], check=True); finish(path, f'{ROOT}/{OUT}')


if __name__ == '__main__': main()
