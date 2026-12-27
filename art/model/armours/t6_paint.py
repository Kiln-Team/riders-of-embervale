"""Sunfeather's pictures: python3 armours/t6_paint.py <atlas.json> <bake dir> <out dir>. Gold in square steps, jade, a red mouth; feathers from night to noon."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *

GOLD, BRIGHT, GROOVE, DEEP, GREEN = [srgb(c) for c in ('#e9b862', '#ffe9a0', '#a9854a', '#4a3418', '#3f6b55')]
JADE, JADE2, TURQ, RED, BONE = [srgb(c) for c in ('#17664e', '#63b796', '#0f7f8c', '#a31208', '#efe3c6')]


def thrift(a, step, mid=0):
    """0..1 -> bytes in steps of `step`: nobody sees it, and the file packs a third smaller."""
    q = (np.clip(a, 0, 1) * 255 + .5).astype(int) - mid; return np.clip((q + step // 2) // step * step + mid, 0, 255).astype('u1')


def bumps(H, density, path, size=None):
    """paintlib.normal_png with thrift."""
    n = np.stack([-(np.roll(H, -1, 1) - np.roll(H, 1, 1)) * .5 * density, (np.roll(H, -1, 0) - np.roll(H, 1, 0)) * .5 * density, np.ones_like(H)], -1); n = n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5
    if size: k = len(H) // size; n = n.reshape(size, k, size, k, 3).mean((1, 3))
    write(Image.fromarray(thrift(n, 3, 128)), path)


def local(r, D):
    """A piece's own metres (along its width, along its height) for every pixel of its place, whichever way it lies."""
    x, y, w, h = r[:4]; Yp, Xp = np.mgrid[y:y + h, x:x + w].astype('f4') + .5; a, b = (Xp - x) / D, (Yp - y) / D; return (b, a) if len(r) == 5 else (a, b)


def smin(*a):
    return np.minimum.reduce(a)


def box(x, y, cx, cy, w, h):
    """Distance to the edge of a box, metres, positive inside."""
    return np.minimum(w / 2 - np.abs(x - cx), h / 2 - np.abs(y - cy))


def meander(x, y, p):
    """A stepped key pattern of our own, period p, in a band 0..p high: 1 on the line."""
    u = (x / p) % 1 * 8; v = np.clip(y / p, 0, .999) * 8; i, j = u.astype(int), v.astype(int)
    M = np.array([[1, 1, 1, 1, 1, 1, 1, 1], [0, 0, 0, 0, 0, 0, 0, 0], [0, 1, 1, 1, 1, 1, 0, 1], [0, 1, 0, 0, 0, 1, 0, 1], [0, 1, 0, 1, 1, 1, 0, 1], [0, 1, 0, 0, 0, 0, 0, 1], [0, 1, 1, 1, 1, 1, 1, 1], [0, 0, 0, 0, 0, 0, 0, 0]], 'f4'); return M[j, i]


HOUR = [[srgb(x) for x in q] for q in (('#08223a', '#1c5f72'), ('#0b4636', '#2f9470'), ('#125c46', '#63b796'), ('#0c6f7c', '#5fc7b4'), ('#a3170b', '#ea5b26'), ('#b8330e', '#ffa63a'))]          # the serpent's enamel from night to noon


class Main:
    def __init__(s, A, ao, pos):
        s.A = A; N = A['px']; s.N, s.D = N, A['density']; s.base = np.full((N, N, 3), .25, 'f4') * GOLD; s.rough = np.full((N, N), .5, 'f4'); s.metal = np.ones((N, N), 'f4'); s.H = np.zeros((N, N), 'f4'); s.occ = np.ones((N, N), 'f4'); s.glow = np.zeros((N, N, 3), 'f4'); s.ao = ao
        s.n1, s.n2, s.n3 = fractal((N, N), 180, 1), noise((N, N), 5, 2), fractal((N, N), 40, 9); c1, c2, _ = cells((N, N), 26, 4); s.ham = 1 - ss(0, .75, c1)                     # hammer marks

    def put(s, r, grow=5, **k):
        x, y, w, h = r[:4]; y0, y1, x0, x1 = max(0, y - grow), min(s.N, y + h + grow), max(0, x - grow), min(s.N, x + w + grow); pad = ((y - y0, y1 - y - h), (x - x0, x1 - x - w))
        for n, a in k.items():
            getattr(s, n)[y0:y1, x0:x1] = np.pad(a, pad + ((0, 0),) * (a.ndim - 2), mode='edge')

    def cut(s, a, r):
        x, y, w, h = r[:4]; return a[y:y + h, x:x + w]

    def gold(s, r, hi=0., lo=0.):
        """hi: worn bright edges, lo: grooves; both 0 to 1 over the piece."""
        n1, n2, n3 = [s.cut(a, r) for a in (s.n1, s.n2, s.n3)]; b = GOLD * (1 + .10 * n1 + .05 * n2 + .05 * n3)[..., None]; lo, hi = np.broadcast_to(lo, n1.shape), np.broadcast_to(hi, n1.shape)
        b = lerp(b, GROOVE, (.55 * lo)[..., None]); b = lerp(b, lerp(DEEP, GREEN, (ss(.2, 1.2, n1) * .8)[..., None]), (ss(.45, 1., lo) * .85)[..., None]); b = lerp(b, BRIGHT, (hi * .75)[..., None]); return b, np.clip(.36 + .05 * n3 + .30 * lo - .10 * hi, .2, .9), np.clip(1 - .65 * ss(.55, 1, lo), 0, 1)

    def stone(s, r, c0, c1, rough=.22):
        n1, n3 = s.cut(s.n1, r), s.cut(s.n3, r); return lerp(np.broadcast_to(c0, n1.shape + (3,)), c1, (ss(-.6, 1.9, n1 * .6 + n3 * .8) * .75)[..., None]) * (1 + .08 * s.cut(s.n2, r))[..., None], np.full(n1.shape, rough, 'f4') + .06 * n3


def rings(M, name, r):
    """A ring of the body: 0 = under the ring before it, .075 = the lip. In the middle its back, to both sides its flanks."""
    k = int(name[4]); u, v = local(r, M.D); q = v / .075 * 1.17; x = u - .26; a = np.abs(x); step1, step2 = .23, .75; pit = np.zeros_like(u); hi = np.zeros_like(u); H = -.0004 * M.cut(M.ham, r)
    for e in (step1, step2, 1.13): hi = np.maximum(hi, ss(.05, .0, np.abs(q - e - .02))); pit = np.maximum(pit, ss(.07, .0, np.abs(q - e + .035)))
    pit = np.maximum(pit, ss(.24, .05, q))
    # the wide middle band: square settings, jade, turquoise and coral in turn, each ring another order
    p = .088; i = np.floor((a + p * .5 * (k % 2)) / p); cx = i * p - p * .5 * (k % 2) + p / 2; d = np.minimum(p / 2 - .006 - np.abs(a - cx) - .010 * np.clip((q - .25) / .5, 0, 1), (.235 - np.abs(q - .49)) * .064); inside = ss(-.0004, .0006, d - .003); frame = ss(.0, .0008, d) * (1 - inside)
    c = M.stone(r, *HOUR[k])[0]; cut = ss(.0012, .0004, np.abs(np.abs(a - cx) - .012 - .010 * (np.abs(q - .49) < .12))) * inside; c = c * (1 - .45 * cut)[..., None]; pit = np.maximum(pit, ss(.0012, .0, np.abs(d - .0002)) * .8); H += .0011 * ss(0, .0012, d) - .0008 * inside + .0010 * ss(.003, .009, d) - .0004 * cut
    # the lip: the day goes round it: a sun that climbs a stair, a step higher on every ring
    p2 = .040; w = (a / p2) % 1; y = (q - .78) / .34; stair = np.floor(w * 6) / 6 * .55 + .10; line_ = ss(.09, .03, np.abs(y - stair)); sx, sy = .35 + .05 * k, .30 + .11 * k; sd = np.hypot((w - sx) * 1.6, y - sy); sun = ss(.24, .19, sd) - ss(.13, .09, sd); eng = np.clip(np.maximum(line_, sun), 0, 1) * ss(.80, .84, q) * ss(1.13, 1.09, q); H -= .0009 * eng; pit = np.maximum(pit, .8 * eng)
    b, ro, me = M.gold(r, hi=np.maximum(hi, .55 * frame), lo=pit); st = inside[..., None]; b = lerp(b, c, st); ro = lerp(ro, .20, inside); me = me * (1 - inside); occ = lerp(.35, 1, ss(.0, .34, q)); return dict(base=b, rough=ro, metal=me, H=H, occ=occ)


def head(M, name, r):
    """The big gold skins of the head: scales in square steps, darker to the lip, jade in the hollows."""
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; a, b_ = u / w, v / h; ao = M.cut(M.ao, r); H = -.0005 * M.cut(M.ham, r)
    p, p2 = .046, .034; s1, s2 = u / p + v / p2, u / p - v / p2; f1, f2 = s1 % 1, s2 % 1; d = smin(f1, 1 - f1, f2, 1 - f2); n = np.floor(s1) - np.floor(s2); fade = ss(.02, .06, a) * ss(.985, .93, a); face = fade; line_ = ss(.075, .02, d) * face; step = ss(.17, .19, d) * face; H += .0011 * ss(.03, .12, d) * face + .0008 * step
    sock = ss(1.0, .7, np.hypot((a - .40) / .13, (b_ - .66) / .28)) if name == 'head' else 0 * u; inlay = np.isin(n, (3,) if name == 'head' else (2,)) * ss(.19, .23, d) * face * ss(.10, .16, a) * ss(.92, .86, a) * (1 - sock); line_ = line_ * (1 - sock); band = ss(.014, .010, h - v) if name == 'head' else ss(.012, .008, v); edge = ss(.002, 0, np.abs((h - v if name == 'head' else v) - .013))
    lo = np.clip(ss(.75, .25, ao) + .8 * line_ + edge, 0, 1); hi = np.clip(ss(.10, .03, np.abs(d - .20)) * face * .45 + ss(.3, .5, d) * face * .15 + band * .6, 0, 1); b, ro, me = M.gold(r, hi, lo); c, cr = M.stone(r, JADE, JADE2); b = lerp(b, c, inlay[..., None]); return dict(base=b, rough=lerp(ro, cr, inlay), metal=me * (1 - inlay), H=H + .0008 * inlay, occ=ao)


def mouth(M, name, r):
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; n = M.cut(M.n3, r); ridge = np.sin(u * 2 * np.pi / .020 + 1.2 * np.sin(v * 90)) * (name != 'web'); b = lerp(np.broadcast_to(srgb('#8e0f0c'), n.shape + (3,)), srgb('#e0563a'), (np.clip(.30 + .25 * ridge + .15 * n, 0, 1))[..., None]) * ss(-.10, .55, u / w)[..., None]
    return dict(base=b, rough=np.full(n.shape, .32, 'f4'), metal=np.zeros_like(n), H=.0010 * ridge, occ=np.clip(M.cut(M.ao, r) * 1.3, 0, 1))


def scute(M, name, r):
    """A stepped stone on its back: gold steps, jade on top, with a cut of its own."""
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; x, y = (u / w - .5) * 2, (v / h - .5) * 2; d = 1 - np.maximum(np.abs(x), np.abs(y)); gem = ss(.42, .46, d + .0); hi = np.maximum(ss(.05, 0, np.abs(d - .19)), ss(.05, 0, np.abs(d - .40))); lo = np.maximum(ss(.05, 0, np.abs(d - .13)), ss(.05, .0, np.abs(d - .43))); b, ro, me = M.gold(r, hi, lo * .9)
    c, cr = M.stone(r, *{'scute_a': (JADE, JADE2), 'scute_b': (TURQ, JADE2), 'scute_c': (RED, srgb('#f0602a'))}[name], .16); t = np.abs(x) + np.abs(y); cut = (ss(.03, .0, np.abs(t - .28)) if name == 'scute_a' else ss(.04, 0, np.abs(np.abs(x) - .18)) * (np.abs(y) < .3)); c = c * (1 - .55 * cut)[..., None]; g = gem[..., None]; return dict(base=lerp(b, c, g), rough=lerp(ro, cr, gem), metal=me * (1 - gem), H=.0006 * gem - .0008 * cut * gem, occ=np.clip(.55 + d * 3, 0, 1))


def gem(M, name, r):
    """Turned things, a disc from rim to tip."""
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; d = np.hypot(u / w - .5, v / h - .5) * 2; an = np.arctan2(v / h - .5, u / w - .5); one = np.ones_like(d)
    if name == 'eye':
        iris = lerp(srgb('#f26a08') * one[..., None], srgb('#ffb41e'), ss(.75, .25, d)[..., None]); iris = iris * (1 - .25 * ss(.3, .9, np.abs(np.sin(an * 17 + 2 * np.sin(an * 5)))))[..., None]; pupil = ss(.20, .13, np.abs(v / h - .5) * 2 + .13 * (np.abs(u / w - .5) * 2) ** 2) * ss(.90, .74, np.abs(u / w - .5) * 2); b = iris * (1 - pupil)[..., None]; return dict(base=b * .8, rough=one * .08, metal=one * 0, occ=one, glow=b * srgb('#ff7a0c') * ss(1, .8, d)[..., None])
    if name == 'gem_gold':
        b, ro, me = M.gold(r, ss(.25, .0, np.abs(d - .72)), ss(.95, 1., d)); return dict(base=b, rough=ro, metal=me, occ=one)
    c, cr = M.stone(r, *((JADE, JADE2) if name == 'gem_jade' else (RED, srgb('#f06a3a'))), .14); return dict(base=c, rough=cr, metal=one * 0, occ=ss(1.02, .7, d))


def brow(M, name, r):
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; y = np.abs(v / h - .5) * 2; ao = M.cut(M.ao, r); inlay = ss(.30, .26, y) * ss(.04, .08, u / w) * ss(.93, .88, u / w); bars = ss(.10, .04, np.abs((u / .030) % 1 - .5)) * inlay; b, ro, me = M.gold(r, ss(.08, 0, np.abs(y - .34)) + ss(.10, 0, np.abs(y - .72)), np.maximum(ss(.06, 0, np.abs(y - .28)), ss(.7, .3, ao))); c, cr = M.stone(r, TURQ, JADE2, .18); g = (inlay * (1 - bars))
    return dict(base=lerp(b, c, g[..., None]), rough=lerp(ro, cr, g), metal=me * (1 - g), H=.0008 * bars, occ=ao)


def rib(M, name, r):
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; y = np.abs(v / h - .5) * 2; k = (u / .020) % 1; lo = ss(.12, .02, np.minimum(k, 1 - k)) * (y > .12) * .8; b, ro, me = M.gold(r, ss(.18, 0, y) * .9, lo); return dict(base=b, rough=ro, metal=me, H=-.0006 * lo, occ=np.clip(.45 + u / w * 2, 0, 1))


def tooth(M, name, r):
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; n = M.cut(M.n3, r); one = np.ones_like(n); return dict(base=lerp(BONE * one[..., None], srgb('#b98f55'), (ss(.2, 1.6, n) * .5)[..., None]), rough=one * .28, metal=one * 0, occ=one)


def band(M, name, r):
    n = M.cut(M.n3, r); u, v = local(r, M.D); w, h, _ = M.A['size'][name]; one = np.ones_like(n); y = v / h
    if name == 'tongue': return dict(base=lerp(srgb('#c01810') * one[..., None], srgb('#ff5a3a'), (ss(.25, 0, np.abs(y - .5)) * .5 + .1 * n)[..., None]), rough=one * .30, metal=one * 0, occ=one)
    b, ro, me = M.gold(r, ss(.5, .1, np.abs(y - .5) * 2), 0 * one); return dict(base=b, rough=ro, metal=me, occ=one)


def plate(M, name, r):
    """The horse's nose plates: two square steps to a jade field with a stair cut into it."""
    u, v = local(r, M.D); w, h, _ = M.A['size'][name]; ao = M.cut(M.ao, r); d = smin(u, w - u, h - v); hi = np.maximum(ss(.0016, 0, np.abs(d - .002)), ss(.0014, 0, np.abs(d - .0105))); lo = np.maximum(ss(.0014, 0, np.abs(d - .0075)), ss(.0012, 0, np.abs(d - .0165))); f_ = ss(.0170, .0178, d); st = np.floor(v / .010); y = (u + st * .010 * 1.0) % .040; key = ((y < .0035) | ((v % .010) < .0022) & (y < .0135)) * f_
    b, ro, me = M.gold(r, hi, np.maximum(lo, ss(.7, .3, ao))); c, cr = M.stone(r, JADE, JADE2, .18); g = f_ * (1 - key); return dict(base=lerp(b, c, g[..., None]), rough=lerp(ro, cr, g), metal=me * (1 - g), H=.0010 * ss(.006, .0085, d) + .0008 * ss(.0150, .0170, d) - .0007 * g - .0004 * M.cut(M.ham, r) * (1 - g), occ=ao)


def red(M, name, r):
    u, v = local(r, M.D); n = M.cut(M.n3, r); one = np.ones_like(n); return dict(base=srgb('#b3140c') * (.8 + .3 * np.sin(u * 900 + v * 700))[..., None], rough=one * .8, metal=one * 0, occ=one)


def leather(M, name, r):
    n1, n2, n3 = [M.cut(a, r) for a in (M.n1, M.n2, M.n3)]; one = np.ones_like(n1); return dict(base=srgb('#3a2a20') * (1 + .15 * n1 + .10 * n2)[..., None], rough=np.clip(.62 + .05 * n3, 0, 1), metal=one * 0, H=.0003 * n2, occ=one * (.55 if name == 'leather' else .9))


KINDS = dict(stair=brow, horn=rib, nostril=mouth, leather=leather, strap=leather, nose0=plate, nose1=plate, nose2=plate, thread=red, scute_c=scute, head=head, jaw=head, palate=mouth, jawin=mouth, web=mouth, brow=brow, rib=rib, tooth=tooth, tongue=band, rim=band, trim=band, eye=gem, gem_gold=gem, gem_jade=gem, gem_red=gem, scute_a=scute, scute_b=scute)


def main_map(A, bake, out):
    ao = up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), A['px']); M = Main(A, ao, None); extra = {}
    try:
        from t6_more import KINDS as extra
    except ImportError:
        pass
    for name, r in A['rect'].items():
        fn = extra.get(name) or KINDS.get(name) or (rings if name.startswith('ring') else band); M.put(r, **{k: np.asarray(v, 'f4') for k, v in fn(M, name, r).items()})
    b = M.base * (.30 + .70 * np.clip(M.occ, 0, 1))[..., None]; write(Image.fromarray(thrift(to_srgb(b), 4)), f'{out}/t6_main.png'); save_orm(M.occ, M.rough, M.metal, f'{out}/t6_main_orm.png', 1024); bumps(M.H, M.D, f'{out}/t6_main_n.png'); save_rgb(M.glow, f'{out}/t6_main_glow.png', 512)


# ================================================================ feathers
#            along the feather: place 0 the quill .. 1 the tip, colour
INK = {'plume_sun': [(0, '#5a0d06'), (.18, '#a51a08'), (.40, '#d63f0c'), (.62, '#ee8a18'), (.80, '#ffc43a'), (1, '#ffe9a0')], 'plume_dawn': [(0, '#062e30'), (.25, '#0b6f78'), (.52, '#12a39a'), (.70, '#1fb59a'), (.80, '#c8260f'), (.90, '#ec5a1e'), (1, '#ffc24a')], 'plume_goose': [(0, '#8d8a84'), (.35, '#c9c5bb'), (.7, '#e4e0d6'), (1, '#f4f1ea')], 'plume_moon': [(0, '#04161a'), (.35, '#082c36'), (.62, '#081f36'), (.85, '#0a1c36'), (1, '#1d7a88')], 'plume_gold': [(0, '#a8641a'), (.3, '#f0b544'), (.7, '#ffe39a'), (1, '#fff8dc')],
       'short_goose': [(0, '#a9a59d'), (.3, '#d2cec4'), (.7, '#ebe7dd'), (1, '#f8f5ee')], 'short_night': [(0, '#030a10'), (.5, '#071f2e'), (.8, '#0a3044'), (1, '#1a7a78')], 'short_jade': [(0, '#052418'), (.4, '#0d6a42'), (.75, '#22a566'), (.90, '#1aa9a0'), (1, '#8fe0c0')], 'short_turq': [(0, '#04303a'), (.4, '#0a7f92'), (.74, '#18b7b8'), (.86, '#0b5560'), (1, '#f3e3b5')],
       'short_coral': [(0, '#4d0a05'), (.4, '#a51407'), (.72, '#d6340d'), (.86, '#f0701a'), (1, '#ffc040')], 'short_gold': [(0, '#a85a12'), (.35, '#f0a52e'), (.75, '#ffd76e'), (1, '#fff4cc')], 'train_night': [(0, '#04201f'), (.35, '#062a30'), (.62, '#081d32'), (.80, '#0a1932'), (1, '#12566a')], 'train_jade': [(0, '#06331f'), (.35, '#0f7a48'), (.62, '#14a06a'), (.82, '#0fa3a0'), (1, '#7fe3c4')]}
INK.update({'loose_' + k: INK['short_' + k] for k in ('jade', 'turq', 'coral', 'goose')}); CURVE = dict(loose_jade=.34, loose_turq=-.30, loose_coral=-.42, loose_goose=.26)          # the loose ones, for the effect: how far they are bent
WIDE = dict(plume=([0, .06, .22, .50, .74, .90, 1], [.14, .30, .52, .74, 1.0, .92, .30]), short=([0, .10, .40, .75, 1], [.30, .68, 1.0, .96, .40]), loose=([0, .10, .13, .19, .30, .50, .72, .87, .96, 1], [.0, .0, .34, .52, .66, .82, .84, .66, .30, .0]), train=([0, .04, .25, .60, .80, .91, 1], [.12, .28, .42, .52, .82, 1.0, .35]))          # the cards' outline in t6_helpers.SHAPES


def ramp(name, t):
    p = INK[name]; x = [q[0] for q in p]; c = np.array([srgb(q[1]) for q in p]); return np.stack([np.interp(t, x, c[:, k]) for k in range(3)], -1)


def soft_map(A, out, grow=5):
    N, D = A['px'], A['density']; im = np.zeros((N, N, 3), 'f4'); al = np.zeros((N, N), 'f4'); H = np.zeros((N, N), 'f4'); ro = np.full((N, N), .55, 'f4'); me = np.zeros((N, N), 'f4')
    for i, (name, r) in enumerate(A['rect'].items()):
        kind = name.split('_')[0]; W, L, _ = A['size'][name]; u, v = local(r, D); s = 1 - v / L; x = (u - W / 2) / (W / 2) - CURVE.get(name, 0.) * (4 * (s - .5) ** 2 - .45); a = np.abs(x) / np.where(x < 0, .74 if kind == 'loose' else 1., 1.); rng = np.random.default_rng(40 + i); k = {'plume': .30, 'short': .34, 'loose': .40, 'train': .16}[kind] * (W / L) / (.13 / .62); c = s - a * k * 1.0                      # a barb runs outwards and towards the tip: c is where it leaves the quill
        nb = {'plume': 150, 'short': 74, 'loose': 84, 'train': 230}[kind]; sd = np.where(x < 0, 0, 1); knots = rng.normal(size=(2, nb + 3)); at = np.clip(c, 0, 1) * nb; j = at.astype(int); fr = at - j; barb = np.abs(fr - .5) * 2; strand = knots[sd, j] * (1 - fr) + knots[sd, j + 1] * fr
        slow = rng.normal(size=(2, 24)); z = np.clip(c, 0, 1) * 22; q = z.astype(int); g = z - q; wave = slow[sd, q] * (1 - g) + slow[sd, q + 1] * g; edge = np.interp(s, *WIDE[kind]) * (.90 + .035 * strand + .03 * wave)
        tip = np.interp(c, [0, .80, .93, 1.0], [1, 1, .80, 0]) if kind != 'train' else np.interp(c, [0, .86, .955, 1.0], [1, 1, .82, 0]); edge = np.minimum(edge, tip * 1.05 * np.interp(s, *WIDE[kind]) + .02)
        split = np.zeros_like(s)                               # the vane has come apart in places
        for _ in range({'plume': 7, 'short': 4, 'loose': 5, 'train': 9}[kind]): c0, w0, a0, sg = rng.uniform(.12, .92), rng.uniform(.004, .014), rng.uniform(.25, .7), rng.integers(2); split = np.maximum(split, (sd == sg) * ss(w0, w0 * .3, np.abs(c - c0) - w0 * (a - a0)) * ss(a0, a0 + .1, a))
        vane = ss(0, .05, edge - a) * (1 - split); down = (ss(.34, .15, s) * ss(1.5, .5, a + .3 * np.abs(strand)) if kind == 'loose' else ss(.16, .02, s) * ss(.9, .3, a + .3 * np.abs(strand))) * (np.interp(s, *WIDE[kind]) > a); quill = ss(1.25, .75, a / (.030 * (.13 / W) * (1.25 - s))); alpha = np.maximum(np.maximum(vane, down * .9 * (barb > .35)), quill * (s < (.93 if kind == 'loose' else .985)))
        b = ramp(name, np.clip(c + .018 * wave + .008 * strand, 0, 1)); b = b * (1 + .16 * strand * .5 + .10 * wave)[..., None] * (1 - .30 * ss(.55, 1., barb))[..., None] * lerp(.80, 1.10, ss(0, .8, a / np.maximum(edge, .05)))[..., None]
        y = v - L                                               # and the marks: a sun, a moon, stars
        if kind in ('plume', 'train') and name not in ('plume_gold', 'plume_goose'):
            cy = {'plume_sun': .735, 'plume_dawn': .70, 'plume_moon': .72, 'train_night': .885, 'train_jade': .885}[name]; e = np.hypot(x * W / 2 * 1.05, (s - cy) * L * .74) * (1 + .03 * strand); R0 = W * .34
            tones = {'plume_sun': ('#c2260e', '#0c6f70', '#062a30', '#ffd45a'), 'plume_dawn': ('#f0b23a', '#b01c0c', '#ffdf88', '#062a30'), 'train_night': ('#0c7f78', '#e8b64a', '#071318', '#fff3cf'), 'plume_moon': ('#e8b64a', '#0a4a50', '#041012', '#fff3cf'), 'train_jade': ('#f2c04a', '#0b5f78', '#c8260f', '#ffe08a')}[name]
            for q_, t in zip((1, .78, .52, .27), tones): b = lerp(b, srgb(t) * (1 + .12 * strand)[..., None], ss(R0 * q_, R0 * q_ - .0035, e)[..., None])
            if name in ('train_night', 'plume_moon'): b = lerp(b, srgb('#071318') * np.ones_like(b), (ss(R0 * .27, R0 * .27 - .003, np.hypot(x * W / 2 - .008, (s - cy) * L * .74 - .004)))[..., None])
        if 'goose' in name: b = b * (1 - .30 * ss(.2, .5, np.sin(c * 34)) * ss(.2, .6, a))[..., None]
        if 'night' in name or 'moon' in name:
            for sy, sx, sz in [(rng.uniform(.25, .80), rng.uniform(-.42, .42) * np.interp(.5, *WIDE[kind]), rng.uniform(.0022, .0045)) for _ in range(26 if kind == 'train' else 7)]: e = np.hypot((x - sx) * W / 2, (s - sy) * L); b = lerp(b, srgb('#fff0c2') * np.ones_like(b), ss(sz, sz * .4, e)[..., None])
        b = lerp(b, lerp(ramp(name, np.clip(s, 0, 1)) * .35, BONE, .55), (quill * .85)[..., None]); X, Y_, w, h = r[:4]; g = grow; y0, x0 = max(0, Y_ - g), max(0, X - g); y1, x1 = min(N, Y_ + h + g), min(N, X + w + g); pd = ((Y_ - y0, y1 - Y_ - h), (X - x0, x1 - X - w)); sl = (slice(y0, y1), slice(x0, x1))
        im[sl] = np.pad(b, pd + ((0, 0),), mode='edge'); al[Y_:Y_ + h, X:X + w] = alpha; H[sl] = np.pad(.00035 * barb + .0012 * quill + .0003 * wave, pd, mode='edge'); ro[sl] = np.pad(.58 + .10 * barb - .08 * quill, pd, mode='edge'); me[sl] = .10 if name.split('_')[1] in ('jade', 'turq', 'night', 'dawn', 'moon') else .05
    if out is None: return im, al
    rgb = to_srgb(np.clip(im, 0, 1)); write(Image.fromarray(np.dstack([thrift(rgb, 4), thrift(al, 5)]), 'RGBA'), f'{out}/t6_soft.png'); bumps(H, D, f'{out}/t6_soft_n.png', 1024); save_orm(np.ones((N, N), 'f4'), ro, me, f'{out}/t6_soft_orm.png', 512)


def shed(path):
    """Four loose feathers in a row for the effect, 128 x 256 each, quill down: green, turquoise, coral and one of a white goose."""
    D = 248 / .280; wide = dict(loose_jade=.112, loose_turq=.128, loose_coral=.104, loose_goose=.136); A = dict(px=512, density=D, rect={n: (int(128 * i + 64 - w * D / 2), 4, int(w * D), 248) for i, (n, w) in enumerate(wide.items())}, size={n: (w, .280, {}) for n, w in wide.items()})
    im, al = soft_map(A, None, grow=13); write(Image.fromarray((np.dstack([to_srgb(np.clip(im, 0, 1)), np.clip(al, 0, 1)])[:256] * 255 + .5).astype('u1'), 'RGBA'), path)


def main(aj, bake, out):
    A = json.load(open(aj)); out = f'{out}/armour'; os.makedirs(out, exist_ok=True); main_map(A['armour'], bake, out); soft_map(A['soft'], out); shed(f'{out}/t6_feathers.png'); done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
