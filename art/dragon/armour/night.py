# SPDX-License-Identifier: MIT
"""The Stolen Night: the dragon that took the stargazers' instruments, and the sky with them. The shapes; night_paint.py paints them, sky.py paints the sky on her wings and back.

Few big things, then quiet: the moon the rider sits in, the great ring round the foot of her neck with a sickle of the night hanging on it over her breast and two gilt ones behind, a star-measurer on each wrist whose pointer really turns when she folds her wings, the waning moon down her tail, and a fallen star in claws where her tail fans out."""
import math

import numpy as np

from .shapes import TAU, V, X, Y, Z, bump, spline, ss, turn, unit

SEAT = V(0, 5.801, 3.331)                                                                    # the place the rider's pose is made for (seat.py)
R3 = math.radians
# her own spikes that stand where the seat lies: the rider's layer draws them in while somebody sits there, under a seat they have to go for good
GONE = "spike_1", "spike_2", "neck_004", "neck_003"
FAR = "boss", "bud", "claw", "red", "world", "sun", "pale", "cuff", "star", "pointer", "rim", "cord", "degrees", "hoop2", "strap", "arc.arm"     # too small to be seen where the last level begins


def loses(name, root, joint):
    """Is this spike of hers covered by the seat or in the way of the moon behind it? root = where it grows out."""
    return name == "horn" and joint in GONE and root[2] > 2.50


def smooth(W, n=5):
    """Weights along a closed ring drawn out, so that it bends in one sweep instead of with every scale."""
    k = np.hanning(2 * n + 3)[1:-1]
    k /= k.sum()
    q = np.stack([np.convolve(np.r_[c[-n - 1:-1], c, c[1:n + 1]], k, "valid") for c in W.T], 1)
    q[-1] = q[0]
    return q


def runs(W, n=4):
    """The same for an open strip."""
    k = np.hanning(2 * n + 3)[1:-1]
    k /= k.sum()
    return np.stack([np.convolve(np.pad(c, n, "edge"), k, "valid") for c in W.T], 1)


# ---------------------------------------------------------------------------------------------------- the seat
def outline(z):
    """Half the seat's width at this z."""
    return np.interp(z, [2.80, 2.90, 3.10, 3.35, 3.65, 3.95, 4.08, 4.13], [.30, .43, .55, .60, .56, .40, .22, .05])


def pad_height(x, z):
    a = np.abs(x) / np.maximum(outline(z), .05)
    roll = .050 * bump(a, .86, .13) * ss(3.05, 3.30, z) * ss(4.02, 3.80, z)                   # low rolls outside the shins
    ridge = .035 * bump(x, 0, .12) * ss(2.92, 3.08, z) * ss(3.62, 3.34, z)                     # and what they sit on between their calves
    return .022 + roll + ridge


def seat(b, f):
    r = f.round
    z = np.linspace(2.80, 4.13, b.R(26, 7) + 1)
    u = np.linspace(-1, 1, 2 * b.R(12, 3) + 1)
    G = [[r.top(outline(c) * q, c) for q in u] for c in z]
    P = np.array(G)
    ZZ, UU = np.meshgrid(z, u, indexing="ij")
    H = pad_height(outline(z)[:, None] * u, ZZ) * (1 - .75 * ss(.93, 1, np.abs(UU)))
    A = np.arcsin(np.clip(P[..., 0] / np.maximum(r.r(ZZ, 0 * ZZ), .1), -.9, .9))
    N = r.out(ZZ, A)
    W = f.skin(P, 24)
    b.grid(P + N * H[..., None], "leather", "pad", W, up=N, tag="pad")
    e = np.r_[P[:, 0], P[-1, 1:-1], P[::-1, -1], P[0, -2:0:-1], P[:1, 0]]                       # a gilt cord round it
    o = np.r_[N[:, 0], N[-1, 1:-1], N[::-1, -1], N[0, -2:0:-1], N[:1, 0]]
    b.limb(e + o * .018, .026, "gold", "cord", f.skin(e, 24), 6, up=Z, close=True, tag="pad")
    for s in (-1, 1):                                                                         # two straps on each side, down to the great ring
        for z0, deg, isl in ((3.62, 74, "strap"), (3.00, 62, "strap")):
            x0 = float(outline(z0)) * .97
            a0, a1 = math.asin(min(.95, x0 / float(r.r(z0, .5)))), R3(deg)
            a = np.linspace(a0, a1, b.R(12, 4) + 1)
            q = z0 + (ring_z(a1) + .06 - z0) * ss(-.15, 1, np.linspace(0, 1, len(a)))
            S = r.on(q, s * a, .022)
            b.band(S, r.out(q, s * a), .105, .022, "leather", isl, runs(f.skin(S, 24), 2), tag="strap")
            i = int(len(a) * .42)
            n = r.out(q[i], s * a[i])
            b.star(S[i] + n * .018, n, S[i + 1] - S[i], .085, "gold", "star", f.skin(S[i:i + 1], 24), 4, .38, .22, tag="strap", slim=.8)


def ring_z(a):
    """Where the great ring runs."""
    return 2.66 - .34 * np.cos(a)


def crescent(n, m, c1, r1, c2, r2, tips):
    """A sickle in the x-y plane, open upwards: between the outer circle (its middle at the height c1) and the inner one. -> (n, m, 2), the outer edge first"""
    a = np.linspace(-1, 1, n)
    a = np.sign(a) * (1 - (1 - np.abs(a)) ** 1.25)                                             # closer together at the tips
    t1, t2 = (math.atan2(tips[0], c - tips[1]) for c in (c1, c2))
    A = np.stack([r1 * np.sin(a * t1), c1 - r1 * np.cos(a * t1)], 1)
    B = np.stack([r2 * np.sin(a * t2), c2 - r2 * np.cos(a * t2)], 1)
    v = np.linspace(0, 1, m)[None, :, None]
    return A[:, None] * (1 - v) + B[:, None] * v


MOON = dict(z=2.31, low=.26, belly=.30, wide=1.14, lean=.25)                                    # metres from the seat's height: its inner edge, how broad it is there, half its width, how far it leans back


def moon(b, f):
    """The back of the seat: the moon as it stands in the sky, half a circle outside, half an ellipse inside, old silver, open upwards. The rider kneels before it, its horns left and right of them. It belongs to the seat, so it stays with the rider when her neck goes up under them; so far back and so high that neither she nor the rider touches it."""
    z, low, belly, tx, lean = (MOON[k] for k in ("z", "low", "belly", "wide", "lean"))
    y0 = SEAT[1]
    t = np.linspace(-1, 1, 2 * b.R(24, 6) + 1) * math.pi / 2
    v = np.linspace(0, 1, b.R(6, 2) * 2 + 1)[None, :]
    top = low - belly + tx                                                                    # the horns' height: the outer edge is a true half circle
    x, y = tx * np.sin(t)[:, None], (top - tx * np.cos(t))[:, None] * (1 - v) + (top - (top - low) * np.cos(t))[:, None] * v
    P = np.stack([np.broadcast_to(x, y.shape), y + y0, z + .10 * np.broadcast_to(x / tx, y.shape) ** 2], -1)   # its horns come forward round them a little
    o = V(0, y0 + low - belly, z)
    P = turn(P - o, X, -lean) + o
    wide = np.linalg.norm(P[:, 0] - P[:, -1], axis=1)
    N = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)))
    N = N * np.sign(N[..., 2:].sum())
    N = np.where(np.linalg.norm(N, axis=-1, keepdims=True) > .5, N, turn(Z, X, -lean))
    j = "neck_005"
    b.plate(P, N, .035 + .16 * wide, "silver", "moon", j, "moon_back", .30, tag="moon")
    m = b.R(6, 2)
    for s in (-1, 1):                                                                         # a gilt frame along the edge of the pad carries it, low, out of the way of knees and feet; it takes hold of the moon as a claw does
        e = [f.round.top(s * (float(outline(q)) + .02), q, h) for q, h in ((3.36, .020), (3.16, .024), (2.96, .028), (2.76, .034), (2.60, .05))]
        k = int(np.abs(P[:, 0, 0] - s * .43).argmin())
        g = P[k, m // 2] + N[k, m // 2] * (.02 + .08 * wide[k])
        way = spline(e + [e[-1] * .4 + g * .6 + V(s * .04, -.06, 0), g + N[k, m // 2] * .02, P[k, m + m // 2] + N[k, m] * (.03 + .08 * wide[k])], b.R(18, 6) + 1)
        t = np.linspace(0, 1, len(way))
        o = np.stack([np.interp(t, [0, .35, .72, 1], c) for c in np.array([V(s * .35, .94, 0), V(s * .45, .86, .1), V(s * .35, .45, -.80), V(s * .15, .75, -.62)]).T], 1)
        b.band(way, o, .105 * np.interp(t, [0, .06, .70, 1], [.45, .95, 1., .10]), .030 * np.interp(t, [0, .8, 1], [1, 1, .4]), "gold", "frame", j, .16, under=True, tag="moon")
        b.lathe([(.0, .060), (.040, .052), (.068, .028), (.073, -.02)][::-1], e[0] + V(0, .01, 0), V(s * .55, .83, 0), "gold", "boss", j, 12, tag="moon")
        h = int(np.abs(P[:, 0, 0] - s * .16).argmin())                                          # and a second claw nearer the middle, out of the first
        r0 = way[int(len(way) * .70)]
        r1 = P[h, m // 2] + N[h, m // 2] * (.03 + .08 * wide[h])
        b.limb(spline([r0, r0 * .5 + r1 * .5 + V(0, -.04, .05), r1, P[h, m + m // 2] + N[h, m] * (.03 + .08 * wide[h])], b.R(9, 4) + 1), lambda t: .034 * (1 - t) ** .5 + .005, "gold", "claw", j, 7, up=X, tag="moon")
    return P, N, j


# ---------------------------------------------------------------------------------------------------- her neck
def ring_line(f):
    """How far from the middle of her neck the great ring runs: a round line of few waves over what lies under it, her left and right alike. -> its radius at an angle"""
    r = f.round
    a = np.linspace(0, TAU, 73)
    R = r.r(ring_z(a), a)
    H = lambda x: np.stack([np.cos(k * np.asarray(x, float)) for k in range(4)], -1)
    fit = lambda y: np.linalg.lstsq(H(a[:-1]), y[:-1], rcond=None)[0]
    q = H(a) @ fit(R)
    for _ in range(12):
        q = H(a) @ fit(np.maximum(q, R))
    c, more = fit(q), .045 + np.maximum(R - q, 0).max() * .6
    return lambda x: H(x) @ c + more


def great_ring(b, f):
    """The biggest hoop: round the foot of her neck, behind the crest and the seat, and down in front of her shoulders."""
    r = f.round
    a = np.linspace(0, TAU, b.R(72, 16) + 1)
    z = ring_z(a)
    o = r.out(z, a)
    c = np.stack([0 * a, np.interp(z, f.lz, f.ly), z], 1)
    way = np.stack([np.sin(a), np.cos(a), 0 * a], 1)
    P = c + way * ring_line(f)(a)[:, None]
    o = unit(o * .35 + way * .65)
    W = smooth(f.skin(P, 30), 5)
    b.band(P, o, .20, .045, "gold", "ring", W, .16, True, tag="ring")
    b.band(P + o * .040, o, .055, .030, "silver", "degrees", W, .3, True, tag="ring")
    d = unit(np.roll(P[:-1], -1, 0) - np.roll(P[:-1], 1, 0))
    for deg, rad, mat, isl in ((66, .100, "world", "world"), (287, .120, "mars", "red")):      # the wanderers on their way round
        i = int(round(deg / 360 * (len(P) - 1)))
        n = unit(o[i] - d[i % len(d)] * (o[i] @ d[i % len(d)]))
        c = P[i] + n * (.045 + rad * .72)
        b.ball(c, rad, mat, isl, W[i], 16, tag="ring")
        b.lathe([(rad * .62, -.02), (rad * .86, .02), (rad * 1.02, rad * .45), (rad * .97, rad * .52)], P[i] + n * .035, n, "gold", "boss", W[i], 14, tag="ring")
    return P, o, W


HOOPS = dict(z=4.60, open=58)


def hoops(b, f):
    """Two fine hoops that cross on the crest before the rider's hands, the sky's middle line and the sun's way: open at the throat, so that it can swell and bend."""
    r = f.round
    j = f.skin([r.on(z, t, 0.) for z in (4.45, 4.60, 4.75) for t in np.radians((-110, -75, -40, 0, 40, 75, 110))], 30).mean(0)      # one row for both: they stay hard, but move as her skin there does on the whole
    c = V(0, np.interp(HOOPS["z"], f.lz, f.ly), HOOPS["z"])
    d = unit(V(0, np.interp(c[2] + .4, f.lz, f.ly) - np.interp(c[2] - .4, f.lz, f.ly), .8))
    u = unit(Y - d * (Y @ d))
    w = np.cross(u, d)
    a = np.radians(np.linspace(-180 + HOOPS["open"], 180 - HOOPS["open"], b.R(56, 14) + 1))
    for k, (tilt, lift, wide, mat) in enumerate(((0, .075, .105, "gold"), (R3(21), .105, .080, "silver"))):
        e = w * math.cos(tilt) + d * math.sin(tilt)                                            # tilted round the upright line, so they cross on top
        way = e * np.sin(a)[:, None] + u * np.cos(a)[:, None]
        z = c[2] + (way @ Z) * .8
        R = np.linalg.norm(r.on(z, a, 0) - c, axis=1)
        R = np.maximum(R, np.convolve(np.pad(R, 4, "edge"), np.hanning(11)[1:-1] / np.hanning(11)[1:-1].sum(), "valid")) + lift
        P = c + way * R[:, None]
        n = np.cross(e, u)
        b.band(P, way, wide, .034, mat, "hoop" if k == 0 else "hoop2", j, .2, under=True, tag="hoop")
        for s in (0, -1):                                                                    # a bud at each end
            t = unit(P[0] - P[1]) if s == 0 else unit(P[-1] - P[-2])
            b.lathe([(0, .085), (.024, .070), (.046, .035), (.042, .012), (.028, 0), (.048, -.015), (.038, -.04)][::-1], P[s], t, "gold", "bud", j, 10, tag="hoop")
        for x, rad, m, isl in (((-84, .062, "world", "world"),) if k == 0 else ((94, .078, "sunstone", "sun"),)):
            i = int(np.abs(a - R3(x)).argmin())
            b.ball(P[i] + way[i] * (.03 + rad * .7), rad, m, isl, j, 14, tag="hoop")
            b.lathe([(rad * .8, .015), (rad * 1.05, rad * .42), (rad * .98, rad * .5)], P[i] + way[i] * .02, way[i], "gold", "boss", j, 12, tag="hoop")


BREAST = (None, .47, 66, .045), (2.16, .24, 55, .060), (1.68, .17, 38, .085)                      # z in the middle (none: on the great ring), half as wide there, how far round it goes (degrees each way), lift: the hindmost lies on top


def breast(b, f):
    """A great sickle of the night hangs on the ring, its horns run out along it; two narrow gilt ones slide over each other behind it, down to between her wings."""
    r = f.round
    for k, (zc, half, far, lift) in enumerate(BREAST):
        t = np.linspace(-1, 1, 2 * b.R(24, 6) + 1)
        a = math.pi + t * R3(far)
        w = half * (np.maximum(1 - np.abs(t) ** 1.7, 0) if k == 0 else np.maximum(np.cos(t * math.pi / 2), 0) ** .75)
        mid = ring_z(a) + .02 if k == 0 else zc + (0, .36, .20)[k] * t ** 2
        v = np.linspace(-1, 1, 2 * b.R(6 if k == 0 else 4, 1) + 1)
        zz = mid[:, None] + w[:, None] * v[None]
        aa = np.repeat(a[:, None], len(v), 1)
        N = r.out(zz, aa)
        if k == 0:                                                                            # it arches over the ring and comes back to her skin at its edges
            own = r.r(zz, aa)
            over = (ring_line(f)(a) + .105)[:, None] - own
            h = lift + np.maximum(over - lift, 0) * (1 - np.abs(v[None]) ** 2.2) ** .9
            way = np.stack([np.sin(aa), np.cos(aa), 0 * aa], -1)
            P = np.stack([0 * zz, np.interp(zz, f.lz, f.ly), zz], -1) + way * (own + h)[..., None]
            n = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)))
            n = n * np.sign((n * way).sum())
            N = np.where((np.linalg.norm(n, axis=-1) > .5)[..., None], n, N)
        else:
            P = r.on(zz, aa, lift - .02 * v[None])
        q = f.skin(P, 30, soft=0.).reshape(len(t), len(v), -1)
        mean = runs(q.mean(1), 4)
        W = (.25 * q + .75 * mean[:, None]).reshape(-1, q.shape[-1])
        b.plate(P, N, .05, "enamel" if k == 0 else "gold", f"breast{k}", W, edge=.5, tag="breast")
        for s, rad in ((0, .026), (-1, .026)):
            b.limb(P[:, s] + N[:, s] * .010, lambda x: .008 + rad * np.sin(math.pi * x) ** .5, "gold", "arm", W.reshape(len(t), len(v), -1)[:, s], 6, up=Z, tag="breast")      # it moves as the plate's edge does
        if k == 0:
            i, j, rad = len(t) // 2, len(v) // 2, .125
            b.lathe([(rad * 1.3, -.03), (rad * 1.3, .03), (rad * 1.08, .045), (rad, .035), (rad * .75, .035 + rad * .35), (0, .035 + rad * .5)], P[i, j] + N[i, j] * .015, N[i, j], "pearl", "pale", W.reshape(len(t), len(v), -1)[i, j], 20, tag="breast")


# ---------------------------------------------------------------------------------------------------- her wings
def measurer(b, f):
    """An old star-measurer on each wrist: its arc is fixed to the forearm, its pointer to the hand. Her wrist turns by 34 degrees round one upright line and nothing else, so the pointer runs over the degrees when she folds her wings."""
    for s, k in ((1, "L"), (-1, "R")):
        p, e = f.at[f"wing_hand_{k}"], f.at[f"wing_forearm_{k}"]
        back = unit((e - p) * (1, 0, 1))                                                        # along the forearm to the elbow, level
        side = np.cross(Y, back)
        side = side if side[2] > 0 else -side                                                   # towards the leading edge
        m = (np.linalg.norm((f.S - p) * (1, 0, 1), axis=1) < 1.32) & (np.abs((f.S - p) @ side) < .42) & (np.abs(f.S[:, 1] - p[1]) < .9) & ((f.S - p) @ back > -.30)
        y = f.S[m][:, 1].max() + .045
        near = f.S[m][((f.S[m] - p) @ back) < .30][:, 1].max()
        c = V(p[0], y, p[2])
        arm, hand = f"wing_forearm_{k}", f"wing_hand_{k}"
        g = lambda deg, rad, up=0.: c + (back * np.cos(np.radians(deg))[..., None] + side * np.sin(np.radians(deg))[..., None]) * np.asarray(rad, float)[..., None] + Y * up
        a = np.linspace(-29, 29, b.R(20, 6) + 1) * s                                           # the same way round on both wings: numbers are not mirrored
        for r0, r1, mat, isl, t, h in ((.97, 1.24, "gold", "arc", .040, .006), (.17, .985, "enamel", "sky", .026, 0.)):
            q = np.linspace(r0, r1, 5 if mat == "enamel" else 3)
            P = np.stack([g(a, 0 * a + x, h) for x in q], 1)
            b.plate(P, Y, t, mat, isl, arm, "arc_back", .7, tag="arc")
        for deg in (-29, 29):                                                                 # a gilt rib along each edge, and feet down to her skin
            P = g(np.full(b.R(8, 3) + 1, float(deg)), np.linspace(.12, 1.22, b.R(8, 3) + 1), .004)
            b.limb(P, lambda t: .030 - .010 * t, "gold", "arm", arm, 6, tag="arc")
        for deg, rad in ((-22, 1.11), (22, 1.11), (0, .65)):
            q = g(np.array([deg]), np.array([rad]))[0]
            w = (np.abs(f.S - q) * (1, 0, 1)).max(1) < .09
            w &= np.abs(f.S[:, 1] - q[1]) < .8
            if not w.any():                                                                   # no arm below it, only the wing's skin: no foot there
                continue
            low = f.S[w][:, 1].max() - .002
            b.limb(np.stack([V(q[0], h, q[2]) for h in np.linspace(low, q[1], 3)]), [.055, .032, .034], "gold", "arm", arm, 7, up=X, tag="arc")
        b.lathe([(.20, near - y - .02), (.21, near - y + .02), (.13, near - y + .05), (.12, -.015), (.15, .0), (.15, .03), (.0, .03)], c, Y, "gold", "boss", arm, 18, tag="arc")
        b.lathe([(.115, .032), (.125, .045), (.12, .075), (.06, .085), (.055, .12), (0, .13)], c, Y, "silver", "boss", hand, 16, tag="pointer")
        way = np.linspace(-.25, 1.18, b.R(12, 4) + 1)                                            # the pointer: it stands 17 degrees behind the middle with open wings, 17 before it with shut ones
        P = g(np.full(len(way), -17.), way, .058)
        o = g(np.array([-17. + 90]), np.array([1.]))[0] - c
        w = np.interp(way, [-.25, -.17, -.10, 0, .20, .94, 1.07, 1.18], [.02, .085, .06, .12, .065, .045, .075, .006])
        b.plate(np.stack([P - o * w[:, None], P, P + o * w[:, None]], 1), Y, .030, "silver", "pointer", hand, "pointer", .5, tag="pointer")


def stars(b, f):
    """A small gilt cuff with a star on every knuckle of her wings: her own bones are one of the figures."""
    for s, k in ((1, "L"), (-1, "R")):
        for i in (1, 2, 3, 4):
            for n in (2, 3, 4):
                j = f"wing_finger{i}_{n}_{k}"
                c, p = f.at[j], f.at[f"wing_finger{i}_{n - 1}_{k}"]
                d = unit(c - p)
                r, u, v = f.girth(c, d, Y, .09, .42, .95, 12, 1, "wing")
                a = np.linspace(0, TAU, max(6, b.R(14, 6)) + 1)
                R = np.minimum(r(a), .30) + .018
                way = u * np.cos(a)[:, None] + v * np.sin(a)[:, None]
                j = f.skin(c + way * R[:, None], 12, "wing").mean(0)                           # half this bone's, half the last one's, as her skin
                if b.lod < 3:
                    b.band(c + way * R[:, None], way, .15 - .02 * n, .026, "gold", "cuff", j, .25, True, tag="cuff")
                size = (.225, .195, .165)[n - 2]
                for y in (0, math.pi):
                    q = u * math.cos(y)
                    b.star(c + q * (float(np.minimum(r(y), .30)) + .035), q, d, size, "gold", "star", j, 4, .26, .26, tag="cuff", slim=.62)


# ---------------------------------------------------------------------------------------------------- her tail
WANE = (-2.84, 1.10, .245), (-4.36, .92, .175), (-5.78, .78, .120), (-7.14, .66, .076), (-8.42, .56, .042)     # z of its front, radius, how broad it is in the middle (of its width): one can count the nights


def wane(b, f):
    """The waning moon: five sickles that lie round her tail, round side ahead, their horns drawn back along her flanks, each thinner than the last. Close to the skin everywhere: her feet trail past them in flight."""
    r = f.round
    for k, (zc, R, lit) in enumerate(WANE):
        n, m = 2 * b.R(20, 6) + 1, 2 * b.R(3, 1) + 1
        t = np.linspace(-1, 1, n)
        t = np.sign(t) * (1 - (1 - np.abs(t)) ** 1.25)
        A = np.stack([R * np.sin(t * R3(112)), R * (np.cos(t * R3(112)) - 1)], 1)                  # across, along: the round side
        tip, deep = A[-1], 2 * R * lit
        sag = -deep - tip[1]
        rr = (tip[0] ** 2 + sag ** 2) / (2 * sag)                                             # the other edge: a flatter circle through the same two horns
        t2 = math.acos(np.clip((rr - sag) / rr, -1, 1))
        B = np.stack([rr * np.sin(t * t2), -deep - rr * (1 - np.cos(t * t2))], 1)
        v = np.linspace(0, 1, m)[None, :, None]
        C = A[:, None] * (1 - v) + B[:, None] * v
        z = zc + C[..., 1]
        half = max(float(np.mean(r.r(zc - R * .6, np.linspace(-1.4, 1.4, 9)))), R * .80)
        a = C[..., 0] / half * .84                                                              # laid on her like a hide
        c = np.stack([0 * a, np.interp(z, f.lz, f.ly), z], -1)
        way = np.stack([np.sin(a), np.cos(a), 0 * a], -1)
        q = r.r(z, a)
        row = np.convolve(np.pad(q.mean(1), 4, "edge"), np.hanning(11)[1:-1] / np.hanning(11)[1:-1].sum(), "valid")[:, None]
        q = np.maximum(q * .3 + row * .7, q - .02) + .036
        P = c + way * q[..., None]
        N = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)))
        N = N * np.sign((N * way).sum())
        N = np.where((np.linalg.norm(N, axis=-1) > .5)[..., None], N, way)
        wide = np.linalg.norm(C[:, 0] - C[:, -1], axis=1)
        s = f.skin(P, 30).reshape(n, m, -1)
        s = .5 * s.mean((0, 1)) + .5 * runs(s.mean(1), 5)                                          # it bends a little with her tail, never with one scale
        b.plate(P, N, .020 + .10 * np.minimum(wide, .6), "silver", f"wane{k}", np.repeat(s, m, 0), "wane_back", .25, tag="wane")


STAR = V(0, 0, -10.42)


def fallen(b, f):
    """The fallen star: a lump of sky iron in four claws, right before her tail fans out like the trail of a comet."""
    r = f.round
    z = STAR[2]
    p, n = r.on(z, 0., 0.), r.out(z, 0.)
    j = f.skin([r.top(x, z + y) for x in (-.2, 0, .2) for y in (-.3, 0, .3)], 30).mean(0)
    c, rad = p + n * .24, .27
    a = np.linspace(-math.pi / 2, math.pi / 2, max(4, b.R(12, 4)))
    g = np.linspace(0, TAU, max(6, b.R(18, 6)) + 1)
    rng = np.random.default_rng(4)
    D = np.stack([np.cos(a)[None] * np.cos(g)[:, None], np.sin(a)[None] + 0 * g[:, None], np.cos(a)[None] * np.sin(g)[:, None]], -1)
    q = unit(rng.normal(size=(16, 3)))
    k = np.min(np.stack([(.80 + .16 * (i % 3) / 2) / np.maximum(D @ o, .35) for i, o in enumerate(q)]), 0)       # cut by planes: melted, broken, thumb marks
    k = np.minimum(k, 1.12) - .06 * np.maximum(np.stack([bump(np.linalg.norm(D - o, axis=-1), 0, .22) for o in unit(rng.normal(size=(9, 3)))]).max(0), 0)
    k[-1] = k[0]
    P = c + D * (k[..., None] * rad) * (1., .86, 1.22)
    b.grid(P, "iron", "sky_iron", j, None, np.tile(c, (len(g), 1)), tag="fallen")
    e = np.radians(np.linspace(0, 360, b.R(28, 8) + 1))
    S = np.stack([V(math.sin(x) * .30, 0, math.cos(x) * .36) for x in e])
    ring = np.array([r.top(q[0], z + q[2], .02) for q in S])
    b.band(ring, unit(ring - (p - n * .5)), .09, .035, "gold", "cuff", j, .3, True, tag="fallen")
    for i, w in enumerate((38, 142, 218, 322)):                                               # claws, as hers
        o = V(math.sin(R3(w)), 0, math.cos(R3(w)) * 1.2)
        way = spline([p + o * .28 + n * .0, p + o * .37 + n * .14, p + o * .33 + n * .34, p + o * .16 + n * .49], b.R(8, 4) + 1)
        b.limb(way, lambda t: .052 * (1 - t) ** .55 + .004, "gold", "claw", j, 7, up=np.cross(o, n), tag="fallen")


def rays(b, f):
    """The trail of the fallen star: her own six tail spines, their ends shod with old silver."""
    for k in ("L", "R"):
        for i in (1, 2, 3):
            j = f"vane_{i}_{k}"
            p = f.H[f.HL == f.joints.index(j)]
            top, end = p[p[:, 2].argmax()], p[p[:, 2].argmin()]
            d = end - top
            t = (p - top) @ d / (d @ d)
            T, C, R = np.linspace(.50, 1., b.R(9, 3) + 1), [], []
            for x in T:
                q = p[np.abs(t - x) < .045]
                q = q if len(q) > 5 else p[np.argsort(np.abs(t - x))[:8]]
                c = (q.max(0) + q.min(0)) / 2
                C.append(c), R.append(np.linalg.norm((q - c) - np.outer((q - c) @ unit(d), unit(d)), axis=1).max())
            C, R = np.array(C), np.array(R)
            q = np.polyfit(T, R, 1)
            R = np.polyval(q, T) + max(0, (R - np.polyval(q, T)).max()) + .010                       # one clean taper round the rough spine
            C = np.stack([np.polyval(np.polyfit(T, c, 3), T) for c in C.T], 1)
            C = np.vstack([C, C[-1:] + unit(C[-1] - C[-2]) * .16])
            b.limb(C, np.r_[np.maximum(R, .02), .003], "silver", "ray", j, 8, up=Y, tag="fallen")
            b.limb(np.stack([C[0] + unit(d) * x for x in (-.05, -.02, .02, .05)]), R[0] + np.array([.004, .024, .024, .004]), "gold", "cuff", j, 8, up=Y, tag="fallen")


PARTS = dict(seat=seat, moon=moon, ring=great_ring, hoops=hoops, breast=breast, measurer=measurer, stars=stars, wane=wane, fallen=fallen, rays=rays)


def build(b, f, only=None):
    for k, g in PARTS.items():
        if only is None or k in only:
            g(b, f)
    return b
