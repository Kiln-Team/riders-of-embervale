"""The horse without armour, on the same skeleton: blender -b warhorse_base.blend --python wild.py -- <level 0..3> <out.glb> <blend|-> <skeleton glb> [how the mane lies] [tack]
Wild it wears nothing; tamed it has its tack: saddle, bridle, reins and stirrups (tack.py: GROUPS).
The body is the war horse's own; it has less of the destrier's weight, nothing is drawn in under armour, and every weight is the body's own.
After it, on the finished files: leg_order.py and jaw.py."""
import json
import os
import struct
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy
import numpy as np

import build
import forge as f
import hair
import horse
import level
import tack
import wild_hair
from forge import ss

#        hair, body, mouth: how much is kept
LEVELS = [dict(k=1.0, body=1.0, mouth=.10), dict(k=.54, body=.55, mouth=.03), dict(k=.32, body=.27, mouth=.0), dict(k=.09, body=.095, mouth=.0)]
HEAVY = (.85, .55)               # share of the destrier's extra weight in neck and chest, and in the legs


def smooth(P, me, on, times):
    """Even out the points in `on` (0 to 1) towards the mean of their neighbours."""
    E = np.array([e.vertices[:] for e in me.edges]); n = len(P); deg = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
    for _ in range(times):
        S = np.stack([np.bincount(E[:, 0], P[E[:, 1], c], n) + np.bincount(E[:, 1], P[E[:, 0], c], n) for c in range(3)], 1) / deg; P = P + (S - P) * on[:, None] * .5
    return P


def frame(body, arm):
    """Between the lean horse the model began as and the destrier; a grass belly; the sheath lies flat."""
    P0 = horse.coords(body); horse.destrier(body, arm); P1 = horse.coords(body); up = ss(1.15, 1.45, P0[:, 2])[:, None]; P = P0 + (P1 - P0) * (HEAVY[1] + (HEAVY[0] - HEAVY[1]) * up); x, y, z = P.T
    belly = ss(-.55, -.10, y) * ss(.62, .22, y) * ss(1.62, 1.22, z); P[:, 2] -= .040 * belly; P[:, 0] += x * .075 * ss(-.60, -.10, y) * ss(.60, .20, y) * ss(1.95, 1.60, z) * ss(1.10, 1.30, z)
    on = ss(.16, .09, np.abs(x)) * ss(.02, .14, y) * ss(.60, .46, y) * ss(1.46, 1.36, z); P = smooth(P, body.data, on, 90); horse.put(body, P)


def layout(body, arm):
    """Where each piece of the tack lies in its texture: worked out on the destrier, whose textures these are."""
    P = horse.coords(body); horse.destrier(body, arm); f.LOD[0] = 1.0; tack.build(build.body_target(body)); atlas = build.pack_all(); size = {k: list(v) for k, v in f.ISLANDS.items()}; horse.put(body, P); return atlas, size


def make(lv, lies='right', wears=()):
    L = LEVELS[lv]; arm = bpy.data.objects['WH_Rig']; body = bpy.data.objects['WH_Body']; atlas, size = layout(body, arm) if wears else (None, None); frame(body, arm); T = build.body_target(body); K = horse.Skin(body, arm); f.LOD[0] = L['k']; on = []
    if wears:
        tack.GIRTH[0], tack.BARE_HEAD[0] = 12, True; tack.build(T); tack.GIRTH[0], tack.BARE_HEAD[0] = -8, False
        for q in f.PARTS:
            if q.name.startswith('girth'):                     # nothing lies over it here: it goes with the skin right under it, or the belly comes through where the horse breathes and bends
                q.skin = lambda K, V: K.near(V, 6)
        f.ISLANDS.clear(); f.ISLANDS.update(size); build.fit(f.PARTS, size); coll = bpy.data.collections.new('Tack'); bpy.context.scene.collection.children.link(coll); on = build.make_objects([q for q in f.PARTS if q.group in wears], K, arm, atlas, coll)
    hair.dock(body, K); old = bpy.data.objects.get('WH_Hair'); bpy.data.objects.remove(old) if old else None
    hs = wild_hair.build(T, K, lies, reins=bool(wears)); [bpy.context.scene.collection.objects.link(h) for h in hs]; mouth = level.split(body, ['WH_Mouth'])
    if L['mouth']:
        level.thin(mouth, L['mouth'])
    else:
        bpy.data.objects.remove(mouth); mouth = None
    hoof = level.split(body, ['WH_Hoof']) if lv == 2 else None
    if hoof:
        level.thin(hoof, .5)
    level.thin(body, L['body']); return [o for o in (body, hoof, mouth, *hs, *on) if o], K, arm


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; lv = int(a[0]); obs, K, arm = make(lv, a[4] if len(a) > 4 else 'right', a[5].split(',') if len(a) > 5 else ()); b = open(a[3], 'rb').read(); J = json.loads(b[20:20 + struct.unpack('<I', b[12:16])[0]]); joints = {J['nodes'][n]['name']: i for i, n in enumerate(J['skins'][0]['joints'])}
    info = level.glb(level.gather(obs, joints), a[3], a[1]); print('LEVEL', lv, 'triangles', sum(t for t, _ in info.values()), info)
    if a[2] != '-':
        for o in obs:
            o.parent = arm
            if not any(m.type == 'ARMATURE' for m in o.modifiers):
                o.modifiers.new('Armature', 'ARMATURE').object = arm
        bpy.ops.wm.save_as_mainfile(filepath=a[2], compress=False)


if __name__ == '__main__':
    main()
