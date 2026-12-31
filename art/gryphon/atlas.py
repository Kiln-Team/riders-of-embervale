# SPDX-License-Identifier: MIT
"""The gryphon's feathers, hair, beak, claws and eyes as the game draws them: their pictures and the parts of the model.

  PY art/gryphon/atlas.py [plume] [wing] [small] [--coat gold]         writes models/textures/gryphon/{plume,feather,small}_*.png

plume   sixteen small feathers and locks of hair, grey: their colours stand in the model's corners (paint.COATS), so one picture serves every place, and most of it every coat
feather the wing: the same cells as the pegasus's (gquill.py, painted by art/pegasus/feather_tex.py), the long flight feathers in their own colours, the coverts grey, coloured by the corners
small   beak, claws, eyes, the inside of the mouth"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent), str(HERE.parent / "kit/film")]
import game  # noqa: E402  first: the pegasus and the leopard have a game.py too
import gfeathers  # noqa: E402
import gquill  # noqa: E402
import paint  # noqa: E402
import plumage  # noqa: E402
import shape  # noqa: E402
from paint import lin, ramp, unit  # noqa: E402

COLS, LINES, CELL = 8, 2, (256, 512)
#        which outline (plumage.POINTS), -1: a lock of hair, or -2: four tufts of short fur beside each other; whether its middle is darker than its edge
CELLS = [(0, 0), (0, 0), (0, 0), (0, 1), (0, 1), (-2, 0), (-1, 0), (-1, 0), (1, 0), (1, 0), (1, 1), (1, 1), (2, 0), (2, 1), (2, 1), (2, 1)]


def wave(x, step, rng):
    r = rng.random(4096).astype("f4")
    q = x / step + 700
    i = np.floor(q).astype(int)
    f = q - i
    f = f * f * (3 - 2 * f)
    return r[i & 4095] * (1 - f) + r[(i + 1) & 4095] * f - .5


def one_feather(s, x, long, point, edged, rng):
    """A feather at places s along it (0 to 1) and x across (1: its widest) -> grey value, cover, height. long: its length in half widths."""
    e = plumage.outline(np.clip(s, 0, 1), point) * ((s > 0) & (s < 1))
    x = x - .07 * rng.normal() * np.clip(s, 0, 1) ** 2
    ax, side = np.abs(x), np.where(x > 0, 0, 57.)
    c = s * long - ax * 1.25 - .30 * ax * ax                                                                # where on the shaft the barb at this place begins
    fine, mid, wide = wave(c + side, .045, rng), wave(c + side, .13, rng), wave(c + side, .5, rng)
    barb = .5 + .5 * np.sin(6.283 * (c + .010 * wave(ax * 6 + side, 1., rng)) / .085 + 2.2 * mid)               # one beside the other, each a fine ridge
    r = ax / np.maximum(e, 1e-4)
    rag = e * (1 + .045 * mid + .07 * wide + .05 * fine) * .97
    cover = ramp(rag - ax, -.02, .03) * (e > 0)
    for _ in range(rng.integers(1, 4)):                                                                    # here and there the barbs part from the edge inwards
        c0, r0, g, sd = rng.uniform(.9, long * .8), rng.uniform(.45, .8), rng.uniform(.025, .060), rng.random() < .5
        cut = ramp(1 - np.abs(c + .03 * np.sin(ax * 9) - c0) / np.maximum(g * np.maximum((r - r0) / (1 - r0), 0) ** .8, 1e-5), 0, .4)
        cover = cover * (1 - cut * ((x > 0) == sd) * (r > r0))
    down = ramp(.26 - s, 0, .16)                                                                           # loose down at the root
    cover = cover * (1 - down * ramp(.18 - fine - mid, -.05, .25) * ramp(r, .25, .7))
    shaft = ramp(.045 * (1 - .75 * s) + .010 - ax, -.010, .012) * (s < .97)
    beside = ramp(.130 * (1 - .60 * s) - ax, -.05, .05) * (1 - shaft) * (s < .95)                          # the vane falls towards its shaft
    v = .93 + .12 * fine + .13 * mid + .12 * wide + .13 * (barb - .5) * ramp(r, .05, .3)
    tip = ramp(s + .06 * wide, .66, .98)
    if edged:
        rim = np.maximum(ramp(r + .12 * mid + .20 * wide + .05 * fine, .30, 1.0), tip ** 1.3)
        v = v * (.50 + .50 * rim) * (1 + .16 * shaft - .28 * beside)
    else:
        v = v * (.84 + .16 * np.maximum(ramp(r, .15, .9), tip)) * (1 + .12 * shaft - .32 * beside)
    v = v * (.70 + .30 * ramp(s, .04, .50))                                                                # its root lies in the shade of the others
    return np.clip(v, .02, 1), np.clip(cover, 0, 1), .30 * fine + .40 * mid + .5 * wide + .34 * barb * ramp(r, .05, .3) - 1.1 * ax ** 1.6 + 1.1 * shaft - .35 * beside


#         a card shows, by its number in CELLS: (root along, root across, leaning outward in degrees, length, half width), in half widths of the card, the lowest first
ONE = [(0, 0, 0, 3.56, .98)]
BUNCH = {1: [(.04, -.34, -5, 2.75, .52), (0, .10, 1, 3.56, .80)], 4: [(.04, .34, 5, 2.85, .52), (0, -.10, -1, 3.56, .80)], 9: [(.04, .34, 5, 2.9, .56), (0, -.12, -1, 3.56, .82)], 11: [(.04, -.34, -5, 2.9, .56), (0, .12, 1, 3.56, .82)]}


def small_feather(kind, edged, seed, w, h, bunch=ONE):
    """-> grey value, cover, height [h, w]"""
    rng = np.random.default_rng(seed)
    S = np.broadcast_to(((np.arange(h) + .5) / h * 3.6)[:, None], (h, w))
    X = np.broadcast_to((((np.arange(w) + .5) / w - .5) / plumage.FILL)[None], (h, w))
    V, A, H = np.full((h, w), .3), np.zeros((h, w)), np.zeros((h, w))
    for a, b, lean, long, hw in bunch:
        t = np.radians(lean * rng.uniform(.6, 1.3))
        long, hw = long * rng.uniform(.90, 1.0), hw * rng.uniform(.92, 1.05)
        s, x = ((S - a) * np.cos(t) + (X - b) * np.sin(t)) / long, (-(S - a) * np.sin(t) + (X - b) * np.cos(t)) / hw
        v, c, z = one_feather(s, x, long / hw, plumage.POINTS[kind], edged, rng)
        v = v * rng.uniform(.88, 1.)
        shade = 1 - .35 * ramp(np.maximum(c - A, 0), 0, 1) * 0
        V, H, A = V * shade * (1 - c) + v * c, H * (1 - c) + (z + .8) * c, np.maximum(A, c)
    return V, A, H


def lock(seed, w, h, count=420):
    """A lock of long hair: closed and soft, its end in a few loose points."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[:h, :w].astype("f4")
    y, x = (y + .5) / h, (x + .5) / w - .5
    ends = np.sort(rng.uniform(-.24, .24, 7))
    streak = wave(x * 9 + .6 * np.sin(3 * y + seed) * y, .10, rng) + .6 * wave(x * 9 + .4 * y, .03, rng)
    half = .43 * np.minimum(1, (y + .10) / .22) ** .5 * np.clip(1 - y ** 2.6, 0, 1) ** .75
    cover = ramp(half * (1 + .35 * streak * ramp(y, .1, .7)) - np.abs(x), -.004, .012) * ramp(.66 - y + .30 * streak, 0, .05)
    v, H = .74 + .16 * streak, .5 + .3 * streak
    t = np.linspace(0, 1, h * 2)
    for k in range(count):
        a = np.clip(rng.normal(0, .20), -.41, .41)
        b = ends[np.argmin(abs(ends - a * .75))]
        ln = np.clip((1 - .45 * (abs(a) * 2.3) ** 1.6) * (.62 + .38 * rng.random() ** .7), .3, .99)
        px = (.5 + a + (b - a) * .60 * t ** 1.6 + .015 * np.sin(rng.uniform(0, 6.28) + 5 * t) * t) * (w - 1)
        thick, py = rng.uniform(2.2, 4.6) * (w / 256) * (1 - .70 * t ** 1.8), (t * ln * (h - 1)).astype(int)
        shade = rng.uniform(.64, 1.) * (.78 + .22 * ramp(t, 0, .4))
        for o in range(-6, 7):
            ix = np.floor(px).astype(int) + o
            d = np.abs(ix + .5 - px)
            q = np.clip(thick / 2 + .5 - d, 0, 1)
            ok = (q > .02) & (ix >= 0) & (ix < w)
            y_, x_, q = py[ok], ix[ok], q[ok]
            v[y_, x_] = v[y_, x_] * (1 - q) + shade[ok] * q
            H[y_, x_] = H[y_, x_] * (1 - q) + q * (k / count + 1.0 * (1 - (d[ok] / np.maximum(thick[ok], .5)) ** 2))
            cover[y_, x_] = np.maximum(cover[y_, x_], q)
    return v, cover, H


def tufts(seed, w, h, four=4):
    """Short fur, four tufts beside each other: single hairs that gather a little, their roots and tips at unequal heights, so that neither end of the card is a line."""
    out = []
    for j in range(four):
        rng, n = np.random.default_rng(seed + 10 * j), w // four
        v, cover, H, t = np.full((h, n), .86), np.zeros((h, n)), np.zeros((h, n)), np.linspace(0, 1, h * 2)
        ends = np.sort(rng.uniform(.10, .90, 5 + j % 3))
        tall = rng.uniform(.66, 1., len(ends))
        for k in range(40):
            a = np.clip(rng.normal(.5, .25), .06, .94)
            b = int(np.argmin(np.abs(ends - a) + rng.normal(0, .06, len(ends))))
            edge = (abs(a - .5) * 2) ** 1.7
            lo = rng.uniform(0, .16) + .16 * edge * rng.random()
            hi = np.clip(tall[b] * (1 - .40 * edge) * (.55 + .45 * rng.random() ** .6), lo + .25, .985)
            px = np.clip(a + (ends[b] - a) * .55 * t ** 1.4 + .03 * np.sin(rng.uniform(0, 6.28) + 4 * t) * t, .03, .97) * (n - 1)
            thick = rng.uniform(5.0, 8.0) * (n / 128) * np.minimum(1, (t + .06) / .16) * (1 - .72 * t ** 1.8)
            py = ((lo + (hi - lo) * t) * (h - 1)).astype(int)
            shade = rng.uniform(.80, 1.) * (.90 + .10 * ramp(t, 0, .6))
            for o in range(-5, 6):
                ix = np.floor(px).astype(int) + o
                d = np.abs(ix + .5 - px)
                q = np.clip(thick / 2 + .5 - d, 0, 1)
                ok = (q > .02) & (ix >= 0) & (ix < n)
                y_, x_, q = py[ok], ix[ok], q[ok]
                v[y_, x_] = v[y_, x_] * (1 - q) + shade[ok] * q
                H[y_, x_] = H[y_, x_] * (1 - q) + q * (.5 * k / 40 + .8 * (1 - (d[ok] / np.maximum(thick[ok], .5)) ** 2))
                cover[y_, x_] = np.maximum(cover[y_, x_], q)
        out.append((v, cover, H))
    return [np.concatenate([q[i] for q in out], 1) for i in range(3)]


def bump(H, k):
    gy, gx = np.gradient(H)
    n = np.stack([-gx * k, gy * k, np.ones_like(H)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def plume(save, bleed):
    k = 2
    w, h = CELL[0] * k, CELL[1] * k
    A, V, H = (np.zeros((LINES * h, COLS * w), "f4") for _ in range(3))
    for i, (kind, edged) in enumerate(CELLS):
        at = (slice(i // COLS * h, (i // COLS + 1) * h), slice(i % COLS * w, (i % COLS + 1) * w))
        V[at], A[at], H[at] = tufts(100 + i, w, h) if kind == -2 else lock(100 + i, w, h) if kind < 0 else small_feather(kind, edged, 100 + i, w, h, BUNCH.get(i, ONE))
        A[at][:, [0, 1, -1, -2]] = 0
        A[at][[-1, -2, -3]] = 0
    n = bump(H, 1.4)
    half = lambda a: a.reshape(LINES * h // k, k, COLS * w // k, k, -1).mean((1, 3))  # noqa: E731
    have = A > .3
    V, n = bleed(V, have, 24), bleed(n, have, 24)
    a = np.clip(half(A) * 1.25, 0, 1)
    save("plume_albedo.png", np.concatenate([np.repeat(half(V), 3, -1), a], -1), "one")
    save("plume_normal.png", unit(half(n)) * .5 + .5)


def covert(f):
    """A feather that covers the wing: a dark middle, its edges light, grey; the corners bring the colour."""
    s, r = f["s"], f["r"]
    rim = np.maximum(ramp(r + .16 * f["mid"] + .14 * f["wide"] + .08 * f["fine"], .28, 1.0), ramp(s + .06 * f["wide"], .70, 1.0) ** 1.3)
    v = (.92 + .22 * f["fine"] + .16 * f["mid"] + .10 * f["wide"]) * (.42 + .58 * rim) * (1 - .30 * f["quill"] - .20 * f["groove"] * (1 - f["quill"]))
    v = v * (1 - f["dn"] * .15) * (.45 + .55 * ramp(s, -.02, .50))
    return np.repeat(np.clip(v, .02, 1)[..., None], 3, -1)


def wing(save, C):
    """The pegasus's painter, with this animal's cells."""
    sys.path.insert(0, str(HERE.parent / "pegasus"))
    sys.modules["quill"] = gquill
    import feather_tex as T
    N = gquill.PX
    im, al, H, O, R, D = np.zeros((N, N, 3), "f4"), np.zeros((N, N), "f4"), np.zeros((N, N), "f4"), np.ones((N, N), "f4"), np.full((N, N), .7, "f4"), np.ones((N, N), "f4")
    im[:] = lin(C["feather"]["vane"])
    for kind, (cells, L, W) in gquill.CELLS.items():
        for v, (x, y, w, h) in enumerate(cells):
            f = T.feather(kind, v, w, h)
            d = (slice(y, y + h), slice(x, x + w))
            al[d], H[d], O[d], R[d], D[d] = f["alpha"], f["H"], .60 + .40 * T.ss(0, .3, f["s"]), .60 + .10 * f["fine"] + .06 * f["mid"] - .16 * f["quill"] + .10 * f["dn"], h / L
            if kind in "MLC":                                                # the small soft ones are dull: a shine on them was a pale sheet against the sun
                R[d] = .80 + .08 * f["fine"] + .05 * f["mid"] - .10 * f["quill"] + .06 * f["dn"]
            f["c"] = covert(f) if kind in "GMLC" else T.colour(f, C["feather"], kind, v)
            if "bar" in C["feather"] and kind in ("PO", "PI", "S", "T"):      # pale bars across the long feathers, broad inwards, gone before the dark tip
                y_ = f["s"] * {"PO": 6.2, "PI": 6.0, "S": 5.0, "T": 4.4}[kind] + .22 * f["wide"] + .10 * f["mid"] + .10 * f["r"] + .2 * v
                k_ = ramp(np.abs(y_ % 1 - .5), .30, .16) * ramp(f["s"], .10, .24) * (1 - ramp(f["s"], .74, .86)) * (.92 - .55 * f["lead"]) * (1 - .7 * f["quill"]) * (1 - .45 * ramp(f["r"], .75, 1.))
                f["c"] = f["c"] * (1 - .62 * k_[..., None]) + lin(C["feather"]["bar"]) * (.85 + .3 * f["fine"])[..., None] * .62 * k_[..., None]
            im[d] = f["c"]
            if (kind, v) == ("L", 0):
                first = f
    tx, ty, tw, th = gquill.TILE
    d = (slice(ty, ty + th), slice(tx, tx + tw))
    im[d], H[d] = T.tile(first, tw, th)
    al[d], D[d] = 1, 1100
    gy, gx = (np.roll(H, -1, 0) - np.roll(H, 1, 0)) * .5 * D, (np.roll(H, -1, 1) - np.roll(H, 1, 1)) * .5 * D
    n = np.stack([-gx, gy, np.ones_like(H)], -1)
    n[al < .02] = (0, 0, 1)
    save("feather_albedo.png", np.concatenate([im, np.clip(al, 0, 1)[..., None]], -1), True)
    half = lambda a: a.reshape(N // 2, 2, N // 2, 2, -1).mean((1, 3))  # noqa: E731
    save("feather_normal.png", unit(half(unit(n))) * .5 + .5)
    save("feather_orm.png", half(np.clip(np.stack([O, R, 0 * R], -1), 0, 1)))


# ------------------------------------------------------------------------------------------------------------------- the small picture: 1024 x 1024
# beak: left half (u across: 0 the ridge, 1 the edge; v along: 0 the root, 1 the tip); right half: eye above, claws and the lips below, the lids under those
def pores(u, v, step, rng):
    """Skin as on a bird's cere: 1 on the small pads, 0 in the lines between them. step: how wide a pad is, in u and v."""
    from scipy.spatial import cKDTree
    a, b = (np.arange(-1, int(1 / q) + 3) for q in step)
    X = np.stack(np.meshgrid(a, b), -1).reshape(-1, 2) + rng.uniform(-.42, .42, (len(a) * len(b), 2))
    d = cKDTree(X).query(np.stack([u / step[0], v / step[1]], -1), k=2, workers=8)[0]
    return ramp(d[..., 1] - d[..., 0], .04, .52)


def small(save, C):
    n = 2048
    v, u = np.mgrid[:n, :n] / n + .5 / n
    rng = np.random.default_rng(5)
    a, rough, H = np.zeros((n, n, 3)), np.full((n, n), .42), np.zeros((n, n))
    yellow, slate, dark = (lin(k) for k in C["beak"])
    streak = wave(u * 60 + 2.0 * wave(v * 4, .9, rng), .9, rng) + .6 * wave(u * 160 + v * 6, .8, rng)
    k = u / .5
    to = .33 + .30 * ramp(k, .30, .80) + .03 * wave(k * 3, 1., rng) + .015 * streak                              # the yellow reaches far along the mouth, the dark is only the hook
    t = np.clip((v - to) / (1 - to), -1, 1)
    edge = ramp(t, -.010, .014)                                                                             # the skin ends there, the horn begins: a clear line, a little shade on it
    c = yellow * (1 - .16 * ramp(t, -.16, -.01) * (1 - edge))[..., None] * (1 - edge)[..., None] + slate * edge[..., None]
    c = c * (1 - .34 * edge * (1 - ramp(t, .015, .075)))[..., None]
    c = c * (1 - ramp(t, .15, .85))[..., None] + dark * ramp(t, .15, .85)[..., None]
    p, q = k - .444, v - .262                                                                                 # the nostril: a slanting oval, dark inside, its edge a little lighter
    p, q = (p * .82 + q * .57) / .062, (q * .82 - p * .57) / .034
    hole = np.hypot(p, q)
    round_ = np.arctan2(q, p)
    soft = 1 - edge                                                                                          # the cere: small pads, folds that run round it at the brow and round the nostril, a duller skin than the horn
    left = u < .5
    pad = np.zeros((n, n))
    pad[left] = pores(k[left], v[left], (.030, .0135), rng)
    fold = wave(v * 26 + .8 * wave(k * 5, 1., rng), .9, rng) * (.25 + .75 * ramp(v, .20, .03)) + .8 * np.sin(9 * hole + 1.5 * wave(round_ * 2, 1., rng)) * ramp(hole, 2.9, 1.5) * ramp(hole, 1.1, 1.4)
    c = c * (1 + soft * (.10 * (pad - .7) + .07 * fold) + .16 * ramp(hole, 1.9, 1.25) * soft)[..., None]
    c = c * (1 - ramp(hole, 1.16, .92) * (.62 + .36 * ramp(hole, .95, .55)))[..., None]                      # it goes in: first a brown wall, then black
    c = c + soft[..., None] * lin(C["mouth"]) * (.10 * ramp(wave(v * 9, 1., rng) + wave(k * 7, 1., rng), .3, 1.4))[..., None]
    a, rough = c * (1 + .16 * streak * (.35 + .65 * edge))[..., None], .40 + .10 * streak + soft * (.12 + .10 * (1 - pad))
    H = .8 * streak * (.12 + .88 * edge) - 2.2 * edge * (1 - ramp(t, .10, .5)) + soft * (1.5 * pad + 1.5 * fold + 5.0 * np.exp(-((hole - 1.28) / .24) ** 2)) - 9.0 * ramp(hole, 1.16, .60)
    right = u >= .5
    # the eye
    x, y = (u - .75) / .235, (v - .25) / .235
    r, w = np.hypot(x, y), np.arctan2(y, x)
    rays = sum(np.sin(q * w + rng.uniform(0, 6.28) + 2.5 * r * rng.normal()) * rng.uniform(.4, 1) for q in (19, 29, 37, 53, 71, 97, 131)) / 3.4
    inner, outer = (lin(q) for q in C["iris"])
    PUPIL, IRIS = .245, .64
    e = inner * (1 - ramp(r, .34, IRIS))[..., None] + outer * ramp(r, .34, IRIS)[..., None]
    e = e * (1 + .34 * rays)[..., None] * (.40 + .68 * ramp(y, -.60, -.02))[..., None]                       # under the brow it lies in the shade
    e = e * (1 - ramp(r, IRIS * .90, IRIS))[..., None] + lin(C["sclera"]) * ramp(r, IRIS * .90, IRIS)[..., None]
    e = e * (1 - .50 * ramp(r, IRIS * .74, IRIS * .96) * ramp(r, IRIS * 1.02, IRIS * .96))[..., None]        # a dark ring where the iris ends, and one round the pupil: it lies behind the clear skin of the eye
    e = e * (1 + .55 * ramp(y, .10, .42) * ramp(r, .60, .44) * ramp(r, PUPIL, .36))[..., None]                # light that came in above gathers below
    e = e * (1 - .45 * ramp(r, PUPIL + .075, PUPIL + .01))[..., None]
    e = e * ramp(r, PUPIL - .015, PUPIL + .015)[..., None] + .002
    eye = right & (v < .5)
    a[eye], rough[eye], H[eye] = e[eye], .06, 0
    # claws: u across, v along from the root to the tip
    root, tip = (lin(q) for q in C["claw"])
    cl = right & (v >= .5) & (u < .75)
    t = np.clip((v - .5) / .5, 0, 1)
    c = root * (1 - ramp(t, .10, .55))[..., None] + tip * ramp(t, .10, .55)[..., None]
    s2 = wave(u * 90, .8, rng) + .5 * wave(u * 260, .8, rng)
    a[cl], rough[cl], H[cl] = (c * (1 + .35 * s2)[..., None])[cl], (.34 + .10 * s2)[cl], (.8 * s2)[cl]
    # the lips: u along the mouth from the bill to its corner, v round them from below; in the middle the two meet
    mouth = right & (v >= .5) & (u >= .75) & (v < .75)
    s_, w = np.clip((u - .77) / .21, 0, 1), np.clip((v - .52) / .21, 0, 1) * 2 - 1
    far = ramp(s_, .62, 1.)                                                    # towards the corner it is softer, more folded, redder
    cut = np.abs(w + .02 * wave(u * 60, 1., rng))
    across = wave(u * 260 + 2.2 * wave(v * 30, 1., rng), 1., rng) * (.35 + .65 * far) + .5 * wave(u * 620, 1., rng)
    along = wave(v * 210 + 1.2 * wave(u * 40, 1., rng), 1., rng)
    pad = np.zeros((n, n))
    pad[mouth] = pores(u[mouth], v[mouth], (.0062, .0085), rng)
    c = yellow * (1 + .10 * (pad - .7) + .10 * across + .06 * along)[..., None]
    c = c * (1 - .50 * far * ramp(cut, .55, .05))[..., None] + lin(C["mouth"]) * (.42 * far * ramp(cut, .60, .10) + .16 * ramp(cut, .30, .04))[..., None]
    c = c * (1 - .72 * ramp(cut, .17, .03))[..., None]
    a[mouth], rough[mouth] = c[mouth], (.52 - .10 * ramp(cut, .30, .05) + .08 * (1 - pad))[mouth]
    H[mouth] = (1.2 * pad + 2.4 * across + 1.3 * along - 5.0 * ramp(cut, .22, .02))[mouth]
    lid = right & (u >= .75) & (v >= .75)                                      # the lids: v from the rim outwards; the rim is wet
    t = np.clip((v - .77) / .21, 0, 1)
    fold = wave(v * 95 + 1.4 * wave(u * 24, 1., rng), 1., rng) + .6 * wave(v * 230 + wave(u * 60, 1., rng), 1., rng)
    c = lin(C["rim"]) * (1 - ramp(t, .07, .20))[..., None] + lin(C["lid"]) * ramp(t, .07, .20)[..., None]
    c = c + lin(C["mouth"]) * (.05 * ramp(t, .075, .03))[..., None]
    a[lid], rough[lid] = (c * (.95 + .22 * fold + .16 * wave(u * 180 + 2 * wave(v * 60, 1., rng), 1., rng))[..., None])[lid], (.12 + .46 * ramp(t, .05, .16) + .06 * fold)[lid]
    H[lid] = (2.0 * fold * ramp(t, .08, .22))[lid]
    half = lambda q: q.reshape(n // 2, 2, n // 2, 2, -1).mean((1, 3))  # noqa: E731
    save("small_albedo.png", np.clip(half(a), 0, 1), True)
    save("small_normal.png", unit(half(bump(H, 1.1))) * .5 + .5)
    save("small_orm.png", half(np.stack([np.ones((n, n)), np.clip(rough, .05, 1), np.zeros((n, n))], -1)))


# ------------------------------------------------------------------------------------------------------------------- the model
def shares(z, part, order):
    J, w = z[part + ".J"].astype(int), z[part + ".W"].astype(float)
    W = np.zeros((len(J), len(order)), "f4")
    to = np.array([order.index(str(n)) for n in z["names"]])
    np.add.at(W, (np.arange(len(J))[:, None], to[J]), w)
    return W


def small_plumage(z, C, order):
    """Breast, neck, shoulders, cuffs, ears, tuft."""
    out, rng = [], np.random.default_rng(3)
    for part in ("plume", "hair"):
        own, uv = z[part + ".own"].astype(float), z[part + ".UV"].astype(float)
        root, r, line, what = own[:, :3], own[:, 3], own[:, 4].astype(int), own[:, 5].astype(int)
        q = paint.field(root, C["plume"], .09)
        colour, edged = q[:, :3] * (1 - .62 * paint.stern(root))[:, None], q[:, 3]
        dice = np.modf(r * 7.77)[0]
        pattern = np.where(what == 3, 0, np.where((what == 2) | (what == 4), 0, (edged + .30 * (dice - .5) > .42).astype(int)))
        cell = np.zeros(len(uv), int)
        for i in np.unique(np.c_[line, pattern, what == 3], axis=0):
            pick = [k for k, (o, e) in enumerate(CELLS) if (o == -1 if i[2] else (o == i[0] and e == i[1]))]
            m = (line == i[0]) & (pattern == i[1]) & ((what == 3) == bool(i[2]))
            cell[m] = np.array(pick)[(np.modf(r[m] * 31.7)[0] * len(pick)).astype(int)]
        s = uv[:, 1:]
        e_, across = {k: lin(v) for k, v in C["ear"].items()}, np.abs(uv[:, :1] - .5) / plumage.FILL
        for w, base, much in ((2, e_["out"], .55 * ramp(s, .35, 1.) + .25 * ramp(across, .3, 1.)), (4, e_["inside"], .34 * ramp(s, .60, 1.)), (5, e_["out"] * .55 + e_["edge"] * .45, .20 + .70 * ramp(s, .15, .80))):
            colour = np.where((what == w)[:, None], base * (1 - much) + e_["edge"] * much, colour)
        t = [lin(k) for k in C["tuft"]]
        along = paint.on_tail(root)[0][:, None]
        tail = np.stack([np.interp(along[:, 0], [a for a, _ in C["tail"]], [lin(h)[i] for _, h in C["tail"]]) for i in range(3)], 1)
        lead = np.clip(1.6 * (along - .70) + s * .60, 0, 1)
        if "scallop" in C:                                               # a white breast with a dark edge to each feather, stronger farther down
            pale = ramp(colour.mean(1), .30, .55) * ramp(root[:, 2], .35, .55) * ramp(2.02 - root[:, 1], 0, .25) * (what < 2)
            colour = colour + (lin(C["scallop"][0]) - colour) * (C["scallop"][1] * pale * (dice > .22))[:, None] * ramp(s, .66, .92)
        colour = np.where((what == 3)[:, None], tail * (1 - ramp(lead, .05, .50)) + t[0] * ramp(lead, .05, .50) * (1 - ramp(lead, .45, 1.)) + t[1] * ramp(lead, .45, 1.), colour)
        colour = colour * (1 + np.where(what == 3, .20, .26) * (np.modf(r * 13.3)[0] - .52))[:, None]
        colour = np.where((what == 3)[:, None], colour * 1.3 * np.modf(own[:, 4:5])[0], colour)                    # the tail's locks: dark where they come out of the brush
        # lighter towards the light, darker below: the shade of the ones that lie over it
        UV = np.stack([(cell % COLS + np.clip(uv[:, 0], .004, .996)) / COLS, (cell // COLS + .004 + .992 * uv[:, 1]) / LINES], 1)
        out.append(dict(P=z[part + ".P"].astype(float), N=z[part + ".N"].astype(float), UV=UV, F=z[part + ".F"], D=shares(z, part, order), C=np.clip(colour, 0, 1)))
    return out


PELT, FRINGE = (3000, 950), (1000, 320)                                 # tufts that lie on the coat, and those that hang free where it ends, by level
BENDS = .040                                                             # metres; a longer one has a corner more to bend at
#        place on the lion, how close its tufts stand, how much longer they are than the painted hair
THICK = [((0, 1.74, -.45), 1.5, 1.25), ((0, 1.74, -1.02), 1.7, 1.3), ((.16, 1.70, -.80), 1.4, 1.2), ((.32, 1.45, -.98), 1.0, 1.1), ((.30, 1.42, -.40), .55, 1.), ((.34, 1.12, -.95), .9, 1.1), ((.32, .90, -.75), .7, 1.), ((.24, 1.28, -1.36), 1.7, 1.5),
         ((.22, 1.02, -1.26), 1.8, 1.6), ((0, 1.47, -1.37), 1.7, 1.35), ((0, 1.00, -.30), 1.3, 1.3), ((0, 1.03, -.70), 1.2, 1.3), ((.26, 1.05, -.40), 1.1, 1.2), ((.28, .62, -1.10), .55, 1.), ((.27, .50, -1.32), 1.5, 1.5), ((.26, .32, -1.23), .8, 1.1),
         ((.26, .12, -1.02), .30, .8), ((.26, .07, -.86), .15, .7), ((.09, 1.10, -.85), .35, 1.), ((0, .93, .25), .6, 1.)]


class Skin:
    """The coat as this level of the model has it. What lies half a millimetre over it must be laid on these triangles and move with them, not with the sculpture they stand for."""

    def __init__(self, body):
        self.q, self.T = body, body["P"][body["F"]]
        self.t = cKDTree(self.T.mean(1))
        im = next(p for p in (d / (f"{game.COAT}_" * (game.COAT != game.FIRST) + "coat_albedo.png") for d in (game.TEX, game.ROOT / "packs/heights/models/textures/gryphon")) if p.exists())
        self.im = lin_picture(Image.open(im).convert("RGB").resize((256, 256), Image.BOX))

    def under(self, X):
        """-> the nearest place on it, its normal there, how far X stands over it, shares by joint, colour of the finished coat, how far away it is."""
        i = self.t.query(X, k=14, workers=8)[1]
        a, b, c = (self.T[i][:, :, k] for k in range(3))
        ab, ac, p = b - a, c - a, X[:, None] - a
        d00, d01, d11, d20, d21 = ((u * v).sum(2) for u, v in ((ab, ab), (ab, ac), (ac, ac), (p, ab), (p, ac)))
        m = np.maximum(d00 * d11 - d01 * d01, 1e-18)
        v, w = (d11 * d20 - d01 * d21) / m, (d00 * d21 - d01 * d20) / m
        s = np.clip(np.stack([1 - v - w, v, w], 2), 0, None)                                              # beyond an edge: about where it is on it
        s /= s.sum(2, keepdims=True)
        at_ = a * s[..., :1] + b * s[..., 1:2] + c * s[..., 2:]
        k, r = np.linalg.norm(at_ - X[:, None], axis=2).argmin(1), np.arange(len(X))
        f, s, at_ = self.q["F"][i[r, k]], s[r, k][..., None], at_[r, k]
        N = unit((self.q["N"][f] * s).sum(1))
        uv = (self.q["UV"][f] * s).sum(1) * 256 - .5
        x, y = (np.clip(uv[:, j], 0, 254.99) for j in (0, 1))
        ix, iy, fx, fy = x.astype(int), y.astype(int), (x % 1)[:, None], (y % 1)[:, None]
        C = (self.im[iy, ix] * (1 - fx) + self.im[iy, ix + 1] * fx) * (1 - fy) + (self.im[iy + 1, ix] * (1 - fx) + self.im[iy + 1, ix + 1] * fx) * fy
        return at_, N, ((X - at_) * N).sum(1), (self.q["D"][f] * s).sum(1), C, np.linalg.norm(X - at_, axis=1)


def lin_picture(im):
    a = np.asarray(im).astype(float) / 255
    return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)


def greys(cells):
    """How light the picture of some cells is, where there is something: a tuft's own colour is divided by it, so on the whole it is as light as the coat it lies on."""
    p = next(d / "plume_albedo.png" for d in (game.TEX, game.ROOT / "packs/heights/models/textures/gryphon") if (d / "plume_albedo.png").exists())
    im = Image.open(p)
    a, v = np.asarray(im)[..., 3] > 128, lin_picture(im.convert("RGB"))[..., 0]
    h, w = a.shape[0] // LINES, a.shape[1] // COLS
    return [float(v[c // COLS * h:(c // COLS + 1) * h, c % COLS * w:(c % COLS + 1) * w][a[c // COLS * h:(c // COLS + 1) * h, c % COLS * w:(c % COLS + 1) * w]].mean()) for c in cells]


def strips(k, rows):
    I = np.concatenate([[(2 * r, 2 * r + 1, 2 * r + 2), (2 * r + 1, 2 * r + 3, 2 * r + 2)] for r in range(rows - 1)])
    return (I[None] + 2 * rows * np.arange(k)[:, None, None]).reshape(-1, 3)


def faced(q):
    """Every triangle wound so that its front looks where its corners' normals look: where back faces are lit the other way round, one the wrong way would be dark."""
    P, F = q["P"], q["F"]
    g = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    back = (g * q["N"][F].sum(1)).sum(1) < 0
    return q | {"F": np.where(back[:, None], F[:, ::-1], F)}


def pelt(level, C, order, body, room=65535):
    """The lion's fur where one sees that it is fur. fringe(): long loose tufts where its outline is. Here: flat ones over croup, haunch and tail, along the belly, behind thighs and hocks. Each begins as one of the painted hairs (paint.fur), in its place and way,
    in the colour of the finished coat there, and lies so close that it throws no shadow and shows no underside. room: how many corners the part still has."""
    f, rng, on = game.Fine(), np.random.default_rng(17), Skin(body)
    R = paint.Regions(f.D, f.S)
    hang = fringe(level, C, f, R, on, FRINGE[level])
    room -= len(hang["P"])
    q = paint.fur(C, f.P, f.F, f.N, f.D, R, 60000, rng)
    X, M, d, long = q["X"], q["n"], q["D"], q["long"]
    near = f.t.query(X[:, 0], workers=8)[1]
    at, tailed = paint.on_tail(d)[0], R.tailed[near]
    k = plumage.mixed(d, np.array([a for a, *_ in THICK], float), np.array([v for _, *v in THICK], float), .14)
    want = k[:, 0] * (1 - tailed) + tailed * np.interp(at, [0, .3, .8, .9], [1.5, 1.1, 1., 0])
    want = want * (1 - .8 * shape.flank(d)) * ramp(R.lion[near], .5, .9) * (1 - ramp(d[:, 2], -.16, .02) * ramp(d[:, 1], 1.05, 1.20))              # the blanket and the wing's root lie there
    if "rosette" in C:                                                   # where the hair is short nothing stands on the rosettes: they are what one looks at from the saddle
        want = want * np.maximum(tailed, ramp(long, .058, .090))
    want = want * (on.under(X[:, 0])[5] < .012)
    far = [.0175, .0305][level] / np.sqrt(np.maximum(want, .02))
    t, keep = cKDTree(X[:, 0]), np.ones(len(X), bool)
    keep[want < .06] = False
    for i, near_ in enumerate(t.query_ball_point(X[:, 0], far, workers=8)):  # by turns; none too near one that is there
        if keep[i]:
            j = np.array(near_)
            keep[j[j > i]] = False
    i = np.flatnonzero(keep)[:PELT[level]]                                  # in no order, so what falls off the end is missing nowhere
    long = np.clip(long[i] * k[i, 1] * rng.uniform(1.0, 1.45, len(i)), .030, .110) * (1, 1.15)[level]
    n = int(np.searchsorted(np.cumsum(np.where(long < BENDS, 4, 6)), room, "right"))
    i, long = i[:n], long[:n]
    n = len(i)
    game.say("tufts", n, "of", int(keep.sum()), "hanging", len(hang["P"]) // 6)
    X, M = X[i], M[i]
    way = unit(X[:, 4] - X[:, 0])
    flat = unit(way - M * (way * M).sum(1, keepdims=True))
    A = unit(np.cross(M, flat))
    wide = np.clip(.0025 + .055 * long, .0042, .0095) * rng.uniform(.85, 1.2, n) * (1, 1.75)[level]
    which, turned = rng.integers(0, 4, n), rng.random(n) < .5
    own, out, grey = rng.uniform(.93, 1.09, n), [], greys([5])[0]
    for rows, m in ((2, long < BENDS), (3, long >= BENDS)):                                               # a long one bends
        s, k_ = np.linspace(0, 1, rows), int(m.sum())
        if not k_:
            continue
        line = X[m][:, None, 0] + flat[m][:, None] * (long[m][:, None] * (s - .12))[..., None]
        ends = np.stack([line - A[m][:, None] * wide[m][:, None, None], line + A[m][:, None] * wide[m][:, None, None]], 2)             # each corner is laid on the coat by itself: no edge stands up
        foot, N, _, W, c, _ = on.under(ends.reshape(-1, 3))
        up = np.interp(s, [0, .5, 1], [-.0003, .0009, .0006] if rows == 3 else [-.0003, .0006, .0007])
        P = (foot + N * np.tile(np.repeat(up, 2), k_)[:, None]).reshape(k_, rows, 2, 3)
        sag = -on.under((P[:, :-1] + P[:, 1:]).mean(2).reshape(-1, 3) / 2)[2].reshape(k_, rows - 1)        # between two rows a round place comes through
        lift = np.zeros((k_, rows))
        lift[:, 1:] = np.clip(sag + .0002, 0, .0010)
        P = P + (N.reshape(k_, rows, 2, 3) * lift[:, :, None, None])
        N, W = (np.repeat(v.reshape(k_ * rows, 2, -1).mean(1), 2, 0) for v in (N, W))                     # the two corners of a row alike: that packs far better, and nobody sees it
        u = np.where(turned[m][:, None], [.97, .03], [.03, .97])
        uv = np.stack([(5 + (which[m][:, None] + np.tile(u, (1, rows))) / 4) / COLS, np.tile((.006 + .985 * np.repeat(s, 2)) / LINES, (k_, 1))], 2).reshape(-1, 2)
        c = c.reshape(k_, rows, 2, 3).mean(2, keepdims=True).repeat(2, 2) * own[m][:, None, None, None] * np.interp(s, [0, .5, 1], [.98, 1.03, 1.10])[None, :, None, None] / grey
        out.append(dict(P=P.reshape(-1, 3), N=unit(N), UV=uv, F=strips(k_, rows), D=W.astype("f4"), C=np.clip(c.reshape(-1, 3), 0, 1)))
    return game.joined(out + [hang])


def fringe(level, C, f, R, on, n):
    """Where the coat ends against the sky: under the belly, behind the thighs and the hocks. Uneven, and turned only a little, for the back of a tuft is dark; they leave the skin with the hair and hang down at their ends."""
    rng, at, long = np.random.default_rng(23), paint.on_tail(f.D)[0], lambda d: plumage.mixed(d, np.array([a for a, *_ in paint.LION_LONG], float), np.array([v for _, *v in paint.LION_LONG], float), .14)[:, 0]
    much = R.lion * ramp(long(f.D), .027, .037) * (1 - R.tailed * (at > .10)) * np.maximum(ramp(-f.N[:, 1], .15, .60), ramp(-f.N[:, 2], .40, .80))
    X, M, d, _, _ = paint.sampled(f.P, f.F, f.N, f.D, much.clip(0), n, rng)
    foot, M, _, W, c, off = on.under(X)
    ok = off < .012
    foot, M, W, c, d, n = foot[ok], M[ok], W[ok], c[ok], d[ok], int(ok.sum())
    long = long(d) * (1.20 + 2.15 * rng.random(n) ** 1.6)                                                 # most of middling length, a few much longer
    way = plumage.mixed(d, np.array([a for a, _ in paint.LION_WAYS], float), unit(np.array([w for _, w in paint.LION_WAYS], float)), .2)
    way[:, 0] *= np.sign(d[:, 0])
    way = unit(way - M * (way * M).sum(1, keepdims=True) + M * (rng.uniform(.10, .40, n) * (1 - .6 * ramp(-M[:, 2], .3, .8)))[:, None] + rng.normal(0, .09, (n, 3)))
    A, a = unit(np.cross(M, way)), np.radians(rng.normal(0, 17, n))[:, None]
    A = A * np.cos(a) + np.cross(way, A) * np.sin(a)
    s, wide = np.array([0, .5, 1.]), long * rng.uniform(.050, .078, n) * (1, 1.8)[level]
    line = foot[:, None] - M[:, None] * .004 + way[:, None] * (long[:, None] * s)[..., None] + np.array([0, -1., 0]) * (rng.uniform(.10, .34, n) * long)[:, None, None] * (s ** 2)[None, :, None]
    over, N, h, *_ = on.under(line[:, 1:].reshape(-1, 3))                                                 # none goes back in
    line[:, 1:] += (N * np.clip(np.tile([.003, .005], n) - h, 0, .03)[:, None]).reshape(n, 2, 3)
    P = np.stack([line - A[:, None] * wide[:, None, None], line + A[:, None] * wide[:, None, None]], 2).reshape(-1, 3)
    cell, grey = rng.integers(0, 2, n), np.array(greys([6, 7]))
    uv = np.stack([(6 + np.repeat(cell, 6) + np.tile([.04, .96], 3 * n)) / COLS, (.03 + .95 * np.tile(np.repeat(s, 2), n)) / LINES], 1)
    c = c * (rng.uniform(.92, 1.08, n) / grey[cell])[:, None]
    return dict(P=P, N=np.repeat(M, 6, 0), UV=uv, F=strips(n, 3), D=np.repeat(W, 6, 0).astype("f4"), C=np.clip(np.repeat(c, 6, 0) * np.tile([.97, .97, 1.03, 1.03, 1.12, 1.12], n)[:, None], 0, 1))


def wings(level, C, order):
    """Both wings on their own joints."""
    q, rng, own, W = [], np.random.default_rng(8), np.random.default_rng(31), C["wing"]
    UE, UW, UH = gfeathers.UE, gfeathers.UW, gfeathers.UH
    calm = [1, 1, .45, .30][level]                                           # far off a few broad feathers stand for many: the cream band on them would be a row of pale discs
    mix = lambda a, b, t: a + (b - a) * t  # noqa: E731
    top, under = [lin(k) for k in W["top"]], [lin(k) for k in W["under"]]
    for p in gfeathers.build(level):
        tag, u, vary = p["tag"], p.get("u", 0.), rng.uniform(.84, 1.10)
        s = p.get("s", np.zeros(len(p["P"])))[:, None]
        if tag[0] in "PST" and tag != "thumb":
            c = np.ones((len(p["P"]), 3)) * rng.uniform(.88, 1.)
        elif tag == "arm":
            c = np.tile(lin(W["arm"]), (len(p["P"]), 1))
        elif tag == "thumb":
            c = np.ones((len(p["P"]), 3))
        else:
            kind, up = tag[0], tag[1] == "+"
            if kind == "L" and up:                                       # small ones: red gold in front, darker towards the next row
                k = np.clip(p["x"] / float(gfeathers.front(u)), 0, 1)
                c = mix(top[0], mix(top[1], top[2], ramp(k, .7, 1.)), ramp(k, .25, .75))
                c = mix(c, lin(W["band"]), .85 * (1 - ramp(k, .38, .56)) * ramp(s, .35, .85) * ramp(u, UE + .15, UE + .50) * (1 - ramp(u, UH - .30, UH - .02)))
            elif kind == "M" and up:
                band = ramp(u, UE + .15, UE + .50) * (1 - ramp(u, UH - .30, UH - .02))
                c = mix(lin(W["mid"]), lin(W["band"]), calm * band * rng.uniform(.80, 1.))
            elif kind == "G" and up:
                band = .85 * ramp(u, UE + .30, UW) * (1 - ramp(u, UW, UH - .25))
                c = mix(lin(W["great"]), lin(W["great_out"]), ramp(u, UE, UW))
                c = mix(c, lin(W["band"]) * .85, calm * band * (rng.random() < .55))
            elif kind == "C":
                c = lin(W["scapular"]) if up else under[1]
            else:
                c = {"L": under[0], "M": under[1], "G": under[2]}[kind]
                if kind == "L":
                    k = np.clip(p["x"] / float(gfeathers.front(u)), 0, 1)
                    c = mix(c, lin(W["band"]), .85 * (1 - ramp(k, .3, .5)) * ramp(s, .30, .85) * ramp(u, UE + .15, UE + .50) * (1 - ramp(u, UH - .30, UH - .02)))
                if kind == "M":                                          # below as above: the cream band is what one sees from the ground
                    c = mix(c, lin(W["band"]), [.9, .9, .6, .25][level] * ramp(u, UE + .15, UE + .50) * (1 - ramp(u, UH - .30, UH - .02)))                     # in the far levels they show between the few flight feathers
            if level < 2:                                                    # what the next one hides is in its shade; what looks out grows lighter to the rim. Each is a little its own, some redder, some greyer
                vary = vary * 1.02 + .10 * (own.random() - .5)
                c = c * (.50 + .60 * ramp(s, .22, .90)) * (1 + (own.random() - .5) * np.array([.10, 0, -.16]))
            c = np.broadcast_to(c * vary, (len(p["P"]), 3))
        D = np.zeros((2, len(p["P"]), len(order)), "f4")
        for j, w in p["W"].items():
            for i, side in enumerate("LR"):
                D[i][:, order.index(gfeathers.G.NAME(j, side))] = w
        q.append(dict(P=p["P"], N=p["N"], UV=p["UV"], F=p["I"], D=D[0], C=np.clip(c, 0, 1)))
        q.append(dict(P=p["P"] * [-1, 1, 1], N=p["N"] * [-1, 1, 1], UV=p["UV"], F=p["I"][:, ::-1], D=D[1], C=np.clip(c, 0, 1)))
    return q


def cloak(level, C, order, z, body):
    """The short feathers behind the saddle (plumage.cloak): the wing's shoulder feathers, and towards the lion ever more of its colour."""
    own, P = z["cloak.own"].astype(float), z["cloak.P"].astype(float)
    s, r, fade = own[:, :1], own[:, 1:2], own[:, 2:3]
    W = C["wing"]
    c = lin(W["scapular"]) * (.80 + .44 * r)
    c = c * (.80 + .30 * ramp(s, .1, .9) + .16 * fade * (1 - ramp(s, .1, .9)))       # its root lies in the shade of the one before it
    fur = Skin(body).under(P)[4]
    k = .75 * ramp(fade, .15, .9)
    c = c * (1 - k) + fur * 2.3 * k                                         # the feather's own picture is darker than white
    return dict(P=P, N=z["cloak.N"].astype(float), UV=z["cloak.UV"].astype(float), F=z["cloak.F"], D=shares(z, "cloak", order), C=np.clip(c, 0, 1))


SMALL = dict(beak=(5200, 1800, 420, 160), claw=(2000, 1000, 420, 180), eye=(960, 300, 140, 60), lid=(896, 420, 160, 60))


def pieces(n, F):
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    return connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[F[:, 0], F[:, 0]], np.r_[F[:, 1], F[:, 2]])), (n, n)), False)[1]


def nearest(P0, F0, P, F):
    """For every corner of a thinned part the corner of the full one it stands for: of the same piece, for two claws can touch."""
    from scipy.spatial import cKDTree
    a, b, out = pieces(len(P0), F0), pieces(len(P), F), np.zeros(len(P), int)
    mids = np.array([P0[a == k].mean(0) for k in range(a.max() + 1)])
    for k in range(b.max() + 1):
        mine = np.flatnonzero(b == k)
        of = np.flatnonzero(a == ((mids - P[mine].mean(0)) ** 2).sum(1).argmin())
        out[mine] = of[cKDTree(P0[of]).query(P[mine])[1]]
    return out


def little(level, C, order, z):
    """Beak, claws, eyes, on one picture."""
    out, cache = [], game.G / "little.npz"
    if not cache.exists() or cache.stat().st_mtime < (game.G / "level0.npz").stat().st_mtime:
        a = {}
        for k, goal in SMALL.items():
            a |= {k + ".P": z[k + ".P"], k + ".F": z[k + ".F"], k + ".keep": np.zeros(len(z[k + ".P"])), k + ".goal": np.array(goal)}
        np.savez(game.G / "little_in.npz", **a)
        game.blender(HERE.parent / "leopard/thin.py", game.G / "little_in.npz", cache)
    t = np.load(cache)
    from scipy.spatial import cKDTree
    M = shape.settled(shape.body().rig)
    for k in SMALL:
        P, F = t[f"{k}.{level}.P"].astype(float), t[f"{k}.{level}.F"]
        i = nearest(z[k + ".P"], z[k + ".F"], P, F)
        N0 = game.normals(z[k + ".P"].astype(float), z[k + ".F"])
        d, N = z[k + ".D"][i].astype(float), N0[i]
        W = shares(z, k, order)[i]
        if k == "eye":
            side = np.sign(d[:, :1])
            v = unit(d - shape.EYE * np.c_[side, side * 0 + 1, side * 0 + 1])
            look = unit(shape.EYE_LOOK * np.c_[side, side * 0 + 1, side * 0 + 1]) if hasattr(shape, "EYE_LOOK") else unit(np.c_[side * .93, side * 0 + .02, side * 0 + .36])
            right = unit(np.cross(np.array([0, 1., 0]), look))
            up = np.cross(look, right)
            far = np.arccos(np.clip((v * look).sum(1), -1, 1)) / 1.45
            flat = unit(np.stack([(v * right).sum(1), -(v * up).sum(1)], 1) + 1e-9)
            uv = np.array([.75, .25]) + .235 * np.minimum(far, 1.02)[:, None] * flat
        elif k == "lid":                                                # from its rim outwards
            side = np.sign(d[:, :1])
            v = (d * np.c_[side, side * 0 + 1, side * 0 + 1] - shape.EYE) @ np.c_[unit(shape.EYE_LOOK - shape.LID_LINE * (shape.EYE_LOOK @ shape.LID_LINE)), shape.LID_LINE]
            y = (d[:, 1] - shape.EYE[1]) - v[:, 1] * shape.LID_LINE[1]
            a = np.degrees(np.arctan2(np.abs(y), v[:, 0]))
            uv = np.stack([.77 + .21 * np.clip(v[:, 1] / .09 + .5, 0, 1), .77 + .21 * np.clip((a - np.where(y > 0, *shape.LID_OPEN)) / 100, 0, 1)], 1)
        elif k == "beak":
            u, v = np.zeros(len(d)), np.zeros(len(d))
            for low in (False, True):                                      # v along its own middle line, u round it from its ridge
                m = (W[:, order.index("jaw")] > .5) == low
                L = np.array([p[1:] for p in shape.BEAK[low]])
                a, b = L[:-1], L[1:] - L[:-1]
                ln = np.linalg.norm(b, axis=1)
                on = np.clip(((d[m, None, 1:] - a) * b).sum(2) / ln ** 2, 0, 1)
                off = d[m, None, 1:] - a - on[..., None] * b
                q, i_ = np.linalg.norm(off, axis=2).argmin(1), np.arange(m.sum())
                up = np.stack([b[:, 1], -b[:, 0]], 1) / ln[:, None]
                up = up * np.sign(up[:, :1] + up[:, 1:])
                v[m] = (np.r_[0, np.cumsum(ln)][q] + on[i_, q] * ln[q]) / ln.sum()
                u[m] = np.arctan2(np.abs(d[m, 0]), (off[i_, q] * up[q]).sum(1)) / np.pi
            v = np.where((plumage.bald(d)[1] > -.012) | (np.linalg.norm(np.c_[np.abs(d[:, 0]), d[:, 1:]] - [.048, 2.354, 1.606], axis=1) < .017), np.minimum(v, .06), v)                 # the lips are yellow all along
            uv = np.stack([.02 + .46 * np.clip(u, 0, 1), .01 + .98 * np.clip(v, 0, 1)], 1)
            # the lips have a place of their own there: every triangle that lies on them, its corners doubled where they end
            X, line = np.c_[np.abs(d[:, 0]), d[:, 1:]], np.array(shape.MOUTH, float)
            a, b = line[:-1], line[1:] - line[:-1]
            ln = np.linalg.norm(b, axis=1)
            on = np.clip(((X[:, None] - a) * b).sum(2) / ln ** 2, 0, 1)
            off = X[:, None] - a - on[..., None] * b
            q, i_ = np.linalg.norm(off, axis=2).argmin(1), np.arange(len(X))
            off, ahead = off[i_, q], unit(b)[q]
            side = unit(np.cross(np.array([0, 1., 0]), ahead))
            side = side * np.sign(side[:, :1])
            s_ = (np.r_[0, np.cumsum(ln)][q] + ((X - a[q]) * ahead).sum(1)) / ln.sum()
            w = np.arctan2(off[:, 1], np.maximum((off * side).sum(1), 1e-4)) / (.5 * np.pi)
            lips = (plumage.bald(d)[1] > -.004) & (s_ > -.16) & ((off * side).sum(1) > -.004)
            mine = lips[F].all(1)
            both = np.unique(F[mine])
            to = np.arange(len(d))
            to[both] = len(d) + np.arange(len(both))
            F = np.where(mine[:, None], to[F], F)
            uv = np.vstack([uv, np.stack([.77 + .21 * np.clip((s_[both] + .16) / 1.16, 0, 1), .52 + .21 * (.5 + .5 * np.clip(w[both], -1, 1))], 1)])
            P, N, W = (np.vstack([k_, k_[both]]) for k_ in (P, N, W))
            use, F = np.unique(F, return_inverse=True)
            P, N, W, uv, F = P[use], N[use], W[use], uv[use], F.reshape(-1, 3)
        else:
            j = W.argmax(1)
            far = np.zeros(len(d))
            for a in np.unique(j):                                      # along each claw from its root: from where its joint begins
                m = j == a
                q = P[m]
                back = "r_toe" in order[a]
                far[m] = np.linalg.norm(q - (q[np.argmin(q[:, 2])] if back else q[np.argmax(q[:, 1])]), axis=1)
                for sub in ([m] if not back else [m & (np.round(d[:, 0] / .06) == g) for g in np.unique(np.round(d[m, 0] / .06))]):
                    if sub.any():
                        far[sub] = (far[sub] - far[sub].min()) / max(np.ptp(far[sub]), 1e-6)
            uv = np.stack([.52 + .20 * np.modf(np.abs(d[:, 0]) * 14)[0], .51 + .47 * far], 1)
        q = dict(P=P, N=N, UV=uv, F=F, D=W)
        out.append(q)
    return out


def parts(level, C, order, z, bare=False, body=None):
    """body: the coat as this level has it, for the fur that lies on it."""
    j = game.joined
    plume = j(small_plumage(z, C, order))
    more = {}
    if not bare:
        import tack
        more = tack.parts(level, order)
        plume = tack.pressed(plume, 3 * len(plumage.ROWS[level]))
        if "fringe" in more:                                                # tassels of the blanket: a lock of hair in the colour of its border
            q = more.pop("fringe")
            i = 6 + (np.arange(len(q["P"])) // 6) % 2
            q["UV"] = np.stack([(i + .06 + .88 * q["UV"][:, 0]) / COLS, (.02 + .90 * q["UV"][:, 1]) / LINES], 1)
            q["C"] = np.tile(lin(C["fringe"]), (len(q["P"]), 1))
            plume = j([plume, q])
    if level < 2:
        plume = j([plume, pelt(level, C, order, body, 65500 - len(plume["P"]))])
    plume = faced(plume)
    wing, back = j(wings(level, C, order)), cloak(level, C, order, z, body)
    if not bare:
        wing, n = tack.off_seat(wing, order)
        game.say("feathers off the seat", n)
        back = tack.pressed(back, [15, 12, 6, 4][level], across=[3, 3, 2, 2][level])
    return more | dict(plume=plume, feather=j([wing, back]), small=j(little(level, C, order, z)))


if __name__ == "__main__":
    C = paint.COATS[game.COAT]
    keep = lambda name, a, colour=False: game.save(name, a, colour) if colour != "one" else first(name, a)  # noqa: E731

    def first(name, a):
        """A picture every coat shares."""
        a = np.concatenate([paint.srgb(a[..., :3]), a[..., 3:]], -1)
        Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(game.TEX / name)
    want = [k for k in ("plume", "wing", "small") if k in sys.argv[1:]] or ["plume", "wing", "small"]
    if "plume" in want:
        plume(keep, game.bleed)
    if "wing" in want:
        wing(keep, C)
    if "small" in want:
        small(keep, C)
    print("ATLAS", want)
