"""Oathlight Barding, the paladin's legendary armour (l1), for horse and pegasus. The horse carries a sun in its breast, and its light runs through every seam of the armour back to the haunches.
Polished gold plates, swept back and laid over one another; what holds them together is light. In the breast the seams are the rays of the sun itself. On each haunch burns a smaller sun, and from it blades of gold stream back over blue cloth that is closed down to the root of the tail. Nothing stands up behind the saddle."""
import json
import math
import os

import numpy as np

import build as bld
import forge as f
import tack
from armours.l1_lib import *
from forge import R, curve, lerp, spline, ss

MANE = 'none'
FULL = True
GLOW = lambda n: dict(glow=f'armour/l1_{n}_glow', strength=2.)
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/l1_main', normal='armour/l1_main_n', orm='armour/l1_main_orm', **GLOW('main')), 'AR_Fine': dict(kind='opaque', albedo='armour/l1_fine', normal='armour/l1_fine_n', orm='armour/l1_fine_orm', **GLOW('fine')),
                'WH_Feather': dict(albedo='armour/l1_feather', glow='armour/l1_feather_glow', strength=1.5), 'WH_Steel': dict(albedo='metal_albedo', normal='metal_normal', orm='metal_orm', tint='#d2b584'), 'WH_Leather': dict(albedo='leather_albedo', normal='leather_normal', orm='leather_orm', tint='#6e4836')}}
LIGHTS = [dict(at='Chest', offset=(0, -.66, 1.10), colour='#fff0d0', radius=3.0, brightness=.32), dict(at='Pelvis', offset=(0, .30, -.20), colour='#ffe4b0', radius=3.0, brightness=.28)]
LAMPS = []                                                # every light, for the painter: what stands near it is lit

BREAST = lambda K, V: K.one(V, spine_006=.58, chest=.28, breast_L=.07, breast_R=.07)          # one stiff piece from shoulder to shoulder
WALL = stiff(tack.skin_crupper(1), (0, .6, 1.64))          # everything on the croup is one shell


def part(name, skin, mirror=True, mat='AR_Main', **k):
    p = f.Part(name, mat, skin, mirror=mirror); vars(p).update(k); return p


def lamp(c, colour='#ffa640', power=1., reach=.045, to=None):
    LAMPS.append(dict(at=[float(q) for q in c], colour=colour, power=power, reach=reach, **({} if to is None else {'to': [float(q) for q in to]})))


# ================================================================================================ the head: one fitted mask in three long plates, light in the seams
def by(*q):
    """A number for every place along the face: by(l, value, l, value ...), smooth."""
    a = np.array(q, float).reshape(-1, 2); g = np.linspace(a[0, 0], a[-1, 0], 400); v = np.interp(g, a[:, 0], a[:, 1]); w = np.hanning(31); w /= w.sum(); v = np.convolve(np.pad(v, 15, mode='reflect', reflect_type='odd'), w, 'valid'); return lambda l: np.interp(l, g, v)


FACE = (-.045, .588); WIDE = 126.          # how far along the face from the poll the mask reaches (m), and how far round the skull is measured (degrees from the forehead)
KEEL = by(-.045, 8, -.01, 11, .04, 16, .09, 23, .15, 27, .20, 26, .27, 22, .35, 19, .45, 17, .53, 14, .588, 4)          # half width in degrees of the plate down the middle
BROW = by(-.045, 13, -.01, 18, .03, 27, .06, 37, .10, 47, .14, 52, .175, 51, .21, 49, .25, 50, .29, 54, .34, 55, .40, 50, .46, 41, .52, 31, .56, 21, .588, 8)          # of the plate that goes over the eye and down beside the nose
CHEEK = by(.255, 50, .285, 60, .32, 75, .36, 89, .40, 95, .44, 90, .48, 75, .52, 54, .555, 34, .578, 18)          # of the plate under it, before the cheek


def mask(T):
    """From the nostrils over the brow to the poll in one line. Eyes (17 to 27 cm from the poll, 52 to 102 degrees), ears, nostrils and bit stay free; nothing stands on it."""
    sk = tack.skin_skull; l = np.linspace(*FACE, 91); th = np.linspace(0, WIDE, 43); O = np.repeat((tack.POLL + tack.HX * l[:, None])[:, None], len(th), 1); a = np.radians(th); D = np.sin(a)[None, :, None] * X + np.cos(a)[None, :, None] * tack.HN; D = np.broadcast_to(D, O.shape); P = f.raysurf(T, O, D, .0, 9, hold=.006, reach=.5); rr = np.linalg.norm(P - O, axis=-1); cap = np.interp(l, [-.045, .0, .05, .09, .13], [.072, .092, .112, .135, .30]); rr = f.blur(np.minimum(rr, cap[:, None])[..., None], 2)[..., 0]; B = f.Surf(O + D * rr[..., None], out=lambda q: q - O)
    full = lambda l_: ss(FACE[1] + .004, FACE[1] - .07, l_) * .75 + .25          # everything runs out flat above the nostrils

    def strip(name, isl, l0, l1, a0, a1, lift, nu, nv, edges='V', arch=.0, **kw):
        q = np.linspace(0, 1, 61); L = lerp(l0, l1, q)[:, None]; t = np.linspace(0, 1, 15)[None]; A = lerp(a0(L), a1(L), t); u, v = (L - FACE[0]) / (FACE[1] - FACE[0]), A / WIDE; u, v = np.broadcast_arrays(u, v); n = B.normal(u, v); h = lift * full(L) + arch * np.sin(np.pi * np.clip(t, 0, 1)) + (.011 * np.exp(-((L - .215) / .045) ** 2) * t ** 3 if name == 'mask_brow' else 0); S = f.Surf(B.at(u, v) + n * (h + 0 * u)[..., None], out=n); p = part(name, sk, mat='AR_Fine'); p.plate(S, *((6, 1) if far() else (R(nu, 6), R(nv, 2))), isl, thick=.004, lip=.010, edges=edges, kind='mask', **kw); return S
    K = strip('mask_keel', 'mask_keel', *FACE, lambda q: 0 * q, KEEL, .025, 34, 6); W = strip('mask_brow', 'mask_brow', *FACE, lambda q: KEEL(q) - 3.5, BROW, .0165, 34, 7); C = strip('mask_cheek', 'mask_cheek', .256, .577, lambda q: BROW(q) - 5, lambda q: np.maximum(CHEEK(q), BROW(q) - 4), .0095, 22, 7)
    J = strip('mask_blade', 'mask_blade', .195, .430, by(.195, 113.5, .25, 107, .30, 101, .36, 92, .43, 82), by(.195, 115, .25, 119, .30, 118, .36, 112, .43, 97), .0065, 14, 4, edges='vV', arch=.003)
    g = part('mask_gold', sk, mat='AR_Fine'); A_ = np.linspace(0, 1, 60)
    for S, v, w, n in ((K, 1, .0034, 34), (W, 1, .0042, 34), (C, 1, .0042, 24), (J, 0, .0030, 14), (J, 1, .0034, 14)):
        roll(g, f.resample(S.at(A_, 0 * A_ + v), R(n, 6) if near() else 6), w, isl='gold', sides=5)
    if mid():                                              # the light in the seams: a thread of it all along under each edge
        b = part('mask_light', sk, mat='AR_Fine', rooted=True)
        for l0, l1, E, h in ((-.03, .565, KEEL, .0195), (.268, .560, BROW, .0125), (.120, .285, BROW, .0060)):          # the last one lies round the eye
            q = np.linspace(l0, l1, R(40, 10)); w = 3.6 * np.sin(np.pi * np.linspace(.02, .98, len(q))) ** .45; G = np.stack([(lambda u, v: B.at(u, v) + B.normal(u, v) * (h * full(q))[:, None])((q - FACE[0]) / (FACE[1] - FACE[0]), (E(q) + d) / WIDE) for d in (-1.2, 0 * w + .6 * w, w)], 1); c = np.linspace(0, .010, 3); L = np.linspace(0, l1 - l0, len(q)); b.grid(G, 'beam', flip=b._flip(G, np.broadcast_to(B.normal([.5], [.2]), G.shape)), uv=np.stack(np.meshgrid(L, c + .020, indexing='ij'), -1), size=(1., .05), band=True)
    for q in (.16, .24, .32, .40):
        lamp(B.at([(q - FACE[0]) / (FACE[1] - FACE[0])], [0.])[0] + tack.HN * .034, '#ffb84a', .35, .045)


# ================================================================================================ the neck: plates that overlap from the poll to the withers in one curve, light between them
def neck_skin(i):
    """The weights of a plate in the middle of i on the neck (0 the withers, 59 the poll), between those the kit found for six plates."""
    W = [*tack.CRINET_W, dict(neck_004=.70, neck_003=.30)]; x = float(np.clip((i - 10.8) / 8., 0, len(W) - 1)); a = min(int(x), len(W) - 2); t = x - a; q = {}
    for d, w in ((W[a], 1 - t), (W[a + 1], t)):
        for n, v in d.items():
            q[n] = q.get(n, 0) + v * w
    s = sum(q.values()); return lambda K, V: K.one(V, **{n: v / s for n, v in q.items()})


FIRST, STEP, LONG, TIP = 6.2, 8.2, 12.0, 1.9          # the six plates of the neck, in the axis's 59 steps: where the lowest begins, how far apart they lie, how long they are, how far their points stand out
SHEET = (.200, .360)                                      # every plate of the neck, the one behind the ears too, is one and the same drawing: `scale` in l1_paint.py
SWEEP = lambda v: 7.0 * v ** 1.6


def points(v):
    """The three points of a plate's rear edge on each side, one of them on the crest: 1 at a tip, 0 between two."""
    x = np.abs(((np.asarray(v, float) * 3 + .5) % 1) * 2 - 1); return .45 * (1 - x) + .55 * (1 - x ** 2.2)


def edging(p, S, r=.0036):
    """A thin gold rim along the points and along the lower edge."""
    n = R(24, 6); v = np.linspace(0, 1, n + 1); roll(p, S.at(0 * v, v) + S.normal(0 * v, v) * .0005, r, isl='gold', sides=4); u = np.linspace(0, 1, R(6, 2) + 1); roll(p, S.at(u, 0 * u + 1), r, isl='gold', sides=4)


def leaf(p, S):
    n, m = 1 if far() else R(6, 2), 24 if fine() else 12 if near() else 6          # so many round that every level has a corner at each point and between two
    U, V = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, m + 1), indexing='ij'); p.plate(S, n, m, 'scale', thick=.005, lip=.012, edges='uV', kind='scale', uv=np.stack([U * SHEET[0], V * SHEET[1]], -1), size=SHEET); edging(p, S) if near() else None          # from 26 m on the painted gold does it


def nape(T, ax, up):
    """The last plate, between neck and mask: from under the mask's end, between the ears, down behind them. The same leaf as the ones below it. Returns where its edge runs."""
    i = np.linspace(52, 66, 43); t = np.clip((i - 59) / 7, 0, 1)[:, None]; at = lambda A: np.stack([np.interp(i, np.arange(60), A[:, k]) for k in range(3)], -1); C = lerp(at(ax), tack.POLL - tack.HN * .030, t); U = unit(lerp(at(up), tack.HN, t)); half = by(52, 68, 56, 62, 59, 50, 61.5, 33, 63.5, 23, 66, 17)(i); q = np.linspace(0, 1, 29); a = np.radians(half[:, None] * q[None]); O = np.repeat(C[:, None], 29, 1); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * U[:, None]
    P = f.raysurf(T, O, D, .0, 9, hold=.006, reach=.5); d = np.minimum(np.linalg.norm(P - O, axis=-1), np.interp(i, [57, 60, 62, 66], [.40, .20, .150, .125])[:, None]); d = f.blur(d[..., None], 3)[..., 0]; B = f.Surf(O + D * d[..., None], out=lambda z: z - O); Q, V = np.meshgrid(np.linspace(0, 1, 15), np.linspace(0, 1, 49), indexing='ij')
    rear = lambda V: (FIRST + 6 * STEP - 52) / 14 + TIP / 14 * (1 - points(V)) - .20 * V ** 1.6; u = np.clip(lerp(rear(V), 1., Q), 0, 1); n = B.normal(u, V); S = f.Surf(B.at(u, V) + n * (.011 + .019 * (1 - Q) ** 1.1 + .006 * np.exp(-(V / .12) ** 2) * (1 - Q) + .005 * (points(V) - .5) * (1 - Q))[..., None], out=n)
    sk = lambda K, V: K.one(V, skull=.45, neck_004=.55); leaf(part('nape', sk), S); return sk, lambda v: 52 + 14 * rear(v), lambda i_: np.interp(i_, i, half)


def scales(T):
    """Six broad plates of steel with a thin gold rim, each on its own joint of the neck and lying over the one behind it. Their flutes run on from plate to plate, so the eye follows the neck and not the edges."""
    N = neck(T, 2, 59.4, n=81, m=49, span=(126, 104)); q = lambda i: np.clip((np.asarray(i, float) - 2) / 57.4, 0, 1); reach = by(2, .88, 16, .92, 30, .92, 45, .85, 59.4, .64); ax, tan, up = tack.neck_axis(T); on_ = lambda A, i: np.stack([np.interp(i, np.arange(60), A[:, k]) for k in range(3)], -1)
    on = lambda i, v, h: (lambda u: N.at(u, v) + N.normal(u, v) * np.asarray(h)[..., None])(q(i)); top = nape(T, ax, up)

    def under(name, sk, edge, side, w=False):                       # a thread of light on the plate behind, just past this one's edge
        if mid():
            k = [0, 1, 2] if near() else [0, 2]; v = np.linspace(.0, .985, (24 if fine() else 12 if near() else 6) + 1); e = edge(v); W_ = np.stack([on(e + d, side(e, v), np.full_like(v, h)) for d, h in np.array(((.40, .0215), (-.15, .0205), (-.42, .0190)))[k]], 1); L = part(name, sk, rooted=True, wings=w); L.grid(W_, 'gap', flip=L._flip(W_, np.repeat(N.normal(q(e), side(e, v))[:, None], 3, 1)), uv=np.stack(np.meshgrid(np.linspace(0, .5, len(v)), np.array([.004, .026, .046])[k], indexing='ij'), -1), size=(1., .05), band=True)
    for k in range(6):
        a = FIRST + STEP * k; b = min(a + LONG, 59.2); sk = neck_skin((a + b) / 2 + (3 if k == 5 else 0)); Q, V = np.meshgrid(np.linspace(0, 1, 13), np.linspace(0, 1, 49), indexing='ij'); i = np.maximum(lerp(a + TIP * (1 - points(V)), b, Q) - SWEEP(V) * lerp(1., .85, Q), 2.); v = V * reach(i); S = f.Surf(on(i, v, .015 + .015 * (1 - Q) ** 1.2 + .010 * np.exp(-(v / .075) ** 2) + .005 * (points(V) - .5)), out=N.normal(q(i), v)); w = 'cut' if k == 0 else False
        leaf(part(f'scale{k}', sk, wings=w), S)
        if k:
            under(f'scale{k}_light', sk, lambda v, a=a: a + TIP * (1 - points(v)) - SWEEP(v), lambda e, v: v * reach(e), 'cut' if k < 3 else False)
        c = S.at([0.], [0.])[0]; t_, u_ = unit(on_(tan, a)), unit(on_(up, a)); t = np.linspace(0, 1, R(9, 4)); k_ = 1.05 - .25 * abs(k - 2.5) / 2.5          # and what grows on the crest lies back: a low tongue of gold from under each edge
        C = c + t_ * .050 - t_[None] * (.165 * k_ * t)[:, None] + u_[None] * ((.030 * t ** 1.5 - .004) * k_)[:, None]; bar(part(f'scale{k}_fin', sk, False, 'AR_Fine', rooted=True, wings=w), C, .013, .030, u_, 'goldfin', scale=np.interp(t, [0, .25, .55, .85, 1], [.55, 1., .80, .34, .04]) * k_); lamp(c + u_ * .012 - t_ * .02, '#ffb84a', .55, .040)
    sk, edge, half = top; under('nape_light', sk, edge, lambda e, v: half(e) * v / np.interp(e, [0, 59], (126, 104)))


# ================================================================================================ a sun and the plates between its rays
class Field:
    """A surface measured in metres from one place on it: x towards the tail, y down."""

    def __init__(s, S, u, v):
        a = np.linspace(0, 1, 241); g = lambda P: np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; lu, lv = g(S.at(a, 0 * a + v)), g(S.at(0 * a + u, a)); s.S, s.a, s.at = S, a, (u, v); s.lu, s.lv = lu - np.interp(u, a, lu), lv - np.interp(v, a, lv)

    def uv(s, x, y):
        return np.interp(x, s.lu, s.a), np.interp(y, s.lv, s.a)

    def room(s, deg):
        """How far one can go that way before the surface ends."""
        c, q = math.cos(math.radians(deg)), math.sin(math.radians(deg)); return min((s.lu[-1] if c > 0 else -s.lu[0]) / max(abs(c), 1e-6) if abs(c) > .02 else 9., (s.lv[-1] if q > 0 else -s.lv[0]) / max(abs(q), 1e-6) if abs(q) > .02 else 9.)


RAY = (.46, .17)          # the drawing all blades share: along, across; its middle is the ridge


def faces(p, at, mid_, peak, w, rim=.15, across=None):
    """Two hollow faces that meet in a hard ridge, bevelled, with a rim a finger thick that narrows towards the point. at(q): the points of a long strip and its normals, for q across (0 one edge, 1 the other); peak: height of the ridge along the blade; w: its width there."""
    t = np.linspace(0, 1, 41)[:, None]; x = np.linspace(0, 1, 13)[None]; un = np.linspace(0, 1, (2 if far() and rim > 1 else R(14, 4)) + 1); xn = np.array(across or ([0, .10, .30, .62, 1] if near() else [0, .3, 1] if mid() else [0, 1]))
    for q, V, d in ((mid_ * x, .5 * xn, 1), (1 - (1 - mid_) * x, 1 - .5 * xn, -1)):
        P, n = at(q + 0 * t); P = P + n * (peak * x ** 1.3 - .0035 * (1 - ss(0, .12, x)))[..., None]; B = f.Surf(P, out=n); U_, V_ = np.meshgrid(un, V, indexing='ij'); p.plate(B, len(un) - 1, len(xn) - 1, 'ray', u=un, v=xn, edges='', kind='ray', uv=np.stack([U_ * RAY[0], V_ * RAY[1]], -1), size=RAY)
        if f.LOD[0] > rim:
            a, m = B.at(un, 0 * un), B.normal(un, 0 * un); inn = unit(B.at(un, 0 * un + .3) - a + 1e-9); z = np.interp(un, t[:, 0], np.broadcast_to(w, t.shape)[:, 0]); th = np.minimum(.009, .35 * z + .002)[:, None]; b = a - m * th; G = np.stack([a, b, b + inn * np.minimum(.012, .30 * z)[:, None] - m * th * .3], 1); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(a, axis=0), axis=1))]; uv = np.zeros(G.shape[:2] + (2,)); uv[..., 0] = L[:, None]; uv[..., 1] = [.004, .013, .025]; p.grid(G, 'rim', flip=p._flip(G, np.repeat(-inn[:, None], 3, 1)), uv=uv, size=(1., .04), band=True)


def blade(name, F, skin, up, lo, r0, L, c, lift, cut=.48, most=.030, tilt=.012, over=0., **say):
    """One forged blade from a sun outwards, between the angles up(r) and lo(r): two hollow faces that meet in a hard ridge, bevelled edges a finger thick. From `cut` of its length on both edges run to the point, which lies at c between them (0 the upper edge): so the point is swept, one edge hollow and one full. over: a shorter, slimmer blade lies on its root, that part of its length long."""
    S = F.S; t = np.linspace(0, 1, 41)[:, None]; mid_ = lerp(.5, c, .45); p = part(name, skin, **say)

    def edges(t):
        r = r0 + (L - r0) * t; tip = lerp(up(r), lo(r), c); k = np.clip((t - cut) / (1 - cut), 0, 1); a0, a1 = lerp(up(r), tip, k ** (1.4 if c < .5 else .84)), lerp(lo(r), tip, k ** (.84 if c < .5 else 1.4)); return r, a0, a1, np.minimum(.36 * r * (a1 - a0) / 2, most) * (.35 + .65 * ss(0, .14, t))

    def at(q, t=t, more=0.):
        r, a0, a1, _ = edges(t); a = lerp(a0, a1, q); u, v = F.uv(r * np.cos(a), r * np.sin(a)); n = S.normal(u, v); return S.at(u, v) + n * (lift + more + tilt * q * (1 - t) + .024 * t ** 2)[..., None], n
    r, a0, a1, peak = edges(t); faces(p, at, mid_, peak, r * (a1 - a0))
    if over and near():
        T_ = t * over; r, a0, a1, peak = edges(T_); g = .66 * np.interp(t, [0, .50, 1], [.86, 1., .0])

        def on_(q):
            y = np.clip(mid_ + (q - .5) * g, 0, 1); x = np.minimum(y / mid_, (1 - y) / (1 - mid_)); return at(y, T_, peak * np.clip(x, 0, 1) ** 1.3 + .008)
        faces(p, on_, .5, .55 * peak * ss(1.02, .55, t), r * (a1 - a0) * g, *(() if fine() else (9., [0, .35, 1])))



def rays(name, F, skin, seams, long, bends, r0, tip, lift=.036, ends=False, front=None, **say):
    """Blades round a sun, each a little above the next. The seams between them leave the core and bend with the wind; light stands in them, deep between the blades and a second row under them. seams, bends: degrees, 0 to the tail, 90 down; ends: the first and the last seam lie on the horse's middle."""
    N = len(seams); K_ = np.arange(N); way = lambda k, r: np.radians(np.interp(k, K_, seams) + np.interp(k, K_, bends) * np.clip((r - r0) / .5, 0, 1.4) ** 1.15); gap = lambda r: (.0030 + .0080 * np.exp(-(r - r0) / .09)) / r
    long = [min(L, .965 * F.room((seams[i] + seams[i + 1]) / 2 + (bends[i] + bends[i + 1]) / 2 * .7)) for i, L in enumerate(long)]
    for i, L in enumerate(long):
        blade(f'{name}{i}', F, front(i) if front else skin, lambda r: way(i, r) + gap(r), lambda r: way(i + 1, r) - gap(r), r0, L, tip[i], lift, over=.52, **say)
    for i in range(1, N - 1):                              # the second row: under each seam a shorter blade, its point shows between the two above it
        L = .5 * (long[i - 1] + long[i]); blade(f'{name}_under{i}', F, throat if front and i == 1 else skin, lambda r: way(i - .36, r), lambda r: way(i + .36, r), r0 + .03, .74 * L, .5, lift - .024, cut=.45, most=.009, tilt=0., **say)
    g = part(name + '_aura', skin, rooted=True, **say)
    for i in range(0 if ends else 1, N if ends else N - 1):          # the light: a thin tongue in each seam, white at the core, out before the blades part
        L = min(long[max(i - 1, 0)], long[min(i, N - 2)]); t = np.linspace(0, 1, R(8, 3) + 1); x = np.array([-1., 1.]) if 0 < i < N - 1 else np.array([0., 1.]) if i == 0 else np.array([-1., 0.]); r_ = r0 * .7 + (r0 + .56 * (L - r0) - r0 * .7) * t; h = .017 * (1 - t) ** .6; a = way(i, r_)[:, None] + (h / r_)[:, None] * x[None]; u, v = F.uv(r_[:, None] * np.cos(a), r_[:, None] * np.sin(a)); n = F.S.normal(u, v); P = F.S.at(u, v) + n * (lift - .008); U_, V_ = np.meshgrid(t * .30, .08 + .06 * x, indexing='ij'); g.grid(P, 'aura', flip=g._flip(P, n), uv=np.stack([U_, V_], -1), size=(.30, .16), kind='aura')


def sun(name, B, skin, mirror, k=1., **say):
    """The core: a burning disc in a heavy ring, and over its rim twelve pointed lids, forged like the blades."""
    c = part(name, skin, mirror, 'AR_Fine', rooted=True, **say); c.lathe(B(0, 0, -.004), B.n, [(.086 * k, 0), (.080 * k, .014), (.052 * k, .026), (0, .031)], seg=28, island='sun', ref=B.t); g = part(name + '_wreath', skin, mirror, 'AR_Fine', rooted=True, **say)
    roll(g, ring_of(B, .090 * k, R(48, 12), z=.010), .0095 * k ** .5, up=B.n, isl='gold', closed=True, sides=6); t = np.linspace(0, 1, R(6, 2) + 1)[:, None]; x = np.linspace(0, 1, 3 if near() else 2)[None]
    for j in range(12):
        a = math.radians(30 * j); far_ = (.142 if j % 2 == 0 else .114) * k; e, o = B.s * math.cos(a) + B.t * math.sin(a), -B.s * math.sin(a) + B.t * math.cos(a); r = lerp(.055 * k, far_, t); w = .0205 * k * np.interp(t, [0, .30, 1], [.62, 1., 0.]); z = (.030 + .012 * np.sin(np.pi * t) - .024 * t ** 1.6 + .011 * x * (1 - .6 * t)) * k
        for d in (-1, 1):
            P = B.c + e * (r + 0 * x)[..., None] + o * (d * w * (1 - x))[..., None] + B.n * z[..., None]; U_, V_ = np.meshgrid(t[:, 0] * .084, (.5 + d * .5 * (1 - x[0])) * .037, indexing='ij'); g.grid(P, 'petal', flip=g._flip(P, np.broadcast_to(B.n, P.shape)), uv=np.stack([U_, V_], -1), size=(.084, .037), kind='petal')
    lamp(B(0, 0, .035), '#ffd070', 2.6 * k, .11 * k)


def breathing(K, V):
    """The front blades of the breast: as the breast plate, but what it has of the ribcage hangs on the joints of the breath. They open 2 to 3 cm with every breath of the horse, and the light behind them comes out."""
    W = tack.skin_peytral(K, V).copy(); a = [K.ix[n] for n in ('spine_006', 'chest')]; W[:, K.ix['breath_L']] += W[:, a].sum(1); W[:, a] = 0; return W


def throat(K, V):
    """The blades that stand up before the neck: half with the breast, half with the coat behind them, all in one piece. So they lean out when the horse grazes and the neck doesn't go through them."""
    at = np.array([[.08, -1.22, 1.80]]); return np.repeat(.5 * BREAST(K, at) + .5 * K.near(at, 12), len(V), 0)


def breast(T):
    """The sun sits where the breastbone is. Its upper rays bend back along the shoulder, the lower ones under it: they all end up flowing towards the tail."""
    ph = [0, 30, 60, 85, 104]; S = round_chest(T, curve(ph, [1.86, 1.92, 2.00, 2.00, 1.96]), curve(ph, [1.27, 1.29, 1.36, 1.46, 1.56])); v = .455; c, n = S.at([0.], [v])[0], S.normal([0.], [v])[0]; c[0] = n[0] = 0; print('PARTS breast sun at', c.round(3), 'faces', n.round(2)); F = Field(S, 0., v)
    rays('ray', F, tack.skin_peytral, (-90, -58, -28, 1, 29, 57, 90), (.32, .56, .80, .84, .48, .24), (0, 17, 12, -3, -14, -10, 0), .105, (.72, .72, .60, .40, .28, .26), ends=True, front=lambda i: breathing if i else throat, wings='cut'); sun('sun', Bay(c + n * .036, n, Z), BREAST, False)


# ================================================================================================ the croup
def rump(T, low, y0=.215, ahead=0., off=0., n=49, m=33, flare=.0):
    """The haunches from the saddle to the root of the tail as rings that turn from upright to lying back, as the plates of the neck do: u from the saddle to the tail, v from the crest down to the height low(u). What hangs below the widest line keeps the reach it has there."""
    u, v = np.linspace(0, 1, n), np.linspace(0, 1, m); z1 = np.array([low(q) for q in u], float); v1 = .62; ph, ti = np.radians(90 + 78 * u ** 1.25), np.radians(40 * u ** 1.1); Up = np.stack([0 * u, np.sin(ti), np.cos(ti)], -1); Sd = np.stack([np.sin(ph), -np.cos(ph), 0 * u], -1); th = np.radians(90 * np.minimum(v / v1, 1)); hang = np.clip((v - v1) / (1 - v1), 0, 1)
    D = np.cos(th)[None, :, None] * Up[:, None] + np.sin(th)[None, :, None] * Sd[:, None]; D /= np.linalg.norm(D, axis=-1, keepdims=True); O = np.zeros(D.shape); O[..., 1] = lerp(y0 - ahead * ss(.50, 1., v)[None], .44, (u ** .8)[:, None]); O[..., 2] = tack.ZC - hang[None] * (tack.ZC - z1)[:, None]
    d = np.linalg.norm(f.raysurf(T, O, D, off, 8, hold=.006) - O, axis=-1); j = int(np.searchsorted(v, v1)); d[:, j:] = np.maximum.accumulate(d[:, j:], 1) + flare * hang[None, j:] ** 1.3; return f.Surf(O + D * d[..., None], out=D)


CREST = (.16, .08)


def crest(S, n=6, half=.062):
    """A slim ridge of pointed plates along the spine, from the saddle to the root of the tail, thin light under each."""
    F = Field(S, .5, 0.); L = F.lu[-1] - F.lu[0]; step = (L - .02) / n; hv = lambda x: np.interp(half * x, F.lv - F.lv[0], F.a)
    for k in range(n):
        a, b = .005 + step * k - (.035 if k else 0), .005 + step * (k + 1); t = np.linspace(0, 1, 13)[:, None]; x = np.linspace(0, 1, 9)[None]; wide = 1 - .30 * k / n; e = b + .030 - .070 * x ** .9; u = np.clip(lerp(a, e, t) / L, 0, 1); v = hv(x * wide) + 0 * u; h = S.normal(u, v); P = S.at(u, v) + h * (.034 + .016 * t ** 1.5 + .016 * (1 - x) ** 1.3 - .006 * x)[..., None]; P[:, 0, 0] = 0; B = f.Surf(P, out=h); nu, nv = R(4, 1), R(5, 2); U, V = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing='ij')
        part(f'mantle{k}', WALL).plate(B, nu, nv, 'crest', thick=.007, lip=.010, edges='UV', kind='crest', uv=np.stack([U * CREST[0], V * CREST[1]], -1), size=CREST)
        if k < n - 1 and mid():
            x = np.linspace(0, .92, nv + 1); e = b + .030 - .070 * x ** .9; G = np.stack([S.at(np.clip((e + d) / L, 0, 1), hv(x * wide)) + S.normal(np.clip((e + d) / L, 0, 1), hv(x * wide)) * (.040 + .015 * (1 - x) ** 1.3)[:, None] for d in (-.012, .005)], 1); p = part(f'mantle{k}_light', WALL, rooted=True); p.grid(G, 'gap', flip=p._flip(G, np.repeat(S.normal(e / L, 0 * x)[:, None], 2, 1)), uv=np.stack(np.meshgrid(np.linspace(0, .1, len(x)), [.004, .020], indexing='ij'), -1), size=(1., .05), band=True)


HIP = np.array([.38, .32, 1.94])          # about where the small sun sits


def haunch(T):
    """A wing on each haunch: a small sun behind the saddle, and from it long blades stream back to the tail with the fall of the croup, as the blades in the breast do."""
    S = rump(T, lambda u: 1.45); i, j = np.unravel_index(np.linalg.norm(S.P - HIP, axis=-1).argmin(), S.P.shape[:2]); at = (i / (S.P.shape[0] - 1), j / (S.P.shape[1] - 1)); print('PARTS hip sun at', np.round(at, 2), S.P[i, j].round(2)); F = Field(S, *at)
    rays('beam', F, WALL, (-84, -48, -21, 2, 24, 47, 78), (.30, .60, .84, .86, .66, .42), (22, 15, 8, 1, -7, -15, -20), .070, (.74, .70, .60, .48, .34, .26), lift=.040); c, n = S.at([at[0]], [at[1]])[0], S.normal([at[0]], [at[1]])[0]; sun('hip', Bay(c + n * .034, n, Z), WALL, True, .70); crest(S)


# ================================================================================================ the legs
def greaves(T, K):
    """Three plates over each cannon bone and two over the leg above it, each lying over the one below, drawn out into a point in front; the lowest of the upper two covers the knee. Each is stiff on its own bone, so knee, hock and fetlock stay free."""
    SHIN, KNEE = ((.06, .36, .13), (.30, .58, .13), (.52, .80, .15)), ((.10, .50, .13), (.42, .84, .20))
    for leg, a, b, wide, rows in (('fore', 'forefoot_L', 'f_toe_L', 122, SHIN), ('hind', 'hind_foot_L', 'r_toe_L', 122, SHIN), ('knee', 'forearm_L_001', 'forefoot_L', 100, KNEE), ('hock', 'lower_leg_L_001', 'hind_foot_L', 88, KNEE)):
        A, E = K.B[a][:3, 3], K.B[b][:3, 3]; ax = unit(E - A); fw = unit(-Y - ax * (-Y @ ax)); sd = np.cross(ax, fw); long = np.linalg.norm(E - A); h, g = np.meshgrid(np.linspace(-.05, 1.08, 45), np.linspace(-wide, wide, 41), indexing='ij'); O = A + ax * (h * long)[..., None]; a_ = np.radians(g); D = fw * np.cos(a_)[..., None] + sd * np.sin(a_)[..., None]; G = f.Surf(f.raysurf(T, O, D, .0, 4, hold=.004, reach=.16), out=D); sk = lambda K, V, a=a: K.one(V, **{a: 1}); U_ = lambda h: np.clip((h + .05) / 1.13, 0, 1); print('PARTS leg', leg, 'long', round(long, 3), 'from', A.round(2), 'to', E.round(2))
        for k, (h0, h1, pt) in enumerate(rows):
            p = part(f'greave_{leg}{k}', sk); nu, nv = R(5, 1), R(8, 2); t, m = np.meshgrid(np.linspace(0, 1, 13), np.linspace(0, 1, 13), indexing='ij')
            for d in (-1, 1):                              # two faces that meet in a hard ridge in front
                low = h1 + pt * m ** 1.3; up = h0 - (.10 * m ** 1.6 if k == 0 else 0); u = U_(lerp(up, low, t)); v = .5 + d * .5 * (1 - m) * (1. if k == 0 else .97); n = G.normal(u, v); P = G.at(u, v) + n * (.007 + .019 * t ** 1.5 + .018 * m ** 2.2 + (.013 * (1 - t) ** 3 if k == 0 else 0))[..., None]; S = f.Surf(P, out=n); U, M = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing='ij'); p.plate(S, nu, nv, 'greave', thick=.007, lip=.008, edges='uUv' if k == 0 else 'Uv', kind='greave', uv=np.stack([U * .15, (.5 + d * .5 * (1 - M)) * .30], -1), size=(.15, .30)); w = np.linspace(0, 1, nv + 1); roll(p, S.at(0 * w + 1, w), .0036, isl='gold', sides=4)
            if k < len(rows) - 1 and mid():
                v = np.linspace(.03, .97, 2 * nv + 1); e = h1 + pt * (1 - np.abs(2 * v - 1)) ** 1.3; X_ = np.stack([G.at(U_(e + d), v) + G.normal(U_(e + d), v) * (.0115 + .012 * (1 - np.abs(2 * v - 1)) ** 2.2)[:, None] for d in (-.025, .013)], 1); L = part(f'greave_{leg}{k}_light', sk, rooted=True); L.grid(X_, 'gap', flip=L._flip(X_, np.repeat(G.normal(U_(e), v)[:, None], 2, 1)), uv=np.stack(np.meshgrid(np.linspace(0, .3, len(v)), [.004, .020], indexing='ij'), -1), size=(1., .05), band=True)


# ================================================================================================ cloth
HEM_F = lambda q: 1.235 - .055 * np.sin(np.pi * np.clip(q * 1.05, 0, 1)) + .22 * ss(.66, 1., q) ** 1.3
TOP_F = lambda q: 1.80 - .045 * ss(.16, .0, q) - .30 * ss(.44, .68, q)          # under the breast plates up to the neck; beside the saddle it ends below the pad
HEM_R = lambda q: 1.47 - .27 * ss(-.04, .40, q) + .16 * ss(.80, 1., q)


def below(skin, flat=True, grip=.026, fade=.10):
    """Cloth that lies under a hard piece goes with that piece, and only what hangs out below its edge swings: so it can't come through the plates it is fastened to. flat: how far beside the piece a point lies, seen from outside; otherwise how far away."""
    def w(K, V):
        W = skin(K, V); P, H = [], []
        for p in f.PARTS:
            if p.mat == 'AR_Main' and getattr(p, 'hard', True) and p.name.startswith(('ray_under', 'beam', 'mantle')) and p.V:
                v = np.concatenate(p.V); h = p.skin(K, v)
                for m in ((np.array([1, 1, 1]), h),) + (((np.array([-1, 1, 1]), h[:, [K.ix[bld.swap(n)] for n in K.names]]),) if p.mirror else ()):
                    F = [q for q in p.F if len(q) == 4] or p.F; c = np.array([[q[j % len(q)] for j in range(4)] for q in F]); P += [v * m[0], v[c].mean(1) * m[0]]; H += [m[1], m[1][c].mean(1)]
        P, H = np.concatenate(P), np.concatenate(H); o = np.stack([V[:, 0], V[:, 1] - np.clip(V[:, 1], tack.CF, .62), 0 * V[:, 0]], 1); o /= np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-9)
        for a in range(0, len(V), 200):
            d = P[None] - V[a:a + 200, None]; z = np.einsum('ijk,ik->ij', d, o[a:a + 200]); l = np.sqrt(np.maximum((d * d).sum(-1) - z * z, 0)) if flat else np.sqrt((d * d).sum(-1)); l = np.where((z > -.03) & (z < .14), l, 9.) if flat else l; near = l.min(1); g = np.exp(-.5 * (l / .022) ** 2 + .5 * (near[:, None] / .022) ** 2) * (l < near[:, None] + .08); c = (1 - ss(grip, grip + fade, near))[:, None]; W[a:a + 200] = W[a:a + 200] * (1 - c) + (g @ H) / g.sum(1, keepdims=True) * c
        return W
    return w


def drape(T, name, s0, s1, top, hem, folds, off=.018, flare=.040):
    """Blue cloth, whole: hangs from under the plates in long folds, its hem in soft points."""
    n = folds * (6 if fine() else 4) + 1; s = np.linspace(s0, s1, n); q = (s - s0) / (s1 - s0); m = 6 if far() else R(18, 5) if near() else 5; t = np.linspace(0, 1, m + 1); e0 = top(q) - tack.ZC; h = hem(q) - tack.ZC; E = e0[:, None] + (h - e0)[:, None] * t[None]; E = np.where(E > 0, np.degrees(E / .42), E); P = tack.shell(T, s, E, off, smooth=5, hold=.008, flare=flare)
    y, ph = tack.frame(s); D = np.stack([np.sin(ph), -np.cos(ph), 0 * ph], -1); fold = .6 * np.sin(2 * math.pi * q * folds) + .25 * np.sin(2 * math.pi * q * folds * .5 + 1.); P += D[:, None] * (.016 * fold[:, None] * t[None] ** 1.6 - .011 * ss(1.42, 1.52, P[..., 2]) * (1 - .6 * ss(.16, .0, t)[None]))[..., None]; P[..., 2] += (.026 * (1 - np.abs(np.sin(math.pi * q * folds)) ** .8))[:, None] * ss(.62, 1., t)[None]
    if far():                                              # shaped as finely as on level 2, or it would bulge over the sun; then every second and every third line
        P = (P - D[:, None] * .012 * ss(1.40, 1.50, P[..., 2:]))[::2, ::3]
    p = part(name, below(tack.skin_cloth), hard=False, wings='cut'); p.grid(P, name, flip=p._flip(P, f.Surf(P, out=lambda z: z - np.array([0, 0, 1.6])).normals()), kind='cloth', folds=float(folds)); roll(part(name + '_cord', p.skin, hard=False, wings='cut'), (P[:, 0] + D * .004)[::1 if fine() else 2], .0075, isl='gold', sides=6) if near() else None; return P


def seat(K, V):
    """The cloth over the haunches: beside the tail it goes partly with the thigh under it, or a kick pushes the coat through."""
    W = tack.skin_cloth(K, V); a = (.62 * ss(.78, .94, V[:, 1]) * ss(1.74, 1.60, V[:, 2]) * ss(1.24, 1.38, V[:, 2]))[:, None]; return W * (1 - a) + K.near(V, 12) * a


def housing(T, folds=7):
    """The cloth over the haunches: closed over the middle and down to the root of the tail, on both sides of it to the hem. Its rear edge is trimmed like the hem."""
    n = folds * (6 if fine() else 4 if mid() else 2) + 1; m = 4 if far() else R(20, 7); S = rump(T, lambda u: HEM_R(u), ahead=.09, off=.009, n=61, m=41, flare=.030); q = np.linspace(0, 1, n)[:, None]; v = np.linspace(0, 1, m + 1)[None]; q_, v_ = q + 0 * v, v + 0 * q; P = S.at(q_, v_); N = S.normal(q_, v_); t = np.clip((v - .62) / .38, 0, 1); fold = .6 * np.sin(2 * math.pi * q * folds) + .25 * np.sin(math.pi * q * folds + 1.)
    P = P + N * (.016 * fold * t ** 1.5 + .010 * ss(.68, .92, q_) * ss(.25, .50, v_))[..., None]; P[..., 2] += .026 * (1 - np.abs(np.sin(math.pi * q * folds)) ** .8) * ss(.62, 1., t); P[:, 0, 0] = 0; p = part('cloth_rear', below(seat), hard=False, wings='cut'); p.grid(P, 'cloth_rear', flip=p._flip(P, N), kind='cloth', folds=float(folds))


# ================================================================================================ the wings of the pegasus
LEAF = (.24, .27)


def coverts(W):
    """A row of gold feathers from the arm back over the white ones, each lying half over the next, swept towards the wing's end."""
    for bone, on_, u0, u1, n, long, half, turn in (('elbow', 'forearm', W.ELBOW + .13, W.WRIST - .10, 7, (.25, .31), .098, (24, 34)), ('wrist', 'hand', W.WRIST + .09, W.END - .06, 4, (.29, .20), .078, (40, 58))):
        _, along, up, ahead = W.at(bone); S = W.surf(u0 - .05, u1 + .05, .10, .30, off=.022)
        for k in range(n):
            c = k / (n - 1); a = math.radians(lerp(*turn, c)); d = unit(-ahead * math.cos(a) + along * math.sin(a)); side = unit(along * math.cos(a) + ahead * math.sin(a)); L = lerp(*long, c); o = S.at([(.05 + (u1 - u0) * c) / (u1 - u0 + .10)], [.5])[0]; t = np.linspace(0, 1, 41)[:, None]; w = half * np.interp(t, [0, .30, .50, 1], [.72, 1., 1., .02]); lean = .30 * half * np.clip((t - .5) / .5, 0, 1) ** 1.5; X_ = lambda q: o + d * (t * L + 0 * q)[..., None] + side * (w * (q - .5) * 2 + lean)[..., None]
            g, y = np.linspace(0, 1, 15), np.linspace(0, 1, 9); Q = X_(np.broadcast_to(y[None], (41, 9)))[np.round(g * 40).astype(int)]; h = np.full(Q.shape[:2], np.nan)
            for i, j in np.ndindex(*h.shape):              # how high the white feathers stand under it
                z = W.T.far(Q[i, j] - up * .06, up, .16); h[i, j] = np.nan if z is None or not np.isfinite(z) else z - .06
            h = f.blur(f.fillnan(h), 3) if np.isfinite(h).any() else 0 * h; h = np.maximum(h, max(h.mean() * .5, 0)); H = f.Surf(np.stack([h, 0 * h, 0 * h], -1))
            at = lambda q: (X_(q) + up * (H._s(H.P, t + 0 * q, q)[..., 0] + .016 + .016 * t ** 2 + .012 * (.5 - q))[..., None], np.broadcast_to(up, q.shape + (3,)))
            faces(part(f'wing_covert_{on_}{k}', W.on(on_)), at, .5, .20 * w, 2 * w, 0. if fine() else 9.)


def build_wings(T, K, S, W):
    """Gold leaves along the front edge, laid like covert feathers from the shoulder outwards, a seam of light along the edge itself. Each bone has its own, so nothing breaks at elbow and wrist."""
    for name, u0, u1, n, a0, a1, off, joint in (('upper', .50, W.ELBOW - .15, 1, -.20, .34, (.034, .052, .052, .046), 'arm'), ('fore', W.ELBOW + .08, W.WRIST - .08, 5, -.17, .40, (.028, .030, .030), 'forearm'), ('hand', W.WRIST + .08, W.END, 3, -.28, .38, (.024, .026, .024), 'hand')):
        s = W.surf(u0, u1, a0, a1, off=.020); lift = lambda V: np.interp(V, np.linspace(0, 1, len(off)), off) - .020; w = 1 / n
        for k in range(n):
            t, q = np.meshgrid(np.linspace(0, 1, 17), np.linspace(0, 1, 21), indexing='ij'); m = np.where(q < .64, q / .64, (1 - q) / .36); out = lambda m, k=k: np.minimum((k + 1) * w - .30 * w + .62 * w * m ** 1.15, 1.); u = lerp(max(0, k * w - .20 * w), out(m), t); N = s.normal(u, q); P = s.at(u, q) + N * (lift(q) + .013 * t ** 1.3 + .005 * m ** 2)[..., None]; B = f.Surf(P, out=N); nu, nv = R(8, 2), R(10, 3); U, V = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing='ij'); p = part(f'wing_{name}{k}', W.on(joint)); p.plate(B, nu, nv, 'wingleaf', thick=.005, lip=.010, edges='uUvV' if near() else 'uU', kind='wing', uv=np.stack([U * LEAF[0], V * LEAF[1]], -1), size=LEAF); z = np.linspace(0, 1, nv + 1); roll(p, B.at(0 * z + 1, z), .0034, isl='gold', sides=4) if near() else None
        us = np.linspace(.03 if name != 'fore' else .14, .97 if name != 'upper' else .80, R(22, 5)); vv = -a0 / (a1 - a0); C = s.at(us, 0 * us + vv) + s.normal(us, 0 * us + vv) * (lift(vv) + .006); roll(part(f'wing_{name}_light', W.on(joint), rooted=True), C, .0062, isl='light', sides=5)
    coverts(W)
    for joint in ('elbow', 'wrist'):
        c, along, up, ahead = W.at(joint); u = {'elbow': W.ELBOW, 'wrist': W.WRIST}[joint]; s = W.surf(u - .01, u + .01, .24, .28, off=.030); q, n = s.at([.5], [.5])[0], s.normal([.5], [.5])[0]; p = part('cap_' + joint, W.on(joint), rooted=True); p.lathe(q, n, [(.088, .0), (.078, .020), (0, .034)] if far() else [(.085, -.01), (.090, .008), (.060, .018), (0, .034)] if not near() else [(.085, -.01), (.090, .008), (.078, .020), (.060, .018), (.040, .030), (0, .034)], seg=16, island='cap')
    if near():
        for i in range(2, 11):                             # a gold shaft on each long feather
            q = W.feather(i); a = np.linspace(.02, .80, R(12, 4) if near() else 3); p = part(f'rib{i}', W.with_shaft(i), rooted=True); bar(p, W.shaft(i, a, .008), .011, .012, q['up'], 'gold', scale=1 - .8 * a)
    weigh('wings'); f.PARTS[:] = [p for p in f.PARTS if p.V]


def build(T, K, S):
    LAMPS.clear(); shape(T, K, S); d = os.environ.get('KILN_KEEP')
    weigh('body'); f.PARTS[:] = [p for p in f.PARTS if p.V]          # level 3 leaves some pieces out altogether
    if d and fine():                                       # the painter, one step later, reads where the lamps are
        t = f'{d}/work/l1_lamps.{os.getpid()}'; json.dump(LAMPS, open(t, 'w')); os.replace(t, f'{d}/work/l1_lamps.json')


def weigh(what):
    """How many triangles each piece has on a far level, for the log; h: only the horse wears it, p: only the pegasus."""
    if not fine():
        n = lambda p: sum(len(q) - 2 for q in p.F) * (2 if p.mirror else 1); print('SIZE', what, f.LOD[0], *(f"{p.name}:{n(p)}{ {True: 'h', 'only': 'p'}.get(getattr(p, 'wings', ''), '')}" for p in sorted(f.PARTS, key=n, reverse=True)))


def shape(T, K, S):
    import wild_hair; wild_hair.forelock = lambda *a, **k: None          # the forelock is tucked under the mask
    mask(T); scales(T); breast(T); haunch(T); greaves(T, K); drape(T, 'cloth_front', 0., 1.06, TOP_F, HEM_F, 8); housing(T)
