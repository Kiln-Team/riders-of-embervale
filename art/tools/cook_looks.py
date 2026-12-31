#!/usr/bin/env python3
"""The big cook, in parts side by side: python3 art/tools/cook_looks.py --kiln KILN/tools --game DIR [--exe EXE] [--parts N] [MOD]   (Linux, mac)

Makes every model of assets/cook.json, and leaves the same files as Kiln's own
    modelcook.py --game DIR recipe assets/cook.json --no-dispatch --update-manifest
byte for byte, its one report and assets/assets.json too. Clips and sounds are other tools' steps: they stay as they are.

How: Kiln's cook goes through the recipe, makes one model after the other, and writes at the very end. Each part goes through it just like that but
makes only the models it has drawn, and leaves before anything is written. Then Kiln's cook runs once more, is handed the finished models instead of
making them, and writes. So nothing here knows what a report or a manifest looks like, and there is nothing to merge.

It stops, says why, and has written nothing when a part fails or is killed, when a model doesn't pass Kiln's checks, when one is missing, and when two
steps would make the same model or the same file.

--parts  default: this job's share of the machine as tools/run gives it (KILN_CHECK_JOBS), elsewhere the cores nobody uses; never more than the
         free memory holds
DIR may be a folder with nothing but the client's exe, as the runners have it: our models take only the game's types, nothing from its archive.

Afterwards, as after every cook: art/tools/clean_reports.py, KIT/share_meshes.py."""
import argparse
import hashlib
import json
import multiprocessing
import os
import pickle
import signal
import sys
import tempfile
import time
from collections import Counter
from multiprocessing.connection import wait
from pathlib import Path

MEMORY = 1 << 30                                             # for each part: it needs some 550 MB


class Stop(Exception):
    """Nothing is written."""


class Wrong(Exception):
    """The files are written, and something is the matter with them."""


class Enough(BaseException):
    """This pass has what it came for. No Exception: nobody on the way may take it for a mistake."""


def fitting():
    """How many parts this machine has room for, and who says so."""
    share = os.environ.get('KILN_CHECK_JOBS', '')
    if share.isdigit() and int(share):
        parts, why = int(share), "this job's share of the machine"
    else:
        cores = len(os.sched_getaffinity(0)) if hasattr(os, 'sched_getaffinity') else os.cpu_count() or 1
        parts, why = max(1, cores - round(os.getloadavg()[0])), 'the cores nobody uses'
    try:
        free = next(int(line.split()[1]) * 1024 for line in open('/proc/meminfo') if line.startswith('MemAvailable'))
    except (OSError, StopIteration):
        return parts, why
    return (parts, why) if free >= parts * MEMORY else (max(1, free // MEMORY), 'the free memory')


def types_only(modelcook):
    """A game folder without the archive: an id of ours is never one of the game's, and a step that does read something stops."""
    class NoArchive:
        def __init__(self, path):
            self.path, self.version, self.bundles = Path(path) / 'no-archive.kfc', 'types only', {}

        def has(self, key):
            return False

        def by_guid(self, guid):
            return []

        def resources_of_type(self, kind):
            return []

        def read(self, key):
            raise Stop(f'{key}: this step needs the game\'s archive, and there is none in {self.path.parent}')
    modelcook.Kfc = NoArchive


class Cook:
    def __init__(self, tools, recipe, game, exe):
        for tool in ('modelcook', 'kfc', 'animcook'):
            sys.path.insert(0, str(tools / tool))
        import modelcook
        self.kiln, self.recipe, self.game, self.exe = modelcook, recipe, game, exe
        if not any(game.glob('*.kfc')):
            types_only(modelcook)
        self.make = modelcook.steps.model
        self.archive, self.types = modelcook._ctx(argparse.Namespace(game=str(game), exe=exe))
        if modelcook.recipe.side_of(self.archive) == 'server':
            raise Stop(f'{game} is a server: it makes no models')
        self.count = sum(step['op'] in ('model', 'worn') for _, step in modelcook.recipe.own_steps(modelcook.recipe.load(recipe)))
        if not self.count:
            raise Stop(f'{recipe} has no model steps')

    def walk(self, answer):
        """Kiln's cook up to its last model, with answer(n, make, asked) where it would make model n; None: not mine, go on."""
        n = -1

        def model(archive, types, gltf, base, **asked):
            nonlocal n
            n += 1
            back = answer(n, lambda: self.make(archive, types, gltf, base, **asked), asked)
            if n + 1 == self.count:
                raise Enough
            return back or ({'-': b''}, [{'file': '-'}] * 2, {})      # a mesh and a model of nothing: Kiln looks at both, and nothing is written
        self.kiln.steps.model = model
        try:
            self.kiln.recipe.run(self.recipe, self.archive, self.types)
        except Enough:
            return
        finally:
            self.kiln.steps.model = self.make
        raise Wrong(f'the cook went on after its last model: Kiln counts other steps than {self.count}')

    def looks(self):
        """Name, file stem and id of every model, in the recipe's order."""
        found = []
        try:
            self.walk(lambda n, make, asked: found.append((asked.get('name') or asked['stem'], asked.get('stem') or asked['name'], asked['guid'])))
        except (Stop, Wrong):
            raise
        except Exception as e:                               # what is wrong with the recipe itself shows here, before a minute is spent
            raise Stop(f'{type(e).__name__}: {e}')
        for what, at in (('name', 0), ('file', 1), ('id', 2)):
            twice = [x for x, times in Counter(look[at] for look in found).items() if times > 1]
            if twice:
                raise Stop(f'doubled: {", ".join(twice[:5])}: more than one step makes a model with this {what}')
        return found

    def part(self, number, looks, drawn, folder):
        """One process: draws the next model nobody has, until there is none left."""
        def draw():
            with drawn.get_lock():
                drawn.value += 1
                return drawn.value - 1
        mine = draw()

        def answer(n, make, asked):
            nonlocal mine
            if n == mine:
                keep(folder, n, make())
                mine = draw()
            if mine >= self.count:
                raise Enough
        try:
            if mine < self.count:
                self.walk(answer)
        except BaseException as e:
            (folder / f'{number}.failed').write_text(f'{looks[mine][0]}: {e if isinstance(e, Stop) else f"{type(e).__name__}: {e}"}', encoding='utf-8')
            sys.exit(1)

    def side_by_side(self, looks, parts, folder):
        fork = multiprocessing.get_context('fork')            # a part has the game's types and the recipe already
        drawn = fork.Value('i', 0)
        crew = {fork.Process(target=self.part, args=(i, looks, drawn, folder), daemon=True): i for i in range(parts)}
        for p in crew:
            p.start()
        at_work, said = dict(crew), time.time()
        try:
            while at_work:
                ended = wait([p.sentinel for p in at_work], timeout=5)
                for p in [p for p in at_work if p.sentinel in ended]:
                    p.join()
                    number = at_work.pop(p)
                    if p.exitcode:
                        why = folder / f'{number}.failed'
                        raise Stop(why.read_text(encoding='utf-8') if why.is_file() else
                                   f'part {number + 1} was ended from outside ({signal.Signals(-p.exitcode).name if p.exitcode < 0 else p.exitcode}): too little memory?')
                if time.time() - said > 30:
                    said = time.time()
                    print(f'  {len(list(folder.glob("*.model")))} of {self.count}', flush=True)
        finally:
            for p in at_work:
                p.terminate()
            for p in at_work:
                p.join()

    def write(self, looks, folder):
        """Kiln's own cook, with every model already made."""
        n, known = -1, {}

        def model(archive, types, gltf, base, **asked):
            nonlocal n
            n += 1
            files, entries, report = kept(folder, n, known)
            if report['guid'] != asked['guid'] or looks[n][2] != asked['guid']:
                raise Stop(f'{looks[n][0]}: the recipe has changed while it was cooked')
            return files, entries, report
        self.kiln.steps.model = model
        words = ['--game', str(self.game), *(['--exe', self.exe] if self.exe else []), 'recipe', str(self.recipe), '--no-dispatch', '--update-manifest']
        try:
            back = self.kiln.main(words)
        finally:
            self.kiln.steps.model = self.make
        if back == 2:
            raise Stop("Kiln's cook gave up, see above")
        if back:
            raise Wrong("Kiln's cook is not content, see above")

    def look_over(self, looks, folder):
        """What stands in the mod now: every model once in the report and once in the manifest, with its mesh, and the same bytes as were made."""
        assets = self.recipe.parent
        doc = self.kiln.recipe.load(self.recipe)
        report = json.loads((assets / doc.get('out', 'cooked') / self.kiln.recipe.report_name(doc)).read_text(encoding='utf-8'))
        said, listed = Counter(o['file'] for o in report['outputs']), json.loads((assets / 'assets.json').read_text(encoding='utf-8'))['entries']
        named, manifest = Counter(e['file'] for e in listed), {e['file']: e for e in listed}
        for n, (name, _, _) in enumerate(looks):
            files, entries, _ = pickle.loads((folder / f'{n}.model').read_bytes())
            model = next(entry['file'] for entry in entries if entry['kind'] == 'resource')
            if named[model] != 1:
                raise Wrong(f'{name}: {model} is {named[model]} times in assets.json')
            mesh = manifest[model]['patch'][0]['blob']                     # its own, or that of a model with the same one: Kiln's cook keeps equal meshes once
            for file, mark in files.items():
                file = mesh if file.endswith('.blob') else file
                if said[file] != 1 or hashlib.sha256((assets / file).read_bytes()).hexdigest() != mark:
                    raise Wrong(f'{name}: {file} is not what was made, or {said[file]} times in the report')
            if named[mesh] != 1:
                raise Wrong(f'{name}: {mesh} is {named[mesh]} times in assets.json')
        if self.kiln.recipe.needs_cook(self.recipe):
            raise Wrong('Kiln says it has to be cooked again')


def keep(folder, n, made):
    """A finished model on the disk. All coats of an armour have the same mesh: it is kept once."""
    files, entries, report = made
    marks = {}
    for file, data in files.items():
        marks[file] = mark = hashlib.sha256(data).hexdigest()
        if not (folder / mark).exists():
            (folder / f'{mark}.{os.getpid()}').write_bytes(data)
            os.replace(folder / f'{mark}.{os.getpid()}', folder / mark)
    with open(folder / f'{n}.model', 'xb') as f:               # x: no model is made twice
        pickle.dump((marks, entries, report), f)


def kept(folder, n, known):
    marks, entries, report = pickle.loads((folder / f'{n}.model').read_bytes())
    for mark in marks.values():
        if mark not in known:
            known[mark] = (folder / mark).read_bytes()
    return {file: known[mark] for file, mark in marks.items()}, entries, report


def main(argv=None):
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument('--pack', type=Path)
    ask.add_argument('mod', nargs='?', default=Path(__file__).resolve().parents[2], type=Path)
    ask.add_argument('--kiln', required=True, type=Path, help="the tools folder of a Kiln checkout")
    ask.add_argument('--game', required=True, type=Path)
    ask.add_argument('--exe')
    ask.add_argument('--parts', type=int)
    given = ask.parse_args(argv)
    started = time.time()
    try:
        if given.parts is not None and given.parts < 1:
            raise Stop('--parts takes a number from 1 up')
        cook = Cook(given.kiln.resolve(), (given.pack or given.mod).resolve() / 'assets' / 'cook.json', given.game, given.exe)
        looks = cook.looks()
        parts, why = (given.parts, '--parts') if given.parts else fitting()
        parts = min(parts, len(looks))
        print(f'{len(looks)} models, {parts} side by side ({why})', flush=True)
        with tempfile.TemporaryDirectory(prefix='cook-looks-') as folder:
            folder = Path(folder)
            cook.side_by_side(looks, parts, folder)
            missing = [name for n, (name, _, _) in enumerate(looks) if not (folder / f'{n}.model').is_file()]
            if missing:
                raise Stop(f'missing: {", ".join(missing[:5])}{" ..." if len(missing) > 5 else ""}: no part has made {"it" if len(missing) == 1 else "them"}')
            for n, (name, _, _) in enumerate(looks):
                report = pickle.loads((folder / f'{n}.model').read_bytes())[2]
                if not report['ok']:
                    raise Stop(f'{name}: Kiln\'s checks say no: {", ".join(c for c, good in report["checks"].items() if not good)}')
            cook.write(looks, folder)
            cook.look_over(looks, folder)
    except Stop as e:
        print(f'STOPPED, nothing is written: {e}')
        return 1
    except Wrong as e:
        print(f'WRITTEN, BUT WRONG: {e}')
        return 1
    print(f'cooked: {len(looks)} models in {time.time() - started:.0f} s, {parts} side by side')
    return 0


if __name__ == '__main__':
    sys.exit(main())
