#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wire.py: what the mod needs of the thief's things (den.py) besides the files themselves: content/fox-den.json (a thing of its own for each that stands or lies there), blocks/fox-den.materials.json and their steps in
assets/cook.json. Run it again after a change here; it leaves everything else in cook.json as it is. Never change a name a guid is made from. As art/trap/wire.py, whose words on the game's own rules hold here too."""
import json
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPACE, MODELS = uuid.UUID('b1f2c6a8-52c4-4f0a-9f35-3a1f0c6d7e21'), uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77')
AT = 'models/mounts/fox/den/'
# the names of the steps, which the models' numbers follow from. The boot hangs in the fox's mouth too, and Kiln (33.31) takes no name with a slash in it for such a thing (CreatureVisuals.CookName)
NAMES = {'thicket': AT + 'thicket', 'drift': AT + 'drift', 'boot': 'fox-boot'}
# the share of the picture's height from which on the next coarser level is enough
LEVELS = {'thicket': [0, .014, .037, .08], 'drift': [0, .014, .037, .08], 'boot': [0, .012, .03, .08]}
LOOKS = {'thicket': {'fox_den_leaves': 'fox.den.leaves'}, 'drift': {'fox_den_snow': 'fox.den.snow'}, 'boot': {'fox_den_boot': 'fox.den.boot'}}
SAID = {'thicket': 'What a red fox hides in', 'drift': 'What an arctic fox hides in', 'boot': 'What a fox steals: in its mouth, and as it lies there'}
WITHOUT = ['AttachToSurface', 'AttachToSurfaceIsSleeping', 'StaticCollider', 'StaticClientCollider']          # it needs no ground right under it, and nobody bumps into it


def thing(name):
    return {'guid': str(uuid.uuid5(SPACE, f'kiln-warhorse.fox-{name}')), 'name': f'kiln-warhorse.fox-{name}', 'base': 'item:Prop_Decoration_T6_Fence_Bamboo_01', 'removeComponents': WITHOUT,
            'fields': {'ModelResource.model': str(uuid.uuid5(MODELS, f'kiln-warhorse:model:{NAMES[name]}'))}}


WORDS = """// What the thief's game of a wild fox needs that the game doesn't have, made by art/fox/wire.py: change it there. A thing from the game's building menu with a model of its own, that nobody bumps into and that
// needs no ground right under it (src/Wild/Thief). They stand there as long as the fox is at its den. Never change a guid.
"""
T = 'models/textures/fox/den_'
MATERIALS = {'format': 1, 'comment': "The things of a wild fox's den (art/fox/den.py, written by art/fox/wire.py).",
             'materials': {'fox.den.leaves': {'kind': 'cutout', 'albedo': T + 'leaves.png', 'doubleSided': True, 'roughness': .7, 'metallic': 0},
                           'fox.den.snow': {'albedo': T + 'snow.png', 'roughness': .7, 'metallic': 0},
                           'fox.den.boot': {'albedo': T + 'boot.png', 'doubleSided': True, 'roughness': .7, 'metallic': 0}}}


def step(name):
    return {'tool': 'modelcook', 'op': 'model', 'gltf': f'../{AT}{name}.glb', 'lods': [f'../{AT}{name}_lod{k}.glb' for k in (1, 2, 3)], 'pixelSizes': LEVELS[name], 'materialMap': LOOKS[name],
            'name': NAMES[name], 'stem': (AT + name).replace('/', '_'), 'mode': 'new', 'comment': SAID[name] + ' (art/fox/wire.py)'}


if __name__ == '__main__':
    (ROOT / 'content/fox-den.json').write_text(WORDS + json.dumps({'format': 1, 'templates': {'add': [thing(n) for n in LEVELS]}}, indent=2) + '\n')
    (ROOT / 'blocks/fox-den.materials.json').write_text(json.dumps(MATERIALS, indent=2) + '\n')
    path = ROOT / 'assets/cook.json'; text = path.read_text(); d = json.loads(text)
    assert json.dumps(d, indent=2, ensure_ascii=False).strip() == text.strip(), f'{path} is written another way than this would write it'
    rest = [s for s in d['steps'] if not str(s.get('name', '')).startswith(AT) and s.get('name') not in NAMES.values()]
    last = max(i for i, s in enumerate(rest) if str(s.get('name', '')).startswith('models/trap/')) + 1
    d['steps'] = rest[:last] + [step(n) for n in LEVELS] + rest[last:]
    path.write_text(json.dumps(d, indent=2, ensure_ascii=False) + ('\n' if text.endswith('\n') else ''))
    print('written:', len(LEVELS), 'things and models')
