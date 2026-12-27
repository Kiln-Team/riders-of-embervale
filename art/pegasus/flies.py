# SPDX-License-Identifier: MIT
"""python3 flies.py on | off: whether Kiln gives the pegasus a body that can fly.

Kiln knows how from 0.2.0-dev.33.28 on. An older one refuses the two entries below, and with them the whole creature, so they stay out until the mod asks for 33.28. Nothing has to be cooked again for the change: what the entries need
from the cook is in the files either way (Kiln 33.28 writes it). make_blocks.py keeps what is set."""
import hashlib
import json
import os
import sys

import horsekit

ANIMATION, CREATURE = f'{horsekit.ROOT}/blocks/pegasus.animations.json', f'{horsekit.ROOT}/blocks/creatures.json'
REPORTS = [f'{horsekit.ROOT}/assets/cooked/cook-report{tool}.json' for tool in ('', '.animcook')]          # the models' and the clips'
ROLES = {'grounded': 'Idle', 'looks': 'mod'}                       # the mod shows every look itself, on the ground and in the air
FLIGHT = {'startsFlying': False, 'fallsWhenHit': False}            # it stands where it appears, and no hit throws it out of the sky
read = lambda p: json.load(open(p, encoding='utf-8'))


def write(p, d):
    """The file, and its hash in the cook's reports: the cook makes the same of it with and without those entries. Only if it was right before: files that really have to be cooked again still show."""
    name, digest = f'../blocks/{os.path.basename(p)}', lambda: hashlib.sha256(open(p, 'rb').read()).hexdigest()
    reports = {f: read(f) for f in REPORTS}; right = {f for f, r in reports.items() if r['sources'].get(name) == digest()}
    open(p, 'w', encoding='utf-8').write(json.dumps(d, indent=2, ensure_ascii=False) + '\n')
    for f, report in reports.items():
        if f in right:
            report['sources'][name] = digest(); open(f, 'w', encoding='utf-8').write(json.dumps(report, indent=2) + '\n')
        else:
            print(f'{name}: not what was cooked, before this already ({os.path.basename(f)})')


def now():
    return os.path.exists(ANIMATION) and 'flightRoles' in read(ANIMATION)['animations']['pegasus-moves']


def turn(on):
    a, c = read(ANIMATION), read(CREATURE); moves, ai = a['animations']['pegasus-moves'], c['creatures']['war-horse-pegasus']['ai']; moves.pop('flightRoles', None); ai.pop('flight', None)
    if on:
        moves['flightRoles'], ai['flight'] = ROLES, FLIGHT
    write(ANIMATION, a); write(CREATURE, c)


if __name__ == '__main__':
    if sys.argv[1:] not in (['on'], ['off']):
        sys.exit(__doc__)
    turn(sys.argv[1] == 'on'); print('the pegasus', 'flies: needs Kiln 0.2.0-dev.33.28' if now() else 'stays on the ground')
