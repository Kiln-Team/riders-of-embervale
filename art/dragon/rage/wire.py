#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wire.py: her second look, in which her fire shows between her plates (art/dragon/rage/paint.py paints it): its materials in blocks/dragon.materials.json, its two steps in assets/cook.json, its lines in
assets/assets.json and src/Dragon/Show/DragonGlow.Made.cs. Everything of it but the glow is taken from her calm look, so run this again after a change there. Once before the cook, and once after it: only when the
cooked files are there does the mod use them. Never change a name a guid is made from."""
import copy
import json
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'art/trap'))
import wire as trap          # noqa: E402  how steps and lines are put among the others

LOOKS = {'a': 'dragon', 'b': 'dragon_b'}
# In the game's own number, at full breath: DragonGlow turns it down to half while she rages. Her eyes are in the picture of her head, so bright that at half they are as in her calm look.
STRENGTH = 4
guid = lambda name: str(uuid.uuid5(trap.MODELS, f'kiln-warhorse:model:models/{name}'))


def materials():
    p = ROOT / 'blocks/dragon.materials.json'; d = json.loads(p.read_text()); all_ = {k: v for k, v in d['materials'].items() if '.rage.' not in k}
    for look in LOOKS:
        for part in ('head', 'body'):
            one = all_[f'dragon.{look}.rage.{part}'] = copy.deepcopy(all_[f'dragon.{look}.{part}']); one['emissive'] = {'map': f'models/textures/dragon/half/{part}_rage.png', 'color': '#ffffff', 'strength': STRENGTH}
    d['materials'] = all_; p.write_text(json.dumps(d, indent=2, ensure_ascii=False) + '\n')


def step(look, calm):
    s = copy.deepcopy(calm); s['materialMap'] = {k: v.replace(f'dragon.{look}.', f'dragon.{look}.rage.') if v.endswith(('.head', '.body')) else v for k, v in s['materialMap'].items()}
    s.update(name=f'models/{LOOKS[look]}_rage', stem=f'models_{LOOKS[look]}_rage', comment='The same while she rages: the fire in her shows between her plates. Same mesh, other materials (art/dragon/rage)'); return s


# The mesh is the calm one's, stored once.
line = lambda name: {'kind': 'resource', 'guid': guid(f'{name}_rage'), 'type': 'keen::RenderModel', 'part': 0, 'file': f'cooked/models_{name}_rage.bin', 'mode': 'new', 'patch': [{'offset': 272, 'blob': f'cooked/models_{name}.blob'}]}
MADE = """// SPDX-License-Identifier: MIT
// Made by art/dragon/rage/wire.py: change it there.
namespace WarHorse;

internal sealed partial class DragonGlow
{
    /// <summary>False: her second look isn't cooked yet, and nobody asks the game for it.</summary>
    internal static bool Cooked => %s;
    /// <summary>Her colours, and the model of each with the fire in it, as the cook knows it.</summary>
    internal static (string Name, string Model)[] Raging => [%s];
}
"""

if __name__ == '__main__':
    materials(); cook = json.loads((ROOT / 'assets/cook.json').read_text())['steps']; calm = {s.get('name'): s for s in cook}
    ours = lambda s: str(s.get('name', '')) in [f'models/{n}_rage' for n in LOOKS.values()]
    trap.among(ROOT / 'assets/cook.json', 'steps', ours, [step(k, calm[f'models/{n}']) for k, n in LOOKS.items()], lambda s: s.get('name') in [f'models/{n}' for n in LOOKS.values()])
    made = ROOT / 'src/Dragon/Show/DragonGlow.Made.cs'; cooked = all((ROOT / f'assets/cooked/models_{n}_rage.bin').exists() for n in LOOKS.values())
    # A checkout without the cooked files knows nothing about them.
    if not (ROOT / 'assets/cooked/models_dragon.bin').exists(): cooked = made.exists() and 'Cooked => true' in made.read_text()
    if cooked: trap.among(ROOT / 'assets/assets.json', 'entries', lambda e: any(f'models_{n}_rage.' in e['file'] for n in LOOKS.values()), [line(n) for n in LOOKS.values()], lambda e: e['file'] in [f'cooked/models_{n}.bin' for n in LOOKS.values()])
    made.write_text(MADE % (str(cooked).lower(), ', '.join(f'("{k}", "models/{n}_rage")' for k, n in LOOKS.items())))
    print('written: 4 materials, 2 models;', 'cooked, and used' if cooked else 'NOT COOKED YET: run me again after the cook')
