# SPDX-License-Identifier: MIT
"""The rider of a wild pegasus in the air: no saddle, no stirrups, no reins. A twin for every seat of seat.py, `bare_air_*` for `saddle_air_*`, as long as that one and in step with it, so the game can change from any of
them to any other as it does under the saddle (src/Wild/RunPoses.cs).

What the pegasus does to its rider is the same with and without a saddle, so the trunk and the head go by seat.py's own score. The rest is the bare back's (art/anim/bareback.py): deeper, legs that hang round the barrel and
trail behind in the wind, and both fists in the mane. Both, for a free arm as on a bucking horse would be hit by the wing at every beat.

Where a wild one means to throw them (src/Wild/Air), a seat has two more: the player leans against it, by the number "side" in what turns and rolls, by "ahead" in what climbs and falls (LEANS); level flight, which lies between,
has all four. Hips and legs are the same in them, the graph blends them.

Two seats have no twin under the saddle. `bare_air_flings` belongs to `flings` (fling.py): nothing counts there, so nobody leans. And `bare_air_falls`, for the drop (src/Wild/Air/SkyMoves.cs), from its first moment to its end. The back falls away from under them: they float behind it, held by the mane alone, their legs
come up behind, and as it pulls out they are pressed down onto its neck. Leaning back, as one should, they keep hold of it with their legs; leaning ahead they fly higher.

Two programs, for the pegasus is made from the horse as it was at one commit (README.md), and with it seat.py; the bare back is today's:

    HORSE=... PEGASUS_WORK=... PEGASUS_SKELETON=... python3 seat_bare.py scores        # what the seat does, and seat.py's scores: into the scratch folder
    PEGASUS_WORK=... python3 seat_bare.py poses [NAME ...]                              # the rider's joints for every frame, there too
    PEGASUS_WORK=... KILN_CANDIDATE_ROOT=... KILN_GAME_DIR=... python3 seat_bare.py write [NAME ...]     # art/poses/bare_air/clip_rider_bare_air_*.bin; then art/rider_clips.py --also bare_air"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); ART = os.path.dirname(os.path.dirname(HERE)); KEEP = os.path.join(os.environ['PEGASUS_WORK'], 'bare')
ANGLES = 'pp py pr cp cy cr hp hy hr slump shrug arch reach'.split()
D = dict

# how the legs hang, from bareback.FOOT: fz ahead, fy up, fx out. A steep climb or the wind of a dive takes them back; braking throws them forward. And how many degrees lower than in the saddle the chest lies.
LEGS = D(ground=(0, 0, 0, 6), hover=(-.05, .01, .0, 15), flap=(-.09, .03, .0, 18), hard=(-.14, .06, .0, 20), glide=(-.07, .02, .0, 14), brake=(.09, .03, .02, 8), stoop=(-.27, .17, .0, 16), roll=(-.12, .07, -.02, 18), blow=(.12, .10, .05, 12), water=(-.02, .06, .02, 6))
HIGH = {'_up': (-.09, .03, 0, 6), '_down': (-.06, .05, 0, 0)}
ONCE = D(takeoff=((0, 'ground'), (.30, 'ground'), (.75, 'hover')), landing=((0, 'hover'), (.55, 'hover'), (.90, 'brake'), (1.35, 'ground')), surge=((0, 'flap'), (.30, 'hard'), (.95, 'flap')), leap=((0, 'ground'), (.35, 'hard'), (.8, 'flap')),
         struck=((0, 'flap'), (.14, 'blow'), (.55, 'flap')), crash=((0, 'glide'), (.14, 'blow'), (.5, 'hard'), (1.1, 'ground')), wateroff=((0, 'water'), (.5, 'flap')), waterin=((0, 'brake'), (.3, 'blow'), (.8, 'water')),
         roll=((0, 'glide'), (.16, 'roll'), (.75, 'roll'), (1.15, 'glide')), offrun=((0, 'hard'),), downrun=((0, 'brake'),), flings=((0, 'hard'),))
ROUND, UPRIGHT = 4., .45                                          # without stirrups they sit rounder; and of what stirrups let a rider rise, so much is left to somebody who only has thighs
UPRIGHT_CHEST = 24.                                               # degrees: as on the ground
LEANS = D(side=('left', 'right'), ahead=('ahead', 'back'))
WAY = D(glide='side ahead', flap='side ahead', hard='side ahead', falls='ahead', glide_left='side', glide_right='side', flap_left='side', flap_right='side', hard_left='side', hard_right='side', roll_left='side', roll_right='side',
        surge='ahead', again='ahead', glide_up='ahead', glide_down='ahead', flap_up='ahead', flap_down='ahead', hard_up='ahead', hard_down='ahead', stoop='ahead')


# the drop, by the second: the clips it is flown with (src/AirLooks.cs, in a wild one's drop), by which climb, and how the first rider goes with it: off the back, back along it, how the feet trail (as LEGS), and the trunk
FALLEN = ((0, 'surge_up', .86, .90), (.05, 'glide', 0, .80), (1.05, 'tuck', 0, .45), (1.70, 'stoop', 0, .45), (1.72, 'surge_up', 0, .5))
FALL_CLIMB = ((0, .3), (.3, .1), (.6, -.45), (.9, -1), (1.5, -1), (1.85, -.3), (2.3, .3), (2.6, .1))
FALLING = D(t=(0, .14, .32, .56, .84, 1.12, 1.42, 1.66, 1.88, 2.14, 2.42), lift=(0, .005, .055, .120, .150, .125, .050, 0, 0, .010, 0), slide=(.012, 0, -.045, -.090, -.105, -.075, -.010, .035, .030, .014, .012),
            fz=(-.09, -.12, -.33, -.64, -.78, -.66, -.34, -.02, .03, -.05, -.09), fy=(.03, .05, .17, .40, .52, .42, .18, .01, .0, .02, .03), fx=(0, 0, .01, .02, .02, .01, 0, 0, .02, 0, 0),
            pp=(13, 12, 17, 33, 42, 38, 24, 14, 10, 11, 13), cp=(30, 26, 32, 50, 58, 57, 58, 66, 56, 38, 30), hp=(2, 2, -3, -14, -18, -15, -6, 12, 14, 5, 2), slump=(3, 1, -1, -3, -3, 0, 5, 11, 9, 4, 3), shrug=(0, 1, 4, 7, 7, 5, 3, 3, 1, 0, 0))
# and a seat for `flings` (fling.py), over that of the strong flapping: the neck comes up and sends their chest back, they are pressed down as it coils, and as it kicks out they are thrown off the back and ahead, legs flying,
# head last, and sit down hard. Seconds, and what comes on top of the seat; `sway` goes with the shaking of the neck
FLUNG = D(t=(0, .14, .33, .52, .66, .80, .93, 1.05, 1.30, 1.62), lift=(0, 0, .010, 0, .012, .125, .060, 0, .008, 0), slide=(0, .006, -.020, -.026, -.010, .030, .040, .022, .004, 0), fz=(0, .04, .10, .08, -.04, -.30, -.34, -.12, .03, 0), fy=(0, 0, .02, 0, .01, .16, .20, .05, 0, 0), fx=(0, 0, .02, 0, .01, .05, .03, 0, .01, 0),
          pp=(0, 3, -8, -5, 0, 14, 12, 5, -1, 0), cp=(0, 5, -17, -6, 1, 16, 24, 17, 2, 0), hp=(0, -4, 12, 7, 1, -17, -4, 14, 5, 0), slump=(0, 1, 0, 8, 6, -4, 1, 11, 3, 0), shrug=(0, 1, 3, 4, 3, 8, 6, 5, 1, 0), sway=(0, .3, 1, .8, .7, 1, .8, .5, .2, 0))
FLOATS = D(back=.30, ahead=1.12)                                    # how much of it is left to who leans so


def falling():
    """What the seat does in the drop: the finished clips with their fades, as the graph plays them."""
    import hind_film
    P = hind_film.Player(sorted({x[1] for x in FALLEN}), legs=False); names, F = None, []
    for i in range(round(2.42 * 60) + 1):
        t = i / 60; on = [k for k, x in enumerate(FALLEN) if x[0] <= t + 1e-9][-2:]; shown = [(FALLEN[k][1], t - FALLEN[k][0] + FALLEN[k][2], 1. if k == on[0] and len(on) > 1 or k == 0 else min((t - FALLEN[k][0]) / FALLEN[k][3], 1.)) for k in on]
        m, T = P.pose(dict(shown=shown, turn=0., climb=float(np.interp(t, *zip(*FALL_CLIMB))), rolled=0.), legs=False); names = names or [n for n in m if n in ('seat', 'stirrup_l', 'stirrup_r') or n.startswith(('spine', 'neck', 'head'))]
        inv = np.linalg.inv(T); F.append([inv @ m[n] for n in names])
    np.savez(os.path.join(KEEP, 'bare_air_falls.score.npz'), names=names, F=np.array(F), loop=False, clip='the drop'); print('SCORE bare_air_falls', len(F), 'once', flush=True)


def fallen(st, to):
    import rider
    import bareback
    s = {k: np.zeros(st.n) + v for k, v in bareback.BRACE.items()}; K = lambda k: rider.keyed(st.t, *zip(FALLING['t'], FALLING[k]), (99, FALLING[k][-1])); w = FLOATS.get(to, 1.); sits = D(slide=.012, fz=-.09, fy=.03, fx=0., pp=12., cp=30., hp=2., slump=3., shrug=0., lift=0.)
    for k in sits:
        x = K(k); up = 1 - rider.smooth_all(st.t, 1.30, 1.66); s[k] = x + (sits[k] - x) * (1 - w) * up if w < 1 else sits[k] + (x - sits[k]) * (1 + (w - 1) * up)
    flutter = .5 * (1 - np.cos(2 * np.pi * np.clip((st.t - .3) / 1.1, 0, 1))) * w                         # legs in the wind, one after the other: they are not a statue's
    s['cr'], s['pr'], s['hr'], s['cy'] = (a * np.sin(2 * np.pi * 1.6 * st.t + b) * flutter for a, b in ((4, 0), (3, .5), (-3, 0), (3, 1.2))); s['py'] = np.zeros(st.n); s['hy'] = np.zeros(st.n); s['side'] = .012 * np.sin(2 * np.pi * 1.6 * st.t) * flutter
    s['both'] = np.ones(st.n); return s


def flung(st, s):
    import rider
    import fling
    K = lambda k: rider.keyed(st.t, *zip(FLUNG['t'], FLUNG[k]), (99, 0)); w = K('sway'); wag = lambda late: np.sin(2 * np.pi * fling.SHAKE * (st.t - .10 - late)) * w
    for k in FLUNG:
        if k not in ('t', 'sway'):
            s[k] = s[k] + K(k)
    s['cr'], s['pr'], s['cy'], s['hr'], s['side'] = s['cr'] + 6. * wag(.09), s['pr'] + 3. * wag(.05), s['cy'] - 5. * wag(.07), s['hr'] - 8. * wag(.15), s['side'] + .010 * wag(.06)      # the back snakes under them, chest and head come after it
    return s


def scores():
    import fly
    if os.environ.get('PEGASUS_SKELETON'):
        import functools
        fly.rig = functools.lru_cache(lambda: fly.R.Rig(os.environ['PEGASUS_SKELETON']))
    import link
    import seat
    import write_seats
    os.makedirs(KEEP, exist_ok=True); b = seat.body(); taken = {}

    def play(_, sc, rep=None):                                    # seat.py up to its score, and not on to its solver
        if sc.give:
            seat.rider.yielding(sc)
        taken['sc'] = sc; return []
    seat.rider.play = play
    for pose, clip in write_seats.names().items():
        if clip in fly.CLIPS or clip in link.CLIPS:
            J, M, tilt = (fly if clip in fly.CLIPS else link).ready([clip])[clip]; loop = clip in fly.CLIPS
        else:
            J, M, tilt, _, loop, _ = seat.single(clip)
        F = np.linalg.inv(tilt)[:, None] @ M; use = [n for n in J if n in ('seat', 'stirrup_l', 'stirrup_r') or n.startswith(('spine', 'neck', 'head'))]
        try:
            seat.joints(b, clip)
        except (IndexError, ValueError, KeyError, StopIteration, TypeError) as e:
            assert 'sc' in taken, (pose, e)
        sc = taken.pop('sc'); n = len(F); w = sc.pelvis - sc.seat.sit; inv = np.swapaxes(sc.seat.M[:, :3, :3], 1, 2)
        np.savez(os.path.join(KEEP, pose.replace('saddle_', 'bare_') + '.score.npz'), names=use, F=F[:, [J.index(j) for j in use]], loop=loop, clip=clip, off=np.einsum('nab,nb->na', inv, w), **{a: np.zeros(n) + getattr(sc, a) for a in ANGLES})
        print('SCORE', pose, clip, n, 'loop' if loop else 'once', flush=True)
    falling(); flinging(seat)


def flinging(seat):
    import fling
    J, M = fling.ready()[fling.NAME]; use = [n for n in J if n in ('seat', 'stirrup_l', 'stirrup_r') or n.startswith(('spine', 'neck', 'head'))]; st = seat.rider.Seat([{j: m[J.index(j)] for j in ('seat', 'stirrup_l', 'stirrup_r', 'neck_001')} for m in M], False); sc = seat.score('flap_hard', st, 0., 0.); seat.rider.yielding(sc)
    np.savez(os.path.join(KEEP, 'bare_air_flings.score.npz'), names=use, F=M[:, [J.index(j) for j in use]], loop=False, clip=fling.NAME, off=np.einsum('nab,nb->na', np.swapaxes(st.M[:, :3, :3], 1, 2), sc.pelvis - st.sit), **{a: np.zeros(len(M)) + getattr(sc, a) for a in ANGLES}); print('SCORE bare_air_flings', len(M), 'once', flush=True)


def look_of(pose):
    n = pose.removeprefix('bare_air_'); a, _, way = n.partition('_'); return a, ('_' + way if way in ('left', 'right', 'up', 'down') else '')


def legs(pose, t, loop):
    """(fz, fy, fx, low) for every frame."""
    a, way = look_of(pose)
    if a == 'again':
        a = 'surge'
    if a not in ONCE:
        return np.zeros((len(t), 4)) + np.array(LEGS[a]) + np.array(HIGH.get(way, (0, 0, 0, 0)))
    import rider
    k = ONCE[a]; return np.stack([rider.keyed(t, *[(s, LEGS[l][i]) for s, l in k], (99, LEGS[k[-1][1]][i])) if len(k) > 1 else np.zeros(len(t)) + LEGS[k[0][1]][i] for i in range(4)], 1)


def state(pose, z, st):
    """What they do on the bare back: bareback.seated's words."""
    import rider  # noqa: F401
    import bareback
    s = {k: np.zeros(st.n) + v for k, v in bareback.BRACE.items()}
    s.update({k: z[k].astype(float).copy() for k in ('pp', 'py', 'pr', 'cp', 'cy', 'cr', 'hp', 'hy', 'hr', 'slump', 'shrug')})
    off = z['off']; s['side'], s['lift'], s['slide'] = off[:, 0] * .7, np.maximum(off[:, 1], 0) * UPRIGHT, .012 + np.clip(off[:, 2], -.03, .06)
    L = legs(pose, st.t, st.loop); low = L[:, 3]; s['cp'] += low; s['pp'] += .35 * low; s['slump'] += ROUND; s['hp'] += .10 * low; swing = st.jolt(2, .05); give = -.035 * st.follow(swing, 9, .4); hang = .012 * st.follow(st.jolt(1, .04), 11, .35)
    s['fz'], s['fy'], s['fx'] = L[:, 0] + give, L[:, 1] + hang, L[:, 2]
    s['both'] = np.ones(st.n)
    return s


HAND = D(back=(.65, 0, -.75), most=60., bend=9., sways=9., open=(.03, .06, .10, .15), apart=(6., 2., -3., -8.), thumb=.15)      # the free hand: where its back looks (out, up, ahead), degrees the forearm turns for that at most, how far the hand lies back and how much more
                                                                  # or less as the horse jolts them; how far each finger is closed (1 is a fist) and how far it stands off the others


def let_go(b, st, frames):
    """The free hand trails its arm: in line with the forearm, a little behind it, open. (The solver makes it a fist that points ahead, as the one in the mane does: on an arm that is up, that is a hooked wrist.)"""
    import rider
    import rig
    _, _, _, el, ft, ha, _ = rider.ARM[1]; late = np.tanh(st.follow(st.jolt(1, .05), 10, .35)); side = np.tanh(st.follow(st.jolt(0, .05), 9, .35)); out = []
    for i, (q, t) in enumerate(frames):
        W, _ = b.fk([rig.mat(x) for x in q], t); h = W[el].T @ np.array(HAND['back']); tw = float(np.clip(np.degrees(np.arctan2(-h[1], h[2])), -HAND['most'], HAND['most'])); q = np.array(q); half = rig.Rx(tw / 2)
        q[ft] = rig.quat(half); q[ha] = rig.quat(half @ rig.Rz(4. * side[i]) @ rig.Ry(-HAND['bend'] - HAND['sways'] * late[i]))
        for k, (chain, c, off) in enumerate(zip(rider.FINGERS[1], HAND['open'], HAND['apart'])):
            for j, a, z in zip(chain, (52 + 3 * k, 70 + 2 * k, 46 + 2 * k), (off, 0, 0)):
                q[j] = rig.quat(rig.Rz(z) @ rig.Ry(a * c))
        for j, a in zip(rider.THUMB[1], (26, 22)):
            q[j] = rig.quat(rig.Rz(a * HAND['thumb']))
        out.append((q, t))
    return out


def pose_of(name):
    """-> (name, W [frame, joint, 4, 4] in the game's space, report)"""
    sys.path[:0] = [p for p in (os.path.join(ART, 'anim'), ART) if p not in sys.path]
    import rider                                                  # first: it brings the others in
    import bareback
    import rig
    base, _, to = name.partition('_to_'); z = np.load(os.path.join(KEEP, base + '.score.npz')); names = [str(x) for x in z['names']]
    st = rider.Seat([dict(zip(names, m)) for m in z['F'].astype(float)], bool(z['loop'])); r = np.load(os.path.join(os.path.dirname(KEEP), 'rider', 'rest.npz')); W, P, par = r['W'], r['P'], [int(x) for x in r['par']]
    b = rider.Body([rig.quat(W[i] if p < 0 else W[p].T @ W[i]) for i, p in enumerate(par)], [P[i] if p < 0 else W[p].T @ (P[i] - P[p]) for i, p in enumerate(par)], par)
    st.hips = np.mean([b.W[1] @ b.t[rider.LEG[s][0]] for s in (-1, 1)], 0); falls = base == 'bare_air_falls'; s = fallen(st, to) if falls else state(base, z, st)
    if base == 'bare_air_flings':
        s = flung(st, s)
    sc = bareback.seated(st, s)
    if to:
        if to in ('left', 'right'):                              # no lower than upright: with the chest down as well, the shoulder would lie on the fist and the elbow swing about it
            s['cp'] = np.array([bareback.curb(x, -42, UPRIGHT_CHEST) for x in s['cp'] - legs(base, st.t, st.loop)[:, 3]])
        s = bareback.leant(s, to)                                # from the first frame to the last: how long a lean lasts, its number says
        s['both'] = np.minimum(s['both'], 1)                     # it adds the second hand of who leans ahead: here that one is in the mane already
        if to in ('left', 'back') and 'roll' not in base:        # the free arm goes up, as on the ground, and steeply: a raised wing is a metre out from it up there
            s['both'] = np.zeros(st.n)
        sc = bareback.seated(st, s, sc)
    rep = {}; out = np.zeros((st.n, b.n, 4, 4)); played = rider.play(b, sc, rep)
    for i, (q, t) in enumerate(let_go(b, st, played) if to and not s['both'].any() else played):
        A, Q = b.fk([rig.mat(x) for x in q], t); out[i, :, :3, :3] = np.array(A); out[i, :, :3, 3] = np.array(Q) + rider.ATTACH; out[i, :, 3, 3] = 1
    os.makedirs(os.path.join(os.path.dirname(KEEP), 'ridden'), exist_ok=True); np.savez(os.path.join(os.path.dirname(KEEP), 'ridden', name + '.npz'), W=out.astype('f4')); return name, {k: round(float(v), 3) for k, v in rep.items() if np.isscalar(v)}


def names():
    import glob
    base = sorted(os.path.basename(f)[:-len('.score.npz')] for f in glob.glob(os.path.join(KEEP, '*.score.npz')))
    return [n for b in base for n in (b, *(f'{b}_to_{to}' for way in WAY.get(b.removeprefix('bare_air_'), '').split() for to in LEANS[way]))]


def poses(which):
    from multiprocessing import Pool
    with Pool(int(os.environ.get('JOBS', 1))) as p:
        for n, rep in p.imap_unordered(pose_of, which or names()):
            print('POSE', n, rep, flush=True)


def write(which=()):
    from pathlib import Path
    import write_seats
    out = Path(ART) / 'poses' / 'bare_air'; out.mkdir(exist_ok=True); write_seats.horse.WHOLE = out; default, parents, key = write_seats.horse.skeleton(os.environ.get('KILN_GAME_DIR') or sys.exit(__doc__))
    for n in which or names():
        w = np.load(os.path.join(os.path.dirname(KEEP), 'ridden', n + '.npz'))['W'].astype(float)
        if look_of(n.partition('_to_')[0])[0] in (*ONCE, 'again', 'falls') and look_of(n)[0] not in ('offrun', 'downrun'):
            w = np.concatenate([w, np.repeat(w[-1:], round(write_seats.STAYS * write_seats.FPS), 0)])
        else:
            assert np.abs(w[0] - w[-1]).max() < 1e-4, (n, 'the loop does not close')
        print(write_seats.write(n, w, default, parents, key), flush=True)


if __name__ == '__main__':
    if sys.argv[1:2] == ['scores']:
        sys.path.insert(0, HERE); scores()
    elif sys.argv[1:2] == ['poses']:
        poses(sys.argv[2:])
    elif sys.argv[1:2] == ['write']:
        sys.path.insert(0, HERE); write(sys.argv[2:])
    else:
        sys.exit(__doc__)
