#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Where one can hit her: boxes that hang on her joints and follow her in every pose. The game has only two upright capsules for a creature's own body, and of those a shot at
her neck, a wing or her tail passes everything.

  targets.py            writes content/dragon-targets.json (one template for each joint), src/Dragon/DragonTargets.Made.cs (the same for the code) and the slots in blocks/dragon.bodies.json
  targets.py --check    says whether they are as this file would make them
  out/dragon/fight/targets/cover.py      how much of her outline they catch, from 10 to 40 m, in which pose

A box: its middle and its half size in metres in the joint's own axes as they are in models/dragon.glb: x along the bone, y up through her back, z to the side. The game has x the other way round
and has her at DragonNumbers.MadeAt times that size (size.py): both is done here. Boxes of a joint on her left are there for her right too, with z the other way round. The game has 20 slots without a name of their own, and all of them are taken now."""
import json, sys, uuid
from pathlib import Path
from size import made_at

ROOT = Path(__file__).resolve().parents[2]
CONTENT, CODE, BODY = ROOT / 'content/dragon-targets.json', ROOT / 'src/Dragon/DragonTargets.Made.cs', ROOT / 'blocks/dragon.bodies.json'
BASE, FLESH = 'Enemy_Collider_Fogger_Soldier_Chest_and_Weakspot', 'Enemy_Weakspot_Vukah_Melee_Head'
SPACE = uuid.UUID('b1f2c6a8-52c4-4f0a-9f35-3a1f0c6d7e21')
# The rider's place and the mouth the fire comes out of have a slot of their own; the rest of them carry targets.
KEPT = {'Generic00': 'neck_005', 'Generic01': 'mouth_fire'}


def steps(xs, gaps, back=.3, half=.3):
    """Boxes along a finger, each as wide as the skin is there to the next finger: between folded and spread, for the same box has to do for both."""
    return [(((a + b) / 2, 0, (back - w) / 2), ((b - a) / 2, half, (w + back) / 2)) for (a, b), w in zip(zip(xs, xs[1:]), gaps)]


# slot (for her left; the other one after it is for her right), joint, part, how much a hit there counts, boxes
# Her head and her throat are worth aiming at: at level 42 one arrow takes a third of what one stroke of a sword does (lab 50), and only a shot gets there while she stands.
TARGETS = [
    (('Head',), 'head', 'Head', 2.5, [((.55, .05, 0), (1.75, .6, .65)), ((-.9, .4, 0), (.85, .6, .6))]),
    (('Generic02',), 'neck_011', 'Neck', 2, [((-.1, .15, 0), (.9, .8, .5))]),
    (('Generic03',), 'neck_008', 'Neck', 1, [((-.2, .05, 0), (.9, .9, .62))]),
    (('Generic00',), 'neck_005', 'Neck', 1, [((-.1, -.05, 0), (.9, 1.1, .85))]),
    (('Generic04',), 'neck_002', 'Neck', 1, [((-.41, -.26, 0), (1.43, 1.22, .96))]),
    (('Chest',), 'spine_004', 'Breast', 1, [((.72, -.62, 0), (.92, 1.56, 1.64)), ((-.31, .3, 0), (2.33, 1.06, .27))]),
    # and beside her hips the skin of her wings, where it comes back to her body: seen only when they are spread
    (('Pelvis',), 'pelvis', 'Belly', 1, [((3.01, .01, 0), (2.04, 1.17, 1.23)), ((3.12, .24, 0), (1.03, .72, 2.59)), ((.6, .35, 2.9), (2.2, .4, 2)), ((.6, .35, -2.9), (2.2, .4, 2))]),
    # Fitted to the new legs by art/dragon/legs/full/hitfit.py: from 24 sides in eleven poses they catch 90 percent of a leg's outline (the old ones 78 of the old legs'), and a good quarter of them lies beside it (was a half).
    # The first box of the thigh is its middle: the marker and the aim sit there.
    (('KneeL', 'KneeR'), 'thigh_L', 'Leg', 1, [((.49, .05, 0), (.31, .58, .81)), ((.51, .49, -.21), (.65, .53, .12))]),
    (('FootL', 'FootR'), 'lower_leg_L', 'Leg', 1, [((.29, -.21, 0), (.85, .58, .5)), ((1.27, .82, .25), (.59, 1.02, .62)), ((2.22, .39, -.02), (.37, .24, .41))]),
    (('Generic05',), 'tail_002', 'Tail', 1, [((-.57, .06, 0), (1.78, .7, .87)), ((.23, 1.02, 0), (2.21, .45, .25))]),
    (('Generic06',), 'tail_005', 'Tail', 1, [((.15, .1, 0), (.99, .59, .55))]),
    (('Generic07',), 'tail_008', 'Tail', 1, [((.4, .1, 0), (1.2, .5, .42))]),
    (('Generic08',), 'tail_011', 'Tail', 1, [((.4, .1, 0), (1.2, .42, .35))]),
    (('Generic09',), 'tail_015', 'Tail', 1, [((.6, 0, 0), (1.8, .3, 1.0))]),
    (('ArmL', 'Block'), 'wing_arm_L', 'Arm', 1, [((1.6, .1, -.1), (1.7, .5, .6))]),
    (('HandL', 'HandR'), 'wing_forearm_L', 'Arm', 1, [((2.2, .08, .2), (2.3, .4, .55))]),
    (('FootRL', 'FootRR'), 'wing_finger1_2_L', 'Wing', .8, steps((-5.2, -2.5, 0, 2.3, 4.7), (.5, 1, 1.4, 2))),
    (('HandPalmL', 'HandPalmR'), 'wing_finger1_3_L', 'Wing', .8, steps((0, 2.1, 4.2, 7.8), (2.3, 2.6, 2.8))),
    (('Generic10', 'Generic11'), 'wing_finger2_2_L', 'Wing', .8, steps((-4.6, -2.3, 0, 2, 4.1), (.5, 1, 1.4, 1.8))),
    (('Generic12', 'Generic13'), 'wing_finger2_3_L', 'Wing', .8, steps((0, 1.8, 3.7, 7), (2.2, 2.4, 2.4))),
    (('Generic14', 'Generic15'), 'wing_finger3_2_L', 'Wing', .8, steps((-3.8, -1.9, 0, 1.7, 3.4), (.5, 1, 1.4, 1.8))),
    (('Generic16', 'Generic17'), 'wing_finger3_3_L', 'Wing', .8, steps((0, 1.5, 3, 5.4), (2, 2, 1.4))),
    # The last finger and the widest skin, from there to her flank. Without it 41 of the 51 shots that passed through her in flight went through here (lab run 5, 24 December); folded on the ground it adds nothing.
    (('Generic18', 'Generic19'), 'wing_finger4_2_L', 'Wing', .8, steps((-2.8, -1.2, .5, 2.5, 5), (2, 3.4, 4.4, 5.2))),
]
# What a player's controller may be drawn to and a swing may turn towards: not the skin of a wing that is spread over everything.
DRAWS = {'Head', 'Neck', 'Breast', 'Belly', 'Leg'}
# Tab goes between these: head, throat, breast, wings, thighs, tail. The rest of her takes hits and no lock; her trunk takes none either (blocks/dragon.json), so Tab doesn't stick
# to her middle. What makes one lockable is the game's own on a boss: the marker sits on the part, and the aim goes there.
LOCKS = {'head', 'neck_011', 'spine_004', 'wing_forearm_L', 'wing_forearm_R', 'thigh_L', 'thigh_R', 'tail_008'}
LOCKABLE = 'Enemy_Collider_Boss_FogDragon_TargetPoint'
# From the joint to the middle of the part: where the aim goes and where the marker is drawn.
AT = ('TargetingTransform.offset.localOffset', 'UiOffsets.healthBarOffset.localOffset', 'UiOffsets.interactionPromptOffset.localOffset')
MODES = ('defaultMode', 'sitting', 'lying', 'evading', 'climbingWall', 'death', 'invisible', 'swimming', 'divingAlive', 'divingDeath', 'flying')


def rows():
    by = made_at(ROOT)
    for slots, joint, part, counts, boxes in TARGETS:
        for nth, slot in enumerate(slots):
            name = joint[:-2] + '_R' if nth else joint
            side = -1 if nth else 1
            # the game's joints have x the other way round
            yield slot, name, part, counts, [((-m[0] * by + 0.0, m[1] * by + 0.0, side * m[2] * by + 0.0), tuple(x * by for x in h)) for m, h in boxes]


def r(x):
    return round(x, 4) + 0.0


def guid(joint):
    return str(uuid.uuid5(SPACE, joint))


def template(joint, part, boxes):
    at = 'ColliderResourceComponent.colliders[0]'
    shapes = len(boxes) + 1
    first, _ = boxes[0]
    f = {f'{at}.dataArray[0].shape.radius': .15, f'{at}.dataArray[0].shape.length': .1, **{f'{at}.dataArray[0].offset.{a}': r(v) for a, v in zip('xyz', first)}}
    for i, (m, h) in enumerate(boxes, 1):
        # A shape that is added begins as nothing but zeros.
        box = f'{at}.dataArray[{i}]'
        f |= {f'{box}.flags.isA': ['Combat'], f'{box}.enabled': True, f'{box}.orientation.w': 1, f'{box}.materialFeedbackId.value': 2508009118, f'{box}.propMaterialHash.value': 3036166657}
        f |= {f'{box}.colliderModeSetup.{mode}': True for mode in MODES}
        f |= {f'{box}.offset.{a}': r(v) for a, v in zip('xyz', m)} | {f'{box}.shape.halfSize.{a}': r(v) for a, v in zip('xyz', h)}
    f |= {f'{at}.joltObjects[0].shapeIndexList[{i}]': i for i in range(shapes)}
    f['CombatFlags.canBeBackstabbed'] = False
    f['ServerTarget.canBeTargetedByNonPlayers'] = False
    if part not in DRAWS: f |= {'ServerTarget.supportsAimSnap': False, 'ServerTarget.supportsStickyAim': False, 'ServerTarget.supportsMeleeSoftLock': False}
    copies = {'CollisionFeedbackMaterialComponent': FLESH}
    if joint in LOCKS:
        copies |= dict.fromkeys(('HardLockTarget', 'PlayerCombatTarget', 'TargetingTransform', 'UiOffsets'), LOCKABLE)
        # The ray that asks whether it can be seen leaves out her whole body: a wing behind her own trunk can be locked too.
        f |= {'ServerTarget.hardLockTarget': True, 'ServerTarget.targetImportance': 'VeryHigh', 'ServerTarget.iterateHierarchyForLoS': True}
        f |= {f'{of}.{a}': r(v) for of in AT for a, v in zip('xyz', first)}
    # The game keeps a shape by this number: another shape needs another number.
    f[f'{at}.joltObjects[0].hash.value'] = uuid.uuid5(SPACE, json.dumps([joint, boxes])).int & 0x7fffffff | 1
    return {'guid': guid(joint), 'name': f'kiln-warhorse.dragon-target.{joint}', 'base': BASE, 'copyComponents': copies,
            'growArrays': {f'{at}.dataArray': {'count': shapes, 'type': 'BoxColliderData'}, f'{at}.joltObjects[0].shapeIndexList': shapes}, 'fields': f}


def content():
    head = ('// Where one can hit a dragon: one invisible target for each of her joints, made by art/dragon/targets.py out of the numbers there. The game gives a creature two upright capsules,\n'
            '// and what flies at her neck, a wing or her tail passes them. Never change a guid.\n')
    return head + json.dumps({'format': 1, 'templates': {'add': [template(j, p, b) for _, j, p, _, b in rows()]}}, indent=1) + '\n'


def code():
    n = lambda x: f'{r(x):g}f'.replace('-0f', '0f') if r(x) != 0 else '0'
    v = lambda t: f'new({", ".join(n(x) for x in t)})'
    lines = [f'        new("{s}", "{j}", new("{guid(j)}"), DragonLimb.{p}, {c:g}, [{", ".join(f"({v(m)}, {v(h)})" for m, h in b)}]),' for s, j, p, c, b in rows()]
    return '\n'.join(['// SPDX-License-Identifier: MIT', '// Made by art/dragon/targets.py: change it there.', 'namespace WarHorse;', '', 'internal static partial class DragonTargets', '{',
                      '    internal static readonly LimbTarget[] All =', '    [', *lines, '    ];', '}', ''])


def body():
    text = BODY.read_text(encoding='utf-8')
    d = json.loads(text)
    slots = {**KEPT, **{s: j for s, j, *_ in rows()}}
    d['bodies']['dragon-a-body']['slots'] = dict(sorted(slots.items(), key=lambda s: (s[0].startswith('Generic'), s[0])))
    return json.dumps(d, indent=2, ensure_ascii=False) + '\n'


def main():
    slots = [s for s, *_ in rows()]
    joints = [j for _, j, *_ in rows()]
    assert len(set(slots)) == len(slots) and len(set(joints)) == len(joints)
    assert all(KEPT.get(s, j) == j for s, j, *_ in rows())
    made = {CONTENT: content(), CODE: code(), BODY: body()}
    old = [f for f, text in made.items() if not f.exists() or f.read_text(encoding='utf-8') != text]
    if '--check' in sys.argv:
        print('as made' if not old else 'not as made: ' + ', '.join(str(f.relative_to(ROOT)) for f in old))
        sys.exit(1 if old else 0)
    for f in old: f.write_text(made[f], encoding='utf-8')
    print(len(slots), 'targets,', sum(len(b) for *_, b in rows()), 'boxes; written:', ', '.join(str(f.relative_to(ROOT)) for f in old) or 'nothing new')


if __name__ == '__main__': main()
