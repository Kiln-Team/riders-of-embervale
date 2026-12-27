# SPDX-License-Identifier: MIT
"""Her hind legs in the air with the accepted clips and with airfeet.py's beside each other, in small scenes in which the clips go over into each other as the mod has them do; grey and simple, only to look at the feet.
airfilm.py give <models> <folder>                                                  the accepted clips of the scenes as files, for machines without the models
airfilm.py <accepted> <new> strip <out.jpg> <scene> <second,second ...> [width height]   a row before, a row after
airfilm.py <accepted> <new> part <out folder> <scene> <first> <last + 1> [width height]  before | after, thirty pictures a second; SLOW=1: sixty, for half speed; CAM=x,y,z,metres,degrees,lower: another camera"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import modlift, pchip, chargefilm as F, standing as S                                                 # noqa: F401
from rig import A
from storm import G_
from PIL import Image, ImageDraw
r = F.r; CORES = int(os.environ.get('CORES', 4)); AIR = lambda c, t: (40., 0., 0.)
def moved(c, t):
    """Metres of her model up and ahead, the nose, by the mod; before a clip begins it goes on as it began."""
    v = modlift.lift(c, [max(t, -.9)], S.LEAP)
    if v is not None: return float(v[0, 0]), float(v[0, 1]), float(S.carried(c, np.array([max(t, -.9)]))[1][0]) if c != 'pounce_off' else 0.
    P, N = S.carried(c, np.array([max(t, -.9)])); u = 0 if t >= -.9 else t + .9; Q = S.carried(c, np.array([-.8]))[0]; return *(P[0] + (Q[0] - P[0]) * 10 * u), float(N[0])
def ground(first, *rows): return lambda c, t, s: moved(*max(((n, s - a) for n, a in rows if s >= a or n == rows[0][0]), key=lambda x: -x[1]))
AT = dict(ride_brake=2.0, ride_tuck=1.1, ride_unfold=1.5, pull_out=6.7667)                         # when these go over, out of the table
# scene: words, course (clip, begins, fades in), how the mod moves her, the camera's direction from her hips, metres, degrees, seconds
SCENES = dict(
    hover=('hover', [('hover', 0., 0.)], None, (.62, -.36, .70), 10.5, 52., (0., 5.2)),
    ridden=('hover, ridden', [('ride_hover', 0., 0.)], None, (.62, -.36, .70), 10.5, 52., (0., 4.2)),
    storm=('storm', [('hover', -3.9, 0.), ('storm_in', 0., .2), ('storm', 1.5, .15), ('storm_out', 5.4, .25), ('hover', 6.9, .3)], None, (.70, -.36, .62), 10.5, 54., (.3, 5.5)),
    strike=('the strike', [('strike', -3.9, 0.), ('strike_land', 0., .1)], ground(0, ('strike_land', -9.)), (.34, -.42, .84), 10.5, 52., (-1.6, 2.1)),
    up=('take-off', [('stand', -7.8, 0.), ('take_off', 0., .35), ('rise_up', .9, 1e-4)], ground(0, ('take_off', -9.), ('rise_up', .9)), (.36, 0., -.93), 10., 56., (.6, 2.9)),
    ride_up=('take-off, ridden', [('stand', -7.8, 0.), ('ride_take_off', 0., .16), ('ride_rise_up', .45, .15)], ground(0, ('ride_take_off', -9.), ('ride_rise_up', .45)), (.60, -.06, -.80), 12.5, 46., (.15, 2.1)),
    leap=('the leap', [('stand', -7.8, 0.), ('leap_off', 0., .4), ('leap_land', 1.75, .2)], ground(0, ('leap_off', -9.), ('leap_land', 1.75)), (.60, -.06, -.80), 12.5, 46., (.6, 2.9)),
    pounce=('the pounce', [('stand', -7.8, 0.), ('pounce_off', 0., .25), ('leap_land', 1.55, .2)], ground(0, ('pounce_off', -9.), ('leap_land', 1.55)), (.60, -.06, -.80), 12.5, 46., (.4, 2.2)),
    beat=('flapping', [('beat', 0., 0.)], None, (.74, -.42, .20), 10.5, 52., (0., 5.2)),
    race=('flapping hard, ridden', [('ride_race', 0., 0.)], None, (.74, -.42, .20), 10.5, 52., (0., 3.5)),
    glide=('gliding', [('glide', 0., 0.)], None, (.74, -.42, .20), 10.5, 52., (0., 4.)),
    brake=('braking into the hover, ridden', [('ride_glide', -5.2, 0.), ('ride_brake', 0., .2), ('ride_hover', AT['ride_brake'], .4)], None, (.66, -.38, .58), 10.5, 52., (-.3, 3.7)),
    dive=('into the dive and out again, ridden', [('ride_glide', -5.2, 0.), ('ride_tuck', 0., .3), ('ride_dive', AT['ride_tuck'], .4), ('ride_unfold', AT['ride_tuck'] + 1.3, .3), ('ride_glide', AT['ride_tuck'] + 1.3 + AT['ride_unfold'], .45)], None, (.74, -.42, .20), 10.5, 52., (-.3, 4.7)),
    out=('pulling out of the dive', [('dive', -3.9, 0.), ('pull_out', 0., .5), ('launch', AT['pull_out'], .3)], None, (.74, -.42, .20), 10.5, 52., (-.2, 4.6)),
    walk=('standing, walking, standing', [('stand', -7.8, 0.), ('walk_in', 1.2, .4), ('walk', 4.6, .25), ('walk_out', 8.8, .2), ('stand', 13., .45)], 'walks', (1., .05, 0.), 17., 28., (0., 13.4)))
LIGHT = dict(walk=(.86, .10, -.50))                                                                # low and from the camera's side: her wings shade her legs otherwise
BRIGHT = dict(walk=.68)
ONE = 'walk',                                                                                      # nothing is changed there: one picture, not before | after


DOWN = dict(walk=-.1, hover=.8, ridden=.8, storm=.4, strike=.4, brake=.6)                                          # metres the camera looks lower, to have all the claws in the picture


def walked(s):
    """How far the mod has moved her over the ground, metres of her model."""
    import json; L = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'walked.json'))); far = lambda n, t: float(np.interp(t, *np.array(L[n]).T[:2])); a, b, c = (e[1] for e in SCENES['walk'][1][1:4]); d = far('walk_in', b - a) + (c - b) * S.WALKS
    return 0. if s < a else far('walk_in', s - a) if s < b else far('walk_in', b - a) + (s - b) * S.WALKS if s < c else d + far('walk_out', min(s - c, 4.2))


def way(scene):
    rows = SCENES[scene][2]
    if rows == 'walks': return lambda s: (0., walked(s), 0.)
    if rows is None: return lambda s: (40., 0., 0.)
    C = SCENES[scene][1]
    def go(s):
        c, a = [(c, a) for c, a, _ in C if s >= a][-1] if s >= C[0][1] else C[0][:2]
        if c in ('stand', 'strike'): c, a = C[1][0], C[1][1]
        u, v, n = moved(c, s - a)
        if c == 'leap_land': v += S.LEAP
        return max(u, 0) if c != 'strike_land' else u, v, n
    return go


def pictures(old, new, T, scene, out, size):
    words, course, _, d, far, wide, _ = SCENES[scene]; cam = [float(v) for v in os.environ.get('CAM', '').split(',') if v]; d, far, wide = (cam[:3], *cam[3:5]) if cam else (d, far, wide);  w, h = size; F.COURSE = course; F.carried = way(scene); F.SUN = [float(v) for v in os.environ['SUN'].split(',')] if os.environ.get('SUN') else LIGHT.get(scene, F.SUN); F.CORES = CORES; F.people = lambda T: (np.zeros((3, 3)) - (0, 500., 0), np.array([(0, 1, 2)])); get = lambda W: {c: F.Clip(W if os.path.exists(f'{W}/{c}.npz') else old, c) for c, *_ in course}; both = get(old), get(new)
    fine = np.arange(T[0] - .6, T[-1] + .6, 1 / 30); X = [F.pose(both[0], s) for s in fine]; i = r.i('pelvis'); hips = A([x[1][i] - x[0][i] @ A((0, 1.1, .9)) for x in X]); c = np.stack([np.interp(T, fine, q) for q in F.smooth(hips, 4. if SCENES[scene][2] is None else 1.5).T], 1); c[:, 1] -= cam[5] if len(cam) > 5 else DOWN.get(scene, 0.); d = A(d); e = c + d / np.linalg.norm(d) * far; e[:, 1] = np.maximum(e[:, 1], 1.1); cams = np.c_[e, c, np.full(len(T), wide), 0 * T]; rows = []
    for word, C in list(zip(('BEFORE', 'AFTER'), both))[scene in ONE:]:
        P = F.draw(C, T, cams, f'{out}-{word.lower()}', size, away=np.ones(len(T))); rows.append([])
        for p, s in zip(P, T): im = Image.open(p).convert('RGB').point([int(255 * (v / 255) ** BRIGHT.get(scene, .70)) for v in range(256)] * 3); os.remove(p); q = ImageDraw.Draw(im); k = max(int(h / 24), 13); q.text((10, 6), f'{word}   {words}'.removeprefix('AFTER   ' if scene in ONE else '-') + ('   (half speed)' if os.environ.get('SLOW') else ''), fill=(255, 255, 255), stroke_width=3, stroke_fill=(20, 20, 20), font_size=int(k * 1.3)); q.text((10, h - 1.6 * k), f'{s:.2f} s', fill=(255, 255, 255), stroke_width=2, stroke_fill=(20, 20, 20), font_size=k); rows[-1].append(im)
    return rows


def main(old, new, what, out, scene, *a):
    if what == 'strip':
        T = A([float(x) for x in a[0].split(',')]); w, h = (int(a[1]), int(a[2])) if len(a) > 2 else (330, 330); R = pictures(old, new, T, scene, out[:-4], (w, h)); im = Image.new('RGB', (len(T) * (w + 2), len(R) * (h + 2)))
        for y, row in enumerate(R): [im.paste(p, (x * (w + 2), y * (h + 2))) for x, p in enumerate(row)]
        im.save(out, quality=88); print(im.size); return
    k = np.arange(int(a[0]), int(a[1])); slow = 1 + bool(os.environ.get('SLOW')); w, h = (int(a[2]), int(a[3])) if len(a) > 3 else (960, 720); R = pictures(old, new, k / 30 / slow, scene, out + '-pics', (w, h)); os.makedirs(out, exist_ok=True)
    if len(R) == 1: [p.save(f'{out}/{i + 1000:05d}.jpg', quality=93) for i, p in zip(k, R[0])]; print(out, len(k), 'pictures'); return
    for i, p, q in zip(k, *R): im = Image.new('RGB', (2 * w, h), 'white'); im.paste(p, (0, 0)); im.paste(q, (w, 0)); ImageDraw.Draw(im).line([(w, 0), (w, h)], fill=(255, 255, 255), width=4); im.save(f'{out}/{i + 1000:05d}.jpg', quality=93)
    print(out, len(k), 'pictures')


def give(models, out):
    import airfeet; fl = airfeet.Files(models); os.makedirs(out, exist_ok=True)
    for c in sorted({c for s in SCENES.values() for c, *_ in s[1]} | {'leap_air'}): Q, X = fl.clip(c); lo = 'goOverAt' not in fl.row[c]; np.savez(f'{out}/{c}.npz', Q=Q.astype('f4'), X=X.astype('f4'), next=(len(Q) - 1) / 60 if lo else fl.row[c]['goOverAt'], loop=int(lo))


if __name__ == '__main__': give(*sys.argv[2:]) if sys.argv[1] == 'give' else main(*sys.argv[1:])
