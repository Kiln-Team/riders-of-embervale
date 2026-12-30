# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -P beds.py -- <out folder>: straw_bed and straw_bed_wide. A low nest: higher round its edge, pressed flat where the animal lies, thin and torn at its rim. It wears the floor of straw.py, laid over it so that it repeats, and bunches stick out of it and lie about its edge."""
import os
import sys
import bpy
import numpy as np

sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.environ.get('PYLIB', '')]
from make import LEVELS, corners, drop, export, joined, mesh, say
from solid import noise
from straw import METRES
# half its size, how high its edge is and its middle, bunches, seed
BEDS = {'straw_bed': ((1.20, 1.50), .150, .062, 330, 5), 'straw_bed_wide': ((1.88, 2.38), .165, .066, 640, 9)}
IN_THE_STALL = {'stall_bed': ((1.52, 2.12), .120, .062, 380, 13)}


def outline(a, half, seed):
    """How far the straw reaches in each direction: between round and square, and uneven."""
    c, s = np.cos(a), np.sin(a); r = (np.abs(c / half[0]) ** 3.2 + np.abs(s / half[1]) ** 3.2) ** (-1 / 3.2); p = np.stack([c * 1.3, s * 1.3, 0 * a], -1).astype(np.float32); return r * (.945 + .055 * np.clip(noise(p, 1.7, seed) + .5 * noise(p, 5., seed + 1), -1, 1))


def height(q, x, y, edge, mid, seed):
    """q: 0 in the middle, 1 at the rim."""
    p = np.stack([x, y, 0 * x], -1).astype(np.float32); ring = np.exp(-((q - .74) / .135) ** 2); fall = np.clip((1 - q) / .24, 0, 1) ** .75; bank = .72 + .28 * noise(p, .9, seed + 2); return (mid + (edge - mid) * ring * np.clip(bank, .35, 1.12)) * fall + .010 * noise(p, 2.6, seed + 3) * fall - .012 * (q >= .999)


def mound(half, edge, mid, seed, round_, rings):
    a = np.arange(round_) * 2 * np.pi / round_; far = outline(a, half, seed); qs = np.array(rings); V, UV = [[0, 0, float(height(np.zeros(1), np.zeros(1), np.zeros(1), edge, mid, seed)[0])]], []
    for q in qs: x, y = np.cos(a) * far * q, np.sin(a) * far * q; V += np.stack([x, y, height(np.full(round_, q), x, y, edge, mid, seed)], 1).tolist()
    F = [[0, 1 + k, 1 + (k + 1) % round_] for k in range(round_)]
    for i in range(len(qs) - 1):
        for k in range(round_): p, q = 1 + i * round_ + k, 1 + i * round_ + (k + 1) % round_; r, s = p + round_, q + round_; F += [[p, r, s], [p, s, q]] if (k + i) % 2 else [[p, r, q], [q, r, s]]
    V, F = np.array(V, float), np.array(F); uv = V[F][..., :2] / METRES; c, s = np.cos(.35), np.sin(.35); return V, F, uv @ np.array([[c, s], [-s, c]])


def bunches(half, edge, mid, seed, count, level):
    """Flat pictures of bunches, bent once: leaning out all round the rim, lying about in the nest, and some stalks beside it."""
    r = np.random.default_rng(seed); V, F, U, k = [], [], [], 0; every = (1, 2, 5, 14)[level]
    for i in range(count):
        kind = r.choice(3, p=[.62, .28, .10]); a = r.uniform(0, 2 * np.pi) if kind else (i + r.uniform(-.8, .8)) * 2.39996; q = {0: r.normal(.88, .06), 1: r.uniform(.05, .85) ** .7, 2: r.uniform(1.0, 1.13)}[kind]; q = min(q, 1.13); far = float(outline(np.array([a]), half, seed)[0]); x, y = np.cos(a) * far * q, np.sin(a) * far * q; z = max(0., float(height(np.array([min(q, .995)]), np.array([x]), np.array([y]), edge, mid, seed)[0])); b = int(r.integers(6) if kind == 0 else r.integers(6, 8) if r.random() < .55 or kind == 2 else r.integers(6)); big = r.uniform(.75, 1.2) * (1. if kind != 2 else .8) * (1, 1.15, 1.5, 2.1)[level]; u0, v0 = b % 4 / 4, b // 4 / 2; numbers = r.normal(size=6)
        if i % every: continue
        turn = (a + numbers[0] * .55) if kind == 0 else r.uniform(0, 2 * np.pi) if False else numbers[1] * 3.; d, s = np.array([np.cos(turn), np.sin(turn), 0]), np.array([-np.sin(turn), np.cos(turn), 0]); up = np.array([0, 0, 1.]); w, h = .25 * big, .5 * big
        if kind == 0: lift = np.radians([11 + 7 * np.clip(numbers[2], -1.5, 1.5), -14 + 8 * np.clip(numbers[3], -1.5, 1.5)]); start = np.array([x, y, z]) - d * h * .42; start[2] = max(z - .022, .004); lines = [start, start + (d * np.cos(lift[0]) + up * np.sin(lift[0])) * h * .5]; lines.append(lines[1] + (d * np.cos(lift[1]) + up * np.sin(lift[1])) * h * .5); lines[2][2] = max(lines[2][2], .010); roll = .22 * numbers[4]
        else: lines = [np.array([x, y, 0]) + d * h * t for t in (-.5, 0, .5)]; roll = .06 * numbers[4]; hs = [max(0., float(height(np.array([min(.995, np.hypot(l[0], l[1]) / float(outline(np.array([np.arctan2(l[1], l[0])]), half, seed)[0]))]), l[:1], l[1:2], edge, mid, seed)[0])) for l in lines]; lines = [l + up * (max(e, .0) + .012 + .004 * (j == 1) + .006 * abs(numbers[5])) for j, (l, e) in enumerate(zip(lines, hs))]
        P = []
        for l in lines: P += [l - (s + up * roll) * w, l + (s + up * roll) * w]
        P = np.array(P); P[:, 2] = np.clip(P[:, 2], .006, .245); V.append(P); e = .004; us = [(u0 + e, v0 + e), (u0 + .25 - e, v0 + e), (u0 + e, v0 + .25), (u0 + .25 - e, v0 + .25), (u0 + e, v0 + .5 - e), (u0 + .25 - e, v0 + .5 - e)]
        for t in ((0, 3, 1), (0, 2, 3), (2, 5, 3), (2, 4, 5)): F.append([k + j for j in t]); U.append([us[j] for j in t])
        k += 6
    return np.concatenate(V), np.array(F), np.array(U)


def bed(name, level):
    half, edge, mid, count, seed = (BEDS | IN_THE_STALL)[name]; rings = [(.14, .28, .42, .54, .64, .74, .84, .92, .97, 1.), (.25, .48, .66, .78, .90, 1.), (.4, .74, 1.), (.7, 1.)][level]; V, F, uv = mound(half, edge, mid, seed, (52, 30, 18, 10)[level], rings); a = mesh('mound', V, F, uv); a.data.materials.append(bpy.data.materials.get('straw') or bpy.data.materials.new('straw')); V, F, uv = bunches(half, edge, mid, seed, count, level); b = mesh('bunches', V, F, uv); b.data.materials.append(bpy.data.materials.get('straw_tufts') or bpy.data.materials.new('straw_tufts'))
    # The bunches are lit like the straw they lie on, not like boards: they look up.
    n = np.zeros((len(V), 3)); n[:, 2] = 1.; n[:, :2] = V[:, :2] / np.array(half) * .35; n /= np.linalg.norm(n, axis=1, keepdims=True); b.data.normals_split_custom_set_from_vertices(n.tolist()); return joined([a, b], name)


def hay(level, x, wide, z, high):
    """What fills the feed trough: a heap of it between x[0] and x[1], bunches lying across it and hanging over the rim."""
    a, b = x; mid, half = (a + b) / 2, (b - a) / 2; up = lambda u, v: z + high * (1 - np.abs(u) ** 4) * (1 - np.abs(v) ** 2.4) + .022 * noise(np.stack([u * half, v * wide, 0 * u], -1).astype(np.float32), 3.2, 31, 2) * (1 - np.abs(v) ** 6)
    n, m = ((26, 12), (16, 8), (8, 4), (4, 3))[level]; u, v = np.meshgrid(np.linspace(-1, 1, n + 1), np.linspace(-1, 1, m + 1), indexing='ij'); V = np.stack([mid + u * half, v * wide, up(u, v)], -1).reshape(-1, 3); i = np.arange(n)[:, None] * (m + 1) + np.arange(m); q = np.stack([i, i + m + 1, i + m + 2, i + 1], -1).reshape(-1, 4); F = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); heap = mesh('hay', V, F, V[F][..., :2] / METRES); heap.data.materials.append(bpy.data.materials.get('straw') or bpy.data.materials.new('straw'))
    r = np.random.default_rng(23); P, G, U = [], [], []
    for k in range(120):
        q = r.normal(size=5); u, v = r.uniform(-.86, .86), float(np.clip(r.normal(0, .55), -.92, .92)); over = k % 4 == 0; v = np.sign(v) * r.uniform(.80, .94) if over else v; way = (np.pi / 2 * np.sign(v) + q[0] * .5) if over else r.uniform(0, 2 * np.pi); big = r.uniform(.55, .85) * (1, 1.2, 1.6, 2.2)[level]
        if k % (1, 2, 5, 12)[level]: continue
        d, s = np.array([np.cos(way), np.sin(way), 0]), np.array([-np.sin(way), np.cos(way), 0]); at = np.array([mid + u * half, v * wide, 0.]); L = []
        for t in (-.5, 0., .5):
            l = at + d * .42 * big * t; uu, vv = np.clip((l[0] - mid) / half, -1, 1), np.clip(l[1] / wide, -1, 1); l[2] = float(up(np.array([uu]), np.array([vv]))[0]) + .016 + .010 * abs(q[1]); out = max(abs(l[1]) - wide - .05, 0); l[2] = max(l[2], .775) - 1.1 * out if abs(l[1]) > wide - .02 else l[2]; L.append(l)
        w = .20 * big; p = np.array([l + e * s * w for l in L for e in (-1, 1)]); p[:, 0] = np.clip(p[:, 0], a - .02, b + .02); c = int(r.integers(6) if over else r.integers(8)); u0, v0, e = c % 4 / 4, c // 4 / 2, .004; us = [(u0 + e, v0 + e), (u0 + .25 - e, v0 + e), (u0 + e, v0 + .25), (u0 + .25 - e, v0 + .25), (u0 + e, v0 + .5 - e), (u0 + .25 - e, v0 + .5 - e)]; o = 6 * len(P); P.append(p)
        for t in ((0, 3, 1), (0, 2, 3), (2, 5, 3), (2, 4, 5)): G.append([o + j for j in t]); U.append([us[j] for j in t])
    P = np.concatenate(P); b_ = mesh('bunches', P, np.array(G), np.array(U)); b_.data.materials.append(bpy.data.materials.get('straw_tufts') or bpy.data.materials.new('straw_tufts')); N = np.zeros((len(P), 3)); N[:, 2] = 1.; N[:, 1] = P[:, 1] / wide * .5; N /= np.linalg.norm(N, axis=1, keepdims=True); b_.data.normals_split_custom_set_from_vertices(N.tolist()); return [heap, b_]


def main():
    out = sys.argv[sys.argv.index('--') + 1]; os.makedirs(out + '/models', exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.preferences.addon_enable(module='io_scene_gltf2')
    for name in BEDS:
        told = []
        for level in range(4): o = bed(name, level); q = corners(o); told.append(len(o.data.polygons)); export(o, f'{out}/models/{name}{f"_lod{level}" if level else ""}.glb'); level or say(name, 'from', q.min(0).round(3), 'to', q.max(0).round(3)); drop(o)
        say(name, 'triangles', told)


if __name__ == '__main__': main()
