"""Tier 1's pictures: python3 armours/t1_paint.py <atlas.json> <bake dir> <out dir>. Rawhide, quilting, ivory, rope, scrap iron, and tufts of fur drawn hair by hair."""
import json
import os
import sys

sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')]
import numpy as np
from PIL import Image, ImageDraw

from armours import t1_plan as plan
from paintlib import *

G = lambda x, c, w: np.exp(-.5 * ((x - c) / w) ** 2)
C = {k: srgb(v) for k, v in dict(skin='#33251b', hair='#6d5740', raw='#93593a', raw2='#5d3725', scar='#c39a78', quilt='#3b3936', seam='#151515', stuff='#a99c88', bone='#cdbb95', bone2='#6d5233', ivory='#dccba4', ivory2='#7d5c34', tip='#f3ead4', claw='#241c17', claw2='#8b7558', rope='#9c8765', rope2='#4c3b28', cord='#d8c7a4', wood='#7a5c3e', wood2='#3f2c1d', iron='#77736e', bright='#b5b2ab', rust='#6b3f24', dirt='#241a11', muzzle='#3a2f29', nose='#231b18', ochre='#7a3a24', ochre2='#3f1c12', dark='#785844', dark2='#432d20', pale='#c0ab8c', pale2='#8d7657', spot='#33261d', burn='#1c0f0a', gum='#7a3f36', gum2='#3a1c18').items()}
mixc = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]


class Maps:
    def __init__(self, A, bake):
        self.A, self.N, self.D = A, A['px'], A['density']; n = (self.N, self.N); self.ao = up2(np.load(f'{bake}/armour_ao.npy').astype('f4'), self.N); self.pos = up2(np.load(f'{bake}/armour_pos.npy').astype('f4'), self.N)
        self.base, self.rough, self.metal, self.H = np.full(n + (3,), .05, 'f4'), np.full(n, .8, 'f4'), np.zeros(n, 'f4'), np.zeros(n, 'f4'); self.n = [fractal(n, s, k) for s, k in ((220, 1), (60, 2), (14, 3))]; self.streak = [noise(n, 5, 4, (14, 1)), noise(n, 5, 4, (1, 14))]; self.fine = noise(n, 2.2, 6); self.c = cells(n, 26, 7); self.crack = cells(n, 90, 8)

    def each(self, kind):
        """Every piece of a kind: its name, its slice, and the metres along (x) and across (y) it."""
        for name, r in self.A['rect'].items():
            if self.A['size'][name][2].get('kind', name) != kind and name != kind:
                continue
            x, y, w, h = r[:4]; p = 6; s = (slice(max(0, y - p), min(self.N, y + h + p)), slice(max(0, x - p), min(self.N, x + w + p))); V, U = np.mgrid[s]; a, b = (U + .5 - x) / self.D, (V + .5 - y) / self.D; W, Hh = self.A['size'][name][:2]; turned = len(r) == 5
            yield name, s, (b if turned else a).astype('f4'), (a if turned else b).astype('f4'), W, Hh, turned

    def put(self, s, base, rough, metal=0., H=0.):
        self.base[s], self.rough[s], self.metal[s], self.H[s] = base, rough, metal, H


def quilting(x, y, n, size=.115):
    """Diamonds sewn through, puffed between the seams: (height 0 to 1, how near the seam)."""
    u, v = (x + y * .8) / size, (x - y * .8) / size; a, b = np.abs((u + .06 * n) % 1 - .5) * 2, np.abs((v - .06 * n) % 1 - .5) * 2; e = 1 - np.maximum(a, b); return np.clip((e * 1.6), 0, 1) ** .55, ss(.10, .02, e)


def paint_hides(m):
    for name, s, x, y, W, H, turned in m.each('hide'):
        n0, n1, n2 = [q[s] for q in m.n]; st = m.streak[1 if turned else 0][s]; f = m.fine[s]; z = m.pos[s][..., 2]
        base = mixc(C['skin'], C['hair'], .34 + .22 * st + .10 * n1); rough = np.full(x.shape, .86, 'f4'); h = .0012 * st                                       # no finer grain: fur lies over it, and it would double the size of the relief's file
        if name in plan.PATCH:
            d, which = plan.patch(name, x, y); on = ss(1.03, .97, d); kinds = [q[5] for q in plan.PATCH[name]]
            for i, k in enumerate(kinds):
                w = on * (which == i); cx, cy = plan.PATCH[name][i][:2]
                if k == 'pale':                             # a skin with spots, and burnt into it the sign of whoever hunted: a jaw with three teeth
                    big = blur(n0, 3) + .22 * n1; c = mixc(C['pale'], C['pale2'], .30 + .22 * n1 + .22 * st + .5 * ss(.66, .98, d)); c = mixc(c, C['spot'], .92 * ss(.52, .66, big + .06 * f)); r = .74 + .06 * n1; q = .0009 * n1 + .0006 * st
                    if name == 'rump1':
                        u, t = (x - cx + .075) / 1.15, (y - cy + .005) / 1.15; t = t + .18 * u; j = np.where(t > 0, np.abs(np.hypot(u, t) - .085), np.hypot(np.abs(u) - .085 - .25 * t, np.maximum(-t - .055, 0))); j = np.minimum.reduce([j] + [np.hypot(u - e, np.maximum(np.abs(t - .010) - .030, 0)) for e in (-.038, 0, .038)]); mark = ss(.0125, .0085, j + .0016 * n2); c = mixc(c, C['pale'], .75 * ss(.045, .022, j)); c = mixc(c, C['burn'], .93 * mark + .30 * ss(.022, .010, j)); q = q - .0030 * mark
                elif k == 'dark':
                    fold = ss(.05, .0, np.abs(n1 + .3 * n0)); c = mixc(C['dark'], C['dark2'], .30 + .26 * n0 + .16 * n1 + .5 * ss(.62, .98, d)); c = mixc(c, C['scar'], .30 * fold * ss(-.2, .8, n0) + .10 * ss(.8, 2, n2)); r = .60 + .08 * n1; q = .0013 * n1 + .0006 * n2 - .0012 * fold
                elif k == 'raw':
                    scar = ss(.94, 1., 1 - np.abs(n1 + .3 * n0) * .55) * ss(-.2, .8, n0); c = mixc(C['raw'], C['raw2'], .32 + .30 * n0 + .16 * n1 + .5 * ss(.62, .98, d)); c = mixc(c, C['scar'], .55 * scar + .10 * ss(.8, 2, n2)); r = .66 + .08 * n1; q = .0011 * n1 + .0005 * n2 - .0010 * scar
                else:
                    puff, seam = quilting(x, y, n0, .070); c = mixc(mixc(C['quilt'], C['stuff'], .20 * puff), C['seam'], .75 * seam) * (1 + .10 * n1 + .10 * f)[..., None]; r = .86 + 0 * x; q = .0050 * puff + .0003 * f
                base = base * (1 - w[..., None]) + np.clip(c, 0, 1) * w[..., None]; rough = lerp(rough, r, w); h = lerp(h, q, w)
            seam = G(d, .99, .025); base = mixc(base, C['dirt'], .85 * seam); h = h - .0035 * seam + .0022 * G(d, .90, .035) * (.6 + .5 * np.sin(np.arctan2(y - .4, x - .3) * 60))
        m.put(s, base, np.clip(rough, .5, 1), 0., h)
    for name, s, x, y, W, H, turned in m.each('quilt'):
        n0, n1, n2 = [q[s] for q in m.n]; f = m.fine[s]; z = m.pos[s][..., 2]; puff, seam = quilting(x, y, n0); weave = np.sin(x * 2 * np.pi / .0032) * np.sin(y * 2 * np.pi / .0032)
        base = C['quilt'] * (.80 + .42 * puff + .10 * n1 + .08 * f)[..., None]; base = mixc(base, C['seam'], .85 * seam); base = mixc(base, C['stuff'], .20 * ss(.5, 1.6, n1) * puff); rip = ss(1.75, 2.0, n1 + .35 * n2) * ss(.2, .5, puff); base = mixc(base, C['stuff'] * (1 + .25 * f[..., None]), rip); low = ss(1.50, 1.24, z); base = mixc(base, C['dirt'] * 1.6, .55 * low * (.6 + .3 * n0))
        m.put(s, np.clip(base, 0, 1), .88 + .04 * n1, 0., .0085 * puff - .0015 * seam + .00025 * weave + .0018 * rip * f)
    for name, s, x, y, W, H, turned in m.each('rim'):
        m.put(s, mixc(C['raw2'], C['dirt'], .5 + .2 * m.n[2][s]), .8)


def paint_head(m):
    for name, s, x, y, W, H, turned in m.each('face'):
        a = x / W * 84 / 70; m_ = m; g = (y / H * 2 - 1) * 126; b = np.abs(g); n0, n1, n2 = [q[s] for q in m.n]; st = m.streak[0 if turned else 1][s]; f = m.fine[s]; c1, c2, cv = [q[s] for q in m.c]; muzzle = np.clip(ss(.44, .58, a + .03 * n1) * ss(38, 58, b + 4 * n1) + ss(.60, .84, a + .03 * n1), 0, 1); nose = np.clip(ss(.965, 1.035, a + .012 * n1 + .0010 * (30 - b)) * ss(90, 70, b + 4 * n1), 0, 1)
        fur = mixc(C['skin'], C['hair'], .42 + .25 * st + .10 * n1); skin = mixc(C['muzzle'], C['raw2'], .16 + .16 * n0 + .10 * n1); skin = mixc(skin, C['pale2'], .16 * ss(.4, 1.5, n1) + .10 * ss(0, 1.5, st)); skin = mixc(skin, C['skin'], .7 * ss(.45, .10, b / 60) * .6 + .25 * ss(.2, 1.4, n2)); base = fur * (1 - muzzle[..., None]) + skin * muzzle[..., None]; crease = ss(.72, 1., np.abs(np.sin((a * 13 - b / 70) * np.pi))) * ss(.49, .56, a) * ss(.88, .77, a) * ss(10, 30, b) * ss(104, 84, b); sn = 56 + (.97 - a) * 140; fold = G(b, sn + 13, 4.5) * ss(.64, .74, a) * ss(1., .92, a); base = mixc(base, C['nose'], np.clip(.62 * crease + .75 * fold, 0, 1)); base = mixc(base, C['pale2'], .30 * ss(.45, .0, np.abs(np.sin((a * 13 - b / 70) * np.pi))) * ss(.49, .56, a) * ss(.88, .77, a) * ss(10, 30, b) * ss(104, 84, b) + .28 * G(b, sn, 4) * ss(.64, .74, a) * ss(1., .92, a))
        h = .0010 * st * (1 - muzzle) + .0009 * muzzle * (np.minimum(c2 - c1, .5) * 2 - .5) - .0016 * crease + .0004 * f; rough = .84 - .16 * muzzle
        for k, (a0, g0, da, dg) in enumerate(((.50, -6, .20, 34), (.53, -18, .20, 34), (.565, -31, .17, 30), (.62, 62, .16, -22))):          # old claw marks across the snout
            t = (a - a0) / da; q = np.abs(g - (g0 + dg * t)) * (.0026) ; w = ss(.0075, .0025, q) * ss(0, .08, t) * ss(1, .85, t); base = mixc(base, C['scar'], .85 * w); h += .0022 * ss(.010, .005, q) * ss(0, .08, t) * ss(1, .85, t) - .0034 * w
        line = 60 + 46 * (a - .42) + 700 * (a - .42) ** 2; lid = G(b, line, 1.7) * ss(.325, .345, a) * ss(.515, .495, a); eye = G(a, .42, .050) * G(b, 60, 13); base = mixc(base, C['nose'], .80 * np.clip(1.6 * G(a, .42, .078) * G(b, 60, 25) - 1.5 * eye, 0, 1)); base = mixc(base, C['scar'], .55 * np.clip(1.4 * eye, 0, 1)); base = mixc(base, C['gum'], .55 * G(b, line, 5) * ss(.32, .345, a) * ss(.52, .495, a)); base = mixc(base, C['burn'], .97 * np.clip(1.6 * lid, 0, 1)); h -= .004 * lid
        lip = ss(96, 108, b + 3 * n1); base = mixc(base, C['nose'], .80 * lip); base = mixc(base, C['gum2'], .85 * ss(116, 122, b)); pad = nose; base = mixc(base, C['nose'] * (1 + .35 * cv[..., None]), pad); rough = rough * (1 - pad) + .50 * pad - .12 * lip * (1 - pad); h = h * (1 - pad) + .0022 * pad * np.minimum(c2 - c1, .45); hole = G(b, 54 + 320 * np.maximum(1.115 - a, 0), 10) * ss(1.055, 1.090, a) * ss(1.165, 1.140, a); base = mixc(base, C['dirt'] * .15, 1.6 * hole); base = mixc(base, C['pale2'], .10 * np.clip(G(b, 36, 7) * ss(1.05, 1.09, a) * ss(1.17, 1.14, a) - hole, 0, 1))
        m.put(s, base, np.clip(rough, .4, 1), 0., h * 1.7)
    for name, s, x, y, W, H, turned in m.each('palate'):
        n0, n1, n2 = [q[s] for q in m.n]; r = np.abs(np.sin(x * np.pi / .034 + 2.5 * np.abs(y / H - .5))); e = np.abs(y / H - .5) * 2; base = mixc(C['gum'], C['gum2'], .35 + .5 * (1 - r) + .2 * n1); base = mixc(base, C['bone2'], .35 * ss(.75, 1, e)); m.put(s, base, .52 + .1 * n1, 0., .004 * r)


def paint_bone(m):
    for name, s, x, y, W, H, turned in m.each('bone'):
        n0, n1, n2 = [q[s] for q in m.n]; f = m.fine[s]; st = m.streak[0 if turned else 1][s]; c1, c2, _ = [q[s] for q in m.crack]; ao = m.ao[s]; v = y / H; crack = ss(.05, .0, c2 - c1) * ss(.1, .9, n0); up = G(v, .25, .10); base = mixc(C['bone'], C['bone2'], .34 + .22 * n0 + .12 * st + .55 * ss(.80, .35, ao)); base = mixc(base, C['gum2'], .50 * up * ss(-.4, .8, n1)); base = mixc(base, C['dirt'], .85 * crack + .35 * ss(1.0, 2.2, n2)); base = mixc(base, C['tip'], .25 * ss(.6, 1.6, n1) * (1 - up)); m.put(s, base, .58 + .10 * n1, 0., .0011 * n1 + .0004 * n2 - .0030 * crack + .0004 * st)
    for nm in ('tusk', 'stump', 'fang', 'tooth', 'bit'):
        for name, s, x, y, W, H, turned in m.each(nm):
            t = x / W; v = y / H; n0, n1, n2 = [q[s] for q in m.n]; st = m.streak[0 if turned else 1][s]; f = m.fine[s]; ring = np.sin(t * (150 if nm in ('tusk', 'stump') else 60) + 1.2 * n0); base = mixc(C['ivory2'], C['ivory'], ss(-.10 if nm == 'tooth' else -.02, .22 if nm == 'tooth' else .30, t + .05 * n0 + .04 * st)); base = mixc(base, C['tip'], ss(.45, 1., t + .05 * n1)); base = mixc(base, C['bone2'], .20 * ss(.2, 1.6, st) + .16 * ss(.3, 1., ring) * ss(.8, .2, t)); h = .0005 * ring * ss(.8, .2, t) + .0006 * st
            if nm == 'bit':
                base = mixc(C['bone'], C['bone2'], .30 + .3 * n1 + .5 * G(t, .5, .25)); h = .0006 * n1
            if nm == 'tusk':                                # a notch for every time it came; the last one is crossed out
                for k in range(8):
                    w = ss(.0060, .0025, np.abs(t - .300 - .021 * k - .010 * (v - .5))) * ss(.46, .50, v) * ss(.76, .70, v); base = mixc(base, C['dirt'], .95 * w); h -= .003 * w
                w = ss(.016, .006, np.abs(v - .61 - (t - .435) * 5.5)) * ss(.420, .428, t) * ss(.482, .474, t); base = mixc(base, C['dirt'], .95 * w); h -= .003 * w
            m.put(s, base, .36 + .12 * ss(.4, 0, t) + .05 * n1, 0., h)
    for name, s, x, y, W, H, turned in m.each('claw'):
        t = x / W; st = m.streak[0 if turned else 1][s]; m.put(s, mixc(C['claw'], C['claw2'], ss(.35, 1.1, t + .10 * st) + .10 * st), .34, 0., .0005 * st)


def paint_rest(m):
    L = m.N / m.D
    for nm, turns, lo, hi, amp in (('rope', 46, 'rope2', 'rope', .0032), ('cord', 90, 'rope2', 'cord', .0014)):
        for name, s, x, y, W, H, turned in m.each(nm):
            n0, n1, n2 = [q[s] for q in m.n]; p = np.abs(np.sin(np.pi * (x / L * turns + 3 * y / H))); q = np.sin(2 * np.pi * (x / L * turns * 5 - 9 * y / H)); m.put(s, mixc(C[lo], C[hi], .15 + .80 * p + .10 * q + .12 * n2), .84, 0., amp * p + amp * .12 * q)
    for name, s, x, y, W, H, turned in m.each('toy'):
        st = m.streak[0 if turned else 1][s]; n1 = m.n[1][s]; m.put(s, mixc(C['ochre2'], C['ochre'], .62 + .25 * st + .25 * n1), .62, 0., .0006 * st + .0006 * n1)
    for name, s, x, y, W, H, turned in m.each('wood'):
        st = m.streak[1][s]; n1 = m.n[1][s]; m.put(s, mixc(C['wood2'], C['wood'], .55 + .30 * st + .2 * n1), .78, 0., .0008 * st)
    for nm in ('iron', 'rivet'):
        for name, s, x, y, W, H, turned in m.each(nm):
            n0, n1, n2 = [q[s] for q in m.n]; f = m.fine[s]; ao = m.ao[s]; e = np.minimum(np.minimum(x, W - x), np.minimum(y, H - y)); rust = ss(.35 if name == 'scrap' else .0, 1.2, n1 + .5 * n0 + 1.4 * ss(.8, .45, ao)); edge = ss(.007, .001, e) if name == 'scrap' else ss(.12, .02, np.minimum(np.abs(y / H - .02), np.minimum(np.abs(y / H - .5), np.abs(y / H - .98)))) if name == 'iron' else 0 * x; base = mixc(C['iron'] * (1 + .12 * n2)[..., None], C['rust'], .75 * rust); base = mixc(base, C['bright'], .75 * edge * (1 - .4 * rust)); m.put(s, base, np.clip(.46 + .32 * rust - .10 * edge + .04 * n2, .3, 1), 1 - .75 * rust, .0016 * n1 + .0004 * n2)


# ------------------------------------------------------------------------------------------------ tufts
FUR = dict(fd=('#0f0b09', '#291e17', '#574636'), fm=('#18110d', '#4d3b2c', '#a08a6b'), fp=('#33271d', '#86725a', '#d6c4a2'), fl=('#0b0807', '#211812', '#6f5d47'))


def tuft(w, hh, kind, seed):
    """One tuft, hair by hair: closed at the root, ends in a few points. -> colour (linear), alpha, height"""
    q = 2; W, H = w * q, hh * q; rng = np.random.default_rng(seed); im, al, he = Image.new('RGB', (W, H)), Image.new('L', (W, H)), Image.new('L', (W, H)); d, a, e = [ImageDraw.Draw(i) for i in (im, al, he)]; lo, mi, hi = [to_srgb(srgb(c)) * 255 for c in FUR[kind]]; count, clumps = (190, 5) if kind != 'fl' else (120, 4); cc = np.sort(rng.uniform(.14, .86, clumps)); ln = rng.uniform(.66, .97, clumps); ph = rng.uniform(0, 6.28, clumps); bent = rng.uniform(-.10, .10); L = []
    for k in range(count):
        r = .5 + ((k + rng.random()) / count - .5) * .94; r = rng.permutation([r, rng.uniform(.04, .96)])[0]; c = int(np.argmin(np.abs(cc - r) + rng.normal(0, .06, clumps))); t = np.linspace(0, 1, 15); g = t ** 1.3; l = np.clip(ln[c] * rng.uniform(.62, 1.03) * (1 - .30 * abs(2 * r - 1)), .25, .985); x = r * (1 - .82 * g) + cc[c] * .82 * g + rng.normal(0, .012) * t + bent * t ** 2 + .020 * np.sin(ph[c] + 4.5 * t) * t; L.append((np.clip(x, .015, .985) * W, t * l * H, rng.random(), rng.uniform(2.2, 4.2) * W / 670))
    L.sort(key=lambda z: z[2] + rng.uniform(-.3, .3))
    for i, (x, y, tone, wd) in enumerate(L):
        for j in range(14):
            t = j / 13; k = np.clip(t * 1.15 + (tone - .5) * .55, 0, 1); col = lo + (mi - lo) * min(1, k * 2) if k < .5 else mi + (hi - mi) * (k * 2 - 1); col = col * (.80 + .4 * tone); z = max(1, wd * q * .5 * (1 - .75 * t ** 1.6) * 2); seg = [(x[j], y[j]), (x[j + 1], y[j + 1])]; edge = tuple(int(min(255, v * .62)) for v in col); d.line(seg, fill=edge, width=max(1, round(z))); d.line(seg, fill=tuple(int(min(255, v)) for v in col), width=max(1, round(z * .5))); a.line(seg, fill=255, width=max(1, round(z))); e.line(seg, fill=int(40 + 150 * i / len(L)), width=max(1, round(z))); e.line(seg, fill=int(80 + 175 * i / len(L)), width=max(1, round(z * .5)))
    g = lambda i: np.asarray(i.resize((w, hh), Image.LANCZOS), 'f4') / 255
    return g(im), g(al), g(he)


def rag(w, hh, seed):
    """A torn strip of old linen."""
    rng = np.random.default_rng(seed); y, x = np.mgrid[0:hh, 0:w].astype('f4'); u, v = x / w, y / hh; n = blur(rng.standard_normal((hh, w)).astype('f4'), 9); n /= n.std(); f = blur(rng.standard_normal((hh, w)).astype('f4'), 1.2); f /= f.std(); lines = blur(rng.standard_normal((1, w)).astype('f4').repeat(hh, 0), 1.); lines /= lines.std(); cut = .74 + .10 * np.sin(u * 17 + seed) + .05 * np.sin(u * 41); al = (np.abs(u - .5) < .42 + .025 * n) & ((v < cut) | ((v < cut + .16) & (lines > .35))) & ~((n > 1.9) & (v > .3)); weave = .5 + .25 * np.sin(x * 1.9) + .25 * np.sin(y * 1.9); c = to_srgb(srgb('#8d7d66'))[None, None] * (.70 + .22 * weave + .10 * n - .25 * v + .06 * f)[..., None]; return np.clip(c, 0, 1).astype('f4'), al.astype('f4'), weave * .5


def fewer(path, step, alpha=False):
    """The finished picture with fewer steps in each channel, so that its file stays small: finer than the game's own compression keeps anyway."""
    a = np.asarray(Image.open(path)).astype("f4"); o = np.clip(np.round((a - 127.5) / step) * step + 127.5, 0, 255) if path.endswith("_n.png") else np.clip(np.round(a / step) * step, 0, 255)
    if alpha:
        o[..., 3] = np.where(a[..., 3] < 6, 0, np.where(a[..., 3] > 249, 255, o[..., 3]))
    Image.fromarray(np.round(o).astype("u1")).save(path, optimize=True); return os.path.getsize(path)


def paint_soft(b, out):
    n, D = b['px'], b['density']; col, al, he = np.zeros((n, n, 3), 'f4'), np.zeros((n, n), 'f4'), np.full((n, n), .3, 'f4'); occ = np.ones((n, n), 'f4')
    for i, (name, r) in enumerate(sorted(b['rect'].items())):
        x, y, w, h = r[:4]; turned = len(r) == 5; q = rag(*((h, w) if turned else (w, h)), i) if name.startswith('rag') else tuft(*((h, w) if turned else (w, h)), name[:2], 100 + i); c, a, e = q; k = np.linspace(0, 1, c.shape[0])[:, None]; solid = np.where(a[..., None] > .05, c / np.maximum(a, .05)[..., None], 0) if not name.startswith('rag') else c; m = (c * 1.).sum(1, keepdims=True) / np.maximum(a.sum(1), 1e-3)[:, None, None] if not name.startswith('rag') else c.mean((0, 1), keepdims=True) + 0 * c; m = np.broadcast_to(m, c.shape).copy(); bad = a.sum(1) < 2
        if bad.any():
            m[bad] = m[~bad][-1]
        t = np.clip(a * 1.6, 0, 1)[..., None]; c = np.clip(solid, 0, 1) * t + m * (1 - t); o = np.broadcast_to(.55 + .45 * ss(0, .5, k), a.shape); fl = (lambda z: np.swapaxes(z, 0, 1)) if turned else (lambda z: z); s = (slice(y, y + h), slice(x, x + w)); col[s], al[s], he[s], occ[s] = fl(c), fl(np.clip(a * 1.35, 0, 1)), fl(e * a + .3 * (1 - a)), fl(o)
    write(Image.fromarray((np.clip(np.dstack([col, al]), 0, 1) * 255 + .5).astype('u1'), 'RGBA'), f'{out}/armour/t1_soft.png'); normal_png(blur(he, .8) * .0016, D, f'{out}/armour/t1_soft_n.png', size=1024 if not FINAL else 512); save_orm(occ, np.full((n, n), .78, 'f4') - .12 * he, 0 * occ, f'{out}/armour/t1_soft_orm.png', 512)


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True); m = Maps(A['armour'], bake); paint_hides(m); paint_head(m); paint_bone(m); paint_rest(m); ao = np.clip(m.ao, 0, 1); z = m.pos[..., 2]; dark = (.42 + .58 * ss(.0, .9, ao))[..., None]; m.base = m.base * dark
    save_rgb(np.clip(m.base, 0, 1), f'{out}/armour/t1_main.png'); save_orm(ao, np.clip(m.rough, .05, 1), np.clip(m.metal, 0, 1), f'{out}/armour/t1_main_orm.png', 1024); normal_png(m.H, m.D, f'{out}/armour/t1_main_n.png'); paint_soft(A["soft"], out); done()
    if FINAL:                                               # 8 MB for all six: the relief gets what the others leave
        d = f"{out}/armour/t1_"; rest = fewer(d + "main.png", 3) + fewer(d + "soft.png", 3, True) + sum(os.path.getsize(d + k + ".png") for k in ("main_orm", "soft_orm", "soft_n"))
        with open(d + "main_n.png", "rb") as q:
            whole = q.read()
        for step in (2, 3, 4, 5, 6, 8):
            with open(d + "main_n.png", "wb") as q:
                q.write(whole)
            n = fewer(d + "main_n.png", step); print("FRAME relief in steps of", step, "pictures", round((n + rest) / 1e6, 2), "MB", flush=True)
            if n + rest < 7.8e6:
                break
    print("PAINTED")


if __name__ == '__main__':
    main(*sys.argv[1:4])
