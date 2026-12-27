# SPDX-License-Identifier: MIT
"""python3 cords.py <work folder> <texture folder> [set ...]: writes the pictures of the game.
Without sets: the one picture all ropes wear (trap_cords) and the far net's mesh (trap_mesh). Four ropes lie side by side, each once round and four times as long as that; it repeats along them. The net's own is worn pale where v is 0: there its knots are (levels.py lays them so).
With sets: what levels.py has baked (<set>_albedo.npy ...) becomes PNG, and what no triangle covers is filled with what is beside it, so that nothing dark comes in from far away."""
import glob
import os
import sys
import numpy as np
from PIL import Image

W, T = sys.argv[1], sys.argv[2]; A = np.asarray; os.makedirs(T, exist_ok=True)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 1e-6, None) ** (1 / 2.4) - .055)
put = lambda name, a: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f'{T}/{name}.png', optimize=True)
step = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
mix = lambda f, a, b: a + (b - a) * f[..., None]


# ---------------------------------------------------------------------------------------------------------------- the ropes
def noise(h, w, cu, cv, octaves, seed, rough=.55):
    """Even from edge to edge, both ways. cu, cv: how many hills across and along."""
    g = np.random.default_rng(seed); out = np.zeros((h, w)); a = 1.; s = 0.
    for _ in range(octaves):
        G = g.random((cv, cu)); y, x = np.arange(h) * cv / h, np.arange(w) * cu / w; i, j = y.astype(int), x.astype(int); f, e = (q * q * (3 - 2 * q) for q in ((y - i)[:, None], (x - j)[None])); at = lambda a_, b_: G[(i + a_) % cv][:, (j + b_) % cu]
        out += a * ((at(0, 0) * (1 - e) + at(0, 1) * e) * (1 - f) + (at(1, 0) * (1 - e) + at(1, 1) * e) * f); s += a; a *= rough; cu, cv = min(cu * 2, w // 2), min(cv * 2, h // 2)
    return out / s


def normal(h, per=.5):
    """From heights in pixels. The rows go down, green goes up."""
    x = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * per; y = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * per; n = np.stack([-x, -y, np.ones_like(h)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5


def ropes(S=1024):
    w, h = S // 4, S; u, v = np.meshgrid((np.arange(w) + .5) / w, 1 - (np.arange(h) + .5) / h); k0 = w * .012 / .976; col, orm, nor = np.zeros((h, S, 3)), np.zeros((h, S, 3)), np.zeros((h, S, 3))
    looks = ((5, 4.25, (.012, .008, .006), (.098, .062, .042), (.215, .125, .074), .46), (3, 2.5, (.050, .030, .016), (.300, .205, .110), (.46, .35, .22), .55), (3, 2.5, (.030, .016, .008), (.235, .140, .066), (.42, .30, .17), .42))
    for c, (k, along, dark, light, pale, grease) in enumerate(looks):
        q = u * k + v * 4 * along; s = np.abs(np.sin(np.pi * q)) ** .5; hair = np.abs(np.sin(np.pi * (q * 7 + np.round(4 * 5) * v))); spot = noise(h, w, 3, 9, 5, 10 + c); dirt = noise(h, w, 5, 20, 5, 30 + c); fine = noise(h, w, 32, 128, 3, 50 + c); a = mix(step(s, .25, .80), A(dark), A(light)); a = mix(step(spot, .44, .64) * .6, a, A(light) * (.42, .38, .36)); a *= (.80 + .40 * fine)[..., None]
        rubbed = step(noise(h, w, 2, 7, 5, 70 + c), .56, .68) * step(s, .72, 1.) * .55
        if c == 0: near = np.minimum(v, 1 - v) * 4; ring = near + (dirt - .5) * .9; rubbed = np.maximum(rubbed * .7, step(ring, .62, .18) * step(s, .45, .92) * .85); deep = step(ring, .32, .0) * step(s, .80, .30) * .8
        else: deep = step(dirt, .56, .72) * .35
        a = mix(rubbed, a, A(pale)); a = mix(deep, a, A((.010, .006, .004))); at = slice(c * w, (c + 1) * w); col[:, at] = a; orm[:, at] = np.stack([.45 + .55 * step(s, .05, .75), np.clip(grease + spot * .18 + rubbed * .30 + (1 - s) * .15, 0, 1), np.zeros_like(s)], -1); thick = w / 2 / np.pi; x = 2 * (q % 1) - 1; laid = np.sqrt(np.clip(1 - .96 * x * x, 0, 1)); nor[:, at] = normal(laid * thick * (.46 if k == 3 else .30) + hair * .7 * laid + fine * 1.2)
    # the water reptile's leather: small shields, dark between them
    g = np.random.default_rng(5); nu, nv = 14, 56; P = (np.stack(np.meshgrid(np.arange(nu), np.arange(nv)), -1) + .5 + g.uniform(-.38, .38, (nv, nu, 2)) + (np.arange(nv) % 2 * .5)[:, None, None] * (1, 0)); tone = g.random((nv, nu)); x, y = u * nu, v * nv; ds, ts = [], []
    for dj in (-2, -1, 0, 1, 2):
        for di in (-2, -1, 0, 1, 2): j, i = np.floor(y).astype(int) + dj, np.floor(x).astype(int) + di; p = P[j % nv, i % nu] + np.stack([i - i % nu, j - j % nv], -1); ds.append(np.hypot(p[..., 0] - x, p[..., 1] - y)); ts.append(tone[j % nv, i % nu])
    ds, ts = np.stack(ds), np.stack(ts); o = np.argsort(ds, 0)[:2]; d = np.take_along_axis(ds, o, 0); rim = step(d[1] - d[0], .04, .42); t = np.take_along_axis(ts, o[:1], 0)[0]; spot = noise(h, w, 3, 12, 5, 9); a = mix(rim, A((.040, .013, .008)), mix(t, A((.120, .038, .022)), A((.225, .080, .044)))); a = mix(step(spot, .56, .70) * step(rim, .5, 1) * .5, a, A((.36, .19, .115))); a *= (.8 + .4 * noise(h, w, 32, 128, 3, 8))[..., None]; at = slice(3 * w, S); col[:, at] = a; orm[:, at] = np.stack([.5 + .5 * rim, .70 - .23 * rim + .15 * (spot - .5), np.zeros_like(rim)], -1); nor[:, at] = normal(rim * 3.6 + spot * 3)
    put('trap_cords_albedo', srgb(col)); put('trap_cords_orm', orm); put('trap_cords_normal', nor); return col


def mesh(col, S=256):
    """One mesh of the net as seen from far off: half a rope at each edge, a knot at each corner, nothing between them."""
    c = col[:, 8:248].mean((0, 1)); y, x = np.meshgrid(*[np.minimum(np.arange(S) + .5, S - np.arange(S) - .5) / S] * 2, indexing='ij'); a = np.maximum(step(np.minimum(x, y), .062, .050), step(np.hypot(x, y), .125, .105)); lit = .75 + .5 * noise(S, S, 8, 8, 4, 3); out = np.concatenate([srgb(c * lit[..., None]), a[..., None]], -1); put('trap_mesh_albedo', out)


# ---------------------------------------------------------------------------------------------------------------- what was baked
def filled(a):
    """What is empty takes the middle of what is beside it, from the nearest outwards."""
    rgb, k = a[..., :3], (a[..., 3] > .5).astype(np.float32); levels = [(rgb * k[..., None], k)]
    while levels[-1][1].shape[0] > 1: c, k = levels[-1]; n = len(k) // 2; levels.append((c.reshape(n, 2, n, 2, 3).sum((1, 3)), k.reshape(n, 2, n, 2).sum((1, 3))))
    up = None
    for c, k in reversed(levels):
        own = c / np.maximum(k, 1e-6)[..., None]; up = own if up is None else np.where((k > 0)[..., None], own, up.repeat(2, 0).repeat(2, 1))
    return up


WOOD, SHADE = ('trunk', 'pegs', 'stake'), np.array([.58, .55, .52])          # in the sculpt the wood's own rough relief takes light from it, on every side; a picture of that relief doesn't, so the colour has to


CLEAN, STEEL = ('toggle',), (np.array([.030, .062, .058]), np.array([1., .47, .84]))          # the one toggle all others are copies of lay in the mud: all would be grey. It gets the clean metal's colour, roughness and metal


def lies(pieces, s, size):
    """Where these pieces of this set lie on its picture, a little beyond their edges too."""
    from PIL import ImageDraw, ImageFilter
    d = np.load(f'{W}/uv-{s}.npz'); im = Image.new('L', (size, size)); w = ImageDraw.Draw(im)
    for n in d.files:
        if n.startswith(pieces): [w.polygon([(x, size - y) for x, y in t], fill=255) for t in (d[n] * size).tolist()]
    return np.asarray(im.filter(ImageFilter.MaxFilter(5)), np.float32)[..., None] / 255


def baked(s):
    done = {}
    for what in ('albedo', 'orm', 'normal', 'glow'):
        runs = sorted(glob.glob(f'{W}/{s}_{what}.*.npy'))
        if not runs: continue
        a = np.load(runs[0])
        for p in runs[1:]: q = np.load(p); a = np.where(q[..., 3:] > .5, q, a)          # each run has baked other pieces
        full = (a[..., 3] > .5).mean(); a = filled(a)
        if what == 'normal': a = a * 2 - 1; a = a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-6) * .5 + .5
        if what == 'glow': top = float(np.percentile(a.max(-1), 99.9)); a = a / top; done['glow at 1'] = round(top, 3)
        if what == 'orm' and a.shape[0] > 2048: n = a.shape[0] // 2; a = a.reshape(n, 2, n, 2, 3).mean((1, 3))
        if what == 'albedo': k = lies(WOOD, s, len(a)); a = a * (1 - k + k * SHADE)
        if what in ('albedo', 'orm'):
            k = lies(CLEAN, s, len(a)); own = a.mean(-1, keepdims=True); own = own / max(float((own * k).sum() / max(k.sum(), 1.)), 1e-6)
            a = a * (1 - k) + k * (STEEL[0] * own if what == 'albedo' else np.concatenate([a[..., :1], np.ones_like(a[..., 1:]) * STEEL[1][1:]], -1))
        put(f'trap_{s}_{what}', srgb(a) if what in ('albedo', 'glow') else a); done[what] = f'{a.shape[0]}, {full:.0%} covered, middle {a.reshape(-1, 3).mean(0).round(3).tolist()}'
    print(s, done, flush=True)


if __name__ == '__main__':
    if len(sys.argv) > 3: [baked(s) for s in sys.argv[3:]]
    else: mesh(ropes())
