# SPDX-License-Identifier: MIT
"""What stands and lies about in the thief's game, as models for the mod: the boot, the thicket of leaves and the snow drift, each at four distances, with their three pictures. The shapes are counted out in things.py, the pictures are painted here.

  python3 art/fox/den.py [OUTFOLDER]          writes boot, thicket and drift (.glb, _lod1 to _lod3), den_boot.png, den_leaves.png, den_snow.png and fox-den.json, all into models/mounts/fox/den and models/textures/fox (or all into OUTFOLDER)

Thicket and drift stand with their middle on the ground where the fox's place is, the fox's nose ahead (z). The boot's middle is where the teeth hold its strap. fox-den.json says how it hangs in the mouth and how it lies on the ground."""
import json
import math
import struct
import sys
import zlib
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parents[0]), str(HERE)]
import things  # noqa: E402
from kit import glb  # noqa: E402
from kit.space import Rx, Ry, quat  # noqa: E402

ROOT = HERE.parents[1]
IN_MOUTH = Ry(78) @ Rx(24)                                                                       # how the boot is turned as it hangs from the closed mouth
ASIDE = np.array([[0, -1.0, 0], [1, 0, 0], [0, 0, 1]])                                           # lying on its side, buckle up, toe ahead


# ------------------------------------------------------------------------------------------------------------------- the pictures
def png(path, rgba):
    """Red, green, blue as light (0 to 1), and how solid it is, as an 8 bit picture."""
    rgb = np.clip(rgba[..., :3], 0, 1)
    rgb = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * rgb ** (1 / 2.4) - .055)
    x = (np.concatenate([rgb, np.clip(rgba[..., 3:], 0, 1)], -1) * 255 + .5).astype(np.uint8)
    h, w, n = x.shape
    chunk = lambda k, b: struct.pack(">I", len(b)) + k + b + struct.pack(">I", zlib.crc32(k + b))  # noqa: E731
    raw = np.concatenate([np.zeros((h, 1), np.uint8), x.reshape(h, w * n)], 1).tobytes()
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {3: 2, 4: 6}[n], 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def cloudy(rng, h, w, rows, cols):
    """Soft spots, -1 to 1, so many down and across; the picture goes on at its edges."""
    g = rng.uniform(-1, 1, (rows, cols))
    y, x = np.arange(h) / h * rows, np.arange(w) / w * cols
    i, j = y.astype(int), x.astype(int)
    a, b = y - i, x - j
    a, b = (a * a * (3 - 2 * a))[:, None], (b * b * (3 - 2 * b))[None]
    G = lambda p, q: g[np.ix_((i + p) % rows, (j + q) % cols)]  # noqa: E731
    return (G(0, 0) * (1 - b) + G(0, 1) * b) * (1 - a) + (G(1, 0) * (1 - b) + G(1, 1) * b) * a


def spots(rng, h, w, first, times=4):
    """Several sizes of them on top of each other."""
    return sum(cloudy(rng, h, w, max(round(first * 2 ** k * h / max(h, w)), 1), max(round(first * 2 ** k * w / max(h, w)), 1)) * .5 ** k for k in range(times)) / 1.6


def from_line(X, Y, a, b):
    """(how far each place is from the line a-b, how far along the line it lies, 0 to 1)."""
    d = np.subtract(b, a)
    u = np.clip(((X - a[0]) * d[0] + (Y - a[1]) * d[1]) / (d @ d), 0, 1)
    return np.hypot(X - a[0] - u * d[0], Y - a[1] - u * d[1]), u


def within(X, Y, poly):
    """Which places lie inside an outline."""
    inside = np.zeros(X.shape, bool)
    for (x0, y0), (x1, y1) in zip(poly, np.roll(poly, -1, 0)):
        if y0 != y1:
            inside ^= ((y0 > Y) != (y1 > Y)) & (X < (x1 - x0) * (Y - y0) / (y1 - y0) + x0)
    return inside


def smooth_through(P, n=10):
    """A bow through these places."""
    P = np.asarray(P, float)
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    u = np.arange(n)[:, None] / n
    out = [.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u ** 2 + (3 * b - a - 3 * c + d) * u ** 3) for a, b, c, d in zip(Q, Q[1:], Q[2:], Q[3:])]
    return np.vstack([*out, P[-1:]])


HEART = [(.045, -.17), (.21, -.29), (.41, -.19), (.49, .06), (.41, .36), (.21, .70), (.05, .96), (0, 1.06)]
RIBS = [((0, .02), (.13, -.23)), ((0, .02), (.32, -.18)), ((0, .03), (.46, .02)), ((0, .14), (.44, .24)), ((0, .28), (.38, .42)), ((0, .42), (.31, .56)), ((0, .56), (.23, .69)), ((0, .70), (.14, .82)), ((0, .82), (.07, .92))]


def taro(rng, h, w, base, sick=0.0):
    """Half a heart: pale ribs that run out to the edge and fork a little before it, the skin between them puffed up, a thin pale rim. The outline is cut out of the picture."""
    X, Y = np.meshgrid((np.arange(w) + .5) / w * .64, (np.arange(h) + .5) / h * 1.66 - .46)
    edge = smooth_through(HEART)
    solid = np.zeros((h, w))
    for dx, dy in ((-.25, -.25), (.25, -.25), (-.25, .25), (.25, .25)):                          # four looks for every point, so that the edge is soft
        solid += within(X + dx * .64 / w, Y + dy * 1.66 / h, np.vstack([[(-.05, 1.06), (-.05, .02), (0, .02)], edge])) / 4
    rim = np.min([from_line(X, Y, a, b)[0] for a, b in zip(edge, edge[1:])], 0)
    rib, near = np.zeros((h, w)), np.full((h, w), 9.0)
    for a, b in RIBS:
        d, u = from_line(X + .012 * np.sin(Y * 9), Y, a, b)
        rib, near = np.maximum(rib, np.exp(-(d / (.0068 * (1.25 - u))) ** 2) * (1 - .55 * u)), np.minimum(near, d)
        m = np.add(a, np.subtract(b, a) * .62)
        for turn in (-.55, .55):
            c, s = math.cos(turn), math.sin(turn)
            v = np.subtract(b, a) * .30
            d, u = from_line(X, Y, m, m + [v[0] * c - v[1] * s, v[0] * s + v[1] * c])
            rib = np.maximum(rib, .42 * np.exp(-(d / .0036) ** 2) * (1 - u))
    middle = np.exp(-(X / (.0125 * np.clip(1.12 - Y * .9, .2, 1.2))) ** 2) * (Y > .0)
    puffed = 1 - np.exp(-(near / .045) ** 2)
    tone = (.80 + .26 * puffed + .20 * spots(rng, h, w, 5)) * (1 - .16 * np.exp(-(np.abs(X) / .05)))
    out = np.asarray(base) * tone[..., None] * (1 + spots(rng, h, w, 3)[..., None] * [.22, .06, .10])
    if sick:                                                                                    # it goes yellow from the rim inwards and between the ribs, then brown
        gone = np.clip(1.5 * sick * np.exp(-rim / .13) * (1.1 + spots(rng, h, w, 7)) + .5 * sick * spots(rng, h, w, 4) + .25 * sick, 0, 1)[..., None]
        out = out * (1 - gone) + np.array([.26, .20, .035]) * tone[..., None] * gone
        dead = np.clip((gone[..., 0] - .62) * 4 + spots(rng, h, w, 14) * .7, 0, 1)[..., None]
        out = out * (1 - dead) + np.array([.115, .060, .022]) * tone[..., None] * dead
    pale = np.clip(np.maximum(rib * .75, middle), 0, 1)[..., None]
    out = out * (1 - pale) + np.array([.170, .265, .075]) * pale * (.55 + .45 * np.asarray(base).sum() / .18)
    line = np.exp(-(rim / .006) ** 2)[..., None]
    out = out * (1 - .5 * line) + np.array([.14, .20, .05]) * .5 * line
    return np.concatenate([out, solid[..., None]], -1)


def banana(rng, h, w, base, dry=0.0):
    """Half a paddle, from the rib outwards: hundreds of fine lines side by side, broad paler folds, a frayed brown edge."""
    U, V = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
    s = V + .035 * U - .010 * np.sin(U * 3)
    fine = .5 + .5 * np.sin(2 * np.pi * s * 96 + 2 * cloudy(rng, h, w, 40, 2))
    fold = cloudy(rng, h, w, 26, 1) * .6 + cloudy(rng, h, w, 9, 1) * .4
    tone = .84 + .10 * fine + .17 * fold + .12 * spots(rng, h, w, 4) - .10 * U
    out = np.asarray(base) * tone[..., None]
    rib = np.exp(-(U / .055) ** 2)[..., None]
    out = out * (1 - rib) + np.array([.24, .31, .07]) * (1 - .55 * dry) * rib
    if dry:
        out *= (1 + .35 * spots(rng, h, w, 8))[..., None]
    burnt = np.clip((U - .955 + .035 * cloudy(rng, h, w, 60, 1)) * 26, 0, 1)[..., None]
    out = out * (1 - burnt) + np.array([.13, .070, .025]) * burnt
    return np.concatenate([out, np.ones((h, w, 1))], -1)


def blade(rng, h, w, base):
    U, V = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, (np.arange(h) + .5) / h)
    tone = .74 + .30 * V + .10 * np.sin(np.abs(U) * 34 + V * 7) + .18 * spots(rng, h, w, 4)
    out = np.asarray(base) * tone[..., None]
    rib = np.exp(-(U / .07) ** 2)[..., None] * .8
    out = out * (1 - rib) + np.asarray(base) * 1.9 * rib
    return np.concatenate([out, np.ones((h, w, 1))], -1)


def stem(rng, h, w, low, high):
    """From the ground up: reddish and wet below, green above, with long streaks."""
    V = ((np.arange(h) + .5) / h)[:, None, None]
    out = (np.asarray(low) * (1 - V) + np.asarray(high) * V) * (.92 + .26 * cloudy(rng, h, w, 3, 9) + .12 * cloudy(rng, h, w, 30, 6))[..., None]
    return np.concatenate([out, np.ones((h, w, 1))], -1)


def leaves_picture(n=1024, seed=4):
    rng, out = np.random.default_rng(seed), np.zeros((n, n, 4))
    T, B = things.TARO, things.BANANA
    paints = {"taro": lambda *a: taro(*a, T * 1.12), "taro_light": lambda *a: taro(*a, T * [1.9, 1.45, 1.5]), "taro_sick": lambda *a: taro(*a, T * [2.1, 1.35, 1.4], .75), "taro_dark": lambda *a: taro(*a, T * .46),
              "banana": lambda *a: banana(*a, B), "banana_dry": lambda *a: banana(*a, things.DRY, 1.0), "blade": lambda *a: blade(*a, things.LOW), "blade_red": lambda *a: blade(*a, things.LOW * [2.0, .75, .6]),
              "stem": lambda *a: stem(*a, (.085, .055, .035), (.080, .190, .035)), "stalk": lambda *a: stem(*a, (.095, .105, .030), (.120, .230, .040))}
    assert set(paints) == set(things.CELLS)
    for k, (x, y, w, h) in things.CELLS.items():
        a, b, c, d = (round(q * n) for q in (x, y, w, h))
        q = paints[k](rng, d, c)
        if k.startswith("taro"):                                                                 # outside the outline the colour goes on, or a dark seam shows from afar
            hole = q[..., 3] < .5
            q[..., :3][hole] = q[..., :3][~hole].mean(0)
        out[b:b + d, a:a + c] = q
    return out


def snow_picture(n=512, seed=6):
    """Fine wind ripples and grains; goes on at its edges."""
    rng = np.random.default_rng(seed)
    y = np.arange(n)[:, None] / n
    soft = spots(rng, n, n, 4, 5)
    ripple = np.sin(2 * np.pi * (y * 9 + .22 * cloudy(rng, n, n, 3, 3)))
    tone = .955 + .030 * soft + .012 * ripple + .018 * rng.uniform(-1, 1, (n, n))
    out = np.array([.800, .835, .875]) * tone[..., None] + (rng.random((n, n)) > .9975)[..., None] * .10
    return out


BOOT = {"leather": (0, 0, 1, .5), "lining": (0, .5, .5, .25), "sole": (.5, .5, .5, .25), "strap": (0, .75, .5, .25), "brass": (.5, .75, .5, .25)}


def boot_picture(n=512, seed=8):
    """Leather with worn places at toe and heel, creases at the ankle, a seam up the back and round the foot; a woolly lining; soles of layers; straps with stitches."""
    rng, out = np.random.default_rng(seed), np.zeros((n, n, 3))

    def place(k):
        x, y, w, h = (round(q * n) for q in BOOT[k])
        U, V = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
        return U, V, (slice(y, y + h), slice(x, x + w)), (h, w)
    U, V, at, (h, w) = place("leather")                                                           # u: round it, 0 and 1 at the toe, .5 behind; v: from the sole up
    grain = spots(rng, h, w, 34, 3)
    worn = np.clip(np.exp(-(np.minimum(U, 1 - U) / .13) ** 2 - (V / .34) ** 2) * .9 + np.exp(-((U - .5) / .10) ** 2 - (V / .22) ** 2) * .6 + .30 * spots(rng, h, w, 5) - .12, 0, 1)
    crease = sum(np.exp(-((V - v - .018 * np.sin(2 * np.pi * U * 2 + v * 40) - .012 * cloudy(rng, h, w, 2, 7)) / .008) ** 2) for v in (.47, .53, .60)) * np.clip(1.25 - np.minimum(U, 1 - U) * 4, .2, 1)
    seam = np.exp(-((U - .5) / .007) ** 2) + np.exp(-((V - .115) / .009) ** 2)
    stitch = (np.exp(-((np.abs(U - .5) - .017) / .0032) ** 2) * (np.sin(2 * np.pi * V * 34) > -.1)) + np.exp(-((V - .150) / .0075) ** 2) * (np.sin(2 * np.pi * U * 74) > -.1)
    tone = np.clip(1 + .20 * grain + .16 * spots(rng, h, w, 6) - .50 * np.clip(crease, 0, 1) - .62 * np.clip(seam, 0, 1) - .22 * np.exp(-V / .05), .1, 2)
    c = (np.array([.185, .083, .036]) * (1 - worn[..., None]) + np.array([.330, .185, .095]) * worn[..., None]) * tone[..., None]
    s = np.clip(stitch, 0, 1)[..., None]
    out[at] = c * (1 - s) + np.array([.42, .32, .18]) * s
    U, V, at, (h, w) = place("lining")
    curls = spots(rng, h, w, 26, 3)
    out[at] = np.array([.52, .39, .235]) * (.86 + .34 * curls)[..., None]
    U, V, at, (h, w) = place("sole")
    out[at] = np.array([.052, .036, .026]) * (1 + .45 * np.sin(2 * np.pi * V * 7) * .5 + .35 * spots(rng, h, w, 9))[..., None]
    U, V, at, (h, w) = place("strap")
    line = np.clip((np.exp(-((V - .16) / .035) ** 2) + np.exp(-((V - .84) / .035) ** 2)) * (np.sin(2 * np.pi * U * 30) > -.1), 0, 1)[..., None]
    out[at] = (np.array([.066, .036, .020]) * (1 + .40 * spots(rng, h, w, 12))[..., None]) * (1 - line) + np.array([.34, .25, .14]) * line
    U, V, at, (h, w) = place("brass")
    out[at] = np.array([.56, .40, .155]) * (.88 + .30 * spots(rng, h, w, 7))[..., None]
    return out


# ------------------------------------------------------------------------------------------------------------------- the models
def leant(P, F, weld=True):
    """Which way the skin looks at each corner; corners at one place look the same way, whatever part of the picture they have."""
    a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]
    n = np.cross(b - a, c - a)
    own = np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].reshape(-1) if weld else np.arange(len(P))
    N = np.zeros((own.max() + 1, 3))
    for k in range(3):
        np.add.at(N, own[F[:, k]], n)
    N = N[own]
    long = np.linalg.norm(N, axis=1, keepdims=True)
    return np.where(long > 1e-12, N / np.maximum(long, 1e-12), [0, 1.0, 0])


def round_it(P, F, n, place):
    """The skin of a `loft` laid flat: u round it, v along it. Where it closes, the corners are there twice."""
    m = len(P) // n
    ends = np.arange(len(P)) >= m * n                                                            # the middle of a closed end
    rings = P[:m * n].reshape(m, n, 3)
    v = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(rings, axis=0), axis=2).mean(1))])
    v = v / max(v[-1], 1e-9)
    corners, know, out = [], {}, []
    for f in F:
        js = [None if ends[i] else int(i) % n for i in f]
        real = [j for j in js if j is not None]
        over = max(real) - min(real) > n / 2
        js = [None if j is None else j + n * (over and j < n / 2) for j in js]
        middle = np.mean([j for j in js if j is not None])
        row = []
        for i, j in zip(f, js):
            ring = int(i) // n if j is not None else (0 if int(f[0]) // n == 0 and min(int(q) for q in f) < n else m - 1)
            key = int(i), round(float(middle if j is None else j), 3)
            if key not in know:
                know[key] = len(corners)
                corners.append((int(i), (middle if j is None else j) / n, v[ring]))
            row.append(know[key])
        out.append(row)
    c = np.array(corners)
    x, y, w, h = place
    return P[c[:, 0].astype(int)], np.stack([x + w * (.01 + .98 * c[:, 1]), y + h * (.02 + .96 * c[:, 2])], 1), np.array(out)


def boot(level):
    P, UV, N, F, n = [], [], [], [], 0
    for name, p, f in things.boot(level):
        kind = "strap" if name == "sole" and p[:, 1].max() > .1 else name
        round_ = {"brass": (8, 6, 4, 4)[level]}.get(name, 4 if kind == "strap" and p[:, 1].max() > .3 else (16, 10, 7, 5)[level])
        q, uv, g = round_it(p, f, round_, BOOT[kind])
        N.append(leant(q, g)), P.append(q - things.STRAP), UV.append(uv), F.append(g + n)
        n += len(q)
    P, F, N = np.vstack(P), np.vstack(F), np.vstack(N)
    return {"fox_den_boot": dict(P=P, N=N, UV=np.vstack(UV), F=F)}


def thicket(level):
    """The leaves look half where they lie and half outwards, as if the whole were one round bush: so the light goes round it, and no leaf is black."""
    _, P, F, _, I, T = things.thicket(level=level, cut=True)[0]
    away = (P - [0, .35, .26]) / [1.18, 1.52, 2.22]
    away /= np.linalg.norm(away, axis=1, keepdims=True)
    N = leant(P, F, weld=False)
    wrong = np.bincount(I, (N * away).sum(1), I.max() + 1)[I] < 0                                # leaves whose face looks inwards are turned over
    F = np.where(wrong[F[:, :1]], F[:, ::-1], F)
    N = N * np.where(wrong, -1, 1)[:, None] * .55 + away * .45 + [0, .15, 0]
    return {"fox_den_leaves": dict(P=P, N=N / np.linalg.norm(N, axis=1, keepdims=True), UV=T, F=F)}


def drift(level):
    P, N, UV, F, n = [], [], [], [], 0
    for i, (_, p, f) in enumerate(things.drift(level=level)):
        P.append(p), N.append(leant(p, f)), F.append(f + n), UV.append(np.stack([p[:, 0] + .35 * p[:, 1], p[:, 2] + .35 * p[:, 1]], 1) / 1.6)
        n += len(p)
    return {"fox_den_snow": dict(P=np.vstack(P), N=np.vstack(N), UV=np.vstack(UV), F=np.vstack(F))}


def write(path, name, parts, more):
    """A model without joints."""
    blob, views, acc, prims, mats = bytearray(), [], [], [], []

    def put(x, kind, code, target, **q):
        while len(blob) % 4:
            blob.append(0)
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, "target": target})
        acc.append({"bufferView": len(views) - 1, "componentType": code, "count": x.size if kind == "SCALAR" else len(x), "type": kind, **q})
        blob.extend(x.tobytes())
        return len(acc) - 1
    for k, q in parts.items():
        P, F = q["P"].astype("<f4"), q["F"].astype(int)
        area = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1)
        F = F[area > 1e-9]
        assert np.isfinite(P).all() and np.isfinite(q["UV"]).all() and len(P) < 65535 and (np.abs(np.linalg.norm(q["N"], axis=1) - 1) < 1e-3).all(), (name, k)
        at = {"POSITION": put(P, "VEC3", 5126, 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(q["N"].astype("<f4"), "VEC3", 5126, 34962), "TEXCOORD_0": put(q["UV"].astype("<f4"), "VEC2", 5126, 34962)}
        prims.append({"attributes": at, "indices": put(F.astype("<u2").reshape(-1), "SCALAR", 5123, 34963), "material": len(mats), "mode": 4})
        mats.append({"name": k, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .7}} | more)
    doc = {"asset": {"version": "2.0", "generator": "art/fox/den.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": name, "mesh": 0}], "meshes": [{"name": name, "primitives": prims}], "materials": mats, "accessors": acc, "bufferViews": views}
    glb.write(path, doc, bytes(blob))
    return sum(len(q["F"]) for q in parts.values())


def hangs():
    """How the boot hangs: from the joint `head`, in that joint's own axes. Axes here and in every file of ours: x to the fox's left, y up, z ahead."""
    import tame
    from kit import make
    rig = make.rig_of("fox")
    R, p = rig.rest["head"][:3, :3], rig.p["head"]
    turn = R.T @ IN_MOUTH
    return {"joint": "head", "offset": [round(float(q), 4) for q in R.T @ (tame.HOLD - p)], "turn": [round(float(q), 5) for q in quat(turn)], "jointAtRest": [round(float(q), 4) for q in p], "jointTurnAtRest": [round(float(q), 5) for q in quat(R)]}


def way(rig, clip):
    """The boot from the moment the teeth open until the nose has pushed it, 60 rows a second, as 4 x 4 of the boot as things.py makes it, from the fox's place.
    It tips over about the edge of the sole it stands on, the way it leans already, faster and faster; bounces once, hardly; then the nose shoves it ahead."""
    import tame
    P = np.vstack([p for _, p, _ in things.boot(0)])
    hang = np.eye(4)
    hang[:3, :3], hang[:3, 3] = IN_MOUTH, tame.HOLD - IN_MOUTH @ things.STRAP
    a, z = round(tame.LETS_GO * 60), round(tame.PUSHES * 60) + 5
    M = clip.frames[a]["head"] @ hang
    R0 = M[:3, :3]
    R1 = max((Ry(h) @ ASIDE for h in np.arange(-180, 180, .5)), key=lambda R: np.trace(R0.T @ R))
    turn = R0.T @ R1
    much, axis = math.acos(np.clip((np.trace(turn) - 1) / 2, -1, 1)), np.array([turn[2, 1] - turn[1, 2], turn[0, 2] - turn[2, 0], turn[1, 0] - turn[0, 1]])
    K = np.cross(np.eye(3), axis / np.linalg.norm(axis))
    on = P[(P @ R0.T)[:, 1].argmin()]                                                            # the edge it stands on
    stands, rows, ahead, rear = M[:3, 3] + R0 @ on, [], 0.0, None
    for i in range(a, z + 1):
        t = i / 60 - tame.LETS_GO
        s = min(t / tame.FALLS, 1.0) ** 2 - .05 * math.sin(math.pi * np.clip((t - tame.FALLS) / .12, 0, 1))
        R = R0 @ (np.eye(3) + math.sin(s * much) * K + (1 - math.cos(s * much)) * K @ K)
        T, Q = np.eye(4), P @ R.T
        T[:3, :3], T[:3, 3] = R, stands - R @ on
        T[1, 3] = stands[1] * (1 - min(s, 1.0)) - Q[:, 1].min()
        nose = (clip.frames[i]["head"] @ [0, 1.61, 2.234, 1])[:3]
        if i / 60 >= tame.SHOVES - .10:
            Q = Q + T[:3, 3]
            rear = Q[np.abs(Q[:, 0] - nose[0]) < .12][:, 2].min() if rear is None else rear
            ahead = max(ahead, nose[2] + .01 - rear)
        T[2, 3] += ahead
        rows.append(T)
    print(f"BOOT stands {stands.round(3)} as the teeth open, tips {math.degrees(much):.0f} degrees, is pushed {ahead:.2f} m, its sole at {rear:.2f}")
    return rows


def main(out=None):
    models, pictures = (Path(out),) * 2 if out else (ROOT / "models/mounts/fox/den", ROOT / "models/textures/fox")
    for q in (models, pictures):
        q.mkdir(parents=True, exist_ok=True)
    many = {}
    for name, make, more in (("boot", boot, {"doubleSided": True}), ("thicket", thicket, {"alphaMode": "MASK", "alphaCutoff": .5, "doubleSided": True}), ("drift", drift, {})):
        many[name] = [write(models / f"{name}{f'_lod{k}' if k else ''}.glb", name, make(k), more) for k in range(4)]
    for name, picture in (("den_leaves", leaves_picture()), ("den_snow", snow_picture()), ("den_boot", boot_picture())):
        png(pictures / f"{name}.png", picture)
    import tame
    from kit import make as made_of
    rig = made_of.rig_of("fox")
    rows = [[round(float(q), 4) for q in T[:3, 3] + T[:3, :3] @ things.STRAP] + [round(float(q), 5) for q in quat(T[:3, :3])] for T in way(rig, tame.lay_down(rig))[::2]]
    say = {"comment": "Made by art/fox/den.py. Metres; x to the fox's left, y up, z ahead; turns as x, y, z, w. boot: its middle is where the teeth hold the strap. mouth: hang it on this joint, in the joint's own axes, scale 1. "
                      "layDown: from the second `letsGo` of `lay_down` on it isn't in the mouth any more; its place and turn then, 30 rows a second (x, y, z, and the turn x, y, z, w), from the fox's place as the clip began: "
                      "it tips over and is pushed by the nose. After the last row it lies there.",
           "triangles": many, "mouth": hangs(), "layDown": {"letsGo": tame.LETS_GO, "way": rows}}
    (models / "fox-den.json").write_text(json.dumps(say, indent=1) + "\n", encoding="utf-8")
    print("WRITTEN", many, json.dumps(say["mouth"]), len(rows), "rows from", rows[0], "to", rows[-1])


if __name__ == "__main__":
    main(*sys.argv[1:2])
