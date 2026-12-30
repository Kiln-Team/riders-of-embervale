# SPDX-License-Identifier: MIT
"""What players build for their mounts, as solids (solid.py). A piece is a list of parts; each is sculpted once, laid on the picture once and may stand in several places.
Blender's axes: x along a trough, z up, and what is the front looks to -y (the game's and glTF's z)."""
import math

import numpy as np
import roost
from solid import ball, box, cut, noise, rock, round_, skin, smax, smin, timber, turn

UP = np.eye(3)


class Part:
    """look: what it is made of (paint.py). f: its solid, in its own axes, between lo and hi. grain: the way the wood was grown. places: (turn, place) of each copy; `tris`: how many triangles near by. unseen: which triangles (their middles, where they look) nobody can ever see. room: how large on the picture against the others. aside: it fills the piece and is there only sometimes. alone: nothing throws a shadow on it for the bake (its many copies lie each in another place)."""
    def __init__(s, name, look, f, lo, hi, step, tris, places=((UP, (0, 0, 0)),), grain=2, room=1., pith=(0., 0.), unseen=None, far=.02, aside=False, alone=False):
        s.name, s.look, s.f, s.lo, s.hi, s.step, s.tris, s.places, s.grain, s.room, s.pith, s.unseen, s.far, s.aside, s.alone = name, look, f, lo, hi, step, tris, list(places), grain, room, pith, unseen, far, aside, alone

    def made(s): return skin(s.f, s.lo, s.hi, s.step)


# --------------------------------------------------------------------------------------------------------------------- the water trough: a hollowed log in two cradles
LONG, RIM, MID, R = 1.10, .75, .47, .43          # half its length, how high its rim is, the log's middle, how thick it is
WATER = .665


def log(p, more=0.):
    """The log before anybody hollowed it, flat on top."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2] - MID; a = np.stack([x * .35, y, z], -1); big = R * (1 + .035 * noise(a, 1.6, 3)) + .010 * noise(p, (1.1, 6., 6.), 4) + .012 * x
    d = np.hypot(y * .97, z) - big - more; d = smax(d, p[..., 2] - RIM - .006 * noise(p, (2.2, 3., 1.), 5) - more, .022); return d


def ends(p, more=0.):
    return np.abs(p[..., 0] + .02 * noise(p * [0, 1, 1], 2.5, 6)) - LONG - more


def hollow(p):
    q = p - np.array([0, 0, .74], np.float32); q[..., 1] *= 1 + .10 * noise(p, (1.5, .5, .5), 8); return box(q, (.955, .262, .415), .13) + .010 * np.abs(noise(p, (6.5, 6., 6.), 9)) - .004


def trunk(p):
    d = smax(log(p), ends(p), .028) + .0035 * noise(p, (1.3, 24., 24.), 10, 2) + .006 * np.abs(noise(p, (3.2, 7., 7.), 11)) - .003
    for x, a, r in ((-.42, 215, .055), (.55, 322, .045), (.12, 268, .04)):          # where branches were
        c = np.array([x, np.cos(np.radians(a)) * R, MID + np.sin(np.radians(a)) * R]); far = np.sqrt(((p - c) ** 2).sum(-1)); d = d - .022 * np.exp(-(far / r) ** 2) + .020 * np.exp(-(far / (r * .42)) ** 2)
    d = cut(d, hollow(p), .020)
    for x, y, wide in ((1, .10, .006), (-1, -.16, .005), (1, -.23, .0045)):          # cracks in its ends
        run = np.clip(1 - (LONG - p[..., 0] * x) / .34, 0, 1); line = np.abs(p[..., 1] - y - (p[..., 2] - .3) * y * 1.1 - .012 * noise(p, 5., 13)) - wide * run; d = np.where(run > 0, smax(d, -np.maximum(line, np.abs(p[..., 2] - .28) - .20 * run), .004), d)
    return d


def band(at, half=.034, thick=.010, seed=0):
    """An iron band bent round the log from rim to rim, its ends turned in over the rim, with nails."""
    def f(p):
        a = log(p, .002); d = np.maximum(np.abs(a - thick * .5) - thick * .5, np.abs(p[..., 0] - at - .004 * noise(p, 3., seed)) - half) - .002 + .0022 * noise(p, 12., seed + 1); inside = box(p - np.array([0, 0, .9], np.float32), (3, .285, .6), .01); d = np.maximum(d, -inside)
        for s in (-1, 1):
            for g in np.radians((24, -12, -52)):          # nails
                c = np.array([at, s * np.cos(g) * (R + .012), MID + np.sin(g) * (R + .012)]); d = smin(d, ball(p, c, .017), .004)
            d = smin(d, ball(p, (at, s * .315, RIM + .010), .014), .003)
        return d
    return f


def cradle(p):
    """A block of oak across, cut out for the log."""
    d = timber((.105, .50, .165), 31, 1, 1.2, 4, .010, .005)(p - np.array([0, 0, .165], np.float32)); q = p - np.array([.70, 0, 0], np.float32); return cut(d, log(q, .003), .010)


def stake(p): d = timber((.052, .046, .30), 41, 2, 1.3, 2, .010, .004)(p); return smax(d, (p[..., 2] - .30) + np.abs(p[..., 0]) * .7 + np.abs(p[..., 1]) * .5 + .02, .012)


def stake_places():
    out = []
    for x in (-.70, .70):
        for s in (-1, 1): out.append((turn(x=-s * 9, z=0 if s * x > 0 else 180), (x + .010 * s, s * .475, .29)))
    return out


def flat(x, y, z, nx, ny, dome=0.):
    """A level piece with soft corners, as corners, triangles and nothing bent: water, or what fills a trough."""
    u, v = np.meshgrid(np.linspace(-1, 1, nx + 1), np.linspace(-1, 1, ny + 1), indexing='ij'); s = np.sqrt(np.maximum(0, 1 - np.maximum(np.abs(u) - .75, 0) ** 2 * 5)); V = np.stack([u * x, v * y * s, np.full(u.shape, z) + dome * (1 - u ** 4) * (1 - v ** 2)], -1).reshape(-1, 3); i = np.arange(nx)[:, None] * (ny + 1) + np.arange(ny); q = np.stack([i, i + ny + 1, i + ny + 2, i + 1], -1).reshape(-1, 4); return V, np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])


def under_water(c, n, q): return (q[..., 2].max(1) < WATER - .012) & (np.abs(c[:, 0]) < .97) & (np.abs(c[:, 1]) < .29) & (c[:, 2] > .28)
def on_the_floor(c, n, q): return (n[:, 2] < -.8) & (q[..., 2].max(1) < .03)
def on_the_log(c, n, q): out = np.stack([c[:, 0] * 0, c[:, 1], c[:, 2] - MID], 1); out /= np.linalg.norm(out, axis=1, keepdims=True); return ((n * out).sum(1) < -.5) & (log(c.astype(np.float32)) < .008)


def pool():
    V, F = flat(.975, .285, WATER, 60, 20); return V, F, np.zeros((len(V), 2)), flat(.975, .285, WATER, 8, 3)


def water_trough():
    f = lambda a, b: ((-LONG - .06, -.52, a), (LONG + .06, .52, b))
    w = Part('water', 'water', None, None, None, 0, 0, far=.05); w.given = pool
    return [Part('trunk', 'log', trunk, *f(.0, .80), .0055, 3300, grain=0, pith=(.02, MID - .04), far=.03, unseen=under_water), Part('band_a', 'iron', band(-.93, seed=50), (-1.0, -.5, .0), (-.86, .5, .8), .0035, 420, room=1.05, far=.012, unseen=on_the_log), Part('band_b', 'iron', band(-.02, seed=60), (-.1, -.5, .0), (.06, .5, .8), .0035, 420, room=1.05, far=.012, unseen=on_the_log),
            Part('band_c', 'iron', band(.93, seed=70), (.86, -.5, .0), (1.0, .5, .8), .0035, 420, room=1.05, far=.012, unseen=on_the_log), Part('cradle', 'oak', cradle, (-.14, -.54, -.02), (.14, .54, .36),   .004, 320, [(UP, (-.70, 0, 0)), (turn(z=180), (.70, 0, 0))], 1, unseen=on_the_floor), Part('stake', 'oak', stake, (-.08, -.08, -.33), (.08, .08, .33), .003, 90, stake_places(), 2),
            w]


# --------------------------------------------------------------------------------------------------------------------- the feed trough: boards on two trestles, a small bin for grain at one end
LEAN = 23.5; FOOT, SPREAD = .36, math.tan(math.radians(LEAN))          # how far its sides lean out; how high its floor lies
def wide(z): return .235 + SPREAD * (z - FOOT)          # from its middle to the inside of a side, at a height


def end_board(p):
    """Two boards one over the other, sawn to the slope of the sides."""
    q = p - np.array([0, 0, .55], np.float32); d = timber((.024, .46, .205), 71, 1, 1.3, 3, .004)(q); d = smax(d, (np.abs(p[..., 1]) - wide(p[..., 2]) - .012) * math.cos(math.radians(LEAN)), .008); return cut(d, np.maximum(np.abs(p[..., 2] - .565 - .006 * noise(p * [0, 1, 0], 3., 72)) - .004, .012 - np.abs(p[..., 0])), .005)


def strap(at, seed):
    """An iron band under the trough and up both sides, nailed on."""
    def f(p):
        out = np.maximum((np.abs(p[..., 1]) - wide(p[..., 2]) - .046) * math.cos(math.radians(LEAN)), FOOT - .046 - p[..., 2]); d = np.maximum(np.maximum(np.abs(out - .003) - .004, np.abs(p[..., 0] - at - .003 * noise(p, 3., seed)) - .029), p[..., 2] - .742) - .002 + .0020 * noise(p, 12., seed + 1)
        for s in (-1, 1):
            for z in (.43, .56, .69): d = smin(d, ball(p, (at, s * (wide(z) + .056), z), .014), .004)
        return d
    return f


def heap(x, y, z, high, seed, nx, ny, rough=.012):
    """What lies in it: level at the boards, heaped in the middle."""
    def f():
        V, F = flat(x, y, z, nx, ny, high); V[:, 2] += rough * noise(V.astype(np.float32), 5., seed, 2); a = V[:, :2] / [x, y]; bent = np.stack([0 * a[:, 0], -np.clip((np.abs(a).max(1) - .78) / .22, 0, 1)], 1); W, G = flat(x, y, z, 10, 6, high); W[:, 2] += rough * noise(W.astype(np.float32), 5., seed, 2); return V, F, bent, (W, G)
    return f


def feed_trough():
    side = lambda s, up: (turn(x=-s * LEAN, z=0 if s > 0 else 180) if False else turn(x=-LEAN) if s > 0 else turn(z=180) @ turn(x=-LEAN), (0., s * (wide(FOOT + .010 + up) + .020), FOOT + .010 + up)); board = lambda seed: timber((1.06, .019, .102), seed, 0, 1.4, 3, .006, .004); lo, hi = (-1.09, -.05, -.13), (1.09, .05, .13)
    g = Part('grain', 'grain', None, None, None, 0, 0, [(UP, (.665, 0, 0))], far=.05, aside=True, room=1.1); g.given = heap(.300, wide(.640) + .004, .640, .050, 91, 40, 40)
    return [Part('low', 'plank', board(61), lo, hi, .0050, 260, [side(1, .098), side(-1, .098)], 0), Part('high', 'plank', board(62), lo, hi, .0050, 260, [side(1, .296), side(-1, .296)], 0), Part('floor', 'manger', timber((1.05, .245, .019), 63, 0, 1.2, 4, .005), (-1.08, -.28, -.05), (1.08, .28, .05), .0055, 260, [(UP, (0, 0, FOOT - .012))], 0),
            Part('end', 'oak', end_board, (-.05, -.48, .32), (.05, .48, .78), .0045, 280, [(UP, (-1.0, 0, 0)), (turn(z=180), (1.0, 0, 0))], 1), Part('between', 'plank', lambda p: smax(timber((.013, .46, .165), 73, 1, 1.2, 1, .004)(p - np.array([0, 0, .53], np.float32)), (np.abs(p[..., 1]) - wide(p[..., 2]) + .001) * math.cos(math.radians(LEAN)), .005), (-.04, -.44, .33), (.04, .44, .73), .0045, 160, [(UP, (.345, 0, 0))], 1),
            Part('rim', 'oak', timber((1.10, .034, .019), 64, 0, 1.5, 2, .007), (-1.13, -.06, -.04), (1.13, .06, .04), .0045, 240, [(turn(x=-6), (0, .425, .738)), (turn(z=180) @ turn(x=-6), (0, -.425, .738))], 0), Part('leg', 'oak', timber((.050, .042, .372), 65, 2, 1.5, 3, .008, .005), (-.08, -.08, -.40), (.08, .08, .40), .0045, 210, [(turn(x=-s * 9) @ turn(z=180 * (x * s > 0)), (x, s * .452, .362)) for x in (-.70, .70) for s in (-1, 1)], 2),
            Part('beam', 'oak', timber((.055, .53, .046), 66, 1, 1.4, 3, .008, .005), (-.08, -.56, -.07), (.08, .56, .07), .0045, 210, [(UP, (-.70, 0, .285)), (turn(z=180), (.70, 0, .285))], 1), Part('brace', 'oak', timber((.72, .026, .036), 67, 0, 1.3, 2, .009), (-.75, -.06, -.07), (.75, .06, .07), .0045, 150, [(UP, (0, 0, .215))], 0),
            Part('strap', 'iron', strap(0, 81), (-.05, -.50, .29), (.05, .50, .76), .0036, 380, [(UP, (-.40, 0, 0)), (turn(z=180), (.40, 0, 0))], room=1.05, far=.012), Part('corner', 'iron', strap(0, 85), (-.05, -.50, .29), (.05, .50, .76), .0036, 380, [(UP, (-.945, 0, 0)), (turn(z=180), (.945, 0, 0))], room=1.05, far=.012), g]


def hay(level, mesh): from beds import hay as h; return h(level, (-.975, .325), wide(.655) - .012, .655, .150)          # noqa: E702


# --------------------------------------------------------------------------------------------------------------------- the stall: a gabled roof of shakes on six posts, rails at its sides, boards behind
SIDE, FRONT, BACK, PLATE, RIDGE, SLOPE = 1.95, -2.45, 2.50, 3.50, 5.04, 36.          # where its posts stand; how high the plates' middle and the ridge are
DOWN = 3.12          # from the ridge to the eaves, along the roof
def roof(s, u, y, off=0., tip=0., twist=0.):
    """A place on the roof: s the side (1: +x), u metres down from the ridge, off metres above it."""
    a = math.radians(SLOPE); R = turn(y=SLOPE - tip) @ turn(z=twist); at = np.array([u * math.cos(a) + off * math.sin(a), y, RIDGE - u * math.sin(a) + off * math.cos(a)]); Z = turn(z=0 if s > 0 else 180); q = Z @ at; q[1] = y; return Z @ R, tuple(q)


def shake(seed, half):
    """A split shake, thin at its head and thick at its foot, the foot torn and split."""
    rnd = np.random.default_rng(seed); at = rnd.uniform(-.5, .5) * half
    def f(p):
        t = (p[..., 0] + .29) / .58; q = p.copy(); q[..., 2] += .010 * noise(p * [1, 1, 0], (1.5, 4., 1.), seed) ; d = box(q, (.29, half, .017), .006) + .004 * noise(p, (1.4, 22., 3.), seed + 1, 2) + .006 * (1 - t); torn = p[..., 0] - .275 + .030 * noise(p * [0, 1, 0], 7., seed + 2) + .012 * noise(p * [0, 1, 0], 24., seed + 3); d = smax(d, torn, .005)
        return cut(d, np.maximum(np.abs(p[..., 1] - at - .010 * noise(p * [1, 0, 0], 5., seed + 4)) - .0045, .10 + .06 * (seed % 3) - p[..., 0]), .004)
    return f


def shakes():
    """Row over row from the eaves up, each covering the joints of the one below."""
    r = np.random.default_rng(3); halves = (.150, .185, .165, .200, .175, .190); places = [[] for _ in halves]; rows = 9
    for s in (1, -1):
        for k in range(rows):
            y = -2.965 + r.uniform(-.01, .03); u = DOWN - .24 - k * .342
            while y < 2.90: i = int(r.integers(len(halves))); y = min(y + halves[i], 2.965 - halves[i]); places[i].append(roof(s, u + r.uniform(-.022, .022), y, .050 + r.uniform(0, .008), 3.6 + r.uniform(-.6, .8), r.uniform(-1.6, 1.6))); y += halves[i] + .008
    return [Part(f'shake_{i}', 'shake', shake(110 + 7 * i, h), (-.33, -h - .02, -.05), (.33, h + .02, .05), .0045, 30, places[i], 0, 1.5, unseen=lambda c, n, q: n[:, 2] < -.6, alone=True) for i, h in enumerate(halves)]


def sheet(p):
    """The boards the shakes lie on: one sees them from below."""
    k = .245; q = p.copy(); at = np.floor(p[..., 0] / k); q[..., 0] = p[..., 0] - (at + .5) * k; lift = .006 * np.sin(at * 12.9) ; q[..., 2] -= lift; return np.maximum(box(q, (k / 2 - .004, 2.93, .013), .004) + .002 * noise(p, (20., 1.4, 20.), 141), np.abs(p[..., 0]) - DOWN / 2 + .03)


def far_roof(p):
    """One side of the roof as one board with nine steps in it: what is left of the shakes from far away."""
    k = .342; t = ((p[..., 0] + DOWN / 2) / k) % 1.; y = np.floor((p[..., 0] + DOWN / 2) / k) * .17 + p[..., 1]; joint = np.abs((y / .34) % 1. - .5) * .34; return np.minimum(box(p, (DOWN / 2 + .02, 2.95, .035 + .0), .01), 9.) - .024 * t + .012 * np.exp(-(joint / .012) ** 2) + .004 * noise(p, (1.4, 22., 3.), 144)


def pole(seed, long, thick):
    def f(p): q = p.copy(); q[..., 1] += .030 * noise(p * [1, 0, 0], .8, seed); q[..., 2] += .030 * noise(p * [1, 0, 0], .8, seed + 1); a = np.arctan2(q[..., 1], q[..., 2]); return round_(q, thick * (1 + .10 * noise(p * [1, 0, 0], 2., seed + 2)), long, 0, .012) + .004 * noise(p, (1.6, 16., 16.), seed + 3, 2) + .004 * np.abs(noise(p, (3., 9., 9.), seed + 4)) + 0 * a
    return f


def around(half, z, seed):
    """An iron band round a post."""
    def f(p):
        d = np.abs(box(p, (half, half, 9.), .02) - .004) - .005; d = np.maximum(d, np.abs(p[..., 2] - .004 * noise(p, 3., seed)) - z) - .002 + .002 * noise(p, 12., seed + 1)
        for s in (-1, 1): d = smin(smin(d, ball(p, (s * half * .5, -half - .010, 0), .016), .004), ball(p, (s * half * .5, half + .010, 0), .016), .004); d = smin(smin(d, ball(p, (-half - .010, s * half * .5, 0), .016), .004), ball(p, (half + .010, s * half * .5, 0), .016), .004)
        return d
    return f


def shoe(p):
    """A horseshoe over the way in, open to the top."""
    x, z = p[..., 0], p[..., 2]; far = np.hypot(x / .092, (z + .010) / .115); arc = np.abs(far - 1) * .10 - .019; d = np.maximum(np.maximum(arc, np.abs(p[..., 1]) - .008), z - .085) - .002 + .002 * noise(p, 14., 171)
    for a in (200, 235, 270, 305, 340): d = cut(d, ball(p, (.092 * math.cos(math.radians(a)), -.010, -.010 + .115 * math.sin(math.radians(a))), .008), .002)
    return d


def stall():
    rows = (FRONT, .02, BACK); post = lambda seed: timber((.115, .115, 1.72), seed, 2, 1.4, 4, .016, .008); P3 = ((-.17, -.17, -1.76), (.17, .17, 1.76)); three = [[(turn(z=90 * k), (s * SIDE, y, 1.74)) for k, s, y in q] for q in (((0, -1, FRONT), (2, 1, BACK)), ((0, 1, FRONT), (1, -1, BACK)), ((1, -1, .02), (3, 1, .02)))]; ground = lambda c, n, q: q[..., 2].max(1) < -1.66
    raf = [y for y in (FRONT, -1.22, .02, 1.26, BACK)]; pl = np.random.default_rng(8); planks = [[], [], []]
    for i, x in enumerate(np.arange(-1.72, 1.73, .246)): planks[(i * 2 + i // 3) % 3].append((turn(y=pl.uniform(-.8, .8), z=180 * (i % 2)), (x, BACK + .10, .93 + pl.uniform(-.03, .03))))
    rails = [[], []]
    for i, (s, z) in enumerate((s, z) for s in (-1, 1) for z in (.52, .98, 1.44)):
        for k, y in enumerate((FRONT + 1.235, 1.26)): rails[(i + k) % 2].append((turn(z=90 + 180 * ((i // 2 + k) % 2)) @ turn(y=pl.uniform(-.9, .9)), (s * (SIDE - .01), y, z + pl.uniform(-.02, .02))))
    brace = [(turn(z=0 if s < 0 else 180) @ turn(y=45), (s * (SIDE - .37), y, 3.22)) for s in (-1, 1) for y in (FRONT, BACK)] + [(turn(z=90 if f > 0 else -90) @ turn(y=45), (s * SIDE, y + f * .37, 3.05)) for s in (-1, 1) for y, f in ((FRONT, 1), (BACK, -1))]
    bar = lambda s, y: roof(s, DOWN / 2 - .17, y, .045)
    return [*(Part(f'post_{k}', 'post', post(101 + k), *P3, .010, 170, three[k], 2, unseen=ground) for k in range(3)), Part('plate', 'plank', timber((.105, 2.86, .100), 104, 1, 1.4, 5, .016, .007), (-.15, -2.9, -.15), (.15, 2.9, .15), .011, 200, [(UP, (-SIDE, .02, PLATE)), (turn(z=180), (SIDE, .02, PLATE))], 1),
            Part('tie', 'plank', timber((1.90, .095, .092), 105, 0, 1.4, 5, .014, .007), (-2.27, -.14, -.14), (2.27, .14, .14), .010, 190, [(turn(z=180 * (k == 1)), (0, y, PLATE)) for k, y in enumerate(rows)], 0), Part('ridge', 'plank', timber((.075, 2.90, .095), 106, 1, 1.2, 3, .012, .006), (-.12, -2.95, -.14), (.12, 2.95, .14), .011, 140, [(UP, (0, .02, RIDGE - .16))], 1),
            Part('rafter', 'plank', timber((1.50, .050, .062), 107, 0, 1.3, 3, .014, .006), (-1.55, -.09, -.10), (1.55, .09, .10), .008, 90, [roof(s, DOWN / 2, y, -.080) for s in (-1, 1) for y in raf], 0), Part('king', 'plank', timber((.080, .080, .66), 108, 2, 1.3, 2, .010, .006), (-.12, -.12, -.70), (.12, .12, .70), .008, 90, [(turn(z=90 * k), (0, y, 4.20)) for k, y in enumerate(rows)], 2),
            Part('brace', 'plank', timber((.055, .055, .52), 109, 2, 1.3, 2, .014, .005), (-.09, -.09, -.56), (.09, .09, .56), .007, 80, brace, 2), Part('sheet', 'plank', sheet, (-DOWN / 2 - .01, -2.95, -.03), (DOWN / 2 + .01, 2.95, .03), .011, 420, [roof(s, DOWN / 2, 0., .012) for s in (-1, 1)], 1, .55), *shakes(), Part('far_roof', 'far_shake', far_roof, (-DOWN / 2 - .06, -3.0, -.08), (DOWN / 2 + .06, 3.0, .09), .012, 44, [roof(s, DOWN / 2 + .02, 0., .050) for s in (-1, 1)], 0, .55, aside=True),
            Part('cap', 'shake', timber((.135, 2.98, .017), 151, 1, 1.6, 4, .012, .005), (-.18, -3.02, -.06), (.18, 3.02, .06), .008, 190, [roof(1, .105, 0., .110), roof(-1, .100, 0., .125)], 1, 1.1), *(Part(f'gable_{k}', 'oak', timber((1.76, .024, .105), 152 + k, 0, 1.5, 1, .012, .005), (-1.8, -.06, -.16), (1.8, .06, .16), .008, 150, [(bar(s, y)[0], tuple(np.array(bar(s, y)[1]) + [0, d, 0])) for s, y, d in q], 0) for k, q in enumerate((((1, -2.985, 0.), (-1, 2.985, 0.)), ((-1, -2.985, -.014), (1, 2.985, .014))))),
            *(Part(f'plank_{k}', 'plank', timber((.116, .019, .90), 161 + k, 2, 1.5, 3, .008, .004), (-.15, -.05, -.94), (.15, .05, .94), .006, 90, planks[k], 2) for k in range(3)), Part('across', 'oak', timber((1.86, .036, .062), 164, 0, 1.4, 3, .010, .005), (-1.9, -.07, -.10), (1.9, .07, .10), .008, 110, [(UP, (0, BACK + .035, .55)), (turn(z=180), (0, BACK + .035, 1.42))], 0),
            *(Part(f'rail_{k}', 'post', pole(165 + 6 * k, 1.27, .056), (-1.3, -.10, -.10), (1.3, .10, .10), .007, 110, rails[k], 0) for k in range(2)), *(Part(f'stone_{k}', 'stone', rock(181 + k, (.25, .23, .17), 16), (-.33, -.33, -.25), (.33, .33, .25), .009, 130, [(turn(z=70 * i + 40 * k), (s * SIDE, y, .055)) for i, (s, y) in enumerate(q)], 2, unseen=lambda c, n, q: (n[:, 2] < -.5) & (c[:, 2] < -.06)) for k, q in enumerate((((-1, FRONT), (1, .02), (-1, BACK)), ((1, FRONT), (-1, .02), (1, BACK))))),
            Part('band', 'iron', around(.124, .034, 175), (-.16, -.16, -.05), (.16, .16, .05), .0045, 220, [(UP, (s * SIDE, y, 2.62)) for s in (-1, 1) for y in rows], room=1.1, far=.012), Part('shoe', 'iron', shoe, (-.14, -.03, -.16), (.14, .03, .11), .003, 200, [(turn(y=4), (0, FRONT - .112, PLATE - .005))], room=1.6, far=.008)]


def bedding(level, mesh): from beds import bed; return [bed('stall_bed', level)]          # noqa: E702


# the game's axes: y up, the front looks to +z
STALL_BOXES = [((s * SIDE, 1.7, -y), (.25, 3.4, .25)) for s in (-1, 1) for y in (FRONT, .02, BACK)] + [((s * SIDE, .80, -.02), (.14, 1.60, 4.70)) for s in (-1, 1)] + [((0, .92, -BACK - .08), (3.70, 1.84, .14))] + [((s * x, y, -.0), (.85, .46, 5.95)) for s in (-1, 1) for x, y in ((.42, 4.80), (1.26, 4.20), (2.10, 3.60))] + [((0, .03, 0), (3.0, .06, 4.2))]


ROOST_BOXES = [((0, .04, .2), (15.0, .08, 13.4))] + [((x * 1.03, h / 2 - .1, z), (1.6, h + .1, 1.3)) for x, z, h in roost.TALL] + [((roost.SKULL[0], .25, roost.SKULL[1]), (.8, .5, 1.1)), ((-7.9, .5, 5.7), (.9, 1.0, 2.4))]


# --------------------------------------------------------------------------------------------------------------------- the pieces: what each is made of, how large its picture is, what stops a player
PIECES = {'water_trough': dict(parts=water_trough, size=1024, boxes=[((0, .375, 0), (2.24, .75, .92))]),
          'feed_trough': dict(parts=feed_trough, size=1024, variants={'feed_trough': (('grain',), None), 'feed_trough_full': ((), hay)}, boxes=[((0, .375, 0), (2.20, .75, .96))]),
          'stall': dict(parts=stall, size=2048, more=bedding, boxes=STALL_BOXES, levels=(1., .45, .25, .33), leaves={0: ('far_roof',), 1: ('far_roof',), 2: ('far_roof', 'shoe'), 3: ('shake_', 'sheet', 'rafter', 'band', 'shoe', 'brace', 'stone', 'across')}),
          'dragon_roost': dict(parts=lambda: roost.roost(Part), size=2048, more=roost.ground, glows=True, boxes=ROOST_BOXES, levels=(1., .45, .32, .40), leaves={2: ('small', 'log', 'vertebra', 'leg'), 3: ('small', 'log', 'vertebra', 'leg', 'lump', 'rib', 'low_2')})}
