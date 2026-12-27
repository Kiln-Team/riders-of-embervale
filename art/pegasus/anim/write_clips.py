# SPDX-License-Identifier: MIT
"""python3 write_clips.py ground: models/pegasus-ground-clips.glb, the horse's clips with wings on.
python3 write_clips.py air: models/pegasus-air-clips.glb, every clip of the flight, and models/flight.json, the numbers for the graph (art/anim/turn_graph.py), the recipe (art/anim/write_recipe.py) and the mod (src/AirLooks.cs).
python3 write_clips.py wild: models/pegasus-wild-clips.glb, what one does that runs wild, and under its first rider (unbroken.py; fling.py in the air), and models/pegasus-wild.json, the numbers of what it alone can do in the air.
python3 write_clips.py numbers: models/flight.json alone. The files hold skeleton and clips, no mesh, written and read back by the horse's own code.
PEGASUS_SKELETON: a copy of models/pegasus.glb after art/anim/armour_joints.py --off, for that script puts the armours' joints into the finished clips itself."""
import importlib.util
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import fly
import crash
import fling
import water
import ground
import knees
import link
import stand
import steer
import stroke
import swoop
import unbroken

R, MODELS = fly.R, fly.horsekit.MODELS
SKELETON = os.environ.get('PEGASUS_SKELETON', os.path.join(MODELS, 'pegasus.glb'))
HOLD = .5                                                          # seconds the landed animal stands on at the end of its clip
spec = importlib.util.spec_from_file_location('horse_write_clips', os.path.join(fly.horsekit.HORSE, 'art', 'anim', 'write_clips.py')); horse = importlib.util.module_from_spec(spec); spec.loader.exec_module(horse)


class Kept:
    """A clip from the scratch folder in the shape the horse's writer reads."""
    loop, steps, moments, stride, speed = True, (), (), None, (0, 0, 0)

    def __init__(self, name, J, M):
        self.name, self.frames, self.seconds = name, [dict(zip(J, m)) for m in M], (len(M) - 1) / fly.FPS


def angles(M):
    """Nose up and roll to the right, degrees, of a tilt."""
    f, l = M[:3, 2], M[:3, 0]; return math.degrees(math.asin(np.clip(f[1], -1, 1))), math.degrees(math.atan2(l[1], M[1, 1]))


def numbers(C):
    at = lambda W, a, b: max(np.arange(a, b, .001), key=W); states = {}
    for s, (_, T, X, Y) in fly.STATES.items():
        n = fly.names(s); beats = fly.BEATS.get(s, 0); clips = {}
        for (x, y), c in n.items():
            a = np.array([angles(m) for m in C[c][2]]); clips[c] = dict(turn=x, climb=y, noseUp=round(float(a[:, 0].mean()), 1), rollRight=round(float(a[:, 1].mean()), 1), wander=round(float(np.abs(a - a.mean(0)).max()), 1))
            assert abs(clips[c]['rollRight'] - x * steer.BANK[s]) < 1.5, (c, clips[c])
        states[s] = dict(when=steer.WHEN[s], seconds=T, blendIn=steer.FADE[s], bankAtTurn1=steer.BANK[s], clips=clips, **(dict(beats=beats, beatSeconds=T / beats, leaveBetween=list(steer.LEAVE)) if beats else {}))
    return dict(comment='Made by art/pegasus/anim/write_clips.py. turn: -1 left, 1 right. climb: -1 dive, 1 climb. Degrees, seconds, metres; places in the game\'s axes from the entity\'s origin (x right, y up, z forward).',
                states=states,
                steering=dict(comment='Each step of dt seconds, for the wanted turn, and for the wanted nose angle in degrees: rein += dt * reinPerSecond * (wanted - rein); speed += dt * (s * s * (rein - value) - 2 * s * speed); value += dt * speed, with s = spring. '
                                      'climb is the nose angle divided by noseUpAtClimb1 or noseDownAtClimbMinus1, and that division comes last. turn = atan(speed * turn rate / 9.81) / bankAtTurn1.',
                              reinPerSecond=steer.REIN, spring=steer.SPRING, noseUpAtClimb1=fly.PITCH[1], noseDownAtClimbMinus1=fly.PITCH[-1]),
                hover=dict(comment='In hover the two numbers mean something else: turn is the turn rate and climb the climbing speed, divided by these. Steer them with the same springs.', **steer.HOVER),
                blendCurve=dict(comment='How a state fades in. Kiln cooks Linear, a corner at both ends of every fade; the engine knows this one. It could be set in the cooked graph; nobody has seen it work in the game. With the links nothing depends on it.', soft='SmoothStep'),
                rider=dict(comment='Give each of the rider\'s poses this blendIn (PlayerAnimStates.DefinePose); Kiln\'s own .15 throws the head about.', blendIn=steer.SEAT),
                beat=dict(comment='Parts of one beat, 0 to 1. A flapping loop starts at 0: wings level, going up. Leave it only inside leaveBetween, except to brake; enter it at any time.', top=stroke.TOP, level=.5, bottom=stroke.BOTTOM, push=[round(stroke.TOP + .06, 3), round(stroke.BOTTOM - .04, 3)],
                          bodyLowest=round(float(at(lambda p: -stroke.HEAVE(p), .2, .7)), 2), bodyHighest=round(float(at(stroke.HEAVE, .6, 1.2)) % 1, 2)),
                tilt=dict(comment='The clips are level and root stands still. The mod orders the lean with FlightVelocity.Attitude: noseUp and rollRight of the clips, mixed by turn and climb as the graph mixes the clips, and over blendIn from one state to the next. In a link they go from the clip it comes from to the one it leads to with leanAt. '
                                  'The body turns about its feet, the animal should turn about the pivot: move the body by (pivot - turned pivot) with y = 0, so add the change of that to the velocity. The rider\'s place turns with the body and needs nothing. takeoff, landing, takeoff_run and touchdown_run carry their lean themselves: order none there, and go from one to the other over blendIn.', pivot=horse.game(R.PIVOT), order='heading, then nose, then roll, as Kiln has it'))


TWICE = dict(surge_again='surge_up', hit_air_again='hit_air')                               # another state with the very same clips


def links():
    """The looks between two ways of beating."""
    out = dict(comment='Played once on the way from one flapping look into another, or Kiln\'s straight fade throws the head about. Each begins with `turn` and `climb` like the state it comes from and ends like the one it leads to. Leave the old state inside its leaveBetween, show the link, and show the next look goOverAt seconds later; one beat more is in the clip, so being late does no harm. '
                       'rein_in may begin at any time. Out of hover into flap_hard: hover_off, then harder, then flap_hard. To brake or glide the mod may leave a link at any time. tuck and unfurl lead from the glide into the fast dive and back; they may begin at any time, and be left at any time. surge_up is one strong beat upward for a key: out of any look in the air, at any time; the wings press .13 seconds after it began. surge_again is the same once more under another name: '
                       'a look that is already shown can\'t begin again, so two such beats one after the other are the one and then the other, .84 seconds apart at least. leanIn: go over into its lean in so many seconds, not in blendIn. leap_fly goes on from the horse\'s own leap .2 seconds after that began, or from the gallop. hit_air is a blow taken in the air, out of any look with open wings, at any time; hit_air_again is the same once more under another name. water_off goes on from the horse\'s swimming: the first strong beat out of deep water, `LATE` = .05 seconds later than in surge_up.')
    for s, q in link.LINKS.items():
        t, p, w, over = link.course(s); next_link = next((n for n, x in link.LINKS.items() if 'beats' in q and 'asked' not in x and x['a'] == q['b'] and x['b'] != q['a']), None)
        out[s] = {'from': q['a'], 'into': q['b'], 'seconds': round(float(t[-1]), 4), 'blendIn': steer.FADE[s], **({'leanIn': steer.LEAN[s]} if s in steer.LEAN else {}), 'goOverAt': round(over, 4), **({'beatAtStart': link.START} if q['a'] in fly.BEATS else {}), 'bankAtTurn1': steer.BANK[s], 'leanAt': [[round(float(t[i]), 2), round(float(w[i]), 3)] for i in range(0, len(t), 6)], 'clips': {n: dict(turn=x, climb=y) for (x, y), n in link.names(s).items()}, **({'goOverInto': {next_link: round(link.leave(s, next_link), 4)}} if next_link else {})}
    return out | {n: dict(out[s]) for n, s in TWICE.items()}


def lean(nose, roll):
    """The turn of the whole animal the mod orders (FlightVelocity.Attitude): nose up and roll to the right in degrees, about the pivot, whose height sinks with it."""
    M = R.about(R.PIVOT, R.euler(nose, 0., roll)); M[1, 3] = 0.; return M


def level(C, states):
    """The clips as the game gets them: `root` stands still. The player's place follows the body and no joint, and a clip with root motion would make the body ignore the orders of its flight. In the air the mean lean of the clip is taken out,
    for the mod to order it; what is left of it, up to 3 degrees of rocking, goes into the other joints and turns about the saddle. Near the ground no lean can be ordered: there all of it goes into the joints, as the horse has it."""
    out = {}; of = lambda s, x, y: next(c for c in states[s]['clips'].values() if (c['turn'], c['climb']) == (x, y))
    for n, (J, M, *rest) in C.items():
        k = J.index('root'); W = M.copy(); W[:, k] = np.eye(4)
        if n in fly.CLIPS:
            c = states[fly.CLIPS[n][0]]['clips'][n]; T = np.broadcast_to(lean(c['noseUp'], c['rollRight']), (len(M), 4, 4))
        elif n in link.CLIPS:
            s, x, y = link.CLIPS[n]; q = link.LINKS[s]; a, b = (of(q[e], *link.under(q[e], x, y)) if q[e] in states else dict(noseUp=0., rollRight=0.) for e in 'ab'); T = np.stack([lean(*((1 - w) * a[e] + w * b[e] for e in ('noseUp', 'rollRight'))) for w in link.course(s)[2]])
        else:
            T = None
        if T is not None:
            W = np.linalg.inv(T)[:, None] @ M; W[:, k] = np.eye(4); back = T[:, None] @ W; o = [i for i in range(len(J)) if i != k]; assert np.abs(back[:, o] - M[:, o]).max() < 1e-9, n
            left = np.linalg.inv(T) @ M[:, k]; d = float(np.degrees(np.arccos(np.clip((np.trace(left[:, :3, :3], axis1=1, axis2=2) - 1) / 2, -1, 1))).max()); assert d < 3, (n, 'the lean of this clip changes too much to be ordered as one', d)
        if n == 'landing':                                         # stands on for half a second: a mod that is a step late must not show the start again
            W = np.concatenate([W, np.repeat(W[-1:], round(HOLD * fly.FPS), 0)])
        out[n] = (J, W)
    return out


def moves(rig):
    """From and to the ground: how the mod has to move the body under these clips, and when it goes over into what."""
    up, a = stand.plan('takeoff', rig); down, b = stand.plan('landing', rig); speed = lambda f, t: round((f(t + 1 / 120) - f(t - 1 / 120)) * 60, 2); at = lambda f, x, y: [[round(float(t), 2), speed(f, t)] for t in np.arange(x, y + .001, .05)]; beats = {n: round(ground.RUN[n]['strides'] / ground.steps(ground.RUN[n]['clip'])['seconds'], 4) for n in ground.RUN}
    return dict(comment='takeoff and landing are played once, over a body that stands or hovers and that the mod moves straight up or down as `bodyUp` says: [seconds after the clip began, metres a second]. The hooves in the clip count on it: 5 cm off is 5 cm of a hoof in or over the ground. Call TakeOff (Running) as takeoff begins and order a speed of zero until bodyUp starts. Show them as a look too (SetLocomotionStates), not with ActorAnimations.Play: a played clip lets the engine wait with the touchdown and nails the body to the ground. The two at a run are loops like every gait.',
                takeoff=dict(seconds=round(up.seconds, 4), blendIn=steer.FADE['takeoff'], bodyUp=at(a['path'], .55, 1.15), hoovesLeave=a['leave'], goOverAt=round(a['next'], 4), into='flap or hover, climbing: both begin with the same beat. The body goes on at the last speed of bodyUp'),
                landing=dict(seconds=round(down.seconds + HOLD, 4), goOverAt=round(down.seconds, 4), blendIn=steer.FADE['landing'], beginAt=round(b['path'](0.), 3), beginUpTo=round(b['path'](0.) + .6, 3), bodyUp=at(b['path'], 0., 1.1), hindHoovesTouch=b['contact'], foreHoovesTouch=b['fore'],
                             comment='Begin it out of hover, sinking at about 1.4 m/s, inside leaveBetween, as soon as the feet are lower than beginUpTo over the ground. What they are higher than beginAt then is taken off during the first 0.6 s on top of bodyUp, evenly eased. Ask CheckLanding (Settle) before. Order the way down yourself and call Land (Running) at the end of bodyUp: called earlier, Kiln ends the flight a little above the ground.', into='idle, after the clip'),
                **{n: dict(blendIn=steer.FADE[n], goOverAt=crash.UP, hits=crash.HIT, slides=q['slides'], into='idle, or any gait', comment='Into the ground, from any look, as the feet reach it: ' + ('at speed along it' if q['slides'] else 'straight down, or nearly') + '. No lean may be ordered in it. ' + ('The body goes on along the ground for `slides` seconds: 1 - (1 - t / slides)^3 of its way is done after t seconds. ' if q['slides'] else '') + 'The breast hits at `hits`; it stands at goOverAt, and stands on for a while after that.') for n in crash.MOVES for q in [stand.plan(n, rig)[1]]},
                water_in=dict(blendIn=steer.FADE['water_in'], goOverAt=water.FLOATS, into='swim, or tread', comment='Into deep water, from any look, as the feet touch it. No lean may be ordered in it. Go over into the swimming as soon as the game says that it swims, however soon that is; from goOverAt on the clip swims by itself.'),
                takeoff_run=dict(blendIn=steer.FADE['takeoff_run'], speed=ground.steps('gallop')['groundSpeed']['forward'], beatsPerSecond=beats['takeoff_run'], beatAtStart=round(ground.beat_at('takeoff_run', 0.), 3), leaveBetween=list(steer.LEAVE), comment='Out of the gallop at the start of a stride (the legs are the same), at least two beats long, then over into flap climbing. The body leaves the ground as flap begins, with the upward speed growing to its full value in half a second.'),
                touchdown_run=dict(blendIn=steer.FADE['touchdown_run'], speed=ground.steps('gallop_slow')['groundSpeed']['forward'], beatsPerSecond=beats['touchdown_run'], beatAtStart=round(ground.beat_at('touchdown_run', 0.), 3), beginBelow=.9, sinkPerMetre=1.9, sinkAtLeast=.35, comment='Out of brake at 8 to 9 m/s when the feet are lower than beginBelow: the legs run before they touch. Sink with sinkPerMetre times the height, but at least with sinkAtLeast, and call Land (Running) at contact. At least one stride after contact go over into gallop_slow at the start of a stride.'),
                **{n: dict(blendIn=steer.FADE[n], goOverAt=swoop.ROUND, into='glide', side=s, turned=[[round(float(t), 2), round(float(p**3 * (p * (6 * p - 15) + 10)), 4)] for t in np.arange(0, swoop.ROUND + .001, .1) for p in [t / swoop.ROUND]], comment='Once round to its side, out of any look but the hover. The turning is not in the clip: order it on top of the lean of the glide, which goes on meanwhile. turned: how much of the 360 degrees, by the seconds since it began. The wings throw, are drawn in, and catch it to this curve.') for n, s in swoop.ROLLS.items()})


def write(name, C, rig):
    """One file of clips. A loop has to end where it began and pass its seam no harder than its hardest moment."""
    out = os.path.join(MODELS, name); built = {n: Kept(n, J, M) for n, (J, M, *_) in C.items()}; pull = lambda x: np.linalg.norm(np.diff(x, 2, axis=0), axis=-1).max()
    for n, (J, M, *_) in C.items():
        x = (M @ np.stack([rig.rest[j] for j in J]))[..., :3, 3]
        if n in LOOPS:
            assert np.abs(x[0] - x[-1]).max() < 2e-4, (n, np.abs(x[0] - x[-1]).max()); assert pull(np.stack([x[-2], x[0], x[1]])) <= 1.05 * pull(x), n
    horse.write(SKELETON, out, built, rig); horse.check(out, built, rig); print(name, len(built), 'clips', round(os.path.getsize(out) / 1e6, 1), 'MB', flush=True)


# When a hoof meets the ground in the two moves on the spot, and what else is heard: seconds, from stand.py. Same shape as models/footfalls.json, for the same scripts.
STEPS = dict(takeoff=(dict(lh=[.23], rh=[.31]), [('takeoff', 'leave'), ('exhale', .95)]), landing=(dict(lh=['contact', 1.86], rh=['contact', 2.08], lf=['fore'], rf=['fore']), [('landing', 'fore'), ('exhale', 1.35)]),
             **{n: (dict(lf=[a], rf=[a + .11], lh=[b], rh=[b + .10]), [('knees', crash.HIT - .03), ('bodyfall', crash.HIT), ('grunt', crash.HIT + .02), ('exhale', 1.18)]) for n, a, b in (('crash', .66, .68), ('crash_down', .64, .60))}, water_in=({}, []))
AFTER = .05                                                        # the second of two hooves that land together


def footfalls(rig):
    """For every clip of the air: how long, does it repeat, and its hooves on the ground. touchdown_run has none: its legs run before they touch, and the mod alone knows when they do."""
    out = {}; k = dict(lf=[], rf=[], lh=[], rh=[])
    for s, (_, T, _, _) in fly.STATES.items():
        out |= {c: dict(seconds=T, loop=True, **k, moments=[]) for c in fly.names(s).values()}
    for s in link.LINKS:
        out |= {c: dict(seconds=round(float(link.course(s)[0][-1]), 4), loop=False, **k, moments=[]) for c in link.names(s).values()}
    for n, (feet, more) in STEPS.items():
        m, b = stand.plan(n, rig); at = lambda x, late=0.: round(b[x] + late if isinstance(x, str) else x, 4); out[n] = dict(seconds=round(m.seconds + (HOLD if n == 'landing' else 0), 4), loop=False, **k | {f: [dict(at=at(t, AFTER * (f[0] == 'r'))) for t in ts] for f, ts in feet.items()}, moments=[dict(kind=w, at=at(t)) for w, t in more])
    out |= {n: dict(seconds=swoop.OVER, loop=False, **k, moments=[]) for n in swoop.ROLLS}
    for n, r in ground.RUN.items():
        c = ground.steps(r['clip']); out[n] = dict(seconds=c['seconds'], loop=True, stride=c['stride'], **k | ({f: [dict(at=x['at']) for x in c[f]] for f in k} if n == 'takeoff_run' else {}), moments=[])
    return out


if __name__ == '__main__':
    rig = R.Rig(SKELETON); LOOPS = {n for n in ground.names() if n not in ground.RUN and ground.steps(n)['loop']}
    if 'ground' in sys.argv:
        write('pegasus-ground-clips.glb', level(ground.ready([n for n in ground.names() if n not in ground.RUN]), {}), rig); sys.exit()
    if 'wild' in sys.argv:
        LOOPS = {n for n in unbroken.names() if unbroken.steps(n)['loop']}; write('pegasus-wild-clips.glb', level({**unbroken.ready(unbroken.names()), **fling.ready()}, {}), rig); json.dump(fling.numbers(), open(os.path.join(MODELS, 'pegasus-wild.json'), 'w'), indent=1); sys.exit()
    C = fly.ready(list(fly.CLIPS)); LOOPS |= {*C, *ground.RUN}
    json.dump(dict(numbers(C), links=links(), moves=moves(rig), footfalls=footfalls(rig)), open(os.path.join(MODELS, 'flight.json'), 'w'), indent=1)
    if 'numbers' not in sys.argv:
        C = level({**C, **stand.ready(), **link.ready(), **swoop.rolls(list(swoop.ROLLS)), **ground.ready(list(ground.RUN))}, numbers(C)['states'])
        write('pegasus-air-clips.glb', {n: (J, M if n in knees.AS_IT_IS else knees.mend(J, M, rig)) for n, (J, M) in C.items()}, rig)
