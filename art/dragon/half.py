#!/usr/bin/env python3
"""The pictures the mod draws the dragon with: the painter's own (models/textures/dragon) at half their size, in half/. Run it whenever one of those has changed.

  python3 half.py [--check]      --check only says which ones are old

Four points become one: colours by their mean in light, not in the file's numbers; the bumps by their mean direction, made as long as one again; the rest by its plain mean. half.txt here keeps what each was made from (a test reads it)."""
import hashlib, sys
from pathlib import Path

D = Path(__file__).resolve().parents[2] / 'models/textures/dragon'; H = D / 'half'; NOT = {'head_fire'}      # head_fire: only dragon.glb names it


def small(p):
    import numpy as np
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None; a = np.asarray(Image.open(p)); w = a[..., :3].astype(np.float32) / 255; four = lambda x: (x[::2, ::2] + x[1::2, ::2] + x[::2, 1::2] + x[1::2, 1::2]) / 4
    if 'albedo' in p.stem or 'glow' in p.stem:
        s = four(np.where(w <= .04045, w / 12.92, ((w + .055) / 1.055) ** 2.4)); s = np.where(s <= .0031308, s * 12.92, 1.055 * s ** (1 / 2.4) - .055)
    elif 'normal' in p.stem: n = four(w * 2 - 1); s = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6) / 2 + .5
    else: s = four(w)
    if a.shape[-1] == 4: s = np.concatenate([s, four(a[..., 3:].astype(np.float32) / 255)], -1)
    Image.fromarray((s * 255 + .5).clip(0, 255).astype(np.uint8)).save(H / p.name, optimize=False, compress_level=9)


if __name__ == '__main__':
    now = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(D.glob('*.png')) if p.stem not in NOT}; made = Path(__file__).with_suffix('.txt')
    was = dict(l.split()[::-1] for l in made.read_text().splitlines()) if made.exists() else {}; old = [n for n in now if was.get(n) != now[n] or not (H / n).exists()]
    if '--check' in sys.argv: sys.exit('old: ' + ' '.join(old) if old else 0)
    for n in old: small(D / n); print(n, flush=True)
    made.write_text(''.join(f'{h} {n}\n' for n, h in now.items()))
