"""Coats of wild horses, and the same animals under the harness: python3 coats.py <bake dir> <out dir> <coat,...>
Painted by position on the bare horse (bake.py on a wild.py scene), so no shadow of a plate is in them. Left and right are different places of the texture: a sock or a blaze may be on one side only.
COATS: `base` one of the grounds below; `legs` how high the white goes in metres (left fore, right fore, left hind, right hind); `face` a list of star, stripe, blaze, snip."""
import sys

import numpy as np

from paint_coat import N, fur, spots, vfrac, vnoise
from paintlib import Image, done, srgb, ss, to_srgb, up2, write

COATS = {
    'bay': dict(base='bay'), 'black': dict(base='black'), 'grey': dict(base='grey'), 'chestnut': dict(base='chestnut', legs=(.35, .33, .36, .34)), 'cream': dict(base='cream'),
    'bay_stripe': dict(base='bay', legs=(0, 0, .36, .48), face=['stripe'], seed=3), 'black_blaze': dict(base='black', legs=(.44, .34, .56, .52), face=['blaze'], seed=4),
    'chestnut_blaze': dict(base='sorrel', legs=(.36, .52, .60, .57), face=['blaze'], seed=5), 'dun': dict(base='dun', seed=6), 'white': dict(base='white', seed=7), 'roan': dict(base='roan', face=['star'], seed=8),
    'pinto': dict(base='bay', legs=(.80, .80, .95, .95), face=['stripe'], patches=.50, seed=9), 'pinto_black': dict(base='black', legs=(.80, .80, .95, .95), face=['blaze'], patches=.54, seed=12), 'spotted': dict(base='chestnut_dark', blanket=True, face=['star'], seed=11),
}
POLL = np.array([0, -1.565, 2.575]); NOSE = np.array([0, -2.035, 2.215]); HX = (NOSE - POLL) / np.linalg.norm(NOSE - POLL); HN = np.array([0, HX[2], -HX[1]]); HN = HN if HN[1] < 0 else -HN          # along the face and out of it (tack.py)
WHITE = '#e4ddd2'


class Horse:
    """The bare horse as pictures: places, normals, shade and everything the grounds share."""

    def __init__(self, bake):
        P = self.P = up2(np.load(f'{bake}/coat_pos.npy'), N); nr = self.nr = up2(np.load(f'{bake}/coat_nrm.npy'), N); self.ao = up2(np.load(f'{bake}/coat_ao.npy'), N); x, y, z = self.x, self.y, self.z = [P[..., k] for k in range(3)]; ax = self.ax = np.abs(x); up = self.up = nr[..., 2]; self.hide = np.abs(P).sum(-1) > .01
        self.f1 = fur(P, 3, 11); self.f2 = fur(P + .001, 4, 5); self.big = vfrac(P, .45, 1); self.mid = vfrac(P, .13, 5); self.fine = vfrac(P, .035, 9, 3); mid = self.mid
        self.knee = ss(.95, .55, z + .20 * (mid - .5)); self.low = ss(.62, .40, z + .12 * (mid - .5)); self.sock = ss(.40, .34, z + .10 * (self.fine - .5) + .10 * (mid - .5)); self.muz = ss(-1.84, -2.00, y + .05 * (mid - .5)); self.ear = ss(2.66, 2.80, z); self.topl = ss(.45, .95, up) * ss(1.5, 1.8, z); self.belly = ss(-.15, -.85, up) * ss(1.0, 1.25, z)
        self.eye = np.exp(-(((ax - .105) ** 2 + (y + 1.74) ** 2 + (z - 2.455) ** 2) / .062 ** 2)); neck = ss(-.66, -.80, y); self.crest = ss(.055, .015, ax) * ss(.45, .8, up) * neck; self.dock = np.maximum(ss(.90, .97, y) * ss(1.30, 1.45, z) * ss(.075, .050, ax), ss(.80, .88, y) * ss(.060, .038, ax) * ss(1.92, 1.98, z))
        # Where the hair is light: only the tail's own skin has its colour. Below its root, between the thighs, the skin is dark and bare: the tail lifts at a canter, and a light strip shows from afar.
        tail = np.maximum(ss(1.87, 1.96, z), ss(.99, 1.03, y))
        self.root = self.dock * tail; self.under = ss(.86, .97, y) * ss(1.30, 1.60, z) * ss(.085, .030, ax) * (1 - tail)
        self.body = ss(1.02, 1.25, z) * ss(-1.75, -1.35, y); self.head = ss(-1.45, -1.60, y) * ss(1.9, 2.1, z); self.inner = ss(.02, -.55, nr[..., 0] * np.sign(x)) * ss(1.50, 1.30, z)
        W = P + .034 * (np.stack([vnoise(P, .055, 81), vnoise(P, .055, 82), vnoise(P, .055, 83)], -1) - .5) + .012 * (np.stack([vnoise(P, .016, 84), vnoise(P, .016, 85), vnoise(P, .016, 86)], -1) - .5); d, v = spots(W, .058, 21); self.d, self.v = d, v
        where = self.body * np.clip(ss(.35, .65, self.big + .10) * .8 + .5 * ss(1.95, 1.35, z), 0, 1); self.dap = ss(.70, .22, d) * ss(.02, .35, v + .4 * (self.big - .3)) * where; self.net = ss(.34, .74, d) * where
        self.curve = self.curvature()

    def curvature(self):
        """Where muscles stand out (above 0) and the grooves between them (below), about -1 to 1."""
        P, nr = self.P[::2, ::2], self.nr[::2, ::2]; ok = self.hide[::2, ::2]; k = 0
        for a in (0, 1):
            dp = np.gradient(P, axis=a); dn = np.gradient(nr, axis=a); q = (dn * dp).sum(-1) / np.maximum((dp * dp).sum(-1), 1e-9); jump = (dp * dp).sum(-1) > .02 ** 2; k = k + np.where(jump | ~ok, 0, np.clip(q, -60, 60))
        from paintlib import blur
        w = blur(ok.astype('f4'), 4.) + 1e-3; k = blur(k.astype('f4'), 4.) / w; k = np.clip(k / 11., -1, 1); return up2(k.astype('f4'), N)


H_ = lambda c: srgb(c)[None, None]
mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]


def ground(k, h):
    """The coat itself, before the white."""
    big, mid, body = h.big, h.mid, h.body
    if k == 'bay':
        c = mix(H_('#4d2714'), H_('#63341b'), big); c = mix(c, H_('#34180d'), h.topl * .60 + .28 * ss(.5, .72, mid)); c = mix(c, H_('#74492b'), h.belly * .55 + h.inner * .35); c = mix(c, H_('#7a4527'), h.dap * .16); c = mix(c, H_('#3a1c10'), h.net * .08)
        c = mix(c, H_('#17110f'), np.maximum.reduce([ss(.98, .55, h.z + .24 * (mid - .5)), h.muz * .92, h.ear * .75, h.crest * .8, h.dock])); return mix(c, H_('#7f583b'), np.exp(-((h.y + 1.87) / .05) ** 2) * ss(-1.7, -1.8, h.y) * .34 + h.eye * .12)
    if k == 'black':
        c = mix(H_('#151318'), H_('#221d21'), big); c = mix(c, H_('#38281f'), h.belly * .45 + h.inner * .35 + .42 * ss(.52, .75, mid) * body); c = mix(c, H_('#26262e'), h.dap * .28); c = mix(c, H_('#0d0c0f'), np.maximum(h.knee * .9, h.dock)); return mix(c, H_('#2f2421'), h.muz * .55)
    if k == 'grey':
        c = mix(H_('#777b82'), H_('#94979c'), big); rear = .85 + .15 * ss(-.75, -.35, h.y); c = mix(c, H_('#5e6269'), h.net * .52 * rear); c = mix(c, H_('#adafb3'), h.dap * .58 * (.96 + .04 * ss(-.75, -.35, h.y))); c = mix(c, H_('#abadaf'), ss(-1.35, -1.6, h.y) * ss(1.9, 2.1, h.z) * .75); c = mix(c, H_('#4a4c53'), h.topl * .25); c = mix(c, H_('#33343a'), h.knee * .92); c = mix(c, H_('#8b8d92'), h.sock * .55)
        c = mix(c, H_('#2c2a2c'), h.muz + h.eye * .8 + h.ear * .5); return mix(c, H_('#8a8c92'), h.dock)
    if k in ('chestnut', 'sorrel', 'chestnut_dark'):
        a, b, dark, pale, dock = {'chestnut': ('#6b3317', '#864a24', '#4f2511', '#a8754a', '#c79b62'), 'sorrel': ('#7d4522', '#9a6036', '#603218', '#c0966a', '#d6b988'), 'chestnut_dark': ('#4a2415', '#64331d', '#34170d', '#85553a', '#2c1610')}[k]
        c = mix(H_(a), H_(b), big); c = mix(c, H_(dark), h.topl * .50 + .28 * ss(.52, .72, mid)); c = mix(c, H_(pale), h.belly * .6 + h.inner * .35); c = mix(c, H_(b), h.dap * .28); c = mix(c, H_(dark), h.low * .4 + h.net * .15); c = mix(c, H_('#54301f'), h.muz * .65); return mix(mix(c, H_(dark), h.under * .75), H_(dock), h.root)
    if k == 'dun':                                                                    # the coat of the first wild horses: a dark line down the back, barred legs, a dark mask
        c = mix(H_('#a07a4a'), H_('#b99562'), big); c = mix(c, H_('#8a6539'), .35 * ss(.5, .72, mid) + h.net * .16); c = mix(c, H_('#d8c098'), h.belly * .75 + h.inner * .5); c = mix(c, H_('#6d5236'), h.head * .45 * ss(.3, .7, mid + .2)); dark = '#1d1613'
        bars = ss(.15, .7, np.sin(h.z * 105 + 5 * (vnoise(h.P, .12, 41) - .5) + 1.1 * np.sin(h.y * 30))) * ss(.72, .84, h.z) * ss(1.22, 1.02, h.z); line = ss(.034, .016, h.ax + .014 * (h.fine - .5)) * ss(.55, .85, h.up) * ss(-.70, -.55, h.y); cross = np.exp(-((h.y + .60 + .10 * (h.z - 1.9)) / .024) ** 2) * ss(1.62, 1.86, h.z + .1 * (mid - .5))
        c = mix(c, H_(dark), np.maximum.reduce([ss(.90, .62, h.z + .20 * (mid - .5)) * .95, bars * .36, line * .92, cross * .45, h.muz * .85, h.ear * .8, h.crest, h.dock])); return mix(c, H_('#cbb088'), np.exp(-((h.y + 1.87) / .05) ** 2) * ss(-1.7, -1.8, h.y) * .4)
    if k == 'white':                                                                  # an old grey: nearly white, with specks
        c = mix(H_('#bdbab4'), H_('#d3d0c9'), big); c = mix(c, H_('#a5a39f'), h.net * .22 + .20 * ss(.55, .75, mid)); c = mix(c, H_('#8f9095'), ss(.95, .45, h.z + .2 * (mid - .5)) * .55); s, v = spots(h.P + .004 * (vnoise(h.P, .01, 5) - .5)[..., None], .021, 33); c = mix(c, H_('#6a5146'), ss(.34, .18, s) * ss(.50, .62, v) * h.hide * (.35 + .5 * h.big))
        return mix(c, H_('#4a4549'), np.maximum(h.muz * .85, h.eye * .6))
    if k == 'roan':                                                                   # dark with white hairs all through the body, head and legs without
        c = mix(H_('#2c2a30'), H_('#3a363b'), big); hair = np.clip(.52 + .30 * h.f1 + .8 * (h.fine - .5) + .5 * (mid - .5), 0, 1); on = h.body * ss(1.05, 1.32, h.z + .12 * (mid - .5)) * ss(-1.52, -1.20, h.y + .10 * (mid - .5)); c = mix(c, H_('#9fa1a8'), hair * on * .85); c = mix(c, H_('#121115'), np.maximum(h.knee, h.dock)); return mix(c, H_('#1a1719'), np.maximum(h.muz * .8, h.crest))
    c = mix(H_('#c9aa7a'), H_('#d8c096'), big); c = mix(c, H_('#b48f5c'), h.topl * .40 + h.net * .14); c = mix(c, H_('#e6d8bd'), h.belly * .7 + h.dap * .35 + h.inner * .3); c = mix(c, H_('#a98a62'), h.low * .35); c = mix(c, H_('#e2d6c0'), h.sock * .7); c = mix(c, H_('#9b7566'), h.muz * .85 + h.eye * .45); return mix(mix(c, H_('#9b7566'), h.under * .60), H_('#e9ddc4'), h.root)


def white(h, look):
    """Where the coat is white, 0 to 1, with hair at its edge."""
    r = np.random.default_rng(look.get('seed', 1)); rag = .030 * (h.fine - .5) * 2 + .010 * h.f1 + .05 * (h.mid - .5); w = np.zeros_like(h.x); fore = h.y < -.2; side = h.x > 0
    for on, high in zip((fore & side, fore & ~side, ~fore & side, ~fore & ~side), look.get('legs', (0, 0, 0, 0))):
        if high:
            ph = r.uniform(0, 6.3); wavy = .035 * np.sin(np.arctan2(h.x - np.where(side, .23, -.23), h.y - np.where(fore, -.85, 1.05)) + ph) * min(1, high / .4); w = np.maximum(w, on * ss(.014, -.014, h.z - high + wavy + rag) * (h.z < 1.6))
    Q = h.P - POLL; l = Q @ HX; out = Q @ HN; face = h.head * ss(.10, .35, h.nr @ HN) * ss(-.05, .02, out + .02); off = r.uniform(-.012, .012); rag = rag * .55
    for m in look.get('face', []):
        if m == 'star':
            u = np.hypot((h.x - off) / .036, (l - .150) / .050) + .35 * np.sin(np.arctan2(l - .150, h.x - off) * 4 + r.uniform(0, 6)) * .35; f = ss(1.10, .84, u + rag * 14)
        elif m == 'snip':
            u = np.hypot((h.x + off * 1.5) / .022, (l - .565) / .050); f = ss(1.10, .84, u + rag * 14)
        else:
            half = np.interp(l, [.03, .10, .16, .30, .46, .58, .64], [0, .034, .042, .030, .030, .044, .050] if m == 'blaze' else [0, .018, .026, .012, .009, .006, 0]) * r.uniform(.9, 1.2); mid = off + .010 * np.sin(l * 11 + r.uniform(0, 6)); f = ss(.006, -.006, np.abs(h.x - mid) - half + rag * .5) * (half > 0)
        w = np.maximum(w, f * face)
    if look.get('patches'):                                                          # large smooth fields that cross the back; head and breast stay dark
        q = h.P * [1.0, 1.0, .72] + .22 * (np.stack([vnoise(h.P, .5, 91 + look['seed']), vnoise(h.P, .5, 92 + look['seed']), vnoise(h.P, .5, 93 + look['seed'])], -1) - .5); n = .72 * vnoise(q, .62, 50 + look['seed']) + .28 * vnoise(q, .27, 60 + look['seed']); n = n + .16 * ss(1.35, 1.0, h.z) - .8 * h.head - .25 * ss(-.95, -1.25, h.y) * ss(1.9, 1.6, h.z)
        w = np.maximum(w, ss(-.012, .012, n - (1 - look['patches']) + rag * .30))
    if look.get('blanket'):
        n = ss(-.10, .55, h.y + .55 * (h.mid - .5) + .35 * (h.big - .5)) * ss(1.30, 1.62, h.z + .25 * (h.mid - .5)); s, v = spots(h.P + .02 * (np.stack([vnoise(h.P, .05, 7), vnoise(h.P, .05, 8), vnoise(h.P, .05, 9)], -1) - .5), .105, 71); spot = ss(.42, .34, s + rag * 2) * ss(.30, .36, v); w = np.maximum(w, ss(.42, .58, n + rag * 1.5) * (1 - spot))
    return w


def paint(h, look):
    k = look['base']; c = ground(k, h); w = white(h, look); f = .15 if k in ('black', 'bay', 'chestnut_dark', 'roan') else .10
    halo = np.clip(4 * w * (1 - w), 0, 1); c = mix(c, H_(WHITE) * (1 - .10 * (h.mid - .5))[..., None], w); c = mix(c, H_('#8d7f78'), halo * .25)
    pink = w * np.maximum(h.muz * ss(-1.94, -2.02, h.y), 0); c = mix(c, H_('#c79a8c'), pink * .75)
    c = c * (1 + .16 * h.curve * (1 - .5 * w))[..., None]                                     # muscles catch the light, grooves keep the dirt
    c = c * (1 + f * h.f1 + .5 * f * h.f2 + .20 * (h.fine - .5) + .16 * (h.mid - .5))[..., None] + (.004 * np.maximum(h.f1, 0))[..., None]
    dust = ss(.62, .06, h.z + .16 * (h.mid - .5)) * ss(.35, .75, h.fine * .5 + h.mid * .5 + .10) * .62 + .11 * ss(.9, .4, h.z) + .16 * h.topl * ss(.45, .75, h.mid) + .10 * h.body * ss(.55, .8, h.fine * .5 + h.big * .5); c = mix(c, H_('#6f5a42') * (.8 + .4 * h.fine)[..., None], dust * .75)
    c = c * (.38 + .62 * ss(.02, .85, h.ao))[..., None]; return np.clip(np.where(h.hide[..., None], c, c[h.hide].mean(0)), 0, 1).astype('f4')


def save(c, path, step=3):
    """Colours in steps of `step`: with the hair's own grain nobody sees it, the game compresses to coarser ones, and the file is a third smaller."""
    a = np.round(to_srgb(c) * 255 / step) * step; write(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), path)


if __name__ == '__main__':
    bake, out, what = sys.argv[1:4]; h = Horse(bake)
    for key in (COATS if what == 'all' else what.split(',')):
        save(paint(h, COATS[key]), f'{out}/coat_{key}.png'); print('COAT', key, flush=True)
    done()
