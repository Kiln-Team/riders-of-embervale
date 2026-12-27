"""Spellbound Barding (l2), the arch-mage's: an armour that was smashed long ago, and a book that won't believe it. It reads out how the barding was, and every splinter stands in the air where it belongs; what is lost is drawn in light.
Nothing touches the horse. Pieces: l2_shapes.py. Cracks and signs: l2_cells.py. Pictures: l2_paint.py."""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))          # its own two modules lie beside it

import armour_float
import forge as f
import l2_cells as cells
import tack
from forge import R, curve, lerp, ss
from l2_shapes import *

MANE = 'armoured'
BOLD = os.environ.get('HEAD') == 'bold'          # the first head: a tall horn in five drums, a high brow, the stones on the neck upright. The sleek one is what the armour wears
IDEA = os.environ.get('IDEA', 'A')          # the two outlines that lost are at the end of this file: B, C
NIGHT = dict(tint='#c9cfe6')
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/l2_main', normal='armour/l2_main_n', orm='armour/l2_main_orm', glow='armour/l2_main_glow', strength=1.7),
                'AR_Fine': dict(kind='opaque', albedo='armour/l2_fine', normal='armour/l2_fine_n', orm='armour/l2_fine_orm', glow='armour/l2_fine_glow', strength=1.7),
                'AR_Soft': dict(kind='dithered', albedo='armour/l2_soft', roughness=.85, glow='armour/l2_soft_glow', strength=1.4),
                'WH_Feather': dict(albedo='armour/l2_feather', glow='armour/l2_feather_glow', strength=1.5),          # quills: dipped in ink, with a line of writing along each
                'WH_Steel': dict(albedo='metal_albedo', normal='metal_normal', orm='metal_orm', tint='#dfe3f2'), 'WH_Leather': dict(albedo='leather_albedo', normal='leather_normal', orm='leather_orm', tint='#3f4a86')}}
LIGHTS = [dict(at='Chest', offset=(.10, 0, .45), colour='#c0b0ff', radius=3.4, brightness=.42), dict(at='Pelvis', offset=(0, .30, -.10), colour='#c0b4ff', radius=3.4, brightness=.26)]
o = armour_float.JOINTS; place = lambda n: np.array([o[n][1][0], -o[n][1][2], o[n][1][1]], float)          # a joint's place in Blender's axes


# ---------------------------------------------------------------- the whole plates, as they were before the blow
def chest(T):
    n, m = 33, 17; deg = np.linspace(0, 100, n); phi = np.radians(deg); t = np.linspace(0, 1, m); top = curve([0, 16, 34, 58, 82, 100], [1.795, 1.805, 1.865, 1.905, 1.885, 1.83])(deg); bot = curve([0, 14, 34, 58, 82, 100], [1.425, 1.450, 1.475, 1.500, 1.560, 1.64])(deg)
    O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = lerp(top[:, None], bot[:, None], t[None]); D = np.repeat(np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)[:, None], m, 1)
    P = f.raysurf(T, O, D, offset=.055, smooth=16, hold=.02, convex=True); keel = .050 * np.clip(1 - deg / 30, 0, 1) ** 1.25; P = P + D * (keel[:, None] * (.6 + .4 * np.sin(np.pi * t))[None] + .020 * t[None] ** 2)[..., None]
    return Plate('chest', both(P), lambda q: q - np.array([0, tack.CF, 1.6]))


def croup(T):
    n, m = 31, 21; q = np.linspace(0, 1, n); t = np.linspace(0, 1, m); a = np.radians(np.minimum(q / .64, 1) * 92); drop = np.clip((q - .64) / .36, 0, 1) * .27; back = np.radians(curve([0, 20, 45, 70, 92], [24, 36, 53, 62, 64])(np.degrees(a)))
    b = back[:, None] * t[None] ** 1.25; O = np.zeros((n, m, 3)); O[..., 1] = lerp(.25, .46, t)[None]; O[..., 2] = tack.ZC - drop[:, None]; D = np.stack([np.sin(a)[:, None] * np.cos(b), np.sin(b), np.cos(a)[:, None] * np.cos(b)], -1)
    P = f.raysurf(T, O, D, offset=.075, smooth=14, hold=.02); P = P + D * (.018 * np.clip(1 - np.degrees(a) / 16, 0, 1)[:, None] ** 1.3 + .035 * drop[:, None] / .27)[..., None]; wave = .028 * np.abs(np.sin(np.pi * t * 3.5)) ** .8 - .05 * ss(.3, 0, t); P[..., 2] -= (np.clip((q - .8) / .2, 0, 1)[:, None] * wave[None])
    return Plate('croup', both(P), lambda q: q - np.stack([0 * q[..., 0], np.clip(q[..., 1], -9, .5), 0 * q[..., 2] + 1.55], -1))


def neck(T, side):
    ax, tan, up = tack.neck_axis(T); n, m = 31, 13; i = np.linspace(11, 54, n); g = lambda A: np.stack([np.interp(i, np.arange(len(A)), A[:, c]) for c in range(3)], 1); C, U = g(ax), g(up); th = np.radians(np.linspace(15, 57, m) if BOLD else np.linspace(13, 45, m)); O = np.repeat(C[:, None], m, 1); D = np.sin(th)[None, :, None] * X * side + np.cos(th)[None, :, None] * U[:, None]
    return Plate('neckL' if side > 0 else 'neckR', f.raysurf(T, O, D, offset=.060 if BOLD else .048, smooth=12, hold=.02, reach=.7), lambda q: q - O)


def flank(T, side):
    n, m = 25, 13; y = np.linspace(-.44, .27, n); t = np.linspace(0, 1, m); top = curve([-.44, -.20, -.10, .10, .27], [1.335, 1.335, 1.40, 1.55, 1.57])(y); bot = curve([-.44, -.25, 0, .15, .27], [1.21, 1.15, 1.13, 1.20, 1.31])(y); O = np.zeros((n, m, 3)); O[..., 1] = y[:, None]; O[..., 2] = np.maximum(lerp(top[:, None], bot[:, None], t[None]), 1.40); D = np.zeros((n, m, 3)); D[..., 0] = side
    P = f.raysurf(T, O, D, offset=.085, smooth=16, hold=.02); P[..., 2] = lerp(top[:, None], bot[:, None], t[None]); P[..., 0] -= side * .25 * np.clip(1.40 - P[..., 2], 0, 1); return Plate('flankL' if side > 0 else 'flankR', P, (side, 0, -.2))


def mask(T):
    """Follows the skull a finger's breadth off it, from between the ears to a point over the nose: no brow, no crest, one clean ridge."""
    l = np.linspace(-.012, .562, 41); half = curve([-.012, .03, .07, .110, .145, .180, .225, .270, .315, .365, .45, .562], [17, 27, 41, 53, 53, 45, 42, 46, 59, 62, 40, 14])(l); t = np.linspace(0, 1, 17); O = np.repeat((tack.POLL + tack.HX * l[:, None])[None], 17, 0); a = np.radians(t[:, None] * half[None]); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN
    P = f.raysurf(T, O, D, offset=.021, smooth=14, hold=.004, reach=.5); P = P - D * (.010 * ss(.38, .56, l))[None, :, None]; P = P + D * (.010 * np.clip(1 - t * 5, 0, 1)[:, None] ** 1.2)[..., None]; return Plate('mask', both(P), lambda q: q - np.concatenate([O[:0:-1], O]))


def blades(T):
    """What bursts back from the brow: three thin splinters that lie over the poll between the ears and lead into the stones on the neck."""
    p = Loose('blades', 'AR_Main', sharp=12.); ax, tan, up = tack.neck_axis(T); back = unit(-tan[56] * .80 + up[56] * .30)
    for x, y, l, h in ((.004, .0, .210, .019), (-.027, .014, .150, .013), (.031, .024, .125, .012)):
        c = tack.POLL + tack.HX * (-.022 - y) + X * x; d = T.first(c, tack.HN, .5); c = c + tack.HN * ((d if math.isfinite(d) else .06) + .062); B = unit(back + X * x * 4); A = unit(X - B * (X @ B)); gem(p, c, A, B, [(-h * .6, .004), (h * .7, -.004), (h, l * .40), (.002, l), (-h, l * .34)], .011, 'drop', size=(.08, .22), broken=(0,), off=(.006, .008)); p.hang({'skull': .75, 'neck_004': .25})


def mask_bold(T):
    l = np.linspace(-.010, .520, 41); half = curve([-.01, .03, .07, .110, .145, .180, .225, .270, .315, .38, .45, .520], [24, 36, 50, 60, 57, 47, 43, 47, 62, 74, 68, 44])(l); t = np.linspace(0, 1, 17); O = np.repeat((tack.POLL + tack.HX * l[:, None])[None], 17, 0); a = np.radians(t[:, None] * half[None]); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN
    P = f.raysurf(T, O, D, offset=.030, smooth=12, hold=.012, reach=.5); P = P + D * (.018 * np.clip(1 - t * 4, 0, 1)[:, None] ** 1.2 + .022 * np.exp(-((l - .105) / .035) ** 2)[None] * ss(.3, 1, t)[:, None])[..., None]; return Plate('mask_bold', both(P), lambda q: q - np.concatenate([O[:0:-1], O]))


# ---------------------------------------------------------------- how a piece left its place: hardly at all where the plate is held best, further towards its ends
def blown(name, seed, base, far, tilt, push=(0, 0, 0), reach=.085):
    """move() for piece(): base metres out for every piece, up to `far` more where `far` says so, a little askew."""
    def of(k, m, pl):
        r = np.random.default_rng(seed * 991 + k); s = float(far(m[0] / pl.w, m[1] / pl.h)); axis = r.normal(0, 1, 3); turn = spin(axis, tilt * (.35 + s) * r.uniform(.4, 1)); d = np.asarray(push, float) * s ** 1.6; out = base * r.uniform(.6, 1.3) + reach * s ** 1.6 * r.uniform(.55, 1.2); d = d * r.uniform(.7, 1.2)
        return s, lambda c, n: (turn, n * out + d * [np.sign(c[0]) if abs(c[0]) > .02 else 0, 1, 1])
    return of


def body(c, s, kind):
    """On which joints a piece hangs: the horse's own, and with s (0 to 1) the floating one beside it."""
    side = 'L' if c[0] > 0 else 'R'; q = 'l' if c[0] > 0 else 'r'; s = min(.92, .10 + .80 * s)
    if kind == 'chest': w = .40 * float(ss(.06, .34, abs(c[0]))); return {'spine_006': (.70 - w) * (1 - s), 'chest': .30 * (1 - s), f'shoulder_{side}': w * (1 - s), f'float_f{q}': s}
    if kind == 'croup': l = min(.55, float(tack.LEG(c[2])) * 1.9); u = (1 - l) * (1 - s); return {'spine_002': u * .65, f'pelvis_{side}': u * .35, f'thigh_{side}': l, (f'float_r{q}' if abs(c[0]) > .16 else 'float_top'): (1 - l) * s}          # the low ones swing out with the thigh, else it would come through them
    if kind == 'flank': return {'spine_004': .5 * (1 - s), 'spine_005': .5 * (1 - s), f'float_r{q}': s}
    return {'skull': 1}


def shatter(pl, mat, kind, how, leave=None, wings='', part=None, thick=.016, signs=True, seed=0, size=.062):
    signs = signs and (f.LOD[0] > .8 or not pl.name.startswith('wing'))
    """All pieces of a plate: slabs with their silver beads, the lost ones in light, and signs across the cracks."""
    p = Loose(part or pl.name, mat, wings); b = Loose((part or pl.name) + '_bead', mat, wings, sharp=60.); g = Loose((part or pl.name) + '_light', 'AR_Fine', wings, sharp=60.)
    weight = kind if callable(kind) else lambda c, s: body(c, s, kind); moved = {}
    for k, (P, E) in enumerate(pl.C):
        m = cells.middle(P); c = pl.at(m)
        if leave and not leave(c): continue
        s, move = how(k, m, pl); moved[k] = (s, move)
        if k in pl.lost: outline(g, pl, k, move); g.hang(weight(c, s)); continue
        piece(p, pl, k, move, thick=thick, seed=seed); p.hang(weight(c, s)); rail(b, pl, k, move); b.hang(weight(c, s))
    if f.LOD[0] > .4 and signs is not None:          # crumbs in the breaks
        cr = Loose((part or pl.name) + '_crumb', mat, wings, sharp=5.)
        for i, (a, z) in enumerate(pl.cracks):
            m = (a + z) / 2; k = cells.at(pl.C, m)
            if k not in moved: continue
            s, move = moved[k]; c0, n0 = pl.at(cells.middle(pl.C[k][0])), pl.normal(cells.middle(pl.C[k][0])); turn, shift = move(c0, n0); crumbs(cr, a, z, lambda q: pl.at(np.clip(q, 0, [pl.w, pl.h])) + shift, pl.normal, seed * 97 + i, int(np.linalg.norm(z - a) / (.045 if f.LOD[0] > .8 else .11)), wide=max(.006, .6 * cells.gap(pl.name))); cr.hang(weight(pl.at(m), s))
        if not cr.n: f.PARTS.remove(cr)
    for i, (m, d, nr, near) in enumerate(cells.held(pl.name) if signs else []):          # a few signs hold it all
        if not all(k in moved for k in near): continue
        c = pl.at(m); N = pl.normal(m); lift = max((moved[k][1](c, N)[1] @ N) for k in near); shift = sum(moved[k][1](c, N)[1] for k in near) / 2; across = pl.at(m + nr * .01) - pl.at(m - nr * .01)
        sign(g, (3, 9)[(i + seed) % 2], c + shift + N * max(0, lift - shift @ N), across, N, size, r=.0030 * .06 / size, lift=.018); g.hang(weight(c, sum(moved[k][0] for k in near) / 2))
    return p


# ---------------------------------------------------------------- what stands free
def crest(T, wings=''):
    """Cut stones hovering in a row over the crest, tall behind the ears, low before the saddle, with air under every one."""
    ax, tan, up = tack.neck_axis(T); p = Loose('crest', 'AR_Main', wings, sharp=12.); g = Loose('crest_light', 'AR_Fine', wings, sharp=60.); c_ = Loose('crest_clasp', 'AR_Fine', wings, sharp=30.); r = np.random.default_rng(6); spots, tall = (np.linspace(55, 9, 9), [.36, .235, .325, .20, .27, .165, .225, .14, .17]) if BOLD else (np.linspace(67, 9, 10), [.20, .17, .25, .19, .285, .20, .27, .165, .215, .15])          # sleek: laid back like the scales of a spine, one curve from the poll to the saddle
    for j, (i, H) in enumerate(zip(spots, tall)):
        q = min(57, int(round(i))); C, U, A = ax[q] + tan[q] * .0155 * (i - q), up[q], tan[q]; d = T.first(C, U, .6); d = d if math.isfinite(d) else .2; big = j % 2 == 0; O = C + U * (d + (.075 if big else .10) - (0 if BOLD else .030)); e = math.radians(lerp(26, 42, j / 9)); B = unit(U * .93 - A * (.30 + .02 * j)) if BOLD else unit(U * math.sin(e) - A * math.cos(e)); F = unit(A - B * (A @ B)); W = (.058 if big else .036) * (1 if BOLD else .80); O = O + X * r.normal(0, .006); k = min(5, max(0, int((i - 7) / 8))); w = {**tack.CRINET_W[k]}; w = dict(sorted(w.items(), key=lambda x: -x[1])[:3]); w[f'mane_top_0{min(5, max(2, 5 - int((i - 9) / 13)))}'] = .22
        cut = .56 * H if big else 0; line = [(-W, .00), (-W * .35, -.015), (W * .30, -.019), (W, -.004), (W * 1.02, H * .60), (W * .30, H), (-W * .55, H * .80), (-W * 1.05, H * .42)]
        if big:          # snapped across: the upper part stands a finger's breadth over the lower one
            y0, y1 = H * .40, H * .30; low = [line[0], line[1], line[2], line[3], (W * 1.01, y1), (-W * 1.05, y0)]; high = [(-W * 1.05, y0 + .022), (W * 1.01, y1 + .022), (W * 1.02, H * .60 + .022), (W * .30, H + .022), (-W * .55, H * .80 + .022)]
            gem(p, O, F, B, low, .034, f'stone{j}', size=(.14, .42), broken=(0, 1, 2, 4), off=(.01, .01)); gem(p, O + X * r.normal(0, .005), F, spin(X, 0) @ B, high, .034, f'stone{j}', size=(.14, .42), broken=(0,), off=(.01, .02 + H * .33)); [sign(g, (10, 3)[j // 2 % 2], O + B * (y0 + y1 + .022) / 2, B, X * q, .062, r=.0024, lift=.024) for q in (1, -1)]
        else: gem(p, O, F, B, line, .024, f'stone{j}', size=(.10, .30), broken=(0, 1, 2), off=(.01, .01))
        for z in (p, g): z.hang(w)
    f.PARTS.remove(c_)


def horn(T):
    """The horn of the chanfron, snapped into five drums that still stand in line."""
    p = Loose('horn', 'AR_Fine', sharp=20.); d = unit(tack.HN + tack.HX * .10); c = tack.POLL + tack.HX * .105; c = c + d * (T.first(c, d, .5) + .055); s = 0.; r = np.random.default_rng(2)
    if f.LOD[0] < .2: prism(p, c, d, .034, .005, .656, 'horn', tip=True); p.hang({'skull': 1}); return
    L = [.095, .095, .10, .11, .16]; g = [.016, .020, .026, .034, 0]; total = sum(L); a = 0.
    for k, (l, q) in enumerate(zip(L, g)):
        r0, r1 = .034 * (1 - .86 * (a / total)), .034 * (1 - .86 * ((a + l) / total)); e = unit(d + r.normal(0, .035, 3) * (k > 0)); prism(p, c + d * s + X * r.normal(0, .003), e, r0, r1, l, 'horn', turn=k * 24., tip=k == 4)
        if k < 4: b = c + d * (s + .012); A = unit(np.cross(e, X)); w = np.radians(np.arange(0, 360, 60) + k * 24 + 0.); p.tube(b + (A * np.cos(w)[:, None] + np.cross(e, A) * np.sin(w)[:, None]) * r0 * 1.02, .0045, sides=5, island='trim', closed=True)
        s += l + q; a += l
    p.hang({'skull': 1})


def hem(T, wings=''):
    """Cut drops in the air under breast and haunch: the points of the old hem. They swing out before knees and hocks."""
    p = Loose('hem', 'AR_Main', wings, sharp=12.)
    for front, deg, z, L in ((1, (17, 32, 47, 63, 80), (1.385, 1.405, 1.425, 1.445, 1.49), (.15, .19, .165, .20, .15)), (0, (84, 98, 112, 127, 141), (1.325, 1.285, 1.265, 1.275, 1.305), (.15, .20, .17, .20, .15))):
        for side in (1, -1):
            for j, (a, z0, l) in enumerate(zip(deg, z, L)):
                w = math.radians(a); D = np.array([math.sin(w) * side, -math.cos(w), 0]); O = np.array([0, tack.CF if front else .44, max(z0, 1.36)]); d = T.far(O, D, 1.); d = d if math.isfinite(d) else .35; c = O + D * (d + (.085 if front else .115)); c[2] = z0; A = unit(np.cross(Z, D)); B = unit(-Z + D * .10); h = .034; gem(p, c, A, B, [(-h * .7, .004), (h * .8, -.004), (h, l * .42), (.004, l), (-h, l * .36)], .020, 'drop', size=(.08, .22), broken=(0,), off=(.006, .008)); q = 'l' if side > 0 else 'r'
                p.hang({f'skirt_f{q}': .55, 'spine_006': .30, 'chest': .15} if front else {f'skirt_r{q}': .50, 'spine_002': .30, f'pelvis_{"L" if side > 0 else "R"}': .20})
    return p


def splinters():
    """What flew furthest: thin splinters behind and over the croup."""
    p = Loose('splinter', 'AR_Main', sharp=12.); r = np.random.default_rng(12)
    for k in range(13):
        t = k / 12; a = r.uniform(-1, 1); c = np.array([a * lerp(.14, .30, t), lerp(.72, 1.30, t) + r.normal(0, .04), lerp(2.24, 2.44, t) - .16 * abs(a) + r.normal(0, .05)]); B = unit(np.array([a * .5, 1., .45]) + r.normal(0, .25, 3)); A = unit(np.cross(B, r.normal(0, 1, 3))); l = lerp(.20, .08, t) * r.uniform(.8, 1.2); h = l * r.uniform(.16, .26); gem(p, c, A, B, [(-h, 0), (h * .8, -.01), (h, l * .5), (0, l), (-h * .7, l * .6)], .012, 'drop', size=(.08, .22), broken=(0,), off=(.006, .008)); p.hang({'float_top': .8, 'spine_002': .2})


def page(p, c, along, right, size, bend, seed, isl):
    """A loose sheet, bent both ways."""
    a, r = unit(along), unit(right); r = unit(r - a * (r @ a)); n = np.cross(r, a); W, H = size; i, j = np.meshgrid(np.linspace(-.5, .5, R(5, 2) + 1), np.linspace(-.5, .5, R(6, 2) + 1), indexing='ij'); q = np.random.default_rng(seed); b0, b1, tw = bend * q.uniform(.6, 1.3), bend * q.uniform(-.8, .8), q.uniform(-.5, .5)
    P = c + r * (i * W)[..., None] + a * (j * H)[..., None] + n * (b0 * W * (4 * i ** 2 - .5) + b1 * H * np.sin(j * 4.5) * .35 + tw * .10 * i * j)[..., None]; p.grid(P, isl, uv=np.stack([(i + .5) * W, (.5 - j) * H], -1), size=(W, H), fixed=True)


def pages(kind):
    """Loose sheets: they follow the horse from the book in a wide bow round behind the rider. Wide, so that the player, who looks along the horse, sees a bow and not a bundle (out/armour/L2/tools/ways.py draws it)."""
    p = Loose('pages', 'AR_Soft', 'only' if kind == 'pegasus' else True); p.loose = True; r = np.random.default_rng(4)
    way = f.spline([(-.62, -.42, 2.30), (-.84, -.12, 2.50), (-1.00, .26, 2.74), (-.92, .68, 2.90), (-.56, 1.06, 2.86), (-.06, 1.36, 2.76), (.36, 1.64, 2.66), (.44, 1.98, 2.48)], 60) if kind == 'horse' else f.spline([(-.10, .98, 2.56), (-.34, 1.10, 2.76), (-.56, 1.32, 2.86), (-.62, 1.62, 2.78), (-.44, 1.92, 2.60), (-.10, 2.16, 2.42)], 60); n = 10 if kind == 'horse' else 5
    for k in range(n):
        t = ((k + .35) / n) ** 1.15; i = int(t * 59); c = way[i] + r.normal(0, .055, 3); d = unit(unit(way[min(59, i + 2)] - way[max(0, i - 2)]) + r.normal(0, .35, 3)); up = unit(Z + d * .5 + r.normal(0, .65, 3)); s = lerp(1.12, .50, t) * r.uniform(.8, 1.1) * (1 if kind == 'horse' else .85); page(p, c, up, d, (.165 * s, .235 * s), .36, k + 5, f'sheet{k % 4}')
        w = float(ss(.35, .7, t)); p.hang({'float_rr': 1.} if t < .45 else {'float_top': 1 - w * .6, 'tail_002': .6 * w * .5, 'tail_003': .6 * w * .5} if kind == 'horse' else {'float_top': 1.})


def bands(p):
    p.island('trim', 1., .036, band=True, fixed=True); p.island('light', 1., .020, band=True, fixed=True); p.island('rune', 1., .022, band=True, fixed=True)


def build(T, K, S):
    if IDEA == 'B': return orrery(T)
    if IDEA == 'C': return whirl(T)
    under = lambda c: abs(c[0]) > .15 and c[1] > -1.06 and c[2] > 1.735          # where the pegasus's wing grows
    ch = chest(T); how = blown('chest', 3, .006, lambda u, v: .10 + .60 * ss(.28, .5, abs(u - .5)) + .40 * ss(.5, 1, v), 11., reach=.12); shatter(ch, 'AR_Main', 'chest', how, leave=lambda c: not under(c), seed=1, thick=.021, size=.105); shatter(ch, 'AR_Main', 'chest', how, leave=under, wings=True, part='chest_top', seed=1, thick=.021, size=.105)
    cr = croup(T); how = blown('croup', 5, .012, lambda u, v: .08 + .92 * ss(.40, 1, v) * (1 - .35 * abs(2 * u - 1)) + .34 * ss(.34, .46, abs(u - .5)), 17., push=(0, .11, .03), reach=.13); shatter(cr, 'AR_Main', 'croup', how, seed=2, thick=.024, size=.125)
    drawn = [ch, cr]
    for side in (1, -1):
        n = neck(T, side); drawn.append(n); shatter(n, 'AR_Main', lambda c, s: neck_w(T, c), blown('neck', 7 + side, .004, lambda u, v: .05 + .20 * v, 5.), seed=3 + side, thick=.014, size=.085); g = flank(T, side); drawn.append(g); shatter(g, 'AR_Main', 'flank', blown('flank', 9 + side, .006, lambda u, v: .12 + .3 * v, 6.), seed=5 + side, thick=.018, size=.095)
    mk = mask_bold(T) if BOLD else mask(T); drawn.append(mk); shatter(mk, 'AR_Fine', 'skull', blown('mask', 13, .003, lambda u, v: .02 + .30 * ss(.25, .5, abs(u - .5)) * ss(.45, .1, v), 6.) if BOLD else blown('mask', 13, .001, lambda u, v: .02 + .10 * ss(.2, .5, abs(u - .5)), 3.5), seed=8, thick=.012, size=.070 if BOLD else .050); horn(T) if BOLD else blades(T); crest(T); hem(T); splinters()
    ax = unit([0, -.676, .737]); ring('ring_neck', place('turn_neck') + ax * .16, ax, .484, .554, 'turn_neck', 'tile_neck'); ring('ring_croup', [0, .085, 1.62], [0, -1, 0], .756, .842, 'turn_croup', 'tile_croup', wings=True)
    next(q for q in f.PARTS if q.mat == 'AR_Fine').island('page_r', .235, .345, fixed=True, drawing=drawing(drawn))
    c = place('page'); lean = math.radians(16); right = np.array([-math.cos(lean), 0, -math.sin(lean)]); book('book', c, [0, -1, 0], right, True, {'spine_006': .6, 'float_fr': .4}, 1, leaf_w={'page': 1})
    book('book_peg', np.array([0, .66, 2.47]), [0, -.50, .86], [-1, 0, 0], 'only', {'float_top': 1}, 1, stands=1.)          # behind the rider, open towards whoever follows
    pages('horse'); pages('pegasus'); bands(f.PARTS[0]); bands(next(q for q in f.PARTS if q.mat == 'AR_Fine'))


HORSE = """-2.12,-2.15 -2.04,-2.24 -1.79,-2.50 -1.73,-2.62 -1.67,-2.71 -1.62,-2.69 -1.60,-2.62 -1.39,-2.58 -1.10,-2.44 -0.94,-2.29 -0.76,-2.14 -0.56,-2.05 -0.34,-2.03 -0.07,-2.04 0.02,-2.12 0.11,-2.29 0.18,-2.29 0.16,-2.08 0.38,-2.08 0.73,-2.06 0.99,-2.03 1.12,-1.96 1.19,-1.76 1.25,-1.44 1.25,-0.89 1.21,-0.57 1.28,-0.34 1.31,-0.12 1.12,0.01 0.89,0.01 0.79,-0.01 0.83,-0.18 0.91,-0.27 0.96,-0.50 0.94,-0.68 0.81,-0.86 0.70,-0.92 0.50,-1.13 0.37,-1.35 0.13,-1.27 -0.11,-1.16 -0.29,-1.14 -0.62,-1.18 -0.67,-0.90 -0.70,-0.62 -0.70,-0.40 -0.63,-0.27 -0.64,-0.11 -0.79,-0.02 -1.06,0.00 -1.03,-0.16 -0.97,-0.21 -0.94,-0.46 -0.91,-0.81 -0.94,-1.01 -0.94,-1.20 -1.09,-1.24 -1.19,-1.37 -1.23,-1.50 -1.21,-1.66 -1.29,-1.85 -1.35,-1.93 -1.52,-2.17 -1.66,-2.12 -1.83,-2.10 -1.95,-2.02 -2.06,-2.03 -2.11,-2.10"""          # the horse from its left as one line (y, -z), for the drawing in the book


def drawing(plates):
    """What the open page shows: this very barding from its left, every piece in its place; what is lost is dotted by the painter."""
    H = [[float(z) for z in q.split(',')] for q in HORSE.split()]; pieces, lost = [], []
    for pl in plates:
        for k, (P, E) in enumerate(pl.C):
            m = pl.at(cells.middle(P))
            if pl.normal(cells.middle(P))[0] < .12 or m[0] < 0: continue
            q = pl.at(cells.inset(P, E, .006)); (lost if k in pl.lost or k == pl.china else pieces).append([[round(float(a[1]), 3), round(float(-a[2]), 3)] for a in q])
    A = np.array(H); return dict(horse=H, pieces=pieces, lost=lost, box=[float(x) for x in (*A.min(0), *A.max(0))])


def neck_w(T, c):
    ax, _, _ = tack.neck_axis(T); i = int(((ax - c) ** 2 * [0, 1, 1]).sum(1).argmin()); return tack.CRINET_W[min(5, max(0, int((i - 7) / 8)))]


def build_wings(T, K, S, W):
    """The left wing: every bone's plate broken on its own, stones that open like a fan along the big feathers, and half a ring of tiles round elbow and wrist."""
    for name, u0, u1, a0, a1, joint, seed in (('wing_upper', .27, W.ELBOW - .09, -.26, .34, 'arm', 21), ('wing_fore', W.ELBOW + .09, W.WRIST - .10, -.26, .44, 'forearm', 22), ('wing_hand', W.WRIST + .09, W.END - .02, -.24, .38, 'hand', 23)):
        s = W.surf(u0, u1, a0, a1, off=.034); pl = Plate(name, s.P, s.normals()); w = {f'wing_{joint}_L': 1}; n = len(f.PARTS)
        if f.LOD[0] < .2: q = Loose(name, 'AR_Fine'); q.mirror = True; i, j = np.meshgrid(np.linspace(0, 1, 4), np.linspace(0, 1, 3), indexing='ij'); G = s.at(i, j); q.grid(G, name, flip=q._flip(G, s.normal(i, j)), uv=np.stack([i * pl.w, j * pl.h], -1), size=(pl.w, pl.h), fixed=True); q.hang(w); continue          # from far away one sheet a bone: the cracks are still in the picture
        shatter(pl, 'AR_Fine', lambda c, s, w=w: w, blown(name, seed, .003, lambda u, v: .02 + .22 * v, 5.), seed=seed, thick=.013, size=.085)
        for x in f.PARTS[n:]: x.mirror = True
    p = Loose('wing_fan', 'AR_Main', sharp=12.); p.mirror = True
    for k in range(4, 11):          # one long stone over each big feather: folded they lie together, spread they open like a hand
        q = W.feather(k); L = q['length'] * lerp(.30, .44, (k - 4) / 6); O = q['root'] + q['along'] * q['length'] * .07 + q['up'] * .034; A = q['forward']; h = .021 + .0015 * (k - 4); gem(p, O, A, q['along'], [(-h * .6, 0), (h * .7, .012), (h, L * .55), (.004, L), (-h * .9, L * .72)], .014, 'blade', size=(.08, .62), broken=(0,), off=(.006, .006)); p.hang({f'wing_primary{k:02d}_L': 1})
    p = Loose('wing_drops', 'AR_Main', sharp=12.); p.mirror = True; us = np.linspace(W.ELBOW + .16, W.WRIST - .16, 7)
    for j, u in enumerate(us):          # behind the forearm's plate a row of drops, on the side one sees when the wing is folded
        (c, n), (c2, _), (c3, _) = W.skin_at(u, .50), W.skin_at(u, .62), W.skin_at(u + .02, .50); B = unit(c2 - c); A = unit(c3 - c); l = .20 + .045 * math.sin(math.pi * j / 6); s = W.surf(u - .01, u + .01, .49, .53, off=.040, n=(3, 3), smooth=1); O = s.at(.5, .5); h = .030; gem(p, O, A, B, [(-h * .7, 0), (h * .7, 0), (h, l * .45), (.0, l), (-h, l * .40)], .016, 'drop', size=(.08, .22), broken=(0,), off=(.006, .008)); p.hang({'wing_forearm_L': 1})
    for joint, u, seed in (('elbow', W.ELBOW, 1), ('wrist', W.WRIST, 2)):
        p = Loose('wing_ring_' + joint, 'AR_Fine', sharp=28.); p.mirror = True; a = np.linspace(-.34, .50, 7)
        for k in range(6):          # tiles like the big rings', bent round the joint, with a gap between each
            s = W.surf(u - .036, u + .036, a[k] + .012, a[k + 1] - .012, off=.062, n=(5, 7), smooth=1); m = 3 if f.LOD[0] > .4 else 2; g = np.meshgrid(np.linspace(0, 1, m), np.linspace(0, 1, m), indexing='ij'); G = s.at(*g); N = s.normal(*g); w, h = .272, .058; t = np.stack(np.meshgrid(np.linspace(0, h, m), np.linspace(.03, .03 + .10, m), indexing='ij'), -1)[..., ::-1]
            for z in (1, -1) if f.LOD[0] > .4 else (1,): p.grid(G + N * .005 * z, 'tile_neck', flip=p._flip(G, N * z), uv=t, size=(w, h), fixed=True)
            for i in (0, -1) if f.LOD[0] > .4 else (): p.tube(G[i], .0065, sides=5, island='trim', up=N[i])
        p.hang({f'wing_{joint}_L': 1})


# ---------------------------------------------------------------- the two outlines that lost
def orrery(T):
    """B: hardly any armour, the horse as the middle of a great instrument: rings within rings and a few stones on their way round."""
    ax = unit([0, -.676, .737]); ring('ring_neck', place('turn_neck') + ax * .16, ax, .49, .56, 'turn_neck', 'tile_neck'); ring('ring_neck2', place('turn_neck') + ax * .10, unit([.30, -.60, .74]), .66, .70, 'turn_neck', 'tile_neck'); ring('ring_croup', [0, .085, 1.62], [0, -1, 0], .762, .828, 'turn_croup', 'tile_croup'); ring('ring_croup2', [0, .085, 1.62], unit([.35, -.9, .25]), .90, .95, 'turn_croup', 'tile_croup'); ring('ring_head', [0, -1.36, 2.42], [0, -.92, .39], .40, .44, 'turn_head', 'tile_neck'); p = Loose('stones', 'AR_Main', sharp=12.); r = np.random.default_rng(3)
    for k in range(14):
        a = k * 2 * math.pi / 14; c = np.array([.95 * math.sin(a), .1 - 1.45 * math.cos(a), 1.75 + .35 * math.sin(2 * a)]); B = unit(r.normal(0, 1, 3) + Z); A = unit(np.cross(B, r.normal(0, 1, 3))); l = r.uniform(.14, .26); h = l * .3; gem(p, c, A, B, [(-h, 0), (h, 0), (h, l * .6), (0, l), (-h, l * .5)], .04, 'drop', size=(.08, .22), off=(.006, .008)); p.hang({'spine_005': 1})
    bands(next(q for q in f.PARTS if q.mat == 'AR_Fine'))


def whirl(T):
    """C: no plates at all, everything in one whirl: splinters and sheets that rise round the horse from the hooves to over the rider."""
    p = Loose('whirl', 'AR_Main', sharp=12.); r = np.random.default_rng(3); n = 74
    for k in range(n):
        t = k / n; a = t * 2.35 * 2 * math.pi; c = np.array([lerp(.62, .80, t) * math.sin(a), -.15 - lerp(1.35, 1.15, t) * math.cos(a), lerp(.55, 2.75, t) + r.normal(0, .04)]); d = unit([math.cos(a) * .7, 1.2 * math.sin(a), .28]); A = unit(np.cross(d, r.normal(0, 1, 3))); l = r.uniform(.12, .30); h = l * r.uniform(.2, .32); gem(p, c, A, d, [(-h, 0), (h, 0), (h, l * .6), (0, l), (-h, l * .5)], .02, 'drop', size=(.08, .22), off=(.006, .008)); p.hang({'spine_005': 1})
    q = Loose('w_light', 'AR_Fine'); bands(q); thread(q, np.array([[0, -1, 1.], [0, -.9, 1.1]])); q.hang({'spine_005': 1})
