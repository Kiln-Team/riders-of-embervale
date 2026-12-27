# SPDX-License-Identifier: MIT
"""Every clip of hers that touches the ground, on hind legs of another shape (LEGSHAPE, legshape.py). The clips stay the commands they were made of: lengths, hits, head, hands and tail are said as before. What changes is said here once for all of them: how high she stands on her legs, where her feet are, how a foot leaves the ground and comes down (heavy.py's rule), how the hips sink on the side of the free leg.
onlegs.py <folder> <script or -> <clip ...>: makes them, as standing.py does; script: blows, stalk, storm, trapped ... whose clips they are. The folder needs the clips they begin and end in, on the same legs."""
import os, runpy, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import standing as S, heavy as H, legshape, landings
from flight import sm, HZ
from ground import path
from rig import A

UP, NOSE = H.HIGH - 3.05, H.PITCH - 1.                                                       # her breast higher, her nose lower than in the clips as they were, where she stands
LOW, FULL = 2.35, 2.95                                                                      # breast this low: she lies, nothing is lifted; this high: she stands on her legs
LYING = {'lie', 'dazed', 'dead_ground', 'dead', 'dead_low', 'slain_lies', 'chained_lies_left', 'chained_lies_right'}                                       # she lies: all as it was. Where she only crouches the long legs keep her rump higher, the breast goes down between the hands
CHIN = .38                                                                                  # the head goes up with her where it is carried high; what it does near the ground it does where it did
F0 = dict(l=S.BASE['foot_l'][:2], r=S.BASE['foot_r'][:2]); F1 = dict(l=H.STOOD[:2], r=H.STOOD[3:5]); HEEL = dict(l=H.STOOD[2], r=H.STOOD[5]); OFF = {k: A(F1[k]) - A(F0[k]) for k in 'lr'}
TOE0, POINT = (0., 1., 4., 3.), 8.
S.BASE.update(ruled=0.)                                                                     # 1: heel and toes are said by the clip itself (a walk), no step has to be found in it
stands = lambda high: sm((high - LOW) / (FULL - LOW))


def undone(f, ruled=1.):
    """One of heavy.py's loops, said as the old clips are, so that it can stand between them: `lay` puts back what is taken off here."""
    def g(u):
        d = dict(f(u)); d['high'] = d['high'] - UP; d['pitch'] = d['pitch'] - NOSE; d['ruled'] = ruled + 0 * u
        for k in 'lr': d['foot_' + k] = np.broadcast_to(A(d['foot_' + k], float), (len(u), 3)) - np.r_[OFF[k], 0]; d['heel_' + k] = d['heel_' + k] - HEEL[k]
        m = np.broadcast_to(A(d['mouth'], float), (len(u), 3)).copy(); m[:, 1] -= CHIN; d['mouth'] = m; return d
    return g


def steps(t, root, at=0., first=None, last=None):
    """standing.py's steps; the hands as they were, the hind feet by heavy.py's rule: long strides on nearly one line, on the spot wide round; a short step lifts less and pushes less."""
    out = OLD(t, root, at, first, last); P = S.STRIDE; D = H.DUTY; low = min(1., S.STEPS['foot_l'][4] / .34); rot = lambda p, h: np.stack([p[:, 0] * np.cos(np.radians(h)) + p[:, 1] * np.sin(np.radians(h)), p[:, 1] * np.cos(np.radians(h)) - p[:, 0] * np.sin(np.radians(h))], 1); now = root(t)
    for s, k, when in ((1, 'l', 0.), (-1, 'r', .5)):
        N = np.arange(int(np.floor((t[0] - at) / P)) - 3, int(np.ceil((t[-1] - at) / P)) + 4); down = at + (N + when) * P; mt = down + D * P / 2; mid = root(mt); v = (root(mt + .05) - root(mt - .05)) / .1; go = np.clip(np.hypot(v[:, 0], v[:, 1]) / (.8 * S.STEPS_SPEED), 0, 1); go = go * go * (3 - 2 * go); w = np.clip(s * v[:, 2] / S.TURNS, -1, 1)      # w: 1 her inner leg in a turn, -1 the outer one
        mix = lambda walk, inner, outer: walk * go + (1 - go) * ((inner + outer) / 2 + (inner - outer) / 2 * w); X, Z_, OUT, TURNED, PUSH = mix(S.LINE, .80, 1.25), mix(-1.72, -1.55, -1.45), mix(.26, .10, .62), mix(4., 4., 10.), mix(1., .6, .6)
        W = mid[:, :2] + rot(np.stack([s * X, Z_], 1), mid[:, 2]); hd = mid[:, 2].copy(); swing = down - (1 - D) * P; still = np.zeros(len(N))
        if first is not None: m = swing < first[0]; W[m] = F1[k]; hd[m] = 0; still[m] = 1
        if last is not None: m = np.flatnonzero(swing <= last[0]); m = np.arange(len(N)) >= m[-1]; e = root(np.array([1e3]))[0]; W[m] = e[:2] + rot(A(F1[k], float)[None], e[2:3])[0]; hd[m] = e[2]; still[m] = 1
        i = np.clip(np.searchsorted(down, t, 'right') - 1, 0, len(N) - 2); f = (t - down[i]) / P; g = np.clip((f - D) / (1 - D), 0, 1); e = g * g * (3 - 2 * g); e = .55 * e + .45 * sm(g); K = lambda T, soft=.026: S.cyc(np.mod(f, 1.) * P, P, *((a * P, *b) for a, *b in T), soft=soft); far = np.linalg.norm(np.diff(W, axis=0), axis=1); far = np.r_[far, far[-1]]; big = np.clip(far / .9, 0, 1); big = big * big * (3 - 2 * big); came, goes = np.r_[big[:1], big[:-1]][i], big[i]
        p = W[i] * (1 - e[:, None]) + W[i + 1] * e[:, None]; L = rot(p - now[:, :2], -now[:, 2]); h = hd[i] * (1 - e) + hd[i + 1] * e - now[:, 2]; out_, turned = OUT[i] * (1 - e) + OUT[i + 1] * e, np.where(still, H_POINT[k], TURNED); turned = turned[i] * (1 - e) + turned[i + 1] * e; push = PUSH[i]
        q = sm((f - .12) / .3); on = came * (1 - q) + goes * q; to = sm((f - .90) / .10); on = on * (1 - to) + goes * to; on = on * sm((t - first[0] + .3) / .4) if first is not None else on; less = lambda v_, a: v_ - (1 - push) * np.maximum(v_ - a, 0); heel, toe = less(K(H.HEEL).reshape(-1), 12.), K(H.TOE); toe = toe - (1 - push)[:, None] * np.maximum(toe - 14., 0); roll = .12 * sm((f - .47) / .15) * (1 - sm((f - .62) / .2)) * goes
        L[:, 0] += s * out_ * goes * np.sin(np.pi * g) ** 2; out['foot_' + k] = np.c_[L[:, 0] - OFF[k][0], L[:, 1] + roll - OFF[k][1], K(H.AIR).reshape(-1) * goes * (.45 + .55 * low)]
        base = HEEL[k]; on = on * (.6 + .4 * low); out['heel_' + k] = heel.reshape(-1) * on - base * on; out['toe_' + k] = toe * on[:, None] + A(TOE0) * (1 - on[:, None]); out['grip_' + k] = np.clip(K(H.SHUT), 0, 1).reshape(-1) * goes; out['point_' + k] = turned + s * h; out['ruled'] = 1. + 0 * t
    return {k: v if v.ndim > 1 else v[:, None] for k, v in out.items()}


H_POINT = dict(l=POINT, r=POINT); OLD, OLD_PLAN = S.steps, S.plan; S.STEPS_SPEED, S.LINE = S.WALKS, H.LINE


def rises(on, lo=.016):
    """The stretches of a row in which something is up -> [(first, last picture)]"""
    x = np.r_[False, on > lo, False].astype(int); d = np.diff(x); return list(zip(np.flatnonzero(d == 1), np.flatnonzero(d == -1)))


def soft(v, seconds):
    n = int(round(seconds * HZ * 3)); g = np.exp(-.5 * (np.arange(-n, n + 1) / (seconds * HZ)) ** 2); g /= g.sum(); return np.convolve(np.pad(v, n, 'edge'), g, 'valid')


NEED = {}                                                                                   # by clip: how much higher or lower her breast goes, because a leg she stands on would be folded or stretched too far


def needs(name):
    """Out of what the legs did (S.REACH): how much lower or higher the body has to be for the legs it stands on -> the most it changes, metres."""
    T = OLD_PLAN(name, S.of(S.LINKS[name][0])[1] * S.PRE.get(S.LINKS[name][0], 1), .8)[0]; F = (S.q['leg'][0] + S.q['leg'][1]) * S.Z; down, up = 0 * T, 0 * T; lies = any(x in LYING for x in S.LINKS[name][:2])
    for s in (1, -1):
        t = A(S.REACH.get(s, [(0,) * 14])); t = t[np.unique(t[:, 0], return_index=True)[1]]; l, h, on_ = t[:, 1] * F, t[:, 2] - t[:, 3], t[:, 13] < .02; side = np.maximum(l * l - h * h, 0); d = np.where(on_ & (t[:, 1] > .93), h - np.sqrt(np.maximum((.92 * F) ** 2 - side, (.3 * F) ** 2)), 0) * (1 - sm((np.sqrt(side) / F - .55) / .35)); r_ = np.where(on_ & (t[:, 1] < .46) & (not lies), np.sqrt(np.maximum((.47 * F) ** 2 - side, h * h)) - h, 0); down, up = np.maximum(down, np.interp(T, t[:, 0], np.clip(d, 0, .4))), np.maximum(up, np.interp(T, t[:, 0], np.clip(r_, 0, .35)))
    m = int(.06 * HZ); most = lambda v: A([v[max(i - m, 0):i + m + 1].max() for i in range(len(v))]); x = soft(np.where(down > 0, -most(down), most(up)), .09); x = np.interp(T + .07, T, x) * sm(T / .15) * sm((T[-1] - .8 - T) / .15); x = np.clip(NEED.get(name, 0) + x, -.40, .30) - NEED.get(name, 0); NEED[name] = NEED.get(name, 0) + x; return float(np.abs(x).max())


SECOND = dict(land=('r', .18), land_beat=('r', .18))      # where she lands, one foot takes the ground first (landings.py, COMES); here the other one is so many seconds later than in the clip as it was


def comes(b, base, heel):
    """A foot out of the air that stands at `b`: shut, open as a grip just before, the claws first, then the sole."""
    return [(b - .34, 34), (b - .06, -8), (b + .10, 0), (b + .50, heel)], [(b - .34, 40., 62., 84., -10.), (b - .14, -26., -16., 14., -34.), (b - .02, -10., -6., 4., -14.), (b + .07, 0., 2., 8., 6.), (b + .45, *base)], [(b - .36, .9), (b - .13, 0)]


def leaves(a, heel):
    """A foot that goes into the air at `a`: the heel comes up, she pushes off over the toes, they hang and shut."""
    return [(a - .34, heel), (a - .02, heel + 30), (a + .12, heel + 42), (a + .5, heel + 42)], [(a - .32, 0., 1., 4., 3.), (a - .03, 10., 5., 3., -12.), (a + .10, 30., 27., 23., -20.), (a + .34, 44., 60., 76., -24.), (a + .6, 44., 60., 76., -24.)], [(a, 0), (a + .30, .85)]


def lay(name, T, V, K):
    """The commands of a clip as it was -> the same clip on these legs."""
    one = lambda k: V[k][:, 0].copy(); n = len(T); before = dict(V); V = dict(V); gf, air, ruled = np.clip(one('gf'), 0, 1), np.clip(np.abs(one('air')), 0, 1), np.clip(one('ruled'), 0, 1) * (1 - sm(T / .15) if name.startswith('rage_bite') else 1); kick = np.maximum(np.maximum(one('kick_l'), one('kick_r')), 0); w = np.maximum(stands(one('high')), ruled) * (1 - air); m_ = int(.12 * HZ); kick, drawn = soft(A([kick[max(i - m_, 0):i + m_ + 1].max() for i in range(n)]), .05), {k: soft(np.maximum(-one('kick_' + k), 0), .05) for k in 'lr'}; V['high'] = V['high'] + NEED.get(name, 0 * T)[:, None]
    down = 0. if any(x in LYING for x in (name, *S.LINKS.get(name, ())[:2])) else (1 - w) * (1 - air); starts = 1.
    if name in landings.CLIMBS: down = down * (1 - sm((T - 1.30) / .16) * (1 - sm((T - 2.3) / .3)))      # up the slope she stretches, the rump doesn't come up
    if name == 'rage_out': starts = sm(T / .4)                                              # it begins in a stance that is said for these legs already
    w_ = w; w, down = w * starts, down * starts;  V['high'] = V['high'] + (UP * (w + .5 * down))[:, None]; V['pitch'] = V['pitch'] + (NOSE * w + (NOSE - 4.) * down)[:, None]; m = V['mouth'].copy(); m[:, 1] += CHIN * w * sm((m[:, 1] - 1.9) / .9); V['mouth'] = m; busy = {}; w = w_; mine, on_, hip_ = landings.told(name, T, F1, HEEL) if name in landings.COMES else ({}, {}, 0.); stood = {}
    if name == 'rage_out': i0 = int(np.argmin(np.abs(T))); stood = {k: {q: V[f'{q}_{k}'][i0].copy() for q in ('heel', 'toe', 'grip', 'point', 'slant', 'knee')} for k in 'lr'}
    for k in 'lr':
        gone = 0 * T
        if name in SECOND and SECOND[name][0] == k:
            t0 = next((T[j] for i, j in rises(np.maximum(V['foot_' + k][:, 2], 0) * gf) if gf[i] < .5 and T[min(j, n - 1)] > 0), 0.); gone = SECOND[name][1] * (1 - sm((T - t0 - .45) / .7)); V['foot_' + k] = V['foot_' + k][np.clip(np.arange(n) - np.round(gone * HZ).astype(int), 0, n - 1)]; V['behind_' + k] = gone[:, None]
        gk = gf[np.clip(np.arange(n) - np.round(gone * HZ).astype(int), 0, n - 1)]; fo = V['foot_' + k].copy(); up = np.maximum(fo[:, 2], 0); fo[:, :2] += OFF[k]; low = np.where(up < .9, up * (1 - .55 * (1 - sm((up - .5) / .4))), up); fo[:, 2] = np.where(fo[:, 2] > 0, ruled * up + (1 - ruled) * low, fo[:, 2]); fo[:, 2] = fo[:, 2] * (1 - .30 * drawn[k]) + (.90 if name.startswith('net_') else .52) * soft(np.maximum(one('kick_' + k), 0), .05) + .25 * kick * (np.abs(one('kick_' + k)).max() > 0); V['foot_' + k] = fo      # so long a foot needs more room under it, also as it comes back
        if name.startswith('chained_free_') and (k == 'l') == name.endswith('left'): b = np.clip((T - 1.72) / .52, 0, 1); fo[:, 2] += .62 * np.sin(np.pi * b ** .9) ** 1.5; up = np.maximum(up, fo[:, 2])      # the foot she lay on steps under her while the other one carries her: over the ground, not along it
        if 'kick_' in name and np.abs(one('kick_' + k)).max() > 0: fo[:, 2] += .32 * sm((T - .50) / .10) * (1 - sm((T - .66) / .09)) - .15 * sm((T - .69) / .07) * (1 - sm((T - .81) / .05))      # and on its way back under her
        if name.startswith('net_kick') and np.abs(one('kick_' + k)).max() > 0: fo[:, 2] *= 1 - .3 * sm((T - .66) / .08) * (1 - sm((T - .80) / .08))      # in the net her hips are low: the foot comes back flatter, or the knee is shut too far
        h = V['heel_' + k][:, 0].copy(); hung = np.clip(one('hung_' + k), 0, 1); told = h.copy(), V['toe_' + k].copy(), one('grip_' + k), one('point_' + k); toe, grip, point = V['toe_' + k].copy(), one('grip_' + k), one('point_' + k); free = (1 - ruled)
        air_ = 0 * T; base = np.tile(A(TOE0), (n, 1)); toe = toe * ruled[:, None] + base * free[:, None]; point = point * ruled + POINT * free; h0 = HEEL[k] * (.35 + .65 * w); heel = h + h0; b_ = np.zeros(n)
        for i, j in rises(up * free * gk):
            a, b = T[i], T[min(j, n - 1)]
            if b - a < .12: continue
            if gk[i:j].min() < .5:
                air_[i:j] = 1.
                if gk[i] >= .5 and gk[j - 1] >= .5: continue                                  # it only swings through the air between two stands
                kh, kt, kg = leaves(a, float(heel[max(i - int(.4 * HZ), 0)])) if gk[i] >= .5 else comes(b, TOE0, float(heel[min(j + int(.6 * HZ), n - 1)])); on = sm((T - kh[0][0]) / .2) * (1 - sm((T - kh[-1][0] + .1) / .1) * (gk[i] < .5)); heel = heel * (1 - on) + path(T, kh, .02).reshape(n) * on; toe = toe * (1 - on[:, None]) + path(T, kt, .015).reshape(n, 4) * on[:, None]; grip = grip * (1 - on) + np.clip(path(T, kg, .02).reshape(n), 0, 1) * on
                if gone.any(): b_ = np.maximum(b_, .8 * ((T > b - gone.max()) & (T < b)))
                continue
            hh = float(heel[max(i - int(.4 * HZ), 0)]), float(heel[min(j + int(.4 * HZ), n - 1)]); far = np.linalg.norm(fo[min(j, n - 1), :2] - fo[i, :2]); big = float(np.clip(.45 + far / 1.5, 0, 1)); kh, kt, kg = H.lifts(a, b, *hh, 22 * big * min(1., .35 + a / .5 if a > 0 else 1.), .4 + .6 * big); kh, kt, kg = ([(max(x, .5 * a) if 0 < a < .46 else x, *y) for x, *y in K_] for K_ in (kh, kt, kg)); s0, s1 = kh[0][0], kh[-1][0]; on = sm((T - s0) / .3) * (1 - sm((T - s1 + .3) / .3))
            heel = heel * (1 - on) + path(T, kh, .03).reshape(n) * on; toe = toe * (1 - on[:, None]) + path(T, kt, .02).reshape(n, 4) * on[:, None]; grip = grip * (1 - on) + np.clip(path(T, kg, .02).reshape(n), 0, 1) * on; b_ = np.maximum(b_, big * ((T > a) & (T < b)))
        fo[:, 2] = np.where((air_ > 0) & (fo[:, 2] > 0), np.maximum(fo[:, 2], up), fo[:, 2]); V['foot_' + k] = fo; u_ = drawn[k][:, None]; toe, grip = toe * (1 - u_) + A((34., 50., 62., -30.)) * u_, grip * (1 - u_[:, 0]) + .8 * u_[:, 0]      # before a kick the claws are drawn in
        busy[k] = soft(b_ * free, .13); V['heel_' + k], V['toe_' + k], V['grip_' + k], V['point_' + k] = (x.reshape(n, -1) * (1 - hung[:, None]) + y.reshape(n, -1) * hung[:, None] for x, y in zip((heel, toe, grip, point), told))
        if k in on_:                                                                          # she comes down hard: the accepted landing's legs until the foot carries her
            c = on_[k][:, None]
            for q in ('foot', 'heel', 'toe', 'grip', 'point', 'knee'): V[f'{q}_{k}'] = mine[f'{q}_{k}'] * c + V[f'{q}_{k}'] * (1 - c)
            V['hung_' + k], V['trail_' + k] = mine['hung_' + k], mine['trail_' + k]
            if 'slant_' + k in mine: V['slant_' + k] = mine['slant_' + k] * c + V['slant_' + k] * (1 - c)
        if k in stood:                                                                        # each foot stands as it stood until it goes
            a0, a1 = landings.CLIMBS[name][k == 'r'], (.20, .44)[k == 'r']; c = 1 - sm((T - a0) / .26)[:, None]; V['foot_' + k] = V['foot_' + k].copy(); V['foot_' + k][:, :2] -= OFF[k] * (1 - sm((T - a1) / .16))[:, None]
            for q, v in stood[k].items(): was = np.where((T > 0)[:, None], v[None], before[f'{q}_{k}']); V[f'{q}_{k}'] = was * c + (0. if q == 'slant' else V[f'{q}_{k}']) * (1 - c)
    x = busy['r'] - busy['l']; V['hip'] = V['hip'] + np.stack([7. * x, -4. * x, 0 * x], 1) * w[:, None]; V['side'] = V['side'] + (.14 * x * w)[:, None]
    chained = sm((before['high'][:, 0] - 2.2) / .6) if any('chained' in x for x in (name, *S.LINKS.get(name, ())[:2])) else 1.; V['tall'] = np.maximum(gf * chained * (1 - sm((np.abs(one('roll')) - 30.) / 20.)), np.maximum(one('hung_l'), one('hung_r')))[:, None]; V['fits'] = np.ones((n, 1)); V['hip'] = V['hip'] + hip_; V['stretches'] = (1 - ruled)[:, None]
    for k in 'lr':                                                                            # the foot that kicks goes the old way, as high as these legs' ball wants it; the other one stands as ever, and the hips stay as they were
        if np.abs(one('kick_' + k)).max() > 0: u = sm(kick / .25)[:, None]; V['old_' + k], V['over_' + k], V['hip'], V['stretches'] = u, S.OVER * u, V['hip'] * (1 - u), V['stretches'] * (1 - u)
        if name.startswith('chained_free_') and (k == 'r') == name.endswith('left'): V['over_' + k] = (.17 * sm((T - .35) / .25) * (1 - sm((T - 1.35) / .25)))[:, None]      # the foot she sets down first, while she still goes the old way
    if on_: V['tall'], V['gf'] = np.ones((n, 1)), np.ones((n, 1))
    return V


def plan(name, pre, post):
    if name == landings.WHOLE: T, V, *rest = landings.whole(pre, post, lay, OLD_PLAN); V['high'] = V['high'] + NEED.get(name, 0 * T)[:, None]; return (T, V, *rest)
    T, V, *rest = OLD_PLAN(name, pre, post); return (T, V if name.startswith('gray_') or name in landings.TALL else lay(name, T, V, None if name in S.STATES else S.LINKS[name][3]), *rest)


def again(W, n, f, tries={}):
    """Once more, at most twice, while the legs ask for another height of the body."""
    tries[n] = tries.get(n, 0) + 1                                                       # noqa: B006
    if tries[n] > 2 or needs(n) < .03: return None
    S.REACH.clear(); f.truncate(0); f.seek(0); MAKE(W, [n]); return 1.


def make(W, names):
    """standing.py's make, one after the other, and one line of what matters about each: T | name | how near thigh and shin are folded and how far stretched, left and right, and when | what jerks most | how far it begins and ends off the clips beside it."""
    import contextlib, io
    from flight import FPS
    for n in names or [n for n in (*S.STATES, *S.LINKS)]:
        S.REACH.clear(); f = io.StringIO()
        with contextlib.redirect_stdout(f):
            MAKE(W, [n]); most = 0.
            while n in S.LINKS and S.plan is plan and not n.startswith('gray_') and n not in landings.TALL and most is not None: most = again(W, n, f)
        told = f.getvalue(); print(told, end='', flush=True)
        of_ = n if os.path.exists(f'{W}/{n}.npz') else S.CUT[n][-1][0]                          # a performance that is cut into several clips: the last of them
        legs = []; np.savez(f'{W}/{n}.legs.npz', **{x: A(S.REACH.get(s, [(0,) * 14])) for s, x in ((1, 'l'), (-1, 'r'))}); slid = 0.
        for s in (1, -1): t = A(S.REACH.get(s, [(0,) * 14])); t = t[t[:, 0] >= 0] if (t[:, 0] >= 0).any() else t; on_ = t[t[:, 13] < .02] if (t[:, 13] < .02).any() else t; a, b = t[t[:, 1].argmin()], on_[on_[:, 1].argmax()]; legs.append(f'{a[1]:.2f} at {a[0]:.2f} to {b[1]:.2f} at {b[0]:.2f}'); g_ = on_[:, 11:13]; slid = max(slid, float(np.hypot(*(g_ - g_[0]).T).max()))
        Q = np.load(f'{W}/{of_}.npz')['Q'].astype(float); v = np.degrees(2 * np.arccos(np.clip(np.abs((Q[1:] * Q[:-1]).sum(2)), 0, 1))); j = np.abs(np.diff(v, axis=0)); own = [i for i, m in enumerate(S.r.names) if m.startswith(('thigh', 'lower_leg', 'hind', 'toe', 'pelvis', 'spine'))]; i = max(own, key=lambda i: j[:, i].max())
        o = [i for i, m in enumerate(S.r.names) if i not in own and not m.startswith(('wing_skin', 'eyelid', 'lip'))]; o_ = max(o, key=lambda i: j[:, i].max()); cut = lambda a, b: told.split(a)[1].split(b)[0] if a in told else '-'
        print(f"T | {n} | L {legs[0]}, R {legs[1]} | legs {j[:, i].max():.1f} {S.r.names[i]} {j[:, i].argmax() / FPS:.2f}, else {j[:, o_].max():.1f} {S.r.names[o_]} {j[:, o_].argmax() / FPS:.2f} | foot {cut('foot ', ' (')} | {cut('begins ', ' (')}, home {cut('led home ', ' (')}{cut('seam ', ' (') if 'seam ' in told else ''} | gives {slid:.2f} m, body {np.ptp(NEED.get(n, np.zeros(1))):.2f} m", flush=True)


MAKE, PERFORM = S.make, S.perform


def perform(name):
    M, end = PERFORM(name); return (landings.rooted(name, M), end) if name == landings.WHOLE else (shut(M, 'L' if name.endswith('left') else 'R') if 'kick_' in name else M, end)


CLOSED = {**{a: (30., 34., 24.) for a in (1, 2, 3)}, 4: (36., 22., 26.)}                      # airfit.py's: so far each joint of a toe closes, foot to claw
def shut(M, x):
    """The foot that kicks is drawn in the old way, by turns of its own: here none of its toes' joints closes deeper than the claws bear (the back one's went into the sole). Everything else stays as it is."""
    r = S.r; M = M.copy()
    for a, most in CLOSED.items():
        js = [r.i(f'toe{a}_{j}_{x}') for j in (1, 2, 3)]; ps = [r.i(f'hind_foot_{x}'), *js]; R = [M[:, p, :3, :3].transpose(0, 2, 1) @ M[:, j, :3, :3] for p, j in zip(ps, js)]; s = -1. if a < 4 else 1.; R = [calmed(R_) for R_ in R]
        for p, j, R_, m in zip(ps, js, R, most):
            c = s * np.degrees(np.arctan2(R_[:, 1, 2] - R_[:, 2, 1], R_[:, 1, 1] + R_[:, 2, 2])) * TURN; less = c - (m - 2. * np.logaddexp(0, (m - c) / 2.)) - 2. * np.log1p(np.exp(-m / 2.)); less = np.where(c > 0, np.maximum(less, 0), 0); D = M[:, p, :3, :3] @ R_ @ np.stack([S.nose_up(-s * v) for v in less])
            at = np.einsum('tab,b->ta', M[:, p, :3, :3], r.head[j]) + M[:, p, :3, 3]; M[:, j, :3, :3] = D; M[:, j, :3, 3] = at - np.einsum('tab,b->ta', D, r.head[j])
    return M


def calmed(R, wide=2.2):
    """Turns over time: while the foot is drawn in, from .10 to .42 s, no picture jumps away from the ones beside it (there the toes go over from the new way of laying them to the old one)."""
    t = np.arange(len(R)) / 60.; w = sm((t - .10) / .06) * (1 - sm((t - .34) / .08)); k = np.exp(-.5 * (np.arange(-8, 9) / wide) ** 2); k /= k.sum(); m = np.stack([np.convolve(np.pad(v, 8, 'edge'), k, 'valid') for v in R.reshape(len(R), 9).T], 1).reshape(-1, 3, 3); m = R * (1 - w)[:, None, None] + m * w[:, None, None]
    u, _, v = np.linalg.svd(m); return u @ v


TURN = float(np.sign((lambda R: np.arctan2(R[1, 2] - R[2, 1], R[1, 1] + R[2, 2]))(S.nose_up(10.))))


def other_way(f, half=S.STRIDE / 2):
    """The same loop to the other side: left and right change places, half a stride later."""
    def g(u):
        d = f(u + half); n = len(u); e = {}
        for k, v in d.items():
            if k in ('stamps', 'hold', 'legs'): e[k] = v; continue
            v = np.broadcast_to(A(v, float), (n,)) if np.ndim(v) == 0 else A(v, float); j = k[:-1] + dict(l='r', r='l')[k[-1]] if k[-2:] in ('_l', '_r') else k
            if k in ('roll', 'yaw', 'side', 'curl', 'sway', 'fling', 'bend', 'lash'): v = -v
            if k[:5] in ('hand_', 'foot_') or k in ('mouth',): v = v * A((-1, 1, 1.))
            if k == 'look': v = v * A((1, -1, -1.))
            if k == 'hip': v = v * A((-1, -1, 1.))
            e[j] = v
        return e
    return g


def on():
    """From here on every clip of standing.py and of the scripts that hang on it stands on the new legs."""
    if not legshape.NOW: raise SystemExit('onlegs.py wants LEGSHAPE: a file of legshape.py')
    landings.add(); S.perform = perform; S.plan, S.steps, S.make = plan, steps, make; T = S.STATES; T.update(stand=(undone(H.stand, 0.), 7.8), walk=(undone(H.walk), 2 * S.STRIDE))
    for n, w in (('walk_left', 14.), ('walk_right', -14.)): T[n] = (undone(lambda u, w=w: H.walk(u, w=w)), 2 * S.STRIDE)
    a, b, E, k = S.LINKS['lunge']; S.LINKS['lunge'] = (a, b, E, dict(k, feet=lambda T: S.strides(T, k['root'], dict(hand_r=(.75, 1.17, 1.5), hand_l=(.80, 1.24, 1.6), foot_r=(.94, 1.44, 1.0), foot_l=(.99, 1.52, 1.0)))))      # her feet let go a little sooner: she is thrown so far in that moment that the legs would be torn out
    for n, w in (('turn_left', S.TURNS), ('turn_right', -S.TURNS)): T[n] = (undone(H.turn if w > 0 else other_way(H.turn)), 2 * S.STRIDE)


if __name__ == '__main__':
    W, of, *names = sys.argv[1:]
    if os.environ.get('AS_IT_WAS'): S.make = make                                              # the clips as they are, on today's legs, only to have the same line about each
    else: on()
    if of == '-': S.make(W, names)
    else: sys.modules.setdefault('onlegs', sys.modules['__main__']); sys.argv = [of, W, *names]; runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), of), run_name='__main__')
