# SPDX-License-Identifier: MIT
"""The blows of the second fight: blows.py <folder of the clips> [name ...] makes them (it wants stand.npz there), as standing.py makes the others and by the same means. Whoever hits her side or her back gets an answer from exactly there.
blows.py <folder> strip <clip> <view> <out.jpg> <columns> <second,second,...>: these pictures side by side, with players round her, drawn on a few cores in seconds. blows.py <folder> low <clip>: what of her is near the ground, where and when.
blows.py <folder> write <models>: those that lie in the folder, as models/dragon-fight-clips.glb and in the one table models/dragon-flight.json; then game.py make, game.py install. Whoever writes the table anew with clips.py runs this again after it."""
import json, os, re, subprocess, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
from standing import A, HZ, FPS, Z, TAILS, STANDS, LINKS, MOMENTS, WAYS_ON, sm, rad, deg, shakes, other
N_ = S.N_; BEFORE = {*LINKS, *S.STATES}
TAILS['slap'] = [-20, -27, -25, -18, -10, -5, -3, -2, -2, -2, -2, -2, -2, -2, -2, -2]; TAILS['cocked'] = [-18, -25, -24, -17, -9, -4, -1, 0, 1, 2, 5, 9, 13, 16, 17, 17]      # drawn up beside her: it drags over the ground, its end lifts


def turned_(p, h): return np.stack([p[..., 0] * np.cos(rad(h)) + p[..., 1] * np.sin(rad(h)), p[..., 1] * np.cos(rad(h)) - p[..., 0] * np.sin(rad(h))], -1)      # a point beside her, out into the world


def treads(root, K):
    """Hands and feet that step while `root` turns and goes. K: what steps -> (second it leaves, second it stands, how high, [x, z beside her]) each. Whoever stands, stays where it is on the ground; the next place is where it is right in the middle of its standing there, the last one where she stands in the end. A hand comes down faster and faster. A fifth word, 1: it is carried round with her instead of going straight over the ground (a hop)."""
    def f(T):
        here, out = root(T), {}; place = lambda t: root(A([float(t)]))[0]
        for k, (x, z, _) in STANDS.items():
            P = np.tile(A((x, z)), (len(T), 1)).astype(float); H = np.zeros(len(T)); was = A((x, z), float); steps = K.get(k, []); X = np.zeros(len(T))
            for j, (a, b, top, *more) in enumerate(steps):
                at = more[:1] if more and more[0] else []
                e = place((b + steps[j + 1][0]) / 2 if j + 1 < len(steps) else 1e3); to = e[:2] + turned_(A(at[0] if at else (x, z), float), e[2]); g = np.clip((T - a) / (b - a), 0, 1); m = T >= a; hand = k[:4] == 'hand'; w = (sm(g) * .7 + g * .3) if hand else sm(g); P[m] = (was + (to - was) * w[:, None])[m]; H[m] = (np.where(g < .5, top * sm(g / .5), top * (1 - np.clip((g - .5) / .5, 0, 1) ** 2.1)) if hand else top * np.sin(np.pi * sm(g)))[m]; X[m] = (np.sin(np.pi * g) ** 2)[m]
                if more[1:]:                                                                # as she sees it: from where it left her to where it will strike, with the speed the ground has under her at both ends
                    seen = lambda q_, t: (lambda e_: turned_(q_ - e_[:2], -e_[2]))(place(t)); d_ = 1 / 60; va, vb = (seen(was, a + d_) - seen(was, a)) / d_, (seen(to, b) - seen(to, b - d_)) / d_; f_ = lambda u: u * np.exp(-u / .05); R_ = seen(was, a) + (seen(to, b) - seen(was, a)) * sm(g)[:, None] + va * f_(np.maximum(T - a, 0))[:, None] - vb * f_(np.maximum(b - T, 0))[:, None]; m2 = m & (T < b); P[m2] = (here[:, :2] + turned_(R_, here[:, 2]))[m2]; X[m2] = 0; H[m2] = (top * np.sin(np.pi * g) ** .75)[m2]
                was = to
            rel = turned_(P - here[:, :2], -here[:, 2]); rel[:, 0] += np.sign(x) * (.4 if k[:4] == 'hand' else .06) * X; out[k] = np.c_[rel, np.maximum(H, 0)]
        return out
    return f


def turns(*K, about=0.):
    """The way of a blow that turns her: (second, degrees to her left) each, smooth between. about: she turns round a place that far ahead of where she stands."""
    u = np.arange(-1, 8, 1 / HZ); v = S.path(u, [tuple(x) for x in K], .03).reshape(-1); return lambda t: (lambda h: np.stack([-about * np.sin(rad(h)), about * (1 - np.cos(rad(h))), h], -1))(np.interp(t, u, v))


def both(name, end, K, root=None, feet=None, moments=None, to='stand', a='stand'):
    """A blow to her left and the same to her right: name_left, name_right. root and feet as treads() wants them, for the left one."""
    swap = {'hand_l': 'hand_r', 'hand_r': 'hand_l', 'foot_l': 'foot_r', 'foot_r': 'foot_l'}
    LINKS[name + '_left'] = (a, to, end, dict(K)); a, b, c_, R = other(LINKS[name + '_left']); LINKS[name + '_right'] = (a, b, c_, R)
    for k in swap:                                                                          # hands and feet of the two sides don't stand in the same places
        if k in R: (x0, z0, _), (x1, z1, _) = STANDS[swap[k]], STANDS[k]; dx, dz = x1 + x0, z1 - z0; R[k] = [v if isinstance(v, str) or isinstance(v[2], str) else (*v[:2], v[2] + dx, v[3] + dz, v[4]) if len(v) == 5 else (v[0], v[1] + dx, v[2] + dz, v[3]) if R[k][0] == 'way' else v for v in R[k]]
    if 'lies' in R: R['lies'] = {dict(l='r', r='l')[k]: v for k, v in R['lies'].items()}
    if root is not None:
        flip = lambda t: root(t) * A((-1, 1, -1)); LINKS[name + '_left'][3].update(root=root, feet=treads(root, feet)); R.update(root=flip, feet=treads(flip, {swap[k]: [(*x[:3], *[(-p[0], p[1]) if isinstance(p, tuple) else p for p in x[3:]]) for x in v] for k, v in feet.items()}))
        WAYS_ON[name + '_left'], WAYS_ON[name + '_right'] = root, flip
    m = moments or {}; MOMENTS[name + '_left'] = m; MOMENTS[name + '_right'] = {k.replace('left', 'RIGHT').replace('right', 'left').replace('RIGHT', 'right'): v for k, v in m.items()}


def one(name, end, K, moments=None, flame=None, a='stand', b='stand'):
    """A blow that is the same to both sides. flame: from when to when it burns."""
    LINKS[name] = (a, b, end, K); MOMENTS[name] = moments or {}
    if flame: S.clips.FLAME[name] = flame


# ---------------------------------------------------------------------------------------------- the wing swipe: somebody is at her flank. The head whips round to them and hisses; her weight goes over onto the far hand, the near wing tears loose and opens high beside her head; then her whole trunk throws itself round, and the wing goes flat over the ground from beside her nose to behind her tail, its front edge low, its skin full of air. The far hand holds, the hind feet are pulled round after her; the hand comes down again and she stands facing whoever is left
both('swipe', 2.5, dict(
    firm=1, lies=dict(l=1.36), drags=.03, led=.3, muscle=dict(yaw=8., roll=12., side=10., ahead=11.),
    high=[(0, 'A'), (.29, 3.0), (.58, 3.36), (.88, 2.46), (1.17, 2.44), (1.45, 2.52), (1.78, 2.64), (2.04, 2.90), (2.30, 'B'), (2.5, 'B')], pitch=[(0, 'A'), (.52, 4), (.86, -3), (1.23, -1), (2.5, 'B')], roll=[(0, 'A'), (.27, 5), (.56, 13), (.88, -15), (1.17, -13), (1.55, -6), (1.82, 1), (2.06, 3), (2.32, 'B'), (2.5, 'B')], yaw=[(0, 'A'), (.24, -2), (.52, -5), (1.20, 4), (1.6, 2), (2.5, 'B')], side=[(0, 'A'), (.31, -.6), (.58, -.95), (.95, .05), (1.28, .1), (1.60, .3), (1.96, -.2), (2.32, 'B'), (2.5, 'B')], ahead=[(0, 'A'), (.52, .15), (.92, .85), (1.28, .6), (2.5, 'B')], curl=[(0, 'A'), (.46, -3), (1.16, 7), (1.45, 5), (1.9, 0), (2.5, 'B')],
    neck=[(0, 'A'), (.35, N_['watch']), (.62, N_['still']), (1.05, N_['still']), (1.5, N_['watch']), (2.5, 'B')], mouth=[(0, 'A'), (.29, 3.0, 3.1, 6.1), (.48, 2.4, 3.5, 6.2), (.72, -.3, 4.5, 6.1), (.9, .3, 4.0, 6.8), (1.2, 1.5, 3.0, 7.4), (1.6, .7, 2.5, 8.0), (2.5, 'B')], look=[(0, 'A'), (.27, -14, 70, 12), (.52, -18, 66, 14), (.74, -24, 52, 8), (.92, -22, 48, -6), (1.2, -16, 34, -8), (1.6, -12, 8, 0), (2.5, 'B')], jaw=[(0, 'A'), (.14, 6), (.35, 26), (.58, 24), (.82, 46), (1.15, 40), (1.5, 10), (2.5, 'B')], throat=[(0, 'A'), (.31, .5), (1.05, .4), (1.5, 0), (2.5, 'B')], lids=[(0, 0), (.82, 0), (.92, .6), (1.17, 0), (2.5, 'B')], breath=[(0, 'A'), (.52, 2.2), (1.11, -.9), (1.9, 1.), (2.5, 'B')],
    on_l=[(0, 1), (.08, 1), (.33, 0), (1.30, 0), (1.54, 1), (2.5, 1)], elbow_l=[(0, 'A'), (1.28, .8, 1.4, -.6), (2.2, 'B'), (2.5, 'B')], early=[(0, 0), (.1, .10), (1.05, .08), (1.39, 0), (2.5, 0)], tuck=[(0, 'A'), (.08, 1.3), (.37, .16), (.52, -.02), (1.05, .02), (1.36, .10), (1.70, 1.6), (2.5, 'B')],
    lift=[(0, 0), (.1, 10), (.37, 36), (.48, 32), (.64, -34), (1.1, -36), (1.36, -28), (1.66, 0), (2.5, 'B')], fore_up=[(0, 0), (.35, -10), (.48, -8), (.62, 24), (1.1, 30), (1.36, 22), (1.66, 0), (2.5, 'B')], sweep=[(0, 0), (.12, 8), (.43, 50), (.64, 58), (1.07, -35), (1.22, -30), (1.36, -27), (1.66, 0), (2.5, 'B')], fore_on=[(0, 0), (.12, 6), (.43, 38), (.64, 52), (1.07, -36), (1.22, -30), (1.36, -30), (1.66, 0), (2.5, 'B')], tilt=[(0, 0), (.43, -.10), (.68, .18), (1.05, .30), (1.34, 0), (2.5, 'B')], swing=[(0, 0), (.46, 0), (.58, 1), (1.22, 1), (1.43, 0), (2.5, 0)], splay=[(0, 0), (.52, 2), (.77, 6), (1.11, 6), (1.44, 0), (2.5, 'B')],
    fold_l=[(0, 0), (1.40, 0), (1.54, .14), (1.72, .40), (1.90, .65), (2.07, .85), (2.26, 1), (2.5, 1)], tail=[(0, 'A'), (.52, TAILS['down']), (.92, TAILS['high']), (1.5, TAILS['down']), (2.5, 'B')], sway=[(0, 'A'), (.52, 2.2), (.99, .9), (1.44, -1.6), (2, .8), (2.5, 'B')], fan_r=[(0, 'A'), (.57, 14, 1.35), (.99, -3, 1.1), (2.5, 'B')], stamps=[(1.36, 1, .6), (2.18, 1, .6)]),
    root=turns((0, 0), (.40, 0), (.80, 8), (1.30, 26), (1.62, 30), (2.5, 30)), feet=dict(foot_r=[(.68, 1.04, .35)], foot_l=[(1.08, 1.42, .30)], hand_l=[(.10, 1.40, 1.8, (6.5, -.6)), (1.68, 2.18, .7)], hand_r=[(1.46, 1.78, .5)]),
    moments=dict(turnsHead=[.12], sign=[0., .70], blow=[.90, 1.30], canLeave=[2.14], screams=[[.55, 1.15]], wingSwings=[[.70, 1.30]], wingLies=[1.36], leftHandStrikes=[2.18], rightHandStrikes=[1.78], rightFootStrikes=[1.04], leftFootStrikes=[1.42]))


# ---------------------------------------------------------------------------------------------- the tail lash, as a monitor lizard does it: somebody is behind her. Her weight goes onto the hands, which stay where they are to the end; she looks back past her shoulder, the trunk bends into a C, one hind foot steps out, and the tail is drawn slowly over the ground to the far side, its end up and trembling. Then the hips are thrown over with one stamping step and the wave runs out of them into the tail, the end last; it slaps down and slides out, pulls the hips after it, and she catches herself with the other foot
LASH = dict(
    lag=.023, trail=(.10, 5.),
    high=[(0, 'A'), (.42, 2.96), (.90, 3.12), (1.16, 3.04), (1.50, 2.58), (1.84, 2.80), (2.3, 2.90), (3.7, 'B')], pitch=[(0, 'A'), (.42, -3), (.90, -7), (1.20, -4), (1.56, 3), (2.0, 0), (3.7, 'B')], roll=[(0, 'A'), (.45, 4), (.90, 6), (1.26, -7), (1.62, -6), (2.1, 2), (3.7, 'B')], yaw=[(0, 'A'), (.45, 6), (.92, 9), (1.34, -12), (1.70, -14), (2.3, -8), (2.9, -3), (3.7, 'B')], side=[(0, 'A'), (.45, -.35), (.92, -.65), (1.34, .70), (1.76, .98), (2.3, .5), (2.9, .1), (3.7, 'B')], ahead=[(0, 'A'), (.45, .85), (.92, 1.05), (1.34, .75), (1.62, .40), (2.1, .55), (3.7, 'B')], curl=[(0, 'A'), (.48, -11), (.92, -17), (1.32, 14), (1.76, 17), (2.3, 9), (2.9, 3), (3.7, 'B')],
    neck=[(0, 'A'), (.42, N_['watch']), (1.7, N_['watch']), (3.7, 'B')], mouth=[(0, 'A'), (.38, 2.4, 3.2, 6.6), (.90, 3.3, 3.1, 5.5), (1.28, 3.0, 3.4, 6.0), (1.75, 1.6, 2.5, 7.0), (2.4, .6, 2.7, 7.7), (3.7, 'B')], look=[(0, 'A'), (.36, -12, 64, 9), (.90, -14, 108, 13), (1.30, -14, 98, 10), (1.75, -17, 62, 6), (2.4, -14, 22, 0), (3.7, 'B')], jaw=[(0, 'A'), (.45, 9), (.92, 13), (1.08, 36), (1.40, 32), (1.7, 8), (2.0, 13), (3.0, 5), (3.7, 'B')], throat=[(0, 'A'), (.88, .6), (1.3, .2), (1.9, 0), (3.7, 'B')], lids=[(0, 0), (1.0, 0), (1.12, .6), (1.4, 0), (1.60, 0), (1.68, .8), (1.9, 0), (3.7, 'B')], breath=[(0, 'A'), (.90, 2.6), (1.40, -1.2), (1.9, 1.6), (2.5, -.4), (3.7, 'B')],
    tail=[(0, 'A'), (.36, TAILS['down']), (.88, TAILS['cocked']), (1.02, TAILS['cocked']), (1.28, TAILS['low']), (1.52, TAILS['low']), (1.72, TAILS['slap']), (2.9, TAILS['slap']), (3.7, 'B')], sway=[(0, 'A'), (.45, 4.), (.92, 9.4), (1.02, 9.2), (1.36, -9.2), (1.72, -9.6), (2.1, -8.6), (2.7, -4.4), (3.2, -1.2), (3.7, 'B')], fling=[(0, 0), (.45, 5), (.92, 12), (1.0, 12), (1.30, -13), (1.70, -14), (2.1, -11.5), (2.7, -5), (3.2, -1), (3.7, 0)],
    foot_r=[(.30, .62, -2.15, -2.05, .30), (1.42, 1.70, 'B', .22)], foot_l=[(.98, 1.28, 2.05, -1.65, .34), (1.94, 2.26, 'B', .24)], elbow_l=[(0, 'A'), (.88, .8, 1.7, -.5), (1.38, 1.0, 1.6, -.5), (2.1, 'B'), (3.7, 'B')], elbow_r=[(0, 'A'), (.88, 1.0, 1.6, -.5), (1.38, .8, 1.8, -.45), (2.1, 'B'), (3.7, 'B')],
    fan_l=[(0, 'A'), (.88, -3, 1.08), (1.34, 9, 1.28), (1.74, 1, 1.12), (3.7, 'B')], fan_r=[(0, 'A'), (.88, 8, 1.28), (1.34, -3, 1.05), (1.74, 6, 1.22), (3.7, 'B')], stamps=[(.62, -1, .5), (1.28, 1, 1.3), (1.74, 0, .4)])
TREMBLE = [0.] * 9 + [.6, 1.2, 2., 3., 4., 5., 5.]
both('tail_lash', 3.7, dict(LASH, plus=dict(tail=shakes(.40, 1.04, TREMBLE, 61), sway=shakes(.40, 1.02, (.30,), 62))),
    moments=dict(looksBack=[.28], sign=[0., 1.15], blow=[1.20, 1.70], canLeave=[2.35], lashesBack=[1.90], tailSwings=[[1.20, 1.70]], tailFalls=[1.78], tailIsHome=[3.0], screams=[[.98, 1.42]], rightFootStrikes=[.62, 1.70], leftFootStrikes=[1.28, 2.26]))

# ... and back: whoever thinks it is over. One movement from the first blow into the second, of which the clip is the part from where the tail lies still beside her (`lashesBack` of the first): so it goes on without a seam. She keeps her eye on them over the same shoulder
AGAIN, TURNS_BACK = 1.5, 1.90


def lash_back():
    first = lambda v: [x for x in v if x[0] <= TURNS_BACK]; K = {k: first(v) if isinstance(v, list) else v for k, v in LASH.items() if k[:4] != 'foot'}; mirror = other(('stand', 'stand', 3.7, LASH))[3]
    for k, v in mirror.items():
        if k[:4] != "foot" and isinstance(v, list): K[k] = K[k] + [(x[0] + AGAIN, *x[1:]) for x in v if x[0] >= .86]
    return dict(K, mouth=first(LASH['mouth']) + [(2.4, 1.7, 3.0, 6.7), (2.85, 1.9, 3.1, 6.6), (3.3, 1.2, 2.5, 7.2), (3.9, .4, 2.7, 7.7), (3.7 + AGAIN, 'B')], look=first(LASH['look']) + [(2.4, -14, 78, 9), (2.85, -14, 72, 6), (3.3, -17, 40, 2), (3.9, -14, 14, 0), (3.7 + AGAIN, 'B')],
                foot_r=LASH['foot_r'] + [(2.48, 2.78, -2.15, -2.05, .34), (3.44, 3.76, 'B', .24)], foot_l=LASH['foot_l'][:1] + [(2.92, 3.20, 'B', .22)], plus=dict(tail=shakes(1.95, 2.54, TREMBLE, 63), sway=shakes(1.95, 2.52, (.30,), 64)))


both('lash_twice', 3.7 + AGAIN, lash_back())
for a_, b_ in (('left', 'right'), ('right', 'left')):
    n_ = f'tail_lash_{a_}_back'; S.CUT['lash_twice_' + a_] = ((n_, TURNS_BACK, 3.7 + AGAIN, 'tail_lash_' + a_, 'stand'),)
    MOMENTS[n_] = {k: [[round(y + AGAIN - TURNS_BACK, 2) for y in x] if isinstance(x, list) else round(x + AGAIN - TURNS_BACK, 2) for x in v] for k, v in dict(blow=[1.20, 1.70], canLeave=[2.35], tailSwings=[[1.20, 1.70]], tailFalls=[1.78], tailIsHome=[3.0], screams=[[.98, 1.42]], **{b_ + 'FootStrikes': [1.28, 2.26], a_ + 'FootStrikes': [1.70]}).items()}; MOMENTS[n_].update(sign=[0., .78], blow=[.80, 1.30])


# ---------------------------------------------------------------------------------------------- the kick: somebody stands at her thigh. She looks back at them over that shoulder and leans away; the hind leg comes up beside her belly with its claws drawn in; then she drops, throws her hips at them, and the leg rakes out in an arc from ahead to behind, stretched, at the height of a man, and stamps down where it stood. The other three hold her
both('kick', 1.6, dict(
    muscle=dict(yaw=13., roll=12., side=12., ahead=11., high=15., pitch=15.),
    high=[(0, 'A'), (.28, 3.34), (.36, 3.30), (.54, 2.72), (.68, 2.96), (.88, 2.74), (1.05, 2.92), (1.6, 'B')], pitch=[(0, 'A'), (.30, -5), (.52, 3), (.74, -1), (.90, 1), (1.6, 'B')], roll=[(0, 'A'), (.32, 12), (.52, 9), (.70, 7), (.90, -5), (1.15, 1), (1.6, 'B')], yaw=[(0, 'A'), (.30, 8), (.52, -13), (.68, -9), (.92, 2), (1.6, 'B')], side=[(0, 'A'), (.32, -.65), (.52, .20), (.68, -.15), (.92, .08), (1.6, 'B')], ahead=[(0, 'A'), (.32, .80), (.54, .30), (.86, .60), (1.6, 'B')], curl=[(0, 'A'), (.30, 6), (.54, 16), (.86, 4), (1.6, 'B')],
    neck=[(0, 'A'), (.28, N_['watch']), (.9, N_['watch']), (1.6, 'B')], mouth=[(0, 'A'), (.24, 3.3, 3.2, 5.7), (.50, 3.7, 2.8, 5.0), (.70, 3.4, 3.0, 5.3), (1.0, 1.6, 2.9, 7.2), (1.6, 'B')], look=[(0, 'A'), (.22, -15, 80, 12), (.50, -18, 98, 14), (.72, -17, 88, 8), (1.0, -13, 36, 0), (1.6, 'B')], jaw=[(0, 'A'), (.20, 14), (.38, 22), (.52, 40), (.72, 24), (1.0, 6), (1.6, 'B')], throat=[(0, 'A'), (.3, .5), (.7, .3), (1.0, 0), (1.6, 'B')], lids=[(0, 0), (.80, 0), (.88, .7), (1.05, 0), (1.6, 'B')], breath=[(0, 'A'), (.34, 1.8), (.60, -.7), (1.1, .8), (1.6, 'B')],
    foot_l=['way', (0, 1.45, -1.35, -1.), (.08, 1.45, -1.35, -.25), (.20, 1.75, -1.10, .95), (.33, 2.30, -.80, 1.75), (.42, 3.75, -1.15, .65), (.49, 4.15, -2.50, .22), (.56, 3.50, -3.90, .42), (.65, 2.60, -3.60, 1.15), (.74, 1.75, -2.10, 1.15), (.80, 1.50, -1.45, .70), (.86, 1.45, -1.35, -.05), (.94, 1.45, -1.35, -1.)], heel_l=[(0, 0), (.14, 10), (.33, 26), (.44, 0), (1.6, 0)], kick_l=[(0, 0), (.17, 0), (.27, -.9), (.32, -.8), (.45, 1), (.57, 1), (.70, -.25), (.78, 0), (1.6, 0)],
    tail=[(0, 'A'), (.34, TAILS['high']), (.60, TAILS['down']), (.9, TAILS['high']), (1.6, 'B')], sway=[(0, 'A'), (.32, 2.6), (.56, -3.0), (.95, 1.2), (1.6, 'B')], fan_l=[(0, 'A'), (.34, 17, 1.45), (.60, 8, 1.25), (.90, -3, 1.1), (1.6, 'B')], fan_r=[(0, 'A'), (.34, 4, 1.2), (.60, 11, 1.35), (.92, -2, 1.1), (1.6, 'B')], stamps=[(.86, 1, 1.6)]),
    moments=dict(looksBack=[.14], sign=[0., .40], blow=[.42, .60], canLeave=[1.05], legKicks=[.48], screams=[[.36, .70]], leftFootStrikes=[.86]))


# ---------------------------------------------------------------------------------------------- the belly fire: somebody is under her. She looks down at them, sinks onto her hips and heaves breast and hands off the ground, the wings half shut beside her; the neck goes over like a hook and she burns the ground between her own hands, then back under herself to her feet; and falls on whatever is left
one('belly_fire', 4.3, dict(
    muscle=dict(pitch=11., high=11., ahead=9.), firm=1,
    high=[(0, 'A'), (.26, 2.62), (1.02, 5.0), (1.35, 5.16), (2.40, 5.08), (2.52, 5.0), (2.80, 4.42), (2.95, 3.62), (3.09, 2.44), (3.26, 2.60), (3.5, 2.47), (3.88, 2.78), (4.3, 'B')], pitch=[(0, 'A'), (.30, -3), (.97, 38), (1.32, 40), (2.40, 38), (2.63, 32), (3.08, -4), (3.30, 0), (4.30, 'B')], roll=[(0, 'A'), (1.10, -2), (1.81, 2), (2.50, 0), (3.14, 2), (3.56, -1), (4.30, 'B')], yaw=[(0, 'A'), (1.22, 3), (2.01, -3), (2.60, 0), (4.30, 'B')], side=[(0, 'A'), (1.22, .1), (2.01, -.1), (2.60, 0), (4.30, 'B')], ahead=[(0, 'A'), (.32, .30), (1.00, -1.45), (1.32, -1.60), (2.40, -1.60), (2.63, -1.2), (3.10, .75), (3.56, .62), (4.30, 'B')], curl=[(0, 'A'), (4.30, 'B')],
    neck=[(0, 'A'), (.27, N_['over']), (.95, N_['drawn']), (1.22, N_['over']), (2.50, N_['over']), (3.08, N_['still']), (3.56, N_['watch']), (4.30, 'B')], bend=[(0, 'A'), (.70, [0.] * 12), (4.30, 'B')], mouth=[(0, 'A'), (.25, .1, 1.7, 6.7), (.72, 0, 4.6, 6.0), (1.04, 0, 5.4, 5.2), (1.22, 0, 4.0, 5.2), (1.81, .1, 3.5, 4.5), (2.25, 0, 3.4, 3.6), (2.44, 0, 3.5, 3.5), (2.68, 0, 3.8, 4.8), (3.08, 0, 2.7, 7.2), (3.30, .1, 2.2, 7.3), (3.67, .1, 2.5, 7.6), (4.30, 'B')], look=[(0, 'A'), (.25, -56, 0, 0), (.72, -34, 0, 0), (1.04, -46, 0, 0), (1.18, -78, 0, 0), (1.66, -104, 3, 3), (2.25, -137, 0, 0), (2.54, -140, 0, 0), (2.77, -92, 0, 0), (3.08, -30, 0, 3), (3.35, -28, -6, -4), (3.77, -18, 3, 3), (4.30, 'B')],
    jaw=[(0, 'A'), (.32, 7), (.95, 10), (1.09, 40), (1.32, 44), (2.45, 40), (2.68, 8), (3.02, 30), (3.16, 8), (3.41, 15), (3.88, 4), (4.30, 'B')], throat=[(0, 'A'), (.32, .3), (1.01, 1.5), (1.22, .9), (2.40, .6), (2.74, 0), (4.30, 'B')], lids=[(0, 0), (1.04, 0), (1.17, .5), (2.50, .45), (2.74, 0), (3.05, .9), (3.30, .2), (3.56, 0), (4.30, 'B')], breath=[(0, 'A'), (.30, -.4), (1.04, 3.4), (2.55, -1.4), (3.10, -1.8), (3.67, 1.4), (4.30, 'B')],
    on_l=[(0, 1), (.40, 1), (.77, 0), (2.60, 0), (3.02, 1), (4.30, 1)], on_r=[(0, 1), (.43, 1), (.81, 0), (2.64, 0), (3.08, 1), (4.30, 1)], hand_l=[(.44, 3.04, 'B', 2.6)], hand_r=[(.48, 3.08, 'B', 2.6)], tuck=[(0, 'A'), (.40, 1.5), (1.01, .62), (1.61, .72), (2.40, .66), (2.67, .8), (3.08, 1.5), (4.30, 'B')], lift=[(0, 0), (.40, 6), (1.01, 20), (1.42, 8), (2.01, 12), (2.45, 16), (2.67, 14), (3.05, 0), (4.30, 'B')], sweep=[(0, 0), (.45, 0), (1.04, 16), (2.45, 18), (3.02, 0), (4.30, 'B')],
    tail=[(0, 'A'), (.95, TAILS['prop']), (2.50, TAILS['prop']), (3.08, TAILS['high']), (3.56, TAILS['down']), (4.30, 'B')], sway=[(0, 'A'), (1.22, -1.2), (2.10, 1.4), (3.14, -.8), (4.30, 'B')], elbow_l=[(0, 'A'), (.51, .8, 1.8, -.5), (3.02, 1.1, 1.2, -.6), (3.77, 'B'), (4.30, 'B')], elbow_r=[(0, 'A'), (.51, .8, 1.8, -.5), (3.02, 1.1, 1.2, -.6), (3.77, 'B'), (4.30, 'B')], fan_l=[(0, 'A'), (3.08, -5, 1.05), (3.51, 7, 1.25), (4.30, 'B')], fan_r=[(0, 'A'), (3.08, -5, 1.05), (3.51, 7, 1.25), (4.30, 'B')], stamps=[(3.08, 0, 1.6)],
    plus=dict(look=shakes(1.1, 2.55, (1.0, 1.2, 1.4), 51), mouth=shakes(1.1, 2.55, (.04, .05, .04), 52), jaw=shakes(1.1, 2.55, (2.0,), 53), lift=shakes(1.1, 2.5, (1.6,), 54))),
    moments=dict(looksDown=[.24], sign=[0., 1.1], blow=[1.1, 2.6], canLeave=[3.55], drawsBreath=[[.30, 1.05]], handsLeave=[.46], leftHandStrikes=[3.04], rightHandStrikes=[3.08], breastFalls=[3.13]), flame=(1.1, 2.6))


# ---------------------------------------------------------------------------------------------- the slam: she sinks, heaves herself up onto her hind legs as high as she goes, wings open, screams, stands there for a blink; then she lets herself fall: both hands strike in one picture, her breast right after them, and the head goes down last. She falls as fast as a thing falls: from so high that takes .6 s
SLAM = dict(
    muscle=dict(pitch=11., high=11., ahead=9.), firm=1,
    high=[(0, 'A'), (.30, 2.52), (.62, 3.40), (1.16, 5.45), (1.30, 5.60), (1.44, 5.48), (1.60, 4.98), (1.74, 4.30), (1.86, 3.55), (2.00, 2.52), (2.06, 2.40), (2.24, 2.62), (2.50, 2.50), (3.0, 2.8), (3.7, 'B')], pitch=[(0, 'A'), (.30, -5), (1.14, 43), (1.32, 46), (1.46, 44), (1.76, 25), (2.00, -3), (2.10, -6), (2.30, -1), (2.55, -2), (3.7, 'B')], roll=[(0, 'A'), (1.2, -2), (1.9, 1), (2.15, 2), (2.5, -1), (3.7, 'B')], yaw=[(0, 'A'), (1.2, 2), (2.1, -1), (3.7, 'B')], side=[(0, 'A'), (1.2, .1), (2.1, -.1), (3.7, 'B')], ahead=[(0, 'A'), (.30, .55), (1.14, -1.75), (1.34, -1.85), (1.50, -1.65), (1.80, -.3), (2.04, .95), (2.3, .8), (2.55, .75), (3.7, 'B')],
    neck=[(0, 'A'), (.28, N_['over']), (.90, N_['drawn']), (1.72, N_['drawn']), (2.04, N_['still']), (2.5, N_['watch']), (3.7, 'B')], bend=[(0, 'A'), (.6, [0.] * 12), (3.7, 'B')], mouth=[(0, 'A'), (.28, 0, 1.6, 6.6), (.80, 0, 5.9, 5.3), (1.16, 0, 7.9, 4.7), (1.36, 0, 8.1, 4.9), (1.60, 0, 7.2, 6.0), (1.86, 0, 4.8, 7.1), (2.04, 0, 2.6, 7.5), (2.16, 0, 1.5, 7.3), (2.40, .1, 2.0, 7.4), (2.8, .1, 2.4, 7.7), (3.7, 'B')], look=[(0, 'A'), (.28, -50, 0, 0), (.80, -20, 0, 0), (1.16, -20, 0, 0), (1.36, -36, 0, 0), (1.70, -40, 0, 0), (2.00, -20, 0, 2), (2.14, -38, 0, 3), (2.40, -24, -4, -3), (2.9, -18, 3, 2), (3.7, 'B')],
    jaw=[(0, 'A'), (.3, 6), (.90, 14), (1.12, 36), (1.40, 42), (1.90, 28), (2.08, 6), (2.32, 16), (2.9, 5), (3.7, 'B')], throat=[(0, 'A'), (.95, 1.), (1.4, .4), (1.9, 0), (3.7, 'B')], lids=[(0, 0), (1.94, 0), (2.03, .9), (2.24, .2), (2.5, 0), (3.7, 'B')], breath=[(0, 'A'), (.30, -.4), (1.05, 3.2), (1.60, .4), (2.06, -1.8), (2.6, 1.4), (3.7, 'B')],
    tuck=[(0, 'A'), (.42, 1.4), (.90, .30), (1.20, .02), (1.36, .02), (1.62, .8), (1.76, 1.45), (2.00, 1.5), (3.7, 'B')], lift=[(0, 0), (.42, 8), (.95, 26), (1.30, 36), (1.50, 36), (1.76, 26), (1.98, 2), (3.7, 'B')], sweep=[(0, 0), (.50, 4), (1.20, 10), (1.50, 2), (1.80, -4), (2.00, 0), (3.7, 'B')], on_l=[(0, 1), (.42, 1), (.78, 0), (1.50, 0), (1.98, 1), (3.7, 1)], on_r=[(0, 1), (.44, 1), (.80, 0), (1.50, 0), (1.98, 1), (3.7, 1)],
    tail=[(0, 'A'), (.8, TAILS['prop']), (1.60, TAILS['prop']), (2.02, TAILS['high']), (2.5, TAILS['down']), (3.7, 'B')], sway=[(0, 'A'), (1.2, -1.2), (2.1, 1.0), (3.7, 'B')], elbow_l=[(0, 'A'), (.45, .8, 1.8, -.5), (1.98, 1.2, 1.1, -.6), (3.0, 'B'), (3.7, 'B')], elbow_r=[(0, 'A'), (.45, .8, 1.8, -.5), (1.98, 1.2, 1.1, -.6), (3.0, 'B'), (3.7, 'B')], fan_l=[(0, 'A'), (2.00, -6, 1.05), (2.45, 7, 1.25), (3.7, 'B')], fan_r=[(0, 'A'), (2.00, -6, 1.05), (2.45, 7, 1.25), (3.7, 'B')], stamps=[(2.00, 0, 2.4)])
FALLS = dict(hand_l=[(.46, 2.00, 'B', 2.6)], hand_r=[(.48, 2.00, 'B', 2.6)])
one('slam', 3.7, dict(SLAM, **FALLS), dict(looksDown=[.26], drawsBreath=[[.30, 1.0]], handsLeave=[.48], wingsOpen=[1.05], sign=[0., 1.40], screams=[[1.05, 1.65]], blow=[1.98, 2.10], leftHandStrikes=[2.00], rightHandStrikes=[2.00], breastFalls=[2.08], canLeave=[2.60]))

# ... and again, out of the end of the slam (or of itself) from where it may be left: half as high, without the scream, the head stays low between her shoulders. One movement with the slam, of which the clip is the part after it, so it goes on without a seam
AGAIN2, LEAVES = 1.82, 2.60
def slam_again():
    first = lambda v: [x for x in v if x[0] <= 2.42]; after_ = lambda k: [(round(x[0] + AGAIN2, 2), *x[1:]) for x in SLAM[k] if x[0] >= 1.98]; K = {k: v if not isinstance(v, list) else first(v) + after_(k) for k, v in SLAM.items()}; up = lambda k, *v: K.update({k: first(SLAM[k]) + list(v) + after_(k)}); e = 3.7 + AGAIN2
    up('high', (2.68, 2.42), (3.02, 3.35), (3.28, 4.02), (3.38, 4.08), (3.50, 3.90), (3.64, 3.40), (3.74, 2.88)); up('pitch', (2.70, -5), (3.26, 21), (3.40, 23), (3.52, 19), (3.68, 8)); up('ahead', (2.68, .55), (3.26, -.75), (3.40, -.80), (3.54, -.5), (3.70, .3)); up('mouth', (2.68, .1, 1.7, 7.0), (3.02, 0, 3.3, 6.3), (3.36, 0, 4.7, 5.9), (3.54, 0, 4.5, 6.4), (3.72, 0, 3.4, 7.2)); up('look', (2.68, -44, 0, 0), (3.02, -30, 0, 0), (3.38, -40, 0, 0), (3.70, -34, 0, 0)); up('neck', (2.7, N_['over']), (3.2, N_['drawn']), (3.6, N_['drawn'])); up('jaw', (2.70, 6), (3.30, 26), (3.72, 24)); up('breath', (3.20, 2.4))
    up('on_l', (2.82, 1), (3.10, 0), (3.52, 0)); up('on_r', (2.84, 1), (3.12, 0), (3.52, 0)); up('tuck', (2.80, 1.5), (3.18, .55), (3.38, .45), (3.56, 1.2)); up('lift', (2.80, 4), (3.16, 22), (3.40, 26), (3.60, 18)); up('sweep', (2.80, 0), (3.36, 6), (3.62, -3)); up('tail', (2.95, TAILS['prop']), (3.45, TAILS['prop'])); up('elbow_l', (2.86, .8, 1.8, -.5)); up('elbow_r', (2.86, .8, 1.8, -.5)); K['roll'] = first(SLAM['roll']) + [(3.3, 2), (3.7, -1), (4.0, -2), (4.4, 1), (e, 'B')]; K['stamps'] = [(2.00, 0, 2.4), (3.82, 0, 1.9)]
    return dict(K, hand_l=[*FALLS['hand_l'], (2.84, 3.82, 'B', 1.4)], hand_r=[*FALLS['hand_r'], (2.86, 3.82, 'B', 1.4)])


one('slam_twice', 3.7 + AGAIN2, slam_again()); S.CUT['slam_twice'] = (('slam_again', LEAVES, 3.7 + AGAIN2, 'slam', 'stand'),)
MOMENTS['slam_again'] = dict(handsLeave=[.26], sign=[0., .80], blow=[1.20, 1.32], leftHandStrikes=[1.22], rightHandStrikes=[1.22], breastFalls=[1.30], canLeave=[1.82])

# ---------------------------------------------------------------------------------------------- the quick bite: somebody stands beside her neck. The head comes round to them at once, the neck draws back over the far shoulder like a drawn bow; then only neck and shoulders go, down and out over the hand that stands there, the jaws strike together, and she tears once. Hands and feet stay
both('bite', 1.6, dict(
    snaps=[.76], muscle=dict(yaw=11., roll=11., side=11., ahead=12., pitch=15.),
    high=[(0, 'A'), (.26, 3.0), (.52, 3.16), (.60, 3.12), (.80, 2.66), (1.0, 2.78), (1.6, 'B')], pitch=[(0, 'A'), (.50, 5), (.60, 5), (.80, -5), (1.0, -2), (1.6, 'B')], roll=[(0, 'A'), (.26, 3), (.54, 7), (.80, -7), (1.0, -4), (1.25, 1), (1.6, 'B')], yaw=[(0, 'A'), (.22, 2), (.54, -3), (.82, 12), (1.02, 9), (1.6, 'B')], side=[(0, 'A'), (.52, -.45), (.60, -.45), (.80, .85), (1.0, .60), (1.6, 'B')], ahead=[(0, 'A'), (.50, -.25), (.60, -.28), (.80, 1.25), (1.0, .95), (1.6, 'B')], curl=[(0, 'A'), (.50, -5), (.60, -5), (.82, 13), (1.02, 9), (1.6, 'B')],
    neck=[(0, 'A'), (.24, N_['watch']), (.54, N_['drawn']), (.62, N_['drawn']), (.77, N_['out']), (.90, N_['out']), (1.6, 'B')], mouth=[(0, 'A'), (.22, 1.7, 3.1, 7.2), (.50, 1.5, 4.3, 5.9), (.59, 1.5, 4.35, 5.8), (.68, 4.0, 2.7, 7.3), (.76, 6.3, 1.25, 7.5), (.84, 6.75, 1.1, 7.0), (1.00, 5.3, 2.0, 6.9), (1.25, 2.4, 2.6, 7.4), (1.6, 'B')], look=[(0, 'A'), (.17, -13, 38, 8), (.48, -26, 44, 12), (.60, -28, 45, 12), (.76, -24, 46, -4), (.85, -22, 58, -24), (.97, -14, 44, 12), (1.2, -13, 20, 4), (1.6, 'B')], jaw=[(0, 'A'), (.20, 9), (.42, 20), (.62, 46), (.70, 46), (.755, 1), (.95, 2), (1.1, 8), (1.6, 'B')], throat=[(0, 'A'), (.40, .6), (.72, 0), (1.6, 'B')], lids=[(0, 0), (.68, 0), (.76, .9), (.92, .3), (1.05, 0), (1.6, 'B')], breath=[(0, 'A'), (.52, 1.9), (.80, -.6), (1.2, .8), (1.6, 'B')],
    tail=[(0, 'A'), (.52, TAILS['down']), (.80, TAILS['high']), (1.1, TAILS['down']), (1.6, 'B')], sway=[(0, 'A'), (.52, 1.8), (.84, -2.0), (1.2, .5), (1.6, 'B')], fan_l=[(0, 'A'), (.52, 9, 1.28), (.82, -4, 1.08), (1.1, 5, 1.2), (1.6, 'B')], fan_r=[(0, 'A'), (.52, 4, 1.2), (.80, 13, 1.35), (1.1, 1, 1.15), (1.6, 'B')], elbow_l=[(0, 'A'), (.54, .6, 2.4, -.35), (.80, .9, 1.7, -.6), (1.1, 'B'), (1.6, 'B')], stamps=[(.79, 1, .5)]),
    moments=dict(turnsHead=[.12], sign=[0., .60], blow=[.70, .86], canLeave=[1.08], jawsOpen=[.62], jawsSnap=[.76], screams=[[.44, .70]]))


# ---------------------------------------------------------------------------------------------- the claw: somebody stands at her shoulder. She looks down at them, rolls her weight onto the far hand, and the near one comes up beside her head, wing half shut, claws spread; then the shoulder falls on them behind the hand, and the claws rake in through the ground towards her breast
both('claw', 1.6, dict(
    muscle=dict(yaw=10., roll=11., side=10., ahead=10., high=14.),
    high=[(0, 'A'), (.24, 3.05), (.46, 3.45), (.54, 3.38), (.72, 2.50), (.86, 2.36), (1.05, 2.62), (1.6, 'B')], pitch=[(0, 'A'), (.48, 5), (.70, -5), (.88, -7), (1.08, -1), (1.6, 'B')], roll=[(0, 'A'), (.24, 8), (.48, 18), (.55, 16), (.72, -8), (.88, -15), (1.04, 3), (1.20, -1), (1.6, 'B')], yaw=[(0, 'A'), (.48, -5), (.72, 5), (.92, 9), (1.2, 2), (1.6, 'B')], side=[(0, 'A'), (.26, -.6), (.50, -.95), (.72, .35), (.88, .50), (1.04, -.30), (1.22, .05), (1.6, 'B')], ahead=[(0, 'A'), (.48, .15), (.72, .95), (.90, .55), (1.2, .5), (1.6, 'B')], curl=[(0, 'A'), (.48, -4), (.74, 7), (.90, 11), (1.2, 2), (1.6, 'B')],
    neck=[(0, 'A'), (.24, N_['watch']), (.50, N_['drawn']), (.74, N_['watch']), (1.6, 'B')], mouth=[(0, 'A'), (.24, 1.2, 3.2, 7.1), (.50, .7, 4.0, 6.4), (.70, 1.1, 2.9, 6.8), (.88, 1.7, 2.3, 6.8), (1.15, 1.0, 2.6, 7.4), (1.6, 'B')], look=[(0, 'A'), (.17, -18, 50, 8), (.48, -29, 70, 16), (.70, -31, 68, 8), (.88, -28, 60, -10), (1.12, -17, 28, -2), (1.6, 'B')], jaw=[(0, 'A'), (.24, 14), (.46, 28), (.70, 36), (.88, 26), (1.05, 8), (1.6, 'B')], throat=[(0, 'A'), (.4, .5), (.9, 0), (1.6, 'B')], lids=[(0, 0), (.62, 0), (.69, .8), (.80, .2), (1.0, 0), (1.6, 'B')], breath=[(0, 'A'), (.46, 1.9), (.86, -1.2), (1.2, .9), (1.6, 'B')],
    hand_l=['way', (0, 4.75, 4.25, -1.), (.11, 4.75, 4.25, -.2), (.26, 5.0, 4.6, 1.5), (.43, 5.6, 5.5, 3.9), (.51, 5.75, 5.7, 4.0), (.60, 5.65, 5.45, 2.2), (.67, 5.50, 5.10, 0.), (.71, 5.38, 5.0, -.5), (.80, 4.85, 4.62, -.6), (.88, 4.36, 4.28, -.5), (.96, 4.24, 4.18, -.2), (1.06, 4.42, 4.22, .42), (1.18, 4.75, 4.25, 0.), (1.28, 4.75, 4.25, -1.)], on_l=[(0, 1), (.14, 1), (.40, .82), (.52, .82), (.63, 1), (1.6, 1)], tuck=[(0, 'A'), (.14, 1.5), (.42, 1.0), (.52, 1.0), (.64, 1.5), (1.6, 'B')], lift=[(0, 0), (.12, 0), (.42, 34), (.52, 36), (.66, 0), (1.6, 'B')], fan_l=[(0, 'A'), (.28, 10, 1.35), (.50, 22, 1.65), (.68, 6, 1.45), (.90, 12, 1.4), (1.08, 5, 1.3), (1.25, 0, 1.15), (1.6, 'B')], fan_r=[(0, 'A'), (.46, 9, 1.28), (.84, -3, 1.1), (1.1, 6, 1.2), (1.6, 'B')], elbow_l=[(0, 'A'), (.44, 1.3, 1.5, -.4), (.66, 1.3, 1.1, -.4), (.88, .9, 1.7, -.95), (1.2, 'B'), (1.6, 'B')], elbow_r=[(0, 'A'), (.48, 1.0, 1.7, -.5), (.84, .6, 2.3, -.35), (1.6, 'B')],
    tail=[(0, 'A'), (.48, TAILS['down']), (.80, TAILS['high']), (1.15, TAILS['down']), (1.6, 'B')], sway=[(0, 'A'), (.50, 2.0), (.88, -2.2), (1.2, .4), (1.6, 'B')], stamps=[(.67, 1, 1.7), (1.18, 1, .4)]),
    moments=dict(turnsHead=[.12], sign=[0., .50], blow=[.58, .74], rakes=[[.68, .90]], canLeave=[1.20], leftHandStrikes=[.67, 1.18], screams=[[.42, .72]]))

# ---------------------------------------------------------------------------------------------- she turns to whoever got behind her: 90 degrees in four stamping steps, never faster than a body of twenty tons goes round. The head is there first and pulls the neck after it, the trunk bends into the turn, hand and far foot step, then the other two; the fans stand half open for balance, the tail is dragged round behind and arrives last
both('turn_step', 2.4, dict(
    muscle=dict(yaw=7., roll=8.),
    high=[(0, 'A'), (.22, 3.14), (.52, 2.78), (.76, 3.12), (1.02, 2.76), (1.26, 3.12), (1.48, 2.78), (1.72, 3.10), (1.95, 2.72), (2.15, 2.92), (2.4, 'B')], pitch=[(0, 'A'), (.30, 2), (.56, -1), (.80, 2), (1.05, -1), (1.30, 2), (1.52, -1), (1.74, 2), (1.98, -2), (2.4, 'B')], roll=[(0, 'A'), (.26, 6), (.56, -3), (.76, -6), (1.02, 2), (1.24, 6), (1.50, -3), (1.72, -6), (1.96, 2), (2.25, 'B'), (2.4, 'B')], yaw=[(0, 'A'), (.40, 5), (1.40, 4), (1.90, -1), (2.22, 'B'), (2.4, 'B')], side=[(0, 'A'), (.26, -.45), (.60, .10), (.76, .45), (1.05, .05), (1.24, -.40), (1.54, .10), (1.72, .45), (1.98, .05), (2.25, 'B'), (2.4, 'B')], ahead=[(0, 'A'), (.5, .7), (1.85, .7), (2.25, 'B'), (2.4, 'B')], curl=[(0, 'A'), (.40, 11), (1.30, 11), (1.80, 1), (2.0, -1), (2.25, 'B'), (2.4, 'B')],
    neck=[(0, 'A'), (.26, N_['watch']), (1.9, N_['watch']), (2.4, 'B')], mouth=[(0, 'A'), (.26, 2.9, 3.2, 6.6), (.80, 3.3, 3.0, 6.3), (1.30, 2.9, 2.9, 6.7), (1.75, 1.2, 2.7, 7.6), (2.05, 0, 2.6, 7.9), (2.4, 'B')], look=[(0, 'A'), (.20, -12, 48, 8), (.80, -15, 50, 9), (1.30, -14, 40, 6), (1.75, -14, 14, 0), (2.05, -15, -3, -2), (2.4, 'B')], jaw=[(0, 'A'), (.25, 9), (.55, 14), (.8, 8), (1.1, 13), (1.95, 9), (2.4, 'B')], lids=[(0, 0), (.10, 0), (.17, .8), (.27, 0), (2.4, 'B')], breath=[(0, 'A'), (.4, 1.6), (.9, .2), (1.4, 1.6), (2.0, -.4), (2.4, 'B')],
    fan_l=[(0, 'A'), (.28, 17, 1.6), (.56, 6, 1.45), (.90, 9, 1.4), (1.24, 17, 1.6), (1.52, 5, 1.4), (2.0, 5, 1.2), (2.4, 'B')], fan_r=[(0, 'A'), (.40, 9, 1.4), (.76, 17, 1.6), (1.04, 6, 1.45), (1.40, 9, 1.4), (1.72, 16, 1.55), (1.98, 1, 1.2), (2.4, 'B')],
    tail=[(0, 'A'), (.4, TAILS['down']), (1.7, TAILS['down']), (2.4, 'B')], sway=[(0, 'A'), (.50, -2.2), (1.10, -3.6), (1.60, -3.0), (2.10, .5), (2.4, 'B')], fling=[(0, 0), (.5, -3), (1.2, -4), (1.7, -1), (2.05, 1.5), (2.4, 0)], stamps=[(.52, 1, 1.3), (.98, -1, 1.3), (1.44, 1, 1.3), (1.92, -1, 1.6)]),
    root=turns((0, 0), (.12, 0), (.48, 14), (1.02, 45), (1.56, 76), (1.96, 90), (2.4, 90)), feet=dict(hand_l=[(.06, .52, 1.15), (.98, 1.44, 1.15)], foot_r=[(.14, .50, .34), (1.06, 1.42, .34)], hand_r=[(.52, .98, 1.15), (1.44, 1.92, 1.2)], foot_l=[(.60, .96, .34), (1.52, 1.90, .34)]),
    moments=dict(turnsHead=[.12], canLeave=[2.02], leftHandStrikes=[.52, 1.44], rightFootStrikes=[.50, 1.42], rightHandStrikes=[.98, 1.92], leftFootStrikes=[.96, 1.90]))


# ---------------------------------------------------------------------------------------------- after the third slam she is spent: she doesn't come up again. One hand after the other gives way outwards, the head hangs before her where a sword reaches it, the flanks pump; then she gathers herself. The part of one movement that comes after the last slam, so it goes on without a seam
SPENT = LEAVES + AGAIN2; HUNG = lambda t, *K: [(round(t + k[0], 2), *k[1:]) for k in K]
def pants(a, b, P, up, down, *K):
    """Quick deep breaths between two moments, the last ones smaller: a command that goes to and fro."""
    n = int((b - a) / P); return [x for i in range(n) for x in ((round(a + i * P, 2), up * (1 - .45 * i / n)), (round(a + (i + .45) * P, 2), down * (1 - .3 * i / n)))]


def slam_tired():
    first = lambda v, e=SPENT: [x for x in v if x[0] <= e]; K = {k: first(v) if isinstance(v, list) and k != 'stamps' else v for k, v in slam_again().items()}; e = SPENT + 3.6; h = lambda *k: HUNG(SPENT, *k); wide = lambda *k: [(x[0], round(SPENT + x[1], 2), *x[2:]) for x in h(*k)]; up = lambda k, *v: K.update({k: K.get(k, [(0, 'A')]) + h(*v) + [(e, 'B')]})
    up('high', (.40, 2.52), (.75, 2.52), (2.40, 2.56), (2.62, 2.54), (3.05, 2.96)); up('pitch', (.45, -5), (.85, -6), (2.55, -5), (3.05, 1)); up('roll', (.30, 5), (.70, -4), (1.2, 2), (2.5, 2), (2.75, 5), (3.10, -4)); up('yaw', (.8, -3), (2.5, -2)); up('side', (.30, -.25), (.70, .25), (1.2, .05), (2.72, -.25), (3.08, .22)); up('ahead', (.5, .95), (.9, 1.05), (2.55, 1.0), (3.05, .5))
    up('neck', (.55, N_['out']), (2.45, N_['out']), (3.0, N_['watch'])); up('mouth', (.45, .3, 1.25, 8.3), (.80, .5, .85, 8.45), (1.5, .35, 1.0, 8.4), (2.1, .3, .95, 8.4), (2.5, .2, 1.1, 8.3), (3.05, 0, 2.9, 7.7)); up('look', (.45, -30, 4, 6), (.85, -34, 8, 13), (1.6, -30, 5, 10), (2.45, -28, 0, 4), (2.70, -12, 6, -10), (2.85, -12, -6, 10), (3.05, -14, 0, 0))
    up('jaw', *pants(.42, 2.35, .64, 12, 27), (2.62, 6), (3.1, 6)); up('breath', *pants(.42, 2.35, .64, 3.4, -2.0), (2.75, 2.4), (3.2, -.4)); up('throat', (2.6, .3), (3.1, 0)); up('lids', (.30, .15), (.75, .55), (1.05, .35), (1.55, .62), (2.3, .45), (2.62, .9), (2.78, 0)); up('tongue', (.4, 0), (.8, .30), (2.3, .30), (2.65, 0))
    up('tail', (.6, TAILS['slack']), (2.5, TAILS['slack']), (3.1, TAILS['down'])); up('sway', (.8, 1.4), (2.4, .8), (3.0, -.8)); up('elbow_l', (.45, 1.2, 1.1, -.6), (2.5, 1.2, 1.1, -.6), (3.3, 'B')); up('elbow_r', (.85, 1.2, 1.1, -.6), (2.85, 1.2, 1.1, -.6), (3.5, 'B')); up('fan_l', (.42, -8, 1.25), (1.2, -14, 1.3), (2.4, -13, 1.3), (2.9, 6, 1.25)); up('fan_r', (.80, -8, 1.25), (1.5, -14, 1.3), (2.6, -13, 1.3), (3.2, 6, 1.25)); K.update({k: v[:-1] + [(e, 'B')] if v[-1][0] < e and isinstance(v[-1][1], str) else v + [(e, *v[-1][1:])] for k, v in K.items() if k in ('tuck', 'lift', 'sweep', 'on_l', 'on_r')})
    heave = lambda late_: lambda T: (lambda u: sm((u - .55) / .5) * (1 - sm((u - 2.35) / .3)) * np.sin(2 * np.pi * (u - .45 - late_) / .64))(T - SPENT); swell = lambda *v: lambda T: np.outer(heave(.10)(T), v)      # breast and back go up and down with it, neck and head after them
    return dict(K, plus=dict(high=lambda T: .10 * heave(0)(T), pitch=lambda T: 1.6 * heave(.04)(T), mouth=swell(0, .20, -.10), look=swell(4.5, 0, 0), fan_l=swell(4., 0), fan_r=swell(4., 0)), stamps=K['stamps'] + h((.38, 1, .8), (.80, -1, .8), (2.90, 1, .6), (3.24, -1, .6)), hand_l=[*FALLS['hand_l'], (2.84, 3.82, 'B', 1.4), *wide((.10, .40, 5.75, 4.75, .40), (2.56, 2.90, 'B', .50))], hand_r=[*FALLS['hand_r'], (2.86, 3.82, 'B', 1.4), *wide((.50, .82, -5.70, 4.30, .40), (2.92, 3.24, 'B', .50))])


one('slam_thrice', SPENT + 3.6, slam_tired()); S.CUT['slam_thrice'] = (('slam_tired', SPENT, SPENT + 3.6, 'slam_again', 'stand'),)
MOMENTS['slam_tired'] = dict(leftHandStrikes=[.38, 2.90], rightHandStrikes=[.80, 3.24], headHangs=[[.60, 2.45]], breathesOut=[.70, 1.34, 1.98], canLeave=[3.30])


# ---------------------------------------------------------------------------------------------- the breath bursts in her throat: the head is thrown up, she coughs fire and smoke, sways, and the head sinks until it hangs before her in reach of every sword; there she retches twice more. Then she shakes it off
one('chokes', 3.2, dict(
    high=[(0, 'A'), (.12, 3.14), (.26, 3.20), (.55, 2.66), (.78, 2.82), (1.0, 2.56), (1.28, 2.62), (1.44, 2.74), (1.60, 2.48), (1.82, 2.62), (2.0, 2.70), (2.16, 2.50), (2.45, 2.62), (2.85, 3.0), (3.2, 'B')], pitch=[(0, 'A'), (.20, 9), (.42, 5), (.60, -5), (.80, -2), (1.0, -7), (1.30, -5), (1.44, -1), (1.60, -8), (1.85, -5), (2.0, -2), (2.15, -7), (2.45, -4), (2.85, 1), (3.2, 'B')], roll=[(0, 'A'), (.22, -5), (.55, 5), (1.0, -3), (1.6, 3), (2.4, 0), (2.7, 4), (2.95, -2), (3.2, 'B')], yaw=[(0, 'A'), (.25, 4), (.65, -5), (1.1, 3), (1.8, -2), (2.6, 0), (3.2, 'B')], side=[(0, 'A'), (.25, .30), (.70, -.30), (1.2, .18), (1.9, -.10), (2.6, 0), (3.2, 'B')], ahead=[(0, 'A'), (.22, -.50), (.60, .45), (1.0, .85), (1.42, .55), (1.60, 1.05), (1.98, .65), (2.15, .98), (2.45, .85), (2.9, .5), (3.2, 'B')],
    neck=[(0, 'A'), (.20, N_['up']), (.40, N_['up']), (.75, N_['watch']), (1.10, N_['out']), (2.4, N_['out']), (2.85, N_['watch']), (3.2, 'B')], mouth=[(0, 'A'), (.18, .5, 5.1, 6.3), (.36, .3, 4.6, 6.6), (.58, -.8, 2.5, 7.7), (.74, -.6, 2.7, 7.5), (1.0, .2, 1.05, 8.25), (1.24, .9, 1.15, 8.05), (1.42, .8, 1.55, 7.7), (1.57, .2, .80, 8.6), (1.80, -.6, 1.05, 8.2), (1.99, -.5, 1.35, 7.85), (2.13, 0, .85, 8.45), (2.38, .3, 1.15, 8.2), (2.85, 0, 2.95, 7.6), (3.2, 'B')], look=[(0, 'A'), (.16, 26, 8, 16), (.36, 10, 2, -8), (.58, -30, -14, -16), (.74, -14, -8, -6), (.94, -38, 2, 4), (1.24, -34, 14, 14), (1.42, -24, 10, 10), (1.56, -44, 2, -2), (1.82, -34, -10, -14), (1.99, -26, -8, -8), (2.12, -42, 0, 2), (2.36, -32, 4, 4), (2.55, -16, 16, 20), (2.68, -14, -16, -20), (2.82, -14, 10, 12), (2.98, -14, 0, 0), (3.2, 'B')],
    jaw=[(0, 'A'), (.08, 14), (.18, 44), (.32, 20), (.46, 16), (.56, 42), (.70, 16), (.84, 14), (.94, 40), (1.12, 18), (1.46, 12), (1.56, 34), (1.74, 15), (2.02, 12), (2.12, 28), (2.3, 12), (2.6, 6), (3.2, 'B')], throat=[(0, 'A'), (.06, 1.5), (.20, .2), (.44, 1.2), (.58, .2), (.82, 1.1), (.96, .1), (1.44, .9), (1.58, .1), (2.0, .7), (2.14, 0), (3.2, 'B')], lids=[(0, 0), (.05, 1), (.30, .8), (.42, .2), (.55, .9), (.75, .3), (.93, .8), (1.2, .45), (1.55, .9), (1.8, .45), (2.11, .85), (2.4, .4), (2.52, 1), (2.84, .9), (2.95, 0), (3.2, 'B')], breath=[(0, 'A'), (.08, 2.4), (.22, -1.4), (.44, 1.2), (.60, -1.8), (.84, .9), (.98, -2.0), (1.42, 1.8), (1.60, -1.8), (2.0, 1.6), (2.16, -1.6), (2.7, 2.6), (3.2, 'B')], tongue=[(0, 0), (.8, 0), (1.1, .35), (2.3, .35), (2.55, 0), (3.2, 0)],
    tail=[(0, 'A'), (.25, TAILS['whip']), (.7, TAILS['high']), (1.2, TAILS['slack']), (2.4, TAILS['slack']), (2.9, TAILS['down']), (3.2, 'B')], sway=[(0, 'A'), (.25, -2.6), (.75, 2.4), (1.3, -1.), (2.4, .6), (3.2, 'B')], hand_l=[(.30, .62, 5.45, 4.70, .50), (2.42, 2.74, 'B', .42)], hand_r=[(.66, .96, -5.35, 4.20, .42), (2.74, 3.02, 'B', .42)], elbow_l=[(0, 'A'), (.62, 1.1, 1.3, -.5), (2.4, 1.1, 1.3, -.5), (3.0, 'B'), (3.2, 'B')], elbow_r=[(0, 'A'), (.96, 1.1, 1.3, -.5), (2.6, 1.1, 1.3, -.5), (3.2, 'B')],
    fan_l=[(0, 'A'), (.22, 26, 1.55), (.62, 1, 1.15), (1.3, -10, 1.25), (2.4, -9, 1.25), (2.85, 7, 1.25), (3.2, 'B')], fan_r=[(0, 'A'), (.22, 26, 1.55), (.70, 4, 1.2), (1.1, -8, 1.2), (2.5, -9, 1.25), (2.95, 7, 1.25), (3.2, 'B')], stamps=[(.62, 1, 1.0), (.96, -1, 1.0), (2.74, 1, .6), (3.02, -1, .5)]),
    dict(struck=[.03], coughs=[.17, .55, .93, 1.55, 2.11], leftHandStrikes=[.62, 2.74], rightHandStrikes=[.96, 3.02], headHangs=[[.95, 2.42]], shakesHead=[2.55, 2.82], canLeave=[3.02]))


# ---------------------------------------------------------------------------------------------- the line breath: she has somebody far ahead of her. One hand goes out and plants itself, she sits back into her hips, the head rises straight up over her shoulders with its nose tucked down at them, breast and throat fill. Then her weight goes forward like a hammer, the neck stretches, and the fire strikes the ground right before her and runs out from there in one line; it pushes her back into her hind feet, one of them has to step. When it stops there is nothing to lean on any more: she tips forward, coughs smoke, takes hand and foot back
one('line_breath', 4.6, dict(
    muscle=dict(pitch=11., high=11., ahead=10.),
    high=[(0, 'A'), (.34, 2.74), (.60, 2.70), (1.22, 3.42), (1.32, 3.42), (1.56, 2.60), (1.80, 2.66), (2.6, 2.58), (3.38, 2.62), (3.62, 2.50), (4.0, 2.80), (4.6, 'B')], pitch=[(0, 'A'), (.40, -1), (1.20, 13), (1.30, 13), (1.56, -4), (1.85, -2), (3.36, -1), (3.62, -5), (4.0, 0), (4.6, 'B')], roll=[(0, 'A'), (.36, 5), (.64, -4), (1.2, -1), (1.6, -2), (2.6, 1), (3.4, -1), (3.72, 5), (4.0, -3), (4.6, 'B')], yaw=[(0, 'A'), (.4, -2), (1.2, 0), (3.4, 0), (4.6, 'B')], side=[(0, 'A'), (.34, -.40), (.66, .12), (1.2, 0), (3.4, 0), (3.70, -.35), (4.02, .08), (4.6, 'B')], ahead=[(0, 'A'), (.40, .35), (1.18, -.85), (1.30, -.88), (1.58, 1.02), (1.80, .85), (2.10, .50), (2.8, .22), (3.38, .08), (3.64, .80), (4.05, .55), (4.6, 'B')],
    neck=[(0, 'A'), (.45, N_['watch']), (1.10, N_['drawn']), (1.30, N_['drawn']), (1.72, N_['out']), (3.4, N_['out']), (3.75, N_['watch']), (4.6, 'B')], bend=[(0, 'A'), (.7, [0.] * 12), (4.6, 'B')], mouth=[(0, 'A'), (.30, .1, 3.1, 7.7), (.70, 0, 4.7, 6.4), (1.14, 0, 6.35, 5.35), (1.28, 0, 6.4, 5.25), (1.42, 0, 5.2, 6.6), (1.62, 0, 3.6, 8.7), (1.90, 0, 2.95, 9.6), (2.4, 0, 2.8, 9.75), (3.38, 0, 2.85, 9.45), (3.62, 0, 2.2, 9.0), (3.80, .1, 2.6, 8.4), (4.15, .1, 2.7, 7.9), (4.6, 'B')], look=[(0, 'A'), (.28, -10, 0, 0), (.70, -18, 0, 0), (1.14, -30, 0, 0), (1.26, -33, 0, 0), (1.315, -49.7, 0, 0), (1.415, -49.2, 0, 0), (1.515, -39.8, 0, 0), (1.635, -13.8, 0, 0), (1.775, -.6, 0, 0), (1.935, 6.0, 0, 0), (2.135, 9.5, 0, 0), (2.365, 11.2, 0, 0), (2.60, 12.25, 0, 0), (2.90, 12.6, 0, 0), (3.44, 12.6, 0, 0), (3.62, -22, 0, 0), (3.78, -12, 5, 5), (4.15, -14, -2, -2), (4.6, 'B')],
    jaw=[(0, 'A'), (.40, 5), (1.0, 11), (1.22, 14), (1.31, 46), (1.6, 43), (3.32, 41), (3.46, 7), (3.62, 7), (3.70, 26), (3.92, 7), (4.6, 'B')], throat=[(0, 'A'), (.35, .1), (1.20, 1.6), (1.34, 1.3), (1.52, .8), (3.36, .6), (3.6, 0), (4.6, 'B')], heat=[(0, 'A'), (.45, 0), (1.25, 9), (1.42, 15), (3.38, 15), (3.8, 1), (4.6, 'B')], lids=[(0, 0), (1.30, 0), (1.44, .45), (3.36, .4), (3.55, 0), (3.72, .8), (3.95, 0), (4.6, 'B')], breath=[(0, 'A'), (.34, -.6), (1.24, 3.8), (1.36, 3.6), (3.38, -1.7), (3.72, -1.2), (4.10, 1.8), (4.6, 'B')],
    hand_l=[(.14, .60, 5.35, 5.10, .85), (3.50, 3.96, 'B', .75)], foot_r=[(1.94, 2.26, -1.62, -2.65, .26), (3.44, 3.80, 'B', .26)], elbow_l=[(0, 'A'), (1.24, .45, 2.3, -.35), (1.58, 1.15, 1.5, -.55), (3.4, 1.0, 1.7, -.5), (4.6, 'B')], elbow_r=[(0, 'A'), (1.24, .45, 2.3, -.35), (1.58, 1.15, 1.5, -.55), (3.4, 1.0, 1.7, -.5), (4.6, 'B')],
    fan_l=[(0, 'A'), (.40, 14, 1.4), (.66, 2, 1.2), (1.24, 24, 1.55), (1.60, 3, 1.25), (1.9, 9, 1.32), (3.36, 11, 1.34), (3.64, 0, 1.15), (4.05, 8, 1.3), (4.6, 'B')], fan_r=[(0, 'A'), (.40, 5, 1.2), (1.24, 24, 1.55), (1.60, 3, 1.25), (1.9, 9, 1.32), (3.36, 11, 1.34), (3.64, 0, 1.15), (4.05, 6, 1.25), (4.6, 'B')],
    tail=[(0, 'A'), (.6, TAILS['down']), (1.2, TAILS['high']), (1.60, TAILS['prop']), (3.40, TAILS['prop']), (3.8, TAILS['high']), (4.6, 'B')], sway=[(0, 'A'), (.6, 1.4), (1.3, -1.0), (2.2, .8), (3.2, -.8), (3.8, .8), (4.6, 'B')], stamps=[(.60, 1, 1.1), (1.54, 0, 1.0), (2.26, -1, .4), (3.96, 1, .8)],
    plus=dict(mouth=shakes(1.45, 3.36, (.05, .02, .05), 71), look=shakes(1.95, 3.36, (.04, .4, 1.8), 72), jaw=shakes(1.45, 3.36, (2.0,), 73), high=shakes(1.45, 3.36, (.03,), 74), fan_l=shakes(1.5, 3.36, (2.2, 0), 75), fan_r=shakes(1.5, 3.36, (2.2, 0), 76))),
    dict(drawsBreath=[[.36, 1.26]], sign=[0., 1.4], blow=[1.4, 3.4], canLeave=[4.0], leftHandStrikes=[.60, 3.96], rightFootStrikes=[2.26, 3.80], coughs=[3.74]), flame=(1.4, 3.4))


# ---------------------------------------------------------------------------------------------- she spits: it comes up her throat in two gulps, the head goes back between her shoulders with shut teeth, and her whole front throws it: breast, neck, head, one after the other, the jaws last. A lump of burning pitch, ahead and up; what hangs from her teeth she shakes off
one('spit', 1.7, dict(
    muscle=dict(pitch=12., high=12., ahead=11.),
    high=[(0, 'A'), (.20, 2.78), (.52, 2.84), (.70, 3.22), (.88, 2.80), (1.10, 2.78), (1.7, 'B')], pitch=[(0, 'A'), (.20, -2), (.50, 1), (.68, 10), (.88, 0), (1.1, -2), (1.7, 'B')], roll=[(0, 'A'), (.3, 2), (.7, -1), (1.1, -2), (1.7, 'B')], yaw=[(0, 'A'), (.4, -3), (.7, 1), (1.7, 'B')], side=[(0, 'A'), (.4, .1), (1.7, 'B')], ahead=[(0, 'A'), (.22, .25), (.52, -.62), (.72, .55), (.90, .85), (1.15, .45), (1.7, 'B')],
    neck=[(0, 'A'), (.24, N_['watch']), (.52, N_['drawn']), (.70, N_['up']), (.84, N_['up']), (1.12, N_['watch']), (1.7, 'B')], bend=[(0, 'A'), (.4, [0.] * 12), (1.7, 'B')], mouth=[(0, 'A'), (.14, 0, 2.7, 7.6), (.24, 0, 3.3, 7.1), (.34, 0, 2.95, 6.7), (.52, 0, 3.55, 5.75), (.65, 0, 5.3, 7.2), (.77, 0, 5.7, 7.9), (.94, .1, 4.3, 8.3), (1.15, .1, 2.8, 8.2), (1.7, 'B')], look=[(0, 'A'), (.14, -20, 0, 0), (.24, -4, 0, 0), (.34, -22, 0, 0), (.50, -26, 0, 0), (.62, 44, 0, 0), (.74, 42, 0, 0), (.94, 6, 0, 0), (1.08, -16, 8, 10), (1.22, -14, -9, -10), (1.38, -13, 2, 2), (1.7, 'B')],
    jaw=[(0, 'A'), (.12, 8), (.22, 2), (.32, 10), (.42, 3), (.51, 5), (.57, 52), (.74, 44), (.92, 14), (1.06, 21), (1.20, 6), (1.7, 'B')], throat=[(0, 'A'), (.12, .9), (.24, .4), (.36, 1.2), (.44, .9), (.56, 1.7), (.70, .5), (.84, 0), (1.7, 'B')], heat=[(0, 'A'), (.2, 0), (.60, 8), (.72, 13), (1.1, 1), (1.7, 'B')], lids=[(0, 0), (.62, 0), (.70, .5), (.88, 0), (1.06, .7), (1.3, 0), (1.7, 'B')], breath=[(0, 'A'), (.50, 3.0), (.62, 2.8), (.78, -1.6), (1.25, 1.2), (1.7, 'B')],
    elbow_l=[(0, 'A'), (.54, .4, 2.3, -.35), (.80, 1.0, 1.7, -.5), (1.7, 'B')], elbow_r=[(0, 'A'), (.54, .4, 2.3, -.35), (.80, 1.0, 1.7, -.5), (1.7, 'B')], fan_l=[(0, 'A'), (.52, 18, 1.48), (.82, 2, 1.18), (1.15, 7, 1.28), (1.7, 'B')], fan_r=[(0, 'A'), (.52, 18, 1.48), (.82, 2, 1.18), (1.15, 7, 1.28), (1.7, 'B')],
    tail=[(0, 'A'), (.50, TAILS['high']), (.82, TAILS['down']), (1.7, 'B')], sway=[(0, 'A'), (.5, 1.2), (.85, -1.0), (1.7, 'B')], stamps=[(.86, 0, .7)]),
    dict(gurgles=[[.08, .60]], sign=[0., .65], spits=[.70], blow=[.70, .74], canLeave=[1.10], shakesHead=[1.08, 1.22]))


# ---------------------------------------------------------------------------------------------- she spits three times straight up, on all fours: she sets her hands, the neck climbs until it stands like a mast over her breast, and every lump that leaves it kicks her down into her elbows
UPS = (.80, 1.20, 1.60); up3 = lambda rest, push, before=.14, after_=.08: [x for i, t in enumerate(UPS) for x in ((round(t - before, 2), *rest(i)), (round(t + after_, 2), *push(i)))]
one('spit_up', 2.6, dict(
    muscle=dict(pitch=14., high=15., ahead=11.),
    high=[(0, 'A'), (.28, 2.66), *up3(lambda i: (3.30 - .04 * i,), lambda i: (2.98 - .04 * i,)), (2.0, 2.98), (2.6, 'B')], pitch=[(0, 'A'), (.28, -3), *up3(lambda i: (15,), lambda i: (9.5,)), (2.0, 3), (2.6, 'B')], roll=[(0, 'A'), (.3, 2), (.8, 0), (1.2, 2), (1.6, -2), (2.6, 'B')], yaw=[(0, 'A'), (.8, 0), (1.2, 3), (1.6, -3), (2.1, 0), (2.6, 'B')], side=[(0, 'A'), (.8, 0), (2.6, 'B')], ahead=[(0, 'A'), (.28, .45), (.66, -.40), (1.7, -.40), (2.05, .35), (2.6, 'B')],
    neck=[(0, 'A'), (.26, N_['watch']), (.62, N_['up']), (1.75, N_['up']), (2.1, N_['watch']), (2.6, 'B')], bend=[(0, 'A'), (.4, [0.] * 12), (2.6, 'B')], mouth=[(0, 'A'), (.14, 0, 2.6, 7.5), (.28, 0, 2.9, 7.2), (.46, 0, 5.8, 6.0), *up3(lambda i: ((0, .3, -.3)[i], 7.0, 4.9), lambda i: ((0, .5, -.5)[i], 8.5, 4.9), .18, -.02), (1.80, -.3, 7.0, 5.9), (2.08, 0, 4.0, 7.4), (2.6, 'B')], look=[(0, 'A'), (.14, -22, 0, 0), (.28, -12, 0, 0), (.46, 24, 0, 0), *up3(lambda i: (68, 0, 0), lambda i: (104, 0, 0), .18, -.02), (1.80, 40, 0, 0), (2.02, -8, 0, 0), (2.18, -15, 6, 6), (2.6, 'B')],
    jaw=[(0, 'A'), (.16, 7), (.28, 2), (.56, 4), *up3(lambda i: (3,), lambda i: (56,), .19, -.09), (1.74, 14), (2.0, 16), (2.2, 5), (2.6, 'B')], throat=[(0, 'A'), (.16, .9), (.28, .5), *up3(lambda i: (1.7,), lambda i: (.3,), .11, .06), (1.85, 0), (2.6, 'B')], heat=[(0, 'A'), (.25, 0), (.75, 10), (1.65, 12), (2.0, 1), (2.6, 'B')], lids=[(0, 0), (1.9, 0), (2.0, .7), (2.2, 0), (2.6, 'B')], breath=[(0, 'A'), (.28, -.4), *up3(lambda i: (3.2 - .5 * i,), lambda i: (1.2 - .7 * i,)), (2.2, 1.6), (2.6, 'B')],
    elbow_l=[(0, 'A'), (.66, .45, 2.2, -.35), *up3(lambda i: (.5, 2.1, -.4), lambda i: (1.05, 1.6, -.5))[1:], (2.6, 'B')], elbow_r=[(0, 'A'), (.66, .45, 2.2, -.35), *up3(lambda i: (.5, 2.1, -.4), lambda i: (1.05, 1.6, -.5))[1:], (2.6, 'B')], fan_l=[(0, 'A'), (.28, -2, 1.12), *up3(lambda i: (17, 1.48), lambda i: (6, 1.32)), (2.1, 5, 1.22), (2.6, 'B')], fan_r=[(0, 'A'), (.28, -2, 1.12), *up3(lambda i: (17, 1.48), lambda i: (6, 1.32)), (2.1, 5, 1.22), (2.6, 'B')],
    tail=[(0, 'A'), (.66, TAILS['prop']), (1.75, TAILS['prop']), (2.1, TAILS['down']), (2.6, 'B')], sway=[(0, 'A'), (.8, .8), (1.6, -.8), (2.6, 'B')], stamps=[(.86, 0, .8), (1.26, 0, .8), (1.66, 0, .8)]),
    dict(gurgles=[[.08, .70]], sign=[0., .8], spits=[*UPS], blow=[.8, 1.64], canLeave=[2.10]))


# ---------------------------------------------------------------------------------------------- both wings at once, in rage: she sits back, heaves breast and hands off the ground, opens both wings high beside her head and screams; then she lets herself fall ahead, the wings slap down before her and rake apart, from ahead to behind, while her breast comes down between them. She lies there with her arms behind her and has to fetch them back one after the other
one('swipe_both', 2.9, dict(
    firm=1, lies=dict(l=1.53, r=1.53), drags=.03, led=.3, muscle=dict(pitch=11., high=12., ahead=10.),
    high=[(0, 'A'), (.24, 2.62), (.70, 3.86), (.78, 3.90), (.92, 3.62), (1.06, 3.05), (1.20, 2.36), (1.30, 2.30), (1.44, 2.44), (1.60, 2.40), (1.86, 2.56), (2.16, 2.86), (2.52, 'B'), (2.9, 'B')], pitch=[(0, 'A'), (.24, -3), (.70, 22), (.80, 23), (.98, 12), (1.20, -4), (1.45, -1), (1.9, -2), (2.4, 0), (2.64, 'B'), (2.9, 'B')], roll=[(0, 'A'), (.7, 2), (1.2, -1), (1.58, 0), (1.90, 4), (2.22, -3), (2.52, 'B'), (2.9, 'B')], yaw=[(0, 'A'), (.7, -2), (1.2, 1), (2.9, 'B')], side=[(0, 'A'), (1.5, 0), (1.88, -.2), (2.2, .15), (2.52, 'B'), (2.9, 'B')], ahead=[(0, 'A'), (.24, .35), (.70, -.95), (.80, -1.0), (1.00, .1), (1.22, .95), (1.5, .85), (2.2, .6), (2.6, 'B'), (2.9, 'B')],
    neck=[(0, 'A'), (.26, N_['watch']), (.70, N_['drawn']), (1.02, N_['drawn']), (1.26, N_['still']), (1.7, N_['watch']), (2.9, 'B')], bend=[(0, 'A'), (.6, [0.] * 12), (2.9, 'B')], mouth=[(0, 'A'), (.22, 0, 2.5, 7.2), (.66, 0, 5.7, 5.7), (.80, 0, 5.8, 5.8), (1.02, 0, 4.0, 7.0), (1.24, 0, 2.3, 7.7), (1.50, .1, 2.0, 7.8), (2.0, .1, 2.6, 7.7), (2.9, 'B')], look=[(0, 'A'), (.22, -20, 0, 0), (.66, -14, 0, 0), (.80, -18, 0, 0), (1.02, -26, 0, 0), (1.24, -12, 0, 2), (1.50, -20, -3, -3), (2.0, -16, 3, 2), (2.9, 'B')],
    jaw=[(0, 'A'), (.24, 7), (.56, 22), (.74, 44), (1.16, 38), (1.30, 12), (1.55, 20), (2.0, 5), (2.9, 'B')], throat=[(0, 'A'), (.5, .9), (.9, .5), (1.3, 0), (2.9, 'B')], lids=[(0, 0), (1.12, 0), (1.21, .9), (1.42, .2), (1.6, 0), (2.9, 'B')], breath=[(0, 'A'), (.24, -.4), (.62, 3.0), (1.20, -1.6), (1.75, 1.8), (2.3, -.3), (2.9, 'B')],
    on_l=[(0, 1), (.24, 1), (.48, 0), (1.44, 0), (1.62, 1), (2.9, 1)], on_r=[(0, 1), (.26, 1), (.50, 0), (1.46, 0), (1.66, 1), (2.9, 1)], hand_l=[(.26, 1.50, 6.5, -1.8, 1.8), (1.60, 2.14, 'B', .7)], hand_r=[(.28, 1.52, -6.4, -1.9, 1.8), (1.74, 2.28, 'B', .7)], elbow_l=[(0, 'A'), (1.5, .8, 1.4, -.6), (2.4, 'B'), (2.9, 'B')], elbow_r=[(0, 'A'), (1.5, .8, 1.4, -.6), (2.5, 'B'), (2.9, 'B')], early=[(0, 0), (.26, .10), (1.15, .08), (1.5, 0), (2.9, 0)],
    tuck=[(0, 'A'), (.24, 1.3), (.52, .16), (.68, -.02), (1.30, .02), (1.54, .06), (1.90, 1.6), (2.9, 'B')], lift=[(0, 0), (.26, 10), (.54, 36), (.70, 34), (.86, -30), (1.03, -44), (1.20, -36), (1.52, -30), (1.84, 0), (2.9, 'B')], fore_up=[(0, 0), (.50, -10), (.66, -8), (.84, 20), (1.10, 24), (1.52, 16), (1.84, 0), (2.9, 'B')], sweep=[(0, 0), (.26, 8), (.56, 42), (.82, 52), (.98, 44), (1.30, -40), (1.54, -43), (1.84, 0), (2.9, 'B')], fore_on=[(0, 0), (.26, 6), (.56, 34), (.82, 50), (.98, 44), (1.30, -40), (1.54, -40), (1.84, 0), (2.9, 'B')], tilt=[(0, 0), (.56, -.10), (.88, .16), (1.20, .28), (1.55, 0), (2.9, 'B')], swing=[(0, 0), (.58, 0), (.74, 1), (1.44, 1), (1.60, 0), (2.9, 0)], splay=[(0, 0), (.6, 2), (.95, 6), (1.30, 6), (1.56, 0), (2.9, 'B')],
    fold_l=[(0, 0), (1.50, 0), (1.66, .14), (1.84, .38), (2.04, .63), (2.22, .84), (2.42, 1), (2.9, 1)], fold_r=[(0, 0), (1.54, 0), (1.72, .14), (1.93, .38), (2.13, .63), (2.31, .84), (2.51, 1), (2.9, 1)], tail=[(0, 'A'), (.62, TAILS['prop']), (.95, TAILS['prop']), (1.24, TAILS['high']), (1.7, TAILS['down']), (2.9, 'B')], sway=[(0, 'A'), (.7, -1.), (1.3, .9), (1.9, -.6), (2.9, 'B')], fan_l=[(0, 'A'), (2.9, 'B')], fan_r=[(0, 'A'), (2.9, 'B')], stamps=[(1.22, 0, 2.0), (2.14, 1, .6), (2.28, -1, .6)]),
    dict(drawsBreath=[[.22, .62]], handsLeave=[.27], wingsOpen=[.62], sign=[0., .80], screams=[[.62, 1.15]], blow=[1.18, 1.50], breastFalls=[1.22], wingSwings=[[.86, 1.50]], wingsLie=[1.52], leftHandStrikes=[2.14], rightHandStrikes=[2.28], canLeave=[2.16]))


# ---------------------------------------------------------------------------------------------- the pounce: `leap_off`, but quicker and out of deeper down. She doesn't wiggle her hips for long: everything sinks at once, belly flat on the ground, elbows high beside her back, the weight drawn back over the hind feet, eyes on the one she means; a blink of stillness, and she is gone. Through the air and down it is the old leap (the same way, the same `leap_land`)
POUNCE = .80


def pounce():
    """leap_off with its clock pressed together before the feet leave and running as ever after; what is her own is the crouch."""
    f = lambda t: round(t * POUNCE if t <= S.OFF_ else t - S.OFF_ + POUNCE, 3); K = {}; e = 1.75 - S.OFF_ + POUNCE
    for k, v in LINKS['leap_off'][3].items(): K[k] = v if callable(v) or not isinstance(v, list) else [x if isinstance(x, str) else (f(x[0]), f(x[1]), *x[2:]) if k in ('hand_l', 'hand_r') else (f(x[0]), *x[1:]) for x in v]
    late = lambda k, t: [x for x in K[k] if x[0] >= t]; U = POUNCE; K.update(carried=lambda T: (lambda s, h: (np.stack([h, S.LEAP * s], 1), 0 * T))(*S.leapt((T - U) / S.FLIES)), muscle=dict(high=15., ahead=12., pitch=15.),
        high=[(0, 'A'), (.16, 2.86), (.40, 2.40), (.63, 2.34)] + late('high', U), pitch=[(0, 'A'), (.20, -2), (.42, 2.5), (.63, 1.5)] + late('pitch', U), roll=[(0, 'A'), (.26, 3.), (.42, -2.2), (.58, 0), (e, 0)], yaw=[(0, 'A'), (.28, 2.5), (.44, -2.), (.58, 0), (e, 0)], side=[(0, 'A'), (.26, .20), (.42, -.18), (.58, 0), (e, 0)], ahead=[(0, 'A'), (.18, .25), (.44, -.80), (.64, -.90)] + late('ahead', U),
        mouth=[(0, 'A'), (.18, 0, 2.5, 7.6), (.44, 0, 1.75, 6.95), (.64, 0, 1.75, 6.8)] + late('mouth', U), look=[(0, 'A'), (.16, -14, 0, 0), (.44, 3, 0, 0), (.64, 6, 0, 0)] + late('look', U), neck=[(0, 'A'), (.20, N_['watch']), (.46, N_['still']), (.64, N_['still'])] + late('neck', U), jaw=[(0, 'A'), (.3, 5), (.64, 12)] + late('jaw', U), breath=[(0, 'A'), (.5, 2.8), (.64, 2.8)] + late('breath', U),
        elbow_l=[(0, 'A'), (.44, .75, 2.9, -.55), (.66, .75, 2.9, -.55), (e, 'B')], elbow_r=[(0, 'A'), (.44, .75, 2.9, -.55), (.66, .75, 2.9, -.55), (e, 'B')], fan_l=[(0, 'A'), (.44, 20, 1.5), (.66, 22, 1.55), (e, 12, 1.4)], fan_r=[(0, 'A'), (.44, 20, 1.5), (.66, 22, 1.55), (e, 12, 1.4)], plus=dict(tail=shakes(.30, .72, TREMBLE, 81)))
    return e, K


one('pounce_off', *pounce(), dict(crouches=[.22], sign=[0., .80], feetLeave=[POUNCE], wingsBeat=[1.04]), b='leap_air'); S.LEAPS['pounce_off'] = lambda: S.leap_rows(POUNCE, POUNCE + .75, POUNCE)


# ---------------------------------------------------------------------------------------------- the snap upwards: somebody flies past over her. The eyes find them first; she sinks, throws breast and hands off the ground, the neck still folded back; and from up there only the neck shoots, straight up, and the jaws clap shut. Then everything comes down again
one('snap_up', 2.2, dict(snaps=[1.0],
    muscle=dict(pitch=11., high=12., ahead=9.), firm=1,
    high=[(0, 'A'), (.26, 2.58), (.52, 3.20), (.84, 4.22), (.98, 4.36), (1.10, 4.24), (1.24, 3.78), (1.38, 3.10), (1.52, 2.46), (1.72, 2.68), (2.2, 'B')], pitch=[(0, 'A'), (.26, -3), (.84, 31), (1.00, 34), (1.14, 29), (1.52, -3), (1.75, 0), (2.2, 'B')], roll=[(0, 'A'), (.9, -3), (1.5, 2), (1.8, -1), (2.2, 'B')], yaw=[(0, 'A'), (.9, 3), (1.5, -1), (2.2, 'B')], side=[(0, 'A'), (.9, .1), (2.2, 'B')], ahead=[(0, 'A'), (.26, .40), (.84, -1.15), (1.00, -1.05), (1.16, -.8), (1.52, .75), (1.8, .55), (2.2, 'B')],
    neck=[(0, 'A'), (.30, N_['watch']), (.80, N_['drawn']), (.98, N_['up']), (1.12, N_['up']), (1.5, N_['watch']), (2.2, 'B')], bend=[(0, 'A'), (.5, [0.] * 12), (2.2, 'B')], mouth=[(0, 'A'), (.20, .2, 3.3, 7.2), (.56, .2, 5.4, 6.2), (.82, .2, 7.2, 5.2), (.97, .2, 10.7, 5.0), (1.06, .1, 10.6, 5.2), (1.22, 0, 8.4, 6.2), (1.50, 0, 3.6, 7.5), (1.70, .1, 2.7, 7.7), (2.2, 'B')], look=[(0, 'A'), (.18, 16, 8, 6), (.56, 34, 5, 3), (.82, 40, 3, 2), (.96, 66, 0, 0), (1.08, 58, 0, 8), (1.24, 26, -4, -8), (1.50, -16, 0, 0), (2.2, 'B')],
    jaw=[(0, 'A'), (.4, 8), (.74, 18), (.88, 48), (.955, 46), (1.0, 1), (1.14, 5), (1.3, 2), (1.55, 9), (2.2, 'B')], throat=[(0, 'A'), (.7, .7), (1.0, 0), (2.2, 'B')], lids=[(0, 0), (.93, 0), (1.0, .8), (1.15, 0), (1.46, 0), (1.54, .8), (1.7, 0), (2.2, 'B')], breath=[(0, 'A'), (.26, -.3), (.80, 2.6), (1.04, -.6), (1.56, -1.3), (1.9, 1.2), (2.2, 'B')],
    on_l=[(0, 1), (.36, 1), (.66, 0), (1.18, 0), (1.52, 1), (2.2, 1)], on_r=[(0, 1), (.39, 1), (.69, 0), (1.20, 0), (1.55, 1), (2.2, 1)], hand_l=[(.40, 1.53, 'B', 1.7)], hand_r=[(.43, 1.56, 'B', 1.7)], tuck=[(0, 'A'), (.36, 1.45), (.80, .50), (1.00, .42), (1.26, 1.1), (1.53, 1.5), (2.2, 'B')], lift=[(0, 0), (.36, 6), (.80, 20), (1.00, 27), (1.22, 20), (1.51, 1), (2.2, 'B')], sweep=[(0, 0), (.42, 0), (.84, 4), (1.02, -8), (1.26, 4), (1.52, 0), (2.2, 'B')],
    tail=[(0, 'A'), (.76, TAILS['prop']), (1.10, TAILS['prop']), (1.54, TAILS['high']), (1.85, TAILS['down']), (2.2, 'B')], sway=[(0, 'A'), (.9, -1.4), (1.5, 1.0), (2.2, 'B')], elbow_l=[(0, 'A'), (.44, .8, 1.8, -.5), (1.53, 1.2, 1.2, -.6), (2.0, 'B'), (2.2, 'B')], elbow_r=[(0, 'A'), (.44, .8, 1.8, -.5), (1.55, 1.2, 1.2, -.6), (2.0, 'B'), (2.2, 'B')], fan_l=[(0, 'A'), (1.54, -5, 1.06), (1.82, 7, 1.25), (2.2, 'B')], fan_r=[(0, 'A'), (1.56, -5, 1.06), (1.84, 7, 1.25), (2.2, 'B')], stamps=[(1.54, 0, 1.8)]),
    dict(looksUp=[.16], handsLeave=[.42], sign=[0., .80], blow=[.94, 1.04], jawsSnap=[1.0], leftHandStrikes=[1.53], rightHandStrikes=[1.56], breastFalls=[1.58], canLeave=[1.64]))


# ---------------------------------------------------------------------------------------------- the gust: they have crowded round her, or fly at her. She sits back onto her hips, breast out, and draws both wings up and far behind her; then she throws them ahead, once, like two sails, skin first; the wind she makes pushes her back into her own hips, and she comes down onto her hands
one('gust', 2.4, dict(
    muscle=dict(pitch=10., high=11., ahead=9.), firm=1, lies=dict(l=1.42, r=1.42), lands=.03, drags=.03, led=.3,
    high=[(0, 'A'), (.24, 2.64), (.66, 3.50), (.84, 3.60), (1.04, 3.44), (1.24, 3.42), (1.48, 3.02), (1.68, 2.78), (1.90, 3.02), (2.12, 3.02), (2.28, 'B'), (2.4, 'B')], pitch=[(0, 'A'), (.24, -2), (.68, 25), (.84, 27), (1.06, 18), (1.26, 20), (1.48, 9), (1.70, 3), (1.92, 4), (2.12, 1), (2.28, 'B'), (2.4, 'B')], roll=[(0, 'A'), (.8, 2), (1.7, -2), (2.4, 'B')], yaw=[(0, 'A'), (.8, -2), (1.7, 1), (2.4, 'B')], side=[(0, 'A'), (2.4, 'B')], ahead=[(0, 'A'), (.24, .30), (.66, -1.45), (.84, -1.55), (1.00, -1.15), (1.24, -1.50), (1.48, -.6), (1.70, .3), (1.92, .4), (2.12, .56), (2.28, 'B'), (2.4, 'B')],
    neck=[(0, 'A'), (.28, N_['watch']), (.76, N_['drawn']), (1.04, N_['stand']), (1.32, N_['stand']), (1.72, N_['watch']), (2.4, 'B')], bend=[(0, 'A'), (.6, [0.] * 12), (2.4, 'B')], mouth=[(0, 'A'), (.22, 0, 2.7, 7.4), (.68, 0, 5.8, 5.3), (.84, 0, 6.0, 5.1), (1.08, 0, 4.9, 7.0), (1.32, 0, 4.7, 6.9), (1.70, 0, 2.5, 7.7), (2.4, 'B')], look=[(0, 'A'), (.22, -18, 0, 0), (.68, -12, 0, 0), (.84, -12, 0, 0), (1.08, -16, 0, 0), (1.36, -14, 4, 4), (1.70, -18, -2, -2), (2.4, 'B')],
    jaw=[(0, 'A'), (.5, 10), (.82, 18), (.98, 40), (1.30, 34), (1.56, 8), (2.4, 'B')], throat=[(0, 'A'), (.7, .7), (1.2, .3), (1.5, 0), (2.4, 'B')], lids=[(0, 0), (.96, 0), (1.04, .6), (1.3, .2), (1.5, 0), (2.4, 'B')], breath=[(0, 'A'), (.24, -.3), (.80, 3.2), (1.24, -.8), (1.70, -1.2), (2.05, 1.2), (2.4, 'B')],
    on_l=[(0, 1), (.28, 1), (.48, 0), (1.30, 0), (1.58, 1), (2.4, 1)], on_r=[(0, 1), (.30, 1), (.50, 0), (1.32, 0), (1.60, 1), (2.4, 1)], hand_l=[(.30, 1.46, 6.6, 4.4, 1.8), (1.72, 2.12, 'B', .7)], hand_r=[(.32, 1.48, -6.5, 4.2, 1.8), (1.78, 2.18, 'B', .7)], elbow_l=[(0, 'A'), (1.45, .8, 1.4, -.6), (2.1, 'B'), (2.4, 'B')], elbow_r=[(0, 'A'), (1.45, .8, 1.4, -.6), (2.1, 'B'), (2.4, 'B')], early=[(0, 0), (.30, .10), (.9, .10), (1.16, .20), (1.7, .20), (2.1, 0), (2.4, 0)],
    tuck=[(0, 'A'), (.26, 1.3), (.44, .35), (.60, -.02), (1.40, .02), (1.75, 1.5), (2.4, 'B')], lift=[(0, 0), (.28, 10), (.52, 36), (.74, 48), (.84, 40), (.96, 2), (1.08, -26), (1.18, -31), (1.32, -18), (1.48, -10), (1.72, 0), (2.4, 'B')], sweep=[(0, 0), (.30, 2), (.56, -20), (.78, -28), (.92, 4), (1.06, 38), (1.18, 42), (1.36, 28), (1.54, 10), (1.70, 0), (2.4, 'B')], fore_on=[(0, 0), (.4, 0), (.78, -10), (.94, 8), (1.08, 16), (1.22, 14), (1.46, 0), (2.4, 'B')], twist=[(0, 0), (.5, 0), (.80, -.20), (.96, -.42), (1.22, -.42), (1.46, 0), (2.4, 'B')], splay=[(0, 0), (.6, 2), (.94, 7), (1.28, 7), (1.5, 0), (2.4, 'B')],
    fold_l=[(0, 0), (1.46, 0), (1.58, .10), (1.74, .34), (1.90, .56), (2.06, .75), (2.20, .89), (2.34, 1), (2.4, 1)], fold_r=[(0, 0), (1.49, 0), (1.61, .10), (1.77, .34), (1.93, .56), (2.09, .75), (2.23, .89), (2.36, 1), (2.4, 1)], tail=[(0, 'A'), (.66, TAILS['prop']), (1.34, TAILS['prop']), (1.70, TAILS['high']), (2.0, TAILS['down']), (2.4, 'B')], sway=[(0, 'A'), (.8, 1.), (1.7, -.8), (2.4, 'B')], fan_l=[(0, 'A'), (1.70, -4, 1.08), (2.0, 7, 1.25), (2.4, 'B')], fan_r=[(0, 'A'), (1.74, -4, 1.08), (2.04, 6, 1.22), (2.4, 'B')], stamps=[(1.44, 0, .8), (2.16, 1, .6), (2.24, -1, .6)]),
    dict(handsLeave=[.31], wingsOpen=[.56], sign=[0., .94], wingsBeat=[1.04], blow=[1.04, 1.38], wingsStrike=[1.40], screams=[[.90, 1.52]], leftHandStrikes=[2.12], rightHandStrikes=[2.18], canLeave=[2.10]))

FADES = dict(chokes=.12)                                                                                  # seconds a blow fades in over what was before; .25 where nothing is said


# ---------------------------------------------------------------------------------------------- looking at them
EYE = 1.7 / .75                                                                             # a player's eyes, in her model's metres: in the game she is three quarters of it
PLAYERS = [(2.6, -2.6), (5.2, -.6), (0., 13.), (9., 6.), (-6., -2.)]                       # where the plain figures stand (her left, ahead; metres of her model): at her thigh, under her wing, before her
ROUND = dict(bite=[(6.4, 7.0), (2.6, -2.6), (0., 13.), (-6., -2.)], claw=[(5.3, 5.1), (2.6, -2.6), (0., 13.), (-6., -2.)], tail_lash=[(2.6, -2.6), (6.5, -6.5), (-3.5, -10.), (9., 6.), (-6., -4.)])                 # and for blows that go another way
HERE = dict(high=((15., 11., 21.), (1.5, 1.2, 1.), 52.), flank=((22., 3.2, 5.), (0, 2.2, 0), 60.), beside=((13., 1.9, 8.), (0, 2.6, .5), 74.), front=((4., 2.2, 27.), (1., 2.6, 0), 56.), top=((.1, 40., .5), (0, 0, .4), 56.), back=((17., 8., -21.), (0, 1.6, -1.), 54.), rear=((5., 4., -27.), (0, 2., 0), 56.), behind=((9.5, EYE, -19.), (.6, 1.9, -3.), 66.), hip=((11., 3.6, -13.), (1.2, 1.9, -1.6), 40.), eyes=((17., EYE, 10.), (0, 3.0, -.5), 74.), thigh=((13., EYE, -10.), (.6, 2.2, -1.), 66.), around=((20., EYE, 14.), (0, 3., -.5), 72.), tall=((17., EYE, 19.), (.4, 5.4, .6), 70.), under=((13.5, EYE, 17.), (.4, 4.3, 1.2), 68.), before=((10., EYE, 20.), (1.6, 2.9, 1.), 60.), other=((-17., 5., 17.), (0, 2.2, 1.), 56.))


def film(W, name, view, out, size='640 360'):
    """A clip as it runs, 30 pictures a second, players as large beside her as in the game; and every one of its pictures on sheets, <out>-1.jpg and so on."""
    from PIL import Image
    z = np.load(f'{W}/{name}.npz'); n = int(round(float(z['next']) * 30)); T = strip(W, name, view, None, 6, [i / 30 for i in range(n + 1)], size, big=1 / .75); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', '30', '-i', f'{T}/film-%05d.ppm', '-frames:v', str(n + 1), '-c:v', 'libx264', '-preset', 'fast', '-crf', '20', '-pix_fmt', 'yuv420p', out], check=True); w, h = 400, 225
    for k in range(0, n + 1, 36):
        im = Image.new('RGB', (6 * (w + 3), 6 * (h + 3)), 'white')
        from PIL import ImageDraw
        for j in range(k, min(k + 36, n + 1)): p = Image.open(f'{T}/film-{j:05d}.ppm').resize((w, h), Image.LANCZOS); ImageDraw.Draw(p).text((6, 4), f'{j / 30:.2f}', fill=(20, 20, 20), font_size=17); im.paste(p, ((j - k) % 6 * (w + 3), (j - k) // 6 * (h + 3)))
        im.crop((0, 0, 6 * (w + 3), -(-min(36, n + 1 - k) // 6) * (h + 3))).save(f'{out[:-4]}-{k // 36 + 1}.jpg', quality=86)
    print('film', out, n + 1, 'pictures')


def strip(W, name, view, out, columns, seconds, size='600 400', players=None, big=1.):
    """These moments of a clip, drawn here with ART's clay painter: a few seconds on four cores. big: how much larger the players are."""
    from crash import rests, look; crowd = players or ROUND.get(re.sub('_(left|right).*', '', name), PLAYERS)
    e, l, a = HERE[view]; z = dict(np.load(f'{W}/{name}.npz')); D_, P_, fig = [], [], []; f0 = np.zeros((0, 3), int); pts, tri = S.figures(np.zeros((0, 3)), f0, crowd); pts = (lambda c: (pts - c) * big + c)(np.repeat(A([(x, 0, z_) for x, z_ in crowd]), len(pts) // len(crowd), 0)); st, sf = S.stones(); F = np.concatenate([sf, tri + len(st)]); pts = np.concatenate([st, pts])
    for t in seconds:
        i = int(round(t * FPS)); D, p = rests(z, i); on = S.roams(name, [t])[0]; Rh = S.to_left(on[2]); way, nose = S.carried(name, [t]); Rm = S.nose_up(nose[0]); D, p = Rm @ D, (p - S.PIVOT) @ Rm.T + S.PIVOT + A((0, *way[0])); D_.append(Rh @ D); P_.append(p @ Rh.T + (on[0], 0, on[1])); fig.append(pts)
    if name in S.clips.FLAME:                                                               # the way of her fire, a plain cone from her mouth to the ground
        import mouth as M_; b0, b1 = S.clips.FLAME[name]; u = np.linspace(0, 2 * np.pi, 9)[:8]; F = np.concatenate([F, len(pts) + A([(0, 1 + i, 1 + (i + 1) % 8) for i in range(8)])])
        for k, t in enumerate(seconds):
            v = M_.shown(W, name, [t])[0]; m = A((-v[1], v[2], v[3])); d = A((-np.sin(rad(v[4])) * np.cos(rad(v[5])), np.sin(rad(v[5])), np.cos(rad(v[4])) * np.cos(rad(v[5])))); long = min(12., (m[1] + .1) / max(-d[1], .05)) * (b0 <= t <= (b1 or 9e9)); e1 = np.cross(d, (1., 0, 0)); e1 /= np.linalg.norm(e1); e2 = np.cross(d, e1); on = S.roams(name, [t])[0]; fig[k] = np.concatenate([fig[k], np.r_[[m], m + d * long + .13 * long * (np.outer(np.cos(u), e1) + np.outer(np.sin(u), e2))] @ S.to_left(on[2]).T + (on[0], 0, on[1])])
    T = f'{W}/draw-{name}-{view}'; os.makedirs(T, exist_ok=True); scene = f'{T}/scene.npz'; look(A(D_), A(P_), scene, np.c_[np.tile(A(e, float), (len(D_), 1)), np.tile(A(l, float), (len(D_), 1)), np.full(len(D_), a)]); np.savez(scene, **np.load(scene), **{'mine.P': A(fig).astype('f4'), 'mine.F': F})
    here = os.path.dirname(os.path.abspath(__file__)); env = dict(os.environ, HERE='1', LOD='1', JOBS='4'); subprocess.run([sys.executable, '-B', f'{here}/paint.py', scene, T], env=env, check=True, stdout=subprocess.DEVNULL); subprocess.run([os.environ.get('DRAW', 'out/dragon/paint/here/draw'), T, 'film', *size.split(), '2', '0', str(len(D_)), '1'], env=env, check=True, stdout=subprocess.DEVNULL)
    if out is None: return T
    from PIL import Image, ImageDraw
    w, h = map(int, size.split()); rows = -(-len(D_) // columns); im = Image.new('RGB', (columns * (w + 4), rows * (h + 4)), 'white')
    for k, t in enumerate(seconds): p = Image.open(f'{T}/film-{k:05d}.ppm'); ImageDraw.Draw(p).text((8, 6), f'{t:.2f} s', fill=(20, 20, 20), font_size=22); im.paste(p, (k % columns * (w + 4), k // columns * (h + 4)))
    im.save(out, quality=88); print('drawn', out, im.size)


def low(W, name, top=1.33, step=2):
    """Where something of her is less than `top` metres (her model's; 1.33 are 1 m in the game) over the ground: for each moment, counted from where she stood at the beginning, in directions of 15 degrees off her nose to her left: from how near to how far."""
    z = np.load(f'{S.LOW}/lod1.npz'); q = dict(np.load(f'{W}/{name}.npz')); n = int(round(float(q['next']) * FPS)); I = np.arange(0, n + 1, step); M = whole(q, I); on = S.roams(name, I / FPS); out = {}
    for t in range(len(I)):
        rows = {}
        for k in sorted({k.split('.')[0] for k in z.files if '.' in k}):
            P, J, w = z[k + '.P'], z[k + '.J'].astype(int), z[k + '.W'].astype(float); w = w / np.maximum(w.sum(1, keepdims=True), 1e-9); X = np.einsum('vk,vkab,vb->va', w, M[t][J][:, :, :3], np.c_[P, np.ones(len(P))]); m = X[:, 1] < top; X = X[m]; own = J[np.arange(len(J)), w.argmax(1)][m]
            g = turned_(X[:, [0, 2]], on[t, 2]) + on[t, :2]; a = deg(np.arctan2(g[:, 0], g[:, 1])); d = np.hypot(*g.T); part = A([S.r.names[i].split('_')[0] for i in own])
            for b in np.unique(np.round(a / 15)): m = np.round(a / 15) == b; rows.setdefault(int(b) * 15, []).append(np.c_[d[m], own[m]])
        out[float(I[t] / FPS)] = {k: np.concatenate(v) for k, v in rows.items()}
    return out


def edge(W, name, side='L', every=.04, a=0., b=9.):
    """How the wing goes: elbow, wrist, the ends of fingers 1 and 4: degrees off her first nose, metres from where she stood, metres up; and head and tail end."""
    from crash import rests
    q = dict(np.load(f'{W}/{name}.npz')); r = S.r; ends = [('elbow', f'wing_forearm_{side}', 0), ('wrist', f'wing_hand_{side}', 0), ('f1 mid', f'wing_finger1_3_{side}', 0), ('f1 end', f'wing_finger1_4_{side}', 1), ('f4 end', f'wing_finger4_4_{side}', 1), ('head', 'head', 1), ('tail', 'tail_016', 1)]; print('second ' + ' '.join(f'{n:^18}' for n, _, _ in ends))
    for t in np.arange(a, min(b, float(q['next'])) + .001, every):
        D, p = rests(q, int(round(t * FPS))); on = S.roams(name, [t])[0]; out = []
        for n, j, e in ends: i = r.i(j); x = p[i] + e * D[i] @ (r.tip[i] - r.head[i]) * Z; g = turned_(x[[0, 2]], on[2]) + on[:2]; out.append(f'{deg(np.arctan2(*g)):5.0f} {np.hypot(*g):5.1f} {x[1]:5.1f} ')
        print(f'{t:5.2f}  ' + ' '.join(out))


def checks(W, name):
    """Do arms go through neck, head, trunk or legs, does a foot that stands slide, how fast does she turn: what one can count before one looks."""
    from crash import rests
    q = dict(np.load(f'{W}/{name}.npz')); r = S.r; n = int(round(float(q['next']) * FPS)); L = {k: r.i(k) for k in r.names}; out = {}; P = []; on = S.roams(name, np.arange(n + 1) / FPS)
    for i in range(n + 1): D, p = rests(q, i); P.append(np.c_[p, p + np.einsum('jab,jb->ja', D, (A(r.tip) - A(r.head)) * Z)])
    P = A(P); a_, b_ = P[..., :3], P[..., 3:]; seg = lambda k: (a_[:, L[k]], b_[:, L[k]]); fat = {**{f'neck_{i + 1:03d}': .9 - .035 * i for i in range(12)}, 'head': .62, 'pelvis': 1.0, 'thigh_L': .55, 'thigh_R': .55, 'lower_leg_L': .3, 'lower_leg_R': .3, 'tail_003': .5, 'tail_006': .35, 'tail_010': .2}

    def apart(A0, A1, B0, B1, k=9):
        u = np.linspace(0, 1, k); X = A0[:, None] + (A1 - A0)[:, None] * u[None, :, None]; Y = B0[:, None] + (B1 - B0)[:, None] * u[None, :, None]; return np.linalg.norm(X[:, :, None] - Y[:, None], axis=-1).min((1, 2))
    for s in 'LR':
        for w, rad_ in ((f'wing_arm_{s}', .40), (f'wing_forearm_{s}', .33), (f'wing_finger1_1_{s}', .15)):
            for k, f in fat.items():
                if k not in L or w.startswith('wing_arm') and k < 'neck_004' and k[:4] == 'neck' or k == 'neck_001': continue
                d = apart(*seg(w), *seg(k)) - rad_ - f; m = int(d.argmin())
                if d[m] < .05: out[w, k] = (round(float(d[m]), 2), round(m / FPS, 2))
    print('arms too near (metres, second):', '; '.join(f'{a} {b} {v[0]} at {v[1]}' for (a, b), v in sorted(out.items(), key=lambda x: x[1])[:8]) or 'none')
    nose = np.unwrap([np.arctan2(*(rests(q, i)[0][L['pelvis'], [0, 2], 2] + rests(q, i)[0][L[S.SPINE[2]], [0, 2], 2])) for i in range(n + 1)]) + rad(on[:, 2]); turns_ = np.abs(deg(nose[6:] - nose[:-6])) * FPS / 6; print(f'  her trunk turns {turns_.max():.0f} degrees a second at most, at {turns_.argmax() / FPS + .05:.2f}; from {deg(nose).min():.0f} to {deg(nose).max():.0f}')
    g = lambda x: np.stack([(turned_(x[i, [0, 2]], on[i, 2]) + on[i, :2]) for i in range(len(x))])
    for k, j, h in (('left hand', 'wing_hand_L', .42), ('right hand', 'wing_hand_R', .42), ('left foot', 'toe2_1_L', .24), ('right foot', 'toe2_1_R', .24)):
        x = a_[:, L[j]]; stand = x[:, 1] < h; w = g(x); e = np.flatnonzero(np.diff(np.r_[0, stand.astype(int), 0])); print(f'  {k}: ' + '; '.join(f'stands {a / FPS:.2f}-{(b - 1) / FPS:.2f} slides {np.linalg.norm(w[a:b] - w[(a + b) // 2], axis=1).max() * 100:.0f} cm' for a, b in zip(e[::2], e[1::2]) if b - a > 5), '| highest', round(float(x[:, 1].max()), 2))


def write(W, models):
    """Their file, and their rows in the table; everything else in it stays as it is, but for the moments of standing.py, which are told anew."""
    import clips
    cut = {m: (a, b) for k, v in S.CUT.items() if k not in BEFORE for m, _, _, a, b in v}; mine = [n for n in (*S.STATES, *LINKS, *cut) if n not in BEFORE and n not in S.CUT and os.path.exists(f'{W}/{n}.npz')]; f = 'models/dragon-fight-clips.glb'; clips.SETS['blows'] = tuple(mine); clips.PLAIN = (*clips.PLAIN, *(n for n in mine if re.search("_(left|right)(_|$)", n))); clips.BLEND = {**{n: FADES.get(n.removesuffix('_left').removesuffix('_right'), .25) for n in mine}, **clips.BLEND}; S.LINKS_OF.update({n: LINKS[n][:2] if n in LINKS else cut[n] for n in mine if n in LINKS or n in cut})
    t = clips.write(W, f'{models}/dragon-fight-', 'blows'); path = f'{models}/dragon-flight.json'; T = json.load(open(path)); gone = {*T['files'].get(f, []), *mine}
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in gone}, **t[k]}.items()))
    import mouth
    for n, e in T['links'].items():                                                         # her fire may go down and back under her: there its bearing jumps from -180 to 180, and nothing lies between the two. So it runs on without a jump, and `meets` says where the fire meets the ground
        if n in mine and n in S.clips.FLAME and 'jet' in e: J = A(e['jet']); J[:, 4] = np.round(np.unwrap(J[:, 4], period=360), 2); e['jet'] = J.tolist(); e['meets'] = [[x[0], *np.round((x[7] * np.sin(rad(x[8])), x[7] * np.cos(rad(x[8]))), 2).tolist()] for x in mouth.shown(W, n, J[:, 0])]; T['meetsColumns'] = ['second', 'right', 'ahead']
    for n in T['moments']:
        if n in MOMENTS and n not in gone and 'canLeave' in MOMENTS[n]: T['moments'][n]['canLeave'] = MOMENTS[n]['canLeave']
    T['files'][f] = sorted(mine); clips.tell(T, path); print(len(mine), 'blows:', ', '.join(sorted(mine)))


def whole(q, I):
    """What each joint does to the net at rest, metres (pictures, joints, 4, 4)."""
    from crash import rests
    M = []
    for i in I: D, p = rests(q, i); m = np.zeros((len(D), 4, 4)); m[:, :3, :3] = D; m[:, :3, 3] = p - np.einsum('jab,jb->ja', D, A(S.r.head) * Z); m[:, 3, 3] = 1; M.append(m)
    return A(M)


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if a[:1] == ['strip']: strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: film(W, *a[1:])
    elif a[:1] == ['edge']: edge(W, a[1], *(a[2:3] or ['L']), *map(float, a[3:]))
    elif a[:1] == ['check']: [checks(W, n) for n in a[1:]]
    elif a[:1] == ['write']: write(W, a[1])
    elif a[:1] == ['low']:
        L = low(W, a[1]); print('degrees off her nose (left is +): from how near to how far (game metres), by second')
        for t, rows in L.items(): print(f'{t:5.2f}', ' '.join(f'{k:4d}:{v[:, 0].min() * .75:4.1f}-{v[:, 0].max() * .75:4.1f}' for k, v in sorted(rows.items()) if v[:, 0].max() > 4 / .75)[:400]) if t >= float((a[2:] or [0])[0]) and t <= float((a[3:] or [9])[0]) else None
    else: S.make(W, a or ['swipe_left', 'swipe_right'])
