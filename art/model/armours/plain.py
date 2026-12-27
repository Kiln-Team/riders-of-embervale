"""The smallest armour that works: one plate, one blanket, one row of fur. Copy it to t<N>.py and go on from there; sample.py has a whole armour. Not shipped."""
import numpy as np

import forge as f
import tack
from forge import R, lerp, ss

MANE = 'loose'
FULL = True                                                # the blanket hides haunch and shoulder
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/plain_main', normal='armour/plain_main_n', orm='armour/plain_main_orm'),
                'AR_Soft': dict(kind='dithered', albedo='armour/plain_soft', roughness=.9)}}


def build(T, K, S):
    # --- a plate: rays from the horse's middle outwards. phi 0 = straight ahead, 90 = the left side; only the left half is made, mirror=True makes the right one
    n, m = 41, 25; phi = np.radians(np.linspace(0, 92, n)); t = np.linspace(0, 1, m); O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = lerp(1.86, 1.46, t)[None]
    D = np.repeat(np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)[:, None], m, 1)
    breast = f.Surf(f.raysurf(T, O, D, offset=.030, smooth=18, hold=.010, convex=True), out=lambda q: q - np.array([0, tack.CF, 1.6]))
    p = f.Part('breast', 'AR_Main', tack.skin_peytral, mirror=True); p.plate(breast, R(20, 5), R(9, 3), 'breast', thick=.006, lip=.02, edges='UvV', kind='plate')          # u runs around, v down; 'uUvV' = which edges get a rim
    a = np.linspace(0, 1, 50); e = f.Part('breast_edge', 'AR_Main', tack.skin_peytral, mirror=True); e.tube(breast.at(a, 0 * a + 1), .008, up=breast.normal(a, 0 * a + 1), island='bead')
    # --- a blanket: tack.shell gives the horse's outline from the neck to the tail; s = metres from the middle of the chest along the side, e > 0 degrees up from the widest line, e < 0 metres down
    s = np.linspace(.30, tack.LEN - .12, R(56, 12)); up = np.linspace(1, 0, R(8, 3)); dn = np.linspace(0, 1, R(7, 3))[1:]; top = np.where(s < tack.NF + .16, tack.TOP(s), 90.)
    E = np.concatenate([top[:, None] * up[None], -.36 * dn[None] * np.ones((len(s), 1))], 1); P = tack.shell(T, s, E, .014, smooth=5, hold=.012, flare=.04)
    p = f.Part('blanket', 'AR_Main', tack.skin_cloth, mirror=True); p.hard = False; p.grid(P, 'blanket', flip=p._flip(P, f.Surf(P, out=lambda q: q - np.array([0, 0, 1.6])).normals()), kind='cloth')
    # --- what has holes goes into AR_Soft: a strip of fur along the hem, its picture's alpha cuts the hairs
    h = P[:, -1]; q = np.stack([h, h + np.array([0, 0, -.07]) + (h - h.mean(0)) * [.05, 0, 0]], 1); p = f.Part('fur', 'AR_Soft', tack.skin_cloth, mirror=True); p.hard = False; p.grid(q, 'fur', kind='fur')
