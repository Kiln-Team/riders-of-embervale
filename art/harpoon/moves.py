# SPDX-License-Identifier: MIT
"""How the thrower (thrower.py) moves: what every part does in each of its states, by the second. The clips are made of this, and the pictures. Which way it looks and how high it aims comes from the numbers harpoonTurn and harpoonTilt, not from here."""
import json
from forge import *
import thrower as T

CLICKS, CLICK = 4, .30          # it winds in four clicks; the crank goes a quarter round with each
LONG = dict(sleeps=2., wakes=1.6, stands=2., winds=1.2, loaded=1.2, shoots=.7, holds=.8, breaks=1.5, broken=2.); LOOPS = ('sleeps', 'stands', 'loaded', 'holds', 'broken')


def bent():
    """How far the arms of the bow bend for each place of the slider: the string keeps its length."""
    at = lambda b, x: _tip(b) - (T.SLIDE + (.168, .010, x - T.REST - .055)); long = np.linalg.norm(at(0., T.REST)); xs = np.linspace(T.DRAWN, T.REST, 40); out = []
    for x in xs:
        lo, hi = 0., 1.6
        for _ in range(40): m = (lo + hi) / 2; lo, hi = (m, hi) if np.linalg.norm(at(m, x)) > long else (lo, m)
        out.append(hi if x < T.REST - 1e-6 else 0.)
    return xs, A(out)
SHARE = (.30, .34, .36)          # of the bend: at the foot, in the middle, near the tip
def _tip(b):
    p = T.TIP
    for k in (3, 2, 1): q = T.PLACE[f'bow_r{k}']; p = q + ry(b * SHARE[k - 1]) @ (p - q)
    return p
BENT = bent()


LEANS = np.radians(20), np.radians(-9)          # the lantern's pole leans out and back, so that nothing of it stands before whoever aims
FAR, BARREL, ROLLS = 50., .214, 1.3; COILS = 160          # metres of chain, how far from the drum's middle it lies, how much faster the roller goes; so many pictures of it from empty to full: a quarter turn from one to the next
def wound(coil): a = -(1 - coil) * FAR / BARREL; return a, -a * ROLLS, .62 + .38 * coil


def pose(slide=T.REST, crank=0., drum=0., roller=0., ratchet=0., folded=0., lit=1., embers=0., sway=0., shake=0., t=0., slump=0., hurt=0., pull=0., coil=1.):
    """-> joint: (moved by, turned by, how big)"""
    o = {n: [np.zeros(3), I3, 1.] for n in T.J}; b = float(np.interp(slide, *BENT)); f = sm(folded); g = lambda k: np.sin(t * TAU * k)
    for s, x in (('r', 1), ('l', -1)):
        for k in (1, 2, 3): o[f'bow_{s}{k}'][1] = ry(x * (b * SHARE[k - 1] + (1.22 if k == 1 else .10) * f)) @ rz(-x * hurt * ((.55, .25, .15) if s == 'l' else (.10, .05, .02))[k - 1])
        o[f'crank_{s}'][1] = rx(crank + (np.pi if s == 'l' else 0)); o[f'grip_{s}'][1] = rx(.04 * shake * g(11))
    o['slider'][0] = A((0, 0, slide - T.REST)); w = wound(coil); lean = (1 - f) * (1 - hurt); o['drum'][1] = rx(drum + w[0]); o['roller'][1] = rx(roller + w[1]); o['coil'][2] = A((1, w[2], w[2])); o['ratchet'][1] = rx(ratchet); o['mast'][1] = rz(LEANS[0] * lean) @ rx(LEANS[1] * lean + 1.36 * f + .012 * shake * g(9) + 1.05 * hurt) @ rz(.9 * hurt); o['lantern'][1] = rx(-LEANS[1] * lean - 1.30 * f - .8 * hurt + sway * .7) @ rz(sway - LEANS[0] * lean); o['flame'][2] = max(lit * (1 + .06 * g(3) + .04 * g(7)), .001); o['embers'][2] = max(embers, .001) if embers < .5 else 1.
    o['tilt'][0] = A((.004 * shake * g(13), .006 * shake * g(17) - .10 * slump, -.012 * shake * (1 + .5 * g(10)) + .02 * pull)); o['tilt'][1] = rz(.010 * shake * g(12) + .16 * slump) @ rx(.008 * shake * g(15) + .20 * slump); o['turn'][0] = A((.003 * shake * g(8), 0, .004 * shake * g(9.5))); return o


def state(name, t):
    """What the parts do t seconds into a state."""
    L_ = LONG[name]; u = t / L_ * TAU; calm = .05 * np.sin(u)
    if name == 'sleeps': return pose(folded=1, lit=0)
    if name == 'wakes': k = t / L_; return pose(folded=1 - sm(t, .10, 1.05) - .05 * np.sin(np.pi * np.clip((t - 1.05) / .35, 0, 1)) * np.exp(-3 * max(t - 1.05, 0)), lit=sm(t, 1.05, 1.35) * (1 + .5 * np.exp(-((t - 1.30) / .10) ** 2)), sway=.35 * np.sin((t - .6) * 7) * sm(t, .4, 1.) * np.exp(-1.2 * max(t - 1., 0)) * (1 - sm(t, 1.3, 1.6)), t=t)
    if name == 'stands': return pose(sway=calm, t=t)
    if name == 'winds':
        n, q = divmod(min(t, CLICKS * CLICK - 1e-6), CLICK); go = sm(q / CLICK, .0, .62); back = .030 * np.sin(np.pi * np.clip((q / CLICK - .62) / .38, 0, 1)); k = (n + go) / CLICKS; return pose(slide=T.REST + (T.DRAWN - T.REST) * k + back, crank=(n + go) * TAU / 4, ratchet=-(n + go) * TAU / 16 * 3, embers=sm(t, .80, 1.15), sway=calm, shake=.25 * np.exp(-q / .05) * (n > 0), t=t)
    if name == 'loaded': return pose(slide=T.DRAWN, embers=1 - .12 * (1 + np.sin(2 * u)) / 2, sway=calm, shake=.05, t=t / L_)
    if name == 'shoots': go = sm(t, 0, .035); ring = .05 * np.sin(t * 85) * np.exp(-t / .07) * (t > .035); return pose(slide=T.DRAWN + (T.REST - T.DRAWN) * go - ring, embers=1 - sm(t, 0, .10), shake=1.6 * np.exp(-t / .13), sway=.25 * np.sin(t * 9) * (1 - sm(t, .45, .7)), t=t)
    if name == 'holds': return pose(shake=.75, pull=1 + .4 * np.sin(2 * u), sway=.10 * np.sin(u) + .05 * np.sin(3 * u), t=t / L_ * 1.)
    if name == 'breaks': k = sm(t, .02, .30); fall = np.clip((t - .12) / .55, 0, 1) ** 2; bounce = .10 * np.abs(np.sin((t - .67) * 11)) * np.exp(-5 * max(t - .67, 0)) * (t > .67); return pose(slide=T.REST, folded=0, lit=1 - sm(t, .5, .8), slump=fall - bounce, hurt=k * (.35 + .65 * fall) - bounce * .4, shake=2.2 * np.exp(-t / .2), sway=.5 * np.sin(t * 8) * np.exp(-2 * t), t=t)
    if name == 'broken': return pose(lit=0, slump=1, hurt=1)
    raise KeyError(name)


def bones(o, turn_=0., tilt=0., coil=1.):
    """-> for each joint the matrix that carries the model's corners there."""
    out = np.zeros((len(T.JOINTS), 4, 4)); w = wound(coil); o = {**o, 'drum': [o['drum'][0], rx(w[0]), 1.], 'roller': [o['roller'][0], rx(w[1]), 1.], 'coil': [o['coil'][0], I3, A((1, w[2], w[2]))]}
    for i, (n, up, p) in enumerate(T.JOINTS):
        d, R, z = o[n]; R = (ry(np.radians(turn_)) if n == 'heading' else rx(-np.radians(tilt)) if n == 'aim' else I3) @ R; M = np.eye(4); M[:3, :3], M[:3, 3] = R * z, p - (T.PLACE[up] if up else 0) + d; out[i] = M if up is None else out[T.J[up]] @ M
    for i, (_, _, p) in enumerate(T.JOINTS): out[i, :3, 3] -= out[i, :3, :3] @ p
    return out


# its own short film, for show.py: second, state, turn, tilt, how far the bolt's tail is
COURSE = [(0., 'sleeps'), (1., 'wakes'), (2.6, 'stands'), (3.4, 'winds'), (4.6, 'loaded'), (6.4, 'shoots'), (7.1, 'holds'), (9.0, 'breaks'), (10.5, 'broken')]
def at(t):
    t0, name = [c for c in COURSE if c[0] <= t][-1]; q = t - t0; q = q % LONG[name] if name in LOOPS else min(q, LONG[name]); a = sm(t, 4.6, 6.0) * (1 - sm(t, 9., 9.6)); turn_, tilt = 24 * a, 8 + 24 * a - 8 * sm(t, 9, 9.6); long = T.TAIL if t < 6.4 else min(T.TAIL + 90 * (t - 6.4), 20.) if t < 9 else T.TAIL; o = state(name, q); return bones(o, turn_, tilt, 1 - max(long, 0) / FAR), (turn_, tilt, long, 0.)


# ------------------------------------------------------------------------------------------------------------------ into the mod
KIND, SKELETON = 'harpoon-thrower', 'harpoon_thrower'; SAYS = 'Made by art/harpoon/moves.py: change it there and run it again. '; WHY = 'Written by art/harpoon/moves.py'
TURNS, TILTS = tuple(range(-180, 180, 15)), tuple(range(-15, 91, 15)); BOX = dict(min=[-2.6, -.5, -2.6], max=[2.6, 3.6, 2.6])
FADES = dict(sleeps=.2, wakes=.1, stands=.15, winds=.05, loaded=.10, shoots=0., holds=.10, breaks=.03, broken=.15)          # seconds each fades in
DRIVEN = ('heading', 'aim', 'drum', 'roller', 'coil')          # the joints that go by numbers from outside, whatever it does
def clips():
    """One clip for each state with all that moves in it, and one picture for each step of the four numbers."""
    g = Glb(T.joints(), 'art/harpoon/moves.py'); rest = {n: p for n, _, p, _ in T.joints()}; two = A((0., 1.)); still = lambda R: quat(np.stack([R] * 2))
    for name in LONG:
        n = round(LONG[name] * (60 if name in ('winds', 'shoots', 'breaks') else 30)); t = np.arange(n + 1) * LONG[name] / n; F = [state(name, 0. if name in LOOPS and i == n else x) for i, x in enumerate(t)]; same = lambda q: [q.__setitem__(i, q[i] * (-1 if q[i] @ q[i - 1] < 0 else 1)) for i in range(1, len(q))] and q
        g.clip(f'thrower_{name}', t, {j: dict(at=rest[j] + np.stack([f[j][0] for f in F]), turn=same(quat(np.stack([f[j][1] for f in F]))), size=np.stack([np.ones(3) * f[j][2] for f in F])) for j in T.J if j not in DRIVEN and j != 'root'})
    for a in TURNS: g.clip(f'turn_{a}', two, {'heading': dict(turn=still(ry(np.radians(a))))})
    for a in TILTS: g.clip(f'tilt_{a}', two, {'aim': dict(turn=still(rx(-np.radians(a))))})
    for k in range(COILS + 1): a, b, c = wound(k / COILS); g.clip(f'coil_{k:03d}', two, {'drum': dict(turn=still(rx(a))), 'roller': dict(turn=still(rx(b))), 'coil': dict(size=A([(1, c, c)] * 2))})
    f = g.save(ROOT / 'models/harpoon/thrower-clips.glb'); names = [a['name'] for a in g.j['animations']]; (ROOT / 'art/harpoon/thrower-clips.names.json').write_text(json.dumps(names)); print(len(names), 'clips,', f.stat().st_size // 1024, 'KB; the drum goes on', round(np.degrees(FAR / BARREL / COILS), 1), 'degrees from one picture to the next, the roller', round(np.degrees(FAR / BARREL / COILS * ROLLS), 1))


def steps():
    names = json.loads((ROOT / 'art/harpoon/thrower-clips.names.json').read_text()); loops = lambda n: not n.startswith('thrower_') or n[8:] in LOOPS; pc = lambda n: f'../models/harpoon/{n}'
    return [{'tool': 'animcook', 'op': 'skeleton', 'name': SKELETON, 'gltf': pc('thrower.glb'), 'comment': WHY}, {'tool': 'animcook', 'op': 'clips', 'skeleton': SKELETON, 'gltf': pc('thrower-clips.glb'), 'comment': WHY, 'tolerance': {'rotation': .0006, 'position': .0008, 'scale': .002}, 'clips': {f'{SKELETON}.{n}' + ('' if loops(n) else '.once'): {'animation': n, 'loop': loops(n)} for n in names}},
            {'tool': 'modelcook', 'op': 'model', 'gltf': pc('thrower.glb'), 'lods': [pc(f'thrower_lod{k}.glb') for k in (1, 2, 3)], 'pixelSizes': [0, .008, .022, .055], 'skeleton': SKELETON, 'materialMap': {'harpoon_thrower': 'harpoon.thrower'}, 'bounds': BOX, 'name': 'models/harpoon/thrower', 'stem': 'models_harpoon_thrower', 'mode': 'new', 'comment': 'A bolt thrower at a post of the trap (art/harpoon/thrower.py)'}]


def graph():
    space = lambda name, of, circular=False: {'input': name, 'circular': circular, 'smoothing': -1, 'clips': of}; layer = lambda name, bones_, blend: {'name': name, 'mode': 'override', 'bones': bones_, 'blend': blend, 'loop': True}; still = {'clip': 'thrower_sleeps', 'blendIn': .2}
    return {'clips': 'models/harpoon/thrower-clips.glb', 'skeleton': SKELETON, 'retarget': {}, 'idle': still, 'walk': still, 'run': still, 'states': {f'thrower_{n}': {'clip': f'thrower_{n}', 'loop': n in LOOPS, 'blendIn': FADES[n]} for n in LONG},
            'layers': [layer('turn', ['heading'], space('harpoonTurn', {f'{a}': f'turn_{a}' for a in TURNS}, True)), layer('tilt', ['aim'], space('harpoonTilt', {f'{a}': f'tilt_{a}' for a in TILTS})), layer('coil', ['drum', 'roller', 'coil'], space('harpoonCoil', {f'{k / COILS:.5g}': f'coil_{k:03d}' for k in range(COILS + 1)}))]}


# what one bumps into: the foot with its ring, twice across, and the frame with the drum as it goes round
SOLID = [((0, .38, 0), (.62, .42, .30)), ((0, .38, 0), (.30, .42, .62)), ((0, 1.02, 0), (.34, .40, .34))]
def wire():
    import importlib.util, lines
    q = importlib.util.spec_from_file_location('trap_wire', ROOT / 'art/trap/wire.py'); trap = importlib.util.module_from_spec(q); q.loader.exec_module(trap); text = lambda d: json.dumps(d, indent=2, ensure_ascii=False) + '\n'; write = lambda file, v, why: (ROOT / f'blocks/{KIND}.{file}.json').write_text(text({'format': 1, 'comment': SAYS + why, file: v})); X = 'models/textures/harpoon/thrower_'
    like = json.loads((ROOT / 'blocks/trap-moves.creatures.json').read_text())['creatures']['trap-post-a-moving']
    write('materials', {'harpoon.thrower': {'albedo': X + 'albedo.png', 'normal': X + 'normal.png', 'metallicRoughness': X + 'orm.png', 'occlusion': X + 'orm.png', 'emissive': {'map': X + 'glow.png', 'color': '#ffffff', 'strength': 8}}}, 'A bolt thrower; what glows of it are the lantern and the signs in the rail, and those two are as small as nothing while they are out.')
    write('bodies', {'harpoon-thrower-body': {'model': 'models/harpoon/thrower.glb', 'skeleton': SKELETON, 'slots': {'Head': 'tilt', 'Chest': 'turn', 'Pelvis': 'root'}, 'size': {'radius': .3, 'height': 1.}, 'colliders': [{'shape': 'capsule', 'radius': .1, 'height': .2}] * 2, 'visualBounds': BOX}}, 'Head: what tilts, its middle 1.30 m over the ground; Chest: what turns.')
    write('animations', {'harpoon-thrower-moves': graph()}, 'What it does is its state; where it looks, how high it aims and how much chain is still on the drum are three numbers.'); write('creatures', {f'harpoon-thrower-{k}': {**like, 'name': 'A bolt thrower of a dragon trap', 'body': 'harpoon-thrower-body', 'animation': 'harpoon-thrower-moves'} for k in 'ab'}, 'Creatures only because the game moves nothing else on joints: no mind, nothing to strike, never in a save.')
    (ROOT / 'content/harpoon.json').write_text('// What one bumps into where a bolt thrower of the trap stands, made by art/harpoon/moves.py: change it there. The thrower one sees is a creature (blocks/harpoon-thrower.creatures.json); of this one there is only a splinter inside its foot. Never change a guid.\n' + json.dumps({'format': 1, 'templates': {'add': [trap.thing('harpoon-solid', trap.WOOD, 'post_solid', **trap.boxes('harpoon', SOLID, 1))]}}, indent=2) + '\n')
    (ROOT / 'art/harpoon/steps.json').write_text(text(lines.steps() + steps())); print('written: thrower, its hard sides,', len(lines.steps() + steps()), 'steps')


if __name__ == '__main__' and sys.argv[1:]: [dict(clips=clips, wire=wire)[a]() for a in sys.argv[1:]]
elif __name__ == '__main__':
    xs, b = BENT; print('drawn: the arms bend', np.degrees(b[0]).round(1), 'degrees in all, tips from', T.TIP.round(2), 'to', _tip(b[0]).round(2)); far = [np.linalg.norm(_tip(float(np.interp(x, xs, b))) - (T.SLIDE + (.168, .010, x - T.REST - .055))) for x in np.linspace(T.DRAWN, T.REST, 97)]; print('string:', round(min(far), 4), 'to', round(max(far), 4), 'm')
    for n in LONG:
        V = None; hi = []
        for t in np.linspace(0, LONG[n], 9): M = bones(state(n, t), 0, 0); assert np.isfinite(M).all(); P = A([M[i] @ np.r_[T.PLACE[k], 1] for k, i in T.J.items()]); hi.append(P[:, 1].max())
        ends = np.abs(bones(state(n, 0.)) - bones(state(n, LONG[n] - 1e-9))).max(); print(f'{n:8s} highest joint {max(hi):.2f} m', f'first and last picture apart {ends:.3f}' if n in LOOPS else '')
