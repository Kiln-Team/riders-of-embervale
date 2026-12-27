# SPDX-License-Identifier: MIT
"""Finds the war horse this pegasus is made from: its finished model, textures, scripts. In the mod that is the mod itself; HORSE=<path> names another checkout or export."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE)); HORSE = os.environ.get('HORSE', ROOT); MODELS = os.path.join(ROOT, 'models'); TEX = os.path.join(MODELS, 'textures'); HTEX = os.path.join(HORSE, 'models', 'textures')


def picture(name):
    """A finished picture in full quality: from art/full, where art/tools/round_looks.py puts it when it rounds the one that ships."""
    return next((p for p in (os.path.join(d, name + '.png') for d in (os.path.join(ROOT, 'art', 'full', 'models', 'textures'), TEX, os.path.join(HORSE, 'art', 'full', 'models', 'textures'))) if os.path.exists(p)), os.path.join(HTEX, name + '.png'))


def scripts(*sub):
    """Put the horse's own scripts on the path: scripts('model', 'anim')."""
    sys.dont_write_bytecode = True
    for s in sub:
        p = os.path.join(HORSE, 'art', s)
        if p not in sys.path:
            sys.path.append(p)


def flat_legs(names):
    """The pegasus's models and clips are made from the horse as it was before its legs were made for the game's foot solver (README.md, "Which horse it is made from"). From a later one they would come out as others, and unlike its cooked skeleton."""
    if any('_sole_' in n for n in names):
        sys.exit(f'{HORSE}: this horse has legs for the foot solver. Set HORSE to an export of cfb1987, as art/pegasus/README.md says.')
    return names
