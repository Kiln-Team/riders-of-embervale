# SPDX-License-Identifier: MIT
"""The horse's own clips with wings on: every clip of a warhorse-clips.glb is taken as it is, joint for joint, and the closed wings are laid over it. They hang on the shoulder like the weight they are:
they lag, sink and rise with the gait, open for balance in a jump, a hard stop and a rear, and keep off the hind plates where the body bends sideways. HORSE has to name the horse they are made from (README.md).
That horse can't swim: the clips in the water (WET) are taken from the one in models/ today.

python3 ground.py [clip ...] builds them into the scratch folder."""
import hashlib
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import fly
import stroke
import wing
from look import glbz

R, FPS, D = fly.R, fly.FPS, dict
SOURCE = os.environ.get('HORSE_CLIPS', os.path.join(fly.horsekit.HORSE, 'models', 'warhorse-clips.glb')); STEPS = os.path.join(os.path.dirname(SOURCE), 'footfalls.json')
WATER, SPLASHES = (os.path.join(fly.horsekit.MODELS, n) for n in ('warhorse-clips.glb', 'footfalls.json'))
WILD = ('buck', 'graze_', 'walk_low', 'uneasy', 'startle', 'shake', 'eat_hand')              # the clips of a wild horse, and of its first rider: unbroken.py makes the wild pegasus's, into a file of their own
CLOSED = D(fold=1.)                                               # exactly the closed wing of stage 1
# seconds -> how the wings are held; between the rows it runs smoothly. `at` a clip's start and end they have to meet the clips around it: closed, or as in `fall`
AIR = D(fold=.32, raise_=19., sweep=-3., twist=6., fan=1.0, bend=6., thumb=6.)
HIGH = D(fold=.08, raise_=46., sweep=-8., twist=11., fore_up=8., hand_up=5., fan=1.12, bend=8., thumb=14.)
AFLOAT = D(fold=.78, raise_=38., sweep=-1., fore_up=8., elbow=-16., hand_up=2., trail=3., tert=-26., thumb=2.)          # in the water, like a swan's: over the back, out of the wet; the inner feathers make room for the rider's elbows, 5 cm at least
INSIDE = D(AFLOAT, raise_=41., sweep=2., fore_up=15.)                            # the wing on the inside of a turn, where the horse leans: higher
LIMP = D(fold=.50, raise_=-70., sweep=6., fore_up=-6., hand_up=-6., bend=-10., trail=-4.)
OPEN = D(
    jump={0: CLOSED, .20: D(fold=.66, raise_=9., sweep=-4., thumb=4.), .48: D(AIR, raise_=23.), .70: AIR},
    fall={0: AIR, 1.2: AIR},
    land={0: AIR, .13: D(fold=.22, raise_=31., sweep=-9., twist=16., fan=1.1, bend=12., thumb=16.), .40: D(fold=.62, raise_=12., sweep=-4., twist=6.), .75: CLOSED},
    leap={0: CLOSED, .22: D(fold=.64, raise_=10., sweep=-5., thumb=5.), .54: D(AIR, raise_=23.), .80: AIR},
    land_run={0: AIR, .12: D(fold=.36, raise_=24., sweep=-6., twist=9., fan=1.05, bend=9., thumb=10.), .40: D(fold=.76, raise_=6., sweep=-2.), .667: CLOSED},
    stop={0: CLOSED, .20: D(fold=.70, raise_=9., sweep=-5., twist=5., thumb=5.), .42: D(fold=.50, raise_=18., sweep=-9., twist=12., fan=1.05, bend=8., thumb=12.), .72: D(fold=.78, raise_=6., sweep=-3.), 1.15: CLOSED},
    stop_short={0: CLOSED, .20: D(fold=.78, raise_=7., sweep=-4., twist=4., thumb=4.), .42: D(fold=.64, raise_=13., sweep=-7., twist=9., fan=1.03, bend=6., thumb=9.), .72: D(fold=.84, raise_=5., sweep=-2.), 1.12: CLOSED},
    # at rest, while it looks about: up and half open, then as wide and high as they go, slowly down until they lie level, a shake (SHAKE), and closed again
    idle_look={0: CLOSED, .35: CLOSED, .95: D(fold=.62, raise_=15., sweep=-6., twist=6., thumb=6.), 1.75: D(fold=.04, raise_=40., sweep=-10., twist=8., fore_up=6., hand_up=6., fan=1.12, bend=-2., thumb=14.), 2.45: D(fold=.0, raise_=36., sweep=-9., twist=6., fore_up=4., hand_up=4., fan=1.15, bend=6., thumb=12.),
               3.45: D(fold=.04, raise_=13., sweep=-3., twist=4., fan=1.06, bend=4., thumb=6.), 4.15: D(fold=.16, raise_=17., sweep=-4., twist=5., fan=1.02, bend=3., thumb=6.), 4.95: D(fold=.70, raise_=11., sweep=-4., thumb=3.), 5.75: CLOSED, 6.4: CLOSED},
    rear={0: CLOSED, .32: D(fold=.74, raise_=9., sweep=-4.), .72: HIGH, .98: D(HIGH, raise_=52., bend=2.), 1.22: D(HIGH, raise_=30., fore_up=2., bend=17., twist=4.), 1.50: D(fold=.30, raise_=16., sweep=-4., twist=6., bend=6.), 1.95: D(fold=.82, raise_=5., sweep=-2.), 2.5: CLOSED},
    kick={0: CLOSED, .22: D(fold=.86, raise_=4., sweep=-3.), .52: D(fold=.56, raise_=17., sweep=-7., twist=8., thumb=8.), .95: D(fold=.84, raise_=5., sweep=-2.), 1.45: CLOSED},
    # it falls on its right side: that wing has to be shut before the body lands on it, the left one goes limp and slides over the belly to the ground
    death=({0: CLOSED, .22: D(fold=.60, raise_=16., sweep=-5., thumb=6.), .66: D(fold=.42, raise_=30., sweep=-6., bend=8., thumb=8.), 1.20: D(fold=.44, raise_=14., bend=10.), 1.45: D(fold=.46, raise_=-10., bend=8.), 1.72: D(fold=.48, raise_=-52., bend=6.), 1.86: D(LIMP, raise_=-74., bend=-2.), 2.10: D(LIMP, raise_=-68.), 2.45: LIMP, 3.2: LIMP},
           {0: CLOSED, .22: D(fold=.66, raise_=13., sweep=-4., thumb=6.), .56: D(fold=.80, raise_=5.), .92: CLOSED, 3.2: CLOSED}),
    rise=({0: LIMP, .20: D(LIMP, raise_=-58.), .60: D(fold=.76, raise_=-6., bend=-2.), .95: D(fold=.72, raise_=7., sweep=-3.), 1.50: D(fold=.56, raise_=17., sweep=-6., twist=6., thumb=7.), 2.05: D(fold=.86, raise_=5., sweep=-2.), 2.8: CLOSED},
          {0: CLOSED, .60: CLOSED, 1.05: D(fold=.86, raise_=5., sweep=-3.), 1.50: D(fold=.58, raise_=16., sweep=-6., twist=6., thumb=7.), 2.05: D(fold=.86, raise_=5., sweep=-2.), 2.8: CLOSED}),
    swim={0: AFLOAT, 1.: AFLOAT}, tread={0: AFLOAT, 1.: AFLOAT}, wade={0: AFLOAT, 1.: AFLOAT},
    swim_left=({0: INSIDE, 1.: INSIDE}, {0: AFLOAT, 1.: AFLOAT}), swim_right=({0: AFLOAT, 1.: AFLOAT}, {0: INSIDE, 1.: INSIDE}),
    hit={0: CLOSED, .11: D(fold=.78, raise_=9., sweep=-4., thumb=5.), .36: D(fold=.90, raise_=3., sweep=-1.), .80: CLOSED})
# Leaving and meeting the ground at a run: the horse's gallop under beating wings, one beat to a stride. -> clip, strides in it, how strong the beat, what the wings do besides, nose up, lift
RUN = D(takeoff_run=D(clip='gallop', strides=6, power=1.12, wings=D(sweep=-3., twist=4., fan=.03, thumb=5.), pitch=7., lift=.16),
        touchdown_run=D(clip='gallop_slow', strides=6, power=.62, wings=D(raise_=17., sweep=-9., twist=13., fan=.08, bend=5., trail=5., thumb=16.), pitch=9., lift=.20))
SHAKE = D(idle_look=(3.35, 4.45, 5.2, D(raise_=4.5, twist=6., hand_up=5., trail=3.5, bend=3.)))   # from, until, times a second, how far
WET = ('swim', 'tread', 'wade')
WAYS = ('_slow', '_fast', '_left', '_right', '_off')                # another speed, side or lead of a clip holds the wings alike
LOOSE = D(walk=.004, trot=.012, canter=.020, gallop=.026)           # how far the wing is let go at least while the gait shakes it


def smooth(rows, t):
    """The rows of OPEN at time t: monotone between them and at rest at both ends."""
    x = sorted(rows); out = {}; keys = {k for r in rows.values() for k in r}
    for k in keys:
        base = {'fan': 1.}.get(k, 0.); y = np.array([rows[a].get(k, base) for a in x], float); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
        for i in range(1, len(x) - 1):
            if d[i - 1] * d[i] > 0:
                a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; m[i] = (a + b) / (a / d[i - 1] + b / d[i])
        i = int(np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(h) - 1)); s = min(max((t - x[i]) / h[i], 0.), 1.); out[k] = float((2 * s**3 - 3 * s**2 + 1) * y[i] + (s**3 - 2 * s**2 + s) * h[i] * m[i] + (3 * s**2 - 2 * s**3) * y[i + 1] + (s**3 - s**2) * h[i] * m[i + 1])
    return out


def hang(pull, loop, hertz=2.3, damp=.42):
    """A weight on a spring under a pull (in g), frame by frame: + when it is pressed down. A loop runs until it repeats."""
    w = 2 * math.pi * hertz; x = v = 0.; out = np.zeros(len(pull)); n = 6; dt = 1 / FPS / n
    for turn in range(5 if loop else 1):
        for i, p in enumerate(pull[:-1] if loop else pull):
            out[i] = x
            for _ in range(n):
                v += dt * (w * w * (p - x) - 2 * damp * w * v); x += dt * v
    if loop:
        out[-1] = out[0]
    return out


def shaken(B, loop):
    """What the shoulder does to each wing: pull upward and to the wing's outside, in g, in the frame of the back."""
    out = []
    for s in (1, -1):
        p = B[:, :3, :3] @ (np.array([s * 1., 2., .35])) + B[:, :3, 3]; q = np.concatenate([p[-7:-1], p, p[1:7]]) if loop else np.concatenate([np.repeat(p[:1], 6, 0), p, np.repeat(p[-1:], 6, 0)]); k = np.exp(-.5 * (np.arange(-4, 5) / 1.7) ** 2); k /= k.sum(); q = np.stack([np.convolve(q[:, i], k, 'same') for i in range(3)], 1)
        a = np.gradient(np.gradient(q, axis=0), axis=0)[6:-6] * FPS * FPS / 9.81; a = np.einsum('nji,nj->ni', B[:, :3, :3], a); out.append((a[:, 1], a[:, 0] * s))
    return out


def bent(M, J):
    """How far the croup swings toward each wing, metres, against the standing animal: [frame, (left, right)]"""
    a, b = J.index('spine_006'), J.index('spine_002'); T = np.linalg.inv(M[:, a]) @ M[:, b]; at = np.array([0, 1.75, -.55]); x = (T[:, :3, :3] @ at + T[:, :3, 3])[:, 0]; return np.stack([np.maximum(x, 0), np.maximum(-x, 0)], 1)


def plain(name):
    while w := next((w for w in WAYS if name.endswith(w)), None):
        name = name[:-len(w)]
    return name


def wet(name):
    return plain(name) in WET


def layer(name, M, J, loop):
    """Controls of the left and the right wing for every frame."""
    B = M[:, J.index('spine_006')]; n = len(M); pulls = shaken(B, loop); near = bent(M, J); rows = OPEN.get(name) or OPEN.get(plain(name)); gait = next((g for g in LOOSE if name.startswith(g)), None); base = LOOSE.get(gait, 0.); afloat = wet(name); out = []      # over the back they are far from the hind plates
    for s in (0, 1):
        up, side = hang(pulls[s][0], loop), hang(pulls[s][1], loop, 1.9); lag = (np.append(np.roll(up[:-1], -1) - np.roll(up[:-1], 1), up[1] - up[-2]) / 2 if loop else np.gradient(up)) * FPS; ctl = []
        for i in range(n):
            c = smooth(rows[s] if isinstance(rows, tuple) else rows, i / FPS) if rows else D(CLOSED); shut = c['fold']; c = D(raise_=0., sweep=0., fore_up=0., trail=0., bend=0.) | c
            loose = base + .020 * abs(math.tanh(up[i])) * min(1., 12 * base + .3); c['fold'] = min(shut, 1.) - loose * shut
            c['raise_'] -= (1.6 * shut + 3.4 * (1 - shut)) * math.tanh(up[i] / 1.6) * 1.6; c['sweep'] -= 1.5 * math.tanh(side[i]) + (0. if afloat else 95 * near[i, s] * shut); c['trail'] -= .30 * lag[i] * (.35 + .65 * (1 - shut)); c['bend'] += 3.0 * up[i] * (1 - shut) + .8 * up[i] * shut; ctl.append(c)
        out.append(ctl)
    return out


def flutter(name, t, T):
    """In a long fall the half open wings keep working. A stretch ends in a shake."""
    if name in SHAKE:
        a, b, hertz, far = SHAKE[name]; w = math.sin(math.pi * min(max((t - a) / (b - a), 0.), 1.)) ** 2; return {k: w * v * math.sin(2 * math.pi * (hertz * (t - a) - lag)) for (k, v), lag in zip(far.items(), (0., .10, .22, .30, .36))}
    return {k: (stroke.BEAT[k](2 * t / T % 1) - stroke.STILL[k]) * .16 for k in ('raise_', 'fore_up', 'hand_up', 'bend', 'trail', 'twist')} if name == 'fall' else {}


def beating(name, M, J):
    """Controls of both wings for a running clip: the wings press while the gallop would let the forehand sink, so that stroke and stride lift together."""
    r = RUN[name]; n = len(M) - 1; y = (M[:-1, J.index('spine_006')] @ np.array([0, 2., .3, 1]))[:, 1]; z = np.exp(-2j * np.pi * r['strides'] * np.arange(n) / n); h = np.array([stroke.HEAVE(p) for p in np.arange(n) / n]); shift = (np.angle((y * z).sum()) - np.angle((h * np.exp(-2j * np.pi * np.arange(n) / n)).sum())) / (2 * math.pi); out = []
    for i in range(n + 1):
        c = stroke.wing((r['strides'] * i / n + shift) % 1, r['power']); out.append(fly.add(c, **r['wings']))
    return out, shift


def source(name):
    c = glbz.Clips(WATER if wet(name) else SOURCE); inv = {n: m for n, m in zip(*(lambda s: ([c.J['nodes'][i]['name'] for i in s['joints']], np.linalg.inv(np.linalg.inv(c.acc(s['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)))))(c.J['skins'][0]))}; inv = {n: m for n, m in inv.items() if '_sole_' not in n} if wet(name) else fly.horsekit.flat_legs(inv); return c, inv       # a move from the bind pose is the same whichever way the joint's axes lie


def make(c, inv, name):
    """[frame, joint, 4, 4] moves from the bind pose, horse and wings, and the joint names."""
    run = RUN.get(name); own, name = name, run['clip'] if run else name; loop = steps(name)['loop']; T = c.length(name); n = round(T * FPS); J = list(inv); W = [c.world(name, i / FPS) for i in range(n + 1)]; M = np.array([[w[j] @ inv[j] for j in J] for w in W]); L, Rr = (beating(own, M, J)[0],) * 2 if run else layer(name, M, J, loop); k = J.index('spine_006'); out = []
    for i in range(n + 1):
        f = flutter(name, i / FPS, T); l, r = ({x: c_.get(x, 0.) + f.get(x, 0.) for x in {*c_, *f}} for c_ in (L[i], Rr[i])); w = wing.pose(l, r, body=M[i, k]); out.append([w[j] for j in wing.JOINTS])
    M = np.concatenate([M, np.array(out)], 1)
    if run:                                                        # nose up about the middle, high enough for the hind hooves
        M = R.about(R.PIVOT, R.euler(run['pitch'], 0, 0), (0, run['lift'], 0)) @ M
    return J + list(wing.JOINTS), M, (L, Rr)


def _make(name):
    c, inv = source(name); J, M, _ = make(c, inv, name); os.makedirs(fly.KEEP, exist_ok=True); f = os.path.join(fly.KEEP, f'ground.{name}.npz'); np.savez(f + f'.{os.getpid()}.part.npz', key=key(wet(name)), names=J, M=M, tilt=np.zeros(0)); os.replace(f + f'.{os.getpid()}.part.npz', f); return name


def key(afloat=False):
    h = hashlib.sha256()
    for p in (__file__, os.path.join(HERE, '..', 'wing.py'), os.path.join(HERE, 'stroke.py'), *((WATER, SPLASHES) if afloat else (SOURCE, STEPS))):
        h.update(open(p, 'rb').read())
    return h.hexdigest()[:12]


def beat_at(name, since):
    """Where in a beat (0 to 1) the wings of a running clip stand `since` seconds after it began."""
    r = RUN[name]
    if name not in _SHIFT:
        J, M = ready([r['clip']])[r['clip']]; _SHIFT[name] = beating(name, M, J)[1] % 1
    return (r['strides'] * since / steps(r['clip'])['seconds'] + _SHIFT[name]) % 1


_SHIFT = {}


def steps(name):
    return json.load(open(SPLASHES if wet(name) else STEPS))['clips'][name]


def names():
    return [n for f, w in ((STEPS, False), (SPLASHES, True)) for n in json.load(open(f))['clips'] if wet(n) == w and not n.startswith(WILD)] + list(RUN)


def ready(want):
    f = lambda n: os.path.join(fly.KEEP, f'ground.{n}.npz'); k = {w: key(w) for w in {wet(n) for n in want}}; old = [n for n in want if not os.path.exists(f(n)) or str(np.load(f(n))['key']) != k[wet(n)]]
    fly.each(_make, old)
    return {n: (lambda z: ([str(x) for x in z['names']], z['M']))(np.load(f(n))) for n in want}


if __name__ == '__main__':
    print(len(ready(sys.argv[1:] or names())), 'clips')
