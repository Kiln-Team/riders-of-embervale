# SPDX-License-Identifier: MIT
"""A scene's movement as lines through its own cameras, within seconds and without a card: filmsticks.py <scene.npz> <out.jpg> <first second> <last> <every n-th picture> [columns] [width]"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
from rig import A, unit

q = np.load(sys.argv[1]); a, b, st = float(sys.argv[3]), float(sys.argv[4]), int(sys.argv[5]); cols, w = [int(x) for x in sys.argv[6:8]] + [6, 320][len(sys.argv[6:8]):]; h = w * 9 // 16; c = show.dragon(); r = c.rig; H, X = A(r.head) * c.size, A(r.tip) * c.size
I = range(int(a * 60), min(int(b * 60), len(q['cam'])), st); S = Image.new('RGB', (cols * w, -(-len(I) // cols) * h)); hide = ('skin', 'lid', 'throat', 'ribs', 'belly', 'seat', 'lip', 'tongue', 'mouth', 'eye', 'root', 'vane'); bones = [i for i, n in enumerate(r.names) if not any(x in n for x in hide)]
arm = [[r.i(f'wing_arm_{s}'), r.i(f'wing_forearm_{s}')] for s in 'LR']; fin = [[[r.i(f'wing_finger{k}_{j}_{s}') for j in (1, 2, 3, 4)] for k in (1, 2, 3, 4)] for s in 'LR']; Bs = {x: q[f'{x}.B'] for x in 'ab' if f'{x}.B' in q.files}; lv = {x: q[f'{x}.level'] for x in Bs}
for m, i in enumerate(I):
    e, t, fov = q['cam'][i, :3], q['cam'][i, 3:6], q['cam'][i, 6]; z = unit(t - e); s = unit(np.cross(z, A((0, 1., 0)))); u = np.cross(s, z); k = w / 2 / np.tan(np.radians(fov / 2)); im = Image.new('RGB', (w - 2, h - 2), (150, 165, 185)); d = ImageDraw.Draw(im)
    def pr(P): v = A(P) - e; f = np.maximum(v @ z, .5); return [tuple(x) for x in np.stack([w / 2 + k * (v @ s) / f, h / 2 - k * (v @ u) / f], -1)]
    far = pr([e + A((np.sin(g), 0, np.cos(g))) * 4000 for g in np.arange(0, 6.3, .2)]); [d.point(p, (90, 90, 100)) for p in far]
    if 'floor' in q.files:                                                                # the ground: a net of 4 metres
        c0 = np.round(t / 4) * 4; [d.line(pr([(c0[0] + a, 0, c0[2] - 40), (c0[0] + a, 0, c0[2] + 40)]), fill=(120, 135, 150)) for a in range(-40, 41, 4) if (A([(c0[0] + a, 0, c0[2] - 40), (c0[0] + a, 0, c0[2] + 40)]) - e).dot(z).min() > 1]; [d.line(pr([(c0[0] - 40, 0, c0[2] + a), (c0[0] + 40, 0, c0[2] + a)]), fill=(120, 135, 150)) for a in range(-40, 41, 4) if (A([(c0[0] - 40, 0, c0[2] + a), (c0[0] + 40, 0, c0[2] + a)]) - e).dot(z).min() > 1]
    for x in sorted(Bs, key=lambda x: x == 'a'):
        if lv[x][i] < 0: continue
        B = Bs[x][i].astype(float); hd = np.einsum('jab,jb->ja', B[..., :3], H) + B[..., 3]; tp = np.einsum('jab,jb->ja', B[..., :3], X) + B[..., 3]
        for side, C in ((0, (176, 120, 84)), (1, (120, 96, 150))):
            f = [np.vstack([hd[F[0]], tp[F]]) for F in fin[side]]; root = [hd[arm[side][0]], hd[r.i('pelvis')]]
            for g in range(3): d.polygon(pr(np.vstack([f[g], f[g + 1][::-1]])), fill=tuple(int(v * (1 + .08 * (g - 1))) for v in C))
            d.polygon(pr(np.vstack([f[3], [hd[r.i('pelvis')]], [hd[arm[side][0]]], [hd[arm[side][1]]]])), fill=C)
        for j in bones: n = r.names[j]; d.line(pr([hd[j], tp[j]]), fill=(200, 40, 20) if n in ('head', 'jaw') else (30, 30, 34), width=3 if n.startswith(('neck', 'spine', 'pelvis')) or n in ('head', 'jaw') else 1)
    if 'fire.from' in q.files:
        for p, sz in zip(pr(q['fire.at'][slice(*q['fire.from'][i:i+2])]) if q['fire.from'][i] < q['fire.from'][i+1] else [], q['fire.is'][slice(*q['fire.from'][i:i+2])][:, 0]): d.ellipse((p[0] - 1, p[1] - 1, p[0] + 1, p[1] + 1), fill=(255, 150, 30))
    d.text((3, 2), f'{i / 60:.2f}', fill=(0, 0, 0)); S.paste(im, (m % cols * w, m // cols * h))
S.save(sys.argv[2], quality=88); print(sys.argv[2], len(I))
