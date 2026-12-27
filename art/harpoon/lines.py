# SPDX-License-Identifier: MIT
"""The clips of the chain (chain.py) and what they hang on in the mod. `line_LL_S`: straight or hanging, bolt so far ahead; `turn_`, `tilt_`: which way; the rest runs along it with time and lies over the line."""
import json, uuid
from forge import *
import chain as C

TURNS, TILTS = tuple(range(-180, 180, 15)), tuple(range(-15, 91, 15)); WAVES = (3, 6, 9, 12, 16, 20, 25, 31, 38, 47); HEATS = tuple(range(0, C.LINKS + 1)); LINE = [(k, s) for k in range(len(C.LONG)) for s in range(len(C.SLACK))]
FAST = 62.                                                                                  # metres a second a jerk runs along a tight chain


# ------------------------------------------------------------------------------------------------------------------ what runs along it
def pulse(p, t, long, wide, back=.58):
    """A hump that starts at her (p = 0), is thrown back upside down at the thrower, and again at her."""
    out = 0.
    for k in range(6): c = FAST * t - k * long; m = c if k % 2 == 0 else long - c; out = out + (-back) ** k * np.exp(-((p - m) / wide) ** 2) * ((c > -3 * wide) & (c < long + 3 * wide))
    return out


def ends(p, long, soft_=1.2): return sm(p, 0, soft_) * sm(long - p, 0, soft_)
def snaps(p, long, t):
    f = FAST / (2 * long); u = np.clip(p / long, 0, 1); one = np.sin(np.pi * u) * np.sin(TAU * f * t) * np.exp(-t / .42) * min(.050 * long, .85); h = pulse(p, t, long, 1.35) * .46 * np.exp(-t / .55) * sm(p, .3, 4.5) * sm(long - p, .3, 3.); n = sum(np.sin(np.pi * k * u + 0) * np.sin(TAU * (7 + 1.7 * k) * t + k) * a for k, a in ((5, .020), (8, .016), (11, .012))) * np.exp(-t / .60) * sm(t, 0, .05)
    e = ends(p, long); out = 1 - sm(t, 1.25, 1.6); return np.stack([(h * .42 + n * .8) * e * out, (one + h * .90 + n) * e * out], -1)
def hums(p, long, t, much=1., beat=1.2):
    u = np.clip(p / long, 0, 1); q = t / beat * TAU; w = min(long / 16, 1.3); return np.stack([(.014 * np.sin(np.pi * 2 * u) * np.sin(5 * q) + .010 * np.sin(np.pi * 5 * u) * np.sin(11 * q + 1)) * w, (.020 * np.sin(np.pi * u) * np.sin(4 * q + 2) + .012 * np.sin(np.pi * 3 * u) * np.sin(9 * q) + .006 * np.sin(np.pi * 9 * u) * np.sin(17 * q)) * w], -1) * much
def strains(p, long, t):
    u = np.clip(p / long, 0, 1); q = t / .8 * TAU; w = min(long / 16, 1.3); return np.stack([.030 * np.sin(np.pi * 4 * u) * np.sin(9 * q) + .022 * np.sin(np.pi * 7 * u) * np.sin(13 * q + .6), .040 * np.sin(np.pi * 3 * u) * np.sin(8 * q + 1) + .026 * np.sin(np.pi * 10 * u) * np.sin(15 * q)], -1) * w
def flies(p, long, t):
    q = t / .5 * TAU; u = np.clip(p / long, 0, 1); a = (.10 + .34 * u) * min(long / 14, 1.) * sm(p, 1., 6) * sm(long - p, 0, 2.5); k = TAU / 6.4; return np.stack([a * np.cos(p * k + q) + .35 * a * np.sin(p * k * 2.3 + 2 * q), a * .7 * np.sin(p * k + q) - .30 * a], -1)
def falls(p, long, t):
    """A miss: the pull is gone, it comes down in slow heavy waves from the bolt to the thrower, and lies."""
    u = np.clip(p / long, 0, 1); q = np.sin(TAU * (1.5 * u + 1.5 * t) + .6); a = min(.050 * long, 1.0) * np.clip(1 - t / .9, 0, 1) ** 1.2 * ends(p, long, min(2.5, long * .3)); return np.stack([a * .45 * np.sin(TAU * (1.1 * u + 1.2 * t)), a * (.35 + .75 * q)], -1)
def whips(p, long, t):
    """Torn off at her end (p = 0). For .9 s that end stands and trembles; then it is swung down along the strip, .45 s, the end behind all the rest; it strikes, springs up once more and rattles to rest."""
    u = np.clip(p / long, 0, 1); end = 1 - u; near = sm(long - p, 0, 1.2); shake = .09 * min(long / 5, 1.6) * end ** 1.4 * sm(t, 0, .2) * (1 - sm(t, .85, 1.)); k = np.clip((t - .9) / .45, 0, 1); late_ = .16 * min(long, 16) * end ** 2 * np.sin(np.pi * k) * (t < 1.35); s = max(t - 1.35, 0.); hop = (t >= 1.35) * np.exp(-4.2 * s) * (1 - sm(t, 1.95, 2.2)); jump = .42 * np.abs(np.sin(TAU * 1.5 * s + 3.5 * u)) * hop * (.35 + .65 * end)
    return np.stack([(shake * np.sin(TAU * 11 * t + 5 * u) + .30 * hop * np.sin(TAU * 1.9 * s) * np.sin(TAU * 1.3 * u + .8)) * near, (shake * np.sin(TAU * 13 * t + 4 * u + 1) + late_ + jump) * near], -1)
RUNS = dict(snaps=(snaps, 1.6, False), holds=(hums, 1.2, True), strains=(strains, .8, True), flies=(flies, .5, True), falls=(falls, .9, False), whips=(whips, 2.2, False))          # what, seconds, does it repeat


def waving(what, long, t):
    """The links of a tight chain so long, `what` running along it. -> places, turns"""
    n = max(200, int(long * 40)); p = np.linspace(0, max(long - C.LEAVES, .05), n); z = long - p; o = what(p, p[-1], t); return C.laid(np.stack([o[:, 0], C.HIGH + o[:, 1], z], -1), p[-1])


# ------------------------------------------------------------------------------------------------------------------ the file
def same(q):
    """Turns one after the other that don't jump to the other sign."""
    for i in range(1, len(q)): q[i] *= np.where((q[i] * q[i - 1]).sum(-1, keepdims=True) < 0, -1, 1)
    return q
def quats_(R): return same(quat(R))


def put(g, name, t, F, joints=C.NAMES, hides=None):
    """F: pictures of (places, turns, sizes). hides: how big each link itself is."""
    at, tu = (np.stack([f[k] for f in F]) for k in range(2)); sz = None if F[0][2] is None else np.stack([f[2] for f in F]); q = quats_(tu); g.clip(name, t, {j: dict(at=at[:, i], turn=q[:, i], **({} if sz is None else {'size': np.repeat(sz[:, i, None], 3, 1)})) for i, j in enumerate(joints)} | ({} if hides is None else {o: dict(size=np.full((len(t), 3), .001)) for i, o in enumerate(C.OWNS) if hides[i] < .5}))


def chunks(seed=3):
    """Which links stay together as the chain bursts: by ones, twos, threes, a few by fours. -> for each link: which piece, how far it lies from the middle of it along the chain"""
    g = np.random.default_rng(seed); n, k, which = 0, 0, np.zeros(C.LINKS, int)
    while n < C.LINKS: m = g.choice((1, 2, 3, 4), p=(.52, .27, .14, .07)); which[n:n + m] = k; n += m; k += 1
    z = -C.PITCH * np.arange(C.LINKS); mid = np.bincount(which, z) / np.bincount(which); return which, z - mid[which]


def bursts(t, tilt, first, last, seed=3, upto=C.LINKS, bolt=.10):
    """The chain bursts from her to the thrower. It goes into pieces of one to four links: most are thrown aside, some heavy ones hardly, a few far; all of them tumble and fall as heavy iron does, whichever way the chain stood (tilt, degrees), and are gone at the end. As each link's own joint has it. upto: only so many links from her, the others stay; bolt: the second at which it is torn out and thrown as well, or None: it is gone from the beginning. -> the links, then the bolt"""
    g = np.random.default_rng(seed + 1); which, off = chunks(seed); n = which.max() + 1; kind = g.choice(3, n, p=(.58, .27, .15)); at = np.linspace(first, last, n) + g.uniform(-.05, .07, n); a = g.uniform(0, TAU, n); v = np.choose(kind, (g.uniform(1.8, 4.6, n), g.uniform(.2, 1.2, n), g.uniform(6, 11, n))); up_ = np.choose(kind, (g.uniform(-.5, 2.2, n), g.uniform(-.6, .4, n), g.uniform(2, 5, n))); along = g.normal(0, 1.1, n); ax = unit(g.normal(size=(n, 3))); sp = np.choose(kind, (g.uniform(5, 12, n), g.uniform(1.5, 4, n), g.uniform(10, 18, n))); left = g.uniform(.95, 1.5, n)
    whole = which[min(upto, C.LINKS - 1)] if upto < C.LINKS else n; at = np.where(np.arange(n) < whole, at, np.inf); q = np.clip(t - at, 0, None)[which]; c, s = np.cos(np.radians(tilt)), np.sin(np.radians(tilt)); far = (1 - np.exp(-.8 * q)) / .8; fall = -4.9 * q * q + up_[which] * q; w = sp[which] * (1 - np.exp(-.9 * q)) / .9; T = turn(np.c_[ax[which] * np.sin(w / 2)[:, None], np.cos(w / 2)]); hold = np.stack([0 * off, 0 * off, off], -1)
    p = np.stack([np.cos(a[which]) * v[which] * far, np.sin(a[which]) * v[which] * far + c * fall, along[which] * far + s * fall], -1) + np.einsum('nij,nj->ni', T, hold) - hold; p[:, 2] += C.AT; size = np.maximum(1 - sm(q, left[which], left[which] + .45), 0); 
    if bolt is None: b = (np.zeros(3), A((0, 0, 0, 1.)), .001)
    else: r = max(t - bolt, 0.); w = 5.5 * (1 - np.exp(-.7 * r)) / .7; d = 1.9 * r - 4.9 * r * r; b = (A((.9 * r, c * d, -2.4 * (1 - np.exp(-1.2 * r)) / 1.2 + s * d)), quat(turn(np.r_[unit(A((1., .35, .1))) * np.sin(w / 2), np.cos(w / 2)])), max(1 - sm(r, 1.45, 1.95), .001))
    return np.concatenate([p, b[0][None]]), np.concatenate([quat(T @ C.SPIN), b[1][None]]), np.r_[np.where(q > 0, size, 1.), b[2]]


BURSTS = dict(melts=(2.1, dict(first=.0, last=.55)), tears=(2.1, dict(first=.0, last=.40, seed=8, bolt=.02)), torn=(2.2, dict(first=.0, last=.16, seed=5, upto=11, bolt=None))); FALLS = (-15, 0, 15, 30, 45, 60, 75, 90)          # seconds, and what bursts() needs; one clip for each of these tilts, for down is somewhere else in each
def clips():
    g = Glb(C.joints(), 'art/harpoon/lines.py'); two = A((0., 1.))
    for k, s in LINE: p, r = C.laid(C.hang(C.LONG[k], C.SLACK[s])); f = C.frame(p, r, C.LONG[k]); put(g, f'line_{k:03d}_{s}', two, [f, f], hides=C.shown(np.repeat(p[:, 2], 2) + C.AT))
    for a in TURNS: g.clip(f'turn_{a}', two, {'turn': dict(turn=quat(np.stack([ry(np.radians(a))] * 2)))})
    for a in TILTS: g.clip(f'tilt_{a}', two, {'tilt': dict(turn=quat(np.stack([rx(-np.radians(a))] * 2)))})
    p0, r0 = C.laid(C.hang(C.LONG[40], 0.)); still = (*C.frame(p0, r0, C.LONG[40])[:2], None); worst = 0.; put(g, 'still', two, [still, still])          # nothing in it is small: a layer that adds takes the size of this one away
    for name, (what, long_, loop) in RUNS.items():
        fps = FPS if name in ('snaps', 'whips') else 30; n = round(long_ * fps); t = np.arange(n + 1) / fps
        for w in WAVES:
            line_, _ = C.laid(C.hang(w, 0.)); F = []
            for x in t: p, r = waving(what, w, 0. if loop and x == t[-1] else x); F.append((np.concatenate([still[0][:1], still[0][1:] + p - line_]), np.concatenate([still[1][:1], r]), still[2])); worst = max(worst, np.abs(p - line_).max())
            put(g, f'{name}_{w:02d}', t, F)
    g.clip('hidden', two, {'tilt': dict(size=np.full((2, 3), .001))})
    for h in HEATS: z = np.where(np.arange(C.LINKS) < h, 1., np.where(np.arange(C.LINKS) == h, .984, .0)); g.clip(f'heat_{h:03d}', two, {o: dict(size=np.full((2, 3), max(z[i], .001))) for i, o in enumerate(C.OWNS)})
    for name, (long_, how) in BURSTS.items():
        t = np.arange(round(long_ * 30) + 1) / 30
        for d in FALLS: F = [bursts(x, d, **how) for x in t]; g.clip(f'{name}_{d}', t, {o: dict(at=np.stack([f[0][i] for f in F]), turn=same(np.stack([f[1][i] for f in F])), size=np.repeat(np.maximum(A([f[2][i] for f in F]), .001)[:, None], 3, 1)) for i, o in enumerate([*C.OWNS, C.ITSELF])})
    (ROOT / 'art/harpoon/chain-clips.names.json').write_text(json.dumps([a['name'] for a in g.j['animations']])); f = g.save(ROOT / 'models/harpoon/chain-clips.glb'); print(len(g.j['animations']), 'clips,', f.stat().st_size // 1024, 'KB; furthest from the line', round(worst, 2), 'm')


# ------------------------------------------------------------------------------------------------------------------ into the mod
KIND, SKELETON = 'harpoon-chain', 'harpoon_chain'; SAYS = 'Made by art/harpoon/lines.py: change it there and run it again. '; WHY = 'Written by art/harpoon/lines.py'
BOX = dict(min=[-52, -52, -52], max=[52, 52, 52])
def graph(heat=False):
    space = lambda name, of, circular=False: {'input': name, 'circular': circular, 'smoothing': -1, 'clips': of}; still = {'clip': 'still', 'blendIn': 0}
    line_ = space('chainLong', {f'{C.LONG[k]:g}': {'blend': space('chainSlack', {f'{x:g}': f'line_{k:03d}_{s}' for s, x in enumerate(C.SLACK)})} if not heat else f'line_{k:03d}_0' for k in range(len(C.LONG))}); run = lambda n: {'blend': space('chainLong', {f'{w}': f'{n}_{w:02d}' for w in WAVES}), 'loop': RUNS[n][2]}
    state = lambda fade=0., **more: {'clip': 'still', 'loop': True, 'blendIn': fade, **more}
    return {'clips': 'models/harpoon/chain-clips.glb', 'skeleton': SKELETON, 'retarget': {}, 'idle': still, 'walk': still, 'run': still,
            'states': {'chain_rests': state(), 'chain_flies': state(.06), 'chain_snaps': state(), 'chain_holds': state(.10), 'chain_strains': state(.5), 'chain_melts': state(.03), 'chain_waits': state(), 'chain_falls': state(.06), 'chain_lies': state(.15), 'chain_bursts': state(), 'chain_tears': state()},
            'layers': [{'name': 'line', 'mode': 'override', 'bones': C.NAMES + C.OWNS, 'blend': line_, 'loop': True}, {'name': 'turn', 'mode': 'override', 'bones': ['turn'], 'blend': space('harpoonTurn', {f'{a}': f'turn_{a}' for a in TURNS}, True), 'loop': True}, {'name': 'tilt', 'mode': 'override', 'bones': ['tilt'], 'blend': space('harpoonTilt', {f'{a}': f'tilt_{a}' for a in TILTS}), 'loop': True},
                       {'name': 'runs', 'reference': 'still', 'bones': C.NAMES[1:], 'states': {**{f'chain_{n}': run(n) for n in RUNS if n != 'whips'}, 'chain_melts': run('strains'), 'chain_bursts': run('whips')}}, *([{'name': 'heat', 'mode': 'override', 'bones': C.OWNS, 'blend': space('chainHeat', {f'{h / C.LINKS:.5g}': f'heat_{h:03d}' for h in HEATS}), 'loop': True}] if heat else []),
                       {'name': 'bursts', 'mode': 'override', 'bones': [*C.OWNS, C.ITSELF], 'states': {{'torn': 'chain_bursts'}.get(n, f'chain_{n}'): {'blend': space('harpoonTilt', {f'{d}': f'{n}_{d}' for d in FALLS}), 'loop': False} for n in BURSTS}}, {'name': 'hides', 'mode': 'override', 'bones': ['tilt'], 'states': {'chain_waits': {'clip': 'hidden', 'loop': True}}}]}


def steps():
    """What the cook makes of it."""
    names = json.loads((ROOT / 'art/harpoon/chain-clips.names.json').read_text()); once = lambda n: n.startswith((*(k for k, v in RUNS.items() if not v[2]), *BURSTS)); recipe = lambda n, loops: f'{SKELETON}.{n}' + ('' if loops else '.once')
    return [{'tool': 'animcook', 'op': 'skeleton', 'name': SKELETON, 'gltf': '../models/harpoon/chain.glb', 'comment': WHY},
            {'tool': 'animcook', 'op': 'clips', 'skeleton': SKELETON, 'gltf': '../models/harpoon/chain-clips.glb', 'comment': WHY, 'tolerance': {'rotation': .0004, 'position': .0015, 'scale': .002}, 'clips': {recipe(n, not once(n)): {'animation': n, 'loop': not once(n)} for n in names} | {recipe('still', False): {'animation': 'still', 'loop': False}}},
            *({'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/harpoon/{n}.glb', 'lods': [f'../models/harpoon/{n}_lod{k}.glb' for k in (1, 2, 3)], 'pixelSizes': [0, .010, .026, .060], 'skeleton': SKELETON, 'materialMap': {f'harpoon_{n}': f'harpoon.{n}'}, 'bounds': BOX, 'name': f'models/harpoon/{n}', 'stem': f'models_harpoon_{n}', 'mode': 'new', 'comment': 'The chain and the bolt of a harpoon thrower (art/harpoon/chain.py)'} for n in ('chain', 'heat'))]


def wire():
    text = lambda d: json.dumps(d, indent=2, ensure_ascii=False) + '\n'; write = lambda file, key, v, why: (ROOT / f'blocks/{KIND}.{file}.json').write_text(text({'format': 1, 'comment': SAYS + why, key: v})); T = 'models/textures/harpoon/chain_'; like = json.loads((ROOT / 'blocks/trap-moves.creatures.json').read_text())['creatures']['trap-post-a-moving']
    plain = {'albedo': T + 'albedo.png', 'normal': T + 'normal.png', 'metallicRoughness': T + 'orm.png', 'occlusion': T + 'orm.png'}; body = lambda model: {'model': f'models/harpoon/{model}.glb', 'skeleton': SKELETON, 'slots': {'Head': 'bolt', 'Chest': 'tilt', 'Pelvis': 'root'}, 'size': {'radius': .15, 'height': .3}, 'colliders': [{'shape': 'capsule', 'radius': .1, 'height': .2}] * 2, 'visualBounds': BOX}
    write('materials', 'materials', {'harpoon.chain': plain, 'harpoon.heat': {**plain, 'emissive': {'map': T + 'heat.png', 'color': '#ffffff', 'strength': 30}}}, 'The chain and the bolt of a harpoon thrower, and what glows of it: how hot, says the creature\'s colour.')
    write('bodies', 'bodies', {'harpoon-chain-body': body('chain')}, 'Two joints for each link. The one that glows wears the model models/harpoon/heat (LiveLooks) on the same body.')
    write('animations', 'animations', {'harpoon-chain-moves': graph(), 'harpoon-heat-moves': graph(True)}, 'The line comes out of four numbers, what runs along it out of the state.'); write('creatures', 'creatures', {f'harpoon-{n}': {**like, 'name': what, 'body': 'harpoon-chain-body', 'animation': f'harpoon-{n}-moves'} for n, what in (('chain', 'The chain of a harpoon thrower'), ('heat', 'The glow of a harpoon thrower\'s chain'))}, 'Creatures only because the game moves nothing else on joints: no mind, nothing to strike, never in a save.'); (ROOT / 'art/harpoon/steps.json').write_text(text(steps()))
