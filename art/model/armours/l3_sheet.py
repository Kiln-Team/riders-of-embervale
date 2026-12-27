"""The Hushblade's sheet: fifteen finished pictures on one page. Runs as a second `paint` behind `shots` in the same job (legend.sh ... build bake paint shots paint), because the kit's own sheet has a fixed nine."""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

GRID = ((('front', 'the magpie in the king\'s mantle, worn inside out'), ('backr', 'from the right: black and closed, and somebody is looking for it'), ('head', 'beak, hood, and the crown on the hood\'s tail')),
        (('peg_fold', 'pegasus, wings folded'), ('peg_glide', 'gliding'), ('peg_under', 'from below: the white window, and what is pinned under the wings')),
        (('player', 'what the player sees'), ('peg_player', 'the same on the pegasus'), ('peg_playerfly', 'and in the air')),
        (('gallop', 'galloping'), ('n_gallop', 'the same by night'), ('n_front', 'by night one sees what it took')),
        (('rump', 'close: the mantle\'s inside, the king\'s rings on the tail'), ('rumpr', 'close: the reward for this very horse'), ('front@idle_graze:2.0', 'grazing: the crown hangs from the hood\'s tail')))


def font(s):
    for p in ('/System/Library/Fonts/Helvetica.ttc', '/usr/share/fonts/noto/NotoSans-Regular.ttf'):
        if os.path.exists(p):
            return ImageFont.truetype(p, s)
    return ImageFont.load_default(s)


def icon(p):
    """The kit draws the armour without the horse, and so the lower beak, which sits on the jaw, floats before the breast like a splinter. Whatever large piece hangs on nothing is taken out."""
    im = Image.open(p).convert('RGBA'); a = np.asarray(im).copy(); solid = a[..., 3] > 24; seen = np.zeros(solid.shape, bool); parts = []
    for y, x in zip(*np.nonzero(solid)):
        if seen[y, x]:
            continue
        seen[y, x] = True; todo, got = [(y, x)], []
        while todo:
            b, c = todo.pop(); got.append((b, c))
            for v, u in ((b - 1, c), (b + 1, c), (b, c - 1), (b, c + 1)):
                if 0 <= v < solid.shape[0] and 0 <= u < solid.shape[1] and solid[v, u] and not seen[v, u]:
                    seen[v, u] = True; todo.append((v, u))
        parts.append(got)
    for got in sorted(parts, key=len)[:-1]:
        if len(got) > 150:
            near = np.zeros(solid.shape, bool); near[tuple(np.array(got).T)] = True
            for _ in range(3):
                near[1:-1, 1:-1] |= near[:-2, 1:-1] | near[2:, 1:-1] | near[1:-1, :-2] | near[1:-1, 2:]
            a[near] = 0; print('ICON a loose piece of', len(got), 'pixels taken out')
    Image.fromarray(a, 'RGBA').save(p, optimize=True)


def main(out):
    if os.path.exists(f'{out}/horse-armor-l3.png'):
        icon(f'{out}/horse-armor-l3.png')
    w, h, g, cap = 860, 626, 8, 30; im = Image.new('RGB', (3 * (w + g) + g, 52 + len(GRID) * (h + g + cap)), (14, 15, 17)); D = ImageDraw.Draw(im); D.text((g + 4, 12), 'Hushblade Barding (l3, for the rogue)', font=font(24), fill=(230, 226, 214))
    for r, row in enumerate(GRID):
        for c, (k, name) in enumerate(row):
            x, y, p = g + c * (w + g), 52 + r * (h + g + cap), f'{out}/shots/{k.replace(":", "_")}.jpg'
            if os.path.exists(p):
                q = Image.open(p).convert('RGB'); s = max(w / q.width, h / q.height); q = q.resize((round(q.width * s), round(q.height * s)), Image.LANCZOS); a, b = (q.width - w) // 2, (q.height - h) // 2; im.paste(q.crop((a, b, a + w, b + h)), (x, y))
            D.text((x + 6, y + h + 4), name, font=font(19), fill=(178, 175, 166))
    im.save(f'{out}/sheet.jpg', quality=88); print('SHEET', im.size)
