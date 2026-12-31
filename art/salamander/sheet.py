# SPDX-License-Identifier: MIT
"""sheet.py <folder of film.sh> <out.jpg> <shot,...> [columns 6] [width 420] [every 1] [from 0]: its pictures on one sheet, row after row, with the shot and the second."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

folder, out, shots, *more = sys.argv[1:]
cols, wide, every, first = [int(x) for x in more] + [6, 420, 1, 0][len(more):]
cells = []
for s in shots.split(","):
    for p in sorted((Path(folder) / s).glob("side-*.jpg"))[first::every]:
        im = Image.open(p).convert("RGB")
        im = im.resize((wide, round(im.height * wide / im.width)), Image.LANCZOS)
        ImageDraw.Draw(im).text((5, 3), f"{s} {int(p.stem[5:]) / 60:.2f}", fill=(255, 255, 0))
        cells.append(im)
h = cells[0].height
W = Image.new("RGB", (wide * cols, h * -(-len(cells) // cols)))
for i, im in enumerate(cells):
    W.paste(im, (i % cols * wide, i // cols * h))
W.save(out, quality=88)
print(len(cells), W.size)
