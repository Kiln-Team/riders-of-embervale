#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wire.py: what the mod needs of the meteor's rocks besides the files themselves: content/dragon-rocks.json (a thing of its own for each shape; an effect flies the model of a thing, "prop:kiln-warhorse.rock-a"
in blocks/dragon.vfx.json), blocks/rocks.materials.json, their steps in assets/cook.json and their lines in assets/assets.json. Run it again after a change here; it leaves everything else in those files as it is.
Never change a guid, or a name one is made from."""
import json
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'art/trap'))
import wire as trap          # noqa: E402  how a thing, a step and a line are written: the same as for the trap

model = lambda name: str(uuid.uuid5(trap.MODELS, f'kiln-warhorse:model:models/rocks/{name}'))
SAID = {'rock_a': 'A burning rock out of the crater of the dragon\'s dive', 'rock_b': 'The other shape: the small ones and the splinters'}
T = 'models/textures/rocks/rock_'
MATERIALS = {'format': 1, 'comment': 'The burning rocks of the dragon\'s dive (art/rocks, written by art/rocks/wire.py): black stone with cracks that glow.',
             'materials': {'rocks.burning': {'albedo': T + 'albedo.png', 'normal': T + 'normal.png', 'roughness': .95, 'metallic': 0, 'emissive': {'map': T + 'glow.png', 'color': '#ffffff', 'strength': 6}}}}
WORDS = """// The burning rocks of the dragon's dive, made by art/rocks/wire.py: change it there. Nobody ever builds one and none ever stands in the world: they are here because an effect flies the model of a thing
// (blocks/dragon.vfx.json, "model": "prop:kiln-warhorse.rock-a"). Without a body. Never change a guid.
"""
THINGS = [trap.thing(name.replace('_', '-'), trap.FENCE, name, without=trap.NO_BODY, fields={'ModelResource.model': model(name)}) for name in SAID]


def step(name): return {'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/rocks/{name}.glb', 'lods': [f'../models/rocks/{name}_lod{k}.glb' for k in (1, 2)], 'pixelSizes': [0, .02, .06], 'materialMap': {'rock': 'rocks.burning'},
                        'name': f'models/rocks/{name}', 'stem': f'models_rocks_{name}', 'mode': 'new', 'comment': SAID[name]}


def lines(name): return [{'kind': 'blob', 'file': f'cooked/models_rocks_{name}.blob'},
                         {'kind': 'resource', 'guid': model(name), 'type': 'keen::RenderModel', 'part': 0, 'file': f'cooked/models_rocks_{name}.bin', 'mode': 'new', 'patch': [{'offset': 272, 'blob': f'cooked/models_rocks_{name}.blob'}]}]


if __name__ == '__main__':
    (ROOT / 'content/dragon-rocks.json').write_text(WORDS + json.dumps({'format': 1, 'templates': {'add': THINGS}}, indent=2) + '\n')
    (ROOT / 'blocks/rocks.materials.json').write_text(json.dumps(MATERIALS, indent=2, ensure_ascii=False) + '\n')
    trap.among(ROOT / 'assets/cook.json', 'steps', lambda s: str(s.get('name', '')).startswith('models/rocks/'), [step(n) for n in SAID], lambda s: str(s.get('name', '')).startswith('models/trap/'))
    if all((ROOT / f'assets/cooked/models_rocks_{n}.bin').exists() for n in SAID):          # a line without its file is an error at the start; the cook (--update-manifest) writes them too
        trap.among(ROOT / 'assets/assets.json', 'entries', lambda e: 'models_rocks_' in e['file'], [l for n in SAID for l in lines(n)], lambda e: 'models_trap_' in e['file'])
    print('written:', len(THINGS), 'things,', len(SAID), 'models')
