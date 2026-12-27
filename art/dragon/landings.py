# SPDX-License-Identifier: MIT
"""The rage's own landings on legs of another shape, out of heavy.py's moves: `rage_land` (down along a slope until the first foot tears the ground, the scene's -26.0 s), which goes on without a cut into `rage_charge_land`, the charge for whoever comes down like that (`rage_charge` begins in standing, as ever); `rage_blow`, the strike into her crater; `rage_braced`, how she stands there; `rage_out`, the climb out of that stance. onlegs.py makes them:
onlegs.py <folder> landings rage_down | rage_braced rage_blow rage_out
`rage_down` is one performance of 15.67 s, cut at -26.0: what plays before it is rage_land, what plays after it is rage_charge_land, as long as rage_charge has always been. Her body is still 1.2 m up and 3.6 m behind her place in that moment; the mod has her root there already (`arrives`), the rest of the way is in the clip itself."""
import sys
import numpy as np
import charge as C, heavy as H, standing as S, storm
from flight import sm, HZ
from ground import path
from rig import A

LANDS_AT = 100 / 60                                                                          # rage_land's length: the picture in which her left foot takes the ground
WHOLE = 'rage_down'; TALL = {'rage_blow', 'rage_braced', 'gray_braced', 'strike', 'bomb'}                  # said for these legs already
BODY, LEGS = (2.90, 3.62), (4.70, 4.92)                                                     # from when to when body and legs go over from the landing's commands into the charge's
OF_LEGS = tuple(f'{a}_{k}' for a in ('foot', 'heel', 'toe', 'grip', 'point', 'knee', 'hung', 'trail', 'slant', 'kick', 'behind') for k in 'lr') + ('hip', 'tall', 'ruled')


idle = lambda T: sm((T - 5.) / 1.5) * (1 - sm((T - 7.5) / 1.5))                             # in rage_down: her hands stand, her wings carry nothing


def whole(pre, post, lay, old_plan):
    """The commands of the landing and, from where everything she weighs has come down, those of the charge."""
    END = LANDS_AT + C.END; T = np.arange(int(round((pre + END + post) * HZ)) + 1) / HZ - pre; Tl, Vl, sl, PA, *_ = old_plan('gray_land', pre, post); Tc, Vc, sc, _, PB, _ = old_plan('rage_charge', 2.6, post); Vc = lay('rage_charge', Tc, Vc, None)
    pick = lambda T_, V_, at: {k: v[np.clip(np.round((at - T_[0]) * HZ).astype(int), 0, len(T_) - 1)] for k, v in V_.items()}; L, G = pick(Tl, Vl, T), pick(Tc, Vc, T - LANDS_AT); i = int(np.argmin(np.abs(T - 3.02)))
    for k in ('hand_l', 'hand_r'): L[k] = L[k].copy(); L[k][:, :2] += (G[k][i, :2] - L[k][i, :2]) * sm((T - 2.0) / .55)[:, None]      # the hands strike where the charge has them stand
    L['stretches'] = sm((T - 2.4) / .5)[:, None]; w = lambda a: sm((T - a[0]) / (a[1] - a[0]))[:, None]; b, l = w(BODY), w(LEGS)
    V = {k: L[k] * (1 - (l if k in OF_LEGS else b)) + G[k] * (l if k in OF_LEGS else b) for k in G}
    p = np.r_[0, np.cumsum((V['rate'][1:, 0] + V['rate'][:-1, 0]) / 2)] / HZ; at = idle(T); V['rate'] = V['rate'] + (at / (at.sum() / HZ) * (-p[-1] % 1.))[:, None]      # the last braking beat leaves the wings' beat somewhere in the middle; while it has no force it is wound on to its top, from where rage_charge draws the wings up
    return T, V, [x for x in sl if x[0] < 3.2] + [(t + LANDS_AT, *y) for t, *y in sc if t > 1.25], PA, PB, END


def arrives(T):
    """How the mod moves her root in rage_land: heavy.py's slope, only that it is at her place, still and level, when the first foot strikes."""
    T = np.asarray(T, float); g = np.arange(-9., 20., 1 / HZ); P, N = H.comes_in(g); U = LANDS_AT; j = int(round((U + 9) * HZ)); a = .25; s = np.clip((g - a) / (U - a), 0, 1)[:, None]; h = U - a; X = np.c_[P, N]; v = np.gradient(X, 1 / HZ, axis=0)[j]; d = (3 * s ** 2 - 2 * s ** 3) * X[j] + (s ** 3 - s ** 2) * h * v
    Y = np.where((g < U)[:, None], X - d, 0.); i = np.clip(np.round((T + 9) * HZ).astype(int), 0, len(g) - 1); return Y[i, :2], Y[i, 2]


def rooted(name, Vr):
    """The same pictures, counted from the root the mod has (`arrives`)."""
    from rig import nose_up
    W, Rm, Pm = S.WORLD[name]; t = np.arange(len(W)) / S.FPS; P, N = arrives(t); Rn = np.stack([nose_up(a) for a in N]); Pn = np.c_[0 * t, S.PIVOT[1] + P[:, 0], S.PIVOT[2] + P[:, 1]]; M = W.copy(); M[:, :, :3, 3] -= Pn[:, None]; M[:, :, :3] = np.einsum('tba,tjbc->tjac', Rn, M[:, :, :3]); M[:, :, :3, 3] += S.PIVOT; M[:, :, :3, 3] /= S.Z; M[:, 0] = np.eye(4); return M


def climbing(T, V):
    """storm.py's way out of the crater, begun from where hands and feet stand: each stays there until it goes. Less far ahead in the crouch and higher up the slope than on the shorter legs, or these would be pulled out of their joints."""
    out = storm.climbing(T, V); i = int(np.argmin(np.abs(T))); FAR = storm.FAR
    if braced(V, i):
        for k, at, first, over in (('hand_l', .14, (5.25, 4.40), .16), ('hand_r', .14, (-4.6, 5.6), .16)):
            was = V[k][i].copy(); P = out[k].copy(); go = (was[:2] - first) * (1 - sm((T - at) / over))[:, None]; m = (T > 0) & (T < at); P[T >= at, :2] += go[T >= at]; P[m] = was; out[k] = P
    stands = S.STATES['stand'][0]((T - storm.OUT) % S.STATES['stand'][1])
    for k, at, K in (('foot_l', .20, [(.36, 1.75, -1.3, .5), (.50, 1.7, -.5, 0.), (.58, 1.7, -.45, -.4), (1.14, 1.7, -.45, -.1), (1.30, 1.8, 2.4, .6), (1.47, 1.75, 5.0, 0.), (1.55, 1.75, 5.1, -.4), (2.02, 1.75, 5.1, -.2), (2.20, 1.7, 6.8, .35), (2.36, 1.47, 8.0, 0.), (2.44, 1.45, 8.0, -.4)]),
                     ('foot_r', .44, [(.60, -1.75, -1.6, .5), (.76, -1.7, -.9, 0.), (.84, -1.7, -.8, -.4), (1.17, -1.7, -.8, -.1), (1.40, -1.8, 2.4, .6), (1.60, -1.75, 5.5, 0.), (1.68, -1.75, 5.6, -.4), (2.16, -1.75, 5.6, -.2), (2.46, -1.7, 6.7, .40), (2.74, -1.47, 7.4, 0.), (2.82, -1.45, 7.4, -.4)])):
        was = V[k][i].copy(); e = np.broadcast_to(A({**S.BASE, **stands}[k], float), (len(T), 3)) + (0, FAR, 0); P = S.led(T, [(-.4, *was[:2], -.1), (at - .06, *was[:2], -.1), (at, *was[:2], 0.)] + K, e, storm.OUT); P[T <= 0] = V[k][T <= 0]; out[k] = P
    return out


HOLDS = 1.6                                                                                  # with the 3.3 s of rage_blow the 4.9 s she has always lain in her crater, in which every hit does more harm


def holds(u, P=HOLDS):
    """rage_braced as the fight has it: one round, between rage_blow and rage_out, which both know heavy.py's long one. It begins and ends where that one begins, just as fast; in between one hard breath, and the weight goes over to one leg and back."""
    return H.braced(u, P, b=H.breaths(u, P, 1, skew=.12), x=.41 * np.sin(2 * np.pi * u / P))


braced = lambda V, i: V['tall'][i, 0] > .5                                                    # she climbs out of rage_braced, which is said for these legs already
CLIMBS = {'bomb_out': (0., 0.), 'rage_out': (.20, .44)}                                       # until when a foot stands as rage_braced has it: left, right

# where she comes down hard on the ground, in clips whose length and hits stay: her legs do what they do in the accepted landing (heavy.py), only at these moments. of: whose legs; when the left foot takes the ground, and the right one; where each then stands
COMES = dict(strike_land=dict(of='gray_land', u=1.67, v=1.87, was=(H.FIRST, H.SECOND), near=(.90, -.50)), leap_land=dict(of='gray_land', u=.90, v=1.08, was=(H.FIRST, H.SECOND)), bomb_land=dict(of='gray_blow', u=.70, v=.84, was=(.61, .71), at=dict(l=(1.70, -2.11), r=(-1.70, -2.25))))
HANGS = 'trail', 'knee', 'heel', 'toe', 'grip', 'point'


def told(name, T, stood, heel):
    """What the legs of such a clip do: ({command: numbers at T}, {side: how much of that counts}); afterwards they stand as onlegs.py has them."""
    c = COMES[name]; K = S.LINKS[c['of']][3]; first = {**S.BASE, **S.STATES[S.LINKS[c['of']][0]][0](np.zeros(1))}; out, on = {}, {}
    for j, k in enumerate('lr'):
        t0 = (c['u'], c['v'])[j]; d = t0 - c['was'][j]; x, z = c.get('at', stood)[k]
        for n in (*HANGS, 'hung'):
            a = A(first[f'{n}_{k}'], float).reshape(-1); a = a if len(a) > 1 or n not in ('trail', 'toe') else np.tile(a, 3 if n == 'trail' else 4); q = [(t, *a) if isinstance(v[0], str) else (t, *v) for t, *v in K[f'{n}_{k}'] if t <= c['was'][j] + 1.25 and not (isinstance(v[0], str) and t > 0)]
            if n == 'toe' and c['of'] == 'gray_blow': sl = H.steep_at(x, z) - (H.SL, H.SR)[j]; q = [(t, *v) if t <= c['was'][j] else (t, v[0] + sl, v[1] + sl, v[2] + sl, v[3] - sl) for t, *v in q]; out['slant_' + k] = np.full((len(T), 1), H.steep_at(x, z))
            if n == 'heel': q = [v for v in q if v[0] < c['was'][j] + .3] + [(c['was'][j] + .9, heel[k] + 12), (c['was'][j] + 1.4, heel[k])]
            v = path(T - d, q, .02); out[f'{n}_{k}'] = v.reshape(len(T), -1)
        nx, nz = c.get('near', (1.02, -.35)) if k == 'l' else (1.02, -.35); out['foot_' + k] = path(T, [(t0 - .6, (nx + .03) * x, z + nz - .20, 1.5), (t0 - .25, (nx + .01) * x, z + nz - .10, .8), (t0, nx * x, z + nz, 0.), (t0 + .24, x, z, 0.), (t0 + 1., x, z, 0.)], .02); on[k] = 1 - sm((T - t0 - .55) / .5)
    U = c['u']; m = 1 - sm((T - c['v'] - .7) / .5); hip = path(T, [(U - .87, 0., 0., 0.), (U - .37, 3., -6., 14.), (U, 4., -8., 14.), (U + .13, -8., -4., 11.), (c['v'] + .18, 8., 5., 5.), (c['v'] + .42, 3., 2., 4.), (c['v'] + .75, -2., -1., 0.), (c['v'] + 1.1, 0., 0., 0.)], .02) * m[:, None]
    return out, on, hip * (.8 if name == 'bomb_land' else 1.) * sm(T / .2)[:, None]


def add():
    """These clips beside the others."""
    K = dict(S.LINKS['rage_charge'][3]); L = H.landing()[3]; later = lambda k: [(a + LANDS_AT, b + LANDS_AT) for a, b in K.get(k, ())]
    S.STATES.update(strike=S.STATES['gray_strike'], bomb=S.STATES['gray_bomb'], rage_braced=(holds, HOLDS)); S.PRE.update(strike=2, bomb=2, rage_braced=3); S.GROUNDS.update(rage_blow=storm.bowl, rage_braced=storm.bowl, rage_out=storm.slope)
    S.LINKS[WHOLE] = ('strike', 'rage_crouch', LANDS_AT + C.END, dict(led=K['led'], muscle=K['muscle'], unroll=later('unroll'), carried=H.comes_in, hold=L['hold'] + [(5., 'aim', 1.)], legs=L['legs'] + [(5., 'trail', 1.)]))
    S.CUT[WHOLE] = (('rage_land', 0., LANDS_AT, 'strike', 'rage_charge_land'), ('rage_charge_land', LANDS_AT, LANDS_AT + C.END, 'rage_land', 'rage_crouch'))
    a, b, E, k = S.LINKS['gray_blow']; S.LINKS['rage_blow'] = ('bomb', 'gray_braced', E, k); a, b, E, k = S.LINKS['bomb_out']; S.LINKS['bomb_out'] = (a, b, E, dict(k, limbs=climbing, high=[(2.10, 2.55) if x[0] == 2.10 else x for x in k['high']])); S.LINKS['rage_out'] = ('gray_braced', 'stand', E, S.LINKS['bomb_out'][3])
    a, b, E, k = S.LINKS['strike_land']; S.LINKS['strike_land'] = (a, b, E, dict(k, high=[(0, 'A'), (1.30, 4.4), (1.64, 3.98), (1.90, 3.38), (2.12, 2.62), (2.44, 3.04), (2.82, 2.84), (3.3, 'B')], roll=[(0, 'A'), (1.67, 0), (1.84, 4), (2.12, -4), (2.46, 2.5), (2.85, -1), (3.3, 'B')], side=[(0, 'A'), (1.67, 0), (1.86, .20), (2.16, -.22), (2.7, .08), (3.3, 'B')]))      # one foot, then the other, and the breast sinks a second time, softer

    out_ = lambda s: (0., float(storm.climbs(A([float(s)]))[0][0, 0]) - storm.ROOT, float(storm.climbs(A([float(s)]))[0][0, 1]), 0., 0.); land = lambda s: (lambda P, N: (0., float(P[0, 0]), float(P[0, 1]), float(N[0]), 0.))(*arrives([float(s)]))
    H.WAYS.update(rage_land=land, rage_blow=H.WAYS['gray_blow'], rage_braced=H.WAYS['gray_braced'], rage_out=out_, bomb_out=out_, bomb_land=H.WAYS['gray_blow'], bomb_stuck=H.WAYS['gray_braced'], strike=H.WAYS['gray_strike'], bomb=H.WAYS['gray_bomb'])
    H.BREAKS.update(rage_blow=H.BREAKS['gray_blow'], bomb_land=H.BREAKS['gray_blow'], rage_braced=-1., rage_out=-1., bomb_stuck=-1., bomb_out=-1.)

if __name__ == '__main__': S.make(sys.argv[1], sys.argv[2:])
