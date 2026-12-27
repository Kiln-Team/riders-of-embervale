"""Coats: python3 paint_coat.py <bake dir> <old coat normal png> <out dir> <livery,...|normal>. Painted by position on the horse, so markings land where they belong."""
import sys

import numpy as np

from paintlib import *

N = 2048


def vnoise(P, scale, seed):
    """Value noise in space, 0..1, features of `scale` metres."""
    T = np.random.default_rng(seed).random((64, 64, 64)).astype('f4'); q = P / scale + 31.7; i = np.floor(q).astype(int); f = (q - i).astype('f4'); f = f * f * (3 - 2 * f); i &= 63; j = (i + 1) & 63; o = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                o = o + T[(j if a else i)[..., 0], (j if b else i)[..., 1], (j if c else i)[..., 2]] * (f[..., 0] if a else 1 - f[..., 0]) * (f[..., 1] if b else 1 - f[..., 1]) * (f[..., 2] if c else 1 - f[..., 2])
    return o


def vfrac(P, scale, seed, n=4):
    o = 0; a = 1; s = 0
    for k in range(n):
        o = o + a * vnoise(P, scale / 2 ** k, seed + k); s += a; a *= .55
    return o / s


def spots(P, size, seed):
    """Distance to the nearest random point in space (cells of `size` m) and its random value."""
    r = np.random.default_rng(seed); T = r.random((32, 32, 32, 4)).astype('f4'); q = (P / size + 40).astype('f4'); i = np.floor(q).astype(int); best = np.full(P.shape[:-1], 9, 'f4'); val = np.zeros(P.shape[:-1], 'f4')
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1):
                j = i + (a, b, c); t = T[j[..., 0] & 31, j[..., 1] & 31, j[..., 2] & 31]; d = ((j + t[..., :3] - q) ** 2).sum(-1); m = d < best; best = np.where(m, d, best); val = np.where(m, t[..., 3], val)
    return np.sqrt(best), val


def fur(P, seed, steps=9):
    """Hair strokes: white noise smeared along the way the coat lies (line integral convolution in the texture)."""
    x, y, z = [P[..., k] for k in range(3)]; leg = ss(1.25, 1.0, z); head = ss(-1.45, -1.62, y) * (1 - leg); neck = ss(-.75, -1.0, y) * (1 - head) * (1 - leg)
    F = np.stack([0 * x + .15 * np.sign(x), 1 - leg, -.45 * (1 - leg) - leg], -1); F = F * (1 - head)[..., None] + head[..., None] * np.array([0, -.78, -.6]); F = F * (1 - neck)[..., None] + neck[..., None] * np.array([0, .55, -.85])
    F += .35 * (np.stack([vnoise(P, .22, 71), vnoise(P, .22, 72), vnoise(P, .22, 73)], -1) - .5)
    du = np.gradient(P, axis=1); dv = np.gradient(P, axis=0); a = (F * du).sum(-1); b = (F * dv).sum(-1); E = (du * du).sum(-1) + 1e-9; G = (dv * dv).sum(-1) + 1e-9; M = (du * dv).sum(-1); det = np.maximum(E * G - M * M, 1e-14)
    vx = (a * G - b * M) / det; vy = (b * E - a * M) / det; L = np.hypot(vx, vy) + 1e-9; vx = (vx / L).astype('f4'); vy = (vy / L).astype('f4')
    W = np.random.default_rng(seed).random((N, N)).astype('f4'); out = W.copy(); Y, X = np.mgrid[0:N, 0:N].astype('f4')
    for s in (1, -1):
        px, py = X.copy(), Y.copy()
        for _ in range(steps):
            i, j = py.astype(int) & (N - 1), px.astype(int) & (N - 1); px += s * vx[i, j] * 1.15; py += s * vy[i, j] * 1.15; out += W[py.astype(int) & (N - 1), px.astype(int) & (N - 1)]
    out /= 2 * steps + 1; return np.clip((out - out.mean()) / out.std(), -2.6, 2.6)


def main(bake, old, out, what):
    P = up2(np.load(f'{bake}/coat_pos.npy'), N); nr = up2(np.load(f'{bake}/coat_nrm.npy'), N); ao = up2(np.load(f'{bake}/coat_ao.npy'), N); f1 = fur(P, 3, 11); f2 = fur(P + .001, 4, 5)
    x, y, z = [P[..., k] for k in range(3)]; ax = np.abs(x); up = nr[..., 2]; hide = np.abs(P).sum(-1) > .01
    big = vfrac(P, .45, 1); mid = vfrac(P, .13, 5); fine = vfrac(P, .035, 9, 3)
    if what == ['normal']:
        im = Image.open(old).convert('RGB').resize((N, N), Image.BOX); e = np.asarray(im, 'f4') / 255 * 2 - 1; H = f1 * .000075 + f2 * .00004 + (mid - .5) * .0012 + (fine - .5) * .0005
        veins = np.exp(-((vfrac(P * [1, 1, .55], .16, 60, 2) - .5) / .018) ** 2) * ss(1.05, .85, z) * ss(.55, .7, z); H = np.where(hide, H + veins * .0008, 0); e = np.where(hide[..., None], e, np.array([0, 0, 1.], 'f4'))
        normal_png(H, 720, f'{out}/coat_normal.png', extra=e, size=1024); done(); return
    front = y < -.2; knee = ss(.95, .55, z + .10 * (mid - .5) * 2); low = ss(.62, .40, z + .06 * (mid - .5) * 2); sock = ss(.40, .34, z + .10 * (fine - .5) + .10 * (mid - .5))
    muz = ss(-1.84, -2.00, y + .05 * (mid - .5)) ; earz = ss(2.66, 2.80, z); crest = ss(.10, .02, ax) * ss(.4, .8, up); topl = ss(.45, .95, up) * ss(1.5, 1.8, z); belly = ss(-.15, -.85, up) * ss(1.0, 1.25, z); eye = np.exp(-(((ax - .105) ** 2 + (y + 1.74) ** 2 + (z - 2.455) ** 2) / .062 ** 2)); tail = ss(.90, .97, y) * ss(1.30, 1.45, z) * ss(.075, .050, ax)
    W_ = P + .030 * (np.stack([vnoise(P, .05, 81), vnoise(P, .05, 82), vnoise(P, .05, 83)], -1) - .5) + .012 * (np.stack([vnoise(P, .016, 84), vnoise(P, .016, 85), vnoise(P, .016, 86)], -1) - .5); d1, dv = spots(W_, .050, 21); dap = ss(.66, .16, d1) * ss(.10, .45, dv + .5 * (big - .3)); ring = np.exp(-((d1 - .66) / .22) ** 2) * ss(.25, .6, big + .2); body = ss(1.02, 1.25, z) * ss(-1.75, -1.35, y)
    H_ = lambda c: srgb(c)[None, None]; mix = lambda a, b, t: a + (b - a) * t[..., None]
    for key in what:
        if key == 'bay':
            c = mix(H_('#4a2412'), H_('#5e3119'), big); c = mix(c, H_('#2c140b'), topl * .65 + .25 * ss(.5, .7, mid)); c = mix(c, H_('#6b4226'), belly * .55); c = mix(c, H_('#6e4024'), dap * body * .22 * ss(.35, .6, big)); blk = '#15100f'
            c = mix(c, H_(blk), np.clip(np.maximum.reduce([knee, muz, earz * .8, crest * .7, tail]), 0, 1)); c = mix(c, H_('#7d5a3c'), np.exp(-((y + 1.86) / .05) ** 2) * ss(-1.7, -1.8, y) * .35)
        elif key == 'black':
            c = mix(H_('#131217'), H_('#1d1a20'), big); c = mix(c, H_('#2b211f'), belly * .55 + .3 * ss(.55, .75, mid)); c = mix(c, H_('#26262f'), dap * body * .35); c = mix(c, H_('#0c0b0e'), np.clip(np.maximum(knee, tail), 0, 1)); c = mix(c, H_('#231c1c'), muz * .7)
        elif key == 'grey':
            c = mix(H_('#777b82'), H_('#94979c'), big); c = mix(c, H_('#62656c'), ring * body * .55); c = mix(c, H_('#b2b4b8'), dap * body * (.45 + .30 * dv)); c = mix(c, H_('#a9abad'), ss(-1.35, -1.6, y) * ss(1.9, 2.1, z) * .75); c = mix(c, H_('#45474e'), topl * .30)
            c = mix(c, H_('#33343a'), np.clip(knee * .92, 0, 1)); c = mix(c, H_('#8b8d92'), sock * .55); c = mix(c, H_('#2c2a2c'), np.clip(muz + eye * .8 + earz * .5, 0, 1)); c = mix(c, H_('#8a8c92'), tail)
        elif key == 'chestnut':
            c = mix(H_('#74330f'), H_('#93481a'), big); c = mix(c, H_('#56230b'), topl * .55 + .25 * ss(.52, .7, mid)); c = mix(c, H_('#b0703a'), belly * .6); c = mix(c, H_('#a65a27'), dap * body * .30); c = mix(c, H_('#64300f'), low * .5); c = mix(c, H_('#4a2517'), muz * .75); c = mix(c, H_('#d8cbb8'), sock * .95); c = mix(c, H_('#c79b62'), tail)
        else:
            c = mix(H_('#c9aa7a'), H_('#d8c096'), big); c = mix(c, H_('#b48f5c'), topl * .45); c = mix(c, H_('#e6d8bd'), belly * .7 + dap * body * .35); c = mix(c, H_('#a98a62'), low * .35); c = mix(c, H_('#e2d6c0'), sock * .7); c = mix(c, H_('#9b7566'), np.clip(muz * .85 + eye * .45, 0, 1)); c = mix(c, H_('#e9ddc4'), tail)
        lum = c.mean(-1, keepdims=True); k = .16 if key in ('black', 'bay') else .10
        c = c * (1 + k * f1 + .5 * k * f2 + .22 * (fine - .5) + .18 * (mid - .5))[..., None] + (.004 * np.maximum(f1, 0))[..., None]
        dust = ss(.52, .06, z + .12 * (mid - .5)) * ss(.35, .75, fine * .5 + mid * .5 + .10) * .60 + .10 * ss(.9, .4, z); c = mix(c, H_('#6b563f') * (.8 + .4 * fine)[..., None], np.clip(dust, 0, 1) * (.55 if key != 'cream' else .7))
        c = c * (.38 + .62 * ss(.02, .85, ao))[..., None]; c = np.where(hide[..., None], c, c[hide].mean(0)); save_rgb(np.clip(c, 0, 1).astype('f4'), f'{out}/coat_{key}.png')
    done()


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4].split(','))
