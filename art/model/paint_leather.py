"""Saddle, straps and pads: python3 paint_leather.py <atlas.json> <bake dir> <out dir>"""
import json
import sys

import numpy as np

from paintlib import *

COL = dict(pad='#3f3028', seat='#7a4524', flap='#6b3c20', wrap='#5e2a1c', roll='#6a3a1e', strapw='#4e2f1c', strap='#553219', rim='#3a2415', cord='#8a5c32')


def stitches(along, off, w=.0017, dash=.0085, gap=.0030):
    """A saddler's seam: slanted raised stitches at distance `off` from the line. -> (thread, groove)"""
    p = (along / dash) % 1; t = (p - .5) * dash; th = np.clip(1 - np.hypot(np.maximum(np.abs(t) - (dash - gap) / 2 + w / 2, 0), off + t * .10) / (w / 2) * .9, 0, 1) ** .6
    return th, np.exp(-(off / .0024) ** 2)


def main(aj, bake, out):
    A = json.load(open(aj))['leather']; N = A['px']; D = A['density']; sh = (N, N); pad = 6
    ao = up2(np.load(f'{bake}/leather_ao.npy'), N).copy()
    H = np.zeros(sh, 'f4'); EDGE = np.full(sh, 1., 'f4'); TH = np.zeros(sh, 'f4'); GR = np.zeros(sh, 'f4'); C = np.full(sh + (3,), .05, 'f4'); CLOTH = np.zeros(sh, 'f4'); WEAR = np.zeros(sh, 'f4'); TOOL = np.zeros(sh, 'f4')
    for name, r in A['rect'].items():
        w, h, o = A['size'][name]; x, y, rw, rh = r[:4]; rot = len(r) == 5; band = bool(o.get('band'))
        if band:
            V, U = np.meshgrid((np.arange(-pad, rh + pad) + .5) / D, (np.arange(N) + .5) / N * (N / D), indexing='ij'); k = name; per = N / D
        else:
            W_, H_ = (rh, rw) if rot else (rw, rh); V, U = np.meshgrid((np.arange(-pad, H_ + pad) + .5) / D, (np.arange(-pad, W_ + pad) + .5) / D, indexing='ij'); k = o['kind']
        u, v = U / w, V / h; d = np.zeros_like(U); th = np.zeros_like(U); gr = np.zeros_like(U); cl = np.zeros_like(U); we = np.zeros_like(U); tl = np.zeros_like(U); eu0, eu1, ev0, ev1 = U, w - U, V, h - V; edge = np.ones_like(U)
        col = np.broadcast_to(srgb(COL[k]), U.shape + (3,)).copy()

        def seam(e, along, inset):
            nonlocal d, th, gr
            t, g = stitches(along, e - inset); d = d + .0007 * t - .0009 * g; th = np.maximum(th, t); gr = np.maximum(gr, g)
        if band:
            n = lambda pitch: max(1, round(per / pitch)) / per                    # whole repeats around the texture
            if k == 'roll':                                                      # a thong wound around the edge
                q = (U * n(.036) + V * 3.0) % 1; f_ = np.abs(q - .5) * 2; d = .0032 * (1 - f_ ** 3.2) - .0022 * ss(.86, 1, f_); gr = ss(.80, 1, f_); we = ss(.5, 0, f_) * .7
            elif k in ('strap', 'strapw'):
                c = h / 2; wd = .036 if k == 'strap' else .058; top = np.abs(V - c); e = wd / 2 - top; edge = np.maximum(e, 0)
                a_ = U * n(.0085) * .0085; t1, g1 = stitches(a_, e - .0045); d = .0005 * t1 - .0007 * g1 + .0004 * ss(0, .003, e); th = t1; gr = g1 * .8; we = ss(.004, .0, e) * .8 + .15
            elif k == 'cord':
                d = .0006 * np.abs(np.sin(np.pi * (U * n(.0075) + V * 40)))
            else:
                we = np.full_like(U, .25)
        elif k == 'pad':
            edge = np.minimum.reduce([eu0, eu1, ev1]); cl = ss(.030, .033, edge); a_, b_ = (U + V) / .058, (U - V) / .058
            q = (np.abs(np.sin(np.pi * a_)) * np.abs(np.sin(np.pi * b_))) ** .45; s1 = np.minimum(np.abs((a_ + .5) % 1 - .5), np.abs((b_ + .5) % 1 - .5)) * .058
            d = cl * (.0052 * q - .0010 * np.exp(-(s1 / .0016) ** 2)) + (1 - cl) * .0022; gr = cl * np.exp(-(s1 / .0028) ** 2) * .8
            for e, al in ((eu0, V), (eu1, V), (ev1, U)):
                m = e <= edge + 1e-6; t, g = stitches(al, e - .025); th = np.maximum(th, t * m); d = d + (.0006 * t - .0008 * g) * m
            col = lerp(srgb('#5a3520'), srgb(COL['pad']), cl[..., None])
        elif k == 'flap':
            edge = np.minimum.reduce([eu0, eu1, ev1])
            for e, al in ((eu0, V), (eu1, V), (ev1, U)):
                m = e <= edge + 1e-6; t, g = stitches(al, e - .013); th = np.maximum(th, t * m); gr = np.maximum(gr, g * m); d = d + (.0006 * t - .0008 * g) * m
                e2 = e - .034; s = al * 2 * np.pi / .062; vine = line(e2 - .0068 * np.sin(s), .0030, .0018); ph = (al / .031) % 1 - .5; sg = np.where((al / .031) % 2 < 1, -1, 1)
                leaf = (np.hypot(ph * .031 / 1.5, e2 + sg * .0030) < .0036) * 1.; tl = np.maximum(tl, np.maximum(vine, leaf) * m * (edge > .02)); tl = np.maximum(tl, (line(e - .021, .0018, .0014) + line(e - .047, .0018, .0014)) * m)
            b, bn, cd = horn(U, V, w * .60, h * .66, .125); em = np.maximum(np.maximum(b, bn), cd); ring = line(np.hypot(U - w * .60, V - h * .66) - .078, .0024, .0016); tl = np.maximum(tl, ring); d = d - .0010 * tl + .0016 * blur(em, 1.4) - .0006 * bn; gr = np.maximum(gr, tl * .8 + .5 * np.clip(blur(em, 5) - em, 0, 1)); we = em * .35 + .25 * ss(.35, .0, np.hypot((U - w * .45) / w, (V - h * .30) / h))
        elif k == 'seat':
            edge = np.minimum.reduce([eu0, eu1, ev1]); q = U / .047; mid = ss(.232, .222, V) * ss(.022, .034, eu0) * ss(.022, .034, eu1); f_ = np.abs(np.sin(np.pi * q)) ** .5; s1 = np.abs((q + .5) % 1 - .5) * .047
            d = mid * (.0050 * f_ - .0008 * np.exp(-(s1 / .0016) ** 2)); gr = mid * np.exp(-(s1 / .003) ** 2) * .9; t, g = stitches(U, V - .236); m = (eu0 > .026) * (eu1 > .026); th = np.maximum(th, t * m); d = d + (.0006 * t - .0009 * g) * m; gr = np.maximum(gr, g * m)
            for e, al in ((ev1, U), (eu0, V), (eu1, V)):
                m = e <= edge + 1e-6; t, g = stitches(al, e - .012); th = np.maximum(th, t * m); gr = np.maximum(gr, g * m * .8); d = d + (.0006 * t - .0008 * g) * m
            e2 = ev1 - .030; s = U * 2 * np.pi / .062; vine = line(e2 - .0062 * np.sin(s), .0028, .0018); tl = np.maximum(vine, line(ev1 - .019, .0018, .0014) + line(ev1 - .042, .0018, .0014)) * (eu0 > .02) * (eu1 > .02); d = d - .0010 * tl; gr = np.maximum(gr, tl * .8)
            we = mid * f_ * .6 * np.exp(-((u - .5) / .33) ** 2) + .18; col = lerp(srgb(COL['seat']), srgb('#8a4b28'), mid[..., None])
        elif k == 'wrap':
            q = U / .052; f_ = np.abs(np.sin(np.pi * q)) ** .5; m = ss(.010, .022, ev0) * ss(.004, .014, ev1); s1 = np.abs((q + .5) % 1 - .5) * .052; d = m * (.0045 * f_ - .0008 * np.exp(-(s1 / .0016) ** 2)); gr = m * np.exp(-(s1 / .003) ** 2); we = m * f_ * .35
        P = [np.asarray(q * np.ones_like(U), 'f4') for q in (d, edge, th, gr, cl, we, tl)]; col = col.astype('f4')
        if rot:
            P = [q.T for q in P]; col = col.transpose(1, 0, 2)
        if band:
            ys = slice(max(0, y - pad), min(N, y + rh + pad)); xs = slice(0, N); cut = (slice(ys.start - (y - pad), ys.stop - (y - pad)), slice(0, N)); ao[ys, xs] = .9
        else:
            ys = slice(max(0, y - pad), min(N, y + rh + pad)); xs = slice(max(0, x - pad), min(N, x + rw + pad)); oy, ox = ys.start - (y - pad), xs.start - (x - pad); cut = (slice(oy, oy + ys.stop - ys.start), slice(ox, ox + xs.stop - xs.start))
        for M, q in zip((H, EDGE, TH, GR, CLOTH, WEAR, TOOL), P):
            M[ys, xs] = q[cut]
        C[ys, xs] = col[cut]
    # grain: pebbled skin, creases, pores; felt where it is cloth
    f1, f2, cv = cells(sh, 4.6, 5); peb = np.clip((f2 - f1) * 1.9, 0, 1); g1, g2, _ = cells(sh, 15, 6); cre = np.exp(-((g2 - g1) / .10) ** 2) * ss(-.2, 1.3, noise(sh, 90, 8))
    n1, n2, n3 = fractal(sh, 210, 11, 5), fractal(sh, 46, 12, 4), noise(sh, 3, 13); LE = 1 - CLOTH
    yy, xx = np.mgrid[0:N, 0:N].astype('f4'); weave = np.sin((xx + yy) * 2 * np.pi / 5.2) * .5 + np.sin((xx - yy) * 2 * np.pi / 5.2) * .5
    H = H + LE * (peb * .00016 * (1 - .6 * WEAR) - cre * .00022 + n2 * .00010) + CLOTH * (weave * .00012 + n3 * .00006) + noise(sh, 70, 15) * .0002
    hi = ss(.12, .8, (H - blur(H, 9)) * 700 + .16 * n2); lo = ss(.15, .9, -(H - blur(H, 9)) * 700)
    ew = ss(.0045, .0005, EDGE + .0014 * n2); wear = np.clip(WEAR * (.75 + .35 * n2) + hi * .55 + ew * .9, 0, 1) * LE; dirt = np.clip(GR * .65 + lo * .5 + ss(.35, .9, 1 - ao + .08 * n1) * .7 + ss(1.0, 2.4, n1) * .35, 0, 1) * (1 - .5 * wear)
    base = C * (1 + .16 * n1 + .10 * n2 + .05 * (cv - .5) * LE + .06 * n3)[..., None]; base *= (.90 + .16 * peb * LE + .08 * weave * CLOTH)[..., None]
    base = lerp(base, C * 1.75 + np.array([.030, .018, .010]), (wear * .62)[..., None]); base = lerp(base, C * .22, (dirt * .80)[..., None]); base = lerp(base, srgb('#b69a68') * (1 + .15 * n3)[..., None], (TH * .88)[..., None]); base *= (.45 + .55 * ss(.05, .80, ao))[..., None]
    base = base.astype('f4')
    rough = np.clip(.62 - .20 * wear + .12 * dirt + .05 * n2 + .05 * (1 - peb) + .24 * CLOTH + .10 * TH, .30, .97)
    save_rgb(base, f'{out}/leather_albedo.png'); save_orm(np.clip(ao * 1.05, 0, 1) * (1 - .4 * np.clip(GR, 0, 1)), rough, np.zeros(sh, 'f4'), f'{out}/leather_orm.png', 1024); normal_png(H, D, f'{out}/leather_normal.png', size=1024); done()


if __name__ == '__main__':
    main(*sys.argv[1:4])
