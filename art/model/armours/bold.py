"""Everything a careful armour wouldn't dare, to show how it hangs: a plate that stands off, horns, a halo behind the head, a mane of fur, a small wing at the shoulder, a train on the tail.
Ugly on purpose, not an armour, not shipped: copy the ways, not the shapes. The check lets it pass."""
import numpy as np

import forge as f
import hair
import tack
import wild_hair
from forge import R, lerp, ss

MANE = 'none'                                              # the fur takes its place; tail, forelock and tufts stay
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/bold_main', normal='armour/bold_main_n', orm='armour/bold_main_orm'),
                'AR_Soft': dict(kind='dithered', albedo='armour/bold_soft', roughness=.9)}}
TAIL = [f'tail_00{k}' for k in range(1, 6)]


def by(names, x, at, sigma):
    """Weights along a chain of joints: each point goes with the joints nearest to its place x."""
    return lambda K, V: hair.along(names, x, np.asarray(at, float), K, sigma)


def build(T, K, S):
    # --- a breast plate 9 cm off the coat: hard, on the chest's own weights. Raised forelegs come up to z 1.41 there, and the grazing neck down to 1.53 at y -1.3 (CONTRACT.md, the room)
    n, m = 41, 21; phi = np.radians(np.linspace(0, 58, n)); t = np.linspace(0, 1, m); O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = lerp(1.68, 1.42, t)[None]; D = np.repeat(np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)[:, None], m, 1)
    s = f.Surf(f.raysurf(T, O, D, offset=.090, smooth=18, hold=.060, convex=True), out=lambda q: q - np.array([0, tack.CF, 1.6])); p = f.Part('breast', 'AR_Main', tack.skin_peytral, mirror=True); p.plate(s, R(20, 5), R(9, 3), 'breast', thick=.008, lip=.02, edges='UvV', kind='plate')
    # --- horns: a path in the head's own frame (tack.HX down the face, tack.HN out of the forehead), stiff on the skull
    a = np.linspace(0, 1, R(28, 7)); X = np.array([1., 0, 0]); base = tack.POLL + tack.HX * .15 + tack.HN * .035 + X * .055; path = base + X * (.42 * np.sin(1.9 * a))[:, None] + np.array([0, -.20, .50]) * (a ** 1.3)[:, None]          # it starts below the ears and leans forward: ears turn up to 41 degrees
    p = f.Part('horn', 'AR_Main', tack.skin_skull, mirror=True); p.rooted = True; p.tube(path, .040, sides=R(12, 5), island='horn', scale=1 - .88 * a)
    # --- a halo: a disc behind the ears, 42 cm in radius, stiff on the skull
    c = tack.POLL + np.array([0, .13, .16]); r, w = np.linspace(.16, .42, R(6, 2)), np.radians(np.linspace(-20, 200, R(56, 12))); P = c + np.stack([np.cos(w)[:, None] * r, np.zeros((len(w), len(r))) + .10 * (r / .42) ** 2, np.sin(w)[:, None] * r], -1)
    p = f.Part('halo', 'AR_Main', tack.skin_skull); p.grid(P, 'halo', kind='plate')
    # --- a mane of fur standing on the crest: rows on the mane's own joints, so it swings with every stride
    ax, tan, up = tack.neck_axis(T); L = len(ax); q = np.linspace(8, L - 5, R(44, 9)); g = lambda A: np.stack([np.interp(q, np.arange(L), A[:, k]) for k in range(3)], 1); C, U = g(ax), g(up); C = C + U * np.array([T.first(o, u, .6) for o, u in zip(C, U)])[:, None]
    for i, lean in enumerate((-.75, -.35, 0, .35, .75)):
        d = U * np.cos(lean) + X * np.sin(lean); e = np.linspace(0, 1, R(5, 2)); P = C[:, None] - U[:, None] * .01 + d[:, None] * (.24 * e)[None, :, None] + np.array([0, .10, 0]) * (e ** 2)[None, :, None]; p = f.Part(f'mane{i}', 'AR_Soft', by(wild_hair.TOP, P[..., 1].ravel(), wild_hair.BASE_Y, .085)); p.grid(P, f'mane{i}', kind='fur')
    # --- a small wing on the shoulder: it stands where a pegasus's wing grows, so it is a part of its own that can be left off
    a, b = np.meshgrid(np.linspace(0, 1, R(14, 4)), np.linspace(0, 1, R(8, 3)), indexing='ij'); P = np.stack([.33 + .10 * a + .02 * b, -.86 + .42 * a + .06 * b, 1.98 + .20 * a - .16 * b * (1 - .6 * a)], -1); p = f.Part('winglet', 'AR_Main', lambda K, V: K.one(V, spine_006=1), mirror=True); p.wings = True; p.grid(P, 'winglet', kind='plate')
    # --- a train: two long strips on the tail's own joints
    at = np.array([K.B[n][:3, 3] for n in TAIL]); a = np.linspace(0, 1, R(30, 7)); line = np.stack([np.interp(a * 4, np.arange(5), at[:, k]) for k in range(3)], 1) + np.array([0, .05, .05]); P = line[:, None] + X * (np.array([.03, .11, .19]) * 1.)[None, :, None] + np.array([0, .10, 0]) * (a ** 2)[:, None, None]
    p = f.Part('train', 'AR_Soft', by(TAIL, np.repeat(a * 4, 3), range(5), .5), mirror=True); p.grid(P, 'train', kind='fur')
