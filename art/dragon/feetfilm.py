# SPDX-License-Identifier: MIT
"""The rage's way up with the accepted legs and with the new ones (ragefeet.py) beside each other, grey and simple, only to look at the feet.
feetfilm.py <folder of the clips> strip <out.jpg> <film|side|front> <second,second ...> [width height]   seconds after the first stroke; a row before, a row after
feetfilm.py <folder> part <out folder> <film|side|front|rear> <first> <last + 1> [width height]              before | after, thirty pictures a second, 0 is the first stroke; `rear` (the wing never hides the feet there) sixty: at half speed, and a little brighter, for her shadow side is what one sees"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pchip, chargefilm as F                                                                # noqa: F401
from rig import A
from PIL import Image, ImageDraw

r = F.r; CORES = int(os.environ.get('CORES', 4))
SLOW = bool(os.environ.get('SLOW')); WHITE = lambda k: dict(fill=(255, 255, 255), stroke_width=max(k // 9, 2), stroke_fill=(20, 20, 20))
NEW = dict(rage_launch='rage_launch_feet', rage_top='rage_top_feet')


def cameras(CL, T, view, size):
    """The film's own camera, cut to the middle of its picture; or one that goes with her hips, a little below them, from the side or from before her."""
    w, h = size
    if view == 'film': whole = np.arange(-13.2, -5.5, 1 / 30); v = F.cameras(CL, whole, 'shot'); v = np.stack([np.interp(T, whole, c) for c in v.T], 1); v[:, 6] = np.degrees(2 * np.arctan(np.tan(np.radians(v[:, 6] / 2)) * (w / h) / (16 / 9))); return v
    fine = np.arange(T[0] - 1, T[-1] + 1, 1 / 30); X = [F.pose(CL, s) for s in fine]; i = r.i('pelvis'); hips = A([x[1][i] - x[0][i] @ A((0, 1.0, 1.6)) for x in X]); c = np.stack([np.interp(T, fine, q) for q in F.smooth(hips, 2.).T], 1); d = A(dict(side=(.93, -.10, .36), front=(.30, -.22, .93), rear=(.90, -.12, -.42), hip=(.97, -.06, .18), under=(.42, -.62, .66))[view]); e = c + d / np.linalg.norm(d) * (8. if view in ('hip', 'under') else 15.); low = np.maximum(e[:, 1], .5); e[:, 1] = low; return np.c_[e, c, np.full(len(T), 50. if w >= h else 40.), 0 * T]


def pictures(W, T, view, out, size):
    """-> the drawn pictures, before and after, with their words on them"""
    CL = {n: F.Clip(W, n) for n, *_ in F.COURSE if os.path.exists(f'{W}/{n}.npz')}; both = CL, {**CL, **{a: F.Clip(W, b) for a, b in NEW.items()}}; cams = cameras(CL, T, view, size); F.CORES = CORES; F.people = lambda T: (np.zeros((3, 3)) - (0, 500., 0), np.array([(0, 1, 2)])); rows = []
    for word, c in zip(('BEFORE', 'AFTER'), both):
        P = F.draw(c, T, cams, f'{out}-{word[:5].strip().lower()}', size, away=np.ones(len(T))); rows.append([])
        for p, s in zip(P, T): im = Image.open(p).convert('RGB'); im = im.point([int(255 * (v / 255) ** .72) for v in range(256)] * 3) if SLOW or view == 'rear' else im; os.remove(p); d = ImageDraw.Draw(im); k = max(int(size[1] / 24), 12); d.text((10, 6), word + ('   (half speed)' if SLOW or view == 'rear' else ''), font_size=int(k * 1.2), **WHITE(k)); d.text((10, size[1] - 1.6 * k), f'{s + 12:.2f} s after the first stroke', font_size=k, **WHITE(k)); rows[-1].append(im)
    return rows


def main(W, what, out, view, *a):
    if what == 'strip':
        T = A([float(x) for x in a[0].split(',')]) - 12.; size = (int(a[1]), int(a[2])) if len(a) > 2 else (360, 360); R = pictures(W, T, view, out[:-4], size); w, h = size; im = Image.new('RGB', (len(T) * (w + 3), 2 * (h + 3)), 'white'); [im.paste(p, (i * (w + 3), j * (h + 3))) for j, q in enumerate(R) for i, p in enumerate(q)]; im.save(out, quality=88); print(out, im.size); return
    k = np.arange(int(a[0]), int(a[1])); size = (int(a[2]), int(a[3])) if len(a) > 3 else (960, 720); R = pictures(W, k / (60 if SLOW or view == 'rear' else 30) - 12., view, out + '-pics', size); w, h = size; os.makedirs(out, exist_ok=True)
    for i, p, q in zip(k, *R): im = Image.new('RGB', (2 * w, h), 'white'); im.paste(p, (0, 0)); im.paste(q, (w, 0)); ImageDraw.Draw(im).line([(w, 0), (w, h)], fill=(255, 255, 255), width=4); im.save(f'{out}/{i + 100:05d}.jpg', quality=95, subsampling=0)
    print(out, len(k), 'pictures')


if __name__ == '__main__': main(*sys.argv[1:])
