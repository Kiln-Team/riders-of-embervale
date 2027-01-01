#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The finished models and pictures with their last digits rounded, so that a player downloads less: numbers nobody can see, but a zip file has to store.

  python3 art/tools/round_looks.py [FILE...]           the last step before the cook: rounds what isn't yet, and packs the pictures (pack_pictures.py)
  python3 art/tools/round_looks.py --off [FILE...]     the switch back: models/ has the files in full quality again, byte for byte, and art/full is empty
  python3 art/tools/round_looks.py --check [FILE...]   writes nothing; 0 = every file is rounded, and from the one in full quality
  python3 art/tools/round_looks.py --take FILE...      see below

The full quality of every rounded file is in art/full/models, outside the package. What draws from the pictures takes them there (art/pegasus/look, art/pegasus/photo, art/portraits).
**Whoever changes a model or a picture in models/** starts with --off on it, and runs this again at the end, after leg_order.py, armour_joints.py and jaw.py: a file that is new goes into art/full by itself.
A file that somebody changed after it was rounded is left alone, with a word: --off and once more, or --take if its rounded numbers may be the full quality from now on.

How far (out/diet of 12-23 has the measurements; Kiln's own compression of the pictures moves them further than this):
  models    places to 1/65536 m, places in the picture to 1/65536 of it, normals to 1/4096. The clips are art/anim/smaller.py's.
            Fur that is cut into fur_1, fur_2 ... (a part has room for 65,535 corners) is one paint: all of them name fur_1 here, so that a model stays
            within 12 materials, the most any model of the game has. art/full keeps their names and how they were cut.
            Then lean_models.py goes over it: equal points once, as few parts as hold them, the triangles in the order that costs the graphics card least. The same triangles, number for number, in another order.
  colours   the last bit (steps of 2 of 255). Transparency stays, and so do pictures of light (_glow) and the eye.
  normals   the last bit of red and green. Blue is 255 all over: Kiln works it out from the other two and doesn't read it.
  surfaces  the last two bits (_orm).
A picture that isn't smaller afterwards (very smooth ones) ships in full quality: the same file is in both places then."""
import argparse
import io
import json
import os
import re
import shutil
import struct
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lean_models  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
MODEL = {'POSITION': 2. ** 16, 'NORMAL': 2. ** 12, 'TEXCOORD_0': 2. ** 16}
WHOLE = '_glow.png', 't5_eye.png', 't6_feathers.png'
FUR = re.compile(r'fur_\d+')


def one_fur(doc):
    """Every fur_N is drawn with fur_1, and the materials nobody names any more are gone."""
    names, parts = [m.get('name', '') for m in doc.get('materials', [])], [p for m in doc['meshes'] for p in m['primitives'] if 'material' in p]
    if sum(bool(FUR.fullmatch(n)) for n in names) < 2:
        return
    kind = [{k: v for k, v in m.items() if k != 'name'} for m, n in zip(doc['materials'], names) if FUR.fullmatch(n)]
    assert all(k == kind[0] for k in kind), 'the parts of the fur are not one paint'
    first = names.index('fur_1')
    for p in parts:
        if FUR.fullmatch(names[p['material']]):
            p['material'] = first
    kept = sorted({p['material'] for p in parts})
    for p in parts:
        p['material'] = kept.index(p['material'])
    doc['materials'] = [doc['materials'][i] for i in kept]


def model(data):
    """A .glb with rounded numbers, and its triangles and points in the card's order (lean_models.py). What is seen of it stays as it is."""
    size, = struct.unpack_from('<I', data, 12)
    doc, rest, done = json.loads(data[20:20 + size]), bytearray(data[20 + size:]), set()
    for part in (p for m in doc['meshes'] for p in m['primitives']):
        assert not part.get('targets')
        for kind, i in part['attributes'].items():
            if kind not in MODEL or i in done:
                continue
            done.add(i)
            a = doc['accessors'][i]
            view = doc['bufferViews'][a['bufferView']]
            assert a['componentType'] == 5126 and 'byteStride' not in view and 'sparse' not in a
            wide = int(a['type'][-1])
            v = np.frombuffer(rest, '<f4', a['count'] * wide, 8 + view.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, wide)
            v[:] = np.round(v.astype('f8') * MODEL[kind]) / MODEL[kind] + 0.
            if 'min' in a:
                a['min'], a['max'] = v.min(0).tolist(), v.max(0).tolist()
    one_fur(doc)
    text = json.dumps(doc, separators=(',', ':'), ensure_ascii=False).encode()
    text += b' ' * (-len(text) % 4)
    out = struct.pack('<4sIIII', b'glTF', 2, 20 + len(text) + len(rest), len(text), 0x4E4F534A) + text + rest
    return lean_models.file(out)[0]


def picture(name, px):
    """A picture's pixels (RGBA), rounded."""
    normal, step = name.endswith(('_n.png', '_normal.png')), 4 if name.endswith('_orm.png') else 2
    px = px.copy()
    px[..., :3] = np.minimum(255, (px[..., :3].astype('u2') + step // 2) // step * step)
    if normal:
        px[..., 2] = 255
    return px


def pixels(path):
    from PIL import Image
    return np.asarray(Image.open(path).convert('RGBA'))


def work(job):
    """(name, what was there, bytes before, bytes after). What was there: 'rounded', 'full' (smaller as it is), 'new' or 'changed' (after it was rounded)."""
    root, name, do = job
    here, full = root / name, root / 'art' / 'full' / name
    is_model, old = name.endswith('.glb'), here.read_bytes()

    def rounded(path):
        return model(path.read_bytes()) if is_model else picture(name, pixels(path))

    def same(a, b):
        return a == b if is_model else a.shape == b.shape and bool((a == b).all())
    mine = old if is_model else pixels(here)
    state = 'new'
    if full.exists():
        state = 'rounded' if same(mine, rounded(full)) else 'full' if old == full.read_bytes() else 'changed' if same(mine, rounded(here)) else 'new'     # rounding changes nothing in some
    if do == 'off':
        if state in ('rounded', 'full'):
            full.replace(here)
        elif state == 'new':
            full.unlink(missing_ok=True)       # an older one
    elif do == 'take' or do == 'round' and state == 'new':
        if state in ('new', 'changed'):
            full.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(here, full)
        out = rounded(full)
        if not is_model:
            import pack_pictures
            from PIL import Image
            png = io.BytesIO()
            Image.fromarray(out if (out[..., 3] < 255).any() else out[..., :3]).save(png, 'PNG', compress_level=1)
            here.write_bytes(png.getvalue())
            pack_pictures.pack((here, True))
            assert same(pixels(here), out), name
            if here.stat().st_size >= full.stat().st_size:
                shutil.copyfile(full, here)
        else:
            here.write_bytes(out)
            assert same(model(out), out), name
    return name, state, len(old), here.stat().st_size


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    for how in ('off', 'check', 'take'):
        a.add_argument(f'--{how}', dest='do', action='store_const', const=how, default='round')
    a.add_argument('--parts', type=int, default=max(1, (os.cpu_count() or 2) // 2 - 1))
    a.add_argument('files', nargs='*')
    a.add_argument('--pack', type=Path, default=ROOT)
    a = a.parse_args()
    root = a.pack.resolve()
    if a.do == 'take' and not a.files:
        sys.exit('--take needs the names of the files.')
    every = [p for p in (root / 'models').rglob('*') if p.suffix in ('.glb', '.png') and '-clips' not in p.name and not p.name.endswith(('-rider.glb', *WHOLE))]
    files = sorted((Path(f).resolve() for f in a.files) if a.files else every, key=lambda p: -p.stat().st_size)
    if odd := [str(p) for p in files if p not in every]:
        sys.exit('Not a file this rounds: ' + ', '.join(odd))
    os.environ['RAYON_NUM_THREADS'] = '1'
    before = after = 0
    stands, bad = {}, []
    with ProcessPoolExecutor(a.parts) as pool:
        for name, state, old, new in pool.map(work, [(root, p.relative_to(root).as_posix(), a.do) for p in files]):
            before, after, stands[state] = before + old, after + new, stands.get(state, 0) + 1
            if state == 'changed' and a.do != 'take' or a.do == 'check' and state == 'new':
                bad.append(f'{name}: ' + {'changed': 'changed after it was rounded, left alone (--off and once more, or --take)', 'new': 'not rounded'}[state])
    print(*bad, f'{len(files)} files ({", ".join(f"{n} {s}" for s, n in sorted(stands.items()))}): {before / 1e6:.1f} -> {after / 1e6:.1f} MB', sep='\n')
    sys.exit(bool(bad))


if __name__ == '__main__':
    main()
