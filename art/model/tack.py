"""The War Horse's cloth, saddle, armour and bridle. Every plate is a grid cut from a smooth surface around the body, so its UVs are
straight, its edges are lines, and coarser levels come out of the same functions (forge.LOD)."""
import math

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import forge as f
from forge import R, Part, Surf, curve, lerp, raysurf, resample, spline, ss

D = math.radians
Z = np.array([0, 0, 1.0])
CF = -0.66           # the cloth turns the corner around the chest from here (y)
CR = 0.42            # and around the haunches from here
ZC = 1.62            # the height the rays start from: the barrel's widest line
NF = 0.62; NM = CR - CF; NR = 0.66     # lengths given to front corner, side, rear corner
LEN = NF + NM + NR

GIRTH = [-8]            # degrees above the middle of the belly where the girth begins: under the armour. wild.py takes it up under the flap
BARE_HEAD = [False]     # no armour lies over the head (wild.py): the nose band goes all round, and the throat lash under the throat. Under one both end where it hides them


def frame(s):
    """Along the half body, s in metres from the middle of the chest: start point on the centre plane, and azimuth (0 forward, 90 left, 180 back)."""
    s = np.asarray(s, float)
    phi = np.where(s < NF, s / NF * 90, np.where(s < NF + NM, 90, 90 + (s - NF - NM) / NR * 90))
    y = np.where(s < NF, CF, np.where(s < NF + NM, CF + (s - NF), CR))
    return y, np.radians(phi)


def shell(T, s, e, offset, smooth=14, hold=0.0, flare=0.02, hug=None):
    """Points at stations s (n,) and e (n, m): e > 0 is an elevation in degrees from the widest line up, e < 0 metres hanging below it."""
    n, m = e.shape
    y, phi = frame(s)
    H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)
    O = np.zeros((n, m, 3)); O[..., 1] = y[:, None]
    el = np.radians(np.maximum(e, 0)); O[..., 2] = ZC + np.minimum(e, 0)
    DD = H[:, None] * np.cos(el)[..., None] + Z * np.sin(el)[..., None]
    r = np.empty((n, m))
    for i in range(n):
        for j in range(m):
            r[i, j] = T.far(O[i, j], DD[i, j], 1.2)
    r = f.fillnan(r)
    # what hangs keeps the widest reach above it and flares a little
    order = np.argsort(-e[0])
    run = None
    for j in order:
        h = e[:, j] < 0
        if run is not None:
            wide = np.maximum(r[:, j], run)
            r[:, j] = np.where(h, wide if hug is None else lerp(wide, r[:, j], hug), r[:, j])
        w = (np.abs(e[:, j]) < 25) | h
        run = np.where(w, r[:, j] if run is None else np.where(h, np.maximum(run, r[:, j]), r[:, j]), r[:, j] if run is None else run)
    q = f.blur(r, smooth)
    for _ in range(3):
        q = f.blur(np.maximum(q, r + hold), max(2, smooth // 4))
    q = f.blur(np.maximum(q, r + hold * .6), 2)
    off = offset(np.broadcast_to(s[:, None], e.shape), e) if callable(offset) else offset
    q = q + off + flare * np.clip(-e / .5, 0, 1.2)
    return O + DD * q[..., None]


# ================================================================================================ cloth
HEM = curve([0, .25, .45, .62, .73, .82, .90, 1.45, 1.58, 1.74, 1.90, 2.10, 2.25, LEN], [1.335, 1.30, 1.19, 1.125, 1.14, 1.27, 1.43, 1.43, 1.36, 1.20, 1.13, 1.12, 1.18, 1.27])
TOP = curve([0, .10, .23, .41, .53, NF, NF + .10, NF + .16], [24, 27, 36, 47, 51, 60, 82, 90])
DAG = 0.118


def cloth(T, K):
    p = Part('cloth', 'WH_Cloth', skin_cloth, mirror=True)
    end = LEN - NR * (15 / 90)                       # leave the tail free
    dags = int(end / DAG); per = 6 if f.LOD[0] > .8 else 4 if f.LOD[0] > .4 else 2 if f.LOD[0] > .15 else 1
    s = np.linspace(0, end, dags * per + 1); n = len(s)
    up = R(9, 3); dn = R(9, 3)
    top = np.where(s < NF + .16, TOP(s), 90.0)
    hem = HEM(s) - ZC
    a = np.linspace(0, 1, up + 1); b = np.linspace(0, 1, dn + 1)[1:]
    e = np.concatenate([top[:, None] * (1 - a[None]), hem[:, None] * b[None]], 1)
    # a dense copy for smoothness, then sampled
    mid = ss(.80, .92, s) * ss(1.66, 1.50, s)          # flat under the flanchard, no hem to see
    P = shell(T, s, e, lambda S_, E_: .011 - .003 * mid[:, None], smooth=6, hold=.004, flare=.030 * (1 - mid[:, None]), hug=mid)
    # folds: none on the body, deeper towards the hem
    y, phi = frame(s); H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)
    hang = np.clip(-e / .47, 0, 1) ** 1.35
    fold = .55 * np.sin(s * 2 * math.pi / .235 + 1.3 * np.sin(s * 3.1)) + .3 * np.sin(s * 2 * math.pi / .131 + .8)
    quiet = 1 - mid
    P += H[:, None] * (hang * (fold * .020 * quiet)[:, None] + hang * .004)[..., None]
    # under the armour it lies deeper, so a plate can shift over it
    s0, s1 = NF + (.225 - CF), LEN - NR * (22 / 90); zz = P[..., 2]
    deep = (ss(s0 + .02, s0 + .09, s) * ss(s1 - .004, s1 - .050, s))[:, None] * ss(1.415, 1.475, zz) * .030 + (ss(.66, .58, s))[:, None] * ss(1.50, 1.56, zz) * ss(1.86, 1.78, zz + .10 * ss(.30, 0, s)[:, None]) * .012
    lay = deep * np.clip(1.25 - np.maximum(e, 0) / 90, 0, 1); el_ = np.radians(np.maximum(e, 0)); P -= (H[:, None] * np.cos(el_)[..., None] + Z * np.sin(el_)[..., None]) * lay[..., None]
    # dagged hem: tongues with round ends
    t = (np.arange(n) % per) / per; tongue = np.sin(np.pi * t) ** .55
    cut = (1 - tongue) * .050 * (per > 1) * (1 - mid)
    ln = np.maximum(-(HEM(s) - ZC), .1)
    for k in range(1, dn + 1):
        w = ss(.72, 1.0, b[k - 1])
        P[:, up + k, 2] += cut * w
    # islands: v runs up from the hem in metres, so the border is a straight band
    d = np.linalg.norm(np.diff(P, axis=1), axis=-1); c = np.concatenate([np.zeros((n, 1)), np.cumsum(d, 1)], 1)
    full = c[:, -1:] + cut[:, None]; v = full - c - cut[:, None] * np.concatenate([np.zeros(up + 1), ss(.72, 1, b)])[None]
    h = float(full.max()); uv = np.stack([np.broadcast_to(s[:, None], v.shape), h - v], -1)
    keep = f.Surf(P, out=lambda q: q - np.stack([0 * q[..., 0], np.clip(q[..., 1], CF, CR), 0 * q[..., 2] + ZC], -1))
    fl = p._flip(P, keep.normals())
    p.grid(P, 'cloth', flip=fl, uv=uv, size=(end, h), top=[float(x) for x in (full - 0)[:, 0]], s=[float(x) for x in s])
    return P


# ================================================================================================ saddle
def seat_z(y):
    return curve([-.60, -.50, -.40, -.231, -.10, .0, .08, .14], [2.20, 2.150, 2.088, 2.062, 2.079, 2.118, 2.165, 2.20])(y)


def saddle(T, K):
    # --- pad under everything: quilted felt with a leather hem
    n, m = R(16, 5), R(10, 3)
    y = np.linspace(-.635, .165, 33); el = np.linspace(90, 17, 25)
    O = np.zeros((33, 25, 3)); O[..., 1] = y[:, None]; O[..., 2] = ZC
    e = np.radians(el); DD = np.zeros_like(O); DD[..., 0] = np.cos(e); DD[..., 2] = np.sin(e)
    away = lambda q: np.stack([q[..., 0], 0 * q[..., 0], q[..., 2] - ZC], -1)
    S = Surf(raysurf(T, O, DD, .030, 16, hold=.004), out=away)
    p = Part('pad', 'WH_Leather', skin_rib, mirror=True)
    W = lambda U, V: -.012 * np.clip(1 - np.minimum.reduce([U, 1 - U, (1 - V) * 1.0]) / .07, 0, 1) ** 2
    yy_ = y[:, None]; under = ss(-.535, -.500, yy_) * ss(.075, .040, yy_) * ss(38, 46, el)[None]                     # thin where the seat covers it
    S.P = S.P - S.normals() * (.016 * under)[..., None]
    p.plate(S.moved(W), n, m, 'pad', thick=.018, lip=.01, edges='uUV', kind='pad')

    # --- flaps: tooled leather over the ribs, where the rider's legs lie, with a corded edge
    y0, y1 = curve([0, .3, .75, 1], [-.525, -.555, -.530, -.42]), curve([0, .3, .75, 1], [.035, .055, .010, -.10])
    ga, gb = np.meshgrid(np.linspace(0, 1, 29), np.linspace(0, 1, 29), indexing='ij')
    e = np.radians(lerp(50, 3, gb)); O = np.zeros((29, 29, 3)); O[..., 1] = lerp(y0(gb), y1(gb), ga); O[..., 2] = ZC
    bul = .5 - np.abs(ga - .5)
    O[..., 2] += -.045 * ss(.55, 1, gb) * ss(0, .5, bul)
    DD = np.zeros_like(O); DD[..., 0] = np.cos(e); DD[..., 2] = np.sin(e)
    F = Surf(raysurf(T, O, DD, .036, 14, hold=.004), out=(1, 0, .4))
    p = Part('flap', 'WH_Leather', skin_rib, mirror=True)
    p.plate(F, R(8, 3), R(8, 3), 'flap', thick=.007, lip=.012, edges='uUV', kind='flap')
    A = np.linspace(.05, 1, 40); B = np.linspace(0, 1, 30)[1:-1]
    ln = np.concatenate([np.stack([0 * A, A], 1), np.stack([B, 0 * B + 1], 1), np.stack([0 * A + 1, A[::-1]], 1)])
    edge_bead('flap_cord', F.at(ln[:, 0], ln[:, 1]), F.normal(ln[:, 0], ln[:, 1]), skin_rib, .0055, mat='WH_Leather', n=26, isl='cord')

    # --- seat and skirts in one skin: down from the middle, over the thigh rolls, and out onto the flaps
    ny, ne = 45, 41
    yy = np.linspace(-.548, .088, ny); t = np.linspace(0, 1, ne); u = np.linspace(0, 1, ny)
    half = curve([-.548, -.40, -.231, -.05, .088], [.180, .185, .198, .215, .228])(yy)
    low = curve([0, .10, .24, .45, .66, .88, 1], [40, 32, 28.5, 31, 27, 31, 41])(u)        # the skirt's lower edge, degrees
    P = np.zeros((ny, ne, 3))
    for i, q in enumerate(yy):
        k = np.linspace(0, 1.45, 90); x = k * half[i]; side = curve([-.548, -.231, .088], [.120, .118, .130])(q); zc = seat_z(q)
        z = zc - side * k ** 2.1 + .010 * math.exp(-((q + .231) / .16) ** 2) * k ** 2 * (1 - np.minimum(k, 1))
        z = z + .020 * np.exp(-((q + .465) / .045) ** 2) * ss(.25, .8, k) + .016 * np.exp(-((q - .02) / .05) ** 2) * ss(.2, .8, k)
        an = np.degrees(np.arctan2(z - ZC, x)); rr = np.hypot(x, z - ZC); o = np.argsort(an)
        E_ = lerp(90., low[i], t); rs = np.interp(E_, an[o], rr[o])
        d = np.stack([np.cos(np.radians(E_)), 0 * E_, np.sin(np.radians(E_))], -1)
        rf = np.array([T.far((0, q, ZC), v) for v in d]) + .047; rs = np.maximum(rs, rf - .017)
        w = .022; r = (rs + rf + np.sqrt((rs - rf) ** 2 + w * w)) / 2
        r = np.where(E_ > 66, rs, lerp(r, rs, ss(52, 66, E_)))
        P[i] = np.array([0, q, ZC]) + d * r[:, None]
    P = lerp(P, f.blur(P, 4), (ss(.35, .6, t))[None, :, None])
    S = Surf(P, out=(0, 0, 1))
    p = Part('seat', 'WH_Leather', skin_saddle, mirror=True)
    p.plate(S, R(14, 4), R(12, 4), 'seat', thick=.012, lip=.012, edges='uUV', kind='seat')
    B = np.linspace(0, 1, 60)
    edge_bead('seat_cord', S.at(B, 0 * B + 1), S.normal(B, 0 * B + 1), skin_saddle, .0055, mat='WH_Leather', n=20, isl='cord')

    # --- pommel and cantle: padded towards the rider, steel outside, a thick wrapped roll along the edge
    def bow(name, outer, inner, yf, lean, wrap, thick, pad, front):
        N = 33; o = spline(np.array(outer, float), N); i_ = spline(np.array(inner, float), N)
        rad = np.linspace(0, 1, 11)
        G = o[:, None] * (1 - rad)[None, :, None] + i_[:, None] * rad[None, :, None]     # x, z from the outer edge inwards
        x, z = G[..., 0], G[..., 1]
        base = yf + lean * (z - 1.95) / .4 + wrap * (x / .25) ** 2
        belly = np.sin(np.pi * np.clip(rad * .88 + .06, 0, 1))[None] ** .6
        s_ = -1 if front else 1                                   # the outside looks this way along y
        A = np.stack([x, base + s_ * thick * (.6 + .4 * belly), z], -1); B = np.stack([x, base - s_ * (thick * .5 + pad * belly), z], -1)
        n, m = R(13, 5), R(5, 2)
        q = Part(f'{name}_metal', 'WH_Steel', skin_saddle, mirror=True); q.plate(Surf(A, out=(0, s_, .1)), n, m, f'{name}_metal', thick=.004, lip=.004, edges='', kind='bow')
        q = Part(f'{name}_pad', 'WH_Leather', skin_saddle, mirror=True); q.plate(Surf(B, out=(0, -s_, .1)), n, R(6, 2), f'{name}_pad', thick=.004, lip=.004, edges='', kind='wrap')
        up = np.gradient(o, axis=0); up = np.stack([-up[:, 1], 0 * up[:, 0], up[:, 0]], -1); up *= np.sign((up * np.stack([o[:, 0], 0 * o[:, 0], o[:, 1] - 1.9], -1)).sum(1))[:, None]; up /= np.linalg.norm(up, axis=1, keepdims=True); up[0] = (0, 0, 1)
        C = (A[:, 0] + B[:, 0]) / 2 - up * .008
        r = Part(f'{name}_roll', 'WH_Leather', skin_saddle, mirror=True)
        ro = resample(np.concatenate([C, up], 1), R(17, 6)); uq = ro[:, 3:] / np.linalg.norm(ro[:, 3:], axis=1, keepdims=True)
        a = np.linspace(-.5, math.pi + .5, 9 if f.LOD[0] > .8 else 7 if f.LOD[0] > .4 else 4); sz = .024
        r.sweep(ro[:, :3], np.stack([np.cos(a) * sz * 1.05, np.sin(a) * sz], 1), 'roll', up=uq, scale=lerp(1.0, .78, np.linspace(0, 1, len(ro)) ** 2))
        # the brass rim inside the roll, a second one along the arch, and studs
        b = Part(f'{name}_bead', 'WH_Brass', skin_saddle, mirror=True); dy = np.array([0, float(s_), 0])
        edge = lambda c: np.stack([A[:, c, 0], A[:, c, 1], A[:, c, 2]], -1)
        b.tube(resample(edge(2) + dy * .001, R(15, 5)), .0062, 5, 'trim', up=np.array([0, 0, 1.0]))
        b.tube(resample(edge(10) + dy * .001, R(13, 5)), .0080, 6, 'trim', up=np.array([0, 0, 1.0]))
        for k in (3, 9, 15, 21, 27):
            b.rivet(A[k, 6], dy, .0095, .007, 8)
        return A, B
    pom = bow('pommel', [(0, 2.345), (.075, 2.337), (.140, 2.298), (.190, 2.215), (.224, 2.110), (.254, 2.000), (.282, 1.900), (.306, 1.815)],
              [(0, 2.155), (.050, 2.145), (.095, 2.108), (.135, 2.050), (.168, 1.990), (.200, 1.935), (.226, 1.870), (.250, 1.800)], -.585, -.045, .045, .013, .020, True)
    can = bow('cantle', [(0, 2.345), (.095, 2.337), (.170, 2.298), (.225, 2.220), (.256, 2.115), (.276, 2.010), (.296, 1.910), (.314, 1.830)],
              [(0, 2.130), (.060, 2.120), (.115, 2.085), (.160, 2.035), (.195, 1.980), (.222, 1.930), (.244, 1.870), (.262, 1.810)], .118, .055, -.100, .013, .026, False)
    # a hook at the pommel's top holds the reins
    b = Part('hook', 'WH_Brass', skin_saddle)
    b.lathe((0, -.632, 2.280), (0, -1, .15), [(.021, 0), (.021, .006), (.012, .010), (.010, .026), (.016, .030), (.013, .040), (0, .043)], 10, 'boss_s')

    # --- girth: two straps under the belly
    for k, yy in enumerate((-.435, -.33)):
        th = np.linspace(GIRTH[0], -90, 33); pts = []
        for a in th:
            d = np.array([math.cos(D(a)), 0, math.sin(D(a))]); pts.append([0, yy, ZC] + d * (T.far((0, yy, ZC), d) + .014))
        pts = np.array(pts); pts = f.blur(pts[:, None], 6)[:, 0]; pts[-1, 0] = 0
        q = resample(pts, R(14, 5)); up = q - np.array([0, yy, 1.55]); up /= np.linalg.norm(up, axis=1, keepdims=True)
        g = Part(f'girth{k}', 'WH_Leather', skin_rib, mirror=True)
        g.strap(q, up, .058, .006, 'strapw', caps=False)
    for y_ in (-.45, -.40, -.30, -.231, -.15, 0.):
        i = int(round((y_ + .548) / .636 * (ny - 1))); print('SEATW', y_, 'dip', round(P[i, 0, 2], 3), {h: round(float(np.interp(-h, -P[i, :, 2], P[i, :, 0])), 3) for h in (1.95, 1.9, 1.85, 1.8)})
    return dict(F=F, S=S, pommel=pom, cantle=can)


def stirrup(T, K, F):
    top = np.array([.305, -.40, 1.885])
    # the leather hangs from the tree, under the skirt and over the flap, and falls free from the widest rib
    pts = np.array([[.255, -.40, 1.880], [.296, -.400, 1.832], [.345, -.401, 1.778], [.398, -.403, 1.705], [.442, -.407, 1.620], [.488, -.411, 1.558]])
    q = spline(pts, R(10, 4)); up = np.gradient(q, axis=0); up = np.stack([-up[:, 2], 0 * up[:, 0], up[:, 0]], -1); up /= np.linalg.norm(up, axis=1, keepdims=True)
    s = Part('leathers', 'WH_Leather', skin_stirrup, mirror=True)
    s.strap(q, up, .036, .007, 'strap')
    s.strap(q[: max(3, len(q) * 6 // 10)] + up[: max(3, len(q) * 6 // 10)] * .007, up[: max(3, len(q) * 6 // 10)], .030, .005, 'strap', uoff=.31)
    m = Part('stirrup', 'WH_Steel', skin_stirrup, mirror=True)
    c = np.array([.540, -.42, 1.412]); a = np.array([.496, -.412, 1.560])
    ax = c - a; ax /= np.linalg.norm(ax); wd = np.cross(np.array([0, 1.0, 0]), ax); wd /= np.linalg.norm(wd)
    if wd[0] < 0:
        wd = -wd
    fw = np.array([0, -1.0, 0])
    h = np.linalg.norm(c - a)
    arch = [(-.069, 1.0), (-.071, .80), (-.064, .52), (-.045, .24), (-.020, .06), (0, .0), (.020, .06), (.045, .24), (.064, .52), (.071, .80), (.069, 1.0)]
    P = np.array([a + wd * x + ax * h * t for x, t in arch]); P = spline(P, R(16, 6))
    out = P - (a + ax * h * .6); out /= np.linalg.norm(out, axis=1, keepdims=True)
    k = np.linspace(0, 1, len(P)); sc = 1 + .9 * np.abs(2 * k - 1) ** 3
    prof = [(-.011, -.003), (-.011, .003), (-.004, .006), (.004, .006), (.011, .003), (.011, -.003), (-.011, -.003)]
    m.sweep(P, prof, 'rod', up=out, scale=sc)
    # tread: a broad plate, slightly dished, with cut-outs painted in
    tx = np.linspace(-.073, .073, R(6, 2) + 1); ty = np.linspace(-.036, .036, 3)
    G = np.array([[c + wd * x + fw * y * (1 - .35 * (x / .073) ** 2) + ax * (.002 - .006 * (1 - (x / .073) ** 2)) for y in ty] for x in tx])
    S = Surf(G, out=-ax); m.plate(S, R(6, 2), 2, 'tread', thick=.008, lip=.02, kind='tread')
    m.grid(G[:, ::-1] + ax * .008, 'tread', flip=not m._flip(G[:, ::-1], np.broadcast_to(-ax, G.shape)))
    m.lathe(a - ax * .012, wd * 0 + fw, [(.016, -.010), (.016, .010), (.009, .014), (0, .015)], 8, 'boss_s')
    # buckle on the leather
    buckle(q[len(q) // 2] + up[len(q) // 2] * .013, up[len(q) // 2], q[-1] - q[0], .052, .044, skin_stirrup)


def buckle(c, n, along, w, h, skin, mirror=True):
    """A brass frame with a prong, standing on a strap."""
    if f.LOD[0] < .3:
        return
    n = np.asarray(n, float); n = n / np.linalg.norm(n); t = np.asarray(along, float); t = t - n * (t @ n); t /= np.linalg.norm(t); s = np.cross(n, t)
    b = Part('buckle', 'WH_Brass', skin, mirror=mirror)
    r = .3
    P = [c + s * x * w / 2 + t * y * h / 2 for x, y in ((-1, -1 + r), (-1 + r, -1), (1 - r, -1), (1, -1 + r), (1, 1 - r), (1 - r, 1), (-1 + r, 1), (-1, 1 - r))]
    b.sweep(np.array(P), [(-.005, 0), (-.0035, .005), (.0035, .005), (.005, 0)], 'trim', up=np.broadcast_to(n, (8, 3)), closed=True)
    b.sweep(np.array([c - t * h * .5 + n * .005, c + n * .008, c + t * h * .52 + n * .005]), [(-.0035, -.002), (0, .003), (.0035, -.002)], 'trim', up=n)


# ================================================================================================ armour
def bosses(p, n, r, spike, skin, mirror=True):
    """A round boss: steel dome on a brass ring, optionally spiked."""
    p = np.asarray(p, float); n = np.asarray(n, float)
    b = Part('boss_ring', 'WH_Brass', skin, mirror=mirror)
    b.lathe(p, n, [(r, -.012), (r, .004), (r * .93, .010), (r * .80, .008), (r * .74, .004)], 18, 'boss_ring')
    s = Part('boss_dome', 'WH_Steel', skin, mirror=mirror)
    prof = [(r * .78, .004), (r * .72, .018), (r * .52, .036), (r * .30, .046)]
    prof += [(r * .22, .050), (r * .20, .058), (r * .11, spike * .6), (0, spike)] if spike else [(0, .052)]
    s.lathe(p, n, prof, 16, 'boss_dome', uvscale=.10)
    if spike:
        b.lathe(p + n * .046, n, [(r * .27, 0), (r * .29, .007), (r * .22, .013)], 12, 'boss_s')
    for k in range(6 if f.LOD[0] > .4 else 0):
        a = k * math.pi / 3 + .3; u = np.cross(n, Z); u /= np.linalg.norm(u); v = np.cross(n, u)
        b.rivet(p + (u * math.cos(a) + v * math.sin(a)) * r * .865 + n * .009, n, .0065)


def edge_bead(name, line, up, skin, r=.0075, mat='WH_Brass', mirror=True, n=16, scale=None, isl='trim'):
    if f.LOD[0] < .15:                                   # a hair's breadth at that distance
        return None
    b = Part(name, mat, skin, mirror=mirror)
    q = resample(np.concatenate([line, up], 1), R(n, 4)); u = q[:, 3:]; u /= np.maximum(np.linalg.norm(u, axis=1, keepdims=True), 1e-9)
    a = np.linspace(-.75, math.pi + .75, 5 if f.LOD[0] > .4 else 4)
    prof = np.stack([np.cos(a) * r, np.sin(a) * r], 1)
    b.sweep(q[:, :3], prof, isl, up=u, scale=scale)
    return b


def rivets(p, S, us, vs, r=.0065, d=.0):
    P, N = f.path_on(S, us, vs, d)
    for a, n in zip(P, N):
        p.rivet(a, n, r)


def peytral(T, K):
    """The breastplate: a keeled main plate and two lames below it that slide over each other."""
    n, m = 49, 33
    phi = np.linspace(0, 102, n); t = np.linspace(0, 1, m)
    top = curve([0, 10, 24, 42, 62, 82, 102], [1.765, 1.782, 1.835, 1.890, 1.905, 1.875, 1.825])(phi)
    bot = curve([0, 10, 24, 42, 62, 82, 102], [1.420, 1.440, 1.474, 1.505, 1.550, 1.630, 1.725])(phi)

    g = K['cloth']; a_, b_ = g.shape[:2]; q = np.arange(a_ * b_).reshape(a_, b_); drape = BVHTree.FromPolygons(g.reshape(-1, 3).tolist(), np.stack([q[:-1, :-1], q[1:, :-1], q[1:, 1:], q[:-1, 1:]], -1).reshape(-1, 4).tolist())

    def surf(z0, z1, off, smooth=20, over=None, flare=0.):
        zz = lerp(z0[:, None], z1[:, None], t[None]); a = np.radians(phi)
        O = np.zeros((n, m, 3)); O[..., 1] = CF; O[..., 2] = zz
        DD = np.repeat(np.stack([np.sin(a), -np.cos(a), 0 * a], -1)[:, None], m, 1)
        o = off(np.broadcast_to(phi[:, None], (n, m)), np.broadcast_to(t[None], (n, m)))
        P = raysurf(T, O, DD, 0.0, smooth, hold=.010, convex=True) + DD * o[..., None]
        if over is not None:                             # the cloth hangs from the widest part of the chest: a lame below that stays outside it
            r = ((P - O) * DD).sum(-1); need = np.zeros((n, m))
            for i in range(n):
                for j in range(m):
                    d = Vector(DD[max(i, 1), j]); h = drape.ray_cast(Vector(O[i, j]) + d * 1.2, -d, 1.2); need[i, j] = 1.2 - h[3] + over - r[i, j] if h[0] is not None else 0
            reach = r + np.maximum(need, 0)
            for j in range(1, m):                        # and hangs on from there, hardly turning in, also where the cloth has ended
                reach[:, j] = np.maximum(reach[:, j], reach[:, j - 1] - .0007)
            need = reach - r
            for _ in range(3):
                need = np.maximum(f.blur(need, 4), need)
            P = P + DD * (f.blur(need, 4) + flare * t[None] ** 1.3 * ss(98, 70, phi)[:, None])[..., None]     # and stands off at the bottom: room for the knees, not where the lames run out at the sides
        return Surf(P, out=lambda q: q - np.array([0, CF, 1.6]))
    def lap(P, Q, gap=.011):
        """Push the plate P out until its lower part lies over the top of the plate Q below it, fading out upwards. Same angles in both."""
        a = np.radians(phi); D_ = np.stack([np.sin(a), -np.cos(a), 0 * a], -1)[:, None]; C = np.array([0, CF, 0]); rp, rq = [((G - C) * D_).sum(-1) for G in (P, Q)]; need = np.zeros((n, m))
        for i in range(n):
            z = P[i, :, 2]; rq_ = np.interp(z, Q[i, ::-1, 2], rq[i, ::-1]); e = np.maximum(rq_ + gap - rp[i], 0) * (z <= Q[i, 0, 2]); k = np.nonzero(z <= Q[i, 0, 2])[0]; need[i] = np.where(z > Q[i, 0, 2], (e[k[0]] if len(k) else 0) * ss(.11, 0, z - Q[i, 0, 2]), e)
        for _ in range(3):
            need = np.maximum(f.blur(need, 3), need)
        return P + D_ * f.blur(need, 2)[..., None], [round(float(v), 3) for v in need.max(1)[::8]]
    keel = lambda p, h, w: h * np.clip(1 - p / w, 0, 1) ** 1.25
    base = lambda p: .026 + .010 * np.exp(-((p - 48) / 26) ** 2)
    flute = lambda p, v: .0045 * np.sin(np.clip((p - 12) / 62, 0, 1) * math.pi * 7) ** 2 * ss(12, 20, p) * ss(80, 66, p) * ss(.98, .55, v) * ss(.02, .2, v)
    S = surf(top, bot, lambda p, v: base(p) + keel(p, .064, 30) * (.55 + .45 * np.sin(math.pi * np.clip(v * .9 + .1, 0, 1))) + flute(p, v) + .012 * ss(.12, 0, v))
    # two lames hang below it, each with its top under the plate above
    LA, prev = [], bot
    for k in range(2):
        z0 = prev + .040; z1 = prev - .060 * ss(96, 30, phi) - .004
        LA.append(surf(z0, z1, lambda p, v, k=k: base(p) - .013 - .009 * k + keel(p, .058, 30) + .010 * v, 20, (.028, .022)[k], (.010, .042)[k])); prev = z1
    P0, d0 = lap(LA[0].P, LA[1].P); LA[0] = Surf(P0, out=lambda q: q - np.array([0, CF, 1.6])); P1, d1 = lap(S.P, P0); S = Surf(P1, out=lambda q: q - np.array([0, CF, 1.6])); print('LAP', d0, d1)
    p = Part('peytral', 'WH_Steel', skin_peytral, mirror=True)
    U = np.concatenate([np.linspace(0, .10, R(3, 1) + 1), np.linspace(.10, 1, R(17, 4) + 1)[1:]])
    p.plate(S, 0, R(10, 3), 'peytral', thick=.006, lip=.022, u=U, edges='UvV', kind='peytral')
    A = np.linspace(0, 1, 60)
    edge_bead('peytral_top', S.at(A, 0 * A), S.normal(A, 0 * A), skin_peytral, .0095, n=26)
    edge_bead('peytral_side', S.at(0 * A + 1, A), S.normal(0 * A + 1, A), skin_peytral, .0075, n=9)
    swing = skin_lame(S.at(A, 0 * A + 1))
    for k, L in enumerate(LA):
        q = Part(f'peytral_lame{k}', 'WH_Steel', swing, mirror=True)
        q.plate(L, 0, R(3, 1), f'peytral_lame{k}', thick=.005, lip=.020, u=U, edges='UV', kind='lame')
        edge_bead(f'lame_edge{k}', L.at(A, 0 * A + 1), L.normal(A, 0 * A + 1), swing, .0065, mat='WH_Brass' if k else 'WH_Steel', n=24)
    r = Part('peytral_rivets', 'WH_Brass', skin_peytral, mirror=True)
    rivets(r, S, np.linspace(.10, .96, 11), np.full(11, .072)); rivets(r, S, np.linspace(.08, .95, 9), np.full(9, .955), .008)
    bosses(S.at(.445, .47), S.normal(.445, .47), .088, .118, skin_peytral)
    # what holds it: a strap to the saddle each side, over the shoulder
    a = S.at(.93, .22); F = K['F']; b = K['pommel'][0][20, 4]
    pts = [a + S.normal(.93, .22) * .004]
    for w in (.33, .66):
        c = lerp(a, b, w); nr = T.nearest(c); pts.append(np.array(nr[0]) + np.array(nr[1]) * .040)
    pts.append(b + np.array([.030, .012, -.02]))
    q = spline(np.array(pts), R(8, 3)); up = np.array([np.array(T.nearest(v)[1]) for v in q])
    s = Part('breast_strap', 'WH_Leather', skin_rib_shoulder, mirror=True); s.strap(q, up, .042, .007, 'strapw')
    k = max(1, len(q) // 3); buckle(q[k] + up[k] * .008, up[k], q[-1] - q[0], .058, .046, skin_rib_shoulder)
    return S


FLANK = {}


def flanchard(T, K):
    """Three plates under the rider's foot, hung from the flaps."""
    seg = [(-.470, -.185), (-.225, .100), (.060, .375)]
    top = curve([-.47, -.30, -.05, .20, .375], [1.556, 1.572, 1.572, 1.560, 1.520]); bot = curve([-.47, -.38, -.18, .10, .27, .375], [1.372, 1.318, 1.285, 1.300, 1.350, 1.425])
    out = {}
    for k in (0, 2, 1):
        y = np.linspace(*seg[k], 29); t = np.linspace(0, 1, 21)
        zz = lerp(top(y)[:, None], bot(y)[:, None], t[None])
        O = np.zeros((29, 21, 3)); O[..., 1] = y[:, None]; O[..., 2] = np.maximum(zz, 1.42)
        DD = np.zeros_like(O); DD[..., 0] = 1
        P = raysurf(T, O, DD, 0, 20, hold=.004); P[..., 2] = zz
        lift = .024 if k == 1 else .017
        rib = .006 * np.exp(-((t - .5) / .06) ** 2)[None] * np.ones((29, 1))
        P[..., 0] = np.minimum(P[..., 0] + lift + rib, .437)
        P[..., 0] -= .10 * np.clip(1.42 - zz, 0, 1)          # tuck the lower edge in under the belly line
        S = Surf(P, out=(1, 0, 0)); out[k] = S; mid_ = S.P.reshape(-1, 3)[::7]
        rib_ = lambda K, V, mid_=mid_: np.repeat(skin_plate(K, mid_)[:1], len(V), 0)
        FLANK[k] = rib_
        p = Part(f'flanchard{k}', 'WH_Steel', rib_, mirror=True)
        p.plate(S, R(9, 2), R(6, 2), f'flanchard{k}', thick=.005, lip=.020, edges='uUvV', kind='flanchard')
        A = np.linspace(0, 1, 40)
        edge_bead(f'fl_bot{k}', S.at(A, 0 * A + 1), S.normal(A, 0 * A + 1), rib_, .0075, n=10)
        edge_bead(f'fl_top{k}', S.at(A, 0 * A), S.normal(A, 0 * A), rib_, .0055, mat='WH_Steel', n=8)
        r = Part(f'fl_riv{k}', 'WH_Brass', rib_, mirror=True)
        rivets(r, S, np.full(4, .075 if k != 0 else .06), np.linspace(.14, .86, 4)); rivets(r, S, np.full(4, .93), np.linspace(.14, .86, 4))
        # hangers
        for u in ((.30, .72) if k == 1 else (.26,) if k == 2 else (.55,)):
            a = S.at(u, .10); yy = a[1]
            c, d = [np.array(T.nearest((.5, yy, z))[0]) for z in (1.70, 1.86)]; pts = np.array([a + [.004, 0, 0], [lerp(a[0], c[0] + .036, .45) + .004, yy, 1.62], [c[0] + .034, yy, 1.70], [lerp(c[0], d[0], .5) + .026, yy, 1.78], [d[0] + .014, yy, 1.86]])      # up under the pad's edge, which carries it
            q = spline(pts, R(6, 3)); h = Part('hanger', 'WH_Leather', rib_, mirror=True); h.strap(q, np.broadcast_to([1.0, 0, .15], q.shape), .034, .006, 'strap')
            buckle(q[1] + np.array([.008, 0, 0]), (1, 0, .1), (0, 0, 1), .046, .036, rib_)
    return out


def crupper(T, K):
    """Overlapping plates over the croup and haunches: each upper one lies over the lower, and a ridged spine plate closes the top."""
    s0 = NF + (.225 - CF); s1 = LEN - NR * (22 / 90); n = 53
    bands = [(84, 47, .036), (53, 17, .032), (24, -.10, .028), (-.055, -.235, .024)]
    A = np.linspace(0, 1, 60)
    for k, (e0, e1, off) in enumerate(bands):
        s = np.linspace(s0 + .012 * k, s1 + .012 * k, n); t = np.linspace(0, 1, 21)
        u = (s - s[0]) / (s[-1] - s[0])
        scal = 3.2 if k < 3 else 0
        lo = np.full(n, float(e1))
        # lower edges swing in shallow points; the last lame is cut away towards the flank
        wave = np.abs(np.sin(u * math.pi * 3.5))
        if e1 > 0:
            lo = lo - 3.0 * wave
        else:
            lo = lo - .020 * wave + (.075 * ss(.30, 0, u) if k == 3 else .035 * ss(.22, 0, u))
        to_m = lambda e: np.where(e > 0, np.radians(np.maximum(e, 0)) * .42, e)          # one axis for degrees and metres
        a, b = to_m(np.full(n, float(e0))), to_m(lo)
        x = lerp(a[:, None], b[:, None], t[None]); e = np.where(x > 0, np.degrees(x / .42), x)
        P = shell(T, s, e, lambda S_, E_, off=off: off + 0 * E_, smooth=18, hold=.006, flare=.03)
        S = Surf(P, out=lambda q: q - np.stack([0 * q[..., 0], np.clip(q[..., 1], CF, CR - .1), 0 * q[..., 2] + ZC - .1], -1))
        S = S.moved(lambda U, V: .012 * V + .0045 * np.exp(-((V - .80) / .05) ** 2))
        p = Part(f'crupper{k}', 'WH_Steel', skin_crupper(k), mirror=True)
        p.plate(S, R(20, 5), R(5, 2), f'crupper{k}', thick=.006, lip=.024, edges='uUV', kind='crupper')
        edge_bead(f'cr_edge{k}', S.at(A, 0 * A + 1), S.normal(A, 0 * A + 1), skin_crupper(k), .0075, n=30)
        edge_bead(f'cr_front{k}', S.at(0 * A, A), S.normal(0 * A, A), skin_crupper(k), .0060, mat='WH_Steel', n=6)
        edge_bead(f'cr_back{k}', S.at(0 * A + 1, A), S.normal(0 * A + 1, A), skin_crupper(k), .0070, n=6)
        r = Part(f'cr_riv{k}', 'WH_Brass', skin_crupper(k), mirror=True)
        rivets(r, S, np.linspace(.05, .96, 12), np.full(12, .70), .0068)
        if k == 1:
            bosses(S.at(.56, .42), S.normal(.56, .42), .068, 0, skin_crupper(k))
        if k == 0:
            top = S
    # spine plate: rests on the crupper's upper edges, then comes down onto the croup before the tail
    def dorsal(y, half, z_of, name, skin, nu, bead, front=True):
        a = np.linspace(0, 1, 13); P = np.zeros((len(y), 13, 3))
        for i, v in enumerate(y):
            P[i] = np.stack([a * half[i], np.full(13, v), z_of(v, a, half[i])], -1)
        P = f.blur(P, 2); P[:, 0, 0] = 0                 # smoothing must not pull the two halves apart
        S = Surf(P, out=(0, 0, 1)); p = Part(name, 'WH_Steel', skin, mirror=True); p.plate(S, nu, R(5, 2), name, thick=.006, lip=.016, edges='uUV', kind='spine')
        edge_bead(bead + '_edge', S.at(A, 0 * A + 1), S.normal(A, 0 * A + 1), skin, .007, n=14); edge_bead(bead + '_end', S.at(0 * A + 1, A), S.normal(0 * A + 1, A), skin, .008, n=5)
        if front:
            edge_bead(bead + '_front', S.at(0 * A, A), S.normal(0 * A, A), skin, .006, n=5)
        return S, P
    tops = {}

    def top_z(x, v):
        k = (round(float(x), 4), round(float(v), 4))
        if k not in tops:
            tops[k] = T.full.far((max(k[0], .002), k[1], ZC), (0, 0, 1)) + ZC          # exactly on the middle a ray slips through the seam
        return tops[k]
    y = np.linspace(.205, .700, 31); zt = f.blur(f.fillnan(np.array([[top_z(0, v)] for v in y])), 6)[:, 0]

    def on_croup(v, a, h):
        c = np.interp(v, y, zt); w = ss(.50, .68, v); side = np.array([top_z(q, v) for q in a * h]); side = np.minimum(side, c)
        high = .5 * side + .5 * (c - .10 * a ** 2 * h / .085) + .050; low = .35 * side + .65 * (c - .030 * a ** 2) + .043
        return high * (1 - w) + low * w + .016 * (1 - .35 * w) * np.clip(1 - a * 2.2, 0, 1)
    S, P = dorsal(y, curve([.205, .45, .62, .700], [.092, .085, .074, .068])(y), on_croup, 'spine_plate', skin_spine, R(12, 4), 'sp')
    r = Part('sp_riv', 'WH_Brass', skin_spine, mirror=True); rivets(r, S, np.linspace(.08, .92, 7), np.full(7, .80), .0075)
    # tail lame: slides out from under the spine plate, closes round the dock and goes along when the tail lifts
    y2 = np.linspace(.655, .822, 15); crown = curve([.655, .70, .76, .822], [2.133, 2.128, 2.121, 2.111]); foot = curve([.655, .70, .75, .80, .822], [2.110, 2.092, 2.058, 2.026, 2.012])

    def round_dock(v, a, h):
        c, e = crown(v), foot(v); return e + (c - e) * (np.sqrt(1 - (.965 * a) ** 2) - np.sqrt(1 - .965 ** 2)) / (1 - np.sqrt(1 - .965 ** 2)) + .008 * np.clip(1 - a * 2.4, 0, 1)
    DOCK[:] = [lambda y_, a: round_dock(np.clip(y_, .655, .822), a, 0), curve([.655, .75, .822], [.070, .078, .076])]
    S2, _ = dorsal(y2, curve([.655, .75, .822], [.070, .078, .076])(y2), round_dock, 'tail_lame', skin_tail_lame, R(7, 3), 'tl', front=False)
    r = Part('tl_riv', 'WH_Brass', skin_tail_lame, mirror=True); rivets(r, S2, np.linspace(.35, .85, 3), np.full(3, .62), .0065)
    # straps to the cantle
    pts = np.array([[.060, .150, 2.150], [.062, .20, 2.150], P[3, 9] + [0, 0, .010], P[5, 9] + [0, 0, .008]]); q = spline(pts, R(6, 3))
    s = Part('crupper_strap', 'WH_Leather', skin_croup_strap, mirror=True); s.strap(q, np.broadcast_to(Z, q.shape), .034, .006, 'strap')
    buckle(q[len(q) // 2] + Z * .008, Z, q[-1] - q[0], .046, .040, skin_spine)
    return top


# ================================================================================================ neck and head
def neck_axis(T):
    """Centre line of the neck from the withers to the poll, and how the crest runs."""
    ax = spline(np.array([[0, -.70, 1.86], [0, -.92, 2.02], [0, -1.12, 2.18], [0, -1.32, 2.34], [0, -1.47, 2.47]]), 60)
    tan = np.gradient(ax, axis=0); tan /= np.linalg.norm(tan, axis=1, keepdims=True)
    up = np.cross(np.array([1.0, 0, 0]), tan); up *= np.sign(up[:, 2:3])
    return ax, tan, up


def crinet(T, K):
    ax, tan, up = neck_axis(T)
    L = 60; count = 6
    for k in range(count):
        a, b = 7 + k * 8.0, 7 + k * 8.0 + 12.4
        i = np.clip(np.linspace(a, b, 17), 0, L - 1)
        g = lambda A: np.stack([np.interp(i, np.arange(L), A[:, c]) for c in range(3)], 1)
        C, U_ = g(ax), g(up)
        span = curve([0, 5], [64, 58])(k); th = np.linspace(0, 1, 21)
        O = np.repeat(C[:, None], 21, 1); w = np.linspace(0, 1, 17)
        # the lower ends come to a rounded point
        reach = span * (1 - .20 * (2 * w - 1) ** 2)
        ang = np.radians(reach[:, None] * th[None])
        DD = np.sin(ang)[..., None] * np.array([1.0, 0, 0]) + np.cos(ang)[..., None] * U_[:, None]
        P = raysurf(T, O, DD, .016, 12, hold=.006, reach=.7)
        S = Surf(P, out=lambda q, O=O: q - O).moved(lambda u, v: .012 * (1 - u) + .018 * np.clip(1 - v * 5, 0, 1) ** 1.2 + .004 * np.exp(-((u - .16) / .05) ** 2))
        g_ = np.linspace(0, 1, 25); K.setdefault('crinet', []).append(S.at(np.repeat(g_, 25), np.tile(g_, 25)).reshape(25, 25, 3))
        p = Part(f'crinet{k}', 'WH_Steel', skin_crinet(k), mirror=True)
        p.plate(S, R(4, 2), R(8, 3), 'crinet', thick=.005, lip=.016, edges='uUV', kind='crinet')
        A = np.linspace(0, 1, 40)
        edge_bead(f'cn_edge{k}', S.at(0 * A, A), S.normal(0 * A, A), skin_crinet(k), .0065, n=8)
        edge_bead(f'cn_end{k}', S.at(A, 0 * A + 1), S.normal(A, 0 * A + 1), skin_crinet(k), .0055, mat='WH_Steel', n=5)
        r = Part(f'cn_riv{k}', 'WH_Brass', skin_crinet(k), mirror=True); rivets(r, S, np.full(3, .30), (.30, .60, .90), .006)


POLL = np.array([0, -1.565, 2.575]); NOSE = np.array([0, -2.035, 2.215])
HX = (NOSE - POLL) / np.linalg.norm(NOSE - POLL); HN = np.array([0, HX[2], -HX[1]]); HN = HN if HN[1] < 0 else -HN
HLEN = float(np.linalg.norm(NOSE - POLL))


def head_at(T, l, th, d=0.0):
    """On the head: l metres down from the poll, th degrees around from the forehead."""
    c = POLL + HX * l; a = np.radians(th)
    v = np.sin(a) * np.array([1.0, 0, 0]) + np.cos(a) * HN
    r = T.first(c, v, .5)
    k = 0
    while not math.isfinite(r) and k < 8:                    # a gap in the skin: look a little further down
        k += 1; r = T.first(c + HX * .01 * k, v, .5)
    return c + v * ((r if math.isfinite(r) else .10) + d), v


def chanfron(T, K):
    l = np.linspace(-.035, .520, 57); t = np.linspace(0, 1, 29)
    eye = .150
    half = curve([-.035, .02, .07, .115, .150, .195, .25, .33, .42, .49, .520], [22, 26, 44, 55, 54, 62, 76, 80, 74, 62, 54])(l)
    O = np.repeat((POLL + HX * l[:, None])[:, None], 29, 1); a = np.radians(half[:, None] * t[None])
    DD = np.sin(a)[..., None] * np.array([1.0, 0, 0]) + np.cos(a)[..., None] * HN
    P = raysurf(T, O, DD, .013, 14, hold=.006, reach=.5)
    S = Surf(P, out=lambda q: q - O)

    def shape(U, V):
        lm = l[0] + U * (l[-1] - l[0]); w = V
        ridge = .016 * np.clip(1 - w * 4.2, 0, 1) ** 1.3 * ss(.05, .14, lm)
        fl = .0032 * np.sin(np.clip((w - .22) / .66, 0, 1) * math.pi * 3) ** 2 * ss(.21, .27, lm) * ss(.50, .43, lm)
        brow = .014 * np.exp(-((lm - (eye - .035)) / .035) ** 2) * ss(.35, .95, w)
        flare = .010 * ss(.485, .520, lm)
        eyeflare = .018 * np.exp(-((lm - eye) / .040) ** 2) * ss(.78, 1.0, w)
        return ridge + fl + brow + flare + eyeflare
    S = S.moved(shape)
    p = Part('chanfron', 'WH_Steel', skin_skull, mirror=True)
    p.plate(S, R(26, 6), R(10, 3), 'chanfron', thick=.005, lip=.014, edges='uUV', kind='chanfron')
    A = np.linspace(0, 1, 90)
    edge_bead('ch_edge', S.at(A, 0 * A + 1), S.normal(A, 0 * A + 1), skin_skull, .0065, n=30)
    edge_bead('ch_nose', S.at(0 * A + 1, A), S.normal(0 * A + 1, A), skin_skull, .0065, n=7); edge_bead('ch_poll', S.at(0 * A, A), S.normal(0 * A, A), skin_skull, .006, n=6)
    # eye flange: a cup standing off the plate over the eye
    u = np.linspace((eye - .066 - l[0]) / (l[-1] - l[0]), (eye + .070 - l[0]) / (l[-1] - l[0]), 25); E = S.at(u, 0 * u + 1); N = S.normal(u, 0 * u + 1)
    w = np.linspace(0, 1, 25); arc = np.sin(math.pi * w) ** .8
    side = np.gradient(E, axis=0); side /= np.linalg.norm(side, axis=1, keepdims=True); outw = np.cross(side, N); outw *= np.sign((outw * [1, 0, 0]).sum(1).mean())
    G = np.stack([E - outw * .004 + N * .001, E + outw * (.010 * arc)[:, None] + N * (.016 * arc)[:, None], E + outw * (.026 * arc)[:, None] + N * (.026 * arc)[:, None]], 1)
    g = Part('eye_flange', 'WH_Steel', skin_skull, mirror=True)
    F = Surf(G, out=N[12] * 1.0 - outw[12] * .6); g.plate(F, R(12, 4), 2, 'eye_flange', thick=.004, lip=.006, edges='V', kind='flange')
    q = G[:, ::-1] - N[:, None] * .004; g.grid(q[:: max(1, 24 // R(12, 4))], 'eye_flange', flip=not g._flip(q, np.broadcast_to((N[12] - outw[12] * .6), q.shape)))
    edge_bead('eye_edge', G[1:-1, 2], N[1:-1], skin_skull, .0045, n=12)
    r = Part('ch_riv', 'WH_Brass', skin_skull, mirror=True)
    for x in (.02, .07, .23, .29, .35, .41, .47):
        rivets(r, S, [(x - l[0]) / (l[-1] - l[0])], [.86], .0058)
    # rondel and spike on the forehead
    x = (.132 - l[0]) / (l[-1] - l[0]); c = S.at(x, 0.0) - HN * .008; n = HN * .96 + np.array([0, 0, .18]); n /= np.linalg.norm(n)
    b = Part('rondel', 'WH_Brass', skin_skull); k = 8
    b.lathe(c, n, [(.050, -.010), (.052, .004), (.046, .010), (.036, .008), (.030, .012), (.022, .024)], 16, 'rondel')
    sp = Part('spike', 'WH_Steel', skin_skull); sp.lathe(c, n, [(.022, .020), (.024, .030), (.017, .036), (.0155, .060), (.0105, .125), (0, .215)], 8, 'spike', uvscale=.075)
    for j in range(8 if f.LOD[0] > .4 else 0):
        a = j * math.pi / 4; e1 = np.array([1.0, 0, 0]); e2 = np.cross(n, e1); b.rivet(c + (e1 * math.cos(a) + e2 * math.sin(a)) * .041 + n * .009, n, .0045)
    # poll plate between the ears: the crinet slides under it
    return S


def ring_path(T, l, a0, a1, n, d, tilt=0.0):
    th = np.linspace(a0, a1, n); pts, ups = [], []
    for a in th:
        q, v = head_at(T, l + tilt * (a - a0) / (a1 - a0), a, d); pts.append(q); ups.append(v)
    pts = np.array(pts); return f.blur(pts[:, None], 4)[:, 0], np.array(ups)


def taut(T, l, a, d, pulled=0):
    """A strap round the head, pulled tight: it lies on what stands out and spans the hollows. l, d: how far down from the poll and off the skin, at each of the angles a. pulled: from which angle on."""
    r = np.array([np.linalg.norm(head_at(T, x, y)[0] - POLL - HX * x) for x, y in zip(l, a)]); t = np.radians(a); on = [i for i in range(len(a)) if a[i] >= pulled]
    p = np.stack([r * np.sin(t), r * np.cos(t)], 1)[on]; p = np.concatenate([p, p * [-1, 1]]); hull = []
    for i in on:                                                 # how far out the ray gets between any two of the points
        v = np.array([np.sin(t[i]), np.cos(t[i])]); side = p @ [v[1], -v[0]]; far = p @ v; one, other = np.where(side > 1e-9)[0], np.where(side < -1e-9)[0]
        s, o = side[one][:, None], -side[other][None]; hull.append(max(r[i], ((far[one][:, None] * o + far[other][None] * s) / (s + o)).max(initial=0)))
    r[on] = hull; v = np.sin(t)[:, None] * np.array([1.0, 0, 0]) + np.cos(t)[:, None] * HN; q = f.blur((POLL + HX * np.asarray(l)[:, None] + v * (r + d)[:, None])[:, None], 2)[:, 0]
    along = np.gradient(q, axis=0); along /= np.linalg.norm(along, axis=1, keepdims=True); up = v - along * (v * along).sum(1, keepdims=True); return q, up / np.linalg.norm(up, axis=1, keepdims=True)


def bends(q, n):
    """The n + 1 points of a path that keep its bends best: with few of them evenly spread, a strap cuts through the cheek."""
    on = [0, len(q) - 1]
    while len(on) < n + 1:
        off = np.zeros(len(q))
        for i, j in zip(on, on[1:]):
            c = q[j] - q[i]; w = q[i:j + 1] - q[i]; off[i:j + 1] = np.linalg.norm(w - np.outer(w @ c / (c @ c), c), axis=1)
        on = sorted(on + [int(off.argmax())])
    return np.array(on)


BIT = None


def bridle(T, K):
    """Headstall, bit and reins."""
    global BIT
    corner, v = head_at(T, .430, 112, 0.0)
    BIT = corner + v * .020
    hd = Part('headstall', 'WH_Leather', skin_head, mirror=True)
    far = .006 * (1 - f.LOD[0])                                  # the skin of the far levels is coarser and stands out between its corners
    # nose band all round, just above the bit
    q, up = ring_path(T, .345, 60, 180, 25, .006, .035); q[-1, 0] = 0
    i = np.linspace(0, 24, R(10, 4) + 1).round().astype(int)
    if BARE_HEAD[0]:
        a = np.linspace(0, 180, 49); q, up = taut(T, curve([0, 60, 112, 180], [.385, .372, .362, .372])(a), a, .006 + far); q[0, 0] = q[-1, 0] = 0; i = bends(q, R(16, 9))
    hd.strap(q[i], up[i], .026, .005, 'strap', caps=False)
    # cheek piece: poll, behind the eye, down to the bit
    pts, ups = [], []
    for l, a in ((-.030, 60), (.030, 78), (.110, 96), (.200, 104), (.300, 108), (.385, 111), (.418, 112)):
        c, n = head_at(T, l, a, .007); pts.append(c); ups.append(n)
    q = spline(np.array(pts), R(12, 5)); up = spline(np.array(ups), len(q)); hd.strap(q, up, .026, .005, 'strap')
    buckle(q[len(q) * 2 // 5] + up[len(q) * 2 // 5] * .006, up[len(q) * 2 // 5], q[-1] - q[0], .038, .034, skin_head)
    # throat lash
    pts, ups = [], []
    for l, a in ((-.030, 62), (.010, 90), (.035, 120), (.045, 150), (.045, 180)):
        c, n = head_at(T, l, a, .007); pts.append(c); ups.append(n)
    q = spline(np.array(pts), R(9, 4)); up = spline(np.array(ups), len(q)); q[-1, 0] = 0
    if BARE_HEAD[0]:                                             # behind the cheek and under the throat, with a little room
        a = np.linspace(62, 180, 49); q, up = taut(T, curve([62, 90, 110, 130, 150, 180], [-.030, .012, .050, .095, .140, .178])(a), a, .007 + far + .013 * ss(100, 170, a), 90)
        q[-1, 0] = 0; i = bends(q, R(16, 8)); q, up = q[i], up[i]
    hd.strap(q, up, .020, .005, 'strap', caps=False)
    # bit: a boss at the lip, a curb shank with a ring
    b = Part('bit', 'WH_Brass', skin_jaw, mirror=True); b.lathe(BIT - v * .008, v, [(.030, 0), (.031, .005), (.025, .010), (.012, .013), (.008, .019), (0, .021)], 12, 'boss_s')
    s = Part('shank', 'WH_Steel', skin_jaw, mirror=True); dn = np.array([0, .10, -1.0]); dn /= np.linalg.norm(dn)
    s.tube(spline(np.array([BIT + dn * -.055 + HX * -.012, BIT, BIT + dn * .045 + HX * .012, BIT + dn * .085 + HX * .002]), R(6, 3)), .0062, 5, 'rod')
    ring = BIT + dn * .100 + HX * .002; a = np.linspace(0, 2 * math.pi, R(9, 5) + 1)[:-1]
    s.tube(np.array([ring + dn * math.cos(x) * .018 + HX * math.sin(x) * .018 for x in a]), .0045, 4, 'rod', closed=True)
    # reins: from the ring along the neck to the pommel
    pts = np.array([ring + [.004, 0, -.010], [.150, -1.78, 1.955], [.205, -1.50, 1.905], [.222, -1.22, 1.960], [.212, -.98, 2.075], [.150, -.80, 2.205], [.060, -.665, 2.285], [.012, -.625, 2.300]])
    q, up = rein_line(T, K, spline(pts, 80)); REIN[:] = [q, up]
    # over the pommel's top, under the rider's hands, and down behind it in a loop: held when somebody rides, laid over the saddle when nobody does
    k = int(np.argmin(np.abs(q[:, 1] + .765))); a_, b_ = q[k], np.array([.072, -.590, 2.366])
    over = spline(np.array([a_, lerp(a_, [.080, -.664, 2.346], .55) + [0, 0, .006], [.080, -.664, 2.346], [.076, -.626, 2.372], b_, [.062, -.572, 2.334], [.036, -.570, 2.284], [0, -.572, 2.262]]), 40)[1:]
    lie = np.array([[0, 0, 1.0] if p[1] < b_[1] - .01 else [0, 1.0, .15] for p in over]); lie[0] = up[k] * .6 + [0, 0, .4]; q = np.concatenate([q[:k + 1], over]); up = np.concatenate([up[:k + 1], f.blur(lie[:, None], 5)[:, 0]])
    i = np.linspace(0, 1, R(58, 12)); g = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; g /= g[-1]
    q, up = [np.stack([np.interp(i, g, A_[:, c]) for c in range(3)], 1) for A_ in (q, up)]; up /= np.linalg.norm(up, axis=1, keepdims=True)
    r = Part('reins', 'WH_Leather', skin_reins, mirror=True); r.strap(q, up, .030, .005, 'strap')
    st = Part('rein_studs', 'WH_Brass', skin_reins, mirror=True)
    for j in range(3, len(q) - 3, 4 if f.LOD[0] > .8 else 2):
        st.rivet(q[j] + up[j] * .004, up[j], .006, .004, 5)


DOCK = []                     # (height over y and the share of the half width, half width over y) of the dock plate; hair.py keeps the tail's roots under it
CRINET = []                   # what the mane has to stay under, and each plate's middle
REIN = []                     # the left rein's line and outward directions, bit to pommel; hair.py lays the mane under it


def rein_line(T, K, q):
    """Lift the line until it lies on top of everything along the neck: 36 mm off the skin (the mane goes under it) and clear of the crinet."""
    V, F, n = [], [], 0
    for G in K['crinet']:
        m = G.shape[0]; V += G.reshape(-1, 3).tolist(); F += [(n + i * m + j, n + i * m + j + 1, n + (i + 1) * m + j + 1, n + (i + 1) * m + j) for i in range(m - 1) for j in range(m - 1)]; n += m * m
    tree = BVHTree.FromPolygons(V, F); CRINET[:] = [tree, [g[:, 12].mean(0) for g in K['crinet']]]; side = np.array([1.0, 0, .25]) / math.hypot(1, .25); L = np.linspace(0, 1, len(q)); q = q.copy()
    for _ in range(3):
        O, need = [], []
        for c in q:
            near = T.nearest(c); nr = np.array(near[1]); d = (c - np.array(near[0])) @ nr; w = float(ss(.16, .07, d)); o = nr * w + side * (1 - w); O.append(o / np.linalg.norm(o)); need.append(max(0, .036 - d) if w > 0 else 0)
        O = f.blur(np.array(O)[:, None], 5)[:, 0]; O /= np.linalg.norm(O, axis=1, keepdims=True); need = np.array(need, float)
        for i, c in enumerate(q):
            for dy in (-.018, 0, .018):                  # the strap has a width
                e = np.array([0, dy * .6, dy]); h = tree.ray_cast(Vector(c + e + O[i] * .25), Vector(-O[i]), .32)
                if h[0] is not None:
                    need[i] = max(need[i], .262 - h[3])
        need *= ss(0, .06, L) * ss(1, .955, L); wide = np.array([need[max(0, i - 3):i + 4].max() for i in range(len(need))]); q = q + O * f.blur(wide[:, None, None], 3)[:, 0]
    return f.blur(q[:, None], 2)[:, 0], O


# ================================================================================================ weights
RIB = ('spine_003', 'spine_004', 'spine_005', 'chest')


LEG = curve([1.20, 1.38, 1.50, 1.62, 1.78, 2.10], [.30, .26, .19, .10, .03, 0.])      # how far the armour over the haunch goes along with the thigh, by height


def croup_mix(K, z):
    """Pelvis with a share of the thigh: the same for everything at one height, so plates stay stiff and the cloth beneath goes with them."""
    l = LEG(z)[:, None]
    return K.one(z[:, None], spine_002=.45, pelvis_L=.35, spine_001=.20) * (1 - l) + K.one(z[:, None], thigh_L=1) * l


def chest_mix(K, x):
    w = ss(.06, .40, np.abs(x))[:, None]
    return K.one(w, spine_006=.60, chest=.30, breast_L=.05, breast_R=.05) * (1 - w) + K.one(w, spine_006=.55, chest=.25, breast_L=.10, shoulder_L=.10) * w


def skin_cloth(K, V):
    """The barrel's own weights in the middle; under the armour the armour's; towards the hem the four skirt joints take over."""
    x, y, z = V.T; W = K.near(V, 12, RIB)
    back = ss(.18, .40, y)[:, None]; front = (ss(-.50, -.70, y) * ss(2.02, 1.90, z + .25 * ss(-.66, -1.0, y) * 0))[:, None]
    W = W * (1 - back) + croup_mix(K, z) * back; W = W * (1 - front) + chest_mix(K, x) * front
    lat = ss(.10, .26, x)
    low = curve([0, .10, .20, .30, .35, .40, .46], [1.29, 1.30, 1.33, 1.35, 1.37, 1.40, 1.46])(np.abs(x))           # the breast plate's lower edge: the cloth swings below it, not under it
    fr = ss(low + .02, low - .22, z) * ss(-.52, -.66, y) * lat; rr = ss(1.42, 1.16, z) * ss(.30, .48, y) * lat
    W = W * (1 - .80 * (fr + rr))[:, None]
    W[:, K.ix['skirt_fl']] += .80 * fr; W[:, K.ix['skirt_rl']] += .80 * rr
    return W


def skin_rib(K, V):
    return K.near(V, 12, RIB)


def skin_saddle(K, V):
    W = K.one(V, spine_004=.55, spine_005=.45)
    return W


def skin_stirrup(K, V):
    return K.one(V, stirrup_l=1)


def skin_peytral(K, V):
    return chest_mix(K, V[:, 0])


def skin_lame(rim, most=.34, over=.115):
    """The two breast lames swing out with the front cloth when the forelegs come up: not at all beside the breast plate's `rim`, `most` at the lowest edge.
    What overlaps moves alike this way, so plates neither pass through each other nor open a gap."""
    def w(K, V):
        i = np.argmin(((V[:, None, :2] - rim[None, :, :2]) ** 2).sum(-1), 1); a = most * np.clip((rim[i, 2] - V[:, 2]) / over, 0, 1)[:, None]
        return skin_peytral(K, V) * (1 - a) + K.one(V, skirt_fl=.5, skirt_fr=.5) * a
    return w


def skin_plate(K, V):
    return K.mean(V, 12, RIB)


def skin_rib_shoulder(K, V):
    y = V[:, 1]; w = ss(-.62, -.95, y)
    return skin_saddle(K, V) * (1 - w)[:, None] + skin_peytral(K, V) * w[:, None]


def skin_crupper(k):
    z = (1.92, 1.64, 1.47, 1.36)[k]
    return lambda K, V: croup_mix(K, np.full(len(V), z))


def skin_spine(K, V):
    return K.one(V, spine_002=.40, spine_003=.10, pelvis_L=.20, pelvis_R=.20, spine_001=.10)


def skin_tail_lame(K, V):
    return skin_spine(K, V) * .25 + K.one(V, tail_001=1) * .75


def skin_croup_strap(K, V):
    w = ss(.13, .30, V[:, 1])[:, None]
    return skin_saddle(K, V) * (1 - w) + skin_spine(K, V) * w


# The neck plates, from the withers to the poll: one set of weights for a plate, its rim and its rivets, so they stay one stiff piece.
# Found by fit_crinet.py over the anim lane's clips: clear of the coat with the head down and in the rear, and still overlapping.
CRINET_W = (dict(neck_001=1.00), dict(neck_002=0.25, neck_001=0.75), dict(neck_002=0.52, neck_001=0.48),
            dict(neck_002=0.76, neck_001=0.24), dict(spine_006=0.03, neck_002=0.67, neck_001=0.10, neck_003=0.20), dict(spine_006=0.08, neck_001=0.10, neck_003=0.64, neck_004=0.18))


def skin_crinet(k):
    return lambda K, V: K.one(V, **CRINET_W[k])


def crinet_mix(K, P):
    """The same for the coat under the plates: each point goes with the plate it lies under, and between two plates with both."""
    d = np.stack([np.linalg.norm((P - c)[:, 1:], axis=1) for c in CRINET[1]], 1); w = np.exp(-.5 * (d / .055) ** 2) + 1e-9; w /= w.sum(1, keepdims=True)
    return sum(w[:, k:k + 1] * skin_crinet(k)(K, P) for k in range(len(CRINET_W)))


def flank_mix(K, P):
    """The coat under the rearmost side plate goes with that plate, not with the thigh."""
    return FLANK[2](K, P)


def skin_skull(K, V):
    return K.one(V, skull=1)


def skin_head(K, V):
    return K.near(V, 6, ('skull', 'jaw', 'head'))


def skin_jaw(K, V):
    return K.one(V, jaw_001=1)


def skin_reins(K, V):
    y = V[:, 1]; u = np.clip((y + 1.99) / 1.37, 0, 1); an = (('jaw_001', 0.), ('head', .24), ('neck_003', .45), ('neck_001', .74), ('spine_005', 1.))
    out = np.zeros((len(V), len(K.names)))
    for n, c in an:
        out[:, K.ix[n]] = np.exp(-.5 * ((u - c) / .17) ** 2)
    out /= out.sum(1, keepdims=True); m = (.85 * ss(.16, .34, u) * ss(.96, .80, u))[:, None]          # where it lies along the neck it goes with the neck: a grazing horse bends it right down
    out = out * (1 - m) + K.smooth(V, .09, K.near(V, 30, ('neck_', 'head', 'spine_006'))) * m
    s = .8 * ss(.05, .42, u) * ss(.86, .70, u); far = [K.ix[n] for n in K.names if n.startswith('neck_') and n != 'neck_001']; t = out[:, far].sum(1) * s     # its loop hangs from the neck's base: with the head down it falls in front of the breast plate, not through it
    out[:, far] *= (1 - s)[:, None]; out[:, K.ix['neck_001']] += .85 * t; out[:, K.ix['spine_006']] += .15 * t
    e = ss(.12, .03, u)[:, None]; out = out * (1 - e) + K.one(V, jaw_001=1) * e; h = ss(-.76, -.68, y)[:, None]; out = out * (1 - h) + skin_saddle(K, V) * h          # from the pommel on they lie on the saddle
    return out / out.sum(1, keepdims=True)


# What a horse wears comes in two groups, both on the same skeleton: a tamed horse has its tack, and an armour goes over it.
GROUPS = ('tack', 'armour')


MADE = {}             # what the last build made: the saddle's surfaces ('F' the flap, 'pommel', ...), for an armour that is tied to it


def build(T, wears=GROUPS):
    """Every part of what the horse wears, each with its `group`. `wears`: only the parts of these."""
    f.PARTS.clear(); f.ISLANDS.clear(); K = {}

    def of(group, make, *a):
        n = len(f.PARTS); r = make(T, K, *a)
        for q in f.PARTS[n:]:
            q.group = group
        return r
    K['cloth'] = of('armour', cloth); K.update(of('tack', saddle)); of('tack', stirrup, K['F'])
    for make in (peytral, flanchard, crupper, crinet, chanfron):
        of('armour', make)
    of('tack', bridle); MADE.clear(); MADE.update(K); f.PARTS[:] = [q for q in f.PARTS if q.group in wears]; return f.PARTS
