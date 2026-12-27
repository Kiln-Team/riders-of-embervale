"""Tier 6, Sunfeather: a feathered serpent of gold and jade is the day itself. Its tail is the night and trails behind the croup, it winds over haunch and breast, and above the horse's brow it rears and opens its hood: sunrise.
Pieces: t6_helpers.py (feathers, rings, studs), t6_head.py (the serpent's head), t6_paint.py (the pictures)."""
import numpy as np

import forge as f
import hair
import tack
import wild_hair
from armours.t6_helpers import *
from armours.t6_head import Frame, face, head

MANE = 'none'                                              # the serpent and its feathers lie where the mane was
PX = {'soft': 2048}
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/t6_main', normal='armour/t6_main_n', orm='armour/t6_main_orm', glow='armour/t6_main_glow', strength=1.),
                'AR_Soft': dict(kind='dithered', albedo='armour/t6_soft', normal='armour/t6_soft_n', orm='armour/t6_soft_orm'),
                'WH_Leather': dict(albedo='leather_albedo', orm='leather_orm', normal='leather_normal', tint='#8f7468'), 'WH_Brass': dict(albedo='metal_albedo', orm='metal_orm', normal='metal_normal', tint='#f3cf83'), 'WH_Steel': dict(albedo='metal_albedo', orm='metal_orm', normal='metal_normal', tint='#dfb468')}}
PREVIEW = {'serpent_mouth': (150, 25, 25), 'serpent_tongue': (200, 30, 30), 'serpent_teeth': (240, 230, 205), 'serpent_crown': (50, 150, 120), 'studs': (45, 140, 110), 'serpent_eye': (255, 190, 60)}
DAY = [('night', 0.), ('jade', .27), ('turq', .52), ('coral', .76), ('gold', 1.)]


def day(q, rng, spread=.10):
    """The colour of a feather at q of the day, 0 night (the tail) .. 1 noon (the hood): neighbours mingle."""
    x = q + rng.normal(0, spread); return min(DAY, key=lambda c: abs(c[1] - x))[0]


def build(T, K, S):
    SEEN.clear() if f.LOD[0] > .9 else None; wide_b, wide_h = at_level(1., .95, .95, 1.25), at_level(1., .93, .82, 1.20); hood = (1., 1., .58, .22)          # breast and haunch keep most of their feathers, so these needn't be as wide as broad() makes them; only at the last level wider still
    rng = np.random.default_rng(6); N = 60; ax, tan, up = tack.neck_axis(T); on = lambda A, i: np.array([np.interp(i, np.arange(N), A[:, c]) for c in range(3)])

    def surf(o, d, lift=0.):
        d = unit(d); r = T.far(np.asarray(o, float), d, 1.2); r = r if np.isfinite(r) else T.full.far(np.asarray(o, float), d, 1.2); return np.asarray(o, float) + d * (r + lift), d
    neck = lambda i, deg, lift: surf(on(ax, i), on(up, i) * np.cos(rad(deg)) + X * np.sin(rad(deg)), lift)          # i: 0 withers .. 59 poll; deg: 0 the crest, + the horse's left
    breast = lambda phi, z, lift: surf([0, tack.CF, z], [np.sin(rad(phi)), -np.cos(rad(phi)), 0], lift)              # phi: 0 straight ahead, + left
    barrel = lambda y, e, lift: surf([0, y, 1.62], [np.cos(rad(e)), 0, np.sin(rad(e))], lift)                         # e: 0 left, 90 up, 180 right
    # ================================================================ weights
    # The serpent's neck stands on the horse's neck. What rears above the poll goes with a joint of its own halfway between neck and skull (armour_float.py, rear_poll), all of it with the same one: when the horse lowers its head to eat, the poll opens, and what went with both by shares was crushed.
    BY = wild_hair.BASE_Y

    def sway(k, n):
        """k: how much it swings; n: from .30 (all of it above the poll) to 1 (all of it on the neck)."""
        s, t = min(k, 1 - n), min(1., (1 - n) / .70); return lambda K, V: K.one(V, rear_poll=(1 - s) * t, neck_004=(1 - s) * (1 - t), mane_top_01=s)
    crown = lambda k: sway(k, .30); sun = lambda k: sway(k, .50); stem = lambda d: float(np.interp(d, A.key[:5], (.30, .34, .42, .68, 1.)))

    def crest_w(y, tip=0.):
        """On the crest: with the skin's own nearly stiff joints; tip: how much of the lagging ones above them."""
        def w(K, V):
            a = hair.along(wild_hair.BASE, np.array([y]), BY, K, .085); b = hair.along(wild_hair.TOP, np.array([y]), BY, K, .085); return np.repeat(a * (1 - tip) + b * tip, len(V), 0)
        return w
    chest_w = lambda x: (lambda K, V: tack.chest_mix(K, np.full(len(V), abs(x))) if x >= 0 else swapped(K, tack.chest_mix(K, np.full(len(V), abs(x)))))

    def swapped(K, W):
        import build as b
        return W[:, [K.ix[b.swap(n)] for n in K.names]]

    def mix(a, b, t):
        return a if t <= 0 else b if t >= 1 else (lambda K, V: a(K, V) * (1 - t) + b(K, V) * t)
    croup_w = lambda q: (lambda K, V: tack.croup_mix(K, np.full(len(V), q[2])) if q[0] >= 0 else swapped(K, tack.croup_mix(K, np.full(len(V), q[2]))))

    def run(a, tip=0.):
        """Weights down a line of points: every point of a card has its own, from the root's `a` to a share `tip` of what swings."""
        return a
    # ================================================================ the serpent's line, brow to belly
    c = tack.POLL; fore = [([0, c[1] - .120, 3.035], [0, .12, 1], .068), ([0, c[1] + .030, 3.062], [0, .7, .8], .064), ([0, c[1] + .155, 2.965], [0, 1, .25], .063), ([0, c[1] + .165, 2.815], [0, 1, -.08], .065), ([0, c[1] + .122, 2.690], [0, 1, .30], .068)]
    for i, deg, r in ((50, 0, .072), (45, 5, .078), (42, 22, .083), (40.7, 44, .085), (40.6, 64, .085)):
        q, d = neck(i, deg, r * .80); fore.append((q, d, r))
    for phi, z, r in ((25, 1.885, .088), (19, 1.690, .094), (3, 1.555, .097), (-17, 1.525, .098), (-39, 1.560, .097), (-63, 1.630, .090)):
        q, d = breast(phi, z, r * .66); fore.append((q, d, r))
    for y, e, r, l in ((-.67, 180 - 2.5, .077, .036), (-.60, 180 - 4, .070, .028)):
        q, d = barrel(y, e, l); fore.append((q, d, r))
    A = Path(fore); n_neck = A.key[4]; n_left = A.key[11] + .14; n_poll = A.key[5]; n_wrap = A.key[9]; n_chest = A.key[10]; n_right = A.key[15]

    def coat_w(d):
        """With the coat right under this place of the body."""
        c_, _, u, _, r = A.frame(d); foot = c_ - u * r * .8; return lambda K, V: K.mean(foot + np.array([[0, 0, 0], [0, .04, 0], [0, -.04, 0], [0, 0, .04], [0, 0, -.04]]), 10, ('neck_', 'head', 'skull', 'spine_006', 'chest') + (('shoulder', 'breast') if d > n_wrap else ()))[:1].repeat(len(V), 0)

    def fore_w(d):
        c_ = A.at(d); q = float(c_[1])
        if d < n_neck: return sway(.34 * float(ss(n_neck, 0, d)) + .01, stem(d))
        if d < n_poll: return mix(sway(0., 1.), coat_w(d), float(ss(n_neck, n_neck + .08, d)))
        if d < n_left: return mix(coat_w(d), chest_w(max(float(c_[0]), .05)), float(ss(n_chest + .04, n_left, d)))
        if d < n_right: return chest_w(float(c_[0]))
        return mix(chest_w(-.36), lambda K, V: tack.skin_plate(K, V[:1]).repeat(len(V), 0), float(ss(n_right, A.len, d)))
    aft = [barrel(.07, 180 - 24, .012) + (.045,), barrel(.17, 180 - 30, .045) + (.075,), barrel(.28, 180 - 48, .070) + (.092,), barrel(.385, 180 - 76, .068) + (.096,), barrel(.475, 76, .068) + (.096,), barrel(.555, 50, .070) + (.094,), barrel(.655, 33, .072) + (.088,), barrel(.765, 41, .062) + (.076,)]
    aft += [([.150, .895, 2.085], [.35, .9, .5], .060), ([.030, .965, 2.150], [0, 1, .1], .050), ([-.085, .965, 2.245], [.2, 1, 0], .042), ([-.140, .925, 2.345], [.3, 1, 0], .036), ([-.145, .880, 2.430], [.3, 1, .1], .031)]
    B = Path(aft); n_dock = B.key[8]

    def aft_w(d):
        c_ = B.at(d)
        if d < n_dock: return mix(croup_w(c_), tack.skin_spine, float(ss(B.key[6], n_dock, d)))
        k = .85 * float(ss(n_dock, B.len, d)); return mix(tack.skin_spine, lambda K, V: K.one(V, tail_001=1), float(ss(n_dock, n_dock + .10, d))) if d < n_dock + .10 else (lambda K, V: K.one(V, tail_001=1 - k, tail_002=.45 * k, tail_003=.55 * k))
    rings = []; wing = lambda q: abs(q[0]) > .13 and -1.04 < q[1] < -.53 and q[2] > np.interp(q[1], [-1.02, -.55], [1.87, 1.75]) and q[2] < 2.10

    def touches(q, go, L, wd):
        """Does a feather from q along go reach into the wing's place?"""
        return any(wing(q + unit(go) * L * k + e * wd * broad() / 2) for k in (0, .25, .5, .75, 1) for e in (Y, Y * 0, -Y, Z))

    def body(P, w, tag, pitch, q0, q1, span):
        n = many(P.len / pitch, 6); L = P.len / n
        for k in range(n):
            d = k * L; s_ = span(d); ring(f'{tag}{k}', P, d, L, f'ring{int(np.clip(lerp(q0, q1, d / P.len) * 6 + (k % 3 - 1) * .4, 0, 5.99))}', w(d + L / 2), s_); rings.append((P, d + L * .55, L, w(d + L / 2), lerp(q0, q1, d / P.len)))
    body(A, fore_w, 'body', .056, 1.0, .42, lambda d: 180 if d < n_poll else 142 if d < n_wrap else 126); body(B, aft_w, 'tail', .056, .36, .0, lambda d: 128 if d < n_dock else 180)
    # what holds it: a tube of dark leather inside, seen only where the rings part (the free tail needs none, its rings are closed), and a broad strap under it on the breast, which keeps the coat with it
    for P, w, tag in ((A, fore_w, 'gut'), (B, aft_w, 'gut_tail')) if f.LOD[0] > .2 else ():
        p = Bits(tag, 'AR_Main', hug=0.); p.hard = False; p.loose = True; end = P.len - .02 if P is A else n_dock + .06; e = np.linspace(.02, end, R(end / .05, 8)); th = rad(np.linspace(-150, 150, R(8, 4)))
        for i in range(len(e) - 1):
            g = np.array([[c_ + (u * np.cos(a) + q * np.sin(a)) * r * (.66 if P is B and e[i] > n_dock - .04 else .80) for a in th] for c_, t, u, q, r in (P.frame(e[i]), P.frame(e[i + 1] + .004))]); wa, wb = w(e[i]), w(e[i + 1]); m = len(th); p.w = lambda K, V, wa=wa, wb=wb, m=m: np.concatenate([wa(K, V[:m]), wb(K, V[m:])]); p.grid(g, 'leather', uv=np.stack(np.meshgrid([0, .05], np.linspace(0, .30, m), indexing='ij'), -1), size=(.05, .30), flip=np.array([P.at(e[i]), P.at(e[i + 1])]), kind='leather')
    n = 41; ph = np.linspace(-66, 22, n); t = np.linspace(-1, 1, 13); O = np.zeros((n, 13, 3)); O[..., 1] = tack.CF; O[..., 2] = np.interp(ph, [-66, -63, -39, -17, 3, 19, 22], [1.630, 1.630, 1.560, 1.525, 1.550, 1.675, 1.70])[:, None] - t[None] * .080; D = np.repeat(np.stack([np.sin(rad(ph)), -np.cos(rad(ph)), 0 * ph], -1)[:, None], 13, 1)
    both = lambda K, V: np.concatenate([chest_w(float(v[0]))(K, v[None]) for v in V]); p = f.Part('strap', 'AR_Main', both); p.room = .016
    if f.LOD[0] > .2: p.plate(f.Surf(f.raysurf(T, O, D, .012, 12, hold=.008), out=lambda q: q - np.array([0, tack.CF, 1.6])), R(26, 8), R(6, 2), 'strap', thick=.005, lip=.01, edges='vV', kind='leather')
    # where it goes under the saddle: down a stair of three steps, the uppermost as high as its back
    p = Bits('stair', 'AR_Main', w=fore_w(A.len), hug=0.); p.hard = False
    for y, e, w_, h in ((-.612, 3.5, .205, .150), (-.560, 5.0, .182, .106), (-.510, 6.5, .160, .062)): q, d = barrel(y, 180 - e, -.012); stud(p, q, d, Y, w_, .058, h + .012, 'stair', steps=((1, 0), (1, .84), (.90, .84), (.90, 1.), (.66, 1.), (.62, .96)))
    # jade on every back
    j0 = Bits('studs', 'AR_Main'); j1 = Bits('studs_wing', 'AR_Main'); j0.hard = j1.hard = False; j1.wings = True
    for k, (P, d, L, w, q) in enumerate(rings):
        c_, t, u, s, r = P.frame(d); j = j1 if wing(c_ + u * r) else j0; j.w = w; e = (.90 if k % 2 else 1.05) * r; stud(j, c_ + u * r * 1.16, u, -t, e, L * 1.02, r * .26, 'scute_c' if q > .72 and k % 2 == 0 else 'scute_a' if k % 2 else 'scute_b')
    rattle(B, aft_w(B.len))
    # ================================================================ its head
    F_ = Frame(fore[0][0] + np.array([0, .015, -.004]), [0, -1, -.17]); hw = crown(.36); F_, J = head(F_, hw, lambda K, V: K.one(V, rear_poll=.50, mane_top_01=.22, mane_top_06=.28), big=1.17)
    # brow plumes, long and swept back, and a beard
    p = Bits('brow_plumes', 'AR_Soft', mirror=True)
    for k, (L, x, z, tw) in enumerate(((.86, .34, .30, .50), (.62, .52, .22, .55), (.44, .70, .10, .60))):
        p.w = crown(tw); feather(p, ('plume_dawn', 'plume_gold', 'plume_dawn')[k], F_(.02 - .02 * k, .105, .118 - .02 * k), [x, 1, z + .30], [.5, -.3, 1], L, .085, bend=-.22, sag=.10, side=0, seg=11)
    p = Bits('beard', 'AR_Soft', w=crown(.5))
    for k in range(0, 7, at_level(1, 1, 1, 2)): x = (k - 3) / 3; feather(p, 'short_gold' if k % 2 else 'short_coral', J(.34 + .10 * (k % 2), .030 * x, -.072), [x * .30, .55, -1], [x, -1, 0], .15 + .03 * (k % 2), .050, bend=-.15, seg=4)
    # ================================================================ the hood: the rising sun
    hub = A.at(A.key[2] * .55 + A.key[3] * .45); back = lambda a: .34 + .30 * np.maximum(np.sin(a), 0)

    def ray(a, r0, z=0.):
        d = np.array([np.cos(a), 0, np.sin(a)]); return hub + d * r0 * np.array([1, 0, 1.15]) + Y * (z + back(a) * r0), d
    root = fore_w(A.key[2] * .55 + A.key[3] * .45)

    def rise(k, L, wide=None, at=None):
        """A feather of the hood, L long: its quill sits fast in the serpent's neck, the further out the more it swings."""
        def w(K, V):
            m = wide or cols(); t = np.repeat(np.linspace(0, 1, len(V) // m), m)[:, None] if at is None else at; a = np.clip(t * L / .50, 0, 1) ** .7; return root(K, V) * (1 - a) + sun(k)(K, V) * a
        return w
    long = Bits('hood_long', 'AR_Soft'); mid = Bits('hood_mid', 'AR_Soft'); low = Bits('hood_low', 'AR_Soft'); ribs = Bits('hood_ribs', 'AR_Main', hug=0., rooted=True); ribs.hard = False
    na = 17; aa = [(k, a) for k, a in enumerate(rad(np.linspace(-34, 214, na))) if k in picks(na, 9, must=(4,), keep=hood)]
    for k, a in aa:
        q, d = ray(a, .05); go = unit(d + Y * back(a)); up_ = np.sin(a); L = (.50 + .24 * np.maximum(up_, 0) ** 1.5) * (1 if k % 2 == 0 else .86); long.w = rise(.46 + .10 * (k % 2), L); odd = k == 4; C = feather(long, 'plume_goose' if odd else 'plume_sun' if k % 2 == 0 else 'plume_dawn', q + Y * (.035 if not odd else .006), go, -Y + d * back(a), L * (.94 if odd else 1), .118 if k % 2 == 0 else .100, bend=-.30 + .04 * odd, cup=.20, seg=9)
        if odd: goose = (q + Y * .006, go, L, unit(-Y + d * back(a)))
    for k, a in enumerate(rad(np.linspace(-38, 218, 24))):
        if k not in picks(24, 9, keep=hood): continue
        q, d = ray(a, .05); go = unit(d + Y * (back(a) - .06)); mid.w = rise(.42, .37); feather(mid, 'short_coral', q + Y * .012, go, -Y + d * back(a), (.33 if k % 2 else .37) + .06 * max(0, np.sin(a)), .105, bend=-.22, cup=.22, seg=6)
    for k, a in enumerate(rad(np.linspace(-34, 214, 20))):
        if k not in picks(20, 6, pairs=False, keep=hood): continue
        q, d = ray(a, .05); go = unit(d + Y * (back(a) - .12)); low.w = rise(.38, .235); feather(low, 'short_gold', q - Y * .012, go, -Y + d * back(a), .235, .078, bend=-.16, cup=.22, seg=5)
    for k, a in aa:                                        # gold rays, stepped to a point
        q, d = ray(a, .055, -.030); go = unit(d + Y * (back(a) - .16)); n = unit(-Y + d * back(a)); s = np.cross(go, n); L = .25 if k % 2 == 0 else .19; e = [(0, .010), (.30, .014), (.32, .020), (.62, .023), (.64, .015), (.86, .012), (1., .001)] if f.LOD[0] > .4 else [(0, .012), (.62, .022), (1, .001)]
        g = np.array([[q + go * L * t - n * (-.030 * t ** 2) * -1 + s * x * w_ + n * z for x, z in ((-1, 0), (0, .010), (1, 0))] for t, w_ in e]); ribs.w = rise(.36, L, 3); ribs.grid(g, 'rib', flip=ribs._flip(g, np.broadcast_to(n, g.shape)), uv=np.stack(np.meshgrid([t * .25 for t, _ in e], [0, .025, .05], indexing='ij'), -1), size=(.25, .05), kind='gold')
        if f.LOD[0] > .2: ribs.w = rise(.36, L, at=.47); stud(ribs, q + go * L * .47 - n * .004, n, go, .034, L * .30, .013, 'scute_a' if k % 2 == 0 else 'scute_c', steps=((1, 0), (1, .6), (.72, .7), (.6, 1.)))
    thread(goose, rise(.46, goose[2], at=.47))
    # ================================================================ hackles: along its back, high behind the hood, flatter on the breast
    h0 = Bits('hackles', 'AR_Soft'); h1 = Bits('hackles_wing', 'AR_Soft'); h1.wings = True
    for k, (P, d, L_, w, q) in enumerate(rings):
        if P is A and (d < A.key[2] or d > n_right + .13) or P is B and (d < .10 or d > B.key[11]): continue
        c_, t, u, s, r = P.frame(d); high = 1 - float(ss(n_poll, n_chest, d)) if P is A else 0.; w_ = w
        for a in (-46, 46) if f.LOD[0] < .2 else (-62, -34, 34, 62) if P is A else (-58, -30, 30, 58):
            turn, tone, big = steady('hackles ' + ('fore' if P is A else 'aft'), (d, a / 10), (rng.uniform(-5, 5), day(q, rng, .03), rng.uniform(.88, 1.12))); a = a + turn; o = u * np.cos(rad(a)) + s * np.sin(rad(a)); p = h1 if touches(c_ + o * r * .98, t + o * (.30 + .50 * high), .26, .07) else h0; p.w = w_; feather(p, 'short_' + tone, c_ + o * r * .98, t + o * (.30 + .50 * high), o, (.150 + .085 * high) * min(1, (r / .085) ** .8) * big, .072 * min(1, (r / .08) ** .5), bend=.06, seg=4)
    # the horse's own mane: a tousled crest where the serpent has left it, and plumes that fall over the right side of its neck
    m0 = Bits('mane', 'AR_Soft'); m1 = Bits('mane_wing', 'AR_Soft'); m1.wings = True

    def falls(y):
        def w(K, V):
            a = np.repeat(np.linspace(0, 1, len(V) // cols()), cols())[:, None] ** 1.2 * .8; return crest_w(y)(K, V) * (1 - a) + crest_w(y, 1.)(K, V) * a
        return w
    for row, (n, i0, i1, lean, L, wd, isl) in enumerate(((10, 16, 48, -30, .44, .125, ('plume_sun', 'plume_dawn')), (11, 14, 48, -12, .28, .100, ('short_coral', 'short_gold')))):
        for k in range(n):
            i = lerp(i0, i1, (k + .5 * (row % 2)) / n); long_ = rng.uniform(.90, 1.12)
            if k not in picks(n, 4): continue
            q, d = neck(i, lean, 0.); y = float(on(ax, i)[1]); l = L * lerp(.46, 1, float(ss(12, 34, i))) * long_; go = np.array([-.35, .30, -1.]); lay(m1 if touches(q, go, l, wd) else m0, T, isl[k % 2], q, go, l, wd, lift=.014 + .012 * row, flare=.05, seg=7, w=falls(y))
    for k, i in enumerate(np.linspace(11, 39, 16)):
        tone, back_, big = day(lerp(.70, .95, i / 39), rng, .08), rng.uniform(.45, .95), rng.uniform(.85, 1.2)
        if k not in picks(16, 6, pairs=False): continue
        lean = (16, -20, 4)[k % 3]; q, d = neck(i, lean, -.012); t = on(tan, i); y = float(on(ax, i)[1]); m0.w = crest_w(y, .5 * float(ss(8, 20, i))); feather(m0, 'short_' + tone, q, d - t * back_ + X * lean * .014, X * np.sign(lean) + t * .2, (.17 + .14 * float(ss(8, 26, i))) * big, .092, bend=.10, sag=.08, seg=5)
    # ================================================================ the breast: feathers hang from its coil
    d0, d1 = A.key[8], n_right + .06
    for row, (n, L, wd, lift, sh, isl) in enumerate(((31, .34, .100, .10, .60, 'coral'), (32, .230, .090, .45, .30, 'turq'), (32, .140, .070, .85, .12, 'gold'))):
        plain = Bits(f'breast{row}', 'AR_Soft'); own = Bits(f'breast_wing{row}', 'AR_Soft'); own.wings = True
        for k in range(n):
            long_ = rng.uniform(.92, 1.08)
            if k not in picks(n, 9, pairs=False, keep=(1., 1., .80, .42)): continue
            d = lerp(d0, d1, (k + .5 * (row % 2)) / n); c_, t, u, s, r = A.frame(d); s = s if s[2] < 0 else -s; q = c_ + unit(s + u * (lift - .35)) * r * .90; x = float(q[0]); base = fore_w(d); sw = 'skirt_fl' if x > 0 else 'skirt_fr'; side = float(np.clip(x / .22, -1, 1))
            tip = lambda K, V, base=base, side=side, sh=sh: tipped(K, V, base, dict(skirt_fl=.5 + .5 * side, skirt_fr=.5 - .5 * side), sh); fall = float(ss(d0, n_chest + .10, d)); go = -Z * lerp(.75, 1, fall) + u * (.16 + .10 * row) + Y * .55 * (1 - fall) + t * .10; p = own if touches(q, go, L * 1.08, wd) else plain
            feather(p, 'short_' + isl, q, go, u + Z * .1, L * (1 - .48 * float(ss(n_right - .30, d1, d))) * long_, wd * wide_b, bend=-.06, seg=5, w=tip)
    # ================================================================ the haunches: rows like a wing's, from the serpent's side down over the thigh
    for sg, tag in ((1, 'l'), (-1, 'r')):
        p = Bits('haunch_' + tag, 'AR_Soft')
        for row, (e, L, n, y0, y1, isl) in enumerate(((12, .50, 7, .46, .84, 'plume_moon'), (30, .40, 9, .38, .85, 'short_jade'), (48, .33, 9, .30, .85, 'short_turq'), (66, .26, 9, .24, .84, 'short_jade'), (84, .23, 8, .26, .80, 'short_night'))):          # the lower, the further back it begins; the further back, the longer and the more it streams
            for k in range(n):
                long_ = rng.uniform(.93, 1.07)
                if k not in picks(n, 3, pairs=False, keep=(1., 1., 1., .50)): continue
                y = lerp(y0, y1, (k + .5 * (row % 2)) / n); q, d = barrel(y, e if sg > 0 else 180 - e, 0.); base = croup_w(q); tip = lambda K, V, base=base, sg=sg, m=(.42, .30, .18, .08, 0.)[row]: tipped(K, V, base, {'skirt_rl' if sg > 0 else 'skirt_rr': 1.}, m)
                far = (y - y0) / (y1 - y0); lay(p, T.full, isl, q, [sg * .12, lerp(.48, .95, far), -1], L * lerp(.74, 1.22, far) * long_, .118 * wide_h, lift=.012 + .010 * row, flare=.055, w=tip)
    # ================================================================ the horse's own face, and feathers tied to the reins
    face(T, tack.skin_skull, lambda k: (lambda K, V: K.one(V, skull=1 - k, mane_top_06=k)))
    wild_hair.forelock = lambda *a, **k: None              # the fringe hangs there
    if tack.REIN:
        p = Bits('rein_feathers', 'AR_Soft', mirror=True); Q, O = tack.REIN
        for k, i in enumerate((14, 21, 28, 35)):
            for j in at_level((-1, 1), (-1, 1), (-1, 1), (1,)): p.w = lambda K, V, q=Q[i]: tack.skin_reins(K, q[None]).repeat(len(V), 0); feather(p, ('short_coral', 'short_gold')[(k + (j > 0)) % 2], Q[i] + O[i] * .004, -Z + Y * .16 * j + O[i] * .10, O[i], .125 + .02 * (k % 2), .040, bend=.05, seg=3)
    # ================================================================ the night: a train of plumes over the horse's own tail
    p = Bits('train', 'AR_Soft'); names = [f'tail_00{k}' for k in range(1, 6)]; w = lambda K, V: hair.along(names, np.repeat(np.linspace(0, 1, len(V) // cols()) ** .8 * 3.3, cols()), range(5), K, .55)
    for row, (n, L, wd, spread, rise) in enumerate(((7, 1.58, .135, .50, .46), (8, 1.22, .125, .72, .26), (6, .84, .105, .95, .08))):
        for k in range(n):
            x = (k + .5) / n * 2 - 1; long_ = rng.uniform(.95, 1.05); feather(p, 'train_night' if (k + row) % 2 == 0 else 'train_jade', [x * .085, .800 + .02 * row, 2.055 - .05 * abs(x) + .012 * row], [x * spread, 1, rise * (1 - .4 * abs(x))], [x * .4, .1, 1], L * (1 - .20 * abs(x)) * long_, wd, sag=.72, seg=14, w=w, curl=1.75)


def rattle(P, w):
    """The end of its tail, held up: bells of gold and jade that shake at every step."""
    p = Bits('rattle', 'AR_Main', w=w, hug=0., rooted=True); c, t, u, s, r = P.frame(P.len); at = c - t * .012
    for k in range(6):
        q = .046 * (1 - .10 * k); line = [(q * .55, 0), (q * .95, q * .22), (q, q * .50), (q * .80, q * .80), (q * .45, q * .98), (0, q)]; p.lathe(at, t, line if f.LOD[0] > .2 else [line[0], line[2], line[5]], 12, 'gem_gold' if k % 2 == 0 else 'gem_jade', uvscale=.034); at = at + t * q * .74


def thread(at, w):
    """Somebody lost one of the god's plumes and tied in a goose's, with red thread."""
    q, go, L, n = at; p = Bits('thread', 'AR_Main', w=w, hug=0., rooted=True); p.hard = False; s = np.cross(go, n); c = q + go * L * .47 - n * L * .30 * .22
    for k in range(4 if f.LOD[0] > .4 else 0):
        a = np.linspace(0, 2 * np.pi, 9)[:-1]; o = c + go * .008 * (k - 1.5); p.tube(np.array([o + s * np.cos(b) * .013 + n * (np.sin(b) * .009 + .004) + go * .003 * np.sin(b) for b in a]), .0042, sides=5, island='thread', closed=True)
    for sg in ((-1, 1) if f.LOD[0] > .4 else ()):
        e = np.linspace(0, 1, 7); p.tube(c + s * (sg * .055 * e)[:, None] + n * (.014 + .010 * np.sin(np.pi * e))[:, None] - Z * (.085 * e ** 1.6)[:, None], .0034, sides=4, island='thread')


def cols():
    return 3 if f.LOD[0] > .2 else 2


def tipped(K, V, base, to, most):
    """A hanging feather: its quill goes with `base`, its tip more and more (up to `most`) with the swinging joints `to`."""
    a = (np.repeat(np.linspace(0, 1, len(V) // cols()), cols())[:, None] ** 1.3) * most; return base(K, V) * (1 - a) + K.one(V, **to) * a
