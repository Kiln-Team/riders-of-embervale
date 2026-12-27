"""rough.py: rough shapes of the three armors on the turtle, only for the outlines."""
import math

import numpy as np

from .shapes import X, Y, Z, Flesh, Long, Roof, Tube, curve, spline, unit

LIMBS = ("shoulder", "arm", "foot", "toe", "hip", "thigh", "leg", "sole", "eye", "lid", "seat", "root", "jaw", "shell", "collar")


class Lay:
    def __init__(s, path):
        s.f = f = Flesh(path, ("head", "shell", "skin"), LIMBS)
        s.trunk = Long(f.of(*f.trunk), -3.90, 2.56)
        q = f.q
        P, F = q["shell.P"].astype(float), q["shell.F"]
        s.shell = P[F].mean(1)
        s.roof = Roof(np.vstack([P, s.shell]), x=(-1.24, 1.24), z=(-2.2, 1.6), step=.03, soft=3, drop=2.2)
        # the rim: the outermost shell in each direction, as a line round the house
        a = np.arctan2(P[:, 0] / 1.2, (P[:, 2] + .3) / 1.9)
        r = np.hypot(P[:, 0] / 1.2, (P[:, 2] + .3) / 1.9)
        n = 72
        k = np.floor((a + math.pi) / (2 * math.pi) * n).astype(int) % n
        s.rim = np.array([P[k == i][np.argsort(r[k == i])[-12:]].mean(0) for i in range(n)])
        s.limb = {}
        at = f.at
        for k, e in (("L", 1), ("R", -1)):
            for m, b, lo, hi in (("upper_arm", "forearm", .05, .36), ("forearm", "forefoot", .02, .44), ("thigh", "lower_leg", .10, .42), ("lower_leg", "hind_foot", .02, .40)):
                s.limb[m, k] = Tube(f.of(f"{m}_{k}"), at[f"{m}_{k}"], at[f"{b}_{k}"], [e, 0, .4], [0, 0, 1], nh=8, nphi=24, lo=lo, hi=hi)

    def edge(s, deg):
        """the rim at this angle (0 ahead, 90 to the left): place, outwards, along"""
        i = (deg + 180) / 360 * 72 - .5
        g = lambda i: s.rim[int(math.floor(i)) % 72] * (1 - i % 1) + s.rim[(int(math.floor(i)) + 1) % 72] * (i % 1)
        t = unit(g(i + 1) - g(i - 1))
        return g(i), unit(np.cross(Y, t) * np.sign(np.cross(Y, t) @ (g(i) - [0, g(i)[1], -.3]))), t


def tuft(b, c, o, d, long, j, w=.09):
    p = np.array([c, c + d * long * .5 + o * long * .22, c + d * long + o * long * .10 - Y * long * .16])
    b.blade(spline(p, 4), np.cross(d, o), w, .02, "f", j, tag="fur")


# ------------------------------------------------------------------------------------------------ steel
def t4(b, path):
    L, r = Lay(path), np.random.default_rng(4)
    T, S = L.trunk, "shell"
    # steel scales on the eaves: three rows over the rim
    for row, (dn, up, w) in enumerate(((.0, .02, .20), (.0, .13, .20), (.0, .24, .19))):
        for i in range(56):
            deg = (i + .5 * (row % 2)) * 360 / 56 - 180
            if abs(deg) < 32:
                continue
            c, o, t = L.edge(deg)
            q = c - o * (.06 + .30 * up) + Y * (up + .02)
            b.scale(q, unit(o + Y * .5), unit(o * .75 - Y * .8), w, w * 1.5, "scale3", S, bow=3, tip=.03, tag="eave")
    # swords in the stone
    for x, z, out, broad, h in ((.10, -.95, (.12, 1, -.10), (1, .1, .2), .66), (-.42, -1.05, (-.45, 1, -.2), (.4, .3, 1), .50), (.52, -.62, (.62, 1, .1), (.3, 0, 1), .48), (-.20, -1.55, (-.1, .9, -.75), (1, 0, 0), .46), (.36, -1.48, (.5, .9, -.55), (.6, -.2, .6), .40), (-.62, -.40, (-.8, 1, .1), (.2, .1, 1), .42)):
        c = L.roof.at(x, z)
        b.sword(c, out, broad, S, blade=h, w=.075, guard=.30, grip=.19)
    # the wings, folded along the flanks: a hub on the shoulder of the shell, long swords back from it, cloaks between
    for s in (1, -1):
        hub = np.array([s * .92, 1.62, .06])
        wrist = hub + [s * .20, .62, -.16]
        b.blade(np.array([hub - [0, .2, -.05], hub + (wrist - hub) * .5 + [s * .06, 0, 0], wrist + [0, .06, 0]]), Z, .08, .03, "f", S, lambda a: 1 - .2 * a)
        b.blade(np.array([wrist, wrist + [s * .02, .20, .10], wrist + [s * .0, .34, .10]]), Z, .06, .03, "f", S)
        tips = [np.array([s * .62, 1.95, -2.35]), np.array([s * 1.02, 1.42, -2.55]), np.array([s * 1.30, .98, -2.10]), np.array([s * 1.34, .92, -1.10])]
        ribs = [spline([wrist, (wrist + t) / 2 + [s * .12, .10, 0], t], 11) for t in tips]
        for p in ribs:
            b.blade(p, np.cross(p[-1] - p[0], X * s), .07, .02, "f", S, lambda a: 1 - .2 * a - .8 * np.clip((a - .85) / .15, 0, 1))
        for p, q in zip(ribs, ribs[1:]):
            b.web(p[1:], q[1:], "w", S, .24, .05 * s, 6, 9)
    # neck, tail, head, legs
    for i, z in enumerate(np.arange(1.62, 1.30, -.12)):
        for phi in np.arange(-84 + 14 * (i % 2), 85, 28):
            c, o, ahead, _ = T.on(z, phi)
            b.scale(c, o, -ahead, .15, .22, "s", L.f.like(c), bow=3, tag="neck")
    for i, z in enumerate(np.arange(-1.75, -3.7, -.13)):
        for phi in np.arange(-112 + 14 * (i % 2), 113, 28):
            c, o, ahead, _ = T.on(z, phi)
            w = np.interp(z, [-3.7, -1.75], [.07, .17])
            b.scale(c, o, -ahead, w, w * 1.7, "s", L.f.like(c), bow=4, tag="tail")
    c = np.array([0, .30, -3.72])
    b.blade(np.array([c, c + [0, .03, -.25], c + [0, .10, -.55]]), Y, .30, .03, "f", "tail_012", lambda a: np.interp(a, [0, .3, 1], [.3, 1, 0]))
    z, x = np.linspace(1.70, 2.52, 20), np.linspace(-1, 1, 15)
    b.grid(np.array([[T.at(c, t * np.interp(c, [1.7, 2.1, 2.3, 2.52], [70, 58, 62, 40]), .018) for t in x] for c in z]), "mask", "head", None, Y)
    for s in (1, -1):
        p = [T.at(c, s * f, d) for c, f, d in ((2.44, 30, .02), (2.27, 46, .04), (2.08, 50, .05), (1.85, 54, .05))] + [T.at(1.64, s * 60, .09)]
        b.blade(spline(p, 12), X * s + Y, .07, .03, "f", "head", lambda a: .4 + .6 * np.sin(math.pi * np.clip(a * .85 + .1, 0, 1)))
    for (n, k), U in L.limb.items():
        for h in (.10, .20, .30):
            c, o, up, _ = U.on(h, 0)
            b.scale(c, o, up, .22, .22, "s", f"{n}_{k}", bow=4, tag="leg")


# ------------------------------------------------------------------------------------------------ hide
def t1(b, path):
    L, r = Lay(path), np.random.default_rng(2)
    T, S = L.trunk, "shell"
    for i in range(2600):                                                                    # the thatch
        x, z = r.uniform(-1.1, 1.1), r.uniform(-1.9, .95)
        if (x / 1.12) ** 2 + ((z + .45) / 1.5) ** 2 > 1 or (abs(x) < .66 and z > -.02) or (abs(x) < .16 and -1.2 < z < 0 and r.random() < .6):
            continue
        c, o, *_ = L.roof.on(x, z)
        d = unit(np.array([x * 1.3, 0, (z + .5)]))
        tuft(b, c, o, unit(d + o * .25 - Y * .3), r.uniform(.16, .30), S)
    for i in range(700):                                                                     # its fringe over the eaves
        deg = r.uniform(38, 322)
        c, o, t = L.edge(deg)
        tuft(b, c + Y * r.uniform(.0, .22) - o * .05, o, unit(o * .5 - Y + t * r.uniform(-.4, .4)), r.uniform(.18, .34), S)
    for i in range(420):
        z = r.uniform(-2.7, -1.6)
        c, o, ahead, _ = T.on(z, r.uniform(-120, 120))
        tuft(b, c, o, unit(-ahead + o * .6), r.uniform(.14, .24), L.f.like(c))
    # the poles of the hut, crossed over the smoke hole
    for a, z0 in ((-.62, -.2), (.70, -.5), (2.5, -1.1), (3.75, -1.2)):
        foot = np.array([math.sin(a) * .95, 0, -.72 + math.cos(a) * .85])
        foot[1] = float(L.roof.y(foot[0], foot[2])) + .02
        top = np.array([0, 2.22, -.72])
        b.limb(np.array([foot, foot * .4 + top * .6 + [0, .03, 0], top + (top - foot) * [.26, .30, .26]]), lambda q: .030 - .010 * q, "f", S, 6)
    # the door: the beast's upper jaw over the head, its fangs left and right of it
    top = spline([[0, 1.34, 1.02], [0, 1.42, 1.22], [0, 1.44, 1.46], [0, 1.40, 1.70], [0, 1.33, 1.88], [0, 1.24, 1.95]], 14)
    b.limb(top, lambda a: np.interp(a, [0, .2, .5, .75, .92, 1], [.08, .13, .13, .11, .10, .05]), "f", S, 14, squash=4.2)
    for s in (1, -1):
        b.limb(spline([[s * .36, 1.36, 1.80], [s * .50, 1.24, 1.86], [s * .56, 1.00, 1.88], [s * .53, .74, 1.80]], 9), lambda a: .060 * (1 - a) ** .7, "f", S)
        for x, z, l in ((.18, 1.93, .14), (.27, 1.90, .18), (.56, 1.68, .26), (.62, 1.54, .22), (.67, 1.40, .20)):
            b.limb(np.array([[s * x, 1.30, z], [s * x * 1.03, 1.30 - l * .6, z + .02], [s * x, 1.30 - l, z]]), lambda a: .034 * (1 - a) ** .6, "f", S, 5)
        b.limb(spline([[s * .46, 1.46, 1.30], [s * .74, 1.60, 1.22], [s * .96, 1.76, 1.10], [s * 1.08, 1.92, 1.02]], 8), lambda a: .10 * np.sin(math.pi * np.clip(.3 + a * .7, 0, 1)), "f", S)
        b.limb(spline([[s * .86, 1.00, 1.18], [s * 1.00, .92, 1.46], [s * 1.06, 1.06, 1.76], [s * 1.00, 1.40, 1.90]], 9), lambda a: .066 * (1 - a) ** .7, "f", S)
        for deg in (62, 95, 128, 158):                                                       # bones on strings
            c, o, t = L.edge(s * deg)
            c = c + o * .05 - Y * .10
            b.limb(np.array([c, c - Y * .16]), lambda a: .008 + 0 * a, "f", S, 4)
            for q in range(3):
                e = c - Y * (.18 + .07 * q)
                b.limb(np.array([e - t * .07, e, e + t * .07]), lambda a: .020 + .012 * np.abs(2 * a - 1), "f", S, 5)
    for (n, k), U in L.limb.items():
        if n in ("forearm", "lower_leg"):
            for q in range(50):
                h, p = r.uniform(.0, U.L * .8), r.uniform(-120, 120)
                c, o, up, side = U.on(h, p)
                tuft(b, c, o, unit(up + o * .5), r.uniform(.10, .18), f"{n}_{k}")


# ------------------------------------------------------------------------------------------------ the spell
def l2(b, path):
    L, r = Lay(path), np.random.default_rng(3)
    T, S = L.trunk, "shell"

    def slab(c, o, up, side, w, l, j):
        n = r.integers(4, 6)
        a = np.linspace(0, 2 * math.pi, n, endpoint=False) + r.uniform(-.35, .35, n)
        P = np.array([c + side * math.cos(q) * w * r.uniform(.8, 1.1) + up * math.sin(q) * l * r.uniform(.8, 1.1) for q in np.r_[a, a[:1]]])
        b.grid(np.stack([P + o * .03, P, np.repeat(c[None], n + 1, 0)], 1), "f", j)
        b.grid(np.stack([P + o * .03, np.repeat((c + o * .03)[None], n + 1, 0)], 1), "f", j)
    # the book, laid face down over the back of the house: its new roof
    z0, z1, top = -1.72, -.34, 2.26
    for s in (1, -1):
        for lift, w, e in ((0, 1.06, 0), (-.05, .98, .04), (-.09, .97, .05), (-.13, .95, .06)):
            b.grid(np.array([[[s * (.02 + x * w), top + lift - .20 * x ** .8 - .62 * x ** 1.7 + (.05 * math.sin(x * 9 + lift * 60) if e else 0), z] for z in np.linspace(z0 + e, z1 - e, 4)] for x in np.linspace(0, 1, 9)]), "f", S)
        b.grid(np.array([[[s * (.02 + x * 1.06), top + .035 - .20 * x ** .8 - .62 * x ** 1.7, z] for z in (z0, z1)] for x in np.linspace(0, 1, 9)]), "f", S)
    b.limb(np.array([[0, top + .02, z0 - .02], [0, top + .03, (z0 + z1) / 2], [0, top + .02, z1 + .02]]), lambda a: .055 + 0 * a, "f", S, 8)
    b.grid(np.array([[[x, top - .1 - .2 * t - .02 * math.sin(t * 9), z0 - .04 - .16 * t] for t in np.linspace(0, 2.2, 8)] for x in (-.05, .05)]), "f", S)
    # what is left of the tower: its wall in twelve pieces round the house, with battlements, in the air
    for i in range(12):
        deg = -180 + (i + .5) * 30
        if abs(deg) < 30:
            continue
        c, o, t = L.edge(deg)
        c = c + o * r.uniform(.12, .20) + Y * r.uniform(.05, .22)
        w, h, tilt = .26, r.uniform(.40, .62), r.uniform(-.16, .16)
        up = unit(Y + t * tilt + o * .16)
        e = unit(np.cross(o, up))
        out = [(-1, 0), (-1, 1), (-.62, 1), (-.62, .80), (-.25, .80), (-.25, 1), (.25, 1), (.25, .80), (.62, .80), (.62, 1), (1, 1), (1, .1), (.3, -.12), (-.4, .04)]
        P = np.array([c + e * x * w + up * (y - .35) * h for x, y in out])
        m = P.mean(0) - up * .1
        b.grid(np.stack([P + o * .05, P], 1), "f", S)
        for k in (0, 1):
            b.grid(np.stack([P + o * .05 * k, np.repeat((m + o * .05 * k)[None], len(P), 0)], 1), "f", S)
    # its stair: from the tail up to the roof
    for i in range(7):
        c = np.array([.30 * math.sin(i * .9), 1.02 + .17 * i, -2.55 + .12 * i])
        a = i * .5
        slab(c, Y, unit([math.sin(a), 0, math.cos(a)]), unit([math.cos(a), 0, -math.sin(a)]), .24 - .01 * i, .13, S)
    for i in range(40):
        x, z = r.uniform(-1.0, 1.0), r.uniform(-.25, .85)
        if abs(x) < .72:
            continue
        c, o, *_ = L.roof.on(x, z)
        slab(c + o * r.uniform(.05, .10), unit(o + r.normal(0, .1, 3)), Z, X, .09, .10, S)
    for i, z in enumerate(np.arange(-1.8, -3.8, -.17)):
        for phi in np.arange(-90, 91, 45):
            c, o, ahead, side = T.on(z, phi + r.uniform(-6, 6))
            q = np.interp(z, [-3.8, -1.8], [.04, .09])
            slab(c + o * r.uniform(.04, .09), o, ahead, side, q, q * 1.1, L.f.like(c))
    for s in (1, -1):                                                                        # the mask: a quill
        for i in range(7):
            c = T.at(2.16 - i * .075, s * (48 + i * 1.5), .05)
            d = unit(-Z + X * s * .55 + Y * .34)
            b.blade(np.array([c, c + d * (.12 + .02 * i), c + d * (.22 + .035 * i) + Y * .02]), Z * .3 + Y, .05, .012, "f", "head")
    for (n, k), U in L.limb.items():
        for h in (.08, .22):
            for p in (-45, 10):
                c, o, up, side = U.on(h, p)
                slab(c + o * r.uniform(.04, .08), o, up, side, .07, .08, f"{n}_{k}")
