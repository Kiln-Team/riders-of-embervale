#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""cracks.py : makes vfx/cracks.png, torn ground from above: four stars of cracks in one picture, white, with alpha. Drawn dark they are open earth, drawn as light the glow in it (dragon-cracks, dragon-steps-rage)."""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageChops

CELL, FINE = 256, 4                         # one star; drawn so many times as large
SIZE = CELL * FINE


def tears(draw, rnd, x, y, way, left, wide, depth):
    """One crack: short straight pieces that turn, thinner and thinner, with others that branch off."""
    whole = left
    while left > 0 and wide > 0.5:
        step = rnd.uniform(9, 26) * FINE
        way += rnd.gauss(0, 0.5)
        nx, ny = x + math.cos(way) * step, y + math.sin(way) * step
        end = max(wide * (1 - step / max(whole, step) * 1.05), 0.4)
        side = way + math.pi / 2
        dx, dy = math.cos(side), math.sin(side)
        draw.polygon([(x + dx * wide, y + dy * wide), (nx + dx * end, ny + dy * end), (nx - dx * end, ny - dy * end), (x - dx * wide, y - dy * wide)], fill=255)
        draw.ellipse((nx - end, ny - end, nx + end, ny + end), fill=255)
        x, y, wide, left = nx, ny, end, left - step
        if depth and rnd.random() < 0.55:
            tears(draw, rnd, x, y, way + rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.1), left * rnd.uniform(0.35, 0.7), wide * 0.62, depth - 1)


def star(seed):
    rnd = random.Random(seed)
    im = Image.new("L", (SIZE, SIZE), 0)
    draw = ImageDraw.Draw(im)
    arms = rnd.choice((5, 6, 7))
    turn = rnd.random() * 6.28
    for i in range(arms):
        tears(draw, rnd, SIZE / 2, SIZE / 2, turn + (i + rnd.uniform(-0.25, 0.25)) * 2 * math.pi / arms, SIZE * rnd.uniform(0.36, 0.52), rnd.uniform(3.6, 6) * FINE, 1)
    # And round the middle, from arm to arm: the ground breaks into plates.
    for far in (0.17, 0.31):
        way = rnd.random() * 6.28
        for _ in range(arms - 1):
            x, y = SIZE / 2 + math.cos(way) * SIZE * far, SIZE / 2 + math.sin(way) * SIZE * far
            tears(draw, rnd, x, y, way + math.pi / 2 + 0.25, SIZE * far * rnd.uniform(0.6, 1.1), rnd.uniform(1.6, 3) * FINE, 0)
            way += rnd.uniform(0.7, 1.5)
    core = im.resize((CELL, CELL), Image.LANCZOS)
    # A soft edge round it: disturbed earth, or the light on the sides.
    soft = core.filter(ImageFilter.GaussianBlur(7)).point(lambda v: min(int(v * 0.6), 50))
    both = ImageChops.lighter(core, soft)
    # Nothing at the edge of a picture: the next one must not shine through.
    edge = Image.new("L", (CELL, CELL), 0)
    ImageDraw.Draw(edge).ellipse((6, 6, CELL - 7, CELL - 7), fill=255)
    return ImageChops.multiply(both, edge.filter(ImageFilter.GaussianBlur(5)))


sheet = Image.new("L", (CELL * 2, CELL * 2), 0)
for k, seed in enumerate((11, 23, 5, 42)):
    sheet.paste(star(seed), (k % 2 * CELL, k // 2 * CELL))
to = Path(__file__).resolve().parents[3] / "vfx" / "cracks.png"
Image.merge("LA", (Image.new("L", sheet.size, 255), sheet)).save(to, optimize=True)
print(to.name, sheet.size, to.stat().st_size)
