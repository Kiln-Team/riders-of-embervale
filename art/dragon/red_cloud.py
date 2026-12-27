"""red_cloud.py OUT.png : the clouds of the red sky of the last act (blocks/dragon.vfx.json, "dragon-red-sky"). Four torn banks of cloud, lit from below by a fire nobody sees.
Each is a real body of vapour, 512 x 512 x 80 pieces, made of round billows and noise; the light climbs into it from under it and is swallowed on its way, then one looks through it from the front.
Our own picture, made of nothing but numbers; it needs 2 GB and a few seconds. 1024 x 1024, two by two. The same seeds give the same picture."""
import sys, numpy as np
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
N, D = 512, 80; F = np.float32
def step(a, b, x): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)
def flat(rng, shape, cells_):
    """smooth noise, so many cells high, wide and deep; one direction after the other"""
    g = rng.random([c + 2 for c in cells_]).astype(F)
    for ax, (n, c) in enumerate(zip(shape, cells_)):
        t = np.arange(n) / n * c; i = t.astype(int); f = (t - i).astype(F); f = f * f * (3 - 2 * f); s = [1, 1, 1]; s[ax] = n; f = f.reshape(s); g = np.take(g, i, ax) * (1 - f) + np.take(g, i + 1, ax) * f
    return g
def torn_(rng, n, octaves, high=1.0):
    s, a, w = 0, 1., 0
    for _ in range(octaves): s = s + a * flat(rng, (N, N, D), (int(n * high), n, max(n * D // N, 1))); w += a; a *= .5; n *= 2
    return s / w
def cells(rng, x, y, z, n):
    """1 in the middle of a cell, 0 at its border: a round billow each"""
    g = rng.random((3, n, n, n)).astype(F); p = [x * n, y * n, z * n]; i = [np.floor(q).astype(np.int32) for q in p]; best = np.full(x.shape, 9, F)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1):
                j = [i[0] + a, i[1] + b, i[2] + c]; k = tuple(q % n for q in j); best = np.minimum(best, sum((j[m] + g[m][k] - p[m]) ** 2 for m in range(3)))
    return 1 - np.sqrt(np.minimum(best, 1))
RAMP = [(0, (15, 2, 4)), (.16, (40, 4, 6)), (.36, (92, 10, 8)), (.58, (158, 26, 10)), (.78, (218, 66, 18)), (.92, (250, 122, 42)), (1, (255, 172, 84))]
def bank(job):
    seed, wide, thin, torn = job; rng = np.random.default_rng(seed)
    y, x, z = np.meshgrid(*(np.arange(n, dtype=F) / N for n in (N, N, D)), indexing='ij'); h = (slice(None, None, 2),) * 3
    wx, wy = (torn_(rng, 3, 2)[h] - .5 for _ in (0, 1))
    u, v, w = x[h] + .20 * wx, y[h] + .20 * wy, z[h]
    billow = .62 * cells(rng, u, v * 1.15, w, 6) + .38 * cells(rng, u, v * 1.15, w, 14)
    r = np.sqrt(((u - .5) / wide) ** 2 + ((v - .52) / thin) ** 2 + ((w - D / N / 2) / (D / N * .62)) ** 2)
    big = np.ones((2, 2, 2), F); base = np.kron(1.0 - r + 1.15 * (billow - .42), big)[:N, :N, :D].astype(F)
    for ax in range(3): base = (np.roll(base, 1, ax) + 2 * base + np.roll(base, -1, ax)) / 4
    base += torn * (torn_(rng, 18, 4) - .5) + .55 * (torn_(rng, 5, 3, 1.6) - .5)
    edge = step(0, .12, np.minimum.reduce([x, y, 1 - x, 1 - y])); d = step(.02, .55, base) * edge
    below = np.cumsum(d[::-1], 0)[::-1] / N; light = .60 * np.exp(-26 * below) + .40 * np.exp(-6.5 * below)                    # what of the fire under it comes so far up
    a = 1 - np.exp(-d * 34 / N * 2.4); through = np.cumprod(1 - a, 2); before = np.concatenate([np.ones((N, N, 1), F), through[:, :, :-1]], 2); w_ = before * a
    alpha = w_.sum(2); q = (w_ * light).sum(2) / np.maximum(alpha, 1e-3); q = np.clip(q * 1.05, 0, 1) ** 1.05 * (.45 + .55 * step(.1, .9, alpha)); k = [p for p, _ in RAMP]
    return np.dstack([np.interp(q, k, [c[i] for _, c in RAMP]) for i in range(3)] + [np.clip(alpha * 1.06, 0, 1) * 255])
if __name__ == '__main__':
    with ProcessPoolExecutor(4) as pool: four = list(pool.map(bank, [(3, .42, .36, .75), (11, .44, .29, .8), (23, .40, .40, .7), (38, .46, .24, .95)]))
    out = np.vstack([np.hstack(four[:2]), np.hstack(four[2:])]) / 255; c = out[..., :3]
    # As dark as the game needs it to look as it is made here: red_dome.py, CONTRAST.
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) ** 1.28; out[..., :3] = np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055); out *= 255; Image.fromarray(np.clip(out + .5, 0, 255).astype(np.uint8)).save(sys.argv[1], optimize=True)
