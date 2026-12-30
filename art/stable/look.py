# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -P look.py -- <folder made by make.py> <out folder> <piece> <view ...>: what the game gets, drawn with its own pictures. Views: near, side, top, eye, man, guest, keeper (from a player's eyes, 1.7 m up), far (its simpler ones side by side), icon (alone, on nothing). + between pieces draws several beside each other."""
import math
import os
import sys
import bpy
from mathutils import Vector

DIR, OUT, NAMES, *WANT = sys.argv[sys.argv.index('--') + 1:]; NAMES = NAMES.split('+')
VIEWS = {'near': ((1.9, -2.6, 1.55), 36), 'side': ((0, -4.6, 1.1), 30), 'top': ((.7, -1.5, 3.4), 40), 'eye': ((2.6, -3.9, 1.7), 34), 'back': ((-2.4, 2.9, 1.5), 34), 'close': ((-1.15, -1.25, 1.15), 40), 'far': ((0, -9, 2.6), 40), 'icon': ((3.0, -5.2, 3.1), 25), 'icon_low': ((2.0, -5.6, 1.9), 25), 'in': ((.9, -4.4, 1.7), 60), 'up': ((-.8, -2.0, 1.5), 75), 'eaves': ((3.9, -4.6, 3.3), 34), 'high': ((2.0, -5.4, 4.6), 30), 'man': ((1.9, -2.7, 1.7), 48), 'slit': ((1.0, -1.35, .52), 34), 'man2': ((-2.7, 2.9, 1.7), 60), 'guest': ((3.6, -7.0, 1.7), 56), 'guest2': ((-6.4, 3.4, 1.7), 60), 'keeper': ((8.5, -15.5, 1.7), 62), 'keeper2': ((-15.5, -7.5, 1.7), 62), 'fire': ((-5.6, -5.4, 1.5), 42), 'skull': ((5.7, -9.6, 1.5), 36)}
AT = {'slit': (.35, 0, .58), 'man': (0, 0, .55), 'man2': (0, -.5, .95), 'guest': (0, -.3, 2.1), 'guest2': (0, 0, 2.1), 'keeper': (-.6, 0, 1.6), 'keeper2': (0, 0, 1.7), 'in': (0, 1.2, 1.4), 'up': (.6, 1.0, 3.9), 'eaves': (1.9, -2.2, 3.3), 'fire': (-8.3, -4.6, .6), 'skull': (7.9, -6.3, .4)}


def material(name):
    m = bpy.data.materials.get('game ' + name)
    if m: return m
    m = bpy.data.materials.new('game ' + name); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED')
    def pic(what, data=True):
        p = f'{DIR}/textures/{name}_{what}.png'
        if not os.path.exists(p): return None
        n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(p); n.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; return n
    a, o, n = pic('albedo', False), pic('orm'), pic('normal')
    if a:
        t.links.new(a.outputs[0], b.inputs['Base Color'])
        if a.image.channels == 4 and name.endswith(('tufts', 'marks', 'Hair', 'TuftF', 'TuftR', 'wing')): c = t.nodes.new('ShaderNodeMath'); c.operation = 'GREATER_THAN'; c.inputs[1].default_value = .5; t.links.new(a.outputs[1], c.inputs[0]); t.links.new(c.outputs[0], b.inputs['Alpha'])
    if o: q = t.nodes.new('ShaderNodeSeparateColor'); t.links.new(o.outputs[0], q.inputs[0]); t.links.new(q.outputs[1], b.inputs['Roughness']); t.links.new(q.outputs[2], b.inputs['Metallic'])
    else: b.inputs['Roughness'].default_value = .8
    g = pic('glow', False)
    if g: t.links.new(g.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 4.
    if n: q = t.nodes.new('ShaderNodeNormalMap'); t.links.new(n.outputs[0], q.inputs[1]); t.links.new(q.outputs[0], b.inputs['Normal'])
    return m


def load(name, at=(0, 0, 0)):
    was = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f'{DIR}/models/{name}.glb'); new = [o for o in bpy.data.objects if o not in was]
    for o in new:
        o.location = Vector(at) + o.location
        if o.type == 'MESH':
            for s in o.material_slots: s.material = material(s.material.name.split('.')[0])
    return new


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.preferences.addon_enable(module='io_scene_gltf2'); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'METAL'
    sc.cycles.device = 'GPU'; sc.cycles.samples = 96; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 64; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; os.makedirs(OUT, exist_ok=True)
    w = bpy.data.worlds.new('sky'); sc.world = w; w.use_nodes = True; b = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); tc, gr = w.node_tree.nodes.new('ShaderNodeTexCoord'), w.node_tree.nodes.new('ShaderNodeValToRGB'); sp = w.node_tree.nodes.new('ShaderNodeSeparateXYZ'); w.node_tree.links.new(tc.outputs['Generated'], sp.inputs[0]); w.node_tree.links.new(sp.outputs[2], gr.inputs[0]); w.node_tree.links.new(gr.outputs[0], b.inputs[0])
    e = gr.color_ramp.elements; e[0].position, e[0].color, e[1].position, e[1].color = 0., (.62, .60, .55, 1), .6, (.20, .36, .62, 1); b.inputs[1].default_value = .9
    s = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); s.data.energy = 3.6; s.data.angle = .03; s.data.color = (1, .90, .76); s.rotation_euler = (math.radians(48), 0, math.radians(38)); sc.collection.objects.link(s); cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    bpy.ops.mesh.primitive_plane_add(size=60); floor = bpy.context.object; g = bpy.data.materials.new('floor'); g.use_nodes = True; t = g.node_tree; bs = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); no, ra = t.nodes.new('ShaderNodeTexNoise'), t.nodes.new('ShaderNodeValToRGB'); no.inputs['Scale'].default_value = 40; no.inputs['Detail'].default_value = 8; t.links.new(no.outputs[0], ra.inputs[0]); t.links.new(ra.outputs[0], bs.inputs['Base Color']); ra.color_ramp.elements[0].color, ra.color_ramp.elements[1].color = (.055, .042, .028, 1), (.16, .125, .082, 1); bs.inputs['Roughness'].default_value = .95; floor.data.materials.append(g)
    x = 0.; shown = []
    for n in NAMES:          # name@x,y stands at a place of its own
        n, _, at = n.partition('@'); shown.append(load(n, (*map(float, at.split(',')), 0) if at else (x, 0, 0))); x += 0 if at else 3.6
    mid = Vector(((x - 3.6) / 2, 0, .38)); pts = [o.matrix_world @ Vector(c) for g_ in shown for o in g_ if o.type == 'MESH' for c in o.bound_box]; bpy.context.view_layer.update(); pts = [o.matrix_world @ Vector(c) for g_ in shown for o in g_ if o.type == 'MESH' for c in o.bound_box]; top = max(p.z for p in pts); mid.z = max(.38, top / 2) if top > 1.5 else .38; size = max((max(p[i] for p in pts) - min(p[i] for p in pts)) for i in range(3)) / 2.3
    for v in WANT:
        at, lens = VIEWS[v]; sc.render.resolution_x, sc.render.resolution_y = (512, 512) if v[:4] == 'icon' else (1400, 900); sc.render.film_transparent = v[:4] == 'icon'; floor.hide_render = v[:4] == 'icon'; extra = []
        if v == 'far':
            for k in (1, 2, 3): extra += load(f'{NAMES[0]}_lod{k}', (k * 2.7 * size, 0, 0))
            mid_ = Vector((4.05 * size, 0, mid.z)); cam.location = mid_ + Vector((0, -9.5 * size, 2.4 * size))
        else: k = 1 if v == 'close' else size; mid_ = mid if v != 'close' else Vector((-.72, -.15, .52)); cam.location = mid_ + Vector(at) * k - Vector((0, 0, mid.z if v[:4] != 'icon' else 0))
        if v in AT: mid_ = Vector(AT[v]); cam.location = Vector(at)
        cam.data.angle = math.radians(lens * (1.25 if v == 'far' else 1.45 if v[:4] == 'icon' and top > 1.5 else 1)); cam.rotation_euler = (mid_ - cam.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{OUT}/{"+".join(NAMES).replace("@", "")}-{v}.png'; bpy.ops.render.render(write_still=True); [bpy.data.objects.remove(o) for o in extra]


if __name__ == '__main__': main()
