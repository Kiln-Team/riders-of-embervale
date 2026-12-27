"""python3 armours/l2_paint.py <atlas.json> <bake dir> <out dir>: pictures of the Spellbound Barding (l2). Three kinds of light and dark: ink-blue crystal that mirrors the sky; silver along every edge that was never broken and in the drawing that runs on over all the pieces; white light in the breaks, violet where it sinks into the glass. Warm are only the pages, and one piece is porcelain."""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.join(HERE, '..'), HERE]
import numpy as np
from PIL import Image, ImageDraw

from paintlib import *
from paintlib import cells as cells_noise

import l2_cells as cells

GLASS, VEIL, DEEP = srgb('#14172c'), srgb('#4d5480'), srgb('#08090f')          # ink held up to a window: the blue of the book's covers and the quills
SILVER, DULL = srgb('#dcdde1'), srgb('#6a6b76')
PAPER, INK, STAIN = srgb('#e3d3ad'), srgb('#2b2233'), srgb('#a88a57')
CHINA, BLUE = srgb('#eef0ee'), srgb('#1f49a0')
CORE, GLOW, SINK = np.array([1., .94, 1.], 'f4'), srgb('#a08fff'), srgb('#5a3cc8')
WARM = srgb('#ffc77a')


class Sheet:
    """One material's pictures. at(name) opens a piece: U and V in metres on it, and what is painted there goes back with put()."""

    def __init__(self, A, atlas, bake):
        a = A[atlas]; self.a, self.N, self.D = a, a['px'], a['density']; sh = (self.N, self.N); self.c = np.zeros(sh + (3,), 'f4') + DEEP; self.r = np.full(sh, .5, 'f4'); self.m = np.zeros(sh, 'f4'); self.H = np.zeros(sh, 'f4'); self.g = np.zeros(sh + (3,), 'f4'); self.A = np.ones(sh, 'f4')
        q = f'{bake}/{atlas}_ao.npy'; self.ao = up2(np.load(q).astype('f4'), self.N) if os.path.exists(q) else np.ones(sh, 'f4'); self.n = [noise(sh, s, 40 + i) for i, s in enumerate((4, 18, 70, 240))]; self.f = fractal(sh, 210, 7, 5)

    def at(self, name, margin=6):
        r = self.a['rect'][name]; x, y, w, h = r[:4]; p = margin; s = (slice(max(0, y - p), min(self.N, y + h + p)), slice(max(0, x - p), min(self.N, x + w + p))); Y, X_ = np.mgrid[s].astype('f4'); u, v = (X_ + .5 - x) / self.D, (Y + .5 - y) / self.D
        if len(r) == 5: u, v = v, u
        return s, u, v, *self.a['size'][name]

    def put(self, s, c=None, r=None, m=None, H=None, g=None, A=None):
        for k, v in dict(c=c, r=r, m=m, H=H, g=g, A=A).items():
            if v is not None: getattr(self, k)[s] = v

    def save(self, out, stem, orm=True, alpha=False):
        ao = .30 + .70 * self.ao[..., None] ** .8; c = self.c * ao
        if alpha: im = Image.fromarray(np.dstack([(to_srgb(c) * 255 + .5), self.A * 255]).clip(0, 255).astype('u1')); write(im, f'{out}/armour/{stem}.png')
        else: save_rgb(c, f'{out}/armour/{stem}.png')
        if orm: save_orm(self.ao, self.r.clip(.04, 1), self.m, f'{out}/armour/{stem}_orm.png', 1024); normal_png(self.H, self.D, f'{out}/armour/{stem}_n.png')
        n = min(1024, self.N); save_rgb(self.g.clip(0, 1), f'{out}/armour/{stem}_glow.png', n if n != self.N else None)


# ---------------------------------------------------------------- line drawing in metres
class Pen:
    """Lines and signs in metres on a piece w x h, as a soft mask one can look up at U, V."""

    def __init__(self, w, h, ppm=1400):
        self.k = ppm; self.im = Image.new('L', (int(w * ppm) + 2, int(h * ppm) + 2), 0); self.d = ImageDraw.Draw(self.im)

    def line(self, P, width, closed=False, fill=255):
        P = [tuple(float(z) * self.k for z in q) for q in P]; P = P + P[:2] if closed else P; w = max(1, int(round(width * self.k))); self.d.line(P, fill=fill, width=w, joint='curve')

    def dash(self, P, width, on=.008, off=.006):
        P = np.asarray(P, float); L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); t = 0.
        while t < L[-1]: q = np.linspace(t, min(t + on, L[-1]), 3); self.line(np.stack([np.interp(q, L, P[:, i]) for i in (0, 1)], 1), width); t += on + off

    def ring(self, c, r, width, a0=0, a1=360, n=140):
        a = np.radians(np.linspace(a0, a1, n)); self.line(np.stack([c[0] + r * np.cos(a), c[1] + r * np.sin(a)], 1), width)

    def fill(self, P, v=255): self.d.polygon([tuple(float(z) * self.k for z in q) for q in P], fill=v)

    def sign(self, k, c, size, width, turn=0.):
        t = math.radians(turn); R_ = np.array([[math.cos(t), -math.sin(t)], [math.sin(t), math.cos(t)]])
        for s in cells.SIGNS[k % 12]: self.line(np.asarray(c) + (s * [1, -1] * size) @ R_.T, width)

    def see(self, U, V, soft=0.):
        A = np.asarray(self.im, 'f4') / 255; A = blur(A, soft * self.k) if soft else A; x, y = (U * self.k - .5).clip(0, A.shape[1] - 1.01), (V * self.k - .5).clip(0, A.shape[0] - 1.01); i, j = y.astype(int), x.astype(int); a, b = y - i, x - j
        return (A[i, j] * (1 - a) * (1 - b) + A[i + 1, j] * a * (1 - b) + A[i, j + 1] * (1 - a) * b + A[i + 1, j + 1] * a * b) * ((U > 0) & (V > 0) & (U < A.shape[1] / self.k) & (V < A.shape[0] / self.k))


def star(pen, c, r, k, step, width, turn=0.):
    a = np.radians(turn + np.arange(k) * 360 / k); P = np.stack([c[0] + r * np.cos(a), c[1] + r * np.sin(a)], 1)
    for i in range(k): pen.line([P[i], P[(i + step) % k]], width)


def circle(pen, c, r, seed=0, w=.0042):
    """The great circle: twelve signs between two rings, a star of twelve in the middle ring, an open eye of rings in the centre."""
    for q, t in ((1., 1.3), (.955, .5), (.80, .5), (.765, 1.), (.40, .9), (.365, .5), (.12, .8)): pen.ring(c, r * q, w * t)
    star(pen, c, r * .765, 12, 5, w * .55); star(pen, c, r * .765, 12, 3, w * .4, 15); star(pen, c, r * .365, 7, 2, w * .6, -90)
    for k in range(12): a = math.radians(k * 30 + 15); pen.sign(k + seed, (c[0] + r * .878 * math.cos(a), c[1] + r * .878 * math.sin(a)), r * .125, w * .8, k * 30 + 105); a = math.radians(k * 30); pen.line([(c[0] + r * z * math.cos(a), c[1] + r * z * math.sin(a)) for z in (.80, .955)], w * .5)
    for k in range(6): a = math.radians(k * 60); pen.ring((c[0] + r * .58 * math.cos(a), c[1] + r * .58 * math.sin(a)), r * .085, w * .7)


def openbook(pen, c, s, w=.004):
    """The house sign: an open book under a ring that isn't closed."""
    x, y = c
    for q in (-1, 1):
        t = np.linspace(0, 1, 14); top = np.stack([x + q * s * t, y - .16 * s * np.sin(np.pi * t ** .7)], 1); low = top + [0, .62 * s]; pen.line(np.vstack([top, low[::-1]]), w, closed=True)
        for k in (.18, .32, .46): pen.line(np.stack([x + q * s * (.12 + .76 * t), y + k * s - .13 * s * np.sin(np.pi * t ** .8)], 1), w * .55)
    pen.line([(x, y), (x, y + .70 * s)], w * 1.3); pen.ring((x, y - .62 * s), .40 * s, w, 110, 430); pen.ring((x, y - .62 * s), .30 * s, w * .5, 110, 430)
    for k in range(5): a = math.radians(210 + k * 30); pen.line([(x + z * s * math.cos(a), y - .62 * s + z * s * math.sin(a)) for z in (.48, .66 if k % 2 else .80)], w * .8)


# ---------------------------------------------------------------- crystal
def glass(S, s, u, v, seed, deep=1.):
    """Smoke-dark crystal: veils, a few inner planes that catch light, tiny seeds. -> colour, rough, metal, height"""
    r = np.random.default_rng(seed); f = S.f[s]; veil = ss(.2, 1.9, f) * .55 + ss(.6, 2.2, S.n[2][s]) * .25; plane = 0 * u
    for _ in range(7):          # inner planes: each a soft step of brightness along a line
        a = r.uniform(0, math.pi); d = u * math.cos(a) + v * math.sin(a) - r.uniform(u.min(), u.max()) * math.cos(a) - r.uniform(v.min(), v.max()) * math.sin(a); plane = plane + np.exp(-np.maximum(d, 0) / r.uniform(.03, .10)) * (d > 0) * r.uniform(.10, .34)
    k = (veil + plane * (.6 + .4 * f.clip(-1, 1))).clip(0, 1)[..., None]; c = lerp(lerp(GLASS, DEEP, (ss(.3, -1.6, f) * .7 * deep)[..., None]), VEIL, k); c = c + ss(3.1, 3.7, S.n[0][s])[..., None] * .18
    return c, .10 + .05 * ss(0, 2, S.n[1][s]), np.full(u.shape, .45, 'f4'), S.n[2][s] * .00010


def light(d, wide=.0050, hot=.0017, near=0.):
    """The glow at the distance d (metres) from a break: a violet thread that sinks into the glass. Where a sign grips (near = 1) it flares up white."""
    d = np.maximum(d, 0)[..., None]; near = np.asarray(near, 'f4')[..., None] if np.ndim(near) else near; return (CORE * .62 * near + GLOW * .075) * np.exp(-(d / hot) ** 1.5) + GLOW * (.030 + .22 * near) * np.exp(-d / wide) + SINK * (.022 + .06 * near) * np.exp(-d / (wide * 4))


def silver(S, s, H, k=1.):
    """Old silver: bright on the rises, black in the grooves. -> colour, rough"""
    n = S.n[1][s] * .5 + S.f[s] * .5; return lerp(SILVER, DULL, (ss(-.2, 1.8, n) * .45 * k)[..., None]), .22 + .12 * ss(-1, 2, n)


FRAME = dict(neckL=.45, neckR=.45, mask=.36, mask_bold=.45, wing_upper=.7, wing_fore=.7, wing_hand=.5, flankL=.8, flankR=.8)          # how wide the silver border is, beside those of breast and croup


def plate(S, name, draw, inlay=1.):
    s, U, V, w, h, _ = S.at(name); C, _ = cells.fracture(name); lost, china = cells.special(name, C); d_c, d_e = np.full(U.shape, 9., 'f4'), np.full(U.shape, 9., 'f4'); who = np.full(U.shape, -1)
    for k, (P, E) in enumerate(C):          # distance to the nearest break and to the plate's own edge, inside each piece
        q = np.roll(P, -1, 0) - P; L = np.linalg.norm(q, axis=1); ccw = 1 if (P[:, 0] @ np.roll(P[:, 1], -1) - P[:, 1] @ np.roll(P[:, 0], -1)) > 0 else -1; lo, hi = P.min(0) - .01, P.max(0) + .01; box = np.nonzero((U > lo[0]) & (U < hi[0]) & (V > lo[1]) & (V < hi[1]))
        if not len(box[0]): continue
        b = (slice(box[0].min(), box[0].max() + 1), slice(box[1].min(), box[1].max() + 1)); D = np.stack([ccw * (q[i, 0] * (V[b] - P[i, 1]) - q[i, 1] * (U[b] - P[i, 0])) / L[i] for i in range(len(P))]); inn = D.min(0) >= (-.008 if not any(E) else -1e-6); inn &= (who[b] < 0) | (D.min(0) >= 0); E = np.array(E)
        c = D[~E].min(0) if (~E).any() else np.full(D.shape[1:], 9.); e = D[E].min(0) if E.any() else np.full(D.shape[1:], 9.); d_c[b] = np.where(inn, c, d_c[b]); d_e[b] = np.where(inn, e, d_e[b]); who[b] = np.where(inn, k, who[b])
    d_e = np.where(who < 0, 0, d_e); r = np.random.default_rng(len(C)); tone = r.normal(0, 1, len(C) + 1)[who]
    c, ro, me, H = glass(S, s, U, V, len(name) * 7 + int(w * 100)); c = c * (1 + .20 * tone)[..., None].clip(.6, 1.5); ro = ro + .03 * tone.clip(-1, 1)
    pen = Pen(w, h); draw(pen, w, h); m = pen.see(U, V); soft = pen.see(U, V, .0022); free = d_e > .034 * FRAME.get(name, 1); d_e = d_e / FRAME.get(name, 1); edge = ss(.0235, .0225, d_e); groove = np.maximum(line(d_e - .0055, .0016, .0008), line(d_e - .0185, .0016, .0008)); fine = line(d_e - .0300, .0024, .0008); bead = ss(.35, .75, np.cos((U + V) * 2 * math.pi / .0125)) * ss(.0085, .0095, d_e) * ss(.0155, .0145, d_e)
    a = np.maximum(np.maximum(edge, fine), m * inlay * free); H = H + a * .00035 - groove * edge * .0006 + bead * .0005; sc, sr = silver(S, s, H); sc = lerp(sc, DULL * .35, (groove * edge * .85 + (soft - m).clip(0, 1) * 0)[..., None]); c = lerp(c, sc, a[..., None]); ro = lerp(ro, sr, a); me = lerp(me, 1, a)
    c = lerp(c, DEEP * .5, ((soft * 2.2).clip(0, 1) * (1 - a) * .6)[..., None])          # a dark seam round the inlay
    d = d_c - cells.gap(name) - .0012 + .0022 * S.n[1][s].clip(-1.5, 1.5) * ss(.004, .02, d_c); near = np.full(U.shape, cells.SHINE.get(name, 0), 'f4')
    for q in cells.held(name): near = np.maximum(near, np.exp(-((U - q[0][0]) ** 2 + (V - q[0][1]) ** 2) / .090 ** 2))
    g = light(d, near=near) * (1 - .75 * a)[..., None]; chip = ss(.0125, .0060, d_c + .0050 - cells.gap(name) + .0022 * S.n[1][s]) * (1 - a * .4); H = H - chip * .0011 * (.7 + .3 * S.n[0][s]); c = lerp(c, srgb('#a9a0d6'), (chip * .55)[..., None]); ro = ro + chip * .10
    if china is not None:
        k = who == china; P = C[china][0]; mid = cells.middle(P); far = mid + np.array([-.16, -.13]); R_ = np.hypot(U - far[0], V - far[1]); z = np.arctan2(V - far[1], U - far[0]); rim = np.linalg.norm(mid - far); q = pottery(R_ - rim, z * rim, U - mid[0], V - mid[1]); k3 = k[..., None]
        c = np.where(k3, lerp(CHINA * (1 + .015 * S.n[2][s][..., None]), BLUE, q[..., None]), c); ro = np.where(k, .09, ro); me = np.where(k, 0, me); H = np.where(k, (R_ - rim < -.030) * 0 + S.n[3][s] * .0001, H); g = np.where(k3, light(d_c - .0050, .003, .0012) * .25, g); bite = ss(.011, .0085, d_c + .002 * S.n[0][s]) * k; c = lerp(c, srgb('#c9b79c'), (bite * .8)[..., None])
    S.put(s, c, ro, me, H, g)


def pottery(d, a, x, y):
    """Blue on white: the rim's bands with a row of leaves, and a cornflower in the middle. d: from the rim line inwards (-) and outwards, a: along it."""
    m = np.maximum(line(d - .046, .0040, .001), line(d - .038, .0012, .0006)); m = np.maximum(m, line(d - .012, .0014, .0006)); t = (a / .022) % 1 - .5; leaf = np.abs(d - .025 - .006 * np.sin(np.pi * 2 * t)) - .0052 * np.cos(np.pi * t) ** 2; m = np.maximum(m, ss(.0008, -.0008, leaf)); m = np.maximum(m, line(d - .025, .0010, .0006) * .8)
    r = np.hypot(x + .018, y + .014); z = np.arctan2(y + .014, x + .018); pet = .026 * (.55 + .45 * np.abs(np.cos(4 * z)) ** .6); m = np.maximum(m, ss(.001, -.001, r - pet) * (.55 + .45 * ss(.004, .026, r))); m = np.where(r < .0055, .15, m); stem = np.abs(x + .018 - .4 * (y + .014) ** 2 * 20) * (y > .012) + (y <= .012) * 9; return np.maximum(m, line(stem, .0022, .0008) * (y < .055)).clip(0, 1)


# ---------------------------------------------------------------- what is engraved on each plate
def d_croup(p, w, h):
    c = (w / 2, h * .47); circle(p, c, min(h * .43, .30)); r = min(h * .43, .30)
    for q in (-1, 1):          # a lesser circle on each haunch, tied to the great one
        e = (w / 2 + q * w * .315, h * .50); R_ = r * .60; star(p, e, R_ * .74, 7, 3, .0026, -90)
        for z, t in ((1., 1.), (.93, .4), (.74, .7), (.30, .7)): p.ring(e, R_ * z, .0042 * t)
        for k in range(10): a = math.radians(k * 36); p.sign(k + 5, (e[0] + R_ * .835 * math.cos(a), e[1] + R_ * .835 * math.sin(a)), R_ * .15, .0026, k * 36 + 90)
        for z in (-.055, 0, .055): p.line([(w / 2 + q * math.sqrt(r * r - z * z), c[1] + z), (e[0] - q * math.sqrt(R_ * R_ - z * z), e[1] + z)], .0032 if z == 0 else .0018)
    for k in range(34): x = w * (k + .5) / 34; abs(x - w / 2) > r * .5 and p.sign(k, (x, h * .925), .030, .0024)


def d_chest(p, w, h):
    openbook(p, (w / 2, h * .52), .105); c = (w / 2, h * .46)
    for z, t in ((.62, 1.), (.655, .5)):
        for q in (0, 180): p.ring((w / 2, h * .5), h * z, .0040 * t, q - 38, q + 38)
    for q in (-1, 1):
        for k in range(12): p.sign(k + (6 if q > 0 else 0), (w / 2 + q * (.315 + k * .036), h * .5), .040, .0032)
        for z in (-.036, .036): p.line([(w / 2 + q * .30, h * .5 + z), (w / 2 + q * (w / 2 - .035), h * .5 + z)], .0026)
        for z in (-.075, .075):
            t = np.linspace(0, 1, 60); p.line(np.stack([w / 2 + q * (.30 + t * (w / 2 - .34)), h * .5 + z + .018 * np.sin(t * 6 * np.pi)], 1), .0030); p.line(np.stack([w / 2 + q * (.30 + t * (w / 2 - .34)), h * .5 + z - .018 * np.sin(t * 6 * np.pi)], 1), .0030)


def d_neck(p, w, h):
    for k in range(17): p.sign(k * 5 + 2, (w * (k + .8) / 17.6, h * .5), .038, .0025)
    for z in (-.036, .036): p.line([(.035, h * .5 + z), (w - .035, h * .5 + z)], .0026)


def d_flank(p, w, h):
    c = (w * .5, h * .5); star(p, c, h * .26, 8, 3, .0028)
    for z, t in ((.36, 1.), (.33, .45), (.26, .6), (.10, .7)): p.ring(c, h * z, .0042 * t)
    for q in (-1, 1):
        for k in range(5): p.sign(k * 3 + (q > 0), (w * .5 + q * (h * .36 + .035 + k * .042), h * .5), .038, .0030)


def d_mask(p, w, h):
    """The house sign on the brow, a spine of small strokes down the nose, and two long lines that run back along the sides with writing between them."""
    openbook(p, (w / 2, h * .215), .040, .0022); p.line([(w / 2, h * .33), (w / 2, h * .95)], .0026)
    for k in range(11): y = h * (.37 + k * .050); [p.line([(w / 2, y + .010), (w / 2 + q * .020, y - .006), (w / 2 + q * .030, y - .020)], .0016) for q in (-1, 1)]
    for q in (-1, 1):
        for z, t in ((.36, .0024), (.335, .0010), (.215, .0014)): p.line([(w / 2 + q * w * z, y * h) for y in (.05, .97)], t)
        for k in range(17): p.sign(k * 7 + (q > 0), (w / 2 + q * w * .275, h * (.08 + k * .054)), .020, .0015)


def d_mask_bold(p, w, h):
    c = (w / 2, h * .215)
    for z, t in ((.060, 1.), (.053, .5)): p.ring(c, z, .0036 * t)
    for k in range(12): a = math.radians(k * 30 - 90); p.line([(c[0] + z * math.cos(a), c[1] + z * math.sin(a)) for z in (.064, .080 if k % 3 else .105)], .0028)
    p.line([(w / 2, h * .40), (w / 2, h * .93)], .0042)
    for k in range(6): y = h * (.46 + k * .075); [p.line([(w / 2, y), (w / 2 + q * .035, y - .030), (w / 2 + q * .062, y - .024)], .0028) for q in (-1, 1)]
    for q in (-1, 1):          # the brow over each eye
        t = np.linspace(0, 1, 30)
        for z in (0, .010): p.line(np.stack([w / 2 + q * (.085 + .020 * np.cos(np.pi * 2 * t)), h * (.31 + .26 * t) - .022 * np.sin(np.pi * t) + z], 1), .0030)


def d_wing(p, w, h):
    for k in range(int(w / .046)): p.sign(k * 7 + 1, (.046 * (k + .6) + .01, h * .40), .040, .0030)
    for z in (h * .40 - .034, h * .40 + .034): p.line([(.03, z), (w - .03, z)], .0024)
    c = (w / 2, h * .74)
    for z, t in ((.044, 1.), (.038, .5)): p.ring(c, z, .0034 * t)
    star(p, c, .038, 7, 2, .0020, -90)


# ---------------------------------------------------------------- single stones, bands, the rings, the book
def stone(S, name, seed, tipglow=.0):
    s, U, V, w, h, o = S.at(name); c, ro, me, H = glass(S, s, U, V, seed); L = np.array(o.get('line', [])); g = np.zeros(U.shape + (3,), 'f4')
    if len(L) and name.startswith(('stone', 'kite')):          # silver along the sides that are whole, light where it is broken
        for i in range(len(L)):
            a, b = L[i], L[(i + 1) % len(L)]; d = b - a; l = np.linalg.norm(d); t = (((U - a[0]) * d[0] + (V - a[1]) * d[1]) / l ** 2).clip(0, 1); q = np.hypot(U - a[0] - d[0] * t, V - a[1] - d[1] * t)
            if i in o.get('broken', []): g = np.maximum(g, light(q, .009, .0022))
            else: e = ss(.0062, .0054, q); sc, sr = silver(S, s, H); c = lerp(c, sc, e[..., None]); ro = lerp(ro, sr, e); me = lerp(me, 1, e)
    elif name == 'horn': g = light(np.minimum(V, .30), .006, .003) * .7; k = line((V + U * .35) % .034 - .017, .003, .001); c = lerp(c, SILVER, k[..., None]); me = lerp(me, 1, k)
    else: g = light(V - .004, .008, .0022); k = ss(.70, 1., V / h); c = lerp(c, VEIL * 1.2, (k * .5)[..., None])
    S.put(s, c, ro, me, H, g)


def bands(S):
    for name in S.a['rect']:
        if name not in ('break', 'edge', 'trim', 'light', 'rune'): continue
        s, U, V, w, h, _ = S.at(name, 5)
        if name in ('light', 'rune'): q = np.ones(U.shape + (3,), 'f4'); e = .75 + .25 * S.n[2][s][..., None].clip(-1, 1); S.put(s, q * GLOW, .5, 0, 0, (q * (lerp(CORE, GLOW, .55) * .75 if name == 'light' else lerp(CORE, GLOW, .50) * .95) * e))
        elif name == 'trim': H = .0006 * np.cos((U * 2 + V) * 2 * math.pi / .012); c, r = silver(S, s, H); k = ss(.2, -1, np.cos((U * 2 + V) * 2 * math.pi / .012)); S.put(s, lerp(c, DULL * .6, (k * .7)[..., None]), r, 1, H, 0)
        elif name == 'edge': H = -.0006 * line(V - .012, .002, .001); c, r = silver(S, s, H); S.put(s, lerp(c, DULL * .5, (line(V - .012, .003, .002) * .8)[..., None]), r, 1, H, 0)
        else:          # the broken side: shells and steps, brightest under the face, deep violet towards the back
            f1, f2, val = cells_(S.N, s); k = (.35 + .65 * val) * (.75 + .25 * S.n[0][s].clip(-1, 1)); t = (V / .024).clip(0, 1)[..., None]; k = k * (.45 + .55 * ss(-1., 1.2, S.n[3][s])); g = (lerp(CORE, GLOW, .7) * .115 * np.exp(-np.maximum(V - .0015, 0) / .0022)[..., None] + GLOW * .05 * np.exp(-V / .008)[..., None] + SINK * .05) * k[..., None]; S.put(s, lerp(srgb('#d9d2f7'), srgb('#4a4468'), t ** .8), .16 + .2 * val, .1, f1 * .0022, g)


_C = {}


def cells_(N, s):
    if N not in _C: _C[N] = cells_noise((N, N), 15, 5)
    return [q[s] for q in _C[N]]


def inside(S):
    """The backs of the pieces: glass that is lit from the breaks."""
    s, U, V, w, h, _ = S.at('inside'); c, ro, me, H = glass(S, s, U, V, 3); d = np.minimum(np.minimum(U, w - U), np.minimum(V, h - V)); S.put(s, c * .8, ro + .1, me, H, (GLOW * .05 * np.exp(-np.maximum(d, 0) / .012)[..., None] + SINK * .03 * np.exp(-np.maximum(d, 0) / .07)[..., None]))


def tile(S, name, word):
    """A ring's tile: silver frame, dark glass, a word of our signs in light, a rosette at each end. All twelve are alike: the ring stands after every thirty degrees where it stood."""
    s, U, V, w, h, _ = S.at(name); c, ro, me, H = glass(S, s, U, V, 9, .4); d = np.minimum(np.minimum(U, w - U), np.minimum(V, h - V)); e = np.maximum(ss(.0100, .0092, d), line(d - .0135, .0016, .0008)); H = H + e * .0008 - line(d - .0050, .0014, .0008) * .0005; sc, sr = silver(S, s, H); c, ro, me = lerp(c * .5, sc, e[..., None]), lerp(ro, sr, e), lerp(me, 1, e)
    p, q = Pen(w, h, 2000), Pen(w, h, 2000); n = len(word); size = h * .52; step = (w - .060) / n
    for k, i in enumerate(word): p.sign(i, (.030 + (k + .5) * step, h / 2), size, .0036)
    for x in (.020, w - .020): q.ring((x, h / 2), .0085, .0022); q.fill([(x - .004, h / 2), (x, h / 2 - .004), (x + .004, h / 2), (x, h / 2 + .004)])
    m, b, r = p.see(U, V), p.see(U, V, .004), q.see(U, V); c = lerp(c, SILVER, r[..., None]); me = lerp(me, 1, r); S.put(s, c, ro, me, H - m * .0006, lerp(CORE, GLOW, .65) * .70 * m[..., None] + GLOW * (b * .16)[..., None] * (1 - m[..., None]))


def text(p, x0, x1, y0, y1, step, seed, k=1.):
    """Lines of small writing: strokes, not letters of any alphabet."""
    r = np.random.default_rng(seed); y = y0
    while y < y1:
        x = x0; end = x1 - (r.uniform(.2, .6) * (x1 - x0) if r.random() < .14 else r.uniform(0, .008))
        while x < end:
            l = r.uniform(.005, .015); t = np.arange(0, l, .0011); a = step * .24
            if x + l > x1: break
            p.line(np.stack([x + t, y + a * np.sign(np.sin(t * 2900 + r.random() * 6)) * r.uniform(.4, 1.3, len(t))], 1), .0009 * k); x += l + .0030
        y += step


def paper(S, s, U, V, w, h, seed):
    n = S.n[2][s] * .5 + S.f[s] * .5; d = np.minimum(np.minimum(U, w - U), np.minimum(V, h - V)); c = PAPER * (1 + .045 * n + .02 * S.n[0][s])[..., None]; c = lerp(c, STAIN, (ss(.028, .0, d + .006 * S.n[1][s]) * .55 + ss(1.2, 2.4, S.f[s]) * .25)[..., None]); return c, d


def book(S):
    D = S.a['size']['page_r'][2].get('drawing')
    for name, seed in (('page_r', 1), ('page_l', 2)):
        s, U, V, w, h, _ = S.at(name); c, d = paper(S, s, U, V, w, h, seed); p, red, lit = Pen(w, h, 3000), Pen(w, h, 3000), Pen(w, h, 3000)
        if name == 'page_r':          # the barding as it was: what is lost is dotted, and shines
            if D:
                x0, y0, x1, y1 = D['box']; k = min((w - .040) / (x1 - x0), .165 / (y1 - y0)); at = lambda P: (np.asarray(P, float) - [(x0 + x1) / 2, y0]) * k + [w / 2, .040]
                p.line(at(D['horse']), .0011, closed=True)
                for P in D['pieces']: p.line(at(P), .0008, closed=True)
                for P in D['lost']: lit.dash(np.vstack([at(P), at(P)[:1]]), .0017, .004, .0022)
            text(p, .024, w - .022, .225, h - .030, .0105, 4); red.sign(3, (w / 2, .024), .018, .0014); [red.line([(w / 2 + q * .016, .024), (w / 2 + q * .085, .024)], .0010) for q in (-1, 1)]; red.ring((w - .040, .190), .013, .0010); p.line([(w - .052, .182), (w - .085, .150)], .0007)
        else:          # a circle, an initial, two columns
            circle(red, (w / 2, .098), .066, 0, .0011); text(p, .022, w * .5 - .006, .186, h - .028, .0098, 7); text(p, w * .5 + .006, w - .024, .186, h - .028, .0098, 8); red.sign(9, (.030, .024), .022, .0022)
        m, q, l = p.see(U, V), red.see(U, V), lit.see(U, V); c = lerp(c, INK, (m * .85)[..., None]); c = lerp(c, srgb('#5a2f86'), (q * .85)[..., None]); c = lerp(c, GLOW, (l * .8)[..., None]); warm = np.exp(-((U - w / 2) ** 2 + (V - h * .42) ** 2) / .012)[..., None]; gut = ss(.0, .030, U if name == 'page_r' else w - U); c = c * (.55 + .45 * gut)[..., None]
        S.put(s, c, .85, 0, S.n[1][s] * .00012 - m * .0001, WARM * .24 * warm * (.4 + .6 * gut)[..., None] + (CORE * .9 * l[..., None]) + GLOW * .55 * (q + .6 * red.see(U, V, .002))[..., None].clip(0, 1))
    if 'pages' in S.a['rect']: s, U, V, w, h, _ = S.at('pages', 5); k = noise(S.r.shape, 3, 77, (1, 90 ** .5))[s]; k = np.repeat(k[:, :1], k.shape[1], 1) * .7 + S.n[0][s] * .3; S.put(s, lerp(PAPER * .95, STAIN * .55, ss(-.6, 1.6, k)[..., None]), .9, 0, k * .0003, 0)
    if 'cover' in S.a['rect']:
        s, U, V, w, h, _ = S.at('cover'); p = Pen(w, h, 2000); [p.ring((w * .48, h / 2), z, t) for z, t in ((.082, .0040), (.070, .0018))]; openbook(p, (w * .48, h / 2 + .006), .046, .0032); [p.line([(q, q), (w - q, q), (w - q, h - q), (q, h - q)], t, closed=True) for q, t in ((.014, .0034), (.021, .0012))]; m = p.see(U, V); n = S.n[1][s] + S.f[s]; c = srgb('#17131d') * (1 + .18 * n)[..., None]; sc, sr = silver(S, s, m); S.put(s, lerp(c, sc, m[..., None]), lerp(.55, sr, m), m, S.n[1][s] * .0002 + m * .0006, 0)
    if 'corner' in S.a['rect']: s, U, V, w, h, _ = S.at('corner'); c, r = silver(S, s, U); S.put(s, c, r, 1, S.n[1][s] * .0001, 0)


def sheets(S):
    """Loose pages: torn at one side, writing on both; the torn edge still smoulders with light."""
    for i, name in enumerate(sorted(S.a['rect'])):
        if not name.startswith('sheet'): continue
        s, U, V, w, h, _ = S.at(name, 3); c, d = paper(S, s, U, V, w, h, i); p, l = Pen(w, h, 2500), Pen(w, h, 2500); text(p, .020, w - .018, .075 if i % 2 else .030, h - .024, .0140, 20 + i, 2.)
        if i % 2: l.sign(i * 3 + 2, (w / 2, .042), .044, .0032); l.ring((w / 2, .042), .030, .0016)
        else: circle(l, (w * .5, h * .62), min(w * .33, .052), i, .0016)
        t = U - .008 - .0045 * S.n[1][s] - .003 * S.n[0][s]; A = (np.minimum(d - .002, t) > 0).astype('f4'); m, q, b = p.see(U, V), l.see(U, V), l.see(U, V, .003); m = m * (1 - ss(.02, .2, b)); c = lerp(c, INK, (m * .85)[..., None]); c = lerp(c, srgb('#4b2a78'), (q * .9)[..., None]); S.put(s, c, .85, 0, 0, GLOW * .30 * q[..., None] + GLOW * (b * .06)[..., None] + light(t, .004, .0016, .5) * .7 + WARM * .03, A)


def feathers(out):
    """The pegasus's flight feathers are quills: dipped in ink a third of the way up, some ink still climbs along the shaft, and a line of our signs shines beside each shaft. Only colours change, never the cut-out."""
    q = f'{out}/feather_pearl.png'
    if not os.path.exists(q): return
    im = Image.open(q); p = np.asarray(im).copy(); N = p.shape[0]; k = N / 900; c = p[..., :3] / 255.; n1, n2 = noise((N, N), 90, 5), noise((N, N), 14, 6, (.35, 1)); Y, X_ = np.mgrid[0:N, 0:N].astype('f4') / k; ink = np.zeros((N, N), 'f4'); pen = Image.new('L', (N, N), 0); d = ImageDraw.Draw(pen)
    #      left, right, shaft, first and last row of the feather, where the ink ends, signs from, to
    for x0, x1, xs, y0, y1, dip, a, b in ((0, 121, 35, 0, 898, 560, 250, 540), (121, 243, 156, 0, 898, 590, 250, 560), (243, 364, 277, 0, 898, 600, 230, 575), (364, 474, 400, 0, 576, 392, 150, 372), (474, 584, 510, 0, 576, 405, 150, 385), (584, 697, 632, 0, 576, 400, 150, 380)):
        m = (X_ >= x0) & (X_ < x1) & (Y >= y0) & (Y < y1); s = np.abs(X_ - xs); edge = dip - 95 * np.exp(-s / 7) + 14 * n1 + 9 * n2 + .22 * s; ink = np.where(m, np.maximum(ink, ss(-3, 5, Y - edge) + .35 * ss(-46, 6, Y - edge) * (1 - ss(-3, 5, Y - edge))), ink)
        for j, y in enumerate(np.arange(a, b, 23)):
            for t in cells.SIGNS[(j * 5 + int(x0)) % 12]: z = np.array([xs + 17, y]) + t * [1, -1] * 15; d.line([tuple(float(w) * k for w in e) for e in z], fill=255, width=max(1, int(1.9 * k)), joint='curve')
    grey = c.mean(-1, keepdims=True); sheen = ss(-.5, 2., n2)[..., None]; dark = np.array([.085, .070, .135]) * (.55 + .9 * grey) + np.array([.10, .09, .22]) * sheen * grey ** 2; w = np.asarray(pen, 'f4') / 255; new = c * (1 - ink[..., None]) + dark * ink[..., None]; new = new * (1 - .55 * w[..., None]) + np.array([.42, .36, .78]) * .55 * w[..., None]; p[..., :3] = (255 * new.clip(0, 1)).round(); Image.fromarray(p).save(f'{out}/armour/l2_feather.png', optimize=True)
    g = np.asarray(pen.resize((1024, 1024), Image.BOX), 'f4') / 255 * (np.asarray(im.resize((1024, 1024), Image.BOX))[..., 3] > 200); save_rgb((GLOW * .62)[None, None] * g[..., None], f'{out}/armour/l2_feather_glow.png')


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); S = Sheet(A, 'armour', bake); bands(S); 'inside' in S.a['rect'] and inside(S)
    for k, d in dict(chest=d_chest, croup=d_croup, neckL=d_neck, neckR=d_neck, flankL=d_flank, flankR=d_flank).items(): k in S.a['rect'] and plate(S, k, d)
    for i, k in enumerate(S.a['rect']): k.startswith(('stone', 'drop', 'blade')) and stone(S, k, i + 3)
    S.save(out, 'l2_main'); print('PARTS main', round(S.D), 'px/m')
    S = Sheet(A, 'fine', bake); bands(S); 'inside' in S.a['rect'] and inside(S); 'mask' in S.a['rect'] and plate(S, 'mask', d_mask); 'mask_bold' in S.a['rect'] and plate(S, 'mask_bold', d_mask_bold)
    for k in ('wing_upper', 'wing_fore', 'wing_hand'): k in S.a['rect'] and plate(S, k, d_wing)
    for k in ('horn', 'kite'): k in S.a['rect'] and stone(S, k, 5)
    for k, word in (('tile_neck', (0, 9, 2)), ('tile_croup', (4, 1, 10, 6))): k in S.a['rect'] and tile(S, k, word)
    'page_r' in S.a['rect'] and book(S); S.save(out, 'l2_fine'); print('PARTS fine', round(S.D), 'px/m')
    if 'soft' in A: S = Sheet(A, 'soft', bake); sheets(S); S.save(out, 'l2_soft', orm=False, alpha=True); feathers(out); print('PARTS soft', round(S.D), 'px/m')
    done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
