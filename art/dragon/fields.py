# SPDX-License-Identifier: MIT
"""How the skin is made, place by place: fields.py <folder>   reads the half net n.P/n.F/n.N, its labels lab.npy and hollows ar.npy; writes the whole net w.*, w.fields.npy, w.flow.npy, plates.npy (scales set by hand), w.scars.txt.
Works in the measures of sculpt.py (before the animal's size is taken in); scale sizes are given in real metres."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt, skull
from net import Net, TRUNK, NECK_, TAIL_, LEG, FOOT, ARM, HAND, HEAD, JAW, MOUTH, on_line
from rig import A, unit, curve
from shape import NECK, TAIL, SPINE

SIZE, LONG, OVER, KEEL, DOME, DEPTH, LIFT, SPREAD, S_, T_, RING, RINGW, ROW, ROWW, MICRO = range(15)
ip = lambda x, *t: np.interp(x, [a for a, _ in t], [b for _, b in t]); bell = lambda d, r: np.exp(-(d / r) ** 2)


def whole(P, F, *X):
    """The half and its mirror image as one net, joined along x = 0. X: values per corner; a pair (values, sign) for things that turn round with the side."""
    rim = np.abs(P[:, 0]) < 1e-6; n = len(P); other = np.cumsum(~rim) - 1 + n; other[rim] = np.where(rim)[0]; F2 = np.vstack([F, other[F][:, ::-1]]); keep = ~rim
    return np.vstack([P, P[keep] * (-1, 1, 1)]), F2, [np.concatenate([x, x[keep]]) if not isinstance(x, tuple) else np.concatenate([x[0], x[0][keep] * x[1]]) for x in X], np.r_[np.arange(n), np.where(keep)[0]], np.r_[np.zeros(n, bool), np.ones(keep.sum(), bool)]


class Even:
    """Evens values out over the net."""
    def __init__(s, F, n): e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); s.a, s.b = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]; s.n = n; s.d = np.bincount(s.a, minlength=n) + 1.
    def __call__(s, X, k=8):
        X = A(X, float); one = X.ndim == 1; X = X[:, None] if one else X
        for _ in range(k): X = np.stack([(np.bincount(s.a, X[s.b, j], s.n) + X[:, j]) / s.d for j in range(X.shape[1])], 1)
        return X[:, 0] if one else X


def main(W):
    c = sculpt.dragon(); r, q, Z = c.rig, c.q, c.size; P, F, N = (np.load(f'{W}/n.{k}.npy') for k in 'PFN'); lab, ar = np.load(f'{W}/lab.npy'), np.load(f'{W}/ar.npy'); U = P.astype(float) / Z; n = len(P); net = Net(U, F, N, r, lab / Z, q); p = net.part; L = net.loc; even = Even(F, n)
    x, y, z = U.T; f = np.zeros((n, 15)); flow = np.zeros((n, 3)); is_ = lambda k: p == k; HU = q['head_l'] / 1.9 * Z                                                        # one unit of the head in metres
    def put(m, **kw):
        for k, v in kw.items(): f[m, globals()[k]] = v[m] if np.ndim(v) else v
    f[:, LONG], f[:, SPREAD], f[:, MICRO], f[:, RINGW], f[:, ROWW], f[:, RING] = 1.15, 1., .0005, .12, .05, .0008
    # trunk
    h = np.clip((c.TT(0) * 0 + A([c.TT(k) for k in z]) - y) / A([c.TT(k) - c.B(k) for k in z]), 0, 1); m = is_(TRUNK)
    put(m, SIZE=ip(h, (0, .056), (.12, .058), (.30, .046), (.55, .044), (.80, .042), (1, .046)), KEEL=ip(h, (0, .40), (.35, .30), (.6, .16), (.85, .08)), OVER=ip(h, (0, .9), (.4, .75), (.6, .45), (.8, .6), (1, .9)), DOME=ip(h, (0, .15), (.5, .35), (1, .15)), S_=z * Z, T_=h * 3); flow[m] = (0, 0, -1)
    pit = bell(np.linalg.norm(U - (r.at('wing_arm_L') + (.02, -.55, -.15)), axis=1), .42) + bell(np.linalg.norm(U - A((.62, 2.55, -1.25)), axis=1), .34); f[:, SIZE] *= 1 - .45 * np.clip(pit, 0, 1) * m; f[:, RING] += .006 * np.clip(pit, 0, 1); f[:, OVER] *= 1 - .8 * np.clip(pit, 0, 1)
    # neck: t from the root (0) to the head (1), g the angle from the top (0) to below (180)
    i, t, _ = on_line(U, c.NC); tn = (i + t) / 12; at = A([np.interp(tn * 12, np.arange(13), c.NC[:, k]) for k in range(3)]).T; up = A([np.interp(tn * 12, np.arange(13), c.NU[:, k]) for k in range(3)]).T; d = U - at; g = np.degrees(np.arctan2(np.abs(d[:, 0]), np.einsum('ij,ij->i', d, up))); dirn = A([np.interp(tn * 12, np.arange(13), np.gradient(c.NC, axis=0)[:, k]) for k in range(3)]).T; m = is_(NECK_); net.tn, net.g = tn, g
    put(m, SIZE=ip(g, (0, .050), (25, .052), (60, .038), (110, .025), (150, .026), (180, .036)) * (1.12 - .42 * tn), KEEL=ip(g, (0, .36), (50, .26), (95, .05)), OVER=ip(g, (0, .9), (70, .75), (110, .35), (160, .5), (180, .9)), DOME=ip(g, (0, .15), (110, .45), (180, .15)), RING=ip(g, (0, .0008), (70, .002), (120, .007), (180, .006)) * ip(tn, (0, 1), (.4, .6), (.8, 1.1), (1, 1.3)), RINGW=.085, S_=tn * 5.5, T_=g / 40); flow[m] = -dirn[m]
    # tail
    i, t, _ = on_line(U, c.TP); tt = (i + t) / 16; at = A([np.interp(tt * 16, np.arange(17), c.TP[:, k]) for k in range(3)]).T; dt = A([np.interp(tt * 16, np.arange(17), np.gradient(c.TP, axis=0)[:, k]) for k in range(3)]).T; gt = np.degrees(np.arctan2(np.abs(x), y - at[:, 1])); m = is_(TAIL_); net.tt, net.gt = tt, gt
    put(m, SIZE=ip(gt, (0, .052), (60, .044), (110, .036), (180, .040)) * (1 - .70 * tt), LONG=1.35, KEEL=ip(gt, (0, .36), (80, .22), (120, .04)), OVER=ip(gt, (0, .9), (180, .85)), DOME=.15, S_=tt * 10, T_=gt / 40); flow[m] = dt[m]
    # hind leg and foot
    LG = A([r.at('thigh_L'), r.at('lower_leg_L'), r.at('hind_foot_L'), r.tip[r.i('hind_foot_L')]]); i, t, dl = on_line(U, LG); s = i + t; D = np.diff(LG, axis=0); D /= np.linalg.norm(D, axis=1, keepdims=True); m = is_(LEG); front = N[:, 2]; inner = np.clip(-N[:, 0], 0, 1)
    put(m, SIZE=ip(s, (0, .046), (.7, .040), (1, .034), (1.6, .032), (2, .024)) * (1 - .35 * inner) * (1 + .20 * np.clip(front, -.5, 1)), KEEL=.16 * np.clip(1 - 2 * inner, 0, 1), OVER=.62 * (1 - .5 * inner), DOME=.25, RING=.0012 + .006 * (bell(s - 1.02, .10) + bell(s - 2.0, .10)) * np.clip(.4 - front, 0, 1), RINGW=.06, S_=s * 1.7, T_=np.arctan2(front, N[:, 0])); flow[m] = D[i[m]]
    m = is_(FOOT); bd = r.dir('hind_foot_L'); sole = np.clip(-N[:, 1] * 1.6 - .3, 0, 1); put(m, SIZE=.023 * (1 - .5 * sole), KEEL=.0, OVER=.5 * (1 - sole), DOME=.35 + .4 * sole, LONG=1.1 - .1 * sole, RING=.0015, RINGW=.035, S_=z * 2, T_=x * 2); flow[m] = unit(bd * (1, .3, 1))
    # arm and hand
    AL = A([r.at('wing_arm_L'), r.at('wing_forearm_L'), r.at('wing_hand_L'), r.tip[r.i('wing_hand_L')]]); i, t, _ = on_line(U, AL); s = i + t; D = np.diff(AL, axis=0); D /= np.linalg.norm(D, axis=1, keepdims=True); m = is_(ARM); below = np.clip(-N[:, 1], 0, 1)
    put(m, SIZE=ip(s, (0, .050), (.5, .040), (1, .030), (1.6, .027), (2, .019), (3, .016)) * (1 - .40 * below) * (1 + .25 * np.clip(N[:, 2], 0, 1)), KEEL=.20 * np.clip(1 - 2 * below, 0, 1), OVER=.68 * (1 - .6 * below), DOME=.25, RING=.001 + .006 * (bell(s - 1.0, .10) + bell(s - 2.0, .06)) * (.35 + .65 * below), RINGW=.05, S_=s * 2.3, T_=np.arctan2(N[:, 1], N[:, 2])); flow[m] = D[np.minimum(i, 2)[m]]
    m = is_(HAND); wr = r.at('wing_hand_L'); d = U - wr; put(m, SIZE=np.maximum(.0085, .017 - .0022 * np.linalg.norm(d, axis=1)), KEEL=.0, OVER=.25, DOME=.30, RING=.0012, RINGW=.05, ROW=.0012, ROWW=.02, S_=np.linalg.norm(d, axis=1), T_=np.arctan2(N[:, 1], N[:, 2])); flow[m] = unit_rows(d * (1, 0, 1))[m]
    # head: smallest round the eye and at the lips, largest on the cheek; the rows of plates are set by hand below
    E = c.eye[0]; de = np.linalg.norm(L - E, axis=1) / c.eye[4]; lip = np.interp(L[:, 2], A(skull.LIP)[:, 0], A(skull.LIP)[:, 2]); m = is_(HEAD); sz = ip(L[:, 2], (-.2, .026), (.1, .027), (.4, .022), (.75, .017), (1.2, .0155), (1.65, .012), (1.9, .010)); near = np.minimum(sz, ip(de, (1.0, .0045), (1.5, .0055), (2.4, .0085), (4.5, .020), (8, .03))); top = np.clip(N @ r.R[:, 1], 0, 1); near *= 1 + .25 * top
    put(m, SIZE=near, KEEL=.10 * np.clip(top * 2, 0, 1), OVER=ip(L[:, 2], (-.1, .55), (.3, .30), (.8, .12)), DOME=.45, LONG=1.08, RING=.0012 + .003 * bell(de - 1.9, .7) + .004 * bell(np.linalg.norm(L - A((.30, -.08, .36)), axis=1), .12), RINGW=.03, S_=L[:, 2] * HU, T_=L[:, 1] * HU * 4); flow[m] = (r.R @ A((0, .10, -1.)))
    m = is_(JAW); lj = net.jaw_loc = ((U - r.h0) @ r.R / (q['head_l'] / 1.9)); put(m, SIZE=ip(L[:, 2], (-.1, .027), (.4, .022), (1., .017), (1.8, .012)), KEEL=.0, OVER=.22, DOME=.45, LONG=1.1, RING=.0014 + .005 * bell(L[:, 2] - .1, .35) * np.clip(-N @ r.R[:, 1], 0, 1), RINGW=.05, S_=L[:, 2] * HU, T_=L[:, 0] * HU * 4); flow[m] = r.R @ sculpt.turn((1, 0, 0), q['jaw']) @ A((0, .05, -1.))
    lid = (lab[:, 9] / Z < .010) & net.front & ~is_(MOUTH) & (de < 1.75); put(lid, SIZE=.0048, DOME=.4, OVER=0, KEEL=0, RING=.0022, RINGW=.012)
    m = is_(MOUTH); put(m, SIZE=.03, KEEL=0, OVER=0, DOME=0, RING=.0016, RINGW=.03, MICRO=.0009, S_=L[:, 2] * HU, T_=L[:, 0] * HU * 3); flow[m] = r.R @ A((0, 0, -1.)); bare = is_(MOUTH).astype(float)
    f[:, SIZE] = np.exp(even(np.log(np.maximum(f[:, SIZE], 1e-3)), 6)); bare = even(bare, 1); big = f[:, SIZE]; f[:, DEPTH] = np.minimum(.0085, .18 * big) * (1 - bare); f[:, LIFT] = np.minimum(.0135, .26 * big) * (1 - bare)
    for k in (LONG, OVER, KEEL, DOME, SPREAD, RING, RINGW, ROW, ROWW, MICRO): f[:, k] = even(f[:, k], 6 if k not in (DOME, OVER) else 4)
    f[:, DOME] *= 1 - bare; fl = even(flow, 14); fl -= N * np.einsum('ij,ij->i', fl, N)[:, None]; fl = unit_rows(even(fl, 3)); fl[np.abs(P[:, 0]) < 1e-6, 0] = 0
    # ---- plates set by hand (left side and middle); half width and half length in metres
    skin = np.where(~is_(MOUTH))[0]; PL = []; rng = np.random.default_rng(4)
    def snap(a, only=None): k = skin if only is None else skin[only[skin]]; return k[np.linalg.norm(U[k] - a, axis=1).argmin()]
    def plate(a, w, l, over=.9, keel=0., dome=.12, lift=None, depth=None, fw=None, only=None, mid=False):
        k = snap(A(a, float), only); o = U[k] * Z; o[0] = 0 if mid else o[0]; w, l = w * rng.uniform(.93, 1.07), l * rng.uniform(.93, 1.07); s = min(w, l); d = fl[k] if fw is None else unit(fw); PL.append((*o, *(d * ((0, 1, 1) if mid else (1, 1, 1))), w, l, over, keel, dome, depth or min(.009, .14 * s), lift or min(.016, .20 * s), 0, 0, 0 if mid else 1))
    HP = lambda a, F=c.G: F(A(a, float))[0]; hd, jw = is_(HEAD) | is_(NECK_), is_(JAW)
    ln = lambda T, m: curve(A(T, float), m)
    def along_line(T, wide, long_, F=c.G, only=hd, gap=1.75, **kw):
        kw = dict(dict(depth=min(.011, .27 * wide[1]), lift=.26 * wide[1]), **kw)                       # a row along a line of the head; wide, long_: (first, last) in metres
        C = curve(A(T, float), 200); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))] * HU; a = long_[0]
        while a < s[-1] - long_[1] * .5: t = a / s[-1]; w, l = wide[0] + (wide[1] - wide[0]) * t, (long_[0] + (long_[1] - long_[0]) * t) * rng.uniform(.8, 1.2); k = min(198, int(np.searchsorted(s, a))); plate(F(C[k])[0], w, l, fw=(F(C[min(199, k + 4)]) - F(C[max(0, k - 4)]))[0] * kw.get('turn', 1), only=only, **{x: v for x, v in kw.items() if x != 'turn'}); a += l * gap
    lp, lw = A(skull.LIP)[:, [1, 2, 0]], A(skull.LOW)[:, [1, 2, 0]]
    along_line((lp[1:-1] + (.030, .030, 0))[::-1], (.028, .043), (.030, .056), over=.15, dome=.42, only=is_(HEAD)); along_line((lw[1:-1] + (.028, -.030, 0))[::-1], (.026, .040), (.030, .056), F=c.D, only=jw, over=.15, dome=.42)     # the lips' row above and below, larger to the back
    along_line([(.110, .215, 1.62), (.130, .235, 1.36), (.150, .255, 1.14), (.205, .290, .94)], (.026, .048), (.030, .055), over=.55, keel=.30); along_line([(.262, .315, .84), (.350, .345, .66), (.390, .340, .50), (.400, .300, .34)], (.050, .058), (.060, .070), over=.7, keel=.35)                 # from the nostril to the brow, over the brow
    along_line([(.055, .235, 1.56), (.055, .260, 1.30), (.060, .285, 1.02), (.075, .330, .80)], (.024, .044), (.028, .046), over=.45, dome=.25); along_line([(.335, .060, .74), (.385, .055, .56), (.425, .055, .36), (.445, .06, .18)], (.026, .040), (.030, .046), over=.4, keel=.25)                                        # beside the blade; the cheekbone
    along_line([(.150, -.345, 1.52), (.185, -.345, 1.22), (.220, -.345, .92), (.265, -.350, .60), (.320, -.350, .34)], (.024, .050), (.030, .058), F=c.D, only=jw, over=.6, keel=.35)                                                                                                                 # the jaw's lower edge
    for a, w in (((0, .40, .60), .060), ((.115, .395, .56), .052), ((.0, .395, .38), .064), ((.12, .390, .36), .056), ((.225, .365, .47), .046), ((.0, .37, .80), .050), ((.105, .355, .74), .044), ((.21, .37, .30), .044), ((0, .39, .17), .055)): plate(HP(a), w, w * 1.05, .30, .0, .30, depth=.011, only=hd, mid=a[0] == 0)     # the forehead's shield
    for a, w in (((.470, -.10, .20), .058), ((.455, -.21, .10), .050), ((.440, -.06, .33), .042), ((.430, -.19, .27), .046), ((.420, .13, .30), .040), ((.41, -.29, .20), .040), ((.455, -.02, .08), .044)): plate(HP(a), w, w * 1.08, .25, .12, .55, depth=.010, only=hd | jw)                                                    # a few great ones on the biting muscle
    # rows beside the spikes: neck, back, tail
    for a0, w0, up_ in ((7, .070, .30), (20, .080, .32), (35, .078, .32), (51, .068, .30), (67, .056, .26), (83, .046, .22)):       # raised, keeled scutes in rows, rough to the touch
        t = .16 + rng.uniform(0, .02)
        while t < .97: s, u_, _ = c.neck_R(t); u, o = c.ip(t, c.NU), c.ip(t, c.NC); g0 = np.radians(a0 + rng.uniform(-3, 3)); w = w0 * (1.15 - .45 * t) * rng.uniform(.82, 1.15); plate(o + A((1, 0, 0)) * np.sin(g0) * s + u * np.cos(g0) * u_, w, w * 1.25, .95, .55, .12, lift=w * up_, depth=min(.013, .16 * w), only=is_(NECK_)); t += w * 1.25 * 1.55 / 5.45
    for a0, w0 in ((.12, .085), (.30, .078), (.49, .066), (.68, .054)):
        a = 1.9 - rng.uniform(0, .05)
        while a > -2.3: w = w0 * rng.uniform(.80, 1.15); plate((a0, c.TT(a) + .05, a), w, w * 1.2, .95, .50, .12, lift=w * .27, depth=min(.012, .15 * w), only=is_(TRUNK)); a -= w * 1.2 * 1.62 / Z
    for a0, w0 in ((14, .078), (36, .068), (62, .052)):
        t = .012 + rng.uniform(0, .01)
        while t < .93: s, u_, _ = c.tr(t); o = c.tp(t); w = min(w0 * (1 - .72 * t), s * Z * .34) * rng.uniform(.85, 1.12); g0 = np.radians(a0); plate(o + (np.sin(g0) * s, np.cos(g0) * u_, 0), w, w * 1.4, .95, .42, .08, only=is_(TAIL_)); t += w * 1.4 * 1.62 / 10.3
    # broad plates below: throat to breast, breast to vent, under the tail
    t, k = .965, 0
    while t > .03: s, _, d_ = c.neck_R(t); u, o = c.ip(t, c.NU), c.ip(t, c.NC); l = (.052 + .072 * (1 - t)) * rng.uniform(.88, 1.12); w = s * Z * .46; bold = dict(lift=l * .33, depth=min(.015, .13 * l)); plate(o - u * d_, w, l, 1., 0., .08, only=is_(NECK_) | is_(TRUNK), mid=True, **bold); g0 = np.radians(180 - 40); plate(o + A((1, 0, 0)) * np.sin(g0) * s + u * np.cos(g0) * d_ , s * Z * .19, l * .96, .95, .05, .12, only=is_(NECK_) | is_(TRUNK), **bold); g0 = np.radians(180 - 63); t < .80 and plate(o + A((1, 0, 0)) * np.sin(g0) * s + u * np.cos(g0) * d_, s * Z * .13, l * .90, .95, .16, .14, only=is_(NECK_) | is_(TRUNK), **bold); t -= l * 1.58 / 5.45
    a = 1.75
    while a > -2.25: l = ip(a, (-2.2, .068), (0, .110), (1.7, .128)) * rng.uniform(.88, 1.12); w = c.W(a) * Z * .40; bold = dict(lift=l * .33, depth=min(.015, .13 * l)); plate((0, c.B(a) - .1, a), w, l, 1., 0., .08, only=is_(TRUNK), mid=True, **bold); plate((w / Z * 1.52, c.B(a) + .06, a - l * .4), w * .50, l * .95, .95, .05, .12, only=is_(TRUNK), **bold); plate((w / Z * 2.25, c.B(a) + .26, a - l * .8), w * .32, l * .88, .95, .16, .14, only=is_(TRUNK), **bold); a -= l * 1.58 / Z
    t = .01
    while t < .95: s, _, d_ = c.tr(t); l = ip(t, (0, .055), (1, .016)); plate(c.tp(t) - A((0, d_, 0)), s * Z * .50, l, 1., 0., .05, only=is_(TAIL_), mid=True); t += l * 1.58 / 10.3
    # across the toes and down the shin
    for Q in r.toes:
        C = curve(Q, 40); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; a = .10
        while a < s[-1] * .94: k = int(np.searchsorted(s, a)); l = .034 * rng.uniform(.85, 1.15); plate(C[k] + A((0, .1, 0)), .064, l, .95, 0., .16, lift=.011, depth=.008, fw=C[min(39, k + 2)] - C[max(0, k - 2)], only=is_(FOOT)); a += l * 1.55 / Z
    for a, b, m0, w0, l0 in ((r.at('lower_leg_L') * .30 + r.at('hind_foot_L') * .70, r.at('hind_foot_L'), LEG, .058, .046), (r.at('hind_foot_L'), r.tip[r.i('hind_foot_L')], FOOT, .062, .044)):      # broad plates down the front of shank and foot
        n = np.linalg.norm(b - a) * Z; e = .04; dn = unit(b - a); fr = unit(A((0, .2, 1.)) - dn * (A((0, .2, 1.)) @ dn))
        while e < n - .03: l = l0 * rng.uniform(.85, 1.15); plate(a + dn * e / Z + fr * .16, w0, l, .95, 0., .14, lift=.011, depth=.008, fw=dn, only=is_(m0)); e += l * 1.55
    np_ = len(PL); PL += [(-a[0], *a[1:3], -a[3], *a[4:]) for a in PL if a[15]]; PL = A(PL); PL[:, 15] = 0
    WP, WF, (f2, fl2, lab2, ar2), src, right = whole(P, F, f, (fl, A((-1, 1, 1.))), lab, ar); np.save(f'{W}/w.P.npy', WP.astype('f4')); np.save(f'{W}/w.F.npy', WF.astype('i4')); np.save(f'{W}/w.fields.npy', f2.astype('f4')); np.save(f'{W}/w.flow.npy', fl2.astype('f4')); np.save(f'{W}/plates.npy', PL.astype('f4')); np.savez(f'{W}/parts.npz', part=p, src=src, right=right, loc=L)
    WN = np.vstack([N, N[~(np.abs(P[:, 0]) < 1e-6)] * (-1, 1, 1)]); np.save(f'{W}/w.N.npy', WN.astype('f4'))
    # scars: an old fight on the left of the neck and the shoulder, a cut over the muzzle, small ones anywhere
    def scar(pts, w, d, side=1): C = A([U[snap(A(a, float))] * Z * (side, 1, 1) for a in curve(A(pts, float), 14)]); return f'{len(C)} {w} {d} ' + ' '.join('%.4f' % v for v in C.ravel())
    nk = lambda t, g0: (lambda s, u_, d_: c.ip(t, c.NC) + A((1, 0, 0)) * np.sin(np.radians(g0)) * s + c.ip(t, c.NU) * np.cos(np.radians(g0)) * (u_ if g0 < 90 else d_))(*c.neck_R(t)); SC = [scar([nk(.62 + k * .035, 40), nk(.56 + k * .035, 80), nk(.52 + k * .038, 125)], w, d) for k, w, d in ((0, .016, .006), (1, .020, .008), (2, .013, .005))]
    SC += [scar([HP((.165, .20, 1.40)), HP((.205, .08, 1.26)), HP((.215, -.02, 1.15))], .010, .004), scar([HP((.30, .02, .95)), HP((.33, -.02, .74))], .007, .003, -1), scar([HP((.42, .02, .24)), HP((.47, -.12, .16)), HP((.44, -.26, .16))], .012, .005, -1), scar([(1.2, 4.3, 1.5), (1.4, 3.9, 1.3), (1.5, 3.3, 1.2)], .022, .009), scar([(1.0, 3.6, -.2), (1.0, 3.1, -.6)], .015, .006, -1), scar([(1.1, 2.6, -1.4), (1.0, 2.2, -1.0)], .014, .006)]
    open(f'{W}/w.scars.txt', 'w').write('\n'.join(SC) + '\n'); print('FIELDS', len(WP), 'corners', len(WF), 'triangles', len(PL), 'plates', {k: int((p == k).sum()) for k in range(1, 11)}, 'size', f[:, SIZE].min().round(4), f[:, SIZE].max().round(4))


def unit_rows(X): return X / np.maximum(np.linalg.norm(X, axis=1, keepdims=True), 1e-9)


if __name__ == '__main__': main(sys.argv[1])
