# SPDX-License-Identifier: MIT
"""The sheets of the whole fox: bodysheet.py FOLDER [FOLDER ...] (in out/mounts/fox; the first that has a view gives it). Writes body.jpg (ours only, for the owner) and body-photos.jpg (photographs and our horse beside it: stays on this PC)."""
import os
import sys

from PIL import Image

F = 'out/mounts/'
BG, W, GAP = (24, 25, 27), 2400, 10
PHOTO = {'p-side': 'in-side.jpg', 'p-legs': 'in-legs.jpg', 'p-paws': 'in-paws.jpg'}


def picture(name):
    n, *cut = name.split('@')
    im = Image.open(f'{F}ref/photos/fox/{PHOTO[n]}' if n in PHOTO else next(p for p in (f'{F}fox/{d}/{n}.jpg' for d in sys.argv[1:]) if os.path.exists(p))).convert('RGB')
    if cut:          # name@left,top,right,bottom as shares of the picture
        a = [float(v) for v in cut[0].split(',')]
        im = im.crop((round(a[0] * im.width), round(a[1] * im.height), round(a[2] * im.width), round(a[3] * im.height)))
    return im


def sheet(rows, out):
    bands = []
    for row in rows:
        ims = [picture(n) for n in row]
        h = (W - GAP * (len(ims) - 1)) / sum(i.width / i.height for i in ims)
        band = Image.new('RGB', (W, round(h)), BG)
        x = 0
        for i in ims:
            w = round(i.width / i.height * h)
            band.paste(i.resize((w, round(h)), Image.LANCZOS), (x, 0))
            x += w + GAP
        bands.append(band)
    o = Image.new('RGB', (W, sum(b.height for b in bands) + GAP * (len(bands) - 1)), BG)
    y = 0
    for b in bands:
        o.paste(b, (0, y))
        y += b.height + GAP
    o.save(F + 'fox/' + out, quality=91)
    print(out, o.size)


SIDE, FRONT, BACK, RIDDEN = 'side@.04,.07,.97,.93', 'front34@.12,.10,.92,.96', 'back34@.10,.05,.96,.93', 'ridden@.05,.02,.95,.96'
sheet([[SIDE], [FRONT, BACK], [RIDDEN], ['paw', 'tail']], 'body.jpg')
sheet([[SIDE, 'p-side'], [FRONT, BACK, RIDDEN], ['beside@0,0,1,.88'], ['legs', 'p-legs'], ['paw', 'pawtop', 'p-paws@0,.55,1,1'], ['hock', 'tail', 'p-side@.62,.18,1,.72']], 'body-photos.jpg')
