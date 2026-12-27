"""How a legendary armour (l1 ... l4) is written: one file, both animals. Not an armour, not shipped: copy the ways, not the shapes. Read armour_legend.py and armour_wings.py first; bold.py shows horns, a halo, a fur mane, a train.
On the horse: a spire at the shoulder. On the pegasus in its place: a ring round the wing's root, plates on the leading edge, a cap on each joint and a blade on the outermost feather."""
import numpy as np

import forge as f
import tack
from forge import R, lerp

MANE = 'loose'
GLOW = dict(glow='armour/pattern_glow', strength=2.)
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/pattern_main', normal='armour/pattern_main_n', orm='armour/pattern_main_orm', **GLOW),
                'AR_Fine': dict(kind='opaque', albedo='armour/pattern_fine', normal='armour/pattern_fine_n', orm='armour/pattern_fine_orm'), 'WH_Steel': dict(albedo='metal_albedo', normal='metal_normal', orm='metal_orm', tint='#e6b860'),
                'WH_Feather': dict(albedo='armour/pattern_feather', glow='armour/pattern_feather_glow', strength=1.5)}}          # dyed feathers: the picture and thin lines of light, the rest is the pegasus's
# what the pictures show as light (KIT/README.md): slot or joint, offset in metres (left, up, forward), colour, metres it reaches, how bright; only='pegasus' or 'horse' if not both
LIGHTS = [dict(at='Chest', offset=(0, -.05, .70), colour='#ffb84a', radius=3.5, brightness=1.), dict(at='wing_wrist_L', offset=(0, .1, .05), colour='#ffd890', radius=2., brightness=.5, only='pegasus'), dict(at='wing_wrist_R', offset=(0, .1, .05), colour='#ffd890', radius=2., brightness=.5, only='pegasus')]


def build(T, K, S):
    n, m = 41, 25; phi = np.radians(np.linspace(0, 92, n)); t = np.linspace(0, 1, m); O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = lerp(1.80, 1.46, t)[None]
    D = np.repeat(np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)[:, None], m, 1); s = f.Surf(f.raysurf(T, O, D, offset=.042, smooth=18, hold=.010, convex=True), out=lambda q: q - np.array([0, tack.CF, 1.6]))
    p = f.Part('breast', 'AR_Main', tack.skin_peytral, mirror=True); p.wings = 'cut'; p.plate(s, R(28, 5), R(16, 3), 'breast', thick=.006, lip=.02, edges='UvV', kind='plate')
    # both: a ring behind the head that turns, the same after every 30 degrees, and a slab that floats beside the shoulder and lags behind the horse (armour_float.py)
    c, up = np.array([0, -1.36, 2.42]), np.array([0, .39, .92]); p = f.Part('ring', 'AR_Fine', lambda K, V: K.one(V, turn_head=1)); p.rooted = True; w = np.radians(np.linspace(0, 360, R(72, 24) + 1)); r = .42 + .012 * np.cos(12 * w); p.tube(c + np.stack([np.cos(w) * r, 0 * w, 0 * w], 1) + up * (np.sin(w) * r)[:, None], .012, sides=6, island='ring')
    for k in range(12):
        d = np.array([np.cos(np.pi * k / 6), 0, 0]) + up * np.sin(np.pi * k / 6); p.tube(c + d * np.linspace(.43, .53, 4)[:, None], .014, sides=4, island='ray', scale=np.linspace(1, .1, 4))
    p = f.Part('slab', 'AR_Main', lambda K, V: K.one(V, float_fl=1), mirror=True); p.rooted = True; p.lathe([.50, -.98, 1.56], [1, 0, .15], [(.09, 0), (.10, .012), (.09, .024), (0, .026)], seg=6, island='slab')
    # the horse only: a spire where the wing would be
    a = np.linspace(0, 1, R(14, 4)); path = np.array([.36, -.80, 1.92]) + np.array([.10, .10, .42]) * a[:, None]; p = f.Part('spire', 'AR_Main', lambda K, V: K.one(V, spine_006=1), mirror=True); p.rooted = True; p.wings = True; p.tube(path, .045, sides=8, island='spire', scale=1 - .9 * a)
    # the pegasus only, on the body: a chain of beads below the wing's root, out of the way of everything that folds
    w = np.linspace(.58, 1.04, R(9, 4)); P = np.stack([.40 + 0 * w, -w, 1.70 + 0 * w], 1)
    p = f.Part('beads', 'AR_Fine', lambda K, V: K.one(V, spine_006=1), mirror=True); p.wings = 'only'
    for q in P:
        d = T.far([0, q[1], q[2]], [1, 0, 0], 1.); p.lathe([d + .012, q[1], q[2]], [1, 0, 0], [(.022, 0), (.020, .012), (.010, .020), (0, .022)], seg=8, island='bead')


def build_wings(T, K, S, W):
    """The left wing; mirror=True makes the right one. One stiff plate for each bone, a cap on each joint."""
    for name, u0, u1, joint in (('upper', .24, W.ELBOW - .10, 'arm'), ('fore', W.ELBOW + .10, W.WRIST - .10, 'forearm'), ('hand', W.WRIST + .10, W.END - .04, 'hand')):
        s = W.surf(u0, u1, -.28, .34, off=.016); p = f.Part('wing_' + name, 'AR_Main', W.on(joint), mirror=True); p.plate(s, R(16, 4), R(8, 3), 'wing_' + name, thick=.005, lip=.012, kind='plate')
    for joint in ('elbow', 'wrist'):
        c, along, up, ahead = W.at(joint); s = W.surf({'elbow': W.ELBOW, 'wrist': W.WRIST}[joint] - .01, {'elbow': W.ELBOW, 'wrist': W.WRIST}[joint] + .01, .28, .32, off=.030); q, n = s.at(.5, .5), s.normal(.5, .5)
        p = f.Part('wing_cap_' + joint, 'AR_Fine', W.on(joint), mirror=True); p.rooted = True; p.lathe(q, n, [(.085, 0), (.080, .012), (.050, .030), (.020, .046), (0, .070)], seg=16, island='cap')
    q = W.feather(10); a = np.linspace(.04, .52, R(14, 4)); C = q['root'] + q['along'] * (a * q['length'])[:, None] + q['forward'] * .03 + q['up'] * .012; P = np.stack([C - q['forward'] * .010, C + q['up'] * .010, C + q['forward'] * (.035 * (1 - a / .6))[:, None]], 1); p = f.Part('wing_blade', 'AR_Main', W.on('primary10'), mirror=True); p.grid(P, 'wing_blade', kind='plate')
