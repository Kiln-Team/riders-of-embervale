# SPDX-License-Identifier: MIT
"""The scorpion F for the film: the accepted clay (clear.f) and on it what one sees from two metres: a rim of beads on every plate, keels of beads along tail, claws and legs, the eyes on their mound, jaws
with fingers, tubercles where the arms meet things. Same joints, same places. Read by kit/film/fine.py (build scorpion.f)."""
import os
import sys

import numpy as np

OUT = os.environ.get("MOUNTS_KIT", "out/mounts/kit")
sys.path[:0] = [OUT, os.path.dirname(os.path.dirname(os.path.abspath(__file__)))]
import clear  # noqa: E402  (the clay, with arms and first legs apart)
from beast import A, V, along, ball, unit  # noqa: E402
from middle import hand  # noqa: E402
from scorpion import TAIL  # noqa: E402

X = V(1, 0, 0)
# what is finest: place, radius, how far it fades out, size of the triangles there; the camera sees head, claws and the front of the tail
SIZES = "base .0128 .044 .30 .30"
FAR = [((0, 1.0, -1.9), .9, .5, .030), ((.9, .3, -1.9), .8, .5, .030), ((1.2, .4, .9), .6, .3, .018)]


class Skin:
    """The accepted clay as it was sculpted once: a line that is only about right is laid down on it."""

    def __init__(self, path):
        q = np.load(path)
        P, F = q["clay.P"].astype(float), q["clay.F"]
        n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        N = np.zeros_like(P)
        for k in range(3):
            np.add.at(N, F[:, k], n)
        self.P, self.N, self.G = P, N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12), q["clay.J"][np.arange(len(P)), q["clay.W"].argmax(1)]

    def lay(self, line, out=None, only=None):
        """out: roughly outwards, one way or one for every place; the skin there has to face that way. only: joints it may lie on."""
        L = np.atleast_2d(A(line, float)).copy()
        O = None if out is None else np.broadcast_to(A(out, float), L.shape)
        ok = np.ones(len(self.P), bool) if only is None else np.isin(self.G, only)
        for i, p in enumerate(L):
            k = np.flatnonzero(ok & (np.abs(self.P - p).max(1) < .22))
            if not len(k):
                continue
            d = np.linalg.norm(self.P[k] - p, axis=1)
            if O is not None:
                d = d + .25 * np.clip(.35 - self.N[k] @ unit(O[i]), 0, 2)
            j = k[np.argsort(d)[:4]]
            n = unit(self.N[j].sum(0))
            L[i] = p - n * ((p - self.P[j].mean(0)) @ n)
        return L


OLD = Skin(OUT + "/film/scorpion.f3.npz")


def beads(c, line, on, r=.026, amp=.013, step=None, under=.5, lay=True, out=None):
    """A row of beads along a line on the skin, on a low ridge."""
    L = A(line, float)
    if lay:
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]
        u = np.linspace(0, s[-1], max(len(L), int(s[-1] / .05)))
        O = None if out is None else np.stack([np.interp(u, s, np.broadcast_to(A(out, float), L.shape)[:, k]) for k in range(3)], 1)
        L = OLD.lay(np.stack([np.interp(u, s, L[:, k]) for k in range(3)], 1), O, [c.rig.i(k) for k in ([on] if isinstance(on, str) else on)])
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]
    n = max(2, int(round(s[-1] / (step or r * 1.75))))
    P = np.stack([np.interp(np.linspace(0, s[-1], n), s, L[:, k]) for k in range(3)], 1)
    if under:
        c.swell(L, r * 1.1, amp * under, on=on)
    g = np.random.default_rng(int(abs(L).sum() * 1000))
    for p in P:
        k = g.uniform(.80, 1.18)
        c.swell([p], r * k, amp * k, on=on)


def pose(c):
    """Its claws stand open by 26 degrees, as in most of the shot: what lies between the fingers is modelled for that."""
    from kit import body  # noqa: F401  (first, or kit.step and kit.limb wait for each other)
    from kit.limb import spin
    q = c.q
    p, d, ln, o, n, m = hand(q)
    i = c.rig.i("claw_finger_L")
    R = spin(n, 26)
    if (R @ (c.rig.tip[i] - c.rig.head[i])) @ o < (c.rig.tip[i] - c.rig.head[i]) @ o:
        R = R.T
    L = np.eye(4)
    L[:3, :3], L[:3, 3] = R, c.rig.head[i] - R @ c.rig.head[i]
    F = np.diag((-1., 1, 1, 1))
    return {"claw_finger_L": L, "claw_finger_R": F @ L @ F}


def body(name):
    c = clear.body("f")
    q, r = c.q, c.rig
    T = q["trunk"]
    top, low = r.top, r.low
    wide = lambda z: float(along(A([z]), T[:, [0, 3]])[0, 0])  # noqa: E731
    from beast import S7
    near = lambda z: S7[int(np.argmin([abs(r.at(k)[2] - z) for k in S7]))]  # noqa: E731

    def skin(z, a, lift=0., e=2.3):
        """On the back at z, a degrees down from the top, lift metres over the plain trunk."""
        m, s, k = (top(z) + low(z)) / 2, np.sin(np.radians(a)), np.cos(np.radians(a))
        return V((wide(z) + lift) * abs(s) ** (2 / e), m + (top(z) - m + lift) * np.sign(k) * abs(k) ** (2 / e), z)

    # the plates of the back: rear edges with beads, a low keel along the middle and one on each side
    b = float(clear.middle.T["f"]["body"])
    E = np.r_[.04, np.linspace(-.24, T[0, 0] + .01, 7)]
    for i in range(7):
        z, lift = E[i + 1], .010 + .055 + .035 * b
        beads(c, [skin(z + .018, a, lift) for a in np.linspace(2, 88, 14)], S7, .030, .016, .056, out=V(0, .6, 0) + V(1, 0, 0))
        if i:
            for a in (0, 34):
                beads(c, [skin(E[i] - .05 + (E[i + 1] + .06 - E[i] + .05) * u, a, .010 + .09 * u ** 2.4) for u in np.linspace(0, 1, 5)], S7, .028, .015, .054)
    # the shield over the head: rim, furrow, brows, the mound of the great eyes
    beads(c, [skin(1.36, a, .012) for a in np.linspace(3, 86, 14)], [*S7, "head"], .026, .014, .046)
    beads(c, [skin(z, 86, .030) for z in np.linspace(1.34, .70, 9)], [*S7, "head"], .026, .013, .050)
    beads(c, [skin(.635, a, .066) for a in np.linspace(2, 86, 14)], S7, .030, .016, .056)
    c.swell(OLD.lay([skin(z, 0, .02) for z in np.linspace(1.34, 1.18, 4)]), .070, -.022, on="head")
    c.swell(OLD.lay([skin(z, 0, .035) for z in np.linspace(.84, .70, 4)]), .070, -.018, on=S7[4:])
    t = top(1.02)
    c.add([V(0, t - .035, .88), V(0, t + .000, .98), V(0, t + .004, 1.05), V(0, t - .045, 1.17)], [.050, .098, .098, .05], [.045, .058, .058, .04], .05, on="head", k=.05, n=9, label=1)
    beads(c, [V(.085, t + .012, .86), V(.112, t + .046, .95), V(.118, t + .060, 1.02), V(.108, t + .044, 1.09), V(.092, t + .000, 1.17), V(.110, t - .030, 1.27)], "head", .024, .016, .040, .8, lay=False)
    for a0, a1 in ((40, 44), (62, 62)):
        beads(c, [skin(z, a0 + (a1 - a0) * u, .022 + .018 * u) for u, z in zip(np.linspace(0, 1, 7), np.linspace(1.30, .72, 7))], [*S7, "head"], .028, .015, .054)
    # jaws: a thick root and two dark fingers that meet like a beak
    j = r.at("jaw_L")
    c.add([j + V(.010, .060, -.06), j + V(.018, .085, .10), j + V(.020, .075, .27), j + V(.012, .040, .37)], [.090, .108, .112, .075], [.09, .105, .110, .070], [.12, .130, .120, .080], on="jaw_L", k=.006, n=0, label=3)
    beads(c, [j + V(.050, .185, .03), j + V(.060, .198, .14), j + V(.060, .188, .27), j + V(.040, .125, .36)], "jaw_L", .022, .013, .040, lay=False)
    beads(c, [j + V(.122, .080, .06), j + V(.133, .075, .18), j + V(.125, .060, .29)], "jaw_L", .020, .011, .040, lay=False)
    for q_ in c.parts:                                                                # the great eyes stand out of their mound, the small ones out of the rim
        if q_["kind"] == "eye":
            m0 = q_["P"].mean(0)
            great = q_["name"] == "eyef1"
            m1 = m0 + V(.016, .040, .014) if great else OLD.lay([m0 + V(.02, .02, .01)], V(1, .8, .5))[0]
            q_["P"] = (q_["P"] - m0) * (1.22 if great else 1.25) + m1
    for nm, P, w in (("a", [V(.060, .070, .32), V(.082, .055, .46), V(.056, -.010, .57), V(.006, -.080, .60)], .052), ("b", [V(-.030, -.010, .30), V(-.030, -.055, .42), V(-.012, -.115, .50), V(.004, -.150, .52)], .044)):
        c.horn("bite" + nm, [j + p for p in P], [(0, w * 1.15), (.45, w * .82), (.8, w * .45), (1, .003)], "jaw_L", 16, 12, kind="claw")
        for i, u in enumerate((.35, .55, .74)):
            k = u * (len(P) - 1)
            i0 = int(k)
            p = j + P[i0] + (P[i0 + 1] - P[i0]) * (k - i0)
            c.horn(f"bite{nm}{i}", [p, p + V(-.012, -.028 if nm == "a" else .026, .006)], [(0, w * .34), (1, .002)], "jaw_L", 4, 7, kind="claw")
    # the tail: rows of beads along every shell, on the side that looks at us too
    P, R = A([r.at(n) for n in TAIL] + [r.tip[r.i("sting")]]), q["tail_r"]
    tt, side, high = (0, .12, .45, .84, .97, 1.), (.66, .92, 1.08, 1.14, .98, .62), (.66, .90, 1.02, 1.10, .94, .62)
    for i in range(6):
        a, e = P[i], P[i + 1]
        d = unit(e - a)
        u = unit(np.cross(d, X))
        s, ln = R[i], np.linalg.norm(e - a)

        def at(x, w, lift=0.):
            k, h = np.sin(np.radians(w)), np.cos(np.radians(w))
            return a + d * ln * x + X * (s * np.interp(x, tt, side) + lift) * np.sign(k) * abs(k) ** (2 / 2.6) + u * (s * np.interp(x, tt, high) + lift) * np.sign(h) * abs(h) ** (2 / 2.6)
        for w in (28, 66, 112, 152):
            beads(c, [at(x, w) for x in np.linspace(.13, .90, 7)], TAIL[i], s * .15, s * .080, s * .27, out=[at(x, w) - (a + d * ln * x) for x in np.linspace(.13, .90, 7)])
        beads(c, [at(.88, w, .002) for w in np.linspace(4, 176, 18)], TAIL[i], s * .13, s * .065, s * .24, .3)
    a, e = P[6], P[7]
    d = unit(e - a)
    u = unit(np.cross(d, X))
    s, g = q["sting"], R[5] * 1.45
    for w in (35, 80, 125, 160):
        k, h = np.sin(np.radians(w)), np.cos(np.radians(w))
        beads(c, [a + d * s * x + (X * k + u * h) * g * f for x, f in ((.10, .82), (.20, .93), (.34, 1.0))], "sting", g * .11, g * .055, g * .24, .3)
    c.crease([a + d * s * x + X * g * f for x, f in ((.08, .80), (.30, 1.0), (.52, .80), (.66, .48))], g * .16, g * .035, on="sting")
    # claws: keels of beads over the hand and out along the fingers, tubercles on the inner side of the arm
    p, d, ln, o, n, m = hand(q)
    hw, hh = q["hand"]
    tt, fo, fn = (0, .22, .58, 1.), (.45, .92, 1.08, .92), (.55, .95, 1.10, .82)
    for w in (62, 90, 118, -62, -90, -118, 152, -152, 28, -28):
        k, h = np.sin(np.radians(w)), np.cos(np.radians(w))
        t0, t1 = (.10, .80) if abs(h) > .7 else (.12, .98)
        beads(c, [p + (m - p) * x + o * hw * np.interp(x, tt, fo) * np.sign(h) * abs(h) ** (2 / 2.2) + n * hh * np.interp(x, tt, fn) * np.sign(k) * abs(k) ** (2 / 2.2) for x in np.linspace(t0, t1, 8)], ["claw_3_L", "claw_finger_L"], hw * .110, hw * .056, hw * .20, out=o * h + n * k)
    f = ln * q["finger"]
    c.add([p + (m - p) * .60, m - d * f * .02, m + d * f * .13], A([.96, .98, .58]) * hw, A([.98, .94, .52]) * hh, on="claw_3_L", k=.06, up=n, n=8, label=5)          # the palm between the fingers
    uu, xx, rs, ru = (-.12, .18, .52, .82, 1.), (.46, .86, 1.02, .66, .10), (.50, .42, .32, .20, .05), (.66, .54, .40, .26, .05)
    for sg, on in ((-1, "claw_3_L"), (1, "claw_finger_L")):
        axis = lambda x: m + d * f * x + o * hw * np.interp(x, uu, xx) * sg  # noqa: E731
        for k, h in ((.94, .30), (-.94, .30), (.55, .80), (-.55, .80)):
            beads(c, [axis(x) + n * hh * np.interp(x, uu, ru) * k + o * hw * np.interp(x, uu, rs) * h * sg for x in np.linspace(.06, .74, 7)], ['claw_3_L', 'claw_finger_L'], hw * .085, hw * .044, hw * .155, out=n * k + o * h * sg)
        beads(c, [axis(x) - o * hw * np.interp(x, uu, rs) * .97 * sg for x in np.linspace(.34, .80, 7)], ['claw_3_L', 'claw_finger_L'], hw * .075, hw * .045, hw * .125, out=-o * sg)
    w = float(q["arm"])
    p0, p1, p2, _ = [V(*x) for x in q["claw"]]
    for (a, e, on, fat) in ((p0, p1, "claw_1_L", 1.02), (p1, p2, "claw_2_L", 1.16)):
        d_ = unit(e - a)
        up = unit(V(0, 1, 0) - d_ * d_[1])
        out = np.cross(up, d_)
        for t in (20, 75, 130, 200, 285, 330):
            v = up * np.cos(np.radians(t)) + out * np.sin(np.radians(t))
            beads(c, [a + (e - a) * x + v * w * fat * y for x, y in ((.14, .86), (.32, 1.0), (.55, 1.0), (.80, .97), (.92, .86))], ['claw_1_L', 'claw_2_L'], w * .14, w * .072, w * .25, out=v)
        for x in (.10, .93):
            beads(c, [a + (e - a) * x + (up * np.cos(t) + out * np.sin(t)) * w * fat * .9 for t in np.linspace(0, 2 * np.pi, 17)[:-1]], ["claw_1_L", "claw_2_L"], w * .13, w * .065, w * .24, .3)
        inner = -out if (-out)[2] > 0 or on == "claw_1_L" else out
        for i, x in enumerate((.24, .40, .56, .72, .86)):
            h = a + (e - a) * x + (inner * .92 + up * .15 * (-1) ** i) * w * fat
            c.horn(f"spur{on[5]}{i}", [h - inner * w * .10, h + inner * w * .16, h + inner * w * .34 + d_ * w * .10], [(0, w * .13), (.5, w * .08), (1, .002)], on, 5, 7, kind="shell")
    # legs: a keel above and below, two spurs at the end of each shell
    k = float(q["r"])
    for i in range(4):
        n_ = [f"leg{i + 1}_{x}_L" for x in (1, 2, 3)]
        h, kn, an, ft = r.at(n_[0]), r.at(n_[1]), r.at(n_[2]), r.tip[r.i(n_[2])]
        for a, e, on, (sz, sx), span in ((h, kn, n_[0], (1.47, 1.20), (.22, .88)), (kn, an, n_[1], (1.18, 1.0), (.14, .86))):
            d_ = unit(e - a)
            s_ = unit(V(0, 0, 1) - d_ * d_[2])
            o_ = np.cross(s_, d_)
            o_ = o_ * np.sign(o_[1] + 1e-9)
            for t in (55, 90, 125, 235, 305):
                v = s_ * np.cos(np.radians(t)) * sz + o_ * np.sin(np.radians(t)) * sx
                beads(c, [a + (e - a) * (span[0] + (span[1] - span[0]) * x) + v * k * y for x, y in ((0, .90), (.25, 1.), (.6, .97), (1, .86 if on == n_[0] else .72))], n_, k * .22, k * .105, k * .40, out=v)
            for sg in (1, -1):
                x = a + (e - a) * (span[1] + .02) - o_ * k * sx * .55 + s_ * k * sz * .45 * sg
                c.horn(f"heel{i}{on[5]}{sg}", [x, x + d_ * k * .7 - o_ * k * .45 + s_ * k * .15 * sg, x + d_ * k * 1.25 - o_ * k * .62 + s_ * k * .2 * sg], [(0, k * .15), (.6, k * .09), (1, .002)], on, 5, 6, kind="claw")
    return c
