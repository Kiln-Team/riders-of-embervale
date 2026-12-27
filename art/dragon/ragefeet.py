# SPDX-License-Identifier: MIT
"""The hind legs in the rage's way up, anew (left and right were never more than five degrees apart).
ragefeet.py <folder of the clips>          reads rage_launch.npz and rage_top.npz there, which stay as they are, and writes rage_launch_feet.npz and rage_top_feet.npz beside them
ragefeet.py <folder> check                 what is the same to the last bit, how hard the legs jerk, how far left and right are apart
Hips, thighs, shins, feet and toes are laid over the accepted clips; body, wings, neck, head and tail keep every bit, and so does her first picture, the last one of the launch, the first one of the top, and all from where `bomb` takes over.
On the ground both feet stand where they stood. The knees stretch, then the ankles snap through, the toes roll off last, the right foot a little before the left (PUSH). From there each leg is three heavy pieces and loose toes, one hanging on the next.
What moves them: her muscles, which want something else on either side and not at the same moment (WANTS), and what her body does to them, worked out from the clip and the course: she shoots up and they stay behind, she is braked and they fly ahead, she tips over and they come after, and the faster she goes the harder the air lays them along her.
Seconds: 0 is the first stroke (-12 on the film's clock); the top begins at 3.6."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pchip, chargefilm as F, charge as C, standing as S                                      # noqa: F401
from flight import HZ, FPS, sm
from ground import path, blend
from rig import A, nose_up, to_left, unit, between
from storm import G_

r = S.r; UP, HANGS = C.UP, C.HANGS; END = UP + HANGS; deg, rad = np.degrees, np.radians
PIECES = 'thigh_', 'lower_leg_', 'hind_foot_'; LEG = {x: [i for i, n in enumerate(r.names) if n.endswith('_' + x) and n.startswith((*PIECES, 'toe'))] for x in 'LR'}
FREE = [(0, 1), (3.20, 1), (3.58, 0), (3.62, 0), (3.92, 1), (6.02, 1), (END - .04, 0), (END + 1, 0)]                                       # how much of the new movement counts; 0: the accepted one, bit for bit
LEAVES = dict(L=25, R=23)                                                                    # the picture in which a foot's last toe leaves the ground
PUSH = dict(L=[(0, 34), (.20, 33), (.30, 28), (.355, 18), (.39, 4), (.42, -12)], R=[(0, 34), (.15, 33), (.25, 27), (.31, 15), (.35, 0), (.385, -14)])     # how the foot stands, degrees forward from straight down: first the knee stretches, then the ankle
ROLLS, PRESS = .045, [(0, 0), (.05, 0), (.17, 7), (.30, 9), (.42, 9)]                              # in the last so many seconds the ball comes up over the toes; how far the toes go apart under her weight
# what the muscles want: second, thigh, shin, foot (degrees forward from straight down out of her belly), outwards, toes curled in (minus: spread, claws open), toes apart
WANTS = dict(
    L=[(0, -80, -98, -116, 9, -4, 9), (.52, -84, -100, -120, 9, -2, 6), (.70, -93, -111, -124, 8, 18, 0), (1.12, -4, -50, -40, 15, 2, 5), (1.42, -20, -70, -62, 14, 6, 4), (1.70, -92, -104, -112, 9, 20, 0), (1.92, -102, -116, -124, 9, 33, -5), (2.34, -83, -100, -98, 9, 34, -5), (2.78, -94, -105, -106, 9, 32, -5), (3.20, -76, -96, -94, 9, 32, -4), (3.60, -68, -92, -84, 9, 30, -2),
       (3.84, -30, -64, -58, 14, 12, 3), (4.14, 13, -30, -30, 21, 2, 8), (4.64, -38, -80, -78, 22, -2, 11), (5.12, 13, -32, -36, 20, -4, 9), (5.55, -10, -54, -52, 17, 4, 6), (5.95, -44, -72, -66, 13, 18, 1), (6.30, -66, -91, -84, 10, 33, -2), (END, -68, -92, -84, 9, 34, 0)],
    R=[(0, -78, -100, -112, 9, -4, 9), (.48, -80, -100, -116, 9, -2, 6), (.80, -95, -115, -124, 8, 18, 0), (1.27, -28, -76, -64, 12, 4, 3), (1.54, -40, -88, -80, 12, 9, 2), (1.83, -80, -110, -112, 9, 22, 0), (2.08, -93, -120, -124, 9, 34, -5), (2.52, -93, -106, -104, 8, 34, -5), (2.96, -80, -98, -98, 9, 34, -5), (3.24, -80, -94, -98, 9, 33, -4), (3.60, -68, -92, -84, 9, 30, -2),
       (3.98, -50, -82, -76, 12, 16, 2), (4.40, -12, -58, -60, 17, 7, 6), (4.84, 13, -32, -36, 19, -2, 10), (5.30, -34, -76, -70, 20, -4, 10), (5.74, 7, -40, -40, 18, 1, 7), (6.10, -40, -72, -60, 14, 14, 2), (6.40, -66, -91, -84, 10, 33, -1), (END, -68, -92, -84, 9, 34, 0)])
HOLDS = [(0, 1.7), (.62, 1.6), (.86, .8), (1.45, .8), (1.75, 1.1), (3.2, 1.3), (3.6, 1.2), (3.9, .72), (5.5, .72), (6.0, 1.1), (6.3, 1.7), (END, 1.9)]     # how firmly they hold it: loose where she hangs, firm where she kicks and where she draws them in
OWN, DAMP = (6.6, 5.6, 5.4, 5.5, 5.0, 4.5), (.62, .52, .50, .85, .75, .85)                     # how fast each piece answers (radians a second; slow: they are heavy), and how soon it is quiet
PUSHED, AIR, MOST = (9., 14., 14.), .012, 42.                                               # what a push of her body does to thigh, shin and foot; the air; more than that no push counts, metres a second squared


def world(CL):
    """Second, her pelvis' turn, the middle of her hips in metres of the game."""
    t = np.arange(-.3, END + .3, 1 / FPS); X = []; D = []; a, b, p = r.i('thigh_L'), r.i('thigh_R'), r.i('pelvis')
    for s in t: q = F.pose(CL, s - 12.); D.append(q[0][p]); X.append((q[1][a] + q[1][b]) * .5 * G_)
    return t, A(D), A(X)


def soften(x, seconds, hz): n = max(int(3 * seconds * hz), 1); g = np.exp(-.5 * (np.arange(-n, n + 1) / (seconds * hz)) ** 2); g /= g.sum(); return np.stack([np.convolve(np.pad(v, n, 'edge'), g, 'valid') for v in A(x, float).T], 1)


def swing(CL, begins):
    """The legs' angles over time: (seconds, {side: (time, 6)}), as in WANTS. begins: {side: (second, angles, degrees a second)} as the push leaves them."""
    t, D, X = world(CL); v = soften(np.gradient(X, 1 / FPS, axis=0), .03, FPS); a = soften(np.gradient(v, 1 / FPS, axis=0), .045, FPS); inside = lambda w: np.einsum('tba,tb->ta', D, w)[:, 1:]; most = lambda w, m: w / (1 + (np.linalg.norm(w, axis=1, keepdims=True) / m) ** 2) ** .5
    speed = np.linalg.norm(v, axis=1, keepdims=True); feels = most(inside(A((0, -9.81, 0.)) - a), MOST) + most(inside(-v * speed) * AIR, 1.4 * MOST); nose = soften(deg(np.unwrap(np.arctan2(D[:, 1, 2], D[:, 1, 1])))[:, None], .05, FPS)[:, 0]; turns = np.gradient(np.gradient(nose, 1 / FPS), 1 / FPS)
    T = np.arange(int(round((END + .2) * HZ))) / HZ; on = lambda y: np.interp(T, t, y); fu, fa, tu = on(feels[:, 0]), on(feels[:, 1]), np.clip(on(turns), -500, 500); firm = path(T, HOLDS); out = {}
    for k, x in enumerate('LR'):
        want = path(T, WANTS[x], .05); go = np.gradient(want, 1 / HZ, axis=0); t0, y, w = begins[x]; y, w = y.copy(), w.copy(); Y = np.empty_like(want); share = (1., .94) [k]; own = A(OWN) * (1., .95)[k]
        for i in range(len(T)):
            if T[i] < t0: Y[i] = y; continue
            o = own * firm[i]; f = o * o * (want[i] - y) + 2 * A(DAMP) * o * (go[i] * .6 - w); s, c = np.sin(rad(y[:3])), np.cos(rad(y[:3])); f[:3] += A(PUSHED) * share * (fu[i] * s + fa[i] * c) - tu[i] * A((.30, .45, .60)); f[1] += 5. * (w[0] - w[1]); f[2] += 6. * (w[1] - w[2]); f[4] += 4.5 * np.clip(w[2], -160, 160)      # each piece is dragged along by the one it hangs on, and the toes stay behind the foot
            knee = y[1] - (y[0] - 6.); f[1] -= 160. * max(knee, 0) + 9 * w[1] * (knee > 0); f[0] += 60. * max(knee, 0); high = y[2] - (y[1] + 62.); f[2] -= 160. * max(high, 0); deep = (y[1] - 26.) - y[2]; f[2] += 160. * max(deep, 0)      # a knee doesn't bend forward, an ankle only so far
            w = w + f / HZ; y = y + w / HZ; Y[i] = y
        out[x] = Y
    return T, out


def turns_of(Q): L = F.qR(Q); D = np.zeros_like(L); [D.__setitem__(i, L[i] if p < 0 else D[p] @ L[i]) for i, p in enumerate(r.parent)]; return D @ REST.transpose(0, 2, 1)


REST = F.REST; REL = A([REST[i] if p < 0 else REST[p].T @ REST[i] for i, p in enumerate(r.parent)]); ALONG = {i: r.dir(r.names[i]) for x in 'LR' for i in LEG[x][:3]}; ALONG_TOE = {x: r.dir(f'toe2_2_{x}') for x in 'LR'}
def quat(R):
    """The turn as x y z w."""
    K = A([[R[0, 0] - R[1, 1] - R[2, 2], 0, 0, 0], [R[0, 1] + R[1, 0], R[1, 1] - R[0, 0] - R[2, 2], 0, 0], [R[0, 2] + R[2, 0], R[1, 2] + R[2, 1], R[2, 2] - R[0, 0] - R[1, 1], 0], [R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], np.trace(R)]]) / 3; return np.linalg.eigh(K)[1][:, -1]


def pushed(x, n, Q, X):
    """One leg while its foot stands: where every piece of it points, in the clip's own frame; hips and the place of the foot are the accepted ones."""
    t = n / FPS; D = turns_of(Q[n].astype(float)); N = nose_up(float(C.nose_goes(t))); s = 1 if x == 'L' else -1; M = X[n].astype(float); W = np.zeros((len(M), 3)); L = F.qR(Q[n].astype(float)); K = np.zeros((len(M), 3, 3))
    for i, p in enumerate(r.parent): K[i] = L[i] if p < 0 else K[p] @ L[i]; W[i] = M[i] if p < 0 else W[p] + K[p] @ M[i]
    th, sh, ft = LEG[x][:3]; b, tip = r.i(f'toe2_1_{x}'), r.i(f'toe2_3_{x}'); D = N @ D; W = (W - F.PIVOT) @ N.T + F.PIVOT + (0, float(C.height(t)) / G_, 0); STAND.update({x: (D.copy(), W.copy())} if n <= STOOD else {}); D0, W0 = STAND[x]      # from STOOD on the accepted foot is on its way up; mine still stands where it stood
    g = float(sm((t - .04) / .12)); u = W[b] - W[ft]; was = deg(np.arctan2(u[2], -u[1])); E = nose_up(g * (float(path(A([t - 1, t]), PUSH[x], .02)[1]) - was)); roll = nose_up(-13. * float(sm((t - LEAVES[x] / FPS + ROLLS) / ROLLS))); ahead = W0[tip] - W0[b]; at = W0[b] + ahead - roll @ ahead
    ankle = at - E @ u; a, c = np.linalg.norm(W[sh] - W[th]), np.linalg.norm(W[ft] - W[sh]); k = ankle - W[th]; l = np.linalg.norm(k); e = k / l; most = .995 * (a + c); short = max(l - most, 0); l = min(l, most); knee = W[sh] - W[th]; pole = unit(knee - e * (knee @ e)); v = (a * a + l * l - c * c) / (2 * a * l); ankle = W[th] + e * l; kn = W[th] + a * (e * v + pole * np.sqrt(max(1 - v * v, 0))); new = {}
    new[th] = between(unit(W[sh] - W[th]), unit(kn - W[th])) @ D[th]; new[sh] = between(unit(W[ft] - W[sh]), unit(ankle - kn)) @ D[sh]; new[ft] = E @ D[ft]; more = float(np.interp(t, *zip(*PRESS)))
    for i in LEG[x][3:]: new[i] = roll @ to_left(OUT[int(r.names[i][3])] * s * more) @ D0[i]
    return {i: N.T @ v for i, v in new.items()}, short


STAND, STOOD = {}, 21                                                                        # .35 s: the last picture in which the accepted feet stand quite still
def leaves(Q, X):
    """-> {side: (second, angles, degrees a second)} at the moment a foot is off the ground, and the pictures before it."""
    out, new = {}, {}
    for s, x in ((1, 'L'), (-1, 'R')):
        A_ = []; k = LEAVES[x]
        for n in range(k + 1):
            N, short = pushed(x, n, Q, X); new[x, n] = N; B = turns_of(Q[n].astype(float))[r.i('pelvis')]; u = [B.T @ N[i] @ ALONG[i] for i in LEG[x][:3]]; q = B.T @ N[r.i(f'toe2_2_{x}')] @ ALONG_TOE[x]; A_.append([deg(np.arctan2(v[2], -v[1])) for v in u] + [deg(np.arcsin(np.clip(s * u[0][0], -1, 1))), 0., 0.])
            if short > .02: print(f'  {x} {n / FPS:.3f} s: the leg is {short:.2f} m too short')
        ground_o = [deg(np.arcsin(np.clip(s * w[0], -1, 1))) for w in u]; new['out', x] = A(ground_o) - ground_o[0] * A((1., .25, .10))
        A_ = A(A_); v = (A_[k] - A_[k - 2]) * FPS / 2; y = A_[k].copy(); y[4], y[5] = -14., 9.; v[3:] = 0; out[x] = k / FPS, y, np.clip(v, -700, 700)
    return out, new


def laid(name, begins, T, Y, Q, ground):
    """The accepted clip with the new legs."""
    Q = Q.copy(); P = r.i('pelvis'); aim = lambda s, a, o: A((s * np.sin(rad(o)), -np.cos(rad(a)) * np.cos(rad(o)), np.sin(rad(a)) * np.cos(rad(o))))
    for n in range(len(Q)):
        t = begins + n / FPS; g = float(np.interp(t, *zip(*FREE))); g = float(sm(g))
        if g <= 0 or n == 0 or name == 'rage_launch' and n >= round(UP * FPS) or name == 'rage_top' and n >= round(HANGS * FPS): continue
        D = turns_of(Q[n].astype(float)); B = D[P]
        for s, x in ((1, 'L'), (-1, 'R')):
            y = A([np.interp(t, T, c) for c in Y[x].T]); N = {}; stands = name == 'rage_launch' and n <= LEAVES[x]
            if stands: N = ground[x, n]
            soon = 0. if name != 'rage_launch' else 1 - float(sm((t - LEAVES[x] / FPS) / .16)); last = ground.get((x, LEAVES[x]))      # out of the way they stood they come into the way they hang
            for k, i in enumerate(LEG[x][:3]) if not stands else ():
                u = B.T @ D[i] @ ALONG[i]; a0, o0 = deg(np.arctan2(u[2], -u[1])), deg(np.arcsin(np.clip(s * u[0], -1, 1))); o1 = y[3] * (1., .25, .10)[k] + soon * ground['out', x][k]; N[i] = B @ between(u, aim(s, a0 + g * (y[k] - a0), o0 + g * (o1 - o0))) @ B.T @ D[i]
            for i in LEG[x][3:] if not stands else ():
                a, j = int(r.names[i][3]), int(r.names[i][5]); p = r.parent[i]; late = LATE[a] + .035 * (j - 1); c = float(np.interp(t - late, T, Y[x][:, 4])) + OWN_WAY[a] * (1 - soon); o = float(np.interp(t - late, T, Y[x][:, 5])); bent = nose_up((-c if a < 4 else c * .8) * (.8 + .25 * j) * .6); new = bent if j > 1 else to_left(OUT[a] * s * o) @ bent
                if soon > 0: new = blend(new, last[p].T @ last[i], soon)
                N[i] = N[p] @ blend(D[p].T @ D[i], new, g)
            for i in LEG[x]: p = r.parent[i]; Dp = N.get(p, D[p]); q = quat((Dp @ REST[p]).T @ N[i] @ REST[i]); Q[n, i] = (q * (1 if q @ Q[max(n - 1, 0), i] >= 0 else -1)).astype('f4')
    return Q


OUT = {a: float(np.sign(round((r.head[r.i(f'toe{a}_3_L')] - r.head[r.i(f'toe{a}_1_L')])[0] - (r.head[r.i('toe2_3_L')] - r.head[r.i('toe2_1_L')])[0], 3))) for a in (1, 2, 3, 4)}; OUT[4] = 0.      # which toe goes outwards when they are spread
LATE, OWN_WAY = {1: .05, 2: 0., 3: .10, 4: .03}, {1: 3., 2: 0., 3: -4., 4: 2.}                    # no two toes move as one: seconds one is behind, degrees it is more or less bent
CLIPS = ('rage_launch', 0.), ('rage_top', UP)


def make(W):
    CL = {n: F.Clip(W, n) for n, *_ in F.COURSE if os.path.exists(f'{W}/{n}.npz')}; z = np.load(f'{W}/rage_launch.npz'); begins, ground = leaves(z['Q'], z['X']); T, Y = swing(CL, begins); print({k: (round(v[0], 3), v[1].round(), v[2].round()) for k, v in begins.items()})
    for name, begins in CLIPS: z = dict(np.load(f'{W}/{name}.npz')); z['Q'] = laid(name, begins, T, Y, z['Q'], ground); np.savez(f'{W}/{name}_feet.npz', **z)
    return T, Y


def check(W):
    angle = lambda p, q: deg(2 * np.arccos(np.clip(np.abs((p.astype(float) * q).sum(-1)), 0, 1))); mine = sorted(LEG['L'] + LEG['R']); rest = [i for i in range(len(r.names)) if i not in mine]
    for name, begins in CLIPS:
        a, b = np.load(f'{W}/{name}.npz'), np.load(f'{W}/{name}_feet.npz'); same = (a['Q'] == b['Q']).all((1, 2)); k = round((UP if name == 'rage_launch' else HANGS) * FPS); print(f"{name}: {len(b['Q'])} pictures; places the same {np.array_equal(a['X'], b['X'])}; every other joint the same {np.array_equal(a['Q'][:, rest], b['Q'][:, rest])}; whole pictures the same up to {np.argmin(same) - 1 if not same.all() else 'all'} and from {len(same) - np.argmin(same[::-1])} (the end is {k})")
        for tag, z in (('before', a), ('after', b)): v = angle(z['Q'][1:, mine], z['Q'][:-1, mine]) if 0 else angle(z['Q'][1:], z['Q'][:-1])[:, mine]; j = np.abs(np.diff(v, axis=0)); m = np.unravel_index(j.argmax(), j.shape); w = np.unravel_index(v.argmax(), v.shape); print(f'  {tag}: hardest jerk {j[m]:.1f} degrees at {m[0] / FPS + begins:.2f} s ({r.names[mine[m[1]]]}), fastest {v[w]:.1f} a picture at {w[0] / FPS + begins:.2f} s ({r.names[mine[w[1]]]})')


if __name__ == '__main__':
    if sys.argv[2:3] != ['check']: make(sys.argv[1])
    check(sys.argv[1])
