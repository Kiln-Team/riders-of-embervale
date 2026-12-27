# SPDX-License-Identifier: MIT
"""The finish, the player's part, and the spear: they come up to her head, step on her jaw and her cheek, and drive a barbed spear in behind her skull. finisher.py <folder with slain.npz> makes player.npz (W: picture, joint, 4 x 4, in `root` metres of the game, see finshow.py) and spear.npz (M: picture, 3, 4: the spear's own axes, tip at 0, shaft along +y). In player.npz too: way (picture: x, z, which way it looks), the place the clip is written against; art/dragon/finishers.py makes the game's files of both.

The feet stand on the ground, on her jaw or on her cheek, and go with what they stand on. The spear is a thing of its own: its tip has a way, from the blow on it stands in her neck, and both fists are put on the shaft. The pelvis has a way of its own; what the head under it does is added."""
import os, sys
from pathlib import Path
import numpy as np
HERE = Path(__file__).resolve().parent; sys.path[:] = [str(HERE.parent / 'anim'), str(HERE.parent)] + [p for p in sys.path if p != str(HERE)] + [str(HERE)]
from rider import Pose, LEG, ARM, turn, unit, frame, rmix, quat, mat
from tumble import Kt, step, body, wrist
for k in [k for k, v in sys.modules.items() if k.split('.')[0] in ('kit', 'rig', 'act') or str(getattr(v, '__file__', '') or '').startswith(str(HERE.parent / 'anim'))]: del sys.modules[k]      # the dragon has a rig.py of her own
sys.path[:] = [str(HERE)] + [p for p in sys.path if p not in (str(HERE.parent / 'anim'), str(HERE.parent), str(HERE))]
import finshow as f
from slain import MARKS as m, END
V = f.V; FPS = 60; SIDES = ((-1, 'l'), (1, 'r')); FIST = .088, .034; LONG, GRIP, SOLE = 2.10, 1.05, .035
UPON = dict(jaw='jaw', cheek='head', neck='neck_011')


def top(b, x, z, below=9.):
    """-> height and slope of her skin over a point of the ground, in one picture; below: nothing above that."""
    P, F = f.skin(b); t = P[F]; lo, hi = t.min(1), t.max(1); out = []
    for x_, z_ in ((x, z), (x - .06, z), (x + .06, z), (x, z - .06), (x, z + .06)):
        k = (lo[:, 0] <= x_) & (hi[:, 0] >= x_) & (lo[:, 2] <= z_) & (hi[:, 2] >= z_); p, q, r = t[k, 0], t[k, 1], t[k, 2]; d = (q[:, 2] - r[:, 2]) * (p[:, 0] - r[:, 0]) + (r[:, 0] - q[:, 0]) * (p[:, 2] - r[:, 2]); d = np.where(abs(d) < 1e-12, np.nan, d)
        u = ((q[:, 2] - r[:, 2]) * (x_ - r[:, 0]) + (r[:, 0] - q[:, 0]) * (z_ - r[:, 2])) / d; v = ((r[:, 2] - p[:, 2]) * (x_ - r[:, 0]) + (p[:, 0] - r[:, 0]) * (z_ - r[:, 2])) / d; w = 1 - u - v; y = (u * p[:, 1] + v * q[:, 1] + w * r[:, 1])[(u >= 0) & (v >= 0) & (w >= 0)]; y = y[y < below]; out.append(y.max() if len(y) else np.nan)
    n = V(-(out[2] - out[1]) / .12, 1, -(out[4] - out[3]) / .12); n = np.where(np.isnan(n), 0, n); return out[0], unit(n)


def carried(B, joint, i, p, R=None):
    """A place (and a turn) that belongs to a joint of hers from picture i on -> the same in every picture."""
    _, r, _, k = f.rig(); j = r.i(joint); A, a = B[:, j, :, :3] / k, B[:, j, :, 3]; g = A @ A[i].T; q = np.einsum('tab,b->ta', g, p - a[i]) + a; return q if R is None else (q, g @ R)


# ------------------------------------------------------------------------------------------------ the way of everything, in seconds and metres
W0, WAY = V(-3.62, 0, 5.08), unit(V(1.2, 0, .62)); on = lambda s, side=0.: tuple((W0 + WAY * s + np.cross(V(0, 1, 0), WAY) * side)[[0, 2]])
# a foot: it stands from .. to, on what, where (x, z of its ball), where it looks (degrees)
FEET = dict(
    r=[(-1, .10, 'ground', on(-.06, .143), 76), (.50, .92, 'ground', on(.54, .11), 70), (1.38, 2.68, 'ground', on(1.60, .12), 82), (m['onCheek'], 7.36, 'cheek', (-1.18, 5.78), 172), (7.88, 99, 'ground', (-2.14, 5.72), 94)],
    l=[(-1, .47, 'ground', on(-.04, -.176), 51), (.94, 2.12, 'ground', on(1.20, -.10), 58), (m['onJaw'], 3.14, 'jaw', (-1.45, 6.22), 98), (3.50, 6.92, 'cheek', (-.78, 5.38), 166), (7.32, 7.96, 'jaw', (-1.45, 6.18), 104), (8.34, 99, 'ground', (-2.10, 6.08), 78)])
KNEELS = 4.30, 4.47, 5.62, 6.12                                                                  # the right knee goes down with the blow and comes up again: from .. there .. up again .. stands
RISE = dict(ground=.10, jaw=.16, cheek=.17)                                                      # how far above the straight way a foot goes on its way there
PELVIS = [(0, *on(.02), .904), (.14, *on(.04), .895), (.32, *on(.18), .915), (.50, *on(.40), .885), (.72, *on(.72), .92), (.95, *on(1.02), .87), (1.18, *on(1.32), .92), (1.42, *on(1.49), .905), (1.9, *on(1.55), .93), (2.12, *on(1.60), .91), (2.38, -2.17, 5.83, .91), (2.62, -2.04, 5.90, .94), (2.78, -1.88, 6.00, 1.08), (2.95, -1.64, 6.06, 1.42), (3.08, -1.48, 6.02, 1.66),
          (3.28, -1.24, 5.86, 1.93), (3.52, -1.04, 5.68, 2.05), (3.80, -1.0, 5.67, 2.09), (4.20, -1.0, 5.71, 2.13), (4.30, -1.0, 5.64, 2.03), (4.38, -1.02, 5.59, 1.84), (4.46, -1.04, 5.58, 1.70), (4.60, -1.05, 5.60, 1.65), (5.1, -1.04, 5.60, 1.66), (5.6, -1.04, 5.59, 1.68), (5.9, -1.02, 5.55, 1.82), (6.25, -1.0, 5.56, 2.02), (6.5, -1.0, 5.57, 2.06), (6.90, -1.01, 5.60, 2.05), (7.12, -1.14, 5.76, 1.92), (7.32, -1.40, 5.98, 1.72),
          (7.56, -1.72, 5.99, 1.52), (7.74, -1.92, 5.92, 1.17), (7.90, -2.07, 5.85, .94), (8.05, -2.18, 5.84, .89), (8.34, -2.18, 5.88, .915), (END, -2.13, 5.89, .94)]
TRUNK = [(0, 63, 1, 0), (.25, 63, 6, 0), (1.0, 64, 6, 0), (1.5, 72, 3, 0), (2.1, 78, 3, 2), (2.45, 82, 8, 3), (2.62, 86, 14, 3), (2.85, 96, 21, 0), (3.08, 120, 18, -3), (3.30, 150, 9, -3), (3.52, 172, 3, 0), (3.95, 180, -5, 0), (4.20, 181, -8, 0), (4.32, 181, 8, 0), (4.44, 180, 28, 0), (4.62, 179, 32, 0), (5.2, 178, 27, 0), (5.7, 178, 26, 0), (6.05, 178, 16, 0), (6.45, 176, 2, 0), (6.90, 172, 3, 0), (7.12, 158, 10, -3), (7.34, 134, 16, -4), (7.60, 112, 15, -2), (7.9, 98, 12, 0), (8.3, 88, 5, 0), (END, 87, 3, 0)]          # yaw, pitch, roll of the pelvis
CHEST = [(0, 3, 0, 0), (1.5, 2, 0, 0), (2.2, 4, 0, 0), (2.62, 9, 4, 0), (3.0, 10, 8, 0), (3.52, 2, 5, 0), (3.95, -14, 18, 0), (4.20, -18, 21, 0), (4.31, 4, 19, -2), (4.42, 20, 18, -5), (4.62, 20, 20, -6), (5.2, 14, 18, -5), (5.9, 10, 8, 0), (6.5, -3, 5, 0), (7.1, 4, 0, 0), (7.5, 10, 0, 0), (8.0, 8, 0, 0), (END, 2, 0, 0)]          # against the pelvis: pitch, yaw, roll
SHRUG = [(0, 2), (3.3, 3), (3.95, 26), (4.2, 28), (4.4, 6), (4.6, 2), (END, 2)]; REACH = [(0, 4), (3.5, 10), (3.95, 20), (4.2, 22), (4.4, 32), (5.2, 22), (6.4, 6), (END, 4)]
SLUMP = [(0, 3), (2.6, 10), (3.5, 4), (3.95, 0), (4.2, 0), (4.45, 20), (5.2, 18), (6.3, 4), (END, 4)]
AT = V(-1.20, 0, 4.80); DEEP = .45                                                               # where the blow goes in, how deep
# the spear: its tip (x, height, z), and which way the shaft goes up from it
UP = [(0, .545, .80, .28), (1.0, .545, .80, .28), (1.38, .50, .85, .26), (1.62, .30, 1., .10), (1.9, .06, 1., -.02), (2.3, .04, 1., 0), (2.54, .05, 1., .04), (2.70, .10, .97, .22), (2.86, .20, .85, .45), (3.04, .20, .80, .55), (3.24, .08, .80, .58), (3.45, -.02, .83, .56), (3.62, -.08, .85, .52), (3.95, -.08, .8, .55), (4.21, -.08, .8, .58), (4.36, -.16, 1., .33)]
TIP = [(0, *on(-.58, .32), .02), (.2, *on(-.52, .32), .02), (.5, *on(-.20, .33), .02), (.95, *on(.44, .35), .02), (1.36, *on(.80, .38), .03), (1.62, *on(1.30, .46), .18), (1.84, *on(1.78, .43), .20), (1.96, *on(1.86, .40), -.05), (2.54, *on(1.86, .40), -.05)]
for t_, x_, y_, z_ in ((2.70, -1.60, 1.17, 5.60), (2.86, -1.44, 1.48, 5.54), (3.04, -1.38, 1.80, 5.38), (3.24, -1.34, 2.27, 5.24), (3.45, -1.28, 2.62, 5.24), (3.62, -1.26, 2.78, 5.28)): u_ = V(*next(q[1:] for q in UP if q[0] == t_)); u_ = unit(u_); TIP.append((t_, x_ - GRIP * u_[0], z_ - GRIP * u_[2], y_ - GRIP * u_[1]))      # while they step up the right fist has a way, and the tip follows from it
TIP += [(3.95, -1.14, 4.88, 2.01), (4.21, -1.13, 4.89, 2.08)]
HOLD_R = [(0, GRIP), (END, GRIP)]; HOLD_L = [(0, .76), (3.62, .76), (4.2, .78), (4.40, .92), (END, .92)]          # metres from the tip along the shaft
ON_R = lambda t: 1 - step(t, 5.64, 6.02); ON_L = lambda t: step(t, 3.36, 3.74) * (1 - step(t, 5.40, 5.92)); ON_KNEE = lambda t: step(t, 4.30, 4.46) * (1 - step(t, 5.6, 6.0))
FREE = dict(l=[(0, -.18, -.50, .10), (.42, -.18, -.48, .22), (.88, -.20, -.50, -.05), (1.3, -.19, -.49, .17), (1.5, -.20, -.51, .10), (2.1, -.22, -.50, .10), (2.42, -.26, -.48, .14), (2.66, -.34, -.38, .24), (3.0, -.40, -.30, .20), (3.25, -.27, -.36, .28), (3.45, -.17, -.24, .36), (3.6, -.1, -.05, .42), (5.4, -.12, -.40, .34), (6.0, -.22, -.50, .14), (6.9, -.22, -.50, .06), (7.3, -.42, -.32, .14), (7.8, -.34, -.38, .22), (8.4, -.20, -.50, .10), (END, -.20, -.50, .08)], r=[(0, .2, -.5, .1), (5.9, .16, -.42, .36), (6.35, .22, -.49, .14), (6.85, .21, -.50, .06), (7.25, .36, -.38, .18), (7.8, .32, -.40, .18), (8.3, .20, -.50, .11), (END, .20, -.50, .08)])
LOOKS = [(0, 'eye'), (2.15, 'eye'), (2.36, 'jaw'), (2.60, 'jaw'), (2.80, 'cheek'), (3.05, 'cheek'), (3.34, 'at'), (4.9, 'at'), (5.25, 'neck'), (6.1, 'back'), (6.55, 'back'), (6.95, 'eye'), (7.1, 'jaw'), (7.45, 'ground'), (7.8, 'ground'), (8.15, 'eye'), (END, 'eye')]


def yaws(d): return np.eye(3) if d is None else turn(0, d, 0)


def lies(n, yaw):
    """A foot that looks along yaw and lies on a slope: its axes."""
    z = turn(0, yaw, 0) @ V(0, 0, 1); z = unit(z - n * (z @ n)); return np.column_stack([np.cross(n, z), n, z])


def ways(B):
    """Everything that is worked out before the body is solved."""
    n = len(B); t = np.arange(n) / FPS; S = dict(t=t); pic = lambda s: int(np.clip(round(s * FPS), 0, n - 1)); S['ref'] = pic(m['stands'])
    for x, plants in FEET.items():
        P, D, lift, held, fl = np.zeros((n, 3)), np.zeros((n, 3, 3)), np.zeros(n), np.zeros(n), np.zeros(n); at = []
        for a, b, what, (px, pz), yaw in plants:
            i = pic((max(a, 0) + min(b, END)) / 2 if what == 'ground' else a)
            if what == 'ground': at.append((np.tile(V(px, SOLE, pz), (n, 1)), np.tile(lies(V(0, 1, 0), yaw), (n, 1, 1))))
            else: y, nn = top(B[i], px, pz, 1.6); g = np.hypot(nn[0], nn[2]); k_ = min(1., .22 / max(g, 1e-6)); nn = unit(V(nn[0] * k_, 1 - .5 * (g * k_) ** 2, nn[2] * k_)); at.append(carried(B, UPON[what], i, V(px, y, pz) + nn * SOLE, lies(nn, yaw))); S.setdefault('said', []).append((x, what, round(float(y), 3), nn.round(2).tolist()))
        for k, (a, b, what, _, _) in enumerate(plants):
            w = (t >= a) & (t <= b); P[w], D[w], held[w] = at[k][0][w], at[k][1][w], 1
            if k + 1 < len(plants):
                a2, w2 = plants[k + 1][0], plants[k + 1][2]
                for i in np.where((t > b) & (t < a2))[0]:
                    u = (t[i] - b) / (a2 - b); p, q = at[k][0][i], at[k + 1][0][i]; h = q[1] - p[1]; go = step(u, *((0., .98) if h > .2 else (.0, .92) if h < -.2 else (.02, .98))); up = Kt(np.array([u]), (0, 0), (.30, .16), (.52, .55), (.76, 1.0), (1, 1), soft=0)[0] if h > .2 else step(u, *((.14, .82) if h < -.2 else (0., 1.)))
                    P[i] = p + (q - p) * go; P[i, 1] = p[1] + h * up + RISE[w2] * (np.sin(np.pi * u) ** 1.2 if abs(h) < .2 else .55 * np.sin(np.pi * np.clip((u - .3) / .7, 0, 1)) ** 1.5 if h > .2 else .55 * np.sin(np.pi * u) ** 1.2); D[i] = rmix(at[k][1][i], at[k + 1][1][i], step(u, .05, .95)); fl[i] = np.sin(np.pi * u)
        # the heel: it comes up before the foot goes, the toes hang on the way, and on flat ground the heel comes down first
        for k, (a, b, what, _, _) in enumerate(plants[:-1]):
            a2, w2 = plants[k + 1][0], plants[k + 1][2]; flat = what == w2 == 'ground'; e = .20 if flat else .16; lift += Kt(t, (-1, 0), (b - e, 0), (b + .03, 30 if flat else 26), (b + (a2 - b) * .5, 16 if flat else 14), (a2 - .03, -14 if flat else 4), (a2 + .07, 0), (99, 0), soft=1.0)
        if x == 'r': a, b, c, d = KNEELS; k = step(t, a, b) * (1 - step(t, c, d)); lift = lift * (1 - k) + 64 * k; S['kneels'] = k
        g = np.exp(-.5 * (np.arange(-9, 10) / 2.6) ** 2); held = np.convolve(np.pad(held, 9, 'edge'), g / g.sum(), 'valid'); S['toe_' + x], S['D_' + x], S['heel_' + x], S['held_' + x] = P, D, lift, held
    ride = carried(B, 'head', S['ref'], V(-.99, 1.25, 5.55)); S['ride'] = ride - ride[S['ref']]; w = step(t, 2.7, 3.2) * (1 - step(t, 7.2, 7.7))
    xzy = Kt(t, *PELVIS, soft=2.2); S['pelvis'] = np.c_[xzy[:, 0], xzy[:, 2], xzy[:, 1]] + S['ride'] * w[:, None]
    S['trunk'] = Kt(t, *TRUNK); S['chest'] = Kt(t, *CHEST); S['shrug'], S['reach'], S['slump'] = Kt(t, *SHRUG), Kt(t, *REACH), Kt(t, *SLUMP)
    # breathing: slow at the wall of her head, held under the raised spear, heavy after the blow
    deep = Kt(t, (0, .8), (2, 1.), (3.6, .8), (3.95, 0), (4.5, 0), (4.9, 2.6), (6.2, 2.4), (8.6, 1.4)); S['chest'][:, 0] -= deep * np.sin(2 * np.pi * np.cumsum(Kt(t, (0, .45), (4.5, .5), (4.8, .75), (END, .55))) / FPS)
    # the spear: a way of its own until the blow, in her neck from there on
    h = pic(m['home']); y0, _ = top(B[pic(m['blow'])], AT[0], AT[2], 1.6); S['skin'] = y0; tip, up = Kt(t, *TIP, soft=1.6), Kt(t, *UP, soft=2.); tip = np.c_[tip[:, 0], tip[:, 2], tip[:, 1]]; up = np.array([unit(q) for q in up])
    spot = carried(B, UPON['neck'], pic(m['blow']), V(AT[0], y0, AT[2])); tip += (spot - spot[pic(m['stands'])]) * step(t, 3.2, 3.6)[:, None]
    a, b = 4.21, m['home']; u = np.clip((t - a) / (b - a), 0, 1) ** 2.2; i0 = pic(a); goal = V(AT[0], y0, AT[2]) - up[h] * DEEP; mid = tip[i0]; tip = np.where((t >= a)[:, None], mid + (goal - mid) * u[:, None], tip)
    M = np.zeros((n, 3, 4))
    for i in range(n):
        d = up[i]; z = unit(np.cross(V(1, 0, 0), d)); M[i, :, :3] = np.column_stack([np.cross(d, z), d, z]); M[i, :, 3] = tip[i]
    p, R = carried(B, UPON['neck'], h, M[h, :, 3], M[h, :, :3]); M[h:, :, :3], M[h:, :, 3] = R[h:], p[h:]; S['spear'] = M
    for x, k in (('l', HOLD_L), ('r', HOLD_R)): S['grip_' + x] = M[:, :, 3] + M[:, :, 1] * Kt(t, *k)[:, None]; S['free_' + x] = Kt(t, *FREE[x], soft=3.)
    S['knee'] = carried(B, 'head', h, V(-1.24, top(B[h], -1.24, 5.40, 1.6)[0] + .07, 5.40)); S['tilt'] = Kt(t, (0, 0), (2.7, 0), (3.0, 6), (3.6, 4), (4.2, 5), (4.42, 13), (5.3, 10), (6.0, 0), (END, 0)); S['splay'] = Kt(t, (0, .10), (2.2, .16), (2.6, .30), (3.6, .22), (4.4, .30), (5.6, .30), (6.2, .18), (7.3, .30), (8.2, .14), (END, .14)); S['leans'] = step(t, 5.42, 5.94) * (1 - step(t, 6.14, 6.60)); S['on_l'], S['on_r'], S['press'] = ON_L(t), ON_R(t), ON_KNEE(t)
    T = dict(eye=f.spot(B, 'eye_L'), jaw=S['toe_l'], cheek=ride, at=spot, neck=carried(B, 'neck_008', h, V(-.83, 1.0, 3.8)), back=carried(B, 'spine_006' if 'spine_006' in f.rig()[1].names else 'neck_005', h, V(-.3, 1.9, 1.2)), ground=np.tile(V(-2.1, 0, 5.9), (n, 1)))
    k = np.array([q[0] for q in LOOKS]); look = np.zeros((n, 3))
    for i in range(n): j = int(np.clip(np.searchsorted(k, t[i], 'right') - 1, 0, len(k) - 2)); a_, b_ = LOOKS[j], LOOKS[j + 1]; w = float(step(t[i], a_[0], b_[0])); look[i] = T[a_[1]][i] * (1 - w) + T[b_[1]][i] * w
    S['look'] = look; return S


def solve(b, S):
    n = len(S['t']); S['short'] = np.zeros((n, 3)); out = np.zeros((n, b.n, 4, 4)); out[:, :, 3, 3] = 1; W = {k: np.zeros(n) for k in ('leg_l', 'leg_r', 'arm_l', 'arm_r', 'off_l', 'off_r', 'bend_l', 'bend_r', 'neck')}; roll = dict(l=0., r=0.); hy = None; heads = []
    face = []
    for i in range(n):                                                                               # where the head turns to: first alone, so that it can be made smooth
        ya, pi, ro = S['trunk'][i]; Dp = turn(pi, ya, ro); c = S['chest'][i]; Dc = Dp @ turn(*c); eye = S['pelvis'][i] + Dc @ V(0, .72, .08); d = Dc.T @ (S['look'][i] - eye); y = np.degrees(np.arctan2(d[0], d[2])); y = y if hy is None else hy + (y - hy + 180) % 360 - 180; hy = y; p = -np.degrees(np.arctan2(d[1], np.hypot(d[0], d[2]))); face.append((np.clip(y, -62, 62), np.clip(p, -45, 52)))
    face = np.array(face); g = np.exp(-.5 * (np.arange(-18, 19) / 5.) ** 2); g /= g.sum(); face = np.stack([np.convolve(np.pad(face[:, k], 18, 'edge'), g, 'valid') for k in (0, 1)], 1)
    for i in range(n):
        ya, pi, ro = S['trunk'][i]; Dp = turn(pi, ya, ro); Dc = Dp @ turn(*S['chest'][i]); Dh = Dc @ turn(face[i, 1], face[i, 0], S['tilt'][i]); p = Pose(b, (0, 0, 0)); p.trunk(S['pelvis'][i], Dp, Dc, Dh, S['slump'][i], 0.)
        for s, x in SIDES:
            D = S['D_' + x][i]; ahead = unit(D[:, 2] * (1, 0, 1) * .6 + (turn(0, ya, 0) @ V(s * S['splay'][i], 0, 1)) * .8); hip = p.P[1] + p.W[1] @ b.t[LEG[s][0]]; pole = np.cross(unit(S['toe_' + x][i] - hip + V(0, .1, 0)), np.cross(V(0, 1, 0), ahead)); r = p.leg(s, S['toe_' + x][i], pole, yaw=0., heel=-S['heel_' + x][i], D=D, out=ahead, hinge=1.); W['leg_' + x][i] = r[0]
            if s > 0 and S['kneels'][i] > 0: k = S['kneels'][i]; hip = p.P[LEG[s][0]]; r = p.leg(s, S['toe_' + x][i], unit(unit(pole) * (1 - k) + unit(S['knee'][i] - hip) * k), yaw=0., heel=-S['heel_' + x][i], D=D, out=ahead, hinge=1.)
            to = LEG[s][3]; p.set(to, rmix(p.W[to], D @ b.W[to], S['held_' + x][i]))
        for s, x in SIDES:
            w = S['on_' + x][i]; p.shoulder(s, Dc, droop=2., reach=S['reach'][i], up=S['shrug'][i]); sh = np.array(p.P[ARM[s][1]]); UP_ = S['spear'][i][:, 1]; horn = S['grip_' + x][i]; high = float(np.clip((horn - sh)[1] / .45, 0, 1)) * w
            press = S['press'][i]; pole = unit(Dc @ ((V(s * .55, -.55, -.55) * (1 - press) + V(s * .95, -.15, -.35) * press) * (1 - high) + V(s * 1.0, -.25, .15) * high)); fp = S['free_' + x][i]; T = sh + Dc @ fp; along = unit(Dc @ unit(fp * (1, 1, .7))); H = free = frame(along, unit(Dc @ V(s * .9, .15, -.25))); ex = unit(horn - sh); lean = S['leans'][i] if s < 0 else 0.
            for _ in range(4 if w > 0 else 0):
                ex = unit(ex - UP_ * (ex @ UP_)); ez = np.cross(ex, -s * UP_); Wr = horn - FIST[0] * ex + FIST[1] * ez; H = rmix(free, np.column_stack([ex, np.cross(ez, ex), ez]), w); t_ = T + (Wr - T) * w + Dc @ V(0, 0, .10) * np.sin(np.pi * w)
                q = p.arm(s, t_, pole, H[:, 0], H[:, 2]); fore = unit(p.P[ARM[s][5]] - p.P[ARM[s][3]]); ex = fore * .8 + ex * .2
            if lean > 0 and w < 1:                                                                   # the left hand on the left knee, pushing
                kn, hi = p.P[LEG[s][1]], p.P[LEG[s][0]]; th = unit(kn - hi); fr = p.W[LEG[s][0]][:, 2]; fr = unit(fr - th * (fr @ th)); on_ = unit(th * .75 - Dc[:, 0] * s * .65); on_ = unit(on_ - fr * (on_ @ fr)); goal = kn - th * .05 + fr * .095 - on_ * .085; v = lean * (1 - w); T = T + (goal - T) * v; H = rmix(H, np.column_stack([on_, np.cross(fr, on_), fr]), v); pole = unit(pole * (1 - v) + unit(Dc @ V(s * 1., .1, -.35)) * v)
                if w > 0: q = p.arm(s, t_ + (T - t_) * v, pole, H[:, 0], H[:, 2]); fore = unit(p.P[ARM[s][5]] - p.P[ARM[s][3]])
            if w <= 0: q = p.arm(s, T, pole, H[:, 0], H[:, 2]); fore = unit(p.P[ARM[s][5]] - p.P[ARM[s][3]])
            roll[x] = wrist(p, s, H, roll[x]); W.setdefault('roll_' + x, np.zeros(n))[i] = roll[x]; p.fingers(s, .42 + .58 * float(step(w, .45, 1.)), .4 + .6 * w); W['arm_' + x][i] = q[0]; d = horn - FIST[0] * H[:, 0] + FIST[1] * H[:, 2] - sh; L = np.linalg.norm(d); S['short'][i] += d / L * max(0., L - .965 * b.reach(s)) * w; W['off_' + x][i] = q[1] if w > .99 else 0; W['bend_' + x][i] = np.degrees(np.arccos(np.clip(fore @ H[:, 0], -1, 1)))
        R_, P_ = b.fk(p.L, p.t); out[i, :, :3, :3] = np.array(R_); out[i, :, :3, 3] = np.array(P_)
    S['worst'] = W; return out


def eyes(B, X):
    """Her eyes find whoever comes, stay on their face, and lose them after the blow. -> her bones with both eyes turned; an eye turns 34 degrees in the head and no further. X: the player's joints."""
    _, r, Z, k = f.rig(); B = B.copy(); n = min(len(B), len(X)); t = np.arange(len(B)) / FPS; w = Kt(t, (0, 0), (.86, 0), (1.0, 1), (4.40, 1), (4.75, .2), (5.3, 0), (END, 0), soft=1.); face = X[np.minimum(np.arange(len(B)), n - 1), 17, :3, 3] + (0, .06, 0); said = []
    wide = Kt(t, (0, 0), (.48, 0), (.80, 1), (1.20, .75), (2.3, .75), (2.7, .3), (3.7, 1), (4.36, 1), (4.46, 0), (4.62, 1), (5.4, .4), (5.9, 0), (END, 0), soft=1.)      # the lids go wider open than her clips have them
    for e, a in (('eyelid_upper_', -20.), ('eyelid_lower_', 26.)):
        for x in 'LR':
            i = r.i(e + x); q = r.head[i] * Z
            for j in np.flatnonzero(wide > 1e-3): c_, s_ = np.cos(np.radians(a * wide[j])), np.sin(np.radians(a * wide[j])); R = np.array(((1, 0, 0), (0, c_, -s_), (0, s_, c_))); B[j, i, :, 3] += B[j, i, :, :3] @ (q - R @ q); B[j, i, :, :3] = B[j, i, :, :3] @ R
    for e, s in (('eye_L', 1), ('eye_R', -1)):
        i = r.i(e); o = f.EYE * (s, 1, 1); o = o / np.linalg.norm(o); c = f.spot(B, e); q = r.head[i] * Z
        for j in range(len(B)):
            a = unit(B[j, i, :, :3] @ o); d = unit(face[j] - c[j]); g = np.degrees(np.arccos(np.clip(a @ d, -1, 1))); said.append(g) if s > 0 else None; v = np.radians(min(g, 34.) * w[j]); x = np.cross(a, d); L = np.linalg.norm(x)
            if v < 1e-4 or L < 1e-6: continue
            x /= L; K = np.array(((0, -x[2], x[1]), (x[2], 0, -x[0]), (-x[1], x[0], 0))); R = np.eye(3) + np.sin(v) * K + (1 - np.cos(v)) * K @ K; B[j, i, :, :3] = R @ B[j, i, :, :3]; B[j, i, :, 3] = c[j] - B[j, i, :, :3] @ q
    return B, np.array(said)


def bake(folder, X):
    """What `eyes` does, into the clip itself: the turns and places of her two eyes and four lids under the head. A clip that has it says so (`eyes`), and `seen` leaves it alone."""
    z = dict(np.load(f'{folder}/slain.npz')); play, r, Z, k = f.rig(); new, _ = eyes(f.bones(z['Q'], z['X']), X); M = np.zeros((*new.shape[:2], 4, 4)); M[..., :3, :3] = f.FLIP @ new[..., :3] / k; M[..., :3, 3] = new[..., 3] @ f.FLIP / k; M[..., 3, 3] = 1; W = np.einsum('tjab,jbc->tjac', M, play.G)
    import build
    for n in ('eye_L', 'eye_R', *(f'eyelid_{a}_{b}' for a in ('upper', 'lower') for b in 'LR')):
        i = r.i(n); L = np.linalg.inv(W[:, r.parent[i]]) @ W[:, i]; q = np.array([build.quat(x) for x in L[:, :3, :3]]); assert i not in r.parent, n; q *= np.where((q * z['Q'][:, i]).sum(1, keepdims=True) < 0, -1, 1); z['Q'][:, i] = q; z['X'][:, i] = L[:, :3, 3]
    back = f.bones(z['Q'], z['X']); print('  the eyes in the clip: off by at most', round(float(np.abs(back - new)[..., 3].max()) * 1000, 3), 'mm and', round(float(np.abs(back - new)[..., :3].max()), 5)); np.savez(f'{folder}/slain.npz', **z, eyes=np.array(1))


def seen(folder):
    """Her bones in the finish, her eyes on the player."""
    z = np.load(f'{folder}/slain.npz'); B = f.bones(z['Q'], z['X']); return B if 'eyes' in z.files else eyes(B, np.load(f'{folder}/player.npz')['W'].astype(float))[0]


# ------------------------------------------------------------------------------------------------ the spear itself, for the grey film
def spear():
    """-> corners (tip at 0, shaft up +y), triangles, colours: an iron head with three pairs of barbs, a thick shaft, rope round it where the hands go, a shoe at the end"""
    P, F, C, n = [], [], [], [0]
    def ring(rs, col, k=10):
        for y, rx, rz in rs: w = np.arange(k) * 2 * np.pi / k; P.append(np.c_[rx * np.cos(w), np.full(k, y), rz * np.sin(w)])
        q = np.array([[i * k + j, i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k, (i + 1) * k + j] for i in range(len(rs) - 1) for j in range(k)]) + n[0]; F.append(q[:, [0, 2, 1]]); F.append(q[:, [0, 3, 2]]); C.extend([col] * (2 * len(q))); n[0] += len(rs) * k
    iron, wood, rope = (.20, .20, .22), (.24, .15, .08), (.46, .36, .22)
    ring([(0, .001, .001), (.05, .020, .010), (.16, .052, .017), (.24, .034, .020), (.30, .022, .022), (.52, .028, .028), (.53, .034, .034), (.56, .034, .034), (.57, .024, .024)], iron)
    for y, l in ((.26, .11), (.37, .10)):
        for a in ((1, 0), (-1, 0), (0, 1), (0, -1)) if y > .3 else ((1, 0), (-1, 0)):
            d = V(a[0], 0, a[1]); s = V(-a[1], 0, a[0]); base = [d * .015 + s * .012 + V(0, y - .03, 0), d * .015 - s * .012 + V(0, y - .03, 0), d * .02 + V(0, y + .035, 0), d * .078 + V(0, y + l, 0)]; P.append(np.array(base)); F.append(np.array(((0, 1, 3), (1, 2, 3), (2, 0, 3), (0, 2, 1), (1, 0, 3), (2, 1, 3), (0, 2, 3))) + n[0]); C.extend([iron] * 7); n[0] += 4
    ring([(.55, .021, .021), (1.2, .024, .024), (2.04, .021, .021)], wood)
    for a, z in ((.70, .86), (.97, 1.14), (1.44, 1.60)): ring([(a, .022, .022)] + [(a + (z - a) * i / 14, .028 + .004 * (i % 2), .028 + .004 * (i % 2)) for i in range(1, 14)] + [(z, .022, .022)], rope)
    ring([(2.02, .022, .022), (2.03, .030, .030), (2.08, .031, .031), (LONG, .018, .018), (LONG + .001, .001, .001)], iron); return np.concatenate(P), np.concatenate(F), np.array(C, 'f4')


def item(M):
    P, F, C = spear(); return P, np.zeros(len(P), int), None, F, C, np.asarray(M)[:, None]


# ------------------------------------------------------------------------------------------------ the place the clip is written against
START, STOP, STANDS = (-3.62, 5.08, 63.), (-2.13, 5.89, 87.), 2.1


def run(t, a, b, up, down):
    """MountTimes.Run: from 0 to 1 between a and b, with that long a start and stop."""
    L = b - a; t = np.asarray(t, float) - a; k = min(1., L / (up + down)); up, down = up * k, down * k; v = 1 / (L - (up + down) / 2); return np.where(t <= 0, 0., np.where(t >= L, 1., np.where(t < up, v * t * t / (2 * up), np.where(t > L - down, 1 - v * (L - t) ** 2 / (2 * down), v * (t - up / 2)))))


def way(t):
    """Where their place is on her, level: x, z, which way it looks. It goes with their hips and is still from STANDS on."""
    k = [q for q in PELVIS if q[0] <= 1.95]; a, b = V(START[0], START[1]), V(STOP[0], STOP[1]); d = b - a; L = np.linalg.norm(d); s = np.array([(V(q[1], q[2]) - a) @ d / L ** 2 for q in k]); s = np.clip((s - s[0]) / (s[-1] - s[0]), 0, 1); u = np.clip(Kt(t, *[(q[0], x) for q, x in zip(k, s)], (STANDS, 1), (99, 1), soft=3.), 0, 1); return np.c_[a + d * u[:, None], START[2] + (STOP[2] - START[2]) * u]


def main(folder):
    B = f.clip('slain', folder); b = body(); S = ways(B); W = solve(b, S)
    for _ in range(6): g = np.exp(-.5 * (np.arange(-24, 25) / 3.) ** 2); g /= g.sum(); S['pelvis'] = S['pelvis'] + 1.25 * np.stack([np.convolve(np.pad(S['short'][:, k], 24, 'edge'), g, 'valid') for k in range(3)], 1); W = solve(b, S)      # a hand that doesn't reach takes the body along
    np.savez_compressed(f'{folder}/player.npz', W=W.astype('f4'), way=way(np.arange(len(W)) / FPS), end=END); np.savez_compressed(f'{folder}/spear.npz', M=S['spear'].astype('f4')); X = S['worst']; t = S['t']; 'eyes' in np.load(f'{folder}/slain.npz').files or bake(folder, W); print('stands on', S['said'], 'skin at the blow', round(float(S['skin']), 3))
    for k, v in X.items(): i = int(np.argmax(v)); print(f'  {k}: {v[i]:.3f} at {t[i]:.2f}')
    for q in (4.5, 5.0, 5.5): i = int(q * FPS); k = W[i, LEG[1][1], :3, 3]; print(f'  the right knee at {q}: {k.round(2).tolist()}, her skin under it {top(B[i], k[0], k[2], 1.6)[0]:.2f}')
    for x in 'lr': w = X['leg_' + x] > .986; print('  leg', x, 'too short', t[w].round(2)[[0, -1]].tolist() if w.any() else '-', int(w.sum()))
    v = np.linalg.norm(np.diff(W[:, :, :3, 3], axis=0), axis=2) * FPS; R = np.einsum('tjba,tjbc->tjac', W[:-1, :, :3, :3], W[1:, :, :3, :3]); a = np.degrees(np.arccos(np.clip((np.trace(R, axis1=2, axis2=3) - 1) / 2, -1, 1))); jump = np.abs(np.diff(a, axis=0)); q = np.unravel_index(np.argsort(-jump, axis=None)[:400], jump.shape); seen = []
    for i, j in zip(*q):
        if all(abs(i - k) > 8 or j != l for k, l, _ in seen): seen.append((i, j, jump[i, j]))
    for s, x in SIDES: d = np.linalg.norm(W[:, LEG[s][2], :3, 3] - W[:, LEG[s][0], :3, 3], axis=1); i = int(d.argmin()); print(f'  the {x} ankle and its hip: {d[i]:.2f} m at {t[i]:.2f}')
    a = S['spear'][:, :, 3]; u = S['spear'][:, :, 1]; h_ = int(m['home'] * FPS)
    for who, j, q, r in (('head', 17, (0, .09, .01), .15), ('chest', 15, (0, .0, .0), .19), ('belly', 12, (0, 0, 0), .16)): c = np.einsum('tab,b->ta', W[:, j, :3, :3], b.W[j].T @ V(*q)) + W[:, j, :3, 3]; k = np.clip(np.sum((c - a) * u, 1), 0, LONG); d = np.linalg.norm(c - a - u * k[:, None], axis=1); i = int(d.argmin()); print(f'  the shaft and the {who}: {d[i]:.2f} m at {t[i]:.2f}, inside it {t[d < r].round(2)[[0, -1]].tolist() if (d < r).any() else "never"}')
    print('  hardest changes of turning (deg a picture):', [(round(float(i / FPS), 2), int(j), round(float(d), 1)) for i, j, d in seen[:10]]); return W, S


if __name__ == '__main__': main(sys.argv[1])
