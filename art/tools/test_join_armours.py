#!/usr/bin/env python3
"""python3 art/tools/test_join_armours.py: join_armours.py on a mod of two horses, a pegasus and models without a corner, and on this mod as it is.
Part of the mod's tests (tests/WarHorse.Tests/HorseModelsTests.cs starts it)."""
import contextlib
import io
import json
import shutil
import struct
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REAL = HERE.parents[1]
sys.path.insert(0, str(HERE))
import join_armours as J  # noqa: E402

BONES = ['root', 'spine', 'neck', 'skull']
WINGS = BONES + ['wing_L', 'wing_R']
HORSE = ['WH_Coat', 'WH_Hair', 'WH_Steel', 'WH_Leather']


def glb(path, materials, joints):
    doc = {'materials': [{'name': m} for m in materials], 'meshes': [{'primitives': [{'material': i} for i in range(len(materials))]}],
           'nodes': [{'name': j} for j in joints], 'skins': [{'joints': list(range(len(joints)))}]}
    text = json.dumps(doc).encode()
    text += b' ' * (-len(text) % 4)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(struct.pack('<4sIII4s', b'glTF', 2, 20 + len(text), len(text), b'JSON') + text)


def model_step(name, skeleton, materials, comment):
    return {'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/{skeleton}.glb', 'lods': [f'../models/{skeleton}_lod1.glb'], 'pixelSizes': [0, 0.012],
            'skeleton': skeleton, 'materialMap': materials, 'name': name, 'stem': name.replace('/', '_'), 'mode': 'new', 'comment': comment}


class Joining(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        waits = mock.patch.dict(J.WAITS, clear=True)         # what waits in this mod today is nothing to these tests
        waits.start()
        self.addCleanup(waits.stop)
        self.mod = mod = Path(self.folder.name)
        for animal, joints, more in (('warhorse', BONES, ['WH_Cloth']), ('pegasus', WINGS, ['WH_Feather'])):
            for level in ('', '_lod1'):
                glb(mod / f'models/{animal}{level}.glb', HORSE + more, joints)

        def coat(kind, key, *more):
            return {m: f'{kind}.{m[3:].lower()}.{key}' for m in (*HORSE, *more)}
        maps = {'warhorse': coat('warhorse', 'bay', 'WH_Cloth'), 'warhorse_black': coat('warhorse', 'black', 'WH_Cloth'), 'pegasus': coat('pegasus', 'pearl', 'WH_Feather')}
        self.write('blocks/warhorse.materials.json', {'format': 1, 'materials': {m: {} for k in maps.values() for m in k.values()}})
        self.write('blocks/bodies.json', {'format': 1, 'bodies': {'warhorse-body': {'model': 'models/warhorse.glb'}, 'pegasus-body': {'model': 'models/pegasus.glb'}}})
        tune = {'pushBackScale': '0'}
        self.write('blocks/creatures.json', {'format': 1, 'creatures': {
            'war-horse': {'body': 'warhorse-body', 'ai': {'tune': tune}},
            'war-horse-black': {'body': 'warhorse-body', 'ai': {'tune': {'ModelResource.model': J.id_of('model', 'models/warhorse_black'), **tune}}},
            'war-horse-pegasus': {'body': 'pegasus-body', 'ai': {'tune': tune}}}})
        self.write('assets/cook.json', {'format': 1, 'steps': [
            {'tool': 'animcook', 'op': 'skeleton', 'name': 'warhorse', 'gltf': '../models/warhorse.glb'},
            {'tool': 'animcook', 'op': 'skeleton', 'name': 'pegasus', 'gltf': '../models/pegasus.glb'},
            model_step('models/warhorse', 'warhorse', maps['warhorse'], 'Crimson Bay'), model_step('models/warhorse_black', 'warhorse', maps['warhorse_black'], 'Raven Black'),
            model_step('models/pegasus', 'pegasus', maps['pegasus'], 'Pearl'),
            {'tool': 'modelcook', 'op': 'model', 'gltf': '../models/war-horn.glb', 'name': 'models/war-horn', 'materialMap': {'Horn': 'horn'}},
            {'tool': 'soundcook', 'op': 'sound', 'name': 'whinny'}]})
        self.write('i18n/en.json', {'armor/t1': 'Old name', 'horse/none': 'None'})
        for language in ('de', 'fr'):
            self.write(f'i18n/{language}.json', {'armor/t1': {'en': 'Old name', 'text': 'x'}, 'horse/none': {'en': 'None', 'text': 'y'}})
        (mod / 'CREDITS.md').write_text('# Credits\n\n## Effects\n\nOur own.\n', encoding='utf-8')
        for real in ('src/HorseArmors.cs', *(f'art/armour/{f}' for f in J.RECIPES)):
            (mod / real).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(REAL / real, mod / real)

    # -------------------------------------------------------------------------------------------------------------------- what the makers bring

    def write(self, name, value):
        path = self.mod / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(J.as_json(value), encoding='utf-8')

    def deliver(self, key, hit, joints=None, change=None, wings=False):
        def three(text):
            return {language: f'{text} {language}' for language in J.LANGUAGES}

        def models(name, bones, more):
            for level in ('', '_lod1'):
                glb(self.mod / f'models/armour/{name}{level}.glb', HORSE + ['WH_TuftF', 'AR_Main', 'AR_Soft'] + more, bones)
            return {'gltf': f'models/armour/{name}.glb', 'lods': [f'models/armour/{name}_lod1.glb'], 'pixelSizes': [0, 0.012]}
        wears = {'AR_Main': f'armour.{key}.main', 'AR_Soft': f'armour.{key}.soft', 'WH_Steel': f'armour.{key}.steel'}
        if wings:
            wears['WH_Feather'] = f'armour.{key}.feather'
        doc = {'format': 1, 'armour': key, 'model': models(key, joints or BONES, []),
               'materials': {name: {'kind': 'opaque', 'albedo': f'models/textures/armour/{key}.png'} for name in wears.values()},
               'items': [{'key': key, 'icon': f'icons/horse-armor-{key}.png', 'wears': wears, 'name': three(f'Name {key}'), 'description': three(f'About {key}'), 'hit': hit}],
               'credits': 'own work, no third-party files'}
        if wings:
            doc['pegasus'] = models(f'{key}_pegasus', WINGS, ['WH_Feather'])
            doc['items'][0]['rarity'] = 'Legendary'
        if change:
            change(doc)
        self.picture(f'models/textures/armour/{key}.png')
        self.picture(f'icons/horse-armor-{key}.png')
        self.write(f'art/armour/{key}.json', doc)

    def picture(self, name):
        path = self.mod / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(b'png')

    def deliver_todays(self):
        items = []
        for key, coat in (('t4-crimson', 'bay'), ('t4-violet', 'black')):
            self.picture(f'icons/horse-armor-{key}.png')
            items.append({'key': key, 'icon': f'icons/horse-armor-{key}.png', 'hit': 1.0, 'name': dict.fromkeys(J.LANGUAGES, key), 'description': dict.fromkeys(J.LANGUAGES, 'old'),
                          'wears': {m: f'warhorse.{m[3:].lower()}.{coat}' for m in ('WH_Steel', 'WH_Leather', 'WH_Cloth')}})
        self.write('art/armour/today.json', {'format': 1, 'armour': 'today', 'items': items, 'credits': 'own work'})

    def deliver_bare(self, *kinds, coats=('bay', 'black')):
        """Each coat with saddle and bridle alone, and with nothing."""
        self.write('blocks/wild.json', {'format': 1, 'creatures': {name: {'body': 'warhorse-body', 'ai': {'tune': {'pushBackScale': '0'}}} for name in ('wild-horse', 'wild-horse-black')}})
        cook = self.read('assets/cook.json')
        at = 2 + [s['name'] for s in cook['steps']].index('models/warhorse')
        for kind, materials in (('tack', HORSE), ('wild', HORSE[:2])):
            if kind not in kinds:
                continue
            for level in ('', '_lod1'):
                glb(self.mod / f'models/{kind}{level}.glb', materials, BONES)
            for coat in coats:
                step = model_step(f'models/{kind}_{coat}', 'warhorse', {m: f'warhorse.{m[3:].lower()}.{coat if m in HORSE[:2] else "bay"}' for m in materials}, f'{coat}, {kind}')
                cook['steps'].insert(at, {**step, 'gltf': f'../models/{kind}.glb', 'lods': [f'../models/{kind}_lod1.glb']})
        self.write('assets/cook.json', cook)

    # ------------------------------------------------------------------------------------------------------------------------------ what it does

    def join(self, *words, ok=True):
        with contextlib.redirect_stdout(io.StringIO()) as said:
            back = J.main([str(self.mod), *words])
        self.assertEqual(0 if ok else 1, back, said.getvalue())
        return said.getvalue()

    def stops(self, *because):
        before = self.all_files()
        said = self.join(ok=False)
        for word in because:
            self.assertIn(word, said)
        self.assertEqual(before, self.all_files())

    def all_files(self):
        return {str(f.relative_to(self.mod)): f.read_bytes() for f in self.mod.rglob('*') if f.is_file()}

    def read(self, name):
        return J.read_json(self.mod / name, comments=True)

    def steps(self):
        return {s['name'][len(J.LOOKS):]: s for s in self.read('assets/cook.json')['steps'] if s.get('name', '').startswith(J.LOOKS)}

    def test_what_is_there_goes_in_and_the_rest_is_named(self):
        self.deliver('t1', 1.18)
        said = self.join()
        self.assertEqual({'bay-t1', 'black-t1'}, set(self.steps()))
        self.assertEqual(['horse-armor-t1'], list(self.read('blocks/armour.items.json')['items']))
        self.assertIn('t2: there is no art/armour/t2.json', said)
        self.assertNotIn('NOT IN: t1', said)
        (self.mod / 'models/armour/t1_lod1.glb').unlink()
        self.assertIn('NOT IN: t1: 1 file(s) not there: models/armour/t1_lod1.glb', self.join())
        self.assertEqual({}, self.steps())
        self.assertIn('t2', self.join('--all', ok=False))

    def test_an_item_has_its_words_its_picture_and_its_recipe(self):
        self.deliver('t1', 1.18)
        self.deliver('l1', 0.72, wings=True)
        self.join()
        items = self.read('blocks/armour.items.json')['items']
        self.assertEqual({'name': 'Name t1 en', 'description': 'About t1 en', 'stack': 1, 'visual': {'icon': 'icons/horse-armor-t1.png'},
                          'texts': {'de': {'name': 'Name t1 de', 'description': 'About t1 de'}, 'fr': {'name': 'Name t1 fr', 'description': 'About t1 fr'}}}, items['horse-armor-t1'])
        self.assertEqual('legendary', items['horse-armor-l1']['rarity'])
        for key, file in (('t1', 'horse-armor'), ('l1', 'horse-armor-legend')):
            mine = [r for r in self.read(f'art/armour/{file}.recipes.json')['recipes']['add'] if r['name'] == f'kiln-warhorse.horse-armor-{key}.recipe']
            self.assertEqual(mine, self.read(f'content/{file}.json')['recipes']['add'])
        self.assertTrue((self.mod / 'content/horse-armor.json').read_text(encoding='utf-8').startswith('// How the seven armours'))
        self.assertEqual({'armor/t1': 'Name t1 en', 'horse/none': 'None', 'armor/l1': 'Name l1 en'}, self.read('i18n/en.json'))
        self.assertEqual({'en': 'Name t1 en', 'text': 'Name t1 fr'}, self.read('i18n/fr.json')['armor/t1'])
        self.assertIn('- Name t1 en: own work, no third-party files\n', (self.mod / 'CREDITS.md').read_text(encoding='utf-8'))

    def test_a_look_is_the_coat_and_the_armour_and_the_tack_the_armourer_saw(self):
        self.deliver('t1', 1.18)
        self.deliver('l1', 0.72, wings=True)
        self.join()
        looks = self.steps()
        self.assertEqual({'bay-t1', 'black-t1', 'bay-l1', 'black-l1', 'pegasus-l1'}, set(looks))
        black = looks['black-t1']
        self.assertEqual({'WH_Coat': 'warhorse.coat.black', 'WH_Hair': 'warhorse.hair.black', 'WH_TuftF': 'warhorse.hair.black', 'WH_Steel': 'armour.t1.steel',
                          'WH_Leather': 'warhorse.leather.bay', 'AR_Main': 'armour.t1.main', 'AR_Soft': 'armour.t1.soft'}, black['materialMap'])
        self.assertEqual(('../models/armour/t1.glb', ['../models/armour/t1_lod1.glb'], 'warhorse', 'models_looks_black-t1', 'Raven Black, Name t1 en'),
                         (black['gltf'], black['lods'], black['skeleton'], black['stem'], black['comment']))
        winged = looks['pegasus-l1']
        self.assertEqual(('../models/armour/l1_pegasus.glb', 'pegasus', 'armour.l1.feather', 'pegasus.leather.pearl'),
                         (winged['gltf'], winged['skeleton'], winged['materialMap']['WH_Feather'], winged['materialMap']['WH_Leather']))
        self.assertNotIn('WH_Feather', looks['bay-l1']['materialMap'])
        # Behind the coats' own steps; the horn and the sounds stay where they were.
        names = [s['name'] for s in self.read('assets/cook.json')['steps']]
        self.assertEqual(['models/pegasus', 'models/looks/bay-t1'], names[4:6])
        self.assertEqual(['models/war-horn', 'whinny'], names[-2:])
        code = (self.mod / 'src/HorseModels.Made.cs').read_text(encoding='utf-8')
        self.assertIn('["black"] = "models/warhorse_black"', code)
        self.assertIn('["t1", "l1"]', code)
        self.assertIn('["l1"]', code)

    def test_the_armour_of_beta_1_is_the_horses_own_model_in_five_colours(self):
        self.deliver_todays()
        self.join()
        self.assertEqual({'bay-t4-crimson', 'black-t4-crimson', 'bay-t4-violet', 'black-t4-violet'}, set(self.steps()))
        lent = self.steps()['bay-t4-violet']
        self.assertEqual(('../models/warhorse.glb', 'warhorse.coat.bay', 'warhorse.cloth.black'), (lent['gltf'], lent['materialMap']['WH_Coat'], lent['materialMap']['WH_Cloth']))
        self.assertFalse((self.mod / 'content/horse-armor.json').exists())       # nobody can make them
        # When the horse itself wears no cloth any more, this armour needs a model of its own.
        for level in ('', '_lod1'):
            glb(self.mod / f'models/warhorse{level}.glb', HORSE, BONES)
        self.stops('t4-crimson', 'WH_Cloth')

    def models_of(self, file):
        return {name: c['ai']['tune'].get('ModelResource.model') for name, c in self.read(f'blocks/{file}.json')['creatures'].items()}

    def test_a_tamed_horse_has_saddle_and_bridle_a_wild_one_nothing_and_the_first_ones_keep_their_armour(self):
        self.deliver_bare('tack', 'wild')
        self.join()
        self.assertEqual({'war-horse': J.id_of('model', 'models/tack_bay'), 'war-horse-black': J.id_of('model', 'models/tack_black'), 'war-horse-pegasus': None}, self.models_of('creatures'))
        self.assertEqual({'wild-horse': J.id_of('model', 'models/wild_bay'), 'wild-horse-black': J.id_of('model', 'models/wild_black')}, self.models_of('wild'))
        made = (self.mod / 'src/HorseModels.Made.cs').read_text(encoding='utf-8')
        coats, firsts, pegasus = made.split('["bay"] = ')[1], made.split('["bay"] = ')[2], made.split('["pegasus"] = ')[1]
        self.assertIn('"models/tack_bay",\n                ["black"] = "models/tack_black"', coats)
        self.assertIn('"models/warhorse",\n                ["black"] = "models/warhorse_black"', firsts)
        self.assertNotIn('new() {', pegasus)
        self.assertIn('written: nothing', self.join())

        # An armourer's model brings its own tack; the armour of the first horses is still their whole model, and then it needs no list of its own.
        self.deliver('t1', 1.18)
        self.deliver_todays()
        self.join()
        self.assertEqual(('../models/armour/t1.glb', 'warhorse.leather.bay'), (self.steps()['black-t1']['gltf'], self.steps()['black-t1']['materialMap']['WH_Leather']))
        self.assertEqual(('../models/warhorse.glb', 'warhorse.coat.bay', 'warhorse.cloth.black'),
                         (self.steps()['bay-t4-violet']['gltf'], *(self.steps()['bay-t4-violet']['materialMap'][m] for m in ('WH_Coat', 'WH_Cloth'))))
        self.assertNotIn('models/warhorse', (self.mod / 'src/HorseModels.Made.cs').read_text(encoding='utf-8'))

    def test_a_pegasus_without_an_armour_is_the_wild_one_and_its_armours_are_painted_like_the_tame_one(self):
        steps = self.read('assets/cook.json')
        wild = {**{m: f'pegasus.{m[3:].lower()}.pearl' for m in (*HORSE, 'WH_Feather')}, 'WH_Coat': 'pegasus.coat.wild'}
        steps['steps'].insert(5, model_step('models/wild_pegasus', 'pegasus', wild, 'Pearl, in the wild'))
        self.write('assets/cook.json', steps)
        materials = self.read('blocks/warhorse.materials.json')
        materials['materials']['pegasus.coat.wild'] = {}
        self.write('blocks/warhorse.materials.json', materials)
        self.deliver('l1', 0.72, wings=True)
        self.join()
        self.assertEqual(J.id_of('model', 'models/wild_pegasus'), self.models_of('creatures')['war-horse-pegasus'])
        self.assertEqual(J.id_of('model', 'models/warhorse_black'), self.models_of('creatures')['war-horse-black'])
        self.assertIn('["pegasus"] = "models/wild_pegasus"', (self.mod / 'src/HorseModels.Made.cs').read_text(encoding='utf-8'))
        self.assertEqual('pegasus.coat.pearl', self.steps()['pegasus-l1']['materialMap']['WH_Coat'])
        self.assertIn('written: nothing', self.join())

    def test_nothing_rattles_on_a_wild_horse_once_there_is_a_graph_without_it(self):
        def moves(file):
            return {name: c.get('animation') for name, c in self.read(f'blocks/{file}.json')['creatures'].items()}
        creatures = self.read('blocks/creatures.json')
        for name, creature in creatures['creatures'].items():
            creature['animation'] = 'pegasus-moves' if name.endswith('pegasus') else 'warhorse-moves'
        self.write('blocks/creatures.json', creatures)
        self.write('blocks/animations.json', {'format': 1, 'animations': {'warhorse-moves': {}}})
        self.deliver_bare('tack', 'wild')
        self.join()
        self.assertEqual({'wild-horse': 'warhorse-moves', 'wild-horse-black': 'warhorse-moves'}, moves('wild'))

        self.write('blocks/bare.animations.json', {'format': 1, 'animations': {'warhorse-bare': {}, 'warhorse-tack': {}}})
        before = moves('creatures')
        self.join()
        self.assertEqual({'wild-horse': 'warhorse-bare', 'wild-horse-black': 'warhorse-bare'}, moves('wild'))
        # An armour may go on a tamed one any day, and its body can't get another graph then.
        self.assertEqual(before, moves('creatures'))
        self.assertIn('written: nothing', self.join())

    def test_all_coats_have_a_bare_model_or_none_and_on_the_same_joints(self):
        self.deliver_bare()
        before = self.models_of('wild')
        self.join()
        self.assertEqual({'wild-horse': None, 'wild-horse-black': J.id_of('model', 'models/warhorse_black')}, self.models_of('wild'))
        self.assertNotEqual(before, self.models_of('wild'))
        self.deliver_bare('wild', coats=['black'])
        self.stops('models/wild_<coat>', 'not bay')

    def test_a_bare_horse_with_another_skeleton_stops_everything(self):
        self.deliver_bare('tack', 'wild')
        glb(self.mod / 'models/wild_lod1.glb', HORSE[:2], BONES[:3])
        self.stops('wild_lod1.glb has another skeleton', 'joint 3 is none and must be skull')

    def test_twice_is_the_same_as_once_and_the_order_they_come_in_changes_nothing(self):
        self.deliver('t6', 0.85)
        self.join()
        once = self.all_files()
        self.assertIn('written: nothing', self.join())
        self.assertEqual(once, self.all_files())
        self.deliver('t1', 1.18)
        self.deliver('l1', 0.72, wings=True)
        self.deliver_todays()
        self.join()
        later = self.all_files()
        for made in ('blocks/armour.items.json', 'blocks/armour.materials.json', 'content/horse-armor.json', 'src/HorseModels.Made.cs'):
            (self.mod / made).unlink()
        self.join()
        self.assertEqual(later, self.all_files())

    def test_without_an_armour_nothing_of_it_stays(self):
        self.write('i18n/en.json', {'armor/t1': 'Name t1 en', 'armor/l1': 'Name l1 en'})
        for language in ('de', 'fr'):
            self.write(f'i18n/{language}.json', {f'armor/{k}': {'en': f'Name {k} en', 'text': f'Name {k} {language}'} for k in ('t1', 'l1')})
        self.join()
        before = self.all_files()
        self.deliver('t1', 1.18)
        self.deliver('l1', 0.72, wings=True)
        brought = {f for f in self.all_files() if f not in before}
        self.join()
        self.join('--without', 't1,l1')
        self.assertEqual(before, {f: b for f, b in self.all_files().items() if f not in brought})
        self.assertIn('t9', self.join('--without', 't9', ok=False))

    def test_the_looks_of_the_dragon_are_not_its_to_take_out(self):
        hers = model_step('models/looks/dragon-a-night', 'dragon', {}, 'art/dragon/armour/join.py')
        cook = self.read('assets/cook.json')
        self.write('assets/cook.json', {**cook, 'steps': [*cook['steps'], hers]})
        self.deliver('t1', 1.18)
        self.join()
        self.assertEqual(hers, self.steps()['dragon-a-night'])

    def test_another_skeleton_stops_everything(self):
        self.deliver('t1', 1.18, joints=['root', 'neck', 'spine', 'skull'])
        self.stops('t1: t1.glb has another skeleton', 'joint 1 is neck and must be spine')
        self.deliver('t1', 1.18, joints=BONES + ['float_top'])
        self.stops('joint 4 is float_top and must be none (5 joints, must be 4)')
        self.deliver('t1', 1.18)
        glb(self.mod / 'models/armour/t1_lod1.glb', ['WH_Coat'], BONES[:3])
        self.stops('t1_lod1.glb', 'joint 3 is none and must be skull')

    def test_a_small_file_that_contradicts_itself_or_the_mod_stops_everything(self):
        def wears(slot, name):
            return lambda doc: doc['items'][0]['wears'].__setitem__(slot, name)
        for change, because in (
                (lambda doc: doc['items'][0]['wears'].pop('AR_Soft'), ('AR_Soft', 'nothing says')),
                (wears('AR_Fine', 'armour.t1.main'), ('AR_Fine', 'no model')),
                (wears('AR_Main', 'armour.t1.typo'), ('armour.t1.typo',)),
                (lambda doc: doc['items'][0].__setitem__('hit', 0.5), ('hit is 0.5', '1.18')),
                (lambda doc: doc['items'][0]['name'].pop('fr'), ('name is not there',)),
                (lambda doc: doc['materials'].__setitem__('warhorse.coat.bay', {}), ('warhorse.coat.bay already',)),
                (lambda doc: doc['items'][0].__setitem__('key', 't8'), ('no row',)),
                (lambda doc: doc.__setitem__('armour', 't2'), ('art/armour/t1.json',))):
            with self.subTest(because=because):
                self.deliver('t1', 1.18, change=change)
                self.stops(*because)

    def test_the_small_file_says_what_an_armour_costs_and_the_other_what_it_is_known_by(self):
        def recipe(**says):
            return lambda doc: doc['items'][0].__setitem__('recipe', says)
        table = next(r for r in self.read('art/armour/horse-armor.recipes.json')['recipes']['add'] if r['name'] == 'kiln-warhorse.horse-armor-t1.recipe')
        self.deliver('t1', 1.18, change=recipe(station='0x1', menuGroup='0x1/tab', needs={'Material_T1_String': 1, 'Material_T1_Animal_Fur': 9}))
        self.assertIn('LOOK AT: t1', self.join())
        made, = self.read('content/horse-armor.json')['recipes']['add']
        self.assertEqual({**table, 'station': '0x1', 'menuGroup': '0x1/tab', 'inputs': [
            {'item': 'Material_T1_String', 'count': 1}, {'item': 'Material_T1_Animal_Fur', 'count': 9}]}, made)
        # The same amounts are nothing to look at, and what the small file leaves out stays.
        self.deliver('t1', 1.18, change=recipe(needs={i['item']: i['count'] for i in table['inputs']}))
        self.assertNotIn('LOOK AT', self.join())
        self.assertEqual([table], self.read('content/horse-armor.json')['recipes']['add'])
        for wrong in ({}, {'Material_T1_String': 0}, {'Material_T1_String': '3'}):
            with self.subTest(needs=wrong):
                self.deliver('t1', 1.18, change=recipe(needs=wrong))
                self.stops('t1: its recipe needs whole numbers')

    def test_for_a_test_build_a_coat_can_always_wear_one(self):
        self.deliver('t1', 1.18)
        self.join()
        before = self.all_files()
        self.assertIn('TEST BUILD ONLY', self.join('--try', 'bay=t1'))
        creatures = self.read('blocks/creatures.json')['creatures']
        self.assertEqual(J.id_of('model', 'models/looks/bay-t1'), creatures['war-horse']['ai']['tune']['ModelResource.model'])
        self.assertEqual(J.id_of('model', 'models/warhorse_black'), creatures['war-horse-black']['ai']['tune']['ModelResource.model'])
        self.join()
        self.assertEqual(before, self.all_files())
        self.assertIn('no such look', self.join('--try', 'bay=t2', ok=False))
        self.assertIn('no coat', self.join('--try', 'blue=t1', ok=False))

    def test_a_model_has_the_id_kiln_gives_it(self):
        # As the log of a real game has them.
        self.assertEqual('c6e8e512-1156-59ef-bbfa-00da344a7e54', J.id_of('model', 'models/warhorse_black'))
        self.assertEqual('c4326810-fae5-5655-b5f8-8ca1d3f3f9b8', J.id_of('model', 'models/war-horn'))


class ThisMod(unittest.TestCase):
    def test_it_has_been_run_since_the_last_change(self):
        with tempfile.TemporaryDirectory() as folder:
            mod = Path(folder)
            for name in ('blocks', 'i18n', 'content', 'art/armour'):
                shutil.copytree(REAL / name, mod / name)
            for name in ('assets/cook.json', 'CREDITS.md', 'src/HorseArmors.cs', 'src/HorseModels.Made.cs'):
                (mod / name).parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(REAL / name, mod / name)
            for name in ('models', 'icons'):
                try:
                    (mod / name).symlink_to(REAL / name, target_is_directory=True)
                except OSError:                      # Windows asks for a right to do that
                    shutil.copytree(REAL / name, mod / name)
            with contextlib.redirect_stdout(io.StringIO()) as said:
                back = J.main([str(mod)])
            self.assertEqual(0, back, said.getvalue())
            self.assertIn('written: nothing', said.getvalue())


if __name__ == '__main__':
    unittest.main()
