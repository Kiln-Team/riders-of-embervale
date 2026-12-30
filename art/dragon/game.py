# SPDX-License-Identifier: MIT
"""What the game needs beside her clips, made from models/dragon-flight.json.

  python3 game.py make                 game/dragon.animations.json (the graph, a block) and game/cook.steps.json (the recipe's three steps: her skeleton, her clips in the air, those on the ground)
  python3 game.py install <mod> [--check]   puts them into a mod: blocks/dragon.animations.json, and the steps into its assets/cook.json (again after art/anim/write_recipe.py, which takes them out)
  python3 game.py stand <folder>       a small mod around them, with a plain body, to try the cook alone

They are not in the mod's own blocks/ yet: Kiln refuses a graph whose skeleton no body of the mod has, and the package leaves models/dragon* out until she is in the game. Install them together with her body (skeleton "dragon", model models/dragon.glb).
The clips step says every clip itself, as the pegasus's does: Kiln's own step out of the block would retarget them, and has other tolerances."""
import json, shutil, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent; ROOT = HERE.parents[1]; OUT = HERE / 'game'; SKELETON, GRAPH = 'dragon', 'dragon-moves'; SIZED = 'models/sized/'; CLIPS = SIZED + 'dragon-clips.glb'                          # the game's own size of them (size.py)
NECK, EYES, HARD_IN = [f'neck_{i:03d}' for i in range(1, 13)] + ['head'], ['eye_L', 'eye_R'], .5                                   # the layer's joints; what hangs on the head goes along by itself
OURS = {'fall': 'falling', 'dead': 'lying_dead', 'walk': 'walking'}                                            # states the game has itself: Kiln refuses the whole graph when one of ours is called so, in any case of letters; src/Dragon/DragonClips.cs knows ours by the same names
W, H, R = 1.6, 2.4, 1.8                                                                                            # a tamed one on her feet with somebody on her back: how many times faster she walks, hurries and turns on the spot (src/Dragon/Own/OwnNumbers.cs, RiddenWalks and so on; a test compares them)
# With "sync" neither clip moves on for as long as the fade lasts (measured with the game's own code, out/mounts/code/graph-ff/sync_now.log): she stood still for .5 to .7 s at every change. So the states that go on in the
# stride have no fade. On the ground they show one row of pictures by the number `turn`, which the mod takes from one end to the other (src/Dragon/Own/OwnFeet.cs, Row): -2 on the spot to the left, -1 to 1 the walk and its
# bends, 2 on the spot to the right. Only out of a clip that brings her to a stand (`_back`) the pictures are up to .9 m apart, and that needs a short one.
ROW, BACK = {'-2': 'turn_left', '-1': 'walk_left', '0': 'walk', '1': 'walk_right', '2': 'turn_right'}, .2
PACES = dict(lie_out_ridden=('lie_out', 1.4, .3), walk_in_ridden=('walk_in', W, .3), walk_ridden=('walk', W, .25), walk_ridden_off=('walk', W, .5), walk_out_ridden=('walk_out', W, .35), walk_ridden_on=('walk', W, 0), walk_hurry_on=('walk', H, 0), walk_ridden_back=('walk', W, BACK),      # state: (clip, times faster, fade); `_on` and `_back` go on in the stride the state before was in, and show ROW
             **{f'{k}_{s}{a}': (f'{k}_{s}{b}', R, f) for s in ('left', 'right') for k, a, b, f in (('turn', '_in_ridden', '_in', .3), ('turn', '_ridden', '', .3), ('turn', '_out_ridden', '_out', .3), ('turn', '_ridden_on', '', 0), ('turn', '_ridden_back', '', BACK), ('step', '_ridden', '', .3))})
QUICK = dict(bite=1.3, snap=1.25, net_bite=1.3, net_snap=1.25, wing_left=1.3, wing_right=1.3, slam_again=1., spit_air=1.)                              # the old blows of the hunt as she gives them now: the same clips, so many times faster, with a short fade (src/Dragon/Hunt/HuntClips.cs, Quick; a test compares them)
RAGE = dict(bite=1.62, snap=1.56, bite_left=1.25, bite_right=1.25, claw_left=1.25, claw_right=1.25)             # in the last part of the hunt: jaws and claws come a fifth sooner (src/Dragon/Hunt/HuntClips.cs, s_raging; a test compares them)
HELD, FULL = 17 / 60, 1.6                                                                                          # a rider holds her fire back: the second of burn_breath_in in which her jaws are open and nothing burns yet, and the seconds in which she comes to it (src/Dragon/Show/DragonCharge.cs, Full; OwnNumbers.HeldAt)
NOTE = "Written by art/dragon/game.py from models/dragon-flight.json; don't edit by hand."


WALKS = lambda n: (f'hold_{n}_on', f'hold_{n}_full', f'burn_{n}_go', f'ride_{n}_on', f'ride_{n}_off')       # a rider's fire comes, burns and goes in a clip that goes on under it


def by(number, items): return dict(blend=dict(input=number, circular=False, smoothing=-1, clips=items))


def mixed(clips):
    """A clip's name, or its places on turn, and on climb where it has any."""
    at = {(p.get('turn', 0), p.get('climb', 0)): n for n, p in clips.items()}
    if len(at) == 1: return dict(clip=next(iter(at.values())))
    def one(t): c = sorted(c for u, c in at if u == t); return at[t, 0] if c == [0] else by('climb', {str(k): at[t, k] for k in c})      # the crashes and deads have no clip for ground that slopes both ways at once
    return by('turn', {str(t): one(t) for t in sorted({t for t, _ in at})})


# Kiln puts her states into groups of 34, in the order they stand in the block, and has only 34 ways into all groups together: a state may fade in more slowly out of another group than its `blendIn` says. One more state in the
# middle moves all behind it, and 22 other fades with them, some of the flight that is accepted. So new ones take the place of states that fade in and out alike wherever they stand, and those go to the end with the rest.
# `rage_charge_land` has to be in the group of `rage_land`: it goes on in .05 s where her foot strikes. tests/WarHorse.Tests/DragonFadesTests.cs holds every fade; out/mounts/code/ways.py looks for another order.
INSTEAD = dict(plunge_fire_in='rage_land', plunge_fire_out='rage_charge_land', plunge_in_right='rage_blow'); BEHIND = ('rage_braced', 'rage_out')


def placed(states):
    new = {n for n in INSTEAD.values() if n in states}; moved = [o for o, n in INSTEAD.items() if n in new]; last = [*moved, *(n for n in BEHIND if n in states)]
    order = [INSTEAD[n] if n in moved else n for n in states if n not in new and (n in moved or n not in last)] + last
    assert sorted(order) == sorted(states), 'a state is lost'; return {n: states[n] for n in order}


def block(T):
    RIDE = T['layer']['ridden']; assert T['layer']['look_back']['clips']['look_back'] == dict(look=-1)
    shows = lambda e: e['clips'] if 'round' not in e else {**{n: p for n, p in T['states'][e['round']]['clips'].items() if p.get('turn', 0) or p.get('climb', 0)}, **{n: dict(turn=0, climb=0) for n in e['clips']}}      # `round`: straight and level it has a clip of its own, in turns and up and down those of the other state
    state = lambda e, loop: dict(mixed(shows(e)), loop=loop, blendIn=e['blendIn'], blendCurve=e['blendCurve']); S = {OURS.get(n, n): state(e, True) for n, e in T['states'].items()}; L = {OURS.get(n, n): state(e, False) for n, e in T['links'].items()}; down = mixed(T['layer']['look_down']['clips'])
    L |= {e['hard']: {**state(e, False), 'blendIn': HARD_IN} for e in T['links'].values() if 'hard' in e}     # the same clip out of `launch`, where she hangs steeper and beats wider
    L |= {f'{n}_x{round(f * 100)}': {**L[n], 'blendIn': .25, 'speed': f} for q in (QUICK, RAGE) for n, f in q.items()}
    L |= {n: {**state(e, False), 'blendIn': f} for e in T['links'].values() for n, f in e.get('also', {}).items()}      # a rider's answers: the same clip with a longer fade, and under a second name to follow itself
    S |= {n: {**state(e, True), 'blendIn': f, 'sync': True} for e in T['states'].values() for n, f in e.get('on', {}).items()}      # a rider's fire: the loop once more, and it goes on at the place of the beat where the one before was
    # while a rider holds it back: the same loops. `hold_x_on` goes on in the beat, `hold_x_full` too, once there is no more to come; and `ride_x_off` is `ride_x_on` for one that was broken off, where no jaws clap shut
    # `burn_x_go` is `burn_x_on` out of one that was held back. That and `hold_x_full` show the very clip that was there before, so they have no fade: her wings would stand still for as long as it lasts
    S |= {'hold_' + n[5:]: dict(S[n]) for n in list(S) if n.startswith('burn_')} | {n[:-3] + '_off': dict(S[n]) for n in list(S) if n.startswith('ride_') and n.endswith('_on')} | {new: {**S[n], 'blendIn': 0} for n in list(S) if n.startswith('burn_') and n.endswith('_on') for new in ('hold_' + n[5:-3] + '_full', n[:-3] + '_go')}
    strides = lambda new, e: {**by('turn', dict(ROW)), **{k: v for k, v in e.items() if k not in ('clip', 'blend')}, 'sync': True} if new.endswith(('_on', '_back')) else e
    paces = {new: strides(new, {**{**S, **L}[OURS.get(n, n)], 'speed': fast, 'blendIn': fade}) for new, (n, fast, fade) in PACES.items()} if 'walk' in T['states'] else {}; S |= {n: e for n, e in paces.items() if e['loop']}; L |= {n: e for n, e in paces.items() if not e['loop']}
    # her fire on her feet (art/dragon/standfire.py). `burn_stand_anew` goes on where the breath of `burn_stand_go` is about to end. A step is played once and turns her: with a fade her feet would stand still in it, so what begins or ends
    # there has none. The picture stays the one that burns, and only the two layers go home; her neck sinks as the step goes over into `stand`
    if 'burn_stand' in S: S['burn_stand_anew'] = {**S['burn_stand'], 'blendIn': 0, 'sync': True}
    for n in [n for n in L if n.startswith('burn_')]: _, fast, fade = PACES[n[5:] + '_ridden']; goes = {**L[n], 'speed': fast, 'blendIn': fade}; on = {**goes, 'blendIn': 0, 'sync': True}; L |= {n: goes, 'hold_' + n[5:]: goes, n + '_go': on, 'ride_' + n[5:] + '_on': on, 'ride_' + n[5:] + '_off': on}
    # as she walks: the very pictures of her walk, so that no foot has to wait for a fade, and only the two layers come and go. Begun by her feet (`burn_walk`, `burn_walk_in`, `burn_walk_back`) it fades as they do without the fire
    if 'walk' in T.get('aim', {}):
        go = {**L['walk_in_ridden'], 'blendIn': 0, 'sync': True}; S |= {k + '_walk' + n: S['walk_ridden' + n] for k in ('burn', 'hold') for n in ('', '_back')} | {n: S['walk_ridden_on'] for n in (*WALKS('walk'), 'burn_walk_anew')}; L |= {k + '_walk_in': L['walk_in_ridden'] for k in ('burn', 'hold')} | {n: go for n in WALKS('walk_in')}
    engine = lambda n: dict(clip=n, blendIn=T['states'][n]['blendIn'], blendCurve=T['states'][n]['blendCurve'])   # what the engine itself may ask for when the mod plays nothing: one plain clip (Kiln wants just one for flightRoles.grounded)
    return dict(format=1, comment=NOTE + ' Numbers the mod holds: turn (-1 left, 1 right), climb (-1 sinking, 1 rising; for the ride_ states down to -2, and there turn 1 is 60 degrees of lean and climb 1 is 40 degrees of way), look (0 ahead, 1 down at the ground, on the inner side of the turn, or -1 over her left shoulder at the rider; 3 to 5 while a rider flies her: her tail, 3 to the left, 4 straight, 5 to the right). In crash, dead and their _low ones turn and climb are the ground under her: turn -1 falls away 20 degrees to her left, 1 to her right, climb -1 falls away 20 degrees ahead of her, 1 rises; both for the way she looked when crash began. ridden (0 wild, 1 with a rider on her: the spikes where they sit go down and one stands up to hold on to; 1 to 1.9 = 1 + the seconds since the rider pressed wrong: she jerks; 3 to 5 her head turned to the left or right, 4 ahead). While she burns (the burn_ states) ridden and climb say where the fire goes: ridden 4 + side / 70, climb (height + 20) / 45, degrees in her own axes. No more than these four: a graph has room for four of its own. A link is left at its goOverAt.',
                animations={GRAPH: dict(clips=CLIPS, skeleton=SKELETON, retarget={}, idle=engine('glide'), walk=engine('beat'), run=engine('beat'), states={**placed({**S, **L}), **{n: state(e, loop) for part, loop in (('care_states', True), ('care_links', False)) for n, e in T.get(part, {}).items()}},
                                        layers=[dict(name='look', mode='additive', reference='look_ahead', bones=NECK + EYES, loop=True, **by('look', {'-1': 'look_back', '0': 'look_ahead', '1': down, '2': 'look_ahead'})),
                                                # the tail while she is ridden in the air: the same number further up, 3 to 5, so that it needs none of its own; and `turn`, which is quicker, holds its end back a little (ride.py, AGAINST)
                                                dict(name='tail', mode='additive', reference='look_ahead', bones=T['layer']['ride_tail_left_left']['joints'], loop=True, **by('look', {'2': 'look_ahead', '3': by('turn', {'-1': 'ride_tail_left_left', '1': 'ride_tail_left_right'}), '5': by('turn', {'-1': 'ride_tail_right_left', '1': 'ride_tail_right_right'})})),
                                                *([felt(T, S, L)] if 'feel' in T else []),
                                                *([bowed(T, S, L)] if 'bow' in T else []),
                                                # the spikes in the rider's lap, drawn into the neck, and the jerk of neck and back when the rider pressed wrong
                                                dict(name='ridden', mode='additive', reference='look_ahead', bones=RIDE['joints'], loop=True, **by('ridden', dict(sorted({'0': 'look_ahead', **{f"{p['ridden']:g}": n for n, p in RIDE['clips'].items()}, '1.9': 'ridden', '4': 'ridden'}.items(), key=lambda x: float(x[0])))) ), *(fire(T, S, L) if 'aim' in T else [])], flightRoles=dict(grounded='Idle', looks='mod'))})


def bowed(T, S, L):
    """Her neck on the ground while one of her own carries somebody (art/dragon/standfire.py): under each of her clips its own of the bow, begun with it, as fast, and going on in it where that goes on. It comes before `ridden`,
    so that a look to the side turns the neck that is seen. Below 3 that number means a wild one or one that is being tamed: nothing."""
    under = {c: (n, e['loop']) for n, e in T['bow']['clips'].items() for c in e['under']}; states = {}
    for n, e in {**S, **L}.items():
        c = e['clip'] if 'clip' in e else 'walk' if '"walk"' in json.dumps(e['blend']) else None
        if c in under: bow, loop = under[c]; assert loop == e['loop'], n; states[n] = dict(by('ridden', {'0': 'look_ahead', '1.9': 'look_ahead', '3': bow, '5': bow}), loop=loop, **{k: e[k] for k in ('speed', 'sync') if k in e})
    return dict(name='bow', mode='additive', reference='look_ahead', bones=T['bow']['joints'], states=states)


def felt(T, S, L):
    """What her body does on top of her clips when a flight gets hard (art/dragon/feel.py): wings that stay bent while they hold her, a tail that comes late. Under each clip its own, begun with it and as fast."""
    under = {c: (n, e['loop']) for n, e in T['feel']['clips'].items() for c in e['under']}; states = {}
    for n, e in {**S, **L}.items():
        c = e['clip'] if 'clip' in e else (lambda x: x.get('clip', x) if isinstance(x, dict) else x)(e['blend']['clips'].get('0'))
        if isinstance(c, str) and c in under: feel, loop = under[c]; assert loop == e['loop'], n; states[n] = dict(clip=feel, loop=loop, **{k: e[k] for k in ('speed', 'sync') if k in e})
    return dict(name='feel', mode='additive', reference='look_ahead', bones=T['feel']['joints'], states=states)


def fire(T, S, L):
    """The two layers of a rider's fire (art/dragon/aim.py): where head and neck go, and what jaws, throat, breast and neck do. Both have a clip of their own only for the states of the fire and for what comes after it."""
    a = T['aim']
    def places(clips): at = {(p['climb'], p['ridden']): n for n, p in clips.items()}; C, R = (sorted({k[i] for k in at}) for i in (0, 1)); return by('climb', {f'{c:g}': by('ridden', {f'{q:g}': at[c, q] for q in R}) for c in C})
    flies = places(a['clips']); stands, walks = (places(a[k]['clips']) if k in a else None for k in ('stand', 'walk')); grid = lambda n: stands if stands and {**S, **L}[n].get('clip') in a['stand']['burns'] else walks if walks and n[4:].startswith('_walk') else flies      # as she stands and walks her neck bends otherwise (art/dragon/standfire.py)
    burns = [n for n in {**S, **L} if n.startswith(('burn_', 'hold_'))]; rides = [n for n in {**S, **L} if n.startswith('ride_')]
    soft = dict(blendCurve='SmoothStep'); told = lambda n, loop, s: dict(clip=n, loop=loop, blendIn=s, **soft)
    def breath(n):
        if n.startswith('burn_'): return told('burn_breath_go', False, .08) if n.endswith(('_on', '_go')) else told('burn_breath', True, .2)
        return told('burn_breath_held', False, .05) if n.endswith('_on') else told('burn_breath_full', True, .4 if n.endswith('_full') else .5)
    return [dict(name='aim', mode='additive', reference='look_ahead', bones=a['joints'], states={**{n: dict(grid(n), loop=True, blendIn=.3, **soft) for n in burns}, **{n: told('look_ahead', True, a['headsHome']) for n in rides}}),
            dict(name='breath', mode='additive', reference='look_ahead', bones=a['breathes'], states={**{n: breath(n) for n in burns}, **{n: told('burn_breath_out', False, .08) for n in rides if n.endswith('_on')}})]


def held():
    """A breath that is held back, cut out of the clips there are: she comes to its pose slowly, trembles in it, and out of exactly that pose the fire goes on. The first flame is `aim.first` - HELD after that."""
    c = lambda n: f'{SKELETON}.burn_breath{n}'; last = round(FULL * 60)
    return {c('_held.once'): {'from': c('_in.once'), 'trim': [0, round(HELD, 5)], 'speed': round(HELD / FULL, 6), 'loop': False}, c('_go.once'): {'from': c('_in.once'), 'trim': [round(HELD, 5), 6], 'loop': False},
            c('_still.once'): {'from': c('_held.once'), 'trim': [round((last - 1) / 60, 5), round(last / 60, 5)], 'loop': False}, c('_full'): {'from': c(''), 'blend': {'with': c('_still.once'), 'weight': .7}, 'loop': True}}


def steps(T):
    clip = lambda n, loop: (f'{SKELETON}.{n}' + ('' if loop else '.once'), dict(animation=n, loop=loop)); all_ = [clip(n, loop) for part, loop in (('states', True), ('links', False), ('layer', True), ('care_states', True), ('care_links', False)) for e in T.get(part, {}).values() for n in e['clips']] + [clip('look_ahead', False)] + [clip(n, e['loop']) for n, e in T.get('bow', dict(clips={}))['clips'].items()] + [clip(n, e['loop']) for n, e in T.get('feel', dict(clips={}))['clips'].items()] + ([clip(n, True) for n in (*T['aim']['clips'], *(n for k in ('stand', 'walk') for n in T['aim'].get(k, dict(clips={}))['clips']))] +[clip(n, e['loop']) for n, e in T['aim']['breath'].items()] if 'aim' in T else [])
    return [dict(tool='animcook', op='skeleton', name=SKELETON, gltf=f'../{SIZED}dragon.glb', comment=NOTE), *(dict(tool='animcook', op='clips', skeleton=SKELETON, gltf='../' + file.replace('models/', SIZED), comment=NOTE, tolerance=dict(rotation=.0003), clips={k: v for k, v in sorted(all_) if v['animation'] in names} | (held() if 'burn_breath_in' in names else {})) for file, names in T['files'].items())]


def heard(S):
    """Each clip with the sounds of her feet, hands and breast, as art/sound writes them into the recipe: without this a recipe written anew would be silent until somebody ran events.py."""
    sys.path.insert(0, str(ROOT / 'art/sound')); import animals; hers = animals.dragons()
    for s in S[1:]: s['clips'] = {k: {**v, **({'events': hers[v['animation']]} if v.get('animation') in hers else {})} for k, v in s['clips'].items()}
    return S


def text(x): return json.dumps(x, indent=2, ensure_ascii=False) + '\n'


def with_care(T, table):
    for extra in ('dragon-care.json', 'dragon-yard.json'):
        p = Path(table).with_name(extra)
        if not p.exists(): continue
        C = json.loads(p.read_text())
        T = {**T, 'files': {**T['files'], **C['files']}, 'care_states': {**T.get('care_states', {}), **C['states']}, 'care_links': {**T.get('care_links', {}), **C['links']}}
    return T

def make(table=ROOT / 'models/dragon-flight.json'): T = with_care(json.loads(Path(table).read_text()), table); OUT.mkdir(exist_ok=True); (OUT / 'dragon.animations.json').write_text(text(block(T))); (OUT / 'cook.steps.json').write_text(text(heard(steps(T)) if Path(table).resolve() == ROOT / 'models/dragon-flight.json' else steps(T))); print(sum(len(x['clips']) for x in steps(T)[1:]), 'clips,', len(block(T)['animations'][GRAPH]['states']), 'states')


def install(mod, check=False):
    mod = Path(mod); recipe = mod / 'assets/cook.json'; doc = json.loads(recipe.read_text()); mine = json.loads((OUT / 'cook.steps.json').read_text()); rest = [s for s in doc['steps'] if not (s.get('tool') == 'animcook' and SKELETON in (s.get('skeleton'), s.get('name')) and s.get('op') in ('skeleton', 'clips'))]
    k = max([i + 1 for i, s in enumerate(rest) if s.get('tool') == 'animcook' and s.get('op') == 'clips'], default=0); doc['steps'] = rest[:k] + mine + rest[k:]; new = {recipe: text(doc), mod / 'blocks/dragon.animations.json': (OUT / 'dragon.animations.json').read_text()}
    old = [str(p.relative_to(mod)) for p, t in new.items() if not p.exists() or p.read_text() != t]
    if check: sys.exit('not up to date: ' + ', '.join(old) if old else 0)
    for p, t in new.items(): p.write_text(t)
    print('written:', ', '.join(old) or 'nothing, all as it was')


def stand(to, models=ROOT / 'models'):
    to = Path(to); [(to / d).mkdir(parents=True, exist_ok=True) for d in ('assets', 'blocks', 'models', SIZED)]; (to / 'kiln.mod.json').write_text(text(dict(id='kiln-warhorse', name='kiln-warhorse', version='0.0.1'))); (to / 'assets/cook.json').write_text(text(dict(format=1, tool='modelcook', out='cooked', mod='kiln-warhorse', steps=[])))
    for n in ('dragon.glb', 'dragon-clips.glb', 'dragon-ground-clips.glb', 'dragon-ride-clips.glb', 'dragon-aim-clips.glb', 'dragon-stand-fire-clips.glb', 'dragon-fight-clips.glb', 'dragon-storm-clips.glb', 'dragon-stalk-clips.glb', 'dragon-net-clips.glb', 'dragon-finish-clips.glb', 'dragon-rage-clips.glb', 'dragon-chain-clips.glb', 'dragon-tug-clips.glb', 'dragon-feel-clips.glb', 'dragon-care-clips.glb', 'dragon-yard-clips.glb'): [shutil.copyfile(Path(models) / n, to / d / n) for d in ('models', SIZED)]
    box = dict(min=[-24, -10, -14], max=[24, 24, 14]); (to / 'blocks/dragon.bodies.json').write_text(text(dict(format=1, bodies={'dragon-a-body': dict(model='models/dragon.glb', skeleton=SKELETON, slots=dict(Head='head', Chest='spine_004', Pelvis='pelvis'), size=dict(radius=1.6, height=4.5), colliders=[dict(shape='capsule', radius=1.6, height=6)], visualBounds=box)}))); install(to)


if __name__ == '__main__': a = sys.argv[1:]; dict(make=lambda: make(*a[1:]), install=lambda: install(a[1], '--check' in a), stand=lambda: stand(*a[1:]))[a[0]]()
