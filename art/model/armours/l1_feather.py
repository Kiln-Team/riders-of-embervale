"""The pegasus's feathers for the Oathlight Barding: pearl white, and from the middle to the tip they turn to gold, as if they had been dipped into the light. Only colours change; the cut-out stays the pegasus's own.
python3 armours/l1_feather.py <folder with feather_pearl.png> <folder to write into>"""
import os
import sys

import numpy as np

sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')]
from PIL import Image
from paintlib import blur, lerp, noise, srgb, ss, to_srgb

#         left, right, top, bottom, shaft in a sheet of 1024; where the gold begins (0 root, 1 tip)
FEATHERS = ((0, 138, 0, 1024, 39, .40), (138, 277, 0, 1024, 178, .44), (277, 413, 0, 1024, 315, .46), (413, 540, 0, 656, 456, .50), (540, 665, 0, 656, 580, .50), (665, 793, 0, 656, 719, .54), (413, 515, 656, 1024, 455, .60), (515, 614, 656, 1024, 554, .62), (614, 715, 656, 1024, 655, .60), (715, 793, 656, 1024, 739, .62))


def paint(src, out):
    im = np.asarray(Image.open(f'{src}/feather_pearl.png')).copy(); N = im.shape[0]; k = N / 1024.; c = im[..., :3] / 255.; L = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype('f4'); al = im[..., 3] / 255.; glow = np.zeros((N, N, 3), 'f4'); gold, pale = srgb('#d9b468'), srgb('#f3dfae')
    for q, (x0, x1, y0, y1, sh, t0) in enumerate(FEATHERS):
        s = (slice(int(y0 * k), int(y1 * k)), slice(int(x0 * k), int(x1 * k))); Y, X = np.mgrid[s].astype('f4') / k; a = np.abs(X + .25 - sh); T = (Y - .55 * a - y0) / (y1 - y0) + .020 * np.sin(a * .9 + q) * np.sin(Y * .11 + 2 * q); m = ss(t0, .96, T); lum = L[s].mean(-1); e = blur(np.pad(al[s], 12, mode='edge'), 3.0 * k)[12:-12, 12:-12]; streak = np.clip(lum / np.maximum(blur(np.pad(lum, 24, mode='edge'), 8 * k)[24:-24, 24:-24], .05), .6, 1.4)
        body = lerp(pale, gold, ss(t0 + .10, 1., T)[..., None]) * (.86 * streak)[..., None]; L[s] = lerp(L[s], body, (m * .92)[..., None]); shaft = ss(2.4, 1.6, a) * ss(t0 - .25, t0, T); L[s] = lerp(L[s], pale, (shaft * .8)[..., None]); rim = ss(.90, .66, e) * m; glow[s] = srgb('#ffd98a') * (shaft * .55 * ss(t0, 1., T) + rim * .32)[..., None]
    im[..., :3] = (to_srgb(np.clip(L, 0, 1)) * 255 + .5).astype('u1'); Image.fromarray(im).save(f'{out}/l1_feather.png', optimize=os.environ.get('FINAL') == '1', compress_level=6); g = glow * (al > .5)[..., None]; Image.fromarray((to_srgb(np.clip(g, 0, 1)) * 255 + .5).astype('u1')).resize((1024, 1024), Image.BOX).save(f'{out}/l1_feather_glow.png')


if __name__ == '__main__':
    paint(*sys.argv[1:3])
