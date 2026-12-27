"""Find the weights of the six neck plates: blender -b <built.blend> --python fit_crinet.py -- <clips.glb>
Each plate is stiff (one set of weights for steel, rim and rivets). Over the poses that bend the neck most it must stay on the coat and keep its overlap with the next plate. The last few millimetres are left to horse.conform: the coat under a plate goes along with it.
Prints the table for tack.CRINET_W."""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import motion_check

POSES = [('idle_graze', .38), ('idle_graze', .12), ('rear', .38), ('rear', .6), ('gallop', .1), ('gallop', .6), ('canter', .3), ('jump', .5), ('idle_look', .25), ('idle_look', .62), ('turn_left', .12), ('death', .7), ('kick', .38)]
JOINTS = ['spine_006', 'neck_002', 'neck_001', 'neck_003', 'neck_004', 'neck_005']


def main():
    clips = motion_check.load(sys.argv[sys.argv.index('--') + 1]); r = bpy.data.objects['WH_Rig']; r.data.pose_position = 'POSE'; bn = [b.name for b in r.data.bones]; ix = {n: i for i, n in enumerate(bn)}; J = [j for j in JOINTS if j in ix]
    rest = np.linalg.inv(np.array([np.array(b.matrix_local) for b in r.data.bones]))

    def pose(c, t):
        a = clips[c]; motion_check.still(r); r.animation_data_create(); r.animation_data.action = a
        if len(a.slots):
            r.animation_data.action_slot = a.slots[0]
        s, e = a.frame_range; x = s + (e - s) * t; bpy.context.scene.frame_set(int(x), subframe=float(x % 1)); return np.array([np.array(r.pose.bones[n].matrix) for n in bn]) @ rest

    def mesh(o):
        P = np.array([v.co[:] for v in o.data.vertices]); W = np.zeros((len(P), len(bn))); g = [ix.get(v.name) for v in o.vertex_groups]
        for v in o.data.vertices:
            for q in v.groups:
                if g[q.group] is not None:
                    W[v.index, g[q.group]] = q.weight
        return P, W / np.maximum(W.sum(1, keepdims=True), 1e-9), [tuple(p.vertices) for p in o.data.polygons]
    P, W, F = mesh(bpy.data.objects['WH_Body']); keep = (P[:, 1] < -.35) & (P[:, 2] > 1.7); F = [f for f in F if keep[list(f)].all()]; D = []
    for c, t in POSES:
        M = pose(c, t); T = np.einsum('vb,bij->vij', W, M); D.append((M[[ix[j] for j in J]], BVHTree.FromPolygons((np.einsum('vij,vj->vi', T[:, :3, :3], P) + T[:, :3, 3]).tolist(), F)))
    tree = BVHTree.FromPolygons(P.tolist(), F); near = lambda t, p: (lambda h: (Vector(p) - h[0]).dot(h[1]) * 1000)(t.find_nearest(Vector(p)))
    pl = []; w = []
    for k in range(6):
        p, q, _ = mesh(bpy.data.objects[f'T_crinet{k}']); pl.append(p[::4]); a = q[0][[ix[j] for j in J]]; w.append(a / a.sum())
    r0 = [np.array([near(tree, p) for p in q]) for q in pl]
    pair = []                                               # neighbours: points that lie on each other at rest
    for k in range(5):
        d = np.linalg.norm(pl[k][:, None] - pl[k + 1][None], axis=-1); i = np.nonzero(d.min(1) < .035)[0]; pair.append((pl[k][i], pl[k + 1][d.argmin(1)[i]]))
    at = lambda p, a, M: (lambda T: p @ T[:3, :3].T + T[:3, 3])(np.einsum('b,bij->ij', a, M))

    def coat(k, a):
        lo, up = [], []
        for M, t in D:
            d = np.array([near(t, p) for p in at(pl[k], a, M)]); lo.append((d - np.minimum(r0[k], 8)).min()); up.append((d - r0[k]).max())
        return np.array(lo), np.array(up)

    def slip(k, a, b):
        return np.array([np.linalg.norm(at(pair[k][0], a, M) - at(pair[k][1], b, M) - (pair[k][0] - pair[k][1]), axis=1).max() * 1000 for M, _ in D])

    def cost(k, a):
        lo, up = coat(k, a); s = [slip(k, a, w[k + 1])] if k < 5 else []; s += [slip(k - 1, w[k - 1], a)] if k else []
        return (np.maximum(-lo - 4, 0) ** 2).sum() * 2 + (np.maximum(up - 15, 0) ** 2).sum() * .3 + sum((np.maximum(x - 20, 0) ** 2).sum() for x in s) * .4

    def show(t):
        for k in range(6):
            lo, up = coat(k, w[k]); print(t, k, 'into the coat', round(float(max(0, -lo.min())), 1), 'off it', round(float(up.max()), 1), 'slip to next', round(float(slip(k, w[k], w[k + 1]).max()), 1) if k < 5 else '-', flush=True)
    show('BEFORE'); rng = np.random.default_rng(3)
    for step in (.30, .20, .12, .07, .04):
        for k in range(6):
            c = cost(k, w[k])
            for _ in range(40):
                a = np.maximum(w[k] + rng.normal(0, step, len(J)) * (rng.random(len(J)) < .5), 0); a[np.argsort(-a)[4:]] = 0; a[a < .03] = 0
                if a.sum() > 0:
                    a /= a.sum(); x = cost(k, a)
                    if x < c:
                        c, w[k] = x, a
    show('AFTER')
    print('CRINET_W = (' + ', '.join('dict(' + ', '.join(f'{j}={v:.2f}' for j, v in zip(J, a) if v > .004) + ')' for a in w) + ')')


main()
