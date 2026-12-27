#!/usr/bin/env python3
"""python3 art/tools/test_cook_looks.py: cook_looks.py with a stand-in for Kiln's cook that has its shape (one loop, all writing at the end) and none of
its work. That the real one gives the same bytes in parts as in one piece is proved on a runner. Part of the mod's tests (HorseModelsTests.cs starts it)."""
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent

KILN = '''
import hashlib, json, os, signal, time, types
from pathlib import Path
sha = lambda b: hashlib.sha256(b).hexdigest()

class Kfc:
    def __init__(self, path): self.path = path
def model(k, t, gltf, base, guid=None, name=None, stem=None, subdir=None, **more):
    text = Path(gltf[0]).read_text()
    if 'bad' in text: raise ValueError('a corner too many')
    if 'killed' in text: os.kill(os.getpid(), signal.SIGKILL)
    if 'gone' in text: os._exit(0)
    time.sleep(0.02)
    mesh, look = (f'{subdir}/{stem or name}{end}' for end in ('.blob', '.bin'))
    files = {look: f'{name} {more["material_map"]}'.encode(), mesh: text.encode() * 1000}
    return files, [{'kind': 'blob', 'file': mesh}, {'kind': 'resource', 'file': look, 'patch': [{'offset': 8, 'blob': mesh}]}], {'guid': guid, 'ok': 'odd' not in text, 'checks': {'decodes': True, 'normals_match': 'odd' not in text}, 'size': (1.1, 2)}
def load(path): return json.loads(Path(path).read_text())
def own_steps(doc): return [(i, s) for i, s in enumerate(doc['steps']) if s.get('tool') == 'modelcook']
def run(path, k, t, exe_sha256=None, update_manifest=False):
    base, files, entries, reports, meshes = Path(path).parent, {}, [], [], {}
    for i, s in own_steps(load(path)):
        f, e, r = steps.model(k, t, [str(base / s['gltf'])], None, guid=s.get('guid') or sha(s['name'].encode()), name=s['name'], stem=s.get('stem'), subdir='cooked', material_map=s['materialMap'])
        r['warnings'] = r.get('warnings', []) + []
        mesh, look = e
        first = meshes.setdefault(sha(f[mesh['file']]), mesh['file'])                  # equal meshes are kept once, under the name of the first
        if first != mesh['file']: del f[mesh['file']]; look['patch'][0]['blob'] = first; e = [look]
        r['step'] = i; files.update(f); entries += e; reports.append(r)
    for f, data in files.items():
        (base / f).parent.mkdir(exist_ok=True); (base / f).write_bytes(data)
    man = json.loads((base / 'assets.json').read_text()); mine = {e['file'] for e in entries}
    man['entries'] = [e for e in man['entries'] if e['file'] not in mine] + entries
    (base / 'assets.json').write_text(json.dumps(man, indent=2))
    report = {'recipe': str(path), 'recipe_sha256': sha(Path(path).read_bytes()), 'exe': exe_sha256, 'outputs': [{'file': f, 'sha256': sha(d)} for f, d in files.items()], 'steps': reports}
    (base / 'cooked/cook-report.modelcook.json').write_text(json.dumps(report, indent=2)); return report
def needs_cook(path): return json.loads((Path(path).parent / 'cooked/cook-report.modelcook.json').read_text())['recipe_sha256'] != sha(Path(path).read_bytes())
steps = types.SimpleNamespace(model=model)
recipe = types.SimpleNamespace(load=load, own_steps=own_steps, run=run, needs_cook=needs_cook, side_of=lambda k: 'client', report_name=lambda doc: 'cook-report.modelcook.json')
def _ctx(a): return Kfc(a.game), 'the types'
def main(argv):
    assert argv[2:] == ['recipe', argv[3], '--no-dispatch', '--update-manifest'], argv
    print('Kiln writes'); run(argv[3], *_ctx(types.SimpleNamespace(game=argv[1])), exe_sha256='the exe', update_manifest=True); return 0
if __name__ == '__main__':
    import sys; sys.exit(main(sys.argv[1:]))
'''


class Cooking(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.home = Path(folder.name)
        self.mod, self.tools, self.game = (self.home / x for x in ('mod', 'tools', 'game'))
        for made in (self.mod / 'assets/cooked', self.mod / 'models', self.tools / 'modelcook', self.game):
            made.mkdir(parents=True)
        (self.tools / 'modelcook/modelcook.py').write_text(KILN)
        self.steps = [{'tool': 'animcook', 'op': 'clips'}]
        for armour in ('t1', 't2'):
            self.mesh(armour, armour)
            for coat in ('bay', 'black', 'grey'):
                self.step(f'models/looks/{coat}-{armour}', armour, coat)
        self.steps.append({'tool': 'soundcook', 'op': 'sound'})
        (self.mod / 'assets/assets.json').write_text(json.dumps({'format': 1, 'entries': [{'kind': 'resource', 'file': 'cooked/whinny.bin'}, {'kind': 'old', 'file': 'cooked/models_looks_bay-t1.bin'}]}))
        (self.mod / 'assets/cooked/whinny.bin').write_bytes(b'a sound')

    def mesh(self, name, text):
        (self.mod / f'models/{name}.glb').write_text(text)

    def step(self, name, mesh, coat, **more):
        self.steps.append({'tool': 'modelcook', 'op': 'model', 'name': name, 'stem': name.replace('/', '_'), 'gltf': f'../models/{mesh}.glb', 'materialMap': {'WH_Coat': coat}, **more})

    def recipe(self):
        path = self.mod / 'assets/cook.json'
        path.write_text(json.dumps({'format': 1, 'steps': self.steps}))
        return path

    def cook(self, *words, ok=True, share=None):
        self.recipe()
        env = {k: v for k, v in os.environ.items() if k != 'KILN_CHECK_JOBS'}
        back = subprocess.run([sys.executable, '-B', str(HERE / 'cook_looks.py'), str(self.mod), '--kiln', str(self.tools), '--game', str(self.game), *words],
                              capture_output=True, text=True, timeout=60, env={**env, **({'KILN_CHECK_JOBS': share} if share else {})})
        self.assertEqual(0 if ok else 1, back.returncode, back.stdout + back.stderr)
        self.assertEqual('', back.stderr)
        return back.stdout

    def files(self):
        return {str(f.relative_to(self.mod)): f.read_bytes() for f in self.mod.rglob('*') if f.is_file()}

    def stops(self, *because):
        self.recipe()
        before = self.files()
        for parts in ('1', '3'):
            said = self.cook('--parts', parts, ok=False)
            for words in ('STOPPED, nothing is written', *because):
                self.assertIn(words, said)
            self.assertNotIn('Kiln writes', said)
            self.assertEqual(before, self.files())

    def test_in_parts_it_leaves_the_files_of_the_cook_in_one_piece(self):
        before = self.files()
        subprocess.run([sys.executable, '-B', str(self.tools / 'modelcook/modelcook.py'), '--game', str(self.game), 'recipe', str(self.recipe()), '--no-dispatch', '--update-manifest'],
                       check=True, capture_output=True, timeout=60)
        whole = self.files()
        self.assertEqual({f'assets/cooked/models_looks_bay-{armour}.blob' for armour in ('t1', 't2')}, {name for name in whole if name.endswith('.blob')})
        for parts in ('1', '2', '4', '50'):
            for name in set(self.files()) - set(before):
                (self.mod / name).unlink()
            for name, data in before.items():
                (self.mod / name).write_bytes(data)
            self.assertIn('cooked: 6 models', self.cook('--parts', parts))
            self.assertEqual(whole, self.files())

    def test_a_part_that_fails_stops_everything_and_says_which_look_it_was(self):
        self.mesh('t2', 'bad')
        self.stops('-t2: ValueError: a corner too many')

    def test_a_part_that_is_killed_stops_everything(self):
        self.mesh('t2', 'killed')
        self.stops('ended from outside (SIGKILL)')

    def test_a_look_that_is_missing_is_named(self):
        self.mesh('t9', 'gone')
        self.step('models/looks/bay-t9', 't9', 'bay')
        self.stops('missing: models/looks/bay-t9')

    def test_a_look_kiln_finds_fault_with_is_named_with_the_fault(self):
        self.mesh('t9', 'odd')
        self.step('models/looks/bay-t9', 't9', 'bay')
        self.stops("models/looks/bay-t9: Kiln's checks say no: normals_match")

    def test_two_steps_for_the_same_look_file_or_id_stop_it_before_anything_is_cooked(self):
        six = list(self.steps)
        for what, name, more in (('name', 'models/looks/bay-t1', {'stem': 'other', 'guid': 'other'}), ('file', 'models/looks/new', {'stem': 'models_looks_bay-t1'}),
                                 ('id', 'models/looks/new', {'guid': 'one'})):
            with self.subTest(what=what):
                self.steps = [dict(s) for s in six]
                if what == 'id':
                    self.steps[1]['guid'] = 'one'
                self.step(name, 't2', 'bay', **more)
                self.stops('doubled: ', f'more than one step makes a model with this {what}')

    def test_without_a_number_it_takes_the_jobs_share_of_the_machine(self):
        self.assertIn("6 models, 3 side by side (this job's share of the machine)", self.cook(share='3'))
        self.assertIn('the cores nobody uses', self.cook())
        self.assertIn('6 models, 2 side by side (--parts)', self.cook('--parts', '2', share='3'))
        self.assertIn('from 1 up', self.cook('--parts', '0', ok=False))

    def test_a_recipe_without_models_is_nothing_to_cook(self):
        self.steps = self.steps[:1]
        self.stops('has no model steps')


if __name__ == '__main__':
    unittest.main()
