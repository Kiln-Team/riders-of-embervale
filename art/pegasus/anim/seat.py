# SPDX-License-Identifier: MIT
"""The rider in the air: one seat for each clip of the pegasus, solved by the horse's own rider code (horse/art/anim/rider.py) from what the saddle does in that clip. The tilt of the whole animal is left out:
the player's place turns with it, in the game too. The player's rest skeleton is read from the scratch folder (made from the installed game, never kept here).

Game space as in rider.py: x right. + pitch leans forward, + yaw turns right, + roll leans left."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import fly
import crash
import water
import ground
import link
import rider
import stand
import swoop

R, WORK = fly.R, os.path.dirname(fly.KEEP); S4 = rider.S4


def body():
    z = np.load(os.path.join(WORK, 'rider', 'rest.npz')); W, P, par = z['W'], z['P'], [int(x) for x in z['par']]; L = [W[i] if p < 0 else W[p].T @ W[i] for i, p in enumerate(par)]; t = [P[i] if p < 0 else W[p].T @ (P[i] - P[p]) for i, p in enumerate(par)]; return rider.Body([R.quat(m) for m in L], np.array(t), par)


def score(state, seat, turn, climb):
    """A light seat with both hands on the reins. Into a turn: weight on the inside, inside shoulder back, eyes round the corner and nearer to level. Climbing it goes up the neck, diving it lies low behind it."""
    sc = rider.Score(seat); T = seat.t[-1]; up, down, a = max(climb, 0.), max(-climb, 0.), abs(turn); roll = fly.BANK[state]
    if state == 'hover':                                          # upright over a saddle that slopes back; sinking the eyes look for the ground
        up, down = .85 + .15 * up, .12 * down
    if state == 'brake':                                          # the braking throws the rider forward, so they lean back against it
        sc.pp -= 7; sc.cp -= 12; sc.hp += 9; sc.pelvis += np.array([0, 0, -.015])
    if state == 'flap_hard':                                      # low over the neck, out of the wind
        sc.pp += 5; sc.cp += 10; sc.hp -= 8
    if state == 'stoop':                                          # flat along the neck behind the mane, hands far forward, eyes up through the wind
        sc.pp += 15; sc.cp += 24; sc.hp -= 22; sc.reach += 8; sc.pelvis += np.array([0, .004, .015])
        for s in (-1, 1):
            sc.hand[s] = sc.hand[s] + np.array([0, .010, .085]); sc.elbow[s] = np.array([s * .35, -.25, -.90])      # elbows back and up: the wings lie close beside them
    sc.pp += 7 + 6 * up + 7 * down; sc.cp += 13 + 9 * up + 21 * down + 2 * a; sc.hp += 1 + 1 * up - 13 * down; sc.arch += 3; sc.reach += 3 + 5 * down
    sc.py += 4 * turn; sc.cy += 11 * turn; sc.hy += 27 * turn; sc.pr -= 1.5 * turn; sc.cr += roll * .10 * turn; sc.hr += roll * .34 * turn; sc.pelvis += np.array([.014 * turn, .004, .006 * up - .010 * down]); sc.knee = np.array([1.12, .10, .58]); sc.heel += 2 + 3 * down; sc.give = 1.3
    for s in (-1, 1):                                             # the outer hand gives, the inner one leads
        sc.hand[s] = seat.soft(sc.hand[s], .03) + np.array([.030 * turn, .012 + .010 * up - .035 * down, .030 + .035 * up + .075 * down - .030 * turn * s])
    rider.alive(sc, T, 1 if T < 2.5 else 2, .8, .6 if state == 'glide' else .30, 17); return sc


def surge(st, turn, climb, late=0.):
    """One strong beat upward: pressed down onto the neck as the wings press, then light in the stirrups while the horse hangs at the top."""
    t, K = st.t - late, rider.keyed; sc = score('flap', st, turn, climb); down = K(t, (0, 0), (.14, 0), (.42, 1), (.50, 1), (.82, 0), (9, 0)); light = K(t, (0, 0), (.54, 0), (.90, 1), (.98, 1), (1.50, 0), (9, 0))
    sc.pp = sc.pp + 6 * down - 3 * light; sc.cp = sc.cp + 13 * down - 7 * light; sc.hp = sc.hp - 7 * down + 3 * light; sc.slump = sc.slump + 5 * down; sc.reach = sc.reach + 5 * down; sc.heel = sc.heel + 4 * down - 2 * light; sc.pelvis = sc.pelvis + np.outer(down, [0, -.006, .012]) + np.outer(light, [0, .022, .006])
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(down, [0, -.012, .045]) + np.outer(light, [0, .012, -.010])
    return sc


def struck(st, turn, climb):
    """The rider is thrown forward and to the side with it, grips, and is pushed deep into the saddle by the catching beat."""
    t, K = st.t, rider.keyed; sc = score('flap', st, turn, climb); go = K(t, (0, 0), (.03, 0), (.15, 1), (.21, 1), (.50, 0), (9, 0)); sit = K(t, (0, 0), (.26, 0), (.50, 1), (.60, 1), (1.04, 0), (9, 0))
    sc.pp = sc.pp + 5 * go - 3 * sit; sc.cp = sc.cp + 15 * go + 3 * sit; sc.hp = sc.hp - 6 * go + 5 * sit; sc.cr = sc.cr + 5 * go; sc.hr = sc.hr + 7 * go; sc.slump = sc.slump + 4 * go + 7 * sit; sc.reach = sc.reach + 5 * go; sc.heel = sc.heel + 5 * go; sc.pelvis = sc.pelvis + np.outer(go, [0, .012, .014]) + np.outer(sit, [0, -.008, -.004])
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(go, [0, .020, .040]) + np.outer(sit, [0, -.008, .010])
    return sc


def rolled(st, side):
    """Once round: down onto the neck and tight to the saddle before the turning is fast, knees shut, the eyes where it goes; and up again as the wings open."""
    t, K = st.t, rider.keyed; a = score('glide', st, 0., 0.); c = score('stoop', st, 0., -.35); go = K(t, (0, 0), (.16, 1), (.30, 1), (.58, 0), (9, 0)); stop = K(t, (0, 0), (.52, 0), (.72, 1), (.80, 1), (1.15, 0), (9, 0))
    c.knee = np.array([.95, .10, .62]); c.heel = c.heel + 4; c.slump = c.slump + 6; sc = rider.mixed(a, c, rider.smooth_all(t, 0., .20) * (1 - rider.smooth_all(t, .55, 1.05)))
    sc.cr = sc.cr - side * (7 * go + 5 * stop); sc.hr = sc.hr - side * (12 * go + 9 * stop); sc.hy = sc.hy + side * 12 * go; sc.cp = sc.cp + 4 * stop; return sc


def turned(st, world, tau):
    """The seat of a horse that leans by `tau` degrees more in the world than its rider's place shows: what the rider feels and how steep the horse stands, seen from the world."""
    st.jolt = world.jolt; return world.soft(world.pitch, .03), tau


def rise(st, world, tau):
    """Up from a stand: down with the horse as it gathers, up its neck as the forehand comes, pressed into the saddle by the leap; then the seat of the hovering climb."""
    t = st.t; K = rider.keyed; steep, tau = turned(st, world, tau); sc = rider.rest_of(st); k = K(t, (0, 0), (.14, 0), (.56, .42), (.66, .46), (.88, 1), (1.02, 1), (1.5, 0)); dip = K(t, (0, 0), (.06, 0), (.22, 1), (.46, 0), (9, 0)); leap = K(t, (0, 0), (.70, 0), (.92, 1), (1.02, 1), (1.40, 0), (9, 0))
    sc.pp = -5 + 6 * k + .60 * steep + tau + 3 * dip + 3 * leap; sc.cp = 2.5 + 25 * k + .12 * world.soft(world.pitch, .04, .04) + tau + 7 * dip + 7 * leap; sc.hp = 1 + 3 * k + tau - 3 * dip + 4 * leap; sc.reach += 8 * k; sc.slump += 6 * leap; sc.arch += 3 * k; sc.heel += 4 * leap
    sc.pelvis += np.einsum('nab,nb->na', st.M[:, :3, :3], np.outer(k, [0, .022, .050])); sc.give = 1.2
    for s in (-1, 1):
        h = st.at(rider.REIN[s] + [s * .010, .035, .070]); sc.hand[s] = sc.hand[s] * (1 - k)[:, None] + h * k[:, None]; sc.elbow[s] = np.array([s * .52, -.72, -.46])      # elbows in: the wings go up right beside them
    return rider.mixed(sc, score('hover', st, 0., 1.), rider.smooth_all(t, .95, 1.5))


def settle(st, world, tau):
    """Down on the spot: eyes on the ground, deep in the saddle as the hind legs give, folded over the pommel as the forehand comes down, and up again."""
    t = st.t; K = rider.keyed; steep, tau = turned(st, world, tau); sc = rider.rest_of(st); sit = K(t, (0, 1), (.80, 1), (1.18, 0), (9, 0)); one = K(t, (0, 0), (.80, 0), (.96, 1), (1.03, 1), (1.22, .2), (1.4, 0), (9, 0)); two = K(t, (0, 0), (1.16, 0), (1.34, 1), (1.40, 1), (1.95, 0), (9, 0)); look = K(t, (0, .6), (.5, 1), (1.1, 1), (1.6, 0), (9, 0))
    sc.pp = -5 + 4 * sit + .62 * steep + tau + 3 * one + 6 * two; sc.cp = 2.5 + 11 * sit + .12 * steep + tau + 8 * one + 17 * two; sc.hp = 1 + tau + 11 * look + 4 * one + 5 * two; sc.slump += 6 * one + 8 * two; sc.reach += 5 * sit + 3 * two; sc.heel += 4 * one + 3 * two; sc.pelvis += np.einsum('nab,nb->na', st.M[:, :3, :3], np.outer(two, [0, .004, .012])); sc.give = 1.1
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(sit, [s * .010, .020, .030]) + np.outer(two, [0, -.010, .030]); sc.elbow[s] = np.array([s * .70, -.52, -.47])
    return rider.mixed(score('hover', st, 0., -.35), sc, rider.smooth_all(t, .25, .85))


def afloat(st):
    """The seat of a swimming horse, as rider.sit_swim has it (the scripts of the horse that the pegasus is made from can't swim yet): thighs closed, hands forward over the crest, so that they stay dry."""
    sc = rider.Score(st); surge = st.soft(st.dip[:, 2], .03, .08); surge = (surge - surge.mean()) / max(np.ptp(surge) / 2, .05); nod = rider.nodding(st)
    sc.pelvis[:, 1] += .010; sc.pp += 3 + .75 * st.pitch + 2.4 * surge; sc.pr += .6 * st.roll; sc.cp += 13 + .15 * st.pitch - 2.6 * surge; sc.cr += -.5 * st.soft(st.roll, .03, .08); sc.hp += 3 - .8 * surge; sc.slump += 2. * surge; sc.shrug += 3.; sc.reach += 5; sc.knee = np.array([.86, .16, .62]); sc.heel += -6
    for s in (-1, 1):
        sc.hand[s] = st.soft(st.at(rider.REIN[s] + [s * .010, .075, .095]), .04) + np.outer(nod, [0, -.004, .014]); sc.elbow[s] = np.array([s * .86, -.34, -.44])
    return sc


def risen(st, turn, climb):
    """Out of the water: from the seat of a swimming horse, thighs closed and hands high, into the strong beat."""
    return rider.mixed(afloat(st), surge(st, turn, climb, water.LATE), rider.smooth_all(st.t, .02, .42))


def plunged(st):
    """Into the water with it: leaning back with the feet ahead, thrown forward as the water takes the horse, then in the seat of a swimming horse."""
    t, K = st.t, rider.keyed; sc = rider.mixed(score('brake', st, 0., 0.), afloat(st), rider.smooth_all(t, .22, .80)); back = K(t, (0, .3), (.12, 1), (.18, 1), (.36, 0), (9, 0)); go = K(t, (0, 0), (.16, 0), (.36, 1), (.44, 1), (.86, 0), (9, 0))
    sc.pp = sc.pp - 5 * back + 6 * go; sc.cp = sc.cp - 5 * back + 13 * go; sc.hp = sc.hp + 5 * back - 4 * go; sc.slump = sc.slump + 5 * go; sc.shrug = sc.shrug + 5 * go; sc.reach = sc.reach + 4 * go; sc.heel = sc.heel + 5 * back; sc.pelvis = sc.pelvis + np.outer(go, [0, .008, .022])
    for s in (-1, 1):
        sc.hand[s] = sc.hand[s] + np.outer(go, [0, .040, .035])
    return sc


def thrown(st, along):
    """Into the ground with it: folded onto the neck by the blow, both hands in the mane, pressed deep as the horse bounces; then they push themselves up while it gets to its feet, and sit."""
    t = st.t; K = rider.keyed; b = 1. if along else .75; a = score('glide', st, 0., -.4 if along else 0.); sc = rider.rest_of(st); w = rider.smooth_all(t, .55, 1.15); go = K(t, (0, 0), (.04, 0), (.17, 1), (.36, .92), (.62, .55), (1.05, 0), (9, 0)); deep = K(t, (0, 0), (.08, 0), (.19, 1), (.27, 1), (.50, .2), (.80, 0), (9, 0)); sit = K(t, (0, 0), (1.02, 0), (1.20, 1), (1.26, 1), (1.60, 0), (9, 0))
    sc = rider.mixed(a, sc, w); sc.pp = sc.pp + 13 * b * go + 2 * sit; sc.cp = sc.cp + 27 * b * go + 6 * sit; sc.hp = sc.hp + 10 * deep - 14 * (go - deep) + 3 * sit; sc.slump = sc.slump + 9 * deep + 5 * sit; sc.reach = sc.reach + 9 * go; sc.heel = sc.heel + 6 * go + 3 * sit; sc.cr = sc.cr + 6 * b * go; sc.hr = sc.hr + 8 * b * go
    sc.pelvis = sc.pelvis + np.outer(go, [0, .020, .055 * b]) + np.outer(deep, [0, -.022, 0]) + np.outer(sit, [0, -.006, .004]); sc.give = 1.3
    for s in (-1, 1):                                             # both hands go to the neck and hold on there
        sc.hand[s] = sc.hand[s] + np.outer(go, [s * -.020, .035, .120 * b]); sc.elbow[s] = np.array([s * .55, -.62, -.52])
    return sc


GAITS = dict(idle=rider.sit_still, walk=rider.sit_walk, trot=rider.post_trot, canter=rider.sit_canter, gallop=rider.two_point)
RUNS = dict(takeoff_run=lambda st, stride: rider.mixed(rider.two_point(st, stride), score('flap', st, 0., .6), np.full(st.n, .35)),            # off at a run: low and forward, already half in the climbing seat
            touchdown_run=lambda st, stride: rider.mixed(rider.sit_canter(st, stride), score('brake', st, 0., 0.), np.full(st.n, .45)))          # down at a run: deep and back against the braking


def single(name):
    """A clip that is no corner of a state: (joint names, moves, tilt, height the game has carried the body to, loop, key)."""
    if name in stand.MOVES:
        J, M, tilt, up = stand.ready([name])[name]; return J, M, tilt, up, False, stand.key(name)
    if name in swoop.ROLLS:
        J, M, tilt = swoop.rolls([name])[name]; return J, M, tilt, np.zeros(len(M)), False, str(np.load(os.path.join(fly.KEEP, f'{name}.npz'))['key'])
    J, M = ground.ready([name])[name]; loop = name in ground.RUN or ground.steps(name)['loop']; return J, M, M[:, J.index('root')], np.zeros(len(M)), loop, ground.key()


def joints(b, name):
    """The rider's joints for every frame of a clip, without the animal's tilt: [frame, joint, 4, 4], game space; and what the solver says about reach."""
    use = ('seat', 'stirrup_l', 'stirrup_r', 'neck_001'); place = lambda J, M, loop: rider.Seat([{j: m[J.index(j)] for j in use} for m in M], loop)
    if name in fly.CLIPS:
        (J, M, tilt), (state, turn, climb) = fly.ready([name])[name], fly.CLIPS[name]; sc = score(state, place(J, np.linalg.inv(tilt)[:, None] @ M, True), turn, climb)
    elif name in link.CLIPS:                                       # from the one seat into the other as the wings go over
        J, M, tilt = link.ready([name])[name]; state, turn, climb = link.CLIPS[name]; q = link.LINKS[state]; st = place(J, np.linalg.inv(tilt)[:, None] @ M, False); sc = surge(st, turn, climb) if state == 'surge_up' else struck(st, turn, climb) if state == 'hit_air' else risen(st, turn, climb) if state == 'water_off' else rider.mixed(score('flap_hard', st, turn, .7), surge(st, turn, climb, swoop.LATE), rider.smooth_all(st.t, 0., .35)) if state == 'leap_fly' else rider.mixed(score(q['a'], st, turn, climb), score(q['b'], st, *link.under(q['b'], turn, climb)), link.course(state)[2])
    else:
        J, M, tilt, up, loop, _ = single(name); st = place(J, np.linalg.inv(tilt)[:, None] @ M, loop)
        if name in swoop.ROLLS:
            sc = rolled(st, swoop.ROLLS[name])
        elif name in crash.MOVES:
            sc = thrown(st, name == 'crash')
        elif name in water.MOVES:
            sc = plunged(st)
        elif name in stand.MOVES:
            W = M.copy(); W[:, :, 1, 3] += up[:, None]; sc = dict(takeoff=rise, landing=settle)[name](st, place(J, W, False), np.degrees(np.arctan2(tilt[:, 1, 2], tilt[:, 2, 2])))
        else:
            run = ground.RUN.get(name); sc = (RUNS[name] if run else next(f for g, f in GAITS.items() if name.startswith(g)))(st, ground.steps(run['clip'] if run else name).get('stride'))
    rep = {}; out = np.zeros((len(M), b.n, 4, 4))
    for i, (q, t) in enumerate(rider.play(b, sc, rep)):
        A, P = b.fk([R.mat(x) for x in q], t); out[i, :, :3, :3] = np.array(A); out[i, :, :3, 3] = np.array(P) + rider.ATTACH; out[i, :, 3, 3] = 1
    return out, rep


def _make(a):
    n, k = a; W, rep = joints(body(), n); f = os.path.join(fly.KEEP, f'{n}.rider.npz'); np.savez(f + f'.{os.getpid()}.part.npz', key=k, W=W.astype('f4')); os.replace(f + f'.{os.getpid()}.part.npz', f); return n, {x: round(float(v), 3) for x, v in rep.items()}


def own(name):
    """Work on one seat leaves the others as they are."""
    import hashlib
    b = open(os.path.join(HERE, 'seat.py'), encoding='utf-8').read().split('\n\n\n'); air = name in fly.CLIPS or name in link.CLIPS; skip = ('def rise(', 'def settle(', 'def thrown(', 'def plunged(', 'def turned(', 'GAITS =', 'def single(', 'def own(', 'def joints(', 'def ready(', 'def _make(', "if __name__"); skip = skip if name in link.CLIPS and link.CLIPS[name][0] == 'hit_air' else (*skip, 'def struck('); skip = skip if name in link.CLIPS and link.CLIPS[name][0] == 'water_off' else (*skip, 'def risen(', 'def afloat('); mine = dict(takeoff='def rise(', landing='def settle(', crash='def thrown(', crash_down='def thrown(', water_in='def plunged(').get(name, 'GAITS =')
    return hashlib.sha256('\n'.join(x for x in b if not x.startswith(skip) or (not air and x.startswith((mine, 'def turned(', *(('def afloat(',) if name in water.MOVES else ()))))).encode()).hexdigest()[:8]


def ready(names):
    fly.ready([n for n in names if n in fly.CLIPS]); k = {n: (fly.key(n) if n in fly.CLIPS else link.key(n) if n in link.CLIPS else single(n)[-1]) + own(n) for n in names}; f = lambda n: os.path.join(fly.KEEP, f'{n}.rider.npz'); old = [(n, k[n]) for n in names if not os.path.exists(f(n)) or str(np.load(f(n))['key']) != k[n]]
    for n, rep in fly.each(_make, old):
        print('RIDER', n, rep, flush=True)
    return {n: np.load(f(n))['W'].astype(float) for n in names}


if __name__ == '__main__':
    ready(sys.argv[1:] or list(fly.CLIPS))
