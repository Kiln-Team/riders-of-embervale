"""What Frostfang is made of: crystals, shards of split steel, antlers, fangs, fur. Every stiff thing is a piece of its own that goes with the joints at its root.
Random choices hang on a piece's own number, so a coarser level drops pieces and never moves the ones that stay."""
import math

import numpy as np

import build
import forge as f
import hair
import tack
from forge import R, lerp, spline, ss

X, Z = np.array([1., 0, 0]), np.array([0, 0, 1.])
FUR = []                                                   # the fur's parts, for the soft light in finish()


def unit(v):
    v = np.asarray(v, float); return v / max(np.linalg.norm(v), 1e-9)


def dice(*n):
    return np.random.default_rng([int(abs(k)) for k in n])


def some(n, keep=(1., .75, .50, .22)):
    """Which of the finest level's n locks this level keeps: each stays where it was and as it was, and what a coarser level keeps, the finer one has too. Picked with the golden ratio: every second one would be only the light or only the dark ones."""
    part = keep[0] if f.LOD[0] > .9 else keep[1] if f.LOD[0] > .45 else keep[2] if f.LOD[0] > .2 else keep[3]; return [j for j in range(n) if part >= 1 or j * .6180339887 % 1 < part]


def distant():
    """The last level, from 60 m: a point of the picture is 6 cm there, so small things are left out and big ones get by with few faces."""
    return f.LOD[0] < .15


def rigid(fn, at):
    """One set of weights for a whole piece: those of `fn` at its root. Right of the middle (x < 0) the joints change sides."""
    at = np.asarray(at, float).reshape(1, 3)

    def w(K, V):
        right = at[0, 0] < -1e-6; W = fn(K, at * [-1, 1, 1] if right else at)
        return np.repeat(W[:, [K.ix[build.swap(n)] for n in K.names]] if right else W, len(V), 0)
    return w


def near_neck(K, V):
    return K.near(V, 12, ('neck_', 'spine_006', 'chest'))


def piece(name, fn, at, mat='AR_Main', **say):
    p = f.Part(name, mat, rigid(fn, at)); [setattr(p, k, v) for k, v in say.items()]; return p


# ------------------------------------------------------------------------------------------------ crystal
CRY = (.22, .44)                                           # the picture of one stone, metres: once around, and its length


def crystal(p, at, d, L, r, seed, flat=.72, sides=6, sink=.14, tip=.32, isl='cry', kinds=3, slim=.4, face=None, root=1.):
    """A six-sided stone with a slanting point, sunk into what it grows from. slim: 0 a stout prism, 1 a spike that is thickest at its root. face: where the broad side of a flat one looks. root: how thick it starts, for one that lies flat and shows its root."""
    g = dice(seed, 7); d = unit(d); u = unit(np.cross(d, unit([.31, .22, 1.]) if abs(d[2]) < .93 else X)); v = np.cross(d, u); a0 = g.uniform(0, 6.28); u, v = u * math.cos(a0) + v * math.sin(a0), v * math.cos(a0) - u * math.sin(a0)
    if face is not None:
        v = unit(np.asarray(face, float) - d * (np.asarray(face, float) @ d)); u = np.cross(v, d)
    ja, jk, js = g.uniform(-.17, .17, 6), g.uniform(-.20, .20, 6), g.uniform(.60, 1.30, 6); lean = (u * g.uniform(-.5, .5) + v * g.uniform(-.4, .4)) * r
    if distant():
        w = 2 * math.pi * np.arange(3)[:, None] / 3 + .5; p.sharp = 14.; p.island(f'{isl}{seed % kinds}', *CRY, kind=isl); s = CRY[0] / 3; return p.add(np.concatenate([np.asarray(at, float) - d * sink * L + (np.cos(w) * u + np.sin(w) * flat * v) * r * 1.15, [np.asarray(at, float) + d * L + lean]]), [(k, (k + 1) % 3, 3) for k in range(3)], [[(k * s, 0), ((k + 1) * s, 0), ((k + .5) * s, CRY[1])] for k in range(3)], f'{isl}{seed % kinds}')
    n = sides if f.LOD[0] > .4 else 4; i = np.linspace(0, 6, n, endpoint=False).astype(int); a = 2 * math.pi * (np.arange(n) / n + ja[i] / 6); q = (np.cos(a) * (1 + jk[i]))[:, None] * u + (np.sin(a) * (1 + jk[i]) * flat)[:, None] * v; at = np.asarray(at, float)
    rows = [(-sink * L * np.ones(n), (.82 + .30 * slim) * root), (.34 * L * np.ones(n), 1. - .12 * slim)] if f.LOD[0] > .4 else [(-sink * L * np.ones(n), (.9 + .1 * slim) * (.4 + .6 * root))]; rows += [(L * (1 - tip * js[i]), .80 - .32 * slim)]
    P = [at + d * z[:, None] + q * r * k for z, k in rows] + [np.repeat((at + d * L + lean)[None], n, 0)]; P = np.stack(P); P = np.concatenate([P, P[:, :1]], 1); h = np.concatenate([np.stack([np.append(z, z[0]) for z, _ in rows]), np.full((1, n + 1), L)]); h = (h + sink * L) / (L * (1 + sink))
    uv = np.stack([np.broadcast_to(np.linspace(0, CRY[0], n + 1), h.shape), h * CRY[1]], -1); p.sharp = 14.; p.grid(P, f'{isl}{seed % kinds}', flip=np.stack([at + d * q for q in (-sink * L, .34 * L, .7 * L, L)])[[0, 1, 2, 3] if len(P) == 4 else [0, 2, 3]], uv=uv, size=CRY, kind=isl)


def cluster(name, fn, at, n, seed, stones, slim=.4, **say):
    """Stones out of one wound: [(direction, length, thickness), ...], all on the same joints."""
    p = piece(name, fn, at, rooted=True, **say)
    for k, (d, L, r, *off) in enumerate(stones):
        if distant() and k and L < .32:
            continue
        crystal(p, np.asarray(at, float) + (np.asarray(off[0], float) if off else 0), d, L, r, seed + k, slim=slim, flat=.72 + .18 * slim)
    return p


# ------------------------------------------------------------------------------------------------ steel
SH = (.16, .30)


def blade(p, C, N, wl, wr, h, seed, isl=None, kinds=4, jag=1.):
    """A blade of split steel along a path: keel, two broken flanks, a flat back. C, N: points and outward normals from root to point; wl, wr: how wide to its left and right; h: how high the keel."""
    g = dice(seed, 13); C, N, wl, wr, h = [np.asarray(q, float) for q in (C, N, wl, wr, h)]; m = len(C); jx, jh = g.uniform(-.14, .14, (3, m)) * jag, g.uniform(-.24, .24, (3, m)) * jag; je = g.uniform(-.13, .13, (2, m)) * jag; T = np.gradient(C, axis=0); T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9); N = N - T * (N * T).sum(1, keepdims=True); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); S = np.cross(T, N)
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]); t = L / L[-1]
    if f.LOD[0] < .4:
        k = np.unique([0, m // 2, m - 1] if distant() else [0, m // 3, 2 * m // 3, m - 1]); C, N, S, wl, wr, h, t, jx, jh, je = C[k], N[k], S[k], wl[k], wr[k], h[k], t[k], jx[:, k], jh[:, k], je[:, k]
    col = [(-wl * (1 + je[0]), 0 * h), (-wl * (.52 + jx[0]), .68 * h * (1 + jh[0])), ((wl + wr) / 2 * jx[1] * .5, h * (1 + .35 * jh[1])), (wr * (.52 + jx[2]), .68 * h * (1 + jh[2])), (wr * (1 + je[1]), 0 * h), ((wr - wl) * .3, -.20 * h)]; un = [0, .25, .5, .75, 1., .5, 0]
    if f.LOD[0] < .4:
        col = [col[0], col[2], col[4]]; un = [0, .5, 1., 0]
    P = np.stack([C + S * x[:, None] + N * y[:, None] for x, y in col], 1); P = P if distant() else np.concatenate([P, P[:, :1]], 1); un = un[:P.shape[1]]; W, H = SH if isl is None else (float((wl + wr).max()) * 1.15, float(L[-1])); uv = np.stack([np.broadcast_to(np.array(un) * W, P.shape[:2]), np.broadcast_to(t[:, None] * H, P.shape[:2])], -1)
    p.sharp = 11.; p.grid(P, isl or f'sh{seed % kinds}', flip=C + N * (h * .25)[:, None], uv=uv, size=(W, H), kind='sh')


# outlines of split stone: along, left and right half width, keel. Straight breaks, never a leaf
FORMS = [np.array([[0, .42, .50, .70], [.24, 1.02, .78, 1.], [.46, .80, 1.00, .95], [.74, .58, .46, .70], [1., 0, 0, 0]]),
         np.array([[0, .55, .40, .70], [.20, .80, 1.05, 1.], [.58, .96, .62, .90], [.80, .40, .50, .60], [1., 0, 0, 0]]),
         np.array([[0, .45, .45, .75], [.30, 1.06, .92, 1.], [.62, .66, .84, .85], [.86, .46, .20, .50], [1., .10, 0, 0]])]


def shard(p, at, n, d, L, W, seed, lift=.22, curl=.25, high=.24, isl=None, skew=0., form=None):
    """A blade that stands on the coat. n: out of the body, d: where the point looks, lift and curl: how it leaves the body (radians), skew: one flank broader than the other."""
    n = unit(n); d = np.asarray(d, float); d = unit(d - n * (d @ n)); form = FORMS[seed % 3] if form is None else form; t = form[:, 0]; a = lift + curl * t; am = np.concatenate([[lift], (a[1:] + a[:-1]) / 2]); dt = np.diff(np.concatenate([[0], t])) * L; C = np.asarray(at, float) + np.cumsum((d * np.cos(am)[:, None] + n * np.sin(am)[:, None]) * dt[:, None], 0); N = n * np.cos(a)[:, None] - d * np.sin(a)[:, None]
    blade(p, C, N, form[:, 1] * W / 2 * (1 + skew), form[:, 2] * W / 2 * (1 - skew), form[:, 3] * W * high, seed, isl); return C, N


def facets(p, G, isl, seed, thick=.006, rim='uUvV', **opts):
    """A grid of points as broken stone: triangles, each its own flat face, and a rim of real thickness."""
    G = np.asarray(G, float); nu, nv = G.shape[:2]; N = f.Surf(G).normals(); out = opts.pop('out'); N = N * (1 if (N * out(G)).sum() > 0 else -1); g = dice(seed, 5); cu = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=-1).mean(1))]); cv = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(G, axis=1), axis=-1).mean(0))])
    w, h = opts.pop('size', (cu[-1], cv[-1])); cu, cv = cu / cu[-1] * w, cv / cv[-1] * h; p.island(isl, w, h, **opts); ix = np.arange(nu * nv).reshape(nu, nv); F, T = [], []; uv = np.stack(np.meshgrid(cu, cv, indexing='ij'), -1)
    for i in range(nu - 1):
        for j in range(nv - 1):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; a, b, c, e = [G[k] for k in q]; m = (a + b + c + e) / 4; way = N[i, j]
            up1, up2 = ((a + c) / 2 - m) @ way, ((b + e) / 2 - m) @ way; one = (up1 > up2) if g.random() < .85 else (up1 <= up2)
            for k in (((0, 1, 2), (0, 2, 3)) if one else ((0, 1, 3), (1, 2, 3))):
                w = [q[z] for z in k]; A = [G[z] for z in w]; nn = np.cross(A[1] - A[0], A[2] - A[0])
                if np.linalg.norm(nn) < 1e-9:
                    continue
                w = w if nn @ way > 0 else w[::-1]; F.append([ix[z] for z in w]); T.append([uv[z] for z in w])
    p.sharp = 6.; p.add(G.reshape(-1, 3), F, T, isl)
    for e in rim if f.LOD[0] > .15 else '':
        L, M, inn = {'u': (G[0], N[0], G[1] - G[0]), 'U': (G[-1], N[-1], G[-2] - G[-1]), 'v': (G[:, 0], N[:, 0], G[:, 1] - G[:, 0]), 'V': (G[:, -1], N[:, -1], G[:, -2] - G[:, -1])}[e]; inn = inn / np.maximum(np.linalg.norm(inn, axis=-1, keepdims=True), 1e-9)
        Q = np.stack([L, L - M * thick, L - M * thick * 1.3 + inn * .014], 1); l = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=-1))]); u = np.zeros(Q.shape[:2] + (2,)); u[..., 0] = l[:, None]; u[..., 1] = [.004, .004 + thick, .022]; p.grid(Q, 'rim', flip=L - M * .003 + inn * .02, uv=u, size=(1., .026), band=True)


# ------------------------------------------------------------------------------------------------ horn
def horn(p, path, r, tip=.06, isl='antler', sides=9, n=22, power=1.25, base=1.):
    """A curved, tapering thing through the points of `path`: beam, tine, fang, claw."""
    q = spline(np.asarray(path, float), R(n, 4)); a = np.linspace(0, 1, len(q)); p.sharp = 60.; p.tube(q, r, sides=sides, island=isl, scale=base * (1 - (1 - tip) * a ** power)); return q


# ------------------------------------------------------------------------------------------------ fur
FU = (.10, .30); KINDS = 4


class Fur(f.Part):
    """Locks as cards. Each has a root on the coat and goes over, towards its tip, to a second set of joints."""

    def __init__(self, name, root, tip=None, most=.6):
        super().__init__(name, 'AR_Soft', self.weigh); self.root, self.tip, self.most, self.at, self.s = root, tip, most, [], []; self.sharp = 180.; FUR.append(self)

    def lock(self, P, N, w, kind, bulge=.16, point=.45):
        P, N = np.asarray(P, float), np.asarray(N, float); P, N = (P[[0, len(P) // 2, -1]], N[[0, len(N) // 2, -1]]) if distant() else (P, N); m = len(P); t = np.gradient(P, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); N = N - t * (N * t).sum(1, keepdims=True); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); S = np.cross(t, N); s = np.linspace(0, 1, m); w = w * (.72 + .40 * np.sin(math.pi * np.clip(s * .95, 0, 1))) * (1 - point * s ** 3)
        c = np.array([-1, 0, 1.]) if f.LOD[0] > .4 else np.array([-1, 1.]); G = P[:, None] + S[:, None] * (c[None] * w[:, None] / 2)[..., None] + N[:, None] * (bulge * w[:, None] * (1 - np.abs(c[None])))[..., None]; k = kind % KINDS; u = (c + 1) / 2 * FU[0]; u = FU[0] - u if (kind // KINDS) % 2 else u
        self.grid(G, f'fur{k}', flip=True, uv=np.stack([np.broadcast_to(u, G.shape[:2]), np.broadcast_to(s[:, None] * FU[1], G.shape[:2])], -1), size=FU, kind='fur'); self.at.append(np.repeat(P[:1], G.shape[0] * G.shape[1], 0)); self.s.append(np.repeat(s, len(c)))

    def weigh(self, K, V):
        A, s = np.concatenate(self.at), np.concatenate(self.s); side = A[:, 0] < -1e-6; W = self.root(K, A * np.where(side, -1, 1)[:, None] * [1, 0, 0] + A * [0, 1, 1]); perm = [K.ix[build.swap(n)] for n in K.names]; W = np.where(side[:, None], W[:, perm], W)
        if self.tip:
            k = (self.most * ss(.10, .90, s))[:, None]; W = W * (1 - k) + self.tip(K, A) * k
        return W


def fall(T, p, d, length, steps, lift, g=.45, wind=(0, 0, 0), foot=-.006):
    """A lock that leaves the coat along d, falls and lies `lift` metres off."""
    return hair.Hair.drape(None, T, p, d, length, steps, lambda u: foot + (lift - foot) * ss(0, .45, u), g=g, wind=wind)


def under_rein(T, P):
    """The rein presses the fur down where it crosses it, so that it lies on top all the way from the neck to the saddle."""
    if not tack.REIN:
        return P
    Q, O = tack.REIN; S = np.where(P[:, :1] < 0, -1., 1.) * [1, 0, 0] + [0, 1, 1]; A = P * S; D = A[:, None] - Q[None]; h = (D * O[None]).sum(-1); t = np.linalg.norm(D - h[..., None] * O[None], axis=-1); t[:, :len(Q) // 8] = 9; j = t.argmin(1); k = np.arange(len(A)); down = np.maximum(h[k, j] + .022, 0) * ss(.13, .06, t[k, j]) * (np.abs(h[k, j]) < .20); A = A - O[j] * down[:, None]
    for i in np.nonzero(down > 1e-4)[0]:
        c, n = [np.array(x) for x in T.nearest(A[i])[:2]]; A[i] += n * max(0, .005 - (A[i] - c) @ n)
    return A * S


# ------------------------------------------------------------------------------------------------ places
def on_neck(T, i, deg, side=1):
    """Place i of the neck (0 withers, 60 poll), deg around it from the crest: point, outward, along (towards the poll)."""
    ax, tan, up = tack.neck_axis(T); L = len(ax); g = lambda A: np.array([np.interp(i, np.arange(L), A[:, c]) for c in range(3)]); C, U, t = g(ax), g(up), g(tan); a = math.radians(deg); d = U * math.cos(a) + X * side * math.sin(a); r = T.far(C, d, .8)
    return C + d * (r if np.isfinite(r) else .25), d, t


def on_chest(T, phi, z, side=1, d=0.):
    a = math.radians(phi); v = np.array([side * math.sin(a), -math.cos(a), 0]); r = T.far((0, tack.CF, z), v, 1.); p = np.array([0, tack.CF, z]) + v * r; n = np.array(T.nearest(p)[1]); return p + n * d, unit(n + v), v


def on_body(T, y, el, side=1, d=0.):
    """At y, el degrees up from the barrel's widest line."""
    a = math.radians(el); v = np.array([side * math.cos(a), 0, math.sin(a)]); r = T.full.far((0, y, tack.ZC), v, 1.2); p = np.array([0, y, tack.ZC]) + v * (r if np.isfinite(r) else .4); n = np.array(T.full.nearest(p)[1]); return p + n * d, unit(n + v * .3), v


def soft_light(obs, T):
    """Fur is lit as one soft mass, not card by card: each corner looks the way the coat below it does, and a little up."""
    from mathutils import Vector
    names = {'T_' + p.name for p in FUR}
    for o in obs:
        if o.name.split('.')[0] in names:
            N = [unit(np.array(T.nearest(Vector(v.co))[1]) * .55 + unit(np.array(v.co) - np.array([0, np.clip(v.co[1], -1.3, .7), 1.75 + .55 * float(ss(-.8, -1.4, v.co[1]))])) * .55 + Z * .25) for v in o.data.vertices]; o.data.normals_split_custom_set_from_vertices([tuple(n) for n in N])
