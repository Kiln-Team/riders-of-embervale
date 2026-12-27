"""Frostfang, tier 5: something tore this armour open, and winter grew the missing half back.
The horse's right is whole: split black steel, an antler of bone. Its left is the wound: what broke there has grown again as violet crystal, wilder than it was."""
import math
import os

import numpy as np

import forge as f
import hair
import horse
import tack
import wild_hair
from build import swap as build_swap, tree as build_tree
from armours import t5_shapes as sh
from armours.t5_shapes import *
from armours import t5_head
from armours.t5_head import HEAD, SLEEK, head

MANE = 'none'
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/t5_main', normal='armour/t5_main_n', orm='armour/t5_main_orm', glow='armour/t5_main_glow', strength=2.),
                'AR_Soft': dict(kind='dithered', albedo='armour/t5_soft', roughness=.9),
                'WH_Eye': dict(kind='opaque', albedo='armour/t5_eye', roughness=.08, glow='armour/t5_eye', strength=1.6),
                'WH_Leather': dict(kind='opaque', albedo='leather_albedo', tint='#5d6675', orm='leather_orm', normal='leather_normal'), 'WH_Brass': dict(albedo='metal_albedo', tint='#8d7a5c', orm='metal_orm', normal='metal_normal'), 'WH_Steel': dict(albedo='metal_albedo', tint='#5c6270', orm='metal_orm', normal='metal_normal')}}
AIR = bool(os.environ.get('NOWINGS'))          # built for a pegasus: what stands where the wings grow is left off, and the wound with its claw sits further forward, on the breast


def wing_place(P):
    """Does any of these points lie where a pegasus's wings grow (CONTRACT.md, chapter 3)?"""
    P = np.asarray(P, float); return bool(((np.abs(P[:, 0]) > .13) & (P[:, 1] > -1.04) & (P[:, 1] < -.53) & (P[:, 2] > np.interp(-P[:, 1], (.55, .66, .76, .86, .95, 1.03), (1.76, 1.77, 1.79, 1.82, 1.85, 1.88)) - .02) & (P[:, 2] < 2.10)).any())


def on_head(T, name, pts, w, h, seed, isl=None, fn=tack.skin_skull, side=1, skew=0., rows=8):
    """A blade that follows the head: pts = (l, degrees, off the coat) from root to point; w, h = half width and keel along it."""
    P = [head(T, l, th * side, o) for l, th, o in pts]; q = spline(np.array([p for p, _ in P]), rows); N = spline(np.array([v for _, v in P]), rows); t = np.linspace(0, 1, rows); w, h = [np.interp(t, np.linspace(0, 1, len(x)), x) for x in (w, h)]; p = piece(name, fn, HEAD); blade(p, q, N, w * (1 + skew * side), w * (1 - skew * side), h, seed, isl); return q, N


# ================================================================================================ the head: a snarling wolf, laid together from blades
def mask(T):
    # the plate beneath, close to the skin
    l = np.linspace(-.04, .60, R(19, 6)); t = np.linspace(-1, 1, R(12, 4) + 1); hw = f.curve([-.04, .04, .10, .16, .22, .28, .33, .42, .50, .56, .60], [20, 30, 44, 50, 47, 60, 80, 80, 62, 40, 22])(l); G = np.zeros((len(l), len(t), 3)); g = dice(4)
    for i, a in enumerate(l):
        for j, b in enumerate(t):
            G[i, j] = head(T, a, b * hw[i], .012 + .006 * g.random())[0]
    facets(piece('mask', tack.skin_skull, HEAD, hug=1., room=.012), G, 'mask', 1, out=lambda q: q - (tack.POLL + tack.HX * .28 - tack.HN * .02), kind='steel')
    # the long keel of the snout, forehead to nose, and the wolf's nose at its end
    on_head(T, 'snout', [(-.07, 0, .022), (.07, 0, .044), (.19, 0, .062), (.29, 0, .040), (.42, 0, .036), (.54, 0, .040), (.655, 0, .034)], [.004, .040, .058, .032, .032, .040, .020], [.006, .026, .032, .022, .020, .024, .012], 11, 'snout', rows=12)
    q = piece('nose', tack.skin_skull, HEAD); c, v = head(T, .652, 0, .022); G = np.array([[c + tack.HX * x + X * y + tack.HN * z for y, z in ((-w, -.022), (-w * .9, h * .7), (-w * .35, h), (w * .35, h), (w * .9, h * .7), (w, -.022))] for x, w, h in ((-.050, .030, .012), (-.012, .040, .020), (.020, .034, .010), (.034, .018, -.012))]); q.sharp = 20; q.grid(G, 'nose', flip=np.repeat((c - tack.HN * .02)[None], 4, 0), kind='nose')
    for s in (1, -1):
        hurt = s > 0
        # the upper lip: one broad plate from the nose to the cheek, wrinkled in a snarl, drawn up over every tooth
        l = np.linspace(.628, .245, R(9, 5)); t = np.linspace(0, 1, R(4, 3)); G = np.zeros((len(l), len(t), 3)); g = dice(6, s + 2)
        for i, a in enumerate(l):
            up = np.interp(a, [.245, .32, .45, .56, .628], [40, 30, 18, 18, 24]); lip = np.interp(a, [.245, .29, .335, .37, .41, .455, .515, .565, .60, .628], [50, 66, 90, 84, 78, 84, 80, 60, 50, 34])
            for j, b in enumerate(t):
                fold = .006 * math.sin((a * 1.0 + .10 * b) * 2 * math.pi / .062) * ss(.0, .35, b) * ss(1., .55, b) * ss(.26, .34, a) * ss(.60, .54, a); G[i, j] = head(T, a, lerp(up, lip, b) * s, .024 + .020 * math.sin(math.pi * min(1, b * .8 + .15)) * ss(.245, .32, a) + fold + .003 * g.uniform(-1, 1) + .010 * ss(.8, 1, b))[0]
        facets(piece('lip' + 'LR'[s < 0], tack.skin_skull, HEAD, hug=1.), G, 'lip' + 'LR'[s < 0], 14 + s, out=lambda q: q - (tack.POLL + tack.HX * .45 - tack.HN * .02), kind='steel')
        # the brow: from the root of the nose up over the eye and far out behind it
        brow = [(.345, 10, .048), (.27, 24, .066), (.20, 37, .084), (.125, 49, .092), (.05, 62, .128), (-.04, 74, .195), (-.13, 80, .275)]
        if hurt:                                             # snapped off over the eye; crystal has grown on
            q, N = on_head(T, 'brow', brow[:4], [.012, .042, .052, .042], [.008, .028, .032, .024], 31, side=s, rows=7); c = piece('brow_ice', tack.skin_skull, HEAD, rooted=True); d = unit(q[-1] - q[-3])
            for k, (e, L, r) in enumerate((((0, 0, 0), .38, .034), ((.5, .1, .1), .27, .026), ((-.1, -.2, .5), .24, .024), ((.5, .3, -.5), .20, .020))):
                crystal(c, q[-1] - d * .03, d + np.array(e), L, r, 330 + k)
        else:
            on_head(T, 'brow', brow, [.012, .042, .054, .048, .038, .024, 0], [.008, .028, .034, .030, .022, .014, 0], 31, side=s, rows=11)
        # the socket: a broken ring of steel round the horse's own eye, which looks out of the dark
        ang = np.linspace(-math.pi, math.pi, R(15, 7)); rad = np.array([1., 1.55, 2.5, 3.5]); g = dice(16, s + 2); G = np.zeros((len(ang), 4, 3)); j_ = np.append(g.uniform(-.16, .16, (len(ang) - 1, 4)), np.zeros((1, 4)), 0); j_[-1] = j_[0]
        for i, a in enumerate(ang):
            for j, b in enumerate(rad):
                b = b * (1 + j_[i, j] * (j > 0)); dl, dt = .044 * b * math.cos(a), .030 * b * math.sin(a) - .012 * math.cos(a) * b; G[i, j] = head(T, min(.40, .228 + dl), (77 + math.degrees(dt / .150)) * s, (.020, .032, .024, .012)[j])[0]
        facets(piece('socket' + 'LR'[s < 0], tack.skin_skull, HEAD, hug=.6, rooted=True), G, 'socket', 18 + s, out=lambda q: q - (tack.POLL + tack.HX * .23), rim='v', kind='steel')
        # cheeks: a wolf's ruff in steel, blades sweeping back from under the eye; the bit and the cheek strap stay free
        for k, (a, th, L) in enumerate(((.335, 98, .33), (.375, 106, .28))):
            on_head(T, f'cheek{k}', [(a, th, .026), (a - L * .35, th + 7, .038 + .008 * k), (a - L * .72, th + 13, .056), (a - L, th + 17, .110)], [.016, .044, .036, 0], [.006, .022, .017, 0], 41 + k, side=s, rows=7)
        # fangs hang over the horse's own lip: bone on the whole side; on the hurt side the long one has grown again as stone
        u, w = tack.HX, tack.HN
        for k, (a, th, L, r) in enumerate(((.535, 66, .235, .0245), (.482, 80, .100, .0135), (.368, 84, .095, .0135), (.325, 86, .066, .011))):
            c, v = head(T, a, th * s, .026)
            if distant() and k:
                continue
            if hurt and k == 0:
                q = piece('fang_ice', tack.skin_skull, HEAD, rooted=True); crystal(q, c + w * .015, -w + v * .10 + u * .06, L * 1.12, .026, 350, tip=.6); crystal(q, c + w * .01, -w + v * .55 - u * .30, L * .45, .015, 351, tip=.6); continue
            horn(piece('fang', tack.skin_skull, HEAD, rooted=True), [c + w * .02 - v * .010, c - w * L * .25 + v * .022 + u * .012, c - w * L * .62 + v * .020 + u * .006, c - w * L - v * .002 - u * L * .20], r, tip=.05, isl='fang', sides=9, n=11 if k == 0 else 7, power=1.5)
        # the lower jaw goes with the horse's own: it opens when the horse eats, and the teeth close when it stops
        J = (0, -1.85, 2.2)
        for k, (a, th, L, r) in enumerate(() if distant() else ((.590, 120, .150, .0165), (.545, 126, .075, .011), (.385, 122, .080, .011))):
            c, v = head(T, a, th * s, .012); horn(piece('tusk', tack.skin_jaw, J, rooted=True), [c - w * .022 - v * .004, c + w * L * .3 + v * .026, c + w * L * .7 + v * .024 + u * .008, c + w * L + v * .002 - u * .014], r, tip=.05, isl='fang', sides=8, n=8, power=1.5)
        on_head(T, 'jaw', [(.655, 146, .012), (.58, 132, .018), (.48, 128, .022), (.37, 131, .034), (.25, 137, .085)], [.010, .034, .038, .030, 0], [.006, .017, .019, .014, 0], 52, fn=tack.skin_jaw, side=s, rows=8)


BEAM = np.array([[0, 0, 0], [.050, .06, .085], [.17, .13, .175], [.32, .25, .25], [.46, .43, .34], [.55, .64, .47], [.55, .82, .66]]); ROOT = np.array([.052, -1.505, 2.640])
TINES = ((.08, (.14, -.46, .24), .33), (.22, (.26, -.30, .30), .27), (.40, (.26, -.16, .40), .42), (.58, (-.10, .06, .46), .29), (.74, (.16, .16, .42), .36), (.86, (-.30, -.06, .34), .22))


def antlers(T):
    band = piece('poll', tack.skin_skull, HEAD); th = np.linspace(-84, 84, 9); q = [head(T, -.045 - .02 * math.cos(math.radians(a)), a, .014) for a in th]; blade(band, np.array([p for p, _ in q]), np.array([v for _, v in q]), np.interp(np.abs(th), [0, 40, 84], [.050, .042, .0]), np.interp(np.abs(th), [0, 40, 84], [.034, .036, 0]), np.interp(np.abs(th), [0, 84], [.016, .004]), 61, 'poll')
    for s in (-1, 1):
        m = np.array([s, 1, 1]); path = spline((ROOT + BEAM) * m, 61); a = piece('antler', tack.skin_skull, HEAD, rooted=True); stop = 23 if s > 0 else 61
        horn(a, np.vstack([path[:1] - (path[1] - path[0]) * 2.5, path[:stop:5], path[stop - 1:stop]]), .040, tip=.62 if s > 0 else .13, sides=11, n=12 if s > 0 else 34, power=1.); d = unit(path[2] - path[0])
        k = piece('burr', tack.skin_skull, HEAD, rooted=True); distant() or k.lathe(path[1], d, [(.030, -.03), (.058, -.012), (.062, .004), (.050, .014), (.036, .020)], 11, 'burr', uvscale=.09)
        for i, (t, e, L) in enumerate(TINES):
            j = int(t * 60); e = unit(np.array(e) * m)
            if j < stop - 3:
                b = path[j]; horn(a, [b, b + e * L * .30 + unit(np.array([.4 * s, -.5, 0])) * .012, b + e * L * .66 + unit(np.array([.4 * s, -.5, 0])) * .018, b + e * L + Z * L * .16], .0265 - .002 * i, tip=.06, sides=8, n=10, power=1.1)
    # the hurt side: the antler ends in splinters, and stone goes on where it would have been, thicker and longer
    c = piece('antler_ice', tack.skin_skull, HEAD, rooted=True); a = piece('splinters', tack.skin_skull, HEAD, rooted=True); path = spline(ROOT + BEAM * [1.08, 1.04, 1.04], 61); z = path[[21, 30, 39, 47, 54, 60]]
    for k in range(5):
        e = z[k + 1] - z[k]; crystal(c, z[k] - unit(e) * .02, e + np.array([[.03, 0, -.02], [-.04, 0, .03], [.04, -.02, 0], [0, .02, 0], [0, 0, 0]][k]), np.linalg.norm(e) * (1.42 if k < 4 else 1.8), .050 - .0055 * k, 80 + k, sink=.22, flat=.8, tip=.26, slim=0.)
    for k, (i, e, L, r) in enumerate(((0, (.75, -.7, .25), .22, .026), (0, (-.5, -.5, .8), .20, .024), (0, (.9, .3, -.3), .15, .020), (1, (.35, -.65, .95), .44, .034), (1, (1., .1, .15), .20, .022), (2, (.15, -.45, 1.), .46, .034), (2, (.9, -.5, .35), .24, .022), (3, (.35, -.35, 1.), .38, .030), (3, (1., .5, .3), .20, .020), (4, (-.55, .10, 1.), .28, .024), (4, (.75, .2, .5), .24, .020))):
        distant() and L < .3 or crystal(c, z[i], e, L, r, 100 + k, sink=.10)
    for k in range(0 if distant() else 6):
        w = 2 * math.pi * k / 6; d = unit(path[23] - path[20]); u = unit(np.cross(d, X)); v = np.cross(d, u); r = u * math.cos(w) + v * math.sin(w); horn(a, [path[18] + r * .021, path[21] + r * .031, path[23] + r * (.040 + .008 * (k % 2)) + d * .05 * (k % 3)], .010, tip=.1, sides=4, n=4)


def charm():
    """Up close, on the whole antler: red wool, wound round it and knotted, and a small bronze bell. Somebody wants to find this horse again in the snow."""
    if distant():
        return
    path = spline((ROOT + BEAM) * [-1, 1, 1], 61); w = piece('wool', tack.skin_skull, HEAD, rooted=True); d = unit(path[9] - path[5]); u = unit(np.cross(d, X)); v = np.cross(d, u); t = np.linspace(0, 1, R(40, 10)); a = t * 2 * math.pi * 3.2; w.tube(path[7] + (u * np.cos(a)[:, None] + v * np.sin(a)[:, None]) * .043 + d * ((t - .5) * .040)[:, None], .0065, 5, 'wool')
    k = path[7] + np.array([-.030, -.034, -.012]); joint = lambda K, V: K.one(V, mane_top_01=1); b = f.Part('bell', 'AR_Main', joint); b.loose = True; b.tube(np.array([k, k + [-.004, -.004, -.03], k + [-.004, -.004, -.062]]), .0035, 4, 'wool'); b.tube(np.array([k, k + [.014, -.012, -.022], k + [.020, -.016, -.056]]), .0045, 4, 'wool', scale=[1, 1, .4]); b.lathe(k + [-.004, -.004, -.105], (0, 0, 1), [(.026, 0), (.024, .006), (.019, .016), (.017, .032), (.010, .043), (0, .046)], 10, 'bell'); b.sharp = 50


# ================================================================================================ neck
def nape(T):
    """Black blades down both sides of the neck between mask and fur, each over the next like the scales of a cone. On the left the last ones are stone."""
    for s in (-1, 1):
        for row, (i, L, W, off) in enumerate(((55, .30, .17, .022), (47, .34, .18, .034), (39, .35, .19, .044))):
            for k, deg in enumerate((27, 62, 98, 133)):
                p, d, t = on_neck(T, i + 1.5 * (k % 2), deg, s); n = unit(np.array(T.nearest(p)[1]) + d); at = p + n * off; fn = lambda K, V, i=i: tack.skin_crinet(5 if i > 52 else 4)(K, V)
                if s > 0 and (row, k) in ((2, 1), (2, 2), (1, 2)) and not distant():
                    q = piece('nape_ice', fn, at, rooted=True); crystal(q, at - n * .02, -t + n * .45, .26, .036, 900 + row * 4 + k, flat=.5); crystal(q, at - n * .02 + t * .03, -t * .7 + n * .8, .15, .024, 940 + row * 4 + k, flat=.6)
                shard(piece('nape', fn, at), at, n, -t - Z * .12 * (k > 1), L * (.62 if s > 0 and row == 2 and k in (1, 2) else (1, 1, .72, .60)[k] if row == 2 else 1), W, 3 * (7 + row * 4 + k), lift=.14, curl=-.02, high=.26)


def pelt(T):
    """White fur: hackles up along the crest, a heavy collar round the neck's foot that falls over the breast's plates."""
    tip = lambda K, A: hair.along(wild_hair.TOP, A[:, 1], wild_hair.BASE_Y, K, .085); c = Fur('crest', near_neck, tip, .7); n = 380; J = some(n); big = f.curve([-1, 6, 14, 26, 42, 60], [.13, .25, .41, .45, .36, .20] if SLEEK else [.13, .23, .36, .39, .31, .19])
    for j in J:
        g = dice(j, 3); i = lerp(12, 60, (j + g.uniform(0, 1)) / n); a = g.uniform(-25, 25); p, d, t = on_neck(T, i, abs(a), np.sign(a) or 1); less = SLEEK * (.34 * ss(5, 18, abs(a)) if AIR else .16 * ss(9, 20, abs(a))); tuft = .5 + .5 * math.sin(i * 1.7 + 1.2 * math.sin(i * .6)); L = float(big(i)) * (1 - less) * g.uniform(.70, 1.05) * (.72 + .42 * tuft); s = np.linspace(0, 1, 5)[:, None]; side = unit(np.cross(t, d)); up = unit(d + side * g.uniform(-.12, .12)); P = p - d * .012 + up * L * (s - .16 * s ** 3) - t * L * g.uniform(.28, .58) * s ** 1.7; SLEEK and t5_head.iced(i, a) or c.lock(under_rein(T, P), np.repeat((side * (1 if j % 2 else -1) * .8 + d * .5)[None], 5, 0), .062 * max(1, n / len(J) / 1.6), j, point=.75)
    low = lambda K, A: near_neck(K, A) * ss(2.00, 2.26, A[:, 2])[:, None] + tack.skin_peytral(K, A) * (1 - ss(2.00, 2.26, A[:, 2]))[:, None]; r, r_wing = Fur('ruff', low), Fur('ruff_wing', low); r_wing.wings = True; rows = ((45, .20, .040, 40), (33, .24, .070, 38), (27, .27, .085, 42), (20, .28, .095, 46), (13, .26, .085, 46), (6, .24, .060, 42), (0, .22, .035, 30))
    for row, (i, L, lift, m) in enumerate(rows):
        n = int(round(m * 1.7)); J = some(n)
        for j in J:
            g = dice(j, row, 5); a = (j + g.uniform(.05, .95)) / n * 358 - 179
            if row > 2 and 44 < abs(a) < (128, 138, 134, 128)[min(3, row - 3)]:
                continue
            if row == 0 and abs(a) < 112 or row > 3 and abs(a) < 46:          # and none under the front of the saddle
                continue
            p, d, t = on_neck(T, i + g.uniform(-3.5, 3.5), abs(a), np.sign(a) or 1); k = float(ss(40, 0, abs(a))); long = (.72 if row == 2 and 50 < abs(a) < 125 else 1) + .45 * float(ss(120, 165, abs(a))) - .30 * float(ss(120, 95, abs(a)) * ss(40, 70, abs(a))) * (row > 3); tuft = .82 + .36 * (.5 + .5 * math.sin(a * .16 + row * 1.9)); P, N = fall(T, p, d * 1.0 - t * .9, L * long * tuft * g.uniform(.8, 1.12), 5, (lift + .030 * g.random()) * (1 - .5 * k) * (1 - (.60 * float(ss(35, 55, abs(a)) * ss(135, 115, abs(a))) if row in (1, 2) else 0)), g=.26, wind=(0, .35, 0)); P = under_rein(T, P); (r_wing if wing_place(P) else r).lock(P, N, .078 * max(1, n / len(J) / 1.35), j + row, point=.72)


# ================================================================================================ steel on breast, flank and croup, and what grew in the wound
def breast(T):
    # the whole side and the middle: a few broad slabs, like split slate, points down and back, each over the next; the fur falls over their upper ends
    def slab(name, phi, z, s, d, L, W, seed, off, lift=.10, curl=.35, **k):
        p, n, v = on_chest(T, phi, z, s, off); side = np.cross(Z, v) * s; q = piece(name, tack.skin_peytral, p, **k); shard(q, p, n, -Z * d[0] + side * d[1], L, W, seed, lift=lift, curl=curl); return p, n
    for s in (-1, 1):                                    # what lies beneath: a close shell, whole on the right, cracked on the left
        g = dice(19, s + 2); phi = np.linspace(3, 90, R(11, 4)); a = np.linspace(0, 1, R(6, 3)); G = np.zeros((len(phi), len(a), 3))
        for i, f_ in enumerate(phi):
            lo = 1.44 + .05 * abs(math.sin(i * 1.9)) + .10 * ss(60, 90, f_)
            for j, b in enumerate(a):
                G[i, j] = on_chest(T, f_, lerp(1.90, lo, b), s, .020 + .010 * g.random())[0]
        more = dict(rim='V')
        if AIR:                                          # its upper edge is broken off under the wing's root; in the picture it keeps its place
            more = dict(rim='vV', size=tuple(float(np.linalg.norm(np.diff(G, axis=k), axis=-1).mean(1 - k).cumsum()[-1]) for k in (0, 1)))
            for i, f_ in enumerate(phi):
                y = on_chest(T, f_, 1.80, s)[0][1]; hi = 1.90 if y < -1.07 else float(np.interp(-y, (.55, .66, .76, .86, .95, 1.03), (1.76, 1.77, 1.79, 1.82, 1.85, 1.88))) - .04 - .07 * abs(math.sin(i * 2.3 + s)); lo = 1.44 + .05 * abs(math.sin(i * 1.9)) + .10 * ss(60, 90, f_)
                for j, b in enumerate(a):
                    G[i, j] = on_chest(T, f_, lerp(hi, lo, b), s, .020 + .010 * g.random())[0]
        q = f.Part('under' + 'LR'[s < 0], 'AR_Main', (lambda K, V: tack.skin_peytral(K, V)) if s > 0 else (lambda K, V: tack.skin_peytral(K, V * [-1, 1, 1])[:, [K.ix[build_swap(n)] for n in K.names]])); q.wings = 'cut'; facets(q, G, 'under' + 'LR'[s < 0], 21 + s, out=lambda q: q - np.array([0, tack.CF, 1.6]), kind='steel', **more)
    slab('keel', 0, 1.82, 1, (1, 0), .44, .23, 69, .070, lift=.02, curl=.34)
    for k, (phi, z, d, L, W, off, sd) in enumerate(((19, 1.79, (1, .24), .43, .25, .048, 72), (40, 1.88, (1, .44), .54, .30, .078, 73), (63, 1.90, (1, .66), .54, .30, .070, 75), (84, 1.86, (1, .74), .42, .25, .050, 78))):
        if AIR and k:                                    # under the wing: shorter, from below its root
            z, L = 1.71 - .02 * k, L * .74
        slab(f'slab{k}', phi, z, -1, d, L, W, sd, off, lift=.12, curl=.42, wings=k > 0 and not AIR)
    for k, (phi, z, d, L, W, off, sd) in enumerate(((34, 1.98, (1, .42), .36, .24, .120, 81), (58, 2.02, (1, .80), .44, .27, .125, 84), (80, 2.00, (.62, 1.1), .42, .25, .110, 87))):
        slab(f'over{k}', phi, z, -1, d, L, W, sd, off, lift=.34, curl=.10, wings=True)
    # the hurt side: one slab still sits, one is split and pushed apart, the rest is splinters held by stone
    slab('slab0', 20 if not AIR else 11, 1.76, 1, (1, .22), .42, .23, 71, .046); slab('split0', *((38, 1.84) if not AIR else (26, 1.80)), 1, (1, .02 if not AIR else .4), .36 if not AIR else .30, .14, 73, .090, lift=.24, curl=.5, wings=not AIR); slab('split1', *((78, 1.86) if not AIR else (63, 1.71)), 1, (.8, 1.1 if not AIR else .5), .36 if not AIR else .28, .15, 74, .085, lift=.50 if not AIR else .22, curl=.3, wings=not AIR); slab('split2', 58, 1.55, 1, (1, .5), .22, .14, 72, .080, lift=.30, curl=.3); slab('split3', 84, 1.66, 1, (1, .6), .26, .15, 75, .060, lift=.35, curl=.2)
    p, n, v = on_chest(T, *((58, 1.71) if not AIR else (40, 1.64)), 1, .02); y = np.array([0, 1., 0])
    cluster('wound', tack.skin_peytral, p, n, 300, [((.45, -1.0, .50), .74, .078, (0, -.05, .02)), ((1, -.42, -.02), .52, .064, (0, -.02, -.05)), ((.55, -.95, -.50), .42, .052, (-.01, -.09, -.09)), ((.95, .42, .05), .34, .048, (0, .07, -.02)), ((.9, .05, -.70), .28, .042, (0, .01, -.11)), ((.65, -.8, 1.0), .30, .038, (0, -.10, .08)), ((1, -.6, .4), .18, .046, (0, -.05, .01)), ((.8, .8, -.4), .16, .030, (0, .12, -.07)), ((.55, -1.2, -.15), .24, .032, (0, -.15, -.04))], slim=1., wings=not AIR)
    cluster('wound_up', tack.skin_peytral, p + [-.02, .05, .10], n, 320, [((1, .02, .70), .70, .076), ((.60, .22, 1.1), .50, .056, (0, .04, .02)), ((.62, -.55, 1.0), .38, .044, (0, -.07, .01)), ((1, .65, .45), .30, .040, (.01, .08, -.05)), ((.9, -.4, .5), .20, .036, (0, -.05, -.02))], slim=1., wings=True)
    # the claw that did it is still in there: black, as long as a forearm, broken off
    c = p + n * .05 + [.02, -.05, .05]; q = piece('claw', tack.skin_peytral, p, rooted=True, wings=not AIR); L = np.array([c + n * .19 + Z * .33 - y * .20, c + n * .24 + Z * .24 - y * .13, c + n * .22 + Z * .13 - y * .05, c + n * .12 + Z * .04, c - n * .05]); path = horn(q, L, .054, tip=.30, isl='claw', sides=10, n=14, power=.9); d = unit(path[0] - path[1]); u = unit(np.cross(d, X)); v = np.cross(d, u); q.lathe(path[0] - d * .004, d, [(.053, 0), (.034, .006), (0, -.012)], 10, 'marrow')
    SLEEK and t5_head.charm(L, tack.skin_peytral, p, n, wings=not AIR)
    for k in range(0 if distant() else 7):
        w = 2 * math.pi * k / 7; r = u * math.cos(w) + v * math.sin(w); horn(q, [path[1] + r * .044, path[0] + r * .050, path[0] + r * (.046 - .012 * (k % 2)) + d * (.030 + .035 * ((k * 3) % 4) / 3)], .013, tip=.05, isl='claw', sides=4, n=4)


def ribs(T):
    """Under the rider's foot: long bent blades, like ribs worn outside. The left side has two of stone among them."""
    for s in (-1, 1):
        for k, y in enumerate((-.13, -.02, .09, .20)):
            pts = []
            for u in np.linspace(0, 1, 8):
                el = lerp(8, -46, u); a = math.radians(el); v = np.array([s * math.cos(a), 0, math.sin(a)]); yy = y + .12 * u ** 1.5 - .02 * math.sin(math.pi * u); r = T.far((0, yy, tack.ZC), v, .9); pts.append((np.array([0, yy, tack.ZC]) + v * (r + .020 + .012 * (k % 2) + .035 * u ** 3), v))
            C, N = np.array([p for p, _ in pts]), np.array([n for _, n in pts]); w = np.array([.6, 1., .86, 1., .74, .62, .30, 0]) * (.036 if k else .040); q = piece('rib' if not (s > 0 and k in (1, 3)) else 'rib_ice', tack.skin_plate, C[3], hug=.8)
            if s > 0 and k in (1, 3):
                q.rooted = True; [crystal(q, C[i] - N[i] * .012, C[min(7, i + 3)] - C[i] + N[i] * .02, np.linalg.norm(C[min(7, i + 3)] - C[i]) * 1.15, .026 - .002 * i, 960 + k * 8 + i, flat=.6, tip=.45) for i in (0, 2, 4)]
            else:
                blade(q, C, N, w, w, w * .62, 24 + k + s)


def croup(T):
    # a cracked shell over the croup, each half its own picture: whole on the right, held together by stone on the left
    for s in (-1, 1):
        g = dice(8, s + 2); y = np.linspace(.215, .83, R(12, 4)); a = np.linspace(0, 1, R(9, 3)); G = np.zeros((len(y), len(a), 3))
        for i, v in enumerate(y):
            low = 24 + 13 * abs(math.sin(i * 2.1 + s)) - 8 * math.sin(math.pi * i / (len(y) - 1))
            for j, b in enumerate(a):
                q = v + (.018 * g.uniform(-1, 1) if 0 < i < len(y) - 1 else 0); G[i, j] = on_body(T, q, lerp(89.9, low, b), s, .022 + .012 * g.random())[0]
        G[:, 0, 0] = 0; facets(piece('shell' + 'LR'[s < 0], tack.skin_crupper(0), (.2 * s, .5, 1.9), hug=1.), G, 'shell' + 'LR'[s < 0], 9 + s, out=lambda q: q - np.array([0, .5, 1.6]), rim='uUV', kind='steel')
    # right: blades of steel that stream back and out over the hip
    for k, (y, el, d, L, W, lift) in enumerate(((.33, 74, (-.22, 1, .30), .44, .16, .30), (.40, 54, (-.50, 1, .10), .55, .19, .34), (.50, 36, (-.55, 1, -.10), .56, .19, .34), (.58, 18, (-.45, 1, -.35), .48, .17, .30), (.60, 66, (-.30, 1, .1), .40, .15, .36), (.66, 44, (-.45, 1, -.1), .38, .14, .36))):
        p, n, v = on_body(T, y, el, -1, .030); shard(piece('sweep', tack.skin_crupper(1), p, rooted=True), p, n, d, L, W, 90 + k, lift=lift, curl=-.12)
    # left: the same sweep, grown again
    g = dice(77)
    for k, (y, el, d, L, r) in enumerate(((.36, 72, (.30, 1, .62), .50, .048), (.42, 50, (.62, 1, .42), .62, .060), (.50, 34, (.75, 1, .16), .56, .056), (.58, 16, (.62, 1, -.10), .44, .046), (.60, 64, (.42, 1, .62), .48, .046), (.66, 44, (.62, 1, .30), .44, .042), (.46, 24, (.95, .8, .1), .28, .034), (.34, 50, (.85, .8, .8), .24, .032), (.70, 26, (.8, 1, .1), .28, .032), (.54, 48, (.9, .6, .7), .26, .034))):
        p, n, v = on_body(T, y, el, 1, -.01); q = piece('sweep_ice', tack.skin_crupper(1), p, rooted=True); crystal(q, p, d, L, r, 400 + 3 * k, flat=.62); distant() or crystal(q, p + n * .01 + [0, .03, 0], np.array(d) + g.uniform(-.5, .5, 3), L * .45, r * .62, 401 + 3 * k)
    # along the spine, behind the rider's cloak: small first, then a ridge of stone
    for k, (y, L) in enumerate(((.30, .06), (.37, .07), (.45, .09), (.53, .13), (.60, .23), (.67, .31), (.745, .27), (.81, .19))):
        p, n, v = on_body(T, y, 89.5, 1, .01); cluster('spine', tack.skin_spine, p, n, 500 + 5 * k, [((.05, .85, .80), L, .020 + .075 * L), ((.55, .8, .6), L * .55, .014 + .04 * L, (.04, .02, -.01)), ((-.5, .8, .65), L * .62, .014 + .04 * L, (-.04, .03, -.01))])


def cloth(T):
    """Heavy slate wool behind the saddle, stiff with frost, torn at the hem; fur along the edge, and ice hanging from the points."""
    n = R(60, 12); s0, s1 = tack.NF + .235 - tack.CF, tack.LEN - .05; s = np.linspace(s0, s1, n); u = np.linspace(0, 1, n); k = np.arange(n) * 44 / n; w_ = k + 1.5 * np.sin(k * .7); tooth = (1 - np.abs((w_ % 6.2) / 6.2 - .42) * 1.72).clip(0, 1) ** .8; deep = .55 + .45 * np.sin(np.floor(w_ / 6.2) * 2.4 + 1); hem = -(.13 + .13 * ss(0, .35, u) + (.10 + .12 * deep) * tooth - .04 * ss(.85, 1, u)); m = R(12, 4); a = np.linspace(0, 1, m); up, dn = R(5, 2), m - R(5, 2)
    e = np.concatenate([np.linspace(46, 0, up)[None] * np.ones((n, 1)), hem[:, None] * np.linspace(0, 1, dn + 1)[1:][None]], 1); P = tack.shell(T, s, e, .034, smooth=5, hold=.014, flare=.09); y, phi = tack.frame(s); H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1); hang = np.clip(-e / .35, 0, 1); P = P + H[:, None] * (hang * (.036 * np.sin(s * 2 * math.pi / .17 + .8 * np.sin(s * 5)) + .020)[:, None])[..., None]
    c = np.concatenate([np.zeros((n, 1)), np.cumsum(np.linalg.norm(np.diff(P, axis=1), axis=-1), 1)], 1); h = float(c[:, -1].max()); uv = np.stack([np.broadcast_to((s - s0)[:, None], c.shape), c], -1); q = f.Part('cloth', 'AR_Main', tack.skin_cloth, mirror=True); q.hard = False; q.grid(P, 'cloth', flip=q._flip(P, f.Surf(P, out=lambda q: q - np.array([0, .4, 1.6])).normals()), uv=uv, size=(s1 - s0, h), kind='cloth', hem=[float(x) for x in c[:, -1]])
    E = P[:, -1]; F = Fur('hem', tack.skin_cloth); F.hard = False; t = np.linspace(0, 1, R(46, 8))
    for x in (1, -1):
        for j, v in enumerate(t):
            g = dice(j, 6, x + 2); i = v * (n - 1); b, o = [np.array([np.interp(i, np.arange(n), A[:, z]) for z in range(3)]) for A in (E, H)]; L = .085 * g.uniform(.8, 1.3); w = np.linspace(0, 1, 3)[:, None]; F.lock((b + Z * .025 + o * (.004 + .030 * np.sin(w * 2.2)) - Z * L * w * 1.25) * [x, 1, 1], np.repeat((o * [x, 1, 1])[None], 3, 0), .075 * max(1, 46 / len(t)), j, point=.4)
    for x in (1, -1):
        for i, (c_, back) in enumerate(((0, -1), (n - 1, 1))):
            q_ = P[c_]; ln = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q_, axis=0), axis=1))]); k_ = R(15, 4)
            for j in range(k_):
                g = dice(j, i, x + 5); t_ = (j + g.uniform(.2, .8)) / k_ * ln[-1]; b = np.array([np.interp(t_, ln, q_[:, z]) for z in range(3)]); o = H[c_]; w = np.linspace(0, 1, 4)[:, None]; L = g.uniform(.12, .19); al = np.array([0, back * .55, -1]); F.lock((b + o * (.006 + .034 * np.sin(w * 2.3)) + unit(al) * L * w - np.array([0, back * .02, 0])) * [x, 1, 1], np.repeat((o * [x, 1, 1])[None], 4, 0), .080 * max(1, 15 / k_), j, point=.6)
    # over the haunch, as on the shoulder: broad split slabs on the right; on the left one still sits, two are broken loose, and stone comes up between them. They stand on the cloth, under the steel of the croup
    def on(v, z, x, off):
        i = v * (n - 1); b, o = [np.array([np.interp(i, np.arange(n), A[:, k]) for k in range(3)]) for A in (np.array([[np.interp(-z, -c[:, 2], c[:, k]) for k in range(3)] for c in P]), H)]; return (b + o * off) * [x, 1, 1], unit(o + Z * .25) * [x, 1, 1], np.cross(Z, o * [x, 1, 1]) * x
    for x, x_ in ((-1, (('hip0', .08, .10, .25, .40, .22, .045, 72, .10), ('hip1', .32, .13, .20, .46, .25, .060, 75, .12), ('hip2', .57, .15, .12, .47, .25, .055, 78, .12), ('hip3', .82, .14, .02, .42, .22, .050, 81, .12))), (1, (('hipL0', .60, .15, .10, .45, .24, .055, 78, .12), ('hipL3', .85, .14, .02, .39, .21, .048, 84, .10), ('hipL1', .13, .10, -.25, .28, .16, .060, 73, .34), ('hipL2', .38, .04, .55, .25, .16, .070, 74, .44)))):
        for name, v, z, back, L, W, off, sd, lift in x_:
            p, o, t_ = on(v, tack.ZC + z, x, off); shard(piece(name, tack.skin_crupper(1), p), p, o, -Z + t_ * back * (1 if t_[1] > 0 else -1), L, W, sd, lift=lift, curl=.16)
    # and a pelt with it: white fur from beneath the croup's steel, one row over the slabs' upper ends, one below them. Every lock starts under the cloth, so nobody sees where it was cut
    M = Fur('mantle', tack.skin_crupper(1))
    def along(v, down, x, off):                          # `down` metres from the cloth's upper edge, measured on the cloth
        i = v * (n - 1); i0 = min(n - 2, int(i)); w = i - i0; b, o = [(1 - w) * A[0] + w * A[1] for A in ([np.array([np.interp(down, c[r_], P[r_, :, k]) for k in range(3)]) for r_ in (i0, i0 + 1)], H[[i0, i0 + 1]])]; o = unit(o + Z * .9 * float(ss(.26, .0, down))); return (b + o * off) * [x, 1, 1], o * [x, 1, 1]
    for row, (top, L, lift, m) in enumerate(((.010, .25, .040, 32), (.100, .25, .100, 32), (.310, .20, .050, 24))):
        for x in (-1, 1):
            for j in range(R(m, 7)):
                g = dice(j, row, x + 7); v = (j + g.uniform(.1, .9)) / R(m, 7); a0 = max(.004, top + (.030 * math.sin(j * 1.3) + g.uniform(-.02, .02)) * (row > 0)); ln = L * g.uniform(.7, 1.2); q_ = [along(min(1, v + .05 * w), a0 + ln * w, x, lift * math.sin(w * 2.2) - .012) for w in np.linspace(0, 1, 5)]; M.lock(np.array([a for a, _ in q_]), np.array([b for _, b in q_]), .088 * max(1, m / R(m, 7)), j + row, point=.7)
    low = [] if distant() else [i for i in range(1, n - 1) if hem[i] <= hem[i - 1] and hem[i] < hem[i + 1]]
    for x in (1, -1):
        for j, i in enumerate(low):
            for z in range(3):
                g = dice(j, z, x + 2); p = E[min(n - 1, max(0, i + (z - 1)))] * [x, 1, 1]; b = piece('icicle', tack.skin_cloth, p, rooted=True, loose=True); crystal(b, p + [0, 0, .02], np.array([g.uniform(-.06, .06), g.uniform(-.06, .06), -1]), (.20, .13, .10)[(j + z) % 3] * g.uniform(.8, 1.3), .0125, 600 + 7 * j + z, tip=.8, sides=5, isl='ice', kinds=1, flat=.9)


def tail(T):
    """White fur over the dock, and the long hair frozen into blades that swing one after the other."""
    c = spline(hair.TAIL, 81); B = np.gradient(c, axis=0); B /= np.linalg.norm(B, axis=1, keepdims=True); W = lambda s: (lambda K, V: hair.tail_weights(K, np.full(len(V), s)))
    for k in range(15):
        g = dice(k, 9); s = .13 + .80 * k / 15; i = int(s * 80); side = (-1) ** k * g.uniform(.2, .9); a = c[i] + X * side * .055 + np.array([0, .045, 0]); q = piece('tail_ice', W(s), a * [0, 1, 1], rooted=True, loose=True); L = lerp(.20, .38, math.sin(math.pi * min(1, s * 1.15))); crystal(q, a, B[i] + X * side * .55 + np.array([0, .55 - .35 * s, 0]), L, .024 + .03 * L, 700 + 2 * k, flat=.5); distant() or crystal(q, a + [0, .01, -.03], B[i] * 1.2 - X * side * .3 + np.array([0, .35, 0]), L * .55, .018, 701 + 2 * k, flat=.5)
    F = Fur('dock', lambda K, A: hair.tail_weights(K, np.linalg.norm((A[:, None] - c[None]) * [0, 1, 1], axis=-1).argmin(1) / 80.)); n = R(40, 8)          # every lock goes with the place of the tail it grows from
    for j in range(n):
        g = dice(j, 12); s = .09 + .20 * (j / n); i = int(s * 80); a = g.uniform(-1.5, 1.5); o = np.cross(X, B[i]); o = o * np.sign(o[2] + o[1]); d = o * math.cos(a) + X * math.sin(a); w = np.linspace(0, 1, 4)[:, None]; L = g.uniform(.15, .25); P = c[i] + d * (.045 + .05 * np.sin(w * 2)) + B[i] * L * w; F.lock(P, np.repeat(d[None], 4, 0), .075, j)


def build(T, K, S):
    sh.FUR.clear(); sh.AT = T; wild_hair.forelock = lambda *a, **k: None
    for make in (*((t5_head.mask, t5_head.hackles) if SLEEK else (mask, antlers)), nape, pelt, breast, ribs, croup, cloth, tail):
        make(T)
    SLEEK or charm()


def finish(body, K, obs):
    """The haunch under cloth and steel goes with them and not with the leg, and lies a little deeper; then the fur's soft light."""
    over = [o for o in obs if o.name.startswith(('T_cloth', 'T_hip', 'T_shell'))]
    zone = lambda P: ss(1.26, 1.46, P[:, 2]) * ss(.20, .34, P[:, 1]) * ss(.06, .16, np.abs(P[:, 0]))
    def want(K, P):
        W = tack.croup_mix(K, P[:, 2]); return np.where((P[:, 0] < 0)[:, None], W[:, [K.ix[build_swap(n)] for n in K.names]], W)
    print('COVER', [o.name for o in over]); horse.conform(body, build_tree(over), K, want, zone=zone, room=.040); soft_light(obs, sh.AT)
