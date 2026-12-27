# SPDX-License-Identifier: MIT
"""How far the light version's outline is from the full one's: outlinecheck.py FOLDER [VIEW ...] (in out/mounts/fox; there mask-full-VIEW.png and mask-light-VIEW.png from draw.py). Writes outline.jpg into FOLDER:
grey both, blue only the full version, red only the light one. Per cent of the full version's area, for the whole animal and for windows of it (in metres of animal space, side view only)."""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

folder, *views = sys.argv[1:]
D = folder if os.path.isdir(folder) else f'out/mounts/fox/{folder}'
font = ImageFont.truetype('/usr/share/fonts/liberation/LiberationSans-Bold.ttf', 30)
rows = []
for v in views or ['side', 'front34']:
    a, b = (np.asarray(Image.open(f'{D}/mask-{k}-{v}.png'))[..., 3] / 255. for k in ('full', 'light'))
    H, W = a.shape
    wins = {'whole': (0, 0, 1, 1)}
    if v == 'side':          # the picture is 6 m wide, its middle z -.38, y 1.27
        wins.update({'ruff, breast and neck': (.22, .10, .385, .70), 'back and belly': (.385, .10, .60, .66), 'tail': (.64, .10, 1, .90)})
    if v == 'front34':
        wins.update({'ruff, breast and neck': (.22, .20, .60, .66)})
    say = []
    for k, (x0, y0, x1, y1) in wins.items():
        s = np.s_[int(y0 * H):int(y1 * H), int(x0 * W):int(x1 * W)]
        p, q = a[s], b[s]
        say.append(f'{k}: area {100 * (q.sum() / p.sum() - 1):+.1f} %, missing {100 * np.maximum(p - q, 0).sum() / p.sum():.1f} %, too much {100 * np.maximum(q - p, 0).sum() / p.sum():.1f} %')
    print(v, *say, sep='\n   ')
    both = np.minimum(a, b)
    pic = 1 - both[..., None] * .42 - np.maximum(a - b, 0)[..., None] * (.85, .55, .05) - np.maximum(b - a, 0)[..., None] * (.05, .75, .80)
    im = Image.fromarray((pic.clip(0, 1) * 255).astype('u1'))
    d = ImageDraw.Draw(im)
    for i, t in enumerate(say):
        d.text((14, 10 + 36 * i), t, font=font, fill=(20, 20, 20))
    rows.append(im.resize((1500, round(H * 1500 / W)), Image.LANCZOS))
o = Image.new('RGB', (1500, sum(r.height for r in rows)))
y = 0
for r in rows:
    o.paste(r, (0, y))
    y += r.height
o.save(f'{D}/outline.jpg', quality=91)
