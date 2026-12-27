"""python3 armours/pattern_paint.py <atlas.json> <bake dir> <out dir>: plain colours with shadows, a glow map, and the second set of pictures (AR_Fine). See sample_paint.py for edges and wear."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *


def one(A, atlas, bake, out, stem, colour):
    a = A[atlas]; N = a['px']; ao = up2(np.load(f'{bake}/{atlas}_ao.npy').astype('f4'), N); save_rgb(np.broadcast_to(srgb(colour), (N, N, 3)) * (.35 + .65 * ao[..., None]), f'{out}/armour/{stem}.png'); save_orm(ao, np.full((N, N), .32, 'f4'), np.ones((N, N), 'f4'), f'{out}/armour/{stem}_orm.png', N // 2)
    normal_png(fractal((N, N), 40, 1) * .0002, a['density'], f'{out}/armour/{stem}_n.png'); done()


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); one(A, 'armour', bake, out, 'pattern_main', '#d9a94e'); one(A, 'fine', bake, out, 'pattern_fine', '#8fb4d8'); a = A['armour']; n = 512; k = n / a['px']; g = np.zeros((n, n, 3), 'f4')
    for r in a['rect'].values():                       # a line of light down the middle of every piece
        x, y, w, h = [v * k for v in r[:4]]; yy, xx = np.mgrid[0:n, 0:n]; m = (xx > x) & (xx < x + w) & (yy > y) & (yy < y + h); d = np.abs(yy - y - h / 2) if w > h else np.abs(xx - x - w / 2); g += (np.exp(-(d / 2.2) ** 2) * m)[..., None] * np.array(srgb('#ffa12e'))
    save_rgb(g.clip(0, 1), f'{out}/armour/pattern_glow.png')
    from PIL import Image          # dyed feathers: the pegasus's own picture in other colours, its transparency as it is
    p = np.asarray(Image.open(f'{out}/feather_pearl.png')).copy(); c = p[..., :3] / 255.; grey = c.mean(-1, keepdims=True); p[..., :3] = (255 * np.clip(grey * np.array([.96, .74, .36]) + .25 * (c - grey), 0, 1)).round(); Image.fromarray(p).save(f'{out}/armour/pattern_feather.png', optimize=True)
    y = np.mgrid[0:1024, 0:1024][0]; save_rgb((np.exp(-((y % 128 - 64) / 1.6) ** 2) * (p[::2, ::2, 3] > 127))[..., None].astype('f4') * np.array(srgb('#ffa12e'), 'f4'), f'{out}/armour/pattern_feather_glow.png')          # black where no feather is


if __name__ == '__main__':
    main(*sys.argv[1:4])
