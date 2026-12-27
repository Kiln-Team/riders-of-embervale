# SPDX-License-Identifier: MIT
"""The chain between a harpoon thrower and a dragon, and the bolt at its end: 166 forged links with a bar across, 50 m.

  chain.py paint            models/textures/harpoon/chain_*.png
  chain.py model            models/harpoon/chain.glb and three coarser levels
  chain.py clips            models/harpoon/chain-clips.glb
  chain.py wire             creature, body, graph, material, the cook's steps and lines

How it gets from one end to the other (src/Dragon/Show/ChainLooks.cs says the numbers, on each screen, for each picture): the creature stands still where the thrower's axes cross. `turn` and `tilt` point at the far
end; all links lie flat under `tilt`, z along the chain, and one number, `chainLong`, blends between chains of every length, half a metre apart. A link's place goes up with that length evenly, so between two of them it is
exact. Further in than the breech a link is as small as nothing. `chainSlack` blends each of them with one that hangs through. What runs along it as time goes by (the jerk, the humming) lies over that as a layer of its own.
`pair_NN` is where the line has two links; `own_NNN` under it is a link itself, still but for the moment in which it bursts (one skeleton holds 255 joints, so two share a place). `heat.glb` is the same chain once more, a hair thicker: what glows. Its own joints are as small as
nothing until the heat has come so far (`chainHeat`), so it runs along the chain link by link; how hot it is then is the creature's colour."""
import sys
from forge import *
import spear

SIZE = (2048, 1024); PAIRS = 83; LINKS = 2 * PAIRS; OWN = 4 + PAIRS; BOLTS = OWN + LINKS          # joints: root, turn, tilt, bolt, the place of every two links, every link itself, the bolt itself
# ---- one link: metres. Outside .43 long, .25 wide, the iron .062 thick; from one to the next PITCH
THICK = .031; ROUND = .094; STRAIGHT = .088; PITCH = 2 * (STRAIGHT + ROUND - THICK); AROUND = 4 * STRAIGHT + TAU * ROUND
# ---- the bolt: its tail (the eye) at the origin, its point at +z
BOLT = 1.85; BIG = 1.35; EYE = (.040, .070, .027); FIRST = EYE[0] - EYE[1] + EYE[2] + THICK - (STRAIGHT + ROUND)          # where the first link's middle is, from the tail
# ---- the line: how high it runs over the axes, where it leaves the front roller, and between where it is as small as nothing and whole
HIGH, LEAVES, BREECH, STEP = .10, 1.25, -.72, .5; LONG = [round(-.5 + STEP * k, 3) for k in range(102)]; SLACK = (0., .10, .25)
ROLL = np.radians(90 * (np.arange(LINKS) % 2 + 1.) + np.random.default_rng(5).uniform(-6, 6, LINKS)); AT = PITCH / 2 * np.where(np.arange(LINKS) % 2, -1., 1.)          # how a link is turned about the chain, and where it lies in its pair


# ------------------------------------------------------------------------------------------------------------------ the pieces
def loop(s):
    """Along the middle of a link's iron, metres from the middle of its right side: place (x, z) and the way."""
    s = A(s, float) % AROUND; b = np.pi * ROUND; k = [STRAIGHT, STRAIGHT + b, 3 * STRAIGHT + b, 3 * STRAIGHT + 2 * b]
    a1, a2 = (s - k[0]) / ROUND, (s - k[2]) / ROUND; x = np.select([s < k[0], s < k[1], s < k[2], s < k[3]], [ROUND + 0 * s, ROUND * np.cos(a1), -ROUND + 0 * s, -ROUND * np.cos(a2)], ROUND); z = np.select([s < k[0], s < k[1], s < k[2], s < k[3]], [s, STRAIGHT + ROUND * np.sin(a1), STRAIGHT - (s - k[1]), -STRAIGHT - ROUND * np.sin(a2)], s - AROUND)
    o = np.select([s < k[0], s < k[1], s < k[2], s < k[3]], [0 * s, a1, np.pi + 0 * s, np.pi + a2], 0 * s); return x, z, np.cos(o), np.sin(o)          # the last two: outwards


def link(seed):
    g = np.random.default_rng(seed); a = g.uniform(0, TAU, 6); up = g.uniform(.8, 1.2)
    def f(U, V):
        s = V * AROUND; x, z, ox, oz = loop(s); t = U * TAU; c, d = np.cos(t), np.sin(t); r = THICK * (np.abs(c) ** 2.7 + np.abs(d) ** 2.7) ** (-1 / 2.7) * .965          # forged: flat sides, soft corners
        end = np.abs(z) - STRAIGHT; r = r * (1 + .05 * sm(end, 0, ROUND)); weld = groove(((s + AROUND / 2) % AROUND - AROUND / 2) - .012 * np.sin(a[0]), .013); r = r * (1 + .16 * weld * up)
        inner = sm(-c, .2, 1) * sm(end, ROUND * .55, ROUND); r = r * (1 - .16 * inner)          # where it hangs in the next one it has worn itself a seat
        r = r * (1 + .012 * np.sin(3 * s / AROUND * TAU + a[1]) * np.cos(t + a[2]) + .010 * np.sin(7 * s / AROUND * TAU + a[3]) + .010 * np.cos(2 * t + a[4] + 2 * s / AROUND * TAU)); return np.stack([x + ox * r * c, d * r, z + oz * r * c], -1)
    return f


def stud(U, V):
    """The bar across, that keeps a link from being drawn long: bronze, waisted, a swelling in the middle."""
    x = (V * 2 - 1) * (ROUND - THICK * .72); k = np.abs(V * 2 - 1); r = .0150 + .0085 * sm(k, .60, 1) + .0062 * groove(V * 2 - 1, .24); t = U * TAU; return np.stack([x, r * np.cos(t), -r * np.sin(t) * 1.15], -1)


def eye(U, V):
    z0, R, r = EYE; a, t = V * TAU, U * TAU; q = r * (1 + .10 * sm(np.cos(a), .2, 1)); return np.stack([np.sin(a) * (R + q * np.cos(t)), q * np.sin(t), z0 + np.cos(a) * (R + q * np.cos(t))], -1)


CAP = line((.080, .020), (.092, .044), (.100, .0475), (.150, .0475), (.158, .044), (.164, .0405), (.250, .0385), *[(a, r) for a, r in ring(.258, .286, .0390, .0085)], (.292, .0385), (.360, .0368), (.372, .0300))
BANDS = (.52, .78); TO_Z = A([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float)


def pieces():
    out = []; b = np.pi * ROUND / AROUND; st = STRAIGHT / AROUND; bend = lambda a, n: a + b * np.linspace(0, 1, n + 1)
    v = [L(0, bend(st, 10), .5, bend(.5 + st, 10), 1), L(0, bend(st, 6), .5, bend(.5 + st, 6), 1), L(bend(st, 3), bend(.5 + st, 3), 1 + st), L(bend(st, 2), bend(.5 + st, 2), 1 + st)]; u = [n_(8), n_(6), n_(4), n_(3)]
    for k in range(4): out.append(piece(f'link_{k}', 'link', link(40 + k), (6 + 254 * k, 6, 242, 900), u, v, at=[(OWN + i, I3, (0, 0, 0)) for i in range(LINKS) if (i * 7 + i // 5) % 4 == k], bend=80, loops=True))
    out.append(piece('stud', 'stud', stud, (6, 918, 242, 100), [n_(6), n_(5), n_(4), None], [L(0, .2, .5, .8, 1), L(0, .5, 1), n_(1), None], at=[(OWN + i, I3, (0, 0, 0)) for i in range(LINKS)], bend=70))
    out.append(piece('eye', 'eye', eye, (260, 918, 242, 100), [n_(10), n_(7), n_(5), n_(4)], [n_(20), n_(12), n_(8), n_(6)], at=[(BOLTS, I3, (0, 0, 0))], bend=80))
    # the head and what holds it are the spear's own, half as large again
    M = (BOLTS, TO_Z @ np.diag((BIG, BIG, BIG)), (0, 0, BOLT)); y1 = (BOLT - .34) / BIG
    for p in spear.pieces():
        if p['what'] in ('leather', 'rope', 'cord', 'shoe'): continue
        x, y, w, h = p['box']; q = dict(p, box=(1030 + x // 2, y // 2, w // 2, h // 2)); hookish = p['what'] == 'barb'; flat = p['what'] in ('blade', 'strap')
        if p['what'] == 'wood': long = y1 - .60; q['f'] = lambda U, V, long=long: spear.shaft(U, V * long / 1.42); q['v'] = [n_(12), n_(6), n_(3), n_(1)]
        inside = p['f'](A([[.5]]), A([[.45]]))[0, 0]; rim = (p['f'](A([[0.]]), A([[.45]]))[0, 0] + p['f'](A([[1.]]), A([[.45]]))[0, 0]) / 2 if hookish else None
        out.append(piece(p['name'], p['what'], q['f'], q['box'], q['u'], q['v'], at=[M], out=(lambda m, d=inside - rim: np.broadcast_to(d, m.shape)) if hookish else (lambda m: m * (1, 0, 1)) if flat else None, closed=p['what'] not in ('blade', 'barb', 'strap'), bend=38 if p['what'] not in ('wood', 'rivet') else 75, spear=p))
    out.append(piece('cap', 'cap', turned(CAP, .080, .372, 8, lambda y: sm(y, .096, .100) * (1 - sm(y, .150, .158))), (1290, 700, 252, 260), [n_(20), n_(12), n_(8), n_(5)], [(spear.knots(CAPS_, .080, .372, q)) for q in (0, .006, .02, .08)], at=[(BOLTS, A([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float), (0, 0, 0))]))
    for k, z in enumerate(BANDS): out.append(piece(f'band_{k}', 'band', turned(BAND, 0, .062), (1550, 700, 252, 80), [n_(18), n_(12), n_(7), None], [spear.knots(BAND_, 0, .062, q) for q in (0, .004, .02, .06)], at=[(BOLTS, A([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float), (0, 0, z))]))
    return out


CAPS_ = [.080, .092, .100, .150, .158, .164, .250, .258, .2586, .26584, .27816, .2854, .286, .292, .360, .372]; BAND_ = [0, .001, .006, .012, .018, .044, .050, .056, .061, .062]; BAND = line((0, .0318), (.001, .0352), (.006, .0372), (.012, .0352), (.018, .0345), (.044, .0345), (.050, .0352), (.056, .0372), (.061, .0352), (.062, .0318))


def paint(p, h, w, U, V, P, N):
    k = p['what']; one = np.ones((h, w))
    if 'spear' in p: return spear.paint(dict(p['spear'], box=p['box']), h, w, U, V, P)
    if k == 'link':
        s = V * AROUND; x, z, *_ = loop(s); t = U * TAU; end = np.abs(z) - STRAIGHT; seat = sm(-np.cos(t), .35, 1) * sm(end, ROUND * .5, ROUND * .95); corner = sm(np.abs(np.sin(2 * t)), .80, 1.); outer = sm(np.cos(t), .55, 1) * sm(end, ROUND * .4, ROUND); mid = N(.05, .05, 2); foot = np.clip(groove(np.abs(np.abs(((s + AROUND / 2) % AROUND) - AROUND / 2)) - .020, .005) + sm(-np.cos(t), .5, 1) * (1 - sm(end, -.02, .03)) * .55, 0, 1); weld = groove(((s + AROUND / 2) % AROUND) - AROUND / 2, .013)
        c, r, m, H = iron(N, np.clip(1.0 * seat + corner * (.20 + .34 * np.clip(mid, 0, 1)) + .40 * outer * corner + .16 * outer + .15 * weld, 0, 1), np.clip(.85 * foot + .55 * groove(end - ROUND * .30, .030) * sm(-np.cos(t), -.2, .6) + .30 * groove(np.abs(((s + AROUND / 2) % AROUND) - AROUND / 2) - .020, .006), 0, 1), 1.7); return c, r - .10 * seat, m, H * (1 - .8 * seat), 1 - .45 * foot
    if k in ('stud', 'band', 'eye', 'cap'):
        if k == 'eye': c, r, m, H = iron(N, np.clip(.9 * sm(-np.cos(U * TAU), .3, 1) * sm(-np.cos(V * TAU), .3, .9) + .30 * sm(np.abs(np.sin(2 * U * TAU)), .8, 1), 0, 1), 0 * U + .8 * sm(np.cos(V * TAU), .4, .9), 1.4); return c, r, m, H, 1 - .4 * sm(np.cos(V * TAU), .6, 1)
        if k == 'stud': e = np.abs(V * 2 - 1); c, r, m, z = bronze(N, .40 * groove(V * 2 - 1, .16) + .06, sm(e, .60, 1)); return c * .62, np.clip(r + .06, 0, 1), m, z, 1 - .55 * sm(e, .75, 1)
        y = P[..., 1]
        if k == 'band': foot = groove(y, .003) + groove(y - .062, .003) + .6 * groove(y - .014, .003) + .6 * groove(y - .048, .003); return (*bronze(N, .7 * groove(y - .006, .003) + .7 * groove(y - .056, .003), np.clip(foot, 0, 1)), 1 - .5 * np.clip(foot, 0, 1))
        foot = np.clip(groove(y - .160, .005) + groove(y - .257, .003) + groove(y - .287, .003), 0, 1); corner = (groove((U * 8) % 1, .05) + groove((U * 8) % 1 - 1, .05)) * (y < .155) * (y > .095); C, R, M, Z = iron(N, np.clip(.6 * corner + .6 * groove(y - .098, .004) + .5 * groove(y - .152, .004), 0, 1), np.clip(foot + .5 * sm(y, .33, .37), 0, 1), 1.4); c, r, m, z = bronze(N, .7 * groove(y - .272, .008), foot); b = ((y > .2575) & (y < .2865)).astype(float); return mix(C, c, b[..., None]), mix(R, r, b), mix(M, m, b), mix(Z, z, b), 1 - .5 * foot
    raise ValueError(k)


# ------------------------------------------------------------------------------------------------------------------ the line
def to(way):
    """The turn that brings z to `way` and doesn't spin."""
    w = unit(A(way, float)); x, y, z = np.moveaxis(w, -1, 0); k = 1 / (1 + z); o = np.zeros_like(x); return np.stack([np.stack([1 - x * x * k, -x * y * k, x], -1), np.stack([-x * y * k, 1 - y * y * k, y], -1), np.stack([-x, -y, z], -1)], -2) + o[..., None, None]


SPIN = np.stack([rz(a) for a in ROLL])
def laid(P, free=None):
    """The pairs of links along a line of places, that begins at the bolt's tail and goes back: (n, 3), close together. -> places, turns. free: so many metres of it are to be as long as the whole line: a wave takes no links out of the thrower, it draws them apart by a hair."""
    P = A(P, float); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; s = -FIRST + PITCH / 2 + 2 * PITCH * np.arange(PAIRS); k = d[-1] / free if free else 1.; pull = lambda q: np.where(q < (free or 0), q * k, q + d[-1] - (free or d[-1])); T = unit(P[-2] - P[-1]); at = lambda q: np.stack([np.interp(q, d, P[:, k]) for k in range(3)], -1) - np.maximum(q - d[-1], 0)[:, None] * T
    a, b = at(pull(np.maximum(s - PITCH, 0))), at(pull(s + PITCH)); return (a + b) / 2, to(a - b)


def hang(long, slack):
    """The line of a chain whose bolt's tail is so far ahead, from the tail back: straight up to the front roller, from there it hangs through by `slack` of what is free, the belly nearer to the thrower: what flies ahead pulls it straight."""
    free = max(long - LEAVES, 0); deep = slack * free * sm(long, 1.5, 4.5); z = np.r_[np.linspace(long, LEAVES, 260)[:-1], LEAVES] if free > .01 else A([long, long - .01]); u = (z - LEAVES) / max(free, 1e-6); y = HIGH - 3.75 * deep * u * (1 - u) * (1 + .6 * (1 - 2 * u)) * (free > .01); return np.stack([0 * z, y, z], -1)


def shown(z): return np.where(A(z) > BREECH, 1., 0.)
def frame(at, turns, long, size=None, bolt=None):
    """One picture of the bolt and all pairs: places, turns, sizes."""
    size = shown(at[:, 2] + PITCH) if size is None else size; return np.concatenate([[[0, HIGH, long] if bolt is None else bolt[0]], at]), np.concatenate([[I3 if bolt is None else bolt[1]], turns]), np.r_[1., size]


NAMES = ['bolt'] + [f'pair_{i:02d}' for i in range(PAIRS)]; OWNS = [f'own_{i:03d}' for i in range(LINKS)]; ITSELF = 'own_bolt'


def joints():
    out = [('root', None, (0, 0, 0), I3), ('turn', 'root', (0, 0, 0), I3), ('tilt', 'turn', (0, 0, 0), I3), ('bolt', 'tilt', (0, 0, -.9), I3)]
    for i in range(PAIRS): out.append((f'pair_{i:02d}', 'tilt', ((i % 9 - 4) * .30, (i // 45 - .5) * .32, (i // 9 % 5 - 2) * .80), I3))
    for i in range(LINKS): out.append((f'own_{i:03d}', f'pair_{i // 2:02d}', (0, 0, AT[i]), SPIN[i]))
    return [*out, (ITSELF, 'bolt', (0, 0, 0), I3)]


HOT = ((14, 1., .10), (44, .86, .22), (95, .72, .34), (LINKS, .60, .46))          # from her end back: up to which link, how hot its iron gets against the first ones, how much of it black scale still covers
def heated(i): return next(k for k, (n, *_) in enumerate(HOT) if i + (i * 37 % 11 - 5) * (1 if i > 6 else 0) < n or k == len(HOT) - 1)


def glowing(p, h, w, U, V, P, N):
    """How hot a link is where: the middle of the iron first, its corners and where it lies in the next one last, and on it the black scale that jumps off in plates."""
    k = int(p['name'].split('_')[1]) if p['what'] == 'link' else 1; _, most, black = HOT[k]; mid, big, fine = N(.018, .022, 2), N(.05, .07, 2), N(.0035, .0035, 2)
    if p['what'] == 'stud': return forge_heat(.42 + .16 * mid - .22 * sm(np.abs(V * 2 - 1), .55, .95))
    s = V * AROUND; _, z, *_ = loop(s); t = U * TAU; corner = sm(np.abs(np.sin(2 * t)), .62, 1.); end = np.abs(z) - STRAIGHT; seat = sm(-np.cos(t), .35, 1) * sm(end, ROUND * .5, ROUND * .95); x = most * (.88 + .10 * mid + .10 * big + .03 * fine - .34 * corner - .30 * seat - .10 * sm(end, .0, ROUND))
    own, rim = plates(N, .017, .026); own2, rim2 = plates(N, .008, .011); cover = np.clip(black * (1 + 1.3 * big) + .30 * corner + .22 * seat - .06, 0, .97); on = sm(cover - own, -.02, .02) * sm(rim, .02, .10); on = np.maximum(on, sm(cover * .55 - own2, -.02, .02) * sm(rim2, .03, .14))          # plates that still sit on it, and crumbs of them; the cracks between two are open
    return forge_heat(np.clip(x, 0, 1) * (1 - on) + (.06 + .16 * x + .05 * fine) * on)


def swollen(f, by):
    """The same sheet, so much further out along its own way out."""
    def g(U, V): P = f(U, V); e = 1e-3; n = unit(np.cross(f(U + e, V) - f(U - e, V), f(U, V + e) - f(U, V - e))); c = P.mean((0, 1)); return P + n * by * (1 if ((P[:, :-1].mean(1, keepdims=True) - P) * n).sum() < 0 else -1)
    return g


def model():
    J = joints(); g = Glb(J, 'x'); at = [g.rest[n] for n in g.names]
    for what, material in (('chain', 'harpoon_chain'), ('heat', 'harpoon_heat')):          # the glowing skin has the same corners at each level, or the cold iron would show through it
        for level in range(4):
            P = pieces()
            if what == 'heat':          # the same links, but which of the four pictures each has says how far it is from her
                L4 = [p for p in P if p['what'] == 'link']; P = [dict(p, name=f'link_{k}', box=L4[k]['box'], at=at_) for p in L4 for k in range(4) if (at_ := [a for a in p['at'] if heated(a[0] - OWN) == k])] + [p for p in P if p['what'] == 'stud']
            for p in P:
                p['at'] = [(j, at[j][:3, :3] @ R, at[j][:3, :3] @ A(x, float) + at[j][:3, 3]) for j, R, x in p['at']]
                if what == 'heat': p['f'] = swollen(p['f'], .0012)
            M = mesh(P, level, SIZE); g = Glb(J, 'art/harpoon/chain.py'); g.body(what, material, M); n = level; f = g.save(ROOT / f'models/harpoon/{what}{f"_lod{n}" if n else ""}.glb'); print(f'{what} level {n}: {len(M[5])} triangles, {len(M[0])} corners, {f.stat().st_size // 1024} KB')


if __name__ == '__main__':
    what, *a = sys.argv[1:]
    if what == 'paint': pictures(pieces(), paint, SIZE, ROOT / 'models/textures/harpoon/chain'); glow([p for p in pieces() if p['what'] in ('link', 'stud')], glowing, SIZE, ROOT / 'models/textures/harpoon/chain_heat.png')
    elif what == 'model': model()
    else: import lines; {'clips': lines.clips, 'wire': lines.wire}[what](*a)
