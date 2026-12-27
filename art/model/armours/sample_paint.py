"""The sample's pictures: python3 armours/sample_paint.py <atlas.json> <bake dir> <out dir>. Grey-box quality on purpose: it shows where the numbers are, not how to paint.
atlas.json: every piece's place. bake dir: armour_ao.npy (0 to 1), armour_pos.npy (x, y, z in metres), armour_nrm.npy."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *

LOOK = {'metal': ('#a9adb1', .38, 1.), 'leather': ('#4a3020', .62, 0.), 'cloth': ('#1c5d5e', .88, 0.)}          # colour, roughness, metal


def main(aj, bake, out):
    A = json.load(open(aj))['armour']; N, D = A['px'], A['density']; sh = (N, N); ao = up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), N); pos = up2(np.load(f'{bake}/armour_pos.npy')[..., 2], N)
    base, rough, metal, H, edge = np.full(sh + (3,), .2, 'f4'), np.full(sh, .6, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh, 'f4'), np.full(sh, 1., 'f4')
    for name, r in A['rect'].items():                 # r = x, y, w, h in pixels from the top left, and a fifth number if the piece lies on its side
        x, y, w, h = r[:4]; p = 6; s = (slice(max(0, y - p), min(N, y + h + p)), slice(max(0, x - p), min(N, x + w + p))); c, ro, me = LOOK[name.split('.')[0]]; base[s], rough[s], metal[s] = srgb(c), ro, me
        V, U = np.mgrid[s]; edge[s] = np.minimum(np.minimum(U - x, x + w - U), np.minimum(V - y, y + h - V)).clip(0) / D                # metres to the piece's rim
    n1, n2 = fractal(sh, 150, 1), noise(sh, 5, 2); wear = ss(.007, .001, edge) * metal; H += n1 * .0002 - .0006 * ss(.004, .0, np.abs(edge - .02)) * metal; dirt = ss(.9, .4, ao) * .6 + ss(1.7, 1.2, pos) * .12
    base = np.clip(base * (1 + .06 * n1 + .04 * n2)[..., None], 0, 1); base = lerp(base, np.array([.9, .9, .9]), (wear * .6)[..., None]); base = lerp(base, np.array([.06, .045, .03]), dirt[..., None])
    os.makedirs(f'{out}/armour', exist_ok=True); save_rgb(base, f'{out}/armour/sample_main.png'); save_orm(ao, np.clip(rough - .1 * wear + .3 * dirt, .05, 1), np.clip(metal * (1 - .7 * dirt), 0, 1), f'{out}/armour/sample_main_orm.png', 1024); normal_png(H, D, f'{out}/armour/sample_main_n.png'); done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
