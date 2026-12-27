#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""blaze.py : makes vfx/blaze.png out of vfx/wisp.png. A tuft of fire in 16 pictures that begins again without a seam: four tongues, each at another moment of its life, so that one of them always stands high.
For fire that burns on in one place (dragon-trail, dragon-trench, dragon-flames); a single tongue of wisp.png is gone after half of its pictures."""
from pathlib import Path
import numpy as np
from PIL import Image
vfx = Path(__file__).resolve().parents[3] / 'vfx'; CELL, EDGE = 128, 5
wisp = Image.open(vfx / 'wisp.png').convert('RGBA'); assert wisp.size == (CELL * 4, CELL * 4)
cells = [wisp.crop((c % 4 * CELL, c // 4 * CELL, c % 4 * CELL + CELL, c // 4 * CELL + CELL)) for c in range(16)]
# across from the middle, how high, how wide, first picture, mirrored
TONGUES = ((-27, 0.72, 0.95, 4, False), (24, 0.80, 1.0, 12, True), (-5, 1.0, 1.25, 0, False), (8, 0.62, 1.3, 8, True))
# Its foot: no straight line, or a flame looks like cut paper to whoever stands before it. Each tongue ends at a height of its own, round and torn, and what is torn moves from picture to picture and is back at the first after the last.
FEET = (5, 6, 1, 4)
def foot(k, i, h):                                       # how much of a tongue there is, row by row, over a strip CELL wide round its middle
    x = np.arange(CELL) - CELL / 2; up = np.arange(h)[::-1, None] + 0.5; turn = 2 * np.pi * k / 16; r = np.random.default_rng(40 + i); torn = np.zeros((h, CELL))
    for wide, tall, much in ((47, 60, 3.4), (29, 34, 3.0), (17, 21, 2.2), (11, 13, 1.2)):
        torn += much * np.sin(2 * np.pi * (x / wide + up / tall * r.choice([-1, 1])) + 6.28 * r.random() + turn * r.choice([-1, 1]))
    q = np.clip((up - FEET[i] - torn - 12 * np.clip(np.abs(x) / 36, 0, 1.5) ** 2) / 19 + 0.12, 0, 1)       # round: the middle reaches down farthest
    return (q * q * (3 - 2 * q))[..., None]
sheet = np.zeros((CELL * 4, CELL * 4, 4), np.float32)
for k in range(16):
    out = np.zeros((CELL, CELL, 4), np.float32)          # colour times alpha, alpha
    for i, (x, high, wide, first, turned) in enumerate(TONGUES):
        at = (k + first) % 16
        # The end of a tongue is the beginning of the next: what is thin is lower as well.
        full = (0.35, 0.8, 0.95, 1, 1, 1, 1, 0.97, 0.93, 0.85, 0.75, 0.65, 0.5, 0.4, 0.3, 0.3)[at]
        w, h = max(2, round(CELL * wide * (0.6 + 0.4 * full))), max(2, round((CELL - 2 * EDGE) * high * full)); m = cells[at].resize((w, h), Image.LANCZOS)
        m = np.asarray(m.transpose(Image.FLIP_LEFT_RIGHT) if turned else m, np.float32) / 255; left, top = CELL // 2 + x - w // 2, CELL - EDGE - h
        a, b = max(0, left), min(CELL, left + w); part = m[:, a - left:b - left]; ends = foot(k, i, h)[:, np.clip(np.arange(a, b) - x, 0, CELL - 1)]; alpha = part[..., 3:] * ends; under = out[top:top + h, a:b]
        part = part[..., :3] * (1 - (1 - ends) * np.array([0, .36, .75], np.float32))          # and redder where it thins out
        under[..., :3] = part[..., :3] * alpha + under[..., :3] * (1 - alpha); under[..., 3:] = alpha + under[..., 3:] * (1 - alpha)
    # Nothing at the edge of a picture: the next one must not shine through.
    ramp = np.clip(np.minimum(np.arange(CELL), np.arange(CELL)[::-1]) / EDGE - 0.4, 0, 1); out *= np.minimum.outer(ramp, ramp)[..., None]
    out[..., :3] = np.where(out[..., 3:] > 1e-4, out[..., :3] / np.maximum(out[..., 3:], 1e-4), np.array([1, .72, .38], np.float32))
    sheet[k // 4 * CELL:k // 4 * CELL + CELL, k % 4 * CELL:k % 4 * CELL + CELL] = out
sheet = (np.clip(sheet, 0, 1) * 255 + .5).astype(np.uint8)
# What is empty has an even colour: BC7 keeps one last bit for colour and alpha together, so under 255 an alpha of 0 becomes 1, and at night a square glowed round each flame.
sheet[sheet[..., 3] == 0] = (254, 184, 96, 0)
Image.fromarray(sheet, 'RGBA').save(vfx / 'blaze.png', optimize=True); print('vfx/blaze.png', CELL * 4)
