# SPDX-License-Identifier: MIT
"""Her clips on the ground: standing.py <folder of the clips> [name ...]. She stands on her wings: the wrists are planted like fore feet, the elbows high beside her back, the fingers folded back as half-open fans, the head low between the elbows.
A state is a set of commands that repeats (what body, neck, hands, tail want at every moment); a link leads from one state into another, or away from one and back to it, through its own keys. What her weight makes of it is ground.py's, as in the film's ending (end.py).
World: metres, 0 = `root` on the ground, x to her left, y up, z where her nose points. `root` never moves. standing.py <folder> see <clip,clip ...> <view> <out.npz>: a scene for paint.sh."""
import json, os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, show, legshape
from flight import Flight, LEGS, HZ, FPS, sm, spring, late, wander, Skin
from ground import path, chain, stretch, blend, planted, claw, SHRUG, off_floor, un, rad, deg
from rig import A, nose_up, to_left, lean_left, turn, unit, reach, between as turn_to
from stances import UP, ang, blink, turned
from shape import NECK, TAIL, SPINE
from show import PIVOT

BALL, WRIST = .14, .30                                                                      # how high the ball of a hind foot and a wrist are when they stand
OVER = legshape.NOW['ball'] - BALL if legshape.NOW else 0.                                    # so much higher the ball lies over the sole of legs of another shape
AIR = (58, 46, 34, 22)                                                                      # a fan whose hand is in the air
MOUTH = A((0, -.77, 1.95))                                                                  # the front of the mouth from the skull's joint, metres, the head as at rest
c = show.dragon(); r, q, Z = c.rig, c.q, c.size
Ln, Lt = (A([np.linalg.norm(r.tip[r.i(k)] - r.head[r.i(k)]) for k in K]) * Z for K in (NECK, TAIL))
at_rest = lambda k: r.at(k) * Z - PIVOT

LEGS['down'] = (-14, -40, 2, 17, -22)                                                       # out of the hover: they reach for the ground under her
LEGS['thrown'] = (-66, -50, -96, 12, 30)                                                   # the push behind them: stretched out behind her, the claws closed
LEGS['swept'] = (-46, -78, -64, 13, 8)                                                     # in the middle of a leap: half drawn up, still behind her
LEGS['open'] = (6, -58, 4, 13, -6)                                                          # drawn up under her in the last fall, the claws open
WORDS = dict(hold='aim', legs='trail')                                                     # these two are flight.py's names, not numbers
NECKS = dict(walk=[26, 34, 38, 34, 24, 10, -3, -12, -16, -16, -13, -10], watch=[40, 56, 64, 60, 46, 26, 6, -8, -16, -18, -15, -11], stand=[14, 28, 40, 42, 34, 18, 2, -10, -18, -22, -20, -16], still=[50, 66, 74, 68, 50, 26, 2, -14, -22, -23, -19, -14], over=[52, 64, 66, 54, 32, 4, -24, -46, -60, -66, -64, -58], drag=[62, 78, 82, 72, 48, 18, -12, -34, -48, -54, -54, -52], up=[54, 66, 72, 70, 64, 56, 50, 46, 44, 42, 40, 38],
             drawn=[78, 98, 106, 96, 70, 34, -4, -32, -46, -48, -40, -28], low=[40, 38, 24, 4, -20, -42, -52, -46, -30, -12, 0, 4], held=[54, 58, 44, 18, -14, -44, -60, -58, -42, -20, -4, 2], out=[8, 2, -6, -12, -15, -16, -15, -12, -9, -6, -4, -3], flat=[-10, -24, -33, -33, -24, -12, -3, 1, 2, 0, -2, -3], caught=[-10, -14, -8, 6, 22, 30, 28, 18, 6, -4, -10, -12],
             lie=[-10.5, -27.4, -38.9, -39.8, -30.2, -16.6, -1.7, 11.1, 19.5, 22.1, 18.9, 11.3])
TAILS = dict(walk=[-18, -20, -17, -11, -6, -2, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0], down=[-22, -24, -22, -16, -9, -3, 1, 3, 3, 2, 1, 0, 0, 0, 0, 0], high=[-6, -4, 0, 4, 7, 9, 10, 9, 7, 4, 1, -2, -4, -5, -5, -4], prop=[-32, -32, -26, -16, -7, -2, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0], rest=[-24, -28, -24, -15, -7, -2, 0, 1, 2, 3, 4, 4, 3, 1, -1, -2], slack=[-16, -22, -16, -7, -2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], lash=[-8, -6, 0, 6, 10, 11, 9, 5, 1, -3, -5, -6, -6, -5, -4, -3], low=[-20, -24, -22, -15, -8, -3, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0], whip=[0, 6, 12, 15, 14, 10, 5, 0, -4, -7, -8, -7, -5, -3, -1, 0])

# what every state says; a state changes what it needs. Hands: x, z, height over standing. mouth: where its front is; look: up, left, right ear down (degrees)
BASE = dict(high=3.05, pitch=1., roll=0., yaw=0., side=0., ahead=.55, neck=NECKS['watch'], mouth=(0, 2.75, 7.9), look=(-14, 0, 0), bend=[0.] * 12, arch=[0.] * 12, jaw=3., throat=0., lids=0., breath=0., tail=TAILS['rest'], sway=0.,
            hand_l=(4.75, 4.25, 0.), hand_r=(-4.60, 3.70, 0.), elbow_l=(.6, 2.2, -.35), elbow_r=(.6, 2.2, -.35), fan_l=(3, 1.15), fan_r=(3, 1.15), foot_l=(1.45, -1.35, 0.), foot_r=(-1.45, -1.95, 0.), heat=0., wind=1., on_l=1., on_r=1., tongue=0., cheek=0., tuck=1.6, lift=0., sweep=0., twist=0., splay=0., close=0., lag=.045, air=0., gn=1., gt=1., gf=1., follow=0., rate=0., force=0., g=1., speed=6., early=0., curl=0., sunk=0., raise_l=0., raise_r=0., back_l=0., back_r=0., laid=0., heel_l=0., heel_r=0., kick_l=0., kick_r=0., behind_l=0., behind_r=0., toes=1.7, fore_up=0., fore_on=0., tilt=0., swing=0., buffet=0., gaze=0., hang=0., drag=0., fling=0., fold_l=1., fold_r=1., hunch=0., lash=0., blow=0., broken=0., loose=0.)      # in the air: lash: the tail thrown to her left, a wave out to its end, degrees; blow, broken: flight.py's; loose: 1 = neck, head and tail don't turn at once with a trunk that is torn about, they fly on, come after it and swing through; hunch: the back rounded under a load, degrees at the shoulders; arch: how a neck that lies (`laid`) bends out of it, degrees up at each joint, the breast's end first; sunk: her breast may come so many metres nearer to the ground (she lies on her side); raise_l, back_l, raise_r, back_r: one wing alone in the air's way, up from her back and swept back, degrees; fold: how much of the way home the fingers of a wing have that lay on the ground after a blow, where a clip says it (`lies`: the second from which they stay where they lie); else they go with the hand (`on`). curl: the trunk bent to the left, breast against hips, degrees; laid: the root of the neck keeps the angles LAID, where the rider climbs on, and only its end follows the head; heel: how far a hind foot is up on its toes; kick: 1: the foot is in line with the leg, its toes spread (it kicks), under 0: its claws drawn in; toes: how high a foot must be, metres, for its toes to hang straight down


# the hind legs of 12-27 (heavy.py), each neutral here. tall 1: a foot is given by its ball, how far the heel is up and how steep each bone of the toes lies; hip: right hip sunk, turned to the left, nose up (degrees), the breast stays as it is; toe: the three bones of the front toes and the hind toe, degrees their tips are down; grip: 0 toes spread, 1 closed; point: the foot turned out; knee: how far out it goes
BASE.update(tall=0., hip=(0., 0., 0.), toe_l=(0.,) * 4, toe_r=(0.,) * 4, grip_l=0., grip_r=0., point_l=0., point_r=0., knee_l=.42, knee_r=.42, hung_l=0., hung_r=0., trail_l=(0., -1.5, 0.), trail_r=(0., -1.5, 0.), slant_l=0., slant_r=0., fits=0., stretches=0., old_l=0., old_r=0., over_l=0., over_r=0.)      # fits 1: a leg that would have to fold nearer than FOLD lets the closed toes hang less steep instead; hung 1: the foot hangs from her body, its ball at `trail` from her hip (outwards, up, ahead), heel and toes counted from her body too; slant: the ground under this foot falls away ahead by so many degrees; old: how far this leg alone goes the way of tall 0; over: its ball so many metres higher than that way has it, without being in the air


def cyc(u, P, *K, soft=.05):
    """A command that repeats after P seconds: path() through its keys, round and round."""
    n = int(round(P * HZ)); t = np.arange(n) / HZ; K = [(k[0] + j * P, *k[1:]) for j in (-2, -1, 0, 1, 2) for k in K]; v = path(np.arange(-n, 2 * n) / HZ, K, soft)[n:2 * n]; i = np.round(u * HZ).astype(int) % n; return v[i]


def breaths(u, P, n, how=1., skew=.18):
    """n breaths in P seconds, in quicker than out."""
    f = 2 * np.pi * n * u / P; return how * (.5 - .5 * np.cos(f + skew * 2 * np.sin(f)))


# ---------------------------------------------------------------------------------------------- the states: seconds, commands
def stand(u, P=7.8):
    """On her wrists, breathing, awake: the head goes slowly from one side to the other and stays a moment on what it finds; the body goes with it a little."""
    x = cyc(u, P, (.2, .10), (1.5, .95), (2.7, .88), (4.3, -.72), (5.9, -.80), (7.1, -.02), soft=.09); late_x = np.interp((u - .35) % P, np.arange(int(P * HZ) + 1) / HZ, np.r_[(v := cyc(np.arange(int(P * HZ)) / HZ, P, (.2, .10), (1.5, .95), (2.7, .88), (4.3, -.72), (5.9, -.80), (7.1, -.02), soft=.09)), v[:1]])
    y = cyc(u, P, (.3, .20), (1.6, -.12), (2.9, -.02), (4.5, -.22), (6.0, .06), (7.2, .24), soft=.09); b = breaths(u, P, 2)
    return dict(high=3.05 + .05 * b, pitch=1. + .8 * b, roll=-1.5 * late_x, yaw=2.2 * late_x, side=.13 * late_x, ahead=.55 + .04 * wander(u, P, 3, (1, 2)), breath=1.1 * b, mouth=np.stack([2.0 * x, 2.75 + y + .05 * b, 7.95 - .30 * x * x], 1), look=np.stack([-15 + 9 * y + .7 * wander(u, P, 5), 25 * x, 5. * x], 1), jaw=3. + 1.5 * b, lids=cyc(u, P, (0, 0), (2.92, 0), (3.02, 1), (3.10, 1), (3.30, 0), (7.0, 0), soft=.01), sway=1.5 * wander(u, P, 17, (1, 2)), fan_l=np.stack([3 + 2.2 * b + wander(u, P, 21, (1, 3)), 1.15 + 0 * u], 1), fan_r=np.stack([3 + 2.2 * b + wander(u, P, 22, (1, 3)), 1.15 + 0 * u], 1))


SHAKES = 9.2                                                                                # the second at which she shakes her wings while she waits
def waits(u, P=15.6):
    """Waiting for her rider: what `stand` is, only at rest. The head hangs lower and goes from one thing to another without hurry, the lids sink, the end of the tail stirs; once she lifts herself on her arms, throws the folded wings open by a hand and shakes them, neck and head going along like a horse's, and sinks back with a long breath. Feet and wrists stay where they are."""
    v = np.mod(u, P); b = breaths(u, P, 4, skew=.14); s = v - SHAKES; on = sm(s / .45) * (1 - sm((s - 1.15) / 1.5)); w = lambda late, f=2.1: on * np.sin(2 * np.pi * f * np.maximum(s - .12 - late, 0)) * (s > .12 + late)
    x = cyc(u, P, (.3, .05), (2.2, .80), (4.2, .72), (6.6, -.42), (8.6, -.30), (9.6, 0), (10.9, 0), (12.6, .45), (14.4, .30), soft=.14); y = cyc(u, P, (.4, -.30), (2.4, -.12), (4.4, -.34), (6.7, -.62), (8.5, -.55), (9.35, .42), (10.5, .30), (12.4, -.55), (14.3, -.50), soft=.12); up = cyc(u, P, (0, 0), (SHAKES - .5, 0), (SHAKES + .2, 1), (SHAKES + 1.3, .85), (SHAKES + 2.6, -.35), (SHAKES + 4., 0), soft=.06); tip = cyc(u, P, (0, 0), (4.6, 0), (5.15, 1), (5.7, -.75), (6.3, .35), (7.0, 0), (13.0, 0), (13.5, -.8), (14.1, .5), (14.8, 0), soft=.05)
    end = np.clip((np.arange(16) - 8) / 7, 0, 1) ** 1.3
    return dict(high=2.98 + .06 * b + .16 * up, pitch=.6 + .9 * b + 1.6 * up, roll=-1.3 * x + 1.5 * w(0), yaw=1.7 * x, side=.12 * x, ahead=.56 + .04 * wander(u, P, 3, (1, 2)), breath=1.3 * b + .9 * cyc(u, P, (0, 0), (SHAKES - .7, 0), (SHAKES, 1), (SHAKES + 1.6, .4), (SHAKES + 3., -.7), (SHAKES + 4.2, 0)), mouth=np.stack([1.7 * x + .10 * w(.12), 2.35 + .8 * y + .05 * b, 7.85 - .3 * x * x], 1), look=np.stack([-17 + 8 * y + .8 * wander(u, P, 5), 22 * x + 3. * w(.16), 4. * x + 13. * w(.12)], 1), jaw=3. + 1.4 * b + 3. * on,
                lids=cyc(u, P, (0, .22), (1.3, .20), (1.42, 1), (1.52, 1), (1.8, .12), (4.6, .24), (5.9, .30), (6.02, 1), (6.14, 1), (6.5, .20), (8.7, .10), (9.0, .55), (10.6, .55), (11.0, .1), (12.8, .34), (13.6, .40), (13.75, 1), (14.0, 1), (14.4, .26), soft=.02), tail=A(TAILS['rest']) + np.outer(5.5 * np.abs(tip), end), sway=1.7 * wander(u, P, 17, (1, 2)) + 2.6 * tip,
                fan_l=np.stack([3 + 2.3 * b + wander(u, P, 21, (1, 3)) + 9 * up + 7.5 * w(.05), 1.15 + .42 * np.maximum(up, 0) + .10 * w(.10)], 1), fan_r=np.stack([3 + 2.3 * b + wander(u, P, 22, (1, 3)) + 9 * up - 7.5 * w(.05), 1.15 + .42 * np.maximum(up, 0) - .10 * w(.10)], 1), wind=.8)


def dazed(u, P=7.8):
    """Beaten: she lies on her breast as she fell, no arm holds her up any more. The right wing is spread flat over the ground, the left arm lies beside her with the elbow down, so that nothing is between her shoulder and whoever comes from the front. The head lies on its cheek, the jaw hangs, the tongue has slipped out. Only the breath goes, deep and slow; once the eyelid comes up and sinks again, once the end of the wing jerks."""
    b = breaths(u, P, 2, skew=.10)
    return dict(high=2.33 + .07 * b, pitch=3.0 + 1.0 * b, roll=1.6 + .8 * b, yaw=1., side=.05, ahead=.60, neck=NECKS['flat'], laid=1., bend=[0, 2, 5, 9, 14, 18, 20, 19, 15, 9, 3, -2], mouth=np.stack([1.05 + 0 * u, .31 + .03 * b, 9.15 + 0 * u], 1), look=np.stack([-6. + .8 * b, -6 + 0 * u, 66 + .6 * b], 1), jaw=17. + 2.5 * b, tongue=1., cheek=1., throat=.3 * b, lids=cyc(u, P, (0, .80), (2.6, .74), (3.1, .52), (3.6, .50), (4.2, .86), (6.0, .90), soft=.06), breath=2.6 * b, tail=TAILS['slack'], sway=2.0 + .25 * wander(u, P, 17, (1,)),
                hand_l=(5.7, 1.5, 0.), hand_r=(-5.35, 3.45, 0.), elbow_l=(.8, -.5, -.9), elbow_r=(.9, .75, -.9), fan_l=np.stack([-24 + 1.2 * b, 1.25 + 0 * u], 1), fan_r=np.stack([-15 + 1.6 * b, 1.0 + 0 * u], 1), on_r=0., tuck=.12, lift=-30. + 1.5 * b, sweep=4., twist=.05, splay=3., foot_r=(-2.3, -2.6, 0.), wind=.3)


def dead_ground(u, P=5.2):
    """Dead, as she lay: nothing moves any more. The head has rolled a little further, the eyes stand half open and see nothing."""
    d = dazed(np.zeros(1)); return {**{k: np.repeat(v, len(u), 0) if getattr(v, 'ndim', 0) and len(v) == 1 else v for k, v in d.items()}, **dict(high=2.29, pitch=2.0, roll=2.6, mouth=(1.05, .27, 9.15), look=(-6., -7., 74.), jaw=21., throat=0., lids=.48, breath=-1.6, sway=2.0, lift=-31., fan_l=(-26., 1.25), wind=0.)}


LAID = A([-18.5, -34.7, -45.4, -45.6, -35.3, -21.0, -9.3, 0, 0, 0, 0, 0]), A([7.6, 11.0, 15.8, 22.0, 29.2, 33.4, 34.3, 0, 0, 0, 0, 0])      # up and to the left: the neck's joints as they lie in `dazed`, measured
LIES = [1.14, 1.44, 9.25]                                                                    # where her mouth is while she lies: the end of the neck lifted out of `dazed` without bending it sideways any further, or the spines of the crest go through the rider
def lie(u, P=7.8):
    """Lying down of her own will: belly and the root of the neck on the ground exactly as in `dazed`, but the wrists stand where they stood, the wings are folded, and the end of the neck stands up: the head is awake and looks slowly round."""
    b = breaths(u, P, 2, skew=.12); x = cyc(u, P, (.3, .15), (1.7, .95), (3.0, .80), (4.7, -.55), (6.2, -.65), (7.4, .0), soft=.10)
    return dict(high=2.50 + .06 * b, pitch=-1.5 + .6 * b, roll=1.6 + .4 * wander(u, P, 3, (1,)), yaw=1., side=.05, ahead=.60, laid=1., neck=NECKS['lie'], bend=[0, 2, 5, 9, 14, 18, 20, 19, 15, 9, 3, -2], mouth=np.stack([LIES[0] + .19 * x, LIES[1] + .05 * b, LIES[2] - .04 * x * x], 1), look=np.stack([14 + 1.5 * b + .8 * wander(u, P, 8, (1, 2)), -4 + 8.5 * x, 3 * x], 1), jaw=2.5 + 1.6 * b, throat=.12 * b, lids=cyc(u, P, (0, .10), (3.05, .10), (3.22, 1), (3.40, 1), (3.75, .14), (6.5, .12), (6.62, 1), (6.70, 1), (6.95, .10), soft=.02), breath=1.7 * b, tail=TAILS['slack'], sway=2.5 + .35 * wander(u, P, 17, (1,)),
                elbow_l=(.8, 1.6, -.55), elbow_r=(.8, 1.6, -.55), fan_l=np.stack([-1 + 1.6 * b, 1.22 + 0 * u], 1), fan_r=np.stack([-1 + 1.6 * b, 1.22 + 0 * u], 1), wind=.6)


def struggle(u, P=5.2):
    """No clip of hers any more, only the pose `dazed_in` was made out of; what she does under the net is trapped.py's. Under the net: she heaves against it with her arms, it drags her down again; she tears a hand loose and slams it down, whips her head round and snaps, screams along the ground, pulls backwards, falls on her breast. The wings are pressed down the whole time."""
    k = lambda *K, soft=.035: cyc(u, P, *K, soft=soft); lift = lambda s, e, top: (lambda g: top * np.where(g < .5, sm(g / .5), 1 - np.clip((g - .5) / .5, 0, 1) ** 2.1))(np.clip((u - s) / (e - s), 0, 1)); step = lambda s, e, top: top * np.sin(np.pi * sm(np.clip((u - s) / (e - s), 0, 1))); N = lambda *K: k(*((t, *NECKS[n]) for t, n in K), soft=.05); T_ = lambda *K: k(*((t, *TAILS[n]) for t, n in K), soft=.05); o = 0 * u; b = breaths(u, P, 4); fight = wander(u, P, 31, (17, 21, 26)) * k((0, .3), (.6, .3), (1.2, 1), (1.6, .8), (2.0, .2), (2.7, .8), (3.1, .4), (3.4, 1.), (3.9, .9), (4.5, 1), (5.0, .3))
    return dict(high=k((0, 2.62), (.45, 2.60), (1.12, 3.12), (1.50, 3.02), (1.84, 2.50), (2.2, 2.66), (2.62, 2.84), (3.0, 2.58), (3.8, 2.72), (4.4, 3.02), (4.72, 2.95), (5.02, 2.52)) + .012 * fight, pitch=k((.5, -4), (1.15, 7), (1.5, 6), (1.88, -5), (2.6, 1), (3.05, -4), (3.8, -1), (4.42, 7), (4.75, 5), (5.04, -4)) + .3 * fight, roll=k((.5, 2), (1.2, -6), (1.5, -5), (1.92, 3), (2.50, 9), (2.72, 5), (3.1, -3), (3.9, 2), (4.42, -7), (4.6, -3), (5.05, 2)) + .5 * fight, yaw=k((.6, -4), (1.35, 6), (2.0, -1), (2.72, -8), (3.4, -2), (4.4, 5), (5.0, 0)), side=k((.6, -.2), (1.3, .36), (2.6, -.46), (3.4, 0), (4.5, .28)), ahead=k((.55, .15), (1.2, .75), (1.85, .35), (2.7, .45), (3.3, 1.05), (3.9, .95), (4.5, -.05), (5.0, .30)),
                neck=N((.05, 'low'), (.55, 'low'), (1.2, 'still'), (1.5, 'still'), (1.9, 'low'), (2.3, 'low'), (2.62, 'watch'), (3.0, 'low'), (3.35, 'out'), (3.9, 'out'), (4.42, 'drawn'), (4.7, 'drawn'), (5.05, 'low')), mouth=k((.05, -.30, .80, 8.2), (.55, -.75, .62, 8.0), (1.15, 1.0, 3.05, 7.6), (1.48, 1.5, 2.75, 7.5), (1.90, .75, .62, 8.4), (2.25, -.3, 1.0, 8.2), (2.60, -2.2, 2.1, 7.3), (2.92, -1.4, 1.05, 8.0), (3.30, .1, 1.30, 9.2), (3.88, .6, 1.45, 9.1), (4.40, 1.0, 3.0, 7.1), (4.70, .1, 2.8, 7.0), (5.02, -.3, .70, 8.1), soft=.028) + np.stack([.05 * fight, .02 * fight, o], 1), look=k((.05, -14, -4, -6), (.55, -20, -14, -14), (1.15, 16, 18, 12), (1.48, 8, 30, 20), (1.90, -16, 12, 8), (2.25, -12, -8, -10), (2.60, 6, -46, -26), (2.92, -14, -26, -12), (3.30, 12, 3, 0), (3.88, 15, 9, 9), (4.40, 18, 12, 18), (4.70, 12, -8, -16), (5.02, -14, -6, -8), soft=.028) + np.stack([1.0 * fight, 1.6 * fight, 2.2 * fight], 1),
                jaw=k((.05, 9), (.55, 7), (1.10, 35), (1.45, 24), (1.86, 5), (2.2, 11), (2.56, 42), (2.68, 5), (2.95, 14), (3.28, 42), (3.85, 40), (4.12, 10), (4.45, 28), (4.75, 16), (5.02, 6), soft=.02), throat=k((.2, 0), (1.1, .5), (1.6, 0), (3.2, .7), (3.9, .5), (4.2, 0)), lids=k((0, .2), (.4, 0), (1.80, 0), (1.90, .9), (2.05, .1), (2.62, 0), (2.70, .7), (2.85, 0), (4.95, 0), (5.04, .8), soft=.012), breath=1.2 * b, bend=np.outer(k((.6, -.5), (1.3, .8), (2.0, -.4), (2.6, .6), (3.3, 0), (4.5, -.8)), np.sin(np.linspace(0, np.pi, 12)) * 14),
                tail=T_((.1, 'whip'), (.6, 'high'), (1.2, 'down'), (1.9, 'high'), (2.6, 'whip'), (3.3, 'down'), (3.9, 'high'), (4.5, 'down')), sway=k((.2, 3.2), (.95, -3.6), (1.7, 2.6), (2.45, -4.2), (3.1, 3.8), (3.9, -2.4), (4.6, 1.8)),
                hand_l=np.stack([4.75 + o, 4.25 + o, lift(2.18, 2.62, .95)], 1), hand_r=np.stack([-4.60 + o, 3.70 + o, lift(4.02, 4.46, .85)], 1), foot_l=np.stack([1.45 + o, -1.35 + o, step(.70, 1.02, .32)], 1), foot_r=np.stack([-1.45 + o, -1.95 + o, step(3.05, 3.38, .34)], 1), fan_l=np.stack([-11 + 2.4 * fight + k((.6, -2), (1.2, 4), (1.9, -3), (3.0, 0), (4.4, 3)), .86 + o], 1), fan_r=np.stack([-11 - 2.2 * fight + k((.6, -2), (1.3, 3), (1.9, -3), (3.0, 0), (4.5, 4)), .86 + o], 1), wind=.7, stamps=[(1.84, 0, .7), (2.62, 1, 1.1), (4.46, -1, 1.0), (5.02, 0, .7)])


def eat(u, P=7.8):
    """At the bait: teeth in, a pull with neck and shoulders, a wrench to the side until it gives; then the head comes up a little and she swallows. Twice, never alike; a hand holds the food down in between."""
    k = lambda *K, soft=.04: cyc(u, P, *K, soft=soft); N = lambda *K: k(*((t, *NECKS[n]) for t, n in K), soft=.06); o = 0 * u; b = breaths(u, P, 3); tug = k((0, 0), (.62, 0), (.75, 1), (1.45, 1), (1.62, 0), (4.35, 0), (4.5, 1), (5.45, 1), (5.62, 0)); worry = tug * np.sin(2 * np.pi * 2.5 * u * round(P * 2.5) / (P * 2.5))
    return dict(high=k((.15, 2.72), (.55, 2.66), (1.25, 2.94), (1.60, 2.90), (2.5, 2.98), (3.4, 2.88), (4.25, 2.66), (5.1, 2.96), (5.6, 2.90), (6.6, 3.0), (7.3, 2.86)) + .02 * b, pitch=k((.45, -7), (1.3, 1), (1.7, -1), (2.6, 1), (3.5, -3), (4.2, -8), (5.2, 2), (5.7, -1), (6.6, 1), (7.4, -4)) + .8 * worry, roll=k((.5, 1), (1.3, 4), (2.4, 0), (4.3, -2), (5.0, -5), (5.5, -3), (6.6, 1)) + 1.1 * worry, yaw=k((.5, 2), (1.4, -4), (2.6, 0), (4.3, -2), (5.3, 5), (6.6, 0)), side=k((.5, .1), (1.4, .25), (2.6, 0), (4.3, -.1), (5.2, -.3), (6.6, 0)), ahead=k((.45, .62), (1.3, .15), (1.7, .20), (2.6, .32), (3.6, .45), (4.25, .66), (5.2, .02), (5.7, .15), (6.6, .32), (7.4, .48)),
                neck=N((.35, 'over'), (.8, 'over'), (1.45, 'drag'), (1.8, 'drag'), (2.5, 'stand'), (3.3, 'stand'), (4.15, 'over'), (4.6, 'over'), (5.4, 'drag'), (5.7, 'drag'), (6.5, 'stand'), (7.2, 'stand')), mouth=k((.30, .10, .42, 6.85), (.62, .06, .38, 6.82), (1.10, -.15, .62, 6.55), (1.50, -.45, 1.05, 6.25), (1.68, -.50, 1.75, 6.15), (2.35, -.15, 2.35, 6.55), (2.95, .05, 2.25, 6.75), (3.60, .20, 1.45, 7.0), (4.10, .15, .42, 7.0), (4.38, .15, .36, 6.95), (4.85, .45, .65, 6.6), (5.40, .75, 1.10, 6.2), (5.58, .75, 1.85, 6.1), (6.25, .25, 2.45, 6.5), (6.85, .05, 2.30, 6.7), (7.45, .05, 1.35, 6.95), soft=.03) + np.stack([.16 * worry, .03 * worry, o], 1),
                look=k((.30, -58, -8, -5), (.62, -60, -6, 4), (1.10, -56, 4, 14), (1.50, -46, 12, 24), (1.70, -20, 14, 16), (2.10, 8, 5, 6), (2.55, 12, 0, 2), (3.05, -4, -2, 0), (3.60, -36, 2, 0), (4.10, -60, 6, 4), (4.38, -60, 4, -4), (4.85, -54, -6, -16), (5.40, -44, -16, -26), (5.60, -18, -16, -16), (6.0, 10, -6, -5), (6.45, 14, 0, 0), (6.95, -6, 2, 0), (7.45, -38, -4, -2), soft=.03) + np.stack([o, 3 * worry, 9 * worry], 1),
                jaw=k((.02, 26), (.20, 38), (.36, 9), (.8, 8), (1.45, 9), (1.75, 13), (1.98, 24), (2.12, 7), (2.32, 18), (2.48, 5), (3.3, 4), (3.75, 20), (3.98, 38), (4.14, 9), (4.6, 8), (5.4, 9), (5.66, 14), (5.86, 26), (6.0, 7), (6.2, 20), (6.36, 5), (7.2, 5), soft=.018), throat=k((2.2, 0), (2.62, 1.2), (3.0, 0), (6.1, 0), (6.52, 1.2), (6.9, 0)), lids=k((.2, 0), (.30, .7), (.7, .3), (1.3, .5), (1.7, 0), (2.5, 0), (2.62, .8), (2.8, 0), (4.0, 0), (4.10, .7), (4.6, .3), (5.2, .5), (5.6, 0)), breath=1.2 * b, tail=TAILS['rest'], sway=k((.6, 1.2), (1.6, -1.6), (3.2, 1.2), (4.6, -1.8), (5.9, 1.6), (7.0, -.4)), hand_r=np.stack([-4.6 + o, 3.7 + o, (lambda g: .55 * np.where(g < .5, sm(g / .5), 1 - np.clip((g - .5) / .5, 0, 1) ** 2.1))(np.clip((u - 3.02) / .44, 0, 1))], 1), stamps=[(3.46, -1, .55)],
                fan_l=np.stack([1 + 1.5 * b + 1.5 * worry, 1.12 + o], 1), fan_r=np.stack([1 + 1.5 * b - 1.5 * worry, 1.12 + o], 1))


def listen(u, P=3.12):
    """The only warning: the head is up, high over the shoulders, and nothing moves. Once it turns, quick as a bird's, and stands still again."""
    x = cyc(u, P, (0, -1), (1.30, -1), (1.46, 1), (2.90, 1), (3.06, -1), soft=.012); y = spring(np.tile(x, 1), 16., .7) if len(u) > 1 else x; b = breaths(u, P, 1)
    return dict(high=3.22 + .012 * b, pitch=3.5 + .2 * b, roll=0., yaw=.8 * x, ahead=.42, neck=NECKS['up'], mouth=np.stack([.55 * x + .25, 5.15 + .02 * b, 6.95 + 0 * u], 1), look=np.stack([-7. + 0 * u, 15 * x + 6, 5 * x], 1), jaw=1.2, lids=0., breath=.35 * b, tail=TAILS['high'], sway=.5 * wander(u, P, 17, (1,)), fan_l=(6, 1.2), fan_r=(6, 1.2), wind=.6)


def other(link):
    """The same to the other side."""
    a, b, end, K = link; flip = dict(roll=(-1,), yaw=(-1,), curl=(-1,), side=(-1,), sway=(-1,), fling=(-1,), mouth=(-1, 1, 1), look=(1, -1, -1)); out = {}
    for k, v in K.items():
        n = k[:-1] + {'l': 'r', 'r': 'l'}[k[-1]] if k.endswith(('_l', '_r')) else k; out[n] = [x if isinstance(x, str) or isinstance(x[2 if len(x) > 4 else 1], str) or len(x) == 4 and isinstance(x[2], str) else (*x[:2], -x[2], *x[3:]) if len(x) > 4 else (x[0], -x[1], *x[2:]) for x in v] if k[:4] in ('hand', 'foot') else [(t, -s, h) for t, s, h in v] if k == 'stamps' else [(x[0], *(x[1:] if isinstance(x[1], str) else [p * q for p, q in zip(flip[k], x[1:])])) for x in v] if k in flip else v
    return a, b, end, out


FLYING = dict(high=PIVOT[1], ahead=0., pitch=0., air=1., gn=0., gt=0., gf=0., on_l=0., on_r=0., follow=1., tuck=0., speed=26., jaw=2., wind=1.25)


def strike(u, P=3.9):
    """Down onto the bait: wings drawn in to an M, the head on its aim, the hind legs already under her with open claws."""
    return dict(FLYING, tuck=.95, g=.5, speed=50., jaw=cyc(u, P, (.3, 3), (1.4, 9), (2.6, 4)), hold='aim', legs='open')


def beats(u): return dict(FLYING, rate=clips.SLOW, force=1., hold='glide', legs='trail')      # clips.py makes this one; it is only what rise_up leads to


# ---------------------------------------------------------------------------------------------- walking: wrists and hind feet, one after the other on the same side, then on the other, as elephants and crocodiles do
STRIDE, WALKS, TURNS = 2.1, 1.75, 20.                                                       # seconds from one step of a foot to its next, metres a second, degrees a second on the spot
STEPS = dict(foot_l=(0., 1.38, -1.52, .66, .34), hand_l=(.25, 4.45, 4.00, .64, .80), foot_r=(.5, -1.38, -1.52, .66, .34), hand_r=(.75, -4.45, 4.00, .64, .80))      # when in a stride it is set down, where it is when her weight is over it, how much of the stride it stands, how high it goes


def goes(t, v, w):
    """Where the mod has her after t seconds of an even walk, v metres a second, w degrees a second to the left: to her left, ahead, heading (degrees)."""
    h = rad(w) * t; r_ = v / rad(w) if abs(w) > 1e-6 else 0; return np.stack([r_ * (1 - np.cos(h)) if r_ else 0 * t, r_ * np.sin(h) if r_ else v * t, deg(h)], -1)


def steps(t, root, at=0., first=None, last=None):
    """Where wrists and feet are, seen from `root`: whoever stands stays where it is on the ground, whatever root does; whoever goes is carried from there to where her weight will be over it. root(t): to the left, ahead, heading. at: the second at which a stride begins. first: (second, where they stand before): no foot leaves before that. last: (second, where they stand in the end): no foot leaves after that.
    -> hand_l ... foot_r (across, along, height), heel_l, heel_r (degrees the heel is up)"""
    out = {}; here = root(t); turned_ = lambda p, h: np.stack([p[..., 0] * np.cos(rad(h)) + p[..., 1] * np.sin(rad(h)), p[..., 1] * np.cos(rad(h)) - p[..., 0] * np.sin(rad(h))], -1)      # a point beside her, out into the world
    for k, (when, x, z, duty, top) in STEPS.items():
        N = np.arange(int(np.floor((t[0] - at) / STRIDE)) - 2, int(np.ceil((t[-1] - at) / STRIDE)) + 3); down = at + (N + when) * STRIDE; up = down + duty * STRIDE; mid = root(down + duty * STRIDE / 2); W = mid[:, :2] + turned_(np.tile(A((x, z)), (len(N), 1)), mid[:, 2]); swing = down - (1 - duty) * STRIDE
        if first is not None: m = swing < first[0]; W[m] = first[1][k][:2]
        if last is not None: m = np.flatnonzero(swing <= last[0]); m = np.arange(len(N)) >= m[-1]; e = root(np.array([1e3]))[0]; W[m] = e[:2] + turned_(A(last[1][k][:2])[None], e[2:3])[0]
        i = np.clip(np.searchsorted(swing, t, 'right') - 1, 0, len(N) - 1); g = np.clip((t - swing[i]) / (down[i] - swing[i]), 0, 1); was = W[np.maximum(i - 1, 0)]; e = g * g * (3 - 2 * g); e = .6 * e + .4 * sm(g); far = np.linalg.norm(W[i] - was, axis=1); lift_ = top * np.clip(far / 1.2, 0, 1) * np.sin(np.pi * g ** (1.25 if k[:4] == 'hand' else 1.1))
        P = was + (W[i] - was) * e[:, None]; d = P - here[:, :2]; rel = turned_(d, -here[:, 2]); rel[:, 0] += np.sign(x) * (.45 if k[:4] == 'hand' else .06) * np.clip(far / 2.5, 0, 1) * np.sin(np.pi * g) ** 2; out[k] = np.c_[rel, lift_]
        if k[:4] == 'foot': stood = np.clip((t - down[i]) / (duty * STRIDE), 0, 1); step = np.clip(np.linalg.norm(W[np.minimum(i + 1, len(N) - 1)] - W[i], axis=1) / 2.5, 0, 1); mine = np.clip(far / 2.5, 0, 1); out['heel_' + k[-1]] = np.where(g < 1, mine * (34 * (1 - sm(g / .75)) - 9 * np.sin(np.pi * np.clip((g - .45) / .55, 0, 1)) ** 2), step * 34 * sm((stood - .48) / .52))[:, None]
    return out


def gait(u, P=2 * STRIDE, v=WALKS, w=0.):
    """Slow and heavy: she throws her weight over the arm that stands, the free wrist swings wide and low past it and strikes, and that shoulder sinks under her; hips and tail go the other way, the head hangs on the long neck and stays quiet above it. No stamp shakes her: the rider kneels on that neck, and a jolt at every step was up to 5 g there; `high` lets her sink into each step instead."""
    f = 2 * np.pi * u / STRIDE; c_ = lambda ph, k=1: np.cos(k * f - 2 * np.pi * k * ph); go = v / WALKS; lean_ = np.clip(w / 20., -1, 1); b = breaths(u, P, 2); s2 = wander(u, P, 5, (1,)); o = 0 * u
    return dict(steps(u, lambda t: goes(t, v, w)), high=3.02 - .11 * c_(.33, 2), pitch=1.2 + 1.5 * c_(.22, 2), roll=3.6 * c_(.05) - 2. * lean_, yaw=-3. * c_(.24) + 3. * lean_, curl=6. * c_(.24) + 5. * lean_, side=-.32 * c_(.08) + .10 * lean_, ahead=.62 + .08 * c_(.12, 2), neck=NECKS['walk'], bend=np.outer(c_(.20), np.sin(np.linspace(0, np.pi, 12))) * 5., mouth=np.stack([-.34 * c_(.16) + 1.9 * lean_ + .10 * s2, 2.80 + .08 * c_(.46, 2) + .05 * s2, 8.85 - .25 * abs(lean_) + o], 1), look=np.stack([-14 + 3. * c_(.52, 2), 4. * c_(.64) + 17 * lean_ + 2. * s2, 3.2 * c_(.16) + 2 * lean_], 1), jaw=3.5 + 2 * b, breath=1.3 * b, tail=TAILS['walk'], sway=1.8 * c_(.30) - 2.2 * lean_,
                fan_l=np.stack([4 + 3. * c_(.2), 1.15 + .05 * c_(.1)], 1), fan_r=np.stack([4 + 3. * c_(.7), 1.15 + .05 * c_(.6)], 1), elbow_l=np.stack([.6 + .45 * c_(.05), 2.2 + o, -.35 - .25 * c_(.05)], 1), elbow_r=np.stack([.6 + .45 * c_(.55), 2.2 + o, -.35 - .25 * c_(.55)], 1), toes=2.5, wind=.6)


def leap_air(u, P=1.0):
    """In the middle of a leap: the great stroke is done and the wings carry her, a little raised, the legs still behind her, the head on the place where she will come down."""
    return dict(FLYING, tuck=.10, lift=9., sweep=6., g=1.1, speed=15., jaw=16., hold='aim', legs='swept', wind=.9)


STATES = dict(leap_air=(leap_air, 1.0), walk=(gait, 2 * STRIDE), walk_left=(lambda u: gait(u, w=14.), 2 * STRIDE), walk_right=(lambda u: gait(u, w=-14.), 2 * STRIDE), turn_left=(lambda u: gait(u, v=0., w=TURNS), 2 * STRIDE), turn_right=(lambda u: gait(u, v=0., w=-TURNS), 2 * STRIDE), strike=(strike, 3.9), stand=(stand, 7.8), dazed=(dazed, 7.8), dead_ground=(dead_ground, 5.2), lie=(lie, 7.8), waits=(waits, 15.6), struggle=(struggle, 5.2), eat=(eat, 7.8), listen=(listen, 3.12))
def hovers(u): return dict(FLYING, rate=clips.HARD, force=1.34, hold='hover', legs='hang', speed=8.)      # clips.py makes this one too; `land` comes out of it


def drives(u): return dict(FLYING, rate=1 / clips.ride.STRONG, force=1.3, hold='fast', legs='stream', speed=36.)      # ride.py makes this one, the hard beat under a rider's hand


OTHERS = dict(beat=(beats, 7.8), hover=(hovers, 7.8), ride_drive=(drives, 2 * clips.ride.STRONG)); BEGINS = dict(beat=0., ride_drive=clips.ride.RISES)      # and where in a beat such a loop begins
of = lambda n: STATES[n] if n in STATES else OTHERS[n]
N_ = NECKS


# ---- how the mod moves her while she comes down and goes up: HuntWay's curve and its nose, HuntNumbers' numbers. Metres up and ahead of where she stands, and degrees nose up
LANDS, CROUCH, RISE = 1.9, .9, 3.4
soft5 = lambda x: (lambda s: s ** 3 * (s * (6 * s - 15) + 10))(np.clip(x, 0, 1))


def hermite(t, lasts, a, va, b, vb): s = (t / lasts)[:, None]; return A(a) * (2 * s ** 3 - 3 * s ** 2 + 1) + A(va) * lasts * (s ** 3 - 2 * s ** 2 + s) + A(b) * (3 * s ** 2 - 2 * s ** 3) + A(vb) * lasts * (s ** 3 - s ** 2)


def chased(want, first, most=130.):
    """She turns no faster than the mod lets her (HuntNumbers.TurnsMost)."""
    out = np.empty(len(want)); x = first
    for i, w in enumerate(want): x += np.clip(w - x, -most / HZ, most / HZ); out[i] = x
    return out


def nosed(want, most):
    """Her nose as the mod turns it for whoever rides her (OwnFeet.Hangs): six times a second what is missing, and never faster than `most`."""
    out = np.empty(len(want)); x = 0.; e = 1 - np.exp(-6 / HZ)
    for i, w in enumerate(want): x += np.clip((w - x) * e, -most[i] / HZ, most[i] / HZ); out[i] = x
    return out


def lands(T):
    t = np.clip(T, 0, LANDS); a, va, b, vb = (20. - PIVOT[1], -9.2 - PIVOT[2]), (-8., 13.), (0., 0.), (-2.5, .5); P = hermite(t, LANDS, a, va, b, vb) + np.outer(np.minimum(T, 0), va); v = np.gradient(hermite(np.r_[t, LANDS], LANDS, a, va, b, vb), axis=0)[:-1]; go = (T > 0) & (T < LANDS); steep = np.where(go, deg(np.arctan2(v[:, 0], np.maximum(v[:, 1], 1e-9))), deg(np.arctan2(-8, 13))); s = t / LANDS; w = soft5(s / .4)
    return P, chased((steep * (1 - w) + 34 * w) * (1 - soft5((s - .6) / .4)), steep[0])


LEAP, OFF_, DOWN_, HIGH_ = 20., 1.0, .90, 3.3                                                  # a leap as it is drawn: metres; the second of `leap_off` at which the feet leave the ground; that of `leap_land` at which they strike; how high the feet get
LUNGE = 6.5                                                                                 # a lunge: metres
FLIES = 1.65                                                                                # seconds from the one to the other, when `leap_land` follows on `leap_off` directly


def leapt(x):
    """x: 0 as the feet leave, 1 as they strike. -> which share of the way is done, metres the feet are up. She is thrown up fast, the stroke carries her over the top, and she falls the rest."""
    y = np.clip(np.asarray(x, float), 0, 1); u = np.linspace(0, 1, 400); v = np.interp(u, (0, .10, .32, .62, 1), (.45, .98, 1.14, 1.08, .66)); w = np.r_[0, np.cumsum((v[1:] + v[:-1]) / 2)]; top_ = .47; return np.interp(y, u, w / w[-1]), HIGH_ * np.where(y < top_, 1 - np.maximum(1 - y / top_, 0) ** 2.1, 1 - (np.maximum(y - top_, 0) / (1 - top_)) ** 2.05)


def leap_rows(a, b, at):
    t = np.unique(np.round(np.r_[np.arange(a, b + .001, .05), b], 3)); s_, h = leapt((t - at) / FLIES); return np.round(np.c_[t, s_, h], 3).tolist()


LEAPS = dict(leap_off=lambda: leap_rows(OFF_, OFF_ + .75, OFF_), leap_land=lambda: leap_rows(0., DOWN_, DOWN_ - FLIES))      # for the table
def leaps_off(T): s_, h = leapt((T - OFF_) / FLIES); return np.stack([h, LEAP * s_], 1), 0 * T
def leaps_down(T): s_, h = leapt((T - DOWN_ + FLIES) / FLIES); return np.stack([h, LEAP * (s_ - 1)], 1), 0 * T


def rises(T):
    t = np.clip(T - CROUCH, 0, RISE); b, vb = (32., 40.), (7., 21.); P = hermite(t, RISE, (0., 0.), (0., 0.), b, vb) + np.outer(np.maximum(T - CROUCH - RISE, 0), vb); v = np.gradient(P, axis=0); steep = np.where(T > CROUCH, deg(np.arctan2(v[:, 0], np.maximum(v[:, 1], 1e-9))), 0); return P, chased(np.clip(steep, -78, 40), 0.)


def ends(T, K, soft=.10):
    """A way that is over at its last key: (second, metres or degrees a second) as in path(), summed up, 0 at the end."""
    v = path(T, K, soft); v = v.reshape(len(T)); w = np.r_[0, np.cumsum((v[1:] + v[:-1]) / 2)] / HZ; return w - w[-1]


HANGS = [-50, -50, -48, -45, -41, -37, -33, -30, -28, -27, -28, -30, -32, -33, -34, -34]          # the tail in the hover, as the world sees it: she stands on it in the air
LOW_ = [-50, -50, -48, -44, -38, -32, -26, -21, -17, -14, -11, -9, -7, -6, -5, -5]                  # and when the ground comes near: its end swings up
LAST_ = [-40, -34, -26, -16, -7, -1, 3, 5, 6, 6, 5, 4, 3, 2, 1, 1]                             # and lies along the ground as the feet take her
TOUCH = dict(land=3.0, land_beat=3.75)                                                      # the second at which her hind feet are on the ground


def settles(n):
    """Out of the air down to where she stands: metres up and ahead from there, and the nose. `land`: out of the hover, she sinks and brakes with two strokes. `land_beat`: out of a slow beat, 14 m/s; she sets herself up against the air and brakes with the second stroke. When the feet stand the trunk is still up, and its weight brings it down over them."""
    U = TOUCH[n]; up, go, nose = dict(land=([(-9, -2.4), (0, -2.4), (1.2, -1.7), (2.1, -2.9), (2.5, -2.8)], [(-9, 2.), (0, 2.), (1.6, 2.)], [(-9, 40), (1.6, 40)]), land_beat=([(-9, -1.6), (0, -1.6), (1.4, -2.7), (2.7, -2.9), (3.2, -2.8)], [(-9, 14.), (0, 14.), (1.2, 13.), (2.6, 6.8)], [(-9, 3), (.7, 3), (2.4, 35)]))[n]
    return lambda T: (np.stack([ends(T, up + [(U, -1.9), (U + .5, -1.), (U + 1.35, 0), (12, 0)]), ends(T, go + [(U, 1.7), (U + 1.4, 0), (12, 0)])], 1), path(T, nose + [(U - .4, 45), (U + .1, 43), (U + .6, 34), (U + 1.05, 15), (U + 1.5, 0), (12, 0)], .06).reshape(len(T)))


def shakes(a, b, how, seed, f=(5, 7, 9.5)):
    """A trembling between two seconds, in all the numbers of a command: how much of each."""
    g = np.random.default_rng(seed); ph = g.uniform(0, 7, (len(f), len(how))); return lambda T: (np.sin(2 * np.pi * A(f)[None, :, None] * T[:, None, None] + ph[None]).mean(1) * A(how)[None]) * (sm((T - a) / .15) * (1 - sm((T - b) / .2)))[:, None]


def shaken(T, late_, a=2.86, lasts=1.15, f=3.1):
    """Shaking herself dry, from the head to the hips: each part a little later than the one before."""
    u = T - a - late_; return (sm(u / .16) * (1 - sm((u - lasts + .45) / .45)) * np.sin(2 * np.pi * f * np.maximum(u, 0)))[:, None]


# link: from, to, seconds, what changes when. Hands and feet: (leaves, stands, x, z, how high) or (leaves, stands, 'B', how high)
LINKS = dict(
    # the last blow: her head is thrown up with a scream, she sways, and the right arm slips away outwards; the breast strikes the ground, the right wing falls flat beside her, then neck and head come down like a tree, bounce once and roll onto the cheek; the jaw gives way, a long breath goes out
    dazed_in=('stand', 'dazed', 3.4, dict(laid=[(0, 0), (1.30, 0), (2.0, 1), (3.4, 1)], cheek=[(0, 0), (1.4, 0), (2.1, 1), (3.4, 1)], unroll=[(1.05, 1.72)], tongue=[(0, 0), (1.75, 0), (2.5, 1), (3.4, 1)], high=[(0, 'A'), (.14, 3.12), (.42, 3.34), (.80, 3.06), (.98, 3.0), (1.30, 2.24), (1.52, 2.48), (1.78, 2.32), (2.3, 'B'), (3.4, 'B')], pitch=[(0, 'A'), (.30, 7), (.60, 8), (.95, 5), (1.30, -3), (1.55, 4), (1.9, 'B'), (3.4, 'B')], roll=[(0, 'A'), (.24, -13), (.60, 4), (.95, 13), (1.30, 9), (1.55, -1), (2.0, 'B'), (3.4, 'B')], yaw=[(0, 'A'), (.28, 13), (.70, 3), (1.3, -3), (2.1, 'B'), (3.4, 'B')], side=[(0, 'A'), (.26, .85), (.62, .30), (1.0, -.75), (1.35, -.35), (2.1, 'B')], ahead=[(0, 'A'), (.30, -.10), (.75, .10), (1.32, .75), (2.0, 'B')],
        neck=[(0, 'A'), (.32, N_['up']), (.80, N_['up']), (1.15, N_['watch']), (1.62, N_['flat']), (3.4, 'B')], bend=[(0, 'A'), (.9, [0.] * 12), (1.62, 'B')], mouth=[(0, 'A'), (.30, 1.5, 4.5, 6.6), (.62, .4, 4.75, 6.6), (.96, -.8, 4.2, 7.2), (1.30, .1, 2.9, 8.6), (1.62, 1.05, .30, 9.2), (1.77, 1.05, .74, 9.15), (1.95, 1.05, .32, 9.15), (2.3, 'B'), (3.4, 'B')], look=[(0, 'A'), (.28, 36, 22, 22), (.62, 34, -4, -12), (.96, 24, -12, -16), (1.30, 6, -6, 6), (1.62, -10, -8, 26), (1.80, -2, -6, 46), (2.02, -7, -6, 68), (2.3, 'B'), (3.4, 'B')], jaw=[(0, 'A'), (.10, 8), (.30, 42), (.85, 34), (1.40, 20), (1.64, 3), (1.80, 22), (2.05, 12), (2.7, 'B'), (3.4, 'B')], throat=[(0, 'A'), (.3, .8), (1.0, 0), (3.4, 'B')], lids=[(0, 0), (.10, .9), (.26, .1), (.80, .25), (1.25, .6), (1.62, 1), (1.95, .9), (2.3, .55), (2.9, .8), (3.4, 'B')], breath=[(0, 'A'), (.35, -.8), (.9, 1.6), (1.32, -1.2), (2.05, 2.6), (2.8, -.4), (3.4, 'B')],
        tail=[(0, 'A'), (.4, TAILS['whip']), (1.0, TAILS['down']), (1.45, TAILS['high']), (2.0, TAILS['slack']), (3.4, 'B')], sway=[(0, 'A'), (.4, -3.), (1.1, 3.4), (2.2, 'B')], hand_l=[(.12, .46, 5.25, 3.9, .75), (1.0, 1.34, 'B', .10)], hand_r=[(.84, 1.30, 'B', .05)], elbow_l=[(0, 'A'), (.95, 'A'), (1.40, 'B')], elbow_r=[(0, 'A'), (.8, 'A'), (1.3, 'B')], fan_l=[(0, 'A'), (.35, 16, 1.4), (.9, 4, 1.2), (1.35, 8, 1.35), (1.7, 'B')], fan_r=[(0, 'A'), (.35, 14, 1.35), (.9, 2, 1.1), (1.7, 'B')],
        on_r=[(0, 1), (.82, 1), (1.10, 0), (3.4, 0)], tuck=[(0, 'A'), (.85, 1.3), (1.18, .42), (1.55, .10), (3.4, 'B')], lift=[(0, 0), (.85, 0), (1.16, 20), (1.34, 12), (1.66, -32), (1.9, -30), (3.4, 'B')], sweep=[(0, 0), (.9, 0), (1.3, -6), (1.7, 'B')], twist=[(0, 0), (1.2, -.1), (1.6, 'B')], splay=[(0, 0), (1.2, 1), (1.6, 'B')], foot_r=[(1.02, 1.38, 'B', .10)], stamps=[(.46, 1, .9), (1.30, 0, 1.8), (1.63, 0, .4)], plus=dict(look=shakes(.30, .95, (1.5, 1.5, 2.), 11), mouth=shakes(.30, .95, (.05, .05, .03), 12)))),
    # she dies of what she has: one more breath in, the head lifts itself off the ground and trembles, the eye opens; then her strength goes, the head falls, a long breath goes out and none comes after it
    die_dazed=('dazed', 'dead_ground', 4.6, dict(laid=1., cheek=1., tongue=1., on_r=0., high=[(0, 'A'), (.25, 'A'), (1.05, 2.52), (1.35, 2.50), (1.72, 2.30), (3.2, 'B'), (4.6, 'B')], pitch=[(0, 'A'), (.25, 'A'), (1.05, 5.5), (1.35, 5.), (1.75, 1.5), (3.2, 'B'), (4.6, 'B')], roll=[(0, 'A'), (1.1, -.5), (1.4, -.5), (1.8, 3.2), (3.0, 'B'), (4.6, 'B')],
        mouth=[(0, 'A'), (.25, 'A'), (.98, 1.25, 1.30, 8.85), (1.30, 1.28, 1.22, 8.85), (1.62, 1.07, .27, 9.15), (1.74, 1.06, .44, 9.15), (1.90, 'B'), (4.6, 'B')], look=[(0, 'A'), (.25, 'A'), (1.0, 6, -8, 40), (1.30, 4, -9, 42), (1.62, -7, -7, 62), (1.78, -4, -7, 70), (2.1, 'B'), (4.6, 'B')], jaw=[(0, 'A'), (.25, 'A'), (.95, 30), (1.30, 26), (1.63, 8), (1.80, 24), (2.2, 19), (3.0, 'B'), (4.6, 'B')], throat=[(0, 'A'), (.95, .9), (1.4, .4), (2.4, 0), (4.6, 'B')], lids=[(0, 'A'), (.30, .75), (.62, .12), (1.35, .14), (1.62, .95), (2.0, .70), (3.0, 'B'), (4.6, 'B')], breath=[(0, 'A'), (.25, 'A'), (1.02, 3.0), (1.35, 2.7), (2.9, -1.7), (3.4, 'B'), (4.6, 'B')],
        lift=[(0, 'A'), (.4, 'A'), (1.05, -24), (1.40, -25), (1.75, -32), (2.4, 'B'), (4.6, 'B')], sway=[(0, 'A'), (.4, 'A'), (1.0, 1.0), (1.8, 2.3), (2.8, 'B'), (4.6, 'B')], stamps=[(1.63, 0, .35)], plus=dict(look=shakes(.62, 1.36, (1.4, 1.2, 1.6), 21), mouth=shakes(.62, 1.36, (.04, .05, .02), 22)))),
    # somebody gives her the last blow: she sees it coming, the eye opens; as it strikes the whole body jerks together, the head is thrown off the ground with open jaws, the wing scrapes over the ground; then all of it falls back at once and she is dead
    finish=('dazed', 'dead_ground', 3.0, dict(laid=1., cheek=1., tongue=1., on_r=0., high=[(0, 'A'), (.70, 'A'), (.80, 2.30), (.95, 2.74), (1.10, 2.72), (1.42, 2.27), (1.58, 2.36), (1.9, 'B'), (3.0, 'B')], pitch=[(0, 'A'), (.78, 'A'), (.96, 8), (1.12, 7), (1.45, .5), (1.9, 'B'), (3.0, 'B')], roll=[(0, 'A'), (.78, 'A'), (.95, -6), (1.12, -4), (1.48, 4.5), (2.1, 'B'), (3.0, 'B')],
        mouth=[(0, 'A'), (.76, 'A'), (.98, 1.35, 2.25, 8.45), (1.14, 1.30, 2.10, 8.5), (1.46, 1.06, .27, 9.15), (1.58, 1.05, .55, 9.15), (1.74, 'B'), (3.0, 'B')], look=[(0, 'A'), (.76, 'A'), (.96, 24, -14, 18), (1.14, 18, -12, 24), (1.46, -8, -7, 58), (1.60, -3, -7, 70), (1.9, 'B'), (3.0, 'B')], jaw=[(0, 'A'), (.78, 'A'), (.92, 44), (1.14, 38), (1.47, 6), (1.64, 26), (2.0, 19), (2.5, 'B'), (3.0, 'B')], throat=[(0, 'A'), (.9, .9), (1.4, .3), (2.2, 0), (3.0, 'B')], lids=[(0, 'A'), (.18, .8), (.40, .10), (.78, .06), (.86, .7), (.98, .05), (1.30, .2), (1.47, .95), (1.8, .65), (2.4, 'B'), (3.0, 'B')], breath=[(0, 'A'), (.5, 1.6), (.80, 1.8), (.92, -.8), (1.2, .8), (2.3, -1.8), (3.0, 'B')],
        lift=[(0, 'A'), (.78, 'A'), (.98, -12), (1.15, -14), (1.48, -33), (1.9, 'B'), (3.0, 'B')], tuck=[(0, 'A'), (.78, 'A'), (.98, .42), (1.2, .36), (1.8, 'B'), (3.0, 'B')], fan_l=[(0, 'A'), (.78, 'A'), (.95, -6, 1.05), (1.2, -10, 1.1), (1.55, -27, 1.28), (3.0, 'B')], tail=[(0, 'A'), (.78, 'A'), (1.0, TAILS['high']), (1.5, 'B'), (3.0, 'B')], sway=[(0, 'A'), (.78, 'A'), (1.0, -1.6), (1.5, 2.8), (2.2, 'B'), (3.0, 'B')], stamps=[(1.43, 0, .9), (1.47, 0, .3)], plus=dict(look=shakes(.80, 1.18, (2., 2., 2.5), 23)))),
    # she comes to: the lids first, a deep breath, the head rises and sways and sinks again; she shakes it, sets one hand and then the other under her and tears herself up, screaming, for there is somebody on her neck
    dazed_out=('dazed', 'stand', 4.5, dict(laid=[(0, 1), (.62, 1), (1.7, 0), (4.5, 0)], cheek=[(0, 1), (.62, 1), (1.5, 0), (4.5, 0)], tongue=[(0, 1), (.7, 1), (1.3, 0), (4.5, 0)], on_r=[(0, 0), (1.55, 0), (2.50, 1), (4.5, 1)], tuck=[(0, 'A'), (.85, .12), (1.20, .32), (2.20, 1.4), (2.45, 1.5), (4.5, 'B')], lift=[(0, 'A'), (.95, -28), (1.7, -20), (2.2, 2), (2.6, 0), (4.5, 0)], sweep=[(0, 'A'), (1.5, 4), (2.5, 0), (4.5, 0)], twist=[(0, 'A'), (2.2, 0), (4.5, 0)], splay=[(0, 'A'), (2.2, 0), (4.5, 0)], foot_r=[(3.12, 3.46, 'B', .3)], unroll=[(.62, 1.95)], high=[(0, 'A'), (.9, 'A'), (1.3, 2.62), (1.75, 2.52), (2.2, 2.60), (2.62, 2.66), (3.0, 2.70), (3.58, 3.40), (3.95, 3.12), (4.5, 'B')], pitch=[(0, 'A'), (.8, 'A'), (1.3, 1), (1.8, -3), (2.7, -3), (3.0, -1), (3.58, 7), (3.98, 3), (4.5, 'B')], roll=[(0, 'A'), (.8, 'A'), (1.4, -2), (2.3, 3), (2.5, 5), (2.9, -6), (3.3, 0), (3.6, 4), (3.95, -3), (4.5, 'B')], yaw=[(0, 'A'), (1.5, 'A'), (2.6, -3), (3.4, 4), (3.8, -3), (4.5, 'B')], side=[(0, 'A'), (.8, 'A'), (2.45, .28), (2.9, -.28), (3.5, .1), (4.5, 'B')], ahead=[(0, 'A'), (.8, 'A'), (2.2, .5), (3.0, .75), (3.5, .25), (4.5, 'B')],
        neck=[(0, 'A'), (.6, 'A'), (1.85, N_['stand']), (2.4, N_['stand']), (2.95, N_['watch']), (3.60, N_['up']), (3.95, N_['up']), (4.5, 'B')], bend=[(0, 'A'), (.7, 'A'), (1.6, [0.] * 12), (4.5, 'B')], mouth=[(0, 'A'), (.68, 'A'), (1.25, .75, 1.25, 8.75), (1.80, -.15, 1.85, 8.5), (2.15, 0, 1.9, 8.4), (2.65, 0, 1.75, 8.4), (3.0, .1, 1.6, 8.35), (3.60, .45, 4.5, 7.0), (3.84, -.45, 4.6, 7.0), (4.10, .1, 3.8, 7.3), (4.5, 'B')], look=[(0, 'A'), (.72, 'A'), (1.25, 0, 8, 13), (1.60, 3, -4, -6), (1.85, -8, -7, -6), (2.10, -8, 0, 0), *((2.14 + .085 * i, -9, (10 if i % 2 else -10) * a, (26 if i % 2 else -26) * a) for i, a in enumerate((.5, .9, 1, .9, .7, .4))), (2.74, -10, 0, 0), (3.0, -14, 4, 4), (3.58, 32, 15, 13), (3.84, 28, -18, -16), (4.12, 6, 7, 5), (4.5, 'B')],
        jaw=[(0, 'A'), (.8, 5), (1.2, 12), (1.8, 6), (2.7, 6), (3.08, 9), (3.52, 43), (3.92, 40), (4.2, 8), (4.5, 'B')], throat=[(0, 'A'), (3.05, 0), (3.5, .7), (3.95, .3), (4.4, 0), (4.5, 'B')], lids=[(0, 'A'), (.15, .9), (.30, .45), (.42, .8), (.62, .25), (.95, .15), (1.7, .5), (2.05, .9), (2.6, .9), (2.8, 0), (4.5, 'B')], breath=[(0, 'A'), (.9, .4), (1.4, 2.2), (2.0, .3), (2.9, 2.2), (3.8, -.4), (4.5, 'B')],
        tail=[(0, 'A'), (.9, 'A'), (1.5, TAILS['down']), (2.4, TAILS['high']), (3.0, TAILS['down']), (3.5, TAILS['prop']), (4.5, 'B')], sway=[(0, 'A'), (.8, 'A'), (1.6, -1.2), (2.5, 2.), (3.2, -2.8), (3.8, 2.4), (4.5, 'B')], hand_l=[(2.76, 3.06, 'B', .42)], hand_r=[(2.28, 2.62, 'B', .40)], elbow_l=[(0, 'A'), (2.7, 'A'), (3.1, 'B')], elbow_r=[(0, 'A'), (2.2, 'A'), (2.7, 'B')], fan_l=[(0, 'A'), (2.6, 'A'), (3.4, 10, 1.25), (4.5, 'B')], fan_r=[(0, 'A'), (2.2, 'A'), (3.4, 11, 1.25), (4.5, 'B')], stamps=[(2.62, -1, .8), (3.06, 1, .9)])),
    # of her own will, nobody strikes her down: she looks where she will lie, the hips sink first, the breast follows and gives a little on the ground, a long breath out, and last the neck lays itself down for whoever wants to climb on
    lie_in=('stand', 'lie', 4.2, dict(laid=[(0, 0), (1.7, 0), (2.8, 1), (4.2, 1)], unroll=[(1.9, 2.8)], high=[(0, 'A'), (.45, 3.10), (1.35, 2.80), (2.10, 2.44), (2.50, 2.55), (2.95, 2.50), (3.5, 'B'), (4.2, 'B')], pitch=[(0, 'A'), (.45, .5), (1.25, 5.5), (2.12, -2.6), (2.55, -.9), (3.2, 'B'), (4.2, 'B')], roll=[(0, 'A'), (.6, -1.8), (1.4, 2.6), (2.15, .6), (3.0, 'B'), (4.2, 'B')], yaw=[(0, 'A'), (1.4, 2.), (3.0, 'B')], side=[(0, 'A'), (.6, -.14), (1.4, .16), (2.4, 'B')], ahead=[(0, 'A'), (1.2, .28), (2.12, .70), (2.9, 'B')],
        neck=[(0, 'A'), (.9, N_['watch']), (1.9, N_['stand']), (2.9, 'B'), (4.2, 'B')], bend=[(0, 'A'), (1.8, [0.] * 12), (3.2, 'B')], mouth=[(0, 'A'), (.75, .6, 2.05, 8.15), (1.5, .8, 2.35, 7.95), (2.2, 1.0, 2.0, 8.6), (2.95, 'B'), (4.2, 'B')], look=[(0, 'A'), (.75, -34, 8, 3), (1.45, -20, 5, 2), (2.1, 4, 0, 0), (2.7, 14, -4, 0), (3.3, 'B')], jaw=[(0, 'A'), (2.0, 3), (2.5, 9), (3.4, 'B')], throat=[(0, 'A'), (2.0, 0), (2.45, .3), (3.3, 'B')], lids=[(0, 'A'), (.6, .1), (2.1, .1), (2.35, .75), (2.9, .6), (3.4, 'B')], breath=[(0, 'A'), (1.5, 1.6), (2.2, -.3), (3.0, .2), (4.2, 'B')],
        tail=[(0, 'A'), (1.2, TAILS['down']), (2.4, 'B')], sway=[(0, 'A'), (1.0, .6), (2.9, 'B')], elbow_l=[(0, 'A'), (.5, 'A'), (2.2, 'B')], elbow_r=[(0, 'A'), (.5, 'A'), (2.2, 'B')], fan_l=[(0, 'A'), (.5, 'A'), (1.5, 6, 1.25), (2.6, 'B')], fan_r=[(0, 'A'), (.6, 'A'), (1.6, 6, 1.25), (2.7, 'B')])),
    # and up again, slowly, for there may be somebody on her neck: the neck rises, she leans forward over the arms and presses the breast up, the hips come after
    lie_out=('lie', 'stand', 4.2, dict(laid=[(0, 1), (.4, 1), (1.5, 0), (4.2, 0)], unroll=[(.5, 1.6)], high=[(0, 'A'), (.75, 'A'), (1.2, 2.47), (2.35, 3.12), (2.9, 3.16), (3.5, 'B'), (4.2, 'B')], pitch=[(0, 'A'), (.7, 'A'), (1.2, -1.), (1.95, 5.), (2.75, -.6), (3.4, 'B'), (4.2, 'B')], roll=[(0, 'A'), (.8, 'A'), (1.6, -2.2), (2.5, 1.8), (3.4, 'B'), (4.2, 'B')], yaw=[(0, 'A'), (1.6, -1.), (3.2, 'B')], side=[(0, 'A'), (.8, 'A'), (1.6, .14), (2.5, -.12), (3.4, 'B')], ahead=[(0, 'A'), (.7, 'A'), (1.5, .86), (2.6, .60), (3.4, 'B')],
        neck=[(0, 'A'), (.3, 'A'), (1.8, N_['stand']), (3.0, 'B'), (4.2, 'B')], bend=[(0, 'A'), (.4, 'A'), (1.6, [0.] * 12), (4.2, 'B')], mouth=[(0, 'A'), (.25, 'A'), (.95, 1.0, 2.05, 9.05), (1.7, .55, 2.85, 8.45), (2.5, .2, 3.05, 7.95), (3.4, 'B'), (4.2, 'B')], look=[(0, 'A'), (.95, 14, -2, 0), (1.7, -2, 0, 0), (2.6, -16, 0, 0), (3.4, 'B')], jaw=[(0, 'A'), (1.3, 6), (1.9, 3), (3.4, 'B')], lids=[(0, 'A'), (.5, 0), (3.4, 'B')], breath=[(0, 'A'), (.9, 1.9), (1.9, .2), (3.2, 'B')],
        tail=[(0, 'A'), (.9, 'A'), (2.4, TAILS['down']), (3.8, 'B')], sway=[(0, 'A'), (.9, 'A'), (2.6, .4), (3.8, 'B')], elbow_l=[(0, 'A'), (.8, 'A'), (2.4, 'B')], elbow_r=[(0, 'A'), (.8, 'A'), (2.4, 'B')], fan_l=[(0, 'A'), (1.1, 'A'), (2.0, 7, 1.25), (3.2, 'B')], fan_r=[(0, 'A'), (1.0, 'A'), (1.9, 7, 1.25), (3.1, 'B')])),
    # neck and breast draw back like a spring, the wings rise; then everything goes forward at once, the arms push, and the jaws strike together nine metres ahead of her feet
    bite=('stand', 'stand', 2.0, dict(snaps=[1.13], unroll=[(1.16, 1.66)], high=[(0, 'A'), (.55, 2.78), (.86, 2.72), (1.10, 2.86), (1.32, 2.68), (2.0, 'B')], pitch=[(0, 'A'), (.6, 5), (.86, 6), (1.10, -8), (1.3, -5), (2.0, 'B')], roll=[(0, 'A'), (.6, -2), (1.1, 1), (1.35, 3), (2.0, 'B')], yaw=[(0, 'A'), (.6, 0), (1.2, 0), (1.5, 2), (2.0, 'B')], side=[(0, 'A'), (.6, 0), (2.0, 'B')], ahead=[(0, 'A'), (.62, -.52), (.88, -.60), (1.12, 1.12), (1.28, 1.02), (1.80, 'B'), (2.0, 'B')],
        neck=[(0, 'A'), (.60, N_['drawn']), (.88, N_['drawn']), (1.10, N_['out']), (1.30, N_['out']), (2.0, 'B')], mouth=[(0, 'A'), (.60, 0, 4.0, 5.9), (.88, 0, 4.15, 5.7), (1.10, 0, 1.15, 9.75), (1.21, .05, 1.0, 9.68), (1.46, .1, 2.0, 8.7), (2.0, 'B')], look=[(0, 'A'), (.60, -22, 0, 0), (.88, -20, 0, 0), (1.08, -8, 0, 0), (1.22, -16, 3, 12), (1.42, -12, -3, -9), (2.0, 'B')], jaw=[(0, 'A'), (.45, 8), (.70, 20), (.98, 46), (1.05, 44), (1.115, 1), (1.28, 5), (1.42, 1), (2.0, 'B')], throat=[(0, 'A'), (.6, .8), (1.0, 0), (2.0, 'B')], lids=[(0, 0), (1.04, 0), (1.12, .9), (1.3, .3), (1.5, 0), (2.0, 'B')], breath=[(0, 'A'), (.75, 2.), (1.15, -.4), (2.0, 'B')],
        tail=[(0, 'A'), (.7, TAILS['down']), (1.1, TAILS['high']), (1.5, TAILS['down']), (2.0, 'B')], sway=[(0, 'A'), (.7, 1.6), (1.2, -1.2), (2.0, 'B')], fan_l=[(0, 'A'), (.65, 14, 1.35), (.9, 14, 1.35), (1.15, -5, 1.1), (2.0, 'B')], fan_r=[(0, 'A'), (.65, 14, 1.35), (.9, 14, 1.35), (1.15, -5, 1.1), (2.0, 'B')], stamps=[(1.11, 0, .5)])),
    # the head snaps round to where somebody ran, the neck goes back with a long breath and the throat begins to glow; then the jet, from the left to the right, and a cough of smoke
    ground_fire=('stand', 'stand', 4.2, dict(high=[(0, 'A'), (.30, 3.10), (1.35, 3.30), (1.62, 2.92), (3.2, 2.95), (3.6, 3.1), (4.2, 'B')], pitch=[(0, 'A'), (.35, 2), (1.40, 8), (1.66, -3), (2.4, -2), (3.2, -3), (3.6, 1), (4.2, 'B')], roll=[(0, 'A'), (.4, -2), (1.4, -3), (2.4, 0), (3.2, 4), (4.2, 'B')], yaw=[(0, 'A'), (.32, 5), (1.45, 8), (1.75, 8), (3.15, -8), (3.5, -7), (4.2, 'B')], side=[(0, 'A'), (1.4, .1), (1.7, .25), (3.1, -.25), (4.2, 'B')], ahead=[(0, 'A'), (.4, .45), (1.40, -.35), (1.66, .85), (3.2, .80), (4.2, 'B')],
        neck=[(0, 'A'), (.35, N_['watch']), (1.40, N_['drawn']), (1.66, N_['out']), (3.2, N_['out']), (3.7, N_['stand']), (4.2, 'B')], mouth=[(0, 'A'), (.24, 2.6, 3.5, 7.3), (.42, 2.7, 3.45, 7.35), (1.28, 1.5, 4.7, 5.9), (1.64, 4.2, 2.8, 8.5), (1.76, 4.15, 2.65, 8.75), (2.40, 0, 2.45, 9.75), (3.08, -4.15, 2.65, 8.75), (3.22, -4.35, 2.75, 8.6), (3.55, -2.6, 3.3, 7.6), (4.2, 'B')], look=[(0, 'A'), (.22, -10, 38, 8), (.42, -11, 34, 4), (1.36, 6, 32, 4), (1.60, 6, 34, -4), (1.75, 5, 32, -6), (2.40, 4, 0, 0), (3.05, 5, -32, 6), (3.22, 6, -34, 4), (3.6, -12, -20, -5), (4.2, 'B')], jaw=[(0, 'A'), (.3, 3), (.9, 9), (1.36, 12), (1.58, 38), (3.18, 38), (3.42, 8), (3.52, 7), (3.62, 19), (3.80, 4), (4.2, 'B')], throat=[(0, 'A'), (.5, 0), (1.36, 1.3), (1.75, .65), (3.1, .6), (3.4, 0), (4.2, 'B')], heat=[(0, 'A'), (.6, 0), (1.36, 7), (1.60, 15), (3.15, 15), (3.5, 1), (4.2, 'B')], breath=[(0, 'A'), (1.36, 2.4), (3.1, -1.1), (4.2, 'B')], lids=[(0, 0), (.2, 0), (1.55, 0), (1.65, .35), (3.1, .3), (3.4, 0), (3.55, .8), (3.75, 0), (4.2, 'B')],
        tail=[(0, 'A'), (1.3, TAILS['down']), (1.8, TAILS['prop']), (3.2, TAILS['prop']), (4.2, 'B')], sway=[(0, 'A'), (.5, 1.2), (1.5, 2.2), (3.1, -2.2), (4.2, 'B')], fan_l=[(0, 'A'), (1.36, 17, 1.45), (1.7, 6, 1.3), (3.2, 6, 1.3), (4.2, 'B')], fan_r=[(0, 'A'), (1.36, 17, 1.45), (1.7, 6, 1.3), (3.2, 6, 1.3), (4.2, 'B')], stamps=[(1.64, 0, .5)])),
    # all her weight goes onto the right hand, the left wing tears loose, rises and opens over whoever stands there; then the whole wing comes down flat on the ground like a gate, and she gathers it in again
    wing_left=('stand', 'stand', 2.15, dict(high=[(0, 'A'), (.45, 2.98), (.82, 3.22), (1.04, 2.72), (1.3, 2.78), (2.15, 'B')], pitch=[(0, 'A'), (.8, 4), (1.1, -3), (1.4, -1), (2.15, 'B')], roll=[(0, 'A'), (.45, 7), (.80, 13), (1.03, -8), (1.3, -5), (1.7, 1), (2.15, 'B')], yaw=[(0, 'A'), (.8, -7), (1.15, 9), (1.4, 7), (2.15, 'B')], side=[(0, 'A'), (.45, -.65), (.86, -.95), (1.10, -.10), (1.4, -.15), (2.15, 'B')], ahead=[(0, 'A'), (.8, .35), (1.15, .75), (2.15, 'B')],
        neck=[(0, 'A'), (.6, N_['still']), (.9, N_['still']), (1.12, N_['low']), (1.5, N_['watch']), (2.15, 'B')], mouth=[(0, 'A'), (.40, 1.6, 3.4, 7.2), (.86, 1.3, 3.9, 6.8), (1.10, 2.9, 1.9, 7.6), (1.40, 2.9, 2.0, 7.6), (2.15, 'B')], look=[(0, 'A'), (.40, -16, 44, 6), (.86, -20, 50, 10), (1.10, -14, 56, -10), (1.40, -16, 50, -4), (2.15, 'B')], jaw=[(0, 'A'), (.5, 10), (.9, 24), (1.06, 40), (1.35, 26), (1.7, 5), (2.15, 'B')], throat=[(0, 'A'), (.8, .4), (1.3, .3), (2.15, 'B')], lids=[(0, 0), (1.04, 0), (1.12, .8), (1.3, 0), (2.15, 'B')], breath=[(0, 'A'), (.8, 1.9), (1.15, -.6), (2.15, 'B')],
        on_l=[(0, 'A'), (.26, 1), (.62, 0), (1.42, 0), (1.90, 1), (2.15, 'B')], tuck=[(0, 'A'), (.30, 1.5), (.76, .28), (.94, -.05), (1.28, 0), (1.80, 1.5), (2.15, 'B')], lift=[(0, 'A'), (.30, 8), (.80, 48), (1.02, -34), (1.30, -26), (1.75, -4), (2.15, 'B')], sweep=[(0, 'A'), (.8, -12), (1.10, 20), (1.35, 16), (2.15, 'B')], twist=[(0, 'A'), (.8, -.12), (1.05, .16), (1.4, 0), (2.15, 'B')], splay=[(0, 'A'), (.9, 2), (1.12, 6), (1.5, 0), (2.15, 'B')], hand_l=[(.28, 1.86, 'B', 1.6)], elbow_l=[(0, 'A'), (1.4, .8, 1.4, -.6), (2.15, 'B')],
        tail=[(0, 'A'), (.8, TAILS['down']), (1.15, TAILS['high']), (1.6, TAILS['down']), (2.15, 'B')], sway=[(0, 'A'), (.8, 2.6), (1.2, -3.2), (1.7, 1.), (2.15, 'B')], fan_r=[(0, 'A'), (.8, 12, 1.35), (1.15, -3, 1.1), (2.15, 'B')], foot_l=[(1.32, 1.62, 'B', .22)], stamps=[(1.10, 1, 1.5), (1.86, 1, .6)])),
    # somebody is right under her: she looks down between her arms, heaves her breast up on them, and lets all her weight drop
    drop=('stand', 'stand', 2.4, dict(high=[(0, 'A'), (.35, 3.0), (.80, 3.86), (.92, 3.84), (1.20, 2.44), (1.36, 2.56), (1.58, 2.46), (1.95, 2.72), (2.4, 'B')], pitch=[(0, 'A'), (.35, -1), (.82, 9), (.95, 8), (1.18, -3), (1.4, 0), (2.4, 'B')], roll=[(0, 'A'), (.8, 0), (1.2, 2), (1.6, -1), (2.4, 'B')], yaw=[(0, 'A'), (2.4, 'B')], side=[(0, 'A'), (.8, 0), (1.3, .1), (2.4, 'B')], ahead=[(0, 'A'), (.40, .45), (.85, .10), (1.20, .65), (1.6, .6), (2.4, 'B')],
        neck=[(0, 'A'), (.40, N_['over']), (.86, N_['drawn']), (1.20, N_['still']), (1.6, N_['watch']), (2.4, 'B')], mouth=[(0, 'A'), (.38, .1, 1.5, 6.6), (.84, 0, 4.3, 6.3), (1.20, 0, 2.6, 7.2), (1.38, .1, 2.2, 7.3), (1.75, .1, 2.5, 7.6), (2.4, 'B')], look=[(0, 'A'), (.36, -54, 0, 0), (.84, -26, 0, 0), (1.20, -34, 0, 3), (1.45, -28, -6, -4), (1.8, -20, 3, 3), (2.4, 'B')], jaw=[(0, 'A'), (.4, 6), (.84, 30), (1.16, 34), (1.24, 8), (1.5, 14), (2.0, 4), (2.4, 'B')], throat=[(0, 'A'), (.8, .5), (1.2, 0), (2.4, 'B')], lids=[(0, 0), (1.14, 0), (1.22, .9), (1.45, .2), (1.7, 0), (2.4, 'B')], breath=[(0, 'A'), (.85, 2.2), (1.24, -1.4), (1.8, 1.2), (2.4, 'B')],
        tail=[(0, 'A'), (.8, TAILS['prop']), (1.2, TAILS['high']), (1.6, TAILS['down']), (2.4, 'B')], sway=[(0, 'A'), (.8, .6), (1.3, -1.), (2.4, 'B')], elbow_l=[(0, 'A'), (.82, .2, 1.6, -.5), (1.2, 1.1, 1.2, -.6), (1.8, 'B'), (2.4, 'B')], elbow_r=[(0, 'A'), (.82, .2, 1.6, -.5), (1.2, 1.1, 1.2, -.6), (1.8, 'B'), (2.4, 'B')], fan_l=[(0, 'A'), (.85, 13, 1.4), (1.2, -5, 1.05), (1.6, 6, 1.2), (2.4, 'B')], fan_r=[(0, 'A'), (.85, 13, 1.4), (1.2, -5, 1.05), (1.6, 6, 1.2), (2.4, 'B')], stamps=[(1.20, 0, 1.3)])),
    # somebody is right under her neck: she rises on her arms and pulls back to make room, the head goes up above it, then down between her own hands; it bites on her left and tears across to her right
    snap=('stand', 'stand', 2.2, dict(snaps=[1.18], high=[(0, 'A'), (.40, 3.25), (.80, 3.72), (1.06, 3.46), (1.40, 3.40), (1.75, 3.15), (2.2, 'B')], pitch=[(0, 'A'), (.5, 4), (.82, 6), (1.06, -3), (1.42, -2), (1.8, 1), (2.2, 'B')], roll=[(0, 'A'), (.8, 2), (1.1, 4), (1.42, -4), (1.8, -1), (2.2, 'B')], yaw=[(0, 'A'), (.8, 3), (1.1, 4), (1.42, -5), (2.2, 'B')], side=[(0, 'A'), (.8, -.1), (1.4, .15), (2.2, 'B')], ahead=[(0, 'A'), (.45, -.25), (.82, -.80), (1.06, -.55), (1.40, -.60), (2.2, 'B')],
        neck=[(0, 'A'), (.42, N_['stand']), (.82, N_['drawn']), (1.06, N_['over']), (1.40, N_['over']), (1.80, N_['watch']), (2.2, 'B')], mouth=[(0, 'A'), (.40, .3, 2.9, 7.0), (.80, .5, 3.5, 5.7), (1.04, 1.0, .85, 4.75), (1.20, .1, .45, 4.35), (1.38, -1.05, .75, 4.70), (1.70, -.5, 2.2, 6.7), (2.2, 'B')], look=[(0, 'A'), (.40, -44, 5, 0), (.80, -52, 8, 6), (1.04, -76, 8, 8), (1.20, -84, 0, 0), (1.38, -74, -10, -10), (1.70, -34, -8, -4), (2.2, 'B')], jaw=[(0, 'A'), (.4, 8), (.85, 34), (1.02, 46), (1.10, 40), (1.18, 2), (1.36, 5), (1.60, 1), (2.2, 'B')], throat=[(0, 'A'), (.8, .7), (1.1, 0), (2.2, 'B')], lids=[(0, 0), (1.02, 0), (1.12, .9), (1.34, .5), (1.55, 0), (2.2, 'B')], breath=[(0, 'A'), (.8, 2.), (1.2, -.8), (2.2, 'B')],
        tail=[(0, 'A'), (.8, TAILS['down']), (1.1, TAILS['high']), (1.6, TAILS['down']), (2.2, 'B')], sway=[(0, 'A'), (.8, -1.), (1.3, 1.4), (2.2, 'B')], elbow_l=[(0, 'A'), (.82, .4, 1.8, -.45), (1.4, .5, 1.9, -.4), (2.0, 'B'), (2.2, 'B')], elbow_r=[(0, 'A'), (.82, .4, 1.8, -.45), (1.4, .5, 1.9, -.4), (2.0, 'B'), (2.2, 'B')], fan_l=[(0, 'A'), (.8, 12, 1.35), (1.1, -2, 1.1), (2.2, 'B')], fan_r=[(0, 'A'), (.8, 12, 1.35), (1.1, -2, 1.1), (2.2, 'B')])),
    # she looks back over her left shoulder while the tail is drawn up to that side; then hips and tail come round behind her, low over the ground, to the right
    tail=('stand', 'stand', 2.5, dict(high=[(0, 'A'), (.6, 2.95), (1.0, 2.90), (1.35, 3.12), (1.7, 3.0), (2.5, 'B')], pitch=[(0, 'A'), (.9, -3), (1.35, 2), (1.8, 0), (2.5, 'B')], roll=[(0, 'A'), (.9, -3), (1.35, 3), (1.75, 1), (2.5, 'B')], yaw=[(0, 'A'), (.95, -10), (1.10, -9), (1.52, 10), (1.75, 9), (2.5, 'B')], side=[(0, 'A'), (.95, .12), (1.5, -.12), (2.5, 'B')], ahead=[(0, 'A'), (.95, .75), (1.4, .95), (2.5, 'B')],
        neck=[(0, 'A'), (.6, N_['watch']), (1.8, N_['watch']), (2.5, 'B')], mouth=[(0, 'A'), (.50, 2.5, 3.3, 6.6), (.95, 3.0, 3.4, 6.0), (1.35, .6, 3.1, 7.4), (1.62, -2.2, 3.1, 6.8), (1.85, -2.3, 3.0, 6.8), (2.5, 'B')], look=[(0, 'A'), (.50, -12, 58, 8), (.95, -12, 84, 12), (1.35, -14, 10, -4), (1.62, -12, -62, -12), (1.85, -14, -58, -6), (2.5, 'B')], jaw=[(0, 'A'), (.9, 9), (1.15, 22), (1.5, 20), (1.9, 5), (2.5, 'B')], lids=[(0, 0), (1.25, 0), (1.35, .9), (1.5, 0), (2.5, 'B')], breath=[(0, 'A'), (.95, 1.7), (1.5, -.4), (2.5, 'B')], lag=.016,
        tail=[(0, 'A'), (.85, TAILS['lash']), (1.12, TAILS['low']), (1.65, TAILS['low']), (1.95, TAILS['high']), (2.5, 'B')], sway=[(0, 'A'), (.88, -6.3), (1.03, -5.9), (1.47, 6.4), (1.70, 5.6), (2.5, 'B')], fan_l=[(0, 'A'), (.95, -2, 1.1), (1.4, 10, 1.3), (2.5, 'B')], fan_r=[(0, 'A'), (.95, 10, 1.3), (1.4, -2, 1.1), (2.5, 'B')], foot_l=[(1.08, 1.36, 'B', .25)], foot_r=[(.55, .80, 'B', .22)], stamps=[(1.36, 0, .4)])))
LINKS['wing_right'] = other(LINKS['wing_left'])


# ---- the second fight: clips of their own file (clips.py, FIGHTS). She is never still: every blow begins with something one sees from thirty metres


# her left hand tears itself up and stamps down wider, the breast rises on the arms and swells, the neck goes back over it, the wings rise, the jaws open; a beat of stillness; then breast and neck go forward and the fire comes, from fifty degrees on her left to fifty on her right, while it pushes her back
FIRES = 1.8, 4.6
LINKS['sweep_fire'] = ('stand', 'stand', 6.0, dict(unroll=[(1.70, 2.02)], high=[(0, 'A'), (.32, 2.96), (.85, 3.30), (1.45, 3.92), (1.68, 3.95), (1.92, 2.82), (2.15, 2.96), (3.2, 2.84), (4.5, 2.98), (4.95, 3.22), (5.5, 2.98), (6.0, 'B')], pitch=[(0, 'A'), (.4, 1), (1.45, 11), (1.68, 11.5), (1.92, -5), (2.2, -2), (3.2, -3.5), (4.5, -2), (4.95, 3), (6.0, 'B')], roll=[(0, 'A'), (.36, 5), (.80, -4), (1.5, -4), (1.95, -5), (3.2, 0), (4.4, 5), (5.0, 1), (6.0, 'B')], yaw=[(0, 'A'), (.4, 4), (1.5, 11), (1.95, 13), (2.2, 13), (3.2, 0), (4.35, -13), (4.75, -12), (5.4, -3), (6.0, 'B')], side=[(0, 'A'), (.40, -.42), (.85, .15), (1.5, .10), (2.0, .45), (3.2, 0), (4.4, -.45), (5.2, -.1), (6.0, 'B')], ahead=[(0, 'A'), (.4, .35), (1.45, -.62), (1.70, -.66), (1.95, 1.18), (2.25, .92), (3.4, .72), (4.5, .55), (5.0, .20), (5.6, .5), (6.0, 'B')],
    neck=[(0, 'A'), (.5, N_['watch']), (1.40, N_['drawn']), (1.70, N_['drawn']), (2.02, N_['out']), (4.6, N_['out']), (5.1, N_['stand']), (6.0, 'B')], mouth=[(0, 'A'), (.40, 2.2, 3.3, 7.5), (.85, 2.2, 4.4, 6.9), (1.45, 1.3, 6.0, 5.5), (1.70, 1.25, 6.1, 5.35), (1.96, 5.0, 3.1, 7.6), (2.25, 5.35, 2.75, 7.7), (2.75, 3.6, 2.55, 9.0), (3.25, 0, 2.45, 9.85), (3.75, -3.6, 2.55, 9.0), (4.25, -5.35, 2.75, 7.7), (4.62, -5.5, 2.9, 7.5), (4.95, -3.8, 3.7, 6.9), (5.4, -1.2, 3.1, 7.6), (6.0, 'B')], look=[(0, 'A'), (.36, -10, 36, 6), (.85, 2, 40, 5), (1.45, 20, 34, 5), (1.70, 23, 34, 6), (1.94, 5, 50, -4), (2.2, 3, 50, -8), (2.75, 3, 26, -5), (3.25, 3, 0, 0), (3.75, 3, -26, 5), (4.25, 3, -49, 8), (4.62, 4, -52, 6), (4.95, 14, -40, -6), (5.12, -4, -30, 10), (5.28, -8, -24, -10), (5.5, -13, -12, 3), (6.0, 'B')],
    jaw=[(0, 'A'), (.4, 4), (1.0, 14), (1.6, 27), (1.72, 25), (1.86, 41), (4.56, 40), (4.80, 7), (5.02, 6), (5.14, 21), (5.36, 5), (6.0, 'B')], throat=[(0, 'A'), (.4, 0), (1.5, 1.5), (1.75, 1.2), (1.9, .7), (4.5, .5), (4.8, 0), (6.0, 'B')], heat=[(0, 'A'), (.7, 0), (1.6, 8), (1.86, 15), (4.55, 15), (4.9, 1), (6.0, 'B')], breath=[(0, 'A'), (.35, -.4), (1.55, 3.4), (1.75, 3.4), (3.2, .6), (4.6, -1.4), (5.3, 1.6), (6.0, 'B')], lids=[(0, 0), (1.76, 0), (1.90, .4), (4.5, .35), (4.8, 0), (5.10, .8), (5.32, 0), (6.0, 'B')],
    hand_l=[(.20, .66, 5.55, 4.75, .75), (5.02, 5.46, 'B', .55)], elbow_l=[(0, 'A'), (1.5, .35, 2.5, -.3), (1.95, 1.0, 1.7, -.5), (4.6, .9, 1.8, -.5), (6.0, 'B')], elbow_r=[(0, 'A'), (1.5, .35, 2.5, -.3), (1.95, 1.0, 1.7, -.5), (4.6, .9, 1.8, -.5), (6.0, 'B')], fan_l=[(0, 'A'), (.35, 6, 1.2), (1.45, 27, 1.62), (1.70, 28, 1.65), (1.98, 8, 1.35), (2.4, 14, 1.42), (4.5, 12, 1.4), (5.1, 5, 1.2), (6.0, 'B')], fan_r=[(0, 'A'), (.35, 6, 1.2), (1.45, 27, 1.62), (1.70, 28, 1.65), (1.98, 8, 1.35), (2.4, 14, 1.42), (4.5, 12, 1.4), (5.1, 5, 1.2), (6.0, 'B')],
    tail=[(0, 'A'), (1.4, TAILS['down']), (1.98, TAILS['prop']), (4.5, TAILS['prop']), (5.2, TAILS['down']), (6.0, 'B')], sway=[(0, 'A'), (.5, 1.2), (1.6, -2.6), (2.1, -2.4), (4.4, 2.8), (5.2, 1.), (6.0, 'B')], stamps=[(.66, 1, 1.), (1.93, 0, .6), (5.46, 1, .8)],
    plus=dict(mouth=shakes(1.35, 1.72, (.03, .04, .02), 3), look=shakes(1.86, 4.55, (.8, .8, 1.4), 4), fan_l=shakes(1.9, 4.5, (1.6, 0), 5), fan_r=shakes(1.9, 4.5, (1.6, 0), 6))))
LINKS['sweep_fire_back'] = other(LINKS['sweep_fire'])


# a hard blow from her right: head and neck are thrown to her left with a cry, the body goes after them over the left arm, that hand tears loose and catches her further out; the shoulder gives, she pushes herself back and glares at whoever did it. It can break into anything she does on her feet, so the blow is in the first pictures
LINKS['stagger_left'] = ('stand', 'stand', 1.9, dict(high=[(0, 'A'), (.10, 3.16), (.30, 3.22), (.52, 2.50), (.74, 2.62), (1.15, 2.98), (1.9, 'B')], pitch=[(0, 'A'), (.16, 4), (.50, -3), (.80, -1), (1.9, 'B')], roll=[(0, 'A'), (.20, -13), (.42, -12), (.62, 5), (.90, 2), (1.9, 'B')], yaw=[(0, 'A'), (.24, 12), (.60, 5), (1.2, -3), (1.9, 'B')], side=[(0, 'A'), (.26, .72), (.50, 1.05), (.80, .85), (1.35, .15), (1.9, 'B')], ahead=[(0, 'A'), (.30, .10), (.55, .35), (1.2, .40), (1.9, 'B')],
    neck=[(0, 'A'), (.26, N_['up']), (.62, N_['watch']), (.95, N_['low']), (1.9, 'B')], bend=[(0, 'A'), (.16, *[5.] * 6, *[2.] * 6), (.45, *[-4.] * 5, *[3.] * 7), (.9, [0.] * 12), (1.9, 'B')], mouth=[(0, 'A'), (.20, 2.9, 4.1, 6.5), (.44, 3.3, 3.0, 6.9), (.72, 2.1, 1.65, 7.9), (1.05, .5, 1.75, 8.35), (1.9, 'B')], look=[(0, 'A'), (.16, 20, 36, 30), (.40, 4, 44, 24), (.70, -18, 18, -8), (1.05, -8, -12, -10), (1.35, -8, -14, -4), (1.9, 'B')], jaw=[(0, 'A'), (.08, 12), (.22, 40), (.52, 33), (.74, 8), (1.05, 17), (1.4, 12), (1.9, 'B')], throat=[(0, 'A'), (.2, .8), (.7, 0), (1.9, 'B')], lids=[(0, 0), (.06, 1), (.20, .7), (.36, .1), (.55, .7), (.80, 0), (1.9, 'B')], breath=[(0, 'A'), (.24, -1.2), (.7, -.4), (1.2, 1.7), (1.9, 'B')],
    tail=[(0, 'A'), (.25, TAILS['whip']), (.7, TAILS['high']), (1.2, TAILS['down']), (1.9, 'B')], sway=[(0, 'A'), (.25, -2.8), (.75, 2.4), (1.3, -.8), (1.9, 'B')], hand_l=[(.10, .46, 5.95, 4.35, .70), (1.18, 1.56, 'B', .42)], foot_l=[(.24, .56, 1.95, -1.20, .22), (1.30, 1.62, 'B', .16)], elbow_l=[(0, 'A'), (.5, 1.1, 1.5, -.5), (1.1, .8, 2.0, -.4), (1.9, 'B')], elbow_r=[(0, 'A'), (.45, .3, 2.6, -.2), (1.1, 'B'), (1.9, 'B')], fan_l=[(0, 'A'), (.24, 24, 1.5), (.55, 2, 1.1), (1.0, 7, 1.2), (1.9, 'B')], fan_r=[(0, 'A'), (.20, 30, 1.6), (.60, 12, 1.3), (1.0, 5, 1.2), (1.9, 'B')],
    stamps=[(.46, 1, 1.5), (1.56, 1, .5)], plus=dict(look=shakes(.12, .55, (2., 2., 2.5), 31), mouth=shakes(.12, .55, (.06, .06, .03), 32))))
LINKS['stagger_right'] = other(LINKS['stagger_left'])
# she sinks onto her haunches and draws breath, the hands leave the ground, breast and neck go up and the wings open to both sides and over her; at the top the jaws fly open and she roars at them all, head and neck going slowly from one side to the other; then she falls forward onto her hands
LINKS['roar_ground'] = ('stand', 'stand', 5.2, dict(unroll=[(3.55, 3.95)], high=[(0, 'A'), (.42, 2.72), (.95, 4.10), (1.35, 4.42), (3.2, 4.38), (3.55, 4.05), (3.96, 2.56), (4.30, 3.02), (5.2, 'B')], pitch=[(0, 'A'), (.42, -2), (.95, 24), (1.35, 31), (3.2, 30), (3.55, 22), (3.98, -5), (4.35, 2), (5.2, 'B')], roll=[(0, 'A'), (.5, 1), (1.4, -2), (2.4, 3), (3.3, 0), (5.2, 'B')], yaw=[(0, 'A'), (.8, 0), (1.5, 6), (2.7, -6), (3.4, 0), (5.2, 'B')], side=[(0, 'A'), (.8, 0), (1.5, .15), (2.7, -.15), (3.5, 0), (5.2, 'B')], ahead=[(0, 'A'), (.42, .30), (.95, -.75), (1.35, -1.10), (3.2, -1.05), (3.55, -.55), (3.98, .95), (4.5, .5), (5.2, 'B')],
    neck=[(0, 'A'), (.45, N_['watch']), (.98, N_['drawn']), (1.24, N_['up']), (1.62, N_['stand']), (3.3, N_['stand']), (3.98, N_['stand']), (5.2, 'B')], bend=[(0, 'A'), (.6, [0.] * 12), (5.2, 'B')], mouth=[(0, 'A'), (.42, 0, 2.3, 7.7), (.96, 0, 6.1, 4.6), (1.22, .6, 7.7, 6.6), (1.55, 1.7, 6.9, 8.1), (2.70, -2.0, 6.8, 8.1), (3.15, -1.2, 6.9, 7.9), (3.52, 0, 5.9, 7.3), (3.98, 0, 2.2, 8.3), (4.35, 0, 2.7, 8.1), (5.2, 'B')], look=[(0, 'A'), (.42, -20, 0, 0), (.96, 6, 0, 0), (1.18, 30, 8, 5), (1.55, 7, 26, 8), (2.70, 6, -30, -9), (3.15, 9, -16, -3), (3.55, -2, 0, 0), (3.98, -14, 0, 0), (5.2, 'B')],
    jaw=[(0, 'A'), (.45, 3), (.95, 14), (1.20, 46), (2.2, 42), (3.10, 43), (3.40, 10), (3.9, 4), (4.25, 12), (5.2, 'B')], throat=[(0, 'A'), (.5, .2), (1.0, 1.5), (1.4, .9), (3.1, .7), (3.5, 0), (5.2, 'B')], lids=[(0, 0), (.8, 0), (1.2, .5), (3.1, .45), (3.4, 0), (3.96, .9), (4.15, 0), (5.2, 'B')], breath=[(0, 'A'), (.35, -.4), (1.05, 3.6), (1.3, 3.0), (3.2, -1.4), (4.2, 1.6), (5.2, 'B')],
    tail=[(0, 'A'), (.45, TAILS['down']), (1.2, TAILS['prop']), (3.3, TAILS['prop']), (3.98, TAILS['high']), (4.5, TAILS['down']), (5.2, 'B')], sway=[(0, 'A'), (1.3, -1.6), (2.6, 1.8), (3.8, 0), (5.2, 'B')], elbow_l=[(0, 'A'), (.45, .8, 1.8, -.5), (3.9, 1.0, 1.6, -.5), (4.6, 'B'), (5.2, 'B')], elbow_r=[(0, 'A'), (.45, .8, 1.8, -.5), (3.9, 1.0, 1.6, -.5), (4.6, 'B'), (5.2, 'B')],
    hand_l=['way', (0, 4.75, 4.25, -1.), (.48, 4.75, 4.25, -.3), (.66, 5.3, 4.2, .8), (1.0, 7.6, 3.8, 4.6), (3.2, 7.6, 3.8, 4.6), (3.60, 6.6, 4.6, 2.9), (3.92, 4.75, 4.25, 0.), (4.05, 4.75, 4.25, -1.)], hand_r=['way', (0, -4.60, 3.70, -1.), (.52, -4.60, 3.70, -.3), (.70, -5.1, 3.7, .8), (1.04, -7.4, 3.4, 4.6), (3.2, -7.4, 3.4, 4.6), (3.66, -6.4, 4.1, 2.9), (4.00, -4.60, 3.70, 0.), (4.13, -4.60, 3.70, -1.)],
    on_l=[(0, 1), (.50, 1), (.86, 0), (3.00, 0), (3.90, 1), (5.2, 1)], on_r=[(0, 1), (.54, 1), (.90, 0), (3.06, 0), (3.98, 1), (5.2, 1)], tuck=[(0, 'A'), (.50, 1.5), (1.25, .10), (1.6, 0), (2.85, .05), (3.35, .62), (3.86, 1.5), (5.2, 'B')], lift=[(0, 0), (.50, 6), (1.30, 38), (2.2, 33), (2.90, 36), (3.30, 22), (3.86, 2), (5.2, 0)], sweep=[(0, 0), (.6, 0), (1.3, 10), (3.1, 12), (3.7, 0), (5.2, 0)], splay=[(0, 0), (.6, 0), (1.3, 4), (3.1, 4), (3.7, 0), (5.2, 0)],
    fan_l=[(0, 'A'), (.45, 5, 1.2), (3.95, 2, 1.1), (4.3, 9, 1.3), (5.2, 'B')], fan_r=[(0, 'A'), (.45, 5, 1.2), (3.95, 2, 1.1), (4.3, 9, 1.3), (5.2, 'B')], stamps=[(3.92, 1, 1.4), (4.00, -1, 1.4)],
    plus=dict(look=shakes(1.22, 3.15, (1.1, 1.1, 1.6), 41), mouth=shakes(1.22, 3.15, (.05, .05, .04), 42), lift=shakes(1.3, 3.1, (1.6,), 43), jaw=shakes(1.25, 3.1, (2.2,), 44))))


def lunged(t):
    """The way of a lunge over the ground: nothing while she draws herself together, then nearly all of it within three tenths of a second."""
    u = np.arange(0, 3, 1 / HZ); v = np.interp(u, (.70, .86, 1.12, 1.28, 1.54), (0, 1., 1., .36, 0)); w = np.cumsum(v); return np.interp(t, u, LUNGE * w / w[-1])


def strides(T, root, K):
    """Hands and feet that step over the ground while `root` goes ahead: for each (second it leaves, second it strikes, how high it goes), from where it stands to where it will stand. A hand comes down faster and faster."""
    here = root(T)[:, 1]; go = here[-1]; out = {}
    for k, (a, b, top) in K.items(): x, z = STANDS[k][:2]; g = np.clip((T - a) / (b - a), 0, 1); e = np.where(k[:4] == 'hand', sm(g) * .7 + g * .3, sm(g)); h = np.where(g < .5, sm(g / .5), 1 - np.clip((g - .5) / .5, 0, 1) ** 2.1) if k[:4] == 'hand' else np.sin(np.pi * sm(g)); out[k] = np.c_[x + np.sign(x) * (.5 if k[:4] == 'hand' else .06) * np.sin(np.pi * g) ** 2, z + go * e - here, top * h]
    return out


# the lunge: she draws neck and body back like a snake and lies a moment on the spring; then the hind legs throw her forward, the arms reach out, and the jaws shut as the hands strike the ground; the hind feet come after, she tears her head from side to side and gathers herself
LINKS['lunge'] = ('stand', 'stand', 2.9, dict(root=lambda t: np.stack([0 * t, lunged(t), 0 * t], -1), feet=lambda T: strides(T, lambda t: np.stack([0 * t, lunged(t), 0 * t], -1), dict(hand_r=(.75, 1.17, 1.5), hand_l=(.80, 1.24, 1.6), foot_r=(1.00, 1.44, 1.0), foot_l=(1.05, 1.52, 1.0))), snaps=[1.22], unroll=[(1.40, 1.98)], high=[(0, 'A'), (.30, 3.0), (.60, 2.52), (.76, 2.50), (.98, 3.25), (1.10, 3.22), (1.27, 2.62), (1.42, 2.70), (1.58, 2.60), (2.0, 2.95), (2.9, 'B')], pitch=[(0, 'A'), (.60, 4), (.76, 4.5), (.98, 6), (1.22, -9), (1.42, -5), (1.60, -1), (2.2, 1.5), (2.9, 'B')], roll=[(0, 'A'), (.45, -2), (.76, 0), (1.20, -2), (1.36, 3), (1.6, -2), (2.1, 0), (2.9, 'B')], yaw=[(0, 'A'), (.45, 2), (.76, 0), (1.25, 0), (1.5, 3), (1.75, -3), (2.2, 0), (2.9, 'B')], side=[(0, 'A'), (.5, 0), (2.9, 'B')], ahead=[(0, 'A'), (.60, -.60), (.77, -.66), (1.0, .85), (1.20, 1.30), (1.40, 1.05), (1.9, .45), (2.9, 'B')],
    neck=[(0, 'A'), (.58, N_['drawn']), (.80, N_['drawn']), (1.12, N_['out']), (1.42, N_['out']), (2.1, N_['watch']), (2.9, 'B')], mouth=[(0, 'A'), (.58, 0, 3.7, 5.9), (.80, 0, 3.85, 5.65), (1.02, 0, 2.7, 8.6), (1.19, 0, 1.15, 10.05), (1.32, .1, 1.0, 9.9), (1.50, 1.0, 1.35, 9.2), (1.72, -1.1, 1.8, 8.9), (1.95, .5, 2.3, 8.4), (2.25, .1, 2.6, 8.0), (2.9, 'B')], look=[(0, 'A'), (.58, -18, 0, 0), (.80, -16, 0, 0), (1.04, -4, 0, 0), (1.18, -9, 0, 0), (1.30, -15, 2, 6), (1.48, -14, 17, 20), (1.70, -12, -18, -20), (1.92, -12, 8, 9), (2.2, -13, 0, 0), (2.9, 'B')], jaw=[(0, 'A'), (.40, 7), (.76, 16), (1.05, 50), (1.15, 50), (1.20, 1), (2.2, 1), (2.9, 'B')], throat=[(0, 'A'), (.7, .8), (1.1, 0), (2.9, 'B')], lids=[(0, 0), (1.14, 0), (1.22, .9), (1.45, .3), (1.7, 0), (2.9, 'B')], breath=[(0, 'A'), (.72, 2.3), (1.2, -.6), (2.0, 1.), (2.9, 'B')],
    tail=[(0, 'A'), (.7, TAILS['down']), (1.0, TAILS['high']), (1.35, TAILS['prop']), (1.8, TAILS['down']), (2.9, 'B')], sway=[(0, 'A'), (.4, 1.6), (.72, -1.4), (1.25, 1.), (1.8, -.8), (2.9, 'B')], fan_l=[(0, 'A'), (.62, 16, 1.4), (.80, 17, 1.4), (1.02, 24, 1.5), (1.27, -6, 1.15), (1.6, 6, 1.2), (2.9, 'B')], fan_r=[(0, 'A'), (.62, 16, 1.4), (.78, 17, 1.4), (1.0, 24, 1.5), (1.21, -6, 1.15), (1.6, 6, 1.2), (2.9, 'B')], elbow_l=[(0, 'A'), (.65, .9, 2.3, -.5), (1.0, .5, 1.8, -.7), (1.3, .8, 2.2, -.4), (2.9, 'B')], elbow_r=[(0, 'A'), (.65, .9, 2.3, -.5), (.95, .5, 1.8, -.7), (1.25, .8, 2.2, -.4), (2.9, 'B')], stamps=[(1.18, -1, 1.2), (1.25, 1, 1.2), (1.46, 0, .5), (1.54, 0, .5)], plus=dict(look=shakes(.60, .84, (.6, .5, .8), 7))))

# the leap: she sinks between her shoulders like a cat, the hips go from side to side, the wings half open; the hind legs throw her, the arms after them, one great stroke carries her over the top
Uo = OFF_; LINKS['leap_off'] = ('stand', 'leap_air', 1.75, dict(carried=leaps_off, air=[(0, 0), (Uo - .06, 0), (Uo + .32, 1), (1.75, 1)], follow=0., high=[(0, 'A'), (.26, 3.02), (.62, 2.50), (.82, 2.47), (Uo + .03, 3.70), (Uo + .32, 4.45), (1.75, 'B')], pitch=[(0, 'A'), (.3, 1), (.62, -3.5), (.82, -4), (Uo + .03, 15), (Uo + .35, 11), (1.6, 2), (1.75, 'B')], roll=[(0, 'A'), (.42, 2.2), (.55, -2.4), (.68, 2.), (.8, 0), (1.75, 0)], yaw=[(0, 'A'), (.45, 2.5), (.58, -2.5), (.70, 1.5), (.82, 0), (1.75, 0)], side=[(0, 'A'), (.42, .15), (.55, -.17), (.68, .12), (.80, 0), (1.75, 0)], ahead=[(0, 'A'), (.3, .30), (.65, -.42), (.83, -.40), (Uo + .04, 1.25), (Uo + .32, .55), (1.6, 0), (1.75, 'B')],
    hold=[(1.4, 'aim', .6)], legs=[(Uo - .16, 'thrown', .30), (1.40, 'swept', .60)], tuck=[(0, 'A'), (.80, 1.35), (Uo - .02, .75), (Uo + .20, .02), (1.75, .10)], lift=[(0, 0), (.85, 0), (Uo + .18, 20), (Uo + .62, 10), (1.75, 9)], sweep=[(0, 0), (.9, 0), (Uo + .25, 10), (Uo + .55, -4), (1.75, 6)], twist=[(0, 0), (Uo, 0), (Uo + .3, .08), (Uo + .7, 0), (1.75, 0)], splay=[(0, 0), (Uo, 0), (Uo + .3, 5), (1.75, 0)], g=[(0, 1), (.9, 1.2), (Uo + .3, 1.9), (Uo + .62, 1.3), (1.75, 1.1)], speed=[(0, 'A'), (Uo, 9), (Uo + .3, 15), (1.75, 15)], rate=[(0, 0), (Uo + .10, 0), (Uo + .24, 1.55), (Uo + .46, 1.45), (Uo + .62, 0), (1.75, 0)], force=[(0, 0), (Uo - .18, 0), (Uo + .12, 1.10), (Uo + .45, 1.10), (Uo + .74, 0), (1.75, 0)],
    gn=[(0, 1), (Uo - .05, 1), (Uo + .45, 0), (1.75, 0)], gt=[(0, 1), (Uo, 1), (Uo + .5, 0), (1.75, 0)], gf=[(0, 1), (Uo + .13, 1), (Uo + .33, 0), (1.75, 0)], on_l=[(0, 1), (Uo - .02, 1), (Uo + .20, 0), (1.75, 0)], on_r=[(0, 1), (Uo - .06, 1), (Uo + .16, 0), (1.75, 0)], hand_l=[(Uo - .02, 1.75, 4.75, 9., 3.)], hand_r=[(Uo - .06, 1.72, -4.6, 9., 3.)], foot_l=['way', (Uo + .05, 1.45, -1.35, 0.), (Uo + .13, 1.47, -.95, .75), (Uo + .24, 1.5, .4, 2.3), (Uo + .5, 1.5, 4., 3.4)], foot_r=['way', (Uo + .02, -1.45, -1.95, 0.), (Uo + .10, -1.47, -1.55, .75), (Uo + .21, -1.5, -.2, 2.3), (Uo + .5, -1.5, 4., 3.4)], wind=[(0, 'A'), (Uo, 1.1), (1.75, 'B')],
    neck=[(0, 'A'), (.30, N_['watch']), (.66, N_['low']), (.84, N_['low']), (Uo + .12, N_['out']), (1.75, N_['out'])], mouth=[(0, 'A'), (.30, .1, 2.7, 7.7), (.66, 0, 1.75, 7.6), (.84, 0, 1.8, 7.55), (Uo + .08, 0, 4.3, 10.4), (1.75, 0, 5.2, 10.2)], look=[(0, 'A'), (.30, -12, 0, 0), (.66, 5, 0, 0), (.84, 6, 0, 0), (Uo + .08, 6, 0, 0), (1.75, -6, 0, 0)], jaw=[(0, 'A'), (.4, 3), (.84, 7), (Uo + .1, 32), (1.45, 30), (1.75, 'B')], throat=[(0, 'A'), (.8, .3), (Uo + .1, .6), (1.6, 0), (1.75, 0)], lids=[(0, 0), (1.75, 0)], breath=[(0, 'A'), (.75, 2.), (Uo + .15, -.4), (1.75, 0)],
    tail=[(0, 'A'), (.62, TAILS['high']), (.85, TAILS['high']), (Uo + .1, TAILS['prop']), (1.75, TAILS['down'])], sway=[(0, 'A'), (.40, 1.6), (.55, -1.8), (.70, 1.5), (.85, 0), (1.75, 0)], elbow_l=[(0, 'A'), (.65, .7, 2.6, -.5), (.84, .7, 2.6, -.5), (1.75, 'B')], elbow_r=[(0, 'A'), (.65, .7, 2.6, -.5), (.84, .7, 2.6, -.5), (1.75, 'B')], fan_l=[(0, 'A'), (.62, 13, 1.4), (.85, 15, 1.45), (1.75, 12, 1.4)], fan_r=[(0, 'A'), (.62, 13, 1.4), (.85, 15, 1.45), (1.75, 12, 1.4)]))
# and down: the wings stand up against the air, the hind claws reach out in front, they strike and skid no inch; everything she weighs comes down over them onto the arms, breast to the ground, and the neck whips after it; she glares up out of the dust
Ud = DOWN_; Eo = Ud + 2.2; LINKS['leap_land'] = ('leap_air', 'stand', Eo, dict(carried=leaps_down, air=[(0, 1), (Ud - .05, 1), (Ud + .30, 0), (Eo, 0)], follow=0., high=[(0, 'A'), (Ud - .35, 4.5), (Ud - .02, 4.15), (Ud + .20, 3.05), (Ud + .36, 2.40), (Ud + .56, 2.62), (Ud + .85, 2.55), (Ud + 1.35, 3.12), (Eo, 'B')], pitch=[(0, 'A'), (Ud - .45, 12), (Ud - .06, 29), (Ud + .12, 17), (Ud + .36, -7), (Ud + .62, -2), (Ud + 1.0, -2.5), (Ud + 1.45, 2), (Eo, 'B')], roll=[(0, 'A'), (Ud, 0), (Ud + .28, -3), (Ud + .5, 2), (Ud + 1.2, -1), (Eo, 'B')], yaw=[(0, 'A'), (Ud, 0), (Ud + .5, 2), (Eo, 'B')], side=[(0, 'A'), (Ud, 0), (Ud + .4, .1), (Eo, 'B')], ahead=[(0, 'A'), (Ud - .45, -.1), (Ud - .02, -1.35), (Ud + .16, -.1), (Ud + .38, 1.05), (Ud + .70, .80), (Ud + 1.3, .45), (Eo, 'B')],
    hold=[(Ud - .15, 'hover', .6)], legs=[(Ud - .66, 'open', .40), (Ud - .42, 'reach', .45)], tuck=[(0, 'A'), (.2, 0), (Ud - .02, .0), (Ud + .30, 1.6), (Eo, 'B')], lift=[(0, 9), (Ud - .42, 20), (Ud - .10, 24), (Ud + .12, 14), (Ud + .32, 0), (Eo, 0)], sweep=[(0, 6), (Ud - .4, 20), (Ud - .06, 26), (Ud + .18, 10), (Ud + .36, 0), (Eo, 0)], twist=[(0, 0), (Ud - .35, -.22), (Ud - .02, -.2), (Ud + .2, 0), (Eo, 0)], splay=[(0, 0), (Ud - .3, 6), (Ud, 5), (Ud + .3, 0), (Eo, 0)], g=[(0, 1.1), (Ud - .4, 2.2), (Ud, 2.4), (Ud + .35, 1), (Eo, 1)], speed=[(0, 'A'), (Ud - .1, 13), (Ud + .4, 6), (Eo, 'B')], rate=[(0, 0), (Eo, 0)], force=[(0, 0), (Eo, 0)],
    gn=[(0, 0), (Ud - .40, 0), (Ud + .22, 1), (Eo, 1)], gt=[(0, 0), (Ud - .6, 0), (Ud - .05, 1), (Eo, 1)], gf=[(0, 0), (Ud - .30, 0), (Ud - .02, 1), (Eo, 1)], on_l=[(0, 0), (Ud + .06, 0), (Ud + .27, 1), (Eo, 1)], on_r=[(0, 0), (Ud + .02, 0), (Ud + .20, 1), (Eo, 1)], hand_l=['way', (Ud - .10, 7.6, 4.6, 5.2), (Ud + .10, 6.0, 5.0, 2.6), (Ud + .27, 4.75, 4.25, 0.), (Ud + .37, 4.75, 4.25, -1.)], hand_r=['way', (Ud - .16, -7.5, 4.0, 5.2), (Ud + .04, -5.8, 4.4, 2.6), (Ud + .20, -4.6, 3.7, 0.), (Ud + .30, -4.6, 3.7, -1.)], foot_l=['way', (Ud - .30, 1.35, -3.2, 2.7), (Ud, 1.45, -1.35, 0.), (Ud + .10, 1.45, -1.35, -.6)], foot_r=['way', (Ud - .26, -1.35, -3.6, 2.7), (Ud + .05, -1.45, -1.95, 0.), (Ud + .15, -1.45, -1.95, -.6)],
    neck=[(0, N_['out']), (Ud - .1, N_['watch']), (Ud + .30, N_['still']), (Ud + .55, N_['low']), (Ud + 1.0, N_['low']), (Ud + 1.6, N_['watch']), (Eo, 'B')], mouth=[(0, 0, 6., 9.6), (Ud - .05, 0, 6.2, 8.2), (Ud + .22, .1, 3.6, 8.4), (Ud + .44, .15, 1.35, 8.7), (Ud + .75, .1, 1.7, 8.4), (Ud + 1.05, -.2, 1.75, 8.3), (Ud + 1.6, .2, 2.9, 7.8), (Eo, 'B')], look=[(0, -8, 0, 0), (Ud, -20, 0, 0), (Ud + .25, -26, 0, 3), (Ud + .44, -10, 0, 5), (Ud + .75, 8, 0, 0), (Ud + 1.05, 9, 0, -3), (Ud + 1.6, -10, 0, 0), (Eo, 'B')], jaw=[(0, 'A'), (Ud - .2, 30), (Ud + .2, 38), (Ud + .40, 6), (Ud + .62, 22), (Ud + 1.0, 26), (Ud + 1.4, 6), (Eo, 'B')], throat=[(0, 0), (Ud - .1, .5), (Ud + .3, 0), (Ud + .8, .5), (Ud + 1.3, 0), (Eo, 'B')], lids=[(0, 0), (Ud + .26, 0), (Ud + .36, .95), (Ud + .55, .1), (Eo, 'B')], breath=[(0, 0), (Ud, 1.), (Ud + .38, -1.4), (Ud + .85, 1.9), (Eo, 'B')],
    tail=[(0, TAILS['down']), (Ud - .2, LAST_), (Ud + .15, TAILS['prop']), (Ud + .42, TAILS['whip']), (Ud + .9, TAILS['down']), (Eo, 'B')], sway=[(0, 0), (Ud, 0), (Ud + .5, 2.4), (Ud + 1.1, -1.2), (Eo, 'B')], elbow_l=[(0, 'B'), (Ud + .3, 'B'), (Ud + .42, 1.2, 1.4, -.6), (Ud + .85, 1.1, 1.6, -.6), (Ud + 1.4, 'B'), (Eo, 'B')], elbow_r=[(0, 'B'), (Ud + .3, 'B'), (Ud + .42, 1.2, 1.4, -.6), (Ud + .85, 1.1, 1.6, -.6), (Ud + 1.4, 'B'), (Eo, 'B')], fan_l=[(0, 10, 1.35), (Ud + .20, 14, 1.4), (Ud + .42, -5, 1.05), (Ud + .75, 12, 1.35), (Ud + 1.5, 6, 1.2), (Eo, 'B')], fan_r=[(0, 10, 1.35), (Ud + .16, 14, 1.4), (Ud + .38, -5, 1.05), (Ud + .72, 12, 1.35), (Ud + 1.5, 6, 1.2), (Eo, 'B')], stamps=[(Ud + .02, 0, .6), (Ud + .20, -1, 1.2), (Ud + .27, 1, 1.3), (Ud + .37, 0, 1.0)]))
# over the net the wings fly open and tear her upright, the claws go forward; one stroke brakes; hind feet, then the hands; the weight comes down into arms and legs, a look to both sides, and she is at the bait
LINKS['strike_land'] = ('strike', 'eat', 3.3, dict(carried=lands, air=[(0, 'A'), (1.45, 1), (1.85, 0), (3.3, 0)], follow=[(0, 'A'), (1.5, 1), (1.95, 0), (3.3, 0)], high=[(0, 'A'), (1.60, 4.4), (1.90, 3.55), (2.12, 2.62), (2.42, 3.02), (2.8, 2.95), (3.3, 'B')], ahead=[(0, 'A'), (1.55, 0.), (2.1, .75), (2.5, .5), (3.3, 'B')], pitch=[(0, 'A'), (1.5, 0), (1.80, 14), (2.12, -7), (2.45, 2), (3.3, 'B')], roll=[(0, 'A'), (1.6, 0), (2.0, -3), (2.4, 1), (3.3, 'B')], yaw=[(0, 'A'), (2.0, 0), (2.4, 4), (2.75, -3), (3.3, 'B')], side=[(0, 'A'), (2.0, 0), (3.3, 'B')],
    hold=[(.75, 'brace', .6), (1.5, 'hover', .8)], legs=[(.55, 'reach', .55)], tuck=[(0, 'A'), (.12, .95), (.40, -.05), (1.5, -.05), (1.75, .5), (2.05, 1.6), (3.3, 'B')], early=[(0, 0), (.06, .20), (.5, .20), (.9, 0), (3.3, 0)], lift=[(0, 0), (.15, 0), (.55, 16), (.95, 20), (1.45, 7), (1.75, 6), (2.0, 0), (3.3, 0)], sweep=[(0, 0), (.2, 0), (.6, 18), (1.45, 26), (1.8, 5), (2.1, 0), (3.3, 0)], twist=[(0, 0), (.3, -.14), (1.4, -.2), (1.8, 0), (3.3, 0)], splay=[(0, 0), (.6, 4), (1.4, 4), (1.8, 0), (3.3, 0)], g=[(0, 'A'), (.35, 1.), (.62, 2.7), (1.3, 1.7), (1.75, 1), (3.3, 'B')], speed=[(0, 'A'), (.9, 15), (1.7, 6), (3.3, 'B')], rate=[(0, 0), (.84, 0), (1.0, .95), (1.45, .95), (1.62, 0), (3.3, 0)], force=[(0, 0), (.55, 0), (.92, .95), (1.4, .9), (1.68, 0), (3.3, 0)],
    gn=[(0, 0), (1.35, 0), (1.85, 1), (3.3, 1)], gt=[(0, 0), (.80, 0), (1.30, 1), (3.3, 1)], gf=[(0, 0), (1.42, 0), (1.66, 1), (3.3, 1)], on_l=[(0, 0), (1.46, 0), (1.84, 1), (3.3, 1)], on_r=[(0, 0), (1.52, 0), (1.92, 1), (3.3, 1)], hand_l=[(1.40, 1.80, 'B', 1.9)], hand_r=[(1.46, 1.89, 'B', 1.9)], foot_l=[(1.36, 1.66, 'B', 1.0)], foot_r=[(1.40, 1.72, 'B', 1.0)],
    neck=[(0, N_['watch']), (1.9, N_['still']), (2.14, N_['low']), (2.45, N_['watch']), (2.9, N_['watch']), (3.3, 'B')], mouth=[(0, 0, 5.6, 7.4), (1.75, 0, 5.4, 7.5), (2.14, .1, 1.9, 8.2), (2.42, 1.5, 3.1, 7.6), (2.60, 1.4, 3.1, 7.6), (2.84, -1.2, 3.0, 7.6), (2.98, -1.1, 2.7, 7.6), (3.3, 'B')], look=[(0, -20, 0, 0), (1.8, -22, 0, 0), (2.14, -22, 2, 4), (2.40, -10, 26, 6), (2.60, -11, 24, 4), (2.82, -12, -24, -6), (2.96, -20, -20, -4), (3.3, 'B')], jaw=[(0, 'A'), (.5, 14), (1.2, 36), (1.8, 30), (2.10, 6), (2.45, 22), (2.8, 14), (3.3, 'B')], throat=[(0, 0), (.9, .5), (1.7, .4), (2.2, 0), (3.3, 'B')], lids=[(0, 0), (1.86, 0), (1.94, .8), (2.2, 0), (3.3, 'B')], breath=[(0, 0), (1.9, 1.), (2.15, -.6), (2.7, 1.6), (3.3, 'B')], tail=[(0, TAILS['down']), (1.9, TAILS['prop']), (2.3, TAILS['down']), (3.3, 'B')], sway=[(0, 0), (1.9, 0), (2.4, 1.6), (3.3, 'B')], fan_l=[(0, 6, 1.2), (1.8, 8, 1.3), (2.12, -4, 1.1), (2.5, 6, 1.2), (3.3, 'B')], fan_r=[(0, 6, 1.2), (1.85, 8, 1.3), (2.16, -4, 1.1), (2.5, 6, 1.2), (3.3, 'B')], stamps=[(1.67, 0, .4), (1.80, 1, .9), (1.89, -1, 1.)]))
# one performance, cut in two where the mod lets her go: down on bent limbs, the hind legs throw her forward over her hands, the arms throw her up, and the wings open for the first great stroke
E_ = CROUCH + RISE; LINKS['up'] = ('stand', 'beat', E_, dict(carried=rises, air=[(0, 0), (1.15, 0), (1.75, 1), (E_, 1)], follow=[(0, 0), (1.0, 0), (1.95, 1), (E_, 1)], high=[(0, 'A'), (.55, 2.58), (.74, 2.60), (1.02, 3.45), (1.32, 5.7), (1.66, 6.9), (2.05, 6.6), (3.0, 4.7), (E_, 'B')], ahead=[(0, 'A'), (.55, .15), (.74, .30), (1.05, 1.0), (1.5, .3), (2.0, 0), (E_, 'B')], pitch=[(0, 'A'), (.55, -3), (.74, -2), (1.0, 17), (1.35, 8), (1.75, 0), (E_, 'B')], roll=[(0, 'A'), (.6, 0), (E_, 0)], yaw=[(0, 'A'), (.6, 0), (E_, 0)], side=[(0, 'A'), (.6, 0), (E_, 0)],
    hold=[(1.7, 'climb', .7), (E_, 'glide', 1.5)], legs=[(1.6, 'climb', .6), (E_, 'trail', 1.6)], tuck=[(0, 'A'), (.9, 1.4), (1.20, 1.0), (1.55, .1), (1.75, 0), (E_, 0)], lift=[(0, 0), (1.1, 0), (1.55, 9), (1.95, 0), (E_, 0)], sweep=[(0, 0), (1.1, 0), (1.6, 6), (2.2, 0), (E_, 0)], g=[(0, 1), (.9, 1.3), (1.6, 1.5), (2.4, 1.5), (3.6, 1), (E_, 1)], speed=[(0, 'A'), (1.2, 8), (E_, 26)], rate=[(0, 0), (1.52, 0), (1.72, .80), (3.55, .80), (E_, clips.SLOW)], force=[(0, 0), (1.05, 0), (1.50, 1.36), (3.2, 1.30), (E_, 1.)],
    gn=[(0, 1), (1.0, 1), (1.55, 0), (E_, 0)], gt=[(0, 1), (1.35, 1), (2.15, 0), (E_, 0)], gf=[(0, 1), (1.22, 1), (1.75, 0), (E_, 0)], on_l=[(0, 1), (1.14, 1), (1.50, 0), (E_, 0)], on_r=[(0, 1), (1.14, 1), (1.50, 0), (E_, 0)], hand_l=[(1.18, 1.9, 4.75, 4.25, 3.)], hand_r=[(1.18, 1.9, -4.6, 3.7, 3.)], foot_l=[(1.12, 1.9, 1.45, -1.35, 4.)], foot_r=[(1.10, 1.9, -1.45, -1.95, 4.)], wind=[(0, 'A'), (1.6, 1.25), (E_, 'B')],
    neck=[(0, 'A'), (.6, N_['low']), (.8, N_['low']), (1.2, N_['up']), (E_, N_['up'])], mouth=[(0, 'A'), (.55, 0, 1.75, 8.5), (.74, 0, 1.8, 8.5), (1.1, 0, 4.9, 8.8), (1.5, 0, 7.6, 9.6), (E_, 0, 7.6, 9.6)], look=[(0, 'A'), (.55, 4, 0, 0), (.74, 6, 0, 0), (1.1, 16, 0, 0), (1.5, 20, 0, 0), (E_, 20, 0, 0)], jaw=[(0, 'A'), (.6, 5), (1.0, 30), (1.35, 42), (2.1, 40), (2.5, 6), (E_, 'B')], throat=[(0, 0), (.9, .3), (1.3, .6), (2.1, .3), (2.6, 0), (E_, 0)], lids=[(0, 0), (E_, 0)], breath=[(0, 'A'), (.7, 1.9), (1.3, -.3), (E_, 0)], tail=[(0, 'A'), (.6, TAILS['high']), (1.0, TAILS['prop']), (E_, TAILS['prop'])], sway=[(0, 'A'), (.8, 0), (E_, 0)], fan_l=[(0, 'A'), (.6, -4, 1.1), (.85, -2, 1.1), (1.2, 12, 1.4), (E_, 12, 1.4)], fan_r=[(0, 'A'), (.6, -4, 1.1), (.85, -2, 1.1), (1.2, 12, 1.4), (E_, 12, 1.4)]))


# The same under a rider's hand, in a good half of the time: she must not feel late. Every key of it at another second, the wings' strokes and how hard they are new: open as soon as the hands have left the ground, and all her weight in the first one. It ends where the loops of ride.py begin
RIDE_CROUCH, RIDE_RISE, RIDE_HIGH, RIDE_ON, RIDE_AT, RIDE_UP = .45, 2.6, 27., 34., 22., 7.                    # seconds, metres in the game, metres a second ahead and up when it is over: FLIGHT FEEL's curve has the same numbers
WARP = ((0, .55, .9, 1.2, 1.75, 3.0, E_), (0, .27, RIDE_CROUCH, .62, 1.02, 2.1, RIDE_CROUCH + RIDE_RISE))
RIDE_NOSE, RIDE_GATHERS = 110., .30                                                                   # the mod turns her nose this fast at most, degrees a second, and in the first .3 s not all at once: a clip can answer that without a jerk in the hips
def ridden_rises(T):
    k = 1 / .75; b, vb = (RIDE_HIGH * k, RIDE_ON * k), (RIDE_UP * k, RIDE_AT * k); t = T - RIDE_CROUCH; P = hermite(np.clip(t, 0, RIDE_RISE), RIDE_RISE, (0., 0.), (0., 0.), b, vb) + np.outer(np.maximum(t - RIDE_RISE, 0), vb); v = np.gradient(P, axis=0); steep = np.where(t > 0, deg(np.arctan2(v[:, 0], np.maximum(v[:, 1], 1e-9))) + 3, 0); return P, nosed(np.clip(steep, -50, 40), RIDE_NOSE * np.clip(t / RIDE_GATHERS, 0, 1))      # she is three quarters of the size she is made in, so in her own metres it is further


def sooner(k, v):
    """The keys of one command at their new seconds."""
    w = lambda t: float(np.interp(t, *WARP))
    if callable(v) or np.isscalar(v): return v
    if k[:4] in ('hand', 'foot'): return [(w(x[0]), w(x[1]), *x[2:]) for x in v]
    if k in ('hold', 'legs'): return [(w(x[0]), x[1], w(x[0]) - w(x[0] - x[2])) for x in v]
    return [(w(x[0]), *x[1:]) for x in v]


R_ = RIDE_CROUCH + RIDE_RISE; LINKS['ride_up'] = ('stand', 'ride_drive', R_, {**{k: sooner(k, v) for k, v in LINKS['up'][3].items()}, **dict(carried=ridden_rises,
    rate=[(0, 0), (.86, 0), (1.00, 1.15), (1.40, 1.25), (1.62, .85), (2.0, .80), (2.5, .90), (2.78, .50), (R_, 1 / clips.ride.STRONG)], force=[(0, 0), (.46, 0), (.88, 1.50), (1.20, 1.74), (1.60, 1.50), (2.3, 1.45), (R_, 1.30)], g=[(0, 1), (.35, 1.4), (.65, 1.5), (.95, 1.6), (1.25, 2.3), (1.7, 1.4), (R_, 1)], speed=[(0, 'A'), (.62, 9), (R_, 30)],
    tuck=[(0, 'A'), (.40, 1.4), (.55, 1.1), (.82, .08), (.96, 0), (R_, 0)], lift=[(0, 0), (.45, 0), (.84, 14), (1.25, 0), (R_, 0)], sweep=[(0, 0), (.48, 0), (.90, -9), (1.40, 10), (2.0, 0), (R_, 0)], hold=[(1.0, 'climb', .5), (R_, 'fast', 1.2)], legs=[(.95, 'climb', .5), (R_, 'stream', 1.5)],
    gf=[(0, 1), (.63, 1), (1.08, 0), (R_, 0)], foot_l=[(.58, 1.33, 1.45, -1.35, 4.)], foot_r=[(.57, 1.33, -1.45, -1.95, 4.)])})


def speeds(t0, lasts, stops=False):
    """Seconds of even walking done after t seconds, for one who sets off at t0 and is at full speed `lasts` later; stops: who walks and slows down from t0 on."""
    def f(t): g = np.clip((t - t0) / lasts, 0, 1); s_ = lasts * (g ** 3 - g ** 4 / 2); return np.minimum(t, t0) + np.where(t > t0, lasts * g - s_, 0) if stops else s_ + np.maximum(t - t0 - lasts, 0)
    return f


STANDS = {k: BASE[k] for k in ('hand_l', 'hand_r', 'foot_l', 'foot_r')}


def sets_off(to, v, w):
    """Out of standing into an even walk (or turning on the spot): she leans into it, the left hind foot goes first, then the wrist on that side, then the other two."""
    end = 3.4; done = speeds(.3, 1.6); root = lambda t: goes(done(t), v, w); return ('stand', to, end, dict(root=root, steps=lambda T: steps(T, root, at=end, first=(.3, STANDS)), mix=(.25, 1.5), plus=dict(ahead=[(0, 0), (.62, .22 * v / WALKS), (1.5, 0), (end, 0)], high=[(0, 0), (.45, -.10), (1.2, 0), (end, 0)])))


def halts(of_, v, w):
    """Out of the walk into standing: right hind foot and right wrist stand already where they will stay, the left ones come up beside them; her weight runs on ahead over the arms and comes back."""
    end = 4.2; done = speeds(.2, 2.2, True); root = lambda t: goes(done(t), v, w); k = v / WALKS; return (of_, 'stand', end, dict(root=root, steps=lambda T: steps(T, root, last=(2.2, STANDS)), mix=(.9, 2.3), plus=dict(ahead=[(0, 0), (.9, 0), (2.05, .24 * k), (3.0, -.06 * k), (3.8, 0), (end, 0)], pitch=[(0, 0), (1.0, 0), (2.1, -2.2 * k), (3.0, .8 * k), (3.8, 0), (end, 0)], high=[(0, 0), (2.3, 0), (2.85, -.12), (3.5, .03), (end, 0)])))


def one_step(side):
    """Each foot once, for a small turn on the spot: 36 degrees."""
    w = 36 / 1.5 * side; end = 4.4; done = speeds(.3, 1.5); far = lambda t: np.where(t < 1.8, done(np.minimum(t, 1.8)), .75 + speeds(0., 1.5, True)(np.maximum(t - 1.8, 0))); root = lambda t: goes(far(t), 0., w)
    return ('stand', 'stand', end, dict(root=root, steps=lambda T: steps(T, root, at=1.3, first=(.3, STANDS), last=(2.3, STANDS)), via=(lambda T: gait(T - 1.3, v=0., w=20. * side), .3, 1.3, 2.4, 3.3)))


def comes_down(name, start, **first):
    """Down onto the ground: the legs reach for it, the hind feet take her, knees and hips give; then the trunk comes over forward while the wings fold, the wrists strike, right and left, the breast sinks between the shoulders, comes up and settles once. first: what the wings and the rest do in the air until then."""
    U = TOUCH[name]; R, L, end = U + 1.35, U + 1.49, U + 3.6; H = clips.HARD
    K = dict(air=[(0, 1), (U, 1), (U + .9, 0), (end, 0)], high=[(0, 'A'), (U - .1, 4.4), (U + .40, 3.72), (U + .85, 3.62), (R - .05, 3.02), (L + .16, 2.52), (L + .78, 3.24), (L + 1.45, 2.98), (end, 'B')], ahead=[(0, 'A'), (U - 1., 0), (U + .1, -.25), (L, .85), (L + .7, .45), (end, 'B')], pitch=[(0, 'A'), (U + .5, 0), (L + .14, -6), (L + .78, 3), (end, 'B')], roll=[(0, 'A'), (U, 0), (L - .1, -3), (L + .6, 2), (end, 'B')], yaw=[(0, 'A'), (U + 1, 0), (end, 'B')], side=[(0, 'A'), (U + .3, 0), (L + .1, -.12), (end, 'B')],
        tuck=[(0, 0), (U + .05, 0), (L - .05, 1.6), (end, 'B')], lift=[(0, 0), (U - 2.0, 0), (U - 1.40, 4), (U - .9, 0), (U + .05, 2), (U + .5, 16), (U + .85, 21), (R, 0), (end, 0)], sweep=[(0, 0), (U - 1.7, 0), (U - .8, 14), (U + .1, 26), (R - .1, 4), (end, 0)], twist=[(0, 0), (U - 1.4, 0), (U - .5, -.2), (U + .5, 0), (end, 0)], splay=[(0, 0), (U - 1.4, 0), (U - .4, 5), (U + .5, 0), (end, 0)], g=[(0, 1), (U - 1.1, 1), (U - .4, 1.7), (U + .5, 1.1), (end, 1)], rate=[(0, H), (U - .05, H), (U + .4, 0), (end, 0)], force=[(0, 1.34), (U - 1.4, 1.34), (U - .6, 1.52), (U, 1.45), (U + .8, 0), (end, 0)],
        gn=[(0, 0), (U - .5, 0), (R, 1), (end, 1)], gt=[(0, 0), (U - 2.7, 0), (U - 1.5, 1), (end, 1)], gf=[(0, 0), (U - 1.1, 0), (U - .5, 1), (end, 1)], on_l=[(0, 0), (U + .20, 0), (L - .17, 1), (end, 1)], on_r=[(0, 0), (U + .10, 0), (R - .17, 1), (end, 1)], hand_l=['way', (U + .3, 8.2, 5.4, 4.0), (L - .65, 7.2, 5.2, 3.7), (L - .3, 5.7, 4.7, 2.0), (L, 4.75, 4.25, 0.), (L + .15, 4.75, 4.25, -1.)], hand_r=['way', (U + .2, -8.2, 5.2, 4.0), (R - .65, -7.1, 4.9, 3.7), (R - .3, -5.5, 4.2, 2.0), (R, -4.6, 3.7, 0.), (R + .15, -4.6, 3.7, -1.)],
        foot_l=['way', (U - 1.1, 1.2, -2.1, 1.75), (U - .5, 1.38, -1.45, .95), (U, 1.45, -1.35, 0.), (U + .15, 1.45, -1.35, -.3)], foot_r=['way', (U - 1.1, -1.2, -2.3, 1.75), (U - .4, -1.38, -2.0, .95), (U + .1, -1.45, -1.95, 0.), (U + .25, -1.45, -1.95, -.3)],
        neck=[(0, N_['up']), (U + .2, N_['up']), (R, N_['still']), (L + .15, N_['watch']), (end, 'B')], mouth=[(0, 0, 8.4, 5.4), (U, 0, 8.4, 5.4), (R, 0, 3.2, 8.0), (L + .2, .1, 2.2, 8.1), (L + .8, .3, 3.3, 7.7), (end, 'B')], look=[(0, -10, 0, 0), (U, -14, 0, 0), (R, -24, 0, 2), (L + .75, -12, 3, 1), (end, 'B')], jaw=[(0, 'A'), (U - .7, 2), (U, 12), (R, 9), (L + .05, 3), (L + .55, 9), (end, 'B')], throat=[(0, 0), (end, 0)], lids=[(0, 0), (L - .15, 0), (L - .05, .8), (L + .25, 0), (end, 'B')], breath=[(0, 0), (U + .9, .8), (L + .1, -.5), (L + .85, 1.8), (end, 'B')],
        tail=[(0, HANGS), (U - 2.0, LOW_), (U - 1.4, LOW_), (U - .45, LAST_), (U + .25, LAST_), (U + .9, TAILS['prop']), (U + 1.6, TAILS['down']), (end, 'B')], sway=[(0, 0), (U + .4, 0), (U + 1.6, 1.2), (end, 'B')], fan_l=[(0, 8, 1.3), (L - .05, 9, 1.35), (L + .22, -3, 1.1), (L + .85, 6, 1.2), (end, 'B')], fan_r=[(0, 8, 1.3), (R - .05, 9, 1.35), (R + .25, -3, 1.1), (R + .9, 6, 1.2), (end, 'B')], stamps=[(U + .02, 0, .3), (R, -1, .9), (L, 1, 1.)])
    return start, 'stand', end, dict(K, carried=settles(name), follow=1., **first)


for n_, v_, w_ in (('walk', WALKS, 0.), ('turn_left', 0., TURNS), ('turn_right', 0., -TURNS)): LINKS[n_ + '_in'], LINKS[n_ + '_out'] = sets_off(n_, v_, w_), halts(n_, v_, w_)
LINKS['step_left'], LINKS['step_right'] = one_step(1), one_step(-1)
LINKS['land'] = comes_down('land', 'hover', hold=[(3., 'hover', .8)], legs=[(2.4, 'down', 1.4)], speed=[(0, 'A'), (3., 6), (6.6, 'B')])
LINKS['land_beat'] = comes_down('land_beat', 'beat', hold=[(2.7, 'hover', 1.6)], legs=[(1.9, 'hang', 1.3), (3.2, 'down', 1.3)], speed=[(0, 'A'), (2.6, 9), (3.75, 6), (7.35, 'B')])
for k_, v_ in dict(rate=[(0, clips.SLOW), (2.0, clips.SLOW), (2.7, clips.HARD), (3.7, clips.HARD), (4.15, 0), (7.35, 0)], force=[(0, 1.), (1.2, .95), (2.5, 1.40), (3.75, 1.45), (4.55, 0), (7.35, 0)], g=[(0, 1), (1.1, 1), (2.2, 1.9), (3.35, 1.7), (4.25, 1.1), (7.35, 1)], sweep=[(0, 0), (1.3, 0), (2.4, 16), (3.85, 26), (5., 4), (7.35, 0)], lift=[(0, 0), (1.3, 0), (2.3, 8), (3., 0), (3.85, 0), (4.3, 12), (5.1, 0), (7.35, 0)], twist=[(0, 0), (1.2, 0), (2.3, -.22), (3.4, -.2), (4.25, 0), (7.35, 0)]).items(): LINKS['land_beat'][3][k_] = v_


CUT = dict(up=(('take_off', 0., CROUCH, 'stand', 'rise_up'), ('rise_up', CROUCH, CROUCH + RISE, 'take_off', 'beat')), ride_up=(('ride_take_off', 0., RIDE_CROUCH, 'stand', 'ride_rise_up'), ('ride_rise_up', RIDE_CROUCH, RIDE_CROUCH + RIDE_RISE, 'ride_take_off', 'ride_drive')))      # one performance, more than one clip: name, from when, to when, out of what, into what


# what is heard and felt, seconds from the clip's beginning: hands and body that strike the ground, jaws that strike together, breath and voice
MOMENTS = dict(
    dazed_in=dict(struck=[.08], leftHandStrikes=[.46], armsGiveWay=[.95], breastFalls=[1.30], wingFalls=[1.68], headFalls=[1.62, 1.95], screams=[[.18, .95]], breathesOut=[2.1]),
    dazed=dict(breathesOut=[2.1, 6.0]), die_dazed=dict(breathesIn=[[.25, 1.02]], strengthGoes=[1.36], headFalls=[1.63], breathesOut=[[1.4, 2.9]], still=[3.2]), finish=dict(opensEyes=[.30], struck=[.80], screams=[[.86, 1.16]], breastFalls=[1.43], headFalls=[1.47], breathesOut=[[1.5, 2.3]], still=[2.4]),
    dazed_out=dict(wakes=[.62], shakesHead=[2.1, 2.7], rightHandStrikes=[2.62], leftHandStrikes=[3.06], tearsUp=[3.25], screams=[[3.35, 4.05]]),
    bite=dict(drawsBack=[.60], jawsOpen=[.95], jawsSnap=[1.13]),
    eat=dict(bites=[.36, 4.14], tears=[1.5, 5.45], chews=[2.12, 2.48, 6.0, 6.36], swallows=[2.62, 6.52], rightHandStrikes=[3.46]),
    listen=dict(turnsHead=[1.36, 2.96]),
    ground_fire=dict(drawsBreath=[[.5, 1.45]], coughs=[3.62]),
    wing_left=dict(screams=[[.8, 1.35]], wingStrikes=[1.22], leftHandStrikes=[1.86]), wing_right=dict(screams=[[.8, 1.35]], wingStrikes=[1.22], rightHandStrikes=[1.86]),
    snap=dict(looksDown=[.40], strikes=[1.04], bites=[1.18], screams=[[.62, 1.0]]),
    drop=dict(looksDown=[.38], heavesUp=[.80], breastFalls=[1.27], screams=[[.75, 1.18]]),
    tail=dict(looksBack=[.5], tailStrikes=[[1.33, 1.73]]),
    leap_off=dict(crouches=[.30], feetLeave=[OFF_], wingsBeat=[1.24]), leap_land=dict(feetStrike=[DOWN_], rightHandStrikes=[1.10], leftHandStrikes=[1.17], breastSinks=[1.27]), lunge=dict(drawsBack=[.25], goes=[.75], rightHandStrikes=[1.17], leftHandStrikes=[1.24], jawsSnap=[1.22], rightFootStrikes=[1.44], leftFootStrikes=[1.52], tears=[1.48, 1.70, 1.92]),
    sweep_fire=dict(leftHandStrikes=[.66, 5.46], drawsBreath=[[.35, 1.72]], coughs=[5.14]), sweep_fire_back=dict(rightHandStrikes=[.66, 5.46], drawsBreath=[[.35, 1.72]], coughs=[5.14]),
    stagger_left=dict(struck=[.04], screams=[[.12, .62]], leftHandStrikes=[.46, 1.56], canLeave=[1.56]), stagger_right=dict(struck=[.04], screams=[[.12, .62]], rightHandStrikes=[.46, 1.56], canLeave=[1.56]),
    roar_ground=dict(drawsBreath=[[.45, 1.10]], handsLeave=[.56], wingsOpen=[1.25], screams=[[1.14, 3.28]], leftHandStrikes=[3.92], rightHandStrikes=[4.00], canLeave=[4.30]),
    strike_land=dict(wingsOpen=[.35], screams=[[.7, 1.6]], feetStrike=[1.67], leftHandStrikes=[1.80], rightHandStrikes=[1.89], breastSinks=[2.12]),
    take_off=dict(crouches=[.55]),
    rise_up=dict(jumps=[.15], handsLeave=[.28], screams=[[.10, 1.3]]),
    ride_take_off=dict(crouches=[.27]), ride_rise_up=dict(jumps=[.09], handsLeave=[.20], wingsOpen=[.83], screams=[[.06, .95]]),
    lie_in=dict(breastSinks=[2.12]), lie=dict(breathesOut=[1.7, 5.6]), lie_out=dict(heavesUp=[1.2]), waits=dict(shakesWings=[[round(SHAKES + .1, 2), round(SHAKES + 2.2, 2)]], breathesOut=[2.3, 6.2, 11.0, 14.0]),
    **{n: dict(leftFootStrikes=[u], rightFootStrikes=[u + .1], rightHandStrikes=[round(u + 1.35, 2)], leftHandStrikes=[round(u + 1.49, 2)], breastSinks=[round(u + 1.65, 2)], breathesOut=[round(u + 2.35, 2)]) for n, u in TOUCH.items()})
for n, u in dict(bite=1.40, snap=1.50, drop=1.65, lunge=1.62, wing_left=1.88, wing_right=1.88, tail=1.85, leap_land=1.55, sweep_fire=5.48, sweep_fire_back=5.48).items(): MOMENTS[n]['canLeave'] = [u]      # from here on another blow may begin: hands and feet stand again


def footfalls(n):
    """Where a foot or a wrist is set down while she walks or turns: seconds from the clip's beginning."""
    lasts = STATES[n][1] if n in STATES else LINKS[n][2]; T = np.arange(-HZ, int(lasts * HZ) + 1) / HZ; V = STATES[n][0](T) if n in STATES else LINKS[n][3]['steps'](T); out = {}
    for k, word in dict(foot_l='leftFootStrikes', hand_l='leftHandStrikes', foot_r='rightFootStrikes', hand_r='rightHandStrikes').items(): h = V[k][:, 2] > .004; out[word] = [round(float(T[i + 1]) + 0., 2) for i in np.flatnonzero(h[:-1] & ~h[1:]) if -.01 <= T[i + 1] < lasts - .01]
    return {k: v for k, v in out.items() if v}


def ways(n):
    """What the table says of how the mod moves her. In the air: rows of clips.WAY, and how far above and behind the place where she will stand the clip begins. On the ground: rows of WALKED; a loop has only its speed and its turning."""
    if n in STATES and n in ROAMS: return dict(speed=ROAMS[n][0], turnRateRight=0. - ROAMS[n][1])
    if n not in WAYS_ON and n not in TOUCH: return None
    d_ = .05 if 'feet' in LINKS[n][3] else .1; t = np.round(np.arange(0, LINKS[n][2] + clips.AFTER + .001, d_), 2)
    if n in WAYS_ON: g = roams(n, t); return np.round(np.c_[t, g[:, 1], -g[:, 0], -g[:, 2]] + 0., 3).tolist()
    P, N = carried(n, t); e = .02; v = (carried(n, t + e)[0] - carried(n, np.maximum(t - e, 0))[0]) / np.minimum(2 * e, t + e)[:, None]; s = np.hypot(*v.T); acc = np.gradient(v, .1, axis=0) / 9.81; o = 0 * t
    return np.round(np.c_[t, N, o, s, np.where(s > .05, deg(np.arctan2(v[:, 0], v[:, 1])), 0), o, np.hypot(acc[:, 0] + 1, acc[:, 1]), P[:, 0] - P[0, 0], P[:, 1] - P[0, 1], o, o] + 0., 2).tolist(), np.round([P[0, 0], -P[0, 1]], 2).tolist()


WALKED = ['second', 'ahead', 'right', 'turnedRight']                                           # metres and degrees from where and how she stood when the clip began
LINKS_OF = {**{k: v[:2] for k, v in LINKS.items() if k not in CUT}, **{m: (a, b) for v in CUT.values() for m, _, _, a, b in v}}      # every clip that leads from one state to another: from, to


def flow(T, K, a, b, end):
    """One command of a link: through its keys, where 'A' and 'B' are what the state before and the one after say; what those two do meanwhile (breath, looking about) fades out and in."""
    k = a.shape[1]; i0, i1 = (int(np.argmin(np.abs(T - x))) for x in (0, end)); K = [(0, float(K)), (end, float(K))] if np.isscalar(K) else K or [(0, 'A'), (end, 'B')]; val = lambda v: a[i0] if v[1] == 'A' else b[i1] if v[1] == 'B' else A(v[1], float) if not np.isscalar(v[1]) else A(v[1:], float); t0 = max([v[0] for v in K if isinstance(v[1], str) and v[1] == 'A'] or [0]); t1 = min([v[0] for v in K if isinstance(v[1], str) and v[1] == 'B'] or [end])
    v = path(T, [(x[0], *np.broadcast_to(val(x), (k,))) for x in K], .03).reshape(len(T), k); u = min(.7, end * .4); return v + (a - a[i0]) * (1 - sm((T - t0) / u))[:, None] + (b - b[i1]) * sm((T - t1 + u) / u)[:, None]


def stepped(T, a, b, end, K, hand=True):
    """A hand or a foot that leaves the ground and stands somewhere else: (second it leaves, second it stands, x, z, how high it goes) each, or 'B' for x: where the next state has it. It rises softly; a hand comes down faster and faster, with her weight behind it."""
    i0, i1 = (int(np.argmin(np.abs(T - x))) for x in (0, end)); P = a.copy(); was = a[i0, :2].copy(); w = sm((T - K[0][0]) / .2) if K else 0 * T; P[T > 0] = P[T > 0] * (1 - w[T > 0, None]) + np.r_[was, 0.] * w[T > 0, None]
    for s, e, x, *more in K:
        to = b[i1, :2] if isinstance(x, str) else A((x, more[0]), float); top = more[-1]; g = np.clip((T - s) / (e - s), 0, 1); m = T >= s; P[m, :2] = (was + (to - was) * sm(np.clip(g / .86, 0, 1))[:, None])[m]; peak = .5; P[m, 2] = (np.where(g < peak, top * sm(g / peak), top * (1 - np.clip((g - peak) / (1 - peak), 0, 1) ** 2.1)) if hand else top * np.clip(np.sin(np.pi * sm(g)), 0, 1))[m]; was = to
    return np.where((T > end)[:, None], b, P)


def led(T, K, b, end):
    """A hand or a foot on a way of its own: (second, x, z, height) each. Below 0 it stands: so it comes down with the speed it has. At the end where the next state has it."""
    P = path(T, K, .025); P[:, 2] = .012 * np.logaddexp(0, P[:, 2] / .012); w = sm((T - end + .5) / .5)[:, None]; return P * (1 - w) + b * w


def plan(name, pre, post):
    """-> the moments, every command at each, what stamps on the ground: (second, side, how hard), the two loops' periods and where the later one begins"""
    full_ = lambda f, t: {k: (lambda v: np.tile(v, (len(t), 1)) if v.ndim == 1 and len(v) != len(t) else v.reshape(len(t), -1) if v.ndim else np.full((len(t), 1), float(v)))(A(v, float)) for k, v in {**BASE, **f(t)}.items() if k not in ('stamps', 'hold', 'legs')}
    full = lambda s, t: (lambda f, P: {k: (lambda v: np.tile(v, (len(t), 1)) if v.ndim == 1 and len(v) != len(t) else v.reshape(len(t), -1) if v.ndim else np.full((len(t), 1), float(v)))(A(v, float)) for k, v in {**BASE, **f(np.round((t % P) * HZ) / HZ % P)}.items() if k not in ('stamps', 'hold', 'legs')})(*of(s)); again = lambda s: of(s)[0](np.zeros(1)).get('stamps', [])
    if name in STATES: P = STATES[name][1]; T = np.arange(int(round((pre + P + post) * HZ)) + 1) / HZ - pre; return T, full(name, T), [(x + j * P, *y) for x, *y in again(name) for j in range(-3, 3)], P, P, None
    a, b, end, K = LINKS[name]; T = np.arange(int(round((pre + end + post) * HZ)) + 1) / HZ - pre; Va, Vb = full(a, T), full(b, T - end); PA, PB = of(a)[1], of(b)[1]; V = {k: led(T, K[k][1:], Vb[k], end) if k[:4] in ('hand', 'foot') and k in K and K[k][0] == 'way' else stepped(T, Va[k], Vb[k], end, K.get(k, [(.3, end - .3, 'B', .0)] if np.abs(Va[k][0, :2] - Vb[k][0, :2]).max() > .02 else []), k[:4] == 'hand') if k[:4] in ('hand', 'foot') else flow(T, K.get(k), Va[k], Vb[k], end) for k in Va}
    if 'steps' in K:
        over = lambda x, y, s0, s1: {k: x[k] + (y[k] - x[k]) * sm((T - s0) / (s1 - s0))[:, None] for k in x}
        if 'via' in K: mid = full_(K['via'][0], T); V = over(over(Va, mid, *K['via'][1:3]), Vb, *K['via'][3:])
        else: V = over(Va, Vb, *K['mix'])
        V.update(K['steps'](T))
    if 'limbs' in K: V.update(K['limbs'](T, V))                                                 # hands and feet by themselves in the world, where the mod carries her
    if 'feet' in K: V.update(K['feet'](T))                                                    # hands and feet by themselves, everything else through its keys
    for k, v in K.get('plus', {}).items(): V[k] = V[k] + (v(T) if callable(v) else path(T, v, .05)).reshape(len(T), -1)
    return T, V, [(x - j * PA, *y) for x, *y in again(a) for j in range(1, 4)] + [(x + end + j * PB, *y) for x, *y in again(b) for j in range(0, 3)] + list(K.get('stamps', [])), PA, PB, end


def after(T, t0, how, wait=.03, soft=.15): u = np.maximum(T - t0 - wait, 0) / soft; return 1.27 * how * u * u / (u + .3) * np.exp(1 - u)      # no corner where it begins: she is heavy, a blow needs a tenth of a second to go through her
def rings(T, t0, how, w=2.6, die=5.5): u = np.maximum(T - t0, 0); return how * np.exp(-die * u) * np.sin(2 * np.pi * w * u)


THICK = np.interp(np.arange(12), (0, 3, 5, 6, 8, 11), (1.30, 1.32, 1.12, .86, .66, .55))                       # how far her throat hangs under each joint of the neck (its far end)


def lifted(base, a, y, goal, loose, level=lambda x, z: 0 * x):
    """The neck lies on the ground and not in it: where a joint would come too low the whole stretch around it gives upwards, and the head stays where it is."""
    i = np.arange(12); K = np.exp(-.5 * ((i[:, None] - i) / 1.6) ** 2)
    for _ in range(6):
        from ground import fk
        F = fk(base, rad(a), rad(y), Ln); lack = np.maximum(THICK + level(F[:, 1:, 0], F[:, 1:, 2]) - F[:, 1:, 1], 0); lack[:, -1] = 0
        if lack.max() < .02: break
        J = np.tril(np.ones((12, 12))) * (Ln * np.cos(rad(a)))[:, None, :]; e = np.einsum('tji,tj->ti', J, lack) @ K * loose; q_ = np.einsum('tji,ti->tj', J, e); g = (q_ * lack).sum(1) / np.maximum((q_ * q_).sum(1), 1e-9); a = a + deg(g[:, None] * e); w = np.hanning(15)[1:-1]; w /= w.sum(); a = np.stack([np.convolve(np.pad(v, 6, 'edge'), w, 'valid') for v in a.T], 1); a, y, miss = stretch(base, a, y, Ln, goal, np.ones(len(a)), 4, loose)
    else: miss = np.linalg.norm(goal - fk(base, rad(a), rad(y), Ln)[:, -1], axis=1)
    return a, y, np.linalg.norm(goal - fk(base, rad(a), rad(y), Ln)[:, -1], axis=1)


WORLD = {}
GROUNDS = {}                                                                                # clips on ground that isn't level: name -> how high it is at (to her left, ahead), metres; storm.py's crater. Its `.wings` and `.fingers`: what wrists and fingers lie on, they go over a hole and not into it
PRE = dict(strike=2, hover=2, beat=2, leap_air=2)                                          # how often a loop runs before the clip begins, so that everything heavy hangs as it will


def swept(P, Q, d, s, w):
    """A finger that lies on the ground as P has it goes home to Q: first round over the ground, outside, then up. d: which way it lies at rest, s: 1 left wing, -1 right, w: how much of the way."""
    if w <= 0: return P
    if w >= 1: return Q
    az = lambda D: deg(np.arctan2(s * (D @ d)[0], (D @ d)[2])); far = (az(Q) - az(P)) % 360; far = far - 360 if far > 240 else far; return blend(to_left(s * far * w) @ P, Q, float(sm((w - .4) / .6)))


def one_behind(H, L):
    """Turns one behind the other: each counted from the one before, out comes each as a whole."""
    out = []
    for m in L: H = H @ m; out.append(H)
    return out


def flies_on(f, much, yaw, pitch, roll):
    """Neck, head and tail of a trunk that is torn about in the air: each joint hangs on the one before it like a weight on a spring, so the further out, the later it learns of it, and it swings through. What the trunk turns by is taken from them and given back late."""
    def wave(x, n, w0, w1, z0, z1):
        was = x; out = []
        for i in range(n): u = i / (n - 1); was = spring(was, w0 + (w1 - w0) * u, z0 + (z1 - z0) * u); out.append((was - x) * much)
        return np.stack(out, 1)
    y, p, l = wave(yaw, 12, 34., 26., .60, .50), wave(pitch, 12, 34., 26., .60, .50), wave(roll, 12, 40., 30., .75, .65); f.neck_yaw += np.diff(np.c_[0 * yaw, y], axis=1); f.neck += p; f.head += p[:, -1]; f.head_roll += .7 * l[:, -1]
    f.tail_yaw += wave(yaw, 16, 30., 26., .62, .50); f.tail -= wave(pitch, 16, 30., 26., .62, .50)


REACH = {}
SPREAD = {a: float(deg(np.arctan2(r.dir(f'toe{a}_1_L')[0], r.dir(f'toe{a}_1_L')[2]))) * .8 if a < 4 else 0. for a in (1, 2, 3, 4)}      # how far each toe lies to the side of the foot at rest


SOLE = {}
BENDS = legshape.NOW.get('bends') if legshape.NOW else None
NEAR = legshape.NOW.get('near', .36) if legshape.NOW else .36                                 # so near the ankle comes to the hip at most, a part of thigh and shin


def soles():
    """Her hind feet's skin, metres from the ball at rest, by the bone it hangs on (footskin.json), and how far the first joint of each toe lies from the ball."""
    if not SOLE:
        P = legshape.NOW['skin'] if legshape.NOW else json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'footskin.json')))['points']; h = lambda n: r.head[r.i(n)] * Z; ball = h('hind_foot_L') + r.dir('hind_foot_L') * q['leg'][2] * Z; SOLE['foot'] = A(P['hind_foot_L']) + h('hind_foot_L') - ball
        for a in (1, 2, 3, 4): SOLE[a] = h(f'toe{a}_1_L') - ball, [A(P[f'toe{a}_{j}_L']) for j in (1, 2, 3)], [h(f'toe{a}_{j + 1}_L') - h(f'toe{a}_{j}_L') for j in (1, 2)]
        SOLE['rest'] = min(SOLE['foot'][:, 1].min(), *(low_(a, (0,) * 4, 0., 0.) for a in (1, 2, 3, 4)))
    return SOLE


def bones(a, p, heel):
    """How steep the three bones of toe `a` lie, as `toe` says; on legs of another shape no joint bends farther than its skin and its claws bear (legshape.py, `bends`): what is too much for one joint goes on to the next, or is not done."""
    w = np.asarray(p[:3], float) if a < 4 else p[3] * A((1., 1.4, 1.8))
    if not BENDS: return w
    out = []; last = heel if a < 4 else -heel
    for v, (lo, hi) in zip(w, BENDS[a > 3]): x = v - last; x = hi - 2. * np.logaddexp(0, (hi - x) / 2.); x = -lo + 2. * np.logaddexp(0, (x + lo) / 2.); last = last + x; out.append(last)
    return A(out)


def low_(a, p, heel, grip):
    """The lowest point of one toe under the ball, its bones as steep as `toe` says."""
    at, skin, on = SOLE[a]; at = nose_up(-heel) @ at; y = 9.; shut = to_left(-SPREAD[a] * grip); w = bones(a, p, heel)
    for j in range(3):
        D = nose_up(-w[j] if a < 4 else w[j]) @ shut; y = min(y, at[1] + (skin[j] @ D.T)[:, 1].min()); at = at + D @ on[j] if j < 2 else at
    return y


def deepest(p, heel=0., grip=0.):
    """How far the lowest claw is under where the sole is at rest, with the toes held so (`toe`), the heel so high: so high the ball is while that claw touches."""
    S_ = soles(); y = min(float((S_['foot'] @ nose_up(-heel).T)[:, 1].min()), *(low_(a, p, heel, grip) for a in (1, 2, 3, 4))) - S_['rest']; return .02 * float(np.logaddexp(0, -y / .02)) - .02 * np.log(2)


FOLD = legshape.NOW.get('fold', .34) if legshape.NOW else .34                                 # thigh and shin come no nearer to each other in a step: the ankle's distance from the hip, as a part of both


def fitted(toe, near):
    """The toes as steep as told, or less, so that the leg need not fold nearer than FOLD, as far as flatter toes help. near(toes) -> how near the ankle would come to the hip."""
    less = lambda u: np.r_[np.where(toe[:3] > 0, toe[:3] * u, toe[:3]), toe[3]]; x = near(toe); lacks = .03 * float(np.logaddexp(0, (FOLD - x) / .03)); v = lacks / max(near(less(0.)) - x, .05); return less(1 - v / (1 + v ** 4) ** .25)


def reached(heel, point, rest, ball, hip, far=.84, most=.92):
    """A foot that would be out of the leg's reach rises on its toes, as anybody's does: so many degrees more the heel comes up, the ball stays where it is, as far as that brings the ankle nearer (it does not under a leg that is stretched forwards). `far`: from this part of thigh and shin on, `most`: more than this the leg is not to be stretched."""
    full = (q['leg'][0] + q['leg'][1]) * Z; way = to_left(point); at = lambda h: float(np.linalg.norm(ball - way @ nose_up(-h) @ unit(rest) * q['leg'][2] * Z - hip)) / full; x = at(heel)
    if x <= far: return 0.
    lacks = x - far - (most - far) * np.tanh((x - far) / (most - far)); gains = max(x - at(heel + 15.), 0) / 15.; room = max(70. - heel, 0) * .8; return float(room * np.tanh(lacks / (room * gains + 1e-6)) * sm(gains / .006)) if room else 0.


def gives(s, toe, heel, point, rest, at, rise, up, hip):
    """What gives way where a leg would be folded or stretched farther than it bears: degrees the heel comes up (or down), how much flatter the toes of a foot in the air are held (0 to 1), metres the ball goes across and along the ground, away from under the hip, and how much less high a foot in the air is lifted. at: where the ball is to be on the ground; rise(toe, heel): how high it is over that; up: how high the foot is meant to be."""
    full = (q['leg'][0] + q['leg'][1]) * Z; way = to_left(point); less = lambda u: np.r_[np.where(toe[:3] > 0, toe[:3] * u, toe[:3]), toe[3]]; to = lambda h, u=1.: at + A((0, rise(less(u), h), 0)) - way @ nose_up(-h) @ unit(rest) * q['leg'][2] * Z - hip; near = lambda h, u=1.: float(np.linalg.norm(to(h, u))) / full
    more = reached(heel, point, rest, at + A((0, rise(toe, heel), 0)), hip) * (1 - float(sm(np.clip(up / .25, 0, 1)))); x = near(heel); lacks = .02 * float(np.logaddexp(0, (.47 - x) / .02)); room = max(heel + 4., .01); gains = max(near(heel - 10.) - x, 0) / 10.; h = heel + more - float(room * np.tanh(lacks / (room * gains + 1e-6)) * sm(min(gains / .003, 1)))
    x = near(h); v = .03 * float(np.logaddexp(0, (FOLD - x) / .03)) / max(near(h, 0.) - x, .05); flat = v / (1 + v ** 4) ** .25 * float(sm(np.clip(up / .10, 0, 1))); e = to(h, 1 - flat); l = np.linalg.norm(e); t = l + .03 * full * float(np.logaddexp(0, (.46 - l / full) / .03)); down = e[1] + np.sqrt(e[1] ** 2 + t * t - l * l); most = .75 * max(up, 0) + 1e-4; down = float(most * np.tanh(down / most)); e = e - A((0, down, 0)); l = np.linalg.norm(e); t = l + .03 * full * float(np.logaddexp(0, (.44 - l / full) / .03)); a = unit(A((s * .35 * full + e[0], 0, e[2]))); b = float(e @ a); v = a * (np.sqrt(max(b * b + t * t - l * l, 0)) - b)
    flat_ = A((e[0], 0, e[2])); b = float(np.linalg.norm(flat_)); t = l - .015 * full * float(np.logaddexp(0, (l / full - .945) / .015)); near_ = b - np.sqrt(max(b * b - l * l + t * t, 0)); v = v - flat_ / max(b, 1e-6) * .5 * np.tanh(near_ / .5) * (1 - float(sm(np.clip(up / .15, 0, 1))))      # a foot that stands and is out of reach even on its toes is dragged after her
    return A((h - heel, flat, v[0], v[2], down))


def about_(v):
    """Right hip down, to the left, nose up, degrees -> a turn."""
    w = rad(A((-v[2], v[1], v[0]), float)); n = np.linalg.norm(w)
    if n < 1e-9: return np.eye(3)
    w = w / n; K = np.array([[0, -w[2], w[1]], [w[2], 0, -w[0]], [-w[1], w[0], 0]]); return np.eye(3) + np.sin(n) * K + (1 - np.cos(n)) * K @ K


OWN = {}


def perform(name):
    """-> joints counted from `root` (pictures, 189, 4, 4, the rig's units), the seconds of the pictures"""
    A_, B_ = (name, name) if name in STATES else LINKS[name][:2]; pre = of(A_)[1] * PRE.get(A_, 1); post = .8; land = GROUNDS.get(name); level = land or (lambda x, z: 0 * x); under_wings = getattr(land, 'wings', level); under_fingers = getattr(land, 'fingers', under_wings); link = {} if name in STATES else LINKS[name][3]; word = lambda k: {**WORDS, **{x: y for x, y in of(A_)[0](np.zeros(1)).items() if x in WORDS}}[k]; T, V, stamps, PA, PB, end = plan(name, pre, post); n = len(T); one = lambda k: V[k][:, 0]
    # the body: heavy, on springy limbs; a hand that comes down shakes it
    sink = {s: sum((after(T, t, h) for t, d, h in stamps if d in (s, 0)), 0 * T) for s in (1, -1)}; mus = {**dict(high=13., roll=9., pitch=14., yaw=8., side=8., ahead=9.), **link.get('muscle', {})}; high = spring(one('high'), mus['high'], .72) - .10 * (sink[1] + sink[-1]); roll = spring(one('roll') + 2.6 * (sink[-1] - sink[1]), mus['roll'], .7); pitch, yaw = spring(one('pitch'), mus['pitch'], .75), spring(one('yaw'), mus['yaw'], .8)      # muscle: how quickly she throws herself about, more in a blow of the whole body; trail: the shut wings follow so many seconds later and this softly, where the whole trunk is thrown
    way, nose = link['carried'](T) if 'carried' in link else (np.zeros((n, 2)), 0 * T)            # how the mod moves and turns her meanwhile: up and ahead from where she stands or will stand, and the nose
    bed = 2.43 - one('sunk') - .9 * np.sin(rad(pitch)) + (level(one('side'), 1.8 + one('ahead') + way[:, 1]) - way[:, 0] if land else 0); high = np.where(np.abs(one('air')) > .5, high, bed + .05 * np.logaddexp(0, (high - bed) / .05))                # her breast: under it is the ground
    p = np.stack([spring(one('side'), mus['side'], .8), high + way[:, 0], PIVOT[2] + spring(one('ahead'), mus['ahead'], .78) + way[:, 1]], 1); pitch = pitch + nose * one('follow'); R = np.stack([to_left(a) @ nose_up(b) @ lean_left(-d) for a, b, d in zip(yaw, pitch, roll)]); acc = np.gradient(np.gradient(p + (np.c_[0 * T, 0 * T, link['root'](T)[:, 1]] if 'feet' in link else 0), 1 / HZ, axis=0), 1 / HZ, axis=0); acc = np.stack([spring(np.clip(acc[:, j], -120, 120), 60., 1.) for j in range(3)], 1); place = lambda x: p + np.einsum('tab,b->ta', R, at_rest(x)); root_n, root_t = place('neck_001'), place('tail_001')
    # wings and skin: the shut wings of the air under it, and the air's small life in the skin
    ps = pre; clock = ((0., (-pre) % PA, 0., PA),) if end is None else ((0., (-pre) % PA, 0., PA), (ps + end, 0., 1.0, PB)); w = V['wind'][:, 0]; air = {k: (lambda t, v=one(k): v) for k in ('tuck', 'lift', 'sweep', 'twist', 'splay', 'close', 'heat', 'rate', 'force', 'g', 'speed', 'fore_up', 'fore_on', 'tilt', 'swing', 'buffet', 'gaze', 'hang', 'drag', 'blow', 'broken')}; air['ahead'] = lambda t: one('early'); told = lambda k: [(-1., word(k))] + [(x[0] + ps, *x[1:]) for x in link[k]] if k in link else word(k); f = Flight(c, (n - 1) / HZ, dict(air, hold=told('hold'), legs=told('legs'), **({'at': (ps + end, BEGINS[B_])} if B_ in BEGINS and end is not None else {'at': (ps, 0.)} if A_ in OTHERS else {}), quiet=lambda t: .8 * w, jaw=lambda t: one('jaw'), throat=lambda t: one('throat'), lids=lambda t: one('lids')), clock=clock, period=PA)
    for s, k in ((1, 'l'), (-1, 'r')):
        if V['raise_' + k].any() or V['back_' + k].any(): u_, b_ = one('raise_' + k), one('back_' + k); w_ = f.W[s]; w_['ea'], w_['ef'], w_['wa'], w_['wf'] = w_['ea'] + u_, w_['ef'] + late(u_, .12) * 1.1, w_['wa'] - b_, w_['wf'] - .5 * late(b_, .1)
    if V['lash'].any():
        for i in range(16): f.tail_yaw[:, i] += late(one('lash'), .035 * i) * (.30 + .085 * i)
    if V['loose'].any(): flies_on(f, one('loose'), yaw, pitch, roll)
    for s, K_ in link.get('after', {}).items():                                                 # one wing does what the other does, only so much later: {1 or -1: (second, seconds later) each}
        k_ = np.clip(np.arange(n) - np.interp(T, *zip(*K_)) * HZ, 0, n - 1); i0 = k_.astype(int); i1 = np.minimum(i0 + 1, n - 1); part = lambda v: v[i0] + (v[i1] - v[i0]) * (k_ - i0).reshape(-1, *[1] * (v.ndim - 1)); f.W[s] = {a: {u: part(x) for u, x in v.items()} if isinstance(v, dict) else part(v) for a, v in f.W[s].items()}
    for x in link.get('snaps', ()):                                                            # the jaws hang on a spring and shut softly, in a fifth of a second; a bite shuts them within four pictures, they rebound a little
        w = np.clip((T - x + .07) / .07, 0, 1) ** 1.8 * (1 - sm((T - x - .12) / .16)); f.jaw = f.jaw * (1 - w) + w * (.6 + rings(T, x, 7., 7., 16.))
    # neck: heavy, it hangs on the body; the head stays where it wants to be
    push = np.stack([acc[:, 1], acc[:, 2]], 1); NA, _ = chain(V['neck'], Ln, root_n, push * .35, 11., .66, np.interp(np.arange(12), (0, 5, 11), (.10, .20, .26)), floor=level, thick=np.interp(np.arange(12), (0, 11), (.62, .50)), start=V['neck'][0]); mouth, look = V['mouth'], V['look']
    HU, HL, HR = look.T; e, l = rad(HU + 6), rad(HL); my, mz = MOUTH[1] * np.cos(e) + MOUTH[2] * np.sin(e), MOUTH[2] * np.cos(e) - MOUTH[1] * np.sin(e); skull = mouth - np.stack([mz * np.sin(l), my, mz * np.cos(l)], 1); d = skull - root_n; ln = np.linalg.norm(d, axis=1); m, soft = .91 * Ln.sum(), .06 * Ln.sum(); short = np.where(ln < m, ln, m + soft * np.tanh(np.maximum(ln - m, 0) / soft)); skull = root_n + d / ln[:, None] * short[:, None]      # never quite straight
    to = deg(np.arctan2(skull[:, 0] - root_n[:, 0], skull[:, 2] - root_n[:, 2])); yn = to[:, None] * np.interp(np.arange(12), (0, 4, 11), (.55, 1., 1.))[None] + (HL - to)[:, None] * sm((np.arange(12) - 5.) / 7.)[None]; yn = yn + V['bend']; yn = np.stack([late(yn[:, i], .06 * (1 - i / 11.)) for i in range(12)], 1); laid = one('laid')[:, None] * np.interp(np.arange(12), (5, 7), (1., 0.)); NA, yn, loose = NA + (LAID[0] + np.stack([late(V['arch'][:, i], .05 * (11 - i) / 11.) for i in range(12)], 1) - NA) * laid, yn + (LAID[1] - yn) * laid, 1 - laid; NA, NY, miss = lifted(root_n, *stretch(root_n, NA, yn, Ln, skull, np.ones(n), 8, loose)[:2], skull, loose, level)
    held = np.ones(n)
    for a_, b_ in link.get('unroll', ()):                                                       # from one shape of the neck straight into another, where the way there would flip over
        i0, i1 = (int(round((x + pre) * HZ)) for x in (a_, b_)); w = soft5(np.arange(i1 - i0) / (i1 - i0))[:, None]; NA[i0:i1], NY[i0:i1] = NA[i0] * (1 - w) + NA[i1] * w, NY[i0] * (1 - w) + NY[i1] * w; held *= 1 - soft5((T - a_) / (.3 * (b_ - a_))) * (1 - soft5((T - b_ + .4 * (b_ - a_)) / (.4 * (b_ - a_))))      # meanwhile the head goes where the neck takes it
    w = np.exp(-.5 * (np.arange(-48, 49) / 14.) ** 2); w /= w.sum(); NA, NY = (np.stack([np.convolve(np.pad(v, 48, 'edge'), w, 'valid') for v in a.T], 1) for a in (NA, NY)); NA, NY, miss = stretch(root_n, NA, NY, Ln, skull, held, 4, loose)      # no part of so heavy a neck starts all at once: somebody may be sitting on it
    if name in OWN: NA, NY, HU, HL, HR = OWN[name](T, end, root_n, V, NA, NY, look)             # a neck that has a way of its own (neckway.py); none of the clips here has
    # tail: on the ground behind her
    run, SY = 0, np.empty((n, 16)); sway, fling = one('sway'), one('fling')      # fling: the same out of the root of the tail, where a lizard's bends most: degrees for the first joint, a fifth less for each after it
    for i in range(16): run = run + late(sway, V['lag'][n // 2, 0] * i) * (.35 + .09 * i) + late(fling, V['lag'][n // 2, 0] * i) * max(1 - .2 * i, 0); SY[:, i] = spring(yaw * (1 - i / 22.) + run, 9., .7)
    TA, _ = chain(V['tail'], Lt, root_t, push, 8.2, .60, np.interp(np.arange(16), (0, 6, 15), (.05, .13, .20)), floor=level, thick=np.interp(np.arange(16), (0, 5, 15), (.62, .42, .14)), start=V['tail'][0], pitch='tail', yaw=SY)
    hang = spring(-acc[:, 1] * .55, 9., .45); fan = {s: V['fan_' + k] - np.stack([sum((rings(T, t, 7. * h) for t, d, h in stamps if d in (s, 0)), 0 * T) - np.clip(hang, -9, 9), 0 * T], 1) for s, k in ((1, 'l'), (-1, 'r'))}; fan = {s: np.stack([spring(late(v, link['trail'][0]), link['trail'][1], .85) for v in x.T], 1) for s, x in fan.items()} if 'trail' in link else fan; Mir = {1: np.eye(3), -1: np.diag((-1, 1, 1.))}; rest_foot = r.dir('hind_foot_L')

    def over_(x, i): x = R[i] @ (x * Z - PIVOT) + p[i]; return float(x[1] - (under_wings(x[0], x[2]) if land else 0))      # how high a wrist is over the ground

    def tilt(i, x, z, up):                                                                     # a hind foot on a slope lies along it, as far as the ground says so (`.tilts`: second -> 0 to 1)
        if not hasattr(land, 'tilts'): return 0.
        return float(land.tilts(T[i])) * deg(np.arctan2(float(level(A(x), A(z + .7))) - float(level(A(x), A(z - .5))), 1.2)) * (1 - np.tanh(max(float(up), 0) / .5))

    MEND = {}

    def of_leg(k, i):
        """How much this leg is on the ground's way and on tall legs' way, and the picture of the air it hangs in: `behind`, seconds one leg does all that later than the other."""
        j = max(i - int(round(float(V['behind_' + k][i, 0]) * HZ)), 0); return float(V['gf'][j, 0]), float(V['tall'][j, 0]) * (1 - float(V['old_' + k][j, 0])), j

    def pose(i, LAIN={}, TP={}, HE={}, ask=False):
        tall = float(V['tall'][i, 0]); ck = float(V['cheek'][i, 0]); Rt = R[i].T; fly, gn, gt, gf = (float(V[k][i, 0]) for k in ('air', 'gn', 'gt', 'gf')); bow = np.clip(acc[i, 1] * .05, -4, 6) * .8 * (1 - fly) + f.arch[i] * .35 * fly + V['hunch'][i, 0]; cu_ = V['curl'][i, 0]; t = {k: to_left(cu_ * .3) @ nose_up(bow * v) for k, v in zip(SPINE, (-.6, -.2, .3, .6, .6))}; t['pelvis'] = to_left(-cu_ * .8) @ lean_left(f.rock[i] * .5 * fly) @ nose_up((2 + f.nod[i]) * fly)
        if tall: hp = V['hip'][i] * tall; t['pelvis'] = t['pelvis'] @ about_(hp); t.update({k: about_(-hp / 3) @ t[k] for k in SPINE[1:4]})
        aims = {k: Rt @ to_left(y) @ lean_left(-HR[i] * ((j / 11.) ** 1.5 * .55 * (1 - ck) + ck * .70 * (max(j - 4, 0) / 7.) ** 1.4)) @ nose_up(b - e) for j, (k, y, b, e) in enumerate(zip(NECK, NY[i], NA[i], q['neck_up']))}; aims['head'] = Rt @ to_left(HL[i]) @ lean_left(-HR[i]) @ nose_up(HU[i] - q['pitch']); aims.update({k: Rt @ to_left(y) @ nose_up(e - b) for k, y, b, e in zip(TAIL, SY[i], TA[i], q['tail_up'])})
        if gn < 1 or gt < 1:                                                                  # neck and tail as in the air: counted from her body
            Y = np.cumsum(f.neck_yaw[i]); rl = f.head_roll[i]; O = {k: to_left(w_) @ lean_left(-rl * (j / 11.) ** 1.5 * .55) @ nose_up(b - e) for j, (k, w_, b, e) in enumerate(zip(NECK, Y, f.neck[i], q['neck_up']))}; O['head'] = to_left(Y[-1] + f.neck_yaw[i, -1] * 1.5) @ lean_left(-rl) @ nose_up(f.head[i] - q['pitch']); aims.update({k: blend(v, aims[k], gn) for k, v in O.items()}); aims.update({k: blend(to_left(w_) @ nose_up(e - b), aims[k], gt) for k, w_, b, e in zip(TAIL, f.tail_yaw[i], f.tail[i], q['tail_up'])})
        jw = f.jaw[i]; t['jaw'] = nose_up(q['jaw'] - jw); up = np.tanh(jw / 2.2) * (1 - 1.6 * sm(jw / 44.)); t.update(tongue_1=nose_up(8 * up), tongue_2=nose_up(-5 * up), tongue_3=nose_up(-3 * up)); tg = float(V['tongue'][i, 0]); t.update({'tongue_1': to_left(-16 * tg) @ nose_up(10 * tg), 'tongue_2': to_left(-38 * tg) @ nose_up(-6 * tg), 'tongue_3': to_left(24 * tg) @ nose_up(-8 * tg), 'tongue_4': to_left(26 * tg)} if tg > .01 else {}); lid = f.C['lids'][i]; t.update(blink(r, lid) if lid > .001 else {}); b, th = V['breath'][i, 0] * (1 - fly) + f.breath[i] * fly, f.C['throat'][i]
        mv = {'pelvis': (f.sway[i] * fly, f.y[i] * fly, f.z[i] * fly), 'ribs_L': (.045 * b, 0, 0), 'ribs_R': (-.045 * b, 0, 0), 'belly': (0, -.03 * b, 0), 'throat_1': (0, -.05 * th, 0), 'throat_2': (0, -.13 * th, 0), 'throat_3': (0, -.12 * th, 0)}; t.update({'wing_root_' + x: turn((0, 0, 1), s * SHRUG * V['on_' + k][i, 0]) for s, x, k in ((1, 'L', 'l'), (-1, 'R', 'r'))}); body = r.pose(t, moves=mv)
        for s, x, k in ((1, 'L', 'l'), (-1, 'R', 'r')):
            gf, tall, il = of_leg(k, i); X = A((s, 1, 1.)); fx, fz, fu = V['foot_' + k][i]; j = r.i('thigh_' + x); hip = body[j, :3, :3] @ r.head[j] + body[j, :3, 3]; TP[k] = V['toe_' + k][i]; HE[k] = float(V['heel_' + k][i, 0]); lifted_ = lambda tp, he=None: fu + (deepest(tp - V['slant_' + k][i, 0] * A((1, 1, 1, -1)), float((HE[k] if he is None else he) - V['slant_' + k][i, 0]), float(V['grip_' + k][i, 0])) * tall if tall else 0.)
            if ask: MEND[k].append(gives(s, TP[k], HE[k], s * float(V['point_' + k][i, 0]), rest_foot * X, A((fx, BALL + OVER * tall + V['over_' + k][i, 0] + float(level(A(fx), A(fz))), fz)), lifted_, fu, R[i] @ (hip * Z - PIVOT) + p[i]) * tall * V['stretches'][i, 0] if tall else np.zeros(5)); continue
            if MEND: m = MEND[k][i]; HE[k] += m[0]; TP[k] = np.r_[np.where(TP[k][:3] > 0, TP[k][:3] * (1 - m[1]), TP[k][:3]), TP[k][3]]; fx, fz, fu = fx + m[2], fz + m[3], fu - m[4]
            if tall and V['fits'][i, 0] and fu > .002 and not MEND:
                ft_ = to_left(s * float(V['point_' + k][i, 0])) @ nose_up(-HE[k]) @ unit(rest_foot * X) * q['leg'][2]; hw = R[i] @ (hip * Z - PIVOT) + p[i]; g_ = BALL + OVER * tall + V['over_' + k][i, 0] + float(level(A(fx), A(fz))); ft_w = float(sm(np.clip(fu / .10, 0, 1))); TP[k] = TP[k] * (1 - ft_w) + ft_w * fitted(TP[k], lambda tp: float(np.linalg.norm(A((fx, g_ + lifted_(tp), fz)) - ft_ * Z - hw)) / (Z * (q['leg'][0] + q['leg'][1])))
            fu = lifted_(TP[k]); ball = (Rt @ (A((fx, BALL + OVER * tall + V['over_' + k][i, 0] + fu + float(level(A(fx), A(fz))), fz)) - p[i]) + PIVOT) / Z; air = np.tanh(fu / .35); tl = tilt(i, fx, fz, fu); fdir = Rt @ nose_up(tl - HE[k]) @ unit(rest_foot * X + A((0, 0, .12 * pitch[i] / 20. - .35 * air))); kk = float(V['kick_' + k][i, 0]); kk = kk * sm((fu - .55) / .9) if kk < 0 else kk; kw = min(max(kk, 0.), 1.); fdir = unit(fdir * (1 - kw) + unit(ball - hip) * kw) if kw else fdir; ank = ball - fdir * q['leg'][2]; d0 = ank - hip; l_ = np.linalg.norm(d0); m_ = .965 * (q['leg'][0] + q['leg'][1]); l2 = l_ if l_ < .8 * m_ else .8 * m_ + .2 * m_ * np.tanh((l_ - .8 * m_) / (.2 * m_)); u_, v_, _ = reach(hip, hip + d0 / l_ * l2, q['leg'][0], q['leg'][1], Rt @ (A((.42, .15, 1.)) * X)); cu = 0.
            if gf < 1:                                                                       # legs that hang in the air
                th_, sh_, ft_, sp, cu = f.legs[s][il]; dr = lambda a_, o_: A((s * np.sin(rad(o_)), -np.cos(rad(a_)) * np.cos(rad(o_)), np.sin(rad(a_)) * np.cos(rad(o_)))); u_, v_, fdir = (unit(a_ * (1 - gf) + b_ * gf) for a_, b_ in zip((dr(th_, sp), dr(sh_, sp * .25), dr(ft_, sp * .1)), (u_, v_, fdir))); cu = cu * (1 - gf)
                for a in (1, 2, 3, 4):
                    for b_ in (1, 2, 3): t[f'toe{a}_{b_}_{x}'] = nose_up((-cu if a < 4 else cu * .8) * (.8 + .25 * b_) * .6)
            if kk:                                                                           # claws drawn in before the kick, stretched in it
                for a in (1, 2, 3, 4):
                    for b_ in (1, 2, 3): t[f'toe{a}_{b_}_{x}'] = nose_up((-52 * max(-kk, 0) + 14 * kw) * (1 if a < 4 else -.8) * (.7 + .25 * b_))
            if tall:                                                                         # the ball where it is told, the heel as high as it is told, the knee over the foot
                hg = float(V['hung_' + k][i, 0]); Gd = blend(Rt, np.eye(3), hg) if hg else Rt; ball = ball * (1 - hg) + (hip + V['trail_' + k][i] * X / Z) * hg; out_ = to_left(s * float(V['point_' + k][i, 0])); ft2 = Gd @ out_ @ nose_up(-HE[k]) @ unit(rest_foot * X); an2 = ball - ft2 * q['leg'][2]; full = q['leg'][0] + q['leg'][1]; d0 = an2 - hip; d0 = d0 + Gd @ A((0, -.6, -.8)) * full * .05 * np.logaddexp(0, (NEAR - np.linalg.norm(d0) / full) / .05) * (0. if MEND and hg < .5 else 1.); l_ = np.linalg.norm(d0); l2 = l_ if l_ < .88 * full else full * (.88 + .105 * np.tanh((l_ / full - .88) / .105)); u2, v2, _ = reach(hip, hip + d0 / l_ * l2, q['leg'][0], q['leg'][1], (lambda w_: Gd @ out_ @ A((s * float(V['knee_' + k][i, 0]), .15 + .85 * w_, 1. - w_)))(float(sm(np.clip(d0 / l_ @ (Gd @ out_)[:, 2], 0, 1)))));      # the knee ahead of a leg that hangs, above one that is stretched forwards: never on its line
                u_, v_, fdir = (unit(a_ * (1 - tall) + b_ * tall) for a_, b_ in ((u_, u2), (v_, v2), (fdir, ft2))); REACH.setdefault(s, []).append((T[i], l_ / full, *(float((R[i] @ (v_o * Z - PIVOT) + p[i])[1]) for v_o in (hip, an2, ball)), HE[k], *TP[k], fu, *(MEND[k][i][2:4] if MEND else (0., 0.)), float(V['foot_' + k][i, 2]) if gf > .9 else 9.))
            aims['thigh_' + x], aims['lower_leg_' + x], aims['hind_foot_' + x] = u_, v_, fdir
            j = r.i('wing_arm_' + x); shd = body[j, :3, :3] @ r.head[j] + body[j, :3, 3]; hx, hz, hu = V['hand_' + k][i]; wr = (Rt @ (A((hx, WRIST + hu + float(level(A(hx), A(hz))), hz)) - p[i]) + PIVOT) / Z; Pa, Pf, Pt = planted(r, q, shd, wr, x, V['elbow_' + k][i], (None, (1, .14, .32)), -34, fans=(fan[s][i, 0], fan[s][i, 1], AIR)); Pt0 = Pt; g = float(np.clip(V['on_' + k][i, 0], 0, 1))
            if g < .999:                                                                    # this wing is off the ground: as the air has it (flight.py), from the ground's way into it and back
                w_ = {a: v[i] for a, v in f.W[s].items() if a != 'fill'}; M3 = Mir[s]; bone = lambda nm, e, b_, tl: M3 @ turned(r.dir(nm), A((np.cos(rad(e)) * np.cos(rad(b_)), np.sin(rad(e)), -np.cos(rad(e)) * np.sin(rad(b_)))), A((-np.sin(rad(e)), np.cos(rad(e)), tl))) @ M3; Da, Df = bone('wing_arm_L', w_['ea'], w_['wa'], w_['ta']), bone('wing_forearm_L', w_['ef'], w_['wf'], w_['tf']); fa = ang(r.dir('wing_forearm_L')); fin = {'wing_hand_' + x: M3 @ to_left(-w_['hand']) @ M3}; u0, v0 = Da @ r.dir('wing_arm_' + x), Df @ r.dir('wing_forearm_' + x); end_ = shd + u0 * q['arm'][0] + v0 * q['arm'][1]; upw = Rt @ UP; hgt = over_(end_, i); low = WRIST + .12 * np.logaddexp(0, (hgt - WRIST) / .12) - hgt
                if hgt < 2.6: u1, v1, _ = reach(shd, end_ + upw * low / Z, *q['arm'], unit(u0) - unit(end_ - shd) * float(unit(u0) @ unit(end_ - shd)) + .3 * sm((2.6 - hgt) / 2.) * upw); Da, Df = turn_to(u0, u1) @ Da, turn_to(v0, v1) @ Df      # the wrist strikes the ground and stays on it; the elbow turns upwards on the way there, not in the moment it strikes
                for a in range(4):
                    was = w_['hand']
                    for b_ in range(4): nm = f'wing_finger{a+1}_{b_+1}_L'; rd = r.dir(nm); gg = fa + w_['want'][a, b_] - ang(rd); fin[nm[:-1] + x] = M3 @ to_left(-(gg - was)) @ turn(unit(np.cross(rd, UP)), w_['bend'][a, b_] * (1 - .6 * g)) @ M3; was = gg
                gfi = 0. if 'fold_' + k in link and T[i] > link['lies'][k] - .5 else g; Pa, Pf, Pt = blend(Da, Pa, g), blend(Df, Pf, g), {a: blend(fin[a], Pt[a], gfi) for a in fin}
                if 'firm' in link and g > .001:                                              # on the way between the two the wrist stays over the ground as well
                    u0, v0 = Pa @ r.dir('wing_arm_' + x), Pf @ r.dir('wing_forearm_' + x); end_ = shd + u0 * q['arm'][0] + v0 * q['arm'][1]; hgt = over_(end_, i); low = WRIST + hu * g + .12 * np.logaddexp(0, (hgt - WRIST - hu * g) / .12) - hgt; soon = sm(g / .12) * (sm((1 - g) / .3) if 'fold_' + k in link else 1); u1, v1, _ = reach(shd, end_ + upw * low * soon / Z, *q['arm'], unit(u0) - unit(end_ - shd) * float(unit(u0) @ unit(end_ - shd)) + .3 * soon * sm((2.6 - hgt) / 2.) * upw); Pa, Pf = turn_to(u0, u1) @ Pa, turn_to(v0, v1) @ Pf
            if 'fold_' + k in link:                                                          # the fingers of this wing go home on their own: where they lie on the ground they stay, while wrist and arm already go, and are dragged after them, their ends last
                hn = 'wing_hand_' + x; whole = lambda Pt: (lambda H: {hn: H, **{f'wing_finger{a}_{b_}_{x}': c_ for a in range(1, 5) for b_, c_ in zip(range(1, 5), one_behind(H, [Pt[f'wing_finger{a}_{j_}_{x}'] for j_ in range(1, 5)]))}})(Pf @ Pt[hn])
                if T[i] <= link['lies'][k]: LAIN[s] = {a: R[i] @ v_ for a, v_ in whole(Pt).items()}
                else:
                    home = whole(Pt0); fo = lambda b_: float(V['fold_' + k][max(i - int(link.get('drags', .02) * HZ * b_), 0), 0]); E_ = {a: Rt @ swept(LAIN[s][a], R[i] @ v_, r.dir(a), s, fo(0 if a == hn else int(a[-3]))) for a, v_ in home.items()}; Pt = {hn: Pf.T @ E_[hn], **{a: E_[hn if a[-3] == '1' else f'{a[:-3]}{int(a[-3]) - 1}_{x}'].T @ v_ for a, v_ in E_.items() if a != hn}}
            aims['wing_arm_' + x], aims['wing_forearm_' + x] = Pa, Pf; t.update(Pt)
        if ask: return
        M = r.pose(t, aims, moves=mv)
        for s, x, k in ((1, 'L', 'l'), (-1, 'R', 'r')):
            gf, tall, _ = of_leg(k, i); h_ = float(sm(V['hand_' + k][i, 2] / .7)); claw(r, M, x, Rt @ A(((.30 + .36 * h_) * s, -.12 + .34 * h_, .94 - .16 * h_)), float(V['on_' + k][i, 0])); air = np.tanh(V['foot_' + k][i, 2] / .35)
            kw = min(max(float(V['kick_' + k][i, 0]), 0.), 1.)
            for a in (1, 2, 3, 4):                                                          # the toes lie on the ground; a foot in the air lets them hang; one that kicks has them bent a little back from the line of the foot
                m = r.i(f'toe{a}_1_{x}'); D = M[m, :3, :3].copy(); at_ = D @ r.head[m] + M[m, :3, 3]; mv4 = np.eye(4); mv4[:3, :3] = blend(D @ nose_up((-48 if a < 4 else 20) * kw), Rt @ to_left(s * 9) @ nose_up(tilt(i, *V['foot_' + k][i])) @ nose_up(-min(34 * air, deg(np.arcsin(min(.9, max(V['foot_' + k][i, 2], 0) / V['toes'][i, 0]))))) @ t.get(f'toe{a}_1_{x}', np.eye(3)), gf * (1 - kw)) @ D.T; mv4[:3, 3] = at_ - mv4[:3, :3] @ at_
                if tall < 1:
                    for j in (1, 2, 3): m = r.i(f'toe{a}_{j}_{x}'); M[m] = mv4 @ M[m]
                if tall:                                                                     # each bone of a toe lies as steep as it is told; closed, the outer ones lie beside the middle one
                    gp = float(V['grip_' + k][i, 0]); tp = TP[k]; hg = float(V['hung_' + k][i, 0]); base_ = (blend(Rt, np.eye(3), hg) if hg else Rt) @ to_left(s * (9 * (1 - gp) + float(V['point_' + k][i, 0]))); shut = to_left(-s * SPREAD[a] * gp); at_ = None; w_ = bones(a, tp, HE[k])
                    for j in (1, 2, 3):
                        m = r.i(f'toe{a}_{j}_{x}'); D = M[m, :3, :3].copy(); at_ = D @ r.head[m] + M[m, :3, 3] if at_ is None else at_; new_ = blend(D, base_ @ nose_up(-w_[j - 1] if a < 4 else w_[j - 1]) @ shut, tall); M[m, :3, :3] = new_; M[m, :3, 3] = at_ - new_ @ r.head[m]
                        if j < 3: at_ = new_ @ r.head[r.i(f'toe{a}_{j + 1}_{x}')] + M[m, :3, 3]
        return M

    stop = (of(name)[1] if end is None else end) + (0 if end is None else clips.AFTER); extra = 14; k = int(round(stop * FPS)) + 1; I = np.round((ps + np.arange(-extra, k + extra) / FPS) * HZ).astype(int); I = np.clip(I, 0, n - 1)
    if V['stretches'].any():                                                                   # first only what the legs cannot do; that is spread over time, so that nothing gives way from one picture to the next
        ASKED = dict(l=[], r=[]); MEND.update(ASKED); [pose(i, ask=True) for i in I]; w = np.exp(-.5 * (np.arange(-9, 10) / 2.6) ** 2); w /= w.sum(); rows = {k: np.stack([np.convolve(np.pad(v, 9, 'edge'), w, 'valid') for v in A(x_).T], 1) for k, x_ in ASKED.items()}; MEND.update({k: dict(zip(I.tolist(), x_)) for k, x_ in rows.items()})
    out = np.stack([pose(i) for i in I]); U = np.einsum('tba,b->ta', R[I], UP); height = lambda P: ((P * Z - PIVOT) * U).sum(1) / Z + p[I, 1] / Z - ((lambda x: under_fingers(x[:, 0], x[:, 2]))(np.einsum('tab,tb->ta', R[I], P * Z - PIVOT) + p[I]) / Z if land else 0)
    for s, x in ((1, 'l'), (-1, 'r')): off_floor(r, out, height, U, s, 1., **(dict(over=.10 + .15 * sm((T[I] - link['lies'][x] + .16) / .16) * (1 - V['fold_' + x][I, 0] ** 4)) if 'fold_' + x in link else {}))      # fingers that lie there have their skin under them
    for s, x in ((1, 'l'), (-1, 'r')) if 'lands' in link else (): off_floor(r, out, height, U, s, np.exp(-.5 * ((T[I] - link['lies'][x]) / link['lands']) ** 2), over=.10, soft=1.)      # `lands`: fingers that strike the ground so fast that the first round comes a picture too late get a second one, only so many seconds round the moment they lie
    for s, K_ in link.get('clears', {}).items(): off_floor(r, out, height, U, s, np.interp(T[I], *zip(*K_)), over=.10, soft=1.)      # a wing that is torn from the ground faster than the first round follows: {1 or -1: (second, 0 to 1) each}
    out = f.skin.follow(out, {s: {u: v[I] for u, v in f.W[s]['fill'].items()} for s in (1, -1)}, {s: f.W[s]['press'][I] for s in (1, -1)}); out = calm(out); out = lies(out, height, U) if 'lies' in link else out; out = out[extra:extra + k]; I = I[extra:extra + k]; Vr = out.copy(); Vr[:, :, :3, 3] = Vr[:, :, :3, 3] * Z - PIVOT; Vr[:, :, :3] = np.einsum('tab,tjbc->tjac', R[I], Vr[:, :, :3]); Vr[:, :, :3, 3] += p[I][:, None]
    if 'carried' in link: Rm = np.stack([nose_up(a) for a in nose[I]]); Pm = np.c_[0 * I, PIVOT[1] + way[I, 0], PIVOT[2] + way[I, 1]]; WORLD[name] = Vr.copy(), Rm, Pm; Vr[:, :, :3, 3] -= Pm[:, None]; Vr[:, :, :3] = np.einsum('tba,tjbc->tjac', Rm, Vr[:, :, :3]); Vr[:, :, :3, 3] += PIVOT
    Vr[:, :, :3, 3] /= Z; Vr[:, 0] = np.eye(4); print(f'{name}: the head misses its place by {miss[I].max():.3f} m at most', flush=True); return Vr, end


def lies(M, height, up, over=.34, soft=.12):
    """The skin between fingers that are dragged over the ground hangs loose, but it lies on the ground and not in it: metres over it, for the skin's joints."""
    M = M.copy()
    for i, k in enumerate(r.names):
        if k.startswith('wing_skin'): P = np.einsum('tab,b->ta', M[:, i, :3, :3], r.head[i]) + M[:, i, :3, 3]; h = height(P); M[:, i, :3, 3] += up * ((soft * np.logaddexp(0, (over - h) / soft)) * sm((1.6 - h) / 1.))[:, None] / Z
    return M


def calm(M, wide=2.2):
    """Where an arm is bent sharply the slack skin behind it can fold over from one picture to the next. Against the bone it hangs on it gives way over a few pictures instead."""
    n = int(3 * wide); g = np.exp(-.5 * (np.arange(-n, n + 1) / wide) ** 2); g /= g.sum(); M = M.copy()
    for i, k in enumerate(r.names):
        if k.startswith(('wing_skin4', 'wing_skin5')): L = np.linalg.inv(M[:, r.parent[i]]) @ M[:, i]; L = np.stack([np.convolve(np.pad(v, n, 'edge'), g, 'valid') for v in L.reshape(len(L), 16).T], 1).reshape(-1, 4, 4); M[:, i] = M[:, r.parent[i]] @ L
    return M


LOW = os.environ.get('LOW', 'out/dragon/kit/final/low')


def under(M, step=4):
    """How deep something of her goes into the ground, metres, by what it hangs on: (deepest, second, which bone) for body, neck and head, tail, wings, feet."""
    z = np.load(f'{LOW}/lod1.npz'); parts = {}
    for k in sorted({k.split('.')[0] for k in z.files if '.' in k}):
        P, J, W = z[k + '.P'], z[k + '.J'].astype(int), z[k + '.W'].astype(float); W = W / np.maximum(W.sum(1, keepdims=True), 1e-9); y = 0
        B = M[::step].copy(); B[..., :3, 3] *= Z; y = np.einsum('vk,tvk->tv', W, np.einsum('tvkb,vb->tvk', B[:, J, 1, :3], P) + B[:, J, 1, 3]); own = J[np.arange(len(J)), W.argmax(1)]
        for i in np.unique(own): v = y[:, own == i].min(1); m = int(v.argmin()); n_ = r.names[i]; g = 'wing' if n_.startswith('wing') else 'foot' if n_.startswith(('toe', 'hind')) else 'tail' if n_.startswith(('tail', 'spade')) else 'neck, head' if n_.startswith(('neck', 'head', 'jaw', 'throat', 'horn', 'eye', 'tongue')) else 'body'; parts[g] = min(parts.get(g, (9., 0, '')), (float(v[m]), m * step / FPS, n_))
    return '; '.join(f'{g} {a:.2f} m at {b:.2f} s ({k_})' for g, (a, b, k_) in sorted(parts.items()))


def make(W, want):
    for name in want or [n for n in (*STATES, *LINKS) if not n.startswith('ride_')]:      # those need ride.py's loops beside them
        t0 = time.time(); M, end = perform(name); low = under(M if name not in WORLD else WORLD[name][0] / (1, 1, 1, Z)); Q, X = clips.local(M); turnd = lambda a, b: (lambda d: f'{d.max():.2f} degrees ({r.names[int(d.argmax())]})')(np.degrees(2 * np.arccos(np.clip(np.abs((a * b).sum(1)), 0, 1))))
        if end is None: seam = turnd(Q[0], Q[-1]); Q[-1], X[-1] = Q[0] * np.sign((Q[0] * Q[-1]).sum(1, keepdims=True)), X[0]; Q = clips.still(Q); np.savez(f'{W}/{name}.npz', Q=Q.astype('f4'), X=X.astype('f4'), next=np.array(STATES[name][1]), loop=np.array(1)); tell = f'seam {seam}'
        else:
            a, b = LINKS[name][:2]; z = np.load(f'{W}/{b}.npz'); L = len(z['Q']) - 1; k = int(round(end * FPS)); i = np.arange(len(Q)); j = (i - k) % L; Qb, Xb = z['Q'][j].astype(float), z['X'][j].astype(float); home = LINKS[name][3].get('home'); u = home or LINKS[name][3].get('led', min(.8, end * .3)); w = sm((i / FPS - end + u) / u)[:, None, None];
            if home: way = WORLD[name][2]; Xb[:, A(r.parent) == 0] += (way[k] - way[np.minimum(i, k)])[:, None]      # `home`: led in so many seconds, and to where she will stand, not to where the mod has her by then: hands and feet that stand stay where they are
            off = turnd(clips.still(Q)[k], Qb[k]); za = np.load(f'{W}/{a}.npz'); on = turnd(clips.still(Q)[0], za['Q'][0]); Q = clips.still(clips.slerp(Q, Qb, w)); X = X * (1 - w) + Xb * w; 
            for m, s0, s1, *_ in CUT.get(name, ((name, 0., end),)): i0, i1 = round(s0 * FPS), round((s1 + clips.AFTER) * FPS) + 1; np.savez(f'{W}/{m}.npz', Q=Q[i0:i1].astype('f4'), X=X[i0:i1].astype('f4'), next=np.array(s1 - s0), loop=np.array(0))
            tell = f'begins {on} off {a}; led home {off}'
        v = np.degrees(2 * np.arccos(np.clip(np.abs((Q[1:] * Q[:-1]).sum(2)), 0, 1))); s = np.abs(np.diff(v, axis=0)); m = np.unravel_index(s.argmax(), s.shape); print(f'{name}: {len(Q) - 1} pictures, {tell}; hardest jerk {s[m]:.1f} degrees at {r.names[m[1]]}, {m[0] / FPS:.2f} s; lowest: {low}; {time.time() - t0:.0f} s', flush=True)


VIEWS = dict(strides=((17., 2.0, 17.), (0, 2.1, 1.5), 44.), trails=((-9., 6.5, -15.), (0, 1.8, 2.), 52.), arrives=((36., 3.5, 14.), (0, 4.5, -2.), 66.), aside=((33., 3.2, 6.), (0, 4., 0), 58.), ahead=((8., 2., 30.), (0, 3.8, 0), 56.), far=((27., 4.5, 17.), (0, 3.4, 1.5), 60.), quarter=((15., 5.5, 19.), (0, 2.4, 2.2), 50.), side=((25., 3.6, 2.), (0, 2.3, 1.5), 50.), front=((1.5, 3.2, 27.), (0, 2.3, 2.), 44.), hunter=((5., 1.8, 24.), (0, 2.6, 3.), 54.), back=((-13., 7., -17.), (0, 2., 1.5), 50.), behind=((-7., 9., -29.), (0, 1.2, -4.5), 54.), top=((.1, 34., 1.5), (0, 0, 1.6), 50.),
             near=((9., 1.75, 12.), (0, 2.9, 1.5), 66.), wide=((17., 1.75, 19.), (0, 3.2, 1.), 56.))      # what a player sees who stands still: 12 m and 25 m from her breast
STAYS = dict(near=1., wide=.45)                                                             # these stand where they are in the world; before a leap, this part of the way further ahead


def carried(n, t):
    """How the mod moves her during a clip: metres up and ahead of where she stands, and the nose, at each second."""
    k = LINKS[n][3].get('carried') if n in LINKS else dict(take_off=rises, rise_up=rises, ride_take_off=ridden_rises, ride_rise_up=ridden_rises).get(n); t = A(t, float) + dict(rise_up=CROUCH, ride_rise_up=RIDE_CROUCH).get(n, 0); T = np.arange(-HZ, int((t[-1] + 1) * HZ)) / HZ
    if k is None: return np.zeros((len(t), 2)), 0 * t
    P, N = k(T); i = np.round((t + 1) * HZ).astype(int); return P[i], N[i]


def roams(n, t):
    """How the mod moves her over the ground while she walks: to her left, ahead, heading in degrees to the left; from where the clip begins."""
    t = A(t, float); return goes(t, *ROAMS[n]) if n in ROAMS else WAYS_ON[n](t) if n in WAYS_ON else np.zeros((len(t), 3))


ROAMS = dict(walk=(WALKS, 0.), walk_left=(WALKS, 14.), walk_right=(WALKS, -14.), turn_left=(0., TURNS), turn_right=(0., -TURNS))      # metres a second, degrees a second to the left
WAYS_ON = {n: v[3]['root'] for n, v in LINKS.items() if 'root' in v[3]}


def stones():
    """Small stones on the ground: the corners, the triangles."""
    g = np.random.default_rng(4); at = A([(x + 1.6 * a, 0, z + 1.6 * b) for x in np.arange(-24, 25, 4.) for z in np.arange(-24, 45, 4.) for a, b in g.uniform(-1, 1, (1, 2))]); big = g.uniform(.07, .19, len(at)); O = A([(1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1), (0, .8, 0.)])
    return (at[:, None] + O * big[:, None, None]).reshape(-1, 3), np.concatenate([[(5 * i + a, 5 * i + 4, 5 * i + (a + 1) % 4) for a in range(4)] for i in range(len(at))])


def figures(P, F, at=((-6.5, 7.), (4.6, 3.6))):
    """Two plain figures as high as a player (1.8 m), so that one sees how large she is: one before her, one beside her left shoulder."""
    y = A((0, .05, .9, 1.4, 1.5, 1.55, 1.75, 1.8)); w = A((.10, .17, .19, .24, .08, .11, .11, .02)); k = 8; g = np.arange(k) * 2 * np.pi / k; f = A([(i * k + a, i * k + (a + 1) % k, (i + 1) * k + (a + 1) % k) for i in range(len(y) - 1) for a in range(k)] + [(i * k + a, (i + 1) * k + (a + 1) % k, (i + 1) * k + a) for i in range(len(y) - 1) for a in range(k)])[:, [0, 2, 1]]
    for x, z in at: X = np.concatenate([np.c_[x + w_ * np.cos(g), np.full(k, h), z + w_ * np.sin(g)] for h, w_ in zip(y, w)]); F = np.concatenate([F, f + len(P)]); P = np.concatenate([P, X])
    return P, F


def shown(W, names):
    """The clips one after the other: (name, {Q, X} for each picture, seconds). With seconds behind a name ('stand:2.2') she is torn out of it there, and every clip fades in over the one before as the graph does it (clips.BLEND); without, they simply follow each other."""
    fades = ':' in names; was = None; index = lambda n, z, i: i % int(round(float(z['next']) * FPS)) if n in STATES else np.minimum(i, len(z['Q']) - 1)
    for n in names.split(','):
        n, _, s = n.partition(':'); z = dict(np.load(f'{W}/{n}.npz')); k = int(round(float(s or z['next']) * FPS)); i = index(n, z, np.arange(k)); q, x = z['Q'][i].astype(float), z['X'][i].astype(float)
        if fades and was: m, y, k_ = was; f = int(clips.BLEND.get(n, clips.FADE) * FPS); c = min(f, k); w = np.clip(np.arange(c) / max(f, 1), 0, 1); w = (w * w * (3 - 2 * w))[:, None, None]; j = index(m, y, k_ + np.arange(c)); q[:c] = clips.slerp(y['Q'][j].astype(float), q[:c], w); x[:c] = y['X'][j] * (1 - w) + x[:c] * w
        was = n, z, k; yield n, dict(Q=q, X=x), k / FPS


def see(W, names, view, out, step=1):
    from crash import rests, look
    Ds, ps, E, L_, fire = [], [], [], [], []; e, l, a = VIEWS[view]; so = np.zeros(3)             # so: where the clips before have brought her; fire: a plain cone where the jet goes
    round_ = np.r_[np.linspace(0, 2 * np.pi, 10, endpoint=False)]; F_ = r.i('mouth_fire')
    for n, z, lasts in shown(W, names):
        k = int(round(lasts * FPS)); t = np.arange(k) / FPS; way, nose = carried(n, t); on = roams(n, np.r_[t, lasts]); c0, s0 = np.cos(rad(so[2])), np.sin(rad(so[2])); on = np.c_[so[0] + on[:, 0] * c0 + on[:, 1] * s0, so[1] + on[:, 1] * c0 - on[:, 0] * s0, so[2] + on[:, 2]]; so = on[-1] + (0, LEAP * (n == 'leap_off'), 0)
        for i in range(0, k, int(step)):
            D, p = rests(z, i); at_ = A((0, *way[i])); Rm = nose_up(nose[i]); D, p = Rm @ D, (p - PIVOT) @ Rm.T + PIVOT + at_; Rh = to_left(on[i, 2]); D, p = Rh @ D, p @ Rh.T + (on[i, 0], 0, on[i, 1]); at_ = at_ + (on[i, 0], 0, on[i, 1])
            Ds.append(D); ps.append(p); E.append(e); L_.append(A(l) + at_ * (1., .9, .9)); b0, b1 = clips.FLAME.get(n, (9e9, 9e9)); on_ = b0 <= t[i] <= (b1 or 9e9); d = unit(D[F_] @ (r.tip[F_] - r.head[F_])); u1 = unit(np.cross(d, UP)); u2 = np.cross(u1, d); long = min(15., (p[F_, 1] + 1.) / max(-d[1], 1e-3)) if on_ else 0.
            fire.append(np.concatenate([p[F_] + d * x * long + (np.outer(np.cos(round_), u1) + np.outer(np.sin(round_), u2)) * (.10 + .075 * x * long) * on_ - (0, 0 if on_ else 50, 0) for x in (0, 1.)]))
    go = A(L_) - A(l); names = ','.join(n.partition(':')[0] for n in names.split(',')); goes_ = LEAP * ('leap_off' in names) + LUNGE * ('lunge' in names.split(',')); eye = A(E, float) + (go * (1. if any(n in WAYS_ON or n in STATES for n in names.split(',')) else .6 if view == 'far' else .35) if view not in STAYS else A((0, 0, STAYS[view] * goes_)))
    look(A(Ds), A(ps), out, np.c_[eye, A(L_), np.full(len(Ds), a)]); out = out if out.endswith('.npz') else out + '.npz'
    P, F = stones(); P, F = figures(P, F); m = len(P); P = np.concatenate([np.tile(P, (len(Ds), 1, 1)), A(fire)], 1); F = np.concatenate([F, [(m + a, m + 10 + a, m + 10 + (a + 1) % 10) for a in range(10)], [(m + a, m + 10 + (a + 1) % 10, m + (a + 1) % 10) for a in range(10)]])
    np.savez(out, **np.load(out), **{'mine.P': P.astype('f4'), 'mine.F': F})                      # stones on the ground, so that one sees her pass it


if __name__ == '__main__': see(sys.argv[1], *sys.argv[3:]) if sys.argv[2:3] == ['see'] else make(sys.argv[1], sys.argv[2:])
