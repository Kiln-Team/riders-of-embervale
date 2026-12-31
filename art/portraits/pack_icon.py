"""The icon of a pack: Heights has the Gryphon over the Salamander on one plate, the sky above and embers below, in the frame of the main mod's icon.
python3 -I art/portraits/pack_icon.py GRYPHON.png SALAMANDER.png packs/heights/mod-icon.png
Both pictures are square with nothing behind the head: art/gryphon/portrait.py, and art/salamander/see.py with --clear (face)."""
import sys
import numpy as np
from PIL import Image, ImageFilter
N = 1024
gry, sal, out = sys.argv[1:4]
def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def rgb(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
P = dict(g=(.79, 222, 90), s=(.80, 92, 498), metal='#c98a3c', flip=False)      # share of the width, left upper corner of each head
def put(file, box, scale, x, y, flip=False):
    """The head cut to its own outline, `scale` of N wide, its left upper corner at x, y."""
    im = (Image.open(file) if isinstance(file, str) else file).convert('RGBA'); im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()) if box is None else im.crop(box)
    if flip: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    k = scale * N / im.width; im = im.convert('RGBa').resize((round(im.width * k), round(im.height * k)), Image.LANCZOS).convert('RGBA'); c = Image.new('RGBA', (N, N)); c.paste(im, (x, y)); return c
def head_only(file):
    """The Salamander's head without the toes under its jaw and the leg behind."""
    im = Image.open(file).convert('RGBA'); a = np.asarray(im).copy(); Y, X = np.mgrid[0:a.shape[0], 0:a.shape[1]]; jaw = np.interp(X, [0, 145, 270, 350, 420, 470, 560, 700, 768], [900, 900, 511, 516, 516.5, 512, 497, 487, 484])
    a[..., 3] = (a[..., 3] * np.clip(jaw - Y, 0, 1)).astype('u1'); return Image.fromarray(a)
yy, xx = np.mgrid[0:N, 0:N]; x = (xx + .5 - N / 2) / (N / 2); y = (yy + .5 - N / 2) / (N / 2); r = np.hypot(x, y); aa = 3 / N
R = .80; rim = R * .085; ri = R - rim
over = lambda A, B: A[..., :3] * A[..., 3:] + B * (1 - A[..., 3:])
arr = lambda im: np.asarray(im, float) / 255
G, S = put(gry, None, *P['g'][:1], *P['g'][1:]), put(head_only(sal), None, P['s'][0], P['s'][1], P['s'][2], P['flip'])
sky, deep, ember = rgb('#4f86b8'), rgb('#142a44'), rgb('#ff7a1e')
glow = np.exp(-(((x + .28) / .62) ** 2 + ((y + .38) / .55) ** 2)); bg = deep + (sky - deep) * glow[..., None]
hot = np.exp(-(((x + .1) / .75) ** 2 + ((y - .78) / .36) ** 2)); bg = bg * (1 - .75 * ss(.1, .8, y))[..., None] + ember * (.95 * hot)[..., None]
g, s = arr(G).copy(), arr(S).copy(); g[..., 3] *= ss(.42, .30, y)
warm = ss(.05, .75, y)[..., None]; g[..., :3] = g[..., :3] * (1 - .38 * warm) + g[..., :3] * ember * (.55 * warm)            # the embers from below on its neck
s[..., :3] = np.clip(s[..., :3] * 1.22, 0, 1)
pic = over(g, bg)
sh = np.asarray(S.getchannel('A').filter(ImageFilter.GaussianBlur(26)), float) / 255; sh = np.roll(np.roll(sh, -16, 0), -4, 1); pic = pic * (1 - .72 * sh)[..., None]
pic = over(s, pic)
pic = pic * (1 - .5 * ss(ri - .16 * R, ri, r))[..., None]
m0 = rgb(P['metal']); hi, lo = np.minimum(m0 * 1.12, 1), m0 ** 1.5 * .30; t = np.clip((r - ri) / rim, 0, 1); nx = np.cos(np.pi * t); n = np.sqrt(np.clip(1 - nx * nx, 0, 1)); d = np.maximum(r, 1e-6); lx = -(nx * x / d); ly = -(nx * y / d); lit = np.clip(.45 * n + .62 * (-lx * .55 - ly * .84), 0, 1)
m = lo + (hi - lo) * (lit ** .9)[..., None]; m = m + .5 * (np.clip(lit - .72, 0, 1) / .28)[..., None] ** 2 * (1 - m)
w = ss(ri - aa, ri + aa, r)[..., None]; o = pic * (1 - w) + m * w; al = ss(R + aa, R - aa, r)
f = g[..., 3] * ss(.05, -.1, y) * (1 - s[..., 3]); o = o * (1 - f[..., None]) + g[..., :3] * f[..., None]; al = np.maximum(al, f)       # ears and beak before the rim
f = s[..., 3] * (ss(.0, .1, x) if P['flip'] else ss(.0, -.1, x)); o = o * (1 - f[..., None]) + s[..., :3] * f[..., None]; al = np.maximum(al, f)                         # the Salamander's nose too
A = np.concatenate([o, al[..., None]], 2); A[..., :3] *= A[..., 3:]; Q = A.reshape(256, 4, 256, 4, 4).mean((1, 3)); Q[..., :3] /= np.maximum(Q[..., 3:], 1e-6)
q = Image.fromarray((np.clip(Q, 0, 1) * 255 + .5).astype('u1'), 'RGBA'); q.save(out, optimize=True); print(q.getchannel('A').point(lambda v: 255 if v > 4 else 0).getbbox())
