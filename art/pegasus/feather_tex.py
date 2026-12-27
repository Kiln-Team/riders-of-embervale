# SPDX-License-Identifier: MIT
"""Paints the feathers: python3 feather_tex.py <out dir> [livery,...]. One relief and one outline for all (feather_normal, feather_orm), one colour sheet per livery (feather_<livery>, alpha = the cut edge)."""
import os
import sys

import numpy as np
from PIL import Image

import quill
from coats import LIVERIES

N = quill.PX
ss = quill.ss


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(a):
    a = np.clip(a, 0, 1); return np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)


def wave(x, step, seed):
    """Smooth random values along x, one new value every `step`."""
    r = np.random.default_rng(seed).random(4096).astype('f4'); q = x / step + 700; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); return r[i & 4095] * (1 - f) + r[(i + 1) & 4095] * f


def cloud(h, w, cell, seed):
    r = np.random.default_rng(seed).random((int(h / cell) + 3, int(w / cell) + 3)).astype('f4'); return np.asarray(Image.fromarray(r, 'F').resize((int(w * r.shape[1] / (w / cell + 2)) + 1, int(h * r.shape[0] / (h / cell + 2)) + 1), Image.BICUBIC))[:h, :w]


def feather(kind, v, w, h):
    """One feather in its cell -> dict of maps: alpha, height (m), and what the colours need."""
    L, W = quill.CELLS[kind][1:]; sd = {k: i for i, k in enumerate(quill.CELLS)}[kind] * 100 + v * 10; q = quill.FORM[kind]; s = np.clip((np.arange(h, dtype='f4') + .5 - 2) / (h - 6), 0, 1.02)[:, None]; t = quill.shaft(kind) - (np.arange(w, dtype='f4') + .5)[None] / w; a, b = quill.outline(kind, np.clip(s[:, 0], 0, 1)); a[s[:, 0] >= 1] = 0; b[s[:, 0] >= 1] = 0; a, b = a[:, None], b[:, None]
    x = t * W; y = s * L; lead = t > 0; ax = np.abs(x); e = np.where(lead, a, b) * W; big = kind in ('PO', 'PI', 'S', 'T', 'A')
    # barbs leave the shaft at a slant and bend towards the tip; everything on the vane follows them
    k = 1.15 if big else .95; c = y - k * ax * (1.12 - .35 * ax / (W * .7)) - .10 * W * (ax / W) ** 2 + np.where(lead, 0, .013); side = np.where(lead, 0, 50.)
    fine = wave(c + side, .0026, sd + 1) - .5; mid = wave(c + side, .0085, sd + 2) - .5; wide = wave(c + side, .035, sd + 3) - .5; r = ax / np.maximum(e, 1e-5)
    e2 = e * (1 + .012 * fine + .030 * mid + .035 * wide) + .0008; alpha = ss(.0, -.0011, ax - e2) * (e > 0)
    # splits: here and there the barbs part from the edge inwards
    rnd = np.random.default_rng(sd + 5); split = np.zeros((h, w), 'f4'); n = dict(PO=8, PI=6, S=4, T=4, G=3, A=2, M=2, L=1, C=2)[kind]
    for j in range(n):
        c0 = rnd.uniform(.22, .90) * L; ld = rnd.random() < .25; r0 = rnd.uniform(.35, .75); g = rnd.uniform(.0025, .0065) * (1.6 if big else .8); d = np.abs(c + .004 * np.sin(ax * 90) - c0); m = (lead == ld) & (r > r0); split = np.maximum(split, m * ss(1., .55, d / np.maximum(g * np.maximum((r - r0) / (1 - r0), 0) ** .8, 1e-5)))
    alpha = alpha * (1 - split)
    # soft down at the root of the vane: loose barbs
    dn = ss(q['bare'] + .16, q['bare'] + .02, s) * (s > q['bare'] * .5); loose = ss(.30, .52, wave(c * 1.4 + side, .0042, sd + 7) + .55 * (1 - r)); alpha = np.where(dn > .02, alpha * (1 - dn * (1 - loose) * ss(.2, .6, r)), alpha)
    sw = (.0046 if big else .0022) * (1 - .80 * np.clip(s, 0, 1)) * (L / 1.5 if big else 1) ** .5 + .0007; quill_ = ss(sw * 1.15, sw * .80, ax) * (s < .985); alpha = np.maximum(alpha, quill_ * (s > .004)); groove = np.exp(-((ax - sw * 1.5) / (sw * .8)) ** 2)
    H = .00016 * fine * 2 + .00022 * mid * 2 + .0005 * wide - .0035 * (ax / W) ** 1.5 * (2.2 if big else 3) + quill_ * (.0020 if big else .0009) * np.sqrt(np.maximum(1 - (ax / np.maximum(sw * 1.2, 1e-5)) ** 2, 0)) - split * .001
    return dict(alpha=alpha, H=H, s=np.broadcast_to(s, (h, w)), r=r, lead=lead, fine=fine, mid=mid, wide=wide, quill=quill_, groove=groove, dn=np.broadcast_to(dn, (h, w)) if dn.shape != (h, w) else dn, ax=ax, e=e, cl=cloud(h, w, 60, sd + 8) - .5, big=big)


def colour(f, C, kind, v):
    c3 = lambda k: lin(C[k])[None, None]; mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]; s, r = f['s'], f['r']; tr = ~f['lead']
    c = np.broadcast_to(c3('base'), f['H'].shape + (3,)).copy(); c = mix(c, c3('vane'), .75 * tr * ss(.10, .8, r) + .15)                      # the covered half lies in the shade
    g = dict(PO=(.34, .90, 1.0), PI=(.48, .98, .92), S=(.52, 1.02, .74), T=(.60, 1.06, .55), G=(.45, 1.03, .62), A=(.50, 1.02, .75), M=(.38, 1.06, .52), L=(.34, 1.10, .40), C=(.38, 1.08, .42))[kind]
    e = .10 * (f['wide'] * 1.4 + f['mid'] * .6) + .08 * f['cl']; t = ss(g[0], g[1], s + e + .06 * tr) * g[2]; c = mix(c, c3('tip'), t)
    if f['big']:                                                  # a soft grey cloud before the tip, never a hard bar
        c = mix(c, c3('mark'), .35 * np.exp(-((s + e * 1.6 - g[0] - .02) / .07) ** 2) * ss(.1, .7, r))
    rim = f['e'] - f['ax']; c = mix(c, c3('edge'), (.80 * ss(.0048, .0012, rim) + .45 * ss(.013 if f['big'] else .009, .002, rim)) * (1 - .30 * t) * (s > .2)); c = mix(c, c3('down'), f['dn'] * .8)
    c = c * (1 + .13 * f['fine'] * 2 * .5 + .16 * f['mid'] + .10 * f['wide'] + .06 * f['cl'])[..., None]; c = c * (1 - (.42 if f['big'] else .22 if kind == 'G' else .10) * f['groove'] * (1 - f['quill']) * (s > .02))[..., None]
    q = c3('shaft') * (1 - ss(.35, 1, s))[..., None] + c3('shaft_tip') * ss(.35, 1, s)[..., None]; c = mix(c, q, f['quill'] * (1 if f['big'] else .55 if kind == 'G' else .28)); return c * (1 - .06 * (v % 2)) * (.50 + .50 * ss(-.02, .30 if f['big'] else .55, s))[..., None]                 # dark where the next row covers it


def tile(maps, w, h):
    """Small body feathers laid like roof tiles, for the arm under the coverts."""
    A = maps; fh, fw = A['alpha'].shape; k = .36; sh, sw = int(fh * k), int(fw * k); small = {n: np.asarray(Image.fromarray(np.ascontiguousarray(A[n]).astype('f4'), 'F').resize((sw, sh), Image.BOX)) for n in ('alpha', 'H')}; col = np.stack([np.asarray(Image.fromarray(np.ascontiguousarray(A['c'][..., i]).astype('f4'), 'F').resize((sw, sh), Image.BOX)) for i in range(3)], -1)
    out = np.tile(A['c'][fh // 2, fw // 3].astype('f4'), (h, w, 1)); Hh = np.zeros((h, w), 'f4'); rnd = np.random.default_rng(3); py, px = 25, 34; n = 0
    for y in range(h + sh, -sh, -py):
        n += 1
        for x in range(-px, w + px, px):
            x0 = x + (px // 2 if n % 2 else 0) + int(rnd.integers(-4, 5)) - sw // 2 + px // 2; y0 = y - sh + int(rnd.integers(-4, 5)); ya, yb, xa, xb = max(y0, 0), min(y0 + sh, h), max(x0, 0), min(x0 + sw, w)
            if ya >= yb or xa >= xb:
                continue
            q = (slice(ya - y0, yb - y0), slice(xa - x0, xb - x0)); d = (slice(ya, yb), slice(xa, xb)); a = small['alpha'][q][..., None]; g = rnd.uniform(.90, 1.06); out[d] = out[d] * (1 - a) + col[q] * g * a; Hh[d] = Hh[d] * (1 - a[..., 0]) + (small['H'][q] + .0012 * np.linspace(0, 1, sh)[q[0]][:, None]) * a[..., 0]
    return out, Hh


def main(out, only=None):
    os.makedirs(out, exist_ok=True); F = {}; al = np.zeros((N, N), 'f4'); H = np.zeros((N, N), 'f4'); O = np.ones((N, N), 'f4'); R = np.full((N, N), .7, 'f4'); D = np.ones((N, N), 'f4')
    for k, (cells, L, W) in quill.CELLS.items():
        for v, (x, y, w, h) in enumerate(cells):
            f = F[k, v] = feather(k, v, w, h); d = (slice(y, y + h), slice(x, x + w)); al[d] = f['alpha']; H[d] = f['H']; O[d] = .60 + .40 * ss(0, .3, f['s']); R[d] = .58 + .10 * f['fine'] + .06 * f['mid'] - .16 * f['quill'] + .10 * f['dn']; D[d] = h / L
    tx, ty, tw, th = quill.TILE; first = True
    for key, C in LIVERIES.items():
        if only and key not in only:
            continue
        im = np.zeros((N, N, 3), 'f4'); im[:] = lin(C['feather']['vane'])
        for (k, v), f in F.items():
            x, y, w, h = quill.CELLS[k][0][v]; c = colour(f, C['feather'], k, v); f['c'] = c; m = f['alpha'][..., None]; im[y:y + h, x:x + w] = c * np.maximum(m, .001) ** .0
        c, hh = tile(F['L', 0], tw, th); im[ty:ty + th, tx:tx + tw] = c; al[ty:ty + th, tx:tx + tw] = 1
        if first:
            H[ty:ty + th, tx:tx + tw] = hh; D[ty:ty + th, tx:tx + tw] = 1100; first = False
        Image.fromarray((np.concatenate([srgb(im), np.clip(al, 0, 1)[..., None]], -1) * 255 + .5).astype('u1')).save(f'{out}/feather_{key}.png', compress_level=3)
    gy = (np.roll(H, -1, 0) - np.roll(H, 1, 0)) * .5 * D; gx = (np.roll(H, -1, 1) - np.roll(H, 1, 1)) * .5 * D; n = np.stack([-gx, gy, np.ones_like(H)], -1); n[al < .02] = (0, 0, 1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255 + .5).astype('u1')).resize((N // 2, N // 2), Image.BOX).save(f'{out}/feather_normal.png'); Image.fromarray((np.clip(np.stack([O, R, 0 * R], -1), 0, 1) * 255 + .5).astype('u1')).resize((N // 2, N // 2), Image.BOX).save(f'{out}/feather_orm.png')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2].split(',') if len(sys.argv) > 2 else None)
