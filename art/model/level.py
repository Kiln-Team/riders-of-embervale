"""Finish one level: cut what is never seen, thin the body, join by material and write the glb the game cooks.
blender -b base.blend --python level.py -- <level 0..3> <out dir> [blend]"""
import json
import os
import struct
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import build
import forge as f
import hair
import horse
import tack
from build import tree
from mats import TWO_SIDED as mats_two_sided

#        tack+hair, body, mouth: how much is kept
LEVELS = [dict(k=1.0, body=1.0, mouth=.10), dict(k=.54, body=.55, mouth=.03), dict(k=.32, body=.25, mouth=.0), dict(k=.09, body=.075, mouth=.0)]


def sphere(n):
    i = np.arange(n) + .5; ph = np.arccos(1 - 2 * i / n); th = np.pi * (1 + 5 ** .5) * i
    return np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1)


def hidden(ob, bvh, reach, rings, slot=None, two_sided=False, lift=.0015):
    """Delete the faces of ob from which nothing but `bvh` is seen within reach; `rings` of neighbours stay, for motion."""
    me = ob.data; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); D = [Vector(d) for d in sphere(40)]; hid = set()
    for fc in bm.faces:
        if slot is not None and fc.material_index not in slot:
            continue
        c = fc.calc_center_median(); n = fc.normal; seen = False
        for d in D:
            s = d.dot(n)
            if abs(s) < .34 or (s < 0 and not two_sided):
                continue
            o = c + (n if s > 0 else -n) * lift
            if bvh.ray_cast(o, d, reach)[0] is None:
                seen = True; break
        if not seen:
            hid.add(fc.index)
    for _ in range(rings):
        edge = {fc.index for fc in bm.faces if fc.index in hid and any(g.index not in hid for v in fc.verts for g in v.link_faces)}; hid -= edge
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in hid], context='FACES'); bm.to_mesh(me); bm.free(); return len(hid)


def sink(ob, bvh, depth, reach=.09, slot=None):
    """Move what lies under `bvh` inwards, so big coarse faces cannot cut through the piece above."""
    me = ob.data; ok = np.ones(len(me.vertices), bool)
    if slot is not None:
        ok[:] = False
        for p in me.polygons:
            if p.material_index in slot:
                ok[list(p.vertices)] = True
    N = np.zeros((len(ok), 3))
    for v in me.vertices:
        N[v.index] = v.normal
    n = 0
    for v in me.vertices:
        if not ok[v.index]:
            continue
        d = Vector(N[v.index]); hit = [bvh.ray_cast(v.co + s * .002, s, reach)[0] for s in (d, -d)] if ob.name.startswith('T_cloth') else [bvh.ray_cast(v.co + d * .002, d, reach)[0]]
        if hit[0] is not None:
            v.co -= d * depth; n += 1
        elif len(hit) > 1 and hit[1] is not None and False:
            v.co += d * depth
    me.update(); return n


def under(ob, bvh, reach=.12):
    """Delete the faces of the cloth that lie wholly under a plate (coarse levels only: there is no seam to open up close)."""
    bm = bmesh.new(); bm.from_mesh(ob.data); cov = {}
    for v in bm.verts:
        d = Vector((v.co.x, 0, max(-.2, min(.4, v.co.z - 1.62)))) if -.66 < v.co.y < .42 else Vector((v.co.x, v.co.y - (.42 if v.co.y > 0 else -.66), max(-.2, min(.4, v.co.z - 1.62))))
        d.normalize(); cov[v] = bvh.ray_cast(v.co - d * .03, d, reach)[0] is not None
    dead = [q for q in bm.faces if all(cov[v] for v in q.verts)]; bmesh.ops.delete(bm, geom=dead, context='FACES'); bm.to_mesh(ob.data); bm.free(); return len(dead)


def split(ob, names):
    """Take the faces with these materials into their own object."""
    ids = {i for i, s in enumerate(ob.material_slots) if s.material and s.material.name.split('.')[0] in names}; new = ob.copy(); new.data = ob.data.copy(); bpy.context.scene.collection.objects.link(new)
    for o, inv in ((ob, False), (new, True)):
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[g for g in bm.faces if (g.material_index in ids) != inv], context='FACES'); bm.to_mesh(o.data); bm.free()
    return new


def thin(ob, ratio, keep_uv=True):
    if ratio >= 1:
        return
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)
    m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = ratio; m.use_collapse_triangulate = True; m.use_symmetry = False
    ob.hide_set(False); ob.hide_viewport = False; bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); before = len(ob.data.polygons)
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); ob.modifiers.clear(); mats = [s.material for s in ob.material_slots]; ob.data = me
    if not len(me.materials):
        for m in mats:
            me.materials.append(m)
    print('THIN', ob.name, before, '->', len(me.polygons), 'faces')
    if not len(me.polygons):
        raise ValueError(f'{ob.name}: nothing left')


def limit4(ob):
    for v in ob.data.vertices:
        g = sorted(v.groups, key=lambda q: -q.weight)
        if len(g) > 4:
            for q in g[4:]:
                ob.vertex_groups[q.group].remove([v.index])


def make(level):
    L = LEVELS[level]; f.LOD[0] = L['k']; arm = bpy.data.objects['WH_Rig']; body = bpy.data.objects['WH_Body']
    horse.destrier(body, arm); T = build.body_target(body); K = horse.Skin(body, arm)
    f.LOD[0] = 1.0; tack.build(T); atlas = build.pack_all()                     # the UV layout always comes from LOD0
    size = {k: list(v) for k, v in f.ISLANDS.items()}
    f.LOD[0] = L['k']; parts = tack.build(T); f.ISLANDS.clear(); f.ISLANDS.update(size); build.fit(parts, size); horse.slim(body)
    coll = bpy.data.collections.new('Tack'); bpy.context.scene.collection.children.link(coll); obs = build.make_objects(parts, K, arm, atlas, coll); build.breast(body, K, obs)
    old = bpy.data.objects.get('WH_Hair'); bpy.data.objects.remove(old) if old else None
    h = hair.build(T, K); coll.objects.link(h)
    by = lambda *n: [o for o in obs if o.name.split('.')[0] in ['T_' + x for x in n]]
    mouth = split(body, ['WH_Mouth']); thin(mouth, L['mouth']) if L['mouth'] else bpy.data.objects.remove(mouth); mouth = mouth if L['mouth'] else None
    cloth = by('cloth')[0]; shell = [o for o in obs if not o.name.startswith(('T_leathers', 'T_stirrup', 'T_reins', 'T_girth'))]
    if level:
        d = (0, .008, .018, .034)[level]; coat = [i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]
        up = [o for o in shell if o is not cloth and not o.name.startswith(('T_headstall', 'T_bit', 'T_buckle', 'T_shank'))]; print('SINK', level, sink(body, tree(up + [cloth]), d * .9, slot=coat), sink(cloth, tree(up), d), 'UNDER', under(cloth, tree(up)))
    cut = {}
    if level > 1:                                                               # close up nothing is cut: a gallop or a rear looks under the plates, and a hole there shows the sky. It would save 800 triangles
        cut['coat'] = hidden(body, tree(shell + [body]), .6, 2, slot=[i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')])
    metal = [o for o in shell if o is not cloth]; cut['cloth'] = hidden(cloth, tree(metal + [body, cloth]), .6, 2 if level < 2 else 1, two_sided=True)
    for o in by('pad', 'flap'):
        cut[o.name] = hidden(o, tree(shell + [body]), .6, 1, two_sided=False)
    hoof = split(body, ['WH_Hoof']) if level == 2 else None                     # thinned as hard as the rest, their texture smears dark
    if hoof:
        thin(hoof, .5)
    thin(body, L['body']); print('CUT', level, cut)
    return [body] + ([hoof] if hoof else []) + ([mouth] if mouth else []) + obs + [h], K, arm, atlas


def gather(obs, joints):
    """Everything by material as unique (position, normal, uv, joints, weights) corners in glTF space."""
    out = {}
    for ob in obs:
        me = ob.data; me.calc_loop_triangles()
        if not len(me.loop_triangles):
            continue
        if not len(me.uv_layers):
            raise ValueError(f'{ob.name}: no uvs')
        nl = len(me.loops); g = [v.name for v in ob.vertex_groups]; M = np.array(ob.matrix_world)
        P = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; N = np.empty(nl * 3); me.corner_normals.foreach_get('vector', N); N = N.reshape(-1, 3) @ np.linalg.inv(M[:3, :3])
        N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); uv = np.empty(nl * 2); (me.uv_layers.active or me.uv_layers[0]).data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); vi = np.empty(nl, int); me.loops.foreach_get('vertex_index', vi)
        J = np.zeros((len(P), 4), int); W = np.zeros((len(P), 4))
        for v in me.vertices:
            q = sorted([(x.weight, joints[g[x.group]]) for x in v.groups if x.weight > 1e-4 and g[x.group] in joints], reverse=True)[:4]; s = sum(a for a, _ in q)
            if s <= 0:
                raise ValueError(f'{ob.name}: a vertex without a joint')
            for k, (a, j) in enumerate(q):
                J[v.index, k] = j; W[v.index, k] = a / s
        nt = len(me.loop_triangles); tl = np.empty(nt * 3, int); me.loop_triangles.foreach_get('loops', tl); tm = np.empty(nt, int); me.loop_triangles.foreach_get('material_index', tm); tl = tl.reshape(-1, 3); a = np.cross(P[vi[tl[:, 1]]] - P[vi[tl[:, 0]]], P[vi[tl[:, 2]]] - P[vi[tl[:, 0]]]); ok = np.linalg.norm(a, axis=1) > 1e-10
        for s in np.unique(tm):
            n = ob.material_slots[s].material.name.split('.')[0]; c = tl[(tm == s) & ok].ravel(); v = vi[c]; p = P[v]; m = N[c]
            out.setdefault(n, []).append(np.concatenate([np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1), np.stack([m[:, 0], m[:, 2], -m[:, 1]], 1), uv[c] * [1, -1] + [0, 1], J[v], W[v]], 1))
    return {k: np.concatenate(v) for k, v in out.items()}


ORDER = ['WH_Coat', 'WH_Hoof', 'WH_Mouth', 'WH_Eye', 'WH_Hair', 'WH_TuftF', 'WH_TuftR', 'WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth', 'WH_Feather', 'AR_Main', 'AR_Soft', 'AR_Fine']


def glb(data, skeleton, path):
    """Write the mesh on the committed glb's own skeleton: nodes, skin and bind matrices are copied byte for byte."""
    b = open(skeleton, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = b[20 + n + 8:]; bins, views, acc = [], [], []

    def add(raw, comp, typ, count, target=None, lo=None, hi=None):
        off = sum(len(x) for x in bins); bins.append(raw + b'\0' * (-len(raw) % 4)); v = dict(buffer=0, byteOffset=off, byteLength=len(raw)); v.update(target=target) if target else None; views.append(v)
        a = dict(bufferView=len(views) - 1, componentType=comp, count=count, type=typ); a.update(min=lo, max=hi) if lo else None; acc.append(a); return len(acc) - 1
    old = J['accessors'][J['skins'][0]['inverseBindMatrices']]; bv = J['bufferViews'][old['bufferView']]; o = bv.get('byteOffset', 0) + old.get('byteOffset', 0)
    ibm = add(B[o:o + 64 * old['count']], 5126, 'MAT4', old['count']); prims, mats, info = [], [], {}
    for name in [x for x in ORDER if x in data]:
        D = data[name].astype('f4'); D[:, :3] = np.round(D[:, :3], 6); q = np.concatenate([np.round(D[:, :3], 5), np.round(D[:, 3:6], 3), np.round(D[:, 6:8], 5), D[:, 8:12]], 1).astype('f4'); _, first, inv = np.unique(q.view([('', q.dtype)] * q.shape[1]).ravel(), return_index=True, return_inverse=True); inv = inv.ravel()
        o = np.argsort(first); rank = np.empty_like(o); rank[o] = np.arange(len(o)); first = first[o]; ix = rank[inv]; U = D[first]
        if len(U) > 65535:
            raise ValueError(f'{name}: {len(U)} vertices, the cook takes 65535')
        w = np.round(U[:, 12:16] * 65535).astype(int); w[np.arange(len(w)), w.argmax(1)] += 65535 - w.sum(1); nr = U[:, 3:6] / np.linalg.norm(U[:, 3:6], axis=1, keepdims=True); c = len(U)
        at = dict(POSITION=add(U[:, :3].astype('<f4').tobytes(), 5126, 'VEC3', c, 34962, U[:, :3].min(0).tolist(), U[:, :3].max(0).tolist()), NORMAL=add(nr.astype('<f4').tobytes(), 5126, 'VEC3', c, 34962), TEXCOORD_0=add(U[:, 6:8].astype('<f4').tobytes(), 5126, 'VEC2', c, 34962),
                  JOINTS_0=add(U[:, 8:12].astype('u1').tobytes(), 5121, 'VEC4', c, 34962), WEIGHTS_0=add(w.astype('<u2').tobytes(), 5123, 'VEC4', c, 34962)); acc[at['WEIGHTS_0']]['normalized'] = True
        prims.append(dict(attributes=at, indices=add(ix.astype('<u2').tobytes(), 5123, 'SCALAR', len(ix), 34963), material=len(mats), mode=4)); mats.append(dict(name=name, pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=.6), **({'doubleSided': True, 'alphaMode': 'MASK'} if name in ('WH_Hair', 'WH_TuftF', 'WH_TuftR', 'WH_Feather', 'AR_Soft') else {'doubleSided': True} if name in mats_two_sided else {}))); info[name] = (len(ix) // 3, c)
    nodes = [dict(x) for x in J['nodes']]; me = [i for i, x in enumerate(nodes) if 'mesh' in x]
    for i in me[1:]:
        nodes[i].pop('mesh'); nodes[i].pop('skin', None)
    nodes[me[0]].update(mesh=0, skin=0); skin = dict(J['skins'][0], inverseBindMatrices=ibm)
    out = dict(asset=dict(version='2.0', generator='kiln-warhorse art/model/level.py'), scene=J.get('scene', 0), scenes=J['scenes'], nodes=nodes, skins=[skin], meshes=[dict(name='WarHorse', primitives=prims)], materials=mats, accessors=acc, bufferViews=views, buffers=[dict(byteLength=sum(len(x) for x in bins))])
    j = json.dumps(out, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); bb = b''.join(bins); open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(bb)) + struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(bb), 0x004E4942) + bb); return info


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; lv = int(a[0]); out = a[1]; skel = os.path.join(out, 'warhorse.glb') if len(a) < 4 else a[3]
    obs, K, arm, atlas = make(lv); b = open(skel, 'rb').read(); J = json.loads(b[20:20 + struct.unpack('<I', b[12:16])[0]]); joints = {J['nodes'][n]['name']: i for i, n in enumerate(J['skins'][0]['joints'])}
    info = glb(gather(obs, joints), skel, os.path.join(out, 'warhorse.glb.new' if lv == 0 else f'warhorse_lod{lv}.glb')); print('LEVEL', lv, 'triangles', sum(t for t, _ in info.values()), info)
    if len(a) > 2 and a[2] != '-':
        json.dump(atlas, open(os.path.splitext(a[2])[0] + '.atlas.json', 'w'), indent=0)
        for o in obs:
            o.parent = arm
            if not any(m.type == 'ARMATURE' for m in o.modifiers):
                o.modifiers.new('Armature', 'ARMATURE').object = arm
        bpy.ops.wm.save_as_mainfile(filepath=a[2], compress=False)


if __name__ == '__main__':
    main()
