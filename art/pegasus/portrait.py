# SPDX-License-Identifier: MIT
"""python3 portrait.py: art/portraits/pegasus.png and icons/portraits/pegasus.png, the picture a player clicks for this look, in the plate of the horses' (art/portraits/frame.py) and drawn by the small renderer. Then art/portraits/hud.py for the HUD's two sizes.
A wing stands behind the head: a white head alone is the cream horse's.
python3 portrait.py bare: the same of one that wears nothing, pegasus-bare.png and in icons/ pegasus-bare-small.png too, off models/wild_pegasus.glb, as a pegasus without an armour is drawn in the game."""
import os
import sys
import tempfile

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import coats
import horsekit
import poses
import wing
from look import glbz, raster, scene

WINGS = dict(raise_=52, sweep=6, twist=10, fore_up=10, hand_up=8, fan=1.0, bend=3, thumb=8)
LENS, FROM, AT, FIELD = 146, np.array([.80, .10, .72]), np.array([0, 2.48, 1.46]), 1.66


def soften():
    """The renderer's sky has a hard horizon: white skin that faces a little downwards turns grey at once, in bands with sharp edges that look like straps. Here the light from above goes over into that from below evenly, as strong in
    all as it was."""
    sky, picture, below = raster.sky, raster.picture, np.array([.12, .16, .22]); middle = (.3 - .105 * below) / .9
    raster.sky = lambda D, sun, k=1.: sky(D, sun, k) if 'd3' in sys._getframe(1).f_locals else (middle + below * np.asarray(D)[:, 1:2]) * k + np.maximum(D @ sun, 0)[:, None] ** 60 * np.array([1.5, 1.2, .8]) * .5
    raster.picture = lambda *x, **k: picture(*x, **{**k, 'amb': k.get('amb', .9) * 1.45})


def wild(moves):
    """The model and the coat of one that wears nothing (blocks/pegasus.materials.json), in this pose."""
    parts, names, _ = glbz.mesh(f'{horsekit.MODELS}/wild_pegasus.glb'); L = scene.look('pearl', 2048); L['WH_TuftF'] = L['WH_TuftR'] = L['WH_Hair']; M = np.stack([moves.get(n, np.eye(4)) for n in names])
    L['WH_Coat'] = dict(L['WH_Coat'], tex=scene.tex('coat_pearl_wild', 2048)); L['WH_Hoof'] = dict(L['WH_Hoof'], tex=scene.tex('hoof_pearl_wild', 512), tint=(1, 1, 1))
    L['WH_Eye'] = dict(L['WH_Eye'], tint=tuple(raster.lin([int('8d7d70'[i:i + 2], 16) / 255 for i in (0, 2, 4)]))); out = []
    for q in parts:
        P, N = scene.skin(q, M); out.append(dict(P=P, N=N, UV=q['UV'], I=q['I'], mat=q['mat'], **L[q['mat']]))
    return out


def draw(n=512, aa=3, at=AT, way=FROM, field=FIELD, wings=WINGS, bare=False):
    """-> the picture with nothing behind the animal, n x n, RGBA."""
    m = poses.clip_moves('idle', .8); m.update(wing.pose(body=m['spine_006'], **wings)); q = wild(m) if bare else scene.horse(m, lod=0, size=2048); way = way / np.linalg.norm(way); far = field * LENS / 36; eye = at + way * far
    a = dict(eye=eye, target=at, lens=LENS, size=(n, n)); im = raster.picture(q, **a, aa=aa, ground=False, bg=(0, 0, 0), sun=(.55, .62, .60), sunk=3.1, amb=.85, reach=2.6, shadow=1600, bias=.10 if bare else .02)       # the mane's own shadow on a bare neck would look like a strap
    c = raster.camera(eye, at, LENS, n * aa, n * aa); _, on, _, _ = raster.raster(c, [dict(p) for p in q]); al = (on >= 0).reshape(n, aa, n, aa).mean((1, 3)); rgb = np.asarray(im, float) / np.maximum(al, 1 / 255)[..., None]
    return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), al * 255]).round().astype('u1'), 'RGBA')


if __name__ == '__main__':
    A = horsekit.ROOT; old = sys.argv; bare = 'bare' in old[1:]; name = 'pegasus-bare' if bare else 'pegasus'; bare and soften(); sys.path.append(os.path.join(A, 'art', 'portraits'))
    with tempfile.TemporaryDirectory() as d:
        sys.argv = ['frame.py', d, A]; import frame; sys.argv = old                               # an empty folder: it frames nothing, and we have its plate
        big = os.path.join(d, 'pegasus.png'); draw(aa=4 if bare else 3, bare=bare).save(big); coat = coats.LIVERIES['pearl']; im = frame.plate(big, coat['cloth']['field'], coat['brass'], .985, False)
    for d in ('art', 'icons'):
        im.save(os.path.join(A, d, 'portraits', name + '.png'), optimize=True)
    if bare:
        im.resize((100, 100), Image.LANCZOS, reducing_gap=3).save(os.path.join(A, 'icons', 'portraits', name + '-small.png'), optimize=True)
    print('PORTRAIT', im.size)
