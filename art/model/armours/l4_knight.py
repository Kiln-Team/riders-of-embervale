"""What is left of the knight, all in AR_Fine: a hand that has not let go, the lantern in it, his helm and his shield."""
import numpy as np

import forge as f
from armours.l4_shapes import *

HELM = (.012, .475, 2.150)          # the foot of the helm; helm() puts it on the croup's own height


def hand(G, wrist, H, d, k=1.35):
    """A gauntlet closed round a bar at H, which runs across. d: which way the arm comes."""
    s = unit(np.cross(d, Z)); s = s if s[0] > 0 else -s; up = unit(np.cross(s, d)); up = up if up[2] > 0 else -up; rb = .021 * k
    top = H + up * rb * 1.35 - d * .012; loft(G, np.stack([wrist, lerp(wrist, top, .5) + up * .012, top - d * .010 * k, top + d * .014 * k]), s, up, np.array([.036, .048, .053, .050]) * k * .92, np.array([.030, .024, .020, .014]) * k, 'hand', n=14, kind='steel')
    for i, x in enumerate((-.036, -.012, .012, .036)):
        a = rad(np.array([82, 44, 4, -36, -80, -122.])) - .10 * abs(i - 1.3); r = rb * np.array([1.55, 1.75, 1.72, 1.65, 1.50, 1.28]); C = H + s * x * k * 1.02 + (d * np.cos(a)[:, None] + up * np.sin(a)[:, None]) * r[:, None]; w = .0125 * k
        for j, (a0, a1) in enumerate(((0, 2), (1.7, 3.6), (3.3, 5))):          # three plates to a finger, each a little under the one before
            y = np.linspace(a0, a1, max(3, R(5, 3))); Q = np.stack([np.interp(y, np.arange(6), C[:, q]) for q in range(3)], 1); G.tube(Q, w * (1.06, .98, .86)[j], sides=8, island='finger', scale=np.linspace(1.0, 1.16, len(y)) if j < 2 else np.linspace(1.05, .55, len(y)))
    a = rad(np.array([150, 185, 225, 262.])); C = H - s * .052 * k + (d * np.cos(a)[:, None] + up * np.sin(a)[:, None]) * (rb * np.array([1.8, 1.75, 1.6, 1.4]))[:, None] + s * (np.linspace(0, .040, 4) * k)[:, None]; G.tube(C, .0135 * k, sides=8, island='finger', scale=np.array([1, 1.1, 1, .6]))


def lantern(H, bar, w, k=1.38, up=0.):
    """A watchman's lantern: six posts, a roof, a foot, horn panes on the three sides behind, open in front, and in it the light that didn't go out. It hangs from the bar at H; the bar stays in the hand, the rest swings. up: how much shorter its loop is."""
    L = Bits('lantern', 'AR_Fine', w=bar); L.rooted = True; z = lambda q: H + Z * (q + up * ss(-.05, -.10, q)) * k; s = X
    L.tube(np.stack([H - s * .080 * k, H + s * .080 * k]), .0085 * k, sides=8, island='brass'); L.w = w
    a = np.linspace(0, np.pi, 13); arc = np.stack([H + s * np.cos(x) * .075 * k - Z * np.sin(x) * .0 * k for x in a]); [L.tube(np.stack([H + s * e * .075 * k, z(-.045) + s * e * .082 * k, z(-.095) + s * e * .060 * k]), .0062 * k, sides=6, island='brass') for e in (-1, 1)]
    L.lathe(z(-.150), Z, [(.092 * k, -.006 * k), (.096 * k, 0), (.088 * k, .010 * k), (.060 * k, .030 * k), (.046 * k, .036 * k), (.040 * k, .056 * k), (.020 * k, .066 * k), (.012 * k, .070 * k), (.016 * k, .080 * k), (0, .090 * k)], seg=12, island='roof', uvscale=.20)
    L.lathe(z(-.151), -Z, [(.094 * k, 0), (.05 * k, -.012 * k), (0, -.016 * k)], seg=12, island='rooflow', uvscale=.12)
    L.lathe(z(-.330), Z, [(.060 * k, -.030 * k), (.084 * k, -.026 * k), (.088 * k, -.006 * k), (.080 * k, 0), (.030 * k, .004 * k), (0, .004 * k)], seg=12, island='foot', uvscale=.16)
    for i in range(at_level(6, 6, 6, 3)):
        b = 2 * np.pi * i / at_level(6, 6, 6, 3); e = np.array([np.cos(b), np.sin(b), 0]) * .076 * k; L.tube(np.stack([z(-.332) + e, z(-.24) + e * 1.06, z(-.150) + e]), .0058 * k, sides=5, island='brass')
    if f.LOD[0] > .45:
        for q in (-.275, -.205):
            b = np.linspace(0, 2 * np.pi, 19)[:-1]; L.tube(np.stack([z(q) + np.array([np.cos(x), np.sin(x), 0]) * .080 * k for x in b]), .0030 * k, sides=4, island='brass', closed=True)
    for i in range(3 if f.LOD[0] > .2 else 0):             # horn panes towards the breast: they hold the light, seen from both sides
        b = 2 * np.pi * (np.array([i, i + .5, i + 1])) / 6; r = .070 * k * np.array([1, .90, 1]); G = np.stack([np.stack([z(q) + np.array([np.cos(x), np.sin(x), 0]) * y for x, y in zip(b, r)]) for q in (-.330, -.240, -.152)]); [L.grid(G, 'pane', flip=e, uv=np.stack(np.meshgrid(np.linspace(0, .20, 3), np.linspace(0, .08, 3), indexing='ij'), -1), size=(.20, .08), kind='pane', fixed=True) for e in (True, False)]
    F = Bits('flame', 'AR_Fine', w=w); F.rooted = True; F.lathe(z(-.322), Z + X * .04, [(.022 * k, 0), (.048 * k, .018 * k), (.058 * k, .048 * k), (.049 * k, .086 * k), (.027 * k, .126 * k), (.009 * k, .156 * k), (0, .167 * k)], seg=14, island='flame', uvscale=.20)


def helm(zc, w):
    """It sits in the croup up to the shoulders and looks back over the way they came."""
    c = np.array([HELM[0], HELM[1], zc(HELM[1]) + .030]); ax = unit([.13, -.16, 1.]); face = unit(np.array([.10, 1., .10]) - ax * (np.array([.10, 1., .10]) @ ax)); side = np.cross(face, ax); G = Bits('helm', 'AR_Fine', w=w); G.rooted = True; G.hug = 0.; G.sharp = 50.
    h = np.array([0, .030, .075, .120, .160, .172, .176, .197, .201, .213, .245, .275, .300, .318, .326]) * 1.08; rs = np.array([.128, .124, .118, .116, .117, .118, .117, .117, .118, .118, .110, .092, .062, .028, .001]) * 1.05; ru = np.array([.146, .144, .146, .150, .152, .153, .152, .150, .151, .149, .136, .112, .074, .032, .001]) * 1.05; hh = h[:, None] / h[-1]
    if f.LOD[0] < .9:
        i = at_level(0, [0, 2, 4, 6, 7, 9, 11, 12, 14], [0, 4, 9, 12, 14], [0, 9, 14]); h, rs, ru = h[i], rs[i], ru[i]
    z = h[:, None]

    def shape(t, th):
        th = np.where(th > np.pi, th - 2 * np.pi, th); keel = .10 * np.exp(-(th / .16) ** 2) * ss(.36, .10, z) * ss(-.02, .10, z); slit = ((z > .187) & (z < .2145)) * ss(1.05, .95, np.abs(th)) * ss(.05, .11, np.abs(th)); brow = .05 * np.exp(-((z - .232) / .012) ** 2) * ss(1.25, .9, np.abs(th)); return 1 + keel + brow - .17 * slit * (f.LOD[0] > .45)
    loft(G, c + ax * h[:, None], side, face, rs, ru, 'helm', a=(-180, 180), n=44, kind='helm', shape=shape)
    q = np.linspace(0, 2 * np.pi, 33)[:-1]; ring = lambda a, r1, r2: c + ax * a + side * (np.sin(q) * r1)[:, None] + face * (np.cos(q) * r2)[:, None]; lip(G, ring(.004, .137, .156), None, .009, closed=True)
    # the gorget: two collars that open towards the shoulders
    for k, (z0, z1, r0, r1) in enumerate(((.020, -.045, .142, .178), (-.020, -.085, .172, .222))):
        x = np.linspace(0, 1, 5); loft(G, c + ax * lerp(z0, z1, x)[:, None], side, face, lerp(r0, r1, x ** 1.5), lerp(r0, r1, x ** 1.5) * .98, f'gorget{k}', a=(0, 360), n=30, kind='gorget'); lip(G, ring(z1, r1, r1 * .98), None, .0065, closed=True)
    # shoulders, sunk into the horse's back
    for e in (1, -1):
        o = unit([e * .80, .10, .62]); q = c + np.array([e * .165, .010, -.052]); G.lathe(q, o, [(.138, -.040), (.142, -.032), (.134, -.012), (.138, -.006), (.130, .016), (.108, .044), (.111, .050), (.086, .070), (.047, .086), (0, .094)], seg=26, island='pauldron', uvscale=.23)


SHIELD = dict(c=(.0, .535, 1.665), n=(1., .06, .16), lean=-13, w=.50, h=.70)


def shield(T, w):
    """His shield on the horse's left haunch, a hand's breadth off it. Twice: whole on the horse, lower and smaller on the pegasus, whose folded wing lies above."""
    for peg in (0, 1):
        z0, k = (1.60, .86) if peg else (SHIELD['c'][2], 1.); n = unit(SHIELD['n']); up = unit(Z - n * n[2]); s = np.cross(up, n); a = rad(SHIELD['lean']); up, s = up * np.cos(a) + s * np.sin(a), s * np.cos(a) - up * np.sin(a); O = np.array([0, SHIELD['c'][1] + .02 * peg, z0]); r = T.far(O, [1, 0, 0], 1.); c = O + X * (r + .088); m, q = 25, 33; b = np.linspace(0, 1, q); hw = SHIELD['w'] / 2 * np.where(b < .30, 1 + .03 * np.cos(b * 10), np.sqrt(np.clip(1 - ((b - .30) / .702) ** 2.1, 0, 1))) + .002; x = np.linspace(-1, 1, m)
        XX = x[:, None] * hw[None]; YY = np.broadcast_to(SHIELD['h'] * (.44 - b), XX.shape) + .030 * (1 - x[:, None] ** 2) * ss(.12, 0, b)[None]; D = -XX ** 2 / 1.5 - .10 * (b[None] - .4) ** 2; P = c + (s * XX[..., None] + up * YY[..., None]) * k + n * D[..., None] * k; S = f.Surf(P, out=np.broadcast_to(n, P.shape)); p = f.Part('shield' + 'p' * peg, 'AR_Fine', w); p.wings = 'only' if peg else True; p.rooted = True; p.hug = .3
        nu, nv = R(16, 3), R(18, 4); U, V = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing='ij'); Q = f.Surf(np.stack([XX + SHIELD['w'] / 2 + .01, SHIELD['h'] * .47 - YY, 0 * XX], -1)).at(U, V)[..., :2]; p.plate(S, nu, nv, 'shield', thick=.012, lip=.012, edges='uUvV', kind='shield', uv=Q, size=(SHIELD['w'] + .02, SHIELD['h'] * 1.04), fixed=True)
        e = np.linspace(0, 1, 26); o = 0 * e; ln = np.concatenate([np.stack([o, 1 - e], 1), np.stack([e, o], 1)[1:], np.stack([o + 1, e], 1)[1:]]); lip(p, S.at(ln[:, 0], ln[:, 1]), None, .0085, sides=6)
        L = Bits('shieldroots' + 'p' * peg, 'AR_Main', w=w); L.rooted = True; L.hug = 0.; L.wings = 'only' if peg else True; at = lambda u, v, d: S.at(u, v, d)          # roots have hold of its rim
        for i, (pts, r) in enumerate(((((.05, -.10), (.02, .05), (.06, .21), (.0, .37)), .021), (((.93, -.12), (.97, .03), (.93, .18), (.99, .30)), .023), (((1.0, .48), (.94, .53), (.87, .50), (.80, .55)), .016), (((.0, .62), (.08, .67), (.15, .64), (.21, .69)), .015))):
            Pq = np.array([at(np.clip(u, 0, 1), max(v, 0), .010 if j else -.03) + (up * -min(v, 0) * .9 * k) for j, (u, v) in enumerate(pts)]); root(L, Pq, [r, r * .9, r * .55, r * .2], sides=7, seed=140 + i)
