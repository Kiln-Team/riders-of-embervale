"""Small painting toolkit: periodic noise, cells, blurs, signed line art and the horn emblem. numpy and Pillow only."""
import os
import threading

import numpy as np
from PIL import Image, ImageDraw


FINAL = os.environ.get('FINAL') == '1'             # smallest files, slow; previews are written fast
JOBS = []


def write(im, path):
    """Save in the background; done() waits."""
    t = threading.Thread(target=lambda: im.save(path, optimize=True) if FINAL else im.save(path, compress_level=1)); t.start(); JOBS.append(t)


def done():
    for t in JOBS:
        t.join()


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def srgb(h):
    """'#rrggbb' -> linear rgb."""
    c = np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype('f4')


def to_srgb(c):
    c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def blur(A, s):
    """Periodic gaussian blur, sigma in px."""
    if s <= 0:
        return A
    fy = np.fft.fftfreq(A.shape[0])[:, None]; fx = np.fft.rfftfreq(A.shape[1])[None]
    return np.fft.irfft2(np.fft.rfft2(A) * np.exp(-2 * (np.pi * s) ** 2 * (fx * fx + fy * fy)), s=A.shape).astype('f4')


def grow(A, k):
    """Periodic bilinear enlargement by a whole factor."""
    if k == 1:
        return A
    P = np.pad(A, 2, mode='wrap'); n = Image.fromarray(P.astype('f4'), 'F').resize((P.shape[1] * k, P.shape[0] * k), Image.BICUBIC)
    return np.asarray(n, 'f4')[2 * k:-2 * k, 2 * k:-2 * k]


def noise(shape, size, seed, aniso=(1, 1)):
    """Smooth periodic noise with features of about `size` px, mean 0, deviation 1. Broad noise is made small and enlarged."""
    k = 1
    while size / (k * 2) >= 9 and k < 16 and shape[0] % (k * 2) == 0 and shape[1] % (k * 2) == 0 and min(aniso) >= 1:
        k *= 2
    shape = (shape[0] // k, shape[1] // k); size = size / k
    r = np.random.default_rng(seed).standard_normal(shape).astype('f4'); s = size / 3.2
    fy = np.fft.fftfreq(shape[0])[:, None] * aniso[0]; fx = np.fft.rfftfreq(shape[1])[None] * aniso[1]
    q = np.fft.irfft2(np.fft.rfft2(r) * np.exp(-2 * (np.pi * s) ** 2 * (fx * fx + fy * fy)), s=shape); q -= q.mean()
    return grow((q / q.std()).astype('f4'), k)


def fractal(shape, size, seed, octaves=4, gain=.55, aniso=(1, 1)):
    out = 0; a = 1; n = 0
    for k in range(octaves):
        out = out + a * noise(shape, max(1.2, size / 2 ** k), seed + 17 * k, aniso); n += a * a; a *= gain
    return out / np.sqrt(n)


def cells(shape, size, seed, jitter=.9):
    """Periodic cell noise: distance to the nearest and second nearest point, in cells, and the cell's random value."""
    H, W = shape; gy, gx = max(1, round(H / size)), max(1, round(W / size)); r = np.random.default_rng(seed)
    px, py, val = [r.random((gy, gx)).astype('f4') for _ in range(3)]
    y = (np.arange(H, dtype='f4') + .5) / H * gy; x = (np.arange(W, dtype='f4') + .5) / W * gx; Y, X = np.meshgrid(y, x, indexing='ij'); iy, ix = Y.astype(int), X.astype(int)
    f1 = np.full(shape, 9, 'f4'); f2 = np.full(shape, 9, 'f4'); v = np.zeros(shape, 'f4')
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cy, cx = (iy + dy) % gy, (ix + dx) % gx
            d = (iy + dy + .5 + (py[cy, cx] - .5) * jitter - Y) ** 2 + (ix + dx + .5 + (px[cy, cx] - .5) * jitter - X) ** 2
            m = d < f1; f2 = np.where(m, f1, np.minimum(f2, d)); v = np.where(m, val[cy, cx], v); f1 = np.where(m, d, f1)
    return np.sqrt(f1), np.sqrt(f2), v


def normal_png(H, density, path, extra=None, size=None):
    """Heights in metres at `density` px/m -> tangent normals (+Y up)."""
    gy = (np.roll(H, -1, 0) - np.roll(H, 1, 0)) * .5 * density; gx = (np.roll(H, -1, 1) - np.roll(H, 1, 1)) * .5 * density
    n = np.stack([-gx, gy, np.ones_like(H)], -1)
    if extra is not None:
        n[..., :2] += extra[..., :2] / np.maximum(extra[..., 2:], .2)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    im = Image.fromarray(((n * .5 + .5) * 255 + .5).astype('u1')); write(im if size is None else im.resize((size, size), Image.BOX), path)


def save_rgb(lin, path, size=None, colors=None):
    im = Image.fromarray((to_srgb(lin) * 255 + .5).astype('u1'))
    if size:
        im = im.resize((size, size), Image.BOX)
    write(im, path)


def save_orm(o, r, m, path, size=None):
    im = Image.fromarray((np.clip(np.stack([o, r, m], -1), 0, 1) * 255 + .5).astype('u1'))
    if size:
        im = im.resize((size, size), Image.BOX)
    write(im, path)


def up2(A, n):
    """Bilinear resize of a float map to n x n."""
    if A.shape[0] == n:
        return A.astype('f4')
    ch = [A] if A.ndim == 2 else [A[..., k] for k in range(A.shape[2])]
    q = [np.asarray(Image.fromarray(c.astype('f4'), 'F').resize((n, n), Image.BILINEAR)) for c in ch]
    return q[0] if A.ndim == 2 else np.stack(q, -1)


def _horn():
    """The War Horse's own badge: a curled war horn with three bands on a knotted cord. -> (body, bands, cord) masks, 512 px."""
    S = 1536; ims = [Image.new('L', (S, S), 0) for _ in range(3)]; d = [ImageDraw.Draw(i) for i in ims]
    t = np.linspace(0, 1, 90); a = np.radians(200 + 158 * t); c = np.array([.5, .47]); rad = .335 + .02 * t
    P = np.stack([c[0] + rad * np.cos(a), c[1] - rad * np.sin(a)], 1); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); N = np.stack([-T[:, 1], T[:, 0]], 1)
    w = .014 + .088 * t ** 1.35 + .030 * np.clip((t - .90) / .10, 0, 1) ** 2
    q = np.vstack([P + N * w[:, None], (P - N * w[:, None])[::-1]]) * S; d[0].polygon([tuple(x) for x in q], fill=255)
    e = P[-1]; ang = np.linspace(0, 2 * np.pi, 40); el = e + np.outer(np.cos(ang), N[-1]) * w[-1] + np.outer(np.sin(ang), T[-1]) * .034; d[1].polygon([tuple(x * S) for x in el], fill=255); el = e + np.outer(np.cos(ang), N[-1]) * w[-1] * .74 + np.outer(np.sin(ang), T[-1]) * .018; d[1].polygon([tuple(x * S) for x in el], fill=0); d[0].polygon([tuple(x * S) for x in el], fill=0)
    m = P[0]; d[0].ellipse([(m[0] - .024) * S, (m[1] - .024) * S, (m[0] + .024) * S, (m[1] + .024) * S], fill=255)
    for u, h in ((.16, .020), (.48, .026), (.78, .028)):
        i = int(u * 89); o = P[i]; k = w[i] * 1.14; b = [o + N[i] * k + T[i] * h, o - N[i] * k + T[i] * h, o - N[i] * k - T[i] * h, o + N[i] * k - T[i] * h]; d[1].polygon([tuple(x * S) for x in b], fill=255)
    A, B = P[int(.16 * 89)], P[int(.78 * 89)]
    top = np.array([.5, .16])
    for E, bend in ((A, -.05), (B, .05)):
        z = np.linspace(0, 1, 40)[:, None]; mid = (E + top) / 2 + np.array([bend, .05]); L = (1 - z) ** 2 * E + 2 * z * (1 - z) * mid + z ** 2 * top; d[2].line([tuple(x * S) for x in L], fill=255, width=int(.026 * S), joint='curve')
    for sx in (-1, 1):                                                            # the knot's two loops and tails
        z = np.linspace(0, 2 * np.pi, 50); L = np.stack([top[0] + sx * (.062 - .062 * np.cos(z)), top[1] - .030 * np.sin(z) - .020 * (1 - np.cos(z))], 1); d[2].line([tuple(x * S) for x in L], fill=255, width=int(.022 * S), joint='curve')
        L = np.array([top, top + [sx * .035, .06], top + [sx * .030, .13]]); d[2].line([tuple(x * S) for x in L], fill=255, width=int(.020 * S), joint='curve')
    d[2].ellipse([(top[0] - .026) * S, (top[1] - .026) * S, (top[0] + .026) * S, (top[1] + .026) * S], fill=255)
    return [np.asarray(i.resize((512, 512), Image.LANCZOS), 'f4') / 255 for i in ims]


HORN = _horn()


def stamp(mask, x, y):
    """Sample a square mask at x, y in 0..1 (y down); 0 outside."""
    n = mask.shape[0]; fx = np.clip(x * n - .5, 0, n - 1.001); fy = np.clip(y * n - .5, 0, n - 1.001); i, j = fy.astype(int), fx.astype(int); a, b = fy - i, fx - j
    v = mask[i, j] * (1 - a) * (1 - b) + mask[i + 1, j] * a * (1 - b) + mask[i, j + 1] * (1 - a) * b + mask[i + 1, j + 1] * a * b
    return np.where((x > 0) & (x < 1) & (y > 0) & (y < 1), v, 0).astype('f4')


def horn(x, y, cx, cy, size, flip=False):
    """(body, bands, cord) of a horn of `size` metres centred at cx, cy; y down."""
    u = (x - cx) / size * (-1 if flip else 1) + .5; v = (y - cy) / size + .5
    return [stamp(m, u, v) for m in HORN]


def line(d, w, soft):
    """1 on a line where the distance d is under w/2, soft edges."""
    return 1 - ss(w / 2 - soft / 2, w / 2 + soft / 2, np.abs(d))
