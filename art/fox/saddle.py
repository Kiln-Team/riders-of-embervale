# SPDX-License-Identifier: MIT
"""The fox's saddle: light, for a light animal. A woven blanket, a small leather seat, two girths and stirrups. No bridle and no reins, as on the horse.

It is laid on the coat itself: rays go out from the middle of the trunk, and every place of the tack stands so far above where they leave the fur. `parts(hull, level)` -> {cloth, leather}: P, N, UV, F and how
much each corner belongs to the seat instead of the skin under it. `pictures()` paints both. All by our own hand; no picture of the game in it."""
import numpy as np

MID = np.array([0, 1.42, 0.0])                                           # the middle of the trunk, where the rays start
SEAT, FOOT = (0, 1.83, .081), (.45, 1.37, .20)                           # as the description has them (seat.dip, foot)
BLANKET = dict(wide=80, ahead=.40, behind=-.36)                          # degrees to each side of the back's middle; metres
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)  # noqa: E731


class Hull:
    """The coat's outer surface, asked by rays."""

    def __init__(self, P, F):
        near = (abs(P[F][:, :, 2].mean(1)) < 1.0) & (P[F][:, :, 1].min(1) > .80)
        self.T = P[F[near]]

    def reach(self, a, z):
        """Metres from the trunk's middle to the surface, at angle a (radians from straight up, + to the animal's left) and length z."""
        a, z = np.broadcast_arrays(np.asarray(a, float), np.asarray(z, float))
        A, B, C = (self.T[:, k] for k in range(3))
        e1, e2 = B - A, C - A
        out = np.zeros(a.size)
        for i, (w, zz) in enumerate(zip(a.ravel(), z.ravel())):
            d = np.array([np.sin(w), np.cos(w), 0])
            o = np.array([0, MID[1], zz])
            h = np.cross(d, e2)
            det = (e1 * h).sum(1)
            ok = abs(det) > 1e-12
            inv = np.where(ok, 1 / np.where(ok, det, 1), 0)
            s = o - A
            u = (s * h).sum(1) * inv
            q = np.cross(s, e1)
            v, t = (q @ d) * inv, (e2 * q).sum(1) * inv
            t = t[ok & (u > -1e-4) & (v > -1e-4) & (u + v < 1.0002) & (t > 0) & (t < .75)]
            out[i] = t.max() if len(t) else np.nan
        out = out.reshape(a.shape)
        return np.where(np.isnan(out), np.nanmedian(out), out)

    def at(self, a, z, off=0.0):
        r = self.reach(a, z)
        return self.put(r + off, a, z)

    @staticmethod
    def put(r, a, z):
        a, z = np.broadcast_arrays(a, z)
        return np.stack([np.sin(a) * r, MID[1] + np.cos(a) * r, z], -1)


def even(A, times=2):
    """A sheet of cloth doesn't follow every dent of the fur."""
    for _ in range(times):
        for ax in (0, 1):
            B = np.concatenate([np.take(A, [0], ax), A, np.take(A, [-1], ax)], ax)
            n = B.shape[ax]
            A = (np.take(B, range(0, n - 2), ax) + 2 * np.take(B, range(1, n - 1), ax) + np.take(B, range(2, n), ax)) / 4
    return A


def grid(V, box, skirt=None, turn=False):
    """[n, m, 3] places -> P, UV, F. skirt [n, m, 3]: where the edge goes down to, so that the sheet has a thickness."""
    n, m = V.shape[:2]
    u, v = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m), indexing="ij")
    if skirt is not None:
        W = np.empty((n + 2, m + 2, 3))
        W[1:-1, 1:-1] = V
        W[0, 1:-1], W[-1, 1:-1], W[1:-1, 0], W[1:-1, -1] = skirt[0], skirt[-1], skirt[:, 0], skirt[:, -1]
        W[0, 0], W[0, -1], W[-1, 0], W[-1, -1] = skirt[0, 0], skirt[0, -1], skirt[-1, 0], skirt[-1, -1]
        pad = lambda A: np.pad(A, 1, mode="edge")  # noqa: E731
        V, u, v = W, pad(u), pad(v)
        n, m = n + 2, m + 2
    i = (np.arange(n - 1)[:, None] * m + np.arange(m - 1)).ravel()
    F = np.concatenate([np.stack([i, i + 1, i + m], 1), np.stack([i + 1, i + m + 1, i + m], 1)])
    if turn:
        F = F[:, ::-1]
    x0, y0, x1, y1 = box
    return V.reshape(-1, 3), np.stack([x0 + (x1 - x0) * u, y0 + (y1 - y0) * v], -1).reshape(-1, 2), F


def tube(C, r, box, sides=8, flat=1.0, across=None):
    """A round (or flat) bar along the line C."""
    C = np.asarray(C, float)
    T = unit(np.gradient(C, axis=0))
    A = np.tile(np.array(across if across is not None else (0, 0, 1.)), (len(C), 1))
    A = unit(A - T * (A * T).sum(1, keepdims=True))
    B = np.cross(T, A)
    w = np.linspace(0, 2 * np.pi, sides + 1)
    V = C[:, None] + (A[:, None] * np.cos(w)[None, :, None] + B[:, None] * np.sin(w)[None, :, None] * flat) * np.broadcast_to(np.asarray(r, float), (len(C),))[:, None, None]
    P, UV, F = grid(V, box)
    c = V.mean(1).repeat(sides + 1, 0)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    if ((P[F].mean(1) - c[F[:, 0]]) * n).sum() < 0:
        F = F[:, ::-1]
    return P, UV, F


def out(P, F):
    """Faces look away from the trunk."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return F if (n * (P[F].mean(1) - np.array([0, MID[1], 0]) * [0, 1, 0] - np.array([0, 0, 1.]) * P[F].mean(1))).sum() > 0 else F[:, ::-1]


def smooth(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def outline(u, v, ahead, behind, taper):
    """Where a place of a sheet lies along the body: rounded off toward the sides."""
    mid, half = (ahead + behind) / 2, (ahead - behind) / 2
    return mid + v * (half - taper * np.abs(u) ** 2.6)


def covered(P):
    """Under the tack: here no strips of hair."""
    a = np.degrees(np.arctan2(P[:, 0], P[:, 1] - MID[1]))
    u = a / BLANKET["wide"]
    z = P[:, 2]
    mid, half = (BLANKET["ahead"] + BLANKET["behind"]) / 2, (BLANKET["ahead"] - BLANKET["behind"]) / 2 - .10 * np.abs(np.clip(u, -1, 1)) ** 2.6
    on = (abs(u) < .97) & (abs(z - mid) < half - .015)
    girth = (P[:, 1] < 1.6) & ((abs(z - .23) < .055) | (abs(z + .14) < .035))
    return (on | girth) & (P[:, 1] > .85)


def parts(P, F, level=0):
    hull = Hull(P, F)
    fine = (1, .7, .45, .3)[level]
    k = lambda n: max(2, int(round(n * fine)))  # noqa: E731
    cloth, leather = [], []

    def add(to, what, seat):
        Pn, UV, Fn = what
        to.append(dict(P=Pn, UV=UV, F=Fn, seat=np.broadcast_to(np.asarray(seat, float), (len(Pn),)).copy()))
    # the blanket: follows the skin, stiffer under the seat
    n, m = k(28) + 1, k(12) + 1
    u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, m), indexing="ij")
    a = np.radians(u * BLANKET["wide"])
    z = outline(u, v, BLANKET["ahead"], BLANKET["behind"], .10)
    r = even(np.maximum(hull.reach(a, z), 0), 3)
    top = Hull.put(r + .016, a, z)
    b = grid(top, (.01, .01, .99, .99), Hull.put(r - .035, a, z))
    s = grid(np.repeat(((1 - smooth(np.abs(u), .45, .8)) * (1 - smooth(np.abs(v), .55, 1.0)))[..., None], 3, -1), (0, 0, 1, 1), np.zeros((n, m, 3)))[0][:, 0]
    add(cloth, (b[0], b[1], out(b[0], b[2])), s * .8)
    # the seat: a dip between pommel and cantle, its lowest place where the rider sits
    n, m = k(18) + 1, k(16) + 1
    u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, m), indexing="ij")
    a = np.radians(u * 46)
    z = outline(u, v, SEAT[2] + .29, SEAT[2] - .27, .10)
    r = even(hull.reach(a, z), 4)
    back = float(hull.reach(0., SEAT[2])) + MID[1]
    thick = max(SEAT[1] - back, .030)
    rise = np.where(v > 0, .085 * np.abs(v) ** 2.2, .075 * np.abs(v) ** 2.0) * (1 - np.abs(u) ** 2)
    edge = 1 - smooth(np.maximum(np.abs(u), np.abs(v)), .72, 1.0)
    puff = .010 * np.sqrt(np.clip(1 - u * u, 0, 1))
    off = .026 + (thick - .026) * (1 - np.abs(u) ** 1.6) * (.35 + .65 * edge) + rise + puff
    ends = 1 - smooth(np.abs(v), .90, 1.0) * .35
    top = Hull.put(r + off * ends, a, z)
    b = grid(top, (.01, .01, .49, .49), Hull.put(r + .010, a, z))
    add(leather, (b[0], b[1], out(b[0], b[2])), 1.0)
    for s in (1, -1):
        # the flap under the leg
        n, m = k(9) + 1, k(7) + 1
        u, v = np.meshgrid(np.linspace(0, 1, n), np.linspace(-1, 1, m), indexing="ij")
        a = s * np.radians(38 + 40 * u)
        z = .14 + v * (.155 - .055 * u ** 3) + .05 * u
        r = even(hull.reach(a, z), 3)
        b = grid(Hull.put(r + .030, a, z), (.51, .01, .99, .49), Hull.put(r + .012, a, z))
        add(leather, (b[0], b[1], out(b[0], b[2])), 1 - .75 * np.clip((np.abs(np.degrees(np.arctan2(b[0][:, 0], b[0][:, 1] - MID[1]))) - 38) / 40, 0, 1))
        # the strap down to the stirrup, and the stirrup
        p0 = Hull.put(hull.reach(s * np.radians(52), .20) + .036, s * np.radians(52), .20)
        p1 = Hull.put(hull.reach(s * np.radians(80), .24) + .040, s * np.radians(80), .24)
        p2 = np.array([s * (FOOT[0] + .005), FOOT[1] + .150, FOOT[2]])
        t = np.linspace(0, 1, k(7) + 1)[:, None]
        line = (1 - t) ** 2 * p0 + 2 * t * (1 - t) * (2 * p1 - .5 * (p0 + p2)) + t ** 2 * p2
        q = tube(line, .021, (.01, .52, .60, .60), 6 if level == 0 else 4, .22, (0, 0, 1))
        add(leather, q, 1.0)
        w = np.linspace(-.5 * np.pi, 1.5 * np.pi, (k(20) // 2) * 2 + 1)
        c = np.array([s * FOOT[0], FOOT[1] + .062, FOOT[2]])
        ring = np.stack([c[0] + .072 * np.cos(w) * (1 - .20 * np.clip(np.sin(w), 0, 1)), c[1] + np.where(np.sin(w) < 0, -.066 * np.abs(np.sin(w)) ** .35, .092 * np.sin(w)), np.full(len(w), c[2])], 1)
        q = tube(ring, np.where(np.sin(w) < -.5, .019, .011), (.01, .80, .24, .99), 6 if level == 0 else 4, .55, (0, 0, 1))
        add(leather, q, 1.0)
    # two girths
    for z0, half, g in ((.23, .042, 0), (-.14, .026, 1)):
        n, m = k(26) + 1, 3
        a, v = np.meshgrid(np.radians(np.linspace(74, 286, n)), np.linspace(-1, 1, m), indexing="ij")
        z = z0 + v * half
        r = even(hull.reach(a, z), 3)
        b = grid(Hull.put(r + .012 + .004 * (1 - v * v), a, z), (.01, .63 + .08 * g, .99, .69 + .08 * g), Hull.put(r - .03, a, z))
        add(leather, (b[0], b[1], out(b[0], b[2])), 0.0)
    return {"cloth": _one(cloth), "leather": _one(leather)}


def _one(L):
    o = np.cumsum([0] + [len(q["P"]) for q in L])
    P, F = np.concatenate([q["P"] for q in L]), np.concatenate([q["F"] + a for q, a in zip(L, o)])
    keep = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) > 1e-9
    F = F[keep]
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    # one direction for places that are the same: seams of a tube don't show
    key = np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].ravel()
    N = np.stack([np.bincount(key[F].ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1)[key]
    return dict(P=P, UV=np.concatenate([q["UV"] for q in L]), F=F, N=unit(N), seat=np.concatenate([q["seat"] for q in L]))


# ------------------------------------------------------------------------------------------------------------------------- paint
def noise(n, m, cell, rng):
    """Soft spots that go round at the edges."""
    a = rng.normal(size=(max(2, n // cell), max(2, m // cell)))
    y, x = np.arange(n) / n * a.shape[0], np.arange(m) / m * a.shape[1]
    i, j = y.astype(int), x.astype(int)
    fy, fx = (y - i)[:, None], (x - j)[None]
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    g = lambda p, q: a[(i + p) % a.shape[0]][:, (j + q) % a.shape[1]]  # noqa: E731
    return (g(0, 0) * (1 - fy) + g(1, 0) * fy) * (1 - fx) + (g(0, 1) * (1 - fy) + g(1, 1) * fy) * fx


def bump(H, k):
    """Heights -> directions; the picture's rows run down, its green runs up."""
    gy, gx = np.gradient(H)
    n = np.stack([-gx * k, gy * k, np.ones_like(H)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5


def pictures(size=1024):
    """-> {name: array 0 to 1}, colours as light."""
    rng = np.random.default_rng(12)
    y, x = np.mgrid[:size, :size] / size          # x across the back, y along it
    out = {}
    # the blanket: moss green wool, a border in ochre and dark red, a row of leaves along it
    th = size / 4 * 2 * np.pi
    weave = .5 + .25 * np.sin(x * th * .75) * np.sign(np.sin(y * th * .375)) + .25 * np.sin(y * th * .75)
    wool = np.array([.052, .086, .036]) * np.ones((size, size, 1))
    e = np.minimum(np.minimum(x, 1 - x) * 1.9, np.minimum(y, 1 - y))          # how far from the edge, in the length's measure
    ochre, red, dark, cream = np.array([.40, .20, .045]), np.array([.20, .035, .018]), np.array([.018, .026, .016]), np.array([.50, .42, .28])
    lay = lambda C, m, col: C * (1 - m[..., None]) + col * m[..., None]  # noqa: E731
    line = lambda a, b: (smooth(e, a - .003, a + .003) * (1 - smooth(e, b - .003, b + .003)))  # noqa: E731
    C = lay(wool, line(0, .030), dark)
    C = lay(C, line(.030, .042), ochre)
    C = lay(C, line(.042, .115), red)
    C = lay(C, line(.115, .127), ochre)
    side = np.where(np.minimum(x, 1 - x) * 1.9 < np.minimum(y, 1 - y), y, x * 1.9)          # along the edge
    q = (side * 22) % 1 - .5
    leaf = (np.abs(q) < .34 * np.clip(1 - ((e - .078) / .026) ** 2, 0, 1) ** .5) & (np.abs(e - .078) < .026)
    C = lay(C, leaf.astype(float), cream * .8)
    C = lay(C, (leaf & (np.abs(q) < .035)).astype(float), red)
    row = (np.abs((x * 9) % 1 - .5) + np.abs((y * 7) % 1 - .5) * .8)
    inner = smooth(e, .15, .17)
    C = lay(C, inner * ((row < .10) | ((row > .17) & (row < .21))) * .75, ochre * .55)
    C = C * (.74 + .42 * weave)[..., None] * (1 + .10 * noise(size, size, 60, rng) + .07 * noise(size, size, 6, rng))[..., None]
    H = weave * 1.2 + .8 * noise(size, size, 4, rng) * .4 + 1.5 * line(.030, .127) + .9 * leaf
    out["cloth_albedo"], out["cloth_normal"] = C, bump(H, .55)
    out["cloth_orm"] = np.stack([.80 + .20 * weave, np.full_like(x, .92), np.zeros_like(x)], -1)
    # leather: seat, flaps, straps; the stirrups' iron
    grain = .55 * noise(size, size, 5, rng) + .35 * noise(size, size, 11, rng) + .25 * noise(size, size, 3, rng)
    C = np.array([.150, .062, .024]) * (1 + .10 * grain + .16 * noise(size, size, 90, rng))[..., None]
    H, rough, metal = .55 * grain, .56 + .05 * grain, np.zeros_like(x)
    for x0, y0, x1, y1 in ((0, 0, .5, .5), (.5, 0, 1, .5), (0, .51, .61, .61), (0, .62, 1, .70), (0, .70, 1, .78)):
        m = (x >= x0) & (x < x1) & (y >= y0) & (y < y1)
        big = y1 - y0 > .2
        d = np.minimum(np.minimum(x - x0, x1 - x) if big else 9, np.minimum(y - y0, y1 - y))
        worn = 1 - smooth(d, .008, .035 if big else .016)
        C = np.where(m[..., None], C * (1 + .55 * worn)[..., None], C)
        at = .022 if big else .016
        run = np.where(np.minimum(x - x0, x1 - x) < np.minimum(y - y0, y1 - y), y, x) if big else x
        stitch = m & (np.abs(d - at) < .0022) & ((run * 90) % 1 < .62)
        C = np.where(stitch[..., None], np.array([.42, .31, .17]), C)
        H = np.where(m, H - 1.6 * np.exp(-((d - at) / .004) ** 2) + 1.4 * stitch, H)
    polish = np.exp(-(((x - .25) / .13) ** 2 + ((y - .24) / .12) ** 2))          # where the rider sits it is darker and shines
    seat = (x < .5) & (y < .5)
    C = np.where(seat[..., None], C * (1 - .22 * polish)[..., None], C)
    rough = np.where(seat, rough - .12 * polish, rough)
    iron = (x < .27) & (y >= .79)
    C = np.where(iron[..., None], np.array([.42, .33, .20]) * (1 + .10 * grain)[..., None], C)
    rough, metal, H = np.where(iron, .42 + .06 * grain, rough), np.where(iron, 1.0, metal), np.where(iron, .25 * grain, H)
    out["leather_albedo"], out["leather_normal"] = C, bump(H, .50)
    out["leather_orm"] = np.stack([np.full_like(x, .92), np.clip(rough, .25, 1), metal], -1)
    return out
