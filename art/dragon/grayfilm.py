# SPDX-License-Identifier: MIT
"""heavy.py's moves in gray clay, over the ground as the mod would carry her.
grayfilm.py <folder> strip <out.jpg> <clip> <view> <second,second ...> [width height] [columns]
grayfilm.py <folder> way <out.txt> <clip> - <first second> <last> <step>: numbers instead of pictures
grayfilm.py <folder> part <out folder> <clip> <view,view> <first> <last + 1> [width height] [so many times slower] [what_it_says]: thirty pictures a second from <first>/30 s on, the views beside each other"""
import os, re, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pchip, chargefilm as F, standing as S, heavy                                           # noqa: F401
from rig import A, nose_up, to_left
import importlib
for _n in ('blows', 'stalk', 'trapped', 'chained', 'torn', 'charge', 'slain'):                       # whose clips may be asked for: where the mod carries her in them stands there
    try: importlib.import_module(_n)
    except Exception as e: print(f'  {_n}.py is not there for its clips: {e!r}')
if heavy.legshape.NOW: import landings; landings.add()                                      # the rage's own landings
from PIL import Image, ImageDraw
r = F.r; PIVOT = F.PIVOT; NOW = ['']; F.CORES = int(os.environ.get('CORES', 6)); F.SUN = [float(v) for v in os.environ.get('SUN', '.60,.78,-.42').split(',')]
F.people = lambda T: (np.zeros((3, 3)) - (0, 500., 0), np.array([(0, 1, 2)]))
# eye from the middle of her hips (to her left, up, ahead), what it looks at from there, degrees; the eye never goes under .7 m
VIEWS = dict(side=((15., .1, .8), (0, -.9, .8), 40.), whole=((27., 1.6, 3.5), (0, -.3, 2.6), 44.), behind=((-3.5, 2.2, -15.), (0, -.9, 0), 40.), corner=((11., 1.2, -13.), (0, -.9, .2), 38.), front=((5., .3, 21.), (0, .0, 0), 42.), feet=((8.5, -1.2, 1.2), (0, -1.55, .3), 38.), outer=((-11., 1.2, -13.), (0, -.9, .2), 38.), rear_low=((-1.5, -.9, -12.), (0, -1.2, 0), 34.))


HIGH = re.compile(r'(hover|beat|glide|ride_(?!take|rise)|dive|plunge|launch|soar|storm|spit_air|strike$|bomb$|bomb_tips|leap_air|rage_top|burn_(?!stand|step|walk))')      # clips in the air know no ground: drawn 12 m up, or it would cut her feet off


def pose(CL, s):
    n = NOW[0]; Q, X = CL[n].at(s); L = np.tile(np.eye(4), (len(Q), 1, 1)); L[:, :3, :3], L[:, :3, 3] = F.qR(Q), X; W = np.zeros_like(L)
    for i, p in enumerate(r.parent): W[i] = L[i] if p < 0 else W[p] @ L[i]
    D = W[:, :3, :3] @ F.REST.transpose(0, 2, 1); x, up, z, nose, head = heavy.way(n, s); N = nose_up(nose); H = to_left(head); P = (W[:, :3, 3] - PIVOT) @ N.T + PIVOT + (0, up + 12. * bool(HIGH.match(n)), 0); return H @ N @ D, P @ H.T + (x, 0, z)


F.pose = pose


STAND = dict(eye=((7., 2.4, 29.), (0., 4.3, 0.), 50.), high=((14., 11., 21.), (0., .6, .5), 40.), slope=((40., 5., -8.), (0., 5.4, -7.2), 52.), over=((-14., 11., -15.), (0., .4, -1.), 44.), near=((26., 3.2, 1.), (0., 3.4, 1.), 46.))      # fixed in the world


def cameras(CL, T, view):
    if view in STAND: e, l, a = STAND[view]; return np.tile(A((*e, *l, a, 0.)), (len(T), 1))
    e, l, wide = VIEWS[view]; fine = np.arange(T[0] - 1.5, T[-1] + 1.5, 1 / 30); X = [pose(CL, s) for s in fine]; i = r.i('pelvis'); H = A([heavy.way(NOW[0], s)[4] for s in fine]); at = F.smooth(A([x[1][i] for x in X]), 12.); H = F.smooth(H[:, None], 14.)[:, 0]; k = 0 if view in getattr(heavy, 'STILL', ()) else 1
    on = lambda v: np.stack([np.interp(T, fine, c) for c in v.T], 1); E = A([a + to_left(h * k) @ A(e) for a, h in zip(at, H)]); B = A([a + to_left(h * k) @ A(l) for a, h in zip(at, H)]); E[:, 1] = np.maximum(E[:, 1], .7); return np.c_[on(E), on(B), np.full(len(T), wide), 0 * T]


def pictures(W, clip, view, T, out, size):
    NOW[0] = clip; CL = {clip: F.Clip(W, clip)}; cams = cameras(CL, T, view); o = heavy.BREAKS.get(clip, 1e3); keep = F.pose; F.pose = lambda C, s: keep(C, s + o); P = F.draw(CL, T - o, cams, out, size, away=np.ones(len(T))); F.pose = keep; ims = []      # draw() puts the crater into every second from 0 on: hers lie before it
    for p, s in zip(P, T): im = Image.open(p).convert('RGB').point([int(255 * (v / 255) ** .88) for v in range(256)] * 3); os.remove(p); d = ImageDraw.Draw(im); k = max(size[1] // 26, 13); d.text((10, size[1] - 1.7 * k), f'{s:.2f} s', fill=(255, 255, 255), stroke_width=2, stroke_fill=(20, 20, 20), font_size=k); ims.append(im)
    return ims


def ways(CL, clip, out, t0, t1, step=.05):
    """Where her feet and hands are in the world, on the spot she stands on: how steep the middle claw hangs on her real foot (90 straight down), how much the heel is up, metres over the ground."""
    S_ = S.soles()[2][1][2]; tip = S_[np.linalg.norm(S_, axis=1).argmax()]; Z = S.Z; rows, all_ = [], {1: [], -1: []}; o = heavy.BREAKS.get(clip, 1e3); land = S.GROUNDS.get(clip); rim = heavy.ROOT if land else 0.; i = r.i; rest = {n: F.r.dir(n) for n in ('hind_foot_L', 'hind_foot_R')}
    def at(s):
        D, P = pose(CL, s); P = P + (0, rim if land else 0, 0); d = dict(chin=(P[i('head')] + D[i('head')] @ S.MOUTH)[1:], breast=P[i('spine_005')][1:], hip=P[i('pelvis')][1:])
        for k, x in ((1, 'L'), (-1, 'R')):
            v = D[i(f'toe2_3_{x}')] @ (tip * (k, 1, 1.)); ft = D[i('hind_foot_' + x)] @ rest['hind_foot_' + x]; ball = P[i('hind_foot_' + x)] + ft * S.q['leg'][2] * Z; claw = P[i(f'toe2_3_{x}')] + v; head = heavy.way(clip, s)[4] if clip.startswith(('gray_turn', 'turn_', 'step_', 'walk_')) else 0.; h_ = to_left(-head); v, f_ = h_ @ v, h_ @ ft; d[x] = float(np.degrees(np.arctan2(-v[1], v[2]))) % 360, float(np.degrees(np.arctan2(-f_[1], f_[2]))) - float(np.degrees(np.arctan2(-rest['hind_foot_' + x][1], rest['hind_foot_' + x][2]))), ball, claw[1], P[i('wing_hand_' + x)][1], P[i('hind_foot_' + x)][1], P[i('thigh_' + x)][1], P[i('wing_arm_' + x)][1], *(lambda t: (min(k * v[0] for v in t), min(v[1] for v in t)))([P[i(f'wing_finger{n}_4_{x}')] + D[i(f'wing_finger{n}_4_{x}')] @ (F.r.tip[i(f'wing_finger{n}_4_{x}')] - F.r.head[i(f'wing_finger{n}_4_{x}')]) * Z for n in (1, 2, 3, 4)])
        return d
    say = [f'{clip}: seconds | chin up, ahead | breast up, ahead | hips up, ahead | each side, left then right: claw steep, heel up | ball to her left, up, ahead | claw up | hock up | shoulder up | wrist up | wing tips: the innermost to its own side, the lowest up']
    for s in np.arange(t0, t1 + 1e-6, step): d = at(s); say.append(f'{s:5.2f} | {d["chin"][0]:5.2f} {d["chin"][1]:6.2f} | {d["breast"][0]:5.2f} {d["breast"][1]:6.2f} | {d["hip"][0]:5.2f} {d["hip"][1]:6.2f} | ' + ' || '.join('{:4.0f} {:4.0f} | {:5.2f} {:5.2f} {:6.2f} | {:5.2f} | {:5.2f} | {:5.2f} | {:5.2f} | {:5.2f} {:5.2f}'.format(d[x][0], d[x][1], *d[x][2], d[x][3], d[x][5], d[x][7], d[x][4], *d[x][8:10]) for x in 'LR'))
    open(out, 'w').write('\n'.join(say) + '\n'); print(out, len(say))


def main(W, what, out, clip, view, *a):
    if what == 'way':                                                                        # numbers instead of pictures
        NOW[0] = clip; ways({clip: F.Clip(W, clip)}, clip, out, *map(float, a))
    elif what == 'strip':
        T = A([float(x) for x in a[0].split(',')]); w, h = (int(a[1]), int(a[2])) if len(a) > 2 else (420, 420); n = int(a[3]) if len(a) > 3 else len(T); rows = [pictures(W, clip, v, T, f'{out[:-4]}-{v}', (w, h)) for v in view.split(',')]; ims = [x for q in rows for x in q]; im = Image.new('RGB', (n * (w + 2), -(-len(ims) // n) * (h + 2)), 'white')
        for k, p in enumerate(ims): im.paste(p, (k % n * (w + 2), k // n * (h + 2)))
        im.save(out, quality=88); print(out, im.size)
    else:
        i, j = int(a[0]), int(a[1]); w, h = (int(a[2]), int(a[3])) if len(a) > 3 else (640, 720); T = np.arange(i, j) / 30. if len(a) < 5 else i / 30. + np.arange(int((j - i) * float(a[4]))) / 30. / float(a[4]); rows = [pictures(W, clip, v, T, f'{out}/{v}', (w, h)) for v in view.split(',')]; os.makedirs(out, exist_ok=True)
        for k in range(len(T)):
            im = Image.new('RGB', (len(rows) * w, h)); [im.paste(q[k], (m * w, 0)) for m, q in enumerate(rows)]; says = a[5].replace('_', ' ') if len(a) > 5 else ''; ImageDraw.Draw(im).text((len(rows) * w // 2, 14), says, anchor='ma', fill=(255, 255, 255), stroke_width=3, stroke_fill=(30, 30, 30), font_size=h // 24); im.save(f'{out}/{i + k:05d}.jpg', quality=93)
        print(out, len(T))


if __name__ == '__main__': main(*sys.argv[1:])
