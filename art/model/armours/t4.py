"""Tier 4, steel: the dragon no knight could kill. Their swords still stand in its back, and it has made its wings of the rest: their swords for bones, their cloaks for skin.
A close mask with a sharp brow and short teeth, small horns and folded fins that lie back along the neck; scales over neck, breast and croup; a low crest; two wings behind the saddle that beat a little at every stride; a dragon's tail over the horse's own.
NOWINGS=1 builds the pegasus's version (cloaks over the haunches instead of the wings), HEAD=bold the first head with its tall horns."""
import math
import os

import numpy as np

import forge as f
import hair
import tack
import wild_hair
from armours.t4_lib import *
from build import swap
from forge import R, curve, lerp, ss

MANE = 'none'                                              # the crest of blades stands where the mane was
BARE = bool(os.environ.get('NOWINGS'))                      # the pegasus's version: its own wings are there, ours stay away
BOLD = os.environ.get('HEAD') == 'bold'                    # the first head: a skull with tall horns, thorns and wide fans. Without it the sleek mask
PX = {'soft': 2048}
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/t4_main', normal='armour/t4_main_n', orm='armour/t4_main_orm'), 'AR_Soft': dict(kind='dithered', albedo='armour/t4_soft', normal='armour/t4_soft_n', orm='armour/t4_soft_orm')}}
ring = lambda i: int(np.clip((i - 9) / 8., 0, 5))          # which of the six neck plates' weights holds at place i of the neck


def pelvis(sw=.0, side='l'):
    """The croup, with a share `sw` of the hanging joint beside it: that is what makes the wings beat."""
    L = 'L' if side == 'l' else 'R'; return lambda K, V: K.one(V, **{'spine_002': .45 * (1 - sw), f'pelvis_{L}': .35 * (1 - sw), 'spine_001': .20 * (1 - sw), f'skirt_r{side}': sw})


def breast_skin(K, V):
    """The breast, and below it what gives way to the knees."""
    a = .34 * np.clip((1.52 - V[:, 2]) / .115, 0, 1)[:, None]; return tack.chest_mix(K, V[:, 0]) * (1 - a) + K.one(V, skirt_fl=.5, skirt_fr=.5) * a


def croup_skin(K, V):
    return tack.croup_mix(K, V[:, 2])


def pick(r, heat):
    """Which of the eight scale pictures: 0 to 2 plain steel, 3 to 5 with straw-gold and blue at the tip from the fire, 6 and 7 blue far up."""
    k = heat * 6.4 + r.uniform(-1.4, 1.4); return f'scale{int(np.clip(round(k), 0, 7))}'


def sparse():
    return 1.9 if far() else 1.


def web(p, a, b, isl, cut=.2, sag=.03, nu=6, nv=10):
    """Cloth between two ribs a and b (n, 3): its free edge is drawn in between them by `cut`, and it bellies by `sag`."""
    n = len(a); s = np.linspace(0, 1, R(nu, 2) + 1); v = np.linspace(0, 1, R(nv, 3) + 1); P = np.zeros((len(s), len(v), 3)); g = lambda A, x: np.stack([np.interp(x, np.arange(n), A[:, k]) for k in range(3)], 1)
    for i, q in enumerate(s):
        x = v * (1 - cut * math.sin(math.pi * q) ** .8) * (n - 1); A, B = g(a, x), g(b, x); m = unit(np.cross(B - A, np.gradient(A, axis=0))); P[i] = A * (1 - q) + B * q + m * (sag * math.sin(math.pi * q) * np.sin(math.pi * .75 * v))[:, None]
    p.grid(P, isl, uv=along_uv(P, (.40, .80)), size=(.40, .80), fixed=True, kind='web')


def rag(c, down, wide, length, w, isl, top, low, name='rag', **say):
    """A strip of cloak that hangs from c; `top` holds it, `low` swings it."""
    d, s = unit(down), unit(wide); n = R(8, 3) + 1; a = np.linspace(0, 1, n)[:, None]; o = np.cross(d, s); line = np.asarray(c, float) + d * length * a + o * .035 * np.sin(a * 5) * a; P = np.stack([line + s * w * x * (.35 + .65 * ss(0, .35, a)) + o * .012 * math.cos(x * 5) for x in (-.5, -.17, .17, .5)], 1)

    def skin(K, V, at=np.asarray(c, float)):
        q = .8 * ss(.05, .8, ((V - at) @ d) / length)[:, None]; return top(K, np.repeat(at[None], len(V), 0)) * (1 - q) + low(K, V) * q
    p = f.Part(name, 'AR_Soft', skin); p.grid(P, isl, uv=along_uv(P, (.14, .44)), size=(.14, .44), fixed=True, kind='rag'); return p


# ------------------------------------------------------------------------------------------------ the head
def skull(T):
    l = np.linspace(-.045, .560, 81); t = np.linspace(0, 1, 45); half = curve([-.045, 0, .05, .10, .145, .175, .205, .240, .268, .305, .36, .45, .52, .560], [26, 34, 45, 55, 62, 57, 50, 50, 59, 82, 91, 82, 56, 26])(l)
    ll = l[:, None] + .042 * (1 - t[None]) ** 1.8 * ss(.44, .56, l)[:, None] - .055 * (1 - t[None]) ** 1.8 * ss(.05, -.045, l)[:, None]; O = tack.POLL + tack.HX * ll[..., None]; a = np.radians(half[:, None] * t[None]); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN; S = f.Surf(f.raysurf(T, O, D, .013, 12, hold=.006, reach=.5), out=lambda q: q - O); th = half[:, None] * t[None]

    def shape(U, V):
        x = l[0] + U * (l[-1] - l[0]); g = lambda c, w, q: np.exp(-((q - c) / w) ** 2)
        brow = g(.205, .050, x) * ss(20, 42, th); lid = g(.212, .034, x) * ss(38, 50, th)                # heavy lids over the eyes, with a sharp edge
        ridge = np.clip(1 - th / 15, 0, 1) ** 1.1 * ss(.02, .14, x) * (.75 + .25 * np.cos((x - .10) * 2 * math.pi / .075))        # the nose, in knots
        cheek = g(.345, .060, x) * g(77, 9, th); bone = g(46 + 60 * (x - .28), 6, th) * ss(.24, .29, x) * ss(.49, .40, x); hollow = g(.350, .045, x) * g(63, 6, th) + .8 * g(.33, .06, x) * g(29, 8, th)
        lip = ss(.84, 1., V) * ss(.29, .34, x); nose = g(.492, .026, x) * g(33, 11, th); pit = g(.516, .012, x) * g(33, 8, th); step = .004 * ss(-.3, .3, np.sin((x - .30) * 2 * math.pi / .058)) * ss(.28, .32, x) * ss(.48, .44, x) * ss(20, 26, th) * ss(60, 52, th)
        return .028 * ridge + .034 * brow + .014 * lid + .017 * cheek + .013 * bone - .006 * hollow + .010 * lip + .026 * nose - .010 * pit + .25 * step + .010 * ss(.53, .56, x) + .016 * ss(.0, -.045, x)
    return S.moved(shape), l


def head(T):
    S, l = skull(T); at = lambda x: (x - l[0]) / (l[-1] - l[0]); p = f.Part('skull', 'AR_Main', tack.skin_skull, mirror=True); p.plate(S, R(38, 6), R(18, 3), 'skull', thick=.007, lip=.014, edges='uUV', kind='skull')
    h = Many('horns', tack.skin_skull, mirror=True, rooted=True); b = S.at(at(.070), .80)
    limb(h, spline(np.array([b - [.025, 0, .035], b + [.045, .010, .075], [.200, -1.505, 2.800], [.275, -1.330, 2.870], [.305, -1.130, 2.880], [.285, -.960, 2.965]]), R(30, 7)), lambda a: .046 * (1 - a) ** .72, 'horn', 11, (.80, .20), ring=.07)
    b = S.at(at(.158), .93); limb(h, spline(np.array([b - [.015, 0, .006], b + [.040, .02, .030], b + [.082, .10, .070], b + [.092, .20, .140]]), R(12, 4)), lambda a: .024 * (1 - a) ** .8, 'horn2', 8, (.26, .10), ring=.05)
    a = np.linspace(at(.160), at(.300), R(30, 8)); e = f.Part('eye_edge', 'AR_Main', tack.skin_skull, mirror=True); far() or e.tube(S.at(a, 0 * a + 1, .002), .0055, 6, 'gilt_band', up=S.normal(a, 0 * a + 1))
    for x, L in ((.455, .125), (.375, .060), (.310, .050), (.245, .045), (.180, .045)):                # one blade on the nose, thorns up to the brow
        b = S.at(at(x), 0.); a = np.linspace(0, 1, R(6, 2) + 1)[:, None]; blade(h, b - tack.HN * .012 + tack.HN * (L + .012) * a - tack.HX * L * .75 * a ** 1.7, tack.HX, .055 if L > .1 else .036, .020, 'thorn', size=(.13, .06))
    for k, x in enumerate(() if far() else np.linspace(.305, .500, 10)):                                                # teeth along the upper jaw, over the lip
        u = at(x); c, n = S.at(u, .985), S.normal(u, 1.); t = S.at(u, 1.) - S.at(u, .9); L = (.052, .030, .038)[k % 3] * (1.25 if k in (9, 10) else 1); q = np.linspace(0, 1, R(4, 2) + 1)[:, None]; blade(h, c - n * .010 + unit(t) * L * q - tack.HX * L * .25 * q ** 2 - n * .006 * q ** 2, tack.HX, .021, .015, 'tooth', size=(.05, .05), kind='tooth')
    root = [tack.head_at(T, x, a, .012)[0] for x, a in ((.040, 74), (.070, 87), (.105, 98), (.150, 107))]; tips = [np.array(q) for q in ((.285, -1.415, 2.665), (.350, -1.355, 2.470), (.325, -1.405, 2.270), (.235, -1.560, 2.130))]
    ribs = [spline(np.array([a, (a + b) / 2 + [.035, .0, .010], b]), 13) for a, b in zip(root, tips)]; q = Many('fin_ribs', tack.skin_skull, mirror=True, rooted=True)
    for g in ribs:
        blade(q, f.resample(g, R(8, 3)), unit(np.cross(g[-1] - g[0], X)), .030, .014, 'rib', taper=lambda a: (1 - a ** 2.5), size=(.32, .05))
    w = f.Part('fins', 'AR_Soft', tack.skin_skull, mirror=True); [web(w, a, b, 'fin', .16, .020, 5, 7) for a, b in zip(ribs, ribs[1:])]
    c = S.at(at(.045), 0.); g = Many('brow_gem', tack.skin_skull); gem(g, c + tack.HN * .004, tack.HN, tack.HX, .030)


HALF = curve([-.045, 0, .045, .075, .105, .145, .175, .205, .240, .268, .305, .36, .45, .52, .560], [13, 15, 18, 28, 47, 62, 57, 50, 50, 59, 82, 91, 82, 56, 26])          # how far round the head the steel goes, in degrees from the forehead, by metres from the poll: a tongue between the ears, and it leaves the eye free
BROW = curve([-.045, 0, .045, .075, .105, .15, .20, .25, .32, .40, .48, .56], [7, 8, 10, 17, 34, 46, 44, 40, 35, 29, 21, 11])          # the sleek mask's one long line, from the nostril over the eye to the nape (t4_paint.py has both too)


def mask(T, N):
    """The head that is worn: a dragon's face as one close, smooth mask, a keel down the nose, a sharp brow from the nostrils to the nape; nothing stands on it. Horns and fins lie back along the neck."""
    l = np.linspace(-.045, .560, 97); t = np.linspace(0, 1, 61); half = HALF(l); ll = l[:, None] + .042 * (1 - t[None]) ** 1.8 * ss(.44, .56, l)[:, None] - .055 * (1 - t[None]) ** 1.8 * ss(.05, -.045, l)[:, None]; O = tack.POLL + tack.HX * ll[..., None]; th = half[:, None] * t[None]; a = np.radians(th); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN; S = f.Surf(f.raysurf(T, O, D, .012, 16, hold=.006, reach=.5), out=lambda q: q - O)

    def shape(U, V):
        x = l[0] + U * (l[-1] - l[0]); d = th - BROW(l)[:, None]; line = np.where(d < 0, np.exp(d / 15), np.exp(-d / 3.5)); high = .009 + .021 * np.exp(-((x - .185) / .065) ** 2)          # rises softly from the nose, falls off sharply to the cheek
        return line * high * ss(-.045, .05, x) * ss(.56, .47, x) + .013 * np.clip(1 - th / 13, 0, 1) ** 1.2 * ss(.0, .14, x) * ss(.56, .50, x) + .006 * ss(.86, 1., V) * ss(.29, .34, x) + .008 * ss(.53, .56, x) + .006 * ss(.0, -.045, x)
    S = S.moved(shape); at = lambda x: (x - l[0]) / (l[-1] - l[0]); p = f.Part('mask', 'AR_Main', tack.skin_skull, mirror=True); p.plate(S, R(56, 6), R(28, 3), 'mask', thick=.006, lip=.012, edges='uUV', kind='mask')
    a = np.linspace(at(.150), at(.300), R(30, 8)); e = f.Part('eye_edge', 'AR_Main', tack.skin_skull, mirror=True); far() or e.tube(S.at(a, 0 * a + 1, .002), .0045, 6, 'gilt_band', up=S.normal(a, 0 * a + 1))
    h = Many('teeth', tack.skin_skull, mirror=True, rooted=True)
    for k, x in enumerate(() if far() else np.linspace(.315, .490, 9)):                                # short ones, close to the lip
        u = at(x); c, n = S.at(u, .985), S.normal(u, 1.); t_ = S.at(u, 1.) - S.at(u, .9); L = (.038, .021, .030)[k % 3]; q = np.linspace(0, 1, R(4, 2) + 1)[:, None]; blade(h, c - n * .006 + unit(t_) * L * q - tack.HX * L * .35 * q ** 2 - n * .004 * q ** 2, tack.HX, .019, .013, 'tooth', size=(.05, .05), kind='tooth')
    # the nape: from the mask's tongue between the ears the scales begin and widen into the neck's
    mix = lambda q: lambda K, V: tack.skin_skull(K, V) * (1 - q) + tack.skin_crinet(5)(K, V) * q; ra = np.random.default_rng(9); leaf = curve([0, .28, .55, .80, 1], [.22, .80, .95, .55, 0.]); s1 = lambda v: np.array([v, 1, 1.])

    def between(q, v):                                   # a place (and what is outwards there) q of the way from the mask (0) to the neck (1), v from the middle to the side
        g = 1 if v >= 0 else -1; v = abs(v); A, B = S.at([0.], [v])[0], N.at([1.], [v * .62])[0]; n = unit(lerp(S.normal([0.], [v])[0], N.normal([1.], [v * .62])[0], q)); return (lerp(A, B, q) + n * .010 * math.sin(math.pi * q)) * s1(g), n * s1(g)
    back = N.at([.9], [0.])[0] - S.at([0.], [0.])[0]
    for i, row in enumerate(((0,), (-.5, .5), (-.85, 0, .85), (-.95, -.32, .32, .95), (-1, -.5, 0, .5, 1))):
        m = Many(f'nape{i}', mix((.02, .25, .48, .72, .94)[i]), rooted=True)          # a row goes as one piece
        for v in () if far() and i % 2 else row:
            q = (.02, .25, .48, .72, .94)[i]; c, n = between(q, v); w = .070 + .008 * i; m.sit(c); scale(m, c - n * (.012, .010, .006, .003, .003)[i], n, back + X * v * .05, w * sparse(), w * 1.5, pick(ra, 1.3 - .35 * abs(v)), bow=8., tip=(.010, .012, .012, .012, .012)[i], keel=.007, wide=leaf if i < 3 else WIDE, roll=ra.uniform(-3, 3))
    c, n = between(.42, 1.); g = Many('horns', mix(.65), mirror=True, rooted=True); limb(g, spline(np.array([c - n * .016 + X * .012] + [on(N, u, v, d)[0] for u, v, d in ((.985, .46, .030), (.89, .36, .046), (.79, .27, .046), (.69, .21, .036))]), R(20, 5)), lambda a: .026 * (1 - a) ** .75, 'horn2', 9, (.26, .10), squash=.8, ring=.05)          # flat behind the ears, into the scales
    root = [tack.head_at(T, x, a, .010)[0] for x, a in ((.070, 84), (.082, 88), (.094, 92), (.106, 96))]; tips = [on(N, u, v, d)[0] for u, v, d in ((.75, .46, .050), (.79, .62, .058), (.85, .77, .056), (.92, .93, .046))]
    c0, c1 = np.mean(root, 0), np.mean(tips, 0); give = lambda K, V: (lambda w: tack.skin_skull(K, V) * (1 - w) + tack.skin_crinet(5)(K, V) * w)(.85 * ss(.05, .95, (V - c0) @ (c1 - c0) / ((c1 - c0) @ (c1 - c0)))[:, None])          # they bend: at the head with the head, at their tips with the neck
    ribs = [spline(np.array([a, (a + b) / 2 + [.020, .0, .020 - .005 * k], b]), 13) for k, (a, b) in enumerate(zip(root, tips))]; q = f.Part('fin_ribs', 'AR_Main', give, mirror=True); q.rooted, q.hard = True, False
    for b in ribs:                                       # the fins, folded: a hand wide, each rib shorter than the one above it
        blade(q, f.resample(b, R(8, 3)), unit(np.cross(b[-1] - b[0], X)), .013, .011, 'rib', taper=lambda a: (1 - a ** 2.5), size=(.32, .05))
    w = f.Part('fins', 'AR_Soft', give, mirror=True); [web(w, a, b, 'fin', .20, -.010, 5, 7) for a, b in zip(ribs, ribs[1:])]


def gem(p, c, n, t, r):
    """A blue stone, cut to a point, in four gilt claws."""
    if far():
        return
    n, t, s = frame(n, t); a = np.linspace(0, 2 * math.pi, 7); O = np.stack([t * 1.45 * math.cos(q) + s * math.sin(q) for q in a]); P = np.stack([c + O * r * k + n * h for k, h in ((1.0, .004), (.72, .017), (.0, .021))], 1); p.grid(P, 'gem', flip=np.repeat((c - n * .05)[None], 7, 0), uv=along_uv(P, (.05, .05)), size=(.05, .05), fixed=True, kind='gem')
    limb(p, np.concatenate([c + O * r * 1.10 + n * .006]), lambda q: 0 * q + r * .20, 'gilt', 5, (.20, .04), 'gilt', up=n)
    for q in (0, math.pi / 2, math.pi, -math.pi / 2):
        d = t * 1.45 * math.cos(q) + s * math.sin(q); limb(p, spline(np.array([c + d * r * 1.7, c + d * r * 1.25 + n * r * .75, c + d * r * .62 + n * r * .72]), R(6, 3)), lambda a: r * .24 * (1 - a) ** .6, 'gilt', 5, (.20, .04), 'gilt', up=n)


# ------------------------------------------------------------------------------------------------ neck, breast, croup
def neck_scales(T, r):
    S = neck(T); q = np.linspace(0, 1, 21)
    for k in range(6):
        g = np.linspace(max(0, (4 + k * 8) / 59.), min(1, (4 + k * 8 + 12.4) / 59.), 13); uu, vv = np.meshgrid(g, q, indexing='ij'); s = f.Part(f'neck_shell{k}', 'AR_Main', tack.skin_crinet(k), mirror=True); s.wings = 'cut'; s.plate(f.Surf(S.at(uu, vv) - S.normal(uu, vv) * .004), R(3, 1), R(6, 3), 'neck_shell', thick=.004, lip=.01, edges='V', kind='mail', size=(.05, .12))
    PS = [Many(f'neck_scales{k}', tack.skin_crinet(k), mirror=True, wings='cut') for k in range(6)]; rows = 14
    for i in range(rows):
        a = i / (rows - 1); u = lerp(.985, .065, a); big = lerp(.092, .130, a); Lv = on(S, u, .5)[5]; step = big * .82 / Lv; k = ring(3 + 59 * u)
        for j in range(int(1 / step) + 1):
            v = .035 + (j + .5 * (i % 2)) * step
            if v > .985 + .02 * math.sin(3.1 * i):
                continue
            isl, roll = pick(r, 1.32 - .80 * v), r.uniform(-3, 3); c, n, du, dv, *_ = on(S, u, v); p = PS[k]; p.sit(c); g = big * lerp(1.12, .86, v); far() and j % 2 or scale(p, c, n, -du * .92 + dv * .40, g * sparse(), g * 1.45, isl, bow=6., tip=.016, keel=.008, roll=roll)
    ax, tan, up = tack.neck_axis(T)
    for m, q in enumerate(np.linspace(10.5, 59.5, 10)):  # the crest: blades that grow to the middle of the neck
        j = int(q); h = T.first(ax[j], up[j], .6); h = h if np.isfinite(h) else .15; L, back = (.095 + .195 * math.sin(math.pi * np.clip((q - 7) / 60, 0, 1) ** 1.9) ** 1.3, .62) if BOLD else (.060 + .115 * math.sin(math.pi * np.clip((q - 7) / 60, 0, 1)) ** 1.2, 1.05); s = Many(f'crest{m}', tack.skin_crinet(ring(q)), rooted=True, wings='cut'); s.sit(ax[j]); a = np.linspace(0, 1, R(8, 3) + 1)[:, None]; blade(s, ax[j] + up[j] * (h - .012 + (L + .012) * a) - tan[j] * L * back * a ** 1.6, tan[j], .105, .022, 'crest', taper=lambda a: (1 - a ** 1.7) * (.80 + .20 * np.sin(math.pi * np.clip(a * 1.6, 0, 1))), size=(.30, .10))
    return S


def chest_scales(T, r):
    S = chest(T); s = f.Part('chest_shell', 'AR_Main', breast_skin, mirror=True); s.wings = 'cut'; s.plate(f.Surf(S.P - S.normals() * .006), R(14, 5), R(8, 3), 'chest_shell', thick=.004, lip=.015, edges='UvV', kind='mail', size=(.34, .16))
    for i in range(6):
        v = .02 + .158 * i; p = Many(f'chest_scales{i}', breast_skin, mirror=True, wings='cut')
        for j in range(9):
            u = .200 + (j + .5 * (i % 2)) * .098
            if u > .985:
                continue
            isl, roll = pick(r, 1.0 - .60 * v + .30 * u), r.uniform(-3, 3); c, n, du, dv, *_ = on(S, u, v); p.sit(c); g = lerp(.140, .120, u); far() and j % 2 or scale(p, c, n, dv + du * .42, g * sparse(), g * 1.30, isl, bow=2.6, tip=.015 + .010 * u + .014 * (i == 0), roll=roll)
    q = np.linspace(0, 1, 7)
    for i in range(6):                                   # down the middle broad plates, each a V over the next one
        v0 = .158 * i; P = np.zeros((9, 7, 3)); wide = (.33, .30, .33, .28, .31, .25)[i]
        for k, x in enumerate(np.linspace(0, 1, 9)):     # x from the middle to the side, where it runs out in a point that turns up
            u = x * wide; vv = np.clip(v0 - .055 * x ** 2 + q * (.290 * (1 - x ** 2.4) + .012), 0, 1.); P[k] = S.at(0 * q + u, vv) + S.normal(0 * q + u, vv) * (.014 + .030 * q ** 1.2 * (1 - .6 * x) + .012 * x + .032 * (1 - x) ** 1.4 * (.4 + .6 * q))[:, None]; P[k, :, 2] -= .05 * q * max(0, v0 + .29 - 1) * (1 - x ** 2)
        P[0, :, 0] = 0; m = Many(f'scutes{i}', breast_skin, mirror=True); m.sit(P[4, 3]); m.plate(f.Surf(P, out=(0, -1, 0)), R(6, 3), R(4, 2), f'scute{i}', thick=.008, lip=.014, edges='UV', kind='scute')
    c = S.at(0., .10); n = np.array([0, -1, .25]); g = Many('heart', breast_skin); gem(g, np.array([0, c[1] - .070, c[2] - .010]), n, -Z, .040); return S


def croup_scales(T, r):
    S = croup(T); s = f.Part('croup_shell', 'AR_Main', croup_skin, mirror=True); s.hard = False; s.plate(f.Surf(S.P - S.normals() * .005), R(14, 5), R(9, 3), 'croup_shell', thick=.004, lip=.015, edges='uUV', kind='mail', size=(.34, .24)); PS = [[Many(f'croup_scales{k}{e}', croup_skin, mirror=True) for e in 'abc'] for k in range(9)]          # the mail beneath gives, the scales don't
    for i in range(10):                                  # from the cantle back, tips to the tail
        u = lerp(.0, .93, i / 9)
        for j in range(9):
            v = .045 + (j + .5 * (i % 2)) * .118
            if v > .97:
                continue
            isl, roll = pick(r, 1.32 - .80 * v), r.uniform(-3, 3); c, n, du, dv, Lu, Lv = on(S, u, v); p = PS[j][min(i // 3, 2)]; p.sit(c); g = max(lerp(.150, .115, v), 1.24 * .118 * Lv); far() and j % 2 or scale(p, c, n, du + dv * (.35 + .5 * v), g * sparse(), max(g * 1.30, 1.72 * Lu * .93 / 9), isl, bow=2.6, tip=.020, roll=roll)
    b = Many('spine', None, rooted=True); y = np.linspace(.30, .80, 6)
    for k, v in enumerate(y):                            # low where a cloak hangs, higher towards the tail
        z = T.full.far((.003, v, tack.ZC), (0, 0, 1)) + tack.ZC; L = lerp(.060, .125, k / 5); c = np.array([0, v, z + .012]); b.sit(c, tack.skin_spine if v < .72 else tack.skin_tail_lame); a = np.linspace(0, 1, R(6, 3) + 1)[:, None]; blade(b, c + Z * L * a + Y * L * .9 * a ** 1.6, Y, .085, .022, 'crest', size=(.30, .10))
    return S


def straps(T, S, B):
    """Gilt rope where the scales end at the saddle."""
    if far():
        return
    a = np.linspace(0, 1, 40)
    for name, line, up, skin in (('rope_breast', S.at(0 * a + 1, a), S.normal(0 * a + 1, a), breast_skin), ('rope_collar', S.at(a, 0 * a), S.normal(a, 0 * a), breast_skin), ('rope_croup', B.at(0 * a, a), B.normal(0 * a, a), croup_skin)):
        p = f.Part(name + '_edge', 'AR_Main', skin, mirror=True); p.wings = 'cut'; q = f.resample(np.concatenate([line + up * .012, up], 1), R(30, 6)); g = np.linspace(0, 2 * math.pi, R(6, 3) + 1); p.sweep(q[:, :3], np.stack([np.cos(g) * .011, np.sin(g) * .011], 1), 'rope', up=unit(q[:, 3:]))


def hem(T, S, u0, u1, v0, length, name, isl, skin):
    """What is left of a cloak, under the scales' lower edge."""
    n, m = R(22, 6) + 1, R(6, 2) + 1; u = np.linspace(u0, u1, n); a = np.linspace(0, 1, m); o = S.at(u, 0 * u + v0); N = S.normal(u, 0 * u + v0) * [1, 1, 0]; N = unit(N); P = o[:, None] - N[:, None] * .004 + (-Z * length)[None, None] * a[None, :, None] + N[:, None] * (.055 * a ** 1.3 + (.022 * np.sin(u * 38)[:, None] + .012 * np.sin(u * 71 + 1)[:, None]) * a)[..., None]
    p = f.Part(name, 'AR_Soft', skin, mirror=True); p.grid(P, isl, uv=along_uv(P, (1.10, .34)), size=(1.10, .34), fixed=True, kind='hem')


# ------------------------------------------------------------------------------------------------ wings, tail, what the knights left
def wings(T):
    """Two arms of steel behind the saddle; the fingers are four long swords each, held by their hilts, with a cloak from blade to blade."""
    J, E, W = np.array([.205, .335, 2.085]), np.array([.400, .640, 2.290]), np.array([.645, .400, 2.500]); sk = pelvis(.14); p = Many('wing_arm', sk, mirror=True, wings=True, rooted=True)
    limb(p, spline(np.array([J, lerp(J, E, .5) + [.03, .0, -.01], E]), R(9, 3)), lambda a: .040 - .014 * np.sin(math.pi * a), 'bone', 9, (.40, .20), up=Z); limb(p, spline(np.array([E, lerp(E, W, .5) + [.035, .035, .02], W]), R(9, 3)), lambda a: .034 - .011 * np.sin(math.pi * a), 'bone', 9, (.40, .20), up=Z)
    limb(p, spline(np.array([E, E + [.05, .07, -.03], E + [.08, .17, -.01]]), R(6, 3)), lambda a: .026 * (1 - a) ** .8, 'horn2', 7, (.26, .10))
    for a, b, u in ((J, E, .25), (J, E, .62), (E, W, .25), (E, W, .60)):                                 # scales over the arm
        o = lerp(a, b, u); d = unit(b - a); n = unit(np.array([.7, -.5, .5]) - d * (np.array([.7, -.5, .5]) @ d)); scale(p, o - d * .06 + n * .028, n, d, .115, .165, 'scale5', bow=17., tip=.014)
    tips = [np.array(q) for q in ((.870, .960, 2.950), (.985, 1.280, 2.670), (.980, 1.440, 2.290), (.815, 1.370, 1.910))]; kn = [W + [.004, .000, .055], W + [.022, .015, .018], W + [.022, .030, -.022], W + [.004, .045, -.060]]; ribs = []; s = Many('wing_swords', sk, mirror=True, wings=True, rooted=True)
    for k, (o, q) in enumerate(zip(kn, tips)):
        d = unit(q - o); L = np.linalg.norm(q - o); side = unit(np.cross(d, [1, .25, 0])); bow = side * (.035, .025, -.010, -.035)[k]; g = np.linspace(0, 1, 17)[:, None]; line = o + (q - o) * g + bow * np.sin(math.pi * g); ribs.append(line); blade(s, f.resample(line, R(12, 4)), side, .058, .016, 'longsword', taper=lambda a: np.where(a < .80, 1 - .28 * a / .8, .72 * (1 - ((a - .8) / .2) ** 1.6)), size=(.95, .07), kind='sword'); hilt(s, o, -d, side, np.cross(d, side), .17, .13, ('brown', 'teal', 'black', 'teal')[k], ('disc', 'ball', 'spike', 'disc')[k], bend=(0, .025, -.03, .035)[k])
    end = np.array([.325, .900, 1.985]); ribs.append(spline(np.array([kn[-1], lerp(W, E, .9) + [0, .02, -.02], end + [.03, -.10, .12], end]), 17)); m = f.Part('wing_skin', 'AR_Soft', sk, mirror=True); m.wings = True
    for k, (a, b) in enumerate(zip(ribs, ribs[1:])):
        web(m, a, b, f'wing{k}', (.16, .20, .20, .26)[k], .055, 7, 11)


THIN = .54          # the horse's own tail under the dragon's: slimmer, so the plates close round it, and it comes out at the end as a tuft
TAIL_X, TAIL_Y = f.curve([0, .12, .26, .45, .65, .85, 1], [.040, .060, .084, .112, .122, .092, .030]), f.curve([0, .12, .26, .45, .65, .85, 1], [.030, .046, .062, .084, .094, .076, .026])          # half its width and depth: hair.tail


def tail(T, r):
    """The dragon's tail round the horse's own: at each joint a broad plate over the back and one at each side under it, all with that joint's weights; a blade on top, a spade at the end."""
    c = spline(hair.TAIL, 101); tan = unit(np.gradient(c, axis=0)); back = np.cross(X, tan); back *= np.sign(back[50, 1]); n = 14; full = lambda s: THIN * (1 - .56 * ss(.245, .045, s))
    for k, s in enumerate(np.linspace(.05, .74, n)):
        i = int(s * 100); x, y = TAIL_X(s / 1.12) * full(s) * 1.18 + .014, TAIL_Y(s / 1.12) * full(s) * 1.25 + .026; on_ = ss(.08, .30, s); off = lerp(.060, y, on_); o = c[i] + back[i] * off; w = lerp(.240, .185, k / (n - 1)); p = Many(f'tail{k}', lambda K, V, s=s: hair.tail_weights(K, np.full(len(V), s)), rooted=True); isl = [pick(r, .75) for _ in range(3)]
        scale(p, o - tan[i] * .02, back[i], tan[i], w, .185, isl[0], bow=lerp(8., min(y / x ** 2, 11.), on_), tip=.016, keel=.016)
        for g, q in ((1, isl[1]), (-1, isl[2])) if s > .16 and not far() else ():
            scale(p, c[i] + X * g * x * .92 - tan[i] * .02 - back[i] * .024, X * g, tan[i], .120, .180, q, bow=7., tip=.012, keel=.008)
        a = np.linspace(0, 1, R(5, 2) + 1)[:, None]; L = .125 * (1 - k / 18); blade(p, o + back[i] * (.012 + L * a) + tan[i] * (L * .9 * a ** 1.7 + .02), tan[i], .070, .018, 'crest', size=(.30, .10))
    i = 78; o = c[i] + back[i] * (TAIL_Y(.70) * THIN * 1.25 + .026); p = Many('tail_spade', lambda K, V: hair.tail_weights(K, np.full(len(V), .76)), rooted=True); a = np.linspace(0, 1, R(10, 4) + 1)[:, None]; blade(p, o + tan[i] * .36 * a, X, .230, .034, 'spade', taper=lambda a: np.interp(a, [0, .12, .30, .42, 1], [.12, .30, 1, .82, 0]), size=(.36, .24))


def swords(T, N, C, B):
    H = lambda **w: lambda K, V: K.one(V, **w)

    def stick(S, u, v, out, broad, skin, side=1, tie=None, **k):
        c, n = [q * [side, 1, 1] for q in on(S, u, v)[:2]]; p = Many('sword', skin, rooted=True); p.sit(c); q, d, g, h = sword(p, c, out, broad, **k); torn(p, c + d * .012, n, 5, .016 + .2 * k.get('w', .050), turn=9 * u)
        if tie:
            low, isl, L = tie; rag(q + d * .03 + h * .015, -Z * 1. + h * .15, g, L, .085, isl, skin, low)
    stick(N, .56, .26, (.80, -.08, .60), (0, 1, .2), tack.skin_crinet(3), blade_len=.25, bend=.03, tie=(H(mane_top_03=1), 'rag0', .30)); stick(N, .30, .24, (-.52, -.30, .80), (.2, 1, 0), tack.skin_crinet(2), -1, blade_len=.20, guard=.22, pommel='disc', kind='teal', droop=.02); stick(N, .82 if BOLD else .66, .34, (-.80, .30, .52), (0, 1, .3), tack.skin_crinet(5), -1, blade_len=.13, guard=.14, kind='black', pommel='spike')
    stick(B, .20, .13, (.16, .40, .90), (1, -.1, 0), croup_skin, 1, blade_len=.44, guard=.30, grip=.24, w=.070, pommel='disc', kind='black', tie=(H(skirt_rl=1), 'rag1', .42)); stick(B, .40, .22, (-.42, .60, .74), (1, .3, .2), pelvis(0, 'r'), -1, blade_len=.28, bend=-.03, tie=(H(skirt_rr=1), 'rag0', .34)); stick(B, .56, .52, (.84, .46, .30), (0, .3, 1), croup_skin, 1, blade_len=.14, guard=.16, kind='teal'); stick(B, .72, .40, (-.70, .66, .28), (.3, 0, 1), pelvis(0, 'r'), -1, blade_len=.17, guard=.15, pommel='spike')
    if BARE:                                              # no wings to look at: two more along the spine
        stick(B, .52, .10, (.12, .60, .79), (1, .1, 0), pelvis(0), 1, blade_len=.36, guard=.24, grip=.18, w=.060, bend=.03, kind='teal'); stick(B, .66, .15, (-.34, .72, .60), (1, 0, .4), pelvis(0, 'r'), -1, blade_len=.30, guard=.20, pommel='disc', droop=.02)
    # a lance broke on its breast: the steel socket and its two straps went in, the shaft is bound with leather where the pennon hangs, and the wood tore off in long splinters
    c, m = on(C, .40, .40)[:2]; d = unit([.60, -.74, .30]); q = Many('lance', breast_skin, rooted=True); q.sit(c); a = np.linspace(0, 1, R(8, 3) + 1); limb(q, c + d * (-.03 + .55 * a)[:, None], lambda t: .0195 - .0025 * t, 'wood', 8, (.40, .12), 'wood', up=Z); e = c + d * .52; s = unit(np.cross(d, Z)); h = np.cross(s, d); way = lambda g: s * math.cos(g) + h * math.sin(g); at = lambda *x: c + d * np.array(x)[:, None]
    if not far():
        torn(q, c + d * .012, m, 6, .034, .060, .080)
        limb(q, at(*np.linspace(-.02, .135, R(5, 2) + 1)), lambda t: .034 - .0115 * t, 'socket', 8, (.16, .16), 'sword', up=Z)
        for x, b in ((.128, .0275), (.015, .0385)):
            limb(q, at(x - .009, x - .005, x + .005, x + .009), lambda t: np.interp(t, [0, .33, .67, 1], [b - .008, b, b, b - .008]), 'gilt', 8, (.20, .04), 'gilt', up=Z)
        for g in (0, math.pi):
            blade(q, at(*np.linspace(.12, .235, 4)) + way(g) * .0195, np.cross(d, way(g)), .017, .010, 'langet', lambda t: np.interp(t, [0, .8, 1], [1, 1, .25]), (.12, .03), 'sword')
        for x, y in ((.250, .275), (.415, .470)):        # leather round the shaft: here the pennon is tied
            limb(q, at(*np.linspace(x, y, R(5, 2) + 1)), lambda t: .0215 + .0030 * np.sin(math.pi * t) ** .5, 'grip_brown', 8, (.14, .08), 'grip', up=Z)
        limb(q, at(.50, .535, .575), lambda t: .0165 * (1 - t) ** .8 + .0005, 'splinter', 6, (.12, .04), 'wood')
        for k, L in enumerate((.17, .05, .11, .04, .14, .07, .09, .045, .12, .06)):          # every third bends away
            g = k * math.pi / 5 + .2; w = way(g); far_ = .15 * L if k % 3 == 0 else .004; limb(q, np.array([e + w * .0125 - d * .035, e + w * (.0135 + far_ * .25) + d * L * .5, e + w * (.012 + far_) + d * L]), lambda t: .0118 * (1 - t) ** .8 + .0005, 'splinter', 4, (.12, .04), 'wood')
        w = way(math.pi * 1.5); limb(q, spline(np.array([e - d * .13 + w * .016, e - d * .05 + w * .030, e + d * .02 + w * .070, e + d * .06 + w * .125]), R(7, 3)), lambda t: .0085 * (1 - t) ** .7 + .0005, 'splinter', 4, (.12, .04), 'wood')          # one long piece hangs by its last fibres
    n = R(9, 3) + 1; a = np.linspace(0, 1, n)[:, None]; o = c + d * .44; P = np.stack([o - d * .20 * w - Z * (.02 + .40 * a) + unit([.8, .5, 0]) * (.035 * np.sin(a * 5 + w * 2) + .03 * w) * a for w in (0, .33, .66, 1.)], 1)

    def skin(K, V):
        w = .75 * ss(.03, .30, o[2] - V[:, 2])[:, None]; return breast_skin(K, np.repeat(c[None], len(V), 0)) * (1 - w) + K.one(V, skirt_fl=1) * w
    f.Part('pennon', 'AR_Soft', skin).grid(P, 'pennon', uv=along_uv(P, (.16, .44)), size=(.16, .44), fixed=True, kind='pennon')


def cloaks(B):
    """For a horse with wings of its own (NOWINGS=1): the knights' cloaks hang over its haunches, each nailed to it by its owner's sword. They are the wings' own cloaks, so the pictures stay the same."""
    def drape(name, isl, side, pin, mid, top, wide_):
        a, b = np.linspace(0, 1, R(14, 4) + 1), np.linspace(0, 1, R(16, 5) + 1); A, D = np.meshgrid(a, b, indexing='ij'); u = lerp(pin, mid, ss(0, .5, D)) + (A - .5) * wide_ * (.30 + .70 * ss(0, .45, D)); v = top + (.985 - top) * D; N = B.normal(u, v) * [side, 1, 1]
        P = B.at(u, v) * [side, 1, 1] + N * (.050 + .014 * D * (1 + np.sin(A * 17 + D * 3)) + .008 * D * (1 + np.sin(A * 41 + 2)))[..., None]

        def skin(K, V):
            w = croup_skin(K, V); w = w if side > 0 else w[:, [K.ix[swap(n)] for n in K.names]]; q = .55 * ss(1.80, 1.40, V[:, 2])[:, None]; return w * (1 - q) + K.one(V, **{'skirt_rl' if side > 0 else 'skirt_rr': 1}) * q
        p = f.Part(name, 'AR_Soft', skin); p.grid(P, isl, flip=p._flip(P, N), uv=along_uv(P, (.40, .80)), size=(.40, .80), fixed=True, kind='web')
    drape('cloak_left', 'wing3', 1, .21, .35, .08, .38); drape('cloak_right', 'wing2', -1, .40, .47, .16, .38)


def build(T, K, S):
    wild_hair.forelock = lambda *a, **k: None            # the mask covers the forehead
    wild_hair.tail = lambda H, T, K: hair.tail(H, T, K, full=THIN, bare=.045, reach=1.12)
    r = np.random.default_rng(4); N = neck_scales(T, r); head(T) if BOLD else mask(T, N); C = chest_scales(T, r); B = croup_scales(T, r); straps(T, C, B); wings(T); tail(T, r); swords(T, N, C, B)
    BARE and cloaks(B)
    hem(T, C, .42, .98, .94, .26, 'hem_front', 'hem0', tack.skin_cloth); hem(T, B, .08, .96, .90, .42, 'hem_back', 'hem1', tack.skin_cloth)
