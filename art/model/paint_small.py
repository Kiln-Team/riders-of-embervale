"""Hoof, eye and mouth: python3 paint_small.py <old texture dir> <out dir>"""
import sys

import numpy as np

from paintlib import *


def main(old, out):
    n = 512; sh = (n, n); a = np.asarray(Image.open(f'{old}/hoof_albedo.png').convert('L').resize(sh, Image.BOX), 'f4') / 255; a = (a - a.mean()) / a.std()
    n1, n2 = fractal(sh, 90, 3, 5), fractal(sh, 22, 4, 4); ring = noise(sh, 16, 5, (1, 14)); c = srgb('#57483c') * (1 + .16 * a + .20 * ring + .14 * n1)[..., None]
    c = lerp(c, srgb('#6e5a43') * (1 + .2 * n2)[..., None], (ss(-.2, 1.6, n1 + .5 * n2) * .7)[..., None]); save_rgb(np.clip(c, 0, 1).astype('f4'), f'{out}/hoof_albedo.png'); normal_png(a * .00012 + ring * .00035 + n2 * .00012, 1600, f'{out}/hoof_normal.png')
    # eyes: dark, brown, a level pupil
    n = 512; Y, X = np.mgrid[0:n, 0:n].astype('f4') / n; c = np.broadcast_to(srgb('#2b1d18'), (n, n, 3)).copy(); f = noise((n, n), 7, 9)
    for cx, cy in ((.7075, .3000), (.2890, .7150)):
        r = np.hypot(X - cx, Y - cy) / .114; an = np.arctan2(Y - cy, X - cx); ray = .5 + .5 * np.sin(an * 46 + 2 * np.sin(an * 9)); m = ss(2.6, 2.4, r)
        q = lerp(srgb('#5d463c'), srgb('#241713'), ss(2.0, 1.05, r)[..., None]) * (1 + .06 * f)[..., None]; iris = lerp(srgb('#6b3d1b'), srgb('#2a150b'), ss(.35, 1.0, r)[..., None]) * (.75 + .4 * ray)[..., None]
        q = lerp(q, iris, ss(1.03, .97, r)[..., None]); pu = np.hypot((X - cx) / .062, (Y - cy) / .036); q = lerp(q, srgb('#050507'), ss(1.08, .92, pu)[..., None]); c = lerp(c, q, m[..., None])
    save_rgb(c.astype('f4'), f'{out}/eye_albedo.png'); write(Image.open(f'{old}/mouth_albedo.png').convert('RGB').resize((64, 64), Image.BOX), f'{out}/mouth_albedo.png'); done()


if __name__ == '__main__':
    main(*sys.argv[1:3])
