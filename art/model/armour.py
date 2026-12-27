"""The horse in one of the seven armours: blender -b warhorse_base.blend --python armour.py -- <armour> <level 0..3> <out.glb> <blend|-> <skeleton glb> [mane right|left]
<armour> is a file in armours/: t1 ... t7, or today (what the five horses of beta.1 wear), sample (today's plates on the way the new ones go), plain (the smallest one), bold (everything that stands off, hangs or swings).
NOWINGS=1 in the environment leaves out the parts marked wings=True.

The body is the tamed horse's (wild.py), the tack is the tack (tack.py: group 'tack'), and the armour's own file adds the rest:

  def build(T, K, S):   makes the pieces with forge.Part(name, 'AR_Main' or 'AR_Soft', skin, mirror=...). They are the ones for the level in forge.LOD[0].
      T  the coat as a target for rays (T.far, T.first, T.nearest; T.full has the dock too); over(T, 'pad', 'flap') is the coat with that tack on it
      K  weights: K.one(V, joint=1), K.near(V, 12, tack.RIB), ... and the ready ones in tack.py (skin_peytral, skin_crinet(k), skin_crupper(k), skin_skull, ...)
      S  the saddle's surfaces: S['F'] the flap, S['pommel'], S['cantle']
  FULL = True if cloth or plates cover the haunches AND the shoulders all the way down to the hem: the body beneath is drawn in up to 10 cm, as under today's armour. Never with a bare rump.
      The coat on breast and shoulder then goes along with the chest, but only where a piece lies on it that hangs on the trunk's joints itself (trunk() below); helmet and neck plates don't count.
  MANE = 'loose', 'armoured' (the thinner one that lies beside neck plates) or 'none' (tail, forelock and tufts stay; for a crest, a fur or feather mane in its place)
  Joints that hang, stream or turn by themselves (hang_tusk, hang_throat, stream, rear_poll, turn_head ...): armour_float.py. K.one(V, hang_throat=1)
  COLOURS = {'': {'AR_Main': dict(albedo=, normal=, orm=, glow=, tint=, kind=), ...}}      see mats.py
  finish(body, K, obs)  if there is something to mend at the end

What a part can say about itself (set it on the Part): hard = it must not bend (default: True for AR_Main unless you say False), hug = how much the coat under a hard piece goes with the piece
and not with the leg (0 to 1), room = how much deeper the coat lies there, in metres, loose = it is meant to mingle with what lies beneath: fur, plumes, fringe (default: True for AR_Soft unless you
say False), rooted = it grows out of the coat or out of another piece: horns, crystals, spikes (the check then doesn't take the coat round its foot for a fault), wings = True: it stands where a pegasus's wings grow or fold and can be left off; wings = 'cut': a flat sheet that may be cut open there."""
import importlib
import json
import os
import struct
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import armour_float
import build
import forge as f
import hair
import horse
import level
import tack
import wild
import wild_hair

PX = {'armour': 2048, 'soft': 1024}          # an armour's own file may say PX = {'soft': 2048}
SINK = (0, .008, .018, .034); REACH = (0, .020, .040, .060)          # REACH: how deep at most a coarse plate or cloth may cut into the coat, see tuck


def over(T, *names):
    """The coat with these pieces of tack on it, for rays: what lies over the saddle's pad must clear the pad."""
    V, F = [np.asarray([v[:] for v in T.V], float)], [tuple(q) for q in T.F]; n = len(V[0])
    for q in TACK:
        if q.name in names:
            P = np.concatenate(q.V); V.append(P); F += [tuple(i + n for i in g) for g in q.F]; n += len(P)
            if q.mirror:
                V.append(P * [-1, 1, 1]); F += [tuple(i + n for i in g[::-1]) for g in q.F]; n += len(P)
    t = f.Target(np.concatenate(V), F); t.full = t; return t


TACK = []


def layout(A, T, K):
    """Where each piece lies in the armour's pictures: always from the finest level."""
    f.LOD[0] = 1.0; f.PARTS.clear(); f.ISLANDS.clear(); A.build(T, K, tack.MADE); out = {}
    for a, px in {**PX, **getattr(A, 'PX', {})}.items():
        if not any(k[0] == a for k in f.ISLANDS):
            continue
        lo, hi = 100.0, 4000.0
        for _ in range(14):
            d = (lo + hi) / 2
            try:
                f.pack(a, px, d); lo = d
            except RuntimeError:
                hi = d
        r, _ = f.pack(a, px, lo * .995); out[a] = dict(px=px, density=lo * .995, rect={k: list(v) for k, v in r.items()}, size={k[1]: v for k, v in f.ISLANDS.items() if k[0] == a})
    return out, {k: list(v) for k, v in f.ISLANDS.items()}


def hug(body, K, obs, reach=.14):
    """The coat under a hard piece goes along with that piece instead of with the leg or the bending neck, and lies a little deeper: otherwise every long stride pushes it out through the plate.
    Fades out towards the piece's rim, so the coat that is seen beside it stays where it was. (horse.conform does the same for today's armour, zone by zone.)"""
    V, F, W, g, r, n = [], [], [], [], [], 0; names = [q.name for q in body.vertex_groups]
    for o in obs:
        if not o['hard'] or o['group'] != 'armour' or not o['hug'] or len(o.data.polygons) < 4:
            continue
        w = np.zeros((len(o.data.vertices), len(names))); ix = [names.index(q.name) if q.name in names else -1 for q in o.vertex_groups]
        for v in o.data.vertices:
            for q in v.groups:
                if ix[q.group] >= 0:
                    w[v.index, ix[q.group]] += q.weight
        V += [v.co[:] for v in o.data.vertices]; W.append(w); F += [tuple(i + n for i in p.vertices) for p in o.data.polygons]; g += [o['hug']] * len(o.data.polygons); r += [o['room']] * len(o.data.polygons); n += len(w)
    if not F:
        return 0
    W = np.concatenate(W); t = BVHTree.FromPolygons(V, F); P = horse.coords(body); m = len(P); me = body.data; N = np.empty(m * 3); me.vertices.foreach_get('normal', N); N = N.reshape(-1, 3)
    coat = np.zeros(m, bool); ids = [i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]
    for p in me.polygons:
        if p.material_index in ids:
            coat[list(p.vertices)] = True
    c, G, deep = np.zeros(m), np.zeros((m, len(names))), np.zeros(m)
    for i in np.nonzero(coat)[0]:
        h = t.ray_cast(Vector(P[i] - N[i] * .01), Vector(N[i]), reach)
        if h[0] is not None:
            G[i] = W[list(F[h[2]])].mean(0); G[i] /= max(G[i].sum(), 1e-9); c[i] = g[h[2]]; deep[i] = r[h[2]]
    E = np.array([e.vertices[:] for e in me.edges]); deg = np.maximum(np.bincount(E.ravel(), minlength=m), 1); mean = lambda x: (np.bincount(E[:, 0], x[E[:, 1]], m) + np.bincount(E[:, 1], x[E[:, 0]], m)) / deg
    for _ in range(3):                                # from plate to plate the pull changes softly
        G = .5 * G + .5 * np.stack([mean(G[:, k]) for k in range(len(names))], 1); deep = .5 * deep + .5 * mean(deep); c = .5 * c + .5 * mean(c)
    G /= np.maximum(G.sum(1, keepdims=True), 1e-9); a = np.clip(1.8 * c - .8, 0, 1); _, B = horse.weights(body); A = B * (1 - a)[:, None] + G * a[:, None]; horse.put(body, P - N * (deep * a)[:, None])
    for i in np.nonzero(a > .01)[0]:
        o = np.argsort(-A[i], kind='stable')[:4]; w = np.zeros(len(names)); w[o] = np.where(A[i, o] > .01, A[i, o], 0); w /= w.sum()
        for j in np.nonzero((B[i] > 0) | (w > 0))[0]:
            body.vertex_groups[int(j)].add([int(i)], float(w[j]), 'REPLACE') if w[j] > 0 else body.vertex_groups[int(j)].remove([int(i)])
    return int((a > .5).sum())


TRUNK = ('spine', 'chest', 'breast', 'shoulder', 'upper_arm', 'pelvis', 'thigh', 'skirt')


def trunk(obs):
    """For FULL: what lies on breast and barrel, face by face after the joints the piece itself hangs on, whatever it is called. Helmet and neck plates must not count: the coat below them would follow the chest,
    and ears and eyelids stretch down to the breast as soon as the horse grazes. (Below hard plates of head and neck the coat follows the plate: hug.)"""
    V, F, n, off = [], [], 0, []
    for o in obs:
        on = [q.name.startswith(TRUNK) for q in o.vertex_groups]; w = np.array([sum(q.weight for q in v.groups if on[q.group]) / max(sum(q.weight for q in v.groups), 1e-9) for v in o.data.vertices]); M = o.matrix_world
        G = [tuple(i + n for i in p.vertices) for p in o.data.polygons if w[list(p.vertices)].mean() > .5]; off += [o.name[2:]] if not G else []
        V += [M @ v.co for v in o.data.vertices]; F += G; n = len(V)
    print('FULL counts', len(F), 'faces on the trunk; not at all:', ', '.join(off) or 'nothing'); return BVHTree.FromPolygons(V, F)


HEAD = ('skull', 'head', 'jaw', 'ear', 'eye', 'lid', 'lip', 'nose', 'mouth', 'tongue', 'brow')
FEET = ('f_hoof', 'r_hoof', 'f_toe', 'r_toe', 'f_sole', 'r_sole', 'forefoot', 'hind_foot')


def tuck(body, worn, depth, reach, rounds=4):
    """For the coarser levels: where a coarse plate or cloth cuts through the round of the body, the coat there goes under it. level.sink only finds coat with a piece above it, this finds pieces that lie just below the coat and look outwards like it.
    Not under fur, feathers and horns: their roots belong in the coat. And not on the head: ears and eyelids are thinner than the way down.
    Nor on the feet: the coat's rim folds over the hoof, and inwards leads out there (found by l3). Anywhere else never deeper than a fifth of what the spot is thick: two passes from both sides must not meet in a thin leg."""
    V, F, n = [], [], 0
    for o in worn:
        if not o['loose'] and not o['rooted']:
            V += [o.matrix_world @ v.co for v in o.data.vertices]; F += [tuple(i + n for i in p.vertices) for p in o.data.polygons]; n = len(V)
    if not F:
        return 0
    t = BVHTree.FromPolygons(V, F); me = body.data; ids = [i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]; most = np.zeros(len(me.vertices)); spots = 0; face = {q.index for q in body.vertex_groups if q.name.startswith(HEAD + FEET)}; keep = np.array([sum(g.weight for g in v.groups if g.group in face) > .05 for v in me.vertices])
    me.update(); own = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons]); room = np.full(len(me.vertices), reach)
    for v in me.vertices:
        h = own.ray_cast(v.co - v.normal * .004, -v.normal, reach * 5); room[v.index] = min(reach, .2 * (h[3] + .004)) if h[0] is not None else reach
    for _ in range(rounds):
        me.update(); push = np.zeros(len(me.vertices)); P = [v.co.copy() for v in me.vertices]; N = [v.normal.copy() for v in me.vertices]
        for p in me.polygons:
            if p.material_index not in ids:
                continue
            v = list(p.vertices); m = len(v); c = p.center; q = [((c + P[v[i]] * 3) / 4, (v[i],)) for i in range(m)] + [((P[v[i]] + P[v[i - 1]]) / 2, (v[i], v[i - 1])) for i in range(m)] + [(c, v)]
            for x, on in q:
                h = t.ray_cast(x + p.normal * .001, -p.normal, reach)
                if h[0] is not None and abs(h[1].dot(p.normal)) > .4:
                    push[list(on)] = np.maximum(push[list(on)], h[3] + depth)
        push[keep] = 0; push = np.minimum(push, room - most); hit = push > .0005; most += push * hit; spots = max(spots, int(hit.sum()))
        if not hit.any():
            break
        for i in np.nonzero(hit)[0]:
            me.vertices[int(i)].co = P[i] - N[i] * push[i]
    me.update(); return spots


def make(name, lv, lies='right'):
    A = importlib.import_module('armours.' + name)
    if getattr(A, 'TODAY', False):
        return level.make(lv)
    L = wild.LEVELS[lv]; arm = bpy.data.objects['WH_Rig']; body = bpy.data.objects['WH_Body']; coll = bpy.data.collections.new('Worn'); bpy.context.scene.collection.children.link(coll)
    armour_float.bones(arm); atlas, size = wild.layout(body, arm); wild.frame(body, arm); T = build.body_target(body); K = horse.Skin(body, arm)
    f.LOD[0] = L['k']; tack.build(T); f.ISLANDS.clear(); f.ISLANDS.update(size); build.fit(f.PARTS, size); worn = [q for q in f.PARTS if q.group == 'tack']; TACK[:] = worn; obs = build.make_objects(worn, K, arm, atlas, coll)
    own, room = layout(A, T, K); f.LOD[0] = L['k']; f.PARTS.clear(); f.ISLANDS.clear(); A.build(T, K, tack.MADE); f.ISLANDS.clear(); f.ISLANDS.update(room); build.fit(f.PARTS, room)
    if os.environ.get('NOWINGS'):
        gone = [q for q in f.PARTS if getattr(q, 'wings', '') is True]; f.PARTS[:] = [q for q in f.PARTS if q not in gone]; print('WINGS left out:', ', '.join(q.name for q in gone) or 'nothing')
    for q in f.PARTS:
        q.group = 'armour'; q.hard = getattr(q, 'hard', q.mat == 'AR_Main'); q.loose = getattr(q, 'loose', q.mat == 'AR_Soft')
    worn = build.make_objects(f.PARTS, K, arm, own, coll); atlas = {**atlas, **own}
    if getattr(A, 'FULL', False):                     # the haunch and the shoulder are drawn in where nobody sees them, and the top of the foreleg lags behind the leg: without it every stride pushes the coat out through the cloth
        horse.slim(body); horse.conform(body, trunk(worn), K, lambda K, P: tack.chest_mix(K, P[:, 0]), legs=.8)
    print('HUG', hug(body, K, worn), 'points of the coat go with the armour'); hair.dock(body, K)
    if getattr(A, 'MANE', 'loose') == 'none':
        wild_hair.mane = hair.under_reins = lambda *a, **k: None
    old = bpy.data.objects.get('WH_Hair'); bpy.data.objects.remove(old) if old else None
    hs = [hair.build(T, K)] if getattr(A, 'MANE', 'loose') == 'armoured' else wild_hair.build(T, K, lies, reins=True); [coll.objects.link(h) for h in hs]
    if hasattr(A, 'finish'):
        A.finish(body, K, worn)
    if lv:                                            # big coarse faces must not cut through the piece above
        coat = [i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]; hard, soft = [o for o in worn if o['hard']], [o for o in worn if not o['hard'] and o.data.materials[0].name.startswith('AR_Main')]; level.sink(body, build.tree(worn), SINK[lv] * .9, slot=coat)
        for o in soft:
            level.sink(o, build.tree(hard), SINK[lv]) if hard else None
        print('TUCK', lv, tuck(body, worn, SINK[lv] * .5, REACH[lv]), 'points of the coat go under a piece that cut into it')
    mouth = level.split(body, ['WH_Mouth'])
    if L['mouth']:
        level.thin(mouth, L['mouth'])
    else:
        bpy.data.objects.remove(mouth); mouth = None
    if lv > 1:                                        # and far off nobody looks under it
        print('CUT', level.hidden(body, build.tree([o for o in worn + obs if not o.name.startswith(('T_reins', 'T_stirrup', 'T_leathers'))] + [body]), .6, 2, slot=[i for i, s in enumerate(body.material_slots) if s.material.name.startswith('WH_Coat')]))
    hoof = level.split(body, ['WH_Hoof']) if lv == 2 else None
    if hoof:
        level.thin(hoof, .5)
    level.thin(body, L['body'])
    if lv:
        print('TUCK', lv, tuck(body, worn, SINK[lv] * .25, REACH[lv]), 'more after thinning')
    return [o for o in (body, hoof, mouth, *hs, *obs, *worn) if o], K, arm, atlas


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; lv = int(a[1]); obs, K, arm, atlas = make(a[0], lv, a[5] if len(a) > 5 else 'right'); b = open(a[4], 'rb').read(); J = json.loads(b[20:20 + struct.unpack('<I', b[12:16])[0]]); joints = {J['nodes'][n]['name']: i for i, n in enumerate(J['skins'][0]['joints'])}
    for q, x in armour_float.JOINTS.items():          # as long as models/warhorse.glb doesn't have them (art/anim/armour_joints.py), a piece on one of them stands still on its parent
        joints.setdefault(q, joints[x[0]])
    info = level.glb(level.gather(obs, joints), a[4], a[2]); own = {k: v[0] for k, v in info.items() if k.startswith('AR_')}; print('LEVEL', a[0], lv, 'triangles', sum(t for t, _ in info.values()), 'armour', sum(own.values()), info)
    if a[3] != '-':
        json.dump(atlas, open(os.path.splitext(a[3])[0] + '.atlas.json', 'w'), indent=0)
        for o in obs:
            o.parent = arm
            if not any(m.type == 'ARMATURE' for m in o.modifiers):
                o.modifiers.new('Armature', 'ARMATURE').object = arm
        for k, v in atlas.items():
            print('ATLAS', k, v['px'], 'px', round(v['density']), 'px/m', len(v['rect']), 'pieces')
        bpy.ops.wm.save_as_mainfile(filepath=a[3], compress=False)


if __name__ == '__main__':
    main()
