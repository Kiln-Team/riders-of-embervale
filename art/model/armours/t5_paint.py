"""Frostfang's pictures: python3 armours/t5_paint.py <atlas.json> <bake dir> <out dir>"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *

C = {k: srgb(v) for k, v in dict(steel='#454c5a', facet='#9ba5b5', deep='#1a1e27', rime='#dfeaf4', violet='#7d1fc0', dark='#1b0838', pale='#dcc2ff', glow='#5a10a8', core='#c81cf0', bone='#cfc4ae', horn='#5d4c3b', wool='#7d1413', slate='#40536b', border='#437e8b', thread='#b9c9cf', bronze='#9b8562', ice='#a9cbe2', claw='#17120f').items()}


def even(c):
    """Colours in 128 steps instead of 256 (linear in and out): the file gets smaller, the eye sees no difference."""
    c = np.round(to_srgb(c) * 127.5) / 127.5; return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


SEAM = dict(lipL=(1580, 1904), mask=(1019, 1802), shellL=(779, 824), underL=(6, 1363))          # where in the noise each torn plate's seams are taken from, so that they stay the same however the picture is packed


def at(A, y, x):
    """A periodic picture at any place, smooth between its points."""
    n = len(A); i, j = np.floor(y), np.floor(x); a, b = y - i, x - j; i, j = i.astype(int), j.astype(int); g = lambda p, q: A[p % n, q % n]
    return (g(i, j) * (1 - b) + g(i, j + 1) * b) * (1 - a) + (g(i + 1, j) * (1 - b) + g(i + 1, j + 1) * b) * a


def main(aj, bake, out):
    A = json.load(open(aj)); a = A['armour']; N, D = a['px'], a['density']; sh = (N, N); os.makedirs(f'{out}/armour', exist_ok=True); L = lambda n: up2(np.load(f'{bake}/armour_{n}.npy').astype('f4'), N)
    ao, nrm, pos = L('ao'), L('nrm'), L('pos'); base, rough, metal, H, glow = np.zeros(sh + (3,), 'f4') + C['steel'], np.full(sh, .5, 'f4'), np.ones(sh, 'f4'), np.zeros(sh, 'f4'), np.zeros(sh + (3,), 'f4')
    n1, n2, n3 = fractal(sh, 220, 1), fractal(sh, 26, 2), noise(sh, 4, 3); scr = np.abs(noise(sh, 5, 4, (1, 22))); c1, c2, _ = cells(sh, 120, 5, 1.); vein = (c2 - c1) * (1 + .5 * np.clip(noise(sh, 160, 8), 0, 3)); c1, c2, _ = cells(sh, 150, 6, 1.); crack = (c2 - c1) + .16 * np.clip(noise(sh, 210, 9) + .25, 0, 3) + .02 * noise(sh, 12, 10)
    e = sum(np.abs(np.roll(nrm, 1, k) - np.roll(nrm, -1, k)).sum(-1) for k in (0, 1)); e = np.clip(blur(e, 1.6) * 1.5, 0, 1)                      # where one flat face meets the next
    for name, r in a['rect'].items():
        x, y, w, h = r[:4]; band = a['size'][name][2].get('band'); W_, H_ = a['size'][name][:2]; p = 6; s = (slice(max(0, y - p), min(N, y + h + p)), slice(0, N) if band else slice(max(0, x - p), min(N, x + w + p))); py, px = np.mgrid[s].astype('f4'); U, V = ((py - y) / D, (px - x) / D) if len(r) == 5 else ((px - x) / D, (py - y) / D); u, v = U / W_, V / H_; kind = a['size'][name][2].get('kind') or name; one = name.rstrip('0123456789'); q = lambda c: np.asarray(c, 'f4')
        a1, a2, a3, E, sc, vn = n1[s], n2[s], n3[s], e[s], scr[s], vein[s]; O = ao[s]
        if kind in ('steel', 'sh') or name in ('rim', 'burr'):
            shared = one == 'sh'; tone = nrm[s] @ q([.35, -.2, .5]); b = lerp(C['steel'], C['facet'], np.clip(.20 + .42 * tone + .10 * a1, 0, 1)[..., None]); b = lerp(b, C['deep'], (.55 * ss(.35, -.9, a1) * .6)[..., None]); ro = .40 + .07 * a2 + .05 * a1; wear = np.clip((E - .12) * (.95 + .35 * a2), 0, 1) * (.10 if one.startswith(('lip', 'socket')) else .30 if one in ('mask', 'shellL', 'shellR', 'underL', 'underR') else 1.25); b = lerp(b, q([.60, .65, .74]), np.clip(.80 * wear, 0, 1)[..., None]); ro = ro - .10 * wear; b = lerp(b, q([.40, .43, .48]), (.35 * ss(2.3, 3.2, sc))[..., None]); hh = .00025 * a2 + .0010 * wear - .0003 * ss(2.3, 3.2, sc)
            root = ss(.42, .0, v) if shared or one in ('snout',) else ss(.75, .35, O); up = np.clip(nrm[s][..., 2], 0, 1) if not shared else ss(.55, 1., v) * .5 + .15; frost = (.16 if one.startswith(('lip', 'socket')) else .24 if one == 'mask' else .62) * ss(.45, 1.5, .85 * up + .45 * wear + .34 * a1 + .16 * a2 - .10) * (.75 + .25 * np.clip(a3 * .5 + .5, 0, 1)); b = b * (1 - .55 * root)[..., None] if shared else b; b = lerp(b, C['rime'], (.80 * frost)[..., None]); me = 1 - .92 * frost; ro = lerp(ro, .82, frost); hh = hh + .0009 * frost * (1 + .4 * a3); gl = 0
            dim = (1 - .78 * ss(-.02, .03, pos[s][..., 0])) * .85 if name == 'mask' else dict(lipL=.20, lipR=.75, socket=.45).get(name, 1.); b = b * (dim[..., None] if name == 'mask' else dim)          # the face is darker than the rest, darkest where the seams glow
            if name in ('mask', 'shellL', 'lipL', 'underL'):                    # the seams that stone holds together
                k = at(crack, SEAM[name][1] + V * 802.46, SEAM[name][0] + U * 802.46); side = ss(-.01, .03, pos[s][..., 0]) if name == 'mask' else 1.; line_ = ss(.050, .024, k) * side; halo = ss(.24, .04, k) * side; b = lerp(b, C['violet'], line_[..., None]); b = lerp(b, C['pale'], (.7 * ss(.022, .004, k) * side)[..., None]); me = me * (1 - line_); ro = lerp(ro, .15, line_); hh = hh - .0016 * line_; gl = (line_ * 1.0)[..., None] * C['core'] + (.10 * halo)[..., None] * C['glow']
            if name in ('rim', 'burr'):
                b = lerp(b, C['bronze'] * (.75 + .25 * np.clip(1 + .4 * a2, 0, 2))[..., None], .85); ro = .42 + .08 * a2
            base[s], rough[s], metal[s], H[s], glow[s] = b, ro, me, hh, gl
        elif kind in ('cry', 'ice'):
            f6 = u * 6; col = np.floor(f6).clip(0, 5); fr = f6 - col; edge = ss(.11, .0, np.minimum(fr, 1 - fr)); t = np.array([.0, .55, .2, .8, .35, 1.])[((col + int(name[-1]) * 2) % 6).astype(int)]; frac = ss(.055, .0, vn) * (.4 + .6 * ss(.2, .6, v)); cloud = np.clip(.5 + .30 * a1 + .16 * a2, 0, 1)
            if kind == 'cry':
                b = lerp(C['dark'] * .7, srgb('#5a18a6'), np.clip(-.12 + .48 * v + .48 * t + .24 * cloud, 0, 1)[..., None]); b = lerp(b, C['pale'], np.clip(.62 * ss(.84, 1.02, v) + .58 * ss(.05, .0, np.minimum(fr, 1 - fr)) * ss(.05, .3, v) + .10 * frac * cloud, 0, .9)[..., None]); hot = ss(.62, .06, v) * (.30 + .70 * cloud) * (.40 + .60 * t); gl = C['core'] * (.80 * hot ** 1.3)[..., None] + C['glow'] * (.45 * ss(.35, .9, cloud) * t + .25 * frac * ss(1, .5, v))[..., None]; ro = .08 + .10 * cloud + .25 * ss(.12, .0, v)
            else:
                b = lerp(C['ice'] * .55, C['rime'], np.clip(.25 + .5 * cloud + .5 * edge + .3 * frac, 0, 1)[..., None]); gl = 0; ro = .10 + .15 * cloud
            base[s], rough[s], metal[s], H[s], glow[s] = b, ro, 0, .0006 * frac + .0003 * a2, gl
        elif name == 'marrow':
            base[s] = lerp(C['bone'] * .5, C['horn'], np.clip(.5 + .5 * a2, 0, 1)[..., None]); rough[s], metal[s] = .85, 0; H[s] = .0008 * a2
        elif name in ('antler', 'fang', 'claw'):
            g_ = np.clip(.5 + .5 * np.sin(v * 2 * math.pi * 7 + 2.2 * a1), 0, 1) if name == 'antler' else .5 + .2 * a2; c = {'antler': (C['bone'], C['horn']), 'fang': (C['bone'] * 1.12, C['horn']), 'claw': (C['claw'], C['horn'] * .8)}[name]; k = np.clip((.55 * (1 - g_) + .30 * ss(-.4, 1., a1) + .15 * a2) if name == 'antler' else .18 + .22 * a1 + .7 * ss(.055, .0, U) if name == 'fang' else .35 * ss(.3, 1.2, np.sin(v * 2 * math.pi * 9 + a1)) + .12 * a2, 0, 1); base[s] = lerp(c[0], c[1], k[..., None]); f_ = ss(.8, 1.6, a1 + .5 * a2) * (name == 'antler'); base[s] = lerp(base[s], C['rime'], (.7 * f_)[..., None]); rough[s] = .55 + .1 * a2 if name == 'antler' else .30 + .1 * a2; metal[s] = 0; H[s] = .0012 * g_ + .0004 * a2 if name == 'antler' else .0002 * a2
        elif name == 'wool':
            tw = .5 + .5 * np.sin((U / .010 + v * 3) * 2 * math.pi); base[s] = C['wool'] * (.45 + .7 * tw)[..., None]; rough[s], metal[s], H[s] = .95, 0, .0012 * tw
        elif name == 'bell':
            base[s] = C['bronze'] * (.9 + .25 * a2)[..., None]; rough[s], metal[s], H[s] = .32 + .08 * a2, 1, .0002 * a2
        elif kind == 'cloth':
            hem = np.array(a['size'][name][2]['hem']); up = np.interp(U.ravel(), np.linspace(0, W_, len(hem)), hem).reshape(U.shape) - V; weave = np.sin(U * 2 * math.pi / .0045) * np.sin(V * 2 * math.pi / .0045); b = lerp(srgb('#46505c'), srgb('#262d37'), ss(.02, .30, up)[..., None]) * (.72 + .07 * a1 + .07 * a2 + .06 * weave)[..., None]; bd = ss(.110, .107, V * 0 + up) * ss(.030, .033, up); z = np.abs(((U / .072) % 1) - .5) * 2; m_ = np.abs((up - .070) / .036); kn = np.minimum(np.abs(np.abs(z - m_) - .32), np.abs(np.maximum(z, m_) - .90)); kn = ss(.13, .06, kn) * (m_ < 1.02); b = lerp(b, C['border'] * (.55 + .1 * a2)[..., None], bd[..., None]); b = lerp(b, C['thread'] * (.75 + .2 * a3)[..., None], (kn * bd)[..., None]); lin_ = line(up - .110, .006, .002) + line(up - .031, .006, .002); b = lerp(b, C['thread'] * .8, lin_.clip(0, 1)[..., None]); fr = ss(.50, 1.5, 1.7 * ss(.13, .0, up) + (.16 * a1 + .22 * a2) * ss(.30, .10, up)); b = lerp(b, C['rime'], (.75 * fr)[..., None]); base[s], rough[s], metal[s], H[s] = b, .92, 0, .00025 * weave + .0008 * kn * bd + .0006 * fr
    unique = np.zeros(sh, 'f4')
    for name, r in a['rect'].items():
        if name in ('mask', 'shellL', 'shellR', 'lipL', 'lipR', 'underL', 'underR', 'cloth', 'snout', 'poll'):
            x, y, w, h = r[:4]; unique[max(0, y - 6):y + h + 6, max(0, x - 6):x + w + 6] = 1
    occ = lerp(1., ao, unique); base = base * lerp(1., .45 + .55 * occ, 1.)[..., None]; save_rgb(even(np.clip(base, 0, 1)) if FINAL else np.clip(base, 0, 1), f'{out}/armour/t5_main.png'); save_orm(occ, np.clip(rough, .06, 1), np.clip(metal, 0, 1), f'{out}/armour/t5_main_orm.png', 1024); normal_png(H, D, f'{out}/armour/t5_main_n.png'); save_rgb(np.clip(glow, 0, 1), f'{out}/armour/t5_main_glow.png', 1024); fur(A['soft'], out); eye(out); done(); print('PAINTED', D)


def eye(out):
    """The horse's eyes while it wears this: no white, no pupil, only an ember of cold light in the dark socket. Both eyes lie in the picture where the horse's own do."""
    n = 256; y, x = (np.mgrid[0:n, 0:n] + .5) / n; im = np.zeros((n, n, 3), 'f4') + srgb('#07040c')
    for cx, cy in ((.290, .716), (.707, .300)):
        r = np.hypot(x - cx, y - cy); c = srgb('#b02cff') * np.exp(-(r / .072) ** 2)[..., None] + srgb('#ead0ff') * (.9 * np.exp(-(r / .034) ** 2))[..., None]; im = lerp(im, np.clip(c, 0, 1), ss(.150, .105, r)[..., None])
    save_rgb(im, f'{out}/armour/t5_eye.png')


def fur(b, out):
    """Strands, drawn one by one from root to point; the picture's alpha cuts the locks out."""
    n, D = b['px'], b['density']; S = 3; col, al = Image.new('L', (n * S, n * S), 0), Image.new('L', (n * S, n * S), 0); dc, da = ImageDraw.Draw(col), ImageDraw.Draw(al); T = np.zeros((n, n), 'f4')
    for name, r in b['rect'].items():
        x, y, w, h = r[:4]; g = np.random.default_rng(int(name[-1]) + 40); turn = len(r) == 5; W, L = (h, w) if turn else (w, h); T[y:y + h, x:x + w] = np.linspace(0, 1, w)[None] if turn else np.linspace(0, 1, h)[:, None]; clumps = np.sort(g.uniform(.16, .84, 5)); reach = g.uniform(.66, .97, 5)
        S_ = []
        for k in range(260):
            c = int(np.argmin(np.abs(clumps - k / 260) + g.normal(0, .05, 5))); t = np.linspace(0, 1, 18); u = (k + g.uniform(0, 1)) / 260 * .90 + .05; e = np.clip(reach[c] * g.uniform(.72, 1.03), .3, .985); X = u + (clumps[c] - u) * .82 * t ** 1.4 + g.normal(0, .012) * t + .035 * np.sin(g.uniform(0, .8) + c + t * 4.5) * t; S_.append((X, t * e, g.uniform(.35, 1.), g.uniform(.7, 1.4)))
        S_.sort(key=lambda q: q[2] + g.uniform(-.4, .4))
        for X, Y, tone, wd in S_:
            for i in range(len(X) - 1):
                P = [((x + (Y[j] * L if turn else X[j] * W)) * S, (y + (X[j] * W if turn else Y[j] * L)) * S) for j in (i, i + 1)]; q = max(1, int(round(S * 2.6 * wd * W / 100 * (1 - .75 * (i / 17) ** 2)))); vv = tone * (.45 + .55 * min(1, i / 17 * 2.4)); dc.line(P, fill=int(150 * vv), width=q); dc.line(P, fill=int(255 * vv), width=max(1, q // 2)); da.line(P, fill=255, width=q)
    c, a = [np.asarray(i.resize((n, n), Image.LANCZOS), 'f4') / 255 for i in (col, al)]; ba, bc = blur(a, 5), blur(c, 5); c = np.where(a > .35, c / np.maximum(a, .35), bc / np.maximum(ba, .02)).clip(0, 1); root = srgb('#3d4653'); tip = srgb('#e6eaee'); k = np.clip(.06 + 1.0 * c ** 1.25 * (.22 + .78 * ss(.02, .60, T)), 0, 1)[..., None]; rgb = to_srgb(root * (1 - k) + tip * k); im = np.concatenate([rgb, np.clip(a * 1.4, 0, 1)[..., None]], -1); write(Image.fromarray((im * 255 + .5).astype('u1'), 'RGBA'), f'{out}/armour/t5_soft.png')


if __name__ == '__main__':
    main(*sys.argv[1:4])
