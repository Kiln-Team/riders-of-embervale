# SPDX-License-Identifier: MIT
"""The moment before the storm: stalk.py <folder of the clips> [name ...] makes them (it wants stand.npz there), as standing.py and blows.py make theirs and by the same means.
She has chosen one of them. Belly near the ground, neck low and stretched, the head hangs before her as if it were nailed into the air, and behind it the shoulders do the walking; out of that, at once, the bite that kills. And the short roar with a step in it, for whoever thinks it is over.
stalk.py <folder> strip <clip+clip...> <view> <out.jpg> <columns> <second,second,...>; film <clip+clip...> <view> <out.mp4>; check <clip ...>: hands and feet, trunk, what is under the ground, where her jaws are; write <models>: models/dragon-stalk-clips.glb and its rows in the one table. After that size.py, game.py make, game.py install."""
import json, os, subprocess, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
import blows as B_
from standing import A, HZ, FPS, Z, TAILS, STANDS, LINKS, STATES, MOMENTS, WAYS_ON, ROAMS, sm, rad, deg, shakes, wander, cyc, goes, speeds
N_ = S.N_; G_ = .75                                                                         # the mod shows her at three quarters
turned_ = B_.turned_

# ---------------------------------------------------------------------------------------------- the stalk: one hand or foot after the other, three of them always stand; the shoulder over the arm that carries stands up beside her back, the other one hangs. Nothing of that reaches the head
SKIMS, ROUND = .13, .55                                                                      # her hips hang so low that a foot lifted as in her walk would fold the leg shut (the knee flew over the hip): it skims the ground instead and goes round outside
SLOW, CREEPS, BENDS = 2.4, 1.25, 16.                                                        # seconds of a stride, metres a second (of her model), degrees a second in a bend
CREEP = dict(foot_l=(0., 1.36, -1.50, .75, SKIMS), hand_l=(.25, 4.10, 4.30, .75, .52), foot_r=(.5, -1.36, -1.50, .75, SKIMS), hand_r=(.75, -4.10, 4.30, .75, .52))
LONG = [.85 * a + .15 * b for a, b in zip(N_['out'], N_['watch'])]


def creeps(t, root, **k):
    """standing.py's steps, at this stride."""
    was = S.STRIDE, S.STEPS; S.STRIDE, S.STEPS = SLOW, CREEP
    try: out = S.steps(t, root, **k)
    finally: S.STRIDE, S.STEPS = was
    for f, side in (('foot_l', 1), ('foot_r', -1)): out[f][:, 0] += side * ROUND * np.clip(out[f][:, 2] / SKIMS, 0, 1) ** 2
    return out


def prowl(u, P=SLOW, w=0.):
    f = 2 * np.pi * u / P; c_ = lambda ph, k=1: np.cos(k * f - 2 * np.pi * k * ph); o = 0 * u; q_ = w / 20.; end = np.clip((np.arange(16) - 9) / 6, 0, 1) ** 1.4; tip = cyc(u, P, (0, 0), (.50, .1), (.68, 1), (.86, -.35), (1.05, 0), (1.70, .0), (1.86, .8), (2.02, -.25), (2.2, 0), soft=.03); fine = lambda s, *k: wander(u, P, s, k)      # fine: she trembles, eight to twelve times a second; what holds her back wants to go
    left, right = c_(.60), c_(.10)                                                          # her weight over the one arm, over the other
    return dict(creeps(u, lambda t: goes(t, CREEPS, w)), high=2.62 - .07 * c_(.34, 2) + .008 * fine(1, 21, 26), pitch=-2.0 + .9 * c_(.22, 2), roll=8.5 * c_(.58) - 1.5 * q_, yaw=-5. * c_(.22) + 3. * q_, curl=9. * c_(.24) + 5. * q_, side=.42 * c_(.59) + .10 * q_, ahead=.72 + .07 * c_(.12, 2),
                neck=LONG, bend=np.outer(c_(.20), np.sin(np.linspace(0, np.pi, 12))) * 4., mouth=np.stack([1.5 * q_ + .015 * fine(2, 20, 25), 1.62 + .015 * fine(3, 22, 27), 9.75 - .15 * abs(q_) + .015 * fine(4, 19, 24)], 1), look=np.stack([-5. + .35 * fine(5, 21, 26), 15 * q_ + .35 * fine(6, 20, 27), 1.5 * q_ + .8 * fine(7, 19, 23, 28)], 1), jaw=14. + 1.2 * c_(.3, 2) + 1.5 * fine(8, 22, 26, 29), throat=.35 + .15 * c_(.4, 2) + .12 * fine(9, 24, 29), lids=.16, breath=.9 + .5 * c_(.3, 2),
                tail=A(TAILS['down']) + np.outer(3. + 11. * tip, end), sway=2.0 * c_(.34) - 2.0 * q_, elbow_l=np.stack([.70 - .40 * left, 2.4 + .6 * left, -.40 + .15 * left], 1), elbow_r=np.stack([.70 - .40 * right, 2.4 + .6 * right, -.40 + .15 * right], 1), fan_l=np.stack([-12 + 3. * left + .5 * fine(10, 21, 25), .90 + .05 * left], 1), fan_r=np.stack([-12 + 3. * right + .5 * fine(11, 21, 25), .90 + .05 * right], 1), toes=2.0, wind=.35)


STATES.update(stalk=(prowl, SLOW), stalk_left=(lambda u: prowl(u, w=BENDS), SLOW), stalk_right=(lambda u: prowl(u, w=-BENDS), SLOW), stalk_half=(lambda u: prowl(np.mod(u + SLOW / 2, SLOW)), SLOW))      # stalk_half: the same loop from its middle on, only to come out of it there
ROAMS.update(stalk=(CREEPS, 0.), stalk_left=(CREEPS, BENDS), stalk_right=(CREEPS, -BENDS), stalk_half=(CREEPS, 0.))

# into it: she has seen them. For a blink nothing; then she sinks, for more than a second, the breast first and the head last; her eyes don't leave them. The first hand is already on its way
IN = 2.6; in_ = speeds(.35, 1.6); IN_ROOT = lambda t: goes(in_(np.asarray(t, float)), CREEPS, 0.)
LINKS['stalk_in'] = ('stand', 'stalk', IN, dict(root=IN_ROOT, feet=lambda T: creeps(T, IN_ROOT, at=IN, first=(.15, STANDS)),
    muscle=dict(high=9., pitch=10.),
    high=[(0, 'A'), (.22, 3.12), (.52, 3.03), (.85, 2.84), (1.15, 2.67), (1.42, 2.58), (1.9, 2.62), (IN, 'B')], pitch=[(0, 'A'), (.22, 2.5), (.75, -5.5), (1.10, -5), (1.55, -2), (IN, 'B')], roll=[(0, 'A'), (.45, 5), (.95, -3), (1.25, -4), (1.85, 4), (IN, 'B')], yaw=[(0, 'A'), (.6, -2), (1.8, 3), (IN, 'B')], side=[(0, 'A'), (.4, -.30), (1.15, .30), (1.75, -.28), (IN, 'B')], ahead=[(0, 'A'), (.22, .40), (.80, .62), (1.40, .80), (IN, 'B')],
    neck=[(0, 'A'), (.24, N_['watch']), (.70, N_['watch']), (1.20, [.45 * a + .55 * b for a, b in zip(LONG, N_['watch'])]), (1.62, LONG), (IN, 'B')], bend=[(0, 'A'), (.5, [0.] * 12), (IN, 'B')], mouth=[(0, 'A'), (.20, 0, 3.15, 7.55), (.60, 0, 3.02, 7.80), (.95, 0, 2.62, 8.45), (1.30, 0, 1.98, 9.25), (1.62, 0, 1.60, 9.70), (IN, 'B')], look=[(0, 'A'), (.16, -17, 0, 0), (.60, -15, 0, 2), (1.05, -11, 0, 1), (1.62, -4, 0, 0), (IN, 'B')], jaw=[(0, 'A'), (.20, 1.5), (.95, 3), (1.70, 13), (IN, 'B')], throat=[(0, 'A'), (.4, .1), (1.6, .4), (IN, 'B')], lids=[(0, 0), (.06, 0), (.13, .8), (.24, 0), (1.4, .15), (IN, 'B')], breath=[(0, 'A'), (.25, 1.8), (1.45, .4), (IN, 'B')],
    tail=[(0, 'A'), (.35, TAILS['high']), (1.5, TAILS['down']), (IN, 'B')], sway=[(0, 'A'), (.5, 1.2), (1.3, -1.6), (IN, 'B')], fan_l=[(0, 'A'), (.24, 9, 1.28), (1.40, -13, .89), (IN, 'B')], fan_r=[(0, 'A'), (.24, 9, 1.28), (1.40, -13, .89), (IN, 'B')], elbow_l=[(0, 'A'), (1.4, .5, 2.6, -.3), (1.7, .5, 2.6, -.3), (IN, 'B')], elbow_r=[(0, 'A'), (1.3, .5, 2.6, -.3), (1.7, .4, 2.7, -.25), (IN, 'B')],
    plus=dict(look=shakes(1.45, IN - .15, (.3, .3, .8), 81), jaw=shakes(1.45, IN - .1, (1.4,), 82))))
WAYS_ON['stalk_in'] = IN_ROOT; MOMENTS['stalk_in'] = dict(sees=[.10], sinks=[[.25, 1.45]], stares=[1.62])

# ---------------------------------------------------------------------------------------------- the rage bite. The head stays where it is, only the throat swells: the body comes up behind it, one hand and the far foot go out in one great step and strike, and the neck folds between her shoulders like a spring. Nothing for a tenth of a second. Then neck and head alone; the jaws shut nine metres from where she began, she tears once, and the rest of her comes after
BITES, SHUT = 2.0, .90
_u = np.arange(-1, 6, 1 / HZ); _v = np.interp(_u, (0, .10, .32, .52, .72, .95, 1.20), (CREEPS, 1.5, 5.0, 4.7, 1.5, .55, 0)); _w = np.cumsum(_v) / HZ; _w -= np.interp(0, _u, _w); BITE_GOES = float(_w[-1])
def bitten(t): t = np.asarray(t, float); o = 0 * t; return np.stack([o, np.where(t < 0, CREEPS * t, np.interp(t, _u, _w)), o], -1)


def treads_on(root, half, K, last=STANDS):
    """Hands and feet out of the stalk: each stands where the stride has left it, then goes once to where she will stand. K: (second it leaves, second it strikes, how high) each. A hand comes down faster and faster."""
    def f(T):
        at = SLOW / 2 if half else 0.; before = creeps(np.minimum(T, 0) + at, lambda t: goes(t - at, CREEPS, 0.)); here = root(T); end = root(A([1e3]))[0]; out = {}; zero = int(np.argmin(np.abs(T)))
        for k, (x, z, _) in last.items():
            a, b, top = K[k]; was = before[k][zero, :2]; to = end[:2] + (x, z); hand = k[:4] == 'hand'; g = np.clip((T - a) / (b - a), 0, 1); w = (sm(g) * .7 + g * .3) if hand else sm(g); P = was + (to - was) * w[:, None]; rel = P - here[:, :2]; rel[:, 0] += np.sign(x) * (.45 if hand else ROUND) * np.sin(np.pi * g) ** 2; H = np.where(g < .5, top * sm(g / .5), top * (1 - np.clip((g - .5) / .5, 0, 1) ** 2.1)) if hand else top * np.clip(np.sin(np.pi * sm(g)), 0, 1)
            out[k] = np.where((T < 0)[:, None], before[k], np.c_[rel, np.maximum(H, 0)])
            if not hand: h = 'heel_' + k[-1]; out[h] = np.where(T < 0, before[h][:, 0], before[h][zero, 0] * (1 - sm(T / .15)) + 26 * sm((T - a + .14) / .14) * (1 - sm((T - a) / (b - a) / .7)))[:, None]
        return out
    return f


K = dict(
    snaps=[SHUT], muscle=dict(pitch=14., high=14., ahead=13.),
    high=[(0, 'A'), (.20, 2.56), (.50, 3.02), (.60, 2.98), (.70, 3.02), (.88, 2.52), (1.12, 2.60), (1.5, 2.86), (2.0, 'B')], pitch=[(0, 'A'), (.24, -1), (.52, 6), (.70, 8), (.87, -8), (1.12, -4), (1.5, 1), (2.0, 'B')], roll=[(0, 'A'), (.28, 7), (.54, -5), (.72, -3), (.92, -6), (1.2, 4), (1.42, -3), (1.7, 0), (2.0, 'B')], yaw=[(0, 'A'), (.30, -4), (.60, -7), (.72, -7), (.92, -2), (1.1, 3), (1.3, -3), (1.6, 0), (2.0, 'B')], curl=[(0, 'A'), (.60, -4), (.92, 0), (2.0, 'B')], side=[(0, 'A'), (.26, -.40), (.60, .22), (.92, .10), (1.2, .30), (1.42, .05), (2.0, 'B')], ahead=[(0, 'A'), (.24, .55), (.58, -.62), (.70, -.74), (.86, 1.35), (1.12, 1.10), (1.5, .60), (2.0, 'B')],
    neck=[(0, 'A'), (.30, N_['watch']), (.58, N_['drawn']), (.71, N_['drawn']), (.86, N_['out']), (.96, N_['out']), (1.10, LONG), (1.26, [.4 * a + .6 * b for a, b in zip(N_['out'], N_['watch'])]), (1.50, N_['watch']), (2.0, 'B')], bend=[(0, 'A'), (.4, [0.] * 12), (2.0, 'B')], mouth=[(0, 'A'), (.20, 0, 1.90, 8.75), (.40, 0, 2.9, 7.0), (.60, 0, 3.75, 5.85), (.71, 0, 3.90, 5.60), (.765, 0, 3.0, 7.5), (.845, 0, 1.50, 9.95), (.93, 0, 1.22, 10.15), (1.02, 0, 1.30, 9.95), (1.14, .60, 1.75, 9.4), (1.30, -.55, 2.25, 8.8), (1.55, .1, 2.6, 8.1), (2.0, 'B')], look=[(0, 'A'), (.25, -9, 0, 0), (.60, -22, 0, 0), (.71, -22, 0, 0), (.79, -13, 0, 0), (.88, -11, 0, 0), (1.0, -16, 0, 0), (1.12, -9, 18, 27), (1.28, -9, -18, -23), (1.45, -12, 5, 6), (1.62, -14, 0, 0), (2.0, 'B')],
    jaw=[(0, 'A'), (.30, 10), (.62, 22), (.76, 50), (.84, 54), (.895, 1), (1.45, 1.5), (1.7, 6), (2.0, 'B')], throat=[(0, 'A'), (.45, 1.1), (.70, 1.3), (.90, 0), (2.0, 'B')], lids=[(0, .16), (.3, 0), (.84, 0), (.91, .95), (1.12, .4), (1.4, 0), (2.0, 'B')], breath=[(0, 'A'), (.62, 2.8), (.92, -1.0), (1.5, 1.2), (2.0, 'B')],
    tail=[(0, 'A'), (.40, TAILS['down']), (.72, TAILS['high']), (.95, TAILS['prop']), (1.4, TAILS['down']), (2.0, 'B')], sway=[(0, 'A'), (.35, 1.8), (.72, -1.6), (1.1, 1.6), (1.5, -.6), (2.0, 'B')], fan_l=[(0, 'A'), (.28, 5, 1.25), (.54, -6, 1.08), (.72, 5, 1.22), (.93, -7, 1.05), (1.3, 7, 1.25), (2.0, 'B')], fan_r=[(0, 'A'), (.30, -4, 1.05), (.70, 9, 1.28), (.93, -2, 1.1), (1.2, 14, 1.35), (1.44, -3, 1.1), (2.0, 'B')], elbow_l=[(0, 'A'), (.3, 1.0, 1.7, -.5), (.72, .5, 2.4, -.35), (.92, 1.0, 1.6, -.5), (2.0, 'B')], elbow_r=[(0, 'A'), (.72, .7, 2.3, -.5), (.92, 1.0, 1.7, -.7), (1.4, 'B'), (2.0, 'B')],
    stamps=[(.52, 1, 1.9), (1.42, -1, .8)], plus=dict(look=shakes(.42, .74, (.8, .6, 1.2), 83), jaw=shakes(.42, .72, (2.2,), 84)))
STEPS_ = dict(hand_l=(.03, .52, 1.35), foot_r=(.12, .56, .20), hand_r=(1.02, 1.42, .75), foot_l=(1.10, 1.46, .20))
swap = {'hand_l': 'hand_r', 'hand_r': 'hand_l', 'foot_l': 'foot_r', 'foot_r': 'foot_l'}
R = S.other(('stalk', 'stand', BITES, K))[3]
LINKS['rage_bite_left'] = ('stalk', 'stand', BITES, dict(K, root=bitten, feet=treads_on(bitten, False, STEPS_))); LINKS['rage_bite_right'] = ('stalk_half', 'stand', BITES, dict(R, root=bitten, feet=treads_on(bitten, True, {swap[k]: v for k, v in STEPS_.items()})))
WAYS_ON.update(rage_bite_left=bitten, rage_bite_right=bitten)
MOMENTS['rage_bite_left'] = dict(sign=[0., .75], blow=[.84, .98], canLeave=[1.50], jawsOpen=[.76], jawsSnap=[SHUT], tears=[1.12, 1.28], leftHandStrikes=[.52], rightFootStrikes=[.56], rightHandStrikes=[1.42], leftFootStrikes=[1.46], screams=[[.44, .80]])
MOMENTS['rage_bite_right'] = {k.replace('left', 'RIGHT').replace('right', 'left').replace('RIGHT', 'right'): v for k, v in MOMENTS['rage_bite_left'].items()}

# ---------------------------------------------------------------------------------------------- the short roar: head up and back between the shoulders with shut teeth, one hand comes off the ground; it strikes with all of her behind it, and over it the head goes out and down to them and roars into their faces. Then she takes the other hand after it, still looking at them
def stepped_out(t): t = np.asarray(t, float); u = np.arange(0, 6, 1 / HZ); v = np.interp(u, (.08, .24, .42, .60), (0, 1., .9, 0)); w = np.cumsum(v); o = 0 * t; return np.stack([o, 1.45 * np.interp(t, u, w / w[-1]), o], -1)
B_.one('roar_hard', 1.8, dict(root=stepped_out, feet=B_.treads(stepped_out, dict(hand_l=[(.04, .40, 1.75)], foot_r=[(.12, .44, .45)], hand_r=[(.96, 1.30, .60)], foot_l=[(1.00, 1.33, .28)])),
    muscle=dict(pitch=13., high=13., ahead=11., roll=10.),
    high=[(0, 'A'), (.22, 3.42), (.29, 3.36), (.44, 2.52), (.60, 2.72), (1.10, 2.70), (1.34, 2.84), (1.8, 'B')], pitch=[(0, 'A'), (.24, 6), (.44, -5), (.62, -2), (1.10, -3), (1.4, 0), (1.8, 'B')], roll=[(0, 'A'), (.24, 8), (.44, -6), (.70, -2), (1.10, -3), (1.18, 3), (1.36, -2), (1.8, 'B')], yaw=[(0, 'A'), (.26, -4), (.50, -5), (1.0, -3), (1.35, 1), (1.8, 'B')], side=[(0, 'A'), (.24, -.45), (.50, .25), (1.0, .30), (1.35, 0), (1.8, 'B')], ahead=[(0, 'A'), (.24, -.35), (.46, 1.05), (.70, .95), (1.15, .90), (1.4, .6), (1.8, 'B')],
    neck=[(0, 'A'), (.26, N_['drawn']), (.50, N_['still']), (1.15, N_['still']), (1.4, N_['watch']), (1.8, 'B')], bend=[(0, 'A'), (.3, [0.] * 12), (1.8, 'B')], mouth=[(0, 'A'), (.24, 0, 4.1, 6.3), (.31, 0, 4.15, 6.3), (.48, 0, 2.55, 9.0), (.66, .25, 2.35, 9.3), (.90, -.25, 2.30, 9.3), (1.15, .1, 2.40, 9.1), (1.36, 0, 2.65, 8.3), (1.8, 'B')], look=[(0, 'A'), (.24, -24, 0, 0), (.31, -20, 0, 0), (.46, 2, 0, 0), (.68, 5, 5, 6), (.92, 4, -6, -7), (1.15, 0, 1, 2), (1.34, -12, 0, 0), (1.8, 'B')],
    jaw=[(0, 'A'), (.20, 2), (.31, 6), (.42, 46), (.80, 48), (1.18, 42), (1.32, 8), (1.8, 'B')], throat=[(0, 'A'), (.26, 1.3), (.42, .9), (1.1, .6), (1.35, 0), (1.8, 'B')], lids=[(0, 0), (.36, 0), (.46, .30), (1.2, .25), (1.35, 0), (1.8, 'B')], breath=[(0, 'A'), (.28, 3.2), (.50, 2.2), (1.25, -1.8), (1.55, .8), (1.8, 'B')],
    tail=[(0, 'A'), (.26, TAILS['high']), (.48, TAILS['whip']), (.85, TAILS['high']), (1.3, TAILS['down']), (1.8, 'B')], sway=[(0, 'A'), (.26, 2.2), (.55, -3.0), (.90, 2.0), (1.25, -.8), (1.8, 'B')], fan_l=[(0, 'A'), (.24, 20, 1.5), (.42, 8, 1.45), (.56, 27, 1.75), (1.10, 24, 1.7), (1.4, 6, 1.25), (1.8, 'B')], fan_r=[(0, 'A'), (.26, 14, 1.4), (.44, 12, 1.5), (.56, 27, 1.75), (.98, 24, 1.7), (1.30, 2, 1.2), (1.8, 'B')], elbow_l=[(0, 'A'), (.24, 1.1, 1.6, -.5), (.46, 1.2, 1.4, -.5), (1.1, 1.1, 1.6, -.5), (1.6, 'B'), (1.8, 'B')], elbow_r=[(0, 'A'), (.46, 1.0, 1.8, -.6), (1.1, 1.1, 1.6, -.5), (1.6, 'B'), (1.8, 'B')],
    stamps=[(.40, 1, 2.1), (1.30, -1, .8)], plus=dict(look=shakes(.42, 1.20, (1.1, 1.0, 1.8), 85), mouth=shakes(.42, 1.20, (.05, .05, .04), 86), jaw=shakes(.42, 1.20, (2.4,), 87), fan_l=shakes(.5, 1.15, (2.4, 0), 88), fan_r=shakes(.5, 1.10, (2.4, 0), 89))),
    dict(sign=[0., .35], screams=[[.35, 1.30]], canLeave=[1.35], leftHandStrikes=[.40], rightFootStrikes=[.44], rightHandStrikes=[1.30], leftFootStrikes=[1.33]))
WAYS_ON['roar_hard'] = stepped_out

MINE = ('stalk_in', 'stalk', 'stalk_left', 'stalk_right', 'rage_bite_left', 'rage_bite_right', 'roar_hard')


# ---------------------------------------------------------------------------------------------- to look at
EYE = B_.EYE
HERE = dict(aside=((23., 3.4, 5.), (0, 2.0, 5.), 56.), behind_him=((4.2, 3.6, 25.5), (-.6, 1.9, 8.), 58.), side=((21., 3.0, 6.), (0, 2.2, 3.), 56.), facing=((2.6, EYE, 25.), (0, 2.2, 4.), 46.), over=((13., 8.5, 20.), (0, 1.4, 3.5), 52.), victim=((3.4, EYE + .5, 24.), (0, 1.9, 6.), 50.), quarter=((14., 3.6, 19.), (0, 2.0, 3.5), 52.), back=((-12., 7., -14.), (0, 1.8, 3.), 54.), beside=((14., 2.4, 10.), (0, 2.2, 4.), 66.))
CROWD = [(0., 15.5), (6.2, 4.), (-7.5, 9.), (3.2, -4.)]; HUNTED = [(0., 17.2), (7.5, 9.), (-8.5, 12.), (5.2, -3.)]      # ... and where they stand in a film that begins with stalk_in: the first one is the one she wants, twelve metres before her


OVER = None                                                                                  # what else to draw over her: pictures -> `net.*` for paint.py
def scene(W, frames, view, T, size, crowd=CROWD, follows=0.):
    """Pictures of (clip, second, (to her left, ahead, heading) at which that clip began), drawn here on four cores; the figures stand still, as large as players are beside her in the game."""
    from crash import rests, look
    e, l, a = HERE[view]; zs = {n: dict(np.load(f'{W}/{n}.npz')) for n in {f[0] for f in frames}}; D_, P_, E, L = [], [], [], []; pts, tri = S.figures(np.zeros((0, 3)), np.zeros((0, 3), int), crowd); pts = (lambda c: (pts - c) / G_ + c)(np.repeat(A([(x, 0, z_) for x, z_ in crowd]), len(pts) // len(crowd), 0)); st, sf = S.stones(); F = np.concatenate([sf, tri + len(st)]); pts = np.concatenate([st, pts])
    for n, t, so in frames:
        z = zs[n]; i = int(round(t * FPS)); i = i % int(round(float(z['next']) * FPS)) if int(z['loop']) else min(i, len(z['Q']) - 1); D, p = rests(z, i); on = S.roams(n, [t])[0]; g = turned_(A(on[:2]), so[2]) + A(so[:2]); h = on[2] + so[2]; Rh = S.to_left(h); D_.append(Rh @ D); P_.append(p @ Rh.T + (g[0], 0, g[1])); go = A((g[0], 0, g[1])) * follows; E.append(A(e, float) + go); L.append(A(l, float) + go)
    os.makedirs(T, exist_ok=True); sc = f'{T}/scene.npz'; look(A(D_), A(P_), sc, np.c_[A(E), A(L), np.full(len(D_), a)]); np.savez(sc, **np.load(sc), **{'mine.P': np.tile(pts, (len(D_), 1, 1)).astype('f4'), 'mine.F': F}, **(OVER(frames) if OVER else {}))
    here = os.path.dirname(os.path.abspath(__file__)); env = dict(os.environ, HERE='1', LOD='1', JOBS='4'); subprocess.run([sys.executable, '-B', f'{here}/paint.py', sc, T], env=env, check=True, stdout=subprocess.DEVNULL); subprocess.run([os.environ.get('DRAW', 'out/dragon/paint/here/draw'), T, 'film', *size.split(), '2', '0', str(len(D_)), '1'], env=env, check=True, stdout=subprocess.DEVNULL)
    return [f'{T}/film-{k:05d}.ppm' for k in range(len(D_))]


def row(W, names, every):
    """The clips one after the other, as the mod plays them: (clip, second, where it began) and what to write on it."""
    so = A((0., 0., 0.)); F, said, at = [], [], 0.
    for n in names.split('+'):
        n, _, much = n.partition(':'); z = np.load(f'{W}/{n}.npz'); lasts = float(much or z['next']); k = int(round(lasts / every))
        for i in range(k): F.append((n, i * every, so.copy())); said.append(f'{n} {i * every:.2f}')
        on = S.roams(n, [lasts])[0]; so = np.r_[turned_(A(on[:2]), so[2]) + so[:2], so[2] + on[2]]; at += lasts
    return F, said


def strip(W, name, view, out, columns, seconds, size='600 400', follows=0.):
    from PIL import Image, ImageDraw
    pics = scene(W, [(name, t, (0., 0., 0.)) for t in seconds], view, f'{W}/draw-{name}-{view}', size, follows=follows); w, h = map(int, size.split()); rows = -(-len(pics) // columns); im = Image.new('RGB', (columns * (w + 4), rows * (h + 4)), 'white')
    for k, t in enumerate(seconds): p = Image.open(pics[k]); ImageDraw.Draw(p).text((8, 6), f'{t:.2f} s', fill=(20, 20, 20), font_size=22); im.paste(p, (k % columns * (w + 4), k // columns * (h + 4)))
    im.save(out, quality=88); print('drawn', out, im.size)


def film(W, names, view, out, size='640 360', follows='0'):
    """As they run in the mod, 30 pictures a second, and every one of the pictures on sheets, <out>-1.jpg and so on."""
    from PIL import Image, ImageDraw
    F, said = row(W, names, 1 / 30); T = f'{W}/film-{names.replace("+", "-").replace(":", "")[:60]}-{view}'; pics = scene(W, F, view, T, size, HUNTED if 'stalk_in' in names else CROWD, float(follows)); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', '30', '-i', f'{T}/film-%05d.ppm', '-frames:v', str(len(pics)), '-c:v', 'libx264', '-preset', 'fast', '-crf', '20', '-pix_fmt', 'yuv420p', out], check=True); w, h = 400, 225
    for k in range(0, len(pics), 36):
        im = Image.new('RGB', (6 * (w + 3), 6 * (h + 3)), 'white'); m = min(36, len(pics) - k)
        for j in range(k, k + m): p = Image.open(pics[j]).resize((w, h), Image.LANCZOS); ImageDraw.Draw(p).text((6, 4), said[j], fill=(20, 20, 20), font_size=16); im.paste(p, ((j - k) % 6 * (w + 3), (j - k) // 6 * (h + 3)))
        im.crop((0, 0, 6 * (w + 3), -(-m // 6) * (h + 3))).save(f'{out[:-4]}-{k // 36 + 1}.jpg', quality=86)
    print('film', out, len(pics), 'pictures')


def planted(name, T):
    """Which of the four she stands on at the seconds T, out of the steps themselves (her feet skim: no height above the ground tells it)."""
    if name in STATES: V = STATES[name][0](np.asarray(T, float))
    else: V = LINKS[name][3]['feet'](np.r_[-1 / HZ, 0., np.asarray(T, float)]); V = {k: v[2:] for k, v in V.items()}
    return {k: V[k][:, 2] <= .004 for k in ('hand_l', 'hand_r', 'foot_l', 'foot_r')}


def stands(W, name):
    """How many of the four carry her at each moment, and how far each slides while it stands (the wrist, the root of the middle toe; metres of the game)."""
    from crash import rests
    z = dict(np.load(f'{W}/{name}.npz')); n = int(round(float(z['next']) * FPS)); T = np.arange(n) / FPS; on = S.roams(name, T); down = planted(name, T); C = sum(d.astype(int) for d in down.values()); J = dict(hand_l='wing_hand_L', hand_r='wing_hand_R', foot_l='toe2_1_L', foot_r='toe2_1_R'); G = {k: [] for k in J}
    for i in range(n):
        p = rests(z, i)[1]
        for k, j in J.items(): q = p[S.r.i(j)]; G[k].append(turned_(A((q[0], q[2])), on[i, 2]) + on[i, :2])
    said = []
    for k, d in down.items():
        e = np.flatnonzero(np.diff(np.r_[0, d.astype(int), 0])); g = A(G[k]) * G_; said.append(k + ' ' + ', '.join(f'{a / FPS:.2f}-{b / FPS:.2f} {np.linalg.norm(g[a:b] - g[a], axis=1).max() * 100:.0f} cm' for a, b in zip(e[::2], e[1::2])))
    print(f'  {name}: carried by at least {C.min()} of four (three or four: {(C >= 3).mean() * 100:.0f} % of the time) | stands and slides: ' + ' | '.join(said))


def jaws(W, name, every=.1):
    """The front of her mouth: metres of the game ahead of where the clip began, and up; how many of the four carry her at each moment."""
    from crash import rests
    z = dict(np.load(f'{W}/{name}.npz')); j = S.r.i('head'); n = int(round(float(z['next']) * FPS)); on = S.roams(name, np.arange(n + 1) / FPS); M = []
    for i in range(n + 1): D, p = rests(z, i); m = p[j] + D[j] @ S.MOUTH; M.append(((m[2] + on[i, 1]) * G_, m[1] * G_, -m[0] * G_))
    M = A(M); far = int(M[:, 0].argmax()); print(f'  {name}: jaws ahead/up', ' '.join(f'{i / FPS:.1f}:{M[i, 0]:.1f}/{M[i, 1]:.1f}' for i in range(0, n + 1, int(every * FPS))), f'| farthest {M[far, 0]:.2f} at {far / FPS:.2f}'); print('   head to the side at most %.2f m, up and down %.2f to %.2f' % (np.abs(M[:, 2]).max(), M[:, 1].min(), M[:, 1].max()))


FILE = 'models/dragon-stalk-clips.glb'
FADES = dict(stalk_in=.3, stalk=.15, rage_bite_left=.15, rage_bite_right=.15, roar_hard=.25)


def strikes(name):
    """When a hand or a foot comes down in a clip that leads from one to the other, as S.footfalls tells it of the loops."""
    T = np.arange(int(LINKS[name][2] * HZ) + 1) / HZ; down = planted(name, T); word = dict(foot_l='leftFootStrikes', hand_l='leftHandStrikes', foot_r='rightFootStrikes', hand_r='rightHandStrikes'); return {word[k]: at for k, d in down.items() if (at := [round(float(T[i + 1]), 2) for i in np.flatnonzero(~d[:-1] & d[1:])])}


def write(W, models):
    """My file, and my rows in the one table; everything else in it stays as it is."""
    import clips
    path = f'{models}/dragon-flight.json'; clips.SETS['stalk'] = MINE; clips.PLAIN = (*clips.PLAIN, 'rage_bite_left', 'rage_bite_right'); clips.BLEND = {**clips.BLEND, **FADES}; clips.LEAVE = {**clips.LEAVE, 'stalk': SLOW / 2}; S.LINKS_OF.update({n: ('stalk', 'stand') if n[:4] == 'rage' else LINKS[n][:2] for n in MINE if n in LINKS})
    t = clips.write(W, f'{models}/dragon-stalk-', 'stalk'); T = json.load(open(path)); t['moments'].update({n: {k: [x + 0. for x in v] for k, v in S.footfalls(n).items()} for n in MINE if n in STATES}); t['moments']['stalk_in'].update(strikes('stalk_in'))
    for n, at in (('rage_bite_left', 0.), ('rage_bite_right', SLOW / 2)): t['links'][n]['beginsAt'] = at
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in MINE}, **t[k]}.items()))
    T['files'][FILE] = sorted(MINE); clips.tell(T, path); print(len(MINE), 'clips:', ', '.join(MINE))


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if a[:1] == ['strip']: strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: film(W, *a[1:])
    elif a[:1] == ['check']: [(B_.checks(W, n), stands(W, n), jaws(W, n)) for n in a[1:]]
    elif a[:1] == ['write']: write(W, a[1])
    else:
        a = a or [n for n in MINE]
        for n in a: S.make(W, [n]); n == 'stalk' and (lambda z: np.savez(f'{W}/stalk_half.npz', **{**z, **{k: np.concatenate([z[k][:-1][len(z[k]) // 2:], z[k][:-1][:len(z[k]) // 2], z[k][len(z[k]) // 2][None]]) for k in 'QX'}}))(dict(np.load(f'{W}/stalk.npz')))
