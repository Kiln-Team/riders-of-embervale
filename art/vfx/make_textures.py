#!/usr/bin/env python3
"""Paints every texture in vfx/ from nothing but arithmetic: no photo, no scan, nothing of the game's. Same input, same picture.

    nice -n 15 python3 art/vfx/make_textures.py [name ...]

puff   a cloud of dust that opens and falls apart, 4 x 4 frames. White-grey: the block gives the colour.
clod   a crumb of earth or a pebble turning over, 4 x 4 frames.
ember  a glowing crumb with a soft edge.
wisp   a lick of flame, 4 x 4 frames.
streak a spark's line, bright in the middle.
line   a piece of a thread of white air; its two ends fade into the next piece.
mist   a thin breath of cloud, soft all round, that comes apart in shreds, 4 x 4 frames. For air that is pushed away.
feather a small covert feather turning about its quill, 4 x 4 frames.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[2] / "vfx"


def lattice(seed, n=32):
    return np.random.default_rng(seed).random((n, n, n)).astype(np.float32)


def noise(p, table):
    """Smooth value noise, 0..1, of points (..., 3)."""
    n = table.shape[0]
    i = np.floor(p).astype(np.int64)
    f = (p - i).astype(np.float32)
    f = f * f * f * (f * (f * 6 - 15) + 10)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * table[(i[..., 0] + dx) % n, (i[..., 1] + dy) % n, (i[..., 2] + dz) % n]
    return out


def fbm(p, table, octaves=4):
    a, s, total = 0.5, 0, 0
    for k in range(octaves):
        s = s + a * noise(p * 2.03 ** k + 7.7 * k, table)
        total += a
        a *= 0.52
    return s / total


def smooth(v):
    v = np.clip(v, 0, 1)
    return v * v * (3 - 2 * v)


def grid(size):
    g = (np.arange(size, dtype=np.float32) + 0.5) / size * 2 - 1
    x, y = np.meshgrid(g, -g)
    return x, y


def sheet(frames, cols=4):
    h, w, c = frames[0].shape
    rows = len(frames) // cols
    out = np.zeros((h * rows, w * cols, c), np.float32)
    for i, f in enumerate(frames):
        out[i // cols * h:(i // cols + 1) * h, i % cols * w:(i % cols + 1) * w] = f
    return out


def save(name, rgba, srgb=True):
    a = rgba.copy()
    if srgb:
        c = np.clip(a[..., :3], 0, 1)
        a[..., :3] = np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)
    OUT.mkdir(exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / f"{name}.png", optimize=True)
    print(name, a.shape, "mean alpha", round(float(a[..., 3].mean()), 3))


SEED = 108     # of 40, the cloud that sits most evenly in its frame (pick_seed)


def puff(size=128, frames=16, steps=40, seed=SEED):
    """A cloud of noise as a block of cells, seen from the front. Thick and lumpy at first, then holes open and it thins from the edge."""
    table = lattice(seed)
    x, y = grid(size)
    zs = np.linspace(-1, 1, steps, dtype=np.float32)
    p = np.stack([np.broadcast_to(x[None], (steps, size, size)), np.broadcast_to(y[None], (steps, size, size)),
                  np.broadcast_to(zs[:, None, None], (steps, size, size))], -1)
    r = np.linalg.norm(p * np.array([1.0, 1.12, 1.0], np.float32), axis=-1)
    inside = r < 1.0
    q, rq = p[inside], r[inside]
    cell, layer = size / 2, steps / 2

    def shifted(d, far):
        """The cloud between a cell and the light, `far` away: up, to the right and towards the eye."""
        return np.roll(d, (-round(0.39 * far * layer), round(0.83 * far * cell), -round(0.34 * far * cell)), (0, 1, 2))

    pictures = []
    for k in range(frames):
        t = k / (frames - 1)
        reach = 0.44 + 0.22 * t ** 0.6
        bumps = fbm(q * (2.1 - 0.55 * t) + np.array([0.0, -0.55 * t, 0.35 * t], np.float32), table, 3)
        fine = fbm(q * 5.2 + np.array([3.1, 1.7 - 1.0 * t, 0.4], np.float32), table, 4)
        body = reach - rq + (bumps - 0.5) * (1.05 + 0.75 * t) + (fine - 0.5) * (0.30 + 1.9 * t) - 0.14 * t
        d = np.zeros(r.shape, np.float32)
        d[inside] = np.clip(body * (2.6 - 1.2 * t), 0, 1) * smooth((1.0 - rq) / 0.38)      # never reaches the frame's edge
        lit = np.exp(-1.15 * (shifted(d, 0.16) + 0.8 * shifted(d, 0.36)))
        a = 1 - np.exp(-d * (4.6 - 1.4 * t) * (2 / steps) * 1.6)
        through, shade = np.ones_like(x), np.zeros_like(x)
        for z in range(steps - 1, -1, -1):
            shade += through * a[z] * (0.50 + 0.50 * lit[z])
            through *= 1 - a[z]
        alpha = 1 - through
        value = np.where(alpha > 1e-3, shade / np.maximum(alpha, 1e-3), 0.75)
        pictures.append(np.stack([value] * 3 + [alpha], -1))
    peak = max(c[..., 3].max() for c in pictures)
    for c in pictures:
        c[..., 3] /= peak
    if seed != SEED:
        return pictures
    save("puff", sheet(pictures))


def pick_seed():
    """Every puff has this one outline, so it has to be a round one: least off centre, least drawn out."""
    x, y = grid(40)
    best = []
    for seed in range(100, 140):
        worst = 0
        for c in puff(40, 4, 14, seed):
            a = c[..., 3] / c[..., 3].sum()
            mx, my = (a * x).sum(), (a * y).sum()
            sx, sy, sxy = (a * (x - mx) ** 2).sum(), (a * (y - my) ** 2).sum(), (a * (x - mx) * (y - my)).sum()
            long_ = np.sqrt((sx - sy) ** 2 + 4 * sxy ** 2) / (sx + sy)
            worst = max(worst, np.hypot(mx, my) * 3 + long_)
        best.append((round(float(worst), 3), seed))
    print(sorted(best)[:5])


def half(p):
    """Half the size, colours weighted by how much they cover."""
    h, w, _ = p.shape
    q = p.copy()
    q[..., :3] *= q[..., 3:]
    q = q.reshape(h // 2, 2, w // 2, 2, 4).mean((1, 3))
    a = q[..., 3:]
    q[..., :3] = np.where(a > 1e-4, q[..., :3] / np.maximum(a, 1e-4), 0.75)
    return q


def clod(size=64, frames=16):
    """A lump turning about a tilted axis, seen by rays, with crumbly edges and light from above."""
    table = lattice(23)
    big = size * 3
    x, y = grid(big)
    light = np.array([0.3, 0.85, 0.45], np.float32)
    light /= np.linalg.norm(light)
    axis = np.array([0.80, 0.25, 0.55])
    axis /= np.linalg.norm(axis)
    pictures = []
    for k in range(frames):
        a = 2 * np.pi * k / frames
        kx = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
        turn = (np.eye(3) + np.sin(a) * kx + (1 - np.cos(a)) * kx @ kx).astype(np.float32)

        def lump(p):
            q = p @ turn
            r = np.linalg.norm(q * np.array([1.0, 1.38, 1.15], np.float32), axis=-1)
            return r - 0.62 - (fbm(q * 1.7 + 4.0, table, 3) - 0.5) * 0.62 - (fbm(q * 6.0, table, 2) - 0.5) * 0.16

        z = np.full_like(x, 1.0)
        for _ in range(24):
            d = lump(np.stack([x, y, z], -1))
            z = np.where(d > 0.004, z - np.maximum(d, 0.004) * 0.8, z)
        p = np.stack([x, y, z], -1)
        hit = (lump(p) < 0.03) & (z > -1)
        e = 0.03
        n = np.stack([lump(p + np.eye(3, dtype=np.float32)[i] * e) - lump(p - np.eye(3, dtype=np.float32)[i] * e) for i in range(3)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-6
        speck = fbm((p @ turn) * 9.0 + 2.0, table, 2)
        value = (0.30 + 0.70 * np.clip(n @ light, 0, 1)) * (0.65 + 0.7 * speck)
        rgba = np.stack([value] * 3 + [hit.astype(np.float32)], -1)
        q = rgba.copy()
        q[..., :3] *= q[..., 3:]
        q = q.reshape(size, 3, size, 3, 4).mean((1, 3))
        q[..., :3] = np.where(q[..., 3:] > 1e-3, q[..., :3] / np.maximum(q[..., 3:], 1e-3), 0.4)
        pictures.append(q)
    save("clod", sheet(pictures))


def ember(size=64):
    x, y = grid(size)
    a = np.arctan2(y, x)
    r = np.hypot(x, y) * (1 + 0.10 * np.sin(3 * a + 0.6) + 0.06 * np.sin(5 * a + 2.0))
    core = np.exp(-(r / 0.20) ** 2.4)
    halo = np.exp(-(r / 0.40) ** 1.5) * 0.30
    v = np.clip(core + halo, 0, 1) * np.clip((1 - np.hypot(x, y)) * 4, 0, 1)
    heat = np.clip(core * 1.2, 0, 1)
    rgb = np.stack([np.ones_like(v), 0.55 + 0.45 * heat, 0.30 + 0.70 * heat ** 2], -1)
    save("ember", np.dstack([rgb, v]))


def wisp(size=128, frames=16):
    """A lick of flame that leaves the ground, tears and goes out."""
    table = lattice(37)
    x, y = grid(size * 2)
    pictures = []
    for k in range(frames):
        t = k / (frames - 1)
        up = (y + 1) / 2
        p = np.stack([x * 1.7, y * 1.25 - 2.3 * t, np.full_like(x, 1.3 * t)], -1)
        bend = (fbm(p, table, 3) - 0.5) * (0.25 + 1.25 * up)
        q = np.stack([(x + bend) * 3.0, y * 1.9 - 4.0 * t, np.full_like(x, 2.2 * t)], -1)
        tear = fbm(q, table, 4)
        width = 0.40 * (1 - up) ** 0.75 * np.clip(up * 7, 0, 1) ** 0.5 + 0.03
        body = 1 - np.abs(x + bend) / width
        v = np.clip(body * 1.25 + (tear - 0.5) * 2.0 - 0.15 - 1.35 * max(0, t - 0.25) - 0.30 * up, 0, 1)
        v *= np.clip((1 - np.abs(x)) * 6, 0, 1) * np.clip((1 - np.abs(y)) * 5, 0, 1) * np.clip(t * 9 + 0.35, 0, 1)
        v = v ** 1.15
        heat = np.clip(v * 1.25 - 0.15 - 0.25 * up, 0, 1)
        rgb = np.stack([np.ones_like(v), 0.34 + 0.52 * heat, 0.07 + 0.50 * heat ** 2], -1)
        pictures.append(half(np.dstack([rgb, v])))
    save("wisp", sheet(pictures))


def streak(w=32, h=128):
    gx = (np.arange(w) + 0.5) / w * 2 - 1
    gy = (np.arange(h) + 0.5) / h * 2 - 1
    x, y = np.meshgrid(gx, -gy)
    along = np.clip(1 - np.abs(y) ** 1.8, 0, 1) ** 1.3
    v = np.exp(-(x / (0.12 + 0.20 * along)) ** 2) * along * np.clip((1 - np.abs(x)) * 5, 0, 1)
    save("streak", np.dstack([np.ones((h, w, 3)), v]))


JOINT = 0.12    # of a piece's length: so much each piece reaches over its two ends (REACH in shaders/trail.hlsl)


def line(w=32, h=64):
    x, y = (np.arange(w) + 0.5) / w * 2 - 1, (np.arange(h) + 0.5) / h
    across = np.exp(-(x / 0.42) ** 2) * np.clip((1 - np.abs(x)) * 5, 0, 1)
    fades = 2 * JOINT / (1 + 2 * JOINT)      # where two pieces lie over one another, one comes as the other goes
    along = np.clip(np.minimum(y, 1 - y) / fades, 0, 1)
    save("line", np.dstack([np.ones((h, w, 3)), np.outer(along, across)]))


def mist(size=128, frames=16, seed=77):
    """No heap like the dust: thin, uneven, and without an edge, so that many of them over one another are one cloud. It is drawn out as it grows old."""
    table = lattice(seed)
    x, y = grid(size)
    pictures = []
    for k in range(frames):
        age = k / (frames - 1)
        deep = np.full_like(x, 2.0 + 0.55 * age)
        p = np.stack([x * 1.3 + 3, y * 1.3 + 5, deep], -1)
        aside, up = fbm(p, table, 3) - 0.5, fbm(p + 11.3, table, 3) - 0.5
        q = np.stack([x * 2.1 + 3.4 * aside + 9, y * 2.1 + 3.4 * up + 4, deep * 1.7 + 6], -1)
        cloud = fbm(q, table, 5)
        r = np.sqrt((x + 0.5 * aside) ** 2 + (y + 0.5 * up) ** 2) / (0.86 + 0.12 * age)
        body = np.clip(1 - r, 0, 1) ** 1.15 * smooth((1 - np.maximum(np.abs(x), np.abs(y))) * 5)
        a = smooth((cloud - 0.27 - 0.13 * age) / 0.52) * smooth(body * 1.6)
        v = 0.88 + 0.12 * smooth((cloud - 0.35) / 0.35)
        pictures.append(np.dstack([v, v, np.minimum(v * 1.01, 1), 0.92 * a]).astype(np.float32))
    save("mist", sheet(pictures))


def feather(size=64, frames=16):
    """White, a little curved, with a torn edge near the quill; seen from the edge it is a thin bow."""
    n = size * 4
    g = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(g, -g)
    pictures = []
    for k in range(frames):
        turn = 2 * np.pi * k / frames
        flat, edge = np.cos(turn), np.sin(turn)
        s = np.clip((y + 0.88) / 1.76, 0, 1)                         # 0 at the quill, 1 at the tip
        bow = 0.16 * (s - 0.45) ** 2 * 4 * edge - 0.05 * edge
        wide = 0.30 * np.sin(np.pi * np.clip(s * 1.02 - 0.12, 0, 1) ** 0.72) ** 0.8
        thin = 0.13 + 0.87 * abs(flat)
        u = (x - bow) / (np.maximum(wide, 1e-4) * thin)              # -1 to 1 across the vane
        torn = 0.10 * np.sin(38 * s + 5 * np.abs(u)) * (1 - s) + 0.05 * np.sin(71 * s)
        vane = np.clip((1 + torn - np.abs(u)) * wide * thin * n / 3.0, 0, 1) * (wide > 0.004)
        down = np.exp(-((s - 0.14) / 0.07) ** 2) * np.exp(-((x - bow) / (0.17 * thin)) ** 2) * 0.55
        quill = np.clip(1.6 - np.abs(x - bow) * n / 5.0, 0, 1) * (s > 0.005) * (s < 0.93)
        barbs = 0.93 + 0.07 * np.sin(120 * (s - 0.35 * np.abs(u)))
        light = (0.90 if flat > 0 else 0.76) - 0.12 * np.clip(u * np.sign(flat), -1, 1)
        a = np.clip(np.maximum(np.maximum(vane * 0.96, down), quill), 0, 1) * ((y > -0.90) & (y < 0.90))
        v = light * barbs * (1 - 0.18 * quill)
        rgb = np.stack([v, v, np.minimum(v * 1.03, 1)], -1)
        pictures.append(half(half(np.dstack([rgb, a]))))
    save("feather", sheet(pictures))


ALL = dict(pick_seed=pick_seed, puff=puff, clod=clod, ember=ember, wisp=wisp, streak=streak, line=line, mist=mist, feather=feather)
if __name__ == "__main__":
    for name in sys.argv[1:] or [n for n in ALL if n != "pick_seed"]:
        ALL[name]()
