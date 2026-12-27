# SPDX-License-Identifier: MIT
"""Her head goes where a rider's fire goes. aim.py <folder of ride clips> <command> ...

Her body flies on in the clips she has (ride.py); from neck_007 to the head, the part ahead of the rider, she aims. Three things are put on top of each other, as in the game:
  burn_<loop>   the ride clip once more, but neck_007 to head hold still in her own axes: her mouth looks straight ahead and HOME degrees down, whatever breast and wings do under it and however she leans
  the aim       still pictures for a layer that adds: her mouth to one of SIDES and one of HEIGHTS; between them the game mixes
  the breath    jaws, tongue, throat, breast and the push back in the neck, a layer that adds as well
side = asin(x), height = atan2(y, z) of the way the fire goes in her own axes (x right, y up, z ahead): they never flip, also with her nose up and the fire going back under her."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, play, show
from flight import sm
from rig import A

r = show.dragon().rig; Z = show.dragon().size; REST = r.rest()[:, :3, :3]
JOINTS = [f'neck_{i:03d}' for i in range(7, 13)] + ['head']; J = [r.i(n) for n in JOINTS]; HOLDS = r.i('neck_006')
BEND = A((9, 11, 13, 14, 14, 13, 12.)); PART = np.r_[0, np.cumsum(BEND) / BEND.sum()]          # how the whole turn is shared out over neck_007 ... head: a bow, not a kink
UP = A((3, 0, -1, -4, 17, 18, 17.)); PART_UP = np.r_[0, np.cumsum(UP) / UP.sum()]              # upwards the front of the neck does more of it: the mane on neck_010 leaned into the rider's hands and face
HOME = -20.                                                                                 # degrees: where her mouth looks in every burn_ clip, as in the glide
SIDES, HEIGHTS = (-70., -45., -22., 0., 22., 45., 70.), (-105., -80., -55., -20., 5., 30.)
SIDE_AT, HEIGHT_AT = (lambda s: 4 + s / 70.), (lambda h: (h - HOME) / 45.)                  # the two numbers of the graph while she burns: `ridden` and `climb`
EVENS = (1., .5, .15, 0., 0., 0., 0., 0.)                                                  # how much of what breast and stroke do to neck_006 is left at neck_006, 007, ... : two and a bit take it out


def turn(v):
    """rotation vectors (radians) -> matrices"""
    v = np.asarray(v, float); a = np.linalg.norm(v, axis=-1)[..., None, None]; k = v / np.maximum(a[..., 0], 1e-12); K = np.zeros((*v.shape[:-1], 3, 3)); K[..., 0, 1], K[..., 0, 2], K[..., 1, 0], K[..., 1, 2], K[..., 2, 0], K[..., 2, 1] = -k[..., 2], k[..., 1], k[..., 2], -k[..., 0], -k[..., 1], k[..., 0]
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def vector(R):
    """the other way round"""
    c = np.clip((np.trace(R, axis1=-2, axis2=-1) - 1) / 2, -1, 1); a = np.arccos(c); v = np.stack([R[..., 2, 1] - R[..., 1, 2], R[..., 0, 2] - R[..., 2, 0], R[..., 1, 0] - R[..., 0, 1]], -1); return v * (np.where(a > 1e-6, a / np.maximum(2 * np.sin(a), 1e-9), .5))[..., None]


def quats(R):
    """matrices -> x y z w"""
    a = lambda i, j: R[..., i, j]; z = np.zeros(R.shape[:-2]); K = np.stack([a(0, 0) - a(1, 1) - a(2, 2), z, z, z, a(0, 1) + a(1, 0), a(1, 1) - a(0, 0) - a(2, 2), z, z, a(0, 2) + a(2, 0), a(1, 2) + a(2, 1), a(2, 2) - a(0, 0) - a(1, 1), z, a(2, 1) - a(1, 2), a(0, 2) - a(2, 0), a(1, 0) - a(0, 1), a(0, 0) + a(1, 1) + a(2, 2)], -1).reshape(*R.shape[:-2], 4, 4) / 3; Q = np.linalg.eigh(K)[1][..., 3]; return Q * np.where(Q[..., 3:] < 0, -1, 1)


def mats(q):
    x, y, z, w = np.moveaxis(np.asarray(q, float), -1, 0); return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*q.shape[:-1], 3, 3)


T = lambda R: np.swapaxes(R, -1, -2)
def stands(Q, X):
    """How neck_006 and the seven joints ahead of it lie in her own axes. -> [picture, 8, 3, 3]"""
    return play.matrices(np.asarray(Q, float), np.asarray(X, float))[:, [HOLDS] + J, :3, :3] @ REST[[HOLDS] + J]


FIRE = REST[J[-1]].T @ r.dir('mouth_fire'); FIRE = FIRE / np.linalg.norm(FIRE)              # the way of the fire in the head's own axes
def way(side, height): s, h = np.radians(side), np.radians(height); return A((-np.sin(s), np.cos(s) * np.sin(h), np.cos(s) * np.cos(h)))      # x of the model is her left
def says(d): return np.degrees(np.arcsin(np.clip(-d[..., 0], -1, 1))), np.degrees(np.arctan2(d[..., 1], d[..., 2]))
def arc(a, b): v = np.cross(a, b); n = np.linalg.norm(v); return v / max(n, 1e-12) * np.arctan2(n, a @ b)


def home(W):
    """neck_006 to head as the glide carries them, the same on both sides, the mouth straight ahead and HOME degrees down. -> [8, 3, 3]"""
    z = np.load(f'{W}/ride_glide.npz'); R = stands(z['Q'][:-1:4], z['X'][:-1:4]).mean(0) @ T(REST[[HOLDS] + J]); S = np.diag((-1., 1, 1)); R = R + S @ R @ S; u, _, v = np.linalg.svd(R); R = u @ v @ REST[[HOLDS] + J]; a = arc(R[-1] @ FIRE, way(0, HOME)); return np.stack([turn(a * p) @ x for p, x in zip(PART, R)])


def aimed(H, side, height):
    """The same eight with her mouth there: one bow in the plane between home and aim, no twist in the neck."""
    a = arc(H[-1] @ FIRE, way(side, height)); w = sm((height - HOME) / 20.) * (1 - sm((abs(side) - 22.) / 23.)); return np.stack([turn(a * p) @ x for p, x in zip(PART * (1 - w) + PART_UP * w, H)])


def under(R): return T(R[..., :-1, :, :]) @ R[..., 1:, :, :]                                 # each of the seven under the one before it


def follows(side):
    """What the layer `ridden` already turns there: clips.follow"""
    h = np.radians([clips.FOLLOW[n] for n in JOINTS]) * -side / 70.; return turn(np.stack([0 * h, h, 0 * h], 1))


def adds(H, side, height):
    """What the aim's layer has to add at one of its places, after the head has been turned by `ridden`. -> quaternions of the seven"""
    return quats(T(follows(side)) @ T(under(H)) @ under(aimed(H, side, height)))


STOOPS = dict(hover=A((0, 2, 5, 8, 11, 6, 0, 0.)))                                        # degrees: hanging in the air her neck comes up under the rider, and the mane on neck_010 would stand in their face: there she carries its middle lower while she burns, the mouth where it is
def steady(Q, X, H, stoop=np.zeros(8)):
    """A ride clip with neck_007 to head held still in her own axes."""
    Q = np.array(Q, float); E = vector(stands(Q, X)[:, 0] @ T(H[0])); R = np.stack([turn(E * g) @ turn(A((np.radians(s), 0, 0))) @ h for g, s, h in zip(EVENS, stoop, H)], 1); R[:, 0] = turn(E) @ H[0]; q = quats(under(R)); d = np.sign((q[1:] * q[:-1]).sum(-1, keepdims=True)); q[1:] *= np.cumprod(np.where(d == 0, 1, d), 0); Q[:, J] = q; return Q


SPINES = dict(spike_4=2, spike_5=3)                                                         # the two long spines before the rider hang on neck_008 and neck_009 (their places in the eight) and are nearly 3 m long: laid flat under the layer `ridden`, they would come out at her throat when the neck bends up
def spines(H, side, height):
    """What the aim adds to them: they keep lying as they do on the straight neck, against the part of it that carries the rider. -> {spine: quaternion}"""
    if 'q' not in LAID: q, _ = clips.ridden(); LAID['q'] = {n: mats(q[0][r.i(n)].astype(float)) for n in SPINES}
    M = aimed(H, side, height); w = 1 - .6 * sm((HOME - height) / 40.); return {n: quats(T(LAID['q'][n]) @ T(M[k]) @ turn(vector(H[k] @ T(M[k])) * w) @ M[k] @ LAID['q'][n]) for n, k in SPINES.items()}      # less of it when she looks down: there they come free of the neck by themselves


LAID = {}
def grid(H): return np.stack([[adds(H, s, h) for h in HEIGHTS] for s in SIDES])
def between(N, side, height):
    """The aim's layer as the game mixes it at any place, neighbours in a straight line. -> quaternions of the seven"""
    def at(v, L): k = int(np.clip(np.searchsorted(L, v) - 1, 0, len(L) - 2)); return k, np.clip((v - L[k]) / (L[k + 1] - L[k]), 0, 1)
    i, u = at(side, SIDES); k, w = at(height, HEIGHTS); mix = lambda a, b, t: (lambda q: q / np.linalg.norm(q, axis=-1, keepdims=True))(a * (1 - t) + np.where((a * b).sum(-1, keepdims=True) < 0, -b, b) * t)
    return mix(mix(N[i, k], N[i, k + 1], w), mix(N[i + 1, k], N[i + 1, k + 1], w), u)


def with_aim(Q, H, N, side, height):
    """A burn_ clip as the game shows it with her mouth there."""
    Q = np.array(Q, float); f = quats(follows(side)); Q[:, J] = quats(mats(Q[:, J]) @ mats(f) @ mats(between(N, side, height))); return Q


# ---- the breath: a layer that adds to the glide's first picture, so its pictures hold that one plus what the fire does to her
JAW, SHUTS = 36., 2.                                                                        # degrees open while she burns, as in the wild one's fire, and shut
MOUTH = ['jaw'] + [f'tongue_{i}' for i in range(1, 5)] + ['lip_corner_L', 'lip_corner_R', 'throat_1', 'throat_2', 'throat_3']; BREAST = ['ribs_L', 'ribs_R', 'belly']; LIDS = ['eyelid_upper_L', 'eyelid_lower_L', 'eyelid_upper_R', 'eyelid_lower_R']
BOW = A((1, .8, .3, -.2, -.6, -.7, -.6)); ROLLS = A((0, 0, .04, .12, .20, .28, .36)); YAWS = A((0, 0, 0, .15, .2, .3, .35))      # BOW: degrees each joint gives when the neck is gathered by one; the sum is none, the mouth stays on its way
BURNS, LONGEST, SHAKES = 3., 12., 1.5                                                       # seconds: the loop, the beginning (with the loop's breath after it for as long as anybody holds the key), the end


def waves(t, *parts):
    """a sum of sines that comes round after BURNS: (how often in it, how much, when)"""
    return sum(m * np.sin(2 * np.pi * (n * t / BURNS + at)) for n, m, at in parts)


def burns(t):
    """What works in her while the fire goes: strokes of pressure out of breast and neck into the mouth, about two a second, none like the other."""
    def stroke(u): return (.5 + .5 * np.sin(2 * np.pi * 6 * u / BURNS + 1.1 * np.sin(2 * np.pi * u / BURNS))) ** 1.6 * (1 + .22 * np.sin(2 * np.pi * 2 * u / BURNS + 1.))
    s = stroke; shiver = waves(t, (23, .6, 0), (29, .4, .3)); g = .9 + 1.0 * s(t - .16) + .28 * shiver; return dict(jaw=JAW - .6 + 2.2 * s(t - .15) + .45 * shiver, open=np.ones_like(t), throat=np.stack([.35 + .85 * s(t - d) for d in (.13, .07, 0.)], 1), breast=-.5 - .8 * s(t + .08) + .25 * np.sin(2 * np.pi * t / BURNS), gather=g, roll=waves(t, (4, .5, 0), (7, .35, .2)), yaw=waves(t, (5, .3, .4), (3, .3, 0)), lids=.30 + .06 * s(t), lick=np.stack([k * (waves(t - .03 * k, (11, 1.3, 0), (17, .9, .4))) for k in range(1, 5)], 1), lags=0.)


def begins(t):
    """The key goes down: head and neck are drawn back and up, the breast fills, the throat swells, the jaws come open; at .35 s, with the first flame, all of it goes forward into it."""
    from flight import keys
    B = burns(t); w = sm((t - .42) / .4); S = dict(jaw=keys(t, [(0, SHUTS), (.06, 3), (.16, 12), (.27, 29), (.37, 41), (.52, 37), (.8, 36)]), open=sm(t / .32), throat=np.stack([keys(t, [(0, 0), (.14 + d, .3), (.30 + d, 1.5), (.44 + d, .8), (.8, .7)]) for d in (.04, .02, 0)], 1), breast=keys(t, [(0, 0), (.22, 2.), (.34, 1.4), (.56, -1.3), (.9, -.8)]), gather=keys(t, [(0, 0), (.21, 7), (.28, 6.5), (.46, -2.4), (.70, 2.2), (.95, 1.3)]), roll=0 * t, yaw=0 * t, lids=keys(t, [(0, 0), (.3, .05), (.42, .45), (.8, .32)]), lick=np.zeros((len(t), 4)), lags=0.)
    return {k: S[k] + (B[k] - S[k]) * (w[:, None] if np.ndim(B[k]) == 2 else w) for k in S}


def ends(t):
    """The key is let go: the last of it goes out, the jaws clap shut at .36 s, she draws breath and shakes it off, the head after the neck."""
    from flight import keys
    on = sm((t - .40) / .14) * (1 - sm((t - .78) / .60)); f = 2.7; return dict(jaw=keys(t, [(0, JAW), (.09, 37), (.35, 1.2), (.44, 4.5), (.58, SHUTS)]) + 1.2 * on * np.sin(2 * np.pi * 2 * f * (t - .4)) ** 2, open=1 - sm((t - .08) / .26), throat=np.stack([keys(t, [(0, .7), (.10, 1.0), (.36 - d, 0)]) for d in (0, .04, .08)], 1), breast=keys(t, [(0, -.8), (.14, -1.2), (.62, 1.5), (1.1, -.2), (1.5, 0)]), gather=keys(t, [(0, 1.3), (.13, 2.6), (.40, -3.2), (.74, 1.), (1.15, 0)]), roll=21. * on * np.sin(2 * np.pi * f * (t - .40)), yaw=10. * on * np.sin(2 * np.pi * f * (t - .40) + 1.9), lids=keys(t, [(0, .32), (.30, .35), (.42, 1.), (.62, 1.), (.86, .1), (1.1, 0)]), lick=np.zeros((len(t), 4)), lags=.035)


def lying(S, t, W, M):
    """What burns, begins and ends say, as a clip. M: today's fire, for how the open mouth looks. -> Q, X"""
    from rig import nose_up, lean_left, to_left
    from stances import blink
    g = np.load(f'{W}/glide.npz'); q0 = clips.still(g['Q'][:1])[0].astype(float); x0 = g['X'][0].astype(float); n = len(t); Q, X = np.repeat(q0[None], n, 0), np.repeat(x0[None], n, 0); mq, mx = M['Q'][30].astype(float), M['X'][30].astype(float); up = lambda a: np.stack([nose_up(x) for x in np.ravel(a)]); P = lambda i: REST[r.parent[i]]
    for k, nm in enumerate(MOUTH):                                                         # the mouth of the wild one's fire, and its work on top
        i = r.i(nm)
        if nm.startswith('throat'): j = int(nm[-1]) - 1; X[:, i] = x0[i] + (mx[i] - x0[i]) * (S['throat'][:, j] / .65)[:, None]; continue
        q = clips.slerp(np.repeat(q0[i][None], n, 0), np.repeat(mq[i][None], n, 0), S['open'][:, None]) if nm != 'jaw' else np.repeat(mq[i][None], n, 0); d = JAW - S['jaw'] if nm == 'jaw' else S['lick'][:, int(nm[-1]) - 1] if nm.startswith('tongue') else None; Q[:, i] = q if d is None else quats(T(P(i)) @ up(d) @ P(i) @ mats(q))
    for nm, v in zip(BREAST, ((.045, 0, 0), (-.045, 0, 0), (0, -.03, 0))): i = r.i(nm); X[:, i] = x0[i] + S['breast'][:, None] * (P(i).T @ A(v)) * Z
    for i_, l in enumerate(S['lids']):
        for nm, v in blink(r, float(l)).items(): i = r.i(nm); Q[i_, i] = quats(P(i).T @ v @ REST[i])
    late = lambda v, d: np.interp(t - d, t, v)
    for k, i in enumerate(J):
        d = S['lags'] * (k - 3); R = T(REST[i]) @ np.stack([to_left(y) @ lean_left(-o) @ nose_up(u) for y, o, u in zip(late(S['yaw'], d) * YAWS[k], late(S['roll'], d) * ROLLS[k], S['gather'] * BOW[k])]) @ REST[i]; Q[:, i] = quats(mats(q0[i]) @ R)
    H = home(W); spines(H, 0., HOME)
    for nm, k in SPINES.items(): w = H[k] @ LAID['q'][nm]; Q[:, r.i(nm)] = quats(mats(q0[r.i(nm)]) @ T(w) @ up(-S['gather'] * BOW[:k].sum()) @ w)      # and while the neck is gathered
    s = np.sign((Q[1:] * Q[:-1]).sum(-1, keepdims=True)); Q[1:] *= np.cumprod(np.where(s == 0, 1, s), axis=0); return Q, X


def breath(W, M, which):
    T_ = dict(burn_breath=BURNS, burn_breath_in=LONGEST, burn_breath_out=SHAKES)[which]; t = np.arange(int(round(T_ * 60)) + 1) / 60.; Q, X = lying(dict(burn_breath=burns, burn_breath_in=begins, burn_breath_out=ends)[which](t), t, W, M)
    if which == 'burn_breath': Q[-1], X[-1] = Q[0], X[0]
    return Q, X


# ---- all clips of it
LOOPS = dict(glide=.30, beat=.30, drive=.30, hover=.35, dive=.35)                           # the flight loops that have a burning twin, and how long that takes to come in out of its own
def burning(W, loop, turn_):
    """The ride clip with a steady head and a mouth that waits for the breath's layer."""
    z = np.load(f"{W}/ride_{loop}{dict([(-1, '_left'), (0, ''), (1, '_right')])[turn_]}.npz"); g = np.load(f'{W}/glide.npz'); K = [r.i(n) for n in MOUTH + LIDS]; H = home(W); Q, X = steady(z['Q'], z['X'], H, STOOPS.get(loop, np.zeros(8))), z['X'].astype(float); Q[:, K], X[:, K] = clips.still(g['Q'][:1])[0][K], g['X'][0][K]; Q[-1], X[-1] = Q[0] * np.sign((Q[0] * Q[-1]).sum(-1, keepdims=True)), X[0]; return Q, X


def named(side, height): return 'aim' + (f"_{'left' if side < 0 else 'right'}{abs(side):.0f}" if side else '') + f"_{'down' if height < 0 else 'up'}{abs(height):.0f}"


def plus(q, d, w=1.):
    """What an adding layer does with these joints: as much of the turn as it has come in"""
    e = np.broadcast_to(A((0, 0, 0, 1.)), d.shape); return quats(mats(q) @ mats(clips.slerp(e, d, np.broadcast_to(np.asarray(w, float).reshape(-1, *[1] * (d.ndim - 1)), (*d.shape[:-1], 1)))))


def flown(W, loops, down, up, look, seconds, fps=60):
    """The game's graph over one flight: loops [(ride loop, from second)], the key down and up, look: t -> side, height the rider wants. -> Q, X, jet (side, height, whether it burns)"""
    H = home(W); N = grid(H); n = int(seconds * fps); t = np.arange(n) / fps; g = np.load(f'{W}/glide.npz'); q0, x0 = clips.still(g['Q'][:1])[0].astype(float), g['X'][0].astype(float); C = {}; p, v = A((0., HOME)), np.zeros(2); L = []
    for i in range(n):                                                                      # her neck: a spring without swing, never faster than 120 degrees a second
        on = down <= t[i] < up + .45; to = A(look(t[i])) if on else A((0., HOME)); a = 196 * (to - p) - 28 * v; v = v + a / fps; s = np.linalg.norm(v); v = v * min(1, 120 / max(s, 1e-9)); p = p + v / fps; L.append(p.copy())
    L = np.array(L); burn = sm((t - down) / .3) * (1 - sm((t - up) / .45)); aims_ = sm((t - down) / .3) * (1 - sm((t - up) / .7)); Q = X = None
    for k, (m, s) in enumerate(loops):
        z = np.load(f'{W}/ride_{m}.npz'); y = np.load(f'{W}/burn_{m}.npz'); i = np.maximum(0, np.round((t - s) * 60).astype(int)) % (len(z['Q']) - 1); q = clips.slerp(z['Q'][i].astype(float), y['Q'][i].astype(float), burn[:, None, None]); x = z['X'][i] * (1 - burn[:, None, None]) + y['X'][i] * burn[:, None, None]
        if Q is None: Q, X = q, x; continue
        w = sm((t - s) / .4)[:, None, None]; Q, X = clips.slerp(Q, q, w), X * (1 - w) + x * w
    Q[:, J] = plus(Q[:, J], np.stack([quats(follows(s)) for s, _ in L])); Q[:, J] = plus(Q[:, J], np.stack([between(N, s, h) for s, h in L]), aims_); K = [r.i(x) for x in (*MOUTH, *BREAST, *LIDS, *JOINTS)]
    for nm, s, w in (('burn_breath_in', down, sm((t - down) / .05) * (t < up)), ('burn_breath_out', up, t >= up)): z = np.load(f'{W}/{nm}.npz'); i = np.clip(np.round((t - s) * 60).astype(int), 0, len(z['Q']) - 1); Q[:, K] = plus(Q[:, K], quats(T(mats(q0[K])) @ mats(z['Q'][i][:, K])), w.astype(float)); X[:, K] += (z['X'][i][:, K] - x0[K]) * w.astype(float)[:, None, None]
    D = np.stack([np.stack(list(spines(H, s, h).values())) for s, h in L]); e = np.broadcast_to(A((0, 0, 0, 1.)), D.shape); D = clips.slerp(e, D, np.broadcast_to(aims_[:, None, None], (*D.shape[:2], 1)))
    for nm, s, w in (('burn_breath_in', down, sm((t - down) / .05) * (t < up)), ('burn_breath_out', up, t >= up)): z = np.load(f'{W}/{nm}.npz'); i = np.clip(np.round((t - s) * 60).astype(int), 0, len(z['Q']) - 1); K = list(map(r.i, SPINES)); D = plus(D, quats(T(mats(q0[K])) @ mats(z['Q'][i][:, K])), w.astype(float))
    return Q, X, np.c_[L, (t >= down + .35) & (t < up + .15)], D


def path(*P):
    """(second, side, height), ... -> look, softly from one to the next"""
    from flight import keys
    return lambda t: (float(keys(A((t,)), [(a, b) for a, b, _ in P])[0]), float(keys(A((t,)), [(a, c) for a, _, c in P])[0]))


FLIGHTS = dict(level=([('beat', 0)], .8, 8.6, path((0, 0, -35), (1.6, 0, -35), (2.6, 0, -64), (3.4, -20, -62), (4.6, -68, -40), (6.6, 62, -40), (7.4, 40, -5), (8.4, 0, 12)), 10.6), hover=([('hover', 0)], .8, 7.4, path((0, 0, -50), (1.4, 0, -50), (2.8, 0, -102), (4.0, 40, -95), (5.6, -55, -75), (7.0, 0, -30)), 9.2))


# ---- the file for the game, and what it says into the one table (models/dragon-flight.json)
FILE, SHAKEN = 'dragon-aim-', .45                                                            # SHAKEN: how long a ride loop takes to come in after the fire; the head has HEADS_HOME
HEADS_HOME = .7
SAYS = """A rider's fire. While she burns the mod plays burn_<loop> where it would play ride_<loop>: the same wings, a head that holds still, and over it the layers `aim` and `breath`. Key down: burn_<loop>_on, which goes on at the place of the beat where ride_<loop> was; another loop while she burns: burn_<that loop>, from its beginning as always; key up: ride_<loop>_on, again at the same place, and with it she shuts her jaws and shakes it off. The first flame .35 s after the key.
Two numbers of the graph say where the fire goes while she burns, in her own axes (x right, y up, z ahead, turned back by her whole attitude): `ridden` = 4 + side / 70 with side = asin(x), `climb` = (height + 20) / 45 with height = atan2(y, z), degrees. Both within what is in `sides` and `heights`. Never faster than 120 degrees a second. At key up they go back to what they are in flight.
Her mouth is then at mouth.home[clip] + mouth.reach[side][height], metres of the model as everywhere in this table: right, up, ahead of root, the mean over the loop. The way of the fire is the two numbers themselves; `off` says how far beside it her mouth looks, degrees: mean and worst over the range for each clip."""


def mouth(R, Q, X):
    M = play.matrices(np.asarray(Q, float), np.asarray(X, float))[:, r.i('mouth_fire')]; p = np.einsum('tab,b->ta', M[:, :3, :3], r.head[r.i('mouth_fire')] * Z) + M[:, :3, 3]; return p * (-1, 1, 1)


def stills(W):
    """The aim's pictures as clips: only her seven joints are in them."""
    H = home(W); g = np.load(f'{W}/glide.npz'); q0 = clips.still(g['Q'][:1])[0].astype(float); Q, X = clips.local(np.eye(4)[None, None].repeat(len(r.names), 1)); Q, X = Q[0], X[0]; K = [r.i('neck_005'), HOLDS]; Q[K] = q0[K]; o = {}
    for s in SIDES:
        for h in HEIGHTS: q = Q.copy(); q[J] = quats(mats(q0[J]) @ mats(adds(H, s, h))); q[list(map(r.i, SPINES))] = [quats(mats(q0[r.i(n)]) @ mats(d)) for n, d in spines(H, s, h).items()]; o[named(s, h)] = (np.repeat(q[None], 7, 0), np.repeat(X[None], 7, 0), s, h)
    return o


def reaches(W):
    """Where her mouth is, for each burning clip and each place of the aim, and how far it looks beside its way."""
    H = home(W); N = grid(H); home_, off, far = {}, {}, 0.; reach = np.zeros((len(SIDES), len(HEIGHTS), 3)); B = {}
    for l in LOOPS:
        for e in ('', '_left', '_right'): n = f'burn_{l}{e}'; z = np.load(f'{W}/{n}.npz'); B[n] = z['Q'][:-1:15].astype(float), z['X'][:-1:15].astype(float)
    P = {n: np.array([[mouth(None, with_aim(q, H, N, s, h), x).mean(0) for h in HEIGHTS] for s in SIDES]) for n, (q, x) in B.items()}; i, k = SIDES.index(0.), HEIGHTS.index(HOME); reach = np.mean([p - p[i, k] for p in P.values()], 0)
    for n, (q, x) in B.items():
        home_[n] = np.round(P[n][i, k], 2).tolist(); far = max(far, np.linalg.norm(P[n] - P[n][i, k] - reach, axis=-1).max()); e = []
        for s in np.arange(-70, 71, 14.):
            for h in np.arange(-105, 31, 13.5): e.append(np.degrees(np.arccos(np.clip(stands(with_aim(q, H, N, s, h), x)[:, -1] @ FIRE @ way(s, h), -1, 1))))
        off[n] = [round(float(np.mean(e)), 1), round(float(np.max(e)), 1)]
    return dict(home=home_, reach=np.round(reach, 2).tolist(), off=off), far


def write(W, folder):
    import json; o = stills(W); f = f'models/{FILE}clips.glb'
    for n, (Q, X, _, _) in o.items(): np.savez(f'{W}/{n}.npz', Q=Q.astype('f4'), X=X.astype('f4'), next=np.array(.1), loop=np.array(1))
    clips.SETS['aim'] = (*(f'burn_{l}' for l in LOOPS), 'burn_breath', 'burn_breath_in', 'burn_breath_out', *o); t = clips.write(W, f'{folder}/{FILE}', 'aim'); T_ = json.load(open(f'{folder}/dragon-flight.json')); S = T_['states']
    for l, on in LOOPS.items(): e, w = t['states'][f'burn_{l}'], S[f'ride_{l}']; S[f'burn_{l}'] = {**e, 'blendIn': w['blendIn'], **{k: w[k] for k in ('leaveEvery', 'low') if k in w}, 'on': {f'burn_{l}_on': on}}; w['on'] = {f'ride_{l}_on': SHAKEN}; T_['flame'][f'burn_{l}'] = [0, e['seconds']]
    for n in [n for n in T_['push'] if n.startswith('ride_') and n.removeprefix('ride_').removesuffix('_left').removesuffix('_right') in LOOPS]: T_['push'][n.replace('ride_', 'burn_')] = T_['push'][n]
    m, far = reaches(W); T_['aim'] = dict(comment=SAYS, first=.35, joints=JOINTS + list(SPINES), breathes=MOUTH + BREAST + LIDS + JOINTS + list(SPINES), headsHome=HEADS_HOME, side=dict(number='ridden', middle=4, degreesFor1=70), height=dict(number='climb', at0=HOME, degreesFor1=45), sides=list(SIDES), heights=list(HEIGHTS), clips={n: dict(ridden=round(SIDE_AT(s), 4), climb=round(HEIGHT_AT(h), 4)) for n, (_, _, s, h) in o.items()}, breath={n: dict(seconds=s, loop=lo) for n, s, lo in (('burn_breath', BURNS, True), ('burn_breath_in', LONGEST, False), ('burn_breath_out', SHAKES, False))}, mouth=m)
    T_['files'][f] = sorted([n for l in LOOPS for n in S[f'burn_{l}']['clips']] + list(T_['aim']['clips']) + list(T_['aim']['breath']))
    for k in ('states', 'push', 'flame'): T_[k] = dict(sorted(T_[k].items()))
    clips.tell(T_, f'{folder}/dragon-flight.json'); print('mouth: the sum is at most', round(float(far), 2), 'm beside where the clip has it;', json.dumps(m['off']))



if __name__ == '__main__':
    W, what = sys.argv[1:3]
    if what == 'write': write(W, sys.argv[3]); raise SystemExit
    H = home(W); N = grid(H); clips.W_OF[0] = W
    if what == 'test':                                                                      # how far off her mouth is, over the whole range, in each clip
        S, U = np.arange(-70, 71, 10), np.arange(-105, 31, 7.5); print('home', *np.round(says(H[-1] @ FIRE), 2), 'neck_006 up', round(float(np.degrees(np.arctan2(H[0][1, 0], np.hypot(H[0][0, 0], H[0][2, 0])))), 1), '; the largest bend of one joint at the ends', round(float(np.degrees(np.linalg.norm(vector(under(aimed(H, 0, -105)) ), axis=-1).max())), 1))
        for n in sys.argv[3:]:
            z = np.load(f'{W}/{n}.npz'); q = z['Q'][:-1:12]; x = z['X'][:-1:12]; b = steady(q, x, H); far = []; R0 = stands(b, x); off = lambda R, s, h: np.degrees(np.arccos(np.clip(R[:, -1] @ FIRE @ way(s, h), -1, 1)))
            for s in S:
                for h in U:
                    L = mats(b[:, J]) @ mats(quats(follows(s))) @ mats(between(N, s, h)); R = R0[:, 0]
                    for k in range(7): R = R @ L[:, k]
                    far.append((off(R[:, None], s, h).max(), off(R[:, None], s, h).mean(), s, h))
            far = np.array(far); k = far[:, 0].argmax(); E = np.degrees(np.linalg.norm(vector(R0[:, 0] @ T(stands(q, x)[:, 0])), axis=-1)).max(); print(f'{n:22s} worst {far[k, 0]:.2f} at side {far[k, 2]:.0f} height {far[k, 3]:.0f}, mean {far[:, 1].mean():.2f}; over 2 degrees in {(far[:, 0] > 2).mean() * 100:.0f} % of the places; home off {off(R0, 0, HOME).max():.2f}; neck_006 off its place by {np.degrees(np.linalg.norm(vector(stands(q, x)[:, 0] @ T(H[0])), axis=-1)).max():.1f}')
    if what == 'pose':                                                                      # pose <out> <clip>@<second>:<side>:<height> ...: still pictures to look at, jaws open as in today's fire (its clip in the folder MOUTH)
        out = sys.argv[3]; m = np.load(f"{os.environ['MOUTH']}/fire.npz"); K = [r.i(n) for n in r.names if n.startswith(('jaw', 'tongue', 'throat', 'lip_'))]
        for x in sys.argv[4:]:
            c, s, h = x.split(':'); c, _, t = c.partition('@'); z = np.load(f'{W}/{c}.npz'); i = [int(float(t or 0) * 60)] * 13; q = with_aim(steady(z['Q'][i], z['X'][i], H, STOOPS.get(c.removeprefix('ride_').split('_')[0], np.zeros(8))), H, N, float(s), float(h)); p = z['X'][i].astype(float); q[:, K], p[:, K] = m['Q'][30][K], m['X'][30][K]
            R = stands(q, p)[0, -1] @ FIRE; n = f'aim_{c}_{s}_{h}'.replace('-', 'm'); np.savez(f'{out}/{n}.npz', Q=q.astype('f4'), X=p.astype('f4'), next=np.array(.2), loop=np.array(1), jet=A((float(s), float(h))), spines=np.stack(list(spines(H, float(s), float(h)).values()))[None]); print(n, 'mouth goes', *np.round(says(R), 1))
    if what == 'make':                                                                      # make <folder with today's fire.npz>: all clips into W
        M = np.load(f'{sys.argv[3]}/fire.npz')
        for n in ('burn_breath', 'burn_breath_in', 'burn_breath_out'): Q, X = breath(W, M, n); v = np.degrees(np.linalg.norm(vector(mats(Q[1:]) @ T(mats(Q[:-1]))), axis=-1)) * 60; k = np.unravel_index(v.argmax(), v.shape); np.savez(f'{W}/{n}.npz', Q=Q.astype('f4'), X=X.astype('f4'), next=np.array((len(Q) - 1) / 60.), loop=np.array(1)); print(n, len(Q) - 1, 'pictures, fastest', r.names[k[1]], f'{v.max():.0f} degrees a second at {k[0] / 60:.2f} s', 'and seam', round(float(np.degrees(np.linalg.norm(vector(mats(Q[-1]) @ T(mats(Q[0]))), axis=-1)).max()), 3))
        for l in LOOPS:
            for x, e in ((0, ''), (-1, '_left'), (1, '_right')): Q, X = burning(W, l, x); np.savez(f'{W}/burn_{l}{e}.npz', Q=Q.astype('f4'), X=X.astype('f4'), next=np.array((len(Q) - 1) / 60.), loop=np.array(1))
        print(len(LOOPS) * 3, 'burning loops')
    if what == 'fly':                                                                       # fly <flight> <out folder>: one flight with the fire as the graph shows it, for ridershow.py
        l, d, u, look, s = FLIGHTS[sys.argv[3]]; Q, X, jet, D = flown(W, l, d, u, look, s); R = stands(Q, X); on = jet[:, 2] > 0; far = np.degrees(np.arccos(np.clip([R[i, -1] @ FIRE @ way(*jet[i, :2]) for i in np.flatnonzero(on)], -1, 1))); v = np.degrees(np.linalg.norm(vector(mats(Q[1:]) @ T(mats(Q[:-1]))), axis=-1)) * 60; j = np.unravel_index((v[:, J]).argmax(), v[:, J].shape); h = np.degrees(np.arccos(np.clip((R[1:, -1] @ FIRE * (R[:-1, -1] @ FIRE)).sum(-1), -1, 1))) * 60
        np.savez(f'{sys.argv[4]}/flown_{sys.argv[3]}.npz', Q=np.r_[Q, Q[-1:]].astype('f4'), X=np.r_[X, X[-1:]].astype('f4'), next=np.array(len(Q) / 60.), loop=np.array(1), jet=jet, spines=D); print('while it burns her mouth is off by', round(float(far.mean()), 2), 'degrees, at most', round(float(far.max()), 2), 'at', round(float(np.flatnonzero(on)[far.argmax()] / 60), 2), 's; fastest joint of the neck', JOINTS[j[1]], round(float(v[:, J].max())), 'degrees a second at', round(j[0] / 60, 2), 's; her mouth turns at most', round(float(h.max())), 'at', round(int(h.argmax()) / 60, 2), 's')

