# SPDX-License-Identifier: MIT
"""She strikes the ground and lies there: crash.py <folder of the clips, with fall.npz> <folder for this> [slope: level, rises, drops, left, right] [seconds]. limp.py works out what her weight does; this gives it the beginning (out of the fall, as the game has it at that moment) and turns what comes out into a clip whose `root` stands still."""
import os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import limp, show
from limp import mq, qR, qm, qc, qr, qn, un
from rig import A, turn, nose_up, to_left, lean_left
from stances import turned
from flight import sm

FPS = 60; LENGTH = float(os.environ.get('LONG', 4.2)); rad, deg = np.radians, np.degrees
# how she comes down: nose, roll and turning (degrees, degrees a second), how fast downwards and ahead (m/s), and the picture of which clip she is in then. `low`: beaten low in a dive or a pull-out, flat and fast; the numbers are those the mod has 1.3 s after it (DragonWay.Drops)
KINDS = dict(high=dict(nose=-50., roll=34., spin=38., down=29., along=19., before=.15, of=('fall', 0.), turns=((0, 38.), (.15, 46), (.4, 62), (.7, 50), (1.1, 24), (1.6, 4), (1.9, 0))),
             low=dict(nose=-20., roll=15., spin=16., down=12., along=24., before=.2, of=('fall_in', 1.3), turns=((0, 16.), (.3, 14), (.8, 8), (1.6, 0), (1.9, 0))))
kind = lambda slope: KINDS['low' if slope.startswith('low_') else 'high']


def rests(z, i):
    """A picture of a clip as turns away from rest, (189, 3, 3), and where every joint is, metres."""
    r = show.dragon().rig; G = r.rest(); Q, X = z['Q'][i].astype(float), z['X'][i].astype(float); W = np.zeros((len(Q), 4, 4)); L = np.tile(np.eye(4), (len(Q), 1, 1)); L[:, :3, :3], L[:, :3, 3] = qR(Q), X
    for k, p in enumerate(r.parent): W[k] = L[k] if p < 0 else W[p] @ L[k]
    return W[:, :3, :3] @ np.swapaxes(G[:, :3, :3], 1, 2), W[:, :3, 3]


WINGS = dict(L=dict(arm=(.80, -.12, -.59), forearm=(.72, -.26, .65), f=((.80, -.03, -.60), (.50, -.02, -.87), (.16, -.01, -.99), (-.22, 0, -.97)), curl=5., lean=0.),      # the good one lies half open on the ground
             R=dict(arm=(-.52, -.30, -.80), forearm=(-.45, -.16, .88), f=((-.62, -.05, -.78), (-.42, -.03, -.91), (-.20, 0, -.98), (.04, .02, -1.)), curl=7., lean=-14.))      # the broken one crumpled beside her


def lies(b, D, wings=WINGS):
    """How her joints lie when nothing holds them any more: neck and tail in a flat curve, one against the other, the legs let go, one wing half open on the ground, the other one crumpled. Every bone towards the one it hangs on."""
    w = np.tile(A((0, 0, 0, 1.)), (len(b.n), 1)); W = np.tile(np.eye(3), (len(b.n), 1, 1)); T = {}
    for x, q in wings.items():
        s = 1 if x == 'L' else -1; up = lean_left(q['lean']) @ A((0, 1., 0)); T[f'wing_arm_{x}'], T[f'wing_forearm_{x}'] = (turned(b.u[b.at[f'wing_{k}_{x}']], un(A(q[k])), up) for k in ('arm', 'forearm'))
        for a in range(4):
            for j in range(4): n = f'wing_finger{a + 1}_{j + 1}_{x}'; T[n] = turned(b.u[b.at[n]], to_left(s * q['curl'] * (j - .6) * (1 - .2 * a)) @ un(A(q['f'][a])), up)
    for i, n in enumerate(b.n):
        k = int(n[-3:]) if n[-3:].isdigit() else 0; x = 1 if n.endswith('_L') else -1; P = W[max(b.up[i], 0)]; R = np.eye(3)
        if n.startswith('spine'): R = to_left(1.5)
        if n.startswith('neck'): R = to_left(8. if k < 8 else -5.) @ nose_up(-1.5)
        if n == 'head': R = to_left(-8.) @ lean_left(24.)
        if n.startswith('tail'): R = to_left(-3.5 if k < 9 else 5.)
        if n.startswith(('thigh', 'lower_leg', 'hind_foot')): R = D[b.j[b.up[i]]].T @ D[b.j[i]]; R = turn((0, 0, 1), 16. * x) @ R if n.startswith('thigh') else R      # they trail behind her as in the fall, a little apart
        if n in T: R = P.T @ T[n]
        W[i] = P @ R; w[i] = mq(R)
    return w


def whole(b, Q, X, D0):
    """All 189 joints out of the 79 bones: turns (pictures, 189, 3, 3) and places in the world. What the calculation doesn't know keeps to its bone as in the picture D0."""
    r = show.dragon().rig; Z = show.dragon().size; n = len(r.names); D = np.zeros((len(Q), n, 3, 3)); p = np.zeros((len(Q), n, 3)); own = {j: i for i, j in enumerate(b.j)}; D[:, 0] = np.eye(3); RQ = qR(Q); H = A(r.head) * Z; p[:, 1] = X[:, 0] + qr(Q[:, 0], b.head[0] - b.c[0])
    for i in range(1, n):
        k = r.parent[i]; D[:, i] = RQ[:, own[i]] if i in own else D[:, k] @ (D0[k].T @ D0[i])
        if i > 1: p[:, i] = p[:, k] + np.einsum('tab,b->ta', D[:, k], H[i] - H[k])
    return D, p


def look(D, p, path, cams, slope='level'):
    """A scene for filmsticks.py and paint.py, the ground at 0. cams: (eye, look, lens) of every picture."""
    lift = 0. if slope == 'level' else 45.; p, cams = p + A((0, lift, 0)), cams + A((0, lift, 0, 0, lift, 0, 0))      # the painter has a flat floor of its own at 0: a slope goes over it
    H = A(show.dragon().rig.head) * show.dragon().size; B = np.concatenate([D, (p - np.einsum('tjab,jb->tja', D, H))[..., None]], 3).astype('f4'); n = len(B); np.savez(path, **{'a.B': B, 'a.level': np.ones(n, int), 'a.heat': np.zeros(n), 'cam': np.c_[cams, np.zeros(n), np.full(n, .1)], 'sun': A((.55, .72, -.42)), 'fog': A((0, 10, 0.)), 'floor': A((0., 1., 0.)), 'level.floor': lift, 'level.tilt': -A(UPS[slope], float)[[0, 2]]}); print('SCENE', n)


UPS = dict(level=(0, 1, 0), rises=(0, 1, -.364), drops=(0, 1, .364), left=(.364, 1, 0), right=(-.364, 1, 0))      # twenty degrees
GRIPS = dict(level=(1., 1., 1.), rises=(.30, 2., .55), drops=(2.2, 3., .8), left=(1.7, 2.2, .8), right=(1.7, 2.2, .8))      # how hard the ground holds her against level ground: first, later, and from when on. On a slope she would else slip back, or on and on
UPS.update({'low_' + k: v for k, v in UPS.items()}); GRIPS.update(low_level=(1.05, 1.5, .9), low_rises=(.55, 1.8, .7), low_drops=(1.6, 2.2, .8), low_left=(2., 2.4, .8), low_right=(2., 2.4, .8))
PROPS = dict(drops=60., low_drops=60., low_left=60.)                                                                      # downhill she would trip over her own neck and come to lie on her back; that can't be mixed with how she lies on level ground, so there the wings hold her
ground = lambda slope, x, z: -(UPS[slope][0] * x + UPS[slope][2] * z)                       # how high the ground is there


def main(W, out, slope='level', seconds=LENGTH):
    t0 = time.time(); b = limp.Body(); o = kind(slope); NOSE, ROLL, SPIN, DOWN, ALONG, BEFORE = (o[k] for k in ('nose', 'roll', 'spin', 'down', 'along', 'before')); D, H = rests(np.load(f'{W}/{o["of"][0]}.npz'), int(round(o['of'][1] * FPS))); R = nose_up(NOSE) @ lean_left(-ROLL); U = UPS[slope]
    b.hang(D, H); q, x = b.pose(R @ D, R @ (H[1] - show.PIVOT)); spots = np.concatenate([(x[i] + qr(q[i], r))[:, 1] - t for i, r, t in b.spots]); x[:, 1] -= spots.min() - DOWN * BEFORE; V = A((0, -DOWN, ALONG)); w = np.tile(A((0, -rad(SPIN), 0)), (len(q), 1)); piv = A((0, DOWN * BEFORE - spots.min(), 0)); v = V + limp.cr(w, x - piv); print('pivot', piv[1].round(2), 'm over the ground; her feet', (piv - R @ show.PIVOT)[1].round(2), 'm; she weighs', b.m.sum().round(), 'kg')
    a = qm(qc(q[np.maximum(b.up, 0)]), q); a[0] = (0, 0, 0, 1); z = lies(b, D); z = np.where((a * z).sum(1, keepdims=True) < 0, -z, z); s = lambda t, p, k: np.clip((t - p) / k, 0, 1) ** 2 * (3 - 2 * np.clip((t - p) / k, 0, 1)); slow = np.array([1.05 if n.startswith('wing') else .7 for n in b.n])[:, None]; want = lambda t: qn(a + (z - a) * s(t, .15, slow)); rub = np.array([.45 if n.startswith(('spine', 'pelvis', 'neck')) else .65 if n.startswith('tail') else .38 for n in b.n]); g0, g1, at = A(os.environ['GRIP'].split(','), float) if 'GRIP' in os.environ else GRIPS[slope]; held = lambda t: rub * (g0 + (g1 - g0) * s(t, at, .4))
    wings = np.array([i for i, n in enumerate(b.n) if n.startswith('wing')]); lets = (1.35, wings, float(os.environ.get('WIDE', 1. if o is KINDS['low'] else 1.5))); base = slope.removeprefix('low_'); like = f'{out}/raw-{slope.removesuffix(base)}level.npz'
    if base != 'level' and os.path.exists(like) and not os.environ.get('ALONE'):             # on a slope the wings come to lie as on level ground, else one lies this way and one that way, and the graph can't mix them. Slowly and only towards how they lie in the end: one that follows the level clip moment by moment is lifted off the ground again
        L = np.load(like)['Q'][:, :]; L = qm(qc(L[:, np.maximum(b.up, 0)]), L); own = want; lets = None
        def want(t): a_ = own(t).copy(); l = L[-1][wings]; m = a_[wings]; l = np.where((l * m).sum(1, keepdims=True) < 0, -l, l); a_[wings] = qn(m + (l - m) * s(t, float(os.environ.get('FROM', .3)), float(os.environ.get('IN', 1.2)))); return a_
        b.w = b.w.copy(); b.w[wings] *= float(os.environ.get('PULL', 2.)); b.far = b.far.copy(); b.far[wings] *= float(os.environ.get('FAR', .7))
    Q, X, push = limp.fall(b, q, x, v, w, want, float(seconds), ((0, 0, 0), U), strong=lambda t: 1 + 7 * (1 - s(t, .10, .15)), rub=held, calm=lambda t: 5 * s(t, 1.7, 1.2), lets=lets, slack=lambda t: 1 - float(os.environ.get('SLACK', .9)) * s(t, .9, .6), props=(np.array([i for i, n in enumerate(b.n) if n.startswith(('spine', 'pelvis'))]), 30., float(os.environ.get('PROP', PROPS.get(slope, 0.))), .4), say=True); os.makedirs(out, exist_ok=True); np.savez(f'{out}/raw-{slope}.npz', Q=Q, X=X, push=push, piv=piv, up=un(A(U, float)), D0=D); print('worked out in', round(time.time() - t0, 1), 's')


quint = lambda x: (lambda s: s ** 3 * (s * (6 * s - 15) + 10))(np.clip(x, 0, 1))                    # DragonFlight.Soft
yaw = lambda h: A(((np.cos(h), 0, -np.sin(h)), (0, 1, 0), (np.sin(h), 0, np.cos(h))))
FLAT, OVER, DEAD = 1.1, .3, 5.2                                                             # DragonFlight.FlatIn and SlidesOver; how long the body's loop is


def smooth(x, n):
    k = np.hanning(2 * n + 3)[1:-1]; k /= k.sum(); x = A(x, float); return np.stack([np.convolve(np.pad(c, n, mode='reflect', reflect_type='odd'), k, 'valid') for c in x.reshape(len(x), -1).T], 1).reshape(x.shape)


# `turns`: degrees a second to her right, the same on every slope: only so can the graph mix the clips. Her body turns about like this by itself


def ordered(track, high, slope='level'):
    """How the mod moves and turns her while the clip runs (DragonWay.Slides), out of where the calculation has her trunk: a table every tenth of a second (the height is the one over the ground under her; the last column is the speed to her right), and from it, just as the mod reads it, attitude and place for every picture."""
    n = len(track); t = np.arange(n) / FPS; T = np.arange(0, (n - 1) / FPS + .001, .1); way = lambda c: np.interp(np.arange(int(T[-1] * 240 + .5) + 1) / 240, T, c); k = np.minimum(np.round(t * 240).astype(int), int(T[-1] * 240 + .5)); o = kind(slope); NOSE, ROLL, DOWN, ALONG, BEFORE = (o[k] for k in ('nose', 'roll', 'down', 'along', 'before')); turn = np.interp(T, *zip(*o['turns'])); r = rad(way(turn)); h = np.r_[0, np.cumsum((r[1:] + r[:-1]) / 2)] / 240
    p = smooth(track[:, [0, 2]], 7); v = smooth(np.gradient(p, 1 / FPS, axis=0), 3); v = np.stack([np.interp(T, t, x) for x in v.T], 1); v *= (1 - sm((T - LENGTH + 1.2) / .8))[:, None]; g = np.interp(T, np.arange(len(h)) / 240, h); on, side = -v[:, 0] * np.sin(g) + v[:, 1] * np.cos(g), -v[:, 0] * np.cos(g) - v[:, 1] * np.sin(g); on[0], side[0] = ALONG, 0
    s, a = way(on), way(side); go = np.stack([-s * np.sin(h) - a * np.cos(h), s * np.cos(h) - a * np.sin(h)], 1); q = np.vstack([(0, 0), np.cumsum((go[1:] + go[:-1]) / 2, 0) / 240])
    nose, roll = NOSE * (1 - quint(T / FLAT)), ROLL * (1 - quint(T / FLAT)); hang = high - DOWN * BEFORE; lie = show.PIVOT[1] + OVER; y = np.where(t < BEFORE, high + (hang - high) * t / BEFORE, hang + (lie - hang) * quint((t - BEFORE) / (FLAT - BEFORE)))
    if o is KINDS['low']: y = high + (lie - high) * quint(t / FLAT)                          # flat and low her feet would come into the ground before her belly strikes, and that ends her flight: the mod holds them over it, and the clip brings her down
    R = np.stack([yaw(a) @ nose_up(b) @ lean_left(-c) for a, b, c in zip(h[k], np.interp(t, T, nose), np.interp(t, T, roll))])
    return np.c_[T, nose, roll, on, 0 * T, turn, 0 * T + 1, np.interp(T, t, y) - y[0], np.interp(T, np.arange(len(q)) / 240, q[:, 1]), -np.interp(T, np.arange(len(q)) / 240, q[:, 0]), side], R, np.c_[q[k, 0], y + ground(slope, q[k, 0], q[k, 1]), q[k, 1]]


SAYS = dict(level='', left='_left', right='_right', rises='_rise', drops='_sink')            # the ground under her: it falls away to her left, to her right, it rises ahead of her, it falls away ahead of her
SAYS.update({'low_' + k: '_low' + v for k, v in SAYS.items()})


def skinned():
    """The skin of her wings when nothing holds it: shape(turns, places, seconds, how much the wind lifts the edge, fill, press) -> the joints as matrices in the rig's units; skins(seconds, load, calm) -> fill and press."""
    from flight import Skin, wander; c = show.dragon(); r, Z = c.rig, c.size; H = A(r.head) * Z; own = list(r.names); at = r.i
    # the wind plays with the free edge of the skin; the bones of the last two rows give a little
    def wind(D, u, amount):
        for x, s in (('L', 1), ('R', -1)):
            for a in (2, 3, 4):
                for g in (3, 4): k = at(f'wing_finger{a}_{g}_{x}'); lift = amount * (.5 + .5 * wander(u, DEAD, 700 + 10 * a + g + (s < 0) * 50, (1, 2, 3))) * (.5 + .35 * (g - 3)) * (1.1 if x == 'L' else .7); T = np.stack([turn(un(np.cross(D[n_, k] @ r.dir(own[k]), (0, 1., 0))), v) for n_, v in enumerate(lift)]); yield k, T
    def shape(D, p, u, amount, fill, press):
        D, p = D.copy(), p.copy(); got = dict(wind(D, u, amount))
        for k in range(1, len(own)):
            q_ = r.parent[k]
            if k in got or q_ in got: G = got.get(q_, np.eye(3)) if k not in got else got[k] @ got.get(q_, np.eye(3)); got.setdefault(k, G); got[k] = G
        old = p.copy()
        for k in range(1, len(own)):
            if k in got: D[:, k] = got[k] @ D[:, k]; q_ = r.parent[k]; p[:, k] = p[:, q_] + np.einsum('tab,tb->ta', got[q_], old[:, k] - old[:, q_]) if q_ in got else p[:, k]
        M = np.zeros((len(D), len(own), 4, 4)); M[..., :3, :3] = D; M[..., :3, 3] = p / Z - np.einsum('tjab,jb->tja', D, A(r.head)); M[..., 3, 3] = 1; return Skin(c).follow(M, fill, press)
    def skins(u, load, calm):                                                              # filled by the air while they move, then slack folds with the wind under them
        f_, p_ = {}, {}
        for x, s in (('L', 1), ('R', -1)):
            f_[s] = {v: (.012 + A((.125, .125, .12, .08)) * np.tanh(load[s] * 1.1)) * (1 - calm)[:, None] + calm[:, None] * np.stack([(.010 + .030 * v * (.5 + .5 * wander(u, DEAD, 900 + 7 * k + int(40 * v) + (s < 0) * 60, (1, 2, 3, 5)))) for k in range(4)], 1) for v in (.28, .52, .75, .96)}; p_[s] = np.clip(.5 + load[s].mean(1), 0, 1.4) * (1 - calm) + .85 * calm
        return f_, p_
    return shape, skins


def clip(W, out, slope='level'):
    """The calculation as two clips, `crash` and the loop `dead`: root stands still, what the mod orders is taken off. The jaw, the lids, the skin of the wings and the last breath come on top."""
    import clips; from flight import keys
    from stances import blink
    o = kind(slope); NOSE, ROLL, DOWN, BEFORE = (o[k] for k in ('nose', 'roll', 'down', 'before')); z = np.load(f'{out}/raw-{slope}.npz'); b = limp.Body(); c = show.dragon(); r, Z = c.rig, c.size; H = A(r.head) * Z; D, p = whole(b, z['Q'], z['X'], z['D0']); N = int(round(LENGTH * FPS)); extra = int(clips.AFTER * FPS); K = N + 1 + extra
    # the last second runs down softly to a full stop
    t = np.arange(K) / FPS; a0, a1 = LENGTH - 1., LENGTH; tau = np.interp(t, np.linspace(0, t[-1], 4000), np.cumsum(np.r_[0, 1 - sm((np.linspace(0, t[-1], 4000)[1:] - a0) / (a1 - a0))]) * t[-1] / 3999); i = np.minimum(tau * FPS, len(D) - 1.001); j = i.astype(int); f = (i - j)[:, None]; own = [r.names[k] for k in range(len(r.names))]
    q = limp.mq(D); q[1:] *= np.cumprod(np.where((q[1:] * q[:-1]).sum(-1, keepdims=True) < 0, -1., 1.), axis=0); q = qn(q[j] * (1 - f[..., None]) + q[j + 1] * f[..., None]); D, p = qR(q), p[j] * (1 - f[..., None]) + p[j + 1] * f[..., None]
    m = p[:, 1] + np.einsum('tab,b->ta', D[:, 1], show.PIVOT - H[1]); way, R, P = ordered(m, float(z['piv'][1]), slope); off = np.linalg.norm((m - P)[:, [0, 2]], axis=1); print('the mod leaves the trunk behind by', off.max().round(2), 'm at most,', off[N].round(2), 'm at the end; slides', way[-1, 8].round(1), 'm')
    # what the bones don't tell
    jaw = keys(t, [(0, 17), (.13, 17), (.19, 4), (.34, 34), (.62, 15), (.95, 24), (1.5, 15), (2.5, 13)]); lids = keys(t, [(0, .75), (.12, .75), (.18, 1), (1.4, .9), (2.6, .62)]); breath = keys(t, [(.2, 0), (.5, -1.6), (1.4, .9), (2.0, .9), (3.1, -1.5)]); at = lambda x: r.i(x); w0 = sm(t / .12)[:, None, None]
    def hung(k, T):                                                                        # joint k turned by T towards the one it hangs on
        u = r.parent[k]; new = D[:, u] @ T; D[:, k] = qR(qn(limp_mix(mq(D[:, k]), mq(new), w0[:, :, 0])))
    hung(at('jaw'), np.stack([nose_up(c.q['jaw'] - v) for v in jaw])); L = [blink(r, v) for v in lids]
    for k in L[0]: hung(at(k), np.stack([x[k] for x in L]))
    for k, v in (('ribs_L', (.045, 0, 0)), ('ribs_R', (-.045, 0, 0)), ('belly', (0, -.03, 0))): p[:, at(k)] += np.einsum('tab,b->ta', D[:, r.parent[at(k)]], A(v) * Z) * breath[:, None]
    for i in range(2, len(own)):                                                           # what hangs on a joint that turned goes with it
        if own[i].startswith(('tongue', 'throat_1', 'lip')) : k = r.parent[i]; D[:, i] = D[:, k] @ (z['D0'][k].T @ z['D0'][i]); p[:, i] = p[:, k] + np.einsum('tab,b->ta', D[:, k], H[i] - H[k])
    shape, skins = skinned()
    skin = [i for i, x in enumerate(own) if x.startswith('wing_skin')]; tip = p + np.einsum('tjab,jb->tja', D, A(r.tip) * Z - H); vn = np.gradient(tip, 1 / FPS, axis=0); fill, press = {}, {}
    load = {s: smooth(np.stack([-(vn[:, at(f'wing_finger{k}_3_{x}')] * (D[:, at(f'wing_finger{k}_3_{x}')] @ A((0, 1., 0)))).sum(1) / 14. for k in (1, 2, 3, 4)], 1), 4) for x, s in (('L', 1), ('R', -1))}; calm = sm((t - 1.2) / 1.2); u = t - LENGTH; amount = 5.5 * sm((t - 1.6) / 1.6)
    M = shape(D, p, u, amount, *skins(u, load, calm)); rigid = np.zeros_like(M); rigid[..., :3, :3] = D; rigid[..., :3, 3] = p / Z - np.einsum('tjab,jb->tja', D, A(r.head)); rigid[..., 3, 3] = 1; e = sm(t / .30)[:, None, None, None]; M[:, skin] = rigid[:, skin] * (1 - e) + M[:, skin] * e
    def put(M, R, P):                                                                      # out of the world, onto the body that the mod carries
        V = M.copy(); V[..., :3, 3] = V[..., :3, 3] * Z - P[:, None]; V[..., :3, :] = np.einsum('tba,tjbc->tjac', R, V[..., :3, :]); V[..., :3, 3] = (V[..., :3, 3] + show.PIVOT) / Z; V[:, 0] = np.eye(4); return clips.local(V)
    # when what of her strikes, for sound, dust and shaking: out of how hard the ground pushes on every bone
    push = z['push']; hard = lambda *names: push[:, [i for i, x in enumerate(b.n) if x.startswith(names)]].sum(1); sec = lambda i: round(float(i) / FPS, 2); tips = [i for i, x in enumerate(b.n) if x.startswith('wing_finger') and x[-3] in '34']; over = ((z['X'] + np.einsum('tjab,jb->tja', qR(z['Q']), b.tip - b.c))[:, tips] @ z['up']).max(1)
    says = dict(head=sec((hard('head', 'neck') > 60).argmax()), breast=sec(hard('spine_003', 'spine_004', 'spine_005').argmax()), hips=sec(hard('pelvis', 'thigh').argmax()), tail=sec(hard('tail').argmax()), wings=sec(np.where(over > 1.)[0].max()), still=sec(np.where(np.linalg.norm(np.gradient(p[:, 5], 1 / FPS, axis=0), axis=1) > .3)[0].max())); print('strikes', says)
    Q, X = put(M, R, P); np.savez(f'{W}/crash{SAYS[slope]}.npz', says=A([(k, str(v)) for k, v in says.items()]), begins=A((float(z['piv'][1]) - DOWN * BEFORE - (nose_up(NOSE) @ lean_left(-ROLL) @ show.PIVOT)[1], BEFORE)), Q=Q.astype('f4'), X=X.astype('f4'), next=np.array(LENGTH), loop=np.array(0), way=way)
    n = int(round(DEAD * FPS)) + 1; ud = np.arange(n) / FPS; hold = lambda x: np.repeat(x[N:N + 1], n, 0); D, p = hold(D), hold(p); M = shape(D, p, ud, np.full(n, 5.5), *skins(ud, {s: np.zeros((n, 4)) for s in (1, -1)}, np.ones(n))); Pd = hold(P); Pd[:, 1] = show.PIVOT[1] + ground(slope, P[N, 0], P[N, 2]); Qd, Xd = put(M, hold(R), Pd); Qd[-1], Xd[-1] = Qd[0] * np.sign((Qd[0] * Qd[-1]).sum(1, keepdims=True)), Xd[0]
    np.savez(f'{W}/dead{SAYS[slope]}.npz', Q=Qd.astype('f4'), X=Xd.astype('f4'), next=np.array(DEAD), loop=np.array(1)); d = np.degrees(2 * np.arccos(np.clip(np.abs((Q[N] * Qd[0]).sum(1)), 0, 1))); print('crash ends', d.max().round(3), 'degrees off dead at', own[int(d.argmax())]); q0 = np.load(f'{W}/{o["of"][0]}.npz')['Q'][int(round(o['of'][1] * FPS))]; d = np.degrees(2 * np.arccos(np.clip(np.abs((Q[0] * q0).sum(1)), 0, 1))); print('crash begins', d.max().round(2), 'degrees off the fall at', own[int(d.argmax())]); np.savez(f'{out}/placed-{slope}.npz', R=R, P=P)


def limp_mix(a, b, w): b = np.where((a * b).sum(-1, keepdims=True) < 0, -b, b); return a * (1 - w) + b * w


def see(out, slope='level', view='side'):
    """The calculation as a scene, from the side, from a player's eyes, or from above."""
    z = np.load(f'{out}/raw-{slope}.npz'); b = limp.Body(); D, p = whole(b, z['Q'], z['X'], z['D0']); m = p[:, [1, 5]].mean(1); k = np.hanning(43)[1:-1]; k /= k.sum(); m = np.stack([np.convolve(np.pad(c, 20, 'edge'), k, 'valid') for c in m.T], 1); e = m[-1]
    m[:, 1] = 2.; eye, lens = {'side': (m + A((26, 5., 12)), 52.), 'eyes': (np.tile(A((e[0] - 16, 1.8, e[2] + 25)), (len(m), 1)), 58.), 'top': (m + A((.1, 44., -.1)), 52.)}[view]; look(D, p, f'{out}/see-{slope}-{view}.npz', np.c_[eye, m, np.full(len(m), lens)])


def placed(W, out, slope='level', view='side'):
    """`crash` and then `dead` out of the finished clips, moved and turned as the mod does it: a scene with the skin of the wings in it. view: side, eyes (a player's), top."""
    c = show.dragon(); L = np.load(f'{out}/placed-{slope}.npz'); a, d = np.load(f'{W}/crash{SAYS[slope]}.npz'), np.load(f'{W}/dead{SAYS[slope]}.npz'); N = int(round(LENGTH * FPS)); K = [('a', a, i) for i in range(N)] + [('d', d, i) for i in range(0, len(d['Q']) - 1)]; Ds, ps = [], []
    for w, z, i in K:
        T, p = rests(z, i); k = min(i, N) if w == 'a' else N; R, P = L['R'][k], L['P'][k].copy(); P[1] = P[1] if w == 'a' else show.PIVOT[1] + ground(slope, P[0], P[2]); Ds.append(R @ T); ps.append((p - show.PIVOT) @ R.T + P)
    D, p = A(Ds), A(ps); m = smooth(p[:, [1, 5]].mean(1), 20); e = m[-1]; h = lambda x, z: ground(slope, x, z); m[:, 1] = 2. + h(m[:, 0], m[:, 2]); see = {'side': ((26, 5., 12), 52.), 'other': ((-15, 4., 17), 56.), 'top': ((.1, 44., -.1), 52.)}
    if view == 'eyes': eye, lens = np.tile(A((e[0] - 16, 1.8 + h(e[0] - 16, e[2] + 25), e[2] + 25)), (len(m), 1)), 58.
    else: eye, lens = m + A(see[view][0]), see[view][1]; eye[:, 1] = np.maximum(eye[:, 1], h(eye[:, 0], eye[:, 2]) + 2.)
    look(D, p, f'{out}/placed-{slope}-{view}.npz', np.c_[eye, m, np.full(len(m), lens)], slope)


if __name__ == '__main__': placed(*sys.argv[2:]) if sys.argv[1] == 'placed' else see(*sys.argv[2:]) if sys.argv[1] == 'see' else clip(*sys.argv[2:]) if sys.argv[1] == 'clip' else main(*sys.argv[1:])
