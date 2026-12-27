"""Tier 1, Patched Hide: the horse rides out of the mouth of the beast that hunted it. The upper jaw is a roof over its brow, the lower jaw with both great tusks is lashed across its breast,
the hide lies over neck, shoulders and rump. The horse's own ears stand where the beast's ears were."""
import math

import numpy as np

from mathutils.bvhtree import BVHTree

import build as build_
import forge as f
import hair
import horse
import tack
import wild_hair
from forge import R, curve, lerp, spline, ss
from armours import t1_helpers as h
from armours import t1_plan as plan
from armours.t1_helpers import X, Y, Z, unit
from armours.t1_plan import DARK, LONG, MID, PALE

MANE = 'none'                                              # the beast's bristles stand in its place
PX = {'soft': 2048}
COLOURS = {'': {'AR_Main': dict(kind='opaque', albedo='armour/t1_main', normal='armour/t1_main_n', orm='armour/t1_main_orm'),
                'AR_Soft': dict(kind='dithered', albedo='armour/t1_soft', normal='armour/t1_soft_n', orm='armour/t1_soft_orm')}}
UNDER = []                                                 # the quilts and a hand under their hems: the coat there goes with them (finish)
BREAST = h.stiff(spine_006=.58, chest=.28, breast_L=.07, breast_R=.07)
G = lambda x, c, w: np.exp(-.5 * ((x - c) / w) ** 2)


def noise1(seed, n=64):
    v = np.random.default_rng(seed).uniform(-1, 1, n); return lambda x: np.interp(np.asarray(x, float) % (n - 1), np.arange(n), v)


# ================================================================================================ hide and quilt
class Sheet:
    """A sheet round one side of the horse: s along the half body, `top` in degrees over the widest line, `hem` in metres under it. Its picture is in true metres: along, and down from the top edge."""

    def __init__(self, T, name, side, s, top, hem, off, flare=.04, rows=(8, 9), kind="hide", smooth=4, wave=0., seed=0, isl=None, far=(2, 1), lead=0.):
        # `far`: rows over and under the widest line on the coarsest level. One row from the spine to the flank would cut through the horse.
        # `lead`: there it begins so much further forward, under the saddle; the picture stays where it is
        s, s_ = (s if h.lod() < 3 else np.append(s[0] - lead, s[1:])), s
        a, b = [np.linspace(0, 1, (R(rows[k], 3) if h.lod() < 3 else far[k]) + 1) for k in (0, 1)]; b = b[1:]; tp, hm = np.broadcast_to(top, s.shape), np.broadcast_to(hem, s.shape); E = np.concatenate([tp[:, None] * (1 - a[None]), -hm[:, None] * b[None]], 1)
        P = tack.shell(T, s, E, off, smooth=smooth, hold=(off(s[:, None], E) if callable(off) else off) * .8, flare=flare); q = noise1(seed); y, phi = tack.frame(s); H = np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1); P = P + H[:, None] * (wave * np.clip(-E / .4, 0, 1.3) * q(s * 9)[:, None])[..., None]; P = P * [side, 1, 1]
        d = np.concatenate([np.zeros((len(s), 1)), np.cumsum(np.linalg.norm(np.diff(P, axis=1), axis=-1), 1)], 1); s = s_; m = np.stack([np.broadcast_to((s - s[0])[:, None], d.shape), d], -1); self.name, self.side, self.skin, self.s = name, side, h.side_of(tack.skin_cloth, side), s
        self.S = S = f.Surf(P, out=lambda k: k - np.stack([0 * k[..., 0], np.clip(k[..., 1], tack.CF, tack.CR), 0 * k[..., 2] + tack.ZC], -1)); self.M = f.Surf(np.concatenate([m, 0 * m[..., :1]], -1)); p = f.Part(name, 'AR_Main', self.skin); p.hard = False; p.wings = 'cut'; p.grid(P, isl or name, flip=p._flip(P, S.normals()), uv=m, size=(float(s[-1] - s[0]), float(d.max())), kind=kind)

    def metres(self, u, v):
        m = self.M.at(u, v); return m[..., 0], m[..., 1]

    def find(self, x, y):
        """(u, v) of a place in metres."""
        g = np.linspace(0, 1, 90); U, V = np.meshgrid(g, g, indexing='ij'); m = self.M.at(U, V); out = []
        for a, b in zip(np.atleast_1d(x), np.atleast_1d(y)):
            i, j = np.unravel_index(((m[..., 0] - a) ** 2 + (m[..., 1] - b) ** 2).argmin(), U.shape); out.append((g[i], g[j]))
        return np.array(out)

    def hairy(self, u, v):
        """1 where fur grows, 0 on the bare patches and along their seams."""
        x, y = self.metres(u, v); return ss(1.05, 1.17, plan.patch(self.name, x, y)[0]) * (ss(.03, .07, y) if self.name.startswith('cape') else 1)

    def short(self, u, v, P):
        """How long the fur may be: short where its tips would lie over a bare patch or over the jaw."""
        x, y = self.metres(u, v); k = np.minimum.reduce([plan.patch(self.name, x + a, y + b)[0] for a, b in ((.05, .06), (.09, .11), (.12, .15), (.02, .12))]); d = np.linalg.norm(P[:, None] * [self.side, 1, 1] - JAWLINE[None], axis=-1).min(1); return (1 - .58 * ss(1.12, .98, k)) * (1 - .55 * ss(.17, .10, d))


def columns(s, c, w):
    """On the coarsest level: as many columns as in s, but four of them at the paw (centre c, half width w), or it shrinks to a point."""
    if h.lod() < 3:
        return s
    a, b = c - 1.1 * w - s[0], s[-1] - c - 1.1 * w; n = int(np.clip(round((len(s) - 2) * a / (a + b)), 2, len(s) - 4)); return np.concatenate([np.linspace(s[0], c - 1.1 * w, n), [c - .5 * w, c + .5 * w], np.linspace(c + 1.1 * w, s[-1], len(s) - 2 - n)])


def neck(T, i0, i1, span, off, n=30, m=17):
    """A sheet over the crest and down both sides of the neck; first axis withers to poll, second right to left."""
    ax, tan, up = tack.neck_axis(T); L = len(ax); i = np.linspace(i0, i1, n); g = lambda A: np.stack([np.interp(i, np.arange(L), A[:, c]) for c in range(3)], 1); C = g(ax) + tan[-1] * np.maximum(i - L + 1, 0)[:, None] * np.linalg.norm(ax[-1] - ax[-2]) + tan[0] * np.minimum(i, 0)[:, None] * np.linalg.norm(ax[1] - ax[0]); U = g(up)
    th = np.linspace(-1, 1, m); ang = np.radians(np.where(th[None] < 0, span[0](i)[:, None], span[1](i)[:, None]) * th[None]); D = np.sin(ang)[..., None] * X + np.cos(ang)[..., None] * U[:, None]; r = np.array([[T.far(C[a], D[a, b], .45) for b in range(m)] for a in range(n)])
    return f.Surf(C[:, None] + D * (f.blur(f.fillnan(r), 5) + off)[..., None], out=lambda q: q - C[:, None]), U


def neck_skin(K, V):
    return K.near(V, 14, ('neck_', 'spine_006', 'head', 'skull'))


def bristles(K, name, P, U, L, W, strips, seed, rows=(-.42, 0, .42), droop=.15, back=Y * .55):
    """They stand along the crest, on the mane's own joints: each stride runs through them."""
    n = len(P); rng = np.random.default_rng(seed); root = neck_skin(K, P); top = hair.along(wild_hair.TOP, P[:, 1], wild_hair.BASE_Y, K, .085); base = hair.along(wild_hair.BASE, P[:, 1], wild_hair.BASE_Y, K, .085)
    for r, lean in enumerate(rows):
        d = unit(U * np.cos(lean) + X * np.sin(lean) + back * rng.uniform(.4, 1.2, n)[:, None] + rng.normal(0, .12, (n, 3))); h.fur(f'{name}{r}', P + X * lean * .04 + rng.normal(0, .008, (n, 3)), np.broadcast_to(X * (1 if lean >= 0 else -1) + U * .5, P.shape), d, L * rng.uniform(.70, 1.18, n), W * h.wide(), strips, .5 * root + .5 * base, .35 * base + .65 * top, seg=4, droop=droop, twist=.9, seed=seed + r, taper=.35)


def lacing(name, sheet, x, y, inward, skin, gap=.034, r=.0052, every=1):
    """Crossed stitches along a line on a sheet: x, y in metres on it, `inward` the direction across the seam."""
    p = f.Part(name, 'AR_Main', skin); p.hard = False; p.loose = True; p.wings = "cut"
    if f.LOD[0] < .4:                                       # nobody sees a stitch from there
        return p
    w = sheet.find(x, y); a = sheet.find(x - inward[0] * gap, y - inward[1] * gap); b = sheet.find(x + inward[0] * gap, y + inward[1] * gap); n = len(x)
    for k in range(0, n - 1, every):
        N = sheet.S.normal(*w[k]); A, A2, B, B2 = [sheet.S.at(*q, .004) for q in (a[k], a[k + 1], b[k], b[k + 1])]; h.cross(p, A, B2, N, r); h.cross(p, B, A2, N, r, .014)
    return p


def cover(T, K):
    # where the reins pass the foot of the neck the hide lies close and ends a little lower: they stay on top of it, also when the horse grazes
    rein = lambda s: ss(.08, .22, s) * ss(.76, .60, s); snug = lambda far, close: lambda s, e: lerp(far, close, rein(s) * ss(8, 28, e)) if h.lod() < 3 else 0 * e + LIFT
    LIFT = .030 + (0, 0, .006, .015)[h.lod()]                # coarse faces cut corners, so the hide stands off a little more, and the quilt stays out of its way
    quilt_top = lambda s: TOP(s) if h.lod() < 3 else np.where((s < .74) | (s > 1.55), 15., 45.)
    out = {}; TOP = lambda s, more=0.: np.where(s < tack.NF + .16, np.minimum(tack.TOP(s) + more - 7 * rein(s), 90), 90.); leg = lambda x, c, w: np.exp(-((x - c) / w) ** 4)
    for sd in (-1, 1):
        s = np.linspace(0, tack.LEN - .13, R(76, 18 if h.lod() < 3 else 10)); q = noise1(11 + sd); jag = np.abs((s * 6.7 + .55 * q(s * 5)) % 1 * 2 - 1) * (.55 + .85 * np.abs(q(s * 3.1 + 9))) if h.lod() < 3 else .65; hem = .27 + .07 * ss(.30, .50, s) + .05 * q(s * 7 + 3) + .11 * jag; hem = np.where(s < .34, hem - .11, hem); Q = Sheet(T, f'quilt{sd}', sd, s, quilt_top(s), hem, snug(.012, .006) if h.lod() < 3 else .010, rows=(3, 7), kind='quilt', seed=3 + sd, isl='quilt'); q_ = Q.S.P; UNDER.append(np.concatenate([q_, q_[:, -1:] + unit(q_[:, -1:] - q_[:, -2:-1]) * .10], 1))
        s = columns(np.linspace(0, .80, R(44, 14 if h.lod() < 3 else 10)), .50, .115); C = Sheet(T, f'cape{sd}', sd, s, TOP(s, 3), np.maximum(.02 + .06 * q(s * 11) + (.52 if sd > 0 else .44) * leg(s, .50, .115), .015), snug(LIFT, .014), seed=4, wave=.012, rows=(5, 8)); out['cape', sd] = C
        c0 = 1.88 if sd > 0 else 1.80; s = columns(np.linspace(1.47, tack.LEN - .12, R(44, 14 if h.lod() < 3 else 10)), c0, .125); B = Sheet(T, f'rump{sd}', sd, s, 90. + 0 * s, np.maximum(.02 + .06 * q(s * 9 + 7) + (.44 if sd > 0 else .50) * leg(s, c0, .125), .015), LIFT, seed=8, wave=.012, rows=(5, 8), far=(3, 1), lead=.06); out['rump', sd] = B
        for nm, S_, n in (('cape', C, 640), ('rump', B, 680)):
            S = S_.S; u, v, r = h.scatter(S, n, 20 + sd + len(nm), where=S_.hairy); m = len(u); P, N = S.at(u, v), S.normal(u, v); d = S_.metres(u, v)[1]; near = ss(.10, .30, d); L = lerp(.115, .20, near) * r.uniform(.75, 1.2, m) * S_.short(u, v, P); tone = r.random(m) < .32 + .55 * (1 - near) + .30 * noise1(5)(P[:, 1] * 7 + P[:, 2] * 5)
            for part, on, st in (('a', tone, DARK), ('b', ~tone, MID)):
                h.fur(f'fur_{nm}{part}{sd}', P[on], N[on], h.flow(S, u[on], v[on], .75 + 0 * u[on], .8 + 0 * u[on], .42 + 0 * u[on]), L[on], .080 * h.wide(), st, S_.skin(K, P[on]), seed=31 + sd, seg=2)
            e = np.linspace(.01, .99, R(64)); P, N = S.at(e, 0 * e + 1), S.normal(e, 0 * e + 1); h.fur(f'fur_{nm}_hem{sd}', P, N, h.flow(S, e, 0 * e + 1, .3 + 0 * e, 1 + 0 * e, .15 + 0 * e), r.uniform(.08, .17, len(e)) * (1 if h.lod() < 3 else 1.4), .080, PALE + MID[:1], S_.skin(K, P), seed=41 + sd)
            if nm == 'cape':                                # a ruff stands up out of the rope and closes the gap to the neck
                n = R(52, 14 if h.lod() < 3 else 7); e = np.linspace(.0, .90, n) ** 1.15; P, N = S.at(e, 0 * e + .01), S.normal(e, 0 * e + .06); h.fur(f'fur_collar{sd}', P, N, unit(Z * .85 + N * .42 + Y * .30 + r.normal(0, .14, (n, 3))), lerp(.21, .13, ss(.1, .7, e)) * r.uniform(.75, 1.2, n) * (1 if h.lod() < 3 else 1.3), .090 * h.wide() * (1 if h.lod() < 3 else 1.4), LONG + DARK[:1], S_.skin(K, P), seed=45 + sd, droop=.55, twist=.7)
            for i in range(len(plan.PATCH.get(S_.name, []))):
                cx, cy = plan.PATCH[S_.name][i][:2]; x, y = plan.rim(S_.name, i, 16); x, y = np.append(x, x[0]), np.append(y, y[0]); w = unit(np.stack([cx - x, cy - y], 1)); lacing(f'lace_{nm}{sd}{i}', S_, x, y, (w[:, 0], w[:, 1]), S_.skin, gap=.036, r=.0078)
        for S_, at, nm in ((C, .50, 'f'), (B, c0, 'r')):
            u = np.array([(at - S_.s[0]) / (S_.s[-1] - S_.s[0])]); c = S_.S.at(u, 0 * u + 1.)[0]; paw(f'claw_{nm}{sd}', c, sd, h.side_of(h.as_at(tack.skin_cloth, c * [sd, 1, 1]), sd), 1.15)
    q = noise1(77); wide = lambda i: 30 * ss(26, 4, i); SN, U = neck(T, 2, 62, (lambda i: 60 + wide(i) + 10 * q(i / 3), lambda i: 64 + wide(i) + 10 * q(i / 3 + 20)), .020); p = f.Part('nape', 'AR_Main', neck_skin); p.hard = False; p.wings = 'cut'; pp = neck(T, 2, 62, (lambda i: 60 + 8 * ss(26, 4, i) + 10 * q(i / 3), lambda i: 64 + 6 * ss(26, 4, i) + 10 * q(i / 3 + 20)), .014)[0].P; pp = pp[np.linspace(0, len(pp) - 1, R(28, 8 if h.lod() < 3 else 5)).astype(int)][:, np.linspace(0, 16, R(16, 6 if h.lod() < 3 else 5)).astype(int)]; p.grid(pp, 'nape', flip=p._flip(pp, SN.normals()), kind='hide')
    u, v, r = h.scatter(SN, 780, 50); n = len(u); P, N = SN.at(u, v), SN.normal(u, v); tone = r.random(n) < .45; L = lerp(.25, .085, ss(.35, .95, u)) * r.uniform(.8, 1.2, n)
    for part, on, st in (('a', tone, DARK), ('b', ~tone, MID)):
        h.fur(f'fur_nape{part}', P[on], N[on], h.flow(SN, u[on], v[on], -.8 + 0 * u[on], np.sign(v[on] - .5) * .9, .40 + 0 * u[on]), L[on], .082 * h.wide(), st, neck_skin(K, P[on]), seed=51)
    e = np.linspace(.02, 1.0, R(84, 20)); P = SN.at(e, 0 * e + .5); UU = np.stack([np.interp(e * 29, np.arange(30), U[:, k]) for k in range(3)], 1); bristles(K, 'fur_ridge', P, UU, (.14 + .20 * np.sin(np.pi * np.clip(e * .92, 0, 1)) ** .8 + .05 * q(e * 14)) * lerp(1, .42, ss(.70, .97, e)), .080, LONG, 60)
    # the ridge goes on over the croup, lower; behind it the two halves of the hide are laced together
    for sd in (-1, 1):
        S = out['rump', sd].S; e = np.linspace(.02, .50, R(30, 8)); P = S.at(e, 0 * e + .015); N = np.broadcast_to(Z, P.shape); rng = np.random.default_rng(70 + sd); n = len(e); h.fur(f'fur_croup{sd}', P, np.broadcast_to(X * sd + Z * .4, P.shape), unit(Z * .9 + Y * .8 + X * sd * .25 + rng.normal(0, .12, (n, 3))), (.11 + .10 * np.sin(np.pi * e / .5)) * rng.uniform(.75, 1.2, n), .085 * h.wide(), LONG, out['rump', sd].skin(K, P), seed=71 + sd, twist=.8, droop=.2)
    p = f.Part('lace_spine', 'AR_Main', out['rump', 1].skin); p.hard = False; p.loose = True; L, Q = out['rump', 1].S, out['rump', -1].S; e = np.linspace(.46, .98, 10)
    for k in range(9 if f.LOD[0] > .4 else 0):
        a, b = L.at(np.array([e[k], e[k + 1]]), np.array([.075, .075]), .012), Q.at(np.array([e[k], e[k + 1]]), np.array([.075, .075]), .012); n = L.normal(np.array([e[k]]), np.array([.02]))[0]; h.cross(p, a[0], b[1], n, .0085, .022); h.cross(p, b[0], a[1], n, .0085, .030)
    # a rope round the foot of the neck holds the cape
    e = np.linspace(0, .92, 26); top = [out['cape', sd].S.at(e, 0 * e + .035, .042 - .018 * rein(.8 * e)) for sd in (-1, 1)]; pts = np.concatenate([top[0][:0:-1], top[1]]); both = lambda K, V: (lambda A, k: A * (1 - k) + neck_skin(K, V) * k)(np.where(V[:, :1] > 0, out["cape", 1].skin(K, V), out["cape", -1].skin(K, V)), .5 * ss(1.82, 2.12, V[:, 2])[:, None])          # high up it gives with the neck when the horse rears
    for nm, o, r, m in (("collar", 0 * Z, .019, 8), ("collar2", Z * .030 + Y * .008, .017, 7)):
        L = spline(pts + o, R(46, 4)); w = h.WINGS(L, r + .006); k = np.r_[0, np.nonzero(np.diff(w))[0] + 1, len(L)]
        for j, (a, b) in enumerate(zip(k[:-1], k[1:])):          # in lengths: those where a pegasus has its wings can be left off
            l = L[max(a - 1, 0):b + 1] if w[a] else L[a:b]
            if len(l) > 1:
                h.rope(f"{nm}_{j}", l, r, both, m, raw=True).wings = bool(w[a])
    return out


def paw(name, c, side, skin, big=1.):
    """Five claws where a leg of the hide ends."""
    c = np.asarray(c, float)
    for k in range(5 if h.lod() < 3 else 0):
        a = (k - 2) / 2; r = c + np.array([.012 * side, a * .058, .015 * abs(a)]); h.horn(f'{name}{k}', [r + [0, 0, .03], r + [side * .040, a * .012, -.03], r + [side * .036, a * .025, -.090 * big], r + [side * -.008, a * .030, -.140 * big]], .018, skin, 'claw', n=8, sides=7)


# ================================================================================================ the beast's head
FW = curve([0, .12, .28, .42, .58, .80, 1], [.160, .208, .226, .180, .148, .162, .138]); FT = curve([0, .12, .25, .38, .50, .65, .85, 1], [2.690, 2.782, 2.840, 2.776, 2.714, 2.712, 2.744, 2.716]); FL = curve([0, .15, .35, .55, .72, .85, 1], [2.478, 2.522, 2.536, 2.500, 2.526, 2.590, 2.566])
EYE = lambda s: 60 + 46 * (s - .42) + 700 * (s - .42) ** 2         # the closed lid: a line that hangs between its two corners
SNARL = lambda s: 56 + (.97 - s) * 140                        # the fold that lifts the lip off the fang, degrees round the snout
FY = lambda s: lerp(-1.750, -2.285, s)
BACK, CAP = 71, 14                                         # rows along the face, rows round the nose


def face():
    s = np.linspace(0, 1, BACK); c = np.linspace(-1, 1, 81); th = np.radians(c * 126); w, tz, lz = FW(s), FT(s), FL(s); zc = lz + .050; P = np.zeros((BACK, 81, 3)); sn, cs = np.sin(th), np.cos(th)
    P[..., 0] = w[:, None] * np.sign(sn) * np.abs(sn) ** .82; P[..., 1] = FY(s)[:, None]; P[..., 2] = zc[:, None] + np.where(cs > 0, (tz - zc)[:, None] * np.abs(cs) ** .86, -.055 * np.abs(cs) ** .86)
    S = f.Surf(P, out=lambda q: q - np.array([0, -2., 2.6])); a, b = s[:, None], np.abs(np.degrees(th))[None]
    brow = .305 - .0015 * (b - 28); wr = a * 13 - b / 70
    d = .056 * G(a, brow, .040) * ss(8, 24, b) * ss(100, 78, b) - .016 * G(b, 0, 10) * G(a, .27, .16) - .056 * G(a, .42, .062) * G(b, 60, 22) + .052 * G(a, .42, .042) * G(b, 60, 12) - .011 * G(b, EYE(a), 2.6) * ss(.33, .35, a) * ss(.51, .49, a) + .034 * G(a, .31, .10) * G(b, 100, 15) + .0150 * (1 - np.abs(np.sin(wr * np.pi)) * 2) * ss(.49, .56, a) * ss(.88, .77, a) * ss(10, 30, b) * ss(104, 84, b) + .024 * G(a, .84, .055) * G(b, 88, 18) + .018 * G(b, 0, 13) * ss(.45, .6, a) + (.020 * G(b, SNARL(a), 7) - .012 * G(b, SNARL(a) + 15, 6)) * ss(.62, .72, a) * ss(1.0, .92, a) + .022 * G(a, .97, .06) * G(b, 52, 18) - .012 * G(b, 24, 9) * ss(.90, 1., a)
    P = P + S.normals() * d[..., None]; cap = []
    for j in range(1, CAP + 1):                          # evenly by width, so nothing puckers where it closes
        k = max(0., math.cos(j / CAP * math.pi / 2)) ** .8; u = (1 - k * k) ** .3125; k = 0. if j == CAP else k; q = P[-1].copy(); m = lz[-1] + .084; q[:, 0] *= k; q[:, 2] = m + (q[:, 2] - m) * k; bb = np.abs(np.degrees(th)); q[:, 1] -= .040 * math.sin(u * math.pi / 2) ** .6 + .014 * G(bb, 0, 40) * ss(0, .3, u) * ss(0, .5, k) - .050 * G(k, .62, .12) * G(bb, 54, 14) + .014 * G(k, .66, .12) * G(bb, 27, 9) + .010 * G(k, .60, .15) * G(bb, 82, 10) - .026 * ss(88, 120, bb) * ss(0, .6, k); cap.append(q)
    return f.Surf(np.concatenate([P, np.stack(cap)]), out=lambda q: q - np.array([0, -2., 2.6]))


def on_face(S, s, deg, d=0.):
    """A place on the face: s 0 (behind the brow) to 1 (nose), degrees round from the top, left positive."""
    return S.at(np.asarray(s, float) * (BACK - 1) / (BACK + CAP - 1), (np.asarray(deg, float) / 126 + 1) / 2, d)


def head(T, K):
    S = face(); rng = np.random.default_rng(3); sk = tack.skin_skull; nr = lambda s, d: S.normal(np.asarray(s, float) * (BACK - 1) / (BACK + CAP - 1), (np.asarray(d, float) / 126 + 1) / 2)
    nu, nv = R(52, 12 if h.lod() < 3 else 9), R(42, 12 if h.lod() < 3 else 8); W, H = 1.10, .96; uv = np.stack(np.meshgrid(np.linspace(0, W, nu + 1), np.linspace(0, H, nv + 1), indexing='ij'), -1); p = f.Part('face', 'AR_Main', sk); p.hard = False; p.rooted = True; p.plate(S, nu, nv, 'face', thick=.010, lip=.025, edges='uvV', kind='face', uv=uv, size=(W, H))
    # the roof of the mouth
    s = np.linspace(.02, 1.0, 25); x = np.linspace(-1, 1, 17); M = np.stack([np.stack([FW(s_) * .86 * x, 0 * x + FY(s_), FL(s_) - .004 + .070 * (1 - np.abs(x) ** 2.4) * ss(1.02, .9, s_) + .004 * np.sin(s_ * 60) * (1 - x ** 2)], -1) for s_ in s]); p = f.Part('palate', 'AR_Main', sk); p.hard = False; p.rooted = True; M = M[np.linspace(0, 24, R(22, 6)).astype(int)][:, np.linspace(0, 16, R(12, 4)).astype(int)]; p.grid(M, 'palate', flip=p._flip(M, np.broadcast_to(-Z, M.shape)), kind='palate')
    for sx in (-1, 1):
        z0, y0, x0 = 2.615, FY(.845), sx * .128; full = sx > 0; q = [(x0, y0, z0), (x0 + sx * .034, y0 - .036, z0 - .10), (x0 + sx * .042, y0 - .028, z0 - .22), (x0 + sx * .022, y0 + .022, z0 - .345)]
        if full:
            h.horn(f'fang{sx}', q, .036, sk, 'fang', n=20, sides=12)
        else:                                               # broken off on the horse it didn't get
            q = spline(np.array(q), 30)[:16]; p = h.horn(f'fang{sx}', q[[0, 5, 10, 15]], .036, sk, 'fang', n=12, sides=12, tip=.66, power=.45); e = q[15]; tn = unit(q[15] - q[13])
            for k, (g, L) in enumerate(((.4, .040), (1.9, .022), (3.2, .052), (4.6, .028), (5.5, .034)) if f.LOD[0] > .4 else ()):
                o = np.array([math.cos(g), math.sin(g), 0]) * .0135; h.horn(f'shard{k}', [e + o - tn * .012, e + o * .95 + tn * L * .5, e + o * .75 + tn * L], .0115, sk, 'fang', n=3, sides=5, uoff=.34)
        for k in range(5):
            u = .66 - k * .085; a = FW(u) * .86; L = (.066, .058, .072, .050, .058)[k] * (1.1 if (k + (sx > 0)) % 2 else .85); h.horn(f'tooth{sx}{k}', [(sx * a, FY(u), FL(u) + .015), (sx * a * 1.05, FY(u) - .006, FL(u) - L * .5), (sx * a * 1.02, FY(u) + .006, FL(u) - L)], .021, sk, 'tooth', n=5, sides=7)
        # eyes that somebody sewed shut
        p = f.Part(f'lids{sx}', 'AR_Main', sk); p.hard = False; p.loose = True
        for k in range(4 if h.lod() < 3 else 0):
            u = .352 + k * .047; c = EYE(u); w = (8, 11, 12, 9)[k]; t = (-.010, .006, -.004, .012)[k]; h.cross(p, on_face(S, u - t, sx * (c - w)), on_face(S, u + t, sx * (c + w)), nr(u, sx * c), .0068, .012, 5)
    for k, x in enumerate((-.078, -.028, .026, .076)):
        h.horn(f'front{k}', [(x, -2.268, 2.60), (x * 1.06, -2.294, 2.548), (x * 1.06, -2.284, 2.500 + .012 * (k % 2))], .018, sk, 'tooth', n=5, sides=7)
    # the blow that ended it, closed with scrap iron
    a, b = np.meshgrid(np.linspace(0, 1, 9), np.linspace(0, 1, 9), indexing='ij'); I = on_face(S, lerp(.13, .40, a) + .02 * (b - .5), lerp(-10, 27, b) + 18 * (a - .5), .007); IS = f.Surf(I, out=lambda q: q - np.array([0, -1.9, 2.6])); p = f.Part('scrap', 'AR_Main', sk); p.rooted = True; p.plate(IS, R(7, 3), R(5, 3), 'scrap', thick=.006, lip=.004, kind='iron')
    p = f.Part('scrap_rivets', 'AR_Main', sk); p.rooted = True
    for u, v in ((.12, .16), (.10, .82), (.88, .2), (.9, .84), (.5, .10), (.52, .9)):
        p.rivet(IS.at(u, v), IS.normal(u, v), .013, seg=8)
    # short fur on brow and cheeks, long over the eyes
    deg = lambda b: np.abs(b * 252 - 126); hair_at = lambda a, b: (ss(.29, .22, a) + .8 * ss(.50, .40, a) * ss(84, 100, deg(b)) + .30 * ss(.48, .40, a) * ss(34, 22, deg(b))) * (1 - np.clip(1.6 * G(a, .425 * .835, .050) * G(deg(b), 62, 21), 0, 1)) * (1 - np.clip(1.25 * G(a, .25, .12) * G(b * 252 - 126, 9, 20), 0, 1)); u, v, r = h.scatter(S, 560, 5, where=hair_at, box=(0, .55, .06, .94)); n = len(u); P, N = S.at(u, v), S.normal(u, v); h.fur('fur_face', P, N, h.flow(S, u, v, -np.ones(n), (v - .5) * 1.8, .24 + 0 * u), lerp(.034, .100, ss(.34, .10, u)) * r.uniform(.8, 1.2, n), lerp(.030, .048, ss(.34, .10, u)) * h.wide(), MID[:2] + DARK + DARK, K.one(P, skull=1), seed=6)
    for sx in (-1, 1):
        n = R(30, 5); a = rng.uniform(26, 84, n); u = .285 - .0015 * (a - 28) + rng.uniform(-.03, .015, n); P, N = on_face(S, u, sx * a), nr(u, sx * a); h.fur(f'fur_brow{sx}', P, N, unit(N * .8 + Y * .55 + X * sx * .5), rng.uniform(.05, .09, n), .036 * h.wide(), MID, K.one(P, skull=1), seed=7, droop=.3)
        # the ruff: from under the horse's ear down its cheek
        n = R(64, 14 if h.lod() < 3 else 7); t = rng.uniform(0, 1, n); P = spline(np.array([(.182, -1.755, 2.585), (.178, -1.690, 2.520), (.165, -1.635, 2.420), (.140, -1.585, 2.310)]), 60)[(t * 59).astype(int)] * [sx, 1, 1] + rng.normal(0, .008, (n, 3))
        for q in range(2):
            O = unit(P - np.array([0, -1.68, 2.44])); h.fur(f'fur_ruff{q}{sx}', P + O * .012 * q, O, O * .75 + Y * (.8 + .4 * q) - Z * .55, rng.uniform(.16, .27, n), .075 * h.wide(), MID if q else DARK, K.one(P, skull=1), seed=9 + q, droop=.7)
    return S


# ================================================================================================ the lower jaw
JAW = [(0, -1.378, 1.505), (.128, -1.358, 1.505), (.248, -1.292, 1.520), (.348, -1.160, 1.550), (.414, -.985, 1.595), (.448, -.800, 1.665)]
JAWLINE = spline(np.array(JAW), 24)
TUSK = [(.215, -1.300, 1.485), (.310, -1.425, 1.545), (.420, -1.510, 1.690), (.500, -1.515, 1.890), (.530, -1.440, 2.090), (.500, -1.335, 2.260)]


def jaw(T, K, cape):
    pts = spline(np.array([[-x, y, z] for x, y, z in JAW[:0:-1]] + JAW), 97); t = np.linspace(-1, 1, 97); out = unit(pts * [1, 1, 0] - np.array([0, -.85, 0])); n = R(60, 14 if h.lod() < 3 else 9) + 1; a = np.linspace(0, 2 * math.pi, R(16, 6 if h.lod() < 3 else 4) + 1); i = np.linspace(0, 96, n); g = lambda A: np.stack([np.interp(i, np.arange(97), A[:, c]) for c in range(3)], 1); tt = np.interp(i, np.arange(97), t)
    P, O = g(pts), g(out); hgt = .062 + .022 * G(tt, 0, .16) + .020 * ss(.72, 1., np.abs(tt)) + .004 * np.sin(tt * 40); wid = .026 + .016 * G(tt, 0, .20) + .008 * G(np.abs(tt), .30, .06); ca, sa = np.cos(a), np.sin(a); V = P[:, None] + Z * (hgt[:, None] * np.sign(sa) * np.abs(sa) ** .8)[..., None] + O[:, None] * (wid[:, None] * np.sign(ca) * np.abs(ca) ** .8 * (1 - .25 * sa))[..., None]
    for e in (0, -1):                                       # its ends are broken bone, closed
        V[e] = P[e] + (V[e] - P[e]) * .15
    p = f.Part('jaw', 'AR_Main', BREAST); p.rooted = True; p.grid(V, 'jaw', flip=P, kind='bone')
    for sx in (-1, 1):
        q = np.array(TUSK) * [sx, 1, 1]
        if sx > 0:
            h.horn('tusk1', q, .066, BREAST, n=34, sides=16, power=.62)
        else:                                               # the other one broke: a blade of scrap is lashed to the stump
            c = spline(q, 60); h.horn('tusk-1', c[[0, 7, 14, 21, 27]], .066, BREAST, 'stump', n=18, sides=16, tip=.60, power=.42); b = spline(np.array([c[17] + [-.030, -.010, 0], c[26] + [-.030, -.012, 0], c[36] + [-.035, -.020, 0], c[47] + [-.010, -.03, 0], c[56] + [.045, .02, .01], c[59] + [.10, .10, .02]]), 40); h.blade('scythe', b[::5], unit(np.array([-.35, -1, .25])), .064, .017, BREAST, n=22, shape=lambda s: np.maximum(1 - s ** 2.6, .02) * (.74 + .42 * np.sin(np.pi * np.clip(s * 1.25, 0, 1))))
            for k, (u, m) in enumerate(((18.5, 3), (23.5, 2))):
                u = int(u); tn = unit(c[u + 1] - c[u - 1]); A = unit(np.cross(tn, Z)); B = np.cross(tn, A); h.rope(f'splint{k}', h.ring(c[u] + [-.012, -.004, 0], A, B, .067 - .008 * k, .062 - .008 * k, 14, m, .017, tn), .0095, BREAST, 6, closed=False, n=14 * m)
        for k, (x, y, z) in enumerate(((.318, -1.215, 1.600), (.356, -1.132, 1.620), (.384, -1.050, 1.640), (.408, -.968, 1.665)) if f.LOD[0] > .2 else ()):
            s = (1, .8, 1.1, .9)[k]; h.horn(f'molar{sx}{k}', [(sx * x, y, z - .03), (sx * x * 1.01, y, z + .030 * s), (sx * x * 1.0, y + .005, z + .070 * s)], .026, BREAST, 'tooth', n=5, sides=7)
        tn = unit(q[1] - q[0]); A = unit(np.cross(tn, Z)); h.rope(f'root{sx}', h.ring(q[0] + tn * .075, A, np.cross(tn, A), .074, .074, 14, 3, .019, tn), .0105, BREAST, 6, n=42)
        for k, u in enumerate((.37, .60, .85)):             # what holds it
            c = np.array([np.interp(u, np.linspace(0, 1, 49), pts[48:, j]) for j in range(3)]) * [sx, 1, 1]; o = np.array([np.interp(u, np.linspace(0, 1, 49), out[48:, j]) for j in range(3)]) * [sx, 1, 1]; h.rope(f'lash{sx}{k}', h.ring(c, o, Z, .046, .082 if k < 2 else .092, 12, 3 - (k == 1), .020), .0115, BREAST, 5, n=12 * 3)
        for k, s0 in enumerate((.20, .43)):                # it hangs from the rope round the neck
            C = cape[sx]; g = np.linspace(0, 1, 40); z = C.S.at(0 * g + s0 / .8, g)[:, 2]; v1 = g[int(np.abs(z - (1.585 + .05 * k)).argmin())]; g = np.linspace(v1, .03, 6); h.rope(f'hang{sx}{k}', C.S.at(s0 / .8 + (g - v1) * (.05 - .09 * k), g, np.linspace(.052, .036, 6) + .012 * np.sin(np.pi * np.linspace(0, 1, 6))), .0135, C.skin, 7, 16).wings = k == 1
        e = np.array(JAW[-1]) * [sx, 1, 1]; h.rope(f'stay{sx}', [e + [0, -.05, .06], e + [-.005 * sx, .03, .15], np.array([.360 * sx, -.70, 1.86]), np.array([.270 * sx, -.635, 1.98])], .014, lambda K, V: tack.skin_rib_shoulder(K, V) if V[:, 0].mean() > 0 else h.other(tack.skin_rib_shoulder)(K, V), 7, 14).wings = True
    for k, x in enumerate((-.112, -.040, .038, .110)):
        s = (1, .82, .9, 1.05)[k]; h.horn(f'peg{k}', [(x, -1.365, 1.55), (x * 1.03, -1.392, 1.60), (x * 1.04, -1.390, 1.575 + .075 * s)], .024, BREAST, 'tooth', n=5, sides=7)


# ================================================================================================ what is still stuck in it
def shafts(T, K, S):
    at = [('rump', 1, .58, .20, (.42, .72, .62), .78, .017), ('rump', -1, .30, .34, (.80, .30, .50), .34, .0095), ('rump', -1, .47, .24, (.62, .62, .55), .40, .0095), ('cape', 1, .80, .40, (.80, .35, .62), .30, .0095), ('rump', 1, .80, .50, (.75, .75, .12), .30, .0095)]
    for k, (nm, sd, u, v, d, L, r) in enumerate(at if h.lod() < 3 else at[:1]):
        q = S[nm, sd]; c = q.S.at(np.array([u]), np.array([v]))[0]; d = unit(np.array(d) * [sd, 1, 1]); w = h.side_of(h.as_at(tack.skin_cloth, c * [sd, 1, 1]), sd); t = np.linspace(-.05, L, R(8, 3)); p = f.Part(f'shaft{k}', 'AR_Main', w); p.rooted = True; p.wings = k == 3; p.tube(c + d * t[:, None] + Z * (-.02 * (t / L) ** 2)[:, None], r, 7, 'wood', up=unit(np.cross(d, X + Z * .2))); e = c + d * L - Z * .02
        if k and h.lod() > 1:
            continue
        if k:                                               # an arrow: what is left of its feathers
            a = unit(np.cross(d, Z)); b = np.cross(d, a); n = 3; m = np.array([a * math.cos(x) + b * math.sin(x) for x in (.4, 2.5, 4.6)]); F = np.repeat(m, 2, 0); h.fur(f'fur_fletch{k}', np.repeat((e - d * .015)[None], 6, 0) - d * np.tile([0, .03], 3)[:, None], np.cross(F, d), unit(-d * 1. + F * .45), .10, .045, PALE, w(K, np.repeat(e[None], 6, 0)), seed=90 + k, droop=0, twist=.1, seg=2)
        else:                                               # the spear: a rag tied to it, and its splintered end
            c2 = c + d * (L * .80); a = unit(np.cross(d, Z)); b = np.cross(d, a); h.rope('spear_tie', h.ring(c2, a, b, .021, .021, 10, 4, .012, d), .0065, w, 5, n=40); n = 5; h.fur('fur_rag', np.repeat(c2[None], n, 0) + d * np.linspace(-.02, .03, n)[:, None], np.repeat(a[None], n, 0), unit(np.stack([Y * .9 + X * (.3 * i - .6) * .4 - Z * .5 for i in range(n)])), np.linspace(.34, .22, n), .11, ('rag0', 'rag1'), w(K, np.repeat(c2[None], n, 0)), K.one(np.repeat(c2[None], n, 0), tail_002=.5, pelvis_L=.5), seed=88, droop=1.1, twist=.6, seg=5, taper=.8)


def bone(name, a, b, r, skin):
    """A small long bone with knobs at both ends."""
    a, b = np.asarray(a, float), np.asarray(b, float); t = np.linspace(0, 1, R(9, 4)); p = f.Part(name, 'AR_Main', skin); p.rooted = p.loose = True; p.tube(a + (b - a) * t[:, None], r, 7, 'bit', scale=.72 + .55 * np.abs(2 * t - 1) ** 3 - .75 * (np.abs(2 * t - 1) > .99), up=X); return p


def trophies(T, K):
    """What rattles: tied to the skirt's joints, so it swings. The carved horse hangs from the tusk by itself (armour_float.py, hang_tusk: its place is c)."""
    if f.LOD[0] < .2:
        return
    q = spline(np.array(TUSK), 60); k = q[42]; tn = unit(q[43] - q[41]); A = unit(np.cross(tn, X)); c = k + [.046, .004, -.040]
    def w(K, V):                                            # the string's top stays at the tusk, from c on it hangs and swings
        t = ss(-.006, .020, c[2] - V[:, 2])[:, None]; return K.one(V, spine_006=.58, chest=.28, breast_L=.07, breast_R=.07) * (1 - t) + K.one(V, hang_tusk=1) * t
    h.rope('string2', h.ring(k, A, np.cross(tn, A), .043, .043, 12, 3, .010, tn), .0060, BREAST, 5, n=36, island='cord'); h.rope('string0', [k + [.040, -.004, .004], c, c + [.003, .002, -.050], c + [.002, 0, -.108]], .0048, w, 4, 7, island='cord')
    M = np.array([[-.89, -.45, 0], [.45, -.89, 0], [0, 0, 1.]]) * 1.35; q = lambda *v: c + [0, 0, -.115] + M @ np.array([v[0], v[1], v[2] + .004]); toy = f.Part('toy', 'AR_Main', h.stiff(hang_tusk=1)); toy.rooted = toy.loose = True          # somebody carved it: a hand long
    def wood(*a, r=.016, k=None, n=5):
        t = np.array([q(*v) for v in a]); toy.tube(spline(t, max(2, R(n, 2))), r * 1.25, 6, 'toy', scale=k if k is None else np.interp(np.linspace(0, 1, max(2, R(n, 2))), np.linspace(0, 1, len(k)), k))
    wood((0, .056, .002), (0, .050, 0), (0, .010, -.004), (0, -.036, .002), (0, -.046, .004), r=.021, k=(.25, .95, .86, 1., .3), n=8); wood((0, -.028, .006), (0, -.050, .034), (0, -.058, .060), r=.016, k=(1.25, .95, .72)); wood((0, -.047, .064), (0, -.070, .054), (0, -.096, .036), (0, -.099, .033), r=.0125, k=(.8, 1.1, .72, .2)); wood((0, .050, .006), (0, .068, -.002), (0, .072, -.040), r=.0065, k=(1, 1.1, .5), n=4)
    for x in (-.007, .007):
        wood((x, -.046, .068), (x * 1.3, -.044, .088), r=.0055, k=(1, .15), n=2)
    for y, d in ((-.032, -.010), (.042, .012)):
        for x in (-.011, .011):
            wood((x, y, -.008), (x * 1.1, y + d * .4, -.042), (x * 1.1, y + d, -.074), r=.0080, k=(1.2, .75, .95), n=4)
    w1 = h.stiff(skirt_fl=1); c = np.array([.500, -.700, 1.640]); h.rope('string3', h.ring(c + [-.01, 0, .01], X, Y, .026, .040, 10, 3, .012, Z), .0060, w1, 5, 30, island='cord')
    for k, (dy, L) in enumerate(((-.032, .17), (.004, .21), (.034, .14))):
        bone(f'knuckle{k}', c + [.010, dy, .01], c + [.022, dy * 1.7, .01 - L], .0145, w1)
    w = h.stiff(skirt_rr=1); c = np.array([-.492, .640, 1.560]); h.rope('string1', h.ring(c, X, Y, .030, .042, 10, 3, .012, Z), .0060, w, 5, 30, island='cord')
    for k, (dx, dy, L, r) in enumerate(((0, -.030, .30, .019), (-.020, .004, .25, .016), (.012, .034, .33, .018), (-.012, .050, .19, .013))):
        bone(f'rattle{k}', c + [dx * .7, dy * .7, .05 - .01 * k], c + [dx * 1.6 - .012, dy * 2.1, .05 - L], r, w)


def build(T, K, S):
    h.NRM.clear(); UNDER.clear(); C = cover(T, K); head(T, K); jaw(T, K, {sd: C['cape', sd] for sd in (-1, 1)}); shafts(T, K, C); trophies(T, K)


def finish(body, K, obs):
    """The coat under the hide goes along with the hide instead of with the legs, and lies deeper; at the edge both are one again. (FULL = True would thin the haunch below this hem as well.)"""
    h.soften(obs); done = []; V, F, n = [], [], 0; low = lambda P: ss(-1.585, -1.52, P[:, 1])          # not the head: between the jaw bones a look upwards meets the hide too, and skin that stays with the saddle there is pulled out like a funnel when the neck stretches

    def side(K, P):          # each side for its own half, and once: far from the ribs every point looks through hundreds of neighbours
        if not done or not np.array_equal(done[0], P):
            left = P[:, 0] > 0; W = np.empty((len(P), len(K.names))); W[left] = tack.skin_cloth(K, P[left]); W[~left] = h.other(tack.skin_cloth)(K, P[~left]); done[:] = P.copy(), W
        return done[1]
    for q in UNDER:
        a, b = q.shape[:2]; V += q.reshape(-1, 3).tolist(); F += [(n + i * b + j, n + i * b + j + 1, n + (i + 1) * b + j + 1, n + (i + 1) * b + j) for i in range(a - 1) for j in range(b - 1)]; n += a * b
    k = horse.conform(body, BVHTree.FromPolygons(V, F), K, side, legs=.8, zone=low); m = horse.conform(body, build_.tree([o for o in obs if o.name[2:].startswith(('quilt', 'cape', 'rump'))]), K, side, room=.035, zone=low); print('HUG', k, m, 'points of the coat go with the hide')
