# SPDX-License-Identifier: MIT
"""Her rage, her part of it: charge.py <folder of the clips> [name ...] makes them (it wants stand.npz, hover.npz, bomb.npz there), by the means of standing.py and storm.py; charge.py <folder> write <models> puts them into models/dragon-rage-clips.glb and the table.
`rage_charge`, fourteen seconds on the ground in front of everybody: hurt and low after a hard landing, one hand slips; she finds them; a growl, and her heart begins to beat through all of her; the claws go in, she rears up on her hind legs with her wings wide and roars; she falls onto her hands, and then she winds herself up in three pulls, each time lower, while her wings go up behind her like a bow being drawn, until nothing moves but a tremble.
`rage_charge_bound_left` and `_right`, the same when two chains hold her on the ground (chained.py, `chained_lies`; make them by name, after `rage_charge`): she heaves, finds them, turns over with the iron across her back, and from second 6.05 on it is `rage_charge`. `rage_crouch`, that last moment as a loop, for whoever has to wait a little. `rage_launch`: a first stroke while her legs push, heavy, one breath in the air, a second stroke straight up, then her wings shut and she goes like a rocket. `rage_top`: she comes up slower and slower, the wings open, she hangs there, looks down, goes over and shuts them; from there on it is `bomb_tips`.
Metres of her model, a metre of the game is 1.33 of them. She is a giant: slow to build, enormous when it comes, long to fade; no spin, and on the ground hands and feet that stand stay where they are."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, flight, standing as S, storm
from standing import A, TAILS, LINKS, STATES, MOMENTS, FLYING, sm, wander, breaths, shakes
from storm import strained, G_
N_ = S.N_; soft5 = S.soft5
N_['coiled'] = [34, 40, 34, 14, -14, -34, -42, -36, -24, -12, -4, 0]                           # drawn back between the shoulders in a flat S, the head almost on the ground in front of it: a high one hides the shoulders from whoever stands before her
N_['raised'] = [50, 60, 64, 62, 54, 42, 28, 14, 4, -2, -6, -8]                               # on her hind legs: up out of the breast, over and out at them
TAILS['post'] = [-54, -54, -44, -28, -13, -5, -1, 0, 1, 1, 1, 1, 0, 0, 0, 0]                  # she leans on it: steep down from the raised hips, and on along the ground
flight.LEGS['shot'] = (-72, -90, -95, 7, -10)                                                # stretched out behind her, the toes too
TAILS['flat'] = [-14, -19, -16, -9, -4, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]

# ---------------------------------------------------------------------------------------------- the charge
END = 14.0
PULLS, WOUND = (9.0, 10.5, 12.0), 13.4                                                      # she winds herself up in three pulls, each deeper than the one before; from WOUND on nothing moves but the tremble
SLIPS, CATCHES, SEES, GROWLS = .70, 1.00, 2.42, 2.70                                          # what strikes the ground strikes it on a beat of her heart: the hand that catches itself, the claws, both hands
BEATS, SECOND, QUICK = (*map(float, range(9)), *(9 + i / 2 for i in range(10))), .25, .17              # her heart as the music has it (out/dragon/rage/RAGE.md): a pair of thumps each second, .25 s apart, from 9.0 on each half second, .17 s apart, silence from 13.75. The glow goes by it as well
CLAWS = 4.00, 5.00                                                                          # the right hand's claws are in, the left one's
REARS, TOP_, ROARS, FALLS_, HANDS, STILL = 6.10, 7.20, (6.66, 8.32), 8.38, (8.98, 9.03), 13.75


def low(u, P=2.6):
    """How `strike_land` has left her at its second 1.9 to 2.1: everything she weighs has come down. Only where `rage_charge` begins, no clip of its own."""
    b = breaths(u, P, 1); return dict(high=2.50 + .01 * b, pitch=-6., roll=-1.5, yaw=0., side=0., ahead=.78, neck=N_['low'], mouth=(.1, 1.75, 8.3), look=(-20, 1, 4), jaw=9., lids=.8, breath=-1.2, tail=TAILS['down'], sway=.9, elbow_l=(1.2, 1.4, -.6), elbow_r=(1.2, 1.4, -.6), fan_l=(-4, 1.1), fan_r=(-4, 1.1))


FAR_L, FAR_R, CLOSE_L, CLOSE_R = (4.55, 4.20), (-4.40, 3.70), (3.60, 2.70), (-3.50, 2.30)       # where her hands strike as she comes down, and how far her claws plough back to her: under her elbows, which stand up beside her head
SET_L, SET_R = (2.00, -.80), (-2.00, -1.25)                                                  # her feet, set anew: wide, and under her
def crouch(u, P=1.2):
    """Wound up: her breast on the ground, her hips under her, the head low between her shoulders and straight at them, her wings straight up and stretched to the last finger like a bow, turned so that their skins stand behind her as two dark sails. Only muscles at their limit move."""
    w = lambda seed: wander(u, P, seed, (7, 9, 11)); o = 0 * u
    return dict(high=2.32 + .006 * w(3), pitch=7. + .10 * w(4), roll=.12 * w(5), yaw=0., side=0., ahead=-.62, neck=N_['coiled'], hand_l=(*CLOSE_L, 0.), hand_r=(*CLOSE_R, 0.), on_l=0., on_r=0., foot_l=(*SET_L, 0.), foot_r=(*SET_R, 0.), mouth=np.stack([.012 * w(6), .84 + .012 * w(7), 6.55 + o], 1), look=np.stack([-3 + .25 * w(8), .2 * w(9), .3 * w(10)], 1), jaw=2., throat=1.2, lids=.10, breath=4.0, hunch=4., tail=TAILS['prop'], sway=.4,
                tuck=0., lift=14. + .8 * w(11), twist=-1.2, force=1.4, sweep=8., splay=6., wind=.15)


STATES['rage_low'], STATES['rage_crouch'] = (low, 2.6), (crouch, 1.2); S.PRE['rage_crouch'] = 2


def heart(how, rise=.09, dies=.20):
    """What the beating heart does to one command: `how`: (second, how much) for a beat at that second. It strikes at once and lets go slowly, and the second thump comes on top of what is left of the first."""
    def f(T):
        out = 0 * T
        for b in BEATS:
            for at, part in ((b, 1.), (b + (SECOND if b < 9 else QUICK), .55)): u = np.maximum(T - at, 0); out += part * np.interp(b, *zip(*how)) * np.where(u < rise, sm(u / rise), np.exp(-(u - rise) / dies))
        return out
    return f


def both(*F): return lambda T: sum(np.asarray(f(T), float).reshape(len(T), -1) for f in F)


GROWS = lambda a, b, c=.25: [(0, 0), (.9, a), (3., a * 1.4), (6., b), (7., b * c), (8., b * c), (8.9, b * .8), (10., b * .5), (13.5, b * .45)]      # deeper each time; less while she stands up there and roars, and while everything in her is stretched
LINKS['rage_charge'] = ('rage_low', 'rage_crouch', END, dict(led=.24, force=[(0, 0), (10.20, 0), (10.55, .95), (11.95, 1.2), (12.48, 1.32), (WOUND, 'B'), (END, 'B')],
    # as her hands come off the ground the free edges go up a little first, or the finger tips would sink before the wings rise (further, and the two wings cut through each other over her back); then they turn outward and the skins stand towards whoever is before her
    twist=[(0, 0), (10.35, 0), (10.65, .4), (11.05, .05), (11.5, -.3), (11.95, -1.0), (12.48, -1.2), (WOUND, 'B'), (END, 'B')],
    foot_l=['way', (0, 1.45, -1.35, -1.), (9.44, 1.45, -1.35, 0.), (9.60, 1.75, -1.05, .55), (9.78, *SET_L, 0.), (9.88, *SET_L, -1.)], foot_r=['way', (0, -1.45, -1.95, -1.), (9.92, -1.45, -1.95, 0.), (10.08, -1.75, -1.60, .55), (10.26, *SET_R, 0.), (10.36, *SET_R, -1.)],
    muscle=dict(high=12., pitch=12.5, roll=8., ahead=8.5),
    # hurt: low, the slip goes through her, she hangs crooked on the hand that caught itself. Then she comes up a little, sinks into her shoulders, gathers, rises and falls
    high=[(0, 'A'), (.34, 2.66), (.70, 2.60), (.98, 2.42), (1.18, 2.52), (1.60, 2.86), (2.00, 2.58), (2.47, 2.80), (3.45, 2.80), (3.78, 2.92), (4.06, 2.54), (4.4, 2.72), (4.78, 2.96), (5.06, 2.56), (5.32, 2.90), (5.68, 3.12), (6.04, 2.50), (6.42, 3.40), (6.85, 5.15), (TOP_, 5.75), (7.7, 5.60), (8.18, 5.68), (8.42, 5.36), (8.70, 4.05), (9.01, 2.50), (9.22, 2.58), (9.86, 2.42), (10.48, 2.56), (10.86, 2.40), (11.95, 2.44), (12.36, 2.30), (WOUND, 'B'), (END, 'B')],
    pitch=[(0, 'A'), (.34, -4), (.70, -5), (.98, -8), (1.20, -5), (1.60, -1), (2.00, -4), (2.47, 0), (2.95, 0), (3.5, -1), (3.78, 0), (4.06, -4), (4.4, -3), (4.78, -1), (5.06, -5), (5.32, -2), (5.68, -3), (6.04, -6), (6.42, 14), (6.85, 45), (TOP_, 57), (7.7, 54), (8.18, 56), (8.42, 50), (8.70, 26), (9.01, -5), (9.22, -4), (9.90, 1), (10.48, 0), (10.90, 4), (11.95, 3.5), (12.40, 7), (WOUND, 'B'), (END, 'B')],
    roll=[(0, 'A'), (.40, 0), (SLIPS, 1), (.86, 8), (CATCHES, 12.5), (1.28, 6.5), (1.6, 5.5), (2.35, 4.5), (3.45, 4.5), (3.76, -5.5), (4.08, 5.5), (4.4, 2), (4.76, 6), (5.08, -5.5), (5.54, 7), (5.80, 7), (6.10, 0), (7.0, -2), (7.7, 2), (8.35, 0), (9.02, 1), (9.4, 0), (9.62, -3), (9.86, 1.5), (10.10, 3), (10.34, 0), (10.62, -1.5), (10.80, 0), (END, 'B')],
    yaw=[(0, 'A'), (SLIPS, 0), (CATCHES, 4), (1.6, 2.5), (2.35, 2), (3.4, 2), (4.0, 0), (5.1, 0), (5.54, 6), (5.80, 5.5), (6.10, 0), (6.9, 3), (7.6, -3), (8.35, 0), (END, 'B')], side=[(0, 'A'), (SLIPS, 0), (CATCHES, -.46), (1.6, -.32), (3.3, -.28), (3.76, .30), (4.08, -.12), (4.4, 0), (4.76, -.30), (5.08, .12), (5.54, -.26), (5.82, -.22), (6.12, 0), (8.9, 0), (9.60, -.22), (9.84, .05), (10.08, .22), (10.36, 0), (END, 'B')],
    ahead=[(0, 'A'), (.4, .70), (SLIPS, .72), (CATCHES, .98), (1.5, .72), (2.35, .55), (3.45, .56), (4.06, .72), (5.06, .66), (5.45, .42), (5.70, .30), (6.04, .05), (6.42, -.62), (6.85, -1.42), (TOP_, -1.68), (8.18, -1.62), (8.42, -1.40), (8.70, -.42), (9.01, .74), (9.20, .66), (9.92, .12), (10.48, .20), (10.95, -.22), (11.95, -.24), (12.42, -.52), (WOUND, 'B'), (END, 'B')],
    hunch=[(0, 0), (3.3, 0), (4.06, 5), (4.6, 4), (5.06, 8), (5.68, 15), (6.05, 13), (6.7, -4), (8.35, -4), (8.95, 0), (9.2, 6), (9.95, 9), (10.48, 5), (11.0, 14), (11.95, 11), (12.45, 6), (WOUND, 'B'), (END, 'B')],
    neck=[(0, 'A'), (.4, N_['low']), (1.3, N_['low']), (1.92, N_['low']), (SEES, N_['watch']), (3.38, N_['watch']), (3.85, N_['walk']), (4.6, N_['walk']), (5.4, N_['still']), (6.02, N_['drawn']), (6.5, N_['up']), (6.85, N_['raised']), (8.34, N_['raised']), (9.0, N_['stand']), (9.34, N_['low']), (10.45, N_['low']), (11.10, N_['coiled']), (WOUND, 'B'), (END, 'B')], unroll=[(8.44, 8.90)],
    # the head hangs, is thrown down by the slip, hangs again; comes up slowly and stays: she has found them. Then it sinks and is drawn back, and never leaves them
    mouth=[(0, 'A'), (.36, .15, 1.95, 8.2), (.68, .1, 1.62, 8.3), (.97, -.85, .95, 8.75), (1.22, -.7, 1.5, 8.45), (1.60, -.3, 1.52, 8.35), (1.96, -.2, 1.45, 8.35), (SEES + .08, 0, 3.45, 7.7), (2.72, 0, 3.45, 7.70), (3.42, 0, 3.20, 7.74), (3.82, .45, 2.62, 8.18), (4.10, -.15, 1.85, 8.55), (4.45, -.1, 2.15, 8.35), (4.78, -.45, 2.4, 8.1), (5.10, .2, 1.8, 8.3), (5.56, 1.75, 2.85, 7.35), (5.80, 1.50, 2.95, 7.0), (6.06, .15, 2.45, 6.4), (6.42, 0, 5.1, 6.0), (6.66, 0, 7.9, 5.1), (6.92, .3, 9.4, 5.5), (7.26, .5, 8.8, 6.2), (7.75, -.6, 8.4, 6.4), (8.18, 0, 8.5, 6.3), (8.42, 0, 7.9, 6.4), (8.74, 0, 4.9, 7.5), (9.03, 0, 1.8, 8.1), (9.20, 0, 1.75, 8.1), (9.95, 0, 1.22, 7.75), (10.46, .1, 1.40, 7.75), (10.98, 0, 1.02, 7.05), (11.95, 0, 1.06, 7.05), (12.44, 0, .84, 6.62), (WOUND, 'B'), (END, 'B')],
    look=[(0, 'A'), (.36, -22, 2, 3), (.68, -24, 2, 2), (.97, -30, -5, 12), (1.24, -22, -5, 8), (1.55, -20, -4, 5), (1.96, -26, -2, 4), (SEES + .08, -13, 0, 6), (2.72, -13, 0, 6), (3.42, -11.5, 0, 6), (3.82, -9, -3, -6), (4.10, -11, 1, 5), (4.45, -8, 0, 0), (4.78, -8, 3, 7), (5.10, -10, 0, -4), (5.56, 4, 27, 24), (5.80, 1, 23, 20), (6.06, -10, 2, 2), (6.42, 6, 0, 0), (6.68, 34, 0, 0), (6.92, 24, 5, 4), (7.26, -4, 7, 4), (7.75, -9, -9, -5), (8.18, -6, -3, -2), (8.44, -8, 0, 0), (9.03, -18, 0, 0), (9.35, -10, 0, 0), (10.46, -8, 0, 0), (11.0, -4, 0, 0), (WOUND, 'B'), (END, 'B')],
    # the breath of the landing, a second one with smoke, then hardly any; the growl; the roar
    jaw=[(0, 'A'), (.16, 19), (.55, 15), (.85, 8), (1.0, 20), (1.30, 11), (1.45, 9), (1.72, 22), (2.10, 13), (SEES + .1, 4), (GROWLS, 4), (3.2, 9), (3.9, 11), (4.05, 17), (4.6, 11), (5.04, 20), (5.50, 28), (5.82, 20), (6.08, 9), (6.42, 12), (ROARS[0] - .02, 18), (ROARS[0] + .18, 47), (7.4, 44), (8.14, 46), (8.38, 22), (8.64, 9), (8.98, 4), (9.14, 9), (9.5, 3), (10.45, 4), (10.72, 14), (11.3, 6), (11.95, 6), (12.22, 17), (12.9, 6), (WOUND, 'B'), (END, 'B')],
    throat=[(0, 0), (GROWLS, 0), (3.2, .5), (4.6, .8), (5.9, 1.3), (6.45, 1.7), (6.8, .9), (8.2, .8), (8.6, .1), (9.5, .2), (10.5, .4), (11.0, .9), (11.95, .7), (12.5, 1.3), (WOUND, 'B'), (END, 'B')], lids=[(0, 'A'), (.30, .55), (.80, .5), (.95, .95), (1.2, .8), (1.85, .75), (2.12, .55), (2.36, .06), (2.90, .04), (3.4, .26), (5.1, .22), (5.30, .95), (5.55, .8), (5.80, .1), (6.5, .05), (6.8, .45), (8.2, .4), (8.45, .1), (8.98, .9), (9.16, .1), (9.4, .05), (10.52, .05), (10.68, .5), (11.0, .1), (12.02, .1), (12.2, .6), (12.55, .1), (END, 'B')],
    breath=[(0, 'A'), (.10, -1.4), (.62, 1.6), (.96, -.8), (1.18, .2), (1.60, 4.6), (2.02, -1.6), (2.52, .2), (3.0, 2.0), (3.45, .2), (5.6, 1.2), (6.4, 3.6), (6.62, 3.4), (8.3, -1.6), (8.9, -.6), (9.4, 1.), (10.4, .2), (10.95, 2.4), (11.9, 1.4), (12.5, 4.0), (WOUND, 'B'), (END, 'B')],
    tail=[(0, 'A'), (.5, TAILS['rest']), (.98, TAILS['whip']), (1.4, TAILS['slack']), (2.8, TAILS['slack']), (4.0, TAILS['down']), (4.9, TAILS['lash']), (5.7, TAILS['lash']), (6.15, TAILS['down']), (6.8, TAILS['post']), (8.34, TAILS['post']), (9.0, TAILS['high']), (9.38, TAILS['down']), (10.45, TAILS['down']), (11.0, TAILS['prop']), (12.0, TAILS['prop']), (WOUND, 'B'), (END, 'B')], sway=[(0, 'A'), (.7, .6), (1.02, -2.4), (1.6, .4), (2.4, .2), (3.4, .3), (4.3, -2.6), (5.0, 4.2), (5.55, -4.4), (6.2, .5), (7.2, -.8), (8.2, .8), (9.0, -.6), (10.0, 1.2), (11.0, -.6), (END, 'B')],
    hand_l=['way', (0, 4.75, 4.25, -1.), (4.52, 4.75, 4.25, -.3), (4.70, 4.9, 4.1, .70), (4.87, 4.82, 4.25, .52), (CLAWS[1], 4.75, 4.25, 0.), (5.10, 4.75, 4.25, -1.), (6.08, 4.75, 4.25, -.3), (6.28, 5.3, 4.0, .9), (6.80, 7.5, 3.1, 5.3), (8.14, 7.5, 3.1, 5.3), (8.60, 6.4, 4.0, 3.3), (HANDS[0], *FAR_L, 0.), (9.10, *FAR_L, -.4), (9.98, *CLOSE_L, -.4), (10.10, *CLOSE_L, -1.), (10.54, *CLOSE_L, 0.), (10.74, 4.7, 2.4, 1.2), (11.05, 5.8, 1.2, 4.0)],
    hand_r=['way', (0, -4.60, 3.70, -1.), (SLIPS - .02, -4.60, 3.70, 0.), (.78, -4.78, 3.92, 0.), (.89, -5.45, 4.66, 0.), (CATCHES, -5.78, 4.98, 0.), (1.14, -5.84, 5.04, -.4), (1.4, -5.84, 5.04, -1.), (3.50, -5.84, 5.04, -.3), (3.69, -5.45, 4.5, .80), (3.87, -4.8, 3.85, .56), (CLAWS[0], -4.60, 3.70, 0.), (4.10, -4.60, 3.70, -1.), (6.13, -4.60, 3.70, -.3), (6.33, -5.1, 3.5, .9), (6.85, -7.3, 2.7, 5.3), (8.17, -7.3, 2.7, 5.3), (8.64, -6.2, 3.5, 3.3), (HANDS[1], *FAR_R, 0.), (9.17, *FAR_R, -.4), (10.12, *CLOSE_R, -.4), (10.24, *CLOSE_R, -1.), (10.60, *CLOSE_R, 0.), (10.80, -4.6, 2.0, 1.2), (11.11, -5.7, .9, 4.0)],
    on_l=[(0, 1), (6.12, 1), (6.52, 0), (8.06, 0), (8.94, 1), (10.56, 1), (11.02, 0), (END, 0)], on_r=[(0, 1), (6.17, 1), (6.57, 0), (8.10, 0), (8.99, 1), (10.62, 1), (11.08, 0), (END, 0)],
    elbow_l=[(0, 'A'), (.5, 1.0, 1.5, -.6), (2.4, .8, 1.6, -.55), (5.1, 1.0, 1.5, -.6), (5.9, 1.15, 1.6, -.6), (6.3, .8, 1.8, -.5), (8.9, 1.1, 1.7, -.5), (9.3, 1.1, 1.9, -.4), (10.2, 1.0, 2.8, 0.), (END, 1.0, 2.8, 0.)], elbow_r=[(0, 'A'), (.6, 1.0, 1.5, -.6), (CATCHES, .5, 1.9, -.4), (1.5, .8, 1.7, -.5), (3.6, .8, 1.7, -.5), (4.1, 1.0, 1.5, -.6), (5.9, 1.15, 1.6, -.6), (6.3, .8, 1.8, -.5), (8.95, 1.1, 1.7, -.5), (9.34, 1.1, 1.9, -.4), (10.3, 1.0, 2.8, 0.), (END, 1.0, 2.8, 0.)],
    tuck=[(0, 'A'), (6.05, 1.5), (6.66, .14), (6.95, 0), (8.0, .05), (8.45, .55), (8.90, 1.45), (9.3, 1.6), (10.20, 1.5), (10.60, .42), (10.92, .40), (11.2, .34), (11.95, .18), (12.46, .04), (WOUND, 'B'), (END, 'B')], lift=[(0, 0), (6.05, 0), (6.30, 8), (6.82, 42), (7.45, 31), (8.1, 38), (8.45, 26), (8.90, 2), (9.25, 0), (10.10, 0), (10.45, 27), (10.85, 3), (11.4, 14), (11.95, 20), (12.48, 14), (WOUND, 'B'), (END, 'B')], sweep=[(0, 0), (6.2, 0), (6.8, 12), (8.05, 13), (8.7, 0), (10.6, 0), (11.3, 6), (WOUND, 'B'), (END, 'B')], splay=[(0, 0), (6.2, 0), (7.0, 5), (8.05, 5), (8.7, 0), (10.6, 0), (11.0, 2), (12.5, 5), (WOUND, 'B'), (END, 'B')],
    fan_l=[(0, 'A'), (.4, 5, 1.2), (.98, -4, 1.1), (1.5, 8, 1.25), (2.3, 3, 1.15), (3.4, 3, 1.15), (4.3, 9, 1.25), (4.72, 18, 1.4), (5.02, 6, 1.25), (5.65, 27, 1.7), (6.05, 12, 1.5), (9.0, 2, 1.1), (9.2, 8, 1.3), (9.5, 10, 1.3), (10.2, 22, 1.6), (END, 22, 1.6)], fan_r=[(0, 'A'), (.4, 5, 1.2), (.86, 14, 1.4), (1.04, -8, 1.1), (1.5, 7, 1.25), (2.3, 1, 1.15), (3.4, 1, 1.15), (3.72, 14, 1.4), (4.02, 2, 1.2), (4.7, 12, 1.3), (5.65, 27, 1.7), (6.08, 12, 1.5), (9.05, 2, 1.1), (9.25, 8, 1.3), (9.55, 10, 1.3), (10.25, 22, 1.6), (END, 22, 1.6)],
    heel_l=[(0, 0), (6.0, 0), (6.9, 12), (8.2, 12), (8.9, 0), (END, 0)], heel_r=[(0, 0), (6.0, 0), (6.9, 14), (8.2, 14), (8.9, 0), (END, 0)], stamps=[(CATCHES, -1, 1.0), (CLAWS[0], -1, 1.1), (CLAWS[1], 1, 1.1), (HANDS[0], 1, 1.7), (HANDS[1], -1, 1.7), (9.78, 0, .5), (10.26, 0, .5), (12.0, 0, .4)],
    plus=dict(high=both(heart(GROWS(.06, .26)), lambda T: .012 * tremble(T, 3)), pitch=both(heart(GROWS(.5, 2.4)), lambda T: .35 * tremble(T, 4)), roll=lambda T: .5 * tremble(T, 5), breath=heart(GROWS(1.1, 3.2)), throat=heart(GROWS(.1, .5)), hunch=heart(GROWS(1., 3.)),
              fan_l=both(lambda T: np.c_[heart(GROWS(2.5, 10.))(T), 0 * T], lambda T: np.c_[1.6 * tremble(T, 6), 0 * T]), fan_r=both(lambda T: np.c_[heart(GROWS(2.5, 10.))(T), 0 * T], lambda T: np.c_[1.6 * tremble(T, 7), 0 * T]),
              look=both(lambda T: np.c_[heart(GROWS(.7, 2.6))(T), 0 * T, 0 * T], shakes(3.6, 6.1, (.7, .6, 1.1), 21), shakes(ROARS[0], 8.3, (1.2, 1.2, 1.7), 41)), mouth=both(lambda T: np.c_[0 * T, heart(GROWS(.04, .16))(T), 0 * T], shakes(ROARS[0], 8.3, (.06, .06, .04), 42)), lift=both(shakes(6.9, 8.2, (1.8,), 43), lambda T: .55 * tremble(T, 6) * sm((T - 11.) / .5)), jaw=both(shakes(GROWLS, 6.2, (1.3,), 45), shakes(ROARS[0] + .1, 8.25, (2.4,), 44)))))


def tremble(T, seed):
    """Muscles at their limit: nothing until the claws are in, most of all just before she rises, and all that is left of her movement in the crouch."""
    return sum(np.sin(2 * np.pi * h * T + p) for h, p in zip((7.3, 9.1, 11.7), np.random.default_rng(seed).uniform(0, 6.28, 3))) / 1.7 * np.interp(T, (3.9, 4.4, 5.9, 6.2, 6.6, 9.0, 9.6, 10.4, 10.9, 11.9, 12.5, 13.4, 14.), (0, .5, 1., .8, 0, 0, .35, .25, .7, .6, 1.2, 1.5, 1.5))


MOMENTS['rage_charge'] = dict(breathes=[.10, 1.60], handSlips=[SLIPS, CATCHES], looksUp=[1.96], seesThem=[SEES], growls=[[GROWLS, 6.05]], beats=list(BEATS), clawsIn=list(CLAWS), rightHandStrikes=[CATCHES, CLAWS[0], HANDS[1]], leftHandStrikes=[CLAWS[1], HANDS[0]], rearsUp=[REARS], handsLeave=[6.15, 10.56], wingsOpen=[7.0], drawsBreath=[[6.05, ROARS[0]]], screams=[list(ROARS)], falls=[FALLS_], handsStrike=[HANDS[0]],
                               breastSinks=[9.12], pulls=list(PULLS), ploughs=[[9.12, 10.1]], leftFootStrikes=[9.78], rightFootStrikes=[10.26], wingsRise=[[10.56, 12.5]], wound=[WOUND], still=[STILL], canLeave=[END])

# ---------------------------------------------------------------------------------------------- the same charge when two chains hold her: out of `chained_lies`, and from FREE_ on it is `rage_charge`, picture by picture
HEAVE, SLAM, JOINS, FREE_, TEARS = .98, 1.42, 5.30, 6.05, (6.40, 6.70)                         # one heave, the iron throws her back; she begins to be in the other clip; she is; the chains burst: the one across her wing, as the wings fly open, then the one across her neck, on the roar (`chainsBurst` in the table: wing, neck)


def bound_charge(side):
    """`rage_charge`, its first five seconds told anew: she heaves once more and is thrown back; opens her eyes and lifts her head off the ground, she has found them; growls, draws her feet under her, rolls over onto her breast with the iron across her back, the right hand's claws go in, then the left one's: on the same beats. Written for her lying on her left side; `side` 'right': the same with left and right changed over, until it comes into `rage_charge`, which is the one clip for both."""
    whole = LINKS['rage_charge'][3]; K = whole if side == 'left' else S.other(LINKS['rage_charge'])[3]; out = dict(K); rest = lambda k, after: [q for q in K[k] if not isinstance(q, str) and q[0] > after + .04]
    def anew(k, *keys): out[k] = [(0, 'A'), *keys, *rest(k, keys[-1][0])] if k in K else [(0, 'A'), *keys, (END, 'B')]
    n_, s_ = N_['bound'], N_['strains']; half = [(a + b) / 2 for a, b in zip(n_, s_)]
    anew('sunk', (2.70, 1.), (3.10, .75), (3.30, .70), (3.88, 0.)); anew('curl', (.5, 5), (HEAVE, 11), (SLAM, 3), (2.6, 4), (3.08, 9), (3.30, 9), (4.1, 0))
    anew('high', (.45, 1.90), (HEAVE, 2.30), (SLAM, 1.84), (1.9, 1.90), (2.55, 2.02), (2.72, 1.98), (3.06, 2.26), (3.28, 2.20), (3.60, 2.50), (3.84, 2.74), (4.06, 2.50), (4.4, 2.66))
    anew('roll', (.45, -63), (HEAVE, -46), (SLAM, -64), (1.9, -62), (2.55, -57), (2.70, -58), (3.04, -41), (3.26, -43), (3.56, -24), (3.84, -8), (4.10, 1), (4.42, -4), (4.76, 5))      # with the growl she turns over; the iron stops her once; then she has it off the ground and lifts it with her
    anew('pitch', (.45, -5.5), (HEAVE, 3), (SLAM, -6.5), (1.9, -5), (2.55, -2), (3.04, 3), (3.26, 1), (3.55, -1), (3.80, 0), (4.06, -4)); anew('yaw', (.5, 0), (HEAVE, 3), (SLAM, -1), (2.5, 1), (3.2, -2), (3.8, 3), (4.4, 0))
    anew('side', (.45, .30), (HEAVE, .42), (SLAM, .26), (2.9, .30), (3.45, .10), (3.85, -.18), (4.2, -.08)); anew('ahead', (.45, .55), (HEAVE, .70), (SLAM, .50), (2.9, .52), (3.5, .62), (4.06, .72)); anew('hunch', (.5, 0), (HEAVE, 5), (SLAM, 0), (2.9, 0), (3.5, 6), (4.06, 5))
    out['neck'] = [(0, 'A'), (.45, n_), (HEAVE, s_), (SLAM, n_), (1.95, n_), (2.55, half), (3.05, half), (3.85, N_['walk']), *rest('neck', 3.85)]
    out['mouth'] = [(0, 'A'), (.45, .65, .40, 8.7), (HEAVE - .04, -.25, 2.35, 7.75), (1.12, -.18, 2.12, 7.92), (SLAM + .08, .75, .40, 8.75), (1.96, .7, .42, 8.72), (SEES + .08, .25, 1.55, 8.35), (2.72, .2, 1.50, 8.32), (3.06, .1, 2.25, 8.05), (3.28, .2, 2.05, 8.15), (3.58, .35, 2.35, 8.2), (3.82, .35, 2.50, 8.25), *rest('mouth', 4.0)]
    out['look'] = [(0, 'A'), (.45, -5, -4, -59), (HEAVE - .04, 14, -14, -26), (1.12, 10, -10, -30), (SLAM + .12, -8, -2, -60), (1.96, -5, -3, -58), (SEES + .08, -4, -4, -30), (2.72, -5, -4, -30), (3.06, -2, -6, -20), (3.28, -5, -5, -22), (3.58, -7, -5, -13), (3.82, -8, -4, -7), *rest('look', 4.0)]
    out['jaw'] = [(0, 'A'), (.40, 6), (.72, 14), (HEAVE, 36), (1.20, 28), (SLAM, 9), (1.72, 22), (2.10, 13), *rest('jaw', 2.3)]; out['throat'] = [(0, 'A'), (.45, .2), (HEAVE, .7), (SLAM, .1), (GROWLS, .1), *rest('throat', 3.0)]
    out['lids'] = [(0, 'A'), (.45, .3), (.70, .9), (HEAVE, .5), (SLAM - .04, .95), (1.85, .9), (2.12, .6), *rest('lids', 2.2)]; out['breath'] = [(0, 'A'), (.45, 2.6), (HEAVE, -.6), (SLAM, .2), (1.66, 4.2), *rest('breath', 1.9)]
    out['tail'] = [(0, 'A'), (.5, TAILS['bound']), (3.0, TAILS['bound']), (4.0, TAILS['down']), *rest('tail', 4.2)]; out['sway'] = [(0, 'A'), (.5, 1.), (HEAVE, 3.6), (SLAM + .1, .6), (2.4, 1.), (3.1, 1.), (3.6, -2.8), (4.3, -2.6), *rest('sway', 4.4)]
    # her feet lie to her right, one on the other: the upper one stands first, her hips come up, then the lower one slips through under her. Where they stand is where `rage_charge` has them
    (lx, lz), (ux, uz) = K['foot_l'][1][1:3], K['foot_r'][1][1:3]; (dx, dz), (hx, hz) = ([q for q in K[k][1:] if q[0] < 5.2][-1][1:3] for k in ('hand_l', 'hand_r'))
    out['foot_l'] = ['way', (0, -2.30, -2.30, .05), (.5, -2.30, -2.30, .05), (HEAVE, -2.45, -2.50, .05), (SLAM, -2.30, -2.30, .05), (3.46, -2.30, -2.30, .05), (3.68, -1.9, -1.45, .22), (3.86, -.9, -.95, .30), (4.02, .4, -1.0, .26), (4.16, lx - .17, lz + .07, .12), (4.26, lx, lz, 0.), (4.38, lx, lz, -1.), *K['foot_l'][2:]]
    out['foot_r'] = ['way', (0, -2.50, -.90, 1.0), (.5, -2.50, -.90, 1.0), (HEAVE, -2.75, -1.1, 1.15), (SLAM, -2.50, -.90, .95), (2.75, -2.50, -.90, 1.0), (3.10, -2.55, -1.1, 1.15), (3.42, -2.3, -1.3, 1.0), (3.66, ux - .30, uz + .25, .6), (3.86, ux, uz, 0.), (3.98, ux, uz, -1.), *K['foot_r'][2:]]
    # her wings: the right one, drawn down across her, keeps to the ground while she rolls towards it, its hand comes forward and in; the left one lies spread on the ground and is dragged in under her
    out['hand_r'] = ['way', (0, -7.30, 1.20, 0.), (3.24, -7.30, 1.20, 0.), (3.48, -6.7, 2.4, .55), (3.72, -5.4, 3.55, .85), (3.88, hx - .2, hz + .10, .55), (CLAWS[0], hx, hz, 0.), (4.10, hx, hz, -1.), *[q for q in K['hand_r'][1:] if q[0] > 5.2]]; out['hand_l'] = ['way', (0, 7.30, 3.40, 0.), (4.05, 7.20, 3.45, 0.), (4.42, 6.6, 3.8, .55), (4.72, dx + .55, dz - .10, 1.10), (4.87, dx + .11, dz, .60), (CLAWS[1], dx, dz, 0.), (5.10, dx, dz, -1.), *[q for q in K['hand_l'][1:] if q[0] > 5.2]]
    out['on_r'] = [(0, 0), (3.16, 0), (3.88, 1), *rest('on_r', 4)]; out['on_l'] = [(0, 0), (4.02, 0), (4.80, 1), *rest('on_l', 5)]; out['raise_r'] = [(0, 'A'), (.45, -83), (HEAVE, -56), (SLAM, -84), (2.70, -80), (3.04, -64), (3.26, -66), (3.56, -50), (3.84, -30), (4.1, 0), (END, 'B')]; out['raise_l'] = [(0, 'A'), (.45, 39), (HEAVE, 23), (SLAM, 40), (2.55, 33), (2.70, 34), (3.04, 17), (3.26, 19), (3.56, 0), (3.84, -14), (4.2, -22), (4.75, -10), (5.0, 0), (END, 'B')]
    out['back_r'] = [(0, 'A'), (.5, 10), (HEAVE, 18), (SLAM, 9), (3.0, 10), (3.9, 0), (END, 'B')]; out['back_l'] = [(0, 'A'), (.5, 16), (HEAVE, 10), (SLAM, 17), (3.2, 16), (4.6, 0), (END, 'B')]; out['tuck'] = [(0, 'A'), (.5, .70), (HEAVE, .60), (SLAM, .72), (3.1, .70), (4.7, 1.5), (5.3, 1.6), *rest('tuck', 5.9)]
    out['twist'] = [(0, 'A'), (3.0, .05), (4.0, 0), *rest('twist', 9.)]; out['splay'] = [(0, 'A'), (3.0, 3), (4.5, 0), *rest('splay', 6.)]; out['elbow_l'] = [(0, 'A'), (3.4, .8, 1.6, -.5), *rest('elbow_l', 4.9)]; out['elbow_r'] = [(0, 'A'), (3.3, .8, 1.7, -.5), *rest('elbow_r', 3.9)]
    out['fan_l'] = [(0, 'A'), (4.0, 3, 1.15), *rest('fan_l', 4.2)]; out['fan_r'] = [(0, 'A'), (3.2, 3, 1.15), *rest('fan_r', 3.6)]; out['wind'] = [(0, 'A'), (4.0, 1.), (12.0, 1.), (WOUND, 'B'), (END, 'B')] if 'wind' not in K else K['wind']
    out['stamps'] = [(SLAM, 0, .9), (CLAWS[0], -1, 1.1), (CLAWS[1], 1, 1.1), *(q for q in K['stamps'] if q[0] > 5.2)]; out['firm'] = 1
    if side == 'right': out = S.other(('', '', END, out))[3]
    out['plus'] = whole['plus']; return out


BOUND = 'rage_charge_bound_left', 'rage_charge_bound_right'
def bind():
    """Only where chained.py's pose is wanted: it brings pictures of its own along."""
    import sides
    sides.lying()
    for n in BOUND: side = n.rsplit('_', 1)[1]; LINKS[n] = (f'chained_lies_{side}', 'rage_crouch', END, bound_charge(side))


def joined(W, name, into='rage_charge', JOINS=JOINS, FREE_=FREE_):
    """From JOINS on she comes into `rage_charge`, from FREE_ on every picture is that clip's, to the last bit: what follows it follows this one as well."""
    a, b = (dict(np.load(f'{W}/{n}.npz')) for n in (name, into)); n = min(len(a['Q']), len(b['Q'])); t = np.arange(n) / S.FPS; w = sm((t - JOINS) / (FREE_ - JOINS))[:, None, None]; far = np.degrees(2 * np.arccos(np.clip(np.abs((a['Q'][:n].astype(float) * b['Q'][:n]).sum(-1)), 0, 1)))
    Q = clips.still(clips.slerp(a['Q'][:n].astype(float), b['Q'][:n].astype(float), w)); X = a['X'][:n] * (1 - w) + b['X'][:n] * w; k = w[:, 0, 0] >= 1; Q[k], X[k] = b['Q'][:n][k], b['X'][:n][k]; np.savez(f'{W}/{name}.npz', Q=Q.astype('f4'), X=X.astype('f4'), next=b['next'], loop=b['loop'])
    for x in (JOINS, (JOINS + FREE_) / 2, FREE_): i = round(x * S.FPS); print(f'  {x:.2f} s: {far[i].max():.1f} degrees from {into} ({S.r.names[int(far[i].argmax())]})')


MOMENTS['rage_charge_bound_left'] = {**{k: v for k, v in MOMENTS['rage_charge'].items() if k != 'handSlips'}, **dict(heaves=[HEAVE], thrownBack=[SLAM], breathes=[1.60], rightHandStrikes=[CLAWS[0], HANDS[1]], leftHandStrikes=[CLAWS[1], HANDS[0]], leftFootStrikes=[4.26, 9.78], rightFootStrikes=[3.86, 10.26], breastSinks=[SLAM, 9.12], chainsBurst=list(TEARS))}
MOMENTS['rage_charge_bound_right'] = {**{k.replace('left', 'RIGHT').replace('right', 'left').replace('RIGHT', 'right'): v for k, v in MOMENTS['rage_charge_bound_left'].items()}, **{k: [t for t in MOMENTS['rage_charge_bound_left'][o] if t < 5.2] + [t for t in MOMENTS['rage_charge'][k] if t > 5.2] for k, o in (('rightHandStrikes', 'leftHandStrikes'), ('leftHandStrikes', 'rightHandStrikes'), ('rightFootStrikes', 'leftFootStrikes'), ('leftFootStrikes', 'rightFootStrikes'))}}

# ---------------------------------------------------------------------------------------------- the launch, in two strokes and then the rocket: one curve from the ground to the top
LEAVES, UP, TOP_AT, SEES_AT = .42, 3.6, 4.9, 4.65                                            # her feet are off the ground; `rage_launch` ends; she stands still, 240 m up (-7.1); she begins to tip over (-7.35)
SPEED = [(.10, 0), (.26, 3.5), (LEAVES, 10.), (.60, 15.), (.80, 13.5), (1.05, 7.), (1.28, 3.2), (1.44, 4.), (1.62, 14.), (1.85, 42.), (2.15, 82.), (2.5, 118.), (2.85, 134.), (3.2, 120.), (3.55, 84.), (3.9, 48.), (4.25, 21.), (4.6, 5.), (TOP_AT, 0)]      # metres of the game a second
def _course():
    t = np.arange(0, 6.001, .002); v = np.interp(t, *zip(*SPEED)); g = np.exp(-.5 * (np.arange(-150, 151) * .002 / .075) ** 2); v = np.convolve(np.pad(v, 150, 'edge'), g / g.sum(), 'valid'); low_ = np.cumsum(v * np.interp(t, (1.44, 2.5), (1, 0))) * .002; fast = np.cumsum(v * np.interp(t, (1.44, 2.5), (0, 1))) * .002
    k = (240. - low_[-1]) / fast[-1]; w = np.interp(t, (1.44, 2.5), (1, k)); v = v * w; return t, np.cumsum(v) * .002, v      # the fast part is stretched until she comes out at 240 m
T_, H_, V_ = _course()
def height(t): return np.interp(np.asarray(t, float), T_, H_)                                # metres of the game over the ground, seconds from -12 on
def speed(t): return np.interp(np.asarray(t, float), T_, V_)
def nose_goes(t):
    """How the mod turns her nose, seconds from -12 on, all the way to the fall: not before her feet are off the ground (till then her own legs do it), half up with the first stroke, straight up with the second; down to the 40 degrees she hangs at, and over."""
    t = np.asarray(t, float); up_ = 56. * soft5((t - LEAVES) / .75) + 32. * soft5((t - 1.36) / .90) - 48. * soft5((t - 3.30) / 1.25); return np.where(t < SEES_AT, up_, storm.nose_of(t - SEES_AT + storm.SEES))
def steep(t): return S.path(np.asarray(t, float), [(-.1, 7.), (.05, 6.), (.15, 11.), (.28, 32.), (LEAVES, 54.), (.65, 63.), (.95, 60.), (1.25, 57.), (1.5, 62.), (1.85, 80.), (2.25, 88.), (3.3, 88.)], .02)      # how her trunk lies in the world
def launched(T): return np.stack([height(T) / G_, 0 * T], 1), nose_goes(T)


t_ = np.r_[np.arange(.02, 2.5, .03)]; L = LEAVES
TAILS['peel'], TAILS['peeled'], TAILS['hangs'] = [-62, -68, -68, -62, -48, -32, -18, -8, -3, 0, 0, 0, 0, 0, 0, 0], [-66, -74, -78, -80, -80, -78, -72, -62, -50, -38, -26, -16, -8, -3, 0, 0], [-58, -66, -72, -77, -80, -82, -83, -84, -84, -84, -83, -82, -80, -78, -76, -74]      # it comes off the ground from its root on, the end slides after it and is last
LINKS['rage_launch'] = ('rage_crouch', 'bomb', UP, dict(carried=launched, follow=1., muscle=dict(high=40., pitch=42., ahead=30., roll=14.), led=.45,
    air=[(0, 0), (L - .05, 0), (L + .25, 1), (UP, 1)], pitch=[(0, 'A')] + [(float(t), float(steep(np.array([t]))[0] - nose_goes(t))) for t in t_] + [(UP, 'B')],
    high=[(0, 'A'), (.07, 2.28), (.15, 2.42), (.28, 3.40), (L, 4.30), (.60, 4.42), (1.1, 4.30), (1.6, 'B'), (UP, 'B')], ahead=[(0, 'A'), (.07, -.64), (.15, -.70), (.28, -.80), (L, -.62), (.8, -.35), (1.5, -.1), (2.1, 'B'), (UP, 'B')], roll=[(0, 'A'), (UP, 0)], yaw=[(0, 'A'), (UP, 0)], side=[(0, 'A'), (UP, 0)], hunch=[(0, 'A'), (.12, 7), (.32, -7), (.7, -2), (1.3, 5), (1.75, -4), (2.3, 0), (UP, 0)],
    # her wings stand at the top of a stroke: down with everything she has, up again slowly while she hangs there, down once more, and shut
    rate=[(0, 0), (.03, 0), (.12, 1.40), (.50, 1.40), (.64, .40), (1.32, .40), (1.44, 1.30), (1.84, 1.30), (1.96, 0), (UP, 0)], force=[(0, 'A'), (.18, 1.60), (.55, 1.45), (1.30, 1.45), (1.50, 1.70), (1.78, 1.45), (1.95, .6), (2.12, 0), (UP, 0)], lift=[(0, 'A'), (.10, 15), (.38, 0), (.8, 0), (1.40, 16), (1.72, 0), (UP, 0)], sweep=[(0, 'A'), (.35, 0), (1.66, 0), (1.92, -60), (2.25, -30), (2.55, 0), (UP, 0)], twist=[(0, 'A'), (.05, -1.15), (.32, 0), (UP, 0)], early=[(0, 'A'), (1.6, 0), (1.8, .06), (2.3, .06), (2.6, 0), (UP, 'B')], splay=[(0, 'A'), (.4, 2), (1.9, 0), (UP, 0)],
    tuck=[(0, 'A'), (1.80, .02), (2.22, 1.70), (2.44, 'B'), (UP, 'B')], close=[(0, 0), (1.70, 0), (2.02, 'B'), (UP, 'B')], hold=[(L, 'climb', .45), (.98, 'hover', .50), (1.62, 'dive', .55)], legs=[(L, 'shot', .22), (.66, 'trail', .42), (1.04, 'hang', .46), (1.56, 'shot', .45), (UP - .4, 'tuck', .7)],
    buffet=[(0, 0), (1.6, 0), (2.4, 1.0), (UP, 'B')], g=[(0, 1), (.12, 1.6), (.35, 3.2), (.7, 1.2), (1.2, .6), (1.6, 3.), (2.0, 2.), (UP, 'B')], speed=[(0, 'A'), (.5, 10), (1.3, 6), (2.0, 40), (UP, 'B')], wind=[(0, 'A'), (L, 1.), (1.8, 1.4), (UP, 'B')],
    gn=[(0, 1), (.18, 1), (.62, 0), (UP, 0)], gt=[(0, 1), (.72, 1), (1.10, 0), (UP, 0)], gf=[(0, 1), (L + .01, 1), (L + .20, 0), (UP, 0)], on_l=[(0, 0), (UP, 0)], on_r=[(0, 0), (UP, 0)], heel_l=[(0, 0), (.2, 4), (L, 34), (UP, 0)], heel_r=[(0, 0), (.2, 4), (L, 34), (UP, 0)],
    foot_l=['way', (0, *SET_L, -1.), (L, *SET_L, 0.), (L + .06, 1.95, -.85, .8), (L + .16, 1.8, -.95, 2.6), (L + .3, 1.6, -1.1, 5.)], foot_r=['way', (0, *SET_R, -1.), (L - .02, *SET_R, 0.), (L + .04, -1.95, -1.25, .8), (L + .14, -1.8, -1.3, 2.6), (L + .3, -1.6, -1.3, 5.)],
    neck=[(0, 'A'), (.08, N_['coiled']), (.36, N_['up']), (UP, N_['up'])], mouth=[(0, 'A'), (.08, 0, 1.0, 6.6), (.18, 0, 2.6, 7.6), (.30, 0, 6.2, 6.6), (L, 0, 9.6, 5.0), (.62, 0, 14., 4.0), (UP, 0, 30., 0.)], look=[(0, 'A'), (.12, 4, 0, 0), (.26, 30, 0, 0), (L, 48, 0, 0), (.8, 56, 0, 0), (UP, 80, 0, 0)],
    jaw=[(0, 'A'), (.10, 5), (.28, 34), (.70, 30), (1.0, 12), (1.36, 10), (1.60, 40), (2.4, 42), (3.2, 26), (UP, 'B')], throat=[(0, 'A'), (.3, .8), (1.2, .6), (1.6, 1.2), (2.6, .8), (UP, 'B')], lids=[(0, 'A'), (.2, .3), (UP, 0)], breath=[(0, 'A'), (.35, -.8), (1.25, 2.6), (1.7, -.6), (UP, 0)],
    tail=[(0, 'A'), (.16, TAILS['prop']), (L, TAILS['post']), (.58, TAILS['peel']), (.76, TAILS['peeled']), (1.0, TAILS['hangs']), (UP, TAILS['hangs'])], sway=[(0, 'A'), (.2, 0), (.55, -1.), (.88, 5.), (1.22, -5.), (1.55, 3.), (2.0, 0), (UP, 0)]))
MOMENTS['rage_launch'] = dict(pushes=[.30, 1.64], feetLeave=[LEAVES], screams=[[.20, .85], [1.50, 3.0]], hangs=[[1.0, 1.44]], wingsShut=[2.50], canLeave=[UP])

# ---------------------------------------------------------------------------------------------- the top: her wings fly open and stop her, she hangs there, looks down, goes over and shuts them; the end of it is `bomb_tips`
LATER = SEES_AT - UP - storm.SEES; HANGS = round(LATER + storm.DOWN_AT, 2); SOONER = .37         # so many seconds of `bomb_tips` are gone when mine begins; and so much sooner she shuts her wings than there: they lie close before the view goes back to whoever stands below


def tops():
    K = LINKS['bomb_tips'][3]; out = {}; FROM = .62
    def later(k, v, by=LATER):
        if callable(v): return lambda T: v(T - by) * sm((T - .1) / .5).reshape(-1, *[1] * (np.ndim(v(T[:1])) - 1))
        if not isinstance(v, list): return v
        if k in ('hold', 'legs'): return [(t + by, *x) for t, *x in v if t + by > .02]
        return [(0, 'A')] + [(t + by, *x) for t, *x in v if t + by > FROM]
    for k, v in K.items(): out[k] = {a: later(a, b) for a, b in v.items()} if k == 'plus' else later(k, v)
    for k in ('tuck', 'close', 'lift', 'sweep', 'splay', 'twist'): out[k] = [(0, 'A')] + [(t + LATER - SOONER * float(sm((t - 1.2) / .6)), *x) for t, *x in K[k] if t + LATER > FROM]
    first = lambda k, *keys: [(0, 'A'), *keys, *(q for q in out[k][1:] if q[0] > keys[-1][0] + .08)]
    out.update(tuck=first('tuck', (.02, clips.TUCK), (.36, .02), (.52, 0)), close=first('close', (.02, clips.CLOSE), (.18, 0), (.52, 0)), lift=first('lift', (.04, 0), (.30, 30), (.66, 10)), splay=first('splay', (.02, 0), (.24, 18), (.62, 5)), rate=[(0, 0), (HANGS, 0)], force=[(0, 0), (HANGS, 0)], g=first('g', (.05, .8), (.32, 3.4), (.62, 1.4)), buffet=first('buffet', (.3, 2.2), (.6, 1.6)))
    out['hold'] = [(.52, 'bow', .80)] + [q for q in out['hold'] if q[0] > .95]; out['legs'] = [(.40, 'hang', .60)] + [q for q in out['legs'] if q[0] > .95]; out['led'] = .34; return out


LINKS['rage_top'] = ('bomb', 'bomb', HANGS, tops())
def _late(v): return round(v + LATER, 2)
MOMENTS['rage_top'] = dict(wingsOpen=[.08], looksDown=[[.45, _late(1.35)]], tipsOver=[_late(storm.SEES)], wingsShut=[round(2.52 + LATER - SOONER, 2)], canLeave=[HANGS])
MINE = 'rage_charge', *BOUND, 'rage_crouch', 'rage_launch', 'rage_top'

FILE = 'models/dragon-rage-clips.glb'
FADES = dict(rage_charge=.25, **dict.fromkeys(BOUND, .25), rage_crouch=.12, rage_launch=.06, rage_top=.12)


def write(W, models):
    """My file, and my rows in the one table; everything else in it stays as it is."""
    import json
    path = f'{models}/dragon-flight.json'; T = json.load(open(path)); clips.SETS['rage'] = MINE; clips.PLAIN = type(clips.PLAIN)((*clips.PLAIN, *BOUND)); clips.BLEND = {**clips.BLEND, **FADES}; S.LINKS_OF.update(rage_charge=('stand', 'rage_crouch'), **{n: (a if (a := 'chained_lies_' + n.rsplit('_', 1)[1]) in T['states'] else 'stand', 'rage_crouch') for n in BOUND}, rage_launch=('rage_crouch', 'bomb'), rage_top=('bomb', 'bomb'))      # `rage_low`, where the charge begins, is a pose of mine only: the mod comes to it out of whatever she did
    t = clips.write(W, f'{models}/dragon-rage-', 'rage'); z = np.load(f'{W}/rage_launch.npz'); t['push']['rage_launch'] = [round(k / S.FPS, 3) for k in clips.pushes(clips.still(z['Q']).astype('f4'), z['X'], S.r.i('wing_hand_L'))]
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in (*MINE, *T['files'].get(FILE, ()))}, **t[k]}.items()))
    f = {k: v for k, v in T['files'].items() if k != FILE}; feel = 'models/dragon-feel-clips.glb'; T['files'] = {**{k: v for k, v in f.items() if k != feel}, FILE: sorted(MINE), feel: f[feel]}; clips.tell(T, path); print('written:', ', '.join(MINE), '| pushes', t['push'].get('rage_launch'))


def listed(root, file=FILE, names=MINE, gone=('cooked/clip_dragon.rage_charge',)):
    """The lines of my clips in assets/assets.json, one for each file the recipe cooks out of them, before the finished graphs: without them Kiln refuses the cook of the whole mod. After game.py install."""
    import json, uuid
    ident = lambda kind, name: str(uuid.uuid5(uuid.UUID('6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77'), f'kiln-warhorse:{kind}:{name}')); step, = (x for x in json.load(open(f'{root}/assets/cook.json'))['steps'] if x.get('gltf', '').endswith('/' + os.path.basename(file)) and x['op'] == 'clips'); new = []
    for name, c in step['clips'].items():
        line = lambda kind, type_, end: dict(kind='resource', guid=ident(kind, name), type='keen::' + type_, part=0, file=f'cooked/clip_{name}{end}.bin', mode='new'); new += [line('clip', 'JointAnimation', '')] + ([line('notify', 'SequenceResource', '.events'), line('clip', 'AnimationSequenceContainer', '.notify')] if 'events' in c else [])
    path = f'{root}/assets/assets.json'; old = open(path).read(); d = json.loads(old); say = lambda d: json.dumps(d, indent=2, ensure_ascii=False) + '\n' * old.endswith('\n'); assert say(d) == old, 'the list is written another way than this would write it'
    mine = tuple(f'cooked/clip_dragon.{n}.' for n in names); rest = [e for e in d['entries'] if not e['file'].startswith((*mine, *gone))]; k = len(rest); assert len(d['entries']) - len(rest) < 100, 'that would take lines of others away'
    while k and rest[k - 1]['file'].startswith('graphs/'): k -= 1
    d['entries'] = rest[:k] + new + rest[k:]; open(path, 'w').write(say(d)); print(len(new), 'lines in assets.json, from', k)


if __name__ == '__main__':
    if sys.argv[2:3] == ['write']: write(sys.argv[1], sys.argv[3]); sys.exit()
    if sys.argv[1] == 'listed': listed(sys.argv[2]); sys.exit()
    os.makedirs(sys.argv[1], exist_ok=True); want = sys.argv[2:] or ['rage_low', 'rage_crouch', *(n for n in MINE if n not in ('rage_crouch', *BOUND))]
    if set(BOUND) & set(want): bind()
    S.make(sys.argv[1], want)
    if 'rage_charge' in want and os.path.exists(f'{sys.argv[1]}/rage_charge_land.npz'): joined(sys.argv[1], 'rage_charge', 'rage_charge_land', 3.3, 4.)      # the one she lands into (landings.py) is this one from its fourth second on
    for n in BOUND:
        if n in want: joined(sys.argv[1], n)
