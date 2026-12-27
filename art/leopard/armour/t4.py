# SPDX-License-Identifier: MIT
"""Steel (t4) on the leopard. The dragon no knight could kill has hackles, and they are the knights' swords: flat along her back while she slinks; when she arches for the leap they rise one after the other and
spread the dead men's cloaks between them like a sail. After the swords failed they tried to bell her: the bell hangs at her throat, and she wears its clapper on her tail.

Nothing here moves by itself. Her arch sits between the pelvis and spine_003, right behind the saddle; what is fixed ahead of it and points back stands off when the back bends away under it."""
import json
import math
from pathlib import Path

import numpy as np

from .cover import Cover
from .shapes import NARROW, X, Y, Z, curve, lerp, spline, ss, unit

SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture
SWORDS = {1: [  # her left row and her right one, from the front: how far back, how far round, blade, rake, how far it leans out, roll, guard, grip, whose, the guard's bow, how far ahead its turn is taken
    (-.355, 8, .49, 34, 14, 35, .240, .150, "brown", "ball", .030, .19), (-.500, 10, .48, 27, 20, -48, .265, .160, "teal", "disc", -.030, .14), (-.660, 11, .42, 20, 26, 40, .215, .140, "black", "spike", .0, .07), (-.840, 12, .33, 14, 33, -35, .190, .125, "brown", "disc", .025, .0)],
    -1: [(-.405, 9, .51, 32, 16, -40, .270, .165, "black", "disc", -.025, .18), (-.560, 11, .45, 25, 22, 46, .220, .145, "teal", "ball", .030, .12), (-.725, 12, .38, 18, 28, -44, .205, .135, "brown", "spike", .0, .05), (-.900, 12, .28, 13, 35, 38, .170, .115, "black", "ball", -.015, .0)]}


def put(b, S, skin, h, a, w, l, k, back=1., side=0., lift=.014, tip=.022, keel=.010, roll=0., ahead=0., leaf=None, tag="scale"):
    """A scale on surface S: h along, a round; its tip looks to the tail (side: how much of it to the animal's lower side)."""
    c, n, t, q = S.on(h, a)
    d = -t * back + q * (side if a >= 0 else -side)
    R = max(float(S._g(S.R, h, a)), .08)
    b.scale(c, n, d, w, l, f"scale{k}", skin.w(S.at(h + ahead, a)), lift, tip, keel, .55 / R, roll, tag, leaf)


def croup(b, B, skin):
    """Steel along her back behind the saddle: broad over the loin, running out in a tongue on the tail and one down each haunch."""
    rng = np.random.default_rng(4)
    half = curve([-1.40, -1.25, -1.05, -.80, -.55, -.27], [9, 15, 25, 39, 40, 33])
    step = .068 * b.big ** .7
    hs = np.arange(-.245, -1.36, -step)
    for r, h in enumerate(hs):
        w = lerp(.105, .070, ss(-.9, -1.35, h)) * b.big
        g = math.degrees(w * .80 / .34)
        for a in np.arange(-6, 7) * g + (r % 2) * g / 2:
            if abs(a) > half(h) + 2 or b.lod == 3 and abs(a) > half(h) * .8:
                continue
            rim = abs(a) / max(half(h), 1)
            k = int(np.clip(3.4 + 3.3 * rim ** 1.3 + 1.6 * ss(-1.0, -1.3, h) + rng.normal(0, 1.3), 0, 7))
            put(b, B.trunk, skin, h, a + rng.normal(0, .8), w * rng.uniform(.93, 1.07), .172 * b.big ** .6 * lerp(1, .85, rim) * rng.uniform(.95, 1.08), k, side=.10 + .30 * rim, tip=.020 + .010 * rim, lift=.016, tag="croup")
    way = curve([0, .35, .7, 1], [[-.66, 40], [-.86, 55], [-1.02, 74], [-1.10, 97]])         # the tongue on the haunch
    for r, u in enumerate(np.arange(0, 1.001, .078 * b.big)):
        h, a = way(u)
        for s in (1, -1):
            for j in ((0,) if b.lod == 3 else ((-1, 0, 1), (-.5, .5))[r % 2] if u < .45 else ((-.5, .5), (0,))[r % 2] if u < .8 else (0,)):
                put(b, B.trunk, skin, h + .030 * j, s * (a + 11 * j), lerp(.086, .052, u) * b.big, lerp(.140, .100, u) * b.big ** .6, int(np.clip(2 + 4.5 * u + 2 * abs(j), 0, 7)), back=1 - .55 * u, side=.65 + .5 * u, lift=.016, tip=.022, tag="haunch")


def neck(b, B, skin):
    """A narrow strip from the nape to the saddle, under the rider's hands: flat."""
    rng = np.random.default_rng(7)
    step = .058 * b.big ** .7
    for r, h in enumerate(np.arange(.63, -.001, -step)):
        w = lerp(.074, .096, ss(.6, .05, h)) * b.big
        g = math.degrees(w * .80 / .30)
        half = lerp(13, 27, ss(.62, .08, h))
        up = ss(.24, .40, h)                                                              # flat where the rider's hands and chest are
        for a in np.arange(-3, 4) * g + (r % 2) * g / 2:
            if abs(a) <= half:
                put(b, B.neck, skin, h, a, w, .138 * b.big ** .6, int(np.clip(2.4 + 3.6 * abs(a) / half + rng.normal(0, 1.1), 0, 7)), side=.25 * abs(a) / half, lift=lerp(.008, .015, up), tip=lerp(.006, .013, up), keel=.006, tag="neck")
    for r, h in enumerate(np.arange(.72, .565, -step)):
        for a in np.arange(-2, 3) * 17 + (r % 2) * 8.5:
            if abs(a) < 30:
                put(b, B.trunk, skin, h, a, .098 * b.big, .140 * b.big ** .5, 3 + r % 2 + (abs(a) > 20), side=.1, lift=.008, tip=.004, keel=.005, tag="neck")


def shoulders(b, B, skin):
    """Each shoulder blade carries a fan of long scales: when the blade slides, the fan slides over the strip. On her left a knight's buckler lies on it, with the holes of her four teeth."""
    rows = (.985, (34, 50, 66), .105, .155), (.900, (32, 49, 66, 82), .112, .170), (.800, (38, 55, 72, 89), .108, .180), (.700, (48, 65, 82), .092, .165)
    for r, (h, A, w, l) in enumerate(rows):
        for i, a in enumerate(A[::2] if b.lod == 3 else A):
            for s in (1, -1):
                if s > 0 and r in (1, 2) and i in (0, 1) and b.lod < 3:
                    continue                                                                  # under the buckler
                put(b, B.trunk, skin, h, s * a, w * b.big ** .8, l, int(np.clip(3 + 1.3 * i + r * .5, 0, 7)), side=.35 + .22 * i, lift=.014 + .004 * (3 - r), tip=.020, keel=.012, leaf=NARROW if r == 0 else None, tag="shoulder")
    for i, (h, a, l, a2) in enumerate(((.95, 58, .150, 73), (.86, 62, .180, 78), (.76, 66, .150, 77))):         # three small ones on the ridge of each blade, on its joint alone: they rise and sink with it
        for s in (1, -1):
            c, n, t, q = B.trunk.on(h, a2 if s > 0 else -a)                                      # beside the rider's arms, not under them; on her left under the buckler
            k = np.linspace(-.15, 1, b.R(4, 1) + 1)
            b.blade(c + unit(-t + n * .50 + X * s * .42) * (l * k)[:, None] - n * (.10 * np.maximum(k, 0) ** 2 * l)[:, None], q, .060, .016, "thorn", b.w(f"shoulder_{'L' if s > 0 else 'R'}"), lambda k: np.interp(k, [0, .3, .6, 1], [.7, 1, .72, 0]), tag="blade")
    c, n, t, q = B.trunk.on(.835, 52)
    buckler(b, c + n * .038, unit(n + .10 * Y), t, .128, skin.w(c))


def buckler(b, c, n, t, r, W):
    n = unit(n)
    t = unit(t - n * (t @ n))
    q = np.cross(n, t)
    m = max(6, b.R(28, 7)) + 1
    g = np.linspace(0, 2 * math.pi, m)
    O = np.cos(g)[:, None] * t + np.sin(g)[:, None] * q
    ring = lambda x, h: c + O * r * x + n * h
    prof = [(1.0, -.004), (1.0, .010), (.93, .014), (.88, .012), (.60, .022), (.26, .028), (.25, .036), (.14, .052), (0, .057)] if b.lod < 2 else [(1.0, .0), (.6, .022), (0, .05)]
    P = np.stack([ring(x, h) for x, h in prof], 1)
    uv = np.stack([np.stack([.5 + .5 * x * np.cos(g), .5 + .5 * x * np.sin(g)], -1) for x, _ in prof], 1)
    b.grid(P, "shield", W, uv, n, tag="buckler")
    if b.lod < 2:
        b.grid(np.stack([ring(1.0, -.004), ring(.0, .006)], 1), "back", W, None, -n, tag="buckler")
        for x, y in ((.36, .50), (.36, -.50), (-.52, .34), (-.52, -.34)):                    # where her teeth went through
            b.torn(c + (t * x + q * y) * r + n * .016, n, W, 5, .012, .022, .030, 1.3 * x + y, lambda k: "shield_torn")


def breast(b, B, skin):
    """The rope they laid round her neck, with teeth of steel on it like a ruff, and the bell."""
    a = np.linspace(-180, 180, b.R(56, 14) + 1)
    h = .055 + .215 * (np.abs(a) / 180) ** 1.3 + .055 * ss(130, 180, np.abs(a))
    n = np.array([B.neck.on(x, y)[1] for x, y in zip(h, a)])
    low = ss(78, 40, np.abs(a))[:, None]                                                    # over her neck it runs under the steel: the rider's arms and chest are there
    P = B.neck.at(h, a) + n * lerp(.016, .002, low)
    W = np.array([skin.w(p) for p in P])
    line = lambda r, turn: (lambda p: p)(P + n * .004)
    m = max(3, b.R(6, 3)) + 1
    g = np.linspace(0, 2 * math.pi, m)
    T = unit(np.gradient(P, axis=0))
    S = np.cross(T, n)
    R = P[:, None] + lerp(.0125, .009, low)[:, None] * (np.cos(g)[None, :, None] * S[:, None] + np.sin(g)[None, :, None] * n[:, None])
    uv = np.stack(np.meshgrid(np.arange(len(P)) / len(P) * 1.55, np.linspace(0, 1, m), indexing="ij"), -1)
    b.grid(R, "rope", np.repeat(W, m, 0), uv, P, tag="rope")
    for i, x in enumerate(np.arange(-168, 169, 14 if b.lod < 2 else 28) if b.lod < 3 else (-126, -84, 84, 126)):
        if abs(x) < 50 or abs(x) > 175:
            continue
        k = np.argmin(np.abs(a - x))
        far = ss(60, 180, abs(x))
        side = ss(50, 85, abs(x)) * ss(165, 120, abs(x))                                       # beside her neck they stand out like a cat's ruff
        b.scale(P[k] + n[k] * .002, n[k], -Y * 1.0 - Z * .25 * side, lerp(.056, .080, far) * b.big ** .7, lerp(.105, .150, far) + .045 * side, f"scale{(3, 5, 4, 6)[i % 4]}", skin.w(P[k] - Y * .03), .006, .018 + .050 * side, .010, 1.6, tag="ruff")
    k = 0
    top = P[k] + n[k] * .020
    bell(b, top, skin)


def bell(b, top, skin):
    """Bronze, dented, without its clapper."""
    W = .40 * b.w("fur_bib") + .60 * skin.w(top)                                              # it swings with the fur of her breast, but not so far that it goes into a foreleg
    c = top + Y * .040 + Z * .036
    m = max(6, b.R(20, 6)) + 1
    prof = [(.000, .012), (.020, .010), (.034, -.004), (.040, -.030), (.047, -.068), (.060, -.098), (.076, -.112), (.074, -.118), (.060, -.112), (.042, -.070), (.030, -.030), (.0, -.016)] if b.lod < 2 else [(.0, .012), (.036, -.006), (.047, -.068), (.076, -.114)]
    g = np.linspace(0, 2 * math.pi, m)
    lean = unit(np.array([.10, 1, .13]))
    e1 = unit(np.cross(lean, Z))
    e2 = np.cross(e1, lean)
    dent = 1 - .10 * np.exp(-((g - 1.9) / .45) ** 2) - .06 * np.exp(-((g - 4.4) / .3) ** 2)
    P = np.stack([c + lean * y + (np.cos(g)[:, None] * e1 + np.sin(g)[:, None] * e2) * (r * dent if -.11 < y < -.02 else r * np.ones(m))[:, None] for r, y in prof], 1)
    v = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.array(prof), axis=0), axis=1))]
    uv = np.stack(np.meshgrid(np.linspace(0, 1, m), v / v[-1] if b.lod < 2 else v / v[-1] * .52, indexing="ij"), -1)
    b.grid(P, "bell", W, uv, np.repeat((c + lean * -.05)[None], m, 0) if b.lod > 1 else None, tag="bell")
    if b.lod < 3:
        a = np.linspace(0, 2 * math.pi, b.R(10, 5) + 1)
        b.limb(c + lean * .022 + np.cos(a)[:, None] * lean * .016 + np.sin(a)[:, None] * e1 * .013, lambda t: 0 * t + .0045, "guard", W, 5, up=Z, tag="bell")


def hackles(b, B, skin):
    """Two rows of swords with the cloaks between them, like two folded wings on her rump. The first sword goes with the loin, the last with the pelvis, and between those two lies her whole arch: they close when she
    stretches and stand open left and right of her when she arches. Their feet reach 14 cm into her, for the arch draws them out by up to 8."""
    n, sails = b.R(9, 2) + 1, 0
    for s, row in SWORDS.items():
        ribs = []
        for h, a0, L, rake, lean, roll, guard, grip, kind, pommel, bend, ahead in row:
            c, up, t, q = B.trunk.on(h, s * a0)
            W = skin.w(B.trunk.at(h + ahead, s * a0 * .5))
            a, e = math.radians(rake), math.radians(lean)
            d = unit((-t * math.cos(e) + X * s * math.sin(e)) * math.cos(a) + Y * math.sin(a))
            flat = unit(np.cross(d, X * s * math.cos(e) + Y * math.sin(e) * .6))
            broad = math.cos(math.radians(roll)) * unit(np.cross(flat, d)) + math.sin(math.radians(roll)) * flat
            c = c + up * .004
            b.sword(c, d, broad, W, L, .062, guard, grip, kind, pommel, bend, 0., root=-.14, tag="sword")
            ribs.append((c + d * np.linspace(-.03, L * .95, n)[:, None] + up * .004, W))
        c, up, t, q = B.trunk.on(row[-1][0] - .16, s * 17)                                    # the sail's last corner lies on her croup
        ribs.append((c + unit(-t + up * .40 + X * s * .45) * np.linspace(-.02, .16, n)[:, None] + up * .012, skin.w(c)))
        for i in range(len(row)):
            sail(b, *ribs[i], *ribs[i + 1], f"wing{((0, 1, 2, 3), (2, 0, 3, 1))[s < 0][i]}", s * (1 if i % 2 else -1))
    for r, h in enumerate(np.arange(-.29, -1.26, -.083 * b.big ** .8)):                      # and long scales: one row between the wings, a lower one outside each of them
        for a0 in ((0,) if r % 2 else (28, -28)):
            c, up, t, q = B.trunk.on(h, a0 * lerp(1, .75, ss(-.9, -1.25, h)))
            u, s = r / 12, np.sign(a0)
            a = math.radians(lerp(24, 32, u))
            d = unit(-t * math.cos(a) + up * math.sin(a) + X * s * .42)
            L, k = lerp(.30, .15, u) * (1 if a0 == 0 else .74), np.linspace(-.22, 1, b.R(5, 1) + 1)
            b.blade(c + d * (L * k)[:, None] + up * (.12 * np.maximum(k, 0) ** 2 * L)[:, None], X + up * .25 * s, .056, .016, "thorn", skin.w(B.trunk.at(h + .13, 0)), lambda k: np.interp(k, [0, .3, .6, 1], [.6, 1, .72, 0]), tag="hackle")


def sail(b, P0, W0, P1, W1, isl, way):
    """A cloak between two swords. At rest it lies in a fold; it goes with one sword at one edge and with the next at the other."""
    m, k = b.R(8, 2) + 1, len(P0)
    q = np.linspace(0, 1, m)[:, None, None]
    P = P0[None] * (1 - q) + P1[None] * q
    v = np.linspace(0, 1, k)
    fold = np.sin(np.pi * 2 * np.linspace(0, 1, m))[:, None] * v[None] ** .8 * .030 * way
    P = P + X * fold[..., None]
    q = np.broadcast_to(q[..., 0], (m, k)).reshape(-1, 1)
    b.grid(P, isl, W0[None] * (1 - q) + W1[None] * q, soft=True, tag="sail")


def roll(b, B, skin):
    """The cloak nobody needs any more, folded flat before the saddle, where the rider lies in the gallop, its two ends wound up and tied beside her withers. It lies on the saddle cloth's front edge and goes with it."""
    J = skin.q
    C, w = J["cloth.P"].astype(float), np.zeros((len(J["cloth.P"]), len(skin.joints)))
    np.add.at(w, (np.arange(len(w))[:, None], J["cloth.J"].astype(int)), J["cloth.W"])
    a = np.linspace(-64, 64, b.R(30, 8) + 1)
    n = np.array([B.trunk.on(.560, x)[1] for x in a])
    e = ss(40, 58, np.abs(a))
    r, flat = lerp(.040, .031, e), lerp(.010, .029, e)                                         # half as wide and half as thick
    P = B.trunk.at(.572 - .050 * (np.abs(a) / 47) ** 2, a) + n * (.008 + flat[:, None])
    W = np.array([w[np.argsort(np.linalg.norm(C - p, axis=1))[:6]].mean(0) for p in P])
    m = max(4, b.R(12, 4)) + 1
    g = np.linspace(0, 2 * math.pi, m)
    T = unit(np.gradient(P, axis=0))
    S = np.cross(T, n)
    wave = 1 + .06 * np.sin(np.arange(len(P)) * 2.1)[:, None] * np.cos(g * 2 + 1)[None]
    R = P[:, None] + (r[:, None] * wave)[..., None] * np.cos(g)[None, :, None] * S[:, None] + (flat[:, None] * wave)[..., None] * np.sin(g)[None, :, None] * n[:, None]
    b.grid(R, "roll", np.repeat(W, m, 0), None, P, tag="roll")
    for e in (0, -1):
        b.grid(np.stack([R[e], np.repeat(P[e][None], m, 0)], 1), "roll_end", np.repeat(W[e][None], 2 * m, 0), np.stack([np.stack([.5 + .5 * np.cos(g), .5 + .5 * np.sin(g)], -1), np.full((m, 2), .5)], 1), T[e] * (-1 if e == 0 else 1), tag="roll")
    if b.lod < 3:
        for x in (-50, -48.4, 48.4, 50):
            i = np.argmin(np.abs(a - x))
            k = np.linspace(0, 2 * math.pi, b.R(14, 5) + 1)
            b.limb(P[i] + (r[i] + .003) * np.cos(k)[:, None] * S[i] + (flat[i] + .003) * np.sin(k)[:, None] * n[i] + T[i] * (x - a[i]) * .006, lambda t: 0 * t + .0055, "gilt", W[i], 5, up=T[i], tag="tie")


def tail(b, B, skin):
    """A single row that runs out on the tail; then fur. A rope with a rag of cloak; and near the tip, on a cord, the clapper of the bell."""
    for r, h in enumerate(np.arange(.08, 1.72, .125 * b.big ** .8)):                         # a dragon's ridge, lower and lower
        c, n, t, q = B.tail.on(h, 0)
        u, L = h / 1.75, lerp(.20, .075, h / 1.75)
        k = np.linspace(-.15, 1, b.R(4, 1) + 1)
        b.blade(c + unit(t + n * .62) * (L * k)[:, None] - n * (.16 * np.maximum(k, 0) ** 2 * L)[:, None], n, lerp(.075, .036, u), .014, "thorn", skin.w(c), lambda k: np.interp(k, [0, .3, .6, 1], [.8, 1, .70, 0]), tag="ridge")
    for r, h in enumerate(np.arange(.10, 1.16, .072 * b.big ** .8)):
        u = ss(.05, 1.15, h)
        for a in ((-19, 19) if r % 2 and h < .62 and b.lod < 3 else (0,)):
            c, n, t, q = B.tail.on(h, a)
            b.scale(c, n, t, lerp(.082, .044, u) * b.big, lerp(.120, .070, u) * b.big ** .6, f"scale{int(3 + 4 * u)}", skin.w(c), .010, lerp(.020, .014, u), .010, 6., tag="tail")
    ring(b, B, skin, 1.42, .013)
    c, n, t, q = B.tail.on(1.42, 40)
    b.rag(c + n * .012, t * .8 - Y * .6, q, .24, .085, "rag0", skin.w(c), skin.w(B.tail.at(1.72, 40)), .8, .02)
    c, n, t, q = B.tail.on(1.43, -55)
    b.rag(c + n * .012, t * .9 - Y * .4, q, .17, .070, "rag1", skin.w(c), skin.w(B.tail.at(1.66, -55)), .8, .02)
    c, n, t, q = B.tail.on(2.30, 12)                                                         # the clapper of the bell, lashed along the top of her tail like the head of a club: nothing hangs, nothing drags
    W = skin.w(B.tail.at(2.44, 0))
    f, e = c + n * .012, B.tail.on(2.62, 12)
    z = e[0] + e[1] * .040
    b.limb(np.linspace(f, z, b.R(13, 6) + 1), lambda t: np.interp(t, [0, .05, .50, .60, .68, .76, .84, .90, .97, 1], [.010, .013, .014, .032, .044, .042, .024, .015, .019, .010]), "clapper", W, 16 if b.lod == 0 else 8, up=n, tag="clapper")
    if b.lod < 3:
        ring(b, B, skin, 2.38, .009, 12)
        ring(b, B, skin, 2.44, .010, 12)
        g = np.linspace(0, 2 * math.pi, b.R(12, 5) + 1)                                        # the eye it hung by
        o, x = unit(z - f), unit(np.cross(n, z - f))
        b.limb(f - o * .018 + np.cos(g)[:, None] * o * .022 + np.sin(g)[:, None] * x * .022, lambda t: 0 * t + .007, "clapper", W, 5, up=n, tag="clapper")


def ring(b, B, skin, h, r, over=None):
    m = b.R(18, 6) + 1
    a = np.linspace(0, 360, m)
    P = B.tail.at(h, a, r * .7 + (0 if over is None else .040 * np.exp(-(((a - over + 180) % 360 - 180) / 17) ** 2)))
    b.limb(P, lambda t: 0 * t + r, "rope", np.repeat(np.array([skin.w(p) for p in P]), max(3, b.R(6, 3)) + 1, 0), 6, up=unit(B.tail.mid(h + .02) - B.tail.mid(h - .02)), tag="rope")


# ------------------------------------------------------------------------------------------------ the face
MASK = curve([.06, .14, .22, .285, .330, .370, .405, .440, .475, .505], [15, 17, 20, 30, 47, 58, 44, 24, 13, 6])    # half as wide as this, degrees: between the ears, out over the brows, a point between the eyes


def mask(b, B, skin):
    """Close and small: from between the ears over the brow, with two points swept back over the eyes: the M every cat has on its forehead. Eyes, ears, nose and whiskers stay free."""
    W = b.w("head")
    h, v = np.linspace(.06, .505, b.R(26, 5) + 1), np.linspace(-1, 1, 2 * b.R(8, 2) + 1)
    U, V = np.meshgrid(h, v, indexing="ij")
    A = MASK(U) * V
    H = U - .055 * np.abs(V) ** 1.6 * ss(.30, .37, U) * ss(.47, .41, U)                       # the brows' tips go back
    P = B.head.at(H, A)
    N = np.zeros_like(P)
    for i in range(P.shape[0]):
        for j in range(P.shape[1]):
            N[i, j] = B.head.on(H[i, j], A[i, j])[1]
    edge = 1 - np.abs(V)
    lift = .009 + .010 * np.exp(-(V / .10) ** 2) * ss(.12, .30, U) + .008 * np.exp(-((np.abs(V) - .72) / .16) ** 2) * ss(.28, .36, U) * ss(.47, .41, U)
    P = P + N * lift[..., None]
    b.grid(P, "mask", W, np.stack(np.broadcast_arrays((U - .06) / .445, np.abs(V)), -1), Y, tag="mask")
    if b.lod < 3:
        for j, s in ((0, -1), (-1, 1)):
            b.grid(np.stack([P[:, j], P[:, j] - N[:, j] * .010], 1), "back", np.tile(W, (2 * len(P), 1)), None, X * s + Y * .2, tag="mask")


COVER = []                                                                                 # presses her own fur down


def build(b, B, skin):
    croup(b, B, skin), neck(b, B, skin), shoulders(b, B, skin), hackles(b, B, skin), breast(b, B, skin), roll(b, B, skin), tail(b, B, skin), mask(b, B, skin)
    COVER[:] = [Cover(b, skin, ("croup", "haunch", "neck", "shoulder", "buckler", "roll", "tail", "mask", "ruff", "bell", "clapper"), ("rope", "tie"))]


def trims(name, a, F):
    return COVER[0].trims(name, a, F)
