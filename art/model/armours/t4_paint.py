"""Tier 4's pictures: python3 armours/t4_paint.py <atlas.json> <bake dir> <out dir>.
Steel that came out of the fire: bright at the root, straw-gold, then blue-green towards the points, as real steel runs when it is heated. Gilt rims, brass and leather on the swords, and cloaks of five knights in AR_Soft."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..')]
import numpy as np
import paintlib
from paintlib import *


def lean(im, path, keep=paintlib.write):
    """The finished files in coarser steps, 4 of 255 for colours and 3 for the relief: all six together may take 8 MB. The cloth's edges (alpha) stay exact."""
    if FINAL:
        q = np.asarray(im).astype('i2'); s, o = (3, 128) if path.endswith('_n.png') else (4, 0); c = q.copy(); c[..., :3] = np.clip(o + np.floor((q[..., :3] - o) / s + .5) * s, 0, 255); im = Image.fromarray(c.astype('u1'))
    keep(im, path)


paintlib.write = write = lean                              # the savers of paintlib.py ask for it by name

WIDE = ([0, .28, .55, .80, 1], [.80, 1.0, .90, .50, 0.])          # t4_lib.WIDE
FIRE = [(0, '#7f8288'), (.20, '#8f8878'), (.36, '#bd8f38'), (.50, '#9c5c2c'), (.58, '#5d4862'), (.68, '#285a86'), (.82, '#16757c'), (1., '#2b9490')]
FK = np.array([k for k, _ in FIRE]); FC = np.array([srgb(c) for _, c in FIRE])
STEEL, DARK, GOLD, BRASS = srgb('#7f8288'), srgb('#55565a'), srgb('#d0a03c'), srgb('#b8935a')


def fire(x):
    x = np.clip(x, 0, 1); return np.stack([np.interp(x, FK, FC[:, k]) for k in range(3)], -1).astype('f4')


def mix(a, b, t):
    return a + (b - a) * np.asarray(t)[..., None]


def hermite(xs, ys):
    """forge.curve, which needs Blender."""
    xs, ys = np.asarray(xs, float), np.asarray(ys, float); d = np.gradient(ys, xs)

    def g(x):
        x = np.clip(x, xs[0], xs[-1]); k = np.clip(np.searchsorted(xs, x, side='right') - 1, 0, len(xs) - 2); h = xs[k + 1] - xs[k]; t = (x - xs[k]) / h; return (2 * t ** 3 - 3 * t ** 2 + 1) * ys[k] + (t ** 3 - 2 * t ** 2 + t) * h * d[k] + (3 * t ** 2 - 2 * t ** 3) * ys[k + 1] + (t ** 3 - t ** 2) * h * d[k + 1]
    return g


HALF = hermite([-.045, 0, .045, .075, .105, .145, .175, .205, .240, .268, .305, .36, .45, .52, .560], [13, 15, 18, 28, 47, 62, 57, 50, 50, 59, 82, 91, 82, 56, 26])          # both as in t4.py
BROW = hermite([-.045, 0, .045, .075, .105, .15, .20, .25, .32, .40, .48, .56], [7, 8, 10, 17, 34, 46, 44, 40, 35, 29, 21, 11])


def fish(U, V, p):
    """Overlapping round scales, p metres apart: (height 0 to 1, how near to a scale's rim)."""
    y = V / (p * .62); x = U / p; r = np.floor(y); h, e = np.zeros_like(U), np.zeros_like(U); done_ = np.zeros(U.shape, bool)
    for k in (-1, 0, 1):
        k = r - 1 + (k + 1) - 0; o = .5 * (k % 2); dx = x - o - np.round(x - o); dy = (y - k) * .62; d = np.hypot(dx, dy * .92); on = (d < .62) & (dy >= 0) & ~done_; h = np.where(on, dy / .62 * .8 + .2 * (1 - np.abs(dx) * 2), h); e = np.where(on, ss(.50, .61, d), e); done_ |= on
    return h, e


class Sheet:
    def __init__(s, A):
        s.A, s.N, s.D = A, A['px'], A['density']; n = (s.N, s.N); s.base = np.full(n + (3,), .25, 'f4'); s.rough = np.full(n, .6, 'f4'); s.metal = np.zeros(n, 'f4'); s.H = np.zeros(n, 'f4'); s.ao = np.ones(n, 'f4'); s.wear = np.zeros(n, 'f4'); s.alpha = np.ones(n, 'f4'); s.own = np.zeros(n, 'f4')

    def pieces(s, pad=6):
        for name, r in s.A['rect'].items():
            w, h, o = s.A['size'][name]; x, y, rw, rh = r[:4]; rot = len(r) == 5; band = bool(o.get('band')); a, b = (rh, rw) if rot else (rw, rh)
            V, U = np.meshgrid((np.arange(-pad, b + pad) + .5) / s.D, (np.arange(0 if band else -pad, a if band else a + pad) + .5) / (s.N if band else s.D), indexing='ij'); yield name, o.get('kind') or name, U.astype('f4'), V.astype('f4'), float(w), float(h), (x, y, rw, rh, rot, band, pad)

    def put(s, at, **m):
        x, y, rw, rh, rot, band, pad = at; px = 0 if band else pad; ys, xs = slice(max(0, y - pad), min(s.N, y + rh + pad)), slice(max(0, x - px), min(s.N, x + rw + px)); oy, ox = ys.start - (y - pad), xs.start - (x - px)
        for k, v in m.items():
            G = getattr(s, k); q = np.broadcast_to(np.asarray(v, 'f4'), ((rw if rot else rh) + 2 * pad, (rh if rot else rw) + 2 * px) + G.shape[2:]); q = np.swapaxes(q, 0, 1) if rot else q; G[ys, xs] = q[oy:oy + ys.stop - ys.start, ox:ox + xs.stop - xs.start]


def jig(rng, x, n):
    """A jagged line over x (0 to 1), n teeth, 0 to 1."""
    k = np.linspace(0, 1, n); return np.interp(x, k, rng.uniform(0, 1, n))


def solid(A, ao, out):
    s = Sheet(A); D, N = s.D, s.N; n1, n2, n3 = fractal((N, N), 170, 1), noise((N, N), 34, 2), noise((N, N), 5, 3); rng = np.random.default_rng(8)
    for name, kind, U, V, w, h, at in s.pieces():
        u, v = U / w, V / h; wob = .5 * np.sin(u * 9 + 3 * v + len(name)) * .05; m = dict(rough=.34, metal=1., H=0 * U, own=float(kind not in ('mail', 'scute', 'skull', 'mask')), wear=0 * U, ao=1.); base = np.broadcast_to(STEEL, U.shape + (3,)).copy()
        if kind == 'scale':
            k = int(name[-1]); half = np.interp(v, *WIDE); q = np.abs(u * 2 - 1) / np.maximum(half, .02); e = (1 - q) * half * w / 2 * np.where(v > .6, .72, 1); heat = (.10, .22, .34, .56, .68, .78, .92, 1.)[k]
            x = (v + .13 * np.clip(q, 0, 1) ** 2 + wob + .05 * np.sin(u * 21 + k) * v - (1.08 - .62 * heat)) / .50; base = fire(np.clip(x, 0, 1)) * (.62, .95, .78, 1.05, .74, .98, .86, 1.)[k]
            rays = np.sin(2 * np.pi * (u - .5) / np.maximum(half, .2) * 7.); m['H'] = .00030 * rays * ss(.25, .5, v) * ss(.0, .012, e) - .0009 * np.exp(-((e - .0095) / .0016) ** 2) * ss(.25, .4, v); m['wear'] = ss(.0042, .0010, e) * ss(.3, .5, v) + .5 * np.exp(-((u - .5) * w / .0018) ** 2) * ss(.3, .55, v)
            shade = .16 + .84 * ss(.20, .62, v); m['ao'] = shade; m['rough'] = .30 + .10 * (k % 3) / 2 + .15 * (1 - shade)
        elif kind == 'mail':
            f_, e = fish(U, V, .010); base = mix(base * 0 + DARK, srgb('#26282b'), e * .8) * (.45 + .55 * f_)[..., None]; m['H'] = .0006 * f_; m['rough'] = .48
        elif kind == 'scute':
            e = np.minimum(h - V, w - U); k = int(name[-1]); x = .98 * ss(.40, 1., u) ** 1.2 + .30 * ss(.55, 1., v) * ss(.0, .4, u); base = fire(x); gold = ss(.0125, .0115, e); base = mix(base, GOLD, gold); m['H'] = .0014 * gold * np.sqrt(np.clip(1 - ((e - .006) / .0066) ** 2, 0, 1)) - .0011 * np.exp(-((e - .0165) / .0014) ** 2) - .0011 * np.exp(-((e - .0300) / .0012) ** 2)
            run = np.abs(e - .0232 - .0042 * np.sin(U * 2 * np.pi / .030)); m['H'] = m['H'] - .0010 * ss(.0016, .0006, run) * (e > .017); fan = np.abs(np.sin(np.arctan2(U + .02, V + .10) * 26)) ** .6; m['H'] = m['H'] + .0016 * fan * ss(.036, .05, e) * ss(0, .03, V); m['wear'] = ss(.002, .0005, e); m['rough'] = np.where(gold > .5, .30, .32)
            if name == 'scute0':                          # the dragon keeps count, a scratch for each of them: eight on each half, sixteen in all = seven swords in its back, eight in its wings, one lance
                for x0, y0, x1, y1 in ((.360, .19, .352, .47), (.395, .17, .392, .46), (.432, .19, .426, .48), (.466, .18, .463, .45), (.338, .43, .488, .22), (.545, .18, .538, .46), (.580, .20, .577, .47), (.618, .17, .608, .44)):
                    ax, ay, bx, by = x0 * w, y0 * h, x1 * w, y1 * h; t = np.clip(((U - ax) * (bx - ax) + (V - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1); d = np.hypot(U - ax - (bx - ax) * t, V - ay - (by - ay) * t); g = ss(.0026, .0010, d + .0012 * t); m['H'] = m['H'] - .0016 * g; base = base * (1 - .72 * g)[..., None]; m['wear'] = np.maximum(m['wear'], .8 * np.exp(-((d - .0034) / .0008) ** 2))
        elif kind == 'skull':
            e = np.minimum(h - V, np.minimum(U, w - U)); x = U / w; brow = np.exp(-((x - .43) / .10) ** 2) * ss(.45, .85, v); nose = ss(.16, .02, v) * ss(.12, .3, x); snout = ss(.86, 1., x); f_, se = fish(V, U, .034); area = ss(.20, .30, v) * ss(.97, .85, v) * ss(.03, .10, x) * ss(.96, .88, x)
            heat = np.clip(1.05 * brow + .75 * nose + .55 * snout + .10 * f_ * area, 0, 1); base = fire(heat); base = base * (1 - .34 * se * area)[..., None]; m['H'] = .00012 * f_ * area; gold = ss(.0075, .0065, h - V) * ss(.40, .46, x) + ss(.0085, .0075, np.minimum(U, w - U)); gold = np.clip(gold + ss(.0105, .0095, h - V) * ss(.46, .40, x), 0, 1); base = mix(base, GOLD, gold)
            m['H'] = m['H'] + .0010 * gold - .0011 * np.exp(-((np.minimum(e, 1) - .0135) / .0013) ** 2); m['wear'] = ss(.0022, .0004, e) + .6 * ss(.035, .0, v) * ss(.2, .3, x); m['rough'] = .30
        elif kind == 'mask':                              # one smooth face: the fire ran along the brow, the keel and the nose, and at the nape it breaks up into scales
            l = -.045 + .605 * np.clip(u, 0, 1); half, brow = HALF(l), BROW(l); th = np.clip(v, 0, 1) * half; d = th - brow; e = np.minimum(h - V, np.minimum(U, w - U)); f_, se = fish(V, w - U, .030); nape = ss(.15, .0, l); cheek = ss(4, 14, d) * ss(.27, .33, l) * ss(.50, .43, l)
            heat = 1.02 * np.where(d < 0, np.exp(d / 6.5), np.exp(-d / 5.)) * ss(-.02, .09, l) * ss(.53, .38, l) + .62 * np.exp(-(th / 4.) ** 2) * ss(.03, .12, l) + .95 * ss(.485, .56, l + .03 * np.cos(np.radians(th * 3))) + nape * (.30 + .55 * f_); base = fire(np.clip(heat + .03 * np.sin(U * 40 + 5 * v), 0, 1)) * (1 - .34 * ss(.45, .0, heat) - .26 * ss(2, 9, d))[..., None]
            under = np.where(d > 0, np.exp(-d / 5.), 0) * ss(.02, .10, l) * ss(.40, .28, l); base = base * (1 - .45 * under)[..., None]; plates = np.maximum(nape, .55 * cheek); base = base * (1 - .55 * se * plates)[..., None]; m['H'] = f_ * (.0010 * nape + .0018 * cheek)
            line = ss(1.5, 1.1, np.abs(d + 11 - 3 * ss(.30, .46, l))) * ss(.02, .06, l) * ss(.50, .47, l); fine = ss(.7, .4, np.abs(d + 14.5 - 4 * ss(.30, .46, l))) * ss(.05, .09, l) * ss(.47, .44, l); rim = ss(.0062, .0052, np.minimum(h - V, w - U)); gold = np.clip(line + rim, 0, 1); base = mix(base, GOLD, gold)
            slit = ss(1., .55, np.hypot((l - .512 + .0010 * (th - 32)) / .0060, (th - 32) / 9.)); m['H'] = m['H'] + .0009 * gold - .0012 * fine - .0011 * np.exp(-((np.minimum(e, 1) - .0100) / .0012) ** 2) - .0030 * slit; base = base * (1 - .90 * slit - .35 * fine)[..., None]
            m['wear'] = ss(.0020, .0004, e) + .75 * np.exp(-(d / 1.1) ** 2) * ss(.0, .08, l) * ss(.52, .45, l) + .5 * np.exp(-(th / 1.3) ** 2) * ss(.05, .12, l); m['rough'] = .32 + .06 * nape + .20 * ss(0, 6, d)
        elif kind == 'horn':
            band = [(.055, .018), (.115, .010)] if name == 'horn' else [(.10, .035)]; base = fire(np.clip((u - .30 + .03 * np.sin(v * 12.6)) / .62, 0, 1)) * (.62 + .38 * ss(0, .45, u))[..., None]; ringed = np.sin(2 * np.pi * u * (15 if name == 'horn' else 6)) ; m['H'] = .0012 * ringed * ss(1, .6, u) + .0005 * np.sin(v * 2 * np.pi * 9) * ss(0, .2, u); base = base * (1 - .30 * ss(-.2, -1, ringed) * ss(1, .7, u))[..., None]
            for c, b in band:
                g = ss(b, b * .85, np.abs(u - c)); base = mix(base, GOLD, g); m['H'] = m['H'] * (1 - g) + .0012 * g
            m['rough'] = .33
        elif kind in ('blade', 'crest', 'spade', 'thorn'):
            c = np.abs(((v * 2) % 1) - .5) * 2; start, ln = dict(spade=(.10, .75), rib=(0, 1)).get(name, (.22, .62)); base = fire(np.clip((u - start + .05 * np.sin(v * 25)) / ln, 0, 1)) if name != 'rib' else np.broadcast_to(GOLD, U.shape + (3,)).copy(); m['wear'] = ss(.80, .97, c) * .9; m['H'] = -.0012 * np.exp(-((c - .52) / .05) ** 2) * ss(.85, .7, u); base = base * (.45 + .55 * ss(0, .22, u))[..., None]; m['rough'] = .30
        elif kind == 'tooth':
            base = np.broadcast_to(srgb('#d9d6cc'), U.shape + (3,)) * (.55 + .45 * ss(0, .5, u))[..., None]; m['rough'] = .26
        elif kind == 'sword':
            c = np.abs(((v * 2) % 1) - .5) * 2; full = ss(.36, .24, c) * ss(.70, .60, u); base = np.broadcast_to(srgb('#d3d5d8'), U.shape + (3,)) * (1 - .42 * full)[..., None]; m['H'] = -.0016 * full; m['wear'] = ss(.86, .98, c); m['rough'] = .22 + .10 * full
            rust = ss(.9, 2., np.sin(u * 37 + 5 * np.sin(v * 9)) + np.sin(u * 11 + v * 17 + 2)) * (.55 if name == 'sword' else .30); base = mix(base, srgb('#5d3a22'), rust); m['rough'] = m['rough'] + .4 * rust
        elif kind == 'guard':
            base = np.broadcast_to(BRASS if name != 'pommel' else srgb('#b9bbbd'), U.shape + (3,)).copy(); m['rough'] = .34; m['H'] = .0008 * np.sin(u * 2 * np.pi * 8)
        elif kind == 'grip':
            c = dict(brown='#5b3b22', teal='#1f5a5c', black='#24211f')[name[5:]]; t = np.abs(((u * 9 + v) % 1) - .5) * 2; base = np.broadcast_to(srgb(c), U.shape + (3,)) * (.55 + .60 * ss(1., .4, t))[..., None]; m['H'] = .0022 * (1 - t ** 2); m['rough'], m['metal'] = .66, 0.
        elif kind == 'gem':
            base = np.broadcast_to(srgb('#2f6fb0'), U.shape + (3,)) * (.5 + 1.3 * ss(.0, .4, v) * (.6 + .4 * np.cos(u * 2 * np.pi * 3)))[..., None]; m['rough'], m['metal'] = .06, 0.
        elif kind == 'gilt' or name in ('rope', 'gilt_band'):
            base = np.broadcast_to(GOLD, U.shape + (3,)).copy(); m['rough'] = .32
            if name == 'rope':
                t = np.abs(((U * 46 + v * 2) % 1) - .5) * 2; m['H'] = .0035 * np.sqrt(np.clip(1 - t ** 2, 0, 1)); base = base * (.25 + .75 * ss(1., .55, t))[..., None]
        elif kind == 'wood':
            g = np.sin(v * 40 + 3 * np.sin(u * 5)); pale = name == 'splinter'; base = np.broadcast_to(srgb('#c9a779' if pale else '#6e4c30'), U.shape + (3,)) * (.85 + .15 * g)[..., None]; m['H'] = .0006 * g; m['rough'], m['metal'] = .8, 0.
            if not pale:
                sp = ss(.05, .0, np.abs(((u * 5 + v) % 1) - .5) - .16); base = mix(base, srgb('#1c5d5e'), .85 * sp)
        elif kind == 'bone':
            base = fire(.12 + .30 * np.abs(2 * u - 1) ** 3); f_, e = fish(U, V, .034); base = base * (1 - .5 * e)[..., None]; m['H'] = .0016 * f_
        s.put(at, base=np.clip(base, 0, 1), **m)
    ao = np.where(s.own > .5, s.ao, ao); H = s.H + (n1 * .00016 + n2 * .00005); im = Image.new('L', (N, N), 0); dr = ImageDraw.Draw(im)
    for _ in range(3200):
        x, y = rng.uniform(0, N, 2); a = rng.normal(.4, 1.); L = rng.exponential(22) + 4; dr.line([(x, y), (x + L * np.cos(a), y + L * np.sin(a))], fill=int(rng.uniform(40, 230)), width=1)
    scr = np.asarray(im, 'f4') / 255 * s.metal; cur = (H - blur(H, .0030 * D)) * 700; wear = np.clip(s.wear * (.75 + .25 * n2) + ss(.35, 1.1, cur) * .6, 0, 1) * s.metal; dirt = np.clip(ss(.62, .15, ao) * .62 + ss(.25, 1.1, -cur) * .55 + .05 * n2, 0, 1)
    base = s.base * (1 + .06 * n1 + .04 * n2 + .02 * n3)[..., None]; base = mix(base, np.array([.86, .86, .85]), wear * .55); base = mix(base, np.array([.045, .040, .036]), dirt * .85); base = base * (1 - .16 * scr)[..., None]
    save_rgb(np.clip(base, .004, 1), f'{out}/armour/t4_main.png'); save_orm(ao, np.clip(s.rough + .035 * n1 + .03 * n2 - .06 * wear + .36 * dirt + .08 * scr, .05, 1), np.clip(s.metal * (1 - .55 * dirt), 0, 1), f'{out}/armour/t4_main_orm.png', 1024); normal_png(H - scr * .0001, D, f'{out}/armour/t4_main_n.png')


TEAL = dict(wing0='#185b5d', wing1='#10393e', wing2='#1c6a68', wing3='#144749', fin='#186061', rag0='#164d4e', rag1='#206865', hem0='#164d4e', hem1='#144548', pennon='#185b5d')


def cloth(A, out):
    s = Sheet(A); D, N = s.D, s.N; n1, n2, n3 = fractal((N, N), 150, 11), noise((N, N), 26, 12), noise((N, N), 3, 13)
    for name, kind, U, V, w, h, at in s.pieces():
        rng = np.random.default_rng(sum(map(ord, name)) + 3); u, v = U / w, V / h; c = srgb(TEAL.get(name, '#1c5d5e')); base = np.broadcast_to(c, U.shape + (3,)).copy(); gold = np.zeros_like(U); H = np.zeros_like(U); a = np.ones_like(U); uu = np.clip(u, 0, 1)
        tear = .5 * jig(rng, uu, 9) + .3 * jig(rng, uu, 23) + .2 * jig(rng, uu, 61)
        if kind == 'web':
            deep = (.05, .10, .16, .09, .03)['wing0 wing1 wing2 wing3 fin'.split().index(name)]; cut = np.clip(tear - .42, 0, 1) * deep * 2.2 * ss(0, .08, uu) * ss(1, .92, uu); end = 1 - cut; a = ss(.002, -.002, (v - end) * h); b = .034 / h; gold = ss(b, b * .86, end * 0 + 1 - v) * (v > 1 - b); H = .0022 * np.sin((u - .5) * 34 / (.35 + v)) * ss(.0, .4, v) * ss(0, .1, uu) * ss(1, .9, uu)
            base = base * (.50 + .60 * ss(0, .55, v))[..., None] * (1 - .38 * np.maximum(ss(.10, 0, uu), ss(.90, 1, uu)))[..., None]
            if name != 'fin':                             # each cloak had its own device
                x, y = (u - .5) * w, (v - .66) * h; dev = {'wing0': ss(.030, .027, np.abs(np.abs(x) * .8 + y)) * (np.abs(x) < .15), 'wing1': np.maximum.reduce([ss(.034, .031, np.abs(x - i) + np.abs(y - j) * .7) for i, j in ((-.07, -.05), (.07, -.05), (0, .07))]), 'wing2': np.maximum.reduce(horn(U, V, w * .5, h * .66, .22)), 'wing3': ss(.018, .015, np.abs(x)) + ss(.018, .015, np.abs(y)) * (np.abs(x) < .12)}[name]; gold = np.maximum(gold, np.clip(dev, 0, 1) * .72 * (n2[:U.shape[0], :U.shape[1]] > -1.1))
                for _ in range((2, 3, 5, 3)['wing0 wing1 wing2 wing3'.split().index(name)]):      # cuts and burnt holes
                    cx, cy, t, L, W_ = rng.uniform(.2, .8), rng.uniform(.35, .86), rng.normal(0, .35), rng.uniform(.018, .060), rng.uniform(.004, .012); dx, dy = (u - cx) * w, (v - cy) * h; p_, q_ = dx * np.cos(t) + dy * np.sin(t), dy * np.cos(t) - dx * np.sin(t); d = np.hypot(p_ / W_, q_ / L) + .22 * np.sin(q_ * 420) + .12 * np.sin(p_ * 700 + 2); a = np.minimum(a, ss(.92, 1.04, d)); base = base * (1 - .65 * ss(1.9, 1., d))[..., None]; gold = gold * ss(1., 1.5, d)
            lace = (np.minimum(uu, 1 - uu) * w < .014) & (np.abs((V % .030) - .015) < .0042); base = np.where(lace[..., None], srgb('#7a5a36'), base); H = H + .0010 * lace
        elif kind == 'rag' or kind == 'pennon':
            half = .5 - .10 * v - .10 * jig(rng, np.clip(v, 0, 1), 17); a = ss(.0, .004, (half - np.abs(u - .5)) * w); a = np.minimum(a, ss(0, .006, (1 - .30 * tear - v) * h)) if kind == 'rag' else np.minimum(ss(0, .004, (.5 - np.abs(u - .5)) * w), ss(0, .006, (.62 + .36 * np.abs(2 * u - 1) - .05 * tear - v) * h)); gold = ss(.10, .08, np.minimum(uu, 1 - uu)) * (.8 if kind == 'pennon' else .5 * (v < .6)); H = .0016 * np.sin(u * 26 + 3 * v)
            if kind == 'pennon':
                gold = np.maximum(gold, np.maximum.reduce(horn(U, V, w * .5, h * .25, .11)))
        elif kind == 'hem':
            long = .28 + .60 * jig(rng, uu, 15) ** 1.2 + .14 * jig(rng, uu, 47); a = ss(0, .006, (long - v) * h); whole = jig(rng, uu, 9) > .52; gold = ss(.018, .015, (long - v) * h) * whole * .9; base = base * (.45 + .65 * ss(0, .5, v))[..., None]; H = .0020 * np.sin(u * 150 + 3 * np.sin(u * 21)) * ss(0, .4, v)
        base = mix(base, srgb('#c9a23f'), np.clip(gold, 0, 1)); s.put(at, base=base, alpha=a, H=H + .0005 * gold, metal=.55 * gold, rough=.86 - .36 * gold, wear=gold)
    weave = np.sin(np.arange(N) * 2 * np.pi / 4)[None] * np.sin(np.arange(N) * 2 * np.pi / 4)[:, None]; base = s.base * (1 + .13 * n1 + .07 * n2 + .04 * n3 + .03 * weave)[..., None]; dust = ss(.4, 1.8, n1 + .5 * n2) * .22; base = mix(base, srgb('#4c463a'), dust); H = s.H + n2 * .00025 + weave * .00004
    write(Image.fromarray((np.concatenate([to_srgb(np.clip(base, 0, 1)), s.alpha[..., None]], -1) * 255 + .5).astype('u1'), 'RGBA'), f'{out}/armour/t4_soft.png'); save_orm(np.ones((N, N), 'f4'), np.clip(s.rough + .04 * n1, .2, 1), s.metal, f'{out}/armour/t4_soft_orm.png', 512); normal_png(H, D, f'{out}/armour/t4_soft_n.png', size=1024)


def main(aj, bake, out):
    os.makedirs(f'{out}/armour', exist_ok=True); A = json.load(open(aj))
    if os.environ.get('OUT') and not FINAL:
        import t4_look
        if os.environ.get('SHAPE'):
            t4_look.draw(aj.replace('.atlas.json', '.glb'), os.environ['OUT'] + '/look.png')
    if os.path.exists(f'{bake}/armour_ao.npy'):
        ao = up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), A['armour']['px']); solid(A['armour'], ao, out); cloth(A['soft'], out); done()
        if os.environ.get('OUT') and not FINAL:
            t4_look.paint(aj.replace('.atlas.json', '.glb'), out, os.environ['OUT'] + '/look.jpg')


if __name__ == '__main__':
    main(*sys.argv[1:4])
