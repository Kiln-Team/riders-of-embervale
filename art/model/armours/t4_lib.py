"""Tools of the tier 4 armour: a part made of many stiff things (each goes with one joint mix, taken where it sits), a scale, a blade, a limb (horn, wing bone), a sword."""
import math

import numpy as np

import forge as f
import tack
from forge import R, Part, lerp, spline, ss

X, Y, Z = np.eye(3)


def unit(v):
    v = np.asarray(v, float); return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


class Many(Part):
    """Many stiff things in one part. `skin(K, V)` is asked once for each thing, at the point `at` it was given: nothing in it bends."""

    def __init__(self, name, skin, mat='AR_Main', mirror=False, **say):
        super().__init__(name, mat, self.weigh, mirror); self.base, self.now, self.lumps = skin, None, []; vars(self).update(say)

    def sit(self, at, skin=None):
        self.now = (skin or self.base, None if at is None else np.asarray(at, float)); return self

    def add(self, V, F, T, island):
        n = self.n; super().add(V, F, T, island); self.lumps.append((n, self.n, self.now or (self.base, None)))

    def weigh(self, K, V):
        W = np.zeros((len(V), len(K.names)))
        for a, b, (skin, at) in self.lumps:
            W[a:b] = skin(K, V[a:b]) if at is None else np.repeat(skin(K, at[None]), b - a, 0)
        return W


def frame(n, t):
    n = unit(n); t = np.asarray(t, float); t = unit(t - n * (t @ n)); return n, t, np.cross(n, t)


# ------------------------------------------------------------------------------------------------ scales
WIDE = f.curve([0, .28, .55, .80, 1], [.80, 1.0, .90, .50, 0.])
SIZE = (.12, .14)          # every scale's picture is this large, whatever its own size


def far():
    """The level for 60 m and beyond: only what makes the outline and the colour, with shapes of its own."""
    return f.LOD[0] < .2


def scale(p, c, n, t, w, l, isl='scale0', lift=.006, tip=.018, keel=.010, roll=.0, bow=.0, wide=WIDE):
    """A pointed scale: c the middle of its root, n outwards, t towards the tip. `tip` = how far the point stands off, `keel` the ridge, `bow` how round it lies across (1 / radius in metres)."""
    n, t, s = frame(n, t)
    if roll:
        a = math.radians(roll); s, t = s * math.cos(a) + t * math.sin(a), t * math.cos(a) - s * math.sin(a)
    if far():                                            # a kite of two faces
        c = np.asarray(c, float); m = c + t * l * .36 + n * (lift + tip * .25 - bow * w * w / 8); P = np.array([[c + n * (lift + keel * .4), m - s * w / 2], [m + s * w / 2, c + t * l + n * (lift + tip)]]); p.grid(P, isl, flip=True, uv=np.array([[[.5, .22], [0, .36]], [[1, .36], [.5, 1]]]) * SIZE, size=SIZE, fixed=True, kind='scale'); return
    k = f.LOD[0]; v = np.array([0, .30, .58, .82, 1]) if k > .8 else np.array([0, .32, .68, 1]) if k > .4 else np.array([0, .35, 1]); u = np.array([-1, -.80, 0, .80, 1]) if k > .8 else np.array([-1, 0, 1.])
    U, V = np.meshgrid(u, v, indexing='ij'); half = wide(V) * w / 2; h = lift + tip * V ** 1.3 + keel * (1 - np.abs(U)) * (.35 + .65 * np.sin(math.pi * np.clip(V, 0, 1) ** .8)) - bow * half ** 2 / 2 - .006 * (np.abs(U) > .99) * (k > .8)
    P = np.asarray(c, float) + s * (U * half)[..., None] + t * (V * l)[..., None] + n * h[..., None]
    uv = np.stack([(U * wide(V) * .5 + .5) * SIZE[0], V * SIZE[1]], -1); p.grid(P, isl, flip=True, uv=uv, size=SIZE, fixed=True, kind='scale')


# ------------------------------------------------------------------------------------------------ blades and limbs
def along_uv(P, size):
    n, m = P.shape[:2]; return np.stack(np.meshgrid(np.linspace(0, size[0], n), np.linspace(0, size[1], m), indexing='ij'), -1)


def blade(p, path, flat, w, thick, isl, taper=None, size=(.30, .06), kind='blade'):
    """A blade with a ridge on both sides along a path. `flat` = which way it is broad."""
    path = np.asarray(path, float); n = len(path); a = np.linspace(0, 1, n); tan = unit(np.gradient(path, axis=0)); F = np.broadcast_to(np.asarray(flat, float), path.shape); F = unit(F - tan * (F * tan).sum(1, keepdims=True)); B = np.cross(tan, F)
    q = taper(a) if taper else 1 - a ** 2.2; q = np.maximum(q, 1e-5)
    if far():                                            # a flat strip
        P = np.stack([path + F * (w / 2 * q)[:, None], path - F * (w / 2 * q)[:, None]], 1); p.grid(P, isl, uv=along_uv(P, (size[0], size[1] / 2)), size=size, fixed=True, kind=kind); return
    P = np.stack([path + F * (w / 2 * q)[:, None], path + B * (thick / 2 * np.minimum(1, q * 1.4))[:, None], path - F * (w / 2 * q)[:, None], path - B * (thick / 2 * np.minimum(1, q * 1.4))[:, None], path + F * (w / 2 * q)[:, None]], 1)
    p.grid(P, isl, flip=path, uv=along_uv(P, size), size=size, fixed=True, kind=kind)


def limb(p, path, r, isl, sides=8, size=(.50, .16), kind='horn', squash=1., up=None, ring=0.):
    """A round thing that gets thinner: r = radius along it (a function of 0 to 1). `ring` = growth rings, as a share of the radius."""
    path = np.asarray(path, float); n = len(path); a = np.linspace(0, 1, n); tan = unit(np.gradient(path, axis=0)); u = np.asarray(up if up is not None else Z, float); U = unit(u - tan * (tan @ u)[:, None]); S = np.cross(tan, U); q = np.maximum(r(a), 1e-5)
    if ring:
        q = q * (1 + ring * np.where(np.arange(n) % 2, 1, -1) * ss(1, .7, a))
    m = max(3, R(sides, 3)) + 1; g = np.linspace(0, 2 * math.pi, m); P = path[:, None] + (S[:, None] * np.cos(g)[None, :, None] * squash + U[:, None] * np.sin(g)[None, :, None]) * q[:, None, None]
    p.grid(P, isl, flip=path, uv=along_uv(P, size), size=size, fixed=True, kind=kind)


def box(p, c, ax, ay, az, isl='box', size=(.2, .2)):
    """A block: centre and three half axes."""
    c, ax, ay, az = [np.asarray(q, float) for q in (c, ax, ay, az)]
    for a, b, n in ((ax, ay, az), (ay, az, ax), (az, ax, ay)):
        for s in (1, -1):
            P = np.array([[c + n * s + a * i + b * j for j in (-1, 1)] for i in (-1, 1)]); p.grid(P, isl, flip=p._flip(P, np.broadcast_to(n * s, P.shape)), uv=along_uv(P, size), size=size, fixed=True, kind='box')


# ------------------------------------------------------------------------------------------------ surfaces the pieces lie on (left half)
def neck(T, n=57, m=29, i0=3., i1=62., span=(98, 78), off=.014):
    """u from the withers (0) to the poll (1), v from the crest (0) down the side (1)."""
    ax, tan, up = tack.neck_axis(T); i = np.linspace(i0, i1, n); L = np.arange(len(ax)); g = lambda A: np.stack([np.interp(i, L, A[:, k]) for k in range(3)], 1); C, U = g(ax) + tan[-1] * (np.maximum(i - 59, 0) * np.linalg.norm(ax[-1] - ax[-2]))[:, None], g(up)
    th = np.radians(np.linspace(span[0], span[1], n)[:, None] * np.linspace(0, 1, m)[None]); O = np.repeat(C[:, None], m, 1); D = np.sin(th)[..., None] * X + np.cos(th)[..., None] * U[:, None]
    return f.Surf(f.raysurf(T, O, D, off, 12, hold=.006, reach=.7), out=lambda q: q - O)


TOP, LOW = f.curve([0, 12, 28, 45, 65, 85, 100], [1.800, 1.805, 1.870, 1.945, 1.985, 1.970, 1.930]), f.curve([0, 12, 28, 45, 65, 85, 100], [1.405, 1.410, 1.425, 1.450, 1.500, 1.580, 1.660])


def chest(T, n=49, m=33, span=100, off=.022):
    """u around from the middle of the breast (0) to behind the shoulder (1), v from the collar to the lower edge."""
    g = np.linspace(0, span, n); phi = np.radians(g); t = np.linspace(0, 1, m); O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = TOP(g)[:, None] * (1 - t) + LOW(g)[:, None] * t; D = np.repeat(np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)[:, None], m, 1)
    return f.Surf(f.raysurf(T, O, D, off, 18, hold=.010, convex=True), out=lambda q: q - np.array([0, tack.CF, 1.6]))


FOOT = f.curve([0, .2, .45, .75, 1], [-.03, -.14, -.225, -.215, -.12])


def croup(T, n=53, m=33, y0=.225, end=.17, e0=88., off=.018):
    """u from the cantle (0) round the haunch to beside the tail (1), v from the spine (0) down (1)."""
    q = np.linspace(0, 1, n); s = np.linspace(tack.NF + (y0 - tack.CF), tack.LEN - end, n); a = math.radians(e0) * .42; k = a + (FOOT(q) - a)[:, None] * np.linspace(0, 1, m)[None]; E = np.where(k > 0, np.degrees(k / .42), k)
    P = tack.shell(T, s, E, off, smooth=16, hold=.006, flare=.03); return f.Surf(P, out=lambda q: q - np.stack([0 * q[..., 0], np.clip(q[..., 1], tack.CF, tack.CR - .1), 0 * q[..., 2] + tack.ZC - .1], -1))


def on(S, u, v, d=0.):
    """Point, normal and the two ways along the surface (unit) at one place, with how long the surface is there per unit of u and v."""
    e = .02; a, b, c, g = S.at([u - e], [v])[0], S.at([u + e], [v])[0], S.at([u], [v - e])[0], S.at([u], [v + e])[0]; du = (min(1, u + e) - max(0, u - e)); dv = (min(1, v + e) - max(0, v - e))
    return S.at([u], [v], d)[0], S.normal([u], [v])[0], unit(b - a), unit(g - c), np.linalg.norm(b - a) / du, np.linalg.norm(g - c) / dv


# ------------------------------------------------------------------------------------------------ the swords
def sword(p, c, out, broad, blade_len=.24, w=.050, guard=.18, grip=.14, kind='brown', pommel='ball', bend=0., droop=0., blade_isl='sword', root=-.04, thick=.013):
    """A sword stuck in at c: out = towards the pommel, broad = the way its guard goes. bend: the guard's ends towards the pommel (+) or the blade (-)."""
    d = unit(out); g = unit(np.asarray(broad, float) - d * (np.asarray(broad, float) @ d)); h = np.cross(d, g); c = np.asarray(c, float); q = c + d * blade_len
    if blade_len > 0:
        P = c[None] + d * np.linspace(root, blade_len, R(3, 1) + 1)[:, None]; blade(p, P, g, w, thick, blade_isl, taper=lambda a: .88 + .12 * a, size=(.26, .06), kind='sword')
    hilt(p, q, d, g, h, guard, grip, kind, pommel, bend, droop); return q, d, g, h


def hilt(p, q, d, g, h, guard=.18, grip=.14, kind='brown', pommel='ball', bend=0., droop=0.):
    if far():                                            # a cross
        blade(p, np.array([q - g * guard / 2, q + g * guard / 2]), d, .030, .01, 'guard', lambda a: 1 + 0 * a, (.18, .05), 'guard'); blade(p, np.array([q, q + d * (grip + .03)]), g, .036, .01, 'grip_' + kind, lambda a: 1 + 0 * a, (.14, .08), 'grip'); return
    a = np.linspace(-1, 1, R(8, 2) + 1); G = q + g * (a * guard / 2)[:, None] + d * (bend * a ** 2 + droop * a)[:, None]; limb(p, G, lambda t: .0085 + .0075 * np.abs(2 * t - 1) ** 3 + .006 * np.exp(-((t - .5) / .10) ** 2), 'guard', 6, (.18, .05), 'guard', up=d)
    limb(p, q + d * np.linspace(.004, grip, R(5, 2) + 1)[:, None], lambda t: .0135 + .0035 * np.sin(math.pi * t), 'grip_' + kind, 7, (.14, .08), 'grip', up=g); e = q + d * (grip + .018)
    if pommel == 'ball':
        limb(p, e + d * np.linspace(-.026, .026, 6)[:, None], lambda t: .027 * np.sqrt(np.maximum(1 - (2 * t - 1) ** 2, 0)), 'pommel', 8, (.05, .10), 'guard', up=g)
    elif pommel == 'spike':
        limb(p, e + d * np.linspace(-.020, .060, 5)[:, None], lambda t: np.interp(t, [0, .25, .5, 1], [.012, .024, .014, 0]), 'pommel', 6, (.05, .10), 'guard', up=g)
    elif pommel == 'disc':
        a = np.linspace(0, 2 * math.pi, R(14, 5) + 1); r = np.array([0, .028, .035, .028, 0]); y = np.array([.015, .013, 0, -.013, -.015]); P = e + d * .012 + (g * np.cos(a)[:, None, None] + d * np.sin(a)[:, None, None]) * r[None, :, None] + h * y[None, :, None]; p.grid(P, 'pommel', flip=np.repeat((e + d * .012)[None], len(a), 0), uv=along_uv(P, (.05, .10)), size=(.05, .10), fixed=True, kind='guard')


def torn(p, c, n, count=5, out=.020, w=.042, l=.055, turn=0.):
    """The plate where something went through it: torn open in points that are bent outwards."""
    n, t, s = frame(n, (.3, .4, -.8))
    for k in range(0 if far() else count):
        a = turn + 2 * math.pi * k / count; e = t * math.cos(a) + s * math.sin(a); m = (1., .72, .88)[k % 3]; scale(p, np.asarray(c, float) + e * out + n * .010, n * .8 - e * .6, e * .8 + n * .6, w * m, l * m, f'scale{5 + k % 3}', lift=0., tip=.004, keel=.004)
