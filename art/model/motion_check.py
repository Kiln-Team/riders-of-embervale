"""Play every clip and measure: blender -b <t0.blend> --python motion_check.py -- [clips.glb|folder|-] [samples] [clip,...]
A folder holds <clip>.npz files (M: frames x joints x 4 x 4, how far each joint has moved from the bind pose, in glTF space; names: joints); "-" is the clips in the blend.
Plates: how far a steel part is from moving as one solid (mm). Poke: how deep the coat comes through cloth and tack, and the cloth through steel (mm, share of covered points)."""
import glob
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree


def still(rig):
    """Every joint back in its place: a clip says nothing of a joint that stands as in the skeleton (art/anim/smaller.py), and Blender would leave it as the clip before had it."""
    for b in rig.pose.bones:
        b.matrix_basis = Matrix()


def load(clips):
    if os.path.isdir(clips):
        C = np.array([[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1.]]); out = {}
        for f in sorted(glob.glob(os.path.join(clips, '*.npz'))):
            z = np.load(f)
            if 'M' in z and z['M'].ndim == 4 and z['names'].ndim == 1 and 'skirt_fl' in z['names'].tolist():
                out[os.path.basename(f)[:-4]] = {str(n): C @ z['M'][:, i] @ C.T for i, n in enumerate(z['names'])}
        return out
    if clips != '-':
        old = set(bpy.data.actions); keep = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=clips); new = [a for a in bpy.data.actions if a not in old]
        for o in [o for o in bpy.data.objects if o not in keep]:
            bpy.data.objects.remove(o)
        return {a.name.split('.')[0]: a for a in new}
    return {a.name: a for a in bpy.data.actions if '.' not in a.name}


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; clips = load(a[0] if a else '-'); ns = int(a[1]) if len(a) > 1 else 5; only = a[2].split(',') if len(a) > 2 else sorted(clips)
    r = bpy.data.objects['WH_Rig']; r.data.pose_position = 'POSE'; sc = bpy.context.scene; bn = [b.name for b in r.data.bones]; ix = {n: i for i, n in enumerate(bn)}; rest = np.linalg.inv(np.array([np.array(b.matrix_local) for b in r.data.bones]))
    obs = [o for o in bpy.data.objects if o.type == 'MESH' and (o.name.startswith('T_') or o.name in ('WH_Body', 'WH_Hair'))]; S = {}
    for o in obs:
        for m in o.modifiers:
            m.show_viewport = False
        me = o.data; P = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', P); W = np.zeros((len(me.vertices), len(bn))); g = [ix.get(v.name) for v in o.vertex_groups]; N = np.empty(len(P)); me.vertices.foreach_get('normal', N)
        for v in me.vertices:
            for q in v.groups:
                if g[q.group] is not None:
                    W[v.index, g[q.group]] = q.weight
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9); use = np.nonzero(W.any(0))[0]; S[o.name] = dict(P=P.reshape(-1, 3), N=N.reshape(-1, 3), W=W[:, use], use=use, F=[tuple(p.vertices) for p in me.polygons], mat=me.materials[0].name.split('.')[0], mi=[p.material_index for p in me.polygons])
        o.hide_viewport = True
    def skin(s, M):
        T = np.einsum('vb,bij->vij', s['W'], M[s['use']]); return np.einsum('vij,vj->vi', T[:, :3, :3], s['P']) + T[:, :3, 3], np.einsum('vij,vj->vi', T[:, :3, :3], s['N'])
    def bvh(names, Q):
        V, F, n = [], [], 0
        for k in names:
            V.append(Q[k][0]); F += [tuple(i + n for i in f) for f in S[k]['F']]; n += len(Q[k][0])
        return BVHTree.FromPolygons(np.concatenate(V).tolist(), F)
    steel = [k for k in S if S[k]['mat'] == 'WH_Steel']; over = [k for k in S if k.startswith('T_') and not k.startswith(('T_reins', 'T_stirrup', 'T_leathers', 'T_bit', 'T_shank', 'T_headstall', 'T_buckle'))]; plates = [k for k in over if S[k]['mat'] == 'WH_Steel']
    coat = sorted({i for f, m in zip(S['WH_Body']['F'], S['WH_Body']['mi']) if m == 0 for i in f}); I = np.eye(4)[None].repeat(len(bn), 0); Q0 = {k: skin(S[k], I) for k in S}; t_all, t_pl = bvh(over, Q0), bvh(plates, Q0)
    def covered(P, N, t, reach):
        return [i for i in range(len(P)) if t.ray_cast(Vector(P[i]) + Vector(N[i]) * .001, Vector(N[i]), reach)[0] is not None]
    cb = [coat[i] for i in covered(Q0['WH_Body'][0][coat], Q0['WH_Body'][1][coat], t_all, .10)]; cb = cb[::max(1, len(cb) // 1500)]
    P, N = Q0['T_cloth']; out = np.stack([P[:, 0], 0 * P[:, 0], P[:, 2] - 1.5], 1); N = N * np.sign((N * out).sum(1).mean()); S['T_cloth']['N'] = S['T_cloth']['N'] * np.sign((S['T_cloth']['N'] * out).sum(1).mean()); Q0['T_cloth'] = skin(S['T_cloth'], I)
    cc = covered(*Q0['T_cloth'], t_pl, .10); cc = cc[::max(1, len(cc) // 1200)]
    worst = {}; lo, hi = np.full(3, 9.), np.full(3, -9.)
    for c in only:
        act = clips[c]; pr = []
        if isinstance(act, dict):
            s, e = 0, len(act['root']) - 1
        else:
            still(r); r.animation_data_create(); r.animation_data.action = act; s, e = act.frame_range
            if len(act.slots):
                r.animation_data.action_slot = act.slots[0]
        bend, pk, pc = {}, [], []
        for t in np.linspace(0, 1, ns, endpoint=c in ('death', 'fall')):
            x = s + (e - s) * t
            if isinstance(act, dict):
                M = np.array([act[n][round(x)] for n in bn])
            else:
                sc.frame_set(int(x), subframe=float(x % 1)); M = np.array([np.array(r.pose.bones[n].matrix) for n in bn]) @ rest
            Q = {k: skin(S[k], M) for k in S if k != 'WH_Hair'}
            for k in Q:
                lo[:] = np.minimum(lo, Q[k][0].min(0)); hi[:] = np.maximum(hi, Q[k][0].max(0))
            H = skin(S['WH_Hair'], M); P, N = Q['T_reins']; tr = bvh([k for k in S if k.startswith(('T_crinet', 'WH_Body'))] + ['WH_Hair'], {**Q, 'WH_Hair': H}); out = [i for i in range(len(P)) if Q0['T_reins'][1][i] @ [np.sign(Q0['T_reins'][0][i][0]), 0, .3] > .5]
            pr.append((sum(tr.ray_cast(Vector(P[i]) + Vector(N[i]).normalized() * .001, Vector(N[i]).normalized(), .08)[0] is not None for i in out) / max(1, len(out)) * 100, round(float(t), 2)))
            for k in steel:
                A, B = Q0[k][0], Q[k][0]
                for side in (1, -1):
                    m = A[:, 0] * side >= -1e-6
                    if m.sum() < 8 or (side < 0 and (A[:, 0] > 1e-6).all()):
                        continue
                    a0, b0 = A[m] - A[m].mean(0), B[m] - B[m].mean(0); U, _, Vt = np.linalg.svd(a0.T @ b0); d = np.sign(np.linalg.det(U @ Vt)); Rm = U @ np.diag([1, 1, d]) @ Vt; res = np.linalg.norm(a0 @ Rm - b0, axis=1).max() * 1000; bend[k] = max(bend.get(k, 0), res)
            for idx, key, tr, acc in ((cb, 'WH_Body', bvh(over, Q), pk), (cc, 'T_cloth', bvh(plates, Q), pc)):
                P, N = Q[key]; bad = []
                for i in idx:
                    n = Vector(N[i]).normalized(); p = Vector(P[i])
                    if tr.ray_cast(p + n * .0005, n, .30)[0] is None:
                        h = tr.ray_cast(p, -n, .08)
                        if h[0] is not None:
                            bad.append((h[3] * 1000, i))
                acc.append((len(bad) / max(1, len(idx)) * 100, max(bad)[0] if bad else 0, round(float(t), 2), [round(float(v), 2) for v in Q0[key][0][max(bad)[1]]] if bad else None))
        b = sorted(bend.items(), key=lambda q: -q[1])[:3]; k1, k2 = max(pk, key=lambda q: q[0] * q[1]), max(pc, key=lambda q: q[0] * q[1])
        print(f"MOVE {c:13s} bend " + ' '.join(f'{k[2:]}={v:.1f}' for k, v in b) + f" | coat {k1[0]:.1f}% {k1[1]:.0f}mm t={k1[2]} at {k1[3]} | cloth {k2[0]:.1f}% {k2[1]:.0f}mm t={k2[2]} at {k2[3]} | reins hidden {max(pr)[0]:.1f}% t={max(pr)[1]}", flush=True)
        for k, v in bend.items():
            worst[k] = max(worst.get(k, 0), v)
    print('BOUNDS gltf min', [round(float(v), 2) for v in (lo[0], lo[2], -hi[1])], 'max', [round(float(v), 2) for v in (hi[0], hi[2], -lo[1])])
    print('WORST', {k[2:]: round(float(v), 1) for k, v in sorted(worst.items(), key=lambda q: -q[1])[:14]}, 'points', len(cb), len(cc))


if __name__ == "__main__":
    main()
