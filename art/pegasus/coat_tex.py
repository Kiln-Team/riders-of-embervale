# SPDX-License-Identifier: MIT
"""Coat and cloth of the pegasus, painted with the horse's own tools: python3 coat_tex.py <atlas.json> <bake dir> <scratch dir> coat|cloth [livery,...]
or, for the coat of a wild one, python3 coat_tex.py <bake dir of the bare horse> <bake dir> <scratch dir> wild
The bake (positions, normals, shade) comes from the horse's art/model/bake.py. Relief, weave and metal are the horse's; only the colours are new."""
import os
import shutil
import sys

import numpy as np

import horsekit

horsekit.scripts('model')
from coats import LIVERIES


def coat(bake, out, keys):
    from paint_coat import N, fur, spots, vfrac, vnoise
    from paintlib import save_rgb, srgb, ss, up2, done
    P = up2(np.load(f'{bake}/coat_pos.npy'), N); nr = up2(np.load(f'{bake}/coat_nrm.npy'), N); ao = up2(np.load(f'{bake}/coat_ao.npy'), N); f1 = fur(P, 3, 11); x, y, z = [P[..., k] for k in range(3)]; ax = np.abs(x); up = nr[..., 2]; hide = np.abs(P).sum(-1) > .01
    big = vfrac(P, .45, 1); mid = vfrac(P, .13, 5); fine = vfrac(P, .035, 9, 3); H = lambda c: srgb(c)[None, None]; mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
    knee = ss(.95, .45, z + .20 * (mid - .5)); muz = ss(-1.86, -2.02, y + .05 * (mid - .5)); ear = ss(2.68, 2.80, z); eye = np.exp(-(((ax - .105) ** 2 + (y + 1.74) ** 2 + (z - 2.455) ** 2) / .055 ** 2)); belly = ss(-.15, -.85, up) * ss(1., 1.25, z); tail = ss(.90, .97, y) * ss(1.30, 1.45, z) * ss(.075, .050, ax); body = ss(.98, 1.28, z) * ss(-1.80, -1.40, y)
    W = P + .034 * (np.stack([vnoise(P, .055, 81), vnoise(P, .055, 82), vnoise(P, .055, 83)], -1) - .5) + .012 * (np.stack([vnoise(P, .016, 84), vnoise(P, .016, 85), vnoise(P, .016, 86)], -1) - .5); d, dv = spots(W, .060, 21); spot = ss(.70, .22, d) * ss(.02, .35, dv + .4 * (big - .3)); net = ss(.34, .74, d)
    where = body * np.clip(ss(.35, .65, big + .10) * .8 + .5 * ss(1.95, 1.35, z), 0, 1)                         # strongest low on the barrel, on shoulder and haunch
    for key in keys:
        c = mix(H('#cbcbcc'), H('#e4e2de'), big); c = mix(c, H('#8b919c'), net * where * .92); c = mix(c, H('#f0eeea'), spot * body * .55); c = mix(c, H('#a3a8b1'), knee * .62 + .22 * ss(.5, .75, mid) * body); c = mix(c, H('#ccced2'), belly * .6); c = mix(c, H('#f3f1ed'), ss(-1.25, -1.55, y) * ss(1.9, 2.1, z) * .6)
        c = mix(c, H('#8d8085'), muz * .72); c = mix(c, H('#77727a'), eye * .60); c = mix(c, H('#9a9ba3'), ear * .55); c = mix(c, H('#f1eee8'), tail)
        c = c * (1 + .075 * f1 + .14 * (fine - .5) + .12 * (mid - .5))[..., None]; dust = ss(.42, .05, z + .12 * (mid - .5)) * ss(.35, .75, fine * .5 + mid * .5 + .10) * .40; c = mix(c, H('#8a7a66') * (.8 + .4 * fine)[..., None], dust)
        c = c * (.42 + .58 * ss(.02, .85, ao))[..., None]; c = np.where(hide[..., None], c, c[hide].mean(0)); save_rgb(np.clip(c, 0, 1).astype('f4'), f'{out}/coat_{key}.png')
    done()


def wild(bake, under, out, keys):
    """The coat of one that has never worn anything (wild.py): the same horse, whiter, its dapples a breath of silver, and no shade of bridle or plates on it. The bake of places and normals is the armoured horse's, so that every dapple stays
    where a tamed one has it; `under` is a bake of the bare body, for its shade. Round the root of each wing the hair goes over into down: rows of small plumes, painted, where the first real ones grow (wild.py: PLUMES)."""
    from paint_coat import N, fur, spots, vfrac, vnoise
    from paintlib import save_rgb, srgb, ss, up2, done
    P = up2(np.load(f'{bake}/coat_pos.npy'), N); nr = up2(np.load(f'{bake}/coat_nrm.npy'), N); ao = up2(np.load(f'{under}/coat_ao.npy'), N); f1 = fur(P, 3, 11); x, y, z = [P[..., k] for k in range(3)]; ax = np.abs(x); up = nr[..., 2]; hide = np.abs(P).sum(-1) > .01
    big = vfrac(P, .45, 1); mid = vfrac(P, .13, 5); fine = vfrac(P, .035, 9, 3); H = lambda c: srgb(c)[None, None]; mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
    knee = ss(.95, .45, z + .20 * (mid - .5)); muz = ss(-1.86, -2.02, y + .05 * (mid - .5)); ear = ss(2.68, 2.80, z); eye = np.exp(-(((ax - .105) ** 2 + (y + 1.74) ** 2 + (z - 2.455) ** 2) / .055 ** 2)); belly = ss(-.15, -.85, up) * ss(1., 1.25, z); tail = ss(.90, .97, y) * ss(1.30, 1.45, z) * ss(.075, .050, ax)
    body = ss(.86, 1.42, z + .16 * (mid - .5)) * ss(-1.62, -.95, y + .18 * (mid - .5))                         # runs out softly up the neck and down the legs
    W = P + .034 * (np.stack([vnoise(P, .055, 81), vnoise(P, .055, 82), vnoise(P, .055, 83)], -1) - .5) + .012 * (np.stack([vnoise(P, .016, 84), vnoise(P, .016, 85), vnoise(P, .016, 86)], -1) - .5); d, dv = spots(W, .060, 21); spot = ss(.70, .22, d) * ss(.02, .35, dv + .4 * (big - .3)); net = ss(.30, .80, d)
    where = body * np.clip(.30 + .85 * np.exp(-((y - .62) / .34) ** 2) * ss(1.15, 1.45, z) + .45 * np.exp(-((y + .55) / .30) ** 2) * ss(1.95, 1.50, z) + .5 * (big - .5), 0, 1)      # haunch and shoulder
    sheen = vfrac(P, .60, 31, 2) - .5
    for key in keys:
        c = mix(H('#dcdad7'), H('#eae8e4'), big); c = mix(c, H('#949aa8'), net * where * .66); c = mix(c, H('#efedea'), spot * body * .60); c = mix(c, H('#b7bac4'), knee * (.40 + .30 * (mid - .5))); c = mix(c, H('#cfd1d7'), belly * .5)
        c = mix(c, H('#e9e2ea'), ss(.04, .22, sheen) * .45); c = mix(c, H('#dfe6ee'), ss(-.04, -.22, sheen) * .45)                            # mother of pearl: a little rose, a little blue
        c = mix(c, H('#8f8288'), muz * .78); c = mix(c, H('#5e5961'), eye * .72); c = mix(c, H('#a9a8b0'), ear * .50); c = mix(c, H('#f4f1ec'), tail)
        c = c * (1 + .060 * f1 + .11 * (fine - .5) + .08 * (mid - .5))[..., None]; dust = ss(.30, .03, z + .12 * (mid - .5)) * ss(.35, .75, fine * .5 + mid * .5 + .10) * .30; c = mix(c, H('#8a7a66') * (.8 + .4 * fine)[..., None], dust)
        r, plume = plumes(ax, -y, z, mid, ss); c = mix(c, H('#eceae6') * (.66 + .36 * plume)[..., None], r)
        c = c * (.46 + .54 * ss(.02, .85, ao))[..., None]; c = np.where(hide[..., None], c, c[hide].mean(0)); save_rgb(np.clip(c, 0, 1).astype('f4'), f'{out}/coat_{key}_wild.png')
    done(); hoof(keys)


def hoof(keys):
    """Its hooves are of pale horn: the horse's, with their own streaks and dirt, light where those are brown."""
    from PIL import Image
    from paintlib import srgb, ss, to_srgb
    a = np.asarray(Image.open(horsekit.picture('hoof_albedo')).convert('RGB')).astype('f4') / 255; lum = a @ np.array([.3, .59, .11], 'f4'); lo, hi = np.percentile(lum, [2, 98]); t = np.clip((lum - lo) / (hi - lo), 0, 1)[..., None]; c = srgb('#6f665f') + (srgb('#cfc7ba') - srgb('#6f665f')) * t ** .85; c = c * .93 + .07 * a ** 2.2
    for k in keys:
        Image.fromarray((to_srgb(c) * 255 + .5).astype('u1')).save(f'{horsekit.TEX}/hoof_{k}_wild.png', optimize=True)


def plumes(ax, ahead, height, mid, ss):
    """(how far the coat is down there, how light each place of a plume is): small rounded plumes in rows, one lying over the next like roof tiles, tips to the rear."""
    import wild as body
    u, v = body.flat(ax, height, ahead); far = body.reach(u, v); row = .030; col = .026; k = np.floor(-u / row); over = np.zeros_like(u); lit = np.zeros_like(u)
    for j in (1, 0):                                               # the row before lies on top
        i = k - j; s = (-u - i * row) / (row * 1.9); t = v / col + .5 * (i % 2); q = t - np.floor(t) - .5; edge = np.sqrt(np.maximum(1 - np.clip(s, 0, 1) ** 2.6, 0)) * .62; on = (np.abs(q) < edge) & (s < 1); tone = .52 + .48 * ss(1., .35, s) + .30 * ss(.86, 1., s) - .16 * np.abs(q) - .20 * np.exp(-(q / .035) ** 2) * (s < .8); lit = np.where(on, tone, lit); over = np.maximum(over, on)
    return ss(1.16, .80, far + .30 * (mid - .5)) * (.55 + .45 * over), np.clip(lit, .35, 1.1)


def cloth(aj, bake, out, keys):
    import liveries
    import paint_cloth
    liveries.LIVERIES.update(LIVERIES); paint_cloth.main(aj, bake, out, keys)


if __name__ == '__main__':
    aj, bake, out, what = sys.argv[1:5]; keys = sys.argv[5].split(',') if len(sys.argv) > 5 else list(LIVERIES); os.makedirs(out, exist_ok=True)
    wild(bake, aj, out, keys) if what == 'wild' else coat(bake, out, keys) if what == 'coat' else cloth(aj, bake, out, keys)
    for k in keys:
        n = f'coat_{k}_wild' if what == 'wild' else f'{what}_{k}'; shutil.copyfile(f'{out}/{n}.png', f'{horsekit.TEX}/{n}.png')
