"""Emberflight's pictures: python3 armours/t7_paint.py <atlas.json> <bake dir> <out dir>.
Old gold and blue enamel in front; towards the back the same feathers grow hot: the heat runs in along the barbs from the tips. Each long feather of the wings has a name cut into it, in letters of our own; the newborn one has none."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from PIL import Image, ImageDraw
from paintlib import *

GOLD, BRIGHT, GROOVE, BLUE, DEEP, CRIMSON, CHAR = [srgb(c) for c in ('#c39c62', '#f2d49c', '#6f5836', '#2a5da6', '#173766', '#6d1030', '#191312')]
SILK, SILK2, THREAD = srgb('#1f3a85'), srgb('#121f4e'), srgb('#c9a05e')
RUBY, RUBY2, BURNT = srgb('#8c1a1a'), srgb('#430b12'), srgb('#1c0a0b')          # what blue turns into on the hot side
SILKR, SILKR2 = srgb('#8a1a22'), srgb('#430a16')
FIRE = np.array([[0, 0, 0], [.09, .010, .001], [.46, .085, .005], [.92, .29, .018], [1., .54, .075], [1., .80, .32]], 'f4')          # linear light, cold to white hot


def fire(t):
    x = np.clip(t, 0, 1) * (len(FIRE) - 1); i = np.minimum(x.astype(int), len(FIRE) - 2); a = (x - i)[..., None]; return FIRE[i] * (1 - a) + FIRE[i + 1] * a


def name_strip(seed, L=1400, H=128):
    """A name in letters of our own: upright strokes, hooks and flames on a base line."""
    r = np.random.default_rng(seed); im = Image.new('L', (L, H), 0); d = ImageDraw.Draw(im); x = 30; w = 13
    while x < L - 110:
        k = r.integers(0, 7); c = r.integers(46, 74); y0, y1, m = 18, H - 18, H / 2
        if k != 5:
            d.line([(x, y0), (x, y1)], fill=255, width=w)
        if k == 0: d.line([(x, y0), (x + c, m), (x, y1)], fill=255, width=w, joint='curve')
        if k == 1: d.arc([x - c * .2, y0, x + c, m + 14], -100, 95, fill=255, width=w)
        if k == 2: d.line([(x, m), (x + c, y0)], fill=255, width=w); d.line([(x + c, y0), (x + c, y1)], fill=255, width=w)
        if k == 3: d.line([(x, y0), (x + c, y0 + 26)], fill=255, width=w); d.line([(x, m), (x + c * .8, m + 24)], fill=255, width=w)
        if k == 4: d.arc([x - c * .3, m - 20, x + c, y1], -90, 90, fill=255, width=w); d.ellipse([x + c * .4 - 9, y0, x + c * .4 + 9, y0 + 18], fill=255)
        if k == 5: d.polygon([(x + c / 2, y0 - 8), (x + c * .85, m + 8), (x + c / 2, y1), (x + c * .12, m + 8)], outline=255, width=w - 2); d.line([(x + c / 2, m - 8), (x + c / 2, y1)], fill=255, width=w - 4)
        if k == 6: d.line([(x, y1), (x + c, m), (x + c, y0)], fill=255, width=w, joint='curve')
        x += c + 38
        if r.random() < .16:
            d.ellipse([x - 12, m - 8, x + 4, m + 8], fill=255); x += 30
    return np.asarray(im, 'f4') / 255


def sample(M, u, v):
    """M (h, w) at u along, v across, 0 to 1; 0 outside."""
    h, w = M.shape; x, y = np.clip(u * w - .5, 0, w - 1.01), np.clip(v * h - .5, 0, h - 1.01); i, j = y.astype(int), x.astype(int); a, b = y - i, x - j
    return np.where((u > 0) & (u < 1) & (v > 0) & (v < 1), M[i, j] * (1 - a) * (1 - b) + M[i + 1, j] * a * (1 - b) + M[i, j + 1] * (1 - a) * b + M[i + 1, j + 1] * a * b, 0)


def save(a, path, step, n=None, mid=0):
    """Values from 0 to 1 as bytes in even steps, averaged down to n x n: the grain hides the steps, and the file is half as large."""
    a = np.clip(a, 0, 1); k = a.shape[0] // (n or a.shape[0]); a = a if k == 1 else a.reshape(n, k, n, k, -1).mean((1, 3)); write(Image.fromarray(np.clip(np.round((a * 255 - mid) / step) * step + mid, 0, 255).astype('u1')), path)


def bumps(H, D, path, n=None):
    """Heights in metres at D px/m -> normals (+Y up)."""
    q = np.stack([(np.roll(H, 1, 1) - np.roll(H, -1, 1)) * .5 * D, (np.roll(H, -1, 0) - np.roll(H, 1, 0)) * .5 * D, np.ones_like(H)], -1); save(q / np.linalg.norm(q, axis=-1, keepdims=True) * .5 + .5, path, 3, n, 128)


def places(A, p=6):
    """name, slice, u and v (0 to 1), size in metres, options, for every piece."""
    N, D = A['px'], A['density']
    for name, r in A['rect'].items():
        x, y, w, h = r[:4]; W, H, o = A['size'][name]; s = (slice(max(0, y - p), min(N, y + h + p)), slice(max(0, x - p), min(N, x + w + p))); V, U = np.mgrid[s].astype('f4'); V, U = (V + .5 - y) / D, (U + .5 - x) / D
        if len(r) == 5:
            U, V = V, U
        yield name, s, np.clip(U / W, 0, 1), np.clip(V / H, 0, 1), W, H, o


def solid(A, bake, out):
    N, D = A['px'], A['density']; sh = (N, N); ao = up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), N); pos = up2(np.load(f'{bake}/armour_pos.npy').astype('f4'), N); base, rough, metal, H, glow, wear, dark = np.full(sh + (3,), .2, 'f4'), np.full(sh, .45, 'f4'), np.ones(sh, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh, 'f4')
    n1, n2, n3 = fractal(sh, 150, 1), fractal(sh, 34, 2), noise(sh, 4, 3); base[:] = GOLD
    for name, s, u, v, W, Hh, o in places(A):
        k = o.get('kind'); back = name.endswith('_b'); nm = name.replace('_b', ''); c = np.broadcast_to(GOLD, u.shape + (3,)).copy(); h = np.zeros_like(u); g = np.zeros_like(u); ro = np.full_like(u, .43); me = np.ones_like(u); wr = np.zeros_like(u); dk = np.zeros_like(u); a, b = n1[s], n2[s]; hotc = ss(.0, .45, pos[s][..., 1])[..., None]; cold = lambda q: lerp(lerp(BLUE, DEEP, np.clip(q, 0, 1)[..., None]), lerp(RUBY, RUBY2, np.clip(q, 0, 1)[..., None]), hotc)
        across = np.minimum(v, 1 - v) * Hh; mm = lambda d, w, soft=.0012: 1 - ss(w / 2, w / 2 + soft, np.abs(d)); inlay = lambda m, col, r_=.34: (lerp(c, col, m[..., None]), lerp(ro, r_, m))
        if o.get('band'):
            c[:] = lerp(GOLD, BRIGHT, .35 if name != 'rim' else 0); h += .0004 * np.sin(u * 2 * np.pi * 60 + v * 6) * (name == 'bead')
        elif o.get('disc'):
            R, th = np.hypot(u - .5, v - .5) * 2, np.arctan2(v - .5, u - .5)
            if name in ('ember', 'ember_drop', 'heart'):
                q = a * .5 + b * .5; cr = np.clip(1 - np.abs(noise(u.shape, 26, 7)) * 3.2, 0, 1) ** 2 if name == 'heart' else 0 * u; g = np.clip(.40 + .10 * (1 - R) - .06 * q, 0, .6); g = g * .74 + .42 * cr if name == 'heart' else g; c[:] = srgb('#7a1408'); ro[:] = .22; me[:] = 0; h -= .0012 * cr if name == 'heart' else 0
            else:
                f_ = np.abs(np.cos(th * (15 if name == 'heart_ring' else 10))) ** .6; h += .0012 * f_ * ss(.52, .60, R) * ss(.96, .90, R); m = ss(.80, .82, R) * ss(.93, .91, R); c, ro = inlay(m, CRIMSON, .5); wr = ss(.93, 1, R)
        elif k == 'chanfron':
            q = lerp(-.030, .500, u); y = v; hw = np.interp(q, [-.03, .02, .07, .115, .15, .195, .25, .33, .40, .455, .5], [20, 27, 45, 54, 53, 60, 70, 66, 48, 27, 7]) / 57 * .135          # half width in metres
            d = v * hw; e = (1 - v) * hw; x0 = .019 + .010 * ss(.08, -.03, q); rim = np.minimum(np.minimum(e, d - x0), np.minimum(q + .012, (.455 - q) * .8)); pan = ss(.0125, .0140, rim) * ss(.352, .346, q + .25 * d); c, ro = inlay(pan, lerp(BLUE, DEEP, np.clip(.45 + .5 * a, 0, 1)[..., None]), .36); h += -.0011 * pan + .0009 * mm(rim - .0095, .0032)
            r_ = np.floor((.36 - q) / .017); cx = ((d - x0) / .021 + .5 * (r_ % 2)) % 1 - .5; cy = (.36 - q) / .017 - r_; sc_ = ss(.10, .03, np.abs(np.hypot(cx, (cy - .15) * .8) - .52)) * (cy > .25); vine = np.clip(np.maximum(sc_, ss(.09, .03, np.abs(cx)) * (cy > .2) * .7), 0, 1) * pan * ss(.0165, .0180, rim); c = lerp(c, BRIGHT, (vine * .85)[..., None]); h += .0006 * vine; nos = mm((d - .5 * hw) + .35 * (q - .40), .0035) * ss(.375, .385, q) * ss(.432, .422, q); c = lerp(c, GROOVE * .4, nos[..., None]); h -= .0016 * nos
            pip = mm(rim - .0050, .0024) ; c = lerp(c, CRIMSON, pip[..., None]); wr = ss(.006, .0, d) + .7 * ss(.0045, .0, e); barb = np.abs(np.sin((q + d * 1.2) * np.pi / .0085)) ** .5 * (d < x0 - .003); h += .0004 * barb
        elif k == 'sleek':                                  # the long mask: engraved feathers in rows, tips towards the poll, and an ember line in its two seams
            q = lerp(-.030, .575, u); hw = np.interp(q, [-.030, .02, .07, .115, .150, .195, .25, .32, .39, .46, .53, .575], [20, 27, 45, 54, 56, 58, 60, 54, 42, 31, 20, 3]) / 57.3 * np.interp(q, [0, .25, .45, .575], [.135, .125, .085, .070]); d = v * hw; e = (1 - v) * hw; eye = np.exp(-((q - .262) / .030) ** 2)
            sw = .0012 + .0085 * eye; seam = ss(sw + .0009, sw - .0005, d) * ss(.570, .530, q) * ss(-.030, .000, q); pan = ss(.0095, .0110, e) * ss(sw + .0060, sw + .0075, d); yr = (.60 - q + .45 * d) / .030; r0 = np.floor(yr); wide = lambda t: .56 * (1 - np.clip(t, 0, 1) ** 2.4)
            c1, y1 = (d / .0185 + .5 * ((r0 - 1) % 2)) % 1 - .5, (yr - r0 + 1) / 2; c0, y0 = (d / .0185 + .5 * (r0 % 2)) % 1 - .5, (yr - r0) / 2; top = np.abs(c1) < wide(y1); cx, cy = np.where(top, c1, c0), np.where(top, y1, y0)          # each feather is two rows long; the one that begins nearer to the nose lies on top
            ln = ss(.0021, .0007, np.abs(np.abs(c1) - wide(y1)) * .0185) * pan; rach = ss(.0015, .0005, np.abs(cx) * .0185) * ss(.98, .8, cy) * pan; barb = np.abs(np.sin((cy * .060 - np.abs(cx) * .0185 * 1.5) * np.pi / .0075)) ** .6
            c = lerp(c, GROOVE, (pan * (.62 * ln + .22 * (1 - barb) * (1 - rach) + .22 * (1 - top) * ss(.25, .0, cy)))[..., None]); c = lerp(c, BRIGHT, (rach * .7)[..., None]); h += pan * (.0009 * top + .0010 * cy + .0003 * barb - .0010 * ln) + .0006 * rach; dk = ln * .6
            rim = mm(e - .0062, .0024) * ss(-.02, .04, q) * ss(.560, .500, q); soot = np.maximum(ss(sw + .0040, sw + .0012, d), mm(e - .0062, .0058)); c = lerp(c, CHAR, (soot * .85)[..., None]); g = np.maximum(seam * (.34 + .24 * eye + .05 * b), rim * (.40 + .05 * b)); h -= .0012 * np.maximum(seam, rim); wr = ss(.0032, .0, e) + ss(.0060, .0045, d - sw) * ss(.0028, .0042, d - sw)
        elif k == 'pleat':                                  # u runs from ray to ray, v from the middle out
            sec = float(o['sectors']); f_ = (u * sec) % 1; z = np.abs(2 * f_ - 1); en = o.get('enamel'); valley = ss(.80, .97, z) * ss(.0, .06, v); side = z * W / sec * .5; c = lerp(c, GROOVE, (valley * .8)[..., None]); dk = valley * .7; rib = ss(.13, .07, z) * ss(1.0, .95, v)
            m = ss(.76, .73, z) * ss(.15, .17, z) * ss(.10, .13, v) * ss(.93, .88, v + .10 * z); veins = np.abs(np.sin((v * Hh - z * W / sec * .55) * np.pi / .020)) if en else 0 * u
            if en:
                c, ro = inlay(m, cold(.30 + .4 * a + .5 * z), .34); h -= .0008 * m; vn = m * ss(.24, .10, veins); c = lerp(c, BRIGHT, (vn * .85)[..., None]); h += .0006 * vn
            else:                                           # gold on gold: a second, finer pleat, and a flame cut into each ray
                fine = np.abs(np.cos(z * np.pi * 1.5)) ** .5; h += .0022 * fine * ss(.05, .2, v) * ss(1, .85, v); cu = np.abs(z - .46 * np.maximum(np.sin(np.pi * np.clip((v - .30) / .58, 0, 1)), 0) ** .9) * W / sec * .5; ln = (1 - ss(.0011, .0024, cu)) * ss(.30, .33, v) * ss(.90, .86, v); h -= .0009 * ln; c = lerp(c, GROOVE, (ln * .7)[..., None]); pip = ss(.79, .81, z) * ss(.90, .88, z) * ss(.12, .16, v); c, ro = inlay(pip, CRIMSON, .5)
            h += .0012 * rib; wr = rib * .7 + ss(.95, 1, v); heat = (ss(.45, 1.05, pos[s][..., 1] + .06 * b)) if o.get('heat') else 0 * u; g = heat * np.clip(valley * ss(.25, .8, v + .08 * b) * 1.0 + ss(.80, 1.02, v + .05 * b) * .8, 0, 1) * .66; c = lerp(c, CHAR, (heat * ss(.78, .95, v + .06 * b) * .6)[..., None])
        elif k in ('flute', 'lame'):
            z = (v - .5) * 2; nf = 3 if k == 'flute' else 2; tap = 1 - .25 * u; fl = np.abs(np.cos(np.pi * nf * z * .5)) ** .55; h += .0030 * fl * ss(.02, .12, u) * ss(1, .80, u); groove = (1 - ss(.0, .35, fl)) * ss(.03, .12, u) * ss(1, .86, u); c = lerp(c, GROOVE, (groove * .75)[..., None]); dk = groove * .5
            edge = np.abs(z); pip = ss(.80, .82, edge) * ss(.93, .91, edge) * ss(.0, .05, u); c, ro = inlay(pip * (.96 if k == 'lame' else 1.) * (not back), CRIMSON, .55); h += .0007 * ss(.93, .95, edge) - .0004 * pip; wr = ss(.94, 1, edge) + ss(.90, 1, u); heat = ss(.35, 1.0, pos[s][..., 1]) if nm.startswith('cr') else 0 * u
            g = heat * np.clip(groove * 1.1 * ss(.25, .8, u + .10 * b) + ss(.80, 1.02, u + .06 * b) * .9, 0, 1) * .72
        elif k in ('feather', 'newborn', 'covert', 'enamel', 'frame'):
            mid = .625 if (k in ('feather', 'newborn') or nm.startswith(('covert', 'sp_'))) else .5; z = np.where(v < mid, (v - mid) / mid, (v - mid) / (1 - mid)); q = u * W; ribs = np.abs(np.sin((q - np.abs(z) * Hh * .95) * np.pi / (.0125 if k != 'frame' else .02))); rach = ss(.10, .06, np.abs(z)) * ss(1., .9, u)
            if k == 'frame':
                h += .0010 * ss(.55, .35, np.abs(z)) * np.abs(np.sin((q + v * Hh) * np.pi / .012)) ** .5; pip = mm((np.abs(z) - .72) * Hh * .5, .0028); c, ro = inlay(pip, CRIMSON, .5); c = lerp(c, BRIGHT, (ss(.3, 0, np.abs(z)) * .5)[..., None]); wr = ss(.9, 1, np.abs(z)) + ss(.12, 0, np.abs(z)) * .7
                if nm == 'arm':
                    g = .55 * ss(.45, .85, np.clip(1 - ribs, 0, 1)) * ss(.5, .35, np.abs(z)) * ss(.1, .8, u)
            else:
                h += .0009 * ribs ** .6 * (1 - rach) + .0018 * rach; cut = (1 - ss(0, .45, ribs)) * (1 - rach); c = lerp(c, GROOVE, (cut * .55)[..., None]); dk = cut * .4; wr = ss(.90, 1, np.abs(z)) + ss(.92, 1, u) * .5 + rach * .5
                if k == 'enamel':
                    m = ss(.72, .68, np.abs(z)) * ss(.02, .06, u) * ss(.93, .88, u); c, ro = inlay(m * (1 - rach), cold(.35 + .4 * a), .36); h -= .0009 * m * (1 - rach); vein = m * (1 - rach) * ss(.25, .12, np.abs(((q - np.abs(z) * Hh * .95) / .028) % 1 - .5) * 2) * (np.abs(z) < .6); c = lerp(c, BRIGHT, (vein * .9)[..., None])
                if k == 'enamel' and nm.startswith('hd'):
                    li = mm(across - .0022, .0024) * ss(.03, .14, u) * ss(.97, .84, u); c = lerp(c, CHAR, (mm(across - .0022, .0050) * .8)[..., None]); g = li * (.42 + .05 * b); wr = wr * (1 - mm(across - .0022, .0050))
                hot = 0
                if k == 'feather' and nm.startswith('pin'):
                    i = int(nm[3:]); low = v; pm = ss(.075, .10, u) * ss(.665, .64, u) * ss(.10, .125, low) * ss(.545, .52, low); c, ro = inlay(pm, BURNT, .48); frame = np.clip(ss(.066, .072, u) * ss(.675, .669, u) * ss(.075, .085, low) * ss(.57, .56, low) - pm, 0, 1); c = lerp(c, BRIGHT, frame[..., None]); h = h * (1 - pm) + .0008 * frame; let = sample(name_strip(70 + i), (u - .335) / .30, 1 - (low - .175) / .29) * ss(.34, .36, u); let = np.clip(let * 1.3, 0, 1)
                    c = lerp(c, BRIGHT * 1.02, let[..., None]); h += .0011 * let; dk = dk * (1 - pm); me = me * (1 - .75 * pm); hot = 1.; start = .70
                if k == 'feather' and nm.startswith('sp'):
                    hot = .80; start = .80
                if k == 'covert' and nm.startswith('covert'):
                    hot = .55; start = .70
                if nm.startswith('fire'):
                    hot = 1.; start = .20 if nm == 'firelet' else .46
                if k == 'newborn':
                    hot = 1.; start = .05
                if hot:                                     # the heat creeps in from the tip, further along the barbs and at the edges than in the middle
                    fr = u + .10 * b * .5 + .10 * (np.abs(z) ** 2) + .05 * (1 - ribs) - .02 * a; t = ss(start - .10, 1.06, fr) if k != 'newborn' else .50 + .35 * u + .08 * b * .5; g = hot * np.clip(t * (.42 + .45 * (1 - ribs) ** 1.5 + .22 * rach + .22 * ss(.93, 1.0, u)) + .10 * ss(.88, 1, np.abs(z)) * t, 0, .86); scale = ss(start - .20, start + .02, fr) if k != 'newborn' else 1 + 0 * u; c = lerp(c, CHAR, (scale * .80 * hot)[..., None]); ro = lerp(ro, .62, scale * hot); me = lerp(me, .35, scale * hot); wr = wr * (1 - scale); g = np.maximum(g, .50 * let * (1 - scale)) if k == 'feather' and nm.startswith('pin') else g
        c = c * (1 + .07 * a + .04 * b + .02 * n3[s])[..., None]; c = lerp(c, BRIGHT * 1.05, (np.clip(wr, 0, 1) * .75 * (me > .5))[..., None]); base[s], rough[s], metal[s], H[s], glow[s], dark[s] = np.clip(c, 0, 1), ro - .07 * np.clip(wr, 0, 1), me, h, g, dk
    occ = np.clip(.40 + .62 * ao, 0, 1); base = base * (.62 + .38 * ss(.10, .85, ao))[..., None]; metal *= .88; H += n1 * .00012 + noise(sh, 60, 9) * .00010
    save(to_srgb(base), f'{out}/armour/t7_main.png', 5); save(np.stack([occ * (1 - .4 * dark), np.clip(rough + .03 * n2 + .12 * dark, .15, 1), metal], -1), f'{out}/armour/t7_main_orm.png', 6, 1024); bumps(H, D, f'{out}/armour/t7_main_n.png'); save(to_srgb(fire(glow)), f'{out}/armour/t7_main_glow.png', 5, 1024)


def cloth(A, bake, out):
    N, D = A['px'], A['density']; sh = (N, N); ao = up2(np.load(f'{bake}/soft_ao.npy').astype('f4'), N); pos = up2(np.load(f'{bake}/soft_pos.npy').astype('f4'), N); base, alpha, rough, metal, H, glow = np.full(sh + (3,), 0, 'f4'), np.zeros(sh, 'f4'), np.full(sh, .72, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh, 'f4'); base[:] = SILK
    n1, n2, n3 = fractal(sh, 170, 11, 5), fractal(sh, 30, 12, 4), noise(sh, 3, 13); cel = cells(sh, .020 * D, 15); cel2 = cells(sh, .080 * D, 21); yy, xx = np.mgrid[0:N, 0:N].astype('f4'); weave = np.abs(((xx + yy * .5) / 4.) % 1 - .5) * 2
    for name, s, u, v, W, Hh, o in places(A, 5):
        k, burn = o.get('kind'), float(o.get('burn', 0)); a, b = n1[s], n2[s]; x, y = (u - .5) * W, v * Hh; e = np.minimum(u, 1 - u) * W; th = ss(.05, .75, pos[s][..., 1] + .06 * a)[..., None]; cd = lerp(SILK2, SILKR2, th); c = cd.copy() if k == 'silk_under' else lerp(SILK, SILKR, th); ro = np.full_like(u, .66); me = np.zeros_like(u); h = np.zeros_like(u); al = np.ones_like(u); g = np.zeros_like(u); band = lambda d, w: 1 - ss(w / 2 - .0006, w / 2 + .0006, np.abs(d))
        if k == 'sheet':                                    # tone on tone: rows of small feathers, each with a gold eye
            P = .078; r_ = np.floor(y / (P * .62)); best = np.zeros_like(u); eye = np.zeros_like(u)
            for q in (0, 1):
                rr = r_ - q; cx = ((u * W) / P + .5 * (rr % 2)) % 1 - .5; cy = (y - rr * P * .62) / P; d = np.hypot(cx * 1.05, np.maximum(cy - .30, 0) * 1.15 + np.minimum(cy - .30, 0) * 0); line_ = ss(.035, .015, np.abs(d - .47)) * (cy > .25); shaft = ss(.02, .008, np.abs(cx)) * (cy > .1) * (cy < .62); best = np.maximum(best, np.maximum(line_, shaft * .6)); eye = np.maximum(eye, ss(.052, .036, np.hypot(cx, (cy - .60) * .8)))
            c = lerp(c, cd, (ss(.0, .5, eye) * .5)[..., None]); c = lerp(c, THREAD, (best * .42)[..., None]); h += .0004 * best; me = best * .3; edge = np.minimum(e, y); gb = ss(.026, .0245, edge) * ss(.004, .006, edge); c = lerp(c, THREAD, gb[..., None]); me = np.maximum(me, gb * .7); pip = band(edge - .031, .006); c = lerp(c, CRIMSON, pip[..., None]); h += .0008 * gb * (.5 + .5 * np.sin((x + y) * 2 * np.pi / .012))
        else:
            wide = .017 if k != 'plume' else .0; gb = ss(wide, wide - .0015, e) * ss(-.001, .001, e) if wide else 0 * u; pip = band(e - .0215, .0055) if wide else 0 * u; calm = 1. if name.startswith('front') else ss(.16, .44, v) * (1 - min(1, burn * 1.3)); gb, pip = (gb * calm, pip * calm) if k == 'silk' else (gb * .0, pip * .0) if k == 'silk_under' else (gb, pip)
            q = np.abs(x) / (W / 2); ribs = np.abs(np.sin((y - np.abs(x) * 1.6) * np.pi / .030)); c = lerp(c, cd * .8, (ss(.30, .0, ribs) * .55 * (k != 'silk_under'))[..., None]); sh_ = ss(.0040, .0028, np.abs(x)) * ss(.12, .2, v); c = lerp(c, THREAD, sh_[..., None]); me = np.maximum(gb, sh_) * .75; c = lerp(c, THREAD * 1.05, gb[..., None]); c = lerp(c, CRIMSON, pip[..., None]); h += .0007 * gb * (.6 + .4 * np.sin((x + y) * 2 * np.pi / .010)) + .0006 * sh_ + .00025 * ribs
            if k == 'silk':                                  # a flame of gold thread rising from the point
                for f0, amp in ((.0, .55), (.10, .40)):
                    cu = band(np.abs(x) - W * .5 * amp * np.sin(np.pi * np.clip((v - .52 + f0) / .40, 0, 1)) ** 1.0 * (1 - .3 * v), .0055) * ss(.52 - f0, .56 - f0, v) * ss(.93 - f0, .90 - f0, v); c = lerp(c, THREAD, cu[..., None]); me = np.maximum(me, cu * .7); h += .0005 * cu
            ro = lerp(ro, .45, me); seed = sum(map(ord, name)) * .37; fold = np.sin((x / W * 2.6 + .05 * a + .28 * np.sin(v * 2.6 + seed)) * 2 * np.pi + seed) * .62 + .38 * np.sin((x / W * 5.3 + .30 * np.sin(v * 1.9 + 2 * seed)) * 2 * np.pi + 2 * seed); deep_ = ss(.0, .45, v) * (1 - .5 * ss(.85, 1, v)) * (k != 'plume'); h += .0052 * fold * deep_; c = c * (1 + (.20 * fold - .10) * deep_)[..., None]
            cut = np.zeros_like(u)
            if burn > 0 and k == 'silk_under':
                c = c * (1 - .45 * min(1, burn * 1.3))
            elif burn > 0 and k == 'silk':                   # on the hot side it has come apart like an old feather: barbs of different length, slits between them, dark valleys, singed holes
                run = min(1, burn * 1.3); yb = (y - np.abs(x) * 1.9 + .005 * a) / .024; bi = np.floor(yb); fr = np.abs(yb - bi - .5) * 2; key = bi.astype('f8') * 12.9898 + (x > 0) * 78.233 + seed; rnd = lambda i: ((np.sin(key + i * 37.7) * 43758.5453) % 1).astype('f4'); ln = .30 + .68 * rnd(0)
                barb = ss(.46, .20, fr) * ss(ln, ln - .12, q) * ss(.03, .10, q) * ss(.06, .16, v); gap = ss(.55, 1, fr) * ss(1.15 * ln, .6 * ln, q); valley = ss(.20, -.80, fold) * ss(.0, .30, v)
                q0 = 1 - .62 * rnd(1); part_ = (rnd(2) > .66) * (v > .22); half = (1 - fr) * .012; slit = part_ * (q > q0 + .03) * (half < .0048 * ss(q0, 1, q) * run); end = 1 - (.02 + .16 * rnd(3) * ss(.12, .5, v)) * run
                big = cel2[0][s] / (.30 + .70 * cel2[2][s]) + .14 * b; is_ = cel2[2][s] > lerp(.94, .68, ss(.20, .95, v)); hole = is_ * (big < .32); cut = np.maximum(np.maximum(slit, q > end), hole * (burn > .25)).astype('f4')
                c = lerp(c, lerp(SILKR * 1.5, THREAD, .30), (barb * .50 * run)[..., None]); c = c * (1 - run * np.clip(.62 * valley + .34 * gap + .40 * ss(.66, 1, q), 0, .84))[..., None]; h += (.0009 * barb - .0006 * gap + .003 * fold * deep_) * run
                singe = np.clip(is_ * ss(.62, .35, big) + part_ * ss(q0 - .12, q0 + .10, q) * ss(.0085, .0030, half) + ss(end - .07, end - .01, q), 0, 1) * run; c = lerp(c, CHAR * .9, (singe * .92)[..., None]); ro = lerp(ro, .9, singe); me = me * (1 - singe)
            if burn > 0 or k == 'plume':                    # the fire eats upwards from the hem, unevenly, and has pinholes ahead of it
                if k == 'plume':
                    c = lerp(c, srgb('#8c1c18'), (ss(.30, .62, v + .05 * a) * .9)[..., None]); front = 1.16 - .10 * np.clip(a, -1, 1) - .10 * np.clip(b, -1.5, 1.5) - .42 * q ** 2.2; notch = ss(.30, .85, np.abs(np.sin((y - np.abs(x) * 2.1) * np.pi / .060))); front = front - .16 * (1 - notch) * ss(.3, .9, q) * 1.6
                else:
                    front = 1.02 - burn * (.15 + .15 * np.clip(a, -1.2, 1.5) + .055 * np.clip(b, -1.5, 1.5) + .08 * q ** 2 - .06 * fold)
                d = (front - v) * Hh; holes = ss(.34, .26, cel[0][s] / (.35 + cel[2][s])) * (cel[2][s] > .62) * ss(.24, .03, d) * burn; al = np.where((d < 0) | (holes > .5) | (cut > .5), 0, 1.); near = ss(.17, .0, d) * burn; char = np.clip(ss(.17, .03, d + .022 * b) + .8 * ss(.02, .4, holes), 0, 1) * min(1, burn * 1.4); c = lerp(c, CHAR * .8, (char * .95)[..., None]); me *= 1 - char; plum = ss(.85, .15, d + .04 * a - .06 * fold) * min(1, burn * 1.3) * (k != 'plume'); c = np.where(char[..., None] > .97, c, lerp(c, c * np.array([.80, .40, .34], 'f4') + srgb('#6e100e') * .5, (plum * (1 - char) * .85)[..., None])); ro = lerp(ro, .92, char)
                rim = ss(.030, .002, d + .006 * b) + ss(.03, .45, holes) * .9; veins = np.clip(1 - np.abs(noise(u.shape, 13, 5)) * 3.0, 0, 1) ** 2 * ss(.15, .03, d); g = np.clip(rim * .74 + veins * .55, 0, .80) * min(1, burn * 1.6)
                g = np.maximum(g, ss(.34, .04, d + .08 * a + .05 * b) * (.25 + .75 * ss(-.2, .9, fold)) * .24 * min(1, burn * 1.2) * (1 - .6 * char)) if k != 'plume' else g          # live coals under the folds
                if k == 'plume':
                    ember = ss(.45, 1.02, v + .05 * b) * (.35 + .55 * ss(.35, 0, ribs)) * (1 - .4 * q); g = np.maximum(g, ember * .78); g = np.maximum(g, ss(.0050, .0025, np.abs(x)) * ss(.30, .8, v) * .85)
        c = c * (1 + .14 * a + .06 * b + .04 * n3[s])[..., None] * (.86 + .20 * weave[s])[..., None] * (1 - .28 * ss(.12, .0, v) * (k == 'silk'))[..., None]; base[s], alpha[s], rough[s], metal[s], H[s], glow[s] = np.clip(c, 0, 1), al, ro, me, h, g * al
    occ = np.clip(ao * 1.05, 0, 1); base = base * (.45 + .55 * ss(.05, .9, occ))[..., None]; H += weave * .00008 + noise(sh, 70, 19) * .0005; base[blur(alpha, 3) < .02] = CHAR; save(np.concatenate([to_srgb(base), alpha[..., None]], -1), f'{out}/armour/t7_soft.png', np.array([6, 6, 6, 51]))
    save(np.stack([occ, rough, metal], -1), f'{out}/armour/t7_soft_orm.png', 5, 512); bumps(H, D, f'{out}/armour/t7_soft_n.png', 1024); save(to_srgb(fire(glow)), f'{out}/armour/t7_soft_glow.png', 4, 1024)


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); solid(A['armour'], bake, out); cloth(A['soft'], bake, out); done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
