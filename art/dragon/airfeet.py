# SPDX-License-Identifier: MIT
"""The hind legs in the air, clip by clip; the same means as ragefeet.py, for clips that are in the files already.
airfeet.py <models> <folder> <group ...>   reads the clips of a group (hover, storm, strike, starts, flight) out of models/dragon*-clips.glb, writes them with new legs to <folder>/<clip>.npz and prints the joins; 
airfeet.py put <models> <folder> <group ...>   puts them back into those files; then art/dragon/size.py for the game's size. The groups can go in one by one
Only thigh, shin, foot and toes are laid over the accepted clip. What her muscles want is what the accepted legs did, but the two sides not at the same moment, not equally far and not from the same pose (SIDES); each leg is three heavy pieces and loose toes that follow late, and her body's pushes throw them about.
A loop runs until it is the same every time round. A clip that leads into a loop ends in the loop's own legs, one that leads out of it begins with the middle of those it can be left with; where a neighbour is no clip of these groups, the legs there are the accepted ones.
Where she jumps, the feet stand where they stood in the world (standing.py, `carried`) until the ankles have snapped through, one a little before the other."""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pchip, chargefilm as F, standing as S, oneclip, ragefeet as R                          # noqa: F401
from flight import HZ, FPS, sm
from ground import path, blend
from rig import A, nose_up, to_left, unit, between
from storm import G_
from ragefeet import LEG, ALONG, ALONG_TOE, OUT, LATE, OWN_WAY, OWN, DAMP, turns_of, quat, soften, REST

r = S.r; deg, rad = np.degrees, np.radians; P_ = r.i('pelvis')
V = lambda n, *s: [n + x for x in ('', *s)]
TURNS = '_left', '_right'; CLIMBS = '', '_rise', '_sink'
# sides: what one leg wants apart from the other: seconds late, how much of the accepted swing, thigh, shin, foot (degrees forward), outwards, toes curled in, toes apart; wander: (rounds in the loop, how much, where it begins)
SIDES = dict(
    hover=dict(L=(.04, .95, (8, 13, 8), 3., 7., 6.), R=(.32, .80, (-8, -11, -13), -1., 19., 0.), firm=.80, heave=4.5,
               wander=dict(L=[(1, 6.5, .6), (2, 3.5, 2.6), (3, 2.2, 4.4)], R=[(1, 6., 3.3), (2, 4., .4), (5, 1.8, 1.9)])),
    ride_hover=dict(L=(.32, .80, (-8, -11, -13), -1., 19., 0.), R=(.05, .95, (7, 12, 8), 3., 7., 6.), firm=.80, heave=4.5,
               wander=dict(L=[(1, 6., 1.1), (3, 2.6, 2.6)], R=[(1, 5.5, 4.0), (3, 2.2, .2)])),
    storm=dict(L=(.02, .92, (5, 6, 5), 3., 4., 6.), R=(.20, .74, (-6, -10, -10), -1., 13., 3.), firm=1.0, heave=2.2,
               wander=dict(L=[(1, 5., .9), (2, 3.5, 3.7)], R=[(1, 5., 3.6), (2, 4., 1.2)])),
    strike=dict(L=(0., 1., (22, 27, 14), 2., 5., 17.), R=(.1, 1., (9, 12, 6), 1., 5., 5.), firm=1.6, heave=1., tremble=dict(L=1.7, R=1.1),
               wander=dict(L=[(1, 2.2, .5), (3, 1.2, 2.)], R=[(1, 2., 2.9), (2, 1.6, .9)])),
    leap_air=dict(L=(0., 1., (6, 8, 4), 2., 14., 2.), R=(0., 1., (-8, -9, -12), -1., 24., -1.), firm=1., heave=1.,
               wander=dict(L=[(1, 2.6, .4)], R=[(1, 2.8, 2.6)])))
# on her way: the legs trail; the harder she flies the closer she holds them, and in a dive the feet are fists
_BEAT = lambda o=0.: ((.05, .95, (6, 9, 6), 2. + o, 8., 3.), (.28, .78, (-4, -7, -9), 0. + o, 18., 0.)); _GLIDE = lambda o=0.: ((.05, 1., (5, 8, 5), 2. + o, 10., 2.), (.30, .9, (-4, -6, -8), 0. + o, 18., 0.)); _DIVE = lambda o=0.: ((0., .9, (4, 6, 4), 1. + o, 22., -1.), (.10, .9, (-2, -4, -5), 0. + o, 28., -2.))
_RACE = lambda o=0.: ((.04, .95, (3, 5, 3), 1. + o, 15., 1.), (.20, .82, (-3, -4, -6), 0. + o, 22., -1.))
_WB = ([(1, 4., .8), (2, 2.5, 2.9), (5, 1.1, 1.)], [(1, 4., 3.6), (3, 2.2, .3), (5, 1.1, 2.2)]); _WG = ([(1, 3.5, .8), (2, 2.4, 2.9), (3, 1.5, 1.)], [(1, 3.4, 3.7), (2, 2.4, .5), (4, 1.3, 2.)]); _WD = ([(1, 2., .8), (3, 1.3, 2.)], [(1, 2., 3.4), (2, 1.4, .6)])
for _n, _s, _w, _f, _h in (('beat', _BEAT(), _WB, .9, 3.5), ('launch', _BEAT(), _WB, .9, 4.), ('glide', _GLIDE(), _WG, .85, 2.), ('fire', _GLIDE(), _WD, .9, 2.), ('dive', _DIVE(), _WD, 1.4, 1.), ('plunge', _DIVE(), _WD, 1.4, 1.), ('dive_fire', _DIVE(), _WD, 1.4, 1.), ('plunge_fire', _DIVE(), _WD, 1.4, 1.)): SIDES[_n] = dict(L=_s[0], R=_s[1], wander=dict(L=_w[0], R=_w[1]), firm=_f, heave=_h)
for _n, _s, _w, _f, _h in (('ride_beat', _BEAT(), _WB, 1., 3.5), ('ride_drive', _RACE(), _WB, 1.1, 3.), ('ride_race', _RACE(), _WD, 1.3, 2.5), ('ride_glide', _GLIDE(), _WG, .9, 2.), ('ride_soar_left', _GLIDE(), _WG, .9, 2.), ('ride_soar_right', _GLIDE(), _WG, .9, 2.), ('ride_dive', _DIVE(), _WD, 1.4, 1.), ('ride_plunge', _DIVE(), _WD, 1.4, 1.)): SIDES[_n] = dict(L=_s[1], R=_s[0], wander=dict(L=_w[1], R=_w[0]), firm=_f, heave=_h)
for _n in ('beat', 'drive', 'glide', 'dive', 'hover'): SIDES['burn_' + _n] = SIDES['ride_' + _n]
QUIET, ASIDE = ('glide', 'fire', 'dive', 'plunge', 'dive_fire', 'plunge_fire', 'ride_glide', 'ride_dive', 'ride_plunge', 'burn_glide', 'burn_dive'), 7.   # as she turns with quiet wings the tail swings to one side: the foot there makes room, degrees
FLYING = [n for n in SIDES if n not in ('strike', 'leap_air', 'storm')]
HIND = dict(strike=dict(L=34., R=18.)); HIND['strike_land'] = HIND['strike']               # reaching for prey the hind toe is open to the back: degrees on top of the others' curl
SHARE = (.5, .9, 1.3, .15, 1.5, .4)                                                         # how much of the wandering thigh, shin, foot, outwards, curl and spread take
LATER = (0., .10, .22, 0., .38, .3)                                                           # and how much later than the thigh, seconds
# out of the ground: seconds after a foot has left; what the accepted legs get on top: thigh, shin, foot, outwards, curl, spread
KICK = [(0, 0, 0, 0, 0, -4, 8), (.10, -8, -10, -14, 2, 6, 4), (.25, -10, -26, -24, 5, 18, -1), (.45, 2, -14, -14, 5, 22, -2), (.80, 14, 16, 8, 4, 8, 5), (1.25, -5, -6, -8, 1, 15, 2), (1.8, 0, 0, 0, 0, 12, 2), (9, 0, 0, 0, 0, 12, 2)]
STARTS = {   # name: the clips on one clock, how strong the kick is, which foot goes first, from when to when the legs go back to the accepted ones (None: they end in leap_air)
    'up': dict(clips=[('take_off', 0.), ('rise_up', .9)], strong=.50, first='R', back=(2.6, 3.9)), 'ride_up': dict(clips=[('ride_take_off', 0.), ('ride_rise_up', .45)], strong=.42, first='R', back=(1.9, 2.9), leaves=(.84, .955)),
    'leap': dict(clips=[('leap_off', 0.)], strong=.45, first='R', back=None, over=1.75, off=1.0, wide=dict(L=4., R=15.)), 'pounce': dict(clips=[('pounce_off', 0.)], strong=.45, first='R', back=None, over=1.55, off=.8, wide=dict(L=4., R=15.))}
CLEAR = .14                                                                                   # metres of the model the claws' last joints stay over the ground once they have left
FIRST, SECOND = .90, .955                                                                      # a foot leaves when hip to ball is this much of the whole leg: the accepted ones left at half of it, with bent knees

GROUPS = dict(
    hover=[('loop', 'hover', V('hover', *TURNS) + V('hover_fire', *TURNS)), ('loop', 'ride_hover', [b + s for c in CLIMBS for b in ('ride_hover' + c,) for s in ('', *TURNS)]),
           ('link', 'hover_in', None, 'hover'), ('link', 'hover_out', 'hover', None), ('link', 'hover_fire_in', 'hover', 'hover'), ('link', 'hover_fire_out', 'hover', 'hover'),
           ('end', 'ride_brake', 'ride_hover'), ('end', 'ride_brake_low', 'ride_hover'), ('begin', 'ride_tip', 'ride_hover'), ('begin', 'ride_tip_low', 'ride_hover'), ('begin', 'land', 'hover'), ('begin', 'bomb_tips', 'hover'), ('begin', 'chained_down_left', 'hover'), ('begin', 'chained_down_right', 'hover')],
    storm=[('loop', 'storm', ['storm']), ('link', 'storm_in', 'hover', 'storm'), ('link', 'storm_out', 'storm', 'hover'), ('link', 'spit_air', 'hover', 'hover')],
    strike=[('loop', 'strike', ['strike']), ('begin', 'strike_land', 'strike')],
    starts=[('loop', 'leap_air', ['leap_air']), ('start', 'up'), ('start', 'ride_up'), ('start', 'leap'), ('start', 'pounce'), ('begin', 'leap_land', 'leap_air')])
BEGINS = dict(strike_land=(.55, 1.38), leap_land=(.12, .62), land=(.2, 1.1))                   # from when to when a clip that begins in one of my loops goes back to its own legs; else (0, .7)
LINKED = dict(storm_in='storm', storm_out='storm', spit_air='storm')                          # whose way a link moves in, if not the hover's


def on_her_way(fl):
    """The group `flight`: every loop she flies in, and every clip between them, out of the table: the legs of all of them go over into each other, so they can only go in together."""
    jobs = [('loop', n, list(fl.row[n]['clips'])) for n in FLYING if n not in ('hover', 'ride_hover')]; done = {j[1] for g in GROUPS.values() for j in g if j[0] == 'link'}
    for n, e in fl.T['links'].items():
        a, b = e.get('from'), e.get('to'); a_, b_ = a in FLYING, b in FLYING
        if not (a_ or b_) or n in done and {a, b} <= {'hover', 'ride_hover', 'storm', 'strike'}: continue
        if n in ('rise_up', 'ride_rise_up'): k = STARTS[{'rise_up': 'up', 'ride_rise_up': 'ride_up'}[n]]; k.update(back=None, to=b, over=k['clips'][1][1] + e['goOverAt'], soft=1.1); jobs.append(('start', {'rise_up': 'up', 'ride_rise_up': 'ride_up'}[n])); continue
        if a_ and b_: LINKED[n] = b if a in ('hover', 'ride_hover') else a if b in ('hover', 'ride_hover') else b; jobs.append(('link', n, a, b))
        elif a_ and a not in ('hover', 'ride_hover'): jobs.append(('begin', n, a))
        elif b_ and b not in ('hover', 'ride_hover'): print('  not mine at its beginning:', n, a, b); jobs.append(('end', n, b))
    GROUPS['flight'] = jobs


class Files:
    def __init__(s, models): s.m = models; s.T = json.load(open(f'{models}/dragon-flight.json')); s.of = {n: f for f, L in s.T['files'].items() for n in L}; s.open = {}; s.had = {}; s.row = {**s.T['states'], **s.T['links']}
    def clip(s, n):
        if n not in s.had:
            f = s.of[n]; g, d = s.open.setdefault(f, None) or s.open.update({f: oneclip.load(f'{s.m}/{os.path.basename(f)}')}) or s.open[f]; an = next(a for a in g['animations'] if a['name'] == n); s.had[n] = oneclip.played(g, d, n, round(max(g['accessors'][q['input']]['max'][0] for q in an['samplers']) * FPS) + 1)
        return s.had[n]


def angles(Q):
    """-> {side: (pictures, 4)}: thigh, shin, foot forward from straight down out of her belly, thigh outwards."""
    out = {x: [] for x in 'LR'}
    for q in Q:
        D = turns_of(q); B = D[P_]
        for s, x in ((1, 'L'), (-1, 'R')): u = [B.T @ D[i] @ ALONG[i] for i in LEG[x][:3]]; out[x].append([deg(np.arctan2(v[2], -v[1])) for v in u] + [deg(np.arcsin(np.clip(s * u[0][0], -1, 1)))])
    return {x: np.unwrap(A(v), axis=0, period=360) for x, v in out.items()}


SKIN = {r.i(n): np.array(v) for n, v in json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'footskin.json')))['points'].items()}


def lowest(d, w, x):
    """How high the lowest skin of one hind foot lies, in the space d and w are in."""
    return min(float((SKIN[j] @ d[j].T)[:, 1].min() + w[j][1]) for j in LEG[x][2:] if j in SKIN)


def places(Q, X):
    L = F.qR(Q.astype(float)); K = np.zeros_like(L); W = np.zeros((len(X), 3))
    for i, p in enumerate(r.parent): K[i] = L[i] if p < 0 else K[p] @ L[i]; W[i] = X[i] if p < 0 else W[p] + K[p] @ X[i]
    return K @ REST.transpose(0, 2, 1), W


def pushes(Q, X, lift, loop):
    """What her hips feel, in her own frame, metres of the game a second squared: up, ahead; without the weight itself. For each picture."""
    a, b = r.i('thigh_L'), r.i('thigh_R'); D, H = [], []
    for q, x in zip(Q, X): d, w = places(q, x); D.append(d[P_]); H.append((w[a] + w[b]) / 2 * G_)
    H = A(H) + np.c_[np.zeros(len(H)), lift]; n = len(H)
    if loop: H = np.concatenate([H[:-1], H[:-1], H]); v = soften(np.gradient(H, 1 / FPS, axis=0), .05, FPS); acc = np.gradient(v, 1 / FPS, axis=0)[n - 1:2 * n - 1]
    else: v = soften(np.gradient(H, 1 / FPS, axis=0), .05, FPS); acc = np.gradient(v, 1 / FPS, axis=0)
    f = np.einsum('tba,tb->ta', A(D), -acc)[:, 1:]; return f / (1 + (np.linalg.norm(f, axis=1, keepdims=True) / 30.) ** 2) ** .5


def follow(T, want, feels, y, w, firm, heave, share, own):
    """Three heavy pieces and loose toes behind what the muscles want; T at HZ."""
    go = np.gradient(want, 1 / HZ, axis=0); Y = np.empty_like(want); o = A(OWN) * own; firm = np.broadcast_to(firm, len(T)); y, w = A(y, float).copy(), A(w, float).copy()
    for i in range(len(T)):
        k = o * firm[i]; f = k * k * (want[i] - y) + 2 * A(DAMP) * k * (go[i] * .6 - w); s, c = np.sin(rad(y[:3])), np.cos(rad(y[:3])); f[:3] += A((9., 14., 14.)) * share * heave * (feels[i, 0] * s + feels[i, 1] * c); f[1] += 5. * (w[0] - w[1]); f[2] += 6. * (w[1] - w[2]); f[4] += 4.5 * np.clip(w[2], -160, 160)
        knee = y[1] - (y[0] - 6.); f[1] -= 160. * max(knee, 0) + 9 * w[1] * (knee > 0); f[0] += 60. * max(knee, 0); high = y[2] - (y[1] + 62.); f[2] -= 160. * max(high, 0); deep = (y[1] - 26.) - y[2]; f[2] += 160. * max(deep, 0)
        w = w + f / HZ; y = y + w / HZ; Y[i] = y
    return Y, w


GRIP = .55                                                                                    # as a leg stretches its toes open, as it is drawn up they close: degrees for each degree of the shin, a third of a second later
def wanders(t, P, rounds): return np.stack([k * sum(a * np.sin(2 * np.pi * h * (t - l) / P + p) for h, a, p in rounds) for k, l in zip(SHARE, LATER)], 1)


def loop(name, fl):
    """-> (length, {side: numbers at HZ over one round}) of a loop of mine; numbers: thigh, shin, foot, outwards on top of the accepted, curl, spread."""
    if name in LOOPS: return LOOPS[name]
    k = SIDES[name]; Q, X = fl.clip(name); P = (len(Q) - 1) / FPS; a = angles(Q); f = pushes(Q, X, np.zeros((len(Q), 2)), True); T = np.arange(round(P * HZ)) / HZ; t = np.arange(len(Q)) / FPS; per = lambda u, v: np.stack([np.interp(u % P, t, c) for c in v.T], 1); out = {}
    for j, x in enumerate('LR'):
        late, much, pose, o, curl, apart = k[x]; m = a[x][:-1, :3].mean(0); want = np.c_[m + much * (per(T - late, a[x][:, :3]) - m) + A(pose), np.full(len(T), o), curl - GRIP * much * (per(T - late - .33, a[x][:, 1:2])[:, 0] - m[1]), np.full(len(T), apart)] + wanders(T, P, k['wander'][x]); y, w = want[0], np.zeros(6)
        for _ in range(4 if P > 3 else 9): Y, w = follow(T, want, per(T, f), y, w, k['firm'], k['heave'], (1., .9)[j], (1., .94)[j]); off = np.abs(Y[-1] - y).max(); y = Y[-1]
        if 'tremble' in k: q = 2 * np.pi * T / P; h = k['tremble'][x] * (.62 + .38 * np.sin(2 * q + 2. * j)); Y = Y + np.stack([0 * T, 0 * T, .35 * h * np.sin(19 * q + j), 0 * T, h * (np.sin(19 * q + .6 + j) + .6 * np.sin(26 * q + 2. * j)), .5 * h * np.sin(23 * q + j)], 1)
        out[x] = Y; print(f'  {name} {x}: closes to {off:.3f} degrees') if off > .05 else None
    LOOPS[name] = P, out; return LOOPS[name]


LOOPS = {}
def at(name, fl, t): P, Y = loop(name, fl); T = np.arange(round(P * HZ) + 1) / HZ; return {x: np.stack([np.interp(np.asarray(t) % P, T, np.r_[c, c[:1]]) for c in Y[x].T], 1) for x in 'LR'}


def left(name, fl):
    """The middle of the legs a loop can be left with."""
    P, Y = loop(name, fl); e = fl.row[name].get('leaveEvery'); t = np.arange(0, P - .01, e) if e else np.arange(0, P, P / 24); v = at(name, fl, t); d = at(name, fl, t + .02); return {x: (v[x].mean(0), (d[x] - v[x]).mean(0) / .02, np.abs(v[x] - v[x].mean(0)).max(0)) for x in 'LR'}


def link(name, a, b, fl, over):
    """A clip between two loops: {side: numbers at HZ}, and how much of them counts in each picture. a, b: loops of mine, or None."""
    Q, X = fl.clip(name); n = len(Q); t = np.arange(n) / FPS; T = np.arange(round((n - 1) / FPS * HZ) + 1) / HZ; k = SIDES[LINKED.get(name, 'hover')]; ac = angles(Q); f = pushes(Q, X, np.zeros((n, 2)), False); on = lambda u, v: np.stack([np.interp(u, t, c) for c in v.T], 1); out = {}; begin = left(a, fl) if a else None; to = at(b, fl, T - over) if b else None
    for j, x in enumerate('LR'):
        late, much, pose, o, curl, apart = k[x]; q = on(T - late, ac[x][:, :3]); slow = soften(q, .30, HZ); pa = A(SIDES[a][x][2]) if a else A(pose); pb = A(SIDES[b][x][2]) if b else A(pose) * 0; ca = A(SIDES[a][x][3:]) if a else A((o, curl, apart)); cb = A(SIDES[b][x][3:]) if b else A((0., 12., 2.)); g = sm(T / over)[:, None]; want = np.c_[slow + much * 1.05 * (q - slow) + pa * (1 - g) + pb * g, ca * (1 - g) + cb * g]; y, w = (begin[x][0], begin[x][1]) if a else (want[0], np.zeros(6))
        Y, _ = follow(T, want, on(T, f), y, w, k['firm'] * 1.15, k['heave'] * .7, (1., .9)[j], (1., .94)[j])
        if b: g = sm((T - over + .85) / .85)[:, None]; Y = Y * (1 - g) + to[x] * g
        out[x] = Y
    return T, out, np.clip(np.minimum(sm(t / .6) if not a else 1., 1 - sm((t - over + .9) / .9) if not b else 1.), 0, 1) * np.ones(n)


def edge(name, a, fl, over, end):
    """A clip of others that begins (or ends) in a loop of mine: near that its legs are the loop's, moved on by what its own do; the rest of it stays."""
    Q, X = fl.clip(name); n = len(Q); t = np.arange(n) / FPS; ac = angles(Q); out = {}
    if end: v = at(a, fl, t - over); return t, {x: v[x] for x in 'LR'}, sm((t - over + .85) / .85)
    b0, b1 = BEGINS.get(name, (0., .7)); m = left(a, fl)
    for x in 'LR': late = {'L': .0, 'R': .07}[x]; q = np.stack([np.interp(t - late, t, c) for c in ac[x][:, :3].T], 1); out[x] = np.c_[q + (m[x][0][:3] - q[0]) * (1 - sm((t - .5 * b0) / (.75 * (b1 - .5 * b0))))[:, None], np.tile(m[x][0][3:], (n, 1))]
    return t, out, 1 - sm((t - b0) / (b1 - b0))


def moved(name, t):
    """How the mod moves her: metres of her model up and ahead, the nose. standing.py's `rises` counts in metres of the game, everything else in hers; modlift.py reads the mod's own numbers."""
    if name == 'pounce_off': s_, h = S.leapt((t - .8) / S.FLIES); return np.stack([h, S.LEAP * s_], 1), 0 * t
    P, N = S.carried(name, t); return P / (G_ if name in ('take_off', 'rise_up') else 1.), N


def start(name, fl):
    """Out of the ground. -> for each clip: (T on its clock, numbers, share of them, {(side, picture): the turns of a leg that stands})"""
    k = STARTS[name]; clips = k['clips']; n0 = clips[0][0]; end = max(o + (len(fl.clip(c)[0]) - 1) / FPS for c, o in clips); N = round(end * FPS) + 1; Q, X = [], []; up = np.zeros((N, 2)); nose = np.zeros(N)
    for c, o in clips: q, x = fl.clip(c); i = round(o * FPS); m, z = moved(c, np.arange(len(q)) / FPS); Q[i:], X[i:] = list(q), list(x); up[i:i + len(q)], nose[i:i + len(q)] = m, z
    Q, X = A(Q), A(X); t = np.arange(N) / FPS; T = np.arange(round(end * HZ) + 1) / HZ; ac = angles(Q); f = pushes(Q, X, up * G_, False); on = lambda u, v: np.stack([np.interp(u, t, c) for c in v.T], 1)
    W, D = [], []
    for i in range(N): d, w = places(Q[i], X[i]); E = nose_up(float(nose[i])); D.append(E @ d); W.append((w - F.PIVOT) @ E.T + F.PIVOT + (0, up[i, 0], up[i, 1]))
    stand = {}; stood = {}; ground = {}; begins = {}; floor = {}; last = 0
    for x in 'LR': b = [r.i(f'toe2_1_{x}'), r.i(f'toe2_3_{x}')]; far = np.array([np.linalg.norm(w[b] - W[6][b], axis=1).max() for w in W]); stood[x] = int(np.argmax(far > .035)) - 1
    both = min(stood.values()); print(f'  {name}: the accepted feet stand to picture {stood} ({both / FPS:.2f} s)')
    for x in 'LR': th, sh, ft = LEG[x][:3]; b = r.i(f'toe2_1_{x}'); w = W[both]; whole = sum(np.linalg.norm(w[p] - w[q]) for p, q in ((th, sh), (sh, ft), (ft, b))); stand[x] = next(i for i in range(both, N) if np.linalg.norm(W[i][th] - W[both - 2][b]) > k.get('leaves', (FIRST, SECOND))[x != k['first']] * whole) - 1
    print('    now they stand to', {x: f'{v / FPS:.2f} s' for x, v in stand.items()})
    for s, x in ((1, 'L'), (-1, 'R')):
        th, sh, ft = LEG[x][:3]; ball, tip = r.i(f'toe2_1_{x}'), r.i(f'toe2_3_{x}'); D0, W0 = D[both - 2], W[both - 2]; tl = stand[x] / FPS; rows = []; floor[x] = lowest(D0, W0, x)
        for i in range(stand[x] + 1):
            d, w = D[i], W[i]; g = float(sm((t[i] - tl + .36) / .14)); u = w[ball] - w[ft]; was = deg(np.arctan2(u[2], -u[1])); goal = np.interp(t[i] - tl, (-.42, -.20, -.12, -.06, -.03, 0), (was, was - 1, was - 6, 17, 4, -11)); E = nose_up(g * (goal - was)); roll = nose_up(-13. * float(sm((t[i] - tl + .045) / .045))); ahead = W0[tip] - W0[ball]; to = W0[ball] + ahead - roll @ ahead; ankle = to - E @ u if i > both - 26 else w[ft]
            a, c = np.linalg.norm(w[sh] - w[th]), np.linalg.norm(w[ft] - w[sh]); on_it = ankle; raised = 0.; more = 8. * float(sm((t[i] - tl + .35) / .2))
            for again in range(5):   # no claw goes deeper than it does while she stands: the ankle comes up by as much
                ankle = on_it + (0, raised, 0); q = ankle - w[th]; l = np.linalg.norm(q); e = q / l; most = .995 * (a + c); short = l - most; l = min(l, most); kn = w[sh] - w[th]; pole = unit(kn - e * (kn @ e)); v = (a * a + l * l - c * c) / (2 * a * l); ankle = w[th] + e * l; kn = w[th] + a * (e * v + pole * np.sqrt(max(1 - v * v, 0))); new = {}
                new[th] = between(unit(w[sh] - w[th]), unit(kn - w[th])) @ d[th]; new[sh] = between(unit(w[ft] - w[sh]), unit(ankle - kn)) @ d[sh]; new[ft] = E @ d[ft]
                for j in LEG[x][3:]: new[j] = roll @ to_left(OUT[int(r.names[j][3])] * s * more) @ D0[j]
                at_ = {ft: ankle}
                for j in LEG[x][3:]: p = r.parent[j]; at_[j] = at_[p] + new[p] @ REST[p] @ X[i][j]
                sunk = floor[x] - lowest(new, at_, x)
                if i <= both - 26 or sunk < .004: break
                raised += sunk
            if short > .02: print(f'    {x} picture {i}: the leg is {short:.2f} m too short')
            back = nose_up(float(nose[i])); new = {j: back.T @ v for j, v in new.items()}; ground[x, i] = new; B = back.T @ d[P_]; u = [B.T @ new[j] @ ALONG[j] for j in LEG[x][:3]]; rows.append([deg(np.arctan2(v[2], -v[1])) for v in u] + [deg(np.arcsin(np.clip(s * v[0], -1, 1))) for v in u])
        rows = np.unwrap(A(rows), axis=0, period=360); v = np.clip((rows[-1, :3] - rows[-3, :3]) * FPS / 2 * .75, -420, 420); y = np.r_[rows[-1, :3], 0., -12., 9.]; begins[x] = tl, y, np.r_[v, 0, 0, 0], rows[-1, 3:]
    out = {}
    for j, x in enumerate('LR'):
        tl, y, w, _ = begins[x]; slow = (1., 1.16)[x != k['first']]; late = (.0, .06)[x != k['first']]; q = on(T - late, ac[x][:, :3]); kick = path((T - tl) / slow, k.get('kick', KICK), .03); kick[:, :3] *= k['strong'] * (1., .86)[x != k['first']]; kick[:, 3] += k.get('wide', {}).get(x, 0.) * sm((T - tl) / .13) * (1 - sm((T - tl - .3) / .5)); g = sm((T - tl) / .12)[:, None]; want = np.c_[q * g + y[:3] * (1 - g), 0 * T] ; want = np.c_[want, 0 * T, 0 * T] + kick; i0 = round(tl * HZ); Y = np.tile(y, (len(T), 1)); firm = np.interp(T, (tl, tl + .3, tl + .5, tl + 1.), (1.7, 1.4, 1.0, .9)); Y[i0:], _ = follow(T[i0:], want[i0:], on(T[i0:], f), y, w, firm[i0:], .8, (1., .94)[j], 1.); out[x] = Y
        if k['back'] is None: g = sm((T - k['over'] + k.get('soft', .5)) / k.get('soft', .5))[:, None]; out[x] = Y * (1 - g) + at(k.get('to', 'leap_air'), fl, T - k['over'])[x] * g
    share = np.ones(N) if k['back'] is None else 1 - sm((t - k['back'][0]) / (k['back'][1] - k['back'][0])); share = np.where(t < (both - 26) / FPS, 0., share); went = {x: (b[0], b[3]) for x, b in begins.items()}; first = both - 2; last = min(N, both + 40); part = {(x, i - first): v for (x, i), v in ground.items() if i >= first}
    for turn in range(6):   # her toes point down as they leave: where a claw would still be in the ground the leg is drawn up more, thigh forward and shin back
        q = laid(Q[first:last], T - first / FPS, out, share[first:last], part, {x: (b[0] - first / FPS, b[1]) for x, b in went.items()}); low = {x: [] for x in 'LR'}
        for i in range(len(q)): d, w = places(q[i], X[first + i]); E = nose_up(float(nose[first + i])); d, w = E @ d, (w - F.PIVOT) @ E.T + F.PIVOT + (0, up[first + i, 0], 0); [low[x].append(lowest(d, w, x) - floor[x]) for x in 'LR']
        for x in 'LR':
            u = t[first:last] - begins[x][0]; need = np.where(u > .5 / FPS, np.clip(.02 + CLEAR * sm(u / .12) + .5 * np.clip(u - .05, 0, .3) - A(low[x]), 0, .6), 0); need = np.convolve(np.pad(need, 3), np.hanning(7) / np.hanning(7).sum(), 'same')[3:-3] * sm(u / .025); d = np.interp(T, t[first:last], need); out[x][:, 0] += 9. * d; out[x][:, 1] -= 13. * d
    return [(c, T - o, out, share[round(o * FPS):], {(x, i - round(o * FPS)): v for (x, i), v in ground.items()}, {x: (b[0] - o, b[1]) for x, b in went.items()}) for c, o in clips]


def laid(Q, T, Y, share, ground=None, left_at=None):
    """The accepted clip with the new legs. ground: the turns of the legs that still stand; left_at: when a foot left, and how far outwards each piece of the leg pointed then."""
    Q = Q.astype(float).copy(); ground = ground or {}; aim = lambda s, a, o: A((s * np.sin(rad(o)), -np.cos(rad(a)) * np.cos(rad(o)), np.sin(rad(a)) * np.cos(rad(o))))
    for n in range(len(Q)):
        g = float(share[n]); t = n / FPS
        if g <= 1e-6: continue
        D = turns_of(Q[n]); B = D[P_]
        for s, x in ((1, 'L'), (-1, 'R')):
            N = dict(ground[x, n]) if (x, n) in ground else {}; stands = bool(N); y = A([np.interp(t, T, c) for c in Y[x].T]); soon = 0.
            if not stands:
                if left_at: soon = 1 - float(sm((t - left_at[x][0]) / .16)); last = LAST.get(x)
                for k, i in enumerate(LEG[x][:3]):
                    u = B.T @ D[i] @ ALONG[i]; a0, o0 = deg(np.arctan2(u[2], -u[1])), deg(np.arcsin(np.clip(s * u[0], -1, 1))); o1 = o0 + y[3] * (1., .25, .10)[k]; o1 = o1 + soon * (left_at[x][1][k] - o1) if left_at else o1; go = (y[k] - a0 + 180) % 360 - 180; N[i] = B @ between(u, aim(s, a0 + g * go, o0 + g * (o1 - o0))) @ B.T @ D[i]
                for i in LEG[x][3:]:
                    a, j = int(r.names[i][3]), int(r.names[i][5]); p = r.parent[i]; late = LATE[a] + .035 * (j - 1); c = float(np.interp(t - late, T, Y[x][:, 4], period=PERIOD[0])) + OWN_WAY[a] * (1 - soon) + (HIND.get(NOW[0], {}).get(x, 0.) if a == 4 else 0.); o = float(np.interp(t - late, T, Y[x][:, 5], period=PERIOD[0])); bent = nose_up((-c if a < 4 else c * .8) * (.8 + .25 * j) * .6); new = bent if j > 1 else to_left(OUT[a] * s * o) @ bent
                    if soon > 0: new = blend(new, last[p].T @ last[i], soon)
                    N[i] = N[p] @ blend(D[p].T @ D[i], new, g)
            else: LAST[x] = N
            for i in LEG[x]: p = r.parent[i]; q = quat((N.get(p, D[p]) @ REST[p]).T @ N[i] @ REST[i]); Q[n, i] = q * (1 if q @ Q[max(n - 1, 0), i] >= 0 else -1)
    return Q


LAST, PERIOD, NOW = {}, [None], [None]
def put(models, out, groups):
    """The clips of these groups back into the files of <models>; every other track keeps its bytes (oneclip.py looks after that)."""
    fl = Files(os.environ.get('FROM', models)); on_her_way(fl) if 'flight' in groups else None; names = [c for g in groups for job in GROUPS[g] for c in ([c for c in job[2]] if job[0] == 'loop' else [c for c, _ in STARTS[job[1]]['clips']] if job[0] == 'start' else list(fl.row[job[1]]['clips']))]; files = {}
    for c in names: files.setdefault(os.path.basename(fl.of[c]), []).append(f'{c}={out}/{c}.npz')
    for f, jobs in files.items(): print(f, len(jobs), 'clips'); oneclip.main(f'{models}/{f}', f'{models}/{f}.new', jobs, ('thigh', 'lower_leg', 'hind_foot', 'toe')); os.replace(f'{models}/{f}.new', f'{models}/{f}')


def make(models, out, groups):
    fl = Files(models); on_her_way(fl) if 'flight' in groups else None; os.makedirs(out, exist_ok=True); done = []; over = lambda n: fl.row[n]['goOverAt']
    def aside(n, c, T, Y, ends):
        side = {'_left': 'R', '_right': 'L'}.get(c[c.rfind('_'):]); u, v = (float(e in QUIET) for e in ends)
        if g != 'flight' or not side or len(fl.row[n]['clips']) < 3 or not u + v: return Y
        return {x: y + (np.eye(6)[3] * ASIDE * (u + (v - u) * sm(np.asarray(T) / max(over(n) if 'goOverAt' in fl.row[n] else T[-1], .1)))[:, None] if x == side else 0.) for x, y in Y.items()}
    def keep(n, *a, **k): Q, X = fl.clip(n); NOW[0] = n; np.savez(f'{out}/{n}.npz', Q=laid(Q, *a, **k).astype('f4'), X=X.astype('f4'), next=fl.row.get(n, {}).get('goOverAt', (len(Q) - 1) / FPS), loop=int(n in LOOPED)); done.append(n)
    quick = os.environ.get('QUICK'); family = lambda n: [x for x in fl.row[n]['clips']][:1 if quick else None]; LOOPED = [c for g in GROUPS.values() for j in g if j[0] == 'loop' for c in j[2]]
    for g in groups:
        for job in GROUPS[g]:
            kind, n = job[:2]; PERIOD[0] = None
            if kind == 'loop':
                P, Y = loop(n, fl); PERIOD[0] = P; T = np.arange(round(P * HZ) + 1) / HZ; Y = {x: np.r_[v, v[:1]] for x, v in Y.items()}
                for c in job[2][:1 if quick else None]: keep(c, T, aside(n, c, T, Y, (n, n)), np.ones(len(fl.clip(c)[0])))
            elif kind == 'link': T, Y, share = link(n, *job[2:], fl, over(n)); [keep(c, T, aside(n, c, T, Y, job[2:4]), share) for c in family(n)]
            elif kind in ('begin', 'end'): T, Y, share = edge(n, job[2], fl, over(n), kind == 'end'); [keep(c, T, Y, share) for c in family(n)]
            else:
                for c, T, Y, share, ground, went in start(n, fl): keep(c, T, Y, share, ground=ground, left_at=went)
        print(g, 'made:', len(done), 'clips so far', flush=True)
    return done


if __name__ == '__main__': put(*sys.argv[2:4], sys.argv[4:]) if sys.argv[1] == 'put' else make(sys.argv[1], sys.argv[2], sys.argv[3:] or list(GROUPS))
