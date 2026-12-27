"""The Hushblade's head: a magpie's mask and beak of blued steel, a hood with holes for the ears and a long tail, the crest of throwing knives."""
import math

import numpy as np

import forge as f
import tack
from armours.l3_lib import *

POLL, HX, HN = tack.POLL, tack.HX, tack.HN
SK = tack.skin_skull
face = lambda l, n, x=0.: POLL + HX * np.asarray(l)[..., None] + HN * np.asarray(n)[..., None] + X * np.asarray(x + 0 * np.asarray(l))[..., None]          # l down the face, n out of the forehead, x to the left

# the upper beak, station by station down the face: ridge (n), half width (x) and lower edge (n)
_l = [.13, .16, .22, .30, .38, .46, .54, .61, .67, .74, .80, .85]
RIDGE = curve(_l, [.128, .143, .162, .172, .172, .163, .149, .129, .105, .075, .041, -.004]); HALF = curve(_l, [.034, .058, .088, .113, .108, .097, .085, .069, .054, .036, .018, .0]); EDGE = curve(_l, [.124, .118, .104, .062, .048, .046, .046, .042, .028, .010, -.007, -.016])


def mask(T):
    """The face plate from the poll to the beak's root, drawn up over the eyes."""
    l = np.linspace(.02, .315, 41); t = np.linspace(0, 1, 27); half = curve([.02, .07, .115, .150, .195, .25, .315], [30, 46, 54, 52, 56, 70, 82])(l); a = np.radians(half[:, None] * t[None]); O = np.repeat((POLL + HX * l[:, None])[:, None], 27, 1); D = np.sin(a)[..., None] * X + np.cos(a)[..., None] * HN
    S = f.Surf(f.raysurf(T, O, D, .013, 14, hold=.007, reach=.5), out=lambda q: q - O).moved(lambda U, V: .016 * np.exp(-((U - .36) / .16) ** 2) * ss(.35, .95, V) + .014 * np.exp(-((U - .50) / .12) ** 2) * ss(.78, 1, V) + .012 * np.clip(1 - V * 4, 0, 1) ** 1.3)
    p = Piece('mask', 'AR_Fine', SK, mirror=True); p.plate(S, seg_(22, 6, 5), R(12, 3), 'mask', thick=.005, lip=.012, edges='uV', kind='mask'); A = np.linspace(0, 1, 70); FAR() or p.tube(f.resample(S.at(A, 0 * A + 1), R(26, 7)), .0055, sides=5, island='rim'); return S


def beak():
    l = _l[0] + (_l[-1] - _l[0]) * np.linspace(0, 1, 61); a = np.linspace(0, 1, 25); g = np.radians(90 * a)[None]; w, c, e = HALF(l)[:, None], RIDGE(l)[:, None], EDGE(l)[:, None]; x = np.maximum(w, 0) * np.sin(g) ** 1.05; n = e + (c - e) * np.cos(g) ** 1.12 + .004 * np.exp(-((a[None] - .93) / .05) ** 2)
    P = face(np.repeat(l[:, None], 25, 1), n, 0.) + X * x[..., None]; S = f.Surf(P, out=lambda q: q - face(np.repeat(l[:, None], 25, 1), e - .03 + 0 * n, 0.)); p = Piece('beak', 'AR_Fine', SK, mirror=True); u = np.r_[np.linspace(0, .75, R(20, 5) + 1), np.linspace(.75, 1, R(12, 3) + 1)[1:]]; p.plate(S, 0, R(12, 3), 'beak', thick=.006, lip=.010, u=u, edges='uV', kind='beak')
    if FAR():
        return S
    # the root of the beak: a collar of small dark feathers that point down the beak, as a magpie has
    q = Bits('bristles', 'AR_Main', SK, mirror=True, rooted=True)
    for row, (l0, ln, cnt) in enumerate(((.165, .115, 6), (.135, .105, 6))):
        for i in range(many(cnt, 3)):
            v = (i + .5 * (row % 2) + .15) / cnt; b = np.array([l0 + .055 * v, 0]); t = np.linspace(0, 1, 9); lv = b[0] + ln * (1 - .25 * v) * t; uu = np.clip((lv - _l[0]) / (_l[-1] - _l[0]), 0, 1); C = S.at(uu, np.full(9, v * .92 + .02), .006 + .006 * row + .016 * t ** 2); N = S.normal(uu, np.full(9, v * .92 + .02)); blade(q, C, np.cross(N, np.gradient(C, axis=0)), .017, 'bristle', n=5, ridge=.5, back=False, cols=3)
    return S


def lower_beak(T):
    """On the jaw: it opens with every bite and snort."""
    l = np.linspace(.50, .69, 21); th = np.linspace(0, 88, 15); O = np.repeat(face(l, 0 * l - .075)[:, None], 15, 1); a = np.radians(th)[None]; D = np.repeat(-HN[None, None] * np.cos(a)[..., None] + X * np.sin(a)[..., None], 21, 0); P = f.raysurf(T, O, D, .011, 10, hold=.006, reach=.3); tip = face(.790, -.088); k = np.linspace(0, 1, 9)[1:, None, None]; end = P[-1][None]; ext = end + (tip - end) * k + (-HN * .012 * np.sin(np.pi * k)); P = np.concatenate([P, ext]); S = f.Surf(P, out=lambda q: q - face(.60, -.07))
    p = Piece('beak_low', 'AR_Fine', tack.skin_jaw, mirror=True); p.plate(S, R(14, 4), R(6, 2), 'beak_low', thick=.005, lip=.008, edges='uV', kind='beak')


def brow(T):
    """One line from the beak's edge over the eye and back under the hood: the bird looks angry. Its lower side glows a little at night. And a lid below the eye."""
    if FAR():
        return
    at = lambda *q: tack.head_at(T, *q)[0]; p = Piece('brow', 'AR_Fine', SK, mirror=True); p.rooted = True
    for isl, w, pts in (('brow', .019, ((.330, 58, .024), (.275, 58, .026), (.215, 60, .030), (.165, 62, .036), (.115, 72, .040), (.070, 86, .044))), ('lid', .010, ((.315, 84, .012), (.285, 96, .012), (.235, 104, .012), (.180, 104, .014), (.130, 98, .020)))):
        C = f.spline(np.array([at(*q) for q in pts]), 40); hc = POLL + np.outer((C - POLL) @ HX, HX); N = unit(C - hc); blade(p, C, np.cross(N, np.gradient(C, axis=0)), w, isl, shape=curve([0, .15, .5, .8, 1], [.05, .7, 1, .7, .0]), ridge=.9, n=16, kind='brow')


# ================================================================================================ the hood
Q = np.array([0, -1.50, 2.20])                             # the throat: the hood opens like a fan round it
EAR = np.array([.068, -1.588, 2.606]), unit(np.array([.063, -.051, .085]))


class Hood:
    def __init__(s, T, tall=1., A1=86.):
        n, m = 47, 41; u, th = np.linspace(0, 1, n), np.linspace(0, 178, m); a0 = -31 - 7 * np.exp(-(th / 15) ** 2) + 9 * ss(50, 110, th); al = lerp(a0[None], A1, u[:, None]); g, t = np.radians(al), np.radians(th)[None]; d = np.stack([0 * g, np.sin(g), np.cos(g)], -1); O = Q + d * np.interp(al, [-38, 10, 45, 65, 86], [.20, .22, .25, .30, .38])[..., None]; D = d * np.cos(t)[..., None] + X * np.sin(t)[..., None]
        r = np.array([[T.first(O[i, j], D[i, j], .6) for j in range(m)] for i in range(n)]); r[(r < .05) | (r > .46)] = np.nan; r = f.fillnan(r); b = f.blur(r, 14)
        for _ in range(3):
            b = f.blur(np.maximum(b, r + .004), 4)
        T_ = np.repeat(th[None], n, 0); rim = ss(-8, -31, al); off = .020 + rim * (.062 * np.exp(-(T_ / 36) ** 2) + .034 * ss(20, 70, T_)) + tall * .190 * np.exp(-((al - 29) / 14) ** 2) * np.exp(-(T_ / 34) ** 2) + .022 * np.exp(-((al - 30) / 22) ** 2) * ss(30, 80, T_) * ss(170, 120, T_) + .006 * np.sin(al * .33 + .05 * T_) * ss(20, 60, T_) * (1 - rim)
        s.P = O + D * (b + off)[..., None]; s.S = f.Surf(s.P, out=D); s.al, s.th, s.a0, s.A1 = al, th, a0, A1

    def at(s, al, th, d=0.):
        a0 = np.interp(th, s.th, s.a0); u = (np.asarray(al, float) - a0) / (s.A1 - a0); v = np.asarray(th, float) / 178; return s.S.at(u, v, d), s.S.normal(u, v)

    def skin(s, K, V):
        a = np.degrees(np.arctan2(V[:, 1] - Q[1], V[:, 2] - Q[2])); k = ss(2, 34, a)[:, None]; near = K.near(V, 24, ('neck_', 'skull', 'head', 'spine_006')); return K.one(V, skull=1) * (1 - k) + near * k

    def make(s):
        n, m = seg_(34, 8, 7), seg_(26, 7, 6); U, V = np.meshgrid(np.linspace(0, 1, n + 1), np.linspace(0, 1, m + 1), indexing='ij'); P, N = s.S.at(U, V), s.S.normal(U, V); c = (P[1:, 1:] + P[:-1, :-1] + P[1:, :-1] + P[:-1, 1:]) / 4; w = c - EAR[0]; along = w @ EAR[1]; dist = np.linalg.norm(w - along[..., None] * EAR[1], axis=-1); keep = (dist > .046) | (along < -.08) | (along > .2)
        p = Piece('hood', 'AR_Main', s.skin, mirror=True); p.hard = False; sheet(p, P, 'hood', N, keep=keep, kind='hood'); A = np.linspace(0, 1, 60)
        if FAR():
            return
        p.tube(f.resample(s.S.at(0 * A, A), R(30, 8)), .0085, sides=6, island='piping')
        ear = c[~keep].mean(0) if (~keep).any() else EAR[0]; torus(p, ear + EAR[1] * .006, EAR[1], .050, .0075, 'piping', seg=16, sides=5)
        # inside, as far as one can look in: dark cloth a finger under it
        k = np.linspace(0, .30, R(9, 3)); U, V = np.meshgrid(k, np.linspace(0, 1, m + 1), indexing='ij'); q = Piece('hood_in', 'AR_Main', s.skin, mirror=True); q.hard = False; sheet(q, s.S.at(U, V, -.007), 'hood_in', -s.S.normal(U, V), kind='hood_in')

    def tail(s, crown):
        """The hood's peak runs out into a long bag of cloth that falls over to the left; somebody has pulled a crown over it and tied a knot."""
        top, n = s.at(42., 0.); print('HOOD TOP', np.round(top, 3).tolist()) if f.LOD[0] > .9 else None; w = lambda K, V: (lambda k, j: K.one(V, skull=1) * (1 - k) + (K.one(V, neck_002=1) * (1 - j) + K.one(V, hang_neck=1) * j) * k)(ss(.03, .13, V[:, 0])[:, None], ss(2.56, 2.44, V[:, 2])[:, None]); p = Piece('hood_tail', 'AR_Main', w); p.hard = False; p.loose = True
        C = f.spline(np.array([top - n * .110, top - n * .020, top + [.014, .070, -.004], top + [.062, .120, -.060], top + [.122, .134, -.160], top + [.174, .130, -.285], top + [.222, .118, -.420], top + [.268, .106, -.560], top + [.292, .100, -.690]]), 80); m = seg_(44, 9, 8); t = np.linspace(0, 1, m + 1); P = np.stack([np.interp(t, np.linspace(0, 1, 80), C[:, i]) for i in range(3)], 1); T_ = unit(np.gradient(P, axis=0)); up = np.zeros_like(P); a = X.copy()
        for i in range(m + 1):
            a = unit(a - T_[i] * (a @ T_[i])); up[i] = a
        side_ = np.cross(T_, up); tw = 5.2 * ss(.24, 1., t)[:, None]; up, side_ = up * np.cos(tw) + side_ * np.sin(tw), side_ * np.cos(tw) - up * np.sin(tw); r = np.interp(t, [0, .08, .15, .20, .235, .27, .36, .55, .74, .80, .86, .97, 1], [.112, .106, .080, .046, .034, .050, .047, .043, .038, .030, .054, .072, .058]); g = np.linspace(0, 2 * math.pi, seg_(20, 6, 5) + 1); e = up[:, None] * (np.cos(g)[None] * np.interp(t, [0, .2, .4, .8, 1], [.80, .90, .40, .42, .14])[:, None])[..., None] + side_[:, None] * np.sin(g)[None, :, None]; fold = 1 + (.055 * np.sin(3 * g[None] + 7 * t[:, None]) + .10 * np.sin(5 * g[None] + 4 * t[:, None]) * ss(.02, .16, t)[:, None] * ss(.40, .26, t)[:, None] + .12 * np.sin(g[None] + 21 * t[:, None]) * ss(.25, .4, t)[:, None]); sheet(p, P[:, None] + e * (r[:, None] * fold)[..., None], 'hood_tail', e, kind='hood')
        k = C[int(.80 * 79)]; tip = k + Z * .055 + X * .004, unit(np.array([.34, -.22, .92]))
        if FAR():
            return crown(*tip)
        u_ = int(.235 * 79); [torus(p, C[u_ + d], unit(C[u_ + 1] - C[u_ - 1]), .037, .0085, 'piping', seg=14, sides=5) for d in (0, 1)]; torus(p, k, [.15, .1, .98], .028, .016, 'knot', seg=12, sides=6); torus(p, k - Z * .022, [-.5, .3, .8], .024, .015, 'knot', seg=10, sides=6); crown(*tip)


def neck_at(T, i, th=0.):
    ax, tan, up = tack.neck_axis(T); g = lambda A: np.stack([np.interp(i, np.arange(60), A[:, k]) for k in range(3)], -1); c, u = g(ax), g(up); d = u * math.cos(math.radians(th)) + X * math.sin(math.radians(th)); return c + d * T.first(c, d, .6), d, g(tan)


def crest(T, hood, count=9, L0=.41, gone=3):
    """Throwing knives, cut like feathers, in a strap down the crest. One place is empty: that knife sticks in the haunch (l3_cloak.py: wanted). The ones next to the rider are short and stand up, or a rearing horse drives them into them."""
    for k in range(count):          # each one a solid of its own: the strap between them bends with the neck
        p = Bits(f'crest_{k}', 'AR_Fine', rooted=True); q = Bits(f'crest_loop_{k}', 'AR_Main', rooted=True)
        i = lerp(43, 12, k / (count - 1)); c, u, t = neck_at(T, i); c = c + u * .020; w = tack.skin_crinet(int(np.clip(round((i - 13) / 8), 0, 5))); q.w = p.w = w; d = unit(u * .86 + Y * (.36, .40, .42, .48, .52)[min(k, 4)]); MID() or q.lathe(c - u * .012, unit(u + Y * .25), [(.030, 0), (.031, .020), (.024, .034), (.016, .036)], seg=10, island='loop')
        if k == gone:
            continue
        L = L0 * (1 - .34 * k / (count - 1)) * (1. if k % 2 == 0 else .84) * (.66, .80, .64, .9, 1.)[min(k, 4)]; knife(p, c + u * .004, d, unit(np.cross(d, X)), L, bend=.05)


def knife(p, c, d, n, L, w=.028, bend=0., handle=False, flat=False):
    """From c along d, its flat side to `n`x`d`: seen from the side the whole blade shows. With a handle and a ring at the other end if it isn't in a loop. flat: it lies on something, nobody sees its other side from afar."""
    if MID():          # two flat quads are a blade from here
        n = unit(n); w = w * (.6 + .4 * L / .33); t = np.array([0, .5, .9])[:, None]; return sheet(p, (c + d * (L * t) + n * (bend * t ** 2))[:, None] + n * (np.array([-1, 1.])[None] * w * np.array([.5, 1, .3])[:, None])[..., None], 'knife', np.cross(d, n), kind='knife')
    t = np.linspace(0, 1, 15)[:, None]; C = c + d * (L * t) + np.cross(d, np.cross(n, d)) * 0 + unit(n) * (bend * t ** 2); blade(p, C, unit(np.cross(np.cross(d, n), d)) if False else unit(n), w * (.6 + .4 * L / .33), 'knife', shape=KNIFE, ridge=.34, n=12, back=not flat or f.LOD[0] > .9, kind='knife')
    if handle:
        p.tube(c - d * np.linspace(-.005, .085, 6)[:, None], .0085, sides=6, island='grip'); f.LOD[0] > .9 and torus(p, c - d * .104, np.cross(d, unit(n)), .019, .0045, 'ring_steel', seg=14, sides=5)


def crown(c, up, r=.104):
    """Somebody's crown. It hangs in the cloth and swings with it: armour_float.py, hang_neck."""
    w = on(hang_neck=1.); p = Bits('crown', 'AR_Fine', w, loose=True); up = unit(up); a = unit(np.cross(up, X * .3 + Y)); b = np.cross(up, a); n = R(48, 12)
    if MID():          # a gold band with eight points
        th = np.linspace(0, 2 * math.pi, 17); d = a * np.cos(th)[:, None] + b * np.sin(th)[:, None]; h = np.where(np.arange(17) % 4 == 0, .115, np.where(np.arange(17) % 2 == 0, .085, .040)); return sheet(p, np.stack([c + d * r, c + up * h[:, None] + d * (r * (1.03 + 1.2 * h))[:, None]], 1), 'crown', d[:, None], uv=np.stack(np.broadcast_arrays((th * r)[:, None], np.array([[.004, .045]])), -1), kind='gold')
    th = np.linspace(0, 2 * math.pi, n + 1); d = a * np.cos(th)[:, None] + b * np.sin(th)[:, None]
    prof = [(.0, 1.), (.0, 1.06), (.007, 1.07), (.012, 1.02), (.030, 1.03), (.035, 1.08), (.042, 1.07), (.042, 1.0)]; P = np.stack([c + up * h + d * (r * k) for h, k in prof], 1); sheet(p, P, 'crown', d[:, None], kind='gold'); sheet(p, np.stack([c + d * (r * .985), c + up * .042 + d * (r * .985)], 1), 'crown_in', -d[:, None], kind='gold')
    for k in range(8):
        g = 2 * math.pi * k / 8; e = a * math.cos(g) + b * math.sin(g); big = k % 2 == 0; L = .078 if big else .046; t = np.linspace(0, 1, 9)[:, None]; C = c + up * (.038 + L * t) + e * (r * (1.03 + .16 * t ** 1.5)); blade(p, C, np.cross(up, e), .026 if big else .016, 'crown_leaf', shape=curve([0, .25, .55, .8, 1], [.9, .55, 1, .6, .05]), ridge=.5, n=7, kind='gold'); p.lathe(C[-1], unit(up + e * .2), [(.004, -.004), (.0095, .004), (.008, .013), (0, .017)], seg=8, island='pearl' if big else 'gold_ball', kind='pearl' if big else 'gold')
        p.lathe(c + up * .021 + e * (r * 1.03), e, [(.0095, 0), (.008, .005), (0, .007)], seg=8, island='ruby' if k % 2 else 'sapphire', kind='gem')
