#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wire.py: what the mod needs of the trap's models besides the files themselves: content/dragon-trap.json (a thing of its own for each piece), blocks/trap.materials.json, blocks/trap.vfx.json (the light of its cores), its steps in assets/cook.json and its lines in
assets/assets.json. Run it again after a change here; it leaves everything else in those files as it is. Never change a guid, or a name one is made from.

The numbers of the boxes are measured on the sculpt, in metres from the middle of a foot; the game has x the other way round, so that post_a stands on its x-."""
import json
import re
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPACE, MODELS = uuid.UUID('b1f2c6a8-52c4-4f0a-9f35-3a1f0c6d7e21'), uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77')
model = lambda name: str(uuid.uuid5(MODELS, f'kiln-warhorse:model:models/trap/{name}'))
LEVELS = {'post_a': [0, .013, .037, .16], 'post_b': [0, .013, .037, .16], 'core_a': [0, .012, .03, .08], 'core_b': [0, .012, .03, .08], 'bait': [0, .012, .03, .08], 'net': [0, .015, .037, .085], 'net_lies': [0, .015, .037, .085]}
LOOKS = {'trap_post': 'trap.post', 'trap_bait': 'trap.bait', 'trap_core': 'trap.core', 'trap_cords': 'trap.cords', 'trap_mesh': 'trap.mesh'}
WEARS = {'post_a': ['trap_post', 'trap_cords'], 'core_a': ['trap_bait', 'trap_core', 'trap_cords'], 'bait': ['trap_bait', 'trap_core', 'trap_cords'], 'net': ['trap_bait', 'trap_cords', 'trap_mesh']}
WEARS |= {'post_b': WEARS['post_a'], 'core_b': WEARS['core_a'], 'net_lies': WEARS['net']}
SAID = {'post_a': 'One post with its shoe, wheel, ropes and braces', 'post_b': 'The other post', 'core_a': 'The core in its claws, whose ropes hold the net: on post_a', 'core_b': 'The same on post_b',
        'bait': 'The stake with the bait', 'net': 'The net as it hangs between the posts', 'net_lies': 'The net on the ground'}

# --------------------------------------------------------------------------------------------------------------------- what stands in the world
WOOD, FENCE, DOLL = 'Prop_Decoration_T6_Fence_Wood_Pole_01', 'Prop_Decoration_T6_Fence_Bamboo_01', 'Prop_Decoration_T3_TrainingDoll_01'
HANGS = ['AttachToSurface', 'AttachToSurfaceIsSleeping']          # without these the game doesn't take it away when there is no ground right under it
# middle and half size: foot, the leaning trunk in three pieces, the arm the core is chained to
POST = [((0, .45, 0), (.72, .85, .80)), ((-.08, 1.95, .04), (.48, .85, .50)), ((-.33, 3.90, 0), (.50, 1.20, .46)), ((-.62, 6.60, .04), (.43, 1.70, .42)), ((1.60, .25, 0), (.95, .25, .13))]
BAIT = [((0, 1.05, 0), (.18, 1.75, .18)), ((0, .05, 0), (.45, .45, .45)), ((-.09, 2.35, -.12), (1.26, .45, .30))]
GROUP = 'ColliderResourceComponent.colliders[0]'


def shape(name, *numbers): return uuid.uuid5(SPACE, f'{name}:{numbers}').int & 0xffffffff or 1          # the physics keeps shapes by this number: another shape needs another one


def boxes(name, all_, side):
    """In the game's axes: what is at x here is at -x there."""
    f = {}
    for i, (c, h) in enumerate(all_):
        for k, axis in enumerate('xyz'): f[f'{GROUP}.dataArray[{i}].offset.{axis}'] = round(c[k] * (-side if k == 0 else 1), 4) + 0.
        f |= {f'{GROUP}.dataArray[{i}].orientation.y': 0, f'{GROUP}.dataArray[{i}].orientation.w': 1}
        for k, axis in enumerate('xyz'): f[f'{GROUP}.dataArray[{i}].shape.halfSize.{axis}'] = h[k]
        f[f'{GROUP}.joltObjects[0].shapeIndexList[{i}]'] = i
    f[f'{GROUP}.joltObjects[0].hash.value'] = shape(name, all_, side)
    return {'growArrays': {f'{GROUP}.dataArray': len(all_), f'{GROUP}.joltObjects[0].shapeIndexList': len(all_)}, 'fields': f}


def thing(name, base, looks, guid=None, without=(), **more):
    fields = {'ModelResource.model': model(looks)} | more.pop('fields', {})
    return {'guid': guid or str(uuid.uuid5(SPACE, f'kiln-warhorse.{name}')), 'name': f'kiln-warhorse.{name}', 'base': f'item:{base}', 'removeComponents': HANGS + list(without)} | more | {'fields': fields}


LIGHT = 'trap-core-light'


def core(name, looks):
    """The training doll that players build: it has health, so the game says when somebody has hit it. Its one capsule goes from the top of the core down over the chain that holds it, to 0.7 m over the ground: the
    core itself hangs above every sword's swing. The game measures a capsule from the middle of its lower ball, and its length from there to the middle of the upper one. The place on its head where a hit counts double goes.
    It carries its light as the game's lamps do (and Kiln's props with `light`): on for as long as it hangs there, for whoever comes by later too."""
    r, top, low = .45, .46, -1.92; return thing(name, DOLL, looks, without=['SubEntities'], addComponents=['VfxComponent', 'VfxComponentResource'], fields={'VfxComponentResource.vfx': str(uuid.uuid5(MODELS, f'kiln-warhorse:vfx:{LIGHT}')), 'VfxComponent.slot': 'Root',
                                                                       'VfxComponent.attachmentOffset.orientationOffset.w': 1,
                                                                       f'{GROUP}.dataArray[0].offset.y': round(low + r, 4), f'{GROUP}.dataArray[0].shape.radius': r, f'{GROUP}.dataArray[0].shape.length': round(top - low - 2 * r, 4), f'{GROUP}.joltObjects[0].hash.value': shape(name, r, top, low),
                                                                       'TargetingTransform.offset.localOffset.y': 0, 'UiOffsets.healthBarOffset.worldOffset.y': .7})


NO_BODY = ['StaticCollider', 'StaticClientCollider']
THINGS = [thing('trap-net', FENCE, 'net', 'f9e61cf0-4c51-57b5-9143-ca316e884619', NO_BODY),
          {'guid': 'a561f181-78cd-5fef-a897-3a93b0427340', 'name': 'kiln-warhorse.finish-prompt', 'base': f'item:{WOOD}', 'removeComponents': HANGS},
          thing('trap-net-lies', FENCE, 'net_lies', without=NO_BODY),
          thing('trap-post-a', WOOD, 'post_a', **boxes('post_a', POST, 1)), thing('trap-post-b', WOOD, 'post_b', **boxes('post_b', POST, -1)),
          thing('trap-post-a-solid', WOOD, 'post_solid', **boxes('post_a', POST, 1)), thing('trap-post-b-solid', WOOD, 'post_solid', **boxes('post_b', POST, -1)),
          core('trap-core-a', 'core_a'), core('trap-core-b', 'core_b'), thing('trap-bait', WOOD, 'bait', **boxes('bait', BAIT, 1))]
WORDS = """// What the trap for a dragon needs that the game doesn't have, made by art/trap/wire.py: change it there. Its pieces are things from the game's building menu with a model and a body of their own, in the size
// they have in the model, so nothing about them is measured or guessed (src/Dragon/Hunt/TrapParts.cs). The game takes a thing away within three seconds when there is no ground right under it; these are without that rule.
// Nobody bumps into the net: it falls onto hunters and dragon, and once lifted her off the ground. The cores are the training doll, because the game says who hit that. The last piece is a post that may hang as
// well: a splinter of it in a dazed dragon's head carries "Finish it" (src/Dragon/Hunt/HuntDown.cs). A post that is only solid stands where the post one sees moves on its own (art/trap/moves.py). Never change a guid.
"""

# --------------------------------------------------------------------------------------------------------------------- what they look like
T = 'models/textures/trap/trap_'
EFFECTS = {'format': 1, 'comment': 'The light of a core of the trap for a dragon, written by art/trap/wire.py. Only a light, no picture: the glow itself is in the paint (trap.core).',
           'vfx': {LIGHT: {'cullDistance': [60, 80], 'light': {'color': '#ffa050', 'radius': 5, 'brightness': 3, 'fadeIn': .3, 'fadeOut': .2, 'flicker': .15, 'fog': .3}}}}
def look(name, **more): return {'albedo': f'{T}{name}_albedo.png', 'normal': f'{T}{name}_normal.png', 'metallicRoughness': f'{T}{name}_orm.png', 'occlusion': f'{T}{name}_orm.png'} | more
MATERIALS = {'format': 1, 'comment': 'The trap for a dragon (art/trap, written by art/trap/wire.py): one picture for the posts, one for the bait with all the steel, one for the core and the glass, one of ropes that repeats, and one of the net as a cloth with holes for far away.',
             'materials': {'trap.post': look('post'), 'trap.bait': look('bait'), 'trap.core': look('core', emissive={'map': T + 'core_glow.png', 'color': '#ffffff', 'strength': 5.25}), 'trap.cords': look('cords'),
                           'trap.mesh': {'kind': 'cutout', 'albedo': T + 'mesh_albedo.png', 'doubleSided': True, 'roughness': .55, 'metallic': 0}}}


def step(name): return {'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/trap/{name}.glb', 'lods': [f'../models/trap/{name}_lod{k}.glb' for k in (1, 2, 3)], 'pixelSizes': LEVELS[name], 'materialMap': {k: LOOKS[k] for k in WEARS[name]},
                        'name': f'models/trap/{name}', 'stem': f'models_trap_{name}', 'mode': 'new', 'comment': SAID[name]}


def lines(name): return [{'kind': 'blob', 'file': f'cooked/models_trap_{name}.blob'}, {'kind': 'resource', 'guid': model(name), 'type': 'keen::RenderModel', 'part': 0, 'file': f'cooked/models_trap_{name}.bin', 'mode': 'new', 'patch': [{'offset': 272, 'blob': f'cooked/models_trap_{name}.blob'}]}]


def among(path, key, ours, new, after):
    """Ours out and in again, behind the last of the war horn's."""
    text = path.read_text(); d = json.loads(text); rest = [e for e in d[key] if not ours(e)]; at = max(i for i, e in enumerate(rest) if after(e)) + 1; d[key] = rest[:at] + new + rest[at:]
    assert json.dumps(json.loads(text), indent=2, ensure_ascii=False).strip() == text.strip(), f'{path} is written another way than this would write it'
    path.write_text(json.dumps(d, indent=2, ensure_ascii=False) + ('\n' if text.endswith('\n') else ''))


if __name__ == '__main__':
    (ROOT / 'content/dragon-trap.json').write_text(WORDS + json.dumps({'format': 1, 'templates': {'add': THINGS}}, indent=2) + '\n')
    (ROOT / 'blocks/trap.materials.json').write_text(json.dumps(MATERIALS, indent=2) + '\n')
    (ROOT / 'blocks/trap.vfx.json').write_text(json.dumps(EFFECTS, indent=2) + '\n')
    among(ROOT / 'assets/cook.json', 'steps', lambda s: s.get('name') in [f'models/trap/{n}' for n in LEVELS], [step(n) for n in LEVELS], lambda s: s.get('name') == 'models/war-horn')
    if all((ROOT / f'assets/cooked/models_trap_{n}.bin').exists() for n in LEVELS):          # a line without its file is an error at the start; the cook (--update-manifest) writes them too
        among(ROOT / 'assets/assets.json', 'entries', lambda e: e['file'] in [f'cooked/models_trap_{n}.{k}' for n in LEVELS for k in ('bin', 'blob')], [l for n in LEVELS for l in lines(n)], lambda e: 'models_war-horn' in e['file'])
    print('written:', len(THINGS), 'things,', len(LEVELS), 'models')
