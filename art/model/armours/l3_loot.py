"""What it has stolen, and how it stays quiet: the chain of office, a bandolier, the bunch at the left hip with the dark lantern, the sack behind the saddle, bracelets on the tail, linen round the hooves; and the smoke its hem turns into."""
import math

import numpy as np

import forge as f
import tack
from armours.l3_cloak import dag, right, soft
from armours.l3_head import knife
from armours.l3_lib import *

FX = np.array([-1., 1, 1])


def fix(anchor, skin=skin_mantle):
    """All of a small thing goes with the one point it hangs on: it doesn't bend."""
    a = np.asarray(anchor, float)
    return (lambda K, V: np.repeat(skin(K, a[None]), len(V), 0)) if a[0] >= 0 else right(lambda K, V: np.repeat(skin(K, (a * FX)[None]), len(V), 0))


def swings(joint, k, z=None, deep=.07, skin=skin_mantle):
    """Like fix, but a share k of the thing swings with one of the hanging joints; with z it begins to swing below that height, so its knot stays on the cord."""
    def make(anchor):
        still = fix(anchor, skin)
        return lambda K, V: (lambda q: still(K, V) * (1 - q) + K.one(V, **{joint: 1.}) * q)(np.full((len(V), 1), float(k)) if z is None else k * ss(z, z - deep, V[:, 2])[:, None])
    return make


def over(M, s, h, d=0.):
    """Across the breast, s < 0 on the horse's right: place and way out."""
    q = np.abs(s); m = np.stack([np.where(np.asarray(s) < 0, -1., 1.), np.ones(np.shape(s)), np.ones(np.shape(s))], -1); return M.at(q, h, d) * m, M.out(q, h) * m


def frame(n):
    """Beside and outwards for something that hangs straight down."""
    n = unit(np.asarray(n, float) * [1, 1, 0]); return np.cross(n, Z), n


# ------------------------------------------------------------------------------------------------ the breast
def office(M):
    """The king's chain of office, broad links and roses, and his seal in red wax and gold."""
    p = Bits('office', 'AR_Fine', loose=True); n = 11 if MID() else many(31, 11, (1, .68, .4, .4)); s = np.linspace(-.67, .67, n); h = lambda s: .17 - .74 * (np.abs(s) / .50) ** 1.5; C, N = over(M, s, h(s), .034); T_ = unit(np.gradient(C, axis=0)); share = lambda x: ss(.46, .06, abs(x))
    if MID():          # one gold band and a red coin
        p.w = lambda K, V: np.concatenate([swings('hang_breast', share(v[0]))(v)(K, v[None]) for v in V]); p.sweep(C, [(-.017, .004), (.017, .004)], 'gold_band', up=N); c = over(M, np.array([.0]), np.array([.17]), .040)[0][0]; p.w = on(hang_breast=1.); p.lathe(c - Z * .100, -Y, [(.068, 0), (0, .010)], seg=8, island='seal', kind='gold', uvscale=.088); return
    for k in range(n):          # every link is a solid of its own, as in a real chain
        p = Bits(f'office_{k}', 'AR_Fine', loose=True); p.w = swings('hang_breast', share(s[k]))(C[k]); side_ = np.cross(N[k], T_[k])          # the middle of the chain swings with the seal, its ends lie still
        if k % 2:
            p.lathe(C[k], N[k], [(.030, -.004), (.031, .004), (.024, .008), (.017, .006), (.013, .013), (0, .016)], seg=12, island='rose', kind='gold')
        else:
            for o in (-.012, .012):
                a = np.linspace(0, 2 * math.pi, max(5, R(12, 5)), endpoint=False); p.tube(C[k] + side_ * o + T_[k] * (np.cos(a) * .026)[:, None] + side_ * (np.sin(a) * .010)[:, None], .0048, sides=5, island='gold_rod', closed=True)
    c, n0 = over(M, np.array([.0]), np.array([.17]), .040); c, n0 = c[0], unit(n0[0] * [0, 1, .15]); d = c - Z * .100; p = Bits('office_seal', 'AR_Fine', on(hang_breast=1.), loose=True); torus(p, c - Z * .030, X, .020, .005, 'gold_rod', seg=12); print('SEAL', np.round(c, 3).tolist(), np.round(n0, 2).tolist())
    p.lathe(d, n0, [(.066, -.010), (.068, .004), (.061, .012), (.052, .007), (.050, .009), (0, .011)], seg=24, island='seal', kind='gold')
    for k in range(many(12, 6)):
        g = 2 * math.pi * k / many(12, 6); e = X * math.cos(g) + np.cross(n0, X) * math.sin(g); p.lathe(d + e * .068, e, [(.009, -.004), (.007, .006), (0, .012)], seg=6, island='gold_ball', kind='gold')
    q = soft('ribbon', 'AR_Soft', on(hang_breast=1.), loose=True)
    for x, L in ((-.028, .19), (.026, .235)):
        t = np.linspace(0, 1, R(8, 3) + 1)[:, None]; m = d - Z * (.055 + L * t) + X * (x * (1 + 1.1 * t)) + n0 * (.004 + .018 * np.sin(5 * t + x * 40)); v = np.linspace(-1, 1, 4); w = .019; P = m[:, None] + X * (v[None, :, None] * w); sheet(q, P, 'ribbon', n0, kind='ribbon'); sheet(q, P - n0 * .003, 'ribbon', -n0, kind='ribbon')


def bandolier(M):
    """Over the breast from the left of the neck to the right elbow: six small knives in it."""
    t = np.linspace(0, 1, 90); s = .74 - 1.69 * t; h = f.blur(np.interp(-s, [-.74, -.44, 0, .42, .95], [-.60, -.46, -.10, .27, .44])[:, None], 8)[:, 0]; C, N = over(M, s, h, .016 - .060 * ss(.06, 0, t) - .060 * ss(.95, 1, t)); w = lambda K, V: K.near(V, 24, ('neck_', 'spine_006', 'chest', 'breast_', 'shoulder_', 'upper_arm_')); p = Piece('bandolier', 'AR_Main', w); p.hard = False; p.loose = True; p.strap(f.resample(C, seg_(64, 12, 6)), N[np.linspace(0, 89, seg_(64, 12, 6)).astype(int)], .062, .009, 'bandolier', vsize=.08); T_ = unit(np.gradient(C, axis=0))
    if FAR():
        return
    for k in range(6):
        i = int(lerp(24, 61, k / 5)); q = Bits(f'bandolier_knife_{k}', 'AR_Fine', fix(C[i]), loose=True); d = unit(-Z * 1. + T_[i] * -.25 + N[i] * .10); d = unit(d - N[i] * (d @ N[i])); c = C[i] + N[i] * .017 - d * .028; knife(q, c, d, np.cross(d, N[i]), .185, w=.026, handle=True)


# ------------------------------------------------------------------------------------------------ small stolen things; c = the point each one hangs on
def key(p, c, n, L=.10, isl='gold_rod', r=.0052):
    e, n = frame(n); torus(p, c - Z * .020, n, .019, r, isl, seg=12, sides=5); p.tube(np.stack([c - Z * .038, c - Z * (.038 + L)]), r, sides=5, island=isl)
    for z, l in ((.006, .026), (.024, .020)):
        p.tube(np.stack([c - Z * (.038 + L - z), c - Z * (.038 + L - z) + e * l]), r * .95, sides=4, island=isl)


def goblet(p, c, n, tilt=.3):
    e, n = frame(n); a = unit(-Z + e * tilt); p.lathe(c - a * .03, a, [(.001, 0), (.034, .002), (.033, .007), (.010, .015), (.008, .040), (.015, .048), (.009, .056), (.030, .072), (.043, .100), (.044, .130), (.040, .130), (.036, .098), (0, .082)], seg=16, island='goblet', kind='gold')


def spoon(p, c, n, L=.15, turn_=.2):
    e, n = frame(n); d = unit(-Z + e * turn_); p.tube(np.stack([c + d * .0, c + d * L * .55, c + d * L]), .0042, sides=4, island='steel_rod'); t = np.linspace(0, 1, 7)[:, None]; blade(p, c + d * (L + .055 * t) - n * (.010 * np.sin(math.pi * t)), np.cross(d, n), .019, 'spoon', shape=curve([0, .2, .6, .9, 1], [.25, .8, 1, .6, .1]), ridge=.25, n=5, cols=4, kind='silver')


def finger_ring(p, c, n, r=.026, gem='ruby'):
    e, n = frame(n); torus(p, c - Z * r, unit(n + e * .5), r, .0055, 'gold_rod', seg=14, sides=5); p.lathe(c - Z * 2 * r, -Z, [(.013, 0), (.013, .006), (.008, .013), (0, .016)], seg=8, island=gem, kind='gem')


def pearls(p, path, r=.0095):
    path = np.asarray(path); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; n = many(int(L[-1] / (r * 2.05)), 6, (1, .5, .25, .12)); s = np.linspace(0, L[-1], n); r = r * (1 if f.LOD[0] > .9 else 1.7)
    for x in s:
        c = np.array([np.interp(x, L, path[:, k]) for k in range(3)]); p.lathe(c - Y * r, Y, [(.0001, 0), (r * .8, r * .4), (r, r), (r * .8, r * 1.6), (0, r * 2)], seg=7, island='pearl', kind='pearl', uvscale=.029)


def bell(p, q, c, n):
    """A bell that doesn't ring: it has a rag in its mouth and one round it."""
    e, n = frame(n); torus(p, c - Z * .014, e, .014, .005, 'gold_rod', seg=10, sides=5); p.lathe(c - Z * .026, -Z, [(.004, -.002), (.026, .004), (.033, .020), (.036, .050), (.046, .074), (.052, .082), (.048, .084)], seg=16, island='bell', kind='gold'); q.lathe(c - Z * .102, -Z, [(.046, 0), (.040, .018), (.030, .030), (.018, .034), (0, .038)], seg=9, island='wad', kind='linen'); torus(q, c - Z * .072, Z + e * .15, .041, .0085, 'linen_rod', seg=12, sides=5)
    t = np.linspace(0, 1, 6)[:, None]; [q.tube(c - Z * (.074 + .10 * t) + n * (.045 + .01 * t) + e * (x * (.3 + t)), .006, sides=4, island='linen_rod', scale=np.linspace(1, .5, 6)) for x in (-.022, .026)]


def lantern(p, c, n, glow=True):
    """A burglar's lantern: black tin with a shutter, open by a finger. Its light falls on what hangs beside it."""
    e, n = frame(n); torus(p, c - Z * .030, e, .028, .0045, 'steel_rod', seg=16, sides=5); b = c - Z * .235
    p.lathe(c - Z * .052, -Z, [(.012, 0), (.020, .006), (.018, .020), (.034, .032), (.062, .056), (.066, .064), (.056, .066)], seg=20, island='lamp_roof', kind='tin'); w = np.linspace(0, 2 * math.pi, R(28, 9) + 1); ring_ = e * np.cos(w)[:, None] + n * np.sin(w)[:, None]; P = np.stack([b + Z * z + ring_ * .052 for z in (.0, .058, .118)], 1); sheet(p, P, 'lamp', ring_[:, None], kind='tin')
    p.lathe(b + Z * .004, -Z, [(.060, -.010), (.062, .002), (.052, .008), (.040, .016), (0, .018)], seg=20, island='lamp_foot', kind='tin')
    # the slit, turned forwards and out, a glass a hair in front of the tin; the shutter beside it
    f0 = math.atan2(-n[1] * 0 + 1, .25); a = np.linspace(f0 - .42, f0 + .42, R(8, 3) + 1); g = e * np.cos(a)[:, None] + n * np.sin(a)[:, None]; sheet(p, np.stack([b + Z * z + g * .0535 for z in (.016, .058, .102)], 1), 'flame', g[:, None], kind='flame')
    a = np.linspace(f0 + .30, f0 + 1.35, R(8, 3) + 1); g = e * np.cos(a)[:, None] + n * np.sin(a)[:, None]; sheet(p, np.stack([b + Z * z + g * .0575 for z in (.008, .060, .110)], 1), 'shutter', g[:, None], kind='tin')
    for x in (f0 - .46, f0 + .46):
        g = e * math.cos(x) + n * math.sin(x); p.tube(np.stack([b + Z * .010 + g * .055, b + Z * .108 + g * .055]), .0042, sides=4, island='steel_rod')
    return b + Z * .06 + (e * math.cos(f0) + n * math.sin(f0)) * .10


def bunch(J):
    """At the left hip, in front of the mantle's fold: two cords along the belly and what hangs on them."""
    if MID():
        return bunch_far(J)
    p = Bits('loot', 'AR_Fine', loose=True); r = Bits('loot_rags', 'AR_Main', loose=True); r.hard = False; t = np.linspace(0, 1, 40); made = {}
    for name, (q0, h0, q1, h1, dip) in dict(high=(1.08, -.30, 1.70, -.10, .16), low=(1.12, .08, 1.80, .16, .15)).items():
        q = lerp(q0, q1, t); h = lerp(h0, h1, t) + dip * 4 * t * (1 - t); C = J.at(q, h, .030); N = J.out(q, h); s = Bits('cord_' + name, 'AR_Main', skin_mantle, loose=True); s.hard = False; s.tube(f.resample(C, R(30, 7)), .0075, sides=5, island='cord'); made[name] = C, N
        for e in (0, -1):
            s.lathe(C[e] - N[e] * .012, N[e], [(.022, 0), (.022, .012), (.014, .020), (0, .022)], seg=10, island='stud', kind='steel')

    def hang(cord, u, drop, make, k=0.):          # a solid of its own for each thing
        nonlocal p, r
        p = Bits(f'loot_{cord}_{round(u * 100)}', 'AR_Fine', loose=True); r = Bits(f'loot_rag_{cord}_{round(u * 100)}', 'AR_Main', loose=True); r.hard = False; C, N = made[cord]; i = int(round(u * 39)); c = C[i] + N[i] * .014; p.w = r.w = swings('hang_hip', k, None if k == 1 else c[2])(c) if k else fix(c)
        if drop:
            r.tube(np.stack([c + Z * .004, c - Z * drop]), .0040, sides=4, island='cord')
        torus(r, c, np.cross(N[i], Z), .012, .0045, 'cord', seg=8, sides=4); make(c - Z * drop, N[i])
    lamp = []
    hang('low', .42, .010, lambda c, n: lamp.append(lantern(p, c, n)), 1)
    hang('low', .22, .020, lambda c, n: goblet(p, c, n, .35), .45); hang('low', .07, .010, lambda c, n: [key(p, c + frame(n)[0] * x, n + frame(n)[0] * x * 9, L) for x, L in ((-.012, .085), (.012, .105), (.0, .125))]); hang('low', .63, .015, lambda c, n: bell(p, r, c, n), .45); hang('low', .80, .020, lambda c, n: [spoon(p, c, n, .11 + .02 * k, .30 * k - .25) for k in range(3)]); hang('low', .94, .010, lambda c, n: finger_ring(p, c, n, .030))
    hang('high', .20, .010, lambda c, n: finger_ring(p, c, n, .022, 'sapphire')); hang('high', .50, .005, lambda c, n: key(p, c, n, .075, 'steel_rod')); hang('high', .74, .010, lambda c, n: finger_ring(p, c, n, .026)); hang('high', .88, .0, lambda c, n: key(p, c, n, .060))
    C, N = made['high']; p = Bits('loot_pearls', 'AR_Fine', skin_mantle, loose=True); p.hard = False; a, b = C[13], C[27]; k = np.linspace(0, 1, 30)[:, None]; w = a * (1 - k) + b * k - Z * (.13 * 4 * k * (1 - k)) + N[20] * .022; pearls(p, w); pearls(p, w + Z * (.045 * 4 * k * (1 - k)) + N[20] * .004); return lamp[0]


def bunch_far(J):
    """What is left of it from afar: a black tin with a green slit, two gold things and a white string."""
    p = Bits('loot', 'AR_Fine', loose=True); at = lambda u: J.at(1.12 + .68 * u, .08 + .08 * u + .60 * u * (1 - u), .044)
    c = at(.42); p.w = on(hang_hip=1.); b = c - Z * .245; w = np.linspace(0, 2 * math.pi, 6); e = X * np.cos(w)[:, None] + Y * np.sin(w)[:, None]; sheet(p, np.stack([b + e * .054, b + Z * .118 + e * .054], 1), 'lamp', e[:, None], kind='tin'); p.lathe(b + Z * .118, Z, [(.066, 0), (0, .060)], seg=5, island='lamp_roof', kind='tin', uvscale=.12); y = np.array([[-.028], [.028]]) * Y; sheet(p, np.stack([b + X * .056 + Z * .016 + y, b + X * .056 + Z * .102 + y], 1), 'flame', X, kind='flame')
    for u, isl, prof in ((.22, 'goblet', [(.036, .03), (.012, .08), (.046, .16)]), (.63, 'bell', [(.012, .03), (.036, .06), (.054, .13)])):
        c = at(u); p.w = swings('hang_hip', .45)(c); p.lathe(c, -Z, prof, seg=4, island=isl, kind='gold')
    p.w = skin_mantle; t = np.linspace(0, 1, 6)[:, None]; C = J.at(1.28, -.12, .05) * (1 - t) + J.at(1.52, -.02, .05) * t - Z * (.42 * t * (1 - t)); sheet(p, np.stack([C, C - Z * .022], 1), 'pearl', X, uv=np.full((6, 2, 2), .010), size=(.02, .02), kind='pearl')


# ------------------------------------------------------------------------------------------------ behind the saddle, haunch and tail
def sack():
    """The sack on the croup: black cloth, tied, and too full: a sceptre, a candlestick and a rolled picture look out."""
    w = tack.skin_spine; a = unit(np.array([.52, .30, .80])); c = np.array([-.015, .560, 2.205]); u = unit(np.cross(a, Y)); v = np.cross(a, u); s_ = np.array([-.170, -.160, -.125, -.07, 0, .06, .105, .135, .150, .165, .195, .220]); r = np.array([.004, .100, .165, .198, .204, .180, .130, .074, .050, .060, .096, .118]); n = seg_(36, 9, 7); g = np.linspace(0, 2 * math.pi, n + 1); i = np.linspace(0, len(s_) - 1, seg_(26, 8, 6) + 1); S_, R_ = np.interp(i, range(len(s_)), s_), np.interp(i, range(len(s_)), r); e = u * np.cos(g)[:, None] + v * np.sin(g)[:, None]
    lump = 1 + (.09 * np.sin(3 * g + .8)[None] + .08 * np.sin(5 * g + 2)[None] + .04 * np.sin(8 * g)[None]) * np.interp(S_, [-.17, -.05, .1], [.2, 1, .4])[:, None] + .10 * np.sin(11 * g)[None] * ss(.02, .13, S_)[:, None] + .08 * np.sin(9 * g)[None] * ss(.14, .20, S_)[:, None]; P = c + a * S_[:, None, None] + e[None] * (R_[:, None] * lump)[..., None]; P[..., 2] = np.maximum(P[..., 2], 2.055 + .02 * np.abs(P[..., 0]) * 0); p = Piece('sack', 'AR_Main', w); p.hard = False; p.loose = True; sheet(p, P, 'sack', e[None], kind='sack')
    if MID():
        q = Bits('sack_gold', 'AR_Fine', w, loose=True); m = c + a * .170; d = unit(a + u * .10 - v * .22); q.tube(np.stack([m, m + d * .30]), .014, sides=3, island='sceptre'); q.lathe(m + d * .30, d, [(.014, 0), (.044, .055), (0, .150)], seg=4, island='orb', kind='gold'); return
    k = S_ > .15; sheet(p, P[k] - e[None] * .006, 'sack_in', -e[None], kind='sack'); neck = c + a * .150; [torus(p, neck + a * x, a + u * y, .053, .0085, 'cord', seg=16, sides=5) for x, y in ((-.006, .1), (.008, -.12))]
    q = Bits('sack_gold', 'AR_Fine', w, loose=True); m = neck + a * .02; d = unit(a + u * .10 - v * .22); t = np.linspace(0, 1, 8)[:, None]; q.tube(m + d * (.30 * t), .0115, sides=8, island='sceptre'); x = m + d * .30; q.lathe(x, d, [(.014, 0), (.026, .010), (.016, .022), (.034, .045), (.040, .062), (.034, .082), (.014, .094), (.010, .108), (0, .112)], seg=14, island='orb', kind='gold')
    for k in range(4):
        g_ = math.pi / 2 * k; o = u * math.cos(g_) + v * math.sin(g_); blade(q, x + d * (.03 + .10 * t) + o * (.034 + .018 * np.sin(math.pi * t)), np.cross(d, o), .010, 'crown_leaf', shape=curve([0, .5, 1], [.8, 1, .1]), ridge=.6, n=6, cols=4, kind='gold')
    d = unit(a - u * .42 + v * .18); q.lathe(m + d * .02, d, [(.010, 0), (.010, .10), (.022, .112), (.012, .124), (.012, .150), (.040, .166), (.042, .172), (.018, .176), (.018, .196), (.013, .196), (0, .190)], seg=14, island='candlestick', kind='gold')
    l = soft('sack_roll', 'AR_Main', w, loose=True); d = unit(a + u * .55 + v * .25); l.tube(m + d * (.23 * t), .024, sides=10, island='roll'); l.lathe(m + d * .23, d, [(.024, 0), (.017, .001), (.016, -.012), (0, -.012)], seg=10, island='roll_end', kind='parchment'); torus(l, m + d * .14, d, .026, .005, 'ribbon_rod', seg=12, sides=4)


def poster(M):
    """The reward for this horse, on this horse, on the side the rider can't see: held by the knife that is missing from the crest. No words, only its picture."""
    q0, h0 = 1.86, -.16; W_, H_ = .27, .36; u, v = np.meshgrid(np.linspace(0, 1, seg_(14, 4, 2) + 1), np.linspace(0, 1, seg_(18, 5, 3) + 1), indexing='ij'); q = q0 + (u - .5) * W_ + (v - .5) * .035; h = h0 + v * H_ + (u - .5) * .03; h = np.where(h < 0, h / 1.0, h); curl = .055 * ss(.62, 1, v) * ss(.45, 1, u) + .045 * ss(.72, 1, v) * ss(.45, 0, u) + .018 * ss(.25, 0, v) * ss(.6, 1, u) + .004 * np.sin(9 * v + 3 * u)
    hh = np.where(h < 0, h / .55, h); P = M.at(q, hh, .016 + curl) * FX; N = M.out(q, hh) * FX; c = P[len(P) // 2, max(1, R(18, 5) // 9)]; w = fix(c); p = soft('poster', 'AR_Fine', w, loose=True); sheet(p, P, 'poster', N, size=(W_, H_), uv=np.stack([u * W_, v * H_], -1), kind='poster')
    if MID():
        return
    sheet(p, P - N * .003, 'poster_back', -N, kind='parchment'); k = Bits('poster_knife', 'AR_Fine', w, rooted=True, loose=True); n = N[len(N) // 2, 1]; d = unit(-n + Z * -.45 + Y * .15); knife(k, c - d * .10, d, unit(np.cross(d, X * .2 + Z)), .16, handle=True)


def tail_rings():
    """Bracelets on the tail, as on an arm in front of a mirror."""
    J = np.array([[0, .633, 2.079], [0, .789, 2.064], [0, .945, 1.965], [0, 1.065, 1.832], [0, 1.13, 1.696]]); p = Bits('tail_rings', 'AR_Fine', loose=True)
    for j, x, r, isl in ((2, .15, .066, 'gold_band'), (2, .48, .068, 'gold_band'), (3, .10, .070, 'gold_band'), (3, .62, .072, 'gold_band')):
        d = unit(J[min(j + 1, 4)] - J[j]); c = J[j] + (J[min(j + 1, 4)] - J[j]) * x; n = unit(d + X * (.18 if x > .3 else -.12)); b = unit(np.cross(n, X)); g = np.linspace(0, 2 * math.pi, max(8, R(24, 8)), endpoint=False); e = X * np.cos(g)[:, None] + b * np.sin(g)[:, None]; p.w = on(**{f'tail_00{j + 1}': 1.}); wide = .010 if x > .3 else .016; prof = [(-wide, 0), (-wide, .005), (0, .009), (wide, .005), (wide, 0)]; p.sweep(c + e * r, prof, isl, up=e, closed=True)
        for k in range(many(6, 3)):
            g_ = 2 * math.pi * k / many(6, 3) + .5; o = X * math.cos(g_) + b * math.sin(g_); p.lathe(c + o * (r + .007), o, [(.009, 0), (.008, .004), (0, .008)], seg=7, island=('ruby', 'sapphire', 'pearl')[(k + j) % 3], kind='gem')


# ------------------------------------------------------------------------------------------------ the hooves
def hooves():
    """Linen round hoof and pastern, wound by hand and drawn under the heel; the left foreleg got a strip of the king's velvet."""
    import bpy
    me = bpy.data.objects['WH_Body'].data; ok = [m is not None and m.name.startswith(('WH_Coat', 'WH_Hoof')) for m in me.materials]; V = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', V); V = V.reshape(-1, 3).astype(float); T = f.Target(V, [p.vertices[:] for p in me.polygons if ok[p.material_index]])
    for leg, y0, y1, names in (('fore', -1.15, -.60, ('f_hoof_L', 'f_toe_L', 'forefoot_L')), ('hind', .80, 1.30, ('r_hoof_L', 'r_toe_L', 'hind_foot_L'))):
        z = np.linspace(.014, .285 if leg == 'fore' else .300, 28); mid = []
        for a in z:
            k = V[(V[:, 0] > .08) & (V[:, 1] > y0) & (V[:, 1] < y1) & (np.abs(V[:, 2] - a) < .022)]; mid.append((k.min(0) + k.max(0)) / 2 * [1, 1, 0] + [0, 0, a])
        mid = f.blur(np.array(mid)[:, None], 6)[:, 0]; th = np.linspace(0, 2 * math.pi, 49); D = np.stack([np.cos(th), np.sin(th), 0 * th], -1); r = f.fillnan(np.array([[T.far(m, d, .16) for d in D] for m in mid])); low = r[:9].copy(); r[:9] = np.stack([low[max(0, i - 2):i + 4].max(0) for i in range(9)]); r = np.maximum(f.blur(np.clip(r, .02, .14), 5, wrap_u=False), r); r[:, -1] = r[:, 0]
        for s in (1, -1):          # rooted from level 1 on: armour.tuck would press the coat of the thin pastern out through the linen
            red = leg == 'fore' and s > 0; turns = 5.2; ph = (z[:, None] - z[0]) / (z[-1] - z[0]) * turns + s * th[None] / (2 * math.pi) + (.3 if red else 0); saw = 1 - (ph % 1); off = .0060 + .0150 * saw ** 1.3 + .003 * np.sin(5 * th + 2 * z[:, None] * 40)[..., :] * ss(.05, .15, z)[:, None]; P = mid[:, None] + D[None] * (r + off + at_level(0, 0, .006, .014))[..., None]; S = f.Surf(P, out=D[None] + 0 * P); w = (lambda K, V, names=names: K.near(V, 8, names)); w = w if s > 0 else right(w); isl = 'wrap_red' if red else 'wrap'
            U, Q = np.meshgrid(np.linspace(0, 1, segs(34, 13, 7, 2) + 1), np.linspace(0, 1, segs(28, 11, 8, 6) + 1), indexing='ij'); p = soft(f"wrap_{leg}_{'RL'[s > 0]}", 'AR_Main', w); p.rooted = f.LOD[0] < .9; m = np.array([s, 1., 1.]); sheet(p, S.at(U, Q) * m, isl, S.normal(U, Q) * m, kind='linen')
            if MID():
                continue
            a = np.linspace(0, 1, 13); edge = S.at(0 * a, a); g = edge.mean(0) * [1, 1, 0] + [0, 0, .010]; sheet(p, np.stack([edge * m, np.repeat((g * m)[None], 13, 0)], 1), isl, -Z, uv=np.stack([np.stack([0 * a, 0 * a + .02], 1), np.stack([a, a], 1) * .3], -1), kind='linen')          # under the heel
            top = S.at(0 * th + .97, th / th[-1]); p.tube(f.resample(top * m, R(24, 7)), .0055, sides=5, island='linen_rod' if not red else 'velvet_rod')
            # the loose end
            o = S.at(.80, .97 if leg == 'fore' else .10); t = np.linspace(0, 1, R(9, 3) + 1)[:, None]; L = .19 if red else .13; q = soft(f"wrap_end_{leg}_{'RL'[s > 0]}", 'AR_Soft', w, loose=True); C = o + X * (.012 + .03 * t) + Y * (.02 + L * .75 * t) - Z * (L * .75 * t ** 1.4) + X * (.012 * np.sin(6 * t)); v = np.linspace(-1, 1, 3); P = (C[:, None] + unit(np.array([.1, .55, .83])) * (v[None] * (.017 * (1 - .35 * t)))[..., None]) * m
            for g in (1, -1):
                sheet(q, P + X * m * (.0015 * g), 'strip_red' if red else 'strip', X * m * g, kind='strip')


# ------------------------------------------------------------------------------------------------ where the hem turns into smoke
def smoke(M, H, fold=True):
    """Thin dark cards from the tips of the tatters, down and backwards; the painter tears them into wisps."""
    rng = np.random.default_rng(33); p = Bits('smoke', 'AR_Soft', loose=True); p.hard = False; p.wings = ''
    for s in (1, -1):
        qs = np.r_[np.arange(.30, 1.0, .145), np.arange(1.52 if s < 0 else 2.02, 2.33, .0725)]
        for k, q in enumerate(qs[::3 if FAR() else 1 if f.LOD[0] > .4 else 2]):
            back = ss(1.3, 2.2, q); L = (.20 + .22 * back) * rng.uniform(.8, 1.25); W_ = rng.uniform(.10, .15) * (1 if f.LOD[0] > .4 else 1.6 if not FAR() else 2.4); h = H(q) - .10; c, n = M.at(q, h), M.out(q, h); e = unit(np.cross(n, Z)) ; e = e * np.sign(e[1] or 1); t = np.linspace(0, 1, seg_(8, 2, 1) + 1)[:, None]; C = c - Z * (L * (.95 * t - .25 * t ** 2)) + Y * (L * (.10 + .75 * back) * t ** 1.6) + n * (.02 + .05 * t + .015 * np.sin(5 * t + k)); m = np.array([s, 1., 1.]); v = np.linspace(-1, 1, 2 if FAR() else 4); P = (C[:, None] + e * (v[None] * (W_ / 2 * (1 + .5 * t)))[..., None]) * m; i = f'smoke_{rng.integers(4)}'; a = c * m; p.w = fix(a); sheet(p, P, i, n * m, size=(.4, .16), uv=np.stack(np.broadcast_arrays(t * .4, (v[None] + 1) / 2 * .16), -1), kind='smoke')
            f.LOD[0] > .9 and sheet(p, P - n * m * .002, i, -n * m, size=(.4, .16), uv=np.stack(np.broadcast_arrays(t * .4, (v[None] + 1) / 2 * .16), -1), kind='smoke')
