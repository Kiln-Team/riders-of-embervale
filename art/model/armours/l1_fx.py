"""The pictures of the Oathlight Barding's effects, light on black: python3 armours/l1_fx.py <mod folder>/vfx/legend-l1
corona.png 256        the glow round a sun: a soft disc with fine rays, long and short ones
print.png  256        a hoof's print in plain light, its toe up
dawn.png   512        a sun on the ground: twelve blades with a ridge, as in the breast, a ring round the core
blade.png  128 x 256  a blade of light for a hard stroke of the wings, its point up
glow.png   64         a soft round glow: many of them, close together, are the wake"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..')]
from PIL import Image
from paintlib import blur, srgb, ss, to_srgb

WHITE, HOT, GOLD = [srgb(c) for c in ('#fff6dc', '#ffe6a4', '#ffbe4c')]


def plane(w, h=None):
    h = h or w; Y, X = np.mgrid[0:h, 0:w].astype('f4'); return (X + .5) / w * 2 - 1, 1 - (Y + .5) / h * 2


def save(light, out, name, rim=True):
    """light: 0 to 1; the brighter, the whiter. Black at the picture's edge, or a square would show."""
    X, Y = plane(light.shape[1], light.shape[0]); L = np.clip(light, 0, 1) * (ss(.99, .86, np.hypot(X, Y)) if rim else 1.); c = GOLD + (HOT - GOLD) * ss(.10, .45, L)[..., None]; c = c + (WHITE - c) * ss(.45, .95, L)[..., None]; Image.fromarray((to_srgb(np.clip(c * L[..., None], 0, 1)) * 255 + .5).astype('u1')).save(f'{out}/{name}.png', optimize=True)


def corona(out):
    X, Y = plane(256); r, a = np.hypot(X, Y), np.arctan2(Y, X); L = .85 * np.exp(-(r / .13) ** 2) + .30 * np.exp(-(r / .34) ** 2)
    for n, ph, long, thin, much in ((12, 0., .92, .020, .55), (12, math.pi / 12, .62, .016, .38)):
        d = (a - ph + math.pi / n) % (2 * math.pi / n) - math.pi / n; L += much * np.clip(1 - r / long, 0, 1) ** 1.6 * np.exp(-np.abs(r * np.sin(d)) / (thin * np.clip(1.15 - r / long, .08, 1)))
    save(L, out, 'corona')


def print_(out):
    X, Y = plane(256); x, y = X / .52, (Y + .02) / .60; hoof = 1 - np.sqrt(x * x + np.where(y > 0, y, y * 1.05) ** 2); d = hoof; wall = np.exp(-((d - .10) / .075) ** 2) * ss(-.92, -.70, y + .25 * np.abs(x)); sole = ss(0, .30, d) * .34; frog = np.exp(-(np.maximum(np.abs(x) - .16 * np.clip(-y + .15, 0, 1), 0) / .05) ** 2) * ss(.12, -.05, y) * ss(-.85, -.65, y) * .45; L = np.maximum(wall * .95, np.maximum(sole, frog)) * (d > -.35); save(blur(L, 1.6) + .55 * blur(L, 14), out, 'print')


def dawn(out):
    X, Y = plane(512); r, a = np.hypot(X, Y), np.arctan2(Y, X); L = .95 * ss(.115, .095, r) + .55 * np.exp(-((r - .165) / .012) ** 2) + .22 * np.exp(-(r / .40) ** 2)
    for n, ph, r0, r1, wide, much in ((6, math.pi / 6, .20, .95, .078, .80), (6, 0., .20, .74, .064, .62)):
        d = (a - ph + math.pi / n) % (2 * math.pi / n) - math.pi / n; x, y = np.abs(r * np.sin(d)), r * np.cos(d); t = np.clip((y - r0) / (r1 - r0), 0, 1); w = wide * np.interp(t, [0, .30, 1], [.55, 1, 0]); on = ss(-.004, .004, w - x) * (y > r0) * (y < r1); L = np.maximum(L, on * much * (1 - .55 * t) * (.42 + .58 * np.clip(1 - x / np.maximum(w, 1e-4), 0, 1) ** 1.6)); L += on * .35 * np.exp(-(x / .0045) ** 2) * (1 - t)
    save(blur(L, .9) + .35 * blur(L, 10), out, 'dawn')


def blade(out):
    X, Y = plane(128, 256); t = (Y + .94) / 1.88; w = .62 * np.interp(t, [0, .10, .34, 1], [0, .55, 1, 0]); q = np.clip(1 - np.abs(X) / np.maximum(w, 1e-3), 0, 1) * (w > .004) * (t > 0) * (t < 1); L = q ** 1.2 * .55 + np.exp(-(X / .07) ** 2) * (q > 0) * .75 * ss(1.02, .80, t); save(blur(L, 1.0) + .30 * blur(L, 5), out, 'blade', rim=False)


def glow(out):
    X, Y = plane(64); r = np.hypot(X, Y); save(.62 * np.clip(1 - r * r, 0, 1) ** 1.7, out, 'glow')


if __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True); [f_(sys.argv[1]) for f_ in (corona, print_, dawn, blade, glow)]
