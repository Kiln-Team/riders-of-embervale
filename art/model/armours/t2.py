"""Tier 2, copper: the bellwether. The lead ram of a war flock: horns beaten sleeve by sleeve, a fleece in which every curl is a piece of wire somebody wound by hand,
the village's bell at its throat and the village's red flag over its back."""
import math

import numpy as np

import forge as f
import hair
import tack
import wild_hair
from armours.t2_helpers import *
from forge import R, Part, curve, lerp, spline, ss

MANE = 'none'                                              # the fleece takes its place
PX = {'soft': 2048}
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/t2_main', normal='armour/t2_main_n', orm='armour/t2_main_orm'),
                'AR_Soft': dict(kind='dithered', albedo='armour/t2_soft', normal='armour/t2_soft_n', orm='armour/t2_soft_orm', roughness=.9)}}
TAIL = [f'tail_00{k}' for k in range(1, 6)]
CROUP = dict(spine_002=.45, pelvis_L=.35, spine_001=.20)
SLEEVES = 21
BELL = dict(neck_001=.52, skull=.20, mane_top_05=.24, spine_006=.04)      # found by trying 1,530 mixes on 49 clips: clear of the chest when it grazes and when it rears
FAR = lambda: f.LOD[0] < .2                               # seen from 60 m only: no lining, links, ropes, small bells


def wing(c):
    """Where a pegasus's wings grow (CONTRACT.md, the room), with a hand's width around it."""
    return abs(c[0]) > .08 and -1.115 < c[1] < -.46 and np.interp(-c[1], [.55, 1.02], [1.76, 1.88]) - .095 < c[2] < 2.17


def horns():
    """One and a third turns of a ram's horn: out of the brow before the ear, back over it, down behind the cheek, forward under the eye and out."""
    pts = [(.078, -1.700, 2.525), (.170, -1.765, 2.625), (.272, -1.755, 2.755), (.355, -1.645, 2.835), (.420, -1.470, 2.795), (.460, -1.325, 2.625), (.470, -1.285, 2.410), (.455, -1.370, 2.205), (.440, -1.545, 2.080), (.440, -1.745, 2.080), (.465, -1.910, 2.185), (.520, -1.990, 2.345), (.610, -2.000, 2.500), (.725, -1.950, 2.610)]
    D = spline(np.array(pts), 400); a = np.linspace(0, 1, 400); rad = curve([0, .10, .30, .55, .75, .90, 1], [.066, .094, .097, .076, .049, .025, .004])
    k = SLEEVES if f.LOD[0] > .2 else 7; per = 4 if f.LOD[0] > .8 else 3 if f.LOD[0] > .4 else 2; q, sc = [], []
    for j in range(k):                                      # each sleeve starts wide over the one before and ends narrow: steps like a ram's rings, made as a smith would make them
        for t in np.linspace(0, .985, per):
            x = (j + t) / k; q.append(x); sc.append(float(rad(x)) * (1.085 - .150 * t + .035 * math.sin(math.pi * t)) if j else float(rad(x)))
    q, sc = np.array(q), np.array(sc); path = np.stack([np.interp(q, a, D[:, c]) for c in range(3)], 1); mid = np.stack([path[:, 0] - .02, 0 * q - 1.64, 0 * q + 2.44], 1); up = unit(path - mid)
    t = np.linspace(-math.pi / 2, 1.5 * math.pi, max(5, R(14)) + 1); prof = np.stack([np.cos(t) * .90, np.sin(t) * .96 + .16 * np.exp(-((t - math.pi / 2) / .42) ** 2)], 1)
    j0 = round(.575 * k); cut = j0 * per
    for name, sl, mir, m in (('horn', slice(0, cut + 1), True, j0), ('horn_end', slice(cut, None), False, k - j0)):
        p = Part(name, 'AR_Main', tack.skin_skull if mir else joint(skull=1), mirror=mir); p.rooted = True; p.sharp = 30.; swept(p, path[sl], up[sl], prof, sc[sl], name, kind='horn', sleeves=m)
    c, d = path[0], unit(path[2] - path[0]); s = Part('socket', 'AR_Main', tack.skin_skull, mirror=True); s.rooted = True; FAR() or turned(s, c - d * .02, d, [(.086, -.03), (.096, .0), (.094, .020), (.082, .028), (.068, .024)], 18, 'socket', kind='copper')
    for g in np.linspace(0, 2 * math.pi, 10)[:-1]:
        e1 = unit(np.cross(d, X)); e2 = np.cross(d, e1); o = e1 * math.cos(g) + e2 * math.sin(g); s.rivet(c - d * .02 + o * .095 + d * .010, o, .0085, .007, 6)
    # the right one broke off; the smith closed it with an iron collar and a tooth from a harrow
    w0, fw = path[cut] * [-1, 1, 1], unit(unit(path[cut + 1] - path[cut - 1]) * [-1, 1, 1] + [-.10, 0, .10]); rr = sc[cut]; p = Part('iron_tip', 'AR_Main', joint(skull=1)); p.rooted = True; p.sharp = 25.
    turned(p, w0 - fw * .050, fw, [(rr * 1.02, 0), (rr * 1.18, .006), (rr * 1.18, .026), (rr * 1.06, .032), (rr * 1.04, .068), (rr * 1.16, .074), (rr * 1.16, .094), (rr * .98, .104), (rr * .50, .122), (0, .126)], 16, 'collar', ref=(1, 0, 0), kind='iron')
    w = spline(np.stack([w0 + fw * .055, w0 + fw * .12 + [-.006, 0, .002], w0 + fw * .200 + [-.036, 0, .016], w0 + fw * .275 + [-.085, 0, .055]]), R(9, 4)); i = np.linspace(0, 1, len(w)); r = curve([0, .10, .55, .85, 1], [.046, .041, .030, .017, .003])(i); t = np.linspace(0, 2 * math.pi, max(4, R(8)) + 1) + math.pi / 4; sq = np.stack([np.cos(t), np.sin(t)], 1) / np.maximum(np.abs(np.cos(t)), np.abs(np.sin(t)))[:, None] ** .8
    swept(p, w, np.repeat(np.array([[0, 0, 1.]]), len(w), 0), sq, r, 'iron', kind='iron')
    for g in np.linspace(0, 2 * math.pi, 7)[:-1]:
        e1 = unit(np.cross(fw, X)); o = e1 * math.cos(g) + np.cross(fw, e1) * math.sin(g); p.rivet(w0 + fw * .001 + o * rr * 1.04, o, .013, .011, 6)
    # a scrap of red and two goat bells on the left one, tied there by somebody
    c = np.array([np.interp(.64, a, D[:, k]) for k in range(3)]); p = Part('charm', 'AR_Main', joint(skull=.45, mane_top_06=.55)); p.hard = False
    for k, (dy, dz, r) in enumerate(((-.025, -.17, .034), (.035, -.215, .027)) if not FAR() else ()):
        b = c + np.array([.012 * k, dy, dz]); p.tube(np.array([c + [0, dy * .3, -.055], lerp(c, b, .6), b + [0, 0, r]]), .0045, 4, 'cord'); turned(p, b, (0, dy, 1), [(r * 1.12, -r * 1.1), (r * .95, -r * .3), (r * .75, r * .55), (r * .35, r * .95), (0, r)], 10, 'bellet', kind='copper')
    return D


def face(T):
    """A ram's face: a high bent nose under a heavy brow, two halves held by a riveted keel."""
    l = np.linspace(.035, .545, 60); t = np.linspace(0, 1, 29); half = curve([.035, .09, .14, .18, .225, .27, .32, .40, .47, .52, .545], [34, 46, 47, 42, 40, 47, 66, 72, 62, 44, 26])(l); O = np.repeat((tack.POLL + tack.HX * l[:, None])[:, None], 29, 1); a = np.radians(half[:, None] * t[None]); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * tack.HN
    S = f.Surf(f.raysurf(T, O, D, .012, 12, hold=.006, reach=.5), out=lambda q: q - O); lm = lambda U: l[0] + U * (l[-1] - l[0])
    S = S.moved(lambda U, V: .042 * np.exp(-((lm(U) - .345) / .105) ** 2) * np.clip(1 - V * 1.15, 0, 1) ** .8 + .020 * np.exp(-((lm(U) - .165) / .030) ** 2) * ss(.15, .75, V) + .010 * np.clip(1 - V * 5, 0, 1) + .012 * np.exp(-((lm(U) - .225) / .045) ** 2) * ss(.80, 1, V) + .012 * ss(.50, .545, lm(U)))
    p = Part('face', 'AR_Main', tack.skin_skull, mirror=True); p.plate(S, R(26, 6), R(10, 3), 'face', thick=.006, lip=.014, edges='uUV', kind='copper'); q = np.linspace(0, 1, 90); b = Part('face_edge', 'AR_Main', tack.skin_skull, mirror=True)
    for A, B, n in ((q, 0 * q + 1, 34), (0 * q + 1, q, 8)) if not FAR() else ():
        b.tube(f.resample(S.at(A, B), R(n, 5)), .0075, 5, 'bead')
    k = Part('keel', 'AR_Main', tack.skin_skull, mirror=False); u = np.linspace(.02, .97, R(24, 6)); k.strap(S.at(u, 0 * u, .001), S.normal(u, 0 * u) * [0, 1, 1], .044, .006, 'keel', caps=True, width_fn=1.15 - .45 * u)
    r = Part('face_rivets', 'AR_Main', tack.skin_skull, mirror=True)
    for x in np.linspace(.05, .95, 13):
        r.rivet(S.at(x, .93), S.normal(x, .93), .0070, .0055)
    for x in np.linspace(.08, .92, 9):
        k.rivet(S.at(x, 0, .007), S.normal(x, 0) * [0, 1, 1], .0085, .007)


def fleece(T, K):
    rng = np.random.default_rng(12); q, o = tack.REIN; laid = []; near = lambda K, V: K.near(V, 14); lim = lambda i: curve([0, 8, 22, 36, 48, 60], [96, 120, 158, 140, 112, 92])(i)
    # a hide underneath, sewn to nothing but the horse's shape
    NS, tan = neck_surf(T, (1, 60), lim, .009); CS, s = chest_surf(T, .80, curve([0, .15, .35, .55, .72, .80], [.185, .175, .140, .075, .0, -.03]), .010); p = Part('hide_neck', 'AR_Main', near, mirror=True); p.hard = False; p.wings = 'cut'; p.plate(NS, R(20, 6), R(12, 4), 'hide_neck', thick=.004, lip=.004, edges='', size=(.5, .24), kind='leather'); p = Part('hide_chest', 'AR_Main', near, mirror=True); p.hard = False; p.wings = 'cut'; p.plate(CS, R(20, 5), R(12, 4), 'hide_chest', thick=.006, lip=.006, edges='UV', size=(.6, .28), kind='leather')
    E = {w: Each(near) for w in (0, 1)}; P = {w: Part('fleece' if not w else 'fleece_wing', 'AR_Main', E[w], mirror=True) for w in (0, 1)}; P[1].wings = True; far = f.LOD[0] < .2
    for p in P.values():
        p.hard = False; p.rooted = True; p.sharp = 50.

    def put(c, n, lay, r, tilt=.40, gap=.66, high=.62):
        if c[0] < .010 or c[1] > (-.655 if c[2] > 1.80 else -.585) or any(np.linalg.norm(c - x) < gap * (r + y) for x, y in laid):
            return
        laid.append((c, r))
        if (far and len(laid) % 3) or rng.random() < .025:        # a few have been torn out
            return
        d = np.linalg.norm(q - c, axis=1).min(); flat = float(ss(r * .5, r * 1.35, d)); n = unit(n - unit(lay) * tilt * (.25 + .75 * flat)); w = int(wing(c)); p = P[w]; had = p.n; coil(p, c + n * .004, n, lay + np.cross(n, lay) * rng.uniform(-.5, .5), r * (1.7 if far else 1.20) * rng.uniform(.88, 1.14), 1.85, lerp(.16, high, flat) * rng.uniform(.75, 1.2), rng.uniform(0, 2), rng.integers(2) * 2 - 1); E[w].add(p, c, had)
    i, k = 1.0, 0                                          # rows from the withers to the poll, shingled down and back
    while i < 57:
        r = float(curve([0, 10, 30, 60], [.060, .062, .054, .040])(i)); u = (i - 1) / 59; L = np.linalg.norm(NS.at(u, 1) - NS.at(u, 0)); w = arc(NS.at(np.full(40, u), np.linspace(0, 1, 40))); x = r * (.45 + (k % 2) * .95)
        while x < w[-1]:
            v = float(np.interp(x, w, np.linspace(0, 1, 40))); u_ = min(1, u + rng.uniform(-.011, .011)); c, n = NS.at(u_, v), NS.normal(u_, v); t = tan[int(u * 44)]; put(c, n, -t * .8 - Z * .7 * min(1, v * 2.5), r * rng.uniform(.95, 1.05)); x += r * rng.uniform(1.42, 1.66)
        i += r * 1.34 / .0165; k += 1
    for k, v in enumerate(np.linspace(.04, 1.0, 11)):
        r = lerp(.064, .078, v); w = arc(CS.at(np.linspace(0, 1, 60), np.full(60, v))); x = r * (.65 if k % 2 else 0) + .012
        while x < w[-1]:
            u = float(np.interp(x, w, np.linspace(0, 1, 60))); put(CS.at(u, v), CS.normal(u, v), -Z, r, .42, .52, .70); x += r * 1.30
    # the crest: big curls that stand up, turned to one side and the other, and nod with the horse's own mane
    M = Each(lambda K, V: K.near(V, 14) * .62 + hair.along(wild_hair.TOP, V[:, 1], wild_hair.BASE_Y, K, .085) * .38); p = Part('crest', 'AR_Main', M); p.hard = False; p.rooted = True; p.sharp = 50.; n = 16 if not far else 6
    for j, u in enumerate(np.linspace(.085, .930, n)):
        c = NS.at(u, 0); sd = 1 if j % 2 else -1; r = lerp(.070, .055, u) * (1.6 if far else 1); had = p.n; up = NS.normal(u, 0) * [0, 1, 1]; coil(p, c + up * r * .62 + X * sd * .012, X * sd * .9 + up * .55, -tan[int(u * 44)] + up * .3, r, 1.9, .55, rng.uniform(0, 2)); M.add(p, c, had)
    # the brow, between the horns
    E2 = Each(tack.skin_skull); p = Part('brow', 'AR_Main', E2, mirror=True); p.rooted = True; p.sharp = 50.
    for l, th, r in ((-.060, 10, .036), (-.010, 11, .037), (.040, 13, .039), (.090, 13, .038), (.130, 9, .032), (.163, 5, .022)):
        c, v = tack.head_at(T, l, th, .026); had = p.n; coil(p, c, v * .9 + X * .3, tack.HX, r, 1.9, .60, rng.uniform(0, 2)); E2.add(p, c, had)
    # ringlets under the ruff: they hang before the knees and swing out with them
    G = Each(lambda K, V: tack.skin_peytral(K, V) * .50 + K.one(V, skirt_fl=1) * .5 * ss(-.10, .10, V[:, 0])[:, None] + K.one(V, skirt_fr=1) * .5 * ss(.10, -.10, V[:, 0])[:, None]); p = Part('ringlets', 'AR_Main', G, mirror=True); p.hard = False; p.loose = True; p.sharp = 60.
    for j, u in enumerate(np.linspace(.035, .80, 11)):
        c = CS.at(u, .93) + CS.normal(u, .93) * (.030 + .012 * (j % 2)); had = p.n; ln = (.27, .20, .31, .23)[j % 4] * lerp(1, .72, u); lock(p, c, ln, .030, ln / .043, rng.uniform(0, 2), CS.normal(u, .93) * [1, 1, 0] * .03, rng.uniform(0, 6)); G.add(p, c, had)
    return NS, CS


def bell(CS):
    """The village's bell: cracked, stapled, and as loud as ever."""
    skin = joint(**BELL); a = unit(np.array([0, .10, 1.])); c = np.array([0, -1.510, 1.515]); prof = [(.158, .0), (.166, .010), (.156, .030), (.134, .075), (.118, .135), (.108, .200), (.098, .245), (.070, .275), (.030, .286), (0, .288)]

    def dent(x, y, z):
        d = .022 * np.exp(-(((x - .09) / .05) ** 2 + ((y + .07) / .06) ** 2 + ((z - .10) / .055) ** 2)) + .012 * np.exp(-(((x + .10) / .05) ** 2 + ((y - .02) / .05) ** 2 + ((z - .19) / .05) ** 2)); r = np.maximum(np.hypot(x, y), 1e-4); return x * (1 - d / r), y * (1 - d / r), z
    p = Part('bell', 'AR_Main', skin); p.hug = 0; p.rooted = True; turned(p, c, a, prof, 30, 'bell', ref=(1, 0, 0), warp=dent, kind='bell')
    if FAR():
        return c + a * .325
    turned(p, c, a, [(.157, .001), (.143, .010), (.112, .08), (.092, .20), (0, .25)], 30, 'bell_in', fine=.3, warp=dent, kind='dark')
    p.tube(c + a * .285 + np.array([[math.cos(t) * .034, 0, math.sin(t) * .040] for t in np.linspace(-.3, math.pi + .3, R(12, 5))]), .0105, 6, 'steelrod'); p.tube(np.stack([c + a * .16, c + a * .04, c - a * .02]), .008, 5, 'steelrod'); p.lathe(c - a * .035, a, [(0, -.034), (.022, -.026), (.032, 0), (.022, .026), (0, .034)][::-1], 10, 'clapper')
    return c + a * .325


def collar(T, K, CS, ring):
    """A broad belt round the foot of the neck for the bell, and the red scarf wound over it with its ends flying."""
    q = [CS.at(u, v, d) for u, v, d in ((0, .13, .055), (.12, .11, .055), (.28, .07, .050), (.45, .03, .040), (.60, .0, .028))]; P = spline(np.array(q), R(26, 7)); P[0, 0] = 0; up = np.array([CS.normal(u, .1) for u in np.linspace(0, .6, len(P))]); near = lambda K, V: K.near(V, 20); p = Part('belt', 'AR_Main', near, mirror=True); p.hard = False; p.wings = 'cut'; p.strap(P + up * .004, up, .078, .010, 'belt', caps=False)
    for j in range(2, len(P) - 2, 3):
        p.rivet(P[j] + up[j] * .013, up[j], .012, .009, 7)
    e = np.array([0, P[0, 1] - .012, P[0, 2] + .016]); a_, b_ = e - [0, .012, .036], ring + [0, 0, -.012]
    def chain(K, V):                                        # its upper end goes with the belt, its lower one with the bell
        t = np.clip((V - a_) @ (b_ - a_) / ((b_ - a_) @ (b_ - a_)), 0, 1)[:, None]; return np.repeat(near(K, e[None]), len(V), 0) * (1 - t) + K.one(V, **BELL) * t
    s = Part('bell_ring', 'AR_Main', chain); s.hug = 0; s.hard = False; FAR() or s.tube(np.array([e + [math.sin(t) * .046, math.cos(t) * -.012, math.cos(t) * .046] for t in np.linspace(0, 2 * math.pi, R(14, 6) + 1)[:-1]]), .0095, 6, 'steelrod', closed=True)
    for j in range(0 if FAR() else 3):                      # three links of a chain down to the bell
        m, d = lerp(a_, b_, (j + .5) / 3), (b_ - a_) / 3 * .72; sd = X if j % 2 else unit(np.cross(d, X)); t = np.linspace(0, 2 * math.pi, R(12, 5) + 1)[:-1]; s.tube(m + d * np.cos(t)[:, None] + sd * (.021 * np.sin(t))[:, None], .0075, 5, 'steelrod', closed=True)
    # the scarf: two turns of torn red cloth over the belt
    w = Part('scarf', 'AR_Soft', near, mirror=True); w.loose = w.hard = False; w.wings = 'cut'
    for k, (dv, r, ph) in enumerate(((.035, .034, 0.), (-.035, .028, 2.))):
        t = np.linspace(0, 1, len(P)); C = P + up * .012 - Z * (dv + .012 * np.sin(t * 9 + ph))[:, None]; C[0, 0] = 0; a = np.linspace(-.5, math.pi + .5, R(8, 4)); swept(w, C, up, np.stack([np.cos(a) * 1.25, np.sin(a)], 1), r * (1 + .18 * np.sin(t * 23 + ph)) * lerp(1.1, .75, t), f'scarf{k}', kind='wrap')
    kn = CS.at(.235, .100, .066); w = Part('knot', 'AR_Soft', joint(spine_006=.60, chest=.25, breast_L=.15)); w.loose = w.hard = False
    for k, (d, r) in enumerate((((0, .2, 1.), .052), ((0, .9, -.4), .046))):
        turned(w, kn + np.array([.012 * k, -.02 + .035 * k, .01 - .02 * k]), d, [(0, -.05), (r * .8, -.036), (r, 0), (r * .8, .036), (0, .05)], 10, 'knot', kind='wrap')
    skin = lambda K, V: joint(spine_006=.60, chest=.25, breast_L=.15)(K, V) * (1 - ss(1.80, 1.40, V[:, 2]))[:, None] + K.one(V, skirt_fl=1) * ss(1.80, 1.40, V[:, 2])[:, None]
    for k, (dx, dy, ln, w0, w1, ph) in enumerate(((.115, -.075, .92, .11, .27, 0.), (.150, .085, .70, .10, .22, 2.1), (.165, .015, .48, .08, .15, 4.))):
        u = np.linspace(0, 1, R(20, 6)); C = kn + np.stack([.01 * k + dx * u ** .8, dy * u + .02 * np.sin(u * 7 + ph), -ln * u - .02], 1); p = Part(f'end{k}', 'AR_Soft', skin); p.hard = False; cloth_strip(p, C, unit(np.array([.30, .95, .08 * (k - 1)])), lerp(w0, w1, ss(0, .75, u)), f'end{k}', 8, .10, 1.4, ph, kind='end')


def skin_flag(K, V):
    """On the back and the thigh it lies on the coat and goes with it; what hangs free is more and more the skirt's."""
    Q = V.copy(); Q[:, 2] = np.maximum(Q[:, 2], 1.32); Q[:, 0] = np.minimum(Q[:, 0], .44); k = (.62 * ss(1.48, .95, V[:, 2]))[:, None]; return K.near(Q, 14) * (1 - k) + K.one(V, skirt_rl=1) * k


def flag(T):
    """The village's flag, thrown over the croup: long on the left, short on the right under the shield. The horn on it is the mod's own badge."""
    n, m = 27, 61; y = np.linspace(.205, .775, n); t = np.linspace(0, 1, n); e = np.array([np.linspace(-22 - 14 * k, 180 + lerp(66, 92, k), m) for k in t]); P = drape(T.full, y, e, lerp(-.10, .235, t), .016, 8, .006, .085); down = np.maximum(e - 180, 0) / 80
    s = np.linspace(0, 1, m)[None]; P[..., 0] += down * .022 * np.sin(t[:, None] * 17 + 1.2 * s); P[..., 1] += down * (.05 * t[:, None] + .015 * np.sin(s * 40)); P[..., 2] += .006 * np.sin(t[:, None] * 21 + s * 16) * np.sin(math.pi * np.clip(e, 0, 180) / 180) ** 2
    S = f.Surf(P, out=lambda q: q - np.array([0, .45, 1.6])); a, b = np.meshgrid(np.linspace(0, 1, R(16, 4) + 1), np.linspace(0, 1, R(44, 9) + 1), indexing='ij'); Q = S.at(a, b); L = np.linalg.norm(np.diff(P, axis=1), axis=-1).mean(0).sum(); H = np.linalg.norm(np.diff(P, axis=0), axis=-1).mean(1).sum()
    p = Part('flag', 'AR_Soft', both(skin_flag)); p.loose = p.hard = False; p.grid(Q, 'flag', flip=p._flip(Q, S.normal(a, b)), uv=np.stack([b * L, a * H], -1), size=(L, H), kind='flag', mid=float(np.linalg.norm(np.diff(P[n // 2], axis=0), axis=-1)[:int(np.argmin(np.abs(e[n // 2] - 90)))].sum() / np.linalg.norm(np.diff(P[n // 2], axis=0), axis=-1).sum()))
    # tied down with rope behind the saddle and over the croup
    r = Part('rope', 'AR_Main', both(skin_flag)); r.hard = False
    for row, wob in ((.045, .004), (.52, .02)) if not FAR() else ():
        x = np.linspace(.10, .74, R(44, 10)); r.tube(S.at(row + wob * np.sin(x * 30), x, .010), .0115, 5, 'rope'); coil(r, S.at(row, .74, .012), S.normal(row, .74), -Z, .036, 1.8, .5, row) if f.LOD[0] > .2 else None
    return S


def shield(S):
    """A round shield of the same copper on the right flank, strapped over the flag: struck, split, sewn up with wire."""
    skin = right(joint(**CROUP)); c = np.array([-.545, .585, 1.765]); n = unit((-.90, .20, .36)); w = np.array([[.31, .20, .075, .10], [-.20, .16, .05, .055], [.02, -.27, .045, .07], [-.08, -.05, .03, .05]])

    def dent(x, y, z):
        for a, b, d, s in w:
            z = z - d * .6 * np.exp(-(((x - a) ** 2 + (y - b) ** 2) / s ** 2))
        k = np.exp(-(np.degrees(np.angle(np.exp(1j * (np.arctan2(y, x) - .56)))) / 7.) ** 2) * ss(.25, .36, np.hypot(x, y)); return x * (1 - .20 * k), y * (1 - .20 * k), z
    p = Part('shield', 'AR_Main', skin); p.hug = 0; p.rooted = True; prof = [(.352, -.040), (.372, -.030), (.374, -.014), (.360, -.008), (.345, -.018), (.29, .006), (.22, .022), (.155, .030), (.135, .030), (.128, .062), (.095, .092), (.045, .106), (0, .108)]; turned(p, c, n, prof, 40, 'shield', flat=True, warp=dent, kind='shield'); FAR() or turned(p, c - n * .010, n, [(.350, -.036), (.29, .0), (.16, .022), (0, .024)], 24, 'shield_in', flat=True, fine=.5, kind='wood')
    e1 = unit(Z - n * n[2]); e2 = np.cross(n, e1)
    for g in np.linspace(0, 2 * math.pi, 19)[:-1]:
        p.rivet(c + (e1 * math.cos(g) + e2 * math.sin(g)) * .325 - n * .006, n, .0105, .008, 6)
    for g in np.linspace(0, 2 * math.pi, 9)[:-1]:
        p.rivet(c + (e1 * math.cos(g) + e2 * math.sin(g)) * .146 + n * .029, n, .0085, .007, 6)
    a = Part('arrows', 'AR_Main', skin); a.rooted = True; a.hug = 0; arrow(a, c + e1 * .12 + e2 * -.17 + n * .0, c + e1 * .20 + e2 * -.13 + n * .36); arrow(a, c + e1 * -.17 + e2 * -.06, c + e1 * -.13 + e2 * -.10 + n * .15, feathers=False)
    h = Part('shield_strap', 'AR_Main', both(skin_flag)); h.hard = False; x = np.linspace(.14, .72, R(26, 6)); FAR() or h.strap(S.at(.36 + .10 * x, x, .008), S.normal(.36 + .10 * x, x), .046, .007, 'belt', width_fn=1 - .45 * ss(.66, .72, x)); coil(h, S.at(.432, .72, .012), S.normal(.432, .72), -Z, .044, 1.8, .5) if f.LOD[0] > .2 else None   # held by one more curl of the fleece


def tail(K):
    """The dock bound with copper wire like the grip of a sword; torn strips of the flag run down over the hair."""
    at = np.array([K.B[n][:3, 3] for n in TAIL]); by = lambda K, V: hair.along(TAIL, np.interp(V[:, 1] - .55 * V[:, 2], at[:, 1] - .55 * at[:, 2], np.arange(5)), range(5), K, .45); turns = 7; u = np.linspace(0, 1, max(12, R(turns * 9))); C = spline(np.array([(0, .815, 2.050), (0, .93, 2.005), (0, 1.03, 1.930), (0, 1.095, 1.835)]), len(u)); tan = unit(np.gradient(C, axis=0)); b = unit(np.cross(X, tan)); a = u * turns * 2 * math.pi; o = np.cos(a)[:, None] * X * 1.10 + np.sin(a)[:, None] * b
    p = Part('dock', 'AR_Main', by); p.hard = False; p.loose = True
    if f.LOD[0] > .4:
        p.sweep(C + o * lerp(.070, .098, u)[:, None], np.array([(-1, -.2), (0, .8), (1, -.2)]) * .030, 'wire', up=o, scale=np.full(len(u), .0205 / .030))
    else:
        p.tube(C[np.linspace(0, len(C) - 1, 4).astype(int)], .092, 6, 'wire')
    L = spline(np.array([(0, .985, 2.080), (0, 1.110, 2.035), (0, 1.215, 1.900), (0, 1.290, 1.700), (0, 1.325, 1.480), (0, 1.335, 1.250), (0, 1.325, 1.000), (0, 1.300, .800)]), 120)
    for k, (sx, ln, w, ph) in enumerate(((.050, .97, .150, 0.), (-.060, .78, .135, 2.), (.0, .58, .120, 4.))):
        u = np.linspace(0, 1, R(26, 6)); C = np.stack([np.interp(u * ln, np.linspace(0, 1, 120), L[:, j]) for j in range(3)], 1); C = C + X * (sx * (.4 + 1.5 * u) + .015 * np.sin(u * 8 + ph))[:, None] + Y * (.012 * k + .02 * np.sin(u * 6 + ph))[:, None]; p = Part(f'ribbon{k}', 'AR_Soft', by); p.hard = False; cloth_strip(p, C, np.stack([np.cos(1.0 * np.sin(u * 4.2 + ph)), np.sin(1.0 * np.sin(u * 4.2 + ph)), 0 * u], 1), w * lerp(.55, 1.15, ss(0, .4, u)), f'ribbon{k}', 5, .12, 1.2, ph, kind='end')


def crook(S):
    """The shepherd's crook, tucked under the shield's strap, leaning back: a long torn pennon and a bell fly from it."""
    skin = right(joint(**CROUP)); r = .150; low, top = np.array([-.405, .235, 1.500]), np.array([-.330, .800, 2.780]); d = unit(top - low); fwd = unit(np.array([0, -1., 0]) - d * -d[1]); a = np.radians(np.linspace(180, -75, 26)); hook = top + d * .02 + fwd * r + (fwd * np.cos(a)[:, None] + d * np.sin(a)[:, None] * 1.12) * (r * lerp(1, .80, np.linspace(0, 1, 26)))[:, None]
    P = spline(np.concatenate([low + (top - low) * np.array([0, .3, .62, .97])[:, None] + X * np.array([0, .012, -.010, 0])[:, None] + Y * np.array([0, -.012, .010, 0])[:, None], hook[2:]]), R(54, 12)); p = Part('crook', 'AR_Main', skin); p.rooted = True; p.hug = 0; u = np.linspace(0, 1, len(P)); p.tube(P, .0185, 7, 'wood', scale=1.05 - .28 * u ** 3 + .05 * np.sin(u * 31)); p.lathe(P[-1], unit(P[-1] - P[-2]), [(.014, -.01), (.021, .002), (.016, .016), (0, .022)], 8, 'bead_end')
    for q, n in ((.13, 6), (.47, 5), (.66, 7)):                                      # wound with the same wire as the fleece
        k = max(8, R(n * 8)); t = np.linspace(0, 1, k); c = low + (top - low) * (q + .075 * t)[:, None] + X * np.interp(q, [0, .3, .62, .97], [0, .012, -.010, 0]) + Y * np.interp(q, [0, .3, .62, .97], [0, -.012, .010, 0]); g = t * n * 2 * math.pi; e2 = np.cross(d, fwd); o = np.cos(g)[:, None] * fwd + np.sin(g)[:, None] * e2
        p.sweep(c + o * .020, np.array([(-1, -.2), (0, .8), (1, -.2)]) * .030, 'wire', up=o, scale=np.full(k, .0085 / .030)) if f.LOD[0] > .4 else None
    b = hook[-1] - Z * .115 + fwd * -.01; w = Part('crook_bell', 'AR_Main', lambda K, V: (lambda k: skin(K, V) * (1 - k) + K.one(V, tail_002=1) * k)((.2 * np.clip((hook[-3][2] - V[:, 2]) / (hook[-3][2] - b[2] - .045), 0, 1))[:, None])); w.hug = 0; w.rooted = True; w.tube(np.stack([hook[-3], lerp(hook[-3], b, .5), b + Z * .045]), .005, 4, 'cord'); turned(w, b, Z, [(.056, -.062), (.050, -.030), (.042, .015), (.022, .040), (0, .045)], 12, 'bellet', kind='copper')
    n, m = R(26, 7), R(8, 3); a, v = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, m + 1), indexing='ij'); at = low + (top - low) * lerp(.985, .565, v)[..., None]; h = 1.46; back = np.array([-.02, 1., 0]); G = at + back * (h * (a - .12 * a ** 2) * lerp(1, .80, v))[..., None] - Z * (.30 * a ** 1.45 + .05 * np.sin(a * 7.5) * a)[..., None] + Z * (v * .17 * a)[..., None] + X * (.085 * np.sin(a * 8.5 + v * 1.4) * a ** .7 - .34 * a ** 1.25 + .20 * (v - .5) * a)[..., None]
    wave = lambda K, V: (lambda k: skin(K, V) * (1 - k) + K.one(V, stream=1) * k)((ss(0, .60, (V[:, 1] - (low[1] + (V[:, 2] - low[2]) * d[1] / d[2])) / h))[:, None]); p = Part('pennon', 'AR_Soft', wave); p.hard = False; p.grid(G, 'pennon', size=(h, .58), uv=np.stack([a * h, v * .58], -1), kind='pennon')


def build(T, K, S):
    wild_hair.forelock = lambda *a, **k: None                # the brow has curls of copper instead
    horns(); face(T); NS, CS = fleece(T, K); ring = bell(CS); collar(T, K, CS, ring); S = flag(T); shield(S); crook(S); tail(K)
