"""Emberflight, tier 7: a king's barding caught in the moment it turns into a phoenix. In front it is still cold gold and blue silk; the further back, the hotter, until the pleated fan over the croup
breaks open into two raised wings of blades and the silk behind it burns away. Every feather of the wings bears the name of a rider who is gone; the newest one, on the left, still glows and has none."""
import math
import os

import numpy as np

import forge as f
import hair
import horse
import tack
from armours.t7_helpers import *
from forge import R, curve, lerp, spline, ss

MANE = 'none'                                              # the neck's feathers take its place
BOLD = os.environ.get('HEAD') == 'bold'                    # the first head, with two wings standing on it; else the sleek one
FULL = True                                                # the silk hides haunch and shoulder
PX = {'soft': 2048}
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/t7_main', normal='armour/t7_main_n', orm='armour/t7_main_orm', glow='armour/t7_main_glow', strength=2.0),
                'AR_Soft': dict(kind='dithered', albedo='armour/t7_soft', normal='armour/t7_soft_n', orm='armour/t7_soft_orm', glow='armour/t7_soft_glow', strength=2.0),
                'WH_Steel': dict(albedo='metal_albedo', tint='#d8b06c', orm='metal_orm', normal='metal_normal'), 'WH_Brass': dict(albedo='metal_albedo', tint='#e0b468', orm='metal_orm', normal='metal_normal'), 'WH_Leather': dict(albedo='leather_albedo', tint='#5a5f86', orm='leather_orm', normal='leather_normal')}}
TAIL = [f'tail_00{k}' for k in range(1, 6)]
BREAST = lambda K, V: K.one(V, spine_006=.58, chest=.28, breast_L=.07, breast_R=.07)          # one stiff piece from shoulder to shoulder
CROUP = tack.skin_spine


def part(name, skin, mirror=True, **k):
    p = f.Part(name, 'AR_Main', skin, mirror=mirror)
    for a, b in k.items():
        setattr(p, a, b)
    return p


# ================================================================================================ the head: a phoenix's brow in gold, close to the skull
LONG = [-.030, .02, .07, .115, .150, .195, .25, .32, .39, .46, .53, .575], [20, 27, 45, 54, 56, 58, 60, 54, 42, 31, 20, 3]          # metres down from the poll, and how far round the skull it reaches there, in degrees


def head(T):
    """One mask that follows the skull from the nostrils to the poll, its small feathers engraved; over it long flat ones that sweep back over the eye and past the ears and run on into those of the neck. Nothing stands up."""
    l = np.linspace(LONG[0][0], LONG[0][-1], 65); t = np.linspace(0, 1, 29); O = np.repeat((tack.POLL + tack.HX * l[:, None])[:, None], 29, 1); half = curve(*LONG)(l); a = np.radians(half[:, None] * t[None]); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN; S = f.Surf(f.raysurf(T, O, D, .013, 12, hold=.008, reach=.5), out=lambda q: q - O)

    def shape(U, V):
        q = l[0] + U * (l[-1] - l[0]); deg = np.interp(q, l, half) * V; return np.clip(1 - deg / 17, 0, 1) ** 1.2 * curve([-.03, .06, .16, .30, .44, .54, .575], [.002, .005, .009, .012, .012, .009, .004])(q) + .006 * np.exp(-((q - .165) / .050) ** 2) * ss(.70, 1., V)
    S = S.moved(shape); sk = tack.skin_skull; p = part('chanfron', sk); p.plate(S, 6 if far() else R(34, 8), 2 if far() else R(12, 3), 'sleek', thick=.005, lip=.012, edges='uV', kind='sleek'); A = np.linspace(0, 1, 90); e = part('ch_edge', sk); None if far() else e.tube(f.resample(S.at(A, 0 * A + 1), R(38, 9)), .0045, sides=6, island='bead', up=None)
    ax, tan, up = tack.neck_axis(T); ax = np.r_[ax, ax[59] + (tack.POLL - ax[59]) * np.linspace(0, 1, 10)[1:, None]]; at = lambda A, i: np.array([np.interp(i, np.arange(len(A)), A[:, k]) for k in range(3)])          # the neck's middle line, drawn on to the poll (68)
    sk2 = lambda K, V: .5 * tack.skin_skull(K, V) + .5 * tack.skin_crinet(5)(K, V); even = lambda A, n: f.blur(np.array(A)[:, None], n)[:, 0]; slim = curve([0, .08, .3, .6, .85, 1], [.12, .50, .90, 1, .62, 0]); leaf = curve([0, .10, .35, .65, .88, 1], [.30, .75, 1, .92, .50, 0]); under = lambda t: .010 + .013 * ss(0, .45, t) + .013 * ss(.45, .95, t)

    def neck_at(i, th):
        o = at(ax, i); d = math.sin(math.radians(th)) * X + math.cos(math.radians(th)) * at(up, i); return o + d * T.far(o, d, .7)

    def flat(name, skin, C, w, h, gold, isl, shape, rise, n, few=2):
        """A feather that lies on the horse along C, rise(t) + h above it."""
        near = [T.nearest(q) for q in C]; N = unit(even([np.array(q[1]) for q in near], 5)); t = np.linspace(0, 1, len(C))[:, None]; laid(part(name, skin, rooted=True), even([np.array(q[0]) for q in near], 2) + N * (rise(t) + h), N, w, isl, shape=shape, belly=.14, ridge=.30, n=n, few=few, kind='covert' if gold else 'enamel', back=False)
    # Three lines sweep from the nose over the eye into the neck. On the head: metres down from the poll, degrees round; on the neck: its middle line, degrees round; half width; how much above the lowest.
    # Each is cut in two at the poll: the front half goes with the skull, the rear one lies under its tip and goes half with the neck. So they slide over each other when the horse grazes, and nothing stretches
    for k, (on, nk, w, h) in enumerate((
            ([(.46, 20), (.38, 34), (.31, 46), (.25, 54), (.19, 58), (.135, 67), (.085, 81), (.04, 94)], [(58., 90), (54.5, 88)], .019, .000),
            ([(.37, 20), (.29, 34), (.22, 45), (.165, 53), (.115, 62), (.07, 76), (.03, 88)], [(58.5, 76), (55, 74)], .022, .003),
            ([(.28, 15), (.21, 27), (.155, 38), (.11, 50), (.075, 66), (.04, 80)], [(59, 62), (56, 60)], .020, .006))):
        if far() and k > 1:
            continue
        C = spline(np.array([tack.head_at(T, *q)[0] for q in on] + [neck_at(*q) for q in nk]), 120); a, b = int(np.argmax(C[:, 1] > -1.520)), int(np.argmax(C[:, 1] > -1.590)); gold = k % 2 == 0
        flat(f'brow{k}', sk, f.resample(C[:a], 60), w, h, gold, f'hd{k}', slim, lambda t: .013 + .010 * ss(.0, .16, t) + .007 * ss(.70, 1, t), 24, 4); flat(f'nape{k}', sk2, f.resample(C[b:], 40), w * 1.12, h * .5, gold, 'hd4' if gold else 'hd3', leaf, under, 12)
    for k, (th, i0, i1) in enumerate(((36, 66., 54.), (11, 66.5, 54.5))) if not far() else ():          # two more behind the ears, down to the first plate of the neck
        flat(f'nape{k + 3}', sk2, spline(np.array([neck_at(i, th) for i in np.linspace(i0, i1, 7)]), 40), .035 - .003 * k, .009 + .001 * k, k == 1, 'hd4' if k else 'hd3', leaf, under, 12)
    for k, on in enumerate((((.186, 72), (.166, 98), (.136, 122), (.102, 140)), ((.166, 70), (.140, 92), (.108, 114), (.074, 130)), ((.142, 70), (.114, 88), (.080, 107), (.046, 121)), ((.120, 72), (.090, 88), (.058, 102), (.028, 112)))[:2 if far() else 4]):          # and a small wing behind the eye, folded back over the upper cheek; each lies on the one below it
        flat(f'cheek{k}', sk, spline(np.array([tack.head_at(T, *q)[0] for q in on]), 40), .023 - .001 * k, .0024 * k, k % 2 == 0, 'hd3' if k % 2 else 'hd4', leaf, lambda t: .008 + .009 * ss(0, .5, t), 12)


# ================================================================================================ HEAD=bold, the first one: a bird of prey's brow, drawn out into two wings that stand up
def tall_head(T):
    l = np.linspace(-.030, .500, 57); t = np.linspace(0, 1, 29); O = np.repeat((tack.POLL + tack.HX * l[:, None])[:, None], 29, 1)
    half = curve([-.03, .02, .07, .115, .150, .195, .25, .33, .40, .455, .500], [20, 27, 45, 54, 53, 60, 70, 66, 48, 27, 7])(l); a = np.radians(half[:, None] * t[None]); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN          # it runs out into a beak between the nostrils
    S = f.Surf(f.raysurf(T, O, D, .015, 14, hold=.008, reach=.5), out=lambda q: q - O)

    def shape(U, V):
        q = l[0] + U * (l[-1] - l[0]); w = V * np.degrees(1) * 0 + V; deg = np.interp(q, l, half) * V; keel = np.clip(1 - deg / 20, 0, 1) ** 1.25
        return keel * curve([-.03, .06, .13, .24, .36, .44, .50], [.004, .010, .020, .030, .038, .038, .020])(q) + .014 * np.exp(-((q - .115) / .035) ** 2) * ss(.35, .95, w) + .018 * np.exp(-((q - .150) / .040) ** 2) * ss(.78, 1., w) + .008 * ss(.55, 1, w) * ss(.20, .30, q)
    S = S.moved(shape); sk = tack.skin_skull; p = part('chanfron', sk); p.plate(S, 5 if far() else R(30, 7), 2 if far() else R(12, 3), 'chanfron', thick=.005, lip=.014, edges='uV', kind='chanfron'); A = np.linspace(0, 1, 90)
    e = part('ch_edge', sk); None if far() else e.tube(f.resample(S.at(A, 0 * A + 1), R(34, 8)), .0065, sides=6, island='bead', up=None)
    # the brow: one line from the beak over the eye out to the wing's arm
    pts = [tack.head_at(T, *q)[0] for q in ((.400, 40, .020), (.320, 52, .024), (.250, 60, .026), (.185, 55, .034), (.130, 50, .040), (.075, 54, .042))]; air = [np.array(q) for q in ((.168, -1.645, 2.568), (.206, -1.590, 2.652), (.231, -1.510, 2.735), (.240, -1.420, 2.800))]
    C = spline(np.array(pts + air), 60); hc = tack.POLL + np.outer((C - tack.POLL) @ tack.HX, tack.HX); N = unit(C - hc); N[-22:] = unit(lerp(N[-22:], X * .8 + tack.HN * .4, ss(0, 1, np.linspace(0, 1, 22))[:, None])); q = part('brow', sk, rooted=True); T_ = unit(np.gradient(C, axis=0)); blade(q, C, unit(np.cross(N, T_)), .026, 'brow', shape=curve([0, .12, .4, .62, .85, 1], [.05, .55, .80, 1.15, .95, .45]), ridge=.9, n=34, kind='frame')
    # the wings on it: long flames in front, shorter ones towards the neck, and a row of small ones over their roots
    arm = lambda a: C[np.clip(int(round(lerp(59, 39, a))), 0, 59)]; w = part('spire', sk, rooted=True)
    for i in range(6):
        a = i / 5; pinion(w, f'sp{i}', arm(a), lerp(74, -10, a ** .9), (.56, .53, .46, .38, .31, .24)[i], (.044, .047, .046, .042, .037, .031)[i], lerp(.28, .46, a), lyre=.17 * (1 - a), bend=(.16, .13, .15, .12, .14, .12)[i], flick=(.16, .13, .19, .15, .20, .16)[i], shingle=-lerp(.50, .15, a), n=16)
    for i in range(0 if far() else 5):
        a = (i + .4) / 5; pinion(w, 'sp_covert', arm(a) + X * .012, lerp(72, -8, a), lerp(.21, .13, a), lerp(.034, .027, a), .24, lyre=.05, bend=.08, flick=.12, shingle=-.4, n=8, kind='enamel', back=False)
    # feathers that stream from the beak back over the brow, where the wings begin
    at = lambda q, v: ((q - l[0]) / (l[-1] - l[0]), v); m = part('mask', sk)
    for i in range(0 if far() else 5):
        t = np.linspace(0, 1, 25); q = lerp(.365 - .022 * i, (.030, .012, .000, .022, .070)[i], t); v = lerp(.24 + .09 * i, (.24, .44, .64, .82, .93)[i], t ** 1.3); u, w_ = at(q, v); laid(m, S.at(u, w_), S.normal(u, w_), (.019, .021, .022, .020, .015)[i], 'mask', lift=lambda t, i=i: .006 + .004 * (i % 2) + (.020 + .004 * i) * ss(.45, 1, t) ** 1.4, shape=curve([0, .15, .45, .72, .90, 1], [.18, .55, .92, 1, .55, 0]), ridge=.55, belly=.05, n=11, kind='enamel', back=False)
    for i in range(0 if far() else 4):
        t = np.linspace(0, 1, 25); q = lerp(.375 - .022 * i, (.150, .140, .155, .190)[i], t); v = lerp(.20 + .12 * i, (.34, .56, .76, .90)[i], t ** 1.3); u, w_ = at(q, v); laid(m, S.at(u, w_), S.normal(u, w_), (.015, .017, .016, .012)[i], 'mask_gold', lift=lambda t: .016 + .010 * ss(.4, 1, t), shape=curve([0, .15, .45, .72, .90, 1], [.18, .55, .92, 1, .55, 0]), ridge=.6, n=9, kind='covert', back=False)
    # the king's stone between the brows, and three small flames over it
    x = (.120 - l[0]) / (l[-1] - l[0]); c = S.at(x, 0.) - tack.HN * .004; n = unit(tack.HN + Z * .16); r, st = part('brow_rose', sk, False, rooted=True), part('brow_stone', sk, False, rooted=True); rosette(r, c, n, .046, st, petals=0); up = -tack.HX
    for s, L, g in ((0, .150, 0), (1, .110, .42), (-1, .110, -.42), (1, .078, .85), (-1, .078, -.85)) if not far() else ():
        d = unit(up * math.cos(g) + X * math.sin(g)); t = np.linspace(0, 1, 15)[:, None]; blade(r, c + n * .014 + d * (.036 + L * t) + n * (.050 * t - .03 * t ** 2.5), np.cross(n, d), .020, 'crownlet', shape=FLAME, ridge=.7, n=8, kind='covert')


def pinion(p, isl, c, elev, L, w, out, lyre=.0, bend=.12, flick=.10, shingle=.3, n=18, side=1, **kw):
    """One blade of a wing from c: elev degrees up from straight back, leaning out by `out`; lyre: it closes in again towards the tip; bend, flick: it hangs back and turns up."""
    el = math.radians(elev); d = unit(Y * math.cos(el) + Z * math.sin(el) + X * out); u = unit(-Y * math.sin(el) + Z * math.cos(el)); N = unit(np.cross(d, u)); u = np.cross(N, d); t = np.linspace(0, 1, 25)[:, None]
    C = np.asarray(c, float) + d * (L * t) + u * (L * (-bend * np.sin(math.pi * t * .5) ** 2 + (bend + flick) * t ** 3.2)) + X * (L * lyre * (np.sin(math.pi * np.minimum(t, 1)) * .55 - t ** 2.4)); S = u * math.cos(shingle) + N * math.sin(shingle); m = np.array([side, 1., 1.])
    return blade(p, C * m, S * m, w, isl, n=n, **{'ridge': .30, 'skew': .25, **kw})


# ================================================================================================ the neck: narrow blades laid down and back, and a low crest
def neck(T):
    ax, tan, up = tack.neck_axis(T); at = lambda A, i: np.stack([np.interp(i, np.arange(60), A[:, k]) for k in range(3)], -1)
    for k in range(8):
        j = 57 - 6.7 * k; th = np.radians(np.linspace(3, lerp(98, 88, k / 7), 23)); i = j - np.linspace(0, 1, 23) ** 1.5 * lerp(10, 12, k / 7); O, U = at(ax, i), at(up, i); D = np.sin(th)[:, None] * X + np.cos(th)[:, None] * U; r = f.blur(f.fillnan(np.array([[T.far(o, d, .7)] for o, d in zip(O, D)])), 4)[:, 0]
        p = part(f'lame{k}', tack.skin_crinet(int(np.clip(round((j - 13) / 8), 0, 5))), wings='cut' if k > 5 else False); laid(p, O + D * (r + .018 + .021 * (k > 5))[:, None], D, .066, 'lame_blue' if k % 2 else 'lame', lift=lambda t: .034 * ss(.5, 1, t) ** 1.3 + .010 * ss(.25, 0, t), shape=curve([0, .1, .4, .66, .86, 1], [.80, .95, 1, .84, .42, 0]), belly=.20, ridge=.26, n=16, kind='enamel' if k % 2 else 'covert', back=False)
    for k in range(6):
        j = 54 - 6.8 * k; c = at(ax, j); u = at(up, j); r = T.first(c, u, .6); L = (.25, .27, .25, .21, .17, .13)[k]; d = unit(u * (.60 if BOLD else .17) + Y * .9); t = np.linspace(0, 1, 21)[:, None]; e = unit(np.cross(X, d)); p = part(f'crest{k}', tack.skin_crinet(int(np.clip(round((j - 13) / 8), 0, 5))), False, rooted=True); blade(p, c + u * (r + .002) + d * (L * t) + e * (L * (-.10 * np.sin(math.pi * t) + (.20 if BOLD else .13) * t ** 3)), e, .036, 'crest', n=10, ridge=.35, kind='covert')


# ================================================================================================ the breast: a fan that opens from the ember heart
def breast(T):
    n, m = 49, 33; ph = np.linspace(0, 108, n); z = np.linspace(2.02, 1.30, m); a = np.radians(ph); O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = z[None]; D = np.repeat(np.stack([np.sin(a), -np.cos(a), 0 * a], -1)[:, None], m, 1)
    S = f.Surf(f.raysurf(T, O, D, 0., 18, hold=.010, convex=True), out=lambda q: q - np.array([0, tack.CF, 1.6])); j = int(np.argmin(abs(z - 1.62))); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(S.P[:, j], axis=0), axis=1))]; z0 = 1.543
    on = lambda s, h: (np.interp(s, L, np.linspace(0, 1, n)), (2.02 - h) / .72)

    p = part('breast', BREAST, room=.014, wings='cut'); ro = curve([-40, -20, 5, 28, 48, 66, 90], [.33, .47, .64, .64, .53, .22, .10]); low = lambda g: 1 - .60 * ss(50, 76, g); shell(p, 'breast', S, lambda a, b_: on(a, z0 + b_ - .10 * a ** 2), -37, 90, 7.5, ro, .06, .034, ridge=.030, cut=.34, lift=.050, m=13, flat=low, kind='pleat')          # low in its upper middle: there the neck comes down when the horse grazes
    q = part('breast_blue', BREAST); shell(q, 'breast_blue', S, lambda a, b_: on(a, z0 + b_ - .10 * a ** 2), -28.5, 90, 7, lambda g: .57 * ro(g) + .03, .06, .064, ridge=.022, cut=.32, lift=.026, m=8, flat=low, kind='pleat', enamel=1)
    # the heart: an ember in a cage of six gold claws, 5 cm before the breast
    c0 = S.at(*on(0., z0)); n0 = unit(np.array([0, -1., .10])); h, g = part('heart_ring', BREAST, False, rooted=True), part('heart', BREAST, False, rooted=True); turned(h, c0 + n0 * .040, n0, [(.112, -.030), (.114, -.004), (.106, .010), (.092, .006), (.084, .014), (.074, .012), (.070, -.006)], 32, 'heart_ring', (0, 3, 6))
    turned(g, c0 + n0 * .030, n0, [(.070, 0), (.072, .022), (.062, .046), (.040, .064), (0, .072)], 16, 'heart', (0, 2, 4))
    for k in range(0 if far() else 7):
        g_ = 2 * math.pi * (k + .5) / 7; d = X * math.cos(g_) + np.cross(n0, X) * math.sin(g_); t = np.linspace(0, 1, 15)[:, None]; blade(h, c0 + n0 * .050 + d * (.090 - .062 * t ** 1.5) + n0 * (.062 * np.sin(math.pi * .5 * t)), np.cross(n0, d), .015, 'claw', shape=LEAF, ridge=.9, n=8, kind='frame')
    # what hangs from it: a loop of heavy chain to a rosette on each shoulder
    c1 = S.at(*on(.52, 1.70)); n1 = S.normal(*on(.52, 1.70)); r, st = part('sh_rose', BREAST, rooted=True), part('sh_stone', BREAST, rooted=True); rosette(r, c1 + n1 * .062, n1, .052, st)
    for sag, sw in ((.17, .0),):
        s = np.linspace(.085, .50, 40); k = (s - .085) / .415; hgt = lerp(1.50, 1.67, k) - sag * 4 * k * (1 - k); u, v = on(s, hgt); chain(part('chain', BREAST), S.at(u, v) + S.normal(u, v) * (.066 + .016 * np.sin(np.pi * k))[:, None], .020, .0055)
    return S


# ================================================================================================ the croup: the same fan, laid round the hip; and out of it the wings
def croup(T):
    y = np.linspace(.18, .92, 41); el = np.linspace(90, -14, 41); O = np.zeros((41, 41, 3)); O[..., 1] = y[:, None]; O[..., 2] = 1.66; e = np.radians(el); D = np.zeros_like(O); D[..., 0] = np.cos(e); D[..., 2] = np.sin(e)
    S = f.Surf(f.raysurf(T, O, D, 0., 16, hold=.010), out=lambda q: q - np.array([0, 0, 1.]) * 1.66 - np.array([0, 1., 0]) * q[..., 1:2]); L = lambda g: np.radians(90 - g) * .36; hy, he = .50, 38.
    on = lambda a, b: ((hy + a - .18) / .74, (90 - (he + np.degrees(b / .36))) / 104); p = part('croup', CROUP, room=.012); ro = curve([-46, -20, 10, 45, 80, 120, 168], [.36, .45, .47, .42, .335, .29, .22])
    shell(p, 'croup', S, on, 168, -46, 9, ro, .045, .026, ridge=.030, cut=.36, lift=.040, twist=-1.1, m=12, kind='pleat', heat=1); shell(p, 'croup_blue', S, on, 158, -36, 8, lambda g: .56 * ro(g), .045, .052, ridge=.020, cut=.32, lift=.022, twist=-1.1, m=7, kind='pleat', enamel=1)
    # the fan breaks open into fire: short flames grow out between its rays and lift off the horse. A pegasus leaves the two wings at home, and then these are its end
    q = part('croup_fire', CROUP, rooted=True)
    for i, (g, r1, L, w) in enumerate(((80, .22, .28, .036), (57, .27, .36, .042), (31, .37, .40, .045), (13, .39, .36, .043), (-6, .37, .28, .037), (-24, .34, .19, .031), (68, .24, .15, .021), (43, .30, .19, .024), (22, .36, .19, .024), (4, .36, .16, .022), (-17, .33, .12, .019))):
        if far() and i > 5:
            continue
        a = math.radians(g); t = np.linspace(0, 1, 9)[:, None]; rh = np.linspace(.50, 1, 9) * r1; u, v = on(rh * math.cos(a), rh * math.sin(a)); n_ = S.normal(u, v); C = S.at(u, v) + n_ * (.058 + .016 * (i > 5) + .030 * t ** 1.5); d = unit(C[-1] - C[-3]); d = unit(np.array([max(d[0], .20), d[1], d[2]]) + n_[-1] * .30 + Y * (.40 if g > 30 else .10)); s = np.linspace(0, 1, 13)[1:, None]
        E = C[-1] + d * (L * s) + unit(n_[-1] * .5 + Z * .8) * (L * (.44 * s ** 2.2 - .06 * np.sin(np.pi * s))); laid(q, np.concatenate([C, E]), np.concatenate([n_, np.repeat(n_[-1:], 12, 0)]), w, **(dict(island='firelet', size=(.34, .048), n=5) if i > 5 else dict(island=f'fire{i}', n=12)), ridge=.45, skew=.2)
    c, n = S.at(*on(0., 0.)), S.normal(*on(0., 0.)); r, st = part('hip_rose', CROUP, rooted=True), part('hip_stone', CROUP, rooted=True); rosette(r, c + n * .062, n, .064, st, 12); return c + n * .05


def wings(hip):
    """The arm grows out of the rosette on the hip, away from the rider, and carries nine blades and two rows of small ones over their roots."""
    C = spline(np.array([hip, (.425, .490, 2.060), (.525, .520, 2.235), (.640, .600, 2.400), (.715, .725, 2.515)]), 60); p = part('wing_arm', CROUP, rooted=True, wings=True); T_ = unit(np.gradient(C, axis=0)); N = unit(X - T_ * (T_ @ X)[:, None]); blade(p, C, unit(np.cross(N, T_)), .054, 'arm', shape=curve([0, .3, .7, 1], [1.0, .85, .75, .40]), ridge=1.1, n=20, kind='frame')
    at = lambda a: C[int(round(lerp(59, 12, a)))]; L = (.90, 1.10, 1.17, 1.15, 1.08, .98, .86, .74, .60); W = (.078, .092, .099, .101, .099, .093, .085, .076, .065); p = part('wing', CROUP, rooted=True, wings=True)
    for i in range(9):
        a = i / 8; k = dict(elev=lerp(76, -16, a ** .92), L=L[i], w=W[i], out=lerp(.34, .40, a), lyre=lerp(.26, .06, a), bend=(.15, .13, .16, .13, .15, .13, .15, .13, .15)[i], flick=.14 + .05 * (i % 2), shingle=-lerp(.55, .16, a), n=22, twin=False)
        if i == 3:                                          # the newest feather, on the left: no name yet, shorter, still glowing. On the right hangs an old one
            q = part('wing_new', CROUP, False, rooted=True, wings=True); pinion(q, 'newborn', at(a), **{**k, 'L': .97}, kind='newborn'); q = part('wing_old', CROUP, False, rooted=True, wings=True); pinion(q, 'pin3', at(a), **k, side=-1)
        else:
            pinion(p, f'pin{i}', at(a), **k)
    q = part('wing_coverts', CROUP, rooted=True, wings=True)
    for row, (cnt, ln, wd, off) in enumerate(((9, .46, .064, .016), (8, .26, .048, .030))[:1 if far() else 2]):
        for i in range(cnt):
            a = (i + .35) / cnt; k = dict(elev=lerp(76, -22, a), L=ln * lerp(1.05, .75, a), w=wd * lerp(1, .8, a), out=lerp(.36, .40, a), lyre=.05, bend=.10, flick=.10, shingle=-lerp(.50, .18, a), n=8 if row == 0 else 5); pinion(q, f'covert{row}', at(a) + X * off, **k, kind='covert' if row else 'enamel', back=False); far() or pinion(q, f'covert{row}', at(a) - X * off * .9, **k, kind='covert' if row else 'enamel', back=-1)          # one face each: the other lies on the wing


# ================================================================================================ silk: long pinions of it, swept back as if the wind never stopped
def silk(T):
    s = np.linspace(.16, 2.31, 110); up, dn = np.linspace(1, 0, 14), np.linspace(0, 1, 26)[1:]; top = np.where(s < tack.NF + .16, tack.TOP(s), 90.); E = np.concatenate([top[:, None] * up[None], -.95 * dn[None] * np.ones((110, 1))], 1); P = tack.shell(T, s, E, .017, smooth=6, hold=.010, flare=.085); Ze = E.copy()
    y, phi = tack.frame(s); H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1); wave = .6 * np.sin(s * 2 * math.pi / .21 + 1.3 * np.sin(3.1 * s)) + .4 * np.sin(s * 2 * math.pi / .117); P = P + H[:, None] * ((np.clip(-E / .8, 0, 1) ** 1.3) * (wave * .024)[:, None])[..., None]; S = f.Surf(P, out=lambda q: q - np.stack([0 * q[..., 0], np.clip(q[..., 1], tack.CF, tack.CR), 0 * q[..., 2] + 1.62], -1)); nj = E.shape[1]; at = lambda s_, j: (np.clip((s_ - .16) / 2.15, 0, 1), np.clip(j / (nj - 1), 0, 1)); hang = lambda m: 13 + 25 * np.asarray(m) / .95          # row of the grid m metres below the widest line

    def soft(name):
        q = f.Part(name, 'AR_Soft', tack.skin_cloth, mirror=True); q.hard = False; q.loose = False; q.wings = 'cut' if name in ('sheet_fore', 'silk0', 'silk1', 'silk4') else False; return q
    for name, a, b, low, n in (('fore', .20, 1.06, lambda u: .16 + .06 * np.sin(np.pi * u), 26), ('rear', 1.40, 2.29, lambda u: .16 + .10 * ss(0, .5, u), 28)):
        u, v = np.meshgrid(np.linspace(0, 1, 6 if far() else R(n, 8)), np.linspace(0, 1, 4 if far() else R(16, 5)), indexing='ij'); q = at(lerp(a, b, u), v * hang(low(u))); G = S.at(*q) + S.normal(*q) * (.015 * far()); p = soft('sheet_' + name); p.grid(G, 'sheet_' + name, flip=p._flip(G, np.stack([0 * u + 1, 0 * u, 0 * u], -1)), kind='sheet')
    #        middle, hem (height), half width, how far out, under (a second, darker layer)
    rows = [(.36, .98, .105, .006, 0), (.53, .74, .122, .026, 0), (.73, .84, .118, .008, 0), (.92, 1.10, .100, .003, 0), (.45, .92, .10, -.006, 1), (.64, .86, .10, -.006, 1), (.83, 1.00, .09, -.006, 1), (1.50, 1.14, .095, .008, 0), (1.66, .92, .112, .026, 0), (1.83, .76, .122, .010, 0), (2.00, .66, .122, .028, 0), (2.17, .80, .105, .010, 0), (1.58, 1.02, .10, -.006, 1), (1.75, .86, .10, -.006, 1), (1.92, .78, .10, -.006, 1), (2.09, .78, .09, -.006, 1)]
    for i, (sm, zh, w, off, under) in enumerate(rows):
        if under and far():
            continue
        t = np.linspace(0, 1, 4 if far() else R(18, 5)); x = np.linspace(-1, 1, R(6, 2) + 1); a0 = .06 if i in (2, 3) else -.10; m = lerp(a0, tack.ZC - zh, t); wd = w * curve([0, .25, .6, .85, 1], [.92, 1.08, 1.0, .55, .03])(t); sl = sm + (.16 if sm > 1.2 else .11) * t ** 1.7; j = np.where(m > 0, hang(np.maximum(m, 0)), 13 + m * 30); u, v = at(sl[:, None] + x[None] * wd[:, None], j[:, None] + 0 * x[None]); G = S.at(u, v) + S.normal(u, v) * (off + .004 + .034 * (1 - x[None] ** 2) * ss(.05, .6, t)[:, None] * (.3 if under else 1) + (.010 * (1 + np.sin(np.pi * 1.5 * x[None] + 1.7 * i)) * ss(.15, .6, t)[:, None] if sm > 1.2 and not under else 0) + .05 * ss(.7, 1, t)[:, None] ** 2)[..., None]
        k = f'silk{i}'; p = soft(k); p.grid(G.transpose(1, 0, 2), k, flip=p._flip(G.transpose(1, 0, 2), np.stack([0 * u.T + 1, 0 * u.T, 0 * u.T], -1)), kind='silk_under' if under else 'silk', burn=float(ss(1.25, 1.95, sm)))
    # and three in front, from under the ember heart down between the forelegs
    z = np.linspace(1.60, .5, 60); r = np.array([T.far((0, tack.CF, max(h, 1.36)), (0, -1., 0)) for h in z]); r = f.blur(np.maximum.accumulate(r)[:, None], 6)[:, 0]
    for i, (x0, zt, zb, w, out) in enumerate(((0., 1.55, .84, .100, .052), (.165, 1.56, 1.04, .090, .030))):
        t = np.linspace(0, 1, 4 if far() else R(16, 5)); x = np.linspace(-1, 1, R(6, 2) + 1); h = lerp(zt, zb, t); wd = w * curve([0, .25, .6, .85, 1], [.85, 1.05, 1.0, .55, .03])(t); xx = x0 + .05 * i * t[:, None] + x[None] * wd[:, None]; yy = tack.CF - np.interp(h, z[::-1], r[::-1])[:, None] - out + .9 * xx ** 2 - .035 * ss(.3, 1, t)[:, None] * (1 - x[None] ** 2); G = np.stack([xx, yy, h[:, None] + 0 * xx], -1).transpose(1, 0, 2)

        def hang_on(K, V, i=i):
            a = .85 * ss(1.50, 1.12, V[:, 2])[:, None]; return BREAST(K, V) * (1 - a) + (K.one(V, skirt_fl=.5, skirt_fr=.5) if i == 0 else K.one(V, skirt_fl=.8, skirt_fr=.2)) * a
        p = f.Part(f'front{i}', 'AR_Soft', hang_on, mirror=i > 0); p.hard = False; p.loose = False; p.grid(G, f'front{i}', flip=p._flip(G, np.stack([0 * G[..., 0], 0 * G[..., 0] - 1, 0 * G[..., 0]], -1)), kind='silk', burn=0.)


def train(T, K):
    """The phoenix's tail: five long strips of silk on the horse's own tail, an ember in a gold drop at the end of each."""
    J = np.array([K.B[n][:3, 3] for n in TAIL]); line = np.array([[0, .640, 2.150], [0, .800, 2.135], [0, .985, 2.045], [0, 1.125, 1.890], [0, 1.215, 1.700]]); by = lambda x: (lambda K, V: hair.along(TAIL, x, np.arange(5.), K, .5)); wt = lambda q: np.interp(q[:, 2] - .55 * q[:, 1], (line[:, 2] - .55 * line[:, 1])[::-1], np.arange(5.)[::-1])
    for i, (end, sp, w) in enumerate(((.46, 0., .062), (.60, .125, .058), (.80, .245, .050))):
        tip = np.array([0, 1.415 - .02 * i, end]); mid = np.array([0, 1.345, lerp(1.70, end, .5)]); C = spline(np.vstack([line, mid, tip]), 40); t = np.linspace(0, 1, 40); C[:, 0] = .03 * (i > 0) + sp * ss(0, 1, t) ** .8 + (.03 * np.sin(t * 9 + i) * t); C[:, 1] += .02 * np.sin(t * 8 + 2 * i) * t; T_ = unit(np.gradient(C, axis=0)); N = unit(np.cross(T_, X)); N = N * np.sign(N[:, 1:2] + .2 * N[:, 2:3] + 1e-6); x = np.linspace(-1, 1, 2 if far() else 5); n = 5 if far() else R(28, 7); q = np.linspace(0, 1, n + 1); I = lambda A: np.stack([np.interp(q, t, A[:, k]) for k in range(3)], 1)
        wd = w * curve([0, .15, .5, .8, 1], [.55, .8, 1.05, 1.0, .30])(q); c_, n_ = I(C), I(N); G = c_[:, None] + X * (x[None] * wd[:, None])[..., None] - n_[:, None] * (.25 * wd[:, None] * x[None] ** 2)[..., None]; ws = wt(G.reshape(-1, 3)); p = f.Part(f'plume{i}', 'AR_Soft', by(ws), mirror=i > 0); p.hard = False; p.loose = True; p.grid(G.transpose(1, 0, 2), f'plume{i}', flip=p._flip(G.transpose(1, 0, 2), np.repeat(n_[None], 5, 0)), kind='plume', burn=1.)
        d = unit(T_[-1]); e = C[-1]; last = lambda K, V: hair.along(TAIL, np.full(len(V), 4.), np.arange(5.), K, .5); r, st = part(f'drop{i}', last, i > 0, loose=True, hug=0, hard=False), part(f'drop_stone{i}', last, i > 0, loose=True, hug=0, hard=False); far() or st.lathe(e + d * .012, d, [(.004, 0), (.020, .022), (.024, .042), (.015, .066), (0, .084)], 8, 'ember_drop')
        for k in range(0 if far() else 4):
            g = math.pi / 2 * k + .4; s_ = unit(X * math.cos(g) + np.cross(d, X) * math.sin(g)); tt = np.linspace(0, 1, 13)[:, None]; blade(r, e - d * .025 + d * (.135 * tt) + s_ * (.034 * np.sin(math.pi * tt ** .8) + .003), np.cross(d, s_), .012, 'claw', shape=LEAF, ridge=.9, n=7, kind='frame')


def below_the_neck():
    """FULL ties the coat under the armour to the chest, everywhere at the front of the horse, and that takes in the head: with a plate on the brow the eyelids stayed with the chest while the horse grazed. Here it ends at the foot of the neck."""
    real = horse.conform
    if getattr(real, 't7', False):
        return

    def conform(ob, cover, K, want, **k):
        return real(ob, cover, K, want, **{'zone': lambda P: ss(-.62, -.78, P[:, 1]) * ss(1.20, 1.36, P[:, 2]) * ss(2.10, 1.95, P[:, 2]), **k})
    conform.t7 = True; horse.conform = conform


def build(T, K, S):
    f.pack = pack; below_the_neck(); (tall_head if BOLD else head)(T); neck(T); breast(T); wings(croup(T)); silk(T); train(T, K)


def finish(body, K, obs):
    if os.environ.get('OUT'):
        n = sorted(((sum(len(g) - 2 for g in q.F) * (2 if q.mirror else 1), q.name) for q in f.PARTS), reverse=True); print('PARTS', ', '.join(f'{b} {a}' for a, b in n if a > (700 if f.LOD[0] > .8 else 0)))
