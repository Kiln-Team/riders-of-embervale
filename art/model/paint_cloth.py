"""The caparison: python3 paint_cloth.py <atlas.json> <bake dir> <out dir> [livery,...]. One weave and embroidery relief, five dye jobs."""
import json
import sys

import numpy as np

from liveries import LIVERIES
from paintlib import *


def main(aj, bake, out, only=None):
    A = json.load(open(aj))['cloth']; N = A['px']; D = A['density']; sh = (N, N); r = A['rect']['cloth']; w, h, o = A['size']['cloth']; ao = up2(np.load(f'{bake}/cloth_ao.npy'), N); pz = up2(np.load(f'{bake}/cloth_pos.npy')[..., 2], N)
    V, U = np.meshgrid((np.arange(N) + .5 - r[1]) / D, (np.arange(N) + .5 - r[0]) / D, indexing='ij'); hem = h - V                      # metres up from the hem
    n1, n2, n3 = fractal(sh, 230, 41, 5), fractal(sh, 40, 42, 4), noise(sh, 2.6, 43)
    DAG = .118; k = np.floor(U / DAG); du = (U / DAG - k - .5) * DAG
    # bands up from the dags: a corded edge, a braid, and a woven border
    bind = ss(.0125, .0110, hem - .046 * (1 - np.sin(np.pi * np.clip(U / DAG - k, 0, 1)) ** .55) * 0)
    braid = np.maximum(line(hem - .066, .0095, .0014), line(hem - .121, .0095, .0014)); ribbon = ss(.0705, .0715, hem) * ss(.1165, .1155, hem)
    e2 = hem - .0935; s = U * 2 * np.pi / DAG; vine = line(e2 - .0125 * np.sin(s), .0042, .0016); ph = (U / (DAG / 2)) % 1 - .5; sg = np.where((U / (DAG / 2)) % 2 < 1, -1, 1)
    leaf = ss(1.05, .92, np.hypot(ph * DAG / 2 / .0105, (e2 + sg * .0070) / .0052)); scroll = np.maximum(vine, leaf) * ribbon
    dot = ss(.0072, .0060, np.hypot(du, hem - .030))                                                                        # a stud of thread in each dag
    # the badge: a horn on every second dag, a small cross between
    P2 = 2 * DAG; kk = np.floor(U / P2); cu = (kk + .5) * P2 - DAG / 2 * 0; em = np.zeros(sh, 'f4'); cord = np.zeros(sh, 'f4'); bands = np.zeros(sh, 'f4'); cross = np.zeros(sh, 'f4')
    for row, (y0, size) in enumerate(((.205, .128), (.385, .128), (.565, .128), (.745, .128), (.925, .128))):
        off = 0 if row % 2 == 0 else DAG; k2 = np.floor((U + off) / P2); cu = (k2 + .5) * P2 - off
        b, bn, cd = horn(U, -hem, cu, -y0, size); em = np.maximum(em, b); bands = np.maximum(bands, bn); cord = np.maximum(cord, cd)
        cx = np.abs(((U + off) / P2) % 1 - .5) * P2 - P2 / 2; cx = np.minimum(np.abs(cx), 9); cy = np.abs(hem - y0); a = np.maximum(cx, cy); q = np.minimum(cx, cy); cross = np.maximum(cross, ss(.0200, .0190, a) * ss(.0014, .0002, q - .0022 - .22 * a * (a > .004)))
    tops = np.interp(U[0], o['s'], o['top']); tops = np.array([tops[max(0, i - int(.09 * D)):i + int(.09 * D)].min() for i in range(N)], 'f4')[None]                 # whole badges only: none is cut by the collar
    keep = np.zeros(sh, 'f4')
    for y0 in (.205, .385, .565, .745, .925):
        keep = np.maximum(keep, (np.abs(hem - y0) < .088) * (tops > y0 + .095))
    em, bands, cord, cross = em * keep, bands * keep, cord * keep, cross * keep
    motif = np.clip(np.maximum.reduce([em, bands, cord, cross]), 0, 1); outl = np.clip(blur(motif, 2.2) * 2.4, 0, 1) * (1 - motif)
    trim = np.clip(np.maximum.reduce([bind, braid, scroll, dot]), 0, 1); neck = ss(.016, .0145, V - (h - np.interp(U[0], o['s'], o['top']))[None]) * (V > -.02); trim = np.maximum(trim, neck * (U < .70))
    # relief: twill, thread, puffed embroidery, soft creases
    yy, xx = np.mgrid[0:N, 0:N].astype('f4'); tw = np.abs(((xx + yy * .5) / 4.) % 1 - .5) * 2; th = np.abs((yy / 3.) % 1 - .5) * 2; weave = tw * .7 + th * .3; satin = np.abs(((xx * .35 + yy) / 3.2) % 1 - .5) * 2
    cr = noise(sh, 130, 45) * .0010 + noise(sh, 46, 46, (1, 1)) * .00030; emb = np.clip(motif + trim, 0, 1)
    H = cr + weave * .00022 * (1 - emb) + satin * .00028 * emb + .0012 * blur(motif, 1.6) + .0010 * blur(trim, 1.2) - .0004 * outl + n3 * .00005; rope = np.abs(((U * 1 / .010) + hem * 90) % 1 - .5) * 2; H = H + braid * rope * .0006 + bind * rope * .0006
    occ = np.clip(ao * 1.05, 0, 1); fade = noise(sh, 300, 47); low = ss(1.52, 1.12, pz + .05 * n1); under = ss(.02, .10, V) * 0
    mud = np.clip(low * ss(-.7, 1.4, n1 + .6 * n2) * .85 + ss(.030, .0, hem + .012 * n2) * .45 + ss(1.6, 2.8, n1 + .3 * n2) * .2, 0, 1); spl = cells(sh, 15, 49); mud = np.maximum(mud, ss(.24, .16, spl[0] / (.4 + spl[2])) * (spl[2] > .55) * low * .8)
    fray = ss(.010, .0, hem + .004 * n2)
    rough = np.clip(.88 - .16 * trim - .10 * motif + .05 * n2 + .06 * mud, .5, .98); x = U; y = hem; used = (hem > -.012) & (U < w + .02) & (V > h - np.interp(U[0], o['s'], o['top'])[None] - .03)               # the rest is left flat: it costs nothing
    save_orm(np.where(used, occ, 1), np.where(used, rough, .9), np.where(used, .25 * trim * (1 - mud), 0), f'{out}/cloth_orm.png', 1024); normal_png(np.where(used, H, 0), D, f'{out}/cloth_normal.png', size=1024)
    for key, L in LIVERIES.items():
        if only and key not in only:
            continue
        c = L['cloth']; a, b, g, rb = [srgb(c[q]) for q in ('field', 'second', 'thread', 'ribbon')]; pat = c['pattern']; F = np.zeros(sh, 'f4')
        if pat == 'damask':                                                                   # tone-on-tone ogee
            F = ss(.10, .16, np.abs(np.sin(np.pi * x / DAG + .9 * np.sin(2 * np.pi * y / .18)))) ; F = 1 - F
        elif pat == 'lozenge':
            F = (((np.floor((x / DAG + (y - .13) / .18)) + np.floor((x / DAG - (y - .13) / .18))) % 2) == 0) * 1.
        elif pat == 'paly':
            F = (np.floor(x / DAG + .5 * 0) % 2 == 1) * 1.
        elif pat == 'bendy':
            F = ss(.115, .105, np.abs(((x + y * .7) / DAG) % 1 - .5) * 1.) * 1.
        elif pat == 'lattice':
            p, q = (x / DAG + y / .18) % 1 - .5, (x / DAG - y / .18) % 1 - .5; F = np.maximum(line(p, .05, .02), line(q, .05, .02))
        F = np.clip(F, 0, 1) * (hem > .126)
        col = lerp(np.broadcast_to(a, sh + (3,)), b, F[..., None]); col = lerp(col, rb, ((ribbon + (hem < .0615)) > .5)[..., None] * 1.)
        col = col * (1 + .13 * n1 + .07 * n2 + .05 * fade + .05 * n3)[..., None] * (.82 + .24 * weave * (1 - emb) + .20 * emb)[..., None]
        col = lerp(col, a * .30, (outl * .75)[..., None]); gt = g * (.62 + .52 * satin)[..., None] * (1 + .12 * n2)[..., None]; col = lerp(col, gt, np.clip(motif + trim, 0, 1)[..., None]); col = lerp(col, gt * .52, (bands * .8)[..., None])
        col = lerp(col, col * .5 + .10 * col.mean(-1, keepdims=True), (.35 * fray)[..., None]); wearh = ss(.6, 2.2, n2 + n1 * .3)[..., None]; col = lerp(col, col * 1.18 + .012, wearh * .5)
        col = lerp(col, srgb('#5b4a37') * (.75 + .25 * n2)[..., None], (mud * .66)[..., None]); col *= (.45 + .55 * ss(.05, .85, ao))[..., None]
        col = np.where(used[..., None], col, a); save_rgb(col.astype('f4'), f'{out}/cloth_{key}.png')
    done()


if __name__ == '__main__':
    main(*sys.argv[1:4], sys.argv[4].split(',') if len(sys.argv) > 4 else None)
