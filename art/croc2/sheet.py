# SPDX-License-Identifier: MIT
"""sheet.py: the grey sheet: every side of the crocodile beside a photograph from that side.  sheet.py draw <croc.npz> [names] | sheet.py join <out.jpg>"""
import os, sys, tempfile
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import look
from look import L, OUT, GREY
PH = 'out/mounts/ref/photos/crocodile'; D = f'{OUT}/work/sheet'; SUN = (-.80, .62, .30)
# name: words, view (rest pose), size, photograph, its cut, turned round
VIEWS = dict(
    side=('side', (-4.1, 1.0, 2.62, 0, .86, 2.60, 25), 'big_porosus_592737024', (0, 0, 1, 1), 0),
    quarter=('three quarters', (-2.1, 1.55, 4.75, .02, .86, 2.60, 27), 'big_palustris_18543024', (0, 0, 1, 1), 0),
    front=('front', (-1.05, 1.42, 6.3, 0, .87, 2.6, 15.5), 'big_palustris_614472634', (0, 0, 1, 1), 1),
    eye=('eye', (-1.05, 1.17, 2.72, -.17, 1.03, 2.33, 23), 'big_palustris_18543024', (.20, .18, .60, .55), 0),
    mouth=('lip and teeth', (-1.55, .92, 2.98, -.15, .85, 2.92, 25), 'big_porosus_592737039', (0, 0, 1, 1), 0),
    nape=('neck and back', (-2.9, 2.0, 2.6, .05, .98, .95, 33), 'big_palustris_335298341', (0, 0, 1, 1), 0))


def draw(npz, names):
    os.makedirs(D, exist_ok=True); q = np.load(npz, allow_pickle=True)
    for n in names or ['film', 'near', 'whole', *VIEWS, 'dragon']:
        with tempfile.TemporaryDirectory(dir=f'{OUT}/work') as d:
            if n == 'dragon':
                z = np.load('out/dragon/kit/low/lod0.npz'); P, F, m = [], [], 0
                for k in ('dragon_head', 'dragon_body', 'dragon_horn', 'dragon_wing'):
                    P.append(z[k + '.P']), F.append(z[k + '.F'] + m); m += len(P[-1])
                P = np.vstack(P); L.write(d, P, np.vstack(F), np.tile(GREY['clay'], (len(P), 1)), np.full(len(P), .06)); L.draw(d, np.array((9.5, 7.2, 13.2)), np.array((0, 4.9, 6.6)), 32, (1440, 810), 2, ground=False).save(f'{D}/{n}.png'); print(n, flush=True); continue
        S = {'film': ('film', 1920, 1080), 'near': ('film15', 1920, 1080), 'whole': ('=-8.6,3.0,3.4,0,.42,-.45,46', 1440, 810)}
        v, w, h = S.get(n) or ('=' + ','.join(map(str, VIEWS[n][1])), 960, 640)
        s = (-.95, .5, -.25) if n in ('film', 'near') else SUN
        look.main_([npz, f'{D}/{n}.png', v, '--size', str(w), str(h), '--rays', '3', '--cols', '1', '--sun', *map(str, s)] + ([] if n in ('film', 'near') else ['--rest']))


def photo(n, cut, turn, w, h):
    m = Image.open(f'{PH}/{n}.jpg').convert('RGB'); a, b = m.size; m = m.crop((int(cut[0] * a), int(cut[1] * b), int(cut[2] * a), int(cut[3] * b)))
    m = m.transpose(Image.FLIP_LEFT_RIGHT) if turn else m; k = max(w / m.width, h / m.height); m = m.resize((round(m.width * k), round(m.height * k)), Image.LANCZOS); x, y = (m.width - w) // 2, (m.height - h) // 2
    return m.crop((x, y, x + w, y + h))


def join(out):
    font = ImageFont.load_default(26); rows = -(-len(VIEWS) // 2); pw, ph = 720, 480; S = Image.new('RGB', (2880, 810 + rows * ph + 810), (20, 20, 20)); d = ImageDraw.Draw(S)
    def put(m, x, y, words):
        S.paste(m, (x, y)); d.text((x + 13, y + 9), words, fill=(0, 0, 0), font=font); d.text((x + 12, y + 8), words, fill=(255, 255, 255), font=font)
    I = lambda n, w, h: Image.open(f'{D}/{n}.png').convert('RGB').resize((w, h), Image.LANCZOS)  # noqa: E731
    put(I('film', 1440, 810), 0, 0, "the film's own camera at 2.2 s (flat ground = the water)"); put(I('near', 1440, 810), 1440, 0, 'the same, two and a half times nearer')
    for k, (n, (words, _, p, cut, turn)) in enumerate(VIEWS.items()):
        x, y = k % 2 * 1440, 810 + k // 2 * ph; put(I(n, pw, ph), x, y, words); put(photo(p, cut, turn, pw, ph), x + pw, y, 'photograph')
    y = 810 + rows * ph; put(I('whole', 1440, 810), 0, y, 'the whole animal (legs: old ones with scales, they stay under water)'); put(I('dragon', 1440, 810), 1440, y, "our dragon's game mesh in the same grey")
    S.save(out, quality=92); print(out, S.size)


if __name__ == '__main__':
    draw(sys.argv[2], sys.argv[3:]) if sys.argv[1] == 'draw' else join(sys.argv[2])
