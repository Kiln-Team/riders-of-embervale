"""The Hushblade's pictures: python3 armours/l3_paint.py <atlas.json> <bake dir> <out dir>. Five kinds of black (oiled leather, wool, feathers, blued steel, tin), and in between the few bright things that don't belong to it."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from PIL import Image
from paintlib import *

C = {k: srgb(v) for k, v in dict(leather='#211c1c', worn='#6b4f3a', dark='#0b0a0c', wool='#121114', wool2='#25232a', ash='#4b4a52', plume='#0b0c0f', teal='#0b3138', violet='#1b1636', white='#d9d6cc', quill='#8b8577', steel='#0f131b', blue='#1d2d48', straw='#8a6a3c', edge='#c4cfdf', tin='#191b20',
      gold='#e0aa48', bright='#ffe3a0', gdark='#5a3a14', silver='#c8c9c6', velvet='#640a16', vdark='#260308', vlight='#94202b', ermine='#e6dfd0', tail='#17130f', linen='#857659', ldark='#40372a', paper='#c6aa78', pdark='#7a5c33', ink='#2b1a10', wax='#8e1016', ruby='#a80a1e', sapphire='#0f3f9e', pearl='#efe8da', venom='#8dff2e', glass='#3d6b1a').items()}


def local(r, D):
    """A piece's own metres (along, across) for every pixel of its place, whichever way it lies."""
    x, y, w, h = r[:4]; Yp, Xp = np.mgrid[y:y + h, x:x + w].astype('f4') + .5; a, b = (Xp - x) / D, (Yp - y) / D; return (b, a) if len(r) == 5 else (a, b)


def col(c, like):
    return np.broadcast_to(np.asarray(c, 'f4'), like.shape + (3,)).copy()


def mix(c, d, k):
    return lerp(c, np.asarray(d, 'f4'), np.clip(k, 0, 1)[..., None])


def tiles(a, b, pa, pb, long=1.7, seed=0):
    """Feathers in rows like a roof, tips towards +a. -> how far along its feather (0 root, 1 tip), across (-1..1), distance to its edge in feather widths, a random number for each."""
    k, x, e, v = [np.zeros_like(a) for _ in range(4)]; done_ = np.zeros(a.shape, bool); r0 = np.floor(a / pa)
    for d in (3, 2, 1, 0):
        r = r0 - d; q = b / pb + .5 * (r % 2); c = np.floor(q); xx = (q - c - .5) * 2; tip = long - .85 * np.abs(xx) ** 2.4; kk = a / pa - r; ok = (kk <= tip) & ~done_; h = np.sin(r * 127.1 + c * 311.7 + seed) * 43758.5; k = np.where(ok, kk / long, k); x = np.where(ok, xx, x); e = np.where(ok, np.minimum(tip - kk, (1 - np.abs(xx)) * 1.2), e); v = np.where(ok, h - np.floor(h), v); done_ |= ok
    return k, x, e, v


def crown_sign(u, v):
    """A little crown in a square of one, 1 inside."""
    top = .06 - .30 * np.maximum.reduce([1 - np.abs(u) / .15, .82 * (1 - np.abs(np.abs(u) - .27) / .12), 0 * u - .1]); m = ss(.02, -.02, np.maximum.reduce([top - v, v - .24, np.abs(u) - .33 + .10 * (v - .24)])); m = m * (1 - line(v - .14, .035, .02)); return np.maximum(m, ss(.05, .03, np.hypot(np.abs(np.abs(u) - .27 * (np.abs(u) > .14)), v + .24 - .06 * (np.abs(u) > .14))))


def vine(x, y):
    """A band of lozenges with a berry in each and a leaf between them, one period long, y from -.5 to .5."""
    u = x % 1 - .5; d = np.abs(u) * 1.9 + np.abs(y) * 2.1; k = np.abs(u) - .5; return np.clip(line(d - .78, .15, .08) + ss(.24, .16, np.hypot(u * 1.35, y)) + ss(1., .75, np.hypot(k / .085, (np.abs(y) - .27) / .20)), 0, 1)


def tap(im, y, x):
    """The picture im read at (y, x), smoothly; nothing outside it."""
    H, W = im.shape; ok = (y > 0) & (y < H - 1.001) & (x > 0) & (x < W - 1.001); y, x = np.clip(y, 0, H - 1.001), np.clip(x, 0, W - 1.001); i, j = y.astype(int), x.astype(int); u, v = y - i, x - j; return ok * ((im[i, j] * (1 - v) + im[i, j + 1] * v) * (1 - u) + (im[i + 1, j] * (1 - v) + im[i + 1, j + 1] * v) * u)


class Maps:
    def __init__(s, A, bake, name):
        s.A = A; N = s.N = A['px']; s.D = A['density']; s.base = np.full((N, N, 3), .02, 'f4'); s.rough = np.full((N, N), .6, 'f4'); s.metal = np.zeros((N, N), 'f4'); s.H = np.zeros((N, N), 'f4'); s.glow = np.zeros((N, N, 3), 'f4'); s.alpha = np.ones((N, N), 'f4'); p = f'{bake}/{name}_ao.npy'; s.ao = up2(np.load(p).astype('f4'), N) if os.path.exists(p) else np.ones((N, N), 'f4')
        s.n1, s.n2, s.n3 = fractal((N, N), 200, 1), noise((N, N), 6, 2), fractal((N, N), 44, 9)

    def size(s, n):
        return s.A['size'][n][:2]

    def cut(s, a, r):
        x, y, w, h = r[:4]; return a[y:y + h, x:x + w]

    def put(s, r, c, rough, metal=0., H=None, glow=None, alpha=None, grow=5):
        x, y, w, h = r[:4]; y0, y1, x0, x1 = max(0, y - grow), min(s.N, y + h + grow), max(0, x - grow), min(s.N, x + w + grow); pad = ((y - y0, y1 - y - h), (x - x0, x1 - x - w))
        for n, a in dict(base=c, rough=rough, metal=metal, H=H, glow=glow, alpha=alpha).items():
            if a is not None:
                a = np.broadcast_to(np.asarray(a, 'f4'), (h, w) + ((3,) if n in ('base', 'glow') else ())); getattr(s, n)[y0:y1, x0:x1] = np.pad(a, pad + ((0, 0),) * (a.ndim - 2), mode='edge')

    # -------------------------------------------------------------------------------------------- stuffs
    def leather(s, r, a, b, worn=0.):
        n1, n2, n3 = [s.cut(q, r) for q in (s.n1, s.n2, s.n3)]; w = np.clip(worn + .10 * ss(.6, 2.2, n3), 0, 1); c = mix(col(C['leather'], a) * (1 + .18 * n1 + .06 * n2)[..., None], C['worn'], w * .8); return c, np.clip(.40 + .06 * n3 + .22 * w, .2, .9)

    def wool(s, r, a, b, light=0.):
        n1, n2, n3 = [s.cut(q, r) for q in (s.n1, s.n2, s.n3)]; return mix(col(C['wool'], a) * (1 + .10 * n2)[..., None], C['wool2'], np.clip(.35 + .30 * n1 + .12 * n3 + light, 0, 1)), np.clip(.88 + .04 * n3, 0, 1)

    def velvet(s, r, a, b):
        n1, n2, n3 = [s.cut(q, r) for q in (s.n1, s.n2, s.n3)]; c = mix(col(C['velvet'], a), C['vdark'], ss(.1, 1.8, n1) * .6); return mix(c, C['vlight'], ss(.5, 2., n3) * .45) * (1 + .07 * n2)[..., None], np.full(a.shape, .86, 'f4')

    def gold(s, r, a, hi=0., lo=0.):
        n1, n2, n3 = [s.cut(q, r) for q in (s.n1, s.n2, s.n3)]; lo, hi = np.broadcast_to(lo, a.shape), np.broadcast_to(hi, a.shape); c = col(C['gold'], a) * (1 + .10 * n1 + .05 * n3)[..., None]; c = mix(mix(c, C['gdark'], lo * .85), C['bright'], hi * .7); return c, np.clip(.30 + .05 * n3 + .35 * lo - .08 * hi, .12, .9), np.clip(1 - .5 * lo, 0, 1)

    def steel(s, r, a, hi=0., lo=0., temper=0.):
        """Blued: from midnight to cornflower, straw where the smith held it too long, bright at the edge."""
        n1, n2, n3 = [s.cut(q, r) for q in (s.n1, s.n2, s.n3)]; lo, hi, temper = [np.broadcast_to(q, a.shape) for q in (lo, hi, temper)]; c = mix(col(C['steel'], a), C['blue'], np.clip(.34 + .13 * n1 + .10 * n3, 0, 1)); c = mix(c, C['violet'] * 1.3, ss(.25, .6, temper) * .55); c = mix(c, C['straw'], ss(.62, 1., temper) * .6); c = mix(mix(c, C['dark'], lo * .85), C['edge'], hi * .85); return c, np.clip(.33 + .09 * n3 + .05 * n1 + .30 * lo - .08 * hi, .14, .9), np.clip(1 - .45 * lo, 0, 1)

    def plumage(s, r, a, b, pa, pb, white=0., seed=0, long=1.7):
        k, x, e, v = tiles(a, b, pa, pb, long, seed); n2, n3 = s.cut(s.n2, r), s.cut(s.n3, r); c = mix(col(C['plume'], a), C['teal'], ss(.25, .95, v) * .75 * ss(.1, .9, k)); c = mix(c, C['violet'], ss(.45, .0, v) * .6 * ss(.2, 1, k)); barb = np.sin((k * 1.6 * pa * 260 - np.abs(x) * pb * 150) * 2.1); c = c * (1 + .16 * barb + .08 * n2)[..., None]; c = mix(c, C['white'] * (1 + .05 * barb[..., None]), white * ss(.0, .10, e + .02 * n3))
        shaft = line(x, .07, .05) * ss(1.02, .7, k); c = mix(c, np.where(white[..., None] > .5, C['quill'], C['wool2']) if np.ndim(white) else C['wool2'], shaft * .7); c = mix(c, C['dark'], ss(.10, .0, k) * .8 + ss(.055, .0, e) * .5); c = mix(c, C['ash'] * 1.25, line(e - .085, .06, .04) * .80); return c, np.clip(.44 + .05 * n3 + .1 * np.asarray(white), .2, .9), .0035 * ss(0, .35, e) * (.4 + .6 * k) - .0008 * shaft


# ------------------------------------------------------------------------------------------------ the thief's own things and cloth (AR_Main)
def stitches(x, d, p=.011):
    """A row of stitches at the distance d from a seam, x along it: 1 on the thread."""
    return line(d, .0028, .0015) * ss(.30, .20, np.abs((x / p) % 1 - .5))


def main_piece(M, n, r):
    a, b = local(r, M.D); w, h = M.size(n); n1, n2, n3 = [M.cut(q, r) for q in (M.n1, M.n2, M.n3)]; edge = np.minimum.reduce([a, w - a, b, h - b])
    if n == 'hood':
        c, ro, H = M.plumage(r, a - .05, b, .050, .046, seed=3); wc, wr = M.wool(r, a, b, -.1); k = .55 + .25 * ss(.2, 1.2, n1); c = lerp(wc, c, k[..., None]); hem = ss(.034, .030, a); lc, lr = M.leather(r, a, b, .25 * line(a - .030, .006, .004) + .3 * line(a - .002, .008, .006)); c = lerp(c, lc, hem[..., None]); c = mix(c, C['ash'], stitches(b, a - .024) + .6 * stitches(b, a - .008)); return M.put(r, c, lerp(ro + .2, lr, hem), 0., H * (1 - hem) + .0025 * hem)
    if n == 'collar':
        c, ro, H = M.plumage(r, a, b, .062, .066, seed=7); return M.put(r, c, ro, 0., H)
    if n == 'jack':
        p = .085; u, v = (a / p + b / p / 1.25), (a / p - b / p / 1.25); du, dv = np.abs((u + .5) % 1 - .5), np.abs((v + .5) % 1 - .5); d = np.minimum(du, dv) * p * .78; H = .0045 * ss(0, .030, d) ** .7; iu, iv = np.round(u), np.round(v); stud = np.hypot((du) * p * .78, (dv) * p * .78); hem = ss(.040, .036, h - b); worn = .45 * ss(.012, .0, np.abs(d - .010)) * ss(.2, 1.6, n3) + .75 * ss(.020, .0, h - b) + .25 * ss(.7, 2, n1)
        c, ro = M.leather(r, a, b, worn); c = mix(c, C['dark'], ss(.006, .0, d) * .85); c = mix(c, C['ash'], np.maximum(stitches(b, du * p * .78 - .0045), stitches(b, dv * p * .78 - .0045)) * .55); s_ = ss(.0085, .0070, stud); ro = ro + .16; sc, sr, sm = M.steel(r, a, hi=ss(.006, .0, stud)); c = lerp(c, sc, s_[..., None]); c = mix(c, C['dark'], line(h - b - .042, .004, .003) * .8); return M.put(r, c, lerp(ro, sr, s_), s_, H * (1 - hem) + .004 * hem + .003 * s_)
    if n.startswith('ermine'):
        return ermine(M, n, r, a, b, w, h)
    if n in ('wing_upper', 'wing_fore', 'wing_hand'):
        c, ro = M.leather(r, a, b, .7 * ss(.014, .0, h - b) + .4 * ss(.010, 0, np.minimum(a, w - a)) + .2 * ss(.8, 2., n1)); pc, pr, pH = M.plumage(r, b, a, .055, .050, seed=11); c = lerp(c, pc, .45); c = mix(c, C['ash'], stitches(a, h - b - .012) + stitches(b, np.minimum(a, w - a) - .014)); return M.put(r, c, ro, 0., pH * .8)
    if n == 'wing_in':
        c, ro = M.velvet(r, a, b); g = ss(.012, .010, np.abs(np.minimum(b, h - b) - .016)) * ss(.0, .3, np.sin(a * 220) + .4); gc, gr, gm = M.gold(r, a, lo=.25); return M.put(r, lerp(c, gc, g[..., None]), lerp(ro, gr, g), g * .9, .0015 * g)
    if n in ('wrap', 'wrap_red', 'linen_rod', 'velvet_rod', 'wad'):
        if n in ('wrap_red', 'velvet_rod'):
            c, ro = M.velvet(r, a, b); c = mix(c * .8, C['ldark'], ss(.05, .0, a) * .7 + .3 * ss(.8, 2, n3))
        else:
            c = mix(col(C['linen'], a) * (1 + .10 * n1 + .05 * n2)[..., None], C['ldark'], np.clip(ss(.4, 2, n3) * .6 + (ss(.09, .0, a) * .85 if n == 'wrap' else 0), 0, 1)); ro = .92
        if n.startswith('wrap'):
            k = (a / w * 5.2 + b / h) % 1; c = mix(c, C['ldark'] * .45, ss(.16, .0, k) * .9 + .25 * ss(.55, .1, k)); c = mix(c, C['white'] if n == 'wrap' else C['vlight'], line(k - .93, .05, .05) * .35)
        return M.put(r, c, ro)
    if n in ('sack', 'sack_in', 'hood_in', 'hood_tail', 'knot'):
        c, ro = M.wool(r, a, b, {'sack': .12, 'sack_in': -.5, 'hood_in': -.6, 'hood_tail': .05, 'knot': 0.}[n]); fold = (.5 + .5 * np.sin(b / max(h, 1e-3) * 2 * np.pi * 11 + 1.6 * n1 + 5 * a)) * ss(.15, .75, a / w); c = c * (.72 + .60 * fold)[..., None] if n in ('sack',) else c
        if n == 'sack':          # one patch, sewn on in a hurry
            d = np.maximum(np.abs(a - w * .42) - .045, np.abs(b - h * .30) - .040); c = mix(c, C['worn'] * .55, ss(.002, .0, d) * .8); c = mix(c, C['ash'], stitches(a + b, d + .006, .016))
        return M.put(r, c, ro, 0., .006 * fold if n == 'sack' else 0.)
    if n in ('roll', 'roll_end'):
        c = mix(col(C['paper'], a), C['pdark'], ss(0, 2, n1) * .6 + ss(.012, 0, np.abs(a - .22)) * .5); return M.put(r, c, .85)
    if n == 'train':          # one long feather of the magpie's tail: green, blue, violet before the tip
        x = (b / h - .5) * 2; t = a / w; barb = np.sin((a * 150 - np.abs(x) * h * 110) * 1.1) * .6; c = mix(col(C['plume'], a), C['teal'], (.55 + .2 * n1) * ss(.1, .5, t)); c = mix(c, C['blue'] * .5, ss(.45, .72, t) * .5); c = mix(c, C['violet'] * 1.3, ss(.70, .92, t) * .75); c = c * (1 + .14 * barb + .10 * n3)[..., None]; gap = ss(.93, 1., np.abs(x)) * .5 + ss(.985, .995, np.sin(a * 23 + 4 * np.abs(x) + 2 * n1)) * ss(.3, .8, np.abs(x)) * .7; c = mix(c, C['dark'], gap); c = mix(c, C['ash'], line(x, .07, .05) * .8 + np.maximum(ss(.84, .92, np.abs(x)), ss(.975, .985, t)) * .60); return M.put(r, c, .50 + .05 * n3, 0., .0012 * line(x, .10, .08) + .0004 * barb)
    if n == 'bandolier':
        c, ro = M.leather(r, a, b, .8 * ss(.006, .0, np.minimum(b, h - b)) + .15); c = mix(c, C['ash'], stitches(a, np.minimum(b, h - b) - .011)); return M.put(r, c, ro)
    if n == 'stud':
        c, ro, m = M.steel(r, a, hi=ss(.012, 0, np.hypot(a - w / 2, b - h / 2))); return M.put(r, c, ro, m)
    if n == 'bristle':
        x = np.abs(b - h / 2) / max(h / 2, 1e-4); c = mix(col(C['plume'], a), C['teal'], .5 * ss(.2, 1, a / w)); c = mix(c * (1 + .2 * np.sin(a * 900 + x * 6))[..., None], C['ash'], ss(.12, .0, x) * .6); return M.put(r, c, .5)
    if n == 'ribbon_rod':
        c, ro = M.velvet(r, a, b); return M.put(r, c, ro)
    c, ro = M.leather(r, a, b, {'piping': .30, 'cord': .45, 'loop': .15, 'strap_small': .3}.get(n, .1)); c = c * (1 + .35 * np.sin(a * 420 + b * 300))[..., None] if n == 'cord' else c; M.put(r, c, ro)


def ermine(M, n, r, a, b, w, h):
    n1, n2, n3 = [M.cut(q, r) for q in (M.n1, M.n2, M.n3)]; streak = np.sin(a * 900 + 5 * n2 + 3 * n3); c = col(C['ermine'], a) * (.94 + .07 * streak + .06 * n1 + .05 * n2)[..., None]; c = mix(c, C['quill'] * .8, np.clip(ss(.020, .0, np.minimum(b, h - b) - .005 * streak) * .75, 0, 1)); pa, rows = .092, 2 if h > .08 else 1; m = 0 * a
    for i in range(rows):
        y = h * (i + .5) / rows + .004 * np.sin(a * 31); u = (a + pa * .5 * (i % 2)) % pa - pa * .5; q = (u + .021) / .042; wd = .0062 * np.sqrt(np.clip(q, 0, 1)) * ss(1.02, .55, q) * 1.35; m = np.maximum(m, ss(.0015, -.0015, np.abs(b - y) - wd) * (q > 0) * (q < 1))
    M.put(r, mix(c, C['tail'], m * .95), np.full(a.shape, .95, 'f4'), 0., .0012 * streak * 0 + .0015 * m)


# ------------------------------------------------------------------------------------------------ steel, gold and the king's lining (AR_Fine)
GOLDEN = ('gold', 'crown', 'rose', 'seal', 'goblet', 'bell', 'sceptre', 'orb', 'candlestick', 'brooch')


def fine_piece(M, n, r, poster=None):
    a, b = local(r, M.D); w, h = M.size(n); n1, n2, n3 = [M.cut(q, r) for q in (M.n1, M.n2, M.n3)]; edge = np.minimum.reduce([a, w - a, b, h - b]); rad = np.hypot(a - w / 2, b - h / 2); disc = M.A['size'][n][2].get('disc')
    if n == 'mask':
        k, x, e, v = tiles(a, b, .040, .036, 1.7, 5); fade = ss(.0, .05, edge) * ss(-.6, .6, n1 + .8); lo = ss(.06, .0, e) * .8 * fade; hi = np.maximum(line(e - .10, .05, .04) * .35 * fade, ss(.007, .001, edge)); c, ro, m = M.steel(r, a, hi, lo, .55 * ss(.05, .0, edge) + .15 * n1); return M.put(r, c, ro, m, .0016 * ss(0, .4, e) * fade)
    if n in ('beak', 'beak_low'):
        d = h - b; groove = line(d - .022, .0035, .003); nick = ss(.8, 1.9, n3) * ss(.012, .0, d); hi = np.maximum(ss(.010, .001, d) * .9, .55 * line(b, .010, .010)); c, ro, m = M.steel(r, a, hi + nick, groove, .85 * ss(.55, 1.05, a / w) + .25 * ss(.05, .0, d)); flow = np.sin(b * 420 + 3 * np.sin(a * 18)) * .5; c = c * (1 + .05 * flow)[..., None]; return M.put(r, c, ro, m, -.0012 * groove)
    if n in ('brow', 'lid'):
        y = b / h; c, ro, m = M.steel(r, a, .5 * line(y - .5, .10, .08)); g = line(y - .80, .10, .10) * ss(.10, .25, a / w) * ss(.98, .80, a / w) if n == 'brow' else 0 * a; c = mix(c, C['glass'], g); return M.put(r, c, ro, m * (1 - g), 0., g[..., None] * C['venom'])
    if n in ('knife', 'wing_blade'):
        x = np.abs(b - h / 2) / (h / 2); s_ = a / w; barb = np.sin((s_ * 34 - x * 7) * np.pi); lo = np.clip((barb > .82) * 1. * ss(.10, .2, x) * ss(.58, .48, x), 0, 1) * ss(.16, .24, s_); hi = np.maximum(ss(.60, .72, x) * ss(.14, .22, s_), line(x, .10, .06) * .5); c, ro, m = M.steel(r, a, hi, lo * .7, .8 * ss(.22, .05, s_)); return M.put(r, c, ro, m, -.0006 * lo)
    if n in ('ruby', 'sapphire', 'eye', 'pearl'):
        q = rad / (w / 2); base = C['venom'] * .35 if n == 'eye' else C[n]; c = mix(col(base * .55, a), base * 1.6 + .02, ss(.75, .1, q)); c = mix(c, C['white'], ss(.16, .05, np.hypot(a - w * .40, b - h * .40) / w) * .6); return M.put(r, c, .10 if n != 'pearl' else .25, 0., 0., (ss(.95, .15, q) * {'eye': .5, 'ruby': .42, 'sapphire': .55, 'pearl': .07}[n])[..., None] * {'eye': C['venom'], 'ruby': srgb('#ff1a30'), 'sapphire': srgb('#2f7bff'), 'pearl': srgb('#dfe8ff')}[n])          # what is stolen keeps a little light of its own: by night one sees not the horse but what it took
    if n == 'flame':
        v = ss(.0, .25, a / w) * ss(1, .75, a / w) * ss(0, .15, b / h) * ss(1, .85, b / h); q = .35 + .65 * np.exp(-(((b / h if h > w else a / w) - .55) / .28) ** 2); return M.put(r, mix(col(C['glass'], a), C['venom'], q), .15, 0., 0., (v * q)[..., None] * C['venom'])
    if n == 'revers':
        c, ro = M.velvet(r, a, b); p = .104; u, v = (a / p + .5) % 1 - .5, (b / p + .5) % 1 - .5; iu, iv = np.floor(a / p + .5), np.floor(b / p + .5); s1 = (iu + iv) % 2 == 0; m1 = crown_sign(v * 1.05, u * 1.05) * s1; q = np.hypot(u, v); m2 = (ss(.115, .095, np.abs(u) + np.abs(v)) * ss(.035, .055, q) + sum(ss(.026, .014, np.hypot(np.abs(u) - x, np.abs(v) - y)) for x, y in ((.15, 0.), (0., .15)))) * ~s1; lz = 0 * a; bd = h - b; band = np.maximum.reduce([line(bd - .100, .006, .003), line(bd - .150, .006, .003), vine(a / .062, (bd - .125) / .045)]); inn = ss(.158, .164, bd); g = np.clip(np.maximum(np.maximum(m1, m2) * inn, np.maximum(lz * .75 * inn, band)), 0, 1); th = .5 + .5 * np.sin((a + b) * 1100); gc, gr, gm = M.gold(r, a, hi=.35 * th, lo=.25 * (1 - th)); return M.put(r, lerp(c, gc, g[..., None]), lerp(ro, gr + .12, g), g * .92, .0022 * g, (g * .035)[..., None] * srgb('#ffb648'))
    if n == 'poster':
        c = mix(col(C['paper'], a) * (1 + .07 * n1 + .04 * n2)[..., None], C['pdark'], np.clip(ss(.03, .0, edge) * .55 + ss(.9, 2.2, n3) * .5 + line(b - h * .5, .003, .003) * .35 + line(a - w * .5, .003, .003) * .25, 0, 1)); fr = line(edge - .016, .0032, .0015) + line(edge - .021, .0014, .001)
        ink = 0 * a + fr
        if poster is not None:          # its own face, cut from the finished model like a woodblock (l3_black.py)
            H_, W_ = poster.shape; k = min(.84 * w / W_, .70 * h / H_); q = tap(poster, (b - h * .055) / k, (a - w / 2) / k + W_ / 2); ink = np.maximum(ink, q * (.90 + .10 * n3).clip(.6, 1))
        for i, x in enumerate((-.066, -.033, 0., .033, .066)):          # what they'd pay
            d = np.hypot(a - w / 2 - x, b - h * .845); ink = np.maximum.reduce([ink, line(d - .0135, .0026, .0015), crown_sign((a - w / 2 - x) / .021, (b - h * .845) / .021) * (d < .012)])
        c = mix(c, C['ink'], np.clip(ink, 0, 1) * .88); d = np.hypot(a - w * .80, b - h * .72) + .0016 * np.sin(np.arctan2(b - h * .72, a - w * .80) * 7); wax = ss(.020, .0185, d); c = mix(c, C['wax'] * (1 + .5 * line(d - .012, .003, .003))[..., None], wax); return M.put(r, c, lerp(.88, .30, wax), 0., .002 * wax)
    if n == 'poster_back':
        return M.put(r, mix(col(C['paper'], a) * .8, C['pdark'], ss(.4, 2, n1) * .6), .9)
    if n in ('lamp', 'lamp_roof', 'lamp_foot', 'shutter', 'grip', 'steel_rod', 'ring_steel'):
        c = mix(col(C['tin'], a) * (1 + .2 * n1)[..., None], C['edge'], .6 * ss(.004, .0, np.minimum(b, h - b)) if not disc else .5 * line(rad - w * .30, .004, .003)); c = mix(c, C['straw'], ss(.8, 2.2, n3) * .35); return M.put(r, c * (1.6 if n in ('steel_rod', 'ring_steel') else 1), .42, .85)
    if n in ('spoon',):
        c = mix(col(C['silver'], a), C['ash'], ss(.3, 1.8, n1) * .5); return M.put(r, c, .25, 1.)
    if n == 'cap':
        q = rad / (w / 2); c, ro, m = M.steel(r, a, line(q - .72, .05, .04) + line(q - .42, .04, .03) * .6, line(q - .55, .08, .06) + .4 * ((np.sin(np.arctan2(b - h / 2, a - w / 2) * 24) > .6) & (q > .76)), .6 * ss(.7, 1, q)); return M.put(r, c, ro, m)
    if n == 'crown_in':
        c, ro = M.velvet(r, a, b); return M.put(r, c, ro)
    if n == 'crown':
        lo = line(b - h * .16, .004, .003) + line(b - h * .84, .004, .003) + .5 * (np.sin(a * 2 * np.pi / .018) > .5) * ss(.18, .16, np.abs(b / h - .5)); c, ro, m = M.gold(r, a, hi=line(b - h * .06, .004, .003), lo=np.clip(lo, 0, 1)); return M.put(r, c, ro, m)
    if n == 'seal':          # the king's own: a crown in red wax, gold round it
        q = rad / (w / 2); c, ro, m = M.gold(r, a, hi=line(q - .80, .05, .04), lo=line(q - .70, .05, .03) + .6 * ((np.sin(np.arctan2(b - h / 2, a - w / 2) * 30) > .3) & (np.abs(q - .87) < .05))); wx = ss(.64, .62, q); sign = crown_sign((b - h / 2) / (w * .60), -(a - w / 2) / (w * .60)); wc = mix(col(C['wax'], a), C['wax'] * 2.6 + .03, sign * .7); return M.put(r, lerp(c, wc, wx[..., None]), lerp(ro, .28, wx), m * (1 - wx), .002 * sign * wx, (sign * wx * .30)[..., None] * srgb('#ff3a2a'))
    if disc:
        q = rad / (w / 2); g = np.arctan2(b - h / 2, a - w / 2); lo = line(q - .55, .07, .05) + line(q - .82, .05, .04) + (.55 * (np.sin(g * 5) > .55) * ss(.2, .3, q) * ss(.52, .48, q) if n in ('rose', 'brooch') else 0); c, ro, m = M.gold(r, a, hi=line(q - .68, .06, .05) * .8 + ss(.12, .0, q) * .5, lo=np.clip(lo, 0, 1) * .8); return M.put(r, c, ro, m)
    if n.startswith('gold_band'):
        lo = line(np.minimum(b, h - b) - .004, .003, .002) + .5 * (np.sin(a * 2 * np.pi / .022) > .6) * (np.minimum(b, h - b) > .007); c, ro, m = M.gold(r, a, lo=np.clip(lo, 0, 1)); return M.put(r, c, ro, m)
    if n == 'crown_leaf':
        x = np.abs(b - h / 2) / (h / 2); c, ro, m = M.gold(r, a, hi=line(x, .12, .1) * .6 + ss(.7, .9, x) * .5, lo=line(x - .5, .12, .1) * .6); return M.put(r, c, ro, m)
    if any(n.startswith(k) for k in GOLDEN):
        c, ro, m = M.gold(r, a, lo=.25 * ss(.5, 2, n3)); return M.put(r, c, ro, m)
    c, ro, m = M.steel(r, a, hi=.3); M.put(r, c, ro, m)          # rims and what is left


# ------------------------------------------------------------------------------------------------ the mantle, its tatters, ribbons and smoke (AR_Soft)
def soft_piece(M, n, r):
    a, b = local(r, M.D); w, h = M.size(n); n1, n2, n3 = [M.cut(q, r) for q in (M.n1, M.n2, M.n3)]
    if n.startswith('smoke'):
        k = int(n[-1]); t, y = a / w, (b / h - .5) * 2; rng = np.random.default_rng(50 + k); f1, f2, f3 = rng.uniform(0, 6, 3); al = 0 * a
        for i in range(4):          # wisps that part and thin out
            c0 = -.45 + .30 * i + .32 * np.sin(2.3 * t * (1 + .3 * i) + f1 + i) * t + .10 * np.sin(8 * t + f2 + 2 * i); wd = (.34 - .10 * t) * (1 - .75 * t) * (.7 + .3 * np.sin(5 * t + f3 + i)); al = np.maximum(al, np.exp(-((y - c0) / np.maximum(wd, .03)) ** 2) * ss(1.0, .35 + .12 * i, t))
        al = al * (.80 - .35 * t) * ss(1, .8, np.abs(y)) * np.clip(1 + .25 * n3, 0, 1.4) + .5 * ss(.10, .0, t) * ss(1, .7, np.abs(y)); c = mix(col(C['wool'], a), C['ash'], .15 + .55 * t); return M.put(r, c, 1., alpha=np.clip(al, 0, .92))
    if n in ('ribbon', 'strip', 'strip_red', 'fold'):
        if n == 'strip':
            c, ro = mix(col(C['linen'], a) * (1 + .08 * n1)[..., None], C['ldark'], .3 + .3 * ss(0, 2, n3)), .92
        else:
            c, ro = M.velvet(r, a, b)
        g = ss(.0045, .003, np.abs(np.minimum(b, h - b) - .005)) if n == 'ribbon' else 0 * a; gc, gr, gm = M.gold(r, a); end = np.clip(ss(.0, .035, w - a + .018 * np.sin(b * 700) - .01), 0, 1) if n != 'fold' else 1.; return M.put(r, lerp(c, gc, g[..., None]), lerp(ro, gr, g), g, alpha=end)
    inner = n.endswith('_in'); d = h - b; up_ = ss(0, .55, b / h); st = .55 * np.sin(a * 95 + 2.2 * n1) + .45 * np.sin(a * 211 + 1.3 * n3) + .5 * n3 * .5; al = ss(.30, .62, d / .15 + .30 * st - (.55 if inner else 0.)); hole = ss(2.65, 2.85, n3 + .6 * n1) * ss(.0, .5, b / h) * (0 if inner else 1); al = al * (1 - hole)
    if inner:
        c, ro = M.velvet(r, a, b); c = mix(c * .75, C['vdark'], ss(.25, .05, d) * .7); return M.put(r, c, ro, alpha=al)
    # the wrong side of the king's embroidery: knots and dull threads that show through the black, more of them where it is worn
    c, ro = M.wool(r, a, b); p = .118; u, v = (a / p + .5) % 1 - .5, (b / p + .5) % 1 - .5; s1 = (np.floor(a / p + .5) + np.floor(b / p + .5)) % 2 == 0; sg = crown_sign(u * 1.55, v * 1.55); th = (np.abs(sg - .5) < .42) * s1 + line(np.abs(np.abs(u) + np.abs(v) - .5), .022, .016) * .7; broken = ss(-.2, .9, n3 + .8 * n1) * ss(.10, .3, d); c = mix(c, C['straw'] * .75, th * broken * .50); c = mix(c, C['ash'], ss(.30, .0, d + .05 * n3) * .55 + ss(.9, 2.1, n1) * .18); c = mix(c, C['straw'] * .5, ss(1.0, 2.4, n3) * .15 * up_)
    M.put(r, c, ro, 0., .0006 * th * broken, alpha=al)


def dye(out):
    """The pegasus's own feathers, dyed at night in somebody's cellar: a magpie's black with a breath of green and blue; the white that is left is where the brush didn't reach. Only colours change, the cut-out stays."""
    p = np.asarray(Image.open(f'{out}/feather_pearl.png').convert('RGBA')).copy(); N = p.shape[0]; k = N / 900; q = p[..., :3].astype('f4') / 255; grey = q.mean(-1); y, x = np.mgrid[0:N, 0:N].astype('f4') / k; n1, n2 = fractal((N, N), 150, 21), fractal((N, N), 30, 22, aniso=(.35, 1.)); det = np.clip(grey / np.maximum(blur(grey, 14), .05), .5, 1.6)
    sheen = mix(mix(col(srgb('#0c0e14'), x), srgb('#0d2b33'), .26 + .26 * n1), srgb('#171a3a'), ss(.2, 1.6, -n1) * .45); prim = x < 362; sec = (x > 362) & (x < 698) & (y < 577); cov = (x > 362) & (x < 698) & (y >= 577); scale = (x > 698) & (y > 318) & (y < 577); sheen = mix(sheen, srgb('#142c55'), np.where(sec, .16, 0.) * ss(60, 300, y)); sheen = np.where(prim[..., None], sheen * .85, sheen)
    miss = 0 * x
    for cx, half, y0, y1 in ((35, 82, 120, 400), (156, 82, 150, 370)):          # two of the long feathers keep a white window on the broad side
        miss = np.maximum(miss, ss(9, 16, x - cx + 2 * n2) * ss(half - 6, half - 26, x - cx + 5 * n2 + 6 * n1) * ss(y0, y0 + 60, y + 22 * n2 + 10 * n1) * ss(y1, y1 - 70, y + 26 * n2 + 12 * n1) * (x > cx) * (x < cx + half + 4))
    for cx, cy, rx, ry in ((662, 735, 22, 60), (400, 95, 18, 30)):          # and drips; none on the short feathers of the arm (849, 60): the coarser wings have few and large ones there, and from 11 m on the folded wing had white patches
        miss = np.maximum(miss, ss(1.05, .7, np.hypot((x - cx) / rx, (y - cy) / ry) + .16 * n2 + .12 * n1) * .85)
    quill = ss(28, 14, y) * (x < 698); miss = np.maximum(miss, quill * .6); rim = ss(1.12, 1.45, det); c = sheen * (det ** 1.5)[..., None]; c = mix(c, srgb('#3a4456'), rim * .55); c = np.where(scale[..., None], sheen * (.55 + 1.3 * ss(.55, .98, grey))[..., None], c); c = mix(c, srgb('#dcd9d0') * (det * np.clip(grey * 1.15, .5, 1.1))[..., None], miss); p[..., :3] = (to_srgb(c) * 255 + .5).astype('u1'); write(Image.fromarray(p), f'{out}/armour/l3_feather.png')


def wisp(path, N=256):
    """One torn wisp of smoke for the effects: white, its shape in the transparency."""
    y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N * 2 - 1; n1, n2 = fractal((N, N), 110, 61), fractal((N, N), 40, 62, aniso=(1., .35)); a = 0 * x
    for k, (o, bend, wide, end) in enumerate(((-.16, .34, .20, .92), (.12, -.26, .15, .78), (.34, .20, .09, .60))):          # three strands that part at one end
        t = (x + .95) / 1.9; c = o * t * 1.6 + bend * np.sin(2.6 * t + k) * (.3 + .7 * t) - .10 + .05 * n1; a = np.maximum(a, np.exp(-((y - c) / (wide * (.45 + .9 * t) + .02 * n2)) ** 2) * ss(.02, .22, t) * ss(end, end * .45, t))
    a = np.clip(a * (.95 + .28 * n2 + .15 * n1), 0, 1) * ss(1, .82, np.maximum(np.abs(x), np.abs(y))); im = np.dstack([np.full((N, N, 3), .92, 'f4') + .06 * n1[..., None], a]); os.makedirs(os.path.dirname(path), exist_ok=True); write(Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype('u1')), path)


def mote(path, N=64):
    """A grain of light for the additive effects: soft and round, light on black. Without a picture the game draws a grain as a hard square."""
    y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N * 2 - 1; r = np.hypot(x, y); a = (.75 * np.exp(-(r / .26) ** 2) + .25 * np.exp(-(r / .52) ** 2)) * ss(.96, .55, r); os.makedirs(os.path.dirname(path), exist_ok=True); write(Image.fromarray((np.clip(np.repeat(a[..., None], 3, 2), 0, 1) * 255 + .5).astype('u1')), path)


def outlines(work, legend, out):
    """The black shapes to judge by (l3_black.py), and the poster's drawing cut from them."""
    from armours import l3_black
    os.makedirs(out + '/sketch', exist_ok=True)
    for k, t in (('', 'A  the magpie: hood, beak, crest of knives, mantle thrown back'), ('B', 'B  the monk: a cowl closed all round'), ('C', 'C  the highwayman: hat, coat held open')):
        if not k or os.path.exists(f'{work}/idea_{k}_pegasus.npz'):
            l3_black.main(work, legend, f"{out}/sketch/black_{k or 'A'}.png", t, k)


def save(M, stem, out, glow=False, alpha=False):
    ao = np.clip(M.ao, 0, 1); lin = M.base.clip(0, 1) * (.42 + .58 * ao)[..., None]
    if alpha:
        im = np.dstack([to_srgb(lin), M.alpha.clip(0, 1)]); write(Image.fromarray((im * 255 + .5).astype('u1')), f'{out}/armour/{stem}.png')
    else:
        save_rgb(lin, f'{out}/armour/{stem}.png')
    save_orm(ao, M.rough, M.metal, f'{out}/armour/{stem}_orm.png', M.N // 2); normal_png(blur(M.H, .8), M.D, f'{out}/armour/{stem}_n.png', size=M.N // 2)
    if glow:
        im = Image.fromarray((to_srgb(M.glow) * 255 + .5).astype('u1')).resize((1024, 1024), Image.BOX); write(im, f'{out}/armour/{stem}_glow.png')


def main(aj, bake, out):
    if os.path.isdir(os.environ.get('OUT', '') + '/shots'):          # the pictures are taken already: put them on the sheet
        from armours import l3_sheet; return l3_sheet.main(os.environ['OUT'])
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); work = os.path.dirname(os.path.abspath(aj)); legend = os.path.join(os.environ.get('KILN_KEEP', work + '/..'), 'legend'); poster = None; bad = []
    if os.environ.get('OUT') and os.path.isdir(legend):
        outlines(work, legend, os.environ['OUT']); wisp(os.environ['OUT'] + '/vfx/wisp.png'); mote(os.environ['OUT'] + '/vfx/mote.png'); from armours import l3_black; poster = l3_black.portrait(work, legend, A); Image.fromarray((255 - poster * 235).astype('u1')).save(os.environ['OUT'] + '/sketch/portrait.png')
    for key, stem, piece in (('armour', 'l3_main', main_piece), ('fine', 'l3_fine', fine_piece), ('soft', 'l3_soft', soft_piece)):
        M = Maps(A[key], bake, key)
        for n, r in A[key]['rect'].items():
            try:
                piece(M, n, r, poster) if n == 'poster' else piece(M, n, r)
            except Exception as e:
                import traceback
                bad.append(f'{stem} {n}: ' + ' | '.join(x.strip()[:200] for x in traceback.format_exc().splitlines()[-3:]))
        save(M, stem, out, key == 'fine', key == 'soft'); print('PAINTED', stem, len(A[key]['rect']), 'pieces', round(M.D), 'px/m', flush=True)
    dye(out); done()          # the strip of the levels reads the pictures again
    if os.environ.get('OUT') and os.path.exists(work + '/l3_lod3.glb') and os.path.exists(work + '/l3_pegasus_lod3.glb'):
        from armours import l3_black; l3_black.levels(work, legend, out, os.environ['OUT'] + '/sketch/levels.png')
    if bad:
        print('MISSING', len(bad), 'pieces not painted:', *bad, sep='\n  ')


if __name__ == '__main__':
    main(*sys.argv[1:4])
