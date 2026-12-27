"""Frostfang's sleek head (the default): one close mask, long lines from the nostrils over the brow into the neck. On the torn side the steel ends over the eye and flat shards of ice carry the same line on, under the ear and into the hackles.
Nothing stands higher than the tips of the ears. HEAD=bold in the environment builds the old one with the two antlers (t5.py: mask, antlers, charm)."""
import math
import os

import numpy as np

import forge as f
import tack
from armours.t5_shapes import *

SLEEK = os.environ.get('HEAD') != 'bold'
HEAD = (0, -1.7, 2.5)


def head(T, l, th, off=0.):
    """On the head: like tack.head_at, for negative angles too, and from outside where the mouth is."""
    c = tack.POLL + tack.HX * l; a = math.radians(th); v = np.sin(a) * X + np.cos(a) * tack.HN; far = abs(th) > 118 and l > .42; r = T.far(c, v, .30) if far else T.first(c, v, .5)
    return c + v * ((r if np.isfinite(r) else .10) + off), v


def way(T, pts, side=1):
    """Points and outward directions along a line that runs from the head on to the neck: ('h', l, degrees, off the coat) or ('n', place on the neck, degrees, off)."""
    o = []
    for k, a, b, off in pts:
        if k == 'h':
            o.append(head(T, a, b * side, off))
        else:
            p, d, _ = on_neck(T, a, b, side); o.append((p + d * off, d))
    return np.array([p for p, _ in o]), np.array([d for _, d in o])


def sweep(T, name, pts, w, h, seed, isl=None, fn=tack.skin_skull, side=1, rows=12, jag=.45):
    """One long blade along such a line, w: half width, h: keel. Less broken than the body's slabs: its edge is the drawing."""
    P, N = way(T, pts, side); t = np.linspace(0, 1, rows); w, h = [np.interp(t, np.linspace(0, 1, len(x)), x) for x in (w, h)]; q = spline(P, rows); blade(piece(name, fn, HEAD), q, spline(N, rows), w, w, h, seed, isl, jag=jag); return q


def flake(T, q, a, b, L, r, seed, side=1, lift=.10):
    """A flat shard of ice that lies on the coat at `a` and points to `b` (both as in way), its broad face outwards."""
    P, N = way(T, (a, b), side); n = unit(np.array(T.nearest(P[0])[1]) + N[0]); d = P[1] - P[0]; d = unit(unit(d - n * (d @ n)) + n * lift); crystal(q, P[0], d, L, r, seed, flat=.40, slim=.6, sink=.16, tip=.40, face=n, root=.22)


def mask(T):
    u, w = tack.HX, tack.HN; J = (0, -1.85, 2.2)
    # the plate beneath, close to the skin
    l = np.linspace(-.04, .60, R(19, 6)); t = np.linspace(-1, 1, R(12, 4) + 1); hw = f.curve([-.04, .04, .10, .16, .22, .28, .33, .42, .50, .56, .60], [20, 30, 44, 50, 47, 60, 80, 80, 62, 40, 22])(l); G = np.zeros((len(l), len(t), 3)); g = dice(4)
    for i, a in enumerate(l):
        for j, b in enumerate(t):
            G[i, j] = head(T, a, b * hw[i], .010 + .004 * g.random())[0]
    facets(piece('mask', tack.skin_skull, HEAD, hug=1., room=.012), G, 'mask', 1, out=lambda q: q - (tack.POLL + u * .28 - w * .02), kind='steel')
    # the keel: one narrow ridge from the nose over the forehead, between the ears, down to the first hackles
    sweep(T, 'snout', [('h', .655, 0, .022), ('h', .54, 0, .022), ('h', .42, 0, .020), ('h', .29, 0, .022), ('h', .17, 0, .024), ('h', .06, 0, .022), ('h', -.04, 0, .022), ('n', 60, 0, .030)], [.014, .028, .026, .028, .034, .030, .022, 0], [.008, .016, .015, .017, .020, .017, .012, 0], 11, 'snout', rows=15)
    q = piece('nose', tack.skin_skull, HEAD); c, v = head(T, .652, 0, .021); G = np.array([[c + u * x + X * y + w * z for y, z in ((-k, -.018), (-k * .9, h * .7), (-k * .35, h), (k * .35, h), (k * .9, h * .7), (k, -.018))] for x, k, h in ((-.055, .021, .009), (-.012, .028, .014), (.020, .024, .007), (.034, .013, -.010))]); q.sharp = 20; q.grid(G, 'nose', flip=np.repeat((c - w * .02)[None], 4, 0), kind='nose')
    for s in (1, -1):
        hurt = s > 0
        # the upper lip: one broad plate from the nose to the cheek, drawn up a little over every tooth
        l = np.linspace(.628, .245, R(9, 5)); t = np.linspace(0, 1, R(4, 3)); G = np.zeros((len(l), len(t), 3)); g = dice(6, s + 2)
        for i, a in enumerate(l):
            up = np.interp(a, [.245, .32, .45, .56, .628], [40, 30, 18, 18, 24]); lip = np.interp(a, [.245, .29, .335, .37, .41, .455, .515, .565, .60, .628], [50, 66, 90, 84, 78, 84, 80, 60, 50, 34])
            for j, b in enumerate(t):
                G[i, j] = head(T, a, lerp(up, lip, b) * s, .017 + .012 * math.sin(math.pi * min(1, b * .8 + .15)) * ss(.245, .32, a) + .002 * g.uniform(-1, 1) + .006 * ss(.8, 1, b))[0]
        facets(piece('lip' + 'LR'[s < 0], tack.skin_skull, HEAD, hug=1.), G, 'lip' + 'LR'[s < 0], 14 + s, out=lambda q: q - (tack.POLL + u * .45 - w * .02), kind='steel')
        # THE LINE: from the nostril over the brow, under the ear and on to the neck. On the hurt side the steel breaks off over the eye
        line = [('h', .605, 24, .016), ('h', .50, 22, .019), ('h', .40, 22, .022), ('h', .31, 31, .028), ('h', .235, 43, .036), ('h', .15, 56, .036), ('h', .07, 71, .034), ('h', -.01, 84, .034), ('n', 60, 68, .036), ('n', 56, 70, .050)]
        if hurt:
            sweep(T, 'brow', line[:4] + [('h', .255, 40, .036)], [.004, .018, .026, .036, .030], [.004, .012, .016, .024, .020], 31, side=s, rows=9); c = piece('brow_ice', tack.skin_skull, HEAD, rooted=True)
            for k, (a, b, L, r) in enumerate(((('h', .290, 33, .010), ('h', .18, 50, .034), .22, .030), (('h', .20, 48, .012), ('h', .09, 65, .034), .26, .034), (('h', .115, 63, .010), ('h', .00, 80, .032), .28, .034), (('h', .035, 75, .010), ('n', 60, 68, .036), .28, .030), (('h', .300, 20, .006), ('h', .18, 15, .022), .20, .024), (('h', .190, 17, .006), ('h', .06, 10, .018), .20, .025))):
                flake(T, c, a, b, L, r, 330 + k, lift=.09)
            c = piece('cheek_ice', tack.skin_skull, HEAD, rooted=True)
            for k, (a, b, L, r) in enumerate(((('h', .350, 96, .004), ('h', .24, 102, .024), .21, .025), (('h', .27, 101, .006), ('h', .16, 107, .026), .24, .028), (('h', .19, 106, .006), ('h', .08, 111, .028), .23, .026))):
                flake(T, c, a, b, L, r, 340 + k, lift=.10)
        else:
            sweep(T, 'brow', line, [.004, .018, .026, .034, .042, .043, .036, .030, .025, 0], [.004, .012, .016, .021, .026, .025, .023, .019, .013, 0], 31, side=s, rows=16)
            sweep(T, 'cheek0', [('h', .335, 98, .020), ('h', .235, 103, .026), ('h', .12, 109, .032), ('h', .02, 112, .044)], [.014, .040, .034, 0], [.006, .020, .016, 0], 41, side=s, rows=8)
        sweep(T, 'cheek1', [('h', .375, 107, .020), ('h', .28, 113, .025), ('h', .18, 118, .030), ('h', .09, 121, .040)], [.014, .036, .030, 0], [.006, .018, .014, 0], 42, side=s, rows=8)
        # the socket: a broken ring of steel round the horse's own eye, which looks out of the dark
        ang = np.linspace(-math.pi, math.pi, R(15, 7)); rad = np.array([1., 1.55, 2.5, 3.5]); g = dice(16, s + 2); G = np.zeros((len(ang), 4, 3)); j_ = np.append(g.uniform(-.16, .16, (len(ang) - 1, 4)), np.zeros((1, 4)), 0); j_[-1] = j_[0]
        for i, a in enumerate(ang):
            for j, b in enumerate(rad):
                b = b * (1 + j_[i, j] * (j > 0)); dl, dt = .044 * b * math.cos(a), .030 * b * math.sin(a) - .012 * math.cos(a) * b; G[i, j] = head(T, min(.40, .228 + dl), (77 + math.degrees(dt / .150)) * s, (.018, .026, .019, .010)[j])[0]
        facets(piece('socket' + 'LR'[s < 0], tack.skin_skull, HEAD, hug=.6, rooted=True), G, 'socket', 18 + s, out=lambda q: q - (tack.POLL + u * .23), rim='v', kind='steel')
        # fangs at the muzzle, swept back: bone on the whole side; on the hurt side the long one has grown again as stone
        for k, (a, th, L, r) in enumerate(((.535, 66, .200, .0235), (.482, 80, .092, .0130))):
            if distant() and k:
                continue
            c, v = head(T, a, th * s, .020)
            if hurt and k == 0:
                q = piece('fang_ice', tack.skin_skull, HEAD, rooted=True); crystal(q, c + w * .010 - v * .016, -w + v * .10 - u * .30, L * 1.15, .025, 350, tip=.6); continue
            horn(piece('fang', tack.skin_skull, HEAD, rooted=True), [c + w * .02 - v * .010, c - w * L * .25 + v * .016 + u * .004, c - w * L * .62 + v * .014 - u * L * .10, c - w * L - v * .004 - u * L * .34], r, tip=.05, isl='fang', sides=9, n=11 if k == 0 else 7, power=1.5)
        # the lower jaw goes with the horse's own: it opens when the horse eats, and the teeth close when it stops
        for k, (a, th, L, r) in enumerate(() if distant() else ((.590, 120, .105, .0150), (.545, 126, .062, .0100))):
            c, v = head(T, a, th * s, .010); horn(piece('tusk', tack.skin_jaw, J, rooted=True), [c - w * .022 - v * .004, c + w * L * .3 + v * .020, c + w * L * .7 + v * .018, c + w * L + v * .002 - u * .020], r, tip=.05, isl='fang', sides=8, n=8, power=1.5)
        sweep(T, 'jaw', [('h', .655, 146, .010), ('h', .58, 132, .014), ('h', .48, 128, .016), ('h', .37, 131, .020), ('h', .25, 136, .028)], [.008, .028, .032, .026, 0], [.005, .014, .016, .012, 0], 52, fn=tack.skin_jaw, side=s, rows=8)


HACKLES = (58, 16, .27, .028, .34), (55, 40, .26, .027, .22), (51, 12, .33, .031, .55), (47, 27, .30, .028, .48), (42, 10, .33, .029, .62), (37, 22, .29, .026, .58)          # place on the neck, degrees, length, thickness, how steep


def iced(i, a):
    """Is there a stone where this lock of the crest would grow?"""
    return any(-5 < i - k < 1.5 and abs(a - d) < 4.5 for k, d, *_ in HACKLES)


def hackles(T):
    """The ice doesn't end with the mask: it goes on among the white hackles, lying back like them."""
    for k, (i, deg, L, r, up) in enumerate(HACKLES):
        p, d, t = on_neck(T, i, deg, 1); n = unit(np.array(T.nearest(p)[1]) + d); at = p - n * .01; crystal(piece('hackle_ice', near_neck, at, rooted=True), at, -t + n * up, L, r, 370 + k, flat=.5, slim=.7)


def charm(line, fn, at, out, **say):
    """Up close: red wool, wound round the claw that wouldn't come out and knotted, and a small bronze bell. Somebody wants to find this horse again in the snow. line: the claw, from its broken end down."""
    if distant():
        return
    q = spline(np.asarray(line, float), 41); j = 13; d = unit(q[j + 2] - q[j - 2]); u = unit(np.cross(d, X)); v = np.cross(d, u); t = np.linspace(0, 1, R(40, 10)); a = t * 2 * math.pi * 3.2
    piece('wool', fn, at, rooted=True, **say).tube(q[j] + (u * np.cos(a)[:, None] + v * np.sin(a)[:, None]) * .0455 + d * ((t - .5) * .040)[:, None], .0065, 5, 'wool')
    o = unit(out - d * (out @ d)); k = q[j] + o * .052; b = piece('bell', fn, at, loose=True, **say); b.tube(np.array([k, k + o * .006 - Z * .03, k + o * .006 - Z * .062]), .0035, 4, 'wool'); b.tube(np.array([k, k + o * .012 + [.004, -.014, -.022], k + o * .012 + [.006, -.022, -.056]]), .0045, 4, 'wool', scale=[1, 1, .4]); b.lathe(k + o * .006 - Z * .105, (0, 0, 1), [(.026, 0), (.024, .006), (.019, .016), (.017, .032), (.010, .043), (0, .046)], 10, 'bell'); b.sharp = 50
