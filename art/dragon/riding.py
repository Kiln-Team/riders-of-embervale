# SPDX-License-Identifier: MIT
"""The rider on the dragon: every pose is made in the frame of the joint that carries the skin under them (neck_005), so whatever she does carries the rider along, upside down too.

  python3 riding.py <folder> [names]          the clips as <folder>/<name>.npz (W: picture, joint, 4 x 4, against the player's own origin) and what the body touches
  python3 riding.py <folder> bins [names]     the same as clip_rider_<name>.bin for the horse mod's art/poses (needs KILN_CANDIDATE_ROOT and KILN_GAME_DIR, which is only read)

Game space as in art/anim/rider.py: x right, y up, z ahead; + pitch leans forward, + yaw turns right, + roll leans left. Zero is the seat point on the skin of her neck; clips.py SEAT says where it is on that joint and that the rider looks 4 degrees further up than it.
The player's own origin lies ORIGIN below it. The player's rest skeleton comes from the scratch folder (made from the installed game, never kept here)."""
import json, os, sys
from pathlib import Path
import numpy as np
HERE = Path(__file__).resolve().parent; sys.path.insert(0, str(HERE.parent / 'anim'))                                             # its rig.py, not the dragon's
import climbway, rider
from rider import Rx, Pose, Body, LEG, ARM, turn, unit, frame, mat, quat, rmix, wander

FPS = 60; V = np.array; TAU = 2 * np.pi; REST = 'out/pegasus/work/rider/rest.npz'
from seat import HER, BACK, RISE, ORIGIN, LIMBS, hers_at                                     # she is smaller than she was modelled, the rider isn't
UP = unit(V((0, .27, -.12))); HORN = {s: hers_at(p) + UP * .025 for s, p in {-1: (-.01, -.025, .503), 1: (-.01, .005, .708)}.items()}  # the two spines that stand up (clips.py HORN), and how high up each a fist sits: left hand on the near one, right hand on the far one
TWIST = -94.5                                                                               # how far the right hand is turned about its forearm where the skeleton stands at rest (the left one the other way): there the forearm isn't twisted
SEATED = .124                                                                              # how high the pelvis joint is over her skin when they sit deepest
FIST = .088, .034                                                                           # from the wrist to the middle of what a fist holds: along the hand, and to the palm's side

BASE = dict(pelvis=(0, .315, -.050), pp=67., py=-2., pr=0., cp=91., cy=-8., cr=0., hp=14., hy=0., hr=0., slump=9., arch=0., shrug=5., reach=16.,
            # they kneel on her like a jockey: thighs ahead and out, knees on the scales, shins back along her neck, the soles up behind them. heel: how far the foot is turned over, -160 = it lies on its back
            toe_l=(-.29, .091, -.42), toe_r=(.29, .091, -.42), knee_l=(-.27, -.35, 1.), knee_r=(.27, -.35, 1.), kneel_l=1., kneel_r=1., heel_l=-160., heel_r=-160., foot_yaw=-4., foot_roll=0., free_l=0., free_r=0.,      # kneel: 1 = the knee is on her skin wherever the hips are; free: 1 = the foot goes with the pelvis, not with her neck
            hang_l=(-.29, -.224, -.37), hang_r=(.29, -.224, -.37),                                   # where such a foot is, from the pelvis
            on_l=1., on_r=1., hand_l=(-.12, -.34, .24), hand_r=(.12, -.34, .24), along_l=(.2, -.3, .93), along_r=(-.2, -.3, .93), back_l=(-.85, .5, 0), back_r=(.85, .5, 0),       # a hand off the horn goes with the chest: its wrist from the shoulder, where its fingers point, where its back looks
            put_l=0., put_r=0., spot_l=(-.17, -.06, .30), spot_r=(.17, -.06, .30), lay_l=(.12, -.10, 1.), lay_r=(-.12, -.10, 1.), top_l=(-.1, 1., .1), top_r=(.1, 1., .1),      # a hand laid somewhere on her (or on the own knee): its wrist, where its fingers point, where its back looks
            elbow_l=(-.60, -.80, .05), elbow_r=(.60, -.80, .05), fist_l=1., fist_r=1.,
            horn_l=HORN[-1], horn_r=HORN[1],                                                 # where a fist closes that is `on`
            lies=0.)                                                                         # 1 = she lies on the ground: her neck goes up steeply behind the seat, and the knees look for that skin


SKIN = V((-1., -.8, -.6, -.4, -.2, 0., .2, .4)), V((0., .15, .3, .45, .6, .75)), V(((.15, .16, .14, .13, .03, -.17), (.11, .12, .11, .08, -.02, -.20), (.08, .08, .07, .04, -.07, -.23), (.04, .04, .03, 0., -.13, -.28), (.01, .01, -.02, -.06, -.19, -.33), (-.03, -.03, -.07, -.11, -.25, -.39), (-.08, -.10, -.12, -.19, -.34, -.48), (-.15, -.15, -.20, -.28, -.43, -.59))), .088        # how high her neck is under the rider: along it, across it; and the knee's middle over it


def skin(x, z):
    """Her neck's upper side in the seat's frame, both halves alike."""
    return (model(x / HER, z / HER - BACK) - RISE) * HER


LYING = np.arange(-7, 6) / 10, np.arange(7) / 10, V(((.40, .40, .45, .48, .48, .44, .10), (.33, .36, .43, .44, .43, .42, .15), (.32, .33, .41, .43, .43, .35, .10), (.29, .30, .40, .40, .39, .34, .0), (.24, .28, .32, .33, .30, .24, .05), (.24, .24, .23, .27, .18, .13, .0), (.16, .16, .19, .17, .06, .02, -.08), (.06, .08, .10, .05, -.01, -.11, -.18), (-.03, -.02, -.01, -.02, -.09, -.20, -.29), (-.08, -.07, -.08, -.12, -.21, -.28, -.38), (-.09, -.10, -.12, -.15, -.26, -.33, -.44), (-.13, -.14, -.15, -.21, -.29, -.37, -.48), (-.18, -.18, -.20, -.23, -.30, -.43, -.49)))      # the same while she lies (`dazed`, `lie`), at the game's size: along it, across it


def table(x, z, a, b, y):
    i = np.clip(np.interp(z, a, np.arange(len(a))), 0, len(a) - 1.001); j = np.clip(np.interp(abs(x), b, np.arange(len(b))), 0, len(b) - 1.001); k, l = int(i), int(j); i, j = i - k, j - l; return (y[k, l] * (1 - i) + y[k + 1, l] * i) * (1 - j) + (y[k, l + 1] * (1 - i) + y[k + 1, l + 1] * i) * j


def lain(x, z, over=.060):
    """A place so far over her skin while she lies."""
    return x, table(x, z, *LYING) + over, z


def fit(x, y, z):
    """Something that lay on her when she was a third bigger, at the same place beside the rider and as far over her skin as there."""
    return x, y + skin(x, z) - model(x, z), z


def model(x, z):
    """The same on the model, from the first seat."""
    a, b, y, _ = SKIN; i = np.clip(np.interp(z, a, np.arange(len(a))), 0, len(a) - 1.001); j = np.clip(np.interp(abs(x), b, np.arange(len(b))), 0, len(b) - 1.001); k, l = int(i), int(j); i, j = i - k, j - l
    return (y[k, l] * (1 - i) + y[k + 1, l] * i) * (1 - j) + (y[k, l + 1] * (1 - i) + y[k + 1, l + 1] * i) * j


for _w in (BASE,):
    for _k in ('toe_l', 'toe_r'): _w[_k] = fit(*_w[_k])


def kneels(b, s, H, A, pole, lies=0.):
    """The knee goes round between hip and ankle until it is on her skin: the pole that brings it there, the nearest one to the wanted."""
    l1, l2 = (np.linalg.norm(b.t[j]) for j in LEG[s][1:3]); d = A - H; L = min(np.linalg.norm(d), .985 * (l1 + l2)); u = unit(d); c = (l1 * l1 + L * L - l2 * l2) / (2 * L); r = np.sqrt(max(1e-6, l1 * l1 - c * c)); n = unit(pole - u * (pole @ u)); m = np.cross(u, n)
    a = np.linspace(-1.9, 1.9, 153); k = H + u * c + (np.outer(np.cos(a), n) + np.outer(np.sin(a), m)) * r; g = V([q[1] - (skin(q[0], q[2]) * (1 - lies) + (table(q[0], q[2], *LYING) * lies if lies > 0 else 0)) - SKIN[3] for q in k])
    cost = (g / .010) ** 2 + (a / 1.2) ** 2 + (np.maximum(0, .23 - s * k[:, 0]) / .010) ** 2; i = int(np.clip(cost.argmin(), 1, len(a) - 2)); p, o, q = cost[i - 1:i + 2]; a = a[i] + (a[1] - a[0]) * .5 * (p - q) / max(p - 2 * o + q, 1e-9)      # on the skin, near the wanted way, and never under the belly
    return n * np.cos(a) + m * np.sin(a)


def K(t, *k):
    """A curve through (second, value), at rest at every key; a third number says how early (< .5) or late the way there lies."""
    v = np.full(len(t), float(k[0][1])); s = lambda x: x * x * x * (10 + x * (-15 + 6 * x))
    for a, b in zip(k, k[1:]): f = np.clip((t - a[0]) / max(1e-9, b[0] - a[0]), 0, 1) ** (np.log(.5) / np.log(b[2]) if len(b) > 2 else 1.); m = t >= a[0]; v[m] = (a[1] + (b[1] - a[1]) * s(f))[m]
    return v


def base(n):
    return {k: np.tile(np.atleast_1d(np.asarray(v, float)), (n, 1)) for k, v in BASE.items()}


def add(S, w, **by):
    """Lays something over: every value moves by so much times the curve w. A value with a colon in front ("to_...") goes to a place instead."""
    for k, v in by.items():
        if k.startswith('to_'): k = k[3:]; S[k] = S[k] + (np.asarray(v, float) - S[k]) * w[:, None]
        else: S[k] = S[k] + np.outer(w, np.atleast_1d(np.asarray(v, float)))
    return S


def alive(S, T, breaths=1, deep=1., look=1., wind=1., seed=3):
    """Breath, small looks, and the wind that pulls at the shoulders and never quite lets go. Goes round in T seconds."""
    t = np.arange(len(S['pp'])) / FPS; b = np.sin(TAU * breaths * t / T); w = wander(T, seed); g = wander(T, seed + 7, (2, 3, 5))
    return add(add(add(S, b * deep, cp=-1.2, hp=.8, shrug=1.4, arch=1.4, pelvis=(0, .002, 0)), g(t) * wind, cp=-1.1, pp=-.5, cr=.7, reach=-1., slump=1.2), w(t) * look, hy=6., cy=1.2, hp=1.5, hr=1.)


def wrist(p, s, hand):
    """The forearm takes half of what the hand is turned about it, counted from thumbs ahead, so that a palm can turn up without the arm jumping the other way round."""
    _, _, _, el, ft, ha, _ = ARM[s]; q = quat(p.W[el].T @ hand); a = np.degrees(2 * np.arctan2(q[0], q[3])); c = s * TWIST; a = c + (a - c + 180) % 360 - 180; a = c + np.clip(a - c, -100, 100); p.L[ft] = Rx((a - c) / 2); p.set(ft); p.set(ha, hand); return a - c


def arc(a, b, w):
    """From one place to another round the shoulder, not through it."""
    if w <= 0 or w >= 1: return b if w >= 1 else a
    A_, B_ = np.linalg.norm(a), np.linalg.norm(b); c = np.arccos(np.clip(a @ b / A_ / B_, -.999, .999)); return (a / A_ * np.sin((1 - w) * c) + b / B_ * np.sin(w * c)) / np.sin(c) * (A_ + (B_ - A_) * w)


def solve(b, S, loop, rep=None):
    """-> W [picture, joint, 4, 4] against the player's origin."""
    n = len(S['pp']); out = np.zeros((n, b.n, 4, 4)); out[:, :, 3, 3] = 1; worst = dict(leg=0., arm_l=0., arm_r=0., hand=0., twist=0., pulled=0., leant=0.)
    for i in range(n):
        g = {k: v[0 if loop and i == n - 1 else i] for k, v in S.items()}; f = {k: float(v[0]) for k, v in g.items() if len(v) == 1}
        Dp, Dh = turn(f['pp'], f['py'], f['pr']), turn(f['hp'], f['hy'], f['hr']); D0 = turn(BASE['pp'], 0, 0); D1 = turn(BASE['cp'], 0, 0); at = g['pelvis']
        lean = 0.
        for _ in range(7):                                                                  # arms are only so long: what holds on pulls the body along, over her neck and not into it, and what is left of the way the chest leans after the hands
            Dc = turn(f['cp'] + lean, f['cy'], f['cr']); p = Pose(b, ORIGIN); p.trunk(at, Dp, Dc, Dh, f['slump'], f['arch']); pull = np.zeros(3)
            for s, x in ((-1, 'l'), (1, 'r')):
                p.shoulder(s, Dc, droop=2., reach=f['reach'], up=f['shrug'])
                d = p.P[ARM[s][1]] - g['horn_' + x]; back = unit(d - UP * (d @ UP)) * FIST[0] if 'round' in f else V((s * .06, -.01, -.07))      # round: the wrist goes round the spine with the arm, where the shoulder passes over it
                for w, q in ((f['on_' + x], g['horn_' + x] + back), (f['put_' + x] * (1 - f['on_' + x]), g['spot_' + x])):
                    d = q - p.P[ARM[s][1]]; L = np.linalg.norm(d); e = L - .93 * b.reach(s); pull += d / L * (e + np.hypot(e, .03)) / 2 * w ** 4        # a hand that is only on its way there doesn't pull yet
            low = SEATED - max(0., abs(at[0]) - .34) * .6; low += (table(at[0], at[2], *LYING) + .15 - low) * f['lies']; top = max(0., at[1] - low); down = max(0., -pull[1]); less = min(down, top) if g['pelvis'][1] > low else 0.; at = at + V((pull[0], pull[1] + down - less, pull[2])) * .6; lean += np.degrees((down - less) / .30) * .6
        worst['pulled'] = max(worst['pulled'], np.linalg.norm(at - g['pelvis'])); worst['leant'] = max(worst['leant'], lean); Dc = turn(f['cp'] + lean, f['cy'], f['cr'])
        p = Pose(b, ORIGIN); p.trunk(at, Dp, Dc, Dh, f['slump'], f['arch'])
        for s, x in ((-1, 'l'), (1, 'r')):
            a = f['free_' + x]; T = Dp @ D0.T; Df = g['sole_' + x].reshape(3, 3) if 'sole_' + x in g else rmix(np.eye(3), T, a) if a > 0 else np.eye(3); toe = g['toe_' + x] * (1 - a) + (at + T @ g['hang_' + x]) * a; pole = g['knee_' + x]
            kn = f['kneel_' + x]; h = f['heel_' + x]; pole = unit(Df @ pole); go = dict(yaw=f['foot_yaw'], heel=h, roll=-s * f['foot_roll'], D=Df)
            if 'by_' + x in g: H = p.P[1] + p.W[1] @ b.t[LEG[s][0]]; u = f['by_' + x]; pole = unit(pole * (1 - u) + unit(g['over_' + x] - H) * u)      # the knee goes by way of a place, not of a direction
            if kn > 0: H = p.P[1] + p.W[1] @ b.t[LEG[s][0]]; A_ = toe - Df @ turn(-h, s * f['foot_yaw'], go['roll']) @ b.W[LEG[s][2]] @ b.t[LEG[s][3]]; pole = unit(pole * (1 - kn) + kneels(b, s, H, A_, pole, f['lies']) * kn)
            r, _, h = p.leg(s, toe, pole, hinge=f.get('hinge_' + x, 0.), out=Df @ (V((s * .5, .5, .7)) * (1 - kn) + V((s * .35, -.9, .35)) * kn), **go); worst['leg'] = max(worst['leg'], r)
            if h < -40: p.set(LEG[s][3], Df @ turn(-h - 8, s * f['foot_yaw'], go['roll']) @ b.W[LEG[s][3]])      # a foot that lies on its back: the toes lie with it
        for s, x in ((-1, 'l'), (1, 'r')):
            w = f['on_' + x]; p.shoulder(s, Dc, droop=2., reach=f['reach'], up=f['shrug']); sh = p.P[ARM[s][1]]; pole = Dc @ D1.T @ g['elbow_' + x]; v = f.get('wing_' + x, 0.); pole = unit(unit(pole) * (1 - v) + g['bow_' + x] * v) if v > 0 else pole; el = None; B = Dc @ D1.T; free = B @ frame(g['along_' + x], unit(g['back_' + x])); T = sh + B @ g['hand_' + x]; u = f['put_' + x]
            if u > 0: free = rmix(free, frame(g['lay_' + x], unit(g['top_' + x])), u); T = sh + arc(T - sh, g['spot_' + x] - sh, u)
            # the fist closes round the spine, thumb up; how it is turned about it follows the forearm, so that the wrist hardly bends
            horn = g['horn_' + x]; ex = unit(horn - sh)
            for _ in range(3 if w > 0 else 0):
                ex = unit(ex - UP * (ex @ UP)); ez = np.cross(ex, -s * UP) ; W = horn - FIST[0] * ex + FIST[1] * ez; H = rmix(free, np.column_stack([ex, np.cross(ez, ex), ez]), w); t_ = sh + arc(T - sh, W - sh, w)
                far, full = np.linalg.norm(t_ - sh), b.reach(s)
                q = p.arm(s, t_, pole, H[:, 0], H[:, 2]); ex = unit(p.P[ARM[s][5]] - p.P[ARM[s][3]]) * .8 + ex * .2
            if w <= 0: H = free; q = p.arm(s, T, pole, H[:, 0], H[:, 2])
            tw = wrist(p, s, frame(H[:, 0], H[:, 2]))
            worst['arm_' + x] = max(worst['arm_' + x], q[0]); worst['hand'] = max(worst['hand'], q[1] if w > .99 else 0); worst['twist'] = max(worst['twist'], abs(tw)); p.fingers(s, f['fist_' + x], 1.)
        R_, P_ = b.fk(p.L, p.t); out[i, :, :3, :3] = V(R_); out[i, :, :3, 3] = V(P_)                 # against the player's origin
    if rep is not None: rep.update({k: round(float(v), 3) for k, v in worst.items()})
    return out


def body():
    z = np.load(REST); W, P, par = z['W'], z['P'], [int(x) for x in z['par']]; L = [W[i] if p < 0 else W[p].T @ W[i] for i, p in enumerate(par)]; t = [P[i] if p < 0 else W[p].T @ (P[i] - P[p]) for i, p in enumerate(par)]; return Body([quat(m) for m in L], V(t), par)


def sit(T=3.9):
    """Low into the wind, on their knees like a jockey, both hands on the spines."""
    n = round(T * FPS) + 1; return alive(seated(base(n), np.ones(n)), T), True


LOW = dict(to_knee_l=(-.16, -.35, 1.), to_knee_r=(.16, -.35, 1.), toe_l=(-.01, .008, -.05), toe_r=(.01, .008, -.05), to_pelvis=(0, .225, -.215), to_pp=79., to_cp=94., to_cy=-4., to_hp=34., to_slump=4., to_reach=22., to_shrug=9., to_elbow_l=(-.90, -.20, -.10), to_elbow_r=(.90, -.20, -.10),)


def low(T=3.9):
    """Pressed flat to her neck, head down between the arms, elbows out: the dive."""
    S = base(round(T * FPS) + 1); return alive(add(S, np.ones(len(S['pp'])), **LOW), T, deep=1., look=.55, wind=2.4, seed=5), True


# the seat of the film's ride (24 December): lower and further back than BASE, the hips almost on her neck, breast over the arms, knees and shins close, the head up. It is what `roll` holds .73 s after her sign.
SEAT = dict(pelvis=(0, .2475, -.174), pp=76., py=-2., cp=93.25, cy=-5., hp=17., slump=5.25, reach=20.5, shrug=8., toe_l=(-.2675, .097, -.4375), toe_r=(.2675, .097, -.4375), knee_l=(-.1275, -.35, 1.), knee_r=(.1275, -.35, 1.), elbow_l=(-.825, -.35, -.0625), elbow_r=(.825, -.35, -.0625))

SEAT.update({k: fit(*SEAT[k]) for k in ('toe_l', 'toe_r')})


def seated(S, w, seat=None):
    """The seat laid over BASE, in which the movements are written: 1 where they sit, 0 where a movement has them."""
    return add(S, w, **{k: np.asarray(v, float) - np.asarray(BASE[k], float) for k, v in (seat or SEAT).items()})


# the pose on her neck while she lay, until 25 December; what is left of it are the ways of getting on and off that are still written for it
LIES = dict(SEAT, lies=1., pelvis=(0, .470, -.060), pp=88., cp=106., hp=24., toe_l=lain(-.285, -.43), toe_r=lain(.285, -.43), knee_l=(-.30, -.55, 1.), knee_r=(.30, -.55, 1.), elbow_l=(-.80, -.25, -.10), elbow_r=(.80, -.25, -.10))


# On the ground they sit astride, as on a very broad horse: upright in the world whatever her neck does, thighs round it, the boots hanging down beside it (the flying pose carried along there looked contorted).
# Two seats, for the two slopes of her neck: standing and walking (it looks up by 38 degrees on the middle, the fists on the spines), and lying (22 down: a little back and up out of the way of the horn and the mane, which swing past before the rider; from there the spines are out of reach, the hands lie on the thighs).
# foot: how the sole is turned (pitch, yaw, roll, in the seat's frame). Laid on her skin with the real armour, and clear of all that moves by in `lie` and `dazed`: out/dragon/climb-seat/work.
UPRIGHT = 38., dict(pelvis=(0, .093, .153), pp=42.9, cp=53., hp=33., slump=8., reach=8., toe_l=(-.735, -.39, .053), foot_l=(44.2, -13.9, -32.8), knee_l=(-.418, .627, .658), elbow_l=(-.568, .228, -.788), toe_r=(.735, -.39, .053), foot_r=(44.2, 13.9, 32.8), knee_r=(.418, .627, .658), elbow_r=(.568, .228, -.788))
LYING_DOWN = -22., dict(pelvis=(-.021, .122, .075), pp=-12.2, cp=-1.2, hp=-25.2, slump=6., reach=5., toe_l=(-.681, -.143, .685), foot_l=(-15.4, -29.2, 10.9), knee_l=(-.16, .899, .408), elbow_l=(-.70, .705, -.118), toe_r=(.666, -.291, .484), foot_r=(-15.7, 29., -10.3), knee_r=(.08, .724, .685), elbow_r=(.689, .723, -.055))
ON_THIGHS = dict(spot_l=(-.317, .256, .150), lay_l=(-.57, .43, .70), top_l=(-.026, .842, -.539), spot_r=(.304, .217, .151), lay_r=(.702, .196, .685), top_r=(.147, .901, -.409)), dict(spot_l=(-.278, .052, .332), lay_l=(-.657, -.546, .519), top_l=(.265, .478, .838), spot_r=(.292, .076, .317), lay_r=(.679, -.502, .536), top_r=(-.077, .678, .731))      # lying, standing


def slope(name, T=None, soft=.05, late=0., fast=1.):
    """How steeply her neck goes up under them (slopes.py), a value each picture, without its trembling. late: seconds of hers that are over as this begins; fast: how much faster than it was made her clip is played."""
    a = V(json.loads((HERE / 'slopes.json').read_text())[name]); n = round((T or (len(a) - 1) / 20 / fast - late) * FPS) + 1; v = np.interp((np.arange(n) / FPS + late) * fast * 20, np.arange(len(a)), a); r = max(1, round(3 * soft * FPS)); g = np.exp(-.5 * (np.arange(-r, r + 1) / (soft * FPS)) ** 2)
    return np.convolve(np.pad(v, r, 'edge'), g / g.sum(), 'valid')


def astride(up, hold):
    """The seat on the ground for a neck that goes up by so many degrees, a value each picture; hold: 1 = a fist round its spine, 0 = the hand on the thigh (left, right)."""
    (a0, A), (a1, B) = LYING_DOWN, UPRIGHT; n = len(up); w = np.clip((up - a0) / (a1 - a0), 0, 1)[:, None]; S = base(n); hold = [np.broadcast_to(np.asarray(h, float), n)[:, None] for h in hold]
    for k in ('pelvis', 'toe_l', 'toe_r', 'knee_l', 'knee_r', 'slump', 'reach'): S[k] = np.atleast_1d(A[k]) * (1 - w) + np.atleast_1d(B[k]) * w
    for k in ('pp', 'cp', 'hp'): S[k] = up[:, None] + (A[k] - a0) * (1 - w) + (B[k] - a1) * w          # as upright in the world as in those two
    for x, h in zip('lr', hold):
        S['sole_' + x] = V([rmix(turn(*A['foot_' + x]), turn(*B['foot_' + x]), float(u)).ravel() for u in w[:, 0]]); S['elbow_' + x] = V(A['elbow_' + x]) * (1 - h) + V(B['elbow_' + x]) * h
        S['on_' + x], S['put_' + x], S['fist_' + x] = h.copy(), np.ones((n, 1)), .25 + .75 * h
    for k in ON_THIGHS[0]: S[k] = V(ON_THIGHS[0][k]) * (1 - w) + V(ON_THIGHS[1][k]) * w
    for k, v in dict(kneel_l=0., kneel_r=0., heel_l=0., heel_r=0., foot_yaw=0., foot_roll=0., arch=0., shrug=0., py=0., cy=0.).items(): S[k] = np.tile(np.atleast_1d(np.asarray(v, float)), (n, 1))
    return S


def soles(S):
    """How the feet are turned as one turn each, so that two ways to sit can go over into each other."""
    for s, x in ((-1, 'l'), (1, 'r')):
        n = len(S['pp']); D = S['sole_' + x].reshape(-1, 3, 3) if 'sole_' + x in S else np.tile(np.eye(3), (n, 1, 1)); F = V([d @ turn(-h, s * y, -s * r) for d, h, y, r in zip(D, S['heel_' + x][:, 0], S['foot_yaw'][:, 0], S['foot_roll'][:, 0])]); S['knee_' + x] = np.einsum('tba,tb->ta', F, np.einsum('tab,tb->ta', D, S['knee_' + x])); S['sole_' + x] = F.reshape(n, 9); S['heel_' + x] = np.zeros((n, 1))
    S['foot_yaw'] = np.zeros((n, 1)); S['foot_roll'] = np.zeros((n, 1)); return S


def over_into(A, B, w, out=.10, up=.06):
    """From one way to sit into another, w a value each picture; the feet go by outside her neck."""
    A, B = soles(A), soles(B); w = np.asarray(w, float)[:, None]; S = {k: A[k] * (1 - w) + B[k] * w for k in A if not k.startswith('sole_')}
    for s, x in ((-1, 'l'), (1, 'r')):
        S['sole_' + x] = V([rmix(a.reshape(3, 3), b.reshape(3, 3), float(u)).ravel() for a, b, u in zip(A['sole_' + x], B['sole_' + x], w[:, 0])]); k = np.einsum('tab,tb->ta', A['sole_' + x].reshape(-1, 3, 3), A['knee_' + x]) * (1 - w) + np.einsum('tab,tb->ta', B['sole_' + x].reshape(-1, 3, 3), B['knee_' + x]) * w
        S['knee_' + x] = np.einsum('tba,tb->ta', S['sole_' + x].reshape(-1, 3, 3), k); S['toe_' + x] = S['toe_' + x] + 4 * w * (1 - w) * V((s * out, up, 0))
    return S


def ride(T=3.9):
    """While she stands and walks: upright, a spine in each hand."""
    n = round(T * FPS) + 1; return alive(astride(np.full(n, UPRIGHT[0]), (1, 1)), T, look=1.2, wind=.35), True


def lie(T=3.9):
    """While she lies on the ground: at rest, the hands on the thighs."""
    n = round(T * FPS) + 1; return alive(astride(np.full(n, LYING_DOWN[0]), (0, 0)), T, look=1.4, wind=.2, seed=5), True


def at_rest(S, seed, wind=.25):
    """As settle(), for the seats on the ground."""
    return alive(S, (len(S['pp']) - 1) / FPS, seed=seed, look=.4, wind=wind)


def lies_down():
    """She lies down under them (`lie_in`): they stay upright as her neck goes down. From lower than a slope of 25 degrees the spines are out of reach, so the hands let go before it falls, one after the other, and lean on the thighs."""
    up = slope('lie_in'); t = np.arange(len(up)) / FPS; S = astride(up, [1 - K(t, (0, 0), (a, 0), (a + .46, 1), (9, 1)) for a in (1.78, 1.62)])
    add(S, K(t, (0, 0), (2.15, 0), (2.62, 1), (2.85, .7), (3.5, 0)), pp=5., cp=9., hp=-6., slump=5.); return at_rest(S, 3), False      # and their weight comes down with her


SETTLES = .54         # she begins to get up as they sit, and their climb is over so much later (ClimbsOnWay: ClipLasts - SitsAt): what they do as she gets up begins there


def gets_up():
    """She gets up under them (`lie_out`, at the pace she has with a rider, game.py PACES): they lean into it, and the hands go to the spines as her neck brings them within reach."""
    return comes_up(slope('lie_out', late=SETTLES, fast=1.4), .05, .17, 5)


def wakes():
    """The wild one comes to under them and gets to her feet (`dazed_out`): the same, but half a second later and slower, and then her neck sinks once more."""
    return comes_up(slope('dazed_out', late=SETTLES), .70, .84, 7)


def comes_up(up, left, right, seed):
    """Up with her neck; left, right: the second at which that hand leaves the thigh."""
    t = np.arange(len(up)) / FPS; S = astride(up, [K(t, (0, 0), (a, 0), (a + .42, 1), (9, 1)) for a in (left, right)])
    add(S, K(t, (0, 0), (max(0, left - .30), 0), (left + .20, 1), (left + .55, .8), (left + 1.25, 0)), pp=6., cp=11., hp=-8., slump=4.); return at_rest(S, seed), False


def takes_off():
    """She crouches and leaps (`ride_take_off`, `ride_rise_up`): her neck goes down and up again within half a second. They go down flat for the leap as she crouches, once, and stay down whatever her neck does; as she leaves the ground the knees come up onto it, and they lie in the wind (`low`)."""
    up = slope('take_off'); t = np.arange(len(up)) / FPS; S = astride(up, (1, 1)); add(S, K(t, (0, 0), (.36, 1), (9, 1)), pp=34., cp=56., hp=22., slump=2., reach=9.); dip = K(t, (0, 0), (.30, 1), (.50, 1), (.95, 0), (9, 0))
    add(S, dip, pelvis=(0, -.03, .13), toe_l=(0, -.02, .09), toe_r=(0, -.02, .09)); return over_into(S, low((len(up) - 1) / FPS)[0], K(t, (0, 0), (.42, 0), (1.12, 1), (9, 1))), False


def settle(S, seed, end=.5):
    """What lives in a move that plays once: it begins and ends as the seat's loop begins, so that nothing shifts in the change."""
    n = len(S['pp']); return alive(S, (n - 1) / FPS, seed=3 if seed is None else seed, look=.4)


def follow(x, w, z=.6):
    """Through a damped spring (rad/s, damping): late, and a little too far."""
    y, v, h, out = float(x[0]), 0., 1 / (FPS * 4), np.zeros(len(x))
    for i in range(len(x)):
        out[i] = y
        for _ in range(4): v = (v + h * w * w * (x[i] - y)) / (1 + 2 * z * w * h); y += h * v
    return out


def hers(name):
    """What she does in a clip, from models/dragon-flight.json: seconds, nose up, roll to that side, height (and which way down is, in the neck's frame: to the right, up)."""
    e = json.loads((HERE.parents[1] / 'models/dragon-flight.json').read_text())['links'][name]; return e['goOverAt'], V(e['added'])


def roll(side):
    """Round with her. Down onto the neck at her sign, eyes to the side she goes; hanging from hands and knees while she is on her back; and pressed into the seat again as her wings catch the air."""
    T, a = hers('roll_right'); t = np.arange(round(T * FPS) + 1) / FPS; phi = np.radians(np.interp(t, a[:, 0], a[:, 2])); S = base(len(t)); brace = K(t, (0, 0), (.10, 0), (.62, 1), (3.35, 1), (4.05, 0)); add(S, .75 * brace, **LOW); seated(S, 1 - brace)
    gx, gy = np.sin(phi), (1 - np.cos(phi)) / 2; up, out, head = follow(gy, 13, .55), follow(gx, 11, .5), follow(gx, 8, .45); late = follow(np.gradient(phi) * FPS / 5, 9, .5)          # late: she turns away under the rider before they come along
    add(S, up, pelvis=(0, .115, .0), pp=-6., cp=-13., hp=-12., slump=-8., arch=6., shrug=12., reach=8.); add(S, out - .9 * late, pelvis=(side * .050, 0, 0), pr=-side * 7., cr=-side * 13.); add(S, head - .8 * late, hr=-side * 15.)
    add(S, K(t, (0, 0), (.12, 0), (.50, 1), (1.2, .7), (2.6, .35), (3.5, 0)), hy=side * 26., cy=side * 5., hp=-6.)
    add(S, brace, knee_l=(.06, 0, 0), knee_r=(-.06, 0, 0), toe_l=(.030, 0, .02), toe_r=(-.030, 0, .02))                            # knees and shins close on her neck
    add(S, K(t, (0, 0), (3.30, 0), (3.62, 1), (4.15, 0)), pelvis=(0, -.010, .012), slump=9., cp=7., hp=9., shrug=5.); return settle(S, 11 + side), False


def stop():
    """She stands in the air and the rider flies on: thrown against her neck at 1.2, back too far, and both of her pushes go through the seat."""
    T, _ = hers('stop'); t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); add(S, K(t, (0, 0), (.25, 0), (.75, 1), (1.0, .4), (1.3, 0)), pelvis=(0, -.02, -.05), pp=-4., cp=-9., hp=-6., shrug=4.)      # they see it come and stem themselves against it
    seated(S, K(t, (0, 1), (.15, 1), (.95, 0), (4.05, 0), (4.85, 1)))
    go = K(t, (0, 0), (.80, 0), (1.22, 1, .56), (1.40, .93), (1.95, 0)); whip = K(t, (0, 0), (.90, 0), (1.27, 1, .58), (1.42, .9), (2.2, 0)); back = K(t, (0, 0), (1.55, 0), (2.25, 1), (2.7, .7), (3.6, .35), (4.4, 0))
    add(S, go, pelvis=(0, .120, .190), pp=12., cp=10., slump=4., shrug=10., reach=6., cr=5., cy=6., elbow_l=(-.45, .25, -.20), elbow_r=(.45, .25, -.20))     # up on the knees and over the spines, their weight on the arms
    add(S, follow(go, 16, .7), toe_l=(-.02, -.035, .15), toe_r=(.02, -.035, .17), knee_l=(-.38, 0, 0), knee_r=(.38, 0, 0))                 # the shins slide ahead with them, and back
    add(S, whip, hp=22., hr=7., hy=5.)
    add(S, back, pelvis=(0, -.035, -.080), pp=-13., cp=-22., hp=-17., slump=5., reach=6.)
    for b, k in ((2.30, 1.), (3.95, .75)): add(S, k * K(t, (b - .30, 0), (b, 1), (b + .16, .85), (b + .75, 0)), pelvis=(0, -.055, -.015), pp=4., cp=7., hp=10., slump=9., shrug=6.)       # pressed down by her pushes
    return settle(S, 21), False


def surge():
    """Down on her neck at the sign; each of her two beats tears her out from under the rider, arms long, head back, and they pull themselves down again."""
    T, _ = hers('surge'); t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); down = K(t, (0, 0), (.08, 0), (.70, 1), (3.45, 1), (4.2, 0)); add(S, .85 * down, **LOW); seated(S, 1 - down)
    for b, k in ((1.50, 1.), (3.17, .8)): add(S, k * K(t, (b - .36, 0), (b + .04, 1), (b + .16, .9), (b + .95, 0)), pelvis=(0, .105, -.095), pp=2., cp=-5., slump=7., shrug=8., reach=8.); add(S, k * K(t, (b - .30, 0), (b + .12, 1), (b + .24, .9), (b + 1.05, 0)), hp=-20.)
    add(S, K(t, (0, 0), (1.7, 0), (2.3, 1), (2.9, 1), (3.6, 0)), cp=-7., hp=-5., pelvis=(0, .015, -.010)); return settle(S, 31), False       # her neck rises before their face there


def slip():
    """A wrong key: her neck jerks, the right hand is torn off, the rider slides down the right side with the left leg in the air, hangs from the left hand, and gets hold again at .8."""
    T = 1.2; t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); go = K(t, (0, 0), (.05, 0), (.38, 1, .47), (.50, 1), (1.06, 0, .52)); arm = K(t, (0, 0), (.06, 0), (.22, 1), (.56, 1), (.88, 0)); flail = K(t, (0, 0), (.08, 0), (.35, 1), (.41, 1), (.72, 0)); seated(S, 1 - go)
    add(S, go, pelvis=(.30, .0, -.06), pp=-8., pr=-34., cp=-10., cr=-44., cy=20., hp=-14., hr=-26., hy=14., slump=5., shrug=10.); add(S, K(t, (0, 0), (.04, 0), (.13, 1), (.30, 0)), hp=16., cp=5., pelvis=(0, .035, 0))
    add(S, K(t, (0, 0), (.16, 1), (.90, 1), (1.15, 0)), to_elbow_l=(-.75, .10, -.65)); add(S, arm, to_on_r=0., to_fist_r=.12); add(S, flail, to_hand_r=(.36, .22, -.14), to_along_r=(.75, .55, -.10), to_back_r=(-.2, .35, -.9), to_elbow_r=(.50, -.30, -.80)); add(S, 4 * flail * (1 - flail), hand_r=(.24, .02, .16))
    add(S, go, to_free_l=1., to_kneel_l=0., to_hang_l=(-.52, .02, -.34), to_knee_l=(-.45, .30, 1.), to_heel_l=-95., to_toe_r=(.62, -.010, -.38), to_knee_r=(.75, -.30, 1.)); return settle(S, 41), False


def thrown():
    """She has shaken the rider off: both hands torn loose, legs over the head, up and away from her backwards, once round. At the end they fall upright: the game's own fall goes on from there."""
    T = 1.2; t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); u = np.clip(t - .10, 0, None); loose = K(t, (0, 0), (.08, 0), (.24, 1), (9, 1)); go = K(t, (0, 0), (.02, 0), (1.32, 1, .52)); far = u ** 2 * 3.4 + u * .25; open_ = K(t, (0, 0), (.15, 0), (.55, 1), (.85, .75), (1.2, .55)); seated(S, K(t, (0, 1), (.04, 1), (.40, 0)))
    S['pelvis'] = S['pelvis'] + np.c_[.25 * K(t, (0, 0), (.1, 0), (1.2, 1)), 4.7 * u - 2.2 * u ** 2, -far]; w = -360. * go
    for k in ('pp', 'cp', 'hp'): S[k] = S[k] + w[:, None]
    flat = K(t, (0, 0), (.1, 0), (1.2, 1)); add(S, flat, pp=-34., cp=-54., hp=-4., cy=8., slump=-9.); add(S, open_, cp=-14., hp=-16., arch=9.); add(S, K(t, (0, 0), (.1, 0), (.6, 1), (1.2, .6)), pr=16., cr=20., hr=14.)
    add(S, loose, to_on_l=0., to_on_r=0., to_fist_l=.15, to_fist_r=.15, to_free_l=1., to_free_r=1., to_kneel_l=0., to_kneel_r=0.); add(S, K(t, (0, 0), (.12, 0), (.55, 1), (9, 1)), to_heel_l=-70., to_heel_r=-55., to_knee_l=(-.35, .35, 1.), to_knee_r=(.35, .35, 1.)); add(S, open_, to_hand_l=(-.34, .20, .20), to_hand_r=(.38, .14, .10), to_along_l=(-.7, .5, .3), to_along_r=(.75, .4, .2), to_hang_l=(-.34, -.40, .34), to_hang_r=(.30, -.56, .16)); return S, False


def land(later=0.):
    """She comes down out of the hover (standing.py `land`: her feet stand at 3.0, her wrists at 4.35 and 4.49, her breast is lowest at 4.65). They look past her neck for the ground, are lifted a little as she drops, brace, and at the blow the whole of them goes down into the knees and onto the arms; she comes up under them, and they sit up out of the kneel into the seat on the ground (`ride`). later: for `land_beat`, where all of it comes .75 s later."""
    T = 6.6; t = np.maximum(np.arange(round((T + later) * FPS) + 1) / FPS - later, 0); S = seated(base(len(t)), K(t, (0, 1), (3.45, 1), (4.2, 0), (5.3, 0), (6.3, 1))); add(S, K(t, (0, 0), (1.95, 0), (2.60, 1), (2.90, .8), (3.25, 0)), pelvis=(0, -.030, -.012), pp=3., cp=5., hp=4., slump=6., shrug=3.)                                     # pressed down as she brakes
    look = K(t, (0, 0), (.9, 0), (1.7, 1), (2.75, 1), (3.5, 0)); add(S, look, hy=-24., hp=15., hr=6., cy=-7., cr=8., pr=3., pelvis=(-.045, 0, 0)); add(S, K(t, (0, 0), (3.02, 0), (3.30, 1), (3.75, 0)), pelvis=(0, .035, -.010), hp=7., cp=2., shrug=3.)      # the feet stand, and the seat drops away
    add(S, K(t, (0, 0), (3.6, 0), (4.22, 1), (4.44, .9), (4.62, 0)), pelvis=(0, .070, -.030), pp=-3., cp=-7., hp=-9., arch=5., shrug=9., reach=6., elbow_l=(-.25, .15, 0), elbow_r=(.25, .15, 0))                                                 # they see it come: up on the knees, elbows out
    blow = follow(K(t, (0, 0), (4.36, 0), (4.62, 1, .55), (4.80, .9), (5.30, 0)), 17, .6); add(S, blow, pelvis=(0, -.165, .015), pp=5., cp=8., slump=13., shrug=9., reach=4., elbow_l=(-.40, .20, -.10), elbow_r=(.40, .20, -.10)); add(S, follow(K(t, (0, 0), (4.46, 0), (4.76, 1, .56), (4.92, .85), (5.45, 0)), 15, .55), hp=27., hr=5.)      # the blow: hips to the heels, chest over the arms, the head last
    add(S, follow(K(t, (0, 0), (4.95, 0), (5.32, 1), (5.95, 0)), 12, .7), pelvis=(0, .055, -.022), pp=-3., cp=-6., hp=-8., shrug=3.); S = settle(S, 51); up = slope('land_beat' if later else 'land', (len(t) - 1) / FPS); return over_into(S, at_rest(astride(up, (1, 1)), 51), K(t, (0, 0), (5.05, 0), (5.95, 1), (9, 1))), False


def off(cp, *v):
    """A direction as it is on her, for a hand that goes with a chest leaning by cp: hand_, along_, back_ and elbow_ are written for the seat's own chest."""
    return tuple(turn(BASE['cp'], 0, 0) @ turn(cp, 0, 0).T @ V(v, float))


def hand():
    """The end of the ride: she flies quietly. They sit up slowly, look at their hands, then lay the right one on her neck and leave it there."""
    T = 7.; t = np.arange(round(T * FPS) + 1) / FPS; S = seated(base(len(t)), K(t, (0, 1), (.90, 1), (2.1, 0))); up = K(t, (0, 0), (.95, 0), (2.25, 1), (2.32, 1), (3.05, .26), (9, .26)); head = K(t, (0, 0), (1.05, 0), (2.0, 1), (2.65, 1), (3.5, 0)); look = K(t, (0, 0), (2.9, 0), (4.1, 1), (9, 1))
    add(S, up, pelvis=(0, -.020, -.010), pp=-54., cp=-79., py=2., cy=8., slump=-4., shrug=-3., reach=-10., hp=-6.); add(S, K(t, (0, 0), (.9, 0), (1.9, 1), (2.7, 0)), arch=9., shrug=5., cp=-3.); add(S, head, hp=34., hr=3.); add(S, look, hp=-17., hy=5., hr=-4.)      # a deep breath, the eyes on the hands, then on her
    for x, m, a in (('l', -1, .14), ('r', 1, 0.)):
        to = {f'to_on_{x}': 0., f'to_fist_{x}': .28}; add(S, K(t, (0, 0), (1.0 + a, 0), (1.75 + a, 1), (9, 1)), **to)
        to = {f'to_hand_{x}': off(8, -m * .035, -.27, .27), f'to_along_{x}': off(8, -m * .30, .25, .92), f'to_back_{x}': off(8, m * .25, -.95, .15), f'to_elbow_{x}': off(8, m * .55, -.80, -.25)}; add(S, K(t, (0, 0), (1.0 + a, 0), (1.95 + a, 1), (9, 1)), **to)      # palms up in front of the breast
    S['spot_r'][:] = fit(.16, -.050, .25); S['spot_l'][:] = (-.250, .205, .005); S['lay_l'][:] = (-.60, -.60, .40); S['top_l'][:] = (-.45, .80, .35); S['lay_r'][:] = (-.16, -.16, 1.)
    add(S, K(t, (0, 0), (2.45, 0), (3.10, 1), (9, 1)), to_put_r=1.); add(S, K(t, (0, 0), (2.50, 0), (3.25, 1), (9, 1)), to_put_l=1.); add(S, K(t, (0, 0), (3.02, 0), (4.2, 1), (5.3, .15), (9, .15)), spot_r=(0, -.012, .055), cp=3.); add(S, K(t, (0, 0), (2.7, 0), (3.1, 1), (9, 1)), fist_r=-.16)
    add(S, K(t, (0, 0), (2.45, 0), (3.05, 1), (9, 1)), cr=-7., pr=-3., cy=-9.); return alive(S, T, breaths=2, deep=1.4, look=.4), False


def hop_on():
    """Down onto her out of the air: hands and knees on her neck behind the spines, deep in the arms, then the shins slide ahead, the hands take the spines, and they are in the seat."""
    T = 1.5; t = np.arange(round(T * FPS) + 1) / FPS; S = seated(base(len(t)), K(t, (0, 0), (.80, 0), (1.42, 1))); air = K(t, (0, 1), (.34, 0, .60), (9, 0)); down = K(t, (0, 0), (.20, 0), (.36, 1), (9, 1)); four = K(t, (0, 1), (.62, 1), (1.20, 0)); give = K(t, (0, 0), (.27, 0), (.45, 1), (.74, .35), (1.1, 0)); sat = K(t, (0, 0), (1.02, 0), (1.22, 1), (1.48, 0))
    add(S, four, to_pelvis=(0, .43, -.36), to_pp=80., to_cp=98., to_hp=26., cy=8., py=2., slump=8., shrug=4.); add(S, air, pelvis=(0, .62, -.42), pp=-40., cp=-46., hp=14.); add(S, give, pelvis=(0, -.12, .02), cp=4., hp=-10., slump=9., shrug=9.); add(S, sat, pelvis=(0, -.008, .006), cp=6., hp=9., slump=7., shrug=4.)
    out = K(t, (0, 1), (.62, 1), (1.12, 0)); hang = K(t, (0, 1), (.36, 0, .55), (9, 0))                       # they land on hands and knees, and the shins slide ahead into the seat
    for x, m in (('l', -1), ('r', 1)):
        four_ = V(fit(m * .29, .142, -.76)) - V((0, .43, -.36)); S['hang_' + x][:] = (turn(80, 0, 0) @ turn(BASE['pp'], 0, 0).T).T @ four_
        add(S, out, **{f'toe_{x}': (0, .051, -.34)}); add(S, hang, **{f'to_free_{x}': 1., f'hang_{x}': (m * -.06, -.13, .06), f'heel_{x}': 30.}); add(S, K(t, (0, 1), (.30, 1), (.50, 0)), **{f'to_kneel_{x}': 0.})
        S['spot_' + x][:] = fit(m * .15, -.045, .22); S['lay_' + x][:] = (-m * .05, -.25, 1.); add(S, K(t, (0, 1), (.70, 1), (.98 + m * .04, 0)), **{f'to_on_{x}': 0., f'to_put_{x}': 1., f'to_fist_{x}': .18}); add(S, 1 - down, **{f'to_put_{x}': 0.}); add(S, air, **{f'to_hand_{x}': (m * .16, -.30, .30)})
    return S, False


# where the ground is for somebody at the seat of the dazed dragon (standing.py `dazed`, `dazed_out` until .6 s; measured): what is up there, in the seat's frame, and how high the seat point lies
UPWARD = unit(V((-.019, .928, -.372))); HIGH = (2.065 + UPWARD @ V((0, RISE, -BACK))) * HER; _a = unit(V((0, 0, 1.)) - UPWARD * UPWARD[2]); LEVEL = np.column_stack([np.cross(UPWARD, _a), UPWARD, _a])      # columns: to the right, up, ahead over the ground


def angles(M, near):
    """A turn as pitch, yaw, roll, of the two ways to say it the one next to `near`."""
    p, y, q = -np.degrees(np.arcsin(np.clip(M[1, 2], -1, 1))), np.degrees(np.arctan2(M[0, 2], M[2, 2])), np.degrees(np.arctan2(M[1, 0], M[1, 1])); c = V([(p, y, q), (180 - p, y + 180, q + 180)]); c = near + (c - near + 180) % 360 - 180; return c[np.abs(c - near).sum(1).argmin()]


def planned(name, side, near, far, look, elbows, loose, up):
    """A climb out of climbs.json (climbing.py): trunk and legs come from there, hands and head are laid on here. near, far: the hand at her head's end and the other one, each on her skin (from, there, until, gone, the way it goes there: (second, place), how the fingers and the back of the hand look) and on its spine (from, there, until, gone); up: the far elbow points up and out while that hand lies on her; side: -1 = on her left."""
    X = climbing.between(climbing.nodes(name)); n = len(X); t = np.arange(n) / FPS; o = climbing.body(X, body()); S = astride(np.full(n, LYING_DOWN[0]), (0, 0)); low = lambda q: (np.asarray(q, float) - V((0, HIGH, 0))) @ LEVEL.T; m = side; a, z = ('l', 'r') if m < 0 else ('r', 'l'); S['pelvis'] = low(o['pel'])
    yaw = X[:, 6] + (0 if len(look) < 3 else look[2](t)); D = dict(p=o['Dp'], c=o['Dc'], h=climbing.T3(yaw * look[1](t), look[0](t), 0 * t))
    for k in 'pch':
        q = V([S[k + e][-1 if name.startswith('dragon_climb') else 0, 0] for e in 'pyr']); out = np.zeros((n, 3)); order = range(n - 1, -1, -1) if name.startswith('dragon_climb') else range(n)
        for i in order: q = angles(LEVEL @ D[k][i], q); out[i] = q
        for e, v in zip('pyr', out.T): S[k + e] = v[:, None]
    for x in 'lr': S['toe_' + x] = low(o['toe' + x]); F = LEVEL @ o['F' + x]; S['sole_' + x] = F.reshape(n, 9); S['knee_' + x] = np.einsum('tba,tb->ta', F, o['pole' + x] @ LEVEL.T); S['hinge_' + x] = np.ones((n, 1)); S['round'] = np.ones((n, 1))
    chest = lambda *v: turn(BASE['cp'], 0, 0) @ V(v, float); thigh = {k: S[k].copy() for k in ON_THIGHS[0]}
    for x, u, (skin, spine) in ((a, m, near), (z, -m, far)):
        put = np.zeros(n); spot, lay, top = (thigh[k + x].copy() for k in ('spot_', 'lay_', 'top_'))
        for t0, t1, t2, t3, place, along, back in skin:
            w = K(t, (0, 0), (t0, 0), (t1, 1), (t2, 1), (t3, 0), (9, 0)); put = np.maximum(put, w); q = (t >= t0 - .001) & (t <= t3 + .001); way = np.stack([Kt(t, *((c, p[j]) for c, p in place)) for j in range(3)], 1) * (m, 1, 1); spot[q], lay[q], top[q] = low(way)[q], LEVEL @ unit(V((m * along[0], along[1], along[2]))), LEVEL @ unit(V((m * back[0], back[1], back[2])))
        on = np.zeros(n)
        for t0, t1, t2, t3 in spine: on = np.maximum(on, K(t, (0, 0), (t0, 0), (t1, 1), (t2, 1), (t3, 0), (9, 0)))
        rest = K(t, *loose[0]) if x == a else K(t, *loose[1])      # on the thigh
        S['put_' + x] = np.maximum(put, rest)[:, None]; S['on_' + x] = on[:, None]; S['fist_' + x] = (.25 + .75 * on)[:, None]; S['spot_' + x], S['lay_' + x], S['top_' + x] = spot, lay, top; S['horn_' + x] = np.tile((HORN[-1] if x == a else HORN[1]) + UP * .06, (n, 1)); e = K(t, *elbows)
        add(S, e, **{f'to_elbow_{x}': chest(u * .62, -.50, -.60)});
        if x == z: S['bow_' + x] = np.tile(LEVEL @ unit(V((m * .75, .62, .20))), (n, 1)); S['wing_' + x] = K(t, *up)[:, None]
        add(S, 1 - rest, **{f'to_hand_{x}': chest(u * .06, -.40, .16), f'to_along_{x}': chest(0, -.55, .83), f'to_back_{x}': chest(u * .85, .35, 0)})
    return S, t


import climbing
from climbway import SITS                                                                    # when they sit


def climb(side=-1):
    """From the ground onto her neck while she lies, as one gets onto a very broad horse without a stirrup, out of the last step of the walk to her: the foot at her head's end goes up against her flank, the near hand on her scales; they step up on it, take the first spine, and push; with both arms straight on the spines the other leg swings back and over behind them, close before the tall spines; they come down into the seat, a leg on either side, and the hands go to the thighs."""
    name = 'dragon_climb' + ('' if side < 0 else '_right')
    S, t = planned(name, side, ([(.04, .28, .50, .66, ((.10, (.72, 1.30, .46)), (.28, (.36, 1.38, .42))), (-.72, .68, .10), (.68, .72, 0))], [(.48, .66, 1.36, 1.62)]), ([(0, .24, 1.00, 1.18, ((0, (.87, .94, .10)), (.08, (.83, 1.02, .18)), (.20, (.62, 1.32, .30)), (.32, (.42, 1.60, .30)), (.47, (.15, 1.47, .29))), (-.92, .22, .32), (.30, .93, .20))], [(1.00, 1.20, 1.36, 1.58)]),
                   (lambda t: Kt(t, (0, 4), (.25, 12), (.6, 6), (1.0, 22), (1.35, 26), (1.7, 10), (2.3, float(LYING_DOWN[1]['hp'] - LYING_DOWN[0]))), lambda t: Kt(t, (0, 1), (1., .92), (1.6, 1), (3, 1))), ((0, 1), (1.45, 1), (1.85, 0), (9, 0)), (((0, 0), (1.40, 0), (1.72, 1), (9, 1)), ((0, 0), (1.36, 0), (1.68, 1), (9, 1))), ((0, 1), (.98, 1), (1.20, 0), (9, 0)))
    S['reach'][:, 0] = Kt(t, (0, 4), (.28, 18), (.9, 14), (1.5, 10), (2.0, 5), (9, 5)); S['shrug'][:, 0] = Kt(t, (0, 2), (.3, 10), (.7, 6), (1.2, 12), (1.7, 3), (2.0, 0), (9, 0)) + S['shrug'][-1, 0]; S['slump'][:, 0] = Kt(t, (0, 3), (.5, 2), (1.2, 4), (SITS, 10), (2.1, 6), (9, 6))
    E = astride(np.full(len(t), LYING_DOWN[0]), (0, 0)); S = over_into(S, dict(E, **{k: 0 * S[k] for k in S if k not in E}), K(t, (0, 0), (1.62, 0), (2.0, 1), (9, 1)), 0., 0.); return S, False


def get_off(side=-1):
    """Down again beside her while she lies there, out of the same seat: they lean forward onto the hands, both on the spines; the leg at the far side goes back and over behind them, close before the tall spines; belly to her side, both legs stretched down; they slide down her flank on the hands, one foot stands and then the other, the knees take the last of it, and they stand up."""
    name = 'dragon_get_off' + ('' if side < 0 else '_right'); m = side
    S, t = planned(name, side, ([(1.00, 1.24, 1.46, 1.78, ((1.00, (.30, 1.42, .42)), (1.26, (.44, 1.30, .40)), (1.62, (.53, 1.16, .40))), (-.70, .70, .10), (.70, .70, 0))], [(.16, .44, 1.04, 1.22)]), ([(.58, .76, 1.44, 1.74, ((.58, (.15, 1.47, .29)), (1.10, (.15, 1.47, .29)), (1.30, (.57, 1.34, .18)), (1.56, (.84, 1.16, .20)), (1.74, (.92, 1.05, .22))), (-.80, .58, .10), (.58, .80, 0))], [(.16, .44, .62, .78)]),
                   (lambda t: Kt(t, (0, float(LYING_DOWN[1]['hp'] - LYING_DOWN[0])), (.35, 24), (.7, 22), (1.1, 30), (1.6, 26), (2.0, 10), (2.5, 0), (9, 0)), lambda t: Kt(t, (0, 1), (9, 1)), lambda t: m * 24 * Kt(t, (0, 0), (.30, 1), (.62, .6), (1.0, 0), (9, 0))), ((0, 0), (.32, 1), (9, 1)), (((0, 1), (.06, 1), (.34, 0), (9, 0)), ((0, 1), (.06, 1), (.34, 0), (9, 0))), ((0, 0), (.50, 0), (.76, 1), (1.10, 1), (1.40, 0), (9, 0)))
    chest = lambda *v: turn(BASE['cp'], 0, 0) @ V(v, float); rest = K(t, (0, 0), (1.55, 0), (2.40, 1), (9, 1))
    for x, u in (('l', -1), ('r', 1)): add(S, rest, **{f'to_hand_{x}': chest(u * .10, -.51, .05), f'to_along_{x}': chest(u * .05, -1., .12), f'to_back_{x}': chest(u * 1., 0, .1), f'to_elbow_{x}': chest(u * .5, -.5, -.7)})      # and the arms hang
    S['reach'][:, 0] = Kt(t, (0, 5), (.35, 12), (1.0, 14), (1.5, 14), (2.2, 6), (9, 4)); S['shrug'][:, 0] = Kt(t, (0, 0), (.35, 6), (.9, 8), (1.3, 14), (1.7, 7), (2.4, 2), (9, 2)); S['slump'][:, 0] = Kt(t, (0, 6), (.4, 4), (1.2, 0), (1.75, 9), (2.4, 3), (9, 3))
    E = astride(np.full(len(t), LYING_DOWN[0]), (0, 0)); return over_into(dict(E, **{k: 0 * S[k] for k in S if k not in E}), S, K(t, (0, 0), (.36, 1), (9, 1)), 0., 0.), False


def Kt(t, *k):
    """A curve through (second, value) that runs on through its keys instead of stopping at each."""
    x, y = V([q[0] for q in k], float), V([q[1] for q in k], float); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
    for i in range(1, len(x) - 1):
        if d[i - 1] * d[i] > 0: a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; m[i] = (a + b) / (a / d[i - 1] + b / d[i])
    i = np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(h) - 1); u = np.clip((t - x[i]) / h[i], 0, 1); v = y[i] * (1 + 2 * u) * (1 - u) ** 2 + m[i] * h[i] * u * (1 - u) ** 2 + y[i + 1] * u * u * (3 - 2 * u) + m[i + 1] * h[i] * u * u * (u - 1)
    g = np.exp(-.5 * (np.arange(-9, 10) / 2.4) ** 2); g /= g.sum(); return np.convolve(np.pad(v, 9, 'edge'), g, 'valid')      # and no corner in it


# ---- free flight: the clips to her short answers for a rider's hand (ride.py), second for second. They are short because those are; whoever asks for them blends them in within .15 s.
# The rider should hold on for dear life. So the hands hold and the rest of them is thrown about, a tenth more than feels right: the camera is 8 to 12 m behind.
def loose(S, w, late=0., out=.0, up=.0, back=0.):
    """The shins come off her neck and fly: w 0 to 1, the left one `late` seconds after the right; out, up, back: how far from where they hang under the hips, metres."""
    k = int(round(late * FPS)); wl = np.r_[np.full(k, w[0]), w[:len(w) - k]] if k else w
    for s, x, v in ((1, 'r', w), (-1, 'l', wl)): add(S, v, **{f'to_free_{x}': 1., f'to_kneel_{x}': 0., f'to_hang_{x}': (s * (.27 + out), -.17 + up, -.46 - back), f'to_knee_{x}': (s * .55, -.45, 1.), f'to_heel_{x}': -118.})
    return S


def shiver(S, t, w, hz=8.7, k=1., other=None):
    """Muscles at their end: a fast small trembling where w is 1."""
    a, b = np.sin(TAU * hz * t), np.sin(TAU * (other or hz * .73) * t + 1.1); return add(add(S, w * a * k, cp=.55, shrug=1.2, elbow_l=(-.03, .04, 0), elbow_r=(.03, .04, 0)), w * b * k, hp=.9, hr=.6, pr=.35)


def whipped(S, t, at, k, side=1., hz=1.55, over=.55):
    """A blow never comes quite straight: from second `at` on the hips are flung to one side and back, breast and head after them. From behind that is what one sees of it."""
    f = lambda d, h: np.where(t > at + d, np.sin(TAU * h * np.maximum(t - at - d, 0)) * np.exp(-np.maximum(t - at - d, 0) / over), 0.) * K(t, (0, 1), (t[-1] - .40, 1), (t[-1], 0)); a, b, c = follow(f(0, hz), 30, .7), follow(f(.05, hz), 26, .7), follow(f(.10, hz), 20, .6)
    add(S, k * side * a, pelvis=(.115, .012, 0), pr=-15., py=7.); add(S, k * side * b, cr=-13., cy=5.); return add(S, k * side * c, hr=-15., hy=6.)


def over(side):
    """Her quick roll, once round in a second and a half. They clamp themselves to her neck, face beside the hands; upside down the hips fall away from her and the shins swing out, only hands, breast and one knee are left; then the seat hits them from below."""
    T, a = hers('ride_roll_right'); t = np.arange(round(T * FPS) + 1) / FPS; phi = np.radians(np.interp(t, a[:, 0], a[:, 2])); S = base(len(t)); brace = K(t, (0, 0), (.02, 0), (.24, 1), (1.20, 1), (T, 0)); add(S, brace, **LOW); seated(S, 1 - brace)
    gx, gy = np.sin(phi), (1 - np.cos(phi)) / 2; end = K(t, (0, 1), (1.20, 1), (1.50, 0)); up, out, head = (follow(v, w, z) * end for v, w, z in ((gy, 21, .6), (gx, 17, .5), (gx, 12, .5))); late = follow(np.gradient(phi) * FPS / 9, 13, .5) * end
    add(S, up, pelvis=(0, .125, -.020), pp=11., cp=2., hp=5., slump=-3., shrug=13., reach=8., elbow_l=(.10, -.25, 0), elbow_r=(-.10, -.25, 0)); add(S, out - 1.1 * late, pelvis=(side * .075, 0, 0), pr=-side * 13., py=side * 7., cr=-side * 9.); add(S, head - .8 * late, hr=-side * 11.)
    loose(S, np.clip(up * 1.05 - .10, 0, .85), late=.05, out=.05, up=.13, back=.02); add(S, K(t, (0, 0), (.60, 0), (.95, 1), (1.15, .9), (1.45, 0)), toe_l=(0, .055, 0), toe_r=(0, .055, 0)); add(S, K(t, (0, 0), (.03, 0), (.20, 1), (.55, .5), (1.05, .2), (1.35, 0)), hy=side * 24., cy=side * 5.); shiver(S, t, K(t, (0, 0), (.25, 0), (.50, 1), (1.05, 1), (1.25, 0)))
    add(S, follow(K(t, (0, 0), (1.12, 0), (1.30, 1), (1.36, .9), (T, 0)), 24, .7) * K(t, (0, 1), (1.46, 1), (T, 0)), pelvis=(0, -.010, .020), slump=14., cp=9., hp=17., shrug=8., elbow_l=(-.25, .10, 0), elbow_r=(.25, .10, 0)); return settle(S, 61 + side), False


def go():
    """Her stroke forward (ride_surge, ride_tip): they duck as the wings reach back; from .5 on she tears away under them: the arms are pulled long, the hips fly back and up, the shins stream out behind; then they haul themselves down flat on her neck and stay there: `dragon_low` goes on from its end."""
    T = 1.65; t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); down = K(t, (0, 0), (.02, 0), (.40, 1), (T, 1)); add(S, down, **LOW); seated(S, 1 - down); add(S, K(t, (0, 0), (.90, 0), (1.35, .9), (T, 0)), toe_l=(0, .040, 0), toe_r=(0, .040, 0))         # her neck comes up a little behind the knees there
    add(S, K(t, (0, 0), (.04, 0), (.38, 1), (.60, 0)), pelvis=(0, .004, .060), pp=-3., cp=7., hp=14., slump=9., reach=-6., elbow_l=(-.30, .16, 0), elbow_r=(.30, .16, 0))            # wound up: close to the hands
    torn = follow(K(t, (0, 0), (.46, 0), (.70, 1, .45), (.94, .95), (1.38, 0)), 24, .58) * K(t, (0, 1), (1.45, 1), (T, 0)); add(S, torn, pelvis=(0, .125, -.165), pp=12., cp=3., slump=-3., arch=4., shrug=13., reach=12., elbow_l=(.35, -.10, 0), elbow_r=(-.35, -.10, 0)); loose(S, np.clip(torn * 1.05 - .08, 0, .95), late=.06, out=.15, up=.09, back=.29); whipped(S, t, .50, 1.)
    add(S, follow(K(t, (0, 0), (.48, 0), (.76, 1, .45), (.98, .85), (1.42, 0)), 17, .45) * K(t, (0, 1), (1.45, 1), (T, 0)), hp=-30., hr=4.); shiver(S, t, K(t, (0, 0), (.62, 0), (.78, 1), (1.05, 1), (1.40, 0)))
    add(S, K(t, (0, 0), (1.12, 0), (1.36, 1), (T, 0)), hp=13., cp=5., slump=5., pelvis=(0, 0, .025)); return settle(S, 71), False                                                       # and down behind the hands


def brake():
    """She throws the wings flat against the air and rears (ride_brake): they are thrown forward onto their arms, up off the seat, chin on the chest, her neck drops away under their shins; then they fall back into the seat, too far, and pull themselves up by the spines."""
    T = 2.0; t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); add(S, K(t, (0, 0), (.02, 0), (.22, 1), (.44, 0)), pelvis=(0, .012, -.055), pp=-8., cp=-12., hp=-11., shrug=6., arch=4., reach=5.); seated(S, K(t, (0, 1), (.10, 1), (.50, .2), (.95, .3), (1.50, 1)))
    f = follow(K(t, (0, 0), (.24, 0), (.56, 1, .54), (.84, .88), (1.26, 0)), 20, .58) * K(t, (0, 1), (1.7, 1), (T, 0)); add(S, f, pelvis=(0, .125, .130), pp=17., cp=13., slump=8., shrug=14., reach=1., cr=5., cy=6., pr=3., elbow_l=(-.50, .28, -.20), elbow_r=(.50, .28, -.20)); loose(S, np.clip(f * .8 - .08, 0, .7), late=.04, out=.13, up=.03, back=.05); whipped(S, t, .34, .85, -1.)
    add(S, follow(K(t, (0, 0), (.30, 0), (.64, 1, .55), (.88, .85), (1.30, 0)), 14, .45) * K(t, (0, 1), (1.7, 1), (T, 0)), hp=30., hr=7., hy=5.); shiver(S, t, K(t, (0, 0), (.45, 0), (.62, 1), (.90, 1), (1.15, 0)))
    add(S, K(t, (0, 0), (.94, 0), (1.30, 1), (1.42, .9), (T, 0)), pelvis=(0, -.014, -.045), pp=-10., cp=-15., hp=-14., slump=7., reach=8., shrug=5.); return settle(S, 81), False


def pull():
    """The wings open out of the dive (ride_unfold, ride_burst): out of `dragon_low`, light for a moment as she lets go of the fall, then thrown down into the seat with four times their weight: back round, chin driven down between the arms, elbows giving way, all of it trembling; then the head comes up first, the back after it, too far."""
    T = 1.8; t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); down = K(t, (0, 1), (.62, 1), (1.62, 0)); add(S, down, **LOW); seated(S, 1 - down); add(S, np.interp(t, (0, .45, .6, .8, 1., 1.2, 1.4, 1.6, T), (.018, .022, .040, .092, .112, .112, .056, .014, 0)), toe_l=(0, 1., 0), toe_r=(0, 1., 0), pelvis=(0, .75, 0))      # her neck comes up under the shins by so much
    add(S, K(t, (0, 0), (.02, 0), (.30, 1), (.36, .95), (.56, 0)), pelvis=(0, .150, -.025), pp=2., cp=-13., hp=-17., toe_l=(-.05, .06, 0), toe_r=(.05, .06, 0), arch=5., slump=-6., shrug=6., reach=6.)
    p = follow(K(t, (0, 0), (.34, 0), (.62, 1, .46), (1.00, .96), (1.45, 0)), 21, .5) * K(t, (0, 1), (1.55, 1), (T, 0)); add(S, p, pelvis=(0, .012, .005), pp=9., cp=17., slump=20., shrug=15., reach=-7., elbow_l=(-1.1, .55, .15), elbow_r=(1.1, .55, .15)); whipped(S, t, .48, .62); add(S, follow(K(t, (0, 0), (.38, 0), (.68, 1, .48), (1.0, .92), (1.30, 0)), 16, .45) * K(t, (0, 1), (1.55, 1), (T, 0)), hp=27., hr=-6.)
    shiver(S, t, K(t, (0, 0), (.52, 0), (.66, 1), (1.05, 1), (1.30, 0)), k=1.5); add(S, K(t, (0, 0), (1.02, 0), (1.38, 1), (1.46, .95), (T, 0)), hp=-24., cp=-19., pp=-10., arch=9., shrug=-3., reach=6.); return settle(S, 91), False


def lift():
    """One stroke upward (Space, ride_flap): she drops away under them while the wings go up, they float a hand's breadth over the seat; the stroke catches them from below and squeezes them flat; at its end they are light once more, and caught. All of it by 1.6 s: from then on the next stroke may come."""
    T = 2.2; t = np.arange(round(T * FPS) + 1) / FPS; S = seated(base(len(t)), np.ones(len(t))); f = K(t, (0, 0), (.02, 0), (.30, 1), (.36, .95), (.55, 0)) + .45 * K(t, (0, 0), (1.02, 0), (1.26, 1), (1.30, .95), (1.52, 0)); add(S, f, pelvis=(0, .175, .020), pp=0., cp=-15., hp=-16., arch=5., shrug=8., reach=4., toe_l=(-.05, .07, 0), toe_r=(.05, .08, .01))
    p = follow(K(t, (0, 0), (.34, 0), (.60, 1, .46), (.84, .9), (1.12, 0)), 20, .5) * K(t, (0, 1), (1.3, 1), (1.6, 0)); add(S, p, pelvis=(0, -.008, -.035), pp=8., cp=15., slump=18., shrug=12., reach=-4., elbow_l=(-1.0, .50, .08), elbow_r=(1.0, .50, .08)); whipped(S, t, .36, .5, -1., over=.40); add(S, follow(K(t, (0, 0), (.38, 0), (.68, 1, .48), (.88, .8), (1.18, 0)), 15, .45) * K(t, (0, 1), (1.35, 1), (1.62, 0)), hp=22., hr=4.)
    shiver(S, t, K(t, (0, 0), (.50, 0), (.62, 1), (.85, 1), (1.05, 0))); return settle(S, 101), False


def leaning(side, T=3.9):
    """In a hard turn: they hang into it with the whole body, the inner elbow down at her neck, the outer arm long, the eyes round the corner; twice their weight pulls at them in gusts, and they pull back."""
    n = round(T * FPS) + 1; t = np.arange(n) / FPS; S = seated(base(n), np.ones(n)); w = 1 + .16 * wander(T, 40 + side, (2, 3, 4))(t); g = .5 + .5 * np.sin(TAU * 3 * t / T + .6 * np.sin(TAU * t / T)); i, o = ('r', 'l') if side > 0 else ('l', 'r')
    add(S, w, pelvis=(side * .080, -.004, .005), pr=-side * 15., cr=-side * 25., cy=side * 12., hy=side * 29., hr=side * 9., hp=-3., slump=6., shrug=5.); add(S, g, cp=4.5, slump=6., hp=6., cr=-side * 3., shrug=4., pelvis=(side * .010, -.004, -.006))
    add(S, np.ones(n), **{f'elbow_{i}': (side * .12, -.45, 0.), f'elbow_{o}': (-side * .25, -.10, -1.0), f'knee_{o}': (side * .05, 0, 0), f'toe_{i}': (side * .02, .030, 0)}); shiver(S, t, g * .6, hz=round(8.7 * T) / T, other=round(6.3 * T) / T); return alive(S, T, deep=1.3, look=.8, wind=2., seed=7 + side), True


def bump():
    """She has struck something and flies on (ride_bump): jolted up and forward off the seat, shins in the air, head after, and down again hard."""
    T = 1.1; t = np.arange(round(T * FPS) + 1) / FPS; S = base(len(t)); end = K(t, (0, 1), (.85, 1), (T, 0)); seated(S, K(t, (0, 1), (.04, 1), (.18, .3), (.42, .5), (.9, 1))); j = follow(K(t, (0, 0), (.03, 0), (.14, 1, .5), (.24, .9), (.44, 0)), 30, .55) * end; add(S, j, pelvis=(.030, .150, .070), pp=11., pr=9., cp=5., cr=-10., shrug=14., slump=3., elbow_l=(-.45, .30, -.1), elbow_r=(.45, .30, -.1)); loose(S, np.clip(j * .9 - .08, 0, .8), late=.03, out=.06, up=.08, back=.06)
    add(S, follow(K(t, (0, 0), (.05, 0), (.20, 1, .5), (.30, .8), (.58, 0)), 20, .42) * end, hp=28., hr=13., hy=-9.); add(S, K(t, (0, 0), (.36, 0), (.52, 1), (.60, .9), (.98, 0)), pelvis=(0, -.012, -.010), slump=17., cp=9., hp=14., shrug=10.); return settle(S, 111), False


CLIPS = dict(dragon_ride=ride, dragon_lies_down=lies_down, dragon_gets_up=gets_up, dragon_wakes=wakes, dragon_takes_off=takes_off, dragon_land=land, dragon_land_beat=lambda: land(.75), dragon_get_off=get_off, dragon_get_off_right=lambda: get_off(1), dragon_climb=climb, dragon_climb_right=lambda: climb(1), dragon_hand=hand, dragon_hop_on=hop_on, dragon_sit=sit, dragon_lie=lie, dragon_low=low, dragon_roll_right=lambda: roll(1), dragon_roll_left=lambda: roll(-1), dragon_stop=stop, dragon_surge=surge, dragon_slip=slip, dragon_thrown=thrown,
             dragon_over_right=lambda: over(1), dragon_over_left=lambda: over(-1), dragon_go=go, dragon_brake=brake, dragon_pull=pull, dragon_lift=lift, dragon_lean_right=lambda: leaning(1), dragon_lean_left=lambda: leaning(-1), dragon_bump=bump)


def places(W):
    """-> joints in the seat's frame [picture, joint, 3], with the crown of the head and the tips of the fists behind them."""
    return W[:, :, :3, 3] + ORIGIN


if __name__ == '__main__':
    out, *names = sys.argv[1:]; os.makedirs(out, exist_ok=True); bins = names[:1] == ['bins']; names = names[bins:] or list(CLIPS); b = body()
    if bins: sys.path[:0] = [str(HERE.parent)]; import make_rider_pose as horse; from kfc import anim; default, parents, key = horse.skeleton(os.environ.get('KILN_GAME_DIR') or sys.exit(__doc__)); assert parents == b.par
    for n in names:
        S, loop = CLIPS[n](); rep = {}; W = solve(b, S, loop, rep); W = climbway.laid(W, 1 if n.endswith('_right') else -1, FPS, climbway.place if n.startswith('dragon_climb') else climbway.place_off) if n.startswith(('dragon_climb', 'dragon_get_off')) else W; assert not loop or np.abs(W[0] - W[-1]).max() < 1e-6, n; v = np.linalg.norm(np.diff(places(W), axis=0), axis=2).max() * FPS; np.savez(f'{out}/{n}.npz', W=W.astype('f4'), loop=loop); print('RIDER', n, round((len(W) - 1) / FPS, 2), 's', rep, 'fastest joint', round(v, 2), 'm/s')
        if bins:
            ones = [tuple(s) for s in default[2]]; fr = []
            for w in W: fr.append(([quat(w[i, :3, :3] if p < 0 else w[p, :3, :3].T @ w[i, :3, :3]).tolist() for i, p in enumerate(parents)], [(w[i, :3, 3] if p < 0 else w[p, :3, :3].T @ (w[i, :3, 3] - w[p, :3, 3])).tolist() for i, p in enumerate(parents)], ones))
            data = anim.build(anim.encode(fr, default, key, fps=FPS, loop=loop, rot_tol=.00007, pos_tol=.00004)); back = anim.parse(data); assert anim.build(back) == data and back.hierarchy_hash == key; mm = 0.
            for i in range(0, len(W), 5): q, t, _ = anim.sample_frame(back, float(i), default); _, P = b.fk([mat(V(x) / np.linalg.norm(x)) for x in q], V(t)); mm = max(mm, 1000 * np.abs(V(P) - W[i, :, :3, 3]).max())
            assert mm < .5, (n, mm); Path(f'{out}/clip_rider_{n}.bin').write_bytes(data); print('  BIN', len(data), 'bytes,', round(mm, 2), 'mm off')
