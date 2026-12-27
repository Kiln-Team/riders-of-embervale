# SPDX-License-Identifier: MIT
"""Clay pictures of built scenes (build.py), inside Blender on the Mac:

  blender -b --factory-startup --python-exit-code 1 --python draw.py -- <shots.json> <folder of scenes> <folder of pictures> <folder with horse and rider .npy>

A shot: {"name", "scene", "eye", "look", "width" (metres across the picture at `look`), "size" [w, h], "horse": [x, y, z] or null}. Cycles on the graphics chip."""
import json
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

shots, scenes, out, ref = sys.argv[sys.argv.index('--') + 1:]
shots = json.load(open(shots))
PAINT = any(s.get('coat') for s in shots)
COL = dict(skin=((.45, .435, .405), .82), fur=((.45, .435, .405), .82), clay=((.45, .435, .405), .82), earbowl=((.33, .315, .29), .82), eye=((.085, .060, .035), .06), pupil=((.004, .003, .002), .05), tongue=((.30, .19, .18), .45), pad=((.085, .068, .062), .6), tooth=((.66, .62, .52), .3), nose=((.015, .012, .011), .5), claw=((.06, .05, .045), .45), whisker=((.16, .145, .13), .5), iris=((.30, .125, .014), .35), spark=((1, 1, 1), .5), limbal=((.055, .022, .004), .35), liner=((.010, .007, .006), .38), lowliner=((.010, .007, .006), .38), gum=((.16, .055, .055), .35), hair=((.52, .50, .465), .55), lid=((.45, .435, .405), .82), foxskin=((.30, .29, .27), .50), leoiris=((.36, .34, .11), .35), saddle=((.17, .085, .04), .55),
           rider=((.07, .15, .30), .7), horse=((.20, .125, .075), .75), horserider=((.07, .15, .30), .7), ground=((.42, .41, .38), .95), studio=((.205, .215, .21), 1.0))
Z = lambda p: np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1)                                      # ours: y up, nose +z; Blender: z up

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
prefs = bpy.context.preferences.addons['cycles'].preferences
for kind in ('METAL', 'OPTIX', 'CUDA'):          # the graphics chip, whichever there is
    try:
        prefs.compute_device_type = kind
    except TypeError:
        continue
    prefs.get_devices()
    if any(d.type == kind for d in prefs.devices):
        break
for d in prefs.devices:
    d.use = d.type == kind
print('draws on', [d.name for d in prefs.devices if d.use])
sc.cycles.device = 'GPU'
sc.cycles.samples = SAMPLES = int(os.environ.get('SAMPLES', 96))
sc.cycles.transparent_max_bounces = 64
sc.cycles.max_bounces, sc.cycles.transmission_bounces, sc.cycles.glossy_bounces, sc.cycles.diffuse_bounces = 14, 12, 10, 5
sc.cycles.use_adaptive_sampling = True
sc.cycles.use_denoising = True
sc.view_settings.view_transform = 'AgX'
sc.view_settings.look = 'AgX - Medium High Contrast'
sc.render.image_settings.file_format = 'JPEG'
sc.render.image_settings.quality = 93


if os.environ.get('DIAG'):
    COL.update(earbowl=((.5, .05, .04), .8), fur=((.04, .12, .5), .8), pupil=((.02, .4, .05), .5))

def material(name):
    colour, rough = COL.get(name, ((.5, .5, .5), .8))
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*colour, 1)
    b.inputs['Roughness'].default_value = rough
    if name in ('eye', 'iris', 'limbal', 'pupil', 'leoiris'):          # wet
        b.inputs['Coat Weight'].default_value = float(os.environ.get('WET', .16))          # a whole grey sky on it makes the eye blind; the spark is the light it catches
        b.inputs['Coat Roughness'].default_value = .015
    if name in ('iris', 'foxskin', 'earskin') and not os.environ.get('FLAT'):          # painted corner by corner (iris_colour)
        a = m.node_tree.nodes.new('ShaderNodeAttribute')
        a.attribute_name = 'tint'
        m.node_tree.links.new(a.outputs['Color'], b.inputs['Base Color'])
    if name == 'spark':
        b.inputs['Emission Color'].default_value, b.inputs['Emission Strength'].default_value = (1, 1, 1, 1), 1.6
    if name == 'hair' and os.environ.get('SOFT', '1') == '1':          # light goes through a hair and from hair to hair: that is what makes fur soft
        N, Lk = m.node_tree.nodes, m.node_tree.links
        g = N.new('ShaderNodeBsdfHairPrincipled')
        g.model, g.parametrization = 'CHIANG', 'COLOR'
        g.inputs['Color'].default_value = (.25, .239, .221, 1)
        g.inputs['Roughness'].default_value, g.inputs['Radial Roughness'].default_value = .42, .62
        g.inputs['Random Roughness'].default_value = .25
        if PAINT:          # every strand has its colours, from root to tip
            a = N.new('ShaderNodeAttribute')
            a.attribute_name = 'tint'
            Lk.new(a.outputs['Color'], g.inputs['Color'])
        Lk.new(g.outputs[0], next(n for n in N if n.type == 'OUTPUT_MATERIAL').inputs['Surface'])
    elif name == 'hair':
        b.inputs['Specular IOR Level'].default_value = .2
    return m


def strands(X, r, C=None):
    """Real hair curves: X [hair, 5, 3] in our space, r [hair, 5] the radius at every point."""
    n, k = r.shape
    h = bpy.data.hair_curves.new('hair')
    h.add_curves([k] * n)
    a = h.attributes.get('radius') or h.attributes.new('radius', 'FLOAT', 'POINT')
    a.data.foreach_set('value', r.astype('f4').ravel())
    h.position_data.foreach_set('vector', Z(X).astype('f4').ravel())
    if C is not None:
        a = h.attributes.new('tint', 'FLOAT_COLOR', 'POINT')
        a.data.foreach_set('color', np.concatenate([C, np.ones((*C.shape[:2], 1), 'f4')], -1).astype('f4').ravel())
    h.materials.append(MATS.setdefault('hair', material('hair')))
    ob = bpy.data.objects.new('hair', h)
    sc.collection.objects.link(ob)
    return ob


def ground():
    """Squares of a metre, hardly different, so that sizes and footing read."""
    m = material('ground')
    N, L = m.node_tree.nodes, m.node_tree.links
    b = next(n for n in N if n.type == 'BSDF_PRINCIPLED')
    g, c = N.new('ShaderNodeNewGeometry'), N.new('ShaderNodeTexChecker')
    L.new(g.outputs['Position'], c.inputs['Vector'])
    c.inputs['Scale'].default_value = 1.0
    c.inputs['Color1'].default_value, c.inputs['Color2'].default_value = (.43, .42, .39, 1), (.385, .375, .35, 1)
    L.new(c.outputs[0], b.inputs['Base Color'])
    return m


MATS = {}
MATS['ground'] = ground()


def mesh(name, P, F, mat, smooth=True):
    P, F = Z(np.asarray(P, float)), np.asarray(F)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(P))
    me.vertices.foreach_set('co', P.astype('f4').ravel())
    n = F.shape[1]
    me.loops.add(F.size)
    me.loops.foreach_set('vertex_index', F.astype('i4').ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set('loop_start', np.arange(0, F.size, n, dtype='i4'))
    me.polygons.foreach_set('use_smooth', np.full(len(F), smooth))
    me.materials.append(mat)
    me.update(calc_edges=True)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


def painted(ob, z, k, dye={}):
    """A part with pictures, as the game draws it: k.UV, k.tex (colour and holes), k.nrm, k.N (where the light should think the surface looks). HASH=1: one frame of the game's dithered holes, not smoothed over time."""
    me = ob.data
    uv = me.uv_layers.new(name='UVMap')
    uv.data.foreach_set('uv', z[k + '.UV'].astype('f4').ravel())
    if k + '.N' in z.files:
        me.normals_split_custom_set_from_vertices(Z(z[k + '.N']).tolist())
    m = bpy.data.materials.new(k)
    m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    b = next(n for n in N if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Roughness'].default_value, b.inputs['Specular IOR Level'].default_value = .78, .25

    def picture(tag, data):
        a = dye[f'{k}.{tag}'] if f'{k}.{tag}' in dye else dye['cards.tex'] if (k, tag) == ('cards2', 'tex') and 'cards.tex' in dye else z[f'{k}.{tag}']          # both groups of strips share one picture
        a = a.astype('f4')
        a = np.concatenate([a, np.ones((*a.shape[:2], 1), 'f4')], -1) if a.shape[2] == 3 else a
        im = bpy.data.images.new(f'{k}.{tag}', a.shape[1], a.shape[0], alpha=True, float_buffer=True)
        im.alpha_mode = 'CHANNEL_PACKED'
        im.colorspace_settings.name = 'Non-Color'          # written as light, not as a photograph
        im.pixels.foreach_set(a.astype('f4').ravel())
        im.update()
        t = N.new('ShaderNodeTexImage')
        t.image = im
        return t
    t, q = picture('tex', False), picture('nrm', True)
    L.new(t.outputs['Color'], b.inputs['Base Color'])
    nm = N.new('ShaderNodeNormalMap')
    L.new(q.outputs['Color'], nm.inputs['Color'])
    L.new(nm.outputs[0], b.inputs['Normal'])
    nm.inputs['Strength'].default_value = float(os.environ.get('NMAP', 1)) if k.startswith('cards') else 1
    if k.startswith('cards'):
        hole = t.outputs['Alpha']
        if os.environ.get('HASH'):
            g, v, w, c = N.new('ShaderNodeNewGeometry'), N.new('ShaderNodeVectorMath'), N.new('ShaderNodeTexWhiteNoise'), N.new('ShaderNodeMath')
            v.operation, v.inputs[1].default_value, c.operation = 'SNAP', (.002, .002, .002), 'GREATER_THAN'
            L.new(g.outputs['Position'], v.inputs[0]), L.new(v.outputs[0], w.inputs['Vector']), L.new(hole, c.inputs[0]), L.new(w.outputs['Value'], c.inputs[1])
            hole = c.outputs[0]
        lp, add, mul, thin = (N.new(t_) for t_ in ('ShaderNodeLightPath', 'ShaderNodeMath', 'ShaderNodeMath', 'ShaderNodeMath'))          # hair lets light through: a strip throws only THROUGH of its shade
        add.operation, mul.operation, thin.operation = 'MAXIMUM', 'MULTIPLY_ADD', 'MULTIPLY'
        L.new(lp.outputs['Is Shadow Ray'], add.inputs[0]), L.new(lp.outputs['Is Diffuse Ray'], add.inputs[1]), L.new(add.outputs[0], mul.inputs[0])
        mul.inputs[1].default_value, mul.inputs[2].default_value = float(os.environ.get('SHADE', .40)) - 1, 1
        L.new(hole, thin.inputs[0]), L.new(mul.outputs[0], thin.inputs[1]), L.new(thin.outputs[0], b.inputs['Alpha'])
        b.inputs['Alpha'].default_value = 1
        L.remove(next(l for l in L if l.to_socket == b.inputs['Alpha']))
        th, cl, m1, m2 = N.new('ShaderNodeBsdfTranslucent'), N.new('ShaderNodeBsdfTransparent'), N.new('ShaderNodeMixShader'), N.new('ShaderNodeMixShader')          # and shines when it is lit from behind, as the game's foliage does
        L.new(t.outputs['Color'], th.inputs['Color']), L.new(nm.outputs[0], th.inputs['Normal'])
        m1.inputs[0].default_value = float(os.environ.get('SHINE', .28))
        L.new(b.outputs[0], m1.inputs[1]), L.new(th.outputs[0], m1.inputs[2])
        L.new(thin.outputs[0], m2.inputs[0]), L.new(cl.outputs[0], m2.inputs[1]), L.new(m1.outputs[0], m2.inputs[2])
        L.new(m2.outputs[0], next(n for n in N if n.type == 'OUTPUT_MATERIAL').inputs['Surface'])
    me.materials.clear()
    me.materials.append(m)


def iris_colour(ob, P, gain=1):
    """Warm brown: lighter round the pupil and below, fine rays, a dark rim. P in our space, both eyes."""
    P = np.asarray(P, float)
    C = np.ones((len(P), 4), 'f4')
    across = np.linalg.svd(P - P.mean(0), full_matrices=False)[2][0]          # from eye to eye, however the head is turned
    for s in (1, -1):
        k = (P - P.mean(0)) @ across * s > 0
        d = P[k] - P[k].mean(0)
        r = np.linalg.norm(d, axis=1)
        r /= r.max()
        a = np.arctan2(d[:, 1], np.hypot(d[:, 0], d[:, 2]) * np.sign(d[:, 0]))
        step = lambda x, lo, hi: np.clip((x - lo) / (hi - lo), 0, 1)          # noqa: E731
        c = np.array([.262, .104, .020]) + (np.array([.105, .038, .009]) - np.array([.262, .104, .020])) * step(r, .42, .85)[:, None]
        c = c * (.86 + .16 * np.sin(a * 31 + 2 * np.sin(a * 7)) * step(r, .3, .6))[:, None] * (1 + .45 * step(-d[:, 1] / np.abs(d[:, 1]).max(), 0, 1))[:, None]
        C[k, :3] = c * gain * (1 - .88 * step(r, .80, .93))[:, None]
    at = ob.data.attributes.new('tint', 'FLOAT_COLOR', 'POINT')
    at.data.foreach_set('color', C.ravel())


wo = bpy.data.worlds.new('w')
sc.world = wo
wo.use_nodes = True
bg = next(n for n in wo.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[0].default_value, bg.inputs[1].default_value = (.66, .72, .80, 1), .85
for name, direction, energy, colour, angle in (('sun', (.62, .66, .42), 2.9, (1, .94, .86), 6.0), ('fill', (-.55, .35, .76), .8, (.82, .88, 1.0), 40.0)):
    su = bpy.data.lights.new(name, 'SUN')
    su.energy, su.angle, su.color = energy, math.radians(angle), colour
    so = bpy.data.objects.new(name, su)
    so.rotation_euler = Vector(Z(np.array(direction, float)).tolist()).to_track_quat('Z', 'Y').to_euler()
    sc.collection.objects.link(so)


def snow_ground():
    m = material('snow')
    N, L = m.node_tree.nodes, m.node_tree.links
    b = next(n for n in N if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value, b.inputs['Roughness'].default_value = (.88, .895, .92, 1), .75
    g, up = N.new('ShaderNodeNewGeometry'), N.new('ShaderNodeBump')
    up.inputs['Strength'].default_value, up.inputs['Distance'].default_value = .55, .10
    last = None
    for scale, much in ((.9, 1.), (4.5, .22), (40., .02)):          # drifts, crust, grains
        t, x = N.new('ShaderNodeTexNoise'), N.new('ShaderNodeMath')
        L.new(g.outputs['Position'], t.inputs['Vector'])
        t.inputs['Scale'].default_value, x.operation, x.inputs[1].default_value = scale, 'MULTIPLY_ADD', much
        L.new(t.outputs[0], x.inputs[0])
        x.inputs[2].default_value = 0
        if last:
            L.new(last.outputs[0], x.inputs[2])
        last = x
    L.new(last.outputs[0], up.inputs['Height']), L.new(up.outputs[0], b.inputs['Normal'])
    return m


# place: sky at the horizon and overhead, its strength; sun: from where, how strong, colour, size; the second light
PLACES = {None: None, 'snow': (((.215, .375, .63), (.075, .19, .46), .95), ((.84, .50, .32), 4.3, (1, .94, .85), .6), 0), 'dusk': (((.62, .40, .37), (.085, .125, .27), .95), ((.90, .16, .22), 1.15, (1, .53, .30), 4.), 0)}
sky = {}


def place(name):
    """Where the picture is taken: None is the grey room of all sheets."""
    N, L = wo.node_tree.nodes, wo.node_tree.links
    if not sky:
        sky['room'] = (tuple(bg.inputs[0].default_value), bg.inputs[1].default_value)
        co_, sp, rm = N.new('ShaderNodeTexCoord'), N.new('ShaderNodeSeparateXYZ'), N.new('ShaderNodeValToRGB')
        L.new(co_.outputs['Generated'], sp.inputs[0]), L.new(sp.outputs[2], rm.inputs[0])
        rm.color_ramp.elements[0].position, rm.color_ramp.elements[1].position = 0, .55
        sky['ramp'] = rm
        sky['suns'] = {k: (bpy.data.lights[k].energy, bpy.data.lights[k].angle, tuple(bpy.data.lights[k].color), bpy.data.objects[k].rotation_euler.copy()) for k in ('sun', 'fill')}
        MATS['snow'] = snow_ground()
    for l_ in list(bg.inputs[0].links):
        L.remove(l_)
    su, so, fi = bpy.data.lights['sun'], bpy.data.objects['sun'], bpy.data.lights['fill']
    if PLACES[name]:
        (low, high, strong), (way, energy, colour, size), fill = PLACES[name]
        rm = sky['ramp']
        rm.color_ramp.elements[0].color, rm.color_ramp.elements[1].color = (*low, 1), (*high, 1)
        L.new(rm.outputs[0], bg.inputs[0])
        bg.inputs[1].default_value = strong
        su.energy, su.angle, su.color, fi.energy = energy, math.radians(size), colour, fill
        so.rotation_euler = Vector(Z(np.array(way, float)).tolist()).to_track_quat('Z', 'Y').to_euler()
    else:
        bg.inputs[0].default_value, bg.inputs[1].default_value = sky['room']
        (su.energy, su.angle, su.color, so.rotation_euler), fi.energy = sky['suns']['sun'], sky['suns']['fill'][0]
    g = bpy.data.objects['ground'].data.materials
    g.clear()
    g.append(MATS['snow' if name else 'ground'])


mesh('ground', [(-300, 0, -300), (300, 0, -300), (300, 0, 300), (-300, 0, 300)], [(0, 3, 2, 1)], MATS['ground'], False)


def studio(eye, look):
    """A plain backdrop that comes up behind the animal in one soft bend, square to the camera."""
    d = (look - eye) * (1, 0, 1)
    d /= np.linalg.norm(d)
    side, u = np.array([d[2], 0, -d[0]]), np.linspace(0, np.pi / 2, 40)
    row = [(-40., 0.)] + [(7 + 5 * np.sin(a), 5 - 5 * np.cos(a)) for a in u] + [(12., 60.)]
    P = [look * (1, 0, 1) + d * far + side * x + np.array([0, high, 0]) for far, high in row for x in (-90., 90.)]
    return mesh('studio', P, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(row) - 1)], MATS.setdefault('studio', material('studio')))


cam = bpy.data.cameras.new('c')
co = bpy.data.objects.new('c', cam)
sc.collection.objects.link(co)
sc.camera = co
cam.clip_start, cam.clip_end, cam.sensor_fit = .1, 600, 'HORIZONTAL'
horse = {}

T0 = time.time()
have = []
loaded, coats = None, []
for s in shots:
    for ob in have:
        bpy.data.meshes.remove(ob.data)
    have = []
    z = np.load(f"{scenes}/{s['scene']}.npz")
    dye = np.load(f"{scenes}/{s['scene']}.{s['coat']}.npz") if s.get('coat') else {}
    this = (s['scene'], s.get('coat'))
    for k in sorted({x[:-2] for x in z.files if x.endswith('.P')}):
        have.append(mesh(k, z[k + '.P'], z[k + '.F'], MATS.setdefault(k, material(k)), k not in ('claw', 'whisker')))
        if k + '.C' in z.files or k + '.C' in dye:
            C_ = dye[k + '.C'] if k + '.C' in dye else z[k + '.C']
            at = have[-1].data.attributes.new('tint', 'FLOAT_COLOR', 'POINT')
            at.data.foreach_set('color', np.c_[C_, np.ones(len(C_), 'f4')].astype('f4').ravel())
            if k == 'earbowl':
                have[-1].data.materials.clear()
                have[-1].data.materials.append(MATS.setdefault('earskin', material('earskin')))
        if k + '.tex' in z.files:
            painted(have[-1], z, k, dye)
        if k == 'iris' and not os.environ.get('FLAT'):
            iris_colour(have[-1], z['iris.P'], dye['iris'] if dye else 1)
    if 'hair.X' in z.files and loaded != this:          # the hair stays for every picture of its scene
        for ob in coats:
            bpy.data.hair_curves.remove(ob.data)
        coats, loaded = [strands(z['hair.X'], z['hair.r'], dye['hair.C'] if dye else None)], this
    for ob in coats:
        ob.hide_render = loaded != this or 'hair' in s.get('hide', []) or bool(s.get('only'))
    if s.get('horse'):
        horse = horse or {k: (np.load(f'{ref}/{src}.P.npy').astype(float), np.load(f'{ref}/{src}.F.npy')) for k, src in (('horse', 'horse'), ('horserider', 'rider'))}
        for k, (P, F) in horse.items():
            have.append(mesh(k, P + np.array(s['horse'], float), F, MATS.setdefault(k, material(k))))
    eye, look = np.array(s['eye'], float), np.array(s['look'], float)
    if s.get('at') == 'head':                                      # look at the head wherever it is
        look = z['eye.P'].mean(0) + np.array(s['look'], float)
        eye = look + np.array(s['eye'], float)
    hide = s.get('hide', [])
    bpy.data.objects['ground'].hide_render = 'ground' in hide or bool(s.get('studio'))
    bpy.data.objects['fill'].visible_glossy = not s.get('studio')          # no grey cloud of it in the eye
    if s.get('studio'):
        if not s.get('alone'):
            have.append(studio(eye, look))
        for n_, way in (('sun', s.get('sun', (.62, .66, .42))), ('fill', (-.55, .35, .76))):          # the light always from the side the camera stands on
            bpy.data.objects[n_].rotation_euler = Vector(Z(np.array(way, float) * (s['studio'], 1, 1)).tolist()).to_track_quat('Z', 'Y').to_euler()
    for ob in have:
        ob.hide_render = ob.name.split('.')[0] in hide or (bool(s.get('only')) and ob.name.split('.')[0] != s['only'])
    if any(t.get('place') for t in shots):
        place(s.get('place'))
    W, H = s['size']
    sc.render.resolution_x, sc.render.resolution_y = W, H
    d = float(np.linalg.norm(eye - look))
    cam.angle_x = 2 * math.atan(s['width'] / 2 / d)
    e, a = Vector(Z(eye).tolist()), Vector(Z(look).tolist())
    zz = (e - a).normalized()
    x = Vector((0, 0, 1)).cross(zz).normalized()
    y = zz.cross(x)
    co.matrix_world = Matrix(((x.x, y.x, zz.x, e.x), (x.y, y.y, zz.y, e.y), (x.z, y.z, zz.z, e.z), (0, 0, 0, 1)))
    m_, alone = bool(s.get('mask')), bool(s.get('alone'))          # mask: only the outline, how much of every pixel the animal covers. alone: the animal on nothing
    sc.render.film_transparent = m_ or alone
    sc.render.image_settings.file_format, sc.render.image_settings.color_mode = ('PNG', 'RGBA') if m_ or alone else ('JPEG', 'RGB')
    sc.cycles.samples = 24 if m_ else SAMPLES
    sc.cycles.use_denoising = not m_
    sc.render.filepath = f"{out}/{s['name']}.{'png' if m_ or alone else 'jpg'}"
    bpy.ops.render.render(write_still=True)
    print('DREW', s['name'], round(time.time() - T0, 1), 's', flush=True)
