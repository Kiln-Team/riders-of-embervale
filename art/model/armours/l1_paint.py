"""The pictures of the Oathlight Barding (l1): python3 armours/l1_paint.py <atlas.json> <bake dir> <out dir>.
Polished yellow gold carries it, white gold is its worn edges, and what glows is only the light in the seams, from warm white to gold. Blue is the cloth. What stands near the sun is lit by it: that light is painted into the glow map from the places l1.py writes down (l1_lamps.json)."""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..')]
import numpy as np
from PIL import Image
from paintlib import *

import l1_feather

GOLD, PALE, WHITE, HOT, AMBER, EMBER, BLUE = [srgb(c) for c in ('#d0a75f', '#ecd29c', '#fff6d8', '#ffe79a', '#ffc64a', '#f79a24', '#1a3a63')]          # the game's own paladin gold is #ceb080 on its picture; under a grey sky ours needs this to look the same beside it
DEEP = np.array([.36, .23, .10], 'f4')          # what is left of the gold in the hollows: brown, as on old brass
WARM = np.array([1., .90, .66], 'f4')          # what golden light leaves of the metal


def disc(p):
    r = np.hypot(p.U - p.w / 2, p.V - p.h / 2); return r, np.arctan2(p.V - p.h / 2, p.U - p.w / 2)


def lens(x, y, long, wide):
    """How far inside a slit, pointed at both ends: y along it from its middle."""
    return wide * (1 - (y / (long / 2)) ** 2) - np.abs(x)


def kite(x, y, front, back, wide):
    """How far inside a spearhead: x across, y along from its widest place, `front` metres to its point, `back` to its tail."""
    return wide * (1 - np.where(y > 0, y / front, -y / back)) - np.abs(x)


class Piece:
    """One island in its own metres: U to the right, V down, both from its corner."""

    def __init__(s, sh, name, pad=6):
        s.sh, s.name, s.D = sh, name, sh.D; r = sh.a['rect'][name]; s.w, s.h, s.o = sh.a['size'][name][:3]; x, y, w, h = r[:4]; s.rot = len(r) == 5; band = s.o.get('band'); N = sh.N; s.sl = (slice(max(0, y - pad), min(N, y + h + pad)), slice(0, N) if band else slice(max(0, x - pad), min(N, x + w + pad)))
        A, B = np.mgrid[s.sl]; A, B = A.astype('f4') + .5, B.astype('f4') + .5; s.U, s.V = ((A - y) / s.D, (B - x) / s.D) if s.rot else ((B - x) / s.D, (A - y) / s.D); s.px = .7 / s.D; q = s.U.shape
        g = lambda M: M[s.sl]; s.ao, s.pos, s.nrm = g(sh.ao), g(sh.pos), g(sh.nrm); s.n1, s.n2, s.n3 = g(sh.n1), g(sh.n2), g(sh.n3); s.brush = g(sh.bx if s.rot else sh.by)
        s.base, s.rough, s.metal, s.H, s.glow = np.empty(q + (3,), 'f4'), np.full(q, .3, 'f4'), np.ones(q, 'f4'), np.zeros(q, 'f4'), np.zeros(q + (3,), 'f4'); s.base[:] = GOLD

    def polish(s, tone=1., rough=.34):
        s.metal[:] = .94; s.base[:] = GOLD * tone; s.base *= (1 + .05 * s.n1 + .04 * s.brush)[..., None]; s.rough[:] = rough + .04 * s.n1 + .03 * s.brush; s.H += .00005 * s.brush; return s

    def step(s, d, soft=1.):
        return ss(-s.px * soft, s.px * soft, d)

    def line(s, d, w):
        return ss(w / 2 + s.px, w / 2 - s.px, np.abs(d))

    def pale(s, m, up=.0005):
        """White gold: worn edges, inlaid lines."""
        m = np.clip(m, 0, 1) * .85; s.base += (PALE * (1 + .05 * s.n2)[..., None] - s.base) * m[..., None]; s.rough += (.25 - s.rough) * m; s.H += up * m

    def edge(s, d, w=.0042):
        """Along the outline the gold is worn bright and rounded off."""
        s.pale(ss(w, w * .45, d), 0); s.H -= .0016 * ss(w * 1.3, 0, d)

    def groove(s, d, w=.0016, deep=.0008):
        """A line cut by the smith, brown at its bottom, with a bright lip on either side."""
        m = s.line(d, w); s.base *= lerp(np.ones(3, 'f4'), DEEP, (m * .85)[..., None]); s.H -= deep * m; s.rough += .10 * m; s.pale(s.line(np.abs(d) - w * .95, w * .6) * .45, .0002)

    def cut(s, m, deep=.0009, dark=.75):
        m = np.clip(m, 0, 1); s.base *= (1 - dark * m)[..., None]; s.H -= deep * m; s.rough += .2 * m

    def slit(s, d, col=None, frame=.0045, power=.62, deep=.0022):
        """A narrow window: light behind glass, a gold line round it, a bevel round that."""
        m, f_ = s.step(d), s.step(d + frame) - s.step(d); b = np.exp(-np.clip(-d - frame, 0, 1) / .009) * (d < -frame); s.H += .0011 * np.exp(-np.clip(-d - frame, 0, 1) / .004); s.glow = np.maximum(s.glow, (b * .16)[..., None] * AMBER * GOLD); s.pale(f_, .0014)
        c = lerp(AMBER, WHITE, (ss(0, .005, d) * .75)[..., None]) if col is None else np.broadcast_to(col, d.shape + (3,)); q = m[..., None]; s.base += (c * .22 - s.base) * q; s.metal *= 1 - m; s.rough += (.45 - s.rough) * m; s.H -= deep * m; s.glow = s.glow * (1 - q) + c * q * power * (.80 + .10 * s.n1 + .2 * ss(0, .010, d))[..., None]

    def rim_light(s, d, power=.25, reach=.0065):
        """The light from under the plate wraps round its edge."""
        q = np.exp(-np.clip(d, 0, 1) / reach); s.base *= lerp(np.ones(3, 'f4'), WARM, (q * .5)[..., None]); s.glow = np.maximum(s.glow, (q * power)[..., None] * AMBER)

    def field(s, m, tone=.62):
        """A field the smith left matt and darker between bright edges and ribs."""
        m = np.clip(m, 0, 1) * (.90 + .10 * s.n1); s.base *= lerp(np.ones(3, 'f4'), lerp(DEEP, np.ones(3, 'f4'), tone * .78), m[..., None]); s.rough += .10 * m; s.H -= .0005 * m

    def raised(s, d, h=.0022, soft=.0024, bright=.5):
        """Chased relief: what lies inside (d > 0) stands h higher, with a bevel round it, brown at its foot and bright on its shoulder."""
        s.H += h * ss(-soft, soft, d); foot = np.exp(-(np.clip(-d - soft * .3, 0, 1) / .0030) ** 1.4) * (d < soft); s.base *= lerp(np.ones(3, 'f4'), DEEP, (foot * .72)[..., None]); s.rough += .12 * foot; s.pale(np.exp(-((d - soft * 1.1) / (soft * .7)) ** 2) * bright, 0)

    def spill(s, d, reach=.018, power=.62):
        """Light from under the plate that lies over this one: d metres from its edge."""
        q = np.exp(-np.clip(d, 0, 1) / reach) * (.85 + .15 * s.n1); s.base *= lerp(np.ones(3, 'f4'), WARM, np.clip(q * 1.29 * power, 0, .8)[..., None]); s.glow = np.maximum(s.glow, lerp(AMBER * .7, AMBER, q[..., None]) * (q * power)[..., None] * np.clip(s.base * 1.5, .15, 1))

    def lit(s, lamps, power=.28):
        """Light from the lamps and windows near by, as if the steel threw it back."""
        P, N = s.pos, s.nrm; E = np.zeros(P.shape, 'f4'); ax = np.abs(P[..., :1])
        Q = np.concatenate([ax, P[..., 1:]], -1); M = np.concatenate([N[..., :1] * np.sign(P[..., :1] + 1e-9), N[..., 1:]], -1); lo, hi = Q.reshape(-1, 3).min(0) - .35, Q.reshape(-1, 3).max(0) + .35
        for q in lamps:
            c = np.array(q['at'], 'f4'); c[0] = abs(c[0])
            if ((c < lo) | (c > hi)).any():
                continue
            d = c - Q; r2 = (d * d).sum(-1); f_ = np.clip((d * M).sum(-1) / np.sqrt(r2 + 1e-6) * .8 + .2, 0, 1) / (1 + r2 / q['reach'] ** 2) ** 1.5 * (r2 < .1)
            if q.get('to'):                                 # a window shines only to its front
                f_ = f_ * np.clip(-(d * np.array(q['to'], 'f4')).sum(-1) / np.sqrt(r2 + 1e-6) + .35, 0, 1)
            E += f_[..., None] * srgb(q['colour']) * q['power']
        s.glow = np.maximum(s.glow, 0) + E * np.minimum(s.base, .8) * power * (.4 + .6 * s.ao[..., None]) * (1 - .8 * np.clip(s.glow.max(-1, keepdims=True), 0, 1))

    def age(s, much=.8):
        """Brown in the hollows where nobody polishes, in the big ones between the plates and in the small ones of the relief; the high places are worn bright; fine scratches."""
        k = ss(.90, .35, s.ao); s.base *= lerp(np.ones(3, 'f4'), DEEP, (much * k * s.metal)[..., None]) * (1 - .35 * k * (1 - s.metal))[..., None]; s.rough += .14 * k * s.metal
        if much > .5:
            w = 14; low = blur(np.pad(s.H, w, mode='edge'), .0042 * s.D)[w:-w, w:-w]; c = (s.H - low) / .0011; s.base *= lerp(np.ones(3, 'f4'), DEEP, (np.clip(-c, 0, 1) * .52 * s.metal)[..., None]); s.rough += .10 * np.clip(-c, 0, 1) * s.metal; s.base += (PALE - s.base) * (np.clip(c - .25, 0, 1) * .42 * s.metal)[..., None]
        scr = ss(2.35, 2.9, s.n3) * s.metal; s.base *= (1 + .18 * scr)[..., None]; s.H -= .00005 * scr

    def lames(s, y, step, m, h=.0026, power=0.):
        """Plates laid over one another across the piece: y grows towards the edge that lies on top. power: light between them."""
        f_ = y / step - np.floor(y / step); foot = np.exp(-(f_ * step / .0042) ** 1.4) * m; s.H += h * f_ * m; s.base *= lerp(np.ones(3, 'f4'), DEEP, (foot * .70)[..., None]); s.rough += .12 * foot; s.pale(ss(.0044, .0018, (1 - f_) * step) * m * .75, .0004); s.glow = np.maximum(s.glow, (np.exp(-(f_ * step / .0036) ** 2) * power * m)[..., None] * HOT)

    def shade(s, d, reach, least=.55):
        """The shadow of a drawing that many plates share: baked, the darkest of them would win everywhere. d: metres from what lies over it."""
        s.ao[...] = lerp(least, 1., ss(0, reach, d))

    def put(s):
        if not (np.isfinite(s.base).all() and np.isfinite(s.H).all() and np.isfinite(s.glow).all()):
            print('MISSING', s.name, 'has holes (not a number)')
        q, S = s.sh, s.sl; q.base[S], q.rough[S], q.metal[S], q.H[S], q.glow[S] = s.base, s.rough, s.metal, s.H, s.glow


def relief_png(H, D, path):
    """normal_png of paintlib, rounded to every third step around the neutral value. The brushing of the gold is noise, which a PNG can't pack: 11.4 MB for the two pictures, 9.0 like this. The surface turns by 0.4 degrees on average and never by more than 0.8; the brushing itself turns it several times as far."""
    gy, gx = ((np.roll(H, -1, a) - np.roll(H, 1, a)) * .5 * D for a in (0, 1)); n = np.stack([-gx, gy, np.ones_like(H)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); mid = np.array([128, 128, 255], 'f4')
    write(Image.fromarray(np.clip(mid + 3 * np.rint((np.floor((n * .5 + .5) * 255 + .5) - mid) / 3), 0, 255).astype('u1')), path)


class Sheet:
    def __init__(s, A, name, bake):
        s.a = A[name]; s.N, s.D = s.a['px'], s.a['density']; N = s.N; q = (N, N); f_ = lambda t: up2(np.load(f'{bake}/{name}_{t}.npy').astype('f4'), N); s.ao, s.pos, s.nrm = f_('ao').copy(), f_('pos'), f_('nrm'); print('PARTS', name, 'pos', s.pos.min((0, 1)).round(2), s.pos.max((0, 1)).round(2), 'nrm', s.nrm.min((0, 1)).round(2), s.nrm.max((0, 1)).round(2))
        s.n1, s.n2, s.n3 = fractal(q, 128, 3, 4), noise(q, 6, 9), noise(q, 3, 21, (1, .06)); s.bx, s.by = noise(q, 4, 5, (1, .05)), noise(q, 4, 6, (.05, 1)); s.base, s.rough, s.metal, s.H, s.glow = np.full(q + (3,), .1, 'f4'), np.full(q, .5, 'f4'), np.zeros(q, 'f4'), np.zeros(q, 'f4'), np.zeros(q + (3,), 'f4')

    def save(s, out, stem):
        save_rgb(np.clip(s.base, .004, 1), f'{out}/{stem}.png'); save_orm(lerp(.25, 1, s.ao), np.clip(s.rough, .10, 1), np.clip(s.metal, 0, 1), f'{out}/{stem}_orm.png', s.N // 2); relief_png(s.H, s.D, f'{out}/{stem}_n.png'); save_rgb(np.clip(s.glow, 0, 1), f'{out}/{stem}_glow.png', s.N // 2)


# ------------------------------------------------------------------------------------------------ the pieces, each with its own drawing
FACE0 = -.045; WAY = lambda *q: (lambda a: lambda l: np.interp(l, a[:, 0], a[:, 1]))(np.array(q, float).reshape(-1, 2))          # as in l1.py: where along the face, and how wide the plates are there (metres)
KEEL_W = WAY(-.045, .011, -.01, .018, .04, .030, .09, .042, .15, .047, .20, .043, .27, .033, .35, .029, .45, .025, .53, .020, .588, .006); BROW_W = WAY(-.045, .014, -.01, .021, .04, .034, .09, .052, .14, .058, .20, .052, .26, .056, .30, .062, .35, .060, .40, .052, .46, .038, .52, .029, .588, .010)


def mask_keel(p):
    """Down the middle of the face: a narrow slit of light from the brow to over the nostrils, round its upper end the rays of a small sun, cut into the gold."""
    l = p.U + FACE0; W = KEEL_W(l); t = p.V / p.h; x = t * W; e = (1 - t) * W; p.H += .0030 * np.exp(-(np.abs(x) / .010) ** 1.6) * ss(.56, .50, l); d = lens(x, l - .285, .30, .0052); r, a = np.hypot(x, l - .110), np.arctan2(x, .110 - l); st = .2618; k = np.round(a / st); L = np.where(k % 2 == 0, .074, .052); ray = .0030 * np.clip(1 - r / L, 0, 1) - np.abs(a - k * st) * r
    p.pale(p.step(ray) * (r > .013) * (e > .005) * (l < .15), .0011); p.pale(p.step(.0098 - r), .0014); p.groove(r - .0125, .0014); p.field(ss(.006, .009, e) * ss(.009, .012, x) * ss(.13, .18, l) * ss(.52, .46, l), .72); p.edge(e, .0036); p.groove(e - .0072, .0013); p.slit(d, None, .0026, .80)


def mask_brow(p):
    """Over the eye and down beside the nose: plates laid over one another across the face, their edges swept back like an arrow, a raised border outside; light round the eye and between the plates beside the nose."""
    l = p.U + FACE0; W = BROW_W(l); t = p.V / p.h; x = t * W; e = (1 - t) * W; y = l + .55 * (KEEL_W(l) + x) + .10 * np.clip(x - .02, 0, 1); p.lames(y, .066, ss(.0095, .0115, e) * ss(.588, .560, l), .0034, .62 * ss(.28, .32, l) * ss(.52, .48, l)); p.raised(.0095 - e, .0022, .0016, .5); p.edge(e, .0040); p.spill(np.clip(x - .0060, 0, 1), .0040, .40); p.rim_light(e, .75 * ss(.120, .150, l) * ss(.300, .270, l), .0060)


def mask_cheek(p):
    """Before the cheek: two long slits like gills, and light behind them."""
    W = .080 * np.sin(np.pi * np.clip(p.U / p.w, .02, .98)) ** .7 + .010; t = p.V / p.h; x = t * W; e = (1 - t) * W; d = np.max([.0036 * (1 - ((p.U - c) / (n / 2)) ** 2) - np.abs(t - a - .10 * (p.U - c) / .1 * .4) * W for a, c, n in ((.38, .150, .140), (.62, .164, .105))], 0); p.field(ss(.006, .010, e) * ss(.010, .016, x), .78); p.edge(e, .0040); p.groove(e - .0080, .0013); p.slit(np.maximum(d, -.05), None, .0024, .70); p.spill(np.clip(x - .007, 0, 1), .0040, .34)


def mask_blade(p):
    """The blade under the eye: a hard ridge, two clean faces."""
    t = p.V / p.h - .5; p.H += .0052 * (1 - np.abs(t) * 2); p.field(ss(.40, .30, np.abs(t)) * ss(.02, .06, np.abs(t)), .80); p.pale(p.line(t * p.h, .0030), .0006); p.edge(np.minimum(np.minimum(p.V, p.h - p.V), np.minimum(p.U, p.w - p.U)), .0036); p.rim_light(p.V, .5, .0045)


def swept(p, n, edge, flutes=1.):
    """U = 0 is the rear edge with its points: whatever keeps the same distance from it runs in the same chevrons. Each point has a hard ridge and a chased leaf on it."""
    u, t = p.U, p.V / p.h; s_ = (t * 3 + .5) % 1 - .5; x = np.abs(s_) * 2; dv = np.abs(s_) * p.h / 3; p.H += flutes * .0052 * np.clip(1 - x, 0, 1); p.field(ss(.30, .9, x) * ss(.022, .040, u), .66)
    band_ = np.minimum(u - .002, edge + .017 - u); p.raised(band_, .0018, .0018, .4); q = (t * n) % 1 - .5; p.raised(.0040 - np.hypot(q * p.h / n, u - edge - .006), .0012, .0010, .6); p.edge(u, .0036)
    keel = kite(dv, edge + .046 - u, .028, .150, .0165); p.raised(np.minimum(keel, u - edge - .0185), .0030, .0024, .60); p.H += .0026 * np.clip(keel / .0165, 0, 1); p.pale(p.line(np.where(keel > 0, dv, 1.), .0030), .0006)          # a spearhead whose shaft runs up under the next plate
    p.raised(np.minimum(np.minimum(u - edge - .0215, edge + .0265 - u), -keel - .003), .0012, .0012, .45)
    return u, t, x


def scale(p):
    """A plate of the neck, the same for all seven."""
    u, t, x = swept(p, 40, .0085); tip = .45 * (1 - x) + .55 * (1 - x ** 2.2); edge = p.w * 8.2 / (12. - 1.9 * (1 - tip) + 1.05 * np.clip(t, 0, 1) ** 1.6); p.shade(edge - u, .020); p.spill(np.abs(edge - u), .0055, .55)


def crest(p):
    """The slim ridge along the croup: V = 0 is its crest, the far end of U its pointed rear edge."""
    p.shade(p.U, .035); e = np.minimum(p.w - p.U, p.h - p.V); p.H += .0045 * np.clip(1 - p.V / p.h, 0, 1) ** 1.2; p.raised(.0125 - e, .0016, .0016, .4); p.edge(e, .0038); l_ = kite(p.V, p.U - p.w + .066, .044, .060, .0190); p.raised(l_, .0020, .0018, .5); p.groove(np.where(l_ > .002, p.V, 1.), .0014)


def ray(p):
    """A blade, forged like a sword: U from the sun outwards, the ridge in the middle of V. A bright bevel, a broad raised border, a channel, and in it a second, slimmer blade in one piece with the ridge. Nearest to the sun it is lit from within, and its gold shines far out."""
    p.metal[:] = .88; p.base *= 1.05; p.shade(p.U, .060); t = p.U / p.w; q = np.clip(np.abs(p.V / p.h * 2 - 1), 0, 1); half = p.h / 2; e = (1 - q) * half; m = q * half; p.H += .0040 * (1 - q)
    p.H += .0024 * ss(-.0022, .0022, .0170 - e); p.pale(ss(.0190, .0150, e) * .55 + .45 * ss(.0085, .0050, e), 0); p.H -= .0024 * ss(.0085, 0, e); deep = ss(.0175, .0215, e) * np.exp(-np.clip(e - .0215, 0, 1) / .016); p.base *= lerp(np.ones(3, 'f4'), DEEP, (deep * .50)[..., None]); p.rough += .08 * deep          # no thin dark lines: from afar they make a leaf of it
    w = half * .46 * np.interp(t, [0, .30, .48, .94, 1], [.70, .70, 1., .08, 0]); inner = w - m; p.H += .0030 * ss(-.0030, .0030, inner); p.pale(np.exp(-((inner - .0030) / .0022) ** 2) * .45, 0); p.H += .0034 * np.clip(inner / np.maximum(w, 1e-4), 0, 1); p.base *= (1 + .10 * ss(0, .004, inner))[..., None]
    p.pale(p.line(m, .0044), .0014); hot = np.exp(-p.U / .034); p.base *= lerp(np.ones(3, 'f4'), WARM, (hot * .8)[..., None]); p.glow = np.maximum(p.glow, lerp(AMBER, WHITE, np.clip(hot * 1.1 - .35, 0, 1)[..., None]) * (hot * .70)[..., None]); p.glow = np.maximum(p.glow, AMBER * p.base * (.44 * np.exp(-p.U / .13))[..., None]); p.rim_light(e, .60 * np.exp(-t * 3.2), .0042)


def aura(p):
    """What shines out of the seams: white at the core, gold further out, and it never quite ends."""
    r = p.U; k = np.exp(-r / .085); c = lerp(AMBER, HOT, np.exp(-r / .20)[..., None]); c = lerp(c, WHITE, np.clip(k * 1.15 - .10, 0, 1)[..., None]); p.base[:] = c * .18; p.metal[:] = 0; p.rough[:] = .7; p.glow[:] = c * ((.80 + .20 * k) * (.92 + .10 * p.n1))[..., None]


def core(p):
    """The sun: white in the middle, golden at its rim, with fine rays standing in it."""
    r, a = disc(p); t = r / (p.w / 2); ray_ = .5 + .5 * np.cos(a * 24 + 3 * np.sin(a * 5)); c = lerp(WHITE, HOT, ss(.20, .58, t)[..., None]); c = lerp(c, AMBER, ss(.52, .98, t)[..., None]); p.base[:] = c * .30; p.metal[:] = 0; p.rough[:] = .5; p.glow[:] = c * ((1. - .22 * ss(.35, 1., t)) * (1 - .24 * ray_ * ss(.25, .60, t)))[..., None]


def petal(p):
    """A lid over the sun's rim: a small blade."""
    p.shade(p.U, .020, .75); q = np.clip(np.abs(p.V / p.h * 2 - 1), 0, 1); e = np.minimum((1 - q) * p.h / 2, p.w - p.U); p.H += .0016 * (1 - q); p.edge(e, .0026); p.groove(e - .0052, .0010, .0006); p.spill(p.U, .011, .95)


def greave(p):
    """A plate of the legs: a ridge in front, a raised border along the pointed edge, two chased blades that sweep back from the ridge."""
    p.shade(p.U, .030); low, q = p.w - p.U, np.clip(np.abs(p.V / p.h * 2 - 1), 0, 1); m = q * p.h / 2; side = (1 - q) * p.h / 2; e = np.minimum(low, side); p.H += .0030 * (1 - q) ** 1.4; p.raised(.0150 - e, .0018, .0018, .45); p.edge(e, .0040); p.groove(low - .0085, .0013); p.pale(p.line(m, .0042) * (low > .015), .0014)
    for c, l_, w in ((.032, .115, .0150), (.078, .090, .0125)):
        d = kite(m - c - .30 * (p.w - .062 - p.U), p.U - p.w + .062, l_ * .42, l_ * .60, w); p.raised(np.minimum(d, e - .0175), .0020, .0018, .50)


def wingleaf(p):
    """A plate along the wing's front edge: U towards the wing's end, its point at .64 of V. Border, channel and spearhead as on the blades."""
    p.shade(p.U - .02, .040); end = p.w - p.U; y = np.abs(p.V - p.h * .64); far_ = np.minimum(p.V, p.h - p.V); e = np.minimum(end, far_); p.H += .0040 * np.clip(1 - y / (p.h * .5), 0, 1); p.raised(.0165 - e, .0020, .0018, .45); p.edge(e, .0040); p.groove(e - .0095, .0013, .0007); p.field(ss(.0175, .0200, e), .62); d = kite(y, .075 - end, .050, .110, .034); p.raised(np.minimum(d, e - .021), .0028, .0022, .6); p.pale(p.line(y, .0042) * (d > 0), .0014)
    for c in (.108, .138):
        g = end - c + y * .55; p.raised(np.minimum(np.minimum(g, .016 - g), e - .0205) * np.where(d < -.004, 1., 0.) - np.where(d < -.004, 0., .01), .0018, .0016, .45)
    p.spill(p.U - .030, .010, .30)


def cap(p):
    """The joints of the wing: the sun in small."""
    p.shade(p.U + 1, .01); r, a = disc(p); R0 = p.w / 2; k = np.round(a / (math.pi / 8)); w = (k % 2 == 0) * 1.; da = np.abs(a - k * math.pi / 8) * r; L = np.where(w > 0, .74, .58) * R0; p.field(ss(.80, .76, r / R0) * ss(.26, .32, r / R0), .52); p.pale(p.step(R0 * .11 * np.clip(1 - (r - R0 * .24) / (L - R0 * .24), 0, 1) - da) * (r > R0 * .24), .0014); p.slit(R0 * .22 - r, None, .0030, .85); p.groove(r - R0 * .82, .0016); p.edge(R0 * .985 - r, .0050)


def cloth(p, n):
    """Deep blue wool, whole, a broad hem of gold: a row of golden drops hangs from it, and over it runs a fine double line. In the field small suns, woven a shade lighter."""
    low = p.h - p.V; run = p.U
    if p.name == 'cloth_rear':                             # down beside the tail too
        back = p.w - p.U; run = np.where(back < low, p.V, p.U); low = np.minimum(low, back)
    weave = np.sin(p.U * 2 * math.pi / .0024) * np.sin(p.V * 2 * math.pi / .0024); p.base[:] = BLUE; p.base *= (1 + .10 * p.n1 + .04 * p.n2 + .05 * weave)[..., None]; p.rough[:] = .82; p.metal[:] = 0; p.H += .00012 * weave + .0002 * p.n2

    def thread(m, tone=.92):
        t = .88 + .12 * np.sin((p.U + p.V) * 2 * math.pi / .0030); q = np.clip(m, 0, 1); p.base += (GOLD * tone * t[..., None] - p.base) * q[..., None]; p.metal += (.80 - p.metal) * q; p.rough += (.42 - p.rough) * q; p.H += .0008 * q * t
    s = .098; y_ = p.h - p.V - .105; r_ = np.floor(y_ / s); sx, sy = ((p.U / s + .5 * (r_ % 2)) % 1 - .5) * s, (y_ / s % 1 - .5) * s; rr, an = np.hypot(sx, sy), np.arctan2(sx, sy); k = np.round(an / (math.pi / 4)); m = np.maximum(p.step(.0060 - rr), p.step(.0022 * np.clip(1 - rr / .021, 0, 1) - np.abs(an - k * math.pi / 4) * rr) * (rr > .0085)) * (low > .115); p.base *= (1 + .75 * m)[..., None]; p.rough -= .12 * m
    thread(p.step(.030 - low)); z = (run / .026) % 1 - .5; w = .0115 * np.sqrt(np.clip(1 - np.clip((low - .030) / .026, 0, 1) ** 1.6, 0, 1)); thread(p.step(w - np.abs(z) * .026) * (low >= .029) * (low < .056), 1.02); thread(p.line(low - .067, .0030)); thread(p.line(low - .0745, .0018)); g = np.abs(((low - .015) / 1.)); p.cut(p.line(g - .0085, .0012), .0004, .45); z = (run / .013) % 1 - .5; p.cut(p.line(np.hypot(z * .013, low - .015) - .0036, .0012), .0004, .45); p.base *= (1 - (.30 if p.name == 'cloth_front' else 0.) * ss(.10, .0, p.V))[..., None]


def light(p, hot=.80):
    c = lerp(AMBER, HOT, np.clip(.55 + .30 * p.n1, 0, 1)[..., None]); p.base[:] = c * .25; p.metal[:] = 0; p.rough[:] = .7; p.glow[:] = c * (hot * (.90 + .10 * p.n1))[..., None]


def gap(p):
    """The light under a plate's edge."""
    t = np.clip(p.V / .024, 0, 1); c = lerp(WHITE, AMBER, ss(.10, .95, t)[..., None]); p.base[:] = c * .14; p.metal[:] = 0; p.rough[:] = .7; p.glow[:] = c * ((.95 - .35 * t) * (.92 + .08 * p.n1))[..., None]


def band(p):
    """Rims and mouldings: white gold, polished by every hand that saddles this horse."""
    p.metal[:] = .94; p.base[:] = PALE * .96; p.base *= (1 + .06 * p.n1)[..., None]; p.rough[:] = .25 + .04 * p.n1


def goldfin(p):
    p.polish(1.04, .30); z = (p.U / .022) % 1; p.groove((z - .5) * .022, .0012, .0005)


def rim(p):
    p.polish(.80, .38); p.rim_light(p.h - p.V, .22, .012)


MAIN = dict(mask_keel=mask_keel, mask_brow=mask_brow, mask_cheek=mask_cheek, mask_blade=mask_blade, scale=scale, ray=ray, crest=crest, aura=aura, sun=core, petal=petal, greave=greave, wingleaf=wingleaf, cap=cap, goldfin=goldfin, gold=band, beam=light, light=light, gap=gap, rim=rim, cloth_front=lambda p: cloth(p, int(p.o.get('folds', 8))), cloth_rear=lambda p: cloth(p, int(p.o.get('folds', 7))))
PLAIN = ('light', 'beam', 'gap', 'aura', 'sun', 'cloth_front', 'cloth_rear'); BANDS = ('gold', 'goldfin', 'beam', 'gap', 'light', 'rim')


def main(aj, bake, out):
    A = json.load(open(aj)); tex = out; out += '/armour'; os.makedirs(out, exist_ok=True); f_ = os.path.join(os.path.dirname(aj), 'l1_lamps.json'); lamps = json.load(open(f_)) if os.path.exists(f_) else []; print('PARTS lamps', len(lamps), 'of', os.path.basename(f_))
    for atlas, stem in (('armour', 'l1_main'), ('fine', 'l1_fine')):
        sh = Sheet(A, atlas, bake)
        for n in sh.a['rect']:
            p = Piece(sh, n).polish()
            try:
                MAIN[n](p) if n in MAIN else print('MISSING drawing for', n)
            except Exception as e:                          # one bad drawing doesn't stop the others while shaping
                if os.environ.get('FINAL') == '1':
                    raise
                import traceback; print('MISSING', n, 'broke:', e); traceback.print_exc()
            if n not in BANDS and n not in PLAIN:
                p.lit(lamps)
            if n not in BANDS:
                p.age(.8 if n not in PLAIN else .3)
            p.put()
        sh.save(out, stem)
    done()
    if os.path.exists(f'{tex}/feather_pearl.png'):
        l1_feather.paint(tex, out)


if __name__ == '__main__':
    main(*sys.argv[1:4])
