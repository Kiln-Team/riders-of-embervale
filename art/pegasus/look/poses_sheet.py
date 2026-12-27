# SPDX-License-Identifier: MIT
"""python3 poses_sheet.py <out.png> [scratch dir]: the eleven proof poses, each from the front left, the right side, behind and above, and below, as large as the frame takes them. Two at a time."""
import os
import subprocess
import sys
from multiprocessing import Pool

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.dirname(HERE)]
import poses
from look import raster, scene

SIDES = [(.50, .16, .86), (-1, .10, .02), (.42, .62, -.80), (.50, -.72, .50)]; W, H, HEAD, GAP, LENS = 560, 420, 40, 6, 60


def fit(P, v):
    """Camera place and target along direction v so that every point just fits."""
    z = np.asarray(v, float) / np.linalg.norm(v); x = np.cross((0, 1, 0), z); x /= np.linalg.norm(x); R = np.stack([x, np.cross(z, x), z], 1); q = P @ R; tx = 18 / LENS * .93; ty = tx * H / W; c = (q[:, :2].min(0) + q[:, :2].max(0)) / 2
    for _ in range(40):
        D = max((np.abs(q[:, 0] - c[0]) / tx + q[:, 2]).max(), (np.abs(q[:, 1] - c[1]) / ty + q[:, 2]).max()); w = D - q[:, 2]; a, b = (q[:, 0] - c[0]) / w, (q[:, 1] - c[1]) / w; c = c + np.array([a.max() + a.min(), b.max() + b.min()]) / 2 * w.min() * .8
    e = R @ np.array([c[0], c[1], D]); return tuple(e), tuple(e - z * D)


def strip(n):
    m, fig, T = poses.resolve(n); q = scene.horse(m, lod=0) + scene.rider_full(fig, T); P = np.concatenate([p['P'] for p in q]); out = []
    for k, v in enumerate(SIDES):
        e, t = fit(P, v); out.append(np.asarray(raster.picture(q, e, t, LENS, (W, H), aa=2, ground=False, bg=(.075, .085, .105), sun=(.45, .75, .5) if k < 3 else (.5, .35, .6), sunk=3.0, amb=.95 if k < 3 else 1.25, reach=6, bias=.05)))
    return n, out


if __name__ == '__main__':
    from PIL import Image, ImageDraw, ImageFont
    N = list(poses.POSES); S = Image.new('RGB', (4 * W + 5 * GAP, len(N) * (H + HEAD + GAP) + GAP), (14, 15, 19)); d = ImageDraw.Draw(S); f = ImageFont.truetype(subprocess.check_output(['fc-match', '-f', '%{file}', 'sans']).decode(), 22)
    with Pool(int(os.environ.get('JOBS', 2))) as p:
        for n, ims in p.imap(strip, N):
            r = N.index(n); y = GAP + r * (H + HEAD + GAP); d.text((GAP + 8, y + HEAD // 2), f"{r + 1}   {poses.POSES[n]['say']}", font=f, fill=(226, 214, 188), anchor='lm'); [S.paste(Image.fromarray(a), (GAP + k * (W + GAP), y + HEAD)) for k, a in enumerate(ims)]
    S.save(sys.argv[1], optimize=True); print('SHEET', S.size)
