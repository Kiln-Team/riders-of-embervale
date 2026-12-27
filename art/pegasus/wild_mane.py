# SPDX-License-Identifier: MIT
"""Mane, forelock, tail and the tufts at the feet of a wild pegasus: longer and fuller than a wild horse's, and running out down the middle of the back between its wings, not over their roots.
blender -b warhorse_base.blend --python wild_mane.py -- <level 0..3> <out.glb> - <models/warhorse.glb>   (the arguments of ../model/wild.py, whose horse, cards and strips these are). wild.py here takes the hair out of <out.glb>."""
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
import bpy
import numpy as np

import forge as f
import hair
import wild
import wild_hair
from forge import R, lerp, ss

X = wild_hair.X
SIDES = {-1: 1.0, 1: .62}                                         # most of it falls to the right, as on the horse, enough to the left to be seen from there
LONG, FORELOCK = 1.42, 1.30
WING = (1.10, 1.30)                                                # metres ahead of the middle: behind it the locks run along the spine, over the wings' roots, before it they hang down the neck


def mane(H, T, K):
    rng = H.rng; seg = R(10, 3); k = f.LOD[0]; q = min(1, .30 + .75 * k); strands = wild_hair.wave(rng, 80, 4.5); reach = wild_hair.wave(rng, 80, 7); curl = wild_hair.wave(rng, 80, 3)

    def lock(i, deg, side, length, wid, strip, lift, back, up=.55, bulge=.14):
        C, U, t = wild_hair.crest(T, i); a = math.radians(deg); d = U * math.cos(a) + X * math.sin(a); r = T.far(C, d, .7)
        if not np.isfinite(r):
            return
        low = 1 - ss(*WING, -C[1]); back = back * ss(WING[0], 1.75, -C[1]); p = C + d * (r - .004); go = U * lerp(up, .16, low) + X * side * (1.1 - up * .5) * lerp(1, rng.uniform(.02, .30), low) - t * lerp(back, 1.25, low); length = length * lerp(1, rng.uniform(.30, .86), low); s = np.linspace(0, 1, seg + 1) ** lerp(1.45, 1, min(1, (seg - 3) / 6)); fine = np.linspace(0, 1, 11)
        P, N = H.drape(T, p, go, length, 10, lambda u: -.004 + .012 * ss(0, .12, u) + lift * ss(.05, .45, u), g=lerp(.38, .10, low), wind=(0, .10 * ss(WING[0], 1.75, -C[1]) + .30 * back + 2.6 * low, 0)); u = fine[:, None]; P = P + (np.cross(N, t) * 0 + t * (.020 * curl(i) * np.sin(2.2 * math.pi * u)) * ss(.2, .7, u)) * (1 - low)      # long locks swing a little from side to side
        P, N = (np.stack([np.interp(s, fine, A[:, c]) for c in range(3)], 1) for A in (P, N)); out = X * side * .8 + U * .35; N = N * ss(-.1, .35, s)[:, None] + out * (1 - ss(-.1, .35, s))[:, None]
        H.card(P, N, wid * (.70 + .45 * np.sin(math.pi * np.clip(s * .9, 0, 1))) * (1 - .60 * s ** 2.2), strip, wild_hair.weights(K, P, s, i), bulge=bulge)

    grown = lambda i: (.40 + .60 * ss(3, 24, i)) * (1 - .18 * ss(56, 66, i))
    for side, share in SIDES.items():
        for li, (deg, length, count, lift) in enumerate(((8, .54, 60, .008), (3, .68, 64, .020), (-3, .60, 56, .034))[:3 if k > .4 else 2]):
            n = max(5, int(count * share * q))
            for j in range(n):
                i = lerp(1, 66, (j + rng.uniform(.1, .9)) / n); ln = length * LONG * (.74 + .26 * share) * grown(i) * (1 + .26 * reach(i + 11 * li)) * rng.uniform(.80, 1.14)
                lock(i, side * (deg + rng.uniform(-3, 3)), side, ln, .066 * max(1, min(2.4, (count * share) / n)) * rng.uniform(.75, 1.25), 'ABAC'[rng.integers(4)] if li < 2 else 'CCDB'[rng.integers(4)], lift + rng.uniform(0, .008), .14 + .45 * strands(i + 3 * li) + rng.uniform(-.10, .10))
    n = max(8, int(76 * q))                                        # short hair along the crest that stands before it falls
    for j in range(n):
        i = lerp(0, 67, (j + rng.uniform(0, 1)) / n); s = -1 if j % 2 else 1; lock(i, rng.uniform(-5, 5), s, rng.uniform(.12, .24) * (.6 + .4 * grown(i)), .070 * max(1, min(2.2, 76 / n)), 'DCF'[rng.integers(3)], .012 + rng.uniform(0, .010), rng.uniform(-.1, .6), up=1.0, bulge=.05)


def tufts(H, T, K, side, legs):
    """Long hair at the back of the fetlocks, down over the heels. The roots start well under the skin and a row lies over the next, or each lock shows as a patch with a straight upper edge on a white leg; for the same reason each begins narrow."""
    rng = H.rng; k = f.LOD[0]; seg = R(5, 2); L = hair.LEGS[legs]; A = np.array(L['axis'], float) * [side, 1, 1]
    for h, count, length, wide, deep in ((.10, 5, .125, .40, .016), (.28, 8, .125, .62, .014), (.45, 11, .125, .90, .012), (.61, 13, .125, 1.15, .010), (.76, 14, .120, 1.3, .010), (.90, 14, .105, 1.3, .010)):
        n = max(3, int(count * min(1, .3 + k)))
        for j in range(n):
            a = lerp(-wide, wide, (j + rng.uniform(.1, .9)) / n); b = math.cos(a); z = lerp(L['back'], .185, h) + rng.uniform(-.012, .012); C = np.array([np.interp(-z, -A[:, 2], A[:, 0]), np.interp(-z, -A[:, 2], A[:, 1]), z]); d = np.array([math.sin(a), math.cos(a), 0]); r = T.first(C, d, .3); r = .035 if not np.isfinite(r) else r
            P, N = H.drape(T, C + d * (r - deep), d * .10 - hair.Z if hasattr(hair, 'Z') else d * .10 - np.array([0, 0, 1.]), length * (.55 + .45 * b) * rng.uniform(.75, 1.25), seg, lambda u: -deep + (deep + .003) * ss(.05, .55, u) + .012 * h * u, g=.30, wind=tuple(d * .14)); P[:, 2] = np.maximum(P[:, 2], .03); s = np.linspace(0, 1, seg + 1)
            H.card(P, N * .75 + d * .4, .030 * max(1, min(2, count / n)) * (1. - .55 * s) * (.22 + .78 * ss(0., .42, s)) * rng.uniform(.8, 1.2), 'EFE'[rng.integers(3)], K.near(P[:1], 6).repeat(seg + 1, 0) * (1 - .6 * s)[:, None] + K.near(P, 6) * (.6 * s)[:, None], bulge=.10)


def build(T, K, lies='right', seed=5, long=1.0, reins=False):
    H = hair.Hair(K); H.rng = np.random.default_rng(23); mane(H, T, K); wild_hair.forelock(H, T, K, FORELOCK); own = hair.tail; hair.tail = lambda *a, **k: own(*a, **{**k, 'full': 1.34, 'reach': 1.26}); wild_hair.tail(H, T, K); hair.tail = own; out = [H.build()]
    for legs, name in (('f', 'WH_TuftF'), ('r', 'WH_TuftR')) if f.LOD[0] > .4 else ():
        H = hair.Hair(K); H.rng = np.random.default_rng(seed + ord(legs)); tufts(H, T, K, 1, legs); tufts(H, T, K, -1, legs); o = H.build(name); o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name)); out.append(o)
    return out


wild.wild_hair.build = build
if __name__ == '__main__':
    wild.main()
