"""Shroudgrown Barding, for horse and pegasus. Two went into the Shroud, a horse and its knight. The Shroud grew them back together and didn't know whose parts were whose:
the ribs have closed round the horse from outside, between them the knight's hand reaches out of its breast and still holds his lantern, half his visor has become half its face, and his helm looks out behind the saddle.
Shapes: l4_shapes.py (roots, ribs, shelves, caps, fog) and l4_knight.py (helm, hand, lantern, shield). Pictures: l4_paint.py."""
import numpy as np

import armour_wings as aw
import forge as f
import hair
import tack
import wild_hair
from armours.l4_fans import relief
from armours.l4_shapes import *
from armours import l4_knight as knight

MANE = 'none'
PX = {'soft': 2048}
G = lambda s, k: dict(glow=f'armour/l4_{s}_glow', strength=k)
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/l4_main', normal='armour/l4_main_n', orm='armour/l4_main_orm', **G('main', 2.)),
                'AR_Fine': dict(kind='opaque', albedo='armour/l4_fine', normal='armour/l4_fine_n', orm='armour/l4_fine_orm', **G('fine', 2.)),
                'AR_Soft': dict(kind='dithered', albedo='armour/l4_soft', roughness=.95, **G('soft', 1.)),
                'WH_Steel': dict(albedo='metal_albedo', normal='metal_normal', orm='metal_orm', tint='#7d8a8c'), 'WH_Leather': dict(albedo='leather_albedo', normal='leather_normal', orm='leather_orm', tint='#59636e'),
                'WH_Feather': dict(albedo='armour/l4_feather', glow='armour/l4_feather_glow', strength=1.2)}}
LIGHTS = [dict(at='hang_throat', offset=(0, -.32, .08), colour='#ff9a4a', radius=4.5, brightness=.24)]          # one light: the lantern behind the ribs
TAIL = [f'tail_00{k}' for k in range(1, 6)]
SKULL = stiff(skull=1)
NECKS = .75          # how much hand and lantern go with the foot of the neck instead of the breast; measured against the coat in idle_graze: 0 all of it in the neck, .75 least, 1 the hand in the breast
NECK = lambda K, V: K.near(V, 14, ('neck_', 'spine_006', 'head', 'skull'))


# ------------------------------------------------------------------------------------------------ the chest
class Chest:
    """The surface round breast and shoulders: u 0 (the middle in front) .. 1 (112 degrees round to the left), v 0 (over the shoulder) .. 1 (the breast's lower edge)."""
    SPAN = 112

    def __init__(s, T):
        n, m = 45, 29; phi = np.linspace(0, s.SPAN, n); t = np.linspace(0, 1, m); top = curve([0, 15, 35, 60, 85, 112], [1.79, 1.82, 1.90, 1.98, 2.02, 2.03])(phi); bot = curve([0, 15, 35, 60, 85, 112], [1.44, 1.45, 1.47, 1.51, 1.57, 1.62])(phi)
        O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = lerp(top[:, None], bot[:, None], t[None]); a = np.radians(phi); D = np.repeat(np.stack([np.sin(a), -np.cos(a), 0 * a], -1)[:, None], m, 1); s.S = f.Surf(f.raysurf(T, O, D, 0., 14, hold=.004, convex=True), out=lambda q: q - np.array([0, tack.CF, 1.6]))

    def at(s, phi, v, d=0.):
        phi, v = np.broadcast_arrays(np.asarray(phi, float), np.asarray(v, float)); u = np.abs(phi) / s.SPAN; P, N = s.S.at(u, v), s.S.normal(u, v); P = P + N * np.asarray(d, float)[..., None]; k = np.where(phi < 0, -1., 1.)[..., None] * [1, 0, 0] + [0, 1, 1]; return P * k, N * k


def chest(T, K, C):
    # the dark skin under the ribs, its cracks glow
    p = f.Part('inner', 'AR_Main', tack.skin_peytral, mirror=True); p.wings = 'cut'; S = f.Surf(C.S.P + C.S.normals() * (.020 + .024 * ss(.55, 1., np.linspace(0, 1, C.S.P.shape[1])) * ss(1., .55, np.linspace(0, 1, C.S.P.shape[0]))[:, None])[..., None], out=lambda q: q - np.array([0, tack.CF, 1.6])); p.plate(S, R(26, 5), R(12, 3), 'inner', thick=.006, lip=.016, edges='UvV', kind='inner')
    # the knot behind the ribs, split from within; the hand comes out of it
    h, n = C.at(3, .34, .004); p = f.Part('heart', 'AR_Main', as_at(tack.skin_peytral, h)); p.rooted = True; p.hug = 0.; p.lathe(h - n * .02, n, [(.118, 0), (.122, .022), (.108, .052), (.074, .076), (.034, .088), (0, .091)], seg=20, island='heart', uvscale=.15)
    # four ribs: from under the withers round the shoulder, a finger's breadth of dark between them; in front they stand off, spread like the fingers of an open hand and leave a clear opening for the lantern. On the pegasus they come out from under the wing's root
    front, back, low, fan = (.17, .43, .69, .95), (.00, .19, .39, .62), (.50, .68, .81, .94), (.050, .016, -.012, -.040)
    for peg in (0, 1):
        for k in range(4):
            for side in (1, -1):
                g = np.random.default_rng(40 + 7 * k + (side < 0)); end = 94 if peg else (103, 102, 101, 97)[k]; near = (27, 22, 22, 26)[k] + (2 if (k + (side < 0)) % 2 else -1); phi = np.linspace(end, near, 34); u = (phi - near) / (end - near); v = lerp(front[k], (low if peg else back)[k], ss(.05, .95, u)) + .010 * np.sin(u * 5 + g.uniform(0, 6)); stand = (.025 - .030 * ss(.78, 1, u) if peg else .040) + (.175 - .012 * abs(k - 2)) * ss(.78, .14, u) + (.004 if peg else .018) * np.sin(np.pi * u) - (.030 if k == 0 else 0) * ss(.5, 0, u)
                P, N = C.at(phi * side, v, stand); tip = ss(.24, 0, u)[:, None]; P = P + np.array([0, -.030, .0]) * tip ** 2 - X * (P[:, :1] * .30) * tip ** 2 + Z * (fan[k] * ss(.55, 0, u))[:, None]; end_ = lambda t: (1 + .16 * np.exp(-((t - .72) / .07) ** 2)) * (1 - .93 * ss(.76, 1, t) ** 1.25); w = lambda t, k=k: 1.16 * (.044 + .012 * np.sin(np.pi * t)) * (1 - .10 * ss(.45, .85, t)) * end_(t) * (1.04 - .04 * abs(k - 1)); th = lambda t: 1.16 * (.021 + .006 * np.sin(np.pi * t)) * end_(t)
                W = breathing(side, P[10]); p = f.Part(f'rib{k}{"R" if side < 0 else "L"}{"p" if peg else ""}', 'AR_Main', W); p.wings = 'only' if peg else True; p.rooted = True; p.room = .012; Q, S2, U2 = blade(p, P, N, w, th, f'rib{k}', curl=.25 * side)
                if f.LOD[0] < .45 or (peg and k in (1, 2)):          # on the pegasus the folded wing lies close over the two in the middle
                    continue
                # up close: a thin root winds round each rib, and small shelves sit on its back
                e = Bits(f'vine{k}{"R" if side < 0 else "L"}{"p" if peg else ""}', 'AR_Main', w=W); e.wings = p.wings; e.rooted = True; m = len(Q); x = np.linspace(.42 if peg else .10, (.80 if peg else .60) + .06 * g.uniform(-1, 1), 22); i = x * (m - 1); at = lambda A: np.stack([np.interp(i, np.arange(m), A[:, q]) for q in range(3)], 1); a = 2 * np.pi * ((2.1 + .5 * g.uniform(-1, 1)) * x + g.uniform()); root(e, at(Q) + at(S2) * (np.cos(a) * (w(x) / 2 + .004))[:, None] + at(U2) * (np.sin(a) * (th(x) + .004))[:, None], [.0085, .0075, .003], 'twig', sides=6, step=.022, seed=300 + k)
                for j in range(3 if f.LOD[0] > .9 else 0):
                    x = (.46 if peg else .30) + .12 * j + .05 * g.uniform(-1, 1); i = int(x * (m - 1)); shelf(e, Q[i] + U2[i] * th(x) * .8, unit(U2[i] + S2[i] * (-.7 if S2[i][2] < 0 else .7)), unit(Z + U2[i] * .2), .072 - .012 * j, .044 - .007 * j, f'shelf{"BAC"[j]}', seed=320 + 5 * k + j)
    # the root they grow from, below the throat, and thin ones that hold everything together
    p = Bits('breastroot', 'AR_Main'); p.rooted = True; p.hug = 0.
    for i, (a0, v0, a1, v1, r, s) in enumerate(((-3, -.02, 4, .30, .026, 1), (4, .72, -2, 1.05, .024, 2), (-14, .02, -40, .55, .015, 3), (17, .05, 48, .62, .016, 4), (-24, .98, -70, .70, .015, 5), (26, 1.0, 66, .72, .015, 6))[:at_level(6, 6, 6, 2)]):
        t = np.linspace(0, 1, 6); P, N = C.at(lerp(a0, a1, t) + 5 * np.sin(t * 7 + s), np.clip(lerp(v0, v1, t) + .03 * np.sin(t * 9 + s), 0, 1), .030 + .012 * np.sin(np.pi * t)); p.w = as_at(tack.skin_peytral if P[2, 0] > 0 else side_skin(tack.skin_peytral, -1), P[2]); root(p, P, [r, r * .85, r * .35], sides=8, seed=60 + i, isl='wrap')


def breathing(side, q):
    """A rib is part of the breast plate; towards its tip the horse's breath takes over what the plate has from the spine and the chest. The shoulder's share stays, so ribs and plate never part."""
    base = as_at(side_skin(tack.skin_peytral, side), q); j = 'breath_L' if side > 0 else 'breath_R'

    def w(K, V):
        W = np.array(base(K, V), float); k = ss(-.72, -1.12, np.asarray(V)[:, 1])[:, None]; core = [K.ix['spine_006'], K.ix['chest']]; give = W[:, core] * k
        W[:, core] -= give; W[:, K.ix[j]] += give.sum(1); return W
    return w


def held(T, K, C):
    """What lives in the breast: a gauntlet reaches out from between the ribs and holds the lantern. When the horse grazes, its neck comes down in front of the breast and there is no room left; so arm, hand and lantern give way with the neck by the share NECKS and hang down between the forelegs, while the roots round the arm stay on the breast plate."""
    H = np.array([0, -1.436, 1.782]); c, n = C.at(3, .34, .010); plate = as_at(tack.skin_peytral, c); give = lambda K, V: plate(K, V) * (1 - NECKS) + K.one(V, neck_001=1) * NECKS; wrist = H + np.array([.010, .098, -.012]); d = unit(H - wrist); G = Bits('fist', 'AR_Fine', w=give); G.rooted = True; q = np.stack([c - n * .028, c, lerp(c, wrist, .45) + Z * .012, wrist + d * .012]); q = f.resample(f.spline(q, 9), 7); _, s, u = frames(q, Z); g = loft(G, q, s, u, np.linspace(.062, .046, 7), np.linspace(.058, .040, 7), 'fore', n=20, kind='steel'); lip(G, g[-1], None, .0045)
    e = np.stack([wrist - d * .030, wrist - d * .012, wrist + d * .010]); _, s, u = frames(e, Z); g = loft(G, e, s, u, [.068, .056, .044], [.060, .049, .037], 'cuff', n=18, kind='steel'); lip(G, g[0], None, .005); knight.hand(G, wrist, H, d, k=1.08); knight.lantern(H, give, stiff(hang_breast=1 - NECKS, hang_throat=NECKS), k=1.15, up=.035)
    p = Bits('grip', 'AR_Main', w=plate); p.rooted = True; p.hug = 0.          # roots that let him through and no further
    for i, (a, r, far) in enumerate(((20, .019, .80), (95, .016, .62), (165, .018, .74), (235, .015, .55), (300, .017, .86))[:at_level(5, 5, 3, 0)]):
        a = rad(a); o = X * np.cos(a) + Z * np.sin(a); a2 = a + .7; o2 = X * np.cos(a2) + Z * np.sin(a2); root(p, [c + o * .150 - n * .012, c + o * .100 + n * .016, c + (o + o2) * .036 + n * .055, lerp(c, wrist, far) + o2 * .058], [r * 1.25, r, r * .75, r * .3], sides=8, seed=200 + i, isl='wrap')


def side_skin(skin, side):
    import build
    return skin if side > 0 else lambda K, V: skin(K, V * [-1, 1, 1])[:, [K.ix[build.swap(n)] for n in K.names]]


def shoulders(T, K, C):
    """Big shelves where a pegasus has its wings (the horse), small ones below the wing's root (the pegasus)."""
    for side, rows in ((1, ((83, .10, .43, .27, 0), (76, .36, .38, .22, 1), (88, .55, .29, .17, 2))), (-1, ((82, .08, .40, .25, 1), (86, .36, .42, .25, 0), (76, .60, .27, .16, 2)))):
        for i, (phi, v, w, d, k) in enumerate(rows):
            c, n = C.at(phi * side, v, .012); p = f.Part(f'shelf{i}{"L" if side > 0 else "R"}', 'AR_Main', as_at(side_skin(tack.skin_peytral, side), c)); p.wings = True; p.rooted = True; p.hug = 0.; shelf(p, c - n * .02, n + [0, .10, .16], Z - n * .1 + Y * .10 * (i - 1), w, d, f'shelf{"ABC"[k]}', seed=11 * i + (side < 0) * 5)
        for i, (phi, v, w, d, k) in enumerate(((60, .66, .26, .15, 1), (74, .84, .20, .12, 2))):
            c, n = C.at((phi + 6 * (side < 0)) * side, v, .012); p = f.Part(f'pshelf{i}{"L" if side > 0 else "R"}', 'AR_Main', as_at(side_skin(tack.skin_peytral, side), c)); p.wings = 'only'; p.rooted = True; p.hug = 0.; shelf(p, c - n * .02, n + [0, 0, .1], Z, w, d, f'shelf{"ABC"[k]}', seed=31 * i + (side < 0) * 5)


# ------------------------------------------------------------------------------------------------ the head
def mask(T, K):
    """The sleek head: one close mask from just above the nostrils over brow and cheekbones to the neck. Left half his visor: dark old steel with its pivot, its breaths and a ledge over the eye. Right half shell that has grown on from there. Between them a jagged crack with the light in it, and small roots that hold the two together like stitches. Nothing stands on it."""
    at = lambda l, th, d: tack.head_at(T, l, th, d)[0]; L0, L1 = -.055, .562; half = lambda l: np.interp(l, [-.06, .0, .04, .075, .10, .13, .155, .18, .235, .285, .305, .335, .38, .43, .47, .50, .53, .562], [13, 18, 32, 50, 70, 84, 78, 54, 49, 53, 74, 90, 94, 90, 81, 68, 50, 32]); seam = lambda l: np.interp(l, [-.055, .03, .085, .16, .215, .30, .37, .45, .51, .562], [0, 8, -5, 11, -2, 10, -4, 7, -3, 1]); n, m = 73, 23
    def surf(lo, hi, off, prof=None):
        a, b = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m), indexing='ij'); l = lerp(L0, L1, a) - .045 * ss(.80, 1, a) * b ** 2; O = tack.POLL + tack.HX * l[..., None]; th = rad(lerp(lo(l), hi(l), b)); D = np.sin(th)[..., None] * X + np.cos(th)[..., None] * tack.HN; S = f.Surf(f.raysurf(T, O, D, off, 7, hold=.004, reach=.5), out=lambda q: q - O); return S.moved(prof) if prof else S
    ends = lambda u: ss(0, .08, u) * ss(1, .92, u); eye = lambda u: np.exp(-((lerp(L0, L1, u) - .232) / .062) ** 2)
    S = surf(lambda l: seam(l) + 5., half, .008, lambda u, v: .004 + .005 * np.exp(-(v / .10) ** 2) + .0045 * np.abs(np.sin(np.pi * v * 4.)) ** .6 * ends(u) * ss(1, .85, v) + .017 * np.exp(-((v - .90) / .10) ** 2) * eye(u) + .005 * ss(.90, 1, v) + .006 * ss(.93, 1, u)); p = f.Part('visor', 'AR_Fine', SKULL); p.plate(S, R(56, 6), R(22, 3), 'visor', thick=.004, lip=.012, edges='uUvV', kind='visor')
    c = at(.108, 66, .014); d = unit(c - (tack.POLL + tack.HX * .108)); p = Bits('pivot', 'AR_Fine', w=SKULL); p.rooted = True; p.lathe(c - d * .004, d, [(.030, 0), (.031, .004), (.027, .007), (.024, .006), (.015, .010), (.012, .016), (0, .019)], seg=20, island='pivot', uvscale=.08)          # what his visor turned on
    grown = lambda u, v: (u * 4 + .30 * v ** 2) % 1          # four shells, each lying over the next
    S = surf(lambda l: seam(l) - 5., lambda l: -half(l), .008, lambda u, v: .003 + .004 * np.exp(-(v / .10) ** 2) + .0125 * grown(u, v) ** 1.6 * ss(1.02, .93, grown(u, v)) + .010 * ss(.80, 1, v) * eye(u) + .003 * np.sin(np.pi * v * 5) * ends(u)); p = f.Part('mask', 'AR_Main', SKULL); p.plate(S, R(80, 6), R(20, 3), 'mask', thick=.005, lip=.012, edges='uUvV', kind='mask')
    S = surf(lambda l: seam(l) - 6.5, lambda l: seam(l) + 6.5, .0105); p = f.Part('seam', 'AR_Main', SKULL); p.plate(S, R(56, 6), 1, 'seam', thick=.002, lip=.004, edges='', kind='seam')
    p = Bits('stitches', 'AR_Main', w=SKULL); p.rooted = True
    for i, (l, dl, a0, a1, r) in enumerate(((.045, .014, -26, 17, .0075), (.125, -.012, -22, 15, .0065), (.200, .018, -24, 21, .0080), (.283, -.010, -19, 17, .0060), (.350, .015, -24, 18, .0075), (.425, -.012, -21, 16, .0060), (.485, .010, -18, 14, .0050))[:at_level(7, 5, 0, 0)]):
        q = np.linspace(0, 1, 5); root(p, [at(l + dl * (x - .5) * 2, seam(l) + lerp(a0, a1, x), .0165 + .011 * np.sin(np.pi * x) - .006 * x ** 4) for x in q], [r * .8, r * 1.1, r, r * .8, r * .3], 'twig', sides=7, step=.012, seed=340 + i)
    # the lower rim of his eye slit: the horse looks out of it
    l = np.linspace(.140, .318, 22); q = np.clip((l - .140) / .178, 0, 1); th = lerp(74, 104, np.sin(np.pi * q) ** .55); A = [tack.head_at(T, x, y, .013) for x, y in zip(l, th)]; P = np.array([a[0] for a in A]); c = tack.POLL + tack.HX * l[:, None]; p = f.Part('eyerim', 'AR_Fine', SKULL); p.rooted = True; blade(p, f.spline(P, 40), unit(P - c)[np.linspace(0, 21, 40).round().astype(int)], lambda t: .014 + .012 * np.sin(np.pi * t), .0060, 'eyerim')
    # flat roots, from the mask back along the neck
    def nk(i, deg, d):
        c, u, _ = wild_hair.crest(T, i); e = u * np.cos(rad(deg)) + X * np.sin(rad(deg)); return c + e * (T.far(c, e, .7) + d)
    go = lambda K, V: (lambda k: K.one(V, skull=1) * (1 - k) + NECK(K, V) * k)(ss(-1.60, -1.47, np.asarray(V)[:, 1])[:, None]); p = Bits('flow', 'AR_Main', w=go, hard=False); p.rooted = True; lie = lambda l, th: .020 if abs(th) < half(l) - 2 else .013
    for i, (h, nn, r) in enumerate(((((.42, -40), (.33, -40), (.235, -40), (.15, -44), (.085, -62), (.035, -76)), ((55, -66), (46, -58), (36, -47)), .0125), (((.455, -66), (.37, -72), (.315, -54), (.25, -46), (.165, -47), (.10, -68), (.05, -88)), ((56, -84), (47, -78), (39, -66)), .0105), (((.345, -88), (.315, -99), (.25, -112), (.17, -110), (.10, -101), (.045, -100)), ((57, -100), (50, -98), (43, -88)), .0115),
                                    (((.185, 38), (.13, 45), (.08, 64), (.035, 78)), ((55, 68), (46, 60), (37, 48)), .0125), (((.12, 108), (.08, 98), (.04, 96)), ((57, 96), (49, 92), (42, 80)), .0105))[:at_level(5, 5, 5, 2)]):
        root(p, [at(a, b, lie(a, b)) for a, b in h] + [nk(a, b, .016) for a, b in nn], [r * .35, r * .9, r, r * 1.15, r * 1.1, r * .4], 'bark', sides=8, seed=80 + i)


# ------------------------------------------------------------------------------------------------ neck and mane
def mane(T, K):
    at = lambda i: wild_hair.crest(T, i); top = lambda i: (lambda C, U, t: (C + U * T.first(C, U, .7), U, t))(*at(i))
    p = f.Part('crest', 'AR_Main', NECK); p.hard = False; p.rooted = True; Q = [top(i)[0] + top(i)[1] * .012 for i in np.linspace(-1, 58, 9)]; root(p, Q, [.040, .040, .034, .030, .030], sides=10, seed=8)
    p = Bits('plates', 'AR_Main', hard=False, rooted=True); n = 9          # shelves that stand along the crest like plates on an old creature
    for j in range(n):
        i = lerp(7, 52, j / (n - 1)); c, U, t = top(i); s = 1 if j % 2 else -1; w = (.17, .28, .33, .34, .31, .27, .22, .17, .12)[j]; out = unit(U * .62 - t * .95 + X * s * .36); p.w = as_at(NECK, c); shelf(p, c - U * (.006 if j else -.010), out, unit(X * s + U * .25), w, w * .74, f'shelf{"ABCAB"[j % 5]}', seed=50 + j, dome=.13, span=88)
    # the mane of fog
    H = hair.Hair(K); g = np.random.default_rng(17); seg = R(9, 3); q = at_level(1., .80, .55, .30); m = 0; p = Bits('fogmane', 'AR_Soft')
    for side, layers in ((1, ((10, .60, 12, .042), (4, .52, 10, .078))), (-1, ((10, .56, 12, .038), (4, .46, 9, .070)))):
        for deg, long, count, lift in layers[:2 if f.LOD[0] > .2 else 1]:
            count = max(4, int(count * q))
            for j in range(count):
                i = lerp(6, 63, (j + g.uniform(.15, .85)) / count); C, U, t = at(i); a = rad(deg) * side; d = U * np.cos(a) + X * np.sin(a); r = T.far(C, d, .7)
                if not np.isfinite(r):
                    continue
                back = g.uniform(.10, .55); low = ss(26, 6, i); ln = long * (1 - .72 * low) * g.uniform(.82, 1.15); P, N = H.drape(T, C + d * (r + .002), U * .45 + X * side * .85 - t * back, ln, seg, lambda u, low=low: .004 + (lift + .030 * low) * ss(0, .5, u), g=.34, wind=(side * .10, .22, 0)); s = np.linspace(0, 1, seg + 1); W = wild_hair.weights(K, P, s, i); lie = (.65 * ss(-.94, -.74, P[:, 1]) * ss(.12, .26, np.abs(P[:, 0])) * ss(.2, .6, s))[:, None]; P = P + X * side * .025 * lie; W = W * (1 - lie) + K.near(P, 14) * lie; N = N * .6 + X * side * .5 + U * .2
                cols = 3 if f.LOD[0] > .45 else 2; p.w = lambda K, V, W=W, cols=cols: np.repeat(W, cols, 0); wd = .185 * min(at_level(1.9, 1.9, 2.1, 2.8), 12 / count) * g.uniform(.85, 1.2); card(p, f'fog{g.integers(4)}', P, N, lambda t, wd=wd: wd * (.72 + .45 * np.sin(np.pi * np.clip(t * .8 + .1, 0, 1))), cup=.22, flip=g.random() < .5)


# ------------------------------------------------------------------------------------------------ behind the saddle
def croup(T, K):
    zc = lambda y, x=.002: T.full.far((x, y, tack.ZC), (0, 0, 1)) + tack.ZC; SP = tack.skin_spine
    p = Bits('spineroot', 'AR_Main', w=as_at(SP, [0, .5, 2.1])); p.rooted = True; p.hug = 0.; root(p, [[x, y, zc(y) + .022] for x, y in ((.0, .20), (.015, .32), (-.01, .46), (.01, .60), (.0, .715))], [.034, .044, .050, .040, .020], sides=10, seed=12)
    # over the haunch as a surface: s along the side, e up in degrees or down in metres
    n = 33; s = np.linspace(1.50, 2.235, n); up = np.linspace(1, 0, 13); dn = np.linspace(0, 1, 13)[1:]; hem = -.36 - .045 * np.sin(s * 19) - .03 * np.sin(s * 47 + 1); E = np.concatenate([86. * up[None] * np.ones((n, 1)), hem[:, None] * dn[None]], 1); V0 = tack.shell(T, s, E, .020 + at_level(0, .002, .010, .022), smooth=6, hold=.008, flare=.030); y, phi = tack.frame(s); Hd = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1); hang = np.clip(-E / .36, 0, 1); V = V0 + Hd[:, None] * (hang ** 1.2 * (.014 * np.sin(s * 2 * np.pi / .16 + .8 * np.sin(s * 9)))[:, None])[..., None]
    S = f.Surf(V, out=lambda q: q - np.array([0, .4, 1.6])); base = f.Surf(V0, out=lambda q: q - np.array([0, .4, 1.6])); u_, v_ = np.linspace(0, 1, R(26, 6) + 1), np.linspace(0, 1, R(15, 4) + 1); UU, VV = np.meshgrid(u_, v_, indexing='ij'); P = S.at(UU, VV); p = f.Part('veil', 'AR_Soft', tack.skin_cloth, mirror=True); p.grid(P, 'veil', flip=p._flip(P, S.normal(UU, VV)), size=(.80, .92), kind='veil', uv=np.stack([UU * .80, VV * .92], -1), fixed=True)
    # roots down the haunches: the left ones hold the shield, the right ones run free
    on = lambda u, v, d: base.at(u, v, d); go = lambda pts, d, side: np.array([on(u, v, h) * [side, 1, 1] for (u, v), h in zip(pts, np.broadcast_to(d, len(pts)))]); skin = lambda side: side_skin(tack.skin_crupper(1), side)
    for side, rows in ((-1, (((.10, .02), (.08, .25), (.16, .46), (.13, .70)), ((.42, .0), (.46, .22), (.40, .44), (.48, .62), (.45, .73)), ((.80, .02), (.84, .24), (.78, .45), (.86, .62)))), (1, (((.06, .02), (.03, .24), (.08, .44), (.02, .60)), ((.92, .02), (.95, .24), (.90, .46), (.96, .66))))):
        for i, pts in enumerate(rows):
            Q = go(pts, np.linspace(.032, .018, len(pts)), side); q = Bits(f'haunch{i}{"L" if side > 0 else "R"}', 'AR_Main', w=half_stiff(side_skin(tack.skin_cloth, side), Q[len(Q) // 2])); q.rooted = True; q.hug = 0.; root(q, Q, [.034, .030, .022, .008], sides=9, seed=90 + i + 5 * (side < 0)); k = len(Q) // 2; e = go([(pts[k][0] + .14, pts[k][1] + .16)], .026, side)[0]; root(q, [Q[k - 1], Q[k] * .5 + Q[k - 1] * .3 + e * .2, e], [.018, .014, .005], sides=6, seed=95 + i)
    for i, (u, v, w, d, k) in enumerate(((.34, .16, .32, .19, 0), (.52, .30, .27, .16, 1), (.36, .36, .22, .13, 2), (.60, .46, .19, .12, 0), (.44, .55, .15, .09, 1), (.66, .60, .11, .07, 2))):          # the shelves gather on the right haunch
        c = on(u, v, .0) * [-1, 1, 1]; n = base.normal(np.array(u), np.array(v)) * [-1, 1, 1]; q = f.Part(f'rump{i}', 'AR_Main', as_at(skin(-1), [-.4, .5, 1.70])); q.rooted = True; q.hug = 0.; shelf(q, c + n * .004, n + Z * .10, Z - n * .15 + Y * .12 * (i % 3 - 1), w, d, f'shelf{"ABC"[k]}', seed=70 + i)
    knight.shield(T, stiffly(tack.skin_crupper(1), [.42, .52, 1.66]))
    foot = under([[.13 * np.sin(a), .475 + .13 * np.cos(a), zc(.475 + .13 * np.cos(a), .13 * np.sin(a))] for a in np.linspace(0, 2 * np.pi, 13)[:-1]]); knight.helm(zc, foot)
    p = Bits('helmroots', 'AR_Main', w=foot, hard=True); p.rooted = True; p.hug = 0.
    for i, (a, up_, r) in enumerate(((35, .16, .020), (100, .24, .018), (200, .20, .022), (290, .30, .017), (335, .10, .015))):          # what holds the helm
        a = rad(a); c = np.array(knight.HELM) + [0, 0, -.02]; out = np.array([np.sin(a), np.cos(a), 0]); root(p, [c + out * .24 - Z * .03, c + out * .175 + Z * .0, c + out * .150 + Z * up_ * .5 + X * .02, c + np.array([np.sin(a + .4), np.cos(a + .4), 0]) * .135 + Z * up_], [r * 1.2, r, r * .7, r * .25], sides=7, seed=30 + i)


stiffly = as_at


def half_stiff(skin, q, k=.5):
    """A petrified root on a skin that bends: by the share k one stiff piece, as the skin hangs at q, for the rest the skin's own. So it bends half as much and still doesn't sink in."""
    return lambda K, V: as_at(skin, q)(K, V) * k + skin(K, V) * (1 - k)


def under(P):
    """A whole piece goes with the coat it stands on: the mean of the coat's weights at the points P."""
    P = np.asarray(P, float); return lambda K, V: np.repeat(K.near(P, 8, ('spine_',)).mean(0, keepdims=True), len(V), 0)


def garden(T, K):
    """The lantern caps grow round what is left of him, on the right behind the saddle."""
    zc = lambda y, x: T.full.far((x, y, tack.ZC), (0, 0, 1)) + tack.ZC; p = Bits('caps', 'AR_Main', w=as_at(tack.skin_spine, [0, .5, 2.1])); p.rooted = True; p.hug = 0.
    for x, y, dx, dy, up_, r, h in ((-.215, .56, -.055, .05, .265, .080, .120), (-.165, .655, .005, .055, .190, .060, .092), (-.275, .50, -.085, -.015, .170, .050, .078), (-.245, .665, -.05, .06, .115, .036, .056), (-.12, .72, .02, .05, .100, .030, .046)):
        b = np.array([x, y, zc(y, x) - .01]); e = b + [dx, dy, up_]; cap(p, [b, b + (e - b) * [.35, .35, .55], e], r, h, stem=.007 + r * .05, tilt=unit(unit([dx, dy, up_]) * .5 + Z))


def flankskin(K, V):
    """Along the barrel: the breast plate's weights in front, the barrel's own in the middle; behind, the skin's own, because at a gallop the thigh comes forward under these roots."""
    V = np.asarray(V, float); y = V[:, 1]; W = K.near(V, 12, tack.RIB); b = ss(.02, .20, y)[:, None]; a = ss(-.34, -.50, y)[:, None]; W = W * (1 - b) + K.near(V, 12) * b; return W * (1 - a) + tack.chest_mix(K, V[:, 0]) * a


def flank(T, K):
    """What binds breast and croup: roots have grown back from the ribs, low along the barrel under the rider's boots, up into the veil; from the lowest of them hangs the fog. Nothing here stands off."""
    def on(y, a, d):
        o = np.array([0, y, 1.55]); e = np.array([np.sin(rad(a)), 0, -np.cos(rad(a))]); r = T.far(o, e, .8); return o + e * ((r if np.isfinite(r) else .42) + d)
    p = Bits('flankroots', 'AR_Main', mirror=True, w=flankskin, hard=False); p.rooted = True; p.hug = 0.; low = ((-.53, 97), (-.43, 70), (-.30, 50), (-.12, 42), (.06, 43), (.22, 56), (.34, 74), (.44, 90)); line_ = f.spline([on(y, a, .016) for y, a in low], 60)
    root(p, line_, [.020, .024, .022, .021, .024, .022, .012], sides=9, seed=400)
    for i, (pts, r) in enumerate(((((-.52, 88), (-.42, 60), (-.28, 41), (-.10, 33), (.09, 36), (.20, 47)), .013), (((-.50, 104), (-.40, 80), (-.28, 60), (-.16, 47)), .015), (((.02, 40), (.15, 60), (.24, 80), (.33, 98)), .014), (((.16, 50), (.27, 58), (.36, 62), (.43, 72)), .011))[:at_level(4, 4, 3, 0)]):
        root(p, [on(y, a, .012 + .004 * (j % 2)) for j, (y, a) in enumerate(pts)], [r, r * 1.1, r * .8, r * .25], sides=7, seed=401 + i)
    if f.LOD[0] > .45:                                     # one more, thin, winds round the thick one
        t = np.linspace(.08, .92, 40); i = t * 59; Q = np.stack([np.interp(i, np.arange(60), line_[:, q]) for q in range(3)], 1); _, S2, U2 = frames(Q, Z); a = 2 * np.pi * 4.6 * t; root(p, Q + S2 * (np.cos(a) * .024)[:, None] + U2 * (np.sin(a) * .024)[:, None], [.008, .009, .004], 'twig', sides=6, step=.022, seed=410)
    for i, (y, a, w, d, k) in enumerate(((-.47, 78, .12, .045, 1), (-.33, 55, .08, .035, 2), (.24, 60, .14, .065, 0), (.31, 71, .10, .050, 1), (.17, 49, .08, .040, 2))[:at_level(5, 4, 2, 0)]):          # small shelves where the roots part
        c = on(y, a, .014); n = unit(c - np.array([0, y, 1.55])); shelf(p, c, unit(n * .8 + Z * .5), unit(Z - n * .3), w, d, f'shelf{"ABC"[k]}', seed=420 + i)
    g = np.random.default_rng(29); p = Bits('flankfog', 'AR_Soft', mirror=True); n = at_level(13, 10, 6, 4); seg = R(6, 2)
    for j in range(n):
        x = lerp(.10, .86, (j + g.uniform(.2, .8)) / n); c = np.array([np.interp(x * 59, np.arange(60), line_[:, q]) for q in range(3)]); s = np.linspace(0, 1, seg + 1); ln = g.uniform(.20, .31); out = unit([c[0], 0, -.12]); P = c + (out * .045)[None] * (s ** 1.3)[:, None] - Z * (ln * s)[:, None] + Y * (.05 * s ** 2)[:, None]
        k = (ss(0, .6, s) * .55)[:, None]; q = ss(.25, -.35, c[1]); W = np.repeat(flankskin(K, c[None]), seg + 1, 0) * (1 - k) + K.one(P, skirt_fl=q + 1e-6, skirt_rl=1 - q + 1e-6) * k; cols = 3 if f.LOD[0] > .45 else 2; p.w = lambda K, V, W=W, cols=cols: np.repeat(W, cols, 0); wd = .15 * min(2.2, 13 / n); card(p, f'fog{g.integers(4)}', P, out, lambda t, wd=wd: wd * (1.05 - .30 * t), cup=.12, flip=g.random() < .5, v0=.22)


def hems(T, K, C):
    """Fog that falls from the breast's lower edge, and a tail that ends in fog."""
    g = np.random.default_rng(23); p = Bits('foghem', 'AR_Soft', mirror=True); seg = R(6, 2); n = at_level(9, 7, 5, 3); dice = [(g.uniform(.2, .8), g.uniform(.34, .50), g.integers(4), g.random()) for _ in range(9)]     # thrown for all levels alike
    for j in range(n):
        phi = lerp(4, 88, (j + dice[j][0]) / n); c, nr = C.at(phi, .90, .012); s = np.linspace(0, 1, seg + 1); ln = dice[j][1] * (1 - .25 * ss(50, 88, phi)); P = c + (nr * .13 + X * .04)[None] * (s ** 1.2)[:, None] - Z * (ln * s)[:, None] + Y * (.05 * s ** 2)[:, None]
        k = ss(0, .5, s) * .85; W = tack.skin_peytral(K, P) * (1 - k)[:, None] if hasattr(K, 'near') else None; q = ss(.02, .22, abs(c[0])) * .5 + .5; W = W + K.one(P, skirt_fl=q, skirt_fr=1 - q + 1e-6) * k[:, None]; cols = 3 if f.LOD[0] > .45 else 2; p.w = lambda K, V, W=W, cols=cols: np.repeat(W, cols, 0); wd = .19 * min(2., 9 / n); card(p, f'fog{dice[j][2]}', P, nr, lambda t, wd=wd: wd * (1.05 - .35 * t), cup=.12, flip=dice[j][3] < .5, v0=.25)
    # the tail's fog lies round the hair like a sleeve, always a little outside the locks (their ellipse: hair.tail). Flat strips cut through the locks and tore in jags, just where the rider looks
    c = f.spline(hair.TAIL, 81); s_ = np.linspace(0, 1, 81); tan = unit(np.gradient(c, axis=0)); B = np.cross(X, tan); B = B * np.sign(B[40, 1]); at = lambda A, x: np.stack([np.interp(x, s_, A[:, k]) for k in range(3)], 1)
    rx = curve([0, .12, .26, .45, .65, .85, 1], [.040, .060, .084, .112, .122, .110, .085]); ry = curve([0, .12, .26, .45, .65, .85, 1], [.030, .046, .062, .084, .094, .088, .070])
    p = Bits('fogtail', 'AR_Soft'); n = at_level(11, 11, 8, 6); seg = R(10, 3); cols = at_level(5, 5, 3, 2); lift = at_level(0, .012, .030, .036)     # the same strands at every level, or the tail turns dark where the level changes; coarser hair has wider locks, so the fog lies further out
    for j in range(n):
        a = 2.1 * math.sin(2.4 * j) if j else 0; t = np.linspace(0, 1, seg + 1); s0 = g.uniform(.12, .50); s = np.linspace(s0, s0 + g.uniform(.50, .70), seg + 1); far = lerp(.92, 1.24, ss(0, .16, t)); more = (.012 + lift) * ss(0, .16, t) + .0035 * j * ss(0, .3, t) + .05 * ss(.45, 1, t)
        r = rx(np.minimum(s, 1)) * far + more, ry(np.minimum(s, 1)) * far + more; half = np.minimum(.10 * min(1.9, 11 / n) * lerp(.12, 1, ss(0, .28, t)) * (.6 + .6 * t) / np.maximum(r[0], .05), at_level(1.1, 1.1, .9, .6)); u = np.linspace(-1, 1, cols); th = a + half[:, None] * u[None]
        C = at(c, np.minimum(s, 1)) + (c[-1] - c[-9])[None] * (10 * np.maximum(s - 1, 0))[:, None]; b = at(B, np.minimum(s, 1)); G = C[:, None] + X * (r[0][:, None] * np.sin(th))[..., None] + b[:, None] * (r[1][:, None] * np.cos(th))[..., None]
        W = hair.tail_weights(K, np.minimum(s, 1.)); p.w = lambda K, V, W=W, cols=cols: np.repeat(W, cols, 0); uv = np.stack([np.broadcast_to(FOG[0] / 2 * (1 + u * (.98 if g.random() < .5 else -.98)), G.shape[:2]), np.repeat((FOG[1] * t)[:, None], cols, 1)], -1); p.grid(G, f'fog{g.integers(4)}', uv=uv, size=FOG, kind='fog', fixed=True, flip=C)


def every(*steps):
    """All steps run even if one fails, so that one try on the Mac shows every mistake."""
    import traceback; bad = []
    for name, step in steps:
        try:
            step()
        except Exception:
            bad.append(name); print('FAILED STEP', name); traceback.print_exc()
    if bad:
        raise RuntimeError('these steps failed: ' + ', '.join(bad))


def build(T, K, S):
    C = Chest(T)
    every(('chest', lambda: chest(T, K, C)), ('shoulders', lambda: shoulders(T, K, C)), ('mask', lambda: mask(T, K)), ('held', lambda: held(T, K, C)), ('garden', lambda: garden(T, K)), ('mane', lambda: mane(T, K)), ('croup', lambda: croup(T, K)), ('flank', lambda: flank(T, K)), ('hems', lambda: hems(T, K, C)))


# ------------------------------------------------------------------------------------------------ the pegasus's wings
def build_wings(T, K, S, W):
    every(('wings', lambda: wings(T, K, S, W)))


def wings(T, K, S, W):
    """The left wing. A root has grown along the arm; at the wrist it lets go of its fingers, and they run out along the feathers. Behind them the wing ends in fog."""
    for name, u0, u1, joint, a0, a1 in (('up', .22, W.ELBOW - .07, 'arm', -.20, .24), ('fore', W.ELBOW + .07, W.WRIST - .08, 'forearm', -.24, .40), ('hand', W.WRIST + .08, W.END - .02, 'hand', -.24, .32)):
        s = W.surf(u0, u1, a0, a1, off=.008, n=(61, 31)).moved(lambda u, v, name=name: relief('wing_' + name, u, v)); p = f.Part('wing_' + name, 'AR_Main', W.on(joint), mirror=True); p.plate(s, R(44 if name == 'fore' else 28, 4), R(16, 3), 'wing_' + name, thick=.005, lip=.012, kind='wing', size=dict(up=(.60, .26), fore=(.96, .28), hand=(.48, .19))[name])          # fixed sizes: measured on the coarser wing of a coarser level they come out a little different, and then the whole picture is laid out differently there
        q = Bits(f'wingroot_{name}', 'AR_Main', mirror=True, w=W.on(joint)); q.rooted = True; us = np.linspace(u0 - .03, u1 + .03, 9); P, N = W.edge(us, dict(up=.006, fore=.014, hand=.020)[name]); r = dict(up=.022, fore=.027, hand=.025)[name]; root(q, P, [r, r * 1.1, r * .9, r * .8], sides=9, seed=len(name)); x = np.linspace(0, 1, 14); us = lerp(u0, u1, x); P, N = W.edge(us, dict(up=.008, fore=.016, hand=.020)[name]); w = 2 * np.pi * (1.6 * x + .2); _, S2, U2 = frames(P, N); f.LOD[0] > .2 and root(q, P + S2 * (np.cos(w) * r)[:, None] + U2 * (np.sin(w) * r)[:, None], [r * .45, r * .4, r * .22], sides=6, seed=9 + len(name))
    for joint, size in (('elbow', .12), ('wrist', .15))[:at_level(2, 2, 2, 0)]:
        c, along, up, ahead = W.at(joint); u = {'elbow': W.ELBOW, 'wrist': W.WRIST}[joint]; s = W.surf(u - .01, u + .01, .10, .14, off=.030); q, n = s.at(.5, .5), s.normal(.5, .5); e = Bits('knot_' + joint, 'AR_Main', mirror=True, w=W.on(joint)); e.rooted = True; e.lathe(q - n * .02, n, [(size * .50, 0), (size * .52, .02), (size * .44, .045), (size * .25, .062), (0, .068)], seg=16, island='knot', uvscale=.12)
        for i, a in enumerate((20, 140, 250)):
            d = along * np.cos(rad(a)) + ahead * np.sin(rad(a)); shelf(e, q - n * .012 + d * size * .22, unit(d + n * .25), n, size * (1.05 - .15 * i), size * .50, 'shelfD', seed=120 + i)
    # fingers of root along the great feathers, and fog where the feathers end
    fl = aw.G.flights(); nm = lambda j: aw.G.NAME(j, 'L')
    for i in at_level((10, 8, 6, 4, 2), (10, 8, 6, 4, 2), (10, 8, 6, 4, 2), (10, 6, 2)):
        q = W.feather(i); t = np.linspace(-.04, .60 - .03 * (10 - i) / 2, 7); P = q['root'] + q['along'] * (t * q['length'])[:, None] + q['up'] * (.016 + .004 * np.sin(t * 9))[:, None] + q['forward'] * (.006 * np.sin(t * 14 + i))[:, None]; e = Bits(f'finger{i}', 'AR_Main', mirror=True, w=W.on(f'primary{i:02d}')); e.rooted = True; e.hard = False; root(e, P, [.017, .013, .010, .003], 'bark', sides=6, seed=130 + i)
    g = np.random.default_rng(31); p = Bits('wingfog', 'AR_Soft', mirror=True); seg = R(5, 2)
    for q in fl:
        if q['kind'] == 'T' or (q['kind'] == 'S' and q['i'] % at_level(2, 2, 2, 4)):
            continue
        base, al, up, fw = aw.B(q['base']), aw.B(q['F'][:, 0]), aw.B(q['F'][:, 1]), aw.B(q['F'][:, 2]); tipj = nm(f"P{q['i'] + 1}t") if q['kind'] == 'P' and aw.G.NAME(f"P{q['i'] + 1}t", 'L') in W.J else None
        for lay in range(2 if q['kind'] == 'P' and f.LOD[0] > .45 else 1):
            t = np.linspace(.50 + .1 * lay, 1.30 + .12 * g.uniform(0, 1), seg + 1); P = base + al * (t * q['L'])[:, None] + up * ((.014 if lay == 0 else -.014) + .03 * np.maximum(t - 1, 0) * g.uniform(-1, 1))[:, None] + fw * (.02 * g.uniform(-1, 1) - .06 * np.maximum(t - .9, 0))[:, None]
            J = {nm(k): v for k, v in q['ctl'].items()} if not tipj else {tipj: 1.}; p.w = lambda K, V, J=J: K.one(V, **J); card(p, f'fog{g.integers(4)}', P, up, lambda t, wd=(.17 if q['kind'] == 'P' else .24) * at_level(1, 1, 1, 1.5): wd * (.03 + .97 * ss(0, .40, t)), cup=.05, flip=g.random() < .5, v0=.05)
