#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""moves.py: what the game needs of a trap that moves, after carried.py has made its models: the net as a creature without a mind, on joints of its own, the two posts that whip when they are let go, and the dragon's own two looks with the net on her,
in both colours. It writes blocks/trap-moves.bodies.json, .animations.json and .creatures.json, the steps in assets/cook.json, the lines in assets/assets.json and src/Dragon/Hunt/TrapMoves.Made.cs. Once before the cook and once after it: only when
the cooked files are there does the mod use them, and until then the trap goes on as it did. Never change a guid, or a name one is made from."""
import copy
import json
import struct
import sys
import uuid
from pathlib import Path
import wire
sys.path.append(str(Path(__file__).resolve().parents[1] / 'sound'))
import animals  # noqa: E402

ROOT = wire.ROOT; KEEPS = 60          # metres under the ground: there is all of such a creature that something could strike, or look at
NETTED = {'dragon': 'dragon_net', 'dragon_b': 'dragon_b_net'}; model = lambda name: str(uuid.uuid5(wire.MODELS, f'kiln-warhorse:model:models/{name}'))
# What plays, and what is a picture that stays. The trap's own names begin with trap_: a state's id is made from its name, and the horses have a "falls" as well.
NET = {'waits': 1, 'hangs': 1, 'falls': 0, 'alone': 0, 'gives': 0, 'bursts': 0, 'beaten': 0, 'beaten_half': 0, 'lies_alone': 1, 'lies_gives': 1, 'lies_bursts': 1, 'lies_beaten': 1, 'lies_beaten_half': 1}
POST = {'waits': 1, 'whips': 0}
# A box round all that is ever seen of each: metres, both ways of x alike.
BOXES = {'net': ([-18.5, -1, -20], [18.5, 12, 6]), 'post_a': ([-7.5, -1.2, -7.5], [7.5, 11.5, 4]), 'post_b': ([-7.5, -1.2, -7.5], [7.5, 11.5, 4])}
LOOKS = {'net': ['trap_cords', 'trap_bait', 'trap_mesh'], 'post_a': ['trap_post', 'trap_cords'], 'post_b': ['trap_post', 'trap_cords']}
RAGS = 'net_rags'          # the net once it is torn, another look of the same creature
FILES = {'net': ('net_moves', 'net-moves-clips'), 'post_a': ('post_a_whips', 'post_a-whips-clips'), 'post_b': ('post_b_whips', 'post_b-whips-clips')}
SIZES = {'net': wire.LEVELS['net'], 'post_a': wire.LEVELS['post_a'], 'post_b': wire.LEVELS['post_b']}
NAMES = {'net': 'The net of a dragon trap', 'post_a': 'A post of a dragon trap', 'post_b': 'A post of a dragon trap'}
# Where on it a sound comes from: seconds of `falls`, and there the joint that is nearest to such a place (x to her left, y up, z ahead of her, from where she stands).
SLOTS = {'FootL': (6.9, 0, -3), 'FootR': (-6.9, 0, -3), 'FootRL': (4, 0, -11), 'FootRR': (-4, 0, -11), 'HandL': (6, .5, 1.5), 'HandR': (-6, .5, 1.5), 'Chest': (0, 4, -1), 'Pelvis': (0, 3, -6)}; WORN = 2.
SOUNDS = animals.TRAP          # clip: [(second, the sound's name, slot)]: change them there, then run art/sound/cues.py


def glb(path): b = path.read_bytes(); n = struct.unpack_from('<I', b, 12)[0]; return json.loads(b[20:20 + n]), b[28 + n:]


def slots():
    """The joints of the net that lie nearest to those places once it has come down on her."""
    j, b = glb(ROOT / 'models/trap/net-moves-clips.glb'); a = next(x for x in j['animations'] if x['name'] == 'falls'); at = {}
    def read(i, n): x = j['accessors'][i]; v = j['bufferViews'][x['bufferView']]; return [struct.unpack_from(f'<{n}f', b, v['byteOffset'] + k * 4 * n) for k in range(x['count'])]
    for c in a['channels']:
        if c['target']['path'] != 'translation': continue
        s = a['samplers'][c['sampler']]; T = [t[0] for t in read(s['input'], 1)]; k = min(range(len(T)), key=lambda i: abs(T[i] - WORN)); at[j['nodes'][c['target']['node']]['name']] = read(s['output'], 3)[k]
    free = dict(at); out = {}
    for name, p in SLOTS.items(): out[name] = min(free, key=lambda n: sum((free[n][k] - p[k]) ** 2 for k in range(3))); del free[out[name]]
    return out


def states(of, clips): return {f'trap_{n}': {'clip': n, 'loop': bool(on), 'blendIn': 0} for n, on in clips.items()}
def moves(of, clips): return {'clips': f'models/trap/{FILES[of][1]}.glb', 'skeleton': f'trap_{of}', 'retarget': {}, 'idle': {'clip': 'waits', 'blendIn': 0}, 'walk': {'clip': 'waits', 'blendIn': 0}, 'run': {'clip': 'waits', 'blendIn': 0}, 'states': states(of, clips)}


def body(of):
    lo, hi = BOXES[of]; b = {'model': f'models/trap/{FILES[of][0]}.glb', 'skeleton': f'trap_{of}', 'slots': slots() if of == 'net' else {'Head': 'wheel', 'Chest': 'middle', 'Pelvis': 'low'}, 'size': {'radius': .15, 'height': .3}, 'colliders': [{'shape': 'capsule', 'radius': .1, 'height': .2}] * 2}
    return b | {'visualBounds': {'min': lo, 'max': hi}}


SIDES = ['Player', 'AutomatedPlayer', 'PlayerAlly', 'Fogger', 'Vukah', 'Scavenger', 'WildBeast', 'Skeleton', 'Cyclops', 'Drak', 'Ancients', 'FarmAnimal']
def creature(of):
    """Nobody's foe and nothing to aim at: it has no mind, no blow ever finds it, and what could be struck of it lies deep in the ground."""
    hit = 'ColliderResourceComponent.colliders[*].dataArray[CapsuleColliderData#{}].'; tune = {'ServerTarget.hardLockTarget': 'false', 'TargetingTransform.offset.localOffset.y': str(-KEEPS)}
    for k in (0, 1): tune |= {hit.format(k) + 'offset.y': str(-KEEPS)}
    return {'name': NAMES[of], 'body': f'trap-{of.replace("_", "-")}-body', 'animation': f'trap-{of.replace("_", "-")}-moves', 'ai': {'like': 'vukah', 'faction': 'Wildlife', 'threat': 0, 'relations': {s: 'neutral' for s in SIDES}, 'hears': False, 'returnsHome': False, 'callsForHelp': False,
            'disable': 'Roaming, RunAround, Prowl, Patrol, Investigate, Circling, SearchForCover, MoveToMarker, Interact, TriggerAlarm, Awareness', 'tune': tune}, 'stats': {'level': 1}}


def steps():
    out = []
    for of, clips in (('net', NET), ('post_a', POST), ('post_b', POST)):
        file, play = FILES[of]; lo, hi = BOXES[of]; why = 'Written by art/trap/moves.py'
        out += [{'tool': 'animcook', 'op': 'skeleton', 'name': f'trap_{of}', 'gltf': f'../models/trap/{file}.glb', 'comment': why},
                {'tool': 'animcook', 'op': 'clips', 'skeleton': f'trap_{of}', 'gltf': f'../models/trap/{play}.glb', 'comment': why, 'tolerance': {'rotation': .002, 'position': .004}, 'clips': {f'trap_{of}.{n}' + ('' if on else '.once'): {'animation': n, 'loop': bool(on)} | ({'events': animals.trap(n)} if n in SOUNDS else {}) for n, on in clips.items()}},
                {'tool': 'modelcook', 'op': 'model', 'gltf': f'../models/trap/{file}.glb', 'lods': [f'../models/trap/{file}_lod{k}.glb' for k in (1, 2, 3)], 'pixelSizes': SIZES[of], 'skeleton': f'trap_{of}', 'materialMap': {k: wire.LOOKS[k] for k in LOOKS[of]}, 'bounds': {'min': lo, 'max': hi},
                 'name': f'models/trap/{file}', 'stem': f'models_trap_{file}', 'mode': 'new', 'comment': NAMES[of] + ', on joints of its own'}]
    torn = copy.deepcopy(next(s for s in out if s.get('stem') == 'models_trap_net_moves')); torn.update(gltf=f'../models/trap/{RAGS}.glb', lods=[f'../models/trap/{RAGS}_lod{k}.glb' for k in (1, 2, 3)], name=f'models/trap/{RAGS}', stem=f'models_trap_{RAGS}', comment='The same once it is torn: its ropes hang in bows, their ends fray')
    return out + [torn, {'tool': 'modelcook', 'op': 'model', 'gltf': '../models/trap/post_solid.glb', 'materialMap': {'trap_post': 'trap.post'}, 'name': 'models/trap/post_solid', 'stem': 'models_trap_post_solid', 'mode': 'new', 'comment': 'What the hard sides of a post are drawn with: a splinter inside its foot'}]


def worn(calm):
    out = []
    for hers, name in NETTED.items():
        for half in ('', '_half'):
            s = copy.deepcopy(calm[f'models/{hers}']); file = name + half; s['gltf'] = f'../models/sized/{file}.glb'; s['lods'] = [f'../models/sized/{file}_lod{k}.glb' for k in (1, 2, 3)]; s['materialMap'] |= {k: wire.LOOKS[k] for k in ('trap_cords', 'trap_bait', 'trap_mesh')}
            s.update(name=f'models/{file}', stem=f'models_{file}', comment='The same with the net on her' + (', the left side of it torn off' if half else '') + ' (art/trap/carried.py)'); out.append(s)
    return out


MADE = """// SPDX-License-Identifier: MIT
// Made by art/trap/moves.py: change it there.
namespace WarHorse;

internal static partial class TrapMoves
{
    /// <summary>False: the net and the posts that move aren't cooked yet, and nobody asks the game for them.</summary>
    internal static bool Cooked => %s;
    /// <summary>Her colours, and the model of each with the net on her, and with half of it.</summary>
    internal static (string Name, string Whole, string Half)[] Worn => [%s];
    /// <summary>The net by itself, once it is torn.</summary>
    internal const string Rags = "models/trap/net_rags";
}
"""
ours = lambda s: 'art/trap/moves.py' in str(s.get('comment')) or str(s.get('name')) in [f'models/trap/{f}' for f, _ in FILES.values()] + ['models/trap/post_solid', f'models/trap/{RAGS}']

if __name__ == '__main__':
    says = 'Made by art/trap/moves.py: change it there and run it again. '
    write = lambda file, key, all_, why: (ROOT / f'blocks/trap-moves.{file}.json').write_text(json.dumps({'format': 1, 'comment': says + why, key: all_}, indent=2) + '\n')
    write('bodies', 'bodies', {f'trap-{of.replace("_", "-")}-body': body(of) for of in FILES}, 'The net of the trap and its two posts, on joints of their own.')
    write('animations', 'animations', {f'trap-{of.replace("_", "-")}-moves': moves(of, NET if of == 'net' else POST) for of in FILES}, 'Every state begins at once: the net hands over from one to the next where both look the same.')
    # Not the names of the still things (content/dragon-trap.json): Kiln knows both by one list of names, and whoever comes second isn't there at all.
    write('creatures', 'creatures', {f'trap-{of.replace("_", "-")}-moving': creature(of) for of in FILES}, 'Creatures only because the game moves nothing else on joints: no mind, nothing to strike, never in a save (src/Dragon/Hunt/TrapMoves.cs).')
    cook = json.loads((ROOT / 'assets/cook.json').read_text())['steps']; calm = {s.get('name'): s for s in cook}
    last = lambda s: str(s.get('name', '')).startswith('models/trap/'); wire.among(ROOT / 'assets/cook.json', 'steps', ours, steps(), last)
    net = [f'models/{n}{h}' for n in NETTED.values() for h in ('', '_half')]; wire.among(ROOT / 'assets/cook.json', 'steps', lambda s: s.get('name') in net, worn(calm), lambda s: s.get('name') in [f'models/{n}' for n in NETTED])
    files = [f'models_{n}{h}' for n in NETTED.values() for h in ('', '_half')] + [f'models_trap_{f}' for f, _ in FILES.values()] + ['models_trap_post_solid', f'models_trap_{RAGS}']; made = ROOT / 'src/Dragon/Hunt/TrapMoves.Made.cs'
    cooked = all((ROOT / f'assets/cooked/{f}.bin').exists() for f in files)
    if not (ROOT / 'assets/cooked/models_dragon.bin').exists(): cooked = made.exists() and 'Cooked => true' in made.read_text()          # a checkout without the cooked files knows nothing about them
    made.write_text(MADE % (str(cooked).lower(), ', '.join(f'("{k}", "models/{n}", "models/{n}_half")' for k, n in zip('ab', NETTED.values()))))
    print('written: 3 creatures,', len(steps()) + 4, 'steps;', 'cooked, and used' if cooked else 'NOT COOKED YET: run me again after the cook')
