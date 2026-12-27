# SPDX-License-Identifier: MIT
"""Her rage as a grey film, the whole course on one clock: seconds before the blow, 0 = she strikes (charge.py has the clips). Our own model, no looks: only movement, places and seconds.
chargefilm.py <folder of the clips> film <out.mp4> [from] [to] [size]      from a player's place 15 m in front of her, launch and top through film cameras, then the player's place again
chargefilm.py <folder> strip <out.jpg> <view: player side quarter front launch top ...> <columns> <second,second ...> [size]
chargefilm.py <folder> look <out.mp4> <view> <from> <to> [size]            one camera all the time
chargefilm.py <folder> camera <out.json>                                  the one shot's camera for the mod
chargefilm.py <folder> numbers                                             feet that stand, what goes under the ground, the hardest changes of speed, how the clips follow on each other"""
import os, subprocess, sys
from multiprocessing import Pool
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import charge as C, clips, standing as S, storm
from standing import A, FPS, PIVOT, Z, sm
from storm import G_, EYE
from crash import qR
from rig import nose_up
r = S.r; REST = A(r.rest())[:, :3, :3]; HEAD = A(r.head) * Z
# clip, second before the blow at which it begins, how long it fades in over the one before
T0 = -12. - C.END; TOP = -12. + C.UP                                                         # when `rage_charge` begins, and `rage_top`
COURSE = [('strike_land', T0 - 1.9, 0.), ('rage_charge', T0, .25), ('rage_launch', -12., .06), ('rage_top', TOP, .12), ('bomb', TOP + C.HANGS, .2), ('bomb_land', -.5, .06), ('bomb_stuck', 1.4, .2)]
BOUND = os.environ.get('BOUND')
if BOUND: COURSE[:2] = [(f'chained_lies_{BOUND}', T0 - 3., 0.), (f'rage_charge_bound_{BOUND}', T0, 0.)]      # BOUND=left or right: two chains have brought her down, she comes out of `chained_lies` and stands still from the beginning
FALL = [(-7.1, 240.), (-6., 233.), (-5., 217.), (-4., 190.), (-3., 154.), (-2., 109.), (-1., 56.), (-.5, 27.)]      # FIGHT CODE's numbers: metres of the game over the ground
CORES = int(os.environ.get('CORES', 4)); SHAKES = True
LIFT = 45.                                                                                 # paint.py's flat floor lies at 0: ours goes over it


class Clip:
    def __init__(s, W, n): z = np.load(f'{W}/{n}.npz'); s.n, s.Q, s.X, s.P, s.loop = n, z['Q'].astype(float), z['X'].astype(float), float(z['next']), int(z['loop'])
    def at(s, t):
        x = (t % s.P if s.loop else min(max(t, 0), (len(s.Q) - 1) / FPS)) * FPS; i = int(x); j = min(i + 1, len(s.Q) - 1); return mix((s.Q[i], s.X[i]), (s.Q[j], s.X[j]), x - i)


def mix(a, b, w):
    if w <= 0: return a
    q = b[0] * np.sign((a[0] * b[0]).sum(-1, keepdims=True) + 1e-12); q = a[0] * (1 - w) + q * w; return q / np.linalg.norm(q, axis=-1, keepdims=True), a[1] * (1 - w) + b[1] * w


def carried(s):
    """Where the mod has her: metres of her model up and ahead, and her nose."""
    if s < T0 and BOUND: return 0., 0., 0.
    if s < T0: P, N = S.carried('strike_land', [max(s - T0 + 1.9, 0.)]); return P[0, 0], P[0, 1], N[0]
    if s < -12: return 0., 0., 0.
    N = float(C.nose_goes(min(s, TOP + C.HANGS) + 12.)); far = 5.
    if s < -7.1: return float(C.height(s + 12.)) / G_, 0., N
    if s < -.5: from scipy.interpolate import PchipInterpolator as Pc; h = float(Pc(*zip(*FALL))(s)) / G_; return h, far * (1 - h * G_ / 240.), N
    P, N = storm.falls(A([max(s, -.5) + .5, 0.])); k = 27. / G_ / P[1, 0]; w = np.clip(-s / .5, 0, 1); return P[0, 0] * (1 + (k - 1) * w), far + (P[0, 1] - P[1, 1] * w * 0) * (1 - w), N[0]


def pose(CL, s):
    """-> how far every joint has turned from rest in the world, and where it is"""
    k = max(i for i, c in enumerate(COURSE) if s >= c[1] - 1e-9 or i == 0); n, t0, fade = COURSE[k]; q = CL[n].at(s - t0)
    if k and s - t0 < fade: w = (s - t0) / fade; q = mix(CL[COURSE[k - 1][0]].at(s - COURSE[k - 1][1]), q, w * w * (3 - 2 * w))
    L = np.tile(np.eye(4), (len(q[0]), 1, 1)); L[:, :3, :3], L[:, :3, 3] = qR(q[0]), q[1]; W = np.zeros_like(L)
    for i, p in enumerate(r.parent): W[i] = L[i] if p < 0 else W[p] @ L[i]
    D = W[:, :3, :3] @ REST.transpose(0, 2, 1); up, on, nose = carried(s); R = nose_up(nose); return R @ D, (W[:, :3, 3] - PIVOT) @ R.T + PIVOT + (0, up, on)


def smooth(x, wide): n = max(int(wide * 3), 1); g = np.exp(-.5 * (np.arange(-n, n + 1) / max(wide, 1e-3)) ** 2); g /= g.sum(); return np.stack([np.convolve(np.pad(v, n, 'edge'), g, 'valid') for v in A(x, float).T], 1)


FIXED = dict(side=((33., 4.2, 2.), (0, 4.4, 1.5), 62.), quarter=((21., 5., 22.), (0, 3.8, 1.5), 62.), front=((0., 3., 27.), (0, 4.2, 0), 66.), back=((-20., 8., -22.), (0, 3., 0), 62.), hands=((8.5, 2.2, 13.), (0, 1.4, 4.2), 62.), high=((.1, 38., 3.), (0, 0, 2.), 60.), low=((13., 2.27, 12.), (0, 2.2, 2.), 66.))
def cameras(CL, T, view):
    """eye, at, degrees across, roll for every second of T"""
    if view in FIXED: e, l, a = FIXED[view]; return np.tile(A((*e, *l, a, 0.), float), (len(T), 1))
    fine = np.arange(T[0] - 1.2, T[-1] + 1.2, 1 / 30); X = [pose(CL, s)[1] for s in fine]; head, breast = A([x[r.i('head')] for x in X]), A([x[r.i('neck_001')] for x in X]); hips = A([x[r.i('pelvis')] for x in X]); mid = (head + breast + hips) / 3; on = lambda x: np.stack([np.interp(T, fine, v) for v in x.T], 1); n = len(T)
    if view == 'player': aim = .45 * head + .55 * breast; aim[:, 1] = np.maximum(aim[:, 1], 2.4); e = A((1.4, EYE, 20.)); return np.c_[np.tile(e, (n, 1)), on(smooth(aim, 5.)) + np.c_[0 * T, 3.2 * sm((T + 15.6) / 2.) * (T < -6), 0 * T], np.full(n, 78.), np.zeros(n)]
    if view == 'shot':                                                                        # one shot: out of a player's eyes to a low place near her, up with her, later than she, then faster, through the clouds, and it is there when she opens her wings
        first = cameras(CL, T, 'player'); own = lambda *K: np.stack([smooth(np.interp(np.r_[T[0] - .5 + np.arange(15) / 30, T, T[-1] + np.arange(1, 16) / 30], [k[0] for k in K], [k[i] for k in K])[:, None], 5.)[15:-15, 0] for i in range(1, len(K[0]))], 1)
        piv = np.interp(T, fine, [carried(s)[0] for s in fine]) + PIVOT[1]; g = own((-14, -8., 23.), (-11.8, -8., 23.), (-11.0, -9., 25.), (-10.5, -9.5, 24.), (-9.9, -10., 21.), (-9.2, -11., 21.), (-8.7, -9., 26.), (-8.2, -4., 32.), (-7.7, 0., 34.), (-5, 0., 34.)); rel = own((-14, -27.), (-10.0, -27.), (-9.4, -20.), (-8.9, -7.), (-8.4, 1.), (-7.8, 2.), (-7.0, -5.), (-5, -5.))[:, 0]
        stay = np.interp(-7.0, fine, [carried(s)[0] for s in fine]) + PIVOT[1] - 5.; y = np.where(T < -7., np.logaddexp(0., (piv + rel - .9) / 1.2) * 1.2 + .9, stay); y = smooth(np.r_[np.repeat(y[:1], 9), y, np.repeat(y[-1:], 9)][:, None], 3.)[9:-9, 0]
        e = np.c_[g[:, 0], y, g[:, 1]]; aim = on(smooth(mid, 4.)); w = sm((T + 7.6) / 1.0)[:, None] * 0; still = np.c_[0 * T, y + 1.5, 0 * T + 1.]; near = (sm((T + 8.6) / .7) * (1 - sm((T + 7.3) / .9)))[:, None]; at = aim * (1 - near) + still * near + np.c_[0 * T, own((-14, 5.6), (-12.0, 5.6), (-11.6, 2.), (-11.1, -5.), (-10.6, -7.5), (-10.1, -3.), (-9.5, 0.), (-5, 0.))[:, 0], 0 * T]
        sh = lambda k: SHAKES * sum(np.exp(-np.maximum(T - a, 0) / .35) * (T >= a) * m for a, m in ((-12 + .12, 1.), (-10.5, .7))) * np.sin(2 * np.pi * (11 + 2 * k) * T + k); e = e + np.stack([.10 * sh(0), .07 * sh(1), 0 * T], 1); at = at + np.stack([.16 * sh(2), .12 * sh(3), 0 * T], 1)
        v = np.c_[e, at, own((-14, 84.), (-12.0, 84.), (-11.4, 84.), (-10.4, 82.), (-9.4, 66.), (-5, 64.))[:, 0], np.zeros(n)]; w = sm((T + 13.2) / 1.05)[:, None]; return first * (1 - w) + v * w
    if view == 'beside': c = on(mid); return np.c_[c + (30., 1., 9.), c, np.full(n, 62.), np.zeros(n)]      # goes with her, only to look at her
    raise SystemExit(f'no view {view}')


def world(hole):
    """The ground with stones, trees far off and small clouds: something to see her size and her speed by."""
    P, F = [], []; k = 0
    def add(p, f):
        nonlocal k
        P.append(A(p, float)); F.append(A(f, int) + k); k += len(p)
    if hole: L, f = storm.land(True); add(L, f)
    else: add([(-60, 0, -60), (-60, 0, 60), (60, 0, 60), (60, 0, -60)], [(0, 1, 2, 3)])
    add([(-900, -.03, -900), (-900, -.03, 900), (900, -.03, 900), (900, -.03, -900)], [(0, 1, 2, 3)]) if not hole else [add([(a, -.03, c), (a, -.03, d), (b, -.03, d), (b, -.03, c)], [(0, 1, 2, 3)]) for a, b, c, d in ((-900, -20, -900, 900), (20, 900, -900, 900), (-20, 20, -900, -20), (-20, 20, 20, 900))]
    st, sf = S.stones(); far = np.hypot(st[:, 0], st[:, 2]).reshape(-1, 5).min(1) > 12.; keep = np.repeat(far, 5); add(np.where(keep[:, None], st, st - (0, 9, 0)), np.c_[sf, sf[:, 2]]); g = np.random.default_rng(12)
    for _ in range(260):
        a, d = g.uniform(0, 2 * np.pi), 62 + 330 * g.uniform() ** 1.3; h = g.uniform(11, 24); w = h * .2; x, z = d * np.sin(a), d * np.cos(a); o = [(x + w * np.cos(b), 0., z + w * np.sin(b)) for b in np.arange(6) * np.pi / 3]; add(o + [(x, h, z)], [(i, 6, (i + 1) % 6, (i + 1) % 6) for i in range(6)])
    return np.concatenate(P), np.concatenate(F)


def puffs():
    """Clouds: heaps of balls; she goes up through them, and the camera at the top sees them go by."""
    g = np.random.default_rng(5); u = np.linspace(0, np.pi, 6); v = np.arange(9) * 2 * np.pi / 9; ball = A([(np.sin(a) * np.cos(b), .62 * np.cos(a), np.sin(a) * np.sin(b)) for a in u for b in v]); quad = A([(i * 9 + j, i * 9 + (j + 1) % 9, (i + 1) * 9 + (j + 1) % 9, (i + 1) * 9 + j) for i in range(5) for j in range(9)]); P, F, k = [], [], 0
    for y, much, near in ((205., 26, 26.), (255., 16, 40.), (300., 16, 60.), (338., 9, 95.)):
        for _ in range(much):
            a, d = g.uniform(0, 2 * np.pi), near + 190 * g.uniform(); c = A((d * np.sin(a), y + g.uniform(-14, 14), d * np.cos(a)))
            for _ in range(5): q = g.uniform(5, 11) * (1 + d / 260); P.append(ball * q + c + g.uniform(-1, 1, 3) * (13, 3, 13)); F.append(quad + k); k += len(ball)
    return np.concatenate(P), np.concatenate(F)


def people(T):
    at = A([(1.4 + 4.6, 20.6), (-3.4, 20.2), (9.5, 13.5)]); P, F = S.figures(np.zeros((0, 3)), np.zeros((0, 3), int), at); c = np.repeat(np.c_[at[:, 0], 0 * at[:, 0], at[:, 1]], len(P) // len(at), 0); return (P - c) / G_ + c, F


SUN = .55, .74, .38                                                                            # where the light comes from


def draw(CL, T, cams, folder, size, jobs=None, away=None):
    """Pictures of the seconds T, in order. away: 1 where nobody stands about (the one shot's camera would run through them)."""
    away = np.zeros(len(T), 'f4') if away is None else np.asarray(away, 'f4'); out = [None] * len(T); os.makedirs(folder, exist_ok=True); from crash import look
    for hole in (False, True):
        I = np.flatnonzero((T >= -1e-6) == hole)
        if not len(I): continue
        d = f'{folder}/{"hole" if hole else "flat"}'; os.makedirs(d, exist_ok=True); X = [pose(CL, T[i]) for i in I]; look(A([x[0] for x in X]), A([x[1] for x in X]) + (0, LIFT, 0), f'{d}/scene.npz', cams[I][:, :7] + (0, LIFT, 0, 0, LIFT, 0, 0)); q = dict(np.load(f'{d}/scene.npz')); q.pop('level.floor'); q['cam'] = np.c_[cams[I] + (0, LIFT, 0, 0, LIFT, 0, 0, 0), np.full(len(I), .1)]; q['sun'] = A(SUN); P, F = people(T); L, f = world(hole); D_, e = puffs(); L[:, 1] += LIFT; D_[:, 1] += LIFT
        np.savez(f'{d}/scene.npz', **q, **{'mine.P': (np.tile((P + (0, LIFT, 0)).astype('f4'), (len(I), 1, 1)) - A((0, 300., 0), 'f4') * away[I][:, None, None]).astype('f4'), 'mine.F': F, 'land.P': L.astype('f4'), 'land.F': f, 'deck.P': D_.astype('f4'), 'deck.F': e}); here = os.path.dirname(os.path.abspath(__file__)); env = dict(os.environ, LOD='1', JOBS=str(jobs or CORES)); env.pop('HERE', None)
        subprocess.run([sys.executable, '-B', f'{here}/paint.py', f'{d}/scene.npz', d], env=env, check=True, stdout=subprocess.DEVNULL); subprocess.run([os.environ['DRAW'], d, 'film', *map(str, size), '2', '0', str(len(I)), '1'], env=env, check=True, stdout=subprocess.DEVNULL)
        for j, i in enumerate(I): out[i] = f'{d}/film-{j:05d}.ppm'
    return out


WORDS = [(T0 + a, b) for a, b in ((0., 'hurt'), (C.SLIPS, 'a hand slips'), (1.45, 'breath'), (1.96, 'lifts her head'), (C.SEES, 'has found them'), (C.GROWLS, 'growl, her heart'), (C.CLAWS[0] - .4, 'claws in, right'), (4.3, 'growl, her heart'), (C.CLAWS[1] - .4, 'claws in, left'), (5.15, 'twists'), (C.REARS - .05, 'rears up'), (C.ROARS[0], 'ROARS'), (C.FALLS_, 'falls onto her hands'), (C.PULLS[0], 'first pull: claws plough'), (C.PULLS[1], 'second pull: the wings go up'), (C.PULLS[2], 'third pull: breast on the ground'), (C.WOUND, 'wound up, only a tremble'))]
if BOUND: WORDS = [(T0 - 3., 'chained'), *((T0 + a, b) for a, b in ((0., 'chained'), (.55, 'heaves, the iron holds'), (1.30, 'thrown back'), (1.50, 'breath'), (1.96, 'lifts her head'), (C.SEES, 'has found them'), (C.GROWLS, 'growl, turns over'), (3.72, 'claws in, right'), (4.10, 'draws the left wing in'))), *(w for w in WORDS if w[0] >= T0 + 4.5)]
WORDS += [(-12., 'FIRST STROKE'), (-12 + C.LEAVES, 'off the ground'), (-11., 'one breath'), (-10.56, 'SECOND STROKE'), (-9.9, 'wings shut, the rocket'), (TOP, 'the wings open'), (TOP + .45, 'hangs, looks down'), (TOP + C.MOMENTS['rage_top']['tipsOver'][0], 'tips over'), (TOP + C.MOMENTS['rage_top']['wingsShut'][0], 'wings shut'), (-6., 'falls'), (0., 'strikes')]
HAZE = (-8.80, .15, .82)                                                                       # the cloud bank both go through: when, how long, how thick at most
def curves(d, s, w, h):
    """Her height, her speed and her nose over the seconds, and where she is now."""
    a, b = -12.6, -6.4; x0, y0, x1, y1 = w * .70, h * .70, w * .985, h * .965; X = lambda v: x0 + (x1 - x0) * (v - a) / (b - a); Y = lambda v, m: y1 - (y1 - y0) * v / m; u = np.linspace(a, b, 160); H = A([carried(v)[0] * G_ for v in u]); V = np.gradient(H, u); N = A([carried(v)[2] for v in u]); f = max(int(h / 42), 9)
    d.rectangle((x0 - 4, y0 - 4, x1 + 4, y1 + 4), fill=(245, 245, 245), outline=(150, 150, 150)); d.line([(X(p), Y(max(q, 0), 260)) for p, q in zip(u, H)], fill=(30, 90, 190), width=2); d.line([(X(p), Y(abs(q), 260)) for p, q in zip(u, V)], fill=(200, 60, 30), width=2); d.line([(X(p), Y(q + 90, 260)) for p, q in zip(u, N)], fill=(140, 140, 140), width=1)
    now = carried(s); d.line([(X(s), y0), (X(s), y1)], fill=(0, 0, 0), width=1); d.text((x0, y0 - 1.9 * f), f'height {now[0] * G_:.0f} m', fill=(30, 90, 190), font_size=f); d.text((x0 + 8.2 * f, y0 - 1.9 * f), f'speed {abs(np.interp(s, u, V)):.0f} m/s', fill=(200, 60, 30), font_size=f); d.text((x0 + 16.4 * f, y0 - 1.9 * f), f'nose {now[2]:.0f}', fill=(110, 110, 110), font_size=f)
def label(a):
    from PIL import Image, ImageDraw
    p, s, extra = a; im = Image.open(p).convert('RGB'); w, h = im.size; fog = HAZE[2] * np.exp(-((s - HAZE[0]) / HAZE[1]) ** 2) if 'shot' in extra else 0; im = Image.blend(im, Image.new('RGB', im.size, (214, 216, 220)), float(fog)) if fog > .01 else im; d = ImageDraw.Draw(im); k = max(i for i, x in enumerate(WORDS) if s >= x[0] - 1e-6 or i == 0); n, t0, _ = [c for c in COURSE if s >= c[1] - 1e-9 or c is COURSE[0]][-1]; beat = any(0 <= s - T0 - b - o < .07 for b in C.BEATS for o in (0, C.SECOND)); size = max(int(h / 26), 12)
    d.text((10, 6), f'{s:6.2f} s   {WORDS[k][1] if s >= T0 else "lands"}', fill=(25, 25, 25), font_size=size); d.text((10, h - size - 10), f'{n} {s - t0:.2f}', fill=(60, 60, 60), font_size=int(size * .8))
    if beat: d.ellipse((w - 2.2 * size, .5 * size, w - .8 * size, 1.9 * size), fill=(190, 60, 30))
    if -12.6 < s < -6.4 and w > 600: curves(d, s, w, h)
    im.save(p); return im


def movie(CL, T, cams, out, size, away=None):
    pics = draw(CL, T, cams, out[:-4] + '-pics', size, away=away)
    with Pool(CORES) as p: p.map(label, [(x, s, 'shot' if -13.2 <= s < -6 else '') for x, s in zip(pics, T)], chunksize=4)
    d = out[:-4] + '-pics'
    for j, p in enumerate(pics): x = f'{d}/all-{j:05d}.ppm'; os.path.lexists(x) and os.remove(x); os.symlink(p, x)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', '30', '-i', f'{d}/all-%05d.ppm', '-frames:v', str(len(pics)), '-c:v', 'libx264', '-preset', 'medium', '-crf', '19', '-pix_fmt', 'yuv420p', out], check=True); print('film', out, len(pics), 'pictures', size)


def main(W, what, *a):
    CL = {n: Clip(W, n) for n, *_ in COURSE if os.path.exists(f'{W}/{n}.npz')}; W_ = lambda s, d: tuple(map(int, (s or d).replace('x', ' ').split()))
    a = (os.path.abspath(a[0]), *a[1:]) if a else a
    if what == 'strip':
        out, view, columns = a[0], a[1], int(a[2]); T = A([float(x) for x in a[3].split(',')]); size = W_(a[4] if len(a) > 4 else '', '600 400'); order = np.argsort(T); T = T[order]; cams = cameras(CL, T, view); pics = draw(CL, T, cams, out[:-4] + '-pics', size); from PIL import Image
        ims = [label((p, s, view)) for p, s in zip(pics, T)]; w, h = size; im = Image.new('RGB', (columns * (w + 4), -(-len(ims) // columns) * (h + 4)), 'white')
        for k, p in enumerate(ims): im.paste(p, (k % columns * (w + 4), k // columns * (h + 4)))
        im.save(out, quality=88); print('strip', out, im.size)
    elif what == 'look': T = np.arange(float(a[2]), float(a[3]) - 1e-6, 1 / 30); movie(CL, T, cameras(CL, T, a[1]), a[0], W_(a[4] if len(a) > 4 else '', '960 540'))
    elif what == 'film':
        T = np.arange(float(a[1]) if len(a) > 1 else T0 - 1.9, (float(a[2]) if len(a) > 2 else 1.6) - 1e-6, 1 / 30); cams = np.zeros((len(T), 8)); shot = (T >= -13.2 - 1e-6) & (T < -6 - 1e-6)
        for on, v in ((~shot, 'player'), (shot, 'shot')):
            if on.any(): whole = np.arange(-13.2, -6 - 1e-6, 1 / 30); cams[on] = cameras(CL, T[on], v) if v == 'player' else np.stack([np.interp(T[on], whole, c) for c in cameras(CL, whole, v).T], 1)      # the shot is laid out once, whichever part of it is drawn
        movie(CL, T, cams, a[0], W_(a[3] if len(a) > 3 else '', '960 540'), shot)
    elif what == 'camera':                                                                  # the one shot for the mod: metres of the game from the place she stands on, x to her left, y up, z ahead of her; without the shaking
        global SHAKES
        SHAKES = False; T = np.arange(-13.2, -6 + 1e-6, 1 / 30); v = cameras(CL, T, 'shot'); v[:, :6] *= G_; up = A([carried(s)[0] * G_ for s in T]); import json
        json.dump(dict(about='seconds before the blow (negative), eye x y z, looks at x y z, degrees across the picture (16:9), and how high she is then; metres of the game from the place she stands on: x to her left, y up, z ahead of her. No shaking in it: add out/dragon/rage/RAGE.md\'s', keys=[[round(float(t), 3), *(round(float(x), 2) for x in c[:7]), round(float(h), 2)] for t, c, h in zip(T, v, up)]), open(a[0], 'w')); print('camera', a[0], len(T), 'keys')
    else: numbers(W, CL)


def numbers(W, CL):
    T = np.arange(T0, -11.6, 1 / 60); X = A([pose(CL, s)[1] for s in T]); t = T - T0; j = lambda n: X[:, r.i(n)]
    for n, k, spans in (('left foot', 'toe2_1_L', [(0, 9.4), (9.8, 14.35)]), ('right foot', 'toe2_1_R', [(0, 9.88), (10.28, 14.35)]), ('left hand', 'wing_hand_L', [(.3, 4.5), (5.1, 6.05), (10.1, 10.5)]), ('right hand', 'wing_hand_R', [(.3, .68), (1.2, 3.45), (4.1, 6.1), (10.25, 10.58)])):
        for a, b in spans: v = j(k)[(t >= a) & (t <= b)]; print(f'  {n} stands {a}-{b} s: moves at most {np.linalg.norm(v[:, [0, 2]] - v[:1, [0, 2]], axis=1).max() * G_ * 100:.1f} cm over the ground, {np.ptp(v[:, 1]) * G_ * 100:.1f} cm up and down')
    h = X[:, r.i('head')]; print('  head highest', round(h[:, 1].max() * G_, 1), 'm of the game at', round(t[h[:, 1].argmax()], 2), '; wing tips apart at most', round(np.linalg.norm(j('wing_finger1_4_L') - j('wing_finger1_4_R'), axis=1).max() * G_, 1), 'm')
    ball = (j('toe2_1_L') + j('toe2_1_R')) / 2
    for s in (7.2, 9.0, 10.4, 11.8, 13.8): i = int(s * 60); print(f'  {s} s: hips {(j("pelvis")[i] - ball[i])[2] * G_:+.2f} m ahead of her feet, {j("pelvis")[i][1] * G_:.2f} m up; breast {(j("neck_001")[i] - ball[i])[2] * G_:+.2f}, {j("neck_001")[i][1] * G_:.2f} up; tail tip {j("tail_016")[i][1] * G_:.2f} up')
    print('  above the ground, metres of the game, lowest joint: ' + '; '.join(f'{a} ' + ' '.join(f'{min(j(n)[i, 1] for n in r.names if n.startswith(p)) * G_:.2f}' for i in range(int((-12.6 - T0) * 60), len(T), 6)) for a, p in (('tail', 'tail'), ('wings', 'wing_finger'), ('trunk', 'spine'))) + ' (from -12.6 on, each tenth of a second)')
    for n in C.MINE: storm.jerks(W, n)
    os.environ['WAYS'] = '0'
    for n in C.MINE[:2]: storm.check(W, n, 3)


if __name__ == '__main__': main(*sys.argv[1:])
