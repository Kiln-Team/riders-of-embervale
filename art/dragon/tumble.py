# SPDX-License-Identifier: MIT
"""A player whom her blow throws: how the body flies, hits the ground and gets up again. All of it by our own numbers, on the player's skeleton.

  python3 tumble.py <folder> [names]         the clips as <folder>/<name>.npz (W: picture, joint, 4 x 4, against the player's own origin)
  python3 tumble.py <folder> bins [names]    the same as clip_rider_thrown_<name>.bin (as riding.py: needs KILN_CANDIDATE_ROOT and KILN_GAME_DIR, which is only read)

Game space: x right, y up, z ahead, metres, degrees. The player's own place (0, 0, 0) is where the game has them: it flies the way of the throw and stands on the ground after it. The body does the rest around it.
How the trunk lies: `head` (which way the crown points when it lies on its back, 0 = backwards), `tilt` (0 upright, -90 on the back, 90 on the face, on and on in a roll), `twist` about its own length, `lean` to the left.
Hands and feet hang on springs: they lag behind the push, trail, and strike the ground after the body has. Where one stands on the ground it stands still."""
from multiprocessing import Pool
import os, sys
from pathlib import Path
import numpy as np
HERE = Path(__file__).resolve().parent; sys.path[:0] = [str(HERE.parent / 'anim'), str(HERE.parent)]
from rider import Pose, Body, LEG, ARM, turn, unit, frame, mat, quat, rmix, Rx
FPS = 60; SUB = 4; V = lambda *a: np.array(a, float); REST = os.environ.get('WARHORSE_REST', 'out/pegasus/work/rider/rest.npz')
SIDES = ((-1, 'l'), (1, 'r'))


def body():
    z = np.load(REST); W, P, par = z['W'], z['P'], [int(x) for x in z['par']]
    L = [W[i] if p < 0 else W[p].T @ W[i] for i, p in enumerate(par)]; t = [P[i] if p < 0 else W[p].T @ (P[i] - P[p]) for i, p in enumerate(par)]
    return Body([quat(m) for m in L], np.array(t, float), par)


def Kt(t, *k, soft=2.0):
    """A curve through (second, value ...) that runs on through its keys instead of stopping at each, and has no corner."""
    if len(k) == 1: return np.tile(np.array(k[0][1:], float), (len(t), 1)).squeeze()
    x = np.array([q[0] for q in k], float); out = []
    for c in range(1, len(k[0])):
        y = np.array([q[c] for q in k], float); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
        for i in range(1, len(x) - 1):
            if d[i - 1] * d[i] > 0: a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; m[i] = (a + b) / (a / d[i - 1] + b / d[i])
        i = np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(h) - 1); u = np.clip((t - x[i]) / h[i], 0, 1)
        v = y[i] * (1 + 2 * u) * (1 - u) ** 2 + m[i] * h[i] * u * (1 - u) ** 2 + y[i + 1] * u * u * (3 - 2 * u) + m[i + 1] * h[i] * u * u * (u - 1)
        if soft: g = np.exp(-.5 * (np.arange(-9, 10) / soft) ** 2); v = np.convolve(np.pad(v, 9, 'edge'), g / g.sum(), 'valid')
        out.append(v)
    return out[0] if len(out) == 1 else np.stack(out, 1)


def step(t, a, b):
    u = np.clip((t - a) / max(b - a, 1e-9), 0, 1); return u * u * u * (10 + u * (-15 + 6 * u))


# ---------------------------------------------------------------------------------------------------------------- the body under a movement
# Where the trunk touches: joint, place from it (at rest, against the player's origin), radius. A plate armour's worth over the skin.
TRUNK = [(1, (-.09, .955, -.03), .125), (1, (.09, .955, -.03), .125), (12, (0, 1.12, -.02), .125), (15, (-.13, 1.36, -.045), .125), (15, (.13, 1.36, -.045), .125), (15, (0, 1.26, -.02), .135), (17, (0, 1.74, -.01), .115), (40, (-.183, 1.437, -.074), .075), (70, (.183, 1.437, -.074), .075),
         (15, (-.08, 1.33, .035), .10), (15, (.08, 1.33, .035), .10), (12, (0, 1.10, .02), .11), (17, (0, 1.69, .055), .075)]


def above(a, c, pole, l1, l2, floor):
    """The way a knee or an elbow points, turned about the line from the hip to the ankle until it is out of the ground."""
    d = c - a; L = min(np.linalg.norm(d), .985 * (l1 + l2)); u = unit(d); m = unit(pole - u * (pole @ u)); e = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L); r = l1 * np.sqrt(max(0., 1 - e * e)); y = a[1] + u[1] * l1 * e
    if y + r * m[1] >= floor or r < 1e-4: return m
    q = V(0, 1, 0) - u * u[1]; f = np.linalg.norm(q)
    if f < 1e-4: return m
    q /= f; side = m - q * (m @ q); side = unit(side) if np.linalg.norm(side) > 1e-6 else np.cross(u, q); c = np.clip((floor - y) / (r * q[1]), -1, 1); return q * c + side * np.sqrt(1 - c * c)


def steady(a, c, pole, soft, full):
    """Knees and elbows turn about the line from the hip to the ankle without a jump: the angle is counted along the way, and where the limb is stretched or lies along its pole, its neighbours in time say where it looks."""
    n = len(a); u = np.array([unit(q) for q in c - a]); m = pole - u * np.sum(pole * u, 1)[:, None]; f = np.linalg.norm(m, axis=1); sure = (f / np.maximum(np.linalg.norm(pole, axis=1), 1e-9)) ** 2 * np.clip(1 - np.linalg.norm(c - a, axis=1) / full, .02, 1) + 1e-4
    e = np.cross(u[0], V(0, 1, 0) if abs(u[0][1]) < .9 else V(1, 0, 0)); e = unit(e); E = [e]
    for i in range(1, n):                                                                          # a line across the limb that is carried along without turning about it
        k = np.cross(u[i - 1], u[i]); c_ = float(u[i - 1] @ u[i]); e = e + np.cross(k, e) + np.cross(k, np.cross(k, e)) / max(1 + c_, 1e-3); e = unit(e - u[i] * (e @ u[i])); E.append(e)
    E = np.array(E); F = np.cross(u, E); w = np.arctan2(np.sum(m * F, 1), np.sum(m * E, 1)); last = w[int(np.argmax(sure))]; k0 = int(np.argmax(sure))
    for r in (range(k0, n), range(k0, -1, -1)):
        x = last
        for i in r:
            g = w[i] + np.round((x - w[i]) / (2 * np.pi)) * 2 * np.pi; w[i] = g; x = x + (g - x) * min(1., sure[i] * 12)      # the turn it takes is the short one from where it was surely
    r = int(np.ceil(soft * 3)); g = np.exp(-.5 * (np.arange(-r, r + 1) / soft) ** 2); W_ = np.convolve(np.pad(sure, r, 'edge'), g, 'valid'); w = np.convolve(np.pad(w * sure, r, 'edge'), g, 'valid') / W_
    return E * np.cos(w)[:, None] + F * np.sin(w)[:, None]


def solve(b, S):
    """-> W [picture, joint, 4, 4]. S: t, pelvis, head/tilt/twist/lean, chest and neck (pitch, yaw, roll against the part below), slump, shrug, reach, rests (how much the trunk is held down on the ground), and for hands and feet:
    hang (from the shoulder in the chest's frame, from the hip in the pelvis's), holds (0 .. 1: it stands on `at`), at, pole, k (spring), and for a foot flat (degrees it looks aside, heel up)."""
    t = S['t']; n = len(t); out = np.zeros((n, b.n, 4, 4)); out[:, :, 3, 3] = 1; Dp, Dc, Dh = [], [], []
    for i in range(n):
        a = turn(0, S['head'][i], 0) @ turn(S['tilt'][i], 0, 0) @ turn(0, S['twist'][i], 0) @ turn(S['fold'][i], 0, S['lean'][i]); c = a @ turn(*S['chest'][i]); Dp.append(a); Dc.append(c); Dh.append(c @ turn(*S['neck'][i]))
    pel = S['pelvis'].copy(); T_ = [(j, b.W[j].T @ (V(*p) - b.P[j]), r) for j, p, r in TRUNK]

    def trunk(i, at):
        p = Pose(b, (0, 0, 0)); p.trunk(at, Dp[i], Dc[i], Dh[i], S['slump'][i], S['arch'][i])
        for s, x in SIDES: p.shoulder(s, Dc[i], droop=2., reach=S['reach'][i], up=S['shrug'][i])
        return p
    lows = np.array([min(p.P[j][1] + p.W[j][1] @ q - r for j, q, r in T_) for p in (trunk(i, pel[i]) for i in range(n))]); S['low'] = lows
    pel[:, 1] += np.where(lows < 0, -lows, -lows * S['rests'])                                        # never into the ground; and on it where it rests
    g = np.exp(-.5 * (np.arange(-6, 7) / 1.3) ** 2); g /= g.sum(); y = np.convolve(np.pad(pel[:, 1], 6, 'edge'), g, 'valid'); pel[:, 1] = y
    P0 = [trunk(i, pel[i]) for i in range(n)]
    # the hands and feet: a weight on a spring, a floor, and an arm or leg only so long
    ends = {}
    for kind, J, floor in (('hand', ARM, .060), ('foot', LEG, .085 if S['ground'] else -9.)):
        for s, x in SIDES:
            q = f'{kind}_{x}'; root = np.array([p.P[J[s][1]] if kind == 'hand' else p.P[1] + p.W[1] @ b.t[J[s][0]] for p in P0]); D = Dc if kind == 'hand' else Dp; full = .97 * (b.reach(s) if kind == 'hand' else np.linalg.norm(b.t[J[s][1]]) + np.linalg.norm(b.t[J[s][2]]))
            if kind == 'foot': S['at_' + q] = S['at_' + q] - np.array([turn(e, a, 0) @ b.W[J[s][2]] @ b.t[J[s][3]] for e, a in zip(S['heel_' + q], S['yaw_' + q])]) if f'ball_{x}' not in S else S['at_' + q]; S[f'ball_{x}'] = True
            aim = root + np.array([d @ h for d, h in zip(D, S['hang_' + q])]); held, at, k = S['holds_' + q], S['at_' + q], S['k_' + q]; pos = np.zeros((n, 3)); v = V(*S.get('v_' + q, (0, 0, 0))); p = aim[0] * (1 - held[0]) + at[0] * held[0]; p[1] = max(p[1], min(floor, at[0][1]) if held[0] > .5 else floor); pos[0] = p; h = 1 / FPS / SUB
            for i in range(1, n):
                for u in range(SUB):
                    f = (u + 1) / SUB; A = aim[i - 1] + (aim[i] - aim[i - 1]) * f; R = root[i - 1] + (root[i] - root[i - 1]) * f; K = k[i]; va = (aim[i] - aim[i - 1]) * FPS
                    acc = K * K * (A - p) + 2 * S['damp'] * K * (va * min(1., K / 30) - v) + S['pull'][i]; v = v + acc * h; p = p + v * h
                    d = p - R; L = np.linalg.norm(d)
                    if L > full: p = R + d / L * full; w = d / L; v = v - w * max(0., (v - (root[i] - root[i - 1]) * FPS) @ w)
                    if p[1] < floor and held[i] < .5: p = V(p[0], floor, p[2]); v = V(v[0] * .80, max(0., -v[1] * .18), v[2] * .80)
                w = held[i]; pos[i] = p * (1 - w) + at[i] * w
                if w > .98: p, v = at[i].copy(), (at[i] - at[i - 1]) * FPS
            ends[q] = pos
    poles = {}
    for (kind, x), D in (((kd, x), Dc if kd == 'hand' else Dp) for kd in ('hand', 'foot') for _, x in SIDES):
        q = f'{kind}_{x}'; w = S['pole_' + q]; w = np.array([(d @ a) for d, a in zip(D, w)]) if w.ndim == 2 else np.array([d @ w for d in D]); f = S.get('turns_' + q)
        if f is not None: w = w * (1 - f[0][:, None]) + f[1] * f[0][:, None]
        poles[q] = np.stack([np.convolve(np.pad(w[:, c], 12, 'edge'), np.full(25, 1 / 25), 'valid') for c in range(3)], 1) if S.get('softpole', True) else w
    # knees and elbows stay out of the ground too, and turn away from it in time, not at once
    for kind, J, floor in (('hand', ARM, .055), ('foot', LEG, .075)):
        for s, x in SIDES:
            q = f'{kind}_{x}'; l1, l2 = (np.linalg.norm(b.t[J[s][2]]) + np.linalg.norm(b.t[J[s][3]]), np.linalg.norm(b.t[J[s][4]]) + np.linalg.norm(b.t[J[s][5]])) if kind == 'hand' else (np.linalg.norm(b.t[J[s][1]]), np.linalg.norm(b.t[J[s][2]]))
            A = np.array([np.array(p.P[J[s][1]]) if kind == 'hand' else p.P[1] + p.W[1] @ b.t[J[s][0]] for p in P0]); out_of = lambda m, f: np.array([above(a_, e, w, l1, l2, f) for a_, e, w in zip(A, ends[q], m)])
            m = steady(A, ends[q], poles[q], 6., l1 + l2)
            for _ in range(6): m = steady(A, ends[q], out_of(m, floor + .025), 2.6, l1 + l2)
            poles[q] = steady(A, ends[q], out_of(m, floor + .012), 1.3, l1 + l2)
    worst = {}
    for i in range(n):
        p = P0[i]
        for s, x in SIDES:
            q = 'foot_' + x; hip, kn, an, to, _ = LEG[s]; H = p.P[1] + p.W[1] @ b.t[hip]; A = ends[q][i]; l1, l2 = np.linalg.norm(b.t[kn]), np.linalg.norm(b.t[an]); d = A - H; L = min(np.linalg.norm(d), .985 * (l1 + l2)); u = unit(d); m = unit(poles[q][i] - u * (poles[q][i] @ u))
            c = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L); K = H + u * l1 * c + m * l1 * np.sqrt(max(0., 1 - c * c)); down = unit(A - K); fr = unit(m - down * (m @ down)); shin = np.column_stack([np.cross(-down, fr), -down, fr])
            free = shin @ turn(S['point_' + q][i], 0, 0); w = S['flat_' + q][i]; F = rmix(free, turn(S['heel_' + q][i], S['yaw_' + q][i], 0), w) if w > 0 else free
            for _ in range(12):                                                                    # the ball of a foot that lies stays on top of the ground
                if w > .5 or not S['ground'] or (A + F @ b.W[an] @ b.t[to])[1] > .04: break
                F = F @ turn(-6, 0, 0)
            toe = A + F @ b.W[an] @ b.t[to]; r = p.leg(s, toe, poles[q][i], yaw=0., heel=0., D=F, out=m, hinge=1.); worst['leg'] = max(worst.get('leg', 0), r[0])
            w *= float(np.clip((95 - S['heel_' + q][i]) / 35, 0, 1))
            if w > 0: p.set(to, rmix(F, turn(0, S['yaw_' + q][i], 0), w) @ b.W[to])                    # the toes stay flat when the heel comes up
            S.setdefault('knee_' + x, np.zeros((n, 3)))[i] = p.P[kn]
        for s, x in SIDES:
            q = 'hand_' + x; p.shoulder(s, Dc[i], droop=2., reach=S['reach'][i], up=S['shrug'][i]); T = ends[q][i]; pole = poles[q][i]; sh = p.P[ARM[s][1]]; ex, ez = unit(T - sh), unit(-pole)
            for _ in range(3):
                w = S['palm_' + q][i]; fore = unit(np.array(p.P[ARM[s][5]]) - np.array(p.P[ARM[s][3]])) if _ else ex; back = unit(np.cross(fore, np.cross(pole, fore))) if _ else ez
                H = frame(fore, -back if np.linalg.norm(back) > 1e-6 else ez)
                if w > 0: H = rmix(H, frame(turn(0, S['yaw_' + q][i], 0) @ V(0, 0, 1), V(0, 1, 0)), w)      # flat on the ground: the back of the hand looks up
                p.arm(s, T, pole, H[:, 0], H[:, 2])
            S['roll_' + x] = wrist(p, s, H, S.get('roll_' + x, 0.)); p.fingers(s, S['fist_' + q][i], 1.); S.setdefault('elbow_' + x, np.zeros((n, 3)))[i] = p.P[ARM[s][3]]
        R_, P_ = b.fk(p.L, p.t); out[i, :, :3, :3] = np.array(R_); out[i, :, :3, 3] = np.array(P_)
    S['ends'], S['pel'], S['worst'] = ends, pel, worst; return out


TWIST = -94.5                                                                                    # how far the right hand is turned about its forearm at rest, the left one the other way


def wrist(p, s, hand, was=0.):
    """The forearm takes half of what the hand is turned about it, and goes on from where it was: it never jumps round to the other side."""
    _, _, _, el, ft, ha, _ = ARM[s]; q = quat(p.W[el].T @ hand); a = np.degrees(2 * np.arctan2(q[0], q[3])) - s * TWIST; a = a + round((was - a) / 360) * 360; c = float(np.clip(a, -100, 100)); p.L[ft] = Rx(c / 2); p.set(ft); p.set(ha, hand); return a if abs(a) < 300 else c


# ---------------------------------------------------------------------------------------------------------------- the movements
STAND = dict(pelvis=(0, .945, -.02), foot_l=(-.19, .035, -.02), foot_r=(.20, .035, .20), yaw_l=-18., yaw_r=16.)            # feet: the ball of each


def base(T):
    t = np.arange(round(T * FPS) + 1) / FPS; n = len(t); one = lambda *v: np.tile(V(*v), (n, 1)); z = np.zeros(n)
    S = dict(t=t, pelvis=one(*STAND['pelvis']), head=z.copy(), tilt=z.copy(), twist=z.copy(), lean=z.copy(), fold=z.copy(), chest=one(4, 0, 0), neck=one(-2, 0, 0), slump=z + 3, arch=z.copy(), shrug=z + 2, reach=z + 4, rests=z.copy(), ground=True, damp=.55, pull=np.zeros((n, 3)))
    for s, x in SIDES:
        S |= {f'hang_hand_{x}': one(s * .16, -.47, .12), f'holds_hand_{x}': z.copy(), f'at_hand_{x}': one(0, 0, 0), f'pole_hand_{x}': one(s * .55, -.25, -.80), f'k_hand_{x}': z + 26, f'palm_hand_{x}': z.copy(), f'yaw_hand_{x}': z.copy(), f'fist_hand_{x}': z + (1. if s > 0 else .35),
              f'hang_foot_{x}': one(s * .03, -.80, -.02), f'holds_foot_{x}': z.copy(), f'at_foot_{x}': one(*STAND['foot_' + x]), f'pole_foot_{x}': one(s * .18, .05, 1.), f'k_foot_{x}': z + 26, f'point_foot_{x}': z + 22, f'flat_foot_{x}': z.copy(), f'yaw_foot_{x}': z + STAND['yaw_' + x], f'heel_foot_{x}': z.copy()}
    return S


def stands(S, a, b, feet='lr'):
    """The feet let go of the ground between a and b."""
    for x in feet: w = 1 - step(S['t'], a, b); S['holds_foot_' + x] = w; S['flat_foot_' + x] = w.copy()
    return S


# ---------------------------------------------------------------------------------------------------------------- on the back
LANDS = .95                                                                                      # the second of the flight whose picture the landing begins with


def fly_back(head=0., T=2.4):
    """Struck from the front. The body folds round the blow, the chest goes first, head, arms and legs stay behind; then it opens: hips straight, chest up, head back, arms flung out. The legs come through one after the other, and it goes on tipping over until the ground comes."""
    S = stands(base(T), .05, .15); t = S['t']; S['ground'] = False; S['damp'] = .36
    S['pelvis'] = Kt(t, (0, 0, .945, -.02), (.07, 0, .925, -.08), (.16, 0, .85, -.08), (.30, 0, .70, .04), (.50, 0, .55, .18), (.75, 0, .47, .27), (.95, 0, .42, .30), (T, 0, .42, .30))
    S['tilt'] = Kt(t, (0, 0), (.05, 2), (.14, -14), (.26, -46), (.42, -70), (.62, -86), (.82, -98), (.98, -106), (1.4, -114), (T, -118), soft=1.4); S['head'] = Kt(t, (0, 0), (.10, 0), (.45, head), (T, head)) if head else S['head']
    S['twist'] = -S['head'] * (1 - step(t, .16, .60)) + Kt(t, (0, 0), (.12, 0), (.34, 13), (.62, 5), (.95, -9), (1.5, -14), (T, 0)); S['lean'] = Kt(t, (0, 0), (.12, 0), (.36, 9), (.66, -3), (.95, -5), (1.6, 4), (T, 0))
    S['chest'] = Kt(t, (0, 4, 0, 0), (.05, -8, 0, 0), (.12, 34, 3, 0), (.20, 38, 6, 3), (.34, 6, 10, 6), (.50, -20, 8, 4), (.66, -20, 0, -2), (.84, -2, -6, -3), (.98, 12, -4, -2), (1.4, 0, 6, 0), (T, 4, 0, 0), soft=1.4)
    S['neck'] = Kt(t, (0, -2, 0, 0), (.05, 14, 0, 0), (.11, 46, 3, 0), (.19, 38, 6, 3), (.32, -6, 10, 4), (.46, -36, 8, 2), (.62, -26, -4, -4), (.80, 4, -8, -4), (.95, 28, -4, 0), (1.4, 10, 8, 0), (T, 20, 0, 0), soft=1.4)
    S['slump'] = Kt(t, (0, 3), (.10, 22), (.20, 24), (.44, 0), (.7, 2), (.95, 12), (T, 8)); S['shrug'] = Kt(t, (0, 2), (.10, 14), (.4, 6), (.95, 10), (T, 9)); S['reach'] = Kt(t, (0, 4), (.12, 26), (.24, 22), (.46, -8), (.75, -4), (.95, 6), (T, 6))
    push = np.exp(-.5 * ((t - .10) / .045) ** 2)[:, None] * 95; S['pull'] = push * (turn(0, head, 0) @ V(0, -.10, 1))                                        # what stays behind of arms and legs while the body is pushed away
    S['hang_hand_l'] = Kt(t, (0, -.16, -.47, .12), (.12, -.18, -.12, .46), (.22, -.24, -.08, .48), (.36, -.52, .02, .14), (.52, -.44, .28, -.14), (.70, -.46, .24, -.06), (.88, -.52, -.04, .02), (1.0, -.48, -.12, .14), (1.4, -.42, .22, .04), (T, -.42, .16, .14)); S['hang_hand_r'] = Kt(t, (0, .16, -.47, .12), (.12, .14, -.20, .46), (.24, .20, -.16, .46), (.40, .50, -.10, .16), (.58, .50, .12, -.14), (.76, .42, .30, -.02), (.95, .50, .06, .04), (1.4, .44, -.18, .10), (T, .42, .04, .20))
    S['hang_foot_l'] = Kt(t, (0, -.03, -.80, -.02), (.12, -.03, -.72, .32), (.22, -.05, -.58, .52), (.36, -.10, -.70, .36), (.52, -.14, -.86, -.04), (.66, -.16, -.82, .06), (.84, -.17, -.60, .42), (1.0, -.16, -.50, .50), (1.4, -.13, -.78, .16), (T, -.14, -.6, .3)); S['hang_foot_r'] = Kt(t, (0, .03, -.80, -.02), (.12, .04, -.74, .26), (.24, .07, -.62, .46), (.40, .12, -.54, .52), (.56, .15, -.70, .36), (.72, .17, -.86, .00), (.88, .17, -.84, .06), (1.05, .15, -.72, .32), (1.4, .13, -.58, .44), (T, .14, -.72, .24))
    S['pole_foot_l'] = Kt(t, (0, -.18, .05, 1), (.4, -.40, .1, 1), (T, -.40, .1, 1)); S['pole_foot_r'] = Kt(t, (0, .18, .05, 1), (.4, .30, .05, 1), (T, .35, .05, 1)); S['pole_hand_l'] = Kt(t, (0, -.55, -.25, -.8), (.3, -.5, .1, -.8), (T, -.5, .2, -.8)); S['pole_hand_r'] = Kt(t, (0, .55, -.25, -.8), (.3, .5, .1, -.8), (T, .5, .2, -.8))
    for q, a, c in (('hand_l', 10, 14), ('hand_r', 11, 15), ('foot_l', 10, 15), ('foot_r', 11, 15)): S['k_' + q] = Kt(t, (0, 14), (.10, a), (.3, c), (T, c))
    S['fist_hand_l'] = Kt(t, (0, .35), (.12, .05), (T, .20)); return S


def land_back(head=0., T=1.62):
    """Shoulders and back hit almost as one, head and arms slap down after them; the seat jumps up once and falls back, the legs come down with their own weight, the right one first. They slide on the back meanwhile. A breath; then over the left side onto the elbow, the right foot is set, the weight goes over the left hand, the left leg comes through under them, and they stand up, the head last."""
    S = base(T); t = S['t']; S['damp'] = .46; R = turn(0, head, 0); way = lambda a, *k: Kt(t, *[(q[0], *(turn(0, head * (1 - float(step(np.array(q[0]), *a))), 0) @ V(*q[1:4]))) for q in k])
    up = (.98, 1.42)                                                                                # while they get up they turn back to where the game has them looking
    y = Kt(t, (0, .41), (.025, .275), (.05, .130), (.075, .118), (.11, .165), (.16, .215), (.205, .200), (.26, .128), (.30, .125), (.35, .142), (.41, .125), (.66, .125), (.84, .14), (.95, .235), (1.07, .43), (1.20, .65), (1.35, .87), (1.48, .94), (T, .945), soft=.55)
    p = way(up, (0, 0, 0, .30), (.05, 0, 0, .11), (.10, 0, 0, -.03), (.18, 0, 0, -.18), (.30, 0, 0, -.31), (.46, 0, 0, -.38), (.70, -.04, 0, -.38), (.88, -.12, 0, -.33), (1.02, -.10, 0, -.22), (1.20, -.01, 0, -.08), (1.36, .02, 0, -.01), (T, 0, 0, -.02)); S['pelvis'] = np.c_[p[:, 0], y, p[:, 2]]
    S['tilt'] = Kt(t, (0, -106), (.025, -101), (.05, -91), (.08, -90), (.12, -97), (.17, -101), (.21, -98), (.27, -87), (.31, -88), (.36, -91), (.43, -88), (.60, -87), (.74, -68), (.88, -46), (.99, -10), (1.10, 27), (1.22, 33), (1.38, 15), (1.52, 2), (T, 0), soft=.7); S['head'] = head * (1 - step(t, *up)) if head else S['head']
    S['twist'] = Kt(t, (0, -9), (.05, -2), (.15, 4), (.30, 2), (.52, 0), (.70, -46), (.87, -60), (1.0, -40), (1.13, -14), (1.3, 0), (T, 0)); S['lean'] = Kt(t, (0, -5), (.06, 0), (.15, 4), (.32, 1), (.5, 0), (.72, 8), (.92, 16), (1.10, 7), (1.3, 0), (T, 0))
    S['chest'] = Kt(t, (0, 12, -4, -2), (.03, 18, -2, 0), (.06, -8, 0, 0), (.09, -10, 0, 0), (.15, 12, 2, 2), (.22, 10, 0, 0), (.29, -5, 0, 0), (.36, 4, 0, 0), (.46, -7, 0, 0), (.56, -2, 0, 0), (.66, 18, -8, 0), (.80, 32, -10, 2), (.95, 40, -8, 4), (1.12, 30, -4, 0), (1.30, 17, 0, 0), (1.5, 6, 0, 0), (T, 4, 0, 0), soft=.8)
    S['neck'] = Kt(t, (0, 28, -4, 0), (.05, 38, 0, 0), (.085, -10, 2, 0), (.11, -14, 4, 0), (.16, 14, 8, 0), (.22, 4, 12, 0), (.28, -10, 14, 0), (.40, -4, 18, 0), (.52, -8, 16, 0), (.62, 22, 0, 0), (.80, 30, 8, -4), (.97, 26, 10, -6), (1.12, 12, 4, 0), (1.28, -4, 0, 0), (1.44, -12, 0, 0), (T, -2, 0, 0), soft=.8)
    S['slump'] = Kt(t, (0, 12), (.03, 16), (.07, 0), (.15, 12), (.30, 2), (.52, 0), (.74, 16), (.97, 24), (1.25, 12), (T, 3)); S['shrug'] = Kt(t, (0, 9), (.06, 16), (.3, 6), (.6, 5), (.86, 17), (1.05, 10), (T, 2)); S['reach'] = Kt(t, (0, 6), (.07, -10), (.4, -4), (.7, 12), (1.1, 14), (T, 4))
    S['rests'] = np.clip(1 - step(t, .66, .84), 0, 1) * step(t, .44, .50); S['pull'] = np.outer(step(t, .03, .06) * (1 - step(t, .60, .85)), V(0, -26, 0))
    # arms: flung out, they slap down beside the body; the left one then props them up, the right one keeps what it holds out of the way and leans on the knee
    S['hang_hand_l'] = Kt(t, (0, -.48, -.10, .12), (.05, -.50, -.06, -.06), (.3, -.48, -.10, -.10), (.6, -.38, -.24, -.04), (.9, -.2, -.44, .1), (1.2, -.18, -.44, .16), (1.5, -.16, -.47, .12), (T, -.16, -.47, .12)); S['hang_hand_r'] = Kt(t, (0, .50, .06, .04), (.05, .50, .03, -.08), (.3, .49, -.08, -.08), (.52, .44, -.22, -.02), (.68, .30, -.38, .10), (.84, .20, -.40, .20), (1.0, .22, -.38, .24), (1.25, .24, -.42, .20), (1.5, .16, -.47, .12), (T, .16, -.47, .12))
    S['at_hand_l'] = way((8, 9), (0, -.46, .045, -.62), (.64, -.42, .045, -.66), (.74, -.40, .045, -.68), (1.16, -.40, .045, -.68), (1.32, -.42, .20, -.5), (T, -.42, .2, -.5)); hold = step(t, .56, .72) * (1 - step(t, 1.08, 1.24)); S['holds_hand_l'] = hold
    S['at_hand_r'] = way((.9, 1.0), (0, .30, .5, .2), (.98, .25, .56, .20), (1.24, .23, .62, .12), (T, .24, .7, .1)); S['holds_hand_r'] = .9 * step(t, .86, 1.00) * (1 - step(t, 1.20, 1.38))
    flat = step(t, .03, .09) * (1 - step(t, .50, .62)); S['palm_hand_l'] = np.maximum(hold, flat); S['palm_hand_r'] = flat; S['yaw_hand_l'] = head + Kt(t, (0, -100), (.45, -80), (.66, -150), (T, -150)); S['yaw_hand_r'] = np.full(len(t), head + 85.); S['fist_hand_l'] = Kt(t, (0, .2), (.12, .05), (1.0, .05), (1.3, .35), (T, .35))
    S['pole_hand_l'] = Kt(t, (0, -.5, .2, -.8), (.08, -.3, .8, -.3), (.46, -.3, .8, -.3), (.62, -.5, .5, -.7), (.8, -.5, .2, -.9), (1.1, -.5, 0, -.9), (T, -.55, -.25, -.8)); S['pole_hand_r'] = Kt(t, (0, .5, .2, -.8), (.08, .3, .8, -.3), (.42, .3, .8, -.3), (.56, .6, .3, -.5), (.7, .7, -.2, -.6), (1.0, .9, .1, -.5), (T, .55, -.25, -.8))
    S['v_hand_l'], S['v_hand_r'], S['v_foot_l'], S['v_foot_r'] = [tuple(R @ V(*q)) for q in ((0, -7, -2.5), (0, -7, -2.5), (0, -3.5, -3.4), (0, -4.5, -3.2))]
    # legs: they fly on for a moment, then fall, the right one first; the right foot is set, the left leg goes through under them
    S['hang_foot_l'] = Kt(t, (0, -.16, -.51, .49), (.09, -.15, -.42, .56), (.18, -.14, -.44, .56), (.27, -.13, -.66, .38), (.35, -.12, -.79, .04), (.42, -.12, -.77, .10), (.55, -.11, -.77, .12), (.9, -.06, -.6, .2), (T, -.03, -.8, 0)); S['hang_foot_r'] = Kt(t, (0, .16, -.80, .14), (.08, .15, -.72, .36), (.15, .14, -.70, .42), (.22, .14, -.80, .16), (.28, .14, -.82, -.02), (.34, .14, -.78, .10), (.42, .13, -.72, .20), (.52, .13, -.66, .26), (T, .03, -.8, 0))
    S['at_foot_r'] = way((.50, .51), (0, .17, .04, .50), (.50, .17, .03, .50), (.57, .19, .10, .36), (.66, *STAND['foot_r']), (T, *STAND['foot_r'])); S['at_foot_l'] = way((.74, 1.02), (0, -.15, .10, .56), (.74, -.14, .10, .54), (.86, -.17, .10, .30), (.97, -.20, .08, .02), (1.07, -.19, .035, -.20), (1.28, -.19, .035, -.20), (1.37, -.19, .075, -.12), (1.47, *STAND['foot_l']), (T, *STAND['foot_l']))
    S['holds_foot_r'] = step(t, .48, .62); S['holds_foot_l'] = step(t, .68, .80); S['flat_foot_r'] = step(t, .52, .66); S['flat_foot_l'] = step(t, .84, 1.02); S['heel_foot_l'] = Kt(t, (0, 50), (1.05, 50), (1.28, 40), (1.47, 0), (T, 0)); S['yaw_foot_l'] = Kt(t, (0, -8), (1.28, -8), (1.47, STAND['yaw_l']), (T, STAND['yaw_l']))
    S['point_foot_l'] = Kt(t, (0, 30), (.25, 20), (.36, 2), (.6, 24), (T, 22)); S['point_foot_r'] = Kt(t, (0, 30), (.20, 20), (.29, 0), (.5, 16), (T, 22)); S['pole_foot_l'] = Kt(t, (0, -.40, .1, 1), (.4, -.25, .1, 1), (.66, -.30, .1, 1), (.90, -.60, .1, .85), (1.08, -.30, 0, 1), (T, -.18, .05, 1)); S['pole_foot_r'] = Kt(t, (0, .30, .05, 1), (.4, .3, .1, 1), (T, .18, .05, 1))
    for q, first, late in (('hand_l', 22, .55), ('hand_r', 22, .62), ('foot_l', 15, .60), ('foot_r', 16, .50)): S['k_' + q] = Kt(t, (0, first), (.12, first), (.30, first), (late, 20), (.95, 26), (T, 28))
    if head:
        for x, k, a in (('l', -1, .84), ('r', 1, .56)): S['turns_foot_' + x] = (.75 * step(t, a, a + .16), np.tile(V(k * .22, .1, 1), (len(t), 1)))
    return S


def fly_side(T=2.4):
    """Struck from the left, thrown to the right: the chest goes, head and legs stay behind; head first through the air, the right shoulder low. The body trails its own place by a metre, so that the tumble ends on it."""
    S = stands(base(T), .05, .16); t = S['t']; S['ground'] = False; S['damp'] = .42; S['head'] = np.full(len(t), -90.)
    S['pelvis'] = Kt(t, (0, 0, .945, -.02), (.08, .02, .935, -.02), (.20, -.10, .85, -.02), (.38, -.42, .66, -.01), (.60, -.72, .52, 0), (.95, -.95, .45, 0), (T, -.98, .45, 0))
    S['tilt'] = Kt(t, (0, 0), (.05, -3), (.16, -26), (.30, -58), (.46, -80), (.70, -93), (.95, -104), (1.5, -112), (T, -114))
    S['twist'] = Kt(t, (0, 90), (.10, 92), (.34, 58), (.62, 66), (.95, 98), (1.6, 116), (T, 112)); S['lean'] = Kt(t, (0, 0), (.12, 2), (.5, -5), (.95, 0), (T, 0))
    S['chest'] = Kt(t, (0, 4, 0, 0), (.07, -2, 0, -13), (.16, 10, -8, -20), (.34, 26, -12, -14), (.62, 6, 8, 6), (.95, 24, 6, 8), (T, 20, 0, 6)); S['neck'] = Kt(t, (0, -2, 0, 0), (.05, 0, 0, 8), (.12, 8, 0, 34), (.28, 20, 0, 26), (.55, -10, 8, 8), (.95, 32, 12, 40), (T, 26, 0, 30))
    S['slump'] = Kt(t, (0, 3), (.10, 10), (.4, 14), (.95, 18), (T, 14)); S['shrug'] = Kt(t, (0, 2), (.10, 12), (.6, 9), (T, 10)); S['reach'] = Kt(t, (0, 4), (.14, 14), (.6, 12), (T, 12))
    S['pull'] = np.exp(-.5 * ((t - .10) / .045) ** 2)[:, None] * 95 * V(-1, -.10, 0)
    S['hang_hand_l'] = Kt(t, (0, -.16, -.47, .12), (.14, -.42, -.22, .10), (.36, -.44, -.16, .20), (.62, -.40, .24, .06), (.95, -.44, -.14, .18), (1.5, -.36, .14, .26), (T, -.42, 0, .2)); S['hang_hand_r'] = Kt(t, (0, .16, -.47, .12), (.14, .10, -.44, .20), (.36, .06, -.38, .28), (.62, .34, -.30, .20), (.95, .30, -.08, .34), (1.5, .34, -.2, .3), (T, .3, -.1, .3))
    S['hang_foot_l'] = Kt(t, (0, -.03, -.80, -.02), (.16, -.16, -.74, .04), (.34, -.26, -.60, .34), (.60, -.26, -.76, -.06), (.92, -.17, -.52, .40), (1.5, -.18, -.58, .34), (T, -.15, -.7, .2)); S['hang_foot_r'] = Kt(t, (0, .03, -.80, -.02), (.16, -.04, -.78, .06), (.34, .00, -.72, .24), (.60, .06, -.50, .44), (.92, .10, -.76, .16), (1.5, .10, -.74, .16), (T, .10, -.62, .3))
    S['pole_foot_l'] = Kt(t, (0, -.18, .05, 1), (.4, -.40, .1, 1), (T, -.35, .1, 1)); S['pole_foot_r'] = Kt(t, (0, .18, .05, 1), (.4, .20, .05, 1), (T, .30, .05, 1))
    for q, a, c in (('hand_l', 9, 11), ('hand_r', 10, 12), ('foot_l', 9, 12), ('foot_r', 10, 12)): S['k_' + q] = Kt(t, (0, 14), (.10, a), (.4, c), (T, c))
    S['fist_hand_l'] = Kt(t, (0, .35), (.12, .05), (T, .20)); return S


def land_side(T=1.62):
    """The right shoulder hits and stops, everything else goes on over it: across the back onto the left hip, the legs whip round and slap down. It stops there, on the left hip and elbow, for a breath; then the left hand pushes, the right foot carries, the left leg comes under them."""
    S = base(T); t = S['t']; S['damp'] = .50; S['head'] = np.full(len(t), -90.)
    x = Kt(t, (0, -.95), (.05, -.84), (.12, -.68), (.20, -.52), (.28, -.37), (.36, -.27), (.47, -.22), (.66, -.21), (.84, -.18), (.98, -.10), (1.16, -.01), (1.36, .02), (T, 0)); z = Kt(t, (0, 0), (.36, -.04), (.8, -.06), (1.05, -.08), (1.25, -.05), (T, -.02))
    y = Kt(t, (0, .45), (.04, .36), (.10, .42), (.18, .50), (.26, .42), (.34, .24), (.40, .16), (.45, .20), (.53, .16), (.80, .17), (.94, .28), (1.06, .44), (1.20, .67), (1.35, .87), (1.48, .94), (T, .945), soft=1.2); S['pelvis'] = np.c_[x, y, z]
    S['tilt'] = Kt(t, (0, -105), (.04, -116), (.10, -144), (.18, -190), (.26, -236), (.34, -268), (.40, -286), (.47, -277), (.56, -279), (.66, -284), (.78, -300), (.90, -322), (1.04, -346), (1.20, -358), (1.36, -360), (T, -360), soft=1.4); S['fold'] = Kt(t, (0, 0), (.80, 0), (.96, 12), (1.10, 27), (1.22, 31), (1.38, 14), (1.52, 2), (T, 0))
    S['twist'] = Kt(t, (0, 98), (.06, 100), (.13, 116), (.22, 140), (.31, 147), (.41, 132), (.50, 124), (.66, 122), (.84, 108), (1.0, 96), (1.2, 90), (T, 90))
    S['chest'] = Kt(t, (0, 24, 6, 8), (.05, 38, 6, 16), (.12, 58, 4, 16), (.18, 60, 2, 12), (.27, 42, 0, 2), (.37, 8, 0, 0), (.44, 26, 0, -8), (.54, 12, 0, -5), (.66, 22, 0, 6), (.78, 32, 0, 14), (.90, 34, 0, 10), (1.12, 24, -4, 0), (1.30, 14, 0, 0), (1.5, 6, 0, 0), (T, 4, 0, 0), soft=1.2)
    S['neck'] = Kt(t, (0, 34, 20, 40), (.05, 54, 36, 48), (.11, 64, 40, 46), (.18, 62, 34, 40), (.29, 34, 0, 4), (.38, -6, 0, -14), (.45, 26, 0, 20), (.56, 18, 0, 14), (.68, 30, 0, 4), (.80, 18, 4, -12), (.92, 0, 6, -14), (1.12, -24, 8, 0), (1.28, -26, 2, 0), (1.46, -8, 0, 0), (T, -2, 0, 0), soft=1.2)
    S['slump'] = Kt(t, (0, 18), (.10, 26), (.26, 24), (.40, 8), (.56, 8), (.74, 18), (.97, 20), (1.25, 10), (T, 3)); S['shrug'] = Kt(t, (0, 10), (.08, 15), (.3, 8), (.6, 7), (.86, 15), (1.05, 8), (T, 2)); S['reach'] = Kt(t, (0, 12), (.12, 18), (.4, 4), (.7, 12), (1.1, 14), (T, 4))
    S['rests'] = step(t, .04, .08) * (1 - step(t, .70, .86))
    S['hang_hand_l'] = Kt(t, (0, -.42, -.06, .22), (.12, -.40, .06, .24), (.24, -.46, .02, .14), (.36, -.50, -.06, .04), (.6, -.42, -.20, .1), (.9, -.2, -.44, .1), (1.2, -.18, -.44, .16), (1.5, -.16, -.47, .12), (T, -.16, -.47, .12)); S['hang_hand_r'] = Kt(t, (0, .30, -.08, .34), (.06, .20, -.20, .34), (.14, .06, -.28, .34), (.28, .08, -.30, .34), (.42, .20, -.30, .28), (.6, .26, -.40, .16), (.84, .20, -.40, .20), (1.0, .22, -.38, .24), (1.25, .24, -.42, .20), (1.5, .16, -.47, .12), (T, .16, -.47, .12))
    S['at_hand_l'] = Kt(t, (0, -.74, .045, .02), (.60, -.74, .045, .02), (.74, -.66, .045, -.10), (1.14, -.66, .045, -.10), (1.3, -.5, .20, -.05), (T, -.4, .2, 0)); hold = step(t, .22, .42) * (1 - step(t, 1.02, 1.18)); S['holds_hand_l'] = hold; S['palm_hand_l'] = hold; S['palm_hand_r'] = step(t, .30, .50) * (1 - step(t, .70, .84)); S['yaw_hand_r'] = np.full(len(t), -20.); S['yaw_hand_l'] = np.full(len(t), -70.); S['fist_hand_l'] = Kt(t, (0, .2), (.3, .05), (1.0, .05), (1.3, .35), (T, .35))
    S['at_hand_r'] = Kt(t, (0, -.36, .07, .36), (.70, -.36, .07, .36), (.80, -.16, .26, .36), (.94, .23, .56, .22), (1.0, .25, .56, .20), (1.24, .23, .62, .12), (T, .24, .7, .1)); S['holds_hand_r'] = .95 * step(t, .32, .54) * (1 - step(t, 1.18, 1.36))
    S['pole_hand_l'] = Kt(t, (0, -.7, -.3, -.5), (.4, -.5, -.2, -.8), (.8, -.5, .2, -.9), (1.1, -.5, 0, -.9), (T, -.55, -.25, -.8)); S['pole_hand_r'] = Kt(t, (0, .7, -.3, -.5), (.7, .7, -.2, -.6), (1.0, .9, .1, -.5), (T, .55, -.25, -.8))
    S['v_hand_l'], S['v_hand_r'], S['v_foot_l'], S['v_foot_r'] = (.6, -3.5, 0), (.6, -3.5, 0), (1.5, -2.2, 0), (1.5, -2.2, 0)
    S['hang_foot_l'] = Kt(t, (0, -.17, -.74, .16), (.10, -.16, -.60, .36), (.20, -.14, -.58, .44), (.30, -.10, -.56, .44), (.42, -.06, -.46, .40), (.9, -.06, -.6, .2), (T, -.03, -.8, 0)); S['hang_foot_r'] = Kt(t, (0, .12, -.56, .40), (.10, .13, -.62, .40), (.20, .14, -.70, .36), (.30, .16, -.62, .46), (.40, .16, -.52, .54), (T, .03, -.8, 0))
    S['at_foot_r'] = Kt(t, (0, *STAND['foot_r']), (T, *STAND['foot_r'])); S['at_foot_l'] = Kt(t, (0, .24, .05, .02), (.74, .23, .05, .00), (.90, .04, .08, -.20), (1.04, -.19, .035, -.22), (1.28, -.19, .035, -.20), (1.37, -.19, .075, -.12), (1.47, *STAND['foot_l']), (T, *STAND['foot_l']))
    S['holds_foot_r'] = step(t, .13, .43); S['holds_foot_l'] = step(t, .17, .47); S['flat_foot_r'] = step(t, .26, .44); S['flat_foot_l'] = step(t, .84, 1.02); S['heel_foot_l'] = Kt(t, (0, 50), (1.05, 50), (1.28, 40), (1.47, 0), (T, 0)); S['yaw_foot_l'] = Kt(t, (0, -8), (1.28, -8), (1.47, STAND['yaw_l']), (T, STAND['yaw_l']))
    S['point_foot_l'] = Kt(t, (0, 30), (.4, 24), (T, 22)); S['point_foot_r'] = Kt(t, (0, 30), (.25, 20), (.40, 4), (T, 22)); S['pole_foot_l'] = Kt(t, (0, -.35, .1, 1), (.4, -.30, .1, 1), (.75, -.50, .1, 1), (.90, -.50, .1, .9), (1.08, -.30, 0, 1), (T, -.18, .05, 1)); S['pole_foot_r'] = Kt(t, (0, .30, .05, 1), (.4, .35, .1, 1), (T, .18, .05, 1))
    for q, late in (('hand_l', .30), ('hand_r', .62), ('foot_l', .34), ('foot_r', .32)): S['k_' + q] = Kt(t, (0, 11), (.12, 12), (.25, 14), (late + .06, 20), (.95, 26), (T, 28))
    return S


def fly_front(head=0., T=2.4):
    """Struck from behind. The back is pushed in, the head snaps back, arms and legs stay behind; then the body folds the other way and tips over, face down, and the arms come forward for the ground."""
    S = stands(base(T), .05, .15); t = S['t']; S['ground'] = False; S['damp'] = .38
    S['pelvis'] = Kt(t, (0, 0, .945, -.02), (.07, 0, .925, .05), (.16, 0, .85, .02), (.30, 0, .70, -.14), (.50, 0, .56, -.34), (.75, 0, .48, -.50), (.95, 0, .43, -.58), (T, 0, .43, -.60)); S['pelvis'] = np.array([turn(0, head * u, 0) @ q for q, u in zip(S['pelvis'], step(t, .05, .3))])
    S['tilt'] = Kt(t, (0, 0), (.05, -2), (.14, 15), (.26, 44), (.42, 67), (.62, 82), (.82, 94), (.98, 102), (1.4, 110), (T, 114), soft=1.4); S['head'] = Kt(t, (0, 0), (.10, 0), (.45, head), (T, head)) if head else S['head']
    S['twist'] = -S['head'] * (1 - step(t, .16, .60)) + Kt(t, (0, 0), (.12, 0), (.34, -14), (.62, -6), (.95, 9), (1.5, 12), (T, 0)); S['lean'] = Kt(t, (0, 0), (.12, 0), (.36, -8), (.66, 4), (.95, 4), (T, 0))
    S['chest'] = Kt(t, (0, 4, 0, 0), (.05, 8, 0, 0), (.12, -24, 3, 0), (.20, -28, 6, 3), (.36, 2, -8, -5), (.52, 24, -6, -3), (.68, 16, 2, 2), (.84, -6, 5, 3), (.98, -20, 3, 2), (1.4, -6, -5, 0), (T, -10, 0, 0), soft=1.4)
    S['neck'] = Kt(t, (0, -2, 0, 0), (.05, -10, 0, 0), (.11, -44, 3, 0), (.19, -36, 6, 3), (.34, 6, -8, -4), (.50, 22, -8, -2), (.68, 2, 4, 4), (.84, -20, 8, 3), (.98, -34, 6, 0), (1.4, -16, -8, 0), (T, -24, 0, 0), soft=1.4)
    S['slump'] = Kt(t, (0, 3), (.12, 0), (.24, 0), (.5, 14), (.95, 0), (T, 4)); S['shrug'] = Kt(t, (0, 2), (.10, 10), (.4, 8), (.95, 12), (T, 10)); S['reach'] = Kt(t, (0, 4), (.12, -14), (.24, -12), (.5, 10), (.9, 20), (T, 18))
    S['pull'] = np.exp(-.5 * ((t - .10) / .045) ** 2)[:, None] * 95 * (turn(0, head, 0) @ V(0, -.05, -1))
    S['hang_hand_l'] = Kt(t, (0, -.16, -.47, .12), (.12, -.28, -.38, -.20), (.22, -.38, -.22, -.30), (.38, -.52, -.02, -.02), (.54, -.44, .08, .30), (.72, -.40, .32, .14), (.95, -.36, .26, .24), (1.4, -.42, .22, .18), (T, -.36, .2, .34)); S['hang_hand_r'] = Kt(t, (0, .16, -.47, .12), (.12, .28, -.40, -.16), (.24, .42, -.26, -.24), (.42, .50, -.18, .10), (.60, .40, -.10, .38), (.80, .44, .18, .20), (.98, .36, .20, .26), (1.4, .38, .28, .18), (T, .36, .14, .36))
    S['hang_foot_l'] = Kt(t, (0, -.03, -.80, -.02), (.12, -.04, -.76, -.24), (.22, -.06, -.62, -.44), (.38, -.10, -.76, -.24), (.54, -.12, -.76, .28), (.72, -.13, -.84, .02), (.95, -.12, -.72, -.36), (1.4, -.13, -.78, .10), (T, -.12, -.8, -.1)); S['hang_foot_r'] = Kt(t, (0, .03, -.80, -.02), (.12, .04, -.76, -.22), (.26, .07, -.58, -.50), (.44, .10, -.62, -.44), (.62, .12, -.82, -.02), (.78, .13, -.74, .28), (.95, .13, -.84, -.02), (1.1, .13, -.72, -.36), (1.5, .12, -.82, .0), (T, .12, -.8, .1))
    S['pole_foot_l'] = Kt(t, (0, -.18, .05, 1), (.4, -.30, .05, 1), (T, -.30, .05, 1)); S['pole_foot_r'] = Kt(t, (0, .18, .05, 1), (.4, .30, .05, 1), (T, .30, .05, 1)); S['pole_hand_l'] = Kt(t, (0, -.55, -.25, -.8), (.3, -.8, -.2, -.5), (T, -.8, -.2, -.5)); S['pole_hand_r'] = Kt(t, (0, .55, -.25, -.8), (.3, .8, -.2, -.5), (T, .8, -.2, -.5))
    S['point_foot_l'] = Kt(t, (0, 22), (.3, 45), (T, 50)); S['point_foot_r'] = Kt(t, (0, 22), (.3, 45), (T, 50))
    for q, a, c in (('hand_l', 10, 14), ('hand_r', 11, 15), ('foot_l', 10, 15), ('foot_r', 11, 15)): S['k_' + q] = Kt(t, (0, 14), (.10, a), (.3, c), (T, c))
    S['fist_hand_l'] = Kt(t, (0, .35), (.12, .05), (T, .10)); return S


def land_front(head=0., T=1.62):
    """Hands and breast hit, then belly and thighs; the legs go on, up behind them, and slap down. They slide on the belly and lie with the face to one side. Then both hands push, the left knee comes under them, the right foot goes forward and is set, a hand on the knee, up, the head last."""
    S = base(T); t = S['t']; S['damp'] = .46; R = turn(0, head, 0); way = lambda a, *k: Kt(t, *[(q[0], *(turn(0, head * (1 - float(step(np.array(q[0]), *a))), 0) @ V(*q[1:4]))) for q in k])
    up = (.94, 1.38)
    y = Kt(t, (0, .42), (.025, .285), (.05, .165), (.08, .14), (.12, .185), (.17, .205), (.22, .175), (.27, .135), (.33, .14), (.44, .13), (.64, .13), (.76, .16), (.86, .25), (.96, .36), (1.08, .46), (1.21, .66), (1.35, .87), (1.48, .94), (T, .945), soft=.55)
    p = way(up, (0, 0, 0, -.59), (.05, 0, 0, -.40), (.10, 0, 0, -.26), (.18, 0, 0, -.10), (.30, 0, 0, .03), (.46, 0, 0, .10), (.64, 0, 0, .10), (.78, -.01, 0, .05), (.92, -.02, 0, -.05), (1.06, -.01, 0, -.08), (1.20, .01, 0, -.05), (1.36, .02, 0, -.01), (T, 0, 0, -.02)); S['pelvis'] = np.c_[p[:, 0], y, p[:, 2]]
    S['tilt'] = Kt(t, (0, 103), (.025, 99), (.05, 92), (.08, 91), (.13, 98), (.18, 100), (.23, 95), (.28, 89), (.35, 90), (.64, 90), (.76, 82), (.88, 70), (.98, 56), (1.10, 40), (1.22, 32), (1.38, 14), (1.52, 2), (T, 0), soft=.7); S['head'] = head * (1 - step(t, *up)) if head else S['head']
    S['twist'] = Kt(t, (0, 9), (.06, 2), (.15, -4), (.30, 0), (.62, 0), (.80, 9), (.95, 5), (1.1, -4), (1.3, 0), (T, 0)); S['lean'] = Kt(t, (0, 4), (.06, 0), (.3, 0), (.64, 0), (.82, -7), (.98, 3), (1.12, 5), (1.3, 0), (T, 0))
    S['chest'] = Kt(t, (0, -21, 3, 2), (.03, -24, 2, 0), (.06, -6, 0, 0), (.09, -4, 0, 0), (.15, -16, 0, 0), (.22, -10, 0, 0), (.29, 2, 0, 0), (.38, -2, 0, 0), (.48, 4, 0, 0), (.58, -2, 0, 0), (.70, -24, 0, 0), (.80, -28, 4, 0), (.92, -8, 2, 0), (1.05, 16, 0, 0), (1.18, 22, 0, 0), (1.32, 14, 0, 0), (1.5, 6, 0, 0), (T, 4, 0, 0), soft=.8)
    S['neck'] = Kt(t, (0, -34, 6, 0), (.05, -40, 10, 0), (.085, 0, 34, 0), (.11, 4, 44, 0), (.16, -16, 50, 0), (.23, -4, 58, 0), (.29, 3, 62, 0), (.60, 2, 62, 0), (.70, 18, 40, 0), (.82, 30, 14, 0), (.96, 28, 4, 0), (1.12, 14, 0, 0), (1.28, -4, 0, 0), (1.44, -12, 0, 0), (T, -2, 0, 0), soft=.8)
    S['slump'] = Kt(t, (0, 0), (.6, 0), (.80, 0), (1.05, 16), (1.25, 10), (T, 3)); S['shrug'] = Kt(t, (0, 10), (.06, 18), (.3, 12), (.6, 10), (.80, 16), (1.05, 8), (T, 2)); S['reach'] = Kt(t, (0, 18), (.08, 4), (.4, 0), (.7, 10), (1.1, 14), (T, 4))
    S['rests'] = np.clip(1 - step(t, .60, .70), 0, 1) * step(t, .40, .48); S['pull'] = np.outer(step(t, .03, .06) * (1 - step(t, .50, .70)), V(0, -26, 0))
    # hands: the palms are on the ground from the first picture and give way at the elbow, are thrown wide, and then stand beside the breast and push
    S['hang_hand_l'] = Kt(t, (0, -.36, .26, .24), (.08, -.44, .16, .16), (.4, -.44, .10, .10), (.9, -.2, -.44, .1), (1.2, -.18, -.44, .16), (1.5, -.16, -.47, .12), (T, -.16, -.47, .12)); S['hang_hand_r'] = Kt(t, (0, .36, .20, .26), (.08, .46, .08, .16), (.4, .46, .04, .10), (.9, .22, -.40, .22), (1.25, .24, -.42, .20), (1.5, .16, -.47, .12), (T, .16, -.47, .12))
    S['at_hand_l'] = way((8, 9), (0, -.35, .05, .06), (.05, -.41, .05, .15), (.10, -.44, .05, .24), (.20, -.45, .05, .42), (.32, -.44, .05, .56), (.46, -.42, .05, .62), (.54, -.38, .05, .62), (.66, -.33, .05, .52), (1.02, -.33, .05, .52), (1.18, -.30, .22, .40), (T, -.3, .3, .3)); S['at_hand_r'] = way((.92, 1.06), (0, .37, .06, .02), (.05, .43, .05, .11), (.10, .46, .05, .18), (.20, .48, .05, .35), (.32, .47, .05, .48), (.46, .46, .05, .54), (.54, .42, .05, .54), (.66, .35, .05, .47), (.90, .35, .05, .47), (1.04, .26, .54, .26), (1.24, .23, .62, .12), (T, .24, .7, .1))
    S['holds_hand_l'] = np.ones(len(t)) * (1 - step(t, .98, 1.16)); S['holds_hand_r'] = step(t, -.03, .02) * (1 - step(t, 1.20, 1.38)); S['palm_hand_l'] = S['holds_hand_l'].copy(); S['palm_hand_r'] = step(t, -.03, .02) * (1 - step(t, .90, 1.02)); S['yaw_hand_l'] = np.full(len(t), head + 28.); S['yaw_hand_r'] = np.full(len(t), head - 28.); S['fist_hand_l'] = Kt(t, (0, .1), (.12, .05), (1.0, .05), (1.3, .35), (T, .35))
    S['pole_hand_l'] = Kt(t, (0, -.8, -.2, -.5), (.8, -.8, -.3, -.6), (1.1, -.5, -.1, -.9), (T, -.55, -.25, -.8)); S['pole_hand_r'] = Kt(t, (0, .8, -.2, -.5), (.8, .8, -.3, -.6), (1.05, .9, 0, -.5), (T, .55, -.25, -.8))
    S['v_hand_l'], S['v_hand_r'], S['v_foot_l'], S['v_foot_r'] = [tuple(R @ V(*q)) for q in ((0, -7, 2), (0, -7, 2), (0, -2.5, 3), (0, -3.5, 3))]
    S['hang_foot_l'] = Kt(t, (0, -.12, -.71, -.38), (.08, -.13, -.62, -.50), (.16, -.13, -.62, -.50), (.25, -.13, -.78, -.22), (.32, -.13, -.85, .02), (.38, -.13, -.84, -.05), (.46, -.13, -.85, .0), (T, -.03, -.8, 0)); S['hang_foot_r'] = Kt(t, (0, .13, -.82, -.10), (.08, .14, -.72, -.36), (.18, .15, -.64, -.48), (.28, .15, -.70, -.38), (.36, .15, -.84, -.02), (.42, .15, -.83, -.07), (.50, .15, -.85, .0), (T, .03, -.8, 0))
    S['at_foot_l'] = way((.62, .92), (0, -.14, .045, -.86), (.62, -.14, .045, -.86), (.75, -.18, .06, -.62), (.90, -.19, .035, -.24), (1.07, -.19, .035, -.20), (1.28, -.19, .035, -.20), (1.37, -.19, .075, -.12), (1.47, *STAND['foot_l']), (T, *STAND['foot_l'])); S['at_foot_r'] = way((.70, .98), (0, .15, .045, -.86), (.68, .15, .045, -.86), (.80, .24, .10, -.56), (.90, .31, .15, -.14), (1.00, .22, .06, .18), (1.05, *STAND['foot_r']), (T, *STAND['foot_r']))
    S['holds_foot_l'] = step(t, .52, .64); S['holds_foot_r'] = step(t, .58, .70); S['flat_foot_l'] = step(t, .66, .88); S['flat_foot_r'] = step(t, .84, 1.02); S['heel_foot_l'] = Kt(t, (0, 130), (.62, 130), (.78, 84), (.92, 56), (1.05, 50), (1.28, 40), (1.47, 0), (T, 0)); S['heel_foot_r'] = Kt(t, (0, 130), (.66, 130), (.82, 70), (.94, 28), (1.05, 0), (T, 0)); S['yaw_foot_l'] = Kt(t, (0, -4), (1.28, -8), (1.47, STAND['yaw_l']), (T, STAND['yaw_l']))
    S['point_foot_l'] = Kt(t, (0, 50), (.6, 62), (.9, 30), (T, 22)); S['point_foot_r'] = Kt(t, (0, 50), (.66, 62), (.9, 20), (T, 22)); S['pole_foot_l'] = Kt(t, (0, -.30, .05, 1), (.6, -.45, .05, 1), (.8, -.7, .1, 1), (1.0, -.30, 0, 1), (T, -.18, .05, 1)); S['pole_foot_r'] = Kt(t, (0, .30, .05, 1), (.6, .45, .05, 1), (.80, 1.0, .25, .6), (.94, .7, .2, .9), (1.05, .30, .1, 1), (T, .18, .05, 1))
    for q, first, late in (('hand_l', 20, .60), ('hand_r', 20, .60), ('foot_l', 15, .60), ('foot_r', 14, .66)): S['k_' + q] = Kt(t, (0, first), (.12, first), (.30, first), (late, 20), (.95, 26), (T, 28))
    if head:
        for x, k, a in (('l', -1, .84), ('r', 1, .84)): S['turns_foot_' + x] = (.75 * step(t, a, a + .16), np.tile(V(k * .22, .1, 1), (len(t), 1)))
    return S


def other(S):
    """The same movement to the other side: left and right change places. What the right hand holds stays in the right hand."""
    M = V(-1, 1, 1); Q = dict(S)
    for k in ('pelvis', 'pull'): Q[k] = S[k] * M
    for k in ('head', 'twist', 'lean'): Q[k] = -S[k]
    for k in ('chest', 'neck'): Q[k] = S[k] * V(1, -1, -1)
    for k in S:
        if k[-2:] in ('_l', '_r') and k[-6:-2] in ('hand', 'foot'):
            v = S[k[:-1] + 'lr'[k[-1] == 'l']]; Q[k] = (-np.asarray(v) if k.startswith('yaw') else v if np.ndim(v) == 1 and not isinstance(v, tuple) else tuple(V(*v) * M) if isinstance(v, tuple) else v * M)
    for x in 'lr': Q['fist_hand_' + x] = S['fist_hand_' + x]
    return Q


def fly_other(S):
    Q = other(S); t = Q['t']
    for x in 'lr': Q['at_foot_' + x] = np.tile(V(*STAND['foot_' + x]), (len(t), 1)); Q['yaw_foot_' + x] = np.full(len(t), STAND['yaw_' + x])
    return Q


def land_other(S):
    """They get up over the right hand and the left foot, which stands where it does at rest: all of it lies a foot's length further back, and the right foot steps forward last."""
    Q = other(S); t = Q['t']; back = STAND['foot_l'][2] - STAND['foot_r'][2]; w = 1 - step(t, 1.02, 1.42)
    for k in ('pelvis', 'at_hand_l', 'at_hand_r'): Q[k] = Q[k] + np.outer(w * back, V(0, 0, 1))
    Q['at_foot_l'] = np.tile(V(*STAND['foot_l']), (len(t), 1)); Q['yaw_foot_l'] = np.full(len(t), STAND['yaw_l']); a = Q['at_foot_r'] + V(0, 0, back); u = step(t, 1.20, 1.46); g = step(t, 1.20, 1.21)[:, None]
    i = int(np.searchsorted(t, 1.20)); path = a[i] + (V(*STAND['foot_r']) - a[i]) * u[:, None] + np.outer(.09 * np.sin(np.pi * u), V(0, 1, 0)); Q['at_foot_r'] = np.where(t[:, None] < 1.20, a, path); Q['heel_foot_r'] = Kt(t, (0, 50), (1.05, 50), (1.22, 44), (1.34, 20), (1.46, 0), (T_ := float(t[-1]), 0)); Q['yaw_foot_r'] = Kt(t, (0, 8), (1.22, 8), (1.44, STAND['yaw_r']), (T_, STAND['yaw_r'])); return Q


def mix(A, B, w):
    """A first, then B."""
    Q = dict(B)
    for k, v in B.items():
        if isinstance(v, np.ndarray) and k != 't': a = np.asarray(A[k], float); Q[k] = a * (1 - w if v.ndim == 1 else (1 - w)[:, None]) + v * (w if v.ndim == 1 else w[:, None])
        elif k in A: Q[k] = A[k]
    return Q


def down_back(T=1.6):
    """Knocked over where they stand: folded by the blow, the feet stay and the seat comes down hard behind them, both hands with it, the left foot flies up. Then up the same way as from lying."""
    B = land_back(0, T); S = base(T); t = S['t']; S['damp'] = .5
    S['pelvis'] = Kt(t, (0, 0, .945, -.02), (.06, 0, .925, -.07), (.16, 0, .83, -.17), (.28, 0, .56, -.29), (.38, 0, .24, -.36), (.415, 0, .13, -.37), (.46, 0, .175, -.38), (.52, 0, .13, -.39), (T, 0, .13, -.39), soft=.8)
    S['tilt'] = Kt(t, (0, 0), (.05, 3), (.14, -8), (.28, -22), (.40, -28), (.44, -36), (.54, -46), (.66, -50), (T, -50), soft=1); S['twist'] = Kt(t, (0, 0), (.14, 5), (.3, -6), (.5, -12), (.68, -34), (T, -40)); S['lean'] = Kt(t, (0, 0), (.3, 3), (.68, 8), (T, 8))
    S['chest'] = Kt(t, (0, 4, 0, 0), (.05, -8, 0, 0), (.12, 28, 4, 0), (.28, 26, 0, 0), (.40, 18, 0, 0), (.445, 40, 0, 0), (.53, 10, 0, 0), (.68, 22, -6, 0), (T, 26, -8, 0), soft=1); S['neck'] = Kt(t, (0, -2, 0, 0), (.05, 12, 0, 0), (.11, 38, 0, 0), (.28, 8, 6, 0), (.41, 12, 0, 0), (.455, 40, 0, 0), (.53, -6, 8, 0), (.68, 24, 6, 0), (T, 28, 6, 0), soft=1)
    S['slump'] = Kt(t, (0, 3), (.12, 18), (.4, 8), (.45, 18), (.7, 14), (T, 16)); S['shrug'] = Kt(t, (0, 2), (.4, 6), (.45, 16), (T, 14)); S['reach'] = Kt(t, (0, 4), (.12, 20), (.34, -10), (T, 4))
    S['hang_hand_l'] = Kt(t, (0, -.16, -.47, .12), (.13, -.26, -.14, .42), (.28, -.46, -.20, -.02), (T, -.36, -.36, -.20)); S['hang_hand_r'] = Kt(t, (0, .16, -.47, .12), (.13, .24, -.18, .42), (.28, .48, -.12, .02), (T, .36, -.36, -.20))
    S['at_hand_l'] = Kt(t, (0, -.42, .05, -.68), (T, -.42, .05, -.68)); S['at_hand_r'] = Kt(t, (0, .40, .05, -.62), (.60, .40, .05, -.62), (.74, .30, .30, -.10), (T, .30, .4, 0)); S['holds_hand_l'] = step(t, .28, .42); S['holds_hand_r'] = step(t, .30, .44); S['palm_hand_l'] = step(t, .32, .43); S['palm_hand_r'] = step(t, .34, .45) * (1 - step(t, .60, .72)); S['yaw_hand_l'] = np.full(len(t), -140.); S['yaw_hand_r'] = np.full(len(t), 140.)
    S['pole_hand_l'] = Kt(t, (0, -.55, -.25, -.8), (.4, -.7, 0, -.7), (T, -.6, .1, -.9)); S['pole_hand_r'] = Kt(t, (0, .55, -.25, -.8), (.4, .7, 0, -.7), (T, .7, 0, -.7)); S['fist_hand_l'] = Kt(t, (0, .35), (.12, .05), (T, .05))
    S['holds_foot_l'] = S['holds_foot_l'] + 1; S['holds_foot_r'] = S['holds_foot_r'] + 1; S['at_foot_l'] = Kt(t, (0, *STAND['foot_l']), (.12, *STAND['foot_l']), (.24, -.17, .10, .14), (.36, -.15, .24, .40), (.43, -.14, .30, .50), (.52, -.14, .14, .56), (.58, -.14, .10, .55), (T, -.14, .10, .54)); S['flat_foot_r'] = np.ones(len(t)); S['flat_foot_l'] = 1 - step(t, .10, .24); S['yaw_foot_l'] = np.full(len(t), STAND['yaw_l']); S['point_foot_l'] = Kt(t, (0, 10), (.3, 6), (T, 22))
    S['pole_foot_l'] = Kt(t, (0, -.18, .05, 1), (.4, -.30, .1, 1), (T, -.30, .1, 1)); return mix(S, B, step(t, .60, .86))


def down_front(T=1.6):
    """Knocked down from behind: onto the left knee and both hands, the head thrown back and then hanging. Then up over the right foot, which never left its place."""
    B = land_front(0, T); S = base(T); t = S['t']; S['damp'] = .5
    S['pelvis'] = Kt(t, (0, 0, .945, -.02), (.06, 0, .92, .05), (.16, 0, .83, .05), (.28, 0, .60, -.01), (.38, 0, .40, -.06), (.42, 0, .345, -.07), (.48, 0, .385, -.07), (.56, 0, .355, -.08), (.70, 0, .355, -.09), (T, 0, .40, -.09), soft=.8)
    S['tilt'] = Kt(t, (0, 0), (.05, -3), (.14, 14), (.28, 38), (.40, 60), (.45, 68), (.55, 64), (.72, 66), (.95, 58), (T, 50), soft=1); S['twist'] = Kt(t, (0, 0), (.14, -5), (.35, 6), (.7, 4), (T, 0)); S['lean'] = Kt(t, (0, 0), (.4, -4), (.7, -3), (T, 0))
    S['chest'] = Kt(t, (0, 4, 0, 0), (.05, 8, 0, 0), (.12, -24, 0, 0), (.28, 0, 0, 0), (.40, -4, 0, 0), (.45, 20, 0, 0), (.55, 4, 0, 0), (.72, 16, 0, 0), (.9, 8, 0, 0), (T, 14, 0, 0), soft=1); S['neck'] = Kt(t, (0, -2, 0, 0), (.05, -10, 0, 0), (.11, -38, 0, 0), (.28, -4, 0, 0), (.40, -14, 0, 0), (.45, 26, 0, 0), (.56, 16, 4, 0), (.74, 30, 0, 0), (.95, 20, 0, 0), (T, 14, 0, 0), soft=1)
    S['slump'] = Kt(t, (0, 3), (.12, 0), (.45, 12), (.6, 6), (T, 14)); S['shrug'] = Kt(t, (0, 2), (.4, 4), (.45, 16), (T, 10)); S['reach'] = Kt(t, (0, 4), (.12, -10), (.36, 18), (T, 12))
    S['hang_hand_l'] = Kt(t, (0, -.16, -.47, .12), (.13, -.34, -.34, -.16), (.28, -.34, -.10, .38), (T, -.2, -.2, .45)); S['hang_hand_r'] = Kt(t, (0, .16, -.47, .12), (.13, .34, -.36, -.12), (.28, .34, -.14, .38), (T, .2, -.2, .45)); S['at_hand_l'] = Kt(t, (0, -.31, .05, .56), (T, -.31, .05, .56)); S['at_hand_r'] = Kt(t, (0, .33, .05, .50), (T, .33, .05, .50))
    S['holds_hand_l'] = step(t, .28, .42); S['holds_hand_r'] = step(t, .29, .43); S['palm_hand_l'] = step(t, .32, .43); S['palm_hand_r'] = step(t, .33, .44); S['yaw_hand_l'] = np.full(len(t), 22.); S['yaw_hand_r'] = np.full(len(t), -22.); S['pole_hand_l'] = Kt(t, (0, -.55, -.25, -.8), (.4, -.8, -.3, -.6), (T, -.8, -.3, -.6)); S['pole_hand_r'] = Kt(t, (0, .55, -.25, -.8), (.4, .8, -.3, -.6), (T, .8, -.3, -.6)); S['fist_hand_l'] = Kt(t, (0, .35), (.12, .05), (T, .05))
    S['holds_foot_l'] = S['holds_foot_l'] + 1; S['holds_foot_r'] = S['holds_foot_r'] + 1; S['flat_foot_l'] = np.ones(len(t)); S['flat_foot_r'] = np.ones(len(t)); S['at_foot_l'] = Kt(t, (0, *STAND['foot_l']), (.10, *STAND['foot_l']), (.20, -.19, .09, -.10), (.32, -.19, .035, -.22), (T, -.19, .035, -.22)); S['heel_foot_l'] = Kt(t, (0, 0), (.08, 10), (.20, 40), (.40, 56), (T, 54)); S['yaw_foot_l'] = Kt(t, (0, STAND['yaw_l']), (.10, STAND['yaw_l']), (.3, -6), (T, -6)); S['heel_foot_r'] = Kt(t, (0, 0), (.10, 0), (.30, 12), (.42, 20), (.6, 14), (1.0, 4), (T, 0))
    return mix(S, B, step(t, .86, 1.10))


def shorter(W, frm, to, less):
    """A clip whose part between two moments takes less time."""
    T = (len(W) - 1) / FPS; t = np.arange(round((T - less) * FPS) + 1) / FPS; k = (to - frm) / (to - frm - less); s = np.where(t < frm, t, np.where(t < to - less, frm + (t - frm) * k, t + less)); s = np.convolve(np.pad(s, 4, 'reflect', reflect_type='odd'), np.full(9, 1 / 9), 'valid') * FPS
    # the turns of the joints are filled in, and the body is built from them again: so no bone changes its length
    b = body(); par = np.array(b.par); up = par >= 0; L = W[:, :, :3, :3].copy(); L[:, up] = np.swapaxes(W[:, par[up], :3, :3], -1, -2) @ W[:, up, :3, :3]
    i = np.clip(np.floor(s).astype(int), 0, len(W) - 2); f = np.clip(s - i, 0, 1)[:, None, None]; Q = L[i] * (1 - f[..., None]) + L[i + 1] * f[..., None]; u, _, v = np.linalg.svd(Q); Q = u @ v
    P = W[i, :, :3, 3] * (1 - f) + W[i + 1, :, :3, 3] * f; out = np.zeros((len(s), b.n, 4, 4)); out[:, :, 3, 3] = 1
    for j in range(b.n):
        if par[j] < 0: out[:, j, :3, :3], out[:, j, :3, 3] = Q[:, j], P[:, j]
        else: out[:, j, :3, :3] = out[:, par[j], :3, :3] @ Q[:, j]; out[:, j, :3, 3] = out[:, par[j], :3, 3] + out[:, par[j], :3, :3] @ np.array(b.t[j])
    ends = [98, 99, 100, 101]; X = W[i] * (1 - f[..., None]) + W[i + 1] * f[..., None]; u, _, v = np.linalg.svd(X[:, ends, :3, :3])            # where the game's own reaching for hands and feet would put them
    if par[1] >= 0: out[:, :, :3, 3] += (P[:, 1] - out[:, 1, :3, 3])[:, None] * (np.arange(b.n) > 0)[None, :, None]        # the hips are where they were
    out[:, ends, :3, :3], out[:, ends, :3, 3] = u @ v, X[:, ends, :3, 3]
    return out


# The way they are thrown, clockwise from where they look: struck from behind they fly ahead (0), from the left to the right (90), from the front backwards (180).
WAYS = {0: ('front', 0), 45: ('front', 45), 90: ('side', 1), 135: ('back', -45), 180: ('back', 0), 225: ('back', 45), 270: ('side', -1), 315: ('front', -45)}


def thrown(what, way):
    kind, how = WAYS[way]
    if kind == 'side': S = (fly_side if what == 'fly' else land_side)(); return S if how > 0 else (fly_other if what == 'fly' else land_other)(S)
    return {'flyfront': fly_front, 'flyback': fly_back, 'landfront': land_front, 'landback': land_back}[what + kind](float(how))


NEARS = (.70, 1.62, .12)                                                                         # thrown near, the getting up is so much shorter: from, to, seconds
CLIPS = {f'{what}-{way}': (lambda what=what, way=way: thrown(what, way)) for way in WAYS for what in ('fly', 'land')} | {'down-back': down_back, 'down-front': down_front}


AIR = 1.5                                                                                       # a flight is never shown longer: after 1.2 s in the air they go over into the game's own fall


def make(n):
    """-> [(name, the joints' places in time)]: the clip, and of a landing the shorter one for Near too."""
    S = CLIPS[n](); W = solve(body(), S); W = W[:round(AIR * FPS) + 1] if n.startswith('fly') else W
    return [(n, W)] + ([(n.replace('land', 'near'), shorter(W, *NEARS))] if n.startswith('land') else []), S['worst'], min(S['elbow_l'][:, 1].min(), S['elbow_r'][:, 1].min()), min(S['knee_l'][:, 1].min(), S['knee_r'][:, 1].min())


def as_file(W, default, parents, key, to):
    """The clip in the game's own format, on the skeleton of today's game. -> bytes, millimetres it is off."""
    from kfc import anim
    ones, b = [tuple(s) for s in default[2]], body()
    fr = [([quat(w[i, :3, :3] if p < 0 else w[p, :3, :3].T @ w[i, :3, :3]).tolist() for i, p in enumerate(parents)], [(w[i, :3, 3] if p < 0 else w[p, :3, :3].T @ (w[i, :3, 3] - w[p, :3, 3])).tolist() for i, p in enumerate(parents)], ones) for w in W]
    data = anim.build(anim.encode(fr, default, key, fps=FPS, loop=False, rot_tol=.00015, pos_tol=.00004)); back = anim.parse(data); assert anim.build(back) == data and back.hierarchy_hash == key; mm = 0.
    for i in range(0, len(W), 5): q, t, _ = anim.sample_frame(back, float(i), default); _, P = b.fk([mat(np.array(x) / np.linalg.norm(x)) for x in q], np.array(t)); mm = max(mm, 1000 * np.abs(np.array(P) - W[i, :, :3, 3]).max())
    assert mm < 2, (to, mm); Path(to).write_bytes(data); return len(data), mm


if __name__ == '__main__':
    out, *names = sys.argv[1:]; os.makedirs(out, exist_ok=True); bins = names[:1] == ['bins']; names = [n for n in CLIPS if not names[bins:] or any(n.endswith('-' + q) or n == q or n.split('-')[0] == q for q in names[bins:])]
    if bins: sys.path.insert(0, str(HERE.parent)); import make_rider_pose as horse; default, parents, key = horse.skeleton(os.environ.get('KILN_GAME_DIR') or sys.exit(__doc__)); assert parents == body().par
    with Pool(4) as pool:
        for n, (all_, worst, el, kn) in zip(names, pool.imap(make, names)):
            if bins:
                to = [f"{out}/clip_rider_thrown_{q.replace('-', '_')}.bin" for q, _ in all_]
                for f, (size, mm) in zip(to, pool.starmap(as_file, [(W, default, parents, key, f) for (_, W), f in zip(all_, to)])): print(f'{Path(f).name}: {size} bytes, {mm:.2f} mm off', flush=True)
            else:
                for q, W in all_: np.savez(f'{out}/{q}.npz', W=W.astype('f4'), loop=False)
            W = all_[0][1]; v = np.linalg.norm(np.diff(W[:, :, :3, 3], axis=0), axis=2) * FPS; j = int(v.max(0).argmax()); R = W[:, :, :3, :3]; w = np.degrees(np.arccos(np.clip((np.einsum('tjki,tjki->tj', R[:-1], R[1:]) - 1) / 2, -1, 1))) * FPS; k = int(w.max(0).argmax())
            print(f'{n:10} {(len(W) - 1) / FPS:.2f} s, leg {worst["leg"]:.2f}, fastest joint {j} {v[:, j].max():.0f} m/s at {v[:, j].argmax() / FPS:.2f}, turns fastest {k} {w[:, k].max():.0f} deg/s at {w[:, k].argmax() / FPS:.2f}, elbows {el:.2f}, knees {kn:.2f}', flush=True)
