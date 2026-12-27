#!/usr/bin/env python3
"""Turns art/armour/*.effects.json into src/Effects/ArmorRows.Made.cs: what is seen and heard of a horse in each armour, where and when. What runs, and
what a horse's own clips tell of (its hooves, its wings, a kick), is src/Effects/ArmorShow.cs's, on each player's own game; the moments only the server
knows are src/Effects/ArmorMoments.cs's.

    python3 art/tools/armor_effects.py [--check]

The files say a place as metres to the left, up and ahead on the standing horse. The game counts in the axes of the joint the effect hangs on, and it has
right where a model has left. So the turn of each joint is read from models/*.glb and taken off here. What is on the ground or under a hoof goes by the
body: right, up and ahead of it.
"""
import argparse
import json
import math
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MADE = 'src/Effects/ArmorRows.Made.cs'
HELD = 'shaders/build/held.spv'          # a glow with it goes out unless ArmorShow counts for it
SLOTS = {'Head': 'skull', 'Chest': 'chest', 'Pelvis': 'spine_002',      # blocks/bodies.json; ArmorRowsTests holds them together
         'Generic02': 'wing_hand_L', 'Generic03': 'wing_hand_R', 'Generic04': 'wing_primary08_tip_L', 'Generic05': 'wing_primary08_tip_R'}
WINGS = {'wing_hands': ('Generic02', 'Generic03'), 'wing_tips': ('Generic04', 'Generic05')}     # the pegasus's own places (blocks/pegasus.bodies.json)
RUNS = ('worn', 'breath', 'gait', 'speed', 'flying')
# What happens once: told by the horse's clips to each player's own game, or by the server.
HEARD = {'step': 'Step', 'beat': 'Beat', 'kick': 'Kick', 'rear': 'Rear'}
TOLD = {'arrive': 'Arrive', 'leave': 'Leave', 'mount': 'Mount', 'land': 'Land', 'stop': 'Stop', 'downed': 'Down', 'revived': 'Up'}
GAITS = ('stand', 'walk', 'trot', 'canter', 'gallop')
DRIVES = ('brightness', 'count', 'size')
MOMENTS = {'land': 'Land', 'kick': 'Kick', 'rear': 'Rear'}
BURST = 0.125               # seconds for which a burst turns the effect up: ArmorShow.BurstSeconds
MOST = 16                   # Kiln takes no factor above it
ONCE = {'vfx', 'at', 'offset', 'pitch', 'yaw', 'when', 'size', 'from'}
SOUND = {'cue', 'when', 'game', 'volume', 'pitch', 'vary', 'near', 'far', 'at', 'instead_of', 'loop', 'from', 'full'}
KNOWN = {'vfx', 'at', 'offset', 'pitch', 'yaw', 'when', 'only', 'color', 'size', 'drives', 'from', 'full', 'up', 'down', 'gallop', 'per_second', 'burst'}


def read_json(path):
    text = path.read_text(encoding='utf-8')
    return json.loads(''.join(line for line in text.splitlines(True) if not line.lstrip().startswith('//')))


def axes(path):
    """The joints of a model: which way their x, y and z point in the game's axes (right, up, ahead) while the horse stands."""
    data = path.read_bytes()
    length = struct.unpack('<I', data[12:16])[0]
    doc, bytes_ = json.loads(data[20:20 + length]), data[28 + length:]
    skin = doc['skins'][0]
    accessor = doc['accessors'][skin['inverseBindMatrices']]
    start = doc['bufferViews'][accessor['bufferView']].get('byteOffset', 0) + accessor.get('byteOffset', 0)
    found = {}
    for i, node in enumerate(skin['joints']):
        m = struct.unpack('<16f', bytes_[start + 64 * i:start + 64 * i + 64])
        x, y, z = ((m[k], m[4 + k], m[8 + k]) for k in range(3))        # the rows of an inverse turn are the axes of the turn
        # The model's left is its +x, the game's right is: mirrored, and a joint's own x with it.
        found[doc['nodes'][node]['name']] = [unit(x[0], -x[1], -x[2]), unit(-y[0], y[1], y[2]), unit(-z[0], z[1], z[2])]
    return found


def unit(*v):
    length = math.sqrt(sum(c * c for c in v))
    return tuple(c / length for c in v)


def dot(a, b):
    return sum(p * q for p, q in zip(a, b))


def turned(yaw, pitch):
    """The axes of an effect: yaw turns ahead to the right, then pitch lifts it. Degrees, as the film tool counts them."""
    y, p = math.radians(yaw), math.radians(pitch)
    right = (math.cos(y), 0, -math.sin(y))
    ahead = (math.sin(y) * math.cos(p), math.sin(p), math.cos(y) * math.cos(p))
    up = (-math.sin(y) * math.sin(p), math.cos(p), -math.cos(y) * math.sin(p))
    return right, up, ahead


def quaternion(m):
    """Of a turn given by its columns: x, y, z, w."""
    (a, d, g), (b, e, h), (c, f, i) = m
    big = max((1 + a + e + i, 3), (1 + a - e - i, 0), (1 - a + e - i, 1), (1 - a - e + i, 2))
    s = math.sqrt(big[0]) * 2
    q = {3: ((h - f) / s, (c - g) / s, (d - b) / s, s / 4), 0: (s / 4, (b + d) / s, (c + g) / s, (h - f) / s),
         1: ((b + d) / s, s / 4, (f + h) / s, (c - g) / s), 2: ((c + g) / s, (f + h) / s, s / 4, (d - b) / s)}[big[1]]
    return tuple(v if q[3] >= 0 else -v for v in q)


def number(v, tail=''):
    text = f'{v:.5f}'.rstrip('0').rstrip('.')
    return ('0' if text in ('-0', '') else text) + tail


def lasts(effect):
    """Seconds until the last of it is gone."""
    most = lambda v: max(v) if isinstance(v, list) else v
    parts = [p.get('delay', 0) + p.get('duration', 0) + most(p['lifetime']) for p in effect.get('particles', [])]
    light = effect.get('light')
    if any(p.get('loop') or p.get('rate') and not p.get('duration') for p in effect.get('particles', [])) or light and 'lifetime' not in light:
        return None
    return max([*parts, *([light['lifetime']] if light else [])])


def placed(armour, one, joints):
    """Where it is and how it is turned: in the axes of its joint, or for what is on the ground in those of the body."""
    left, up, ahead = one.get('offset', (0, 0, 0))
    axes_ = [(1, 0, 0), (0, 1, 0), (0, 0, 1)]
    if one['at'] in SLOTS:
        # Only the one has wings, and its other joints are the horse's.
        animals = {'horse': ['horse'], 'pegasus': ['pegasus'], None: ['horse', 'pegasus']}[one.get('only')]
        turns = [joints[animal][SLOTS[one['at']]] for animal in animals]
        if any(abs(p - q) > 1e-3 for t in turns for u, v in zip(t, turns[0]) for p, q in zip(u, v)):
            raise ValueError(f'{armour} {one["vfx"]}: {one["at"]} is turned differently on the horse and the pegasus: two rows, please')
        axes_ = turns[0]
    elif one['at'] not in ('ground', 'feet'):
        raise ValueError(f'{armour} {one["vfx"]}: there is no place {one["at"]}')
    place = [dot(axis, (-left, up, ahead)) for axis in axes_]
    return place, quaternion([[dot(axis, column) for axis in axes_] for column in turned(one.get('yaw', 0), one.get('pitch', 0))])


def numbers(place, turn):
    return f'new({", ".join(number(v, "f") for v in place)}), new({", ".join(number(v, "f") for v in turn)})'


def once(armour, one, effects, joints):
    unknown = set(one) - ONCE - {'only'}
    if unknown:
        raise ValueError(f'{armour} {one["vfx"]}: nobody knows {", ".join(sorted(unknown))} of what happens once')
    seconds, when = lasts(effects[one['vfx']]), one['when']
    if seconds is None:
        raise ValueError(f'{armour} {one["vfx"]}: it never ends, and "{when}" happens once')
    if ('feet' == one['at']) != (when == 'step'):
        raise ValueError(f'{armour} {one["vfx"]}: a step is at the feet, and nothing else is')
    say = []
    if when == 'step':
        say.append(f'From = HorseGait.{one.get("from", "walk").capitalize()}')
    if 'size' in one and one['size'] != 1:
        say.append(f'Size = {number(one["size"])}')
    slot = f'Slot.{one["at"]}' if one['at'] in SLOTS else 'null'
    head = f'new("{armour}", "{one["vfx"]}", ArmorMoment.{(HEARD | TOLD)[when]}, {slot}, {numbers(*placed(armour, one, joints))}, {number(seconds)})'
    return f'        {head} {{ {", ".join(say)} }},' if say else f'        {head},'


def row(armour, one, rates, held, joints):
    unknown = set(one) - KNOWN
    if unknown:
        raise ValueError(f'{armour} {one["vfx"]}: nobody knows {", ".join(sorted(unknown))}')
    place, turn = placed(armour, one, joints)
    say = []
    if 'only' in one:
        say.append(f'Wings = {"true" if one["only"] == "pegasus" else "false"}')
    if 'color' in one:
        r, g, b = (int(one['color'][i:i + 2], 16) for i in (1, 3, 5))
        say.append(f'Color = new({r}, {g}, {b})')
    if 'size' in one:
        say.append(f'Size = {number(one["size"])}')
    drives = one.get('drives', 'brightness')
    if drives not in DRIVES:
        raise ValueError(f'{armour} {one["vfx"]}: "drives" is one of {", ".join(DRIVES)}')
    when = one['when']
    if when == 'gait':
        amounts = [one['per_second'][gait] / rates[one['vfx']] for gait in GAITS]
        say.append(f'Gaits = [{", ".join(number(a) for a in amounts)}]')
        drives = 'count'
    elif when == 'breath':
        whole = f', {number(one["gallop"])}' if 'gallop' in one else ''
        say.append(f'Breath = new({number(one["up"])}, {number(one["down"])}, {number(one["from"])}{whole})')
    elif when in ('speed', 'flying'):
        say.append(f'Speed = new({number(one["from"])}, {number(one["full"])})')
    if when == 'flying':
        say.append('Air = true')
    elif one['at'] == 'ground':
        say.append('Air = false')       # what lies on the ground stays there when it takes off
    if one['vfx'] in held:
        say.append('Held = true')
    if when != 'worn' and drives != 'brightness':
        say.append(f'Drives = Drives.{drives.capitalize()}')
    if 'burst' in one:
        amount = one['burst']['count'] / (rates[one['vfx']] * BURST)
        if amount > MOST:
            raise ValueError(f'{armour} {one["vfx"]}: a burst of {one["burst"]["count"]} is more than it can throw ({MOST} times its rate for {BURST} s)')
        say.append(f'Burst = new({number(amount)}, [{", ".join("ArmorMoment." + MOMENTS[m] for m in one["burst"]["on"])}])')
    head = f'new("{armour}", "{one["vfx"]}", Slot.{"Root" if one["at"] == "ground" else one["at"]}, {numbers(place, turn)})'
    return f'        {head} {{ {", ".join(say)} }},' if say else f'        {head},'


def everywhere(one):
    """A row for the wings is two, one for each, and the horse with legs alone has neither."""
    return [{**one, 'at': slot, 'only': 'pegasus'} for slot in WINGS[one['at']]] if one['at'] in WINGS else [one]


def sound(armour, one):
    unknown = set(one) - SOUND
    if unknown:
        raise ValueError(f'{armour} {one["cue"]}: nobody knows {", ".join(sorted(unknown))} of a sound')
    if one.get('loop'):
        if one['when'] != 'speed':
            raise ValueError(f'{armour} {one["cue"]}: a loop goes by the speed')
        return 'loops', f'        new("{armour}", "{one["cue"]}", {number(one["from"])}, {number(one["full"])}),'
    if 'instead_of' in one:
        return 'instead', f'        new("{armour}", "{one["cue"]}", "{one["instead_of"]}"),'
    if one['when'] not in HEARD | TOLD:
        raise ValueError(f'{armour} {one["cue"]}: nobody tells of "{one["when"]}"')
    return ('heard' if one['when'] in HEARD else 'told') + ' sounds', f'        new("{armour}", "{one["cue"]}", ArmorMoment.{(HEARD | TOLD)[one["when"]]}),'


TABLES = [          # the name of each, what it is a table of, and what for
    ('runs', 'ArmorRow', 'Made', 'What runs on a horse in armour. Places and turns are in the axes of the joint.'),
    ('heard', 'ArmorOnce', 'Heard', 'What is seen once, as a clip tells of it: a hoof comes down, the wings beat, it kicks or rears. Each player\'s own game shows it.'),
    ('told', 'ArmorOnce', 'Told', 'What is seen once, at moments the server tells of.'),
    ('heard sounds', 'ArmorSound', 'HeardSounds', 'What sounds as a clip tells of it.'),
    ('told sounds', 'ArmorSound', 'ToldSounds', 'What sounds at moments the server tells of.'),
    ('instead', 'ArmorInstead', 'Instead', 'What sounds in place of a sound that every horse has, whenever that would be heard.'),
    ('loops', 'ArmorLoop', 'Loops', 'What goes on and on, louder with the speed.'),
]


def main(argv=None):
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument('--check', action='store_true', help='only say whether the made file is up to date')
    ask.add_argument('--mod', type=Path, default=ROOT)
    words = ask.parse_args(argv)
    mod = words.mod
    rates, effects, held = {}, {}, set()
    for file in sorted((mod / 'blocks').glob('*.vfx.json')):
        for name, effect in read_json(file)['vfx'].items():
            effects[name] = effect
            rates[name] = sum(p.get('rate', 0) for p in effect.get('particles', []))
            if any(p.get('shader', {}).get('file') == HELD for p in effect.get('particles', [])):
                held.add(name)
    joints = {'horse': axes(mod / 'models/warhorse.glb'), 'pegasus': axes(mod / 'models/pegasus.glb')}
    rows = {table[0]: [] for table in TABLES}
    for file in sorted((mod / 'art/armour').glob('*.effects.json')):
        doc = read_json(file)
        for one in doc['effects']:
            if one['vfx'] not in rates:
                raise ValueError(f'{file.name}: there is no effect {one["vfx"]} in blocks/*.vfx.json')
            if one['when'] not in RUNS and one['when'] not in HEARD | TOLD:
                raise ValueError(f'{file.name}: nobody tells of "{one["when"]}", which {one["vfx"]} waits for')
            for place in everywhere(one):
                if one['when'] in RUNS:
                    rows['runs'].append(row(doc['armour'], place, rates, held, joints))
                else:
                    rows['heard' if one['when'] in HEARD else 'told'].append(once(doc['armour'], place, effects, joints))
        for one in doc.get('sounds', []):
            table, made = sound(doc['armour'], one)
            rows[table].append(made)
    text = '\n'.join(['// SPDX-License-Identifier: MIT', '// Made by art/tools/armor_effects.py from art/armour/*.effects.json: change it there and run it again.',
                      'using Kiln;', '', 'namespace WarHorse;', '', 'internal static class ArmorRows', '{'])
    for name, kind, field, about in TABLES:
        text += '\n'.join(['', f'    /// <summary>{about}</summary>', f'    internal static readonly {kind}[] {field} =', '    [', *rows[name], '    ];', ''])
    text += '}\n'
    path = mod / MADE
    if words.check:
        if not path.exists() or path.read_text(encoding='utf-8') != text:
            sys.exit(f'{MADE} is older than art/armour/*.effects.json: run art/tools/armor_effects.py')
        return
    path.write_text(text, encoding='utf-8')
    print(', '.join(f'{len(rows[name])} {name}' for name, *_ in TABLES))


if __name__ == '__main__':
    main()
