#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""torn.py [folder] : makes vfx/torn.png, what a storm tears off the ground, 16 pictures of 64 x 64. Four rows: a long blade of dry grass, a torn tuft, a leaf, a twig with a leaf on it; four pictures each as it turns over in the air
(from its face to its edge and to its back). The colours are in the picture."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[3] / 'vfx'
C, S = 64, 8; rng = np.random.default_rng(5); N = C * S
def curve(a, b, c, n=40): t = np.linspace(0, 1, n)[:, None]; return (1 - t) ** 2 * np.array(a) + 2 * t * (1 - t) * np.array(b) + t * t * np.array(c)
def blade(d, a, b, c, wide, dark, light, tip=0.1):
    p = curve(a, b, c); g = np.gradient(p, axis=0); n = np.stack([-g[:, 1], g[:, 0]], 1) / (np.linalg.norm(g, axis=1, keepdims=True) + 1e-6); w = wide * np.sin(np.pi * np.linspace(0.14, 1 - tip * .2, len(p))) ** .7
    w[-1] = 0; l, r = p + n * w[:, None], p - n * w[:, None]
    d.polygon([tuple(x) for x in l] + [tuple(x) for x in r[::-1]], fill=dark); d.polygon([tuple(x) for x in l] + [tuple(x) for x in p[::-1]], fill=light)
def piece(row, k):
    im = Image.new('RGBA', (N, N), (0, 0, 0, 0)); d = ImageDraw.Draw(im); q = (1, .72, .30, .78)[k]; back = k == 3; m = N / 2
    f = lambda x, y: (m + x * N * (q if row != 0 else .6 + .4 * q), m + y * N)
    if row == 0:
        bend = (.20, .10, -.06, -.17)[k]; blade(d, f(-.05, .43), f(bend, .02), f(-.08 + bend, -.44), N * .042 * (.45 + .55 * q), (126, 112, 58), (178, 160, 92))
    elif row == 1:
        for x, b, y, c in ((-.22, -.16, -.30, (150, 138, 74)), (-.02, .03, -.42, (172, 156, 88)), (.20, .16, -.26, (120, 118, 60)), (.33, .24, -.06, (160, 142, 80)), (-.36, -.2, -.05, (112, 106, 54))):
            blade(d, f(.0, .30), f(b * .3, .02), f(x, y), N * .034 * (.5 + .5 * q), tuple(int(v * .72) for v in c), c)
        d.ellipse([*f(-.07, .24), *f(.07, .38)], fill=(70, 54, 36))
    elif row == 2:
        dark, light = ((104, 66, 28), (150, 98, 42)) if not back else ((126, 92, 52), (160, 122, 74))
        side = curve((0, .40), (.36, .04), (.02, -.42)); other = curve((0, .40), (-.34, .10), (.02, -.42)); mid = curve((0, .40), (.05, 0), (.02, -.42))
        d.polygon([f(*p) for p in side] + [f(*p) for p in mid[::-1]], fill=dark); d.polygon([f(*p) for p in other] + [f(*p) for p in mid[::-1]], fill=light)
        d.line([f(*p) for p in mid], fill=(84, 54, 24), width=S); d.line([f(0, .40), f(-.03, .47)], fill=(84, 54, 24), width=S * 2)
    else:
        d.line([f(*p) for p in curve((-.34, .30), (.0, .10), (.30, -.36))], fill=(86, 66, 44), width=int(S * 2.2)); d.line([f(-.05, .10), f(-.20, -.18)], fill=(86, 66, 44), width=int(S * 1.5))
        for a, b, c in (((-.20, -.18), (-.34, -.28), (-.22, -.42)), ((.10, -.06), (.34, .04), (.38, .20))):
            blade(d, f(*a), f(*b), f(*c), N * .075 * (.4 + .6 * q), (92, 88, 40), (138, 126, 60))
    im = np.asarray(im, np.float32) / 255; a = im[..., 3:]; pre = np.concatenate([im[..., :3] * a, a], -1).reshape(C, S, C, S, 4).mean((1, 3)); return pre
sheet = np.zeros((C * 4, C * 4, 4), np.float32)
for r in range(4):
    for k in range(4): sheet[r * C:r * C + C, k * C:k * C + C] = piece(r, k)
al = sheet[..., 3:]; sheet[..., :3] = np.where(al > 1e-3, sheet[..., :3] / np.maximum(al, 1e-3), np.array([.55, .48, .27], np.float32))
sheet = (np.clip(sheet, 0, 1) * 255 + .5).astype(np.uint8); sheet[sheet[..., 3] == 0] = (140, 122, 68, 0)
Image.fromarray(sheet, 'RGBA').save(OUT / 'torn.png', optimize=True); print(OUT / 'torn.png')
