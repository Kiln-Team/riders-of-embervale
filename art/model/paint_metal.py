"""Steel and brass: python3 paint_metal.py <atlas.json> <bake dir> <out dir>. One grey atlas; each livery tints steel and brass."""
import json
import sys

import numpy as np

from paintlib import *


def main(aj, bake, out):
    A = json.load(open(aj))['metal']; N = A['px']; D = A['density']; sh = (N, N)
    ao = up2(np.load(f'{bake}/metal_ao.npy'), N).copy(); pz = up2(np.load(f'{bake}/metal_pos.npy')[..., 2], N).copy()
    H = np.zeros(sh, 'f4'); EDGE = np.full(sh, 1.0, 'f4'); PAT = np.zeros(sh, 'f4'); INSIDE = np.zeros(sh, bool); BRASS = np.zeros(sh, bool); FLUTE = np.zeros(sh, 'f4')
    pad = 6
    for name, r in A['rect'].items():
        w, h, o = A['size'][name]; x, y, rw, rh = r[:4]; rot = len(r) == 5
        if o.get('band'):
            sl = (slice(max(0, y - pad), min(N, y + rh + pad)), slice(0, N)); V, U = np.meshgrid((np.arange(sl[0].start, sl[0].stop) + .5 - y) / D, (np.arange(N) + .5) / N, indexing='ij'); d = np.zeros_like(U)
            v = V / h; k = 2 * np.pi
            if name == 'trim':                                              # a twisted cord of brass
                d = .00045 * np.abs(np.sin(k * (U * 62) + V * 260)) ** .7
            elif name == 'rod':
                d = .0003 * np.sin(k * U * 9 + 2 * np.sin(k * U * 4)) * np.sin(V * 300)
            H[sl] = d; INSIDE[sl] = True; ao[sl] = .92; pz[sl] = 1.8; BRASS[sl] = name == 'trim'; EDGE[sl] = .006 if name == 'rim' else .02
            continue
        W_, H_ = (rh, rw) if rot else (rw, rh)
        V, U = np.meshgrid((np.arange(-pad, H_ + pad) + .5) / D, (np.arange(-pad, W_ + pad) + .5) / D, indexing='ij'); u, v = U / w, V / h; k = o.get('kind'); d = np.zeros_like(U); fl = np.zeros_like(U); pat = np.zeros_like(U)
        eu0, eu1, ev0, ev1 = U, w - U, V, h - V

        def border(e, a=.017, b=.031, depth=.0005):
            """Two engraved lines with a running scroll between them. e: distance to the edge."""
            q = line(e - a, .0022, .0016) + line(e - b, .0022, .0016); mid = (a + b) / 2; s = U if (e is ev0 or e is ev1) else V
            sc = line(e - mid - .0036 * np.sin(s * 2 * np.pi / .034), .0018, .0015) * (np.abs(e - mid) < .0062) + (np.hypot((s / .017) % 1 - .5, (e - mid - .0040 * np.where((s / .017) % 2 < 1, -1, 1)) / .017) < .085) * .9
            return np.clip(q + sc, 0, 1)
        if o.get('disc'):
            c = w / 2; R = np.hypot(U - c, V - c); a = np.arctan2(V - c, U - c); e = c - R; edge = np.maximum(e, 0)
            if name == 'boss_dome':
                fl = .0016 * np.abs(np.cos(a * 6)) ** .5 * ss(.012, .035, R) * ss(.004, .018, e)
            if name == 'rondel':
                fl = .0012 * np.abs(np.cos(a * 8)) ** .6 * ss(.02, .03, R) * ss(.0, .010, e)
        elif k == 'peytral':
            edge = np.minimum(np.minimum(eu1, ev0), ev1); pat = np.maximum(border(ev0) * (eu1 > .03), border(ev1) * (eu1 > .03))
            x0, y0 = -.06, h + .16; R = np.hypot(U - x0, V - y0); a = np.degrees(np.arctan2(U - x0, y0 - V))                          # flutes fan up from below the keel
            f_ = np.abs(np.cos(np.pi * (a - 6) / 8.2)); m = ss(4, 12, a) * ss(76, 66, a) * ss(.050, .078, ev0) * ss(.050, .075, ev1) * ss(.05, .10, eu1)
            bx, by = .445 * w, .47 * h; m = m * ss(.092, .125, np.hypot(U - bx, V - by)); fl = .0030 * f_ ** .55 * m
        elif k == 'crupper':
            edge = np.minimum(np.minimum(eu0, eu1), ev1); pat = border(ev1) * (eu0 > .025) * (eu1 > .025)
            if name != 'crupper3':
                f_ = np.abs(np.cos(np.pi * (u * 16))) ** .55; grp = ss(.20, .40, np.abs(((u * 16 + 2.5) / 4) % 1 - .5) * 2)
                m = ss(.055, .085, ev1) * ss(.02, .05, eu0) * ss(.02, .05, eu1) * grp
                if name == 'crupper1':
                    m = m * ss(.076, .105, np.hypot(U - .56 * w, V - .42 * h))
                fl = .0034 * f_ * m
        elif k == 'chanfron':
            edge = np.minimum(np.minimum(eu0, eu1), ev1); pat = border(ev1, .012, .022) * (eu1 > .015) * (eu0 > .02) + border(eu1, .012, .022) * (ev1 > .02)
            for c0, c1 in ((.30, .24), (.46, .40), (.62, .56)):
                fl = np.maximum(fl, .0022 * np.exp(-((v - lerp(c0, c1, u)) * h / .0055) ** 2) * ss(.36, .44, u) * ss(.93, .86, u))
        elif k == 'crinet':
            edge = np.minimum(np.minimum(eu0, eu1), ev1); pat = border(eu0, .012, .023) * (ev1 > .02)
            fl = .0020 * np.abs(np.cos(np.pi * V / .036)) ** .6 * ss(.040, .055, eu0) * ss(.02, .035, ev1)
        elif k == 'flanchard':
            edge = np.minimum.reduce([eu0, eu1, ev0, ev1]); inn = np.minimum.reduce([eu0, eu1, ev0, ev1]) - .034; fl = .0022 * ss(0, .007, inn); pat = line(inn + .008, .002, .0016) + line(inn - .014, .0018, .0016)
            if name == 'flanchard1':
                b, bn, cd = horn(U, V, w * .5, h * .48, .155); pat = np.maximum(pat, 0) * (np.maximum(b, cd) < .1); fl = fl + .0018 * blur(np.pad(b, 0), 1.2) + .0012 * bn + .001 * cd
            else:
                pat = np.maximum(pat, line(np.abs(((U - w / 2) + (V - h / 2)) % .046 - .023), .0018, .0016) * (inn > .016) * .8); pat = np.maximum(pat, line(np.abs(((U - w / 2) - (V - h / 2)) % .046 - .023), .0018, .0016) * (inn > .016) * .8)
        elif k == 'bow':
            edge = np.minimum(ev0, ev1); c = h * .52; s = U / .092; wave = c + .020 * np.sin(s * 2 * np.pi); pat = line(V - wave, .0030, .0018)
            ph = (s * 2) % 1 - .5; sg = np.where((s * 2) % 2 < 1, -1, 1); lx, ly = ph * .046, V - c - sg * .010; pat = np.maximum(pat, line(np.hypot(lx, ly * 1.0) - .0095, .0026, .0018)); pat = np.maximum(pat, (np.hypot(lx, ly) < .0038) * 1.); pat *= (ev0 > .022) * (ev1 > .014)
        elif k == 'spine':
            edge = np.minimum.reduce([eu0, eu1, ev1]); pat = border(ev1, .014, .026); fl = .002 * np.exp(-((V - .034) / .005) ** 2)
        elif k == 'lame':
            edge = np.minimum(ev1, eu1); pat = line(ev1 - .015, .002, .0016) + line(ev1 - .021, .002, .0016)
        elif k == 'tread':
            edge = np.minimum.reduce([eu0, eu1, ev0, ev1]); fl = -.0016 * (np.abs(np.sin(np.pi * U / .018)) > .55) * (edge > .012)
        else:
            edge = np.minimum.reduce([eu0, eu1, ev0, ev1])
        d = d + fl - .0006 * np.clip(pat, 0, 1)
        d, edge, pat, fl = [np.asarray(q, 'f4').T if rot else np.asarray(q, 'f4') for q in (d, edge * np.ones_like(U), pat, fl)]
        ys = slice(max(0, y - pad), min(N, y + rh + pad)); xs = slice(max(0, x - pad), min(N, x + rw + pad)); oy, ox = ys.start - (y - pad), xs.start - (x - pad); cut = (slice(oy, oy + ys.stop - ys.start), slice(ox, ox + xs.stop - xs.start))
        H[ys, xs] = d[cut]; EDGE[ys, xs] = np.maximum(edge[cut], 0); PAT[ys, xs] = np.clip(pat[cut], 0, 1); FLUTE[ys, xs] = fl[cut]; INSIDE[ys, xs] = True; BRASS[ys, xs] = name in ('rivet', 'rondel', 'boss_ring', 'boss_s')
    # the smith's hand: planishing marks, a few dents, scratches
    c1, c2, cv = cells(sh, .017 * D, 3); ham = np.clip(1 - c1 * 1.25, 0, 1) ** 1.2
    H0 = H.copy()
    big = noise(sh, .16 * D, 1) * .00030 + noise(sh, .05 * D, 2) * .00004; dent = cells(sh, .11 * D, 9); dm = np.clip(1 - dent[0] / (.07 + .10 * dent[2]), 0, 1) * (dent[2] > .70)          # broad and shallow: short waves mirror the dark ground in blotches, which reads as soot
    H = H + big - ham * .00007 - .0006 * dm ** 2 * (EDGE > .01)
    scr = np.zeros(sh, 'f4')
    rng = np.random.default_rng(4)
    im = Image.new('L', (N, N), 0); dr = ImageDraw.Draw(im)
    for _ in range(2600):
        x, y = rng.uniform(0, N, 2); a = rng.normal(.5, .9); L = rng.exponential(26) + 5; dr.line([(x, y), (x + L * np.cos(a), y + L * np.sin(a))], fill=int(rng.uniform(40, 235)), width=1)
    scr = np.asarray(im, 'f4') / 255 * ss(-.4, .9, noise(sh, 120, 6))
    H = H - scr * .00012
    # curvature drives wear and dirt
    fine = H0 * 1.0; cur = (fine - blur(fine, .0028 * D)) * 900 + (fine - blur(fine, .008 * D)) * 260; cur = cur * INSIDE
    n1, n2, n3 = fractal(sh, 150, 21, 5), fractal(sh, 40, 22, 4), noise(sh, 5, 23)
    wear = np.clip(ss(.10, .75, cur + .16 * n2) + ss(.0065, .0010, EDGE + .0016 * n2) * .9, 0, 1); cav = np.clip(ss(.05, .60, -cur) + PAT * .75, 0, 1); shade = 1 - ao
    low = ss(1.75, 1.20, pz + .06 * n1)                                                                    # mud and dust from the road
    dirt = np.clip(cav * (.55 + .20 * n2) + ss(.35, .95, shade + .06 * n1) * .50 + low * (.10 + .10 * ss(-.8, 1.8, n1 + .8 * n2)), 0, 1) * (1 - .75 * wear)
    rust = np.clip(ss(1.8, 3.0, n2 + .3 * n1 + cav * 1.1 + low * .35) * (1 - wear), 0, 1) * np.where(BRASS, 0, .40)
    base = np.full(sh + (3,), .78, 'f4') * (1 + .055 * n1 + .035 * n2 + .02 * n3)[..., None]
    base *= (1 + .10 * (noise(sh, 260, 31)))[..., None] ** 1 * np.array([1.0, 1.0, 1.0]); base = np.clip(base, .45, .92)
    base = lerp(base, np.array([.96, .96, .96]), (wear * .75)[..., None]); base = base * (1 - .22 * scr * (1 - wear))[..., None]
    base = lerp(base, np.array([.115, .085, .060]), (dirt * .86)[..., None]); base = lerp(base, np.array([.27, .105, .040]), (rust * .8)[..., None]); base *= (.62 + .38 * ss(.05, .75, ao))[..., None]
    rough = np.clip(.41 + .022 * n1 + .020 * n2 + .02 * n3 - .11 * wear + .42 * dirt + .30 * rust + .04 * ham + .08 * scr, .22, .95); metal = np.clip(1 - .78 * dirt - .75 * rust, 0, 1)
    save_rgb(base, f'{out}/metal_albedo.png'); save_orm(np.clip(ao * 1.05, 0, 1) * (1 - .35 * cav), rough, metal, f'{out}/metal_orm.png', 1024); normal_png(H, D, f'{out}/metal_normal.png'); done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
