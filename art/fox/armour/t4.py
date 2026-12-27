# SPDX-License-Identifier: MIT
"""Steel (t4) on the fox. The dragon no knight could kill was a fox in a dragon's skin. The skin is several sizes too big: its face is pushed up on the fox's brow like a carnival mask, its shoulders hang loose and are pinned
together over the breast with a knight's sword, its ridge has wilted because there is nothing inside, its tail had to be laced over a brush that wouldn't fit. The wings are home-made: the knights' swords for bones and their
cloaks for skin, tied on behind the saddle. Too small to fly with; but when it leaps they beat.

That beat needs no joint of its own: the wings are fixed ahead of the bend of its back and point behind it, so when the back drops away under them they rise."""
import json
import math
from pathlib import Path

import numpy as np

from .shapes import LEAF, NARROW, X, Y, Z, Hide, curve, lerp, spline, ss, unit

SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture

# ---------------------------------------------------------------------------------------- the loose shoulders
FRONT = curve([0, 30, 60, 90, 120, 150, 180], [.60, .60, .60, .635, .70, .745, .755])      # how far ahead the skin's neck opening is, round the fox (metres along B.front), and how far back its lower rim
BACK = curve([0, 30, 60, 90, 120, 150, 180], [.17, .165, .150, .170, .300, .430, .470])


def loose(h, a, v):
    """How far the skin stands off: close under the rider's hands and knees, wide where nobody is, and in folds."""
    s, a = np.sign(a) + (a == 0), np.abs(a)
    side = ss(42, 95, a)
    fold = .5 + .5 * np.sin(a * .185 + 1.1 * np.sin(h * 9) + s * .8)
    return .006 + .006 * ss(35, 60, a) + side * (.022 + .034 * fold) * (1 - .35 * v) + .050 * ss(.62, 1, v) * ss(40, 100, a) + .018 * ss(.25, 0, v) * side + .112 * np.exp(-((a - 163) / 5.5) ** 2) * ss(.05, .35, v) * ss(1, .72, v)


def cape(b, B, skin):
    """The skin of its shoulders: one sheet, dark inside, and rows of scales on it."""
    n, m = 73, 15
    A, v = np.linspace(-180, 180, n), np.linspace(0, 1, m)                                    # v: 0 at the lower rim, 1 at the neck
    AA, V = np.meshgrid(A, v, indexing="ij")
    H = lerp(BACK(np.abs(AA)), FRONT(np.abs(AA)), V)
    P = B.front.at(H, AA, loose(H, AA, V))
    W = np.array([[skin.w(B.front.at(h, a)) for h, a in zip(p, q)] for p, q in zip(H, AA)])
    # it hangs from the back: at its rim it doesn't slide with the shoulder blade as far as the blade itself goes
    top = skin.w(B.front.at(.40, 0))
    k = (.30 * ss(30, 80, np.abs(AA)) * ss(150, 110, np.abs(AA)) * (1 - V))[..., None]
    W = W * (1 - k) + top * k
    C = Hide(P, W, B.front.mid(H[:, m // 2]))
    C.lay(b, "back", 60, 6, -.006, tag="cape", least=(12, 2))
    rng = np.random.default_rng(4)
    step = .098 * b.big ** .75
    around = float(np.linalg.norm(np.diff(P[:, 6], axis=0), axis=1).sum())
    deep = .46
    rows = max(2, int(round(deep / step)))
    for r in range(rows):
        q = (r + .45) / rows                                                                  # the lowest row last: each one lies over the next below it
        w0 = .142 * b.big
        cols = int(round(around / (w0 * .80)))
        for c in range(cols):
            u = ((c + .5 * (r % 2)) / cols) % 1
            a = -180 + 360 * u
            if b.lod == 3 and abs(a) < 20:
                continue
            aa = abs(a)
            v0 = 1 - q
            up = ss(35, 75, aa)
            w = w0 * lerp(.80, 1, up) * rng.uniform(.94, 1.08)
            l = .190 * b.big ** .6 * lerp(.85, 1.08, up)
            c0, n0 = C.at(u, v0), C.n(u, v0)
            down = unit(C.at(u, max(v0 - .12, 0)) - C.at(u, min(v0 + .06, 1)))
            kind = int(np.clip(1.6 + 4.6 * q + rng.normal(0, 1.0), 0, 7))
            b.scale(c0, n0, down, w, l, f"scale{kind}", C.w(np.array([u]), np.array([v0]))[0], .008, lerp(.006, .013, up), lerp(.007, .015, up), 2.6, rng.normal(0, 3), "cape")
    rim(b, C)
    return C


def rim(b, C):
    """The neck opening, hemmed with a cord, big stitches over it: they had to take it in and it still is too wide."""
    u = np.linspace(0, 1, b.R(60, 14) + 1)
    P = C.at(u, np.ones_like(u), .004)
    W = C.w(u, np.ones_like(u))
    b.rope(P, .017, W, "rope", 6, tag="hem", least=12, close=True)
    if b.lod < 2:
        for x in np.arange(.02, 1, .040 * (1 if b.lod == 0 else 2)):
            a, c = C.at(x, .985, .026), C.at(x + .008, .90, .012)
            n = C.n(x, .95)
            b.limb(np.array([C.at(x, 1., -.012), a, lerp(a, c, .5) + n * .004, c, c - n * .02]), lambda t: 0 * t + .0055, "gilt", C.w(np.array([x]), np.array([.95]))[0], 4, tag="stitch")


def pin(b, B, skin, C):
    """A knight's sword through two folds of it, like a safety pin."""
    L, R = B.front.at(.590, 146, .185), B.front.at(.650, -146, .185)
    d, W = unit(R - L), skin.w(B.front.at(.62, 180))
    c, up = (L + R) / 2, B.front.on(.62, 180)[1]
    b.sword(c, d, up, W, .40, .088, .31, .175, "brown", "ball", .02, 0., root=-.10, point=.42, tag="pin")
    for a, s in ((163, 1), (-163, -1)):
        for e in (-1, 1):                                                                    # the skin is torn where it goes in and where it comes out
            q = c + d * ((B.front.at(.62, a, .05) - c) @ d + e * .046)
            b.torn(q, d * e, W, 6, .018, .054, .066, .7 * a + e, lambda k: f"scale{4 + k % 3}")


# ---------------------------------------------------------------------------------------- the back
HALF = curve([-1.24, -1.10, -.90, -.65, -.38], [24, 33, 46, 52, 46])                          # how far down on each side, degrees


def croup(b, B, skin):
    """The skin over its back, behind the saddle: too wide, so its edges hang in folds; and down the middle the ridge, wilted, because there is no dragon in it."""
    n, m = 17, 25
    hs, vs = np.linspace(-.375, -1.24, n), np.linspace(-1, 1, m)
    H, V = np.meshgrid(hs, vs, indexing="ij")
    A = HALF(H) * V
    edge = np.abs(V)
    D = .012 + .040 * ss(.55, 1, edge) * (.55 + .45 * np.sin(H * 21 + 2 * np.sign(V)))
    P = B.trunk.at(H, A, D)
    W = np.array([[skin.w(B.trunk.at(h, a)) for h, a in zip(p, q)] for p, q in zip(H, A)])
    C = Hide(P, W, B.trunk.mid(hs))
    C.lay(b, "back", 12, 14, -.006, tag="croup")
    rng = np.random.default_rng(7)
    rows = max(3, int(round(10 / b.big ** .75)))
    for r in range(rows):
        u = (r + .2) / rows
        h = lerp(-.375, -1.24, u)
        wide = 2 * math.radians(float(HALF(h))) * .44
        w0 = .118 * b.big
        cols = max(3, int(round(wide / (w0 * .80))))
        for c in range(cols + (r % 2)):
            v = (c + (0 if r % 2 else .5)) / cols
            e = abs(2 * v - 1)
            c0, n0 = C.at(u, v), C.n(u, v)
            down = unit(C.at(min(u + .10, 1), v) - C.at(max(u - .05, 0), v) + (C.at(u, 1. if v > .5 else 0.) - C.at(u, .5)) * .55 * e)
            b.scale(c0, n0, down, w0 * rng.uniform(.93, 1.08), .165 * b.big ** .6, f"scale{int(np.clip(1.5 + 3.6 * e ** 1.4 + 1.8 * u + rng.normal(0, .9), 0, 7))}", C.w(np.array([u]), np.array([v]))[0], .008, .013, .013, 2.6, rng.normal(0, 3), "croup")
    for i, h in enumerate(np.arange(-.47, -1.22, -.118 * b.big ** .7)):                         # the ridge: every spike has fallen over, now to this side, now to that
        s = (1, -1, -1, 1, 1, -1, 1)[i % 7]
        wilt(b, B.trunk, skin, h, 0, s, lerp(.31, .19, i / 7), .105)
    for s in (1, -1):
        paw(b, B, skin, s)


def wilt(b, S, skin, h, a, s, l, w):
    c, n, t, q = S.on(h, a)
    q = q * s
    k = np.linspace(0, 1, b.R(7, 2) + 1)
    turn = np.radians(np.interp(k, [0, .30, .62, 1], [4, 26, 92, 138]))                         # up, then over, then down
    d = np.cos(turn)[:, None] * unit(n - t * .35) + np.sin(turn)[:, None] * unit(q * .9 - t * .45)
    P = c + n * .012 + np.vstack([[0, 0, 0], np.cumsum(d[:-1] * (l / (len(k) - 1)), 0)])
    b.blade(P, t, w, .020, "thorn", skin.w(c), lambda x: np.interp(x, [0, .35, .7, 1], [1, .80, .46, 0]), tag="ridge")


def paw(b, B, skin, s):
    """The skin of its hind leg, empty, hanging down over the fox's thigh, with the claws still on."""
    k = np.linspace(0, 1, 13)
    h, a = lerp(-.70, -.58, k ** 1.4), lerp(46, 101, k)
    c = B.trunk.at(h, s * a, lerp(.030, .040, k))
    n = np.array([B.trunk.on(x, s * y)[1] for x, y in zip(h, a)])
    t = unit(np.gradient(c, axis=0))
    q = np.cross(n, t)
    wide = np.interp(k, [0, .35, .75, .9, 1], [.150, .105, .072, .080, .070])[:, None]
    W = np.array([skin.w(B.trunk.at(x, s * y)) for x, y in zip(h, a)])
    C = Hide(np.stack([c - q * wide - n * .020, c + n * .004, c + q * wide - n * .020], 1), np.stack([W] * 3, 1), n.mean(0))
    C.lay(b, "back", 9, 2, 0., tag="paw", least=(3, 2))
    rows = max(3, int(round(8 / b.big ** .7)))
    for i in range(rows):
        u = (i + .1) / rows
        for v in ((.22, .78), (.5,))[i % 2] if u < .55 else (.5,):
            b.scale(C.at(u, v), C.n(u, v), unit(C.at(min(u + .1, 1), v) - C.at(u, v)), lerp(.135, .115, u) * b.big ** .7, .150 * b.big ** .5, f"scale{3 + i % 4}", C.w(np.array([u]), np.array([v]))[0], .007, .014, .011, 3., 0, "paw")
    e, d, z, f = c[-1], t[-1], q[-1], n[-1]
    b.limb(np.stack([e - d * .055 + f * .004, e - d * .01 + f * .018, e + d * .03 + f * .012]), lambda x: np.interp(x, [0, .5, 1], [.040, .046, .030]), "guard", W[-1], 9, squash=1.7, up=f, tag="paw")
    for j, y in enumerate((-.055, 0, .055)):
        o = e + z * y + d * .015 + f * .012
        p = spline([o, o + d * .055 + f * .030 + z * y * .25, o + d * .115 + f * .022 + z * y * .4, o + d * .160 - f * .012 + z * y * .45], b.R(7, 2) + 1)
        b.limb(p, lambda x: .021 * (1 - x ** 1.7) + .001, "bone", W[-1], 7, tag="paw")


# ---------------------------------------------------------------------------------------- the wings
WRIST = np.array([.44, 2.16, -.62])
BONES = [((.36, .60, -.74), .94, "teal", "ball"), ((.36, .17, -.92), .90, "brown", "disc"), ((.27, -.20, -.94), .69, "black", "spike")]                                     # which way each sword points, how long its blade is, its grip and pommel


def wings(b, B, skin):
    W = skin.w(B.trunk.at(-.40, 0))                                                            # ahead of the bend of its back
    n = b.R(9, 2) + 1
    for s in (1, -1):
        m = np.array([s, 1, 1.])
        w0 = WRIST * m
        c, up, t, q = B.trunk.on(-.44, 38 * s)
        root = c + up * .010
        arm = spline([root - up * .06, root + up * .05 + X * s * .02, lerp(root, w0, .62) + Y * .05, w0], b.R(9, 3) + 1)
        b.limb(arm, lambda k: np.interp(k, [0, .1, .85, 1], [.030, .027, .023, .026]), "wood", W, 8, tag="wing")
        ribs = []
        for i, (d, l, grip, pommel) in enumerate(BONES):
            d = unit(np.array(d) * m)
            flat = unit(np.cross(d, unit(X * s * .8 + Y * .5)))
            g = unit(np.cross(d, flat) * .35 + flat)
            o = w0 + d * (.065 + .018 * i) + unit(np.cross(d, g)) * .008 * (i - 1)
            b.hilt(o, -d, g, unit(np.cross(-d, g)), W, .150 - .012 * i, .125, grip, pommel, .012, 0., "wing")
            path = o + d * np.linspace(0, l, b.R(5) + 1)[:, None]
            b.blade(path, g, .070, .016, "sword", W, lambda a: np.interp(a, [0, .8, 1], [1, .82, 0]), "wing")
            ribs.append(o + d * np.linspace(.01, l * .97, n)[:, None])
        c2, up2, *_ = B.trunk.on(-.86, 40 * s)
        ribs.append(np.linspace(lerp(root, w0, .35), c2 + up2 * .06, n))
        for i in range(3):
            b.web(ribs[i], ribs[i + 1], (("wing0", "wing2"), ("wing3", "wing1"), ("fin", "fin"))[i][s < 0], W, .30, .038 * s, 8, 10, "sail")
        if b.lod < 3:                                                                         # the lashing at the wrist
            ax = unit(w0 - arm[-3 if len(arm) > 3 else 0])
            e1 = unit(np.cross(ax, Y))
            e2 = np.cross(ax, e1)
            for k in range(4 if b.lod == 0 else 2):
                g = np.linspace(0, 2 * math.pi, b.R(12, 5) + 1)
                b.limb(w0 + ax * (-.030 + .017 * k) + (np.cos(g)[:, None] * e1 + np.sin(g)[:, None] * e2) * .040, lambda x: 0 * x + .0085, "gilt", W, 5, up=ax, tag="wing")


# ---------------------------------------------------------------------------------------- the tail
GAP = curve([.10, .28, .50], [11, 16, 25])                                                    # half of what stays open on top
LANE = curve([0, .3, .7, 1], [50, 62, 84, 98])                                                # where on the brush its empty end lies


def tail(b, B, skin):
    """The dragon's tail, laced up over the root of the brush. It doesn't close. What is left of it lies empty along the brush, down to its steel spade."""
    n, m = 13, 33
    hs, vs = np.linspace(.12, .50, n), np.linspace(0, 1, m)
    H, V = np.meshgrid(hs, vs, indexing="ij")
    A = GAP(H) + (360 - 2 * GAP(H)) * V
    P = B.tail.at(H, A, .010 + .012 * ss(.38, .5, H))
    low = ss(95, 130, np.minimum(A, 360 - A)) * ss(.30, .20, H)                               # its foremost rows below lie on the thighs: they go with the brush all the same, or single scales stay behind in the gallop
    side = np.where(A < 180, np.minimum(A, 128), np.maximum(A, 232))
    W = np.array([[(1 - k) * skin.w(B.tail.at(h, a)) + k * skin.w(B.tail.at(.27, c)) for h, a, c, k in zip(*q)] for q in zip(H, A, side, low)])
    C = Hide(P, W, B.tail.mid(hs))
    C.lay(b, "back", 6, 26, -.004, tag="sleeve")
    rng = np.random.default_rng(9)
    rows = max(2, int(round(5 / b.big ** .7)))
    for r in range(rows):
        u = (r + .1) / rows
        w0 = .128 * b.big
        around = float(np.linalg.norm(np.diff(C.at(np.full(40, u), np.linspace(0, 1, 40)), axis=0), axis=1).sum())
        cols = max(4, int(round(around / (w0 * .82))))
        for c in range(cols + (r % 2)):
            v = (c + (0 if r % 2 else .5)) / cols
            down = unit(C.at(min(u + .16, 1), v) - C.at(max(u - .08, 0), v))
            b.scale(C.at(u, v), C.n(u, v), down, w0 * rng.uniform(.94, 1.07), .155 * b.big ** .6, f"scale{int(np.clip(3 + 3.6 * u + rng.normal(0, 1), 0, 7))}", C.w(np.array([u]), np.array([v]))[0], .007, .014, .013, 2.2, rng.normal(0, 3), "sleeve")
    if b.lod < 3:                                                                             # the lacing: crossed over the gap, and the fur swells out between
        eyes = np.linspace(.05, .93, 5 if b.lod < 2 else 3)
        for i, (x, y) in enumerate(zip(eyes, eyes[1:])):
            for a, c in (((x, .012), (y, .988)), ((x, .988), (y, .012))):
                p, q = C.at(*a, .016), C.at(*c, .016)
                mid = B.tail.at(lerp(hs[0], hs[-1], (x + y) / 2), 0, .030 + (.012 if a[1] < .5 else 0))
                line = spline([p, lerp(p, mid, .55) + Y * .006, mid, lerp(q, mid, .55) + Y * .006, q], b.R(10, 4) + 1)
                b.limb(line, lambda k: 0 * k + .0125, "gilt", np.repeat(np.array([skin.w(z) for z in line]), max(3, b.R(6, 3)) + 1, 0), 6, tag="lace")
        for k, s in ((.988, 1), (.012, -1)):                                                   # the bow at its end
            c = B.tail.at(.50, 0, .045)
            t = unit(B.tail.mid(.55) - B.tail.mid(.45))
            loop = spline([c, c + X * s * .07 + Y * .045 + t * .01, c + X * s * .135 + Y * .02 + t * .03, c + X * s * .10 - Y * .012 + t * .035, c + t * .005], b.R(14, 6) + 1)
            b.limb(loop, lambda x: 0 * x + .0125, "gilt", skin.w(c), 6, tag="lace")
            e = B.tail.at(.66, s * 26, .02)
            end = spline([c, lerp(c, e, .5) + Y * .03, e], b.R(8, 3) + 1)
            b.limb(end, lambda x: 0 * x + .0115, "gilt", np.repeat(np.array([skin.w(z) for z in end]), max(3, b.R(6, 3)) + 1, 0), 6, tag="lace")
    strip(b, B, skin)


def strip(b, B, skin):
    """The empty end of its tail: flat, hanging down over the left side of the brush, with the spade it used to strike with."""
    k = np.linspace(0, 1, 15)
    h, a = lerp(.46, 1.14, k), -LANE(k)                                                     # along the tail left is the other way round
    c = B.tail.at(h, a, .030)
    n = np.array([B.tail.on(x, y)[1] for x, y in zip(h, a)])
    t = unit(np.gradient(c, axis=0))
    q = np.cross(n, t)
    wide = lerp(.075, .034, k)[:, None]
    W = np.array([skin.w(B.tail.at(x, y)) for x, y in zip(h, a)])
    P = np.stack([c - q * wide - n * .008, c + n * .004, c + q * wide - n * .008], 1)
    C = Hide(P, np.stack([W] * 3, 1), n.mean(0))
    C.lay(b, "back", 10, 2, 0., tag="strip", least=(4, 1))
    for i in range(max(3, int(11 / b.big ** .7))):
        u = (i + .1) / max(3, int(11 / b.big ** .7))
        s = (-.12, .12)[i % 2]
        b.scale(C.at(u, .5 + s), C.n(u, .5), unit(C.at(min(u + .1, 1), .5) - C.at(u, .5)), lerp(.115, .060, u) * b.big ** .7, lerp(.125, .080, u) * b.big ** .5, f"scale{4 + i % 3}", C.w(np.array([u]), np.array([.5]))[0], .006, .014, .009, 3., 0, "strip")
    e, d, z, f = c[-1], t[-1], q[-1], n[-1]
    d = unit(d - Y * .25)
    x = np.linspace(-.12, 1, b.R(12, 4) + 1)
    b.blade(e + d * (.27 * x)[:, None], z, .20, .030, "spade", W[-1], lambda k: np.interp(k, [0, .10, .16, .26, .36, .60, 1], [.16, .14, .30, .92, 1., .62, 0]), tag="spade")


# ---------------------------------------------------------------------------------------- the mask
FACE = curve([.02, .10, .19, .245, .295, .345, .39, .45, .515, .565], [15, 17, 18, 30, 41, 34, 21, 17, 18, 8])      # half as wide as this, degrees round its head: between the ears, out over the eyes, a snout
H0, LAST = .235, .565                                                                         # where on the fox's head it begins: between the ears; how long it is


def mask(b, B, skin):
    """The dragon's face, pushed up on the fox's brow as one pushes up a mask to breathe: flat, its nose between the fox's eyes, and nobody in its eyeholes."""
    W = b.w("head")
    U, V = np.meshgrid(np.linspace(.02, LAST, b.R(72, 7) + 1), np.linspace(-1, 1, 2 * b.R(24, 3) + 1), indexing="ij")
    A = FACE(U) * V
    P = B.head.at(H0 + U, A)
    N = np.array([[B.head.on(H0 + u, a)[1] for u, a in zip(p, q)] for p, q in zip(U, A)])
    e = np.abs(V)
    y = np.radians(np.abs(A)) * .42                                                           # metres from its middle
    g = lambda c, w, x: np.exp(-((x - c) / w) ** 2)  # noqa: E731
    snout = .056 * ss(.335, .41, U) * ss(LAST + .004, LAST - .035, U) * ss(1.05, .45, e)
    keel = .020 * g(0, .030, y) * ss(.12, .30, U) * ss(.42, .36, U)
    nose = .020 * g(.040, .019, y) * g(.522, .020, U) - .012 * g(.036, .010, y) * g(.535, .010, U)
    bar = U - (.392 - .62 * y)                                                                # the brows: two bars that meet over the nose, as a scowl does
    brow = .044 * g(-.014, .025, bar) * ss(.0, .03, y) * ss(1.03, .80, e)
    hole = .030 * g(0, 1, np.hypot((U - .334 + .30 * (y - .120)) / .030, (y - .120) / .052))
    ridge = .008 * g(0, .010, y) * ss(.34, .20, U)
    P = P + N * (.015 + snout + keel + nose + brow - hole + ridge)[..., None]
    b.grid(P, "mask", W, np.stack([(U - .02) / (LAST - .02), e], -1), Y, tag="mask")
    if b.lod < 3:                                                                             # its edge, folded back
        for j, s in ((0, -1), (-1, 1)):
            b.grid(np.stack([P[:, j], P[:, j] - N[:, j] * .022], 1), "back", W, None, X * s + Y * .2, tag="mask")
        for i, s in ((0, -1), (-1, 1)):
            b.grid(np.stack([P[i], P[i] - N[i] * .022], 1), "back", W, None, Z * s, tag="mask")
    for s in (1, -1):                                                                         # two small horns, flat between its ears, and three spines on each cheek
        c, n, t, q = B.head.on(H0 + .13, 10.5 * s)
        p = spline([c + n * .004, c + n * .075 - t * .055 + X * s * .008, c + n * .120 - t * .170 + X * s * .026, c + n * .155 - t * .300 + X * s * .044, c + n * .235 - t * .400 + X * s * .034], b.R(12, 3) + 1)
        b.limb(p, lambda k: .040 * (1 - k ** 1.7) + .002, "bone", W, 9, tag="horn", ring=.05 if b.lod == 0 else 0.)
        for i, (x, l) in enumerate(((.262, .150), (.297, .130), (.330, .095))):
            if b.lod == 3 and i:
                continue
            c, n, t, q = B.head.on(H0 + x, s * float(FACE(x)) * .96)
            k = np.linspace(-.1, 1, b.R(4, 1) + 1)
            b.blade(c + n * .018 + unit(-t * .55 + X * s * .80 + n * .20) * (l * k)[:, None], n, .040, .014, "thorn", W, lambda x: np.interp(x, [0, .3, 1], [.9, 1, 0]), tag="horn")
    if b.lod < 3:                                                                             # the cord it is tied on with: behind the ears and under the jaw
        for s in (1, -1):
            a = np.linspace(float(FACE(.05)) * .98, 180, b.R(30, 9) + 1)
            h = curve([24, 60, 100, 140, 176], [H0 + .055, H0 - .060, H0 - .055, H0 + .010, H0 + .040])(a)
            line = B.head.at(h, a * s, .014 + .036 * ss(28, 50, a))                         # it lies in the fur, not under it
            b.rope(line, .0125, W, "rope", 5, tag="cord", least=8)


def build(b, B, skin):
    C = cape(b, B, skin)
    pin(b, B, skin, C), croup(b, B, skin), wings(b, B, skin), tail(b, B, skin), mask(b, B, skin)


def covers(B):
    """What of the steel lies over the fur: surface, whether a place on it is covered, and how high the steel's outside is there."""
    def shoulder(h, a):
        v = (h - BACK(np.abs(a))) / (FRONT(np.abs(a)) - BACK(np.abs(a)))
        return (v > .02) & (v < .97), loose(h, a, np.clip(v, 0, 1))

    def back(h, a):
        e = np.abs(a) / HALF(h)
        return (h < -.375) & (h > -1.25) & (e < .98), .012 + .024 * ss(.55, 1, e)

    def sleeve(h, a):
        return (h > .10) & (h < .51) & (np.abs(a) > GAP(h) + 1), .012 + 0 * h

    def empty(h, a):
        k = (h - .46) / (1.14 - .46)
        return (k > 0) & (k < 1) & (np.abs(a + LANE(np.clip(k, 0, 1))) < np.degrees(lerp(.085, .045, np.clip(k, 0, 1)) / .5)), .025 + 0 * h

    def brow(h, a):
        return (h > H0 + .02) & (h < H0 + LAST) & (np.abs(a) < FACE(np.clip(h - H0, .02, LAST)) * .97), 0 * h - .02
    fold = lambda P: (P[:, 2] > -1.19) & (P[:, 1] < 1.32)                                     # the fold between the thighs keeps its hair: the brush carries the sleeve away from it
    return (B.front, shoulder), (B.trunk, back), (B.tail, sleeve, fold), (B.tail, empty), (B.head, brow)


def trims(name, a, F, B):
    return cut(name, a, F, covers(B), "steel")


def cut(name, a, F, over_, what):
    """Hair whose root is under the steel ends where it would come through; hair from beside it lies over its edge. Every strip's corners run from its root to its tip, two and two."""
    if not name.startswith(("fur_", "layer_2")):
        return F
    P = a["POSITION"].astype(float)
    under, pokes, spared = np.zeros(len(P), bool), np.zeros(len(P), bool), np.zeros(len(P), bool)
    for S, over, *spare in over_:
        spared |= spare[0](P) & (P[:, 2] < -.96) if spare else False
        k = np.flatnonzero((np.linalg.norm(P[:, None] - S.mid(np.linspace(S.lo, S.hi, 9))[None], axis=2).min(1) < 1.1) & ~(spare[0](P) if spare else np.zeros(len(P), bool)))
        h, x, r = S.find(P[k])
        on, d = over(h, x)
        on &= ~np.isnan(r)
        up = r - S._g(S.R, h, x) - d
        under[k] |= on & (up < .004) & (up > -.22)
        pokes[k] |= on & (up > -.004) & (up < .16)
    if name == "layer_2":
        keep = ~(under | pokes)[F].any(1) | spared[F].any(1)
    else:
        lo, hi = F.min(1), F.max(1)
        joined = np.zeros(len(P) + 1, int)
        np.add.at(joined, lo, 1), np.add.at(joined, hi, -1)
        strip = np.r_[0, np.cumsum(np.cumsum(joined)[:-2] == 0)]                            # a corner no triangle reaches past is the last of its strip
        root = np.zeros(strip[-1] + 1, bool)
        start = np.r_[0, np.flatnonzero(np.diff(strip)) + 1]
        root[strip[start]] = under[start] | under[np.minimum(start + 1, len(P) - 1)]
        first = np.full(strip[-1] + 1, len(P))
        m = np.flatnonzero(pokes & root[strip])
        np.minimum.at(first, strip[m], m)
        keep = hi < first[strip[lo]]
    print(f"hair under the {what}:", name, int((~keep).sum()), "triangles of", len(F), flush=True)
    return F[keep]
