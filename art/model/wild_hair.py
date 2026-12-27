"""The hair of a wild horse: a mane that starts at the crest and falls as it likes, a long forelock, a full tail and tufts at the fetlocks. Cards, strips and texture are hair.py's."""
import math

import bpy
import numpy as np

import forge as f
import hair
import tack
from forge import R, curve, lerp, ss

X = np.array([1.0, 0, 0]); Z = np.array([0, 0, 1.0])
BASE = [f'mane_base_0{k}' for k in range(1, 6)]; TOP = [f'mane_top_0{k}' for k in range(1, 6)]; BASE_Y = np.array([-1.567, -1.359, -1.201, -1.026, -.809])          # where the joints stand
#             share of locks and how long, by how the mane lies; -1 is the horse's right
LIES = {'right': {-1: 1.0, 1: .42}, 'left': {-1: .42, 1: 1.0}, 'both': {-1: .72, 1: .72}}


def wave(rng, n, size):
    """Smooth noise over n places, features of about `size` of them, -1 to 1: neighbouring locks go the same way and lie in strands."""
    m = int(n / size) + 4; v = rng.uniform(-1, 1, m); return lambda x: np.interp(np.asarray(x, float) / size, np.arange(m), v)


def crest(T, i):
    """Point, up, along and the height of the skin at place i of the neck: 0 the withers, 60 the poll."""
    ax, tan, up = tack.neck_axis(T); L = len(ax); g = lambda A: np.array([np.interp(i, np.arange(L), A[:, c]) for c in range(3)]); C = g(ax) + tan[-1] * max(0, i - L + 1) * np.linalg.norm(ax[-1] - ax[-2]); return C, g(up), g(tan)


def weights(K, P, s, i):
    """The roots go with the skin under them, the lengths more and more with the tips' own joints, which lag behind the neck (art/anim/follow.py). At the withers (`i` small) all of it stays with the skin: there the neck turns away under the hair when the head goes down."""
    skin = K.near(P, 10, ('neck_', 'spine_006', 'head', 'skull')); tip = hair.along(TOP, P[:1, 1].repeat(len(P)), BASE_Y, K, .085); k = (.82 * ss(.12, .75, s) * ss(6, 26, i))[:, None]; return skin * (1 - k) + tip * k


def mane(H, T, K, lies='right', long=1.0):
    rng = H.rng; seg = R(9, 3); k = f.LOD[0]; q = min(1, .30 + .75 * k); strands = wave(rng, 80, 4.5); reach = wave(rng, 80, 7)

    def lock(i, deg, side, length, wid, strip, lift, back, up=.55, bulge=.14):
        C, U, t = crest(T, i); a = math.radians(deg); d = U * math.cos(a) + X * math.sin(a); r = T.far(C, d, .7)
        if not np.isfinite(r):
            return
        p = C + d * (r - .004); go = U * up + X * side * (1.1 - up * .5) - t * back; s = np.linspace(0, 1, seg + 1) ** lerp(1.45, 1, min(1, (seg - 3) / 6)); fine = np.linspace(0, 1, 10)
        # always laid in nine short steps: with three long ones the first left the crest a hand's breadth before it began to fall, and the mane of the far levels stood off to the other side
        P, N = H.drape(T, p, go, length, 9, lambda u: -.004 + .012 * ss(0, .12, u) + lift * ss(.05, .45, u), g=.40, wind=(0, .10 + .35 * back, 0)); P, N = (np.stack([np.interp(s, fine, A[:, c]) for c in range(3)], 1) for A in (P, N))
        out = X * side * .8 + U * .35; N = N * ss(-.1, .35, s)[:, None] + out * (1 - ss(-.1, .35, s))[:, None]
        H.card(P, N, wid * (.70 + .45 * np.sin(math.pi * np.clip(s * .9, 0, 1))) * (1 - .50 * s ** 2.5), strip, weights(K, P, s, i), bulge=bulge)

    grown = lambda i: (.46 + .54 * ss(0, 20, i)) * (1 - .20 * ss(54, 66, i))                                                # shorter towards the withers and behind the ears
    for side, share in LIES[lies].items():
        for li, (deg, length, count, lift) in enumerate(((8, .54, 46, .008), (3, .66, 48, .020), (-3, .58, 42, .034))[:3 if k > .4 else 2]):
            n = max(5, int(count * share * q))
            for j in range(n):
                i = lerp(1, 66, (j + rng.uniform(.1, .9)) / n); ln = length * long * (.74 + .26 * share) * grown(i) * (1 + .22 * reach(i + 11 * li)) * rng.uniform(.84, 1.12)
                lock(i, side * (deg + rng.uniform(-3, 3)), side, ln, .078 * max(1, min(2.4, (count * share) / n)) * rng.uniform(.8, 1.25), 'ABAC'[rng.integers(4)] if li < 2 else 'CCDB'[rng.integers(4)], lift + rng.uniform(0, .008), .10 + .42 * strands(i + 3 * li) + rng.uniform(-.10, .10))
    # short hair along the crest that stands before it falls: the outline is soft, and no parting shows skin
    n = max(8, int(70 * q))
    for j in range(n):
        i = lerp(0, 67, (j + rng.uniform(0, 1)) / n); s = -1 if j % 2 else 1; lock(i, rng.uniform(-5, 5), s, rng.uniform(.10, .19) * (.6 + .4 * grown(i)), .070 * max(1, min(2.2, 70 / n)), 'DCF'[rng.integers(3)], .012 + rng.uniform(0, .008), rng.uniform(-.3, .5), up=1.0, bulge=.05)


def forelock(H, T, K, long=1.0):
    rng = H.rng; seg = R(9, 3); q = min(1, .35 + .7 * f.LOD[0]); n = max(5, int(30 * q)); hx, hn = tack.HX, tack.HN; t = np.linspace(0, 1, seg + 1); lean = rng.uniform(-9, 9)
    for j in range(n):
        x = (j + .5) / n * 2 - 1 + rng.uniform(-.08, .08); ln = rng.uniform(.34, .54) * long * (1 - .30 * abs(x)); l = -.075 + ln * t; P, N = [], []; layer = j % 3; bend = rng.uniform(-6, 6)
        for a, u in zip(l, t):
            th = x * lerp(20, 30, ss(0, .7, u)) + (lean + bend) * u; o = tack.POLL + hx * a; d = X * math.sin(math.radians(th)) + hn * math.cos(math.radians(th)); r = T.far(o, d, .5)
            P.append(o + d * ((r if np.isfinite(r) else .08) - .004 + (.012 + .009 * layer) * ss(0, .25, u) + .010 * math.sin(math.pi * min(1, u * 1.6)))); N.append(d)
        P = f.blur(np.array(P)[:, None], 1)[:, 0]; N = np.array(N); kk = (.55 * ss(.25, .95, t))[:, None]
        H.card(P, N, .058 * (1 - .35 * t ** 2) * max(1, min(2.2, 30 / n)) * rng.uniform(.8, 1.2), 'ACDB'[rng.integers(4)], K.one(P, skull=1) * (1 - kk) + K.one(P, mane_top_06=1) * kk, bulge=.08)


#           fuller and longer than under the harness, and the top hair grows out of the dock itself
def tail(H, T, K):
    hair.tail(H, T, K, full=1.16, bare=.045, reach=1.12); rng = H.rng; seg = R(6, 3); n = max(5, int(26 * min(1, .3 + .75 * f.LOD[0])))
    for j in range(n):                                                # short hair out of the croup and the dock's sides, over where the long hair begins
        u = (j + rng.uniform(.1, .9)) / n; a = rng.uniform(-1.15, 1.15); y = lerp(.755, .90, u); o = np.array([0, y, lerp(1.99, 1.95, u)]); d = X * math.sin(a) * .8 + Z * math.cos(a); r = T.full.far(o, d, .3)
        if not np.isfinite(r) or r > .16:
            continue
        P, N = H.drape(T.full, o + d * (r - .006), np.array([math.sin(a) * .25, 1, -.12 - .5 * u]), rng.uniform(.16, .28), seg, lambda q: -.006 + .016 * ss(0, .5, q), g=.10 + .12 * u); s = np.linspace(0, 1, seg + 1); at = np.linspace(.03 + .10 * u, .10 + .22 * u, seg + 1); k = ss(0, .7, s)[:, None]
        H.card(P, N, .050 * (.45 + .75 * ss(0, .5, s)) * (1 - .4 * s ** 2) * max(1, min(2, 26 / n)), 'DCF'[rng.integers(3)], K.near(P[:1], 8).repeat(seg + 1, 0) * (1 - k) + hair.tail_weights(K, at) * k, bulge=.06)


def tufts(H, T, K, side, legs):
    """What a light horse has at the fetlocks: a tuft at the back, nothing in front. `legs`: 'f' or 'r', each a material of its own, for a white sock has a white tuft."""
    rng = H.rng; k = f.LOD[0]; seg = R(4, 2)
    for L in (hair.LEGS[legs],):
        A = np.array(L['axis'], float) * [side, 1, 1]
        for row, (h, count, length) in enumerate(((.30, 4, .070), (.62, 6, .085), (.88, 7, .085))):
            n = max(3, int(count * min(1, .3 + k)))
            for j in range(n):
                a = lerp(-1.0, 1.0, (j + rng.uniform(.1, .9)) / n); b = math.cos(a); z = lerp(L['back'], .185, h); C = np.array([np.interp(-z, -A[:, 2], A[:, 0]), np.interp(-z, -A[:, 2], A[:, 1]), z]); d = np.array([math.sin(a), math.cos(a), 0]); r = T.first(C, d, .3); r = .035 if not np.isfinite(r) else r
                P, N = H.drape(T, C + d * (r - .006), d * .16 - Z, length * (.55 + .45 * b) * rng.uniform(.8, 1.2), seg, lambda u: -.005 + .008 * ss(0, .5, u) + .006 * u, g=.30, wind=tuple(d * .10)); P[:, 2] = np.maximum(P[:, 2], .03); s = np.linspace(0, 1, seg + 1)
                H.card(P, N * .75 + d * .4, .040 * max(1, min(2, count / n)) * (.9 - .35 * s) * rng.uniform(.85, 1.15), 'EFE'[rng.integers(3)], K.near(P[:1], 6).repeat(seg + 1, 0) * (1 - .6 * s)[:, None] + K.near(P, 6) * (.6 * s)[:, None], bulge=.10)


def build(T, K, lies='right', seed=5, long=1.0, reins=False):
    """`reins`: they lie over the mane. The hair as objects: mane and tail, and near enough to be seen the tufts of fore and hind legs."""
    H = hair.Hair(K); H.rng = np.random.default_rng(seed); mane(H, T, K, lies, long); hair.under_reins(H, T, K) if reins else None; forelock(H, T, K, long); tail(H, T, K); out = [H.build()]
    for legs, name in (('f', 'WH_TuftF'), ('r', 'WH_TuftR')) if f.LOD[0] > .4 else ():
        H = hair.Hair(K); H.rng = np.random.default_rng(seed + ord(legs)); tufts(H, T, K, 1, legs); tufts(H, T, K, -1, legs); o = H.build(name); o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name)); out.append(o)
    return out
