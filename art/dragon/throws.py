# SPDX-License-Identifier: MIT
"""How her blows throw a player's body: copies of the game's own sequences with a push and a fall of our own (content/dragon-throws.json).

  python3 throws.py [--check]

NEAR and FAR. The push is measured in labs 90 and 91 (Kiln 33.32, a bot without gravity) and falls 2 to 12 (Kiln 33.34, with it, beside the throws as they were):
  - along the ground the body goes half as far as the vector is long, however long the push lasts: that only says how it slows down;
  - it goes by the way the body LOOKS, at TWICE the angle of the vector: one at 45 degrees flew to the right, one at 90 straight back, one at 180 ahead. So a copy for a way of 90 degrees has its vector at 45;
  - as long as a push upwards lasts, the game doesn't say that they are on the ground, however long they have lain there. Far throws slid .37 s over it like that. So upwards it is one kick, as in a jump, and gravity (27 m/s2) does the rest;
    on the ground the push along it goes on for a moment more: they slide on their back;
  - where the ground falls away under that slide they don't stand on it either (lab falls-4: near a second in the flying pose). So a second push presses them down, most of all at the end, and the kick is the stronger for it;
  - the longer the push lasts, the longer they slide, on their feet already when they came down over a shoulder (falls-10). So it is over .85 s after it began, about as soon as in the throws as they were.
Eight ways round, near and far; src/Dragon/Hunt/HuntHarm.cs (HuntThrows) knows their order and their guids.
A copy can change what a sequence's events say, not add any. The game's thrown sequence shows one movement from beginning to end, and whoever is thrown flew standing. So the copies are of a daggers' special attack: that one has a leap,
a loop until the ground comes, and room behind it. All that makes it an attack is switched off, and it plays our flight, and on the ground our landing for that way (art/dragon/tumble.py; the states: src/Dragon/Hunt/HuntFalls.cs).
DOWN: copies of the game's heavy hit reaction with our two falls in place. FALLS: the end of a throw without ground under it; it does nothing but take the place of the other one, and the game goes over into falling, swimming or gliding."""
import json, math, sys, uuid
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / 'content/dragon-throws.json'; WAYS = 8
LEAP, HEAVY, THROWN = '8ed80490-d28b-4118-935a-dedd55d2dd4a', 'e9f94ae6-bfef-451e-9f7f-f1e127d38d09', 'b3f3da5f-eb83-4feb-816c-ac5b7d3187fa'
NEAR, FAR = (7, 15.4, .85, 7), (15, 17.2, .85, 8)             # metres far; the kick upwards in m/s, for 1.8 and 2 m; seconds until they have come to rest; how hard they are pressed down (half of it in metres)
# Every time in here, in seconds. In the sequence the ground comes at LANDS at the latest: until it does, the loop just before stands still.
PUSHES, WAITS, LANDS = .1, .45, .6                           # the push begins; from when on the ground ends the flight; the landing begins
DODGES, ACTS, RUNS = 0, .25, .4                              # after the landing: from when on a dodge, an attack, a spell or a guard, and running break off the getting up
GETS_UP = (1.5, 1.62)                                        # how long the landing and the getting up last, near and far (tumble.py)
# In the order of the state's names: what is shown in the air and on the ground.
FLIES, NEARS, LIES, DOWNS = '0f', '0n', '0l', ('0db', '0df')  # HuntFalls.cs; Down: onto the seat from a blow from ahead, onto a knee and the hands from one from behind

MOD, IDS = 'kiln-warhorse', uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77')                                # Kiln's own rule for the ids of what a mod makes
guid = lambda i: f'{0x6d1f7a20 + i:08x}-4b1e-4c5a-9a3d-5e2170d4c811'
state = lambda name: str(uuid.uuid5(IDS, f'{MOD}:state:{name}'))
# An event with the tag of one of the game's giants: nothing we start has it, so the event never comes.
OFF = '4954d94a-94fd-4d4d-b45a-7c3baac00229'
ACT = ['CanTriggerPrimary', 'CanTriggerHeavy', 'CanTriggerSecondary', 'CanTriggerSpecialAbility', 'CanUseTool', 'CanBlock', 'CanUseLongerStunParry']
RUN = ['CanJump', 'CanTriggerGlider', 'CanInteract', 'CanSprint', 'CanSneak', 'CanClimb', 'CanShowHitReaction', 'CanRecharge', 'CanMove', 'CanRotate', 'CanCancel']
n = lambda v: round(v, 3) + 0.0


def off(*events): return {f'events[{e}].requiredEntityTag': OFF for e in events}


def all_of(kind, count, but=()): return [f'{kind}#{i}' for i in range(count) if i not in but]


def thrown(i):
    far, high, lasts, down = (NEAR, FAR)[i // WAYS]; k = i % WAYS; way = k * 360 / WAYS; a = math.radians((way if way <= 180 else way - 360) / 2); e, f = 'events[ImpulseEvent#0].', 'events[ImpulseEvent#1].'
    return dict(guid=guid(i), name=f'warhorse-dragon-throw.{("near", "far")[i // WAYS]}-{way:g}', base=LEAP, fields={
        'length': n(LANDS + GETS_UP[i // WAYS]), 'triggerRequirements.requiredActorStates': [],
        'events[SetAnimationEvent#0].animationName': state(f'{FLIES}{k}'),
        'events[SetAnimationEvent#2].animationName': state(f'{(NEARS, LIES)[i // WAYS]}{k}'), 'events[SetAnimationEvent#2].time': LANDS,
        # Nothing breaks it off in the air: whoever keeps their finger on a key would never see that they fall.
        'events[DisableAbilityEvent#0].mask': ACT + ['CanEvade'] + RUN,
        # In the air the server has to be able to put FALLS in its place, over an edge or in water; on the ground nothing may, for the game's own answer to a deep fall would stand them up. Their own keys don't ask for it.
        'events[DisableAbilityEvent#1].time': LANDS, 'events[DisableAbilityEvent#1].mask': ['CanExternallyAbortSequence'],
        'events[EnableAbilityEvent#0].time': n(LANDS + DODGES), 'events[EnableAbilityEvent#0].mask': ['CanEvade'],
        'events[EnableAbilityEvent#1].time': n(LANDS + ACTS), 'events[EnableAbilityEvent#1].mask': ACT,
        'events[EnableAbilityEvent#2].time': n(LANDS + RUNS), 'events[EnableAbilityEvent#2].mask': RUN + ['CanExternallyAbortSequence'],
        'events[LerpMovementFactorEvent#0].desiredMovementFactors.forward': 1, 'events[LerpMovementFactorEvent#0].desiredMovementFactors.backward': 1, 'events[LerpMovementFactorEvent#0].desiredMovementFactors.lateral': 1,
        e + 'orientedImpulse.z': 0, e + 'uprightImpulse.x': n(2 * far * math.sin(a)), e + 'uprightImpulse.y': 0, e + 'uprightImpulse.z': n(2 * far * math.cos(a)),
        e + 'impulseType': 'FadeOut', e + 'time': PUSHES, e + 'duration': lasts, 'events[SetStateEvent#0].time': PUSHES,
        f + 'orientedImpulse.z': 0, f + 'uprightImpulse.y': -down, f + 'impulseType': 'S_Curve', f + 'time': PUSHES, f + 'duration': lasts,
        'events[ApplyImpulseEvent#0].uprightImpulse.y': high, 'events[ApplyImpulseEvent#0].time': PUSHES,
        'events[LoopEvent#0].time': WAITS, 'events[LoopEvent#0].duration': n(LANDS - WAITS),
        # The dust of a hard landing, a jolt, and the sound of a player whom a fall hurts (the game's own; one of the attack's sounds stands at that very moment).
        f'events[{THUD}].time': LANDS, f'events[{THUD}].sound': '75d3d31b-90d6-4c45-b4b9-02f1cc9c30b3',
        'events[EnvironmentEffectNotifierEvent#0].time': LANDS, 'events[CameraShakeEvent#0].time': LANDS, 'events[CameraShakeEvent#0].trauma': (.25, .4)[i // WAYS],
        **off(*ATTACKS)})


THUD = 'SfxNotifierEvent#9'
ATTACKS = ['RotationLerpEvent#0', 'SetAnimationEvent#1', 'LerpMovementFactorEvent#1', 'LerpMovementFactorEvent#2', 'PayUsageCost#0', 'NotifierEvent#0', 'JumpEvent#0',
           'ClearStateEvent#0', 'RootMotionScaleModifierEvent#0', 'AvoidHolesEvent#0', 'ApplyBuffEvent#0', 'CleanseBuffEvent#0', *all_of('VfxNotifierEvent', 3), *all_of('SfxNotifierEvent', 12, but=(9,)), *all_of('AdaptiveTriggerEffectEvent', 2),
           *all_of('RootMotionWarpEvent', 2), *all_of('SetGravityEvent', 2), *all_of('SpawnImpact', 2), *all_of('SetActionOportunity', 2)]


def down(i):
    """The heavy hit reaction as it is, 1.6 s and a dodge from .03 s on, with our movement for its three, one for each way of standing, two of which go on with others later. Those would stand them up again out of our fall (lab falls-2): only one is left, and it asks for no tag."""
    return dict(guid=guid(2 * WAYS + i), name=f'warhorse-dragon-throw.down-{("back", "front")[i]}', base=HEAVY, fields={
        'events[SetAnimationEvent#1].requiredEntityTag': 'none', 'events[SetAnimationEvent#1].animationName': state(DOWNS[i]), **off(*all_of('SetAnimationEvent', 7, but=(1,)))})


ENDS = {'length': .05, 'events[DisableAbilityEvent#0].mask': [], **off('SetAnimationEvent#0')}


def falls():
    return dict(guid=guid(2 * WAYS + 2), name='warhorse-dragon-throw.falls', base=THROWN, fields=ENDS)


made = [one(i) for one, many in ((thrown, 2 * WAYS), (down, 2)) for i in range(many)] + [falls()]
# The attack has a second half for whoever begins it in the air. Somebody can be thrown there, too, and shall be thrown like all others.
never = {f'{one["name"]}#1': {'triggerRequirements.forbiddenActorStates': ['Jumping', 'Falling']} for one in made if one['base'] == LEAP}
# It has a half of its own for whoever is in water, too. As the game has it, they would hang there as if they still fell, for seconds (lab falls-6).
never['warhorse-dragon-throw.falls#1'] = {**ENDS, **off('ClearStateEvent#0', 'LoopEvent#0')}
text = json.dumps(dict(format=1, sequences=dict(add=made, **never)), indent=1) + '\n'
if '--check' in sys.argv: sys.exit(0 if OUT.exists() and OUT.read_text() == text else f'{OUT} is not what throws.py writes')
OUT.write_text(text); print(OUT, len(made))
