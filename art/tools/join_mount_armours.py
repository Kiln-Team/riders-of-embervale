#!/usr/bin/env python3
"""Puts the armours of the other animals into the mod: python3 art/tools/join_mount_armours.py [--check]   (Python 3.9, nothing else)

join_armours.py does it for the horse and the pegasus, whose armour is an item with a recipe and a picture. The other animals wear the same items; all that is new is what one looks like on them. So each
art/armour/mounts/<animal>-<key>.json says a model with its levels, the blocks of its materials, and which of the model's materials is which ("wears"). Written, the same each time however often it runs:

  blocks/mounts-armour.materials.json              what they are painted with
  assets/cook.json                                 a model step for each look: a coat with an armour on ("models/looks/<coat>-<key>"), behind those of the horse and the pegasus
  mounts/<animal>.json, mounts/drafts/<animal>.code.json   "armour": {"made": [...]}: only what is named there fits it (src/Mounts/Keeping.cs)

An armour goes on every coat of its animal: the armour's own materials are the same on each, everything else is that coat's. One that contradicts itself or the mod stops everything, and then nothing is
written. Run it after art/kit/game.py. Then cook."""
import argparse
import json
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import join_armours as J  # noqa: E402
from join_armours import Stop  # noqa: E402

FILES = 'art/armour/mounts'
MADE_BY = 'Made by art/tools/join_mount_armours.py from art/armour/mounts/*.json: change it there.'
BLOCKS = 'blocks/mounts-armour.materials.json'
SAID = re.compile(r'"armour": (?:false|true|\{[^{}]*\})')


def pictures(value):
    """Include maps in nested fields such as emissive."""
    if isinstance(value, dict):
        for nested in value.values():
            yield from pictures(nested)
    elif isinstance(value, str) and value.endswith('.png'):
        yield value


def delivered(mod):
    """Every small file, by animal, in the order of the armours."""
    found = {}
    for path in sorted((mod / FILES).glob('*.json')):
        doc = J.read_json(path)
        mount, key = doc.get('mount'), doc.get('armour')
        if doc.get('format') != 1 or path.stem != f'{mount}-{key}':
            raise Stop(f'{path.name}: format, mount or armour are not those of its name')
        if key not in J.KEYS:
            raise Stop(f'{path.name}: there is no armour {key}')
        model = doc['model']
        variants = model.get('coats', {})
        if not isinstance(variants, dict):
            raise Stop(f'{path.name}: model.coats must map coat names to models')
        files = [model['gltf'], *model['lods'], *pictures(doc['materials'])]
        for coat, variant in variants.items():
            if (not isinstance(variant, dict) or set(variant) != {'gltf', 'lods'}
                    or not isinstance(variant['lods'], list) or len(variant['lods']) != len(model['lods'])
                    or not all(isinstance(f, str) and f for f in [variant['gltf'], *variant['lods']])):
                raise Stop(f'{path.name}: {coat} needs its own gltf and the same number of lods')
            files.extend([variant['gltf'], *variant['lods']])
        gone = [f for f in dict.fromkeys(files) if not (mod / f).is_file()]
        if gone:
            raise Stop(f'{path.name}: not there: {", ".join(gone)}')
        found.setdefault(mount, []).append(doc)
    return {mount: sorted(docs, key=lambda d: J.KEYS.index(d['armour'])) for mount, docs in sorted(found.items())}


def looks(mod, cook, mount, docs):
    """The model steps of one animal in its armours."""
    animal = J.read_json(mod / f'mounts/{mount}.json')
    steps = {s['name']: s for s in cook['steps'] if s.get('op') == 'model'}
    coats = {coat['key']: steps[coat['model']] for coat in animal['coats'] if coat.get('model') in steps}
    if len(coats) != len(animal['coats']):
        raise Stop(f'{mount}: assets/cook.json has no model step of {", ".join(c["key"] for c in animal["coats"] if c["key"] not in coats)}')
    joints = {key: J.Model.of(mod / 'assets' / step['gltf']).joints for key, step in coats.items()}
    made = []
    for doc in docs:
        key, wears, model = doc['armour'], doc['wears'], doc['model']
        short = {re.sub(f'^{mount}-', '', c) for c in coats}
        if {re.sub(f'^{mount}-', '', c) for c in doc['coats']} != short:
            raise Stop(f'{mount}-{key}: made for {", ".join(doc["coats"])}, but the animal has {", ".join(sorted(short))}. What isn\'t made for every coat fits none')
        if len(model['pixelSizes']) != 1 + len(model['lods']) or model['pixelSizes'] != sorted(model['pixelSizes']):
            raise Stop(f'{mount}-{key}: pixelSizes has to say one for the model and one for each level, from near to far')
        variants = model.get('coats', {})
        if extra := sorted(variants.keys() - coats.keys()):
            raise Stop(f'{mount}-{key}: unknown model coat {", ".join(extra)}')
        if set(wears.values()) != set(doc['materials']):
            raise Stop(f'{mount}-{key}: what it wears and its materials are not the same: {", ".join(sorted(set(wears.values()) ^ set(doc["materials"])))}')
        wears = {key: doc['materials'][name] if isinstance(doc['materials'][name], str) else name for key, name in wears.items()}
        for coat, own in coats.items():
            shape = variants.get(coat, model)
            files = [mod / f for f in (shape['gltf'], *shape['lods'])]
            for file in files:
                J.same_bones(f'{mount}-{key} on {coat}', file, joints[coat])
            drawn = sorted({m for file in files for m in J.Model.of(file).materials})
            if len(drawn) > J.MOST_MATERIALS:
                raise Stop(f'{mount}-{key} on {coat}: {len(drawn)} materials, the cook takes {J.MOST_MATERIALS}')
            if idle := sorted(set(wears) - set(drawn)):
                raise Stop(f'{mount}-{key} on {coat}: wears {", ".join(idle)}, but its model isn\'t drawn with that')
            materials = {**own['materialMap'], **wears}
            if nameless := [m for m in drawn if m not in materials]:
                raise Stop(f'{mount}-{key} on {coat}: drawn with {", ".join(nameless)}, and nothing says what that is')
            name = f'{J.LOOKS}{coat}-{key}'
            made.append({'tool': 'modelcook', 'op': 'model', 'gltf': '../' + shape['gltf'], 'lods': ['../' + f for f in shape['lods']], 'pixelSizes': model['pixelSizes'], 'skeleton': own['skeleton'],
                         'materialMap': {m: materials[m] for m in drawn}, 'name': name, 'stem': name.replace('/', '_'), 'mode': 'new', 'comment': MADE_BY})
    return made


def materials(mod, animals):
    theirs, mine, aliases = {}, {}, {}
    for file in sorted((mod / 'blocks').glob('*.json')):
        if file.name != Path(BLOCKS).name:
            theirs.update(J.read_json(file, comments=True).get('materials', {}))
    for mount, docs in animals.items():
        for doc in docs:
            for name, block in doc['materials'].items():
                if not re.fullmatch(rf'{mount}\.armour\.{doc["armour"]}(\.\w+)?', name):
                    raise Stop(f'{mount}-{doc["armour"]}: its material {name} has to be called {mount}.armour.{doc["armour"]}, or that with one more word')
                if name in theirs:
                    raise Stop(f'{mount}-{doc["armour"]}: another file has a material {name} already')
                if isinstance(block, dict):
                    mine[name] = block
                elif isinstance(block, str):
                    aliases[name] = block
                else:
                    raise Stop(f'{name}: expected a material block or the name of one')
    # Modelcook resolves a raw GUID against the game archive, never against a dependency.
    for name, target in aliases.items():
        if target not in mine and target not in theirs:
            raise Stop(f'{name}: no local material {target}')
    return mine


def says(mod, name, made):
    """An animal's file with what is made for it. The rest of it stays as it was written, to the last blank."""
    text = (mod / name).read_text(encoding='utf-8')
    if len(SAID.findall(text)) != 1:
        raise Stop(f'{name}: it has to say "armour" once, in its parts')

    def now(found):
        if not made:
            return '"armour": false'
        # What else is said about them, in which it can lie down or drink, was written by hand (src/Mounts/Keeping.cs).
        said = json.loads('{' + found.group(0) + '}')['armour'] or {}
        rest = ''.join(f', "{key}": {json.dumps(value)}' for key, value in said.items() if key != 'made')
        return '"armour": {"made": [' + ', '.join(f'"{key}"' for key in made) + ']' + rest + '}'
    return SAID.sub(now, text)


def main(argv=None):
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument('--pack', type=Path)
    ask.add_argument('mod', nargs='?', default=Path(__file__).resolve().parents[2], type=Path)
    ask.add_argument('--check', action='store_true', help='write nothing, say what would change')
    given = ask.parse_args(argv)
    mod = (given.pack or given.mod).resolve()
    J.Model._known.clear()
    try:
        cook, animals = J.read_json(mod / 'assets/cook.json'), delivered(mod)
        steps = [step for mount, docs in animals.items() for step in looks(mod, cook, mount, docs)]
        blocks = materials(mod, animals)
        kept = [s for s in cook['steps'] if s.get('comment') != MADE_BY]
        if both := {s['name'] for s in steps} & {s['name'] for s in kept if s.get('op') == 'model'}:
            raise Stop(f'assets/cook.json has {", ".join(sorted(both))} already, from somewhere else')
        at = max(i for i, s in enumerate(kept) if s.get('op') == 'model' and s.get('skeleton')) + 1
        files = {BLOCKS: J.as_json({'format': 1, 'comment': MADE_BY, 'materials': blocks}) if blocks else None,
                 'assets/cook.json': J.as_json({**cook, 'steps': kept[:at] + steps + kept[at:]})}
        for path in sorted((mod / 'mounts/drafts').glob('*.code.json')):
            mount = path.name[:-len('.code.json')]
            # A draft can be in progress before game.py has produced a mod animal.
            if mount not in animals and not (mod / f'mounts/{mount}.json').exists():
                continue
            made = [doc['armour'] for doc in animals.get(mount, [])]
            files.update({name: says(mod, name, made) for name in (f'mounts/drafts/{mount}.code.json', f'mounts/{mount}.json')})
        if unknown := [m for m in animals if f'mounts/{m}.json' not in files]:
            raise Stop(f'there is no animal {", ".join(unknown)}')
    except Stop as e:
        print(f'STOPPED, nothing is written: {e}')
        return 1
    changed = []
    for name, text in files.items():
        path = mod / name
        if (path.read_bytes() if path.is_file() else None) == (None if text is None else text.encode('utf-8')):
            continue
        changed.append(name + (' (gone)' if text is None else ''))
        if given.check:
            continue
        if text is None:
            path.unlink()
        else:
            path.write_bytes(text.encode('utf-8'))
    for mount, docs in animals.items():
        print(f'{mount}: {", ".join(d["armour"] for d in docs)}; {sum(s["skeleton"] == mount for s in steps)} looks')
    print(f'{len(blocks)} materials, {len(steps)} model steps to cook')
    print(('would write: ' if given.check else 'written: ') + (', '.join(changed) or 'nothing, all of it was there already'))
    return 0


if __name__ == '__main__':
    sys.exit(main())
