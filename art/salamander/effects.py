# SPDX-License-Identifier: MIT
"""Paints the pictures of the salamander's effects, vfx/salamander/*.png, out of its own sole and arithmetic. What plays them: blocks/salamander.vfx.json, shaders/salamander.hlsl.

  <python with scipy> art/salamander/effects.py <work with lod0.npz> [name ...]

print-soot   the mark its foot leaves: black where the pads stood, sooty round them
print-hot    the same foot white-hot: only for a moment
print-rim    what glows on: the edge of every pad and the cracks between them, broken up by the grain of the rock
print-last   what is left of that: crumbs along the edge
crack        the vent: a split in the rock, hot deep down
wet          a narrow wet stain that runs down rock to one point
puddle       wet ground
ripple       a small ring on water, never whole
ring         rings on the ground, even ones: hot air that spreads
wisp         a thread of hot air, 4 x 4 pictures
steam        a cloud of steam that opens and thins, 4 x 4
drop         of water
spark        a glowing crumb"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.spatial import ConvexHull

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art/vfx"))
import make_textures as t  # noqa: E402

t.OUT = ROOT / "packs/heights" / "vfx/salamander"
STEAM = 203                                                      # the seed whose cloud sits evenly
WIDE = .80                                                     # metres a print's picture is wide; the foot is .62


def sole(work, size=256, over=4):
    """Its left hind foot as it stands, seen from above, toes up: a mask."""
    q = np.load(work / "lod0.npz")
    P, F = q["hide.P"].astype(float), q["hide.F"].reshape(-1, 3).astype(int)
    T = P[F]
    T = T[(T[..., 1] < .072).all(1) & (T[..., 0] > 0).all(1) & (T[..., 2] < 0).all(1)]
    mid = (T.reshape(-1, 3).min(0) + T.reshape(-1, 3).max(0)) / 2
    n = size * over
    im = Image.new("L", (n, n))
    d = ImageDraw.Draw(im)
    for f in T:
        d.polygon([(n / 2 + (x - mid[0]) * n / WIDE, n / 2 - (z - mid[2]) * n / WIDE) for x, _, z in f], fill=255)
    m = np.asarray(im) > 127
    m = ndimage.binary_closing(np.pad(m, 80), iterations=12)[80:-80, 80:-80]
    y, x = np.nonzero(m[int(.72 * n):])                                                   # the heel has a notch where the leg begins: straight across it
    hull = ConvexHull(np.c_[x, y + int(.72 * n)])
    im = Image.fromarray(m)
    ImageDraw.Draw(im).polygon([(float(a), float(b)) for a, b in hull.points[hull.vertices]], fill=True)
    m = np.asarray(im)
    m = ndimage.gaussian_filter(m.astype(float), 9) > .5
    return m, over


def field(work):
    """Metres to the edge of the foot, above 0 inside; and where the weight lies: on the pads and the ball of the foot."""
    m, over = sole(work)
    px = WIDE / m.shape[0]
    d = (ndimage.distance_transform_edt(m) - ndimage.distance_transform_edt(~m)) * px
    d = ndimage.zoom(d, 1 / over, order=1)
    near = ndimage.gaussian_filter((d > .030).astype(float), 5)
    n = len(d)                                                                             # the ball of the foot ends in a bow, and not in a clean one
    y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    a, b = noises(n, 17, 3.2, 9.0)
    heel = t.smooth((y - .02) / .50)
    d = d - heel * np.clip(.004 + .070 * x ** 2 + .085 * (a - .42) + .045 * (b - .5), -.004, 1)
    return d, near / near.max()


def noises(size, seed, *scales):
    x, y = t.grid(size)
    table = t.lattice(seed)
    return [t.fbm(np.stack([x * s + 3.1, y * s + 5.7, np.full_like(x, .7 * s)], -1), table, 4) for s in scales]


def cracks(size, seed, n, wide):
    """The seams between random cells, 1 on a seam."""
    r = np.random.default_rng(seed)
    C = r.random((n, 2)) * 2.4 - 1.2
    x, y = t.grid(size)
    a, b = noises(size, seed + 1, 3.0, 3.7)
    p = np.stack([x + .22 * (a - .5), y + .22 * (b - .5)], -1)
    D = np.sort(np.linalg.norm(p[:, :, None] - C, axis=-1), -1)
    return np.exp(-((D[..., 1] - D[..., 0]) / wide) ** 2)


def edge(size, k=9):
    x, y = t.grid(size)
    return np.clip((1 - np.maximum(np.abs(x), np.abs(y))) * k, 0, 1)


def print_soot(work):
    d, weight = field(work)
    n = d.shape[0]
    a, b = noises(n, 21, 5.0, 16.0)
    e = d + (a - .5) * .030 + (b - .5) * .014
    inside, round_ = t.smooth((e + .004) / .016), np.exp(-np.clip(-e, 0, 1) / .026)
    alpha = np.clip(np.maximum(inside * (.86 + .14 * weight), round_ * .62 * (.5 + a)), 0, 1) * edge(n)
    v = .006 + .026 * b ** 2 + .012 * (1 - inside)                                            # char is black, soot a little brown
    t.save("print-soot", np.dstack([v * 1.25, v, v * .86, alpha]))


def print_hot(work):
    d, weight = field(work)
    n = d.shape[0]
    a, b = noises(n, 33, 6.0, 15.0)
    e = d + (a - .5) * .018
    v = t.smooth(e / .020) * (.45 + .75 * weight) * (.60 + .75 * b) + .34 * np.exp(-np.abs(e) / .030)
    v = np.clip(v, 0, 1) * edge(n)
    t.save("print-hot", np.dstack([np.ones_like(v), .42 + .52 * v, .10 + .62 * v ** 2, v]))


def print_rim(work):
    d, weight = field(work)
    n = d.shape[0]
    a, b = noises(n, 47, 5.0, 14.0)
    e = d + (a - .5) * .020
    c, g = noises(n, 53, 7.5, 26.0)
    e = e + (g - .5) * .016                                                                # its edge runs along the grain of the rock
    whole = t.smooth((c - .40) / .16)                                                      # here it still burns, there it is out
    line = np.exp(-((e - .005) / (.0050 + .0100 * b)) ** 2) * (.45 + .9 * a) * (.10 + .90 * whole) * (.55 + .8 * g)
    halo = .20 * np.exp(-np.abs(e - .002) / .020) * (.25 + .75 * whole)
    seams = cracks(n, 5, 70, .030) * t.smooth(e / .016) * (.25 + .85 * weight) * t.smooth((b - .28) / .3) * (.35 + .65 * t.smooth((g - .35) / .2))
    v = np.clip(np.maximum(line, .80 * seams) + halo, 0, 1) * edge(n)
    hot = np.clip(np.maximum(line, .7 * seams), 0, 1)
    t.save("print-rim", np.dstack([np.ones_like(v), .20 + .55 * hot ** 1.4, .03 + .40 * hot ** 3, v]))


def print_last(work):
    d, weight = field(work)
    n = d.shape[0]
    a, b, c, g = noises(n, 47, 5.0, 14.0, 9.0, 19.0)
    e = d + (a - .5) * .020
    where = np.maximum(np.exp(-((e - .008) / .020) ** 2), .75 * cracks(n, 5, 70, .045) * t.smooth(e / .016) * weight)
    crumbs = ndimage.gaussian_filter(t.smooth((g - .53) / .07) * t.smooth((c - .42) / .16), 1.0)
    v = np.clip(where * crumbs * (.5 + b) + .10 * where * t.smooth((c - .46) / .2), 0, 1) * edge(n)
    t.save("print-last", np.dstack([np.ones_like(v), .16 + .40 * v, .03 + .16 * v ** 2, v]))


def crack(_):
    n = 256
    x, y = t.grid(n)
    a, b, c = noises(n, 61, 2.6, 7.0, 18.0)
    bend = .30 * (a - .5) + .10 * (b - .5)
    way = np.abs(y - bend - .10 * np.sin(2.3 * x))
    wide = .075 * np.clip(1 - np.abs(x) ** 2.2, 0, 1) * (.45 + 1.1 * b)
    split = t.smooth(1.35 - way / np.maximum(wide, 1e-3))
    side = cracks(n, 9, 34, .035) * np.exp(-(np.hypot(x * .85, y * 1.35) / .52) ** 4) * t.smooth((c - .30) / .25)
    halo = np.exp(-(np.hypot(x * .8, (y - bend) * 1.7) / .52) ** 2)
    v = np.clip(np.maximum(split, .62 * side) + .30 * halo, 0, 1) * edge(n, 5)
    hot = np.clip(np.maximum(split, .5 * side), 0, 1)
    t.save("crack", np.dstack([np.ones_like(v), .16 + .66 * hot ** 1.5, .02 + .55 * hot ** 3, v]))


def wet(_):
    """4.4 m high and as wide as that, but wet only in the middle: a narrow stain that runs down to a point."""
    n = 512
    x, y = t.grid(n)
    a, b, c = noises(n, 71, 2.2, 6.0, 15.0)
    down = (1 - y) / 2                                                                    # 0 at its top, 1 at its foot
    way = .025 * np.sin(5.1 * y + 1.0) + .09 * (t.fbm(np.stack([np.full_like(x, 3.0), y * 2.4, np.zeros_like(x)], -1), t.lattice(73), 3) - .5)
    wide = (.018 + .070 * t.smooth(down / .35) * t.smooth((1.02 - down) / .62)) * (.75 + .6 * b)
    e = 1 - np.abs(x - way) / np.maximum(wide, .004)
    side = t.smooth((1 - np.abs(x - way + .045 * np.sin(7 * y)) / .014) / .8) * t.smooth((a - .50) / .1) * t.smooth((.55 - down) / .2) * t.smooth(down / .1)      # a thread that dries up beside it
    alpha = np.maximum(t.smooth(e / .60), .7 * side) * t.smooth(down / .10) * t.smooth((.985 - down) / .05)
    wave = lambda k, f: 2 * (t.fbm(np.stack([np.full_like(x, k), y * f, np.zeros_like(x)], -1), t.lattice(74), 3) - .5)
    runs = np.exp(-((x - way - .9 * wide * wave(1., 2.2)) / .0065) ** 2) + .8 * np.exp(-((x - way - .6 * wide - .7 * wide * wave(6., 3.1)) / .0045) ** 2) * t.smooth((a - .42) / .1)          # water that runs in it, and shines
    runs = np.clip(runs * t.smooth((c - .28) / .25) * t.smooth(e / .3), 0, 1)
    crust = np.exp(-((e + .10) / .22) ** 2) * t.smooth((b - .34) / .2) * t.smooth(down / .10) * t.smooth((.97 - down) / .10)             # what the water leaves where it dries: a pale edge
    v = .020 + .42 * runs * (.10 + 1.6 * b * t.smooth((noises(n, 79, 11.0)[0] - .38) / .2))
    rgb = np.stack([v * .82, v * .96, v * 1.04], -1) * (1 - crust[..., None]) + crust[..., None] * np.array([.36, .33, .26])
    t.save("wet", np.dstack([rgb, np.clip(np.maximum(alpha * (.80 + .20 * runs), .50 * crust), 0, 1)])[:, n // 4:3 * n // 4])


def puddle(_):
    n = 128
    x, y = t.grid(n)
    a, b = noises(n, 77, 2.4, 7.0)
    e = 1 - np.hypot(x, y * 1.12) / .78 + 1.1 * (a - .5) + .30 * (b - .5)
    alpha = t.smooth(e / .34) * edge(n, 6)
    v = .018 + .115 * t.smooth((e - .28) / .3) * (.4 + b)                                  # in its middle the water stands and holds some sky
    t.save("puddle", np.dstack([v * .78, v * .95, v * 1.10, alpha * .85]))


def ripple(_):
    n = 128
    x, y = t.grid(n)
    a, b = noises(n, 83, 1.7, 4.5)
    r = np.hypot(x, y) + .10 * (a - .5) + .04 * (b - .5)
    whole = lambda k: t.smooth((np.roll(a, k, 0) - .36) / .20)
    v = np.exp(-((r - .74) / .040) ** 2) * whole(0) + .6 * np.exp(-((r - .50) / .045) ** 2) * whole(41)
    t.save("ripple", np.dstack([np.ones((n, n, 3)), np.clip(v, 0, 1) * edge(n)]))


def ring(_):
    n = 128
    x, y = t.grid(n)
    r = np.hypot(x, y)
    a, = noises(n, 81, 3.0)
    v = (np.exp(-((r - .78) / .045) ** 2) + .55 * np.exp(-((r - .60) / .040) ** 2) + .25 * np.exp(-((r - .43) / .040) ** 2)) * (.45 + a)
    t.save("ring", np.dstack([np.ones((n, n, 3)), np.clip(v, 0, 1) * edge(n)]))


def wisp(_):
    """Drawn along the way it moves: long, thin, with a brighter thread in it, that waves and tears."""
    table, frames, n = t.lattice(91), [], 128
    x, y = t.grid(n * 2)
    for k in range(16):
        age = k / 15
        wave = .30 * (t.fbm(np.stack([np.full_like(x, 2.0), y * 1.2 - 1.6 * age, np.full_like(x, .9 * age)], -1), table, 3) - .5) * 2
        q = np.stack([(x - wave) * 4.2, y * 1.3 - 2.2 * age, np.full_like(x, 1.5 * age + 4)], -1)
        torn = t.fbm(q, table, 4)
        body = np.exp(-((x - wave) / .30) ** 2) * t.smooth((1 - np.abs(y)) / .62)
        v = np.clip(body * t.smooth((torn - .34 - .14 * age) / .34) * 1.15, 0, 1)
        thread = np.exp(-((x - wave - .10 * (torn - .5)) / .055) ** 2) * t.smooth((1 - np.abs(y)) / .7) * t.smooth((torn - .42) / .2)
        v = np.clip(.62 * v + .75 * thread, 0, 1) * np.clip((1 - np.abs(x)) * 6, 0, 1)
        frames.append(t.half(np.dstack([np.ones_like(v), .72 + .28 * thread, .46 + .50 * thread, v])))
    t.save("wisp", t.sheet(frames))


def steam(_):
    pictures = t.puff(seed=STEAM)
    t.save("steam", t.sheet(pictures))


def drop(_):
    n = 32
    x, y = t.grid(n)
    v = np.clip(np.exp(-(np.hypot(x, y) / .42) ** 2.4) * np.clip((1 - np.hypot(x, y)) * 4, 0, 1), 0, 1)
    t.save("drop", np.dstack([np.ones((n, n, 3)), v]))


def spark(_):
    n = 64
    x, y = t.grid(n)
    r = np.hypot(x, y)
    core, halo = np.exp(-(r / .17) ** 2.2), .34 * np.exp(-(r / .40) ** 1.6)
    v = np.clip(core + halo, 0, 1) * np.clip((1 - r) * 4, 0, 1)
    t.save("spark", np.dstack([np.ones_like(v), .46 + .52 * core, .14 + .72 * core ** 2, v]))


ALL = {f.__name__.replace("_", "-"): f for f in (print_soot, print_hot, print_rim, print_last, crack, wet, puddle, ripple, ring, wisp, steam, drop, spark)}

if __name__ == "__main__":
    work = Path(sys.argv[1])
    for name in sys.argv[2:] or ALL:
        ALL[name](work)
