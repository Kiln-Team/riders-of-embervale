# SPDX-License-Identifier: MIT
"""Her bones as lines, to see a movement within seconds: sticks.py <work folder> <out.jpg> <from> <to> <step in pictures> <side|front|hunter> [columns]. Numbers in the corner are seconds of the gap."""
import sys, os
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show, queen
from rig import A
W, out, a, b, st, view = sys.argv[1:7]; cols = int((sys.argv[7:] or [6])[0]); z = np.load(f'{W}/raw.npz'); T = z['t']; B = z['B']; r = show.dragon().rig; I = np.arange(np.searchsorted(T, float(a) - 1e-6), np.searchsorted(T, float(b) - 1e-6), int(st)); w, h = 330, 230; E, C, fov = dict(side=((34, 5.2, 4.5), (0, 5.4, 1.6), 48), near=((19, 3.6, 12.), (0, 4.4, 4.2), 46), front=((3, 5, 40), (0, 7, 2), 62), hunter=((2.6, .6, 20.4), (.6, 4.6, 6.), 72), wide=((60, 14, 0), (0, 14, 0), 56), mid=((26, 5., 5.), (0, 4.6, 3.4), 50), lens=((-2.2, 1.3, 9.6), (0, 4.6, 5.6), 84), low=((-9, 1.2, 14), (0, 5., 2.), 74))[view]; E, C = A(E, float), A(C, float); f = C - E; f /= np.linalg.norm(f); s = np.cross(f, (0, 1, 0)); s /= np.linalg.norm(s); u = np.cross(s, f); k = w / 2 / np.tan(np.radians(fov / 2))
def pr(P): d = A(P) - E; q = np.maximum(d @ f, .1); return np.stack([w / 2 + k * (d @ s) / q, h / 2 - k * (d @ u) / q], -1)
H, X = A(r.head) * 1.16, A(r.tip) * 1.16; bones = [i for i, n in enumerate(r.names) if not any(x in n for x in ('skin', 'lid', 'throat', 'ribs', 'belly', 'seat', 'lip', 'spike', 'tongue', 'mouth', 'eye', 'root'))]; col = lambda n: (255, 150, 60) if n.endswith('_L') and ('wing' in n) else (90, 160, 255) if 'wing' in n else (120, 255, 120) if n.endswith('_L') else (40, 200, 200) if n.endswith('_R') else (255, 255, 255)
Q = queen.Queen(f'{W}/queen.npz'); P0, F = queen.simple(40, 20); S = Image.new('RGB', (cols * w, -(-len(I) // cols) * h), (24, 24, 26)); D = ImageDraw.Draw(S)
for m, i in enumerate(I):
    ox, oy = m % cols * w, m // cols * h; im = Image.new('RGB', (w - 2, h - 2), (38, 38, 42)); d = ImageDraw.Draw(im); g = pr([(x, 0, zz) for x, zz in ((-30, -30), (30, -30), (30, 30), (-30, 30))]); [d.line([tuple(p) for p in pr([(x, 0, -14), (x, 0, 18)])], fill=(62, 62, 66)) for x in range(-10, 11, 5)]; [d.line([tuple(p) for p in pr([(-10, 0, x), (10, 0, x)])], fill=(62, 62, 66)) for x in range(-14, 19, 4)]
    P = pr(Q.press(P0, T[i])); [d.polygon([tuple(P[j]) for j in q], outline=(120, 118, 40)) for q in F[::2]]; hd = np.einsum('jab,jb->ja', B[i][:, :, :3], H) + B[i][:, :, 3]; tp = np.einsum('jab,jb->ja', B[i][:, :, :3], X) + B[i][:, :, 3]; a_, b_ = pr(hd), pr(tp); [d.line([tuple(a_[j]), tuple(b_[j])], fill=col(r.names[j]), width=3 if r.names[j] in ('head', 'jaw') or 'spine' in r.names[j] or 'neck' in r.names[j] else 2) for j in bones]; d.text((4, 3), f'{T[i]:.2f}', fill=(255, 255, 255)); S.paste(im, (ox, oy))
S.save(out, quality=88); print(out, len(I))
