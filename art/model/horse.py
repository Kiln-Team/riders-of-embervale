"""The horse under the tack: the CC0 body at 1.27 scale, made heavier (neck, chest, legs, hooves), and weight helpers."""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree

from forge import ss, Target


def coords(ob):
    a = np.empty(len(ob.data.vertices) * 3); ob.data.vertices.foreach_get('co', a)
    return a.reshape(-1, 3)


def put(ob, a):
    ob.data.vertices.foreach_set('co', np.asarray(a, float).ravel()); ob.data.update()


def weights(ob):
    names = [g.name for g in ob.vertex_groups]; W = np.zeros((len(ob.data.vertices), len(names)))
    for v in ob.data.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    s = W.sum(1, keepdims=True); W /= np.maximum(s, 1e-9)
    return names, W


def destrier(ob, arm):
    """A heavier frame: thicker crest and neck, broader chest, more bone in the legs, bigger hooves. Joints and barrel stay where they are."""
    P = coords(ob); P0 = P.copy(); names, W = weights(ob); ix = {n: i for i, n in enumerate(names)}
    bones = arm.data.bones

    def seg(b, l=None):
        a = np.array(bones[b].head_local); t = np.array(bones[b].tail_local)
        return a, t

    legs = [('upper_arm_%s_001', 'forearm_%s', 1.03), ('forearm_%s', 'forearm_%s_001', 1.08), ('forearm_%s_001', 'forefoot_%s', 1.21), ('forefoot_%s', 'forefoot_%s_001', 1.36),
            ('forefoot_%s_001', 'f_toe_%s', 1.36), ('f_toe_%s', 'f_hoof_%s', 1.31), ('f_hoof_%s', None, 1.23),
            ('lower_leg_%s', 'lower_leg_%s_001', 1.05), ('lower_leg_%s_001', 'hind_foot_%s', 1.15), ('hind_foot_%s', 'hind_foot_%s_001', 1.29), ('hind_foot_%s_001', 'r_toe_%s', 1.33),
            ('r_toe_%s', 'r_hoof_%s', 1.29), ('r_hoof_%s', None, 1.23)]
    D = np.zeros_like(P)
    for s in 'LR':
        for a, b, k in legs:
            a = a % s
            if a not in ix:
                continue
            w = W[:, ix[a]]; m = w > 1e-4
            h = np.array(bones[a].head_local); t = np.array(bones[b % s].head_local) if b else h + np.array([0, -.08, -.10])
            ax = (t - h) / np.linalg.norm(t - h); q = P0[m] - h; along = (q @ ax)[:, None] * ax; rad = q - along
            if b is None:
                rad = q.copy(); rad[:, 2] *= 0.0
            D[m] += rad * (k - 1) * w[m][:, None]
    P = P + D
    # neck: broader, with an arched crest
    neck = sum(W[:, ix[n]] for n in ix if n.startswith('neck_') or n.startswith('mane_'))
    x, y, z = P0.T
    along = np.clip((-y - 0.75) / 0.75, 0, 1)                     # 0 withers .. 1 poll
    k = neck * ss(0, .22, along) * ss(1.06, .80, along)
    P[:, 0] += x * 0.17 * k
    crest_y = np.array([-.55, -.75, -.95, -1.15, -1.35, -1.5, -1.62]); crest_z = np.empty(7)
    for i, cy in enumerate(crest_y):
        m = (abs(y - cy) < .05) & (abs(x) < .05); crest_z[i] = z[m].max() if m.any() else 2.1
    dep = np.interp(-y, -crest_y, crest_z) - z                    # depth below the crest line
    up = k * ss(.26, .0, dep) * np.sin(np.pi * np.clip(along, 0, 1)) ** .8
    P[:, 2] += up * .040; P[:, 1] += up * .012
    # chest and shoulders forward and out
    c = ss(-.80, -1.10, y) * ss(1.30, 1.50, z) * ss(1.95, 1.72, z)
    P[:, 0] += x * .07 * c; P[:, 1] -= .022 * c
    # jaw and cheek a little deeper
    put(ob, P)
    return P


def slim(ob):
    """Make room under the armour: the haunch and shoulder are drawn in where plates and cloth hide them. Call it after the tack is shaped."""
    P = coords(ob); x, y, z = P.T; ax = np.abs(x); m = np.zeros(len(P), bool)
    for p in ob.data.polygons:
        if p.material_index == 0:
            m[list(p.vertices)] = True
    rear = ss(1.05, 1.36, z) * ss(2.02, 1.84, z) * ss(.30, .52, y) * ss(.14, .30, ax)
    P[:, 0] -= np.sign(x) * rear * .098 * m; P[:, 1] -= .055 * rear * ss(.75, .95, y) * m; P[:, 1] += .030 * rear * ss(.55, .40, y) * m
    front = ss(1.24, 1.46, z) * ss(1.96, 1.80, z) * ss(-.50, -.66, y) * ss(.10, .26, ax); P[:, 0] -= np.sign(x) * front * .040 * m; P[:, 1] += .022 * front * ss(-.95, -1.10, y) * m
    barrel = ss(1.36, 1.46, z) * ss(1.95, 1.80, z) * (1 - ss(-.50, -.66, y)) * (1 - ss(.30, .52, y)) * ss(.16, .30, ax); P[:, 0] -= np.sign(x) * barrel * .018 * m
    put(ob, P)


def conform(ob, cover, K, want, low=1.20, back=-.62, legs=0., room=0., zone=None):
    """The coat under the armour goes along with the armour, not with the forelegs or the bending neck: otherwise every long stride pushes it out through the plate.
    `cover` is a BVH of the pieces above it, `want` their weights. Fades out towards the rim of the armour and towards the leg.
    `room`: how much deeper the covered coat goes, in metres. `zone`: where it works (0 to 1 per point) instead of the front of the horse."""
    P = coords(ob); me = ob.data; n = len(P); cov = np.zeros(n); front = zone(P) if zone else ss(back, back - .16, P[:, 1]) * ss(low, low + .16, P[:, 2])
    N = np.empty(n * 3); me.vertices.foreach_get('normal', N); N = N.reshape(-1, 3)
    for i in np.nonzero(front > 0)[0]:
        cov[i] = cover.ray_cast(Vector(P[i] - N[i] * .01), Vector(N[i]), .16)[0] is not None
    E = np.array([e.vertices[:] for e in me.edges]); deg = np.maximum(np.bincount(E.ravel(), minlength=n), 1); c = cov.copy()
    for _ in range(3):
        c = .5 * c + .5 * (np.bincount(E[:, 0], c[E[:, 1]], n) + np.bincount(E[:, 1], c[E[:, 0]], n)) / deg
    a = np.clip(1.8 * c - .8, 0, 1) * front
    a = np.maximum(a, legs * ss(.96, 1.40, P[:, 2]) * ss(1.62, 1.50, P[:, 2]) * ss(-.62, -.92, P[:, 1]))     # the top of the forelegs lags behind the leg, a little more with every centimetre up: it slides under the lames instead of through them
    names, W = weights(ob); t = np.zeros_like(W); g = want(K, P)
    if room:
        put(ob, P - N * (room * a)[:, None])
    for i, nm in enumerate(names):
        t[:, i] = g[:, K.ix[nm]]
    A = W * (1 - a)[:, None] + t * a[:, None]
    for i in np.nonzero(a > .01)[0]:
        o = set(np.argsort(-A[i], kind='stable')[:4].tolist()); w = np.array([A[i, j] if j in o and A[i, j] > .01 else 0 for j in range(len(names))]); w /= w.sum()
        for j in np.nonzero((W[i] > 0) | (w > 0))[0]:
            if w[j] > 0:
                ob.vertex_groups[int(j)].add([int(i)], float(w[j]), 'REPLACE')
            else:
                ob.vertex_groups[int(j)].remove([int(i)])
    return int((a > .5).sum())


def body_only(ob, slots=(0,)):
    """(V, F) of the coat faces, once subdivided for smooth rays."""
    me = ob.data.copy(); bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index not in slots], context='FACES')
    t = bpy.data.objects.new('tmp_sub', me); bm.to_mesh(me); bm.free(); bpy.context.scene.collection.objects.link(t)
    m = t.modifiers.new('s', 'SUBSURF'); m.levels = 1
    dg = bpy.context.evaluated_depsgraph_get(); e = t.evaluated_get(dg).to_mesh()
    V = [v.co[:] for v in e.vertices]; F = [p.vertices[:] for p in e.polygons]
    bpy.data.objects.remove(t)
    return V, F


class Skin:
    """Weights for the tack, taken from the body or given by joint."""

    def __init__(self, body, arm):
        self.names, self.W = weights(body); self.P = coords(body)
        keep = np.zeros(len(self.P), bool)
        for p in body.data.polygons:
            if p.material_index == 0:
                keep[list(p.vertices)] = True
        self.sel = np.nonzero(keep)[0]
        kd = KDTree(len(self.sel))
        for i, j in enumerate(self.sel):
            kd.insert(Vector(self.P[j]), i)
        kd.balance(); self.kd = kd
        for n in arm.data.bones:
            if n.name not in self.names:
                self.names.append(n.name)
        self.W = np.pad(self.W, ((0, 0), (0, len(self.names) - self.W.shape[1])))
        self.ix = {n: i for i, n in enumerate(self.names)}
        self.B = {b.name: np.array(b.matrix_local) for b in arm.data.bones}

    def near(self, V, k=6, allow=None):
        """Inverse-distance blend of the nearest body weights."""
        out = np.zeros((len(V), len(self.names)))
        for i, p in enumerate(V):
            q = self.kd.find_n(Vector(p), k); w = self.W[[self.sel[j] for _, j, _ in q]] / (np.array([d for *_, d in q]) + 1e-3)[:, None]; out[i] = np.add.accumulate(w, 0)[-1]          # added one after the other, as a loop does
        if allow is not None:
            m = np.array([any(n.startswith(a) for a in allow) for n in self.names]); out = out * m
        s = out.sum(1, keepdims=True)
        lost = np.nonzero(s[:, 0] < 1e-6)[0]
        if len(lost):                                    # none of the nearest vertices has an allowed joint: look further
            if k > 3000:
                raise ValueError(f'no weights near {np.asarray(V)[lost[0]]}')
            out[lost] = self.near(np.asarray(V)[lost], k * 5, allow); s = out.sum(1, keepdims=True)
        return out / s

    def one(self, V, **j):
        out = np.zeros((len(V), len(self.names)))
        for n, w in j.items():
            out[:, self.ix[n]] = w
        return out / out.sum(1, keepdims=True)

    def mean(self, V, k=6, allow=None):
        """One weight vector for the whole piece: it moves as one, and cannot bend."""
        w = self.near(V, k, allow).mean(0); o = np.argsort(-w, kind='stable'); w[o[4:]] = 0; w /= w.sum()
        return np.repeat(w[None], len(V), 0)

    def smooth(self, V, sigma, W, cut=3):
        """Low-pass weights over distance: a piece follows the body without its creases."""
        V = np.asarray(V); d2 = ((V[:, None] - V[None]) ** 2).sum(-1); K = np.exp(-d2 / (2 * sigma * sigma)); K /= K.sum(1, keepdims=True)
        return K @ W
