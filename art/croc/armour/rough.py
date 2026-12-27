"""rough.py: rough shapes of t1 and l2, only for the outlines."""
import math

import numpy as np

from .shapes import X, Y, Z, spline, unit
from .t4 import Lay


def tuft(b, c, o, d, long, j, w=.09):
    p = np.array([c, c + d * long * .5 + o * long * .22, c + d * long + o * long * .10 - Y * long * .16])
    b.blade(spline(p, 4), np.cross(d, o), w, .02, "f", j, tag="fur")


def t1(b, path):
    L, r = Lay(path), np.random.default_rng(2)
    T = L.trunk
    # the pelt: from the nape over the saddle's back to the middle of the tail, its edges hang down the flanks
    for i in range(2300):
        z = r.uniform(-3.05, 1.55)
        half = np.interp(z, [-3.05, -2.2, -1.5, -.2, 1.1, 1.55], [96, 110, 100, 112, 100, 95])
        phi = r.uniform(-half, half)
        if -.12 < z < 1.0 and abs(phi) < 74:
            continue
        c, o, ahead, side = T.on(z, phi)
        w = np.sign(phi) * abs(phi) / half
        tuft(b, c, o, unit(-ahead + side * w * .9 + o * .5), r.uniform(.16, .30), L.f.like(c))
    # its own bushy tail lies on the crocodile's and lets the last metre free
    for i in range(420):
        z = r.uniform(-3.55, -2.6)
        c, o, ahead, side = T.on(z, r.uniform(-130, 130))
        tuft(b, c, o, unit(-ahead + o * .75), r.uniform(.26, .42), L.f.like(c), .10)
    # the skull: upper jaw as a roof over the nape, the crocodile's head comes out between the fangs
    j = b.w("neck_003")
    top = spline([[0, 1.24, 1.02], [0, 1.40, 1.18], [0, 1.46, 1.44], [0, 1.40, 1.72], [0, 1.33, 1.99], [0, 1.32, 2.18], [0, 1.24, 2.27]], 16)
    b.limb(top, lambda a: np.interp(a, [0, .15, .35, .55, .75, .92, 1], [.12, .24, .25, .17, .13, .13, .06]), "f", j, 14, squash=2.0)
    for s in (1, -1):
        b.limb(spline([[s * .30, 1.30, 2.12], [s * .48, 1.18, 2.18], [s * .55, .94, 2.22], [s * .52, .66, 2.12]], 9), lambda a: .062 * (1 - a) ** .7, "f", j)
        for k, z in enumerate((1.93, 1.78, 1.63, 1.48)):
            b.limb(np.array([[s * .40, 1.28, z], [s * .53, 1.14, z + .01], [s * .55, .98, z]]), lambda a: .040 * (1 - a) ** .6, "f", j, 5)
        b.limb(spline([[s * .34, 1.42, 1.32], [s * .56, 1.56, 1.24], [s * .74, 1.64, 1.12], [s * .80, 1.62, .98]], 7), lambda a: .085 * np.sin(math.pi * np.clip(.3 + a * .7, 0, 1)), "f", j)
        # the lower jaw, tied on either side of the neck, its tusk rising in front of the shoulder
        b.limb(spline([[s * .62, .98, 1.05], [s * .60, .82, 1.35], [s * .54, .78, 1.72]], 8), lambda a: .09 - .02 * a, "f", j, 8)
        b.limb(spline([[s * .54, .78, 1.68], [s * .66, .80, 1.98], [s * .74, 1.02, 2.20], [s * .70, 1.34, 2.26]], 10), lambda a: .070 * (1 - a) ** .7, "f", j)
        # its paws: empty gloves on shoulder and thigh, the claws still on
        for limb, h0 in (("upper_arm", .20), ("thigh", .30)):
            k = "L" if s > 0 else "R"
            U = L.limb[limb, k]
            c, o, up, side = U.on(h0 + .14, 0)
            for q in range(5):
                d = unit(up * .7 + side * (q - 2) * .34 + o * .25)
                e = c + side * (q - 2) * .05 + o * .04
                b.limb(spline([e, e + d * .16 + o * .05, e + d * .26 - Y * .03, e + d * .32 - Y * .13], 6), lambda a: .036 * (1 - a) ** .5, "f", f"{limb}_{k}", 5)
            for q in range(60):
                h, p = r.uniform(.0, U.L), r.uniform(-110, 110)
                c, o, up, side = U.on(h, p)
                tuft(b, c, o, unit(up + o * .5), r.uniform(.12, .22), f"{limb}_{k}")
    # a spear still in its hip, with the hunter's rag
    c = np.array([-.38, 1.18, -1.0])
    b.limb(np.array([c, c + [-.30, .60, -.42], c + [-.58, 1.14, -.80]]), lambda a: .020 + 0 * a, "f", "pelvis")
    b.rag(c + [-.54, 1.06, -.75], [-.1, -1, -.5], [0, .3, 1], .42, .20, "f", "pelvis")


def l2(b, path):
    L, r = Lay(path), np.random.default_rng(3)
    T = L.trunk

    def slab(c, o, up, side, w, l, j):
        n = r.integers(4, 6)
        a = np.linspace(0, 2 * math.pi, n, endpoint=False) + r.uniform(-.35, .35, n)
        P = np.array([c + side * math.cos(q) * w * r.uniform(.8, 1.1) + up * math.sin(q) * l * r.uniform(.8, 1.1) for q in np.r_[a, a[:1]]])
        b.grid(np.stack([P + o * .03, P, np.repeat(c[None], n + 1, 0)], 1), "f", j)
        b.grid(np.stack([P + o * .03, np.repeat((c + o * .03)[None], n + 1, 0)], 1), "f", j)
    # the smashed plates in the air over neck, flanks and tail
    for z in np.arange(-3.9, 1.7, .19):
        if -.10 < z < 1.0:
            continue
        half = np.interp(z, [-3.9, -2, -1.2, 1.2, 1.6], [130, 125, 88, 100, 100])
        R = float(T.r(z, 60)) + .08
        step = math.degrees(.20 / R)
        for phi in np.arange(-half, half + 1, step):
            if abs(phi) < 24 and z < -.1:
                continue
            c, o, ahead, side = T.on(z, phi + r.uniform(-4, 4))
            slab(c + o * r.uniform(.05, .12), unit(o + r.normal(0, .12, 3)), ahead, side, .085, .085, L.f.like(c))
    for (n, k), U in L.limb.items():
        for h in np.linspace(.12, U.L - .05, 3):
            for p in (-50, 0, 50):
                c, o, up, side = U.on(h, p)
                slab(c + o * r.uniform(.05, .10), o, up, side, .07, .085, f"{n}_{k}")
    # the book: open on the hips, its spine on the animal's; the pages stand up from it as a crest
    back = lambda z: float(T.at(z, 0)[1])
    zs = np.linspace(-1.52, -.40, 6)
    for s in (1, -1):
        b.grid(np.array([[[s * x * .74, back(z) + .10 - .30 * x ** 1.5, z] for z in zs] for x in np.linspace(0, 1, 6)]), "f", L.f.like([0, 1.25, -1.0]))
        for i in range(9):
            a0 = math.radians(13 + i * 7.6)
            long = .66 - .010 * i + r.uniform(-.03, .03)
            p = np.linspace(0, 1, 7)
            a = a0 + .55 * p * (i / 9 + .15)
            lx, ly = np.cumsum(np.r_[0, np.sin(a[1:])]) * long / 6, np.cumsum(np.r_[0, np.cos(a[1:])]) * long / 6
            t, curl = r.uniform(-.12, .12), r.uniform(.05, .26)
            b.grid(np.array([[[s * (u + .10 * q * q * math.sin(e * 5 + i)), back(z) + .11 + v * (1 - curl * e ** 3) + .05 * q * math.sin(e * 6 + i * 1.3), z * (1 - .06 * q) - (.16 + t) * q - .05] for z, e in zip(np.linspace(-1.52, -.40, 9), np.linspace(1, 0, 9))] for u, v, q in zip(lx, ly, p)]), "f", L.f.like([0, 1.25, -1.0]))
    # loose pages stand on along the tail, smaller and smaller, the last ones fly behind it
    for i, z in enumerate(np.arange(-1.66, -4.7, -.17)):
        c = T.at(max(z, -4.35), 0)
        c[2] = z
        h = np.interp(z, [-4.7, -3, -1.66], [.20, .34, .52])
        lean, turn = r.uniform(-.4, .4), r.uniform(-.5, .5)
        e = unit(np.array([math.sin(turn), 0, math.cos(turn)]))
        up = unit(Y + X * lean - Z * .45)
        b.grid(np.array([[c + Y * .10 + e * u * h * .36 + up * v * h + X * .05 * math.sin(v * 3 + i) for v in np.linspace(0, 1, 5)] for u in (-1, 0, 1)]), "f", L.f.like([0, c[1], max(z, -4.3)]))
    # a ring of twelve letters round the neck, the other round the root of the tail
    for z, R in ((1.34, .64), (-1.80, .56)):
        y = float(T.mid(z)) + .06
        for i in range(12):
            q = np.linspace(i * 2 * math.pi / 12 + .06, (i + 1) * 2 * math.pi / 12 - .03, 4)
            d = np.cos(q)[:, None] * Y + np.sin(q)[:, None] * X
            c = np.array([0, y, z])
            if (c + d * R)[:, 1].min() < .30:
                continue
            b.grid(np.stack([c + d * R, c + d * (R + .10)], 1), "f", L.f.like([0, 1.1, z]))
    # the mask: burst along the brow into a quill
    for s in (1, -1):
        for i in range(8):
            c = T.at(2.30 - i * .085, s * (40 + i * 1.5), .06)
            d = unit(-Z + X * s * .34 + Y * .30)
            b.blade(np.array([c, c + d * (.16 + .035 * i), c + d * (.30 + .06 * i) + Y * .02]), Z * .3 + Y, .055, .012, "f", "head")
        for i in range(12):
            c, o, ahead, side = T.on(2.2 + i * .09, s * (14 + 30 * ((i * 7) % 3) / 2))
            slab(c + o * .05, o, ahead, side, .05, .065, "head")
