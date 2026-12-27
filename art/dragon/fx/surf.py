#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""surf.py [folder] : makes vfx/surf.png, a piece of the breaker of dust that runs out under her beats, in 8 pictures of 256 x 128 that begin again without a seam. Laid together out of the clouds of vfx/puff.png:
dense and dark at the ground, light and torn on top. Its left and right end thin out, so that pieces laid over one another make one line (shaders/gust.hlsl)."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image
HERE = Path(__file__).resolve().parents[3] / 'vfx'; OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE
W, H, FRAMES, BIG = 256, 128, 8, 3; TAU = 2 * np.pi; NX, NY = W * BIG, H * BIG
rng = np.random.default_rng(11)
puff = np.asarray(Image.open(HERE / 'puff.png').convert('LA')).astype(np.float32) / 255; puffs = [puff[r * 128:r * 128 + 128, c * 128:c * 128 + 128] for r in range(4) for c in range(4)]
def lay(on, p, x, y, wide, tall, light, thick, turn):            # one cloud: x, y in pictures, y from the ground up
    im = Image.fromarray((p * 255).astype(np.uint8), 'LA').rotate(turn, Image.BILINEAR).resize((max(int(wide * NY), 4), max(int(tall * NY), 4)), Image.BILINEAR); q = np.asarray(im).astype(np.float32) / 255
    x0, y0 = int(x * NX - q.shape[1] / 2), int((1 - y) * NY - q.shape[0] / 2); a, b, c, d = max(x0, 0), min(x0 + q.shape[1], NX), max(y0, 0), min(y0 + q.shape[0], NY)
    if a >= b or c >= d: return
    q = q[c - y0:d - y0, a - x0:b - x0]; al = np.clip(q[..., 1] * thick, 0, 1)[..., None]; high = 1 - np.arange(c, d) / NY; shade = light * (0.50 + 0.58 * np.clip(high / 0.7, 0, 1) ** .8)[:, None] * (0.55 + 0.55 * q[..., 0])
    on[c:d, a:b, 0:1] = on[c:d, a:b, 0:1] * (1 - al) + shade[..., None] * al; on[c:d, a:b, 1:2] = on[c:d, a:b, 1:2] * (1 - al) + al
def many(n, low, high, size, light, thick): return [(x, rng.uniform(low, high), rng.uniform(*size), rng.uniform(1.0, 1.5), rng.uniform(*light), rng.uniform(*thick), rng.random() * TAU, rng.integers(4, 16), rng.uniform(-60, 60)) for x in (np.arange(n) + rng.uniform(.1, .9, n)) / n]
# from the back to the front: torn tufts on top, the body, its dark foot
LAYERS = [(many(13, .50, .74, (.42, .62), (.92, 1.05), (.40, .75)), .05), (many(17, .28, .46, (.50, .70), (.84, 1.0), (.9, 1.3)), .06), (many(19, .08, .24, (.42, .58), (.74, .92), (.9, 1.3)), .035)]
yy, xx = np.mgrid[0:NY, 0:NX].astype(np.float32); sheet = np.zeros((H * 2, W * 4, 4), np.uint8); mid = (np.arange(NX) + .5) / NX * 2 - 1
for k in range(FRAMES):
    q = TAU * k / FRAMES; on = np.zeros((NY, NX, 2), np.float32)
    for clouds, swing in LAYERS:
        for x, y, s, flat, light, thick, p, n, turn in clouds: lay(on, puffs[int(round(n + 3 * np.sin(q + p))) % 16 if n < 13 else 12 + int(round(1.5 + 1.5 * np.sin(q + p)))], x + swing * .5 * np.cos(q + p), y + swing * np.sin(q + p), s * flat, s, light, thick, turn + 9 * np.sin(q + p))
    torn = .10 * np.sin(yy / 40 + 1.3) + .05 * np.sin(yy / 17 + 4); ends = np.clip((.96 - np.abs(mid)[None, :] + torn) / .5, 0, 1); ends = ends * ends * (3 - 2 * ends); foot = np.clip((NY - 1 - yy) / 26 + .1, 0, 1); top = np.clip(yy / 30 - .2, 0, 1)
    a = on[..., 1] * ends * foot * top; pre = np.stack([on[..., 0] * ends * foot * top, a], -1)
    im = np.stack([np.asarray(Image.fromarray(pre[..., c]).resize((W, H), Image.BOX)) for c in (0, 1)], -1); im[:1] = im[-1:] = 0; im[:, :2] = im[:, -2:] = 0
    l = np.where(im[..., 1] > 1e-3, im[..., 0] / np.maximum(im[..., 1], 1e-3), .8); cell = np.stack([l, l, l, im[..., 1]], -1); r, c = divmod(k, 4)
    sheet[r * H:r * H + H, c * W:c * W + W] = (np.clip(cell, 0, 1) * 255 + .5).astype(np.uint8)
im = Image.fromarray(sheet, 'RGBA').convert('LA'); im.save(OUT / 'surf.png', optimize=True); print(OUT / 'surf.png', im.size)
