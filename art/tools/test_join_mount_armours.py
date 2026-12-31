#!/usr/bin/env python3
"""python3 art/tools/test_join_mount_armours.py: join_mount_armours.py on a mod of a horse and an animal in two coats, and on this mod as it is. Part of the mod's tests (tests/WarHorse.Tests/HorseModelsTests.cs
starts it)."""
import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REAL = HERE.parents[1]
sys.path.insert(0, str(HERE))
import join_mount_armours as M  # noqa: E402
from test_join_armours import BONES, WINGS, glb, model_step  # noqa: E402

FILE = '{\n  "coats": [%s],\n  "parts": {\n    "armour": false,\n    "herds": {"likes": 1}\n  }\n}\n'


class Joining(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        self.mod = Path(self.folder.name)
        coats = [('fox-red', 'models/mounts/fox/fox'), ('fox-arctic', 'models/mounts/fox/fox-arctic')]
        for _, model in coats:
            glb(self.mod / f'{model}.glb', ['body', 'eyes'], BONES)
        steps = [model_step('models/warhorse', 'warhorse', {}, 'the horse')]
        for coat, model in coats:
            steps.append({**model_step(model, 'fox', {'body': f'fox.body.{coat[4:]}', 'eyes': 'fox.eyes'}, 'a fox'), 'gltf': f'../{model}.glb', 'lods': []})
        self.horses = {**model_step('models/looks/bay-t1', 'warhorse', {}, 'a horse in armour')}
        self.write('assets/cook.json', {'steps': [*steps, self.horses, {'op': 'sound', 'name': 'last'}]})
        self.write('blocks/fox.materials.json', {'materials': {'fox.body.red': {}, 'fox.body.arctic': {}, 'fox.eyes': {}}})
        text = FILE % ', '.join(json.dumps({'key': c, 'model': m}) for c, m in coats)
        for name in ('mounts/fox.json', 'mounts/drafts/fox.code.json'):
            (self.mod / name).parent.mkdir(parents=True, exist_ok=True)
            (self.mod / name).write_text(text, encoding='utf-8')

    def write(self, name, value):
        (self.mod / name).parent.mkdir(parents=True, exist_ok=True)
        (self.mod / name).write_text(json.dumps(value), encoding='utf-8')

    def read(self, name):
        return json.loads((self.mod / name).read_text(encoding='utf-8'))

    def deliver(self, key='t4', drawn=('body', 'eyes', 'armour'), joints=BONES, **change):
        for level in ('', '_lod1'):
            glb(self.mod / f'models/mounts/fox/armour/{key}{level}.glb', list(drawn), joints)
        (self.mod / 'plates.png').write_bytes(b'')
        self.write(f'art/armour/mounts/fox-{key}.json', {
            'format': 1, 'armour': key, 'mount': 'fox', 'coats': ['red', 'arctic'], 'wears': {'armour': f'fox.armour.{key}'}, 'materials': {f'fox.armour.{key}': {'albedo': 'plates.png'}},
            'model': {'gltf': f'models/mounts/fox/armour/{key}.glb', 'lods': [f'models/mounts/fox/armour/{key}_lod1.glb'], 'pixelSizes': [0, 0.012]}, **change})

    def join(self, *more, back=0):
        with contextlib.redirect_stdout(io.StringIO()) as said:
            self.assertEqual(back, M.main([str(self.mod), *more]), said.getvalue())
        return said.getvalue()

    def all_files(self):
        return {p: p.read_bytes() for p in self.mod.rglob('*') if p.is_file()}

    def test_a_pack_can_share_a_local_material_but_not_a_dependency_guid(self):
        self.write('riders.json', {})
        self.deliver('t1')
        self.deliver('t4', materials={'fox.armour.t4': 'fox.armour.t1'})
        self.join()
        self.assertEqual({'fox.armour.t1'}, set(self.read(M.BLOCKS)['materials']))
        self.assertEqual('fox.armour.t1', self.read('assets/cook.json')['steps'][-2]['materialMap']['armour'])
        self.deliver('t4', materials={'fox.armour.t4': '838053b0-698b-59ab-a09f-efd6713feb23'})
        self.assertIn('no local material', self.join(back=1))

    def test_each_coat_has_a_look_and_the_file_says_so(self):
        self.deliver('t4')
        self.deliver('t1')
        self.join()
        steps = self.read('assets/cook.json')['steps']
        self.assertEqual(['models/warhorse', 'models/mounts/fox/fox', 'models/mounts/fox/fox-arctic', 'models/looks/bay-t1', 'models/looks/fox-red-t1', 'models/looks/fox-arctic-t1', 'models/looks/fox-red-t4',
                          'models/looks/fox-arctic-t4', 'last'], [s['name'] for s in steps])
        self.assertEqual({'body': 'fox.body.arctic', 'eyes': 'fox.eyes', 'armour': 'fox.armour.t4'}, steps[-2]['materialMap'])
        self.assertEqual({'fox.armour.t1', 'fox.armour.t4'}, set(self.read(M.BLOCKS)['materials']))
        for name in ('mounts/fox.json', 'mounts/drafts/fox.code.json'):
            self.assertEqual({'armour': {'made': ['t1', 't4']}, 'herds': {'likes': 1}}, self.read(name)['parts'])
        # Once more: nothing to write.
        before = self.all_files()
        self.assertIn('written: nothing', self.join())
        self.assertEqual(before, self.all_files())

    def coloured(self):
        self.deliver()
        doc = self.read('art/armour/mounts/fox-t4.json')
        variant = {'gltf': 'arctic.glb', 'lods': ['arctic_lod1.glb']}
        for path in (variant['gltf'], *variant['lods']):
            glb(self.mod / path, ['body', 'eyes', 'armour'], BONES)
        doc['model']['coats'] = {'fox-arctic': variant}
        self.write('art/armour/mounts/fox-t4.json', doc)
        return doc

    def test_a_coat_with_its_own_vertex_colours_uses_its_models_at_every_distance(self):
        self.coloured()
        self.join()
        steps = {s['name']: s for s in self.read('assets/cook.json')['steps']}
        red, white = (steps[f'models/looks/fox-{coat}-t4'] for coat in ('red', 'arctic'))
        self.assertEqual('../models/mounts/fox/armour/t4.glb', red['gltf'])
        self.assertEqual('../arctic.glb', white['gltf'])
        self.assertEqual(['../arctic_lod1.glb'], white['lods'])
        self.assertEqual(red['pixelSizes'], white['pixelSizes'])
        self.assertEqual('fox.body.arctic', white['materialMap']['body'])
        self.assertEqual(red['materialMap']['armour'], white['materialMap']['armour'])
        self.assertIn('written: nothing', self.join())

    def test_every_alternate_level_and_glow_map_is_checked_before_the_join(self):
        for why in ('unknown model coat', 'same number of lods', 'not there: arctic_lod1.glb',
                    'has another skeleton', 'nothing says what that is', 'not there: light.png'):
            with self.subTest(why=why):
                doc = self.coloured()
                variants = doc['model']['coats']
                last = self.mod / 'arctic_lod1.glb'
                if why == 'unknown model coat':
                    variants['wrong'] = variants.pop('fox-arctic')
                elif why == 'same number of lods':
                    variants['fox-arctic']['lods'].clear()
                elif why == 'has another skeleton':
                    glb(last, ['armour'], WINGS)
                elif why == 'nothing says what that is':
                    glb(last, ['armour', 'unknown'], BONES)
                elif why.endswith('light.png'):
                    doc['materials']['fox.armour.t4']['emissive'] = {'map': 'light.png'}
                else:
                    last.unlink()
                self.write('art/armour/mounts/fox-t4.json', doc)
                before = self.all_files()
                self.assertIn(why, self.join(back=1))
                self.assertEqual(before, self.all_files())

    def test_what_was_written_by_hand_about_them_stays(self):
        self.deliver('t1')
        self.join()
        for name in ('mounts/fox.json', 'mounts/drafts/fox.code.json'):
            file = self.mod / name
            file.write_text(file.read_text(encoding='utf-8').replace('{"made": ["t1"]}', '{"made": ["t1"], "shallow": ["t1"], "deep_low_drink": []}'), encoding='utf-8')
        self.assertIn('written: nothing', self.join())
        self.deliver('t4')
        self.join()
        for name in ('mounts/fox.json', 'mounts/drafts/fox.code.json'):
            self.assertEqual({'made': ['t1', 't4'], 'shallow': ['t1'], 'deep_low_drink': []}, self.read(name)['parts']['armour'])

    def test_what_is_taken_away_leaves_nothing_behind(self):
        self.join()
        before = self.all_files()
        self.deliver('t4')
        self.join()
        (self.mod / 'art/armour/mounts/fox-t4.json').unlink()
        self.join()
        now = self.all_files()
        self.assertEqual(before, {p: b for p, b in now.items() if p in before})
        self.assertFalse((self.mod / M.BLOCKS).exists())

    def test_what_contradicts_itself_stops_everything(self):
        for why, change in (('has another skeleton', {'joints': WINGS}), ('nothing says what that is', {'drawn': ('body', 'eyes', 'armour', 'cloth')}), ('isn\'t drawn with that', {'drawn': ('body', 'eyes')}),
                            ('What isn\'t made for every coat', {'coats': ['red']}), ('has to be called', {'wears': {'armour': 'plates'}, 'materials': {'plates': {}}}), ('pixelSizes', {'model': {
                                'gltf': 'models/mounts/fox/armour/t4.glb', 'lods': ['models/mounts/fox/armour/t4_lod1.glb'], 'pixelSizes': [0]}})):
            with self.subTest(why=why):
                self.deliver('t4', **change)
                before = self.all_files()
                self.assertIn(why, self.join(back=1))
                self.assertEqual(before, self.all_files())
        self.deliver('t4')
        (self.mod / 'models/mounts/fox/armour/t4_lod1.glb').unlink()
        self.assertIn('not there: models/mounts/fox/armour/t4_lod1.glb', self.join(back=1))


class ThisMod(unittest.TestCase):
    def test_it_has_been_run_since_the_last_change(self):
        with contextlib.redirect_stdout(io.StringIO()) as said:
            back = M.main([str(REAL), '--check'])
        self.assertEqual(0, back, said.getvalue())
        self.assertIn('would write: nothing', said.getvalue())


if __name__ == '__main__':
    unittest.main()
