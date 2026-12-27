# SPDX-License-Identifier: MIT
"""The net of the Dragon Trap throws up dust, clods, fibres and sparks: where and when, and what they look like. Writes shaders/net_places.hlsli and blocks/dragon-net.vfx.json.
net.py <work> <trap>     <work>: the folder with the net in motion as art/trap/fall.py worked it out (clip-falls.npz, clip-alone.npz, ...), <trap>: the art/trap it came from
Metres from her root, x to her left, y up, z ahead; seconds of the clip. The bars' places and seconds are the trap's own list, the rest is taken from the net's points."""
import os
import sys
import numpy as np

WORK, TRAP = sys.argv[1:3]; sys.path.insert(0, TRAP)
import fall                                                 # noqa: E402

A = np.array; BEFORE = A([0, 0, 9.9])                       # in fall.py the posts are the origin, here she is
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..')
hang = np.load(WORK + '/hang.npz'); NET = fall.Net(hang['down'], hang['across'])


def clip(name):
    c = np.load(f'{WORK}/clip-{name}.npz'); X, t = c['net'].astype(float) - BEFORE, c['t']; return X, np.gradient(X, t, axis=0), t, c['cell'], c['own']


def spread(P, many, start=0):
    """So many of the places, as far from each other as they can be."""
    got = [start]; far = np.linalg.norm(P - P[start], axis=1)
    while len(got) < many: k = int(far.argmax()); got.append(k); far = np.minimum(far, np.linalg.norm(P - P[k], axis=1))
    return got


def when(t, *at): return [int(np.searchsorted(t, x)) for x in at]


ROWS, GROUPS = [], {}
def group(name, rows):
    """rows: (place, second, way in m/s, how strong)"""
    GROUPS[name] = (len(ROWS), len(rows)); ROWS.extend(rows)


LEFT = [(7.5, -.9), (7.8, -3.5), (7.9, -5.9), (7.9, -8.0)]; RIGHT = [(-7.6, -2.5), (-7.8, -4.5), (-7.9, -6.3), (-7.9, -8.1)]; BEHIND = [(4.9, -8.9), (-4.9, -8.9)]
bar = lambda p, s, way=(0, 0, 0), hard=1.: (A([p[0], 0, p[1]]), s, A(way, float), hard)
nothing = (A([0, 0, 0]), 0., A([0, 0, 0]), 0.)
out = lambda p, up: (np.sign(p[0]) * 3.0, up, 0)                                  # what a bar takes along as it is torn out goes the way the net goes

# ---- it falls: the bars dig in, then the hems slap down between them; and where it strikes her
X, V, t, _, _ = clip('falls')
group('Digs', [bar(p, s) for p, s in zip(LEFT, (1.02, 1.02, 1.04, 1.07))] + [bar(p, s) for p, s in zip(RIGHT, (1.02, 1.03, 1.05, 1.07))] + [bar(p, 1.12) for p in BEHIND])
Xa, Va, ta, _, _ = clip('alone')
def lands(X, V, t, i, after=.7, low=.25):
    k = np.flatnonzero((X[:, i, 1] < low) & (t > after)); k = int(k[0]) if len(k) else len(t) - 1; return X[k, i], float(t[k]), float(-V[max(k - 2, 0), i, 1])
group('DigsAlone', [(lambda p, s, v: bar((p[0], p[2]), s, hard=.6))(*lands(Xa, Va, ta, NET.tails[g])) for g in NET.pins])
hems = [((7.7, -2.2), 1.), ((7.9, -4.7), 1.), ((7.9, -7), 1.), ((6.5, -8.6), 1.), ((-7.7, -3.5), 1.), ((-7.9, -5.4), 1.), ((-7.9, -7.2), 1.), ((-6.5, -8.6), 1.), ((3, -8.9), .9), ((.9, -8.8), .8), ((-1.1, -8.8), .8), ((-3, -8.9), .9), ((5.6, .9), .8), ((-5.4, -.6), .8)]
group('Hems', [bar(p, 1.37 + .02 * (k % 3 - 1), hard=h) for k, (p, h) in enumerate(hems)])
edge = np.unique(np.r_[NET.down[0], NET.down[-1], NET.across[0], NET.across[-1]]); L = [q for q in (lands(Xa, Va, ta, i) for i in edge) if q[1] < 1.8]; k = spread(A([p for p, _, _ in L]), len(hems))
group('HemsAlone', [bar((L[i][0][0], L[i][0][2]), L[i][1]) for i in k])
first = np.gradient(V[..., 1], t, axis=0); at, sec = [], []
for i in range(X.shape[1]):
    q = np.flatnonzero((first[:, i] > 60) & (t > .82) & (t < 1.1))
    if len(q) and 1.4 < X[q[0], i, 1] < 3.9 and abs(X[q[0], i, 0]) < 6.6 and -8.6 < X[q[0], i, 2] < .6: at.append(X[q[0], i]); sec.append(t[q[0]])
at, sec = A(at), A(sec); k = spread(at, 16)
group('OnHer', [(at[i], float(sec[i]), A([np.sign(at[i][0]) * 1.5, -1., 0]), 1.) for i in k])
inside = np.setdiff1d(np.unique(NET.down[3:-3, 12:-12]), edge); L = [q for q in (lands(Xa, Va, ta, i) for i in inside) if q[1] < 1.8]; k = spread(A([p for p, _, _ in L]), 16)
group('InTheMiddle', [bar((L[i][0][0], L[i][0][2]), L[i][1], hard=.8) for i in k])
group('Feet', [bar((6.4, -9.9), 0), bar((-6.4, -9.9), 0)])
group('Wheels', [(A([s * 5.63, 8.97, -9.9]), 0., A([0, 1.5, 7.]), 1.) for s in (1, -1)])
group('Core', [(A([0, 0, 0]), 0., A([0, 0, 0]), 1.)])
# ---- and it pulls her down: her breast and belly strike at 1.33 to 1.40. Her outline on the ground then: 4.3 m to each side at her hands, 5.4 where her wings lie. Under the folded wings nothing is seen, so it begins at their edge.
def round_her(many, half, long, middle, fast, second, ahead=.6, turn=.5):
    """All round her, evenly: an oval so many metres to each side and ahead, and the way out of it. Before her head there is less, and it goes slower; behind her it starts farther out, so it goes a little slower too."""
    rows = []
    for a in (np.arange(many) + turn) * 2 * np.pi / many:
        way = A([np.sin(a) / half, 0, np.cos(a) / long]); way /= np.linalg.norm(way); nose = max(0, np.cos(a)) ** 6
        rows.append(bar((half * np.sin(a), middle + long * np.cos(a)), second(a), way * fast * (1 - (1 - ahead) * nose) * (1 - .2 * max(0, -np.cos(a))), 1 - .4 * nose))
    return rows
FLANK = [(4.4, 2.6), (4.5, 1.1), (4.6, -.4), (4.8, -1.9), (5.0, -3.4), (5.3, -4.9), (5.5, -6.4)]
group('Flanks', [bar((s * x, z), 1.34 + .012 * k, (s * 3.5, 0, .4 * z * (k < 2)), 1 - .05 * k) for k, (x, z) in enumerate(FLANK) for s in (1, -1)])
group('Under', round_her(18, 4.4, 5.2, -1.6, 15.5, lambda a: 1.34 + .03 * (1 - np.cos(a)) / 2))
group('Hangs', round_her(10, 5.2, 6., -1.6, 7, lambda a: 1.42))

# ---- her left side gives: four bars, the rent from the front to the back, the strip beside her
X, V, t, _, _ = clip('gives')
group('Gives', [bar(p, s, out(p, 3.5)) for p, s in zip(LEFT, (.06, .11, .16, .21))])
S = np.flatnonzero(NET.strip); E = A([i for i in S if NET.col[i] < fall.strip(NET.row[i]) + .6]); E = E[np.argsort(-X[0, E, 2])]; E = E[np.linspace(0, len(E) - 1, 20).round().astype(int)]; rows = []
for i in E:
    p = X[0, i]; s = float(np.clip(.06 + .30 * (0 - p[2]) / 8.5, .06, .36)); v = V[when(t, .15)[0], i]; v = v * min(1, 8 / max(np.linalg.norm(v), .1)); rows.append((p, s, v * [.6, .8, .6] + [1.5, 1, -2], 1.))
group('Rent', rows)
group('RentAtOnce', [(p, 0., A([1., .5, 0]), .8) for p, _, _, _ in rows[::2]])          # her look changes at second 0: something has to be there at once
L = [lands(X, V, t, i, after=.8) for i in S[::3]]; k = spread(A([p for p, _, _ in L]), 8); group('StripLands', [bar((L[i][0][0], L[i][0][2]), L[i][1], (.8, .6, 0)) for i in k])

# ---- she tears loose: over one wing, over the other, then all of it; and the rags come down
g = np.random.default_rng(3)
group('Rips', [(A([side * g.uniform(3, 5), 3 + g.uniform(-.3, .5), -3 * (n + .5) / 8]), s, A([side * 2.5, 4.5, g.uniform(-3, 1)]), 1.) for side, s in ((1, 2.36), (-1, 2.74)) for n in range(8)])
BEATEN = 2.91                                               # second 0 of dazed_in is this second here
six = [bar(p, s, out(p, 5)) for p, s in zip(RIGHT, (2.95, 2.95, 2.96, 3.0))] + [bar(p, 3.0, out(p, 5)) for p in BEHIND]; four = [bar(p, 2.95 + .01 * k, out(p, 5)) for k, p in enumerate(LEFT)]
group('Out', six + [nothing] * 4); group('OutHalf', six + [nothing] * 4); group('OutWhole', six + four)
# what her wings throw out of the way: the left one opens as it bursts, the right one .15 later; and at 3.9 both beat down, far out
group('Opens', round_her(20, 3.6, 4.6, -1.2, 15.5, lambda a: 2.96 + (.13 if np.sin(a) < 0 else 0), .7))
# the ropes along her back, on both sides of it, from her neck to her tail, as she stands at 2.95: ahead of her root, over the ground, to the side
BACK = [(1.3, 4.6, .6), (.6, 4.9, 1.), (-.1, 4.7, 1.6), (-.8, 4.5, 1.9), (-1.5, 4.5, 1.8), (-2.3, 4.1, 1.1), (-3.1, 3.4, .8)]
group('Back', [(A([s * x, y, z]), 2.95 + .008 * (k % 3), A([s * 9.5, 2 - .5 * (k % 2), min(2.2 * (z + .9), 1)]), 1.) for k, (z, y, x) in enumerate(BACK) for s in (1, -1)])
group('Beat', round_her(16, 9, 6, -3, 12, lambda a: 3.88 + (.09 if np.sin(a) < 0 else 0), .5))
group('HangsLoose', round_her(12, 5.6, 6., -1.6, 8, lambda a: 3.08))
def limited(v, most): return v * min(1, most / max(np.linalg.norm(v), .1))
def bursts(name, at, late, up, whole=True):
    """All round her back as it bursts: where the net is then, and the way it goes, thrown apart a little."""
    X, V, t, cell, own = clip(name); j = when(t, at)[0]; free = np.flatnonzero((whole | (cell < 7)) & (X[j, :, 1] > .8) & (np.linalg.norm(X[j, :, [0, 2]].T - [0, -4.5], axis=1) < 6.5)); k = free[spread(X[j, free], 24)]
    return [(X[j, i], at + late + .015 * (n % 4), limited(V[j + 4, i] * .5 + limited(A([X[j, i, 0], up, X[j, i, 2] + 4.5]), 6), 11), 1.) for n, i in enumerate(k)]
group('Bursts', bursts('bursts', 2.95, 0, 2.5, False)); group('BurstsHalf', bursts('beaten-half', .04, BEATEN, 0, False)); group('BurstsWhole', bursts('beaten', .04, BEATEN, 0))
def rags(name, late, whole):
    X, V, t, cell, own = clip(name); rows = []
    for q in range(8):
        m = np.flatnonzero(cell == q)
        if q == 7 and not whole: rows.append(nothing); continue
        start = min(float(own[m].min()), 50) + .3; low = (X[:, m, 1] < .2).mean(1); k = int(np.flatnonzero((low > .25) & (t > start))[0]); p = X[k, m][X[k, m, 1] < .6].mean(0); v = V[k, m].mean(0); rows.append(bar((p[0], p[2]), float(t[k]) + late, (v[0] * .25, .6, v[2] * .25), float(np.clip((len(m) / 700) ** .5, .7, 1.3))))
    return rows
group('Rags', rags('bursts', 0, False)); group('RagsHalf', rags('beaten-half', BEATEN, False)); group('RagsWhole', rags('beaten', BEATEN, True))


# ---- into the shader. The game's x runs the other way: her left is below 0 there.
def packed(p, s, v, hard):
    q = lambda x, low, step, top: int(np.clip(round((x - low) / step), 0, top)); far = np.hypot(v[0], v[2]); a = np.arctan2(-v[0], v[2]) / (2 * np.pi) % 1
    return q(-p[0], -20, 1 / 51, 2047) | q(p[2], -24, 1 / 51, 2047) << 11 | q(p[1], 0, .01, 1023) << 22, q(s, 0, .002, 4095) | int(round(a * 64)) % 64 << 12 | q(far, 0, .5, 31) << 18 | q(v[1], -4, .5, 31) << 23 | q(hard, 0, .1, 15) << 28


T = [packed(*r) for r in ROWS]; lines = [', '.join(f'uint2(0x{a:08x}u, 0x{b:08x}u)' for a, b in T[k:k + 6]) for k in range(0, len(T), 6)]
open(ROOT + '/shaders/net_places.hlsli', 'w').write('// Written by art/dragon/fx/net.py: where, when and which way the net of the trap throws something up. One entry: x 11 bits, z 11, y 10 | second 12, heading 6, speed along the ground 5, upwards 5, how strong 4.\n'
    + ''.join(f'//   {n:12} {a:3} {m:3}\n' for n, (a, m) in GROUPS.items()) + f'static const uint Last = {len(T) - 1}u;\nstatic const uint2 Places[{len(T)}] = {{\n    ' + ',\n    '.join(lines) + '\n};\n')
for n, (a, m) in GROUPS.items(): r = [x for x in ROWS[a:a + m] if x[3] > 0]; print(f'{n:12} {a:3} {m:3}', 'seconds', round(min(x[1] for x in r), 2), 'to', round(max(x[1] for x in r), 2), 'x', *(round(f(x[0][0] for x in r), 1) for f in (min, max)), 'z', *(round(f(x[0][2] for x in r), 1) for f in (min, max)), 'y', *(round(f(x[0][1] for x in r), 1) for f in (min, max)))


# ---- what is seen. The numbers of the shader: shaders/net.hlsl
AT = {n: a + m / 100 for n, (a, m) in GROUPS.items()}
DARK, LOW = '["#5e4d3b", "#6f5c47", "#4e4032"]', '["#b09d82", "#a5927a", "#bdab90", "#94826a"]'
EARTH, NET_DUST = '["#94826a", "#a5927a", "#7f6e59"]', '["#a89b80", "#94866c", "#b5a88e"]'
FIBRE = dict(pic='streak', color='["#9a8357", "#b39c6c", "#7a6440"]')


def shader(*eight): return '"shader": { "file": "shaders/build/net.spv", "constants": [%s] }' % ', '.join('%g' % x for x in eight)
def pieces(n, last, life, size, rest): return f'{{ "burst": {n}, "maxCount": {n}, "duration": {last}, "lifetime": [{life[0]}, {life[1]}], "speed": 0, "size": {size}, {rest} }}'
def keys(*pairs): return '{ "keys": [%s] }' % ', '.join(f'[{a}, {b}]' for a, b in pairs)


def dust(n, places, last, life, size, alpha, strewn, share=0, own=1.2, up=.8, over=.05, color=EARTH, fade=.5, only=0):
    return pieces(n, last, life, keys((0, size[0]), (.25, size[1]), (1, size[2])), f'"alpha": {keys((0, 0), (.07, alpha), (.4, round(alpha * .62, 2)), (1, 0))},\n          "color": {color}, "lit": true, "roll": [0, 360], "spin": [-24, 24], "depthFade": {fade}, "texture": "vfx/puff.png", "flipbook": {{ "columns": 4, "rows": 4 }}, "sampler": "clamp", {shader(257 + only, places, 0, strewn, share, own, up, over)}')
def rolls(n, places, last, life, size, high, alpha, strewn, share, own, rises, over=.05, color=LOW, only=0):
    """Low and broad, along the ground: 'high' is its height for its width."""
    return pieces(n, last, life, keys((0, size[0]), (.22, size[1]), (1, size[2])), f'"alpha": {keys((0, 0), (.03, alpha), (.4, round(alpha * .6, 2)), (1, 0))},\n          "color": {color}, "lit": true, "roll": [-12, 12], "depthFade": 0.5, "texture": "vfx/puff.png", "flipbook": {{ "columns": 4, "rows": 4 }}, "sampler": "clamp", {shader(262 + only, places, high, strewn, share, own, rises, over)}')
def hangs(n, places, last, life, size, high, alpha, strewn, share, own, rises, over=.5, only=0):
    """The haze that stays: pale, slow, there late and gone late."""
    return pieces(n, last, life, keys((0, size[0]), (.3, size[1]), (1, size[2])), f'"alpha": {keys((0, 0), (.18, alpha), (.6, round(alpha * .7, 2)), (1, 0))},\n          "color": {LOW}, "lit": true, "roll": [-10, 10], "depthFade": 0.9, "texture": "vfx/puff.png", "flipbook": {{ "columns": 4, "rows": 4 }}, "sampler": "clamp", {shader(262 + only, places, high, strewn, share, own, rises, over)}')
LOOSE, BEATEN_ONLY = 128, 192                               # for number0 = 0 alone (on her; as she tears loose), and for all others
def clods(n, places, last, size, strewn, share, own, up, over=.06, only=0):
    return pieces(n, last, (1.5, 2.4), keys((0, size), (.85, size), (1, 0)), f'\n          "color": ["#3a2a1e", "#4b3828", "#5a4632"], "lit": true, "roll": [0, 360], "spin": [-420, 420], "texture": "vfx/clod.png", "flipbook": {{ "columns": 4, "rows": 4, "fps": 0.01 }}, "sampler": "clamp", {shader(2 + only, places, 0, strewn, share, own, up, over)}')
def rope(n, places, last, size, broad, strewn, share, own, up, over=.05, life=(1.8, 3), pic='line', color='["#7a6440", "#665335", "#8d764e"]', only=0):
    return pieces(n, last, life, size, f'"alpha": {keys((0, 1), (.85, 1), (1, 0))},\n          "color": {color}, "lit": true, "texture": "vfx/{pic}.png", "sampler": "clamp", {shader(3 + only, places, broad, strewn, share, own, up, over)}')
def sparks(n, places, last, life, size, strewn, share, own, up, over, stretch, strong, color, what=4):
    return pieces(n, last, life, keys((0, size), (.6, size), (1, 0)), f'\n          "color": {color}, "intensity": {strong}, "emissive": 1, "blend": "additive", "align": "velocity", "stretch": {stretch}, "texture": "vfx/ember.png", "sampler": "clamp", {shader(what, places, 0, strewn, share, own, up, over)}')
def shards(n, places, life, size, broad, strewn, own, up):
    return pieces(n, 0.05, life, keys((0, size), (.8, size), (1, 0)), f'\n          "color": {{ "keys": [[0, "#ffe2b0"], [0.35, "#ff9a3c"], [1, "#7a2208"]] }}, "intensity": 2.2, "emissive": 1, "texture": "vfx/streak.png", "sampler": "clamp", {shader(67, places, broad, strewn, 0, own, up, 0)}')
def light(n, places, life): return pieces(n, 0.01, life, keys((0, 1.6), (.3, 3.2), (1, 2.2)), f'"alpha": {keys((0, .9), (.4, .5), (1, 0))},\n          "color": "#ffb060", "intensity": 2.6, "emissive": 1, "blend": "additive", "texture": "vfx/legend-l4/glow.png", "sampler": "clamp", {shader(261, places, 0, 0, 0, 0, 0, 0)}')


LOOKS = [
    ('An arrow breaks a core: at that core.', 'net-core', '"light": { "color": "#ffa050", "brightness": 10, "radius": 12, "lifetime": 0.25, "fadeIn": 0.02, "fadeOut": 0.22, "fog": 0.3 },\n      ', [
        light(1, AT['Core'], (.3, .3)), sparks(32, AT['Core'], .1, (.35, .8), .1, .15, 0, 9, 6, .03, .035, 3, '["#ffd28a", "#ff9a3c", "#ffe8bc"]', 68), shards(22, AT['Core'], (.7, 1.4), .42, .3, .25, 6.5, 5.5),
        dust(6, AT['Core'], .1, (.6, 1.1), (.7, 1.6, 2.4), .5, .3, 0, 1.6, 1.2, .05, '["#4a4038", "#5d5147"]', .3)]),
    ('The net falls. number0: 0 on her, 1 without her.', 'net-falls', '', [
        dust(30, -AT['Digs'], 1.3, (1.1, 1.8), (.6, 1.7, 2.7), .72, .35, 0, 1.6, 1.1), clods(50, -AT['Digs'], 1.3, .28, .2, 0, 2.6, 4.6),
        dust(28, -AT['Hems'], 1.5, (1.0, 1.8), (.6, 1.8, 3), .5, 1.1, 0, 1.9, .4), dust(32, -AT['OnHer'], 1.5, (.45, .95), (.8, 1.8, 2.4), .4, 1.2, 1, 1.4, 0, .05, NET_DUST, .3),
        rope(32, -AT['OnHer'], 1.5, .24, .16, 1.0, 1, 1.8, 3, **FIBRE), sparks(40, AT['Wheels'], .7, (.25, .55), .06, .12, 1, 1.4, .5, .6, .03, 2.6, '["#ffd28a", "#fff0cc", "#ffa04c"]'),
        dust(6, AT['Feet'], .2, (.8, 1.4), (.4, 1.1, 1.7), .5, .5, 0, 1, .6, .1),
        # she is down
        rolls(72, AT['Under'], 1.5, (1.4, 2.4), (2.6, 5, 7.6), .42, .95, .8, 1, 1.5, .5, .08, only=LOOSE), clods(64, AT['Flanks'], 1.5, .46, .7, 1, 2.6, 9.5, .05, only=LOOSE),
        dust(42, AT['Flanks'], 1.5, (.9, 1.6), (.8, 2.4, 3.4), .85, .6, .9, 1, 5.5, .05, DARK, only=LOOSE), hangs(28, AT['Hangs'], 2, (3.4, 4.4), (4.5, 8, 11), .3, .55, 1.8, .5, .8, .6, only=LOOSE)]),
    ('Her left side of it gives (rope_gives_left).', 'net-gives', '', [
        dust(16, AT['Gives'], .4, (1.1, 1.9), (.6, 1.9, 2.9), .68, .35, .5, 1.4, 1.4), clods(36, AT['Gives'], .4, .32, .25, .9, 2.2, 5.5),
        dust(20, AT['RentAtOnce'], .1, (.5, .9), (1.1, 2, 2.8), .5, .5, 1, .9, .5, .02, NET_DUST, .3), dust(36, AT['Rent'], .5, (.7, 1.3), (.6, 1.7, 2.6), .46, .4, .6, .9, .5, .05, NET_DUST, .3),
        rope(70, AT['Rent'], .5, .34, .16, .35, 1, 1.8, 1.6, **FIBRE), rope(36, AT['Rent'], .5, .8, .17, .3, .9, 1.4, 1.2), dust(24, AT['StripLands'], 2.1, (1.0, 1.7), (.6, 1.6, 2.6), .5, .7, .8, 1.5, .5)]),
    ('She tears loose (tear_loose), or it goes as she is beaten (dazed_in, number1 = 2.91). number0: 0 loose, 1 beaten under the half net, 2 under the whole.', 'net-tears', '', [
        rope(28, AT['Rips'], 2.9, .32, .16, .4, 1, 2, 2, life=(1, 1.6), **FIBRE), rope(28, AT['Rips'], 2.9, .8, .17, .3, 1, 1.6, 1.4), dust(28, AT['Rips'], 2.9, (.4, .9), (.6, 1.6, 2.6), .42, .4, .7, .7, .5, .05, NET_DUST, .3),
        dust(40, -AT['Out'], 3.2, (1.1, 1.9), (.6, 1.9, 2.9), .68, .35, .5, 1.4, 1.4), clods(50, -AT['Out'], 3.2, .32, .25, .9, 2.2, 5.5), clods(20, -AT['Out'], 3.2, .32, .25, .9, 2.2, 5.5, only=BEATEN_ONLY),
        rope(48, -AT['Bursts'], 3.2, .34, .16, .5, 1, 3, 2.4, life=(1.4, 2.4), **FIBRE), rope(48, -AT['Bursts'], 3.2, .34, .16, .5, 1, 3, 2.4, only=BEATEN_ONLY, **FIBRE), rope(40, -AT['Bursts'], 3.2, .85, .17, .4, 1, 2.4, 2), dust(48, -AT['Bursts'], 3.2, (.9, 1.8), (1.4, 3.4, 5), .48, .8, .7, 1.6, .6, .05, NET_DUST, .7, only=BEATEN_ONLY),
        dust(48, AT['Bursts'], 3.2, (.7, 1.4), (2.2, 4.6, 6), .75, .8, 1.3, 2, .2, .03, NET_DUST, .7, only=LOOSE),
        rope(46, AT['Back'], 3.2, .5, .15, .5, 1.9, 4, 3.4, life=(1.2, 2), only=LOOSE, **FIBRE), rope(28, AT['Back'], 3.2, 1.0, .16, .4, 1.6, 3, 3, life=(1.4, 2.4), only=LOOSE),
        dust(28, AT['Back'], 3.2, (.45, .9), (1.6, 3.2, 4.2), .75, .4, .9, 1.4, -.6, .03, NET_DUST, .4, only=LOOSE),
        rolls(72, AT['Opens'], 3.2, (1.2, 2.1), (2.8, 5.6, 8.4), .42, .97, .9, 1.15, 2, .6, .05, only=LOOSE), clods(34, AT['Opens'], 3.2, .42, .8, .6, 3, 8, .05, only=LOOSE),
        rolls(32, AT['Beat'], 4.1, (1.0, 1.7), (2.2, 4.6, 7), .36, .7, 1.4, 1, 1.6, .4, .08, only=LOOSE), hangs(30, AT['HangsLoose'], 3.8, (3.4, 4.6), (5, 9, 12), .32, .6, 2, .5, 1, .6, only=LOOSE),
        dust(32, -AT['Rags'], 4.7, (1.0, 1.7), (.6, 1.6, 2.6), .5, .8, .6, 1.4, .5)])]
SAYS = ('What the net of the Dragon Trap throws up as it moves: dust, clods, rope and sparks. One look for each of its clips, stood at her root on the ground and turned as she is, begun with the clip. '
        'Written by art/dragon/fx/net.py; shader: shaders/net.hlsl; when each plays, and its numbers: out/dragon/fight2/LOOKS.md, The net. No picture of its own.')
open(ROOT + '/blocks/dragon-net.vfx.json', 'w').write('{\n  "format": 1,\n  "comment": "' + SAYS + '",\n  "vfx": {\n' + ',\n'.join(
    f'    // {note}\n    "{name}": {{ "cullDistance": [240, 300], {more}"particles": [\n        ' + ',\n        '.join(parts) + ' ] }' for note, name, more, parts in LOOKS) + '\n  }\n}\n')
