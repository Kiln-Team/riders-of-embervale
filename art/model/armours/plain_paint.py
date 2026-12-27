"""The smallest painter: python3 armours/plain_paint.py <atlas.json> <bake dir> <out dir>. See sample_paint.py for the shadows, edges and wear."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *


def main(aj, bake, out, me='plain'):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); a = A['armour']; N = a['px']; ao = up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), N); base, rough, metal = np.full((N, N, 3), .2, 'f4'), np.full((N, N), .8, 'f4'), np.zeros((N, N), 'f4')
    for name, r in a['rect'].items():
        x, y, w, h = r[:4]; s = (slice(max(0, y - 6), min(N, y + h + 6)), slice(max(0, x - 6), min(N, x + w + 6))); plate = a['size'][name][2].get('kind') != 'cloth'; base[s] = srgb('#bb7858' if plate else '#474d1c'); rough[s] = .35 if plate else .9; metal[s] = plate
    save_rgb(base * (.4 + .6 * ao[..., None]), f'{out}/armour/{me}_main.png'); save_orm(ao, rough, metal, f'{out}/armour/{me}_main_orm.png', 1024); normal_png(fractal((N, N), 40, 1) * .0002, a['density'], f'{out}/armour/{me}_main_n.png'); done()
    b = A['soft']; n = b['px']; im = np.zeros((n, n, 4), 'f4'); hair = noise((n, n), 7, 3, (1, 12)) if True else 0
    for name, r in b['rect'].items():
        x, y, w, h = r[:4]; s = (slice(y, y + h), slice(x, x + w)); V = np.linspace(0, 1, h)[:, None] if len(r) == 4 else np.linspace(0, 1, w)[None]; k = hair[s]; im[s + (slice(0, 3),)] = (np.array(srgb('#b9ad9c')) * (.7 + .15 * k[..., None])).clip(0, 1); im[s + (3,)] = (V < .55 + .22 * k)
    im[..., :3] = to_srgb(np.where(im[..., :3] == 0, np.array(srgb('#b9ad9c')), im[..., :3])); Image.fromarray((im.clip(0, 1) * 255).astype('u1'), 'RGBA').save(f'{out}/armour/{me}_soft.png')


if __name__ == '__main__':
    main(*sys.argv[1:4])
