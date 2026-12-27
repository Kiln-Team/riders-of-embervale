# SPDX-License-Identifier: MIT
"""What the thief's game needs beside the fox: the boot, the thicket it hides in, and a wooden doll of the player's size for the pictures. Everything is counted out here, nothing comes from elsewhere.

Each gives a list of parts: (name of the stuff, points, triangles), metres, y up, z ahead; leaves also a colour for each point and the number of the leaf it belongs to."""
import math

import numpy as np

STRAP = np.array([0.0, .505, -.142])                                                             # the boot's own place that hangs in the mouth


def loft(rings, close=(False, False)):
    """A skin through rings of the same number of points."""
    n = len(rings[0])
    P = [np.asarray(r, float) for r in rings]
    F = [q for i in range(len(P) - 1) for j in range(n) for q in ((i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n), (i * n + j, (i + 1) * n + (j + 1) % n, (i + 1) * n + j))]
    P = np.vstack(P)
    for end, i in zip(close, (0, len(rings) - 1)):
        if end:
            P = np.vstack([P, P[i * n:(i + 1) * n].mean(0)])
            F += [((i * n + (j + 1) % n, i * n + j, len(P) - 1) if i == 0 else (i * n + j, i * n + (j + 1) % n, len(P) - 1)) for j in range(n)]
    return P, np.array(F)


def ring(y, back, front, wide, n=16, mid=None, square=.85):
    """One slice of the boot, from heel to toe."""
    mid = (back + front) / 2 if mid is None else mid
    a = np.arange(n) / n * 2 * math.pi
    c, s = np.cos(a), np.sin(a)
    f = lambda v: np.sign(v) * abs(v) ** square  # noqa: E731
    return np.stack([wide * f(s), np.full(n, y), mid + np.where(c > 0, front - mid, mid - back) * f(c)], 1)


def boot(level=0):
    """A stout traveller's boot: thick sole with a heel, a wide shaft turned down at the top, a strap with a buckle round the ankle, and a pull strap behind. A third larger than life, to be seen from far."""
    n = (16, 10, 7, 5)[level]
    slice_ = lambda *a, **k: ring(*a, n=n, **k)  # noqa: E731
    sole = [slice_(.018, -.112, .268, .070, mid=.06, square=.8), slice_(.022, -.118, .278, .078, mid=.06, square=.8), slice_(.050, -.118, .278, .079, mid=.06, square=.8), slice_(.052, -.106, .262, .068, mid=.06, square=.8)]
    heel = [slice_(0, -.112, .010, .062, square=.7), slice_(.024, -.114, .020, .066, square=.7)]
    skin = [slice_(.046, -.106, .262, .070, mid=.06, square=.8), slice_(.080, -.112, .264, .078, mid=.07, square=.8), slice_(.115, -.112, .248, .079, mid=.06), slice_(.145, -.110, .205, .076, mid=.04), slice_(.172, -.106, .152, .074, mid=.02), slice_(.200, -.104, .116, .073, mid=0),
            slice_(.235, -.106, .104, .077, mid=0), slice_(.30, -.114, .108, .088, mid=0), slice_(.365, -.120, .112, .095, mid=0), slice_(.42, -.124, .116, .099, mid=0)]
    cuff = [slice_(.325, -.136, .128, .110, mid=0), slice_(.332, -.142, .134, .116, mid=0), slice_(.40, -.140, .132, .114, mid=0), slice_(.428, -.130, .122, .105, mid=0), slice_(.415, -.114, .106, .089, mid=0), slice_(.24, -.094, .086, .066, mid=0)]
    belt = [slice_(.186, -.112, .150, .082, mid=.01), slice_(.188, -.117, .156, .087, mid=.01), slice_(.216, -.114, .124, .085, mid=0), slice_(.219, -.109, .118, .080, mid=0)]
    way = [(.360, -.136), (.44, -.146), (.492, -.151), (.505, -.142), (.492, -.133), (.44, -.128), (.395, -.112)]
    w, t = .017, .005
    band = []
    for i, (y, z) in enumerate(way):
        a, b = way[max(i - 1, 0)], way[min(i + 1, len(way) - 1)]
        d = np.array([b[0] - a[0], b[1] - a[1]])
        q = np.array([d[1], -d[0]]) / np.linalg.norm(d) * t                                      # across the band
        band.append([(-w, y + q[0], z + q[1]), (w, y + q[0], z + q[1]), (w, y - q[0], z - q[1]), (-w, y - q[0], z - q[1])])
    clasp = box((.086, .201, .035), (.016, .050, .046), n=(8, 6, 4, 4)[level], m=(5, 3, 3, 3)[level])
    parts = [("sole", *loft(sole, (True, False))), ("sole", *loft(heel, (True, False))), ("leather", *loft(skin)), ("lining", *loft(cuff, (False, True))), ("sole", *loft(belt)), ("sole", *loft(band)), ("brass", *clasp)]
    return parts if level < 2 else [parts[i] for i in ((0, 2, 3, 5) if level == 2 else (0, 2, 3))]       # from far away: sole, shaft, cuff, strap; then without the strap


# where in the picture of the leaves (den.py paints it) each kind has its place: left, top, wide, high, in shares of the picture. Of taro and banana one half is there, from the rib outwards; the other half is the same, turned round.
CELLS = {"taro": (0, 0, .25, .5), "taro_light": (.25, 0, .25, .5), "taro_sick": (.5, 0, .25, .5), "taro_dark": (.75, 0, .25, .5), "banana": (0, .5, .25, .5), "banana_dry": (.25, .5, .25, .5),
         "blade": (.5, .5, .125, .5), "blade_red": (.625, .5, .125, .5), "stem": (.75, .5, .125, .5), "stalk": (.875, .5, .125, .5)}


def cell(kind, u, v):
    """A place in the picture: u across and v along, 0 to 1 within the place of this kind; a little inside its edge, so that nothing of the neighbour shows."""
    x, y, w, h = CELLS[kind]
    return np.stack([x + w * (.02 + .96 * np.asarray(u, float)), y + h * (.01 + .98 * np.asarray(v, float))], -1)


class Growth:
    """Leaves, put together: points, triangles, a colour for each point, and which leaf it belongs to (so that each can sway by itself).
    level: 0 near by, 3 far away: the same leaves in the same places with fewer triangles. cut: the picture cuts the outline of the taro leaf, so its corners stand a little wider."""

    def __init__(self, level=0, cut=False):
        self.P, self.F, self.C, self.I, self.T, self.n, self.many = [], [], [], [], [], 0, 0
        self.level, self.wide = level, (1.08, 1.12, 1.2, 1.2)[level] if cut else 1.0

    def add(self, P, F, C, new=True, T=None):
        P = np.asarray(P, float)
        self.T.append(np.zeros((len(P), 2)) if T is None else np.asarray(T, float).reshape(-1, 2))
        F = np.asarray(F, int).reshape(-1, 3)
        self.P.append(P), self.F.append(np.asarray(F, int) + self.n), self.C.append(np.broadcast_to(np.asarray(C, float), P.shape).copy())
        self.many += new
        self.I.append(np.full(len(P), self.many - 1))
        self.n += len(P)

    def done(self, name):
        P, F, C, I, T = np.vstack(self.P), np.vstack(self.F), np.vstack(self.C), np.concatenate(self.I), np.vstack(self.T)
        used = np.unique(F)                                                                      # a coarse level leaves corners over
        to = np.full(len(P), -1)
        to[used] = np.arange(len(used))
        return [(name, P[used], to[F], C[used], I[used], T[used])]


def turnabout(d):
    """(across, up) of something that grows along d."""
    d = d / np.linalg.norm(d)
    across = np.cross([0, 1.0, 0], d)
    across = across / np.linalg.norm(across) if np.linalg.norm(across) > .05 else np.array([1.0, 0, 0])
    return across, np.cross(d, across)


def stalk(g, pts, wide, colour, new, kind="stem"):
    """A three-sided stem along these places. From afar it has fewer bends, from far away it is gone (`kind` "stalk", the thick one, stays)."""
    if g.level > 1 and kind == "stem":
        g.many += new
        return
    if g.level:
        pts = [pts[0], pts[len(pts) // 2], pts[-1]]
    P, F, T = [], [], [cell(kind, j / 3, i / (len(pts) - 1)) for i in range(len(pts)) for j in range(3)]
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        x, u = turnabout(d)
        r = wide * (1 - .5 * i / (len(pts) - 1))
        P += [p + r * (math.cos(c) * x + math.sin(c) * u) for c in (.5, 2.6, 4.7)]
    for i in range(len(pts) - 1):
        F += [q for j in range(3) for q in ((i * 3 + j, i * 3 + (j + 1) % 3, i * 3 + 3 + (j + 1) % 3), (i * 3 + j, i * 3 + 3 + (j + 1) % 3, i * 3 + 3 + j))]
    g.add(P, F, colour, new, T)


TARO, BANANA, DRY, LOW = np.array([.040, .125, .016]), np.array([.105, .235, .022]), np.array([.200, .125, .045]), np.array([.095, .170, .020])


def taro(g, rng, foot, neck, down, out, long, sick=0.0, dark=1.0, stem=True):
    """A heart as big as a shield on a long stem: the stem comes to it from behind, where the heart is notched, and the tip hangs. down: where the tip points; out: where its face looks."""
    down, out = down / np.linalg.norm(down), out / np.linalg.norm(out)
    side = np.cross(down, out)
    side /= np.linalg.norm(side)
    out = np.cross(side, down)
    mid = (foot + neck) / 2 + np.array([0, .16, 0]) + rng.uniform(-.07, .07, 3)
    tint = np.exp(rng.normal(0, .12, 3) * [1.4, .8, .6]) * rng.uniform(.78, 1.25) * dark
    base = (TARO * (1 - sick) + np.array([.19, .17, .03]) * sick) * tint
    if stem:
        stalk(g, [foot, (foot + mid) / 2 + [0, .04, 0], mid, neck], .020, base * 1.9, True)
    # half an outline from the notch round the lobe to the tip: (across, along, how far it bends back)
    half = [(.045, -.17, -.02), (.21, -.29, -.09), (.41, -.19, -.12), (.49, .06, -.10), (.41, .36, -.08), (.21, .70, -.09), (0, 1.0, -.18)]
    rib = [(0, .02, .02), (0, .36, .045), (0, .70, .01)]
    put = lambda x, y, z: neck + long * (side * x * .92 + down * y + out * (z + rng.normal(0, .010)))  # noqa: E731
    half = [(x * g.wide, .3 + (y - .3) * g.wide, z) for x, y, z in half]
    P = [put(*q) for q in rib] + [put(*q) for q in half] + [put(-x, y, z) for x, y, z in half[:-1]]
    kind = "taro_dark" if dark < 1 else "taro_sick" if sick > .3 else ("taro", "taro_light", "taro")[g.many % 3]
    T = [cell(kind, abs(x) / .64, (y + .46) / 1.66) for x, y, _ in rib + half + half[:-1]]
    r, le, ri, tip = (0, 1, 2), (3, 4, 5, 6, 7, 8), (10, 11, 12, 13, 14, 15), 9
    F = []
    for q, flip in ((le, 0), (ri, 1)):
        t = [(r[0], q[1], q[0]), (r[0], q[2], q[1]), (r[0], q[3], q[2]), (r[0], r[1], q[3]), (r[1], q[4], q[3]), (r[1], r[2], q[4]), (r[2], q[5], q[4]), (r[2], tip, q[5])]
        if g.level:
            t = [[(r[0], q[3], q[1]), (r[0], r[1], q[3]), (r[1], q[5], q[3]), (r[1], tip, q[5])], [(r[0], q[3], q[1]), (r[0], tip, q[3])], [(r[0], tip, q[3])]][g.level - 1]
        F += [x[::-1] if flip else x for x in t]
    C = np.array([base * 2.3] * 3 + [base * rng.uniform(.8, 1.15) for _ in range(13)])
    if sick > .4:
        C[9] = C[8] = C[15] = DRY
    g.add(P, F, C, not stem, T)


def banana(g, rng, foot, turn, steep, long, wide, droop, dry=0.0, broken=None):
    """A long paddle of a leaf, torn by the wind along its ribs into flaps that hang each a little differently. broken: where along it the rib has snapped, 0 to 1, and the rest hangs straight down."""
    n, d0 = 14, np.array([math.sin(turn), 0, math.cos(turn)])
    p, e, rib, ways = np.array(foot, float), steep, [], []
    for i in range(n + 1):
        u = i / n
        d = d0 * math.cos(e) + np.array([0, math.sin(e), 0])
        rib.append(p), ways.append(d)
        p = p + d * long / n
        e -= droop / n * (.25 + 1.5 * u)
        if broken and u < broken <= u + 1 / n:
            e = -1.35
    tint = np.exp(rng.normal(0, .10, 3)) * rng.uniform(.85, 1.2)
    base = (BANANA * (1 - dry) + DRY * dry) * tint
    stalk(g, rib[:4], .034, base * 1.4, True, "stalk")
    P, F, C, T = [], [], [], []
    first = 3
    shape = lambda u: wide * min(1, 3.2 * u + .15) * (1 - max(0, (u - .72) / .28) ** 2 * .82)  # noqa: E731
    for i in range(first, n):
        u0, u1 = (i - first) / (n - first), (i + 1 - first) / (n - first)
        x, up = turnabout(ways[i])
        for q in (1, -1):
            hang = rng.uniform(.10, .24) + .25 * dry
            gap = rng.uniform(.10, .45) if rng.random() < .22 else 0.0                                # a tear between this flap and the next
            a0, a1 = rib[i], rib[i + 1]
            back = ways[i] * .10 * long / n
            m0, m1 = a0 + q * x * shape(u0) * .55 + up * .045 + back, a1 + q * x * shape(u1) * .55 + up * .045 + back * .5
            e0, e1 = a0 + q * x * shape(u0) * (1 - .10 * hang) - up * shape(u0) * hang + back * 2.4, a1 + q * x * shape(u1) * (1 - .10 * hang) - up * shape(u1) * hang + back
            e1 = e1 + (e0 - e1) * gap
            k = len(P)
            P += [a0, a1, m0, m1, e0, e1]
            C += [base * 1.7, base * 1.7, base, base, base * rng.uniform(.75, 1.05), base * rng.uniform(.75, 1.05)]
            T += [cell("banana_dry" if dry > .4 else "banana", u, v) for u, v in ((0, u0), (0, u1), (.55, u0), (.55, u1), (1, u0), (1, u1))]
            t = [(k, k + 1, k + 3), (k, k + 3, k + 2), (k + 2, k + 3, k + 5), (k + 2, k + 5, k + 4)]
            if g.level == 1:
                t = [(k, k + 1, k + 5), (k, k + 5, k + 4)]
            elif g.level > 1:                                                                    # two flaps as one: this one's beginning, the next one's end
                t = [(k, k + 13, k + 17), (k, k + 17, k + 4)] if (i - first) % 2 == 0 and i + 1 < n else [(k, k + 1, k + 4)] if i + 1 == n and (n - first) % 2 else []
            F += t if q > 0 else [y[::-1] for y in t]
    g.add(P, F, C, False, T)


def blade(g, rng, foot, turn, steep, long, wide, droop, colour):
    """A plain small leaf, low down, that fills up. The farther away, the plainer; at last it is left out."""
    p, e, P, C = np.array(foot, float), steep, [], []
    T = [cell("blade_red" if colour[0] > colour[1] else "blade", u, i / 3) for i in range(4) for u in (0, .5, 1)]
    for w, c in ((.30, .6), (1, 1), (.80, 1.1), (.04, 1.2)):
        d = np.array([math.sin(turn) * math.cos(e), math.sin(e), math.cos(turn) * math.cos(e)])
        x, up = turnabout(d)
        P += [p - x * wide * w + up * wide * w * .25, p, p + x * wide * w + up * wide * w * .25]
        C += [colour * c * .9, colour * c * 1.4, colour * c * .9]
        p = p + d * long / 3
        e -= droop / 3
    F = [q for i in range(3) for j in range(2) for q in ((i * 3 + j, i * 3 + j + 1, i * 3 + j + 4), (i * 3 + j, i * 3 + j + 4, i * 3 + j + 3))]
    if g.level:
        F = [(0, 2, 5), (0, 5, 3), (3, 5, 10)] if g.level == 1 else [(3, 5, 10)] if g.level == 2 else []
    g.add(P, F, C, T=T)


HOLE = np.array([0.0, 1.0, -1.42])                                                               # where the tail comes out of the leaves


def thicket(seed=11, half=(1.18, 1.52, 2.22), mid=.26, level=0, cut=False):
    """What grows in Veilwater's jungle, as one clump the fox can lie in: taro, heart by heart like the tiles of a roof, a young banana plant at one end with torn leaves, one of them snapped, one dry; small leaves at the foot. No two heights the same."""
    rng, g = np.random.default_rng(seed), Growth(level, cut)
    for i in range(30):                                                                         # what is behind: big dark leaves, so that nobody sees through
        h = ((i + .5) / 30) ** .9
        a, r = i * 2.399963 + 1.1, math.sqrt(max(1 - h * h, 0))
        n = np.array([math.sin(a) * r, h, math.cos(a) * r])
        neck = n * half * .86 + [0, .22, mid]
        if np.linalg.norm((neck - HOLE) * [1, .55, 1]) > .52:
            taro(g, rng, neck, neck, np.array([n[0], -.9 - .4 * r, n[2] * .8]), n / half + [0, .25, 0], rng.uniform(.95, 1.10), dark=.50, stem=False)
    many = 62
    for i in range(many):                                                                        # evenly over half an egg, from the ground to its top
        h = ((i + .5) / many) ** .92
        a = i * 2.399963 + rng.uniform(-.18, .18)
        r = math.sqrt(max(1 - h * h, 0))
        n = np.array([math.sin(a) * r, h, math.cos(a) * r])
        size = rng.uniform(.92, 1.10)
        neck = n * half * size + [0, .10, mid]
        if np.linalg.norm((neck - HOLE) * [1, .55, 1]) < .40:
            continue
        face = n / half
        face = face / np.linalg.norm(face) + [0, .35, 0] + rng.normal(0, .16, 3)
        down = np.array([n[0], -.75 - .5 * r, n[2] * .8]) + rng.normal(0, .20, 3)
        foot = np.array([neck[0] * .45, -.03, mid + (neck[2] - mid) * .55]) + rng.uniform(-.10, .10, 3) * [1, 0, 1]
        taro(g, rng, foot, neck, down, face, rng.uniform(.74, .98) * (1.08 if h < .35 else 1), sick=rng.choice([0] * 14 + [.2, .35, .8]), stem=h > .55 or i % 4 == 0)
    for a, up, far, down, sick in ((.25, 2.10, 1.15, .9, 0), (5.9, 2.26, 1.05, .8, 0), (5.2, 2.02, 1.05, 1.1, 0), (4.6, 1.84, 1.02, 1.0, 0), (4.1, 1.60, 1.05, 1.2, 0), (1.35, 1.52, 1.22, 1.3, 0), (4.35, 1.36, 1.42, 6.0, .5), (.95, 1.40, 1.50, 6.0, 0)):          # some stand out above the rest on long stems, ahead and to its right: to its left it looks out, and leaps. The last two are broken and hang
        out = np.array([math.sin(a), 0, math.cos(a)])
        top = out * [far, 0, far * 1.35] + [0, up, mid + .15]
        taro(g, rng, np.array([top[0] * .35, .75, mid + (top[2] - mid) * .5]), top, out + [0, -down, 0], out * .75 + [0, 1 if down < 5 else .15, 0], rng.uniform(.62, .84), sick)
    for x, y, z, down, long in ((.33, 1.36, -1.58, .9, .80), (-.35, 1.30, -1.60, .8, .84), (.02, 1.22, -1.96, 1.1, .90), (.30, 1.02, -2.06, 1.2, .78), (-.29, 1.05, -2.04, 1.1, .82)):          # and before the root of the tail, so that it grows out of the green
        taro(g, rng, np.array([x * .8, 0, z + .25]), np.array([x, y, z]), np.array([x * .9, -down, -.55]), np.array([x * .8, .45, -1.0]), long)
    foot = np.array([.42, .0, 1.72])
    stalk(g, [foot + [0, -.05, 0], foot + [.02, .35, .02], foot + [.03, .75, .03]], .085, BANANA * .75, True, "stalk")
    crown = foot + [.03, .62, .03]
    for i, (turn, steep, long, droop, dry, broken) in enumerate(((.2, 74, 2.35, 1.5, 0, None), (1.5, 62, 2.10, 1.7, 0, None), (2.6, 80, 2.05, 1.2, 0, None), (3.9, 66, 2.15, 1.9, 0, None), (5.2, 70, 2.30, 1.7, 0, .52), (.9, 40, 1.75, 1.9, .85, None), (4.6, 86, 1.5, .5, 0, None))):
        banana(g, rng, crown, turn, math.radians(steep), long, rng.uniform(.21, .27), droop, dry, broken)
    for i in range(40):
        a = i / 40 * 2 * math.pi + rng.uniform(-.06, .06)
        far = rng.uniform(.80, 1.0)
        blade(g, rng, (math.sin(a) * half[0] * far, -.02, mid + math.cos(a) * half[2] * far), a + rng.uniform(-.5, .5), math.radians(rng.uniform(58, 86)), rng.uniform(.60, 1.15), rng.uniform(.10, .17), rng.uniform(.7, 1.9), LOW * np.exp(rng.normal(0, .18, 3)) * (np.array([2.0, .75, .6]) if rng.random() < .10 else 1))
    return g.done("leaf")


def loose_leaves(seed=2, many=26):
    """What flies as it comes out: small leaves and torn pieces, each round its own middle -> a list like `thicket`'s."""
    rng, g = np.random.default_rng(seed), Growth()
    for i in range(many):
        blade(g, rng, (0, 0, -.12), 0, .25, rng.uniform(.18, .34), rng.uniform(.05, .10), .7, (TARO, BANANA, LOW)[i % 3] * rng.uniform(.8, 1.5))
    return g.done("leaf")


SKIRT = .13                                                                                      # metres: how thick the drift's skirt is at the foot of the drift


def drift(seed=5, half=(1.80, 2.62), high=1.40, hole=(0.0, -1.25), level=0):
    """A long drift of blown snow, dug into from behind. The tail comes out of a hole near its end, with a torn wall of dug-up snow round it, so that nobody sees where it begins; what was dug out lies in a heap below. The net goes round the hole, not round the drift: close where the snow is torn, wide where it lies smooth."""
    rng, n = np.random.default_rng(seed), (58, 36, 22, 14)[level]
    waves = [(rng.uniform(.03, .08) / (k / 3) ** .7, k, rng.uniform(0, 6.28)) for k in (2, 3, 5)]
    torn = [(rng.uniform(.6, 1), k, rng.uniform(0, 6.28)) for k in (3, 5, 8)]
    swell = [(size, *(6.28 / size * np.array([math.sin(q), math.cos(q)])), rng.uniform(0, 6.28)) for size, q in ((1.9, .3), (1.3, 1.5), (.9, 2.4), (.62, .9))]
    clods = [(size, *(6.28 / size * np.array([math.sin(q), math.cos(q)])), rng.uniform(0, 6.28)) for size, q in ((.36, .2), (.31, 1.3), (.25, 2.2), (.21, .8))]
    sums = lambda W, x, z: sum(size * np.sin(a * x + b * z + q) for size, a, b, q in W)  # noqa: E731

    def out_at(x, z):                                                                            # 1 at the drift's edge, and at the edge of the heap below the hole
        a = np.arctan2(x / half[0], z / half[1])
        r, back = np.hypot(x / half[0], z / half[1]) / (1 + sum(w * np.sin(k * a + q) for w, k, q in waves)), math.pi - np.abs(a)
        return a, r, r / (1 + .22 * np.exp(-(back / .42) ** 2))

    def height(x, z):
        a, r, _ = out_at(x, z)
        u = np.clip((1 - r) / (.58 - .12 * np.sin(a) - .22 * np.clip(-np.cos(a), 0, 1) ** 3), 0, 1)
        y = high * (3 * u ** 2 - 2 * u ** 3) ** .85 * (1 - .27 * np.interp(z, [-1.05, -.65, -.1, .3, .75, 1.0], [0, .72, .55, .55, .9, 1]))          # lower where its head comes out, so that one sees what it has in its mouth
        y = y + .030 * sums(swell, x, z) * np.clip(u * 3, 0, 1)
        y = y + .17 * np.exp(-((x - .05) / .34) ** 2 - ((z - .55) / .42) ** 2)                      # over its withers
        y = y + .42 * np.exp(-((x + .17) / .96) ** 2 - ((z - 1.78) / .50) ** 2)                              # over its head: the ears stay under the snow
        way = np.arctan2(x - hole[0], z - hole[1])
        d = np.hypot((x - hole[0]) / .40, (z - hole[1]) / .36)
        rim = 1 + .30 * sum(w * np.sin(k * way + q) for w, k, q in torn) / len(torn) * 1.6
        near = np.exp(-((d - 1.55) / .75) ** 2)
        y = y * (1 - .42 * np.exp(-d ** 2.4)) + (.13 - .16 * np.clip(np.cos(way), 0, 1) + .20 * np.clip(-np.cos(way), 0, 1)) * rim * np.exp(-((d - 1.45) / .42) ** 2) * np.clip(u * 1.6, 0, 1)
        heap = .30 * np.exp(-((x - .12) / .62) ** 2 - ((z + 2.50) / .36) ** 2) + .16 * np.exp(-((x + .62) / .40) ** 2 - ((z + 2.42) / .30) ** 2)
        y = y + heap + .20 * sums(clods, x, z) * (near + 1.6 * heap)
        return y
    a = np.arange(n) / n * 2 * math.pi
    ways, lo, hi = np.stack([np.sin(a), np.cos(a)]), np.zeros(n), np.full(n, 6.0)
    for _ in range(30):                                                                          # how far from the hole to the drift's edge
        mid = (lo + hi) / 2
        inside = out_at(hole[0] + ways[0] * mid, hole[1] + ways[1] * mid)[2] < 1
        lo, hi = np.where(inside, mid, lo), np.where(inside, hi, mid)
    close = np.array([.03, .15, .26, .36, .45, .54, .63, .73, .84, .97])
    rings = []
    many = (12, 8, 5, 3)[level]
    for k in range(many - 1, -1, -1):
        rings.append(close[-1] + (lo - close[-1]) * (k + 1) / many * (1 + rng.normal(0, .012, n) * (k < many - 1) * (level == 0)))
    close, rng = close[[slice(None), slice(None, None, 2), slice(None, None, 3), slice(None, None, 5)][level]], np.random.default_rng(seed + 100)
    rows = []
    for r in rings + [np.full(n, c) for c in close[::-1]]:                                       # towards its edge it runs out flat
        x, z = hole[0] + ways[0] * r, hole[1] + ways[1] * r
        rows.append(np.stack([x, np.maximum(height(x, z), 0) + SKIRT * np.exp(-((lo - r) / .32) ** 2), z], 1))
    uneven = 1 + .16 * np.sin(3 * a + 1) + .10 * np.sin(5 * a + 2)
    for e in ((.14, .32, .50, .62), (.20, .45, .62), (.30, .62), (.62,))[level]:                  # a thin skirt further out; its last row lies under the ground, so that it grows out of the snow on uneven land too
        r = lo + e * uneven
        rows.insert(0, np.stack([hole[0] + ways[0] * r, np.full(n, SKIRT * (1 - e / .60) ** 2 if e < .60 else -.12), hole[1] + ways[1] * r], 1))
    rings = rows
    P, F = loft(rings, (False, True))
    skin, out = P.copy(), [("snow", P, F[:, ::-1])]
    g = (1 + math.sqrt(5)) / 2
    ball = np.array([(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)]) / math.hypot(1, g)
    side = np.array([(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)])
    P, F = [], []
    for i in range(58):                                                                          # lumps: round the hole, on the heap below it, a few rolled away
        a, far = rng.uniform(0, 6.28), rng.uniform(1.1, 2.2)
        x, z, r = hole[0] + math.sin(a) * .42 * far, hole[1] + math.cos(a) * .40 * far, .016 + .075 * rng.random() ** 3.2
        if i >= 26:
            x, z, r = rng.normal(0, .55), -2.50 + rng.normal(0, .26) - (i >= 50) * rng.uniform(.1, .5), .02 + .10 * rng.random() ** 2.6
        lump = rng.uniform(.72, 1.22, (12, 1)) * r * rng.uniform(.8, 1.2, 3) * [1, .8, 1]
        if r < (0, .045, .080, 1)[level]:                                                        # from afar only the big ones
            continue
        near = np.argsort(np.hypot(skin[:, 0] - x, skin[:, 2] - z))[:3]
        y = skin[near, 1].mean() if np.hypot(*(skin[near[0]] - [x, 0, z])[[0, 2]]) < .3 else 0.0
        P.append(ball * lump + [x, max(y, 0) + r * .25, z]), F.append(side + 12 * len(F))
    return out + ([("snow", np.vstack(P), np.vstack(F))] if P else [])


def rod(a, b, ra, rb, n=14, m=5):
    """A round piece of wood between two places, its ends round too."""
    a, b = np.array(a, float), np.array(b, float)
    d = (b - a) / max(np.linalg.norm(b - a), 1e-6)
    s = np.cross(d, [0, 0, 1.0] if abs(d[2]) < .9 else [1.0, 0, 0])
    s /= np.linalg.norm(s)
    u = np.cross(d, s)
    c = np.arange(n) / n * 2 * math.pi
    q = [(a - d * ra * math.cos(x), ra * max(math.sin(x), .02)) for x in np.linspace(0, math.pi / 2, m)] + [(b + d * rb * math.sin(x), rb * max(math.cos(x), .02)) for x in np.linspace(0, math.pi / 2, m)]
    return loft([p + r * (np.outer(np.cos(c), u) + np.outer(np.sin(c), s)) for p, r in q])


def box(mid, size, soft=.75, n=16, m=9):
    """A stuffed bag."""
    rings = []
    for x in np.linspace(-math.pi / 2, math.pi / 2, m):
        y, r = math.copysign(abs(math.sin(x)) ** soft, math.sin(x)), max(math.cos(x) ** (soft * .6), .02)
        c = np.arange(n) / n * 2 * math.pi
        f = lambda v: np.sign(v) * abs(v) ** soft  # noqa: E731
        rings.append(np.stack([mid[0] + size[0] / 2 * r * f(np.sin(c)), np.full(n, mid[1] + size[1] / 2 * y), mid[2] + size[2] / 2 * r * f(np.cos(c))], 1))
    return loft(rings)


def doll(pulls=False):
    """The player, 1.80 m, as a wooden doll with a pack; looks along +z. Only for the pictures. pulls: its right hand is out in front of it."""
    q = []
    if pulls:
        q = [rod((-.20, 1.44, 0), (-.20, 1.30, .25), .056, .044), rod((-.20, 1.30, .25), (-.10, 1.36, .49), .042, .034), rod((-.08, 1.37, .54), (-.05, 1.37, .58), .044, .040)]
    for s in (1, -1):
        q += [rod((s * .10, .92, 0), (s * .11, .50, .02), .085, .062), rod((s * .11, .50, .02), (s * .12, .10, -.02), .060, .042), rod((s * .12, .05, -.03), (s * .14, .045, .15), .048, .040),
              *([] if pulls and s < 0 else [rod((s * .20, 1.44, 0), (s * .28, 1.17, -.02), .056, .044), rod((s * .28, 1.17, -.02), (s * .27, .93, .08), .042, .034), rod((s * .27, .88, .10), (s * .265, .82, .12), .038, .034)])]
    q += [rod((-.05, .98, 0), (.05, .98, 0), .13, .13), rod((0, 1.05, 0), (0, 1.34, .01), .125, .155), rod((-.12, 1.42, 0), (.12, 1.42, 0), .085, .085), rod((0, 1.50, 0), (0, 1.58, .02), .052, .050), rod((0, 1.66, .015), (0, 1.71, .02), .092, .098)]
    P, F, n = [], [], 0
    for p, f in q:
        P.append(p), F.append(f + n)
        n += len(p)
    pack = [box((0, 1.24, -.27), (.36, .46, .22)), box((0, 1.44, -.26), (.38, .15, .25)), box((0, 1.14, -.39), (.24, .20, .08))]
    out = [("wood", np.vstack(P), np.vstack(F))]
    return out + [("pack", p, f) for p, f in pack]
