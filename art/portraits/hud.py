"""The portraits for the HUD panel: python3 hud.py <mod folder>
Takes the head out of its brass rim (icons/portraits/<key>.png) and sets it in a thin light ring on a dark one, like the game's own
circles for food and effects. Writes icons/hud/<key>.png (128 px) and <key>-small.png (64 px): Kiln draws a picture from one size only, and
one much too large flickers."""
import os
import sys

import numpy as np
from PIL import Image

ROOT = sys.argv[1]; N = 1536
RIM = .885        # the picture inside the brass rim, as a share of the portrait's radius
DARK, LINE, PICTURE = .995, .895, .862  # outer edges: the dark ring, the light line, the head


def edge(r, at):
    return np.clip((at - r) * N / 2 / 4 + .5, 0, 1)[..., None]


y, x = np.mgrid[0:N, 0:N]; x = (x + .5 - N / 2) / (N / 2); y = (y + .5 - N / 2) / (N / 2); r = np.hypot(x, y)
os.makedirs(os.path.join(ROOT, 'icons', 'hud'), exist_ok=True)
for name in sorted(os.listdir(os.path.join(ROOT, 'icons', 'portraits'))):
    src = Image.open(os.path.join(ROOT, 'icons', 'portraits', name)).convert('RGB'); S = src.width
    cut = S * (1 - RIM) / 2; k = round(N * PICTURE)
    head = np.zeros((N, N, 3)); at = (N - k) // 2
    head[at:at + k, at:at + k] = np.asarray(src.resize((k, k), Image.LANCZOS, box=(cut, cut, S - cut, S - cut)), float) / 255
    head = np.clip(head * 1.12 + .015, 0, 1) * (1 - .45 * np.clip((r - .62) / (PICTURE - .62), 0, 1) ** 2)[..., None]  # small, it has to be brighter
    # premultiplied, from the outside in
    a = .62 * edge(r, DARK); c = np.array([.105, .10, .082]) * a
    for colour, cover in ((np.array([.83, .82, .75]), .86 * edge(r, LINE)), (np.array([.10, .095, .08]), edge(r, PICTURE + .012)), (head, edge(r, PICTURE))):
        c = colour * cover + c * (1 - cover); a = cover + a * (1 - cover)
    whole = np.concatenate([c, a], 2)
    for size, mark in ((128, ''), (64, '-small')):
        s = whole.reshape(size, N // size, size, N // size, 4).mean((1, 3)); s[..., :3] /= np.maximum(s[..., 3:], 1e-6)
        Image.fromarray((np.clip(s, 0, 1) * 255 + .5).astype('u1'), 'RGBA').save(os.path.join(ROOT, 'icons', 'hud', name.replace('.png', mark + '.png')), optimize=True)
