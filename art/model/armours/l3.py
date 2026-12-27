"""The Hushblade, legendary, for thieves: a magpie the size of a horse has robbed a coronation and wears the king's mantle inside out so that nobody notices. See out/armour/L3/NOTES.md."""
import sys

import numpy as np

import forge as f
import hair
import tack
import wild_hair
from armours import l3_cloak, l3_head, l3_loot, l3_wings
from armours.l3_lib import *

MANE = 'none'                                              # the hood lies over it
FULL = True                                                # the leather hides haunch and shoulder
PX = {'soft': 2048}
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/l3_main', normal='armour/l3_main_n', orm='armour/l3_main_orm'),
                'AR_Fine': dict(kind='opaque', albedo='armour/l3_fine', normal='armour/l3_fine_n', orm='armour/l3_fine_orm', glow='armour/l3_fine_glow', strength=1.6),
                'AR_Soft': dict(kind='dithered', albedo='armour/l3_soft', normal='armour/l3_soft_n', orm='armour/l3_soft_orm'),
                'WH_Steel': dict(albedo='metal_albedo', tint='#56627c', orm='metal_orm', normal='metal_normal'), 'WH_Leather': dict(albedo='leather_albedo', tint='#5a5454', orm='leather_orm', normal='leather_normal'),
                'WH_Feather': dict(albedo='armour/l3_feather'),          # the wings, dyed into a magpie's
                'WH_Hair': 'black'}}                                      # and the tail: white hair would show through the wedge of plumes over it
# the dark lantern at the left hip: the only light it carries, and it falls on what it has stolen
LIGHTS = [dict(at='spine_003', offset=(.565, -.66, .10), colour='#8dff2e', radius=1.9, brightness=.015)]          # dim: a white belly shows it by day too. In the game it is l3-lantern in blocks/legend-l3.vfx.json
DRAFT = False


def build(T, K, S):
    sys.stdout.reconfigure(line_buffering=True)          # so an error stands at the end of the log, where the kit looks for it
    f.pack = pack; wild_hair.forelock = lambda *a, **k: None          # it lies under the hood
    hood = l3_head.Hood(T); got = {}
    for name, make in (('mask', lambda: l3_head.mask(T)), ('beak', l3_head.beak), ('lower_beak', lambda: l3_head.lower_beak(T)), ('brow', lambda: l3_head.brow(T)), ('hood', hood.make), ('tail', lambda: hood.tail(l3_head.crown)), ('collar', lambda: l3_cloak.collar(T)), ('crest', lambda: l3_head.crest(T, hood)),
                       ('jack', lambda: l3_cloak.jack(T)), ('mantle', lambda: l3_cloak.mantle(T)), ('train', l3_cloak.train), ('bandolier', lambda: l3_loot.bandolier(got['mantle'])), ('office', lambda: l3_loot.office(got['mantle'])), ('bunch', lambda: l3_loot.bunch(got['jack'])), ('sack', l3_loot.sack), ('poster', lambda: l3_loot.poster(got['mantle'])),
                       ('hooves', l3_loot.hooves), ('smoke', lambda: l3_loot.smoke(got['mantle'], l3_cloak.hem))):
        draft(name, make, got)
    if f.LOD[0] > .9 and got.get('bunch') is not None:
        print('LAMP', np.round(got['bunch'], 3).tolist())


def draft(name, make, got):
    """While the shapes are still being found: a piece that fails says so and the others are built all the same. DRAFT = False: it stops, as it should."""
    n = len(f.PARTS)
    try:
        got[name] = make(); print('TRI', round(f.LOD[0], 2), name, ' '.join(f"{q.name}:{q.mat[3:]}:{sum(len(x) - 2 for x in q.F) * (2 if q.mirror else 1)}" for q in f.PARTS[n:]))
    except Exception:
        if not DRAFT:
            raise
        import traceback
        print('FAILED PIECE', name, '|', ' | '.join(x.strip()[:300] for x in traceback.format_exc().splitlines()[-6:])); del f.PARTS[n:]


def build_wings(T, K, S, W):
    draft('wings', lambda: l3_wings.build(T, K, S, W), {})
