"""Tier 3, bronze: the giant that stood over the arena was pulled down, and the horse wears its pieces: the face on the breast, the hand on the croup, the helmet over its own head, and the chains that toppled it."""
import numpy as np

import forge as f
import hair
import tack
import wild_hair
from forge import R, curve, lerp, spline, ss
from armours import t3_forms as g
from armours.t3_helpers import *
from armours.t3_forms import EAR, KD, OUT

MANE = 'none'; FULL = False; PX = {'soft': 2048}
BR = dict(albedo='armour/t3_main', normal='armour/t3_main_n', orm='armour/t3_main_orm', kind='opaque')
COLOURS = {'': {'AR_Main': BR, 'AR_Soft': dict(kind='dithered', albedo='armour/t3_soft', normal='armour/t3_soft_n', orm='armour/t3_soft_orm'),
                'WH_Steel': dict(albedo='metal_albedo', normal='metal_normal', orm='metal_orm', tint='#a87c55'), 'WH_Brass': dict(albedo='metal_albedo', normal='metal_normal', orm='metal_orm', tint='#c79a62')}}
D = np.radians
LID = float(np.max(g.face(np.full(40, g.EYE[0]), np.linspace(-1.7, -.7, 40)))) - .38       # the upper lid's height over the breast
BROW = 1.755                                               # the height of the giant's brows on the breast
mid = lambda K, V: K.one(V, spine_006=.67, chest=.33)          # one stiff casting over the breast. It stays with the chest: hung from the neck as well, it goes under the cloth when the horse grazes (T3/tryhang.py, by eye)


# ================================================================================================ the cloth
HEM = curve([0, .22, .36, .62, .82, .98, 1.12, 1.42, 1.56, 1.72, 2.0, 2.25, tack.LEN], [-.205, -.21, -.285, -.30, -.25, -.12, -.03, -.03, -.12, -.27, -.34, -.33, -.30])


def cloth(T):
    """The arena's own curtain: heavy dark red wool in deep folds, long before the shoulder and over the haunch, drawn up under the saddle."""
    far = f.LOD[0] < .15; n = R(104, 14); s = np.linspace(0, tack.LEN - .11, n); up = np.linspace(1, 0, R(7, 4 if far else 3)); dn = np.linspace(0, 1, R(7, 3 if far else 4))[1:]; top = np.where(s < tack.NF + .16, tack.TOP(s), 90.); E = np.concatenate([top[:, None] * up[None], HEM(s)[:, None] * dn[None]], 1)
    P = tack.shell(T, s, E, .012, smooth=5, hold=.010, flare=.05); y, phi = tack.frame(s); H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1); hang = np.clip(-E / .34, 0, 1.1) ** 1.2; quiet = 1 - ss(.86, 1.0, s) * ss(1.60, 1.46, s)
    w = np.sin(s * 2 * np.pi / .150 + 1.6 * np.sin(s * 4.3)); fold = .62 * np.sign(w) * np.abs(w) ** .7 + .38 * np.sin(s * 2 * np.pi / .083 + 1.1); P = P + H[:, None] * (hang * (quiet * fold * .034 + .012)[:, None])[..., None]
    N = f.Surf(P, out=lambda q: q - np.array([0, 0, 1.6])).normals(); P = P + N * (.009 * g.bump(P[..., 1] - .31, .075) * ss(1.76, 1.86, P[..., 2]))[..., None]; fl = f.Part._flip(P, N); k = int(np.argmin(np.abs(s - 1.22)))
    for name, S_ in (('front', slice(0, k + 1)), ('rear', slice(k, n))):
        p = f.Part('cloth_' + name, 'AR_Soft', tack.skin_cloth, mirror=True); p.hard = p.loose = False; p.wings = 'cut' if name == 'front' else ''; p.grid(P[S_], 'cl_' + name, flip=fl, kind='cloth')
    e = P[: int(np.argmin(np.abs(s - .74))) + 1, 0]
    if not far:
        p = f.Part('cloth_cord', 'AR_Main', tack.skin_cloth, mirror=True); p.hard = False; p.wings = 'cut'; p.tube(f.resample(e, R(26, 6)), .0125, 7, 'lt_cord')
    return P, s


def straps(P, s, rng):
    """Leather tongues with bronze ends under the hem, in two rows, no two alike."""
    far = f.LOD[0] < .15; H = P[:, -1]; d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(H, axis=0), axis=1))]
    for a, b in ((.36, .80), (1.62, s[-1] - .02)):
        a, b = np.interp((a, b), s, d)
        for row, (L0, w, gap, out) in enumerate(((.17, .058, .068, .014), (.235, .058, .068, .000)) if not far else ((.21, .126, .136, .008),)):
            p = f.Part('straps', 'AR_Main', tack.skin_cloth, mirror=True); p.hard = False
            for c in np.arange(a + gap * (.5 + .5 * row), b, gap):
                e0, e1 = [np.array([np.interp(c + e * w / 2, d, H[:, k]) for k in range(3)]) for e in (-1, 1)]; m = (e0 + e1) / 2; e0, e1 = m + (e0 - m) * .5 * w / max(np.linalg.norm(e0 - m), 1e-6), m + (e1 - m) * .5 * w / max(np.linalg.norm(e1 - m), 1e-6); o = m - np.array([0, np.clip(m[1], -.6, .4), m[2]]); o /= np.linalg.norm(o); L = L0 * rng.uniform(.88, 1.10); t = np.linspace(-.035, L, R(6, 2 if far else 3)); u = np.clip(t, 0, 1); x = np.linspace(0, 1, 4 if f.LOD[0] > .4 else 2); tilt = rng.normal(0, .06)
                G = (lerp(e0, e1, x[:, None])[None] - Z * t[:, None, None] + o * (out + .004 + .22 * u ** 1.4 + .012 * np.sin(u * 14 + c * 40))[:, None, None] + (e1 - e0) * (tilt * u / L0 * .5)[:, None, None]); G[-1] += Z * (.012 * (2 * x - 1) ** 2)[:, None]; G[:, 1:3] += o * .006; p.grid(G, f'lt_strap{row}', kind='strap')


# ================================================================================================ the face and its beard
def face(T, B):
    n, m = R(102, 24), R(56, 9); th = np.linspace(-np.pi, np.pi, n + 1); E = g.edge(th); r = np.linspace(0, 1, m)[None] * E[:, None]; u = r * np.sin(th)[:, None]; y = -r * np.cos(th)[:, None]; v = g.CY + np.where(y > 0, y * .62, y * .98); h = g.face(u, v)
    a, z = u * g.FACE, BROW + v * g.FACE; P = B.at(a, z, .026 + .014 * ss(.24, .34, np.abs(a)) + h * g.FACE * .92); uv = np.stack([a + .42, .17 - (z - BROW)], -1); p = f.Part('face', 'AR_Main', mid); p.sharp = 80; faces(p, P, uv, 'br_face', (.84, .585), flip=True, kind='face', fixed=True)
    if f.LOD[0] < .15:
        return
    e = P[:, -1]; c = B.at(a[:, -1], z[:, -1], 0.); w = e - c; w /= np.linalg.norm(w, axis=1, keepdims=True); G = np.stack([e, e - w * .046, e - w * .052], 1); q = np.r_[0, np.cumsum(np.linalg.norm(np.diff(e, axis=0), axis=1))]; t = np.zeros(G.shape[:2] + (2,)); t[..., 0] = q[:, None]; t[..., 1] = [0, .034, .040]; p.grid(G, 'br_side', uv=t, size=(1., .042), band=True)
    if f.LOD[0] > .3:                                       # the eye that still has its stone, and the nest in the other one
        c = B.at(g.EYE[0] * g.FACE, BROW + g.EYE[1] * g.FACE, .026 + LID * g.FACE * .92); o = c - B.at(g.EYE[0] * g.FACE, BROW + g.EYE[1] * g.FACE, 0.); o /= np.linalg.norm(o); q = f.Part('stone', 'AR_Main', mid); q.rooted = True; q.lathe(c - o * .043, o, [(.043 * np.cos(x), .043 * np.sin(x)) for x in np.radians([8, 24, 38, 50, 62, 75])] + [(0, .043)], 20, 'st_eye', uvscale=.055)
    if f.LOD[0] > .4:
        ex, ez = -g.EYE[0] * g.FACE, BROW + g.EYE[1] * g.FACE - .003; c = B.at(ex, ez, .026 + (LID + .12) * g.FACE * .92); o = c - B.at(ex, ez, 0.); o = o / np.linalg.norm(o) * .94 + Z * .24; o /= np.linalg.norm(o); s_ = np.cross(Z, o); s_ /= np.linalg.norm(s_); u_ = np.cross(o, s_); rng = np.random.default_rng(3); q = f.Part('nest', 'AR_Main', mid); q.hard = False; q.rooted = True
        at = lambda x, y, h: c + s_ * np.asarray(x, float)[..., None] + u_ * np.asarray(y, float)[..., None] + o * np.asarray(h, float)[..., None]; an = np.linspace(0, 2 * np.pi, R(14, 7) + 1)[:, None]; r = np.array([0, .45, .78, .97, 1.08, 1.02])[None]; x, y = .050 * r * np.cos(an), .030 * r * np.sin(an)
        q.grid(at(x, y, np.array([-.015, -.012, -.002, .007, .002, -.016])[None] + 0 * an), 'nt_cup', flip=True, uv=np.stack([x + .056, y + .036], -1), size=(.112, .072))          # a bowl of straw that fills the eye up to its lids
        for k in range(R(17, 5)):                               # twigs laid round its rim, straight ones, so that their ends stick out
            a = k * 2 * np.pi / 17 * 5.02 + rng.normal(0, .12); b = np.linspace(-1, 1, 4) * rng.uniform(.018, .029); e = rng.uniform(.88, 1.10); q.tube(at(.050 * e * np.cos(a) - np.sin(a) * b, .030 * e * np.sin(a) + np.cos(a) * b * .8, .006 + rng.uniform(-.004, .006) + rng.uniform(-.12, .20) * b + 1.5 * b * b), rng.uniform(.0017, .0027), 4, 'nt_twig')
        for a, e, L in ((-150, 38, .034), (-116, -42, .030), (-88, 48, .037), (-58, -36, .031), (-28, 42, .027), (172, -34, .028)):          # and some that hang out over the lid, each its own way
            a, e = D(a), D(a + e); b = np.linspace(-.4, 1, 5); q.tube(at(np.cos(a) * .046 + np.cos(e) * b * L, np.sin(a) * .028 + np.sin(e) * b * L, .008 + .12 * L * b - .30 * L * np.maximum(b, 0) ** 2 + rng.normal(0, .0008, 5)), .0021, 4, 'nt_twig')
        for x, y, h, t in ((-.0185, -.003, .001, .5), (.0015, .004, .002, 2.0), (.0205, -.003, .001, -.6)):          # three small eggs
            q.lathe(at(x, y, h), s_ * np.cos(t) + u_ * np.sin(t) + o * .35, [(0, -.0115), (.0062, -.0085), (.0088, -.001), (.0068, .0070), (0, .0125)], 9, 'nt_egg', uvscale=.045)
        t = np.linspace(0, 1, 9); w = .32 * np.sin(np.pi * np.clip(t * .97, 0, 1) ** .75) ** .7; w[0], w[-1] = .04, 0; u, v = -4.45 - 1.25 * t - .35 * np.sin(np.pi * t), -2.25 - 2.35 * t; U, V = u[:, None] + w[:, None] * [-.88, 0, .88], v[:, None] + w[:, None] * [.47, 0, -.47]; q.grid(B.at(U * g.FACE, BROW + V * g.FACE, .026 + g.face(u, v)[:, None] * g.FACE * .92 + (.009 - .005 * t)[:, None] + np.array([0, .0015, 0])), 'nt_feather', size=(.080, .019))          # and the bird was here today: a feather on the giant's cheek


def beard(T, B):
    """The beard's last locks, each a casting of its own, hung so that they give way to the knees."""
    def swing(K, V):
        return mid(K, V) * .55 + K.one(V, skirt_fl=.5, skirt_fr=.5) * .45          # each lock is stiff bronze on a hinge under the chin
    for i, a in enumerate(np.linspace(-.345, .345, 11)):
        z0 = BROW - .345 + .85 * a * a + (.010 if i % 2 else 0); L = (.285 - .36 * abs(a)) * (1 + .10 * np.sin(i * 2.4)); t = np.linspace(0, 1, R(17, 4)); side = np.sign(a + 1e-3 * (i % 2 - .5)); bend = .020 * np.sin(t * 5.5 + i) * t + side * .055 * np.maximum(0, t - .72) ** 1.3 * 3
        Q = B.at(a * (1 + .10 * t) + bend, z0, .052 + .014 * ss(.24, .34, abs(a)) + (.012 if i % 2 else 0) + .060 * t ** 1.6 + .07 * np.maximum(0, t - .75) ** 1.4 * 2); Q[:, 2] = z0 + .045 - L * t; p = f.Part('lock', 'AR_Main', swing); r = .038 * (1 - .70 * t ** 1.7) * (1 + .05 * np.sin(t * L * 60 + i)); p.tube(Q, .037, 8, 'br_lock', scale=r / .037); f.LOD[0] > .15 and p.lathe(Q[-1] - (Q[-1] - Q[-2]) * .3, Q[-1] - Q[-2], [(r[-1], 0), (r[-1] * .75, r[-1] * .6), (0, r[-1] * .85)], 10, 'br_stud')


# ================================================================================================ the hand
def hand(T, M):
    H, web = g.hand_grid(76, 30, 11); nw = 11; sk = lambda K, V: tack.skin_crupper(0)(K, V)

    def pos(p, q, h):
        y, s = g.bend(p, q); return M.at(.455 + y * g.HAND, .15 + s * g.HAND, h * g.HAND)
    lod = max(1, round(1 / max(f.LOD[0], .12))); i = np.unique(np.r_[np.arange(0, web, min(lod, 6)), web, np.arange(web, len(H), min(lod, 6)), len(H) - 1]); j = np.arange(nw * 4) if lod < 2 else np.concatenate([np.arange(0, nw, 2 if lod < 4 else 5) + k * nw for k in range(4)]); H = H[i][:, j]; nw = len(j) // 4; web = int(np.nonzero(i == web)[0][0])
    P = pos(H[..., 0], H[..., 1], H[..., 2]); p = f.Part('hand', 'AR_Main', sk); p.sharp = 80; faces(p, P, H[..., :2] * g.HAND + [.33, .56], 'br_hand', (.635, 1.07), drop=lambda a, b: a >= web and b % nw == nw - 1, kind='hand', fixed=True)
    G = g.thumb_grid(R(30, 8), 11 if lod < 2 else 5); p = f.Part('thumb', 'AR_Main', sk); p.sharp = 80; faces(p, pos(G[..., 0], G[..., 1], G[..., 2]), G[..., :2] * g.HAND + [-.02, .47], 'br_thumb', (.50, .34), flip=True, kind='hand', fixed=True)
    if f.LOD[0] < .15:
        return pos
    # the broken wrist: the casting's thickness, and the dark inside
    e = H[0]; Q = pos(e[:, 0], e[:, 1], e[:, 2]); q = pos(e[:, 0] * .86, e[:, 1] + .1, e[:, 2] * .80); deep = pos(e[:, 0] * .80, e[:, 1] + 3.0, e[:, 2] * .72); p = f.Part('wrist_in', 'AR_Main', sk); p.grid(np.stack([Q, q, deep], 1), 'br_in', kind='in', size=(.30, .06), fixed=True)
    # the iron they put round it, and a ring on its finger
    a = np.linspace(-1, 1, R(23, 8)); wq = -9.3; half = 3.05; top = g.back_h(a * half, wq + 0 * a, a * .985); I = pos(a * (half + .10), wq + 0 * a, top + .12); up = I - pos(a * half * .6, wq + 0 * a, 0 * a); s = f.Part('shackle', 'AR_Main', sk); s.sweep(I, [(-.034, -.012), (-.036, .010), (-.026, .017), (.026, .017), (.036, .010), (.034, -.012)], 'ir_band', up=up); studs('shackle_studs', I[3:-3:4], (up / np.linalg.norm(up, axis=1, keepdims=True))[3:-3:4] , .011, sk, mirror=False)
    p0, q0, p1, L, hw = g.FINGERS[2]; x = .20; c, cq = p0 * 1.04 + (p1 - p0) * x ** 1.15, g.WEB + L * x; w = np.linspace(-1, 1, R(15, 6)); I = pos(c + w * hw * 1.06, cq + 0 * w, g.finger_h(x, w * .97, hw) + .10); up = I - pos(c + w * hw * .3, cq + 0 * w, 0 * w - .2); s = f.Part('ring', 'AR_Main', sk); s.sweep(I, [(-.017, -.006), (-.018, .007), (0, .013), (.018, .007), (.017, -.006)], 'br_ring', up=up)
    return pos


# ================================================================================================ the helmet
def helm_axis(l):
    """The middle line the helmet is laid round: down the face, and over the poll onto the neck."""
    l = np.asarray(l, float); A = curve([-.20, -.12, -.05, .04, .12, .55], np.array([(-1.395, 2.425), (-1.455, 2.478), (-1.520, 2.520), tuple((tack.POLL + tack.HX * .04)[1:]), tuple((tack.POLL + tack.HX * .12)[1:]), tuple((tack.POLL + tack.HX * .55)[1:])]))(l); w = ss(.05, -.13, l)[..., None]; n = np.array([-.608, .794]) * (1 - w) + np.array([.60, .80]) * w; n /= np.linalg.norm(n, axis=-1, keepdims=True); z = 0 * l; return np.stack([z, A[..., 0], A[..., 1]], -1), np.stack([z, n[..., 0], n[..., 1]], -1)


def helmet(T):
    L = np.linspace(-.18, .51, 93); A = np.linspace(0, 156, 53); l, a = np.meshgrid(L, A, indexing='ij'); O, V = helm_axis(l); d = np.sin(D(a))[..., None] * X + np.cos(D(a))[..., None] * V; P = f.raysurf(T, O, d, 0, 9, hold=.004, reach=.5); r0 = np.linalg.norm(P - O, axis=-1); out, ear = closed(np.array(OUT) * [1, KD]), closed(np.array(EAR) * [1, KD], 80)
    field = lambda u, v: np.minimum(inside(u, v, out), -inside(u, v, ear))
    v = a * KD; e = -inside(l, v, ear); q = inside(l, v, out); lift = .017 + .016 * ss(95, 112, a) * ss(-.05, .05, l) + .050 * ss(-.075, -.165, l) ** 1.3 + .016 * np.clip(1 - a / 11, 0, 1) ** 1.2 * ss(.485, .43, l)          # off the cheek straps, out over the neck, a comb down the middle
    lift = lift + .013 * g.bump(e - .026, .0075) * ss(.030, -.008, l) + .010 * g.bump(e - .018, .008) * ss(.0, .05, l) + .010 * ss(.020, .002, q) * ss(60, 90, a) + .010 * ss(.02, 0, e)          # the helmet's own brows behind its eyes, that are the horse's ears now
    r = f.blur(r0, 2) + lift; tab = f.Surf(np.repeat(r[..., None], 3, -1))

    def pos(u, v):
        O, V = helm_axis(u); b = v / KD; d = np.sin(D(b))[..., None] * X + np.cos(D(b))[..., None] * V; return O + d * tab.at((u - L[0]) / (L[-1] - L[0]), b / A[-1])[..., :1]
    p = f.Part('helmet', 'AR_Main', tack.skin_skull, mirror=True); p.sharp = 50; E = cut(p, pos, field, np.linspace(-.175, .505, R(58, 13)), np.linspace(0, 156, R(36, 8)) * KD, 'br_helmet', thick=.008, seam=0., kind='helmet', fixed=True); f.LOD[0] > .15 and roll('helm_roll', E, .0078, tack.skin_skull)
    return pos


# ================================================================================================ the neck and the crest
def bands(T):
    """Six broad round bands down the neck, each a hand's width over the next, a stud on both sides."""
    ax, tan, up = tack.neck_axis(T); A = np.linspace(0, 1, 30)
    for k in range(6):
        i = np.linspace(4 + k * 8.4, 4 + k * 8.4 + 12, 13); q = lambda a: np.stack([np.interp(i, np.arange(60), a[:, c]) for c in range(3)], 1); C, U_ = q(ax), q(up); th = np.linspace(0, 1, 21); w = np.linspace(-1, 1, 13); an = D((56 - 9 * w ** 2 + 3 * k * 0)[:, None] * th[None]); O = np.repeat(C[:, None], 21, 1); d = np.sin(an)[..., None] * X + np.cos(an)[..., None] * U_[:, None]
        S = f.Surf(f.raysurf(T, O, d, .015, 12, hold=.006, reach=.7), out=lambda q, O=O: q - O).moved(lambda u, v: .020 * (1 - u) ** 1.2 + .012 * np.sin(np.pi * np.clip(u, 0, 1)) + .008 * ss(.9, 1, v)); sk = tack.skin_crinet(k); p = f.Part(f'band{k}', 'AR_Main', sk, mirror=True); p.plate(S, R(6, 2), R(9, 2 if f.LOD[0] < .15 else 3), 'br_band', thick=.008, lip=.018, edges='uUV', kind='plate')
        for e, (u, v) in enumerate(((0 * A, A), (A, 0 * A + 1))):
            tack.edge_bead(f'band_roll{k}{e}', S.at(u, v), S.normal(u, v), sk, .0072, mat='AR_Main', n=(9, 6)[e], isl='br_roll')
        studs(f'band_stud{k}', S.at([.42, .42], [.88, .55]), S.normal([.42, .42], [.88, .55]), .014, sk)
        if k == 0:                                          # the lowest one stands where a pegasus's wings grow: it can be left off
            for q in f.PARTS:
                q.wings = True if q.name.startswith(('band0', 'band_roll0', 'band_stud0')) else getattr(q, 'wings', '')


HIGH = curve([0, .07, .16, .30, .46, .64, .82, 1], [.11, .19, .255, .285, .270, .225, .17, .125])


def crest(T):
    """The brush of the giant's helmet, far too large for a horse: a bronze rail on a comb, and stiff red horsehair that nods at every step."""
    P, U, L = crest_line(T); s = L / L[-1]; t = np.gradient(P, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True); U = U - t * (.45 * ss(.30, 0, s))[:, None] - t * (-.10 * ss(.5, 1, s))[:, None]; U /= np.linalg.norm(U, axis=1, keepdims=True); base = g.RAIL; foot = lambda V: P[np.linalg.norm(V[:, None] - P[None], axis=-1).argmin(1), 1]
    ax, _, au = tack.neck_axis(T); yk = np.array([np.interp(10 + 8.4 * k, np.arange(60), (ax + au * .20)[:, 1]) for k in range(6)])

    def neck(K, y):                                         # crest and comb go with the band they stand on
        w = np.exp(-.5 * ((y[:, None] - yk) / .05) ** 2) + 1e-9; w /= w.sum(1, keepdims=True); return sum(w[:, k:k + 1] * tack.skin_crinet(k)(K, y[:, None]) for k in range(6))

    def on_helmet(K, y, A):
        w = ss(-1.15, -1.35, y)[:, None]; return A * (1 - w) + K.one(y[:, None], skull=1) * w
    root = lambda K, V: on_helmet(K, foot(V), neck(K, foot(V)))
    pick = lambda n: np.linspace(0, len(P) - 1, n).round().astype(int); j = pick(R(44, 9)); n = round(L[-1] / g.ARCH); at = lambda A, u: np.stack([np.interp(u, L, A[:, k]) for k in range(3)], -1); scale = L[-1] / (n * g.ARCH); wide = lambda h: np.interp(h, [0, .03, .06, g.RAIL], [.024, .013, .010, .012]); low = lambda u: (.028 + .060 * ss(.23, .32, u) - .068 * ss(.385, .425, u)) * ss(L[-1] - .07, L[-1] - .15, u)          # over the helmet's flared rim, then with its foot hidden in the neck bands, and only behind the last band down to the skin
    far = f.LOD[0] < .15; p = f.Part('comb', 'AR_Main', root, mirror=True); p.hard = False; p.rooted = True; cut(p, lambda u, v: at(P, u * scale) + at(U, u * scale) * (low(u * scale) + v * (1 - low(u * scale) / g.RAIL))[..., None] + X * (wide(v) * ss(-.004, .016, u))[..., None], lambda u, v: 0 * u + 1 if far else np.where(u < g.ARCH * .5, np.maximum(g.arcade(u, v), .5 * (g.ARCH * .5 - u) + .002), g.arcade(u, v)), np.linspace(0, n * g.ARCH, 10 if far else n * R(5, 3) + 1), np.linspace(.004, g.RAIL, 2 if far else R(6, 4)), 'br_comb', thick=.010, kind='comb', fixed=True)
    a = np.linspace(0, 2 * np.pi, 4 if far else 11); j = pick(R(44, 7)); r = f.Part('rail', 'AR_Main', root); r.hard = False
    w = np.linspace(2.05 * np.pi, .12, R(17, 4)); c = P[0] + U[0] * (base + .048) - t[0] * .026; out = -np.cos(w)[:, None] * U[0] - np.sin(w)[:, None] * t[0]; q = (.048 * np.exp(-.19 * w))[:, None]          # over the brow the rail rolls up into a scroll
    r.sweep(np.r_[c + out * q, P[j] + U[j] * base], np.stack([np.cos(a) * .040, np.abs(np.sin(a)) ** .8 * np.sign(np.sin(a)) * .017], 1), 'br_rail', up=np.r_[-out, U[j]], scale=np.r_[np.interp(w, [0, 2.05 * np.pi], [1, .62]), np.ones(len(j))]); k = np.abs(L[None] - np.arange(1, n)[:, None] * g.ARCH * scale).argmin(1); studs('rail_stud', P[k] + U[k] * (base + .001) + X * .039, np.broadcast_to(X, (len(k), 3)), .011, root, seg=7).hard = False          # one over every pillar
    top = s * 0 + base + .006 + HIGH(s); wave = 1 + .016 * np.sin(L * 2 * np.pi / .062) + .009 * np.sin(L * 2 * np.pi / .037 + 1)

    def sk(K, V):
        d = np.linalg.norm(V[:, None] - P[None], axis=-1); i = d.argmin(1); h = np.clip(d[np.arange(len(V)), i] / .40, 0, 1)[:, None]; w = .75 * h ** 1.1; return on_helmet(K, P[i, 1], neck(K, P[i, 1])) * (1 - w) + hair.along(wild_hair.TOP, P[i, 1], wild_hair.BASE_Y, K, .085) * w
    j = pick(R(76, 14)); e = np.linspace(0, 1, R(6, 3)); half = .034 + .022 * np.sin(np.pi * np.clip(e * .92, 0, 1)) ** .8 - .012 * e ** 3; full = (top * wave)[j]; b = base + .008; cap = np.sqrt(np.clip(np.minimum(s * 1.0, 1 - s)[j] / .045, 0, 1))[:, None]
    e, half = np.r_[e, 1.03], np.r_[half, 0]; G = P[j][:, None] + X * (cap * half[None] * (1 + .10 * (wave[j][:, None] - 1) / .03 * e[None]))[..., None] + U[j][:, None] * (b + (full[:, None] - b) * .90 * e[None])[..., None]; p = f.Part('brush', 'AR_Soft', sk, mirror=True); p.hard = False; p.grid(G, 'hr_side', kind='hair', fixed=True, flip=P[j])
    for i, (x, lean) in enumerate(() if far else ((.030, .10), (.012, .03))):
        Q = P[j][:, None] + X * (cap * (x + lean * np.linspace(0, .16, 3))[None])[..., None] + U[j][:, None] * (b + (full[:, None] - b) * np.array([.66, .86, 1.06 - .05 * i])[None])[..., None]; p = f.Part(f'bristle{i}', 'AR_Soft', sk, mirror=True); p.hard = False; p.grid(Q, 'hr_tip', kind='tip', fixed=True)


# ================================================================================================ the chains
def chains(T, B, M, pos):
    sk = lambda K, V: (lambda A, w: A * (1 - w) + mid(K, V) * w)(sided(tack.skin_cloth)(K, V), ss(-.66, -.92, V[:, 1])[:, None]); big = dict(r=.0125, L=.118, W=.074, island='ir_chain')
    held = lambda fn, e: lambda K, V: (lambda w: tack.skin_crupper(0)(K, V) * w + fn(K, V) * (1 - w))(ss(.60, .22, np.linalg.norm(V - np.ravel(e), axis=1))[:, None])          # the links next to the hand stay with it
    links('chain_l', spline(np.array([B.at(.40, 1.60, .070), [.458, -.70, 1.405], [.478, -.52, 1.285], [.473, -.25, 1.245], [.460, .05, 1.300], [.430, .30, 1.48], M.at(.52, .66, .045), M.at(.55, .52, .030), M.at(.58, .46, .020)]), 90), held(sk, M.at(.55, .52, .030)), **big)
    a = pos(np.array([-1.6]), np.array([-9.9]), np.array([2.6]))[0]; links('chain_r', spline(np.array([a, [-.455, .22, 1.72], [-.470, .05, 1.50], [-.470, -.20, 1.37], [-.465, -.48, 1.36], [-.450, -.70, 1.47], B.at(-.40, 1.60, .070)]), 80), held(sk, a), **big)
    b = pos(np.array([1.5]), np.array([-9.9]), np.array([2.4]))[0]; links('chain_end', spline(np.array([b, b + [-.050, .02, -.14], b + [-.045, .03, -.34], b + [-.030, .03, -.56]]), 40), held(lambda K, V: sided(tack.skin_cloth)(K, V) * .35 + K.one(V, skirt_rr=1) * .65, b), **big)


def finish(body, K, obs):
    """What FULL = True does, for the breast and the haunch only: there every piece counts as breastplate, the helmet too, and ears and eyelids would follow the chest."""
    import build as b
    import horse
    horse.slim(body); horse.conform(body, b.tree([o for o in obs if o.name.startswith(('T_cloth_', 'T_face', 'T_straps'))]), K, lambda K, P: tack.chest_mix(K, P[:, 0]), legs=.8)


def build(T, K, S):
    wild_hair.forelock = lambda *a, **k: None              # the helmet lies there
    B, M = Chest(T), Rump(T, lift=.018); rng = np.random.default_rng(11); P, s = cloth(T); straps(P, s, rng); face(T, B); beard(T, B); pos = hand(T, M); helmet(T); bands(T); crest(T); chains(T, B, M, pos)
    c = {}; [c.__setitem__(q.name.rstrip('0123456789'), c.get(q.name.rstrip('0123456789'), 0) + sum(len(a) - 2 for a in q.F) * (2 if q.mirror else 1)) for q in f.PARTS if q.mat.startswith('AR_')]; print('PARTS', f.LOD[0], sorted(c.items(), key=lambda a: -a[1]))
