"""The copper armour's pictures: python3 armours/t2_paint.py <atlas.json> <bake dir> <out dir>. Copper beaten by hand, green in every groove, rubbed bright where it touches; a red flag that has seen all of it."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *

CU, SHADE, RUB, OX, GREEN, PALE = [srgb(c) for c in ('#bd7553', '#8a4f38', '#dc9471', '#4a261c', '#3f7f6d', '#86b7a2')]
IRON, STEEL, HIDE, SKIN, WOOD, ROPE, BONE = [srgb(c) for c in ('#716d66', '#7d7c79', '#2c1710', '#4e392b', '#6d5138', '#8d7650', '#b9a784')]
RED, DEEP, SUN, OCHRE, OLIVE, SOOT = [srgb(c) for c in ('#96201a', '#4d0f10', '#b5402c', '#c79a4a', '#474d1c', '#120c0a')]


class Sheet:
    """One picture with everything in metres: where a texel is on its piece, and how far from the rim."""

    def __init__(self, A, ao):
        self.A, self.N, self.D = A, A['px'], A['density']; sh = (self.N, self.N); self.ao = ao; self.base = np.full(sh + (3,), .1, 'f4'); self.rough = np.full(sh, .8, 'f4'); self.metal = np.zeros(sh, 'f4'); self.H = np.zeros(sh, 'f4'); self.alpha = np.ones(sh, 'f4')
        self.n = [fractal(sh, 260, 1, 5), fractal(sh, 60, 2, 4), noise(sh, 7, 3), noise(sh, 2.4, 4)]

    def pieces(self):
        for name, r in self.A['rect'].items():
            x, y, w, h = r[:4]; W, H, o = self.A['size'][name]; p = 6; s = (slice(max(0, y - p), min(self.N, y + h + p)), slice(max(0, x - p), min(self.N, x + w + p))) if not o.get('band') else (slice(max(0, y - p), min(self.N, y + h + p)), slice(0, self.N))
            b, a = np.mgrid[s].astype('f4'); a, b = (a + .5 - (0 if o.get('band') else x)) / self.D, (b + .5 - y) / self.D; yield name, s, *((b, a) if len(r) == 5 else (a, b)), W, H, o


def smudge(S, s, k):
    return [n[s] for n in S.n][k]


def copper(S, s, cav, edge, dents=1., green=0., age=0., ox=.55):
    """cav: 0 to 1, how deep in a groove; edge: 0 to 1, how much it is rubbed. dents: how plain the hammer shows."""
    n0, n1, n2, n3 = [n[s] for n in S.n]; a = S.ao[s]; f1, f2, v = [q[s] for q in S.cell]; bowl = np.clip(1 - (f1 / .62) ** 2, 0, 1); ridge = ss(.10, .0, f2 - f1); S.H[s] += dents * (-.00085 * bowl * (.4 + .9 * v) + .00012 * n1) + .00003 * n3
    deep = np.clip(cav + 1.05 * (1 - a) ** 1.2, 0, 1.4); tone = np.clip(.42 + .20 * n1 + .16 * n0 + .22 * (v - .5) - .55 * deep + age, 0, 1); c = lerp(SHADE, CU, ss(0, .55, tone)[..., None]); c = lerp(c, OX, (ss(.55, 1.9, n0 - .6 * n1 + .8 * deep + age) * ox)[..., None]); c = lerp(c, RUB, (np.clip(edge * .8 + .30 * ridge * dents * ss(-.3, 1., n1), 0, 1) * (1 - .8 * np.clip(deep, 0, 1)))[..., None])
    g = ss(.42, .80, deep * .95 + .17 * n1 + .12 * n0 + .07 * n2 + green) * (1 - .85 * edge); c = lerp(c, lerp(GREEN, PALE, ss(-.6, 1.6, n2 + .8 * n1)[..., None]), (g * .92)[..., None]); c = c * (1 - .55 * ss(.75, 1.25, deep))[..., None]
    S.H[s] += g * (.00022 + .00010 * n2); S.base[s] = c * (.55 + .45 * a)[..., None]; S.rough[s] = np.clip(.44 + .07 * n1 + .05 * n2 - .10 * edge + .42 * g, .25, .95); S.metal[s] = np.clip(1 - .88 * g, 0, 1)


def plain(S, s, col, rough, metal=0., var=.12, dirt=.5):
    n0, n1, n2, n3 = [n[s] for n in S.n]; a = S.ao[s]; S.base[s] = np.asarray(col, 'f4') * np.clip(1 + var * n1 + var * .6 * n2 + var * .4 * n0, .3, 1.8)[..., None] * (1 - dirt * (1 - a) ** 1.0)[..., None]; S.rough[s] = np.clip(rough + .05 * n1, .1, 1); S.metal[s] = metal; S.H[s] += .00006 * n2


def over(S, s, m, col, rough=None, metal=0.):
    m = np.clip(m, 0, 1); S.base[s] = lerp(S.base[s], np.asarray(col, 'f4'), m[..., None]); S.metal[s] = lerp(S.metal[s], metal, m)
    if rough is not None:
        S.rough[s] = lerp(S.rough[s], rough, m)


def swirl(x, y, r, turns, w):
    """1 on a spiral line of `turns` windings inside radius r."""
    d = np.hypot(x, y); a = (np.arctan2(y, x) / (2 * np.pi)) % 1; k = d / r * turns - a; q = np.abs(k - np.round(k)) * r / turns; return ss(w * .6, w * .4, q) * ss(r * 1.02, r * .98, d)


def stud(S, s, d, r, col=STEEL):
    """A painted rivet: d the distance to its middle."""
    m = ss(r, r * .88, d); S.H[s] += .0016 * np.sqrt(np.clip(1 - (d / r) ** 2, 0, 1)); over(S, s, m, col * 1.0, .42, 1.); over(S, s, ss(r * 1.7, r * 1.02, d) * (1 - m) * .8, GREEN * .5, .9, .1)


def main_sheet(A, bake, out):
    N = A['px']; S = Sheet(A, up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), N).copy()); S.cell = cells((N, N), .021 * A['density'], 5, .95); k2 = 2 * np.pi
    for name, s, U, V, W, H, o in S.pieces():
        k = o.get('kind') or name; e = np.minimum(np.minimum(U, W - U), np.minimum(V, H - V)) if not o.get('band') else np.minimum(V, H - V); n0, n1, n2, n3 = [q[s] for q in S.n]
        if o.get('band') or name == 'rivet':
            S.ao[s] = 1.
        if k == 'horn':
            S.ao[s] = np.maximum(S.ao[s], .85 * ss(.86, .92, U / W) * (name == 'horn'))
            t = (U / W * o['sleeves']) % 1; copper(S, s, np.clip(.95 * ss(.74, .97, t) + .25 * ss(.30, .0, np.abs(t - .045)), 0, 1), .75 * ss(.035, .0, np.abs(t - .012)), 1., -.02 + (.62 * ss(.10, .75, U / W + .08 * n1) if name == 'horn_end' else 0), .06, .28); j = np.floor(U / W * o['sleeves']); q = (V / H * 7 + .5 * (j % 2)) % 1 - .5; stud(S, s, np.hypot(q * H / 7, (t - .17) * W / o['sleeves']), .0065); S.H[s] += .0012 * ss(.06, .02, t)
        elif k == 'shield':
            x, y = U - W / 2, V - W / 2; d = np.hypot(x, y); rim = .374; ring = np.maximum.reduce([line(d - r, .004, .0015) for r in (.160, .172, .300, .345)]); sw = swirl(x, y, .150, 3, .010) * ss(.030, .040, d) * 0; copper(S, s, .8 * ring + .5 * ss(.02, .0, np.abs(d - .137)), .8 * ss(.010, .0, np.abs(d - .372)) + .5 * ss(.05, .0, d), 1.25, -.02); S.H[s] -= .0009 * ring
            a = np.arctan2(y, x); b = (d - .178) / .117; arm = ((a / k2 * 3 - b * .62) % 1); m = ss(.0, .03, arm) * ss(.54, .51, arm) * ss(.0, .02, b) * ss(1, .98, b); chip = ss(-.25, .15, n1 + .55 * n2 + .5 * n0 + .5); over(S, s, m * chip * .96, RED * np.clip(1 + .18 * n1, .5, 1.4)[..., None] * (.4 + .6 * S.ao[s])[..., None], .62); S.H[s] += .00025 * m * chip
            u, v = x * np.cos(.56) + y * np.sin(.56), -x * np.sin(.56) + y * np.cos(.56); z = v - .006 * np.sin(u * 60) - .004 * n1; cr = ss(.0040, .0015, np.abs(z)) * ss(.17, .19, u) * (u > 0); over(S, s, cr, SOOT, .9); S.H[s] -= .002 * cr; q = ((u - .19) / .030); st = ss(.0032, .0020, np.abs((q % 1 - .5) * .030 + .2 * v)) * ss(.022, .020, np.abs(v)) * ss(.19, .20, u) * ss(.345, .335, u); over(S, s, st, STEEL, .45, 1.); S.H[s] += .0016 * st
        elif k == 'bell':
            z = V; ring = np.maximum.reduce([line(z - q, .0035, .0014) for q in (.040, .048, .150, .158, .232)]); fr = ((U / W * 15) % 1 - .5) * W / 15; sp = np.maximum(swirl(fr, z - .178, .016, 2, .0035), 0); cx = 4.712 * W / k2; hb = [horn(U, -V, cx, -.103, .088)[i] for i in range(3)]; badge = np.clip(hb[0] + hb[1] + hb[2], 0, 1); cut = np.clip(np.maximum(ring, sp) + .9 * badge, 0, 1)
            copper(S, s, .85 * cut + .25 * ss(.05, .0, z) * (z > .012), .8 * ss(.012, .0, np.abs(z - .008)) + .25 * ss(.02, .0, np.abs(z - .053)), 1.15, .03, -.05); S.H[s] -= .0010 * cut; u = U - (cx + .115) - .010 * np.sin(z * 55) - .004 * n1; cr = ss(.0030, .0010, np.abs(u) - .0015 * ss(.12, 0, z)) * ss(.150, .140, z); over(S, s, cr, SOOT, .9); S.H[s] -= .002 * cr; q = (z - .03) / .030; st = ss(.0032, .002, np.abs((q % 1 - .5) * .030)) * ss(.020, .018, np.abs(u)) * ss(.02, .03, z) * ss(.128, .120, z); over(S, s, st, STEEL, .4, 1.); S.H[s] += .0016 * st
        elif k == 'copper' and name == 'face':
            t, h = U / W, V / H; tl = ((U - .60 * W) / .0115); tally = ss(.0016, .0008, np.abs((tl % 1 - .5) * .0115 + .10 * (V - .055))) * (np.floor(tl) % 6 < 5) * ss(.017, .015, np.abs(V - .052)) * (tl > 0) * (tl < 11); bar = ss(.0016, .0008, np.abs(V - .052 - .42 * (((tl / 6) % 1 - .42) * 6 * .0115))) * ((tl % 6) < 5) * (tl > 0) * (tl < 11); tally = np.maximum(tally, bar)
            x, y = U - .29 * W, V - .60 * H; wh = swirl(x, y, .040, 2.4, .0070); fold = np.maximum.reduce([line(U - q * W - .30 * (V - .02) - .010 * np.sin(V * 60), .0045, .002) for q in (.47, .515, .56)]) * ss(.012, .020, V) * ss(.95, .80, h); cut = np.maximum(wh, fold); lip = np.maximum(swirl(x, y, .040, 2.4, .0190) - wh, 0)
            copper(S, s, .45 * ss(.020, .004, V) + .35 * ss(.012, .003, e) + .8 * tally + .95 * cut, .55 * ss(.010, .0, np.abs(V - .036)) + .25 * ss(-.2, 1.4, n1) * ss(.10, .02, V) + .45 * lip, 1.1, 0., .05, .25); S.H[s] -= .0007 * tally + .0016 * cut
        elif k == 'copper':
            copper(S, s, .3 * ss(.010, .001, e), .35 * ss(.004, .0, e), .7)
        elif k == 'wire':
            v = V / H * 2 - 1; copper(S, s, .92 * ss(.62, .98, np.abs(v)), .75 * ss(.34, .0, np.abs(v + .05)) * ss(-1.1, .7, n1), .25, .02, -.02); S.H[s] += .00025 * noise(S.base.shape[:2], 5, 9, (7, 1))[s]
        elif k in ('bead', 'keel', 'bead_end'):
            copper(S, s, .8 * ss(.006, .001, e), .5 * ss(.3, .0, np.abs(V / H - .5)), .5)
        elif k in ('iron',):
            plain(S, s, IRON, .55, 1., .25); over(S, s, ss(.7, 1.8, n1 + .6 * n0) * .7, srgb('#5a3320'), .85, .2); S.H[s] += -.0008 * np.clip(1 - (S.cell[0][s] / .6) ** 2, 0, 1)
        elif k in ('rivet', 'steelrod', 'clapper'):
            plain(S, s, STEEL if k != 'clapper' else IRON, .42, 1., .15)
        elif k in ('leather', 'belt'):
            c = cells((N, N), .006 * S.D, 21); plain(S, s, HIDE if k == 'leather' else SKIN * .75, .66, 0, .16, .8); S.H[s] += -.00035 * ss(.30, .0, (c[1] - c[0])[s]); S.base[s] = lerp(S.base[s], GREEN * .24, (.70 * ss(-.4, 1.3, n1 + .5 * n0 + .5 * n2 + .5) if k == 'leather' else 0 * U)[..., None]); st = np.maximum(line(e - .009, .0022, .001) * ((U / .011) % 1 < .62), 0) if k == 'belt' else 0; over(S, s, st * .9 if k == 'belt' else 0 * U, BONE * .8, .8); S.H[s] += .0006 * st
        elif k in ('rope', 'cord'):
            tw = np.abs(np.sin((U / .017 + V / H * 1.0) * np.pi)) ** .6; plain(S, s, ROPE if k == 'rope' else SKIN * .6, .9); S.base[s] *= (.45 + .6 * tw)[..., None]; S.H[s] += .0012 * tw
        elif k == 'wood':
            gr = noise((N, N), 9, 31, (1, .08) if o.get('band') else (1, .1))[s]; plain(S, s, WOOD, .8); S.base[s] *= (1 + .18 * gr)[..., None]; S.H[s] += .0002 * gr
        elif k == 'fletch':
            plain(S, s, srgb('#b8ae98'), .85); over(S, s, ss(.5, .55, (U * 28) % 1) * .6, srgb('#5a4632'))
        elif k in ('dark',):
            plain(S, s, OX * .6, .8, .5)
        else:                                               # rims and what is left
            copper(S, s, .2 + 0 * U, .4 + 0 * U, .3)
    save_rgb(S.base, f'{out}/armour/t2_main.png'); save_orm(np.clip(S.ao, .15, 1), S.rough, S.metal, f'{out}/armour/t2_main_orm.png', 1024); normal_png(S.H, S.D, f'{out}/armour/t2_main_n.png')


def soft_sheet(A, bake, out):
    N = A['px']; S = Sheet(A, up2(np.load(f'{bake}/soft_ao.npy').astype('f4'), N).copy()); yy, xx = np.mgrid[0:N, 0:N].astype('f4'); weave = (np.abs((xx / 5.) % 1 - .5) + np.abs((yy / 5.) % 1 - .5)); thr = noise((N, N), 4, 8, (1, 9)), noise((N, N), 4, 9, (9, 1)); big = noise((N, N), 90, 12)
    one = lambda t, seed, f: sum(a * np.interp((t * f * 2 ** i + seed * 7.3) % 64, np.arange(65), np.random.default_rng(seed + i).uniform(-1, 1, 65)) for i, a in enumerate((1, .5, .28)))
    for name, s, U, V, W, H, o in S.pieces():
        n0, n1, n2, n3 = [q[s] for q in S.n]; k = o.get('kind'); a = S.ao[s]; fade = ss(-1.2, 1.6, n0 + .5 * big[s]); col = lerp(DEEP, RED, ss(-1.6, .4, n1 + .8 * n0 + 1.0)[..., None]); col = lerp(col, SUN, (.45 * fade)[..., None]); S.H[s] += .00022 * weave[s] + .00010 * (thr[0][s] + thr[1][s]) + .0009 * noise((N, N), 34, 14, (1, 1))[s]; al = np.ones_like(U)
        if k == 'flag':
            end = np.minimum(W - U - (.015 + .10 * np.clip(one(V, 3, 9), 0, 1.6) + .035 * np.abs(one(V, 5, 40))), U - (.015 + .05 * np.clip(one(V, 8, 11), 0, 2) + .02 * np.abs(one(V, 6, 40)))); side = np.minimum(H - V - (.008 + .030 * np.clip(one(U, 11, 5), 0, 2) + .010 * np.abs(one(U, 12, 40))), V - .002); al = np.minimum(end, side)
            for v0, dep, wd in ((.17, .46, .020), (.41, .34, .016), (.60, .55, .024), (.33, .20, .010)):               # long tears up from the left hem
                al = np.minimum(al, np.abs(V - v0 * H - .02 * np.sin(U * 14)) - wd * ss(W - dep, W, U) + .01 * (U < W - dep + .02))
            for u0, v0, r in ((.78, .30, .022), (.70, .66, .014), (.90, .12, .012), (.22, .45, .016)):
                al = np.minimum(al, np.hypot(U - u0 * W, V - v0 * H) - r * (1 + .3 * n2))
            edge = al; al = ss(-.001, .001, al + .0016 * n3); band = np.maximum(line(V - .055, .016, .002), line(V - H + .075, .016, .002)); b2 = np.maximum(line(V - .078, .005, .0015), line(V - H + .098, .005, .0015)); mid = o['mid'] * W; hb = horn(U, V, mid, H * .50, .50); hl = horn(V, U, H * .47, W - .52, .40); em = np.clip(hb[0] + hb[1] + hb[2] + hl[0] + hl[1] + hl[2], 0, 1); paint = np.clip(np.maximum.reduce([band, b2, em]), 0, 1) * ss(-1.15, .1, n1 + .6 * n2 + .5 * n0 + 1.15); col = lerp(col, OCHRE * np.clip(1 + .2 * n1, .5, 1.5)[..., None], (paint * .92)[..., None])
            col = lerp(col, col * .45, (np.clip(hb[1] + hl[1], 0, 1) * .8)[..., None]); q = np.maximum(np.abs(U - .625 * W - .1 * (V - .8 * H)) / .085, np.abs(V - .74 * H) / .070); patch = ss(1.02, .99, q); col = lerp(col, OLIVE * np.clip(1 + .2 * n1, .5, 1.5)[..., None], patch[..., None]); rim = np.abs(q - .90) * .075; st = ss(.004, .0025, rim) * (((U + V) / .020) % 1 < .55); col = lerp(col, BONE, st[..., None]); S.H[s] += .0008 * patch + .0012 * st; S.H[s] += .0004 * paint
        elif k == 'pennon':
            t = U / W; fork = np.abs(V / H - .52); edge = np.minimum(np.minimum(W - U - .03 - .10 * np.clip(one(V, 33, 14), 0, 1.6) - .03 * np.abs(one(V, 34, 60)), (fork * H - .30 * H * ss(.55, 1., t)) + .02 * (t < .55)), np.minimum(V, H - V) - .008 - .035 * np.clip(one(U, 35, 6), 0, 2) * ss(.15, .6, t) - .005 * np.abs(one(U, 36, 60)) - .0 * t)
            for u0, v0, r in ((.30, .70, .016), (.47, .22, .026), (.62, .80, .012)):
                edge = np.minimum(edge, np.hypot(U - u0 * W, V - v0 * H) - r * (1 + .3 * n2))
            al = ss(-.001, .001, edge + .0016 * n3); hb = horn(U, V, .24 * W, .50 * H, .40, True); band = np.maximum(line(V - .055, .014, .002), line(V - H + .055, .014, .002)); paint = np.clip(np.maximum(hb[0] + hb[1] + hb[2], band), 0, 1) * ss(-1.15, .1, n1 + .6 * n2 + .5 * n0 + 1.1); col = lerp(col, OCHRE * np.clip(1 + .2 * n1, .5, 1.5)[..., None], (paint * .92)[..., None]); col = lerp(col, col * .45, (np.clip(hb[1], 0, 1) * .8)[..., None])
        elif k == 'end':
            t = U / W; m = np.minimum(V, H - V); cut = one(V, 21, 22); edge = np.minimum(W - U - (.04 + .20 * np.clip(cut, 0, 1.6) + .03 * np.abs(one(V, 23, 60))), m - .006 - .020 * np.clip(one(U, 24, 9), 0, 2) * ss(.1, .5, t) - .004 * np.abs(one(U, 25, 60)))
            for v0, dep, wd in ((.36, .42, .012), (.68, .62, .016)):
                edge = np.minimum(edge, np.abs(V - v0 * H - .010 * np.sin(U * 18)) - wd * ss(W * (1 - dep), W, U) + .01 * (U < W * (1 - dep) + .02))
            al = ss(-.001, .001, edge + .0016 * n3)
        else:
            edge = np.full_like(U, 1.); fold = np.sin(V / H * 2 * np.pi * 4 + 2 * np.sin(U * 13) + n1 * .5); S.H[s] += .0022 * fold; col = col * (1 + .22 * fold)[..., None]
        col = lerp(col, col * .28, (ss(.030, .0, edge + .006 * n1) * .75)[..., None]); mud = ss(.4, 2.2, n0 + .7 * n1 + (1.1 * ss(.55, 1, U / W) if k in ('flag', 'end') else .3 if k == 'pennon' else 0)); col = lerp(col, srgb('#4a3524'), (mud * .45)[..., None]); col = col * np.clip(.86 + .16 * weave[s] + .06 * n3 + .05 * thr[0][s], .3, 1.4)[..., None] * (.40 + .60 * a)[..., None]
        S.base[s] = col; S.rough[s] = np.clip(.88 + .03 * n1, 0, 1); S.alpha[s] = al
    im = np.concatenate([to_srgb(S.base), S.alpha[..., None]], -1); write(Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype('u1')), f'{out}/armour/t2_soft.png'); save_orm(np.clip(S.ao, .15, 1), S.rough, S.metal, f'{out}/armour/t2_soft_orm.png', 512); normal_png(S.H, S.D, f'{out}/armour/t2_soft_n.png', size=512)


def coarse(path, step, mid=0):
    """Colours in steps, the finished files only: little more than half the megabytes, and no difference to be seen."""
    A = np.asarray(Image.open(path)).astype(int) - mid; s = np.asarray(step); Image.fromarray(np.clip((A + s // 2) // s * s + mid, 0, 255).astype('u1')).save(path, optimize=True)


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); main_sheet(A['armour'], bake, out); soft_sheet(A['soft'], bake, out); done()
    for name, step, mid in (('main', 4, 0), ('main_orm', 4, 0), ('main_n', (5, 5, 10), 128), ('soft', 4, 0), ('soft_orm', 4, 0), ('soft_n', (5, 5, 10), 128)) if FINAL else ():
        coarse(f'{out}/armour/t2_{name}.png', step, mid)


if __name__ == '__main__':
    main(*sys.argv[1:4])
