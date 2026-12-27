# SPDX-License-Identifier: MIT
"""Under the net: trapped.py <folder of the clips> [name ...] makes them (it wants stand.npz and eat.npz there), as standing.py and blows.py make theirs and by the same means.
Rope and iron, as heavy as she can just carry. It comes from behind over her tail and presses her onto her belly; twice she heaves against it, slow and with everything she has, and twice it is stronger; now and then one rope gives. In the end she stands up on her hind legs with it and breaks one wing out, and then the other.
trapped.py <folder> strip <clip> <view> <out.jpg> <columns> <second,second,...>; film <clip+clip...> <view> <out.mp4>; check <clip ...>: hands and feet, trunk, what is under the ground; reach <clip ...>: how far wrists, elbows and back go from where they are in `stand`, for whoever makes the net. NET=<file>: strips and films with the net over her."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S
import blows as B_
import stalk as K_
from standing import A, HZ, FPS, Z, TAILS, LINKS, STATES, MOMENTS, sm, rad, deg, shakes, wander, breaths, cyc
N_ = S.N_; G_ = .75
K_.CROWD = [(8.6, 11.), (8.4, 3.5), (-8.4, 8.), (3.2, -4.), (-3.2, -9.5)]; K_.scene.__defaults__ = (K_.CROWD, 0.); K_.HERE.update(ahead=((2.6, K_.EYE, 25.), (0, 3.5, 3.5), 58.), across=((27., 3.4, 3.), (0, 3.2, .5), 62.), tail=((13., 3.6, -20.), (0, 1.9, -6.6), 56.), along=((19., 2.8, -8.), (0, 1.9, -6.5), 56.))      # to look at: nobody stands before her head; both cameras have room for her at her tallest

# ---------------------------------------------------------------------------------------------- pressed down: on her belly, elbows out to both sides, the head on the ground beside her right hand. Only her breath lifts the net
WIDE = (-5.35, 4.10)                                                                        # where the right hand has caught her, further out than she stands
LOW = (-14., .82)                                                                           # the shut wings as the net presses them, a third lower than they stand by themselves; only when she heaves do they come up
def pressed(u, P=5.2):
    b = breaths(u, P, 4); o = 0 * u; w = lambda s: wander(u, P, s, (2, 3))
    return dict(high=2.53 + .10 * b, pitch=-4. + 1.3 * b, roll=6. + 1.0 * b, yaw=-3., side=-.20, ahead=.74, hunch=5., neck=N_['low'], mouth=np.stack([-1.8 + .16 * w(1), .62 + .09 * b, 7.6 + .10 * w(5)], 1), look=np.stack([-14. + b, -14 + 1.2 * w(2), -20. + o], 1), jaw=11. + 7. * b, lids=.14 + .05 * w(3), throat=.2 + .2 * b, breath=2.4 * b, tail=TAILS['down'], sway=.8 * w(4),
                hand_r=(*WIDE, 0.), elbow_l=(1.0, 1.35, -.5), elbow_r=(1.0, 1.30, -.5), fan_l=np.stack([LOW[0] - 2 + 1.6 * b, LOW[1] + o], 1), fan_r=np.stack([LOW[0] - 2 + 1.6 * b, LOW[1] + o], 1), wind=.4)


BOWED = [16, 22, 20, 10, -4, -18, -26, -26, -20, -12, -6, -2]                                 # the neck under the front edge of the net: out ahead and down, not up out of the shoulders
def burdened(u, P=7.8):
    """On hands and feet under it, where `stand` has them, so that every blow out of `stand` fits: the back round, elbows bent outwards, the neck low, the wings pressed. She breathes hard, and each breath lifts the net a little; the head goes from one of them to the other, heavily."""
    b = breaths(u, P, 3); o = 0 * u; x = S.cyc(u, P, (.3, .15), (1.7, .90), (3.0, .80), (4.6, -.70), (6.2, -.80), (7.4, -.05), soft=.10); w = lambda s: wander(u, P, s, (2, 3))
    return dict(high=2.74 + .09 * b, pitch=-2.5 + 1.4 * b, roll=-1.6 * x + .5 * w(1), yaw=2. * x, side=.16 * x, ahead=.72, hunch=7. - 1.5 * b, neck=BOWED, mouth=np.stack([1.5 * x, 1.35 + .16 * b - .10 * x, 7.75 - .2 * x * x], 1), look=np.stack([-9. + 2. * b + w(5), 20 * x, 6. * x], 1), jaw=7. + 6. * b, throat=.15 + .2 * b, lids=S.cyc(u, P, (0, .10), (3.3, .12), (3.42, 1), (3.54, 1), (3.8, .10), soft=.012), breath=2.2 * b, tail=TAILS['low'], sway=1.4 * w(4),
                elbow_l=(.95, 1.7, -.5), elbow_r=(.95, 1.7, -.5), fan_l=np.stack([LOW[0] + 2.4 * b + .6 * w(21), LOW[1] + o], 1), fan_r=np.stack([LOW[0] + 2.4 * b + .6 * w(22), LOW[1] + o], 1), wind=.4)


STATES['net_held'], STATES['net_stand'] = (pressed, 5.2), (burdened, 7.8); MOMENTS['net_held'], MOMENTS['net_stand'] = {}, {}; STATES.pop('struggle', None)      # `struggle` was a loop once (standing.py has its pose still); now it goes through once and leaves her standing under it

# ---------------------------------------------------------------------------------------------- it falls on her. The head flies up from the bait and round to the noise behind her; she sees it, and ducks, far too late. It strikes her hips first, then the back and the shut wings, then the neck: her knees and elbows give, the right hand is thrown out wide and catches her, breath and jaw are beaten out of her, the head lands on its side. Then for a moment nothing but breath
FALLS, STRUCK = 2.5, 1.0
B_.one('net_falls', FALLS, dict(
    muscle=dict(high=15., pitch=11., roll=9., ahead=10.),
    high=[(0, 'A'), (.14, 2.84), (.44, 3.10), (.72, 3.06), (.98, 2.90), (1.10, 2.84), (1.34, 2.42), (1.56, 2.60), (1.86, 2.42), (2.20, 2.66), (FALLS, 'B')], pitch=[(0, 'A'), (.44, 3), (.74, 2), (.98, 0), (1.12, 1), (1.62, -4.5), (1.98, -4.5), (FALLS, 'B')], roll=[(0, 'A'), (.44, -3), (.98, -2), (1.10, -1.5), (1.54, 6.), (1.76, 5), (1.98, 6.5), (FALLS, 'B')], yaw=[(0, 'A'), (.46, 5), (.74, 6), (1.05, 2), (1.44, -4), (1.9, -3), (FALLS, 'B')], side=[(0, 'A'), (.5, .12), (1.05, .05), (1.36, -.36), (1.7, -.18), (FALLS, 'B')], ahead=[(0, 'A'), (.44, .28), (.74, .30), (1.05, .58), (1.34, .92), (1.6, .72), (1.9, .78), (FALLS, 'B')], hunch=[(0, 'A'), (.98, 0), (1.20, -1.5), (1.85, 5), (FALLS, 'B')],
    neck=[(0, 'A'), (.40, N_['watch']), (.72, N_['watch']), (1.04, N_['drawn']), (1.14, N_['drawn']), (1.42, N_['low']), (1.7, N_['low']), (FALLS, 'B')], bend=[(0, 'A'), (.5, [0.] * 12), (FALLS, 'B')],
    mouth=[(0, 'A'), (.12, .15, 1.2, 6.9), (.42, 2.3, 4.3, 6.7), (.70, 2.7, 4.2, 6.3), (.94, 1.3, 3.3, 6.2), (1.10, .5, 2.9, 6.4), (1.36, -1.5, .62, 7.6), (1.54, -1.6, 1.00, 7.5), (1.82, -1.9, .60, 7.65), (2.16, -1.7, .85, 7.55), (FALLS, 'B')], look=[(0, 'A'), (.12, -30, 4, 0), (.42, 4, 46, 8), (.70, 12, 66, 12), (.94, -6, 34, 6), (1.12, -24, 8, 0), (1.36, -12, -18, -26), (1.54, -8, -22, -30), (1.82, -14, -18, -24), (2.16, -10, -12, -18), (FALLS, 'B')],
    jaw=[(0, 'A'), (.18, 12), (.40, 3), (.90, 7), (1.04, 14), (1.22, 40), (1.32, 34), (1.40, 5), (1.62, 20), (1.86, 6), (2.16, 26), (FALLS, 'B')], throat=[(0, 'A'), (.5, .2), (1.2, .8), (1.7, .1), (FALLS, 'B')], lids=[(0, 'A'), (.12, 0), (.98, 0), (1.05, 1), (1.46, 1), (1.62, 0), (2.16, 0), (2.24, .8), (2.36, .1), (FALLS, 'B')], breath=[(0, 'A'), (.44, 2.8), (1.02, 2.6), (1.36, -2.4), (1.60, -1.0), (2.14, 3.0), (FALLS, 'B')],
    tail=[(0, 'A'), (.44, TAILS['high']), (.96, TAILS['high']), (1.16, TAILS['slap']), (1.6, TAILS['low']), (FALLS, 'B')], sway=[(0, 'A'), (.5, -2.0), (1.0, .6), (1.36, 2.6), (1.8, -.6), (FALLS, 'B')],
    fan_l=[(0, 'A'), (.44, 9, 1.28), (.94, 7, 1.22), (1.12, -4, 1.02), (1.36, -11, .88), (1.6, -14, .82), (FALLS, 'B')], fan_r=[(0, 'A'), (.44, 9, 1.28), (.94, 7, 1.22), (1.12, -4, 1.02), (1.36, -9, .88), (1.6, -14, .82), (FALLS, 'B')], elbow_l=[(0, 'A'), (1.04, 'A'), (1.36, 1.1, 1.2, -.5), (FALLS, 'B')], elbow_r=[(0, 'A'), (1.04, 'A'), (1.36, 1.1, 1.2, -.5), (FALLS, 'B')],
    hand_r=[(.86, 1.24, *WIDE, .75)], stamps=[(1.02, 0, .8), (1.24, -1, 1.5), (1.32, 0, 1.3)]),
    dict(hears=[.08], sees=[.55], netStrikes=[STRUCK], screams=[[1.04, 1.36]], rightHandStrikes=[1.24], breastFalls=[1.34], canLeave=[2.3]), a='eat', b='net_held')

# ---------------------------------------------------------------------------------------------- she heaves. A foot goes under her, the right hand comes off the ground and the shoulder over it lifts the net as far as it goes: there it stands, and trembles, and is dragged down again. One breath; the other foot; and the left side, higher; a rope cracks, the whole side comes up another hand's breadth and she screams: now. And it holds, and pulls her down once more, slowly at first. At last she stands under it
HEAVES = 5.75
B_.one('struggle', HEAVES, dict(
    muscle=dict(high=11., pitch=9., roll=7.5),
    high=[(0, 'A'), (.20, 2.58), (.50, 2.44), (.92, 2.72), (1.39, 3.12), (1.65, 3.22), (1.93, 3.18), (2.31, 2.52), (2.52, 2.62), (2.82, 2.54), (3.12, 2.46), (3.60, 2.84), (4.02, 3.26), (4.24, 3.32), (4.34, 3.50), (4.62, 3.46), (5.12, 2.50), (5.28, 2.58), (5.54, 2.72), (HEAVES, 'B')], pitch=[(0, 'A'), (.50, -7), (1.17, 3), (1.65, 7), (1.93, 6), (2.36, -5), (2.70, -3), (3.12, -7), (3.90, 6), (4.24, 9), (4.36, 13), (4.56, 12), (5.34, -4), (HEAVES, 'B')], roll=[(0, 'A'), (.48, 2.5), (1.07, -7), (1.65, -12), (1.93, -11), (2.42, 2), (2.8, -2), (3.12, -2), (3.80, 8), (4.24, 13), (4.36, 15), (4.56, 14), (5.30, 0), (HEAVES, 'B')], hunch=[(0, 'A'), (.50, 9), (1.65, 5), (1.93, 6), (2.36, 7), (3.12, 9), (4.24, 5), (4.36, 1), (4.62, 2), (5.45, 7), (HEAVES, 'B')],
    yaw=[(0, 'A'), (.50, -2), (1.65, 7), (1.97, 6), (2.42, 1), (3.10, 3), (4.24, -8), (4.60, -7), (5.26, 0), (HEAVES, 'B')], side=[(0, 'A'), (.50, .12), (1.17, .50), (1.93, .46), (2.37, .10), (3.02, -.2), (3.80, -.55), (4.64, -.50), (5.12, 0), (HEAVES, 'B')], ahead=[(0, 'A'), (.50, .36), (1.27, .72), (1.93, .82), (2.37, .62), (3.12, .28), (4.0, .68), (4.64, .58), (5.10, .84), (HEAVES, 'B')],
    neck=[(0, 'A'), (.50, N_['held']), (1.27, N_['still']), (1.93, N_['still']), (2.37, N_['low']), (2.75, N_['low']), (3.18, N_['held']), (4.0, N_['still']), (4.64, N_['still']), (5.12, N_['low']), (HEAVES, 'B')], bend=[(0, 'A'), (.45, [0.] * 12), (HEAVES, 'B')],
    mouth=[(0, 'A'), (.22, -1.5, .85, 7.3), (.50, -.8, .85, 7.0), (1.07, 1.2, 1.9, 7.5), (1.65, 2.8, 2.5, 7.2), (1.93, 2.7, 2.3, 7.2), (2.35, 1.3, .72, 8.0), (2.72, .8, .68, 8.0), (3.12, .3, .85, 7.2), (3.80, -1.6, 2.4, 7.3), (4.24, -2.8, 3.1, 6.9), (4.38, -2.6, 4.1, 6.7), (4.64, -2.3, 4.0, 6.8), (5.10, -.7, .72, 8.1), (5.30, -.4, .92, 8.0), (HEAVES, 'B')], look=[(0, 'A'), (.50, -22, -6, -8), (1.07, -4, 28, 16), (1.65, 6, 46, 26), (1.93, 2, 44, 28), (2.35, -14, 14, 12), (2.72, -14, 6, 6), (3.12, -22, 0, -4), (3.80, 0, -26, -16), (4.24, 10, -44, -26), (4.38, 26, -36, -20), (4.64, 22, -32, -18), (5.10, -12, -8, -14), (5.32, -14, -4, -6), (HEAVES, 'B')],
    jaw=[(0, 'A'), (.42, 3), (.97, 9), (1.65, 26), (1.93, 22), (2.37, 7), (2.55, 18), (2.78, 8), (2.94, 15), (3.15, 4), (3.80, 12), (4.22, 22), (4.36, 46), (4.66, 40), (5.10, 6), (5.32, 19), (HEAVES, 'B')], throat=[(0, 'A'), (.50, .7), (1.67, .3), (3.15, .8), (4.3, .5), (4.7, .2), (HEAVES, 'B')], lids=[(0, 'A'), (.50, .3), (1.65, .7), (1.93, .4), (2.33, .95), (2.50, .1), (3.15, .3), (4.22, .8), (4.34, 0), (4.72, 0), (5.06, 1), (5.26, .1), (HEAVES, 'B')], breath=[(0, 'A'), (.48, 3.2), (1.65, 2.4), (2.37, -1.8), (2.62, 1.6), (2.86, -.6), (3.15, 3.4), (4.24, 2.6), (4.64, -.8), (5.10, -2.2), (5.36, 1.4), (HEAVES, 'B')],
    tail=[(0, 'A'), (.50, TAILS['low']), (1.65, TAILS['prop']), (2.37, TAILS['low']), (3.10, TAILS['low']), (4.24, TAILS['prop']), (5.10, TAILS['low']), (HEAVES, 'B')], sway=[(0, 'A'), (.55, -1.4), (1.67, 2.2), (2.47, -1.0), (3.2, -1.6), (4.3, 2.6), (5.2, -.6), (HEAVES, 'B')],
    fan_r=[(0, 'A'), (.56, -19, .80), (1.17, -5, 1.00), (1.65, 7, 1.20), (1.93, 5, 1.16), (2.31, -6, .98), (2.75, -14, .84), (3.12, -19, .80), (3.6, *LOW), (4.36, -11, .86), (HEAVES, 'B')], fan_l=[(0, 'A'), (.50, -19, .80), (1.0, *LOW), (2.75, -14, .82), (3.14, -19, .80), (3.70, -4, 1.03), (4.24, 7, 1.20), (4.36, 14, 1.32), (4.64, 10, 1.26), (5.06, -5, .98), (HEAVES, 'B')], elbow_r=[(0, 'A'), (.52, .9, 1.7, -.5), (1.17, .7, 2.6, -.5), (1.93, .7, 2.6, -.5), (2.37, 1.0, 1.4, -.5), (5.1, .9, 1.6, -.5), (HEAVES, 'B')], elbow_l=[(0, 'A'), (1.8, 1.1, 1.4, -.5), (3.10, .9, 1.7, -.5), (3.80, .7, 2.6, -.5), (4.64, .7, 2.6, -.5), (5.08, 1.0, 1.5, -.5), (5.42, 'B'), (HEAVES, 'B')],
    hand_r=['way', (0, *WIDE, -1.), (.59, *WIDE, -.3), (.83, -5.4, 4.0, .55), (1.29, -5.55, 3.8, 1.30), (1.63, -5.6, 3.75, 1.50), (1.91, -5.55, 3.75, 1.42), (2.17, -5.0, 3.74, .62), (2.33, -4.60, 3.70, 0.), (2.47, -4.60, 3.70, 0.), (3.55, -4.60, 3.70, 0.), (4.20, -4.60, 3.70, .12), (4.62, -4.60, 3.70, .12), (5.05, -4.60, 3.70, 0.), (5.2, -4.60, 3.70, -1.), (HEAVES, -4.60, 3.70, -1.)], hand_l=['way', (0, 4.75, 4.25, -1.), (.7, 4.75, 4.25, 0.), (1.45, 4.75, 4.25, .11), (2.0, 4.75, 4.25, .11), (2.35, 4.75, 4.25, 0.), (2.5, 4.75, 4.25, -1.), (3.16, 4.75, 4.25, -.3), (3.42, 4.9, 4.2, .6), (3.92, 5.5, 3.95, 1.45), (4.22, 5.6, 3.9, 1.60), (4.34, 5.75, 3.85, 1.85), (4.64, 5.7, 3.85, 1.75), (4.94, 5.0, 4.2, .66), (5.12, 4.75, 4.25, 0.), (5.25, 4.75, 4.25, -1.), (HEAVES, 4.75, 4.25, -1.)],
    led=.3, foot_l=[(.10, .48, 1.50, -.80, .46), (4.42, 4.80, 'B', .46)], foot_r=[(2.56, 2.96, -1.55, -1.30, .46), (5.16, 5.50, 'B', .42)], stamps=[(2.33, -1, 1.3), (5.12, 0, .6), (5.12, 1, 1.4)],
    plus=dict(look=lambda T: shakes(1.07, 2.02, (.5, .5, .9), 41)(T) + shakes(3.6, 4.32, (.6, .6, 1.0), 42)(T), roll=lambda T: shakes(1.17, 2.02, (.35,), 43)(T) + shakes(3.7, 4.32, (.45,), 44)(T), high=lambda T: shakes(1.17, 2.02, (.014,), 45)(T) + shakes(3.7, 4.32, (.018,), 46)(T))),
    dict(gathers=[.50, 3.12], heaves=[[.62, 1.95], [3.25, 4.66]], ropesTight=[1.62, 4.22], ropeGives=[4.32], screams=[[1.32, 1.92], [4.30, 4.72]], rightHandStrikes=[2.33], leftHandStrikes=[5.12], breastFalls=[2.37, 5.16], leftFootStrikes=[.48, 4.80], rightFootStrikes=[2.96, 5.50], canLeave=[5.45]), a='net_held', b='net_stand')

# ---------------------------------------------------------------------------------------------- a rope gives: the shoulder under it, which has pushed against it all the time, jerks up, hand and all, and the wing over it comes open a little; the head whips round to it. For a second it stays so, then the net has settled on her again
GIVES = 1.9
B_.both('rope_gives', GIVES, dict(
    muscle=dict(high=18., roll=14., yaw=11., pitch=12.),
    high=[(0, 'A'), (.06, 'A'), (.21, 3.36), (.48, 2.98), (.80, 3.04), (1.35, 2.92), (GIVES, 'B')], roll=[(0, 'A'), (.05, 0), (.27, 7.5), (.56, 2), (.85, 3.5), (1.35, 2.), (GIVES, 'B')], yaw=[(0, 'A'), (.05, 0), (.26, -3.5), (.62, 1.8), (1.3, 1.), (GIVES, 'B')], side=[(0, 'A'), (.22, -.20), (.60, 0), (GIVES, 'B')], hunch=[(0, 'A'), (.10, 6.5), (.55, 3), (1.35, 5), (GIVES, 'B')],
    neck=[(0, 'A'), (.10, 'A'), (.38, N_['watch']), (1.15, N_['watch']), (GIVES, 'B')], mouth=[(0, 'A'), (.12, .2, 1.45, 7.8), (.42, 3.1, 2.75, 6.9), (.78, 3.4, 2.6, 6.8), (1.2, 2.7, 2.3, 7.1), (GIVES, 'B')], look=[(0, 'A'), (.12, -12, 4, 0), (.40, -10, 56, 14), (.78, -18, 64, 10), (1.2, -16, 48, 8), (GIVES, 'B')], jaw=[(0, 'A'), (.10, 4), (.26, 30), (.55, 12), (1.0, 7), (GIVES, 'B')], lids=[(0, 'A'), (.08, 0), (.15, .9), (.32, 0), (GIVES, 'B')], breath=[(0, 'A'), (.26, 2.6), (.9, -.4), (GIVES, 'B')],
    tail=[(0, 'A'), (.26, TAILS['high']), (.8, TAILS['down']), (GIVES, 'B')], sway=[(0, 'A'), (.3, -2.2), (.8, 1.2), (GIVES, 'B')], fan_l=[(0, 'A'), (.06, 'A'), (.21, 9, 1.32), (.46, -11, 1.12), (.80, -4, 1.10), (1.30, -8, 1.02), (GIVES, 'B')], fan_r=[(0, 'A'), (.06, 'A'), (.24, -8, .94), (.46, -19, .86), (.75, -14, .84), (GIVES, 'B')], elbow_l=[(0, 'A'), (.05, 'A'), (.20, .5, 2.9, -.4), (.62, .7, 2.4, -.45), (1.30, .8, 2.1, -.5), (GIVES, 'B')],
    hand_l=['way', (0, 4.75, 4.25, -1.), (.05, 4.75, 4.25, -.15), (.20, 4.85, 4.25, .40), (.33, 4.80, 4.25, .26), (.45, 4.75, 4.25, 0.), (.58, 4.75, 4.25, -1.), (GIVES, 4.75, 4.25, -1.)], stamps=[(.45, 1, .9)]), moments=dict(ropeGives=[.06], leftHandStrikes=[.45], canLeave=[.85]), a='net_stand', to='net_stand')

# ---------------------------------------------------------------------------------------------- and she tears loose. She goes down under it, onto her haunches, head to her breast; the arms push, and she stands up on her hind legs with the whole net on her back, slower and slower, until it doesn't go on. There she hangs. Then the left wing breaks through, to the side and up, and throws her over to the right; then the right one, and with both of them wide over her everything bursts. She stands there and screams, falls onto her hands, and tells them what comes now
TEARS, FIRST, SECOND, BURST = 6.8, 2.36, .38, 2.95
B_.one('tear_loose', TEARS, dict(
    muscle=dict(high=11., pitch=11., roll=10., ahead=9.), after={-1: [(1.5, 0.), (2.1, SECOND), (3.62, SECOND), (4.35, 0.)]}, clears={1: [(2.36, 0), (2.5, 1), (2.9, 1), (3.1, 0)], -1: [(2.74, 0), (2.9, 1), (3.50, 1), (3.70, 0)]},
    high=[(0, 'A'), (.45, 2.78), (.95, 2.44), (1.25, 2.46), (1.62, 3.15), (1.95, 3.76), (2.18, 3.98), (2.36, 4.00), (2.66, 4.48), (3.04, 5.02), (3.58, 5.00), (3.96, 4.22), (4.50, 2.52), (4.78, 2.82), (5.65, 2.76), (6.15, 2.98), (TEARS, 'B')], pitch=[(0, 'A'), (.45, -2), (.95, -7), (1.25, -6), (1.62, 7), (1.95, 18), (2.18, 22), (2.36, 22), (2.68, 31), (3.06, 42), (3.50, 41), (3.84, 30), (4.60, -4.5), (4.90, -1), (5.60, -2), (6.15, 1), (TEARS, 'B')], roll=[(0, 'A'), (1.25, 0), (2.18, 1), (2.36, 1), (2.64, 6), (2.84, 3), (3.08, -6), (3.60, -1), (4.54, 0), (4.90, -2), (5.50, 2), (TEARS, 'B')], yaw=[(0, 'A'), (1.25, 0), (2.36, 2), (2.66, -6), (3.08, 5), (3.65, 1), (4.50, 0), (5.00, 3), (5.50, -3), (TEARS, 'B')],
    hunch=[(0, 'A'), (.95, 10), (2.1, 5), (2.7, 0), (TEARS, 'B')], side=[(0, 'A'), (1.25, 0), (2.36, -.08), (2.68, .22), (3.08, -.18), (3.70, 0), (TEARS, 'B')], ahead=[(0, 'A'), (.45, .42), (.95, .05), (1.28, 0.), (1.65, -.45), (2.0, -.85), (2.36, -.98), (3.04, -1.50), (3.56, -1.45), (3.94, -.75), (4.54, .98), (4.82, .90), (5.60, .92), (6.15, .62), (TEARS, 'B')],
    neck=[(0, 'A'), (.45, N_['watch']), (.98, N_['drawn']), (1.35, N_['drawn']), (2.36, N_['drawn']), (2.72, N_['up']), (3.10, N_['up']), (3.65, N_['stand']), (4.54, N_['still']), (5.60, N_['still']), (6.15, N_['watch']), (TEARS, 'B')], bend=[(0, 'A'), (.6, [0.] * 12), (TEARS, 'B')],
    mouth=[(0, 'A'), (.45, 0, 1.8, 7.5), (.95, 0, 1.15, 6.5), (1.28, 0, 1.20, 6.4), (1.65, 0, 2.5, 5.8), (2.0, 0, 3.9, 4.9), (2.36, -.1, 4.4, 4.6), (2.68, 1.3, 6.3, 4.9), (3.06, 0, 8.9, 5.0), (3.58, 0, 8.8, 5.8), (3.98, 0, 6.8, 7.2), (4.52, 0, 2.3, 8.7), (4.78, .2, 2.2, 9.1), (5.06, -.3, 2.2, 9.2), (5.60, .15, 2.4, 9.0), (5.95, 0, 2.7, 8.2), (TEARS, 'B')], look=[(0, 'A'), (.45, -26, 0, 0), (.95, -46, 0, 0), (1.28, -46, 0, 0), (1.65, -36, 0, 0), (2.0, -24, 0, 0), (2.36, -20, -4, -6), (2.68, 8, 26, 12), (3.04, 40, -8, -5), (3.58, 32, 4, 4), (3.98, 6, 0, 0), (4.52, -8, 0, 0), (4.76, 3, 0, 0), (4.96, 5, 6, 6), (5.20, 4, -7, -7), (5.60, 0, 1, 2), (5.95, -12, 0, 0), (TEARS, 'B')],
    jaw=[(0, 'A'), (.9, 3), (1.6, 6), (2.18, 14), (2.36, 16), (2.70, 34), (2.98, 48), (3.58, 46), (3.86, 14), (4.48, 4), (4.62, 16), (4.80, 48), (5.20, 50), (5.62, 42), (5.82, 10), (TEARS, 'B')], throat=[(0, 'A'), (1.0, .9), (2.3, .5), (2.9, 1.1), (3.70, 0), (4.40, 1.2), (4.80, .9), (5.60, .5), (5.90, 0), (TEARS, 'B')], lids=[(0, 0), (.95, .4), (1.7, .55), (2.34, .8), (2.52, .2), (2.90, 0), (4.48, 0), (4.54, .9), (4.70, .3), (5.60, .25), (5.80, 0), (TEARS, 'B')], breath=[(0, 'A'), (1.1, 3.6), (2.34, 3.0), (3.50, -1.4), (3.90, -.8), (4.50, 3.0), (5.60, -2.0), (6.10, 1.0), (TEARS, 'B')],
    tail=[(0, 'A'), (.95, TAILS['low']), (1.95, TAILS['prop']), (3.65, TAILS['prop']), (4.54, TAILS['high']), (5.00, TAILS['down']), (TEARS, 'B')], sway=[(0, 'A'), (1.2, -.8), (2.36, .6), (2.72, -2.2), (3.10, 2.2), (4.10, -.6), (5.00, 1.4), (TEARS, 'B')],
    hand_l=['way', (0, 4.75, 4.25, -1.), (1.50, 4.75, 4.25, -.3), (1.74, 4.60, 4.2, .6), (2.05, 4.35, 3.9, 1.25), (2.34, 4.5, 3.75, 1.55), (2.60, 6.0, 3.8, 4.2), (3.66, 7.4, 3.8, 4.8), (4.12, 6.5, 4.6, 3.0), (4.52, 4.75, 4.25, 0.), (4.65, 4.75, 4.25, -1.), (TEARS, 4.75, 4.25, -1.)], hand_r=['way', (0, -4.60, 3.70, -1.), (1.58, -4.60, 3.70, -.3), (1.82, -4.50, 3.7, .6), (2.12, -4.25, 3.5, 1.25), (2.70, -4.4, 3.3, 1.70), (3.00, -5.8, 3.5, 4.4), (3.70, -7.2, 3.4, 4.8), (4.18, -6.3, 4.1, 3.0), (4.60, -4.60, 3.70, 0.), (4.73, -4.60, 3.70, -1.), (TEARS, -4.60, 3.70, -1.)],
    on_l=[(0, 1), (FIRST - .02, 1), (FIRST + .24, 0), (3.62, 0), (4.48, 1), (TEARS, 1)], on_r=[(0, 1), (FIRST + SECOND - .02, 1), (FIRST + SECOND + .24, 0), (3.70, 0), (4.56, 1), (TEARS, 1)], elbow_l=[(0, 'A'), (.95, .9, 1.7, -.5), (2.1, 1.0, 1.5, -.7), (4.50, 1.0, 1.6, -.5), (5.20, 1.0, 1.8, -.5), (5.90, 'B'), (TEARS, 'B')], elbow_r=[(0, 'A'), (.95, .9, 1.7, -.5), (2.1, 1.0, 1.5, -.7), (4.50, 1.0, 1.6, -.5), (5.20, 1.0, 1.8, -.5), (5.90, 'B'), (TEARS, 'B')],
    tuck=[(0, 'A'), (1.40, 1.6), (1.95, 1.62), (2.20, 1.50), (FIRST - .06, 1.44), (FIRST + .12, .88), (FIRST + .42, .12), (3.66, 0), (3.92, .25), (4.22, 1.0), (4.48, 1.5), (TEARS, 'B')], lift=[(0, 0), (1.5, 0), (2.0, -6), (2.22, 4), (FIRST - .04, 6), (FIRST + .12, 30), (FIRST + .32, 34), (FIRST + .60, 26), (3.45, 24), (3.68, 18), (3.94, 8), (4.25, 0), (4.50, 0), (TEARS, 'B')], sweep=[(0, 0), (FIRST, 0), (FIRST + .16, -8), (FIRST + .50, 8), (3.50, 12), (3.80, 6), (4.10, 0), (TEARS, 'B')], splay=[(0, 0), (FIRST, 0), (FIRST + .50, 6), (3.50, 6), (3.80, 0), (TEARS, 'B')],
    fan_l=[(0, 'A'), (.95, -14, .84), (1.5, -11, .88), (2.3, -11, .88), (4.52, 0, 1.1), (4.82, 16, 1.5), (5.60, 14, 1.45), (6.20, 4, 1.2), (TEARS, 'B')], fan_r=[(0, 'A'), (.95, -14, .84), (1.5, -11, .88), (2.6, -11, .88), (4.60, 0, 1.1), (4.90, 16, 1.5), (5.60, 14, 1.45), (6.20, 4, 1.2), (TEARS, 'B')], stamps=[(4.52, 1, 1.9), (4.60, -1, 2.0)],
    plus=dict(look=lambda T: shakes(1.8, 2.40, (.6, .5, .9), 51)(T) + shakes(4.65, 5.65, (1.0, .9, 1.6), 52)(T), roll=shakes(1.8, 2.40, (.4,), 53), high=shakes(1.8, 2.40, (.018,), 54), jaw=shakes(4.65, 5.65, (2.2,), 55))),
    dict(gathers=[.95], heaves=[[1.25, 2.36]], handsLeave=[1.55], wingsOpen=[FIRST + .06, FIRST + SECOND + .06], ropesBurst=[BURST], screams=[[2.80, 3.70], [4.60, 5.70]], leftHandStrikes=[4.52], rightHandStrikes=[4.60], canLeave=[5.80]), a='net_stand')

# ---------------------------------------------------------------------------------------------- what else she does while the net holds: the blows and answers of her fight, each made once more for under it. Jaws, claws and feet are in the same place in the same second; but they begin and end in `net_stand`, and the wings stay pressed: of what they swing by themselves a third is left, for the ropes are staked to the ground on both sides and don't give
STAYS, TIGHT = .33, dict(claw_right=(.10, 5., .07), kick_left=(.25, 1., .01), kick_right=(.25, 1., .01), sweep_fire=(.15, 2., .03), sweep_fire_back=(.15, 2., .03))      # so much of a wing's own swing is left under it; and where an arm that swings far would still ask for more rope than there is (21.5 m from stake to stake, need.py of the net): how much then, how many degrees lower, how much narrower
UNDER = {'net_' + n: n for n in ('bite', 'bite_left', 'bite_right', 'snap', 'claw_right', 'drop', 'kick_left', 'kick_right', 'sweep_fire', 'sweep_fire_back', 'stagger_left', 'stagger_right', 'chokes')}


def held_down(name):
    """The keys of a blow out of `stand`, for one who stands under the net: lower by what `net_stand` is lower, the less the nearer she is to the ground anyway."""
    a, b, end, K = LINKS[name]; assert (a, b) == ('stand', 'stand'), name; K = dict(K); part, down, slim = TIGHT.get(name, (STAYS, 0, 0)); key = lambda k, f: [v if isinstance(v[1], str) else (v[0], *f(*(v[1] if len(v) == 2 and not np.isscalar(v[1]) else v[1:]))) for v in K[k]]
    for k in ('fan_l', 'fan_r'): K[k] = key(k, lambda up, wide: (round(LOW[0] - down + part * (up - 3.), 1), round(LOW[1] - slim + part * (wide - 1.15), 3)))
    K['high'] = key('high', lambda h: (round(h - .31 * float(sm((h - 2.45) / .6)), 3),)); return 'net_stand', 'net_stand', end, K


for n_, o_ in UNDER.items():
    LINKS[n_], MOMENTS[n_] = held_down(o_), {**MOMENTS[o_], **{k: v for k, v in B_.MOMENTS.get(o_, {}).items()}}
    if o_ in S.clips.FLAME: S.clips.FLAME[n_] = S.clips.FLAME[o_]

# ---------------------------------------------------------------------------------------------- somebody is straight behind her, along her tail, where neither a kick nor a heave reaches. She cannot turn and cannot sweep it, the ropes stand to both sides of it; but she can lift it, as high as they let it. It goes up slowly, root first, and lifts the hem; her haunches sink under it, she holds her breath and one eye goes back to them. There it hangs. Then it falls, all of it at once, flat and heavy, jumps once and lies
SLAP, SLAPPED = 2.7, 1.27
TAILS['hung'] = [-7, 1, 9, 15, 19, 21, 21, 19, 15, 10, 5, 0, -5, -9, -12, -14]; TAILS['thrown'] = [-30, -36, -36, -32, -27, -22, -17, -12, -6, 0, 5, 8, 9, 8, 6, 4]; TAILS['down hard'] = [-22, -30, -31, -28, -25, -23, -22, -21, -21, -21, -21, -21, -21, -21, -21, -21]; TAILS['jumps'] = [-20, -26, -22, -14, -7, -3, -1, 0, 0, 0, -1, -2, -2, -2, -2, -2]
B_.one('net_tail_slap', SLAP, dict(
    high=[(0, 'A'), (.30, 2.76), (.90, 2.64), (1.14, 2.62), (1.30, 2.80), (1.48, 2.74), (1.85, 2.78), (SLAP, 'B')], pitch=[(0, 'A'), (.30, -2.), (.90, 1.4), (1.14, 1.8), (1.34, -2.8), (1.60, -1.6), (1.95, -2.7), (SLAP, 'B')], hunch=[(0, 'A'), (.9, 8.5), (1.36, 5.), (1.9, 7.), (SLAP, 'B')], ahead=[(0, 'A'), (.9, .60), (1.14, .58), (1.40, .82), (1.8, .70), (SLAP, 'B')],
    neck=[(0, 'A'), (.4, 'A'), (1.9, 'B'), (SLAP, 'B')], mouth=[(0, 'A'), (.40, -.7, 1.9, 7.3), (.90, -1.5, 2.1, 7.0), (1.14, -1.5, 2.05, 7.0), (1.40, -.8, 1.35, 7.6), (1.65, -.7, 1.6, 7.5), (SLAP, 'B')], look=[(0, 'A'), (.40, -8, -22, -6), (.90, -4, -42, -12), (1.14, -5, -42, -12), (1.42, -14, -20, -6), (1.8, -10, -14, -4), (SLAP, 'B')],
    jaw=[(0, 'A'), (.45, 10), (1.10, 7), (1.32, 26), (1.52, 16), (1.9, 9), (SLAP, 'B')], throat=[(0, 'A'), (.8, .7), (1.2, .5), (1.45, .1), (SLAP, 'B')], lids=[(0, 'A'), (.20, 0), (1.26, 0), (1.35, 1), (1.50, .9), (1.72, .1), (SLAP, 'B')], breath=[(0, 'A'), (.85, 2.9), (1.16, 2.8), (1.44, -1.6), (2.0, 1.6), (SLAP, 'B')],
    tail=[(0, 'A'), (.10, 'A'), (.82, TAILS['hung']), (1.10, TAILS['hung']), (1.24, TAILS['thrown']), (1.34, TAILS['down hard']), (1.38, TAILS['down hard']), (1.60, TAILS['jumps']), (1.86, TAILS['slap']), (2.10, TAILS['slap']), (SLAP, 'B')], sway=[(0, 'A'), (.6, 0.), (2.1, 0.), (SLAP, 'B')],
    fan_l=[(0, 'A'), (.9, LOW[0] + 1.5, LOW[1]), (1.36, *LOW), (SLAP, 'B')], fan_r=[(0, 'A'), (.9, LOW[0] + 1.5, LOW[1]), (1.36, *LOW), (SLAP, 'B')], stamps=[(SLAPPED, 0, .5)]),
    dict(sign=[0., 1.10], tailStrikes=[SLAPPED], blow=[1.18, 1.42], canLeave=[1.95]), a='net_stand', b='net_stand')

MINE = ('net_falls', 'struggle', 'rope_gives_left', 'rope_gives_right', 'tear_loose', 'net_held', 'net_stand', 'net_tail_slap', *UNDER)
S.LINKS_OF.update({n: LINKS[n][:2] for n in MINE if n in LINKS})


def reach(W, names):
    """Metres of the game against `stand`: how high and how far out wrists and elbows go, how much higher the back, how far the nose to the side."""
    from crash import rests
    J = dict(wrist='wing_hand_', elbow='wing_forearm_', shoulder='wing_arm_'); z0 = dict(np.load(f'{W}/stand.npz')); p0 = rests(z0, 0)[1]
    for n in names:
        z = dict(np.load(f'{W}/{n}.npz')); P = A([rests(z, i)[1] for i in range(int(round(float(z['next']) * FPS)) + 1)]); said = []
        for k, j in J.items():
            for x, s in (('L', 1), ('R', -1)): q = (P[:, S.r.i(j + x)] - p0[S.r.i(j + x)]) * G_; up, out = q[:, 1], q[:, 0] * s; said.append(f'{k} {x} up {up.max():+.2f} at {up.argmax() / FPS:.2f}, out {out.max():+.2f} at {out.argmax() / FPS:.2f}')
        b = (P[:, S.r.i('spine_005')] - p0[S.r.i('spine_005')])[:, 1] * G_; h = P[:, S.r.i('head')][:, 0] * G_; print(f'  {n}: ' + ' | '.join(said) + f' | back {b.min():+.2f} at {b.argmin() / FPS:.2f} to {b.max():+.2f} at {b.argmax() / FPS:.2f} | head {-h.min():.1f} right, {h.max():.1f} left')


def turning(W, name):
    """How fast breast and hips turn, whichever way: degrees a second of the world, at most and when."""
    from crash import rests
    z = dict(np.load(f'{W}/{name}.npz')); D = [rests(z, i)[0] for i in range(int(round(float(z['next']) * FPS)) + 1)]
    for k in ('spine_005', 'pelvis'): j = S.r.i(k); R = A([d[j] for d in D]); w = A([deg(np.arccos(np.clip((np.trace(b @ a.T) - 1) / 2, -1, 1))) for a, b in zip(R, R[4:])]) / 4 * FPS; print(f'  {k} turns {w.max():.0f} degrees a second at most, at {(w.argmax() + 2) / FPS:.2f}')


FADES = dict(net_falls=.25, struggle=.2, net_stand=.45, rope_gives_left=.15, rope_gives_right=.15, tear_loose=.3, net_tail_slap=.25)      # .25 into the strike: out of `listen` a shorter one throws her head down at 34 metres a second, and nothing has struck her yet
# where whoever leans against her is pushed away when she heaves: from when to when the arm goes up and out, and the round place from her shoulder to her wrist: to her right, ahead, how wide; metres of the model, as `meets`
SHOVES = dict(struggle=[[.70, 1.20, 4.5, 2.1, 3.2], [3.28, 3.80, -4.4, 2.1, 3.2], [4.26, 4.42, -4.6, 2.1, 3.4]], rope_gives_left=[[.08, .24, -4.4, 2.1, 3.2]], rope_gives_right=[[.08, .24, 4.4, 2.1, 3.2]])
# and what lies under her tail when it falls: from when to when, how far behind `root` that strip begins and ends, how far it goes to each side; metres of the model
FALLS_ON = dict(net_tail_slap=[[1.18, 1.42, 4., 11.4, 2.]])


def export(W, to):
    """Only the file with these clips, for whoever wants to try them: <to>net-clips.glb. The table stays as it is."""
    S.clips.SETS['net'] = MINE; S.clips.PLAIN = (*S.clips.PLAIN, *(n for n in MINE if n.endswith(('_left', '_right')))); S.clips.BLEND = {**S.clips.BLEND, **FADES}; return S.clips.write(W, to, 'net') if to else None


FILE, GIVEN = 'models/dragon-net-clips.glb', tuple(n for n in MINE if n != 'net_held')      # `net_held` is only the pose between two of them; the mod plays `struggle` straight after `net_falls`
S.LINKS_OF.update(net_falls=('eat', 'struggle'), struggle=('net_falls', 'net_stand'))


def without(path, names):
    """A file of clips without these: every other one keeps its very numbers."""
    import size; g, data = size.load(path.read_bytes(), path); keep = [a for a in g['animations'] if a['name'] not in names]
    if len(keep) == len(g['animations']): return
    g['animations'] = keep; used = sorted({s[k] for a in keep for s in a['samplers'] for k in ('input', 'output')} | {s['inverseBindMatrices'] for s in g.get('skins', [])}); views = sorted({g['accessors'][i]['bufferView'] for i in used}); out = bytearray(); to = {}
    for i in views: v = dict(g['bufferViews'][i]); a = v.get('byteOffset', 0); out += b'\0' * (-len(out) % 4); v['byteOffset'] = len(out); out += data[a:a + v['byteLength']]; to[i] = v
    at, seen = {i: k for k, i in enumerate(views)}, {i: k for k, i in enumerate(used)}; g['accessors'] = [{**g['accessors'][i], 'bufferView': at[g['accessors'][i]['bufferView']]} for i in used]; g['bufferViews'] = [to[i] for i in views]; g['buffers'] = [dict(byteLength=len(out))]
    for a in keep:
        for s in a['samplers']: s['input'], s['output'] = seen[s['input']], seen[s['output']]
    for s in g.get('skins', []): s['inverseBindMatrices'] = seen[s['inverseBindMatrices']]
    size.save(path, g, out); print(path.name, 'without', ', '.join(names), '|', len(keep), 'clips')


def write(W, models):
    """My file, and my rows in the one table; the two old ones of the same names go out of theirs, everything else stays as it is."""
    import json; from pathlib import Path
    path = f'{models}/dragon-flight.json'; T = json.load(open(path)); FADES.update({n: T['links'][o]['blendIn'] for n, o in UNDER.items()}); export(W, None); S.clips.SETS['net'] = GIVEN; t = S.clips.write(W, f'{models}/dragon-net-', 'net')
    for f, names in list(T['files'].items()):
        if f != FILE and (old := [n for n in names if n in GIVEN]): without(Path(models) / Path(f).name, old); T['files'][f] = [n for n in names if n not in GIVEN]
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in GIVEN}, **t[k]}.items()))
    for n, rows in SHOVES.items(): T['links'][n]['heaves'] = rows
    for n, rows in FALLS_ON.items(): T['links'][n]['fallsOn'] = rows
    T['fallsOnColumns'] = ['from', 'to', 'behind', 'behindTo', 'toEachSide']; T['heavesColumns'] = ['from', 'to', 'right', 'ahead', 'reach']; feel = T['files'].pop('models/dragon-feel-clips.glb', None); T['files'][FILE] = sorted(GIVEN); T['files'].update({'models/dragon-feel-clips.glb': feel} if feel else {}); S.clips.tell(T, path); print(len(GIVEN), 'clips:', ', '.join(GIVEN))


def net(path):
    """The net for the pictures: a file of its own skin (V corners as she is bound, metres of the game; F; J; W; joints: their names). It is there from the blow of `net_falls` until the ropes burst."""
    z = np.load(path); j = A([S.r.i(k) for k in z['joints']]); there = lambda n, t: n not in ('eat', 'listen', 'stand') and (n != 'net_falls' or t >= STRUCK + .12) and (n != 'tear_loose' or t < BURST)
    return lambda frames: {'net.P': z['V'] / G_, 'net.F': z['F'], 'net.J': j[z['J']], 'net.W': z['W'], 'net.on': A([there(f[0], f[1]) for f in frames])}


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if os.environ.get('NET'): K_.OVER = net(os.environ['NET'])
    if a[:1] == ['strip']: K_.strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: K_.film(W, *a[1:])
    elif a[:1] == ['check']: [(print(n), B_.checks(W, n), turning(W, n)) for n in a[1:]]
    elif a[:1] == ['export']: export(W, a[1])
    elif a[:1] == ['write']: write(W, a[1])
    elif a[:1] == ['reach']: reach(W, a[1:])
    else: S.make(W, a or [*(n for n in MINE if n in STATES), *(n for n in MINE if n not in STATES)])
