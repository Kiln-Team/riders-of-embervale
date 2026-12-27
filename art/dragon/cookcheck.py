# SPDX-License-Identifier: MIT
"""Does the converter take the dragons? cookcheck.py <kiln's tools folder> <mod folder with models/dragon*.glb> [dragon|dragon_b]: reads the four files, binds them to the skeleton, asks the converter's own limits and builds the model in memory, by the converter's own functions (tools/modelcook, tools/animcook). Writes nothing and needs no game; what does need the game (the last encoding with the game's own type list) is not tried here."""
import sys, time
from pathlib import Path
NAME = (sys.argv[3:] or ['dragon'])[0]; T, MOD = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(); D = MOD / 'models'
for d in ('kfc', 'animcook', 'modelcook'): sys.path.insert(0, str(T / d))
from anicook import skeleton
from cook import gltf, material, rendermodel as RM, skin as SK

t0 = time.time(); say = lambda *a: print('%5.0f s ' % (time.time() - t0), *a, flush=True); files = [D / f'{NAME}{x}.glb' for x in ('', '_lod1', '_lod2', '_lod3')]; PX = [0, .012, .028, .065]
sk = skeleton.from_gltf(files[0]); say('skeleton', len(sk), 'joints of at most 255; stacked poses', len(sk) * 48, 'bytes each, so', 131072 // (len(sk) * 48), 'fit; roots', [n for n, p in zip(sk.names, sk.parents) if p == 0xFFFF])
target = SK.Target.from_skeleton(sk, '00000000-0000-0000-0000-0000000d4a60'); lods, warn, slots = [], [], {}
for f in files:
    doc = gltf.read(f); warn += SK.bind(doc, target); lod = []
    for q in doc['primitives']:
        p = RM.prepare(q); p['material_slot'] = slots.setdefault(q['material_name'], len(slots)); lod.append(p)
    lods.append(lod); say(f.name, 'triangles', sum(len(p['indices']) for p in lod) // 3, 'corners by group', [len(p['positions']) for p in lod], 'of at most', RM.MAX_VERTICES)
names, blocks, made, w = material.from_gltf(files[0], MOD, NAME, 'models/textures'); warn += w; mats = [{'material': material.block_guid('kiln-warhorse', names[s]), 'renderEffectId': 'Pbr', 'materialFlags': material.flags_of(blocks[names[s]])} for s in slots]
SK.check_limits(lods, PX, mats); d, blob = RM.build(lods, mats, {}, f'models/{NAME}', PX, skin=dict(hierarchy=target.guid, hierarchyJointCount=len(target))); assert not made, made
say('model: joints that carry weight', d['jointCount'], 'of at most', SK.MAX_MODEL_JOINTS, '| levels', len(d['lods']), 'of', SK.MAX_LODS, '| materials', len(mats), 'of', SK.MAX_MATERIALS, '| data', round(len(blob) / 1e6, 1), 'MB | box', d['boundingBox'])
for n, b in blocks.items(): say('material', n, b)
say('warnings', warn or 'none'); print('TAKEN', NAME)
