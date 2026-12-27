"""One of the four legendary armours (l1 ... l4) on the horse or on the pegasus: blender -b warhorse_base.blend --python armour_legend.py -- <armour> <level 0..3> <out.glb> <blend|-> <horse|pegasus> <pegasus.glb of that level> [mane right|left]
The same file in armours/ makes both animals. armour.py is the builder of the seven and says how pieces are made; here is only what is more:

  build(T, K, S)          as in armour.py. p.wings says for which animal a piece is: not set = both, True = the horse only, 'only' = the pegasus only, 'cut' = both, a flat sheet, on the pegasus cut open round the wing's root
  build_wings(T, K, S, W) pieces on the wing itself, on the wing's joints; the pegasus only. W: see armour_wings.py
  'AR_Fine'               a third material with pictures of its own (atlas 'fine': <armour>_fine.png ...), for what doesn't fit into AR_Main. There is room because Brass goes into Steel here:
                          saddle and bridle have one metal, coloured with WH_Steel in COLOURS. On the pegasus the tufts go with the mane too
  turn_head, float_fl ... joints that turn and float by themselves, on both animals: armour_float.py
  PX = {'armour': 4096}   allowed here, see CONTRACT-LEGEND.md
  LIGHTS                  lights the pictures show, see out/armour/LEGEND/KIT/README.md
The pictures are laid out once, from all pieces of both animals: one set of textures serves both."""
import importlib
import json
import os
import re
import struct
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import armour
import armour_float
import armour_wings as aw
import build
import forge as f
import hair
import horse
import level
import tack
import wild
import wild_hair

PX = {**armour.PX, 'fine': 2048}
JOIN = dict(horse={'WH_Brass': 'WH_Steel'}, pegasus={'WH_Brass': 'WH_Steel', 'WH_TuftF': 'WH_Hair', 'WH_TuftR': 'WH_Hair'})
Z0, Y0 = aw.G.S[2] - .02, aw.G.S[1] - .02          # the middle of the wing's root, as in art/pegasus/make.py


def swell(body):
    """The pegasus's shoulder: the coat rises towards the wing's root and goes a little with the shoulder blade. The same shape as make.py: shoulder(), on the leaner body."""
    P = horse.coords(body); N = np.empty(len(P) * 3); body.data.vertices.foreach_get('normal', N); N = N.reshape(-1, 3); x, y, z = P[:, 0], P[:, 2], -P[:, 1]; out = P.copy(); coat = np.zeros(len(P), bool)
    for p in body.data.polygons:
        if p.material_index == 0:
            coat[list(p.vertices)] = True
    names, W = horse.weights(body); add = {}
    for s, side in ((1, 'L'), (-1, 'R')):
        m = (x * s > .03) & coat; r = np.hypot((z - Z0) / 1.25, y - Y0); k = np.exp(-(r / .20) ** 2) * m * np.clip(x * s / .10, 0, 1); d = N * .4 + np.array([s, 0, .1]) * .6; r2 = np.hypot((z - Z0 + .30) / 1.5, y - Y0 - .06)
        out += d * (.045 * k + .018 * np.exp(-(r2 / .14) ** 2) * m)[:, None]; add[f'wing_root_{side}'] = .55 * np.exp(-(r / .17) ** 2) * m
    horse.put(body, out)
    for n, a in add.items():
        g = body.vertex_groups.get(n) or body.vertex_groups.new(name=n); on = np.nonzero(a > .01)[0]
        for i in on:
            for q in body.data.vertices[int(i)].groups:
                if q.group != g.index:
                    q.weight *= 1 - float(a[i])
            g.add([int(i)], float(a[i]), 'REPLACE')


def free(P, low=0.):
    """How far a point lies under the line along which the pegasus's barding ends below the wing (over it: negative), in metres; 1 where no wing is."""
    import barding
    x, y, z = np.abs(P[:, 0]), P[:, 2], -P[:, 1]; g = barding.edge(z) - low - y; near = (x > .16) & (z > .47) & (z < 1.10) & (y < 2.12); return np.where(near, np.where(np.abs(g) < 1e-6, 1e-6, g), 1.)


def cut(ob):
    """Open a flat sheet round the wing's root."""
    bm = bmesh.new(); bm.from_mesh(ob.data); g = {v: x for v, x in zip(bm.verts, free(np.array([v.co[:] for v in bm.verts])))}; new = []
    for e in list(bm.edges):
        a, b = e.verts; ga, gb = g[a], g[b]
        if (ga < 0) != (gb < 0) and max(ga, gb) < .9:          # not where the zone simply ends: whole faces go there
            _, v = bmesh.utils.edge_split(e, a, float(ga / (ga - gb))); g[v] = 0.; new.append(v)
    if new:
        bmesh.ops.connect_verts(bm, verts=new)
    gone = [q for q in bm.faces if sum(g[v] for v in q.verts) / len(q.verts) < 0 or any(g[v] < -.004 for v in q.verts)]; n = len(gone); bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(ob.data); bm.free(); return n


def parts(A, T, K, W):
    A.build(T, K, tack.MADE); n = len(f.PARTS)
    if W and hasattr(A, 'build_wings'):
        A.build_wings(T, K, tack.MADE, W)
    for q in f.PARTS[n:]:
        q.wings = 'on'
    for q in f.PARTS:
        q.group = 'armour'; q.hard = getattr(q, 'hard', q.mat != 'AR_Soft'); q.loose = getattr(q, 'loose', q.mat == 'AR_Soft'); q.wings = getattr(q, 'wings', '')


def layout(A, T, K, W):
    """Where each piece lies: from the finest level, with the pieces of both animals. `wings`: islands that only the pegasus has, for the shadows (bake_merge.py)."""
    f.LOD[0] = 1.0; f.PARTS.clear(); f.ISLANDS.clear(); parts(A, T, K, W); out = {}; both = {(f.ATLAS[q.mat], i) for q in f.PARTS if q.wings not in ('only', 'on') for i in q.I}
    for a, px in {**PX, **getattr(A, 'PX', {})}.items():
        mine = [k for k in f.ISLANDS if k[0] == a]
        if not mine:
            continue
        lo, hi = 60.0, 6000.0
        for _ in range(15):
            d = (lo + hi) / 2
            try:
                f.pack(a, px, d); lo = d
            except RuntimeError:
                hi = d
        r, _ = f.pack(a, px, lo * .995); out[a] = dict(px=px, density=lo * .995, rect={k: list(v) for k, v in r.items()}, size={k[1]: v for k, v in f.ISLANDS.items() if k[0] == a}, wings=[k[1] for k in mine if k not in both and not f.ISLANDS[k][2].get('band')])
    return out, {k: list(v) for k, v in f.ISLANDS.items()}


def first(glb):
    """The finest wing, beside the one of a coarser level: a plate on the coarser feathers comes out a little larger or smaller, and everything packed after it would slide on in the picture (found by l4)."""
    return aw.Wing(re.sub(r'_lod\d+(?=\.glb$)', '', glb))


def plumes(glb, worn):
    """The pegasus's own feathers, as make.py laid them; the short ones on the shoulder that would lie under a plate or stick through it are left out."""
    q = next(x for x in aw.glbz.mesh(glb)[0] if x['mat'] == 'WH_Feather'); names = aw.glbz.mesh(glb)[1]; P, I = q['P'].astype(float), q['I']; L = np.arange(len(P))
    while True:
        m = np.minimum(np.minimum(L[I[:, 0]], L[I[:, 1]]), L[I[:, 2]]); k = L.copy()
        for c in range(3):
            np.minimum.at(k, I[:, c], m)
        k = k[k]
        if (k == L).all():
            break
        L = k
    own = np.array([not n.startswith('wing_') for n in names]); short = np.unique(L[(own[q['J']] * (q['W'] > .02)).any(1)]); gone = []; hard = [o for o in worn if o['group'] == 'armour' and o['hard'] and o['wings'] != 'on']
    if hard:
        t = build.tree(hard); X = aw.B(P)
        for s in short:
            V = X[L == s]
            if np.ptp(V[:, 0]) > .5:                   # the arm itself, not a feather
                continue
            d = Vector((np.sign(V[:, 0].mean()), 0, .15)).normalized(); under = [t.ray_cast(Vector(v) - d * .012, d, .14)[0] is not None for v in V]
            if np.mean(under) > .12:
                gone.append(s)
    keep = ~np.isin(L[I[:, 0]], gone); return q, names, I[keep], L, len(gone), len(short)


def make(name, lv, body_of, glb, lies='right'):
    A = importlib.import_module('armours.' + name); L = wild.LEVELS[lv]; arm = bpy.data.objects['WH_Rig']; body = bpy.data.objects['WH_Body']; coll = bpy.data.collections.new('Worn'); bpy.context.scene.collection.children.link(coll); peg = body_of == 'pegasus'
    aw.bones(arm); armour_float.bones(arm); W = aw.Wing(glb) if hasattr(A, 'build_wings') else None; atlas, size = wild.layout(body, arm); wild.frame(body, arm); T = build.body_target(body); K = horse.Skin(body, arm); f.LOD[0] = 1.; tack.build(T); own, room = layout(A, T, K, first(glb) if W and lv else W)
    if peg:
        swell(body); T = build.body_target(body); K = horse.Skin(body, arm)
    f.LOD[0] = L['k']; tack.build(T); f.ISLANDS.clear(); f.ISLANDS.update(size); build.fit(f.PARTS, size); worn = [q for q in f.PARTS if q.group == 'tack']; armour.TACK[:] = worn; obs = build.make_objects(worn, K, arm, atlas, coll)
    f.PARTS.clear(); f.ISLANDS.clear(); parts(A, T, K, W if peg else None); f.ISLANDS.clear(); f.ISLANDS.update(room); build.fit(f.PARTS, room); off = [q for q in f.PARTS if q.wings == (True if peg else 'only')]; f.PARTS[:] = [q for q in f.PARTS if q not in off]
    print('WINGS on the', body_of, 'without:', ', '.join(q.name for q in off) or 'nothing'); worn = build.make_objects(f.PARTS, K, arm, own, coll); atlas = {**atlas, **own}
    if peg:
        for o in worn:
            if o['wings'] == 'cut':
                print('WINGS cut open:', o.name[2:], cut(o), 'faces')
    if getattr(A, 'FULL', False):
        horse.slim(body); horse.conform(body, armour.trunk([o for o in worn if o['wings'] != 'on']), K, lambda K, P: tack.chest_mix(K, P[:, 0]), legs=.8)
    print('HUG', armour.hug(body, K, [o for o in worn if o['wings'] != 'on']), 'points of the coat go with the armour'); hair.dock(body, K)
    if getattr(A, 'MANE', 'loose') == 'none':
        wild_hair.mane = hair.under_reins = lambda *a, **k: None
    old = bpy.data.objects.get('WH_Hair'); bpy.data.objects.remove(old) if old else None
    hs = [hair.build(T, K)] if getattr(A, 'MANE', 'loose') == 'armoured' else wild_hair.build(T, K, lies, reins=True); [coll.objects.link(h) for h in hs]
    if hasattr(A, 'finish'):
        A.finish(body, K, worn)
    if lv:
        coat = [i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]; near = [o for o in worn if o['wings'] != 'on']; hard, soft = [o for o in near if o['hard']], [o for o in near if not o['hard'] and not o.data.materials[0].name.startswith('AR_Soft')]; level.sink(body, build.tree(near), armour.SINK[lv] * .9, slot=coat) if near else None
        for o in soft:
            level.sink(o, build.tree(hard), armour.SINK[lv]) if hard else None
        print('TUCK', lv, armour.tuck(body, near, armour.SINK[lv] * .5, armour.REACH[lv]), 'points of the coat go under a piece that cut into it')
    mouth = level.split(body, ['WH_Mouth'])
    if L['mouth']:
        level.thin(mouth, L['mouth'])
    else:
        bpy.data.objects.remove(mouth); mouth = None
    if lv > 1:
        print('CUT', level.hidden(body, build.tree([o for o in worn + obs if not o.name.startswith(('T_reins', 'T_stirrup', 'T_leathers')) and o['wings'] != 'on'] + [body]), .6, 2, slot=[i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]))
    hoof = level.split(body, ['WH_Hoof']) if lv == 2 else None
    if hoof:
        level.thin(hoof, .5)
    level.thin(body, L['body'])
    if lv:
        print('TUCK', lv, armour.tuck(body, near, armour.SINK[lv] * .25, armour.REACH[lv]), 'more after thinning')
    return [o for o in (body, hoof, mouth, *hs, *obs, *worn) if o], worn, arm, atlas


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; lv = int(a[1]); peg = a[4] == 'pegasus'; skel = a[5] if peg else os.path.join(os.environ.get('MODELS', os.path.join(HERE, '../../models')), 'warhorse.glb'); obs, worn, arm, atlas = make(a[0], lv, a[4], a[5], a[6] if len(a) > 6 else 'right')
    still = os.environ.get('FLOAT') == '0'; skel = skel if still else armour_float.skeleton(skel, a[2] + '.skeleton')
    b = open(skel, 'rb').read(); J = json.loads(b[20:20 + struct.unpack('<I', b[12:16])[0]]); joints = {J['nodes'][n]['name']: i for i, n in enumerate(J['skins'][0]['joints'])}
    for q in ('f_sole_L', 'f_sole_R', 'r_sole_L', 'r_sole_R'):          # the pegasus's skeleton is older than these
        joints.setdefault(q, joints[q.replace('sole', 'hoof')])
    for q, x in armour_float.JOINTS.items():
        joints.setdefault(q, joints[x[0]])
    data = level.gather(obs, joints)
    if peg:
        q, names, I, L, gone, short = plumes(a[5], worn); i = I.ravel(); at = np.array([joints[n] for n in names]); data['WH_Feather'] = np.concatenate([q['P'][i], q['N'][i], q['UV'][i], at[q['J'][i]], q['W'][i]], 1); print('WINGS short feathers left out under plates:', gone, 'of', short)
        if a[3] != '-':
            np.savez_compressed(os.path.splitext(a[3])[0] + '.feathers.npz', P=q['P'], I=I, J=q['J'], W=q['W'], names=np.array(names), piece=L)
    for x, y in JOIN['pegasus' if peg else 'horse'].items():
        if x in data:
            data[y] = np.concatenate([data[y], data.pop(x)]) if y in data else data.pop(x)
    info = level.glb(data, skel, a[2]); still or os.remove(skel); own = {k: v[0] for k, v in info.items() if k.startswith('AR_')}; print('LEVEL', a[0], a[4], lv, 'triangles', sum(t for t, _ in info.values()), 'armour', sum(own.values()), 'materials', len(info), info)
    if len(info) > 12:
        raise ValueError(f'{len(info)} materials, the cook takes 12')
    if a[3] != '-':
        json.dump(atlas, open(os.path.splitext(a[3])[0] + '.atlas.json', 'w'), indent=0)
        for o in obs:
            o.parent = arm
            if not any(m.type == 'ARMATURE' for m in o.modifiers):
                o.modifiers.new('Armature', 'ARMATURE').object = arm
        for k, v in atlas.items():
            print('ATLAS', k, v['px'], 'px', round(v['density']), 'px/m', len(v['rect']), 'pieces', f"{len(v['wings'])} for wings" if v.get('wings') else '')
        bpy.ops.wm.save_as_mainfile(filepath=a[3], compress=False)


if __name__ == '__main__':
    main()
