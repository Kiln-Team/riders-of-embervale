"""The serpent's own head: gold, stepped like a temple, with jade on brow and crown, fangs, a red mouth and a tongue that flickers."""
import numpy as np

import forge as f
import tack
from armours.t6_helpers import *

LEN = .47; HA = [0, .12, .26, .38, .50, .66, .82, .93, 1.0]
TOP = curve(HA, [.060, .088, .112, .104, .080, .068, .070, .054, .010]); LIP = curve(HA, [-.012, -.022, -.018, -.004, .004, .002, -.006, -.020, -.048]); WID = curve(HA, [.056, .092, .108, .092, .074, .062, .056, .040, .008])
UNDER = curve([0, .15, .4, .7, .92, 1], [.046, .062, .050, .038, .026, .006]); LWID = curve([0, .15, .4, .7, .92, 1], [.070, .088, .072, .052, .034, .006])


class Frame:
    """Places on the head: along (0 neck .. 1 snout), x to the horse's left, u up; metres for the last two."""

    def __init__(s, O, F):
        s.O = np.asarray(O, float); s.F = unit(F); s.U = unit(np.cross(X, s.F)); s.U = s.U if s.U[2] > 0 else -s.U

    def __call__(s, a, x, u):
        a, x, u = np.broadcast_arrays(np.asarray(a, float), x, u); return s.O + s.F * (a * LEN)[..., None] + X * x[..., None] + s.U * u[..., None]

    def turned(s, a, u, deg):
        """The same head turned at the jaw's hinge (a, u) by deg downwards."""
        g = Frame(s.O, s.F * np.cos(rad(deg)) - s.U * np.sin(rad(deg))); h = s.O + s.F * a * LEN + s.U * u; g.O = h - g.F * a * LEN - g.U * u; return g


def skull(a, v):
    """The upper head's skin at `a` along it and v from the ridge (0) to the lip (1): x, u."""
    t = v * np.pi / 2; e = .66; x = WID(a) * np.sin(t) ** e; u = LIP(a) + (TOP(a) - LIP(a)) * np.maximum(np.cos(t), 0) ** e
    out = .016 * np.exp(-((a - .30) / .10) ** 2 - ((v - .46) / .10) ** 2)                      # the brow
    out = out - .016 * np.exp(-((a - .40) / .055) ** 2 - ((v - .66) / .11) ** 2)               # the eye's hollow
    out = out + .010 * np.exp(-((a - .13) / .10) ** 2 - ((v - .82) / .14) ** 2)                # the jaw's muscle
    out = out + .008 * np.exp(-((a - .87) / .045) ** 2 - ((v - .44) / .16) ** 2)               # the nostril's rim
    out = out + .006 * np.exp(-((v - .96) / .05) ** 2) * ss(.02, .12, a) * ss(1, .90, a)      # the lip
    out = out + .004 * np.sign(np.sin(a * 40)) * ss(.42, .52, a) * ss(.86, .78, a) * ss(.40, .10, v)          # steps down the snout
    n = np.stack([np.sin(t), np.cos(t)], -1); return x + out * n[..., 0], u + out * n[..., 1]


def head(H, w, w_tongue, gape=33., big=1.):
    """All its pieces, on the weights w. H: Frame. `big` enlarges the finished head from where the neck begins. -> places on the upper head and on the lower jaw."""
    first = len(f.PARTS)
    solid = dict(w=w, hug=0., rooted=True); a = np.linspace(0, 1, R(34, 9)); v = np.linspace(0, 1, R(17, 5)); A, V = np.meshgrid(a, v, indexing='ij'); x, u = skull(A, V); P = H(A, x, u); mid = H(a, 0, LIP(a) + .3 * (TOP(a) - LIP(a)))
    p = Bits('serpent_head', 'AR_Main', mirror=True, **solid); p.sharp = 50; p.grid(P, 'head', flip=mid, kind='gold')
    c = np.linspace(0, 1, R(5, 2)); lip = P[:, -1]; roof = lip[:, None] * (1 - c)[None, :, None] + H(a, 0, LIP(a) + .030 * np.sin(np.pi * np.clip(a, 0, 1)))[:, None] * c[None, :, None]; m = Bits('serpent_mouth', 'AR_Main', mirror=True, **solid); m.grid(roof, 'palate', flip=H(a, 0, LIP(a) + .2), kind='mouth')
    J = H.turned(.05, -.022, gape); b = np.linspace(0, 1, R(24, 7)); t = np.linspace(0, np.pi / 2, R(9, 3)); B, G = np.meshgrid(b, t, indexing='ij'); jx, ju = LWID(B) * np.cos(G) ** .6, -.022 - UNDER(B) * np.sin(G) ** .8 + .020 * np.exp(-((B - .93) / .07) ** 2) * np.cos(G); Q = J(B * .93, jx, ju)
    p.grid(Q, 'jaw', flip=J(b * .93, 0, -.030), kind='gold'); e = np.linspace(0, 1, R(4, 2)); floor = Q[:, 0][:, None] * (1 - e)[None, :, None] + J(b * .93, 0, -.040 + 0 * b)[:, None] * e[None, :, None]; m.grid(floor, 'jawin', flip=J(b * .93, 0, -.2 + 0 * b), kind='mouth')
    # the corner of the mouth: a red skin from jaw to jaw
    k = np.linspace(.0, .30, R(6, 2)); g = np.linspace(0, 1, R(6, 2)); up = H(k, *[skull(k, 0 * k + .985)[i] * (.93 if i == 0 else 1) for i in (0, 1)]); dn = J(k * .93, LWID(k) * .95, -.024 + 0 * k); W = up[:, None] * (1 - g)[None, :, None] + dn[:, None] * g[None, :, None] - X * (.030 * np.sin(np.pi * g)[None, :] * (k / .30)[:, None] ** .5)[..., None]; m.grid(W, 'web', kind='mouth')
    # teeth: two long fangs above, two shorter ones below, square ones between
    z = Bits('serpent_teeth', 'AR_Main', mirror=True, **solid); at = lambda q, y: H(q, *[s * y for s in skull(q, .97)[:1]], skull(q, .97)[1])
    cone(z, at(.80, .86) + H.U * .010, -H.U + H.F * .10, -H.F, .105, .0155, seg=7, sides=6, curve_=.30); cone(z, J(.80, LWID(.86) * .80, -.030), J.U + H.F * .15, -H.F, .062, .011, sides=5)
    if f.LOD[0] > .2:
        for q in np.linspace(.30, .70, 5): stud(z, at(q, .92) + H.U * .004, -H.U, H.F, .012, .024, .026, 'tooth', steps=((1, 0), (.92, .7), (.7, 1)))
        for q in np.linspace(.26, .66, 5): stud(z, J(q, LWID(q / .93) * .90, -.026), J.U, H.F, .012, .024, .024, 'tooth', steps=((1, 0), (.92, .7), (.7, 1)))
    # stones along both lips, a ringed nostril, and three horns on the snout, each taller than the one behind
    b_ = Bits('serpent_lips', 'AR_Main', mirror=True, **solid); norm = lambda q, v_: (lambda n: n if n @ X > 0 else -n)(unit(np.cross(H(q + .02, *skull(q + .02, v_)) - H(q - .02, *skull(q - .02, v_)), H(q, *skull(q, v_ + .04)) - H(q, *skull(q, v_ - .04)))))
    for k, q in enumerate(np.linspace(.17, .86, many(10) if f.LOD[0] > .2 else 0)): stud(b_, H(q, *skull(q, .90)) - norm(q, .90) * .003, norm(q, .90), H.F, .024, .031, .010, 'scute_c' if k % 2 else 'scute_b')
    for k, q in enumerate(np.linspace(.22, .80, many(8) if f.LOD[0] > .2 else 0)): stud(b_, J(q * .93, LWID(q) * .985, -.040), unit(X + J.U * -.25), J.F, .022, .034, .009, 'scute_a' if k % 2 else 'scute_c')
    c = H(.875, *skull(.875, .50)); n = unit(norm(.875, .50) + H.F * .25)
    if f.LOD[0] > .2: b_.lathe(c, n, [(.019, -.008), (.0195, .004), (.0155, .009), (.0105, .005)], 12, 'gem_gold', uvscale=.034); b_.lathe(c, n, [(.0115, .006), (.007, .000), (0, -.004)], 10, 'nostril', uvscale=.034)
    h_ = Bits('serpent_horns', 'AR_Main', **solid)
    for q, l_, r_ in ((.93, .165, .0180), (.845, .115, .0155), (.765, .075, .0130)):
        cone(h_, H(q, 0, TOP(q) - .012), H.U + H.F * .42, -H.F, l_, r_, 'horn', curve_=.42, seg=7, sides=6)
        if f.LOD[0] > .2: stud(h_, H(q, 0, TOP(q) + .002), H.U + H.F * .30, H.F, r_ * 2.7, r_ * 2.9, .012, 'scute_b')
    # the eye: gold ring, jade ring, a burning ball
    q = np.array([.405, .66]); s = lambda da, dv: H(q[0] + da, *skull(q[0] + da, q[1] + dv)); c = s(0, 0); n = unit(np.cross(s(.02, 0) - s(-.02, 0), s(0, .05) - s(0, -.05))); n = n if n @ X > 0 else -n; n = unit(n + H.F * .28 - H.U * .02); c = c + n * .010
    y = Bits('serpent_eye', 'AR_Main', mirror=True, **solid); y.lathe(c, n, [(.046, -.022), (.045, .006), (.040, .013), (.034, .009)], 18, 'gem_gold', uvscale=.034)
    if f.LOD[0] > .2: y.lathe(c, n, [(.034, .002), (.0325, .011), (.028, .013), (.026, .008)], 16, 'gem_jade', uvscale=.034)
    y.lathe(c, n, [(.0265, .000), (.0235, .013), (.0145, .021), (0, .024)], 14, 'eye', uvscale=.03)
    # the brow: a stepped blade over the eye that runs out behind it like a horn
    r = np.linspace(0, 1, R(15, 5)); al = lerp(.60, -.34, r); hx = np.interp(al, [-.34, 0, .15, .32, .47, .60], [.170, .112, .096, .084, .066, .046]); hu = np.interp(al, [-.34, 0, .15, .32, .47, .60], [.235, .168, .146, .124, .098, .074]); wd = .034 * np.sin(np.pi * np.clip(r * .93 + .05, 0, 1)) ** .7
    line = f.blur(H(al, hx, hu)[:, None], 1)[:, 0]; out = unit(X * .75 + H.U * .75); side = unit(X * .8 - H.U * .6); prof = [(-1, -.35), (-1, .10), (-.62, .16), (-.62, .42), (0, .60), (.62, .42), (.62, .16), (1, .10), (1, -.35)] if f.LOD[0] > .4 else [(-1, -.35), (-.6, .40), (.6, .40), (1, -.35)]
    g = np.array([[c_ + side * x_ * w_ + out * z_ * (w_ * .9 + .004) for x_, z_ in prof] for c_, w_ in zip(line, wd)]); y.grid(g, 'brow', flip=line, kind='gold')
    # stepped stones down the crown and the snout
    o = Bits('serpent_crown', 'AR_Main', **solid)
    for q, ww, ll, hh, isl in ((.10, .060, .075, .020, 'scute_b'), (.245, .070, .085, .026, 'scute_a'), (.40, .048, .070, .020, 'scute_b'), (.545, .038, .062, .015, 'scute_a'), (.68, .032, .052, .012, 'scute_b')): c = H(q, 0, TOP(q) - .006); stud(o, c, H.U + H.F * -float(np.gradient(TOP(np.array([q - .03, q, q + .03])))[1] / (.03 * LEN)), H.F, ww, ll, hh, isl)
    # the tongue
    l = np.linspace(0, 1, R(16, 5))
    if len(l) < 16: l = np.r_[np.linspace(0, 13 / 15, max(len(l) - 2, 4)), 14 / 15, 1]          # the fork starts at the third last point: at the same place on every level, or the tongue gets shorter
    wave = np.stack([l * 0, .020 * np.sin(l * 5.6) - .070 * l ** 2], 1); T_ = J(.18 + 1.05 * l, 0, .012 + wave[:, 1]) + J.U * (.030 * l)[:, None]; G_ = Bits('serpent_tongue', 'AR_Main', w=w_tongue, hug=0., rooted=True); G_.hard = False; G_.strap(T_[:-2], J.U, .036, .007, 'tongue', vsize=.05)
    for sx in (-1, 1):
        k = np.linspace(0, 1, R(9, 3)); d = T_[-3] + J.F * (.17 * k)[:, None] + X * (sx * (.006 + .060 * k ** 1.5))[:, None] + J.U * (.045 * k ** 2 - .01 * k)[:, None]; G_.strap(d, J.U, .020, .006, 'tongue', vsize=.05, width_fn=1 - .75 * k)
    grow = lambda q: H.O + (np.asarray(q) - H.O) * big
    for q in f.PARTS[first:]: q.V = [grow(v) for v in q.V]
    return (lambda *a: grow(H(*a))), (lambda *a: grow(J(*a)))


def face(T, w, hang):
    """What the horse wears on its own face: three stepped plates down the nose, a long green stone on the brow, a fringe of small feathers in place of the forelock, and a jewel with three feathers behind each eye. `hang`: a share -> weights that swing."""
    for k, (l0, l1, h0, h1, d) in enumerate(((.100, .225, 36, 33, .021), (.205, .325, 27, 24, .015), (.305, .425, 19, 15, .010))):
        n = 17; l = np.linspace(l0, l1, n); th = np.linspace(0, 1, 9); G = np.array([[tack.head_at(T, a, lerp(h0, h1, (a - l0) / (l1 - l0)) * b, 0.)[0] for b in th] for a in l]); G = f.blur(G, 3); O = np.array([tack.POLL + tack.HX * a for a in l]); G[:, 0, 0] = 0; S = f.Surf(G, out=lambda q: q - O[:, None]); S = f.Surf(S.P + S.normals() * d); S.P[:, 0, 0] = 0; S = f.Surf(S.P, out=lambda q: q - O[:, None])
        p = f.Part(f'nose{k}', 'AR_Main', w, mirror=True); p.hug = .5; p.plate(S, R(6, 2), R(5, 2), f'nose{k}', thick=.006, lip=.010, edges='uUV', kind='plate'); s = Bits(f'nose_stone{k}', 'AR_Main', w=w, hug=0., rooted=True); c, m = S.at(.5, 0.), S.normal(.5, .02); stud(s, c - m * .002, tack.HN, tack.HX, (.040, .032, .026)[k], (.072, .062, .054)[k], .014, 'scute_a')
    s = Bits('brow_stone', 'AR_Main', w=w, hug=0., rooted=True); c, m = tack.head_at(T, .030, 0, .004); stud(s, c, tack.HN, tack.HX, .056, .105, .024, 'scute_a')
    p = Bits('fringe', 'AR_Soft')
    for k, x in enumerate(np.linspace(-1, 1, R(13, 5))):
        if abs(x) < .05: continue
        c, m = tack.head_at(T, .000 + .012 * (k % 2), 44 * x, .010); p.w = hang(.45); feather(p, 'short_gold' if k % 2 else 'short_coral', c, tack.HX + X * x * .40 + m * .22, m, (.185 - .055 * abs(x)) * (1 if k % 2 else .88), .054, bend=.02, seg=4)
    g = Bits('cheek_jewel', 'AR_Main', mirror=True, w=w, hug=0., rooted=True); c, m = tack.head_at(T, .070, 91, .012)
    if f.LOD[0] > .2: g.lathe(c, m, [(.036, -.006), (.036, .006), (.031, .011), (.026, .008)], 16, 'gem_gold', uvscale=.034)
    g.lathe(c, m, [(.026, .004), (.022, .013), (.012, .018), (0, .019)], 12, 'gem_jade', uvscale=.034)
    p = Bits('cheek_feathers', 'AR_Soft', mirror=True)
    for k, (dx, L, isl) in enumerate(((-.32, .17, 'short_coral'), (.40, .19, 'short_gold'), (.03, .24, 'short_turq'))): p.w = hang(.40 + .1 * k); feather(p, isl, c + m * (.004 + .004 * k), [0, .42 + dx, -1], m, L, .060, bend=.06, seg=4)
