#!/usr/bin/env python3
"""The mod's pictures, packed as small as PNG gets without changing a single pixel: python3 art/tools/pack_pictures.py [--check] [FILE...]

Run it after a picture is new (FILE: just those; without: every picture the package holds, some 6 minutes with 7 processes).
Every packed picture is read back and compared with the one it replaces, all four channels of every pixel. One that comes out larger stays as it is.
The portraits in art/ and the horn's picture are the same files as the ones in icons/ (a test compares them): they are copied from there.

--check: writes nothing, says how much there is to gain. It needs pyoxipng, pillow and numpy:
    uv venv --python 3.12 V && uv pip install --python V/bin/python --only-binary :all: pyoxipng pillow numpy"""
import argparse
import io
import os
import shutil
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TWINS = {f'icons/portraits/{p.name}': f'art/portraits/{p.name}' for p in (ROOT / 'art/portraits').glob('*.png')} | {'icons/war-horn.png': 'art/icons/war-horn-256.png'}


def pack(job):
    name, write = job
    import numpy as np
    import oxipng
    from PIL import Image
    old = (ROOT / name).read_bytes()
    new = oxipng.optimize_from_memory(old, level=5, strip=oxipng.StripChunks.all(), optimize_alpha=False, interlace=oxipng.Interlacing.Off)
    a, b = (np.asarray(Image.open(io.BytesIO(x)).convert('RGBA')) for x in (old, new))
    if a.shape != b.shape or (a != b).any():
        raise SystemExit(f'{name}: not the same pixels any more, nothing written')
    if len(new) >= len(old):
        return name, len(old), len(old)
    if write:
        (ROOT / name).write_bytes(new)
    return name, len(old), len(new)


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument('--check', action='store_true')
    a.add_argument('--parts', type=int, default=max(1, (os.cpu_count() or 2) // 2 - 1))
    a.add_argument('files', nargs='*')
    a = a.parse_args()
    files = [str(Path(f).resolve().relative_to(ROOT)) for f in a.files] or \
        [str(p.relative_to(ROOT)) for d in ('models/textures', 'vfx', 'icons') for p in (ROOT / d).rglob('*.png')] + ['mod-icon.png']
    os.environ['RAYON_NUM_THREADS'] = '1'
    before = after = 0
    with ProcessPoolExecutor(a.parts) as pool:
        for name, old, new in pool.map(pack, [(f, not a.check) for f in sorted(files, key=lambda f: -(ROOT / f).stat().st_size)]):
            before, after = before + old, after + new
            if new < old:
                print(f'{old / 1e6:6.2f} -> {new / 1e6:6.2f} MB  {name}', flush=True)
                if not a.check and name in TWINS:
                    shutil.copyfile(ROOT / name, ROOT / TWINS[name])
    print(f'{len(files)} pictures: {before / 1e6:.1f} -> {after / 1e6:.1f} MB' + (' (nothing written)' if a.check else ''))


if __name__ == '__main__':
    main()
