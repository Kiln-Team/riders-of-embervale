# SPDX-License-Identifier: MIT
"""What a wild pegasus does, and one that has its first rider: the wild horse's clips joint for joint (models/warhorse-clips.glb, as the clips in the water: ground.py, WET), with wings that take part.

  graze_wide, graze_lift, walk_low   closed, and they breathe; a shrug that settles the feathers, first one wing, then the other; once it stretches a wing back along the flank, as a bird does
  uneasy, uneasy_left, _right        half open and tense, ready to go; they twitch at every snort
  startle, _left, _right             flung open, one hard beat as it pushes off, and left half open: a take-off or a canter goes on from there; the knees give as the forelegs land (KNEES)
  shake                              let loose, rattled by the trunk, closed twice before they lie right
  eat_hand                           a hand's breadth open while it doesn't trust you, and closed as it chews
  buck_...                           every throw begins and ends in GATHER, so that they follow each other in any order like the horse's; between them the wings beat for balance

The lengths are the horse's to the frame: the bucking runs by the server's clock, with the rider's own poses on it.

python3 unbroken.py [clip ...] builds them into the scratch folder; write_clips.py wild writes models/pegasus-wild-clips.glb."""
import hashlib
import json
import math
import os
import subprocess
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import fly
import ground
import horsekit
import wing
from look import glbz

R, FPS, D, TAU = fly.R, fly.FPS, dict, 2 * math.pi
SOURCE, STEPS = ground.WATER, ground.SPLASHES
CLOSED = ground.CLOSED
GATHER = D(fold=.60, raise_=13., sweep=-6., twist=5., fore_up=3., thumb=7., bend=2.)                      # held off the flanks, elbows high: the instant before a throw
TENSE = D(fold=.70, raise_=10., sweep=-5., twist=4., fore_up=2., thumb=6.)                                # uneasy
READY = D(fold=.46, raise_=24., sweep=-7., twist=8., fore_up=4., fan=1.03, bend=5., thumb=9.)             # the last instant of the startle
UP = D(fold=.04, raise_=50., sweep=-9., twist=12., fore_up=9., hand_up=6., fan=1.12, bend=2., thumb=14.)
DOWN = D(fold=.10, raise_=-7., sweep=4., twist=-5., fore_up=-3., hand_up=-4., fan=1.06, bend=17., thumb=4.)
up = lambda w, **k: D({n: 1. * v if n in ('fan', 'fold') else v * w for n, v in UP.items()}, **k)
down = lambda w, **k: D({n: 1. * v if n in ('fan', 'fold') else v * w for n, v in DOWN.items()}, **k)
swap = lambda rows: (rows[1], rows[0])

# seconds -> how both wings are held, or (the left one, the right one): the rows of ground.OPEN
_aside = ({0: CLOSED, .10: D(fold=.90, raise_=3.), .36: D(fold=.52, raise_=20., sweep=-6., twist=7., fore_up=3., thumb=9.), .74: D(fold=.60, raise_=14., sweep=-6., twist=6., thumb=8.), 1.05: D(fold=.62, raise_=16., sweep=-6., twist=6., thumb=8.), 2.05: D(TENSE, fold=.72), 2.72: D(fold=.93, raise_=2.), 3.2: CLOSED},
          {0: CLOSED, .10: D(fold=.88, raise_=4.), .34: D(fold=.36, raise_=31., sweep=-8., twist=9., fore_up=5., fan=1.04, thumb=11.), .70: D(fold=.52, raise_=17., sweep=-6., twist=6., thumb=8.), 1.05: D(fold=.58, raise_=18., sweep=-6., twist=6., thumb=8.), 2.10: D(TENSE, fold=.70), 2.80: D(fold=.93, raise_=2.), 3.2: CLOSED})
_off = ({0: CLOSED, .11: D(fold=.78, raise_=8., sweep=-4., thumb=6.), .35: D(UP, fold=.22, raise_=42.), .52: D(UP, fold=.12, raise_=45.), .78: D(DOWN, fold=.26, raise_=2., bend=13.), 1.00: D(READY, fold=.52, raise_=15.), 1.30: READY},          # thrown round to the left: the left wing is the inner one,
        {0: CLOSED, .11: D(fold=.76, raise_=9., sweep=-4., thumb=6.), .36: D(UP, fold=.10, raise_=50.), .56: D(UP, fold=.02, raise_=55.), .82: D(DOWN, raise_=-6.), 1.02: D(READY, fold=.40, raise_=16.), 1.30: READY})                                       # the right one swings wide
_kick = ({0: GATHER, .17: up(.72, fold=.22), .37: down(.55, fold=.30), .58: up(.80, fold=.26), .84: down(.2, fold=.46, raise_=8., bend=7.), 1.05: GATHER},          # to the left: the left wing stays close,
         {0: GATHER, .19: up(.95, fold=.08), .41: down(1.05), .64: up(1.05, fold=.06), .86: down(.4, fold=.36, raise_=4., bend=10.), 1.05: GATHER})                   # the right one reaches out and beats hard
OPEN = D(
    graze_wide={0: CLOSED, 13.2: CLOSED}, walk_low={0: CLOSED, 6.: CLOSED},
    # head up to look about: the wings come off the flanks, and lie down again with the head
    graze_lift={0: CLOSED, 5.35: CLOSED, 6.15: D(fold=.86, raise_=5., sweep=-3., thumb=3.), 7.15: D(fold=.86, raise_=5., sweep=-3., thumb=3.), 7.45: D(fold=.76, raise_=9., sweep=-4., twist=3., thumb=5.), 8.25: D(fold=.82, raise_=6., sweep=-3., thumb=4.), 9.3: CLOSED, 15.6: CLOSED},
    uneasy={0: TENSE, 7.2: TENSE}, uneasy_left=_aside, uneasy_right=swap(_aside),
    startle={0: CLOSED, .11: D(fold=.76, raise_=9., sweep=-4., thumb=6.), .35: D(UP, fold=.10, raise_=48.), .54: UP, .82: DOWN, 1.05: D(READY, fold=.40, raise_=15.), 1.30: READY}, startle_left=_off, startle_right=swap(_off),
    shake={0: CLOSED, .30: D(fold=.92, raise_=3.), .72: D(fold=.62, raise_=13., sweep=-5., thumb=5.), 1.55: D(fold=.58, raise_=14., sweep=-5., thumb=5.), 1.98: D(fold=.86, raise_=4., sweep=-2.), 2.20: D(fold=.78, raise_=8., sweep=-3., thumb=3.), 2.58: CLOSED, 2.7: CLOSED},
    eat_hand={0: CLOSED, .70: D(fold=.84, raise_=6., sweep=-3., thumb=4.), 1.45: D(fold=.86, raise_=5., sweep=-3., thumb=3.), 2.9: D(fold=.95, raise_=2., sweep=-1.), 3.5: CLOSED, 4.5: CLOSED},
    buck_in={0: CLOSED, .16: D(fold=.80, raise_=7., sweep=-3., thumb=5.), .42: D(fold=.42, raise_=26., sweep=-8., twist=9., fore_up=5., thumb=10.), .7167: GATHER},
    buck_set={0: GATHER, 1.2: GATHER},
    buck={0: GATHER, .17: up(.88, fold=.12), .38: down(.95), .60: up(1.0, fold=.08), .82: down(.35, fold=.38, raise_=5., bend=9.), 1.: GATHER},
    buck_left=_kick, buck_right=swap(_kick),
    # it stands up: high and wide, and one long beat as it comes down
    buck_up={0: GATHER, .20: D(fold=.34, raise_=30., sweep=-9., twist=9., fore_up=5., bend=5., thumb=12.), .44: D(UP, raise_=56.), .70: D(DOWN, raise_=-10., bend=19.), .90: D(fold=.36, raise_=8., sweep=-3., twist=3., bend=7., thumb=6.), 1.10: GATHER},
    buck_hop={0: GATHER, .16: up(.70, fold=.24), .38: down(.70, fold=.18), .56: D(fold=.40, raise_=20., sweep=-6., twist=6., fore_up=3., bend=6., thumb=8.), .80: GATHER},
    # it has given in: once more up and wide, a long breath, and they close
    buck_won={0: GATHER, .34: D(fold=.44, raise_=22., sweep=-7., twist=7., fore_up=4., thumb=9.), .95: D(fold=.10, raise_=37., sweep=-9., twist=8., fore_up=6., hand_up=5., fan=1.10, bend=1., thumb=13.), 1.55: D(fold=.22, raise_=20., sweep=-5., twist=5., fan=1.03, bend=6., thumb=8.), 2.25: D(fold=.80, raise_=7., sweep=-3., thumb=3.), 2.80: CLOSED, 4.2: CLOSED})

LIFT = D(fold=-.17, raise_=8.5, sweep=-3.5, twist=2., thumb=4.)     # a shrug: the shoulder goes up, the feathers fall into place
# clip -> (second, +1 the left wing | -1 the right one | 0 both, how much)
SHRUGS = D(graze_wide=((4.55, 1, 1.), (4.80, -1, .75), (10.35, 0, .8)), graze_lift=((3.75, -1, .8), (14.55, 0, .7)), walk_low=((2.95, 1, .7), (3.15, -1, .7)), uneasy=((1.00, 0, .75), (2.85, 1, .35), (5.45, -1, .8)), eat_hand=((3.72, 0, .55),),
           uneasy_left=((1.03, 0, .45),), uneasy_right=((1.03, 0, .45),), buck_won=((3.42, 1, .7), (3.52, -1, .8)))
STRETCH = D(graze_lift=(9.95, 12.55, 1))                            # from, until, which wing: slowly out and back along the flank, held, and folded
REACH = D(fold=-.62, raise_=11., sweep=17., twist=-3., fore_up=2., hand_up=3., fan=.10, bend=4., thumb=5.)
BREATH = D(graze_wide=(4.4, .9), graze_lift=(5.2, .9), walk_low=(3., .8), uneasy=(1.8, 1.5), uneasy_left=(1.6, 1.0), uneasy_right=(1.6, 1.0), eat_hand=(2.25, 1.), shake=(2.7, 1.), buck_set=(.6, 1.6), buck_won=(.84, 1.3))      # seconds, how much: as the trunk breathes
RATTLE = D(shake=(.70, 1.12, 1.62, 2.08, 4.3))                      # from, full, until, end, times a second
LIES = D(graze_wide=.8, graze_lift=.8, walk_low=.8, eat_hand=.8)     # with the neck in the grass the breast tips forward; a closed wing stays on the back as far as this, or its tips would stand up behind like a fin
THROWS = ('buck', 'buck_left', 'buck_right', 'buck_up', 'buck_hop')
bump = R.bump
RIGHT = {wing.NAME(j, 'R') for j in wing.ORDER}


def alive(name, t, s):
    """What wing s (+1 left, -1 right) does besides at time t."""
    c = {}; more = lambda q, w: fly.add(c, **{k: v * w for k, v in q.items()})
    if name in BREATH:
        T, much = BREATH[name]; q = math.sin(TAU * t / T - .5); more(D(raise_=.8, sweep=-.5, trail=.5), much * q)
    for at, side, much in SHRUGS.get(name, ()):
        if side in (0, s):
            late = .05 if side == 0 and s < 0 else 0.; more(LIFT, much * (bump(t, at + late, at + late + .20, at + late + .30, at + late + .74) - .16 * bump(t, at + late + .62, at + late + .80, at + late + .86, at + late + 1.15)))
            f = bump(t, at + late + .16, at + late + .30, at + late + .50, at + late + .90); more(D(twist=1.5, trail=1.2, hand_up=1.2), much * f * math.sin(TAU * 7.5 * t + s))           # the feathers rustle into place
    if name in STRETCH and STRETCH[name][2] == s:
        a, b, _ = STRETCH[name]; more(REACH, bump(t, a, a + 1.05, b - .85, b)); f = bump(t, a + .80, a + 1.10, b - 1.05, b - .75); more(D(raise_=.5, twist=.9, hand_up=1.0), f * math.sin(TAU * 6. * t))                                            # it trembles at the end of its reach
    if name in RATTLE:
        a, b, e, z, f = RATTLE[name]; q = bump(t, a, b, e, z); w = lambda late: math.sin(TAU * f * (t - .42) - 2.5 - late)               # the trunk throws them (art/anim/herd.py: `roll`), one up while the other goes down; the tips come last
        more(D(raise_=6.5), q * s * w(.5)); more(D(twist=5.), q * s * w(.9)); more(D(hand_up=6.), q * s * w(1.5)); more(D(bend=4., trail=3.5), q * w(1.9)); more(D(fold=.03), q * w(1.1))
    if name in ('uneasy', 'buck_set'):                               # the muscles are hard: a quick small tremble that comes and goes, and repeats with the clip
        T = D(uneasy=7.2, buck_set=1.2)[name]; more(D(raise_=.35, twist=.6, hand_up=.7), (.55 + .45 * math.sin(TAU * t / T + 1.3 * s)) * math.sin(TAU * round(8.3 * T) * t / T + s))
    return c


def quiet(name, T):
    """How much of its own weight a wing shows at time t: none where a clip has to meet another in one and the same pose."""
    a, b = name in THROWS or name == 'buck_won', name in THROWS or name == 'buck_in'
    return lambda t: (R.smooth(t, 0., .12) if a else 1.) * (1 - R.smooth(t, T - .12, T) if b else 1.)


def base(name, m, J, c):
    """The frame a wing hangs in: the breast's, turned back towards the croup's as far as the wing is shut."""
    a = m[J.index('spine_006')]; w = LIES.get(name, 0.) * min(max(c['fold'], 0.), 1.)
    if not w:
        return a
    f = a[:3, :3].T @ m[J.index('spine_002')][:3, 2]; return a @ R.about(np.array([0., wing.S[1], wing.S[2]]), R.Rx(-w * math.degrees(math.atan2(f[1], f[2]))))


def layer(name, M, J, loop):
    """Controls of the left and the right wing for every frame: the rows, the weight on the shoulder (ground.layer) and what is alive in them."""
    n = len(M); T = (n - 1) / FPS; B = M[:, J.index('spine_006')]; pulls = ground.shaken(B, loop); near = ground.bent(M, J); rows = OPEN[name]; loose = .006 if name == 'walk_low' else 0.; own = quiet(name, T); out = []
    for i, s in enumerate((1, -1)):
        x, side = ground.hang(pulls[i][0], loop), ground.hang(pulls[i][1], loop, 1.9); lag = (np.append(np.roll(x[:-1], -1) - np.roll(x[:-1], 1), x[1] - x[-2]) / 2 if loop else np.gradient(x)) * FPS; ctl = []
        for f in range(n):
            t = f / FPS; w = own(t); c = D(raise_=0., sweep=0., fore_up=0., trail=0., bend=0.) | ground.smooth(rows[i] if isinstance(rows, tuple) else rows, t); c = fly.add(c, **alive(name, t, s)); shut = min(max(c['fold'], 0.), 1.); q = w * math.tanh(x[f] / 1.6) * 1.6
            c['fold'] = min(c['fold'], 1.) - (loose + .020 * abs(math.tanh(x[f])) * (.3 + 12 * loose) * w) * shut; c['raise_'] -= (1.6 * shut + 3.4 * (1 - shut)) * q; c['sweep'] -= 1.5 * w * math.tanh(side[f]) + 95 * near[f, i] * shut * w
            c['trail'] -= .30 * w * float(np.clip(lag[f], -14, 14)) * (.35 + .65 * (1 - shut)); c['bend'] += w * float(np.clip(x[f], -2.5, 2.5)) * (3.0 * (1 - shut) + .8 * shut); ctl.append(c)
        out.append(ctl)
    return out


def names():
    return [n for n in json.load(open(STEPS))['clips'] if n.startswith(ground.WILD)]


def steps(name):
    return json.load(open(STEPS))['clips'][name]


def source():
    c = glbz.Clips(SOURCE); j = c.J['skins'][0]; inv = {c.J['nodes'][i]['name']: np.linalg.inv(np.linalg.inv(m)) for i, m in zip(j['joints'], c.acc(j['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1))}
    old = ground.source('idle')[1]; return c, {n: m for n, m in inv.items() if n in old}          # not the soles, and not the joints of the armours: art/anim/armour_joints.py puts those in


KNEES = os.path.join(horsekit.ROOT, 'art', 'anim', 'soft_knees.py')           # the horse's snap straight in one and a half pictures


def soften(name, M, J):
    """The first step of the startle: the joints of the forelegs where soft_knees.py has them otherwise; all the rest stays the horse's."""
    with tempfile.TemporaryDirectory() as d:
        f = os.path.join(d, 'legs.npz'); subprocess.run([sys.executable, KNEES, name, f], check=True, env={k: v for k, v in os.environ.items() if k != 'PYTHONPATH'}); z = np.load(f)
        for k, j in enumerate(str(x) for x in z['names']):
            if j in J:
                M[z['other'][:, k], J.index(j)] = z['M'][z['other'][:, k], k]
    return M


def make(name, c=None, inv=None):
    """[frame, joint, 4, 4] moves from the bind pose, horse and wings, the joint names, and the wings' controls."""
    if c is None:
        c, inv = source()
    n = round(c.length(name) * FPS); J = list(inv); M = np.array([[w[j] @ inv[j] for j in J] for w in (c.world(name, i / FPS) for i in range(n + 1))]); M = soften(name, M, J) if name.startswith('startle') else M; L, r = layer(name, M, J, steps(name)['loop'])
    W = []
    for i in range(n + 1):
        w = wing.pose(L[i], r[i]); a, b = base(name, M[i], J, L[i]), base(name, M[i], J, r[i]); W.append([(b if j in RIGHT else a) @ w[j] for j in wing.JOINTS])
    return J + list(wing.JOINTS), np.concatenate([M, np.array(W)], 1), (L, r)


def _file(name):
    return os.path.join(fly.KEEP, f'unbroken.{name}.npz')


def _make(name):
    J, M, _ = make(name); os.makedirs(fly.KEEP, exist_ok=True); part = _file(name) + f'.{os.getpid()}.part.npz'; np.savez(part, key=key(), names=J, M=M); os.replace(part, _file(name)); return name


def key():
    h = hashlib.sha256()
    for p in (__file__, ground.__file__, os.path.join(HERE, '..', 'wing.py'), SOURCE, STEPS, KNEES, os.path.join(os.path.dirname(KNEES), 'herd.py')):
        h.update(open(p, 'rb').read())
    return h.hexdigest()[:12]


def ready(want):
    k = key(); fly.each(_make, [n for n in want if not os.path.exists(_file(n)) or str(np.load(_file(n))['key']) != k])
    return {n: (lambda z: ([str(x) for x in z['names']], z['M']))(np.load(_file(n))) for n in want}


if __name__ == '__main__':
    print(len(ready(sys.argv[1:] or names())), 'clips')
