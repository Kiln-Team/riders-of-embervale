# SPDX-License-Identifier: MIT
"""On the chain, in the air: tugged.py <folder of the clips> [name ...] makes them (it wants beat.npz and hover.npz there), by the means of standing.py and flight.py. Each for both sides: `_left` when the first chain pulls at her left (sides.py).
The bolt sits in her shoulder or upper arm, 28 of her metres of iron go from there back and down to the thrower behind her. `chained_jerk`: it snaps tight, that shoulder stops, everything else of her flies on round it, and then it whips back through her. `chained_pulls`: she heaves against it with both wings, slowly, with everything she weighs, stands trembling where the iron ends it, is slammed back, falls, catches herself with one hard stroke and roars at the chain over her shoulder. `chained_between`: the second one holds as well, she has come round and hangs between them.
The mod keeps `root` in its place, upright, and turns her; leaning, rolling and being dragged about are in here. Metres of her model, one of the game is 1.33 of them; x to her left. Of a wing `back_l`, `back_r` count ahead (as `sweep`).
tugged.py <folder> write <models> puts them into models/dragon-tug-clips.glb and the table, tugged.py listed <mod> their lines into the cook's list; tugged.py <folder> say <state> <second>: what she does at that moment. tugged.py <folder> strip <clip> <view> <out.jpg> <columns> <second,second,...> [size]; film <clip+clip:seconds+...> <view> <out.mp4>; with the chain, the thrower's place and people as large as in the game."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips, flight, sides, standing as S, storm
from standing import A, HZ, FPS, PIVOT, FLYING, LINKS, STATES, MOMENTS, sm, cyc, wander
SIDES = 'left', 'right'; G_ = .75; UP_ = PIVOT[1]; TURNED = 'gaze', 'blow', 'lash', 'broken'
sides.FLIPS.update({k: (-1,) for k in TURNED})                                              # these words of flight.py have a side as well

flight.HOLD['strains'] = dict(neck=[4, 6, 9, 13, 17, 19, 18, 14, 8, 2, -4, -8], head=-14, tail=[-12, -15, -15, -11, -5, 1, 6, 9, 10, 9, 7, 5, 3, 1, 0, 0])                    # stretched out ahead and up, away from the post: all of her one line that pulls
flight.HOLD['flung'] = dict(neck=[-10, -22, -32, -36, -32, -22, -8, 6, 16, 20, 18, 10], head=-4, tail=[10, 16, 18, 16, 11, 5, 0, -4, -6, -6, -4, -2, 0, 0, 0, 0])                   # the shoulder stops, the head flies on, down and ahead
flight.HOLD['howls'] = dict(neck=[34, 46, 50, 48, 42, 36, 32, 30, 28, 26, 24, 22], head=20, tail=[-14, -18, -18, -14, -7, 1, 8, 12, 13, 11, 8, 4, 1, -1, -2, -2])                 # and thrown up and back with the scream
flight.HOLD['turns'] = dict(neck=[24, 34, 38, 34, 24, 12, 0, -12, -20, -24, -24, -22], head=-26, tail=[-16, -20, -20, -15, -8, 0, 7, 11, 12, 10, 7, 4, 1, 0, -1, -1])              # neck drawn up, the head looks down along her side at the chain
flight.HOLD['sinks'] = dict(neck=[8, 6, 0, -10, -20, -28, -30, -26, -18, -8, 2, 6], head=-6, tail=[-6, -10, -14, -16, -15, -12, -8, -4, 0, 2, 3, 3, 2, 1, 0, 0])      # spent: neck and head hang down ahead of her until she has caught herself
flight.LEGS['braces'] = (30, -26, 24, 19, -16); flight.LEGS['flails'] = (-44, -66, -40, 20, -10)

# ---------------------------------------------------------------------------------------------- she heaves
# Three of them, none like the other: a quick, angry one with which she tries to break away to the side; the biggest, for which she sinks and gathers herself, and out of which she falls so deep that it takes two strokes; and one after which she turns to the chain and roars at it.
# Each is told in the seconds of the third: 0, HELD (the iron ends it), GOES (it throws her back), ONE (over); `at` says when these come in its own.
HELD, GOES, ONE = 1.00, 1.28, 2.4
HEAVES = (dict(at=(.88, 1.02, 2.1), much=.85, aside=1., gathers=0., back=1.15, falls=.75, looks=0., beats=((1.62, 1.06), (2.02, 1.60)), after='howls', jaws=(.8, 1.15)),
          dict(at=(1.38, 1.80, 3.0), much=1.22, aside=0., gathers=1., back=1.25, falls=1.55, looks=0., beats=((1.56, 1.06), (1.80, 1.60), (2.03, 2.10), (2.24, 2.62)), after='sinks', jaws=(1.1, .55)),
          dict(at=(HELD, GOES, ONE), much=1., aside=0., gathers=0., back=1., falls=1., looks=1., beats=((1.62, 1.06), (2.02, 1.60)), after='turns', jaws=(1., 1.)))
FROM = np.r_[0, np.cumsum([h['at'][2] for h in HEAVES])]; PULLS = float(FROM[-1])
def when(i, c): return float(FROM[i] + np.interp(c, (0, HELD, GOES, ONE), (0, *HEAVES[i]['at'])))      # the third one's second c, in heave i


def heave(v): g = np.clip((v + .02) / (HELD + .02), 0, 1); return np.where(v < GOES, g ** 1.5 * (3 - 2 * g ** 1.5) * g ** .25, 1 - np.clip((v - GOES) / .42, 0, 1) ** 1.7)
def bump(v, a, top, b): return np.where(v < top, sm((v - a) / (top - a)), 1 - sm((v - top) / (b - top)))


def rounds(K, P, pre, lead):
    """Keys of a loop for flight.py's names, over and over."""
    return [(K[-1][0] - P, *K[-1][1:])] + [(t + j * P, n, *(l or (lead,))) for j in range(pre + 2) for t, n, *l in K]


def pulls(u, P=PULLS):
    v = np.mod(u, P); i = np.clip(np.searchsorted(FROM, v + 1e-9) - 1, 0, 2); own = lambda k: A([h[k] for h in HEAVES], float)[i]; at = A([(0, *h['at']) for h in HEAVES])[i]; w = v - FROM[i]
    c = np.select([w < at[:, 1], w < at[:, 2]], [w / at[:, 1] * HELD, HELD + (w - at[:, 1]) / (at[:, 2] - at[:, 1]) * (GOES - HELD)], GOES + (w - at[:, 2]) / (at[:, 3] - at[:, 2]) * (ONE - GOES))
    e, back, falls_, looks = heave(c), bump(c, GOES, 1.50, 2.05) * own('back'), bump(c, 1.36, 1.80, 2.36) * own('falls'), bump(c, 1.30, 1.74, 2.26) * own('looks'); held = np.clip((e - .90) / .1, 0, 1); far = e * own('much'); off = e * own('aside'); dips = bump(c, 0, .30, .74) * own('gathers')
    k = lambda *K, soft=.05, by=None: cyc(u, P, *[(when(j, t), x * (h['jaws'][t > GOES] if by else 1)) for j, h in enumerate(HEAVES) for t, x in K], soft=soft)
    shakes = held * sm((GOES + .06 - c) / .08) * wander(u, P, 7, (53, 69, 84)); n = int(round(P * HZ)); t = np.arange(n) / HZ; T3 = np.arange(-n, 2 * n) / HZ
    B, o = [], 0                                                                             # where her wings are: one long stroke with which she strains, up in fright, and what catches her
    for j, h in enumerate(HEAVES): B += [(when(j, x), o + y) for x, y in ((0, 0), (.50, .25), (HELD, .60), (GOES, .70), *h['beats'])]; o += round(h['beats'][-1][1] + .4)
    p = S.path(T3, [(x + j * P, y + o * j) for j in (-2, -1, 0, 1, 2) for x, y in B], .06)[n:2 * n]; rate = np.interp(v, t, np.gradient(np.r_[p[-1] - o, p, p[0] + o], 1 / HZ)[1:-1], period=P)
    H = [k_ for j, h in enumerate(HEAVES) for k_ in (*(((when(j, .27), 'sinks', .42), (when(j, .34), 'sinks'), (when(j, .80), 'strains', .55)) if h['gathers'] else ((when(j, .62), 'strains'),)), (when(j, 1.36), 'strains'), (when(j, 1.74), h['after']), (when(j, 2.26 if h['after'] == 'turns' else 2.05), h['after']))]
    L = [k_ for j in range(3) for k_ in ((when(j, .55), 'flails'), (when(j, 1.74), 'braces'), (when(j, 2.3), 'hang'))]      # her head is out of the way before the wing on the chain comes up again, and her legs follow later than she does
    return dict(FLYING, rate=rate, force=k((.1, 1.45), (.8, 1.7), (1.25, 1.6), (1.6, 1.15), (2.0, 1.55), (2.3, 1.5)), g=1.25 + .5 * e, speed=10 + 5 * e, wind=1.4, loose=1., hold=rounds(H, P, 3, .50), legs=rounds(L, P, 3, .36),
                ahead=-.75 + 2.1 * far - 1.35 * back - .8 * dips + .05 * shakes, high=UP_ - .25 + .95 * far - .55 * back - 1.05 * falls_ - 1.5 * dips + .04 * shakes, side=.15 - .35 * e - 1.5 * off + .95 * back,
                pitch=7. + 13. * far - 15. * back + 5. * falls_ - 12. * dips + .7 * shakes, roll=-9. - 5. * e + 34. * off - 25. * np.minimum(back, 1.1) + 9. * bump(c, 1.62, 1.98, 2.36) + 1.1 * shakes, yaw=5. + 7. * e - 40. * off + 17. * back - 5. * bump(c, 1.66, 2.02, 2.38) + .6 * shakes, curl=-4. * e - 7. * off + 13. * back + 5. * dips, hunch=-5. * far + 9. * back + 8. * dips,
                sweep=9. * bump(c, .1, .62, 1.2) - 6. * bump(c, 1.5, 1.74, 2.05) + 9. * bump(c, 1.8, 2.06, 2.36), raise_l=-7. * e + 7. * off + 5. * back + .9 * shakes, back_l=-7. * e + 5. * back, raise_r=3. * e - 5. * off + 13. * back + .9 * shakes, back_r=4. * e + 17. * back, broken=-.15 * back, splay=6. * e, twist=.05 * e, buffet=.9 * held + .5 * back,
                gaze=6. * e - 26. * off - 100. * looks, lash=k((.35, 5), (.95, 13), (1.24, 11), (1.58, -30), (1.92, 17), (2.22, -9)), drag=-6. * back + 6. * dips, hang=10. * back, jaw=k((.30, 7), (.95, 13), (1.24, 16), (1.44, 30), (1.68, 26), (1.88, 38), (2.12, 34), (2.32, 10), by=1), throat=k((.4, .1), (1.2, .5), (1.6, .3), (1.9, .7), (2.2, .1)), lids=k((GOES, 0), (1.36, .85), (1.52, 0), soft=.015))


# ---------------------------------------------------------------------------------------------- between the two. At 0.0 and 0.6 s as FLIGHT ANIMATOR's fall wants it (torn.py): a little over to the first chain's side, the wings on their way up
VEE = 1.2
def between(u, P=VEE):
    v = np.mod(u, P); w = np.sin(np.pi * np.mod(v, .6) / .6) ** 2; first, then = np.where(v < .6, w, 0), np.where(v < .6, 0, w); quick = wander(u, P, 17, (7, 10, 13)) * w
    return dict(FLYING, rate=2 / P, force=1.15 + .75 * w, hold='roar', legs='hang', speed=8., g=1.6, wind=1.5, loose=1., pitch=5. + 9. * w + .8 * quick, roll=-14. - 13. * first + 25. * then + 1.0 * quick, yaw=9. * first - 9. * then + .8 * quick, high=UP_ - .10 + .38 * w, ahead=-.55 * w, side=.42 * first - .42 * then, curl=8. * first - 8. * then, hunch=-5. * w,
                raise_l=-13. * first + 10. * then, raise_r=10. * first - 13. * then, back_l=-10. * first + 9. * then, back_r=9. * first - 10. * then, sweep=10. * w, splay=5. * w, buffet=.8 * w, gaze=-34. * first + 34. * then, blow=12. * first - 12. * then, lash=24. * first - 24. * then, hang=9. * w, jaw=26. + 10. * w, throat=.4 + .3 * w)


def turned_over(f):
    """sides.turned_over, and the names of how neck, tail and legs are held stay what they are."""
    g = sides.turned_over(lambda u, *P: {k: v for k, v in f(u, *P).items() if k not in ('hold', 'legs')}); return lambda u, *P: dict(g(u, *P), **{k: v for k, v in f(u, *P).items() if k in ('hold', 'legs')})


for s_ in SIDES:
    f = (lambda x: x) if s_ == 'left' else turned_over
    STATES[f'chained_pulls_{s_}'] = f(pulls), PULLS; S.PRE[f'chained_pulls_{s_}'] = 2; MOMENTS[f'chained_pulls_{s_}'] = dict(heaves=[round(when(i, HELD), 2) for i in range(3)], thrownBack=[round(when(i, GOES), 2) for i in range(3)], roars=[[round(when(i, x), 2) for x in y] for i, y in enumerate(((1.50, 2.10), (1.34, 1.70), (1.78, 2.20)))])
    STATES[f'chained_between_{s_}'] = f(between), VEE; S.PRE[f'chained_between_{s_}'] = 9

# ---------------------------------------------------------------------------------------------- the jerk
JERK, HOME = 2.1, 1.70; P_ = UP_                                                         # from HOME on she does what the loop does before it begins again: caught by one stroke, the head goes round to the chain


def whole(end, K, b, n=1):
    """clips.whole for a clip that goes over into a loop whose beat isn't even: what `flow` takes over of that one counts as well."""
    f, P = STATES[b]; T = np.arange(int(round(end * HZ)) + 1) / HZ; B = f(np.round(np.mod(T - end, P) * HZ) / HZ % P)['rate'].reshape(-1, 1); k = lambda x: [(s, x if v is None else v) for s, v in K]; lo, hi = 0., 4.
    for _ in range(30): m = (lo + hi) / 2; lo, hi = (m, hi) if np.trapezoid(S.flow(T, k(m), 0 * B + clips.SLOW, B, end)[:, 0], T) < n else (lo, m)
    return k(lo)


LINKS['chained_jerk_left'] = ('beat', 'chained_pulls_left', JERK, dict(
    muscle=dict(high=17., roll=26., pitch=26., yaw=24., side=17., ahead=26.), led=.35,
    # the trunk: it flies on until the iron ends it, goes round the bolt, down over that shoulder; that is the chain's doing. Coming back is her own weight: it takes twice as long, and neck and tail come after it
    ahead=[(0, 0), (.10, 1.9), (.26, 1.3), (.66, -1.9), (1.12, -1.6), (HOME, 'B')], side=[(0, 0), (.05, 0), (.40, 1.5), (.62, 1.6), (1.12, .7), (HOME, 'B')], high=[(0, 'A'), (.06, P_), (.30, P_ - .9), (.62, P_ - 1.2), (.98, P_ - .8), (1.30, P_ - 1.5), (HOME, 'B')],
    roll=[(0, 0), (.18, -40), (.38, -51), (.60, -42), (.88, -17), (1.14, 1), (1.40, -9), (HOME, 'B')], yaw=[(0, 0), (.20, 31), (.38, 40), (.62, 35), (1.02, 12), (1.32, 3), (HOME, 'B')], pitch=[(0, 0), (.14, -22), (.32, -16), (.62, -2), (1.00, 23), (1.32, 14), (HOME, 'B')], curl=[(0, 0), (.16, 19), (.62, -8), (1.10, 5), (HOME, 'B')], hunch=[(0, 0), (.14, 15), (.66, -12), (1.2, 3), (HOME, 'B')], loose=1.,
    # the wings lose their beat: the one on the chain is torn down and back and crumples, the far one flies on ahead over her; they hang in the wind; then one stroke with all she has
    rate=whole(JERK, [(0, clips.SLOW), (.06, .05), (1.14, .05), (1.36, None), (1.50, None), (HOME, 'B')], 'chained_pulls_left'), force=[(0, 1.), (.14, .25), (1.12, .35), (1.40, 1.7), (HOME, 'B')], g=[(0, 1.), (.12, 2.8), (.50, 1.2), (.95, 2.2), (1.26, .7), (1.52, 2.0), (HOME, 'B')], speed=[(0, 26.), (.25, 14), (1.2, 8), (HOME, 'B')], wind=[(0, 'A'), (.2, 2.2), (1.4, 1.7), (HOME, 'B')], buffet=[(0, 0), (.08, 1.8), (1.15, 1.2), (HOME, 'B')],
    raise_l=[(0, 0), (.10, -36), (.38, -26), (.84, 22), (1.22, 8), (HOME, 'B')], back_l=[(0, 0), (.12, -32), (.46, -34), (1.00, 4), (HOME, 'B')], raise_r=[(0, 0), (.16, 16), (.52, -26), (.98, 28), (1.32, 12), (HOME, 'B')], back_r=[(0, 0), (.20, 46), (.54, 38), (1.04, -16), (HOME, 'B')], broken=[(0, 0), (.22, -.60), (.62, -.56), (1.14, -.05), (HOME, 'B')], splay=[(0, 0), (.24, 9), (1.1, 9), (HOME, 'B')], twist=[(0, 0), (.25, -.18), (.85, .12), (HOME, 'B')], sweep=[(0, 0), (1.22, -10), (HOME, 'B')],
    hold=[(.12, 'flung', .16), (.60, 'flung'), (1.06, 'howls', .46), (1.32, 'howls'), (1.74, 'turns', .44)], legs=[(.22, 'braces', .20), (.96, 'flails', .50), (1.44, 'braces', .40), (2.00, 'hang', .36)], hang=[(0, 0), (.20, 28), (.86, -18), (HOME, 'B')], drag=[(0, 0), (.22, -20), (.90, 18), (HOME, 'B')],
    blow=[(0, 0), (.16, -26), (.50, 36), (1.05, -10), (1.5, 0), (JERK, 0)], lash=[(0, 0), (.04, 0), (.26, -40), (1.00, 30), (1.40, -14), (HOME, 'B')], gaze=[(0, 0), (.8, -14), (1.28, -34), (HOME, 'B')],
    jaw=[(0, 'A'), (.05, 3), (.14, 22), (.27, 12), (.35, 18), (.60, 30), (.98, 45), (1.28, 40), (1.50, 14), (JERK, 'B')], throat=[(0, 0), (.30, .2), (.60, .6), (1.02, .9), (1.3, .5), (1.55, .1), (JERK, 'B')], lids=[(0, 0), (.02, 0), (.09, 1), (.34, .9), (.52, 0), (JERK, 'B')]))
_ = LINKS['chained_jerk_left']; LINKS['chained_jerk_right'] = ('beat', 'chained_pulls_right', JERK, {k: [(t, v if isinstance(v, str) else -v) for t, v in x] if k in TURNED else x for k, x in S.other(_)[3].items()})
for s_ in SIDES: MOMENTS[f'chained_jerk_{s_}'] = dict(jerks=[0.], roars=[[.35, 1.42]], canLeave=[JERK])
MINE = tuple(f'chained_{n}_{s_}' for n in ('pulls', 'between', 'jerk') for s_ in SIDES)
for n in MINE: S.GROUNDS[n] = (lambda x, z: 0 * x - 16.) if 'jerk' in n else (lambda x, z: 0 * x - 50.) if 'pulls' in n else lambda x, z: 0 * x - 12.5      # how far the ground is under her root: where it stops her, and between the two chains. In the pulls she hangs 14.5 up (10.9 m of the game) and her deepest stroke reaches just that far; a floor there would only make a finger snap


# ---------------------------------------------------------------------------------------------- looking at them: the chain, both throwers' places on the ground, players there
FAR, HIGH, APART = 21 / G_, 10.5 / G_, 12.75 / G_
storm.ALOFT.update({n: (HIGH - UP_, 0.) for n in MINE}); storm.ALOFT.update(beat=(HIGH - UP_, 0.))
MID = A((0, HIGH, 0)); POSTS = dict(back=[(0, 1.75, -FAR)], ahead=[(0, 1.75, FAR), (-APART, 1.75, FAR)])
storm.ROUND['air'] = storm.ROUND['bomb'] = [(.5, -FAR - 1.6), (-.6, FAR + 1.6), (-APART, FAR + 1.6)]
storm.VIEWS.update(flank=((33., 14., 5.), (0, 13.4, -1.5), 52.), lee=((-33., 14., 5.), (0, 13.4, -1.5), 52.), quarter=((21., 15.5, 25.), (0, 13.4, -.5), 52.), tail=((9., 9., -31.), (0, 13., 0), 52.), over=((6., 45., 3.), (0, 13., 0), 52.), shooter=((1.2, 2.6, -FAR - 2.6), (0, 12.5, 0), 58.), post=((.6, 2.6, FAR + 2.6), (0, 12.5, 0), 58.), wide=((46., 9., -20.), (0, 9., -12.), 54.))


def tube(a, b, sag, w=.16, n=14):
    """A chain as a square rod in n pieces: corners, triangles."""
    s = np.linspace(0, 1, n + 1); P = a + (b - a) * s[:, None] - np.outer(4 * sag * s * (1 - s), (0, 1, 0)); d = (b - a) / np.linalg.norm(b - a); x = np.cross(d, (0, 1, 0)); x /= np.linalg.norm(x); y = np.cross(x, d); C = np.stack([P + w * (i * x + j * y) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 1).reshape(-1, 3)
    return C, A([(4 * i + k, 4 * i + (k + 1) % 4, 4 * i + 4 + (k + 1) % 4, 4 * i + 4 + k) for i in range(n) for k in range(4)])


def chained(name, D, p, at):
    """The chains of this clip: from the thrower to the bolt in the middle of her upper arm. D, p: turns and places of her joints; at: `root`."""
    import show
    r = show.dragon().rig; arm = lambda x: (p[r.i('wing_arm_' + x)] * .55 + p[r.i('wing_forearm_' + x)] * .45) + at; first = 'R' if name.endswith('_right') else 'L'; other_ = 'L' if first == 'R' else 'R'; m = (1, 1, 1) if first == 'L' else (-1, 1, 1)
    if 'between' in name: return [(A(POSTS['ahead'][0]) * m, arm(first), .15), (A(POSTS['ahead'][1]) * m, arm(other_), .15)]
    return [(A(POSTS['back'][0]), arm(first), .15)] if name.startswith('chained') else [(A(POSTS['back'][0]), arm('L'), 3.)]


figures_ = S.figures
def scene(W, frames, view, T, size, base=(0., 0., 0.)):
    """storm.scene with the chains in it: they differ from picture to picture, so they go in where the players do."""
    from crash import rests
    Zs = {n: dict(np.load(f'{W}/{n}.npz')) for n in {f[0] for f in frames}}; R = []
    for n, t, so in frames: D, p = rests(Zs[n], int(round(t * FPS))); R.append([tube(a, b, s) for a, b, s in chained(n, D, p, A((0, storm.ALOFT[n][0], 0)) + so)])
    most = max(map(len, R)); zero = (np.zeros_like(R[0][0][0]) - 60, R[0][0][1]); R = [x + [zero] * (most - len(x)) for x in R]; nc = sum(len(c) for c, _ in R[0]); F0 = []; o = 0
    for c, f_ in R[0]: F0.append(f_ + o); o += len(c)
    real = np.savez; k = [0]
    def saved(path, **q):
        if 'mine.P' in q and 'land.P' in q:
            P = q['mine.P']; C = A([np.concatenate([c for c, _ in x]) for x in R]) + (0, 45., 0); F = A(q['mine.F']); add = np.concatenate(F0) + P.shape[1]; add = np.concatenate([add[:, (0, 1, 2)], add[:, (0, 2, 3)]]) if F.shape[1] == 3 else add; q['mine.P'] = np.concatenate([P, C.astype('f4')], 1); q['mine.F'] = np.concatenate([F, add.astype(F.dtype)])
        return real(path, **q)
    np.savez = saved
    try: return scene_(W, frames, view, T, size, base)
    finally: np.savez = real


scene_, storm.scene = storm.scene, scene


# ---------------------------------------------------------------------------------------------- into the mod: a file of their own, as torn.py does it
FILE = 'models/dragon-tug-clips.glb'
FADES = {f'chained_{k}_{s}': v for k, v in dict(jerk=.10, pulls=.20, between=.12).items() for s in SIDES}


def write(W, models):
    """My file, and my rows in the one table; everything else in it stays as it is."""
    import json
    c = S.clips; path = f'{models}/dragon-flight.json'; T = json.load(open(path)); c.SETS['tug'] = MINE; c.PLAIN = (*c.PLAIN, *MINE); c.BLEND = {**c.BLEND, **FADES}; S.LINKS_OF.update({n: LINKS[n][:2] for n in MINE if n in LINKS})
    t = c.write(W, f'{models}/dragon-tug-', 'tug')
    for n in MINE:                                                                          # so that her strokes are heard: both sides beat alike; `pushes` follows her left hand, and in the jerk that one is torn down first, which is no stroke; between the chains each .6 s is one
        z = np.load(f'{W}/{n.rsplit("_", 1)[0]}_left.npz'); k = [round(x / S.FPS, 3) for x in c.pushes(c.still(z['Q']).astype('f4'), z['X'], S.r.i('wing_hand_L')) if x / S.FPS <= float(z['next'])]
        t['push'][n] = [round(k[0] % .6 + x, 3) for x in (0, .6)] if 'between' in n else [x for x in k if x > 1] if 'jerk' in n else k
    was = T['files'].get(FILE, ())
    for k in ('states', 'links', 'push', 'flame', 'moments'): T[k] = dict(sorted({**{n: v for n, v in T[k].items() if n not in (*MINE, *was)}, **t[k]}.items()))
    for s in SIDES:
        if f'chained_down_{s}' in T['links']: T['links'][f'chained_down_{s}']['from'] = f'chained_between_{s}'
    f = {k: v for k, v in T['files'].items() if k != FILE}; feel = 'models/dragon-feel-clips.glb'; T['files'] = {**{k: v for k, v in f.items() if k != feel}, FILE: sorted(MINE), feel: f[feel]}; c.tell(T, path); print('written:', ', '.join(MINE))


if __name__ == '__main__':
    W, *a = sys.argv[1:]
    if W == 'listed': import charge; charge.listed(a[0], FILE, MINE, ())
    elif a[:1] == ['write']: write(W, a[1])
    elif a[:1] == ['strip']: storm.strip(W, a[1], a[2], a[3], int(a[4]), [float(x) for x in a[5].split(',')], *a[6:7])
    elif a[:1] == ['film']: storm.film(W, *a[1:])
    elif a[:1] == ['say']:                                                                   # what she does at a moment of a state: tugged.py . say chained_between_left 0.6
        f, P = STATES[a[1]]; [print(k, np.round(A(v, float).ravel(), 3).tolist() if not isinstance(v, (str, list)) else v) for k, v in f(A([float(a[2])]) % P).items() if k not in S.BASE or not np.allclose(A(S.BASE[k], float), A(v, float))]
    else: S.make(W, a or MINE)
