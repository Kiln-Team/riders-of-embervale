"""Write what the game reads for the model: python3 art/model/make_blocks.py (from the mod's folder).
blocks/warhorse.materials.json: the materials of every livery. blocks/bodies.json: the body. assets/cook.json: three model steps a livery, in full armour (its first look), bare as it runs wild, and tamed with nothing but its tack;
steps of other tools are left as they are."""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from liveries import LIVERIES
from looks import LOOKS
from mats import TWO_SIDED, table

T = 'models/textures/'
PIXELS = [0, 0.012, 0.028, 0.065]            # metres a pixel covers when a level takes over: about 11, 26 and 60 m at 1080p


def material(name, key):
    alb, tint, orm, nrm, rough, x = table(key)[name]; b = {'albedo': f'{T}{alb}.png'}
    if name in ('WH_Steel', 'WH_Brass'):
        b = {'kind': 'metal', **b}
    if name == 'WH_Cloth':
        b = {'kind': 'cloth', **b}
    if name == 'WH_Hair' or name.startswith('WH_Tuft'):
        b = {'kind': 'dithered', **b}
    if name in TWO_SIDED:
        b['doubleSided'] = True
    if tint.lower() != '#ffffff':
        b['tint'] = tint
    if nrm:
        b['normal'] = f'{T}{nrm}.png'
    if orm:
        b['metallicRoughness'] = f'{T}{orm}.png'; b['occlusion'] = f'{T}{orm}.png'
    else:
        b['roughness'] = rough; b['metallic'] = 0
    return b


WEARS = {'wild': 'as it runs wild, with nothing on', 'tack': 'tamed, with saddle and bridle'}


def on_wild_body(blocks, steps):
    """The same coats on the body without armour (wild.py). Their materials have names of their own: those of the harnessed horses stay what they are."""
    looks = [f'{wears}:{key}' for key in LIVERIES for wears in WEARS]; seen = {json.dumps(b, sort_keys=True): n for n, b in blocks.items()}
    for look in looks:
        wears, key = look.split(':'); mm = {}
        for m, _ in table(look).items():
            if m == 'WH_Cloth' or wears == 'wild' and m in ('WH_Steel', 'WH_Brass', 'WH_Leather'):
                continue
            b = material(m, look); sig = json.dumps(b, sort_keys=True)
            if sig not in seen:
                seen[sig] = f'warhorse.{wears}.{m[3:].lower()}.{key}'; blocks[seen[sig]] = b
            mm[m] = seen[sig]
        steps.append({'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/{wears}.glb', 'lods': [f'../models/{wears}_lod{i}.glb' for i in (1, 2, 3)], 'pixelSizes': PIXELS, 'skeleton': 'warhorse', 'materialMap': mm,
                      'name': f'models/{wears}_{key}', 'stem': f'models_{wears}_{key}', 'mode': 'new', 'comment': f"{LOOKS[key]['name']}, {WEARS[wears]}"})


def main():
    blocks, steps, seen = {}, [], {}
    for key, L in LIVERIES.items():
        mm = {}
        for m in table(key):
            b = material(m, key); sig = json.dumps(b, sort_keys=True)
            if sig not in seen:                                              # a material two liveries share is one block
                seen[sig] = f'warhorse.{m[3:].lower()}' + ('' if sig in seen.values() or all(material(m, k) == b for k in LIVERIES) else f'.{key}'); blocks[seen[sig]] = b
            mm[m] = seen[sig]
        steps.append({'tool': 'modelcook', 'op': 'model', 'gltf': '../models/warhorse.glb', 'lods': [f'../models/warhorse_lod{i}.glb' for i in (1, 2, 3)], 'pixelSizes': PIXELS, 'skeleton': 'warhorse', 'materialMap': mm,
                      'name': f"models/{L['step']}", 'stem': f"models_{L['step']}", 'mode': 'new', 'comment': L['name']})
    on_wild_body(blocks, steps)
    w = lambda p, d: open(p, 'w').write(json.dumps(d, indent=2, ensure_ascii=False) + '\n')
    w('blocks/warhorse.materials.json', {'format': 1, 'comment': 'Made by art/model/make_blocks.py from art/model/liveries.py: change it there.', 'materials': blocks})
    w('blocks/bodies.json', {'format': 1, 'comment': "The horse's body: the skinned model, its slots, colliders and bounds. The model's levels and the liveries are model steps in assets/cook.json.", 'bodies': {'warhorse-body': {
        'model': 'models/warhorse.glb',
        'slots': {'Head': 'skull', 'Pelvis': 'spine_002', 'Chest': 'chest', 'FootL': 'f_hoof_L', 'FootR': 'f_hoof_R', 'FootRL': 'r_hoof_L', 'FootRR': 'r_hoof_R', 'Generic00': 'seat', 'Generic01': 'nose_L',
                  'Generic02': 'f_sole_L', 'Generic03': 'f_sole_R', 'Generic04': 'r_sole_L', 'Generic05': 'r_sole_R'},
        'size': {'radius': 0.65, 'height': 1.35},
        'colliders': [{'shape': 'capsule', 'radius': 0.72, 'height': 2.25}, {'shape': 'capsule', 'radius': 0.62, 'height': 1.4}],
        'attachmentPoints': [{'name': 'saddle', 'slot': 'Generic00', 'offset': [0, 0.1, 0]}],
        'visualBounds': BOUNDS}}})
    c = json.load(open('assets/cook.json')); mine = {'tool': 'animcook', 'op': 'skeleton', 'name': 'warhorse', 'gltf': '../models/warhorse.glb', 'comment': "the body's skeleton: the block makes this step by itself, kiln lint wants to see it here"}
    own = lambda s: (s.get('op'), s.get('skeleton')) == ('model', 'warhorse'); old = [s for s in c.get('steps', []) if (s.get('op'), s.get('name')) != ('skeleton', 'warhorse')]
    at = next((i for i, s in enumerate(old) if own(s)), len(old)); c['steps'] = [mine] + old[:at] + steps + [s for s in old[at:] if not own(s)]      # the models of others (horn, pegasus) stay where they are
    c['comment'] = 'Skeleton, clips and graph come from blocks/*.json or the animcook steps here. The model steps are the five liveries (made by art/model/make_blocks.py), each in full armour, bare and with its tack alone: one mesh with its coarser levels for each of the three, other materials.'
    w('assets/cook.json', c); print(len(blocks), 'materials', len(steps), 'model steps')


BOUNDS = {'min': [-0.85, -0.15, -2.42], 'max': [0.85, 3.2, 2.42]}          # the standing horse with its rider's lap, for cameras that frame it. It hides and hits nothing: the game hides a model by the box the cook takes from the bind pose
if __name__ == '__main__':
    main()
