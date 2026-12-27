"""The giant's bronze, the arena's curtain and the horsehair: python3 armours/t3_paint.py <atlas.json> <bake dir> <out dir>.
Every shape comes from t3_forms.py, the same drawing the model is made from; here it is read as fine as the picture allows."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.join(HERE, '..'), HERE]
import numpy as np
import t3_forms as g
import paintlib
from paintlib import *

BRONZE, MID, GROOVE, DEEP, BLACK, SHINE, GOLD = [srgb(c) for c in ('#cf9666', '#a87a52', '#7c5c40', '#4a3827', '#1f1712', '#eec08e', '#ffce84')]
bump = g.bump


class Sheet:
    """One picture in the making: colour, roughness, metal, height in metres, and what the bronze needs to know."""

    def __init__(s, A, bake, name):
        s.N, s.D, s.A = A['px'], A['density'], A; n = s.N; s.ao = np.array(up2(np.load(f'{bake}/{name}_ao.npy').astype('f4'), n)); s.pos = up2(np.load(f'{bake}/{name}_pos.npy').astype('f4'), n); nr = np.load(f'{bake}/{name}_nrm.npy').astype('f4'); po = np.load(f'{bake}/{name}_pos.npy').astype('f4'); s.nz = up2(nr[..., 2], n)
        c = 0; w = 0
        for ax in (0, 1):
            dN, dP = np.roll(nr, -1, ax) - np.roll(nr, 1, ax), np.roll(po, -1, ax) - np.roll(po, 1, ax); q = (dP ** 2).sum(-1); ok = (q < .03 ** 2) & (q > 1e-9); c = c + np.where(ok, (dN * dP).sum(-1), 0); w = w + np.where(ok, q, 0)
        s.curv = up2(np.clip(c / np.maximum(w, 1e-7), -150, 150), n)                   # one over the radius: + on edges, - in hollows
        z = lambda v=0.: np.full((n, n), v, 'f4'); s.base = np.full((n, n, 3), .1, 'f4'); s.rough, s.metal, s.H, s.br, s.polish, s.soot, s.fine = z(.7), z(), z(), z(), z(), z(), z()

    def of(s, name, m=6):
        """Window of a piece and its measures in metres: across (x) and along (y) as the model laid it."""
        r = s.A['rect'][name]; x, y, w, h = r[:4]; o = s.A['size'][name][2]; m = 2 if o.get('band') else m; sl = (slice(max(0, y - m), min(s.N, y + h + m)), slice(0, s.N) if o.get('band') else slice(max(0, x - m), min(s.N, x + w + m))); V, U = np.mgrid[sl].astype('f4'); a, b = (U + .5 - x) / s.D, (V + .5 - y) / s.D
        return (sl, b, a) if len(r) == 5 else (sl, a, b)

    def has(s, name):
        return name in s.A['rect']


def strokes(x, y, P, w):
    """0 to 1 on a line through points, w its half width."""
    d, t = g.poly(x, y, P); return 1 - ss(w * .6, w, d), t


def paint_face(s):
    sl, X, Y = s.of('br_face'); u, v = (X - .42) / g.FACE, (.17 - Y) / g.FACE; k = g.FACE; r, th = g.rho(u, v); h = g.face(u, v); H = (h - blur(np.pad(h, 24, mode='edge'), .0075 * s.D)[24:-24, 24:-24]) * k * .8
    c, d, an, idn = g.curls(u, v); hair = ss(g.VIS - .1, g.VIS + .4, r); sp = np.cos(an * np.sign(np.sin(idn * 1.7) + .01) + d * 10.5); H += hair * (d < 1) * (.0024 * sp * ss(1, .8, d) - .0010)                               # the snails' winding
    dm, t = g.poly(np.abs(u), v, g.STACHE); inm = ss(.95, .7, dm / np.maximum(1 - .55 * t ** 1.5, .2)) * (v < -5.6); H += inm * .0014 * np.cos(dm * 17 + t * 3); hair = np.maximum(hair, inm); H = np.where(inm > .5, inm * .0014 * np.cos(dm * 17 + t * 3), H)
    a = np.abs(u); brow = ss(.55, .15, np.abs(v - (-.70 + .42 * a - .031 * np.maximum(a - 1.6, 0) ** 2.2))) * ss(.5, 1.0, a) * ss(6.6, 5.6, a) * (1 - hair); H += brow * .0016 * np.cos((u * np.sign(u) * 1.0 - v * 1.6) * 7.0)          # brows, hair by hair
    for q, w in ((2.75, .10), (2.2, .09)):                 # the furrows of a stern man
        H -= .0022 * bump(v - q * .62 - .10 * np.cos(u * .8), w) * ss(3.8, 2.4, a) * (1 - hair)
    H -= .0016 * bump(a - .42 - .06 * v, .08) * ss(-1.0, -.2, v) * ss(1.5, .8, v)
    n = fractal(u.shape, 60, 5, 3); rng = np.random.default_rng(4)                            # the crack, from the broken temple through the empty eye to the beard, held by staples
    P = np.array([(-8.6, 3.9), (-6.9, 2.1), (-5.6, 1.3), (-4.4, -.2), (-3.6, -1.2), (-3.5, -2.6), (-4.4, -3.7), (-4.1, -5.0), (-5.6, -6.6), (-6.3, -8.4)]); d1, t1 = g.poly(u + .10 * n, v + .10 * noise(u.shape, 26, 9), P); cr = 1 - ss(.05, .13, d1); lip = bump(d1 - .20, .07); H += -.0050 * cr + .0008 * lip
    st = np.zeros_like(u); sh = np.zeros_like(u)
    for i, q in ((1, .5), (2, .55), (5, .45), (6, .5), (7, .6)):
        c0 = P[i] * (1 - q) + P[i + 1] * q; e = P[i + 1] - P[i]; e = np.array([-e[1], e[0]]) / np.linalg.norm(e); e = e + rng.normal(0, .12, 2); x_, y_ = (u - c0[0]) * e[0] + (v - c0[1]) * e[1], -(u - c0[0]) * e[1] + (v - c0[1]) * e[0]; b = np.maximum(np.abs(x_) - .78, np.abs(y_) - (.17 + .13 * ss(.45, .75, np.abs(x_)))); st = np.maximum(st, 1 - ss(-.03, .03, b)); sh = np.maximum(sh, ss(.22, .02, b))
    H = np.where(st > .5, .0020 * ss(0, 1, st), H * (1 - st)); s.soot[sl] += .8 * sh * (1 - st) + 1.0 * cr * (1 - st)
    s.H[sl] += H; s.br[sl] = 1
    e = g.EYE; x, y = a - e[0], v - e[1]; al = (x / 1.62) ** 2 + np.abs((y + .10 * x) / .78) ** 1.7; s.soot[sl] += 1.6 * ss(1.05, .75, al)                        # black in the eyes
    for q, w, L, m in ((-1.0, .28, 5.5, 1.), (.15, .40, 6.5, .9), (1.15, .22, 4.0, .7)):         # rain ran out of them for a thousand years
        f = bump(x - q * 1.0 - .25 * np.sin(v * 1.3 + q * 5) * .5, w * (1 + .5 * ss(-2, -8, v))); s.soot[sl] += .55 * m * f * ss(-.55, -.9, y) * ss(-L - .8, -1.2, y) * (1 - hair * .7) * (.6 + .4 * np.clip(noise(u.shape, 9, 3, (9, .8)), -1, 1))
    rub = noise(u.shape, 30, 14); nw = .75 + .62 * ss(-1.6, -4.6, v); nose = ss(1.25, .55, np.abs(u) / nw + .10 * rub) * ss(-.9, -3.4, v + .3 * rub) * ss(-5.7, -5.2, v); s.polish[sl] += 1.15 * nose + .35 * g.blob(u, v, .6, -8.05, 1.3, .35) + .30 * g.blob(u, v, 4.9, -3.3, 1.1, .7)
    s.soot[sl] += .45 * hair * ss(.55, 1.05, d) + .22 * hair * ss(.4, -.6, sp) * (d < 1)


def paint_eye(s):
    if s.has('st_eye'):                                    # white stone, a ring of dark amber, a black pupil that looks a little down at who stands there
        sl, X, Y = s.of('st_eye'); r0 = s.A['size']['st_eye'][0] / 2; x, y = (X - r0), (Y - r0); d = np.hypot(x, y); n = fractal(x.shape, 16, 8, 3); iris = ss(.0215, .0200, d); pup = ss(.0098, .0088, d); an = np.arctan2(y, x); col = lerp(srgb('#d9cdb4') * (1 + .08 * n[..., None]), srgb('#a8621c') * (1 + .35 * np.cos(an * 23 + 3 * n) * .5 + .8 * ss(.010, .02, d))[..., None], iris[..., None]); col = lerp(col, srgb('#060403'), np.maximum(pup, ss(.0012, .0004, np.abs(d - .0208)))[..., None])
        s.base[sl] = col; s.rough[sl] = .22; s.metal[sl] = 0; s.H[sl] += .0002 * n
    for k, c, c2, ro in (('nt_twig', '#6f5636', '#cdb47c', .9), ('nt_egg', '#8fb9b2', '#cfe0d2', .42)):
        if s.has(k):
            sl, X, Y = s.of(k); n = noise(X.shape, 7, 12, (1, .12) if k == 'nt_twig' else (1, 1)); s.base[sl] = lerp(srgb(c), srgb(c2), ss(-.8, 1.2, n)[..., None]); s.rough[sl] = ro; s.metal[sl] = 0; s.ao[sl] = .72 + .28 * s.ao[sl]          # the socket's own shadow is dark enough
            if k == 'nt_egg':
                s.base[sl] = lerp(s.base[sl], srgb('#4a2f1e'), (np.maximum(ss(1.15, 1.45, noise(X.shape, 2.6, 31)), ss(1.3, 1.6, noise(X.shape, 5, 33))) * .92)[..., None])
    if s.has('nt_cup'):                                    # woven straw, dark where the eggs lie; and a pale feather with dark bars
        sl, X, Y = s.of('nt_cup'); x, y = (X - .056) / .050, (Y - .036) / .030; r, an = np.hypot(x, y), np.arctan2(y, x); n = fractal(x.shape, 14, 51, 3); q = np.maximum(np.cos(an * 34 + r * 13 + 2.2 * n), np.cos(an * 27 - r * 17 + 2.6 * n)); s.base[sl] = lerp(srgb('#2a1c10'), srgb('#b3935a'), (ss(-.2, 1, q) * (.25 + .75 * ss(.45, 1.0, r)))[..., None]); s.H[sl] += .0009 * q; s.rough[sl] = .92; s.metal[sl] = 0; s.ao[sl] = .55 + .45 * s.ao[sl]
    if s.has('nt_feather'):
        sl, X, Y = s.of('nt_feather'); w = np.abs(Y - .0095) / .0095; n = noise(X.shape, 6, 52); bar = ss(.1, .6, np.sin((X + .5 * np.abs(Y - .0095)) * 2 * np.pi / .021 + .5 * n)); c = lerp(srgb('#e2d8c2'), srgb('#6a523c'), (.8 * bar * ss(.004, .016, X))[..., None]); s.base[sl] = lerp(c, srgb('#efe6d2'), ss(.16, .08, w)[..., None]); s.H[sl] += .0004 * np.cos((X - .7 * np.abs(Y - .0095)) * 2 * np.pi / .0022); s.rough[sl] = .7; s.metal[sl] = 0; s.ao[sl] = .7 + .3 * s.ao[sl]


def paint_hand(s):
    for name, off, fingers in (('br_hand', (.33, .56), g.FINGERS), ('br_thumb', (-.02, .47), None)):
        sl, X, Y = s.of(name); p, q = (X - off[0]) / g.HAND, (Y - off[1]) / g.HAND; H = np.zeros_like(p); s.br[sl] = 1
        if fingers:
            for k, (p0, q0, p1, L, hw) in enumerate(fingers):
                x = (q - g.WEB) / L; c = p0 * 1.04 + (p1 - p0) * np.clip(x, 0, 1.2) ** 1.15; w = (p - c) / (hw * .92); on = (np.abs(w) < 1.25)
                nail(s, sl, H, x, w, on, .845, .985); fi = on * ss(-.08, .04, x); s.soot[sl] += .75 * fi * ss(.66, .98, np.abs(w)); s.polish[sl] += fi * (.42 * bump(x - .345, .045) + .26 * bump(x - .70, .035)) * ss(.70, .15, np.abs(w)) + .40 * g.blob(p, q, p0, q0, .52, .55)          # dark between the fingers, worn bright on every joint
                for y0, m in ((.36, 1.), (.70, .8)):          # the skin over the joints
                    for j in (-1.6, -.7, .2, 1.1):
                        H -= on * m * .0016 * bump(x - y0 - j * .017 - .010 * w * w * np.sign(j), .0042) * ss(.95, .55, np.abs(w))
                for j in (-.5, 0., .5):
                    H -= .0011 * bump(q - q0 - j - .25 * (p - p0) ** 2 * np.sign(j + .01), .07) * ss(.8, .3, np.abs(p - p0))
            for P, wv in (([(-2.2, -7.6), (-1.6, -5.2), (-2.3, -3.2), (-1.9, -1.6)], .17), ([(-1.6, -5.2), (.2, -3.6), (.1, -1.5)], .14), ([(2.4, -7.0), (1.7, -4.8), (2.4, -2.8), (2.0, -1.5)], .15)):          # veins
                d, t = g.poly(p + .10 * noise(p.shape, 60, 2), q, g._bow(P)); H += .0030 * bump(d, wv)
            b = np.maximum(np.abs(p - .4) - .62, np.abs(q + 6.7) - .42); H += .0012 * (1 - ss(-.04, .02, b)) - .0022 * bump(b - .05, .035); s.soot[sl] += .8 * bump(b - .06, .05)          # a founder's patch
            s.soot[sl] += .55 * ss(-8.6, -11.2, q)
        else:
            C = np.array([np.interp(np.linspace(0, 4, 40), range(5), [a[k] for a in g.THUMB]) for k in (0, 1)]).T
            for _ in range(6):
                C[1:-1] = (C[:-2] + 2 * C[1:-1] + C[2:]) / 4
            d, t = g.poly(p, q, C); T = np.gradient(C, axis=0); cx = np.stack([np.interp(t * 39, range(40), C[:, k]) for k in (0, 1)], -1); tt = np.stack([np.interp(t * 39, range(40), T[:, k]) for k in (0, 1)], -1); tt /= np.linalg.norm(tt, axis=-1, keepdims=True); sd = -(p - cx[..., 0]) * tt[..., 1] + (q - cx[..., 1]) * tt[..., 0]; end = (p - C[-1, 0]) * tt[..., 0] + (q - C[-1, 1]) * tt[..., 1]; x = t + np.maximum(end, 0) / 9; nail(s, sl, H, x, sd / 1.08, np.abs(sd) < 1.4, .80, .975)
            for j in (-1.4, -.4, .6):
                H -= .0016 * bump(x - .60 - j * .020, .006) * ss(1.05, .6, np.abs(sd / 1.1))
        s.H[sl] += H


def nail(s, sl, H, x, w, on, a, b):
    """A finger nail: the thing that says at once: this is a hand."""
    m = (a + b) / 2; e = ((np.abs((x - m) / (b - a) * 2)) ** 3.2 + np.abs(w / .66) ** 3.2) ** (1 / 3.2); body = on * (1 - ss(.94, 1.0, e)); H += body * (.0030 - .0016 * (w / .66) ** 2) - on * .0034 * bump(e - 1.07, .055) + on * .0012 * bump(e - 1.24, .08); s.polish[sl] += .45 * body; s.soot[sl] += on * .7 * bump(e - 1.07, .06)


def paint_helmet(s):
    sl, X, Y = s.of('br_helmet'); l, b = X + g.L0, Y; out, ear = g.closed(np.array(g.OUT) * [1, g.KD]), g.closed(np.array(g.EAR) * [1, g.KD], 80); do, de = g.inside(l, b, out), -g.inside(l, b, ear); d = np.minimum(np.where(b < .012, 1, do), de); s.br[sl] = 1; H = .0022 * bump(d - .0165, .0022) - .0014 * bump(d - .0205, .0016); H -= .0012 * bump(d - .0125, .0014)
    dk = np.zeros_like(l); dg = b / g.KD                              # six round holes to breathe through, and two more by the ear
    for cl, cd in [(.338, 9.5), (.374, 9.5), (.410, 9.5), (.350, 17.5), (.386, 17.5), (.420, 16.5)]:
        r = np.hypot(l - cl, (b - cd * g.KD)); dk = np.maximum(dk, ss(.0078, .0066, r)); H += .0022 * bump(r - .0100, .0018); H -= .0050 * ss(.0082, .0062, r)
    # the cheek piece counts: a stroke for every time it came back out of the gate
    k = 0; rng = np.random.default_rng(8); cut_ = np.zeros_like(l)
    for row in range(5):
        for grp in range(3 if row < 4 else 2):
            for i in range(5):
                if row == 4 and grp == 1 and i > 2:
                    break
                cx, cy = .150 + grp * .056 + row * .010 + (i if i < 4 else 1.5) * .0092 + rng.normal(0, .0008), (113.5 + row * 7.3) * g.KD + rng.normal(0, .0006); e = (.0010 + rng.normal(0, .0012), .0050 + rng.normal(0, .0007)) if i < 4 else (.0185, .0042); P = [(cx - e[0], cy - e[1]), (cx + e[0], cy + e[1])]; m, _ = strokes(l, b, P, .0014); cut_ = np.maximum(cut_, m)
    cut_ *= ss(.016, .022, do); H -= .0014 * cut_; s.polish[sl] += .9 * cut_ + .25 * bump(d - .0165, .003); s.soot[sl] += 2. * dk + .5 * bump(d - .0205, .003); s.metal[sl] = 1 - dk; s.H[sl] += H


def paint_rest(s):
    for n in ('br_band', 'br_comb', 'br_side', 'br_in', 'br_rim', 'br_roll', 'br_lock', 'br_stud', 'br_rail', 'br_ring', 'ir_band', 'ir_chain'):
        if not s.has(n):
            continue
        sl, X, Y = s.of(n); s.br[sl] = 1; w, h = s.A['size'][n][:2]
        if n == 'br_band':
            d = np.minimum(np.minimum(X, w - X), h - Y); s.H[sl] += .0020 * bump(d - .017, .0022) - .0012 * bump(d - .0215, .0016) + .0007 * fractal(X.shape, 26, 40, 2); s.soot[sl] += .35 * ss(.65, 1.0, X / w)
        if n == 'br_lock':
            q = 3 * Y / h * 2 * np.pi + X * 44; v = np.abs(np.cos(q / 2)); s.H[sl] += .0048 * v ** .6 + .0007 * np.cos(q * 5); s.soot[sl] += .75 * ss(.42, .05, v); s.polish[sl] += .22 * ss(.75, 1, v)          # three strands twisted round each other
        if n in ('br_in', 'br_rim'):
            s.soot[sl] += 1.1
        if n == 'br_comb':
            d = g.arcade(X, Y + .004); s.H[sl] += .0018 * bump(d - .0035, .0022); s.soot[sl] += .5 * ss(.030, .008, Y) + .3 * bump(d - .0085, .003); s.polish[sl] += .25 * bump(d - .0035, .002)
        if n.startswith('ir_'):
            s.soot[sl] += .55 + .25 * fractal(X.shape, 30, 77, 3); s.H[sl] += .0005 * fractal(X.shape, 14, 78, 3)
        if n == 'br_ring':
            s.polish[sl] += .8; s.H[sl] += .0012 * np.cos(X * 2 * np.pi / .012)
    if s.has('lt_cord'):
        sl, X, Y = s.of('lt_cord'); q = np.cos((X / .016 + Y / .079) * 2 * np.pi); s.base[sl] = lerp(srgb('#2a150e'), srgb('#8a6238'), ss(-.9, .8, q)[..., None]); s.H[sl] += .0022 * np.sqrt(np.clip(.5 + .5 * q, 0, 1))
    for k in (0, 1):                                        # leather tongues, a bronze shoe on each and a boss halfway
        n = f'lt_strap{k}'
        if s.has(n):
            sl, X, Y = s.of(n); w, h = s.A['size'][n][:2]; L, A_ = (X, Y) if w > h else (Y, X); L1, W1 = max(w, h), min(w, h); e = np.minimum(A_, W1 - A_); n1 = fractal(X.shape, 40, 21 + k, 4); n2 = cells(X.shape, 5, 5)[0]; col = lerp(srgb('#3a2216'), srgb('#6e4830'), np.clip(.45 + .25 * n1 + .4 * ss(.006, 0, e), 0, 1)[..., None]); shoe = ss(L1 - .040, L1 - .0385, L); r = np.hypot(L - L1 * .52, A_ - W1 / 2); boss = ss(.0145, .0135, r); m = np.maximum(shoe, boss)
            st = bump(e - .0065, .0009) * (np.sin(L * 2 * np.pi / .0075) > -.3) * (1 - m); s.base[sl] = lerp(col, srgb('#a98d62'), (st * .7)[..., None]); s.rough[sl] = .62 - .12 * ss(.006, 0, e); s.H[sl] += .0006 * n2 + .0012 * st - .0016 * bump(e - .0065, .0018) * (1 - m) + .0022 * shoe + boss * .0040 * np.sqrt(np.clip(1 - (r / .0145) ** 2, 0, 1)) - .0016 * bump(L - L1 + .034, .0016) * shoe; s.br[sl] = m; s.soot[sl] += .5 * bump(r - .0155, .0015) + .5 * bump(L - L1 + .041, .0018)


def bronze(s):
    """Cast bronze that stood outdoors: brown-black in every hollow, warm where the weather washed it, bright where it is touched and where edges rub."""
    n = s.N; sh = (n, n); n1, n2, n3 = fractal(sh, 220, 1), fractal(sh, 46, 2, 4), noise(sh, 5, 3); pits = cells(sh, 11, 7); pit = ss(.26, .06, pits[0]) * (pits[2] > .93); s.H += s.br * (.00022 * n2 + .00005 * n3 - .0009 * pit)
    cav = s.H - blur(s.H, .0035 * s.D); cv = np.clip(cav / .0010, -1.5, 1.5); hollow = ss(.96, .50, s.ao); edge = ss(22, 75, s.curv); dell = ss(-12, -70, s.curv)
    dark = np.clip(.75 * hollow + .60 * dell + .45 * np.clip(-cv, 0, 1.5) + s.soot + .16 * n1 + .13 * n2 + .20 * ss(.2, -.8, s.nz) - .35 * edge - .25 * np.clip(cv, 0, 1), 0, 1.6) * (1 - np.clip(s.polish, 0, 1) * .92); shine = np.clip(.75 * edge + .45 * np.clip(cv, 0, 1.2) + .12 * n2 + s.polish - .5 * hollow - .5 * s.soot, 0, 1)
    c = lerp(MID, BRONZE, np.clip(.60 + .28 * n1 + .14 * n2, 0, 1)[..., None]); c = lerp(c, GROOVE, ss(.10, .50, dark)[..., None]); c = lerp(c, DEEP, ss(.42, .85, dark)[..., None]); c = lerp(c, BLACK, ss(.85, 1.4, dark)[..., None]); c = lerp(c, SHINE, (shine * .85)[..., None]); c = lerp(c, GOLD, (np.clip(s.polish, 0, 1.2) * .75)[..., None].clip(0, 1))
    ro = .44 + .30 * ss(.2, 1., dark) - .16 * shine - .10 * np.clip(s.polish, 0, 1) + .035 * n2 + .02 * n3; me = 1 - .80 * ss(.55, 1.25, dark); m = s.br[..., None]; s.base = lerp(s.base, c, m); s.rough = lerp(s.rough, ro, s.br); s.metal = np.where(s.br > .5, me, s.metal * (s.br > .5))


def cloth(s, name):
    """Heavy wool, dyed dark red, faded on the back and dirty at the hem; along the hem the arcade of the arena in dull thread."""
    sl, X, Y = s.of(name); w, h = s.A['size'][name][:2]; e = h - Y; px = s.D; n1, n2 = fractal(X.shape, 160, 3), fractal(X.shape, 24, 4, 3); wv = np.cos(X * 2 * np.pi / .0056) * np.cos(Y * 2 * np.pi / .0056 + np.pi * (np.floor(X / .0028) % 2)); c = lerp(srgb('#38100f'), srgb('#6e2320'), np.clip(.46 + .20 * n1 + .10 * n2 + .22 * ss(.55, 0, Y / h), 0, 1)[..., None]); H = .00045 * wv + .0007 * n2
    per = .074; x = (X / per) % 1 - .5; yb = (e - .030) / per; leg = (np.abs(np.abs(x) - .33) < .055) & (yb > 0) & (yb < .62); r = np.hypot(x, yb - .62); arch = (np.abs(r - .33) < .055) & (yb >= .62); ped = (np.abs(yb + .03) < .05); inner = (r < .16) & (yb > .5); ln = np.maximum(bump(e - .016, .0032), np.maximum(bump(e - .022 - per * 1.18, .0028), .8 * bump(e - .032 - per * 1.18, .0014))); th_ = np.clip(np.maximum(leg | arch | ped | inner, ln), 0, 1); th_ = blur(np.pad(th_.astype('f4'), 8, mode='edge'), .8)[8:-8, 8:-8]
    fr = th_ * (.82 + .18 * np.clip(n2, -1, 1)) * (.75 + .25 * np.cos((X + Y) * 2 * np.pi / .0034)); c = lerp(c, srgb('#9c7440'), np.clip(fr, 0, 1)[..., None] * .85); H += .0011 * th_
    dirt = ss(.16, 0, e + .03 * n1) * .55 + .5 * ss(.95, .5, s.ao[sl]); c = lerp(c, srgb('#1d120d'), np.clip(dirt, 0, .85)[..., None]); s.base[sl] = c; s.rough[sl] = .90 - .22 * th_; s.H[sl] = H; s.metal[sl] = .25 * th_


def hair(s, alpha):
    R0, M0, T0 = srgb('#0f0403'), srgb('#430e09'), srgb('#702010')
    for n in ('hr_side', 'hr_tip'):
        sl, X, Y = s.of(n); w, h = s.A['size'][n][:2]; hi = Y / h; wob = X + .004 * np.sin(hi * 5 + noise(X.shape, 60, 6) * 1.2); k = np.random.default_rng(9).random(4096); a = lambda p, q: k[(np.floor(wob / p).astype(int) + q) % 4096]; sm = lambda p, q: (lambda f, t: lerp(k[(f + q) % 4096], k[(f + 1 + q) % 4096], t * t * (3 - 2 * t)))(np.floor(wob / p).astype(int), (wob / p) % 1); st = .5 * sm(.0021, 0) + .3 * sm(.0050, 700) + .35 * sm(.017, 1500); tuft = np.abs(np.sin(wob * np.pi / .031 + 2 * sm(.05, 90)))
        deep = np.clip(1.05 - st * 1.10 - .14 * tuft, 0, 1); up = hi if n != 'hr_tip' else .80 + .30 * hi; c = lerp(R0, M0, ss(.0, .55, up)[..., None]); c = lerp(c, T0, (ss(.55, 1.05, up) * .75)[..., None]); c = c * (1.25 - .95 * deep)[..., None]; s.base[sl] = c; s.rough[sl] = .74 + .14 * deep; s.H[sl] = .0030 * (st - .5) + .0008 * tuft
        s.ao[sl] = np.maximum(s.ao[sl], .95) if n == 'hr_tip' else lerp(s.ao[sl], 1, ss(.40, .78, hi))          # the cards shade each other in the bake; hair lets light through
        if n == 'hr_tip':
            e = .52 + .40 * sm(.0044, 311) + .16 * sm(.021, 77); gap = sm(.0030, 2100); alpha[sl] = ss(.03, -.03, hi - e) * ((gap > .30 + .0 * hi) | (hi < .20)) * 1.
        else:
            alpha[sl] = 1; top = ss(.83, .90, hi)[..., None]; e = np.clip(.55 + .30 * noise(X.shape, 3.2, 61) + .12 * noise(X.shape, 11, 62), 0, 1.2)[..., None]; s.base[sl] = lerp(s.base[sl], lerp(R0 * 2, T0 * .80, e), top); s.H[sl] *= 1 - .7 * top[..., 0]; s.ao[sl] = lerp(s.ao[sl], 1, top[..., 0])          # seen from above and from the front: the ends of ten thousand hairs, no hole between them


def quiet(s, *more):
    """What no corner of the model touches gets the mean tone of its own piece: the files stay small, and the coarse levels, that reach a little further, still find a fitting colour."""
    used = blur((np.abs(s.pos).sum(-1) > 1e-5).astype('f4'), 8) > .01
    for name in s.A['rect']:
        sl = s.of(name, 0)[0]; m = used[sl]
        for a in (s.base, s.rough, s.metal, s.ao, s.H, *more):
            if m.any() and not m.all():
                q = a[sl]; q[~m] = np.median(q[m], axis=0)


def lean(im, path, write=paintlib.write):
    """Steps of two in 255: nobody sees them, and the files shrink by a fifth. Transparency stays as it is."""
    a = np.asarray(im).copy(); k = 3 if a.ndim == 3 else None; q = a[..., :k]; a[..., :k] = np.minimum((q.astype('u2') + 1) // 2 * 2, 254).astype('u1'); write(Image.fromarray(a), path)


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); s = Sheet(A['armour'], bake, 'armour'); paint_face(s); paint_eye(s); paint_hand(s); paint_helmet(s); paint_rest(s); bronze(s); quiet(s); paintlib.write = lean
    save_rgb(np.clip(s.base * (.55 + .45 * s.ao[..., None]), 0, 1), f'{out}/armour/t3_main.png'); save_orm(s.ao, np.clip(s.rough, .12, 1), np.clip(s.metal, 0, 1), f'{out}/armour/t3_main_orm.png', 1024); normal_png(s.H, s.D, f'{out}/armour/t3_main_n.png')
    q = Sheet(A['soft'], bake, 'soft'); al = np.ones((q.N, q.N), 'f4'); cloth(q, 'cl_front'); cloth(q, 'cl_rear'); hair(q, al); quiet(q); im = to_srgb(np.clip(q.base * (.45 + .55 * q.ao[..., None]), 0, 1)); im = np.dstack([im, al]); lean(Image.fromarray((im * 255 + .5).astype('u1'), 'RGBA'), f'{out}/armour/t3_soft.png'); save_orm(q.ao, np.clip(q.rough, 0, 1), q.metal, f'{out}/armour/t3_soft_orm.png', 512); normal_png(q.H, q.D, f'{out}/armour/t3_soft_n.png', size=1024); done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
