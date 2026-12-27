#!/usr/bin/env python3
"""Puts the armours into the mod: python3 art/tools/join_armours.py [--all] [--without t3,l2] [--try bay=t1,black=t6]   (Python 3.9, nothing else)

Reads art/armour/<key>.json of every armour that is there, the coats of blocks/creatures.json with their model steps in assets/cook.json, and
art/armour/*.recipes.json. Writes, the same each time however often it runs:

  blocks/armour.items.json, blocks/armour.materials.json     the items and what the armours are painted with
  blocks/creatures.json, blocks/wild.json                    only which model a creature is made with, and which graph moves a wild one
  assets/cook.json                                           a model step for each look: a coat with an armour on ("models/looks/<coat>-<key>")
  src/HorseModels.Made.cs                                     which looks there are, for the code
  content/horse-armor.json, content/horse-armor-legend.json  the recipes
  i18n/*.json                                                the names ("armor/<key>")
  CREDITS.md                                                 its own part of it

An armour that isn't delivered yet is left out and named; the mod builds without it. One that contradicts itself or the mod stops everything, and
then nothing is written. Run it after art/model/make_blocks.py and art/pegasus/make_blocks.py: they write the coats' own steps. Then cook, and
KIT/share_meshes.py.

A coat has up to three models of its own: "models/warhorse_<coat>" in the armour that the first horses came in, "models/tack_<coat>" with saddle and
bridle, "models/wild_<coat>" with nothing. Where the last two are there, a tamed horse is made with the second and a wild one with the third.
A pegasus wears nothing but an armour (BAREBACK): without one a tamed one is made with "models/wild_<coat>" too, and looks as it did in the wild.

Nothing rattles on a wild horse: where blocks/ has a graph "<skeleton>-bare", the horse's moves without the sounds of its tack, the wild ones have that.
A tamed one's graph stays as it is, because a living body can't get another one and an armour may be put on it any day; what it sounds like
without one is src/Sounds/TackSounds.cs.

A look costs no creature: a horse's body is made by the creature of its coat, and the game changes the model on the living body (Kiln
0.2.0-dev.33.28). So all looks of the horse need the same skeleton, and all of the pegasus; that is checked here, joint by joint. An older
Kiln can't change a model. For a test build there --try gives a coat's own creature one look for good, whatever the horse wears; the next run
without it takes it back.

--all       a release: an armour that is missing is a mistake
--without   leaves out what is there"""
import argparse
import json
import re
import struct
import sys
import uuid
from pathlib import Path

MOD = 'kiln-warhorse'
IDS = uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77')      # Kiln's own rule for the ids of what a mod makes (tools/animcook/anicook/graphgen.py)
KEYS = ('t1', 't2', 't3', 't4', 'today', 't5', 't6', 't7', 'l1', 'l2', 'l3', 'l4')
WAITS = {}                                                   # key -> why: delivered, and not to go in yet
LANGUAGES = ('en', 'de', 'fr')
LOOKS = 'models/looks/'
BARE_MOVES = '{}-bare'                                        # a skeleton's graph for a body with nothing on
BARE = {'tack': 'models/tack_{}', 'wild': 'models/wild_{}'}   # a coat's own models with less on than its creature's body has
BAREBACK = ('pegasus',)                                       # skeletons of animals that nobody puts a saddle on: without an armour they are as they were in the wild
WILD = 'wild-horse'                                          # src/Wild/WildKinds.cs
MOST_MATERIALS = 12                                          # the most any model of the game has; the cook takes more, but nobody has seen it work
DEFAULT_COAT = 'bay'                                         # src/StableTypes.cs, Liveries.Default: its creature has no coat in its name
PREFIX = 'war-horse'
TACK = ('WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth')
RECIPES = {'horse-armor.recipes.json': 'content/horse-armor.json', 'horse-armor-legend.recipes.json': 'content/horse-armor-legend.json'}
CREDITS = ('<!-- horse armour: written by art/tools/join_armours.py -->', '<!-- end of horse armour -->')


class Stop(Exception):
    """What nobody but its maker can put right. Nothing is written."""


def id_of(kind, name):
    return str(uuid.uuid5(IDS, f'{MOD}:{kind}:{name}'))


# ------------------------------------------------------------------------------------------------------------------------------------ files

def read_json(path, comments=False):
    text = path.read_text(encoding='utf-8')
    if comments:
        text = ''.join(line for line in text.splitlines(True) if not line.lstrip().startswith('//'))
    try:
        return json.loads(text)
    except ValueError as e:
        raise Stop(f'{path.name} is no JSON: {e}')


def as_json(value):
    return json.dumps(value, indent=2, ensure_ascii=False) + '\n'


class Model:
    """What a .glb says about itself: the materials it is drawn with, and its joints in their order."""
    _known = {}

    def __init__(self, path):
        with open(path, 'rb') as f:
            head = f.read(20)
            if len(head) < 20 or head[:4] != b'glTF' or head[16:20] != b'JSON':
                raise Stop(f'{path} is no .glb')
            doc = json.loads(f.read(struct.unpack('<I', head[12:16])[0]))
        names = [m.get('name') for m in doc.get('materials', [])]
        self.materials = sorted({names[p['material']] for m in doc.get('meshes', []) for p in m['primitives'] if 'material' in p})
        self.joints = [doc['nodes'][j].get('name') for j in doc['skins'][0]['joints']] if doc.get('skins') else []

    @classmethod
    def of(cls, path):
        path = Path(path).resolve()
        if path not in cls._known:
            cls._known[path] = cls(path)
        return cls._known[path]


# ------------------------------------------------------------------------------------------------------------------------------ what there is

class Animal:
    """The horse or the pegasus: one creature, one skeleton, one or more coats."""

    def __init__(self, skeleton, joints_of, body):
        self.skeleton, self.joints_of, self.body, self.coats, self.armours = skeleton, joints_of, body, {}, []

    @property
    def flies(self):
        return self.skeleton == 'pegasus'


class Coat:
    """A horse's own hair and hooves; the model that its armours are painted like, the one in the armour of the first horses, the wild one's, and the one it is
    drawn with while it wears no armour (`plain`). They are the same where there is only one."""

    def __init__(self, key, creature, first, tack=None, wild=None):
        self.key, self.creature, self.first, self.step, self.wild = key, creature, first, tack or first, wild or first
        self.plain = self.wild if first['skeleton'] in BAREBACK else self.step
        self.materials = {**first['materialMap'], **self.step['materialMap']}

    def wears(self, tack):
        self.materials.update({m: name for m, name in tack.items() if name})
        for tuft in ('WH_TuftF', 'WH_TuftR'):
            self.materials.setdefault(tuft, self.materials.get('WH_Hair'))


class Armour:
    """One small file: meshes of its own or the horse's, and for each item what its materials are called."""

    def __init__(self, key, doc):
        self.key, self.doc, self.items = key, doc, doc.get('items', [])
        self.materials = doc.get('materials', {})

    def mesh(self, animal, own):
        """Its model on this animal, as in a model step; None when it doesn't go on it."""
        found = self.doc.get('pegasus') if animal.flies else self.doc.get('model')
        if found:
            return {'gltf': '../' + found['gltf'], 'lods': ['../' + f for f in found['lods']], 'pixelSizes': found['pixelSizes']}
        return None if animal.flies or self.doc.get('pegasus') else {k: own[k] for k in ('gltf', 'lods', 'pixelSizes')}

    def files(self):
        for model in ('model', 'pegasus'):
            if model in self.doc:
                yield self.doc[model]['gltf']
                yield from self.doc[model]['lods']
        for block in self.materials.values():
            for value in block.values():
                value = value.get('map') if isinstance(value, dict) else value
                if isinstance(value, str) and value.endswith('.png'):
                    yield value
        for item in self.items:
            yield item['icon']


def animals(mod, cook):
    """The coats, from the creatures and the model steps they have without this script. The last word of a coat's name is its key."""
    creatures = read_json(mod / 'blocks/creatures.json')['creatures']
    bodies = {}
    for file in sorted((mod / 'blocks').glob('*.json')):
        bodies.update(read_json(file, comments=True).get('bodies', {}))
    steps = {s['name']: s for s in cook['steps'] if s.get('op') == 'model' and not s['name'].startswith(LOOKS)}
    skeletons = {s['name']: s['gltf'] for s in cook['steps'] if s.get('op') == 'skeleton'}
    found = {}
    for name, creature in creatures.items():
        if name != PREFIX and not name.startswith(PREFIX + '-'):
            continue
        key = name[len(PREFIX) + 1:] or DEFAULT_COAT
        own = bodies[creature['body']]['model'][:-len('.glb')]
        step = steps.get(f'{own}_{key}') or steps.get(own)
        if step is None or (step['name'] == own and key != DEFAULT_COAT and creature['body'] == creatures[PREFIX]['body']):
            raise Stop(f'{name}: assets/cook.json has no model step {own}_{key}')
        animal = found.setdefault(step['skeleton'], Animal(step['skeleton'], mod / 'assets' / skeletons[step['skeleton']], own))
        coat = animal.coats[key] = Coat(key, name, step, *(steps.get(kind.format(key)) for kind in BARE.values()))
        if any(s['skeleton'] != step['skeleton'] for s in (coat.step, coat.wild)):
            raise Stop(f'{name}: its models are not all on the skeleton {step["skeleton"]}')
        # With an armour on, saddle and bridle are what its maker saw them as: those of the first coat, not in the colours of beta.1's armour.
        coat.wears({m: next(iter(animal.coats.values())).materials.get(m) for m in TACK})
    for animal in found.values():
        for kind, model in BARE.items():
            without = [key for key in animal.coats if model.format(key) not in steps]
            if without and len(without) < len(animal.coats):
                raise Stop(f'{animal.skeleton}: some coats have a model {model.format("<coat>")}, but not {", ".join(without)}')
    return list(found.values())


def armours(mod, without):
    """Those that are delivered, and a line for each that isn't."""
    here, missing = [], []
    if set(without) - set(KEYS):
        raise Stop(f'--without: there is no {", ".join(sorted(set(without) - set(KEYS)))}')
    for key in KEYS:
        path = mod / 'art/armour' / f'{key}.json'
        if key in without or key in WAITS:
            missing.append(f'{key}: {"left out by --without" if key in without else WAITS[key]}')
            continue
        if not path.is_file():
            missing.append(f'{key}: there is no art/armour/{key}.json')
            continue
        armour = Armour(key, read_json(path))
        if armour.doc.get('format') != 1 or armour.doc.get('armour') != key or not armour.items:
            raise Stop(f'art/armour/{key}.json: format, armour or items are not those of {key}')
        gone = [f for f in dict.fromkeys(armour.files()) if not (mod / f).is_file()]
        if gone:
            missing.append(f'{key}: {len(gone)} file(s) not there: {", ".join(gone[:3])}{" ..." if len(gone) > 3 else ""}')
        else:
            here.append(armour)
    return here, missing


# -------------------------------------------------------------------------------------------------------------------------------- the looks

def same_bones(who, path, joints):
    mine = Model.of(path).joints
    if mine == joints:
        return
    at = next((i for i, (a, b) in enumerate(zip(mine, joints)) if a != b), min(len(mine), len(joints)))
    has, wants = (names[at] if at < len(names) else 'none' for names in (mine, joints))
    raise Stop(f'{who}: {path.name} has another skeleton. A horse can only change between models with the same joints in the same order: '
               f'joint {at} is {has} and must be {wants} ({len(mine)} joints, must be {len(joints)})')


def look(mod, animal, coat, armour, item):
    """THE ONE PLACE where a coat and an armour become a body: here a model with its materials, cooked for itself. (When Kiln changes materials
    alone, one model for each armour is enough, and this hands on the coat's list and the armour's.)"""
    who = f'{item["key"]} on {coat.key}'
    mesh = armour.mesh(animal, coat.first)
    drawn = sorted({m for f in (mesh['gltf'], *mesh['lods']) for m in Model.of(mod / 'assets' / f).materials})
    if len(drawn) > MOST_MATERIALS:
        raise Stop(f'{who}: {len(drawn)} materials, the cook takes {MOST_MATERIALS}')
    materials = {**coat.materials, **item['wears']}
    nameless = [m for m in drawn if not materials.get(m)]
    if nameless:
        raise Stop(f'{who}: {mesh["gltf"][3:]} is drawn with {", ".join(nameless)}, and nothing says what that is')
    name = f'{LOOKS}{coat.key}-{item["key"]}'
    return {'tool': 'modelcook', 'op': 'model', **mesh, 'skeleton': animal.skeleton, 'materialMap': {m: materials[m] for m in drawn},
            'name': name, 'stem': name.replace('/', '_'), 'mode': 'new', 'comment': f'{coat.step.get("comment", coat.key)}, {item["name"]["en"]}'}


def looks(mod, kinds, here):
    steps = []
    for animal in kinds:
        joints = Model.of(animal.joints_of).joints
        if not joints:
            raise Stop(f'{animal.joints_of.name} has no skeleton')
        for coat in animal.coats.values():
            for f in dict.fromkeys(f for step in (coat.first, coat.step, coat.wild) for f in (step['gltf'], *step['lods'])):
                same_bones(coat.key, mod / 'assets' / f, joints)
        for armour in here:
            mesh = armour.mesh(animal, next(iter(animal.coats.values())).first)
            if mesh is None:
                continue
            for f in (mesh['gltf'], *mesh['lods']):
                same_bones(armour.key, mod / 'assets' / f, joints)
            for item in armour.items:
                animal.armours.append(item['key'])
                steps += [look(mod, animal, coat, armour, item) for coat in animal.coats.values()]
    for armour in here:
        # A name nobody draws with is a slip of the pen: the piece would be there and look like something else.
        meshes = [armour.mesh(animal, next(iter(animal.coats.values())).first) for animal in kinds]
        drawn = {m for mesh in meshes if mesh for f in (mesh['gltf'], *mesh['lods']) for m in Model.of(mod / 'assets' / f).materials}
        for item in armour.items:
            idle = sorted(set(item['wears']) - drawn)
            if idle:
                raise Stop(f'{item["key"]}: wears {", ".join(idle)}, but no model of {armour.key} is drawn with that')
    return steps


# --------------------------------------------------------------------------------------------------------------------------- everything else

def items_of(here):
    items = {}
    for armour in here:
        for item in armour.items:
            for field in ('name', 'description'):
                if any(not (item.get(field) or {}).get(l) or item[field][l] == '...' for l in LANGUAGES):
                    raise Stop(f'{item["key"]}: {field} is not there in {", ".join(LANGUAGES)}')
            block = {'name': item['name']['en'], 'description': item['description']['en'],
                     'texts': {l: {'name': item['name'][l], 'description': item['description'][l]} for l in LANGUAGES[1:]}, 'stack': 1}
            if item.get('rarity'):
                block['rarity'] = item['rarity'].lower()
            block['visual'] = {'icon': item['icon']}
            if f'horse-armor-{item["key"]}' in items:
                raise Stop(f'{item["key"]} is there twice')
            items[f'horse-armor-{item["key"]}'] = block
    return items


def materials_of(mod, here):
    theirs, mine = {}, {}
    for file in sorted((mod / 'blocks').glob('*.json')):
        if file.name != 'armour.materials.json':
            theirs.update(read_json(file, comments=True).get('materials', {}))
    for armour in here:
        for name, block in armour.materials.items():
            if name in mine or name in theirs:
                raise Stop(f'{armour.key}: another file has a material {name} already')
            mine[name] = block
    for armour in here:
        for item in armour.items:
            for slot, name in item['wears'].items():
                if name not in mine and name not in theirs:
                    raise Stop(f'{item["key"]}: {slot} is {name}, and nobody says what that is')
    return mine


def known_to_the_code(mod, here):
    """The rows of src/HorseArmors.cs are there for all of them, also for those to come. They have to say what the small files say."""
    code = (mod / 'src/HorseArmors.cs').read_text(encoding='utf-8')
    rows = {key: 8 if tier == 'Legends' else int(tier) for key, tier in re.findall(r'new\("([\w-]+)", (\w+), "armor/', code)}
    hits = [float(x) for x in re.search(r'Hits = \[([^\]]+)\]', code).group(1).split(',')]
    for armour in here:
        for item in armour.items:
            if item['key'] not in rows:
                raise Stop(f'{item["key"]}: src/HorseArmors.cs has no row for it')
            if abs(hits[rows[item['key']]] - item['hit']) > 1e-9:
                raise Stop(f'{item["key"]}: hit is {item["hit"]}, src/HorseArmors.cs says {hits[rows[item["key"]]]}')


def recipes(mod, here):
    """The recipes of those that are there. Station, tab and amounts are what an armour's small file says; the id, the knowledge it asks for, and
    whatever the small file leaves out, are those of the two files beside it. Where the two differ is said."""
    wanted = {f'{MOD}.horse-armor-{i["key"]}': i for a in here for i in a.items}
    files, notes, made = {}, [], []
    for source, target in RECIPES.items():
        path = mod / 'art/armour' / source
        doc = read_json(path, comments=True)
        about = ''.join(line for line in path.read_text(encoding='utf-8').splitlines(True) if line.lstrip().startswith('//'))
        mine = [r for r in doc['recipes']['add'] if r['outputs'][0]['item'] in wanted]
        for recipe in mine:
            item = wanted[recipe['outputs'][0]['item']]
            made.append(item['key'])
            own = item.get('recipe') or {}
            if 'needs' in own:
                if not own['needs'] or any(type(n) is not int or n < 1 for n in own['needs'].values()):
                    raise Stop(f'{item["key"]}: its recipe needs whole numbers of something')
                if own['needs'] != {i['item']: i['count'] for i in recipe['inputs']}:
                    notes.append(f'{item["key"]}: its small file asks for other things than {source}; the small file counts')
                recipe['inputs'] = [{'item': i, 'count': n} for i, n in own['needs'].items()]
            recipe.update({field: own[field] for field in ('station', 'menuGroup') if field in own})
        files[target] = about + recipe_text({**doc, 'recipes': {'add': mine}}) if mine else None
    for item in wanted.values():
        # The five colours of beta.1 can't be made: they have a name with a dash.
        if made.count(item['key']) != (0 if '-' in item['key'] else 1):
            raise Stop(f'{item["key"]}: {made.count(item["key"])} recipes for it in art/armour/*.recipes.json')
    return files, notes


def recipe_text(doc):
    """As content/horn.json is written: a line for each thing it takes."""
    text = as_json(doc)
    return re.sub(r'\{\s*"item": ("[^"]*"),\s*"count": (\d+)\s*\}', r'{ "item": \1, "count": \2 }', text)


def names(mod, here):
    files = {}
    for language in LANGUAGES:
        path = mod / 'i18n' / f'{language}.json'
        texts = read_json(path)
        for armour in here:
            for item in armour.items:
                english = item['name']['en']
                texts[f'armor/{item["key"]}'] = english if language == 'en' else {'en': english, 'text': item['name'][language]}
        files[f'i18n/{language}.json'] = as_json(texts)
    return files


def credits(mod, here):
    text = (mod / 'CREDITS.md').read_text(encoding='utf-8')
    begin, end = CREDITS
    before, _, rest = text.partition(begin)
    after = rest.partition(end)[2] if rest else ''
    if not here:
        return before.rstrip() + '\n' + ('\n' + after.lstrip() if after.strip() else '') if rest else text
    lines = [f'- {a.items[0]["name"]["en"] if len(a.items) == 1 else "The armor of 1.0.0-beta.1 in its five colors"}: {a.doc.get("credits") or "own work"}' for a in here]
    part = '\n'.join([begin, '## Horse armor', '', *lines, end])
    return f'{before.rstrip()}\n\n{part}\n{after}' if not rest else before + part + after


def code(kinds):
    def quoted(words):
        return ', '.join(f'"{w}"' for w in words)

    def table(models):
        return 'new() {\n                ' + ',\n                '.join(f'["{key}"] = "{name}"' for key, name in models.items()) + ',\n            }'
    rows = []
    for animal in kinds:
        # What has models as an armour like any other needs no list of its own.
        firsts = {c.key: c.first['name'] for c in animal.coats.values() if c.first is not c.step} if not any(k.startswith('t4-') for k in animal.armours) else {}
        rows.append(f'        new({table({c.key: c.plain["name"] for c in animal.coats.values()})},\n            [{quoted(animal.armours)}]'
                    + (f', {table(firsts)}' if firsts else '') + '),')
    return '\n'.join([
        '// SPDX-License-Identifier: MIT',
        '// Made by art/tools/join_armours.py from art/armour/*.json: change it there and run it again.',
        'namespace WarHorse;', '',
        'internal sealed partial class HorseModels', '{',
        '    /// <summary>The horse and the pegasus: the model of each coat without armour, what there is a model of on every one of them, and each coat in the',
        '    /// armour of the first horses.</summary>',
        '    internal static readonly HorseModels Made = new(', '    [', *rows, '    ]);', '}', ''])


def tried(mod, cook, kinds, steps, wishes):
    """blocks/creatures.json with each coat's own model again, or with the look a test build wants to see on it."""
    doc = read_json(mod / 'blocks/creatures.json')
    there = {s['name'] for s in steps}
    for animal in kinds:
        for coat in animal.coats.values():
            tune, wish = doc['creatures'][coat.creature]['ai']['tune'], wishes.pop(coat.key, None)
            name = coat.plain['name'] if wish is None else f'{LOOKS}{coat.key}-{wish}'
            if wish is not None and name not in there:
                raise Stop(f'--try {coat.key}={wish}: there is no such look')
            rest = {k: v for k, v in tune.items() if k != 'ModelResource.model'}
            # A creature needn't name its body's own model.
            model = {} if name == animal.body else {'ModelResource.model': id_of('model', name)}
            doc['creatures'][coat.creature]['ai']['tune'] = {**model, **rest}
    if wishes:
        raise Stop(f'--try: there is no coat {", ".join(wishes)}')
    return as_json(doc)


def herds(mod, kinds):
    """blocks/wild.json with the model of each coat in the wild, and what moves it."""
    path = mod / 'blocks/wild.json'
    if not path.is_file():
        return None
    doc = read_json(path)
    tame = read_json(mod / 'blocks/creatures.json')['creatures']
    graphs = {name for file in (mod / 'blocks').glob('*.json') for name in read_json(file, comments=True).get('animations', {})}
    for animal in kinds:
        bare = BARE_MOVES.format(animal.skeleton)
        for coat in animal.coats.values():
            creature = doc['creatures'].get(WILD if coat.key == DEFAULT_COAT else f'{WILD}-{coat.key}')
            if creature is None:
                continue
            rest = {k: v for k, v in creature['ai']['tune'].items() if k != 'ModelResource.model'}
            model = {} if coat.wild['name'] == animal.body else {'ModelResource.model': id_of('model', coat.wild['name'])}
            creature['ai']['tune'] = {**model, **rest}
            moves = bare if bare in graphs and coat.wild['name'] != coat.step['name'] else tame[coat.creature].get('animation')
            if moves:
                creature['animation'] = moves
    return as_json(doc)


def main(argv=None):
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument('mod', nargs='?', default=Path(__file__).resolve().parents[2], type=Path)
    ask.add_argument('--all', action='store_true')
    ask.add_argument('--without', default='', type=lambda s: [k for k in s.split(',') if k])
    ask.add_argument('--try', dest='wishes', default={}, type=lambda s: dict(w.split('=') for w in s.split(',') if w))
    given = ask.parse_args(argv)
    mod = given.mod.resolve()
    Model._known.clear()
    try:
        cook = read_json(mod / 'assets/cook.json')
        kinds = animals(mod, cook)
        here, missing = armours(mod, given.without)
        if given.all and missing:
            raise Stop('--all, but:\n  ' + '\n  '.join(missing))
        steps = looks(mod, kinds, here)
        items, materials = items_of(here), materials_of(mod, here)
        known_to_the_code(mod, here)
        content, notes = recipes(mod, here)
        made_by = 'Made by art/tools/join_armours.py from art/armour/*.json: change it there.'
        # The looks of the other animals are join_mount_armours.py's, the dragon's are art/dragon/armour/join.py's: they stay, behind these.
        ours = {animal.skeleton for animal in kinds}
        mine = [s.get('op') == 'model' and s['name'].startswith(LOOKS) and s.get('skeleton') in ours for s in cook['steps']]
        kept = [s for s, one in zip(cook['steps'], mine) if not one]
        # Where they were; the first time behind the last model with a skeleton.
        at = mine.index(True) if True in mine else max(i for i, s in enumerate(kept) if s.get('op') == 'model' and s.get('skeleton') and not s['name'].startswith(LOOKS)) + 1
        files = {
            'blocks/armour.items.json': as_json({'format': 1, 'comment': made_by, 'items': items}) if items else None,
            'blocks/armour.materials.json': as_json({'format': 1, 'comment': made_by, 'materials': materials}) if materials else None,
            'assets/cook.json': as_json({**cook, 'steps': kept[:at] + steps + kept[at:]}),
            'blocks/creatures.json': tried(mod, cook, kinds, steps, dict(given.wishes)),
            'blocks/wild.json': herds(mod, kinds),
            'src/HorseModels.Made.cs': code(kinds),
            'CREDITS.md': credits(mod, here),
            **content, **names(mod, here),
        }
    except Stop as e:
        print(f'STOPPED, nothing is written: {e}')
        return 1
    changed = []
    for name, text in files.items():
        path = mod / name
        if text is None:
            if path.is_file():
                path.unlink()
                changed.append(f'{name} (gone)')
        elif not path.is_file() or path.read_bytes() != text.encode('utf-8'):
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(text.encode('utf-8'))
            changed.append(name)
    for animal in kinds:
        print(f'{animal.skeleton}: {len(animal.coats)} coat(s) x {len(animal.armours)} armour(s) = {len(animal.coats) * len(animal.armours)} looks'
              f'{": " + ", ".join(animal.armours) if animal.armours else ""}; {len(Model.of(animal.joints_of).joints)} joints, the same in every model')
    print(f'{len(items)} items, {len(materials)} materials, {len(steps)} model steps to cook')
    for line in missing:
        print(f'NOT IN: {line}')
    for line in notes:
        print(f'LOOK AT: {line}')
    for coat, key in given.wishes.items():
        print(f'TEST BUILD ONLY: every {coat} horse is drawn with {key} on, whatever it wears')
    print('written: ' + (', '.join(changed) or 'nothing, all of it was there already'))
    return 0


if __name__ == '__main__':
    sys.exit(main())
