"""Build the War Horse: blender -b base.blend --python build.py -- <out.blend> [lod factor] [stage]"""
import json
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bmesh
import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

import forge as f
import hair
import horse
import tack

PX = {'metal': 2048, 'leather': 2048, 'cloth': 2048}


def body_target(body):
    """The coat without the tail, for rays."""
    names, W = horse.weights(body); tail = sum(W[:, i] for i, n in enumerate(names) if n.startswith('tail_')) > .35
    V, F = horse.body_only(body)
    P = horse.coords(body); t = P[tail]
    from mathutils.kdtree import KDTree
    from mathutils import Vector
    kd = KDTree(len(P))
    for i, p in enumerate(P):
        kd.insert(Vector(p), i)
    kd.balance(); near = [tail[kd.find(Vector(v))[1]] for v in V]
    t = f.Target(V, [q for q in F if not any(near[i] for i in q)]); t.full = f.Target(V, F)               # full: with the dock, for what lies on the croup
    return t


def swap(n):
    if n.endswith('_L') or '_L_' in n:
        return n.replace('_L', '_R')
    if n.endswith('_R') or '_R_' in n:
        return n.replace('_R', '_L')
    return {'stirrup_l': 'stirrup_r', 'skirt_fl': 'skirt_fr', 'skirt_rl': 'skirt_rr', 'stirrup_r': 'stirrup_l', 'skirt_fr': 'skirt_fl', 'skirt_rr': 'skirt_rl', 'float_fl': 'float_fr', 'float_fr': 'float_fl', 'float_rl': 'float_rr', 'float_rr': 'float_rl'}.get(n, n)


def pack_all():
    out = {}
    for a, px in PX.items():
        lo, hi = 200.0, 3000.0
        for _ in range(12):
            d = (lo + hi) / 2
            try:
                f.pack(a, px, d); lo = d
            except RuntimeError:
                hi = d
        r, used = f.pack(a, px, lo * .995)
        out[a] = dict(px=px, density=lo * .995, rect={k: list(v) for k, v in r.items()}, size={k[1]: v for k, v in f.ISLANDS.items() if k[0] == a})
    return out


def fit(parts, size):
    """A coarser level measures its islands a little shorter: stretch them back onto LOD0's, so every level reads the same texels."""
    for q in parts:
        ext = {}
        for T, I in zip(q.T, q.I):
            e = ext.setdefault(I, [0, 0]); e[0] = max(e[0], max(t[0] for t in T)); e[1] = max(e[1], max(t[1] for t in T))
        for k, (T, I) in enumerate(zip(q.T, q.I)):
            w, h, o = size[(f.ATLAS[q.mat], I)]
            if o.get('band') or o.get('disc') or o.get('fixed') or I == 'cloth':
                continue
            q.T[k] = [(t[0] * w / ext[I][0], t[1] * h / ext[I][1]) for t in T]


def make_objects(parts, K, arm, atlas, coll):
    perm = np.array([K.ix[swap(n)] for n in K.names]); obs = []
    for q in parts:
        if not q.V:                                      # too small for this level
            continue
        V = np.concatenate(q.V)
        if q.mirror:                                     # a plate is moved along its normals, which pulls the halves up to 4 mm apart: close them again
            V[np.abs(V[:, 0]) < .0045, 0] = 0
        W = q.skin(K, V)
        o = np.argsort(-W, 1, kind='stable')[:, 4:]; W = W.copy(); np.put_along_axis(W, o, 0, 1); W[W < .01] = 0; W /= W.sum(1, keepdims=True)
        a = atlas[f.ATLAS[q.mat]]
        halves = [(V, W, False)] + ([(V * [-1, 1, 1], W[:, perm], True)] if q.mirror else [])
        bm = bmesh.new(); uv = bm.loops.layers.uv.new('UVMap'); right = bm.faces.layers.int.new('right'); dl = bm.verts.layers.deform.verify()
        for VV, WW, m in halves:
            vs = [bm.verts.new(p) for p in VV]
            for v, w in zip(vs, WW):
                for j in np.nonzero(w)[0]:
                    v[dl][int(j)] = float(w[j])
            for F, T, I in zip(q.F, q.T, q.I):
                if len(set(F)) < 3:
                    continue
                F2, T2 = (F[::-1], T[::-1]) if m else (F, T)
                try:
                    face = bm.faces.new([vs[i] for i in F2])
                except ValueError:
                    continue
                face.smooth = True; face[right] = int(m); band = bool(a['size'][I][2].get('band'))
                r = a['rect'][I]; px, d = a['px'], a['density']
                for lp, t in zip(face.loops, T2):
                    if band:
                        c = (t[0] * d / px, (r[1] + t[1] * d) / px)
                    elif len(r) == 5:
                        c = ((r[0] + t[1] * d) / px, (r[1] + t[0] * d) / px)
                    else:
                        c = ((r[0] + t[0] * d) / px, (r[1] + t[1] * d) / px)
                    lp[uv].uv = (c[0], 1 - c[1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-5)
        # bands repeat every 1.0 in u: keep numbers small
        me = bpy.data.meshes.new(q.name); bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new('T_' + q.name, me); coll.objects.link(ob)
        for n in K.names:
            ob.vertex_groups.new(name=n)
        me.materials.append(bpy.data.materials.get(q.mat) or bpy.data.materials.new(q.mat))
        me.set_sharp_from_angle(angle=np.radians(q.sharp))
        ob.parent = arm; md = ob.modifiers.new('Armature', 'ARMATURE'); md.object = arm
        ob['group'] = getattr(q, 'group', 'tack'); ob['hard'] = int(getattr(q, 'hard', q.mat in ('WH_Steel', 'WH_Brass'))); ob['hug'] = float(getattr(q, 'hug', 1.)); ob['room'] = float(getattr(q, 'room', .007)); ob['loose'] = int(getattr(q, 'loose', False)); ob['rooted'] = int(getattr(q, 'rooted', False)); ob['wings'] = str(getattr(q, 'wings', ''))
        obs.append(ob)
    return obs


def tree(obs):
    V, F, n = [], [], 0
    for o in obs:
        M = o.matrix_world; V += [M @ v.co for v in o.data.vertices]; F += [[i + n for i in p.vertices] for p in o.data.polygons]; n = len(V)
    return BVHTree.FromPolygons(V, F)


def breast(body, K, obs):
    """See horse.conform and hair.dock."""
    n = horse.conform(body, tree([o for o in obs if o.name.startswith(('T_peytral', 'T_lame_edge', 'T_cloth'))]), K, lambda K, P: tack.chest_mix(K, P[:, 0]), legs=.8)
    m = horse.conform(body, tree([o for o in obs if o.name.startswith('T_crinet')]), K, tack.crinet_mix, 1.95, -.46, room=.007)
    k = horse.conform(body, tree([o for o in obs if o.name.startswith('T_flanchard2')]), K, tack.flank_mix, zone=lambda P: horse.ss(-.02, .10, P[:, 1]) * horse.ss(.46, .32, P[:, 1])); print('CONFORM', n, m, k, 'DOCK', hair.dock(body, K))


def main():
    args = sys.argv[sys.argv.index('--') + 1:]; out = args[0]; f.LOD[0] = float(args[1]) if len(args) > 1 else 1.0
    arm = bpy.data.objects['WH_Rig']; body = bpy.data.objects['WH_Body']
    horse.destrier(body, arm); T = body_target(body); K = horse.Skin(body, arm)
    parts = tack.build(T); atlas = pack_all(); horse.slim(body)
    for a, v in atlas.items():
        print('ATLAS', a, round(v['density']), 'px/m', len(v['rect']), 'islands')
    coll = bpy.data.collections.new('Tack'); bpy.context.scene.collection.children.link(coll)
    obs = make_objects(parts, K, arm, atlas, coll); breast(body, K, obs)
    old = bpy.data.objects.get('WH_Hair')
    if old:
        bpy.data.objects.remove(old)
    h = hair.build(T, K); coll.objects.link(h); h.parent = arm; h.modifiers.new('Armature', 'ARMATURE').object = arm; obs.append(h)
    cnt = {}
    for o in obs:
        m = o.data.materials[0].name; cnt[m] = cnt.get(m, 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
    top = sorted(obs, key=lambda o: -len(o.data.polygons))[:14]
    print('TRIS', cnt, sum(cnt.values())); print('BIG', [(o.name, len(o.data.polygons)) for o in top])
    json.dump(atlas, open(os.path.splitext(out)[0] + '.atlas.json', 'w'), indent=0)
    bpy.ops.wm.save_as_mainfile(filepath=out, compress=False)


if __name__ == '__main__':
    main()
