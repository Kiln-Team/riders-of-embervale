# SPDX-License-Identifier: MIT
"""trap.py <out folder> [head.npz] [lies.npz]: the trap for a dragon, sculpted. Between the feet of its posts lies the origin, z runs to the bait. What each piece is for: README.md.
head.npz: the head on the bait's stake (pose.py). lies.npz: where the net's ropes run when it lies on her (drape.py); then out/lies.npz is that net."""
import sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from shapes import *

HER = .75          # her size. What has to fit her goes by it; what a player handles, aims at or steps over doesn't
HALF, HIGH, LEAN, BAIT = 8.5 * HER, 12. * HER, 1.0 * HER, 20. * HER          # HuntNumbers: how far apart the posts stand (half of it), how high they are, how far before them the bait lies; they lean in by so much
UP, SIDE, AHEAD = np.eye(3)[1], np.eye(3)[0], np.eye(3)[2]
ROPE, CORD, GUY, MESH = .050, .020, .032, .034          # half the thickness of the hoisting rope, of cord, of the bracing ropes, of the net's rope
WOOD, WHEEL = HIGH - 1.05, .585          # how high the wood of a post goes, the forged head stands on it; the groove of the wheel, from its axle
ARM = 1.98          # so far outside of a post's foot is the eye that a core is chained to
COLS, DOWN, BACK = 16, 9, 13          # the net: ropes that run down it, meshes before the head rope, meshes behind it
ROWS, FINE = DOWN + BACK + 1, 6          # its ropes across, and how finely the way of a rope is known: places for each mesh
SLOPE = 14          # degrees the head rope falls where it leaves the wheel
BIG = 1.35          # the claws and what they hold: to be seen, and shot at, from 40 m
CORE = .20 * BIG          # half the thickness of the core


def look_along(way, side):
    """Axes as columns: x to the side, y up along the way, z before it."""
    y = unit(A(way, float)); x = unit(A(side, float) - y * (A(side, float) @ y)); return np.stack([x, y, np.cross(x, y)], 1)


class Trap:
    def __init__(s, head=None): s.m, s.at, s.head_file = Model(), {}, head

    # -------------------------------------------------------------------------------------------------------- posts
    def post(s, side):
        """One post with everything on it. It is built on the side where x grows, and mirrored for the other."""
        name, seed = ('post_a', 3) if side > 0 else ('post_b', 11); m, g = s.m, RNG(seed); f, t = A([HALF, 0, 0.]), A([HALF - LEAN, WOOD, 0.])
        line = [f - UP * .9 + SIDE * .08, f, f + (t - f) * .28 + A([.09, 0, .08]), f + (t - f) * .55 + A([-.06, 0, -.09]), f + (t - f) * .8 + A([.03, 0, .04]), t]; stubs = [(.47, 2.1, .16, .085), (.66, 4.4, .30, .075)] if side > 0 else [(.42, 3.6, .30, .09), (.60, 1.0, .18, .075), (.70, 5.0, .12, .06)]
        s.at['post'] = trunk(m, name, line, [(0, .50), (.18, .48), (.45, .41), (.75, .36), (1, .325)], seed, 640, 160, stubs, .32 if side > 0 else .46, crack=1.25); wood = s.at['wood'] = m.skin; near = lambda y: int(np.abs(wood.P[:, 1] - y).argmin())
        for y, h, first in ((3.05, .24, 1.0), (5.55, .20, 2.6)):          # wide bands, framed
            collar(m, name + '.bands', wood, near(y), h, .018, 8, first)
            for o in (-1, 1): collar(m, name + '.bands', wood, near(y + o * h * .60), .055, .024, 0, 0, 'trim', lug=False)
        c, _, r = wood.at(4.15, AHEAD); w = .026; L = tighten(spiral(c - UP * .28, wood.at(4.15)[1], r + .12, .6, 0, 10.2, .56, 40), w, [wood], 200, ds=.034); rope(m, name + '.wound', s.tails(L, [wood], w, .20), w, 'rope', ds=.034, fray=(True, True), seed=seed)          # leather rope wound round it, so that the wood can't split
        s.shoe(m, name, f, wood); s.thrower(m, name, wood); s.release(name); s.tie(name)
        for k in range(8): an = np.radians((30, 38, 92, 86, 150, 180, 268, 330)[k]) + g.uniform(-.12, .12); d = g.uniform(1.35, 1.9); h = g.uniform(.06, .15); boulder(m, name + '.stones', f + A([np.cos(an) * d, h * .25, np.sin(an) * d]), (h * 1.3, h * .8, h), seed * 90 + k, 3)
        for k, (x, z) in enumerate(((HALF + 3.5, -2.6), (HALF + 1.5, -5.4))): s.brace(m, name + '.brace', 6.25 - .20 * k, A([x, 0, z]), seed * 3 + k)          # outwards and back: the net pulls forward when it flies, and nothing may hang before the core
        if side < 0: s.m = mirrored(m)
        flip = A([side, 1, 1.]); s.at = {('axle', side): s.at['axle'] * flip, ('knot', side): s.at['knot'] * flip}

    def blades(s, m, name, wood, n, y0, y1, wide, first=0., thick=.016, what='steel'):
        """Forged tongues that lie on the wood and end in a point."""
        for k in range(n):
            a = first + 2 * np.pi * k / n; P = []
            for y in np.linspace(y0, y1, 9): o = A([np.cos(a), 0, np.sin(a)]); c, _, r = wood.at(y, o); P.append(c + o * (r + thick * .8))
            P = A(P); t = np.linspace(0, 1, 9); sweep(m, name, P, wide * np.interp(t, [0, .35, .8, 1], [1, 1.0, .62, .04]), thick * np.interp(t, [0, .8, 1], [1, .9, .3]), np.cross(UP, A([np.cos(a), 0, np.sin(a)])), what, 12, .8); q = P[2]; o = A([np.cos(a), 0, np.sin(a)]); lathe(m, name, q + o * thick * .8, o, [(0, .024), (.008, .023), (.016, .014), (.019, .0005)], 'trim', 12)

    def shoe(s, m, name, f, wood):
        """What it stands in: a six-sided foot of celestium in a frame, as the Ancients built their lamps, talons that bite into the ground, and an arm outwards that a core is chained to."""
        n = name + '.shoe'; c = f + A([-.02, 0, 0]); first = np.pi / 6; a = prism(m, n, c, [(-.4, 1.10), (.12, 1.10), (.17, 1.04), (.17, .95), (1.06, .69), (1.06, .3)], 6, first, 'steel'); prism(m, n, c, [(-.4, 1.13), (.07, 1.13), (.10, 1.10), (.10, .9)], 6, first, 'trim'); prism(m, n, c, [(1.04, .60), (1.04, .75), (1.08, .79), (1.19, .79), (1.23, .75), (1.26, .66), (1.30, .63), (1.30, .4)], 6, first, 'trim'); prism(m, n, c, [(.15, .8), (.15, 1.01), (.22, 1.00), (.25, .93), (.25, .8)], 6, first, 'trim')
        for k in range(6):          # the frame along its edges, and a boss in each field
            o = A([np.cos(a[k]), 0, np.sin(a[k])]); e = np.cross(UP, o); sweep(m, n, np.stack([c + o * r + UP * y for y, r in ((.20, .955), (.6, .838), (1.06, .705))]), .055, .034, e, 'trim', 8, .8)
            b = a[k] + np.pi / 6; o = A([np.cos(b), 0, np.sin(b)]); q = np.cos(np.pi / 6); N = unit(o * .86 + UP * .29 * q); at = c + o * .815 * q + UP * .63; lathe(m, n, at - N * .02, N, [(0, .185), (.032, .185), (.040, .172), (.040, .150), (.024, .140), (.024, .10), (.045, .086), (.066, .05), (.072, .0005)], 'trim', 36)
            for an in (0, np.pi / 2, np.pi, 1.5 * np.pi): v = np.cos(an) * np.cross(N, UP) + np.sin(an) * unit(np.cross(np.cross(N, UP), N)); lathe(m, n, at + v * .235 + N * .0, N, [(0, .018), (.010, .016), (.015, .0005)], 'trim', 10)
        for d in (60, 120, 240, 300):          # talons
            o = A([np.cos(np.radians(d)), 0, np.sin(np.radians(d))]); P = smooth([c + o * r + UP * y for r, y in ((.86, .22), (1.10, .38), (1.36, .40), (1.58, .22), (1.67, -.06), (1.68, -.32))], .03); t = np.linspace(0, 1, len(P)); sweep(m, n, P, np.interp(t, [0, .25, .6, 1], [.13, .115, .085, .015]), np.interp(t, [0, .25, .6, 1], [.10, .10, .075, .012]), np.cross(UP, o), 'steel', 16, .45)
            k = int(len(P) * .30); T = unit(P[k + 1] - P[k - 1]); lathe(m, n, P[k] - T * .035, T, [(0, .10), (0, .146), (.015, .156), (.055, .156), (.07, .146), (.07, .10)], 'trim', 20)
        P = smooth([c + SIDE * x + UP * y for x, y in ((.80, .26), (1.15, .40), (1.62, .36), (ARM + .02, .34), (ARM + .32, .24), (ARM + .50, .02), (ARM + .54, -.35))], .03); t = np.linspace(0, 1, len(P)); sweep(m, n, P, np.interp(t, [0, .3, .62, .85, 1], [.17, .13, .12, .09, .015]), np.interp(t, [0, .3, .62, .85, 1], [.12, .10, .095, .075, .012]), AHEAD, 'steel', 18, .55)
        for x in (1.02, 1.55): k = int(np.abs(P[:, 0] - c[0] - x).argmin()); T = unit(P[k + 1] - P[k - 1]); sweep(m, n, np.stack([P[k] - T * .05, P[k] - T * .042, P[k] + T * .042, P[k] + T * .05]), A([.155, .165, .165, .155]) * (1.04 - .06 * x), A([.125, .135, .135, .125]) * (1.04 - .06 * x), AHEAD, 'trim', 18, .6)
        eye = c + SIDE * ARM + UP * .34; u = np.linspace(-.3, np.pi + .3, 26); sweep(m, n, eye + UP * .075 + np.outer(np.sin(u) * .095, UP) + np.outer(np.cos(u) * .085, SIDE), .026, .022, AHEAD, 'trim', 14, .35); s.at['eye'] = eye + UP * .150; s.blades(m, n, wood, 6, 1.22, 2.05, .125, 0.)

    def thrower(s, m, name, wood):
        """The head: a socket that grips the wood, a fork with a great wheel for the hoisting rope, and round that a crescent of two blades. When the core's force runs up the rope, the wheel throws the net."""
        n = name + '.head'; top = wood.P[-1]; T = unit(wood.P[-1] - wood.P[-8]); R = float(np.median(wood.G[-12:])) + .012; C = top + UP * 1.03; C = A([top[0], C[1], 0.]); s.at['axle'] = C; Z = AHEAD
        lathe(m, n, top, T, [(-.62, R - .05), (-.62, R + .030), (-.58, R + .042), (-.52, R + .042), (-.48, R + .026), (-.13, R + .040), (-.09, R + .075), (.02, R + .085), (.06, R + .05), (.10, R - .03), (.17, .20), (.19, .0005)], 'steel', 48)
        for h, e in ((-.55, .045), (-.035, .090)): ring(m, n, top + T * h, T, R + e, .018, 'trim', 64, 10)
        for k in range(8): a = 2 * np.pi * (k + .5) / 8; B = turn_to(T); o = np.cos(a) * B[:, 0] + np.sin(a) * B[:, 2]; lathe(m, n, top - T * .31 + o * (R + .030), o, [(0, .034), (.010, .032), (.018, .020), (.022, .0005)], 'trim', 12)
        s.blades(m, n, wood, 6, top[1] - .56, top[1] - 1.30, .115, np.pi / 6)
        # the wheel
        lathe(m, n, C, Z, [(-.080, .49), (-.080, .655), (-.058, .660), (-.036, WHEEL), (.036, WHEEL), (.058, .660), (.080, .655), (.080, .49), (-.080, .49)], 'steel', 72)
        for z in (-1, 1): ring(m, n, C + Z * z * .078, Z, .640, .017, 'trim', 72, 8); ring(m, n, C + Z * z * .078, Z, .505, .013, 'trim', 72, 8)
        ring(m, n, C, Z, .305, .024, 'trim', 60, 10)
        for k in range(6): a = 2 * np.pi * k / 6 + .2; P = smooth([C + r * A([np.cos(a + b), np.sin(a + b), 0]) for r, b in ((.10, 0), (.22, .10), (.36, .10), (.505, -.04))], .02); t = np.linspace(0, 1, len(P)); sweep(m, n, P, np.interp(t, [0, .5, 1], [.050, .032, .050]), .030, np.cross(Z, unit(P[-1] - P[0])), 'steel', 12, .6)
        lathe(m, n, C, Z, [(-.262, .0005), (-.260, .035), (-.245, .058), (-.215, .066), (-.205, .10), (-.125, .10), (-.115, .125), (.115, .125), (.125, .10), (.205, .10), (.215, .066), (.245, .058), (.260, .035), (.262, .0005)], 'trim', 32)
        for z in (-1, 1):          # the fork, and the crescent before and behind the wheel
            q = C + Z * z * .165; sweep(m, n, np.stack([q - UP * h for h in (1.02, .80, .45, .12, -.02)]), A([.17, .125, .085, .105, .07]), .030, SIDE, 'steel', 14, .75); lathe(m, n, q - Z * z * .034, Z * z, [(0, .05), (0, .135), (.012, .145), (.056, .145), (.068, .135), (.068, .05)], 'steel', 32)
            t = np.linspace(-1, 1, 81); a = np.radians(270 + 138 * t); r = .885 + .25 * np.abs(t) ** 3.2; O = np.stack([np.cos(a), np.sin(a), 0 * a], 1); w = .135 * (1 - .80 * np.abs(t) ** 1.5) * np.interp(np.abs(t), [.93, 1], [1, .12]); P = q + O * r[:, None]; sweep(m, n, P, w, .026 * np.interp(np.abs(t), [.8, 1], [1, .35]), O, 'steel', 14, .8)
            for sg in (-1, 1): L = P + O * (w * sg * .94)[:, None]; V, F, uv = tube(L[3:-3], .0135, 8); m.add(n, V, F, 'trim', uv)
            for b in np.linspace(-.72, .72, 9): k = int((b + 1) * 40); lathe(m, n, P[k] + Z * z * .022, Z * z, [(0, .030), (.012, .028), (.020, .016), (.024, .0005)], 'trim', 12)
        for t in (-.64, .64): a = np.radians(270 + 138 * t); r = .885 + .25 * abs(t) ** 3.2; p = C + r * A([np.cos(a), np.sin(a), 0]); lathe(m, n, p, Z, [(-.235, .0005), (-.232, .022), (-.215, .036), (-.195, .036), (-.19, .024), (.19, .024), (.195, .036), (.215, .036), (.232, .022), (.235, .0005)], 'trim', 16)

    def tie(s, name):
        """Two strips of leather at the claw, so that one finds it."""
        e, u = s.at['strips']
        for k, (x, long, wide) in enumerate(((-1, .85, .11), (1, .62, .09))): s.rag(s.m, e + u * .035 + SIDE * .02 * x + AHEAD * .030 * x, long, wide, k)
        ring(s.m, 'knot.rag', e + u * .035, u, .052, .016, 'strap', 24, 8, 1.)

    def lash(s, m, name, c, cp, rp, cs, rs, things, seed, r=.028, turns=4):
        """Square lashing: turns that run before the spar and behind the post, then a few between the two that pull it tight."""
        at = A([cp[0], cs[1], 0.]); P = []; zs, zp = cs[2], cp[2]; z0 = (zs - rs + zp + rp) / 2
        for k in range(turns):
            a, b = rp + r * (1.3 + 2 * k), rs + r * (1.3 + 2 * k); f, h = zs + rs + r * 1.5, zp - rp - r * 1.5
            P += [(a, -b, z0), (a, -b * .5, f), (a, b * .5, f), (a, b, z0), (a * .55, b, h), (-a * .55, b, h), (-a, b, z0), (-a, b * .5, f), (-a, -b * .5, f), (-a, -b, z0), (-a * .55, -b, h), (a * .55, -b, h)]
        a, b = rp + r * 2 * turns, rs + r * 2 * turns
        for k in range(3): P += [(x * (a + .05), y * (b + .05), z0 + (k - 1) * r * 1.2) for x, y in ((1, -1), (1, 1), (-1, 1), (-1, -1))]
        P += [(a + .07, -b - .06, z0 + .06), (a + .12, -b - .22, z0 + .13)]; L = tighten(smooth(A(P) + at, .03), r, things, 300, ds=.030, sinks=.15); L = s.droops(L, r, .32); rope(m, name, L, r, 'rope', ds=.034, sides=8, fray=(False, True), seed=seed)

    def droops(s, L, r, long, end=-1, down=UP * -1., floor=None):
        """The loose end hangs down."""
        L = L if end == -1 else L[::-1]; T = unit(L[-1] - L[-4]); t = np.linspace(0, 1, 10)[1:, None]; D = L[-1] + T * long * .55 * t * (1 - .45 * t) + down * long * t ** 1.7
        if floor is not None: D[:, 1] = np.maximum(D[:, 1], floor)
        L = np.vstack([L, D]); return L if end == -1 else L[::-1]

    def tails(s, L, things, r, long):
        out = []
        for e, f in ((0, 3), (-1, -4)):
            o, w = things[0].off(L[[e]]); T = unit(L[e] - L[f]); t = np.linspace(0, 1, 9)[1:, None]; out.append(L[e] + (T * .5 + w[0] * .55) * long * .5 * t - UP * long * t ** 1.5)
        return np.vstack([out[0][::-1], L, out[1]])

    def peg(s, m, name, at, way, high, r, seed, deep=1.):
        """A stake driven in. A forged ring keeps its head from splitting under the hammer."""
        way = unit(A(way, float)); a, b = A(at) - way * deep, A(at) + way * high; pole(m, name, a, b, r * 1.02, r * .94, seed, bark=.42, rings=100, sides=48, bend=.004, top=None); skin = m.skin; P, U, W, G = skin.P, skin.U, skin.W, skin.G; n = G.shape[1]; g = RNG(seed); an = np.arange(n) * 2 * np.pi / n; T = unit(P[-1] - P[-2]); o = np.cos(an)[:, None] * U[-1] + np.sin(an)[:, None] * W[-1]; q = np.stack([np.cos(an), np.sin(an)], 1)
        j = r * (.10 * noise(np.c_[q * 2.3, 0 * an + seed]) + .13 * np.abs(noise(np.c_[q * 6, 0 * an + seed]))); prof = [(-.10, .97), (.10, 1.00), (.26, 1.03), (.34, .96), (.36, .80), (.33, .45), (.36, .02)]          # beaten flat, a little over the ring
        V = np.concatenate([P[-1] + T * (h * r + (j[:, None] if k > 1 else 0)) + o * (G[-1] * f + (j * .5 if 1 < k < 5 else 0))[:, None] for k, (h, f) in enumerate(prof)]); F = grid(len(prof), n, True); m.add(name, V, F, 'wood', np.stack([np.tile(an / 6.283, len(prof)), np.repeat([p[0] * r for p in prof], n)], 1)); i = int(np.abs(((P - P[-1]) @ T) + r * .75).argmin()); collar(m, name, skin, i, r * .62, r * .10, 0, 0, lug=False); return skin

    def hitch(s, m, name, post, at, r, far, axis=UP, seed=0, what='rope', strands=False, tail=.22, steps=240, upto=None):
        """A clove hitch round a post, its long end straight to `far`, or only so many metres of that. Gives the place where the drawn rope ends."""
        c, rp = at; pull = unit(A(far) - c); B = turn_to(axis); p = pull - (pull @ B[:, 1]) * B[:, 1]; p = unit(p); R = rp + 2.2 * r; ang0 = np.arctan2(p @ B[:, 2], p @ B[:, 0]) - np.pi / 2; turns = 2.35; T = []
        for t in np.linspace(0, 1, int(30 * turns)):
            a = ang0 + t * 2 * np.pi * turns; k = t * turns; h = np.interp(k, [0, .85, 1.35, turns], [1.25 * r, 1.25 * r, -1.25 * r, -1.0 * r]); q = R + (2.1 * r if .85 < k < 1.35 else 0) - (1.4 * r if k > turns - .2 else 0); T.append(c + q * (np.cos(a) * B[:, 0] + np.sin(a) * B[:, 2]) + h * B[:, 1])
        T = A(T); far = A(far, float); long = np.linalg.norm(far - T[0]); near = min(long, upto or 1.3); q = far
        for n in (50, steps):          # first roughly, to see where it leaves the post; then with its long end laid the way it really runs
            o = T[0] if n == 50 else L[np.nonzero(post.off(L)[0] < 1.6 * r)[0][0]]; q = o + unit(far - o) * near; L = tighten(np.vstack([[q * (1 - k) + T[0] * k for k in (0, .3, .6, .9)], T]), r, [post], n, ds=max(.85 * r, .02), sinks=.12)
        if not upto and long > near + .05: L = np.vstack([along(np.stack([far, q]), .2)[:-1], L])
        L = s.droops(L, r, tail, floor=r); rope(m, name, L, r, what, strands, 8, ds=1.2 * r, fray=(False, True), seed=seed); return L[0]

    def brace(s, m, name, y, foot, seed):
        wood = s.at['wood']; c, _, r = wood.at(y, SIDE); lean = unit(A([foot[0] - HALF, 14., foot[2]])); post = s.peg(m, name + '.peg', foot, lean, .56, .080, seed + 5); h = foot + lean * .17; way = unit(h - c)
        a = s.hitch(m, name, wood, (c, r), GUY, h, seed=seed, upto=1.2); s.hitch(m, name, post, (h, .080), GUY, a, lean, seed + 1); b = h
        # a stick twisted into it near the ground: that is how they pulled it tight
        q = a + (b - a) * .80; e = unit(np.cross(way, UP)); pole(m, name + '.stick', q - e * .22, q + e * .26, .022, .018, seed + 9, bark=.1, rings=30, sides=16, bend=.01); L = tighten(spiral(q - way * .09, way, GUY + .05, 0, 0, 5, .18, 22), .013, [Round([q - way * .3, q + way * .3], GUY), Round([q - e * .25, q + e * .25], .022)], 60, ds=.018); rope(m, name + '.stick', L, .013, 'cord', ds=.024, sides=7)

    # -------------------------------------------------------------------------------------------------------- what is shot at
    def release(s, name):
        """The hoisting rope comes down from the wheel and ends at a forged claw. A second claw comes up on a chain from the arm of the foot. What makes the two hold on to each other is the core between them: whoever breaks it lets the net go."""
        m = s.m; C, hold = s.at['axle'], s.at['eye']; R = WHEEL + ROPE; d = hold - C; on = np.arctan2(d[1], d[0]) + np.arccos(R / np.linalg.norm(d[:2])); top = C + R * A([np.cos(on), np.sin(on), 0]); way = unit(hold - top); t = (2.62 - top[1]) / way[1]; K = top + way * t; s.at['knot'] = K; B = look_along(-way, SIDE); q = BIG; rim = .305 * q
        # the core: a ball that is never still, and three thin rings round it
        V, F = icosphere(5); m.add('knot.core', K + V * (CORE * (1 + .035 * fbm(V * 2.6, 4)))[:, None], F, 'core', V[:, :2])
        for n, R in (((.25, 1, .1), 1.13), ((1, .45, -.3), 1.20), ((-.4, .35, 1), 1.27)): ring(m, 'knot.core', K, B @ unit(A(n, float)), CORE * R, .008, 'core', 72, 8)
        ring(m, 'knot.cage', K, B[:, 1], rim - .012 * q, .024 * q, 'trim', 72, 12)          # the hoop both claws take hold of
        for k in range(12): a = 2 * np.pi * (k + .5) / 12; o = B @ A([np.cos(a), 0, np.sin(a)]); lathe(m, 'knot.cage', K + o * (rim + .004), o, [(0, .0005), (0, .022), (.016, .020), (.026, .0005)], 'steel', 8)
        eyes = []
        for sg, turn in ((1, 0.), (-1, np.pi / 3)):
            u = B[:, 1] * sg; tag = 'knot.upper' if sg > 0 else 'knot.lower'
            for k in range(3):          # its fingers: round the ball, over the hoop, and in under it
                a = turn + 2 * np.pi * k / 3 + .5; o = B @ A([np.cos(a), 0, np.sin(a)]); L = smooth([K + (u * h + o * x) * q for h, x in ((.50, .030), (.455, .085), (.36, .195), (.24, .280), (.10, .330), (-.005, .336), (-.055, .305), (-.052, .258), (-.02, .238))], .014); t = np.linspace(0, 1, len(L)); sweep(m, tag, L, q * np.interp(t, [0, .2, .55, .8, 1], [.046, .050, .040, .030, .006]), q * np.interp(t, [0, .3, .8, 1], [.020, .017, .015, .004]), np.cross(u, o), n=16, square=.5)
            lathe(m, tag, K + u * .40 * q, u, A([(0, .0005), (0, .030), (.02, .052), (.055, .066), (.085, .070), (.10, .062), (.108, .046), (.135, .040), (.150, .052), (.165, .052), (.180, .036), (.205, .030), (.21, .0005)]) * q, 'trim', 28); e = K + u * .685 * q; ring(m, tag, e, B[:, 2], .088 * q, .021 * q, 'steel', 40, 12, 1.12); eyes.append(e + u * .088 * 1.12 * q)
        # the rope goes through the upper eye, comes back beside itself and is tied there twice
        u, N = B[:, 1], B[:, 2]; w = ROPE + .021 * q; a = np.linspace(0, np.pi, 12); P = [eyes[0] + u * h + N * n for h, n in ((.66, ROPE), (.46, ROPE), (.28, ROPE * 1.05), (.13, w * .95))] + [eyes[0] + N * np.cos(b) * w - u * np.sin(b) * w for b in a] + [eyes[0] + u * h - N * n for h, n in ((.13, w * .95), (.28, ROPE * 1.05), (.46, ROPE), (.58, ROPE * 1.3), (.68, ROPE * 2.4))]
        P = along(np.vstack([C + (WHEEL + ROPE) * np.stack([np.cos(q_ := np.linspace(np.radians(90 + SLOPE), on, 30)), np.sin(q_), 0 * q_], 1), hangs(top, P[0], .008, 40)[1:-1], P]), .02); rope(m, 'knot.upper', P, ROPE, 'rope', True, fray=(False, True), seed=41); near = Round(P[-90:], ROPE)
        for h in (.21, .42): Q = tighten(spiral(eyes[0] + u * h, u, .16, .4, 0, 5, .085, 26), .013, [near], 90, ds=.02, sinks=.2); rope(m, 'knot.upper', s.droops(Q, .013, .07), .013, 'cord', ds=.022, sides=7)
        # a chain from the lower eye to the anchor, each link across the one before it
        a, b, r = eyes[1], hold, .017; n = max(3, int(round((np.linalg.norm(a - b) + .02) / .128)) | 1); step = (np.linalg.norm(a - b) + 2 * r + .036) / n; d = unit(b - a)
        for k in range(n):
            c = a - d * .034 + d * step * (k + .5); x = N if k % 2 == 0 else np.cross(d, N); h = step / 2 + r * 1.05; f = np.linspace(0, 2 * np.pi, 33); L = c + np.outer(np.sign(np.sin(f)) * (np.abs(np.sin(f)) ** .8 * .046), x) + np.outer(np.sign(np.cos(f)) * np.abs(np.cos(f)) ** .75 * h, d); V, F, uv = tube(along(L, n=40), r, 10, False); m.add('knot.lower', V, F, 'steel', uv)
        s.at['strips'] = eyes[1], u

    def rag(s, m, at, long, wide, k):
        """A torn strip, tied to it so that one finds the place again. A little wind is in it."""
        g = RNG(80 + k); n, w = 60, 11; t = np.linspace(0, 1, n); x = np.linspace(-1, 1, w); d = unit(A([.8, 0, .55 - .5 * k])); e = unit(np.cross(d, UP)); a = np.radians(18 + 30 * t + 26 * np.sin(5.2 * t + 1.7 * k)); step = long / n; C = A(at) + np.cumsum(np.outer(np.sin(a) * step, d) - np.outer(np.cos(a) * step, UP) + np.outer(np.sin(4 * t + 2 * k) * .25 * step, e), 0)
        T = unit(np.gradient(C, axis=0)); tw = .9 * np.sin(2.1 * t + k) * np.interp(t, [0, .3, 1], [.2, 1, 1]); E = unit(np.cross(T, np.cross(np.broadcast_to(e, T.shape), T))); N0 = np.cross(T, E); E, N = np.cos(tw)[:, None] * E + np.sin(tw)[:, None] * N0, np.cos(tw)[:, None] * N0 - np.sin(tw)[:, None] * E; W = wide / 2 * np.interp(t, [0, .06, .25, .8, 1], [.30, .42, 1, .86, .66]); edge = 1 + .10 * noise(np.stack([t * 14, 0 * t + k, 0 * t], 1))
        fold = .014 * np.sin(3.1 * x[None] + 3 * t[:, None] + k) + .05 * np.exp(-t[:, None] / .08) * np.abs(x[None]) * wide / .1 * .4; V = C[:, None] + E[:, None] * ((W * edge)[:, None] * x[None])[..., None] + N[:, None] * fold[..., None]; q = grid(n, w, False)
        cut = int(n * .74); q = q[~((np.repeat(np.arange(n - 1), w - 1) >= cut) & (np.tile(np.arange(w - 1), n - 1) == w // 2 + (k % 2)))]; j = np.arange(n)[:, None] >= cut; V = V + E[:, None] * (np.where(j, np.where(np.arange(w)[None] <= w // 2 + (k % 2), -1, 1) * (t[:, None] - t[cut]) * wide * .55, 0))[..., None]; V[-1] += T[-1] * g.uniform(-.05, .03, w)[:, None]          # it is split at its end
        V = V.reshape(-1, 3); th = np.repeat(N, w, 0) * .0035; z = len(V); q = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); E2 = np.vstack([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 0]]]); have = set((E2[:, 0] * z + E2[:, 1]).tolist()); rim = A([(a_, b_) for a_, b_ in E2 if int(b_) * z + int(a_) not in have]); side = np.concatenate([np.stack([rim[:, 0], rim[:, 0] + z, rim[:, 1] + z], 1), np.stack([rim[:, 0], rim[:, 1] + z, rim[:, 1]], 1)])
        m.add('knot.rag', np.vstack([V + th, V - th]), np.vstack([q, q[:, ::-1] + z, side]), 'strap', np.tile(np.stack([np.tile(x, n), np.repeat(t * long, w)], 1), (2, 1)))

    # -------------------------------------------------------------------------------------------------------- the net
    def head(s, u):
        """The head rope from wheel to wheel: it carries all of the net."""
        R, q = WHEEL + ROPE, np.radians(90 + SLOPE); on = A([np.cos(q), np.sin(q), 0]) * R; b, a = s.at['axle', 1] + on, s.at['axle', -1] + on * [-1, 1, 1]; t = (A(u) * .5 + .5)[..., None]; w = np.clip(1 - A(u) ** 2, 0, 1)[..., None]; return a * (1 - t) + b * t - UP * np.tan(np.radians(SLOPE)) * (b[0] - a[0]) / 4 * w

    WIDE = .80          # the part of the head rope that carries the net

    def sheet(s, u, v):
        """How it hangs. u -1 to 1 across; v from -BACK (on the ground behind) over 0 (the head rope) to DOWN (the weights)."""
        u, v = np.broadcast_arrays(A(u, float), A(v, float)); H = s.head(u * s.WIDE); f = np.clip(v / DOWN, 0, 1)[..., None]; b = np.clip(-v / BACK, 0, 1)[..., None]
        low = np.stack([u * 6.6 * HER, 1.12 + .08 * np.cos(u * 11) + .10 * u ** 2, 0 * u + .42], -1); F = H * (1 - f) + low * f; F[..., 0] *= 1 - .03 * np.sin(np.pi * f[..., 0]); F[..., 2] += .36 * np.sin(np.pi * f[..., 0] ** .8) * (1 - .6 * u ** 2) + .08 * np.sin(5 * u + 2.4 * v / 3) * np.sin(np.pi * f[..., 0])
        gnd = np.stack([u * 6.7 * HER, 0 * u + .09, 0 * u - 6.7 * HER], -1); G = H * (1 - b) + gnd * b; q = b[..., 0]; G[..., 1] -= 3.4 * q * (1 - q) * (1 + .12 * np.cos(4 * u)); G[..., 0] *= 1 - .05 * np.sin(np.pi * q); G[..., 1] = np.maximum(G[..., 1], .08)
        return np.where((v >= 0)[..., None], F, G)

    def hanging(s):
        """Where its ropes run while it hangs: those down it [column, place], and those across it [row, place]; and which way is down for what drips."""
        c, r = np.linspace(-1, 1, (COLS - 1) * FINE + 1), np.linspace(-BACK, DOWN, (ROWS - 1) * FINE + 1); D, X = s.sheet(c[::FINE, None], r[None]), s.sheet(c[None], r[::FINE, None]); t = (np.arange(len(c)) % FINE) / FINE; X[..., 1] -= (.05 * 4 * t * (1 - t))[None]          # the ropes across sag a little from knot to knot
        cc, rr = np.broadcast_arrays(c[::FINE, None] * 25, r[None] * .9); n = np.stack([noise(np.stack([rr, cc, 0 * rr + 7 * k], -1)) for k in range(3)], -1) * np.where(np.arange(len(r)) % FINE, .014, 0)[None, :, None]; return D + n, X

    def net(s):
        m = s.m; rope(m, 'net.head', s.head(np.linspace(-1, 1, 90)), ROPE, 'rope', True); D, X = s.hanging(); s.woven(D, X)
        for i in range(0, COLS, 3):          # behind it is held open by cords to pegs; they slip off when it flies
            p = X[0, i * FINE]; at = A([p[0] * 1.01, 0, p[2] - .42]); lean = unit(A([0, 1., -.42])); post = s.peg(m, 'pegs', at, lean, .36, .066, 300 + i); h = at + lean * .12; s.hitch(m, 'pegs', post, (h, .066), .024, p, lean, 310 + i, tail=.12); w = MESH * 1.5; L = tighten(spiral(p - SIDE * .04, SIDE, .11, 0, 0, 2.5, .08, 22), .020, [Round([p - SIDE * .3, p + SIDE * .3], w)], 50, ds=.03); rope(m, 'pegs', L, .020, 'rope', ds=.03, sides=7)

    def woven(s, D, X, lies=False):
        """The net along these ways: a rope across goes round every rope down it once and a half, those down go round the head rope and round the hems. The coat has made them uneven; it hangs from them in drops that have set."""
        m, g = s.m, RNG(2); axis = lambda P, k: unit(P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]); rc = lambda i: MESH * (1.35 if i in (0, COLS - 1) else 1.); hem = MESH * 1.5
        for i in range(COLS):          # ------ down
            P, r, h = D[i].copy(), rc(i), BACK * FINE; c = P[h]; T = axis(X[BACK], i * FINE); a, b = unit(P[h - 1] - c), unit(P[h + 1] - c); N = -(a + b); N -= T * (N @ T); Z = unit(np.cross(T, unit(P[h + 1] - P[h - 1]))); Z = Z if Z[1] > 0 else -Z; N = unit(N) if np.linalg.norm(N) > .35 else Z; S = np.cross(T, N); S = S if b @ S > a @ S else -S; w = ROPE + r * .95; q = np.linspace(np.pi, -2 * np.pi, 26); turn = c + np.outer(np.cos(q) * w, S) + np.outer(np.sin(q) * w, N) + np.outer(np.linspace(-1.6, 1.6, 26) * r, T)
            for k in range(1, 4): P[h - k] += -S * w * (1 - k / 4) * .8 - T * 1.6 * r * (1 - k / 4); P[h + k] += S * w * (1 - k / 4) * .8 + T * 1.6 * r * (1 - k / 4)
            ends = []
            for e, row in ((0, 0), (len(P) - 1, ROWS - 1)):          # round the hem twice, and the end hangs loose
                c, t, d = P[e], axis(X[row], i * FINE), unit(P[e] - P[e + (1 if e == 0 else -1)]); d = unit(d - t * (d @ t)); o = np.cross(t, d); o = o if (o[1] > 0) == lies or not lies and o[2] > 0 else -o; w = hem + r * .92; q = np.linspace(0, 4 * np.pi, 34); C = c + np.outer(np.cos(q) * w, o) + np.outer(np.sin(q) * w, d) + np.outer(np.linspace(-1.05, 1.05, 34) * r, t); C[:, 1] = np.maximum(C[:, 1], r * .8); ends.append(s.droops(C, r, .13, floor=r * .8))
            s.coated('net.down', np.vstack([ends[0][::-1], P[1:h], turn, P[h + 1:-1], ends[1]]), r, 100 + i, near=[P[k * FINE] for k in range(ROWS)])
        for v in range(ROWS):          # ------ across
            Q = X[v]
            if v == BACK: continue
            if v in (0, ROWS - 1): t0, t1 = unit(Q[0] - Q[1]), unit(Q[-1] - Q[-2]); L = np.vstack([Q[:1] + t0 * .22, Q, Q[-1:] + t1 * .22]); L[:, 1] = np.maximum(L[:, 1], hem); s.coated('net.hem', L, hem, 300 + v, True); [lathe(m, 'net.hem', e - w * .10, w, [(0, .0005), (0, hem * 1.12), (.008, hem * 1.24), (.035, hem * 1.24), (.043, hem * 1.12), (.10, hem * 1.10), (.125, hem * .8), (.13, .0005)], 'steel', 20) for e, w in ((L[0], t0), (L[-1], t1))]; continue
            P = []
            for i in range(COLS):
                k = i * FINE; c = Q[k]; x = axis(Q, k); y = axis(D[i], v * FINE); z = unit(np.cross(x, y)); y = np.cross(z, x); w = (rc(i) + MESH) * .97; q = np.linspace(np.pi, -2 * np.pi, 19); C = c + np.outer(np.cos(q) * w, x) + np.outer(np.sin(q) * w, z) + np.outer(np.linspace(1.55, -1.55, 19) * MESH, y)
                if i: S = Q[k - FINE + 1:k].copy(); f = np.arange(1, FINE) / FINE; S += (P[-1][-1] - Q[k - FINE])[None] * np.clip(1 - f * 2.4, 0, 1)[:, None] * .8 + (C[0] - c)[None] * np.clip(1 - (1 - f) * 2.4, 0, 1)[:, None] * .8; P.append(S)
                P.append(C)
            P = np.vstack(P); P = s.droops(s.droops(P, MESH, .12, 0, floor=.03), MESH, .12, floor=.03); s.coated('net.across', P, MESH, 200 + v)
        for n in range(150):          # drops of the coat that ran down and set
            L = D[g.integers(COLS)] if n % 2 else X[g.choice([k for k in range(1, ROWS - 1) if k != BACK])]; k = g.integers(1, len(L) - 1); p = L[k] + (L[k + 1] - L[k]) * g.uniform(); long = g.uniform(.05, .17); r = g.uniform(.012, .019)
            if p[1] > .4: V, F, uv = tube(np.stack([p - UP * (MESH * .55 + long * h) for h in (0, .12, .35, .65, .82, .94, 1.)]), r * A([1.9, 1.25, .72, .62, .85, .75, .2]), 8); m.add('net.drops', V, F, 'net', uv)
        for i in (0, 2, 3, 5, 7, 8, 10, 12, 13, 15): s.weight(X[-1], i, i in (0, 5, 10, 15), lies, g)
        for i in (1, 4, 7, 8, 11, 14): s.weight(X[0], i, False, True, g)

    def coated(s, name, P, r, seed, plain=False, near=None):
        """A rope of twisted leather that was drawn through the gel: thicker here, thinner there, lumps where it gathered."""
        P = P[np.r_[True, np.linalg.norm(np.diff(P, axis=0), axis=1) > 2e-3]]; P = along(P, .035); d = np.arange(len(P)) * .035; q = np.stack([d, 0 * d + seed * 7.7, 0 * d], 1); f = 1 + .07 * noise(q * 3.1) + .06 * noise(q * 9) + .34 * np.clip(noise(q * .9 + 3) * 1.9 - .55, 0, 1) * (1 + .4 * noise(q * 14)); k = int(0); V, F, uv = tube(P, r * f, 9); s.m.add(name, V, F, 'net', uv)

    def weight(s, H, i, three, lies, g):
        """Celestium at the hem: a bar, or three tied together, in a harness of leather. H: the way of the hem."""
        m, n = s.m, 'net.weights'; p = H[i * FINE]; t = unit(H[min(i * FINE + 1, len(H) - 1)] - H[max(i * FINE - 1, 0)]); r = .017; half = A([.066, .051, .225]) * g.uniform(.95, 1.05); lies = lies and p[1] < .6
        if lies: a = g.uniform(-.5, .5); f = unit(t * A([1, 0, 1])); L = unit(f * np.sin(a) + np.cross(UP, f) * np.cos(a)); c = p + np.cross(UP, f) * g.uniform(-.05, .05); B = look_along(UP, np.cross(UP, L)); c = A([c[0], half[1] + .004 + (.02 if three else 0), c[2]])
        else: L = unit(-UP + t * g.uniform(-.05, .05)); drop = .17 + half[2]; c = p - UP * drop; o = unit(np.cross(L, t)); B = np.stack([np.cross(o, L), o, L], 1)
        bars = []; spots = [(-half[0] * 1.12, 0), (half[0] * 1.12, 0), (0, half[1] * 1.98)] if three else [(0, 0)]
        for k, (x, y) in enumerate(spots): bars.append(bar(m, n, c + B[:, 0] * x + B[:, 1] * y + B[:, 2] * g.uniform(-.012, .012) * three, B, half, i * 3 + k))
        # the leather round it: two bands across, one along it, and the loop that goes up to the hem
        w, h = (half[0] * 2.25, half[1] * 3.0) if three else (half[0] * 1.06, half[1]); mid = c + B[:, 1] * (half[1] * 1.0 if three else 0); N = A([[0, 1, 0], [0, -1, 0], [1, .62 if three else .17, 0], [-1, .62 if three else .17, 0]]); D = [h if not three else half[1] * 1.98, half[1] * 2.0 if three else h, w * .80 if three else w * .96, w * .80 if three else w * .96]; hull = Hull(mid, np.vstack([N, [[0, 0, 1], [0, 0, -1]]]) @ B.T, D + [half[2] * 1.02] * 2)
        for z in (-.52, .52): Q = tighten(spiral(mid + B[:, 2] * (z * half[2] - .025), B[:, 2], w * 1.7, g.uniform(0, 6), 0, 3.1, .055, 40), r, [hull], 110, ds=.02); rope(m, n, s.droops(Q, r, .05, floor=.015), r, 'strapcord', ds=.024, sides=7)
        q = np.linspace(-np.pi / 2, 1.5 * np.pi, 60); P = mid + np.outer(-np.cos(q - np.pi / 2 + np.pi) * 0, SIDE) + np.outer(np.sin(q) * half[2] * 1.35, B[:, 2]) + np.outer(np.cos(q) * h * 1.7, B[:, 1]); P = np.vstack([P, P[1:3]]); Q = tighten(P, r, [hull], 60, ds=.022); rope(m, n, Q, r, 'strapcord', ds=.026, sides=7)
        R = MESH * 1.5; ends = [p, p]
        if lies: far = p - t * .0; Q = tighten(spiral(p - t * .05, t, R + .05, 0, 0, 3, .10, 22), r, [Round([p - t * .3, p + t * .3], R)], 50, ds=.026); rope(m, n, Q, r, 'strapcord', ds=.028, sides=7)
        else:
            a = c - L * half[2]; loop = [p + t * .035 - UP * R, p + t * .05 + o * (R + .03), p + t * .03 + UP * (R + .03), p - o * (R + .03), p - t * .03 - UP * R]; P = np.vstack([[a + B[:, 1] * .0 + L * .0], [a - L * .05], loop, [a - L * .05], [a]]); Q = tighten(smooth(P, .02), r, [Round([p - t * .4, p + t * .4], R)], 60, ds=.022); rope(m, n, Q, r, 'strapcord', ds=.026, sides=7); Q = tighten(spiral(a - L * .075, L, .07, 0, 0, 4, .06, 20), r * .8, [Round([a + L * .02, a - L * .14], r * 1.9)], 40, ds=.018); rope(m, n, Q, r * .8, 'strapcord', ds=.022, sides=7)

    # -------------------------------------------------------------------------------------------------------- the bait
    def bait(s):
        """A stake with a cross-piece. The head of a young dragon hangs from it by its horns (in the game: the game's own, here ours, smaller), and beside it a flask of the essence."""
        m = s.m; at = A([0, 0, BAIT]); lean = unit(A([.03, 1., -.09])); top = 2.55; pole(m, 'bait.stake', at - lean * .9, at + lean * (top + .33), .125, .095, 41, bark=.45, rings=260, sides=90, bend=.012, stubs=((.50, 4.0, .10, .032),)); post = m.skin; i = int(np.abs(post.P[:, 1] - top - .22).argmin()); collar(m, 'bait.bands', post, i, .07, .010, 6, .3, lug=False); c, _, r = post.at(top, AHEAD); z = c[2] + r + .068
        pole(m, 'bait.cross', A([c[0] - 1.18, top - .06, z]), A([c[0] + .84, top + .05, z]), .078, .062, 43, bark=.4, rings=130, sides=48, bend=.010); cross = m.skin; s.lash(m, 'bait.lash', c, c, r, A([c[0], top + .015, z]), .070, [post, cross], 44, .017, 3); s.at['bait'] = A([c[0], top, z])
        for k in (3, -4): collar(m, 'bait.bands', cross, len(cross.P) + k if k < 0 else k, .085, .010, 5, 1., 'trim', lug=False)
        # a small foot like those of the posts, and horns at the ends of the cross-piece
        n = 'bait.foot'; f = at + lean * .1; first = np.pi / 6; an = prism(m, n, at, [(-.3, .44), (.07, .44), (.10, .40), (.42, .255), (.42, .1)], 6, first, 'steel'); prism(m, n, at, [(-.3, .455), (.04, .455), (.06, .44), (.06, .3)], 6, first, 'trim'); prism(m, n, at + lean * .0, [(.40, .20), (.40, .285), (.43, .305), (.48, .305), (.51, .285), (.53, .22), (.53, .1)], 6, first, 'trim')
        for a_ in an: o = A([np.cos(a_), 0, np.sin(a_)]); sweep(m, n, np.stack([at + o * r + UP * y for y, r in ((.10, .402), (.25, .335), (.42, .262))]), .026, .018, np.cross(UP, o), 'trim', 8, .8)
        for d in (90, 210, 330): o = A([np.cos(np.radians(d)), 0, np.sin(np.radians(d))]); Q = smooth([at + o * r + UP * y for r, y in ((.30, .12), (.46, .20), (.60, .19), (.70, .08), (.735, -.10))], .015); t = np.linspace(0, 1, len(Q)); sweep(m, n, Q, np.interp(t, [0, .5, 1], [.055, .042, .008]), np.interp(t, [0, .5, 1], [.042, .034, .006]), np.cross(UP, o), 'steel', 14, .45); k = (Q - at) @ o; W = Q[(k > .29) & (k < .425)]; b = np.linspace(0, 1, len(W)); sweep(m, n, W, np.interp(b, [0, .8, .9, 1], [.075, .070, .070, .050]), np.interp(b, [0, .8, .9, 1], [.062, .057, .057, .040]), np.cross(UP, o), 'trim', 14, .5)
        s.blades(m, n, post, 5, .50, .92, .052, .3, .009)
        for e, sg in ((cross.P[0], -1), (cross.P[-1], 1)): Q = smooth([e + A([sg * x, y, 0]) for x, y in ((-.10, 0), (.05, .005), (.17, .06), (.235, .17), (.235, .30))], .012); t = np.linspace(0, 1, len(Q)); sweep(m, 'bait.bands', Q, np.interp(t, [0, .3, 1], [.058, .055, .006]), np.interp(t, [0, .3, 1], [.050, .040, .005]), AHEAD, 'steel', 14, .3)
        s.flask(cross, A([c[0] + .56, top + .035, z]))
        if s.head_file: s.trophy(cross, A([c[0] - .66, top - .03, z]))

    def trophy(s, cross, at):
        d = np.load(s.head_file); size = .33; tip = np.radians(62); C, S = np.cos(tip), np.sin(tip); R = A([[1, 0, 0], [0, C, -S], [0, S, C]])          # its nose hangs down, its face looks away from the net
        n = len(d['names']); P = [(str(d['names'][i]), str(d['what'][i]), d[f'{i}.V'] * size @ R.T, d[f'{i}.F'], d[f'{i}.uv']) for i in range(n)]; V, F = next((V, F) for a, w, V, F, _ in P if w == 'horn'); lab = np.arange(len(V)); q, inv = np.unique(V.round(5), axis=0, return_inverse=True); inv = inv.reshape(-1); lab = np.arange(len(q)); f = inv[F]
        while True:
            low = lab[f].min(1); new = lab.copy(); np.minimum.at(new, f.ravel(), np.repeat(low, 3)); new = new[new]
            if (new == lab).all(): break
            lab = new
        big = sorted(set(lab), key=lambda k: -np.linalg.norm(np.ptp(q[lab == k], axis=0)))[:2]; horns = []
        for k in big:
            h = q[lab == k]; c = h.mean(0); w = np.linalg.svd(h - c, full_matrices=False)[2][0]; w = w if w[1] > 0 else -w; t = (h - c) @ w; b = np.linspace(t.min(), t.max(), 13); L, T = [], []
            for a, e in zip(b[:-1], b[1:]):
                x = h[(t >= a) & (t <= e)]
                if len(x) > 3: L.append(x.mean(0)); T.append(np.linalg.norm(x - x.mean(0) - np.outer((x - x.mean(0)) @ w, w), axis=1).max())
            horns.append((A(L), A(T)))
        hold = np.mean([h[0][len(h[0]) // 3] for h in horns], 0); move = at + A([0, -.36, .05]) - hold
        for a, w, V, F, uv in P: s.m.add(a.replace('head', 'bait.head'), V + move, F, w, uv)
        s.at['trophy'] = move
        for L, T in horns:          # round each horn twice, up over the cross-piece, and back
            L = L + move; k = len(L) // 3; c = L[k]; w = unit(L[k + 1] - L[k - 1]); sg = np.sign(c[0] - at[0]); r = .019; horn = Round(L, T); x0 = c[0] * .75 + at[0] * .25; o = A([x0, at[1] + .01, at[2]]); up = [o + A([0, y, z]) for y, z in ((-.10, .11), (.03, .115), (.115, .02), (.05, -.11), (-.09, -.10))]
            P = np.vstack([spiral(c - w * .045, w, T[k] + .05, np.pi / 2, 0, 2.5, .09, 26), up, [c + UP * (T[k] + .06) + A([0, 0, -.03]), c + A([0, .02, T[k] + .05])]]); Q = tighten(smooth(P, .02), r, [horn, cross], 220, ds=.022, sinks=.15); rope(s.m, 'bait.cords', s.droops(Q, r, .16), r, 'rope', ds=.026, sides=8, fray=(False, True), seed=int(50 + sg))

    def flask(s, cross, at):
        """The game's flask: pointed below, a cage of celestium with a boss round its shoulders, a ribbed stopper. It hangs by its neck."""
        m = s.m; n = 'bait.flask'; k = 1.15; mid = at - UP * .58; prof = lambda q: [(h * k, max(r * k, .0005)) for h, r in q]; lathe(m, n, mid, UP, prof([(-.200, 0), (-.196, .012), (-.17, .032), (-.12, .057), (-.05, .080), (.02, .092), (.07, .088), (.105, .066), (.125, .040), (.150, .034), (.175, .034), (.175, 0)]), 'glass', 40)
        lathe(m, n, mid + UP * .165 * k, UP, prof([(0, 0), (0, .040), (.008, .056), (.016, .056), (.022, .038), (.034, .036), (.055, .044), (.075, .036), (.088, .016), (.092, 0)]), 'steel', 24); lathe(m, n, mid + UP * .020 * k, UP, prof([(0, .090), (0, .098), (.012, .101), (.024, .098), (.024, .090), (0, .090)]), 'steel', 40)
        for a in np.arange(5) * 2 * np.pi / 5 + .55:
            o = A([np.cos(a), 0, np.sin(a)]); P = smooth([mid + (UP * h + o * r) * k for h, r in ((.150, .037), (.125, .045), (.105, .070), (.07, .093), (.02, .097), (-.05, .085), (-.10, .067))], .008); t = np.linspace(0, 1, len(P)); sweep(m, n, P, np.interp(t, [0, .5, 1], [.013, .015, .003]), .006, np.cross(UP, o), n=10)
        o = unit(A([.35, 0, 1.])); lathe(m, n, mid + (UP * .035 + o * .090) * k, o, prof([(0, .034), (.008, .036), (.016, .030), (.018, .022), (.012, .018), (.018, .010), (.022, 0)]), 'steel', 24)
        r = .011; neck = mid + UP * .150 * k; Q = tighten(spiral(neck - UP * .02, UP, .09, 0, 0, 3.2, .035, 26), r, [Round([neck - UP * .06, neck + UP * .03], .034 * k)], 60, ds=.016); rope(m, 'bait.cords', Q, r, 'cord', ds=.02, sides=7); e = [at + A(x) for x in ((-.02, -.10, .10), (-.02, .03, .10), (-.015, .10, .0), (0, .03, -.10), (.0, -.09, -.09))]; P = np.vstack([[neck + A([0, .0, .06]), neck + A([-.01, .12, .075])], e, [neck + A([.01, .12, -.075]), neck + A([0, .0, -.06])]]); Q = tighten(smooth(P, .02), r, [cross], 120, ds=.018, sinks=.15); rope(m, 'bait.cords', Q, r, 'cord', ds=.022, sides=7)


def light(D, X, H, level):
    """The same net with fewer triangles, for the game: 0 near by, its knots tied; 1 its knots as lumps; 2 ropes of three sides from knot to knot; 3 two triangles for each mesh, the ropes painted on them. H(places from -1 to 1): the head rope, from wheel to wheel."""
    m = Model(); axis = lambda P, k: unit(P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)])
    V, F, uv = tube(H(np.linspace(-1, 1, (61, 31, 13, 9)[level])), ROPE, (6, 4, 3, 3)[level], False); m.add('net.head', V, F, 'rope', uv)
    if level == 3: V = X[:, ::FINE].reshape(-1, 3); m.add('net.3', V, grid(ROWS, COLS, False), 'net'); return m
    sides, step = ((6, 2), (4, 3), (3, 6))[level]; bare = lambda P, r, n: tube(P, r, n, False)
    for i in range(COLS): V, F, uv = bare(D[i][::step], MESH * (1.35 if i in (0, COLS - 1) else 1), sides); m.add('net.down', V, F, 'net', uv)
    for v in range(ROWS):
        if v == BACK: continue
        r = MESH * (1.5 if v in (0, ROWS - 1) else 1); P = X[v][::step]
        if level == 0 and v not in (0, BACK, ROWS - 1):
            Q = []
            for i in range(COLS):
                k = i * FINE; c = X[v][k]; x = axis(X[v], k); y = axis(D[i], v * FINE); z = unit(np.cross(x, y)); y = np.cross(z, x); w = 2 * MESH; q = np.linspace(np.pi, -2 * np.pi, 9); Q.append(c + np.outer(np.cos(q) * w, x) + np.outer(np.sin(q) * w, z) + np.outer(np.linspace(1.5, -1.5, 9) * MESH, y))
                if i < COLS - 1: Q.append(X[v][k + 2:k + FINE - 1:2])
            P = np.vstack(Q)
        V, F, uv = bare(P, r, 5 if level == 0 else sides); m.add('net.across', V, F, 'net', uv)
        if level == 1 and v not in (0, BACK, ROWS - 1):
            o = A([[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]], float) * MESH * 2.3; f = [[0, 2, 4], [2, 1, 4], [1, 3, 4], [3, 0, 4], [2, 0, 5], [1, 2, 5], [3, 1, 5], [0, 3, 5]]
            for i in range(COLS): m.add('net.knots', X[v, i * FINE] + o, f, 'net')
    for row, ii, three in ((-1, (0, 5, 10, 15), 3), (-1, (2, 3, 7, 8, 12, 13), 1), (0, (1, 4, 7, 8, 11, 14), 1)):          # the bars: with blunt edges and their bands near by, plain boxes far off
        for i in ii:
            p = X[row, i * FINE]; h = A([.066, .225, .051])
            for k in range(three):
                c = p + A([(k - 1) * .14 if three > 1 else 0, -.40, 0]); V, F = c + A([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float) * h, A([[0, 1, 3], [0, 3, 2], [4, 6, 7], [4, 7, 5], [0, 4, 5], [0, 5, 1], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]]); m.add('net.bars', V, F, 'steel', smooth=False)
            V, F, uv = bare(A([p, p - UP * .2]), .02 if three == 1 else .03, 3); m.add('net.bands', V, F, 'strapcord', uv)          # what they hang on
            if level < 2:
                for y in (-.28, -.52): a = np.linspace(0, 2 * np.pi, 9); V, F, uv = bare(p + np.stack([np.cos(a) * (.24 if three > 1 else .09), 0 * a + y, np.sin(a) * .075], 1), .028, 4); m.add('net.bands', V, F, 'strapcord', uv)
    return m


def one(job):
    """A piece of it, on a processor of its own."""
    kind, at, head, lies = job; T = Trap(head); T.at = at
    if kind in (1, -1): T.post(kind)
    elif kind == 'lies': d = np.load(lies); T.woven(d['down'], d['across'], True); rope(T.m, 'net.head', np.maximum(d['head'], [-99, ROPE, -99]), ROPE, 'rope', True, fray=(True, True))
    else: getattr(T, kind)()
    return kind, T.m, T.at


if __name__ == '__main__':
    import time
    t = time.time(); out = sys.argv[1]; head = next((a for a in sys.argv[2:] if 'head' in a), None); lies = next((a for a in sys.argv[2:] if 'lies' in a), None); at, M = {}, {}
    with ProcessPoolExecutor(8) as pool:
        for k, m, a in pool.map(one, [(1, {}, head, lies), (-1, {}, head, lies)]): M[k] = m; at.update(a)
        for k, m, a in pool.map(one, [(k, at, head, lies) for k in ('net', 'bait') + (('lies',) if lies else ())]): M[k] = m; at.update(a)
    whole = Model(); [whole.join(M[k]) for k in M if k != 'lies']; whole.save(out + '/trap.npz')
    if lies: [p.update(name='lies.' + p['name']) for p in M['lies'].parts]; M['lies'].save(out + '/net-lies.npz')
    T = Trap(); T.at = at; D, X = T.hanging(); np.savez(out + '/places.npz', knot=at['knot', 1], knot_b=at['knot', -1], bait=at['bait'], down=D, across=X)
    for k in range(4): n = light(D, X, T.head, k); [p.update(name=f'level{k}' + p['name'][3:]) for p in n.parts]; n.save(f'{out}/net-{k}.npz'); print(f'net at level {k}: {n.count()} triangles')
    print(', '.join(f'{k}: {m.count() // 1000}k' for k, m in M.items()), 'triangles; knot', at['knot', 1].round(2), f'{time.time() - t:.0f} s')
