# SPDX-License-Identifier: MIT
"""The air part of the second fight: storm.py <folder of the clips> [name ...] makes them (it wants stand.npz, hover.npz there), by the means of standing.py and flight.py. The dive bomb: she falls out of the sky, strikes, is stuck in her own crater and heaves herself out. The storm: she stands in the air and beats the wind at everybody below.
storm.py <folder> strip <clip> <view> <out.jpg> <columns> <second,second,...> [size]: these pictures side by side, players round her as large as in the game, the crater there from the blow on. storm.py <folder> film <clip+clip+...> <view> <out.mp4>: one after the other as the mod plays them, and every picture on sheets. storm.py <folder> check <clip>: what goes through the ground, what slides. storm.py <folder> write <models>: all eight, as models/dragon-storm-clips.glb and in the one table models/dragon-flight.json; then size.py, game.py make, game.py install. Whoever writes the table anew with clips.py runs this again after it."""
import json, os, subprocess, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, flight, standing as S
from standing import A, HZ, FPS, Z, PIVOT, TAILS, STANDS, LINKS, STATES, MOMENTS, FLYING, sm, rad, deg, cyc, wander, breaths
N_ = S.N_; G_ = .75                                                                         # a metre of her model in the game

# ---------------------------------------------------------------------------------------------- the crater. `root` stands on its floor, ROOT metres under the ground around it, as in the first one the mod dug: a ball cut by the ground, 9 m wide and 2.9 m deep in the game, its middle .9 m ahead of `root`
HALF, DEEP, MID = 4.5 / G_, 2.9 / G_, .9 / G_
BALL_ = (HALF ** 2 + DEEP ** 2) / (2 * DEEP)
dug = lambda r: np.maximum(np.sqrt(np.maximum(BALL_ ** 2 - np.minimum(r, HALF) ** 2, 0)) - (BALL_ - DEEP), 0)      # how deep it is, so far from its middle
ROOT = float(dug(MID))
# its shape as the mod digs it since 12-25 (HuntGround.Dive.cs): the hole is 12 m wide and its middle 1.5 m further back; round it a bowl 18 m wide, whose edge ahead of her is the hole's. That one is deepest, 3 m, where she strikes, and rises from there to its edge like a parabola (HuntGround.BowlFloor)
def _hole(x, z): h = 6 / G_; b = (h * h + DEEP * DEEP) / (2 * DEEP); return np.maximum(np.sqrt(np.maximum(b * b - np.minimum(np.hypot(x, z - MID + 1.5 / G_), h) ** 2, 0)) - (b - DEEP), 0)
def _bowl(x, z): d = np.hypot(x, z - MID) + 1e-9; u = 4.5 / G_ * (z - MID) / d; e = np.sqrt(u * u + (81 - 20.25) / G_ ** 2) - u; return np.maximum(3 / G_ * (1 - (d / e) ** 2), 0)
holed = lambda x, z: np.maximum(_hole(x, z), _bowl(x, z))                                   # how deep it is there, from where `root` stands
bowl = lambda x, z: ROOT - holed(x, z)                                         # the ground, counted from where `root` stands in it
bowl.wings = bowl
bowl.fingers = lambda x, z: 0 * x + ROOT + .35                                               # so much the skin hangs down between two of them
def slope(x, z): return bowl(x, z)
slope.wings, slope.fingers, slope.tilts = bowl.wings, bowl.fingers, lambda t: sm((t - .8) / .3)                  # climbing out her feet lie along the wall
S.GROUNDS.update(bomb_land=bowl, bomb_stuck=bowl, bomb_out=slope)
TAILS['pit'] = [24, 38, 44, 38, 22, 4, -8, -12, -10, -6, -2, 0, 0, 0, 0, 0]                 # up over the crater's edge behind her
TAILS['drop'] = [18, 32, 38, 28, 6, -14, -22, -20, -12, -5, -1, 0, 0, 0, 0, 0]               # and fallen on the ground there
NECKS = N_; NECKS['edge'] = [34, 48, 52, 44, 28, 10, -4, -12, -14, -12, -8, -5]              # out of the crater and low over its edge
NECKS['reach'] = [22, 32, 36, 32, 22, 10, 0, -6, -8, -7, -5, -3]


off_floor_ = S.off_floor
def off_floor(r, M, height, up, side, *a, soft=3.2, **k):
    """The fingers are heavy as well: where a hand lifts off or strikes, the fan behind it follows over a few pictures instead of springing into its new shape. Before the skin is laid over them."""
    off_floor_(r, M, height, up, side, *a, **k)
    if not S.HEAVY: return M
    x = 'L' if side > 0 else 'R'; n = int(4 * soft); g = np.exp(-.5 * (np.arange(-n, n + 1) / soft) ** 2); g /= g.sum(); hand = r.i('wing_hand_' + x)
    for f in (1, 2, 3, 4):
        I = [r.i(f'wing_finger{f}_{j}_{x}') for j in (1, 2, 3, 4)]; was = [M[:, i].copy() for i in I]; up_ = M[:, hand]
        for m, i in enumerate(I):
            L = np.einsum('tba,tbc->tac', (M[:, hand] if not m else was[m - 1])[:, :3, :3], was[m][:, :3, :3]); L = np.stack([np.convolve(np.pad(v, n, 'edge'), g, 'valid') for v in L.reshape(len(L), 9).T], 1).reshape(-1, 3, 3); U, _, V = np.linalg.svd(L); L = U @ V; h = r.head[i]; at = np.einsum('tab,b->ta', up_[:, :3, :3], h) + up_[:, :3, 3]; new = np.tile(np.eye(4), (len(M), 1, 1)); new[:, :3, :3] = np.einsum('tab,tbc->tac', up_[:, :3, :3], L); new[:, :3, 3] = at - np.einsum('tab,b->ta', new[:, :3, :3], h); M[:, i] = new; up_ = new
    return off_floor_(r, M, height, up, side, *a, soft=2.4, **k)


S.off_floor, S.HEAVY = off_floor, False
perform_ = S.perform
def perform(name):
    S.HEAVY = name in S.GROUNDS; out = perform_(name); S.HEAVY = False; return out


S.perform = perform


def bomb(u, P=2.6):
    """The fall: wings shut along her body, the whole of her one line, jaws open, a tremble in everything the air gets hold of. As `plunge`, but she screams, and the hind legs are drawn up with open claws."""
    return dict(FLYING, tuck=clips.TUCK, close=clips.CLOSE, buffet=1.15, g=.5, speed=60., jaw=27 + 3 * wander(u, P, 61, (5, 9, 13)), throat=.35, hold='dive', legs='tuck')


STATES['bomb'] = bomb, 2.6; S.PRE['bomb'] = 2

# ---- how the mod brings her down: metres up and ahead of where `root` will stand, and her nose. FALLS and SLOWED: metres a second (her model's) before the wings open and when she strikes
BLOW, FALLS, SLOWED, STEEP = .5, 62., 44., 80.
ABOVE = 3.0                                                                                 # so high is `root` over its last place when she strikes
STOPS = 2 * ABOVE / SLOWED                                                                  # the ground stops her within so many seconds


def falls(T):
    u = np.arange(-9, 6, 1 / HZ); v = FALLS + (SLOWED - FALLS) * sm((u - .16) / (BLOW - .16)); d = np.r_[0, np.cumsum((v[1:] + v[:-1]) / 2)] / HZ; d = d - np.interp(BLOW, u, d); s = np.clip((u - BLOW) / STOPS, 0, 1); up = np.where(u < BLOW, ABOVE - d * np.sin(rad(STEEP)), ABOVE * (1 - s) ** 2); go = np.where(u < BLOW, d * np.cos(rad(STEEP)) - .55, -.55 * (1 - sm((u - BLOW) / .30)))
    return np.stack([np.interp(T, u, up), np.interp(T, u, go)], 1), -STEEP * (1 - S.soft5((T - .10) / .44))


NOSE = [(0, -80), (.12, -80), (.28, -60), (.42, -40), (.50, -31), (.58, -14), (.66, 1), (.78, -9), (.94, -14), (1.3, -8)]      # how her trunk lies in the world meanwhile


HELD = 1.45 / 2.05                                                                      # so much of the way her hands slid back over the edge: there the ground is deep now, and an arm would have to reach down into it
slid = lambda z: 6.4 - (6.4 - z) * HELD
def stuck(u, P=3.0):
    """In her own crater: the breast on its floor, the wrists on its edge, hind legs against the wall behind her. The right hand strikes into the ground ahead, she heaves herself up on it with a scream, the edge breaks away under it and she falls back on her breast; then the left one. Her neck lies low over the edge, and she snaps at whoever stands there."""
    k = lambda *K, soft=.03: cyc(u, P, *K, soft=soft); o = 0 * u; b = breaths(u, P, 3); N = lambda *K: k(*((t, *NECKS[n]) for t, n in K), soft=.05); T_ = lambda *K: k(*((t, *TAILS[n]) for t, n in K), soft=.05); fight = wander(u, P, 31, (11, 13, 17)) * k((.1, .3), (.45, 1), (1.0, 1), (1.2, .3), (1.6, .4), (1.95, 1), (2.5, 1), (2.7, .3)); arc = lambda s, e, top: (lambda g: top * np.where(g < .5, sm(g / .5), 1 - np.clip((g - .5) / .5, 0, 1) ** 2.1))(np.clip(((u - s) % P) / (e - s), 0, 1))
    kick = lambda s, e, top: top * np.sin(np.pi * sm(np.clip(((u - s) % P) / (e - s), 0, 1)))
    return dict(high=k((.10, 2.66), (.30, 2.62), (.62, 3.74), (.74, 3.46), (.88, 3.92), (.97, 3.72), (1.05, 3.80), (1.22, 2.58), (1.42, 2.84), (1.62, 2.66), (1.84, 2.62), (2.16, 3.66), (2.28, 3.38), (2.44, 3.88), (2.54, 3.74), (2.76, 2.58), (2.92, 2.80)) + .015 * fight, pitch=k((.28, -11), (.62, 10), (.74, 4), (.90, 13), (1.02, 10), (1.24, -14), (1.5, -6), (1.82, -11), (2.16, 9), (2.28, 3), (2.45, 12), (2.56, 10), (2.78, -14), (2.96, -7)) + .5 * fight, roll=k((.2, 3), (.68, -11), (.98, -13), (1.24, 7), (1.5, -1), (1.74, -4), (2.22, 11), (2.52, 13), (2.78, -7), (2.96, 0)) + .7 * fight, yaw=k((.25, 3), (.80, -8), (1.05, -7), (1.35, 2), (1.80, -4), (2.34, 9), (2.56, 8), (2.86, 0)), side=k((.3, .1), (.85, -.35), (1.25, 0), (1.85, -.1), (2.4, .38), (2.8, 0)), ahead=k((.28, .30), (.80, .85), (1.0, .95), (1.24, .45), (1.6, .35), (1.84, .30), (2.32, .85), (2.54, .92), (2.78, .42)),
                neck=N((.15, 'edge'), (.75, 'reach'), (1.05, 'reach'), (1.3, 'edge'), (1.75, 'edge'), (2.3, 'reach'), (2.56, 'reach'), (2.85, 'edge')), mouth=k((.16, .7, ROOT + .95, 8.3), (.42, .1, ROOT + 1.1, 8.6), (.78, -.9, ROOT + 1.75, 9.3), (1.00, -1.1, ROOT + 1.65, 9.4), (1.25, -.4, ROOT + .62, 8.9), (1.38, -.3, ROOT + .85, 8.7), (1.55, -1.5, ROOT + 1.2, 8.2), (1.70, -2.3, ROOT + .95, 8.6), (1.90, -.8, ROOT + 1.1, 8.5), (2.28, 1.0, ROOT + 1.7, 9.3), (2.52, 1.2, ROOT + 1.65, 9.4), (2.78, .4, ROOT + .62, 8.9), (2.90, .5, ROOT + .85, 8.6), soft=.025) + np.stack([.05 * fight, .03 * fight, o], 1),
                look=k((.16, -14, 16, 6), (.42, -6, 4, 0), (.78, 12, -10, -12), (1.00, 14, -14, -16), (1.25, -9, -4, -4), (1.40, -8, -10, 0), (1.55, -12, -38, -12), (1.72, -10, -46, -8), (1.92, -8, -8, 4), (2.28, 11, 12, 12), (2.52, 14, 15, 16), (2.78, -9, 4, 4), (2.92, -10, 20, 6), soft=.025) + np.stack([.8 * fight, 1.4 * fight, 2 * fight], 1), jaw=k((.05, 12), (.34, 9), (.66, 36), (.98, 38), (1.17, 8), (1.27, 3), (1.50, 34), (1.68, 36), (1.76, 4), (1.95, 10), (2.18, 36), (2.52, 38), (2.71, 7), (2.80, 3), (2.92, 16), soft=.015), throat=k((.3, 0), (.7, .6), (1.0, .5), (1.2, 0), (2.0, 0), (2.25, .6), (2.52, .5), (2.72, 0)), lids=k((1.14, 0), (1.24, .9), (1.40, 0), (2.68, 0), (2.78, .9), (2.94, 0), soft=.012), breath=1.4 * b,
                hand_l=np.c_[k((.3, 5.35), (1.3, 5.1), (1.65, 5.45), (1.95, 5.5), (2.6, 5.2), soft=.03), slid(k((1.26, 4.35), (1.62, 6.35), (2.16, 6.40), (2.29, 5.75), (2.41, 5.70), (2.53, 5.10), (2.58, 5.05), (2.78, 4.40), soft=.02)), arc(1.24, 1.66, 1.5)], hand_r=np.c_[-k((.12, 5.45), (.42, 5.5), (1.1, 5.15), (1.8, 5.35), (2.8, 5.1), soft=.03), slid(k((-.26, 4.35), (.12, 6.35), (.62, 6.40), (.75, 5.75), (.86, 5.70), (.97, 5.10), (1.05, 5.05), (1.24, 4.40), (2.74, 4.35), soft=.02)), arc(2.74, 3.14, 1.5)], elbow_l=(.7, 1.7, -.5), elbow_r=(.7, 1.7, -.5),
                fan_l=np.stack([4 + 2 * fight + k((.30, 2), (.62, -13), (.96, -17), (1.24, -10), (1.45, 12), (1.66, -5), (1.9, -2), (2.3, -14), (2.56, -18), (2.78, -10), (2.95, 2)), 1.22 + o], 1), fan_r=np.stack([4 - 2 * fight + k((.14, -5), (.35, 0), (.7, -12), (.98, -16), (1.24, -10), (1.42, 2), (1.8, 0), (2.2, -13), (2.52, -17), (2.77, -9), (2.95, 12)), 1.22 + o], 1),
                foot_l=np.c_[1.75 + o, k((.3, -2.3), (.52, -2.6), (1.2, -2.0), (1.9, -2.2)), kick(.42, .66, .55) + kick(2.05, 2.28, .5)], foot_r=np.c_[-1.75 + o, k((.5, -2.5), (1.4, -2.1), (1.95, -2.7), (2.7, -2.2)), kick(.60, .84, .5) + kick(1.88, 2.12, .55)], heel_l=8., heel_r=8., tail=T_((.1, 'pit'), (.7, 'pit'), (1.3, 'pit'), (2.3, 'pit')), sway=k((.2, 2.6), (.85, -3.6), (1.45, 1.6), (1.95, 3.6), (2.55, -3.2), (2.9, .8)), wind=.8, stamps=[(.12, -1, .8), (1.23, 0, .9), (1.64, 1, .8), (2.77, 0, .9)])


STATES['bomb_stuck'] = stuck, 3.0; S.PRE['bomb_stuck'] = 2
MOMENTS['bomb_stuck'] = dict(rightHandStrikes=[.12], leftHandStrikes=[1.64], heaves=[[.40, 1.02], [1.92, 2.56]], screams=[[.60, 1.05], [2.12, 2.58]], breastFalls=[1.23, 2.77], edgeBreaks=[.75, .97, 1.18, 2.29, 2.53, 2.74], jawsSnap=[1.74])

LINKS['bomb_land'] = ('bomb', 'bomb_stuck', 1.9, dict(
    carried=falls, muscle=dict(high=34., pitch=38., roll=16., ahead=16.), follow=0., firm=1,
    air=[(0, 1), (.42, 1), (.60, 0), (1.9, 0)], high=[(0, 4.4), (.30, 4.4), (.50, 3.9), (.60, 2.75), (.67, 2.56), (.82, 3.24), (.98, 2.60), (1.12, 2.70), (1.30, 2.58), (1.62, 2.86), (1.9, 'B')], pitch=NOSE[:-1] + [(1.12, -9), (1.35, -11), (1.62, -4), (1.9, 'B')], roll=[(0, 0), (.5, 0), (.62, -4), (.82, 7), (1.02, 1), (1.35, 3), (1.65, -4), (1.9, 'B')], yaw=[(0, 0), (.55, 0), (.78, -5), (1.2, -2), (1.6, 3), (1.9, 'B')], side=[(0, 0), (.6, 0), (1.5, -.2), (1.9, 'B')], ahead=[(0, 0), (.45, 0), (.62, .80), (.86, .40), (1.2, .5), (1.9, 'B')],
    hold=[(0, 'dive'), (.32, 'roar', .28)], legs=[(.44, 'trail', .32)], jaw=[(0, 'A'), (.25, 40), (.52, 44), (.66, 5), (.84, 28), (1.02, 12), (1.35, 9), (1.66, 26), (1.9, 'B')], throat=[(0, 'A'), (.3, .7), (.6, 0), (1.9, 'B')], lids=[(0, 0), (.50, 0), (.60, 1), (.86, 1), (1.12, .55), (1.24, .9), (1.42, 0), (1.9, 'B')], breath=[(0, 0), (.56, -1.8), (1.10, 1.8), (1.5, -.4), (1.9, 'B')], buffet=[(0, 'A'), (.10, 1.5), (.42, .3), (.60, 0), (1.9, 0)],
    tuck=[(0, 'A'), (.02, clips.TUCK), (.17, -.05), (1.02, .02), (1.32, .40), (1.62, 1.3), (1.9, 'B')], close=[(0, 'A'), (.01, clips.CLOSE), (.12, 0), (1.9, 0)], early=[(0, .16), (.3, .16), (.6, 0), (1.9, 0)], lift=[(0, 0), (.02, 0), (.24, 32), (.40, 38), (.52, -26), (.62, -36), (.76, -10), (.88, -14), (1.15, -10), (1.6, 0), (1.9, 0)], fore_up=[(0, 0), (.40, 0), (.54, -16), (.72, 4), (.90, 7), (1.2, 4), (1.6, 0), (1.9, 0)], sweep=[(0, 0), (.06, 0), (.30, 16), (.60, 24), (1.2, 26), (1.7, 0), (1.9, 0)], twist=[(0, 0), (.12, -.10), (.45, -.18), (.62, 0), (1.9, 0)], splay=[(0, 0), (.3, 5), (1.1, 6), (1.5, 0), (1.9, 0)], g=[(0, 'A'), (.08, .8), (.26, 3.6), (.50, 3.4), (.64, .8), (1.9, 'B')], speed=[(0, 'A'), (.5, 40), (.62, 4), (1.9, 'B')],
    gn=[(0, 0), (.40, 0), (.56, 1), (1.9, 1)], gt=[(0, 0), (.42, 0), (.60, 1), (1.9, 1)], gf=[(0, 0), (.42, 0), (.62, 1), (1.9, 1)], on_l=[(0, 0), (1.05, 0), (1.50, 1), (1.9, 1)], on_r=[(0, 0), (1.20, 0), (1.68, 1), (1.9, 1)],
    hand_l=['way', (.60, 8.4, 5.4, .2), (1.02, 8.1, 5.4, .2), (1.22, 7.5, 5.5, .9), (1.44, 6.0, 5.1, .9), (1.58, 5.45, slid(4.8), 0.), (1.66, 5.4, slid(4.6), -.5)], hand_r=['way', (.60, -8.4, 5.2, .2), (1.18, -8.1, 5.2, .2), (1.40, -7.4, 5.4, .8), (1.62, -6.2, 5.6, 1.2), (1.84, -5.6, 5.7, 1.7), (2.0, -5.4, 5.8, 1.7)], foot_l=['way', (.40, 1.7, -2.9, 2.6), (.52, 1.7, -2.8, 1.9), (.70, 1.75, -2.4, 0.), (.80, 1.75, -2.3, -.3)], foot_r=['way', (.40, -1.7, -3.0, 2.6), (.54, -1.7, -2.9, 1.9), (.74, -1.75, -2.6, 0.), (.84, -1.75, -2.4, -.3)],
    neck=[(0, N_['up']), (.45, N_['up']), (.58, N_['flat']), (.76, N_['reach']), (.98, N_['edge']), (1.9, 'B')], mouth=[(0, 0, ROOT + 3., 8.), (.48, 0, ROOT + 2.0, 8.2), (.58, 0, ROOT + .30, 9.0), (.64, 0, ROOT + .22, 9.1), (.82, .2, ROOT + 1.7, 8.6), (1.0, .5, ROOT + .30, 8.8), (1.10, .55, ROOT + .40, 8.7), (1.32, .6, ROOT + .28, 8.7), (1.62, .5, ROOT + 1.3, 8.2), (1.9, 'B')], look=[(0, -10, 0, 0), (.50, -8, 0, 0), (.60, -5, 0, 0), (.68, -5, 2, 4), (.84, 10, 8, 14), (1.02, -7, 10, 12), (1.34, -8, 8, 10), (1.62, -4, -14, -8), (1.9, 'B')],
    tail=[(0, TAILS['pit']), (.58, TAILS['pit']), (.76, TAILS['drop']), (1.4, TAILS['drop']), (1.9, 'B')], sway=[(0, 0), (.6, 0), (.95, 2.6), (1.5, 1.2), (1.9, 'B')], fan_l=[(0, 2, 1.4), (1.3, 0, 1.4), (1.56, 14, 1.35), (1.70, 0, 1.2), (1.9, 'B')], fan_r=[(0, 2, 1.4), (1.4, 2, 1.4), (1.9, 'B')], stamps=[(.56, 0, 1.2), (1.58, 1, .7)], snaps=(.61,)))
MOMENTS['bomb_land'] = dict(wingsOpen=[.20], screams=[[0., .52]], blow=[.50, .62], headFalls=[.60, 1.0], leftFootStrikes=[.70], rightFootStrikes=[.74], wingsStrike=[.80], tailStrikes=[.80], leftHandStrikes=[1.58], canLeave=[1.90])


# ---- out of the crater: a mountain gets up. Her arms are long and her hind legs short, so the arms do it: both hands drawn in to the edge under her, breast down, the wings half open and trembling; then all of her goes up at once and out over the front edge onto both hands, sinks deep into them, and the hips follow up the wall, one hind foot after the other. Never less than two limbs carry her but for the tenth of a second in which the wings strike
RISES, SLAM, OUT = .90, 1.40, 3.0                                                           # when she goes up, when her hands strike, when she stands
FAR = 9.35                                                                                  # metres ahead (her model's): there both hind feet are past the crater's edge
def climbs(T): return np.stack([S.path(T, [(0, 0), (.94, 0), (1.10, .8), (1.28, 2.5), (1.40, 3.15), (1.55, 3.5), (1.8, ROOT), (OUT, ROOT)], .03), S.path(T, [(0, 0), (.90, 0), (1.10, .95), (1.28, 2.9), (1.40, 4.05), (1.56, 4.65), (1.80, 5.1), (2.15, 6.35), (2.55, 8.2), (OUT - .08, FAR), (OUT, FAR)], .04)], 1), 0 * T
def strained(K, a, b, how, seed, hz=9.):
    """Keys with a tremble in them from a to b that grows to `how`: muscles at their limit."""
    x = np.arange(a, b, .5 / hz); y = S.path(x, [(t, v) for t, v in K if not isinstance(v, str)], 0.); g = np.random.default_rng(seed).uniform(.55, 1.25, len(x)); return [k for k in K if k[0] <= a or k[0] >= b] + [(float(t), float(v + how * ((t - a) / (b - a)) ** .7 * h * (-1) ** i)) for i, (t, v, h) in enumerate(zip(x, y, g)) if a < t < b]


def climbing(T, V):
    way = climbs(T)[0]; w = sm((T - OUT + .5) / .5)[:, None]; stands = S.STATES['stand'][0]((T - OUT) % S.STATES['stand'][1]); full = lambda v: np.broadcast_to(A(v, float), (len(T), 3))
    def limb(k, *K):                                                                         # as the loop had it until she begins, its own way in the world, and at the end as `stand` has it
        i = np.flatnonzero(T <= 0); was = [(float(T[j]), *V[k][j]) for j in i[::-1][::6][:5]]; return S.led(T, was + list(K), full({**S.BASE, **stands}[k]) + (0, FAR, 0), OUT)
    free = V['hand_r'][np.searchsorted(T, 0.), 2] > .3; far = slid if free else lambda z: z       # out of the loop she has the right hand in the air, out of the rage it stands
    hand_l = limb('hand_l', (.14, 5.25, far(4.40), .02), (.20, 4.8, far(4.9), .25), (.30, 4.2, 5.2, .1), (.48, 4.0, 4.8, 1.8), (1.0, 4.4, 4.6, 2.6), (1.27, 6.0, 8.9, 1.7), (SLAM, 5.0, 10.6, 0.), (1.46, 5.0, 10.65, -.7), (2.36, 5.0, 10.65, -.5), (2.54, 5.3, 12.3, 1.0), (2.74, 4.76, 13.6, 0.), (2.84, 4.75, 13.6, -.4))
    hand_r = limb('hand_r', (.14, -4.6, 5.6, .5 if free else .1), (.26, -4.2, 5.3, .35 if free else .1), (.45, -4.0, 4.8, 1.8), (1.0, -4.4, 4.6, 2.6), (1.27, -6.0, 8.7, 1.7), (SLAM, -4.9, 10.3, 0.), (1.46, -4.9, 10.35, -.7), (1.94, -4.9, 10.35, -.5), (2.12, -5.2, 11.9, 1.0), (2.32, -4.62, 13.05, 0.), (2.42, -4.6, 13.05, -.4))
    foot_l = limb('foot_l', (.20, 1.75, -2.26, 0.), (.36, 1.75, -1.0, .5), (.50, 1.7, .2, 0.), (.58, 1.7, .3, -.4), (1.14, 1.7, .3, -.1), (1.30, 1.8, 2.7, .6), (1.47, 1.75, 4.8, 0.), (1.55, 1.75, 4.9, -.4), (2.02, 1.75, 4.9, -.2), (2.20, 1.7, 6.7, .35), (2.36, 1.47, 8.0, 0.), (2.44, 1.45, 8.0, -.4))
    foot_r = limb('foot_r', (.44, -1.75, -2.3, 0.), (.60, -1.75, -1.3, .5), (.76, -1.7, -.2, 0.), (.84, -1.7, -.1, -.4), (1.24, -1.7, -.1, -.1), (1.42, -1.8, 2.8, .6), (1.60, -1.75, 5.1, 0.), (1.68, -1.75, 5.2, -.4), (2.42, -1.75, 5.2, -.2), (2.58, -1.7, 6.5, .35), (2.74, -1.47, 7.4, 0.), (2.82, -1.45, 7.4, -.4))
    m = [(-.5, *V['mouth'][np.searchsorted(T, -.5)]), (-.1, *V['mouth'][np.searchsorted(T, -.1)]), (0., *V['mouth'][np.searchsorted(T, 0.)])]
    mouth = np.where((T <= 0)[:, None], V['mouth'], S.path(T, m + [(.45, .3, ROOT + .62, 7.7), (.88, .1, ROOT + .55, 7.35), (1.10, 0, 7.0, 8.4), (1.28, 0, 9.4, 10.4), (1.41, 0, 8.3, 11.9), (1.57, 0, 5.05, 12.9), (1.80, .1, 5.3, 13.1), (2.15, .3, 6.2, 14.3), (2.6, .2, 6.8, 16.3), (3.2, .14, 2.97 + ROOT, 7.95 + FAR)], .03))
    end = full(stands['mouth']) + np.c_[0 * T, way]; return dict(hand_l=hand_l, hand_r=hand_r, foot_l=foot_l, foot_r=foot_r, mouth=mouth * (1 - w) + end * w)


LINKS['bomb_out'] = ('bomb_stuck', 'stand', OUT, dict(carried=climbs, limbs=climbing, firm=True, home=.6,
    high=strained([(0, 'A'), (.40, 2.58), (.88, 2.50), (1.04, 3.00), (1.22, 3.10), (1.38, 2.15), (1.54, 1.95), (1.76, 2.15), (2.10, 2.95), (2.5, 3.2), (OUT, 'B')], .45, .92, .035, 3), pitch=strained([(0, 'A'), (.40, -10), (.88, -11), (1.06, 17), (1.22, 36), (1.38, 27), (1.54, 13), (1.78, 13), (2.10, 7), (2.5, 2), (OUT, 'B')], .45, .92, 1.0, 4), roll=strained([(0, 'A'), (.24, -4), (.52, 4), (.90, 0), (1.4, 0), (1.62, 2), (2.05, 6), (2.5, -6), (OUT, 'B')], .5, .92, 1.6, 5), yaw=[(0, 'A'), (.5, 0), (1.6, 0), (2.05, 4), (2.5, -4), (OUT, 'B')], ahead=[(0, 'A'), (.45, 0), (.90, -.12), (1.26, .45), (OUT, 'B')], side=[(0, 'A'), (.4, 0), (1.7, 0), (2.1, .2), (2.55, -.2), (OUT, 'B')],
    on_l=[(0, 1), (.26, 1), (.48, 0), (1.27, 0), (1.42, 1), (OUT, 1)], on_r=[(0, 1), (.24, 1), (.45, 0), (1.27, 0), (1.42, 1), (OUT, 1)], tuck=[(0, 'A'), (.24, 1.3), (.48, .60), (.88, .46), (1.08, .20), (1.28, 0.), (1.5, .3), (1.9, 1.6), (OUT, 'B')], lift=strained([(0, 0), (.22, 0), (.50, 29), (.88, 36), (1.02, 34), (1.30, -26), (1.45, -20), (1.8, 0), (OUT, 0)], .50, 1.0, 2.0, 8, 8.), buffet=[(0, 0), (.4, 0), (.9, 1.1), (1.05, .3), (1.25, 0), (OUT, 0)], sweep=[(0, 0), (.4, 0), (.95, -9), (1.34, 24), (1.8, 0), (OUT, 0)], splay=[(0, 0), (1.05, 4), (1.5, 6), (2.0, 0), (OUT, 0)], g=[(0, 1), (1.1, 2.6), (1.35, 2.2), (1.6, 1), (OUT, 'B')], speed=[(0, 'A'), (1.1, 22), (1.5, 8), (OUT, 'B')],
    fan_l=[(0, 'A'), (.30, 4, 1.25), (.62, 30, 1.6), (.70, 26, 1.65), (.76, 33, 1.7), (.82, 27, 1.7), (.88, 35, 1.75), (1.04, 30, 1.9), (1.42, 6, 1.9), (1.62, -8, 1.5), (2.0, 6, 1.3), (2.55, 12, 1.2), (2.78, -4, 1.15), (OUT, 'B')], fan_r=[(0, 'A'), (.24, 4, 1.25), (.58, 29, 1.6), (.67, 25, 1.65), (.73, 33, 1.7), (.79, 27, 1.7), (.86, 35, 1.75), (1.04, 30, 1.9), (1.42, 6, 1.9), (1.62, -8, 1.5), (2.12, 12, 1.3), (2.34, -4, 1.2), (2.6, 4, 1.15), (OUT, 'B')], heel_l=[(0, 'A'), (.6, 14), (1.14, 34), (1.5, 10), (OUT, 'B')], heel_r=[(0, 'A'), (.8, 14), (1.24, 34), (1.6, 10), (OUT, 'B')],
    neck=[(0, 'A'), (.45, N_['held']), (.90, N_['held']), (1.14, N_['up']), (1.32, N_['up']), (1.50, N_['reach']), (1.80, N_['reach']), (2.3, N_['reach']), (OUT, 'B')], look=[(0, 'A'), (.45, -8, 0, 4), (.88, -5, 0, -3), (1.10, 22, 0, 0), (1.30, 16, 0, 0), (1.48, -22, 0, 0), (1.75, -8, -4, -4), (2.2, -4, 6, 5), (OUT, 'B')],
    jaw=[(0, 'A'), (.35, 9), (.80, 15), (.92, 19), (1.06, 38), (1.34, 41), (1.50, 14), (1.8, 17), (2.3, 9), (OUT, 'B')], throat=[(0, 'A'), (.4, .3), (.85, .7), (1.1, .6), (1.5, 0), (OUT, 'B')], lids=[(0, 'A'), (1.38, 0), (1.46, .9), (1.66, 0), (OUT, 'B')], breath=[(0, 'A'), (.8, 1.6), (1.35, 0), (1.8, 1.2), (2.3, .2), (OUT, 'B')],
    tail=[(0, 'A'), (.8, TAILS['pit']), (1.12, TAILS['prop']), (1.42, TAILS['high']), (1.75, TAILS['lash']), (2.3, TAILS['high']), (OUT, 'B')], sway=[(0, 'A'), (.6, -1.6), (1.1, 0), (1.7, 2.4), (2.4, -2.), (OUT, 'B')], stamps=[(SLAM, 0, 1.5), (2.32, -1, .7), (2.74, 1, .7)]))
MOMENTS['bomb_out'] = dict(sign=[[0., .9]], growls=[[.1, .9]], handsDrawnIn=[.26, .30], wingsLift=[[.3, .9]], rightHandStrikes=[1.40, 2.32], leftHandStrikes=[1.40, 2.74], edgeTrembles=[[.45, .9]], edgeBreaks=[.94, 1.12, 1.40], screams=[[1.0, 1.45]], wingsStrike=[1.27], blow=[[1.40, 1.50]], leftFootStrikes=[.50, 1.47, 2.36], rightFootStrikes=[.75, 1.60, 2.74], canLeave=[2.75])


# ---------------------------------------------------------------------------------------------- the top of the dive: she hangs there, looks down, tips over, shuts her wings
SEES, OVER, DOWN_AT = 1.2, 2.0, 3.0                                                        # when she begins to tip over, in how many seconds the mod turns her nose from NOSE_UP to -STEEP, how long the clip is
def nose_of(t): u = np.clip((A(t, float) - SEES) / OVER, 0, 1); return 40. - (40. + STEEP) * u * u * (3 - 2 * u)      # as HuntWay.Tips has it
TURNS_BY = lambda t: (nose_of(A(t) - .01) - nose_of(A(t) + .01)) / .02                      # degrees a second she goes over
BENT = A([-26, -46, -66, -84, -98, -108, -114, -118, -120, -121, -122, -122, -126])         # no joint of her neck, and not her skull, further down from her breast than this
flight.HOLD['bow'] = dict(neck=[17, 14, 2, -18, -44, -69, -90, -104, -113, -118, -121, -122], head=-126, tail=[-14, -15, -13, -8, 0, 8, 15, 19, 20, 18, 14, 10, 6, 3, 0, -2])      # high over the breast and straight down from there: with her nose 40 degrees up the head looks at the ground under her


EARLY = .30 + np.r_[.030 * np.arange(12), .02]                                              # her neck is heavy: each joint of it, and at last the skull, comes so many seconds later than it is told (flight.py)


def tipping(first=SEES + .15, last=DOWN_AT, every=.15):
    """The neck's way into the fall. It goes ahead of her: head and neck point down at the ground and stay so in the world, and the heavy trunk comes over after them until it is one line with them."""
    K = []; bow, dive = (A([*flight.HOLD[k]['neck'], flight.HOLD[k]['head']], float) for k in ('bow', 'dive')); tails = [A(flight.HOLD[k]['tail'], float) for k in ('bow', 'dive')]
    for n, t in enumerate(np.arange(first, last + .001, every)):
        at = t + EARLY; g, home = sm((at - .30 - SEES) / .75), sm((at - 2.42) / .60); free = np.maximum(-84. - nose_of(at) + 6. * (1 - home), BENT); a = (bow * (1 - g) + free * g) * (1 - home) + dive * home
        flight.HOLD[f'tip{n}'] = dict(neck=a[:12], head=float(a[12]), tail=tails[0] * (1 - g[0]) + tails[1] * g[0]); K.append((t + every / 2, f'tip{n}', 2 * every))
    return K


LINKS['bomb_tips'] = ('hover', 'bomb', DOWN_AT, dict(
    # one heavy stroke that stops her up there; then the wings stay wide and tremble under her weight, the air pushes them up as she goes over, and they slam shut
    rate=[(0, clips.HARD), (.70, clips.HARD), (1.15, 0)], force=[(0, 1.34), (.30, 1.55), (.66, 1.5), (1.16, 0)], lift=[(0, 0), (.62, 0), (1.15, 7), (1.55, 11), (2.02, 28), (2.40, 0), (2.57, 9), (2.78, 0)], sweep=[(0, 0), (.70, 6), (1.15, 5), (2.10, -15), (2.42, 0)], splay=[(0, 0), (1.10, 9), (2.05, 9), (2.40, 0)], twist=[(0, 0), (1.2, 0), (2.0, -.07), (2.4, 0)], g=[(0, 'A'), (1.15, 1.25), (1.60, 1.5), (2.05, 3.2), (2.40, .6), (3.0, 'B')], speed=[(0, 'A'), (1.2, 8), (2.2, 34), (3.0, 'B')], wind=[(0, 'A'), (1.1, 1.9), (2.2, 2.2), (2.9, 'B')],
    buffet=[(0, 0), (.62, 0), (1.10, 1.7), (1.55, 1.9), (2.15, 2.8), (2.60, 1.5), (3.0, 'B')], tuck=[(0, 0), (1.87, 0), (2.30, clips.TUCK + .34), (2.54, clips.TUCK - .36), (2.78, 'B')], close=[(0, 0), (1.97, 0), (2.34, clips.CLOSE + 13), (2.57, clips.CLOSE - 10), (2.80, 'B')],
    # her trunk: the stroke throws her up, she sinks, rears back a last time and goes over; the shutting of the wings goes through all of her
    pitch=[(0, 'A'), (.45, 5), (.80, 1), (1.22, 8), (1.75, -5), (2.30, -3), (2.52, -7), (2.74, 3), (2.95, 'B')], high=[(0, 'A'), (.42, PIVOT[1] - .10), (.80, PIVOT[1] + .28), (1.25, PIVOT[1] - .20), (1.9, PIVOT[1] - .10), (2.45, PIVOT[1] + .15), (2.9, 'B')], ahead=[(0, 'A'), (.80, -.12), (1.22, -.42), (1.80, .32), (2.60, .05), (2.95, 'B')], muscle=dict(pitch=9., high=9., ahead=7.),
    hold=[(.92, 'bow', .86), *tipping()], legs=[(1.0, 'hang'), (2.05, 'trail', .9), (2.80, 'tuck', .7)], plus=dict(hang=lambda T: .20 * TURNS_BY(T - .10) * (1 - sm((T - 2.45) / .5)), drag=lambda T: -.44 * TURNS_BY(T - .12) * (1 - sm((T - 2.45) / .5))),
    jaw=[(0, 'A'), (.45, 3), (1.05, 11), (1.70, 13), (2.35, 17), (2.80, 'B')], throat=[(0, 0), (.30, 0), (1.10, .55), (2.0, .5), (2.8, 'B')], lids=[(0, 0), (.40, 0), (.53, .9), (.74, .12), (1.15, .22), (2.0, .3), (2.9, 0)], led=.34))
MOMENTS['bomb_tips'] = dict(pushes=[.72], looksDown=[[.85, 1.35]], tipsOver=[SEES], wingsShut=[2.52], canLeave=[DOWN_AT])


# ---------------------------------------------------------------------------------------------- the storm: she stands in the air, upright on her tail, and throws both wings ahead at everybody below, again and again. The mod holds her as in the hover, NOSE_UP degrees; the rest of the leaning back is in here
NOSE_UP, PUSH = 40., 1.3                                                                   # and seconds from one push to the next
flight.HOLD['storm'] = dict(neck=[20, 22, 14, -4, -26, -46, -62, -73, -80, -83, -83, -82], head=-86, tail=[-18, -20, -16, -6, 8, 22, 32, 38, 38, 33, 25, 16, 7, 0, -4, -5])      # the head looks down at them
flight.HOLD['gather'] = dict(neck=[30, 40, 38, 20, -8, -34, -54, -64, -66, -62, -56, -50], head=-48, tail=[-16, -18, -14, -4, 8, 20, 30, 35, 34, 30, 22, 14, 6, 0, -4, -5])
flight.LEGS['brace'] = (24, -34, 12, 20, -8)                                                 # ahead of her, wide, the claws open
def push(u, P=PUSH): return np.mod(u / P, 1.)                                               # 0 the wings are up, .58 at the bottom
def thrown(s, a, b, soft=.10): return sm((s - a) / soft) * (1 - sm((s - b) / (soft * 1.6))) + sm((s - a - 1) / soft)

def swung(u):
    """Where her trunk hangs: 0 ahead and low, when the wings begin to come (.60), 1 back and high, when they are through (1.10); then she sinks again, slower."""
    x = np.mod(u - .60, PUSH); return np.where(x < .5, .5 - .5 * np.cos(np.pi * x / .5), .5 + .5 * np.cos(np.pi * (x - .5) / (PUSH - .5)))
def goes(u): return (swung(u + .03) - swung(u - .03)) / .06 / np.pi                                # how fast, 1 the fastest: legs and tail are left behind by it


def storm(u, P=3.9):
    """Three pushes, slow and with the whole wings. With each both come from far behind her down and ahead; that throws her whole trunk back and up, and she sinks ahead again while they go back, so heavy is she; legs and tail come after her; her head stays over it, screams with each push and looks from one to the other."""
    s = push(u); ring = lambda m, w: np.exp(-.5 * (((s - m + .5) % 1 - .5) / w) ** 2); low, high = ring(.66, .13), ring(.18, .16); beat = lambda a, b: a + (b - a) * ring(.62, .17)
    return dict(FLYING, speed=9., hold='storm', legs='brace', rate=1 / PUSH, force=1.62, g=1.2, pitch=19. - 5. * swung(u + .10), high=PIVOT[1] - .55 + 1.35 * swung(u + .27), ahead=.10 - .35 * swung(u + .22), hang=13. * goes(u + .12), drag=-15. * goes(u - .06), sweep=26. * low - 12. * high, lift=7. * high, splay=6. * low + 3. * high, twist=.10 * low - .04 * high, gaze=cyc(u, P, (.2, -16), (1.5, -20), (2.2, 18), (3.4, 22), soft=.10), jaw=beat(13., 37.), throat=beat(.15, .65))


STATES['storm'] = storm, 3.9; S.PRE['storm'] = 4; S.BEGINS['hover'] = 0.
LINKS['storm_in'] = ('hover', 'storm', 1.5, dict(                                           # the sign: the wings go up and far back, the breast is thrown open, the neck drawn back like a spring. Then the first push
    rate=clips.whole(1.5, [(0, clips.HARD), (.25, None), (.62, None), (1.05, 1 / PUSH), (1.5, 1 / PUSH)], 1), force=[(0, 1.34), (.5, 1.62), (1.5, 1.62)], hold=[(.42, 'gather', .75), (1.05, 'storm', .55)], legs=[(.62, 'brace', .9)], pitch=[(0, 'A'), (.28, -2), (.64, 15), (.80, 18), (1.25, 'B')], high=[(0, 'A'), (.30, PIVOT[1] - .25), (.66, PIVOT[1] - .55), (1.15, 'B')], ahead=[(0, 'A'), (.35, .10), (.66, .12), (1.20, 'B')], hang=[(0, 0), (.70, 0), (.98, 12), (1.30, 'B')], drag=[(0, 0), (.78, 0), (1.12, -14), (1.45, 'B')],
    lift=[(0, 0), (.60, 16), (.90, 0), (1.5, 'B')], sweep=[(0, 0), (.58, -22), (.72, -18), (1.06, 27), (1.5, 'B')], splay=[(0, 0), (.58, 7), (1.06, 6), (1.5, 'B')], twist=[(0, 0), (.58, -.06), (1.06, .10), (1.5, 'B')], g=[(0, 'A'), (.6, .8), (1.0, 1.7), (1.5, 'B')], jaw=[(0, 2), (.30, 3), (.70, 12), (.98, 40), (1.22, 34), (1.5, 'B')], throat=[(0, 0), (.25, .1), (.70, 1.), (1.0, .7), (1.5, 'B')]))
LINKS['storm_out'] = ('storm', 'hover', 1.5, dict(                                          # a last weaker push that only holds her; she sags forward out of the leaning back, tired, and the next beat is the hover's
    rate=clips.whole(1.5, [(0, 1 / PUSH), (.35, None), (.9, None), (1.5, clips.HARD)], 1), force=[(0, 1.62), (.6, 1.45), (1.5, 1.34)], hold=[(.55, 'hover', .95)], legs=[(.75, 'hang', .85)], pitch=[(0, 'A'), (.45, 16), (.92, 13), (1.22, 2), (1.5, 'B')], high=[(0, 'A'), (.42, PIVOT[1] - .50), (.86, PIVOT[1] + .42), (1.24, PIVOT[1] - .10), (1.5, 'B')], ahead=[(0, 'A'), (.40, .14), (.88, -.20), (1.22, .05), (1.5, 'B')], hang=[(0, 'A'), (.40, 0), (.62, 8), (.95, 0), (1.2, -4), (1.5, 0)], drag=[(0, 'A'), (.48, 0), (.76, -9), (1.08, 0), (1.3, 4), (1.5, 0)], lift=[(0, 'A'), (.18, 6), (.5, 0), (1.5, 0)], sweep=[(0, 'A'), (.18, -10), (.62, 16), (1.1, 0), (1.5, 0)], jaw=[(0, 'A'), (.60, 28), (1.0, 7), (1.5, 2)], throat=[(0, 'A'), (.60, .4), (1.0, 0), (1.5, 0)]))
MOMENTS['storm_in'] = dict(sign=[[0., .85]], breathIn=[[.25, .85]], screams=[[.90, 1.35]], pushes=[1.12], canLeave=[1.5])
MOMENTS['storm'] = dict(pushes=[.80, 2.10, 3.40], screams=[[.55, 1.15], [1.85, 2.45], [3.15, 3.75]])
MOMENTS['storm_out'] = dict(pushes=[.75], canLeave=[1.5])
# ---- one gob of fire out of the hover, thrown down at somebody ahead: she leans back, the neck folds up like a spring, the throat swells; then all of the neck shoots ahead and down and throws it, and the throw sets her back in the air
flight.HOLD['coil'] = dict(neck=[72, 98, 98, 66, 16, -36, -78, -102, -108, -100, -86, -74], head=-54, tail=[-12, -13, -9, 0, 12, 24, 34, 39, 38, 33, 25, 16, 8, 2, -2, -3])      # more than she will ever reach: her neck is heavy and hangs on springs (flight.py), it passes through and never gets there
flight.HOLD['spew'] = dict(neck=[-24, -44, -66, -86, -100, -110, -117, -121, -123, -124, -124, -122], head=-122, tail=[-34, -40, -40, -32, -20, -6, 6, 14, 18, 18, 14, 9, 4, 1, -1, -2])
LINKS['spit_air'] = ('hover', 'hover', 1.5, dict(rate=clips.whole(1.5, [(0, clips.HARD), (.30, None), (.95, None), (1.5, clips.HARD)], 1), force=[(0, 1.34), (.6, 1.6), (1.5, 1.34)], hold=[(.26, 'coil', .26), (.58, 'spew', .13), (.98, 'hover', .36)],
    pitch=[(0, 'A'), (.46, 17), (.55, 17), (.76, -16), (1.04, 5), (1.5, 'B')], high=[(0, 'A'), (.42, PIVOT[1] - .10), (.72, PIVOT[1] + .30), (1.05, PIVOT[1] - .15), (1.5, 'B')], ahead=[(0, 'A'), (.48, -.75), (.70, .70), (.95, -.45), (1.5, 'B')], muscle=dict(pitch=20., ahead=16.), jaw=[(0, 2), (.22, 8), (.58, 15), (.66, 32), (.75, 46), (.88, 40), (1.10, 8), (1.5, 2)], throat=[(0, 0), (.10, .1), (.58, 1.35), (.70, 1.2), (.83, 0), (1.5, 0)], sweep=[(0, 0), (.42, -12), (.80, 14), (1.2, 0), (1.5, 0)], lids=[(0, 0), (.67, 0), (.74, .7), (.90, 0), (1.5, 0)], drag=[(0, 0), (.42, 20), (.60, 20), (.95, 0), (1.5, 0)], legs=[(.45, 'tuck', .4), (.78, 'brace', .26), (1.35, 'hang', .5)]))
MOMENTS['spit_air'] = dict(sign=[[0., .70]], gurgles=[[.12, .68]], throatFills=[[.12, .62]], spits=[.74], canLeave=[1.5])
ALOFT = {n: (7.0 / G_, NOSE_UP) for n in ('storm', 'storm_in', 'storm_out', 'hover', 'spit_air', 'bomb_tips')}      # drawn so high up, held so


# ---------------------------------------------------------------------------------------------- looking at them
SHOWN = dict(bomb_land=lambda t: t >= BLOW - 1e-6, bomb_stuck=lambda t: True, bomb_out=lambda t: True)      # when the crater is there
EYE = 1.7 / G_                                                                              # a player's eyes
ROUND = dict(bomb=[(3.4, 11.2), (-3.6, 10.2), (8.2, 4.6), (-8.4, .5), (1., 19.)], air=[(3., 9.), (-4., 7.), (9., 2.), (-9., -3.), (0, 17.)])
VIEWS = dict(high=((15., 11., 21.), (1., .5, 2.5), 52.), far=((26., 5., 24.), (0, 5., 1.5), 60.), fall=((30., 3.5, 26.), (0, 9., 1.), 62.), beside=((17., 3.2, 9.), (0, 1.4, 3.), 66.), front=((5., 3.0, 27.), (0, 2.2, 0), 50.), eyes=((9.8, EYE, 14.8), (0, 1.9, 4.2), 72.), back=((14., 9., -19.), (0, .6, 0), 56.), rear=((4., 4.2, -24.), (0, 1.5, 0), 56.), top=((.1, 40., 3.), (0, 0, 2.9), 52.), head=((8.5, 2.2, 13.), (0, .8, 7.6), 50.),
    climb=((23., 6., 25.), (0, 1.8, 6.5), 50.), facing=((7.5, EYE, 27.), (-.5, 2.6, 5.), 62.), before=((9., EYE, 30.), (0, 11., 0), 62.), aside=((38., 9., 6.), (0, 11.5, 0), 56.), below=((5., EYE, 17.), (0, 10., 0), 80.), quarter=((24., 7., 28.), (0, 11., 0), 56.), sky=((62., 3., 50.), (0, 23., 0), 70.))


def land(hole):
    """The ground as a net, with her crater or without: corners, squares. 0 is the ground around it."""
    R = np.r_[0, np.linspace(.75, HALF, 9), 6.6, 7.2, 8, 9, 10, 11.5, 13, 14.5, 16, 17.5, 19, 24, 40, 70, 110.]; n = 48; g = np.arange(n) * 2 * np.pi / n; P = np.stack([np.stack([r * np.cos(g), -holed(r * np.cos(g), MID + r * np.sin(g)) if hole else np.zeros(n), MID + r * np.sin(g)], 1) for r in R]).reshape(-1, 3); return P, A([(i * n + a, i * n + (a + 1) % n, (i + 1) * n + (a + 1) % n, (i + 1) * n + a) for i in range(len(R) - 1) for a in range(n)])[:, ::-1]


def way_of(name, t):
    """Where the mod has `root` at these seconds: to her left, up, ahead (0: the ground around the crater), heading, nose."""
    if name in ALOFT: return np.tile((0., ALOFT[name][0], 0.), (len(t), 1)), 0. * A(t, float), 0. * A(t, float) + ALOFT[name][1]
    P, N = S.carried(name, t); N = N - (STEEP if name == 'bomb' else 0); on = S.roams(name, t); return np.stack([on[:, 0], P[:, 0] - (ROOT if name in S.GROUNDS else 0), P[:, 1] + on[:, 1]], 1), on[:, 2], N


def scene(W, frames, view, T, size, base=(0., 0., 0.)):
    """Draws (clip, second, where the clip began) -> pictures in T, in order. Pictures before the crater and those with it have a ground of their own."""
    from crash import rests, look
    e, l, a = VIEWS[view]; LIFT = 45.; Zs = {n: dict(np.load(f'{W}/{n}.npz')) for n in {f[0] for f in frames}}; hole = np.maximum.accumulate(A([bool(SHOWN.get(n, lambda t: False)(t)) for n, t, _ in frames])); bomb_ = any(n in S.GROUNDS or n == 'bomb' for n, _, _ in frames); at = ROUND['bomb' if bomb_ else 'air']; os.makedirs(T, exist_ok=True); out = [None] * len(frames)
    for w in (False, True):
        I = np.flatnonzero(hole == w)
        if not len(I): continue
        Ds, Ps, Fs = [], [], []; pts, tri = S.figures(np.zeros((0, 3)), np.zeros((0, 3), int), at); pts = (lambda c: (pts - c) / G_ + c)(np.repeat(A([(x, 0, z_) for x, z_ in at]), len(pts) // len(at), 0)); st, sf = S.stones(); far = np.hypot(st[:, 0], st[:, 2] - MID).reshape(-1, 5).min(1) > HALF + .4; st = st + np.repeat(np.where(far | (not w), 0., -9.), 5)[:, None] * A((0, 1, 0)); F = np.concatenate([sf, tri + len(st)]); pts = np.concatenate([st, pts])
        for i in I:
            n, t, so = frames[i]; D, p = rests(Zs[n], int(round(t * FPS))); at_, h, nose = way_of(n, [t]); Rm = S.to_left(h[0]) @ S.nose_up(nose[0]); Ds.append(Rm @ D); Ps.append((p - PIVOT) @ Rm.T + S.to_left(h[0]) @ PIVOT + at_[0] + so + (0, LIFT, 0)); Fs.append(pts + (0, LIFT, 0))
        d = f'{T}/{"hole" if w else "flat"}'; os.makedirs(d, exist_ok=True); sc = f'{d}/scene.npz'; look(A(Ds), A(Ps), sc, np.c_[np.tile(A(e, float) + (0, LIFT, 0), (len(I), 1)), np.tile(A(l, float) + (0, LIFT, 0), (len(I), 1)), np.full(len(I), a)]); q = dict(np.load(sc)); q.pop('level.floor'); L, f = land(w); np.savez(sc, **q, **{'mine.P': A(Fs).astype('f4'), 'mine.F': F, 'land.P': (L + (0, LIFT, 0)).astype('f4'), 'land.F': f})
        here = os.path.dirname(os.path.abspath(__file__)); env = dict(os.environ, HERE='1', LOD='1', JOBS='4'); subprocess.run([sys.executable, '-B', f'{here}/paint.py', sc, d], env=env, check=True, stdout=subprocess.DEVNULL); subprocess.run([os.environ.get('DRAW', 'out/dragon/paint/here/draw'), d, 'film', *size.split(), '2', '0', str(len(I)), '1'], env=env, check=True, stdout=subprocess.DEVNULL)
        for j, i in enumerate(I): out[i] = f'{d}/film-{j:05d}.ppm'
    return out


def strip(W, name, view, out, columns, seconds, size='600 400'):
    from PIL import Image, ImageDraw
    pics = scene(W, [(name, t, (0., 0., 0.)) for t in seconds], view, f'{W}/draw-{name}-{view}', size); w, h = map(int, size.split()); rows = -(-len(pics) // columns); im = Image.new('RGB', (columns * (w + 4), rows * (h + 4)), 'white')
    for k, t in enumerate(seconds): p = Image.open(pics[k]); ImageDraw.Draw(p).text((8, 6), f'{t:.2f} s', fill=(20, 20, 20), font_size=22); im.paste(p, (k % columns * (w + 4), k // columns * (h + 4)))
    im.save(out, quality=88); print('drawn', out, im.size)


def film(W, names, view, out, size='640 360'):
    """The clips one after the other as they run in the mod, 30 pictures a second, and every one of the pictures on sheets, <out>-1.jpg and so on."""
    from PIL import Image, ImageDraw
    F, said = [], []; so = A((0., 0., 0.))
    for n in names.split('+'):
        n, _, much = n.partition(':'); n, _, late_ = n.partition('@'); late_ = float(late_ or 0); z = np.load(f'{W}/{n}.npz'); lasts = float(much or z['next'] - late_); loop = int(z['loop']); P = float(z['next']); k = int(round(lasts * 30)); first = way_of(n, [0.])[0][0]
        if n == 'bomb': g = way_of('bomb_land', [0.])[0][0]; v = A((0, -FALLS * np.sin(rad(STEEP)), FALLS * np.cos(rad(STEEP))))      # the loop itself doesn't move: the mod lets her fall
        for i in range(k): t = i / 30 + late_; F.append((n, t % P if loop else t, so + (g + v * (t - late_ - lasts) if n == 'bomb' else 0))); said.append(f'{n} {t:.2f}')
        if not loop and n != 'bomb_land': so = so + (way_of(n, [lasts])[0][0] - first) * (1, n not in S.GROUNDS, 1)
    T = f'{W}/film-{names.replace("+", "-").replace(":", "").replace("@", "")[:60]}-{view}'; pics = scene(W, F, view, T, size)
    for j, p in enumerate(pics): d = f'{T}/all-{j:05d}.ppm'; os.path.lexists(d) and os.remove(d); os.symlink(p, d)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', '30', '-i', f'{T}/all-%05d.ppm', '-frames:v', str(len(pics)), '-c:v', 'libx264', '-preset', 'fast', '-crf', '20', '-pix_fmt', 'yuv420p', out], check=True); w, h = 400, 225
    for k in range(0, len(pics), 36):
        im = Image.new('RGB', (6 * (w + 3), 6 * (h + 3)), 'white'); m = min(36, len(pics) - k)
        for j in range(k, k + m): p = Image.open(pics[j]).resize((w, h), Image.LANCZOS); ImageDraw.Draw(p).text((6, 4), said[j], fill=(20, 20, 20), font_size=16); im.paste(p, ((j - k) % 6 * (w + 3), (j - k) // 6 * (h + 3)))
        im.crop((0, 0, 6 * (w + 3), -(-m // 6) * (h + 3))).save(f'{out[:-4]}-{k // 36 + 1}.jpg', quality=86)
    print('film', out, len(pics), 'pictures')


def check(W, name, every=2):
    """What of her is under the ground (the crater's, where there is one), by what it hangs on: how deep at most, when; and hands and feet that stand: how far they slide."""
    from crash import rests
    z = np.load(f'{S.LOW}/lod1.npz'); q = dict(np.load(f'{W}/{name}.npz')); r = S.r; n = int(round(float(q['next']) * FPS)); I = np.arange(0, n + 1, every); at_, h, nose = way_of(name, I / FPS); shown = SHOWN.get(name, lambda t: False); parts, ways = {}, {}
    for i, a, hd, ns in zip(I, at_, h, nose):
        D, p = rests(q, i); Rm = S.to_left(hd) @ S.nose_up(ns); D, p = Rm @ D, (p - PIVOT) @ Rm.T + S.to_left(hd) @ PIVOT + a; H = A(r.head) * Z; off = p - np.einsum('jab,jb->ja', D, H)
        for k, j in (('left hand', 'wing_hand_L'), ('right hand', 'wing_hand_R'), ('left foot', 'toe2_1_L'), ('right foot', 'toe2_1_R'), ('head', 'head'), ('breast', 'neck_001'), ('hips', 'pelvis')): ways.setdefault(k, []).append(p[r.i(j)])
        for k in sorted({k.split('.')[0] for k in z.files if '.' in k}):
            P, J, w = z[k + '.P'], z[k + '.J'].astype(int), z[k + '.W'].astype(float); w = w / np.maximum(w.sum(1, keepdims=True), 1e-9); X = np.einsum('vk,vkab,vb->va', w, D[J], P) + np.einsum('vk,vka->va', w, off[J]); g = -dug(np.hypot(X[:, 0], X[:, 2] - MID)) if shown(i / FPS) else 0 * X[:, 0]; d = X[:, 1] - g; own = J[np.arange(len(J)), w.argmax(1)]
            for b in np.unique(own): m = own == b; nm = r.names[b]; part = 'wings' if nm.startswith('wing') else 'feet' if nm.startswith(('toe', 'hind')) else 'tail' if nm.startswith(('tail', 'spade')) else 'neck, head' if nm.startswith(('neck', 'head', 'jaw', 'throat', 'horn', 'eye', 'tongue')) else 'body'; v = float(d[m].min()); parts[part] = min(parts.get(part, (9., 0, '')), (v, i / FPS, nm))
    print(name, '| under the ground, metres of her model:', '; '.join(f'{k} {v:.2f} at {t:.2f} ({b})' for k, (v, t, b) in sorted(parts.items())))
    for k, v in ways.items() if os.environ.get('WAYS', '1') != '0' else (): v = A(v); print(f'  {k:10s}', ' '.join(f'{t:.2f}:({x[0]:.1f},{x[1]:.1f},{x[2]:.1f})' for t, x in list(zip(I / FPS, v))[::max(1, len(I) // 14)]))


def reaches(W, name):
    """When the wrists are farthest behind her and farthest ahead: the wind's seconds."""
    z = dict(np.load(f'{W}/{name}.npz')); from crash import rests
    n = int(round(float(z['next']) * FPS)); v = A([sum(rests(z, i)[1][S.r.i(f'wing_hand_{x}')][2] for x in 'LR') / 2 for i in range(n + 1)]); I = [i for i in range(1, n) if (v[i] - v[i - 1]) * (v[i + 1] - v[i]) <= 0 and abs(v[i] - v.mean()) > 1.]; print(f'  {name} wrists, metres ahead of her:', '; '.join(f'{v[i]:.1f} at {i / FPS:.2f}' for i in I))


def mouths(W, name, seconds):
    """Where the front of her mouth is and which way it points: metres of the game from `root`, ahead, up, to her right, held as the mod holds her."""
    from crash import rests
    z = dict(np.load(f'{W}/{name}.npz')); j = S.r.i('head')
    for t in seconds: D, p = rests(z, int(round(t * FPS))); at, h, nose = way_of(name, [t]); R = S.nose_up(nose[0]); e = rad(6.); m = p[j] + D[j] @ S.MOUTH; m = (R @ (m - PIVOT) + PIVOT) * G_; f = R @ D[j] @ A((0, np.sin(rad(S.q['pitch'])), np.cos(rad(S.q['pitch'])))); print(f'  {name} {t:.2f} mouth ahead {m[2]:.2f} up {m[1]:.2f} right {-m[0]:.2f}; points {deg(np.arcsin(f[1])):.0f} degrees up, {deg(np.arctan2(-f[0], f[2])):.0f} to her right')


def jerks(W, name, most=8):
    """Where a joint changes its speed most from one picture to the next, degrees: the hardest moments, one for each joint and tenth of a second."""
    z = np.load(f'{W}/{name}.npz'); Q = z['Q'].astype(float); Q = np.concatenate([Q, Q[1:3]]) if int(z['loop']) else Q; from_ = clips.names() if callable(getattr(clips, 'names', None)) else S.r.names; d = np.sign((Q[1:] * Q[:-1]).sum(2, keepdims=True)); mul = lambda a, b: np.concatenate([a[..., 3:] * b[..., :3] + b[..., 3:] * a[..., :3] + np.cross(a[..., :3], b[..., :3]), a[..., 3:] * b[..., 3:] - (a[..., :3] * b[..., :3]).sum(-1, keepdims=True)], -1); v = mul(Q[1:] * d, Q[:-1] * (-1, -1, -1, 1)); v = deg(2 * np.arctan2(np.linalg.norm(v[..., :3], axis=-1), np.abs(v[..., 3])))[..., None] * v[..., :3] * np.sign(v[..., 3:]) / np.maximum(np.linalg.norm(v[..., :3], axis=-1, keepdims=True), 1e-12)
    s = np.linalg.norm(np.diff(v, axis=0), axis=-1); seen, out = set(), []
    for m in np.argsort(-s, axis=None):
        t, j = np.unravel_index(m, s.shape); key = from_[j].rstrip('_LR').rsplit('_', 1)[0], round(t / 6)
        if key in seen: continue
        seen.add(key); out.append(f'{s[t, j]:.1f} {from_[j]} {(t + 1) / FPS:.2f}')
        if len(out) >= most: break
    print(f'  {name} hardest changes of speed, degrees a picture (60 a second):', '; '.join(out))


# ---------------------------------------------------------------------------------------------- the file and the table
FILE, MINE = 'models/dragon-storm-clips.glb', ('bomb_tips', 'bomb', 'bomb_land', 'bomb_stuck', 'bomb_out', 'storm_in', 'storm', 'storm_out', 'spit_air')
FADES = dict(bomb_tips=.25, bomb=.25, bomb_land=.12, bomb_stuck=.12, bomb_out=.2, storm_in=.2, storm=.15, storm_out=.25, spit_air=.2)      # seconds a clip fades in: the clip before it is still in full motion, so never 0
LEAVES = dict(storm=PUSH, bomb_stuck=3.0)                                                   # the loops are left where a push ends, and where a heave to the right begins


def carried(name, a, b, every=.05):
    """How the mod moves her root in the dive bomb: rows of second, metres up from the ground as it was, metres ahead of the place in the crater where root lies (metres her model's, as everything in the table), nose up."""
    u = np.unique(np.round(np.r_[np.arange(a, b, every), b], 3)); at, _, nose = way_of(name, u); return np.round(np.c_[u, at[:, 1:], nose], 3).tolist()


def write(W, models):
    """My file, and my rows in the one table; everything else in it stays as it is."""
    path = f'{models}/dragon-flight.json'; clips.SETS['storm'] = MINE; clips.BLEND = {**clips.BLEND, **FADES}; clips.LEAVE = {**clips.LEAVE, **LEAVES}; S.LINKS_OF.update({n: LINKS[n][:2] for n in MINE if n in LINKS})
    t = clips.write(W, f'{models}/dragon-storm-', 'storm'); T = json.load(open(path)); hand = S.r.i('wing_hand_L')
    for n in ('bomb_tips', 'storm_in', 'storm', 'storm_out', 'spit_air'): z = np.load(f'{W}/{n}.npz'); t['push'][n] = [round(k / FPS, 3) for k in clips.pushes(clips.still(z['Q']).astype('f4'), z['X'], hand)]
    t['links']['bomb_land']['carried'], t['links']['bomb_out']['carried'] = carried('bomb_land', 0., .75), carried('bomb_out', 0., OUT, .1); T['carriedColumns'] = ['second', 'up', 'ahead', 'noseUp']
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in MINE}, **t[k]}.items()))
    T['files'][FILE] = sorted(MINE); clips.tell(T, path); print(len(MINE), 'clips:', ', '.join(MINE), '| pushes', {n: t['push'].get(n) for n in MINE})


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if a[:1] == ['strip']: strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: film(W, *a[1:])
    elif a[:1] == ['check']: [(check(W, n), jerks(W, n), reaches(W, n)) for n in a[1:]]
    elif a[:1] == ['mouth']: mouths(W, a[1], [float(x) for x in a[2].split(',')])
    elif a[:1] == ['jerks']: [jerks(W, n) for n in a[1:]]
    elif a[:1] == ['write']: write(W, a[1])
    else: S.make(W, a)
