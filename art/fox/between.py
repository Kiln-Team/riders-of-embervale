# SPDX-License-Identifier: MIT
"""The sheet "before, now, new": between.py BEFORE NOW NEW (folders in out/mounts/fox). Writes between.jpg (ours only, for the owner) and between-photos.jpg (with a photograph beside each row: stays on this PC)."""
import sys

from PIL import Image, ImageDraw, ImageFont

F = 'out/mounts/'
BG, INK, H = (24, 25, 27), (235, 235, 232), 760
PHOTO = {'head-front': ('redfront-1.jpg', (385, 30, 1035, 880)), 'head-three': ('in-head.jpg', (0, 0, 768, 860)), 'head-side': ('redfront-2.jpg', (0, 40, 764, 660))}
font = ImageFont.truetype('/usr/share/fonts/liberation/LiberationSans-Bold.ttf', 34)
fit = lambda im, h: im.resize((round(im.width * h / im.height), h), Image.LANCZOS)          # noqa: E731


def view(folder, name):
    im = fit(Image.open(f'{F}fox/{folder}/{name}.jpg').convert('RGB'), H)
    cut = round(im.width * (.02 if name == 'head-front' else .17))          # the empty ground at both sides
    left, right = {'head-front': (.10, .90), 'head-three': (.30, 1.0), 'head-side': (.22, .96)}[name]
    return im.crop((round(im.width * left), 0, round(im.width * right), H)) if cut else im


def sheet(photos, out):
    rows = []
    for name in ('head-front', 'head-three', 'head-side'):
        ims = [view(f, name) for f in sys.argv[1:4]]
        if photos:
            p, box = PHOTO[name]
            ph = fit(Image.open(f'{F}ref/photos/fox/{p}').convert('RGB').crop(box), H)
            ims.append(ph)
        rows.append(ims)
    wide = [max(r[i].width for r in rows) for i in range(len(rows[0]))]
    W = sum(wide) + 10 * (len(wide) - 1)
    o = Image.new('RGB', (W, 56 + len(rows) * (H + 10)), BG)
    d = ImageDraw.Draw(o)
    x = 0
    for i, w in enumerate(wide):
        d.text((x + 14, 8), ('before', 'now', 'new', 'photograph')[i], font=font, fill=INK)
        for j, r in enumerate(rows):
            o.paste(r[i], (x + (w - r[i].width) // 2, 56 + j * (H + 10)))
        x += w + 10
    o.save(F + 'fox/' + out, quality=91)
    print(out, o.size)


sheet(False, 'between.jpg')
sheet(True, 'between-photos.jpg')
