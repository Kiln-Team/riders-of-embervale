"""Cut and frame the renders of make_portraits.py: python3 frame.py <dir with *.big.png> <mod folder>
Writes art/portraits/<key>.png (256 px, round) and mod-icon.png (256 px, inside the middle 214 px as Kiln's icon rules ask)."""
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)); sys.dont_write_bytecode = True; sys.path.insert(0, os.path.join(HERE, '..', 'model'))
import liveries

SRC, ROOT = sys.argv[1:3]; N = 1024


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def plate(src, cloth, metal, radius, breakout):
    """The head before a cloth-coloured disc with a rolled metal rim. `breakout`: ears and nose may cross the rim."""
    y, x = np.mgrid[0:N, 0:N]; x = (x + .5 - N / 2) / (N / 2); y = (y + .5 - N / 2) / (N / 2); r = np.hypot(x, y); aa = 3 / N; rim = radius * .085; ri = radius - rim
    im = np.asarray(Image.open(src).convert('RGBA').resize((N, N), Image.LANCZOS), float) / 255
    if radius < 1:
        k = round(N * radius * 1.40); q = Image.open(src).convert('RGBA').resize((k, k), Image.LANCZOS); c = Image.new('RGBA', (N, N)); c.paste(q, ((N - k) // 2 + round(.02 * N), (N - k) // 2 + round(.012 * N))); im = np.asarray(c, float) / 255
    c = rgb(cloth); glow = np.exp(-(((x + .25 * radius) / (.75 * radius)) ** 2 + ((y + .30 * radius) / (.75 * radius)) ** 2)); bg = c * (.16 + .62 * glow)[..., None]
    out = bg * (1 - im[..., 3:]) + im[..., :3] * im[..., 3:]; out = out * (1 - .55 * ss(ri - .16 * radius, ri, r))[..., None]                             # the rim's shadow
    hi, lo = np.minimum(rgb(metal) * 1.12, 1), rgb(metal) ** 1.5 * .30; t = np.clip((r - ri) / rim, 0, 1); nx = np.cos(np.pi * t); n = np.sqrt(np.clip(1 - nx * nx, 0, 1)); d = np.maximum(r, 1e-6); lx = -(nx * x / d); ly = -(nx * y / d); lit = np.clip(.45 * n + .62 * (-lx * .55 - ly * .84), 0, 1); m = lo + (hi - lo) * (lit ** .9)[..., None]; m = m + .5 * (np.clip(lit - .72, 0, 1) / .28)[..., None] ** 2 * (1 - m)
    w = ss(ri - aa, ri + aa, r)[..., None]; out = out * (1 - w) + m * w; al = ss(radius + aa, radius - aa, r)
    if breakout:                                                                                # the head in front of the rim, its lower part stays behind
        f = im[..., 3] * ss(.12, .02, y) * ss(.42, .34, x); out = out * (1 - f[..., None]) + im[..., :3] * f[..., None]; al = np.maximum(al, f)
    A = np.concatenate([out, al[..., None]], 2); A[..., :3] *= A[..., 3:]; S = A.reshape(256, N // 256, 256, N // 256, 4).mean((1, 3)); S[..., :3] /= np.maximum(S[..., 3:], 1e-6); return Image.fromarray((np.clip(S, 0, 1) * 255 + .5).astype('u1'), 'RGBA')


for k, v in liveries.LIVERIES.items():
    for name in (k, f'{k}-bare'):                                                                # in armour, and in saddle and bridle alone
        f = os.path.join(SRC, f'{name}.big.png')
        if os.path.exists(f):
            plate(f, v['cloth']['field'], v['brass'], .985, False).save(os.path.join(HERE, f'{name}.png'), optimize=True)
f = os.path.join(SRC, 'mod.big.png')
if os.path.exists(f):
    plate(f, liveries.LIVERIES['bay']['cloth']['field'], liveries.LIVERIES['bay']['brass'], .80, True).save(os.path.join(ROOT, 'mod-icon.png'), optimize=True)
