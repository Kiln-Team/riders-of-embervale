"""What it wears: the thief's own leather, and over it the king's mantle, inside out; its left corner is thrown back and pinned with the king's own brooch."""
import math

import numpy as np

import forge as f
import tack
from armours.l3_head import knife, neck_at, crown
from armours.l3_lib import *

LEFT, RIGHT = 1, -1
flipx = np.array([-1., 1, 1])


def dag(q, pitch, sharp=.75):
    """0 at a tatter's tip, 1 in the notch between two."""
    k = np.abs((q / pitch) % 1 - .5) * 2; return k ** (1 / sharp)


def soft(name, mat='AR_Soft', skin=None, mirror=False, wings='cut', loose=False):
    p = Piece(name, mat, skin or skin_mantle, mirror=mirror); p.hard = False; p.loose = loose; p.wings = wings; return p


def side(p, P, isl, out, s, **k):
    """A sheet on the left (s = 1) or, mirrored, on the right (s = -1) only."""
    m = np.array([s, 1., 1.]); sheet(p, P * m, isl, out * m, **k)


def right(skin):
    """The weights of a piece that stands on the horse's right: the left ones with the sides exchanged."""
    import build

    def w(K, V):
        W = skin(K, V * flipx); return W[:, np.array([K.ix[build.swap(n)] for n in K.names])]
    return w


def collar(T):
    """The hood's short cape: it ends in feathers over breast and shoulder. Thin where the reins run."""
    # not too coarse from afar: on the pegasus whole faces are cut out round the wing's root, and large ones leave the neck bare
    n, m = 27, 91; t, th = np.linspace(0, 1, n), np.linspace(0, 178, m); low = lerp(10.5, 17, ss(70, 160, th)) + 7.5 * dag(th, 178 / 8.5, .8); I = lerp(35., low[None], t[:, None]); ax, tan, up = tack.neck_axis(T); g = lambda A: np.stack([np.interp(I, np.arange(60), A[:, k]) for k in range(3)], -1); O, U = g(ax), g(up); a = np.radians(th)[None]; D = U * np.cos(a)[..., None] + X * np.sin(a)[..., None]
    r = f.fillnan(np.array([[T.far(O[i, j], D[i, j], .75) for j in range(m)] for i in range(n)])); r[r > .60] = .60; b = f.blur(r, 10); b = np.maximum(b, r + .003); b = f.blur(b, 3); P = O + D * (b + .014 + .020 * np.exp(-(th / 40) ** 2)[None] + .016 * ss(.55, 1, t)[:, None] + .004 * np.sin(np.radians(th) * 17)[None] * t[:, None])[..., None]; S = f.Surf(P, out=D); p = soft('collar', 'AR_Main', lambda K, V: K.near(V, 24, ('neck_', 'spine_006', 'chest', 'breast_', 'shoulder_', 'upper_arm_L', 'upper_arm_R')), mirror=True); U, V = np.meshgrid(np.linspace(0, 1, segs(15, 8, 8, 6) + 1), np.linspace(0, 1, segs(68, 34, 32, 16) + 1), indexing='ij'); sheet(p, S.at(U, V), 'collar', S.normal(U, V), kind='collar'); return S


def before_wing(H, q):
    """The column that ends just before the pegasus's wing. armour_legend.cut takes whole faces out from 1.10 m forward on, and where a coarse cloth has a face reaching over that line the neck was bare for its whole width."""
    a = np.linspace(.18, .75, 120); z = -H.at(a[:, None], np.linspace(-.75, -.05, 8)[None].repeat(120, 0))[..., 1].min(1); a = a[z > 1.104]; return a[-1] if len(a) else q


def rows(top, low):
    """0 ... 1 along a panel, `top` rows down to the widest line at .32 and `low` below it."""
    return np.r_[np.linspace(0, .32, top + 1)[:-1], np.linspace(.32, 1, low + 1)]


def jack(T):
    """The thief's own armour: black leather, quilted, its hem cut into feathers."""
    J = Hang(T, .013, .020, hold=.005); hem = curve([0, .25, .45, .62, .80, .95, 1.45, 1.62, 1.85, 2.05, 2.20, 2.34], [1.27, 1.22, 1.12, 1.08, 1.18, 1.23, 1.24, 1.16, 1.04, 1.00, 1.05, 1.14]); q = np.linspace(0, 2.27, segs(168, 64, 36, 14) + 1); fine = f.LOD[0] > .9; i = 0 if fine else int(np.abs(q - (q1 := before_wing(J, .4))).argmin())
    if i:
        q[i] = q1
    low = tack.ZC - hem(q) - .055 * dag(q, .1135, .8); k = np.r_[np.linspace(-.93, 0, segs(10, 5, 5, 4) + 1)[:-1], np.linspace(0, 1, segs(10, 4, 3, 2) + 1)]; h = np.where(k[None] < 0, k[None], k[None] * low[:, None]); p = soft('jack', 'AR_Main', mirror=True); sheet(p, J.at(q[:, None], h), 'jack', J.out(q[:, None], h), kind='jack'); return J


_low = curve([.1, .30, .55, .80, 1.0, 1.4, 1.6, 1.85, 2.05, 2.20, 2.34], [1.14, 1.00, .93, 1.00, 1.16, 1.02, .90, .74, .62, .56, .60])


def hem(q):
    """How far below the widest line the mantle ends: tatters like feathers, longer behind."""
    return tack.ZC - _low(q) - .20 * dag(q + .03 * np.sin(q * 9), .185, .85) * (.78 + .22 * np.sin(q * 7))


def mantle(T, fold=True):
    """Black outside, crimson and ermine inside."""
    M = Hang(T, .040, .105, waves=.030, lift=lambda q, e: .06 * ss(1.70, 2.02, q) * ss(.25, .75, -e)); H = hem          # lift: room for the hocks

    def panel(isl, qa, qb, top, s, n, m=22, inside=.34):
        u, t = np.meshgrid(np.linspace(0, 1, segs(n, n * .42, n * .25, 6) + 1), np.linspace(0, 1, m + 1) if f.LOD[0] > .9 else rows(*at_level(0, (4, 6), (5, 3), (4, 2))), indexing='ij'); q0 = lerp(qa(t), qb(t), u)
        if f.LOD[0] < .9 and isl.startswith('front'):
            q1 = before_wing(M, .4); i = int(np.abs(q0.mean(1) - q1).argmin()); q0[i] = q1 if 0 < i < len(q0) - 1 else q0[i]
        lo = H(q0); h = lerp(top, 0, np.minimum(t / .32, 1)); h = np.where(t > .32, lo * ((t - .32) / .68), h); P, N = M.at(q0, h), M.out(q0, h); w = skin_mantle if s > 0 else right(skin_mantle); p = soft(isl, skin=w); side(p, P, isl, N, s, kind='mantle')
        if inside and not FAR():                                     # what one sees of its other side from below, when it swings and where it hangs away from the horse
            k = t[0] >= 1 - inside; p = soft(isl + '_in', skin=w); side(p, P[:, k] - N[:, k] * .006, isl + '_in', -N[:, k], s, kind='lining')
        return q0, h
    c = lambda xs, ys: curve(xs, ys)
    for s in (LEFT, RIGHT):
        panel('front_' + 'RL'[s > 0], c([0, .5, 1], [.17, .20, .24]) if s > 0 else c([0, .5, 1], [.10, .11, .15]), c([0, .32, .6, 1], [.655, .69, .76, .98]), -.92, s, 60)
    panel('rear_R', c([0, .32, 1], [1.495, 1.47, 1.42]), c([0, .5, 1], [2.27, 2.30, 2.31]), -.97, RIGHT, 66)
    if fold:
        F = c([0, .32, .7, 1], [1.50, 1.68, 1.95, 2.10]); panel('rear_L', F, c([0, .5, 1], [2.27, 2.30, 2.31]), -.97, LEFT, 44); revers(M, F, H)
    else:
        panel('rear_L', c([0, .32, 1], [1.495, 1.47, 1.42]), c([0, .5, 1], [2.27, 2.30, 2.31]), -.97, LEFT, 66)
    lapels(M, H); return M


def revers(M, F, H):
    """The thrown back corner: the fold runs from behind the saddle down to the hem, the loose point is pinned high on the haunch."""
    n, m = 45, 25; i = np.linspace(0, 1, n); t = lerp(.03, .93, i); fq = F(t); lo = H(fq); fh = np.where(t > .32, lo * ((t - .32) / .68), lerp(-.97, 0, np.minimum(t / .32, 1))); ec = f.spline(np.array([[fq[0], fh[0]], [1.86, -.56], [2.10, -.34], [2.16, -.10], [2.15, .24], [2.10, .48], [fq[-1], fh[-1]]]), n); j = np.linspace(0, 1, m)[None]; q = lerp(fq[:, None], ec[:, :1], j); h = lerp(fh[:, None], ec[:, 1:], j); d = .014 + .050 * np.sin(np.pi * np.clip(j * 1.02, 0, 1)) ** .7 * np.sin(np.pi * i)[:, None] ** .6 + .012 * np.sin(9 * i[:, None] + 5 * j) * j * (1 - j) * 4 + .012 * j; P = M.at(q, h, d); S = f.Surf(P, out=M.out(q, h))
    U, V = np.meshgrid(np.linspace(0, 1, segs(30, 16, 9, 6) + 1), np.linspace(0, 1, segs(16, 8, 5, 3) + 1), indexing='ij'); p = soft('revers', 'AR_Fine'); sheet(p, S.at(U, V), 'revers', S.normal(U, V), kind='velvet'); w = lambda K, V: skin_mantle(K, V); A = np.linspace(.0, 1, 90); fur(S.at(A, 0 * A + .955), S.normal(A, 0 * A + .955), .088, w, 'ermine_a', 84); a = np.linspace(0, 1, 60)
    if not FAR():
        roll = soft('fold', 'AR_Soft'); roll.tube(f.resample(S.at(a, 0 * a), R(26, 7)), .017, sides=7, island='fold')
    c, nn = S.at(.46, .955), S.normal(.46, .955); brooch(c + nn * .030, nn, w)


def fur(C, N, width, skin, isl, n, s=1, puff=.020, d=.004):
    """A band of ermine along the line C."""
    k = segs(n, n * .4, n * .2, 5); t = np.linspace(0, 1, k + 1); q = np.linspace(0, 1, len(C)); C, N = [np.stack([np.interp(t, q, A[:, i]) for i in range(3)], 1) for A in (C, N)]; N = unit(N); S = unit(np.cross(N, unit(np.gradient(C, axis=0)))); x = np.linspace(-1, 1, segs(7, 5, 3, 2)); puff = 0. if FAR() else puff; wob = 1 + (.07 * np.sin(t * 61) + .055 * np.sin(t * 143 + 1.) + .045 * np.sin(t * 97 + 4.))[:, None] * np.where(x[None] > 0, 1., np.cos(t * 40)[:, None] * .6 + .4); P = C[:, None] + S[:, None] * (x[None] * width / 2 * wob)[..., None] + N[:, None] * (d + puff * np.sqrt(np.maximum(1 - x ** 2, 0)))[None, :, None]; O = N[:, None] + S[:, None] * x[None, :, None]; p = soft(isl, 'AR_Main', skin if s > 0 else right(skin)); side(p, P, isl, O, s, kind='ermine')


def brooch(c, n, w):
    p = Bits('brooch', 'AR_Fine', w, rooted=True)
    if MID():
        return p.lathe(c, n, [(.060, 0), (0, .012)], seg=6, island='brooch', kind='gold', uvscale=.053)
    p.lathe(c, n, [(.058, -.012), (.060, .004), (.054, .011), (.044, .008), (.036, .015), (.030, .012)], seg=24, island='brooch', kind='gold'); p.lathe(c, n, [(.030, .008), (.027, .020), (.016, .029), (0, .032)], seg=12, island='ruby', kind='gem')


def lapels(M, H):
    """The two front edges turned out by a hand: ermine, wide on the left, a finger on the right. And along the slit behind, where the horse's tail comes through."""
    for s, q0, w in ((LEFT, .185, .105), (RIGHT, .115, .060)):
        t = np.linspace(0, 1, 60); q = q0 + .055 * t; h = np.where(t > .3, (H(q0 + .1) - .02) * (t - .3) / .7, lerp(-.92, 0, np.minimum(t / .3, 1))); fur(M.at(q, h, .006), M.out(q, h), w, skin_mantle, 'ermine_' + 'RL'[s > 0], 72, s)
    for s in (LEFT, RIGHT):
        t = np.linspace(0, 1, 60); q = 2.275 + .025 * t; h = np.where(t > .3, .86 * (t - .3) / .7, lerp(-.95, 0, np.minimum(t / .3, 1))); fur(M.at(q, h, .004), M.out(q, h), .055, skin_mantle, 'ermine_back', 60, s, puff=.015)


def train():
    """What everybody knows a magpie by: the long tail, cut in steps. The mantle's tails end in it; it lies over the horse's own and swings with it."""
    line_ = f.spline(np.array([[0, .66, 2.150], [0, .90, 2.150], [0, 1.16, 2.035], [0, 1.40, 1.800], [0, 1.58, 1.480], [0, 1.70, 1.130], [0, 1.80, .800]]), 80)

    def w(K, V):
        y = np.interp(((V[:, None] * [0, 1, 1] - line_[None]) ** 2).sum(-1).argmin(1) / 79., [0, .20, .42, .68, 1], [0, .15, 1, 2, 3]); J = (tack.skin_spine(K, V), K.one(V, tail_001=1), K.one(V, tail_002=1), K.one(V, tail_002=.45, tail_003=.55)); return sum(j * np.clip(1 - np.abs(y - i), 0, 1)[:, None] for i, j in enumerate(J))
    rings = Bits('train_rings', 'AR_Fine', w, loose=True)          # the king's arm rings, pushed over it: the first thing the player sees from the saddle's back
    for x, wide in ((.175, .020), (.245, .011), (.300, .015)):
        if FAR() and wide < .012:
            continue
        i = int(x * 79); T_ = unit(line_[i + 1] - line_[i - 1]); N = unit(np.cross(X, T_)); N = N * np.sign(N[2]); g = np.linspace(0, 2 * math.pi, max(10, R(34, 10)), endpoint=False); r = .115 + .22 * x; e = X * (np.cos(g) * r)[:, None] + N * (np.sin(g) * .046 - .018)[:, None]; o = unit(X * (np.cos(g) * .052)[:, None] + N * (np.sin(g) * r)[:, None]); rings.sweep(line_[i] + e, [(-wide * 1.5, .008), (wide * 1.5, .008)] if MID() else [(-wide, 0), (-wide, .006), (0, .010), (wide, .006), (wide, 0)], 'gold_band', up=o, closed=True)
        for k in range(0 if MID() else many(5, 3)):
            a = math.pi * (k + .5) / many(5, 3); rings.lathe(line_[i] + X * (math.cos(a) * r) + N * (math.sin(a) * .046 - .018) + N * .006, unit(X * math.cos(a) * .4 + N), [(.012, 0), (.011, .006), (0, .012)], seg=8, island=('ruby', 'pearl', 'sapphire')[k % 3], kind='gem')
    def lag(o):          # the outer plumes lift less than the middle one: at a gallop the tail opens like a fan instead of lying in the air like a board
        return lambda K, V: (lambda q: w(K, V) * (1 - q) + tack.skin_spine(K, V) * q)((.26 * (abs(o) / 5) * ss(1.15, 1.75, V[:, 1]))[:, None])
    p = Bits('train', 'AR_Main', w, loose=True); p.hard = False; n = (11, 9, 7, 5)[int(at_level(0, 1, 2, 3))]; shape = curve([0, .08, .45, .88, .96, 1], [.42, .62, .92, 1., .72, .12])
    for k in sorted(range(n), key=lambda k: -abs(k - (n - 1) / 2)):          # the outer ones lie lowest
        o = (k - (n - 1) / 2) * 10 / max(n - 1, 1); p.w = lag(o); L = 1 - .092 * abs(o); t = np.linspace(0, L, R(20, 5) + 1); C = np.stack([np.interp(t, np.linspace(0, 1, 80), line_[:, i]) for i in range(3)], 1); T_ = unit(np.gradient(C, axis=0)); N = np.cross(X, T_); N = N * np.sign(N[:, 2:3] + 1e-9); open_ = ss(.28, .66, t); C = C + X * (o * (.014 + .108 * t ** 1.3 + .026 * open_))[:, None] - N * (abs(o) * .011 + .15 * (abs(o) / 5) ** 1.5 * open_)[:, None] + N * (.010 * np.sin(4 * t + o))[:, None]; roll = np.radians(38 * o / 5) * (.25 + .75 * open_); S_ = X * np.cos(roll)[:, None] - N * np.sin(roll)[:, None]; N = N * np.cos(roll)[:, None] + X * np.sin(roll)[:, None]; v = np.linspace(-1, 1, 5 if f.LOD[0] > .4 else 3); W_ = (.054 + .012 * open_) * shape(np.linspace(0, 1, len(t)))
        P = C[:, None] + S_[:, None] * (v[None] * W_[:, None])[..., None] + N[:, None] * (.012 * (1 - v ** 2))[None, :, None]; uv = np.stack(np.broadcast_arrays(np.linspace(0, 1, len(t))[:, None] * 1.62, (v[None] + 1) / 2 * .108), -1)
        for s, d in ((1, 0.), (-1, .003))[:2 if f.LOD[0] > .9 else 1]:
            sheet(p, P - N[:, None] * d, 'train', N[:, None] * s, uv=uv, size=(1.62, .108), kind='plume')
