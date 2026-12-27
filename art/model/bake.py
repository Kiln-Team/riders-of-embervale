"""Bake helper maps for the painter: blender -b <built.blend> --python bake.py -- <out dir> [size]
For metal, leather, cloth and the coat, or for an armour of armour.py only its own two (armour, soft): <name>_ao.npy (float), <name>_pos.npy (x, y, z in metres), <name>_nrm.npy (object normal)."""
import os
import sys

import bpy
import numpy as np

SETS = {'WH_Steel': 'metal', 'WH_Brass': 'metal', 'WH_Leather': 'leather', 'WH_Cloth': 'cloth', 'WH_Coat': 'coat', 'AR_Main': 'armour', 'AR_Soft': 'soft', 'AR_Fine': 'fine'}


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; out = a[0]; px = int(a[1]) if len(a) > 1 else 1024; only = a[2].split(',') if len(a) > 2 else ['ao', 'pos', 'nrm']; os.makedirs(out, exist_ok=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.render.threads_mode = 'FIXED'; sc.render.threads = 3
    sc.world = sc.world or bpy.data.worlds.new('w'); sc.world.light_settings.distance = .22
    for o in bpy.data.objects:
        if o.name.startswith(('WH_Hair', 'WH_Tuft', 'WH_Mouth')) or o.type in ('LIGHT', 'CAMERA') or (o.type == 'MESH' and o.name.startswith(('Ground', 'ground'))):
            o.hide_render = True
        for m in o.modifiers:
            if m.type == 'ARMATURE':
                m.show_render = m.show_viewport = False
    own = [n for k, n in (('AR_Main', 'armour'), ('AR_Soft', 'soft'), ('AR_Fine', 'fine')) if any(s.material and s.material.name.split('.')[0] == k for o in bpy.data.objects for s in o.material_slots)]; worn = own or ['metal', 'leather', 'cloth']
    img = {n: bpy.data.images.new('bk_' + n, px, px, float_buffer=True, alpha=False) for n in ([*worn] if own else {*worn, 'coat'})}
    for i in img.values():
        i.colorspace_settings.name = 'Non-Color'
    dump = bpy.data.images.new('bk_none', 8, 8)
    tack = [o for o in bpy.data.objects if o.name.startswith('T_')]; body = bpy.data.objects['WH_Body']
    for o in tack:                                       # what swings leaves no shadow painted on what it hangs over, and the neck plates share one drawing but not their rivets' places: set aside while the shadows are baked. So do the breast lames, which slide over each other
        g = [v.name for v in o.vertex_groups]; w = {g[q.group] for v in o.data.vertices for q in v.groups if q.weight > .5}
        d = 4. if w & {'stirrup_l', 'stirrup_r'} or o.name.startswith(('T_reins', 'T_rein_studs', 'T_cn_riv')) else 8. if o.name in ('T_peytral_lame0', 'T_lame_edge0') else 12. if o.name in ('T_peytral_lame1', 'T_lame_edge1') else 0
        if d:
            o.data.attributes.new('aside', 'FLOAT', 'POINT').data.foreach_set('value', np.full(len(o.data.vertices), d, 'f4'))
    if tack:                                             # a wild horse wears none (wild.py)
        bpy.ops.object.select_all(action='DESELECT')
        for o in tack:
            o.select_set(True)
        bpy.context.view_layer.objects.active = tack[0]; bpy.ops.object.join(); tack = bpy.context.view_layer.objects.active
        away = np.zeros(len(tack.data.vertices), 'f4'); tack.data.attributes['aside'].data.foreach_get('value', away)
    all_ = [o for o in (tack, body) if o]

    def shift(by):
        if not tack:
            return
        c = np.empty(len(away) * 3, 'f4'); tack.data.vertices.foreach_get('co', c); c[::3] += away * by; tack.data.vertices.foreach_set('co', c); tack.data.update()
    nodes = {}
    for ob in all_:
        for m in {s.material for s in ob.material_slots}:
            m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); o = nt.nodes.new('ShaderNodeOutputMaterial'); e = nt.nodes.new('ShaderNodeEmission'); g = nt.nodes.new('ShaderNodeNewGeometry')
            nt.links.new(e.outputs[0], o.inputs[0]); t = nt.nodes.new('ShaderNodeTexImage'); t.image = img.get(SETS.get(m.name.split('.')[0]), dump); nt.nodes.active = t; t.select = True; nodes[m] = (nt, e, g)
    bk = sc.render.bake; bk.margin = 6; bk.use_clear = True
    # the seat's far side etc. must not be in the way: only the outer skin is baked, rims share a strip

    def run(kind, samples, tag):
        sc.cycles.samples = samples
        for ob in all_[:1] if own else all_:                # the coat has its pictures already
            bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob; bk.use_clear = True
            bpy.ops.object.bake(type=kind)
            for n in (worn if ob is tack else ('coat',)):
                b = np.empty(px * px * 4, 'f'); img[n].pixels.foreach_get(b); b = b.reshape(px, px, 4)[::-1]
                np.save(f'{out}/{n}_{tag}.npy', (b[..., 0] if tag == 'ao' else b[..., :3]).astype('f2' if tag != 'pos' else 'f4')); print('BAKED', n, tag, flush=True)
    if 'ao' in only:
        shift(1); run('AO', 24, 'ao'); shift(-1)
    for tag, s in (('pos', 'Position'), ('nrm', 'Normal')):
        if tag in only:
            for nt, e, g in nodes.values():
                nt.links.new(g.outputs[s], e.inputs[0])
            run('EMIT', 1, tag)


main()
