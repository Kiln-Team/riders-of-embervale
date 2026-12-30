# SPDX-License-Identifier: MIT
"""The Dragon Roost: a wide ring of burnt stones round scorched earth, open to the front, bones of what the dragon ate at its rim and embers between them.
Measured on the dragon asleep: it lies in x -6.5 to 6.5, z -5 to 6.2 (the game's axes); its tail sweeps 0.4 to 0.6 m above the ground at x 3 to 10 and behind, its wing hangs at x -7 to -8. So tall stones stand only where nothing of it goes, and in front, x -7 to 7, nothing is higher than 0.15 m.
python3 roost.py <out folder>: the two pictures of the ground, scorched_* (repeats every METRES) and scorch_marks_* (four marks with nothing between them, a cutout)."""
import math
import os
import sys

import numpy as np

sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.environ.get('PYLIB', '')]
from solid import ball, box, cut, noise, rock, smax, smin, timber, turn

METRES, SIZE = 3.2, 1024
RX, RZ, MID = 9.0, 8.2, .4          # the ring in the game's axes: half as wide, half as deep, its middle's z
#        x     z    how high
TALL = [(-9.2, -4.2, 1.5), (-9.8, -1.6, 2.0), (-9.7, 1.2, 1.3), (-9.3, 3.9, 1.9), (-9.5, 6.4, 1.1), (-7.0, -6.8, 1.2), (-4.6, -8.2, .9), (9.3, 5.4, 1.5), (8.9, 7.4, .8)]
BESIDE = [(-8.9, -5.7, .85), (-10.6, -3.1, 1.0), (-10.9, .1, .9), (-10.6, 2.7, 1.05), (-10.6, 5.2, .75), (-5.9, -8.1, .65), (-3.0, -8.9, .5), (10.4, 6.5, .7), (10.3, 4.2, .6), (-8.6, -4.9, .55), (9.7, 8.4, .45)]          # leaning on the tall ones, further out
FIRES = [(-8.0, 2.6), (-6.9, -5.6), (7.9, 5.3), (7.3, 7.7), (-8.3, -2.9), (-8.3, 7.7), (5.6, -6.6)]
SKULL = (7.7, 6.6, 28.)          # x, z, how far it is turned


def seg(p, a, b, ra, rb):
    """A stick from a to b, ra thick at a and rb at b."""
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32); d = b - a; t = np.clip(((p - a) @ d) / float(d @ d), 0, 1); return np.sqrt(((p - a - t[..., None] * d) ** 2).sum(-1)) - (ra + (rb - ra) * t)


def rib(p):
    """Bent like a hoop, flat, thinner to its tip, which is broken off."""
    a = np.radians(np.linspace(-28, 118, 15)); q = p * np.array([1, .62, 1], np.float32); q[..., 1] += .04 * np.sin(p[..., 2] * 3.); pts = np.stack([.95 * np.cos(a), 0 * a, 1.19 * np.sin(a)], -1); r = np.linspace(.062, .026, 15); d = 9.
    for k in range(14): d = np.minimum(d, seg(q, pts[k], pts[k + 1], r[k], r[k + 1]))
    return d + .006 * noise(p, 9., 302, 2) + .008 * noise(p, 2., 301)


def skull(p):
    """Some great horned beast's, without its lower jaw; it looks to -y."""
    s = p.copy(); s[..., 0] = np.sqrt(p[..., 0] ** 2 + 1e-5); q = lambda c, r: (np.sqrt((((s - np.asarray(c, np.float32)) / np.asarray(r, np.float32)) ** 2).sum(-1)) - 1) * min(r)
    d = q((0, .24, .30), (.25, .27, .21)); flat = s * np.array([.86, 1, 1.1], np.float32); d = smin(d, seg(flat, (0, .12, .30), (0, -.60, .17), .185, .085), .06); d = smin(d, seg(s, (.21, .14, .22), (.115, -.30, .13), .050, .035), .035); d = smin(d, seg(s, (.12, .10, .455), (.200, .00, .390), .050, .040), .10); d = smin(d, seg(s, (.17, .30, .42), (.27, .30, .45), .085, .075), .04); d = smin(d, seg(s, (.055, -.18, .10), (.045, -.62, .10), .045, .032), .03)
    d = cut(d, q((.215, -.075, .315), (.095, .092, .080)), .014); d = cut(d, q((.036, -.60, .215), (.026, .15, .034)), .010); d = cut(d, q((.10, .02, .06), (.07, .20, .07)), .02); d = cut(d, q((0, .52, .22), (.10, .10, .08)), .02)
    for k in range(6): d = smin(d, q((.082 - .004 * k, -.20 - .062 * k, .058), (.022, .026, .040)), .008)
    line = np.abs(s[..., 0] - .006 * noise(p, 9., 311)) - .003; d = cut(d, np.maximum(line, .33 - p[..., 2]), .006); crack = np.abs(p[..., 0] - .10 - .05 * noise(p, 4., 312)) - .004; return cut(d, np.maximum(np.maximum(crack, .40 - p[..., 2]), -.02 - p[..., 1]), .004) + .006 * noise(p, 7., 313, 2)


def horns(p):
    s = p.copy(); s[..., 0] = np.abs(p[..., 0]); pts = [np.array([(1 - t) ** 2 * .23 + 2 * t * (1 - t) * .80 + t * t * .78, (1 - t) ** 2 * .30 + 2 * t * (1 - t) * .46 + t * t * -.12, (1 - t) ** 2 * .44 + 2 * t * (1 - t) * .42 + t * t * .92]) for t in np.linspace(0, 1, 8)]; r = np.linspace(1, .10, 8) ** .8 * .078; d = 9.
    for k in range(7): d = np.minimum(d, seg(s, pts[k], pts[k + 1], r[k], r[k + 1]))
    far = np.sqrt(((s - pts[0].astype(np.float32)) ** 2).sum(-1)); return d + .0035 * np.sin(far * 95.) * np.clip(1.2 - far * 1.4, 0, 1) + .003 * noise(p, 12., 314)


def long_bone(p):
    q = p.copy(); q[..., 2] += .03 * np.cos(p[..., 0] * 3.2) - .02; d = seg(q, (-.44, 0, 0), (.42, 0, 0), .046, .040) + .010 * np.cos(np.clip(p[..., 0], -.45, .45) * 7.); d = smin(d, ball(q, (-.48, .050, .01), .072), .04); d = smin(d, ball(q, (-.49, -.050, 0), .064), .04); d = smin(d, ball(q, (.46, .045, 0), .060), .04); d = smin(d, ball(q, (.47, -.040, .01), .066), .04); return d + .005 * noise(p, 10., 321, 2)


def vertebra(p):
    d = np.maximum(np.hypot(p[..., 1], p[..., 2]) - .088 - .25 * p[..., 0] ** 2 * 6, np.abs(p[..., 0]) - .085); d = smin(d, box(p - np.array([.02, 0, .17], np.float32), (.055, .018, .13), .014), .03); s = p.copy(); s[..., 1] = np.abs(p[..., 1]); d = smin(d, seg(s, (0, .06, .04), (.03, .24, .09), .036, .020), .03); return d + .005 * noise(p, 12., 331, 2)


def ring():
    """Where the low stones of the ring lie: x, z, how high, how large."""
    r = np.random.default_rng(17); out = []
    for row, (grow, count) in enumerate(((1., 38), (1.10, 34), (1.2, 26))):
        for k in range(count):
            a = (k + r.uniform(-.28, .28) + .5 * row) / count * 2 * math.pi; x, z = RX * grow * math.cos(a), MID + RZ * grow * math.sin(a) + r.uniform(-.2, .2); front = z > 4.5 and abs(x) < 7.4
            if abs(x + 7.9) < 1.0 and 4.2 < z < 7.4 or min(math.hypot(x - q[0], z - q[1]) for q in TALL + BESIDE) < .85 or math.hypot(x - SKULL[0], z - SKULL[1]) < 1.1 or (row and (front or r.random() < (.25 if row == 1 else .5))): continue
            out.append((x, z, r.uniform(.06, .13) if front else r.uniform(.20, .34), r.uniform(.75, 1.05)))
    return out


def roost(Part):
    r = np.random.default_rng(5); put = lambda x, z, h, half, s, tilt=6.: (turn(x=r.uniform(-tilt, tilt), y=r.uniform(-tilt, tilt), z=r.uniform(0, 360)) * s, (x, -z, h - half * s * .97)); down = lambda q: lambda c, n, t: t[..., 2].max(1) < -q
    talls = [(.74, .60, 1.15), (.92, .66, .92), (1.05, .62, .78)]; at = [[], [], []]
    for k, (x, z, h) in enumerate(TALL + BESIDE): i = 0 if h > 1.4 else 1 if h > .95 else 2; hz = talls[i][2]; s = h / (1.5 * hz); R, p = put(x, z, h, hz, s, 9.); at[i].append((R if len(at[i]) else R / s, p if len(at[i]) else (p[0], p[1], h - hz * .97)))
    lows = [(.80, .58, .34), (.62, .52, .30), (.52, .40, .27)]; lat = [[], [], []]
    for k, (x, z, h, s) in enumerate(ring()): i = k * 2 % 3 if k % 5 else (k + 1) % 3; lat[i].append(put(x, z, h, lows[i][2], s if lat[i] else 1.))
    small = [[], []]
    for k in range(44):
        a = r.uniform(0, 2 * math.pi); g = r.uniform(.86, 1.14); x, z = RX * g * math.cos(a), MID + RZ * g * math.sin(a); front = z > 4.5 and abs(x) < 7.4
        if front and k % 2: continue
        small[k % 2].append(put(x, z, .07 if front else r.uniform(.10, .19), .15, r.uniform(.6, 1.15) if small[k % 2] else 1., 14.))
    lump, log = [], []
    for k, (x, z) in enumerate(FIRES):
        for j in range(5): a, f = j * 1.25 + k, (0. if j == 0 else r.uniform(.17, .34)); s = r.uniform(.7, 1.15) if lump else 1.; lump.append((turn(x=r.uniform(-20, 20), z=r.uniform(0, 360)) * s, (x + f * math.cos(a), -z + f * math.sin(a), .05 + (.09 if j == 0 else 0.) + r.uniform(0, .03))))
        for j in range(2 if k % 3 else 1): a = r.uniform(0, 360); log.append((turn(y=-r.uniform(5, 13), z=a) @ turn(x=r.uniform(0, 90)), (x + r.uniform(-.2, .2), -z + r.uniform(-.2, .2), .13)))
    ribs = [(turn(z=172 + 9 * k + (-1) ** k * 5) @ turn(x=(-1) ** k * 5 - 4) * s, (-7.55 + .05 * k, -(4.75 + .47 * k), .02)) for k, s in enumerate((1., 1.06, 1.02, .90, .74))]
    legs = [(8.3, 2.7, 70), (7.7, 3.4, 20), (-7.9, -.6, 100), (-5.6, -6.9, 30), (6.7, -5.5, -40), (2.2, -7.5, 5), (-6.9, 7.6, 60), (8.0, -3.3, 95)]; back = [(-8.35 + .03 * k, 4.9 + .42 * k, 84 + 7 * k) for k in range(4)] + [(8.35, 1.6, 40), (7.2, 4.4, 200), (-6.3, -6.5, 80), (.6, -7.7, 10), (-8.1, .7, 130)]
    head = (turn(z=SKULL[2]) @ turn(x=4, y=-7), (SKULL[0], -SKULL[1], .03))
    return [*(Part(f'tall_{k}', 'burnt', rock(401 + 9 * k, h, 13, .8, 0, .52, .035), tuple(-1.15 * q for q in h), tuple(1.15 * q for q in h), .020, (330, 300, 250)[k], at[k], 2, .72, unseen=down(.74 * h[2]), far=.06) for k, h in enumerate(talls)), *(Part(f'low_{k}', 'burnt', rock(431 + 9 * k, h, 12, .9, 0, .56, .04), tuple(-1.15 * q for q in h), tuple(1.15 * q for q in h), .014, (130, 116, 100)[k], lat[k], 2, .85, unseen=down(.55 * h[2]), far=.05) for k, h in enumerate(lows)),
            *(Part(f'small_{k}', 'burnt', rock(461 + 9 * k, (.25, .20, .15), 10, 1., 0, .56, .05), (-.3, -.3, -.2), (.3, .3, .2), .009, 48, small[k], 2, 1., unseen=down(.08), far=.03) for k in range(2)), Part('rib', 'bone', rib, (-.75, -.2, -.75), (1.15, .2, 1.40), .013, 210, ribs, 2, 1.1), Part('skull', 'bone', skull, (-.42, -.75, -.02), (.42, .62, .62), .0095, 1300, [head], 2, 1.9, far=.03), Part('horns', 'horn', horns, (-.95, -.25, .28), (.95, .55, 1.02), .0085, 360, [head], 2, 1.5),
            Part('leg', 'bone', long_bone, (-.62, -.16, -.13), (.62, .16, .13), .008, 170, [(turn(z=a) @ turn(x=40 * k), (x, -z, .075 + .02 * (k % 2))) for k, (x, z, a) in enumerate(legs)], 0, 1.2), Part('vertebra', 'bone', vertebra, (-.14, -.32, -.15), (.14, .32, .36), .0075, 190, [(turn(z=a) @ turn(x=(0, 24, -18, 90, 15)[k % 5]), (x, -z, .09)) for k, (x, z, a) in enumerate(back)], 2, 1.2),
            Part('lump', 'ember', rock(481, (.155, .13, .11), 10, 1., 0, .6, .05), (-.2, -.2, -.15), (.2, .2, .15), .0065, 60, lump, 2, 1.5), Part('log', 'char', timber((.46, .062, .056), 491, 0, 2.4, 4, .03, .012), (-.54, -.12, -.12), (.54, .12, .12), .0075, 110, log, 0, 1.3)]


def ground(level, mesh):
    """The scorched earth, a hand high in the middle, its rim going into the ground; burnt places, ash and the marks of its claws on it."""
    import bpy
    mat = lambda n: bpy.data.materials.get(n) or bpy.data.materials.new(n); n, m = ((44, 7), (32, 4), (24, 3), (16, 2))[level]; up = lambda x, y: .085 * (1 - np.clip(np.hypot(x / (RX + 1.6), (y + MID) / (RZ + 1.5)), 0, 1) ** 4) + .018 * noise(np.stack([x, y, 0 * x], -1).astype(np.float32), .22, 501, 2)
    a = np.arange(n) / n * 2 * np.pi; edge = 1 + .040 * np.sin(a * 5 + 1) + .030 * np.sin(a * 9) + .025 * np.sin(a * 14 + 2); R = np.r_[np.linspace(0, 1, m + 1)[1:], 1.035]; X, Y = [[0.]], [[-MID]]
    for f in R: X.append((RX + 1.5) * f * edge * np.cos(a)); Y.append(-MID + (RZ + 1.35) * f * edge * np.sin(a))
    X, Y = np.concatenate(X), np.concatenate(Y); Z = up(X, Y); Z[-n:] = -.35; V = np.stack([X, Y, Z], -1); F = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
    for ring_ in range(len(R) - 1):
        for k in range(n): i, j = 1 + ring_ * n + k, 1 + ring_ * n + (k + 1) % n; F += [(i, i + n, j + n), (i, j + n, j)]
    F = np.array(F); o = mesh('earth', V, F, V[F][..., :2] / METRES); o.data.materials.append(mat('scorched')); r = np.random.default_rng(23); P, G, U = [], [], []
    marks = [(x, z, 0 if k % 2 else 1, r.uniform(1.5, 2.1)) for k, (x, z) in enumerate(FIRES)] + [(-1.6, 1.2, 0, 3.4), (2.6, -1.4, 1, 3.2), (3.4, 3.6, 0, 2.4), (-4.2, -2.6, 1, 2.8), (-3.6, 4.4, 2, 2.0), (4.7, 5.6, 2, 1.8), (.9, 6.3, 2, 2.1), (.2, -4.9, 0, 2.6), (-1.2, 7.1, 3, 1.9), (5.2, .8, 3, 2.2), (-5.6, .6, 3, 2.0), (2.2, 5.2, 3, 1.7)]
    marks += [(10.4 * math.cos(t), MID + 9.5 * math.sin(t), 1, r.uniform(2.6, 3.6)) for t in np.arange(15) / 15 * 2 * math.pi + .2]          # its rim frays out into the grass
    if level == 3: marks = marks[7:11]
    for x, z, which, wide in marks:
        t = r.uniform(0, 2 * np.pi); k = (3, 2, 1, 1)[level]; g = np.linspace(-.5, .5, k + 1); u, v = np.meshgrid(g, g, indexing='ij'); X, Y = x + wide * (u * np.cos(t) - v * np.sin(t)), -z + wide * (u * np.sin(t) + v * np.cos(t)); base = len(np.concatenate(P)) if P else 0; P.append(np.stack([X, Y, up(X, Y) + .014 + .004 * which], -1).reshape(-1, 3)); i = np.arange(k)[:, None] * (k + 1) + np.arange(k); q = np.stack([i, i + k + 1, i + k + 2, i + 1], -1).reshape(-1, 4); f = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); G.append(f + base); uv = np.stack([(u + .5) * .5 + .5 * (which % 2), (v + .5) * .5 + .5 * (which // 2)], -1).reshape(-1, 2); U.append(uv[f])
    q = mesh('marks', np.concatenate(P), np.concatenate(G), np.concatenate(U)); q.data.materials.append(mat('scorch_marks')); return [o, q]


# --------------------------------------------------------------------------------------------------------------------- the two pictures of the ground
def hills(n, waves, seed, fall=1.6, octaves=6):
    """Noise that repeats at the picture's edges, 0 to 1."""
    r = np.random.default_rng(seed); f = np.fft.fftfreq(n) * n; k = np.hypot(*np.meshgrid(f, f, indexing='ij')); band = np.where(k >= waves * .7, (np.maximum(k, 1) / waves) ** -fall, 0) * (k < waves * 2 ** octaves); a = np.real(np.fft.ifft2(np.fft.fft2(r.normal(size=(n, n))) * band)); a = a / a.std(); return np.clip(.5 + a * .22, 0, 1)


def pebbles(n, count, seed, lo, hi, bend):
    """Small stones that repeat at the edges: how high, and which one."""
    from scipy.spatial import cKDTree
    r = np.random.default_rng(seed); p = r.uniform(0, n, (count, 2)); s = r.uniform(lo, hi, count); g = np.stack(np.meshgrid(np.arange(n), np.arange(n), indexing='ij'), -1).reshape(-1, 2).astype(float); g = (g + (bend[..., None] - .5).reshape(-1, 1) * [hi * 1.6, -hi * 1.3]) % n; d, i = cKDTree(p, boxsize=n).query(g); return np.clip(1 - (d / s[i]) ** 2, 0, 1).reshape(n, n), i.reshape(n, n)


def slope(h, deep):
    a = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * deep; b = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * deep; v = np.stack([a, b, np.ones_like(a)], -1); v /= np.linalg.norm(v, axis=-1, keepdims=True); return np.stack([v[..., 0] * .5 + .5, v[..., 1] * .5 + .5, np.ones_like(a)], -1)          # the picture's first row is its top


def pictures(out):
    from PIL import Image
    n = SIZE; mix = lambda f, a, b: a + (np.asarray(b) - a) * f[..., None]; step = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-7) ** (1 / 2.4) - .055)
    def save(name, a): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f'{out}/textures/{name}.png', optimize=True)
    os.makedirs(out + '/textures', exist_ok=True); big, mid, fine, dust = hills(n, 2, 1), hills(n, 7, 2), hills(n, 34, 3, 1.1), hills(n, 4, 4, 1.9); p, i = pebbles(n, 520, 5, 5, 17, mid); tone = np.random.default_rng(6).uniform(.6, 1.5, 520)[i]; lines = np.abs(hills(n, 6, 7, 1.7) - .5); crack = step(lines, .016, .003) * step(big, .42, .60)
    c = mix(step(mid, .30, .70), np.array([.026, .021, .018]) * np.ones((n, n, 1)), (.088, .062, .041)); c = mix(step(big, .46, .70) * .85, c, (.016, .014, .013)); c = c * (.62 + .76 * fine[..., None]); ash = step(dust * .88 + fine * .12, .60, .84) * .42; c = mix(ash, c, (.235, .222, .205)); st = step(p, .06, .30); c = mix(st * .9, c, 0) + st[..., None] * .9 * np.array([.085, .078, .070]) * tone[..., None] * (.6 + .6 * p[..., None]); c = mix(crack * .85, c, (.006, .005, .005))
    h = mid * 9 + fine * 3.4 + p * 7 - crack * 6 + big * 5; ao = np.clip(1 - crack * .6 - step(p, 0, .05) * step(p, .22, .06) * .45, 0, 1); save('scorched_albedo', srgb(c * (.45 + .55 * ao[..., None]))); save('scorched_normal', slope(h, .42)); save('scorched_orm', np.stack([ao, .93 - .10 * st, 0 * ao], -1))
    # The marks, each half as wide as the picture: 0 pale ash, 1 burnt black with cinders, 2 four claws drawn through the earth, 3 cinders and splinters
    k = n // 2; y, x = np.meshgrid(np.linspace(1, -1, k), np.linspace(-1, 1, k), indexing='ij'); far = np.hypot(x, y); A, C, H = np.zeros((n, n)), np.zeros((n, n, 3)), np.zeros((n, n)); fl = hills(k, 26, 11, 1.4); md = hills(k, 4, 12, 2.1); rag = hills(k, 6, 13, 1.9)
    for w in range(4):
        if w == 0: a = far * .95 + (md - .5) * 1.5 + (fl - .5) * .28 < .60; col = mix(step(fl, .3, .7), np.ones((k, k, 1)) * [.105, .098, .090], (.235, .222, .202)); hh = fl * 3 + md * 3
        elif w == 1: a = far + (rag - .5) * 1.3 + (fl - .5) * .25 < .70; col = mix(step(fl, .52, .80), np.ones((k, k, 1)) * [.009, .008, .008], (.055, .045, .038)); hh = rag * 6 + fl * 4
        elif w == 2:
            a = np.zeros((k, k), bool); hh = np.zeros((k, k)); col = np.ones((k, k, 1)) * [.050, .035, .024]
            for j, (at, lo, hi) in enumerate(((-.54, -.62, .60), (-.18, -.80, .78), (.18, -.74, .84), (.52, -.50, .58))): run = np.clip((y - lo) / (hi - lo), 0, 1); wide = .075 * np.clip(np.minimum(run * 5, (1 - run) * 1.6), 0, 1); off = np.abs(x - at - .10 * (y ** 2) - .03 * (md - .5)); a |= (off + (rag - .5) * .05 < wide * 1.35) & (wide > .012); deep = np.clip(1 - off / np.maximum(wide, 1e-3), 0, 1); hh -= deep * 16; col = mix(np.clip(deep * 1.4, 0, 1), col, (.010, .008, .007)); col = mix(step(off, wide * .8, wide * 1.2) * (off < wide * 1.5), col, (.115, .082, .055))
        else:
            r = np.random.default_rng(31); a = np.zeros((k, k), bool); hh = np.zeros((k, k)); col = np.ones((k, k, 1)) * [.02, .018, .016]
            for j in range(95): px, py = np.clip(r.normal(0, .38, 2), -.9, .9); t = r.uniform(0, np.pi); l, b = (r.uniform(.05, .15), r.uniform(.010, .018)) if j % 3 == 0 else (r.uniform(.014, .036), r.uniform(.012, .030)); u, v = (x - px) * np.cos(t) + (y - py) * np.sin(t), -(x - px) * np.sin(t) + (y - py) * np.cos(t); d = 1 - np.maximum(np.abs(u) / l, np.abs(v) / b) - (fl - .5) * .5; new = d > 0; a |= new; hh = np.where(new, 4 + d * 9, hh); g = r.uniform(.5, 1.6); col[new] = np.array([.022, .019, .017]) * g if j % 4 else np.array([.21, .195, .17]) * g
        top, left = (0 if w // 2 else k), (k if w % 2 else 0); a = a & (np.maximum(np.abs(x), np.abs(y)) < .985); A[top:top + k, left:left + k] = a; C[top:top + k, left:left + k] = col * (.75 + .5 * fl[..., None]); H[top:top + k, left:left + k] = hh
    from scipy import ndimage as nd
    soft = nd.gaussian_filter(A, .9); save('scorch_marks_albedo', np.dstack([srgb(C), np.clip((soft - .5) * 1.6 + .5, 0, 1)])); save('scorch_marks_normal', slope(nd.gaussian_filter(H, .7), .30)); save('scorch_marks_orm', np.stack([np.ones((n, n)), np.full((n, n), .93), np.zeros((n, n))], -1))


if __name__ == '__main__': pictures(sys.argv[1])
