# SPDX-License-Identifier: MIT
"""blender -b --python see.py -- <out.jpg> <view> <model.glb[@clips.glb/clip:second]> ... : the finished models of the net in their own pictures, bent by their joints as the game bends them. TEX: where her pictures are."""
import math
import os
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import her
A = np.asarray; ROOT = HERE + '/../..'; TEX = os.environ.get('TEX', ROOT + '/models/textures/dragon/half'); W = sys.argv[sys.argv.index('--') + 1:]; OUT, VIEW, WHAT = W[0], W[1], W[2:]; SIZE = [int(x) for x in os.environ.get('SIZE', '1600 900').split()]
VIEWS = {'rag': ((12.0, 1.75, 7.6), (8.6, .1, 3.9), 46), 'rag2': ((-13.0, 1.75, 3.0), (-9.4, .1, -.2), 46), 'tip': ((11.5, 2.6, 7.5), (6.2, 2.6, 2.5), 44), 'rags': ((19, 1.75, 23), (3, 2.4, 11), 58), 'above': ((9, 15, 14), (0, 1.0, 0), 62), 'archer': ((-20, 1.75, 22), (0, 3.4, 6.5), 36), 'side': ((27, 3.2, 7), (0, 3.6, 6.6), 40), 'near': ((10.5, 4.2, 17.5), (0, 2.6, 7.2), 52), 'nearleft': ((-10.5, 4.2, 15.5), (0, 2.6, 7.2), 52), 'back': ((7, 5, -7), (0, 2.5, 7), 50), 'hem': ((6.6, 1.7, 13.4), (3.2, 2.0, 9.4), 46), 'bar': ((9.6, 1.6, 7.6), (6.8, .8, 5.2), 44), 'neck': ((2.6, 7.4, 15.5), (0, 3.8, 10.8), 44), 'rump': ((3.5, 4.8, -1.5), (0, 1.9, 4.6), 50), 'posts': ((-13, 2.2, 15), (0, 5, 1), 46), 'post': ((13, 6.5, 6), (6.4, 6.8, 0), 40), 'top': ((.01, 26, 5), (0, 0, 6.5), 48)}
up = lambda V: np.stack([V[..., 0], -V[..., 2], V[..., 1]], -1); bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene; LOOKS = {}


def look(name):
    if name in LOOKS: return LOOKS[name]
    m = LOOKS[name] = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); two = '_b_' in name; part = name.split('_')[-1]; ours = name.startswith('trap'); path = lambda k: f'{ROOT}/models/textures/trap/{name}_{k}.png' if ours else f'{TEX}/{part}_{k}{"2" if two and k == "albedo" and part != "horn" else ""}.png'
    def pic(k, data=True):
        if not os.path.exists(path(k)): return None
        n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(path(k)); n.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; return n
    a, o, n = pic('albedo', False), pic('orm'), pic('normal')
    if a: t.links.new(a.outputs[0], b.inputs['Base Color']); name in ('trap_mesh',) and t.links.new(a.outputs[1], b.inputs['Alpha'])
    if o: s = t.nodes.new('ShaderNodeSeparateColor'); t.links.new(o.outputs[0], s.inputs[0]); t.links.new(s.outputs[1], b.inputs['Roughness']); t.links.new(s.outputs[2], b.inputs['Metallic'])
    if n: q = t.nodes.new('ShaderNodeNormalMap'); t.links.new(n.outputs[0], q.inputs['Color']); t.links.new(q.outputs[0], b.inputs['Normal'])
    return m


def put(what):
    path, _, how = what.partition('@'); g = her.Glb(path); H = her.Her(path, 0.) if g.j.get('skins') else None; V = None
    if H:
        if how: clips, clip = how.rsplit('/', 1); clip, t = clip.split(':'); M = H.bones(her.Clips(H, [clips]).at(clip, float(t)))
        else: M = H.bones(H.rest)
        V = H.skin(M)
    c = 0
    for m in g.j['meshes']:
        for p in m['primitives']:
            at = p['attributes']; n = g.j['accessors'][at['POSITION']]['count']; X = V[c:c + n] if H else g.read(at['POSITION']).astype(float); c += n; F = g.read(p['indices']).reshape(-1, 3).astype(np.int32); uv = g.read(at['TEXCOORD_0']).astype(float); me = bpy.data.meshes.new('x'); me.vertices.add(n); me.vertices.foreach_set('co', up(X + ([0, 0, 9.9] if H and 'post' not in path else [0, 0, 0])).astype(np.float32).ravel()); me.loops.add(F.size); me.loops.foreach_set('vertex_index', F.ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, F.size, 3, dtype=np.int32)); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); u = me.uv_layers.new(); u.data.foreach_set('uv', np.stack([uv[:, 0], 1 - uv[:, 1]], 1)[F.ravel()].astype(np.float32).ravel()); me.update(calc_edges=True); me.materials.append(look(g.j['materials'][p['material']]['name'])); o = bpy.data.objects.new('x', me); S.collection.objects.link(o)
            if 'post' in path: o.location = Vector((6.375 if 'post_a' in path else -6.375, 0, 0)) 


for w in WHAT: put(w)
me = bpy.data.meshes.new('g'); me.from_pydata([(-90, -90, 0), (90, -90, 0), (90, 90, 0), (-90, 90, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.materials.new('g'); g.use_nodes = True; q = next(n for n in g.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); q.inputs['Base Color'].default_value = (.12, .125, .07, 1); q.inputs['Roughness'].default_value = 1; me.materials.append(g); S.collection.objects.link(bpy.data.objects.new('g', me))
eye, to, deg = VIEWS[VIEW]; cam = bpy.data.objects.new('eye', bpy.data.cameras.new('eye')); S.collection.objects.link(cam); S.camera = cam; e, l = Vector(up(A(eye, float))), Vector(up(A(to, float))); cam.location = e; cam.rotation_euler = (l - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.angle = math.radians(deg) * 1.3; cam.data.clip_end = 400
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); S.collection.objects.link(sun); sun.data.energy = 4.2; sun.data.angle = .02; sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(-38)); w = bpy.data.worlds.new('w'); S.world = w; w.use_nodes = True; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.50, .60, .72, 1)
S.render.resolution_x, S.render.resolution_y = SIZE; S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 92
for x in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
    try: S.render.engine = x; break
    except TypeError: pass
S.eevee.taa_render_samples = 32; S.view_settings.view_transform = 'AgX'; S.render.filepath = OUT; bpy.ops.render.render(write_still=True); print('DRAWN', OUT)
