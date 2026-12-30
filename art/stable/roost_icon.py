# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -P roost_icon.py -- <folder> <out folder> <the dragon asleep, a model in that folder>: the Dragon Roost's item picture, the dragon on her bed. For the picture alone the ring is drawn closer around her, and light from behind parts her from a dark slot. Then icon.sh."""
import math
import os
import sys
import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import look

NEAR = np.array([.66, .87, 1.])
VIEWS = {'a': ((6.6, -11.8, 7.0), (.6, -.4, .4), 80)}


def closer(o):
    """The stones and bones keep their size and move in; the ground shrinks."""
    me = o.data; V = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', V); V = V.reshape(-1, 3); _, same = np.unique(V.round(4), axis=0, return_inverse=True); same = same.ravel(); up = np.arange(same.max() + 1); F = np.zeros(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', F); T = same[F].reshape(-1, 3)
    while True:          # every corner takes the lowest number of what it hangs together with
        low = up[T].min(1); new = up.copy(); np.minimum.at(new, T.ravel(), np.repeat(low, 3)); new = new[new]
        if (new == up).all(): break
        up = new
    lab = up[same]; stone = np.zeros(len(V), bool); mat = np.zeros(len(me.polygons), np.int32); me.polygons.foreach_get('material_index', mat); names = [m.name for m in me.materials]; mine = np.array(['dragon_roost' in n for n in names])[mat]; stone[F.reshape(-1, 3)[mine].ravel()] = True
    n = np.bincount(lab, minlength=len(up)); mid = np.stack([np.bincount(lab, V[:, k], len(up)) for k in range(3)], 1) / np.maximum(n, 1)[:, None]; go = np.where(stone[:, None], mid[lab], V) * (np.where(stone[:, None], NEAR, NEAR * [1, .86, 1]) - 1); m_ = mid[lab]; gone = stone & (m_[:, 1] < -4.4) & ((np.abs(m_[:, 0]) < 6.6) | (m_[:, 1] < -8)) & (m_[:, 2] < .6); V = V + go; V[gone, 2] -= 50; V[~stone, 2] = np.maximum(V[~stone, 2], -.03); me.vertices.foreach_set('co', V.ravel()); me.update()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.preferences.addon_enable(module='io_scene_gltf2'); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'METAL'
    sc.cycles.device = 'GPU'; sc.cycles.samples = 96; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 64; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = .25; sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = 1100; os.makedirs(look.OUT, exist_ok=True)
    w = bpy.data.worlds.new('sky'); sc.world = w; w.use_nodes = True; b = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); b.inputs[0].default_value = (.62, .68, .80, 1); b.inputs[1].default_value = .7
    for name, energy, colour, turn in (('sun', 3.6, (1, .88, .72), (50, 0, 32)), ('behind', 2.0, (.80, .90, 1), (-62, 0, -28)), ('behind 2', 1.5, (1, .80, .60), (-58, 0, 40))): s = bpy.data.objects.new(name, bpy.data.lights.new(name, 'SUN')); s.data.energy, s.data.color, s.data.angle = energy, colour, .05; s.rotation_euler = [math.radians(a) for a in turn]; sc.collection.objects.link(s)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    for o in look.load('dragon_roost'):
        if o.type == 'MESH': o.data.transform(o.matrix_world); o.matrix_world.identity(); closer(o)
    look.load(look.NAMES[0])
    l = bpy.data.objects.new('on her head', bpy.data.lights.new('on her head', 'SPOT')); l.data.energy = 9000; l.data.color = (1, .86, .68); l.data.spot_size = math.radians(30); l.data.spot_blend = .8; l.data.shadow_soft_size = .8; l.location = (5, -15, 8); l.rotation_euler = (Vector((1.2, -5.6, 1.1)) - l.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(l)
    for x, y in ((5.2, -4.7), (4.8, -6.5), (-5.4, -6.4)): e = bpy.data.objects.new('ember', bpy.data.lights.new('ember', 'POINT')); e.data.energy = 85; e.data.color = (1, .27, .05); e.data.shadow_soft_size = .25; e.location = (x, y, .75); sc.collection.objects.link(e)
    for m in bpy.data.materials:          # darker earth, so that she stands out; brighter embers
        if not m.name.startswith('game '): continue
        t = m.node_tree; b = next((n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if 'scorch' in m.name: f = b.inputs['Base Color'].links[0].from_socket; g = t.nodes.new('ShaderNodeHueSaturation'); g.inputs['Value'].default_value = .42; t.links.new(f, g.inputs['Color']); t.links.new(g.outputs[0], b.inputs['Base Color'])
        if m.name.endswith('dragon_roost'): b.inputs['Emission Strength'].default_value = 6.
    for v, (at, to, lens) in VIEWS.items(): cam.location = Vector(at); cam.data.angle = math.radians(lens); cam.rotation_euler = (Vector(to) - cam.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{look.OUT}/roost-icon-{v}.png'; bpy.ops.render.render(write_still=True)


if __name__ == '__main__': main()
