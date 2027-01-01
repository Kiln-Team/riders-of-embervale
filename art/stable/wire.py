#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wire.py: what the pieces of a stable need besides their files: blocks/stable.materials.json, their steps in assets/cook.json and, once they are cooked, their lines in assets/assets.json. Run it again after a change here; it leaves everything else in those files as it is.
A block names one of these models by its file ("models/stable/water_trough.glb") or by the number printed here."""
import json
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'art/trap'))
MODELS = uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77')
model = lambda name: str(uuid.uuid5(MODELS, f'kiln-warhorse:model:models/stable/{name}'))
T = 'models/textures/stable/'
# materials of each, how small on the screen before the next simpler one comes, what it is
PIECES = {'water_trough': (['water_trough'], [0, .02, .06, .18], 'The Water Trough: a hollowed log in two cradles, water in it'),
          'feed_trough': (['feed_trough'], [0, .02, .06, .18], 'The Feed Trough, empty'), 'feed_trough_fill': (['feed_trough', 'straw', 'straw_tufts'], [0, .02, .06, .18], 'What lies in the Feed Trough: hay and grain, laid into the empty one'),
          'stall': (['stall', 'straw', 'straw_tufts'], [0, .05, .12, .25], 'The Stall: a shingled roof on six posts, straw in it'), 'dragon_roost': (['dragon_roost', 'scorched', 'scorch_marks'], [0, .05, .12, .25], 'The Dragon Roost: burnt stones round scorched earth, bones and embers'),
          'straw_bed': (['straw', 'straw_tufts'], [0, .02, .06, .18], 'The Straw Bed'), 'straw_bed_wide': (['straw', 'straw_tufts'], [0, .02, .06, .18], 'The Wide Straw Bed')}


def look(name, **more): return {k: v for k, v in ({'albedo': f'{T}{name}_albedo.png', 'normal': f'{T}{name}_normal.png', 'metallicRoughness': f'{T}{name}_orm.png', 'occlusion': f'{T}{name}_orm.png'} | more).items() if v is not None}


# The marks are equally rough everywhere (236 of 255): a number, and no picture of one colour.
MORE = {'dragon_roost': {'emissive': {'map': T + 'dragon_roost_glow.png', 'color': '#ffffff', 'strength': 4.0}}, 'scorch_marks': {'metallicRoughness': None, 'occlusion': None, 'roughness': .9255, 'metallic': 0, 'kind': 'cutout', 'doubleSided': True}, 'straw_tufts': {'kind': 'cutout', 'doubleSided': True}}
def step(name): looks, sizes, said = PIECES[name]; return {'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/stable/{name}.glb', 'lods': [f'../models/stable/{name}_lod{k}.glb' for k in (1, 2, 3)], 'pixelSizes': sizes, 'materialMap': {k: f'stable.{k}' for k in looks}, 'name': f'models/stable/{name}', 'stem': f'models_stable_{name}', 'mode': 'new', 'comment': said}
def lines(name): return [{'kind': 'blob', 'file': f'cooked/models_stable_{name}.blob'}, {'kind': 'resource', 'guid': model(name), 'type': 'keen::RenderModel', 'part': 0, 'file': f'cooked/models_stable_{name}.bin', 'mode': 'new', 'patch': [{'offset': 272, 'blob': f'cooked/models_stable_{name}.blob'}]}]


def among(path, key, ours, new, after):
    """Ours out and in again, behind the last of the war horn's."""
    text = path.read_text(); d = json.loads(text); rest = [e for e in d[key] if not ours(e)]; at = max(i for i, e in enumerate(rest) if after(e)) + 1; d[key] = rest[:at] + new + rest[at:]
    assert json.dumps(json.loads(text), indent=2, ensure_ascii=False).strip() == text.strip(), f'{path} is written another way than this would write it'
    path.write_text(json.dumps(d, indent=2, ensure_ascii=False) + ('\n' if text.endswith('\n') else ''))


if __name__ == '__main__':
    looks = sorted({k for v in PIECES.values() for k in v[0]}); (ROOT / 'blocks/stable.materials.json').write_text(json.dumps({'format': 1, 'comment': 'What players build for their mounts (art/stable, written by art/stable/wire.py).', 'materials': {f'stable.{k}': look(k, **MORE.get(k, {})) for k in looks}}, indent=2) + '\n')
    among(ROOT / 'assets/cook.json', 'steps', lambda s: str(s.get('name')).startswith('models/stable/'), [step(n) for n in PIECES], lambda s: s.get('name') == 'models/war-horn')
    done = [n for n in PIECES if (ROOT / f'assets/cooked/models_stable_{n}.bin').exists()]
    among(ROOT / 'assets/assets.json', 'entries', lambda e: 'models_stable_' in e['file'], [l for n in done for l in lines(n)], lambda e: 'models_war-horn' in e['file'])
    for n in PIECES: print(n, model(n), 'cooked' if n in done else 'not cooked yet')
