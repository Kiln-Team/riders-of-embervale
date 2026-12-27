"""The round portraits of the five liveries and the mod's icon: blender -b <level 0 blend> --python make_portraits.py -- <out dir> [samples] [key,...]
Renders <key>.big.png (512 px, the picture inside the ring) and mod.big.png; frame.py cuts and frames them.

A tamed horse without armour, in saddle and bridle: blender -b --factory-startup --python make_portraits.py -- <out dir> [samples] bay-bare,black-bare,grey-bare,chestnut-bare,cream-bare
It takes its body from models/tack.glb and its coat from what that wears in the game ("tack:" in mats.py). WH_PORTRAITS_GPU=1 draws on the graphics card."""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '..', '..'); sys.path.insert(0, os.path.join(HERE, '..', 'model'))
import liveries
import mats

a = sys.argv[sys.argv.index('--') + 1:]; OUT = a[0]; SPP = int(a[1]) if len(a) > 1 else 64; KEYS = a[2].split(',') if len(a) > 2 else ['mod'] + list(liveries.LIVERIES)
sc = bpy.context.scene
if any(k.endswith('-bare') for k in KEYS):
    assert all(k.endswith('-bare') for k in KEYS), 'one body at a time'
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, 'models', 'tack.glb')); rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
else:
    rig = bpy.data.objects['WH_Rig']
rig.data.pose_position = 'REST'
w = bpy.data.worlds.new('P'); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == 'BACKGROUND'); tc = nt.nodes.new('ShaderNodeTexCoord'); sp = nt.nodes.new('ShaderNodeSeparateXYZ'); mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value = -1; rp = nt.nodes.new('ShaderNodeValToRGB'); el = rp.color_ramp.elements
el[0].color = (.03, .026, .022, 1); el[1].color = (.22, .30, .48, 1)
for p, c in ((.44, (.06, .05, .045, 1)), (.53, (.28, .25, .22, 1)), (.66, (.95, .92, .86, 1)), (.80, (.30, .36, .48, 1))):
    el.new(p).color = c
nt.links.new(tc.outputs['Generated'], sp.inputs[0]); nt.links.new(sp.outputs[2], mr.inputs[0]); nt.links.new(mr.outputs[0], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = .6


def area(loc, to, en, size, col):
    l = bpy.data.lights.new('P', 'AREA'); l.energy = en; l.size = size; l.color = col; o = bpy.data.objects.new('P', l); o.location = loc; o.rotation_euler = (Vector(to) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)


H = (0, -1.65, 2.35); area((3.4, -4.4, 4.6), H, 330, 1.4, (1, .93, .83)); area((-3.0, -4.0, 1.8), H, 45, 2.5, (.72, .84, 1)); area((-1.6, 1.6, 4.4), H, 300, 1.0, (1, .92, .80)); area((3.4, .6, 2.6), H, 90, 1.0, (.80, .88, 1))
cam = bpy.data.objects.new('P_cam', bpy.data.cameras.new('P_cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85
sc.render.engine = 'CYCLES'; sc.cycles.samples = SPP; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'; sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = 512; sc.view_settings.view_transform = 'AgX'; sc.render.image_settings.color_mode = 'RGBA'
try:
    sc.view_settings.look = 'AgX - Medium High Contrast'
except TypeError:
    pass
if os.environ.get('WH_PORTRAITS_GPU'):
    p = bpy.context.preferences.addons['cycles'].preferences; CARD = 'METAL' if sys.platform == 'darwin' else 'OPTIX'; p.compute_device_type = CARD; p.get_devices(); sc.cycles.device = 'GPU'
    for q in p.devices:
        q.use = q.type == CARD
for k in KEYS:
    mats.apply('bay' if k == 'mod' else f"tack:{k.removesuffix('-bare')}" if k.endswith('-bare') else k, os.path.join(ROOT, 'models', 'textures'))
    d, r, t = ((.80, -.72, .10), 5.0, (0, -1.63, 2.36)); d = Vector(d).normalized(); cam.location = Vector(t) + d * r; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.sensor_width = 36; cam.data.lens = 146
    sc.view_settings.exposure = {'black': .55, 'cream': -.1}.get(k.removesuffix('-bare'), .2); sc.render.filepath = os.path.join(os.path.abspath(OUT), f'{k}.big.png'); bpy.ops.render.render(write_still=True)
