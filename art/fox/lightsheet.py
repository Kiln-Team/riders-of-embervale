# SPDX-License-Identifier: MIT
"""The sheet "all strands, as the game could draw it" of the whole fox: lightsheet.py "LABEL RIGHT" FULL_FOLDER [FOLDER ...] LIGHT_FOLDER (in out/mounts/fox). Writes light.jpg. COAT=red: the pictures of that coat (red-VIEW, light-red-VIEW), OUT=another name for the sheet."""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

F = 'out/mounts/fox/'
font = ImageFont.truetype('/usr/share/fonts/liberation/LiberationSans-Bold.ttf', 32)
label, *full, light = sys.argv[1:]
coat = os.environ.get('COAT', '') and os.environ['COAT'] + '-'
W, rows = 1200, []
for n, box in (('side', (.04, .07, .97, .93)), ('front34', (.12, .10, .92, .96)), ('back34', (.10, .05, .96, .93)), ('headthree', (.22, .10, 1., 1.)), ('headside', (.22, .10, 1., 1.)), ('far', (0, 0, 1, 1))):
    pair = []
    for p in (next(p for p in (f'{F}{d}/{coat}{n}.jpg' for d in full) if os.path.exists(p)), f'{F}{light}/light-{coat}{n}.jpg'):
        im = Image.open(p).convert('RGB')
        im = im.crop(tuple(round(b * s) for b, s in zip(box, im.size * 2)))
        pair.append(im.resize((W, round(im.height * W / im.width)), Image.LANCZOS))
    rows.append(pair)
o = Image.new('RGB', (2 * W + 10, 56 + sum(r[0].height + 10 for r in rows)), (24, 25, 27))
d, y = ImageDraw.Draw(o), 56
d.text((14, 9), 'every hair', font=font, fill=(235, 235, 232))
d.text((W + 24, 9), label, font=font, fill=(235, 235, 232))
for r in rows:
    o.paste(r[0], (0, y)), o.paste(r[1], (W + 10, y))
    y += r[0].height + 10
o.save(F + os.environ.get('OUT', 'light.jpg'), quality=91)
print(o.size)
