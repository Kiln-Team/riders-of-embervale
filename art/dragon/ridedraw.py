# SPDX-License-Identifier: MIT
"""draw.py's pictures on a graphics card without a screen: blender -b --python ridedraw.py -- <scene.npz> <folder of the levels> <textures> <out> [first] [last] [step]. The same scene, materials and light, drawn with Cycles; and the rider's figure and the land, where the scene has them. Env as draw.py; SAMPLES are rays a point."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
t = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'draw.py')).read()
a, b = t.index("for e in ('BLENDER_EEVEE'"), t.index("sc.view_settings.view_transform")
t = t[:a] + '''sc.render.engine = 'CYCLES'; ev = sc.cycles; pf = bpy.context.preferences.addons['cycles'].preferences; pf.compute_device_type = os.environ.get('CARD', 'OPTIX'); pf.get_devices(); [setattr(d, 'use', d.type == pf.compute_device_type) for d in pf.devices]; print('CARD', [d.name for d in pf.devices if d.use], flush=True)
ev.device = 'GPU'; ev.samples = int(os.environ.get('SAMPLES', 16)); ev.use_denoising = True; ev.denoiser = 'OPTIX'; ev.use_adaptive_sampling = False; ev.max_bounces = 3; ev.diffuse_bounces = 1; ev.glossy_bounces = 1; ev.transmission_bounces = 1; ev.transparent_max_bounces = 6; ev.caustics_reflective = ev.caustics_refractive = False; sc.render.use_persistent_data = True; sc.render.use_simplify = True; ev.texture_limit_render = os.environ.get('TEX', '2048'); sc.render.threads_mode = 'FIXED'; sc.render.threads = 2; sc.render.resolution_x, sc.render.resolution_y = w, h; im = sc.render.image_settings; im.file_format = 'JPEG'; im.quality = 92
''' + t[b:]
def swap(a, b):
    global t
    assert t.count(a) == 1, (t.count(a), a); t = t.replace(a, b)


# Whatever changes in a material or in the sky makes Cycles hand over the whole scene again, seconds for every picture. So the eye's height comes out of the line of sight itself, the sky keeps one height, and nothing is set that is as it was
swap("y, d, hc, H = xyz.outputs[2], cd.outputs['View Distance'], e.outputs[0], FOG['high']", "y, d, H = xyz.outputs[2], cd.outputs['View Distance'], FOG['high']; ic = N.new('ShaderNodeSeparateXYZ'); L.new(g.outputs['Incoming'], ic.inputs[0]); hc = m('ADD', y, m('MULTIPLY', ic.outputs[2], d))")
swap("[setattr(x.outputs[0], 'default_value', e.z) for x in EYE]; sun_at(i)", "sun_at(i)")
swap("for v in s.val: v.outputs[0].default_value = float(s.heat[i])", "for v in s.val:\n            if abs(v.outputs[0].default_value - float(s.heat[i])) > 1e-6: v.outputs[0].default_value = float(s.heat[i])")
swap("print('READY'", "[setattr(x.outputs[0], 'default_value', float(np.median(q['cam'][:, 1]))) for x in EYE]; wo.cycles.sampling_method = 'NONE'; print('READY'")
exec(compile(t, 'draw.py', 'exec'), globals())
