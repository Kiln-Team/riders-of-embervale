# SPDX-License-Identifier: MIT
"""The spear a dragon is finished with: heavy, forged, barbed, from the smith who made the trap. Model, picture and clips come from here, numpy alone.

  spear.py paint            its picture: models/textures/finish/spear_*.png
  spear.py model            the rigid spear in HandR and the skinned spear in her neck, four levels each
  spear.py clips <folder>   models/finish/spear-clips.glb out of spear.npz (art/dragon/finisher.py): waits (tiny in her neck), acts (from the blow), sticks (in her neck as she lies there)
  spear.py wire             the creature, its material, the cook's steps, and the lines for all that the finish cooks

Its own axes: the point at 0, the shaft up +y, the blade flat in x, metres of the game. The right hand holds it 1.05 m from the point (finisher.py, GRIP), the left goes down to .76; at the blow .45 m of it are in her.
Every piece is a sheet (U round or across, V along) with its place on one picture, so the same formula gives the corners of all four levels and the picture: what is a groove in one is a groove in the other."""
import json, os, struct, sys, uuid
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]; A = np.asarray; TAU = 2 * np.pi; SIZE = 2048; LONG = 2.10; FPS = 60
sm = lambda x, a=0., b=1.: (lambda t: t * t * (3 - 2 * t))(np.clip((A(x, float) - a) / (b - a), 0, 1))
mix = lambda a, b, w: A(a, float) + (A(b, float) - A(a, float)) * w
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


# ------------------------------------------------------------------------------------------------------------------ the pieces
def line(*k): x, y = zip(*k); return lambda v: np.interp(v, x, y)
def soft(*k):
    """A line through those places without corners (monotone between them)."""
    x, y = (A(q, float) for q in zip(*k)); h = np.diff(x); d = np.diff(y) / h; m = np.r_[d[0], np.where(d[:-1] * d[1:] > 0, 2 * d[:-1] * d[1:] / np.where(np.abs(d[:-1] + d[1:]) < 1e-12, 1e-12, d[:-1] + d[1:]), 0), d[-1]]
    def f(v): v = np.clip(v, x[0], x[-1]); i = np.clip(np.searchsorted(x, v, 'right') - 1, 0, len(h) - 1); t = (v - x[i]) / h[i]; return (2 * t ** 3 - 3 * t * t + 1) * y[i] + (t ** 3 - 2 * t * t + t) * h[i] * m[i] + (3 * t * t - 2 * t ** 3) * y[i + 1] + (t ** 3 - t * t) * h[i] * m[i + 1]
    return f


WIDE = soft((0, .0015), (.03, .019), (.09, .043), (.15, .058), (.198, .0645), (.225, .0600), (.262, .040), (.31, .027), (.37, .020))          # half the blade's width, along it
THICK = soft((0, .001), (.03, .0075), (.12, .0135), (.22, .0175), (.30, .0205), (.37, .0225))
BEVEL = .74                                                                                 # from here to the edge it is ground
def across(s):
    """The blade cut through: a ridge in the middle, hollow beside it, and the ground edge."""
    a = np.abs(s); return np.where(a < BEVEL, .36 + .64 * np.maximum(1 - a / BEVEL, 0) ** 1.55, .36 * (1 - a) / (1 - BEVEL))


def blade(side):
    def f(U, V): y = V * .37; s = (U * 2 - 1); return np.stack([WIDE(y) * s * side, y, THICK(y) * across(s) * side], -1)
    return f


def hook(p0, p1, p2, p3, wide, thick, turn, face):
    """A barb: a bent line from inside the iron out and back, a sharp-edged cut round it. face 0/1: the two sides of it. turn: about the shaft."""
    c, s = np.cos(turn), np.sin(turn); P = A((p0, p1, p2, p3), float)
    def f(U, V):
        t = V[..., None]; C = (1 - t) ** 3 * P[0] + 3 * (1 - t) ** 2 * t * P[1] + 3 * (1 - t) * t * t * P[2] + t ** 3 * P[3]; D = unit(3 * (1 - t) ** 2 * (P[1] - P[0]) + 6 * (1 - t) * t * (P[2] - P[1]) + 3 * t * t * (P[3] - P[2])); n = np.stack([D[..., 1], -D[..., 0]], -1)
        k = U * 2 - 1; k = -k if face else k; w = wide * np.maximum(1 - V, 0) ** .80 * (1 + .10 * np.sin(np.pi * V)) * (.55 + .45 * sm(V, 0, .22)); h = thick * np.maximum(1 - V, 0) ** .55 * np.where(np.abs(k) < .62, 1 - .30 * (np.abs(k) / .62), .70 * (1 - np.abs(k)) / .38) * (.30 + .70 * sm(V, 0, .30)) * (-1 if face else 1); q = C + n * (w * k)[..., None]
        return np.stack([q[..., 0] * c + h * s, q[..., 1], -q[..., 0] * s + h * c], -1)
    return f


# the three pairs: at the blade's shoulders, square to it, and once more behind it, all of them in her at the end. Outwards x, along y
BARBS = [((.006, .186), (.066, .206), (.104, .262), (.119, .352), .0250, .0125, (0., np.pi)), ((.002, .264), (.042, .280), (.074, .322), (.084, .392), .0185, .0108, (np.pi / 2, -np.pi / 2)), ((.004, .326), (.042, .342), (.070, .380), (.079, .442), .0172, .0102, (0., np.pi))]


def turned(r, y0, y1, sides=0, begin=None):
    """Something round along the shaft; sides: forged with so many flats where begin says so."""
    def f(U, V):
        y = y0 + (y1 - y0) * V; a = U * TAU; R = r(y)
        if sides: b = (a % (TAU / sides)) - np.pi / sides; R = R * (1 + (np.cos(np.pi / sides) / np.cos(b) - 1 + .035) * begin(y))
        return np.stack([R * np.cos(a), y, -R * np.sin(a)], -1)
    return f


def ring(a, b, r, up=.0038):
    """The turned edge of a ring: a..b along, r its foot."""
    d = (b - a) * .28; return [(a, r), (a + .0006, r + up * .55), (a + d, r + up), (b - d, r + up), (b - .0006, r + up * .55), (b, r)]


SOCKET = line((.30, .0165), (.36, .0236), (.40, .0255), (.485, .0292), *ring(.487, .503, .0300, .0052), (.505, .0296), *ring(.5065, .5135, .0304, .0030), (.516, .0330), (.520, .0356), (.548, .0356), (.552, .0330), *ring(.5545, .5615, .0304, .0030), *ring(.564, .582, .0298, .0050), (.584, .0290), (.612, .0278), (.614, .0268), (.6145, .0235))
FLATS = lambda y: sm(y, .345, .375) * (1 - sm(y, .478, .486))
WOOD = soft((.60, .0236), (.80, .0238), (1.05, .0243), (1.35, .0246), (1.7, .0240), (2.03, .0232))
SHOE = line((2.005, .0238), *ring(2.006, 2.020, .0262, .0040), (2.022, .0268), (2.052, .0282), (2.056, .0290), (2.062, .0290), (2.070, .0215), (2.076, .0150), (2.094, .0085), (2.10, .0015))


def shaft(U, V):
    y = .60 + 1.42 * V; a = U * TAU; r = WOOD(y) * (1 + .012 * np.sin(3 * a + 5 * y) + .010 * np.sin(2 * a - 9 * y + 1) + .008 * np.sin(17 * y + a)); return np.stack([r * np.cos(a), y, -r * np.sin(a)], -1)


def lace(y0, y1, pitch, thick, hand=1):
    """A strip of leather wound round and round, each turn lying on the one before."""
    def f(U, V): y = y0 + (y1 - y0) * V; a = U * TAU; p = ((y - y0) / pitch - hand * U) % 1; r = WOOD(y) + .0012 + thick * (.34 + .66 * (1 - p) ** .8) * sm(p, 0, .10); return np.stack([r * np.cos(a), y, -r * np.sin(a)], -1)
    return f


def coil(y0, y1, thick):
    """A rope wound round, turn beside turn: thick is half a rope."""
    def f(U, V): y = y0 + (y1 - y0) * V; a = U * TAU; p = (((y - y0) / (2 * thick) - U) % 1) * 2 - 1; r = WOOD(y) + thick * .55 + thick * 1.15 * np.sqrt(np.maximum(1 - p * p, 0.)); return np.stack([r * np.cos(a), y, -r * np.sin(a)], -1)
    return f


def cord(y, n, thick, r):
    """n turns of a thin cord that hold a wrap's end down."""
    def f(U, V): h = n * 2 * thick; a = U * TAU; q = V * n; p = (q % 1) * 2 - 1; p = np.where((V >= 1), 1, p); R = np.where((V <= 0) | (V >= 1), .0228, r + thick * .3 + thick * 1.25 * np.sqrt(np.maximum(1 - p * p, 0.))); return np.stack([R * np.cos(a), y - h / 2 + h * V, -R * np.sin(a)], -1)
    return f


def strap(turn):
    """An iron tongue of the socket that runs down the shaft, two rivets in it, and ends in a point."""
    c, s = np.cos(turn), np.sin(turn); half = line((.60, .0108), (.655, .0100), (.690, .0074), (.7035, .0012))
    def f(U, V): y = .604 + .0995 * V; k = U * 2 - 1; a = np.clip(k / .72, -1, 1) * half(y) / .0275; r = WOOD(y) + .0010 + .0034 * np.where(np.abs(k) <= .72, 1, (1 - np.abs(k)) / .28) * sm(1 - V, 0, .06); x, z = r * np.sin(a), r * np.cos(a); return np.stack([x * c + z * s, y, -x * s + z * c], -1)
    return f


def rivet(turn, y, r=.0046):
    c, s = np.cos(turn), np.sin(turn)
    def f(U, V): a = U * TAU; q = V * np.pi / 2; k = r * np.sin(q); h = .0275 + r * .72 * np.cos(q) - .0006; x, u, z = k * np.cos(a), y - k * np.sin(a), h; return np.stack([x * c + z * s, u, -x * s + z * c], -1)
    return f


L = lambda *a: np.unique(np.round(np.r_[a], 6)); n_ = lambda n: np.linspace(0, 1, n + 1)
def blade_u(n): b = (1 - BEVEL) / 2; return {5: L(0, b * .5, b, b + .13, b + .25, .5, 1 - b - .25, 1 - b - .13, 1 - b, 1 - b * .5, 1), 3: L(0, b, b + .16, .5, 1 - b - .16, 1 - b, 1), 2: L(0, b, .5, 1 - b, 1), 1: L(0, .5, 1)}[n]
def turns(y0, y1, step): n = max(1, int(round((y1 - y0) / step))); return n_(n)
def edges(r, y0, y1, extra=()): return lambda least: None


def knots(line_, y0, y1, least):
    """The places along a turned piece where its outline bends, leaving out what is finer than `least`."""
    ys = [y0]
    for y in line_:
        if y - ys[-1] >= least and y1 - y >= least * .6: ys.append(y)
    return (A(ys + [y1]) - y0) / (y1 - y0)


SOCKET_Y = [.32, .345, .36, .375, .40, .43, .46, .478, .487, .4876, .4915, .4985, .5024, .503, .505, .5071, .5085, .5115, .5129, .5135, .516, .520, .548, .552, .5551, .5565, .5595, .6009, .5609, .5615, .564, .5646, .569, .577, .5814, .582, .584, .612, .614]; SOCKET_Y = sorted(set(SOCKET_Y) - {.6009})
SHOE_Y = [2.0066, 2.010, 2.016, 2.0194, 2.020, 2.022, 2.052, 2.056, 2.062, 2.070, 2.076, 2.094]
WRAPS = (('grip_l', lace(.700, .862, .0205, .0034), (.700, .862)), ('grip_r', lace(.968, 1.142, .0205, .0034, -1), (.968, 1.142))); ROPE = (1.440, 1.602); TIES = (.704, .858, .972, 1.138)
# name: what the picture shows; the surface; its place on the picture (x, y, w, h); its U and V in each of four levels (None: it isn't there)
def pieces():
    out = []; add = lambda name, what, f, box, u, v: out.append(dict(name=name, what=what, f=f, box=box, u=u, v=v)); full = [n_(24), n_(16), n_(8), n_(5)]
    bv = [L(0, .02, .05, .10, .17, .25, .34, .43, .50, .56, .61, .66, .71, .77, .83, .90, 1), L(0, .05, .17, .34, .50, .60, .70, .83, 1), L(0, .06, .22, .42, .55, .66, .80, 1), L(0, .55, .80, 1)]
    for k, side in enumerate((1, -1)): add(f'blade_{k}', 'blade', blade(side), (8 + 520 * k, 8, 504, 1000), [blade_u(q) for q in (5, 3, 2, 1)], bv)
    for i, (a, b, c, d, w, h, ts) in enumerate(BARBS):
        for j, t in enumerate(ts):
            for face in (0, 1): add(f'barb_{i}{j}{face}', 'barb', hook(a, b, c, d, w, h, t, face), (1048 + 72 * (2 * i + face), 8, 64, 480), [L(0, .19, .5, .81, 1), L(0, .19, .5, .81, 1), L(0, .5, 1), L(0, .5, 1) if i == 0 else None], [n_(10), n_(6), n_(4), n_(2)])
    add('socket', 'socket', turned(SOCKET, .30, .6145, 8, FLATS), (1048, 504, 424, 1000), [n_(32), n_(16), n_(8), n_(5)], [knots(SOCKET_Y, .30, .6145, q) for q in (0, .0032, .011, .09)])
    add('shaft', 'wood', shaft, (1488, 8, 256, 2032), [n_(18), n_(12), n_(8), n_(5)], [n_(26), n_(13), n_(5), n_(2)])
    for k, (name, f, (a, b)) in enumerate(WRAPS): add(name, 'leather', f, (8 + 520 * k, 1024, 504, 500), [n_(20), n_(12), n_(7), n_(5)], [turns(a, b, .0205 / 5), turns(a, b, .0205 / 3), n_(3), n_(1)])
    add('rope', 'rope', coil(*ROPE, .0062), (8, 1540, 504, 500), [n_(18), n_(10), n_(7), n_(5)], [turns(*ROPE, .0124 / 5), turns(*ROPE, .0124 / 2), n_(3), n_(1)])
    for k, y in enumerate(TIES): add(f'tie_{k}', 'cord', cord(y, 3, .0021, .0272), (528, 1540, 504, 80), [n_(18), n_(10), n_(7), None], [n_(15), n_(6), n_(2), None])
    for k, y in enumerate((ROPE[0], ROPE[1])): add(f'tie_{4 + k}', 'cord', cord(y, 2, .0024, .0262), (528, 1540, 504, 80), [n_(18), n_(10), n_(7), None], [n_(10), n_(4), n_(2), None])
    for k, t in enumerate((0., np.pi)):
        add(f'strap_{k}', 'strap', strap(t), (1756, 8, 120, 480), [L(0, .14, .5, .86, 1), L(0, .14, .86, 1), None, None], [n_(6), n_(3), None, None])
        for y in (.628, .668): add(f'rivet_{k}{y}', 'rivet', rivet(t, y), (1756, 504, 120, 60), [n_(10), n_(6), None, None], [n_(3), n_(2), None, None])
    add('shoe', 'shoe', turned(SHOE, 2.005, 2.10, 8, lambda y: sm(y, 2.024, 2.030) * (1 - sm(y, 2.060, 2.072))), (528, 1636, 504, 400), [n_(24), n_(16), n_(8), n_(5)], [knots(SHOE_Y, 2.005, 2.10, q) for q in (0, .003, .016, .04)])
    return out


# ------------------------------------------------------------------------------------------------------------------ the picture
class Noise:
    """Soft noise for one sheet, cells in metres (across, along); it closes round the shaft."""
    def __init__(s, seed, around, long, h, w, closes): s.g, s.a, s.l, s.h, s.w, s.closes = np.random.default_rng(seed), around, long, h, w, closes
    def one(s, cu, cv):
        nu, nv = max(2 if not s.closes else 3, int(round(s.a / cu))), max(2, int(round(s.l / cv))); G = s.g.normal(size=(nv + 4, nu + 4)) * .75
        if s.closes: G[:, -4:] = G[:, :4]
        def base(n, k): x = (np.arange(n) + .5) / n * k; i = np.floor(x).astype(int); t = x - i; B = np.zeros((n, k + 4)); r = np.arange(n); B[r, i] = (1 - t) ** 3 / 6; B[r, i + 1] = (3 * t ** 3 - 6 * t * t + 4) / 6; B[r, i + 2] = (-3 * t ** 3 + 3 * t * t + 3 * t + 1) / 6; B[r, i + 3] = t ** 3 / 6; return B
        return base(s.h, nv) @ G @ base(s.w, nu).T * 1.9
    def __call__(s, cu, cv=None, n=1, gain=.5):
        cv = cv or cu; out, a = 0., 1.
        for _ in range(n): out = out + a * s.one(cu, cv); a *= gain; cu, cv = cu / 2, cv / 2
        return out
    def scratches(s, many, long, wide=1.0, lean=.5):
        """Thin lines, each with an end: 0..1. Metres."""
        out = np.zeros((s.h, s.w)); pu, pv = s.a / s.w, s.l / s.h
        for _ in range(many):
            n = max(6, int(long * s.g.uniform(.3, 1.4) / min(pu, pv))); a = s.g.normal() * lean; t = np.linspace(-.5, .5, n) * long * s.g.uniform(.3, 1.2); u = s.g.uniform(0, s.a) + np.sin(a) * t; v = s.g.uniform(0, s.l) + np.cos(a) * t; i, j = np.floor(v / pv).astype(int), np.floor(u / pu).astype(int); ok = (i >= 0) & (i < s.h); k = s.g.uniform(.4, 1) * (1 - np.abs(np.linspace(-1, 1, n)) ** 3)
            for d in range(max(1, int(round(wide)))): np.maximum.at(out, (i[ok], (j[ok] + d) % s.w), k[ok])
        return out


STEEL = dict(deep=(.060, .066, .076), body=(.195, .208, .228), light=(.37, .385, .405), edge=(.72, .73, .73), patina=(.075, .175, .190)); BRONZE = dict(deep=(.10, .062, .034), body=(.40, .262, .115), light=(.60, .425, .20), edge=(.80, .62, .34))


def steel(N, worn, hollow, hammer=1., teal=.5):
    """worn: where hands, whetstone and use have polished it; hollow: where dirt stays. Both 0..1. -> colour, rough, metal, height"""
    big, mid, fine = N(.05, .07, 2), N(.011, .013, 2), N(.0024, .0024, 2); s = N.scratches(int(420 * N.a * N.l / .05), .035); w = np.clip(worn + .22 * mid * (worn > .02) + .12 * fine, 0, 1); d = np.clip(hollow + .20 * big + .06 * mid - .06, 0, 1); lines = N(.0010, .060, 2)
    c = mix(STEEL['body'], STEEL['light'], np.clip(.34 + .14 * mid + .08 * fine + .13 * lines, 0, 1)[..., None]); c = mix(c, STEEL['deep'], (d * .85)[..., None]); t = sm((.62 * big + .10 * mid + hollow * .55 - .08) * teal * 2, -.1, 1.1) * (1 - w); c = mix(c, STEEL['patina'], (t * .70)[..., None]); c = mix(c, STEEL['edge'], np.clip(w * .85 + s * .22 * (1 - d), 0, 1)[..., None])
    return c, np.clip(.50 + .16 * d + .16 * t - .27 * w - .04 * mid + .04 * fine + .03 * lines, .2, .95), np.clip(1 - .45 * t - .35 * d * (d > .5), 0, 1), .00019 * hammer * mid + .00003 * fine - .00005 * s


def bronze(N, worn, hollow):
    mid, fine = N(.012, .012, 2), N(.0025, .0025, 2); s = N.scratches(int(300 * N.a * N.l / .05), .02); w, d = np.clip(worn + .2 * mid * (worn > .02), 0, 1), np.clip(hollow + .2 * mid, 0, 1); c = mix(BRONZE['body'], BRONZE['light'], np.clip(.35 + .35 * mid + .15 * fine, 0, 1)[..., None]); c = mix(c, BRONZE['deep'], (d * .9)[..., None])
    c = mix(c, (.10, .235, .21), (np.clip(.7 * mid + d - .55, 0, 1) * .6)[..., None]); return mix(c, BRONZE['edge'], np.clip(w * .8 + s * .2, 0, 1)[..., None]), np.clip(.40 + .28 * d - .14 * w + .05 * fine, .2, .9), np.clip(1 - .5 * d, 0, 1), .00008 * mid + .00003 * fine - .00004 * s


def groove(x, wide): return np.exp(-(x / wide) ** 2)


def paint(p, h, w, U, V, P):
    """One sheet -> colour (linear), rough, metal, height in metres, shade."""
    k = p['what']; around, long = np.linalg.norm(np.diff(P, axis=1), axis=2).sum(1).mean(), np.linalg.norm(np.diff(P, axis=0), axis=2).sum(0).mean(); N = Noise(uuid.uuid5(uuid.NAMESPACE_OID, p['name']).int % 2 ** 32, around, long, h, w, k not in ('blade', 'barb', 'strap')); y = P[..., 1]; one = np.ones((h, w)); shade = one
    if k == 'blade':
        s = np.abs(U * 2 - 1); nick = N(.007, .009, 2); ground = sm(s, BEVEL - .012, BEVEL + .012); worn = np.clip(.80 * ground + .4 * sm(s, .93, 1.) + .60 * groove(s, .040) + .45 * groove(s - BEVEL + .02, .018) + .25 * (1 - sm(y, .0, .07)), 0, 1); inner = 1 - ground
        line_ = groove(s - .60 * sm(y, .05, .12), .020) * sm(y, .075, .095) * (1 - sm(y, .245, .262)); q = (y - .10) / .0165; mark = np.abs((q % 1) - .5) * 2; run = (groove(s - .16 - .22 * mark, .030) * (np.floor(q) % 3 != 2) + groove(s - .27, .030) * (np.floor(q) % 3 == 2) * (np.abs((q % 1) - .5) < .38)) * (y > .10) * (y < .232)      # an etched line beside the edge, and a row of signs beside the ridge
        cut = np.clip(line_ * .8 + run * .9, 0, 1); root = sm(y, .27, .35); c, r, m, z = steel(N, worn * (1 - .6 * root) * (1 - cut), np.clip(cut * .95 + .5 * root + .42 * inner * sm(s, .05, .30), 0, 1), 1.1, .55); lines = N(.0011, .05, 1) * ground
        c = c * (1 + .10 * lines)[..., None]; r = r + .05 * lines; z = z * (1 - .8 * ground) - .00055 * cut + .00003 * lines - .00030 * sm(-nick, .9, 1.6) * sm(s, .9, 1.); shade = 1 - .45 * root - .30 * cut
    elif k == 'barb':
        s = np.abs(U * 2 - 1); worn = np.clip(.70 * sm(s, .60, .66) + .45 * groove(s, .10) + .8 * sm(V, .72, 1), 0, 1) * sm(V, .10, .35); c, r, m, z = steel(N, worn, .65 * (1 - sm(V, .05, .38)), 1., .7); shade = 1 - .55 * (1 - sm(V, .02, .30))
    elif k == 'socket':
        a = U * TAU; flat = FLATS(y); corner = groove(((U * 8) % 1) - 0, .05) + groove(((U * 8) % 1) - 1, .05); rings = [(.487, .503), (.5065, .5135), (.5545, .5615), (.564, .582)]; on = sum(((y > a_) & (y < b_)).astype(float) for a_, b_ in rings); top = sum(groove((y - (a_ + b_) / 2) / (b_ - a_), .30) for a_, b_ in rings); foot = sum(groove(y - a_, .0014) + groove(y - b_, .0014) for a_, b_ in rings) + groove(y - .614, .002)
        band = ((y > .5145) & (y < .5535)).astype(float); q = (U * 14) % 1; t = np.clip((y - .5205) / .027, 0, 1); zig = groove(t - .16 - .68 * (1 - np.abs(q * 2 - 1)), .085) + groove(t - .05, .035) + groove(t - .95, .035) + groove(np.hypot((q - .5) * .8, t - .30), .10) + groove(np.hypot((((U * 14 + .5) % 1) - .5) * .8, t - .72), .10); zig = np.clip(zig, 0, 1) * (t > 0) * (t < 1)
        C, R, M, Z = steel(N, np.clip(.65 * corner * flat + .75 * top * on, 0, 1), np.clip(.9 * foot + .35 * (1 - sm(y, .36, .42)), 0, 1), 1.5, .8); c, r, m, z = bronze(N, np.clip(.55 * (1 - zig) * sm(t, 0, .1) * (1 - sm(t, .9, 1)) * .5 + .4 * (groove(t, .05) + groove(t - 1, .05)), 0, 1), np.clip(zig * 1.1 + foot, 0, 1))
        w_ = band[..., None]; c, r, m, z = mix(C, c, w_), mix(R, r, band), mix(M, m, band), mix(Z, z - .0008 * zig, band); shade = 1 - .55 * np.clip(foot, 0, 1) - .35 * zig * band - .4 * (1 - sm(y, .335, .40))
    elif k == 'wood':
        warp = N(.05, .22, 2) * .0045; g = N(.0022, .16, 3, .6); pore = N(.0010, .022, 2); knot = 0.; ring_ = np.sin((U * around + warp * 2.4) / .0052 * TAU / 2) * .5 + .5; fine = np.clip(.5 + .30 * g + .18 * pore, 0, 1); c = mix((.040, .025, .016), (.128, .078, .046), fine[..., None]); c = mix(c, (.070, .042, .025), (.40 * ring_)[..., None]); N2 = N(.09, .30, 2)
        c = c * (1 + .20 * N2)[..., None]; use = np.clip(sm(y, .84, .90) * (1 - sm(y, .95, .99)) + sm(y, 1.10, 1.20) * (1 - sm(y, 1.30, 1.46)), 0, 1); c = mix(c, (.185, .115, .066), (use * np.clip(.35 + .25 * g, 0, 1) * .75)[..., None]); ends = [(.700, 1), (.862, -1), (.968, 1), (1.142, -1), (1.440, 1), (1.602, -1), (.616, -1), (2.006, 1)]; near = sum(np.exp(-np.maximum((a_ - y) * d, 0) / .010) * (((a_ - y) * d) > -.001) for a_, d in ends); s = N.scratches(150, .05, lean=.9); burn = 1 - sm(y, .60, .72)
        c = c * (1 - .55 * np.clip(near, 0, 1))[..., None] * (1 - .45 * burn)[..., None]; c = mix(c, (.23, .16, .105), (s * .35)[..., None]); r, m, z = np.clip(.66 - .14 * use + .08 * pore, .3, .95), one * 0, .00020 * g + .00008 * pore - .00022 * s; shade = 1 - .5 * np.clip(near, 0, 1)
    elif k == 'leather':
        y0, y1 = {'grip_l': WRAPS[0][2], 'grip_r': WRAPS[1][2]}[p['name']]; hand = 1 if p['name'] == 'grip_l' else -1; q = ((y - y0) / .0205 - hand * U) % 1; big, mid, fine = N(.03, .03, 2), N(.007, .007, 2), N(.0016, .0016, 2); rim = groove(q - .10, .05); under = np.exp(-(1 - q) / .10) + np.exp(-q / .035); hold = .5 + .5 * np.sin((y - y0) / (y1 - y0) * np.pi)
        c = mix((.085, .036, .022), (.205, .092, .052), np.clip(.45 + .30 * mid + .2 * fine, 0, 1)[..., None]) * (1 + .22 * big)[..., None]; c = mix(c, (.36, .20, .125), (np.clip(rim * .75 + .22 * mid * hold + .10 * hold, 0, 1))[..., None]); c = c * (1 - .72 * np.clip(under, 0, 1))[..., None]; stitch = groove(q - .22, .035) * (np.sin(U * TAU * 26 + (y - y0) * 900) > .1); c = mix(c, (.40, .31, .20), (stitch * .75)[..., None])
        crack = N.scratches(260, .006, lean=2.); r, m, z = np.clip(.62 - .16 * hold * (1 - under) + .10 * fine, .3, .95), one * 0, .00022 * mid + .00012 * fine + .00035 * stitch - .00025 * crack; c = c * (1 - .35 * crack)[..., None]; shade = 1 - .6 * np.clip(under, 0, 1)
    elif k in ('rope', 'cord'):
        n = (p['f'], 0); thick = .0062 if k == 'rope' else .0021; q = ((y - ROPE[0]) / (2 * thick) - U) % 1 if k == 'rope' else (V * 3) % 1; e = q * 2 - 1; strands = 34 if k == 'rope' else 60; t = (U * strands + q * 1.1) % 1; twist = np.sqrt(np.maximum(1 - (t * 2 - 1) ** 2, 0)); fib = N(.0009, .0030, 2); big = N(.03, .02, 2); c = mix((.13, .085, .045), (.40, .295, .170), np.clip(.15 + .62 * twist + .16 * fib + .12 * big, 0, 1)[..., None]) if k == 'rope' else mix((.055, .035, .024), (.23, .15, .092), np.clip(.15 + .6 * twist + .15 * fib, 0, 1)[..., None])
        gap = np.clip(np.abs(e) ** 5, 0, 1); c = c * (1 - .72 * gap)[..., None]; r, m, z = np.clip(.86 + .06 * fib, .5, 1), one * 0, thick * .22 * twist + .00006 * fib; shade = 1 - .65 * gap
    elif k in ('strap', 'rivet'):
        s = np.abs(U * 2 - 1); worn = np.clip(.8 * groove(s - .72, .06) + .7 * sm(V, .9, 1), 0, 1) if k == 'strap' else .8 * (1 - sm(V, .1, .75)); near = sum(groove(np.hypot((U - .5) * .021, y - q), .0062) for q in (.628, .668)) if k == 'strap' else sm(V, .75, 1); c, r, m, z = steel(N, worn, np.clip(.9 * near + (.4 * (1 - sm(V, 0, .15)) if k == 'strap' else 0), 0, 1), 1.2, .5); shade = 1 - .5 * np.clip(near, 0, 1)
    else:
        corner = groove(((U * 8) % 1), .05) + groove(((U * 8) % 1) - 1, .05); foot = groove(y - 2.0062, .0014) + groove(y - 2.0205, .0016) + groove(y - 2.0745, .003); worn = np.clip(.65 * corner * (y > 2.026) * (y < 2.06) + .7 * groove(y - 2.013, .003) + .9 * sm(y, 2.078, 2.095) + .5 * groove(y - 2.059, .004), 0, 1); c, r, m, z = steel(N, worn, np.clip(foot, 0, 1), 1.6, .8); shade = 1 - .55 * np.clip(foot, 0, 1)
    return c, r, m, z, shade


def picture():
    from PIL import Image
    alb, orm, nrm = np.full((SIZE, SIZE, 3), .12), np.tile(A((1., .7, 0)), (SIZE, SIZE, 1)), np.tile(A((.5, .5, 1.)), (SIZE, SIZE, 1)); done = set()
    for p in pieces():
        x, y, w, h = p['box']
        if p['box'] in done: continue
        done.add(p['box']); pad = 6; closes = p['what'] not in ('blade', 'barb', 'strap'); U, V = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h); P = p['f'](U, V); c, r, m, z, s = paint(p, h, w, U, V, P)
        du, dv = np.linalg.norm(np.gradient(P, axis=1), axis=2), np.linalg.norm(np.gradient(P, axis=0), axis=2); gu = ((np.roll(z, -1, 1) - np.roll(z, 1, 1)) / 2 if closes else np.gradient(z, axis=1)) / np.maximum(du, 2e-5); gv = np.gradient(z, axis=0) / np.maximum(dv, 2e-5); n = unit(np.stack([-np.clip(gu, -1.2, 1.2), np.clip(gv, -1.2, 1.2), np.ones_like(z)], -1)); lin = np.clip(c, 0, 1); srgb = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.maximum(lin, 1e-9) ** (1 / 2.4) - .055)
        for img, q in ((alb, srgb * (.62 + .38 * s)[..., None]), (orm, np.stack([s, r, m], -1)), (nrm, n * .5 + .5)): big = np.pad(q, ((pad, pad), (pad, pad), (0, 0)), 'edge'); big[:, :pad], big[:, -pad:] = (big[:, w:w + pad], big[:, pad:2 * pad]) if closes else (big[:, :pad], big[:, -pad:]); img[y - pad:y + h + pad, x - pad:x + w + pad] = big
    to = ROOT / 'models/textures/finish'; to.mkdir(parents=True, exist_ok=True)
    for name, q in (('albedo', alb), ('normal', nrm), ('orm', orm)): Image.fromarray((np.clip(q, 0, 1) * 255 + .5).astype('u1')).save(to / f'spear_{name}.png', optimize=True)
    print('picture:', len(done), 'sheets,', sum(f.stat().st_size for f in to.iterdir()) // 1024, 'KB')


# ------------------------------------------------------------------------------------------------------------------ the model
def mesh(level):
    """-> places, normals, tangents (x y z, side), places on the picture, triangles. The normal is the formula's own where it is round, and has a corner where the iron has one."""
    Ps, Ns, Ts, UVs, Fs, n = [], [], [], [], [], 0
    for p in pieces():
        u, v = p['u'][level], p['v'][level]
        if u is None or v is None: continue
        U, V = np.meshgrid(u, v); P = p['f'](U, V); H, W = U.shape; i = np.arange(H * W).reshape(H, W); q = np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 4); F = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); X = P.reshape(-1, 3); a = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); keep = np.linalg.norm(a, axis=1) > 1e-10; F, a = F[keep], a[keep]
        mid = X[F].mean(1); axis = np.c_[mid[:, 0] * 0, mid[:, 1], mid[:, 2] * 0]; out = mid - axis if p['what'] not in ('barb',) else None
        if out is not None: flip = (a * out).sum() < 0
        else: b = p['f'](A([[.5]]), A([[.45]]))[0, 0] - p['f'](A([[0.]]), A([[.45]]))[0, 0]; c_ = p['f'](A([[1.]]), A([[.45]]))[0, 0] - p['f'](A([[0.]]), A([[.45]]))[0, 0]; h = b - c_ * .5; flip = (a @ h).sum() < 0
        if flip: F, a = F[:, [0, 2, 1]], -a
        f = unit(a); key = np.unique(np.round(X * 2e5).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); at = [[] for _ in range(key.max() + 1)]
        for t, tri in enumerate(F):
            for c in tri: at[key[c]].append(t)
        bend = np.cos(np.radians(38 if p['what'] not in ('leather', 'rope', 'cord', 'wood', 'rivet') else 75)); seen, V_, N_, I = {}, [], [], np.zeros_like(F)
        for t, tri in enumerate(F):
            for c, j in enumerate(tri):
                m = A(at[key[j]]); m = m[f[m] @ f[t] > bend]; nn = a[m].sum(0); nn = nn / np.linalg.norm(nn); k = (int(j), *np.round(nn * 200).astype(int))
                if k not in seen: seen[k] = len(V_); V_.append(j); N_.append(nn)
                I[t, c] = seen[k]
        V_ = A(V_); N_ = A(N_); x, y, w, h = p['box']; uv = np.stack([(x + U.ravel()[V_] * w) / SIZE, (y + V.ravel()[V_] * h) / SIZE], 1); X = X[V_]; e1, e2 = X[I[:, 1]] - X[I[:, 0]], X[I[:, 2]] - X[I[:, 0]]; d1, d2 = uv[I[:, 1]] - uv[I[:, 0]], uv[I[:, 2]] - uv[I[:, 0]]; r = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; g = np.sign(r)[:, None]; tu, tv = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * g, (e2 * d1[:, :1] - e1 * d2[:, :1]) * g; T, B = np.zeros_like(X), np.zeros_like(X)
        for c in range(3): np.add.at(T, I[:, c], tu); np.add.at(B, I[:, c], tv)
        T = unit(T - N_ * (T * N_).sum(1, keepdims=True)); T = np.where(np.linalg.norm(T, axis=1, keepdims=True) < .5, unit(np.cross(N_, A((.3, .9, .2)))), T); side = np.where((np.cross(N_, T) * -B).sum(1) < 0, -1., 1.); Ps.append(X); Ns.append(N_); Ts.append(np.c_[T, side]); UVs.append(uv); Fs.append(I + n); n += len(X)
    return tuple(np.concatenate(q) for q in (Ps, Ns, Ts, UVs, Fs))


# The bind pose is where the shaft rests in her neck, in glTF axes. Like harpoon-bonds the geometry is already there.
BIND = A((1.095198, .715755, 4.656893))
BIND_Q = A((.1136713, -.0190714, -.0473805, .9922047))
BIND_Q /= np.linalg.norm(BIND_Q)
x, y, z, w = BIND_Q
BIND_R = A(((1-2*y*y-2*z*z, 2*x*y-2*z*w, 2*x*z+2*y*w),
            (2*x*y+2*z*w, 1-2*x*x-2*z*z, 2*y*z-2*x*w),
            (2*x*z-2*y*w, 2*y*z+2*x*w, 1-2*x*x-2*y*y)))

# Joint 94 (HandR) under wrist 74. Transform finisher.py's fist centre (.088, 0, -.034) into that slot, reversing X for glTF.
# The shaft follows slot +Y. Turn the barbs around it to match the two-handed blow at frame 266.
GRIP = A((.00585, .03165, -.01901))
c, s = np.cos(np.radians(159)), np.sin(np.radians(159))
HAND_R = A(((c, 0, s), (0, 1, 0), (-s, 0, c)))
HIT = round(4.43 * FPS)


class Glb:
    NODES = [dict(name='root', children=[1]), dict(name='spear', translation=BIND.tolist(), rotation=BIND_Q.tolist(), children=[2]), dict(name='end', translation=[0, LONG, 0])]
    def __init__(s, hand=False):
        s.b, s.j = bytearray(), dict(asset=dict(version='2.0', generator='art/dragon/spear.py'), scene=0, scenes=[dict(nodes=[0])], nodes=[dict(n) for n in s.NODES], accessors=[], bufferViews=[])
        if hand:
            s.j['nodes'] = [dict(name='spear_hand', mesh=0)]
            return
        G = np.tile(np.eye(4), (3, 1, 1))
        G[1:, :3, :3], G[1:, :3, 3] = BIND_R.T, -BIND_R.T @ BIND
        G[2, 1, 3] -= LONG
        s.j['skins'] = [dict(joints=[0, 1, 2], skeleton=0, inverseBindMatrices=s.put(G.transpose(0, 2, 1).reshape(3, 16)))]
    def put(s, a, kind=None, target=None, ends=False):
        a = A(a); a = a.astype('<f4') if a.dtype.kind == 'f' else a
        while len(s.b) % 4: s.b.append(0)
        s.j['bufferViews'].append(dict(buffer=0, byteOffset=len(s.b), byteLength=a.nbytes, **({'target': target} if target else {}))); s.b += a.tobytes(); k = a.reshape(len(a), -1).shape[1]; s.j['accessors'].append(dict(bufferView=len(s.j['bufferViews']) - 1, componentType={'<f4': 5126, '<u2': 5123, '<u4': 5125, '|u1': 5121}[a.dtype.str], count=len(a), type=kind or {1: 'SCALAR', 2: 'VEC2', 3: 'VEC3', 4: 'VEC4', 16: 'MAT4'}[k], **(dict(min=[float(x) for x in a.reshape(len(a), -1).min(0)], max=[float(x) for x in a.reshape(len(a), -1).max(0)]) if ends else {}))); return len(s.j['accessors']) - 1
    def save(s, path):
        while len(s.b) % 4: s.b.append(0)
        s.j['buffers'] = [dict(byteLength=len(s.b))]; j = json.dumps(s.j, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); path = Path(path); path.parent.mkdir(parents=True, exist_ok=True); path.write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(s.b)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(s.b), b'BIN\0') + bytes(s.b))


def model():
    for level in range(4):
        P, N, T, uv, F = mesh(level)
        assert len(P) < 65536
        for hand, name, R, origin in ((True, 'spear_hand', HAND_R, GRIP - (0, LONG / 2, 0)), (False, 'spear', BIND_R, BIND)):
            g = Glb(hand)
            a = dict(POSITION=g.put(P @ R.T + origin, target=34962, ends=True), NORMAL=g.put(N @ R.T, target=34962),
                     TANGENT=g.put(np.c_[T[:, :3] @ R.T, T[:, 3]], target=34962), TEXCOORD_0=g.put(uv, target=34962))
            if not hand:
                J = np.zeros((len(P), 4), 'u1'); J[:, 0] = 1
                W = np.zeros((len(P), 4), 'f4'); W[:, 0] = 1
                a.update(JOINTS_0=g.put(J, target=34962), WEIGHTS_0=g.put(W, target=34962))
                g.j['nodes'].append(dict(name='spear_body', mesh=0, skin=0)); g.j['scenes'][0]['nodes'].append(3)
            g.j['materials'] = [dict(name='finish_spear', doubleSided=False, pbrMetallicRoughness=dict(metallicFactor=1, roughnessFactor=1))]
            g.j['meshes'] = [dict(name=name, primitives=[dict(attributes=a, indices=g.put(F.reshape(-1).astype('<u2'), target=34963), material=0)])]
            g.save(ROOT / f'models/finish/{name}{f"_lod{level}" if level else ""}.glb')


def quats(R):
    """Turns (x y z w) that don't jump to the other sign."""
    out = []
    for m in R:
        w, V = np.linalg.eigh(A([[m[0, 0] - m[1, 1] - m[2, 2], m[0, 1] + m[1, 0], m[0, 2] + m[2, 0], m[2, 1] - m[1, 2]], [m[0, 1] + m[1, 0], m[1, 1] - m[0, 0] - m[2, 2], m[1, 2] + m[2, 1], m[0, 2] - m[2, 0]], [m[0, 2] + m[2, 0], m[1, 2] + m[2, 1], m[2, 2] - m[0, 0] - m[1, 1], m[1, 0] - m[0, 1]], [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], m[0, 0] + m[1, 1] + m[2, 2]]]) / 3)
        q = V[:, 3]; out.append(-q if (out and q @ out[-1] < 0) or (not out and q[3] < 0) else q)
    return A(out)


def clips(folder):
    """Hang it on her root before the scene. Only the blow starts the full-size motion."""
    M = np.load(f'{folder}/spear.npz')['M'].astype(float); mirror = np.diag((-1., 1, 1)); R, X = mirror @ M[:, :, :3] @ mirror, M[:, :, 3] * (-1, 1, 1); assert abs(np.linalg.det(R) - 1).max() < 1e-4; end = round(8.6 * FPS); off = np.abs(M[end:] - M[-1]).max(); assert off < .001, off; g = Glb(); g.j['animations'] = []
    for name, r, x in (('waits', R[[HIT, HIT]], X[[HIT, HIT]]), ('acts', R[HIT:], X[HIT:]), ('sticks', R[[-1, -1]], X[[-1, -1]])):
        t = np.arange(len(r)) / FPS if len(r) > 2 else A((0., 1.))
        i = g.put(t, ends=True)
        tracks = dict(rotation=quats(r), translation=x)
        if name == 'waits': tracks['scale'] = np.full((2, 3), .001)
        g.j['animations'].append(dict(name=name, samplers=[dict(input=i, output=g.put(v), interpolation='LINEAR') for v in tracks.values()],
                                      channels=[dict(sampler=k, target=dict(node=1, path=p)) for k, p in enumerate(tracks)]))
    g.save(ROOT / 'models/finish/spear-clips.glb'); print(len(M), 'pictures; it ends in her at', M[-1, :, 3].round(3).tolist(), '; still from 8.6 s on within', round(off * 1000, 2), 'mm')


# ------------------------------------------------------------------------------------------------------------------ into the mod
BLOCKS = uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77'); KIND, BODY, MOVES, SKELETON, LOOK = 'finish-spear', 'finish-spear-body', 'finish-spear-moves', 'finish_spear', 'finish.spear'
STATES = {'finish_spear_waits': ('waits', True), 'finish_spear': ('acts', False), 'finish_spear_sticks': ('sticks', True)}      # as LiveSpear.cs asks for them
SAYS = 'Made by art/dragon/spear.py: change it there and run it again. '; WHY = 'Written by art/dragon/spear.py'; BOX = dict(min=[-3, -1, -1], max=[3, 4, 7])
ident = lambda what: str(uuid.uuid5(BLOCKS, f'kiln-warhorse:{what}')); recipe = lambda clip, loops: f'{SKELETON}.{clip}' + ('' if loops else '.once')


def lines():
    """What the cook makes of all that the finish brings, and under which ids: a file without its line isn't in the package."""
    a = lambda guid, kind, file, **more: {'kind': 'resource', 'guid': guid, 'type': kind, 'part': 0, 'file': f'cooked/{file}.bin', 'mode': 'new', **more}; clip = lambda name, guid=None: a(guid or ident(f'clip:{name}'), 'keen::JointAnimation', f'clip_{name}'); graph = 'keen::anim_graph::runtime_graph::AnimationGraphResource2_0'
    return [clip('dragonrider.finish', str(uuid.uuid5(uuid.NAMESPACE_DNS, 'kiln-warhorse:clip/rider_dragon_finish'))), clip('dragon.slain.once'), clip('dragon.slain_lies'), a(ident(f'graph:{MOVES}'), graph, f'graph_{MOVES}'), a(ident(f'graph:{MOVES}.{BODY}'), graph, f'graph_{MOVES}.{BODY}'), a(ident(f'skeleton:{SKELETON}'), 'keen::ModelHierarchyResource', f'{SKELETON}.skeleton'),
            *(clip(recipe(c, l)) for c, l in STATES.values()),
            *(entry for n in ('spear', 'spear_hand') for entry in ({'kind': 'blob', 'file': f'cooked/models_finish_{n}.blob'},
              a(ident(f'model:models/finish/{n}'), 'keen::RenderModel', f'models_finish_{n}', patch=[{'offset': 272, 'blob': f'cooked/models_finish_{n}.blob'}])))]


def steps():
    return [{'tool': 'animcook', 'op': 'skeleton', 'name': SKELETON, 'gltf': '../models/finish/spear.glb', 'comment': WHY},
            {'tool': 'animcook', 'op': 'clips', 'skeleton': SKELETON, 'gltf': '../models/finish/spear-clips.glb', 'comment': WHY, 'tolerance': {'rotation': .0002, 'position': .0003}, 'clips': {recipe(c, l): {'animation': c, 'loop': l} for c, l in STATES.values()}},
            *({'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/finish/{n}.glb', 'lods': [f'../models/finish/{n}_lod{k}.glb' for k in (1, 2, 3)],
               'pixelSizes': [0, .0025, .008, .035], **({'skeleton': SKELETON} if n == 'spear' else {}), 'materialMap': {'finish_spear': LOOK},
               **({'bounds': BOX} if n == 'spear' else {}), 'name': f'models/finish/{n}', 'stem': f'models_finish_{n}', 'mode': 'new', 'comment': WHY} for n in ('spear', 'spear_hand'))]


def wire():
    text = lambda d: json.dumps(d, indent=2, ensure_ascii=False) + '\n'; write = lambda file, key, v, why: (ROOT / f'blocks/{KIND}.{file}.json').write_text(text({'format': 1, 'comment': SAYS + why, key: v}))
    T = 'models/textures/finish/spear_'; still = {'clip': 'waits', 'blendIn': 0}; like = json.loads((ROOT / 'blocks/trap-moves.creatures.json').read_text())['creatures']['trap-post-a-moving']
    write('materials', 'materials', {LOOK: {'albedo': T + 'albedo.png', 'normal': T + 'normal.png', 'metallicRoughness': T + 'orm.png', 'occlusion': T + 'orm.png'}}, 'The spear a dragon is finished with.')
    write('bodies', 'bodies', {BODY: {'model': 'models/finish/spear.glb', 'skeleton': SKELETON, 'slots': {'Head': 'end', 'Chest': 'spear', 'Pelvis': 'root'}, 'size': {'radius': .15, 'height': .3}, 'colliders': [{'shape': 'capsule', 'radius': .1, 'height': .2}] * 2, 'visualBounds': BOX}}, 'The root is hers. The point moves on its own joint.')
    write('animations', 'animations', {MOVES: {'clips': 'models/finish/spear-clips.glb', 'skeleton': SKELETON, 'retarget': {}, 'idle': still, 'walk': still, 'run': still, 'states': {n: {'clip': c, 'loop': l, 'blendIn': 0} for n, (c, l) in STATES.items()}}}, 'The point waits inside her neck. The blow begins at full size.')
    write('creatures', 'creatures', {KIND: {**like, 'name': 'The spear in a dragon', 'body': BODY, 'animation': MOVES}}, 'No mind, nothing to strike, never in a save (src/Dragon/Hunt/LiveSpear.cs).')
    def among(path, key, ours, new, at):
        old = path.read_text(); d = json.loads(old); assert text(d).strip() == old.strip(), f'{path} is written another way than this would write it'; rest = [e for e in d[key] if not ours(e)]; k = at(rest); d[key] = rest[:k] + new + rest[k:]; path.write_text(text(d) if old.endswith('\n') else text(d)[:-1])
    among(ROOT / 'assets/cook.json', 'steps', lambda s: s.get('comment') == WHY or s.get('name') == 'models/finish/spear', steps(), lambda r: 1 + max(i for i, s in enumerate(r) if str(s.get('name', '')).startswith('models/trap/')))
    mine = {l['file'] for l in lines()}; among(ROOT / 'assets/assets.json', 'entries', lambda e: e['file'] in mine, lines(), lambda r: next(i for i in range(len(r)) if all(e['file'].startswith('graphs/') for e in r[i:]))); print(len(steps()), 'steps,', len(lines()), 'lines')


if __name__ == '__main__':
    what, *a = sys.argv[1:]; {'paint': picture, 'model': model, 'clips': clips, 'wire': wire}[what](*a)
