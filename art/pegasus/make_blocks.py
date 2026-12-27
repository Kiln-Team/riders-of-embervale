# SPDX-License-Identifier: MIT
"""Writes what the game reads for the pegasus: python3 make_blocks.py, then python3 ../anim/write_recipe.py. Run both after a change of the horse's blocks: the pegasus is a horse in everything but its look.
blocks/pegasus.materials.json: the materials of every coat (only what differs from the horse's own blocks gets a name here). blocks/pegasus.bodies.json: the body. blocks/pegasus.animations.json: the horse's graph over the pegasus's clips, and its looks in the air.
blocks/creatures.json: the creature war-horse-pegasus. pets/clearance.json: its way through gaps. assets/cook.json: one model step a coat, and one for the body of a coat that runs wild (wild.py).
python3 make_blocks.py wild: only what the wild ones wear, their materials and model steps. Their graph is art/anim/bare_graph.py's, their creature art/kit/blocks.py's."""
import json
import os
import sys

import flies
import horsekit
from coats import LIVERIES
sys.path.append(f'{horsekit.ROOT}/art/anim')
import write_blends
from look import glbz

T = 'models/textures/'; PIXELS = [0, 0.012, 0.028, 0.065]           # as the horse: metres a pixel covers when a level takes over
THROUGH = .30                                                      # light through a feather from behind, 0 to 1; photo/photo.py draws with the same number
TWO = ('WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth', 'WH_Hair', 'WH_Feather')


def table(key):
    L = LIVERIES[key]; return {'WH_Coat': (f'coat_{key}', '#ffffff', None, 'coat_normal', .56), 'WH_Hoof': ('hoof_albedo', L['hoof'], None, 'hoof_normal', .62), 'WH_Eye': ('eye_albedo', '#ffffff', None, None, .06), 'WH_Mouth': ('mouth_albedo', '#ffffff', None, None, .45), 'WH_Hair': ('hair_albedo', L['hair'], 'hair_orm', 'hair_normal', None), 'WH_Steel': ('metal_albedo', L['steel'], 'metal_orm', 'metal_normal', None),
        'WH_Brass': ('metal_albedo', L['brass'], 'metal_orm', 'metal_normal', None), 'WH_Leather': ('leather_albedo', L['leather'], 'leather_orm', 'leather_normal', None), 'WH_Cloth': (f'cloth_{key}', '#ffffff', 'cloth_orm', 'cloth_normal', None), 'WH_Feather': (f'feather_{key}', '#ffffff', 'feather_orm', 'feather_normal', None)}


def material(name, key):
    alb, tint, orm, nrm, rough = table(key)[name]; kind = {'WH_Steel': 'metal', 'WH_Brass': 'metal', 'WH_Cloth': 'cloth', 'WH_Hair': 'dithered', 'WH_Feather': 'dithered'}.get(name); b = {'kind': kind} if kind else {}; b['albedo'] = f'{T}{alb}.png'
    if name in TWO:
        b['doubleSided'] = True
    if name == 'WH_Feather':
        b['translucent'] = THROUGH
    if tint.lower() != '#ffffff':
        b['tint'] = tint
    if nrm:
        b['normal'] = f'{T}{nrm}.png'
    if orm:
        b['metallicRoughness'] = f'{T}{orm}.png'; b['occlusion'] = f'{T}{orm}.png'
    else:
        b['roughness'] = rough; b['metallic'] = 0
    return b


# The body stays the horse's: same slots, same slim colliders with the wings closed or open (a wing hits nothing), same box for cameras. Four slots more, for wind on the wings: on the horse those are the soles, which the pegasus has not.
SLOTS = {'Head': 'skull', 'Pelvis': 'spine_002', 'Chest': 'chest', 'FootL': 'f_hoof_L', 'FootR': 'f_hoof_R', 'FootRL': 'r_hoof_L', 'FootRR': 'r_hoof_R', 'Generic00': 'seat', 'Generic01': 'nose_L', 'Generic02': 'wing_hand_L', 'Generic03': 'wing_hand_R', 'Generic04': 'wing_primary08_tip_L', 'Generic05': 'wing_primary08_tip_R'}
BODY = {'model': 'models/pegasus.glb', 'slots': SLOTS, 'size': {'radius': 0.65, 'height': 1.35}, 'colliders': [{'shape': 'capsule', 'radius': 0.72, 'height': 2.25}, {'shape': 'capsule', 'radius': 0.62, 'height': 1.4}], 'attachmentPoints': [{'name': 'saddle', 'slot': 'Generic00', 'offset': [0, 0.1, 0]}],
        'visualBounds': {'min': [-0.9, -0.15, -2.42], 'max': [0.9, 3.2, 2.42]}}

# What a horse has only since its hooves stand on the ground by the game's own foot solver. That goes by the horse's legs, its soles and its graph, and the pegasus has none of the three (README.md, "Its hooves on the ground"):
# without these lines the game's solver and src/HorseSprings.cs pass it over, and its body lies on a slope as steep as the ground, as the horse's did before.
FEET = ('GenericFeetIKComponent.', 'AnimationGraphComponent2.hasPostProcessGraph', 'ServerAnimationGraphComponent2.hasPostProcessGraph')
ALONG = {f'SlopeAlignment.{k}LongitudinalFactor': '1.0' for k in ('default', 'current')}


def flat_footed(creature):
    tune = creature['ai']['tune']; assert ALONG.keys() <= tune.keys() and all(any(k.startswith(f) for k in tune) for f in FEET), 'the horse stands on the ground in another way: look at FEET and ALONG'
    creature['ai']['tune'] = {k: ALONG.get(k, v) for k, v in tune.items() if not k.startswith(FEET) and k != 'ModelResource.model'}; return creature


def air():
    """Its looks in the air, from models/flight.json: blends by the turn and the climb (art/anim/write_blends.py), and the clips that show one thing."""
    d = json.load(open(f'{horsekit.MODELS}/flight.json', encoding='utf-8')); blends = write_blends.looks('pegasus-moves'); every = {**d['states'], **d['links']}
    return {n: {'blend': blend, 'loop': not once, 'blendIn': every[n]['blendIn']} for n, (once, blend) in blends.items()} | {n: {'clip': n, 'loop': d['footfalls'][n]['loop'], 'blendIn': q['blendIn']} for n, q in d['moves'].items() if isinstance(q, dict)}


def hind():
    """Its hind legs in the air, laid over its looks. The block only holds the layer's place and says which joints: art/anim/turn_graph.py makes the rest from models/pegasus-hind.json, a state for each look and an empty one for the ground.
    Only words that Kiln's own reader knows (Kiln.LayerBlock): the game refuses the whole mod for any other, though the cook takes "mode" and "loop". Without a word for it a layer's clips play once, so the ones named here are of a look that does."""
    d = json.load(open(f'{horsekit.MODELS}/pegasus-hind.json', encoding='utf-8')); look = d['looks']['hover_off']; assert not look['loop']; at = {q['turn']: n for n, q in look['clips'].items() if q['climb'] == 0}
    return {'name': 'hind', 'bones': d['joints'], 'blend': {'input': 'legs_turn', 'clips': {str(x): at[x] for x in sorted(at)}, 'circular': False}}


def wild(key, mm):
    """One of this coat that has never worn anything: its materials, and the step for its model (models/wild_pegasus*.glb). Coat and hooves are pictures of its own, the eye is a wild horse's, the rest a tamed one's (`mm`)."""
    own = {f'pegasus.wild.coat.{key}': {**material('WH_Coat', key), 'albedo': f'{T}coat_{key}_wild.png', 'roughness': .60}, f'pegasus.wild.hoof.{key}': {**{k: v for k, v in material('WH_Hoof', key).items() if k != 'tint'}, 'albedo': f'{T}hoof_{key}_wild.png'}}
    hair = mm['WH_Hair']; wears = {'WH_Coat': f'pegasus.wild.coat.{key}', 'WH_Hoof': f'pegasus.wild.hoof.{key}', 'WH_Eye': 'warhorse.wild.eye.bay', 'WH_Mouth': mm['WH_Mouth'], 'WH_Hair': hair, 'WH_TuftF': hair, 'WH_TuftR': hair, 'WH_Feather': mm['WH_Feather']}
    name = LIVERIES[key]['step'].replace('pegasus', 'wild_pegasus'); return own, {'tool': 'modelcook', 'op': 'model', 'gltf': '../models/wild_pegasus.glb', 'lods': [f'../models/wild_pegasus_lod{i}.glb' for i in (1, 2, 3)], 'pixelSizes': PIXELS, 'skeleton': 'pegasus', 'materialMap': wears, 'name': f'models/{name}', 'stem': f'models_{name}', 'mode': 'new', 'comment': f"{LIVERIES[key]['name']}, as it runs wild, with nothing on"}


def only_wild():
    read = lambda p: json.load(open(f'{horsekit.ROOT}/{p}', encoding='utf-8')); w = lambda p, d: open(f'{horsekit.ROOT}/{p}', 'w', encoding='utf-8').write(json.dumps(d, indent=2, ensure_ascii=False) + '\n'); c, m = read('assets/cook.json'), read('blocks/pegasus.materials.json')
    c['steps'] = [s for s in c['steps'] if s.get('gltf') != '../models/wild_pegasus.glb']
    for key, L in LIVERIES.items():
        at = next(i for i, s in enumerate(c['steps']) if s.get('name') == f"models/{L['step']}"); own, step = wild(key, c['steps'][at]['materialMap']); m['materials'].update(own); c['steps'].insert(at + 1, step)
    w('assets/cook.json', c); w('blocks/pegasus.materials.json', m)


def main():
    horse = json.load(open(f'{horsekit.HORSE}/blocks/warhorse.materials.json'))['materials']; blocks, steps = {}, []
    for key, L in LIVERIES.items():
        mm = {}
        for m in table(key):
            b = material(m, key); same = [k for k, v in horse.items() if v == b]; n = same[0] if same else f'pegasus.{m[3:].lower()}.{key}'; mm[m] = n
            if not same:
                blocks[n] = b
        steps.append({'tool': 'modelcook', 'op': 'model', 'gltf': '../models/pegasus.glb', 'lods': [f'../models/pegasus_lod{i}.glb' for i in (1, 2, 3)], 'pixelSizes': PIXELS, 'skeleton': 'pegasus', 'materialMap': mm, 'name': f"models/{L['step']}", 'stem': f"models_{L['step']}", 'mode': 'new', 'comment': L['name']}); own, step = wild(key, mm); blocks.update(own); steps.append(step)
    read = lambda p: json.load(open(f'{horsekit.ROOT}/{p}', encoding='utf-8')); w = lambda p, d: open(f'{horsekit.ROOT}/{p}', 'w', encoding='utf-8').write(json.dumps(d, indent=2, ensure_ascii=False) + '\n')
    w('blocks/pegasus.materials.json', {'format': 1, 'comment': "Made by art/pegasus/make_blocks.py from art/pegasus/coats.py: change it there. Materials the pegasus shares with the horse are the horse's blocks.", 'materials': blocks})
    w('blocks/pegasus.bodies.json', {'format': 1, 'comment': "Made by art/pegasus/make_blocks.py. The war horse's body with the winged model; the colliders are the horse's own, wings hit nothing.", 'bodies': {'pegasus-body': BODY}})
    # The states keep the horse's names, so they have the same ids: whatever the mod's code asks a horse to show, it can ask of a pegasus.
    has = {a['name'] for a in glbz.read(f'{horsekit.MODELS}/pegasus-ground-clips.glb')[0]['animations']}; named = lambda v: {v['clip']} if 'clip' in v else set().union(*(named(c) if isinstance(c, dict) else {c} for c in v['blend']['clips'].values()))
    flew = flies.now(); moves = {**write_blends.gaits(read('blocks/animations.json')['animations']['warhorse-moves'], hilly=False), 'clips': 'models/pegasus-ground-clips.glb', 'skeleton': 'pegasus'}; sky = air(); assert not sky.keys() & moves['states'].keys(); moves['states'] = {**{n: v for n, v in moves['states'].items() if n != 'rest' and not named(v) - has}, **sky}; moves['layers'] = [hind()]  # `rest` and the states whose clips it doesn't have are a wild one's: blocks/pegasus-bare.animations.json (art/anim/bare_graph.py)
    w('blocks/pegasus.animations.json', {'format': 1, 'comment': "Made by art/pegasus/make_blocks.py: the horse's graph (blocks/animations.json: change it there) without its hills, over the same clips with wings on, and its looks in the air from models/flight.json. Their clips are in models/pegasus-air-clips.glb: assets/cook.json names them.", 'animations': {'pegasus-moves': moves}})
    c = read('blocks/creatures.json'); like = flat_footed(json.loads(json.dumps(c['creatures']['war-horse']))); like.update(body='pegasus-body', animation='pegasus-moves'); c['creatures']['war-horse-pegasus'] = like; w('blocks/creatures.json', c); flies.turn(flew)
    # Its body is exactly as wide and high for the game as the horse's, for which this was measured (lab/clearance_lab.py).
    c = read('pets/clearance.json'); own = [p for p in c['profiles'] if not p['creature'].endswith(':war-horse-pegasus')]; c['profiles'] = own + [{**next(p for p in own if p['creature'].endswith(':war-horse')), 'creature': 'kiln-warhorse:war-horse-pegasus'}]; w('pets/clearance.json', c)
    c = read('assets/cook.json'); rest = [s for s in c['steps'] if s.get('op') != 'model' or s.get('gltf') not in ('../models/pegasus.glb', '../models/wild_pegasus.glb')]          # its armours have models of their own; k = 1 + max(i for i, s in enumerate(rest) if (s.get('op'), s.get('skeleton')) == ('model', 'warhorse')); c['steps'] = rest[:k] + steps + rest[k:]; w('assets/cook.json', c)
    print(len(blocks), 'materials of its own,', sum(1 for s in steps for v in s['materialMap'].values() if v.startswith('warhorse')), 'shared,', len(steps), 'model step(s)')


if __name__ == '__main__':
    only_wild() if sys.argv[1:] == ['wild'] else main()
