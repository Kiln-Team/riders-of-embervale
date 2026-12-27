# SPDX-License-Identifier: MIT
"""A painted coat: paintsheet.py FOLDER COAT OUT.jpg: side, front and back three quarters as on show-body.jpg, and the face large. FOLDER holds COAT-side.jpg, COAT-front34.jpg, COAT-back34.jpg, COAT-face.jpg; COAT-snow.jpg and COAT-dusk.jpg, where there are any, go under them."""
import os
import sys

from PIL import Image

folder, name, out = sys.argv[1:]
W, gap, dark = 2400, 10, (24, 25, 27)


def part(view, box, w):
    im = Image.open(f'{folder}/{name}-{view}.jpg').convert('RGB')
    im = im.crop(tuple(round(b * s) for b, s in zip(box, im.size * 2)))
    return im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)


top, face = part('side', (.03, .055, .98, .93), W), part('face', (0, 0, 1, 1), W)
a = part('front34', (.12, .10, .94, .97), (W - gap) // 2)
b = part('back34', (.10, .04, .96, .93), W - gap - a.width)
h = min(a.height, b.height)
more = [part(v, (0, .04, 1, 1), W) for v in ('snow', 'dusk') if os.path.exists(f'{folder}/{name}-{v}.jpg')]
y = top.height + h + face.height + 2 * gap
o = Image.new('RGB', (W, y + sum(p.height + gap for p in more)), dark)
o.paste(top, (0, 0)), o.paste(a.crop((0, a.height - h, a.width, a.height)), (0, top.height + gap)), o.paste(b.crop((0, 0, b.width, h)), (a.width + gap, top.height + gap)), o.paste(face, (0, top.height + h + 2 * gap))
for p in more:
    o.paste(p, (0, y + gap))
    y += p.height + gap
o.save(out, quality=92)
print(o.size)
