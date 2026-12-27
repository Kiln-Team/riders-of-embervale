# SPDX-License-Identifier: MIT
"""The clips she flies in, on hind legs of another shape (LEGSHAPE): every turn of thigh, shin and foot stays the accepted one; only toes that would close deeper than the claws' joints of the new feet bear are closed as far with all three joints together.
Where a clip leaves the ground or comes down, the legs are onlegs.py's near the ground and the accepted ones in the air, and go over from one to the other while the foot hangs free (GOES_OVER).
airfit.py <accepted clips, npz on the new joints> <onlegs.py's clips> <out> <clip ...>      prints for each clip: how far the toes were off, how the legs go over
airfit.py feet <accepted clips on the accepted legs> <the same on the new joints> <out> <clip ...>      for her fall, where weight alone moves her: body, feet and toes keep every turn, thigh and shin are laid so that each foot lies where it lay"""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import legshape, standing as S, chargefilm as F
from flight import FPS, sm
from ground import blend
from ragefeet import ALONG, LEG, turns_of, quat, REST
from rig import nose_up, unit, between

r = S.r; P_ = r.i('pelvis'); deg = np.degrees
CLOSED = {**{a: (30., 34., 24.) for a in (1, 2, 3)}, 4: (36., 22., 26.)}                      # the most each joint of a toe closes, foot to claw, degrees (the modeller, 26 December)
UP, DOWN = (.06, .50), (.62, .30)                                                           # seconds: after a foot has left, from when to when the legs go over into the accepted ones; before it stands, from when to when out of them
GOES_OVER = dict(take_off='up', rise_up='up', ride_take_off='up', ride_rise_up='up', leap_off='up', pounce_off='up', land=(.2, 1.1), land_beat=(.2, 1.1), leap_land=(0., .45), rage_launch='up',
                 chained_free_left=dict(R=(.10, .50), L=(1.30, 1.85)), chained_free_right=dict(L=(.10, .50), R=(1.30, 1.85)),
                 rage_charge_bound_left=dict(R=(3.10, 3.70), L=(3.45, 4.05)), rage_charge_bound_right=dict(L=(3.10, 3.70), R=(3.45, 4.05)))
ENDS = dict(rage_top='bomb', bomb_tips='bomb', rage_launch='bomb'); BEGINS = dict(rage_top='bomb'); MEETS = {f'chained_down_{x}': (f'chained_crash_{x}', 1.1) for x in ('left', 'right')}      # and these end at that second in the first picture of a clip whose feet were laid on the ground
#                                               # these end, or begin, in a fall that has new legs: in the .9 s before that, or after it, they go over into them, or out of them      # up: from the moment each foot leaves; two numbers: seconds in the clip, for both legs or for each


def closes(R):
    """How far a toe's joint is closed: the turn about the axis across the foot, degrees, nose up."""
    q = quat(R); return deg(2 * np.arctan2(q[0], q[3]) + np.pi) % 360 - 180


SIGN = np.sign(closes(nose_up(10.)))
def fit(rel, a):
    """The three turns of a toe, each against the piece it hangs on -> the same, none closed deeper than it bears; what one joint can't do the others do, if they have room."""
    s = -1. if a < 4 else 1.; c = np.array([s * SIGN * closes(R) for R in rel]); m = np.array(CLOSED[a]); over = np.maximum(c - m, 0); d = -over; left = over.sum()
    room = np.maximum(m - np.maximum(c, 0), 0) * (c > 0); d += room * min(left / max(room.sum(), 1e-9), 1.); return [R @ nose_up(s * x) for R, x in zip(rel, d)], float(over.max()), float(max(left - room.sum(), 0))


def offs(folder, name):
    """When each foot leaves the ground for good, out of what onlegs.py noted while it made the clip."""
    z = np.load(f'{folder}/{name}.legs.npz'); out = {}
    for x, k in (('L', 'l'), ('R', 'r')): t = z[k]; t = t[np.argsort(t[:, 0], kind='stable')]; out[x] = float(t[t[:, 13] < .02][-1, 0])
    return out


def shares(name, n, new, cut=0.):
    """How much of the accepted legs there is in each picture: {side: (n,)}"""
    w = GOES_OVER.get(name); t = np.arange(n) / FPS
    if w is None: return None
    if w == 'up': o = offs(new, {'take_off': 'up', 'rise_up': 'up', 'ride_take_off': 'ride_up', 'ride_rise_up': 'ride_up'}.get(name, name)); b = S.CUT['up'][1][1] if name == 'rise_up' else S.CUT['ride_up'][1][1] if name == 'ride_rise_up' else 0.; return {x: sm((t + b - o[x] - UP[0]) / (UP[1] - UP[0])) for x in 'LR'}
    w = w if isinstance(w, dict) else dict(L=w, R=w); return {x: 1 - sm((t - w[x][0]) / (w[x][1] - w[x][0])) for x in 'LR'}


def laid_over(Q, Qa, w, exact=False):
    """The legs of the clip Q with so much (w) of those of Qa in them, by picture and side, and no toe closed deeper than it bears; Qa None: only that. exact: where all of it is Qa's, it is Qa's as it is."""
    n = len(Q); most = lost = 0.
    for i in range(n):
        D, G = turns_of(Q[i]), turns_of(Qa[i]) if Qa is not None else None; B = D[P_]
        for x in 'LR':
            g = float(w[x][i]); N = {}
            if g <= 1e-6: continue
            for k in LEG[x][:3]: rel = B.T @ D[k]; N[k] = B @ (rel if G is None else blend(rel, G[P_].T @ G[k], g))
            for a_ in (1, 2, 3, 4):
                J = [k for k in LEG[x][3:] if int(r.names[k][3]) == a_]; rel = []
                for k in J: p = r.parent[k]; v = D[p].T @ D[k]; rel.append(v if G is None else blend(v, G[p].T @ G[k], g))
                was = rel; rel, o, l = fit(rel, a_); rel = [blend(v, u, g) for v, u in zip(rel, was)] if exact else rel; most, lost = (most, lost) if exact else (max(most, o), max(lost, l))
                for k, v in zip(J, rel): N[k] = N[r.parent[k]] @ v
            for k in LEG[x]: p = r.parent[k]; q = quat((N.get(p, D[p]) @ REST[p]).T @ N[k] @ REST[k]); Q[i, k] = q * (1 if q @ Q[max(i - 1, 0), k] >= 0 else -1)
    return most, lost


def one(old, new, out, name):
    a = np.load(f'{old}/{name}.npz'); Qa = a['Q'].astype(float); mixed = name in GOES_OVER; b = np.load(f'{new}/{name}.npz') if mixed else a; Q = b['Q'].astype(float).copy(); n = len(Q); Qa = Qa[np.minimum(np.arange(n), len(Qa) - 1)]; w = shares(name, n, new) or {x: np.ones(n) for x in 'LR'}
    most, lost = laid_over(Q, Qa if mixed else None, w); t = np.arange(n) / FPS; T_ = t - ((n - 1) / FPS - S.clips.AFTER)
    for of, u, w_ in ((ENDS.get(name), T_, sm((T_ + .9) / .85)), (BEGINS.get(name), t, 1 - sm((t - .05) / .85))):
        if of: L_ = np.load(f'{new}/{of}.npz')['Q'][:-1].astype(float); laid_over(Q, L_[np.round(u * FPS).astype(int) % len(L_)], dict(L=w_, R=w_), True)
    if name in MEETS: of, u = MEETS[name]; w_ = sm((t - u + .5) / .46); laid_over(Q, np.repeat(np.load(f'{new}/{of}.npz')['Q'][:1].astype(float), n, 0), dict(L=w_, R=w_), True)
    np.savez(f'{out}/{name}.npz', **{**{k: b[k] for k in b.files}, 'Q': Q.astype('f4')}); v = deg(2 * np.arccos(np.clip(np.abs((Q[1:] * Q[:-1]).sum(2)), 0, 1))); j = np.abs(np.diff(v, axis=0)); own = LEG['L'] + LEG['R']; i = max(own, key=lambda i: j[:, i].max()) if len(j) else own[0]; v0 = deg(2 * np.arccos(np.clip(np.abs((Qa[1:] * Qa[:-1]).sum(2)), 0, 1))); j0 = np.abs(np.diff(v0, axis=0))[:, own].max() if len(j) else 0.
    print(f'A | {name} | toes were {most:.0f} too far, {lost:.0f} less closed now | legs jerk {j[:, i].max() if len(j) else 0:.1f} {r.names[i]} {j[:, i].argmax() / FPS if len(j) else 0:.2f}, accepted {j0:.1f}' + (f" | goes over {' '.join(f'{x} {np.argmax(np.abs(np.diff(w[x])) > 1e-4) / FPS:.2f}' for x in 'LR')}" if mixed else ''), flush=True)


def places(Q, X, rest=REST):
    L = F.qR(Q); K = np.zeros_like(L); W = np.zeros((len(X), 3))
    for i, p in enumerate(r.parent): K[i] = L[i] if p < 0 else K[p] @ L[i]; W[i] = X[i] if p < 0 else W[p] + K[p] @ X[i]
    return K @ rest.transpose(0, 2, 1), W


SKINS = {}
def skin(which):
    """The skin of a hind foot by joint, both sides, metres of her model from the joint, as the clips count."""
    if which not in SKINS:
        P = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'footskin.json')))['points'] if which == 'old' else {k[:-1] + x: (np.array(v) * ((1, 1, 1) if x == 'L' else (-1, 1, 1))).tolist() for k, v in legshape.NOW['skin'].items() for x in 'LR'}; SKINS[which] = {r.i(k): np.array(v) for k, v in P.items()}
    return SKINS[which]


def feet(old, new, out, name):
    a, b = np.load(f'{old}/{name}.npz'), np.load(f'{new}/{name}.npz'); Qa, Xa, Q, X = (z[k].astype(float) for z in (a, b) for k in 'QX'); Q = Q.copy(); now, short = [], 0.; was = np.load(f'{new}/rest-old.npy')      # the bones of the old rig at rest
    Q0 = Q.copy(); own_ = LEG['L'] + LEG['R']; share = sm((np.arange(len(Q)) / FPS + 1 / FPS) / .32) if name.startswith('crash') else np.ones(len(Q))      # she comes out of the loop `fall`: its legs first, on the ground by the time her hips are
    share[0] = 0. if name.startswith('crash') else 1.
    low = lambda d, w, x, which: min(float((skin(which)[j] @ d[j].T)[:, 1].min() + w[j][1]) for j in LEG[x][2:] if j in skin(which)); wrong = []
    for n in range(len(Q)):
        d0, w0 = places(Qa[n], Xa[n], was); d, w = places(Q[n], X[n]); row = []
        for x in 'LR':
            th, sh, ft = LEG[x][:3]; ball = r.i(f'toe2_1_{x}'); l0, l1 = low(d0, w0, x, 'old'), low(d, w, x, 'new'); row.append(l1 - l0)
            to = np.array([w0[ball][0], w[ball][1] + l0 - l1, w0[ball][2]]) - w[ball]; ankle = w[ft] + to; p, q = np.linalg.norm(w[sh] - w[th]), np.linalg.norm(w[ft] - w[sh]); e = ankle - w[th]; l = np.linalg.norm(e); e /= l; far = .985 * (p + q); m = float(np.clip(far - .03 * np.logaddexp(0, (far - l) / .03), .42 * (p + q), far)); short = max(short, abs(l - m))      # a leg that would be too short is stretched, softly
            kn = d0[th] @ ALONG[th] * p; k0 = kn - e * (kn @ e); ref = d0[th] @ np.array([0, 0, 1.]); ref = ref - e * (ref @ e); pole = unit(k0 + .12 * unit(ref)); v = (p * p + m * m - q * q) / (2 * p * m); knee = w[th] + p * (e * v + pole * np.sqrt(max(1 - v * v, 0))); ankle = w[th] + e * m
            N = {th: between(unit(w[sh] - w[th]), unit(knee - w[th])) @ d[th], sh: between(unit(w[ft] - w[sh]), unit(ankle - knee)) @ d[sh], ft: d[ft]}
            for k in LEG[x]:
                if k not in N and r.parent[k] != ft: continue
                g = r.parent[k]; h = quat((N.get(g, d[g]) @ REST[g]).T @ N.get(k, d[k]) @ REST[k]); Q[n, k] = h * (1 if h @ Q[max(n - 1, 0), k] >= 0 else -1)
        if share[n] < 1: q = Q0[n, own_] * np.where((Q0[n, own_] * Q[n, own_]).sum(1, keepdims=True) < 0, -1, 1) * (1 - share[n]) + Q[n, own_] * share[n]; Q[n, own_] = q / np.linalg.norm(q, axis=1, keepdims=True)
        wrong.append(row); d, w = places(Q[n], X[n]); now.append([low(d, w, x, 'new') - low(d0, w0, x, 'old') for x in 'LR'])
    np.savez(f'{out}/{name}.npz', **{**{k: b[k] for k in b.files}, 'Q': Q.astype('f4')}); own = LEG['L'] + LEG['R']; j = lambda q: float(np.abs(np.diff(deg(2 * np.arccos(np.clip(np.abs((q[1:] * q[:-1]).sum(2)), 0, 1))), axis=0))[:, own].max()) if len(q) > 2 else 0.; y, z_ = np.array(wrong), np.array(now)
    print(f'L | {name} | a foot lay {y.min():+.2f} to {y.max():+.2f} m off its place, now {z_.min():+.2f} to {z_.max():+.2f}, at the end {z_[-1][0]:+.2f} {z_[-1][1]:+.2f}, too short by {short:.2f} | legs jerk {j(Q):.1f}, accepted {j(Qa):.1f}', flush=True)


if __name__ == '__main__':
    job = feet if sys.argv[1] == 'feet' else one; old, new, out, *names = sys.argv[1 + (job is feet):]; os.makedirs(out, exist_ok=True); names = open(names[0]).read().split() if len(names) == 1 and names[0].endswith('.txt') else names
    from multiprocessing import Pool
    with Pool(int(os.environ.get('CORES', '6'))) as p: p.starmap(job, [(old, new, out, n) for n in names], 1)
