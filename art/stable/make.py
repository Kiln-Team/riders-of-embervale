# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -P make.py -- <piece> <out folder> [quick]: one piece from its solids to what the game gets: models/<piece>.glb with three simpler ones, textures/<piece>_albedo, _normal and _orm.png. Then look.py for pictures of it.
Each part is sculpted (solid.py), a copy with few triangles is laid out on the picture, and colour, surface and skin of the sculpt (paint.py) are baked onto it; for that the parts stand far from each other, and only the shadow in the corners is worked out where they belong."""
import math
import os
import sys
import time
import bmesh
import bpy
import numpy as np
from mathutils import Matrix

sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.environ.get('PYLIB', '')]
import paint
from pieces import PIECES, Part
A = np.asarray; T0 = time.time(); LEVELS = (1., .45, .22, .12)
say = lambda *x: print(f'{time.time() - T0:5.0f} s', *x, flush=True)


def mesh(name, V, F, uv=None, smooth=True):
    me = bpy.data.meshes.new(name); me.vertices.add(len(V)); me.vertices.foreach_set('co', A(V, np.float32).ravel()); me.loops.add(len(F) * 3); me.loops.foreach_set('vertex_index', A(F, np.int32).ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, len(F) * 3, 3, dtype=np.int32)); me.update(calc_edges=True)
    if uv is not None: me.uv_layers.new(name='uv').data.foreach_set('uv', A(uv, np.float32).ravel())
    me.polygons.foreach_set('use_smooth', np.full(len(F), smooth)); me.validate(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def corners(o): a = np.zeros(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)
def normals(o): a = np.zeros(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('normal', a); return a.reshape(-1, 3)
def faces(o): a = np.zeros(len(o.data.loops), np.int32); o.data.loops.foreach_get('vertex_index', a); return a.reshape(-1, 3)
def uvs(o): a = np.zeros(len(o.data.loops) * 2, np.float32); o.data.uv_layers[0].data.foreach_get('uv', a); return a.reshape(-1, 3, 2)
def note(o, name, v): o.data.attributes.new(name, 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', A(v, np.float32).ravel())


def only(*o): bpy.ops.object.select_all(action='DESELECT'); [q.select_set(True) for q in o]; bpy.context.view_layer.objects.active = o[0]
def drop(*o): [bpy.data.objects.remove(q) for q in o]


def fewer(o, tris, planar=False):
    now = len(o.data.polygons)
    if now > tris: only(o); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = tris / now; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
    return o


def joined(objects, name):
    if len(objects) > 1: only(*objects); bpy.ops.object.join()
    o = objects[0]; o.name = o.data.name = name; return o


def matrix(place): R, at = place; m = Matrix.Identity(4); m2 = A(R, float); return Matrix([[*m2[i], float(at[i])] for i in range(3)] + [[0, 0, 0, 1]])


def lay_out(lows, parts, size):
    """Everything on one picture, as many places for a square metre everywhere, times `room`."""
    for p, o in zip(parts, lows):
        only(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        if not o.data.uv_layers: bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.002, area_weight=.4)
        bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT'); o.data.uv_layers[0].name = 'uv'; P, uv = corners(o)[faces(o)], uvs(o); a3 = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1).sum(); e, f = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        o.data.uv_layers[0].data.foreach_set('uv', (uv * math.sqrt(a3 / np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]).sum()) * p.room).ravel())
    only(*lows); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, rotate_method='CARDINAL', scale=True, margin_method='FRACTION', margin=3. / size, shape_method='CONCAVE'); bpy.ops.uv.seams_from_islands(mark_seams=True, mark_sharp=False); bpy.ops.object.mode_set(mode='OBJECT')
    used = 0.
    for o in lows: uv = uvs(o); e, f = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; used += np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]).sum() / 2
    area = sum(np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1).sum() / 2 for P in (corners(o)[faces(o)] for o in lows)); say(f'the picture is {used:.0%} full, {size * math.sqrt(used / area):.0f} dots a metre')


def sharp(o, degrees=48):
    """Where it bends sharply and the picture has a seam anyway the light breaks too; the rest is shaded round."""
    me = o.data; b = bmesh.new(); b.from_mesh(me)
    for e in b.edges: e.smooth = not (e.seam and len(e.link_faces) == 2 and e.calc_face_angle(0.) > math.radians(degrees))
    b.to_mesh(me); b.free()


def bake(high, low, what, size, samples, far=.03, kind='EMIT', data=True):
    img = bpy.data.images.new(what, size, size, alpha=True, float_buffer=True); img.colorspace_settings.name = 'Non-Color'; img.generated_color = (0, 0, 0, 0); look = bpy.data.materials.new('to ' + what); look.use_nodes = True; n = look.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; look.node_tree.nodes.active = n
    bpy.context.scene.cycles.samples = samples; low.data.materials.clear(); low.data.materials.append(look); only(low); [h.select_set(True) for h in high]; bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type=kind, use_selected_to_active=bool(high), cage_extrusion=far, max_ray_distance=far * 2.2, margin=0, use_clear=False, normal_space='TANGENT'); px = np.zeros(size * size * 4, np.float32); img.pixels.foreach_get(px); say('baked', what); return px.reshape(size, size, 4)[::-1]


def spread(img, steps=24):
    """What lies beside a piece on the picture gets its colour, so that small versions of the picture have no dark seams."""
    from scipy import ndimage as nd
    there = img[..., 3] > .5; i = nd.distance_transform_edt(~there, return_distances=False, return_indices=True); return img[tuple(i)][..., :3]


def half(a): return (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4


def to_srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-7) ** (1 / 2.4) - .055)


def save(path, a):
    from PIL import Image
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(path, optimize=True)


def export(o, path):
    only(o); bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True, export_tangents=True, export_normals=True, export_yup=True, export_animations=False, export_apply=False, export_image_format='NONE', export_materials='EXPORT')


def main():
    name, out = sys.argv[sys.argv.index('--') + 1:][:2]; quick = 'quick' in sys.argv; piece = PIECES[name]; size = piece['size']; big = size if quick else size * 2; os.makedirs(out + '/models', exist_ok=True); os.makedirs(out + '/textures', exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.preferences.addon_enable(module='io_scene_gltf2'); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'METAL'
    sc.cycles.device = 'GPU'; parts = piece['parts'](); lows, highs = [], []
    for i, p in enumerate(parts):
        own = getattr(p, 'given', None); p.step *= 1.6 if quick and p.step else 1.
        if own: V, F, bent, low = own()          # a part that isn't a solid: its fine and its simple shape as they are
        else: V, F, bent = p.made(); low = None
        h = mesh('high ' + p.name, V, F); R, at = p.places[0]; way = normals(h) @ A(R).T; world = V @ A(R).T + A(at); g = np.stack([V[:, k] for k in range(3) if k != p.grain] + [V[:, p.grain]], 1) - np.array([*p.pith, 0.]); note(h, 'place', world); note(h, 'grain', g); note(h, 'way', way); note(h, 'bent', np.c_[bent, np.full(len(V), (i * .377 + .11) % 1)])
        h.data.materials.append(paint.of(p.look).m); highs.append([h] + (getattr(p, 'extra', lambda: [])() if own else []))
        if low is None: l = h.copy(); l.data = h.data.copy(); sc.collection.objects.link(l); l.data.materials.clear(); [l.data.attributes.remove(l.data.attributes[k]) for k in ('place', 'grain', 'way', 'bent')]; l.name = 'low ' + p.name; fewer(l, p.tris)
        else: l = mesh('low ' + p.name, *low)
        if p.unseen:
            c, n = np.zeros(len(l.data.polygons) * 3, np.float32), np.zeros(len(l.data.polygons) * 3, np.float32); l.data.polygons.foreach_get('center', c); l.data.polygons.foreach_get('normal', n); gone = np.flatnonzero(p.unseen(c.reshape(-1, 3), n.reshape(-1, 3), corners(l)[faces(l)])); b = bmesh.new(); b.from_mesh(l.data); b.faces.ensure_lookup_table(); bmesh.ops.delete(b, geom=[b.faces[k] for k in gone], context='FACES'); b.to_mesh(l.data); b.free()
        l.data.polygons.foreach_set('use_smooth', np.full(len(l.data.polygons), True)); lows.append(l); say(p.name, len(F), '->', len(l.data.polygons), 'x', len(p.places))
    lay_out(lows, parts, size); [sharp(l) for l in lows]
    # The parts stand far from each other for the bake, turned as they stand in the piece.
    for i, (p, l, hs) in enumerate(zip(parts, lows, highs)):
        for o in [l] + hs: o.location = (0, i * 6., 0)
    shots = {k: np.zeros((big, big, 4), np.float32) for k in ('albedo', 'surface', 'normal') + (('glow',) if piece.get('glows') else ())}
    for what in shots:
        for m in paint.MADE.values(): m.tell(what)
        for far in sorted({p.far for p in parts}):          # together whatever is looked for equally far away
            them = [i for i, p in enumerate(parts) if p.far == far]; c = [lows[i].copy() for i in them]
            for o in c: o.data = o.data.copy(); sc.collection.objects.link(o)
            l = joined(c, 'bake'); px = bake([h for i in them for h in highs[i]], l, what, big, 8 if what != 'normal' else 12, far, 'NORMAL' if what == 'normal' else 'EMIT'); got = px[..., 3] > .5; shots[what][got] = px[got]; drop(l)
    for hs in highs: drop(*hs)
    # The finished piece: every copy where it belongs.
    whole = []
    for p, l in zip(parts, lows):
        l.location = (0, 0, 0); l.data.materials.clear()
        for place in p.places: c = l.copy(); c.data = l.data.copy(); sc.collection.objects.link(c); c.data.transform(matrix(place)); c['part'] = p.name; whole.append(c)
    drop(*lows); open_ = [c.copy() for c in whole]; [sc.collection.objects.link(c) for c in open_]
    # How open to the sky each place is. Copies share a place on the picture: the first one's shadow counts, the others wait aside.
    k = 0; firsts, rest = [], []
    for p in parts: firsts.append(open_[k]); rest += open_[k + 1:k + len(p.places)]; k += len(p.places)
    [c.__setattr__('hide_render', True) for c in whole]; bpy.context.scene.world = bpy.data.worlds.new('w'); bpy.context.scene.world.light_settings.distance = .5
    for o in firsts: o.data = o.data.copy()
    for o in open_: o.data.materials.append(bpy.data.materials.get('plain') or bpy.data.materials.new('plain'))
    for i, (p, o) in enumerate(zip(parts, firsts)):
        if p.aside or p.alone: o.data.transform(Matrix.Translation((0, 0, 50. + 5 * i)))          # what fills it throws no shadow into the empty one
    l = joined(firsts, 'open'); ao = bake([], l, 'open', big, 96, .02, 'AO'); drop(l, *rest); [c.__setattr__('hide_render', False) for c in whole]
    from scipy import ndimage as nd
    ao = spread(ao)[..., 0]; ao = nd.gaussian_filter(ao, big / 1024 * .8); a, s, n = spread(shots['albedo']), spread(shots['surface']), spread(shots['normal']) * 2 - 1; missing = float(((shots['albedo'][..., 3] <= .5) & (shots['normal'][..., 3] > .5)).mean()); deep = np.clip((1 - ao) * 1.25 - .12, 0, 1)[..., None]
    a = a * (1 - deep * .55) * np.where(deep > 0, 1 - deep * np.array([0., .10, .22]), 1.); s[..., 0] = np.clip(ao * 1.08, 0, 1)          # corners are darker and warmer in the paint too, as the game's are
    if not quick: a, s, n = half(a), half(s), half(n)
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6); save(f'{out}/textures/{name}_albedo.png', to_srgb(a)); save(f'{out}/textures/{name}_orm.png', s); save(f'{out}/textures/{name}_normal.png', np.stack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, np.ones_like(n[..., 0])], -1))
    if 'glow' in shots: g = spread(shots['glow']); save(f'{out}/textures/{name}_glow.png', to_srgb(g if quick else half(g)))
    say(f'pictures written, {missing:.2%} not met')
    # Its looks: each without some of the parts, or with more that wears another picture; all of them on the one picture.
    for called, (without, more) in (piece.get('variants') or {name: ((), piece.get('more'))}).items():
        told = []; mat = bpy.data.materials.get(piece.get('paint', name)) or bpy.data.materials.new(piece.get('paint', name))
        for level, share in enumerate(piece.get('levels', LEVELS)):
            gone = (*without, *(piece.get('leaves') or {}).get(level, ())); mine = []          # what nobody sees from so far is left out, rather than worn away
            for c in whole:
                if not any(c['part'].startswith(g) for g in gone): q = c.copy(); q.data = c.data.copy(); sc.collection.objects.link(q); mine.append(q)
            kept_ = [q for q in mine if q['part'].startswith('far_')]; o = joined([q for q in mine if q not in kept_], 'whole'); fewer(o, int(len(o.data.polygons) * share)); o = joined([o] + kept_, 'whole')          # a part made for far away stays as it is
            o.data.materials.clear(); o.data.materials.append(mat); o.data.polygons.foreach_set('material_index', np.zeros(len(o.data.polygons), np.int32))
            if more: o = joined([o] + more(level, mesh), called)
            o.name = o.data.name = (kept := called + (f'_lod{level}' if level else '')); q = corners(o); told.append(len(o.data.polygons)); o.data.validate(); export(o, f'{out}/models/{kept}.glb'); level or say(called, 'from', q.min(0).round(3), 'to', q.max(0).round(3)); drop(o)
        say(called, 'triangles', told)


if __name__ == "__main__": main()
